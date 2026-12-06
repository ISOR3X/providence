# Independent audit of Void and Providence

You are an experienced senior engineer doing an independent, critical audit of this repository. Your job is to
find real problems and judge the design, not to praise it. Do **not** modify any file in the repository: return
your report as your final message.

## What the repository is

A RimWorld 1.7 mod, in C# (.NET 10) plus a Rust crate, made of three layers:

- **Void** (`src/Void`): a UI library for the game's IMGUI. Each frame the UI is described with a fluent builder
  (`UITree`, `UIBranch`, `UINode`, in `Tree/`), flattened and sent in one call to a native library, which keeps the
  tree between frames, lays it out with Taffy (a CSS flexbox and grid engine), and hands back one rect per node. The C#
  side then draws, hit-tests and dispatches input. It also holds the components (`Components/`: `Button`, `Input`,
  `List`, `Table`, ...), the style system (`Styling/`: `Style`, `StyleBuilder`, `StyleCache`, text style), input
  handling (`Input/`), a component showcase (`Windows/`), and an in-game test harness and runner with Void's own tests
  (`Dev/`).
- **void-native** (`native/void-native`): the Rust crate (Taffy 0.14, `csbindgen` generating
  `src/Void/Native/NativeMethods.g.cs`). Reconciliation, layout, a measurement cache, style interning.
- **Providence** (`src/Providence`): an in-game editor for pawns, things, factions, the world and more, built on Void.
  Its pieces: `Sections/` (the editable pieces), `Workers/` (`SectionWorker`, `TabWorker`, `ExtensionPoint`,
  `SectionGuard`), `Editor/Layout` (layout nodes, slots), `Layouts/Tabs` and `Layouts/Panels` (how each kind of object
  arranges its tabs), `Persistence` (saving and loading pawn presets), `Harmony/`, `Explorer/`, `Table/`, `Windows/`,
  and an extension model for other mods (sections, slots, layouts, extension points).
- **`src/Providence.Compat/*`**: one assembly per supported mod (FA, VEF, VFEE, VFEP, VQEA, VSE), compiled against that
  mod's own DLL and loaded only when the mod is active. `compat-refs.json` (repository root) and
  `scripts/fetch_compat_refs.py` fetch those assemblies into `refs/`, which is not committed.

Read `README.md` and `docs/` first. Read `docs/Void-Audit.md` **after** you have formed your own first impression of
each area, and treat it as a set of claims to verify, never as ground truth: it was written by the same people (and
AI) who wrote much of the code, so check whether its "done" items really hold, and whether it missed things. Some of
its file paths are from before the code was reorganized.

## Your environment and its limits

- You have the repository, but probably not the game, the game's assemblies, a decompilation of them, or the other
  mods. You cannot run the in-game tests (`scripts/run_tests.py` needs the game) or the bench. You may be able to run
  `cargo test` in `native/void-native` and, if the NuGet reference packages restore, `dotnet build Providence.sln -c
  Release` with `SkipVoidNative=true`. Try, and report what you could and could not run.
- You cannot compare with other mods. For design comparisons use your knowledge of other frameworks (for example
  Clay, GPUI, egui, Dear ImGui, Flutter, Nuxt UI, other users of Taffy), and say when you rely on memory rather than
  something you read.
- The installed game runs on **Waylith**, a .NET 10 reimplementation of `UnityEngine` and not stock Unity: some of its
  APIs are stubs, and behaviour differs (for example `GUI.BeginScrollView` keeps a fixed 16px scrollbar whatever styles
  it is given). Do not assume stock Unity behaviour; where a finding depends on engine behaviour, say it is unverified.
- Distinguish **verified** (you read the code path and are sure, or you ran it) from **inferred** (plausible, but you
  could not confirm). Never present an inference as a fact.

## Deliberate choices: do not report these as problems

- The editor is a developer tool: its entry points are dev-only and hard-coded English labels are intentional for now.
- No undo stack, no keyboard focus navigation, and categories are not shown as tabs of a fixed set (rejected on
  purpose).
