"""Packages the mod for release: builds the assemblies here, takes the native libraries from CI and zips the result.

    uv run scripts/release.py [--publish] [--allow-dirty] [--windows-only]

The mod ends up in dist/Providence (to upload to the Workshop from) and dist/Providence-<modVersion>.zip. Your Mods
folder is not touched. The native libraries are the ones .github/workflows/native.yml built from the same
native/void-native as is checked out, so push a change to it and let the workflow finish first.

--publish       Also creates a draft GitHub release v<modVersion> for the current commit with the zip attached. The
                commit has to be pushed. Nothing is public until you publish the draft.
--allow-dirty   Packages uncommitted changes too. Not with --publish.
--windows-only  Builds void_native here instead of fetching it, for a package to try out without CI. Not with --publish.

Needs the .NET SDK and cargo-about (cargo install cargo-about), and the GitHub CLI (gh), signed in, unless
--windows-only. The mods the compat projects are built against are fetched by fetch_compat_refs.py. The notices for
the crates in void_native are generated into license.html, from about.toml and about.hbs in native/void-native.

Only the standard library is used.
"""

import argparse
import json
import os
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ElementTree
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DIST = ROOT / "dist"
MOD = DIST / "Providence"
CRATE = "native/void-native"
# The folder under Native/ that VoidMod loads from, and the file in it.
NATIVES = {
    "win-x64": "void_native.dll",
    "linux-x64": "libvoid_native.so",
    "osx-arm64": "libvoid_native.dylib",
}


class ReleaseError(Exception):
    pass


def run(*command: str, **options) -> None:
    if subprocess.run(command, cwd=ROOT, **options).returncode != 0:
        raise ReleaseError(f"failed: {' '.join(command)}")


def output(*command: str) -> str:
    result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True, encoding="utf-8")
    if result.returncode != 0:
        raise ReleaseError(f"failed: {' '.join(command)}\n{result.stderr.strip()}")
    return result.stdout.strip()


def find_artifacts() -> dict[str, dict]:
    """The newest CI artifact of each platform for the checked out crate. Asked before building, to fail early."""
    if shutil.which("gh") is None:
        raise ReleaseError("the GitHub CLI is missing: winget install GitHub.cli, then gh auth login")
    if output("git", "status", "--porcelain", "--", CRATE):
        raise ReleaseError(f"{CRATE} has uncommitted changes, which CI has not built")

    tree = output("git", "rev-parse", f"HEAD:{CRATE}")
    found = {}
    for platform in NATIVES:
        name = f"void-native-{platform}-{tree}"
        response = json.loads(output("gh", "api", f"repos/{{owner}}/{{repo}}/actions/artifacts?name={name}&per_page=100"))
        # A pull request from a fork runs its own version of the workflow and can upload any name, so only runs of
        # this repository's own branches are trusted.
        usable = [
            artifact
            for artifact in response["artifacts"]
            if not artifact["expired"]
            and artifact["workflow_run"]["head_repository_id"] == artifact["workflow_run"]["repository_id"]
        ]
        if not usable:
            raise ReleaseError(
                f"no CI build of {platform} for this {CRATE}. Push it and wait for the 'native' workflow, or, if the "
                "artifacts have expired, run: gh workflow run native.yml --ref <branch>"
            )
        found[platform] = max(usable, key=lambda artifact: artifact["created_at"])
    return found


def fetch_natives(artifacts: dict[str, dict]) -> None:
    for platform, artifact in artifacts.items():
        with tempfile.TemporaryDirectory() as folder:
            run_id = str(artifact["workflow_run"]["id"])
            run("gh", "run", "download", run_id, "--name", artifact["name"], "--dir", folder)
            target = MOD / "Native" / platform / NATIVES[platform]
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(Path(folder) / NATIVES[platform], target)
            print(f"{platform}: from run {run_id} ({artifact['workflow_run']['head_sha'][:7]})")


def delete_build_output() -> None:
    # Debug and Release share bin/: left over, one would end up in the other's package or deployment.
    for project in (ROOT / "src").rglob("*.csproj"):
        shutil.rmtree(project.parent / "bin", ignore_errors=True)


