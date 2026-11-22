"""Builds Providence, runs the in-game tests unattended and prints the result. Exits 0 when all passed.

    uv run scripts/run_tests.py [--filter TEXT] [--save NAME] [--timeout SECONDS] [--no-build]

--filter     Only the suites or tests with this text in their name (persistence, placement, explorer, or part of a
             test name).
--save       The save to load; the tests need a map with colonists, animals and items. Spaces are fine.
--timeout    Kills the game if it has not finished by then.
--no-build   Skips the build, to run what is already deployed.

Exit codes: 0 all passed, 1 some failed, 2 build failed, 3 the game timed out or wrote no result.
Only the standard library is used.
"""

import argparse
import os
import subprocess
import sys
from pathlib import Path

DEFAULT_MODS = r"C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--filter", default="")
    parser.add_argument("--save", default="New Arrivals2")
    parser.add_argument("--timeout", type=int, default=300)
    parser.add_argument("--no-build", action="store_true")
    args = parser.parse_args()

    repo = Path(__file__).resolve().parent.parent
    mods = Path(os.environ.get("RIMWORLD_MODS_PATH") or DEFAULT_MODS)
    exe = mods.parent / "RimWorld.exe"
    result = Path.home() / "AppData/LocalLow/Ludeon Studios/RimWorld by Ludeon Studios/ProvidenceTests.txt"

    if not args.no_build:
        # The solution, not just Providence: the compat assembly is deployed beside it and has to build too.
        build = subprocess.run(
            ["dotnet", "build", str(repo / "Providence.sln"), "-c", "Release", "--nologo", "-v", "q"],
            env={**os.environ, "SkipVoidNative": "true"},
        )
        if build.returncode != 0:
            print("Build failed.", file=sys.stderr)
            return 2

    result.unlink(missing_ok=True)

    # -NoWindow fires the GUI events the tests step from; -Headless fires none. subprocess quotes the save name's
    # space itself.
    game_args = [str(exe), "-NoWindow", "-ProvidenceTests", f"-ProvidenceTestsSave={args.save}"]
    if args.filter:
        game_args.append(f"-ProvidenceTestsFilter={args.filter}")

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
    return 0 if "ALL PASSED" in lines else 1


if __name__ == "__main__":
    sys.exit(main())
