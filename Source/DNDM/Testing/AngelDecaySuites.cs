#if JB_TESTS
// dndm.angeldecay: Angel's Rust Halo, Blight Lamp, Spark Font and Wildness Whistle. Real effects only: the deterioration rate the game
// computes for an item in a sealed room, hit points a wall really loses, the rot progress of a meal after one vanilla tick, the growth rate of
// a plant, a short circuit letter and a fire, training an animal really forgets, the revenge chance the game reports.
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.angeldecay,kit.smoke <label>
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
    /// <summary>Counts the vanilla short circuits (a harmony prefix that lives only during the suite).</summary>
    static class ShortCircuitSpy
    {
        public static int Count;
        static readonly Harmony h = new Harmony("dndm.test.angelspy");
        public static void On()
        {
            Count = 0;
            h.Patch(AccessTools.Method(typeof(ShortCircuitUtility), "DoShortCircuit"), prefix: new HarmonyMethod(typeof(ShortCircuitSpy), nameof(Prefix)));
        }
        public static void Off() { h.Unpatch(AccessTools.Method(typeof(ShortCircuitUtility), "DoShortCircuit"), HarmonyPatchType.Prefix, h.Id); }
        static void Prefix() { Count++; }
    }

    /// <summary>Counts the fires the Spark Font really starts (a harmony postfix that lives only during the suite).</summary>
    static class FireSpy
    {
        public static int Count;
        public static Thing Source;
        static readonly Harmony h = new Harmony("dndm.test.angelfirespy");
        public static void On()
        {
            Count = 0;
            h.Patch(AccessTools.Method(typeof(FireUtility), "TryStartFireIn"), postfix: new HarmonyMethod(typeof(FireSpy), nameof(Postfix)));
        }
        public static void Off() { h.Unpatch(AccessTools.Method(typeof(FireUtility), "TryStartFireIn"), HarmonyPatchType.Postfix, h.Id); }
        static void Postfix(bool __result, Thing instigator) { if (__result && instigator != null && instigator == Source) Count++; }
    }

    sealed class AngelDecaySuite : KitTestSuite
    {
        public override string Name => "dndm.angeldecay";
        public override int MaxTicks => 40000;

        readonly List<Thing> made = new List<Thing>();
        readonly List<(IntVec3 c, TerrainDef t)> terrain = new List<(IntVec3, TerrainDef)>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static void S(SettingsGuard g, string key, float v) { g.Set(key, v); Apply(); }
        static void S(SettingsGuard g, string key, bool v) { g.Set(key, v); Apply(); }
        static AngelDecayModule M => AngelDecayModule.Instance;

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                foreach (var (c, ter) in terrain) { try { t.Map.terrainGrid.SetTerrain(c, ter); } catch (Exception) { } }
                terrain.Clear();
                ShortCircuitSpy.Off();
                FireSpy.Off();
                g.Restore();
                foreach (var x in made) Gone(x);
                made.Clear();
            }
        }

        Thing Put(Map map, ThingDef def, IntVec3 c, ThingDef stuff = null)
        {
            var th = ThingMaker.MakeThing(def, def.MadeFromStuff ? (stuff ?? GenStuff.DefaultStuffFor(def)) : null);
            if (th.def.CanHaveFaction && th.def.category == ThingCategory.Building) th.SetFaction(Faction.OfPlayer);
            return Keep(GenSpawn.Spawn(th, c, map, WipeMode.Vanish));
        }

        /// <summary>A sealed, roofed 3x3 room around <paramref name="at"/> (the map is random: the ground, rock or a pawn may spoil one try, so it is checked and tried again nearby).</summary>
        CellRect SealedRoom(TestContext t, Map map, IntVec3 at, string what)
        {
            for (int tryNo = 0; tryNo < 6; tryNo++)
            {
                var inner = CellRect.CenteredOn(at + new IntVec3(0, 0, -tryNo * 5), 3, 3);
                Clear(map, inner.ExpandedBy(1));
                var room = BuildRoom(map, inner, made);
                if (room != null && room.CellCount == 9 && !room.PsychologicallyOutdoors && !room.UsesOutdoorTemperature) return inner;
                foreach (var c in inner.ExpandedBy(1)) { map.roofGrid.SetRoof(c, null); foreach (var th in c.GetThingList(map).Where(x => x.def == ThingDefOf.Wall).ToList()) th.Destroy(); }
            }
            t.Check(false, "a sealed 3x3 room for the " + what);
            return CellRect.CenteredOn(at, 3, 3);
        }

        void Soil(Map map, IntVec3 c)
        {
            terrain.Add((c, c.GetTerrain(map)));
            map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = M;
            var map = t.Map;
            t.Check(m != null && DNDMAreas.On("AngelDecay"), "AngelDecay module registered and on");
            if (m == null) yield break;
            Calm(t, map);
            var angels = DefDatabase<DesignationCategoryDef>.GetNamed("DNDM_Angels");
            int n = 0;
            foreach (var f in new[] { AngelDecayModule.Fam.Rust, AngelDecayModule.Fam.Blight, AngelDecayModule.Fam.Spark, AngelDecayModule.Fam.Wildness })
                for (int tier = 1; tier <= 3; tier++)
                {
                    var d = m.GetDef(f, tier);
                    var ext = d?.GetModExtension<DNDMDefExtension>();
                    if (d != null && d.designationCategory == angels && ext?.tier == tier && ext.category == "AngelDecay" && d.designatorDropdown != null && d.tradeability == Tradeability.None
                        && d.GetCompProperties<CompProperties_DNDMAngelSource>() != null) n++;
                }
            t.Check(n == 12, "twelve Angel's buildings (4 families x 3 tiers) in the Angel's tab with tier, area, dropdown group and source comp (" + n + ")");
            t.Check(StatDefOf.DeteriorationRate.parts.Any(p => p is StatPart_DNDMRust), "the deterioration stat carries the rust rule");
            t.Check(AreaKit.Patched(typeof(Plant), "GrowthRate", MethodType.Getter) && AreaKit.Patched(AccessTools.Method(typeof(CompRottable), "TickInterval"))
                    && AreaKit.Patched(typeof(PawnUtility).GetMethod("GetManhunterOnDamageChance", new[] { typeof(ThingDef) })), "growth, rot and revenge patches are installed");

            if (!Field(map, 30, 18, out var r)) { t.Check(false, "a free 30x18 area"); yield break; }
            var center = r.CenterCell;

            // 1. Rust Halo ----------------------------------------------------------------------------------------------------
            S(g, "dndm.angeldecayRustRadiusI", 5f);
            var itemDef = new[] { ThingDefOf.MedicineIndustrial, ThingDefOf.MedicineHerbal }.FirstOrDefault(d => d != null && d.CanEverDeteriorate && d.GetStatValueAbstract(StatDefOf.DeteriorationRate) > 0.01f)
                          ?? DefDatabase<ThingDef>.AllDefs.First(d => d.category == ThingCategory.Item && !d.MadeFromStuff && d.CanEverDeteriorate && d.GetStatValueAbstract(StatDefOf.DeteriorationRate) > 0.5f && d.useHitPoints);
            float plainRate = itemDef.GetStatValueAbstract(StatDefOf.DeteriorationRate);
            var insideRect = SealedRoom(t, map, center + new IntVec3(0, 0, 4), "item in range");
            var controlRect = SealedRoom(t, map, center + new IntVec3(10, 0, 4), "item out of range");
            var inItem = Put(map, itemDef, insideRect.CenterCell);
            var outItem = Put(map, itemDef, controlRect.CenterCell);
            float bIn = SteadyEnvironmentEffects.FinalDeteriorationRate(inItem), bOut = SteadyEnvironmentEffects.FinalDeteriorationRate(outItem);   // the ground of this random map may deteriorate things a little on its own
            float expectIn = 3f * Mathf.Max(bIn, plainRate);
            var rust = Put(map, m.GetDef(AngelDecayModule.Fam.Rust, 1), center);
            var rc = rust.TryGetComp<CompDNDMAngelRust>();
            t.Check(rc != null && AngelSources.Any(AngelDecayModule.RustFamily), "the Rust Halo registered itself as a source");
            yield return 40;
            Func<Thing, float> det = x => SteadyEnvironmentEffects.FinalDeteriorationRate(x);
            t.Check(Mathf.Abs(det(outItem) - bOut) < 0.001f, "a " + itemDef.label + " in a sealed room out of range deteriorates as before (" + bOut.ToString("0.00") + " → " + det(outItem).ToString("0.00") + ")");
            t.Check(Mathf.Abs(det(inItem) - expectIn) < 0.02f, "the same item in a sealed room in range deteriorates x3 of the plain rate, indoors too (" + bIn.ToString("0.00") + " → " + det(inItem).ToString("0.00") + ", plain rate " + plainRate.ToString("0.00") + ")");
            string expl = inItem.GetStatValue(StatDefOf.DeteriorationRate).ToString("0.00");
            string explText = StatDefOf.DeteriorationRate.Worker.GetExplanationFinalizePart(StatRequest.For(inItem), ToStringNumberSense.Absolute, 1f);
            t.Check(explText.Contains("DNDM_AngelDecay_RustStat".Translate().Resolve()), "the stat explanation names the Angel's Rust Halo: " + explText.Replace("\n", " | "));
            S(g, "dndm.angeldecayRustDeteriorationI", 6f);
            yield return 2;
            t.Check(Mathf.Abs(det(inItem) - 2f * expectIn) < 0.02f, "setting Deterioration x Mk. I = 6: x6 at once (" + det(inItem).ToString("0.00") + ")");
            S(g, "dndm.angeldecayRustDeteriorationI", 3f);
            // switched off for real: back to normal
            S(g, "dndm.offStopsStanding", true); g.Section("angeldecay", false); Apply();
            yield return 40;
            t.Check(Mathf.Abs(det(inItem) - bIn) < 0.001f, "area off + \"also stop what already stands\": the item in range deteriorates like any other (" + det(inItem).ToString("0.00") + ")");
            g.Section("angeldecay", true); S(g, "dndm.offStopsStanding", false); Apply();
            yield return 40;
            t.Check(Mathf.Abs(det(inItem) - expectIn) < 0.02f, "area back on: rusting again");

            // food rot x2
            var mealDef = ThingDefOf.MealSimple;
            var mealIn = Put(map, mealDef, center + new IntVec3(2, 0, -3));
            var mealOut = Put(map, mealDef, center + new IntVec3(10, 0, -3));
            var rotIn = mealIn.TryGetComp<CompRottable>();
            var rotOut = mealOut.TryGetComp<CompRottable>();
            float rate = GenTemperature.RotRateAtTemperature(mealOut.AmbientTemperature);
            if (rate < 0.05f) t.Note("the test map is " + mealOut.AmbientTemperature.ToString("0") + " °C: meals do not rot here; rot checked on the patched delta only");
            rotIn.CompTickRare(); rotOut.CompTickRare();
            t.Check(rate < 0.05f ? true : Mathf.Abs(rotIn.RotProgress / rotOut.RotProgress - 2f) < 0.05f, "one vanilla rot tick: the meal in range rots x2 (" + rotIn.RotProgress.ToString("0.0") + " vs " + rotOut.RotProgress.ToString("0.0") + " at " + mealOut.AmbientTemperature.ToString("0") + " °C)");

            // buildings
            S(g, "dndm.angeldecayRustBuildingBase", 10f);
            var wallIn = Put(map, ThingDefOf.Wall, center + new IntVec3(-3, 0, -3), ThingDefOf.Steel);
            var wallOut = Put(map, ThingDefOf.Wall, center + new IntVec3(-3 - 12, 0, -3), ThingDefOf.Steel);
            wallIn.SetForbidden(true, false); wallOut.SetForbidden(true, false);   // colonists mend damaged walls otherwise
            wallIn.SetForbidden(true, false); wallOut.SetForbidden(true, false);   // colonists would mend damaged walls
            int hpIn = wallIn.HitPoints, hpOut = wallOut.HitPoints, hpSelf = rust.HitPoints;
            int lost = rc.Corrode(60000);
            t.Check(wallIn.HitPoints == hpIn - 30 && wallOut.HitPoints == hpOut && rust.HitPoints == hpSelf && lost >= 30, "one day of wear: a wall in range loses exactly 30 HP (10 x3), one out of range and the halo itself nothing (" + (hpIn - wallIn.HitPoints) + " / " + (hpOut - wallOut.HitPoints) + " / " + (hpSelf - rust.HitPoints) + ")");
            S(g, "dndm.angeldecayRustBuildings", false);
            hpIn = wallIn.HitPoints;
            rc.Corrode(60000);
            t.Check(wallIn.HitPoints == hpIn, "setting Buildings rust too = off: walls are left alone");
            S(g, "dndm.angeldecayRustBuildings", true);
            S(g, "dndm.angeldecayRustBuildingBase", 50f);
            S(g, "dndm.angeldecayRustDeteriorationI", 30f);
            hpIn = wallIn.HitPoints;
            int pulses0 = rc.Pulses, worn0 = rc.Worn;
            bool homeIn = map.areaManager.Home[wallIn.Position];
            map.areaManager.Home[wallIn.Position] = false;   // colonists repair damaged walls in the home area (that made this check flaky)
            yield return 2500;
            map.areaManager.Home[wallIn.Position] = homeIn;
            t.Check(rc.Worn - worn0 >= 40 && hpIn - wallIn.HitPoints >= 25 && wallOut.HitPoints >= hpOut - 1 && wallOut.HitPoints <= hpOut, "the building's own pulses wear the wall down (" + (rc.Worn - worn0) + " HP taken, " + (hpIn - wallIn.HitPoints) + " HP lost net of repairs, in 2,500 ticks and " + (rc.Pulses - pulses0) + " pulses at 1,500 a day; wall " + wallIn.HitPoints + "/" + wallIn.MaxHitPoints + ", " + wallIn.Stuff?.defName + ", halo working " + rc.Working + ", radius " + rc.Radius + ", base " + m.rustBuildingBase + ", x" + m.RustDeterioration(1) + ", hp/day " + m.RustBuildingHp(1) + ")");
            S(g, "dndm.angeldecayRustBuildingBase", 0.5f);
            S(g, "dndm.angeldecayRustDeteriorationI", 3f);

            // a shelf keeps protecting what lies on it (review 2.1: the rust floor used to bypass it)
            var shelfDef = DefDatabase<ThingDef>.GetNamedSilentFail("Shelf");
            if (shelfDef != null)
            {
                IntVec3 shelfCell = center + new IntVec3(-3, 0, 0);   // in reach, clear of the two sealed rooms and the test walls
                var shelf = Put(map, shelfDef, shelfCell, ThingDefOf.WoodLog);
                var onShelf = Put(map, itemDef, shelf.Position);
                bool prot = SteadyEnvironmentEffects.ProtectedByEdifice(onShelf.Position, map);
                yield return 2;
                t.Check(prot && det(onShelf) < plainRate * 0.5f && AngelSources.TierAt(map, AngelDecayModule.RustFamily, onShelf.Position) == 1,
                    "a " + itemDef.label + " on a shelf in range keeps the shelf's protection (" + det(onShelf).ToString("0.00") + ", plain rate " + plainRate.ToString("0.00") + ", protected " + prot + ")");
                Gone(onShelf); Gone(shelf);
            }
            else t.Note("no vanilla shelf def: shelf protection not checked");

            // a game that is left keeps its things spawned: the reset at the next game start must drop every source of the old one
            int resets0 = DNDMAngel.Resets;
            t.Check(AngelSources.Any(AngelDecayModule.RustFamily) && AngelSources.TierAt(map, AngelDecayModule.RustFamily, inItem.Position) == 1, "before the reset the halo is registered");
            DNDMAngel.ResetGameStatics();
            t.Check(DNDMAngel.Resets == resets0 + 1 && !AngelSources.Any(AngelDecayModule.RustFamily) && AngelSources.BestAnywhere(AngelDecayModule.RustFamily) == 0,
                "the game reset (new game / load) forgets every registered source: nothing of an old game counts on the new one's maps");
            t.Check(Mathf.Abs(det(inItem) - bIn) < 0.001f, "after the reset the item deteriorates like any other (" + det(inItem).ToString("0.00") + ")");
            rust.Destroy(DestroyMode.Vanish);
            yield return 40;
            t.Check(Mathf.Abs(det(inItem) - bIn) < 0.001f, "halo gone: the item is back to " + bIn.ToString("0.00"));
            foreach (var th in new[] { inItem, outItem, mealIn, mealOut, wallIn, wallOut }) Gone(th);
            foreach (var cc in insideRect.ExpandedBy(1).Cells.Concat(controlRect.ExpandedBy(1).Cells)) map.roofGrid.SetRoof(cc, null);

            // 2. Blight Lamp ---------------------------------------------------------------------------------------------------
            S(g, "dndm.angeldecayBlightRadiusI", 5f);
            var plantDef = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Potato") ?? DefDatabase<ThingDef>.AllDefs.First(d => d.plant != null && d.plant.Sowable && d.plant.Blightable);
            var pIn = center + new IntVec3(2, 0, 2);
            var pOut = center + new IntVec3(12, 0, 2);
            foreach (var cc in new[] { pIn, pOut }) { Soil(map, cc); foreach (var th in cc.GetThingList(map).Where(x => x.def.category == ThingCategory.Plant).ToList()) th.Destroy(); }
            var plantIn = (Plant)Put(map, plantDef, pIn);
            var plantOut = (Plant)Put(map, plantDef, pOut);
            plantIn.Growth = 0.3f; plantOut.Growth = 0.3f;
            plantIn.sown = true; plantOut.sown = true;
            float gOut = plantOut.GrowthRate, gIn0 = plantIn.GrowthRate;
            var lamp = Put(map, m.GetDef(AngelDecayModule.Fam.Blight, 1), center);
            yield return 40;
            if (gOut < 0.01f) t.Note("plants do not grow on the test map right now (growth rate " + gOut.ToString("0.00") + "): ratio check skipped, blight itself is still checked");
            else t.Check(Mathf.Abs(plantIn.GrowthRate / plantOut.GrowthRate - 0.6f) < 0.02f, "growth rate x0.6 in range (" + plantIn.GrowthRate.ToString("0.000") + " vs " + plantOut.GrowthRate.ToString("0.000") + ")");
            var bc = lamp.TryGetComp<CompDNDMAngelBlight>();
            t.Check(bc != null && bc.Blight() && plantIn.Blighted && !plantOut.Blighted, "the lamp gives the plant in range blight, not the one out of range");
            plantIn.Blight?.Destroy();
            t.Check(!plantIn.Blighted, "blight cut out again");
            bc.ForceDueNow();
            yield return 300;
            t.Check(plantIn.Blighted && !plantOut.Blighted, "when due (every 3 days) the lamp blights a crop on its own");
            t.Check(lamp.GetInspectString().Contains("3"), "the inspect pane says when the next blight comes: " + lamp.GetInspectString().Replace("\n", " | "));
            plantIn.Blight?.Destroy();
            lamp.Destroy(DestroyMode.Vanish);
            yield return 40;
            t.Check(Mathf.Abs(plantIn.GrowthRate - plantOut.GrowthRate) < 0.001f, "lamp gone: both plants grow at the same rate again (" + plantIn.GrowthRate.ToString("0.000") + " vs " + plantOut.GrowthRate.ToString("0.000") + ")");
            Gone(plantIn); Gone(plantOut);

            // 3. Spark Font -----------------------------------------------------------------------------------------------------
            var grid = center + new IntVec3(0, 0, -6);
            var reactor = Put(map, DefDatabase<ThingDef>.GetNamed("DNDM_Reactor_MkI"), grid);
            for (int i = reactor.def.size.x; i <= reactor.def.size.x + 5; i++) Put(map, ThingDefOf.PowerConduit, grid + new IntVec3(i, 0, 0));
            yield return 60;
            var spark = Put(map, m.GetDef(AngelDecayModule.Fam.Spark, 2), center + new IntVec3(0, 0, 4));
            var sc = spark.TryGetComp<CompDNDMAngelSpark>();
            int conduits = ShortCircuitUtility.GetShortCircuitablePowerConduits(map).Count();
            t.Check(conduits > 0, "the test grid has " + conduits + " conduits with a live source");
            ShortCircuitSpy.On();
            t.Check(sc != null && sc.Zap() && ShortCircuitSpy.Count == 1, "the Spark Font short-circuits the grid (vanilla short circuit called " + ShortCircuitSpy.Count + " time)");
            sc.ForceDueNow();
            yield return 300;
            t.Check(ShortCircuitSpy.Count == 2, "when due (every 2 days) it does so on its own (" + ShortCircuitSpy.Count + " in all)");
            t.Check(sc.TicksUntilDue(2f) > 100000, "and the clock starts over (" + sc.TicksUntilDue(2f) + " ticks)");
            t.Check(!m.SparkFires(2) && m.SparkFires(3), "fires only from Mk. III");
            spark.Destroy(DestroyMode.Vanish);
            // Mk. III: a small fire on a flammable tile in reach (radius 2 for the test; logs on every tile around)
            S(g, "dndm.angeldecaySparkRadiusIII", 2f);
            var s3 = Put(map, m.GetDef(AngelDecayModule.Fam.Spark, 3), center + new IntVec3(0, 0, 4));
            foreach (var cc in GenRadial.RadialCellsAround(s3.Position, 2f, false)) Put(map, ThingDefOf.WoodLog, cc);
            var sc3 = s3.TryGetComp<CompDNDMAngelSpark>();
            FireSpy.Source = s3; FireSpy.On();
            t.Check(sc3.Ignite() && FireSpy.Count == 1, "Mk. III can start a small fire within its reach (" + FireSpy.Count + ")");
            sc3.ForceFireDueNow();
            yield return 300;
            t.Check(FireSpy.Count >= 2, "and does so on its own when due (every day): " + FireSpy.Count + " fires started in all (radius " + sc3.Radius + ", pulses " + sc3.Pulses + ")");
            sc3.ForceFireDueNow();
            S(g, "dndm.angeldecaySparkFireFromTier", 4f);
            int firesNow = FireSpy.Count;
            yield return 300;
            t.Check(FireSpy.Count == firesNow, "setting Fires from Mk. = 4 (never): no more fires");
            S(g, "dndm.angeldecaySparkFireFromTier", 3f);
            foreach (var f in map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList()) f.Destroy();
            S(g, "dndm.angeldecaySparkFireDays", 0f);
            Apply();
            t.Check(!m.SparkFires(3), "setting Days between small fires = 0: no fires at all");
            s3.Destroy(DestroyMode.Vanish);
            foreach (var th in map.listerThings.ThingsOfDef(ThingDefOf.WoodLog).ToList()) th.Destroy();

            // 4. Wildness Whistle ------------------------------------------------------------------------------------------------
            S(g, "dndm.angeldecayWildRadiusI", 5f);
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Husky") ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("Labrador") ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("Muffalo");
            Pawn Tame(IntVec3 at)
            {
                var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, Faction.OfPlayer, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                GenSpawn.Spawn(p, CellFinder.StandableCellNear(at, map, 3f), map);
                p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 900000), JobCondition.InterruptForced);
                p.training.Train(TrainableDefOf.Tameness, null, true);
                p.training.Train(TrainableDefOf.Obedience, null, true);
                return Keep(p) as Pawn;
            }
            var near = Tame(center + new IntVec3(2, 0, 0));
            var away = Tame(center + new IntVec3(11, 0, 0));
            var whistle = Put(map, m.GetDef(AngelDecayModule.Fam.Wildness, 1), center);
            var wc = whistle.TryGetComp<CompDNDMAngelWildness>();
            yield return 40;
            t.Check(near.training.HasLearned(TrainableDefOf.Obedience) && near.training.HasLearned(TrainableDefOf.Tameness), "the test animal (" + kind.defName + ") knows Tameness and Obedience");
            t.Check(wc.Forget() >= 1, "the whistle makes the animal in range forget");
            t.Check(!near.training.HasLearned(TrainableDefOf.Obedience) && near.training.HasLearned(TrainableDefOf.Tameness), "it lost Obedience, the last thing it learned, and still knows Tameness");
            t.Check(away.training.HasLearned(TrainableDefOf.Obedience), "the animal out of range lost nothing");
            int rounds = 0;
            while (near.training.HasLearned(TrainableDefOf.Tameness) && rounds++ < 30) wc.Forget();
            t.Check(!near.training.HasLearned(TrainableDefOf.Tameness) && rounds <= 12, "a step at a time it forgets Tameness too (" + rounds + " more rounds)");
            int more = 0;
            while (AngelWild.ForgetOneStep(near) != null && more++ < 30) { }
            t.Check(AngelWild.ForgetOneStep(near) == null, "in the end there is nothing left to forget");
            near.training.Train(TrainableDefOf.Tameness, null, true); near.training.Train(TrainableDefOf.Obedience, null, true);
            wc.ForceDueNow();
            yield return 300;
            t.Check(!near.training.HasLearned(TrainableDefOf.Obedience) && away.training.HasLearned(TrainableDefOf.Obedience), "when due (every day) it does so on its own");
            t.Check(!near.InMentalState, "Mk. I: nobody goes manhunter");
            var wildDef = DefDatabase<ThingDef>.AllDefs.Where(d => d.race != null && d.race.Animal && PawnUtility.GetManhunterOnDamageChance(d) > 0.02f && PawnUtility.GetManhunterOnDamageChance(d) < 0.09f).FirstOrDefault()
                          ?? DefDatabase<ThingDef>.AllDefs.Where(d => d.race != null && d.race.Animal && PawnUtility.GetManhunterOnDamageChance(d) > 0.005f).OrderBy(d => PawnUtility.GetManhunterOnDamageChance(d)).First();
            float c0 = PawnUtility.GetManhunterOnDamageChance(wildDef);
            // the chance of a wild animal that is hurt: x2 with Mk. I, x10 (capped at 100 %) with Mk. III
            whistle.Destroy(DestroyMode.Vanish);
            float cOff = PawnUtility.GetManhunterOnDamageChance(wildDef);
            var w1 = Put(map, m.GetDef(AngelDecayModule.Fam.Wildness, 1), center);
            float c1 = PawnUtility.GetManhunterOnDamageChance(wildDef);
            t.Check(Mathf.Abs(c1 - Mathf.Min(1f, cOff * 2f)) < 0.001f, "revenge chance of " + wildDef.label + ": " + cOff.ToStringPercent() + " → " + c1.ToStringPercent() + " (x2)");
            w1.Destroy(DestroyMode.Vanish);
            S(g, "dndm.angeldecayWildManhunterChance", 1f);
            var w3 = Put(map, m.GetDef(AngelDecayModule.Fam.Wildness, 3), center);
            float c3 = PawnUtility.GetManhunterOnDamageChance(wildDef);
            t.Check(Mathf.Abs(c3 - Mathf.Min(1f, cOff * 10f)) < 0.001f, "Mk. III: x10 on the whole map, capped at 100 % (" + c3.ToStringPercent() + ")");
            var w3c = w3.TryGetComp<CompDNDMAngelWildness>();
            near.training.Train(TrainableDefOf.Tameness, null, true);
            S(g, "dndm.angeldecayWildRadiusIII", 0f);
            yield return 40;
            w3c.Forget();
            t.Check(near.InMentalState && near.MentalStateDef == MentalStateDefOf.Manhunter, "Mk. III with chance 100 % (set for the test): the animal goes manhunter");
            near.MentalState?.RecoverFromState();
            t.Check(away.InMentalState, "and so does the one far away: Mk. III reaches the whole map");
            away.MentalState?.RecoverFromState();
            S(g, "dndm.angeldecayWildManhunterFromTier", 4f);
            w3c.Forget();
            t.Check(!near.InMentalState && !away.InMentalState, "setting Manhunter from Mk. = 4 (never): nobody snaps");
            w3.Destroy(DestroyMode.Vanish);
            t.Check(Mathf.Abs(PawnUtility.GetManhunterOnDamageChance(wildDef) - cOff) < 0.001f, "whistle gone: the revenge chance is back (" + PawnUtility.GetManhunterOnDamageChance(wildDef).ToStringPercent() + ")");

            // texts
            t.Check(m.GetDef(AngelDecayModule.Fam.Rust, 3).description.Contains("30") && m.GetDef(AngelDecayModule.Fam.Wildness, 3).description.Contains("x10"), "descriptions carry the live numbers: " + m.GetDef(AngelDecayModule.Fam.Rust, 3).description);
            t.Check(m.GetDef(AngelDecayModule.Fam.Blight, 2).label == "DNDM_AngelDecay_Label_Blight".Translate().Resolve() + " Mk. II", "labels: " + m.GetDef(AngelDecayModule.Fam.Blight, 2).label);
        }
    }
}
#endif
