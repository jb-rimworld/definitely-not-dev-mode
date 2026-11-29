using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace DNDM
{
    /// <summary>
    /// The "Devil's" architect tab (M2) and one entry per family (M1).
    ///
    /// How it works (no ResolveReferences() on any category, ever):
    ///  1. <see cref="Prepare"/> runs once, before the first category builds its designators (prefix on the private
    ///     <c>DesignationCategoryDef.ResolveDesignators</c>). Every DNDM buildable remembers its vanilla tab in
    ///     <see cref="DNDMDefExtension.vanillaTab"/>, moves to <c>DNDM_Devils</c> and gets <see cref="PlaceWorker_DNDMGate"/>.
    ///  2. The postfix on the same method swaps vanilla's Designator_Dropdown for <see cref="Designator_DNDMDropdown"/> in the
    ///     Devil's tab, sorts families into sections, and adds hidden mirror entries to the vanilla tabs. Mirrors are shown
    ///     only when "also list in vanilla tabs" is on (or the Devil's tab is switched off): a pure visibility check.
    ///  3. Areas are hidden by the gate's IsBuildDesignatorVisible, which reads <see cref="DNDMAreas.On"/>.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class DNDMArchitect
    {
        public const string TabDefName = "DNDM_Devils";
        /// <summary>The "Angel's" tab: buildings of the Angel's areas (<see cref="DNDMModule.IsAngel"/>), right of the Devil's tab.</summary>
        public const string AngelTabDefName = "DNDM_Angels";
        static bool prepared;
        static DesignationCategoryDef devils, angels;

        public static DesignationCategoryDef Devils => devils ?? (devils = DefDatabase<DesignationCategoryDef>.GetNamedSilentFail(TabDefName));
        public static DesignationCategoryDef Angels => angels ?? (angels = DefDatabase<DesignationCategoryDef>.GetNamedSilentFail(AngelTabDefName));

        /// <summary>The DNDM tab a buildable belongs to: the Angel's tab for the Angel's areas, else the Devil's tab.</summary>
        public static DesignationCategoryDef TabOf(BuildableDef d)
        {
            var ext = d?.GetModExtension<DNDMDefExtension>();
            if (ext != null && DNDMRegistry.ById(ext.category)?.IsAngel == true && Angels != null) return Angels;
            return Devils;
        }

        static bool IsDndmTab(DesignationCategoryDef c) => c != null && (c == Devils || c == Angels);

        /// <summary>The Devil's tab is in the architect menu (setting, default on).</summary>
        public static bool ShowDevilsTab => DNDMMod.Settings == null || DNDMMod.Settings.useDevilsTab;

        /// <summary>Mirror entries in the vanilla tabs are visible: setting on, or the Devil's tab is off (then they are the only way in).</summary>
        public static bool ShowInVanillaTabs => DNDMMod.Settings != null && (DNDMMod.Settings.alsoInVanillaTabs || !DNDMMod.Settings.useDevilsTab);

        static DNDMArchitect() { Prepare(); }

        static IEnumerable<BuildableDef> OwnBuildables()
        {
            foreach (var d in DefDatabase<ThingDef>.AllDefsListForReading)
                if (d.GetModExtension<DNDMDefExtension>() != null) yield return d;
            foreach (var d in DefDatabase<TerrainDef>.AllDefsListForReading)
                if (d.GetModExtension<DNDMDefExtension>() != null) yield return d;
        }

        /// <summary>Idempotent. Moves DNDM buildables into the Devil's tab and installs the area gate.</summary>
        public static void Prepare()
        {
            if (prepared || DefDatabase<ThingDef>.DefCount == 0) return;
            var tab = Devils;
            if (tab == null) { DNDMLog.Err("Architect: DesignationCategoryDef " + TabDefName + " is missing; DNDM stays in the vanilla tabs."); prepared = true; return; }
            prepared = true;
            int moved = 0;
            foreach (var d in OwnBuildables())
            {
                var ext = d.GetModExtension<DNDMDefExtension>();
                if (d.designationCategory == null) continue; // not buildable (helper defs)
                var want = TabOf(d) ?? tab;
                if (d.designationCategory != want)
                {
                    if (!IsDndmTab(d.designationCategory)) ext.vanillaTab = d.designationCategory;
                    d.designationCategory = want;
                    moved++;
                }
                AddGate(d);
            }
            DNDMLog.Msg("architect: " + moved + " buildables moved into the Devil's and Angel's tabs.");
        }

        static void AddGate(BuildableDef d)
        {
            if (d.placeWorkers == null) d.placeWorkers = new List<Type>();
            if (!d.placeWorkers.Contains(typeof(PlaceWorker_DNDMGate))) d.placeWorkers.Add(typeof(PlaceWorker_DNDMGate));
            var inst = d.PlaceWorkers; // instantiates from the type list if it was not built yet
            if (inst != null && !inst.Any(p => p is PlaceWorker_DNDMGate)) inst.Add(new PlaceWorker_DNDMGate());
        }

        // ------------------------------------------------------------------ sections in the Devil's tab

        /// <summary>Section of a def in the Devil's tab; families sort by section, then by their first uiOrder.</summary>
        static int Section(BuildableDef d)
        {
            var ext = d.GetModExtension<DNDMDefExtension>();
            string cat = ext?.category;
            if (cat == "Extras" && d is ThingDef td && td.IsDoor) return 1;
            switch (cat)
            {
                case "Walls": return 1;
                case "Floors": return 2;
                case "Furniture": return 3;
                case "Light": return 4;
                case "Temperature": return 5;
                case "Power": return 6;
                case "Defense": return 7;
                case "Replicator": return 8;
                case "Extras": return 9;
                case "Hospitality": return 10;
            }
            var m = DNDMRegistry.Modules.FirstOrDefault(x => x.Id == cat);
            return m != null ? m.ArchitectSection : 99;
        }

        static float SectionOrder(IEnumerable<BuildableDef> defs)
        {
            int sec = 99, ui = 9999;
            foreach (var d in defs) { sec = Math.Min(sec, Section(d)); ui = Math.Min(ui, (int)Mathf.Clamp(d.uiOrder, 0f, 9999f)); }
            return sec * 10000f + ui;
        }

        static BuildableDef DefOf(Designator des) => (des as Designator_Place)?.PlacingDef;

        static bool IsOwn(Designator des) => DefOf(des)?.GetModExtension<DNDMDefExtension>() != null;

        /// <summary>Elements in tier order (uiOrder, then load order).</summary>
        static List<Designator> Sorted(IEnumerable<Designator> els)
            => els.Select((e, i) => (e, i)).OrderBy(x => DefOf(x.e)?.uiOrder ?? 0).ThenBy(x => x.i).Select(x => x.e).ToList();

        internal static void AfterResolve(DesignationCategoryDef cat)
        {
            var tab = Devils;
            if (tab == null || cat == null) return;
            List<Designator> list = cat.AllResolvedDesignators;
            if (cat == tab || (Angels != null && cat == Angels))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is Designator_Dropdown dd && !(dd is Designator_DNDMDropdown) && dd.Elements.Count > 0 && dd.Elements.All(IsOwn))
                    {
                        var mine = new Designator_DNDMDropdown(false);
                        foreach (var e in Sorted(dd.Elements)) mine.Add(e);
                        mine.SetActiveDesignator(mine.Elements[0], false);
                        mine.Order = SectionOrder(mine.Elements.Select(DefOf));
                        list[i] = mine;
                    }
                    else if (IsOwn(list[i]) && !(list[i] is Designator_Dropdown))
                    {
                        // vanilla's Designator_Build answers Order with the def's uiOrder (a setter does nothing), so a single entry
                        // would sort before every family; our subclass keeps the section order
                        if (list[i].GetType() == typeof(Designator_Build) && DefOf(list[i]) is BuildableDef bd)
                            list[i] = new Designator_DNDMBuild(bd, SectionOrder(new[] { bd }));
                        else list[i].Order = SectionOrder(new[] { DefOf(list[i]) });
                    }
                }
                return;
            }
            // vanilla tab: hidden mirrors of the DNDM entries that used to live here
            var own = OwnBuildables().Where(d => d.GetModExtension<DNDMDefExtension>().vanillaTab == cat && d.designationCategory == tab).ToList();   // Angel's things have no vanilla tab: no mirrors
            if (own.Count == 0) return;
            var groups = new Dictionary<DesignatorDropdownGroupDef, Designator_DNDMDropdown>();
            foreach (var d in own)
            {
                if (!d.canGenerateDefaultDesignator) continue;
                // Singles get a one-element mirror dropdown too: the inner Designator_Build keeps its normal Visible, so the
                // vanilla "build copy" lookup (BuildCopyCommandUtility, first match over all tabs) still works with mirrors off.
                if (d.designatorDropdown != null)
                {
                    if (!groups.TryGetValue(d.designatorDropdown, out var g))
                    {
                        g = new Designator_DNDMDropdown(true) { Order = d.uiOrder };
                        groups[d.designatorDropdown] = g;
                        list.Add(g);
                    }
                    g.Add(new Designator_Build(d));
                }
                else
                {
                    var single = new Designator_DNDMDropdown(true) { Order = d.uiOrder };
                    single.Add(new Designator_Build(d));
                    list.Add(single);
                }
            }
            foreach (var g in groups.Values)
            {
                var els = Sorted(g.Elements);
                g.Elements.Clear();
                foreach (var e in els) g.Add(e);
                if (els.Count > 0) g.SetActiveDesignator(els[0], false);
            }
        }

        // ------------------------------------------------------------------ tab button on/off

        static MethodInfo cacheDesPanels;

        /// <summary>Re-reads the tab list of the open architect window (after the "Devil's tab" setting changed). No def is touched.</summary>
        public static void RefreshTabs()
        {
            try
            {
                if (Current.ProgramState != ProgramState.Playing) return;
                var win = MainButtonDefOf.Architect?.TabWindow as MainTabWindow_Architect;
                if (win == null) return;
                if (cacheDesPanels == null) cacheDesPanels = AccessTools.Method(typeof(MainTabWindow_Architect), "CacheDesPanels");
                cacheDesPanels?.Invoke(win, null);
            }
            catch (Exception e) { DNDMLog.Warn("Architect: tab refresh failed (" + e.Message + "); takes effect after a restart."); }
        }
    }

    [HarmonyPatch]
    static class Patch_ResolveDesignators
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(DesignationCategoryDef), "ResolveDesignators");
            if (target == null) DNDMLog.Warn("Architect: DesignationCategoryDef.ResolveDesignators not found; DNDM keeps the vanilla dropdowns.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static void Prefix() => DNDMArchitect.Prepare();

        static void Postfix(DesignationCategoryDef __instance)
        {
            try { DNDMArchitect.AfterResolve(__instance); }
            catch (Exception e) { DNDMLog.Err("Architect: " + __instance?.defName + ": " + e); }
        }
    }

    /// <summary>Removes the Devil's tab button while the setting "Devil's tab" is off (the mirrors in the vanilla tabs take over).</summary>
    [HarmonyPatch]
    static class Patch_ArchitectCacheDesPanels
    {
        static MethodBase target;
        static AccessTools.FieldRef<MainTabWindow_Architect, List<ArchitectCategoryTab>> panels;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(MainTabWindow_Architect), "CacheDesPanels");
            if (AccessTools.Field(typeof(MainTabWindow_Architect), "desPanelsCached") != null)
                panels = AccessTools.FieldRefAccess<MainTabWindow_Architect, List<ArchitectCategoryTab>>("desPanelsCached");
            if (target == null || panels == null) DNDMLog.Warn("Architect: MainTabWindow_Architect.CacheDesPanels not found; the Devil's tab cannot be hidden.");
            return target != null && panels != null;
        }

        static MethodBase TargetMethod() => target;

        static void Postfix(MainTabWindow_Architect __instance)
        {
            if (DNDMArchitect.ShowDevilsTab) return;
            var tab = DNDMArchitect.Devils;
            panels(__instance)?.RemoveAll(p => p.def == tab);
        }
    }

    /// <summary>
    /// A single (family-less) Devil's building in the Devil's tab: vanilla's build designator with the section order of the tab.</summary>
    public class Designator_DNDMBuild : Designator_Build
    {
        readonly float order;
        public Designator_DNDMBuild(BuildableDef def, float order) : base(def) { this.order = order; }
        public override float Order => order;
    }

    /// <summary>
    /// One architect entry for a family in the Devil's tab (sorted, sectioned) or a mirror entry in a vanilla tab (shown only
    /// when "also list in vanilla tabs" is on). Tier pick = vanilla's menu; the material menu after it comes from JB Framework.
    /// </summary>
    public class Designator_DNDMDropdown : Designator_Dropdown
    {
        public readonly bool mirror;

        public Designator_DNDMDropdown(bool mirror) { this.mirror = mirror; }

        public override bool Visible => (!mirror || DNDMArchitect.ShowInVanillaTabs) && base.Visible;

        static AccessTools.FieldRef<Designator_Dropdown, bool> chosenRef;
        static bool chosenTried;

        /// <summary>
        /// Until a tier was picked the entry shows the family's name ("Devil's Wall...") instead of vanilla's "first element + ...",
        /// which for a stuffed first element read "Devil's Wall Mk. I......". After a pick: the picked tier, as vanilla does.
        /// </summary>
        public override string Label
        {
            get
            {
                if (Elements.Count > 1 && (Elements[0] as Designator_Place)?.PlacingDef?.designatorDropdown is DesignatorDropdownGroupDef g && !g.label.NullOrEmpty() && !Chosen)
                    return g.LabelCap + "...";
                return base.Label;
            }
        }

        /// <summary>The family's own summary (its group description) until a tier was picked; vanilla shows the first member's text.</summary>
        public override string Desc
        {
            get
            {
                if (Elements.Count > 1 && !Chosen && (Elements[0] as Designator_Place)?.PlacingDef?.designatorDropdown is DesignatorDropdownGroupDef g && !g.description.NullOrEmpty())
                    return g.description;
                return base.Desc;
            }
        }

        bool Chosen
        {
            get
            {
                if (!chosenTried)
                {
                    chosenTried = true;
                    try { if (AccessTools.Field(typeof(Designator_Dropdown), "activeDesignatorSet") != null) chosenRef = AccessTools.FieldRefAccess<Designator_Dropdown, bool>("activeDesignatorSet"); }
                    catch { chosenRef = null; }
                }
                return chosenRef != null && chosenRef(this);
            }
        }

        public override void ProcessInput(Event ev)
        {
            var visible = Elements.Where(e => e.Visible).ToList();
            if (visible.Count == 1)
            {
                // one-element entry (mirrored single): no menu, act at once
                if (!CheckCanInteract()) return;
                SetActiveDesignator(visible[0]);
                if (KitMaterialMenu.IsStuffed(visible[0])) KitMaterialMenu.Open((Designator_Build)visible[0]);
                else { CurActivateSound?.PlayOneShotOnCamera(); Find.DesignatorManager.Select(visible[0]); }
                return;
            }
            // Tier menu = vanilla's dropdown menu (icons included); for a stuffed tier the framework's material menu follows
            // (KitMaterialMenu.AfterDropdownPick, registered in DNDMSettingsSetup): fixes B1 in one shared place.
            base.ProcessInput(ev);
        }
    }
}
