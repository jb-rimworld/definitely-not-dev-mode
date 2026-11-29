using System.Collections.Generic;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The highest working tier of one Angel's family on a map, cached for at most 250 ticks (stat parts and patches ask often).
    /// Used by the Angel's genes and the Angel's unknown (W6b). Key = "area.family" + map id; a new game (ticks running backwards)
    /// or <see cref="Clear"/> starts fresh.
    /// </summary>
    public static class AngelDlcbTiers
    {
        sealed class Entry { public bool set; public int tick; public int tier; }

        static readonly Dictionary<string, ThingDef[]> defs = new Dictionary<string, ThingDef[]>();
        static readonly Dictionary<(int, string), Entry> cache = new Dictionary<(int, string), Entry>();
        public const int StaleTicks = 250;

        // map ids repeat between games (usually 0): forget the old game's tiers when the next one starts
        static AngelDlcbTiers() { DNDMAngel.GameReset += Clear; }

        /// <summary>The three tier defs of a family (looked up once).</summary>
        public static ThingDef[] Defs(string area, string family)
        {
            string k = area + "." + family;
            if (!defs.TryGetValue(k, out var d) || d == null || (d[0] == null && d[1] == null && d[2] == null))
            {
                d = DNDMAngel.Tiers(area, family);
                defs[k] = d;
            }
            return d;
        }

        /// <summary>0 = no working building of the family on the map, else 1..3.</summary>
        public static int Tier(Map map, string area, string family)
        {
            if (map == null) return 0;
            int now = Find.TickManager?.TicksGame ?? 0;
            var key = (map.uniqueID, area + "." + family);
            if (!cache.TryGetValue(key, out var e)) { e = new Entry(); cache[key] = e; }
            if (!e.set || now < e.tick || now - e.tick >= StaleTicks)
            {
                e.set = true;
                e.tick = now;
                e.tier = DNDMAngel.BestTier(map, Defs(area, family));
            }
            return e.tier;
        }

        /// <summary>Forget every cached tier (tests, settings changes).</summary>
        public static void Clear() => cache.Clear();
    }
}
