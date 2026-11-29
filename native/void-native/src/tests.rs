use std::cell::RefCell;
use std::sync::atomic::{AtomicU32, Ordering};
use std::sync::{Mutex, MutexGuard};

use taffy::prelude::*;
use taffy::geometry::Point;
use taffy::style::Overflow;

use crate::measure::{self, MeasureMode, MeasureSize};
use crate::style::{AutoOverflow, StyleRegistry};
use crate::tree::{FrameResult, NODE_CLIP_X, NODE_CLIP_Y, NODE_SCROLL_Y, NodeOut, NodeRecord, VoidTree};
use crate::Registries;

thread_local! {
    /// Measure hash of every record of the frame being laid out, standing in for the content C# keeps per record.
    static RECORD_HASHES: RefCell<Vec<u64>> = const { RefCell::new(Vec::new()) };
}

/// Makes `records` the frame that measure callbacks on this thread look their content up in.
fn set_frame_content(records: &[NodeRecord]) {
    RECORD_HASHES.with(|h| *h.borrow_mut() = records.iter().map(|r| r.measure_hash).collect());
}

/// Test node: key, style handle, measure hash (0 = not measured), children.
struct N(u64, u32, u64, Vec<N>);

fn flatten(node: &N, out: &mut Vec<NodeRecord>) {
    let idx = out.len();
    out.push(NodeRecord { key: node.0, subtree_end: 0, style: node.1, measure_hash: node.2 });
    for child in &node.3 {
        flatten(child, out);
    }
    out[idx].subtree_end = out.len() as u32;
}

struct Harness {
    tree: VoidTree,
    regs: Registries,
}

impl Harness {
    fn new() -> Self {
        Self { tree: VoidTree::default(), regs: Registries::default() }
    }

    fn style(&mut self, s: Style) -> u32 {
        self.regs.styles.register(s)
    }

    fn frame(&mut self, root: &N, w: f32, h: f32) -> (FrameResult, Vec<NodeOut>) {
        self.try_frame(root, w, h).unwrap()
    }

    fn try_frame(&mut self, root: &N, w: f32, h: f32) -> Result<(FrameResult, Vec<NodeOut>), String> {
        let mut records = Vec::new();
        flatten(root, &mut records);
        let mut out = vec![NodeOut::default(); records.len()];
        set_frame_content(&records);
        let r = self.tree.frame(&records, w, h, (10.0, 20.0), &self.regs.styles, &mut self.regs.measures, &mut out)?;
        Ok((r, out))
    }
}

fn column() -> Style {
    Style { flex_direction: FlexDirection::Column, size: Size { width: percent(1.0), height: auto() }, ..Default::default() }
}

fn fixed(w: f32, h: f32) -> Style {
    Style { size: Size { width: length(w), height: length(h) }, flex_shrink: 0.0, ..Default::default() }
}

#[test]
fn hidden_axes_are_flagged_and_keep_absolute_coordinates() {
    let mut h = Harness::new();
    let col = h.style(column());
    let hidden_x = h.style(Style {
        overflow: Point { x: Overflow::Hidden, y: Overflow::Visible },
        ..fixed(50.0, 30.0)
    });
    let clip = h.style(Style { overflow: Point { x: Overflow::Clip, y: Overflow::Clip }, ..fixed(50.0, 30.0) });
    let child = h.style(fixed(80.0, 40.0));

    let (_, out) = h.frame(
        &N(0, col, 0, vec![N(1, hidden_x, 0, vec![]), N(2, clip, 0, vec![N(3, child, 0, vec![])])]),
        200.0,
        500.0,
    );

    assert_eq!(out[1].flags, NODE_CLIP_X);
    assert_eq!(out[2].flags, NODE_CLIP_X | NODE_CLIP_Y);
    // A child of a clipping node keeps window coordinates, unlike one of a scroll view.
    assert_eq!((out[3].x, out[3].y), (out[2].x, out[2].y));
}

