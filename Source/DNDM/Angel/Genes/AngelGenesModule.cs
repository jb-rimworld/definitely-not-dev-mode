using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's genes (Biotech): the game the way the geneticists meant it. Three families, each Mk. I-III:
    /// Mutation Chamber (bad genes as xenogenes on request), Smog Stack (pollution around it, vanilla pollution system),
    /// Bandwidth Leech (mechanitors lose bandwidth, colony mechs work slower). Defs in Areas/AngelGenes.
    /// </summary>
    public sealed class AngelGenesModule : DNDMAngelModule
    {
        public static AngelGenesModule Instance;
        public AngelGenesModule() { Instance = this; }
        public override string Id => "AngelGenes";
        public override int Order => 2130;
        public override bool Available => ModsConfig.BiotechActive;

        public static readonly string[] Families = { "Mutation", "Smog", "Leech" };
        public const string Prefix = "DNDM_AngelGenes_";

        // ---------------- settings (tools/settings/parts/angelgenes.py) ----------------
        public bool[] on = { true, true, true };
        /// <summary>Mutation Chamber: bad genes per use, Mk. I / II / III.</summary>
        public int[] mutationGenes = { 1, 2, 4 };
        /// <summary>Bad genes of other mods count too (off: only Biotech/DLC genes).</summary>
        public bool mutationModGenes = true;
        /// <summary>Prisoners and slaves can be picked too.</summary>
        public bool mutationPrisoners = true;
        /// <summary>The mutated pawn gets the "Angelically improved" memory.</summary>
        public bool mutationMood = true;
        /// <summary>Smog Stack: polluted cells a day, Mk. I / II / III.</summary>
        public float[] smogCellsPerDay = { 3f, 8f, 20f };
        /// <summary>Bandwidth Leech: bandwidth taken from every mechanitor of yours, Mk. I / II / III.</summary>
        public float[] leechBandwidth = { 2f, 5f, 10f };
        /// <summary>Bandwidth Leech: work speed factor of your mechs.</summary>
        public float[] leechWorkFactor = { 0.8f, 0.6f, 0.4f };
        /// <summary>The leech only takes spare bandwidth: mechs already under control stay controlled.</summary>
        public bool leechKeepUsed = true;

        ThoughtDef mutatedThought;
        public ThoughtDef MutatedThought => mutatedThought ?? (mutatedThought = DefDatabase<ThoughtDef>.GetNamedSilentFail(Prefix + "Mutated"));

        public static string FamilyOf(Def d)
        {
            string n = d?.defName;
            if (n == null || !n.StartsWith(Prefix, StringComparison.Ordinal)) return null;
            n = n.Substring(Prefix.Length);
            int mk = n.IndexOf("_Mk", StringComparison.Ordinal);
            return mk < 0 ? n : n.Substring(0, mk);
        }

        public override string SubAreaOf(Def d) => d is ThingDef ? FamilyOf(d) : null;

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(Families, sub);
            return i < 0 || on[i];
        }

        /// <summary>Highest working tier of a family on the map (0 = none), cached ≤ 250 ticks.</summary>
        public static int TierOn(Map map, string family) => AngelDlcbTiers.Tier(map, "AngelGenes", family);

        static int Idx(int tier) => Mathf.Clamp(tier, 1, 3) - 1;
        public int GenesPerUse(int tier) => Mathf.Clamp(mutationGenes[Idx(tier)], 1, 20);
        public float SmogPerDay(int tier) => Mathf.Clamp(smogCellsPerDay[Idx(tier)], 0f, 100000f);
        public int LeechTake(int tier) => Mathf.RoundToInt(Mathf.Clamp(leechBandwidth[Idx(tier)], 0f, 1000f));
        public float LeechWork(int tier) => Mathf.Clamp(leechWorkFactor[Idx(tier)], 0.01f, 1f);

        public override void OnDefsLoaded()
        {
            Instance = this;
            foreach (var f in Families)
            {
                var d = AngelDlcbTiers.Defs(Id, f);
                if (d.Any(x => x == null)) DNDMLog.Warn("AngelGenes: a tier of " + f + " is missing.");
            }
            if (MutatedThought == null) DNDMLog.Warn("AngelGenes: thought " + Prefix + "Mutated not found.");
            AngelGenesLeech.Install();
        }

        public override void Apply()
        {
            Instance = this;
            for (int i = 0; i < 3; i++)
            {
                mutationGenes[i] = Mathf.Clamp(mutationGenes[i], 1, 20);
                smogCellsPerDay[i] = Mathf.Clamp(smogCellsPerDay[i], 0f, 100000f);
                leechBandwidth[i] = Mathf.Clamp(leechBandwidth[i], 0f, 1000f);
                leechWorkFactor[i] = Mathf.Clamp(leechWorkFactor[i], 0.01f, 1f);
            }
            AngelGenesMutation.ResetPool();
            AngelDlcbTiers.Clear();
            StatDefOf.MechBandwidth?.Worker?.TryClearCache();
            StatDefOf.WorkSpeedGlobal?.Worker?.TryClearCache();
        }
    }
}
