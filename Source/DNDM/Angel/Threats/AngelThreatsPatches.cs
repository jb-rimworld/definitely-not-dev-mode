using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's Choir: every enemy raid on a map with a working Choir arrives with +1 / +2 / +4 more raids of the same faction, strategy
    /// and arrival mode at once, each from its own spawn point (a copy of the parms with spawn centre, groups and lord reset; like the
    /// old "Multiple Raids" mod). Quest raids only with the setting, the raids of the Summoning Circle and the Trumpet only with their
    /// setting (the Doom Altar's always). The extras of one raid share the points cap (<see cref="DNDMThreatPoints.MaxPoints"/>) between
    /// them. One combined line in the first letter (setting: every raid its own letter). Re-entrancy guard: the extra raids never bring
    /// company themselves.
    /// Patched on IncidentWorker_RaidEnemy.TryExecuteWorker (it calls IncidentWorker_Raid.TryExecuteWorker and then counts the raid).
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "TryExecuteWorker")]
    static class Patch_AngelChoir
    {
        static int depth;
        static readonly MethodInfo execWorker = AccessTools.Method(typeof(IncidentWorker), "TryExecuteWorker");
        /// <summary>Extra raids the Choir launched successfully since the game started (tests, inspect).</summary>
        public static int ExtraRaids;
        /// <summary>How many extra raids the last choir call launched (tests).</summary>
        public static int LastExtras;
        /// <summary>The points every extra raid of the last choir call asked for (tests).</summary>
        public static float LastExtraPoints;

        public struct State
        {
            public bool active;
            public int extra;
            public float points;
            public bool letterLine;
            public string oldText;
        }

        static void Prefix(IncidentParms parms, out State __state)
        {
            __state = default;
            if (depth > 0 || parms == null || !(parms.target is Map map)) return;
            try
            {
                var m = AngelThreatsModule.Instance;
                if (m == null) return;
                int tier = AngelThreatsCache.Best(map, AngelThreatsModule.Fam.Choir);
                if (tier <= 0) return;
                if (!m.choirQuests && (parms.quest != null || !parms.questTag.NullOrEmpty())) return;
                if (!m.choirOwnThreats && AngelThreatsFire.OwnFiring) return;   // Summoning Circle and Trumpet: their own points, no company
                int n = m.ChoirExtra(tier);
                if (n <= 0) return;
                __state.active = true;
                __state.extra = n;
                __state.points = parms.points;
                __state.oldText = parms.customLetterText;
                if (!m.choirAllLetters && parms.sendLetter && !parms.silent)
                {
                    __state.letterLine = true;
                    AngelThreatsFire.Sign(parms, "DNDM_AngelThreats_ChoirLetter".Translate(n));
                }
            }
            catch (Exception e) { OtherMods.Once("choir prefix", "Angel's Choir failed: " + e.Message); __state = default; }
        }

        static void Postfix(IncidentWorker_RaidEnemy __instance, IncidentParms parms, bool __result, State __state)
        {
            if (!__state.active) return;
            if (__state.letterLine) parms.customLetterText = __state.oldText;
            if (!__result || parms.faction == null || !parms.faction.HostileTo(Faction.OfPlayer) || execWorker == null) return;
            var m = AngelThreatsModule.Instance;
            float basePts = __state.points > 0f ? __state.points : parms.points;
            float pts = AngelThreatsModule.Capped(basePts * (m?.choirShare ?? 1f), basePts);
            // the extras of one raid share the Angel's cap between them (a raid that is already above it may bring one more of its size)
            float total = Mathf.Max(DNDMThreatPoints.MaxPoints, basePts);
            if (pts * __state.extra > total) pts = total / __state.extra;
            LastExtraPoints = pts;
            int ok = 0;
            depth++;
            try
            {
                // an extra raid that finds nothing on its first try (its pawn group or spawn point are random) gets two more: the Choir
                // promises its number of raids
                for (int i = 0; i < __state.extra; i++)
                {
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        var c = parms.ShallowCopy();
                        c.spawnCenter = IntVec3.Invalid;
                        c.spawnRotation = Rot4.South;
                        c.pawnGroups = null;
                        c.pawnGroupMakerSeed = null;
                        c.pawnCount = 0;
                        c.lord = null;
                        c.gifts = null;
                        c.storeGeneratedNeutralPawns = null;
                        c.infestationLocOverride = null;
                        c.mechClusterSketch = null;
                        c.points = pts;
                        c.customLetterText = __state.oldText;
                        c.sendLetter = parms.sendLetter && m != null && m.choirAllLetters;
                        bool done = false;
                        try { done = (bool)execWorker.Invoke(__instance, new object[] { c }); }
                        catch (Exception e) { OtherMods.Once("choir extra", "Angel's Choir: an extra raid failed: " + (e.InnerException ?? e).Message); }
                        if (done) { ok++; break; }
                    }
                }
            }
            finally { depth--; }
            LastExtras = ok;
            ExtraRaids += ok;
        }
    }
}
