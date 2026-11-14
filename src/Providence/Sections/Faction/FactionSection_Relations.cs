using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>
///     How the faction stands with each other faction. Between factions that use goodwill the relation follows from the
///     goodwill (hostile below -75, ally above 75), so that is what is edited; for the rest the relation itself is.
/// </summary>
public class FactionSection_Relations() : SectionWorker<Faction>("Relations", SectionCategory.General)
{
    private const float RowHeight = 28f;

    public override bool ShowFor(object obj)
    {
        return obj is Faction;
    }

    public override void DrawSectionContents(UIBranch b, Faction t, IEditorContext ctx)
    {
        var others = Find.FactionManager.AllFactionsInViewOrder.Where(f => f != t).ToList();
        if (others.Count == 0)
        {
            b.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
            return;
        }

        b.Table(others, GetColumns(t, ctx), RowHeight, 10, f => f.GetUniqueLoadID(),
            onRowHover: (r, other) => TooltipHandler.TipRegion(r, FactionTooltip(other)));
    }

    private static IReadOnlyList<TableColumn<Faction>> GetColumns(Faction self, IEditorContext ctx)
    {
        return
        [
            new TableColumn<Faction>("", (cell, other) =>
            {
                var (icon, color) = CrumbInfo.Icon(other);
                if (icon != null) cell.Icon(icon, color, ComponentSize.Large);
            }) { Width = TableColumnWidth.Fixed(36f) },
            TableColumn<Faction>.Text("Faction", other => CrumbInfo.Label(other), TableColumnWidth.Fill(3f)),
            new TableColumn<Faction>("Goodwill", (cell, other) => DrawGoodwill(cell, self, other))
                { Width = TableColumnWidth.Fixed(110f) },
            new TableColumn<Faction>("Relation", (cell, other) => DrawRelation(cell, self, other))
                { Width = TableColumnWidth.Fixed(110f) },
            new TableColumn<Faction>("", (cell, other) => cell.Button("View", variant: ComponentVariant.Soft,
                size: ComponentSize.Small, onClick: _ => ctx.Navigate(other), id: "view"))
                { Width = TableColumnWidth.Fixed(64f) }
        ];
    }

    private static bool UsesGoodwill(Faction a, Faction b)
    {
        return a.HasGoodwill && b.HasGoodwill;
    }

    private static void DrawGoodwill(UIBranch cell, Faction self, Faction other)
    {
        if (!UsesGoodwill(self, other))
        {
            cell.Text("-", Box().TextColor(ColoredText.SubtleGrayColor));
            return;
        }

        // The goodwill that counts can be lower than the one stored, when a situation caps it.
        var effective = self.GoodwillWith(other);
        var stored = self.BaseGoodwillWith(other);
        cell.InputNumber(stored, v => SetGoodwill(self, other, v), -100, 100,
            onHover: r =>
            {
                // The row has a tooltip of its own, drawn first: this one replaces it.
                TooltipHandler.ClearTooltipsFrom(r);
                var tip = GoodwillTooltip(self, other);
                if (effective != stored)
                    tip += $"\n\nStored: {stored}\nIn effect: {effective}".Colorize(ColoredText.SubtleGrayColor);
                TooltipHandler.TipRegion(r, tip);
            },
            disabled: !self.CanChangeGoodwillFor(other, 0), size: ComponentSize.Small, style: Box().Width(80f),
            id: "goodwill");
    }

    // As on the factions tab (FactionUIUtility.DrawFactionRow).
    private static string FactionTooltip(Faction f)
    {
        return $"{f.Name.Colorize(ColoredText.TipSectionTitleColor)}\n{f.def.LabelCap}\n\n{f.def.Description}";
    }

    /// <summary>
    ///     The factions tab's goodwill tooltip, between <paramref name="self" /> and <paramref name="other" />. The
    ///     ongoing and recent events only exist between the player and a faction, so they are left out for the others.
    /// </summary>
    private static string GoodwillTooltip(Faction self, Faction other)
    {
        if (self.def.permanentEnemy || other.def.permanentEnemy)
            return "CurrentGoodwillTip_PermanentEnemy".Translate();
        if (!UsesGoodwill(self, other)) return "";

        var goodwill = self.GoodwillWith(other);
        var kind = self.RelationKindWith(other);
        var tip = $"{"Goodwill".Translate().Colorize(ColoredText.TipSectionTitleColor)}: " +
                  $"{goodwill.ToStringWithSign()}, {kind.GetLabel()}".Colorize(kind.GetColor());

        if (self.IsPlayer || other.IsPlayer)
        {
            var faction = self.IsPlayer ? other : self;
            var ongoing = FactionUIUtility.GetOngoingEvents(faction);
            if (!ongoing.NullOrEmpty())
                tip += $"\n\n{"OngoingEvents".Translate().Colorize(ColoredText.TipSectionTitleColor)}:\n" + ongoing;
            var recent = FactionUIUtility.GetRecentEvents(faction);
            if (!recent.NullOrEmpty())
                tip += $"\n\n{"RecentEvents".Translate().Colorize(ColoredText.TipSectionTitleColor)}:\n" + recent;
        }

        var explanation = kind switch
        {
            FactionRelationKind.Hostile => "CurrentGoodwillTip_Hostile".Translate(0.ToString("F0")),
            FactionRelationKind.Neutral => "CurrentGoodwillTip_Neutral".Translate((-75).ToString("F0"),
                75.ToString("F0")),
            _ => "CurrentGoodwillTip_Ally".Translate(0.ToString("F0"))
        };
        return tip + "\n\n" + explanation.Resolve().Colorize(ColoredText.SubtleGrayColor);
    }

    private static void DrawRelation(UIBranch cell, Faction self, Faction other)
    {
        var kind = self.RelationKindWith(other);
        var label = kind.GetLabel().CapitalizeFirst();

        if (UsesGoodwill(self, other))
        {
            cell.Text(label, Box().TextColor(KindColor(kind)));
            return;
        }

        // No goodwill to follow, so the relation is set by hand.
        cell.Button(label, variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => Find.WindowStack.Add(new FloatMenu(((FactionRelationKind[])
                [FactionRelationKind.Hostile, FactionRelationKind.Neutral, FactionRelationKind.Ally]).Select(k =>
                new FloatMenuOption(k.GetLabel().CapitalizeFirst().Colorize(KindColor(k)),
                    () => SetKind(self, other, k))).ToList())),
            id: "kind");
    }

    private static Color KindColor(FactionRelationKind kind)
    {
        return kind switch
        {
            FactionRelationKind.Hostile => ColorLibrary.RedReadable,
            FactionRelationKind.Ally => ColorLibrary.BrightGreen,
            _ => Color.white
        };
    }

    /// <summary>
    ///     Sets the stored goodwill on both sides, then lets the factions re-check where it puts the relation. Not
    ///     <see cref="Faction.TryAffectGoodwillWith" />: that pulls the change toward the natural goodwill, so the result
    ///     would not be the number typed.
    /// </summary>
    private static void SetGoodwill(Faction self, Faction other, int goodwill)
    {
        self.RelationWith(other).baseGoodwill = goodwill;
        other.RelationWith(self).baseGoodwill = goodwill;
        self.Notify_GoodwillSituationsChanged(other, false, null, null);
    }

    private static void SetKind(Faction self, Faction other, FactionRelationKind kind)
    {
        self.SetRelationDirect(other, kind, false);
        other.SetRelationDirect(self, kind, false);
    }
}
