#if JB_TESTS
// Test builds only: in a test run (JB_TEST set) a gravship that arrives waits for the player's "Confirm landing" click (vanilla
// TickManager.ForcePaused while WorldComponent_GravshipController.LandingAreaConfirmationInProgress), which nobody can give in an
// offscreen run: the game keeps drawing frames but never ticks again, so the harness (tick driven) never starts. This clicks the button
// the way a player does, frame driven: the "move" tool is put away first (the button refuses while it is selected), then exactly the
// button's code. After the landing the view goes back to the colony's first home map: the landing makes the landing map the current
// one (as for a player), but the suites work on Find.CurrentMap = the test colony. Found and proven 25.11.2026 (handoff "Gravship load
// and flaky checks").
using System.Linq;
using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM.Testing
{
    [HarmonyPatch(typeof(Root_Play), "Update")]
    internal static class TestLandingConfirm
    {
        static readonly bool active = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JB_TEST"));
        static readonly AccessTools.FieldRef<WorldComponent_GravshipController, GravshipLandingMarker> markerRef =
            AccessTools.FieldRefAccess<WorldComponent_GravshipController, GravshipLandingMarker>("landingMarker");
        /// <summary>Landings confirmed in this run (for the suites' notes).</summary>
        internal static int Confirmed;
        static Map landingMap;
        /// <summary>The map of the last landing this class confirmed (null before one).</summary>
        internal static Map LastLandingMap;

        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Postfix()
        {
            if (!active || Current.ProgramState != ProgramState.Playing || LongEventHandler.AnyEventNowOrWaiting) return;
            try
            {
                var gc = Find.GravshipController;
                if (gc == null) return;
                if (landingMap != null && !gc.LandingAreaConfirmationInProgress && !WorldComponent_GravshipController.CutsceneInProgress && Find.CurrentGravship == null)
                {
                    var home = Find.Maps.Where(m => m != landingMap && m.IsPlayerHome).OrderBy(m => m.uniqueID).FirstOrDefault();
                    if (home != null && Find.CurrentMap != home) Current.Game.CurrentMap = home;
                    Log.Message("[DNDM test] gravship landed on " + landingMap + "; current map back to " + Find.CurrentMap);
                    landingMap = null;
                }
                if (!gc.LandingAreaConfirmationInProgress) return;
                var marker = markerRef(gc);
                if (marker == null || !marker.Spawned) return;
                if (Find.DesignatorManager.SelectedDesignator is Designator_MoveGravship) Find.DesignatorManager.Deselect();
                var map = marker.Map;
                marker.BeginLanding(gc);
                markerRef(gc) = null;
                landingMap = map; LastLandingMap = map;
                Confirmed++;
                Log.Message("[DNDM test] gravship landing confirmed like the \"Confirm landing\" button (" + map + ", tick " + Find.TickManager.TicksGame + ")");
            }
            catch (Exception e) { Log.Warning("[DNDM test] could not confirm the gravship landing: " + e.Message); }
        }
    }
}
#endif
