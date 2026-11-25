using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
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

    /// <summary>
    /// Grav Anchor: landing back on the takeoff tile is allowed, as vanilla allows it with its own anchor. The tile check is a
    /// lambda inside CompPilotConsole.StartChoosingDestination (<c>parent.Map.listerThings.AnyThingWithDef(ThingDefOf.GravAnchor)</c>);
    /// this transpiler swaps exactly that call for <see cref="DNDMAnchorCheck.Any"/> in every CompPilotConsole method (closures
    /// included) that loads ThingDefOf.GravAnchor. Nothing else is touched; if vanilla changes the shape, no method matches and the
    /// old behaviour (same tile refused) simply stays.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_DNDMAnchorSameTile
    {
        static readonly FieldInfo anchorField = AccessTools.Field(typeof(ThingDefOf), nameof(ThingDefOf.GravAnchor));
        static readonly MethodInfo anyWithDef = AccessTools.Method(typeof(ListerThings), nameof(ListerThings.AnyThingWithDef), new[] { typeof(ThingDef) });
        static readonly MethodInfo ours = AccessTools.Method(typeof(DNDMAnchorCheck), nameof(DNDMAnchorCheck.Any));

        static bool Prepare() => ModsConfig.OdysseyActive && anchorField != null && anyWithDef != null && TargetMethods().Any();

        static IEnumerable<MethodBase> TargetMethods()
        {
            var types = new List<Type> { typeof(CompPilotConsole) };
            types.AddRange(typeof(CompPilotConsole).GetNestedTypes(AccessTools.all));
            foreach (var t in types)
                foreach (var m in t.GetMethods(AccessTools.all | BindingFlags.DeclaredOnly))
                {
                    if (m.IsAbstract || m.ContainsGenericParameters) continue;
                    bool hit = false;
                    try { hit = PatchProcessor.ReadMethodBody(m).Any(p => Equals(p.Value, anchorField)); } catch { }
                    if (hit) yield return m;
                }
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0 && list[i - 1].LoadsField(anchorField) && list[i].Calls(anyWithDef))
                {
                    list[i].opcode = OpCodes.Call;
                    list[i].operand = ours;
                }
            }
            return list;
        }
    }

    /// <summary>"Is there a grav anchor on this map": the vanilla one, or a working Devil's Grav Anchor (only asked by the patched tile check).</summary>
    public static class DNDMAnchorCheck
    {
        public static bool Any(ListerThings lister, ThingDef def)
        {
            if (lister == null) return false;
            if (lister.AnyThingWithDef(def)) return true;
            var a = GravshipModule.AnchorDef;
            return a != null && def == ThingDefOf.GravAnchor && GravshipModule.FamWorks("GravAnchor") && lister.AnyThingWithDef(a);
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

    /// <summary>
    /// Takeoff with a grav anchor (the Devil's anchor makes vanilla take this path, vanilla's own anchor does too): right after the ship
    /// left, vanilla calls VacuumComponent.RebuildData while the launch site's regions are still dirty. Its MergeRoomsIntoGroups loops
    /// over map.regionGrid.AllRooms and asks for the room beside an open vent or door, which rebuilds the dirty regions INSIDE that loop:
    /// "Collection was modified", a red error at takeoff (seen in p3b_sl and in a vanilla-only Odyssey run, 2 of 25 takeoffs). The
    /// regions are rebuilt first, as the loop would do anyway; a clean map costs one bool check. Test: dndm.gravship ("vacuum data
    /// rebuilt over dirty regions"), which fails without this patch.
    /// </summary>
    [HarmonyPatch(typeof(VacuumComponent), nameof(VacuumComponent.RebuildData))]
    public static class Patch_DNDMVacuumRegionsFirst
    {
        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Prefix(VacuumComponent __instance)
        {
            var u = __instance?.map?.regionAndRoomUpdater;
            if (u != null && u.Enabled && u.AnythingToRebuild) u.TryRebuildDirtyRegionsAndRooms();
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
            if (!BreachProofRooms.Has(__instance)) return;              // cheap lookup first; the area check builds a string
            if (!GravshipModule.FamWorks("LifeSupport")) return;
            if (!__instance.TouchesMapEdge) __result = 0f;
        }
    }

    /// <summary>
    /// Devil's buildings that carry a CompBreakdownable only because vanilla code needs one (the Devil's Thruster: CompGravshipThruster
    /// reads it in CanBeActive and in its inspect string) never break down. Found by the in-game suite dndm.gravship: without the comp the
    /// thruster never linked to the engine and its inspect pane threw a NullReferenceException.
    /// </summary>
    [HarmonyPatch(typeof(CompBreakdownable), nameof(CompBreakdownable.CheckForBreakdown))]
    public static class Patch_DNDMNeverBreaksDown
    {
        static bool Prepare() => ModsConfig.OdysseyActive;
        static bool Prefix(CompBreakdownable __instance) => __instance?.parent?.def?.GetModExtension<DNDMDefExtension>() == null;
    }

    /// <summary>Clears the breach-proof marks when a game is loaded or started (rooms of the old game are gone).</summary>
    [HarmonyPatch(typeof(Game), nameof(Game.FinalizeInit))]
    public static class Patch_DNDMBreachProofReset
    {
        static bool Prepare() => ModsConfig.OdysseyActive;
        static void Prefix() => BreachProofRooms.Clear();
    }
}
