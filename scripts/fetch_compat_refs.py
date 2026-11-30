"""Fetches the assemblies of the mods Providence has compat for into refs/, to read (decompile) while writing a compat.

The compat projects are compiled against them, and refs/ is not committed, so no one's assembly is redistributed.
compat/refs.json pins each file to a SHA-256, so every developer builds against the same version: the one the compat was
written against. A mod comes from one of two places:

    "github"    downloaded at a pinned commit, so the tested version stays available.
    "workshop"  copied from your subscribed Workshop copy, for a mod with no public repository. Only the version Steam has
                installed can be copied: once the mod updates, re-test the compat and update the hash. A copy already in
                refs/ is kept.

A mod you have subscribed to is compared with the pinned version either way, since the Workshop updates it without asking.

    uv run scripts/fetch_compat_refs.py [mod-id ...]

Only the standard library is used.
"""

import hashlib
import json
import os
import shutil
import sys
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MANIFEST = ROOT / "compat" / "refs.json"
REFS = ROOT / "refs"
WORKSHOP = Path(
    os.environ.get(
        "RIMWORLD_WORKSHOP_PATH",
        r"C:\Program Files (x86)\Steam\steamapps\workshop\content\294100",
    )
)


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def download(url: str, target: Path) -> None:
    target.parent.mkdir(parents=True, exist_ok=True)
    request = urllib.request.Request(url, headers={"User-Agent": "providence-fetch-compat-refs"})
    with urllib.request.urlopen(request, timeout=60) as response:
        target.write_bytes(response.read())


def source(mod: dict) -> dict:
    return mod["github"] if "github" in mod else mod["workshop"]


def copy_from_workshop(mod: dict, file: dict, target: Path) -> bool:
    installed = WORKSHOP / str(mod["workshopId"]) / file["path"]
    if not installed.is_file():
        print(f"  FAILED   {installed} is missing; subscribe to the mod, or set RIMWORLD_WORKSHOP_PATH")
        return False

    # Checked before copying, so that a file already in refs/ is never replaced by another version.
    actual = sha256(installed)
    expected = file["sha256"].lower()
    if actual != expected:
        print(f"  FAILED   SHA-256 of {installed} is {actual}, the manifest says {expected}")
        return False

    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(installed, target)
    print(f"  ok       {target.relative_to(ROOT)}")
    return True


def fetch(mod: dict) -> bool:
    ok = True
    for file in source(mod)["files"]:
        target = REFS / mod["id"] / Path(file["path"]).name
        expected = file["sha256"].lower()
        if target.exists() and sha256(target) == expected:
            print(f"  ok       {target.relative_to(ROOT)}")
            continue

        if "github" not in mod:
            ok = copy_from_workshop(mod, file, target) and ok
            continue

        github = mod["github"]
        url = f"https://raw.githubusercontent.com/{github['repo']}/{github['commit']}/{file['path']}"
        print(f"  fetching {url}")
        try:
            download(url, target)
        except OSError as e:
            print(f"  FAILED   {e}")
            ok = False
            continue

        actual = sha256(target)
        if actual != expected:
            target.unlink()
            print(f"  FAILED   SHA-256 is {actual}, the manifest says {expected}")
            ok = False
        else:
            print(f"  ok       {target.relative_to(ROOT)}")
    return ok


def report_workshop(mod: dict) -> None:
    """Says whether the subscribed copy is the version the compat was written against; it never fails the run."""
    workshop_id = mod.get("workshopId")
    if not workshop_id:
        print("  workshop: no workshop id in the manifest")
        return

    folder = WORKSHOP / str(workshop_id)
    if not folder.exists():
        print(f"  workshop: not subscribed ({folder} is missing); subscribe to test the compat in game")
        return

    for file in source(mod)["files"]:
        name = Path(file["path"]).name
        # A mod can ship the same file name for several game versions, so the pinned path goes first.
        installed = folder / file["path"]
        if not installed.is_file():
            installed = next(folder.rglob(name), None)
        if installed is None:
            print(f"  workshop: {name} is not in the subscribed copy")
        elif sha256(installed) == file["sha256"].lower():
            print(f"  workshop: subscribed copy is the tested version ({mod['testedAgainst']})")
        else:
            print(
                f"  workshop: subscribed copy differs from the tested version ({mod['testedAgainst']}); "
                "the compat may need updating"
            )


def main() -> int:
    mods = json.loads(MANIFEST.read_text(encoding="utf-8"))["mods"]
    wanted = set(sys.argv[1:])
    unknown = wanted - {m["id"] for m in mods}
    if unknown:
        print(f"No such mod in {MANIFEST.name}: {', '.join(sorted(unknown))}")
        return 2

    ok = True
    for mod in mods:
        if wanted and mod["id"] not in wanted:
            continue
        print(f"{mod['name']} ({mod['id']}, {mod['testedAgainst']})")
        ok = fetch(mod) and ok
        report_workshop(mod)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
