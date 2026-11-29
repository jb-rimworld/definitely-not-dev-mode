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
    /// What the sky buildings of one map add up to right now (Angel's sky + Devil's fortune): the forced weather, the outdoor temperature
    /// offset, the leading lightning rod and storm bell, the strongest Sky Altar and Peace Pipe. Recomputed lazily at most every 250
    /// ticks (and at once after a building of these families appeared, left or changed its mode). Not saved: everything is derived
    /// from the buildings, only the lightning rod's timer restarts after a load.
    /// </summary>
    public sealed class DNDMSkyMaps
    {
        public const int Interval = 250;

        int tick = -99999;
        bool dirty = true;

        public WeatherDef forcedWeather;   // Storm Bell (or the Devil's clear sky), null = the game decides
        public Thing bellLeader;
        public int bellTier;
        public float tempOffset;           // Thermal Seal, °C
        public float coldOffset, hotOffset;
        public Thing rodLeader;
        public int rodTier;
        public float rodAccum;
        public Thing skyLeader;            // Devil's Sky Altar
        public int skyTier;
        public bool skyClear;
        public int pipeTier;               // Devil's Peace Pipe
        /// <summary>Lightning strikes this mod made on the map (tests, inspect).</summary>
        public int strikes;

        static readonly ConditionalWeakTable<Map, DNDMSkyMaps> table = new ConditionalWeakTable<Map, DNDMSkyMaps>();
        static Map lastMap;
        static DNDMSkyMaps lastState;

        // the maps of a game that was left must not stay referenced
        static DNDMSkyMaps() { DNDMAngel.GameReset += Reset; }

        /// <summary>Forgets every map (a new game or a load).</summary>
        public static void Reset()
        {
            table.Clear();
            lastMap = null;
            lastState = null;
        }

        /// <summary>The state object of a map, without refreshing it.</summary>
        public static DNDMSkyMaps Of(Map map)
        {
            if (map == null) return null;
            if (ReferenceEquals(map, lastMap)) return lastState;
            var s = table.GetValue(map, m => new DNDMSkyMaps());
            lastMap = map; lastState = s;
            return s;
        }

        /// <summary>The state of a map, refreshed when it is older than <see cref="Interval"/> ticks or marked dirty.</summary>
        public static DNDMSkyMaps Get(Map map)
        {
            var s = Of(map);
            if (s == null) return null;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (s.dirty || now - s.tick >= Interval || s.tick > now)
            {
                s.tick = now;
                s.dirty = false;
                try { s.Refresh(map); }
                catch (Exception e) { OtherMods.Once("skymaps", "Sky state refresh failed: " + e.Message); }
            }
            return s;
        }

        /// <summary>A building of these families appeared, left or changed mode: recompute on the next read.</summary>
        public static void Dirty(Map map) { var s = Of(map); if (s != null) s.dirty = true; }

        static Thing Best(Map map, ThingDef[] tiers, out int tier)
        {
            tier = 0;
            if (tiers == null) return null;
            for (int t = 3; t >= 1; t--)
            {
                var d = tiers[t - 1];
                if (d == null) continue;
                var th = DNDMAngel.Working(map, new[] { d }).FirstOrDefault();
                if (th != null) { tier = t; return th; }
            }
            return null;
        }

        void Refresh(Map map)
        {
            var sky = AngelSkyModule.Instance;
            var fo = FortuneModule.Instance;
            forcedWeather = null; bellLeader = null; bellTier = 0; tempOffset = 0f; coldOffset = 0f; hotOffset = 0f;
            rodLeader = null; rodTier = 0; skyLeader = null; skyTier = 0; skyClear = false; pipeTier = 0;
            if (sky != null && sky.Available && map.listerThings != null)
            {
                bellLeader = Best(map, sky.Defs(AngelSkyModule.Fam.StormBell), out bellTier);
                if (bellLeader?.TryGetComp<CompDNDMStormBell>() is CompDNDMStormBell bc) forcedWeather = bc.Weather;
                foreach (var t in DNDMAngel.Working(map, sky.Defs(AngelSkyModule.Fam.ThermalSeal)))
                {
                    var c = t.TryGetComp<CompDNDMThermalSeal>();
                    if (c == null) continue;
                    if (c.hot) hotOffset = Mathf.Max(hotOffset, sky.SealHot(c.Tier));
                    else coldOffset = Mathf.Max(coldOffset, sky.SealCold(c.Tier));
                }
                tempOffset = hotOffset - coldOffset;
                rodLeader = Best(map, sky.Defs(AngelSkyModule.Fam.LightningRod), out rodTier);
            }
            if (fo != null && map.listerThings != null)
            {
                skyLeader = Best(map, fo.Defs(FortuneModule.Fam.SkyAltar), out skyTier);
                foreach (var t in DNDMAngel.Working(map, fo.Defs(FortuneModule.Fam.SkyAltar)))
                    if (t.TryGetComp<CompDNDMSkyAltar>()?.clear == true) { skyClear = true; break; }
                Best(map, fo.Defs(FortuneModule.Fam.PeacePipe), out pipeTier);
                if (forcedWeather == null && skyClear && map.weatherDecider != null && map.weatherDecider.ClearWeatherAllowed) forcedWeather = WeatherDefOf.Clear;
            }
        }
    }
}
