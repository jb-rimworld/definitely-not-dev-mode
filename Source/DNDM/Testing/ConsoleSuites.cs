#if JB_TESTS
// dndm.console: the Devil's Console, handoff DNDM_Console.md tests 1-23 / merged handoff DNDM_Areas_merged.md section G (58-77), plus the
// unverified points (health undo with pregnancy, psylink and mutant hediffs; make-prisoner goodwill; moving an own colonist to another
// faction; target list refresh on Waylith). Every step goes through the window's own action methods (Dialog_DNDMConsole.Act*), which are
// exactly what the buttons call, so aspects, undo and ledger lines are the real ones.
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.console <label>
// dndm.consoleui (Dialog_DNDMConsole layout at 1280x720, 1920x1080 and 2560x1440 through the UI scale; every page drawn; screenshots
// with JB_UI_SHOTS) is in ConsoleUiSuite.cs; dndm.consolesave (two phases) in ConsoleSaveSuite.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;
using static DNDM.Testing.ConsoleKit;

namespace DNDM.Testing
{
    internal static class ConsoleKit
    {
        public static ThingDef Console => T(ConsoleModule.DefConsole);
        public static ThingDef Pocket => T(ConsoleModule.DefPocket);

        static bool Usable(Faction f) => !f.IsPlayer && !f.temporary && !f.defeated && f.def.humanlikeFaction && KindOf(f) != null;
        public static PawnKindDef KindOf(Faction f) => f.def.basicMemberKind ?? f.def.pawnGroupMakers?.SelectMany(g => g.options).Select(o => o.kind).FirstOrDefault(k => k.RaceProps.Humanlike);

        public static Faction Friendly(Faction not = null) => Find.FactionManager.AllFactionsListForReading
            .Where(f => f != not && Usable(f) && !f.HostileTo(Faction.OfPlayer)).OrderBy(f => f.loadID).FirstOrDefault();

        public static Faction Hostile() => Find.FactionManager.AllFactionsListForReading
            .Where(f => Usable(f) && f.HostileTo(Faction.OfPlayer)).OrderBy(f => f.loadID).FirstOrDefault();

        public static string FactionList() => string.Join("; ", Find.FactionManager.AllFactionsListForReading.Select(f => f.def.defName + (f.Hidden ? " hidden" : "") + (f.HostileTo(Faction.OfPlayer) ? " hostile" : "") + " kind " + (KindOf(f)?.defName ?? "-")));

        public static Pawn Member(Map map, Faction f, IntVec3 near)
        {
            var req = new PawnGenerationRequest(KindOf(f), f, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                allowAddictions: false, allowFood: false, developmentalStages: DevelopmentalStage.Adult, mustBeCapableOfViolence: false);
            var p = PawnGenerator.GeneratePawn(req);
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(near, map, 6f), map);
            return p;
        }

