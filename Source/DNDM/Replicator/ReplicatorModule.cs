using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's Creator" (defNames still say Replicator for save compatibility): one workbench (Mk. I/II/III), one
    /// generic recipe (DNDM_Replicate), one bill subclass that remembers what to make. "Add bill" opens a dialog with
    /// free choice (search list of everything a pawn could carry) or presets (CreatorPresetDef tree).
    /// </summary>
    public sealed class ReplicatorModule : DNDMModule
    {
        public static ReplicatorModule Instance;
        /// <summary>Never null: falls back to a default-configured instance if the registry has none.</summary>
        public static ReplicatorModule S => Instance ?? (Instance = DNDMRegistry.Get<ReplicatorModule>() ?? new ReplicatorModule());

        public const int HardMaxAmount = 10000;
        public const string RecipeDefName = "DNDM_Replicate";

        public override string Id => "Replicator";
        public override int Order => 90;

        // ---- settings ----
        /// <summary>Upper limit of the amount per bill run (1..10,000).</summary>
        public int maxAmount = HardMaxAmount;
        /// <summary>Things that cannot stack spawn one by one; this caps how many per run (performance guard).</summary>
        public int maxSeparate = 500;
        /// <summary>Bills per Creator (vanilla benches: 15). Presets add many bills at once.</summary>
        public int maxBills = 100;
        public const int HardMaxBills = 250;
        /// <summary>Work per silver of market value of the whole order. 0 = instant.</summary>
        public float workPerSilver = 0f;
        /// <summary>Power draw in W. 0 = runs without power and without a conduit.</summary>
        public float powerDraw = 0f;
        public QualityCategory defaultQuality = QualityCategory.Normal;
        public bool allowQualityChoice = true;
        public bool includeMinified = true;
        public bool allowModItems = true;
        /// <summary>Lower-case package ids whose things are hidden from the replicator list.</summary>
        public List<string> excludedMods = new List<string>();

        bool showModList;

        public static RecipeDef Recipe;
        static readonly List<ThingDef> ownBuildings = new List<ThingDef>();
        static FieldInfo basePowerField;

        public ReplicatorModule() { Instance = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref maxAmount, Id + "_maxAmount", HardMaxAmount);
            Scribe_Values.Look(ref maxSeparate, Id + "_maxSeparate", 500);
            Scribe_Values.Look(ref maxBills, Id + "_maxBills", 100);
            Scribe_Values.Look(ref workPerSilver, Id + "_workPerSilver", 0f);
            Scribe_Values.Look(ref powerDraw, Id + "_powerDraw", 0f);
            Scribe_Values.Look(ref defaultQuality, Id + "_defaultQuality", QualityCategory.Normal);
            Scribe_Values.Look(ref allowQualityChoice, Id + "_allowQualityChoice", true);
            Scribe_Values.Look(ref includeMinified, Id + "_includeMinified", true);
            Scribe_Values.Look(ref allowModItems, Id + "_allowModItems", true);
            Scribe_Collections.Look(ref excludedMods, Id + "_excludedMods", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit || Scribe.mode == LoadSaveMode.LoadingVars)
            {
                if (excludedMods == null) excludedMods = new List<string>();
                Sanitize();
            }
        }

        void Sanitize()
        {
            maxAmount = Mathf.Clamp(maxAmount, 1, HardMaxAmount);
            maxSeparate = Mathf.Clamp(maxSeparate, 1, HardMaxAmount);
            maxBills = Mathf.Clamp(maxBills, 1, HardMaxBills);
            workPerSilver = Mathf.Clamp(workPerSilver, 0f, 5f);
            powerDraw = Mathf.Clamp(powerDraw, 0f, 5000f);
        }

        public bool IsModExcluded(ModContentPack mcp)
        {
            if (mcp == null) return false;
            bool official = false;
            try { official = mcp.IsOfficialMod; } catch { /* generated content packs have no ModMetaData */ }
            if (!allowModItems && !official) return true;
            string id = mcp.PackageId?.ToLowerInvariant();
            return id != null && excludedMods.Contains(id);
        }

        public override void OnDefsLoaded()
        {
            Recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(RecipeDefName);
            if (Recipe == null) DNDMLog.Err("Replicator: RecipeDef " + RecipeDefName + " missing; the replicator will not work.");
            ownBuildings.Clear();
            foreach (var d in DefDatabase<ThingDef>.AllDefs)
                if (Owns(d) && d.thingClass != null && typeof(Building_WorkTable).IsAssignableFrom(d.thingClass)) ownBuildings.Add(d);
            basePowerField = AccessTools.Field(typeof(CompProperties_Power), "basePowerConsumption");
            if (basePowerField == null) DNDMLog.Warn("Replicator: CompProperties_Power.basePowerConsumption not found; power setting ignored.");
        }

        public override void Apply()
        {
            Sanitize();
            bool needsPower = powerDraw > 0f;
            foreach (var d in ownBuildings)
            {
                if (d.building != null) d.building.unpoweredWorkTableWorkSpeedFactor = needsPower ? 0f : 1f;
                var cp = d.GetCompProperties<CompProperties_Power>();
                if (cp != null)
                {
                    cp.showPowerNeededIfOff = needsPower;
                    try { basePowerField?.SetValue(cp, powerDraw); }
                    catch (Exception e) { DNDMLog.Warn("Replicator: could not set power draw: " + e.Message); }
                }
            }
            // live update of already built replicators
            try
            {
                if (Current.ProgramState == ProgramState.Playing && Find.Maps != null)
                {
                    foreach (var map in Find.Maps)
                        foreach (var d in ownBuildings)
                            foreach (var t in map.listerThings.ThingsOfDef(d))
                                (t as ThingWithComps)?.GetComp<CompPowerTrader>()?.SetUpPowerVars();
                }
            }
            catch (Exception e) { DNDMLog.Warn("Replicator: live power update failed: " + e.Message); }
            ReplicatorCatalog.Invalidate();
        }

        public override void DrawSettings(Listing_Standard l)
        {
            l.Label("DNDM_Replicator_SettingsIntro".Translate());
            l.Gap(6f);

            l.Label("DNDM_Replicator_MaxAmount".Translate() + ": " + maxAmount.ToString("N0"), tipSignal: "DNDM_Replicator_MaxAmount_Tip".Translate().ToString());
            maxAmount = Mathf.Clamp(Mathf.RoundToInt(l.Slider(maxAmount, 1f, HardMaxAmount)), 1, HardMaxAmount);

            l.Label("DNDM_Replicator_MaxSeparate".Translate() + ": " + maxSeparate.ToString("N0"), tipSignal: "DNDM_Replicator_MaxSeparate_Tip".Translate().ToString());
            maxSeparate = Mathf.Clamp(Mathf.RoundToInt(l.Slider(maxSeparate, 1f, HardMaxAmount)), 1, HardMaxAmount);

            l.Label("DNDM_Replicator_MaxBills".Translate() + ": " + maxBills, tipSignal: "DNDM_Replicator_MaxBills_Tip".Translate().ToString());
            maxBills = Mathf.Clamp(Mathf.RoundToInt(l.Slider(maxBills, 15f, HardMaxBills)), 1, HardMaxBills);

            string work = workPerSilver <= 0f ? "DNDM_Replicator_Instant".Translate().ToString() : workPerSilver.ToString("0.00");
            l.Label("DNDM_Replicator_WorkPerSilver".Translate() + ": " + work, tipSignal: "DNDM_Replicator_WorkPerSilver_Tip".Translate().ToString());
            workPerSilver = Mathf.Round(l.Slider(workPerSilver, 0f, 5f) * 100f) / 100f;

            string pw = powerDraw <= 0f ? "DNDM_Replicator_NoPower".Translate().ToString() : powerDraw.ToString("0") + " W";
            l.Label("DNDM_Replicator_PowerDraw".Translate() + ": " + pw, tipSignal: "DNDM_Replicator_PowerDraw_Tip".Translate().ToString());
            powerDraw = Mathf.Round(l.Slider(powerDraw, 0f, 5000f) / 10f) * 10f;

            if (l.ButtonTextLabeled("DNDM_Replicator_DefaultQuality".Translate(), defaultQuality.GetLabel().CapitalizeFirst()))
            {
                var opts = new List<FloatMenuOption>();
                foreach (QualityCategory q in Enum.GetValues(typeof(QualityCategory)))
                {
                    var qq = q;
                    opts.Add(new FloatMenuOption(qq.GetLabel().CapitalizeFirst(), () => defaultQuality = qq));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            Check(l, "DNDM_Replicator_AllowQualityChoice", ref allowQualityChoice);
            bool before = includeMinified;
            Check(l, "DNDM_Replicator_IncludeMinified", ref includeMinified);
            bool beforeMods = allowModItems;
            Check(l, "DNDM_Replicator_AllowModItems", ref allowModItems);
            if (before != includeMinified || beforeMods != allowModItems) ReplicatorCatalog.Invalidate();

            l.GapLine();
            l.Label("DNDM_Replicator_Tiers".Translate(DNDMMod.Settings.Tier(1).ToString("0.#"), DNDMMod.Settings.Tier(2).ToString("0.#"), DNDMMod.Settings.Tier(3).ToString("0.#")));
            l.GapLine();

            if (l.ButtonText((showModList ? "DNDM_Replicator_HideModList" : "DNDM_Replicator_ShowModList").Translate(excludedMods.Count)))
                showModList = !showModList;
            if (showModList)
            {
                l.Label("DNDM_Replicator_ModListHint".Translate());
                foreach (var (mcp, count) in ReplicatorCatalog.ModsWithThings())
                {
                    string id = mcp.PackageId?.ToLowerInvariant();
                    if (id == null) continue;
                    bool ex = excludedMods.Contains(id);
                    bool was = ex;
                    l.CheckboxLabeled("DNDM_Replicator_ExcludeMod".Translate(mcp.Name, count), ref ex);
                    if (ex != was)
                    {
                        if (ex) excludedMods.Add(id); else excludedMods.Remove(id);
                        ReplicatorCatalog.Invalidate();
                    }
                }
                if (excludedMods.Count > 0 && l.ButtonText("DNDM_Replicator_ClearExcluded".Translate()))
                {
                    excludedMods.Clear();
                    ReplicatorCatalog.Invalidate();
                }
            }
        }
    }
}
