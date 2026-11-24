#if JB_TESTS
// dndm.consolesave (explicit, two phases): handoff DNDM_Console.md tests 7, 11 and 19 across a save: kept-full needs, a pawn freed from
// work incapabilities and the ledger survive save/load (and the needs keep being topped up after the load).
//   JBFramework/tools/jbmod DefinitelyNotDevMode _two dndm_cs dndm.consolesave,kit.saveload
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JBFramework.Testing;
using RimWorld;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class ConsoleSaveSuite : KitTestSuite
    {
        public override string Name => "dndm.consolesave";
        public override int MaxTicks => 6000;
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;

        static string ListFile => Path.Combine(Path.GetTempPath(), "dndm_consolesave.txt");

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            bool phase2 = File.Exists(ListFile) && map.listerThings.ThingsOfDef(ConsoleKit.Console).Any();
            var it = phase2 ? Load(t, map) : Build(t, map);
            foreach (var y in it) yield return y;
        }

        IEnumerable<int> Build(TestContext t, Map map)
        {
            if (File.Exists(ListFile)) File.Delete(ListFile);
            var cell = t.FreeCellNearCenter();
            var con = Spawn(map, ConsoleKit.Console, null, cell, Rot4.North) as Building_DNDMConsole;
            Pawn p = null;
            for (int i = 0; i < 200 && p == null; i++)
            {
                var c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true, developmentalStages: DevelopmentalStage.Adult, allowAddictions: false));
                if (c.WorkTagIsDisabled(WorkTags.Violent) || c.WorkTagIsDisabled(WorkTags.Social)) p = c; else c.Destroy();
            }
            if (p == null) { t.Check(false, "phase 1: an incapable colonist"); yield break; }
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(cell, map, 5f), map);
            var dlg = new Dialog_DNDMConsole(con, p);
            dlg.ActFreezeAll();
            dlg.ActFreed(true);
            dlg.ActSkill(SkillDefOf.Cooking, 17);
            int n = ConsoleKit.Comp.ledger.Count(e => e.consoleId == con.thingIDNumber);
            t.Check(n == 3 && GameComponent_DNDMConsole.Freed.Contains(p.thingIDNumber) && ConsoleKit.Comp.IsFrozen(p, NeedDefOf.Food), "phase 1: kept full, freed, 3 ledger lines");
            File.WriteAllText(ListFile, p.ThingID + "|" + con.ThingID + "|" + n);
            yield return 2;
        }

        IEnumerable<int> Load(TestContext t, Map map)
        {
            var parts = File.ReadAllText(ListFile).Split('|');
            File.Delete(ListFile);
            var p = map.mapPawns.AllPawns.FirstOrDefault(x => x.ThingID == parts[0]);
            var con = map.listerThings.AllThings.FirstOrDefault(x => x.ThingID == parts[1]);
            t.Check(p != null && con != null, "phase 2: pawn and console back");
            if (p == null || con == null) yield break;
            var comp = ConsoleKit.Comp;
            t.Check(comp.ledger.Count(e => e.consoleId == con.thingIDNumber) == int.Parse(parts[2]), "phase 2: ledger lines survived");
            t.Check(comp.IsFrozen(p, NeedDefOf.Food) && comp.IsFrozen(p, NeedDefOf.Rest), "phase 2: kept-full needs survived");
            t.Check(GameComponent_DNDMConsole.Freed.Contains(p.thingIDNumber) && !p.WorkTagIsDisabled(WorkTags.Violent) && !p.WorkTagIsDisabled(WorkTags.Social), "phase 2: still free from work incapabilities");
            t.Check(p.skills.GetSkill(SkillDefOf.Cooking).Level == 17, "phase 2: the skill edit stayed");
            p.needs.food.CurLevelPercentage = 0.1f;
            yield return 130;
            t.Check(p.needs.food.CurLevelPercentage > 0.99f, "phase 2: needs are still topped up after the load");
        }
    }
}
#endif
