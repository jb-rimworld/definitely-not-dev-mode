using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's Tithe Box: at midnight a share of the silver lying on the map vanishes "to a good cause". The strongest working box on a map
    /// decides the share, the oldest one collects (so several boxes never tithe twice), and at least the "keep" share (default 10 %) stays.
    /// </summary>
    public class CompProperties_DNDMTithe : CompProperties
    {
        public CompProperties_DNDMTithe() { compClass = typeof(CompDNDMTithe); }
    }

    public class CompDNDMTithe : ThingComp
    {
        int lastDay = -1;

        int Tier => Mathf.Max(1, AngelHomeModule.TierOf(parent.def));
        /// <summary>Spawned, the area works and the off switch is on.</summary>
        public bool Working => AngelHomeModule.Instance != null && DNDMAngel.On(parent);

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastDay, "titheLastDay", -1);
        }

        /// <summary>The local day of the last tithe (tests).</summary>
        public int LastDay => lastDay;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            // a new box waits for the next midnight: one built during the midnight hour does not take its share at once
            if (!respawningAfterLoad && lastDay == -1 && parent.Map != null) lastDay = DayKey(parent.Map);
        }

        /// <summary>A number that changes once per local day on this map.</summary>
        public static int DayKey(Map map) => GenLocalDate.Year(map) * 1000 + GenLocalDate.DayOfYear(map);

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || AngelHomeModule.Instance == null || !parent.Map.IsPlayerHome) return;
            if (GenLocalDate.HourInteger(parent.Map) != 0) return;
            int key = DayKey(parent.Map);
            if (lastDay == key) return;
            // the day counts as done even for a box that is switched off (or stopped) at midnight: switching it on later in the
            // midnight hour does not take a share the working boxes may already have taken
            lastDay = key;
            if (!Working) return;
            // only the oldest working box of the map collects, with the strongest tier among them
            Thing oldest = null;
            int tier = 0;
            foreach (Thing t in DNDMAngel.Working(parent.Map, Defs()))
            {
                tier = Mathf.Max(tier, AngelHomeModule.TierOf(t.def));
                if (oldest == null || t.thingIDNumber < oldest.thingIDNumber) oldest = t;
            }
            if (oldest != parent) return;
            try { Collect(parent.Map, tier); }
            catch (Exception e) { OtherMods.Once("angeltithe", "Tithe Box failed: " + e.Message); }
        }

        static IEnumerable<ThingDef> Defs()
        {
            var m = AngelHomeModule.Instance;
            for (int t = 1; t <= 3; t++) yield return m.GetDef(AngelHomeModule.Tithe, t);
        }

        /// <summary>Takes the share now (also used by tests). Returns the number of silver and gold taken, and tells the player.</summary>
        public static int Collect(Map map, int tier)
        {
            var m = AngelHomeModule.Instance;
            if (m == null || map == null) return 0;
            float share = Mathf.Min(AngelHomeModule.At(m.tithePercent, tier), 1f - m.titheKeep);
            if (share <= 0f) return 0;
            int silver = Take(map, ThingDefOf.Silver, share);
            int gold = m.titheGold ? Take(map, ThingDefOf.Gold, share) : 0;
            if (silver + gold > 0)
            {
                string what = silver > 0 && gold > 0
                    ? silver + " " + ThingDefOf.Silver.label + ", " + gold + " " + ThingDefOf.Gold.label
                    : silver > 0 ? silver + " " + ThingDefOf.Silver.label : gold + " " + ThingDefOf.Gold.label;
                Messages.Message(AngelHomeModule.Fmt("DNDM_AngelHome_TitheMessage", what), MessageTypeDefOf.NegativeEvent, false);
            }
            return silver + gold;
        }

        /// <summary>Removes floor(share x total) of the spawned stacks of a def on the map, largest stacks first.</summary>
        static int Take(Map map, ThingDef def, float share)
        {
            List<Thing> list = map.listerThings.ThingsOfDef(def);
            if (list == null || list.Count == 0) return 0;
            var stacks = list.Where(t => t.Spawned && t.stackCount > 0).OrderByDescending(t => t.stackCount).ToList();
            long total = 0;
            foreach (var t in stacks) total += t.stackCount;
            int want = (int)Math.Floor(total * (double)share);
            int taken = 0;
            foreach (var t in stacks)
            {
                if (want <= 0) break;
                int n = Math.Min(want, t.stackCount);
                Thing part = t.SplitOff(n);
                taken += n;
                want -= n;
                part.Destroy();
            }
            return taken;
        }

        public override string CompInspectStringExtra()
        {
            var m = AngelHomeModule.Instance;
            if (m == null) return null;
            string s = AngelHomeModule.Fmt(m.titheGold ? "DNDM_AngelHome_Inspect_TitheGold" : "DNDM_AngelHome_Inspect_Tithe", DNDMText.Dec(AngelHomeModule.At(m.tithePercent, Tier) * 100f, "0.#") + " %");
            return s + DNDMAngel.OffSuffix(parent);
        }
    }
}
