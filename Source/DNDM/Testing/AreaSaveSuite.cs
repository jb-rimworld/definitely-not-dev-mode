#if JB_TESTS
// dndm.areasave (explicit, two phases): merged handoff DNDM_Areas_merged.md test 4 (save/load with one of everything of the DLC areas),
// 46 (save/load mid-flight) and 54 (the monolith dial's Hold survives save/load).
//   JBFramework/tools/jbmod DefinitelyNotDevMode _two dndm_as dndm.areasave,kit.saveload
// Phase 1 sets up: a child in a Devil's Growth Vat, 3 packs in a Devil's Gene Bank, a mechanitor with the Devil's band hediff, a colonist
// with Devil's genes (Hunger Mk. II = Gene_DNDMHunger + Hediff_DNDMHunger), a revenant on a Mk. III platform, a dial holding the monolith
// (with a quest countdown kept), and a gravship launched with a Devil's Grav Anchor on the map (the map stays) that is still in flight
// when kit.saveload saves. Phase 2 (after the load) finds every piece again; red errors are counted by the harness.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AreaSaveSuite : KitTestSuite
    {
        public override string Name => "dndm.areasave";
        public override int MaxTicks => 20000;
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;

        static string ListFile => Path.Combine(Path.GetTempPath(), "dndm_areasave.txt");   // same in both phases
        static ThingDef G(string fam, int tier = 0) => T("DNDM_Gravship_" + fam + (tier > 0 ? "_Mk" + KitTiers.Roman(tier) : ""));

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            bool phase2 = t.Phase == 2;
            var it = phase2 ? Load(t, map) : Build(t, map);
            foreach (var y in it) yield return y;
        }

        // ------------------------------------------------------------------------------------------------------------------ phase 1
        IEnumerable<int> Build(TestContext t, Map map)
        {
            var facts = new List<string>();
            if (File.Exists(ListFile)) File.Delete(ListFile);
            if (!Field(map, 30, 18, out var r)) { t.Check(false, "a free 30x18 field"); yield break; }
            Clear(map, r);

            // Genes: vat with a child, bank with 3 packs, band node + mechanitor, hunger gene
            var gm = GenesModule.Instance;
            if (gm != null)
            {
                var vat = Spawn(map, gm.vat, null, r.Min + new IntVec3(1, 0, 1), Rot4.North) as Building_DNDMGrowthVat;
                var child = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true,
                    developmentalStages: DevelopmentalStage.Child, fixedBiologicalAge: 5f, fixedChronologicalAge: 5f, allowAddictions: false));
                GenSpawn.Spawn(child, vat.InteractionCell, map);
                vat.SelectedPawn = child;
                vat.TryAcceptPawn(child);
                vat.speedTier = 1;
                t.Check(vat.innerContainer.Contains(child), "phase 1: a child in the Devil's Growth Vat");
                facts.Add("vat|" + child.ThingID + "|" + vat.speedTier);

                var bank = Spawn(map, gm.banks[0], null, r.Min + new IntVec3(5, 0, 1), Rot4.North);
                var bc = bank.TryGetComp<CompGenepackContainer>();
                foreach (var n in new[] { "DNDM_Gene_Fast", "DNDM_Gene_Immortal", "Hemogenic" })
                {
                    var pack = (Genepack)ThingMaker.MakeThing(ThingDefOf.Genepack);
                    pack.Initialize(new List<GeneDef> { DefDatabase<GeneDef>.GetNamed(n) });
                    bc.innerContainer.TryAdd(pack);
                }
                t.Check(bc.ContainedGenepacks.Count == 3, "phase 1: 3 packs in the Devil's Gene Bank");
                facts.Add("bank|" + bank.ThingID + "|" + bc.ContainedGenepacks.Count);

                var mech = Colonist(map, r.Min + new IntVec3(9, 0, 3));
                mech.health.AddHediff(HediffDefOf.MechlinkImplant, mech.health.hediffSet.GetBrain());
                PawnComponentsUtility.AddAndRemoveDynamicComponents(mech);
                Spawn(map, gm.bands[0], null, r.Min + new IntVec3(9, 0, 1), Rot4.North);
                var eater = Colonist(map, r.Min + new IntVec3(11, 0, 3));
                eater.genes.AddGene(DefDatabase<GeneDef>.GetNamed("DNDM_Gene_Hunger_MkII"), true);
                yield return 320;
                var bh = mech.health.hediffSet.GetFirstHediffOfDef(gm.bandHediff) as Hediff_DNDMBand;
                // +20 from this Mk. I node; more when another suite of the run (dndm.saveload) placed band nodes of every tier
                int others = map.listerThings.AllThings.Count(x => gm.bands.Contains(x.def)) - 1;
                t.Check(bh != null && (others > 0 ? bh.Bonus >= 20 : bh.Bonus == 20), "phase 1: the mechanitor has the Devil's band (+" + bh?.Bonus + (others > 0 ? ", " + others + " more band nodes on the map" : "") + ")");
                facts.Add("band|" + mech.ThingID + "|" + mech.mechanitor.TotalBandwidth);
                t.Check(eater.health.hediffSet.hediffs.Any(h => h is Hediff_DNDMHunger), "phase 1: a colonist with Hunger Mk. II (gene + hediff)");
                facts.Add("hunger|" + eater.ThingID);
            }
            else t.Note("no Biotech: genes part skipped");

            // Anomaly: revenant on a Mk. III platform, dial holding the monolith
            if (ModsConfig.AnomalyActive)
            {
                var pl3 = Spawn(map, T("DNDM_Anomaly_HoldingPlatform_MkIII"), null, r.Min + new IntVec3(15, 0, 2), Rot4.North) as Building_HoldingPlatform;
                var rev = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("Revenant"), Faction.OfEntities, forceGenerateNewPawn: true));
                pl3.innerContainer.TryAdd(rev);
                rev.TryGetComp<CompHoldingPlatformTarget>()?.Notify_HeldOnPlatform(pl3.innerContainer);
                t.Check(pl3.HeldPawn == rev, "phase 1: a revenant held on the Mk. III platform");
                facts.Add("held|" + pl3.ThingID + "|" + rev.ThingID);
                var dial = Spawn(map, T("DNDM_Anomaly_MonolithDial"), null, r.Min + new IntVec3(19, 0, 2), Rot4.North);
                var dc = dial.TryGetComp<CompDevilsMonolithDial>();
                dc.hold = true; dc.heldAutoTick = 7654321;
                facts.Add("dial|" + dial.ThingID);
            }
            else t.Note("no Anomaly: anomaly part skipped");

            // Gravship: a small ship (engine, Devil's thruster + fuel tank + flight computer) launched with a Devil's anchor on the map
            // DNDM_NO_FLIGHT=1 (removal runs): no ship in flight; landing needs a player's choice the probe cannot give
            if (System.Environment.GetEnvironmentVariable("DNDM_NO_FLIGHT") == "1") t.Note("DNDM_NO_FLIGHT: gravship part skipped");
            else if (ModsConfig.OdysseyActive && GravshipModule.Instance != null)
            {
                var ship = new CellRect(r.minX + 2, r.minZ + 8, 12, 8);
                foreach (var c in ship) Substructure(map, c);
                var engine = Put(map, ThingDefOf.GravEngine, ship.CenterCell) as Building_GravEngine;
                foreach (var c in CellRect.FromLimits(ship.minX - 7, ship.CenterCell.z - 2, ship.minX - 1, ship.CenterCell.z + 2).ClipInsideMap(map))
                    foreach (var x in c.GetThingList(map).ToList()) if (!(x is Pawn) && x.def.destroyable) x.Destroy(DestroyMode.Vanish);
                Put(map, G("Thruster", 1), new IntVec3(ship.minX, 0, ship.CenterCell.z), Rot4.East);
                var tank = Put(map, G("FuelTank", 1), ship.CenterCell + new IntVec3(3, 0, 2));
                Put(map, GravshipModule.ComputerDef, ship.CenterCell + new IntVec3(3, 0, -2));
                var anchorCell = CellFinder.RandomClosewalkCellNear(new IntVec3(r.maxX - 2, 0, r.maxZ - 2), map, 6,
                    c => map.terrainGrid.TerrainAt(c) != TerrainDefOf.Substructure && GenConstruct.CanPlaceBlueprintAt(GravshipModule.AnchorDef, c, Rot4.North, map).Accepted);
                Put(map, GravshipModule.AnchorDef, anchorCell);
                // no pawn rides along: everyone off the substructure
                foreach (var p in map.mapPawns.AllPawnsSpawned.ToList()) if (ship.ExpandedBy(1).Contains(p.Position)) { p.Position = CellFinder.RandomClosewalkCellNear(r.CenterCell + new IntVec3(0, 0, -6), map, 4); p.Notify_Teleported(); }
                yield return 30;
                t.Check(engine != null && engine.Spawned && engine.OnValidSubstructure(tank), "phase 1: a grav engine with a Devil's thruster, fuel tank and flight computer on substructure");
                if (!TileFinder.TryFindPassableTileWithTraversalDistance(map.Tile, 15, 30, out var target)) target = map.Tile;
                int maps0 = Find.Maps.Count;
                // a real launch always sets launchInfo (pilot ritual, or the dev "launch instantly" button); vanilla LandingEnded reads it
                engine.launchInfo = new LaunchInfo { quality = 1f, doNegativeOutcome = false };
                Find.GravshipController.InitiateTakeoff(engine, target);
                var w = new Wait();
                foreach (var y in w.Until(() => Find.WorldObjects.AllWorldObjects.OfType<Gravship>().Any(), 6000)) yield return y;
                var gs = Find.WorldObjects.AllWorldObjects.OfType<Gravship>().FirstOrDefault();
                Current.Game.CurrentMap = map;
                t.Check(gs != null, "phase 1: the gravship took off and travels (" + w.Ticks + " ticks; to tile " + target + ")");
                t.Check(Find.Maps.Contains(map) && Find.Maps.Count == maps0, "the Devil's Grav Anchor kept the takeoff map (maps " + maps0 + " → " + Find.Maps.Count + ")");
                if (gs != null)
                {
                    int devils = gs.Things.Count(x => x.def.GetModExtension<DNDMDefExtension>() != null);
                    t.Check(devils >= 2, "the Devil's buildings are on board (" + devils + ")");
                    facts.Add("ship|" + gs.ID + "|" + devils + "|" + gs.destinationTile + "|" + engine.ThingID);
                }
            }
            else t.Note("no Odyssey: gravship part skipped");

            File.WriteAllLines(ListFile, facts);
            t.Note("phase 1 facts: " + string.Join("; ", facts));
            yield return 30;
        }

        // ------------------------------------------------------------------------------------------------------------------ phase 2
        IEnumerable<int> Load(TestContext t, Map map)
        {
            var facts = File.ReadAllLines(ListFile).Select(l => l.Split('|')).ToList();
            t.Check(facts.Count > 0, "phase 2: the facts of phase 1 (" + facts.Count + ")");
            Thing ById(string id) => map.listerThings.AllThings.FirstOrDefault(x => x.ThingID == id);
            Pawn PawnById(string id) => PawnsFinder.All_AliveOrDead.FirstOrDefault(x => x.ThingID == id);
            foreach (var f in facts)
            {
                switch (f[0])
                {
                    case "vat":
                    {
                        // the vat that holds the child (dndm.saveload in the same run places an empty one too)
                        var vat = map.listerThings.AllThings.OfType<Building_DNDMGrowthVat>().FirstOrDefault(v => v.innerContainer.Any(x => x.ThingID == f[1]))
                                  ?? map.listerThings.AllThings.OfType<Building_DNDMGrowthVat>().FirstOrDefault();
                        var child = vat?.innerContainer.OfType<Pawn>().FirstOrDefault();
                        t.Check(child != null && child.ThingID == f[1] && vat.speedTier.ToString() == f[2] && vat.Working, "the child is still in the vat, speed Mk. " + vat?.speedTier + ", working " + vat?.Working);
                        break;
                    }
                    case "bank":
                    {
                        var bc = ById(f[1])?.TryGetComp<CompGenepackContainer>();
                        t.Check(bc != null && bc.ContainedGenepacks.Count.ToString() == f[2], "the gene bank still holds its packs (" + bc?.ContainedGenepacks.Count + "/" + f[2] + ")");
                        break;
                    }
                    case "band":
                    {
                        var mech = PawnById(f[1]);
                        var bh = mech?.health.hediffSet.hediffs.OfType<Hediff_DNDMBand>().FirstOrDefault();
                        // the bonus follows the band nodes standing now (dndm.saveload in the same run adds nodes after this suite's phase 1)
                        var gm2 = GenesModule.Instance;
                        int expect = 0;
                        for (int ti = 0; ti < 3; ti++) if (gm2?.bands[ti] != null) expect += map.listerThings.ThingsOfDef(gm2.bands[ti]).Count(x => x.Faction == Faction.OfPlayer) * gm2.BandBonus(ti + 1);
                        t.Check(bh != null && bh.Bonus == expect, "the band hediff is back, +" + bh?.Bonus + " = the nodes on the map (" + expect + "; bandwidth " + mech?.mechanitor?.TotalBandwidth + ", was " + f[2] + " before other nodes were placed)");
                        break;
                    }
                    case "hunger":
                    {
                        var p = PawnById(f[1]);
                        t.Check(p != null && p.genes.GenesListForReading.Any(x => x is Gene_DNDMHunger) && p.health.hediffSet.hediffs.Any(h => h is Hediff_DNDMHunger), "the Hunger Mk. II gene and its hediff are back");
                        break;
                    }
                    case "held":
                    {
                        var pl = ById(f[1]) as Building_HoldingPlatform;
                        t.Check(pl?.HeldPawn?.ThingID == f[2], "the revenant is still held on the Mk. III platform (" + pl?.HeldPawn?.LabelShort + ")");
                        float mtb = pl?.HeldPawn != null ? ContainmentUtility.InitiateEscapeMtbDays(pl.HeldPawn) : 0f;
                        t.Check(mtb < 0f, "and still never escapes after the load (MTB " + mtb + ")");
                        break;
                    }
                    case "dial":
                    {
                        var dc = ById(f[1])?.TryGetComp<CompDevilsMonolithDial>();
                        t.Check(dc != null && dc.hold && dc.heldAutoTick == 7654321, "the monolith dial still holds (hold " + dc?.hold + ", kept countdown " + dc?.heldAutoTick + ")");
                        break;
                    }
                    case "ship":
                    {
                        // the ship may already have arrived during the harness's start delay (TestLandingConfirm clicked "Confirm landing")
                        var gs = Find.WorldObjects.AllWorldObjects.OfType<Gravship>().FirstOrDefault(x => x.ID.ToString() == f[1]);
                        if (gs != null)
                        {
                            int devils = gs.Things.Count(x => x.def.GetModExtension<DNDMDefExtension>() != null);
                            t.Check(devils.ToString() == f[2], "the gravship is still in flight with its Devil's buildings (" + devils + "/" + f[2] + ", destination " + gs.destinationTile + ")");
                        }
                        else t.Note("the gravship had already arrived when this suite started");
                        // the player's case: it lands (landing confirmed like a click), the buildings stand on the landing map, the game plays on
                        var w = new Wait();
                        foreach (var y in w.Until(() => !Find.WorldObjects.AllWorldObjects.OfType<Gravship>().Any() && Find.CurrentGravship == null
                            && !WorldComponent_GravshipController.CutsceneInProgress && !Find.GravshipController.LandingAreaConfirmationInProgress, 6000)) yield return y;
                        var engines = Find.Maps.SelectMany(m => m.listerThings.ThingsOfDef(ThingDefOf.GravEngine)).OfType<Building_GravEngine>().ToList();
                        var engine = engines.FirstOrDefault(e => f.Length > 4 && e.ThingID == f[4])
                                     ?? engines.FirstOrDefault(e => e.Map == TestLandingConfirm.LastLandingMap);
                        t.Note("grav engines on the maps after the landing: " + string.Join(", ", engines.Select(e => e.ThingID + " on " + e.Map)) + " (launched: " + (f.Length > 4 ? f[4] : "?") + ")");
                        int landed = engine == null ? -1 : engine.Map.listerThings.AllThings.Count(x => x.def.GetModExtension<DNDMDefExtension>() != null && engine.ValidSubstructure.Contains(x.Position));
                        t.Check(w.Ok && engine != null && engine.Spawned && landed.ToString() == f[2], "the gravship landed with its Devil's buildings (" + landed + "/" + f[2] + " on " + engine?.Map + "; landings confirmed in this run " + TestLandingConfirm.Confirmed + ")");
                        int t0 = Find.TickManager.TicksGame;
                        yield return 600;
                        t.Check(Find.TickManager.TicksGame - t0 >= 600, "the game plays on after the landing (" + (Find.TickManager.TicksGame - t0) + " ticks)");
                        break;
                    }
                }
            }
            t.Note("red errors after the load are counted by the harness for the whole run (exit code)");
        }
    }
}
#endif