def build(windows_only: bool) -> None:
    if DIST.exists():
        shutil.rmtree(DIST)
    DIST.mkdir()
    delete_build_output()

    command = ["dotnet", "build", "Providence.sln", "--configuration", "Release", "--no-incremental", "--nologo"]
    if not windows_only:
        command.append("-p:SkipVoidNative=true")
    try:
        # The projects deploy into the Mods folder when built; here that is dist/.
        run(*command, env={**os.environ, "RIMWORLD_MODS_PATH": str(DIST)})
    finally:
        delete_build_output()

    # Whatever lib/ held; a release takes its libraries from CI.
    if not windows_only:
        shutil.rmtree(MOD / "Native", ignore_errors=True)


def write_notices() -> None:
    """The licenses of the crates in void_native, which have to come with the library."""
    cargo = shutil.which("cargo") or str(Path.home() / ".cargo/bin/cargo")
    target = MOD / "license.html"
    run(cargo, "about", "generate", "--locked", "--fail", "--config", f"{CRATE}/about.toml",
        "--manifest-path", f"{CRATE}/Cargo.toml", "--output-file", str(target), f"{CRATE}/about.hbs")
    # What cargo about writes when it finds no license file for a crate: the license without its copyright line.
    if "&lt;copyright holders&gt;" in target.read_text(encoding="utf-8"):
        raise ReleaseError(f"a license in {target} names no copyright holder; add a clarification to {CRATE}/about.toml")


def check_package(windows_only: bool) -> None:
    """Fails on a missing or unexpected binary, such as a mod's or Harmony's assembly."""
    expected = {"1.7/Assemblies/Providence.dll", "1.7/Assemblies/Void.dll"}
    for project in (ROOT / "src/Providence.Compat").glob("*/*.csproj"):
        expected.add(f"1.7/Compat/{project.parent.name}/Assemblies/{project.stem}.dll")
    for platform in ["win-x64"] if windows_only else NATIVES:
        expected.add(f"Native/{platform}/{NATIVES[platform]}")

    actual = {
        path.relative_to(MOD).as_posix()
        for folder in ("1.7", "Native")
        for path in (MOD / folder).rglob("*")
        if path.is_file()
    }
    if actual != expected:
        missing = ", ".join(sorted(expected - actual)) or "none"
        extra = ", ".join(sorted(actual - expected)) or "none"
        raise ReleaseError(f"the package is wrong. Missing: {missing}. Unexpected: {extra}")


def zip_package(version: str) -> Path:
    target = DIST / f"Providence-{version}.zip"
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as archive:
        for path in sorted(MOD.rglob("*")):
            if path.is_file():
                archive.write(path, path.relative_to(DIST).as_posix())
    return target


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--publish", action="store_true")
    parser.add_argument("--allow-dirty", action="store_true")
    parser.add_argument("--windows-only", action="store_true")
    args = parser.parse_args()
    if args.publish and (args.allow_dirty or args.windows_only):
        parser.error("--publish cannot be combined with --allow-dirty or --windows-only")

    version = ElementTree.parse(ROOT / "data/Providence/About/About.xml").findtext("modVersion")
    try:
        if not args.allow_dirty and output("git", "status", "--porcelain"):
            raise ReleaseError("there are uncommitted changes; commit them, or use --allow-dirty")
        commit = output("git", "rev-parse", "HEAD")
        if args.publish and not output("git", "branch", "--remotes", "--contains", commit):
            raise ReleaseError("the current commit is not pushed")
        artifacts = {} if args.windows_only else find_artifacts()

        run(sys.executable, str(ROOT / "scripts/fetch_compat_refs.py"))
        build(args.windows_only)
        fetch_natives(artifacts)
        write_notices()
        check_package(args.windows_only)
        package = zip_package(version)
        print(f"\nPackaged {version}: {package}")

        if args.publish:
            tag = f"v{version}"
            run("gh", "release", "create", tag, str(package), "--draft", "--target", commit,
                "--title", tag, "--generate-notes")
    except ReleaseError as error:
        print(f"release: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