        public static Pawn Animal(Map map, string kind, IntVec3 near, Faction f = null)
        {
            var k = DefDatabase<PawnKindDef>.GetNamedSilentFail(kind);
            if (k == null) return null;
            var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, f, forceGenerateNewPawn: true));
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(near, map, 6f), map);
            return p;
        }

        public static Dialog_MessageBox Confirm() => Find.WindowStack.Windows.OfType<Dialog_MessageBox>().LastOrDefault();

        public static void CloseAll()
        {
            foreach (var w in Find.WindowStack.Windows.Where(w => w is Dialog_DNDMConsole || w is Dialog_MessageBox || w is FloatMenu).ToList()) w.Close(false);
        }

        public static string Skills(Pawn p) => string.Join(",", p.skills.skills.Select(s => s.def.defName + ":" + s.Level + "/" + s.xpSinceLastLevel.ToString("0.###") + "/" + (int)s.passion));
        public static string Hediffs(Pawn p) => string.Join(",", p.health.hediffSet.hediffs.Select(h => h.def.defName + "@" + (h.Part?.Label ?? "-") + "=" + h.Severity.ToString("0.###")).OrderBy(x => x));
        public static string Traits(Pawn p) => string.Join(",", p.story.traits.allTraits.Select(t => t.def.defName + t.Degree).OrderBy(x => x));
        public static string Genes(Pawn p) => p.genes == null ? "" : (p.genes.Xenotype?.defName ?? "-") + "|" + string.Join(",", p.genes.Endogenes.Select(g => g.def.defName).OrderBy(x => x)) + "|" + string.Join(",", p.genes.Xenogenes.Select(g => g.def.defName).OrderBy(x => x));
        public static HediffDef Hd(string n) => DefDatabase<HediffDef>.GetNamed(n);
        public static ThoughtDef Th(string n) => DefDatabase<ThoughtDef>.GetNamed(n);
        public static int Letters() => Find.LetterStack.LettersListForReading.Count;
        public static ConsoleState Comp => ConsoleState.Get();
        public static ConsoleLedgerEntry LastEntry => Comp?.ledger.LastOrDefault();
    }

    sealed class ConsoleSuite : KitTestSuite
    {
        public override string Name => "dndm.console";
        public override int MaxTicks => 40000;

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
            var m = ConsoleModule.Instance;
            t.Check(m != null && ConsoleKit.Console != null && ConsoleKit.Pocket != null, "Console module and both defs exist");
            if (m == null || ConsoleKit.Console == null) yield break;
            if (!Field(map, 34, 20, out var r)) { t.Check(false, "a free 34x20 field"); yield break; }
            Clear(map, r);

            // ---------------------------------------------------------------- 58: architect, build rule, standing on it
            var entry = EntryOf(ConsoleKit.Console);
            t.Check(entry != null && entry.Elements.Count == 2 && entry.Elements.Any(e => (e as Designator_Place)?.PlacingDef == ConsoleKit.Pocket),
                "58: one Devil's tab entry holds the console and the pocket console (" + (entry?.Elements.Count ?? 0) + " elements)");
            t.Check(entry != null && entry.Visible, "58: the entry is visible with defaults");
            t.Check(ConsoleKit.Console.CostListAdjusted(null).Count == 0 && ConsoleKit.Pocket.CostListAdjusted(null).Count == 0, "58: both are free");
            t.Check(ConsoleKit.Console.passability == Traversability.Standable && ConsoleKit.Console.Size == new IntVec2(2, 2), "58: the console is 2x2 and standable");
            t.Check(ConsoleKit.Console.tradeability == Tradeability.None && ConsoleKit.Pocket.tradeability == Tradeability.None, "58: not tradeable");
            var cell = r.Min + new IntVec3(4, 0, 4);
            var con = Keep(Spawn(map, ConsoleKit.Console, null, cell, Rot4.North)) as Building_DNDMConsole;
            var pocket = Keep(Spawn(map, ConsoleKit.Pocket, null, r.Min + new IntVec3(28, 0, 16), Rot4.North)) as Building_DNDMConsole;
            t.Check(con != null && pocket != null, "58: both spawn as Building_DNDMConsole");
            if (con == null) yield break;
            // the skill checks need a colonist who can shoot and fight (a random "incapable of violence" colonist failed 3 checks in the integration run)
            var a = Keep(Colonist(map, cell));
            for (int i = 0; i < 10 && (a.skills.GetSkill(SkillDefOf.Shooting).TotallyDisabled || a.skills.GetSkill(SkillDefOf.Melee).TotallyDisabled); i++) { Gone(a); a = Keep(Colonist(map, cell)); }
            a.Position = cell; a.Notify_Teleported();
            a.jobs.StopAll();
            if (a.drafter != null) a.drafter.Drafted = true;      // stays on the console
            t.Check(con.PawnsOn().Contains(a), "58: a colonist standing on the console is listed as on it");
            t.Check(con.GetInspectString().Contains("12"), "58: inspect line names the reach of 12 cells: " + con.GetInspectString().Replace("\n", " / "));
            t.Check(pocket.Radius == 3f, "58: pocket console reach 3");
            var open = con.GetGizmos().OfType<Command_Action>().FirstOrDefault(c => c.defaultLabel == "DNDM_Console_Open".Translate());
            t.Check(open != null && !open.Disabled, "58: gizmo 'Open the Devil's Console' is there and enabled");
            open?.action();
            var dlg = Find.WindowStack.Windows.OfType<Dialog_DNDMConsole>().FirstOrDefault();
            t.Check(dlg != null && dlg.pawn == a, "58: the window opens with the pawn on the console preselected");
            if (dlg == null) yield break;
            t.Check(dlg.forcePause, "58: the window pauses the game by default");

            // target refresh (realtime clock on Waylith): a pawn walking into reach appears without reopening
            var b = Keep(Colonist(map, cell + new IntVec3(6, 0, 0)));
            float rt0 = Time.realtimeSinceStartup;
            foreach (var y in t.Frames(30)) yield return y;
            float rt1 = Time.realtimeSinceStartup;
            dlg.RefreshTargets();
            t.Check(rt1 > rt0, "unverified point: Time.realtimeSinceStartup advances on Waylith (" + rt0.ToString("0.00") + " -> " + rt1.ToString("0.00") + ")");
            var w0 = new Wait();
            foreach (var y in w0.Until(() => { dlg.RefreshTargets(); return dlg.pawnsNear.Contains(b); }, 6000)) yield return y;
            t.Check(w0.Ok, "unverified point: target list refreshes by itself: a new colonist in reach is listed");

            // everything below runs the actions directly; final steps without the question unless tested
            g.Set("dndm.consoleConfirmFinal", false);
            Apply();
            ConsoleKit.CloseAll();
            dlg = new Dialog_DNDMConsole(con, a);

            foreach (var y in Skills(t, dlg, a, g)) yield return y;
            foreach (var y in Traits(t, dlg, map, cell)) yield return y;
            foreach (var y in Health(t, dlg, map, cell)) yield return y;
            foreach (var y in Needs(t, dlg, map, cell, g)) yield return y;
            foreach (var y in Social(t, dlg, map, cell)) yield return y;
            foreach (var y in AgeStory(t, dlg, map, cell)) yield return y;
            foreach (var y in Freed(t, dlg, map, cell, g)) yield return y;
            foreach (var y in Status(t, dlg, map, cell, g)) yield return y;
            foreach (var y in Corpses(t, con, map, cell)) yield return y;
            foreach (var y in GenesFaithRoyalty(t, dlg, map, cell)) yield return y;
            foreach (var y in AnomalyPage(t, dlg, map, cell)) yield return y;
            foreach (var y in AnimalsMechs(t, dlg, map, cell)) yield return y;
            foreach (var y in Ledger(t, con, dlg, g)) yield return y;
            foreach (var y in Switches(t, con, map, cell, g)) yield return y;
        }

        // ---------------------------------------------------------------- 60
        IEnumerable<int> Skills(TestContext t, Dialog_DNDMConsole dlg, Pawn a, SettingsGuard g)
        {
            dlg.Select(a);
            var shoot = a.skills.GetSkill(SkillDefOf.Shooting);
            shoot.Level = 0; shoot.xpSinceLastLevel = 123f; shoot.passion = Passion.Minor;
            string before = ConsoleKit.Skills(a);
            dlg.ActSkill(SkillDefOf.Shooting, 15);
            t.Check(shoot.Level == 15 && Mathf.Abs(shoot.xpSinceLastLevel - shoot.XpRequiredForLevelUp / 2f) < 0.01f, "60: Shooting 0 -> 15, xp half of the level");
            t.Check(dlg.UndoCount == 1 && ConsoleKit.LastEntry?.text == dlg.UndoTop && ConsoleKit.LastEntry.final == false, "60: one undo step and one ledger line");
            dlg.Undo();
            t.Check(ConsoleKit.Skills(a) == before, "60: undo puts level, xp and passion back exactly");
            // a skill aptitude (gene, trait or hediff) is part of Level but not of the stored level: undo must not add it twice
            // (found by the integration run on a Hearth & Harbor guest with an aptitude gene: Construction 8 -> 16 after undo)
            var apt = ModsConfig.BiotechActive ? DefDatabase<GeneDef>.GetNamedSilentFail("AptitudeStrong_Shooting") : null;
            if (apt != null && a.genes != null)
            {
                a.genes.AddGene(apt, true);
                shoot.DirtyAptitudes();
                int base0 = shoot.levelInt, shown0 = shoot.Level;
                dlg.ActSkill(SkillDefOf.Shooting, 12);
                dlg.Undo();
                t.Check(shoot.levelInt == base0 && shoot.Level == shown0, "60: with a shooting aptitude (+" + shoot.Aptitude + ") undo puts the stored level back (" + base0 + " -> " + shoot.levelInt + ", shown " + shown0 + " -> " + shoot.Level + ")");
                a.genes.RemoveGene(a.genes.GetGene(apt));
                shoot.DirtyAptitudes();
            }
            before = ConsoleKit.Skills(a);
            dlg.ActAllSkills(20);
            dlg.ActAllPassions(Passion.Major);
            t.Check(a.skills.skills.All(s => (s.TotallyDisabled || s.Level == 20) && s.passion == Passion.Major), "60: all skills 20 (incapable ones read 0 in vanilla), all burning");
            dlg.Undo(); dlg.Undo();
            t.Check(ConsoleKit.Skills(a) == before, "60: two undos restore every skill");
            dlg.ActPassion(SkillDefOf.Cooking, Passion.Major);
            t.Check(a.skills.GetSkill(SkillDefOf.Cooking).passion == Passion.Major, "60: one passion button");
            dlg.Undo();
            // undo depth
            g.Set("dndm.consoleUndoDepth", 2f);
            Apply();
            for (int i = 0; i < 3; i++) dlg.ActSkill(SkillDefOf.Melee, 5 + i);
            t.Check(dlg.UndoCount == 2, "settings: undo depth 2 keeps 2 steps (" + dlg.UndoCount + ")");
            dlg.Undo(); dlg.Undo();
            t.Check(a.skills.GetSkill(SkillDefOf.Melee).Level == 5, "settings: the oldest step dropped out, the two newest undone");
            g.Set("dndm.consoleUndoDepth", 60f);
            Apply();
            dlg.ActDeal();
            t.Check(a.skills.skills.All(s => s.TotallyDisabled || s.Level == 20) && a.needs.food.CurLevelPercentage > 0.99f, "Devil's deal: skills 20, needs full");
            dlg.Undo();
            t.Check(a.skills.GetSkill(SkillDefOf.Melee).Level == 5 && a.skills.GetSkill(SkillDefOf.Shooting).Level == 0, "Devil's deal: undo in one step");
            yield break;
        }

        // ---------------------------------------------------------------- 61
        IEnumerable<int> Traits(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell)
        {
            var p = Keep(Colonist(map, cell));
            dlg.Select(p);
            foreach (var tr in p.story.traits.allTraits.ToList()) p.story.traits.RemoveTrait(tr);
            p.story.traits.GainTrait(new Trait(TraitDefOf.Psychopath));
            var way = ConsoleOps.TraitsInTheWay(p, TraitDefOf.Kind);
            t.Check(way.Any(x => x.def == TraitDefOf.Psychopath), "61: Kind shows 'Replaces: Psychopath'");
            string before = ConsoleKit.Traits(p);
            dlg.ActTraitOn(TraitDefOf.Kind, 0, "Kind");
            t.Check(p.story.traits.HasTrait(TraitDefOf.Kind) && !p.story.traits.HasTrait(TraitDefOf.Psychopath), "61: after adding Kind, Psychopath is gone");
            dlg.Undo();
            t.Check(ConsoleKit.Traits(p) == before, "61: undo brings Psychopath back and Kind goes");
            if (ModsConfig.BiotechActive)
            {
                var gd = DefDatabase<GeneDef>.AllDefsListForReading.FirstOrDefault(d => !d.forcedTraits.NullOrEmpty() && d.forcedTraits[0].def != TraitDefOf.Psychopath
                    && (d.forcedTraits[0].def.degreeDatas.Count > 1 || !d.forcedTraits[0].def.conflictingTraits.NullOrEmpty()));
                t.Check(gd != null, "61: a gene with a forced trait exists (" + gd?.defName + ")");
                if (gd != null)
                {
                    p.genes.AddGene(gd, true);
                    var gt = p.story.traits.allTraits.FirstOrDefault(x => x.sourceGene != null);
                    t.Check(gt != null, "61: the gene's trait is on the pawn (" + gt?.def.defName + ")");
                    if (gt != null)
                    {
                        dlg.ActTraitOff(gt);
                        t.Check(p.story.traits.allTraits.Contains(gt), "61: a gene trait is not removable");
                        TraitDef clash = gt.def.degreeDatas.Count > 1 ? gt.def : gt.def.conflictingTraits[0];
                        int deg = clash == gt.def ? gt.def.degreeDatas.First(x => x.degree != gt.Degree).degree : clash.degreeDatas[0].degree;
                        t.Check(ConsoleOps.TraitsInTheWay(p, clash).Any(x => x.sourceGene != null), "61: a conflicting trait shows 'A gene trait is in the way'");
                        int n0 = dlg.UndoCount;
                        dlg.ActTraitOn(clash, deg, clash.defName);
                        t.Check(p.story.traits.allTraits.Contains(gt) && !p.story.traits.HasTrait(clash, deg), "61: the gene trait blocks the conflicting trait");
                    }
                }
            }
            yield break;
        }

        // ---------------------------------------------------------------- 62 + unverified: pregnancy, psylink, mutant hediffs
        IEnumerable<int> Health(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell)
        {
            var p = Keep(Colonist(map, cell, Gender.Female));
            dlg.Select(p);
            var hs = p.health.hediffSet;
            var leg = hs.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Leg);
            var finger = hs.GetNotMissingParts().FirstOrDefault(x => x.def.defName == "Finger");
            // the bionic arm goes on the other arm: an added part covers its own fingers (vanilla marks them missing on purpose)
            var arm = hs.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Arm && !x.GetPartAndAllChildParts().Contains(finger));
            var cut = HediffMaker.MakeHediff(HediffDefOf.Cut, p, leg); cut.Severity = 6f;
            p.health.AddHediff(cut, leg);
            p.health.AddHediff(HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, p, finger), finger);
            var bionicArm = DefDatabase<HediffDef>.GetNamedSilentFail("BionicArm");
            if (bionicArm != null && arm != null) p.health.AddHediff(bionicArm, arm);
            float bleed0 = hs.BleedRateTotal;
            int hed0 = hs.hediffs.Count;
            string before = ConsoleKit.Hediffs(p);
            t.Check(bleed0 > 0f && hs.PartIsMissing(finger), "62: wounded (bleeding " + bleed0.ToString("0.##") + "), a finger missing");
            dlg.ActHealAll();
            t.Check(!hs.hediffs.Any(x => x is Hediff_Injury) && !hs.PartIsMissing(finger), "62: heal all removes the cut and restores the finger (left: " + ConsoleKit.Hediffs(p) + ")");
            t.Check(bionicArm == null || hs.HasHediff(bionicArm), "62: heal all keeps the bionic arm");
            dlg.Undo();
            t.Check(ConsoleKit.Hediffs(p) == before && hs.PartIsMissing(finger), "62: undo brings the cut and the missing finger back (" + hs.hediffs.Count + "/" + hed0 + ")");
            t.Check(Mathf.Abs(hs.BleedRateTotal - bleed0) < 0.01f, "62: bleeding is the same after the undo (" + hs.BleedRateTotal.ToString("0.##") + ")");
            dlg.ActHealAll();
            var eye = DefDatabase<HediffDef>.GetNamedSilentFail("BionicEye");
            if (eye != null)
            {
                dlg.ActHediffOn(eye, false, null, 0f);
                var on = hs.hediffs.FirstOrDefault(x => x.def == eye);
                t.Check(on?.Part?.def == BodyPartDefOf.Eye, "62: a bionic eye with part 'automatic' lands on an eye (" + on?.Part?.Label + ")");
            }
            dlg.ActHediffOn(Hd("Flu"), false, null, 0.5f);
            var flu = hs.GetFirstHediffOfDef(Hd("Flu"));
            t.Check(flu != null && Mathf.Abs(flu.Severity - 0.5f) < 0.001f, "62: flu with severity 0.5 has severity 0.5");
            dlg.ActHealAll();

            // pregnancy (Biotech): removing it and undoing gives the same pregnancy back (progress, parents)
            if (ModsConfig.BiotechActive)
            {
                var father = Keep(Colonist(map, cell, Gender.Male));
                var preg = (Hediff_Pregnant)HediffMaker.MakeHediff(HediffDefOf.PregnantHuman, p);
                preg.SetParents(p, father, PregnancyUtility.GetInheritedGeneSet(father, p));
                p.health.AddHediff(preg);
                preg.Severity = 0.3f;
                dlg.ActHealAll();
                t.Check(hs.hediffs.Contains(preg), "unverified point: heal all keeps a pregnancy");
                dlg.ActHediffOff(preg);
                t.Check(!hs.HasHediff(HediffDefOf.PregnantHuman), "unverified point: a pregnancy can be removed");
                dlg.Undo();
                var back = hs.GetFirstHediffOfDef(HediffDefOf.PregnantHuman) as Hediff_Pregnant;
                t.Check(back != null && Mathf.Abs(back.GestationProgress - 0.3f) < 0.01f && back.Father == father && back.Mother == p,
                    "unverified point: undo gives the pregnancy back with its progress and parents (" + back?.GestationProgress.ToString("0.##") + ")");
                yield return 120;
                t.Check(hs.HasHediff(HediffDefOf.PregnantHuman), "unverified point: the restored pregnancy keeps running");
                if (back != null) p.health.RemoveHediff(back);
                t.Check(back != null && !hs.hediffs.Contains(back), "unverified point: the restored pregnancy can be removed again without an error (preserved-parent registry)");
            }
            // psylink (Royalty): remove the psylink hediff, undo: level and psycasts back
            if (ModsConfig.RoyaltyActive)
            {
                ConsoleOps.SetPsylink(p, 3);
                ConsoleOps.LearnPsycasts(p);
                int ab = p.abilities.abilities.Count;
                var link = p.GetMainPsylinkSource();
                dlg.ActHediffOff(link);
                t.Check(p.GetPsylinkLevel() == 0, "unverified point: the psylink hediff can be removed");
                dlg.Undo();
                t.Check(p.GetPsylinkLevel() == 3 && p.abilities.abilities.Count == ab, "unverified point: undo gives psylink level 3 and the " + ab + " psycasts back (" + p.GetPsylinkLevel() + ", " + p.abilities.abilities.Count + ")");
                ConsoleOps.SetPsylink(p, 0);
            }
            yield break;
        }

        // ---------------------------------------------------------------- 63, 64
        IEnumerable<int> Needs(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell, SettingsGuard g)
        {
            var p = Keep(Colonist(map, cell));
            dlg.Select(p);
            dlg.ActFreezeAll();
            t.Check(p.needs.AllNeeds.All(n => ConsoleKit.Comp.IsFrozen(p, n.def)), "63: keep all full marks every need");
            p.needs.food.CurLevelPercentage = 0.1f; p.needs.rest.CurLevelPercentage = 0.1f;
            if (p.needs.joy != null) p.needs.joy.CurLevelPercentage = 0.1f;
            yield return 130;
            t.Check(p.needs.food.CurLevelPercentage > 0.99f && p.needs.rest.CurLevelPercentage > 0.99f && (p.needs.joy == null || p.needs.joy.CurLevelPercentage > 0.99f), "63: food, rest, joy topped up on the map");
            // kept-full means full, also under a big hunger rate (Angel's Glutton Bell Mk. III, x4): the needs' own fall is undone at once,
            // not only at the next 60-tick top-up (dndm.consolesave failed on that with the Angel's buildings of dndm.saveload around)
            var glut = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_AngelMind_GluttonHediff");
            if (glut != null)
            {
                var gh = HediffMaker.MakeHediff(glut, p);
                gh.Severity = 3f;
                p.health.AddHediff(gh);
                float lowest = 1f;
                for (int i = 0; i < 20; i++) { yield return 17; lowest = Mathf.Min(lowest, p.needs.food.CurLevelPercentage); }
                t.Check(lowest > 0.999f, "63: with the hunger rate x" + p.health.hediffSet.HungerRateFactor.ToString("0.#") + " the kept-full food never shows less than full (lowest " + lowest.ToString("0.0000") + " in 340 ticks)");
                if (p.health.hediffSet.hediffs.Contains(gh)) p.health.RemoveHediff(gh);
            }
            // caravan
            p.DeSpawn();
            var car = CaravanMaker.MakeCaravan(new[] { p }, Faction.OfPlayer, map.Tile, true);
            p.needs.food.CurLevelPercentage = 0.1f;
            yield return 130;
            t.Check(p.needs.food.CurLevelPercentage > 0.99f, "63: also in a caravan");
            car.RemovePawn(p);
            car.Destroy();
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(cell, map, 6f), map);
            // switch-off rule: area off keeps standing consoles working (frozen needs too); with "also stop" they pause
            g.Section("console", false);
            Apply();
            p.needs.food.CurLevelPercentage = 0.1f;
            yield return 130;
            t.Check(p.needs.food.CurLevelPercentage > 0.99f, "63: area off (default rule): kept-full needs keep working");
            g.Set("dndm.offStopsStanding", true);
            Apply();
            p.needs.food.CurLevelPercentage = 0.1f;
            yield return 130;
            t.Check(p.needs.food.CurLevelPercentage < 0.2f, "63: area off + 'switched-off areas also stop': needs drop");
            g.Section("console", true);
            g.Set("dndm.offStopsStanding", false);
            Apply();
            yield return 130;
            t.Check(p.needs.food.CurLevelPercentage > 0.99f, "63: area on again: refilled");
            dlg.Undo();
            t.Check(!ConsoleKit.Comp.IsFrozen(p, NeedDefOf.Food), "63: undo of 'keep all full' frees the needs");

            // 64: memories
            var mem = p.needs.mood.thoughts.memories;
            mem.TryGainMemory(ThoughtDefOf.AteWithoutTable);
            var good = DefDatabase<ThoughtDef>.GetNamedSilentFail("AteFineMeal");
            if (good != null) mem.TryGainMemory(good);
            yield return 300;
            var bad = mem.Memories.FirstOrDefault(x => x.def == ThoughtDefOf.AteWithoutTable);
            int age0 = bad?.age ?? -1;
            dlg.ActClearBad();
            t.Check(!mem.Memories.Any(x => x.MoodOffset() < 0f) && (good == null || mem.Memories.Any(x => x.def == good)), "64: forget bad memories removes the bad ones only");
            dlg.Undo();
            var back = mem.Memories.FirstOrDefault(x => x.def == ThoughtDefOf.AteWithoutTable);
            t.Check(back != null && back.age == age0 && age0 > 0, "64: undo returns them with their original age (" + back?.age + "/" + age0 + ")");
            yield break;
        }

        // ---------------------------------------------------------------- 65
        IEnumerable<int> Social(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell)
        {
            var p = Keep(Colonist(map, cell, Gender.Male));
            var o = Keep(Colonist(map, cell, Gender.Female));
            dlg.Select(p);
            int po = p.relations.OpinionOf(o), op = o.relations.OpinionOf(p);
            dlg.ActBonusBoth(o, 80f);
            int po1 = p.relations.OpinionOf(o), op1 = o.relations.OpinionOf(p);
            t.Check(po1 >= Mathf.Min(100, po + 79) && op1 >= Mathf.Min(100, op + 79), "65: Devil's word +80 both ways (" + po + "->" + po1 + ", " + op + "->" + op1 + ")");
            var word = ConsoleOps.FavorDef;
            t.Check(word != null && word.durationDays >= 10f, "65: the opinion memory lasts at least 10 days (" + word?.durationDays + ")");
            dlg.Undo();
            t.Check(Mathf.Abs(p.relations.OpinionOf(o) - po) <= 1 && Mathf.Abs(o.relations.OpinionOf(p) - op) <= 1, "65: undo removes it both ways");
            dlg.ActBonusOne(o, -40f);
            t.Check(p.relations.OpinionOf(o) <= Mathf.Max(-100, po - 39) && Mathf.Abs(o.relations.OpinionOf(p) - op) <= 1, "65: one way only changes one side (" + po + " -> " + p.relations.OpinionOf(o) + ", other side " + op + " -> " + o.relations.OpinionOf(p) + ")");
            dlg.Undo();
            dlg.ActLovers(o);
            t.Check(p.relations.DirectRelationExists(PawnRelationDefOf.Lover, o) && o.relations.DirectRelationExists(PawnRelationDefOf.Lover, p), "65: lovers both ways");
            dlg.Undo();
            t.Check(!p.relations.DirectRelationExists(PawnRelationDefOf.Lover, o) && !o.relations.DirectRelationExists(PawnRelationDefOf.Lover, p), "65: undo removes the lover relation for both");
            o.needs.mood.thoughts.memories.TryGainMemory(Th("Insulted"), p);
            p.needs.mood.thoughts.memories.TryGainMemory(Th("Insulted"), o);
            int before = o.relations.OpinionOf(p);
            dlg.ActClearRivals();
            t.Check(!o.needs.mood.thoughts.memories.Memories.Any(x => x.def == Th("Insulted") && x.otherPawn == p)
                && !p.needs.mood.thoughts.memories.Memories.Any(x => x.def == Th("Insulted")), "65: clear rivalries removes the insult both ways");
            dlg.Undo();
            t.Check(o.needs.mood.thoughts.memories.Memories.Any(x => x.def == Th("Insulted") && x.otherPawn == p) && o.relations.OpinionOf(p) == before,
                "65: undo returns the insults");
            var dog = Keep(ConsoleKit.Animal(map, "Husky", cell, Faction.OfPlayer));
            if (dog != null)
            {
                dlg.ActBond(p, dog);
                t.Check(p.relations.DirectRelationExists(PawnRelationDefOf.Bond, dog), "65: bond colonist and tamed husky");
                dlg.Undo();
                t.Check(!p.relations.DirectRelationExists(PawnRelationDefOf.Bond, dog) && !dog.relations.DirectRelationExists(PawnRelationDefOf.Bond, p), "65: undo removes the bond on both");
            }
            yield break;
        }

        // ---------------------------------------------------------------- 66 + identity
        IEnumerable<int> AgeStory(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell)
        {
            var p = Keep(Colonist(map, cell));
            dlg.Select(p);
            ConsoleOps.SetBioAge(p, 25f);
            p.ageTracker.AgeChronologicalTicks = p.ageTracker.AgeBiologicalTicks + 10 * ConsoleOps.TicksPerYear;
            long bio0 = p.ageTracker.AgeBiologicalTicks, chr0 = p.ageTracker.AgeChronologicalTicks;
            dlg.ActBioAge(60f);
            t.Check(p.ageTracker.AgeBiologicalYears == 60, "66: biological 25 -> 60 (" + p.ageTracker.AgeBiologicalYears + ")");
            t.Check(p.ageTracker.AgeChronologicalTicks >= p.ageTracker.AgeBiologicalTicks, "66: chronological never below biological");
            dlg.ActBioAge(20f);
            t.Check(p.ageTracker.AgeBiologicalYears == 20 && p.ageTracker.CurLifeStage != null && p.ageTracker.Adult, "66: 60 -> 20 works, adult life stage");
            dlg.ActChronoAge(5f);
            t.Check(p.ageTracker.AgeChronologicalTicks == p.ageTracker.AgeBiologicalTicks, "66: chronological 5 is raised to the biological age");
            dlg.Undo(); dlg.Undo(); dlg.Undo();
            t.Check(p.ageTracker.AgeBiologicalTicks == bio0 && p.ageTracker.AgeChronologicalTicks == chr0, "66: undo returns the exact ticks");

            if (p.Name is NameTriple nt)
            {
                var old = p.Name;
                dlg.ActName("Mephi", "Mephi", "Stopheles");
                t.Check(p.Name is NameTriple n2 && n2.First == "Mephi" && n2.Last == "Stopheles", "identity: rename");
                dlg.Undo();
                t.Check(p.Name == old, "identity: undo of rename");
            }
            var oldAd = p.story.Adulthood;
            var ad = DefDatabase<BackstoryDef>.AllDefsListForReading.FirstOrDefault(x => x.slot == BackstorySlot.Adulthood && x != oldAd && x.workDisables == WorkTags.None);
            if (ad != null && oldAd != null)
            {
                dlg.ActBackstory(ad);
                t.Check(p.story.Adulthood == ad, "identity: adulthood set");
                dlg.Undo();
                t.Check(p.story.Adulthood == oldAd, "identity: undo of the backstory");
            }
            var insp = DefDatabase<InspirationDef>.AllDefsListForReading.FirstOrDefault(d => d.Worker.InspirationCanOccur(p));
            if (insp != null)
            {
                dlg.ActInspiration(insp);
                t.Check(p.mindState.inspirationHandler.CurStateDef == insp, "identity: inspiration granted (" + insp.defName + ")");
                dlg.Undo();
                t.Check(!p.mindState.inspirationHandler.Inspired, "identity: undo ends it");
            }
            yield break;
        }

        // ---------------------------------------------------------------- 67
        IEnumerable<int> Freed(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell, SettingsGuard g)
        {
            Pawn p = null;
            for (int i = 0; i < 200 && p == null; i++)
            {
                var c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true, mustBeCapableOfViolence: false,
                    developmentalStages: DevelopmentalStage.Adult, allowAddictions: false));
                if (c.WorkTagIsDisabled(WorkTags.Violent) || c.WorkTagIsDisabled(WorkTags.Social)) p = c; else c.Destroy();
            }
            t.Check(p != null, "67: found a colonist incapable of violent or social work");
            if (p == null) yield break;
            Keep(p);
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(cell, map, 6f), map);
            WorkTags tag = p.WorkTagIsDisabled(WorkTags.Violent) ? WorkTags.Violent : WorkTags.Social;
            int dis0 = p.GetDisabledWorkTypes().Count;
            dlg.Select(p);
            dlg.ActFreed(true);
            t.Check(!p.WorkTagIsDisabled(tag) && p.GetDisabledWorkTypes().Count == 0, "67: freed: " + tag + " available, no disabled work type (was " + dis0 + ")");
            if (tag == WorkTags.Violent) t.Check(p.drafter != null && !p.WorkTagIsDisabled(WorkTags.Violent) && p.equipment != null, "67: can be drafted to fight");
            g.Section("console", false);
            g.Set("dndm.offStopsStanding", true);
            Apply();
            yield return 130;
            t.Check(p.WorkTagIsDisabled(tag) && p.GetDisabledWorkTypes().Count == dis0, "67: area off + 'also stop': incapable again (" + p.GetDisabledWorkTypes().Count + "/" + dis0 + ")");
            g.Section("console", true);
            g.Set("dndm.offStopsStanding", false);
            Apply();
            yield return 130;
            t.Check(!p.WorkTagIsDisabled(tag) && p.GetDisabledWorkTypes().Count == 0, "67: area on again: free again");
            dlg.ActFreed(false);
            t.Check(p.WorkTagIsDisabled(tag) && p.GetDisabledWorkTypes().Count == dis0, "67: unticked: incapable again");
            dlg.Undo();
            t.Check(!p.WorkTagIsDisabled(tag), "67: undo of the untick frees again");
            dlg.Undo();
            t.Check(p.WorkTagIsDisabled(tag), "67: undo of the tick: incapable");
        }

        // ---------------------------------------------------------------- 68 + unverified: goodwill, own colonist to another faction
        IEnumerable<int> Status(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell, SettingsGuard g)
        {
            var hostile = ConsoleKit.Hostile();
            var friend = ConsoleKit.Friendly();
            t.Check(hostile != null && friend != null, "68: a hostile and a friendly faction exist (" + hostile?.Name + ", " + friend?.Name + ")");
            if (hostile == null || friend == null) { t.Note("factions: " + ConsoleKit.FactionList()); yield break; }

            // recruit a downed raider, through the confirmation once
            var raider = Keep(ConsoleKit.Member(map, hostile, cell));
            HealthUtility.DamageUntilDowned(raider, false);
            dlg.Select(raider);
            g.Set("dndm.consoleConfirmFinal", true);
            Apply();
            int letters = ConsoleKit.Letters();
            int undo0 = dlg.UndoCount;
            dlg.ActRecruit();
            var box = ConsoleKit.Confirm();
            t.Check(box != null && raider.Faction == hostile, "68: recruiting asks first (nothing happened yet)");
            box?.buttonAAction?.Invoke();
            box?.Close(false);
            t.Check(raider.Faction == Faction.OfPlayer, "68: the downed raider joined the colony");
            t.Check(ConsoleKit.Letters() == letters, "68: no letter");
            t.Check(ConsoleKit.LastEntry?.final == true && dlg.UndoCount == undo0, "68: ledger line marked [final], not in the undo list");
            g.Set("dndm.consoleConfirmFinal", false);
            Apply();

            // visitor -> prisoner (goodwill), prisoner -> slave, release
            var vis = Keep(ConsoleKit.Member(map, friend, cell));
            LordMaker.MakeNewLord(friend, new LordJob_VisitColony(friend, cell), map, new[] { vis });
            int gw0 = friend.GoodwillWith(Faction.OfPlayer);
            dlg.Select(vis);
            dlg.ActPrisoner();
            int gw1 = friend.GoodwillWith(Faction.OfPlayer);
            t.Check(vis.IsPrisonerOfColony && vis.GetLord() == null, "68: the visitor is a prisoner and left its group");
            t.Check(gw1 < gw0, "unverified point decided: making a prisoner costs the vanilla goodwill of a capture (" + gw0 + " -> " + gw1 + "), as the warning says");
            if (ModsConfig.IdeologyActive)
            {
                dlg.ActSlave();
                t.Check(vis.IsSlaveOfColony, "68: the prisoner is now a slave");
                dlg.ActRelease();
                t.Check(vis.guest.Released && vis.CurJob?.exitMapOnArrival == true, "68: the slave is released and walks off (vanilla release)");
            }
            var vis2 = Keep(ConsoleKit.Member(map, friend, cell));
            dlg.Select(vis2);
            dlg.ActPrisoner();
            dlg.ActRelease();
            t.Check(vis2.guest.Released && vis2.CurJob?.exitMapOnArrival == true, "68: a prisoner is released and walks off (vanilla release)");

            // visitor's faction
            var other = ConsoleKit.Friendly(friend) ?? friend;
            var vis3 = Keep(ConsoleKit.Member(map, friend, cell));
            dlg.Select(vis3);
            dlg.ActFaction(other);
            t.Check(vis3.Faction == other, "68: a visitor moved to " + other.Name);
            // own colonist to a friendly and to a hostile faction (the captures above may have made the first faction hostile)
            friend = ConsoleKit.Friendly() ?? friend;
            t.Note("friendly faction now " + friend.Name + " (goodwill " + friend.GoodwillWith(Faction.OfPlayer) + ")");
            var col = Keep(Colonist(map, cell));
            dlg.Select(col);
            dlg.ActFaction(friend);
            t.Check(col.Faction == friend && col.GetLord()?.LordJob is LordJob_ExitMapBest, "unverified point: an own colonist moved to a friendly faction leaves the map with it (" + col.GetLord()?.LordJob?.GetType().Name + ")");
            var col2 = Keep(Colonist(map, cell));
            dlg.Select(col2);
            dlg.ActFaction(hostile);
            t.Check(col2.Faction == hostile && col2.HostileTo(Faction.OfPlayer) && col2.GetLord()?.LordJob is LordJob_AssaultColony, "unverified point: an own colonist moved to a hostile faction attacks (" + col2.GetLord()?.LordJob?.GetType().Name + ")");
            yield return 250;
            t.Check(!col.Destroyed && !col2.Destroyed, "faction moves: both pawns still act after 250 ticks");
            Gone(col2);          // before it shoots someone
            Gone(col);
        }

        // ---------------------------------------------------------------- 69
        IEnumerable<int> Corpses(TestContext t, Building_DNDMConsole con, Map map, IntVec3 cell)
        {
            var p = Keep(Colonist(map, cell));
            p.Position = cell + new IntVec3(1, 0, 1); p.Notify_Teleported();
            p.Kill(null);
            var corpse = p.Corpse;
            t.Check(corpse != null && con.OccupiedRect().Contains(corpse.Position), "69: a corpse lies on the console");
            var dlg = new Dialog_DNDMConsole(con, null);
            dlg.RefreshTargets(true);
            t.Check(dlg.corpses.Contains(corpse), "69: listed under 'Corpses on the console'");
            dlg.Select(corpse);
            t.Check(dlg.Pages().Contains("Corpse") && Dialog_DNDMConsole.ResurrectBlocked(corpse) == null, "69: corpse page, resurrect allowed");
            dlg.ActResurrect();
            t.Check(!p.Dead && p.Spawned && dlg.pawn == p, "69: resurrected and selected in the window");
            t.Check(ConsoleKit.LastEntry?.final == true, "69: resurrection is a final step");
            yield break;
        }

        // ---------------------------------------------------------------- 70-72
        IEnumerable<int> GenesFaithRoyalty(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell)
        {
            var p = Keep(Colonist(map, cell));
            dlg.Select(p);
            if (ModsConfig.BiotechActive)
            {
                string g0 = ConsoleKit.Genes(p);
                var fire = DefDatabase<GeneDef>.GetNamedSilentFail("FireResistant") ?? DefDatabase<GeneDef>.AllDefsListForReading.First(d => d.forcedTraits.NullOrEmpty() && d.biostatArc == 0);
                dlg.ActGeneOn(fire, true);
                t.Check(p.genes.HasXenogene(fire), "70: xenogene " + fire.defName + " added");
                var germ = DefDatabase<GeneDef>.AllDefsListForReading.First(d => d != fire && d.forcedTraits.NullOrEmpty() && d.biostatArc == 0 && !p.genes.HasEndogene(d) && d.prerequisite == null && d.exclusionTags.NullOrEmpty());
                dlg.ActGeneOn(germ, false);
                t.Check(p.genes.HasEndogene(germ), "70: germline gene " + germ.defName + " added");
                var sang = DefDatabase<XenotypeDef>.GetNamedSilentFail("Sanguophage");
                if (sang != null)
                {
                    dlg.ActXenotype(sang);
                    t.Check(p.genes.Xenotype == sang && p.genes.HasXenogene(DefDatabase<GeneDef>.GetNamed("Hemogenic")), "70: xenotype Sanguophage, its genes in");
                    dlg.Undo();
                }
                dlg.Undo(); dlg.Undo();
                t.Check(ConsoleKit.Genes(p) == g0, "70: undo returns xenotype and genes (" + ConsoleKit.Genes(p) + ")");
                var forced = DefDatabase<GeneDef>.AllDefsListForReading.FirstOrDefault(d => !d.forcedTraits.NullOrEmpty() && !p.story.traits.HasTrait(d.forcedTraits[0].def));
                if (forced != null)
                {
                    string tr0 = ConsoleKit.Traits(p);
                    dlg.ActGeneOn(forced, true);
                    t.Check(p.story.traits.HasTrait(forced.forcedTraits[0].def), "70: gene " + forced.defName + " brings its trait");
                    dlg.Undo();
                    t.Check(!p.genes.HasXenogene(forced) && ConsoleKit.Traits(p) == tr0, "70: undo removes gene and trait");
                }
            }
            if (ModsConfig.IdeologyActive && p.ideo != null)
            {
                var old = p.Ideo; float c0 = p.ideo.Certainty;
                var other = Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => i != old && !i.hidden);
                t.Check(other != null, "71: another ideoligion exists");
                if (other != null)
                {
                    dlg.ActConvert(other);
                    t.Check(p.Ideo == other, "71: converted");
                    dlg.ActCertainty(30f);
                    t.Check(Mathf.Abs(p.ideo.Certainty - 0.3f) < 0.01f, "71: certainty 30 % (" + p.ideo.Certainty.ToStringPercent() + ")");
                    dlg.Undo(); dlg.Undo();
                    t.Check(p.Ideo == old && Mathf.Abs(p.ideo.Certainty - c0) < 0.01f, "71: undo returns ideoligion and certainty");
                }
            }
            if (ModsConfig.RoyaltyActive)
            {
                var f = ConsoleOps.TitleFactions().FirstOrDefault();
                var knight = f?.def.RoyalTitlesAwardableInSeniorityOrderForReading.FirstOrDefault(x => x.defName == "Knight");
                t.Check(knight != null, "72: the Empire awards Knight");
                if (knight != null)
                {
                    int letters = ConsoleKit.Letters();
                    dlg.ActRoyalTitle(f, knight, true);
                    t.Check(p.royalty.GetCurrentTitle(f) == knight, "72: Knight with rewards: title set (rewards are vanilla items by drop pod; psylink " + p.GetPsylinkLevel() + ")");
                    dlg.Undo();
                    t.Check(p.royalty.GetCurrentTitle(f) == null && p.GetPsylinkLevel() == 0, "72: undo: no title, no psylink");
                    letters = ConsoleKit.Letters();
                    dlg.ActPsylink(6);
                    t.Check(p.GetPsylinkLevel() == 6, "72: psylink 0 -> 6");
                    dlg.ActPsycasts();
                    int want = DefDatabase<AbilityDef>.AllDefsListForReading.Count(d => d.IsPsycast && d.level <= 6);
                    int have = p.abilities.abilities.Count(x => x.def.IsPsycast);
                    t.Check(have >= want, "72: learn psycasts gives all up to 6 (" + have + "/" + want + ")");
                    t.Check(ConsoleKit.Letters() == letters, "72: no letters (" + (ConsoleKit.Letters() - letters) + " new)");
                    dlg.Undo(); dlg.Undo();
                    t.Check(p.GetPsylinkLevel() == 0 && !p.abilities.abilities.Any(x => x.def.IsPsycast), "72: undo removes psylink and psycasts");
                }
            }
            yield break;
        }

        // ---------------------------------------------------------------- 73 + unverified: mutant hediff
        IEnumerable<int> AnomalyPage(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell)
        {
            var p = Keep(Colonist(map, cell));
            dlg.Select(p);
            if (!ModsConfig.AnomalyActive)
            {
                t.Check(!dlg.Pages().Contains("Anomaly"), "73: no Anomaly page without the DLC (rest of test 73 needs Anomaly)");
                yield break;
            }
            t.Check(dlg.Pages().Contains("Anomaly"), "73: Anomaly page shown");
            dlg.ActGhoul();
            t.Check(p.IsMutant && p.mutant.Def == MutantDefOf.Ghoul, "73: made a ghoul");
            dlg.ActGhoulUpgrades();
            t.Check(p.health.hediffSet.HasHediff(HediffDefOf.GhoulBarbs) && p.health.hediffSet.HasHediff(HediffDefOf.GhoulPlating) && p.health.hediffSet.HasHediff(HediffDefOf.AdrenalHeart), "73: three ghoul upgrades");
            var mh = p.mutant.Hediff;
            dlg.ActHealAll();
            t.Check(p.IsMutant && p.health.hediffSet.hediffs.Contains(mh), "73: heal all keeps the ghoul");
            dlg.ActHediffOff(mh);
            bool stillMutant = p.IsMutant;
            dlg.Undo();
            t.Check(p.IsMutant && p.health.hediffSet.HasHediff(mh.def), "unverified point: removing the ghoul hediff and undoing leaves a ghoul with its hediff (mutant during removal: " + stillMutant + ")");
            yield return 60;
            dlg.ActRevertMutant();
            t.Check(!p.IsMutant && !p.Dead, "73: reverted to a normal pawn");
            dlg.ActInhumanize();
            t.Check(p.Inhumanized(), "73: inhumanized");
            dlg.ActRehumanize();
            t.Check(!p.Inhumanized(), "73: rehumanized");
        }

        // ---------------------------------------------------------------- 74
        IEnumerable<int> AnimalsMechs(TestContext t, Dialog_DNDMConsole dlg, Map map, IntVec3 cell)
        {
            var wild = Keep(ConsoleKit.Animal(map, "Husky", cell));
            if (wild != null)
            {
                dlg.Select(wild);
                t.Check(dlg.Pages().Contains("Animal"), "74: Animal page for an animal");
                dlg.ActTame();
                t.Check(wild.Faction == Faction.OfPlayer, "74: tamed");
                dlg.ActTrainAll();
                t.Check(wild.training.HasLearned(TrainableDefOf.Obedience) && wild.training.HasLearned(TrainableDefOf.Release), "74: trained in everything");
            }
            if (ModsConfig.BiotechActive)
            {
                var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mech_Militor");
                if (kind != null)
                {
                    var mech = Keep(PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, Faction.OfMechanoids, forceGenerateNewPawn: true)));
                    GenSpawn.Spawn(mech, CellFinder.StandableCellNear(cell, map, 6f), map);
                    HealthUtility.DamageUntilDowned(mech, false);
                    dlg.Select(mech);
                    t.Check(dlg.Pages().Contains("Mech"), "74: Mech page for a mech");
                    dlg.ActMechControl();
                    t.Check(mech.Faction == Faction.OfPlayer, "74: took control of a hostile mech");
                    if (mech.needs?.energy != null)
                    {
                        mech.needs.energy.CurLevelPercentage = 0.2f;
                        dlg.ActEnergy(mech.needs.energy);
                        t.Check(mech.needs.energy.CurLevelPercentage > 0.99f, "74: energy filled");
                    }
                }
            }
            yield break;
        }

        // ---------------------------------------------------------------- 75
        IEnumerable<int> Ledger(TestContext t, Building_DNDMConsole con, Dialog_DNDMConsole dlg, SettingsGuard g)
        {
            var comp = ConsoleKit.Comp;
            var mine = comp.ledger.Where(e => e.consoleId == con.thingIDNumber).ToList();
            var odd = mine.Where(e => e.text.NullOrEmpty() || e.pawnId <= 0).Select(e => e.pawnLabel + ":" + e.text + ":" + e.pawnId).ToList();
            t.Check(mine.Count > 30 && mine.Any(e => e.final) && odd.Count == 0, "75: every step is in the ledger with this console (" + mine.Count + ", " + mine.Count(e => e.final) + " final" + (odd.Count > 0 ? "; odd: " + string.Join(" | ", odd.Take(5)) : "") + ")");
            g.Set("dndm.consoleLedgerMax", 20f);
            Apply();
            for (int i = 0; i < 30; i++) comp.Log(dlg.pawn, con.thingIDNumber, "trim " + i, false);
            t.Check(comp.ledger.Count == 20 && comp.ledger.Last().text == "trim 29", "75: trimmed at ledgerMax 20, newest kept");
            yield break;
        }

        // ---------------------------------------------------------------- 76
        IEnumerable<int> Switches(TestContext t, Building_DNDMConsole con, Map map, IntVec3 cell, SettingsGuard g)
        {
            var p = Keep(Colonist(map, cell));
            g.Set("dndm.consoleOnGenes", false);
            Apply();
            var dlg = new Dialog_DNDMConsole(con, p);
            t.Check(!dlg.Pages().Contains("Genes") && (!ModsConfig.IdeologyActive || dlg.Pages().Contains("Faith")), "76: sub area Genes off: Genes page hidden, the others stay");
            g.Set("dndm.consoleOnGenes", true);
            g.Section("console", false);
            Apply();
            var entry = EntryOf(ConsoleKit.Console);
            t.Check(entry == null || !entry.Visible, "76: area off: architect entry hidden");
            var open = con.GetGizmos().OfType<Command_Action>().FirstOrDefault(c => c.defaultLabel == "DNDM_Console_Open".Translate());
            t.Check(open != null && !open.Disabled, "76: area off (default rule): a standing console still opens");
            var gate = ConsoleKit.Console.PlaceWorkers.OfType<PlaceWorker_DNDMGate>().FirstOrDefault();
            var rep = gate?.AllowsPlacing(ConsoleKit.Console, cell + new IntVec3(10, 0, 8), Rot4.North, map) ?? AcceptanceReport.WasAccepted;
            t.Check(gate != null && !rep.Accepted && rep.Reason == "DNDM_AreaOff".Translate().ToString(), "76: area off: a new blueprint is refused (" + rep.Reason + ")");
            g.Set("dndm.offStopsStanding", true);
            Apply();
            open = con.GetGizmos().OfType<Command_Action>().FirstOrDefault(c => c.defaultLabel == "DNDM_Console_Open".Translate());
            t.Check(open != null && open.Disabled && open.disabledReason == "DNDM_AreaOff".Translate(), "76: with 'also stop': gizmo disabled with the reason");
            g.Section("console", true);
            g.Set("dndm.offStopsStanding", false);
            g.Set("dndm.consoleAllowStrangers", false);
            Apply();
            var friend = ConsoleKit.Friendly();
            var vis = friend != null ? Keep(ConsoleKit.Member(map, friend, cell)) : null;
            dlg.RefreshTargets(true);
            bool Listed(Pawn x) => dlg.pawnsNear.Contains(x) || dlg.pawnsOn.Contains(x);
            t.Check(vis == null || (!Listed(vis) && Listed(p)), "76: strangers off: the visitor is not listed, the colonist is (" + (vis != null && Listed(vis)) + ", " + Listed(p) + ")");
            g.Set("dndm.consoleAllowStrangers", true);
            g.Set("dndm.consoleMapWide", true);
            Apply();
            var far = Keep(Colonist(map, CellFinder.RandomClosewalkCellNear(map.Center, map, 10)));
            dlg.RefreshTargets(true);
            t.Check(Listed(far) && (vis == null || Listed(vis)), "76: map wide: every pawn of the map is listed (" + dlg.pawnsNear.Count + ", far " + Listed(far) + ", visitor " + (vis == null || Listed(vis)) + ")");
            t.Check(con.GetInspectString().Contains("DNDM_Console_Inspect_Map".Translate()), "76: map wide: inspect says the whole map");
            g.Set("dndm.consoleMapWide", false);
            g.Set("dndm.consoleRadius", 0f);
            Apply();
            dlg.RefreshTargets(true);
            t.Check(dlg.pawnsNear.Count == 0, "settings: reach 0 lists only pawns on the console (" + dlg.pawnsNear.Count + " in reach)");
            yield break;
        }
    }
}
#endif
