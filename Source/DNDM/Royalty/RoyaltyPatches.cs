using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Devil's Majordomo: every throne room and bedroom requirement of a room in range counts as met (as if a precept
    /// disabled it). Postfix on the virtual <c>RoomRequirement.Disabled</c> (no vanilla subclass overrides it), which
    /// <c>MetOrDisabled</c> asks first; that covers the unmet-requirement lists, the alerts and the title thoughts.
    /// </summary>
    [HarmonyPatch(typeof(RoomRequirement), nameof(RoomRequirement.Disabled))]
    public static class Patch_DevilsMajordomoRooms
    {
        static bool Prepare() => ModsConfig.RoyaltyActive;

        static void Postfix(Room room, ref bool __result)
        {
            if (__result || room == null || !RoyaltyModule.Live(RoyaltyModule.Fam.Majordomo)) return;
            if (RoyaltyModule.RoomCovered(room)) __result = true;
        }
    }

    /// <summary>Devil's Notary (setting waiveApparelFood): no title forbids any food while a Notary stands on a home map.</summary>
    [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.InappropriateForTitle))]
    public static class Patch_DevilsNotaryFood
    {
        static bool Prepare() => ModsConfig.RoyaltyActive;

        static void Postfix(ref bool __result)
        {
            if (!__result || !Waived()) return;
            __result = false;
        }

        internal static bool Waived()
        {
            var m = RoyaltyModule.Instance;
            return m != null && m.waiveApparelFood && RoyaltyModule.Live(RoyaltyModule.Fam.Notary) && RoyaltyModule.NotaryStands();
        }
    }

    /// <summary>Devil's Notary (setting waiveApparelFood): the "royal apparel requirement not met" thought stays off.</summary>
    [HarmonyPatch(typeof(ThoughtWorker_RoyalTitleApparelRequirementNotMet), "CurrentStateInternal")]
    public static class Patch_DevilsNotaryApparel
    {
        static bool Prepare() => ModsConfig.RoyaltyActive;

        static void Postfix(ref ThoughtState __result)
        {
            if (__result.Active && Patch_DevilsNotaryFood.Waived()) __result = ThoughtState.Inactive;
        }
    }

    /// <summary>Devil's Notary (setting waiveApparelFood): the "royal apparel quality not met" thought stays off.</summary>
    [HarmonyPatch(typeof(ThoughtWorker_RoyalTitleApparelMinQualityNotMet), "CurrentStateInternal")]
    public static class Patch_DevilsNotaryApparelQuality
    {
        static bool Prepare() => ModsConfig.RoyaltyActive;

        static void Postfix(ref ThoughtState __result)
        {
            if (__result.Active && Patch_DevilsNotaryFood.Waived()) __result = ThoughtState.Inactive;
        }
    }
}