#[test]
fn lays_out_with_absolute_positions() {
    let mut h = Harness::new();
    let col = h.style(column());
    let a = h.style(fixed(50.0, 30.0));
    let b = h.style(fixed(60.0, 40.0));

    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, a, 0, vec![]), N(2, b, 0, vec![])]), 200.0, 500.0);

    assert_eq!(r.laid_out, 1);
    assert_eq!((out[0].x, out[0].y, out[0].width, out[0].height), (10.0, 20.0, 200.0, 70.0));
    assert_eq!((out[1].x, out[1].y, out[1].width, out[1].height), (10.0, 20.0, 50.0, 30.0));
    assert_eq!((out[2].x, out[2].y, out[2].width, out[2].height), (10.0, 50.0, 60.0, 40.0));
    assert_eq!(h.tree.node_count(), 3);
}

#[test]
fn absolute_child_overlays_parent_without_affecting_flow() {
    let mut h = Harness::new();
    let root = h.style(fixed(200.0, 100.0));
    let a = h.style(fixed(50.0, 30.0));
    let b = h.style(fixed(60.0, 40.0));
    let overlay = h.style(Style {
        position: taffy::style::Position::Absolute,
        inset: Rect { left: length(0.0), right: length(0.0), top: length(0.0), bottom: length(0.0) },
        ..Default::default()
    });

    let tree = N(0, root, 0, vec![N(1, a, 0, vec![]), N(2, overlay, 0, vec![]), N(3, b, 0, vec![])]);
    let (_, out) = h.frame(&tree, 500.0, 500.0);

    assert_eq!((out[2].x, out[2].y, out[2].width, out[2].height), (10.0, 20.0, 200.0, 100.0), "overlay fills the parent");
    assert_eq!((out[1].x, out[1].y), (10.0, 20.0));
    // `b` sits next to `a` as if the overlay were not there (the root is a row).
    assert_eq!((out[3].x, out[3].y), (60.0, 20.0));
}

/// A 100x50 column that is `Auto` on y, with a 16px scrollbar, and rows that stretch to its width.
fn auto_scroller(h: &mut Harness) -> (u32, u32, u32) {
    let col = h.style(column());
    let scroller = h.regs.styles.register_with_auto(
        Style {
            flex_direction: FlexDirection::Column,
            size: Size { width: length(100.0), height: length(50.0) },
            scrollbar_width: 16.0,
            ..Default::default()
        },
        AutoOverflow { x: false, y: true },
    );
    let row = h.style(Style { size: Size { width: auto(), height: length(20.0) }, flex_shrink: 0.0, ..Default::default() });
    (col, scroller, row)
}

fn rows(n: u64, style: u32) -> Vec<N> {
    // Keys right after the root (0) and the scroller (1): the tree only accepts dense keys.
    (0..n).map(|k| N(2 + k, style, 0, vec![])).collect()
}

#[test]
fn auto_overflow_reserves_no_scrollbar_while_content_fits() {
    let mut h = Harness::new();
    let (col, scroller, row) = auto_scroller(&mut h);

    let (_, out) = h.frame(&N(0, col, 0, vec![N(1, scroller, 0, rows(2, row))]), 200.0, 500.0);

    assert_eq!(out[1].flags, 0, "fits, so no scroll view");
    assert_eq!(out[1].scrollbar_width, 0.0);
    assert_eq!(out[2].width, 100.0, "rows take the full width");
    // Not scrolling, so the rows are positioned like any other child.
    assert_eq!((out[2].x, out[2].y), (10.0, 20.0));
}

