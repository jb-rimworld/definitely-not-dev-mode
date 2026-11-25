#if JB_TESTS
// dndm.review (runs in every `test all`): one check (or a few) per defect the two independent reviews of 25.11.2026 found, so each
// fix stays fixed, plus the small features built from the player review (finish research, new colonist, clear skies).
// Numbers: P = player review finding, C = code review finding (handoff DefinitelyNotDevMode.md, "State after review").
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class ReviewSuite : KitTestSuite
    {
        public override string Name => "dndm.review";
        public override int MaxTicks => 30000;

        readonly List<Thing> made = new List<Thing>();
        T Keep<T>(T x) where T : Thing { if (x != null) made.Add(x); return x; }

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                ConsoleKit.CloseAll();
                foreach (var x in made) Gone(x);
                made.Clear();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var map = t.Map;
            int mark = t.Mark();
            if (!Field(map, 30, 20, out var r)) { t.Check(false, "a free 30x20 field"); yield break; }
            Clear(map, r);

            // ------------------------------------------------ C1: a Defense family switched off and on is back in the tab, vanilla untouched
            var wallDes = DefDatabase<DesignationCategoryDef>.GetNamed("Structure").AllResolvedDesignators.OfType<Designator_Build>().FirstOrDefault(d => d.PlacingDef == ThingDefOf.Wall);
            var barricade = T("DNDM_Defense_Barricade");
            foreach (var key in new[] { "dndm.defenseCover", "dndm.defenseTurrets", "dndm.defenseTraps" })
            {
                g.Set(key, false); Apply();
                g.Set(key, true); Apply();
            }
            t.Check(barricade != null && barricade.designationCategory == DNDMArchitect.Devils, "C1: the barricade keeps its architect tab after its family was switched off and on");
            t.Check(EntryOf(barricade) != null && EntryOf(barricade).Visible, "C1: the cover entry is visible again in the Devil's tab");
            var wallDes2 = DefDatabase<DesignationCategoryDef>.GetNamed("Structure").AllResolvedDesignators.OfType<Designator_Build>().FirstOrDefault(d => d.PlacingDef == ThingDefOf.Wall);
            t.Check(wallDes != null && ReferenceEquals(wallDes, wallDes2), "C1: the vanilla Wall designator is the same object (no ResolveReferences on the architect, B2)");

            // ------------------------------------------------ P1: "also stop" stops power, light and heat; doors keep working
            var reactor = Keep(Spawn(map, T("DNDM_Reactor_MkI"), null, r.Min + new IntVec3(2, 0, 2), Rot4.North));
            var lamp = Keep(Spawn(map, T("DNDM_Light_StandingLamp"), null, r.Min + new IntVec3(6, 0, 2), Rot4.North));
            var fire = Keep(Spawn(map, T("DNDM_Campfire"), null, r.Min + new IntVec3(9, 0, 2), Rot4.North));
            var door = Keep(Spawn(map, T("DNDM_Extras_InstantDoor_MkI"), ThingDefOf.WoodLog, r.Min + new IntVec3(12, 0, 2), Rot4.North));
            yield return 300;
            var pp = reactor.TryGetComp<CompPowerPlant>();
            var glow = lamp.TryGetComp<CompGlower>();
            var heat = fire?.TryGetComp<CompHeatPusher>();
            t.Check(pp != null && pp.PowerOutput > 1000f && glow != null && glow.Glows, "P1: reactor (" + pp?.PowerOutput + " W) and lamp work with defaults");
            g.Set("dndm.offStopsStanding", true);
            g.Section("power", false); g.Section("light", false); g.Section("temperature", false); g.Section("extras", false);
            Apply();
            yield return 300;
            t.Check(pp != null && pp.PowerOutput == 0f, "P1: with the area off and 'also stop' on, the reactor gives 0 W (" + pp?.PowerOutput + ")");
            t.Check(glow != null && !glow.Glows, "P1: the lamp goes dark");
            t.Check(heat == null || !heat.ShouldPushHeatNow, "P1: the campfire pushes no heat");
            t.Check(DNDMAreas.NeverStops(door) && !DNDMAreas.Stopped(door), "P1: an instant door never stops (no trapped pawns)");
            string insp = ((ThingWithComps)door).GetInspectString() ?? "";
            t.Check(insp.Contains("DNDM_AreaOffKeepsAlways".Translate().ToString()), "P1: the door's inspect line says it keeps working");
            string rinsp = ((ThingWithComps)reactor).GetInspectString() ?? "";
            t.Check(rinsp.Contains("DNDM_AreaOffStopped".Translate().ToString()), "P1: the reactor's inspect line says it stopped, and it did");
            g.Section("power", true); g.Section("light", true); g.Section("temperature", true); g.Section("extras", true);
            g.Set("dndm.offStopsStanding", false);
            Apply();
            yield return 300;
            t.Check(pp != null && pp.PowerOutput > 1000f && glow.Glows, "P1: switched on again: power and light are back");

            // ------------------------------------------------ P4: the campfire cools a hot room, a cooler heats a cold one (strict thermostats, default)
            var roomA = new CellRect(r.Min.x + 2, r.Min.z + 8, 3, 3);
            var roomB = new CellRect(r.Min.x + 8, r.Min.z + 8, 3, 3);
            var ra = BuildRoom(map, roomA, made);
            var rb = BuildRoom(map, roomB, made);
            Keep(Spawn(map, T("DNDM_Campfire"), null, roomA.CenterCell, Rot4.North));
            Keep(Spawn(map, T("DNDM_CoolerMkI"), null, roomB.CenterCell, Rot4.North));
            yield return 10;
            if (ra != null) ra.Temperature = 45f;
            if (rb != null) rb.Temperature = -25f;
            yield return 400;
            float ta = ra?.Temperature ?? 999f, tb = rb?.Temperature ?? 999f;
            t.Check(ra != null && ta < 35f, "P4: the Devil's Campfire cools a 45 °C room (now " + ta.ToString("0.#") + " °C, target 23)");
            t.Check(rb != null && tb > 5f, "P4: the Devil's Cooler Mk. I heats a -25 °C room (now " + tb.ToString("0.#") + " °C, target 18)");

            // ------------------------------------------------ P3 mud text, P7 family summary, P9 healing station, P17 creator inspect, P18 texts
            var mud = DefDatabase<TerrainDef>.AllDefsListForReading.FirstOrDefault(d => d.defName.StartsWith("DNDM_Floor_Mud"));
            string whoStart = "DNDM_Floors_MudWho_Hostile".Translate("\u00a7").Resolve().Split('\u00a7')[0];
            t.Check(mud != null && mud.description.Contains(whoStart) && !mud.description.Contains("{"), "P3: mud description names the factor in a whole sentence: " + mud?.description);
            var lightEntry = EntryOf(T("DNDM_Light_StandingLamp"));
            var grp = T("DNDM_Light_StandingLamp")?.designatorDropdown;
            t.Check(lightEntry != null && grp != null && lightEntry.Desc == grp.description, "P7: a family entry shows its own summary, not its first member's (" + lightEntry?.Desc + ")");
            var ex = ExtrasModule.Instance;
            t.Check(ex != null && Mathf.Abs(ex.HealHpPerDay(1) - 720f) < 1f && Mathf.Abs(ex.HealHpPerDay(3) - 24000f) < 1f, "P9: healing station 720 / 24,000 HP a day at Mk. I / III (" + ex?.HealHpPerDay(1) + " / " + ex?.HealHpPerDay(3) + ")");
            var creator = Keep(Spawn(map, T("DNDM_Replicator_MkI"), null, r.Min + new IntVec3(16, 0, 2), Rot4.North));
            string cinsp = creator == null ? "" : ((ThingWithComps)creator).GetInspectString() ?? "";
            var cpow = creator?.TryGetComp<CompPowerTrader>();
            t.Check(creator != null && cpow != null && cpow.CompInspectStringExtra().NullOrEmpty(),
                "P17: the Creator's inspect pane shows no power line while it needs no power: " + cinsp.Replace("\n", " / "));
            var door1 = T("DNDM_Extras_InstantDoor_MkIII");
            t.Check(door1 != null && !door1.description.Contains(" 1 ticks"), "P18: no '1 ticks' in the instant door text");

            // ------------------------------------------------ P8: a free wall says nothing about switched-off areas
            var free = T("DNDM_Wall_Free_MkI");
            if (free != null)
            {
                var fw = Keep(Spawn(map, free, null, r.Min + new IntVec3(20, 0, 2), Rot4.North)) as ThingWithComps;
                string finsp = fw?.GetInspectString() ?? "";
                t.Check(fw != null && !finsp.Contains("DNDM_AreaOffKeeps".Translate().ToString()), "P8: a free wall (hidden by default) has no 'area switched off' line");
            }

            // ------------------------------------------------ P15: Diagnosis counts floors
            var floors = DNDMRegistry.Get<FloorsModule>();
            var lines = DNDMMod.K.DiagnosisReport() ?? "";
            t.Check(floors != null && !lines.Contains("Floors: 0 defs"), "P15: the Diagnosis report counts the Devil's floors");

            // ------------------------------------------------ P12: finish research, new colonist, clear skies
            var bank = Keep(Spawn(map, T("DNDM_Extras_ResearchBank_MkI"), null, r.Min + new IntVec3(22, 0, 8), Rot4.North));
            var proj = DefDatabase<ResearchProjectDef>.AllDefsListForReading.FirstOrDefault(p => !p.IsFinished && p.CanStartNow && p.knowledgeCategory == null);
            if (proj != null)
            {
                Find.ResearchManager.SetCurrentProject(proj);
                var fin = bank.GetGizmos().OfType<Command_Action>().FirstOrDefault(c => c.defaultDesc == "DNDM_Extras_FinishResearch_Desc".Translate());
                t.Check(fin != null && !fin.Disabled, "P12: the Research Bank offers 'Finish " + proj.LabelCap + "'");
                fin?.action();
                t.Check(proj.IsFinished, "P12: the project is finished");
                foreach (var l in Find.LetterStack.LettersListForReading.ToList()) Find.LetterStack.RemoveLetter(l);
            }
            else t.Note("no startable research project left: finish-research not checked");
            var con = Keep(Spawn(map, ConsoleKit.Console, null, r.Min + new IntVec3(24, 0, 14), Rot4.North));
            int before = map.mapPawns.FreeColonistsSpawnedCount;
            var newcomer = ConsoleWorld.Newcomer(con);
            Keep(newcomer);
            t.Check(newcomer != null && newcomer.Faction == Faction.OfPlayer && map.mapPawns.FreeColonistsSpawnedCount == before + 1, "P12: 'New colonist' brings one more colonist");
            var cond = GameConditionMaker.MakeCondition(GameConditionDefOf.ToxicFallout, 60000);
            map.gameConditionManager.RegisterCondition(cond);
            yield return 2;
            int ended = ConsoleWorld.ClearSkies(map);
            yield return 2;
            t.Check(ended >= 1 && !map.gameConditionManager.ConditionIsActive(GameConditionDefOf.ToxicFallout), "P12: 'Clear skies' ends toxic fallout (" + ended + " ended)");

            // ------------------------------------------------ C2: undo after the pawn died is refused, a dead pawn is not edited, its corpse is selected
            var p = Keep(Colonist(map, con.Position));
            p.Position = con.Position; p.Notify_Teleported(); p.jobs.StopAll(); if (p.drafter != null) p.drafter.Drafted = true;
            var dlg = new Dialog_DNDMConsole((Building_DNDMConsole)con, p) { forcePause = false };
            Find.WindowStack.Add(dlg);
            yield return 2;
            var heart = p.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Heart);
            dlg.ActHediffOn(HediffDefOf.MissingBodyPart, true, heart, 1f);
            yield return 30;
            t.Check(p.Dead, "C2: a missing heart kills the pawn");
            int undos = dlg.UndoCount;
            dlg.Undo();
            t.Check(p.Dead && dlg.UndoCount == undos - 1 && p.health.hediffSet.hediffs.Any(h => h.def == HediffDefOf.MissingBodyPart),
                "C2: undo on the dead pawn is refused (still dead, the missing heart stays, the step is gone)");
            dlg.RefreshTargets(true);
            t.Check(dlg.pawn == null || !dlg.pawn.Dead, "C2: the dead pawn is no longer the console's target");
            dlg.Close(false);
            if (p.Corpse != null) Keep(p.Corpse);

            // ------------------------------------------------ C3: Devil's genes and the band leave with a pawn that leaves the player
            if (ModsConfig.BiotechActive && GenesModule.Instance != null)
            {
                var q = Keep(Colonist(map, r.Min + new IntVec3(4, 0, 16)));
                var gd = DefDatabase<GeneDef>.GetNamedSilentFail("DNDM_Gene_Work_MkI");
                q.genes.AddGene(gd, true);
                var other = Find.FactionManager.AllFactions.FirstOrDefault(f => !f.IsPlayer && !f.Hidden && f.def.humanlikeFaction && !f.defeated && !f.HostileTo(Faction.OfPlayer));
                if (other != null && gd != null)
                {
                    q.SetFaction(other);
                    t.Check(!q.genes.GenesListForReading.Any(x => x.def == gd) && GenesAway.Holds(q), "C3: a colonist who joins another faction loses the Devil's gene (kept back)");
                    q.SetFaction(Faction.OfPlayer);
                    t.Check(q.genes.GenesListForReading.Any(x => x.def == gd) && !GenesAway.Holds(q), "C3: back in the colony, the gene is back");
                }
                else t.Note("no other humanlike faction or gene def: C3 not checked");
            }

            // ------------------------------------------------ C5: gene undo puts the same Gene object back (state kept)
            if (ModsConfig.BiotechActive)
            {
                var s = Keep(Colonist(map, con.Position));
                s.Position = con.Position; s.Notify_Teleported(); s.jobs.StopAll(); if (s.drafter != null) s.drafter.Drafted = true;
                var dlg2 = new Dialog_DNDMConsole((Building_DNDMConsole)con, s) { forcePause = false };
                Find.WindowStack.Add(dlg2);
                yield return 2;
                var gene = s.genes.GenesListForReading.FirstOrDefault();
                if (gene != null)
                {
                    dlg2.ActGeneOff(gene);
                    dlg2.Undo();
                    t.Check(s.genes.GenesListForReading.Contains(gene), "C5: undo of a gene removal puts the same Gene object back (" + gene.def.defName + ")");
                }
                dlg2.Close(false);
            }

            // ------------------------------------------------ C7: frozen-need entries of a destroyed pawn are pruned
            var st = ConsoleState.Get();
            var gone = Colonist(map, r.Min + new IntVec3(6, 0, 16));
            st.SetFrozen(gone, NeedDefOf.Food, true);
            ConsoleState.SetFreed(gone, true);
            gone.Destroy(DestroyMode.Vanish);
            int pruned = st.Prune();
            t.Check(pruned >= 2 && !st.frozen.Any(f => f.pawnId == gone.thingIDNumber) && !ConsoleState.Freed.Contains(gone.thingIDNumber), "C7: entries of a pawn that no longer exists are pruned (" + pruned + ")");

            t.CheckNoRedErrors(mark, "the review checks: no red error of ours");
            yield return 1;
        }
    }
}
#endif
