#if JB_TESTS
// dndm.angelsave (explicit, two phases): the Angel's and Devil's fortune buildings that hold state survive a REAL save and load.
//   JBFramework/tools/jbmod DefinitelyNotDevMode saveload <label> --suites dndm.angelsave
// Phase 1 places working buildings: a Weather Altar Mk. II with two picked conditions (they start), a Storm Bell with a picked weather,
// a Thermal Seal set to hot, a Devil's Sky Altar Mk. I keeping an aurora (clear sky off, a spared condition), a Devil's Sky Altar Mk. II
// (it ends harmful conditions, but never the Angel's), a Smog Stack switched off with saved progress just below the next cell, a Trumpet
// and a Summoning Circle (timers), a Tithe Box (day marker), a Doom Altar on cooldown after one firing (and "by itself" on), a Spark
// Font (two timers) and, with Combat Extended, a Quartermaster (audited day). The facts go to a file.
// Phase 2 (after kit.saveload's real load): the same conditions run with the SAME uniqueIDs and belong to the keeper, the Sky Altar
// Mk. II leaves them alone while it still ends a new harmful condition of the game, every saved value came back, the effects run
// (temperature offset, forced weather, pollution), switching the Storm Bell off releases the weather and removing the Weather Altar
// ends its conditions within the grace time.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AngelSaveSuite : KitTestSuite
    {
        public override string Name => "dndm.angelsave";
        public override int MaxTicks => 12000;
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;

        static string ListFile => Path.Combine(Path.GetTempPath(), "dndm_angelsave.txt");   // same in both phases
        static ThingDef Tier(string prefix, string fam, int tier) => T(prefix + fam + "_Mk" + KitTiers.Roman(tier));
        static ThingDef Sky(string fam, int tier) => Tier("DNDM_AngelSky_", fam, tier);
        static ThingDef Fortune(string fam, int tier) => Tier("DNDM_Fortune_", fam, tier);
        static ThingDef Threat(string fam, int tier) => Tier("DNDM_AngelThreats_", fam, tier);

        const float SmogAcc = 0.98f;   // a Mk. II stack adds 8 x 250 / 60,000 = 0.033 per rare tick: the first one after switching on makes a cell

        public override IEnumerable<int> Run(TestContext t)
        {
            var it = t.Phase == 2 ? Load(t, t.Map) : Build(t, t.Map);
            foreach (var y in it) yield return y;
        }

        /// <summary>What a threat left on the map: new pawns not of the player, drop pods and other new things, new lords.</summary>
        sealed class Snap
        {
            readonly Map map;
            readonly HashSet<int> things;
            readonly HashSet<Lord> lords;
            public Snap(Map m)
            {
                map = m;
                things = new HashSet<int>(m.listerThings.AllThings.Select(x => x.thingIDNumber));
                lords = new HashSet<Lord>(m.lordManager.lords);
            }
            public int NewHostiles => map.mapPawns.AllPawnsSpawned.Count(p => !things.Contains(p.thingIDNumber) && p.Faction != Faction.OfPlayer);
            public void Clean()
            {
                for (int pass = 0; pass < 2; pass++)
                    foreach (var x in map.listerThings.AllThings.Where(x => !things.Contains(x.thingIDNumber)).ToList())
                    {
                        if (x.Destroyed || x.Faction == Faction.OfPlayer) continue;
                        if (x.def.category == ThingCategory.Plant || x.def.category == ThingCategory.Filth || x.def.category == ThingCategory.Mote) continue;
                        if (!x.def.destroyable) { if (x.Spawned) x.DeSpawn(); continue; }
                        Gone(x);
                    }
                foreach (var l in map.lordManager.lords.Where(l => !lords.Contains(l)).ToList()) map.lordManager.RemoveLord(l);
            }
        }

        // ------------------------------------------------------------------------------------------------------------------ phase 1
        IEnumerable<int> Build(TestContext t, Map map)
        {
            var facts = new List<string>();
            if (File.Exists(ListFile)) File.Delete(ListFile);
            t.Check(AngelSkyModule.Instance != null && FortuneModule.Instance != null && AngelThreatsModule.Instance != null, "phase 1: the Angel's sky, threats and fortune modules");
            Calm(t, map);
            if (!Field(map, 24, 10, out var r)) { t.Check(false, "phase 1: a free 24x10 field"); yield break; }
            Clear(map, r);
            map.roofGrid.SetRoof(r.CenterCell, null);
            foreach (var c in map.gameConditionManager.ActiveConditions.Where(c => c.def == GameConditionDefOf.ColdSnap || c.def == GameConditionDefOf.Eclipse
                         || c.def == GameConditionDefOf.Aurora || c.def.defName == "ToxicFallout").ToList()) { c.suppressEndMessage = true; c.End(); }
            DNDMConditionKeeper.ForgetFailures(map);
            IntVec3 At(int col, int row) => r.Min + new IntVec3(1 + col * 4, 0, row == 0 ? 1 : 6);

            // Doom Altar Mk. I: one firing (manhunters, else a raid), then everything it brought is cleaned away; the cooldown stays
            var doom = Put(map, Threat("DoomAltar", 1), At(0, 1));
            var dc = doom.TryGetComp<CompDNDMDoomAltar>();
            var snap = new Snap(map);
            bool fired = false;
            for (int i = 0; i < 4 && !fired; i++) fired = dc.Fire(IncidentDefOf.ManhunterPack, out _);
            for (int i = 0; i < 4 && !fired; i++) fired = dc.Fire(IncidentDefOf.RaidEnemy, out _);
            int hostiles = snap.NewHostiles;
            snap.Clean();
            t.Check(fired && dc.CooldownLeft > 2 * GenDate.TicksPerDay, "phase 1: the Doom Altar fired once (" + hostiles + " came, cleaned away) and cools down (" + dc.CooldownLeft + " ticks)");
            dc.auto = true;
            dc.nextAutoTick = Find.TickManager.TicksGame + AngelThreatsModule.Instance.DoomAutoTicks;
            yield return 1;

            // Weather Altar Mk. II: slot 1 eclipse, slot 2 cold snap (the defaults the other way round)
            var altar = Put(map, Sky("WeatherAltar", 2), At(0, 0));
            var ac = altar.TryGetComp<CompDNDMWeatherAltar>();
            ac.SetPick(0, "Eclipse");
            ac.SetPick(1, "ColdSnap");
            // Storm Bell Mk. I: fog; Thermal Seal Mk. II: hot
            var bell = Put(map, Sky("StormBell", 1), At(1, 0));
            bell.TryGetComp<CompDNDMStormBell>().SetWeather(WeatherDefOf.Fog);
            var seal = Put(map, Sky("ThermalSeal", 2), At(2, 0));
            seal.TryGetComp<CompDNDMThermalSeal>().SetHot(true);
            // Devil's Sky Altar Mk. I keeps the aurora (no clear sky, heat waves spared); Mk. II keeps nothing and ends harmful conditions
            var sky1 = Put(map, Fortune("SkyAltar", 1), At(3, 0));
            var s1 = sky1.TryGetComp<CompDNDMSkyAltar>();
            s1.clear = false;
            s1.spared.Add("HeatWave");
            var sky2 = Put(map, Fortune("SkyAltar", 2), At(4, 0));
            var s2 = sky2.TryGetComp<CompDNDMSkyAltar>();
            s2.clear = false;
            s2.SetGood("");
            DNDMSkyMaps.Dirty(map);
            // timers: Trumpet Mk. I, Summoning Circle Mk. I; Tithe Box Mk. I; Spark Font Mk. I
            var trumpet = Put(map, Threat("Trumpet", 1), At(1, 1));
            var summon = Put(map, Threat("Summoning", 1), At(2, 1));
            var tithe = Put(map, T("DNDM_AngelHome_Tithe_MkI"), At(3, 1));
            var spark = Put(map, T("DNDM_AngelDecay_Spark_MkI"), At(4, 1));
            if (spark != null)
            {
                SetField(spark.TryGetComp<CompDNDMAngelSpark>(), "lastEvent", Find.TickManager.TicksGame - 12345);
                SetField(spark.TryGetComp<CompDNDMAngelSpark>(), "fireLast", Find.TickManager.TicksGame - 23456);
            }
            // Smog Stack Mk. II (Biotech): switched off, progress just below the next polluted cell
            Thing smog = null;
            var smogDef = T("DNDM_AngelGenes_Smog_MkII");
            if (smogDef != null && ModsConfig.BiotechActive)
            {
                smog = Put(map, smogDef, At(5, 0));
                Flick(smog, false);
                SetField(smog.TryGetComp<CompDNDMAngelSmog>(), "acc", SmogAcc);
            }
            else t.Note("no Biotech: Smog Stack skipped");
            // Quartermaster (Combat Extended only)
            Thing qm = null;
            var qmDef = T("DNDM_AngelCE_Quartermaster_MkI");
            if (qmDef != null)
            {
                qm = Put(map, qmDef, At(5, 1));
                var qc = qm.TryGetComp<CompDNDMQuartermaster>();
                if (qc != null) qc.auditedDay = 4321;
            }
            else t.Note("no Combat Extended: Quartermaster skipped");

            yield return 260;   // the first natural rare tick of every building
            // the aurora cuts its own time to its fade-out in daylight: it must still run on, the same condition, between the pulses
            var aur0 = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Aurora);
            int gaps = 0, changes = 0;
            for (int i = 0; i < 520; i++)
            {
                yield return 1;
                var a = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Aurora);
                if (a == null) gaps++;
                else if (a != aur0) { changes++; aur0 = a; }
            }
            t.Check(aur0 != null && gaps == 0 && changes == 0, "phase 1: the Sky Altar's aurora runs on between its pulses, one condition all the time (sun glow "
                + GenCelestial.CurCelestialSunGlow(map).ToString("0.##") + "; ticks without an aurora " + gaps + ", restarts " + changes + ")");
            t.Note("phase 1 conditions: " + string.Join(", ", map.gameConditionManager.ActiveConditions.Select(c => c.def.defName + "#" + c.uniqueID + " left " + c.TicksLeft)));

            var eclipse = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Eclipse);
            var snapC = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.ColdSnap);
            var aurora = map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Aurora);
            t.Check(eclipse != null && snapC != null && DNDMConditionKeeper.Owned(eclipse) && DNDMConditionKeeper.Owned(snapC),
                "phase 1: the Weather Altar Mk. II keeps an eclipse and a cold snap (ids " + eclipse?.uniqueID + ", " + snapC?.uniqueID + ")");
            t.Check(ac.SavedKeeps(eclipse?.uniqueID ?? -9) && ac.SavedKeeps(snapC?.uniqueID ?? -9), "phase 1: the altar holds their uniqueIDs for the save");
            t.Check(aurora != null && DNDMConditionKeeper.Owned(aurora), "phase 1: the Sky Altar Mk. I keeps an aurora (id " + aurora?.uniqueID + ")");
            t.Check(s2.ended == 0, "phase 1: the Sky Altar Mk. II ended none of the Angel's conditions (" + s2.ended + ")");
            var st = DNDMSkyMaps.Get(map);
            t.Check(map.weatherDecider.ForcedWeather == WeatherDefOf.Fog && map.weatherManager.curWeather == WeatherDefOf.Fog,
                "phase 1: the Storm Bell forces fog (" + map.weatherManager.curWeather?.defName + ")");
            t.Check(Mathf.Abs(st.tempOffset - AngelSkyModule.Instance.SealHot(2)) < 0.01f, "phase 1: the Thermal Seal Mk. II adds +" + st.tempOffset.ToString("0.#") + " °C");
            if (eclipse == null || snapC == null || aurora == null) yield break;

            facts.Add("altar|" + altar.ThingID + "|" + eclipse.uniqueID + "|" + snapC.uniqueID);
            facts.Add("bell|" + bell.ThingID);
            facts.Add("seal|" + seal.ThingID);
            facts.Add("sky1|" + sky1.ThingID + "|" + aurora.uniqueID);
            facts.Add("sky2|" + sky2.ThingID);
            facts.Add("doom|" + doom.ThingID + "|" + dc.lastFireTick + "|" + dc.nextAutoTick);
            facts.Add("trumpet|" + trumpet.ThingID + "|" + trumpet.TryGetComp<CompDNDMTrumpet>().nextTick);
            facts.Add("summon|" + summon.ThingID + "|" + summon.TryGetComp<CompDNDMSummoning>().nextTick);
            if (tithe != null) facts.Add("tithe|" + tithe.ThingID + "|" + tithe.TryGetComp<CompDNDMTithe>().LastDay);
            if (spark != null)
            {
                var sc = spark.TryGetComp<CompDNDMAngelSpark>();
                facts.Add("spark|" + spark.ThingID + "|" + Field<int>(sc, "lastEvent") + "|" + Field<int>(sc, "fireLast"));
            }
            if (smog != null) facts.Add("smog|" + smog.ThingID + "|" + Field<float>(smog.TryGetComp<CompDNDMAngelSmog>(), "acc").ToString("R"));
            if (qm != null) facts.Add("qm|" + qm.ThingID + "|" + qm.TryGetComp<CompDNDMQuartermaster>()?.auditedDay);
            File.WriteAllLines(ListFile, facts);
            t.Note("phase 1 facts: " + string.Join("; ", facts));
            yield return 30;
        }

        // ------------------------------------------------------------------------------------------------------------------ phase 2
        IEnumerable<int> Load(TestContext t, Map map)
        {
            if (!File.Exists(ListFile)) { t.Check(false, "phase 2: the facts file of phase 1"); yield break; }
            var facts = File.ReadAllLines(ListFile).Select(l => l.Split('|')).ToDictionary(f => f[0], f => f);
            File.Delete(ListFile);
            t.Check(facts.Count >= 8, "phase 2: the facts of phase 1 (" + facts.Count + ")");
            Thing ById(string key) => facts.TryGetValue(key, out var f) ? map.listerThings.AllThings.FirstOrDefault(x => x.ThingID == f[1]) : null;
            int I(string key, int i) => int.Parse(facts[key][i]);
            GameCondition Cond(int id) => map.gameConditionManager.ActiveConditions.FirstOrDefault(c => c.uniqueID == id);
            var placed = new List<Thing>();
            int mark = t.Mark();
            string Conds() => string.Join(", ", map.gameConditionManager.ActiveConditions.Select(c => c.def.defName + "#" + c.uniqueID + (DNDMConditionKeeper.Owned(c) ? " kept" : "") + " left " + c.TicksLeft));
            t.Note("conditions after the load (tick " + Find.TickManager.TicksGame + ", sun glow " + GenCelestial.CurCelestialSunGlow(map).ToString("0.##") + "): " + Conds());

            try
            {
                // ---- the kept conditions: same uniqueIDs, owned by the keeper from the load on
                var altar = ById("altar");
                var ac = altar?.TryGetComp<CompDNDMWeatherAltar>();
                placed.Add(altar);
                t.Check(ac != null && ac.Pick(0) == "Eclipse" && ac.Pick(1) == "ColdSnap", "the Weather Altar is back with its picks (" + ac?.Pick(0) + ", " + ac?.Pick(1) + ")");
                var eclipse = Cond(I("altar", 2));
                var snapC = Cond(I("altar", 3));
                t.Check(eclipse?.def == GameConditionDefOf.Eclipse && snapC?.def == GameConditionDefOf.ColdSnap,
                    "the eclipse and the cold snap run with the same uniqueIDs (" + facts["altar"][2] + ", " + facts["altar"][3] + ")");
                t.Check(DNDMConditionKeeper.Owned(eclipse) && DNDMConditionKeeper.Owned(snapC), "and the keeper owns them from the load on (no pulse needed)");
                t.Check(map.gameConditionManager.ActiveConditions.Count(c => c.def == GameConditionDefOf.ColdSnap) == 1
                        && map.gameConditionManager.ActiveConditions.Count(c => c.def == GameConditionDefOf.Eclipse) == 1, "exactly one of each (nothing was started twice)");
                var sky1 = ById("sky1");
                var s1 = sky1?.TryGetComp<CompDNDMSkyAltar>();
                placed.Add(sky1);
                var aurora = Cond(I("sky1", 2));
                t.Check(s1 != null && s1.good == "Aurora" && !s1.clear && s1.spared.Contains("HeatWave"), "the Sky Altar Mk. I is back with its aurora, clear sky off and heat waves spared");
                t.Check(aurora?.def == GameConditionDefOf.Aurora && DNDMConditionKeeper.Owned(aurora), "its aurora runs with the same uniqueID and the keeper owns it (" + aurora?.uniqueID + ")");
                var sky2 = ById("sky2");
                var s2 = sky2?.TryGetComp<CompDNDMSkyAltar>();
                placed.Add(sky2);
                t.Check(s2 != null && s2.good == "" && !s2.clear, "the Sky Altar Mk. II is back (keeps nothing, no clear sky)");

                // ---- the other saved values, read before anything ticks
                var bell = ById("bell");
                var bc = bell?.TryGetComp<CompDNDMStormBell>();
                placed.Add(bell);
                t.Check(bc != null && bc.weather == "Fog", "the Storm Bell still rings for fog (" + bc?.weather + ")");
                var seal = ById("seal");
                var tc = seal?.TryGetComp<CompDNDMThermalSeal>();
                placed.Add(seal);
                t.Check(tc != null && tc.hot, "the Thermal Seal is still set to hot");
                var doom = ById("doom");
                var dc = doom?.TryGetComp<CompDNDMDoomAltar>();
                placed.Add(doom);
                t.Check(dc != null && dc.lastFireTick == I("doom", 2) && dc.nextAutoTick == I("doom", 3) && dc.auto,
                    "the Doom Altar's last firing, \"by itself\" and its next time came back (" + dc?.lastFireTick + ", " + dc?.auto + ", " + dc?.nextAutoTick + ")");
                var call = doom != null ? Gizmo(doom, "DNDM_AngelThreats_DoomCall".Translate()) : null;
                t.Check(dc != null && dc.CooldownLeft > GenDate.TicksPerDay && call != null && call.Disabled, "and it is still cooling down (" + dc?.CooldownLeft + " ticks, gizmo disabled " + call?.Disabled + ")");
                var trumpet = ById("trumpet");
                placed.Add(trumpet);
                t.Check(trumpet?.TryGetComp<CompDNDMTrumpet>()?.nextTick == I("trumpet", 2), "the Trumpet's next call came back (" + trumpet?.TryGetComp<CompDNDMTrumpet>()?.nextTick + ")");
                var summon = ById("summon");
                placed.Add(summon);
                t.Check(summon?.TryGetComp<CompDNDMSummoning>()?.nextTick == I("summon", 2), "the Summoning Circle's next summoning came back (" + summon?.TryGetComp<CompDNDMSummoning>()?.nextTick + ")");
                if (facts.ContainsKey("tithe"))
                {
                    var tithe = ById("tithe");
                    placed.Add(tithe);
                    int day = tithe?.TryGetComp<CompDNDMTithe>()?.LastDay ?? -99;
                    // a midnight between the two phases lets the box take its share and move the marker to that day
                    bool midnight = day == CompDNDMTithe.DayKey(map) && day != I("tithe", 2);
                    t.Check(day == I("tithe", 2) || midnight, "the Tithe Box's day marker came back (" + day + ", saved " + facts["tithe"][2] + (midnight ? ", a midnight passed" : "") + ")");
                }
                if (facts.ContainsKey("spark"))
                {
                    var spark = ById("spark");
                    placed.Add(spark);
                    var sc = spark?.TryGetComp<CompDNDMAngelSpark>();
                    t.Check(sc != null && Field<int>(sc, "lastEvent") == I("spark", 2) && Field<int>(sc, "fireLast") == I("spark", 3),
                        "the Spark Font's two timers came back (" + (sc == null ? "-" : Field<int>(sc, "lastEvent") + ", " + Field<int>(sc, "fireLast")) + ")");
                }
                if (facts.ContainsKey("qm"))
                {
                    var qm = ById("qm");
                    placed.Add(qm);
                    t.Check(qm?.TryGetComp<CompDNDMQuartermaster>()?.auditedDay.ToString() == facts["qm"][2], "the Quartermaster's audited day came back");
                }
                Thing smog = null;
                if (facts.ContainsKey("smog"))
                {
                    smog = ById("smog");
                    placed.Add(smog);
                    float acc = smog == null ? -9f : Field<float>(smog.TryGetComp<CompDNDMAngelSmog>(), "acc");
                    t.Check(Mathf.Abs(acc - float.Parse(facts["smog"][2])) < 1e-5f, "the Smog Stack's progress came back (" + acc.ToString("0.####") + ")");
                }

                // ---- the effects run
                var st = DNDMSkyMaps.Get(map);
                t.Check(map.weatherDecider.ForcedWeather == WeatherDefOf.Fog, "the Storm Bell forces fog again (" + map.weatherDecider.ForcedWeather?.defName + ")");
                float hot = AngelSkyModule.Instance.SealHot(2), cold = AngelSkyModule.Instance.SealCold(2);
                t.Check(Mathf.Abs(st.tempOffset - hot) < 0.01f, "the Thermal Seal's offset counts again (+" + st.tempOffset.ToString("0.#") + " °C)");
                if (tc != null)
                {
                    float o1 = map.mapTemperature.OutdoorTemp;
                    tc.SetHot(false);
                    float o2 = map.mapTemperature.OutdoorTemp;
                    tc.SetHot(true);
                    float o3 = map.mapTemperature.OutdoorTemp;
                    t.Check(Mathf.Abs(o1 - o2 - (hot + cold)) < 0.6f && Mathf.Abs(o3 - o1) < 0.6f,
                        "the outdoor temperature follows the seal (hot " + o1.ToString("0.0") + ", cold " + o2.ToString("0.0") + " °C: " + (o1 - o2).ToString("0.0") + " apart, " + (hot + cold).ToString("0") + " expected)");
                }
                int poll0 = map.pollutionGrid?.TotalPollution ?? 0;
                if (smog != null) Flick(smog, true);
                int ended0 = s2?.ended ?? 0;
                int gaps = 0;
                for (int i = 0; i < 520; i++)
                {
                    yield return 1;   // two rare ticks of everything: the altars pulse, the Sky Altar Mk. II looks for harmful conditions
                    if (!SkyTestKit.Active(map, aurora)) gaps++;
                }
                t.Check(Cond(I("altar", 2)) == eclipse && Cond(I("altar", 3)) == snapC && aurora != null && Cond(I("sky1", 2)) == aurora && gaps == 0,
                    "after two pulses: still the very same three conditions, the aurora without a gap (" + gaps + " ticks without, sun glow " + GenCelestial.CurCelestialSunGlow(map).ToString("0.##") + ")");
                t.Check(s2 != null && s2.ended == ended0, "the Sky Altar Mk. II ended none of them (" + s2?.ended + ")");
                t.Check(map.weatherManager.curWeather == WeatherDefOf.Fog, "the weather is fog (" + map.weatherManager.curWeather?.defName + ")");
                if (smog != null)
                {
                    float acc = Field<float>(smog.TryGetComp<CompDNDMAngelSmog>(), "acc");
                    int poll1 = map.pollutionGrid?.TotalPollution ?? 0;
                    t.Check(acc < SmogAcc && poll1 > poll0, "switched on, the Smog Stack goes on from its saved progress: a new polluted cell (" + poll0 + " → " + poll1 + ", progress " + acc.ToString("0.###") + ")");
                }
                // the Sky Altar Mk. II works after the load: the game's own toxic fallout ends at its next pulse
                var tox = SkyTestKit.StartGames(map, "ToxicFallout");
                var w = new Wait();
                foreach (var y in w.Until(() => !SkyTestKit.Active(map, tox), 600)) yield return y;
                t.Check(tox != null && w.Ok, "the Sky Altar Mk. II still ends a new harmful condition of the game (" + w.Ticks + " ticks)");

                // ---- switching the Storm Bell off releases the weather
                Flick(bell, false);
                foreach (var y in w.Until(() => map.weatherDecider.ForcedWeather == null, 300)) yield return y;
                t.Check(w.Ok, "Storm Bell switched off: nothing forces the weather any more (" + w.Ticks + " ticks)");

                // ---- removing the Weather Altar ends its conditions within the grace time; the Sky Altar's aurora stays
                altar?.Destroy(DestroyMode.Deconstruct);
                foreach (var y in w.Until(() => !SkyTestKit.Active(map, eclipse) && !SkyTestKit.Active(map, snapC), DNDMConditionKeeper.GraceTicks + DNDMSkyMaps.Interval)) yield return y;
                t.Check(w.Ok, "the Weather Altar deconstructed: the eclipse and the cold snap end (" + w.Ticks + " ticks, grace " + DNDMConditionKeeper.GraceTicks + ")");
                t.Check(SkyTestKit.Active(map, aurora), "the Sky Altar's aurora stays");
                Gone(sky1);
                t.Check(!SkyTestKit.Active(map, aurora), "Sky Altar Mk. I gone: its aurora ends at once");
                t.CheckNoRedErrors(mark, "phase 2 of the Angel's save round trip");
            }
            finally
            {
                foreach (var x in placed) Gone(x);
                SkyTestKit.Extinguish(map);
                DNDMSkyMaps.Dirty(map);
            }
        }
    }
}
#endif
