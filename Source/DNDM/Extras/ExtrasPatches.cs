using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    // Research bank: vanilla compares the bench def by reference (project.requiredResearchBuilding) and demands linked
    // facilities (multi-analyzer). A different building can only satisfy that by patching the check. Both patches are
    // guarded: the target must exist, and they do nothing unless the bench in question is a Building_DNDMResearchBank
    // and the "counts as any project" setting is on. Cost for every other bench: one type check.

    [HarmonyPatch]
    static class Patch_CanBeResearchedAt
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(ResearchProjectDef), "CanBeResearchedAt", new[] { typeof(Building_ResearchBench), typeof(bool) });
            if (target == null) DNDMLog.Warn("Extras: ResearchProjectDef.CanBeResearchedAt not found; research bank will only work for projects without a required bench.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static bool Prefix(Building_ResearchBench bench, bool ignoreResearchBenchPowerStatus, ref bool __result)
        {
            if (!(bench is Building_DNDMResearchBank)) return true;
            ExtrasModule m = ExtrasModule.Instance;
            if (m == null || !m.bankAnyProject) return true;
            // the bank counts as any bench and as every facility; it still respects a power comp if someone adds one
            CompPowerTrader power = bench.GetComp<CompPowerTrader>();
            __result = ignoreResearchBenchPowerStatus || power == null || power.PowerOn;
            return false;
        }
    }

    [HarmonyPatch]
    static class Patch_NeedResearchBenchAlert
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.PropertyGetter(typeof(Alert_NeedResearchBench), "HasRequiredResearchBench");
            if (target == null) DNDMLog.Warn("Extras: Alert_NeedResearchBench.HasRequiredResearchBench not found; the 'need research bench' alert may show with only a research bank.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static void Postfix(ref bool __result)
        {
            if (__result) return;
            ExtrasModule m = ExtrasModule.Instance;
            if (m == null || !m.bankAnyProject) return;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                List<Building> all = maps[i].listerBuildings.allBuildingsColonist;
                for (int j = 0; j < all.Count; j++)
                    if (all[j] is Building_DNDMResearchBank) { __result = true; return; }
            }
        }
    }

    // Instant door: the opening time is fixed per tier. Vanilla divides by the DoorOpenSpeed stat, which a stone or
    // other slow material would drag down; the postfix replaces the result for the three DNDM doors only.
    [HarmonyPatch]
    static class Patch_InstantDoorTicks
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.PropertyGetter(typeof(Building_Door), "TicksToOpenNow");
            if (target == null) DNDMLog.Warn("Extras: Building_Door.TicksToOpenNow not found; instant doors open at the material's speed.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static void Postfix(Building_Door __instance, ref int __result)
        {
            ExtrasModule m = ExtrasModule.Instance;
            if (m == null) return;
            int tier = m.DoorTierOf(__instance.def);
            if (tier > 0) __result = m.DoorOpenTicks(tier);
        }
    }

    // Save compatibility: before 14.10.2026 the instant doors had no material. Vanilla's Thing.ExposeData (PostLoadInit)
    // would log a red error per such door and then pick the default material itself. This prefix runs first and sets the
    // default quietly. It patches Building_Door.ExposeData only (doors, not every thing in the game; B7), and only acts in
    // PostLoadInit on a DNDM door without stuff.
    [HarmonyPatch]
    static class Patch_InstantDoorLoadStuff
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(Building_Door), nameof(Building_Door.ExposeData));
            if (target == null || target.DeclaringType != typeof(Building_Door))
            {
                DNDMLog.Warn("Extras: Building_Door.ExposeData not found; instant doors from saves before 14.10.2026 log one error each when loaded.");
                return false;
            }
            return true;
        }

        static MethodBase TargetMethod() => target;

        static void Prefix(Building_Door __instance)
        {
            if (Scribe.mode != LoadSaveMode.PostLoadInit || __instance.Stuff != null) return;
            ExtrasModule m = ExtrasModule.Instance;
            if (m == null || m.DoorTierOf(__instance.def) == 0) return;
            ThingDef stuff = GenStuff.DefaultStuffFor(__instance.def);
            if (stuff != null) __instance.SetStuffDirect(stuff);
        }
    }
}
