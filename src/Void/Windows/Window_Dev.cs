using System.Diagnostics;
using LudeonTK;
using UnityEngine;
using Verse;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Void.Windows;

/// <summary>
///     Playground for trying the native tree in game. Every section exercises something the refactors touched, and the
///     bar at the top shows what the native side did in the previous frame.
///     <list type="bullet">
///         <item>Typing: the measured text changes on every keystroke (measure hashes and the cache).</item>
///         <item>Rows: nodes come and go, with state of their own (key reuse, sweep, state cleanup).</item>
///         <item>Wrapping: one paragraph at changing widths (measure modes and widths for the same content).</item>
///         <item>Long list: rows are built and removed while scrolling (key reuse, scroll state).</item>
///         <item>Stress: a grid of distinct text cells, with switches that mimic the benchmark scenarios.</item>
///     </list>
/// </summary>
public class Window_Dev : Window
{
    private const string Paragraph =
        "The quick brown fox jumps over the lazy dog while a second, much longer sentence keeps going so that the " +
        "paragraph wraps onto several lines whenever the container is narrow, and needs fewer lines when it is wide.";

    // The sections, and the grid in its shared mode, use these on many nodes, so they stay shared instances.
    private static readonly Style SectionStyle =
        Column(GenUI.GapSmall).PadY(GenUI.GapTiny).PadX(GenUI.GapSmall);

    private static readonly Style ButtonRowStyle = Box().Flex().FlexWrap().Gap(GenUI.GapTiny);
    private static readonly Style GridRowStyle = Box().Flex().WidthFull();
    private static readonly Style GridCellStyle = Box().Grow().FlexBasis(0f).MinWidth(0f).Font(GameFont.Tiny);

    private static readonly Style HintStyle = Box().Font(GameFont.Tiny).TextColor(new Color(1f, 1f, 1f, 0.6f));
    private static readonly Style ItemTextStyle = Box().Grow().Anchor(TextAnchor.MiddleLeft);

    private static readonly StyleCache<int> WidthStyles = new(width => Box().Width(width));

    private readonly List<string> _items = Enumerable.Range(1, 10000).Select(i => $"Item {i}").ToList();
    private readonly List<DevRow> _rows = [];

    private readonly UITree _tree = new();
    private float _buildKb;
    private float _buildMs;

    private int _callbacksPerFrame;
    private bool _churn;
    private int _cols = 5;
    private float _drawMs;
    private int _gcAtReset;
    private ulong _lastCallbacks;
    private string _lastClicked = "nothing yet";
    private int _nextRowId;
    private bool _resetBuildStats = true;
    private bool _resizeAnimation;
    private int _rowCount = 30;
    private bool _stableIds = true;
    private int _statsFrame = -1;
    private StyleMode _styleMode = StyleMode.Shared;
    private string _text = "Type here: this text is measured again with every keystroke.";
    private int _typedNumber = 5;
    private float _worstBuildMs;
    private int _wrapWidth = 360;

    public Window_Dev()
    {
        resizeable = true;
        draggable = true;
        doCloseX = true;
        absorbInputAroundWindow = false;
        closeOnClickedOutside = false;
    }

    public override Vector2 InitialSize => new(760f, 760f);

    /// <summary>
    ///     The main menu is hidden while any dialog-layer window is open, except for debug windows (see
    ///     <c>UIRoot_Entry.ShouldDoMainMenu</c>), which is what the game's own dev windows rely on as well.
    /// </summary>
    public override bool IsDebug => true;

    [DebugAction("Void", "Open dev window", allowedGameStates = AllowedGameStates.Invalid)]
    public static void Open()
    {
        if (Find.WindowStack.IsOpen<Window_Dev>()) Find.WindowStack.TryRemove(typeof(Window_Dev));
        else Find.WindowStack.Add(new Window_Dev());
    }

    public override void PostClose()
    {
        base.PostClose();
        _tree.Dispose();
    }

    public override void DoWindowContents(Rect inRect)
    {
        UpdateStats();
        var timed = Event.current.type == EventType.Repaint;

        var buildsBefore = _tree.BuildCount;
        var collectionsBefore = GC.CollectionCount(0);
        var memoryBefore = GC.GetTotalMemory(false);
        var watch = Stopwatch.StartNew();
        _tree.Build(b =>
        {
            // The bar draws its own text, so showing the numbers does not add measure callbacks to what it reports.
            b.Div(draw: DrawStats, style: Box().Height(72f).WidthFull().Shrink(0f));
            b.Div(scroll =>
            {
                TypingSection(scroll);
                RowsSection(scroll);
                WrappingSection(scroll);
                ListSection(scroll);
                StressSection(scroll);
            }, style: Column(GenUI.GapSmall).Flex1().MinHeight(0f).OverflowYAuto());
        }, Column(GenUI.GapSmall).SizeFull());
        var built = (float)watch.Elapsed.TotalMilliseconds;
        var allocated = GC.GetTotalMemory(false) - memoryBefore;
        var collected = GC.CollectionCount(0) != collectionsBefore;

        // A build happens on the first event of a frame (usually Layout), and later events skip it, so only calls that
        // actually built are sampled.
        if (_tree.BuildCount != buildsBefore) RecordBuild(built, allocated, collected);

        watch.Restart();
        _tree.Draw(inRect);
        var drawn = (float)watch.Elapsed.TotalMilliseconds;

        // Only paints count: this is the average cost of what the repaint did.
        if (!timed) return;
        _drawMs = Mathf.Lerp(_drawMs, drawn, 0.05f);
    }

