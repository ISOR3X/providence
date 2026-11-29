//! The retained tree. C# describes the whole UI every frame as a flat pre-order list of [`NodeRecord`]s;
//! [`VoidTree::frame`] reconciles that against the previous frame, lays it out when anything changed, and
//! writes one [`NodeOut`] per record.

use taffy::compute_leaf_layout;
use taffy::prelude::*;
use taffy::style::Overflow;

use crate::measure::MeasureCache;
use crate::style::{AutoOverflow, StyleRegistry};

/// How many times one frame may lay out again because an `Auto` container started or stopped scrolling. One extra
/// pass settles a single container; nested ones can take another each, since an inner container's scrollbar can
/// change whether its parent's content fits.
const MAX_AUTO_PASSES: usize = 4;

/// Slack when comparing content to its container, so rounding does not make a container that fits scroll.
const FIT_EPSILON: f32 = 0.5;

/// One node of this frame's description, in pre-order (a parent always comes before its children).
#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct NodeRecord {
    /// The node's identity across frames, assigned by C#. Keys are small and dense: C# hands them out in order
    /// and reuses a key once its node is gone from its frames. A key that shows up again, even in the very frame
    /// after its node vanished, is simply updated to its new description. They index [`VoidTree`]'s node table.
    pub key: u64,
    /// Index one past this node's last descendant. Children of record `i` are found by starting at `i + 1`
    /// and jumping from each child to its `subtree_end`.
    pub subtree_end: u32,
    /// Style handle, 0 = default style.
    pub style: u32,
    /// Hash of the content to measure (text, font, wrapping), 0 = not measured. Nodes with the same hash share
    /// their measurements. On a measure callback C# finds the content again through the record's index.
    pub measure_hash: u64,
}

// Bits of `NodeOut::flags`.
pub const NODE_SCROLL_X: u32 = 0x1;
pub const NODE_SCROLL_Y: u32 = 0x2;
/// The node hides what sticks out of it on this axis, without scrolling (`Hidden` or `Clip`).
pub const NODE_CLIP_X: u32 = 0x4;
pub const NODE_CLIP_Y: u32 = 0x8;

/// Layout of one record. Positions are absolute, except that children of a scroll container are relative
/// to the container's content (the coordinate space of `Widgets.BeginScrollView`).
#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct NodeOut {
    pub x: f32,
    pub y: f32,
    pub width: f32,
    pub height: f32,
    pub content_width: f32,
    pub content_height: f32,
    pub scrollbar_width: f32,
    pub scrollbar_height: f32,
    pub flags: u32,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct FrameResult {
    /// 1 when layout was recomputed this frame.
    pub laid_out: u32,
    pub root_width: f32,
    pub root_height: f32,
}

struct NodeEntry {
    id: NodeId,
    style: u32,
    measure: u64,
    /// Index of the node's record in the frame being laid out, for measure callbacks.
    record: u32,
    /// Frame generation in which this key was last described.
    seen: u32,
    /// For the axes the style leaves `Auto`: whether the node is laid out as scrolling there now. Kept across
    /// frames, so a container only switches when its content starts or stops fitting.
    scrolling: AutoOverflow,
    children: Vec<NodeId>,
}

/// The style a node is laid out with: its registered one, with each `Auto` axis made `Scroll` or `Hidden`.
fn resolved_style(styles: &StyleRegistry, handle: u32, scrolling: AutoOverflow) -> Style {
    let mut style = styles.get(handle).unwrap().clone();
    let auto = styles.auto(handle);
    let mode = |on: bool| if on { Overflow::Scroll } else { Overflow::Hidden };
    if auto.x {
        style.overflow.x = mode(scrolling.x);
    }
    if auto.y {
        style.overflow.y = mode(scrolling.y);
    }
    style
}

/// The `NodeOut` content size of a laid out node: the area its scroll view's content has to cover.
fn content_size(layout: &Layout) -> (f32, f32) {
    // The overflow rect is measured from the padding box; children are positioned from the border box, which is
    // what the scroll view's content rect has to cover.
    (layout.border.left + layout.scrollable_overflow_rect.right, layout.border.top + layout.scrollable_overflow_rect.bottom)
}