#[test]
fn auto_overflow_scrolls_once_content_overflows_and_stops_when_it_fits_again() {
    let mut h = Harness::new();
    let (col, scroller, row) = auto_scroller(&mut h);

    // Three rows of 20 in 50: scrolls, in the same frame.
    let (_, out) = h.frame(&N(0, col, 0, vec![N(1, scroller, 0, rows(3, row))]), 200.0, 500.0);
    assert_eq!(out[1].flags, NODE_SCROLL_Y);
    assert_eq!(out[1].scrollbar_width, 16.0);
    assert_eq!(out[1].content_height, 60.0);
    assert_eq!(out[2].width, 84.0, "rows leave room for the scrollbar");
    assert_eq!((out[2].x, out[2].y), (0.0, 0.0), "relative to the scroll content");

    // Nothing changed: no layout, and it keeps scrolling.
    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, scroller, 0, rows(3, row))]), 200.0, 500.0);
    assert_eq!(r.laid_out, 0);
    assert_eq!(out[1].flags, NODE_SCROLL_Y);

    // Back to two rows: fits again, and gives the scrollbar's room back.
    let (_, out) = h.frame(&N(0, col, 0, vec![N(1, scroller, 0, rows(2, row))]), 200.0, 500.0);
    assert_eq!(out[1].flags, 0);
    assert_eq!(out[2].width, 100.0);
}

#[test]
fn auto_overflow_content_that_exactly_fits_does_not_scroll() {
    let mut h = Harness::new();
    let (col, scroller, row) = auto_scroller(&mut h);
    let half = h.style(Style { size: Size { width: auto(), height: length(25.0) }, flex_shrink: 0.0, ..Default::default() });

    let (_, out) = h.frame(&N(0, col, 0, vec![N(1, scroller, 0, vec![N(2, half, 0, vec![]), N(3, half, 0, vec![])])]), 200.0, 500.0);
    assert_eq!(out[1].flags, 0);

    // A style without `Auto` keeps scrolling unconditionally, as before.
    let fixed_scroll = h.style(Style {
        size: Size { width: length(100.0), height: length(50.0) },
        overflow: Point { x: Overflow::Visible, y: Overflow::Scroll },
        scrollbar_width: 16.0,
        ..Default::default()
    });
    let (_, out) = h.frame(&N(0, col, 0, vec![N(1, fixed_scroll, 0, rows(1, row))]), 200.0, 500.0);
    assert_eq!(out[1].flags, NODE_SCROLL_Y);
    assert_eq!(out[1].scrollbar_width, 16.0);
}

#[test]
fn unchanged_frame_skips_layout() {
    let mut h = Harness::new();
    let col = h.style(column());
    let a = h.style(fixed(50.0, 30.0));
    let tree = N(0, col, 0, vec![N(1, a, 0, vec![])]);

    let (first, out1) = h.frame(&tree, 200.0, 500.0);
    let (second, out2) = h.frame(&tree, 200.0, 500.0);
    let (resized, _) = h.frame(&tree, 300.0, 500.0);

    assert_eq!(first.laid_out, 1);
    assert_eq!(second.laid_out, 0);
    assert_eq!(out1, out2);
    assert_eq!(resized.laid_out, 1);
}

#[test]
fn style_change_relayouts() {
    let mut h = Harness::new();
    let col = h.style(column());
    let small = h.style(fixed(50.0, 30.0));
    let big = h.style(fixed(50.0, 90.0));

    h.frame(&N(0, col, 0, vec![N(1, small, 0, vec![])]), 200.0, 500.0);
    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, big, 0, vec![])]), 200.0, 500.0);

    assert_eq!(r.laid_out, 1);
    assert_eq!(out[1].height, 90.0);
}

#[test]
fn nodes_missing_from_a_frame_are_dropped_including_descendants() {
    let mut h = Harness::new();
    let col = h.style(column());
    let a = h.style(fixed(50.0, 30.0));

    h.frame(&N(0, col, 0, vec![N(1, col, 0, vec![N(2, a, 0, vec![]), N(3, a, 0, vec![])]), N(4, a, 0, vec![])]), 200.0, 500.0);
    let (r, out) = h.frame(&N(0, col, 0, vec![N(4, a, 0, vec![])]), 200.0, 500.0);

    assert_eq!(r.laid_out, 1);
    assert_eq!(h.tree.node_count(), 2, "keys 1, 2 and 3 are gone");
    assert_eq!(out[1].y, 20.0, "the remaining child moved up");
}

