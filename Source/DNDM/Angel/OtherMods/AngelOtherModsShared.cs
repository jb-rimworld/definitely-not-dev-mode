using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Shared by the Angel's areas for other mods (Dubs Bad Hygiene, Vanilla Psycasts Expanded, Combat Extended): which tier of a family
    /// works on a map right now (strongest wins, switch-off rule and the building's own switch included), cached for 60 ticks and
    /// dropped as soon as a building of the family spawns or despawns. Stat rules and patches ask <see cref="TierOn"/> many times a
    /// second, so the map is scanned at most once a second per family.
    /// </summary>
    public static class AngelModSources
    {
        struct Entry { public int tick, tier; }
        static readonly Dictionary<(int map, string fam), Entry> cache = new Dictionary<(int, string), Entry>();
        static readonly Dictionary<string, ThingDef[]> defs = new Dictionary<string, ThingDef[]>();
        static readonly Dictionary<string, Func<int, string>> inspect = new Dictionary<string, Func<int, string>>();

        const int Ttl = 60;

        // map ids repeat between games (usually 0) and a new game's ticks start low again: forget the old game's tiers
        static AngelModSources() { DNDMAngel.GameReset += Reset; }

        /// <summary>The highest working tier (1..3) of "DNDM_&lt;area&gt;_&lt;family&gt;_MkI/II/III" on the map, 0 = none.</summary>
        public static int TierOn(Map map, string area, string family)
        {
            if (map == null) return 0;
            string fam = area + "." + family;
            int now = Find.TickManager?.TicksGame ?? 0;
            var key = (map.uniqueID, fam);
            if (cache.TryGetValue(key, out var e) && now >= e.tick && now - e.tick < Ttl) return e.tier;
            if (!defs.TryGetValue(fam, out var ds)) defs[fam] = ds = DNDMAngel.Tiers(area, family);
            int tier = DNDMAngel.BestTier(map, ds);
            cache[key] = new Entry { tick = now, tier = tier };
            return tier;
        }

        /// <summary>Forgets what is known about this map (a building came or went).</summary>
        public static void Dirty(Map map)
        {
            if (map == null) return;
            foreach (var k in cache.Keys.Where(k => k.map == map.uniqueID).ToList()) cache.Remove(k);
        }

        /// <summary>Forgets everything (settings changed, a game was loaded).</summary>
        public static void Reset() => cache.Clear();

        /// <summary>A value per tier (1..3) from a three-element settings array.</summary>
        public static float At(float[] a, int tier) => a == null || a.Length == 0 ? 1f : a[Mathf.Clamp(tier, 1, a.Length) - 1];

        /// <summary>What the inspect pane says about a family at a tier (the family registers its text, with its current numbers).</summary>
        public static void InspectText(string area, string family, Func<int, string> text) { inspect[area + "." + family] = text; }

        internal static string InspectOf(string area, string family, int tier)
            => inspect.TryGetValue(area + "." + family, out var f) ? f(tier) : null;

        /// <summary>
        /// Rule for <see cref="DNDMStatRules"/>: colonists on a map where the family works get <paramref name="factor"/>(tier) on the stat.
        /// <paramref name="labelKey"/> is the Keyed text that names the rule in the stat explanation.
        /// </summary>
        public static void StatRule(StatDef stat, string key, string area, string family, string labelKey, Func<int, float> factor, Func<bool> enabled = null)
        {
            if (stat == null) return;
            DNDMStatRules.Add(stat, key, (StatRequest req, out float f, out float o) =>
            {
                f = 1f; o = 0f;
                if (!(req.Thing is Pawn p) || !p.IsColonist) return false;
                if (enabled != null && !enabled()) return false;
                int t = TierOn(p.MapHeld, area, family);
                if (t <= 0) return false;
                f = factor(t);
                return Mathf.Abs(f - 1f) > 0.0001f && f > 0f;
            }, () => labelKey.Translate().Resolve());
        }
    }

    /// <summary>
    /// The building comp of a stat- or patch-based Angel's family of an other-mod area: it only tells <see cref="AngelModSources"/> when the
    /// family appears or goes, shows what the building does right now, and (subclasses) can do a pulse. Whether it works at all is
    /// <see cref="DNDMAreas.DefWorks"/> plus its switch.
    /// </summary>
    public class CompProperties_DNDMAngelModSource : CompProperties
    {
        public string area;
        public string family;
        public CompProperties_DNDMAngelModSource() { compClass = typeof(CompDNDMAngelModSource); }
    }

    public class CompDNDMAngelModSource : ThingComp
    {
        public CompProperties_DNDMAngelModSource Props => (CompProperties_DNDMAngelModSource)props;

        public int Tier
        {
            get
            {
                int t = parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
                return t < 1 ? 1 : (t > 3 ? 3 : t);
            }
        }

        public bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            AngelModSources.Dirty(parent.Map);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            AngelModSources.Dirty(map);
        }

        public override string CompInspectStringExtra()
        {
            if (!DNDMAreas.DefWorks(parent.def)) return "DNDM_AngelAreaOffStopped".Translate().Resolve();
            if (!SwitchedOn) return "DNDM_AngelSource_Off".Translate().Resolve();
            return AngelModSources.InspectOf(Props.area, Props.family, Tier);
        }
    }
}
