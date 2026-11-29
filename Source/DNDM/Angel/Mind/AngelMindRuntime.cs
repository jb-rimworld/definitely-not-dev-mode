using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Runtime of Angel's mind that the generic aura cannot do alone: wake-ups (Insomnia Chime), insults and "heard gossip" (Gossip Bench).
    /// Both run as <see cref="DNDMAuras.OnPulse"/> hooks, i.e. once per colonist in reach on every rare tick (250 ticks) of a building.
    /// </summary>
    public static class AngelMindRuntime
    {
        /// <summary>Chance that an event with this mean interval (in hours) happens during one 250-tick pulse.</summary>
        public static float PulseChance(float meanHours) => meanHours <= 0f ? 0f : Mathf.Min(1f, 250f / (meanHours * 2500f));

        /// <summary>Insomnia Chime Mk. II and up: a sleeping colonist in reach is woken now and then (sleepers only, never the sick in bed).</summary>
        public static void InsomniaPulse(Pawn p, int tier, Thing src)
        {
            var m = AngelMindModule.Instance;
            if (m == null || !p.Spawned || p.Dead || p.Downed || p.Deathresting) return;
            float hours = m.insomniaWakeHours[Mathf.Clamp(tier, 1, 3) - 1];
            if (hours <= 0f) return;
            if (p.Awake() || p.CurJobDef != JobDefOf.LayDown) return;
            if (!Rand.Chance(PulseChance(hours))) return;
            RestUtility.WakeUp(p);
            p.needs?.mood?.thoughts?.memories?.TryGainMemory(ThoughtDefOf.SleepDisturbed);
        }

        /// <summary>Gossip Bench: now and then this colonist insults a neighbour (the vanilla insult, so social fights can follow) and the listener loses opinion of them.</summary>
        public static void GossipPulse(Pawn p, int tier, Thing src)
        {
            var m = AngelMindModule.Instance;
            if (m == null || m.GossipThought == null || !p.Spawned || p.Dead || p.Downed || p.InMentalState || !p.RaceProps.Humanlike) return;
            int ti = Mathf.Clamp(tier, 1, 3) - 1;
            if (!Rand.Chance(PulseChance(m.gossipHours[ti]))) return;
            float r = m.gossipRadius[ti];
            float r2 = r > 0f ? r * r : float.MaxValue;
            Pawn q = null;
            int seen = 0;
            foreach (var c in p.Map.mapPawns.FreeColonistsSpawned)
            {
                if (c == p || c.Dead || c.Downed) continue;
                if ((c.Position - p.Position).LengthHorizontalSquared > 144) continue;                 // within 12 cells of the gossiper
                if (r > 0f && (c.Position - src.Position).LengthHorizontalSquared > r2) continue;   // and inside the bench's reach
                if (p.interactions == null || !p.interactions.CanInteractNowWith(c, InteractionDefOf.Insult)) continue;
                seen++;
                if (Rand.Range(0, seen) == 0) q = c;                                                 // reservoir pick
            }
            if (q == null) return;
            if (!p.interactions.TryInteractWith(q, InteractionDefOf.Insult)) return;
            var mem = q.needs?.mood?.thoughts?.memories;
            if (mem == null) return;
            var th = ThoughtMaker.MakeThought(m.GossipThought, ti);
            mem.TryGainMemory(th, p);
        }
    }

    /// <summary>Dimwit Field, optional setting: the vanilla skill decay (SkillRecord.Interval, from level 10 up) runs several times per interval for pawns under the field.</summary>
    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Interval))]
    static class Patch_AngelMindSkillDecay
    {
        static readonly AccessTools.FieldRef<SkillRecord, Pawn> pawnRef = AccessTools.FieldRefAccess<SkillRecord, Pawn>("pawn");
        [ThreadStatic] static bool inside;

        static void Postfix(SkillRecord __instance)
        {
            if (inside) return;
            var m = AngelMindModule.Instance;
            if (m == null || !m.dimwitDecay || m.DimwitHediff == null) return;
            Pawn p = pawnRef(__instance);
            var h = p?.health?.hediffSet?.GetFirstHediffOfDef(m.DimwitHediff);
            if (h == null) return;
            int extra = Mathf.RoundToInt(m.dimwitDecayFactor[Mathf.Clamp(h.CurStageIndex, 0, 2)]) - 1;
            if (extra <= 0) return;
            inside = true;
            try { for (int i = 0; i < extra; i++) __instance.Interval(); }
            finally { inside = false; }
        }
    }
}