#[test]
fn dropped_keys_can_be_reused_for_new_nodes() {
    let mut h = Harness::new();
    let col = h.style(column());
    let small = h.style(fixed(50.0, 30.0));
    let big = h.style(fixed(50.0, 90.0));

    h.frame(&N(0, col, 0, vec![N(1, small, 0, vec![])]), 200.0, 500.0);
    h.frame(&N(0, col, 0, vec![]), 200.0, 500.0);
    assert_eq!(h.tree.node_count(), 1);

    // C# hands key 1 to an unrelated node; it must lay out like a new node.
    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, big, 0, vec![])]), 200.0, 500.0);
    assert_eq!(r.laid_out, 1);
    assert_eq!(out[1].height, 90.0);
    assert_eq!(h.tree.node_count(), 2);
}

#[test]
fn a_key_can_be_reused_in_the_frame_after_its_node_changed_shape() {
    let mut h = Harness::new();
    let col = h.style(column());
    let small = h.style(fixed(50.0, 30.0));
    let big = h.style(fixed(50.0, 90.0));

    // C# frees the keys of nodes missing from its latest build without telling this side, so a key can come back
    // in the very next frame as a different kind of node: here key 1 was a column with a child (key 2), and is
    // now a leaf, while key 2 belongs to a sibling.
    h.frame(&N(0, col, 0, vec![N(1, col, 0, vec![N(2, small, 0, vec![])])]), 200.0, 500.0);
    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, big, 0, vec![]), N(2, small, 0, vec![])]), 200.0, 500.0);

    assert_eq!(r.laid_out, 1);
    assert_eq!((out[1].y, out[1].height), (20.0, 90.0));
    assert_eq!((out[2].y, out[2].height), (110.0, 30.0));
    assert_eq!(h.tree.node_count(), 3);
}

#[test]
fn rejects_keys_that_are_not_dense() {
    let mut h = Harness::new();
    let col = h.style(column());

    let err = h.try_frame(&N(0, col, 0, vec![N(1_000_000, col, 0, vec![])]), 100.0, 100.0).unwrap_err();
    assert!(err.contains("not a dense key"), "{err}");
}

#[test]
fn reorder_is_applied() {
    let mut h = Harness::new();
    let col = h.style(column());
    let a = h.style(fixed(50.0, 30.0));
    let b = h.style(fixed(50.0, 40.0));

    h.frame(&N(0, col, 0, vec![N(1, a, 0, vec![]), N(2, b, 0, vec![])]), 200.0, 500.0);
    let (r, out) = h.frame(&N(0, col, 0, vec![N(2, b, 0, vec![]), N(1, a, 0, vec![])]), 200.0, 500.0);

    assert_eq!(r.laid_out, 1);
    assert_eq!((out[1].y, out[1].height), (20.0, 40.0));
    assert_eq!((out[2].y, out[2].height), (60.0, 30.0));
}

#[test]
fn scroll_container_children_are_relative_to_its_content() {
    let mut h = Harness::new();
    let col = h.style(column());
    let scroller = h.style(Style {
        flex_direction: FlexDirection::Column,
        size: Size { width: length(100.0), height: length(50.0) },
        overflow: Point { x: Overflow::Visible, y: Overflow::Scroll },
        scrollbar_width: 16.0,
        ..Default::default()
    });
    let item = h.style(fixed(50.0, 30.0));
    let spacer = h.style(fixed(10.0, 7.0));

    let (_, out) = h.frame(
        &N(0, col, 0, vec![
            N(5, spacer, 0, vec![]),
            N(1, scroller, 0, vec![N(2, item, 0, vec![]), N(3, item, 0, vec![])]),
            N(4, item, 0, vec![]),
        ]),
        200.0,
        500.0,
    );

    assert_eq!(out[2].flags, NODE_SCROLL_Y);
    assert_eq!((out[2].x, out[2].y), (10.0, 27.0));
    assert_eq!(out[2].content_height, 60.0);
    assert_eq!(out[2].scrollbar_width, 16.0);
    assert_eq!((out[3].x, out[3].y), (0.0, 0.0), "first scroll child at content origin");
    assert_eq!((out[4].x, out[4].y), (0.0, 30.0));
    assert_eq!((out[5].x, out[5].y), (10.0, 77.0), "sibling after the scroller is absolute again");
}

