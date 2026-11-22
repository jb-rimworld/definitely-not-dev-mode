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
    /// "Extras": six Devil's gadgets that complement the main list, each in three tiers (Mk. I / II / III):
    /// Infinite Shelf, Research Bank, Growth Lamp, Mood Aura, Healing Station, Instant Door.
    /// No power, no fuel, no cost. Every object can be switched off on its own (it then disappears from the
    /// architect menu; buildings that already stand keep working).
    ///
    /// Design notes (performance first):
    ///  - Shelf and door are plain def values (maxItemsInCell, door speed factors): zero runtime cost.
    ///  - Research bank is a research bench with a big ResearchSpeedFactor; two tiny Harmony patches let it count as
    ///    any bench / facility (see ExtrasPatches.cs).
    ///  - Growth lamp, mood aura and healing station have NO per-building ticking. One MapComponent walks the few
    ///    buildings of each kind every 250 ticks (different phase per kind) and de-duplicates overlaps
    ///    (strongest source wins, nothing stacks twice).
    /// </summary>
    public sealed class ExtrasModule : DNDMModule
    {
        public static ExtrasModule Instance;

        public enum Fam { Shelf = 0, Bank = 1, Lamp = 2, Aura = 3, Station = 4, Door = 5 }
        public const int FamCount = 6;
        static readonly string[] FamName = { "InfiniteShelf", "ResearchBank", "GrowthLamp", "MoodAura", "HealingStation", "InstantDoor" };
        static readonly string[] Roman = { "I", "II", "III" };
        public const string ThoughtName = "DNDM_Extras_MoodAuraThought";

        /// <summary>defNames must not end with a digit (ThingDef config error), hence Mk + roman numeral.</summary>
        public static string DefNameOf(Fam f, int tier) => "DNDM_Extras_" + FamName[(int)f] + "_Mk" + Roman[tier - 1];

        public override string Id => "Extras";
        public override int Order => 900;

        // ---------------- settings ----------------
        public bool[] on = { true, true, true, true, true, true };

        // Infinite shelf
        public float shelfBase = 3f;     // item stacks per cell at factor x1 (vanilla shelf: 3)
        public float shelfMax = 300f;    // hard cap per cell (performance valve)

        // Research bank
        public float bankBase = 1f;      // ResearchSpeedFactor at x1 (vanilla hi-tech bench: 1.0)
        public bool bankAnyProject = true;

        // Growth lamp
        public float[] lampRadius = { 5f, 8f, 12f };
        public bool lampNight = true;
        public bool lampCropsOnly = false;

        // Mood aura
        public float[] auraRadius = { 6f, 10f, 16f };
        public float auraBase = 1.5f;    // mood points at factor x1 (capped at 100)
        public bool auraGuests = true;

        // Healing station
        public float[] healRadius = { 4f, 7f, 12f };
        public float healBase = 10f;           // wound HP healed per day at x1
        public float healDiseaseBase = 0.5f;   // illness severity removed per day at x1
        public float healScarsFromTier = 2f;   // 1..3 = from Mk. N on, 4 = never
        public bool healAnimals = true;
        public bool healGuests = true;

        // Instant door
        public float doorBaseTicks = 45f;      // opening time at x1 (vanilla: 45)
        public float doorCloseFactor = 0.5f;   // multiplies the 110 tick "stays open" time
        public float doorHpBase = 400f;        // max hit points at x1, before the material factor (vanilla door: 160)

        readonly ThingDef[,] defs = new ThingDef[FamCount, 3];
        ThoughtDef thought;
        public ThoughtDef AuraThought => thought;

        public ExtrasModule() { Instance = this; }

        // ---------------- derived values ----------------
        static float T(int tier)
        {
            var s = DNDMMod.Settings;
            if (s != null) return s.Tier(tier);
            return tier == 1 ? 3f : tier == 2 ? 10f : 100f;
        }

        public ThingDef GetDef(Fam f, int tier) => defs[(int)f, tier - 1];

        public int ShelfCapacity(int tier) => Mathf.Clamp(Mathf.RoundToInt(shelfBase * T(tier)), 1, Mathf.Max(1, Mathf.RoundToInt(shelfMax)));
        public float BankFactor(int tier) => Mathf.Max(0.25f, bankBase * T(tier));
        public float LampFactor(int tier) => Mathf.Max(1f, T(tier));
        public float AuraMood(int tier) => Mathf.Clamp(Mathf.Round(auraBase * T(tier) * 2f) / 2f, 0f, 100f);
        public float HealHpPerDay(int tier) => Mathf.Max(0f, healBase * T(tier));
        public float HealDiseasePerDay(int tier) => Mathf.Max(0f, healDiseaseBase * T(tier));
        public bool HealScars(int tier) => tier >= Mathf.RoundToInt(healScarsFromTier) && Mathf.RoundToInt(healScarsFromTier) <= 3;
        public int DoorOpenTicks(int tier) => Mathf.Max(1, Mathf.RoundToInt(doorBaseTicks / T(tier)));
        public int DoorCloseTicks() => Mathf.Max(1, Mathf.FloorToInt(110f * doorCloseFactor));
        public float DoorHp(int tier) => Mathf.Clamp(Mathf.Round(doorHpBase * T(tier)), 1f, 10000000f);

        /// <summary>1..3 when <paramref name="d"/> is one of the instant doors, else 0. Three reference compares.</summary>
        public int DoorTierOf(ThingDef d)
        {
            if (d == null) return 0;
            for (int t = 0; t < 3; t++)
                if (ReferenceEquals(defs[(int)Fam.Door, t], d)) return t + 1;
            return 0;
        }

        // ---------------- save ----------------
        public override void ExposeData()
        {
            for (int i = 0; i < FamCount; i++)
                Scribe_Values.Look(ref on[i], "Extras_on_" + FamName[i], true);
            Scribe_Values.Look(ref shelfBase, "Extras_shelfBase", 3f);
            Scribe_Values.Look(ref shelfMax, "Extras_shelfMax", 300f);
            Scribe_Values.Look(ref bankBase, "Extras_bankBase", 1f);
            Scribe_Values.Look(ref bankAnyProject, "Extras_bankAnyProject", true);
            Scribe_Values.Look(ref lampNight, "Extras_lampNight", true);
            Scribe_Values.Look(ref lampCropsOnly, "Extras_lampCropsOnly", false);
            Scribe_Values.Look(ref auraBase, "Extras_auraBase", 1.5f);
            Scribe_Values.Look(ref auraGuests, "Extras_auraGuests", true);
            Scribe_Values.Look(ref healBase, "Extras_healBase", 10f);
            Scribe_Values.Look(ref healDiseaseBase, "Extras_healDiseaseBase", 0.5f);
            Scribe_Values.Look(ref healScarsFromTier, "Extras_healScarsFromTier", 2f);
            Scribe_Values.Look(ref healAnimals, "Extras_healAnimals", true);
            Scribe_Values.Look(ref healGuests, "Extras_healGuests", true);
            Scribe_Values.Look(ref doorBaseTicks, "Extras_doorBaseTicks", 45f);
            Scribe_Values.Look(ref doorCloseFactor, "Extras_doorCloseFactor", 0.5f);
            Scribe_Values.Look(ref doorHpBase, "Extras_doorHpBase", 400f);
            for (int i = 0; i < 3; i++)
            {
                Scribe_Values.Look(ref lampRadius[i], "Extras_lampRadius" + Roman[i], new[] { 5f, 8f, 12f }[i]);
                Scribe_Values.Look(ref auraRadius[i], "Extras_auraRadius" + Roman[i], new[] { 6f, 10f, 16f }[i]);
                Scribe_Values.Look(ref healRadius[i], "Extras_healRadius" + Roman[i], new[] { 4f, 7f, 12f }[i]);
            }
        }

        // ---------------- settings UI ----------------
        static void TierSliders(Listing_Standard l, string key, float[] arr, float min, float max)
        {
            for (int i = 0; i < 3; i++)
            {
                l.Label(key.Translate() + " (Mk. " + Roman[i] + "): " + arr[i].ToString("0"));
                arr[i] = Mathf.Round(l.Slider(arr[i], min, max));
            }
        }

        public override void DrawSettings(Listing_Standard l)
        {
            l.Label("DNDM_Extras_Intro".Translate());
            l.GapLine();

            // Infinite shelf
            Check(l, "DNDM_Extras_On_Shelf", ref on[(int)Fam.Shelf]);
            if (on[(int)Fam.Shelf])
            {
                Slider(l, "DNDM_Extras_ShelfBase", ref shelfBase, 1f, 10f, "0");
                shelfBase = Mathf.Round(shelfBase);
                Slider(l, "DNDM_Extras_ShelfMax", ref shelfMax, 3f, 1000f, "0");
                shelfMax = Mathf.Round(shelfMax);
                l.Label("DNDM_Extras_ShelfPreview".Translate(ShelfCapacity(1), ShelfCapacity(2), ShelfCapacity(3)));
            }
            l.GapLine();

            // Research bank
            Check(l, "DNDM_Extras_On_Bank", ref on[(int)Fam.Bank]);
            if (on[(int)Fam.Bank])
            {
                Slider(l, "DNDM_Extras_BankBase", ref bankBase, 0.25f, 5f, "0.##");
                Check(l, "DNDM_Extras_BankAny", ref bankAnyProject);
                l.Label("DNDM_Extras_BankPreview".Translate(BankFactor(1).ToString("0.#"), BankFactor(2).ToString("0.#"), BankFactor(3).ToString("0.#")));
            }
            l.GapLine();

            // Growth lamp
            Check(l, "DNDM_Extras_On_Lamp", ref on[(int)Fam.Lamp]);
            if (on[(int)Fam.Lamp])
            {
                TierSliders(l, "DNDM_Extras_LampRadius", lampRadius, 2f, 20f);
                Check(l, "DNDM_Extras_LampNight", ref lampNight);
                Check(l, "DNDM_Extras_LampCrops", ref lampCropsOnly);
                l.Label("DNDM_Extras_LampPreview".Translate(LampFactor(1).ToString("0.#"), LampFactor(2).ToString("0.#"), LampFactor(3).ToString("0.#")));
            }
            l.GapLine();

            // Mood aura
            Check(l, "DNDM_Extras_On_Aura", ref on[(int)Fam.Aura]);
            if (on[(int)Fam.Aura])
            {
                TierSliders(l, "DNDM_Extras_AuraRadius", auraRadius, 2f, 30f);
                Slider(l, "DNDM_Extras_AuraBase", ref auraBase, 0.5f, 10f, "0.#");
                Check(l, "DNDM_Extras_AuraGuests", ref auraGuests);
                l.Label("DNDM_Extras_AuraPreview".Translate(AuraMood(1).ToString("0.#"), AuraMood(2).ToString("0.#"), AuraMood(3).ToString("0.#")));
            }
            l.GapLine();

            // Healing station
            Check(l, "DNDM_Extras_On_Station", ref on[(int)Fam.Station]);
            if (on[(int)Fam.Station])
            {
                TierSliders(l, "DNDM_Extras_HealRadius", healRadius, 2f, 20f);
                Slider(l, "DNDM_Extras_HealBase", ref healBase, 1f, 50f, "0");
                Slider(l, "DNDM_Extras_HealDisease", ref healDiseaseBase, 0.05f, 5f, "0.##");
                string from = Mathf.RoundToInt(healScarsFromTier) <= 3
                    ? "Mk. " + Roman[Mathf.Clamp(Mathf.RoundToInt(healScarsFromTier), 1, 3) - 1]
                    : "DNDM_Extras_Never".Translate().ToString();
                l.Label("DNDM_Extras_HealScars".Translate() + ": " + from);
                healScarsFromTier = Mathf.Round(l.Slider(healScarsFromTier, 1f, 4f));
                Check(l, "DNDM_Extras_HealGuests", ref healGuests);
                Check(l, "DNDM_Extras_HealAnimals", ref healAnimals);
                l.Label("DNDM_Extras_HealPreview".Translate(HealHpPerDay(1).ToString("0"), HealHpPerDay(2).ToString("0"), HealHpPerDay(3).ToString("0")));
            }
            l.GapLine();

            // Instant door
            Check(l, "DNDM_Extras_On_Door", ref on[(int)Fam.Door]);
            if (on[(int)Fam.Door])
            {
                Slider(l, "DNDM_Extras_DoorTicks", ref doorBaseTicks, 5f, 90f, "0");
                doorBaseTicks = Mathf.Round(doorBaseTicks);
                Slider(l, "DNDM_Extras_DoorClose", ref doorCloseFactor, 0.1f, 2f, "0.##");
                l.Label("DNDM_Extras_DoorPreview".Translate(DoorOpenTicks(1), DoorOpenTicks(2), DoorOpenTicks(3), DoorCloseTicks()));
                Slider(l, "DNDM_Extras_DoorHp", ref doorHpBase, 50f, 5000f, "0");
                doorHpBase = Mathf.Round(doorHpBase / 50f) * 50f;
                l.Label("DNDM_Extras_DoorHpPreview".Translate(DoorHp(1).ToString("0"), DoorHp(2).ToString("0"), DoorHp(3).ToString("0")));
            }
        }

        // ---------------- def handling ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int f = 0; f < FamCount; f++)
                for (int t = 1; t <= 3; t++)
                {
                    string n = DefNameOf((Fam)f, t);
                    ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                    if (d == null) DNDMLog.Warn("Extras: def " + n + " not found.");
                    defs[f, t - 1] = d;
                }
            thought = DefDatabase<ThoughtDef>.GetNamedSilentFail(ThoughtName);
            if (thought == null) DNDMLog.Warn("Extras: thought " + ThoughtName + " not found.");
        }

        public override void Apply()
        {
            Instance = this;
            if (defs[0, 0] == null && defs[1, 0] == null) OnDefsLoaded();
            Clamp();

            for (int t = 1; t <= 3; t++)
            {
                // Shelf: stacks per cell (Building.MaxItemsInCell reads this live for every shelf already standing)
                ThingDef d = GetDef(Fam.Shelf, t);
                if (d?.building != null) d.building.maxItemsInCell = ShelfCapacity(t);

                // Research bank: speed factor lives in the stat base (read live by JobDriver_Research)
                d = GetDef(Fam.Bank, t);
                if (d != null) d.SetStatBaseValue(StatDefOf.ResearchSpeedFactor, BankFactor(t));

                // Growth lamp / aura / station: radius ring shown when placing and selecting
                d = GetDef(Fam.Lamp, t);
                if (d != null) d.specialDisplayRadius = lampRadius[t - 1];
                d = GetDef(Fam.Aura, t);
                if (d != null) d.specialDisplayRadius = auraRadius[t - 1];
                d = GetDef(Fam.Station, t);
                if (d != null) d.specialDisplayRadius = healRadius[t - 1];

                // Door: the opening time itself is forced by Patch_InstantDoorTicks (the material's DoorOpenSpeed would
                // otherwise slow stone doors down); the factors below keep tooltips/other mods reading the def sensible.
                d = GetDef(Fam.Door, t);
                if (d != null) d.SetStatBaseValue(StatDefOf.MaxHitPoints, DoorHp(t));
                if (d?.building != null)
                {
                    d.building.unpoweredDoorOpenSpeedFactor = DoorOpenTicks(t) / 45f;
                    d.building.unpoweredDoorCloseSpeedFactor = doorCloseFactor;
                    d.building.poweredDoorOpenSpeedFactor = DoorOpenTicks(t) / 45f * 4f; // powered doors are 4x faster by the engine; keep the result identical
                    d.building.poweredDoorCloseSpeedFactor = doorCloseFactor;
                }
            }

            // Mood offsets live in the thought stages
            if (thought != null)
            {
                for (int i = 0; i < thought.stages.Count && i < 3; i++)
                    thought.stages[i].baseMoodEffect = AuraMood(i + 1);
            }

            StatDefOf.ResearchSpeedFactor?.Worker?.TryClearCache();
            StatDefOf.DoorOpenSpeed?.Worker?.TryClearCache();
            StatDefOf.MaxHitPoints?.Worker?.TryClearCache();

            UpdateTexts();
            ApplyMenuVisibility();
        }

        void Clamp()
        {
            shelfBase = Mathf.Clamp(shelfBase, 1f, 10f);
            shelfMax = Mathf.Clamp(shelfMax, 3f, 1000f);
            bankBase = Mathf.Clamp(bankBase, 0.25f, 5f);
            auraBase = Mathf.Clamp(auraBase, 0.5f, 10f);
            healBase = Mathf.Clamp(healBase, 1f, 50f);
            healDiseaseBase = Mathf.Clamp(healDiseaseBase, 0.05f, 5f);
            healScarsFromTier = Mathf.Clamp(healScarsFromTier, 1f, 4f);
            doorBaseTicks = Mathf.Clamp(doorBaseTicks, 5f, 90f);
            doorCloseFactor = Mathf.Clamp(doorCloseFactor, 0.1f, 2f);
            doorHpBase = Mathf.Clamp(doorHpBase, 50f, 5000f);
            for (int i = 0; i < 3; i++)
            {
                lampRadius[i] = Mathf.Clamp(lampRadius[i], 2f, 20f);
                auraRadius[i] = Mathf.Clamp(auraRadius[i], 2f, 30f);
                healRadius[i] = Mathf.Clamp(healRadius[i], 2f, 20f);
            }
        }

        /// <summary>
        /// Per-object availability. Core's ApplyVisibility ran just before this and restored the original category when
        /// the module is enabled; here the single objects that are switched off are taken out of the architect menu again.
        /// </summary>
        void ApplyMenuVisibility()
        {
            for (int f = 0; f < FamCount; f++)
                for (int t = 1; t <= 3; t++)
                {
                    ThingDef d = defs[f, t - 1];
                    if (d == null) continue;
                    DesignationCategoryDef original = Orig.Remember(d, "designationCategory", d.designationCategory);
                    d.designationCategory = on[f] ? original : null;
                }
            DefDatabase<DesignationCategoryDef>.AllDefs.ToList().ForEach(c => c.ResolveReferences());
        }

        void UpdateTexts()
        {
            for (int t = 1; t <= 3; t++)
            {
                string mk = " Mk. " + Roman[t - 1];
                SetText(Fam.Shelf, t, mk, "DNDM_Extras_Desc_InfiniteShelf".Translate(ShelfCapacity(t)));
                SetText(Fam.Bank, t, mk, (bankAnyProject ? "DNDM_Extras_Desc_ResearchBank" : "DNDM_Extras_Desc_ResearchBankPlain").Translate(BankFactor(t).ToString("0.#")));
                SetText(Fam.Lamp, t, mk,
                    "DNDM_Extras_Desc_GrowthLamp".Translate(lampRadius[t - 1].ToString("0"), LampFactor(t).ToString("0.#")).Resolve()
                    + " " + (lampNight ? "DNDM_Extras_Desc_GrowthLampNight" : "DNDM_Extras_Desc_GrowthLampDay").Translate().Resolve());
                SetText(Fam.Aura, t, mk, "DNDM_Extras_Desc_MoodAura".Translate(auraRadius[t - 1].ToString("0"), AuraMood(t).ToString("0.#")));
                SetText(Fam.Station, t, mk,
                    (HealScars(t) ? "DNDM_Extras_Desc_HealingStationScars" : "DNDM_Extras_Desc_HealingStation")
                        .Translate(healRadius[t - 1].ToString("0"), HealHpPerDay(t).ToString("0"), HealDiseasePerDay(t).ToString("0.##")));
                SetText(Fam.Door, t, mk, "DNDM_Extras_Desc_InstantDoor".Translate(DoorOpenTicks(t), DoorCloseTicks(), DoorHp(t).ToString("0")));
            }
        }

        void SetText(Fam f, int tier, string mk, TaggedString desc) => SetText(f, tier, mk, desc.Resolve());

        // ThingDef caches its detailed description (info card) in a private field; Def caches LabelCap.
        // Both must be reset or a changed setting keeps showing the old numbers until restart.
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
                catch (Exception e) { DNDMLog.Warn("Extras: description cache not found (" + e.Message + "); info cards update after a restart."); }
            }
            if (descCache != null) descCache(d) = null;
        }

        void SetText(Fam f, int tier, string mk, string desc)
        {
            ThingDef d = GetDef(f, tier);
            if (d == null) return;
            string key = "DNDM_Extras_Label_" + FamName[(int)f];
            if (key.CanTranslate()) d.label = key.Translate().Resolve() + mk;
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