pub struct VoidTree {
    /// Node context is the node's key, through which a measure request finds the node's content hash and record.
    taffy: TaffyTree<u64>,
    /// Indexed by [`NodeRecord::key`]; `None` for keys not currently in use.
    nodes: Vec<Option<NodeEntry>>,
    generation: u32,
    last_available: Option<(f32, f32)>,
    /// Whether the last layout ran out of passes while `Auto` containers were still switching, so the next frame has
    /// to lay out again even when nothing changed.
    unsettled: bool,
    // Scratch buffers, reused every frame.
    stale: Vec<usize>,
    ids: Vec<NodeId>,
    children: Vec<NodeId>,
    origins: Vec<(u32, f32, f32)>,
}

impl Default for VoidTree {
    fn default() -> Self {
        Self {
            taffy: TaffyTree::new(),
            nodes: Vec::new(),
            generation: 0,
            last_available: None,
            unsettled: false,
            stale: Vec::new(),
            ids: Vec::new(),
            children: Vec::new(),
            origins: Vec::new(),
        }
    }
}

fn available(v: f32) -> AvailableSpace {
    if v.is_finite() && v >= 0.0 {
        AvailableSpace::Definite(v)
    } else if v == f32::NEG_INFINITY {
        AvailableSpace::MinContent
    } else {
        AvailableSpace::MaxContent
    }
}

impl VoidTree {
    pub fn node_count(&self) -> usize {
        self.nodes.iter().flatten().count()
    }

    fn validate(&self, records: &[NodeRecord], styles: &StyleRegistry) -> Result<(), String> {
        let n = records.len();
        if n == 0 {
            return Err("frame has no records".into());
        }
        // Keys are dense, so a new key can at most extend the table by one per record. Anything larger is a bug
        // on the C# side, and would otherwise allocate a huge table.
        let max_key = self.nodes.len() + n;
        if records[0].subtree_end as usize != n {
            return Err(format!("root subtree_end is {}, expected {n}", records[0].subtree_end));
        }
        for (i, r) in records.iter().enumerate() {
            let end = r.subtree_end as usize;
            if end <= i || end > n {
                return Err(format!("record {i}: subtree_end {end} out of range"));
            }
            if r.key as usize >= max_key {
                return Err(format!("record {i}: key {} is not a dense key (table holds {})", r.key, self.nodes.len()));
            }
            if styles.get(r.style).is_none() {
                return Err(format!("record {i}: unknown style handle {}", r.style));
            }
        }
        Ok(())
    }

    /// After a layout pass: makes every `Auto` container scroll on the axes its content overflows, and stop where it
    /// fits again. Returns whether any switched, in which case the layout is stale.
    ///
    /// A container only stops scrolling once its content fits in the space the scrollbar took too. That cannot
    /// flip back on the next pass: without the scrollbar the content gets more room, and more room never makes it
    /// taller (or, for a horizontal scroller, wider).
    fn switch_auto_containers(&mut self, records: &[NodeRecord], styles: &StyleRegistry) -> Result<bool, String> {
        let mut switched = false;
        for (i, r) in records.iter().enumerate() {
            let auto = styles.auto(r.style);
            if !auto.any() {
                continue;
            }

            let layout = self.taffy.layout(self.ids[i]).map_err(|e| e.to_string())?;
            let (content_width, content_height) = content_size(layout);
            // The room the content has: the node, minus the scrollbars it shows right now.
            let room_width = layout.size.width - layout.scrollbar_size.width;
            let room_height = layout.size.height - layout.scrollbar_size.height;

            let entry = self.nodes[r.key as usize].as_mut().unwrap();
            let mut next = entry.scrolling;
            if auto.x {
                next.x = content_width > room_width + FIT_EPSILON;
            }
            if auto.y {
                next.y = content_height > room_height + FIT_EPSILON;
            }
            if next != entry.scrolling {
                entry.scrolling = next;
                self.taffy.set_style(entry.id, resolved_style(styles, r.style, next)).map_err(|e| e.to_string())?;
                switched = true;
            }
        }
        Ok(switched)
    }

