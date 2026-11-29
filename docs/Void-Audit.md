# Void audit

Audited at `13dbcd7` (2026-11-29). Scope is Void and `void_native`; Providence is only used as evidence of how the
API is used.

**How far each claim goes.** "Read" means it follows from the code but was not reproduced in the game. "Measured"
names the measurement. No Void or Providence code was changed.

## Decisions (2026-11-29)

Where these differ from the text below, these apply.

- `OnHover` and `Tooltip` stack. `OnClick` stays single.
- Styles go on the node (3.3), after inherited text style. `Style` stays for shared presets.
- `UIBranch` becomes a `ref struct`, if hot reload and the existing call sites allow it.
- Builders keep lambdas; no `.Child()` style API.
- `Button` gets an optional content slot. No `Pressable`.
- `LabeledWidget`, `LabeledSlider` and `LabeledCheckbox` move into Void, as `FormField` and its wrappers, with the
  same behaviour for now. `FormField` keeps `onClick`.
- Keyboard focus navigation is dropped for now.

## Status

Done on `refactor/void-audit`:

- Bugs 1-8 and the smaller items under section 1. Bug 1 (focus names) has no test of its own, nor have the measure
  environment and unsettled `Auto` layouts. Making `UIBranch` a `ref struct` turned up four captured outer branches in
  Providence.
- `GUIColor` and `LeafContext` are structs. Text, icons and backgrounds are painted from data, without closures.
- Stacking `OnHover` and `Tooltip`, `UINode.Paint`, the `Button` content slot, `FormField` in Void, `Action<ClickEvent>`
  everywhere, `rowNode`/`itemNode`, `UINode` from `Table` and `Collapsible`, `InputNumber` steps.
- Both `Table` overloads paint and sort alike (`TableOptions.PaintRows` turns painting off). Kept two overloads
  instead of one.
- Inherited text style, and the `StyleBuilder` methods on nodes. Cached styles are frozen, lengths are whole pixels.
- `Overflow.Hidden`/`Clip` clip, and `UINode.Overlay` draws a subtree above the rest. An overlay does not leave the
  window, does not flip or anchor itself, counts towards the scroll size of a view it is in, and is gone while the node
  it is in is scrolled out of sight.
- Typed state and context. With debug drawing on, a warning for state that only a node's position identifies.
- Found on the way: hiding an event inside a clip that does not hold the mouse wrote `Ignore` back, losing the click
  for everything outside it.

Allocations per frame in the bench, from the start of this work to its end: 30x6 grid 47 to 10 KB, 120x6 grid 185 to
36 KB, editor general 191 to 151 KB, editor appearance 251 to 181 KB.

Open:

- Deferred until the components get another look (2026-11-30): `ui` slot arguments (Nuxt UI style, as node
  modifiers), dropping the `style` arguments, and `Table` no longer predicting from `style` whether its rows scroll
  (reserve the scrollbar space always, or follow the last layout). Until then, size a `Table` through `style`.
- Providence still passes inline `Style` objects, so the editor's style allocations stay until call sites move to node
  modifiers.
- Which components take `color`, `variant` and `size`.
- `Style` still holds layout and paint, and its equality covers layout only (3.2, item 3).
- Not checked by eye. Hot reload with `ref struct UIBranch` is unchecked: the repository has no hot reload reference to
  build with.

## Verdict

The architecture is sound. Rebuilding a description every frame, reconciling it natively and reading back one rect per
node is the right design for IMGUI over game data that changes without telling anyone. Do not replace it, and do not
move the FFI boundary.

The weak points are in the layer around it:

1. **Allocations on the C# side**, which is where the frame time goes. Layout is a small part of it.
2. **Identity and state rules** that fail silently, including one real bug in the inputs.
3. **Style semantics** that differ from the CSS they imitate (merge, overflow, text inheritance).
4. **Component signatures** that drifted apart.

## Numbers

In-game bench, `VoidBench.txt` of 2026-11-25 (.NET 10 runtime of this install). It predates the node-handler commits,
so re-run it before using it as a baseline.

