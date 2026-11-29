#if JB_TESTS
// dndm.angelgenes: area AngelGenes (Biotech, Angel's side): Mutation Chamber, Smog Stack, Bandwidth Leech, each with its real effect.
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.angelgenes <label>
using System;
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
    sealed class AngelGenesSuite : KitTestSuite
    {
        public override string Name => "dndm.angelgenes";
        public override int MaxTicks => 6000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef G(string fam, int tier) => T("DNDM_AngelGenes_" + fam + "_Mk" + KitTiers.Roman(tier));

        public override IEnumerable<int> Run(TestContext t)
        {
            if (!ModsConfig.BiotechActive) { t.Check(AngelGenesModule.Instance == null || !AngelGenesModule.Instance.Available, "without Biotech the area is absent"); yield break; }
            var g = new SettingsGuard();
            HashSet<IntVec3> polluted = null;
            try { foreach (var y in Body(t, g, s => polluted = s)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                if (polluted != null)
                    foreach (var c in t.Map.AllCells) if (c.IsPolluted(t.Map) && !polluted.Contains(c)) t.Map.pollutionGrid.SetPolluted(c, false, true);
                AngelDlcbTiers.Clear();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g, Action<HashSet<IntVec3>> rememberPollution)
        {
            var m = AngelGenesModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "AngelGenes module registered with Biotech");
            if (m == null) yield break;
            foreach (var f in AngelGenesModule.Families)
                for (int tier = 1; tier <= 3; tier++)
                {
                    var d = G(f, tier);
                    t.Check(d != null && d.designationCategory?.defName == "DNDM_Angels" && d.tradeability == Tradeability.None && d.GetModExtension<DNDMDefExtension>()?.tier == tier,
                        f + " Mk. " + tier + ": in the Angel's tab, never traded, tier " + tier);
                }
            if (!Field(map, 16, 10, out var r)) { t.Check(false, "a free 16x10 field"); yield break; }
            Clear(map, r);

            // ---------------- Mutation Chamber --------------------------------------------------------------------------------------
            var pool = AngelGenesMutation.Pool;
            t.Check(pool.Count >= 20 && pool.All(x => x.biostatMet > 0 && x.biostatArc == 0 && x.chemical == null), "gene pool: " + pool.Count + " bad genes, all with a metabolism bonus, no archites, no chemical dependency");
            t.Check(!pool.Any(x => x.defName == "Instability_Major") && pool.Any(x => x.defName == "Delicate") && pool.Any(x => x.defName == "Immunity_Weak"),
                "no cancer gene (major cell instability), Delicate and Weak immunity are in");
            var ch2 = Keep(Put(map, G("Mutation", 2), r.Min + new IntVec3(1, 0, 1)));
            var comp = ch2.TryGetComp<CompDNDMAngelMutation>();
            var p = Colonist(map, r.Min + new IntVec3(4, 0, 4));
            Keep(p);
            int endo = p.genes.Endogenes.Count, xeno = p.genes.Xenogenes.Count, all = p.genes.GenesListForReading.Count;
            var cmd = comp?.CompGetGizmosExtra().OfType<Command_Action>().FirstOrDefault();
            t.Check(cmd != null && !cmd.Disabled && cmd.defaultLabel == "DNDM_AngelGenes_Mutate".Translate().ToString(), "Mk. II chamber has the \"" + cmd?.defaultLabel + "\" gizmo");
            var added = comp.MutateNow(p);
            t.Check(added.Count == 2 && p.genes.Xenogenes.Count == xeno + 2 && p.genes.Endogenes.Count == endo && p.genes.GenesListForReading.Count == all + 2,
                "Mk. II: 2 bad genes added as xenogenes (" + string.Join(", ", added.Select(x => x.defName)) + "), no gene removed (endogenes " + endo + " → " + p.genes.Endogenes.Count + ")");
            t.Check(added.All(x => x.biostatMet > 0 && p.genes.HasXenogene(x)), "every added gene is a downside and sits in the xenogenes");
            var mem = p.needs?.mood?.thoughts?.memories?.GetFirstMemoryOfDef(m.MutatedThought);
            t.Check(mem != null && mem.CurStageIndex == 1 && mem.MoodOffset() < -7f, "memory \"" + mem?.LabelCap + "\" stage 2 (" + mem?.MoodOffset() + " mood)");
            var ch3 = Keep(Put(map, G("Mutation", 3), r.Min + new IntVec3(1, 0, 5)));
            int x2 = p.genes.Xenogenes.Count;
            var added3 = ch3.TryGetComp<CompDNDMAngelMutation>().MutateNow(p);
            t.Check(added3.Count == 4 && p.genes.Xenogenes.Count == x2 + 4, "Mk. III: 4 more (" + string.Join(", ", added3.Select(x => x.defName)) + ")");
            // switch-off rule: area off + "also stop what stands" → the chamber does nothing
            g.Section("angelgenes", false); g.Set("dndm.offStopsStanding", true); Apply();
            int x3 = p.genes.Xenogenes.Count;
            var none = comp.MutateNow(p);
            var cmdOff = comp.CompGetGizmosExtra().OfType<Command_Action>().FirstOrDefault();
            t.Check(none.Count == 0 && p.genes.Xenogenes.Count == x3 && cmdOff != null && cmdOff.Disabled, "area off and stopped: no gene, gizmo disabled");
            g.Section("angelgenes", true); g.Set("dndm.offStopsStanding", false); Apply();
            // the off switch on the chamber: no gene, gizmo disabled; switched on again the gizmo works
            t.Check(Flick(ch2, false), "the chamber has an off switch");
            int x4 = p.genes.Xenogenes.Count;
            var noneOff = comp.MutateNow(p);
            var cmdFl = comp.CompGetGizmosExtra().OfType<Command_Action>().FirstOrDefault();
            t.Check(noneOff.Count == 0 && p.genes.Xenogenes.Count == x4 && cmdFl != null && cmdFl.Disabled && cmdFl.disabledReason == "DNDM_AngelSwitchedOff".Translate().ToString(),
                "switched off: no gene, gizmo disabled (\"" + cmdFl?.disabledReason + "\")");
            Flick(ch2, true);
            var cmdOn = comp.CompGetGizmosExtra().OfType<Command_Action>().FirstOrDefault();
            t.Check(cmdOn != null && !cmdOn.Disabled, "switched on again: the gizmo works");
            Gone(p);

            // ---------------- Smog Stack ----------------------------------------------------------------------------------------------
            var before = new HashSet<IntVec3>(map.AllCells.Where(c => c.IsPolluted(map)));
            rememberPollution(before);
            var smog = Keep(Put(map, G("Smog", 1), r.Min + new IntVec3(9, 0, 4)));
            var sc = smog.TryGetComp<CompDNDMAngelSmog>();
            t.Check(sc != null && Mathf.Abs(sc.PerDay - 3f) < 0.01f, "Smog Stack Mk. I: 3 cells a day by default (" + sc?.PerDay + ")");
            g.Set("dndm.angelgenesSmogCellsPerDay1", 4800f); Apply();   // 20 cells a rare tick, so the test needs no day
            int tot0 = map.pollutionGrid.TotalPollution;
            yield return 600;
            int tot1 = map.pollutionGrid.TotalPollution;
            var near = GenRadial.RadialCellsAround(smog.Position, 3f, true).Count(c => c.IsPolluted(map) && !before.Contains(c));
            t.Check(tot1 - tot0 >= 40 && near >= 10, "polluted cells " + tot0 + " → " + tot1 + " in 600 ticks at 4,800 a day (" + near + " new ones within 3 cells of the stack)");
            t.Check(Flick(smog, false), "the stack has an off switch");
            int totOff = map.pollutionGrid.TotalPollution;
            yield return 600;
            t.Check(map.pollutionGrid.TotalPollution == totOff, "switched off: no more pollution in 600 ticks (" + totOff + " → " + map.pollutionGrid.TotalPollution + ")");
            Flick(smog, true);
            yield return 600;
            t.Check(map.pollutionGrid.TotalPollution - totOff >= 40, "switched on again: it pollutes again (" + totOff + " → " + map.pollutionGrid.TotalPollution + ")");
            Gone(smog);
            int tot2 = map.pollutionGrid.TotalPollution;
            yield return 300;
            t.Check(map.pollutionGrid.TotalPollution == tot2, "stack gone: no more pollution (" + tot2 + " → " + map.pollutionGrid.TotalPollution + ")");

            // ---------------- Bandwidth Leech -----------------------------------------------------------------------------------------
            var mech = Colonist(map, r.Min + new IntVec3(12, 0, 2));
            Keep(mech);
            mech.health.AddHediff(HediffDefOf.MechlinkImplant, mech.health.hediffSet.GetBrain());
            t.Check(MechanitorUtility.IsMechanitor(mech), "a test mechanitor");
            AngelDlcbTiers.Clear();
            float bw0 = mech.GetStatValue(StatDefOf.MechBandwidth);
            var lifterKind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mech_Lifter");
            Pawn lifter = null;
            if (lifterKind != null)
            {
                lifter = PawnGenerator.GeneratePawn(new PawnGenerationRequest(lifterKind, Faction.OfPlayer, forceGenerateNewPawn: true));
                GenSpawn.Spawn(lifter, CellFinder.StandableCellNear(r.Min + new IntVec3(13, 0, 6), map, 4f), map);
                Keep(lifter);
            }
            float ws0 = lifter?.GetStatValue(StatDefOf.WorkSpeedGlobal) ?? 0f;
            var l1 = Keep(Put(map, G("Leech", 1), r.Min + new IntVec3(14, 0, 1)));
            AngelDlcbTiers.Clear();
            float bw1 = mech.GetStatValue(StatDefOf.MechBandwidth);
            float ws1 = lifter?.GetStatValue(StatDefOf.WorkSpeedGlobal) ?? 0f;
            t.Check(Mathf.Abs(bw1 - (bw0 - 2f)) < 0.01f, "Leech Mk. I: bandwidth " + bw0 + " → " + bw1 + " (-2)");
            t.Check(lifter == null || Mathf.Abs(ws1 - ws0 * 0.8f) < 0.01f, "Leech Mk. I: colony mech work speed " + ws0 + " → " + ws1 + " (x0.8)");
            var l3 = Keep(Put(map, G("Leech", 3), r.Min + new IntVec3(14, 0, 3)));
            AngelDlcbTiers.Clear();
            float bw3 = mech.GetStatValue(StatDefOf.MechBandwidth);
            t.Check(Mathf.Abs(bw3 - Mathf.Max(0f, bw0 - 10f)) < 0.01f, "Mk. III beside it: the strongest counts, bandwidth " + bw3 + " (-10, not below 0)");
            // the off switch: the flick alone refreshes the cached tier (no Clear here)
            t.Check(Flick(l3, false), "the leech has an off switch");
            float bwF3 = mech.GetStatValue(StatDefOf.MechBandwidth);
            Flick(l1, false);
            float bwF0 = mech.GetStatValue(StatDefOf.MechBandwidth);
            float wsF0 = lifter?.GetStatValue(StatDefOf.WorkSpeedGlobal) ?? 0f;
            t.Check(Mathf.Abs(bwF3 - (bw0 - 2f)) < 0.01f && Mathf.Abs(bwF0 - bw0) < 0.01f && (lifter == null || Mathf.Abs(wsF0 - ws0) < 0.01f),
                "Mk. III switched off: Mk. I counts (" + bwF3 + "); both off: bandwidth " + bwF0 + " and mech work speed back");
            Flick(l1, true); Flick(l3, true);
            t.Check(Mathf.Abs(mech.GetStatValue(StatDefOf.MechBandwidth) - Mathf.Max(0f, bw0 - 10f)) < 0.01f, "both on again: Mk. III counts again");
            if (lifter != null)
            {
                mech.relations.AddDirectRelation(PawnRelationDefOf.Overseer, lifter);
                int used = mech.mechanitor.UsedBandwidth;
                float bwU = mech.GetStatValue(StatDefOf.MechBandwidth);
                t.Check(used > 0 && Mathf.Abs(bwU - Mathf.Min(bw0, used)) < 0.01f, "only spare bandwidth: with a controlled lifter (" + used + " used) the bandwidth stays at " + bwU);
                g.Set("dndm.angelgenesLeechKeepUsed", false); Apply();
                float bwAll = mech.GetStatValue(StatDefOf.MechBandwidth);
                t.Check(Mathf.Abs(bwAll - Mathf.Max(0f, bw0 - 10f)) < 0.01f, "\"only spare bandwidth\" off: it takes everything (" + bwAll + ")");
                g.Set("dndm.angelgenesLeechKeepUsed", true); Apply();
                mech.relations.TryRemoveDirectRelation(PawnRelationDefOf.Overseer, lifter);
            }
            string ex = StatDefOf.MechBandwidth.Worker.GetExplanationFull(StatRequest.For(mech), ToStringNumberSense.Absolute, mech.GetStatValue(StatDefOf.MechBandwidth));
            t.Check(ex.Contains("DNDM_AngelGenes_LeechLabel".Translate().ToString()), "the stat explanation names the leech");
            Gone(l1); Gone(l3);
            AngelDlcbTiers.Clear();
            float bwBack = mech.GetStatValue(StatDefOf.MechBandwidth);
            t.Check(Mathf.Abs(bwBack - bw0) < 0.01f && (lifter == null || Mathf.Abs(lifter.GetStatValue(StatDefOf.WorkSpeedGlobal) - ws0) < 0.01f), "leeches gone: bandwidth " + bwBack + " and mech work speed back");
            yield return 1;
        }
    }
}
#endif