- Breadcrumbs copy Windows File Explorer, and `SectionWorker_Links` ("View: X") are placeholders.
- The audit's deferred items (`ui` slot arguments, dropping `style` arguments, `Table` predicting its scrollbar from
  `style`, moving Providence call sites to node styling, `color`/`variant`/`size` across components, splitting `Style`
  into layout and paint) are known. You may say whether the *plan* for them is sound, but do not count them as new
  findings.
- Only a Windows build of the native library is produced for now, and there is no CI.

You **may** question anything else, including the architecture the audit decided to keep.

## Areas to audit

Cover all fifteen. For each, give a verdict, the evidence, and what you would change. Prefer depth on the areas where
you find real problems over evenly thin coverage.

1. **Taffy integration.** How well is Taffy hooked in? The frame description and flat pre-order records, key
   identity and reuse, the native reconciliation and removal, the measure callback and its cache, the "Auto" overflow
   emulation and its passes, absolute rects and scroll coordinate spaces. Is the amount of work in Rust vs C# right?
   Is anything duplicated or fragile between the two sides? Is the boundary safe (unsafe code, pinned memory, ABI
   versioning and checks, panic handling, the global mutex, the callback re-entrancy rule, error paths)?
2. **Mod expandability.** How easily can another mod extend Providence: add sections, tabs, slots, layouts, extension
   points, table columns, pickers? Walk through what a third-party author must write, how discovery works
   (reflection), and what happens when their code throws, is missing, or targets another version. Judge the public
   surface: what is accidentally public or internal, and what would be painful to change once others depend on it.
3. **Tabs, sections and layout code.** `TabWorker`, `SectionWorker` and `SlottedSectionWorker`, `LayoutContainer`,
   `LayoutBranch`, `LayoutNode`, `Slot`/`SlotHost`, `SectionGuard`, the per-object layouts under `Layouts/`, and how a
   tab is assembled and drawn. Is it easy to follow and to extend? Are there hidden ordering, identity or caching
   assumptions (for example layouts described once and reused)?
4. **Component architecture.** Components are extension methods on a `ref struct` branch. Judge: argument conventions
   and consistency, how state is kept (per node, by type and name), identity (`[CallerFilePath]`/line keys, explicit
   ids, occurrence), composition (content slots, node handlers, `Paint`), and whether a third party could write a
   component without the quirks. Consider alternatives (class-based, struct builders, retained widgets) and say if the
   current choice is right.
5. **Tests.** Read all of them (Void's in `src/Void/Dev/Tests`, Providence's in `src/Providence/Dev/Tests`, Rust's in
   `native/void-native/src`). For each suite: does it test something that could realistically break, or does it mostly
   re-state the implementation, test its own helpers, or only check that nothing throws? What important behaviour has
   no test at all? Are there tests that cannot fail? Is the harness (events faked from inside a real paint pass) sound,
   and what are its blind spots?
6. **Mod compatibility architecture.** Per-mod assemblies compiled against the mod's own DLL and loaded through load
   folders only when the mod is active, with references fetched by script and pinned in `compat-refs.json`, versus
   reflection, soft references, Harmony patches by name, or interfaces/extension points the other mod would implement.
   Judge robustness against the other mod changing, being absent or being a different version; build reproducibility
   without the refs; licensing and distribution of those references; and how much work each new compat costs.
7. **The three simplify checks, over the whole repository.** (a) *Simplification*: code that is more complicated than
   its job, duplicated, dead, or has unused flexibility. (b) *Efficiency*: needless work, allocation or repeated
   computation on hot paths. (c) *Altitude*: things done at the wrong level of abstraction, such as a component
   reaching into internals, policy living in a mechanism, a general facility that is really one caller's special case,
   or code in Void that belongs in Providence and the reverse. Give concrete locations.