    /// <summary>
    ///     Build time, memory allocated during it, and the worst build since the last reset. A build during which the
    ///     collector ran says nothing about allocation (the heap shrank), so it only counts for time.
    /// </summary>
    private void RecordBuild(float ms, long allocatedBytes, bool collected)
    {
        var kb = allocatedBytes / 1024f;
        if (_resetBuildStats)
        {
            _resetBuildStats = false;
            _buildMs = ms;
            _buildKb = collected ? 0f : kb;
            _worstBuildMs = ms;
            _gcAtReset = GC.CollectionCount(0);
            return;
        }

        _buildMs = Mathf.Lerp(_buildMs, ms, 0.05f);
        if (!collected) _buildKb = Mathf.Lerp(_buildKb, kb, 0.05f);
        _worstBuildMs = Mathf.Max(_worstBuildMs, ms);
    }

    /// <summary>
    ///     The measure callbacks of the previous frame: all of them happen while the tree is drawn, and a frame has
    ///     several events, so the difference is taken once at the start of each frame.
    /// </summary>
    private void UpdateStats()
    {
        if (Time.frameCount == _statsFrame) return;
        _statsFrame = Time.frameCount;

        var callbacks = NativeMethods.void_measure_callback_count();
        _callbacksPerFrame = (int)(callbacks - _lastCallbacks);
        _lastCallbacks = callbacks;
    }

    private void DrawStats(Rect r)
    {
        Widgets.DrawBoxSolid(r, new Color(0f, 0f, 0f, 0.35f));
        using (new TextBlock(GameFont.Tiny, TextAnchor.UpperLeft, false))
        {
            var inner = r.ContractedBy(4f);
            Widgets.Label(inner,
                $"nodes {_tree.NodeCount}   laid out last frame: {(_tree.LastFrameLaidOut ? "yes" : "no")}   " +
                $"measure callbacks last frame: {_callbacksPerFrame}   cache entries: {NativeMethods.void_measure_cache_len()}");
            Widgets.Label(inner with { y = inner.y + 18f },
                $"build {_buildMs:F2} ms   draw (incl. native frame) {_drawMs:F2} ms   (averaged over paints)");
            Widgets.Label(inner with { y = inner.y + 36f },
                $"styles: {_styleMode}   build allocs {_buildKb:F1} KB/frame   worst build {_worstBuildMs:F2} ms   " +
                $"gen0 GCs since reset: {GC.CollectionCount(0) - _gcAtReset}   native styles: {StyleRegistry.Count}");
        }
    }

    // Typing: the text of a leaf is new on every keystroke.
    private void TypingSection(UIBranch b)
    {
        b.Collapsible("Typing", c =>
        {
            c.Div(s =>
            {
                s.Text("A new measure hash per keystroke; callbacks should be about 3 on that frame and 0 otherwise. " +
                       "Cache entries grow while typing and are dropped after a while.", HintStyle);
                s.Input(_text, v => _text = v);
                s.Text(_text);
                s.Text($"{_text.Length} characters");
                s.InputNumber(_typedNumber, v => _typedNumber = v, 0, 999);
            }, style: SectionStyle);
        }, true);
    }

    // Rows: nodes appear and disappear and each keeps state of its own.
    private void RowsSection(UIBranch b)
    {
        b.Collapsible("Rows (keys and state)", c =>
        {
            c.Div(s =>
            {
                s.Text(
                    "Open a row, change its number, then remove another one. With stable ids a row keeps its state; " +
                    "with positional ids the state stays at its position instead.", HintStyle);
                s.Div(buttons =>
                {
                    buttons.Button("Add row", onClick: _ => _rows.Add(new DevRow(_nextRowId++)));
                    buttons.Button("Remove first", onClick: _ =>
                    {
                        if (_rows.Count > 0) _rows.RemoveAt(0);
                    });
                    buttons.Button("Remove last", onClick: _ =>
                    {
                        if (_rows.Count > 0) _rows.RemoveAt(_rows.Count - 1);
                    });
                    buttons.Button("Clear", onClick: _ => _rows.Clear());
                    buttons.Button(_stableIds ? "Ids: stable" : "Ids: positional",
                        onClick: _ => _stableIds = !_stableIds);
                }, style: ButtonRowStyle);

                foreach (var row in _rows)
                {
                    var item = row;
                    s.Collapsible($"Row {item.Id}", inner =>
                    {
                        inner.Text($"Row {item.Id} holds {item.Value}. It was created as number {item.Id}.");
                        inner.InputNumber(item.Value, v => item.Value = v, 0, 999);
                    }, id: _stableIds ? $"row{item.Id}" : null);
                }
            }, style: SectionStyle);
        }, true);
    }

