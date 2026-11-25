#if JB_TESTS
// dndm.gravship: area Gravship (Odyssey), merged handoff DNDM_Areas_merged.md tests 36-45 (46, save/load mid-flight, see the handoff),
// plus the unverified grav anchor points of DNDM_Gravship.md (same-tile landing, abandon confirmation, map kept).
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.gravship <label>
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class GravshipSuite : KitTestSuite
    {
        public override string Name => "dndm.gravship";
        public override int MaxTicks => 20000;

        readonly List<Thing> made = new List<Thing>();
        readonly List<(IntVec3 c, TerrainDef t)> terrain = new List<(IntVec3, TerrainDef)>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef T2(string fam, int tier = 0) => T("DNDM_Gravship_" + fam + (tier > 0 ? "_Mk" + KitTiers.Roman(tier) : ""));

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            if (!ModsConfig.OdysseyActive) { t.Check(GravshipModule.Instance == null || !GravshipModule.Instance.Available, "without Odyssey the area is absent"); yield break; }
            var g = new SettingsGuard();
            bool inspected = Find.ResearchManager.gravEngineInspected;
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                foreach (var (c, tr) in terrain) { var tg = t.Map.terrainGrid; if (tg.FoundationAt(c) != null) tg.RemoveFoundation(c, false); if (tr != null && !tr.isFoundation && tg.TerrainAt(c) != tr) tg.SetTerrain(c, tr); }
                terrain.Clear();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = GravshipModule.Instance;
            var map = t.Map;
            t.Check(m != null, "Gravship module registered");
            if (m == null) yield break;
            if (!Field(map, 18, 14, out var r)) { t.Check(false, "a free 18x14 area"); yield break; }
            Clear(map, r);
            foreach (var c in r) { terrain.Add((c, map.terrainGrid.TerrainAt(c))); Substructure(map, c); }
            var engine = Keep(Put(map, ThingDefOf.GravEngine, r.CenterCell)) as Building_GravEngine;
            yield return 30;
            t.Check(engine != null && engine.Spawned, "a grav engine on substructure");
            if (engine == null) yield break;

            // 36. thruster ---------------------------------------------------------------------------------------------------------
            float range0 = engine.GetStatValue(StatDefOf.GravshipRange);
            var thCell = new IntVec3(r.minX, 0, r.CenterCell.z);
            foreach (var c in CellRect.FromLimits(r.minX - 6, thCell.z - 1, r.minX - 1, thCell.z + 2).ClipInsideMap(map))   // exhaust zone (west of the ship) free
                foreach (var x in c.GetThingList(map).ToList()) if (!(x is Pawn) && x.def.destroyable) x.Destroy(DestroyMode.Vanish);
            var th = Keep(Put(map, T2("Thruster", 1), thCell, Rot4.East));   // rot East = exhaust to the west, away from the engine
            yield return 30;
            float range1 = engine.GetStatValue(StatDefOf.GravshipRange);
            var thF = th.TryGetComp<CompGravshipFacility>();
            t.Note("engine faction " + engine.Faction + ", valid substructure " + engine.ValidSubstructure.Count + ", thruster on it " + engine.OnValidSubstructure(th) + ", can be active " + thF?.CanBeActive + ", links " + thF?.LinkedBuildings?.Count);
            t.Check(Mathf.Abs(range1 - range0 - 50f) < 0.5f, "Thruster Mk. I: GravshipRange " + range0 + " → " + range1 + " (+50)");
            var th3 = KitTiers.Swap(th, KitTiers.SiblingAt(th.def, 3)); made.Remove(th); Keep(th3);
            yield return 30;
            float range3 = engine.GetStatValue(StatDefOf.GravshipRange);
            t.Check(th3 != null && th3.Rotation == Rot4.East, "tier change keeps the rotation (" + th3?.Rotation + ")");
            if (th3 == null) yield break;
            t.Check(Mathf.Abs(range3 - range0 - 1000f) < 0.5f, "Thruster Mk. III: +" + (range3 - range0) + " (+1000)");
            var thC = th3.TryGetComp<CompGravshipThruster>();
            var block = Keep(Put(map, ThingDefOf.Wall, th3.Position + new IntVec3(-2, 0, 0)));
            yield return 300;
            t.Check(thC != null && thC.Blocked, "a blocked exhaust is detected by vanilla (" + th3.GetInspectString().Split('\n').FirstOrDefault(l => l.ToLower().Contains("block")) + ")");
            Gone(block);

            // 37/38. fuel tanks -------------------------------------------------------------------------------------------------------
            var tank1 = Keep(Put(map, T2("FuelTank", 1), r.CenterCell + new IntVec3(4, 0, 0)));
            var tank1b = Keep(Put(map, T2("FuelTank", 1), r.CenterCell + new IntVec3(4, 0, 3)));
            var vtank = Keep(Put(map, ThingDefOf.ChemfuelTank, r.CenterCell + new IntVec3(4, 0, -3)));
            yield return 30;
            var f1 = tank1.TryGetComp<CompRefuelable>(); var f1b = tank1b.TryGetComp<CompRefuelable>(); var fv = vtank.TryGetComp<CompRefuelable>();
            fv.Refuel(fv.Props.fuelCapacity);
            t.Check(f1.Fuel >= 999f && f1.Props.fuelCapacity == 1000f, "Devil's Fuel Tank Mk. I: 1000 chemfuel, full (" + f1.Fuel + ")");
            t.Check(engine.TotalFuel >= 2000f + fv.Fuel - 1f, "the engine counts it: total fuel " + engine.TotalFuel);
            t.Check(!f1.ShouldAutoRefuelNow && f1.Props.autoRefuelPercent <= 0f, "no refuel jobs (auto refuel off)");
            t.Check(tank1.def.GetCompProperties<CompProperties_Explosive>() == null, "no explosive comp: a destroyed tank does not explode");
            float tot = engine.TotalFuel, vBefore = fv.Fuel;
            float burn = tot * 0.3f;
            // what Building_GravEngine.ConsumeFuel(tile) does after the path cost: every active fuel provider loses the same share
            foreach (var gc in engine.GravshipComponents) if (gc.CanBeActive && gc.Props.providesFuel) { var rf = gc.parent.GetComp<CompRefuelable>(); rf?.ConsumeFuel(rf.Fuel * burn / tot); }
            t.Check(f1.Fuel < 999f && fv.Fuel < vBefore, "a launch drains all tanks proportionally (Devil's " + f1.Fuel.ToString("0") + ", vanilla " + fv.Fuel.ToString("0") + ")");
            float vAfter = fv.Fuel;
            yield return 260;
            t.Check(f1.Fuel >= 999f && f1b.Fuel >= 999f && Mathf.Abs(fv.Fuel - vAfter) < 0.01f, "after 250 ticks the Devil's tanks are full again, the vanilla one is not");
            // 45. tank tier change half full → Mk. III refills
            f1.ConsumeFuel(500f);
            var tank3 = KitTiers.Swap(tank1, KitTiers.SiblingAt(tank1.def, 3)); made.Remove(tank1); Keep(tank3);
            yield return 260;
            t.Check(tank3?.TryGetComp<CompRefuelable>()?.Fuel >= 49999f, "tank Mk. I half full → Mk. III: " + tank3?.TryGetComp<CompRefuelable>()?.Fuel + " (50,000)");
            // 44. area off: standing tanks keep working; offStopsStanding: they stop
            g.Set("dndm.gravshipOnFuelTank", false); Apply();
            t.Check(EntryOf(T2("FuelTank", 1))?.Visible != true, "Fuel Tank family off: hidden");
            f1b.ConsumeFuel(500f);
            yield return 260;
            t.Check(f1b.Fuel >= 999f, "family off: the standing tank still refills");
            g.Set("dndm.offStopsStanding", true); Apply();
            f1b.ConsumeFuel(500f);
            yield return 260;
            t.Check(f1b.Fuel < 600f, "with \"switched-off areas also stop\": no refill (" + f1b.Fuel + ")");
            g.Set("dndm.offStopsStanding", false); g.Set("dndm.gravshipOnFuelTank", true); Apply();

            // 39. field extender ------------------------------------------------------------------------------------------------------
            float sup0 = engine.GetStatValue(StatDefOf.SubstructureSupport);
            var fe = Keep(Put(map, T2("FieldExtender", 3), r.CenterCell + new IntVec3(-3, 0, 3)));
            yield return 30;
            float sup3 = engine.GetStatValue(StatDefOf.SubstructureSupport);
            t.Check(sup3 - sup0 >= 99999f, "Field Extender Mk. III: substructure support " + sup0 + " → " + sup3 + " (+100,000)");
            float radius = fe.def.GetCompProperties<CompProperties_SubstructureFootprint>()?.radius ?? 0f;
            t.Check(Mathf.Abs(radius - 56.9f) < 0.05f, "footprint radius 56.9 (" + radius + ")");
            var pw = fe.def.PlaceWorkers?.OfType<PlaceWorker_InRangeOfGravEngine>().FirstOrDefault();
            var farCell = CellFinder.RandomClosewalkCellNear((engine.Position + new IntVec3(80, 0, 80)).ClampInsideMap(map), map, 5);
            bool farOk = pw != null && pw.AllowsPlacing(fe.def, farCell, Rot4.North, map).Accepted;
            t.Check(pw != null && (!farOk || farCell.DistanceTo(engine.Position) < 56.9f), "placement outside the range is refused (" + farCell.DistanceTo(engine.Position).ToString("0") + " cells)");

            // 40. flight computer: cooldown, launch quality, landing -------------------------------------------------------------------
            var comp = Keep(Put(map, GravshipModule.ComputerDef, r.CenterCell + new IntVec3(-3, 0, -3)));
            yield return 30;
            t.Check(GravshipModule.HasComputer(engine), "the flight computer counts for this engine");
            engine.cooldownCompleteTick = Find.TickManager.TicksGame + 60000;
            yield return 260;
            t.Check(engine.cooldownCompleteTick == -1, "cooldown cleared within 250 ticks");
            var console = Keep(Put(map, ThingDef.Named("PilotConsole"), r.CenterCell + new IntVec3(0, 0, -3), Rot4.South));
            yield return 30;
            var pc = console.TryGetComp<CompPilotConsole>();
            t.Check(pc?.engine == engine, "a pilot console linked to the engine");
            engine.launchInfo = new LaunchInfo { quality = 0.05f, doNegativeOutcome = true };
            var job = new LordJob_Ritual();
            AreaKit.SetField(job, "selectedTarget", new TargetInfo(console));
            AccessTools.Method(typeof(Patch_DNDMPerfectLaunch), "Postfix").Invoke(null, new object[] { 1f, job });
            t.Check(engine.launchInfo.quality == 1f && !engine.launchInfo.doNegativeOutcome, "a 0-skill launch (quality 5 %) becomes quality 100 %, no bad landing");
            t.Check(Patched(typeof(RitualOutcomeEffectWorker_GravshipLaunch), "Apply") && Patched(typeof(WorldComponent_GravshipController), "LandingEnded"), "launch and landing patches applied");
            int bad = 0;
            var ctl = Find.GravshipController;
            var gravField = AccessTools.Field(typeof(WorldComponent_GravshipController), "gravship");
            var ship = (Gravship)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
            var engField = AccessTools.GetDeclaredFields(typeof(Gravship)).FirstOrDefault(f => f.FieldType == typeof(Building_GravEngine));
            engField?.SetValue(ship, engine);
            object oldShip = gravField.GetValue(ctl);
            gravField.SetValue(ctl, ship);
            try
            {
                for (int i = 0; i < 20; i++)
                {
                    engine.launchInfo = new LaunchInfo { quality = 0.05f, doNegativeOutcome = true };   // as after an aborted landing (x2 chance)
                    AccessTools.Method(typeof(Patch_DNDMNoBadLanding), "Prefix").Invoke(null, new object[] { ctl });
                    if (engine.launchInfo.doNegativeOutcome) bad++;
                }
            }
            finally { gravField.SetValue(ctl, oldShip); }
            t.Check(engField != null && bad == 0, "20 landings that rolled a bad outcome (also after an abort): " + bad + " bad");

            // 41. inspect gizmo ----------------------------------------------------------------------------------------------------------
            if (!Find.ResearchManager.gravEngineInspected)
            {
                var ins = Gizmo(comp, "DNDM_Gravship_InspectNow".Translate()) as Command_Action;
                t.Check(ins != null && !ins.Disabled, "\"Inspect the grav engine now\" shown on an uninspected engine");
                int quests = Find.QuestManager.QuestsListForReading.Count;
                ins?.action();
                t.Check(Find.ResearchManager.gravEngineInspected && engine.Faction == Faction.OfPlayer, "inspected: the engine is the player's, gravtech is unlocked");
                var basic = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("BasicGravtech");
                t.Check(basic == null || basic.CanStartNow || basic.IsFinished || basic.PrerequisitesCompleted, "BasicGravtech is researchable");
                t.Note("quests " + quests + " → " + Find.QuestManager.QuestsListForReading.Count);
                t.Check(Gizmo(comp, "DNDM_Gravship_InspectNow".Translate()) == null, "the gizmo is gone afterwards");
            }
            else t.Note("the grav engine was already inspected in this game: inspect gizmo not checked");

            // 42. life support (temperature; vacuum needs a space map, see note) -----------------------------------------------------------
            var inner = new CellRect(r.maxX - 5, r.minZ + 1, 3, 3);
            Clear(map, inner.ExpandedBy(1));
            var walls = new List<Thing>();
            var room = BuildRoom(map, inner, walls);
            foreach (var w in walls) Keep(w);
            var ls = Keep(Put(map, T2("LifeSupport", 1), inner.CenterCell));
            room = inner.CenterCell.GetRoom(map);
            // the comp clamps on every rare tick (250 ticks); between two passes a small room drifts toward the outside again (run dgfc_all:
            // 25.8 °C between two passes). Sampled every 10 ticks over two passes: right after a pass it is in range.
            float hot = 99f, cold = -99f;
            room.Temperature = 45f;
            for (int i = 0; i < 52; i++) { yield return 10; float tc = inner.CenterCell.GetRoom(map).Temperature; if (Mathf.Abs(tc - m.tempMax) < Mathf.Abs(hot - m.tempMax)) hot = tc; }
            t.Check(hot <= m.tempMax + 0.5f && hot >= m.tempMin - 0.5f, "Life Support Mk. I: a sealed room at 45 °C is brought into " + m.tempMin + "-" + m.tempMax + " °C by a rare-tick pass (closest sample " + hot.ToString("0.0") + ", outside " + map.mapTemperature.OutdoorTemp.ToString("0") + " °C)");
            inner.CenterCell.GetRoom(map).Temperature = -20f;
            for (int i = 0; i < 52; i++) { yield return 10; float tc = inner.CenterCell.GetRoom(map).Temperature; if (Mathf.Abs(tc - m.tempMin) < Mathf.Abs(cold - m.tempMin)) cold = tc; }
            t.Check(cold >= m.tempMin - 0.5f && cold <= m.tempMax + 0.5f, "and from -20 °C (closest sample " + cold.ToString("0.0") + ")");
            t.Note("vacuum (Mk. I-III, breach proof): on an orbit map at the end of this suite");
            t.Check(Patched(typeof(Room), "get_Vacuum") || Patched(AccessTools.PropertyGetter(typeof(Room), "Vacuum")), "the Room.Vacuum getter is patched (breach proof)");
            // takeoff with a grav anchor (vanilla's or the Devil's): vanilla rebuilds the vacuum data right after the ship left, while the
            // regions are still dirty; MergeRoomsIntoGroups asks for the room beside an open vent or door, which rebuilds the regions
            // inside its own loop over the rooms: "Collection was modified", red (run p3b_sl at takeoff; also in a vanilla-only run).
            // Repro without a launch: a vent in this room's wall, every region dirty, RebuildData. Patch_DNDMVacuumRegionsFirst.
            var ventDef = DefDatabase<ThingDef>.GetNamedSilentFail("Vent");
            var vacuum = map.GetComponent<VacuumComponent>();
            if (ventDef != null && vacuum != null)
            {
                var vent = Keep(GenSpawn.Spawn(ThingMaker.MakeThing(ventDef), new IntVec3(inner.minX - 1, 0, inner.CenterCell.z), map, Rot4.East, WipeMode.Vanish));
                if (vent is Building vb) vb.SetFaction(Faction.OfPlayer);
                map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms();
                bool exchanges = vent is Building bv && bv.ExchangeVacuum;
                // a room elsewhere loses its walls (as the launch site loses the ship): its regions are dirty, this room's are not
                var gone = new List<Thing>();
                if (Field(map, 5, 5, out var r2)) { Clear(map, r2); BuildRoom(map, r2.ContractedBy(1), gone); }
                foreach (var w in gone) w.Destroy(DestroyMode.Vanish);
                bool dirty = map.regionDirtyer.AnyDirty;
                string err = null;
                try { vacuum.RebuildData(); } catch (System.Exception e) { err = e.GetType().Name + ": " + e.Message; }
                t.Check(exchanges && dirty && err == null, "vacuum data rebuilt over dirty regions next to an open vent without an exception (as at a takeoff with a grav anchor)" + (err != null ? ": " + err : !exchanges ? ": the vent does not exchange air" : !dirty ? ": no dirty region (repro not set up)" : ""));
                Gone(vent);
            }
            else t.Note("no vanilla Vent or VacuumComponent: takeoff vacuum check skipped");
            Gone(ls);
            foreach (var w in walls) Gone(w);
            Unroof(map, inner);

            // 43. grav anchor ---------------------------------------------------------------------------------------------------------------
            var anchorDef = GravshipModule.AnchorDef;
            var onSub = r.Min + new IntVec3(2, 0, 2);
            bool subOk = GenConstruct.CanPlaceBlueprintAt(anchorDef, onSub, Rot4.North, map).Accepted;
            t.Check(!subOk, "the anchor is refused on substructure (" + GenConstruct.CanPlaceBlueprintAt(anchorDef, onSub, Rot4.North, map).Reason + ")");
            var offCell = CellFinder.RandomClosewalkCellNear((r.Max + new IntVec3(6, 0, 6)).ClampInsideMap(map), map, 6, c => map.terrainGrid.TerrainAt(c) != TerrainDefOf.Substructure && GenConstruct.CanPlaceBlueprintAt(anchorDef, c, Rot4.North, map).Accepted);
            int launched = 0;
            Action launch = () => launched++;
            int boxes0 = Find.WindowStack.Windows.Count(w => w is Dialog_MessageBox);
            var _ = engine.ValidSubstructure;   // settle the substructure cache first (the walls above dirtied it; vanilla's pawn loop must not rebuild it)
            try { GravshipUtility.PreLaunchConfirmation(engine, launch); }
            catch (Exception e) { t.Note("vanilla PreLaunchConfirmation without an anchor threw on the test map: " + e.Message); }
            int boxes1 = Find.WindowStack.Windows.Count(w => w is Dialog_MessageBox);
            foreach (var b in Find.WindowStack.Windows.OfType<Dialog_MessageBox>().ToList()) b.Close(false);
            t.Note("without an anchor: launch " + launched + ", confirmation windows " + boxes0 + " → " + boxes1);
            var anchor = Keep(Put(map, anchorDef, offCell));
            launched = 0;
            var __ = engine.ValidSubstructure;
            GravshipUtility.PreLaunchConfirmation(engine, launch);
            int boxes2 = Find.WindowStack.Windows.Count(w => w is Dialog_MessageBox);
            foreach (var b in Find.WindowStack.Windows.OfType<Dialog_MessageBox>().ToList()) b.Close(false);
            t.Check(launched == 1 && boxes2 == 0, "with a Devil's anchor: launching asks no abandon confirmation (launch " + launched + ", windows " + boxes2 + ")");
            Gone(engine);
            yield return 2;
            bool keeps = map.AnyBuildingBlockingMapRemoval;
            t.Check(keeps, "a map with only a Devil's anchor (no engine) is never removed");
            t.Check(DNDMAnchorCheck.Any(map.listerThings, ThingDefOf.GravAnchor), "the same-tile landing check sees the Devil's anchor");
            bool transpiled = typeof(CompPilotConsole).GetNestedTypes(AccessTools.all).Concat(new[] { typeof(CompPilotConsole) })
                .SelectMany(ty => ty.GetMethods(AccessTools.all | System.Reflection.BindingFlags.DeclaredOnly))
                .Any(mi => Harmony.GetPatchInfo(mi)?.Transpilers.Any(p => p.owner.StartsWith(HarmonyId)) == true);
            t.Check(transpiled, "the pilot console's same-tile check is transpiled (landing back on the takeoff tile is allowed with a Devil's anchor)");
            Gone(anchor);
            yield return 2;
            t.Check(!DNDMAnchorCheck.Any(map.listerThings, ThingDefOf.GravAnchor), "anchor deconstructed: vanilla again (same tile refused)");
            t.Check(!map.AnyBuildingBlockingMapRemoval || map.listerThings.AnyThingWithDef(ThingDefOf.GravEngine) || map.listerThings.AnyThingWithDef(ThingDefOf.GravAnchor), "without anchor and engine the map is no longer kept by a building");

            foreach (var y in Space(t, g, m)) yield return y;
        }

        /// <summary>
        /// 42 in vacuum: an orbit map is generated (an empty "Space" site on a free orbit tile), rooms of steel walls on substructure
        /// are built there, then removed again with the map. Mk. I: own room; Mk. II: rooms within 14.9; Mk. III: a hole in the roof
        /// (ExposedToSpace) still reads vacuum 0; breachProof off: vanilla vacuum again.
        /// </summary>
        IEnumerable<int> Space(TestContext t, SettingsGuard g, GravshipModule m)
        {
            var home = t.Map;
            var layer = Find.WorldGrid.Orbit;
            if (layer == null) { t.Check(false, "an orbit layer exists"); yield break; }
            PlanetTile tile = PlanetTile.Invalid;
            for (int i = 0; i < 300 && !tile.Valid; i++)
            {
                var c = new PlanetTile(Rand.Range(0, layer.TilesCount), layer);
                if (!Find.WorldObjects.AnyWorldObjectAt(c)) tile = c;
            }
            if (!tile.Valid) { t.Check(false, "a free orbit tile"); yield break; }
            // the plain "Space" world object (map generator Space, what a gravship gets on an empty orbit tile); a settlement def made
            // the settlement gen steps log red errors (no SpawnRect) in run dar1
            var parent = (MapParent)WorldObjectMaker.MakeWorldObject(DefDatabase<WorldObjectDef>.GetNamed("Space"));
            parent.Tile = tile;
            if (parent.def.canHaveFaction) parent.SetFaction(Faction.OfPlayer);
            Find.WorldObjects.Add(parent);
            Map sm = null;
            try { sm = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(70, 1, 70), null); }
            catch (Exception e) { t.Check(false, "orbit map generated: " + e.GetType().Name + " " + e.Message); }
            Current.Game.CurrentMap = home;
            if (sm == null) { parent.Destroy(); yield break; }
            t.Check(sm.Biome.inVacuum, "an orbit map (" + sm.Biome.defName + ", vacuum " + sm.Biome.inVacuum + ")");
            var local = new List<Thing>();
            // a map without pawns is removed by its parent at once (run dar2); a Devil's Grav Anchor keeps it (proves that rule too)
            var keeper = GenSpawn.Spawn(GravshipModule.AnchorDef, new IntVec3(3, 0, 3), sm); keeper.SetFaction(Faction.OfPlayer); local.Add(keeper);
            try
            {
                var ctr = sm.Center;
                // four 3x3 rooms: A, B (6 cells east), C (6 north), D far away (26 east, outside Mk. II's 14.9)
                var rects = new[] { new IntVec3(0, 0, 0), new IntVec3(6, 0, 0), new IntVec3(0, 0, 6), new IntVec3(26, 0, 0) }
                    .Select(o => new CellRect(ctr.x - 12 + o.x, ctr.z - 6 + o.z, 3, 3)).ToArray();
                foreach (var rc in rects)
                {
                    foreach (var c in rc.ExpandedBy(1)) { foreach (var x in c.GetThingList(sm).ToList()) if (!(x is Pawn)) x.Destroy(DestroyMode.Vanish); Substructure(sm, c); }
                    BuildRoom(sm, rc, local);
                }
                yield return 5;
                t.Check(Find.Maps.Contains(sm), "the orbit map stays (kept by the Devil's Grav Anchor, no pawn on it)");
                if (!Find.Maps.Contains(sm)) yield break;
                Room R(int i) => rects[i].CenterCell.GetRoom(sm);
                void Air(float v) { for (int i = 0; i < 4; i++) { var rr = R(i); if (rr != null) rr.Vacuum = v; } }
                t.Check(Enumerable.Range(0, 4).All(i => R(i) != null && !R(i).TouchesMapEdge && !R(i).ExposedToSpace), "four sealed rooms on substructure in orbit");
                Air(1f);
                float v0 = R(0).Vacuum;
                var ls1 = Put(sm, T2("LifeSupport", 1), rects[0].CenterCell); local.Add(ls1);
                yield return 260;
                t.Check(v0 > 0.5f && R(0).Vacuum <= 0.001f && R(1).Vacuum > 0.5f, "Life Support Mk. I: its own room from vacuum " + v0.ToString("0.00") + " to " + R(0).Vacuum.ToString("0.00") + "; the room next door stays at " + R(1).Vacuum.ToString("0.00"));
                Gone(ls1);
                Air(1f);
                var ls2 = Put(sm, T2("LifeSupport", 2), rects[0].CenterCell); local.Add(ls2);
                yield return 260;
                t.Check(R(0).Vacuum <= 0.001f && R(1).Vacuum <= 0.001f && R(2).Vacuum <= 0.001f && R(3).Vacuum > 0.5f, "Life Support Mk. II: the 3 rooms within 14.9 at vacuum 0 (" + string.Join("/", Enumerable.Range(0, 3).Select(i => R(i).Vacuum.ToString("0.00"))) + "), the one 26 cells away untouched (" + R(3).Vacuum.ToString("0.00") + ")");
                Gone(ls2);
                // a hole in the roof of room A: vanilla says vacuum 1 (exposed to space)
                var hole = rects[0].Cells.First(c => c != rects[0].CenterCell);
                sm.roofGrid.SetRoof(hole, null);
                yield return 5;
                t.Check(R(0).ExposedToSpace && R(0).Vacuum >= 0.99f, "a hole in the roof: vanilla vacuum " + R(0).Vacuum.ToString("0.00") + " (exposed " + R(0).ExposedToSpace + ")");
                var ls3 = Put(sm, T2("LifeSupport", 3), rects[1].CenterCell); local.Add(ls3);
                yield return 260;
                t.Check(R(0).Vacuum <= 0.001f, "Life Support Mk. III (in the room next door): the holed room reads vacuum 0 (" + R(0).Vacuum.ToString("0.00") + ")");
                g.Set("dndm.gravshipBreachProof", false); Apply();
                yield return 320;
                t.Check(R(0).Vacuum >= 0.99f, "breachProof off: the hole wins again (" + R(0).Vacuum.ToString("0.00") + ")");
                g.Set("dndm.gravshipBreachProof", true); Apply();
            }
            finally
            {
                foreach (var x in local) if (!x.Destroyed) x.Destroy(DestroyMode.Vanish);
                if (Find.Maps.Contains(sm)) Current.Game.DeinitAndRemoveMap(sm, false);
                if (!parent.Destroyed) parent.Destroy();
                Current.Game.CurrentMap = home;
            }
            t.Check(!Find.Maps.Contains(sm), "the orbit map is removed again");
        }
    }
}
#endif
