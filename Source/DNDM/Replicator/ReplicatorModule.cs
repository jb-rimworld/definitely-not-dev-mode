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

        /// <summary>The "Creator: mods" settings page: mods whose things the Creator does not offer.</summary>
        public void DrawModsPage(Listing_Standard l)
        {
            l.Label("DNDM_Replicator_ModListHint".Translate());
            l.Gap(6f);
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
                    DNDMPages.ExtraChanged(this);
                }
            }
            if (excludedMods.Count > 0 && l.ButtonText("DNDM_Replicator_ClearExcluded".Translate()))
            {
                excludedMods.Clear();
                ReplicatorCatalog.Invalidate();
                DNDMPages.ExtraChanged(this);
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

    }

    /// <summary>The Creator's power connection: silent in the inspect pane while it needs no power (power draw 0 W, the default).</summary>
    public class CompDNDMCreatorPower : CompPowerTrader
    {
        public override string CompInspectStringExtra()
        {
            if ((ReplicatorModule.Instance?.powerDraw ?? 0f) <= 0f) return null;
            return base.CompInspectStringExtra();
        }
    }
}
