using RimWorld;
using UnityEngine;
using Verse;

namespace Providence;

public enum ApparelState
{
    /// <summary>Worn, and stays as it is.</summary>
    Worn,

    /// <summary>Worn, stays, and gets the edits made to it.</summary>
    Changed,

    /// <summary>Worn, and would be taken off: toggled off, or replaced by something added.</summary>
    Removed,

    /// <summary>Would be put on.</summary>
    Added,

    /// <summary>An addition that something toggled on after it takes the place of, so it would not be put on.</summary>
    Overridden,

    /// <summary>An addition that was taken back. It is kept, with its edits, in case it is wanted again.</summary>
    Dropped
}

/// <summary>One piece of apparel in an <see cref="ApparelDraft" />: one the pawn wears, or one to add.</summary>
public sealed class ApparelEntry
{
    // What the copy of a worn piece started as, so that only what was edited is written back.
    private readonly ApparelValues _start;

    internal ApparelEntry(Apparel item, Apparel? worn)
    {
        Item = item;
        Original = worn;
        _start = new ApparelValues(item);
    }

    /// <summary>What is shown and edited: the piece to add, or a copy of the worn one.</summary>
    public Apparel Item { get; }

    /// <summary>The piece the pawn wears; null for an addition.</summary>
    public Apparel? Original { get; }

    public ThingDef Def => Item.def;

    public ApparelState State { get; internal set; }

    /// <summary>The newest piece that takes this one's place, for a removed or overridden piece that is still on.</summary>
    public ApparelEntry? ReplacedBy { get; internal set; }

    /// <summary>Whether it is toggled on, which does not mean it would be worn.</summary>
    internal bool Wanted { get; set; }

    /// <summary>When it was last toggled on: of pieces that cannot be worn together, the highest wins.</summary>
    internal int Priority { get; set; }

    /// <summary>Whether it would be worn after applying.</summary>
    public bool Wearing => State is ApparelState.Worn or ApparelState.Changed or ApparelState.Added;

    internal bool Edited => !new ApparelValues(Item).Equals(_start);

    /// <summary>Writes what was edited on the copy onto the worn piece.</summary>
    internal void WriteEdits()
    {
        new ApparelValues(Item).Write(Original!, _start);
    }
}

// What can be edited of a piece of apparel, in the details of the picker.
internal readonly record struct ApparelValues(
    ThingDef? Stuff,
    int HitPoints,
    QualityCategory? Quality,
    Color? Color,
    ThingStyleDef? Style,
    bool Tainted)
{
    public ApparelValues(Apparel a) : this(a.Stuff, a.HitPoints,
        a.TryGetQuality(out var quality) ? quality : null,
        a.GetComp<CompColorable>() is { Active: true } color ? color.Color : null,
        a.StyleDef, a.WornByCorpse)
    {
    }

    /// <summary>Gives <paramref name="to" /> each of these values that differs from <paramref name="from" />.</summary>
    public void Write(Apparel to, ApparelValues from)
    {
        // The material first: it decides how many hit points there can be.
        if (Stuff != from.Stuff) to.SetStuffDirect(Stuff);
        if (HitPoints != from.HitPoints || Stuff != from.Stuff) to.HitPoints = HitPoints;
        if (Quality != from.Quality && Quality is { } quality)
            to.GetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Outsider);
        if (Color != from.Color && to.GetComp<CompColorable>() is { } comp)
        {
            if (Color is { } color) comp.SetColor(color);
            else comp.Disable();
        }

        if (Style != from.Style) to.SetStyleDef(Style);
        if (Tainted != from.Tainted) to.WornByCorpse = Tainted;
        to.Notify_ColorChanged();
    }
}

/// <summary>
///     The apparel to put on a pawn, take off and change. Of pieces that cannot be worn together, the one toggled on
///     last wins. Edits go to copies; the pawn is only changed by <see cref="Apply" />.
/// </summary>
public sealed class ApparelDraft
{
    private readonly Pawn _pawn;
    private readonly List<ApparelEntry> _entries = [];
    private int _priority;

    public ApparelDraft(Pawn pawn)
    {
        _pawn = pawn;
        foreach (var worn in pawn.apparel.WornApparel)
            _entries.Add(new ApparelEntry(Copy(worn), worn) { Wanted = true, State = ApparelState.Worn });
    }

    /// <summary>Counts the toggles, so a view of the draft knows when to be built again.</summary>
    public int Version { get; private set; }

    /// <summary>The worn pieces, then the additions in the order they were first picked, taken back ones included.</summary>
    public IReadOnlyList<ApparelEntry> Entries
    {
        get
        {
            // Every time: an edit changes a piece without the draft hearing of it.
            Resolve();
            return _entries;
        }
    }

    public bool HasChanges => Entries.Any(e => e.State is ApparelState.Changed or ApparelState.Removed
        or ApparelState.Added);

    /// <summary>The entry that stands for a def, if the pawn wears one or one was ever picked.</summary>
    public ApparelEntry? EntryFor(ThingDef def)
    {
        return Entries.FirstOrDefault(e => e.Def == def);
    }

    /// <summary>What would be worn that cannot be worn together with <paramref name="def" />.</summary>
    public IEnumerable<ApparelEntry> Replaced(ThingDef def)
    {
        return Entries.Where(e => e.Wearing && e.Def != def && !Together(def, e.Def));
    }

    /// <summary>
    ///     Picks the def, or acts on the entry that already stands for it (see <see cref="Toggle(ApparelEntry)" />).
    /// </summary>
    public ApparelEntry Toggle(ThingDef def)
    {
        if (EntryFor(def) is { } entry)
        {
            Toggle(entry);
            return entry;
        }

        var item = (Apparel)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        entry = new ApparelEntry(item, null);
        _entries.Add(entry);
        Want(entry);
        return entry;
    }

