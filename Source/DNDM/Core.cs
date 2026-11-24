using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Marks a def as belonging to a DNDM module (category = module Id, e.g. "Light").</summary>
    public class DNDMDefExtension : DefModExtension
    {
        public string category;
        /// <summary>0 = not tiered, otherwise 1..3 (Mk. I..III); the tier factor comes from the settings.</summary>
        public int tier;
        /// <summary>Counts for nothing in colony wealth / raid points (MarketValue forced to 0).</summary>
        public bool zeroWealth = true;
        /// <summary>Runtime only: the vanilla architect tab the def was in before it moved to the Devil's tab (for the mirror entries).</summary>
        [Unsaved(false)] public DesignationCategoryDef vanillaTab;
    }

    /// <summary>Persistent restore-points so Apply() can run repeatedly without compounding changes.</summary>
    public static class Orig
    {
        sealed class RefKeyComparer : IEqualityComparer<(object owner, string key)>
        {
            public bool Equals((object owner, string key) a, (object owner, string key) b) => ReferenceEquals(a.owner, b.owner) && a.key == b.key;
            public int GetHashCode((object owner, string key) k) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(k.owner) * 31 + (k.key?.GetHashCode() ?? 0);
        }
        static readonly Dictionary<(object owner, string key), object> store = new Dictionary<(object owner, string key), object>(new RefKeyComparer());
        /// <summary>Returns the value first seen for (owner,key); records <paramref name="current"/> on first call.</summary>
        public static T Remember<T>(object owner, string key, T current)
        {
            var k = (owner, key);
            if (!store.TryGetValue(k, out var v)) { store[k] = current; return current; }
            return (T)v;
        }
    }

    public static class DNDMLog
    {
        public static void Msg(string m) => Log.Message("[DNDM] " + m);
        public static void Warn(string m) => Log.Warning("[DNDM] " + m);
        public static void Err(string m) => Log.Error("[DNDM] " + m);
    }

    /// <summary>
    /// One feature area (Light, Power, Replicator, ...). Subclasses are discovered by reflection and need a public
    /// parameterless constructor. They own their settings fields: save them in <see cref="ExposeData"/> with keys
    /// prefixed by <see cref="Id"/>, draw them in <see cref="DrawSettings"/>, and (re)apply them in <see cref="Apply"/>.
    /// </summary>
    public abstract class DNDMModule
    {
        /// <summary>Short id; equals DNDMDefExtension.category of the defs this module owns, e.g. "Light".</summary>
        public abstract string Id { get; }
        /// <summary>Keyed translation key of the settings tab label.</summary>
        public virtual string LabelKey => "DNDM_Tab_" + Id;
        /// <summary>Sort order in the settings tabs.</summary>
        public virtual int Order => 100;
        /// <summary>Master switch (area on/off, read through <see cref="DNDMAreas.On"/>). When false the module's buildables are hidden in the architect menu; standing ones keep working.</summary>
        public bool enabled = true;
        /// <summary>False when the module needs something that is not there (another mod): it is then not registered at all (no tab, no settings, no Apply).</summary>
        public virtual bool Available => true;
        /// <summary>Sub area of one of this module's defs ("InstantDoor"), or null. Read by <see cref="DNDMAreas"/>.</summary>
        public virtual string SubAreaOf(Def d) => null;
        /// <summary>Whether a sub area is switched on (the module itself is checked by <see cref="DNDMAreas.On"/>).</summary>
        public virtual bool SubAreaOn(string sub) => true;
        /// <summary>Section in the Devil's architect tab for modules the core does not know yet (new areas sort after the old ones).</summary>
        public virtual int ArchitectSection => 20 + Order / 100;

        public virtual void ExposeData() { }
        public virtual void DrawSettings(Listing_Standard list) { }
        /// <summary>Called once when all defs are loaded (before the first Apply). Resolve defs, cache things here.</summary>
        public virtual void OnDefsLoaded() { }
        /// <summary>Apply current settings to defs/comps. Must be idempotent (use <see cref="Orig"/> to restore baselines).</summary>
        public virtual void Apply() { }

        public IEnumerable<BuildableDef> OwnedDefs()
        {
            foreach (var d in DefDatabase<ThingDef>.AllDefs)
                if (Owns(d)) yield return d;
            foreach (var d in DefDatabase<TerrainDef>.AllDefs)
                if (Owns(d)) yield return d;
        }
        public bool Owns(Def d) => d.GetModExtension<DNDMDefExtension>()?.category == Id;

        /// <summary>Settings helper: a checkbox with translated label (key) and optional tooltip key (key + "_Tip").</summary>
        protected static void Check(Listing_Standard l, string key, ref bool value)
        {
            l.CheckboxLabeled(key.Translate(), ref value, (key + "_Tip").CanTranslate() ? (key + "_Tip").Translate().ToString() : null);
        }

        /// <summary>Settings helper: labelled float slider; shows "label: value".</summary>
        protected static void Slider(Listing_Standard l, string key, ref float value, float min, float max, string format = "0.##")
        {
            l.Label(key.Translate() + ": " + value.ToString(format));
            value = l.Slider(value, min, max);
        }
    }

    public static class DNDMRegistry
    {
        public static List<DNDMModule> Modules = new List<DNDMModule>();
        static bool built;
        public static void Build()
        {
            if (built) return;
            built = true;
            foreach (var t in typeof(DNDMRegistry).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(DNDMModule).IsAssignableFrom(t)))
            {
                try { var m = (DNDMModule)Activator.CreateInstance(t); if (m.Available) Modules.Add(m); }
                catch (Exception e) { DNDMLog.Err("Module " + t.Name + " failed to construct: " + e); }
            }
            Modules.Sort((a, b) => a.Order.CompareTo(b.Order));
        }
        public static T Get<T>() where T : DNDMModule => Modules.OfType<T>().FirstOrDefault();
    }

    public class DNDMSettings : ModSettings
    {
        /// <summary>Tier factors for Mk. I / II / III (vanilla = 1). Defaults: x3, x10, x100.</summary>
        public float[] tierFactor = { 3f, 10f, 100f };
        public bool showFlavor = true;
        /// <summary>M2: DNDM entries live in their own architect tab "Devil's" (default on).</summary>
        public bool useDevilsTab = true;
        /// <summary>M2: also list the entries in the vanilla tabs they used to be in (default off). Forced on while the Devil's tab is off.</summary>
        public bool alsoInVanillaTabs = false;

        public float Tier(int tier) => tier >= 1 && tier <= 3 ? tierFactor[tier - 1] : 1f;

        public override void ExposeData()
        {
            for (int i = 0; i < 3; i++) Scribe_Values.Look(ref tierFactor[i], "tierFactor" + (i + 1), new[] { 3f, 10f, 100f }[i]);
            Scribe_Values.Look(ref showFlavor, "showFlavor", true);
            Scribe_Values.Look(ref useDevilsTab, "useDevilsTab", true);
            Scribe_Values.Look(ref alsoInVanillaTabs, "alsoInVanillaTabs", false);
            foreach (var m in DNDMRegistry.Modules)
            {
                Scribe_Values.Look(ref m.enabled, m.Id + "_enabled", true);
                try { m.ExposeData(); } catch (Exception e) { DNDMLog.Err("ExposeData " + m.Id + ": " + e.Message); }
            }
            base.ExposeData();
        }
    }

    public class DNDMMod : Mod
    {
        public static DNDMSettings Settings;
        public static Harmony Harmony;
        string tab = "General";
        Vector2 scroll;
        float viewHeight = 600f;

        public DNDMMod(ModContentPack pack) : base(pack)
        {
            DNDMRegistry.Build();
            Settings = GetSettings<DNDMSettings>();
            Harmony = new Harmony("juliusberger00.definitelynotdevmode");
            try { Harmony.PatchAll(typeof(DNDMMod).Assembly); }
            catch (Exception e) { DNDMLog.Err("Harmony.PatchAll failed: " + e); }
        }

        public override string SettingsCategory() => "Definitely Not Dev Mode";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Small;
            var left = new Rect(inRect.x, inRect.y, 170f, inRect.height);
            var right = new Rect(inRect.x + 180f, inRect.y, inRect.width - 180f, inRect.height);
            var tabs = new List<(string id, string label)> { ("General", "DNDM_Tab_General".Translate()) };
            tabs.AddRange(DNDMRegistry.Modules.Select(m => (m.Id, m.LabelKey.Translate().ToString())));
            float y = left.y;
            foreach (var (id, label) in tabs)
            {
                var r = new Rect(left.x, y, left.width, 28f);
                if (tab == id) Widgets.DrawHighlight(r);
                if (Widgets.ButtonText(r, label)) { tab = id; scroll = Vector2.zero; viewHeight = 600f; }
                y += 30f;
            }
            var view = new Rect(0f, 0f, right.width - 18f, viewHeight);
            Widgets.BeginScrollView(right, ref scroll, view);
            var list = new Listing_Standard { maxOneColumn = true };
            list.Begin(view);
            try
            {
                if (tab == "General") DrawGeneral(list);
                else
                {
                    var m = DNDMRegistry.Modules.FirstOrDefault(x => x.Id == tab);
                    if (m != null)
                    {
                        list.CheckboxLabeled("DNDM_ModuleEnabled".Translate(), ref m.enabled, "DNDM_ModuleEnabled_Tip".Translate());
                        list.GapLine();
                        m.DrawSettings(list);
                    }
                }
            }
            catch (Exception e) { DNDMLog.Warn("Settings tab " + tab + ": " + e.Message); }
            finally
            {
                viewHeight = Mathf.Max(list.CurHeight + 20f, 100f);
                list.End();
                Widgets.EndScrollView();
            }
        }

        void DrawGeneral(Listing_Standard l)
        {
            l.Label("DNDM_General_Intro".Translate());
            l.GapLine();
            l.Label("DNDM_General_Tiers".Translate());
            for (int i = 0; i < 3; i++)
            {
                l.Label("Mk. " + new[] { "I", "II", "III" }[i] + ": x" + Settings.tierFactor[i].ToString("0.#"));
                Settings.tierFactor[i] = Mathf.Round(l.Slider(Settings.tierFactor[i], 1f, 1000f));
            }
            l.GapLine();
            l.CheckboxLabeled("DNDM_General_UseDevilsTab".Translate(), ref Settings.useDevilsTab, "DNDM_General_UseDevilsTab_Tip".Translate());
            l.CheckboxLabeled("DNDM_General_AlsoVanillaTabs".Translate(), ref Settings.alsoInVanillaTabs, "DNDM_General_AlsoVanillaTabs_Tip".Translate());
            l.Label("DNDM_General_BuildRule".Translate());
            l.GapLine();
            if (l.ButtonText("DNDM_ReapplyNow".Translate())) DNDMApply.All();
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
            if (Current.ProgramState == ProgramState.Playing || DefDatabase<ThingDef>.DefCount > 0) DNDMApply.All();
            DNDMArchitect.RefreshTabs();
        }
    }

    [StaticConstructorOnStartup]
    public static class DNDMApply
    {
        static DNDMApply()
        {
            DNDMRegistry.Build();
            foreach (var m in DNDMRegistry.Modules)
            {
                try { m.OnDefsLoaded(); } catch (Exception e) { DNDMLog.Err("OnDefsLoaded " + m.Id + ": " + e); }
            }
            All();
            DNDMAreas.Verify();
            DNDMLog.Msg("loaded " + DNDMRegistry.Modules.Count + " modules: " + string.Join(", ", DNDMRegistry.Modules.Select(m => m.Id)));
        }

        public static void All()
        {
            foreach (var m in DNDMRegistry.Modules)
            {
                // Visibility is not handled here any more: PlaceWorker_DNDMGate asks DNDMAreas.On per designator (B2).
                try { if (m.enabled) m.Apply(); }
                catch (Exception e) { DNDMLog.Err("Apply " + m.Id + ": " + e); }
            }
        }
    }

    /// <summary>Forces market value (and thus colony wealth / raid points) of DNDM things to 0.</summary>
    public class StatPart_DNDMZeroWealth : StatPart
    {
        /// <summary>Master switch (settings): when false DNDM things count for wealth like normal things.</summary>
        public static bool Active = true;

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (Active && req.Def is Def d && d.GetModExtension<DNDMDefExtension>() is DNDMDefExtension ext && ext.zeroWealth) val = 0f;
        }
        public override string ExplanationPart(StatRequest req)
            => req.Def is Def d && d.GetModExtension<DNDMDefExtension>()?.zeroWealth == true ? "DNDM_ZeroWealth".Translate().ToString() : null;
    }

    [StaticConstructorOnStartup]
    static class InstallZeroWealth
    {
        static InstallZeroWealth()
        {
            foreach (var stat in new[] { StatDefOf.MarketValue, StatDefOf.MarketValueIgnoreHp })
            {
                if (stat.parts == null) stat.parts = new List<StatPart>();
                if (!stat.parts.Any(p => p is StatPart_DNDMZeroWealth))
                    stat.parts.Add(new StatPart_DNDMZeroWealth { parentStat = stat });
            }
        }
    }
}
