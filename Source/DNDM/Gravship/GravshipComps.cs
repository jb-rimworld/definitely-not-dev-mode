using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    // ======================================================================= Devil's Fuel Tank
    public class CompProperties_DevilsFuelTank : CompProperties
    {
        public CompProperties_DevilsFuelTank() { compClass = typeof(CompDevilsFuelTank); }
    }

    /// <summary>Keeps the tank's CompRefuelable full: nobody hauls chemfuel, the tank is simply full again after every flight.</summary>
    public class CompDevilsFuelTank : ThingComp
    {
        CompRefuelable fuel;
        CompRefuelable Fuel => fuel ?? (fuel = parent.GetComp<CompRefuelable>());

        void Fill()
        {
            var f = Fuel;
            if (f == null || !GravshipModule.FamWorks("FuelTank")) return;
            if (f.Fuel < f.Props.fuelCapacity) f.Refuel(f.Props.fuelCapacity);
        }

        public override void PostSpawnSetup(bool respawningAfterLoad) { base.PostSpawnSetup(respawningAfterLoad); Fill(); }
        public override void CompTickRare() { base.CompTickRare(); Fill(); }

        public override string CompInspectStringExtra() => "DNDM_Gravship_TankInspect".Translate();
    }

    // ======================================================================= Devil's Flight Computer
    public class CompProperties_DevilsFlightComputer : CompProperties
    {
        public CompProperties_DevilsFlightComputer() { compClass = typeof(CompDevilsFlightComputer); }
    }

    /// <summary>
    /// Cooldown: resets <see cref="Building_GravEngine.cooldownCompleteTick"/> of the linked engine. Launch quality and
    /// landing are fixed by <see cref="Patch_DNDMPerfectLaunch"/> / <see cref="Patch_DNDMNoBadLanding"/>.
    /// Gizmo "Inspect the grav engine now" while nobody has inspected one (that unlocks the gravtech research).
    /// </summary>
    public class CompDevilsFlightComputer : ThingComp
    {
        Building_GravEngine Engine => parent.GetComp<CompGravshipFacility>()?.engine;

        public override void CompTickRare()
        {
            base.CompTickRare();
            var m = GravshipModule.Instance;
            var e = Engine;
            if (e == null || m == null || !m.noCooldown || !GravshipModule.FamWorks("FlightComputer")) return;
            if (e.cooldownCompleteTick > GenTicks.TicksGame) e.cooldownCompleteTick = -1;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer || Find.ResearchManager.gravEngineInspected) yield break;
            var engine = parent.Map.listerThings.ThingsOfDef(ThingDefOf.GravEngine).OfType<Building_GravEngine>().FirstOrDefault(x => x.Spawned);
            var cmd = new Command_Action
            {
                defaultLabel = "DNDM_Gravship_InspectNow".Translate(),
                defaultDesc = "DNDM_Gravship_InspectNowDesc".Translate(),
                icon = parent.def.uiIcon,
                action = () => engine?.Inspect()
            };
            if (engine == null) cmd.Disable("DNDM_Gravship_NoEngine".Translate());
            yield return DNDMAreas.Gate(cmd, parent);
        }

        public override string CompInspectStringExtra()
        {
            var e = Engine;
            if (e == null) return null;
            var m = GravshipModule.Instance;
            return "DNDM_Gravship_ComputerInspect".Translate(
                (m != null && m.noCooldown ? "DNDM_Gravship_On" : "DNDM_Gravship_Off").Translate(),
                (m != null && m.perfectFlight ? "DNDM_Gravship_On" : "DNDM_Gravship_Off").Translate());
        }
    }

    // ======================================================================= Devil's Life Support
    public class CompProperties_DevilsLifeSupport : CompProperties
    {
        /// <summary>0 = only the room it stands in; otherwise every room with a cell in this radius.</summary>
        public float radius;
        /// <summary>Rooms in reach stay breathable even with a hole to space (Mk. III).</summary>
        public bool breachProof;
        public CompProperties_DevilsLifeSupport() { compClass = typeof(CompDevilsLifeSupport); }

        public override void DrawGhost(IntVec3 center, Rot4 rot, ThingDef thingDef, Color ghostCol, AltitudeLayer drawAltitude, Thing thing = null)
        {
            if (radius > 0f) GenDraw.DrawRadiusRing(center, radius);
        }
    }

    /// <summary>Air out, temperature in range, every rare tick, for the rooms in reach. Outdoors (rooms touching the map edge) is never touched.</summary>
    public class CompDevilsLifeSupport : ThingComp
    {
        public CompProperties_DevilsLifeSupport Props => (CompProperties_DevilsLifeSupport)props;
        [JBFramework.KitTransient("rooms of the last pass, found again on the next pass after a load (rooms are not saved)")] readonly HashSet<Room> rooms = new HashSet<Room>();
        [JBFramework.KitTransient("count of the last pass, recomputed every pass")] int lastRooms;

        public override void CompTickRare()
        {
            base.CompTickRare();
            var map = parent.Map;
            var m = GravshipModule.Instance;
            if (map == null || m == null || !GravshipModule.FamWorks("LifeSupport")) return;
            rooms.Clear();
            var own = parent.GetRoom();
            if (own != null) rooms.Add(own);
            if (Props.radius > 0f)
                foreach (var c in GenRadial.RadialCellsAround(parent.Position, Mathf.Min(Props.radius, GenRadial.MaxRadialPatternRadius - 1f), true))
                {
                    if (!c.InBounds(map)) continue;
                    var r = c.GetRoom(map);
                    if (r != null) rooms.Add(r);
                }
            bool vac = map.Biome.inVacuum;
            int tick = GenTicks.TicksGame;
            lastRooms = 0;
            foreach (var r in rooms)
            {
                if (r.TouchesMapEdge) continue;
                lastRooms++;
                if (vac && !r.ExposedToSpace && r.Vacuum > 0f) r.Vacuum = 0f;
                if (!r.UsesOutdoorTemperature)
                {
                    if (r.Temperature < m.tempMin) r.Temperature = m.tempMin;
                    else if (r.Temperature > m.tempMax) r.Temperature = m.tempMax;
                }
                if (vac && Props.breachProof && m.breachProof) BreachProofRooms.Mark(r, tick);
            }
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (Props.radius > 0f) GenDraw.DrawRadiusRing(parent.Position, Props.radius);
        }

        public override string CompInspectStringExtra()
        {
            var m = GravshipModule.Instance;
            if (m == null) return null;
            return "DNDM_Gravship_LifeInspect".Translate(lastRooms, m.tempMin.ToStringTemperature("F0"), m.tempMax.ToStringTemperature("F0"));
        }
    }

    /// <summary>Rooms a Mk. III life support marked in the last rare tick. Read by the Room.Vacuum postfix (hot path: one dictionary lookup).</summary>
    public static class BreachProofRooms
    {
        static readonly Dictionary<Room, int> marked = new Dictionary<Room, int>();
        const int Keep = 300; // a bit more than one rare tick
        public static int Count => marked.Count;

        public static void Mark(Room r, int tick)
        {
            marked[r] = tick;
            if (marked.Count > 256)
                foreach (var k in marked.Where(kv => tick - kv.Value > Keep).Select(kv => kv.Key).ToList()) marked.Remove(k);
        }

        public static bool Has(Room r) => r != null && marked.TryGetValue(r, out int t) && GenTicks.TicksGame - t <= Keep;

        public static void Clear() => marked.Clear();
    }

    // ======================================================================= Devil's Grav Anchor
    public class CompProperties_DevilsGravAnchor : CompProperties
    {
        public CompProperties_DevilsGravAnchor() { compClass = typeof(CompDevilsGravAnchor); }
    }

    public class CompDevilsGravAnchor : ThingComp
    {
        public override string CompInspectStringExtra()
            => (GravshipModule.FamWorks("GravAnchor") ? "DNDM_Gravship_AnchorInspect" : "DNDM_Gravship_AnchorOff").Translate();
    }
}
