using System.Reflection;
using HarmonyLib;
using Verse;

namespace Providence.Compat.Ancients;

/// <summary>
///     Vanilla Quests Expanded: Ancients' <c>CompKickablePower</c> (the power plants that stop and need a kick), reached
///     by reflection. Resolved once; if the mod changed and a member is gone it is logged and the section stays away,
///     instead of failing on every frame.
/// </summary>
internal sealed class KickablePower
{
    private const string CompType = "VanillaQuestsExpandedAncients.CompKickablePower";

    private static KickablePower? _instance;
    private static bool _resolved;

    private readonly FieldInfo _active;
    private readonly Type _comp;
    private readonly FieldInfo _countDown;
    private readonly FieldInfo _extraJuice;
    private readonly MethodInfo _flickOn;

    private KickablePower(Type comp)
    {
        _comp = comp;
        _active = Field(comp, "active");
        _extraJuice = Field(comp, "extraJuice");
        _countDown = Field(comp, "countDown");
        _flickOn = AccessTools.Method(comp, "FlickOn") ?? throw new MissingMemberException(CompType, "FlickOn");
    }

    /// <summary>The binding, or null when the mod is not there as expected.</summary>
    public static KickablePower? Instance
    {
        get
        {
            if (_resolved) return _instance;
            _resolved = true;
            try
            {
                var type = AccessTools.TypeByName(CompType);
                if (type != null) _instance = new KickablePower(type);
            }
            catch (Exception e)
            {
                Log.Warning($"[Providence] Vanilla Quests Expanded: Ancients is active but its kickable power plants " +
                            $"could not be bound, so they are not editable: {e.Message}");
            }

            return _instance;
        }
    }

    private static FieldInfo Field(Type type, string name)
    {
        return AccessTools.Field(type, name) ?? throw new MissingMemberException(type.FullName, name);
    }

    public ThingComp? Find(Thing thing)
    {
        if (thing is not ThingWithComps t) return null;
        var comps = t.AllComps;
        for (var i = 0; i < comps.Count; i++)
            if (_comp.IsInstanceOfType(comps[i]))
                return comps[i];
        return null;
    }

    public bool Active(ThingComp comp)
    {
        return (bool)_active.GetValue(comp)!;
    }

    /// <summary>Starting it also flicks the switch on, as a kick does, or it would stay off.</summary>
    public void SetActive(ThingComp comp, bool value)
    {
        _active.SetValue(comp, value);
        if (value) _flickOn.Invoke(comp, null);
    }

    public int ExtraPower(ThingComp comp)
    {
        return (int)_extraJuice.GetValue(comp)!;
    }

    public void SetExtraPower(ThingComp comp, int value)
    {
        _extraJuice.SetValue(comp, value);
    }

    public int TicksLeft(ThingComp comp)
    {
        return (int)_countDown.GetValue(comp)!;
    }

    public void SetTicksLeft(ThingComp comp, int value)
    {
        _countDown.SetValue(comp, value);
    }
}
