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
    /// Angel's mind (2.1): colonists who are sadder, slower to learn, sleepless, always hungry, closer to breaking and quick to quarrel.
    /// Six families (Mk. I / II / III), all built on <see cref="CompProperties_DNDMAngelAura"/>: every 250 ticks the building hands a hediff
    /// or a mood memory to the colonists in reach, the stage is the tier, the strongest building wins and nothing stacks.
    ///  - Sermon: mood memory (-6 / -15 / -40), Dimwit: learning speed, consciousness, optional skill decay (Harmony on SkillRecord.Interval),
    ///    Insomnia: rest falls faster (+ wake-ups in the aura pulse), Glutton: hunger rate, Breaking point: mental break threshold,
    ///    Gossip: social fight chance (hediff) + insults and "heard gossip" opinion memories (aura pulse).
    /// The numbers live in the settings; <see cref="Apply"/> writes them into the hediff stages, thought stages and the texts.
    /// No per-building ticking beyond the shared rare tick; nothing is saved by this mod (vanilla hediffs and memories only).
    /// </summary>
    public sealed class AngelMindModule : DNDMAngelModule
    {
        public static AngelMindModule Instance;
        public AngelMindModule() { Instance = this; }
        public override string Id => "AngelMind";
        public override int Order => 2030;

        public enum Fam { Sermon = 0, Dimwit = 1, Insomnia = 2, Glutton = 3, BreakingPoint = 4, Gossip = 5 }
        public const int FamCount = 6;
        public static readonly string[] FamName = { "Sermon", "Dimwit", "Insomnia", "Glutton", "BreakingPoint", "Gossip" };
        static readonly string[] Roman = { "I", "II", "III" };

        /// <summary>defNames must not end with a digit, hence Mk + roman numeral.</summary>
        public static string DefNameOf(Fam f, int tier) => "DNDM_AngelMind_" + FamName[(int)f] + "_Mk" + Roman[tier - 1];
        /// <summary>The aura family key of <see cref="DNDMAuras"/> (also the CompProperties_DNDMAngelAura.family in XML).</summary>
        public static string FamilyKey(Fam f) => "AngelMind." + FamName[(int)f];

        // ---------------- settings (bound in tools/settings/parts/angelmind.py) ----------------
        public bool[] on = { true, true, true, true, true, true };

        // Sermon Speaker: radius per tier (0 = whole map), mood penalty (positive number)
        public float[] sermonRadius = { 10f, 16f, 0f };
        public float[] sermonMood = { 6f, 15f, 40f };

        // Dimwit Field
        public float[] dimwitRadius = { 8f, 14f, 0f };
        public float[] dimwitLearn = { 0.5f, 0.25f, 0.1f };
        public float[] dimwitConsc = { 0.05f, 0.15f, 0.30f };
        public bool dimwitDecay = false;
        public float[] dimwitDecayFactor = { 2f, 5f, 10f };

        // Insomnia Chime
        public float[] insomniaRadius = { 10f, 16f, 0f };
        public float[] insomniaRest = { 1.5f, 2.5f, 4f };
        public float[] insomniaWakeHours = { 0f, 12f, 4f };

        // Glutton Bell
        public float[] gluttonRadius = { 10f, 16f, 0f };
        public float[] gluttonRate = { 1.5f, 2.5f, 4f };

        // Breaking Point Shrine
        public float[] breakRadius = { 8f, 14f, 0f };
        public float[] breakOffset = { 0.05f, 0.12f, 0.25f };

        // Gossip Bench
        public float[] gossipRadius = { 8f, 12f, 18f };
        public float[] gossipHours = { 8f, 4f, 2f };
        public float[] gossipFight = { 3f, 10f, 30f };
        public float[] gossipOpinion = { 5f, 10f, 20f };

        readonly ThingDef[,] defs = new ThingDef[FamCount, 3];
        public HediffDef DimwitHediff, InsomniaHediff, GluttonHediff, BreakHediff, GossipHediff;
        public ThoughtDef SermonThought, GossipThought;
        bool resolved;
        bool pulseRegistered;

        public ThingDef GetDef(Fam f, int tier) => tier >= 1 && tier <= 3 ? defs[(int)f, tier - 1] : null;

        /// <summary>Reach of a family at a tier in cells (0 or less = the whole map).</summary>
        public float RadiusOf(Fam f, int tier)
        {
            int i = Mathf.Clamp(tier, 1, 3) - 1;
            switch (f)
            {
                case Fam.Sermon: return sermonRadius[i];
                case Fam.Dimwit: return dimwitRadius[i];
                case Fam.Insomnia: return insomniaRadius[i];
                case Fam.Glutton: return gluttonRadius[i];
                case Fam.BreakingPoint: return breakRadius[i];
                default: return gossipRadius[i];
            }
        }

        // ---------------- def handling ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            Resolve();
        }

        void Resolve()
        {
            if (resolved) return;
            for (int f = 0; f < FamCount; f++)
                for (int t = 1; t <= 3; t++)
                {
                    string n = DefNameOf((Fam)f, t);
                    ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                    if (d == null) DNDMLog.Warn("AngelMind: def " + n + " not found.");
                    defs[f, t - 1] = d;
                }
            DimwitHediff = Hed("DNDM_AngelMind_DimwitHediff");
            InsomniaHediff = Hed("DNDM_AngelMind_InsomniaHediff");
            GluttonHediff = Hed("DNDM_AngelMind_GluttonHediff");
            BreakHediff = Hed("DNDM_AngelMind_BreakingPointHediff");
            GossipHediff = Hed("DNDM_AngelMind_GossipHediff");
            SermonThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("DNDM_AngelMind_SermonThought");
            GossipThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("DNDM_AngelMind_HeardGossip");
            if (SermonThought == null || GossipThought == null) DNDMLog.Warn("AngelMind: thoughts not found.");
            resolved = true;

            if (!pulseRegistered)
            {
                pulseRegistered = true;
                foreach (Fam f in Enum.GetValues(typeof(Fam)))
                {
                    Fam fam = f;
                    DNDMAuras.RadiusOf(FamilyKey(fam), tier => Instance != null ? Instance.RadiusOf(fam, tier) : 0f);
                }
                DNDMAuras.OnPulse(FamilyKey(Fam.Insomnia), AngelMindRuntime.InsomniaPulse);
                DNDMAuras.OnPulse(FamilyKey(Fam.Gossip), AngelMindRuntime.GossipPulse);
            }
        }

        static HediffDef Hed(string n)
        {
            var d = DefDatabase<HediffDef>.GetNamedSilentFail(n);
            if (d == null) DNDMLog.Warn("AngelMind: hediff " + n + " not found.");
            return d;
        }

        public override void Apply()
        {
            Instance = this;
            Resolve();
            Clamp();

            // radius ring while placing / selecting (0 = whole map: no ring)
            for (int f = 0; f < FamCount; f++)
                for (int t = 1; t <= 3; t++)
                {
                    var d = defs[f, t - 1];
                    if (d != null) d.specialDisplayRadius = Mathf.Max(0f, RadiusOf((Fam)f, t));
                }

            // mood and opinion offsets live in the thought stages
            if (SermonThought != null)
                for (int i = 0; i < SermonThought.stages.Count && i < 3; i++) SermonThought.stages[i].baseMoodEffect = -sermonMood[i];
            if (GossipThought != null)
                for (int i = 0; i < GossipThought.stages.Count && i < 3; i++) GossipThought.stages[i].baseOpinionOffset = -gossipOpinion[i];

            // hediff stages: stage i belongs to tier i + 1 (severity = tier)
            for (int i = 0; i < 3; i++)
            {
                SetFactor(Stage(DimwitHediff, i)?.statFactors, StatDefOf.GlobalLearningFactor, dimwitLearn[i]);
                var cap = Stage(DimwitHediff, i)?.capMods?.FirstOrDefault(c => c.capacity == PawnCapacityDefOf.Consciousness);
                if (cap != null) cap.offset = -dimwitConsc[i];
                SetFactor(Stage(InsomniaHediff, i)?.statFactors, StatDefOf.RestFallRateFactor, insomniaRest[i]);
                var gl = Stage(GluttonHediff, i);
                if (gl != null) gl.hungerRateFactor = gluttonRate[i];
                SetFactor(Stage(BreakHediff, i)?.statOffsets, StatDefOf.MentalBreakThreshold, breakOffset[i]);
                var gs = Stage(GossipHediff, i);
                if (gs != null) gs.socialFightChanceFactor = gossipFight[i];
            }
            StatDefOf.GlobalLearningFactor?.Worker?.TryClearCache();
            StatDefOf.RestFallRateFactor?.Worker?.TryClearCache();
            StatDefOf.MentalBreakThreshold?.Worker?.TryClearCache();

            UpdateTexts();
        }

        static HediffStage Stage(HediffDef h, int i) => h?.stages != null && i < h.stages.Count ? h.stages[i] : null;

        static void SetFactor(List<StatModifier> list, StatDef stat, float v)
        {
            var m = list?.FirstOrDefault(x => x.stat == stat);
            if (m != null) m.value = v;
        }

        void Clamp()
        {
            for (int i = 0; i < 3; i++)
            {
                sermonRadius[i] = Mathf.Clamp(sermonRadius[i], 0f, 60f);
                dimwitRadius[i] = Mathf.Clamp(dimwitRadius[i], 0f, 60f);
                insomniaRadius[i] = Mathf.Clamp(insomniaRadius[i], 0f, 60f);
                gluttonRadius[i] = Mathf.Clamp(gluttonRadius[i], 0f, 60f);
                breakRadius[i] = Mathf.Clamp(breakRadius[i], 0f, 60f);
                gossipRadius[i] = Mathf.Clamp(gossipRadius[i], 0f, 60f);
                sermonMood[i] = Mathf.Clamp(sermonMood[i], 0f, 100f);
                dimwitLearn[i] = Mathf.Clamp(dimwitLearn[i], 0.01f, 1f);
                dimwitConsc[i] = Mathf.Clamp(dimwitConsc[i], 0f, 0.9f);
                dimwitDecayFactor[i] = Mathf.Clamp(dimwitDecayFactor[i], 1f, 20f);
                insomniaRest[i] = Mathf.Clamp(insomniaRest[i], 1f, 10f);
                insomniaWakeHours[i] = Mathf.Clamp(insomniaWakeHours[i], 0f, 48f);
                gluttonRate[i] = Mathf.Clamp(gluttonRate[i], 1f, 10f);
                breakOffset[i] = Mathf.Clamp(breakOffset[i], 0f, 0.5f);
                gossipHours[i] = Mathf.Clamp(gossipHours[i], 0.5f, 48f);
                gossipFight[i] = Mathf.Clamp(gossipFight[i], 1f, 100f);
                gossipOpinion[i] = Mathf.Clamp(gossipOpinion[i], 0f, 100f);
            }
        }

        // ---------------- areas (read by DNDMAreas / PlaceWorker_DNDMGate; no def or category is changed) ----------------
        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
                for (int f = 0; f < FamCount; f++)
                    for (int t = 0; t < 3; t++)
                        if (ReferenceEquals(defs[f, t], td)) return FamName[f];
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(FamName, sub);
            return i < 0 || on[i];
        }

        // ---------------- texts ----------------
        string Where(Fam f, int tier)
        {
            float r = RadiusOf(f, tier);
            return r > 0f ? "DNDM_AngelMind_Where_Cells".Translate(DNDMText.Dec(r, "0.#")).Resolve() : "DNDM_AngelMind_Where_Map".Translate().Resolve();
        }

        static string N(float v) => DNDMText.Dec(v, "0.##");
        static string Pct(float v) => DNDMText.Dec(v * 100f, "0.#");

        string Describe(Fam f, int t)
        {
            int i = t - 1;
            string w = Where(f, t);
            switch (f)
            {
                case Fam.Sermon: return "DNDM_AngelMind_Desc_Sermon".Translate(w, N(sermonMood[i])).Resolve();
                case Fam.Dimwit:
                    return "DNDM_AngelMind_Desc_Dimwit".Translate(w, N(dimwitLearn[i]), Pct(dimwitConsc[i])).Resolve()
                           + (dimwitDecay ? "DNDM_AngelMind_Desc_DimwitDecay".Translate(N(dimwitDecayFactor[i])).Resolve() : "");
                case Fam.Insomnia:
                    return "DNDM_AngelMind_Desc_Insomnia".Translate(w, N(insomniaRest[i])).Resolve()
                           + (insomniaWakeHours[i] > 0f ? "DNDM_AngelMind_Desc_InsomniaWake".Translate(N(insomniaWakeHours[i])).Resolve() : "");
                case Fam.Glutton: return "DNDM_AngelMind_Desc_Glutton".Translate(w, N(gluttonRate[i])).Resolve();
                case Fam.BreakingPoint: return "DNDM_AngelMind_Desc_BreakingPoint".Translate(w, Pct(breakOffset[i])).Resolve();
                default: return "DNDM_AngelMind_Desc_Gossip".Translate(w, N(gossipHours[i]), N(gossipFight[i]), N(gossipOpinion[i])).Resolve();
            }
        }

        void UpdateTexts()
        {
            for (int f = 0; f < FamCount; f++)
                for (int t = 1; t <= 3; t++)
                    SetText(defs[f, t - 1], "DNDM_AngelMind_Label_" + FamName[f], " Mk. " + Roman[t - 1], Describe((Fam)f, t));
        }

        // ThingDef caches its detailed description (info card) in a private field; Def caches LabelCap. Both must be reset or a
        // changed setting keeps showing the old numbers until restart.
        static AccessTools.FieldRef<ThingDef, string> descCache;
        static bool descCacheTried;

        static void ClearTextCaches(ThingDef d)
        {
            if (d == null) return;
            d.ClearCachedData();
            if (!descCacheTried)
            {
                descCacheTried = true;
                try
                {
                    if (AccessTools.Field(typeof(ThingDef), "descriptionDetailedCached") != null)
                        descCache = AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached");
                }
                catch (Exception e) { DNDMLog.Warn("AngelMind: description cache not found (" + e.Message + "); info cards update after a restart."); }
            }
            if (descCache != null) descCache(d) = null;
        }

        static void SetText(ThingDef d, string labelKey, string mk, string desc)
        {
            if (d == null) return;
            if (labelKey.CanTranslate()) d.label = labelKey.Translate().Resolve() + mk;
            d.description = desc;
            // implied defs copy the label when they are generated at load, so keep them in step
            if (d.blueprintDef != null) d.blueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.installBlueprintDef != null) d.installBlueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.frameDef != null) d.frameDef.label = d.label + "FrameLabelExtra".Translate();
            ClearTextCaches(d);
            ClearTextCaches(d.blueprintDef);
            ClearTextCaches(d.installBlueprintDef);
            ClearTextCaches(d.frameDef);
        }
    }
}
