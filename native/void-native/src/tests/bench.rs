//! Baseline timings of the native frame path, to compare the refactors against. Not run by a plain `cargo test`:
//!
//! ```text
//! cargo test --release baseline -- --ignored --nocapture --test-threads=1
//! ```
//!
//! The scenes are table-shaped (a column of rows, each a row of measured text cells), like the UI built on top.
//! Only the native side is timed: C# filling the records and drawing the result are not part of it.
//! `callbacks` counts how often the measure callback ran, which on the C# side means a call into `Text.CalcSize`.

use std::sync::atomic::{AtomicU64, Ordering};
use std::time::Instant;

use super::*;

static CALLBACKS: AtomicU64 = AtomicU64::new(0);

/// Text with a natural width between 40 and 160 that wraps onto 16-tall lines; the width depends on the content hash.
extern "C" fn bench_measure(record: u32, mode: MeasureMode, width: f32, out: *mut MeasureSize) {
    CALLBACKS.fetch_add(1, Ordering::Relaxed);
    let hash = RECORD_HASHES.with(|h| h.borrow()[record as usize]);
    let natural = 40.0 + (hash % 13) as f32 * 10.0;
    let (w, lines) = match mode {
        MeasureMode::Exact => (width, (natural / width.max(1.0)).ceil()),
        MeasureMode::FitContent => {
            let w = width.min(natural).max(1.0);
            (w, (natural / w).ceil())
        }
        MeasureMode::MinContent => (40.0, (natural / 40.0).ceil()),
        MeasureMode::MaxContent => (natural, 1.0),
    };
    unsafe { *out = MeasureSize { width: w, height: lines.max(1.0) * 16.0 } };
}

struct Scene {
    h: Harness,
    rows: usize,
    cols: usize,
    styles: [u32; 3],
    records: Vec<NodeRecord>,
    out: Vec<NodeOut>,
}

impl Scene {
    fn new(rows: usize, cols: usize) -> Self {
        let mut h = Harness::new();
        let column = h.style(column());
        let row = h.style(Style { size: Size { width: percent(1.0), height: auto() }, ..Default::default() });
        let cell = h.style(Style { flex_grow: 1.0, flex_basis: length(0.0), ..Default::default() });
        Self {
            h,
            rows,
            cols,
            styles: [column, row, cell],
            records: Vec::new(),
            out: vec![NodeOut::default(); rows * (cols + 1) + 1],
        }
    }

    fn nodes(&self) -> usize {
        self.rows * (self.cols + 1) + 1
    }

    /// Distinct content per cell, like the distinct strings of a table.
    fn hash(row: usize, col: usize) -> u64 {
        ((row as u64) << 16 | col as u64) + 1
    }

    /// Fills the records for the rows `first_row..first_row + rows`. Keys follow the position in the list, like the
    /// call-site keys of the C# side, so a scrolled list reuses its nodes. `edit` swaps the content of one cell.
    fn build(&mut self, first_row: usize, edit: Option<(usize, usize, u64)>) {
        let (rows, cols, total) = (self.rows, self.cols, self.nodes());
        let [column, row, cell] = self.styles;
        let mut records = std::mem::take(&mut self.records);
        records.clear();
        records.push(NodeRecord { key: 0, subtree_end: total as u32, style: column, measure_hash: 0 });
        for slot in 0..rows {
            let row_key = 1 + slot * (cols + 1);
            let at = records.len() as u32;
            records.push(NodeRecord { key: row_key as u64, subtree_end: at + 1 + cols as u32, style: row, measure_hash: 0 });
            for c in 0..cols {
                let measure_hash = match edit {
                    Some((s, ec, hash)) if s == slot && ec == c => hash,
                    _ => Self::hash(first_row + slot, c),
                };
                records.push(NodeRecord { key: (row_key + 1 + c) as u64, subtree_end: at + 2 + c as u32, style: cell, measure_hash });
            }
        }
        // Outside the timed call, like C# keeping the content of the frame it hands over.
        set_frame_content(&records);
        self.records = records;
    }

