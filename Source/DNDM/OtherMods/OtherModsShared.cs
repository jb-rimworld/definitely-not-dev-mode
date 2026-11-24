using System;
using System.Collections.Generic;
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
    /// minSeverity 0 / 1.5 / 2.5 gives Mk. I / II / III. Overlapping buildings never stack: the strongest one wins.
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

        /// <summary>Adds or refreshes the hediff. A hediff refreshed less than one pulse ago (by a stronger building) is only raised, never lowered.</summary>
        public static Hediff Give(Pawn p, HediffDef def, float sev)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(def, p);
                h.Severity = sev;
                p.health.AddHediff(h);
                return p.health.hediffSet.GetFirstHediffOfDef(def);
            }
            var d = h.TryGetComp<HediffComp_Disappears>();
            bool fresh = d != null && d.ticksToDisappear > d.disappearsAfterTicks - 260;
            if (sev > h.Severity || !fresh) h.Severity = sev;
            d?.ResetElapsedTicks();
            return h;
        }
    }
}
