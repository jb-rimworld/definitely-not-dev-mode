#if JB_TESTS
// dndm.devilmechs: the Devil's Mechs of the Genes area (2.2, Biotech). A Devil's Gestator makes mechs with a Devil's Core and
// no mechanitor; the suite checks the real effects: controlled and draftable without overseer, an ordered attack hurts a raider,
// no damage taken, energy stays full, never feral, a lifter hauls on its own, every mech job allowed, settings live.
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.devilmechs <label>
using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class DevilMechsSuite : KitTestSuite
    {
        public override string Name => "dndm.devilmechs";
        public override int MaxTicks => 30000;

        readonly List<Thing> made = new List<Thing>();
        T Keep<T>(T x) where T : Thing { if (x != null) made.Add(x); return x; }

        public override IEnumerable<int> Run(TestContext t)
        {
            if (!ModsConfig.BiotechActive) { t.Check(GenesModule.Instance == null || !GenesModule.Instance.Available, "without Biotech the Genes area is absent"); yield break; }
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in made.AsEnumerable().Reverse()) Gone(x);
                made.Clear();
            }
        }

        static Faction hostile;

        static Faction Hostile()
        {
            if (hostile != null && !hostile.defeated) return hostile;
            hostile = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x => !x.IsPlayer && x.def.humanlikeFaction && x.HostileTo(Faction.OfPlayer));
            if (hostile == null)
            {
                hostile = FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(FactionDefOf.Pirate, default, true));
                Find.FactionManager.Add(hostile);
            }
            return hostile;
        }

        static int Wounds(Pawn p) => p.health.hediffSet.hediffs.Count(x => x is Hediff_Injury);

        /// <summary>The real draft toggle of the pawn's gizmos (vanilla Pawn_DraftController builds it, bound to the draft hotkey).</summary>
        internal static Command_Toggle DraftButton(Pawn p) => p.GetGizmos().OfType<Command_Toggle>().FirstOrDefault(c => c.hotKey == KeyBindingDefOf.Command_ColonistDraft);

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = GenesModule.Instance;
            var map = t.Map;
            int mark = t.Mark();
            t.Check(m != null && DevilsCore.Def != null && DNDMAreas.On("Genes/MechCore"), "Genes area with the Devil's Core family on");
            if (m == null || DevilsCore.Def == null) yield break;
            t.Check(Patched(typeof(CompOverseerSubject), nameof(CompOverseerSubject.State), HarmonyLib.MethodType.Getter)
                    && Patched(typeof(Pawn_DraftController), nameof(Pawn_DraftController.ShowDraftGizmo), HarmonyLib.MethodType.Getter)
                    && Patched(typeof(MechanitorUtility), nameof(MechanitorUtility.InMechanitorCommandRange))
                    && Patched(typeof(Pawn), nameof(Pawn.GetDisabledWorkTypes))
                    && Patched(typeof(ThinkNode_ConditionalWorkMode), "Satisfied")
                    && Patched(typeof(MechanitorUtility), nameof(MechanitorUtility.CanDraftMech)), "the six mech patches are in place");

            if (!Field(map, 24, 16, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            var gest = Keep(Spawn(map, m.gestator, null, r.Min + new IntVec3(2, 0, 2), Rot4.North)) as Building_DNDMGestator;

            // the gestator offers the cores, and no bosses for them ---------------------------------------------------------
            CloseMenus();
            Call(gest, "ChooseMechanitor");
            var opts = Options(TopMenu()).Select(o => o.Label).ToList();
            t.Check(new[] { "I", "II", "III" }.All(x => opts.Contains("DNDM_Genes_CoreOption".Translate(x).ToString())), "the gestator offers Devil's Core Mk. I, II, III (" + opts.Count + " options)");
            CloseMenus();
            Call(gest, "ChooseCoreMech", 3);
            var pick = Find.WindowStack.Windows.OfType<Dialog_DNDMPick>().LastOrDefault();
            var all = pick == null ? null : Field<List<Dialog_DNDMPick.Option>>(pick, "all");
            var names = all?.Select(o => o.label).ToList() ?? new List<string>();
            string L(string def) => DefDatabase<ThingDef>.GetNamedSilentFail(def)?.LabelCap.ToString() ?? def;
            t.Check(new[] { "Mech_Militor", "Mech_Lancer", "Mech_Scyther", "Mech_Pikeman", "Mech_Legionary", "Mech_Tesseron", "Mech_Lifter" }.All(d => names.Contains(L(d)))
                    && names.Any(n => n.ToLowerInvariant().Contains("centipede")), "core list: militor, lancer, scyther, pikeman, centipede, legionary, tesseron, lifter (" + names.Count + ")");
            t.Check(!names.Contains(L("Mech_Warqueen")) && !names.Contains(L("Mech_Centurion")), "no war queen, no centurion (ultra-heavies need a mechanitor)");
            pick?.Close(false);

            // a militor with a Mk. III core, nobody overseeing it -----------------------------------------------------------
            var militorDef = DefDatabase<ThingDef>.GetNamed("Mech_Militor");
            var mil = Keep(gest.MakeCore(militorDef, 3));
            t.Check(mil != null && mil.Spawned && mil.Faction == Faction.OfPlayer && DevilsCore.Has(mil), "a militor with a Devil's Core Mk. III walks out (" + mil?.health.hediffSet.GetFirstHediffOfDef(DevilsCore.Def)?.LabelCap + ")");
            if (mil == null) yield break;
            t.Check(mil.GetOverseer() == null && mil.IsColonyMechPlayerControlled && !mil.IsColonyMechRequiringMechanitor() && mil.OverseerSubject.State == OverseerSubjectState.Overseen,
                    "no overseer, yet player-controlled and not uncontrolled");
            t.Check(mil.drafter != null && mil.drafter.ShowDraftGizmo, "the draft button is shown");
            var draftCmd = DraftButton(mil);
            t.Check(draftCmd != null && !draftCmd.Disabled && MechanitorUtility.CanDraftMech(mil).Accepted,
                    "and it can be clicked (not greyed out: " + (draftCmd == null ? "no button" : draftCmd.Disabled ? "disabled, " + draftCmd.disabledReason : "enabled") + ")");
            var col = DefDatabase<PawnColumnDef>.AllDefsListForReading.FirstOrDefault(c => c.workerClass == typeof(PawnColumnWorker_DraftMech));
            t.Check(col == null || MechanitorUtility.CanDraftMech(mil), "the mech tab's draft column accepts it too");
            float baseMove = militorDef.GetStatValueAbstract(StatDefOf.MoveSpeed);
            t.Check(Mathf.Approximately(mil.GetStatValue(StatDefOf.IncomingDamageFactor), 0f) && Mathf.Approximately(mil.GetStatValue(StatDefOf.MechEnergyUsageFactor), 0f)
                    && mil.GetStatValue(StatDefOf.MoveSpeed) >= baseMove + 5f && mil.GetStatValue(StatDefOf.WorkSpeedGlobal) >= 7.9f * militorDef.GetStatValueAbstract(StatDefOf.WorkSpeedGlobal),
                    "core stats: damage x0, energy use x0, move " + baseMove.ToString("0.#") + " → " + mil.GetStatValue(StatDefOf.MoveSpeed).ToString("0.#") + ", work x8");
            t.Check(!mil.WorkTypeIsDisabled(WorkTypeDefOf.Hauling) && mil.workSettings != null && mil.workSettings.GetPriority(WorkTypeDefOf.Hauling) > 0,
                    "a militor may haul (every mech job), priority " + mil.workSettings?.GetPriority(WorkTypeDefOf.Hauling));
            t.Check(MechanitorUtility.InMechanitorCommandRange(mil, new LocalTargetInfo(new IntVec3(map.Size.x - 3, 0, map.Size.z - 3))), "orders reach it anywhere on the map");

            // drafted, ordered to attack a raider ------------------------------------------------------------------------------
            mil.jobs.StopAll();
            mil.drafter.Drafted = true;
            t.Check(mil.Drafted, "drafted");
            var raider = Keep(Colonist(map, mil.Position + new IntVec3(7, 0, 0), faction: Hostile()));
            raider.equipment?.DestroyAllEquipment();               // unarmed: it can only punch the invincible mech
            raider.jobs.StopAll(); raider.stances?.stunner?.StunFor(3000, null, false);
            bool took = mil.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.AttackStatic, raider), JobTag.DraftedOrder);
            t.Check(took, "the attack order is taken (" + mil.CurJobDef?.defName + ")");
            int w0 = Wounds(raider);
            bool hit = false;
            for (int i = 0; i < 20 && !hit; i++) { yield return 60; hit = raider.Dead || raider.Downed || Wounds(raider) > w0; }
            t.Check(hit, "the militor shot the raider (" + Wounds(raider) + " wounds, downed " + raider.Downed + ", dead " + raider.Dead + ")");
            mil.TakeDamage(new DamageInfo(DamageDefOf.Cut, 30f));
            mil.TakeDamage(new DamageInfo(DamageDefOf.Bullet, 30f));
            t.Check(Wounds(mil) == 0 && !mil.Dead, "a cut and a bullet leave no wound on it");
            Gone(raider);
            mil.drafter.Drafted = false;

            // energy, feral ---------------------------------------------------------------------------------------------------
            var e = mil.needs?.energy;
            t.Check(e != null && Mathf.Approximately(e.FallPerDay, 0f), "energy falls 0 per day (" + e?.FallPerDay + ")");
            if (e != null) e.CurLevel = e.MaxLevel;
            var lifterDef = DefDatabase<ThingDef>.GetNamed("Mech_Lifter");
            var lifter = Keep(gest.MakeCore(lifterDef, 1));
            t.Check(lifter != null && DevilsCore.Has(lifter) && lifter.GetOverseer() == null, "a lifter with a Mk. I core");

            // the lifter hauls on its own (Work mode without a control group) ---------------------------------------------------
            var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            var zc = new CellRect(r.maxX - 3, r.minZ + 1, 3, 3);
            foreach (var c in zc) zone.AddCell(c);
            var steel = Drop(map, ThingDefOf.Steel, 40, r.Min + new IntVec3(12, 0, 10));
            var hp = DevilsBotsSuite.Idle(map, WorkTypeDefOf.Hauling);
            bool hauled = false, sawHaul = false;
            for (int i = 0; i < 200 && !hauled; i++)
            {
                yield return 20;
                sawHaul |= DevilsBotsSuite.HaulingSteel(lifter) || DevilsBotsSuite.HaulingSteel(mil);
                hauled = zc.Cells.Any(c => c.GetThingList(map).Any(x => x.def == ThingDefOf.Steel));
            }
            DevilsBotsSuite.Restore(hp, WorkTypeDefOf.Hauling);
            t.Check(sawHaul && hauled, "a Devil's mech carried the steel into the stockpile without any mechanitor (hauling seen " + sawHaul + ", in the stockpile " + hauled + ")");
            foreach (var c in zc) foreach (var x in c.GetThingList(map).Where(x => x.def == ThingDefOf.Steel).ToList()) x.Destroy();
            if (!steel.Destroyed) steel.Destroy();
            zone.Delete();
            t.Check(e == null || e.CurLevel >= e.MaxLevel * 0.99f, "after ~4,000 ticks the militor's energy is still full (" + e?.CurLevelPercentage.ToStringPercent() + ")");
            t.Check(mil.Faction == Faction.OfPlayer && !mil.IsColonyMechRequiringMechanitor(), "never feral: still ours, never uncontrolled");

            // settings live ---------------------------------------------------------------------------------------------------
            g.Set("dndm.genesMechAllWork", false); Apply();
            t.Check(mil.WorkTypeIsDisabled(WorkTypeDefOf.Hauling), "every-job setting off: the militor no longer hauls");
            g.Set("dndm.genesMechAllWork", true); Apply();
            t.Check(!mil.WorkTypeIsDisabled(WorkTypeDefOf.Hauling), "and on again");
            g.Set("dndm.genesMechInvincible", false); Apply();
            var cut = new DamageInfo(DamageDefOf.Cut, 6f);
            cut.SetIgnoreArmor(true);   // a militor's armour deflects a light cut now and then: the test is about the core, not luck
            mil.TakeDamage(cut);
            int wm = Wounds(mil);
            t.Check(wm > 0, "invincibility off: a cut wounds it");
            g.Set("dndm.genesMechInvincible", true); Apply();
            yield return 520;
            t.Check(Wounds(mil) < wm || mil.health.hediffSet.hediffs.OfType<Hediff_Injury>().All(x => x.Severity < 4f), "the core mends the wound");
            g.Set("dndm.genesOnMechCore", false); g.Set("dndm.offStopsStanding", true); Apply();
            t.Check(!mil.IsColonyMechPlayerControlled && mil.GetStatValue(StatDefOf.IncomingDamageFactor) > 0.5f, "family off with \"also stop\": the core does nothing (vanilla rules)");
            g.Set("dndm.offStopsStanding", false); Apply();
            t.Check(mil.IsColonyMechPlayerControlled, "family off alone: standing cores keep working");
            // the global switch alone, the way the settings window delivers it (one key, no re-apply of everything by the test)
            DNDMMod.K.Set("dndm.offStopsStanding", 1f); DNDMSync.Changed("dndm.offStopsStanding");
            t.Check(mil.GetStatValue(StatDefOf.IncomingDamageFactor) > 0.5f && mil.GetStatValue(StatDefOf.WorkSpeedGlobal) < 7.9f * militorDef.GetStatValueAbstract(StatDefOf.WorkSpeedGlobal),
                    "only \"also stop\" switched on afterwards: the cores drop their stage at once (damage x" + mil.GetStatValue(StatDefOf.IncomingDamageFactor).ToString("0.##") + ")");
            DNDMMod.K.Set("dndm.offStopsStanding", 0f); DNDMSync.Changed("dndm.offStopsStanding");
            t.Check(Mathf.Approximately(mil.GetStatValue(StatDefOf.IncomingDamageFactor), 0f), "and off again: invincible again");
            g.Set("dndm.genesOnMechCore", true); Apply();
            // the whole Genes area off with "also stop": no Apply runs for it, the cores must still stop
            g.Section("genes", false); g.Set("dndm.offStopsStanding", true); Apply();
            t.Check(mil.GetStatValue(StatDefOf.IncomingDamageFactor) > 0.5f && mil.GetStatValue(StatDefOf.MoveSpeed) < baseMove + 1f && !mil.IsColonyMechPlayerControlled,
                    "Genes area off with \"also stop\": the core's stage is gone (damage x" + mil.GetStatValue(StatDefOf.IncomingDamageFactor).ToString("0.##") + ", move " + mil.GetStatValue(StatDefOf.MoveSpeed).ToString("0.#") + ")");
            t.Check(mil.WorkTypeIsDisabled(WorkTypeDefOf.Hauling), "and the militor's work types are its race's again (no hauling)");
            g.Section("genes", true); g.Set("dndm.offStopsStanding", false); Apply();
            t.Check(Mathf.Approximately(mil.GetStatValue(StatDefOf.IncomingDamageFactor), 0f) && !mil.WorkTypeIsDisabled(WorkTypeDefOf.Hauling), "area on again: the core works again");

            // a mechanitor's own mech with a core keeps its mechanitor's rules ---------------------------------------------------
            var mt = Keep(Colonist(map, r.CenterCell));
            mt.health.AddHediff(HediffDefOf.MechlinkImplant, mt.health.hediffSet.GetBrain());
            PawnComponentsUtility.AddAndRemoveDynamicComponents(mt);
            Call(gest, "Make", mt, lifterDef);
            var bound = map.mapPawns.SpawnedColonyMechs.FirstOrDefault(x => x.def == lifterDef && x.GetOverseer() == mt);
            if (bound != null)
            {
                Keep(bound);
                var core = HediffMaker.MakeHediff(DevilsCore.Def, bound); core.Severity = 2;
                bound.health.AddHediff(core);
                t.Check(bound.IsColonyMechPlayerControlled && bound.GetOverseer() == mt && bound.GetMechControlGroup() != null && Mathf.Approximately(bound.GetStatValue(StatDefOf.IncomingDamageFactor), 0f),
                        "a mechanitor's lifter with a core: still in its control group, core stats on");
            }
            else t.Check(false, "the gestator made a lifter for the test mechanitor");

            t.CheckNoRedErrors(mark, "no red errors from the Devil's Mechs");
        }
    }

    /// <summary>
    /// dndm.devilsave (explicit): leaves Devil's bots (with Misc. Robots in the run) and Devil's mechs in the running game, for the
    /// build phase of a save round trip or of `jbmod removal`:
    ///   jbmod DefinitelyNotDevMode removal <label> --build dndm.devilsave,dndm.prepremoval haplo.miscellaneous.robots
    /// </summary>
    sealed class DevilSaveSuite : KitTestSuite
    {
        public override string Name => "dndm.devilsave";
        public override int MaxTicks => 3000;
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            if (!Field(map, 16, 10, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            var robots = MiscRobotsModule.Instance;
            if (robots != null && robots.Available)
            {
                Put(map, T("DNDM_BotStation_Hauler_MkII"), r.Min + new IntVec3(1, 0, 1));
                Put(map, T("DNDM_BotStation_Omni_MkIII"), r.Min + new IntVec3(3, 0, 1));
                yield return 400;
                int bots = map.mapPawns.AllPawnsSpawned.Count(p => DevilsBots.IsDevilsBot(p.def));
                t.Check(bots >= 2, "two Devil's bots out of their stations (" + bots + ")");
            }
            else t.Note("Misc. Robots not in the run: no Devil's bots");
            var gm = GenesModule.Instance;
            if (gm != null && DevilsCore.Def != null)
            {
                var gest = Spawn(map, gm.gestator, null, r.Min + new IntVec3(8, 0, 4), Rot4.North) as Building_DNDMGestator;
                var a = gest.MakeCore(DefDatabase<ThingDef>.GetNamed("Mech_Militor"), 3);
                var b = gest.MakeCore(DefDatabase<ThingDef>.GetNamed("Mech_Lifter"), 1);
                yield return 60;
                t.Check(a != null && b != null && DevilsCore.Has(a) && DevilsCore.Has(b), "two Devil's mechs with a core");
            }
        }
    }
}
#endif
