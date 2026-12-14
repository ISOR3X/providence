using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     A hediff whose effects are its own, not its def's: the stat and capacity changes set for one pawn. The game
///     reads a hediff's effects from <see cref="Hediff.CurStage" />, so a stage built from these values is all it
///     takes: stat breakdowns and tooltips show them as those of any hediff.
///     <para>
///         After changing a tweak, call <see cref="Changed" />.
///     </para>
/// </summary>
public class Hediff_Cheat : Hediff
{
    private List<CapacityTweak> _capacities = [];
    private HediffStage? _stage;
    private List<StatTweak> _stats = [];

    public List<StatTweak> Stats => _stats;
    public List<CapacityTweak> Capacities => _capacities;

    public override HediffStage CurStage => _stage ??= BuildStage();

    /// <summary>Makes the stage be built again, without telling the pawn.</summary>
    public void Rebuild()
    {
        _stage = null;
    }

    /// <summary>
    ///     Applies what the tweaks now say. A hediff that is not on its pawn (yet) only rebuilds. The pawn's health is
    ///     checked at once, so a capacity taken too low kills here.
    /// </summary>
    public void Changed()
    {
        Rebuild();
        if (pawn?.health.hediffSet.hediffs.Contains(this) != true) return;
        pawn.health.Notify_HediffChanged(this);
        ClearStatCaches(pawn);
    }

    public override void PostAdd(DamageInfo? dinfo)
    {
        base.PostAdd(dinfo);
        ClearStatCaches(pawn);
    }

    public override void PostRemoved()
    {
        base.PostRemoved();
        ClearStatCaches(pawn);
    }

    public override void CopyFrom(Hediff other)
    {
        base.CopyFrom(other);
        if (other is not Hediff_Cheat cheat) return;
        _stats = [.. cheat._stats.Select(t => new StatTweak(t.stat) { offset = t.offset, factor = t.factor })];
        _capacities =
        [
            .. cheat._capacities.Select(t => new CapacityTweak(t.capacity)
                { offset = t.offset, factor = t.factor, limited = t.limited, max = t.max })
        ];
        Rebuild();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref _stats, "stats", LookMode.Deep);
        Scribe_Collections.Look(ref _capacities, "capacities", LookMode.Deep);
        if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
        _stats ??= [];
        _capacities ??= [];
        // The stat of a mod that is no longer there.
        _stats.RemoveAll(t => t.stat == null);
        _capacities.RemoveAll(t => t.capacity == null);
        Rebuild();
    }

    // The game keeps some stat values for a while, and a paused game keeps them for good. Capacities feed into stats,
    // so all of them are dropped, not only those of the tweaked stats.
    private static void ClearStatCaches(Pawn pawn)
    {
        foreach (var stat in DefDatabase<StatDef>.AllDefsListForReading) stat.Worker.ClearCacheForThing(pawn);
    }

    private HediffStage BuildStage()
    {
        return new HediffStage
        {
            statOffsets =
            [
                .. _stats.Where(t => t.offset != 0f).Select(t => new StatModifier { stat = t.stat, value = t.offset })
            ],
            statFactors =
            [
                .. _stats.Where(t => t.factor != 1f).Select(t => new StatModifier { stat = t.stat, value = t.factor })
            ],
            capMods =
            [
                .. _capacities.Select(t => new PawnCapacityModifier
                {
                    capacity = t.capacity, offset = t.offset, postFactor = t.factor,
                    // What the game takes as no limit.
                    setMax = t.limited ? t.max : 999f
                })
            ]
        };
    }

    /// <summary>A stat raised by <see cref="offset" />, then multiplied by <see cref="factor" />.</summary>
    public class StatTweak : IExposable
    {
        public float factor = 1f;
        public float offset;
        public StatDef stat = null!;

        // For loading.
        public StatTweak()
        {
        }

        public StatTweak(StatDef stat)
        {
            this.stat = stat;
        }

        public void ExposeData()
        {
            Scribe_Defs.Look(ref stat, "stat");
            Scribe_Values.Look(ref offset, "offset");
            Scribe_Values.Look(ref factor, "factor", 1f);
        }
    }

    /// <summary>
    ///     A capacity raised by <see cref="offset" /> (1 is 100%), multiplied by <see cref="factor" />, and kept at or
    ///     under <see cref="max" /> when <see cref="limited" />.
    /// </summary>
    public class CapacityTweak : IExposable
    {
        public PawnCapacityDef capacity = null!;
        public float factor = 1f;
        public bool limited;
        public float max = 1f;
        public float offset;

        // For loading.
        public CapacityTweak()
        {
        }

        public CapacityTweak(PawnCapacityDef capacity)
        {
            this.capacity = capacity;
        }

        public void ExposeData()
        {
            Scribe_Defs.Look(ref capacity, "capacity");
            Scribe_Values.Look(ref offset, "offset");
            Scribe_Values.Look(ref factor, "factor", 1f);
            Scribe_Values.Look(ref limited, "limited");
            Scribe_Values.Look(ref max, "max", 1f);
        }
    }
}