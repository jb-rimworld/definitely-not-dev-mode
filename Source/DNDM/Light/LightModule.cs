using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Light": torch, wall torch, standing lamp, wall lamp, flood light, sun lamp Mk. I/II. No power, no fuel, no cost.
    /// Radius / brightness / heat / colour picker / sun lamp schedule are live settings.
    /// </summary>
    public sealed class LightModule : DNDMModule
    {
        public static LightModule Instance;

        /// <summary>Hard engine limit of GlowGrid (a larger radius overflows the per-light buffer).</summary>
        public const float MaxGlow = 40f;
        public const string SunMk1 = "DNDM_Light_SunLampMkI";
        public const string SunMk2 = "DNDM_Light_SunLampMkII";

        public override string Id => "Light";
        public override int Order => 20;

        // ---- settings ----
        public float radiusFactor = 1.5f;
        public float brightness = 1.5f;
        public bool heat = true;
        public float heatFactor = 1f;
        public bool colorPicker = true;
        public bool colorPickerNoResearch = true;
        public bool sunSchedule = false;
        public float sunMk2Radius = 24f;

        List<ThingDef> defs;
        string lastGlowSig;
        bool? lastSched;

        public LightModule() { Instance = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref radiusFactor, "Light_radiusFactor", 1.5f);
            Scribe_Values.Look(ref brightness, "Light_brightness", 1.5f);
            Scribe_Values.Look(ref heat, "Light_heat", true);
            Scribe_Values.Look(ref heatFactor, "Light_heatFactor", 1f);
            Scribe_Values.Look(ref colorPicker, "Light_colorPicker", true);
            Scribe_Values.Look(ref colorPickerNoResearch, "Light_colorPickerNoResearch", true);
            Scribe_Values.Look(ref sunSchedule, "Light_sunSchedule", false);
            Scribe_Values.Look(ref sunMk2Radius, "Light_sunMk2Radius", 24f);
        }

        public override void DrawSettings(Listing_Standard l)
        {
            l.Label("DNDM_Light_Intro".Translate());
            l.GapLine();
            TipSlider(l, "DNDM_Light_RadiusFactor", ref radiusFactor, 0.25f, 4f, "0.##");
            TipSlider(l, "DNDM_Light_Brightness", ref brightness, 0.25f, 4f, "0.##");
            TipSlider(l, "DNDM_Light_SunMk2Radius", ref sunMk2Radius, 5f, 38f, "0");
            l.Label("DNDM_Light_RadiusNote".Translate());
            l.GapLine();
            Check(l, "DNDM_Light_Heat", ref heat);
            if (heat) Slider(l, "DNDM_Light_HeatFactor", ref heatFactor, 0f, 10f, "0.##");
            l.GapLine();
            Check(l, "DNDM_Light_ColorPicker", ref colorPicker);
            if (colorPicker) Check(l, "DNDM_Light_ColorPickerNoResearch", ref colorPickerNoResearch);
            l.GapLine();
            Check(l, "DNDM_Light_SunSchedule", ref sunSchedule);
        }

        /// <summary>Slider with the "_Tip" tooltip on its label (the shared helper has no tooltip).</summary>
        static void TipSlider(Listing_Standard l, string key, ref float value, float min, float max, string format)
        {
            string tipKey = key + "_Tip";
            l.Label(key.Translate() + ": " + value.ToString(format), -1f, tipKey.CanTranslate() ? tipKey.Translate().ToString() : null);
            value = l.Slider(value, min, max);
        }

        public override void OnDefsLoaded()
        {
            defs = OwnedDefs().OfType<ThingDef>().ToList();
            // Localised descriptions even when the module starts disabled (Apply() then never runs).
            foreach (ThingDef d in defs)
                UpdateDescription(d, d.GetCompProperties<CompProperties_Glower>(), d.GetCompProperties<CompProperties_HeatPusher>());
        }

        /// <summary>ThingDef caches DescriptionDetailed (info card); reset it after the description changed.</summary>
        static readonly System.Reflection.FieldInfo DescCacheField =
            typeof(ThingDef).GetField("descriptionDetailedCached", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        public override void Apply()
        {
            if (defs == null) OnDefsLoaded();
            radiusFactor = Mathf.Clamp(radiusFactor, 0.1f, 5f);
            brightness = Mathf.Clamp(brightness, 0.05f, 10f);
            heatFactor = Mathf.Clamp(heatFactor, 0f, 20f);
            sunMk2Radius = Mathf.Clamp(sunMk2Radius, 3f, 38f);

            foreach (ThingDef d in defs)
            {
                CompProperties_Glower g = d.GetCompProperties<CompProperties_Glower>();
                if (g != null)
                {
                    float origRadius = Orig.Remember(g, "glowRadius", g.glowRadius);
                    float origOver = Orig.Remember(g, "overlightRadius", g.overlightRadius);
                    bool origPicker = Orig.Remember(g, "colorPicker", g.colorPickerEnabled);
                    if (d.defName == SunMk2)
                    {
                        // fully lit (plants grow) up to ol; weak glow beyond; never above the engine limit
                        float ol = sunMk2Radius;
                        g.overlightRadius = ol;
                        g.glowRadius = Mathf.Min(MaxGlow, ol + Mathf.Max(7f, ol * 0.6f));
                    }
                    else
                    {
                        g.glowRadius = Mathf.Clamp(origRadius * radiusFactor, 1f, MaxGlow);
                        if (origOver > 0f) g.overlightRadius = Mathf.Clamp(origOver * radiusFactor, 1f, g.glowRadius - 1f);
                    }
                    if (g.overlightRadius > 0f)
                        d.specialDisplayRadius = Mathf.Max(0.5f, 0.95f * (g.overlightRadius - 1f) + 0.1f); // matches vanilla 7 -> 5.8
                    g.colorPickerEnabled = origPicker && colorPicker;
                }

                CompProperties_HeatPusher h = d.GetCompProperties<CompProperties_HeatPusher>();
                if (h != null)
                    h.heatPerSecond = Orig.Remember(h, "heatPerSecond", h.heatPerSecond) * (heat ? heatFactor : 0f);

                UpdateDescription(d, g, h);
            }

            RefreshLive();
        }

        static void UpdateDescription(ThingDef d, CompProperties_Glower g, CompProperties_HeatPusher h)
        {
            const string prefix = "DNDM_Light_";
            if (d.defName == null || !d.defName.StartsWith(prefix)) return;
            string key = "DNDM_Light_Desc_" + d.defName.Substring(prefix.Length);
            if (!key.CanTranslate()) return;
            string glow = g != null ? g.glowRadius.ToString("0.#") : "0";
            string over = g != null ? g.overlightRadius.ToString("0.#") : "0";
            string heatS = h != null ? h.heatPerSecond.ToString("0.#") : "0";
            d.description = key.Translate(glow, over, heatS).Resolve();
            try { DescCacheField?.SetValue(d, null); } catch { }
        }

        /// <summary>Re-registers lit glowers on all maps when radius/brightness changed, re-evaluates sun lamp schedules.</summary>
        void RefreshLive()
        {
            string sig = radiusFactor + "|" + brightness + "|" + sunMk2Radius;
            bool glowChanged = sig != lastGlowSig;
            bool schedChanged = lastSched != sunSchedule;
            lastGlowSig = sig;
            lastSched = sunSchedule;
            if (!glowChanged && !schedChanged) return;
            if (Current.ProgramState != ProgramState.Playing || Current.Game == null) return;

            foreach (Map map in Find.Maps)
            {
                foreach (ThingDef d in defs)
                {
                    List<Thing> list = map.listerThings.ThingsOfDef(d);
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (!(list[i] is ThingWithComps t)) continue;
                        if (schedChanged) t.GetComp<CompDNDMSchedule>()?.Refresh();
                        if (glowChanged)
                        {
                            CompGlower gl = t.GetComp<CompGlower>();
                            if (gl != null && gl.Glows) gl.ForceRegister(map);
                        }
                    }
                }
            }
        }
    }
}
