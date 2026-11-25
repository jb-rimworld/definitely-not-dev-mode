#if JB_TESTS
// dndm.prepremoval (explicit): the "Prepare this save for removal (all areas)" button of the "Remove the mod" page, on a game that
// holds one of everything (run it after dndm.saveload / dndm.areasave / dndm.consolesave in the build phase of `jbmod removal`):
//   JBFramework/tools/jbmod DefinitelyNotDevMode removal drem_p --build dndm.saveload,dndm.areasave,dndm.consolesave,dndm.prepremoval
// It adds Devil's floors (also under a vanilla floor), a Creator bill and a genepack with a Devil's gene, presses the button (the same
// method), then checks that nothing of DNDM is left in the running game and that a save made now names no class and no def of DNDM.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using Verse;
using static DNDM.Testing.DNDMTestKit;

namespace DNDM.Testing
{
    sealed class PrepRemovalSuite : KitTestSuite
    {
        public override string Name => "dndm.prepremoval";
        public override int MaxTicks => 6000;
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;

        static bool Ours(Def d) => d != null && d.modContentPack == DNDMMod.K.Content;

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            int mark = t.Mark();
            // floors: three on open ground, one under a vanilla floor
            var floors = DefDatabase<TerrainDef>.AllDefsListForReading.Where(Ours).ToList();
            t.Check(floors.Count > 0, "Devil's floors exist (" + floors.Count + ")");
            var c0 = t.FreeCellNearCenter(15);
            int placed = 0;
            for (int i = 0; i < 3 && i < floors.Count; i++) { var c = c0 + new IntVec3(i, 0, 0); if (c.InBounds(map)) { map.terrainGrid.SetTerrain(c, floors[i]); placed++; } }
            var under = c0 + new IntVec3(0, 0, 2);
            var layerable = floors.FirstOrDefault(f => f.layerable);
            if (layerable != null && under.InBounds(map)) { map.terrainGrid.SetTerrain(under, layerable); map.terrainGrid.SetTerrain(under, TerrainDefOf.WoodPlankFloor); }
            t.Check(placed > 0, "Devil's floors laid (" + placed + (layerable != null ? " + one under a wood floor" : "") + ")");
            // a genepack with a Devil's gene lying on the map
            if (ModsConfig.BiotechActive)
            {
                var gene = DefDatabase<GeneDef>.AllDefsListForReading.FirstOrDefault(Ours);
                if (gene != null)
                {
                    var pack = (Genepack)ThingMaker.MakeThing(ThingDefOf.Genepack);
                    pack.Initialize(new List<GeneDef> { gene, DefDatabase<GeneDef>.AllDefsListForReading.First(g => !Ours(g) && g.biostatArc == 0) });
                    GenPlace.TryPlaceThing(pack, t.FreeCellNearCenter(10), map, ThingPlaceMode.Near);
                }
            }
            yield return 60;

            // a gravship in flight (dndm.areasave launches one) keeps its Devil's buildings until it lands: the report says so
            int flying = DNDMSave.InFlight();
            yield return 1;
            int sectionsOn = DNDMRegistry.Modules.Count(m => DNDMSettingsSetup.HasSection(m) && DNDMMod.K.On(m.SectionId));
            var report = DNDMSave.PrepareAll();
            t.Note("prepare all: " + string.Join(" | ", report));
            yield return 120;
            if (flying > 0)
            {
                t.Check(report.Any(l => l.Contains(flying.ToString()) && l == "DNDM_Removal_InFlight".Translate(flying).ToString()), "the report names the " + flying + " Devil's buildings aboard the gravship in flight");
                // the player's way, as the report says: let it land (test builds confirm the landing like the button, LandingConfirm.cs),
                // then press again. The ship arrives 200-400 ticks after its launch, so it may already have landed by now.
                int waited = 0;
                while (waited < 4000 && (DNDMSave.InFlight() > 0 || Find.GravshipController.LandingAreaConfirmationInProgress
                       || WorldComponent_GravshipController.CutsceneInProgress || LongEventHandler.AnyEventNowOrWaiting))
                { waited += 30; yield return 30; }
                int still = DNDMSave.InFlight();
                t.Check(still == 0, "the gravship landed (" + waited + " ticks waited, landings confirmed " + TestLandingConfirm.Confirmed + ", " + still + " still aboard)");
                if (still > 0)
                {
                    // never landed: the ship leaves the world so the rest of the suite still says something (its buildings would stay)
                    foreach (var g in Find.WorldObjects.AllWorldObjects.OfType<RimWorld.Planet.Gravship>().ToList()) Find.WorldObjects.Remove(g);
                    yield return 2;
                }
                else
                {
                    var landed = new List<Thing>();
                    foreach (var m in Find.Maps) ThingOwnerUtility.GetAllThingsRecursively(m, landed, false);
                    int onMaps = landed.Count(x => Ours(x.def));
                    var again = DNDMSave.PrepareAll();
                    t.Note("pressed again after the landing (" + onMaps + " Devil's things on the maps): " + string.Join(" | ", again));
                    t.Check(!again.Contains("DNDM_Removal_InFlight".Translate(flying).ToString()), "pressed again after the landing: nothing reported in flight any more");
                    yield return 120;
                }
            }

