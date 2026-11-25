#if JB_TESTS
// dndm.eye: a player's first look on a fresh colony with defaults: the Devil's tab of the architect (screenshot, every entry with an icon,
// a label and a description, in which order) and the mod's settings window on its Overview page (screenshot).
//   JB_UI_SHOTS=1 JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.eye <label>
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class EyeSuite : KitTestSuite
    {
        public override string Name => "dndm.eye";
        public override bool ExplicitOnly => true;
        public override int MaxTicks => 6000;

        public override IEnumerable<int> Run(TestContext t)
        {
            foreach (var w in Find.WindowStack.Windows.Where(w => !(w is ImmediateWindow)).ToList()) w.Close(false);
            var tab = DNDMArchitect.Devils;
            t.Check(tab != null, "the Devil's tab exists");
            if (tab == null) yield break;
            var entries = tab.AllResolvedDesignators.Where(d => d.Visible).ToList();
            var bad = entries.Where(d => d.icon == null || d.icon == BaseContent.BadTex || d.Label.NullOrEmpty() || d.Desc.NullOrEmpty()).Select(d => d.Label ?? "?").ToList();
            t.Check(bad.Count == 0, entries.Count + " entries, each with an icon, a label and a description" + (bad.Count > 0 ? " (missing: " + string.Join(", ", bad) + ")" : ""));
            t.Note("order: " + string.Join(" | ", entries.Select(d => d.Label)));

            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Architect, false);
            foreach (var y in t.Frames(3)) yield return y;
            var arch = MainButtonDefOf.Architect.TabWindow as MainTabWindow_Architect;
            var panels = AccessTools.Field(typeof(MainTabWindow_Architect), "desPanelsCached")?.GetValue(arch) as List<ArchitectCategoryTab>;
            var mine = panels?.FirstOrDefault(p => p.def == tab);
            t.Check(mine != null, "the architect lists the Devil's tab (" + panels?.Count + " tabs)");
            if (arch != null && mine != null) arch.selectedDesPanel = mine;
            foreach (var y in t.Frames(6)) yield return y;
            Shot(t, "dndm_eye_architect_devils");
            foreach (var y in t.Frames(2)) yield return y;
            Find.MainTabsRoot.EscapeCurrentTab(false);

            var dlg = new Dialog_ModSettings(K.Mod) { forcePause = false };
            Find.WindowStack.Add(dlg);
            foreach (var y in t.Frames(8)) yield return y;
            t.Check(dlg.IsOpen, "the settings window opens");
            Shot(t, "dndm_eye_settings_overview");
            foreach (var y in t.Frames(2)) yield return y;
            dlg.Close(false);
        }
    }
}
#endif
