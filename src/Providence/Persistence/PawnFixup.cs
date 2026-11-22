using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Providence;

public static class PawnFixup
{
    public static void FixupLoadedPawn(Pawn pawn)
    {
        pawn.relations?.directRelations.RemoveAll(r => r.otherPawn == null);
        if (pawn.mindState != null) pawn.mindState.duty = null;
        if (pawn.jobs != null)
        {
            pawn.jobs.ClearQueuedJobs();
            pawn.jobs.curJob = null;
            pawn.jobs.curDriver = null;
        }

        pawn.ownership?.UnclaimAll();
    }

    /// <summary>
    ///     Gives everything the file loaded (the pawn, its hediffs, genes, items...) ids of this game, so none of it
    ///     clashes with what is already here. Only what the file created may be renumbered: the pawn's references reach
    ///     out into the live world (its faction, its ideo, the faction's leader), and renumbering those corrupts the game.
    /// </summary>
    public static void ReassignIDs(IEnumerable<ILoadReferenceable> loaded)
    {
        foreach (var r in loaded) AssignNewID(r);
    }

    private static void AssignNewID(ILoadReferenceable r)
    {
        switch (r)
        {
            case Thing t: t.thingIDNumber = Find.UniqueIDsManager.GetNextThingID(); break;
            case Hediff h: h.loadID = Find.UniqueIDsManager.GetNextHediffID(); break;
            case Gene g: g.loadID = Find.UniqueIDsManager.GetNextGeneID(); break;
            case Lord l: l.loadID = Find.UniqueIDsManager.GetNextLordID(); break;
            case Bill b: b.loadID = Find.UniqueIDsManager.GetNextBillID(); break;
            case Job j: j.loadID = Find.UniqueIDsManager.GetNextJobID(); break;
            default:
                // Default value is used as a fallback, for example in the case that mods add a pawn component with a loadID.
                var loadIDField = AccessTools.Field(r.GetType(), "loadID");
                if (loadIDField != null)
                {
                    // Some loadIDs expect a string instead of an int.
                    var newID = Find.UniqueIDsManager.GetNextThingID();
                    if (loadIDField.FieldType == typeof(string))
                        loadIDField.SetValue(r, r.GetType().Name + "_" + newID);
                    else
                        loadIDField.SetValue(r, newID);
                }

                break;
        }
    }
}
