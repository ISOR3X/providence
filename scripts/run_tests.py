"""Builds Providence, runs the in-game tests unattended and prints the result. Exits 0 when all passed.

    uv run scripts/run_tests.py [--filter TEXT] [--save NAME] [--timeout SECONDS] [--no-build] [--no-dlc]
    uv run scripts/run_tests.py --render SECTION [--set FIELD:VALUE] [--size WxH] [--out FOLDER]

--filter     Only the suites or tests with this text in their name (persistence, handlers, style, or part of a test
             name).
--save       The save to load; the tests need a map with colonists, animals and items. Spaces are fine.
--timeout    Kills the game if it has not finished by then.
--no-build   Skips the build, to run what is already deployed.
--no-dlc     Runs with only the game, Harmony and Providence active, on a generated quick test map (--save is not
             used: a save made with DLCs does not load without them). Your own mod list and saves are left alone.
--render     Instead of the tests, draws the section with this label (as in the editor, such as Styling) to a PNG and
             prints where it is. Nothing is hovered or clicked. Works with --no-dlc.
--set        With --render, sets a private field of the section first, such as _tab:Hair. Can be repeated.
--size       With --render, the room the section is given. Default 700x500.
--out        With --render, the folder for the PNG. Default: a new folder in the temp folder.

Exit codes: 0 all passed, 1 some failed, 2 build failed, 3 the game timed out or wrote no result.
Only the standard library is used.
"""

import argparse
import os
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ElementTree
from pathlib import Path

DEFAULT_MODS = r"C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods"


def no_dlc_folder(repo: Path, user_data: Path) -> Path:
    """A save data folder of its own whose mod list has no DLC."""
    folder = Path(tempfile.mkdtemp(prefix="providence-nodlc-"))
    config = folder / "Config"
    config.mkdir()
    prefs = user_data / "Config/Prefs.xml"
    if prefs.exists():
        shutil.copy(prefs, config)

    about = ElementTree.parse(repo / "data/Providence/About/About.xml")
    mods = ["brrainz.harmony", "ludeon.rimworld", about.findtext("packageId")]
    # Expansions the game does not know yet it switches on by itself.
    expansions = [f"ludeon.rimworld.{name}" for name in ("royalty", "ideology", "biotech", "anomaly", "odyssey")]
    items = lambda ids: "".join(f"<li>{i}</li>" for i in ids)
    (config / "ModsConfig.xml").write_text(
        f"<ModsConfigData><activeMods>{items(mods)}</activeMods>"
        f"<knownExpansions>{items(expansions)}</knownExpansions></ModsConfigData>",
        encoding="utf-8",
    )
    return folder


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--filter", default="")
    parser.add_argument("--save", default="New Arrivals2")
    parser.add_argument("--timeout", type=int, default=300)
    parser.add_argument("--no-build", action="store_true")
    parser.add_argument("--no-dlc", action="store_true")
    parser.add_argument("--render", metavar="SECTION")
    parser.add_argument("--set", action="append", default=[], metavar="FIELD:VALUE")
    parser.add_argument("--size", default="700x500")
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()

    repo = Path(__file__).resolve().parent.parent
    mods = Path(os.environ.get("RIMWORLD_MODS_PATH") or DEFAULT_MODS)
    exe = mods.parent / "RimWorld.exe"
    user_data = Path.home() / "AppData/LocalLow/Ludeon Studios/RimWorld by Ludeon Studios"

    if not args.no_build:
        # The solution, not just Providence: the compat assembly is deployed beside it and has to build too.
        build = subprocess.run(
            ["dotnet", "build", str(repo / "Providence.sln"), "-c", "Release", "--nologo", "-v", "q"],
            env={**os.environ, "SkipVoidNative": "true"},
        )
        if build.returncode != 0:
            print("Build failed.", file=sys.stderr)
            return 2

    scratch = no_dlc_folder(repo, user_data) if args.no_dlc else None
    result = (scratch or user_data) / "VoidTests.txt"
    result.unlink(missing_ok=True)

    # -NoWindow fires the GUI events the tests step from; -Headless fires none. subprocess quotes the save name's
    # space itself.
    game_args = [str(exe), "-NoWindow", "-VoidTests"]
    game_args += ["-quicktest", f"-savedatafolder={scratch}"] if scratch else [f"-VoidTestsSave={args.save}"]

    out = None
    if args.render:
        out = (args.out or Path(tempfile.mkdtemp(prefix="providence-render-"))).resolve()
        game_args += ["-VoidTestsFilter=sectionpng", f"-VoidRender={args.render}", f"-VoidRenderDir={out}",
                      f"-VoidRenderSize={args.size}"]
        if args.set:
            game_args.append(f"-VoidRenderSet={';'.join(args.set)}")
    elif args.filter:
        game_args.append(f"-VoidTestsFilter={args.filter}")

    game = subprocess.Popen(game_args)
    try:
        game.wait(timeout=args.timeout)
    except subprocess.TimeoutExpired:
        game.kill()
        print(f"The game did not finish in {args.timeout} s and was killed.", file=sys.stderr)
        return 3

    if not result.exists():
        print(f"The game exited without writing {result}.", file=sys.stderr)
        return 3

    lines = result.read_text(encoding="utf-8-sig").splitlines()
    print("\n".join(lines))
    if scratch:
        shutil.rmtree(scratch, ignore_errors=True)
    if out:
        for png in sorted(out.glob("*.png")):
            print(png)
    return 0 if "ALL PASSED" in lines else 1


if __name__ == "__main__":
    sys.exit(main())
