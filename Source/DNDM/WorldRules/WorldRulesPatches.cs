using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The world rules that have no stat to hang a rule on: hunger rate, plant growth, trade prices, food rot. Every patch returns at
    /// once while the area is off or the factor is 1, so a game that never switches the area on pays one static bool check.
    /// </summary>
    static class WorldRulesPatches
    {
        static readonly AccessTools.FieldRef<Need, Pawn> needPawn = AccessTools.FieldRefAccess<Need, Pawn>("pawn");

        internal static Pawn PawnOf(Need n) => needPawn(n);
    }

    [HarmonyPatch(typeof(Need_Food), nameof(Need_Food.FoodFallPerTickAssumingCategory))]
    static class Patch_WorldRulesHunger
    {
        static void Postfix(Need_Food __instance, ref float __result)
        {
            float f = WorldRulesModule.HungerFactor(WorldRulesPatches.PawnOf(__instance));
            if (f != 1f) __result *= f;
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRate), MethodType.Getter)]
    static class Patch_WorldRulesPlantGrowth
    {
        static void Postfix(ref float __result)
        {
            float f = WorldRulesModule.PlantFactor;
            if (f != 1f) __result *= f;
        }
    }

    [HarmonyPatch(typeof(Tradeable), nameof(Tradeable.GetPriceFor))]
    static class Patch_WorldRulesTradePrice
    {
        static void Postfix(Tradeable __instance, TradeAction action, ref float __result)
        {
            float f = WorldRulesModule.PriceFactor(action);
            if (f == 1f || !TradeSession.Active || __instance.IsCurrency) return;   // silver and gold stay what they are
            __result *= f;
        }
    }

    /// <summary>Food only (meals, raw food, eggs; not corpses): extra (or less) rot progress on top of the vanilla tick.</summary>
    [HarmonyPatch(typeof(CompRottable), "TickInterval")]
    static class Patch_WorldRulesRot
    {
        static void Postfix(CompRottable __instance, int delta)
        {
            float f = WorldRulesModule.RotFactor;
            if (f == 1f) return;
            var t = __instance.parent;
            if (t == null || t.Destroyed || !__instance.Active) return;
            if (t is Corpse || !t.def.IsIngestible || t.def.IsDrug) return;
            float rate = GenTemperature.RotRateAtTemperature(t.AmbientTemperature);
            if (rate <= 0f) return;
            __instance.RotProgress = Mathf.Max(0f, __instance.RotProgress + rate * delta * (f - 1f));
        }
    }
}
