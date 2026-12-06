using Verse;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>The styles layouts share, for tabs and for mods that arrange sections (<see cref="SlottedLayoutWorker{T}" />).</summary>
public static class LayoutStyles
{
    /// <summary>Two columns of equal width.</summary>
    public static readonly Style TwoColumns = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr());

    /// <summary>Two columns that each stack a heading over a section, by flowing the grid down the columns.</summary>
    public static readonly Style HeadingOverSection = Grid(GenUI.GapTiny)
        .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr())
        .GridFlow(TaffyGridAutoFlow.Column)
        .GridRows(TrackSizingFunction.AutoTrack(), TrackSizingFunction.AutoTrack());

    /// <summary>As many columns of at least <paramref name="min" /> as fit.</summary>
    public static Style AutoFit(float min)
    {
        return Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(min));
    }
}