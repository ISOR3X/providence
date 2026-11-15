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
            onRowHover: (r, other) => TooltipHandler.TipRegion(r, FactionTooltip(other)), sortable: true);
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
            TableColumn<Faction>.Text("Faction", CrumbInfo.Label, TableColumnWidth.Fill(3f)),
            new TableColumn<Faction>("Goodwill", (cell, other) => DrawGoodwill(cell, self, other))
            {
                Width = TableColumnWidth.Fixed(110f), Align = TableCellAlign.Center,
                OnCellHover = (r, other) => GoodwillCellHover(r, self, other),
                // The factions that ignore goodwill show "-", so they sort below every number.
                Sort = (a, b) => SortGoodwill(self, a).CompareTo(SortGoodwill(self, b))
            },
            new TableColumn<Faction>("Relation", (cell, other) => DrawRelation(cell, self, other))
            {
                Width = TableColumnWidth.Fixed(110f), Align = TableCellAlign.Center,
                OnCellHover = (r, other) => RelationCellHover(r, self, other),
                Sort = (a, b) => self.RelationKindWith(a).CompareTo(self.RelationKindWith(b))
            },
            new TableColumn<Faction>("", (cell, other) => cell.Button("View", variant: ComponentVariant.Soft,
                    size: ComponentSize.Small, onClick: _ => ctx.Navigate(other), id: "view"))
                { Width = TableColumnWidth.Fixed(64f) }
        ];
    }

    private static bool UsesGoodwill(Faction a, Faction b)
    {
        return a.HasGoodwill && b.HasGoodwill;
    }

    private static int SortGoodwill(Faction self, Faction other)
    {
        return UsesGoodwill(self, other) ? self.GoodwillWith(other) : int.MinValue;
    }

    /// <summary>
    ///     Why the relation between the two cannot be changed, or null when it can. Mirrors
    ///     <see cref="Faction.CanChangeGoodwillFor" /> for the factions that use goodwill; the factions that do not
    ///     are only held back by the first two reasons.
    /// </summary>
    private static string? LockReason(Faction self, Faction other)
    {
        foreach (var f in new[] { self, other })
            if (f.defeated)
                return $"{f.Name} has been defeated.";

        if (self.def.PermanentlyHostileTo(other.def))
            return $"{self.Name} is permanently hostile to {other.Name}.";
        if (other.def.PermanentlyHostileTo(self.def))
            return $"{other.Name} is permanently hostile to {self.Name}.";

        if (UsesGoodwill(self, other) && QuestUtility.IsGoodwillLockedByQuest(self, other))
            return "A quest is locking the goodwill between these factions.";

        return null;
    }

    private static bool CanChangeRelation(Faction self, Faction other)
    {
        return UsesGoodwill(self, other) ? self.CanChangeGoodwillFor(other, 0) : LockReason(self, other) == null;
    }

    /// <summary>The factions that ignore goodwill, as a sentence.</summary>
    private static string IgnoresGoodwillReason(Faction self, Faction other)
    {
        var names = new[] { self, other }.Where(f => !f.HasGoodwill)
            .Select(f => f.Name + (f.Hidden ? " is hidden" : " is temporary"));
        return $"Goodwill is not used between these factions: {string.Join(" and ", names)}.";
    }

    private static void DrawGoodwill(UIBranch cell, Faction self, Faction other)
    {
        if (!UsesGoodwill(self, other))
        {
            // Hidden or temporary: the stored number is only the default, so show none.
            cell.Text("-", Box().TextColor(ColoredText.SubtleGrayColor));
            return;
        }

        cell.InputNumber(self.BaseGoodwillWith(other), v => SetGoodwill(self, other, v), -100, 100,
            disabled: !self.CanChangeGoodwillFor(other, 0), size: ComponentSize.Small, style: Box().Width(80f));
    }

    /// <summary>The goodwill column's tooltip, over the whole cell. It replaces the row's, which is drawn first.</summary>
    private static void GoodwillCellHover(Rect r, Faction self, Faction other)
    {
        TooltipHandler.ClearTooltipsFrom(r);
        if (!UsesGoodwill(self, other))
        {
            TooltipHandler.TipRegion(r, IgnoresGoodwillReason(self, other));
            return;
        }

        var tip = GoodwillTooltip(self, other);

        // The goodwill that counts can be lower than the one stored, when a situation caps it.
        var effective = self.GoodwillWith(other);
        var stored = self.BaseGoodwillWith(other);
        if (effective != stored)
            tip += $"\n\nStored: {stored}\nIn effect: {effective}".Colorize(ColoredText.SubtleGrayColor);
        if (!self.CanChangeGoodwillFor(other, 0))
            tip += $"\n\nCannot be changed: {LockReason(self, other) ?? "not possible right now."}"
                .Colorize(ColoredText.SubtleGrayColor);
        TooltipHandler.TipRegion(r, tip);
    }

    /// <summary>The relation column's tooltip, over the whole cell. It replaces the row's, which is drawn first.</summary>
    private static void RelationCellHover(Rect r, Faction self, Faction other)
    {
        TooltipHandler.ClearTooltipsFrom(r);
        var tip = FactionTooltip(other);
        if (!CanChangeRelation(self, other))
            tip += $"\n\nCannot be changed: {LockReason(self, other) ?? "not possible right now."}"
                .Colorize(ColoredText.SubtleGrayColor);
        else if (UsesGoodwill(self, other))
            tip += ("\n\nPicking a relation sets the goodwill to -100, 0 or 100. A relation the goodwill " +
                    "situations make unreachable is greyed out.").Colorize(ColoredText.SubtleGrayColor);
        else
            tip += $"\n\n{IgnoresGoodwillReason(self, other)} The relation is set directly."
                .Colorize(ColoredText.SubtleGrayColor);
        TooltipHandler.TipRegion(r, tip);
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

        // Between factions that use goodwill this sets the goodwill to match (see SetKind); otherwise the relation.
        cell.Button(label, disabled: !CanChangeRelation(self, other), variant: ComponentVariant.Soft,
            size: ComponentSize.Small, color: FactionRelationKindToComponentColor(kind),
            onClick: _ => Find.WindowStack.Add(new FloatMenu(((FactionRelationKind[])
                [FactionRelationKind.Hostile, FactionRelationKind.Neutral, FactionRelationKind.Ally]).Select(k =>
                KindOption(self, other, k)).ToList())));
    }

    private static FloatMenuOption KindOption(Faction self, Faction other, FactionRelationKind kind)
    {
        var label = kind.GetLabel().CapitalizeFirst();

        // A null action greys the option out. Picking the current kind would only reset the goodwill.
        if (kind == self.RelationKindWith(other))
            return new FloatMenuOption(label, null);

        var usesGoodwill = UsesGoodwill(self, other);
        var cap = usesGoodwill ? MaxGoodwill(self, other) : 100;
        if (usesGoodwill && !KindReachable(self.RelationKindWith(other), kind, cap))
            return new FloatMenuOption($"{label} (goodwill is capped at {cap})", null);

        return new FloatMenuOption(label, () => SetKind(self, other, kind, usesGoodwill));
    }

    /// <summary>
    ///     The highest goodwill that counts between the two. Situations only cap it between the player and a faction
    ///     (see <see cref="Faction.GoodwillWith" />).
    /// </summary>
    private static int MaxGoodwill(Faction self, Faction other)
    {
        if (self.IsPlayer) return Find.GoodwillSituationManager.GetMaxGoodwill(other);
        if (other.IsPlayer) return Find.GoodwillSituationManager.GetMaxGoodwill(self);
        return 100;
    }

    /// <summary>
    ///     Whether setting the goodwill for <paramref name="target" /> (see <see cref="FactionRelationKindToGoodwill" />)
    ///     ends up with that relation, given the cap. Follows <see cref="FactionRelation.CheckKindThresholds" />.
    /// </summary>
    private static bool KindReachable(FactionRelationKind current, FactionRelationKind target, int cap)
    {
        var effective = Mathf.Min(FactionRelationKindToGoodwill(target), cap);
        var kind = current;
        if (kind != FactionRelationKind.Hostile && effective <= -75) kind = FactionRelationKind.Hostile;
        if (kind != FactionRelationKind.Ally && effective >= 75) kind = FactionRelationKind.Ally;
        if (kind == FactionRelationKind.Hostile && effective >= 0) kind = FactionRelationKind.Neutral;
        if (kind == FactionRelationKind.Ally && effective <= 0) kind = FactionRelationKind.Neutral;
        return kind == target;
    }

    private static ComponentColor FactionRelationKindToComponentColor(FactionRelationKind kind)
    {
        return kind switch
        {
            FactionRelationKind.Ally => ComponentColor.Success,
            FactionRelationKind.Neutral => ComponentColor.Info,
            FactionRelationKind.Hostile => ComponentColor.Error,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };
    }

    private static int FactionRelationKindToGoodwill(FactionRelationKind kind)
    {
        return kind switch
        {
            FactionRelationKind.Ally => 100,
            FactionRelationKind.Neutral => 0,
            FactionRelationKind.Hostile => -100,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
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

    private static void SetKind(Faction self, Faction other, FactionRelationKind kind, bool usesGoodwill)
    {
        if (usesGoodwill)
            SetGoodwill(self, other, FactionRelationKindToGoodwill(kind));
        else
            // Sets and notifies both sides.
            self.SetRelationDirect(other, kind, false);
    }
}