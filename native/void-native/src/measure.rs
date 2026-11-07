//! Measurement caching. Every measured leaf carries a hash of its content (text, font, wrapping) computed by C#.
//! Sizes are measured by a C# callback and cached per hash, so every node showing the same content shares the
//! answers, including nodes created later (e.g. rows scrolling into view). Nothing here has to be registered or
//! released: content that has not been asked for in a while is dropped from the cache and measured again if it
//! comes back.

use std::collections::HashMap;
use std::sync::atomic::{AtomicUsize, Ordering};
use taffy::prelude::*;

/// How the available width constrains a measurement. The width passed alongside is only meaningful for
/// `Exact` and `FitContent`.
#[repr(u32)]
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum MeasureMode {
    /// The width is fixed.
    Exact = 0,
    /// The width is the most that is available.
    FitContent = 1,
    /// As narrow as the content can be.
    MinContent = 2,
    /// As wide as the content wants to be.
    MaxContent = 3,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct MeasureSize {
    pub width: f32,
    pub height: f32,
}

/// Measures the content of the record at index `record` of the frame being laid out and writes its size to `out`.
/// C# keeps the content of each record of the frame it handed over, so a record index is all it needs.
pub type MeasureCallback = extern "C" fn(record: u32, mode: MeasureMode, width: f32, out: *mut MeasureSize);

static CALLBACK: AtomicUsize = AtomicUsize::new(0);

pub fn set_callback(callback: Option<MeasureCallback>) {
    CALLBACK.store(callback.map_or(0, |f| f as usize), Ordering::Release);
}

fn callback() -> Option<MeasureCallback> {
    match CALLBACK.load(Ordering::Acquire) {
        0 => None,
        // SAFETY: only ever stored from a `MeasureCallback` in `set_callback`.
        p => Some(unsafe { std::mem::transmute::<usize, MeasureCallback>(p) }),
    }
}

/// How many answers each piece of content remembers.
/// Taffy requires answers for several measure modes in a layout pass (min-content, max-content, etc.) in order to find the ideal layout.
const ANSWERS_PER_CONTENT: usize = 8;

/// Content is dropped from the cache once it has not been asked for in this many layout passes. Layout is skipped
/// when nothing changed, so this counts passes rather than frames.
const KEEP_LAYOUTS: u64 = 1024;

/// How often (in layout passes) the cache is checked for content to drop.
const SWEEP_EVERY: u64 = 256;

#[derive(Default)]
struct Answers {
    /// Cache entries with (mode, width) as key, returning size. Replaces oldest entry first once full.
    entries: Vec<(MeasureMode, f32, Size<f32>)>,
    next: usize,
    /// The layout pass in which this content was last asked for.
    last_used: u64,
}

#[derive(Default)]
pub struct MeasureCache {
    /// Answers per content hash.
    content: HashMap<u64, Answers>,
    /// Layout passes so far.
    layouts: u64,
    pub callback_calls: u64,
}

impl MeasureCache {
    /// Number of distinct contents currently remembered.
    pub fn len(&self) -> usize {
        self.content.len()
    }

    /// Marks the start of a layout pass, and every so often drops content that has not been used for a while.
    pub fn begin_layout(&mut self) {
        self.layouts += 1;
        if self.layouts % SWEEP_EVERY == 0 {
            let layouts = self.layouts;
            self.content.retain(|_, answers| answers.last_used + KEEP_LAYOUTS > layouts);
        }
    }

    /// Answers Taffy's measure request for a leaf, from the cache or by asking C#.
    ///
    /// `hash` identifies the content (never 0); `record` is where C# finds it for the frame being laid out.
    pub fn measure(&mut self, hash: u64, record: u32, known: Size<Option<f32>>, available: Size<AvailableSpace>) -> Size<f32> {
        // Set measure mode and available width for measuring.
        let (mode, width) = match (known.width, available.width) {
            (Some(w), _) => (MeasureMode::Exact, w),
            (None, AvailableSpace::Definite(w)) => (MeasureMode::FitContent, w),
            (None, AvailableSpace::MinContent) => (MeasureMode::MinContent, f32::INFINITY),
            (None, AvailableSpace::MaxContent) => (MeasureMode::MaxContent, f32::INFINITY),
        };

        // Check if the cache already contains answers for the content. If so, return it.
        let answers = self.content.entry(hash).or_default();
        answers.last_used = self.layouts;
        if let Some(&(_, _, size)) = answers.entries.iter().find(|(m, b, _)| *m == mode && *b == width) {
            return size;
        }

        // If the cache misses, try to get the callback.
        // The callback calls into C# to return actual sizing based on the content of the record (stored on the C# side.)
        // Once a new size is returned, update the answers cache.
        let Some(callback) = callback() else { return Size::ZERO };
        let mut out = MeasureSize::default();
        callback(record, mode, width, &mut out);
        self.callback_calls += 1;
        let size = Size { width: out.width, height: out.height };

        if answers.entries.len() < ANSWERS_PER_CONTENT {
            answers.entries.push((mode, width, size));
        } else {
            answers.entries[answers.next] = (mode, width, size);
            answers.next = (answers.next + 1) % ANSWERS_PER_CONTENT;
        }
        size
    }
}
