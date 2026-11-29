#if JB_TESTS
// dndm.healing: every Devil's healing source (bed, Healing Station, Healing Floor) cures through JB Framework's shared classifier (2.2).
// Proven on a real colonist: gut worms, muscle parasites, plague and a modded "More Injuries"-style condition go; anesthesia, an addiction,
// a sterilisation and a marked "life support" stand-in stay; the per-source settings (parasites, modded conditions, substances) switch their kind off.
//   JBFramework/tools/jbmod <worktree> test dndm.healing,kit.smoke <label>
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    sealed class HealingSuite : KitTestSuite
    {
        public override string Name => "dndm.healing";
        public override int MaxTicks => 60000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }

        static HediffDef Hd(string n) => DefDatabase<HediffDef>.GetNamedSilentFail(n);

        // stand-in defs of a "More Injuries"-like mod (not registered in the DefDatabase: only used for AddHediff on a live pawn)
        HediffDef modAcute, modBuildup, modNever, modSupport;

        void MakeStandIns(ModContentPack pack)
        {
            HediffDef Fake(string name, Action<HediffDef> setup)
            {
                var d = new HediffDef { defName = name, label = name.ToLowerInvariant(), hediffClass = typeof(HediffWithComps), modContentPack = pack,
                    comps = new List<HediffCompProperties>(), isBad = true, initialSeverity = 0.5f, maxSeverity = 1f };
                setup?.Invoke(d);
                return d;
            }
            // the def marker of the classifier is how a mod (or a stand-in) says what its hediff is
            modAcute = Fake("DNDMTest_Fracture", d => d.modExtensions = new List<DefModExtension> { new KitHealInfo { kind = KitHealKind.Acute } });
            modBuildup = Fake("DNDMTest_ModBuildup", d => d.comps.Add(new HediffCompProperties_SeverityPerDay { severityPerDay = -1f }));
            modNever = Fake("DNDMTest_Never", d => d.modExtensions = new List<DefModExtension> { new KitHealInfo { never = true } });
            modSupport = Fake("MIFB_DNDMTestSupport", d => d.modExtensions = new List<DefModExtension> { new KitHealInfo { never = true } });
        }

        Pawn Patient(Map map, IntVec3 cell, out Dictionary<string, Hediff> hs, ModContentPack pack)
        {
            var p = Colonist(map, cell);
            made.Add(p);
            p.jobs.StopAll();
            // drafted, the patient stays where the test put it: undrafted, a sick colonist walks to any bed an earlier suite left on the
            // map (full run 29.11.2026: two station passes, then out of range with the modded condition half drained)
            if (p.drafter != null) p.drafter.Drafted = true;
            foreach (var h0 in p.health.hediffSet.hediffs.ToList()) if (h0.def.isBad && !(h0 is Hediff_MissingPart)) p.health.RemoveHediff(h0);
            var dict = new Dictionary<string, Hediff>();
            hs = dict;
            BodyPartRecord Part(string defName) => p.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def.defName == defName);
            void Add(string key, HediffDef d, float sev, BodyPartRecord part)
            {
                if (d == null) return;
                var h = HediffMaker.MakeHediff(d, p, part);
                h.Severity = sev;
                p.health.AddHediff(h, part);
                dict[key] = p.health.hediffSet.hediffs.LastOrDefault(x => x.def == d);
            }
            Add("worms", Hd("GutWorms"), 0.001f, Part("Stomach"));
            Add("muscle", Hd("MuscleParasites"), 0.001f, null);
            Add("plague", Hd("Plague"), 0.3f, null);
            Add("fracture", modAcute, 0.5f, null);
            Add("buildup", modBuildup, 0.4f, null);
            Add("cut", Hd("Cut"), 3f, Part("Leg"));
            Add("anesthetic", Hd("Anesthetic"), 0.5f, null);
            Add("addiction", Hd("PsychiteAddiction"), 0.3f, null);
            Add("steril", Hd("Sterilized"), 1f, null);
            Add("never", modNever, 0.5f, null);
            Add("support", modSupport, 0.5f, null);
            return p;
        }

        static bool Has(Pawn p, Hediff h) => h != null && p.health.hediffSet.hediffs.Contains(h);

        string Left(Pawn p, Dictionary<string, Hediff> hs) => string.Join(", ", hs.Where(kv => Has(p, kv.Value)).Select(kv => kv.Key));

        void StayChecks(TestContext t, Pawn p, Dictionary<string, Hediff> hs, string who)
        {
            t.Check(Has(p, hs["anesthetic"]), who + ": anesthesia is untouched");
            t.Check(Has(p, hs["addiction"]), who + ": the addiction is untouched");
            t.Check(Has(p, hs["steril"]), who + ": the sterilisation is untouched");
            t.Check(Has(p, hs["never"]) && Has(p, hs["support"]), who + ": the marked stand-ins ('never cure', life support) are untouched");
        }

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            var g = new SettingsGuard();
            int mark = t.Mark();
            var map = t.Map;
            var pack = LoadedModManager.RunningModsListForReading.FirstOrDefault(m => !m.IsOfficialMod);
            t.Check(pack != null, "a non-official mod pack for the stand-ins (" + pack?.PackageId + ")");
            MakeStandIns(pack);
            try
            {
                if (!Field(map, 30, 20, out var r)) { t.Check(false, "a free 30x20 area"); yield break; }
                Clear(map, r);
                var cell = r.CenterCell;
                var fm = FurnitureModule.Instance;

                // ---------------------------------------------------------------- classifier sanity on the stand-ins
                t.Check(KitHealth.Kind(modAcute) == KitHealKind.Acute && KitHealth.IsModded(modAcute), "the marked stand-in is a modded Acute condition");
                t.Check(KitHealth.Kind(modNever) == KitHealKind.None && KitHealth.Kind(modSupport) == KitHealKind.None, "the 'never' markers win");

                // ---------------------------------------------------------------- 1. the Devil's bed
                {
                    var p = Patient(map, cell, out var hs, pack);
                    t.Check(hs.Count == 11 && hs.Values.All(h => Has(p, h)), "the patient carries all eleven test hediffs (" + hs.Count + ")");
                    // default 24 cures a day: parasites at once, the rest drained (0.1 per 250-tick pass)
                    for (int i = 0; i < 12; i++) FurnBedHealing.Treat(p, fm, 250);
                    t.Check(!Has(p, hs["worms"]), "bed: gut worms are gone (" + Left(p, hs) + ")");
                    t.Check(!Has(p, hs["muscle"]), "bed: muscle parasites are gone");
                    t.Check(!Has(p, hs["plague"]), "bed: the plague is gone");
                    t.Check(!Has(p, hs["fracture"]), "bed: the modded Acute condition is gone");
                    t.Check(!Has(p, hs["cut"]) || hs["cut"].Severity <= 0.01f, "bed: the wound heals (severity " + hs["cut"].Severity.ToString("0.00") + ")");
                    StayChecks(t, p, hs, "bed");
                    t.Check(!p.Dead, "bed: the patient lives");
                    Gone(p); made.Remove(p);
                }
                // each kind has its switch
                {
                    g.Set("dndm.furnitureBedCureParasites", false); g.Set("dndm.furnitureBedCureModded", false); Apply();
                    var p = Patient(map, cell, out var hs, pack);
                    for (int i = 0; i < 12; i++) FurnBedHealing.Treat(p, fm, 250);
                    t.Check(Has(p, hs["worms"]) && Has(p, hs["muscle"]), "bed, parasites off: the worms stay (" + Left(p, hs) + ")");
                    t.Check(Has(p, hs["fracture"]), "bed, modded off: the modded condition stays");
                    t.Check(!Has(p, hs["plague"]), "bed, parasites and modded off: the plague still goes");
                    StayChecks(t, p, hs, "bed (switches off)");
                    Gone(p); made.Remove(p);
                    g.Set("dndm.furnitureBedCureParasites", true); g.Set("dndm.furnitureBedCureModded", true); Apply();
                }
                {
                    // substances: off by default, so a modded *Buildup stays; on, it goes
                    var p = Patient(map, cell, out var hs, pack);
                    t.Check(KitHealth.IsSubstance(modBuildup) || KitHealth.Kind(modBuildup) != KitHealKind.None, "the modded buildup stand-in is classified (" + KitHealth.Kind(modBuildup) + ", substance " + KitHealth.IsSubstance(modBuildup) + ")");
                    bool substance = KitHealth.IsSubstance(modBuildup);
                    for (int i = 0; i < 12; i++) FurnBedHealing.Treat(p, fm, 250);
                    if (substance) t.Check(Has(p, hs["buildup"]), "bed: a drug side effect stays while 'substances' is off");
                    g.Set("dndm.furnitureBedCureSubstances", true); Apply();
                    for (int i = 0; i < 12; i++) FurnBedHealing.Treat(p, fm, 250);
                    t.Check(!Has(p, hs["buildup"]), "bed, substances on: the drug side effect goes");
                    StayChecks(t, p, hs, "bed (substances on)");
                    Gone(p); made.Remove(p);
                    g.Set("dndm.furnitureBedCureSubstances", false); Apply();
                }
                {
                    // slow cure speed: parasites by chance (1 a day -> about 1 in 240 per pass), not at once
                    g.Set("dndm.furnitureBedCurePerDay", 1f); Apply();
                    var p = Patient(map, cell, out var hs, pack);
                    FurnBedHealing.Treat(p, fm, 250);
                    t.Check(Has(p, hs["worms"]) || Has(p, hs["muscle"]), "bed at 1 a day: the parasites do not all vanish in a single pass");
                    g.Set("dndm.furnitureBedCurePerDay", 24f); Apply();
                    for (int i = 0; i < 3; i++) FurnBedHealing.Treat(p, fm, 250);
                    t.Check(!Has(p, hs["worms"]) && !Has(p, hs["muscle"]), "bed back at 24 a day: gone");
                    Gone(p); made.Remove(p);
                }

                // ---------------------------------------------------------------- 2. the Healing Station (real building, real passes)
                {
                    var xm = ExtrasModule.Instance;
                    var def = xm.GetDef(ExtrasModule.Fam.Station, 3);
                    t.Check(def != null, "Healing Station Mk. III exists");
                    if (def != null)
                    {
                        var st = Keep(Put(map, def, cell));
                        var p = Patient(map, cell + new IntVec3(2, 0, 0), out var hs, pack);
                        Dictionary<string, Hediff> hs2 = hs;
                        yield return 1100;   // passes at 250-tick phases: four or five of them
                        t.Check(!Has(p, hs["worms"]) && !Has(p, hs["muscle"]), "station: parasites are gone (" + Left(p, hs) + ")");
                        t.Check(!Has(p, hs["plague"]), "station: the plague is gone");
                        t.Check(!Has(p, hs["fracture"]), "station: the modded Acute condition is gone" + (Has(p, hs["fracture"]) ? " (severity " + hs["fracture"].Severity.ToString("0.00")
                            + ", patient " + (p.Spawned ? "at " + p.Position.DistanceTo(st.Position).ToString("0.0") + " cells, job " + p.CurJobDef?.defName : "not spawned, held by " + p.ParentHolder) + ")" : ""));
                        StayChecks(t, p, hs, "station");
                        Gone(p); made.Remove(p);

                        g.Set("dndm.extrasHealParasites", false); g.Set("dndm.extrasHealModded", false); Apply();
                        var q = Patient(map, cell + new IntVec3(2, 0, 1), out var hq, pack);
                        yield return 1100;
                        t.Check(Has(q, hq["worms"]) && Has(q, hq["muscle"]), "station, parasites off: the worms stay (" + Left(q, hq) + ")");
                        t.Check(Has(q, hq["fracture"]), "station, modded off: the modded condition stays");
                        t.Check(!Has(q, hq["plague"]), "station, those off: the plague still goes");
                        StayChecks(t, q, hq, "station (switches off)");
                        g.Set("dndm.extrasHealDiseases", false); Apply();
                        var q2 = Patient(map, cell + new IntVec3(1, 0, 1), out var hq2, pack);
                        yield return 600;
                        t.Check(Has(q2, hq2["plague"]), "station, diseases off: the plague stays");
                        Gone(q); made.Remove(q); Gone(q2); made.Remove(q2);
                        g.Set("dndm.extrasHealParasites", true); g.Set("dndm.extrasHealModded", true); g.Set("dndm.extrasHealDiseases", true); Apply();
                        Gone(st); made.Remove(st);
                    }
                }

                // ---------------------------------------------------------------- 3. the Healing Floor (its pulse step)
                {
                    var fl = FloorsModule.Instance;
                    var hp = AccessTools.Method(typeof(FloorsPulse), "HealPawn");
                    t.Check(hp != null, "FloorsPulse.HealPawn exists");
                    if (hp != null)
                    {
                        var p = Patient(map, cell, out var hs, pack);
                        for (int i = 0; i < 40; i++) hp.Invoke(null, new object[] { p, 5f, fl });
                        t.Check(!Has(p, hs["worms"]) && !Has(p, hs["muscle"]), "floor: parasites are evicted (" + Left(p, hs) + ")");
                        t.Check(!Has(p, hs["plague"]) && !Has(p, hs["fracture"]), "floor: plague and the modded condition are gone");
                        t.Check(!Has(p, hs["cut"]) || hs["cut"].Severity < 0.01f, "floor: the wound heals");
                        StayChecks(t, p, hs, "floor");
                        Gone(p); made.Remove(p);

                        g.Set("dndm.floorsHealParasites", false); g.Set("dndm.floorsHealModded", false); Apply();
                        var q = Patient(map, cell, out var hq, pack);
                        for (int i = 0; i < 40; i++) hp.Invoke(null, new object[] { q, 5f, fl });
                        t.Check(Has(q, hq["worms"]) && Has(q, hq["fracture"]) && !Has(q, hq["plague"]), "floor, switches off: worms and the modded condition stay, the plague goes (" + Left(q, hq) + ")");
                        StayChecks(t, q, hq, "floor (switches off)");
                        Gone(q); made.Remove(q);
                        g.Set("dndm.floorsHealParasites", true); g.Set("dndm.floorsHealModded", true); Apply();

                        // "Also fight illnesses" off: the floor still stops blood loss (as in 2.1), the illnesses stay
                        g.Set("dndm.floorsHealIllness", false); Apply();
                        var b = Patient(map, cell, out var hb, pack);
                        var blood = HediffMaker.MakeHediff(HediffDefOf.BloodLoss, b);
                        blood.Severity = 0.6f;
                        b.health.AddHediff(blood);
                        blood = b.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
                        float b0 = blood?.Severity ?? 0f;
                        hp.Invoke(null, new object[] { b, 5f, fl });
                        var after = b.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
                        t.Check(blood != null && (after == null || after.Severity < b0 - 0.2f), "floor, illnesses off: blood loss still drains (" + b0.ToString("0.##") + " -> " + (after?.Severity.ToString("0.##") ?? "gone") + ")");
                        t.Check(Has(b, hb["plague"]) && Has(b, hb["worms"]), "and the plague and the worms stay (" + Left(b, hb) + ")");
                        Gone(b); made.Remove(b);
                        g.Set("dndm.floorsHealIllness", true); Apply();
                    }
                }
            }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
            }
            t.CheckNoRedErrors(mark, "no red errors from the healing sources");
        }
    }
}
#endif
