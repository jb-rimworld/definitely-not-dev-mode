using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The one switch-off rule (PLAN G13a) for what already stands, in every area at once: the "magic" comps of DNDM
    /// (our own ThingComps, not subclasses of vanilla comps such as glowers, power or temperature control) skip their ticks while
    /// their area is switched off AND the global setting "switched-off areas also stop working" is on. With the setting off
    /// (default) the prefix returns at the first check. Power plants, lights and heaters stop through <see cref="Patch_DNDMOffStopsPower"/>,
    /// <see cref="Patch_DNDMOffStopsGlow"/> and <see cref="Patch_DNDMOffStopsHeat"/>; thermostats and the Extras auras ask the rule
    /// themselves. Doors, walls, storage and batteries never stop (<see cref="DNDMAreas.NeverStops"/>): stopping them could trap
    /// pawns, drop items or lose the stored power.
    /// </summary>
    [HarmonyPatch]
    static class Patch_DNDMAreaTickGate
    {
        static readonly string[] TickNames = { "CompTick", "CompTickRare", "CompTickLong", "CompTickInterval" };

        static bool Magic(Type t)
        {
            if (t.IsAbstract || !typeof(ThingComp).IsAssignableFrom(t)) return false;
            if (t == typeof(CompDNDMHediffAura) || typeof(CompDNDMHediffAura).IsAssignableFrom(t)) return true;
            return t.BaseType == typeof(ThingComp);
        }

        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var t in typeof(Patch_DNDMAreaTickGate).Assembly.GetTypes().Where(Magic))
                foreach (var n in TickNames)
                {
                    var m = AccessTools.DeclaredMethod(t, n);
                    if (m != null && !m.IsAbstract) yield return m;
                }
        }

        static bool Prefix(ThingComp __instance)
        {
            if (!DNDMAreas.OffStopsStanding) return true;
            var def = __instance?.parent?.def;
            return def == null || DNDMAreas.DefWorks(def);
        }
    }

    /// <summary>Inspect line on a DNDM building whose area is switched off: says whether it keeps working (and how to change that).</summary>
    [HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.GetInspectString))]
    static class Patch_DNDMAreaOffInspect
    {
        static void Postfix(ThingWithComps __instance, ref string __result)
        {
            try
            {
                var def = __instance?.def;
                if (def?.GetModExtension<DNDMDefExtension>() == null || DNDMAreas.DefOn(def)) return;
                if (DNDMAreas.AreaOf(def) == "Walls/Free") return;   // hidden by a preference (Walls page), not switched off: no line
                string line = DNDMAreas.DefWorks(def) ? "DNDM_AreaOffKeeps".Translate().ToString()
                    : DNDMAreas.NeverStops(__instance) ? "DNDM_AreaOffKeepsAlways".Translate().ToString()
                    : "DNDM_AreaOffStopped".Translate().ToString();
                __result = string.IsNullOrEmpty(__result) ? line : __result + "\n" + line;
            }
            catch (Exception e) { DNDMMod.K?.Fail(JBFramework.KitMod.Core, "AreaOffInspect", e); }
        }
    }

    /// <summary>A Devil's power plant of a stopped area produces nothing (vanilla's own output update, so the grid sees 0 W at once).</summary>
    [HarmonyPatch(typeof(CompPowerPlant), nameof(CompPowerPlant.UpdateDesiredPowerOutput))]
    static class Patch_DNDMOffStopsPower
    {
        static void Postfix(CompPowerPlant __instance)
        {
            if (!DNDMAreas.OffStopsStanding) return;
            if (DNDMAreas.Stopped(__instance?.parent)) __instance.PowerOutput = 0f;
        }
    }

    /// <summary>A Devil's light of a stopped area goes dark (re-checked when the settings change, see <see cref="DNDMAreas.RefreshStanding"/>).</summary>
    [HarmonyPatch(typeof(CompGlower), "ShouldBeLitNow", MethodType.Getter)]
    static class Patch_DNDMOffStopsGlow
    {
        static void Postfix(CompGlower __instance, ref bool __result)
        {
            if (!__result || !DNDMAreas.OffStopsStanding) return;
            if (DNDMAreas.Stopped(__instance?.parent)) __result = false;
        }
    }

    /// <summary>A Devil's heater (campfire, lamps with heat) of a stopped area pushes no heat.</summary>
    [HarmonyPatch(typeof(CompHeatPusher), nameof(CompHeatPusher.ShouldPushHeatNow), MethodType.Getter)]
    static class Patch_DNDMOffStopsHeat
    {
        static void Postfix(CompHeatPusher __instance, ref bool __result)
        {
            if (!__result || !DNDMAreas.OffStopsStanding) return;
            if (DNDMAreas.Stopped(__instance?.parent)) __result = false;
        }
    }
}
