using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's Etiquette Board: a royal throne room / bedroom impressiveness requirement of a room on a map with a working board needs
    /// x room factor (rounded up). Only the requirements of royal titles (any faction); precept rooms keep theirs.
    /// </summary>
    [HarmonyPatch(typeof(RoomRequirement_Impressiveness), nameof(RoomRequirement_Impressiveness.Met))]
    public static class Patch_AngelEtiquetteRoom
    {
        static bool Prepare() => ModsConfig.RoyaltyActive;

        internal static int Need(RoomRequirement_Impressiveness req, Room r, out bool raised)
        {
            raised = false;
            var m = AngelCrownModule.Instance;
            if (m == null || req == null || r == null || !m.IsRoyalRequirement(req)) return req?.impressiveness ?? 0;
            int t = m.EtiquetteOn(r.Map);
            if (t <= 0) return req.impressiveness;
            raised = true;
            return Mathf.CeilToInt(req.impressiveness * m.RoomFactor(t) - 0.0001f);
        }

        static void Postfix(RoomRequirement_Impressiveness __instance, Room r, ref bool __result)
        {
            if (!__result || r == null) return;
            int need = Need(__instance, r, out bool raised);
            if (raised && Mathf.Round(r.GetStat(RoomStatDefOf.Impressiveness)) < need) __result = false;
        }
    }

    /// <summary>The requirement's label shows the raised need ("Impressiveness 40/90") while an Etiquette Board counts for the room.</summary>
    [HarmonyPatch(typeof(RoomRequirement_Impressiveness), nameof(RoomRequirement_Impressiveness.Label))]
    public static class Patch_AngelEtiquetteRoomLabel
    {
        static bool Prepare() => ModsConfig.RoyaltyActive;

        static void Postfix(RoomRequirement_Impressiveness __instance, Room r, ref string __result)
        {
            if (r == null || __result == null) return;
            int need = Patch_AngelEtiquetteRoom.Need(__instance, r, out bool raised);
            string old = __instance.impressiveness.ToString();
            if (!raised || need == __instance.impressiveness || !__result.EndsWith(old)) return;
            __result = __result.Substring(0, __result.Length - old.Length) + need;
        }
    }

    /// <summary>
    /// Angel's Etiquette Board: every vanilla reader of a permit's cooldown (FactionPermit.OnCooldown, the royal aid options with their
    /// "free / costs honor" choice, the "permit ready again" message) asks <see cref="AngelCrownModule.PermitCooldownTicks"/> instead of
    /// RoyalTitlePermitDef.CooldownTicks (a tiny getter the JIT may inline, so its callers are rewritten instead of the getter).
    /// </summary>
    [HarmonyPatch]
    public static class Patch_AngelEtiquettePermits
    {
        static readonly MethodInfo getter = AccessTools.PropertyGetter(typeof(RoyalTitlePermitDef), nameof(RoyalTitlePermitDef.CooldownTicks));
        static readonly MethodInfo ours = AccessTools.Method(typeof(AngelCrownModule), nameof(AngelCrownModule.PermitCooldownTicks));

        static bool Prepare() => ModsConfig.RoyaltyActive && getter != null && ours != null && TargetMethods().Any();

        static IEnumerable<MethodBase> TargetMethods()
        {
            var types = new List<Type> { typeof(FactionPermit), typeof(Pawn_RoyaltyTracker), typeof(PermitsCardUtility) };
            try { types.AddRange(typeof(RoyalTitlePermitWorker).Assembly.GetTypes().Where(t => typeof(RoyalTitlePermitWorker).IsAssignableFrom(t))); }
            catch (Exception) { types.Add(typeof(RoyalTitlePermitWorker)); }
            var all = new List<Type>();
            foreach (var t in types.Distinct()) { all.Add(t); try { all.AddRange(t.GetNestedTypes(AccessTools.all)); } catch (Exception) { } }
            var seen = new HashSet<MethodBase>();
            foreach (var t in all.Distinct())
            {
                MethodInfo[] ms;
                try { ms = t.GetMethods(AccessTools.all | BindingFlags.DeclaredOnly); } catch (Exception) { continue; }
                foreach (var m in ms)
                {
                    if (m.IsAbstract || m.ContainsGenericParameters) continue;
                    bool hit = false;
                    try { hit = PatchProcessor.ReadMethodBody(m).Any(p => Equals(p.Value, getter)); } catch (Exception) { }
                    if (hit && seen.Add(m)) yield return m;
                }
            }
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var ci in instructions)
            {
                if (ci.Calls(getter)) { ci.opcode = OpCodes.Call; ci.operand = ours; }
                yield return ci;
            }
        }
    }

    /// <summary>
    /// Angel's Psychic Static: what the colonist's psyfocus lost in this tick interval (vanilla: once every 150 ticks, not while
    /// meditating) is lost x factor. Psyfocus gained in the same call is never touched.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.PsychicEntropyTrackerTickInterval))]
    public static class Patch_AngelStaticPsyfocus
    {
        static bool Prepare() => ModsConfig.RoyaltyActive;

        static void Prefix(float ___currentPsyfocus, out float __state) { __state = ___currentPsyfocus; }

        static void Postfix(Pawn ___pawn, ref float ___currentPsyfocus, float __state)
        {
            float drop = __state - ___currentPsyfocus;
            if (drop <= 0f) return;
            var m = AngelCrownModule.Instance;
            if (m == null || !AngelCrownModule.Colonist(___pawn)) return;
            int t = m.StaticOn(___pawn.MapHeld);
            if (t <= 0) return;
            float f = m.PsyfocusFactor(t);
            if (f > 1f) ___currentPsyfocus = Mathf.Clamp01(___currentPsyfocus - drop * (f - 1f));
        }
    }
}
