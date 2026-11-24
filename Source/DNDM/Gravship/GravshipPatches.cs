using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace DNDM
{
    // Every patch: Prepare() skips it without Odyssey; the body first asks GravshipModule.Works (which reads DNDMAreas.On).

    /// <summary>Flight Computer: launch quality 100 % and no negative landing outcome, whoever pilots.
    /// RitualOutcomeEffectWorker_GravshipLaunch.Apply writes engine.launchInfo, then opens the destination picker;
    /// this postfix runs before a tile is chosen, so the cooldown (from quality) and the landing roll see the fixed values.</summary>
    [HarmonyPatch(typeof(RitualOutcomeEffectWorker_GravshipLaunch), nameof(RitualOutcomeEffectWorker_GravshipLaunch.Apply))]
    public static class Patch_DNDMPerfectLaunch
    {
        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Postfix(float progress, LordJob_Ritual jobRitual)
        {
            if (progress < 1f || !GravshipModule.FamWorks("FlightComputer")) return;
            var m = GravshipModule.Instance;
            if (m == null || !m.perfectFlight) return;
            var engine = jobRitual?.selectedTarget.Thing?.TryGetComp<CompPilotConsole>()?.engine;
            if (engine?.launchInfo == null || !GravshipModule.HasComputer(engine)) return;
            engine.launchInfo.quality = 1f;
            engine.launchInfo.doNegativeOutcome = false;
        }
    }

    /// <summary>Flight Computer: no negative landing outcome, also after an aborted landing (AbortLanding re-rolls with x2 chance).</summary>
    [HarmonyPatch(typeof(WorldComponent_GravshipController), "LandingEnded")]
    public static class Patch_DNDMNoBadLanding
    {
        static readonly AccessTools.FieldRef<WorldComponent_GravshipController, Gravship> gravshipRef =
            AccessTools.FieldRefAccess<WorldComponent_GravshipController, Gravship>("gravship");

        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Prefix(WorldComponent_GravshipController __instance)
        {
            if (!GravshipModule.FamWorks("FlightComputer")) return;
            var m = GravshipModule.Instance;
            if (m == null || !m.perfectFlight) return;
            var engine = gravshipRef(__instance)?.Engine;
            if (engine?.launchInfo == null || !engine.launchInfo.doNegativeOutcome) return;
            if (GravshipModule.HasComputer(engine)) engine.launchInfo.doNegativeOutcome = false;
        }
    }

    /// <summary>Grav Anchor: the takeoff map is kept (vanilla looks only for ThingDefOf.GravAnchor when the launch starts).</summary>
    [HarmonyPatch(typeof(WorldComponent_GravshipController), nameof(WorldComponent_GravshipController.InitiateTakeoff))]
    public static class Patch_DNDMAnchorTakeoff
    {
        static readonly AccessTools.FieldRef<WorldComponent_GravshipController, bool> hasAnchorRef =
            AccessTools.FieldRefAccess<WorldComponent_GravshipController, bool>("mapHasGravAnchor");

        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Postfix(WorldComponent_GravshipController __instance, Building_GravEngine engine)
        {
            if (!GravshipModule.FamWorks("GravAnchor") || hasAnchorRef(__instance)) return;
            if (GravshipModule.HasAnchor(engine?.Map)) hasAnchorRef(__instance) = true;
        }
    }

    /// <summary>Grav Anchor: a map with one is never removed (same rule as the vanilla anchor and the grav engine).</summary>
    [HarmonyPatch(typeof(Map), nameof(Map.AnyBuildingBlockingMapRemoval), MethodType.Getter)]
    public static class Patch_DNDMAnchorKeepsMap
    {
        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Postfix(Map __instance, ref bool __result)
        {
            if (__result || !GravshipModule.FamWorks("GravAnchor")) return;
            if (GravshipModule.HasAnchor(__instance)) __result = true;
        }
    }

    /// <summary>Grav Anchor: no "this map will be abandoned" confirmation, exactly as vanilla skips it for its own anchor.</summary>
    [HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.PreLaunchConfirmation))]
    public static class Patch_DNDMAnchorNoAbandonWarning
    {
        static bool Prepare() => ModsConfig.OdysseyActive;

        static bool Prefix(Building_GravEngine engine, Action launchAction)
        {
            if (!GravshipModule.FamWorks("GravAnchor") || launchAction == null) return true;
            if (!GravshipModule.HasAnchor(engine?.Map)) return true;
            launchAction();
            return false;
        }
    }

    /// <summary>Life Support Mk. III: a room it marked counts as airtight even when exposed to space (hot getter: early outs first).</summary>
    [HarmonyPatch(typeof(Room), nameof(Room.Vacuum), MethodType.Getter)]
    public static class Patch_DNDMBreachProof
    {
        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Postfix(Room __instance, ref float __result)
        {
            if (__result <= 0f || BreachProofRooms.Count == 0) return;
            if (!GravshipModule.FamWorks("LifeSupport")) return;
            if (BreachProofRooms.Has(__instance) && !__instance.TouchesMapEdge) __result = 0f;
        }
    }

    /// <summary>Clears the breach-proof marks when a game is loaded or started (rooms of the old game are gone).</summary>
    [HarmonyPatch(typeof(Game), nameof(Game.FinalizeInit))]
    public static class Patch_DNDMBreachProofReset
    {
        static bool Prepare() => ModsConfig.OdysseyActive;
        static void Prefix() => BreachProofRooms.Clear();
    }
}
