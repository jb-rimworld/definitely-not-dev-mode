#if JB_TESTS
// dndm.angelbody: Angel's Fragility Field, Clumsy Totem, Plague Censer and Stubbing Stones. Every family is tested by its real effect:
// damage actually taken, stats and capacities of the colonist, quality the game rolls, diseases the censer hands out, bruises a colonist
// really walks into. Nothing is checked by reading a number out of a def only.
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.angelbody,kit.smoke <label>
using System;
using System.Collections.Generic;
using System.Linq;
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
    sealed class AngelBodySuite : KitTestSuite
    {
        public override string Name => "dndm.angelbody";
        public override int MaxTicks => 40000;

        readonly List<Thing> made = new List<Thing>();
        readonly List<(IntVec3 c, TerrainDef t)> terrain = new List<(IntVec3, TerrainDef)>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static void S(SettingsGuard g, string key, float v) { g.Set(key, v); Apply(); }
        static void S(SettingsGuard g, string key, bool v) { g.Set(key, v); Apply(); }
        static AngelBodyModule M => AngelBodyModule.Instance;

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                foreach (var (c, ter) in terrain) { try { t.Map.terrainGrid.SetTerrain(c, ter); } catch (Exception) { } }
                terrain.Clear();
                g.Restore();
                foreach (var x in made) Gone(x);
                made.Clear();
            }
        }

        /// <summary>A colonist who stands still (a wait job), so the radius tests are not disturbed by wandering.</summary>
        Pawn Still(Map map, IntVec3 at)
        {
            var p = Keep(Colonist(map, at)) as Pawn;
            if (p == null) return null;
            p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 900000), JobCondition.InterruptForced);
            return p;
        }

        /// <summary>Puts a colonist back where he should be and has him stand still again (a hit or a drift may have moved him).</summary>
        static void Park(Pawn p, IntVec3 at)
        {
            p.Position = at; p.Notify_Teleported();
            p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 900000), JobCondition.InterruptForced);
        }

        /// <summary>A still colonist who may craft (generated colonists are sometimes incapable of a work type: their skill reads 0).</summary>
        Pawn StillCrafty(Map map, IntVec3 at)
        {
            for (int i = 0; i < 12; i++)
            {
                var p = Still(map, at);
                if (p != null && !p.skills.GetSkill(SkillDefOf.Crafting).TotallyDisabled) return p;
                Gone(p);
            }
            return null;
        }

        /// <summary>A 4-point cut on a leg; returns the hit points of fresh wound it made, and takes the wound away again.</summary>
        static float HitLeg(Pawn p)
        {
            var leg = p.health.hediffSet.GetNotMissingParts().First(r => r.def.defName == "Leg");
            float total = 0f;
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                var old = new HashSet<Hediff>(p.health.hediffSet.hediffs);
                var di = new DamageInfo(DamageDefOf.Cut, 3f, 0f, -1f, null, leg);
                di.SetIgnoreArmor(true);   // armor rolls and damage spilling over to the foot would make every cut a different size
                di.SetAllowDamagePropagation(false);
                var res = p.TakeDamage(di);
                var added = p.health.hediffSet.hediffs.Where(h => !old.Contains(h)).OfType<Hediff_Injury>().ToList();
                total += res.totalDamageDealt;
                foreach (var h in added) p.health.RemoveHediff(h);
            }
            return total / n;
        }

        static IntVec3 Far(Map map, IntVec3 from, float minDist)
        {
            foreach (var c in map.AllCells.InRandomOrder())
                if (c.Standable(map) && !c.Fogged(map) && c.DistanceTo(from) > minDist && c.GetRoof(map) == null) return c;
            return from;
        }

        /// <summary>Fresh wounds only: generated colonists come with scars (permanent injuries).</summary>
        static IEnumerable<Hediff_Injury> Fresh(Pawn p) => p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent());
        static float InjurySum(Pawn p) => Fresh(p).Sum(h => h.Severity);

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = M;
            var map = t.Map;
            t.Check(m != null && DNDMAreas.On("AngelBody"), "AngelBody module registered and on");
            if (m == null) yield break;
            Calm(t, map);

            // 1. defs -------------------------------------------------------------------------------------------------------
            var angels = DefDatabase<DesignationCategoryDef>.GetNamed("DNDM_Angels");
            int n = 0;
            foreach (var f in new[] { AngelBodyModule.Fam.Fragility, AngelBodyModule.Fam.Clumsy, AngelBodyModule.Fam.Plague })
                for (int tier = 1; tier <= 3; tier++)
                {
                    var d = m.GetDef(f, tier);
                    var ext = d?.GetModExtension<DNDMDefExtension>();
                    bool ok = d != null && d.designationCategory == angels && ext?.tier == tier && ext.category == "AngelBody" && d.designatorDropdown != null && d.tradeability == Tradeability.None;
                    if (ok) n++;
                }
            t.Check(n == 9, "nine Angel's buildings (3 families x 3 tiers) in the Angel's tab with tier, area and dropdown group (" + n + ")");
            t.Check(Enumerable.Range(1, 3).All(i => m.Stone(i) != null && m.Stone(i).designationCategory == angels), "three Stubbing Stones terrains in the Angel's tab");
            t.Check(m.fragilityHediff != null && m.clumsyHediff != null && m.plagueHediff != null, "the three aura hediffs exist");
            t.Check(m.Diseases.Count >= 5, "the Plague Censer found " + m.Diseases.Count + " diseases (" + string.Join(", ", m.Diseases.Select(x => x.def.defName + (x.deadly ? "!" : ""))) + ")");
            t.Check(m.GetDef(AngelBodyModule.Fam.Fragility, 1).label == "DNDM_AngelBody_Label_Fragility".Translate().Resolve() + " Mk. I", "label is the translated family name + Mk. I: " + m.GetDef(AngelBodyModule.Fam.Fragility, 1).label);
            t.Check(m.GetDef(AngelBodyModule.Fam.Fragility, 1).description.Contains("1.5") || m.GetDef(AngelBodyModule.Fam.Fragility, 1).description.Contains("1,5"), "the description carries the live number: " + m.GetDef(AngelBodyModule.Fam.Fragility, 1).description);

            if (!Field(map, 26, 16, out var r)) { t.Check(false, "a free 26x16 area"); yield break; }
            var center = r.CenterCell;
            var far = Far(map, center, 55f);

            // 2. Fragility Field: damage x1.5 / healing x0.5 for a colonist in range, nothing for one out of range ------------
            var inside = StillCrafty(map, center + new IntVec3(3, 0, 0));
            var outside = Still(map, far);
            t.Check(inside != null && outside != null, "two colonists, one near, one far (" + far.DistanceTo(center).ToString("0") + " cells)");
            if (inside == null || outside == null) yield break;
            Func<Pawn, float> dmg = p => p.GetStatValue(StatDefOf.IncomingDamageFactor);
            float s0 = HitLeg(inside);
            var frag = Keep(Spawn(map, m.GetDef(AngelBodyModule.Fam.Fragility, 1), null, center, Rot4.North));
            float before = dmg(inside), beforeOut = dmg(outside);
            float healOut = outside.GetStatValue(StatDefOf.InjuryHealingFactor), healIn = inside.GetStatValue(StatDefOf.InjuryHealingFactor);
            yield return 300;
            var fh = inside.health.hediffSet.GetFirstHediffOfDef(m.fragilityHediff);
            t.Check(fh != null && outside.health.hediffSet.GetFirstHediffOfDef(m.fragilityHediff) == null, "the near colonist has the fragility hediff, the far one has not");
            t.Check(fh != null && fh.CurStageIndex == 0, "Mk. I gives stage 1 (" + fh?.CurStage?.label + ")");
            t.Check(Mathf.Abs(dmg(inside) - before * 1.5f) < 0.01f && Mathf.Abs(dmg(outside) - beforeOut) < 0.01f, "IncomingDamageFactor x1.5 near (" + before.ToString("0.00") + " → " + dmg(inside).ToString("0.00") + "), unchanged far (" + dmg(outside).ToString("0.00") + ")");
            t.Check(Mathf.Abs(inside.GetStatValue(StatDefOf.InjuryHealingFactor) / healIn - 0.5f) < 0.02f && Mathf.Abs(outside.GetStatValue(StatDefOf.InjuryHealingFactor) - healOut) < 0.01f,
                "InjuryHealingFactor x0.5 near (" + healIn.ToString("0.00") + " → " + inside.GetStatValue(StatDefOf.InjuryHealingFactor).ToString("0.00") + "), unchanged far");
            float s1 = HitLeg(inside);
            t.Check(s0 > 1f && Mathf.Abs(s1 / s0 - 1.5f) < 0.12f, "the same cut on the same leg hurts x1.5 with the field (average of 8: " + s0.ToString("0.00") + " → " + s1.ToString("0.00") + " hit points of wound per cut; damage factor " + before.ToString("0.00") + " → " + dmg(inside).ToString("0.00") + ", hediff " + inside.health.hediffSet.GetFirstHediffOfDef(m.fragilityHediff)?.CurStageIndex + ", armor? " + (inside.apparel?.WornApparelCount ?? -1) + ", at " + (inside.Position - center) + ")");

            // a setting changes the numbers of the stage at once; Mk. III reaches the whole map with x5 / x0.1
            S(g, "dndm.angelbodyFragDamageI", 2f);
            yield return 2;
            t.Check(Mathf.Abs(dmg(inside) - before * 2f) < 0.01f, "setting Damage taken Mk. I = 2: x2 at once (" + before.ToString("0.00") + " → " + dmg(inside).ToString("0.00") + ")");
            t.Check(m.GetDef(AngelBodyModule.Fam.Fragility, 1).description.Contains("x2 "), "and the description follows: " + m.GetDef(AngelBodyModule.Fam.Fragility, 1).description);
            S(g, "dndm.angelbodyFragDamageI", 1.5f);
            frag.Destroy(DestroyMode.Vanish);
            var frag3 = Keep(Spawn(map, m.GetDef(AngelBodyModule.Fam.Fragility, 3), null, center, Rot4.North));
            yield return 300;
            t.Check(frag3 != null && outside.health.hediffSet.GetFirstHediffOfDef(m.fragilityHediff) is Hediff h3 && h3.CurStageIndex == 2, "Mk. III reaches the whole map: the far colonist has stage 3");
            t.Check(Mathf.Abs(dmg(outside) - beforeOut * 5f) < 0.02f && Mathf.Abs(outside.GetStatValue(StatDefOf.InjuryHealingFactor) / healOut - 0.1f) < 0.02f,
                "Mk. III: damage x5 and healing x0.1 on the far colonist (" + dmg(outside).ToString("0.00") + ")");
            string insp = frag3?.GetInspectString() ?? "";
            t.Check(insp.Contains("DNDM_Aura_WholeMap".Translate().ToString()), "the inspect pane names the reach: " + insp.Replace("\n", " | "));

            // off switch of the building, and of the area ("also stop what already stands")
            var flick = frag3.TryGetComp<CompFlickable>();
            t.Check(flick != null, "the building can be switched off");
            if (flick != null) flick.SwitchIsOn = false;
            yield return 760;
            t.Check(inside.health.hediffSet.GetFirstHediffOfDef(m.fragilityHediff) == null && Mathf.Abs(dmg(inside) - before) < 0.01f, "switched off: the hediff wears off and the damage is normal again");
            if (flick != null) flick.SwitchIsOn = true;
            yield return 300;
            t.Check(inside.health.hediffSet.GetFirstHediffOfDef(m.fragilityHediff) != null, "switched on again: it is back");
            S(g, "dndm.offStopsStanding", true); g.Section("angelbody", false); Apply();
            yield return 760;
            t.Check(inside.health.hediffSet.GetFirstHediffOfDef(m.fragilityHediff) == null, "area off + \"also stop what already stands\": the standing building stops");
            g.Section("angelbody", true); S(g, "dndm.offStopsStanding", false); Apply();
            // the family's own switch only hides new buildings
            S(g, "dndm.angelbodyOnFragility", false); Apply();
            t.Check(!DNDMAreas.DefOn(m.GetDef(AngelBodyModule.Fam.Fragility, 2)) && DNDMAreas.DefWorks(m.GetDef(AngelBodyModule.Fam.Fragility, 2)), "family switch off: hidden for new buildings, standing ones still work");
            S(g, "dndm.angelbodyOnFragility", true); Apply();
            frag3?.Destroy(DestroyMode.Vanish);
            yield return 760;
            t.Check(outside.health.hediffSet.GetFirstHediffOfDef(m.fragilityHediff) == null, "building gone: the hediff wears off by itself");
            Gone(outside);

            // 3. Clumsy Totem: work speed, manipulation, quality -----------------------------------------------------------
            Park(inside, center + new IntVec3(3, 0, 0));
            var sk = inside.skills.GetSkill(SkillDefOf.Crafting);
            sk.Level = 20;
            float work0 = inside.GetStatValue(StatDefOf.WorkSpeedGlobal);
            float manip0 = inside.health.capacities.GetLevel(PawnCapacityDefOf.Manipulation);
            Func<float> meanQ = () =>
            {
                float s = 0f;
                for (int i = 0; i < 500; i++) s += (int)QualityUtility.GenerateQualityCreatedByPawn(inside, SkillDefOf.Crafting, consumeInspiration: false);
                return s / 500f;
            };
            float q0 = meanQ();
            var totem = Keep(Spawn(map, m.GetDef(AngelBodyModule.Fam.Clumsy, 2), null, center, Rot4.North));
            yield return 300;
            Park(inside, center + new IntVec3(3, 0, 0));
            float work1 = inside.GetStatValue(StatDefOf.WorkSpeedGlobal);
            float manip1 = inside.health.capacities.GetLevel(PawnCapacityDefOf.Manipulation);
            float q1 = meanQ();
            t.Check(inside.health.hediffSet.GetFirstHediffOfDef(m.clumsyHediff)?.CurStageIndex == 1, "Mk. II gives stage 2");
            t.Check(Mathf.Abs(work1 / work0 - 0.5f) < 0.03f, "work speed x0.5 (" + work0.ToString("0.00") + " → " + work1.ToString("0.00") + ")");
            t.Check(manip0 > 0.2f && Mathf.Abs(manip1 / manip0 - 0.8f) < 0.03f, "manipulation -20 % (" + manip0.ToString("0.00") + " → " + manip1.ToString("0.00") + ")");
            t.Check(q0 - q1 > 1.6f && q0 - q1 < 2.2f, "crafted quality about 2 levels lower (mean " + q0.ToString("0.00") + " → " + q1.ToString("0.00") + " of 6)");
            S(g, "dndm.angelbodyClumsyQualityII", 0f);
            yield return 2;
            float q2 = meanQ();
            t.Check(Mathf.Abs(q2 - q0) < 0.35f, "setting Quality levels lost Mk. II = 0: quality is normal again (" + q2.ToString("0.00") + ")");
            S(g, "dndm.angelbodyClumsyQualityII", 2f);
            totem.Destroy(DestroyMode.Vanish);
            yield return 760;
            t.Check(inside.health.hediffSet.GetFirstHediffOfDef(m.clumsyHediff) == null && Mathf.Abs(inside.GetStatValue(StatDefOf.WorkSpeedGlobal) - work0) < 0.01f, "totem gone: work speed back to " + inside.GetStatValue(StatDefOf.WorkSpeedGlobal).ToString("0.00"));

            // 4. Plague Censer: immunity, a disease every N days, deadly ones only from Mk. III ----------------------------------
            Park(inside, center + new IntVec3(3, 0, 0));
            S(g, "dndm.angelbodyPlagueRadiusI", 4f);   // only our colonist is in reach: the natural path must not infect the map's own colonists
            float imm0 = inside.GetStatValue(StatDefOf.ImmunityGainSpeed);
            var censer = Keep(Spawn(map, m.GetDef(AngelBodyModule.Fam.Plague, 1), null, center, Rot4.North));
            var pc = censer.TryGetComp<CompDNDMAngelPlague>();
            t.Check(pc != null, "the censer has the plague comp");
            yield return 300;
            t.Check(Mathf.Abs(inside.GetStatValue(StatDefOf.ImmunityGainSpeed) / imm0 - 0.7f) < 0.02f, "immunity gain x0.7 (" + imm0.ToString("0.00") + " → " + inside.GetStatValue(StatDefOf.ImmunityGainSpeed).ToString("0.00") + "; hediffs: " + string.Join(", ", inside.health.hediffSet.hediffs.Select(h => h.def.defName)) + "; aura comp " + (censer.TryGetComp<CompDNDMAngelAura>()?.SwitchedOn.ToString() ?? "missing") + ", sources " + AngelSources.Of(AngelBodyModule.PlagueFamily).Count + ", spawned " + censer.Spawned + ")");
            int daysTicks = pc.TicksUntilDue(5f);
            t.Check(daysTicks > 290000 && daysTicks <= 300000, "the first disease is due in about 5 days (" + daysTicks + " ticks)");
            pc.ForceDueNow();
            yield return 300;
            var victimNow = pc.LastVictim;
            t.Check(victimNow != null && pc.LastDisease != null && victimNow.Position.InHorDistOf(censer.Position, 4.5f) && victimNow.health.hediffSet.HasHediff(pc.LastDisease),
                "when due, a colonist in range catches " + pc.LastDisease?.label + " (" + victimNow?.LabelShort + ", hediffs: " + string.Join(", ", victimNow?.health.hediffSet.hediffs.Select(h => h.def.defName) ?? new string[0]) + ")");
            int after = pc.TicksUntilDue(5f);
            t.Check(after > 290000, "and the clock starts over (" + after + " ticks)");
            t.Check(censer.GetInspectString().Contains("5"), "the inspect pane says when the next one comes: " + censer.GetInspectString().Replace("\n", " | "));
            var mild = m.DiseasePool(1);
            var deadlyPool = m.DiseasePool(3);
            t.Check(mild.Count >= 5 && !mild.Any(d => d.defName == "Plague" || d.defName == "Malaria"), "Mk. I pool: " + mild.Count + " diseases, no plague or malaria (" + string.Join(", ", mild.Select(d => d.defName)) + ")");
            t.Check(m.DiseasePool(2).Count == mild.Count && deadlyPool.Count > mild.Count && deadlyPool.Any(d => d.defName == "Plague") && deadlyPool.Any(d => d.defName == "Malaria"), "Mk. III pool adds plague and malaria (" + deadlyPool.Count + " diseases)");
            S(g, "dndm.angelbodyPlagueDeadlyFromTier", 4f);
            t.Check(m.DiseasePool(3).Count == mild.Count, "setting Deadly diseases from Mk. = 4 (never): Mk. III hands out none of them");
            S(g, "dndm.angelbodyPlagueDeadlyFromTier", 2f);
            t.Check(m.DiseasePool(2).Count > mild.Count && m.DiseasePool(1).Count == mild.Count, "setting = 2: from Mk. II on");
            S(g, "dndm.angelbodyPlagueDeadlyFromTier", 3f);
            // the real thing, on fresh colonists that are thrown away afterwards (each catches one disease)
            var caught = new HashSet<string>();
            for (int i = 0; i < 5; i++)
            {
                var victim = Still(map, center + new IntVec3(1 + i, 0, -2));
                if (victim == null) continue;
                pc.LastVictim = null;
                if (pc.Infect(victim) && pc.LastVictim == victim && victim.health.hediffSet.HasHediff(pc.LastDisease)) caught.Add(pc.LastDisease.defName);
                Gone(victim);
            }
            t.Check(caught.Count >= 1, "Infect() really hands out diseases (" + string.Join(", ", caught) + ")");
            censer.Destroy(DestroyMode.Vanish);
            Gone(inside);

            // 5. Stubbing Stones: a colonist who walks over them bruises his feet; nobody else does -----------------------------
            var stoneDef = m.Stone(1);
            var line = new List<IntVec3>();
            for (int i = 0; i < 14; i++) line.Add(new IntVec3(r.minX + 2 + i, 0, r.minZ + 12));
            var plain = new List<IntVec3>();
            for (int i = 0; i < 14; i++) plain.Add(new IntVec3(r.minX + 2 + i, 0, r.minZ + 3));
            foreach (var c in line.Concat(plain)) { terrain.Add((c, c.GetTerrain(map))); map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete); }
            foreach (var c in line) map.terrainGrid.SetTerrain(c, stoneDef);
            S(g, "dndm.angelbodyStubChanceI", 1f);
            var walker = Still(map, line[0]);
            var w = new Wait();
            AngelStubs.Watch = walker; AngelStubs.WatchStubbed = 0;
            foreach (var y in Walk(walker, line, w)) yield return y;
            float hurt = InjurySum(walker);
            int stubs = AngelStubs.WatchStubbed; AngelStubs.Watch = null;
            var parts = string.Join(", ", Fresh(walker).Select(h => h.Part?.def.defName + " " + h.Severity.ToString("0.0")));
            t.Check(walker.Position.DistanceTo(line[line.Count - 1]) < 2f, "the colonist walked the 14 stones (" + w.Ticks + " ticks)");
            t.Check(stubs >= 10 && stubs <= 17 && hurt > 1f, "he stubbed his feet " + stubs + " times on 14 steps (Mk. I, chance 100 % set for the test); " + hurt.ToString("0.0") + " hit points of bruise are left after the walk, the rest healed: " + parts);
            t.Check(Fresh(walker).All(h => h.Part != null && (h.Part.def.defName == "Foot" || h.Part.def.defName == "Toe" || h.Part.def.defName == "Leg")), "all of them on a foot, toe or (once those are gone) leg");
            Gone(walker);
            // the same walk on plain concrete does nothing
            var walker2 = Still(map, plain[0]);
            foreach (var y in Walk(walker2, plain, w)) yield return y;
            t.Check(walker2.Position.DistanceTo(plain[plain.Count - 1]) < 2f && InjurySum(walker2) < 0.01f, "the same walk on concrete leaves no mark (" + InjurySum(walker2).ToString("0.0") + ")");
            // a single stub of Mk. I is the small bruise the text promises
            t.Check(AngelStubs.Stub(walker2, 1), "a direct stub works");
            float one = InjurySum(walker2);
            t.Check(one > 0.35f && one <= 0.8f, "Mk. I stub = a small bruise of about 0.5 (" + one.ToString("0.00") + ")");
            foreach (var h in Fresh(walker2).ToList()) walker2.health.RemoveHediff(h);
            AngelStubs.Stub(walker2, 2);
            float two = InjurySum(walker2);
            t.Check(two > 0.8f && two <= 1.4f, "Mk. II stub = about 1 (" + two.ToString("0.00") + ")");
            foreach (var h in Fresh(walker2).ToList()) walker2.health.RemoveHediff(h);
            AngelStubs.Stub(walker2, 3);
            float three = InjurySum(walker2);
            t.Check(three > 1.6f && three <= 2.6f, "Mk. III stub = about 2 (" + three.ToString("0.00") + ")");
            Gone(walker2);
            // switched off for real: no stubbing
            S(g, "dndm.offStopsStanding", true); g.Section("angelbody", false); Apply();
            var walker3 = Still(map, line[0]);
            foreach (var y in Walk(walker3, line, w)) yield return y;
            t.Check(walker3.Position.DistanceTo(line[line.Count - 1]) < 2f && InjurySum(walker3) < 0.01f, "area off + \"also stop\": the stones are plain floor (" + InjurySum(walker3).ToString("0.0") + ")");
            Gone(walker3);
            g.Section("angelbody", true); S(g, "dndm.offStopsStanding", false); Apply();
            // somebody who is not a colonist walks over them: nothing (a visiting animal)
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Muffalo");
            var dog = kind == null ? null : Keep(Animal(map, line[0], kind, null)) as Pawn;
            if (dog != null)
            {
                foreach (var y in Walk(dog, line, w)) yield return y;
                t.Check(InjurySum(dog) < 0.01f, "a wild animal walking over them is not hurt (" + InjurySum(dog).ToString("0.0") + ")");
            }
            t.Note("stub damage and chance, text numbers and the Mk. I / II / III art are covered above and by the settings table");
        }

        /// <summary>Sends a pawn along a row of cells (a damaged pawn drops its job, so it is sent again) until he is at the end or 2,400 ticks passed.</summary>
        static IEnumerable<int> Walk(Pawn p, List<IntVec3> cells, Wait w)
        {
            var end = cells[cells.Count - 1];
            p.Position = cells[0]; p.Notify_Teleported();
            w.Ticks = 0;
            while (w.Ticks < 2400 && p.Spawned && p.Position.DistanceTo(end) >= 1.5f)
            {
                if (p.CurJobDef != JobDefOf.Goto) p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Goto, end), JobCondition.InterruptForced);
                w.Ticks += 30;
                yield return 30;
            }
        }

        static Pawn Animal(Map map, IntVec3 at, PawnKindDef kind, Faction faction)
        {
            var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(at, map, 4f), map);
            return p;
        }
    }
}
#endif