            // nothing of DNDM in the running game
            var things = new List<Thing>();
            foreach (var m in Find.Maps) ThingOwnerUtility.GetAllThingsRecursively(m, things, false);
            int ourThings = things.Count(x => Ours(x.def) || (x is MinifiedThing mt && Ours(mt.InnerThing?.def)));
            t.Check(ourThings == 0, "no Devil's thing left on any map (" + ourThings + ")");
            int ourTerrain = 0;
            foreach (var m in Find.Maps) foreach (var c in m.AllCells) { if (Ours(m.terrainGrid.TopTerrainAt(c)) || Ours(m.terrainGrid.UnderTerrainAt(c))) ourTerrain++; }
            t.Check(ourTerrain == 0, "no Devil's floor left (top or under) (" + ourTerrain + ")");
            if (under.InBounds(map)) t.Check(map.terrainGrid.TopTerrainAt(under) == TerrainDefOf.WoodPlankFloor, "the vanilla floor over a Devil's floor stays");
            var pawns = PawnsFinder.All_AliveOrDead.Where(p => p?.health?.hediffSet != null).ToList();
            int hed = pawns.Sum(p => p.health.hediffSet.hediffs.Count(h => Ours(h.def)));
            int genes = pawns.Sum(p => p.genes?.GenesListForReading.Count(g => Ours(g.def)) ?? 0);
            int mem = pawns.Sum(p => p.needs?.mood?.thoughts?.memories?.Memories.Count(x => Ours(x.def)) ?? 0);
            t.Check(hed == 0 && genes == 0 && mem == 0, "no Devil's hediff, gene or memory on any pawn (" + hed + "/" + genes + "/" + mem + ")");
            int packGenes = things.OfType<GeneSetHolderBase>().Sum(h => h.GeneSet?.GenesListForReading.Count(Ours) ?? 0);
            t.Check(packGenes == 0, "no Devil's gene in a genepack, xenogerm or embryo (" + packGenes + ")");
            int bills = Find.Maps.SelectMany(m => m.listerThings.AllThings.OfType<IBillGiver>()).Sum(b => b.BillStack?.Bills.Count(x => Ours(x.recipe)) ?? 0);
            t.Check(bills == 0, "no Creator bill left (" + bills + ")");
            var st = ConsoleState.Instance;
            t.Check(st == null || (st.ledger.Count == 0 && st.frozen.Count == 0 && ConsoleState.Freed.Count == 0), "the Console's notes are cleared");
            int stillOn = DNDMRegistry.Modules.Count(m => DNDMSettingsSetup.HasSection(m) && DNDMMod.K.On(m.SectionId));
            t.Check(sectionsOn > 0 && stillOn == 0, "every area switched off (" + sectionsOn + " were on, " + stillOn + " still on)");
            t.Check(DNDMArchitect.Devils == null || !DNDMArchitect.Devils.AllResolvedDesignators.Any(d => d.Visible && !(d is Designator_Cancel) && !(d is Designator_Deconstruct) && !(d is Designator_RemoveFloor)),
                "the Devil's tab shows no building any more");
            t.CheckNoRedErrors(mark, "preparing for removal: no red error of ours");

