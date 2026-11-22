using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Module "Floors": cost-free floors that can be built on any walkable ground.
    /// Mud (slows enemies), Plasteel Tile (fast, clean, pretty, fine floor), Reality-Breaking Floor (x10 speed for all),
    /// Healing, Light and Fertile floors. Speed/mud/heal numbers are read live from the settings; Beauty, Cleanliness,
    /// fertility and the descriptions are written into the defs in <see cref="Apply"/>.
    /// </summary>
    public sealed class FloorsModule : DNDMModule
    {
        public static FloorsModule Instance;

        public override string Id => "Floors";
        public override int Order => 50;

        public FloorsModule() { Instance = this; }

        // ---- settings (defaults in one place so "reset" and ExposeData agree) ----
        static readonly float[] DefaultOwnTier = { 3f, 10f, 100f };
        static readonly float[] DefaultPlasteelSpeed = { 2f, 4f, 6f };

        /// <summary>Master switch for what existing floors DO (building them is the category switch).</summary>
        public bool effectsEnabled = true;
        /// <summary>True: Mk. I/II/III use the global tier factors from the General tab; false: the three own factors below.</summary>
        public bool followGlobalTiers = true;
        public float[] ownTier = (float[])DefaultOwnTier.Clone();

        public bool mudAffectsEveryone = false;

        public float[] plasteelSpeed = (float[])DefaultPlasteelSpeed.Clone();
        public float plasteelBeautyBase = 3f;
        public float plasteelCleanBase = 0.5f;

        public float realitySpeed = 10f;
        public float realityBeauty = 1000f;
        public float realityClean = 100f;

        public float healBase = 0.25f;
        public int healInterval = 120;
        public bool healScars = false;
        public bool healIllness = true;
        public bool healAllFactions = false;

        public float fertilityBase = 1f;

        static readonly float[] DefaultPrisonSlow = { 1.5f, 2.5f, 4f };
        public float[] prisonSlow = (float[])DefaultPrisonSlow.Clone();
        public bool prisonSlowSlaves = false;
        public float prisonResistBase = 2f;    // resistance removed per day at x1 (tier factor on top)
        public float prisonWillBase = 0.05f;   // will removed per day at x1
        public float prisonCertBase = 0.01f;   // ideoligion certainty removed per day at x1 (0.01 = 1 %)
        public bool prisonHeal = true;

        void ResetDefaults()
        {
            effectsEnabled = true;
            followGlobalTiers = true;
            ownTier = (float[])DefaultOwnTier.Clone();
            mudAffectsEveryone = false;
            plasteelSpeed = (float[])DefaultPlasteelSpeed.Clone();
            plasteelBeautyBase = 3f;
            plasteelCleanBase = 0.5f;
            realitySpeed = 10f;
            realityBeauty = 1000f;
            realityClean = 100f;
            healBase = 0.25f;
            healInterval = 120;
            healScars = false;
            healIllness = true;
            healAllFactions = false;
            fertilityBase = 1f;
            prisonSlow = (float[])DefaultPrisonSlow.Clone();
            prisonSlowSlaves = false;
            prisonResistBase = 2f;
            prisonWillBase = 0.05f;
            prisonCertBase = 0.01f;
            prisonHeal = true;
        }

        public float TierFactor(int tier)
        {
            if (tier < 1 || tier > 3) return 1f;
            return followGlobalTiers && DNDMMod.Settings != null ? DNDMMod.Settings.Tier(tier) : ownTier[tier - 1];
        }

        /// <summary>Move-cost multiplier (cost = time) of a speed/mud floor: above 1 slows, below 1 speeds up. Live from the settings.</summary>
        public float MoveMultFor(FloorsInfo info)
        {
            switch (info.kind)
            {
                case DNDMFloorKind.Mud: return Mathf.Max(1f, TierFactor(info.tier));
                case DNDMFloorKind.Plasteel: return 1f / Mathf.Max(0.01f, plasteelSpeed[Mathf.Clamp(info.tier, 1, 3) - 1]);
                case DNDMFloorKind.Reality: return 1f / Mathf.Max(0.01f, realitySpeed);
                default: return 1f;
            }
        }

        /// <summary>Hit points a healing floor of this tier restores per injury and pulse. Live from the settings.</summary>
        public float HealAmountFor(int tier) => healBase * TierFactor(tier);

        public float PrisonSlowFor(int tier) => Mathf.Max(1f, prisonSlow[Mathf.Clamp(tier, 1, 3) - 1]);
        public float PrisonResistancePerDay(int tier) => Mathf.Max(0f, prisonResistBase * TierFactor(tier));
        public float PrisonWillPerDay(int tier) => Mathf.Max(0f, prisonWillBase * TierFactor(tier));
        public float PrisonCertaintyPerDay(int tier) => Mathf.Max(0f, prisonCertBase * TierFactor(tier));

        public override void ExposeData()
        {
            Scribe_Values.Look(ref effectsEnabled, "Floors_effectsEnabled", true);
            Scribe_Values.Look(ref followGlobalTiers, "Floors_followGlobalTiers", true);
            for (int i = 0; i < 3; i++)
            {
                Scribe_Values.Look(ref ownTier[i], "Floors_ownTier" + (i + 1), DefaultOwnTier[i]);
                Scribe_Values.Look(ref plasteelSpeed[i], "Floors_plasteelSpeed" + (i + 1), DefaultPlasteelSpeed[i]);
            }
            Scribe_Values.Look(ref mudAffectsEveryone, "Floors_mudAffectsEveryone", false);
            Scribe_Values.Look(ref plasteelBeautyBase, "Floors_plasteelBeautyBase", 3f);
            Scribe_Values.Look(ref plasteelCleanBase, "Floors_plasteelCleanBase", 0.5f);
            Scribe_Values.Look(ref realitySpeed, "Floors_realitySpeed", 10f);
            Scribe_Values.Look(ref realityBeauty, "Floors_realityBeauty", 1000f);
            Scribe_Values.Look(ref realityClean, "Floors_realityClean", 100f);
            Scribe_Values.Look(ref healBase, "Floors_healBase", 0.25f);
            Scribe_Values.Look(ref healInterval, "Floors_healInterval", 120);
            Scribe_Values.Look(ref healScars, "Floors_healScars", false);
            Scribe_Values.Look(ref healIllness, "Floors_healIllness", true);
            Scribe_Values.Look(ref healAllFactions, "Floors_healAllFactions", false);
            Scribe_Values.Look(ref fertilityBase, "Floors_fertilityBase", 1f);
            for (int i = 0; i < 3; i++)
                Scribe_Values.Look(ref prisonSlow[i], "Floors_prisonSlow" + (i + 1), DefaultPrisonSlow[i]);
            Scribe_Values.Look(ref prisonSlowSlaves, "Floors_prisonSlowSlaves", false);
            Scribe_Values.Look(ref prisonResistBase, "Floors_prisonResistBase", 2f);
            Scribe_Values.Look(ref prisonWillBase, "Floors_prisonWillBase", 0.05f);
            Scribe_Values.Look(ref prisonCertBase, "Floors_prisonCertBase", 0.01f);
            Scribe_Values.Look(ref prisonHeal, "Floors_prisonHeal", true);
        }

        // ---- settings UI ----
        static void Header(Listing_Standard l, string key)
        {
            l.Gap(10f);
            GameFont old = Text.Font;
            Text.Font = GameFont.Medium;
            l.Label(key.Translate());
            Text.Font = old;
            l.GapLine();
        }

        static void Snap(ref float v, float step) { v = Mathf.Round(v / step) * step; }

        /// <summary>Like <see cref="DNDMModule.Slider"/>, but also shows the optional "key_Tip" as tooltip.</summary>
        static void SliderTip(Listing_Standard l, string key, ref float value, float min, float max, string format)
        {
            string tipKey = key + "_Tip";
            string tip = tipKey.CanTranslate() ? tipKey.Translate().ToString() : null;
            l.Label(key.Translate() + ": " + value.ToString(format), -1f, tip);
            value = l.Slider(value, min, max);
        }

        // Last values ApplyDefStats ran with; lets the settings tab re-apply only when something actually changed.
        readonly float[] lastSig = new float[24];
        readonly float[] sig = new float[24];

        void ApplyDefStatsIfChanged()
        {
            sig[0] = TierFactor(1); sig[1] = TierFactor(2); sig[2] = TierFactor(3);
            sig[3] = plasteelSpeed[0]; sig[4] = plasteelSpeed[1]; sig[5] = plasteelSpeed[2];
            sig[6] = plasteelBeautyBase; sig[7] = plasteelCleanBase;
            sig[8] = realitySpeed; sig[9] = realityBeauty; sig[10] = realityClean;
            sig[11] = healBase; sig[12] = healInterval; sig[13] = healAllFactions ? 1f : 0f;
            sig[14] = fertilityBase; sig[15] = mudAffectsEveryone ? 1f : 0f;
            sig[16] = prisonSlow[0]; sig[17] = prisonSlow[1]; sig[18] = prisonSlow[2];
            sig[19] = prisonResistBase; sig[20] = prisonWillBase; sig[21] = prisonCertBase;
            sig[22] = prisonHeal ? 1f : 0f; sig[23] = prisonSlowSlaves ? 1f : 0f;
            bool changed = false;
            for (int i = 0; i < sig.Length; i++)
            {
                if (sig[i] != lastSig[i]) { changed = true; lastSig[i] = sig[i]; }
            }
            if (changed) ApplyDefStats();
        }

        public override void DrawSettings(Listing_Standard l)
        {
            Check(l, "DNDM_Floors_Effects", ref effectsEnabled);
            Check(l, "DNDM_Floors_FollowTiers", ref followGlobalTiers);
            if (!followGlobalTiers)
            {
                for (int i = 0; i < 3; i++)
                {
                    SliderTip(l, "DNDM_Floors_OwnTier" + (i + 1), ref ownTier[i], 1f, 1000f, "0");
                    Snap(ref ownTier[i], 1f);
                }
            }
            l.Label("DNDM_Floors_LiveNote".Translate());

            Header(l, "DNDM_Floors_H_Mud");
            Check(l, "DNDM_Floors_MudEveryone", ref mudAffectsEveryone);
            l.Label("DNDM_Floors_MudInfo".Translate());

            Header(l, "DNDM_Floors_H_Plasteel");
            for (int i = 0; i < 3; i++)
            {
                SliderTip(l, "DNDM_Floors_PlasteelSpeed" + (i + 1), ref plasteelSpeed[i], 1f, 100f, "0.#");
                Snap(ref plasteelSpeed[i], 0.5f);
            }
            SliderTip(l, "DNDM_Floors_PlasteelBeauty", ref plasteelBeautyBase, 0f, 30f, "0.#");
            Snap(ref plasteelBeautyBase, 0.5f);
            SliderTip(l, "DNDM_Floors_PlasteelClean", ref plasteelCleanBase, 0f, 5f, "0.##");
            Snap(ref plasteelCleanBase, 0.05f);

            Header(l, "DNDM_Floors_H_Reality");
            SliderTip(l, "DNDM_Floors_RealitySpeed", ref realitySpeed, 1f, 100f, "0.#");
            Snap(ref realitySpeed, 0.5f);
            SliderTip(l, "DNDM_Floors_RealityBeauty", ref realityBeauty, 0f, 5000f, "0");
            Snap(ref realityBeauty, 10f);
            SliderTip(l, "DNDM_Floors_RealityClean", ref realityClean, 0f, 1000f, "0");
            Snap(ref realityClean, 5f);

            Header(l, "DNDM_Floors_H_Heal");
            SliderTip(l, "DNDM_Floors_HealBase", ref healBase, 0.05f, 5f, "0.##");
            Snap(ref healBase, 0.05f);
            float interval = healInterval;
            SliderTip(l, "DNDM_Floors_HealInterval", ref interval, 15f, 600f, "0");
            healInterval = (int)(Mathf.Round(interval / 5f) * 5f);
            Check(l, "DNDM_Floors_HealScars", ref healScars);
            Check(l, "DNDM_Floors_HealIllness", ref healIllness);
            Check(l, "DNDM_Floors_HealAll", ref healAllFactions);

            Header(l, "DNDM_Floors_H_Fertile");
            SliderTip(l, "DNDM_Floors_FertileBase", ref fertilityBase, 0.1f, 5f, "0.##");
            Snap(ref fertilityBase, 0.1f);

            Header(l, "DNDM_Floors_H_Prison");
            for (int i = 0; i < 3; i++)
            {
                SliderTip(l, "DNDM_Floors_PrisonSlow" + (i + 1), ref prisonSlow[i], 1f, 20f, "0.#");
                Snap(ref prisonSlow[i], 0.5f);
            }
            Check(l, "DNDM_Floors_PrisonSlaves", ref prisonSlowSlaves);
            SliderTip(l, "DNDM_Floors_PrisonResist", ref prisonResistBase, 0f, 20f, "0.#");
            Snap(ref prisonResistBase, 0.5f);
            SliderTip(l, "DNDM_Floors_PrisonWill", ref prisonWillBase, 0f, 1f, "0.##");
            Snap(ref prisonWillBase, 0.01f);
            SliderTip(l, "DNDM_Floors_PrisonCert", ref prisonCertBase, 0f, 0.2f, "0.###");
            Snap(ref prisonCertBase, 0.005f);
            Check(l, "DNDM_Floors_PrisonHeal", ref prisonHeal);

            Header(l, "DNDM_Floors_H_Light");
            l.Label("DNDM_Floors_LightInfo".Translate());

            l.Gap(12f);
            if (l.ButtonText("DNDM_Floors_Reset".Translate())) ResetDefaults();

            // Speed / mud / heal numbers are read live by the patch and the pulse component; Beauty, Cleanliness,
            // fertility and the descriptions are rewritten right away (also while the category is switched off).
            ApplyDefStatsIfChanged();
        }

        // ---- applying ----
        public override void OnDefsLoaded()
        {
            FloorsCache.Rebuild();
            // Also when the category is switched off: floors that already stand on a map keep their numbers.
            ApplyDefStats();
        }

        public override void Apply()
        {
            ApplyDefStats();
        }

        /// <summary>Writes Beauty / Cleanliness / fertility and the live-number descriptions into the defs.</summary>
        void ApplyDefStats()
        {
            foreach (FloorsInfo info in FloorsCache.All.Values)
            {
                TerrainDef def = info.def;
                float tf = TierFactor(info.tier);
                switch (info.kind)
                {
                    case DNDMFloorKind.Plasteel:
                        SetStat(def, StatDefOf.Beauty, plasteelBeautyBase * tf);
                        SetStat(def, StatDefOf.Cleanliness, Mathf.Min(1000f, plasteelCleanBase * tf));
                        break;
                    case DNDMFloorKind.Reality:
                        SetStat(def, StatDefOf.Beauty, realityBeauty);
                        SetStat(def, StatDefOf.Cleanliness, realityClean);
                        break;
                    case DNDMFloorKind.Fertile:
                        def.fertility = Mathf.Max(0f, fertilityBase * tf);
                        break;
                }
                UpdateDescription(info);
            }
        }

        static void SetStat(TerrainDef def, StatDef stat, float value)
        {
            if (def == null || stat == null) return;
            if (def.statBases == null) def.statBases = new List<StatModifier>();
            StatModifier existing = def.statBases.Find(m => m.stat == stat);
            if (existing != null) existing.value = value;
            else def.statBases.Add(new StatModifier { stat = stat, value = value });
        }

        static string F(float v, string format = "0.##") => v.ToString(format);

        void UpdateDescription(FloorsInfo info)
        {
            TerrainDef def = info.def;
            string key = "DNDM_Floors_Desc_" + info.kind + (info.tier > 0 ? info.tier.ToString() : "");
            if (!key.CanTranslate()) return;
            switch (info.kind)
            {
                case DNDMFloorKind.Mud:
                    def.description = key.Translate(F(MoveMultFor(info), "0.#"),
                        (mudAffectsEveryone ? "DNDM_Floors_MudWho_All" : "DNDM_Floors_MudWho_Hostile").Translate()).Resolve();
                    break;
                case DNDMFloorKind.Plasteel:
                case DNDMFloorKind.Reality:
                    {
                        float speed = 1f / Mathf.Max(0.0001f, MoveMultFor(info));
                        float beauty = def.statBases?.Find(m => m.stat == StatDefOf.Beauty)?.value ?? 0f;
                        float clean = def.statBases?.Find(m => m.stat == StatDefOf.Cleanliness)?.value ?? 0f;
                        def.description = key.Translate(F(speed, "0.#"), F(beauty, "0.#"), F(clean, "0.#")).Resolve();
                        break;
                    }
                case DNDMFloorKind.Heal:
                    def.description = key.Translate(F(HealAmountFor(info.tier)), F(healInterval / 60f, "0.#"),
                        (healAllFactions ? "DNDM_Floors_HealWho_All" : "DNDM_Floors_HealWho_Friendly").Translate()).Resolve();
                    break;
                case DNDMFloorKind.Light:
                    def.description = key.Translate(F(def.glowRadius, "0.#")).Resolve();
                    break;
                case DNDMFloorKind.Fertile:
                    def.description = key.Translate(F(def.fertility * 100f, "0")).Resolve();
                    break;
                case DNDMFloorKind.Prison:
                    def.description = key.Translate(F(PrisonSlowFor(info.tier), "0.#"), F(PrisonResistancePerDay(info.tier), "0.#"),
                        F(PrisonWillPerDay(info.tier), "0.##"), (PrisonCertaintyPerDay(info.tier) * 100f).ToString("0.#"),
                        prisonHeal ? " " + "DNDM_Floors_PrisonHealsYes".Translate().Resolve() : "").Resolve();
                    break;
            }
        }
    }
}
