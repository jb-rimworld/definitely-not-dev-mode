#if JB_TESTS
// In-game suite of the World rules (2.1): every rule changes what the game really does, only while the area is on, only for the right pawns.
//   jbmod <worktree> test dndm.worldrules,kit.smoke rules_1
using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class WorldRulesSuite : KitTestSuite
    {
        public override string Name => "dndm.worldrules";
        public override int MaxTicks => 9000;

        readonly List<Thing> made = new List<Thing>();
        T Keep<T>(T x) where T : Thing { if (x != null) made.Add(x); return x; }

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                WorldRulesModule.IgnoreSwitch = false;
                g.Restore();
                foreach (var x in made.AsEnumerable().Reverse()) Gone(x);
                made.Clear();
                if (TradeSession.Active) TradeSession.Close();
            }
        }

        static bool Near(float a, float b, float tol = 0.02f) => Mathf.Abs(a - b) <= Mathf.Max(0.0005f, Mathf.Abs(b) * tol);

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var map = t.Map;
            var m = WorldRulesModule.Instance;
            t.Check(m != null && DNDMRegistry.Modules.Contains(m), "the World rules module is registered");
            t.Check(!m.HasBuildables && !K.Current.SectionOn("worldrules"), "a rule area without buildings, off by default");
            t.Check(DNDMMod.K.Get("dndm.worldrulesWorkSpeed") == 1f && DNDMMod.K.Get("dndm.worldrulesMoodOffset") == 0f, "defaults: every factor 1, offsets 0");
            if (!Field(map, 30, 20, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            Calm(t, map);
            var col = Keep(Colonist(map, r.Min + new IntVec3(4, 0, 4)));
            col.jobs.StopAll(); if (col.drafter != null) col.drafter.Drafted = true;
            var hostile = ConsoleKit.Hostile();
            var raider = hostile != null ? Keep(ConsoleKit.Member(map, hostile, r.Min + new IntVec3(10, 0, 4))) : null;
            t.Check(raider != null && raider.HostileTo(Faction.OfPlayer), "a hostile pawn for the enemy rule (" + (raider?.Faction?.def.defName ?? "none") + ")");
            if (raider != null) { raider.jobs.StopAll(); raider.mindState.duty = null; }
            var visitorFaction = ConsoleKit.Friendly();
            var visitor = visitorFaction != null ? Keep(ConsoleKit.Member(map, visitorFaction, r.Min + new IntVec3(14, 0, 4))) : null;

            // ---------------------------------------------------------------- 1. off: nothing changes, whatever the numbers say
            var stats = new (string key, StatDef stat, bool lowers)[]
            {
                ("WorkSpeed", StatDefOf.WorkSpeedGlobal, false), ("ResearchSpeed", StatDefOf.ResearchSpeed, false),
                ("LearningSpeed", StatDefOf.GlobalLearningFactor, false), ("MiningYield", StatDefOf.MiningYield, false),
                ("HarvestYield", StatDefOf.PlantHarvestYield, false), ("ButcheryYield", DefDatabase<StatDef>.GetNamed("ButcheryFleshEfficiency"), false),
                ("BuildSpeed", StatDefOf.ConstructionSpeed, false), ("MoveSpeed", StatDefOf.MoveSpeed, false),
                ("DamageColonists", StatDefOf.IncomingDamageFactor, false), ("HealSpeed", StatDefOf.InjuryHealingFactor, false),
                ("ImmunityGain", StatDefOf.ImmunityGainSpeed, false), ("PainTolerance", StatDefOf.PainShockThreshold, false),
                ("RestFallRate", StatDefOf.RestFallRateFactor, false), ("JoyFallRate", StatDefOf.JoyFallRateFactor, false),
            };
            var baseline = stats.ToDictionary(s => s.key, s => col.GetStatValue(s.stat, true, -1));
            float baseMech = DefDatabase<StatDef>.GetNamed("ButcheryMechanoidEfficiency") is StatDef bme ? col.GetStatValue(bme, true, -1) : 1f;
            foreach (var s in stats) g.Set("dndm.worldrules" + s.key, 2f);
            g.Set("dndm.worldrulesMoodOffset", 20f); g.Set("dndm.worldrulesBreakOffset", 0.1f);
            g.Set("dndm.worldrulesHungerRate", 2f); g.Set("dndm.worldrulesThreatPoints", 2f); g.Set("dndm.worldrulesPlantGrowth", 2f);
            g.Set("dndm.worldrulesBuyPrice", 2f); g.Set("dndm.worldrulesSellPrice", 0.5f); g.Set("dndm.worldrulesFoodRot", 4f);
            g.Set("dndm.worldrulesDamageEnemies", 2f);
            Apply();
            t.Check(!WorldRulesModule.Active, "area off: the rules are not active");
            t.Check(stats.All(s => Near(col.GetStatValue(s.stat, true, -1), baseline[s.key], 0.001f)), "area off: no stat of a colonist changed although every factor is 2");
            t.Check(Near(col.needs.food.FoodFallPerTick, col.needs.food.FoodFallPerTickAssumingCategory(col.needs.food.CurCategory), 0.001f), "area off: hunger untouched");

            // ---------------------------------------------------------------- 2. on: every stat rule multiplies
            // vanilla multiplies the global work speed into every work stat (construction, research, mining ...): so the work speed alone first,
            // then every other rule with the work speed at 1
            g.Section("worldrules", true);
            foreach (var s in stats) g.Set("dndm.worldrules" + s.key, s.key == "WorkSpeed" ? 2f : 1f);
            Apply();
            yield return 2;
            t.Check(WorldRulesModule.Active, "area on: the rules are active");
            float ws = col.GetStatValue(StatDefOf.WorkSpeedGlobal, true, -1);
            t.Check(Near(ws, baseline["WorkSpeed"] * 2f), "work speed x2: the global work speed stat doubles (" + baseline["WorkSpeed"].ToString("0.##") + " -> " + ws.ToString("0.##") + ")");
            float cs = col.GetStatValue(StatDefOf.ConstructionSpeed, true, -1);
            t.Check(Near(cs, baseline["BuildSpeed"] * 2f), "... and vanilla carries it into construction speed (" + baseline["BuildSpeed"].ToString("0.##") + " -> " + cs.ToString("0.##") + ")");
            foreach (var s in stats) g.Set("dndm.worldrules" + s.key, s.key == "WorkSpeed" ? 1f : 2f);
            Apply();
            yield return 2;
            var bad = new List<string>();
            foreach (var s in stats)
            {
                float v = col.GetStatValue(s.stat, true, -1);
                if (s.key == "WorkSpeed") { if (!Near(v, baseline[s.key])) bad.Add("WorkSpeed at 1 changed " + baseline[s.key].ToString("0.###") + " -> " + v.ToString("0.###")); continue; }
                // a stat's own maximum (or minimum) can stop the doubling: accept "doubled" or "at the limit"
                bool atMax = s.stat.maxValue < 9999f && v >= s.stat.maxValue - 0.0005f;
                // a baseline held up by the stat's minimum (a colonist with almost no skill: research 0.1) only shows the doubling of the
                // raw value below it, so anything at least the minimum and above it counts
                bool fromMin = baseline[s.key] <= s.stat.minValue + 0.0005f && v > baseline[s.key] + 0.0005f;
                if (!(Near(v, baseline[s.key] * 2f) || atMax || fromMin)) bad.Add(s.key + " " + baseline[s.key].ToString("0.###") + " -> " + v.ToString("0.###"));
            }
            t.Check(bad.Count == 0, "every colonist stat rule doubles its stat" + (bad.Count > 0 ? ": " + string.Join(", ", bad) : ""));
            var bm = DefDatabase<StatDef>.GetNamed("ButcheryMechanoidEfficiency");
            float vm = col.GetStatValue(bm, true, -1);
            t.Check(Near(vm, baseMech * 2f) || vm >= bm.maxValue - 0.0005f, "butchery yield also covers mechanoids (" + baseMech.ToString("0.##") + " -> " + vm.ToString("0.##") + ")");
            string expl = col.GetStatValue(StatDefOf.MoveSpeed, true, -1) > 0 ? StatDefOf.MoveSpeed.Worker.GetExplanationFull(StatRequest.For(col), StatDefOf.MoveSpeed.toStringNumberSense, col.GetStatValue(StatDefOf.MoveSpeed)) : "";
            t.Check(expl.Contains("World rules") && expl.Contains("x2"), "the stat explanation names the rule: \"World rules: x2\"");

            // who is not covered: animals, hostiles, visitors, prisoners
            if (raider != null)
                t.Check(Near(raider.GetStatValue(StatDefOf.WorkSpeedGlobal, true, -1), BaseOf(raider, StatDefOf.WorkSpeedGlobal)) && Near(raider.GetStatValue(StatDefOf.MoveSpeed, true, -1), BaseOf(raider, StatDefOf.MoveSpeed)), "a hostile pawn gets none of the colonist rules");
            if (visitor != null)
                t.Check(Near(visitor.GetStatValue(StatDefOf.MoveSpeed, true, -1), BaseOf(visitor, StatDefOf.MoveSpeed)) && Near(visitor.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1), BaseOf(visitor, StatDefOf.IncomingDamageFactor)), "a visitor of another faction is not touched either");
            var animal = Keep(ConsoleKit.Animal(map, "Muffalo", r.Min + new IntVec3(18, 0, 4), Faction.OfPlayer));
            if (animal != null)
                t.Check(Near(animal.GetStatValue(StatDefOf.MoveSpeed, true, -1), BaseOf(animal, StatDefOf.MoveSpeed)), "a colony animal is not touched");

            // ---------------------------------------------------------------- 3. enemies have their own slider
            if (raider != null)
            {
                float rb = BaseOf(raider, StatDefOf.IncomingDamageFactor);
                t.Check(Near(raider.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1), rb * 2f), "enemy damage: a raider takes x2 (" + rb.ToString("0.##") + " -> " + raider.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1).ToString("0.##") + ")");
                g.Set("dndm.worldrulesDamageEnemies", 0.5f); g.Set("dndm.worldrulesDamageColonists", 1f); Apply();
                t.Check(Near(raider.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1), rb * 0.5f) && Near(col.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1), baseline["DamageColonists"]), "the enemy slider moves only the enemies, the colonist slider only the colonists");
            }
            // real damage: the same cuts hurt the same colonist about twice as much at x2 (the game's damage has dice of its own,
            // so 24 cuts each: the exact doubling of the stat itself is checked above)
            g.Set("dndm.worldrulesDamageColonists", 1f); Apply();
            var c1 = Keep(Colonist(map, r.Min + new IntVec3(8, 0, 8)));
            c1.jobs.StopAll(); if (c1.drafter != null) c1.drafter.Drafted = true;
            float dmg1 = Cuts(c1, 24);
            g.Set("dndm.worldrulesDamageColonists", 2f); Apply();
            float dmg2 = Cuts(c1, 24);
            t.Check(dmg1 > 0.1f && dmg2 / dmg1 > 1.6f && dmg2 / dmg1 < 2.9f, "damage taken by colonists: 24 cuts of 4 do " + dmg1.ToString("0.#") + " in all at x1 and " + dmg2.ToString("0.#") + " at x2 (x" + (dmg2 / Mathf.Max(dmg1, 0.001f)).ToString("0.##") + ")");
            g.Set("dndm.worldrulesDamageColonists", 1f); Apply();
            if (raider != null)
            {
                g.Set("dndm.worldrulesDamageEnemies", 1f); Apply();
                float e1 = Cuts(raider, 24);
                g.Set("dndm.worldrulesDamageEnemies", 3f); Apply();
                float e3 = Cuts(raider, 24);
                t.Check(e1 > 0.1f && e3 / e1 > 2.3f && e3 / e1 < 3.8f, "damage taken by enemies: 24 cuts do " + e1.ToString("0.#") + " at x1 and " + e3.ToString("0.#") + " at x3 (x" + (e3 / Mathf.Max(e1, 0.001f)).ToString("0.##") + ")");
                g.Set("dndm.worldrulesDamageEnemies", 2f); Apply();
            }
            g.Set("dndm.worldrulesDamageColonists", 2f); Apply();

            // ---------------------------------------------------------------- 4. hunger (no stat: patch)
            var food = col.needs.food;
            float fall1 = FallOff(g, () => food.FoodFallPerTickAssumingCategory(HungerCategory.Fed), "dndm.worldrulesHungerRate");
            g.Set("dndm.worldrulesHungerRate", 2f); Apply();
            float fall2 = food.FoodFallPerTickAssumingCategory(HungerCategory.Fed);
            t.Check(fall1 > 0 && Near(fall2, fall1 * 2f, 0.01f), "hunger rate x2: food falls " + (fall2 / Mathf.Max(fall1, 1e-9f)).ToString("0.##") + " times as fast");
            if (raider != null && raider.needs?.food != null)
            {
                float rf = raider.needs.food.FoodFallPerTickAssumingCategory(HungerCategory.Fed);
                g.Set("dndm.worldrulesHungerRate", 1f); Apply();
                t.Check(Near(raider.needs.food.FoodFallPerTickAssumingCategory(HungerCategory.Fed), rf, 0.001f), "hunger of a hostile pawn is not touched");
                g.Set("dndm.worldrulesHungerRate", 2f); Apply();
            }

            // ---------------------------------------------------------------- 5. mood: one situational thought with the number itself
            var th = DefDatabase<ThoughtDef>.GetNamedSilentFail("DNDM_WorldRules_Mood");
            t.Check(th != null && th.IsSituational, "the mood thought exists and is situational (never saved)");
            g.Set("dndm.worldrulesMoodOffset", 0f); Apply();
            col.needs.mood.thoughts.situational.Notify_SituationalThoughtsDirty();
            float mood0 = col.needs.mood.thoughts.TotalMoodOffset();
            t.Check(!HasThought(col, th), "offset 0: no thought");
            g.Set("dndm.worldrulesMoodOffset", 20f); Apply();
            float mood1 = col.needs.mood.thoughts.TotalMoodOffset();
            t.Check(HasThought(col, th) && Near(mood1 - mood0, 20f, 0.001f), "mood +20: the thought is there and adds exactly 20 (" + mood0.ToString("0.#") + " -> " + mood1.ToString("0.#") + ")");
            g.Set("dndm.worldrulesMoodOffset", -35f); Apply();
            float mood2 = col.needs.mood.thoughts.TotalMoodOffset();
            t.Check(Near(mood2 - mood0, -35f, 0.001f), "mood -35: the same thought, now -35 (" + mood2.ToString("0.#") + ")");
            if (visitor != null)
                t.Check(!HasThought(visitor, th), "a visitor gets no mood thought");
            var statesBefore = col.needs.mood.thoughts.situational != null;
            g.Set("dndm.worldrulesMoodOffset", 20f); Apply();

            // break threshold: offset on the stat, and the breaker follows (the breaker reads the stat through a 5-tick cache: wait 6)
            float br = col.mindState.mentalBreaker.BreakThresholdMinor;
            g.Set("dndm.worldrulesBreakOffset", 0f); Apply();
            yield return 6;
            float br0 = col.mindState.mentalBreaker.BreakThresholdMinor;
            g.Set("dndm.worldrulesBreakOffset", 0.1f); Apply();
            yield return 6;
            float br1 = col.mindState.mentalBreaker.BreakThresholdMinor;
            t.Check(Near(br1 - br0, 0.1f, 0.01f) || br1 >= 0.99f, "break threshold +0.1: the breaker's minor threshold goes " + br0.ToString("0.###") + " -> " + br1.ToString("0.###"));
            g.Set("dndm.worldrulesBreakOffset", -0.1f); Apply();
            yield return 6;
            float br2 = col.mindState.mentalBreaker.BreakThresholdMinor;
            t.Check(br2 < br0 - 0.05f || br0 <= 0.11f, "break threshold -0.1: lower (" + br2.ToString("0.###") + ")");
            g.Set("dndm.worldrulesBreakOffset", 0.1f);

            // ---------------------------------------------------------------- 6. threat points
            g.Set("dndm.worldrulesThreatPoints", 1f); Apply();
            float tp1 = StorytellerUtility.DefaultThreatPointsNow(map);
            g.Set("dndm.worldrulesThreatPoints", 2f); Apply();
            float tp2 = StorytellerUtility.DefaultThreatPointsNow(map);
            t.Check(tp1 > 10f && Near(tp2, tp1 * 2f, 0.03f), "threat points x2: raid points " + tp1.ToString("0") + " -> " + tp2.ToString("0"));
            g.Set("dndm.worldrulesThreatPoints", 0.5f); Apply();
            float tp3 = StorytellerUtility.DefaultThreatPointsNow(map);
            t.Check(Near(tp3, tp1 * 0.5f, 0.03f), "threat points x0.5: " + tp3.ToString("0"));
            g.Set("dndm.worldrulesThreatPoints", 1f); Apply();

            // ---------------------------------------------------------------- 7. plants
            var plantDef = ThingDefOf.Plant_Potato;
            var cell = r.Min + new IntVec3(20, 0, 10);
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            var plant = Keep(GenSpawn.Spawn(plantDef, cell, map)) as Plant;
            plant.Growth = 0.2f;
            var lampDef = T("DNDM_Light_SunLampMkI");
            if (lampDef != null) Keep(Put(map, lampDef, cell + new IntVec3(1, 0, 1)));
            yield return 30;
            g.Set("dndm.worldrulesPlantGrowth", 1f); Apply();
            float gr1 = plant.GrowthRate;
            string why = "";
            if (gr1 <= 0.0001f)
            {
                // night or cold: light it and keep the temperature at the plant's best, or the ratio cannot show
                why = " (growth rate 0 at the moment: light " + plant.GrowthRateFactor_Light.ToString("0.##") + ", temperature " + plant.GrowthRateFactor_Temperature.ToString("0.##") + ", fertility " + plant.GrowthRateFactor_Fertility.ToString("0.##") + ")";
            }
            g.Set("dndm.worldrulesPlantGrowth", 3f); Apply();
            float gr3 = plant.GrowthRate;
            if (gr1 > 0.0001f) t.Check(Near(gr3, gr1 * 3f, 0.01f), "plant growth x3: rate " + gr1.ToString("0.###") + " -> " + gr3.ToString("0.###"));
            else t.Check(false, "plant growth could not be measured" + why);
            g.Set("dndm.worldrulesPlantGrowth", 0.25f); Apply();
            t.Check(gr1 <= 0.0001f || Near(plant.GrowthRate, gr1 * 0.25f, 0.01f), "plant growth x0.25 slows every plant");
            g.Set("dndm.worldrulesPlantGrowth", 1f); Apply();

            // ---------------------------------------------------------------- 8. food rot
            var mealCell = r.Min + new IntVec3(22, 0, 14);
            var meal = Keep(Drop(map, ThingDefOf.MealSimple, 1, mealCell));
            var rot = meal.TryGetComp<CompRottable>();
            float amb = meal.AmbientTemperature;
            float rate = GenTemperature.RotRateAtTemperature(amb);
            t.Note("meal at " + amb.ToString("0.#") + " °C, rot rate " + rate.ToString("0.##"));
            if (rate <= 0f)
            {
                // too cold for rot on this map: heat the cell's room by a roofed box is not possible here, so use the harness' own heater if there is one
                t.Check(false, "the test map is too cold for food to rot (" + amb.ToString("0.#") + " °C): cannot measure the rot rule");
            }
            else
            {
                g.Set("dndm.worldrulesFoodRot", 1f); Apply();
                rot.RotProgress = 0f; rot.CompTickRare(); float d1 = rot.RotProgress;
                g.Set("dndm.worldrulesFoodRot", 4f); Apply();
                rot.RotProgress = 0f; rot.CompTickRare(); float d4 = rot.RotProgress;
                g.Set("dndm.worldrulesFoodRot", 0.5f); Apply();
                rot.RotProgress = 0f; rot.CompTickRare(); float dh = rot.RotProgress;
                t.Check(d1 > 10f && Near(d4, d1 * 4f, 0.02f) && Near(dh, d1 * 0.5f, 0.02f), "food rot x4 / x0.5: 250 ticks add " + d1.ToString("0.#") + " / " + d4.ToString("0.#") + " / " + dh.ToString("0.#") + " rot ticks");
                // corpses are not food: a corpse rots at the normal speed whatever the rule says
                var dead = Keep(Colonist(map, r.Min + new IntVec3(24, 0, 14)));
                dead.Kill(null);
                var corpse = dead.Corpse;
                var crot = corpse?.GetComp<CompRottable>();
                if (crot != null)
                {
                    g.Set("dndm.worldrulesFoodRot", 1f); Apply();
                    crot.RotProgress = 0f; crot.CompTickRare(); float c1r = crot.RotProgress;
                    g.Set("dndm.worldrulesFoodRot", 4f); Apply();
                    crot.RotProgress = 0f; crot.CompTickRare(); float c4r = crot.RotProgress;
                    t.Check(c1r > 0f && Near(c4r, c1r, 0.01f), "food rot x4 leaves corpses alone (" + c1r.ToString("0.#") + " / " + c4r.ToString("0.#") + ")");
                    if (corpse != null) made.Add(corpse);
                }
                g.Set("dndm.worldrulesFoodRot", 1f); Apply();
            }
            g.Set("dndm.worldrulesFoodRot", 1f); Apply();

            // ---------------------------------------------------------------- 9. trade
            TradeShip ship = null;
            try
            {
                ship = new TradeShip(DefDatabase<TraderKindDef>.AllDefsListForReading.First(k => k.orbital && k.stockGenerators != null));
                TradeSession.trader = ship; TradeSession.playerNegotiator = col;
                var steel = Keep(Drop(map, ThingDefOf.Steel, 20, r.Min + new IntVec3(24, 0, 4)));
                var silver = Keep(Drop(map, ThingDefOf.Silver, 20, r.Min + new IntVec3(26, 0, 4)));
                float Price(Thing th2, TradeAction a)
                {
                    var tr = new Tradeable(th2, th2);
                    return tr.GetPriceFor(a);
                }
                g.Set("dndm.worldrulesBuyPrice", 1f); g.Set("dndm.worldrulesSellPrice", 1f); Apply();
                float b1 = Price(steel, TradeAction.PlayerBuys), s1 = Price(steel, TradeAction.PlayerSells), si1 = Price(silver, TradeAction.PlayerBuys);
                g.Set("dndm.worldrulesBuyPrice", 2f); g.Set("dndm.worldrulesSellPrice", 0.5f); Apply();
                float b2 = Price(steel, TradeAction.PlayerBuys), s2 = Price(steel, TradeAction.PlayerSells), si2 = Price(silver, TradeAction.PlayerBuys);
                t.Check(b1 > 0f && Near(b2, b1 * 2f, 0.01f), "buy price x2: steel " + b1.ToString("0.##") + " -> " + b2.ToString("0.##"));
                t.Check(s1 > 0f && Near(s2, s1 * 0.5f, 0.01f), "sell price x0.5: steel " + s1.ToString("0.##") + " -> " + s2.ToString("0.##"));
                t.Check(Near(si2, si1, 0.001f), "silver itself never changes its price (" + si1.ToString("0.##") + " -> " + si2.ToString("0.##") + ")");
                TradeSession.Close();
                t.Check(!TradeSession.Active, "no trade session left open");
            }
            finally { if (TradeSession.Active) TradeSession.Close(); }
            g.Set("dndm.worldrulesBuyPrice", 1f); g.Set("dndm.worldrulesSellPrice", 1f);

            // ---------------------------------------------------------------- 10. as intended: all 1 means nothing changes even with the area on
            foreach (var s in stats) g.Set("dndm.worldrules" + s.key, 1f);
            g.Set("dndm.worldrulesMoodOffset", 0f); g.Set("dndm.worldrulesBreakOffset", 0f); g.Set("dndm.worldrulesHungerRate", 1f);
            g.Set("dndm.worldrulesDamageEnemies", 1f); g.Set("dndm.worldrulesThreatPoints", 1f); g.Set("dndm.worldrulesPlantGrowth", 1f); g.Set("dndm.worldrulesFoodRot", 1f);
            Apply();
            yield return 2;
            t.Check(stats.All(s => Near(col.GetStatValue(s.stat, true, -1), baseline[s.key], 0.001f)), "area on but every factor 1: the game as it ships");
            float tpOn = StorytellerUtility.DefaultThreatPointsNow(map);
            bool moodOn = HasThought(col, th);
            g.Section("worldrules", false); Apply();
            float tpOff = StorytellerUtility.DefaultThreatPointsNow(map);
            g.Section("worldrules", true); Apply();
            t.Check(Near(tpOn, tpOff, 0.01f) && !moodOn, "... threat points and mood too (" + tpOn.ToString("0.#") + " = " + tpOff.ToString("0.#") + ")");

            // ---------------------------------------------------------------- 11. switching the area off puts everything back
            g.Set("dndm.worldrulesWorkSpeed", 3f); Apply();
            t.Check(Near(col.GetStatValue(StatDefOf.WorkSpeedGlobal, true, -1), baseline["WorkSpeed"] * 3f), "work speed x3 while the area is on");
            g.Section("worldrules", false); Apply();
            t.Check(!WorldRulesModule.Active && Near(col.GetStatValue(StatDefOf.WorkSpeedGlobal, true, -1), baseline["WorkSpeed"], 0.001f), "area off again: work speed back at " + baseline["WorkSpeed"].ToString("0.##"));
            g.Set("dndm.worldrulesWorkSpeed", 1f);
        }

        static float BaseOf(Pawn p, StatDef s)
        {
            bool was = WorldRulesModule.Active;
            WorldRulesModule.Active = false;
            try { s.Worker.TryClearCache(); return p.GetStatValue(s, true, -1); }
            finally { WorldRulesModule.Active = was; s.Worker.TryClearCache(); }
        }

        static float FallOff(SettingsGuard g, Func<float> read, string key)
        {
            g.Set(key, 1f); Apply();
            return read();
        }

        static bool HasThought(Pawn p, ThoughtDef def)
        {
            var list = new List<Thought>();
            p.needs?.mood?.thoughts?.GetAllMoodThoughts(list);
            return list.Any(x => x.def == def);
        }

        static void ClearWounds(Pawn p) { foreach (var h in p.health.hediffSet.hediffs.Where(h => h is Hediff_Injury || h.def == HediffDefOf.BloodLoss).ToList()) p.health.RemoveHediff(h); }

        /// <summary>Sum of the wounds that <paramref name="n"/> cuts of 4 on the torso make (wounds are removed after each).</summary>
        static float Cuts(Pawn p, int n)
        {
            // no armour: its deflection dice weigh more on small cuts than on big ones and bend the ratio (a raider's x1 vs x3 came out x3.9)
            p.apparel?.DestroyAll();
            float sum = 0f;
            for (int i = 0; i < n; i++)
            {
                var torso = p.health.hediffSet.GetNotMissingParts().First(x => x.def == BodyPartDefOf.Torso);
                p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 4f, 0f, -1f, null, torso));
                sum += p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
                ClearWounds(p);
            }
            return sum;
        }
    }
}
#endif
