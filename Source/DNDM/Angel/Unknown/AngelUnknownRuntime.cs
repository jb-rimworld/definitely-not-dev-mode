using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    // ================================================================ Void Lure
    /// <summary>
    /// The Void Lure's calls: one Anomaly threat (IncidentDef.IsAnomalyIncident, category ThreatBig/ThreatSmall: dynamic, so DLC
    /// updates and mods that add Anomaly threats are included) through the storyteller's own TryFire. By default vanilla's own gate
    /// stays: with an inactive monolith only tier-0 horrors come (shamblers, psychic ritual sieges); after its activation the rest
    /// follow. Storyteller settings (earliest day, "no big threats") are bypassed: the player built the lure.
    /// </summary>
    public static class AngelUnknownLure
    {
        /// <summary>The last call (tests, inspect string).</summary>
        public static IncidentDef LastFired;
        public static int LastFiredTick = -1;
        public static int Calls;

        static List<IncidentDef> pool;

        public static List<IncidentDef> Pool => pool ?? (pool = DefDatabase<IncidentDef>.AllDefsListForReading
            .Where(d => d.IsAnomalyIncident && d.Worker != null
                        && (d.category == IncidentCategoryDefOf.ThreatBig || d.category == IncidentCategoryDefOf.ThreatSmall)).ToList());

        /// <summary>Calls one Anomaly threat on the map now. Returns the incident that fired, or null when none could.</summary>
        public static IncidentDef Fire(Map map)
        {
            if (map == null || !ModsConfig.AnomalyActive) return null;
            // first at the map's own threat points; a young colony is often below what any horror needs (an entity group, a
            // ritual siege), so a second round raises the points to FallbackPoints (never above the Angel's points cap)
            return TryAll(map, -1f) ?? TryAll(map, Mathf.Min(FallbackPoints, DNDMThreatPoints.MaxPoints));
        }

        /// <summary>Points of the second round (only when nothing answered at the map's own points).</summary>
        public const float FallbackPoints = 500f;

        static IncidentDef TryAll(Map map, float minPoints)
        {
            bool forced = AngelUnknownModule.Instance?.lureIgnoreMonolith == true;
            var left = Pool.ToList();
            // even "ignore the monolith level" leaves out the horrors that come as a quest (unnatural darkness): their quest builds its
            // raid from the entities of the current level, and below theirs vanilla finds none and logs a red error
            if (forced) left.RemoveAll(d => d.Worker is IncidentWorker_GiveQuest && Find.Anomaly != null && Find.Anomaly.LevelDef.anomalyThreatTier < d.minAnomalyThreatLevel);
            while (left.Count > 0)
            {
                var d = left.RandomElementByWeightWithFallback(x => Mathf.Max(0.05f, x.Worker.BaseChanceThisGame));
                left.Remove(d);
                try
                {
                    var parms = StorytellerUtility.DefaultParmsNow(d.category, map);
                    parms.bypassStorytellerSettings = true;
                    parms.forced = forced;
                    if (minPoints > 0f && parms.points < minPoints) parms.points = minPoints;
                    if (Find.Storyteller.TryFire(new FiringIncident(d, null, parms)))
                    {
                        LastFired = d; LastFiredTick = Find.TickManager.TicksGame; Calls++;
                        return d;
                    }
                }
                catch (Exception e) { OtherMods.Once("angellure " + d.defName, "Void Lure: " + d.defName + " failed (" + e.Message + ")"); }
            }
            return null;
        }
    }

    public class CompProperties_DNDMAngelVoidLure : CompProperties
    {
        public CompProperties_DNDMAngelVoidLure() { compClass = typeof(CompDNDMAngelVoidLure); }
    }

    /// <summary>One lure per map does the calling (the strongest; then the oldest). The schedule is the game clock itself
    /// (a call when the ticks pass a whole multiple of the period), so nothing has to be saved.</summary>
    public class CompDNDMAngelVoidLure : ThingComp
    {
        public int Tier => AngelDlcbComp.TierOf(parent);
        int Period => AngelUnknownModule.Instance?.LureTicks(Tier) ?? 360000;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !AngelDlcbComp.Works(parent)) return;
            if (Find.TickManager.TicksGame % Period >= 250) return;
            if (!AngelDlcbComp.IsLeader(parent, AngelDlcbTiers.Defs("AngelUnknown", "VoidLure"))) return;
            var d = AngelUnknownLure.Fire(parent.Map);
            if (d == null) Messages.Message("DNDM_AngelUnknown_LureSilent".Translate(), parent, MessageTypeDefOf.NeutralEvent, false);
        }

        public override string CompInspectStringExtra()
        {
            int p = Period;
            int next = p - Find.TickManager.TicksGame % p;
            var m = AngelUnknownModule.Instance;
            string s = "DNDM_AngelUnknown_LureInspect".Translate(DNDMText.Dec(m?.LureDays(Tier) ?? 6f, "0.##"), next.ToStringTicksToPeriod()).Resolve();
            if (parent.Spawned && !AngelDlcbComp.IsLeader(parent, AngelDlcbTiers.Defs("AngelUnknown", "VoidLure")) && AngelDlcbComp.Works(parent))
                s += "\n" + "DNDM_AngelUnknown_LureNotLeader".Translate().Resolve();
            return s + AngelDlcbComp.Stopped(parent);
        }
    }

    // ================================================================ Containment Breach
    public class CompProperties_DNDMAngelBreach : CompProperties
    {
        public CompProperties_DNDMAngelBreach() { compClass = typeof(CompDNDMAngelBreach); }
    }

    public class CompDNDMAngelBreach : AngelDlcbComp.TierComp
    {
        public override string CompInspectStringExtra()
        {
            var m = AngelUnknownModule.Instance;
            if (m == null) return null;
            int t = AngelDlcbComp.TierOf(parent);
            int n = parent.Spawned ? parent.Map.listerThings.ThingsInGroup(ThingRequestGroup.EntityHolder).Count(x => x is Building_HoldingPlatform) : 0;
            string s = "DNDM_AngelUnknown_BreachInspect".Translate(m.BreachStrength(t).ToStringPercent(), DNDMText.Dec(m.BreachEscape(t), "0.#"), n).Resolve();
            if (parent.Spawned && AngelUnknownModule.TierOn(parent.Map, "Breach") > t) s += "\n" + "DNDM_AngelUnknown_Stronger".Translate().Resolve();
            return s + AngelDlcbComp.Stopped(parent);
        }
    }

    /// <summary>Containment Breach: a stat rule on ContainmentStrength of every entity holder on the map, and the escape MTB
    /// divided (postfix on ContainmentUtility.InitiateEscapeMtbDays; a "never" of -1 stays never).</summary>
    public static class AngelUnknownBreach
    {
        public const string RuleKey = "AngelUnknown.Breach";

        public static void Install()
        {
            if (StatDefOf.ContainmentStrength == null) return;
            DNDMStatRules.Add(StatDefOf.ContainmentStrength, RuleKey, StrengthRule, () => "DNDM_AngelUnknown_BreachLabel".Translate().Resolve());
        }

        static bool Active => AngelUnknownModule.Instance != null && DNDMAreas.Works("AngelUnknown/Breach");

        public static int TierAt(Map map) => map == null || !Active ? 0 : AngelUnknownModule.TierOn(map, "Breach");

        static bool StrengthRule(StatRequest req, out float factor, out float offset)
        {
            factor = 1f; offset = 0f;
            if (!(req.Thing is Building_HoldingPlatform plat)) return false;
            int t = TierAt(plat.MapHeld);
            if (t == 0) return false;
            factor = AngelUnknownModule.Instance.BreachStrength(t);
            return true;
        }

        public static float EscapeFactor(Pawn p)
        {
            if (!(p?.ParentHolder is Building_HoldingPlatform plat)) return 1f;
            int t = TierAt(plat.MapHeld);
            return t == 0 ? 1f : AngelUnknownModule.Instance.BreachEscape(t);
        }
    }

    [HarmonyPatch(typeof(ContainmentUtility), nameof(ContainmentUtility.InitiateEscapeMtbDays))]
    public static class Patch_DNDMAngelBreachEscape
    {
        static bool Prepare() => ModsConfig.AnomalyActive;

        static void Postfix(Pawn pawn, StringBuilder sb, ref float __result)
        {
            if (__result <= 0f) return;
            float f = AngelUnknownBreach.EscapeFactor(pawn);
            if (f <= 1f) return;
            __result /= f;
            if (sb != null) { sb.AppendLineIfNotEmpty(); sb.Append("  - " + "DNDM_AngelUnknown_BreachLabel".Translate() + ": x" + (1f / f).ToStringPercent()); }
        }
    }
}
