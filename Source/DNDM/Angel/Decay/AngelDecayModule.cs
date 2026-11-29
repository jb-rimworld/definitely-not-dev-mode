using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's decay: rust, blight, sparks and animals that forget their training. Four families, three tiers each, all of them
    /// "sources" (<see cref="CompDNDMAngelSource"/>): Rust Halo (deterioration x, food rots x, buildings lose hit points),
    /// Blight Lamp (plants grow slower, crops catch blight), Spark Font (short circuits, Mk. III fires) and Wildness Whistle
    /// (animals forget training, revenge chance x on the whole map, Mk. III animals turn manhunter).
    /// </summary>
    public sealed class AngelDecayModule : DNDMAngelModule
    {
        public static AngelDecayModule Instance;
        public AngelDecayModule() { Instance = this; }
        public override string Id => "AngelDecay";
        public override int Order => 2060;

        public enum Fam { Rust = 0, Blight = 1, Spark = 2, Wildness = 3 }
        public const int FamCount = 4;
        public static readonly string[] FamName = { "Rust", "Blight", "Spark", "Wildness" };
        static readonly string[] Roman = { "I", "II", "III" };

        public const string RustFamily = "AngelDecay.Rust";
        public const string BlightFamily = "AngelDecay.Blight";
        public const string SparkFamily = "AngelDecay.Spark";
        public const string WildnessFamily = "AngelDecay.Wildness";

        public static string DefNameOf(Fam f, int tier) => "DNDM_AngelDecay_" + FamName[(int)f] + "_Mk" + Roman[tier - 1];

        // ---------------- settings (bound in tools/settings/parts/angeldecay.py) ----------------
        public bool[] on = { true, true, true, true };

        // Rust Halo
        public float[] rustRadius = { 10f, 16f, 24f };
        public float[] rustDeterioration = { 3f, 10f, 30f };
        public float[] rustRot = { 2f, 5f, 10f };
        public float rustBuildingBase = 0.5f;     // hit points per day a building in range loses at x1; times the deterioration factor
        public bool rustBuildings = true;

        // Blight Lamp
        public float[] blightRadius = { 10f, 16f, 24f };
        public float[] blightGrowth = { 0.6f, 0.3f, 0.1f };
        public float[] blightDays = { 3f, 2f, 1f };

        // Spark Font
        public float[] sparkRadius = { 10f, 14f, 20f };
        public float[] sparkDays = { 5f, 2f, 1f };
        public float sparkFireDays = 1f;          // Mk. III: days between small fires in range (0 = no fires)
        public float sparkFireFromTier = 3f;

        // Wildness Whistle
        public float[] wildRadius = { 10f, 16f, 24f };
        public float wildForgetDays = 1f;
        public float[] wildRevenge = { 2f, 5f, 10f };
        public float wildManhunterChance = 0.02f; // per animal per forgetting day
        public float wildManhunterFromTier = 3f;  // 4 = never

        readonly ThingDef[,] things = new ThingDef[FamCount, 3];
        public ThingDef GetDef(Fam f, int tier) => things[(int)f, tier - 1];

        static float Tf(float[] a, int tier) => a[Mathf.Clamp(tier, 1, 3) - 1];
        public float RustDeterioration(int tier) => Mathf.Max(1f, Tf(rustDeterioration, tier));
        public float RustRot(int tier) => Mathf.Max(1f, Tf(rustRot, tier));
        /// <summary>Hit points per day that a building in range of a Rust Halo of this tier loses.</summary>
        public float RustBuildingHp(int tier) => rustBuildings ? Mathf.Max(0f, rustBuildingBase) * RustDeterioration(tier) : 0f;
        public float BlightGrowth(int tier) => Mathf.Clamp(Tf(blightGrowth, tier), 0.01f, 1f);
        public float BlightDays(int tier) => Mathf.Max(0.05f, Tf(blightDays, tier));
        public float SparkDays(int tier) => Mathf.Max(0.05f, Tf(sparkDays, tier));
        public bool SparkFires(int tier) => sparkFireDays > 0f && tier >= Mathf.RoundToInt(sparkFireFromTier) && Mathf.RoundToInt(sparkFireFromTier) <= 3;
        public float WildRevenge(int tier) => Mathf.Max(1f, Tf(wildRevenge, tier));
        public float WildForgetDays => Mathf.Max(0.05f, wildForgetDays);
        public bool WildManhunter(int tier) => wildManhunterChance > 0f && tier >= Mathf.RoundToInt(wildManhunterFromTier) && Mathf.RoundToInt(wildManhunterFromTier) <= 3;

        // ---------------- areas ----------------
        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
                for (int f = 0; f < FamCount; f++)
                    for (int t = 0; t < 3; t++)
                        if (ReferenceEquals(things[f, t], td)) return FamName[f];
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
            for (int f = 0; f < FamCount; f++)
                for (int t = 1; t <= 3; t++)
                {
                    string n = DefNameOf((Fam)f, t);
                    var d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                    if (d == null) DNDMLog.Warn("AngelDecay: def " + n + " not found.");
                    things[f, t - 1] = d;
                }
            DNDMAuras.RadiusOf(RustFamily, t => Tf(rustRadius, t));
            DNDMAuras.RadiusOf(BlightFamily, t => Tf(blightRadius, t));
            DNDMAuras.RadiusOf(SparkFamily, t => Tf(sparkRadius, t));
            DNDMAuras.RadiusOf(WildnessFamily, t => Tf(wildRadius, t));

            // the deterioration stat gets one more part (items and buildings in range of a Rust Halo)
            var det = StatDefOf.DeteriorationRate;
            if (det != null)
            {
                if (det.parts == null) det.parts = new List<StatPart>();
                if (!det.parts.Any(p => p is StatPart_DNDMRust)) det.parts.Add(new StatPart_DNDMRust { parentStat = det });
            }
        }

        // ---------------- apply ----------------
        public override void Apply()
        {
            Instance = this;
            if (things[0, 0] == null) OnDefsLoaded();
            Clamp();
            for (int t = 1; t <= 3; t++)
            {
                string mk = " Mk. " + Roman[t - 1];
                SetRadius(Fam.Rust, t, Tf(rustRadius, t));
                SetRadius(Fam.Blight, t, Tf(blightRadius, t));
                SetRadius(Fam.Spark, t, Tf(sparkRadius, t));
                SetRadius(Fam.Wildness, t, Tf(wildRadius, t));
                Set(Fam.Rust, t, mk, "DNDM_AngelDecay_Desc_Rust".Translate(AngelUtil.RangeText(Tf(rustRadius, t)), AngelUtil.Num(RustDeterioration(t)),
                    AngelUtil.Num(RustBuildingHp(t)), AngelUtil.Num(RustRot(t))).Resolve());
                Set(Fam.Blight, t, mk, "DNDM_AngelDecay_Desc_Blight".Translate(AngelUtil.RangeText(Tf(blightRadius, t)), AngelUtil.Num(BlightGrowth(t)),
                    AngelUtil.Every(BlightDays(t))).Resolve());
                string spark = "DNDM_AngelDecay_Desc_Spark".Translate(AngelUtil.Every(SparkDays(t))).Resolve();
                if (SparkFires(t)) spark += " " + "DNDM_AngelDecay_Desc_SparkFire".Translate(AngelUtil.Num(Tf(sparkRadius, t)), AngelUtil.Every(sparkFireDays)).Resolve();
                Set(Fam.Spark, t, mk, spark);
                string wild = "DNDM_AngelDecay_Desc_Wildness".Translate(AngelUtil.RangeText(Tf(wildRadius, t)), AngelUtil.Every(WildForgetDays), AngelUtil.Num(WildRevenge(t))).Resolve();
                if (WildManhunter(t)) wild += " " + "DNDM_AngelDecay_Desc_WildnessManhunter".Translate(AngelUtil.Pct(wildManhunterChance)).Resolve();
                Set(Fam.Wildness, t, mk, wild);
            }
        }

        void SetRadius(Fam f, int tier, float r)
        {
            var d = GetDef(f, tier);
            if (d != null) d.specialDisplayRadius = r > 0f ? Mathf.Min(r, GenRadial.MaxRadialPatternRadius - 1f) : 0f;
        }

        void Clamp()
        {
            for (int i = 0; i < 3; i++)
            {
                rustRadius[i] = Mathf.Clamp(rustRadius[i], 0f, 100f);
                rustDeterioration[i] = Mathf.Clamp(rustDeterioration[i], 1f, 200f);
                rustRot[i] = Mathf.Clamp(rustRot[i], 1f, 100f);
                blightRadius[i] = Mathf.Clamp(blightRadius[i], 0f, 100f);
                blightGrowth[i] = Mathf.Clamp(blightGrowth[i], 0.01f, 1f);
                blightDays[i] = Mathf.Clamp(blightDays[i], 0.05f, 60f);
                sparkRadius[i] = Mathf.Clamp(sparkRadius[i], 2f, 60f);
                sparkDays[i] = Mathf.Clamp(sparkDays[i], 0.05f, 60f);
                wildRadius[i] = Mathf.Clamp(wildRadius[i], 0f, 100f);
                wildRevenge[i] = Mathf.Clamp(wildRevenge[i], 1f, 100f);
            }
            rustBuildingBase = Mathf.Clamp(rustBuildingBase, 0f, 50f);
            sparkFireDays = Mathf.Clamp(sparkFireDays, 0f, 60f);
            sparkFireFromTier = Mathf.Clamp(sparkFireFromTier, 1f, 4f);
            wildForgetDays = Mathf.Clamp(wildForgetDays, 0.05f, 60f);
            wildManhunterChance = Mathf.Clamp(wildManhunterChance, 0f, 1f);
            wildManhunterFromTier = Mathf.Clamp(wildManhunterFromTier, 1f, 4f);
        }

        void Set(Fam f, int tier, string mk, string desc)
        {
            var d = GetDef(f, tier);
            if (d == null) return;
            AngelUtil.SetText(d, ("DNDM_AngelDecay_Label_" + FamName[(int)f]).Translate().Resolve() + mk, desc);
        }
    }
}
