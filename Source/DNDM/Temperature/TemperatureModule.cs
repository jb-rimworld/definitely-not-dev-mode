using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Module "Temperature": Devil's Campfire, Cooler Mk. I-III, Hellfire, Space Freezer and the Ultimate Temperature Unit.
    /// All of them set the temperature of their room directly (see <see cref="CompDNDMThermostat"/>).
    /// </summary>
    public sealed class TemperatureModule : DNDMModule
    {
        public override string Id => "Temperature";
        public override int Order => 60;

        // Defaults (also used by the reset button).
        const float DefCampfire = 23f, DefCooler1 = 18f, DefCooler2 = 6f, DefCooler3 = -18f,
                    DefHellfire = 1000f, DefFreezer = -273f, DefUltimate = 21f, DefWatts = 200f;
        const int DefInterval = 120;

        float campfire = DefCampfire, cooler1 = DefCooler1, cooler2 = DefCooler2, cooler3 = DefCooler3,
              hellfire = DefHellfire, freezer = DefFreezer, ultimateDefault = DefUltimate;
        int reach = 0;
        bool strict = true;
        bool requirePower = false;
        float watts = DefWatts;
        int interval = DefInterval;

        static readonly FieldInfo basePowerField = typeof(CompProperties_Power).GetField("basePowerConsumption", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static readonly FieldInfo allRecipesCachedField = typeof(ThingDef).GetField("allRecipesCached", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        readonly List<ThingDef> defs = new List<ThingDef>();

        public override void ExposeData()
        {
            Scribe_Values.Look(ref campfire, "Temperature_campfire", DefCampfire);
            Scribe_Values.Look(ref cooler1, "Temperature_cooler1", DefCooler1);
            Scribe_Values.Look(ref cooler2, "Temperature_cooler2", DefCooler2);
            Scribe_Values.Look(ref cooler3, "Temperature_cooler3", DefCooler3);
            Scribe_Values.Look(ref hellfire, "Temperature_hellfire", DefHellfire);
            Scribe_Values.Look(ref freezer, "Temperature_freezer", DefFreezer);
            Scribe_Values.Look(ref ultimateDefault, "Temperature_ultimateDefault", DefUltimate);
            Scribe_Values.Look(ref reach, "Temperature_reach", 0);
            Scribe_Values.Look(ref strict, "Temperature_strict", true);
            Scribe_Values.Look(ref requirePower, "Temperature_requirePower", false);
            Scribe_Values.Look(ref watts, "Temperature_watts", DefWatts);
            Scribe_Values.Look(ref interval, "Temperature_interval", DefInterval);
        }

        static void TempSlider(Listing_Standard l, string key, ref float value)
        {
            l.Label(key.Translate() + ": " + value.ToStringTemperature("F0"));
            value = Mathf.Round(l.Slider(value, -273f, 1000f));
        }

        public override void DrawSettings(Listing_Standard list)
        {
            list.Label("DNDM_Temp_Intro".Translate());
            list.GapLine();
            TempSlider(list, "DNDM_Temp_Campfire", ref campfire);
            TempSlider(list, "DNDM_Temp_Cooler1", ref cooler1);
            TempSlider(list, "DNDM_Temp_Cooler2", ref cooler2);
            TempSlider(list, "DNDM_Temp_Cooler3", ref cooler3);
            TempSlider(list, "DNDM_Temp_Hellfire", ref hellfire);
            TempSlider(list, "DNDM_Temp_Freezer", ref freezer);
            TempSlider(list, "DNDM_Temp_UltimateDefault", ref ultimateDefault);
            list.GapLine();
            Check(list, "DNDM_Temp_Strict", ref strict);
            bool adjacent = reach > 0;
            Check(list, "DNDM_Temp_Reach", ref adjacent);
            reach = adjacent ? 1 : 0;
            list.GapLine();
            Check(list, "DNDM_Temp_RequirePower", ref requirePower);
            if (requirePower)
            {
                list.Label("DNDM_Temp_Watts".Translate() + ": " + Mathf.Round(watts).ToString("0") + " W");
                watts = Mathf.Round(list.Slider(watts, 0f, 5000f) / 10f) * 10f;
            }
            list.Label("DNDM_Temp_Interval".Translate() + ": " + interval + " " + "DNDM_Temp_Ticks".Translate(), -1f, "DNDM_Temp_Interval_Tip".Translate().ToString());
            interval = Mathf.Clamp((int)(Mathf.Round(list.Slider(interval, 30f, 600f) / 10f) * 10f), 30, 600);
            list.GapLine();
            if (list.ButtonText("DNDM_Temp_Reset".Translate()))
            {
                campfire = DefCampfire; cooler1 = DefCooler1; cooler2 = DefCooler2; cooler3 = DefCooler3;
                hellfire = DefHellfire; freezer = DefFreezer; ultimateDefault = DefUltimate;
                reach = 0; strict = true; requirePower = false; watts = DefWatts; interval = DefInterval;
            }
        }

        float TargetFor(string key)
        {
            switch (key)
            {
                case "Campfire": return campfire;
                case "Cooler1": return cooler1;
                case "Cooler2": return cooler2;
                case "Cooler3": return cooler3;
                case "Hellfire": return hellfire;
                case "Freezer": return freezer;
                case "Ultimate": return ultimateDefault;
                default: return 21f;
            }
        }

        public override void OnDefsLoaded()
        {
            defs.Clear();
            foreach (var d in OwnedDefs())
                if (d is ThingDef td) defs.Add(td);

            try { WireCampfire(); }
            catch (Exception e) { DNDMLog.Err("Temperature: campfire wiring failed: " + e); }

            // Push the saved settings now, so existing devices behave correctly even when this category is switched off
            // (DNDMApply only calls Apply() for enabled modules).
            Apply();
        }

        /// <summary>The campfire cooks and does bills like the vanilla one: copy its recipes and join the work givers that name it.</summary>
        void WireCampfire()
        {
            ThingDef vanilla = DefDatabase<ThingDef>.GetNamedSilentFail("Campfire");
            ThingDef mine = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Campfire");
            if (vanilla == null || mine == null)
            {
                DNDMLog.Warn("Temperature: vanilla or Devil's Campfire missing, campfire cooking not wired.");
                return;
            }
            if (mine.recipes == null) mine.recipes = new List<RecipeDef>();
            List<RecipeDef> all = vanilla.AllRecipes;
            for (int i = 0; i < all.Count; i++)
                if (!mine.recipes.Contains(all[i])) mine.recipes.Add(all[i]);
            try { allRecipesCachedField?.SetValue(mine, null); }
            catch (Exception e) { DNDMLog.Warn("Temperature: could not reset recipe cache: " + e.Message); }

            int wired = 0;
            foreach (var wg in DefDatabase<WorkGiverDef>.AllDefs)
            {
                if (wg.fixedBillGiverDefs != null && wg.fixedBillGiverDefs.Contains(vanilla) && !wg.fixedBillGiverDefs.Contains(mine))
                {
                    wg.fixedBillGiverDefs.Add(mine);
                    wired++;
                }
            }
            if (wired == 0) DNDMLog.Warn("Temperature: no work giver mentions the vanilla campfire, Devil's Campfire cannot be used for bills.");
        }

        public override void Apply()
        {
            TempRuntime.interval = Mathf.Clamp(interval, 30, 600);
            TempRuntime.reach = reach;
            TempRuntime.strict = strict;
            TempRuntime.requirePower = requirePower;

            foreach (var def in defs)
            {
                var th = def.GetCompProperties<CompProperties_DNDMThermostat>();
                if (th != null) th.runtimeTarget = Mathf.Clamp(TargetFor(th.settingKey), TempRuntime.MinTemp, TempRuntime.MaxTemp);

                var tc = def.GetCompProperties<CompProperties_TempControl>();
                if (tc != null) tc.defaultTargetTemperature = Mathf.Clamp(ultimateDefault, TempRuntime.MinTemp, TempRuntime.MaxTemp);

                var pw = def.GetCompProperties<CompProperties_Power>();
                if (pw != null)
                {
                    float consumption = requirePower ? Mathf.Max(0f, watts) * (th != null ? th.powerFactor : 1f) : 0f;
                    try { basePowerField?.SetValue(pw, consumption); }
                    catch (Exception e) { DNDMLog.Warn("Temperature: power setting failed: " + e.Message); }
                    pw.showPowerNeededIfOff = requirePower;
                    UpdateSpawned(def, pw);
                }
            }
        }

        /// <summary>Existing buildings pick up the new power draw immediately (SetUpPowerVars only runs on spawn/connect).</summary>
        static void UpdateSpawned(ThingDef def, CompProperties_Power pw)
        {
            if (Current.ProgramState != ProgramState.Playing) return;
            var maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                List<Thing> things = maps[m].listerThings.ThingsOfDef(def);
                for (int i = 0; i < things.Count; i++)
                {
                    var trader = things[i].TryGetComp<CompPowerTrader>();
                    if (trader == null) continue;
                    trader.PowerOutput = 0f - pw.PowerConsumption;
                    // Any signal makes CompPowerTrader refresh its overlays, so the "needs power" icon follows the setting.
                    trader.ReceiveCompSignal("DNDM_TempPowerSettingChanged");
                }
            }
        }
    }
}