    fn frame(&mut self, width: f32) -> FrameResult {
        let regs = &mut self.h.regs;
        self.h
            .tree
            .frame(&self.records, width, 600.0, (0.0, 0.0), &regs.styles, &mut regs.measures, &mut self.out)
            .unwrap()
    }
}

struct Stats {
    micros: f64,
    callbacks: f64,
    laid_out: u32,
}

/// Runs `frames` frames, each prepared by `prepare`, and averages the cost of the native call alone.
fn run(scene: &mut Scene, frames: usize, width: impl Fn(usize) -> f32, mut prepare: impl FnMut(&mut Scene, usize)) -> Stats {
    let start_callbacks = CALLBACKS.load(Ordering::Relaxed);
    let (mut elapsed, mut laid_out) = (0.0, 0);
    for i in 0..frames {
        prepare(scene, i);
        let start = Instant::now();
        let result = scene.frame(width(i));
        elapsed += start.elapsed().as_secs_f64();
        laid_out += result.laid_out;
    }
    Stats {
        micros: elapsed * 1e6 / frames as f64,
        callbacks: (CALLBACKS.load(Ordering::Relaxed) - start_callbacks) as f64 / frames as f64,
        laid_out,
    }
}

fn report(scenario: &str, nodes: usize, frames: usize, s: &Stats) {
    println!("{scenario:<26} {nodes:>6} {frames:>7} {:>10.1} {:>10.2} {:>9}", s.micros, s.callbacks, s.laid_out);
}

fn scenarios(rows: usize, cols: usize) {
    // Cold: the first frame creates every node, and has to measure every cell.
    let mut scene = Scene::new(rows, cols);
    scene.build(0, None);
    let nodes = scene.nodes();
    let cold = run(&mut scene, 1, |_| 800.0, |_, _| {});
    report("cold first frame", nodes, 1, &cold);

    // Nothing changed and the space is the same: reconcile only, layout is skipped.
    let steady = run(&mut scene, 1000, |_| 800.0, |_, _| {});
    report("steady (unchanged)", nodes, 1000, &steady);

    // The window is resized back and forth: every frame is laid out, with the measure cache warm after a while.
    run(&mut scene, 50, |i| 800.0 + (i % 2) as f32 * 20.0, |_, _| {});
    let resize = run(&mut scene, 300, |i| 800.0 + (i % 2) as f32 * 20.0, |_, _| {});
    report("resize back and forth", nodes, 300, &resize);

    // Typing in one cell: its text is new on every frame.
    let before = scene.h.regs.measures.len();
    let typing = run(&mut scene, 300, |_| 800.0, |s, i| s.build(0, Some((rows / 2, 0, (1 << 40) + i as u64))));
    report("typing in one cell", nodes, 300, &typing);
    println!("{:<26} cache entries added while typing: {}", "", scene.h.regs.measures.len() as i64 - before as i64);

    // Scrolling a long list by one row per frame: a row of new content enters, positions stay.
    let mut scene = Scene::new(rows, cols);
    scene.build(0, None);
    scene.frame(800.0);
    let scroll = run(&mut scene, 300, |_| 800.0, |s, i| s.build(i + 1, None));
    report("scroll one row per frame", nodes, 300, &scroll);
    println!("{:<26} cache entries after scrolling: {}", "", scene.h.regs.measures.len());
}

#[test]
#[ignore = "baseline measurement, run explicitly (see the module docs)"]
fn baseline() {
    measure::set_callback(Some(bench_measure));
    println!();
    println!("{:<26} {:>6} {:>7} {:>10} {:>10} {:>9}", "scenario", "nodes", "frames", "us/frame", "callbacks", "laid_out");
    for (rows, cols) in [(30, 5), (300, 8)] {
        println!("-- {rows} rows x {cols} columns");
        scenarios(rows, cols);
    }
    measure::set_callback(None);
}