| Scene | Frame, ms (vanilla) | Build | Native layout | Draw | Alloc per frame |
|---|---|---|---|---|---|
| 30x6 grid | 0.20 (0.12) | 0.07 | 0.01 | 0.12 | 47 KB |
| 120x6 grid | 0.70 (0.49) | 0.16 | 0.04 | 0.47 | 185 KB |
| Editor, general | 0.76 | 0.54 | 0.03 | 0.18 | 192 KB |
| Editor, appearance | 0.75 | 0.54 | 0.04 | 0.14 | 251 KB |

- Native layout is 3-18% of a frame. In the editor the managed build is about 70%.
- The general and appearance tabs allocate 11-15 MB per second at 60 fps. Build includes Providence's own game queries, so not all of it
  is Void's.
- Sampled bytes, grid: `Action<Rect>` 23-33%, one closure class (by its count, `Text`'s) about 17%, `LeafContext` 10-14%, `GUIColor`
  11-14%, `UIBranch` 5-7%.
- Sampled bytes, editor: `Void.Style` is the largest type on every tab (16-28%).

## 1. Bugs and traps to fix first

| # | Issue | Evidence | Fix | Effort |
|---|---|---|---|---|
| 1 | Inputs from one call site share a focus name | Read | Name the control after the node key | S |
| 2 | Component state is shared between repeated call sites | Read | Keep state on the component's own node | S |
| 3 | `Style.Merge` drops edges | Read | Merge padding, margin, inset and gap per edge | S |
| 4 | `Overflow.Hidden` / `Clip` do not clip | Read | Clip when drawing and hit testing, or remove the modes | M |
| 5 | A pressed node's key can be reused before release | Read | Add a generation to the slot and compare it | S |
| 6 | A captured outer `UIBranch` builds a corrupt identity | Read | Assert in debug, or make it a `ref struct` (see 3.3) | S |
| 7 | Built DLLs embed your Windows user path | Checked in both DLLs | `PathMap` for Release | S |
| 8 | `ComponentColor.Info.Text()` passes `255f` as blue | Read | `255f / 255f` | S |

**1. Focus names.** `Input` and `InputNumber` use `VoidInput_{key}`, where `key` is the sibling name (file and line),
not the node. In `PawnSection_Skills` every skill's `InputNumber` has the same name, although each sits in its own
parent. While one is focused, all report `isFocused`, so:

- the wheel over any other skill increments it without Ctrl (`IncrementWithScroll(r, value, isFocused, 5)`);
- clicking an input drawn *earlier* than the focused one can leave the typed value uncommitted, because the later one
  sees an already used event and still believes it is focused.

`Window_ColorPicker` passes `id: "h"`, `"s"`, `"l"`, which avoids it. Use the `UINode.Key` of the node: the draw
closure runs after `Div` returns, so it can capture it.

**2. Shared state.** `branch.UpsertState(key, ...)` stores on the *parent* under the sibling name. Two nodes from one
call site get different node keys but one state. The stateful `Collapsible` in a loop opens and closes all of them
together; `Input(autoFocus)`, `InputNumber` and `Splitter` follow the same pattern. This also removes the special case
in `NodeTable.Sweep` that deletes state from the parent.

**3. Merge.** `padding = padding ?? fallback.padding` replaces the whole `TaffyEdges`. A caller who sets only `PadTop`
over a base with `PadLeft`/`PadRight` loses both: unset edges have unit `None` and fall to Taffy's default, not to the
base. A table column `Style` with `PadTop` would drop the cell padding.

**4. Overflow.** Only scrolling nodes begin a clip (`DrawNodes`) and cut the hit area (`HitTest`). Children of a
`Hidden` node paint outside it and remain clickable. Note that a clip re-derives the mouse position, so the mask has
to be lifted around it as for scroll views.

**5. Pressed key.** `_pressed` holds `(key, button)`. If that node disappears between press and release and the free
list hands its key to a new node under the mouse, the new node gets a click it was never pressed with.

**6. Captured branch.** In `b.Div(c => b.Text("x"))` the node is placed inside `c` (frame order) but keyed under `b`
(`_key`). Nothing detects it.

**7. Paths.** `[CallerFilePath]` compiles the absolute source path into every call site. Add to
`Directory.Build.props`, for Release so Debug hot reload keeps real paths:

```xml
<PathMap>$(MSBuildThisFileDirectory)=/_/</PathMap>
```

Smaller, read only:

- `LeafContext` is a mutable record cached by reference in `NodeTable.Measure`; mutating a retained one is not seen.
  Make it a readonly struct.
- The measure hash covers text, font and wrapping, not UI scale or the tiny-font setting. After changing those,
  cached sizes may be stale. Clay has an explicit reset call for this. Not verified in game.
- If `Auto` scrolling has not settled after `MAX_AUTO_PASSES`, flags are updated but layout is not, and the next
  frame skips layout. Set a "dirty" flag when the loop runs out.
- An exception in `Build` clears the frame, so the window goes blank. Providence guards sections; Void does not.

## 2. Frame model: UITree and UIBranch

### Keep

- One native call per frame with flat pre-order arrays. Simple, cache friendly, easy to validate.
- Dense integer keys, so both sides index arrays.
- Skipping layout when nothing changed, with the measure cache keyed by content hash.
- Hit testing from the current frame's rects, with occlusion as data. This is better than Clay (hover from the last
  frame) and egui (interaction from the previous frame's output).

### Alternatives considered

| Alternative | Verdict |
|---|---|
| Retained widgets with invalidation (UI Toolkit, Vue style) | No. Game state changes without notifications. |
| Rebuild the Taffy tree natively on every changed frame | No. Measured below. |
| Move identity, state or hit testing into Rust | No. More FFI for work that is not the cost. |
| Current design | Keep. |

I expected a stateless native side to be a cheap simplification. It is not. Test: a scratch copy of the crate whose
baseline starts from a fresh `VoidTree` each frame, measure cache kept. Two runs each, in microseconds per frame:

| Scenario | 181 nodes, retained | 181 stateless | 2701 retained | 2701 stateless |
|---|---|---|---|---|
| Unchanged | 3-4 | 480-525 | 46-66 | 7300-8900 |
| One cell changes | 25-28 | 340-410 | 280-300 | 7500-9400 |
| Resize | 94-99 | 350-490 | 1400-1600 | 8200-8700 |
| Scroll a row | 270-320 | 300-340 | 4200-4700 | 8500-9000 |

A hash of the records could win back the unchanged row, but not the others. It would save perhaps 200 lines of
`tree.rs` and the key density rule. GPUI makes the same call: its layout engine now keeps Taffy nodes between frames
so that Taffy's cache can skip unchanged subtrees.

### Gaps

- **Layering.** Paint order is tree order. `Absolute` overlays only work if declared last (as `DevWindow` does with the
  settings panel), and they scroll and clip with their parents. Clay has floating elements with attach points and
  z-index; GPUI has `deferred` and `anchored`. When you need popovers or dropdowns, add one deferred pass: subtrees
  marked `Overlay` are drawn and hit tested after the rest. Pre-order keeps this cheap, since a subtree is a range.
- **Identity diagnostics.** Repeated call sites are told apart by occurrence, silently. State follows position on
  reorder (`List` without `itemKey`, `Table` without `RowKey`). In debug builds, warn when state is created on a node
  with occurrence above 0 and no explicit id. Clay and Dear ImGui style libraries report ID clashes.
- **Typed state.** State is keyed by string and cast. Key it by `(type, name)`, as GPUI keys element state by id and
  `TypeId`.
- **Context.** `Provide`/`Inject` use string keys, and a type mismatch reads as "not found". Key by type.
- **Virtualization.** Fixed row heights, positioned from the previous frame's scroll. Fine for current use, and the
  same trade-off as GPUI's `uniform_list`. Do not generalise it before something needs variable heights.

## 3. Style declaration

The Tailwind/GPUI naming, `Row()`/`Column()` starting points, nullable fields with a set mask, and interning to native
handles are all good. The problems are semantic.

### 3.1 Current costs and traps

- Each `Style` is roughly 400 bytes (a 300 byte `StyleDesc` plus fields). Providence writes about 200 inline
  `Row/Column/Box/Grid` styles at call sites against about 40 cached ones, so the cached style is not the natural path.
- Fluent calls mutate. "Never chain on a shared style" is only a comment.
- `Equals` ignores `color`, `font`, `anchor` and wrapping. Any dictionary or record keyed on a `Style` treats a red and
  a green style as one. `TableCellStyles` keys on `column.Style` this way; I found no visible effect today.
- Text properties do not inherit. `Button` reads `mergedStyle.color` and passes it down by hand, `Chip` does the same,
  and `LabeledWidget` builds label styles per combination.
- Native styles are never freed. Every distinct value (a splitter width, a `first * step` margin in a list) registers
  one for good. `Splitter` documents it and both Providence callers round to whole pixels, so growth is bounded there,
  but every new caller has to know.
- Adding a field touches `Style`, `Merge`, `StyleBuilder`, `StyleDesc`, the mask bits and `style::build`.

### 3.2 Short term

1. Per-edge, mask-driven `Merge`.
2. `Freeze()`: a frozen style throws on set. Freeze everything `StyleCache` returns.
3. Split layout from paint (`TextStyle`: color, font, anchor, wrap), so equality means one thing.
4. Inherit text style down the tree, resolved while drawing, like GPUI's text style stack.
5. Round lengths to whole pixels before interning, so callers do not have to.

### 3.3 Direction worth a spike: style the node, not a Style object

```csharp
b.Div(Content).Row(gap).Flex1().MinHeight(0f);
```

`UINode` modifiers write straight into a per-frame `StyleDesc` array. This is possible because styles are only read at
`Draw`. It removes inline `Style` allocations and most merging (a component sets its base, the caller's modifiers
override per field), and it reads like GPUI. `Style` stays for shared presets.

Constraints: it needs inherited text style first, because a component cannot read a color the caller sets afterwards;
leaf measure hashes must be computed when the frame is finished; and components that read `style.height` at build time
(`List`, `Table`) must keep taking it as an argument.

A related spike: `ref struct UIBranch`. `Action<T>` accepts ref structs on .NET 9 and later, so the allocation goes
away and capturing an outer branch (bug 6) becomes a compile error. Check hot reload and every place that stores or
captures a branch.

## 4. Components

### Methods or classes?

**Keep methods.** A node is built immediately, children included, so a class would be a throwaway parameter bag: more
allocation and more ceremony. GPUI's `RenderOnce` structs and egui's builder widgets work because the element is
consumed *after* it is configured. Here `UINode` already is the handle for configuring afterwards; extend it rather
than adding classes. Use a state class where state outlives the frame (`TableSortState`, `HorizontalListHandle`), as
you do.

### Signature drift

| Observation | Suggestion |
|---|---|
| `color`, `variant`, `size` are complete only on `Button`; `Soft` ignores `color` for its background | Decide which components take them, and make every combination mean something |
| `Button.onClick` is `Action<Rect>`, `OnClick` is `Action<ClickEvent>`, and a Button rejects a second handler | `Action<ClickEvent>` everywhere |
| `draw` exists on `Input`, `InputNumber`, `Tabs` only | One `UINode.Paint(...)` modifier |
| `Collapsible` and `Table` return `void` | Return `UINode` everywhere |
| `List` takes row callbacks; `HorizontalList` takes `itemNode` | `itemNode`/`rowNode` for both: handlers, hover and tooltip come free, and `List` loses four arguments |
| The two `Table` overloads differ in behaviour: one paints rows and sorts, the other does neither | One method plus `TableOptions`, with painting and sorting as visible options |
| `InputNumber` is `int` only, with a fixed Shift step of 5 | Add `step`; add a float form when needed |
| `Button` has no content slot, so `Chip` and others rebuild it | Optional `Action<UIBranch>` content |
| Docs in `Slider` and `Checkbox` point to `LabeledWidget`, which lives in Providence | Move it into Void as the form field (Nuxt UI's `FormField`); consider `Chip` too |

Suggested order for all of them: value, change callback, domain arguments, `disabled`, `size`, `variant`, `color`,
`style`, `id`, caller info.

The repeated preamble (`ResolveKey`, base style, merge) is worth one internal helper. The `[CallerFilePath]` and
`[CallerLineNumber]` pair is noisy but correct; a source generator would cost more than it saves.

### Allocation work, in order of value for effort

1. `GUIColor` as a `readonly struct`. A few lines, 11-14% of grid bytes.
2. `LeafContext` as a struct stored in the frame array. 10-14%.
3. `UIBranch` as a struct. 5-7%.
4. **Paint data instead of closures** for text, solid fills and icons: store `(kind, text or texture, color, font)` in
   the frame and let `UITree` paint it, like Clay's render commands. These are the most common leaves, and their
   closures are about 40-50% of grid bytes. `draw` stays for everything custom.
5. Styles (3.2 and 3.3), the main editor cost.

Re-run the bench after each. Items 1-4 are estimates from sampled shares, not measured savings.

## 5. Rust and C# balance

**The split is right.** Rust owns what is expensive and self-contained (Taffy, diffing, measure cache). C# owns what
touches Unity (text measurement, drawing, input) and closures. The boundary is narrow, generated, size checked and
batched; the crate's 22 tests pass.

- Moving more to Rust cannot reach the cost, which is C# allocation and drawing.
- Moving more to C# means giving up Taffy or going back to many calls across the boundary.
- Simplifying by giving up retention costs 5-30x on changed frames (section 2).

Simplifications that do not cost speed:

- Rounding styles before interning (3.2), which limits the one native table that only grows.
- Generate the `StyleDesc` field list, mask bits and C# accessors from one table, if you keep adding fields.
- The global `Mutex` around registries is only needed for Rust's static rules. It is harmless; leave it, and keep the
  rule that the measure callback never calls back in.

## 6. Compared with other frameworks

| Topic | Void | Clay | GPUI | Take |
|---|---|---|---|---|
| Frame | Redeclare, native diff | Redeclare and lay out (inferred from README) | Rebuild elements, reuse Taffy nodes | Keep |
| Identity | Call site and occurrence, optional id | Explicit string ids with index; duplicates misbehave | Element id path; location based `use_state` | Keep, add diagnostics |
| Element state | On node or parent, by string | By element id | By id and type | Own node, typed |
| Hover | Current rects | Last frame | Hitboxes | Keep |
| Style | Mutable class, merge | Plain config struct per element | Fluent on the element, per-field refinement | Style the node |
| Text style | Not inherited | Per text element | Inherited stack | Inherit |
| Hover styles | Written in `draw` | `Clay_Hovered()` while declaring | `.hover(...)`, `.active(...)` | Later: hover paint modifier |
| Overlays | Declare last | Floating, z-index | Deferred, anchored | Add a deferred pass |
| Clipping | Scroll views only | Clip elements | Content mask | Fix `Hidden` |
| Memory | GC objects per node | Fixed arena, no malloc | Element arena | Pool or store as data |

Sources: Clay's [README](https://github.com/nicbarker/clay) (partly summarised when fetched), the
[egui docs](https://docs.rs/egui/latest/egui/), and a local Zed checkout at `65bbc88` for GPUI.

Not worth copying: Clay's arena as such (C# structs in pooled arrays give most of it), egui's second layout pass, and
GPUI's three-phase `Element` trait, which would add much surface for little gain here.

## 7. Suggested order

1. Bugs 1, 2, 3, 5, 7, 8. Small and independent.
2. `GUIColor`, `LeafContext`, `UIBranch` structs; re-run the bench.
3. Component signature pass, while Providence is the only consumer.
4. Paint data for text, fills and icons.
5. Inherited text style, then the node styling spike.
6. Clipping, then the overlay pass when a feature needs it.

Void has no tests of its own on the C# side; they live in `Providence/Dev/Tests`. Add a test with each fix in step 1.
