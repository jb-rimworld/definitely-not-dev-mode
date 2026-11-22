using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Noble Bureau + Devil's stand-ins. RoomRequirement.MetOrDisabled(room, pawn) = Disabled(room, pawn) || Met(room, pawn),
    /// and every royal (bedroom/throne room) and ideo (IdeoBuildingPresenceDemand) check goes through it. No RoomRequirement
    /// subclass overrides Disabled in 1.7, so one narrow postfix on the base Disabled waives requirements for rooms that
    /// contain the bureau (or a Devil's substitute) without touching the requirement defs or the hot Met() overrides.
    /// Fast path: one dictionary lookup (listerThings) when no bureau exists on the map.
    /// </summary>
    [HarmonyPatch]
    static class Patch_FurnRoomRequirementDisabled
    {
        static MethodBase Target() => AccessTools.Method(typeof(RoomRequirement), "Disabled", new[] { typeof(Room), typeof(Pawn) });

        static bool Prepare()
        {
            if (Target() != null) return true;
            DNDMLog.Warn("Furniture: RoomRequirement.Disabled(Room, Pawn) not found - Noble Bureau disabled.");
            return false;
        }

        static MethodBase TargetMethod() => Target();

        static void Postfix(RoomRequirement __instance, Room __0, ref bool __result)
        {
            if (__result || __0 == null) return;
            if (FurnitureModule.Waives(__instance, __0)) __result = true;
        }
    }

    /// <summary>Adds the Devil's end table/dresser impressiveness bonus. Room stats are cached, so this runs only on recalculation.</summary>
    [HarmonyPatch]
    static class Patch_FurnImpressiveness
    {
        static MethodBase Target() => AccessTools.Method(typeof(RoomStatWorker_Impressiveness), "GetScore", new[] { typeof(Room) });

        static bool Prepare()
        {
            if (Target() != null) return true;
            DNDMLog.Warn("Furniture: RoomStatWorker_Impressiveness.GetScore(Room) not found - impressiveness bonus disabled.");
            return false;
        }

        static MethodBase TargetMethod() => Target();

        static void Postfix(Room __0, ref float __result)
        {
            if (__0 == null || !FurnitureModule.Active) return;
            __result += FurnitureModule.ImpressivenessBonus(__0);
            float floor = FurnitureModule.BureauFloor(__0);
            if (__result < floor) __result = floor;
        }
    }
}