    #[allow(clippy::too_many_arguments)] // mirrors the C entry point one to one
    pub fn frame(
        &mut self,
        records: &[NodeRecord],
        available_width: f32,
        available_height: f32,
        origin: (f32, f32),
        styles: &StyleRegistry,
        measures: &mut MeasureCache,
        out: &mut [NodeOut],
    ) -> Result<FrameResult, String> {
        self.validate(records, styles)?;
        if out.len() < records.len() {
            return Err(format!("output buffer holds {} entries, need {}", out.len(), records.len()));
        }

        self.generation = self.generation.wrapping_add(1);
        let generation = self.generation;
        let mut changed = false;

        // 1. Find or create the node for every record and bring its style and measure up to date.
        self.ids.clear();
        for (i, r) in records.iter().enumerate() {
            let slot = r.key as usize;
            if slot >= self.nodes.len() {
                self.nodes.resize_with(slot + 1, || None);
            }

            let entry = match &mut self.nodes[slot] {
                Some(entry) => {
                    if entry.seen == generation {
                        return Err(format!("record {i}: key {} appears twice in one frame", r.key));
                    }
                    if entry.style != r.style {
                        // A container that was scrolling stays so under its new style, if that is `Auto` too.
                        let style = resolved_style(styles, r.style, entry.scrolling);
                        self.taffy.set_style(entry.id, style).map_err(|e| e.to_string())?;
                        entry.style = r.style;
                        changed = true;
                    }
                    if entry.measure != r.measure_hash {
                        // Also marks the node dirty, so it is measured again.
                        let ctx = (r.measure_hash != 0).then_some(r.key);
                        self.taffy.set_node_context(entry.id, ctx).map_err(|e| e.to_string())?;
                        entry.measure = r.measure_hash;
                        changed = true;
                    }
                    entry
                }
                empty @ None => {
                    let style = resolved_style(styles, r.style, AutoOverflow::default());
                    let id = if r.measure_hash != 0 {
                        self.taffy.new_leaf_with_context(style, r.key)
                    } else {
                        self.taffy.new_leaf(style)
                    }
                    .map_err(|e| e.to_string())?;
                    changed = true;
                    empty.insert(NodeEntry {
                        id,
                        style: r.style,
                        measure: r.measure_hash,
                        record: i as u32,
                        seen: generation,
                        scrolling: AutoOverflow::default(),
                        children: Vec::new(),
                    })
                }
            };
            entry.seen = generation;
            entry.record = i as u32;
            self.ids.push(entry.id);
        }

        // 2. Attach children. Only parents whose child list differs from last frame are touched, which also
        //    covers pure reorders.
        for (i, r) in records.iter().enumerate() {
            let end = r.subtree_end as usize;
            self.children.clear();
            let mut j = i + 1;
            while j < end {
                let child_end = records[j].subtree_end as usize;
                if child_end > end {
                    return Err(format!("record {j}: subtree_end {child_end} exceeds its parent's ({end})"));
                }
                self.children.push(self.ids[j]);
                j = child_end;
            }

            let entry = self.nodes[r.key as usize].as_mut().unwrap();
            if entry.children != self.children {
                self.taffy.set_children(entry.id, &self.children).map_err(|e| e.to_string())?;
                entry.children.clone_from(&self.children);
                changed = true;
            }
        }

        // 3. Remove nodes that were not described this frame. Detach every removed node's children first, so
        //    no removal has to look at a node that is already gone.
        //    C# works out for itself which keys are gone (the ones it did not describe), so nothing is reported back.
        self.stale.clear();
        for (key, slot) in self.nodes.iter().enumerate() {
            if matches!(slot, Some(entry) if entry.seen != generation) {
                self.stale.push(key);
            }
        }
        if !self.stale.is_empty() {
            changed = true;
            for &key in &self.stale {
                let entry = self.nodes[key].as_mut().unwrap();
                if !entry.children.is_empty() {
                    self.taffy.set_children(entry.id, &[]).map_err(|e| e.to_string())?;
                    entry.children.clear();
                }
            }
            for &key in &self.stale {
                let entry = self.nodes[key].take().unwrap();
                self.taffy.remove(entry.id).map_err(|e| e.to_string())?;
            }
        }

        // 4. Lay out, but only when something changed or the space did.
        let root = self.ids[0];
        let space = (available_width, available_height);
        let laid_out = changed || self.unsettled || self.last_available != Some(space);
        if laid_out {
            measures.begin_layout();
            // `Auto` containers are laid out as they were last frame, then switched where that turned out wrong
            // and laid out again. Only the frame in which content starts or stops fitting pays for the extra pass.
            self.unsettled = true;
            for _ in 0..MAX_AUTO_PASSES {
                let nodes = &self.nodes;
                self.taffy
                    .compute_layout_with_measure(
                        root,
                        Size { width: available(available_width), height: available(available_height) },
                        |inputs, _node, context, style| {
                            compute_leaf_layout(inputs, style, |_, _| 0.0, |known, avail| {
                                match context.and_then(|&mut key| nodes[key as usize].as_ref()) {
                                    Some(entry) => measures.measure(entry.measure, entry.record, known, avail),
                                    None => Size::ZERO,
                                }
                            })
                        },
                    )
                    .map_err(|e| e.to_string())?;
                if !self.switch_auto_containers(records, styles)? {
                    self.unsettled = false;
                    break;
                }
            }
            self.last_available = Some(space);
        }

        // 5. Write absolute rects. The stack holds (subtree_end, child origin) for each open ancestor.
        self.origins.clear();
        for (i, r) in records.iter().enumerate() {
            while matches!(self.origins.last(), Some(&(end, _, _)) if end as usize <= i) {
                self.origins.pop();
            }
            let (ox, oy) = self.origins.last().map_or(origin, |&(_, x, y)| (x, y));

            let layout = self.taffy.layout(self.ids[i]).map_err(|e| e.to_string())?;
            let style = styles.get(r.style).unwrap();
            let auto = styles.auto(r.style);
            let scrolling = self.nodes[r.key as usize].as_ref().unwrap().scrolling;
            let mut flags = 0;
            if if auto.x { scrolling.x } else { style.overflow.x == Overflow::Scroll } {
                flags |= NODE_SCROLL_X;
            }
            if if auto.y { scrolling.y } else { style.overflow.y == Overflow::Scroll } {
                flags |= NODE_SCROLL_Y;
            }
            // An `Auto` axis that does not scroll has nothing sticking out, so it is not clipped.
            if !auto.x && matches!(style.overflow.x, Overflow::Hidden | Overflow::Clip) {
                flags |= NODE_CLIP_X;
            }
            if !auto.y && matches!(style.overflow.y, Overflow::Hidden | Overflow::Clip) {
                flags |= NODE_CLIP_Y;
            }

            let (content_width, content_height) = content_size(layout);
            let o = NodeOut {
                x: ox + layout.location.x,
                y: oy + layout.location.y,
                width: layout.size.width,
                height: layout.size.height,
                content_width,
                content_height,
                scrollbar_width: layout.scrollbar_size.width,
                scrollbar_height: layout.scrollbar_size.height,
                flags,
            };
            out[i] = o;

            if r.subtree_end as usize > i + 1 {
                // Only a scroll view has coordinates of its own; a clip leaves them as they are.
                let scrolls = flags & (NODE_SCROLL_X | NODE_SCROLL_Y) != 0;
                let child_origin = if scrolls { (0.0, 0.0) } else { (o.x, o.y) };
                self.origins.push((r.subtree_end, child_origin.0, child_origin.1));
            }
        }

        Ok(FrameResult {
            laid_out: laid_out as u32,
            root_width: out[0].width,
            root_height: out[0].height,
        })
    }
}
