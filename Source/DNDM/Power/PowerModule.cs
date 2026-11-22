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
    /// Module "Power": Devil's Reactor Mk. I-III (constant output), Devil's Wind Turbine / Solar Panel (vanilla mechanics,
    /// output x factor) and Devil's Battery Mk. I-III (capacity from tier factors or own values).
    ///
    /// Nothing here ticks: reactors/wind/solar use the vanilla comps (CompPowerPlant*, one cheap UpdateDesiredPowerOutput per
    /// tick), batteries do not tick at all. Settings are written live into the CompProperties (basePowerConsumption is a private
    /// field of CompProperties_Power -> AccessTools.FieldRefAccess) and into storedEnergyMax/efficiency.
    ///
    /// Float findings for 5 MW: PowerNet works in Watt-days per tick as float32 (5 MW = 83.33 Wd/tick). The vanilla displays use
    /// "F0" / "#####0" formats and show 5000000 W correctly. The real float traps are (a) rounding of trickle charge/discharge on very
    /// large batteries (ULP of storedEnergy), (b) a PowerNet.ChangeStoredEnergy loop that can draw one extra share per tick for net
    /// deficits above ~50 kW with 3+ batteries, (c) float noise of about +-0.003 Wd/tick (+-200 W) when summing a perfectly balanced
    /// 5 MW grid. None is patched (hot path); all are documented in the hand-over notes. Dangerous by design is
    /// <see cref="PowerShortCircuitPatch"/> (vanilla short circuit would drain and explode big batteries).
    /// </summary>
    public sealed class PowerModule : DNDMModule
    {
        public override string Id => "Power";
        public override int Order => 20;

        // ---- defaults -------------------------------------------------------------------------------------------------
        static readonly int[] DefaultReactorW = { 5000, 500000, 5000000 };
        static readonly int[] DefaultBatteryCapWd = { 1800, 6000, 60000 };
        const float DefaultWindFactor = 10f;
        const float DefaultSolarFactor = 10f;
        const float DefaultBatteryEfficiency = 1f;
        const int MaxWatts = 100000000;      // 100 MW = 1,667 Wd/tick, still fine for float32 sums
        const int MaxCapWd = 5000000;        // see ULP note in the tooltip: above this the trickle rounding gets silly
        const int MinWatts = 100;
        const int MinCapWd = 10;
        const float MinFactor = 0.1f;
        const float MaxFactor = 1000f;
        const string Prefix = "DNDM_";

        // ---- settings ---------------------------------------------------------------------------------------------------
        public int[] reactorWatts = (int[])DefaultReactorW.Clone();
        public float windFactor = DefaultWindFactor;
        public float solarFactor = DefaultSolarFactor;
        /// <summary>true: capacity = vanilla 600 Wd x general tier factor; false: own capacity per tier (Wd).</summary>
        public bool batteryUseTierFactors = true;
        public int[] batteryCapWd = (int[])DefaultBatteryCapWd.Clone();
        public float batteryEfficiency = DefaultBatteryEfficiency;
        /// <summary>Short circuits (incident) do nothing on power grids that contain Devil's power gear.</summary>
        public bool noShortCircuit = true;

        // text field buffers (UI only)
        string[] bufReactor = new string[3];
        string[] bufCap = new string[3];
        string bufWind, bufSolar;

        // ---- resolved defs --------------------------------------------------------------------------------------------
        ThingDef[] reactorDefs = new ThingDef[3];
        ThingDef[] batteryDefs = new ThingDef[3];
        ThingDef windDef, solarDef;

        static readonly string[] Roman = { "I", "II", "III" };

        static readonly AccessTools.FieldRef<CompProperties_Power, float> BasePowerRef = MakeBasePowerRef();
        static AccessTools.FieldRef<CompProperties_Power, float> MakeBasePowerRef()
        {
            try { return AccessTools.FieldRefAccess<CompProperties_Power, float>("basePowerConsumption"); }
            catch (Exception e) { DNDMLog.Err("Power: CompProperties_Power.basePowerConsumption not found, outputs cannot be changed: " + e.Message); return null; }
        }

        /// <summary>ThingDef.DescriptionDetailed caches the text on first use (hover tooltips); clear it after changing description.</summary>
        static readonly AccessTools.FieldRef<ThingDef, string> DescCacheRef = MakeDescCacheRef();
        static AccessTools.FieldRef<ThingDef, string> MakeDescCacheRef()
        {
            try { return AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached"); }
            catch (Exception e) { DNDMLog.Warn("Power: ThingDef.descriptionDetailedCached not found, tooltips keep old numbers until restart: " + e.Message); return null; }
        }

        static void SetDescription(ThingDef def, string text)
        {
            if (def == null) return;
            def.description = text;
            if (DescCacheRef != null) DescCacheRef(def) = null;
        }

        // ---- save / load ----------------------------------------------------------------------------------------------
        public override void ExposeData()
        {
            for (int i = 0; i < 3; i++)
            {
                Scribe_Values.Look(ref reactorWatts[i], Id + "_reactorW" + (i + 1), DefaultReactorW[i]);
                Scribe_Values.Look(ref batteryCapWd[i], Id + "_batteryCap" + (i + 1), DefaultBatteryCapWd[i]);
            }
            Scribe_Values.Look(ref windFactor, Id + "_windFactor", DefaultWindFactor);
            Scribe_Values.Look(ref solarFactor, Id + "_solarFactor", DefaultSolarFactor);
            Scribe_Values.Look(ref batteryUseTierFactors, Id + "_batteryUseTierFactors", true);
            Scribe_Values.Look(ref batteryEfficiency, Id + "_batteryEfficiency", DefaultBatteryEfficiency);
            Scribe_Values.Look(ref noShortCircuit, Id + "_noShortCircuit", true);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) Sanitize();
        }

        void Sanitize()
        {
            for (int i = 0; i < 3; i++)
            {
                reactorWatts[i] = Mathf.Clamp(reactorWatts[i], MinWatts, MaxWatts);
                batteryCapWd[i] = Mathf.Clamp(batteryCapWd[i], MinCapWd, MaxCapWd);
            }
            // Factor 0 would make PowerConsumption 0: new plants then never switch on (CompPowerPlant.PostSpawnSetup needs < 0)
            // and the vanilla output bars divide 0/0. Keep a tiny floor instead.
            windFactor = Mathf.Clamp(windFactor, MinFactor, MaxFactor);
            solarFactor = Mathf.Clamp(solarFactor, MinFactor, MaxFactor);
            batteryEfficiency = Mathf.Clamp(batteryEfficiency, 0.05f, 1f);
        }

        void ResetToDefaults()
        {
            reactorWatts = (int[])DefaultReactorW.Clone();
            batteryCapWd = (int[])DefaultBatteryCapWd.Clone();
            windFactor = DefaultWindFactor;
            solarFactor = DefaultSolarFactor;
            batteryUseTierFactors = true;
            batteryEfficiency = DefaultBatteryEfficiency;
            noShortCircuit = true;
            bufReactor = new string[3];
            bufCap = new string[3];
            bufWind = bufSolar = null;
        }

        // ---- settings UI ----------------------------------------------------------------------------------------------
        public override void DrawSettings(Listing_Standard l)
        {
            l.Label("DNDM_Power_Intro".Translate());
            l.GapLine();

            for (int i = 0; i < 3; i++)
                LogIntField(l, "DNDM_Power_ReactorOutput".Translate(Roman[i]), ref reactorWatts[i], ref bufReactor[i], MinWatts, MaxWatts, "W");

            l.GapLine();
            FloatField(l, "DNDM_Power_WindFactor", ref windFactor, ref bufWind, MinFactor, MaxFactor);
            FloatField(l, "DNDM_Power_SolarFactor", ref solarFactor, ref bufSolar, MinFactor, MaxFactor);

            l.GapLine();
            Check(l, "DNDM_Power_BatteryUseTierFactors", ref batteryUseTierFactors);
            for (int i = 0; i < 3; i++)
            {
                if (batteryUseTierFactors)
                    l.Label("DNDM_Power_BatteryCapDerived".Translate(Roman[i], BatteryCapacity(i).ToString("#,0"), DNDMMod.Settings.Tier(i + 1).ToString("0.#")));
                else
                    LogIntField(l, "DNDM_Power_BatteryCap".Translate(Roman[i]), ref batteryCapWd[i], ref bufCap[i], MinCapWd, MaxCapWd, "Wd");
            }
            l.Label("DNDM_Power_BatteryEfficiency".Translate() + ": " + batteryEfficiency.ToString("0.00"), -1f, "DNDM_Power_BatteryEfficiency_Tip".Translate().ToString());
            batteryEfficiency = l.Slider(batteryEfficiency, 0.05f, 1f);

            l.GapLine();
            Check(l, "DNDM_Power_NoShortCircuit", ref noShortCircuit);
            l.Gap(6f);
            if (l.ButtonText("DNDM_Power_Reset".Translate())) ResetToDefaults();
        }

        /// <summary>Label + logarithmic slider + exact numeric entry for large ranges (100 W .. 100 MW).</summary>
        static void LogIntField(Listing_Standard l, string label, ref int value, ref string buffer, int min, int max, string unit)
        {
            l.Label(label + ": " + value.ToString("#,0") + " " + unit);
            float lo = (float)Math.Log10(min), hi = (float)Math.Log10(max);
            float pos = (float)Math.Log10(Math.Max(value, min));
            float np = l.Slider(pos, lo, hi);
            if (Math.Abs(np - pos) > 0.002f)
            {
                value = SnapNice((float)Math.Pow(10.0, np), min, max);
                buffer = null;
            }
            // Lower bound 0 here on purpose: vanilla clamps every keystroke, so with min 100 typing "5000" would turn the
            // first "5" into "100". Sanitize() (on Apply / window close) enforces the real minimum.
            l.TextFieldNumeric(ref value, ref buffer, 0, max);
        }

        /// <summary>Rounds to two significant digits so slider values read nicely (5000, not 4987).</summary>
        static int SnapNice(float v, int min, int max)
        {
            if (v < 1f) return min;
            double mag = Math.Pow(10.0, Math.Floor(Math.Log10(v)) - 1.0);
            double r = Math.Round(v / mag) * mag;
            return (int)Math.Max(min, Math.Min(max, r));
        }

        static void FloatField(Listing_Standard l, string key, ref float value, ref string buffer, float min, float max)
        {
            l.Label(key.Translate() + ": x" + value.ToString("0.##"));
            float lo = (float)Math.Log10(min), hi = (float)Math.Log10(max);
            float pos = Mathf.Clamp((float)Math.Log10(Math.Max(value, min)), lo, hi);
            float np = l.Slider(pos, lo, hi);
            if (Math.Abs(np - pos) > 0.002f)
            {
                value = Mathf.Clamp((float)Math.Round(Math.Pow(10.0, np), np > 1f ? 0 : 1), min, max);
                buffer = null;
            }
            l.TextFieldNumeric(ref value, ref buffer, 0f, max);
        }

        // ---- def wiring -----------------------------------------------------------------------------------------------
        public override void OnDefsLoaded()
        {
            for (int i = 0; i < 3; i++)
            {
                reactorDefs[i] = FindDef(Prefix + "Reactor_Mk" + Roman[i]);
                batteryDefs[i] = FindDef(Prefix + "Battery_Mk" + Roman[i]);
            }
            windDef = FindDef(Prefix + "WindTurbine");
            solarDef = FindDef(Prefix + "SolarPanel");
        }

        static ThingDef FindDef(string defName)
        {
            var d = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (d == null) DNDMLog.Warn("Power: def " + defName + " missing.");
            return d;
        }

        /// <summary>Capacity of battery tier index 0..2 (Wd) under the current settings.</summary>
        public float BatteryCapacity(int idx)
            => batteryUseTierFactors ? Mathf.Round(600f * DNDMMod.Settings.Tier(idx + 1)) : batteryCapWd[idx];

        public override void Apply()
        {
            Sanitize();
            // ---- generators -------------------------------------------------------------------------------------------
            for (int i = 0; i < 3; i++) SetOutput(reactorDefs[i], reactorWatts[i]);
            SetOutput(windDef, VanillaBase(windDef) * windFactor);
            SetOutput(solarDef, VanillaBase(solarDef) * solarFactor);

            // ---- batteries --------------------------------------------------------------------------------------------
            for (int i = 0; i < 3; i++)
            {
                var props = batteryDefs[i]?.GetCompProperties<CompProperties_Battery>();
                if (props == null) continue;
                props.storedEnergyMax = BatteryCapacity(i);
                props.efficiency = batteryEfficiency;
            }
            ClampBatteries();

            // ---- texts (numbers in the description follow the settings) ---------------------------------------------
            RefreshTexts();
        }

        /// <summary>Output in positive Watts for a CompPowerPlant* def (the vanilla field stores production as negative consumption).</summary>
        static void SetOutput(ThingDef def, float watts)
        {
            var p = def?.GetCompProperties<CompProperties_Power>();
            if (p == null || BasePowerRef == null) return;
            BasePowerRef(p) = -Mathf.Max(0f, watts);
        }

        /// <summary>The XML value of a wind/solar def (positive W), remembered once so repeated Apply() does not compound.</summary>
        static float VanillaBase(ThingDef def)
        {
            var p = def?.GetCompProperties<CompProperties_Power>();
            if (p == null || BasePowerRef == null) return 0f;
            return -Orig.Remember(p, def.defName + "|baseW", BasePowerRef(p));
        }

        /// <summary>
        /// Lowering capacity (or the tier factor) leaves existing batteries above 100 %. The vanilla bar and AmountCanAccept would
        /// then show >100 % / negative values until they drain, so clamp them right away. Only touches live things of our 3 defs.
        /// </summary>
        void ClampBatteries()
        {
            if (Current.ProgramState != ProgramState.Playing || Verse.Find.Maps == null) return;
            foreach (var map in Verse.Find.Maps)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (batteryDefs[i] == null) continue;
                    var things = map.listerThings.ThingsOfDef(batteryDefs[i]);
                    for (int t = 0; t < things.Count; t++)
                    {
                        var comp = (things[t] as ThingWithComps)?.GetComp<CompPowerBattery>();
                        if (comp != null && comp.StoredEnergy > comp.Props.storedEnergyMax) comp.SetStoredEnergyPct(1f);
                    }
                }
            }
        }

        // ---- texts ------------------------------------------------------------------------------------------------------
        void RefreshTexts()
        {
            bool flavor = DNDMMod.Settings?.showFlavor ?? true;
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    if (reactorDefs[i] != null)
                        SetDescription(reactorDefs[i], Text(flavor ? "DNDM_Power_Reactor" + (i + 1) + "_Desc" : "DNDM_Power_Reactor_DescPlain", reactorWatts[i].ToString("#,0")));
                    if (batteryDefs[i] != null)
                    {
                        var p = batteryDefs[i].GetCompProperties<CompProperties_Battery>();
                        string cap = p != null ? p.storedEnergyMax.ToString("#,0") : "?";
                        string eff = p != null ? (p.efficiency * 100f).ToString("0") : "?";
                        SetDescription(batteryDefs[i], Text(flavor ? "DNDM_Power_Battery" + (i + 1) + "_Desc" : "DNDM_Power_Battery_DescPlain", cap, eff));
                    }
                }
                if (windDef != null)
                    SetDescription(windDef, Text(flavor ? "DNDM_Power_Wind_Desc" : "DNDM_Power_Wind_DescPlain",
                        windFactor.ToString("0.##"), (VanillaBase(windDef) * windFactor).ToString("#,0"), (VanillaBase(windDef) * windFactor * 1.5f).ToString("#,0")));
                if (solarDef != null)
                    SetDescription(solarDef, Text(flavor ? "DNDM_Power_Solar_Desc" : "DNDM_Power_Solar_DescPlain",
                        solarFactor.ToString("0.##"), (VanillaBase(solarDef) * solarFactor).ToString("#,0")));
            }
            catch (Exception e) { DNDMLog.Warn("Power: description refresh failed: " + e.Message); }
        }

        static string Text(string key, params string[] args)
        {
            if (!key.CanTranslate()) return key;
            switch (args.Length)
            {
                case 1: return key.Translate(args[0]).ToString();
                case 2: return key.Translate(args[0], args[1]).ToString();
                default: return key.Translate(args[0], args[1], args[2]).ToString();
            }
        }

        // ---- helper used by the Harmony patch ---------------------------------------------------------------------------
        /// <summary>True when the power net contains at least one Devil's power building (generator or battery).</summary>
        internal static bool NetHasDevishGear(PowerNet net)
        {
            if (net == null) return false;
            for (int i = 0; i < net.batteryComps.Count; i++)
                if (IsPowerModuleDef(net.batteryComps[i].parent.def)) return true;
            for (int i = 0; i < net.powerComps.Count; i++)
                if (IsPowerModuleDef(net.powerComps[i].parent.def)) return true;
            return false;
        }

        static bool IsPowerModuleDef(ThingDef d) => d.GetModExtension<DNDMDefExtension>()?.category == "Power";
    }
}
