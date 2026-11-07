using System.Diagnostics;
using LudeonTK;
using UnityEngine;
using Verse;
using Void.Components;
using Void.Native;
using static Void.Components.Components;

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

    private static readonly Style RootStyle = new()
    {
        display = TaffyDisplay.Flex,
        flexDirection = TaffyFlexDirection.Column,
        width = Dimension.Percent(1f),
        height = Dimension.Percent(1f),
        gap = new TaffyAxes(Dimension.Px(GenUI.GapSmall))
    };

    // The bar draws its own text, so showing the numbers does not add measure callbacks to what it reports.
    private static readonly Style StatsStyle = new()
    {
        height = Dimension.Px(54f),
        width = Dimension.Percent(1f),
        flexShrink = 0f
    };

    private static readonly Style ScrollAreaStyle = new()
    {
        display = TaffyDisplay.Flex,
        flexDirection = TaffyFlexDirection.Column,
        flexGrow = 1f,
        flexShrink = 1f,
        flexBasis = Dimension.Px(0f),
        minHeight = Dimension.Px(0f),
        overflowY = TaffyOverflow.Scroll,
        gap = new TaffyAxes(Dimension.Px(GenUI.GapSmall))
    };

    private static readonly Style SectionStyle = new()
    {
        display = TaffyDisplay.Flex,
        flexDirection = TaffyFlexDirection.Column,
        gap = new TaffyAxes(Dimension.Px(GenUI.GapSmall)),
        padding = new TaffyEdges(Dimension.Px(GenUI.GapTiny), Dimension.Px(GenUI.GapSmall))
    };

    private static readonly Style ButtonRowStyle = new()
    {
        display = TaffyDisplay.Flex,
        flexWrap = TaffyFlexWrap.Wrap,
        gap = new TaffyAxes(Dimension.Px(GenUI.GapTiny))
    };

    private static readonly Style GridRowStyle = new()
    {
        display = TaffyDisplay.Flex,
        width = Dimension.Percent(1f)
    };

    private static readonly Style GridCellStyle = new()
    {
        flexGrow = 1f,
        flexBasis = Dimension.Px(0f),
        minWidth = Dimension.Px(0f),
        fontSize = GameFont.Tiny
    };

    private static readonly Style HintStyle = new() { fontSize = GameFont.Tiny, color = new Color(1f, 1f, 1f, 0.6f) };
    private static readonly Style ItemTextStyle = new() { flexGrow = 1f, textAnchor = TextAnchor.MiddleLeft };

    private static readonly StyleCache<int> WidthStyles = new(width => new Style { width = Dimension.Px(width) });

    private readonly List<string> _items = Enumerable.Range(1, 10000).Select(i => $"Item {i}").ToList();
    private readonly List<DevRow> _rows = [];

    private readonly UITree _tree = new();

    private int _callbacksPerFrame;
    private bool _churn;
    private int _cols = 5;
    private ulong _lastCallbacks;
    private string _lastClicked = "nothing yet";
    private float _drawMs;
    private float _buildMs;
    private int _nextRowId;
    private bool _resizeAnimation;
    private int _rowCount = 30;
    private int _statsFrame = -1;
    private bool _stableIds = true;
    private string _text = "Type here: this text is measured again with every keystroke.";
    private int _typedNumber = 5;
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

        var watch = Stopwatch.StartNew();
        _tree.Build(b =>
        {
            b.Div(draw: DrawStats, style: StatsStyle);
            b.Div(scroll =>
            {
                TypingSection(scroll);
                RowsSection(scroll);
                WrappingSection(scroll);
                ListSection(scroll);
                StressSection(scroll);
            }, style: ScrollAreaStyle);
        }, RootStyle);
        var built = (float)watch.Elapsed.TotalMilliseconds;

        watch.Restart();
        _tree.Draw(inRect);
        var drawn = (float)watch.Elapsed.TotalMilliseconds;

        // Only paints count, and a build is skipped when one already happened this frame, so this is the average cost
        // of what the repaint did.
        if (!timed) return;
        _buildMs = Mathf.Lerp(_buildMs, built, 0.05f);
        _drawMs = Mathf.Lerp(_drawMs, drawn, 0.05f);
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
        Verse.Widgets.DrawBoxSolid(r, new Color(0f, 0f, 0f, 0.35f));
        using (new TextBlock(GameFont.Tiny, TextAnchor.UpperLeft, false))
        {
            var inner = r.ContractedBy(4f);
            Verse.Widgets.Label(inner,
                $"nodes {_tree.NodeCount}   laid out last frame: {(_tree.LastFrameLaidOut ? "yes" : "no")}   " +
                $"measure callbacks last frame: {_callbacksPerFrame}   cache entries: {NativeMethods.void_measure_cache_len()}");
            Verse.Widgets.Label(inner with { y = inner.y + 18f },
                $"build {_buildMs:F2} ms   draw (incl. native frame) {_drawMs:F2} ms   (averaged over paints)");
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
                s.Text("Open a row, change its number, then remove another one. With stable ids a row keeps its state; " +
                       "with positional ids the state stays at its position instead.", HintStyle);
                s.Div(buttons =>
                {
                    buttons.Button("Add row", onClick: _ => _rows.Add(new DevRow(_nextRowId++)));
                    buttons.Button("Remove first", onClick: _ => { if (_rows.Count > 0) _rows.RemoveAt(0); });
                    buttons.Button("Remove last", onClick: _ => { if (_rows.Count > 0) _rows.RemoveAt(_rows.Count - 1); });
                    buttons.Button("Clear", onClick: _ => _rows.Clear());
                    buttons.Button(_stableIds ? "Ids: stable" : "Ids: positional", onClick: _ => _stableIds = !_stableIds);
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
                    draw: r => Verse.Widgets.DrawBox(r));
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
                s.Text($"Scroll fast: rows are built and removed as they enter and leave the view. Last clicked: {_lastClicked}",
                    HintStyle);
                s.List(_items, (row, item) =>
                {
                    row.Text(item, ItemTextStyle);
                    row.Button("Pick", size: ComponentSize.Small, onClick: _ => _lastClicked = item);
                }, 24f, 10, item => item);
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
                       "width by a few pixels (layout every frame, callbacks only while the cache is cold).", HintStyle);
                s.Div(controls =>
                {
                    controls.InputNumber(_rowCount, v => _rowCount = v, 1, 300);
                    controls.InputNumber(_cols, v => _cols = v, 1, 10);
                    controls.Button(_churn ? "Churn: on" : "Churn: off", onClick: _ => _churn = !_churn);
                    controls.Button(_resizeAnimation ? "Resize: on" : "Resize: off",
                        onClick: _ => _resizeAnimation = !_resizeAnimation);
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
                                row.Text(CellText(rowIndex, col), GridCellStyle);
                        }, style: GridRowStyle);
                    }
                }, style: WidthStyles.Get(width));
            }, style: SectionStyle);
        });
    }

    private string CellText(int row, int col)
    {
        // Distinct text per cell, between one and a few words, so some cells wrap and some do not.
        var words = 1 + (row * 3 + col) % 5;
        var text = $"R{row}C{col}" + string.Concat(Enumerable.Repeat(" word", words - 1));
        return _churn && row == _rowCount / 2 && col == 0 ? $"{text} #{Time.frameCount}" : text;
    }

    private sealed class DevRow(int id)
    {
        public int Id { get; } = id;
        public int Value { get; set; } = id * 10;
    }
}
