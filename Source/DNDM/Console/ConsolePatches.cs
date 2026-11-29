using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    // "Free from work incapabilities": vanilla has no switch for this; the disabled tags come from backstories, traits,
    // genes, titles, roles and hediffs at read time. Two postfixes clear them for the pawns listed in
    // ConsoleState.Freed. Cost for every other pawn: one HashSet count check.
    // With the Console area switched off the pawns fall back to their vanilla incapabilities (the list is kept).

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.CombinedDisabledWorkTags), MethodType.Getter)]
    static class Patch_ConsoleFreedWorkTags
    {
        static void Postfix(Pawn __instance, ref WorkTags __result)
        {
            if (__result == WorkTags.None || ConsoleState.Freed.Count == 0) return;
            if (!ConsoleState.Freed.Contains(__instance.thingIDNumber) || !DNDMAreas.Works("Console")) return;
            __result = WorkTags.None;
        }
    }

    /// <summary>Kept-full needs stay full: right after the needs' own 150-tick fall (vanilla runs it in this method), the Console's
    /// kept-full needs of that pawn are full again (cost for everyone else: one count check, and only on the pawn's need interval).</summary>
    [HarmonyPatch(typeof(Pawn_NeedsTracker), nameof(Pawn_NeedsTracker.NeedsTrackerTickInterval))]
    static class Patch_ConsoleFrozenNeedsInterval
    {
        static void Postfix(Pawn ___pawn, int delta)
        {
            var st = ConsoleState.Instance;
            if (st == null || st.frozen.Count == 0 || ___pawn == null || !___pawn.IsHashIntervalTick(150, delta)) return;
            st.TopUpNow(___pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetDisabledWorkTypes))]
    static class Patch_ConsoleFreedWorkTypes
    {
        static void Postfix(Pawn __instance, List<WorkTypeDef> __result)
        {
            if (__result == null || __result.Count == 0 || ConsoleState.Freed.Count == 0) return;
            if (!ConsoleState.Freed.Contains(__instance.thingIDNumber) || !DNDMAreas.Works("Console")) return;
            __result.Clear(); // the pawn's own cache list; Notify_DisabledWorkTypesChanged rebuilds it when the flag goes
        }
    }
}
