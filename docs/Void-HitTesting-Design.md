# Void: hit-testing and node handlers (design)

Status: proposal, nothing implemented. Based on reading `src/Void/UITree.cs`, `UIBranch.cs`, `Native/FrameBuffer.cs`,
`native/void-native/src/tree.rs`, and GPUI (`crates/gpui/src/window.rs`, `elements/div.rs`) in a local Zed checkout.

## 1. Problem

Input is handled inside `draw` callbacks (`Widgets.ButtonInvisible`, `Mouse.IsOver`), so a node only learns about
the mouse while it paints, before anything drawn above it exists. `UITree.DrawNodes` works around it:

- `FindBlockerUnderMouse` finds the last `blocksInput` node under the mouse.
- Everything drawn before it gets `Event.current.mousePosition = (-10000, -10000)` and, for click/drag/wheel events,
  `type = Used`.
- The mask is lifted when the blocker is reached, but **only at the top level** (`_openScrollViews.Count == 0`),
  because inside a scroll view the mouse is in that view's coordinates, not the saved ones. So a blocker inside a
  scroll view cannot be unmasked, and the doc on `blocksInput` says "use it on a node that is not inside a scroll
  container".
- `drawAfter` exists so that a clickable row can see whether a child already took the event.

Only one call site uses `blocksInput` today (`DevWindow`), and `Chip`, `Button`, `ColorSwatch`, `LabeledWidget` and
`Carousel` each repeat the click/hover code in a `draw` lambda.

## 2. Goal

1. Handlers on nodes (`OnClick`, `OnHover`, `Tooltip`, `Occlude`) that do not need a `draw` lambda.
2. One definition of "which nodes are under the mouse", computed once per event, that understands scroll views,
   occluders and paint order.
3. Occlusion that also works for vanilla widgets still inside `draw` lambdas, including inside scroll views.
4. No allocation or per-node cost for nodes without handlers.

Non-goals for step 1: hover/active style variants, drag and drop, pointer capture, deferred (z-order) overlays,
keyboard focus. The data model below leaves room for them.

## 3. Model (borrowed from GPUI)

GPUI inserts a *hitbox* per interactive element while preparing to paint, in paint order. On a mouse event it
hit-tests that list **back to front once** against the *previous* frame's hitboxes and stores the result.
`is_hovered(hitbox)` is then a lookup. A hitbox with `BlockMouse` ends the walk, so everything behind it is not
hovered. Occlusion is data; no event is rewritten.

For Void:

- Paint order is the frame's pre-order index. A later index is on top. An absolute-positioned node is a normal node,
  so an overlay is simply a later node.
- The "hitbox list" is the interactive subset of `FrameBuffer`. It needs no extra pass over the tree to build.
- One `HitTest` per OnGUI call (cached while mouse position, build and scroll state are unchanged).

## 4. Data

### 4.1 FrameBuffer

A fifth parallel array, index `i` = node `i`:

```csharp
[Flags] internal enum Interact : byte
{
    None = 0,
    Click = 1,          // has an OnClick
    Hover = 2,          // has OnHover / OnHoverChanged / Tooltip: wants to know it is hovered
    Occlude = 4,        // BlockMouse: nothing earlier is hovered while the mouse is inside
    OccludeKeepScroll = 8, // BlockMouseExceptScroll (later)
    Bubble = 16,        // a Click does not stop the walk
}

internal struct NodeInput
{
    public Interact Flags;
    public int Handler;     // index into FrameBuffer.Handlers, -1 if none
}
```

```csharp
internal struct Handlers      // pooled in a List<Handlers>, cleared by Frame.Clear()
{
    public Action<ClickEvent>? Click;
    public Action<Rect>? Hover;           // each repaint while hovered
    public Action<bool>? HoverChanged;    // enter/leave
    public Func<string?>? Tooltip;        // or TipSignal
}
```

Handlers are structs in a list, so a handler costs the closure the caller already allocates and nothing else.
`Clear()` must clear both the array range and the list so captured values can be collected, as it does for `Draws`.

