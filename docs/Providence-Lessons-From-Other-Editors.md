# Providence: lessons from other pawn editors

Notes from reading the decompiled source of **Pawn Studio**, **Prepare Carefully (PC)** and **Character Editor (CE)**, compared with **Providence** and, more lightly, **Pawn Editor**. Based on reading source only; nothing was run in-game.

Locations (all under `Documents\Projects\CSharp\`): `PawnStudio`, `Prepare Carefully`, `Character Editor`, `providence`, `pawn-editor`.

## Licence warning

- **Pawn Studio**: all rights reserved. Its `LICENSE.txt` forbids re-uploading, modifying or reusing any part. Take ideas only, never code.
- **Character Editor**: no licence found. Treat as all rights reserved.
- **Prepare Carefully**: MIT. Code can be read, adapted and credited.
- Keep the decompiled copies clearly separate from anything shipped.

## Snapshot

| | Pawn Studio | Providence | Pawn Editor | Prepare Carefully | Character Editor |
|---|---|---|---|---|---|
| Size | ~32k lines, 136 files | ~10.6k lines, 135 files, plus ~6.2k Void UI and a Rust layout lib | ~12.6k lines, 76 files | ~33k lines, 258 files | ~43k lines, 118 files |
| Scope | Pawns, crew, family, animals, scenario | Any object: pawns, things, hediffs, factions, maps, world | Pawns, factions, animals, mechs | Starting colonists, gear, relationships, budget | Nearly everything, in-game spawning and map edits |
| UI | Immediate mode | Retained tree, native (Taffy) layout | Immediate mode | Immediate mode, panels | Immediate mode, static helpers |
| Extension | XML Defs plus public API | Reflection-found `SectionWorker` and `ObjectLayout` | Defs | None | None |
| Persistence | Hand-rolled XML per section | Vanilla Scribe, isolated load | Own system | Versioned records (V3 to V5) | `*`-delimited string |
| Translate() calls | ~1000 | ~12 | yes | ~326 | ~156 |
| Tests | In-game `SelfTest` (~2k lines) | Headless, via `-ProvidenceTests` | none seen | none found | none found |

## Where Providence is already strong

- **UI performance.** Retained tree with native layout and a measured benchmark (`native/void-native/BASELINE.md`). Pawn Studio recomputes heights and draws everything every frame.
- **Persistence.** Plain Scribe, `IsolatedLoader` (references outside the file load as null), `PresetSanitizer` (strips world-tied data), `PawnFixup` and ID renumbering only for loaded objects. Presets are portable between worlds. This is better than every other editor reviewed.
- **Scope.** Explorer, history stack and breadcrumbs across all object types.
- **Code hygiene.** About a third the size of the others, small section classes, declarative layout tree.
- **Headless tests.** CI-friendly, unlike the others.
- **DeathGuard.** Predicts fatal edits using vanilla `ShouldBeDead` and asks first. No other editor reviewed has this.
- **Small Harmony footprint** (two patch files). CE patches about fifteen game methods, including shaders and gene add/remove; avoid going that way.

## Lessons to take (ordered by value)

1. **Guard wrapper around section workers** (Pawn Studio `GuardedSection`, `GuiGuard`).
   - Try/catch around height, draw, save and load.
   - Inline error notice instead of a broken window; auto-disable after 3 consecutive failures; reset when the window reopens.
   - Snapshot and restore GUI state after a throw (colour, font, anchor, enabled, scroll views, clip groups). For Void, the equivalent is unwinding the tree state.
   - Log once per section, not every frame.
   - Fits directly into `SectionWorker.For()`.
2. **"Why not" fit rules** (Pawn Studio `DefFit`, PC `Provider*` and `Filter*`).
   - Show why an option is unavailable instead of hiding it or letting the user break the pawn: race restrictions, androids, style tags, implant recipes, backstory skill conflicts.
   - Expose a registration point (`RegisterRule(id, (pawn, def) => reason)`) so other mods can veto.
   - Split into small providers and filters (PC style) rather than one 1.5k-line file.
   - Probably the biggest quality gap in day-to-day use.
3. **Stable public API.** Pawn Studio has an `ApiVersion`, `minApiVersion` on defs, and events (`PawnChanged`, `StudioOpened`, `StudioClosed`, `CharacterSaving`, `CharacterLoaded`). A subscriber that throws 3 times is dropped with a clear log line pointing at the offending assembly. Bad defs produce specific error messages.
4. **Compatibility modules.** Priority: Humanoid Alien Races, Facial Animation, Rimbody, RimTalk, Gradient Hair, Vanilla Skills Expanded passions, Trauma and Integrity. Colour or label items by source mod (`ModOrigin`). Pawn Editor already has HAR, VSE and Facial Animation modules to compare against.
5. **Transactional Confirm and Cancel.** Pawn Studio's `EditSession` snapshots a section through its own `Save()` and restores with `Load()` on Cancel. Undo falls out of the persistence format almost for free. Providence only has this in the picker and colour windows.
6. **Harden preset file handling.**
   - Atomic writes (temp file then swap).
   - Trash folder with restore and pruning.
   - Filename sanitising, including reserved names.
   - Format version plus an "unknown data" report on load.
   - A load report (`PresetReport`) listing warnings and missing defs.
7. **Version custom preset data from day one** (PC `PresetLoaderV3/V5`). Providence's Scribe approach inherits vanilla tolerance, but any custom data should carry a version. Never use CE's delimited-string approach.
8. **Startup patch audit** (PC `HarmonyPatches/Main.cs`). After patching, assert the expected set of methods is patched and warn loudly if not. Cheap early warning when RimWorld updates. Pawn Studio's `PatchList` does a gentler version: warn and disable just that feature.
9. **Loop and flicker protection** (Pawn Studio `PawnRefresh`). Detect repeated refresh calls for one pawn across frames with no user input, and stop the loop with a one-time warning plus stack trace.
10. **Localise early.** Providence has about 12 `Translate()` calls against ~1000 in Pawn Studio. Retrofitting gets expensive.
11. **Intent model for a starting-setup mode** (PC). If Providence ever edits pawns at game setup, PC's approach is safest: edit a `CustomizationsPawn` data model, then regenerate or apply to the `Pawn` through a customizer, with a mapper going the other way. Do not mutate live setup pawns.
12. **Small quality-of-life items.** Remember window layouts per window key. Lockable sections that survive a reroll. Multi-select with Ctrl and Shift click and keyboard shortcuts. A trashcan for deleted saves.
13. **Use `GUIUtility.systemCopyBuffer`** for the clipboard, not P/Invoke into `user32.dll` like CE.

## Domain features Providence lacks (only if wanted)

- Family tree, family builder, birth-date cascades, links to world pawns such as faction leaders (Pawn Studio; PC does parent/child groups with temporary and hidden pawns).
- Children and babies: ages from 0, growth tiers, learning.
- Crew placement (party, left behind, world), a crew skills table, point budget (Pawn Studio, PC `CostCalculator`).
- Outfit manager, try-on, dye, saved outfits.
- Animals with quantity, bond, training; scenario and arrival editing.
- Spawning things and buildings, map size, scenario parts (CE).
- Character-select screen with portraits (Providence already has preset thumbnails).

## What not to copy

- **Immediate-mode, per-frame height computation.** Pawn Studio caps `GetHeight` at 12000 and checks for NaN, a sign of past trouble.
- **Giant files and god classes.** CE: `CEditor.cs` 6.8k lines, `1Labels.cs` 5k, `SZWidgets.cs` 2.2k, `ThingTool.cs` 2.1k. Pawn Studio: several files of 900 to 1400 lines (`Section_Health`, `Dialog_Profiles`, `DefFit`).
- **Hand-rolled per-section XML** (Pawn Studio) or **delimited strings** (CE). Scribe is better.
- **Reflection into Unity or RimWorld internals** (`GuiGuard` reaching `GUIClip.Internal_GetCount` and `mouseOverScrollViewStack`). Fragile across versions; if copied, make it fail soft.
- **Global Harmony patches for convenience** (CE: skin shader, gene add/remove, age tracker recalculation). They conflict with other mods.
- **Mod-specific constants in core code** (CE hardcodes xenomorph, yautja, zombie, and so on). Keep these in compat modules.
- **Mapper and customizer duplication.** PC must update model, mapper and customizer for every new pawn feature.
- **Per-version DLL forks** (CE ships v1.0 to v1.7). A maintenance burden.

## Per-project notes

### Pawn Studio (AqueousFish, v1.22.6, RimWorld 1.6 and 1.7)
- Replaces the "Create characters" screen with one dark editor; also works in-game.
- `StudioTabDef` and `StudioSectionDef` (XML Defs) with `workerClass`, `column`, `order`, `lockable`, `requiredMods`, `visibleIn`, `minApiVersion`. `StudioRegistry` validates and orders them, skipping bad defs with warnings. A built-in `PS_AddonData` section collects other mods' saved data.
- `StudioContext` holds mode (setup versus in-game), crew, extras and locks.
- Harmony footprint is modest (about 9 patches via `PatchList`, each wrapped in error handling and treated as optional).
- `SelfTest` runs inside a live game when `selftest.flag` exists in the config folder. It covers guards, API hooks, a fit sweep, lists, hediffs, xenotype cycle, skin, ages, save/load, deceased pawns, family, factions, crew slots, passions and the window.
- Strongest ideas: guard layer, API contract, `DefFit`, session undo, save hygiene.

### Prepare Carefully (EdB, MIT, up to 1.6)
- Layered: `Provider*` (what is valid) → `Customizations*` model → `PawnCustomizer` and `MapperPawnToCustomizations` → `Panel*` UI, driven by `Controller*` and a `ModState` object.
- Versioned save records (`SaveRecord*V3/V4/V5`) with matching loaders and a `PresetLoaderReport`.
- `CostCalculator` for the point budget; `ManagerRelationships` with hidden and temporary pawns for family.
- `ProviderAlienRaces` reflects into HAR; `Reflector*` classes wrap private game members.
- Two Harmony patches plus a button patch, with a startup check.
- Strongest ideas: intent model, providers and filters, versioned loaders, patch audit. Weakness: starting pawns only, no error boundary, no tests.

### Character Editor (void, v1.7.1, RimWorld 1.0 to 1.7)
- Static `CEditor` plus about 50 `*Tool` static classes (`ThingTool`, `HealthTool`, `XenoTool`, `ApparelTool`, ...). Settings via `XSetting<T>`.
- Slot-based presets stored as delimited strings; capsule presets that also place pawns.
- Edits pawns in-game; spawns things and buildings; changes race; map size slider; custom scenario parts (`ScenPart_*Extra`); its own building defs.
- About 15 Harmony patches; shader and gene patches are global.
- Strongest ideas: breadth and in-game reach. Weakness: structure, safety, maintainability.

### Pawn Editor (existing, in `pawn-editor`)
- Tabs for humanlike, animals and mechs, NPC faction and player faction; `ModCompat` for HAR, VSE and Facial Animation; a `ReferenceManager` and save/load patches.
- Useful as a comparison for compat modules and faction editing.

## Suggested next steps for Providence

1. `GuardedSectionWorker` wrapper (try/catch, notice, auto-disable, state unwinding).
2. Fit-rule registry with human-readable reasons and a first set of rules (race, androids, style tags, implant recipes).
3. Compat modules: HAR first, then Facial Animation, Rimbody, RimTalk, Gradient Hair.
4. Preset hardening: atomic writes, trash and restore, format version, load report.
5. Public API v1: version constant plus a few events with error-isolated subscribers.
6. Section-level Confirm and Cancel using snapshots.
7. Localisation pass: move user-facing strings to keyed translations.
8. Optional: startup patch audit and refresh-loop detection.

## Open questions

- Is a "starting setup" mode in scope, or does Providence stay an in-game and explorer tool? That decides whether the PC intent model matters.
- Should Providence's extension story stay reflection-only, or move to versioned Defs so other mods can add sections without a C# dependency?
- How much compat is worth carrying versus asking addon authors to supply it via the API?
