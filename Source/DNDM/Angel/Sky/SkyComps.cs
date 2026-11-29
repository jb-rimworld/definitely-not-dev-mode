using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Comp properties of every sky family (Angel's sky, Devil's fortune); the comp class decides the family.</summary>
    public class CompProperties_DNDMSky : CompProperties
    {
        public CompProperties_DNDMSky() { compClass = typeof(CompDNDMWeatherAltar); }
    }

    /// <summary>
    /// Base of the sky comps: tier from the def, works only while spawned, the area works (switch-off rule) and the CompFlickable (if any)
    /// is on; one pulse every 250 ticks (tickerType Rare), fenced. Spawning, despawning and mode changes mark the map's sky state dirty.
    /// </summary>
    public abstract class CompDNDMSkyBase : ThingComp
    {
        public int Tier
        {
            get
            {
                int t = parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1;
                return t < 1 ? 1 : (t > 3 ? 3 : t);
            }
        }

        public bool Works => parent.Spawned && DNDMAreas.DefWorks(parent.def) && (parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            DNDMSkyMaps.Dirty(parent.Map);
            // after a load the keeper knows nothing: take the saved conditions back before any building of the map pulses, so the
            // Devil's Sky Altar leaves them alone and switching off / removing this building ends them from the first tick
            try { AdoptSaved(); }
            catch (Exception e) { OtherMods.Once("skyadopt " + parent.def.defName, parent.def.defName + " could not take its conditions back: " + e.Message); }
        }

        /// <summary>The uniqueIDs of the conditions this building kept (saved with it); null when it keeps none.</summary>
        protected virtual IList<int> SavedIds => null;
        /// <summary>The keys this building wants kept now (its picks).</summary>
        protected virtual IEnumerable<string> WantedKeys => Enumerable.Empty<string>();

        /// <summary>Hands the saved condition ids to the keeper (load, tier change). Returns how many were taken back.</summary>
        public int AdoptSaved()
        {
            var ids = SavedIds;
            if (!parent.Spawned || ids == null || ids.Count == 0) return 0;
            return DNDMConditionKeeper.Adopt(parent.Map, parent, WantedKeys, ids);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            DNDMSkyMaps.Dirty(map);
            try { Gone(map, mode); }
            catch (Exception e) { OtherMods.Once("skygone " + parent.def.defName, parent.def.defName + " cleanup failed: " + e.Message); }
        }

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            if (signal == CompFlickable.FlickedOnSignal || signal == CompFlickable.FlickedOffSignal) DNDMSkyMaps.Dirty(parent.Map);
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned) return;
            bool w = Works;
            try { if (w) Pulse(); else Idle(); }
            catch (Exception e) { OtherMods.Once("skypulse " + parent.def.defName, parent.def.defName + " failed: " + e.Message); }
        }

        /// <summary>Every 250 ticks while working.</summary>
        protected virtual void Pulse() { }
        /// <summary>Every 250 ticks while not working (switched off).</summary>
        protected virtual void Idle() { }
        /// <summary>The building left the map (destroyed, minified, tier change = <see cref="DestroyMode.WillReplace"/>).</summary>
        protected virtual void Gone(Map map, DestroyMode mode) { }

        protected string Stopped()
        {
            if (!DNDMAreas.DefWorks(parent.def)) return "DNDM_AngelAreaOffStopped".Translate();
            if (parent.TryGetComp<CompFlickable>() is CompFlickable f && !f.SwitchIsOn) return "DNDM_Sky_SwitchedOff".Translate();
            return null;
        }

        protected Texture2D Icon => parent.def.uiIcon ?? BaseContent.BadTex;
    }

    // ===================================================================================================================== Weather Altar
    /// <summary>
    /// Angel's Weather Altar: keeps one / two / three picked map conditions going for as long as it stands (any GameConditionDef that can
    /// run on a map: vanilla, DLC, mods). Psychic drones get the gender of the pick and a level by tier; a flashstorm is centred on the altar.
    /// </summary>
    public class CompDNDMWeatherAltar : CompDNDMSkyBase, IKitTierState
    {
        public List<string> picks = new List<string>();
        List<int> keptIds = new List<int>();
        [JBFramework.KitTransient("inspect line of the last pulse, filled again by the next pulse")] readonly List<DNDMConditionKeeper.Result> status = new List<DNDMConditionKeeper.Result>();
        [JBFramework.KitTransient("inspect line of the last pulse, filled again by the next pulse")] readonly List<GameCondition> statusCond = new List<GameCondition>();
        bool picksMade;

        int Slots => AngelSkyModule.Instance?.Slots(Tier) ?? Tier;

        public override void PostPostMake()
        {
            base.PostPostMake();
            EnsureDefaults();
        }

        void EnsureDefaults()
        {
            if (picksMade) return;
            picksMade = true;
            if (picks.Count == 0) picks.AddRange(AngelSkyModule.DefaultPicks.Where(k => DNDMSkyLore.DefOf(k) != null));
        }

        public string Pick(int slot) => slot >= 0 && slot < picks.Count ? picks[slot] : null;

        public void SetPick(int slot, string key)
        {
            while (picks.Count <= slot) picks.Add("");
            picks[slot] = key ?? "";
            picksMade = true;
            if (Works) Pulse();   // a switched-off altar starts nothing; it takes the pick up when it works again
        }

        protected override IList<int> SavedIds => keptIds;
        protected override IEnumerable<string> WantedKeys => ActiveKeys();

        /// <summary>True when this altar saved the condition of that uniqueID as one it keeps.</summary>
        public bool SavedKeeps(int conditionId) => keptIds != null && keptIds.Contains(conditionId);

        IEnumerable<string> ActiveKeys()
        {
            int n = Slots;
            var seen = new HashSet<string>();
            for (int i = 0; i < n && i < picks.Count; i++)
                if (!picks[i].NullOrEmpty() && seen.Add(picks[i])) yield return picks[i];
        }

        protected override void Pulse()
        {
            var map = parent.Map;
            var keys = ActiveKeys().ToList();
            DNDMConditionKeeper.Release(map, parent, keys);
            status.Clear(); statusCond.Clear();
            int n = Slots;
            for (int i = 0; i < n; i++)
            {
                string k = Pick(i);
                if (k.NullOrEmpty() || !keys.Contains(k) || picks.IndexOf(k) != i) { status.Add(DNDMConditionKeeper.Result.None); statusCond.Add(null); continue; }
                var r = DNDMConditionKeeper.Keep(map, k, parent, keptIds, Setup, out var c);
                status.Add(r); statusCond.Add(c);
            }
            keptIds = DNDMConditionKeeper.IdsOf(map, parent);
        }

        protected override void Idle()
        {
            status.Clear(); statusCond.Clear();
            DNDMConditionKeeper.Release(parent.Map, parent);
        }

        void Setup(GameCondition c)
        {
            int tier = Tier;
            if (c is GameCondition_PsychicEmanation e && e.level != PsychicDroneLevel.GoodMedium)
                e.level = tier >= 3 ? PsychicDroneLevel.BadHigh : tier == 2 ? PsychicDroneLevel.BadMedium : PsychicDroneLevel.BadLow;
            if (c is GameCondition_Flashstorm fs && (AngelSkyModule.Instance?.altarFlashstormHome ?? true))
                fs.centerLocation = new IntVec2(parent.Position.x, parent.Position.z);
        }

        protected override void Gone(Map map, DestroyMode mode) => DNDMConditionKeeper.Release(map, parent, null, mode != DestroyMode.WillReplace);

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            int n = Slots;
            for (int i = 0; i < n; i++)
            {
                int slot = i;
                yield return new Command_Action
                {
                    defaultLabel = "DNDM_AngelSky_AltarSlot".Translate(slot + 1, DNDMSkyLore.Label(Pick(slot))),
                    defaultDesc = "DNDM_AngelSky_AltarSlotDesc".Translate(),
                    icon = Icon,
                    action = () => Find.WindowStack.Add(new FloatMenu(Menu(slot))),
                };
            }
        }

        List<FloatMenuOption> Menu(int slot)
        {
            var list = new List<FloatMenuOption> { new FloatMenuOption("DNDM_Sky_None".Translate(), () => SetPick(slot, "")) };
            var map = parent.Map;
            foreach (var k in DNDMSkyLore.Keys(d => true))
            {
                var d = DNDMSkyLore.DefOf(k);
                string lab = DNDMSkyLore.Label(k) + (DNDMSkyLore.Harmful(d) ? "" : " (" + "DNDM_Sky_NotHarmful".Translate() + ")");
                if (map != null && !DNDMSkyLore.Applicable(d, map)) { list.Add(new FloatMenuOption(lab + " (" + "DNDM_Sky_NotHere".Translate() + ")", null)); continue; }
                string key = k;
                list.Add(new FloatMenuOption(lab, () => SetPick(slot, key)));
            }
            return list;
        }

        public override string CompInspectStringExtra()
        {
            var sb = new System.Text.StringBuilder();
            string off = Stopped();
            if (off != null) sb.Append(off);
            int n = Slots;
            for (int i = 0; i < n; i++)
            {
                if (sb.Length > 0) sb.AppendLine();
                string k = Pick(i);
                var r = i < status.Count ? status[i] : DNDMConditionKeeper.Result.None;
                var c = i < statusCond.Count ? statusCond[i] : null;
                sb.Append("DNDM_AngelSky_AltarLine".Translate(i + 1, DNDMSkyLore.Label(k), StatusText(r, c)));
            }
            return sb.ToString();
        }

        internal static string StatusText(DNDMConditionKeeper.Result r, GameCondition c)
        {
            switch (r)
            {
                case DNDMConditionKeeper.Result.Kept:
                case DNDMConditionKeeper.Result.Started: return "DNDM_Sky_StatusKept".Translate();
                case DNDMConditionKeeper.Result.Waiting: return "DNDM_Sky_StatusWaiting".Translate();
                case DNDMConditionKeeper.Result.Blocked: return c != null ? "DNDM_Sky_StatusBlockedBy".Translate(c.LabelCap) : "DNDM_Sky_StatusBlocked".Translate();
                case DNDMConditionKeeper.Result.Failed: return "DNDM_Sky_StatusFailed".Translate();
                default: return "-";
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Collections.Look(ref picks, "dndmPicks", LookMode.Value);
            Scribe_Collections.Look(ref keptIds, "dndmKept", LookMode.Value);
            Scribe_Values.Look(ref picksMade, "dndmPicksMade", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (picks == null) picks = new List<string>();
                if (keptIds == null) keptIds = new List<int>();
                picksMade = true;
            }
        }

        public void CopyTierStateFrom(ThingComp other)
        {
            if (!(other is CompDNDMWeatherAltar o)) return;
            picks = new List<string>(o.picks);
            keptIds = new List<int>(o.keptIds);
            picksMade = true;
            AdoptSaved();   // the swap spawned this building before copying: take the old one's conditions over at once
        }
    }

    // ===================================================================================================================== Storm Bell
    /// <summary>
    /// Angel's Storm Bell: the map's weather is the picked one (default the rainy thunderstorm) for as long as it rings; conditions that
    /// force their own weather still win. Mk. II / III add lightning near your buildings during storms (x2 / x5 the storm's own rate).
    /// </summary>
    public class CompDNDMStormBell : CompDNDMSkyBase, IKitTierState
    {
        public string weather = "RainyThunderstorm";

        public WeatherDef Weather => DefDatabase<WeatherDef>.GetNamedSilentFail(weather ?? "") ?? DNDMSkyLore.Weathers().FirstOrDefault(w => DNDMSkyLore.Stormy(w));

        public void SetWeather(WeatherDef w)
        {
            weather = w?.defName;
            if (!parent.Spawned) return;
            DNDMSkyMaps.Dirty(parent.Map);
            if (Works) Pulse();   // a switched-off bell forces nothing
        }

        protected override void Pulse()
        {
            var map = parent.Map;
            var st = DNDMSkyMaps.Get(map);
            if (st.bellLeader != parent) return;
            var want = st.forcedWeather;
            var dec = map.weatherDecider;
            if (want != null && dec != null && dec.ForcedWeather == want && map.weatherManager.curWeather != want) dec.StartNextWeather();
            float f = AngelSkyModule.Instance?.BellLightning(Tier) ?? 1f;
            var cur = map.weatherManager.curWeather;
            float iv = DNDMSkyLore.StrikeInterval(cur);
            if (f <= 1f || iv <= 0f) return;
            float expected = DNDMSkyMaps.Interval * (f - 1f) / iv;
            int n = Mathf.FloorToInt(expected) + (Rand.Value < expected - Mathf.Floor(expected) ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                var c = NearBuildings(map, AngelSkyModule.Instance?.bellRadius ?? 10f);
                if (c.IsValid) DNDMSkyLore.Strike(map, c);
            }
        }

        /// <summary>An unroofed standable cell near a random building of the colony (not the bell itself).</summary>
        internal IntVec3 NearBuildings(Map map, float radius)
        {
            var bs = map.listerBuildings.allBuildingsColonist;
            for (int tries = 0; tries < 12; tries++)
            {
                IntVec3 root = bs.Count > 0 ? bs.RandomElement().Position : parent.Position;
                var c = root + GenRadial.RadialPattern[Rand.Range(0, GenRadial.NumCellsInRadius(Mathf.Clamp(radius, 1f, 40f)))];
                if (c.InBounds(map) && !c.Roofed(map) && c.Standable(map) && !parent.OccupiedRect().ExpandedBy(1).Contains(c)) return c;
            }
            return IntVec3.Invalid;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            yield return new Command_Action
            {
                defaultLabel = "DNDM_AngelSky_BellPick".Translate(Weather?.LabelCap ?? "-"),
                defaultDesc = "DNDM_AngelSky_BellPickDesc".Translate(),
                icon = Icon,
                action = () =>
                {
                    var list = DNDMSkyLore.Weathers().Select(w => new FloatMenuOption(w.LabelCap + (DNDMSkyLore.Stormy(w) ? " ⚡" : ""), () => SetWeather(w))).ToList();
                    Find.WindowStack.Add(new FloatMenu(list));
                },
            };
        }

        public override string CompInspectStringExtra()
        {
            string off = Stopped();
            if (off != null) return off;
            if (!parent.Spawned) return null;
            var st = DNDMSkyMaps.Get(parent.Map);
            string s = "DNDM_AngelSky_BellLine".Translate(Weather?.LabelCap ?? "-");
            if (st.bellLeader != null && st.bellLeader != parent) s += "\n" + "DNDM_Sky_OtherLeads".Translate(st.bellLeader.LabelCap);
            var forcedByCondition = parent.Map.weatherDecider?.ForcedWeather;
            if (forcedByCondition != null && forcedByCondition != Weather) s += "\n" + "DNDM_AngelSky_BellOverruled".Translate(forcedByCondition.LabelCap);
            float f = AngelSkyModule.Instance?.BellLightning(Tier) ?? 1f;
            if (f > 1f) s += "\n" + "DNDM_AngelSky_BellLightning".Translate(DNDMText.Dec(f, "0.#"));
            return s;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref weather, "dndmWeather", "RainyThunderstorm");
        }

        public void CopyTierStateFrom(ThingComp other) { if (other is CompDNDMStormBell o) weather = o.weather; }
    }

    // ===================================================================================================================== Thermal Seal
    /// <summary>Angel's Thermal Seal: the map's outdoor temperature is lower (cold) or higher (hot) by the tier's offset.</summary>
    public class CompDNDMThermalSeal : CompDNDMSkyBase, IKitTierState
    {
        public bool hot;

        public void SetHot(bool v)
        {
            hot = v;
            if (parent.Spawned) DNDMSkyMaps.Dirty(parent.Map);
        }

        public float Offset => hot ? (AngelSkyModule.Instance?.SealHot(Tier) ?? 0f) : -(AngelSkyModule.Instance?.SealCold(Tier) ?? 0f);

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            yield return new Command_Toggle
            {
                defaultLabel = hot ? "DNDM_AngelSky_SealHot".Translate() : "DNDM_AngelSky_SealCold".Translate(),
                defaultDesc = "DNDM_AngelSky_SealToggleDesc".Translate(),
                icon = Icon,
                isActive = () => hot,
                toggleAction = () => SetHot(!hot),
            };
        }

        public override string CompInspectStringExtra()
        {
            string off = Stopped();
            if (off != null) return off;
            string s = "DNDM_AngelSky_SealLine".Translate(Offset.ToStringTemperatureOffset());
            if (parent.Spawned)
            {
                var st = DNDMSkyMaps.Get(parent.Map);
                if (Mathf.Abs(st.tempOffset - Offset) > 0.01f) s += "\n" + "DNDM_AngelSky_SealMap".Translate(st.tempOffset.ToStringTemperatureOffset());
            }
            return s;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref hot, "dndmHot", false);
        }

        public void CopyTierStateFrom(ThingComp other) { if (other is CompDNDMThermalSeal o) hot = o.hot; }
    }

    // ===================================================================================================================== Lightning Rod
    /// <summary>
    /// Angel's Lightning Rod: during any rain or thunderstorm, lightning strikes the home area every 2 / 1 / 0.25 hours (never the rod;
    /// up to the tier set in the settings, default Mk. I, never a cell with a pawn close by). Several rods: the strongest one strikes.
    /// </summary>
    public class CompDNDMLightningRod : CompDNDMSkyBase
    {
        public static bool Wet(Map map)
        {
            var wm = map?.weatherManager;
            if (wm == null) return false;
            return wm.RainRate > 0.1f || DNDMSkyLore.Stormy(wm.curWeather);
        }

        protected override void Pulse()
        {
            var map = parent.Map;
            var st = DNDMSkyMaps.Get(map);
            if (st.rodLeader != parent) return;
            if (!Wet(map)) return;
            float every = (AngelSkyModule.Instance?.RodHours(Tier) ?? 2f) * GenDate.TicksPerHour;
            st.rodAccum += DNDMSkyMaps.Interval;
            int guard = 0;
            while (st.rodAccum >= every && guard++ < 20)
            {
                st.rodAccum -= every;
                var c = Target(map);
                if (c.IsValid) DNDMSkyLore.Strike(map, c);
            }
        }

        bool SparePawns => Tier <= Mathf.RoundToInt(AngelSkyModule.Instance?.rodSpareTier ?? 1f);

        /// <summary>A random unroofed cell of the home area (fallback: near the colony's buildings), never on or next to the rod.</summary>
        public IntVec3 Target(Map map)
        {
            var avoid = parent.OccupiedRect().ExpandedBy(1);
            var home = map.areaManager?.Home;
            List<IntVec3> cells = home != null && home.TrueCount > 0 ? home.ActiveCells.ToList() : null;
            var bs = map.listerBuildings.allBuildingsColonist;
            for (int tries = 0; tries < 40; tries++)
            {
                IntVec3 c;
                if (cells != null) c = cells.RandomElement();
                else if (bs.Count > 0) c = bs.RandomElement().Position + GenRadial.RadialPattern[Rand.Range(0, GenRadial.NumCellsInRadius(8f))];
                else return IntVec3.Invalid;
                if (!c.InBounds(map) || c.Roofed(map) || avoid.Contains(c)) continue;
                if (SparePawns && PawnNear(map, c, 3.9f)) continue;
                return c;
            }
            return IntVec3.Invalid;
        }

        static bool PawnNear(Map map, IntVec3 c, float r)
        {
            foreach (var p in map.mapPawns.AllPawnsSpawned)
                if ((p.Position - c).LengthHorizontalSquared <= r * r) return true;
            return false;
        }

        public override string CompInspectStringExtra()
        {
            string off = Stopped();
            if (off != null) return off;
            float h = AngelSkyModule.Instance?.RodHours(Tier) ?? 2f;
            string s = "DNDM_AngelSky_RodLine".Translate(DNDMText.Dec(h, "0.##"));
            if (parent.Spawned)
            {
                var st = DNDMSkyMaps.Get(parent.Map);
                if (st.rodLeader != null && st.rodLeader != parent) s += "\n" + "DNDM_Sky_OtherLeads".Translate(st.rodLeader.LabelCap);
                s += "\n" + (Wet(parent.Map) ? "DNDM_AngelSky_RodWet" : "DNDM_AngelSky_RodDry").Translate();
            }
            return s;
        }
    }
}
