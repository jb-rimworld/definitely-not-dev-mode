using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The one place that says whether a feature area is on. An area id is a module id ("Walls", "Extras", a future
    /// "GeneLab") or a module id plus a sub area ("Extras/InstantDoor", "Walls/Free"). Backed by the existing settings:
    /// the framework section of the module (<see cref="DNDMModule.SectionId"/>) plus the module's own family switch (<see cref="DNDMModule.SubAreaOn"/>).
    /// A module that is not available (its DLC or mod is missing) is off.
    /// Adding an area = a new <see cref="DNDMModule"/> subclass (Id, Available) + defs whose DNDMDefExtension.category is that Id.
    /// </summary>
    public static class DNDMAreas
    {
        static readonly Dictionary<string, DNDMModule> byId = new Dictionary<string, DNDMModule>();

        /// <summary>
        /// Every area of the mod with the package that must be active for it (null = always, folder <c>Common/</c>).
        /// Conditional areas load <c>Areas/&lt;Id&gt;/</c> through <c>LoadFolders.xml</c> with exactly this packageId
        /// (<c>IfModActive</c>); their module's <see cref="DNDMModule.Available"/> asks the same package, so the C# side
        /// and the XML side switch together. <c>tools/check/static_check.py</c> keeps this table, LoadFolders.xml
        /// and the module classes in sync.
        /// </summary>
        public static readonly (string id, string packageId)[] All =
        {
            ("Light", null), ("Floors", null), ("Walls", null), ("Furniture", null), ("Power", null),
            ("Temperature", null), ("Defense", null), ("Extras", null), ("Replicator", null), ("Production", null),
            ("ZeroBuild", null), ("Wealth", null), ("Console", null),
            ("Hospitality", "juliusberger00.hearthharbor"),  // no folder: its defs live in Common, gated by HHBridge
            ("Royalty", "Ludeon.RimWorld.Royalty"),
            ("Ideology", "Ludeon.RimWorld.Ideology"),
            ("Genes", "Ludeon.RimWorld.Biotech"),
            ("Anomaly", "Ludeon.RimWorld.Anomaly"),
            ("Gravship", "Ludeon.RimWorld.Odyssey"),
            ("VEF", "OskarPotocki.VanillaFactionsExpanded.Core"),
            ("MiscRobots", "Haplo.Miscellaneous.Robots"),
            ("DBH", "Dubwise.DubsBadHygiene"),
            ("VPE", "VanillaExpanded.VPsycastsE"),
            ("Rimefeller", "Dubwise.Rimefeller"),
            ("Rimatomics", "Dubwise.Rimatomics"),
            ("Vehicles", "SmashPhil.VehicleFramework"),
            ("Androids", "vanillaracesexpanded.android"),
            // 2.1: Devil's luck, the world rules and the Angel's side (harder)
            ("Fortune", null), ("WorldRules", null),
            ("AngelThreats", null), ("AngelSky", null), ("AngelMind", null), ("AngelBody", null), ("AngelHome", null), ("AngelDecay", null),
            ("AngelCrown", "Ludeon.RimWorld.Royalty"),
            ("AngelFaith", "Ludeon.RimWorld.Ideology"),
            ("AngelGenes", "Ludeon.RimWorld.Biotech"),
            ("AngelUnknown", "Ludeon.RimWorld.Anomaly"),
            ("AngelGravship", "Ludeon.RimWorld.Odyssey"),
            ("AngelDBH", "Dubwise.DubsBadHygiene"),
            ("AngelVPE", "VanillaExpanded.VPsycastsE"),
            ("AngelCE", "CETeam.CombatExtended"),
            // 2.2: the Devil's Armory (weapons and apparel)
            ("Armory", null),
        };

        /// <summary>True when the area's DLC/mod is present (its module is registered and <see cref="DNDMModule.Available"/>).</summary>
        public static bool Available(string areaId)
        {
            if (string.IsNullOrEmpty(areaId)) return true;
            int slash = areaId.IndexOf('/');
            DNDMModule m = Module(slash < 0 ? areaId : areaId.Substring(0, slash));
            return m != null && m.Available;
        }

        /// <summary>Startup check: a conditional area's module must be registered exactly when its package is active.</summary>
        public static void Verify()
        {
            foreach (var (id, pkg) in All)
            {
                if (id == "Hospitality") continue;  // availability comes from HHBridge (soft detection), not a load folder
                bool want = pkg == null || ModsConfig.IsActive(pkg);
                bool have = DNDMRegistry.Modules.Any(m => m.Id == id);
                if (want != have) DNDMLog.Warn("area " + id + ": package " + (pkg ?? "-") + (want ? " active but module missing" : " inactive but module registered"));
            }
        }

        static DNDMModule Module(string id)
        {
            if (id == null) return null;
            if (byId.Count != DNDMRegistry.All.Count)
            {
                byId.Clear();
                foreach (var m in DNDMRegistry.All) byId[m.Id] = m;
            }
            byId.TryGetValue(id, out var mod);
            return mod;
        }

        /// <summary>
        /// True when the area (and, for "Module/Sub", its family) is switched on and available: new buildings of it can be placed.
        /// Areas without a framework section (Wealth) are always on.
        /// </summary>
        public static bool On(string areaId)
        {
            if (string.IsNullOrEmpty(areaId)) return true;
            int slash = areaId.IndexOf('/');
            string id = slash < 0 ? areaId : areaId.Substring(0, slash);
            DNDMModule m = Module(id);
            if (m == null || !m.Available) return false;
            var k = DNDMMod.K;
            if (k != null && DNDMSettingsSetup.HasSection(m) && !k.On(m.SectionId)) return false;
            if (slash < 0) return true;
            return m.SubAreaOn(areaId.Substring(slash + 1));
        }

        /// <summary>The global rule (G13a): switched-off areas also stop what already stands (default off).</summary>
        public static bool OffStopsStanding => DNDMMod.Settings != null && DNDMMod.Settings.offStopsStanding;

        /// <summary>
        /// The one switch-off rule of the mod (PLAN G13a). Area on: works. Area (or family) off: hidden from the architect and
        /// no new buildings, while what already stands keeps working, unless the global setting "switched-off areas also stop
        /// working" is on. Rule areas without buildings (Production, ZeroBuild) work only while on. Missing DLC/mod: never.
        /// </summary>
        public static bool Works(string areaId)
        {
            if (string.IsNullOrEmpty(areaId)) return true;
            if (On(areaId)) return true;
            int slash = areaId.IndexOf('/');
            DNDMModule m = Module(slash < 0 ? areaId : areaId.Substring(0, slash));
            if (m == null || !m.Available || !m.HasBuildables) return false;
            var k = DNDMMod.K;
            if (k != null && DNDMSettingsSetup.HasSection(m) && k.IsPaused(m.SectionId)) return false;   // paused after errors: really off
            return !OffStopsStanding;
        }

        /// <summary><see cref="Works"/> for the area of a def (foreign defs: true).</summary>
        public static bool DefWorks(Def d)
        {
            string a = AreaOf(d);
            return a == null || Works(a);
        }

        /// <summary>Doors, walls, storage and batteries keep working in a stopped area (stopping them could trap pawns or drop items).</summary>
        public static bool NeverStops(Thing t)
        {
            var d = t?.def;
            if (d == null) return false;
            return d.IsDoor || d.GetModExtension<DNDMWallExt>() != null || t is Building_Storage || d.HasComp(typeof(CompPowerBattery))
                   || (d.building != null && d.building.isWall);
        }

        /// <summary>This thing of DNDM does nothing right now: its area is off, "also stop" is on, and it is not one that never stops.</summary>
        public static bool Stopped(Thing t)
        {
            if (t?.def == null || t.def.GetModExtension<DNDMDefExtension>() == null) return false;
            return !DefWorks(t.def) && !NeverStops(t);
        }

        /// <summary>After an area switch or the "also stop" setting changed: lights re-check whether they should glow.</summary>
        public static void RefreshStanding()
        {
            if (Current.ProgramState != ProgramState.Playing || Find.Maps == null) return;
            foreach (var map in Find.Maps)
                foreach (var t in map.listerThings.AllThings.ToList())
                {
                    if (t.def.GetModExtension<DNDMDefExtension>() == null) continue;
                    var g = (t as ThingWithComps)?.GetComp<CompGlower>();
                    if (g != null && t.Spawned) g.UpdateLit(map);
                }
        }

        /// <summary>
        /// Gizmo gate of a standing Devil's building: while its area is off and "switched-off areas also stop what already stands"
        /// is on, its own commands are disabled with the reason (the inspect pane says the same). Returns the command.
        /// </summary>
        public static T Gate<T>(T command, Thing parent) where T : Command
        {
            if (command != null && parent?.def != null && !DefWorks(parent.def)) command.Disable("DNDM_AreaOffStopped".Translate());
            return command;
        }

        /// <summary>Area id of a DNDM def ("Extras/InstantDoor"), null for foreign defs.</summary>
        public static string AreaOf(Def d)
        {
            var ext = d?.GetModExtension<DNDMDefExtension>();
            if (ext?.category == null) return null;
            string sub = Module(ext.category)?.SubAreaOf(d);
            return sub == null ? ext.category : ext.category + "/" + sub;
        }

        /// <summary>Visibility and placement check for one def: foreign defs are always on.</summary>
        public static bool DefOn(Def d)
        {
            string a = AreaOf(d);
            return a == null || On(a);
        }
    }

    /// <summary>
    /// Added at startup to every DNDM buildable (see <see cref="DNDMArchitect.Prepare"/>). Hides the build designator of a
    /// switched-off area and refuses new blueprints for it. Things that already stand are untouched, and reinstalling a
    /// minified one stays allowed (<c>thing != null</c>).
    /// </summary>
    public class PlaceWorker_DNDMGate : PlaceWorker
    {
        public override bool IsBuildDesignatorVisible(BuildableDef def) => DNDMAreas.DefOn(def);

        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            if (thing != null || DNDMAreas.DefOn(checkingDef)) return true;
            return new AcceptanceReport("DNDM_AreaOff".Translate());
        }
    }
}
