using RimWorld;
using Verse;

namespace Providence;

/// <summary>The map's own conditions; those of the whole world are on the world.</summary>
public class MapSection_Conditions : ConditionsSection<Map>
{
    protected override GameConditionManager Manager(Map map)
    {
        return map.gameConditionManager;
    }
}
