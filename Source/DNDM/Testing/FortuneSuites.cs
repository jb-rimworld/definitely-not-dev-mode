#if JB_TESTS
// dndm.fortune: area Fortune (2.1, Devil's): Fortune Altar, Sky Altar, Peace Pipe.
//   JBFramework/tools/jbmod <DNDM> test dndm.fortune <label>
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
    sealed class FortuneSuite : KitTestSuite
    {
        public override string Name => "dndm.fortune";
        public override int MaxTicks => 20000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef F(string fam, int tier) => T("DNDM_Fortune_" + fam + "_Mk" + KitTiers.Roman(tier));
        static readonly string[] Test = { "ToxicFallout", "HeatWave", "Eclipse", "SolarFlare", "ColdSnap", "Aurora" };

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
                SkyTestKit.EndAll(map, c => Test.Contains(c.def.defName) && !DNDMConditionKeeper.Owned(c));
                DNDMSkyMaps.Dirty(map);
                if (map.weatherDecider.ForcedWeather == null) map.weatherManager.TransitionTo(weather0 ?? WeatherDefOf.Clear);
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = FortuneModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "Fortune module registered");
            if (m == null) yield break;
            Calm(t, map);
            if (!Field(map, 14, 8, out var r)) { t.Check(false, "a free 14x8 area"); yield break; }
            Clear(map, r);
            SkyTestKit.EndAll(map, c => Test.Contains(c.def.defName));

            // 0. defs: 3 families x 3 tiers in the Devil's tab ----------------------------------------------------------------------
            var all = FortuneModule.FamName.SelectMany(f => new[] { F(f, 1), F(f, 2), F(f, 3) }).ToList();
            t.Check(all.All(d => d != null), "9 Fortune defs (" + all.Count(d => d != null) + ")");
            t.Check(all.All(d => d == null || d.designationCategory == DNDMArchitect.Devils && d.tradeability == Tradeability.None), "all in the Devil's tab and untradeable");

            // 1. Peace Pipe: threat points x0.5 / strongest counts / back to normal ---------------------------------------------------
            float p0 = StorytellerUtility.DefaultThreatPointsNow(map);
            var pipe1 = Keep(Put(map, F("PeacePipe", 1), r.Min + new IntVec3(1, 0, 1)));
            float p1 = StorytellerUtility.DefaultThreatPointsNow(map);
            t.Check(p0 > 0f && Mathf.Abs(p1 / p0 - 0.5f) < 0.01f, "Mk. I: threat points " + p0.ToString("0") + " → " + p1.ToString("0") + " (x0.5)");
            var pipe3 = Keep(Put(map, F("PeacePipe", 3), r.Min + new IntVec3(2, 0, 1)));
            float p3 = StorytellerUtility.DefaultThreatPointsNow(map);
            t.Check(Mathf.Abs(p3 / p0 - 0.1f) < 0.01f, "Mk. III next to it: the strongest counts (x" + (p3 / p0).ToString("0.###") + ")");
            var raid = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
            t.Check(raid.points < p0 * 0.5f, "a raid's parameters carry the smaller points (" + raid.points.ToString("0") + ")");
            g.Set("dndm.fortunePipeFactorIII", 0.3f); Apply();
            t.Check(Mathf.Abs(StorytellerUtility.DefaultThreatPointsNow(map) / p0 - 0.3f) < 0.01f, "setting Mk. III to x0.3 takes effect at once");
            Gone(pipe1); Gone(pipe3);
            t.Check(Mathf.Abs(StorytellerUtility.DefaultThreatPointsNow(map) - p0) < 0.5f, "pipes gone: points back to " + p0.ToString("0"));

            // 2. Fortune Altar: only good incidents, fires one, cooldown per tier ------------------------------------------------------
            var fa1 = Keep(Put(map, F("FortuneAltar", 1), r.Min + new IntVec3(1, 0, 4)));
            var fc1 = fa1.TryGetComp<CompDNDMFortuneAltar>();
            var avail = DNDMFortuneLore.Available(map, true);
            t.Note("good incidents now: " + string.Join(", ", avail.Select(d => d.defName)));
            t.Check(avail.Count >= 4, "several good incidents can happen now (" + avail.Count + ")");
            t.Check(!avail.Any(d => d.category == IncidentCategoryDefOf.ThreatBig || d.category == IncidentCategoryDefOf.ThreatSmall || d.defName == "RaidEnemy" || d.defName == "ShortCircuit" || d.defName == "ToxicFallout"
                                 || d.defName.StartsWith("GiveQuest_EndGame") || d.defName.StartsWith("MysteriousCargo")),
                "no threat, raid, short circuit, toxic fallout, end-game quest or mysterious cargo on the list");
            var pod = avail.FirstOrDefault(d => d.defName == "ResourcePodCrash") ?? avail.FirstOrDefault(d => d.defName == "AmbrosiaSprout") ?? avail.FirstOrDefault();
            int letters0 = Find.LetterStack.LettersListForReading.Count;
            int sky0 = map.listerThings.ThingsInGroup(ThingRequestGroup.ThingHolder).Count + map.listerThings.AllThings.Count(x => x is Skyfaller);
            bool fired = pod != null && fc1.TryFire(pod, out string why1);
            t.Check(fired, "Mk. I fires " + pod?.defName);
            int sky1 = map.listerThings.ThingsInGroup(ThingRequestGroup.ThingHolder).Count + map.listerThings.AllThings.Count(x => x is Skyfaller);
            t.Check(Find.LetterStack.LettersListForReading.Count > letters0 || sky1 > sky0, "it really happened (letters " + letters0 + " → " + Find.LetterStack.LettersListForReading.Count + ", pods " + sky0 + " → " + sky1 + ")");
            t.Check(!fc1.TryFire(pod, out string why2) && fc1.TicksLeft > GenDate.TicksPerDay * 2.9f, "a second call waits for the cooldown (" + why2 + ")");
            var fa3 = Keep(Put(map, F("FortuneAltar", 3), r.Min + new IntVec3(4, 0, 4)));
            var fc3 = fa3.TryGetComp<CompDNDMFortuneAltar>();
            bool a = fc3.TryFire(pod, out _), b = fc3.TryFire(pod, out string why3);
            t.Check(a && b, "Mk. III: no cooldown, two in a row (" + why3 + ")");
            var cmd = fa1.GetGizmos().OfType<Command_Action>().FirstOrDefault(x => x.defaultLabel == "DNDM_Fortune_Call".Translate().ToString());
            t.Check(cmd != null && cmd.Disabled, "the Mk. I gizmo is greyed out during the cooldown");
            // the off switch: Mk. III (no cooldown) refuses and greys out its gizmo while off, works again when on
            t.Check(Flick(fa3, false), "the Fortune Altar has an off switch");
            bool offFired = fc3.TryFire(pod, out string whyOff);
            var cmdOff = fa3.GetGizmos().OfType<Command_Action>().FirstOrDefault(x => x.defaultLabel == "DNDM_Fortune_Call".Translate().ToString());
            t.Check(!offFired && cmdOff != null && cmdOff.Disabled, "switched off: nothing fires (" + whyOff + "), the gizmo is greyed out");
            Flick(fa3, true);
            var cmdOn = fa3.GetGizmos().OfType<Command_Action>().FirstOrDefault(x => x.defaultLabel == "DNDM_Fortune_Call".Translate().ToString());
            t.Check(cmdOn != null && !cmdOn.Disabled && fc3.TryFire(pod, out _), "switched on again: the gizmo works and the altar fires");
            Gone(fa1); Gone(fa3);

            // 3. Sky Altar: keeps aurora + clear weather; Mk. II ends harmful ones; Mk. III turns them away ----------------------------
            DNDMConditionKeeper.ForgetFailures(map);
            var sk1 = Keep(Put(map, F("SkyAltar", 1), r.Min + new IntVec3(7, 0, 1)));
            var sc1 = sk1.TryGetComp<CompDNDMSkyAltar>();
            SkyTestKit.Tick(sk1);
            var aur = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Aurora);
            t.Check(aur != null && DNDMConditionKeeper.Owned(aur), "Mk. I keeps an aurora (" + aur?.def.defName + ")");
            t.Check(map.weatherDecider.ForcedWeather == WeatherDefOf.Clear || !map.weatherDecider.ClearWeatherAllowed,
                "clear weather is forced (" + map.weatherDecider.ForcedWeather?.defName + ")");
            t.Check(!map.weatherDecider.ClearWeatherAllowed || map.weatherManager.curWeather == WeatherDefOf.Clear, "and the weather turns clear at once (" + map.weatherManager.curWeather?.defName + ")");
            var tox = SkyTestKit.StartGames(map, "ToxicFallout");
            SkyTestKit.Tick(sk1);
            t.Check(SkyTestKit.Active(map, tox), "Mk. I leaves the game's toxic fallout alone");
            Gone(sk1);
            t.Check(!SkyTestKit.Active(map, aur), "altar gone: the aurora ends");

            var sk2 = Keep(Put(map, F("SkyAltar", 2), r.Min + new IntVec3(10, 0, 1)));
            var sc2 = sk2.TryGetComp<CompDNDMSkyAltar>();
            SkyTestKit.Tick(sk2);
            t.Check(!SkyTestKit.Active(map, tox), "Mk. II ends the toxic fallout on its map");
            var ecl = SkyTestKit.StartGames(map, "Eclipse", world: true);
            t.Check(SkyTestKit.Active(map, ecl), "Mk. II does not turn a new world-wide eclipse away");
            SkyTestKit.Tick(sk2);
            t.Check(!SkyTestKit.Active(map, ecl), "but ends it on its next pulse (world-wide conditions setting on)");
            sc2.spared.Add("HeatWave");
            var hw = SkyTestKit.StartGames(map, "HeatWave");
            SkyTestKit.Tick(sk2);
            t.Check(SkyTestKit.Active(map, hw), "a spared condition (heat wave) is left alone");
            hw.suppressEndMessage = true; hw.End();
            // the Angel's keep their own: a Weather Altar's cold snap survives the Devil's altar
            var wa = Keep(Put(map, T("DNDM_AngelSky_WeatherAltar_MkI"), r.Min + new IntVec3(1, 0, 6)));
            SkyTestKit.Tick(wa);
            var snap = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.ColdSnap);
            SkyTestKit.Tick(sk2);
            t.Check(snap != null && SkyTestKit.Active(map, snap), "an Angel's Weather Altar's cold snap is not ended (the player built both)");
            // after a load the keeper knows nothing until the altar takes its conditions back (review 2.1: the Sky Altar could pulse first)
            DNDMConditionKeeper.Reset();
            t.Check(snap != null && !DNDMConditionKeeper.Owned(snap), "keeper reset, as after a load: for the moment the cold snap belongs to nobody");
            SkyTestKit.Tick(sk2);
            t.Check(snap != null && SkyTestKit.Active(map, snap), "the Sky Altar Mk. II pulsing first still leaves the Weather Altar's saved cold snap alone");
            wa.TryGetComp<CompDNDMWeatherAltar>().PostSpawnSetup(true);   // what spawning after a load calls
            t.Check(snap != null && DNDMConditionKeeper.Owned(snap) && map.gameConditionManager.ActiveConditions.Count(c => c.def == GameConditionDefOf.ColdSnap) == 1,
                "spawning after the load, the altar takes the very same cold snap back");
            Gone(wa);
            t.Check(snap != null && !SkyTestKit.Active(map, snap), "removing the altar right after the load ends it at once (the keeper knows it again)");
            Gone(sk2);

            var sk3 = Keep(Put(map, F("SkyAltar", 3), r.Min + new IntVec3(10, 0, 4)));
            SkyTestKit.Tick(sk3);
            var hw3 = SkyTestKit.StartGames(map, "HeatWave");
            t.Check(hw3 != null && !SkyTestKit.Active(map, hw3), "Mk. III turns a new heat wave away the moment it starts");
            var flare = SkyTestKit.StartGames(map, "SolarFlare", world: true);
            t.Check(flare != null && !SkyTestKit.Active(map, flare), "and a world-wide solar flare that would reach its map");
            g.Set("dndm.fortuneSkyWorld", false); Apply();
            var flare2 = SkyTestKit.StartGames(map, "SolarFlare", world: true);
            t.Check(SkyTestKit.Active(map, flare2), "world-wide setting off: the world's flare stays");
            g.Set("dndm.fortuneSkyWorld", true); Apply();
            var aur3 = SkyTestKit.StartGames(map, "Aurora");
            t.Check(SkyTestKit.Active(map, aur3), "good conditions are never turned away");
            g.Set("dndm.fortuneSkyBlockFromTier", 4f); Apply();
            var hw4 = SkyTestKit.StartGames(map, "HeatWave");
            t.Check(SkyTestKit.Active(map, hw4), "blocking set to never: the heat wave starts");
            Gone(sk3);
            SkyTestKit.EndAll(map, c => Test.Contains(c.def.defName) && !DNDMConditionKeeper.Owned(c));
            yield return 30;
        }
    }
}
#endif
