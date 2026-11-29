using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's threats (2.1): bigger raids, raids that bring company, threats on request and a little extra danger now and then.
    /// Five families, each Mk. I / II / III, each its own sub area (family switch) and architect entry in the Angel's tab:
    ///  - Herald: every threat's points on the map x factor (one provider of <see cref="DNDMThreatPoints"/>, the strongest Herald counts).
    ///  - Choir: every enemy raid arrives with +1 / +2 / +4 more raids of the same faction, strategy and arrival mode (Patch_AngelChoir).
    ///  - Doom Altar: a gizmo lists every threat that can fire on this map now and fires the pick with points x Angel's factor.
    ///  - Summoning Circle: a manhunter pack (or mechanoids) every 4 / 2 / 1 days.
    ///  - Trumpet: one extra threat from the storyteller's own pool every 6 / 3 / 1 days.
    /// No ticking for Herald and Choir (a cached best tier per map, ≤ 250 ticks old or invalidated by spawn, despawn and flick);
    /// Doom Altar, Summoning Circle and Trumpet tick rarely (250 ticks) and keep their timers in their comp (vanilla thing save).
    /// </summary>
    public sealed class AngelThreatsModule : DNDMAngelModule
    {
        public static AngelThreatsModule Instance;
        public AngelThreatsModule() { Instance = this; }
        public override string Id => "AngelThreats";
        public override int Order => 2010;

        public static readonly string[] Families = { "Herald", "Choir", "DoomAltar", "Summoning", "Trumpet" };
        public enum Fam { Herald = 0, Choir = 1, DoomAltar = 2, Summoning = 3, Trumpet = 4 }
        const string Prefix = "DNDM_AngelThreats_";

        // ---------------- settings (bound in tools/settings/parts/angelthreats.py) ----------------
        /// <summary>Per family: shown in the architect menu.</summary>
        public bool[] on = { true, true, true, true, true };

        /// <summary>Herald: use the own factors below instead of the Angel's tier factors (General page).</summary>
        public bool heraldOwn = false;
        /// <summary>Herald: threat points factor per tier when <see cref="heraldOwn"/> is on.</summary>
        public float[] heraldFactor = { 3f, 5f, 10f };
        /// <summary>Upper limit for threat points the Angel's side makes (written to <see cref="DNDMThreatPoints.MaxPoints"/>).</summary>
        public float maxPoints = 20000f;

        /// <summary>Choir: extra raids per enemy raid, per tier.</summary>
        public float[] choirExtra = { 1f, 2f, 4f };
        /// <summary>Choir: points of every extra raid as a share of the original raid's points.</summary>
        public float choirShare = 1f;
        /// <summary>Choir: also quest raids get company (default off: storyteller raids and the Doom Altar only).</summary>
        public bool choirQuests = false;
        /// <summary>Choir: every extra raid sends its own letter (default off: one combined line in the first letter).</summary>
        public bool choirAllLetters = false;
        /// <summary>Choir: also the raids of the Summoning Circle and the Trumpet get company (default off: their points are what arrives).</summary>
        public bool choirOwnThreats = false;

        /// <summary>Herald, per category (<see cref="AngelThreatCat"/>): does the Herald's factor count for this kind of threat? Default all on (= 2.1).</summary>
        public bool[] heraldCat = { true, true, true, true, true, true };
        /// <summary>Choir, per category: does this kind of threat bring company? Raids and manhunters on, the rest off.</summary>
        public bool[] choirCat = { true, true, false, false, false, false };
        /// <summary>Choir: most extra copies of a threat that is not a raid (manhunter pack, infestation ...).</summary>
        public int choirNonRaidMax = 2;

        /// <summary>Doom Altar: cooldown in days per tier.</summary>
        public float[] doomCooldown = { 3f, 1f, 0f };
        /// <summary>Doom Altar: days between threats in "by itself" mode (switched on per altar, off by default).</summary>
        public float doomAutoDays = 5f;

        /// <summary>Summoning Circle: days between summonings per tier.</summary>
        public float[] summonDays = { 4f, 2f, 1f };
        /// <summary>Summoning Circle: points as a share of the map's threat points per tier.</summary>
        public float[] summonPoints = { 0.5f, 1f, 2f };
        /// <summary>Summoning Circle: mechanoids instead of a manhunter pack.</summary>
        public bool summonMechs = false;

        /// <summary>Trumpet: days between fanfares per tier.</summary>
        public float[] trumpetDays = { 6f, 3f, 1f };
        /// <summary>Trumpet: the first fanfare comes this many days after building it.</summary>
        public float trumpetFirstDays = 1f;
        /// <summary>Trumpet: chance that a fanfare is a big threat (else a small one).</summary>
        public float trumpetBigChance = 0.4f;

        // ---------------- defs ----------------
        readonly ThingDef[][] defs = new ThingDef[Families.Length][];
        public ThingDef[] Defs(Fam f) => defs[(int)f] ?? (defs[(int)f] = DNDMAngel.Tiers(Id, Families[(int)f]));

        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int f = 0; f < Families.Length; f++)
            {
                defs[f] = DNDMAngel.Tiers(Id, Families[f]);
                for (int t = 0; t < 3; t++)
                    if (defs[f][t] == null) DNDMLog.Warn("AngelThreats: def " + Prefix + Families[f] + "_Mk" + KitRoman(t + 1) + " not found.");
            }
            DNDMThreatPoints.Provide("AngelThreats.Herald", HeraldFactorFor);
            DNDMThreatPoints.MaxPoints = Mathf.Max(100f, maxPoints);
        }

        public override void Apply()
        {
            Instance = this;
            Clamp();
            DNDMThreatPoints.MaxPoints = maxPoints;
            AngelThreatsCache.Invalidate();
        }

        void Clamp()
        {
            maxPoints = Mathf.Clamp(maxPoints, 500f, 100000f);
            choirShare = Mathf.Clamp(choirShare, 0.1f, 2f);
            choirNonRaidMax = Mathf.Clamp(choirNonRaidMax, 1, 10);
            doomAutoDays = Mathf.Clamp(doomAutoDays, 0.25f, 60f);
            trumpetFirstDays = Mathf.Clamp(trumpetFirstDays, 0f, 30f);
            trumpetBigChance = Mathf.Clamp01(trumpetBigChance);
            for (int i = 0; i < 3; i++)
            {
                heraldFactor[i] = Mathf.Clamp(heraldFactor[i], 1f, 100f);
                choirExtra[i] = Mathf.Clamp(Mathf.Round(choirExtra[i]), 0f, 10f);
                doomCooldown[i] = Mathf.Clamp(doomCooldown[i], 0f, 30f);
                summonDays[i] = Mathf.Clamp(summonDays[i], 0.1f, 30f);
                summonPoints[i] = Mathf.Clamp(summonPoints[i], 0.1f, 10f);
                trumpetDays[i] = Mathf.Clamp(trumpetDays[i], 0.1f, 30f);
            }
        }

        static string KitRoman(int t) => t == 1 ? "I" : t == 2 ? "II" : "III";
        static int Idx(int tier) => Mathf.Clamp(tier, 1, 3) - 1;

        // ---------------- areas ----------------
        /// <summary>"Herald" for DNDM_AngelThreats_Herald_MkII, null for foreign defs.</summary>
        public static string FamilyOf(Def d)
        {
            string n = d?.defName;
            if (n == null || !n.StartsWith(Prefix)) return null;
            n = n.Substring(Prefix.Length);
            int mk = n.IndexOf("_Mk", StringComparison.Ordinal);
            return mk < 0 ? n : n.Substring(0, mk);
        }

        public override string SubAreaOf(Def d) => FamilyOf(d);

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(Families, sub);
            return i < 0 || on[i];
        }

        // ---------------- derived values ----------------
        public float HeraldFactor(int tier) => heraldOwn ? heraldFactor[Idx(tier)] : DNDMAngel.Tier(tier);
        public int ChoirExtra(int tier) => Mathf.RoundToInt(choirExtra[Idx(tier)]);
        /// <summary>Extra copies for a threat of this category (raids: the tier's number; others: at most <see cref="choirNonRaidMax"/>).</summary>
        public int ChoirExtra(int tier, AngelThreatCat cat) => cat == AngelThreatCat.Raid ? ChoirExtra(tier) : Mathf.Min(ChoirExtra(tier), choirNonRaidMax);
        /// <summary>"Raids, Manhunters" for the inspect strings: the categories switched on.</summary>
        public string CatList(bool[] on)
        {
            var l = new List<string>();
            for (int i = 0; i < on.Length; i++) if (on[i]) l.Add(("DNDM_AngelThreats_Cat_" + ((AngelThreatCat)i)).Translate().Resolve());
            return l.Count == 0 ? "DNDM_AngelThreats_CatNone".Translate().Resolve() : string.Join(", ", l);
        }
        public bool HeraldCounts(AngelThreatCat cat) => heraldCat[(int)cat];
        public bool ChoirCounts(AngelThreatCat cat) => choirCat[(int)cat];
        public int DoomCooldownTicks(int tier) => Mathf.RoundToInt(doomCooldown[Idx(tier)] * GenDate.TicksPerDay);
        public int DoomAutoTicks => Mathf.Max(GenTicks.TickRareInterval, Mathf.RoundToInt(doomAutoDays * GenDate.TicksPerDay));
        public int SummonTicks(int tier) => Mathf.Max(GenTicks.TickRareInterval, Mathf.RoundToInt(summonDays[Idx(tier)] * GenDate.TicksPerDay));
        public float SummonShare(int tier) => summonPoints[Idx(tier)];
        public int TrumpetTicks(int tier) => Mathf.Max(GenTicks.TickRareInterval, Mathf.RoundToInt(trumpetDays[Idx(tier)] * GenDate.TicksPerDay));
        public int TrumpetFirstTicks => Mathf.RoundToInt(trumpetFirstDays * GenDate.TicksPerDay);

        /// <summary>The Herald's threat points factor for a map (1 without a working Herald). Provider of DNDMThreatPoints.</summary>
        public float HeraldFactorFor(Map map)
        {
            int mask = AngelThreatsCache.Tiers(map, Fam.Herald);
            float f = 1f;
            for (int t = 1; t <= 3; t++)
                if ((mask & (1 << t)) != 0) f = Mathf.Max(f, HeraldFactor(t));   // the strongest herald counts (own factors need not grow with the tier)
            return f;
        }

        /// <summary>
        /// Points the Angel's side asks for (Doom Altar, Choir extras, Summoning): <paramref name="raw"/> clamped to the Angel's cap, but never
        /// below <paramref name="floor"/> (what the game would have used anyway).
        /// </summary>
        public static float Capped(float raw, float floor)
        {
            float cap = Mathf.Max(floor, DNDMThreatPoints.MaxPoints);
            return Mathf.Min(raw, cap);
        }

        /// <summary>Time text "2 days" / "5 hours" for inspect strings.</summary>
        public static string Period(int ticks) => Mathf.Max(0, ticks).ToStringTicksToPeriod(allowSeconds: false);
    }

    /// <summary>The kinds of threat the Herald and the Choir tell apart (settings: which ones count).</summary>
    public enum AngelThreatCat { Raid = 0, Manhunter = 1, Infestation = 2, MechCluster = 3, Anomaly = 4, Other = 5 }

    /// <summary>
    /// The best working tier of a family per map (Herald, Choir), refreshed at most every 250 ticks or right after one of the
    /// Angel's threat buildings spawned, despawned or was flicked (<see cref="Invalidate"/>). Nothing is saved.
    /// </summary>
    public static class AngelThreatsCache
    {
        static readonly Dictionary<Map, (int tick, int version, int[] masks)> cache = new Dictionary<Map, (int, int, int[])>();
        static int version;

        // the maps of a game that was left must not stay in the cache
        static AngelThreatsCache() { DNDMAngel.GameReset += Clear; }

        public static void Invalidate() { version++; }

        /// <summary>Forgets every map (a new game or a load).</summary>
        public static void Clear() { cache.Clear(); version++; }

        /// <summary>Bit t (1..3) set = a working building of that tier of the family stands on the map.</summary>
        public static int Tiers(Map map, AngelThreatsModule.Fam fam)
        {
            var m = AngelThreatsModule.Instance;
            if (map == null || m == null || !m.Available) return 0;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (!cache.TryGetValue(map, out var e) || e.version != version || now - e.tick >= GenTicks.TickRareInterval || now < e.tick)
            {
                var masks = new int[AngelThreatsModule.Families.Length];
                for (int f = 0; f < masks.Length; f++)
                    foreach (var t in DNDMAngel.Working(map, m.Defs((AngelThreatsModule.Fam)f)))
                    {
                        int tier = Mathf.Clamp(t.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1, 1, 3);
                        masks[f] |= 1 << tier;
                    }
                if (cache.Count > 32) cache.Clear();
                e = (now, version, masks);
                cache[map] = e;
            }
            return e.masks[(int)fam];
        }

        /// <summary>The highest working tier of the family on the map (0 = none).</summary>
        public static int Best(Map map, AngelThreatsModule.Fam fam)
        {
            int mask = Tiers(map, fam);
            return (mask & 8) != 0 ? 3 : (mask & 4) != 0 ? 2 : (mask & 2) != 0 ? 1 : 0;
        }
    }
}
