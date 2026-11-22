using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace DNDM
{
    /// <summary>
    /// CompGlower with (a) a live brightness multiplier from the Light settings, applied to default AND picked colours
    /// (picked colours are stored normalised, so the slider stays live) and (b) the colour picker without the
    /// ColoredLights research (settings switch).
    /// </summary>
    public class CompDNDMGlower : CompGlower
    {
        static float Bright
        {
            get
            {
                var m = LightModule.Instance;
                return m == null ? 1f : Mathf.Max(0.05f, m.brightness);
            }
        }

        public override ColorInt GlowColor
        {
            get { return base.GlowColor * Bright; }
            set { base.GlowColor = value / Bright; }
        }

        static Color32 Opaque(ColorInt c)
        {
            Color32 v = c.ProjectToColor32();
            v.a = 255;
            return v;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            var m = LightModule.Instance;
            bool unlock = m != null && m.colorPickerNoResearch && Props.colorPickerEnabled
                          && !DebugSettings.editableGlowerColors && !ResearchProjectDefOf.ColoredLights.IsFinished;
            foreach (Gizmo g in base.CompGetGizmosExtra())
            {
                if (unlock && g is Command_ColorIcon ci && ci.Disabled)
                {
                    ci.Disabled = false;
                    ci.disabledReason = null;
                    yield return ci;
                    // vanilla only yields copy/paste when the research is done -> rebuild them here
                    foreach (Gizmo extra in CopyPasteGizmos()) yield return extra;
                    continue;
                }
                yield return g;
            }
        }

        IEnumerable<Gizmo> CopyPasteGizmos()
        {
            var copy = new Command_ColorIcon();
            copy.icon = ContentFinder<Texture2D>.Get("UI/Commands/CopyColor");
            copy.defaultLabel = "CommandCopyColorLabel".Translate();
            copy.defaultDesc = "CommandCopyColorDesc".Translate();
            copy.color = Opaque(GlowColor);
            copy.action = delegate
            {
                ColorClipboard = GlowColor;
                Messages.Message("ColorCopiedSuccessfully".Translate(), MessageTypeDefOf.PositiveEvent, false);
            };
            copy.hotKey = KeyBindingDefOf.Misc4;
            yield return copy;

            bool invalid = true;
            float hue = 0f, sat = 0f;
            if (ColorClipboard.HasValue)
            {
                Color.RGBToHSV(ColorClipboard.Value.ProjectToColor32(), out hue, out sat, out float _);
                invalid = false;
            }
            var paste = new Command_ColorIcon();
            paste.icon = ContentFinder<Texture2D>.Get("UI/Commands/PasteColor");
            paste.defaultLabel = "CommandPasteColorLabel".Translate();
            paste.defaultDesc = "CommandPasteColorDesc".Translate();
            if (!invalid) paste.color = (Color32)Color.HSVToRGB(hue, sat, 1f);
            paste.Disabled = invalid;
            paste.disabledReason = "ClipboardInvalidColor".Translate();
            float h = hue, s = sat;
            paste.action = delegate
            {
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
                ApplyHueSat(this, h, s);
                foreach (object o in Find.Selector.SelectedObjectsListForReading)
                {
                    if (o == parent || !(o is ThingWithComps t)) continue;
                    foreach (CompGlower other in t.GetComps<CompGlower>())
                        if (other.Props.colorPickerEnabled) ApplyHueSat(other, h, s);
                }
                Messages.Message("ColorPastedSuccessfully".Translate(), MessageTypeDefOf.PositiveEvent, false);
            };
            paste.hotKey = KeyBindingDefOf.Misc5;
            yield return paste;
        }

        static void ApplyHueSat(CompGlower comp, float hue, float sat)
        {
            ColorInt c = comp.GlowColor;
            c.SetHueSaturation(hue, sat);
            comp.GlowColor = c;
        }
    }

    /// <summary>Heat pusher that obeys the module's heat switch and the flick switch (no fuel / power involved).</summary>
    public class CompDNDMHeatPusher : CompHeatPusher
    {
        public override bool ShouldPushHeatNow
        {
            get
            {
                var m = LightModule.Instance;
                if (m == null || !m.heat) return false;
                if (!FlickUtility.WantsToBeOn(parent)) return false;
                return base.ShouldPushHeatNow;
            }
        }
    }

    /// <summary>Torch flame that disappears when the torch is flicked off (vanilla draws it always when there is no fuel comp).</summary>
    public class CompDNDMFireOverlay : CompFireOverlay
    {
        public override void PostDraw()
        {
            if (!FlickUtility.WantsToBeOn(parent)) return;
            base.PostDraw();
        }
    }

    /// <summary>
    /// Sun lamp day/night schedule that can be switched off globally (default). Derives from CompSchedule so that
    /// FlickUtility.WantsToBeOn / the glower pick it up exactly like the vanilla comp. Never flips Allowed back and
    /// forth within one tick (that would re-register the glower and re-run the flood fill).
    /// </summary>
    public class CompDNDMSchedule : CompSchedule
    {
        static bool Active
        {
            get { var m = LightModule.Instance; return m != null && m.sunSchedule; }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad) { Refresh(); }
        public override void CompTickRare() { Refresh(); }

        public void Refresh()
        {
            if (Active) RecalculateAllowed();
            else Allowed = true;
        }
    }

    /// <summary>Ghost ring: lights show their glow ring (as vanilla); sun lamps show the plant-growing ring instead.</summary>
    public class PlaceWorker_DNDMGlowRadius : PlaceWorker
    {
        static readonly Color GlowRing = new Color(0.8f, 0.8f, 0.4f);
        static readonly Color GrowRing = new Color(0.45f, 0.9f, 0.45f);

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            if (thing != null) return;
            if (def.specialDisplayRadius > 0.1f)
            {
                GenDraw.DrawRadiusRing(center, def.specialDisplayRadius, GrowRing);
                return;
            }
            CompProperties_Glower p = def.GetCompProperties<CompProperties_Glower>();
            if (p == null) return;
            float r = p.glowRadius - 2.1f;
            if (r > 0f) GenDraw.DrawRadiusRing(center, r, GlowRing);
        }
    }
}
