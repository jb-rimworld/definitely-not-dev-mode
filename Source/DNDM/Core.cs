using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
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

    /// <summary>
    /// DNDM's reversible def edits through the framework's shared ledger (<see cref="KitDefEdits"/>): an area restores its group and
    /// sets the new values from the originals, so <see cref="DNDMModule.Apply"/> can run repeatedly without compounding changes.
    /// </summary>
    public static class DNDMEdits
    {
        static KitDefEdits ed;
        /// <summary>The edit book of DNDM (null only before the framework created the mod).</summary>
        public static KitDefEdits Ed { get { if (ed == null && DNDMMod.K != null) ed = KitDefEdits.For(DNDMMod.K); return ed; } }

        /// <summary>Sets a field of the first comp of type <typeparamref name="T"/>; logs once when the framework refuses it.</summary>
        public static void Comp<T>(ThingDef def, string field, object value, string group) where T : CompProperties
        {
            var e = Ed;
            if (def == null || e == null) return;
            if (!e.SetComp<T>(def, field, value, group)) DNDMLog.Warn("could not set " + typeof(T).Name + "." + field + " of " + def.defName);
        }
    }

    /// <summary>Small text helpers for numbers in player texts.</summary>
    public static class DNDMText
    {
        /// <summary>A number with the decimal separator of the game's language (German "1,6", English "1.6").</summary>
        public static string Dec(float v, string format)
        {
            string s = v.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            string lang = LanguageDatabase.activeLanguage?.folderName ?? "";
            return lang.StartsWith("German") ? s.Replace('.', ',') : s;
        }

        /// <summary>"1 tick" / "45 ticks" in the game's language.</summary>
        public static string Ticks(int n) => n == 1 ? "DNDM_Tick1".Translate().Resolve() : "DNDM_TickN".Translate(n).Resolve();
    }

    /// <summary>The mod's log: goes to the framework log of DNDM (own file; info lines reach the game log only with "Detailed log").</summary>
    public static class DNDMLog
    {
        static KitLog L => DNDMMod.K?.Log;
        public static void Msg(string m) { if (L != null) L.Info("DNDM", m); else Log.Message("[DNDM] " + m); }
        public static void Warn(string m) { if (L != null) L.Warn("DNDM", m); else Log.Warning("[DNDM] " + m); }
        public static void Err(string m) { if (L != null) L.Error("DNDM", m); else Log.Error("[DNDM] " + m); }
    }

    /// <summary>
    /// One feature area (Light, Power, Replicator, ...) = one section of the settings window (<see cref="SectionId"/>).
    /// Subclasses are discovered by reflection and need a public parameterless constructor. Their settings fields are plain
    /// fields that the framework fills (<see cref="DNDMSync"/>, registrations in DNDMSettingsTable.g.cs); <see cref="Apply"/>
    /// (re)applies them to defs.
    /// </summary>
    public abstract class DNDMModule
    {
        /// <summary>Short id; equals DNDMDefExtension.category of the defs this module owns, e.g. "Light".</summary>
        public abstract string Id { get; }
        /// <summary>Sort order of the areas.</summary>
        public virtual int Order => 100;
        /// <summary>The framework section of this area (storage key: never rename).</summary>
        public virtual string SectionId => Id.ToLowerInvariant();
        /// <summary>False for rule areas without buildings (Production, ZeroBuild, Wealth): for them "off" always means off.</summary>
        public virtual bool HasBuildables => true;
        /// <summary>
        /// The area does its work right now: switched on, or switched off while "switched-off areas also stop working" is off
        /// (then only new buildings are hidden; what stands keeps working). Rule areas: only when on.
        /// </summary>
        public bool Works => DNDMAreas.Works(Id);
        /// <summary>False when the module needs something that is not there (a DLC or another mod): its section is shown as "needs X".</summary>
        public virtual bool Available => true;
        /// <summary>Sub area of one of this module's defs ("InstantDoor"), or null. Read by <see cref="DNDMAreas"/>.</summary>
        public virtual string SubAreaOf(Def d) => null;
        /// <summary>Whether a sub area (family) is switched on (the module itself is checked by <see cref="DNDMAreas.On"/>).</summary>
        public virtual bool SubAreaOn(string sub) => true;
        /// <summary>Section in the Devil's architect tab for modules the core does not know yet (new areas sort after the old ones).</summary>
        public virtual int ArchitectSection => 20 + Order / 100;
        /// <summary>True for the Angel's areas: their buildings sit in the "Angel's" architect tab and use the Angel's tier factors.</summary>
        public virtual bool IsAngel => false;

        /// <summary>Called once when all defs are loaded (before the first Apply). Resolve defs, cache things here.</summary>
        public virtual void OnDefsLoaded() { }
        /// <summary>Apply current settings to defs/comps. Must be idempotent (use <see cref="DNDMEdits"/> for comp fields).</summary>
        public virtual void Apply() { }

        public IEnumerable<BuildableDef> OwnedDefs()
        {
            foreach (var d in DefDatabase<ThingDef>.AllDefs)
                if (Owns(d)) yield return d;
            foreach (var d in DefDatabase<TerrainDef>.AllDefs)
                if (Owns(d)) yield return d;
        }
        public bool Owns(Def d) => d.GetModExtension<DNDMDefExtension>()?.category == Id;
    }

    public static class DNDMRegistry
    {
        /// <summary>Every module class, available or not (the settings registrations need all of them).</summary>
        public static List<DNDMModule> All = new List<DNDMModule>();
        /// <summary>The modules whose DLC/mod is present (they apply, tick and show in the architect).</summary>
        public static List<DNDMModule> Modules = new List<DNDMModule>();
        static bool built;
        public static void Build()
        {
            if (built) return;
            built = true;
            foreach (var t in typeof(DNDMRegistry).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(DNDMModule).IsAssignableFrom(t)))
            {
                try
                {
                    var m = (DNDMModule)Activator.CreateInstance(t);
                    All.Add(m);
                    bool avail = false;
                    try { avail = m.Available; } catch (Exception e) { DNDMLog.Warn("Module " + t.Name + ": availability check failed (" + e.Message + "); treated as not available"); }
                    if (avail) Modules.Add(m);
                }
                catch (Exception e) { DNDMLog.Err("Module " + t.Name + " failed to construct: " + e); }
            }
            All.Sort((a, b) => a.Order.CompareTo(b.Order));
            Modules.Sort((a, b) => a.Order.CompareTo(b.Order));
        }
        /// <summary>The module of type T (also when its DLC/mod is missing; check <see cref="DNDMModule.Available"/>).</summary>
        public static T Get<T>() where T : DNDMModule => All.OfType<T>().FirstOrDefault();
        public static DNDMModule ById(string id) => All.FirstOrDefault(m => m.Id == id);
    }

    /// <summary>
    /// Settings object (class name kept from 1.x: it names the node in the settings file). The values themselves live in the
    /// framework (template + per-save profile); the fields below are the live cache the code reads, filled by <see cref="DNDMSync"/>.
    /// Non-numeric data (mod exclusion lists) stays here and in the settings file (all games).
    /// </summary>
    public sealed class DNDMSettings : KitSettingsBase
    {
        /// <summary>Tier factors for Mk. I / II / III (vanilla = 1). Defaults: x3, x10, x100.</summary>
        public float[] tierFactor = { 3f, 10f, 100f };
        public bool showFlavor = true;
        /// <summary>M2: DNDM entries live in their own architect tab "Devil's" (default on).</summary>
        public bool useDevilsTab = true;
        /// <summary>M2: also list the entries in the vanilla tabs they used to be in (default off). Forced on while the Devil's tab is off.</summary>
        public bool alsoInVanillaTabs = false;
        /// <summary>G13a: switched-off areas also stop what already stands (default off: off only hides new buildings).</summary>
        public bool offStopsStanding = false;

        /// <summary>Angel's tier factors for Mk. I / II / III (how much harder). Defaults: x3, x5, x10.</summary>
        public float[] angelTierFactor = { 3f, 5f, 10f };

        public float Tier(int tier) => tier >= 1 && tier <= 3 ? tierFactor[tier - 1] : 1f;
        /// <summary>The Angel's factor of a tier (1 outside 1..3).</summary>
        public float AngelTier(int tier) => tier >= 1 && tier <= 3 ? angelTierFactor[tier - 1] : 1f;

        protected override void ExposeExtra()
        {
            var prod = DNDMRegistry.Get<ProductionModule>();
            var zb = DNDMRegistry.Get<ZeroBuildModule>();
            var rep = DNDMRegistry.Get<ReplicatorModule>();
            if (prod != null) { Scribe_Values.Look(ref prod.excludedMods, "Production_excludedMods", ""); if (prod.excludedMods == null) prod.excludedMods = ""; }
            if (zb != null) { Scribe_Values.Look(ref zb.excludedMods, "ZeroBuild_excludedMods", ""); if (zb.excludedMods == null) zb.excludedMods = ""; }
            if (rep != null)
            {
                Scribe_Collections.Look(ref rep.excludedMods, "Replicator_excludedMods", LookMode.Value);
                if (rep.excludedMods == null) rep.excludedMods = new List<string>();
            }
            if (Scribe.mode == LoadSaveMode.LoadingVars) MigrateRuleAreas();
        }

        /// <summary>
        /// 1.x files: Production and ZeroBuild were on only when their "_init" marker said the player had configured them
        /// (their "_enabled" key defaulted to true and is written only when false). Rebuild exactly that decision once.
        /// </summary>
        void MigrateRuleAreas()
        {
            foreach (var (id, sec) in new[] { ("Production", "production"), ("ZeroBuild", "zerobuild") })
            {
                string init = null, enabled = null;
                try { Scribe_Values.Look(ref init, id + "_init"); Scribe_Values.Look(ref enabled, id + "_enabled"); } catch { continue; }
                if (init == null && enabled == null) continue;   // no 1.x node: nothing to migrate
                bool on = string.Equals(init?.Trim(), "True", StringComparison.OrdinalIgnoreCase)
                          && !string.Equals(enabled?.Trim(), "False", StringComparison.OrdinalIgnoreCase);
                Kit?.Template.SetSection(sec, on);
                Kit?.Log.Info("Migration", "section:" + sec + "=" + on + " (from " + id + "_init=" + (init ?? "-") + ", " + id + "_enabled=" + (enabled ?? "-") + ")");
            }
        }
    }

    /// <summary>
    /// The mod class (name kept from 1.x: it names the settings file Mod_DefinitelyNotDevMode_DNDMMod.xml). Everything else
    /// (window, sections, per save, presets, compatibility, diagnosis) is JB Framework.
    /// </summary>
    public sealed class DNDMMod : KitModBase
    {
        /// <summary>The live settings cache (see <see cref="DNDMSettings"/>).</summary>
        public static DNDMSettings Settings;
        static HarmonyLib.Harmony harmony;
        /// <summary>For the few patches applied by hand (soft integrations found at runtime, e.g. HHBridge). Same id as the framework uses.</summary>
        public static HarmonyLib.Harmony Harmony => harmony ?? (harmony = new HarmonyLib.Harmony("juliusberger00.definitelynotdevmode"));
        /// <summary>The framework context of this mod (null only before the mod class was created).</summary>
        public static KitMod K => Framework.Of<DNDMMod>();

        public DNDMMod(ModContentPack pack) : base(pack, new KitInfo
        {
            Name = "Definitely Not Dev Mode",
            ShortId = "DNDM",
            KeyPrefix = "DNDM",
            Version = "2.0.0",
            PerSave = true,
            WorkshopId = "3819605019",
            Url = "https://github.com/jb-rimworld/definitely-not-dev-mode",
            LicenseLine = "MIT",
            FirstStartPitch = "Cheat buildings in their own \"Devil's\" architect tab. Pick how strong Mk. I / II / III are; every area can be switched off later in Mod settings.",
            Theme = new KitTheme { Accent = new Color(0.86f, 0.24f, 0.20f), MarkTex = "Things/DNDM/Production/DevilCreator_MkIII_south" },
        })
        {
            Settings = Kit?.Settings as DNDMSettings ?? Settings ?? new DNDMSettings();
            DNDMSync.PullAll();
        }

        protected override void Register(KitRegistry r)
        {
            DNDMRegistry.Build();
            Settings = new DNDMSettings();   // cache object until the framework created the real one (then the constructor swaps it)
            DNDMSettingsSetup.Register(r);
        }

        protected override void OnDefsLoaded() => DNDMApply.Startup();

        protected override void OnSettingsChanged(string key) => DNDMSync.Changed(key);

        /// <summary>The areas changed while the window was open are re-applied once, now (never per slider frame).</summary>
        protected override void OnSettingsWindowClosed() => DNDMSync.TryFlush(true);

        /// <summary>The per-game helpers that used to be game/map components (they are no longer saved as classes of this mod).</summary>
        protected override void OnTick(int ticksGame)
        {
            ConsoleState.Instance?.Tick(ticksGame);
            DNDMMaps.Tick();
        }

        protected override IEnumerable<string> Diagnosis() => DNDMSettingsSetup.Diagnosis();
    }

    public static class DNDMApply
    {
        static bool started;

        /// <summary>Once, after all defs are loaded (framework OnDefsLoaded).</summary>
        public static void Startup()
        {
            if (started) return;
            started = true;
            DNDMRegistry.Build();
            DNDMSync.PullAll();
            foreach (var m in DNDMRegistry.Modules)
            {
                try { m.OnDefsLoaded(); } catch (Exception e) { DNDMLog.Err("OnDefsLoaded " + m.Id + ": " + e); }
            }
            All();
            DNDMAreas.Verify();
            DNDMLog.Msg("loaded " + DNDMRegistry.Modules.Count + " modules: " + string.Join(", ", DNDMRegistry.Modules.Select(m => m.Id)));
        }

        public static bool Started => started;

        /// <summary>Applies every working module, lets rule areas that are off put the vanilla state back.</summary>
        public static void All()
        {
            foreach (var m in DNDMRegistry.Modules) One(m);
        }

        public static void One(DNDMModule m)
        {
            if (m == null || !started) return;
            // Visibility is not handled here: PlaceWorker_DNDMGate asks DNDMAreas.On per designator (B2).
            try
            {
                if (m.Works) m.Apply();
                else if (m is IDNDMRestorable r) r.RestoreVanilla();
            }
            catch (Exception e) { DNDMLog.Err("Apply " + m.Id + ": " + e); }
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
