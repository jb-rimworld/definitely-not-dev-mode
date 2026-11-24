using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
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
        static bool prepared;
        static DesignationCategoryDef devils;

        public static DesignationCategoryDef Devils => devils ?? (devils = DefDatabase<DesignationCategoryDef>.GetNamedSilentFail(TabDefName));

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
                if (d.designationCategory != tab)
                {
                    ext.vanillaTab = d.designationCategory;
                    d.designationCategory = tab;
                    moved++;
                }
                AddGate(d);
            }
            TierSwap.InstallComps();
            DNDMLog.Msg("architect: " + moved + " buildables in the Devil's tab.");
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
            if (cat == tab)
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
                        list[i].Order = SectionOrder(new[] { DefOf(list[i]) });
                    }
                }
                return;
            }
            // vanilla tab: hidden mirrors of the DNDM entries that used to live here
            var own = OwnBuildables().Where(d => d.GetModExtension<DNDMDefExtension>().vanillaTab == cat && d.designationCategory == tab).ToList();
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
    /// One architect entry for a family. Tier pick first; for a stuffed tier the material menu follows at once (fixes B1:
    /// vanilla's dropdown never opens Designator_Build's material menu). Families without stuff keep the vanilla menu.
    /// </summary>
    public class Designator_DNDMDropdown : Designator_Dropdown
    {
        public readonly bool mirror;
        static AccessTools.FieldRef<Designator_Dropdown, Designator> activeRef;

        public Designator_DNDMDropdown(bool mirror) { this.mirror = mirror; }

        public override bool Visible => (!mirror || DNDMArchitect.ShowInVanillaTabs) && base.Visible;

        static Designator Active(Designator_Dropdown dd)
        {
            if (activeRef == null) activeRef = AccessTools.FieldRefAccess<Designator_Dropdown, Designator>("activeDesignator");
            return activeRef(dd);
        }

        static bool Stuffed(Designator d) => d is Designator_Build b && b.PlacingDef is ThingDef td && td.MadeFromStuff;

        public override void ProcessInput(Event ev)
        {
            var visible = Elements.Where(e => e.Visible).ToList();
            if (visible.Count == 1)
            {
                // one-element entry (mirrored single): no menu, act at once
                if (!CheckCanInteract()) return;
                SetActiveDesignator(visible[0]);
                if (Stuffed(visible[0])) DNDMMaterialMenu.Open((Designator_Build)visible[0]);
                else { CurActivateSound?.PlayOneShotOnCamera(); Find.DesignatorManager.Select(visible[0]); }
                return;
            }
            if (!Elements.Any(Stuffed)) { base.ProcessInput(ev); return; }
            if (!CheckCanInteract()) return;
            var opts = new List<FloatMenuOption>();
            foreach (var des in Elements)
            {
                if (!des.Visible) continue;
                Designator local = des;
                Action pick = () =>
                {
                    SetActiveDesignator(local);
                    if (Stuffed(local)) DNDMMaterialMenu.Open((Designator_Build)local);
                    else
                    {
                        CurActivateSound?.PlayOneShotOnCamera();
                        Find.DesignatorManager.Select(local);
                    }
                };
                var place = des as Designator_Place;
                if (place?.icon is Texture2D tex)
                {
                    var o = new FloatMenuOption(des.LabelCap, pick, tex, place.IconDrawColor);
                    if (place.PlacingDef is TerrainDef) o.iconTexCoords = Widgets.CroppedTerrainTextureRect(tex);
                    opts.Add(o);
                }
                else opts.Add(new FloatMenuOption(des.LabelCap, pick));
            }
            if (opts.Count == 0) return;
            Find.WindowStack.Add(new FloatMenu(opts));
            var active = Active(this);
            if (active != null) Find.DesignatorManager.Select(active);
        }
    }

    /// <summary>
    /// Material menu for Devil's walls and doors (M3: "always offered"). Lists every material on the map first, like vanilla;
    /// when the map has none, or under "Other materials", the remaining allowed materials, marked "none on the map"
    /// (the blueprint then waits for one unit, as it says). Never silently falls back to a default.
    /// </summary>
    public static class DNDMMaterialMenu
    {
        static AccessTools.FieldRef<Designator_Build, bool> writeStuffRef;
        static bool writeStuffTried;

        static void MarkChosen(Designator_Build des)
        {
            if (!writeStuffTried)
            {
                writeStuffTried = true;
                if (AccessTools.Field(typeof(Designator_Build), "writeStuff") != null)
                    writeStuffRef = AccessTools.FieldRefAccess<Designator_Build, bool>("writeStuff");
            }
            if (writeStuffRef != null) writeStuffRef(des) = true;
        }

        static float Commonality(ThingDef s) => s.stuffProps?.commonality ?? 0f;

        public static void Open(Designator_Build des)
        {
            var def = des.PlacingDef as ThingDef;
            Map map = Find.CurrentMap;
            if (def == null || map == null) return;
            var all = GenStuff.AllowedStuffsFor(def).ToList();
            var onMap = all.Where(s => map.listerThings.ThingsOfDef(s).Count > 0)
                .OrderByDescending(Commonality).ThenBy(s => s.BaseMarketValue).ToList();
            var rest = all.Where(s => !onMap.Contains(s)).OrderByDescending(Commonality).ThenBy(s => s.BaseMarketValue).ToList();
            var opts = new List<FloatMenuOption>();
            foreach (var s in onMap) opts.Add(Option(des, def, s, false));
            if (onMap.Count == 0) foreach (var s in rest) opts.Add(Option(des, def, s, true));
            else if (rest.Count > 0)
                opts.Add(new FloatMenuOption("DNDM_Material_Other".Translate(rest.Count), () =>
                    Find.WindowStack.Add(new FloatMenu(rest.Select(s => Option(des, def, s, true)).ToList()))));
            if (opts.Count == 0) { Messages.Message("NoStuffsToBuildWith".Translate(), MessageTypeDefOf.RejectInput, false); return; }
            Find.WindowStack.Add(new FloatMenu(opts) { onCloseCallback = () => MarkChosen(des) });
            Find.DesignatorManager.Select(des);
        }

        static FloatMenuOption Option(Designator_Build des, ThingDef def, ThingDef stuff, bool none)
        {
            string label = GenLabel.ThingLabel(def, stuff).CapitalizeFirst();
            if (none) label += " " + "DNDM_Material_NoneOnMap".Translate();
            return new FloatMenuOption(label, () =>
            {
                des.SetStuffDef(stuff);
                MarkChosen(des);
                SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                Find.DesignatorManager.Select(des);
            }, stuff);
        }
    }
}
