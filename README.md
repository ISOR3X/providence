![preview](data/Providence/About/Preview.png)

# Providence - A RimWorld editor for pawns, things and more

A generic editor for multiple objects in the game; Pawns, maps, faction and more. 
Providence is a development tool first, and therefore requires Development mode to be enabled in game. Open the menu by selecting a suitable object and clicking the gizmo, or pressing the hotkey (`+` by default).

## Installation
Current recommended way of installing is to pick the latest GitHub release and unzip it into your RimWorld mod folder.

## Compatibility
### Supported mods
Providence has support for the following mods:
1. Vanilla Skills Expanded
2. Vanilla Ranching Expanded
3. Vanilla Factions Expanded: Pirates
4. Vanilla Factions Expanded: Empire
5. Facial Animations
6. Vanilla Quests Expanded: Ancients

### Adding support for your mod
Subclass either `SlottedSectionWorker`, or `SectionWorker` and add it to a `TabWorker`. For reference check out [the Compat package](src/Providence.Compat/)
