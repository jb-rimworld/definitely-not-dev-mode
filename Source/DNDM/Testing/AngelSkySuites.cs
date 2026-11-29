#if JB_TESTS
// dndm.angelsky: area AngelSky (2.1): Weather Altar, Storm Bell, Thermal Seal, Lightning Rod and the shared condition keeper.
//   JBFramework/tools/jbmod <DNDM> test dndm.angelsky <label>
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
    /// <summary>Helpers both sky suites share: cleaning conditions, fires and the weather after a step.</summary>
    internal static class SkyTestKit
    {
        public static void EndAll(Map map, Func<GameCondition, bool> which)
        {
            foreach (var c in map.gameConditionManager.ActiveConditions.Where(which).ToList()) { c.suppressEndMessage = true; c.End(); }
            var w = Find.World.gameConditionManager;
            foreach (var c in w.ActiveConditions.Where(which).ToList()) { c.suppressEndMessage = true; c.End(); }
        }

        public static void Extinguish(Map map)
        {
            foreach (var f in map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList()) if (!f.Destroyed) f.Destroy();
        }

        public static GameCondition StartGames(Map map, string def, bool world = false)
        {
            var d = DefDatabase<GameConditionDef>.GetNamedSilentFail(def);
            if (d == null) return null;
            var c = GameConditionMaker.MakeCondition(d, 60000);
            (world ? Find.World.gameConditionManager : map.gameConditionManager).RegisterCondition(c);
            return c;
        }

        public static bool Active(Map map, GameCondition c) => c != null && (map.gameConditionManager.ActiveConditions.Contains(c) || Find.World.gameConditionManager.ActiveConditions.Contains(c));

        public static void Tick(Thing t) { foreach (var c in ((ThingWithComps)t).AllComps) c.CompTickRare(); }
    }

    sealed class AngelSkySuite : KitTestSuite
    {
        public override string Name => "dndm.angelsky";
        public override int MaxTicks => 30000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef S(string fam, int tier) => T("DNDM_AngelSky_" + fam + "_Mk" + KitTiers.Roman(tier));

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            var map = t.Map;
            var weather0 = map.weatherManager.curWeather;
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                SkyTestKit.Extinguish(map);
                DNDMSkyMaps.Dirty(map);
                if (map.weatherDecider.ForcedWeather == null) map.weatherManager.TransitionTo(weather0 ?? WeatherDefOf.Clear);
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = AngelSkyModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "AngelSky module registered");
            if (m == null) yield break;
            Calm(t, map);
            if (!Field(map, 16, 10, out var r)) { t.Check(false, "a free 16x10 area"); yield break; }
            Clear(map, r);

            // 0. defs: 4 families x 3 tiers in the Angel's tab, untradeable, with their comp ------------------------------------------
            var all = AngelSkyModule.FamName.SelectMany(f => new[] { S(f, 1), S(f, 2), S(f, 3) }).ToList();
            t.Check(all.All(d => d != null), "12 AngelSky defs (" + all.Count(d => d != null) + ")");
            t.Check(all.All(d => d == null || d.designationCategory == DNDMArchitect.Angels && d.tradeability == Tradeability.None),
                "all in the Angel's tab and untradeable");
            t.Check(all.All(d => d == null || d.GetModExtension<DNDMDefExtension>()?.category == "AngelSky"), "category AngelSky on every def");
            t.Check(S("WeatherAltar", 2)?.description?.Contains("2") == true, "Weather Altar Mk. II description names its 2 conditions");

            // 1. Weather Altar: keeps its pick, extends it, ends it when the pick changes or the altar goes -----------------------------
            SkyTestKit.EndAll(map, c => c.def.defName == "ColdSnap" || c.def.defName == "Eclipse" || c.def.defName == "ToxicFallout" || c.def.defName == "PsychicDrone");
            DNDMConditionKeeper.ForgetFailures(map);
            var alt1 = Keep(Put(map, S("WeatherAltar", 1), r.Min + new IntVec3(1, 0, 1)));
            var ac1 = alt1.TryGetComp<CompDNDMWeatherAltar>();
            t.Check(ac1 != null && ac1.Pick(0) == "ColdSnap", "a new Weather Altar keeps a cold snap until told otherwise (" + ac1?.Pick(0) + ")");
            yield return 260;   // one natural rare tick
            var snap = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.ColdSnap);
            t.Check(snap != null && DNDMConditionKeeper.Owned(snap), "Mk. I: the cold snap runs on the map and belongs to the keeper (" + snap?.def.defName + ")");
            int left0 = snap?.TicksLeft ?? 0;
            yield return 600;
            int left1 = snap?.TicksLeft ?? 0;
            t.Check(snap != null && SkyTestKit.Active(map, snap) && left1 >= left0 - 260, "it is extended on every pulse (ticks left " + left0 + " → " + left1 + " after 600 ticks)");
            t.Check(map.gameConditionManager.ActiveConditions.Count(c => c.def == GameConditionDefOf.ColdSnap) == 1, "exactly one cold snap");
            // a tier change (and a load: the same adoption by uniqueID) keeps the running condition instead of restarting it
            var swapped = KitTiers.Swap(alt1, S("WeatherAltar", 2));
            Keep(swapped);
            DNDMConditionKeeper.Sweep(map);   // the map's sweep may come before the new altar's first rare tick (review 2.1)
            t.Check(swapped != null && SkyTestKit.Active(map, snap) && DNDMConditionKeeper.Owned(snap),
                "tier change: the new altar takes the cold snap over at once, a sweep before its first pulse does not end it");
            if (swapped != null) { alt1 = swapped; ac1 = swapped.TryGetComp<CompDNDMWeatherAltar>(); SkyTestKit.Tick(swapped); }
            // a building being replaced: its conditions wait out the grace time without a source
            DNDMConditionKeeper.Release(map, alt1, null, endNow: false);
            DNDMConditionKeeper.Sweep(map);
            t.Check(SkyTestKit.Active(map, snap) && DNDMConditionKeeper.Owned(snap), "released for a replacement: the sweep leaves the cold snap alone during the grace time");
            SkyTestKit.Tick(alt1);
            t.Check(swapped != null && SkyTestKit.Active(map, snap) && DNDMConditionKeeper.Owned(snap) && map.gameConditionManager.ActiveConditions.Count(c => c.def == GameConditionDefOf.ColdSnap) == 1,
                "tier change Mk. I → II: the new altar adopts the running cold snap (same condition, no restart)");
            t.Check(map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Eclipse) is GameCondition e2 && DNDMConditionKeeper.Owned(e2), "Mk. II opens its second slot (default: eclipse)");
            ac1.SetPick(0, "PsychicDrone|Female");
            var drone = map.gameConditionManager.ActiveConditions.OfType<GameCondition_PsychicEmanation>().FirstOrDefault(c => c.def.defName == "PsychicDrone");
            t.Check(!SkyTestKit.Active(map, snap), "changing the pick ends the cold snap at once");
            t.Check(drone != null && drone.gender == Gender.Female && drone.level == PsychicDroneLevel.BadMedium, "the new pick: psychic drone, female, medium at Mk. II (" + drone?.gender + ", " + drone?.level + ")");
            var woman = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.gender == Gender.Female && p.GetStatValue(StatDefOf.PsychicSensitivity) > 0.1f);
            if (woman != null)
            {
                woman.needs?.mood?.thoughts?.situational?.Notify_SituationalThoughtsDirty();
                t.Check(ThoughtUtility_HasDrone(woman), "a woman of the colony feels the drone (" + woman.LabelShort + ")");
            }
            else t.Note("no psychically sensitive woman on the map: the drone's mood effect is not checked");
            Gone(alt1);
            t.Check(!SkyTestKit.Active(map, drone) && map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Eclipse) == null, "the altar is gone: the drone and the eclipse end at once");

            // Mk. II keeps two, and waits for the game's own condition
            var games = SkyTestKit.StartGames(map, "ToxicFallout");
            var alt2 = Keep(Put(map, S("WeatherAltar", 2), r.Min + new IntVec3(4, 0, 1)));
            var ac2 = alt2.TryGetComp<CompDNDMWeatherAltar>();
            ac2.SetPick(0, "Eclipse"); ac2.SetPick(1, "ToxicFallout");
            var ecl = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Eclipse);
            t.Check(ecl != null && DNDMConditionKeeper.Owned(ecl), "Mk. II slot 1: eclipse kept");
            t.Check(!DNDMConditionKeeper.Owned(games) && map.gameConditionManager.ActiveConditions.Count(c => c.def.defName == "ToxicFallout") == 1,
                "slot 2: the game's own toxic fallout runs, the altar waits instead of starting a second one");
            t.Check(ac2.CompInspectStringExtra().Contains("DNDM_Sky_StatusWaiting".Translate().ToString()), "the inspect line says it waits");
            games.suppressEndMessage = true; games.End();
            SkyTestKit.Tick(alt2);
            var tox = map.gameConditionManager.GetActiveCondition(DefDatabase<GameConditionDef>.GetNamed("ToxicFallout"));
            t.Check(tox != null && DNDMConditionKeeper.Owned(tox), "the game's fallout ended: the altar starts its own");
            alt2.TryGetComp<CompFlickable>().DoFlick();
            yield return 260 + DNDMConditionKeeper.SweepTicks + 260;
            t.Check(!SkyTestKit.Active(map, ecl) && !SkyTestKit.Active(map, tox), "switched off: both conditions end within the sweep time");
            Gone(alt2);

            // the keeper can start every condition on the list without an error
            int mark = t.Mark();
            var probe = Keep(Put(map, S("WeatherAltar", 3), r.Min + new IntVec3(8, 0, 1)));
            probe.TryGetComp<CompFlickable>().DoFlick();   // no pulses of its own while probing
            bool eclBefore = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Eclipse) != null;
            probe.TryGetComp<CompDNDMWeatherAltar>().SetPick(0, "Eclipse");
            t.Check(!eclBefore && map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Eclipse) == null,
                "a switched-off altar: picking a condition starts nothing (switch-off rule)");
            var skip = new HashSet<string> { "Flashstorm", "VolcanicDebris", "DeathPall", "BloodRain" };
            int started = 0, waited = 0, blocked = 0, failed = 0;
            var keys = DNDMSkyLore.Keys(d => true).Where(k => !skip.Contains(DNDMSkyLore.DefOf(k).defName)).ToList();
            foreach (var k in keys)
            {
                DNDMConditionKeeper.ForgetFailures(map);
                var res = DNDMConditionKeeper.Keep(map, k, probe, null, null, out var c);
                if (res == DNDMConditionKeeper.Result.Started) started++;
                else if (res == DNDMConditionKeeper.Result.Waiting) waited++;
                else if (res == DNDMConditionKeeper.Result.Blocked) blocked++;
                else failed++;
                yield return 2;
                DNDMConditionKeeper.Release(map, probe);
            }
            t.Note("keeper probe: " + keys.Count + " keys, started " + started + ", waited " + waited + ", blocked " + blocked + ", failed " + failed);
            t.Check(started >= keys.Count / 2, "most offered conditions start (" + started + " of " + keys.Count + ")");
            t.CheckNoRedErrors(mark, "starting and ending every offered condition");
            t.Check(DNDMConditionKeeper.Count(map) == 0, "nothing left behind by the probe (" + DNDMConditionKeeper.Count(map) + ")");
            Gone(probe);
            SkyTestKit.Extinguish(map);

            // 2. Storm Bell: forced weather, extra lightning at Mk. II, nothing once it is gone --------------------------------------------
            var storm = DefDatabase<WeatherDef>.GetNamed("RainyThunderstorm");
            var bell = Keep(Put(map, S("StormBell", 2), r.Min + new IntVec3(1, 0, 6)));
            var bc = bell.TryGetComp<CompDNDMStormBell>();
            t.Check(bc.Weather == storm, "default bell weather: rainy thunderstorm");
            SkyTestKit.Tick(bell);
            t.Check(map.weatherDecider.ForcedWeather == storm && map.weatherManager.curWeather == storm,
                "the bell forces the storm and the weather turns at once (forced " + map.weatherDecider.ForcedWeather?.defName + ", now " + map.weatherManager.curWeather?.defName + ")");
            g.Set("dndm.angelskyBellLightningII", 20f); Apply();
            int s0 = DNDMSkyMaps.Of(map).strikes;
            for (int i = 0; i < 6; i++) { yield return 250; SkyTestKit.Extinguish(map); }
            int s1 = DNDMSkyMaps.Of(map).strikes;
            t.Check(s1 - s0 >= 3, "Mk. II at x20: extra strikes near the colony's buildings (" + (s1 - s0) + " in 1,500 ticks; about 24 expected: 1,500 · 19 / 1,200)");
            bc.SetWeather(WeatherDefOf.Fog);
            SkyTestKit.Tick(bell);
            t.Check(map.weatherManager.curWeather == WeatherDefOf.Fog, "picking fog brings fog (" + map.weatherManager.curWeather?.defName + ")");
            int s2 = DNDMSkyMaps.Of(map).strikes;
            yield return 500;
            t.Check(DNDMSkyMaps.Of(map).strikes == s2, "no extra lightning without a storm");
            Gone(bell);
            t.Check(map.weatherDecider.ForcedWeather == null, "bell gone: nothing forces the weather any more");

            // 3. Thermal Seal: outdoor and seasonal temperature, cold and hot, strongest counts ------------------------------------------
            float o0 = map.mapTemperature.OutdoorTemp, se0 = map.mapTemperature.SeasonalTemp;
            var seal1 = Keep(Put(map, S("ThermalSeal", 1), r.Min + new IntVec3(4, 0, 6)));
            float o1 = map.mapTemperature.OutdoorTemp;
            t.Check(Mathf.Abs(o1 - (o0 - 10f)) < 0.6f, "cold Mk. I: outdoor " + o0.ToString("0.0") + " → " + o1.ToString("0.0") + " °C (−10)");
            t.Check(Mathf.Abs(map.mapTemperature.SeasonalTemp - (se0 - 10f)) < 0.6f, "seasonal temperature too (" + se0.ToString("0.0") + " → " + map.mapTemperature.SeasonalTemp.ToString("0.0") + ")");
            var outCell = r.Min + new IntVec3(10, 0, 8);
            map.roofGrid.SetRoof(outCell, null);
            yield return 130;   // outdoor rooms take the outdoor temperature every 120 ticks
            float cellT = GenTemperature.GetTemperatureForCell(outCell, map), oNow = map.mapTemperature.OutdoorTemp;
            t.Check(Mathf.Abs(cellT - oNow) < 0.6f && cellT < o0 - 8f, "an unroofed cell outside is that cold (" + cellT.ToString("0.0") + " °C, outdoor " + oNow.ToString("0.0") + ", without the seal about " + o0.ToString("0.0") + ")");
            o0 = oNow + 10f;   // the day moves on: new baseline
            var seal3 = Keep(Put(map, S("ThermalSeal", 3), r.Min + new IntVec3(5, 0, 6)));
            t.Check(Mathf.Abs(map.mapTemperature.OutdoorTemp - (o0 - 50f)) < 0.6f, "Mk. III next to it: the strongest cold counts (−50: " + map.mapTemperature.OutdoorTemp.ToString("0.0") + ")");
            seal1.TryGetComp<CompDNDMThermalSeal>().SetHot(true);
            t.Check(Mathf.Abs(map.mapTemperature.OutdoorTemp - (o0 - 50f + 10f)) < 0.6f, "Mk. I switched to hot: −50 + 10 (" + map.mapTemperature.OutdoorTemp.ToString("0.0") + ")");
            g.Set("dndm.angelskySealColdIII", 30f); Apply();
            t.Check(Mathf.Abs(map.mapTemperature.OutdoorTemp - (o0 - 30f + 10f)) < 0.6f, "setting Mk. III cold 30: −30 + 10 (" + map.mapTemperature.OutdoorTemp.ToString("0.0") + ")");
            Gone(seal1); Gone(seal3);
            t.Check(Mathf.Abs(map.mapTemperature.OutdoorTemp - o0) < 0.6f, "seals gone: back to " + o0.ToString("0.0") + " (" + map.mapTemperature.OutdoorTemp.ToString("0.0") + ")");

            // 4. Lightning Rod: strikes the home area in a storm, never on the rod, Mk. I spares pawns ---------------------------------
            var rodd = Keep(Put(map, S("LightningRod", 3), r.Min + new IntVec3(8, 0, 6)));
            var rc = rodd.TryGetComp<CompDNDMLightningRod>();
            map.weatherManager.TransitionTo(WeatherDefOf.Clear);
            DNDMSkyMaps.Dirty(map);
            int d0 = DNDMSkyMaps.Of(map).strikes;
            for (int i = 0; i < 6; i++) SkyTestKit.Tick(rodd);
            t.Check(DNDMSkyMaps.Of(map).strikes == d0 && !CompDNDMLightningRod.Wet(map), "dry weather: the rod waits");
            map.weatherManager.TransitionTo(storm);
            int w0 = DNDMSkyMaps.Of(map).strikes;
            for (int i = 0; i < 10; i++) { SkyTestKit.Tick(rodd); }   // 10 pulses = 2,500 ticks of rod time = 4 strikes at 0.25 h
            int w1 = DNDMSkyMaps.Of(map).strikes;
            t.Check(w1 - w0 == 4, "Mk. III in a storm: a strike every 0.25 h (" + (w1 - w0) + " strikes in 2,500 rod ticks)");
            var events = map.weatherManager.eventHandler.LiveEventsListForReading.OfType<WeatherEvent_LightningStrike>().Count();
            t.Check(events > 0, "the strikes are real weather events (" + events + " live)");
            var home = map.areaManager.Home;
            bool onRod = false, outside = false, homeOk = home != null && home.TrueCount > 0;
            for (int i = 0; i < 60; i++)
            {
                var c = rc.Target(map);
                if (!c.IsValid) continue;
                if (rodd.OccupiedRect().ExpandedBy(1).Contains(c)) onRod = true;
                if (homeOk && !home[c]) outside = true;
            }
            t.Check(!onRod, "60 targets: never on or next to the rod");
            t.Check(!homeOk || !outside, "every target is in the home area (" + (homeOk ? home.TrueCount + " home cells" : "no home area, fallback near buildings") + ")");
            Gone(rodd);
            var rod1 = Keep(Put(map, S("LightningRod", 1), r.Min + new IntVec3(9, 0, 6)));
            var rc1 = rod1.TryGetComp<CompDNDMLightningRod>();
            var near = new List<Pawn>();
            if (homeOk)
            {
                foreach (var c in home.ActiveCells.Where(x => !x.Roofed(map) && x.Standable(map)).Take(300).Where((x, i) => i % 15 == 0).Take(15))
                    near.Add(Colonist(map, c));
            }
            bool hitPawn = false;
            for (int i = 0; i < 80; i++)
            {
                var c = rc1.Target(map);
                if (c.IsValid && map.mapPawns.AllPawnsSpawned.Any(p => (p.Position - c).LengthHorizontalSquared <= 3.9f * 3.9f)) hitPawn = true;
            }
            t.Check(!hitPawn, "Mk. I never aims within 4 cells of a pawn (80 targets, " + near.Count + " extra colonists standing in the home area)");
            foreach (var p in near) Gone(p);
            Gone(rod1);
            SkyTestKit.Extinguish(map);

            // 5. switch-off rule: area off + "also stop" → the bell no longer forces weather ----------------------------------------
            var bell2 = Keep(Put(map, S("StormBell", 1), r.Min + new IntVec3(12, 0, 6)));
            DNDMSkyMaps.Dirty(map);
            t.Check(map.weatherDecider.ForcedWeather == storm, "a new bell forces the storm again");
            g.Section("angelsky", false);
            g.Set("dndm.offStopsStanding", true); Apply();
            DNDMSkyMaps.Dirty(map);
            t.Check(map.weatherDecider.ForcedWeather == null, "area off with \"also stop\": the bell stops forcing");
            g.Set("dndm.offStopsStanding", false); Apply();
            DNDMSkyMaps.Dirty(map);
            t.Check(map.weatherDecider.ForcedWeather == storm, "area off, standing ones keep working: forcing again");
            g.Section("angelsky", true); Apply();
            Gone(bell2);
        }

        static bool ThoughtUtility_HasDrone(Pawn p)
        {
            var tmp = new List<Thought>();
            p.needs.mood.thoughts.GetAllMoodThoughts(tmp);
            return tmp.Any(x => x.def.defName.StartsWith("PsychicDrone"));
        }
    }
}
#endif
