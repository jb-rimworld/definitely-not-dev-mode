using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's sky: map conditions and weather that never end, map temperature, lightning. Four families, three tiers each:
    /// Weather Altar (keeps 1 / 2 / 3 picked conditions), Storm Bell (forces a weather, lightning x2 / x5 near your buildings at Mk. II / III),
    /// Thermal Seal (outdoor temperature −10 / −25 / −50 °C or +10 / +20 / +40 °C), Lightning Rod (home-area strikes every 2 / 1 / 0.25 h
    /// in rain). Conditions run through <see cref="DNDMConditionKeeper"/>, weather and temperature through the patches in SkyPatches.cs.
    /// </summary>
    public sealed class AngelSkyModule : DNDMAngelModule
    {
        public static AngelSkyModule Instance;
        public AngelSkyModule() { Instance = this; }
        public override string Id => "AngelSky";
        public override int Order => 2020;

        public enum Fam { WeatherAltar = 0, StormBell = 1, ThermalSeal = 2, LightningRod = 3 }
        public static readonly string[] FamName = { "WeatherAltar", "StormBell", "ThermalSeal", "LightningRod" };
        static readonly string[] Roman = { "I", "II", "III" };

        /// <summary>What a new Weather Altar keeps before the player picks (slot 1 at Mk. I, slots 1-2 at Mk. II, all three at Mk. III).</summary>
        public static readonly string[] DefaultPicks = { "ColdSnap", "Eclipse", "ToxicFallout" };

        // ---------------- settings (tools/settings/parts/angelsky.py) ----------------
        public bool[] on = { true, true, true, true };
        public int[] altarSlots = { 1, 2, 3 };
        public bool altarFlashstormHome = true;
        public float[] bellLightning = { 1f, 2f, 5f };
        public float bellRadius = 10f;
        public float[] sealCold = { 10f, 25f, 50f };
        public float[] sealHot = { 10f, 20f, 40f };
        public float[] rodHours = { 2f, 1f, 0.25f };
        public float rodSpareTier = 1f;   // 0..3 (whole numbers)

        readonly ThingDef[][] defs = new ThingDef[4][];

        public ThingDef[] Defs(Fam f) => defs[(int)f] ?? (defs[(int)f] = DNDMAngel.Tiers(Id, FamName[(int)f]));

        static int Ix(int tier) => Mathf.Clamp(tier, 1, 3) - 1;
        public int Slots(int tier) => Mathf.Clamp(altarSlots[Ix(tier)], 1, 5);
        public float BellLightning(int tier) => Mathf.Clamp(bellLightning[Ix(tier)], 1f, 50f);
        public float SealCold(int tier) => Mathf.Clamp(sealCold[Ix(tier)], 0f, 150f);
        public float SealHot(int tier) => Mathf.Clamp(sealHot[Ix(tier)], 0f, 150f);
        public float RodHours(int tier) => Mathf.Clamp(rodHours[Ix(tier)], 0.05f, 48f);

        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int f = 0; f < FamName.Length; f++)
            {
                defs[f] = DNDMAngel.Tiers(Id, FamName[f]);
                for (int t = 0; t < 3; t++) if (defs[f][t] == null) DNDMLog.Warn("AngelSky: def DNDM_AngelSky_" + FamName[f] + "_Mk" + Roman[t] + " not found.");
            }
        }

        public override void Apply()
        {
            Instance = this;
            for (int t = 1; t <= 3; t++)
            {
                string mk = Roman[t - 1];
                DNDMSkyText.SetDesc(Defs(Fam.WeatherAltar)[t - 1], "DNDM_AngelSky_Desc_WeatherAltar".Translate(Slots(t)));
                DNDMSkyText.SetDesc(Defs(Fam.StormBell)[t - 1], BellLightning(t) > 1f
                    ? "DNDM_AngelSky_Desc_StormBellLightning".Translate(DNDMText.Dec(BellLightning(t), "0.#"))
                    : "DNDM_AngelSky_Desc_StormBell".Translate());
                DNDMSkyText.SetDesc(Defs(Fam.ThermalSeal)[t - 1], "DNDM_AngelSky_Desc_ThermalSeal".Translate(DNDMText.Dec(SealCold(t), "0.#"), DNDMText.Dec(SealHot(t), "0.#")));
                DNDMSkyText.SetDesc(Defs(Fam.LightningRod)[t - 1], (t <= Mathf.RoundToInt(rodSpareTier) ? "DNDM_AngelSky_Desc_LightningRodSpare" : "DNDM_AngelSky_Desc_LightningRod")
                    .Translate(DNDMText.Dec(RodHours(t), "0.##")));
            }
            if (Current.ProgramState == ProgramState.Playing && Find.Maps != null) foreach (var m in Find.Maps) DNDMSkyMaps.Dirty(m);
        }

        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
                for (int f = 0; f < FamName.Length; f++)
                    if (Defs((Fam)f).Contains(td)) return FamName[f];
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(FamName, sub);
            return i < 0 || on[i];
        }
    }

    /// <summary>Description updates of the sky buildings (the info card caches its text; the blueprint and frame copy the label).</summary>
    public static class DNDMSkyText
    {
        static HarmonyLib.AccessTools.FieldRef<ThingDef, string> descCache;
        static bool tried;

        public static void SetDesc(ThingDef d, TaggedString text)
        {
            if (d == null) return;
            d.description = text.Resolve();
            d.ClearCachedData();
            if (!tried)
            {
                tried = true;
                try
                {
                    if (HarmonyLib.AccessTools.Field(typeof(ThingDef), "descriptionDetailedCached") != null)
                        descCache = HarmonyLib.AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached");
                }
                catch (Exception) { }
            }
            if (descCache != null) descCache(d) = null;
        }
    }
}
