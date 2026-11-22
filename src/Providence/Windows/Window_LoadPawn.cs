using RimWorld;
using UnityEngine;
using Verse;
using RimWorld.Planet;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Lists the pawn presets on disk, newest first, each with its thumbnail, name and what the preset says about the
///     pawn, like the game's own load window. A row is selected with a click and loaded with the button at the bottom
///     (Apply); the loaded pawn goes to the world pawns and to <c>onLoaded</c>.
/// </summary>
public sealed class Window_LoadPawn : Window_Picker<PresetEntry>
{
    private const float RowHeight = 56f;
    private const float PortraitSize = 48f;
    private static readonly Style PortraitStyle = Box().Width(PortraitSize).Height(PortraitSize).FlexNone();

    private readonly List<PresetEntry> _entries;
    private readonly Action<Pawn> _onLoaded;
    private readonly Window _owner;

    private Window_LoadPawn(List<PresetEntry> entries, Window owner, Action<Pawn> onLoaded)
        : base(entries, owner, "Load pawn", searchText: e => e.Name, rowLabel: e => e.Name,
            onApply: e => Load(e, onLoaded))
    {
        _entries = entries;
        _owner = owner;
        _onLoaded = onLoaded;
    }

    public override Vector2 InitialSize => new(620f, 560f);

    public static void Open(Window owner, Action<Pawn> onLoaded)
    {
        Find.WindowStack.Add(new Window_LoadPawn(PresetLibrary.List(), owner, onLoaded));
    }

    public override void PostClose()
    {
        base.PostClose();
        foreach (var entry in _entries) entry.Release();
    }

    private static void Load(PresetEntry entry, Action<Pawn> onLoaded)
    {
        var pawn = PersistenceUtility.LoadPawn(entry.Path);
        if (pawn == null)
        {
            Messages.Message($"Could not load {entry.Name}, see the log.", MessageTypeDefOf.RejectInput, false);
            return;
        }

        Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
        onLoaded(pawn);
    }

    protected override void DrawContent(UIBranch area, IReadOnlyList<PresetEntry> view)
    {
        area.List(view, DrawRow, RowHeight, itemKey: e => e.Path,
            rowDraw: (e, _) => r =>
            {
                if (IsHighlighted(e)) Widgets.DrawHighlightSelected(r);
                Widgets.DrawHighlightIfMouseover(r);
            },
            rowDrawAfter: (e, _) => r =>
            {
                if (Widgets.ButtonInvisible(r)) Select(e);
            },
            style: Box().Flex1().MinHeight(0f));
    }

    private void DrawRow(UIBranch row, PresetEntry entry)
    {
        row.Div(b =>
        {
            b.Div(draw: r =>
            {
                if (entry.Portrait != null) GUI.DrawTexture(r, entry.Portrait);
            }, style: PortraitStyle);

            b.Div(text =>
            {
                text.Text(entry.Name, Box().NoWrap());
                text.Text(Describe(entry.Summary).Colorize(ColoredText.SubtleGrayColor), Box().NoWrap());
            }, style: Column().Flex1().MinWidth(0f));

            b.Text(entry.Saved.ToString("g").Colorize(ColoredText.SubtleGrayColor), Box().NoWrap().FlexNone());
            b.Button(icon: TexButton.Delete, variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                onClick: _ => ConfirmDelete(entry), id: "delete");
        }, style: Row(GenUI.Gap).ItemsCenter().HeightFull().WidthFull().Padding(GenUI.GapTiny));
    }

    private static string Describe(PawnSummary summary)
    {
        var parts = new List<string> { $"{summary.Age}" };
        if (!summary.Xenotype.NullOrEmpty()) parts.Add(summary.Xenotype!);
        if (!summary.Kind.NullOrEmpty()) parts.Add(summary.Kind!);
        if (!summary.Faction.NullOrEmpty()) parts.Add(summary.Faction!);
        return string.Join(" · ", parts);
    }

    private void ConfirmDelete(PresetEntry entry)
    {
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation($"Delete the preset {entry.Name}?", () =>
        {
            PresetLibrary.Delete(entry);
            // The list is built from these entries; reopening is the simple way to have it without this one.
            Close();
            Open(_owner, _onLoaded);
        }, true));
    }
}
