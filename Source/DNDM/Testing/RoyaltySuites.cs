#if JB_TESTS
// dndm.royalty: area Royalty, merged handoff DNDM_Areas_merged.md tests 29-33, 34 (Royalty part), plus the unverified points of
// DNDM_Faith.md (negative neural heat, positional __0/__1 arguments of the Notary patches).
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.royalty <label>
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class RoyaltySuite : KitTestSuite
    {
        public override string Name => "dndm.royalty";
        public override int MaxTicks => 30000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef D(RoyaltyModule.Fam f, int tier = 1) => RoyaltyModule.Instance?.Defs(f)?[Mathf.Clamp(tier, 1, RoyaltyModule.Instance.Defs(f).Length) - 1];

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            if (!ModsConfig.RoyaltyActive) { t.Check(RoyaltyModule.Instance == null || !RoyaltyModule.Instance.Available, "without Royalty the area is absent"); yield break; }
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var w in Find.WindowStack.Windows.OfType<Dialog_DevilsNotary>().ToList()) w.Close(false);
                foreach (var x in made) Gone(x);
                made.Clear();
            }
        }

        /// <summary>Puts the pawn at 80 % neural heat, waits, reports how much it lost (vanilla recovery included).</summary>
        static IEnumerable<int> Cooling(Pawn p, int ticks, Action<float> result)
        {
            // drafted: the pawn stands still (an idle colonist wandered out of the 9.9 cells in run dar_de: 2.1 instead of 4.0)
            p.jobs.StopAll();
            if (p.drafter != null) p.drafter.Drafted = true;
            p.psychicEntropy.RemoveAllEntropy();
            p.psychicEntropy.TryAddEntropy(p.psychicEntropy.MaxEntropy * 0.8f, null, scale: false, overLimit: true);
            float a0 = p.psychicEntropy.EntropyValue;
            yield return ticks;
            result(a0 - p.psychicEntropy.EntropyValue);
            if (p.drafter != null) p.drafter.Drafted = false;
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = RoyaltyModule.Instance;
            var map = t.Map;
            var empire = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Empire);
            t.Check(m != null && empire != null, "Royalty module and the Empire (" + empire?.Name + ")");
            if (m == null || empire == null) yield break;
            if (!Field(map, 14, 10, out var r)) { t.Check(false, "a free 14x10 area"); yield break; }

            // 29. notary: dialog draws (also searched), honor, grant, remove ------------------------------------------------------
            var notary = Keep(Spawn(map, D(RoyaltyModule.Fam.Notary), null, r.Min + new IntVec3(1, 0, 1), Rot4.North));
            var noble = Keep(Colonist(map, notary.Position)) as Pawn;
            var open = Gizmo(notary, LabelStart("DNDM_Royalty_Cmd_Notary")) as Command_Action;
            t.Check(open != null && !open.Disabled, "the Notary's desk can be opened");
            open?.action();
            var dlg = Find.WindowStack.Windows.OfType<Dialog_DevilsNotary>().LastOrDefault();
            t.Check(dlg != null, "Dialog_DevilsNotary opened");
            if (dlg != null)
            {
                dlg.forcePause = false; dlg.absorbInputAroundWindow = false; dlg.closeOnClickedOutside = false;
                AreaKit.SetField(dlg, "pawn", noble);
                int errs = Find.WindowStack.Windows.Count;
                foreach (var y in t.Frames(3)) yield return y;
                Shot(t, "royalty_notary_all_" + LanguageDatabase.activeLanguage?.folderName);
                AreaKit.SetField(dlg, "search", "baron");
                foreach (var y in t.Frames(3)) yield return y;
                Shot(t, "royalty_notary_baron_" + LanguageDatabase.activeLanguage?.folderName);
                t.Check(Find.WindowStack.IsOpen(dlg), "the dialog draws (all titles, then searched \"baron\") and stays open");
                var baron = DefDatabase<RoyalTitleDef>.GetNamed("Baron");
                var hits = empire.def.RoyalTitlesAwardableInSeniorityOrderForReading.Where(x => x.GetLabelFor(noble).ToLowerInvariant().Contains("baron") || x.defName.ToLowerInvariant().Contains("baron")).ToList();
                t.Check(hits.Contains(baron), "the search \"baron\" matches the Baron title (" + string.Join(", ", hits.Select(x => x.defName)) + ")");
                dlg.Close(false);
            }
            // 29. with no faction that awards titles the desk is disabled with the reason (factions taken out of the list for one check, same tick)
            {
                var all = Find.FactionManager.AllFactionsListForReading;   // the live list
                var titled = all.Where(f => !f.IsPlayer && f.def.HasRoyalTitles).Select(f => (f, all.IndexOf(f))).ToList();
                string reason;
                try
                {
                    foreach (var (f, _) in titled) all.Remove(f);
                    var c0 = Gizmo(notary, LabelStart("DNDM_Royalty_Cmd_Notary"));
                    reason = c0?.Disabled == true ? c0.disabledReason : null;
                }
                finally { foreach (var (f, i) in titled.OrderBy(x => x.Item2)) all.Insert(Mathf.Min(i, all.Count), f); }
                t.Check(titled.Count > 0 && reason == "DNDM_Royalty_Off_NoTitleFaction".Translate().Resolve(), "with 0 title factions the desk is disabled: \"" + reason + "\" (" + titled.Count + " taken out, all back: " + RoyalHelp.TitleFactions().Count() + ")");
            }
            int fav0 = noble.royalty.GetFavor(empire);
            var title0 = noble.royalty.GetCurrentTitle(empire);
            noble.royalty.GainFavor(empire, m.honorSteps[1]);
            var title1 = noble.royalty.GetCurrentTitle(empire);
            t.Check(noble.royalty.GetFavor(empire) == fav0 + 10 || title1 != title0, "+10 honor (" + fav0 + " → " + noble.royalty.GetFavor(empire) + ", title " + (title0?.defName ?? "none") + " → " + (title1?.defName ?? "none") + "; vanilla promotes when the honor is enough)");
            var count = DefDatabase<RoyalTitleDef>.GetNamed("Count");
            noble.royalty.SetTitle(empire, count, grantRewards: m.titleGrantsRewards, rewardsOnlyForNewestTitle: false, sendLetter: true);
            t.Check(noble.royalty.GetCurrentTitle(empire) == count, "Grant Count: title set (with rewards: " + m.titleGrantsRewards + ")");
            var asc = noble.story.traits.GetTrait(TraitDefOf.Ascetic);
            if (asc != null) noble.story.traits.RemoveTrait(asc);
            noble.royalty.MostSeniorTitle.conceited = true;   // vanilla: food demands only for conceited nobles
            // vanilla: a nudist (trait, or an ideoligion that prefers nudity) has no apparel demand at all, Notary or not
            // (ApparelUtility.IsRequirementActive). The random noble had one in 2 of 27 runs (probe 25.11.: a Nudism ideoligion = 60/60
            // nobles without demand, the Nudist trait about 1 in 60): the check needs a noble vanilla makes demands of.
            string clothedNote = AreaKit.MakeDemanding(noble);

            // 30. waiver: food and apparel thoughts; visiting noble keeps vanilla rules --------------------------------------------
            t.Check(Patched(typeof(FoodUtility), "InappropriateForTitle") && Patched(typeof(ThoughtWorker_RoyalTitleApparelRequirementNotMet), "CurrentStateInternal"), "the Notary patches are applied");
            var meal = ThingDefOf.MealSimple;
            bool foodOk = !FoodUtility.InappropriateForTitle(meal, noble, false);
            var apparelThought = DefDatabase<ThoughtDef>.GetNamed("TitleApparelRequirementNotMet");
            foreach (var a in noble.apparel.WornApparel.ToList()) noble.apparel.Remove(a);
            bool apparelOff = !apparelThought.Worker.CurrentState(noble).Active;
            t.Check(foodOk && apparelOff, "with a Notary: the Count may eat a simple meal (" + foodOk + ") and wear nothing without a thought (" + apparelOff + ")");
            var visitor = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("Empire_Royal_Count"), empire, forceGenerateNewPawn: true));
            if (visitor.royalty?.MostSeniorTitle != null) visitor.royalty.MostSeniorTitle.conceited = true;
            var vasc = visitor.story?.traits.GetTrait(TraitDefOf.Ascetic);
            if (vasc != null) visitor.story.traits.RemoveTrait(vasc);
            bool visitorStrict = visitor.royalty?.MostSeniorTitle != null && FoodUtility.InappropriateForTitle(meal, visitor, false);
            t.Check(visitorStrict, "a visiting Empire Count keeps vanilla food rules (simple meal inappropriate: " + visitorStrict + ") — positional __1 reads the pawn");
            visitor.Destroy();
            Gone(notary);
            bool foodBack = FoodUtility.InappropriateForTitle(meal, noble, false);
            bool apparelBack = apparelThought.Worker.CurrentState(noble).Active;
            int demands = noble.apparel.ActiveRequirementsForReading.Count;
            t.Check(foodBack && apparelBack, "Notary gone: the rules are back (food " + foodBack + ", apparel thought " + apparelBack + "; vanilla apparel demands on this noble " + demands + clothedNote + ")");

            // 32. majordomo ------------------------------------------------------------------------------------------------------
            var inner = new CellRect(r.minX + 6, r.minZ + 1, 4, 4);
            var walls = new List<Thing>();
            Clear(map, inner.ExpandedBy(1));
            var room = BuildRoom(map, inner, walls);
            foreach (var w in walls) Keep(w);
            var throne = Keep(Put(map, ThingDef.Named("Throne"), inner.CenterCell, Rot4.South));
            map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms();
            room = inner.CenterCell.GetRoom(map);
            var reqs = count.throneRoomRequirements ?? new List<RoomRequirement>();
            int unmet0 = reqs.Count(x => !x.MetOrDisabled(room, noble));
            t.Check(unmet0 > 0, "a bare throne room has unmet Count requirements (" + unmet0 + " of " + reqs.Count + ")");
            var mj = Keep(Spawn(map, D(RoyaltyModule.Fam.Majordomo, 1), null, inner.Min, Rot4.North));
            yield return 260;
            room = inner.CenterCell.GetRoom(map);
            int unmet1 = reqs.Count(x => !x.MetOrDisabled(room, noble));
            t.Check(unmet1 == 0, "Majordomo Mk. I in the room: no unmet requirement (" + unmet1 + ")");
            var mj2 = KitTiers.Swap(mj, KitTiers.SiblingAt(mj.def, 2)); made.Remove(mj); Keep(mj2);
            t.Check(mj2?.def == D(RoyaltyModule.Fam.Majordomo, 2), "tier change Majordomo Mk. I → Mk. II");
            Gone(mj2);
            yield return 260;
            room = inner.CenterCell.GetRoom(map);
            int unmet2 = reqs.Count(x => !x.MetOrDisabled(room, noble));
            t.Check(unmet2 == unmet0, "Majordomo gone: the requirements return within 250 ticks (" + unmet2 + ")");
            Gone(throne);
            foreach (var w in walls) Gone(w);
            Unroof(map, inner);

            // 31. font: +1 psylink up to the max, neural heat aura ---------------------------------------------------------------
            var font = Keep(Spawn(map, D(RoyaltyModule.Fam.Font, 1), null, r.Min + new IntVec3(1, 0, 6), Rot4.North));
            var psy = Keep(Colonist(map, font.Position)) as Pawn;
            var cmd = Gizmo(font, LabelStart("DNDM_Royalty_Cmd_Psylink")) as Command_Action;
            int steps = 0;
            for (int i = 0; i < 8 && cmd != null; i++)
            {
                CloseMenus();
                cmd.action();
                var o = Options(TopMenu()).FirstOrDefault(x => x.Label.StartsWith(psy.LabelShortCap));
                if (o?.action == null) break;
                o.action(); steps++;
            }
            CloseMenus();
            int maxLvl = psy.GetMaxPsylinkLevel();
            t.Check(psy.GetPsylinkLevel() == maxLvl && steps == maxLvl, "\"+1 psylink level\" from 0 up to " + maxLvl + " (" + steps + " steps, level " + psy.GetPsylinkLevel() + ")");
            cmd.action();
            var last = Options(TopMenu()).FirstOrDefault(x => x.Label.StartsWith(psy.LabelShortCap));
            CloseMenus();
            t.Check(last != null && last.action == null, "at level " + maxLvl + " the option is disabled: \"" + last?.Label + "\"");
            // the control spot must really lie outside the aura: "30 cells east" clamped at the map edge landed inside it (integration run 25.11.)
            IntVec3 far = IntVec3.Invalid;
            foreach (var c in GenRadial.RadialCellsAround(font.Position, 45f, true))
                if (c.InBounds(map) && c.DistanceTo(font.Position) >= 25f && c.Standable(map) && !c.Fogged(map) && c.GetFirstBuilding(map) == null
                    && map.reachability.CanReach(font.Position, c, Verse.AI.PathEndMode.OnCell, TraverseMode.PassDoors, Danger.Deadly)) { far = c; break; }
            if (!far.IsValid) far = CellFinder.RandomClosewalkCellNear((font.Position + new IntVec3(30, 0, 0)).ClampInsideMap(map), map, 4);
            var ctrl = Keep(Colonist(map, far)) as Pawn;
            for (int i = 0; i < maxLvl; i++) ctrl.ChangePsylinkLevel(1, sendLetter: false);
            t.Note("psy: psylink " + psy.GetPsylinkLevel() + ", max heat " + psy.psychicEntropy.MaxEntropy + "; control: psylink " + ctrl.GetPsylinkLevel() + ", max heat " + ctrl.psychicEntropy.MaxEntropy);
            var hediffs0 = psy.health.hediffSet.hediffs.Where(h => h.def != HediffDefOf.PsychicEntropy).Select(h => h.def.defName).OrderBy(x => x).ToList();
            // neural heat in absolute units: the Font removes 25 % of the pawn's max per hour. The same pawn is measured in range and then
            // ~30 cells away (vanilla recovery depends on the pawn's own stats, so a second pawn as control made this check flaky: 2.4 vs 4.0).
            float inRange = 0f, outside = 0f;
            foreach (var y in Cooling(psy, 500, v => inRange = v)) yield return y;
            var home = psy.Position;
            psy.Position = far; psy.Notify_Teleported();   // at least 25 cells away, Mk. I reaches 9.9
            foreach (var y in Cooling(psy, 500, v => outside = v)) yield return y;
            psy.Position = home; psy.Notify_Teleported();
            float extra = inRange - outside;
            float expect = psy.psychicEntropy.MaxEntropy * 0.25f * 500f / 2500f;
            t.Check(Mathf.Abs(extra - expect) < expect * 0.2f, "Font Mk. I: " + extra.ToString("0.0") + " neural heat more removed in range than ~30 cells away in 500 ticks (expected " + expect.ToString("0.0") + " = 25 % of max per hour; in range " + inRange.ToString("0.0") + ", outside " + outside.ToString("0.0") + ")");
            var hediffs1 = psy.health.hediffSet.hediffs.Where(h => h.def != HediffDefOf.PsychicEntropy).Select(h => h.def.defName).OrderBy(x => x).ToList();
            t.Check(hediffs1.SequenceEqual(hediffs0), "no odd hediff reaction to the cooling (same hediffs: " + string.Join(", ", hediffs1) + ")");
            t.Check(psy.psychicEntropy.CurrentPsyfocus > 0.2f, "the aura also refills psyfocus (" + psy.psychicEntropy.CurrentPsyfocus.ToStringPercent() + ")");
            var font3 = KitTiers.Swap(font, KitTiers.SiblingAt(font.def, 3)); made.Remove(font); Keep(font3);
            t.Check(font3?.def == D(RoyaltyModule.Fam.Font, 3), "tier change Font Mk. I → Mk. III");

            // 33. anima stone ------------------------------------------------------------------------------------------------------
            var stone = Keep(Spawn(map, D(RoyaltyModule.Fam.AnimaStone), null, r.Min + new IntVec3(6, 0, 6), Rot4.North));
            Gone(font3);
            psy.psychicEntropy.OffsetPsyfocusDirectly(-1f);
            var spot = CellFinder.StandableCellNear(stone.Position, map, 3f, c => !stone.OccupiedRect().Contains(c) && c.GetEdifice(map) == null && psy.CanReach(c, PathEndMode.OnCell, Danger.Deadly));
            psy.Position = spot; psy.Notify_Teleported();
            psy.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Meditate, spot, null, stone), JobCondition.InterruptForced);
            yield return 270;
            if (psy.CurJob?.def != JobDefOf.Meditate) t.Note("meditation job: " + psy.CurJob?.def?.defName + ", spot " + spot + ", mental state " + psy.MentalStateDef?.defName + ", downed " + psy.Downed);
            t.Check(psy.CurJob?.def == JobDefOf.Meditate && psy.CurJob.targetC.Thing == stone, "the colonist meditates on the Anima Stone");
            t.Check(psy.psychicEntropy.CurrentPsyfocus >= 0.99f, "meditating on it: psyfocus 100 % within 250 ticks (" + psy.psychicEntropy.CurrentPsyfocus.ToStringPercent() + ")");
            var treeCell = CellFinder.RandomClosewalkCellNear(r.Max + new IntVec3(6, 0, 0), map, 6, c => c.GetEdifice(map) == null && c.GetPlant(map) == null && map.fertilityGrid.FertilityAt(c) > 0.5f);
            var tree = Keep(GenSpawn.Spawn(ThingDef.Named("Plant_TreeAnima"), treeCell, map));
            var grass = tree.TryGetComp<CompSpawnSubplant>();
            int want = tree.TryGetComp<CompPsylinkable>()?.Props.requiredSubplantCountPerPsylinkLevel.Max() ?? 0;
            var gc = Gizmo(stone, LabelStart("DNDM_Royalty_Cmd_Grass")) as Command_Action;
            t.Check(gc != null && !gc.Disabled, "\"Grow anima grass\" enabled with an anima tree on the map");
            gc?.action();
            grass.Cleanup();
            t.Check(grass.SubplantsForReading.Count >= Mathf.Min(want, 10), "anima grass grown: " + grass.SubplantsForReading.Count + " of the " + want + " the highest psylink level needs");
            foreach (var s in grass.SubplantsForReading.ToList()) Gone(s);

            // 35-like: switch-off rule on the Font -------------------------------------------------------------------------------------
            var font1 = Keep(Spawn(map, D(RoyaltyModule.Fam.Font, 1), null, r.Min + new IntVec3(1, 0, 6), Rot4.North));
            psy.jobs.StopAll();
            psy.Position = font1.Position + new IntVec3(0, 0, -2); psy.Notify_Teleported();
            g.Set("dndm.royaltyOnFont", false); Apply();
            t.Check(EntryOf(font1.def)?.Visible != true, "Font family off: hidden in the Devil's tab");
            // one Font tick called directly (the switch-off gate is a Harmony prefix on the comp, so it applies to a direct call too):
            // deterministic, no vanilla recovery in between
            float OneTick()
            {
                psy.psychicEntropy.RemoveAllEntropy();
                psy.psychicEntropy.TryAddEntropy(psy.psychicEntropy.MaxEntropy * 0.8f, null, scale: false, overLimit: true);
                float before = psy.psychicEntropy.EntropyValue;
                font1.TryGetComp<CompDevilsFont>().CompTickRare();
                return before - psy.psychicEntropy.EntropyValue;
            }
            float oneExpect = psy.psychicEntropy.MaxEntropy * 0.25f * 250f / 2500f;
            float exOff = OneTick();
            t.Check(Mathf.Abs(exOff - oneExpect) < 0.01f, "the standing Font keeps working: one tick removes " + exOff.ToString("0.00") + " neural heat (" + oneExpect.ToString("0.00") + ")");
            g.Set("dndm.offStopsStanding", true); Apply();
            float exStop = OneTick();
            t.Check(Mathf.Abs(exStop) < 0.001f, "with \"switched-off areas also stop\" it stops (" + exStop.ToString("0.00") + ")");
            t.Check(Gizmo(font1, LabelStart("DNDM_Royalty_Cmd_Psylink"))?.Disabled == true, "and its gizmo is disabled with the reason");
            g.Set("dndm.offStopsStanding", false); g.Set("dndm.royaltyOnFont", true); Apply();
            if (noble.royalty.GetCurrentTitle(empire) != null) noble.royalty.SetTitle(empire, null, grantRewards: false, sendLetter: false);
            t.Check(noble.royalty.GetCurrentTitle(empire) == null, "\"Remove the title\" (SetTitle null) leaves no title");
        }
    }
}
#endif