`FrameBuffer.Open` appends `NodeInput.Default` (flags 0, handler -1) for every node. `Blockers` is replaced by
`Interact.Occlude` on the node.

### 4.2 UINode

`UINode` is currently `record struct UINode(ulong Key)`, returned by `Div` and by ~17 components. It becomes:

```csharp
public readonly struct UINode
{
    public ulong Key { get; }
    internal readonly UITree Tree; internal readonly int Index; internal readonly int Build;

    public UINode OnClick(Action<ClickEvent> handler, bool bubble = false);
    public UINode OnHover(Action<Rect> handler);
    public UINode OnHoverChanged(Action<bool> handler);
    public UINode Tooltip(Func<string?> text);
    public UINode Occlude();
}
```

`Build` is `UITree.BuildCount` at creation. A setter on a node from an earlier build throws in debug builds and is a
no-op otherwise, so a stored `UINode` cannot write into a later frame by index.

One handler per kind per node; setting a second one asserts in debug builds. Components that take their own
`onClick` register it internally; callers who want something else wrap the node.

`Div(..., blocksInput: true)` stays as sugar for `.Occlude()`. `drawAfter` is kept for now and removed once nothing
uses it.

### 4.3 ClickEvent

```csharp
public readonly record struct ClickEvent(
    Rect Rect,            // in the node's draw space (what draw callbacks get)
    Rect ScreenRect,      // in the window's space (after scroll offsets)
    MouseButton Button,   // Left / Right / Middle
    EventModifiers Modifiers,
    int ClickCount);
```

Existing `Action<Rect>` handlers keep working through `e => old(e.Rect)`.

### 4.4 HitTest result (kept on UITree)

```csharp
internal sealed class HitTest
{
    public int[] Ids;             // node indices under the mouse, topmost first, stops after an Occlude
    public int Count;
    public int HoverCount;        // == Count until OccludeKeepScroll exists
    public int OccluderIndex;     // highest-index node with Occlude under the mouse, or -1
    public ulong[] HoveredKeys;   // same nodes as keys, for the build-time query (section 6)
}
```

`Ids` is small (a handful). `IsHovered(i)` scans it; the draw loop instead keeps a cursor, since it visits nodes in
increasing order and `Ids` is sorted.

## 5. Algorithm

### 5.1 Hit test

Run at the start of `LayOutAndDraw` after layout, for every event type except Layout. Skipped (reused) when the
mouse position, `BuildCount`, layout, and scroll positions did not change.

```
mouse = Event.current.mousePosition        // window space: same space as the Layouts
stack = [ (end = Count, offset = 0,0, clip = infinite) ]
for i in 0 .. Count:
    pop stack entries with end <= i
    top = stack.top
    L   = Layouts[i];  rect = (L.x, L.y, L.w, L.h) + top.offset
    if NodeInput[i].Flags != 0 and rect.Contains(mouse) and top.clip.Contains(mouse):
        candidates.Add(i)
    if L.flags & SCROLL != 0:
        pos     = ScrollState(key).pos
        visible = (rect.x, rect.y, rect.w - scrollbar_w, rect.h - scrollbar_h) ∩ top.clip
        // children are laid out relative to the content: see NodeOut doc in tree.rs
        stack.push(end = Records[i].subtree_end, offset = rect.xy - pos, clip = visible)
    else if subtree_end > i + 1:
        stack.push(end = subtree_end, offset = top.offset, clip = top.clip)
walk candidates from the last to the first:
    Ids.Add(i)
    if Flags[i] has Occlude: OccluderIndex = i; break
```

The stack mirrors the one Rust uses to write rects (`tree.rs` step 5), plus scroll offset and clip. Cost is one
linear pass over `Count` nodes of cheap arithmetic: with the 2701-node scene from `BASELINE.md` that is on the order
of microseconds, and it only runs on a change. If it ever shows up, the pass can be limited to the interactive
subset (see 8.1).

Notes:

- Nodes scrolled out of view are excluded by the clip, matching what `DrawNodes` skips.
- Non-scroll `overflow: hidden` nodes do not clip today (nothing in `DrawNodes` clips them), so the hit test does not
  either. If painting starts clipping them, add them to the stack the same way.
- The mouse is read once at the top level, before any `BeginScrollView`, so no coordinate transform is needed:
  this is what lets it work inside scroll views.

### 5.2 Painting (`DrawNodes`)

Painting stays as is except for three changes.

**a. Hover for painting.** Before invoking `Draws[i]`, nothing special is needed for our handlers: `Hover` and
`Tooltip` handlers run at the node, in the node's own coordinate space, when `i` is in `Ids` (and not occluded by
construction, since `Ids` stops at an occluder). Running them in-space matters because `TooltipHandler.TipRegion`
and `Mouse.IsOver` read `Event.current.mousePosition`, which inside a scroll view is not window space.

**b. Masking for `draw` lambdas that use vanilla widgets.** A node is masked iff
`OccluderIndex >= 0 && i < OccluderIndex`. This is the same rule as today, but now decided per node from the hit
test instead of a running state that has to be undone at the top level:

```
for each node i:
    mask.Set(want: i < OccluderIndex)      // applies or lifts, in the current coordinate space
    Draws[i]?.Invoke(rect)
    ...
    // scroll boundaries are the only places the coordinate space changes:
    mask.Set(false) before BeginScrollView/EndScrollView, then re-Set for the next node
```

`mask` stores the real `mousePosition` and `type` when it applies and writes them back when it lifts. Because it
always lifts before the space changes and re-applies after, the saved value is always for the current space. This is
the part that fixes the nested case. The existing wheel guard (`WheelGuard`, `WheelLatch`) stays unchanged.

When every control in a draw lambda has moved to a node handler, no node needs the mask and this goes away.

**c. Dispatch, after painting.** Vanilla widgets painted first have already had their chance to take the event.
If `Event.current.type` is still one of MouseDown / MouseUp (not `Used`):

```
MouseDown(button):
    id = first i in Ids with Click flag        // topmost clickable
    if id found:  pressed = (Key[id], button);  Event.Use()
MouseUp(button):
    id = first i in Ids with Click flag
    if pressed != null and id found and Key[id] == pressed.key and button == pressed.button:
        invoke Handlers[id].Click(new ClickEvent(...)); Event.Use()
        (if the node was not Bubble, stop; otherwise continue to the next Click node in Ids)
    pressed = null
```

This is IMGUI's own button semantics (down and up on the same control), without needing a control id for each node.
`pressed` is a field on `UITree`. `Event.Use()` makes later `OnGUI` consumers (the rest of the RimWorld window)
see a consumed event, exactly as `ButtonInvisible` does.

Open point: whether to also set `GUIUtility.hotControl` while pressed so vanilla controls ignore the drag. Nothing
in this design needs it; decide once drag handling exists.

### 5.3 Click default: topmost clickable wins

GPUI fires `on_click` on *every* hovered ancestor unless a child stops propagation. Void's existing behavior
(`drawAfter` "children win") and `Chip` (close button inside a clickable chip) want the opposite. Default here is
"the first Click node in `Ids` handles it"; `OnClick(h, bubble: true)` lets the event continue to the next one.

### 5.4 After a handler runs

The existing `_inputSinceBuild` rule already rebuilds once per input event, so a handler that changes state is
reflected on the next build, same as today. Hover state is evaluated during paint of the same OnGUI call, so it never
lags for painting.

## 6. Build-time hover (optional, small)

`UITree` keeps `HoveredKeys` from the previous hit test, so a component can pick a style while building:

```csharp
var hovered = b.IsHovered(key);   // last hit test, one frame old
```

Keys are stable across frames (that is what `NodeTable` is for). The lag is invisible for paint-only style changes.
Layout styles must not depend on it (it would relayout on every hover change): `StyleRegistry` already interns by
layout fields only (`Style.Equals`), so a hover variant that differs only in `Background`/`TextColor` does not change
the native style handle.