8. **Frame model and input.** `UITree`/`UIBranch`/`UINode`/`NodeTable`/`FrameBuffer` and `Input/`: what a build is, when
   it is skipped and rebuilt, how identity and state survive (and fail to survive) across frames, key reuse, one-frame
   lag, hit testing and occlusion, the mouse masking hack, scroll views and the wheel latch, clipping, overlays, click
   dispatch. Look hard for lifecycle and ordering bugs.
9. **Safety of editing the game.** Providence changes live game objects and saves them. Find edits that can corrupt a
   save, leave the game in an inconsistent state, leak or duplicate objects and ids, break references (factions,
   possessions, hediffs, ideology, genes), or behave differently on loaded saves. Review preset save and load
   (`src/Providence/Persistence`), `DeathGuard` and similar guards, and anything that touches world state. Also review
   file and XML handling for malformed or hostile input.
10. **Game integration.** Harmony patches and hooks: how many, how they are written, how robust they are to game
    updates and other mods, prefix versus postfix choices, anything transpiling. Startup, mod load order and
    dependencies, what the mod does at load time, and its footprint on the running game when the editor is closed.
11. **Failure handling.** Exceptions in builds, draw callbacks, handlers and measure callbacks, the native library
    failing to load or being the wrong version, a section that throws, a mod missing. What does a player see and what
    reaches the log? Is anything swallowed silently, logged every frame, or able to leave the UI half built or an IMGUI
    clip stack unbalanced?
12. **Build, deploy and release.** The csproj files and props, the Cargo build and its hooks into MSBuild, deploy
    targets that copy into the game folder, platform coverage (only Windows is built), version and ABI handling,
    generated files, `.gitignore` choices, the compat refs flow, and whether test, bench and dev code ship to players.
    Would a clean checkout build on another machine?
13. **Public API and documentation.** Naming and consistency across Void's API, XML doc accuracy, comments that are
    stale or wrong (check claims about runtime, threading, behaviour), and whether `README.md` and `docs/` match the
    code. Would a new contributor understand how to add a component, a section or a tab from the docs alone?
14. **Performance.** Per-frame cost and allocation on the build, resolve, layout and draw paths. The bench in
    `src/Providence/Dev/Bench` and `native/void-native/BASELINE.md` give numbers; judge whether they measure what
    matters, whether the claims made from them hold, and where the next real costs are. Say which conclusions rest on
    measurements and which on reading.
15. **Styling API.** `Style`, `StyleBuilder`, `StyleCache<T>`, the `Styles` starting points (`Row()`, `Column()`,
    `Box()`), node styling (`UINode.EditStyle` and the builder methods on nodes), text style inheritance, freezing,
    whole-pixel rounding, interning in `StyleRegistry` and on the native side. A style is a large mutable object;
    written inline in a builder it is created and dropped every frame unless it is a `static readonly` or comes from a
    `StyleCache`. Judge the ergonomics against Tailwind and GPUI, the allocation cost, the traps (merging semantics,
    equality that ignores paint fields, mutation of shared styles, a registry that only grows), and whether there is a
    better shape (for example styling the node, interned handles, a value-type builder). Say what you would do and what
    it would cost.

## What to return

1. **Summary**: a paragraph on overall quality, then a table with one row per area: verdict (sound / sound with
   issues / needs work / unsound), confidence, and the main reason.
2. **Findings**, ordered by severity. For each: an id, the area number, a short title, severity (critical, high,
   medium, low, or nit), verified or inferred, evidence as `path:line`, the failure scenario or cost in concrete terms,
   and a suggested direction with a rough effort (small, medium, large). Prefer fewer, well-evidenced findings over a
   long list of vague ones, and do not pad with style opinions.
3. **What is good and should be kept**, with the reason, so strengths are not refactored away.
4. **Gaps in this audit**: what you could not check and what would need the game, the other mods or a runtime to settle.
5. **Top ten actions**, ordered by value over effort.

Be direct. If you think a decision in the repository or in `docs/Void-Audit.md` is wrong, say so and say why.
