using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Keeps a GameCondition active on a map while a source (a building) stands (2.1, Angel's sky and Devil's fortune). The keeper
    /// starts the condition with a finite duration and pushes its end further out on every pulse of a source, so it never ends while
    /// the source stands; when the last source is gone (despawned, area stopped, pick changed) it ends the condition. It never touches
    /// a condition the game started itself: while the game's own condition of that def is active, the source waits.
    /// Nothing of the keeper is saved as a class of this mod: a source saves the uniqueIDs of the conditions it keeps (vanilla ints in
    /// its comp node) and adopts them again after loading. The conditions themselves are vanilla classes with a finite duration, so a
    /// save without the mod simply lets them run out.
    /// A key names the condition and, for psychic drones and suppressions, the gender: "ToxicFallout", "PsychicDrone|Female".
    /// </summary>
    public static class DNDMConditionKeeper
    {
        /// <summary>A kept condition whose sources have not pulsed for this long ends (switch-off rule, lost sources).</summary>
        public const int SweepTicks = 1000;
        /// <summary>A condition that failed to start (ended itself in Init, crashed) is not tried again for this long.</summary>
        public const int RetryTicks = 2500;
        /// <summary>A condition whose building is being replaced (tier change, gravship) waits this long for the new one before the sweep ends it.</summary>
        public const int GraceTicks = 750;

        public enum Result { None, Kept, Started, Waiting, Blocked, Failed }

        sealed class Kept
        {
            public GameCondition cond;
            public string key;
            public readonly Dictionary<Thing, int> sources = new Dictionary<Thing, int>();
            /// <summary>Until this tick a kept condition without sources is not ended (its building is being replaced).</summary>
            public int graceUntil = -1;
        }

        sealed class PerMap
        {
            public readonly List<Kept> kept = new List<Kept>();
            public readonly Dictionary<string, int> failedUntil = new Dictionary<string, int>();
        }

        static readonly ConditionalWeakTable<Map, PerMap> maps = new ConditionalWeakTable<Map, PerMap>();
        static readonly List<Map> known = new List<Map>();

        /// <summary>The condition the keeper is registering right now (the Devil's Sky Altar must not turn it away).</summary>
        public static GameCondition Starting { get; private set; }

        // nothing of a game that was left stays known (its maps are never despawned)
        static DNDMConditionKeeper() { DNDMAngel.GameReset += Reset; }

        /// <summary>Forgets every map (a new game or a load; tests use it to stand for a load: the sources then adopt their saved ids).</summary>
        public static void Reset()
        {
            maps.Clear();
            known.Clear();
            Starting = null;
        }

        static PerMap Of(Map map)
        {
            if (map == null) return null;
            return maps.GetValue(map, m => { known.RemoveAll(x => x == null || !Find.Maps.Contains(x)); known.Add(m); return new PerMap(); });
        }

        static bool TryOf(Map map, out PerMap pm)
        {
            pm = null;
            return map != null && maps.TryGetValue(map, out pm);
        }

        /// <summary>The finite duration the keeper keeps in front of a condition: longer than its fade in/out, at least a day.</summary>
        public static int KeepTicksFor(GameCondition c) => Mathf.Max(60000, (c?.TransitionTicks ?? 0) + 30000);

        static bool Active(Map map, GameCondition c) => c != null && map.gameConditionManager.ActiveConditions.Contains(c);

        /// <summary>
        /// One pulse of <paramref name="source"/>: keeps the condition of <paramref name="key"/> going (starts it when needed).
        /// <paramref name="adopt"/>: uniqueIDs the source kept before a load or tier change. <paramref name="setup"/> runs on a new
        /// condition before it is registered (drone level, flashstorm centre ...).
        /// </summary>
        public static Result Keep(Map map, string key, Thing source, IList<int> adopt, Action<GameCondition> setup, out GameCondition cond)
        {
            cond = null;
            var def = DNDMSkyLore.DefOf(key, out Gender gender);
            if (map == null || def == null || source == null) return Result.None;
            var pm = Of(map);
            int now = Find.TickManager.TicksGame;
            Kept k = pm.kept.FirstOrDefault(x => x.key == key);
            if (k != null && !Active(map, k.cond)) { pm.kept.Remove(k); k = null; }
            if (k == null && adopt != null)
            {
                foreach (int id in adopt)
                {
                    var c = map.gameConditionManager.ActiveConditions.FirstOrDefault(x => x.uniqueID == id && x.def == def);
                    if (c == null || pm.kept.Any(x => x.cond == c)) continue;
                    k = new Kept { cond = c, key = key };
                    pm.kept.Add(k);
                    break;
                }
            }
            Result res = Result.Kept;
            if (k == null)
            {
                if (pm.failedUntil.TryGetValue(key, out int until) && until > now) return Result.Failed;
                var theirs = map.gameConditionManager.GetActiveCondition(def);
                if (theirs != null) { cond = theirs; return Result.Waiting; }
                if (!DNDMSkyLore.Applicable(def, map)) return Result.Blocked;
                foreach (var other in ActiveOn(map))
                    if (!def.CanCoexistWith(other.def) || !other.def.CanCoexistWith(def)) { cond = other; return Result.Blocked; }
                GameCondition made;
                try
                {
                    made = GameConditionMaker.MakeCondition(def, 60000);
                    DNDMSkyLore.SetGender(made, gender);
                    setup?.Invoke(made);
                    Starting = made;
                    try { map.gameConditionManager.RegisterCondition(made); }
                    finally { Starting = null; }
                }
                catch (Exception e)
                {
                    pm.failedUntil[key] = now + RetryTicks * 24;
                    OtherMods.Once("keeper " + def.defName, "Could not start the condition " + def.defName + " on " + map + ": " + e.Message);
                    return Result.Failed;
                }
                if (!Active(map, made)) { pm.failedUntil[key] = now + RetryTicks; return Result.Failed; }
                k = new Kept { cond = made, key = key };
                pm.kept.Add(k);
                res = Result.Started;
            }
            try { k.cond.TicksLeft = KeepTicksFor(k.cond); } catch (Exception) { }
            k.sources[source] = now;
            k.graceUntil = -1;
            cond = k.cond;
            return res;
        }

        /// <summary>
        /// A source that saved the uniqueIDs of its conditions takes them back at once: after a load (from PostSpawnSetup, before any
        /// building of the map pulses) or as the new building of a tier change. Conditions that are no longer active are skipped; one that
        /// matches none of <paramref name="keys"/> is adopted under its own key, so the source's next pulse ends it like any dropped pick.
        /// From then on the keeper owns them (the Devil's Sky Altar leaves them alone) and its sweep and release work from the first tick.
        /// </summary>
        public static int Adopt(Map map, Thing source, IEnumerable<string> keys, IList<int> ids)
        {
            if (map == null || source == null || ids == null || ids.Count == 0) return 0;
            var pm = Of(map);
            int now = Find.TickManager?.TicksGame ?? 0;
            var keyList = keys?.Where(k => !k.NullOrEmpty()).ToList() ?? new List<string>();
            int n = 0;
            foreach (int id in ids)
            {
                var c = map.gameConditionManager.ActiveConditions.FirstOrDefault(x => x.uniqueID == id);
                if (c == null) continue;
                var k = pm.kept.FirstOrDefault(x => x.cond == c);
                if (k == null)
                {
                    string key = keyList.FirstOrDefault(x => DNDMSkyLore.Matches(x, c)) ?? DNDMSkyLore.KeyOf(c);
                    if (key == null) continue;
                    if (pm.kept.Any(x => x.key == key && x.cond != c && Active(map, x.cond))) continue;   // that key is kept by another condition already
                    pm.kept.RemoveAll(x => x.key == key);
                    k = new Kept { cond = c, key = key };
                    pm.kept.Add(k);
                }
                k.sources[source] = now;
                k.graceUntil = -1;
                n++;
            }
            return n;
        }

        static IEnumerable<GameCondition> ActiveOn(Map map)
        {
            foreach (var c in map.gameConditionManager.ActiveConditions) yield return c;
            var w = Find.World?.gameConditionManager;
            if (w != null) foreach (var c in w.ActiveConditions) if (c.CanApplyOnMap(map)) yield return c;
        }

        /// <summary>The uniqueIDs of the conditions <paramref name="source"/> keeps on <paramref name="map"/> (saved by the source).</summary>
        public static List<int> IdsOf(Map map, Thing source)
        {
            var r = new List<int>();
            if (!TryOf(map, out var pm)) return r;
            foreach (var k in pm.kept) if (k.sources.ContainsKey(source) && k.cond != null) r.Add(k.cond.uniqueID);
            return r;
        }

        /// <summary>
        /// <paramref name="source"/> no longer keeps anything except <paramref name="keep"/> (null = nothing). Conditions without any
        /// source left end now, unless <paramref name="endNow"/> is false (a tier change: the new building adopts them at once in
        /// CopyTierStateFrom; until then, for <see cref="GraceTicks"/>, the sweep leaves them alone).
        /// </summary>
        public static void Release(Map map, Thing source, ICollection<string> keep = null, bool endNow = true)
        {
            if (!TryOf(map, out var pm)) return;
            int now = Find.TickManager?.TicksGame ?? 0;
            for (int i = pm.kept.Count - 1; i >= 0; i--)
            {
                var k = pm.kept[i];
                if (keep != null && keep.Contains(k.key)) continue;
                if (!k.sources.Remove(source)) continue;
                if (k.sources.Count > 0) continue;
                if (endNow) { pm.kept.RemoveAt(i); End(map, k.cond); }
                else k.graceUntil = now + GraceTicks;
            }
        }

        /// <summary>The fewest ticks a kept condition has left after every condition tick of its map (<see cref="Hold"/>).</summary>
        public const int HoldTicks = 2 * DNDMSkyMaps.Interval;

        /// <summary>
        /// After every condition tick of a map: a kept condition never runs out between two pulses of its sources. Some conditions cut
        /// their own time short (an aurora in daylight or under an always-dark sky sets its ticks left to its fade-out, about 200 ticks,
        /// on every tick): without this they ended before the next pulse, and the keeper started a new one with a new uniqueID every
        /// 250 ticks (an "is ending" message each time, nothing a save could adopt). Only lifts to <see cref="HoldTicks"/>; the
        /// pulses keep the long duration in front, and the sweep still ends what lost its sources. Permanent conditions are left alone.
        /// </summary>
        public static void Hold(Map map)
        {
            if (!TryOf(map, out var pm) || pm.kept.Count == 0) return;
            for (int i = 0; i < pm.kept.Count; i++)
            {
                var c = pm.kept[i].cond;
                if (c == null || c.Permanent || !Active(map, c)) continue;
                if (c.TicksLeft < HoldTicks) c.TicksLeft = HoldTicks;
            }
        }

        /// <summary>Every few hundred ticks per map: ends kept conditions whose sources are gone or stopped pulsing.</summary>
        public static void Sweep(Map map)
        {
            if (!TryOf(map, out var pm) || pm.kept.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            for (int i = pm.kept.Count - 1; i >= 0; i--)
            {
                var k = pm.kept[i];
                if (!Active(map, k.cond)) { pm.kept.RemoveAt(i); continue; }
                foreach (var s in k.sources.Keys.ToList())
                {
                    int last = k.sources[s];
                    if (s == null || s.Destroyed || !s.Spawned || s.Map != map || last > now || now - last > SweepTicks) k.sources.Remove(s);
                }
                if (k.sources.Count == 0)
                {
                    if (k.graceUntil >= 0 && now < k.graceUntil && k.graceUntil - now <= GraceTicks) continue;   // its building is being replaced
                    pm.kept.RemoveAt(i); End(map, k.cond);
                }
            }
        }

        static void End(Map map, GameCondition c)
        {
            if (c == null || !Active(map, c)) return;
            try { c.End(); }
            catch (Exception e)
            {
                OtherMods.Once("keeperend " + c.def?.defName, "Ending " + c.def?.defName + " failed: " + e.Message);
                map.gameConditionManager.ActiveConditions.Remove(c);
            }
        }

        /// <summary>True when the keeper started or adopted this condition (on any map).</summary>
        public static bool Owned(GameCondition c)
        {
            if (c == null) return false;
            if (c == Starting) return true;
            foreach (var m in known)
                if (m != null && maps.TryGetValue(m, out var pm) && pm.kept.Any(k => k.cond == c)) return true;
            return false;
        }

        /// <summary>Number of conditions the keeper holds on a map (tests, diagnosis).</summary>
        public static int Count(Map map) => TryOf(map, out var pm) ? pm.kept.Count : 0;

        /// <summary>Forgets a map's retry timers (tests: a condition that failed may be tried again at once).</summary>
        public static void ForgetFailures(Map map) { if (TryOf(map, out var pm)) pm.failedUntil.Clear(); }
    }

    /// <summary>
    /// What the Angel's and Devil's sky buildings know about conditions and weather: which conditions can be kept, which are harmful,
    /// which are good, which weathers the Storm Bell can force; keys and labels. Everything is found at runtime (vanilla, DLC, mods).
    /// </summary>
    public static class DNDMSkyLore
    {
        /// <summary>Conditions that never go on a list: the end of the world, ones that end themselves at once or need their quest/site.</summary>
        static readonly HashSet<string> deniedDefs = new HashSet<string> { "Planetkiller", "PsychicDroner", "ClimateCycle" };
        static readonly string[] deniedClasses =
        {
            "RimWorld.GameCondition_Planetkiller", "RimWorld.GameCondition_LavaFlow", "RimWorld.GameCondition_Drought",
            "RimWorld.GameCondition_UnnaturalHeat", "RimWorld.GameCondition_HateChantDrone",
        };
        static readonly string[] harmfulClasses =
        {
            "RimWorld.GameCondition_ToxicFallout", "RimWorld.GameCondition_NoSunlight", "RimWorld.GameCondition_DisableElectricity",
            "RimWorld.GameCondition_PsychicSuppression", "RimWorld.GameCondition_HeatWave", "RimWorld.GameCondition_ColdSnap",
            "RimWorld.GameCondition_Flashstorm", "RimWorld.GameCondition_VolcanicWinter", "RimWorld.GameCondition_NoxiousHaze",
            "RimWorld.GameCondition_DeathPall", "RimWorld.GameCondition_GrayPall", "RimWorld.GameCondition_UnnaturalDarkness",
            "RimWorld.GameCondition_BloodRain", "RimWorld.GameCondition_HateChantDrone", "RimWorld.GameCondition_SmokeSpewer",
            "RimWorld.GameCondition_VolcanicAsh", "RimWorld.GameCondition_VolcanicDebrisShower", "RimWorld.GameCondition_LavaFlow",
            "RimWorld.GameCondition_Drought", "RimWorld.GameCondition_GillRot", "RimWorld.GameCondition_TemperatureOffset",
            "RimWorld.GameCondition_ForceWeather",
        };
        static List<Type> deniedTypes, harmfulTypes;

        static bool Is(Type t, ref List<Type> cache, string[] names)
        {
            if (cache == null)
            {
                cache = new List<Type>();
                foreach (var n in names) { var x = HarmonyLib.AccessTools.TypeByName(n); if (x != null) cache.Add(x); }
            }
            if (t == null) return false;
            for (int i = 0; i < cache.Count; i++) if (cache[i].IsAssignableFrom(t)) return true;
            return false;
        }

        /// <summary>The condition can go on a pick list (Weather Altar: every one; Sky Altar: the good ones).</summary>
        public static bool Offerable(GameConditionDef d)
            => d != null && d.conditionClass != null && !deniedDefs.Contains(d.defName) && !Is(d.conditionClass, ref deniedTypes, deniedClasses)
               && typeof(GameCondition).IsAssignableFrom(d.conditionClass) && !d.conditionClass.IsAbstract;

        static bool IsEmanation(GameConditionDef d) => d?.conditionClass != null && typeof(GameCondition_PsychicEmanation).IsAssignableFrom(d.conditionClass);
        static bool NeedsGender(GameConditionDef d) => d?.conditionClass != null
            && (typeof(GameCondition_PsychicEmanation).IsAssignableFrom(d.conditionClass) || typeof(GameCondition_PsychicSuppression).IsAssignableFrom(d.conditionClass));

        /// <summary>Bad for the colony: a negative or threat letter, a known harmful class, or a psychic drone.</summary>
        public static bool Harmful(GameConditionDef d)
        {
            if (d == null || deniedDefs.Contains(d.defName) && d.defName == "Planetkiller") return false;
            if (d.letterDef != null && (d.letterDef == LetterDefOf.NegativeEvent || d.letterDef == LetterDefOf.ThreatSmall || d.letterDef == LetterDefOf.ThreatBig)) return true;
            if (d.letterDef == LetterDefOf.PositiveEvent) return false;
            if (IsEmanation(d)) return d.defaultDroneLevel != PsychicDroneLevel.GoodMedium;
            return Is(d.conditionClass, ref harmfulTypes, harmfulClasses);
        }

        /// <summary>Good for the colony (a positive letter): aurora, psychic soothe, bioluminescent spores, mods' good skies.</summary>
        public static bool Good(GameConditionDef d) => Offerable(d) && d.letterDef == LetterDefOf.PositiveEvent;

        /// <summary>The same checks as GameCondition.CanApplyOnMap, for a def without an instance.</summary>
        public static bool Applicable(GameConditionDef d, Map map)
        {
            if (d == null || map == null) return false;
            if (map.generatorDef != null && map.generatorDef.isUnderground && !d.allowUnderground) return false;
            if (GameCondition.MapExcludedByFilter(d, map)) return false;
            if (ModsConfig.OdysseyActive && d.requireFish && (map.waterBodyTracker == null || !map.waterBodyTracker.AnyBodyContainsFish)) return false;
            return true;
        }

        /// <summary>Every key a list may offer, in label order; psychic drones and suppressions once per gender.</summary>
        public static IEnumerable<string> Keys(Func<GameConditionDef, bool> which)
        {
            foreach (var d in DefDatabase<GameConditionDef>.AllDefsListForReading.Where(x => Offerable(x) && which(x)).OrderBy(x => x.label ?? x.defName))
            {
                if (NeedsGender(d)) { yield return d.defName + "|Female"; yield return d.defName + "|Male"; }
                else yield return d.defName;
            }
        }

        public static GameConditionDef DefOf(string key, out Gender gender)
        {
            gender = Gender.None;
            if (key.NullOrEmpty()) return null;
            int bar = key.IndexOf('|');
            string n = bar < 0 ? key : key.Substring(0, bar);
            if (bar >= 0 && Enum.TryParse(key.Substring(bar + 1), out Gender g)) gender = g;
            return DefDatabase<GameConditionDef>.GetNamedSilentFail(n);
        }

        public static GameConditionDef DefOf(string key) => DefOf(key, out _);

        static Gender GenderOf(GameCondition c)
            => c is GameCondition_PsychicEmanation e ? e.gender : c is GameCondition_PsychicSuppression s ? s.gender : Gender.None;

        /// <summary>The key of a running condition ("ToxicFallout", "PsychicDrone|Female"); null for none.</summary>
        public static string KeyOf(GameCondition c)
        {
            if (c?.def == null) return null;
            if (!NeedsGender(c.def)) return c.def.defName;
            var g = GenderOf(c);
            return g == Gender.None ? c.def.defName : c.def.defName + "|" + g;
        }

        /// <summary>True when the running condition is what the key names (def, and the gender where the key has one).</summary>
        public static bool Matches(string key, GameCondition c)
        {
            if (c?.def == null || DefOf(key, out Gender g) != c.def) return false;
            return g == Gender.None || GenderOf(c) == g;
        }

        public static string Label(string key)
        {
            var d = DefOf(key, out Gender g);
            if (d == null) return "DNDM_Sky_None".Translate();
            string s = d.LabelCap;
            if (g != Gender.None) s += " (" + g.GetLabel() + ")";
            return s;
        }

        internal static void SetGender(GameCondition c, Gender g)
        {
            if (c == null) return;
            if (g == Gender.None && NeedsGender(c.def)) g = Rand.Bool ? Gender.Male : Gender.Female;
            if (c is GameCondition_PsychicEmanation e) e.gender = g;
            else if (c is GameCondition_PsychicSuppression s) s.gender = g;
        }

        // ---------------------------------------------------------------- weather
        static readonly HashSet<string> deniedWeather = new HashSet<string>
            { "Underground", "Undercave", "MetalHell", "Orbit", "UnnaturalDarkness_Stage1", "UnnaturalDarkness_Stage2", "UnnaturalFog", "BloodRain", "GrayPall" };

        /// <summary>Weathers the Storm Bell can force (vanilla, DLC, mods), without the ones that belong to a cave, space or a condition.</summary>
        public static IEnumerable<WeatherDef> Weathers()
            => DefDatabase<WeatherDef>.AllDefsListForReading
                .Where(w => !deniedWeather.Contains(w.defName) && w.defName.IndexOf("Underground", StringComparison.OrdinalIgnoreCase) < 0)
                .OrderBy(w => w.label ?? w.defName);

        /// <summary>The weather brings lightning strikes (one of its event makers makes WeatherEvent_LightningStrike).</summary>
        public static bool Stormy(WeatherDef w)
        {
            if (w?.eventMakers == null) return false;
            for (int i = 0; i < w.eventMakers.Count; i++)
                if (w.eventMakers[i].eventClass != null && typeof(WeatherEvent_LightningStrike).IsAssignableFrom(w.eventMakers[i].eventClass)) return true;
            return false;
        }

        /// <summary>Average ticks between the weather's own lightning strikes (1200 for the vanilla thunderstorms), 0 = none.</summary>
        public static float StrikeInterval(WeatherDef w)
        {
            if (w?.eventMakers == null) return 0f;
            foreach (var m in w.eventMakers)
                if (m.eventClass != null && typeof(WeatherEvent_LightningStrike).IsAssignableFrom(m.eventClass)) return Mathf.Max(1f, m.averageInterval);
            return 0f;
        }

        /// <summary>Strikes lightning on a cell (the vanilla strike: fire explosion radius 1.9, thunder, bolt).</summary>
        public static void Strike(Map map, IntVec3 c)
        {
            if (map == null || !c.IsValid || !c.InBounds(map)) return;
            map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningStrike(map, c));
            DNDMSkyMaps.Of(map).strikes++;
        }
    }
}
