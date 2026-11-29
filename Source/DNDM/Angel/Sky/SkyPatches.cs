using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Storm Bell and the Devil's clear sky: the weather decider's forced weather. A condition that forces its own weather (unnatural
    /// darkness, a weather controller) still wins; only when none does, the bell's weather (or the Devil's clear sky) is forced.
    /// </summary>
    [HarmonyPatch(typeof(WeatherDecider), nameof(WeatherDecider.ForcedWeather), MethodType.Getter)]
    static class Patch_DNDMSkyForcedWeather
    {
        static readonly AccessTools.FieldRef<WeatherDecider, Map> mapRef = AccessTools.FieldRefAccess<WeatherDecider, Map>("map");

        static void Postfix(WeatherDecider __instance, ref WeatherDef __result)
        {
            if (__result != null || Current.ProgramState != ProgramState.Playing) return;
            var map = mapRef(__instance);
            if (map == null) return;
            var w = DNDMSkyMaps.Get(map)?.forcedWeather;
            if (w != null) __result = w;
        }
    }

    /// <summary>Thermal Seal: the map's outdoor and seasonal temperature move by the seals' offset (cached per map, ≤ 250 ticks).</summary>
    [HarmonyPatch(typeof(MapTemperature), nameof(MapTemperature.OutdoorTemp), MethodType.Getter)]
    static class Patch_DNDMSkyOutdoorTemp
    {
        internal static readonly AccessTools.FieldRef<MapTemperature, Map> mapRef = AccessTools.FieldRefAccess<MapTemperature, Map>("map");

        internal static void Add(MapTemperature t, ref float result)
        {
            if (Current.ProgramState != ProgramState.Playing) return;
            var map = mapRef(t);
            if (map == null) return;
            var st = DNDMSkyMaps.Get(map);
            if (st != null && st.tempOffset != 0f) result += st.tempOffset;
        }

        static void Postfix(MapTemperature __instance, ref float __result) => Add(__instance, ref __result);
    }

    [HarmonyPatch(typeof(MapTemperature), nameof(MapTemperature.SeasonalTemp), MethodType.Getter)]
    static class Patch_DNDMSkySeasonalTemp
    {
        static void Postfix(MapTemperature __instance, ref float __result) => Patch_DNDMSkyOutdoorTemp.Add(__instance, ref __result);
    }

    /// <summary>
    /// After the conditions of a map ticked: the keeper holds its conditions over the next pulse (every tick, see
    /// <see cref="DNDMConditionKeeper.Hold"/>) and, every 250 ticks, ends conditions whose sources are gone.
    /// </summary>
    [HarmonyPatch(typeof(GameConditionManager), nameof(GameConditionManager.GameConditionManagerTick))]
    static class Patch_DNDMSkyKeeperSweep
    {
        static void Postfix(GameConditionManager __instance)
        {
            var map = __instance.ownerMap;
            if (map == null) return;
            try { DNDMConditionKeeper.Hold(map); }
            catch (Exception e) { OtherMods.Once("keeperhold", "Condition keeper hold failed: " + e.Message); }
            if (!map.IsHashIntervalTick(DNDMSkyMaps.Interval)) return;
            try { DNDMConditionKeeper.Sweep(map); }
            catch (Exception e) { OtherMods.Once("keepersweep", "Condition keeper sweep failed: " + e.Message); }
        }
    }

    /// <summary>
    /// Devil's Sky Altar from the blocking tier (default Mk. III): a harmful condition that starts on its map (or, setting, in the whole
    /// world while it would reach that map) is turned away at once. Conditions of quests, of a causer building (ship parts, the
    /// weather controller) and the ones the condition keeper starts for the Angel's buildings are left alone.
    /// </summary>
    [HarmonyPatch(typeof(GameConditionManager), nameof(GameConditionManager.RegisterCondition))]
    static class Patch_DNDMSkyAltarBlock
    {
        static void Postfix(GameConditionManager __instance, GameCondition cond)
        {
            if (cond == null || Current.ProgramState != ProgramState.Playing) return;
            try { CompDNDMSkyAltar.TryBlock(__instance, cond); }
            catch (Exception e) { OtherMods.Once("skyblock", "Sky Altar block failed: " + e.Message); }
        }
    }
}
