---
name: in-game-testing
description: Run Providence's and Void's tests in the real game, check behaviour without DLCs, and take pictures of editor sections to check how they look. Use before saying a change to Providence or Void works, after changing UI, and for anything DLC-gated.
---

# Testing in the game

`scripts/run_tests.py` builds the solution, starts RimWorld without a window, and exits when done. It deploys to the
game's `Mods` folder, so what the user plays next is your working copy. A run takes about a minute.

```bash
uv run scripts/run_tests.py                    # all tests, on the save "New Arrivals2"
uv run scripts/run_tests.py --filter placement # suites or tests with this text in their name
uv run scripts/run_tests.py --no-dlc           # only the game, Harmony and Providence
uv run scripts/run_tests.py --render Styling --set _tab:Hair --set _rotation:West --size 700x340
```

Only Python through `uv` is assumed. After a change to `native/void-native`, build once with `dotnet build` first:
the script skips the native build.

## Before a run

- Check that RimWorld is not already running (`tasklist`). The user may be playing: the build cannot replace loaded
  assemblies, and both games write the same `Player.log`.
- The game is muted by the test runner. Any other unattended harness has to do the same (`GameHarness.Mute()`).

## Which runs to do

- Any change: the plain run.
- Anything that touches a DLC's defs, textures or trackers, or saving and loading a pawn: `--no-dlc` as well.
  Trackers such as `pawn.genes` exist without their DLC, but reading from them can throw.
- Anything that changes how a section looks: `--render`, and look at the picture.

## Pictures of sections

`--render` takes the section's label as the editor shows it, and prints the path of the PNG. A wrong label lists the
labels there are.

- It draws for the first object the section is shown for (a colonist, then the map, faction, world, game, an item, a
  health condition). A section that needs another state needs a test of its own.
- `--set FIELD:VALUE` sets a private field first, for what only a click would change.
- It shows layout and drawing only. Clicks, hover and tooltips are not exercised, so say that they were not checked.

## When a run goes wrong

- Timeout or no result file: read `Logs/Player.log` under
  `%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios`. Check its `Command line arguments` line:
  a log without the test flags is from another launch.
- The game sits at the main menu: Providence is not in the active mod list, or the save did not load.
- `--no-dlc` plays a generated quick test map, which is different every time.
- `-Headless` fires no GUI events and `-mod=` ignores Workshop mods: use neither.
- `Mouse.IsOver` is false where tests draw, so tests cannot rely on it.

## Writing tests

Providence's suites are in `src/Providence/Dev/Tests/`, registered in `TestFixture`; Void's are in `src/Void/Dev/Tests/`.
A test fails on a failed `Expect`, an exception, or any error the game logs while it runs. Pass `NeedsPaint: true`
for a test that draws.