#[test]
fn rejects_malformed_frames() {
    let mut h = Harness::new();
    let col = h.style(column());

    let dup = h.try_frame(&N(0, col, 0, vec![N(1, col, 0, vec![]), N(1, col, 0, vec![])]), 100.0, 100.0);
    assert!(dup.unwrap_err().contains("appears twice"));

    let unknown = h.try_frame(&N(0, 999, 0, vec![]), 100.0, 100.0);
    assert!(unknown.unwrap_err().contains("unknown style handle"));

    let records = [NodeRecord { key: 1, subtree_end: 2, style: 0, measure_hash: 0 }];
    let mut out = [NodeOut::default()];
    let bad = h.tree.frame(&records, 1.0, 1.0, (0.0, 0.0), &h.regs.styles, &mut h.regs.measures, &mut out);
    assert!(bad.unwrap_err().contains("subtree_end"));
}

static CALLS: AtomicU32 = AtomicU32::new(0);

/// The measure callback is process-wide, so tests that install one take turns.
static MEASURE_TESTS: Mutex<()> = Mutex::new(());

/// Installs [`fake_measure`] for as long as it lives, and clears it again afterwards.
struct FakeMeasure(#[allow(dead_code)] MutexGuard<'static, ()>);

impl FakeMeasure {
    fn install() -> Self {
        let guard = MEASURE_TESTS.lock().unwrap_or_else(|e| e.into_inner());
        measure::set_callback(Some(fake_measure));
        Self(guard)
    }

    fn calls(&self) -> u32 {
        CALLS.load(Ordering::SeqCst)
    }
}

impl Drop for FakeMeasure {
    fn drop(&mut self) {
        measure::set_callback(None);
    }
}

/// Content hash 1 is a wrapping text of ten 10-wide words on 20-tall lines; anything else is a 30x20 label.
extern "C" fn fake_measure(record: u32, mode: MeasureMode, width: f32, out: *mut MeasureSize) {
    CALLS.fetch_add(1, Ordering::SeqCst);
    let hash = RECORD_HASHES.with(|h| h.borrow()[record as usize]);
    let size = if hash == 1 {
        let w = match mode {
            MeasureMode::Exact => width,
            MeasureMode::FitContent => width.min(100.0),
            MeasureMode::MinContent => 10.0,
            MeasureMode::MaxContent => 100.0,
        };
        MeasureSize { width: w, height: (100.0 / w).ceil() * 20.0 }
    } else {
        let w = match mode {
            MeasureMode::Exact | MeasureMode::FitContent => width.min(30.0),
            MeasureMode::MinContent | MeasureMode::MaxContent => 30.0,
        };
        MeasureSize { width: w, height: 20.0 }
    };
    unsafe { *out = size };
}

fn measured_column(h: &mut Harness) -> u32 {
    h.style(Style {
        flex_direction: FlexDirection::Column,
        align_items: Some(AlignItems::START),
        size: Size { width: length(50.0), height: auto() },
        ..Default::default()
    })
}

#[test]
fn measurement_is_cached_by_content() {
    let measure = FakeMeasure::install();
    let mut h = Harness::new();
    let col = measured_column(&mut h);
    let (wraps, label) = (1, 2);

    // Three nodes share the wrapping content, one shows the label.
    let tree = N(0, col, 0, vec![N(1, 0, wraps, vec![]), N(2, 0, wraps, vec![]), N(3, 0, wraps, vec![]), N(4, 0, label, vec![])]);
    let (_, out) = h.frame(&tree, 200.0, 500.0);

    assert_eq!((out[1].width, out[1].height), (50.0, 40.0), "wrapped to two lines at 50 wide");
    assert_eq!((out[2].width, out[2].height), (50.0, 40.0));
    assert_eq!((out[4].width, out[4].height), (30.0, 20.0));
    let after_first = measure.calls();
    assert!(after_first >= 2);
    assert_eq!(h.regs.measures.len(), 2, "one cache entry per distinct content");

    // New nodes with the same content, e.g. rows scrolling into view, reuse the cached answers.
    let tree = N(0, col, 0, vec![N(5, 0, wraps, vec![]), N(6, 0, wraps, vec![]), N(4, 0, label, vec![])]);
    h.frame(&tree, 200.0, 500.0);
    assert_eq!(measure.calls(), after_first);
}

#[test]
fn changed_content_is_measured_again() {
    let measure = FakeMeasure::install();
    let mut h = Harness::new();
    let col = measured_column(&mut h);

    // The same node (key 1) first shows a wrapping text, then a label: it has to be measured and laid out again.
    let (_, out) = h.frame(&N(0, col, 0, vec![N(1, 0, 1, vec![])]), 200.0, 500.0);
    assert_eq!((out[1].width, out[1].height), (50.0, 40.0));
    let before = measure.calls();

    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, 0, 2, vec![])]), 200.0, 500.0);
    assert_eq!(r.laid_out, 1);
    assert_eq!((out[1].width, out[1].height), (30.0, 20.0));
    assert!(measure.calls() > before);

    // And back to the first content, whose answers are still cached.
    let before = measure.calls();
    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, 0, 1, vec![])]), 200.0, 500.0);
    assert_eq!(r.laid_out, 1);
    assert_eq!((out[1].width, out[1].height), (50.0, 40.0));
    assert_eq!(measure.calls(), before);
}

