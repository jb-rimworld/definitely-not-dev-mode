using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's Gravship" (Odyssey). Six families, each its own sub area and architect entry:
    /// Thruster Mk. I-III (range), Fuel Tank Mk. I-III (fills itself), Field Extender Mk. I-III (substructure),
    /// Flight Computer (no cooldown, perfect launch and landing), Life Support Mk. I-III (air and temperature),
    /// Grav Anchor (keeps the map you leave). All strengths are def data (comp props / stat offsets), so the
    /// descriptions carry the exact numbers; the settings below are switches only.
    /// Only registered when Odyssey is active (<see cref="Available"/>); the defs live in Areas/Gravship (LoadFolders
    /// condition IfModActive Ludeon.RimWorld.Odyssey).
    /// </summary>
    public sealed class GravshipModule : DNDMModule
    {
        public static GravshipModule Instance;
        public static readonly string[] Families = { "Thruster", "FuelTank", "FieldExtender", "FlightComputer", "LifeSupport", "GravAnchor" };
        const string Prefix = "DNDM_Gravship_";

        public override string Id => "Gravship";
        public override int Order => 960;
        public override bool Available => ModsConfig.OdysseyActive;
        public override int ArchitectSection => 21;

        // ---------------- settings (plain fields, see handoff DNDM_Gravship.md) ----------------
        /// <summary>Per family: visible in the architect menu.</summary>
        public bool[] on = { true, true, true, true, true, true };
        /// <summary>Flight Computer: the grav engine has no launch cooldown.</summary>
        public bool noCooldown = true;
        /// <summary>Flight Computer: launch quality is 100 % and there is no bad landing, whoever flies.</summary>
        public bool perfectFlight = true;
        /// <summary>Life Support Mk. III: rooms in its radius stay breathable even with a hole to space.</summary>
        public bool breachProof = true;
        /// <summary>Life Support: rooms are kept between these temperatures (C).</summary>
        public float tempMin = 18f, tempMax = 24f;
        /// <summary>Off (default) = buildings of a switched-off family keep working (identity rule). On = off means off.</summary>
        public bool offStopsStanding = false;

        public GravshipModule() { Instance = this; }

        public override void ExposeData()
        {
            for (int i = 0; i < Families.Length; i++) Scribe_Values.Look(ref on[i], "Gravship_on_" + Families[i], true);
            Scribe_Values.Look(ref noCooldown, "Gravship_noCooldown", true);
            Scribe_Values.Look(ref perfectFlight, "Gravship_perfectFlight", true);
            Scribe_Values.Look(ref breachProof, "Gravship_breachProof", true);
            Scribe_Values.Look(ref tempMin, "Gravship_tempMin", 18f);
            Scribe_Values.Look(ref tempMax, "Gravship_tempMax", 24f);
            Scribe_Values.Look(ref offStopsStanding, "Gravship_offStopsStanding", false);
        }

        public override void Apply()
        {
            Instance = this;
            tempMin = UnityEngine.Mathf.Clamp(tempMin, -50f, 50f);
            tempMax = UnityEngine.Mathf.Clamp(tempMax, tempMin, 60f);
        }

        // ---------------- areas ----------------
        /// <summary>"Thruster" for DNDM_Gravship_Thruster_MkII, "GravAnchor" for DNDM_Gravship_GravAnchor, null for foreign defs.</summary>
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

        /// <summary>
        /// Whether standing buildings of a family do their work. Checks the area first; a switched-off family keeps
        /// working (identity rule: off only hides it from the architect) unless <see cref="offStopsStanding"/> is set.
        /// False without Odyssey.
        /// </summary>
        public static bool Works(string family)
        {
            if (DNDMAreas.On("Gravship/" + family)) return true;
            var m = Instance;
            return m != null && m.Available && !m.offStopsStanding;
        }

        // ---------------- defs ----------------
        static ThingDef computerDef, anchorDef;
        public static ThingDef ComputerDef => computerDef ?? (computerDef = DefDatabase<ThingDef>.GetNamedSilentFail(Prefix + "FlightComputer"));
        public static ThingDef AnchorDef => anchorDef ?? (anchorDef = DefDatabase<ThingDef>.GetNamedSilentFail(Prefix + "GravAnchor"));

        public override void OnDefsLoaded()
        {
            Instance = this;
            if (ComputerDef == null) DNDMLog.Warn("Gravship: def " + Prefix + "FlightComputer not found.");
            if (AnchorDef == null) DNDMLog.Warn("Gravship: def " + Prefix + "GravAnchor not found.");
        }

        /// <summary>A Devil's Flight Computer stands on this engine's valid substructure (works on the old and on the new map).</summary>
        public static bool HasComputer(Building_GravEngine engine)
        {
            if (engine == null || !engine.Spawned || ComputerDef == null || !Works("FlightComputer")) return false;
            foreach (Thing t in engine.Map.listerThings.ThingsOfDef(ComputerDef))
                if (engine.OnValidSubstructure(t)) return true;
            return false;
        }

        /// <summary>A Devil's Grav Anchor stands on this map (the vanilla checks only know ThingDefOf.GravAnchor).</summary>
        public static bool HasAnchor(Map map)
            => map != null && AnchorDef != null && Works("GravAnchor") && map.listerThings.AnyThingWithDef(AnchorDef);
    }
}
