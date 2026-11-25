using System.Collections.Generic;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Custom pages of the settings window for the non-numeric data: the mod exclusion lists of the Creator, Production and
    /// Zero Build (stored in the settings file, the same in every game). Each page draws its own scroll view.
    /// </summary>
    internal static class DNDMPages
    {
        static Vector2 scrollCreator, scrollProd, scrollZb;
        static float hCreator = 600f, hProd = 300f, hZb = 300f;

        internal static void DrawCreatorMods(Rect r) => Scrolled(r, ref scrollCreator, ref hCreator, l => DNDMRegistry.Get<ReplicatorModule>()?.DrawModsPage(l));
        internal static void DrawProductionMods(Rect r) => Scrolled(r, ref scrollProd, ref hProd, l => DNDMRegistry.Get<ProductionModule>()?.DrawModsPage(l));
        internal static void DrawZeroBuildMods(Rect r) => Scrolled(r, ref scrollZb, ref hZb, l => DNDMRegistry.Get<ZeroBuildModule>()?.DrawModsPage(l));

        static void Scrolled(Rect r, ref Vector2 scroll, ref float height, System.Action<Listing_Standard> body)
        {
            var view = new Rect(0f, 0f, r.width - 18f, Mathf.Max(height, r.height - 4f));
            Widgets.BeginScrollView(r, ref scroll, view);
            var l = new Listing_Standard { maxOneColumn = true };
            l.Begin(view);
            try { body(l); }
            finally
            {
                height = l.CurHeight + 20f;
                l.End();
                Widgets.EndScrollView();
            }
        }

        static List<string> lastRemoval;
        static Vector2 scrollRemoval;

        /// <summary>
        /// "Remove the mod": what removal does with and without preparing, and ONE button that prepares this save for every area at once
        /// (the per-area buttons stay on each area's page).
        /// </summary>
        internal static void DrawRemoval(Rect r)
        {
            var l = new Listing_Standard { maxOneColumn = true };
            l.Begin(r);
            l.Label("DNDM_Removal_Intro".Translate());
            l.Gap(6f);
            l.Label("DNDM_Removal_Unprepared".Translate());
            l.Gap(10f);
            bool playing = Current.ProgramState == ProgramState.Playing;
            var b = l.GetRect(36f);
            b.width = Mathf.Min(b.width, 420f);
            if (!playing)
            {
                GUI.color = Color.grey;
                Widgets.Label(b, "DNDM_Removal_NoGame".Translate());
                GUI.color = Color.white;
            }
            else if (Widgets.ButtonText(b, "DNDM_Removal_Button".Translate()))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("DNDM_Removal_Confirm".Translate(), () => lastRemoval = DNDMSave.PrepareAll(), true));
            TooltipHandler.TipRegion(b, "DNDM_Removal_Tip".Translate());
            if (lastRemoval != null)
            {
                l.Gap(10f);
                l.Label("DNDM_Removal_Done".Translate());
                var rest = l.GetRect(Mathf.Max(60f, r.height - l.CurHeight - 4f));
                string text = lastRemoval.Count == 0 ? "-" : string.Join("\n", lastRemoval);
                float h = Text.CalcHeight(text, rest.width - 18f);
                var view = new Rect(0f, 0f, rest.width - 18f, h);
                Widgets.BeginScrollView(rest, ref scrollRemoval, view);
                Widgets.Label(view, text);
                Widgets.EndScrollView();
            }
            l.End();
        }

        /// <summary>A list on a custom page changed: re-apply that area once the window closes (the game then writes the settings file).</summary>
        internal static void ExtraChanged(DNDMModule m) => DNDMSync.MarkDirty(m);
    }
}
