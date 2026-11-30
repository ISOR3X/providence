using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     Changes a pawn's apparel as they are made, and remembers enough to take them back. What is taken off is held on
///     to until the session ends, so it comes back as it was. End it with <see cref="Keep" /> or <see cref="Revert" />.
///     Unlike <see cref="ApparelDraft" />, whatever putting a piece on or taking it off sets in motion happens at once,
///     and reverting does not undo all of it.
/// </summary>
public sealed class ApparelSession
{
    private readonly Pawn _pawn;

    // What the pawn wore to begin with, as it was then.
    private readonly List<(Apparel item, ApparelValues values, bool locked, bool forced)> _start;

    // The title requirements that were met to begin with.
    private readonly List<(RoyalTitle title, ApparelRequirement requirement)> _met = [];

    // The last piece of each def taken off, and how it was held on.
    private readonly Dictionary<ThingDef, (Apparel item, bool locked, bool forced)> _takenOff = [];

    // Every piece the session has had on or off the pawn.
    private readonly HashSet<Apparel> _pieces = [];

    private int _look;

    public ApparelSession(Pawn pawn)
    {
        _pawn = pawn;
        _start = pawn.apparel.WornApparel
            .Select(a => (a, new ApparelValues(a), pawn.apparel.IsLocked(a), IsForced(a))).ToList();
        _pieces.UnionWith(pawn.apparel.WornApparel);
        _look = Look();

        foreach (var title in pawn.royalty?.AllTitlesForReading ?? [])
        foreach (var requirement in title.def.requiredApparel ?? [])
            if (requirement.IsMet(pawn))
                _met.Add((title, requirement));
    }

    /// <summary>Counts what was put on and taken off, so a view knows when to be built again.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<Apparel> Worn => _pawn.apparel.WornApparel;

    public Apparel? WornOf(ThingDef def)
    {
        return Worn.FirstOrDefault(a => a.def == def);
    }

    /// <summary>The piece that stands for a def: the one worn, or else the one taken off.</summary>
    public Apparel? PieceOf(ThingDef def)
    {
        return WornOf(def) ?? (_takenOff.TryGetValue(def, out var off) ? off.item : null);
    }

    /// <summary>What is worn that cannot be worn together with <paramref name="def" />.</summary>
    public IEnumerable<Apparel> Replaced(ThingDef def)
    {
        return Worn.Where(a => a.def != def && !Together(def, a.def));
    }

    /// <summary>Takes the def off if it is worn, and puts it on if not, taking off whatever is in the way.</summary>
    /// <returns>The piece that was put on or taken off.</returns>
    public Apparel Toggle(ThingDef def)
    {
        if (WornOf(def) is { } worn)
        {
            TakeOff(worn);
            return worn;
        }

        var (item, locked, forced) = _takenOff.TryGetValue(def, out var off) && !off.item.Destroyed
            ? off
            : ((Apparel)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null), false,
                false);
        foreach (var inTheWay in Replaced(def).ToList()) TakeOff(inTheWay);
        _takenOff.Remove(def);
        _pieces.Add(item);
        PutOn(item, locked, forced);
        Changed();
        return item;
    }

    public void TakeOff(Apparel apparel)
    {
        if (!_pawn.apparel.Contains(apparel)) return;
        // Taking it off forgets both.
        _takenOff[apparel.def] = (apparel, _pawn.apparel.IsLocked(apparel), IsForced(apparel));
        _pawn.apparel.Remove(apparel);
        Changed();
    }

    /// <summary>Redraws the pawn if a worn piece was edited since the last call, as not every edit does that.</summary>
    public void RedrawIfEdited()
    {
        var look = Look();
        if (look == _look) return;
        _look = look;
        Redraw();
    }

    /// <summary>Ends the session as the pawn is: what it no longer wears is destroyed.</summary>
    public void Keep()
    {
        Discard(a => !_pawn.apparel.Contains(a));
    }

    /// <summary>Ends the session with the pawn wearing what it did to begin with, as it was then.</summary>
    public void Revert()
    {
        var originals = _start.Select(s => s.item).ToHashSet();
        foreach (var added in Worn.Where(a => !originals.Contains(a)).ToList())
        {
            _pawn.apparel.Remove(added);
            _pieces.Add(added);
        }

        foreach (var (item, values, locked, forced) in _start)
        {
            if (item.Destroyed) continue;
            values.Write(item, new ApparelValues(item));
            if (!_pawn.apparel.Contains(item)) PutOn(item, false, false);
            if (locked) _pawn.apparel.Lock(item);
            _pawn.outfits?.forcedHandler.SetForced(item, forced);
        }

        Discard(a => !originals.Contains(a));
        Changed();
    }

    /// <summary>What is worth knowing about what the pawn now wears, compared with what it did.</summary>
    public IReadOnlyList<PickerIssue<Apparel>> Issues()
    {
        var issues = new List<PickerIssue<Apparel>>();

        foreach (var (item, _, locked, _) in _start)
            if (locked && !_pawn.apparel.Contains(item))
                Add(item, "It was locked on, and is taken off.");

        var originals = _start.Select(s => s.item).ToHashSet();
        foreach (var item in Worn.Where(a => !originals.Contains(a)))
        {
            if (!item.def.apparel.CorrectGenderForWearing(_pawn.gender))
                Add(item, $"Made for {item.def.apparel.gender.GetLabel()} pawns.");
            if (EquipmentUtility.RolePreventsFromUsing(_pawn, item, out var reason))
                Add(item, reason);
        }

        foreach (var (title, requirement) in _met)
        {
            if (requirement.IsMet(_pawn)) continue;
            issues.Add(new PickerIssue<Apparel>(
                $"{title.def.GetLabelCapFor(_pawn)}: A required piece of apparel is missing.", true,
                _start.Select(s => s.item).FirstOrDefault(a =>
                    !_pawn.apparel.Contains(a) && requirement.ApparelMeetsRequirement(a.def, false))));
        }

        return issues;

        void Add(Apparel item, string text)
        {
            issues.Add(new PickerIssue<Apparel>($"{item.def.LabelCap}: {text}", true, item));
        }
    }

    // Straight into the tracker: Wear refuses some of what a pawn can be wearing already.
    private void PutOn(Apparel apparel, bool locked, bool forced)
    {
        _pawn.apparel.wornApparel.TryAdd(apparel, false);
        if (locked) _pawn.apparel.Lock(apparel);
        if (forced) _pawn.outfits?.forcedHandler.SetForced(apparel, true);
    }

    private void Discard(Func<Apparel, bool> which)
    {
        foreach (var piece in _pieces.Where(a => !a.Destroyed && which(a)).ToList()) piece.Destroy();
        _takenOff.Clear();
    }

    private void Changed()
    {
        Version++;
        _look = Look();
        Redraw();
    }

    private void Redraw()
    {
        _pawn.apparel.Notify_ApparelChanged();
        _pawn.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(_pawn);
    }

    // Changes with whatever can be edited of what is worn.
    private int Look()
    {
        return Worn.Aggregate(17, (hash, a) => hash * 31 + new ApparelValues(a).GetHashCode());
    }

    private bool IsForced(Apparel apparel)
    {
        return _pawn.outfits?.forcedHandler.IsForced(apparel) == true;
    }

    private bool Together(ThingDef a, ThingDef b)
    {
        return ApparelUtility.CanWearTogether(a, b, _pawn.RaceProps.body);
    }
}