#[test]
fn a_node_can_start_and_stop_being_measured() {
    let _measure = FakeMeasure::install();
    let mut h = Harness::new();
    let col = measured_column(&mut h);
    let leaf = h.style(Style { size: Size { width: length(10.0), height: auto() }, ..Default::default() });

    let (_, out) = h.frame(&N(0, col, 0, vec![N(1, leaf, 0, vec![])]), 200.0, 500.0);
    assert_eq!(out[1].height, 0.0, "nothing to measure");

    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, leaf, 1, vec![])]), 200.0, 500.0);
    assert_eq!(r.laid_out, 1);
    assert_eq!((out[1].width, out[1].height), (10.0, 200.0), "ten words, one per line at 10 wide");

    let (r, out) = h.frame(&N(0, col, 0, vec![N(1, leaf, 0, vec![])]), 200.0, 500.0);
    assert_eq!(r.laid_out, 1);
    assert_eq!(out[1].height, 0.0);
}

#[test]
fn unused_content_is_dropped_from_the_cache() {
    let _measure = FakeMeasure::install();
    let mut h = Harness::new();
    let col = measured_column(&mut h);

    // Typing: every frame shows content that has never been seen, and the node's old content is not needed again.
    for hash in 1..=3000u64 {
        h.frame(&N(0, col, 0, vec![N(1, 0, hash, vec![])]), 200.0, 500.0);
    }
    let len = h.regs.measures.len();
    assert!(len < 1500, "cache grew with every distinct content: {len} entries");
    assert!(len > 1, "recent content is kept: {len} entries");
}

#[test]
fn default_style_handle_is_zero() {
    let reg = StyleRegistry::default();
    assert_eq!(reg.get(0), Some(&Style::default()));
}

