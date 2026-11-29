using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Shared helpers for the "Other mods" areas (VEF, MiscRobots, ...). Each of these areas is its own <see cref="DNDMModule"/>
    /// whose defs live in a LoadFolders folder that only loads when the other mod is active. C# never references another mod's
    /// assembly: it reaches it through defs, stat defs or guarded reflection that fails soft with ONE log line (<see cref="Once"/>).
    /// </summary>
    public static class OtherMods
    {
        /// <summary>Architect section of every "Other mods" area in the Devil's tab (after Hospitality = 10).</summary>
        public const int Section = 30;

        static readonly HashSet<string> told = new HashSet<string>();

        /// <summary>One warning per key and session, never more (reflection misses must not spam the log).</summary>
        public static void Once(string key, string message)
        {
            if (told.Add(key)) DNDMLog.Warn(message);
        }

        public static bool Active(string packageId)
        {
            try { return ModsConfig.IsActive(packageId); }
            catch (Exception) { return false; }
        }
    }

    /// <summary>
    /// Hands one hediff to pawns of the player faction around the building (radius &lt;= 0 = whole map) every 250 ticks
    /// (tickerType Rare). Severity = the building's tier (1..3, 1 for untiered things), so a hediff with stages
    /// minSeverity 0 / 1.5 / 2.5 gives Mk. I / II / III. Overlapping buildings never stack: the strongest one of the current pulse
    /// round wins (<see cref="DNDMPulseMax"/>), and the hediff drops again when that building is gone.
    /// The hediff needs HediffCompProperties_Disappears (it wears off when no building refreshes it any more).
    /// A CompFlickable on the same building switches it off.
    /// </summary>
    public class CompProperties_DNDMHediffAura : CompProperties
    {
        public HediffDef hediff;
        /// <summary>Cells; 0 or less = the whole map.</summary>
        public float radius = -1f;
        public CompProperties_DNDMHediffAura() { compClass = typeof(CompDNDMHediffAura); }
    }

    public class CompDNDMHediffAura : ThingComp
    {
        public CompProperties_DNDMHediffAura Props => (CompProperties_DNDMHediffAura)props;

        public int Tier
        {
            get
            {
                int t = parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
                return t < 1 ? 1 : (t > 3 ? 3 : t);
            }
        }

        public bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        /// <summary>Which pawns of the player faction get the hediff. Default: colonists (incl. slaves, not animals or mechs).</summary>
        protected virtual bool Wants(Pawn p) => p.IsColonist;

        /// <summary>Extra work on each pawn that got the hediff this pulse.</summary>
        protected virtual void OnPulse(Pawn p, Hediff h) { }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || Props.hediff == null || !SwitchedOn) return;
            Pulse();
        }

        readonly List<Pawn> buf = new List<Pawn>();

        void Pulse()
        {
            Map map = parent.Map;
            buf.Clear();
            buf.AddRange(map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer));
            float r = Props.radius;
            int r2 = r > 0f ? (int)(r * r) : int.MaxValue;
            IntVec3 c = parent.Position;
            float sev = Tier;
            for (int i = 0; i < buf.Count; i++)
            {
                Pawn p = buf[i];
                if (p?.health?.hediffSet == null || p.Dead) continue;
                if (r > 0f && (p.Position - c).LengthHorizontalSquared > r2) continue;
                bool wants;
                try { wants = Wants(p); } catch (Exception) { wants = false; }
                if (!wants) continue;
                Hediff h = Give(p, Props.hediff, sev);
                if (h == null) continue;
                try { OnPulse(p, h); }
                catch (Exception e) { OtherMods.Once("aura " + parent.def.defName, "Aura " + parent.def.defName + " failed on " + p + ": " + e.Message); }
            }
            buf.Clear();
        }

        /// <summary>
        /// Adds or refreshes the hediff. The severity is the strongest value any building wrote in the current or the previous pulse
        /// round (<see cref="DNDMPulseMax"/>): overlapping buildings never stack and never flicker, and when the strongest one is gone
        /// (or the pawn walks out of its reach, or a setting lowers it) the hediff drops to what still reaches the pawn within two rounds.
        /// </summary>
        public static Hediff Give(Pawn p, HediffDef def, float sev)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(def, p);
                h.Severity = sev;
                p.health.AddHediff(h);
                h = p.health.hediffSet.GetFirstHediffOfDef(def);
                if (h != null) DNDMPulseMax.Merge(h, sev, float.MinValue);
                return h;
            }
            float want = DNDMPulseMax.Merge(h, sev, h.Severity);
            if (Math.Abs(h.Severity - want) > 0.0001f) h.Severity = want;
            h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            return h;
        }
    }

    /// <summary>
    /// "Strongest building wins" for values that several buildings write to the same hediff or thought every 250 ticks. Every thing
    /// ticks rarely exactly once in each window of 250 game ticks (TickList buckets by TicksGame % 250), so the window
    /// TicksGame / 250 is one pulse round. The value is the highest one written in the current or the previous round: a weaker
    /// building that pulses before the stronger one inside a round does not lower it for a moment, and a stronger building that stopped
    /// writing (gone, switched off, out of reach, a setting lowered) no longer counts after one full round. Nothing is saved: after a
    /// load the value the thing had counts as the previous round's.
    /// </summary>
    public static class DNDMPulseMax
    {
        public const int Window = 250;

        sealed class Track { public int round; public float cur, prev; }
        static readonly ConditionalWeakTable<object, Track> table = new ConditionalWeakTable<object, Track>();

        /// <summary>
        /// One write of <paramref name="value"/> to <paramref name="key"/> (a hediff, a thought). <paramref name="existing"/>: the value it has
        /// now, used as the previous round's when nothing is known about it yet (float.MinValue for a new one). Returns the value to set.
        /// </summary>
        public static float Merge(object key, float value, float existing)
        {
            if (key == null) return value;
            int round = (Find.TickManager?.TicksGame ?? 0) / Window;
            if (!table.TryGetValue(key, out var t))
            {
                t = new Track { round = round, cur = value, prev = existing };
                table.AddOrUpdate(key, t);
            }
            else if (t.round == round) { if (value > t.cur) t.cur = value; }
            else
            {
                t.prev = t.round == round - 1 ? t.cur : float.MinValue;
                t.cur = value;
                t.round = round;
            }
            return Math.Max(t.cur, t.prev);
        }

        /// <summary>Forgets what was written to <paramref name="key"/> (tests).</summary>
        public static void Forget(object key) { if (key != null) table.Remove(key); }
    }
}