            // gold veins: saved by short hash in the compressed thing grid, and MineableGold's number is the one DNDM_Light_FloodLight
            // pushes aside (DNDMHashLayout). Three full-health veins next to the floors; the game without DNDM must read them back.
            var goldDef = DefDatabase<ThingDef>.GetNamedSilentFail("MineableGold");
            int goldPlaced = 0;
            if (goldDef != null)
                for (int i = 0; i < 3; i++)
                {
                    var c = c0 + new IntVec3(i, 0, 5);
                    if (!c.InBounds(map)) continue;
                    foreach (var x in c.GetThingList(map).ToList()) if (!(x is Pawn) && x.def.destroyable) x.Destroy(DestroyMode.Vanish);
                    GenSpawn.Spawn(ThingMaker.MakeThing(goldDef), c, map, WipeMode.Vanish); goldPlaced++;
                }
            t.Note("short hashes of the game that DNDM moves: " + (DNDMHashLayout.Moved.Count == 0 ? "none" : string.Join(", ", DNDMHashLayout.Moved)) + "; gold veins placed: " + goldPlaced);
            t.Check(DNDMHashLayout.Prepared && DNDMHashLayout.WriteWithout(), "after preparing, saves are written as the game without DNDM reads them");

            // a save made now names no class and no def of DNDM (the framework's profile keys "dndm.x" are plain values)
            t.SaveGame("jb_dndm_prepared");
            yield return 2;
            string path = GenFilePaths.FilePathForSavedGame("jb_dndm_prepared");
            if (!File.Exists(path)) { t.Check(false, "the prepared save was written (" + path + ")"); yield break; }
            string xml = File.ReadAllText(path);
            var hits = Regex.Matches(xml, @"DNDM[._][A-Za-z0-9_]+").Cast<Match>().Select(m => m.Value).GroupBy(v => v).OrderByDescending(g => g.Count()).ToList();
            var meta = Regex.Match(xml, "<meta>.*?</meta>", RegexOptions.Singleline).Value;
            t.Check(meta.Length > 0 && !meta.ToLowerInvariant().Contains("definitelynotdevmode"), "the prepared save's header does not list DNDM (the game without it reads it as its own)");
            t.Check(hits.Count == 0, "the prepared save names no class or def of DNDM" + (hits.Count > 0 ? " (" + string.Join(", ", hits.Take(12).Select(g => g.Key + " x" + g.Count())) + ")" : ""));
            yield return 30;
        }
    }
    /// <summary>
    /// dndm.hashload (explicit): run on a save written WITHOUT DNDM (e.g. the end save of `jbmod removal`, which holds the gold veins of
    /// dndm.prepremoval) loaded WITH DNDM: the save's header does not name DNDM, so it is read with the game's numbers
    /// (DNDMHashLayout) and the veins come back as gold, not as a Devil's flood light number.
    ///   jbmod DefinitelyNotDevMode load <removal_out/jb_removal_end.rws> dhl --suites dndm.hashload
    /// </summary>
    sealed class HashLoadSuite : KitTestSuite
    {
        public override string Name => "dndm.hashload";
        public override int MaxTicks => 600;
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;

        public override IEnumerable<int> Run(TestContext t)
        {
            var ids = ScribeMetaHeaderUtility.loadedModIdsList;
            bool named = ids != null && ids.Any(DNDMHashLayout.SameMod);
            t.Check(!named, "the loaded save was written without DNDM (header: " + (ids == null ? "none" : ids.Count + " mods") + ")");
            t.Check(DNDMHashLayout.Without, "it was read with the numbers of the game without DNDM");
            var gold = DefDatabase<ThingDef>.GetNamedSilentFail("MineableGold");
            int veins = gold == null ? 0 : Find.Maps.Sum(m => m.listerThings.ThingsOfDef(gold).Count);
            t.Check(veins >= 3, "gold veins are gold again (" + veins + " on the maps)");
            var flood = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Light_FloodLight");
            int floods = flood == null ? 0 : Find.Maps.Sum(m => m.listerThings.ThingsOfDef(flood).Count);
            t.Check(floods == 0, "no Devil's flood light came out of the save (" + floods + ")");
            yield return 1;
            // the next save of this game names DNDM and is written with the game's own numbers
            t.SaveGame("jb_dndm_hashload");
            yield return 2;
            t.Check(!DNDMHashLayout.Without, "saving again uses the game's own numbers (the header now names DNDM)");
        }
    }
}
#endif
