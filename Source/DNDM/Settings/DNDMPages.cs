using JBFramework;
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

        /// <summary>A list on a custom page changed: re-apply that area once the window closes (the game then writes the settings file).</summary>
        internal static void ExtraChanged(DNDMModule m) => DNDMSync.MarkDirty(m);
    }
}