## 7. Migration

1. Add `NodeInput`, `Handlers`, `HitTest`, the hit-test pass, per-node masking and dispatch behind the new `UINode`
   members. Keep `blocksInput`/`drawAfter`; `blocksInput` now sets `Occlude`. No component changes yet.
2. Convert `Chip` (outer node `OnClick`, close button as its own clickable child, which proves "topmost wins"),
   `ColorSwatch`, `Hyperlink`, `LabeledWidget`, `Carousel`, then `Button`. Delete the `Widgets.ButtonInvisible` /
   `Mouse.IsOver` lines as each goes.
3. Use `Occlude()` on the overlay in `DevWindow` and add a test with a blocker inside a scroll view.
4. When no `drawAfter` caller remains, remove it and the top-level-only unmask path.

Each step can ship alone and nothing is converted until step 2.

## 8. Rust side

The hit test above is in C#, and the whole design works without any native change. These are the native additions
worth considering, roughly in order of value.

### 8.1 Hit test in `void-native`

`void_hit_test(tree, records, count, flags, scroll_offsets, mouse_x, mouse_y, out_ids, out_len)`.

- Needs: `NodeRecord` (or a parallel `u8` array) carries the `Interact` flags; scroll offsets come in as
  `(index, x, y)` for the scroll nodes only (they live in C#'s `ScrollState`, changed by IMGUI during paint).
- Wins: it is `cargo test`-able with no game running, it can be benchmarked beside the layout benchmarks, and
  it needs no managed stack. The FFI cost is small next to the traversal.
- Cost: an ABI bump (`ABI_VERSION`, `AbiSizes`, a new struct), and keeping the offset array in sync.
- Recommendation: build the C# version first behind a small interface, and move it only if the numbers ask for it.
  The algorithm is identical, so the port is mechanical, and the C# one is the oracle for a differential test.

### 8.2 Clip rect per node in `NodeOut`

Rust already knows every node's overflow style and writes absolute rects. It could also write each node's clip
(the intersection of its ancestors' overflow boxes, ignoring scroll offsets), one `Rect` per node (16 bytes).
That would let `DrawNodes` cull `overflow: hidden/clip` nodes as it culls scroll content, and give the hit test its
clip without a C# stack. It requires deciding that painting actually clips those nodes (it does not today).

### 8.3 Paint-only style data stays out of the native style

Already true: `Style.Equals` compares layout fields only, so a style that differs in color/background reuses a
handle and does not trigger `changed = true` in `frame`. Keep it that way when hover/active variants are added:
variants live in C#, not in `StyleDesc`.

### 8.4 Property tests for the tree

GPUI keeps randomized-tree tests (`randomized_element_tree.rs`; I only saw the file names, not their contents).
`tests.rs` here could add: random trees, then the incremental `frame` result must equal a fresh one after random
edits (reorders, style changes, removals). Once 8.1 exists, add "hit test equals brute force over rects". The
existing key-reuse and auto-overflow switching are the places most likely to break.

### 8.5 Last-frame rect lookup by key

`NodeTable` can keep each node's last `NodeOut` by key (C# only, no native change). That enables
GPUI-style `anchored` popovers (position a menu relative to the node that opened it) and `IsHovered(key)` in
section 6. It also makes a debug inspector (hover a node, show rect, style, and the `file:line` already captured
by `CallerFilePath`) nearly free.

### 8.6 Explicit layers (later)

Paint order is pre-order, so there is no z-index. If a popover must paint above a later sibling or escape a scroll
view's clipping, add a `layer: u8` to `NodeRecord` and have Rust emit a draw-order permutation. The hit test then
walks that order. GPUI's `deferred(priority)` is the same idea. Not needed for step 1.

## 9. Risks and open questions

1. **Per-space masking** (5.2b): the lift/re-apply around `BeginScrollView`/`EndScrollView` interacts with the
   wheel guard. Spiked: works for one scroll view with blockers inside and outside it (see 9a); nested views and the
   wheel guard are not tested yet.
2. **Scroll positions change during paint** (the wheel updates `ScrollState.pos`), so a hit test run before paint can
   be one wheel tick stale in the same frame. Acceptable (GPUI uses the previous frame too); verify there is no
   visible flicker of hover while scrolling.
3. **MouseMove** is not delivered to IMGUI in player builds as far as I know, so hover is evaluated on Repaint
   (every frame). I have not confirmed this in RimWorld; verify in the harness.
4. **Other windows**: the hit test is per `UITree`. RimWorld's `WindowStack` decides which window gets the event;
   this design does not change that.
5. **Vanilla widgets that handle events during paint** (text fields, sliders) still use the raw event. They are only
   protected by masking, as today.
6. **`UINode` is a public struct returned from many components**; widening it must not break callers that discard
   or store it. A grep shows ~17 files mention it; none were read for storing it.
7. **Event order**: dispatch after paint means a vanilla widget painted *above* a clickable node wins, which is
   the desired result, but a vanilla widget painted *below* it that takes the event first would also win. This
   matches today's behavior; list any component where it matters.

## 9a. Spike results (branch `spike/hit-testing`, 2026-11-25)

The per-node masking (5.2b) and a scroll-aware occluder search (5.1, blockers only) were implemented in
`UITree.DrawNodes` and tested in game with `scripts/run_tests.py --filter masking`
(`src/Providence/Dev/Tests/MaskingTests.cs`: 9 mouse positions x mouse down / repaint / real `GUI.Button`).

- **Baseline (unmodified `UITree`)**: every case without a blocker passed and every case with one failed. Three
  distinct bugs: a blocker inside a scroll view does not block at all (its content-space rect is compared with the
  window-space mouse); a root-level blocker over a scroll view hides itself (the unmask only happens at the top level,
  and the scroll view is still open when the blocker is reached); and hover leaks into the rows under it.
- **New finding that changes the design:** Unity recomputes `Event.mousePosition` from the pass's own mouse whenever
  a clip is pushed or popped (`GUI.BeginGroup`, `Widgets.BeginScrollView`, and their ends). A hidden mouse is silently
  restored at `BeginScrollView`, which is the cause of the hover leak above, and it also means the mouse cannot be faked
  from outside a pass. Consequences:
  - The mask must be lifted before every clip change and applied again for each node afterwards, from the value Unity
    gave in that clip. That is what `MouseMask` does (`Lift()` before `CloseScopes`/`BeginScrollView`, `Set(masked)`
    before each draw).
  - `Mouse.IsOver` inside a scroll view also consults `Widgets.mouseOverScrollViewStack`, so it stays false while the
    outer mouse is hidden when the view begins.
  - The test moves the tree under the real mouse instead of moving the mouse.
- **Result:** all 9 cases pass, including a blocker inside a scroll view, one over it, and a scrolled view; the nodes
  from the blocker onward see the event, the ones before it do not, and a real `GUI.Button` takes a mouse down only
  where it is not hidden. The existing 19 tests still pass.
- **Cost:** the occluder search is skipped when no node blocks input (every window except `DevWindow`). With a
  blocker as the last of 3000 nodes the draw loop went from 64 us to 98-102 us: about 11 ns per node scanned. A hit test
  over all handler nodes would cost the same order, once per OnGUI call.
- **Not covered:** click dispatch after paint (needs the handler arrays), nested scroll views with a blocker, the wheel
  guard (`WheelGuard`/`WheelLatch`) while a blocker is active, and real mouse input: unattended runs have none, so
  whether `MouseMove` events reach the game's GUI is still unconfirmed (Unity documents it as editor-only, which I
  have not verified in RimWorld).

## 9b. Handler layer (implemented on `spike/hit-testing`, 2026-11-25)

Built as designed in 4 and 5, with these differences from the text above:

- `FrameBuffer` has `Inputs[]` (flags + handler slot) and a `HandlerSet[]` that only nodes with handlers use. The
  `Blockers` list is gone: `blocksInput:` and `.Occlude()` both set `Interact.Occlude`. A node's handlers can be set after
  its children are built, so the nodes are no longer in index order, and the hit test goes over all indices up to
  `LastInteractive`.
- `UINode` carries the tree, its index and the build count; setting a handler on a node from an earlier build throws.
- `HitTest` replaces `FindOccluderUnderMouse`. It runs once per `DrawNodes` (every event but Layout) when any node has a
  handler, and fills `_hits`/`_hitRects`, topmost first, stopping at the first occluder.
- Hover and tooltip handlers run in `DrawNodes`, right after the node's draw, on Repaint, in the node's own clip.
- Clicks are dispatched at the end of `DrawNodes`, once every scroll view is closed. Press on the topmost clickable node,
  click on release if the topmost clickable node is still that node. The press and the release use `Event.Use()` so the
  rest of the window sees them used. `bubble: true` lets the click go on to the next clickable node. A press taken by a
  control drawn above (the event is `Used`) starts no click.
- `Chip` is converted: `OnClick`/`OnHover` on the chip's own node, close button a child that takes its own click.
  Hover now covers the whole chip, not just the label.
- Tests: `HandlerTests.cs` (6 cases: topmost wins, release on another node, bubbling, scroll views and blockers, hover,
  a vanilla control taking the press, and a chip). Bench: no change in build, draw or allocation.
- Components converted since: `Button` (a disabled button, or one without a handler, still takes the click so it does not
  go on to what is under it), `Checkbox`, `Collapsible`, `PanelToggle`, `ColorSwatch`, `LabeledWidget`, `Carousel`
  (through a new `itemNode` hook on `HorizontalList`), `List`/`Table` rows (`onRowClick`/`onRowHover` replace
  `drawRowAfter`; a table row now selects on release, not on press), the color picker, the pawn grid, the load window and
  the object explorer (its fold arrow is a node of its own now). `drawAfter`, `DrawsAfter` and the hook scopes in
  `DrawNodes` are gone. The mouse-over sound that `ButtonInvisible` played is now `MouseoverSounds.DoRegion` in those
  nodes' draw callbacks.
- Still on `ButtonInvisible`: the spinner of `InputNumber` (a hold-to-repeat button inside a text field).
- Cost: bench timings unchanged; allocation up about 4 % (each `Button` allocates a click closure next to its draw
  closure). A state-passing overload (`OnClick(state, static (s, e) => ...)`) would take that back.
- Not done: `Tooltip` (compiles, not tested), a `ClickEvent` button other than left (the code is there, the tests are
  not), real mouse input.

## 9c. Tooltip sweep (2026-11-26)

Tooltips go through `UINode.Tooltip`, which takes only a function, so the text is made while it is shown and not on every
build; a second tooltip on a node throws, as does a second `OnHover`. Components take no `onHover` or `tooltip` argument for their own node: they return
it, and callers chain on it. Only per-row and per-item arguments remain (`rowTooltip`, `onRowHover`, the `tooltip` of
`Carousel`), since those nodes are made inside the component. `LabeledWidget` no longer paints a hover highlight; a
caller that wants one chains `.OnHover(Widgets.DrawHighlight)`. A second `OnClick` on a node throws, so a caller cannot
silently replace what a component does on a click. Left on `TooltipHandler.TipRegion`: vanilla `FloatMenu`
callbacks, the dev hotkey patch, cell hovers that clear the row's tooltip first (goodwill, relation, ideoligion, faction),
and the two tables whose rows give a `TipSignal` rather than a string (pawns, things).

## 10. Test plan

- Unit: `HitTest` as a pure function of arrays (records, layouts, flags, scroll offsets, mouse): overlapping
  siblings, nested occluder, occluder inside scroll view, scrolled-out node, mouse over scrollbar.
- Game harness (see the unattended-run notes): open a window with an overlay panel above a button row and a text
  field inside a scroll view; click through the overlay and confirm nothing underneath reacts.
- Bench: `BenchBuildProfile` before and after, to check that interaction arrays add nothing measurable to a
  build with no handlers.
