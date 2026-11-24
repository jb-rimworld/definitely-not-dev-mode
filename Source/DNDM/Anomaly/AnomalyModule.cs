using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's Containment" (Anomaly). Eight families, each its own sub area and architect entry:
    /// Holding Platform Mk. I-III (containment strength, Mk. III absolute), Warden (nothing held on its map escapes),
    /// Bioferrite Harvester Mk. I-III, Electroharvester Mk. I-III, Research Lectern Mk. I-III (knowledge from study),
    /// Monolith Dial (advance / hold the monolith), Ritual Focus Mk. I-III (psychic ritual quality, no cooldowns),
    /// Ghoul Trough (ghouls are never hungry). Strengths are def data; the settings below are switches.
    /// Only registered when Anomaly is active; defs in Areas/Anomaly (LoadFolders IfModActive Ludeon.RimWorld.Anomaly).
    /// </summary>
    public sealed class AnomalyModule : DNDMModule
    {
        public static AnomalyModule Instance;
        public static readonly string[] Families = { "HoldingPlatform", "Warden", "BioferriteHarvester", "Electroharvester", "ResearchLectern", "MonolithDial", "RitualFocus", "GhoulTrough" };
        const string Prefix = "DNDM_Anomaly_";

        public override string Id => "Anomaly";
        public override int Order => 970;
        public override bool Available => ModsConfig.AnomalyActive;
        public override int ArchitectSection => 22;

        // ---------------- settings (plain fields, see handoff DNDM_Anomaly.md) ----------------
        public bool[] on = { true, true, true, true, true, true, true, true };
        /// <summary>Holding Platform Mk. III holds absolutely: no escape, activity stays at zero.</summary>
        public bool mk3Absolute = true;
        /// <summary>Ritual Focus: psychic ritual cooldowns are cleared while one stands on any map.</summary>
        public bool noRitualCooldown = true;
        /// <summary>Electroharvester: watts per unit of body size of a held entity before the tier factor (vanilla: 200).</summary>
        public float electroWattsPerBodySize = 200f;
        /// <summary>Off (default) = buildings of a switched-off family keep working (identity rule). On = off means off.</summary>
        public bool offStopsStanding = false;

        public AnomalyModule() { Instance = this; }

        public override void ExposeData()
        {
            for (int i = 0; i < Families.Length; i++) Scribe_Values.Look(ref on[i], "Anomaly_on_" + Families[i], true);
            Scribe_Values.Look(ref mk3Absolute, "Anomaly_mk3Absolute", true);
            Scribe_Values.Look(ref noRitualCooldown, "Anomaly_noRitualCooldown", true);
            Scribe_Values.Look(ref electroWattsPerBodySize, "Anomaly_electroWattsPerBodySize", 200f);
            Scribe_Values.Look(ref offStopsStanding, "Anomaly_offStopsStanding", false);
        }

        public override void Apply()
        {
            Instance = this;
            electroWattsPerBodySize = UnityEngine.Mathf.Clamp(electroWattsPerBodySize, 0f, 100000f);
        }

        public static string FamilyOf(Def d)
        {
            string n = d?.defName;
            if (n == null || !n.StartsWith(Prefix)) return null;
            n = n.Substring(Prefix.Length);
            int mk = n.IndexOf("_Mk", StringComparison.Ordinal);
            return mk < 0 ? n : n.Substring(0, mk);
        }

        public override string SubAreaOf(Def d) => FamilyOf(d);

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(Families, sub);
            return i < 0 || on[i];
        }

        /// <summary>Area first; a switched-off family keeps working unless <see cref="offStopsStanding"/>. False without Anomaly.</summary>
        public static bool Works(string family)
        {
            if (DNDMAreas.On("Anomaly/" + family)) return true;
            var m = Instance;
            return m != null && m.Available && !m.offStopsStanding;
        }

        // ---------------- defs ----------------
        static ThingDef wardenDef;
        static ThingDef[] lecterns;
        public static ThingDef WardenDef => wardenDef ?? (wardenDef = DefDatabase<ThingDef>.GetNamedSilentFail(Prefix + "Warden"));

        static ThingDef[] Lecterns
        {
            get
            {
                if (lecterns == null)
                {
                    var l = new List<ThingDef>();
                    foreach (var mk in new[] { "I", "II", "III" })
                    {
                        var d = DefDatabase<ThingDef>.GetNamedSilentFail(Prefix + "ResearchLectern_Mk" + mk);
                        if (d != null) l.Add(d);
                    }
                    lecterns = l.ToArray();
                }
                return lecterns;
            }
        }

        public override void OnDefsLoaded()
        {
            Instance = this;
            if (WardenDef == null) DNDMLog.Warn("Anomaly: def " + Prefix + "Warden not found.");
            if (Lecterns.Length != 3) DNDMLog.Warn("Anomaly: " + Lecterns.Length + " of 3 research lecterns found.");
        }

        /// <summary>
        /// The entity is held where nothing escapes: on a Devil's Holding Platform with absolute containment (Mk. III),
        /// or on any holding platform of a map with a Devil's Warden.
        /// </summary>
        public static bool HeldAbsolutely(Pawn p)
        {
            if (!(p?.ParentHolder is Building_HoldingPlatform plat)) return false;
            var m = Instance;
            if (m == null) return false;
            if (m.mk3Absolute && plat.def.GetCompProperties<CompProperties_DevilsPlatform>()?.absolute == true && Works("HoldingPlatform")) return true;
            var map = plat.MapHeld;
            return map != null && WardenDef != null && Works("Warden") && map.listerThings.AnyThingWithDef(WardenDef);
        }

        /// <summary>Knowledge factor from the strongest Devil's Research Lectern on the map (1 = none).</summary>
        public static float LecternFactor(Map map)
        {
            if (map == null || !Works("ResearchLectern")) return 1f;
            float f = 1f;
            foreach (var d in Lecterns)
                if (map.listerThings.AnyThingWithDef(d))
                    f = Math.Max(f, d.GetCompProperties<CompProperties_DevilsResearchLectern>()?.factor ?? 1f);
            return f;
        }

        /// <summary>Occupied holding platforms on a map (vanilla and Devil's).</summary>
        public static IEnumerable<Building_HoldingPlatform> OccupiedPlatforms(Map map)
        {
            if (map == null) yield break;
            foreach (var t in map.listerThings.ThingsInGroup(ThingRequestGroup.EntityHolder))
                if (t is Building_HoldingPlatform p && p.Occupied) yield return p;
        }
    }
}
