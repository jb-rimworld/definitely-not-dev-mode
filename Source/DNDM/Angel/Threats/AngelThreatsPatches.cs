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
    /// 2.2: not only raids. Patched on IncidentWorker.TryExecute (every incident passes it); <see cref="AngelThreatsFire.CategoryOf"/>
    /// sorts the incident (raid, manhunters, infestation, mech cluster, anomaly, other) and the settings say which kinds bring company
    /// (default: raids and manhunter packs). The extras call the worker's TryExecuteWorker directly (no second tale, no second
    /// "incident fired" bookkeeping). Extras of non-raid threats are capped by "choirNonRaidMax".
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    static class Patch_AngelChoir
    {
        static int depth;
        static readonly MethodInfo execWorker = AccessTools.Method(typeof(IncidentWorker), "TryExecuteWorker");
        /// <summary>Extra raids the Choir launched successfully since the game started (tests, inspect).</summary>
        public static int ExtraThreats;
        /// <summary>The kind of threat the last choir call multiplied (tests).</summary>
        public static AngelThreatCat? LastCategory;
        /// <summary>How many extra raids the last choir call launched (tests).</summary>
        public static int LastExtras;
        /// <summary>The points every extra raid of the last choir call asked for (tests).</summary>
        public static float LastExtraPoints;

        public struct State
        {
            public bool active;
            public AngelThreatCat cat;
            public int extra;
            public float points;
            public bool letterLine;
            public string oldText;
        }

        static void Prefix(IncidentWorker __instance, IncidentParms parms, out State __state)
        {
            __state = default;
            if (depth > 0 || parms == null || !(parms.target is Map map)) return;
            try
            {
                var m = AngelThreatsModule.Instance;
                if (m == null) return;
                var cat = AngelThreatsFire.CategoryOf(__instance?.def);
                if (cat == null || !m.ChoirCounts(cat.Value)) return;
                int tier = AngelThreatsCache.Best(map, AngelThreatsModule.Fam.Choir);
                if (tier <= 0) return;
                bool quest = parms.quest != null || !parms.questTag.NullOrEmpty();
                if (quest ? !m.choirQuests : !AngelStorytellerFiring.Active) return;   // not the storyteller's: a ritual, an ability, another mod's own call
                if (!m.choirOwnThreats && AngelThreatsFire.OwnFiring) return;   // Summoning Circle and Trumpet: their own points, no company
                int n = m.ChoirExtra(tier, cat.Value);
                if (n <= 0) return;
                __state.active = true;
                __state.cat = cat.Value;
                __state.extra = n;
                __state.points = parms.points;
                __state.oldText = parms.customLetterText;
                if (!m.choirAllLetters && parms.sendLetter && !parms.silent)
                {
                    __state.letterLine = true;
                    AngelThreatsFire.Sign(parms, (cat.Value == AngelThreatCat.Raid ? "DNDM_AngelThreats_ChoirLetter" : "DNDM_AngelThreats_ChoirLetterOther").Translate(n));
                }
            }
            catch (Exception e) { OtherMods.Once("choir prefix", "Angel's Choir failed: " + e.Message); __state = default; }
        }

        static void Postfix(IncidentWorker __instance, IncidentParms parms, bool __result, State __state)
        {
            if (!__state.active) return;
            if (__state.letterLine) parms.customLetterText = __state.oldText;
            if (!__result || execWorker == null) return;
            // raids only come along when they are hostile; the other threats have no faction
            if (__state.cat == AngelThreatCat.Raid && (parms.faction == null || !parms.faction.HostileTo(Faction.OfPlayer))) return;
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
                        c.pawnKind = parms.pawnKind;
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
            LastCategory = __state.cat;
            ExtraThreats += ok;
        }
    }

    /// <summary>
    /// Herald per category (2.2): the Herald's factor sits in the map's threat points, which every storyteller threat reads. For the kinds of
    /// threat switched off in the settings the factor is taken out again just before the incident runs (points / the Herald's factor).
    /// Only for incidents the storyteller fires (<see cref="AngelStorytellerFiring"/>): their points come from the map's threat points. Fixed
    /// points of a ritual (the insect jelly tunnels), a psycast or ability, another mod's own call never carried the factor and are left alone,
    /// as are quest incidents and the Angel's own buildings' firings. Approximate on purpose: a cap that clipped the points earlier is not
    /// reconstructed. Runs before the Choir's prefix, so the extras share the same points.
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    static class Patch_AngelHeraldCategories
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(IncidentWorker __instance, IncidentParms parms)
        {
            if (parms == null || parms.points <= 0f || !(parms.target is Map map) || AngelThreatsFire.AnyFiring || !AngelStorytellerFiring.Active) return;
            var m = AngelThreatsModule.Instance;
            if (m == null || !m.Available) return;
            var cat = AngelThreatsFire.CategoryOf(__instance?.def);
            if (cat == null || m.HeraldCounts(cat.Value)) return;
            if (parms.quest != null || !parms.questTag.NullOrEmpty()) return;
            try
            {
                float f = m.HeraldFactorFor(map);
                if (f <= 1.0001f) return;
                LastBefore = parms.points;
                parms.points = Mathf.Max(1f, parms.points / f);
                LastAfter = parms.points;
            }
            catch (Exception e) { OtherMods.Once("herald cats", "Angel's Herald (categories) failed: " + e.Message); }
        }

        /// <summary>Points before and after the last category correction (tests).</summary>
        public static float LastBefore, LastAfter;
    }

    /// <summary>
    /// True while Storyteller.TryFire runs: the storyteller's own threats, the incident queue (storyteller triggers, delayed incidents)
    /// and the Angel's buildings, which fire through it too. Vanilla's other callers of IncidentWorker.TryExecute (rituals, abilities,
    /// site raids, other mods) pass their own points; the Herald correction and the Choir leave those alone. A counter (re-entrant) on the
    /// main thread, no allocation.
    /// </summary>
    [HarmonyPatch(typeof(Storyteller), nameof(Storyteller.TryFire))]
    static class AngelStorytellerFiring
    {
        static int depth;
        public static bool Active => depth > 0;

        [HarmonyPriority(Priority.First)]
        static void Prefix(out bool __state) { depth++; __state = true; }

        static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state && depth > 0) depth--;
            return __exception;
        }
    }
}
