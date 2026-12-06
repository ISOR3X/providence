using System.Text.RegularExpressions;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using VFEEmpire;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence.Compat.VFEE;

/// <summary>
///     The pawn's honors as chips (hover for the description, the cross returns one to the pool), with buttons to give
///     them one from the pool or a newly made one, without the quest or the ritual.
/// </summary>
[RequiresMod("OskarPotocki.VFE.Empire")]
public class PawnSection_Honors() : SlottedSectionWorker<Pawn>("Honors")
{
    protected override Slot AttachTo => TabWorker.Of<PawnTab_General>().Bottom;

    public override int Order => 111;

    public override bool ShowFor(object obj)
    {
        // The pool is saved with the game.
        return obj is Pawn { royalty: not null } && Current.Game != null;
    }

    protected override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        var tracker = pawn.Honors();
        var honors = tracker.AllHonors.ToList();

        b.Heading(Label);
        b.Div(chips =>
            {
                if (honors.Count == 0) chips.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));

                foreach (var honor in honors)
                {
                    var h = honor;
                    chips.Chip(h.Label.Resolve(), onClose: _ => pawn.RemoveHonor(h),
                            style: Box().TextColor(h.Pending ? ColoredText.SubtleGrayColor : Color.white))
                        .Tooltip(() => h.Description.Resolve());
                }
            }, style: Row(GenUI.GapTiny).P(GenUI.GapTiny).FlexWrap().AlignContent(TaffyAlignContent.FlexStart),
            draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); });

        b.Div(row =>
        {
            row.Button("Add from pool...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenPoolMenu(pawn));
            row.Button("Generate new...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenGenerateMenu(pawn));
            if (tracker.PendingHonors.Any())
                row.Button("Bestow pending", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => tracker.BestowAllHonors());
        }, style: Row(GenUI.GapTiny).SelfStart());
    }

    private static void OpenPoolMenu(Pawn pawn)
    {
        var options = HonorUtility.Available().Select(honor =>
        {
            var label = honor.Label.Resolve();
            return honor.CanAssignTo(pawn, out var reason)
                ? new FloatMenuOption(label, () => pawn.AddHonor(honor))
                : new FloatMenuOption($"{label} ({reason})", null);
        }).ToList();
        if (options.Count == 0) options.Add(new FloatMenuOption("The pool is empty", null));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    // One flat menu: a kind that needs a target is listed once for each it can have.
    private static void OpenGenerateMenu(Pawn pawn)
    {
        Find.WindowStack.Add(new FloatMenu(DefDatabase<HonorDef>.AllDefs
            .SelectMany(def => Options(pawn, def))
            .ToList()));
    }

    private static IEnumerable<FloatMenuOption> Options(Pawn pawn, HonorDef def)
    {
        var candidates = Candidates(pawn, def).ToList();
        if (candidates.Count == 0)
        {
            yield return new FloatMenuOption($"{KindLabel(def)} (nothing it can be of)", null);
            yield break;
        }

        foreach (var candidate in candidates)
        {
            var honor = candidate;
            // So the label is about this pawn and not an example one.
            honor.pawn = pawn;
            if (!honor.CanAssignTo(pawn, out var reason))
                yield return new FloatMenuOption($"{KindLabel(def)} ({reason})", null);
            else if (pawn.Honors().AllHonors.Any(h => h.def == def && SameTarget(h, honor)))
                yield return new FloatMenuOption($"{honor.Label.Resolve()} (already has it)", null);
            else
                yield return new FloatMenuOption(honor.Label.Resolve(), () =>
                {
                    honor.PostMake();
                    pawn.AddHonor(honor);
                });
        }
    }

    // The honors of this kind that could be made for the pawn, one for each target.
    private static IEnumerable<Honor> Candidates(Pawn pawn, HonorDef def)
    {
        if (typeof(Honor_Faction).IsAssignableFrom(def.honorClass))
            return Find.FactionManager.AllFactionsListForReading
                .Where(f => !f.temporary && !f.def.hidden && f.def.humanlikeFaction && !f.IsPlayer &&
                            f.HostileTo(Faction.OfPlayer) == def.hostileFactions)
                .Select(f => With<Honor_Faction>(def, h => h.faction = f));

        if (typeof(Honor_Settlement).IsAssignableFrom(def.honorClass))
        {
            // A ruler can only be of their own vassals; the rest are lords of a colony.
            var settlements = typeof(Honor_Vassal).IsAssignableFrom(def.honorClass)
                ? WorldComponent_Vassals.Instance.AllVassalsOf(pawn).Select(v => v.Settlement)
                : Find.WorldObjects.Settlements.Where(s => s.HasMap && s.Map.IsPlayerHome);
            return settlements.Select(s => With<Honor_Settlement>(def, h => h.settlement = s));
        }

        if (typeof(Honor_Weapon).IsAssignableFrom(def.honorClass))
            return pawn.equipment?.bondedWeapon is { } weapon
                ? [With<Honor_Weapon>(def, h => h.weapon = weapon)]
                : [];

        return [Make(def)];
    }

    // The labels have placeholders for what is only known once there is an honor.
    private static string KindLabel(HonorDef def)
    {
        var label = def.label.Replace("{PAWN_possessive}", "their");
        return Regex.Replace(label, @"\{([A-Z]+)[^}]*\}", m => $"({m.Groups[1].Value.ToLower()})").CapitalizeFirst();
    }

    private static Honor With<T>(HonorDef def, Action<T> set) where T : Honor
    {
        var honor = Make(def);
        set((T)honor);
        return honor;
    }

    private static Honor Make(HonorDef def)
    {
        var honor = (Honor)Activator.CreateInstance(def.honorClass)!;
        honor.def = def;
        return honor;
    }

    private static bool SameTarget(Honor a, Honor b)
    {
        return (a as Honor_Faction)?.faction == (b as Honor_Faction)?.faction &&
               (a as Honor_Settlement)?.settlement == (b as Honor_Settlement)?.settlement &&
               (a as Honor_Weapon)?.weapon == (b as Honor_Weapon)?.weapon;
    }
}