/// The layout of `Window_Table`: filters and table in a row that grows, a search box under the table, and a bar
/// along the bottom. The table is a column of header and a scrolling list, and has to stay inside its parent.
/// Returns the layout of every node: 0 root, 1 main, 2 area, 3 table, 4 header, 5 list viewport, 6 list content,
/// 7 search, 8 bottom bar.
fn window_table_layout(table_shrinks: bool, basis_zero: bool) -> Vec<NodeOut> {
    let mut h = Harness::new();
    let column = |s: Style| Style { display: Display::Flex, flex_direction: FlexDirection::Column, ..s };
    let basis = if basis_zero { length(0.0) } else { auto() };
    let no_min_height = Size { width: auto(), height: length(0.0) };

    let root = h.style(column(Style {
        size: Size { width: length(400.0), height: length(600.0) },
        gap: Size { width: length(8.0), height: length(8.0) },
        ..Default::default()
    }));
    let main = h.style(Style {
        display: Display::Flex,
        flex_grow: 1.0,
        flex_basis: basis,
        min_size: no_min_height,
        ..Default::default()
    });
    let area = h.style(column(Style {
        flex_grow: 1.0,
        min_size: no_min_height,
        gap: Size { width: length(4.0), height: length(4.0) },
        ..Default::default()
    }));
    let table = h.style(column(Style {
        size: Size { width: percent(1.0), height: auto() },
        flex_grow: 1.0,
        flex_shrink: if table_shrinks { 1.0 } else { 0.0 },
        flex_basis: basis,
        min_size: no_min_height,
        ..Default::default()
    }));
    let header = h.style(Style {
        size: Size { width: auto(), height: length(30.0) },
        flex_shrink: 0.0,
        ..Default::default()
    });
    let viewport = h.style(column(Style {
        flex_grow: 1.0,
        flex_shrink: 1.0,
        flex_basis: basis,
        min_size: no_min_height,
        overflow: Point { x: Overflow::Hidden, y: Overflow::Scroll },
        scrollbar_width: 16.0,
        ..Default::default()
    }));
    // 100 rows of 30.
    let content = h.style(Style {
        size: Size { width: percent(1.0), height: length(3000.0) },
        flex_shrink: 0.0,
        ..Default::default()
    });
    let search = h.style(Style {
        size: Size { width: length(180.0), height: length(30.0) },
        flex_shrink: 0.0,
        ..Default::default()
    });
    let bar = h.style(Style {
        size: Size { width: auto(), height: length(40.0) },
        flex_shrink: 0.0,
        ..Default::default()
    });

    let tree = N(0, root, 0, vec![
        N(1, main, 0, vec![N(2, area, 0, vec![
            N(3, table, 0, vec![N(4, header, 0, vec![]), N(5, viewport, 0, vec![N(6, content, 0, vec![])])]),
            N(7, search, 0, vec![]),
        ])]),
        N(8, bar, 0, vec![]),
    ]);
    h.frame(&tree, 400.0, 600.0).1
}

#[test]
fn a_table_that_does_not_shrink_overflows_its_parent() {
    // What the Table component did: its root kept `flex-shrink: 0`, so it was as tall as all of its rows.
    let out = window_table_layout(false, false);
    assert!(out[3].height > 600.0, "table is {} tall", out[3].height);
}

#[test]
fn a_filling_table_stays_between_its_header_and_the_bottom_bar() {
    let out = window_table_layout(true, true);
    // 600 - bar (40) - gap (8) = 552 for the main area, minus the search box (30) and gap (4) for the table.
    assert_eq!(out[1].height, 552.0);
    assert_eq!(out[3].height, 518.0);
    // The header takes 30, the list the rest, and the bar is not overlapped.
    assert_eq!(out[5].height, 488.0);
    assert!(out[3].y + out[3].height <= out[7].y);
    assert_eq!(out[8].y, 20.0 + 600.0 - 40.0);
}

mod bench;

#[test]
fn node_record_keeps_its_size() {
    // C# declares the same struct (generated), and void_abi_sizes compares the two at startup.
    assert_eq!(size_of::<NodeRecord>(), 24);
}
