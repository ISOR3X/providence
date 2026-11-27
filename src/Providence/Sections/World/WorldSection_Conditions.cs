using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Providence;

/// <summary>The conditions of the whole world, which apply to every map.</summary>
public class WorldSection_Conditions : ConditionsSection<World>
{
    // These reach for the map they are on, which a condition of the world does not have.
    private static readonly Type[] NeedAMap =
    [
        typeof(GameCondition_BloodRain), typeof(GameCondition_DeathPall), typeof(GameCondition_Drought),
        typeof(GameCondition_DroughtInitial), typeof(GameCondition_Flashstorm), typeof(GameCondition_GrayPall),
        typeof(GameCondition_LavaFlow), typeof(GameCondition_NoxiousHaze), typeof(GameCondition_UnnaturalHeat),
        typeof(GameCondition_VolcanicDebrisShower)
    ];

    protected override GameConditionManager Manager(World world)
    {
        return world.gameConditionManager;
    }

    protected override bool CanAdd(GameConditionDef def)
    {
        return !NeedAMap.Any(type => type.IsAssignableFrom(def.conditionClass));
    }
}
