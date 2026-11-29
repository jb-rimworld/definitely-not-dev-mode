using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's body: colonists who are fragile, clumsy and sickly, and floors that hurt. Four families, three tiers each:
    /// Fragility Field (damage taken x, healing x), Clumsy Totem (work speed, manipulation, crafted quality), Plague Censer
    /// (immunity gain x, a disease every few days) and Stubbing Stones (terrain: a bruised toe per step).
    /// The first three are auras: a hediff on every colonist in range (stage = tier, strongest wins, wears off 600 ticks after
    /// the last building stopped refreshing it); the numbers of the stages come from the settings (Apply). Everything stops
    /// when the building is gone, switched off, or its area / family is off.
    /// </summary>
    public sealed class AngelBodyModule : DNDMAngelModule
    {
        public static AngelBodyModule Instance;
        public AngelBodyModule() { Instance = this; }
        public override string Id => "AngelBody";
        public override int Order => 2040;

        public enum Fam { Fragility = 0, Clumsy = 1, Plague = 2, StubbingStone = 3 }
        public const int FamCount = 4;
        public static readonly string[] FamName = { "Fragility", "Clumsy", "Plague", "StubbingStone" };
        static readonly string[] Roman = { "I", "II", "III" };

        public const string FragilityFamily = "AngelBody.Fragility";
        public const string ClumsyFamily = "AngelBody.Clumsy";
        public const string PlagueFamily = "AngelBody.Plague";

        public static string DefNameOf(Fam f, int tier) => "DNDM_AngelBody_" + FamName[(int)f] + "_Mk" + Roman[tier - 1];

        // ---------------- settings (bound in tools/settings/parts/angelbody.py) ----------------
        public bool[] on = { true, true, true, true };

        // Fragility Field: damage taken, healing speed, reach
        public float[] fragDamage = { 1.5f, 2.5f, 5f };
        public float[] fragHealing = { 0.5f, 0.25f, 0.1f };
        public float[] fragRadius = { 10f, 16f, 0f };

        // Clumsy Totem: work speed, manipulation lost, quality levels lost, reach
        public float[] clumsyWork = { 0.75f, 0.5f, 0.25f };
        public float[] clumsyManip = { 0.10f, 0.20f, 0.35f };
        public float[] clumsyQuality = { 1f, 2f, 3f };
        public float[] clumsyRadius = { 10f, 16f, 0f };

        // Plague Censer: immunity gain speed, days between diseases, reach, first tier with the deadly ones
        public float[] plagueImmunity = { 0.7f, 0.5f, 0.25f };
        public float[] plagueDays = { 5f, 3f, 1f };
        public float[] plagueRadius = { 10f, 16f, 0f };
        public float plagueDeadlyFromTier = 3f;

        // Stubbing Stones: damage and chance per tile entered
        public float[] stubDamage = { 0.5f, 1f, 2f };
        public float[] stubChance = { 0.05f, 0.10f, 0.25f };

        readonly ThingDef[,] things = new ThingDef[3, 3];   // fragility, clumsy, plague
        readonly TerrainDef[] stones = new TerrainDef[3];
        public HediffDef fragilityHediff, clumsyHediff, plagueHediff;
        readonly List<(HediffDef def, bool deadly)> diseases = new List<(HediffDef, bool)>();
        readonly Dictionary<HediffDef, List<BodyPartDef>> diseaseParts = new Dictionary<HediffDef, List<BodyPartDef>>();

        public ThingDef GetDef(Fam f, int tier) => (int)f < 3 ? things[(int)f, tier - 1] : null;
        public TerrainDef Stone(int tier) => stones[tier - 1];
        public IReadOnlyList<(HediffDef def, bool deadly)> Diseases => diseases;

        static float Tf(float[] a, int tier) => a[Mathf.Clamp(tier, 1, 3) - 1];
        public float FragDamage(int tier) => Mathf.Max(1f, Tf(fragDamage, tier));
        public float FragHealing(int tier) => Mathf.Clamp(Tf(fragHealing, tier), 0.01f, 1f);
        public float ClumsyWork(int tier) => Mathf.Clamp(Tf(clumsyWork, tier), 0.05f, 1f);
        public float ClumsyManipLoss(int tier) => Mathf.Clamp(Tf(clumsyManip, tier), 0f, 0.95f);
        public int ClumsyQuality(int tier) => Mathf.Clamp(Mathf.RoundToInt(Tf(clumsyQuality, tier)), 0, 6);
        public float PlagueImmunity(int tier) => Mathf.Clamp(Tf(plagueImmunity, tier), 0.01f, 1f);
        public float PlagueDays(int tier) => Mathf.Max(0.05f, Tf(plagueDays, tier));
        public bool PlagueDeadly(int tier) => tier >= Mathf.RoundToInt(plagueDeadlyFromTier) && Mathf.RoundToInt(plagueDeadlyFromTier) <= 3;
        public float StubDamage(int tier) => Mathf.Max(0.1f, Tf(stubDamage, tier));
        public float StubChance(int tier) => Mathf.Clamp01(Tf(stubChance, tier));

        // ---------------- areas (read by DNDMAreas / PlaceWorker_DNDMGate; no def or category is changed) ----------------
        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
            {
                for (int f = 0; f < 3; f++)
                    for (int t = 0; t < 3; t++)
                        if (ReferenceEquals(things[f, t], td)) return FamName[f];
            }
            else if (d is TerrainDef tr)
            {
                for (int t = 0; t < 3; t++) if (ReferenceEquals(stones[t], tr)) return FamName[3];
            }
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(FamName, sub);
            return i < 0 || on[i];
        }

        // ---------------- defs ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int f = 0; f < 3; f++)
                for (int t = 1; t <= 3; t++)
                {
                    string n = DefNameOf((Fam)f, t);
                    var d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                    if (d == null) DNDMLog.Warn("AngelBody: def " + n + " not found.");
                    things[f, t - 1] = d;
                }
            for (int t = 1; t <= 3; t++)
            {
                string n = DefNameOf(Fam.StubbingStone, t);
                var d = DefDatabase<TerrainDef>.GetNamedSilentFail(n);
                if (d == null) DNDMLog.Warn("AngelBody: terrain " + n + " not found.");
                stones[t - 1] = d;
            }
            fragilityHediff = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_AngelBody_Fragility");
            clumsyHediff = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_AngelBody_Clumsy");
            plagueHediff = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_AngelBody_PlagueImmunity");
            if (fragilityHediff == null || clumsyHediff == null || plagueHediff == null) DNDMLog.Warn("AngelBody: an aura hediff is missing.");

            DNDMAuras.RadiusOf(FragilityFamily, t => Tf(fragRadius, t));
            DNDMAuras.RadiusOf(ClumsyFamily, t => Tf(clumsyRadius, t));
            DNDMAuras.RadiusOf(PlagueFamily, t => Tf(plagueRadius, t));

            // every disease the storyteller can hand out (incident defs name them), read-only: nothing of ours is an incident
            diseases.Clear();
            diseaseParts.Clear();
            foreach (var inc in DefDatabase<IncidentDef>.AllDefs)
            {
                var h = inc.diseaseIncident;
                if (h == null || diseases.Any(x => x.def == h)) continue;
                bool deadly = h.defName == "Plague" || h.defName == "Malaria";
                diseases.Add((h, deadly));
                diseaseParts[h] = inc.diseasePartsToAffect;
            }
            if (diseases.Count == 0) DNDMLog.Warn("AngelBody: no disease incidents found, the Plague Censer only slows immunity.");
        }

        /// <summary>The diseases a Plague Censer of this tier may hand out (the deadly ones only from the set tier).</summary>
        public List<HediffDef> DiseasePool(int tier)
        {
            var l = new List<HediffDef>();
            foreach (var (def, deadly) in diseases) if (!deadly || PlagueDeadly(tier)) l.Add(def);
            return l;
        }

        public List<BodyPartDef> PartsOf(HediffDef d) => diseaseParts.TryGetValue(d, out var l) ? l : null;

        // ---------------- apply ----------------
        public override void Apply()
        {
            Instance = this;
            if (things[0, 0] == null && stones[0] == null) OnDefsLoaded();
            Clamp();

            for (int i = 0; i < 3; i++)
            {
                if (fragilityHediff?.stages != null && i < fragilityHediff.stages.Count)
                {
                    AngelUtil.SetFactor(fragilityHediff.stages[i], StatDefOf.IncomingDamageFactor, FragDamage(i + 1));
                    AngelUtil.SetFactor(fragilityHediff.stages[i], StatDefOf.InjuryHealingFactor, FragHealing(i + 1));
                }
                if (clumsyHediff?.stages != null && i < clumsyHediff.stages.Count)
                {
                    AngelUtil.SetFactor(clumsyHediff.stages[i], StatDefOf.WorkSpeedGlobal, ClumsyWork(i + 1));
                    AngelUtil.SetPostFactor(clumsyHediff.stages[i], PawnCapacityDefOf.Manipulation, 1f - ClumsyManipLoss(i + 1));
                }
                if (plagueHediff?.stages != null && i < plagueHediff.stages.Count)
                    AngelUtil.SetFactor(plagueHediff.stages[i], StatDefOf.ImmunityGainSpeed, PlagueImmunity(i + 1));

                for (int f = 0; f < 3; f++)
                {
                    var d = things[f, i];
                    if (d == null) continue;
                    float rr = Tf(f == 0 ? fragRadius : f == 1 ? clumsyRadius : plagueRadius, i + 1);
                    d.specialDisplayRadius = rr > 0f ? Mathf.Min(rr, GenRadial.MaxRadialPatternRadius - 1f) : 0f;
                }
            }
            UpdateTexts();
            RefreshPawns();
        }

        void Clamp()
        {
            for (int i = 0; i < 3; i++)
            {
                fragDamage[i] = Mathf.Clamp(fragDamage[i], 1f, 20f);
                fragHealing[i] = Mathf.Clamp(fragHealing[i], 0.01f, 1f);
                fragRadius[i] = Mathf.Clamp(fragRadius[i], 0f, 100f);
                clumsyWork[i] = Mathf.Clamp(clumsyWork[i], 0.05f, 1f);
                clumsyManip[i] = Mathf.Clamp(clumsyManip[i], 0f, 0.95f);
                clumsyQuality[i] = Mathf.Clamp(clumsyQuality[i], 0f, 6f);
                clumsyRadius[i] = Mathf.Clamp(clumsyRadius[i], 0f, 100f);
                plagueImmunity[i] = Mathf.Clamp(plagueImmunity[i], 0.01f, 1f);
                plagueDays[i] = Mathf.Clamp(plagueDays[i], 0.05f, 60f);
                plagueRadius[i] = Mathf.Clamp(plagueRadius[i], 0f, 100f);
                stubDamage[i] = Mathf.Clamp(stubDamage[i], 0.1f, 20f);
                stubChance[i] = Mathf.Clamp(stubChance[i], 0f, 1f);
            }
            plagueDeadlyFromTier = Mathf.Clamp(plagueDeadlyFromTier, 1f, 4f);
        }

        /// <summary>Colonists that already wear one of our hediffs feel new numbers at once.</summary>
        void RefreshPawns()
        {
            if (Current.ProgramState != ProgramState.Playing || Find.Maps == null) return;
            foreach (var map in Find.Maps)
                foreach (var p in map.mapPawns.AllPawnsSpawned)
                {
                    var hs = p.health?.hediffSet;
                    if (hs == null) continue;
                    if ((fragilityHediff != null && hs.HasHediff(fragilityHediff)) || (clumsyHediff != null && hs.HasHediff(clumsyHediff)) || (plagueHediff != null && hs.HasHediff(plagueHediff)))
                    {
                        p.health.capacities?.Notify_CapacityLevelsDirty();
                        p.health.summaryHealth?.Notify_HealthChanged();
                    }
                }
        }

        void UpdateTexts()
        {
            for (int t = 1; t <= 3; t++)
            {
                string mk = " Mk. " + Roman[t - 1];
                var fr = Tf(fragRadius, t);
                Set(Fam.Fragility, t, mk, "DNDM_AngelBody_Desc_Fragility".Translate(AngelUtil.RangeText(fr), AngelUtil.Num(FragDamage(t)), AngelUtil.Num(FragHealing(t))).Resolve());
                Set(Fam.Clumsy, t, mk, "DNDM_AngelBody_Desc_Clumsy".Translate(AngelUtil.RangeText(Tf(clumsyRadius, t)), AngelUtil.Num(ClumsyWork(t)),
                    AngelUtil.Pct(ClumsyManipLoss(t)), ClumsyQuality(t).ToString()).Resolve());
                Set(Fam.Plague, t, mk, "DNDM_AngelBody_Desc_Plague".Translate(AngelUtil.RangeText(Tf(plagueRadius, t)), AngelUtil.Num(PlagueImmunity(t)), AngelUtil.Every(PlagueDays(t)),
                    (PlagueDeadly(t) ? "DNDM_AngelBody_PlagueDeadly" : "DNDM_AngelBody_PlagueMild").Translate().Resolve()).Resolve());
                var s = stones[t - 1];
                if (s != null)
                    AngelUtil.SetText(s, "DNDM_AngelBody_Label_StubbingStone".Translate().Resolve() + mk,
                        "DNDM_AngelBody_Desc_StubbingStone".Translate(AngelUtil.Num(StubDamage(t)), AngelUtil.Pct(StubChance(t))).Resolve());
            }
        }

        void Set(Fam f, int tier, string mk, string desc)
        {
            var d = GetDef(f, tier);
            if (d == null) return;
            AngelUtil.SetText(d, ("DNDM_AngelBody_Label_" + FamName[(int)f]).Translate().Resolve() + mk, desc);
        }
    }
}