    // Wrapping: the same paragraph gets measured at the widths of a changing container.
    private void WrappingSection(UIBranch b)
    {
        b.Collapsible("Wrapping", c =>
        {
            c.Div(s =>
            {
                s.Text("Change the width: the paragraph is measured per width once, and again from the cache when " +
                       "the width comes back.", HintStyle);
                s.InputNumber(_wrapWidth, v => _wrapWidth = v, 100, 700);
                s.Div(box => box.Text(Paragraph), style: WidthStyles.Get(_wrapWidth),
                    draw: r => Widgets.DrawBox(r));
            }, style: SectionStyle);
        });
    }

    // A long list that builds only the rows in view.
    private void ListSection(UIBranch b)
    {
        b.Collapsible("Long list (10 000 items)", c =>
        {
            c.Div(s =>
            {
                s.Text(
                    $"Scroll fast: rows are built and removed as they enter and leave the view. Last clicked: {_lastClicked}",
                    HintStyle);
                s.List(_items, (row, item) =>
                {
                    row.Text(item, ItemTextStyle);
                    row.Button("Pick", size: ComponentSize.Small, onClick: _ => _lastClicked = item);
                }, 24f, item => item, style: Components.Components.ListMaxItems(10, 24f));
            }, style: SectionStyle);
        });
    }

    // A grid of distinct texts, with switches that repeat the benchmark scenarios.
    private void StressSection(UIBranch b)
    {
        b.Collapsible("Stress", c =>
        {
            c.Div(s =>
            {
                s.Text("Churn changes one cell on every frame (about 3 callbacks per frame). Resize alternates the " +
                       "width by a few pixels (layout every frame, callbacks only while the cache is cold).",
                    HintStyle);
                s.Div(controls =>
                {
                    controls.InputNumber(_rowCount, v => _rowCount = v, 1, 300);
                    controls.InputNumber(_cols, v => _cols = v, 1, 10);
                    controls.Button(_churn ? "Churn: on" : "Churn: off", onClick: _ => _churn = !_churn);
                    controls.Button(_resizeAnimation ? "Resize: on" : "Resize: off",
                        onClick: _ => _resizeAnimation = !_resizeAnimation);
                    controls.Button($"Styles: {_styleMode}", onClick: _ => CycleStyleMode());
                    controls.Button("Reset stats", onClick: _ => _resetBuildStats = true);
                }, style: ButtonRowStyle);

                var width = 640 + (_resizeAnimation ? Time.frameCount % 2 * 20 : 0);
                s.Div(grid =>
                {
                    for (var r = 0; r < _rowCount; r++)
                    {
                        var rowIndex = r;
                        grid.Div(row =>
                        {
                            for (var col = 0; col < _cols; col++)
                                row.Text(CellText(rowIndex, col), CellStyle());
                        }, style: RowStyle());
                    }
                }, style: WidthStyles.Get(width));
            }, style: SectionStyle);
        });
    }

    private void CycleStyleMode()
    {
        _styleMode = (StyleMode)(((int)_styleMode + 1) % Enum.GetValues(typeof(StyleMode)).Length);
        _resetBuildStats = true;
    }

    // The stress grid's styles, with the same content in every mode: only where the instance comes from differs.
    private Style CellStyle()
    {
        return _styleMode switch
        {
            StyleMode.Inline => Box().Grow().FlexBasis(0f).MinWidth(0f).Font(GameFont.Tiny),
            _ => GridCellStyle
        };
    }

    private Style RowStyle()
    {
        return _styleMode switch
        {
            StyleMode.Inline => Box().Flex().WidthFull(),
            _ => GridRowStyle
        };
    }

    private string CellText(int row, int col)
    {
        // Distinct text per cell, between one and a few words, so some cells wrap and some do not.
        var words = 1 + (row * 3 + col) % 5;
        var text = $"R{row}C{col}" + string.Concat(Enumerable.Repeat(" word", words - 1));
        return _churn && row == _rowCount / 2 && col == 0 ? $"{text} #{Time.frameCount}" : text;
    }

    /// <summary>Where the stress grid's styles come from.</summary>
    private enum StyleMode
    {
        /// <summary>One static instance, shared by every node.</summary>
        Shared,

        /// <summary>A new instance for every node on every build, as an inline style would be.</summary>
        Inline
    }

    private sealed class DevRow(int id)
    {
        public int Id { get; } = id;
        public int Value { get; set; } = id * 10;
    }
}