    /// <summary>
    ///     Takes off what would be worn. Anything else is put (back) on, ahead of whatever is in its way: also a piece
    ///     that is on already but overridden.
    /// </summary>
    public void Toggle(ApparelEntry entry)
    {
        Resolve();
        if (entry.Wearing) Remove(entry);
        else Want(entry);
    }

    /// <summary>Takes a worn piece off, or an addition out of the draft, overridden or not.</summary>
    public void Remove(ApparelEntry entry)
    {
        entry.Wanted = false;
        Version++;
    }

    private void Want(ApparelEntry entry)
    {
        entry.Wanted = true;
        entry.Priority = ++_priority;
        Version++;
    }

    private void Resolve()
    {
        var wearing = new List<ApparelEntry>();
        // Newest first; what the pawn already wears has the lowest priority and keeps its order.
        foreach (var entry in _entries.OrderByDescending(e => e.Priority))
        {
            var inTheWay = entry.Wanted ? wearing.FirstOrDefault(o => !Together(entry.Def, o.Def)) : null;
            // Two pieces the pawn wears are worn together, whatever the defs say.
            if (inTheWay is { Original: not null } && entry.Original != null) inTheWay = null;
            var on = entry.Wanted && inTheWay == null;
            if (on) wearing.Add(entry);

            entry.ReplacedBy = inTheWay;
            entry.State = entry.Original != null
                ? !on ? ApparelState.Removed : entry.Edited ? ApparelState.Changed : ApparelState.Worn
                : on ? ApparelState.Added : entry.Wanted ? ApparelState.Overridden : ApparelState.Dropped;
        }
    }

    private bool Together(ThingDef a, ThingDef b)
    {
        return ApparelUtility.CanWearTogether(a, b, _pawn.RaceProps.body);
    }

    /// <summary>
    ///     What is worth knowing about what <see cref="Apply" /> would do. None of it stops Apply: the game lets all of
    ///     it be forced.
    /// </summary>
    public IReadOnlyList<PickerIssue<ApparelEntry>> Issues()
    {
        var issues = new List<PickerIssue<ApparelEntry>>();
        var entries = Entries;

        foreach (var entry in entries)
        {
            var name = entry.Def.LabelCap.ToString();

            void Add(string text)
            {
                issues.Add(new PickerIssue<ApparelEntry>($"{name}: {text}", true, entry));
            }

            if (entry.State == ApparelState.Removed && _pawn.apparel.IsLocked(entry.Original!))
                Add("It is locked on, and would be taken off.");
            if (entry.State == ApparelState.Overridden)
                Add($"{entry.ReplacedBy!.Def.LabelCap} takes its place, so it would not be worn.");
            if (entry.State != ApparelState.Added) continue;

            var gender = entry.Def.apparel.gender;
            if (!entry.Def.apparel.CorrectGenderForWearing(_pawn.gender))
                Add($"Made for {gender.GetLabel()} pawns.");
            if (EquipmentUtility.RolePreventsFromUsing(_pawn, entry.Item, out var reason))
                Add(reason);
        }

        if (_pawn.royalty == null) return issues;

        // Only the requirements the draft would break: what is unmet already is not its doing.
        foreach (var title in _pawn.royalty.AllTitlesForReading)
        foreach (var requirement in title.def.requiredApparel ?? [])
        {
            if (!requirement.IsMet(_pawn)) continue;
            if (entries.Any(e => e.Wearing && requirement.ApparelMeetsRequirement(e.Def, false))) continue;
            issues.Add(new PickerIssue<ApparelEntry>(
                $"{title.def.GetLabelCapFor(_pawn)}: A required piece of apparel would be missing.", true,
                entries.FirstOrDefault(e => e.State == ApparelState.Removed &&
                                            requirement.ApparelMeetsRequirement(e.Def, false))));
        }

        return issues;
    }

    /// <summary>Destroys what is removed, writes the edits onto what stays and puts on what is added.</summary>
    public void Apply()
    {
        var entries = Entries.ToList();

        // What the pawn lost while the picker was open is left alone.
        bool StillWorn(ApparelEntry e)
        {
            return e.Original is { Destroyed: false } && _pawn.apparel.Contains(e.Original);
        }

        foreach (var entry in entries.Where(e => e.State == ApparelState.Removed && StillWorn(e)))
        {
            _pawn.apparel.Remove(entry.Original!);
            entry.Original!.Destroy();
        }

        foreach (var entry in entries.Where(e => e.State == ApparelState.Changed && StillWorn(e)))
            entry.WriteEdits();

        foreach (var entry in entries.Where(e => e.State == ApparelState.Added))
        {
            // Anything put on since the picker opened that is in the way goes too.
            foreach (var inTheWay in _pawn.apparel.WornApparel.Where(w => !Together(entry.Def, w.def)).ToList())
            {
                _pawn.apparel.Remove(inTheWay);
                inTheWay.Destroy();
            }

            _pawn.apparel.Wear(entry.Item, false);
        }

        _pawn.apparel.Notify_ApparelChanged();
        _pawn.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(_pawn);
    }

    // A piece that looks like the worn one, to edit instead of it.
    private static Apparel Copy(Apparel worn)
    {
        var copy = (Apparel)ThingMaker.MakeThing(worn.def, worn.Stuff);
        // From the copy's own values, so that all of the worn piece's are taken over, a missing color included.
        new ApparelValues(worn).Write(copy, new ApparelValues(copy));
        return copy;
    }
}
