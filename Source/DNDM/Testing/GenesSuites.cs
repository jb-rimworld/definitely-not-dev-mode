#if JB_TESTS
// dndm.genes: area Genes (Biotech), merged handoff DNDM_Areas_merged.md tests 7-19 plus the unverified points of DNDM_Genes.md
// (bank hand-over on a tier change, vat learning, self-powered buildings in a grid during a solar flare, NPC gene leak).
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.genes <label>
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class GenesSuite : KitTestSuite
    {
        public override string Name => "dndm.genes";
        public override int MaxTicks => 60000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }

        public override IEnumerable<int> Run(TestContext t)
        {
            if (!ModsConfig.BiotechActive) { t.Check(GenesModule.Instance == null || !GenesModule.Instance.Available, "without Biotech the Genes area is absent"); yield break; }
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in made) Gone(x);
                made.Clear();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = GenesModule.Instance;
            var map = t.Map;
            t.Check(m != null && DNDMAreas.On("Genes"), "Genes module registered and on");
            if (m == null) yield break;

            // 7. printer ---------------------------------------------------------------------------------------------------
            var devils = DefDatabase<GeneDef>.AllDefsListForReading.Where(GenesModule.IsDevilsGene).ToList();
            t.Check(devils.Count == 55, "55 Devil's genes (" + devils.Count + ")");
            t.Check(devils.All(x => x.displayCategory?.defName == "DNDM_DevilsGenes"), "all in the category \"" + devils.FirstOrDefault()?.displayCategory?.label + "\"");
            t.Check(devils.All(x => x.Icon != null && x.Icon != BaseContent.BadTex), "every Devil's gene has its own icon");
            t.Check(devils.All(x => x.selectionWeight == 0f && !x.canGenerateInGeneSet && x.biostatCpx == 0 && x.biostatMet == 0 && x.biostatArc == 0), "every Devil's gene: weight 0, never in random gene sets, cost 0/0/0");
            if (!Field(map, 12, 8, out var r)) { t.Check(false, "a free 12x8 area"); yield break; }
            var printer = Keep(Spawn(map, m.printer, null, r.Min + new IntVec3(1, 0, 1), Rot4.North));
            t.Check(Gizmo(printer, "DNDM_Genes_Print".Translate()) != null, "the printer has the \"" + "DNDM_Genes_Print".Translate().ToString() + "\" gizmo");
            var opts = Call(printer, "GeneOptions") as System.Collections.IList;
            int devilOpts = 0;
            if (opts != null) foreach (var o in opts) if (((string)AccessTools.Field(o.GetType(), "sortKey").GetValue(o)).StartsWith("0")) devilOpts++;
            t.Check(devilOpts == 55, "the pick list offers the 55 Devil's genes first (" + devilOpts + " of " + opts?.Count + ")");
            var five = new[] { "DNDM_Gene_Immortal", "DNDM_Gene_Work_MkIII", "DNDM_Gene_Fast", "Deathless", "Hemogenic" }.Select(n => DefDatabase<GeneDef>.GetNamedSilentFail(n)).Where(x => x != null).ToList();
            int packsBefore = map.listerThings.ThingsOfDef(ThingDefOf.Genepack).Count;
            foreach (var gd in five) Call(printer, "Print", gd);
            int packsAfter = map.listerThings.ThingsOfDef(ThingDefOf.Genepack).Count;
            t.Check(packsAfter - packsBefore == five.Count, "printing " + five.Count + " genes (incl. archite Deathless) puts " + (packsAfter - packsBefore) + " packs on the floor");
            foreach (var p in map.listerThings.ThingsOfDef(ThingDefOf.Genepack).ToList()) if (p.Position.InHorDistOf(printer.Position, 6f)) p.Destroy();
            var bank1 = Keep(Spawn(map, m.banks[0], null, r.Min + new IntVec3(5, 0, 1), Rot4.North));
            var bankC = bank1.TryGetComp<CompGenepackContainer>();
            Call(printer, "Print", five[0]);
            t.Check(bankC.ContainedGenepacks.Count == 1, "with a Devil's Gene Bank within 20 cells the next print goes into the bank (" + bankC.ContainedGenepacks.Count + ")");

            // 8. bank: complexity, capacity, power, deterioration -----------------------------------------------------------
            var asm = Keep(Spawn(map, ThingDef.Named("GeneAssembler"), null, r.Min + new IntVec3(5, 0, 3), Rot4.North)) as Building_GeneAssembler;
            yield return 10;
            int baseCpx = (int)ThingDef.Named("GeneAssembler").GetStatValueAbstract(StatDefOf.GeneticComplexityIncrease);
            int cpx1 = asm?.MaxComplexity() ?? -1;
            t.Check(asm != null && asm.ConnectedFacilities.Contains(bank1), "a vanilla gene assembler links to the Devil's Gene Bank Mk. I");
            t.Check(cpx1 == 6 + 25 || cpx1 == baseCpx + 25, "assembler max complexity next to Mk. I: " + cpx1 + " (vanilla 6 + 25)");
            t.Check(bankC.Props.maxCapacity == 20 && m.BankCapacity(2) == 100 && m.BankCapacity(3) == 1000, "bank capacity 20/100/1000 (" + bankC.Props.maxCapacity + ")");
            t.Check(bank1.GetInspectString().Contains("/20") || bank1.GetInspectString().Contains("20"), "inspect shows the capacity: " + bank1.GetInspectString().Replace("\n", " | "));
            var pw = bank1.TryGetComp<CompPowerTrader>();
            t.Check(pw != null && pw.PowerOn, "the bank powers itself (no \"needs power\")");
            var pack0 = bankC.ContainedGenepacks.FirstOrDefault();
            t.Check(pack0 != null && !pack0.Deteriorating, "a pack in the bank does not deteriorate");

            // 9. archite waiver -----------------------------------------------------------------------------------------------
            var bank3 = Keep(Spawn(map, m.banks[2], null, r.Min + new IntVec3(7, 0, 3), Rot4.North));
            yield return 10;
            var arch = DefDatabase<GeneDef>.GetNamedSilentFail("Deathless");
            var archPack = (Genepack)ThingMaker.MakeThing(ThingDefOf.Genepack); archPack.Initialize(new List<GeneDef> { arch });
            bank3.TryGetComp<CompGenepackContainer>().innerContainer.TryAdd(archPack);
            t.Check(asm.ConnectedFacilities.Contains(bank3), "the assembler also links Mk. III");
            int cpx3 = asm.MaxComplexity();
            t.Check(cpx3 >= 6 + 999, "assembler max complexity with Mk. III: " + cpx3 + " (6 + 25 + 999)");
            asm.Start(new List<Genepack> { archPack }, 3, "dndmtest", null);
            t.Check(asm.ArchitesRequiredNow == 0, "Mk. III linked: archite capsules required now = " + asm.ArchitesRequiredNow + " (3 without the waiver)");
            g.Set("dndm.genesBankWaiveArchite", false); Apply();
            t.Check(asm.ArchitesRequiredNow == 3, "waiver switched off: " + asm.ArchitesRequiredNow + " capsules required");
            g.Set("dndm.genesBankWaiveArchite", true); Apply();
            t.Check(Patched(typeof(Dialog_CreateXenogerm), "ColonyHasEnoughArchites"), "the xenogerm dialog's archite check is patched");
            bank3.TryGetComp<CompGenepackContainer>().innerContainer.Remove(archPack);
            Gone(bank3);
            yield return 10;
            t.Check(asm.ArchitesRequiredNow == 3, "Mk. III removed: vanilla again (" + asm.ArchitesRequiredNow + " required)");
            Gone(archPack);
            Call(asm, "Reset");

            // 10. bank tier change keeps the packs ------------------------------------------------------------------------------
            for (int i = 0; i < 9; i++) { var pk = (Genepack)ThingMaker.MakeThing(ThingDefOf.Genepack); pk.Initialize(new List<GeneDef> { devils[i] }); bankC.innerContainer.TryAdd(pk); }
            var ids = bankC.ContainedGenepacks.Select(x => x.thingIDNumber).OrderBy(x => x).ToList();
            int floorBefore = map.listerThings.ThingsOfDef(ThingDefOf.Genepack).Count;
            var bankUp = KitTiers.Swap(bank1, KitTiers.SiblingAt(bank1.def, 3));
            made.Remove(bank1); Keep(bankUp);
            var upC = bankUp?.TryGetComp<CompGenepackContainer>();
            var idsUp = upC?.ContainedGenepacks.Select(x => x.thingIDNumber).OrderBy(x => x).ToList() ?? new List<int>();
            t.Check(bankUp != null && bankUp.def == m.banks[2] && ids.Count == 10 && idsUp.SequenceEqual(ids), "bank Mk. I with 10 packs → Mk. III: the same 10 packs inside (" + idsUp.Count + ")");
            t.Check(map.listerThings.ThingsOfDef(ThingDefOf.Genepack).Count == floorBefore, "none on the floor, none destroyed");

            // solar flare: the self-powered bank in a grid ---------------------------------------------------------------------
            var bankGrid = upC != null ? bankUp : null;
            var cond = GameConditionMaker.MakeConditionPermanent(DefDatabase<GameConditionDef>.GetNamed("SolarFlare"));
            map.gameConditionManager.RegisterCondition(cond);
            var conduit = Keep(Put(map, ThingDefOf.PowerConduit, bankUp.Position + new IntVec3(0, 0, -1)));
            var lamp = Keep(Put(map, ThingDef.Named("StandingLamp"), bankUp.Position + new IntVec3(1, 0, -1)));
            yield return 2;
            int flips = 0; bool last = bankGrid.TryGetComp<CompPowerTrader>().PowerOn;
            for (int i = 0; i < 30; i++)
            {
                yield return 20;
                bool now = bankGrid.TryGetComp<CompPowerTrader>().PowerOn;
                if (now != last) flips++;
                last = now;
            }
            t.Check(map.gameConditionManager.ElectricityDisabled(map), "solar flare active (electricity disabled)");
            t.Check(flips == 0 && last, "self-powered bank in a grid during a solar flare: power state never flips (" + flips + " changes in 600 ticks), stays on");
            cond.End();
            Gone(conduit); Gone(lamp);

            // 11. implanter ----------------------------------------------------------------------------------------------------
            var impl = Keep(Spawn(map, m.implanter, null, r.Min + new IntVec3(9, 0, 1), Rot4.North));
            var col = Keep(Colonist(map, impl.Position)) as Pawn;
            var germ = (Xenogerm)ThingMaker.MakeThing(ThingDefOf.Xenogerm);
            var gp = (Genepack)ThingMaker.MakeThing(ThingDefOf.Genepack); gp.Initialize(new List<GeneDef> { DefDatabase<GeneDef>.GetNamed("DNDM_Gene_Beauty_MkI") });
            germ.Initialize(new List<Genepack> { gp }, "dndm test germ", null);
            GenPlace.TryPlaceThing(germ, impl.Position + new IntVec3(0, 0, 2), map, ThingPlaceMode.Near);
            Call(impl, "Implant", col, germ);
            bool hasGene = col.genes.Xenogenes.Any(x => x.def.defName == "DNDM_Gene_Beauty_MkI");
            bool coma = col.health.hediffSet.HasHediff(HediffDefOf.XenogerminationComa) || col.health.hediffSet.HasHediff(HediffDefOf.XenogermReplicating);
            t.Check(hasGene && !coma && germ.Destroyed, "implanter: xenogene at once, no coma, no regrowing, xenogerm gone (gene " + hasGene + ", coma " + coma + ", germ gone " + germ.Destroyed + ")");
            var slave = Keep(Colonist(map, impl.Position)) as Pawn;
            slave.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Slave);
            var prisoner = Keep(Colonist(map, impl.Position, faction: Find.FactionManager.RandomEnemyFaction())) as Pawn;
            prisoner?.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            var recv = AccessTools.Method(typeof(Building_DNDMImplanter), "Receiver");
            t.Check((bool)recv.Invoke(null, new object[] { slave }) && (prisoner == null || (bool)recv.Invoke(null, new object[] { prisoner })), "slaves and prisoners are offered as receivers");
            col.health.AddHediff(HediffDefOf.XenogerminationComa);
            var w = new Wait();
            foreach (var y in w.Until(() => !col.health.hediffSet.HasHediff(HediffDefOf.XenogerminationComa), 600)) yield return y;
            t.Check(w.Ok, "the implanter aura ends a vanilla xenogermination coma in range (" + w.Ticks + " ticks)");

            // 16/17. genes on a colonist ----------------------------------------------------------------------------------------
            var gc = Keep(Colonist(map, r.CenterCell)) as Pawn;
            float work0 = gc.GetStatValue(StatDefOf.WorkSpeedGlobal);
            foreach (var n in new[] { "DNDM_Gene_Work_MkIII", "DNDM_Gene_Hunger_MkII", "DNDM_Gene_Mood_MkI", "DNDM_Gene_Fast", "DNDM_Gene_Insomnia", "DNDM_Gene_Immortal" })
                gc.genes.AddGene(DefDatabase<GeneDef>.GetNamed(n), xenogene: true);
            gc.needs.AddOrRemoveNeedsAsAppropriate();
            yield return 260;
            float work1 = gc.GetStatValue(StatDefOf.WorkSpeedGlobal);
            t.Check(work1 >= work0 * 99f, "Work Mk. III: x100 work speed (" + work0.ToString("0.##") + " → " + work1.ToString("0.##") + ")");
            var stomach = gc.health.hediffSet.GetFirstHediffOfDef(m.hungerHediff);
            t.Check(stomach != null && Mathf.Approximately(stomach.CurStage?.hungerRateFactor ?? 0f, 0.5f) && stomach.LabelInBrackets == "Mk. II", "Hunger Mk. II: hediff \"" + stomach?.LabelCap.ToString() + "\" x" + stomach?.CurStage?.hungerRateFactor);
            var grin = DefDatabase<ThoughtDef>.GetNamedSilentFail("DNDM_Genes_DevilsGrin");
            var grinState = grin?.Worker?.CurrentState(gc);
            t.Check(grinState.HasValue && grinState.Value.Active && Mathf.Approximately(grin.stages[grinState.Value.StageIndex].baseMoodEffect, 10f), "Mood Mk. I: +10 mood thought");
            t.Check(gc.needs.food == null && gc.needs.rest == null, "Fast + Insomnia: no food and no rest need");
            var heart = gc.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Heart);
            if (heart != null) gc.health.AddHediff(HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, gc, heart));
            yield return 30;
            t.Check(!gc.Dead, "Immortal: survives a destroyed heart");
            var hungerGene = gc.genes.GenesListForReading.First(x => x.def.defName == "DNDM_Gene_Hunger_MkII");
            gc.genes.RemoveGene(hungerGene);
            w = new Wait();
            foreach (var y in w.Until(() => gc.health.hediffSet.GetFirstHediffOfDef(m.hungerHediff) == null, 600)) yield return y;
            t.Check(w.Ok, "removing the hunger gene removes the hediff (" + w.Ticks + " ticks)");
            var ex = Keep(Colonist(map, r.CenterCell)) as Pawn;
            ex.genes.AddGene(DefDatabase<GeneDef>.GetNamed("DNDM_Gene_Work_MkI"), true);
            ex.genes.AddGene(DefDatabase<GeneDef>.GetNamed("DNDM_Gene_Work_MkIII"), true);
            int active = ex.genes.GenesListForReading.Count(x => x.def.defName.StartsWith("DNDM_Gene_Work_") && x.Active);
            t.Check(active == 1, "Work Mk. I + Mk. III: only one active (" + active + ")");

            // 12. growth vat ------------------------------------------------------------------------------------------------------
            var vat = Keep(Spawn(map, m.vat, null, r.Min + new IntVec3(1, 0, 5), Rot4.North)) as Building_DNDMGrowthVat;
            var child = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true,
                developmentalStages: DevelopmentalStage.Child, fixedBiologicalAge: 5f, fixedChronologicalAge: 5f, allowAddictions: false));
            GenSpawn.Spawn(child, vat.InteractionCell, map); Keep(child);
            vat.SelectedPawn = child;
            vat.TryAcceptPawn(child);
            t.Check(vat.innerContainer.Contains(child) && vat.Working, "a 5-year-old child is in the vat (Mk. " + vat.speedTier + ")");
            float age0 = child.ageTracker.AgeBiologicalYearsFloat;
            var learn = child.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.VatLearning);
            float sev0 = learn?.Severity ?? 0f;
            int xp0 = (int)child.skills.skills.Sum(s => s.XpTotalEarned);
            yield return 2500;
            float days = (child.ageTracker.AgeBiologicalYearsFloat - age0) * GenDate.DaysPerYear;
            float perDay = days * 60000f / 2500f;
            t.Check(perDay > 150f && perDay < 260f, "Mk. II: ~200 days of age per day (" + perDay.ToString("0") + "; vanilla 20)");
            learn = child.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.VatLearning);
            float learnPerDay = ((learn?.Severity ?? 0f) - sev0) * 60000f / 2500f;
            int lessons = (int)((child.skills.skills.Sum(s => s.XpTotalEarned) - xp0) / 8000f);
            t.Note("vat learning: severity +" + learnPerDay.ToString("0.00") + "/day, lessons in 2500 ticks: " + lessons);
            t.Check(learnPerDay + lessons * 60000f / 2500f > 2.5f, "vat learning keeps up with the speed (~3.3 severity per day at x10; vanilla 0.33)");
            vat.speedTier = 3;
            yield return 10;
            t.Check(vat.innerContainer.Contains(child), "changing the speed with the child inside keeps it inside");
            t.Check(!child.health.hediffSet.HasHediff(HediffDefOf.BioStarvation), "no power, no food: no biostarvation");
            vat.speedTier = 2;
            child.ageTracker.AgeBiologicalTicks = (long)(17.995f * GenDate.TicksPerYear);
            w = new Wait();
            foreach (var y in w.Until(() => !vat.innerContainer.Contains(child), 1500)) yield return y;
            t.Check(w.Ok && child.Spawned && child.ageTracker.AgeBiologicalYearsFloat < 18.5f, "the child is ejected at 18 (" + child.ageTracker.AgeBiologicalYearsFloat.ToString("0.00") + ")");
            var emb = (HumanEmbryo)ThingMaker.MakeThing(ThingDefOf.HumanEmbryo);
            GenSpawn.Spawn(emb, vat.InteractionCell, map);
            emb.Notify_DebugSpawned();
            emb.DeSpawn();
            vat.SelectEmbryo(emb);
            vat.innerContainer.TryAdd(emb);
            vat.speedTier = 3;
            int births0 = map.mapPawns.AllPawnsSpawned.Count(x => x.RaceProps.Humanlike && x.DevelopmentalStage.Baby());
            w = new Wait();
            foreach (var y in w.Until(() => vat.selectedEmbryo == null, 9000)) yield return y;
            int births1 = map.mapPawns.AllPawnsSpawned.Count(x => x.RaceProps.Humanlike && x.DevelopmentalStage.Baby());
            if (!w.Ok) t.Note("embryo: in vat " + vat.innerContainer.Contains(emb) + ", working " + vat.Working + ", power " + vat.PowerOn + ", ticks left " + vat.EmbryoGestationTicksRemaining + ", selected " + (vat.selectedEmbryo != null) + ", genes " + (emb.GeneSet != null));
            t.Check(w.Ok && w.Ticks < 7000, "an embryo at Mk. III is born after ~5,400 ticks (" + w.Ticks + ", babies " + births0 + " → " + births1 + ")");
            foreach (var b in map.mapPawns.AllPawnsSpawned.Where(x => x.RaceProps.Humanlike && x.DevelopmentalStage.Baby() && x.Position.InHorDistOf(vat.Position, 5f)).ToList()) Gone(b);

            // 13. band node + 15. recharger + 14. gestator -----------------------------------------------------------------------
            var mech = Keep(Colonist(map, r.CenterCell)) as Pawn;
            mech.health.AddHediff(HediffDefOf.MechlinkImplant, mech.health.hediffSet.GetBrain());
            PawnComponentsUtility.AddAndRemoveDynamicComponents(mech);
            t.Check(MechanitorUtility.IsMechanitor(mech), "a test mechanitor");
            int bw0 = mech.mechanitor.TotalBandwidth;
            var band1 = Keep(Spawn(map, m.bands[0], null, r.Min + new IntVec3(9, 0, 5), Rot4.North));
            yield return 320;
            var bh = mech.health.hediffSet.GetFirstHediffOfDef(m.bandHediff) as Hediff_DNDMBand;
            t.Check(bh != null && bh.Bonus == 20 && mech.mechanitor.TotalBandwidth == bw0 + 20, "Band Node Mk. I: \"" + bh?.LabelCap.ToString() + "\", bandwidth " + bw0 + " → " + mech.mechanitor.TotalBandwidth);
            var band2 = Keep(Spawn(map, m.bands[1], null, r.Min + new IntVec3(9, 0, 3), Rot4.North));
            yield return 70;
            t.Check(bh != null && bh.Bonus == 120, "adding Mk. II: +120 (" + bh?.Bonus + ")");
            var far = CellFinder.RandomClosewalkCellNear(new IntVec3(map.Size.x - 5, 0, map.Size.z - 5), map, 5);
            t.Check(mech.mechanitor.CanCommandTo(new LocalTargetInfo(far)), "mechs can be commanded across the whole map");
            var gest = Keep(Spawn(map, m.gestator, null, r.Min + new IntVec3(1, 0, 3), Rot4.North));
            var lifter = DefDatabase<ThingDef>.GetNamedSilentFail("Mech_Lifter");
            int mechs0 = map.mapPawns.SpawnedColonyMechs.Count;
            Call(gest, "Make", mech, lifter);
            var newMech = map.mapPawns.SpawnedColonyMechs.FirstOrDefault(x => x.def == lifter && x.GetOverseer() == mech);
            if (newMech != null) Keep(newMech);
            t.Check(newMech != null, "Gestator: a Lifter appears bound to the mechanitor (" + mechs0 + " → " + map.mapPawns.SpawnedColonyMechs.Count + ")");
            var centurion = DefDatabase<ThingDef>.GetNamedSilentFail("Mech_Centurion");
            Call(gest, "ChooseMech", mech);
            var pick = Find.WindowStack.Windows.OfType<Dialog_DNDMPick>().LastOrDefault();
            var all = pick == null ? null : Field<List<Dialog_DNDMPick.Option>>(pick, "all");
            t.Check(all != null && all.Any(o => o.label == centurion?.LabelCap.ToString()), "ultra-heavies (Centurion) are offered with gestatorAnyResearch (" + all?.Count + " mechs listed)");
            pick?.Close(false);
            Gone(band2); Gone(band1);
            yield return 70;
            t.Check(mech.health.hediffSet.GetFirstHediffOfDef(m.bandHediff) == null, "both nodes gone: the band hediff is removed");
            int maxCost = Mathf.RoundToInt(centurion.GetStatValueAbstract(StatDefOf.BandwidthCost));
            for (int i = 0; i < 20 && mech.mechanitor.TotalBandwidth - mech.mechanitor.UsedBandwidth >= maxCost; i++) Call(gest, "Make", mech, lifter);
            foreach (var x in map.mapPawns.SpawnedColonyMechs.Where(x => x.GetOverseer() == mech)) if (!made.Contains(x)) Keep(x);
            int before = map.mapPawns.SpawnedColonyMechs.Count(x => x.GetOverseer() == mech);
            t.Note("bandwidth " + mech.mechanitor.UsedBandwidth + "/" + mech.mechanitor.TotalBandwidth + ", Centurion costs " + maxCost);
            Call(gest, "Make", mech, centurion);
            t.Check(map.mapPawns.SpawnedColonyMechs.Count(x => x.GetOverseer() == mech) == before, "a mech beyond free bandwidth (Centurion) is refused");
            if (newMech != null)
            {
                newMech.jobs?.StopAll();
                if (newMech.drafter != null) newMech.drafter.Drafted = true;   // stays where it is
                var near = Keep(Spawn(map, m.rechargers[0], null, CellFinder.StandableCellNear(newMech.Position + new IntVec3(2, 0, 0), map, 3f), Rot4.North));
                newMech.needs.energy.CurLevel = newMech.needs.energy.MaxLevel * 0.2f;
                int waste0 = map.listerThings.ThingsOfDef(ThingDefOf.Wastepack).Count;
                yield return 260;
                t.Note("recharger at " + near.Position + " (" + near.def.tickerType + "), mech " + newMech.LabelShort + " at " + newMech.Position + " dist " + newMech.Position.DistanceTo(near.Position).ToString("0.0") + ", colony mech " + newMech.IsColonyMech + ", spawned " + newMech.Spawned + ", energy " + newMech.needs.energy.CurLevelPercentage.ToStringPercent() + ", area works " + DNDMAreas.Works("Genes/Recharger"));
                t.Check(newMech.needs.energy.CurLevelPercentage >= 0.97f, "Recharger Mk. I keeps a mech in 8 cells at 100 % energy");
                t.Check(map.listerThings.ThingsOfDef(ThingDefOf.Wastepack).Count == waste0, "no wastepacks");
                Gone(near);
                newMech.jobs?.StopAll();
                var farCell = CellFinder.RandomClosewalkCellNear((r.Max + new IntVec3(15, 0, 15)).ClampInsideMap(map), map, 5);
                newMech.Position = farCell; newMech.Notify_Teleported();
                Keep(Spawn(map, m.rechargers[2], null, r.Max, Rot4.North));
                newMech.needs.energy.CurLevel = newMech.needs.energy.MaxLevel * 0.2f;
                yield return 260;
                t.Check(newMech.needs.energy.CurLevelPercentage >= 0.97f, "Recharger Mk. III covers the whole map");

                // 19. family off: standing buildings keep working; offStopsStanding: they stop
                g.Set("dndm.genesOnRecharger", false); g.Set("dndm.genesOnGeneBank", false); g.Set("dndm.genesOnBandNode", false); Apply();
                t.Check(!DNDMAreas.On("Genes/Recharger") && EntryOf(m.rechargers[0])?.Visible != true, "family Recharger off: hidden in the Devil's tab");
                newMech.needs.energy.CurLevel = newMech.needs.energy.MaxLevel * 0.2f;
                yield return 260;
                t.Check(newMech.needs.energy.CurLevelPercentage >= 0.97f, "family off: the standing recharger still charges");
                t.Check(upC.innerContainer.Count == 10 && !upC.ContainedGenepacks.First().Deteriorating, "family off: the bank still stores");
                g.Set("dndm.offStopsStanding", true); Apply();
                newMech.needs.energy.CurLevel = newMech.needs.energy.MaxLevel * 0.2f;
                yield return 260;
                t.Check(newMech.needs.energy.CurLevel < newMech.needs.energy.MaxLevel * 0.5f, "with \"switched-off areas also stop\": the recharger stops");
                var gz = Gizmo(gest, "DNDM_Genes_MakeMech".Translate());
                g.Set("dndm.genesOnGestator", false); Apply();
                gz = Gizmo(gest, "DNDM_Genes_MakeMech".Translate());
                t.Check(gz != null && gz.Disabled && gz.disabledReason == "DNDM_AreaOffStopped".Translate().ToString(), "a stopped Gestator's gizmo is disabled with the reason");
                g.Set("dndm.offStopsStanding", false); g.Set("dndm.genesOnRecharger", true); g.Set("dndm.genesOnGeneBank", true); g.Set("dndm.genesOnBandNode", true); g.Set("dndm.genesOnGestator", true); Apply();
            }

            // 18. NPC guard ------------------------------------------------------------------------------------------------------------
            var db = Current.Game.customXenotypeDatabase;
            var cx = new CustomXenotype { name = "DNDM test xenotype", inheritable = false, genes = new List<GeneDef> { DefDatabase<GeneDef>.GetNamed("DNDM_Gene_Work_MkIII") } };
            db.customXenotypes.Add(cx);
            int leaked = 0, made2 = 0;
            try
            {
                for (int i = 0; i < 200; i++)
                {
                    var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, null, forceGenerateNewPawn: true, developmentalStages: DevelopmentalStage.Adult));
                    made2++;
                    if (p.genes != null && p.genes.GenesListForReading.Any(x => GenesModule.IsDevilsGene(x.def))) leaked++;
                    p.Destroy();
                }
                t.Check(leaked == 0, "200 factionless pawns with a custom xenotype holding a Devil's gene in the game: " + leaked + " carry a Devil's gene");
                g.Set("dndm.genesNpcGenes", true); Apply();
                int allowed = 0;
                for (int i = 0; i < 200; i++)
                {
                    var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, null, forceGenerateNewPawn: true, developmentalStages: DevelopmentalStage.Adult));
                    if (p.genes != null && p.genes.GenesListForReading.Any(x => GenesModule.IsDevilsGene(x.def))) allowed++;
                    p.Destroy();
                }
                t.Check(allowed > 0, "with npcGenes on, some do (" + allowed + " of 200) — proves the guard is what keeps them out");
                g.Set("dndm.genesNpcGenes", false); Apply();
            }
            finally { db.customXenotypes.Remove(cx); }
            // traders, raids: no Devil's gene in genepacks, no Devil's thing in stock
            int badPacks = 0, badStock = 0;
            for (int i = 0; i < 50; i++)
            {
                var set = GeneUtility.GenerateGeneSet(null);
                if (set.GenesListForReading.Any(GenesModule.IsDevilsGene)) badPacks++;
            }
            foreach (var tk in DefDatabase<TraderKindDef>.AllDefsListForReading.Take(25))
            {
                var parms = new ThingSetMakerParams { traderDef = tk, tile = map.Tile, makingFaction = Find.FactionManager.RandomNonHostileFaction() };
                List<Thing> stock = null;
                try { stock = ThingSetMakerDefOf.TraderStock.root.Generate(parms); } catch { }
                if (stock == null) continue;
                foreach (var s in stock)
                {
                    var inner = s.GetInnerIfMinified();
                    if (inner.def.GetModExtension<DNDMDefExtension>() != null || (s is Genepack gpk && gpk.GeneSet.GenesListForReading.Any(GenesModule.IsDevilsGene))) badStock++;
                    if (!s.Destroyed) s.Destroy();
                }
            }
            t.Check(badPacks == 0 && badStock == 0, "50 random gene sets and the stock of 25 trader kinds: no Devil's gene or building (" + badPacks + "/" + badStock + ")");
        }
    }
}
#endif
