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

        const string EditGroup = "light";

        public override void Apply()
        {
            if (defs == null) OnDefsLoaded();
            radiusFactor = Mathf.Clamp(radiusFactor, 0.1f, 5f);
            brightness = Mathf.Clamp(brightness, 0.05f, 10f);
            heatFactor = Mathf.Clamp(heatFactor, 0f, 20f);
            sunMk2Radius = Mathf.Clamp(sunMk2Radius, 3f, 38f);

            DNDMEdits.Ed?.Restore(EditGroup);   // the XML values are back; every value below is computed from them
            foreach (ThingDef d in defs)
            {
                CompProperties_Glower g = d.GetCompProperties<CompProperties_Glower>();
                if (g != null)
                {
                    float origRadius = g.glowRadius, origOver = g.overlightRadius;
                    bool origPicker = g.colorPickerEnabled;
                    float radius, over = origOver;
                    if (d.defName == SunMk2)
                    {
                        // fully lit (plants grow) up to ol; weak glow beyond; never above the engine limit
                        over = sunMk2Radius;
                        radius = Mathf.Min(MaxGlow, over + Mathf.Max(7f, over * 0.6f));
                    }
                    else
                    {
                        radius = Mathf.Clamp(origRadius * radiusFactor, 1f, MaxGlow);
                        if (origOver > 0f) over = Mathf.Clamp(origOver * radiusFactor, 1f, radius - 1f);
                    }
                    DNDMEdits.Comp<CompProperties_Glower>(d, "glowRadius", radius, EditGroup);
                    DNDMEdits.Comp<CompProperties_Glower>(d, "overlightRadius", over, EditGroup);
                    DNDMEdits.Comp<CompProperties_Glower>(d, "colorPickerEnabled", origPicker && colorPicker, EditGroup);
                    if (g.overlightRadius > 0f)
                        d.specialDisplayRadius = Mathf.Max(0.5f, 0.95f * (g.overlightRadius - 1f) + 0.1f); // matches vanilla 7 -> 5.8
                }

                CompProperties_HeatPusher h = d.GetCompProperties<CompProperties_HeatPusher>();
                if (h != null)
                    DNDMEdits.Comp<CompProperties_HeatPusher>(d, "heatPerSecond", h.heatPerSecond * (heat ? heatFactor : 0f), EditGroup);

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
