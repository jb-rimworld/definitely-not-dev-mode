using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Which incidents count as good luck (Devil's Fortune Altar): found at runtime from every IncidentDef (vanilla, DLC, mods).</summary>
    public static class DNDMFortuneLore
    {
        static readonly HashSet<string> deniedCategories = new HashSet<string>
            { "ThreatBig", "ThreatSmall", "DeepDrillInfestation", "DiseaseHuman", "DiseaseAnimal", "EndGame" };
        static readonly HashSet<string> deniedLetters = new HashSet<string> { "ThreatBig", "ThreatSmall", "NegativeEvent", "NewQuest_ThreatBig", "RansomDemand" };
        static readonly HashSet<string> deniedDefs = new HashSet<string>
            { "CreepJoinerJoin", "CreepJoinerJoin_Metalhorror", "MonolithMigration", "GameEndedWanderersJoin", "MetalhorrorImplantation", "HarbingerTreeProvoked" };
        /// <summary>End-game and intro quests, and Anomaly's "mysterious cargo" (an unnatural corpse is not luck).</summary>
        static readonly string[] deniedPrefixes = { "GiveQuest_EndGame", "GiveQuest_Intro", "MysteriousCargo" };
        static readonly string[] deniedWorkerNames =
        {
            "RimWorld.IncidentWorker_RaidEnemy", "RimWorld.IncidentWorker_AggressiveAnimals", "RimWorld.IncidentWorker_Infestation",
            "RimWorld.IncidentWorker_ShortCircuit", "RimWorld.IncidentWorker_CropBlight", "RimWorld.IncidentWorker_Alphabeavers",
            "RimWorld.IncidentWorker_PsychicDrone", "RimWorld.IncidentWorker_RansomDemand", "RimWorld.IncidentWorker_MetalhorrorImplantation",
            "RimWorld.IncidentWorker_CreepJoiner_Metalhorror", "RimWorld.IncidentWorker_RevenantEmergence", "RimWorld.IncidentWorker_HarbingerTreeProvoked",
            "RimWorld.IncidentWorker_LavaEmergence", "RimWorld.IncidentWorker_LavaFlow", "RimWorld.IncidentWorker_SeasonalFlooding",
            "RimWorld.IncidentWorker_DiseaseHuman", "RimWorld.IncidentWorker_DiseaseAnimal", "RimWorld.IncidentWorker_MakeInitialDrought",
            "RimWorld.IncidentWorker_UnnaturalCorpseArrival", "RimWorld.IncidentWorker_GoldenCubeArrival", "RimWorld.IncidentWorker_GameEndedWanderersJoin",
            "RimWorld.IncidentWorker_CaravanDemand", "RimWorld.IncidentWorker_Ambush", "RimWorld.IncidentWorker_ColdSnap", "RimWorld.IncidentWorker_HeatWave",
            "RimWorld.IncidentWorker_Flashstorm", "RimWorld.IncidentWorker_WastepackInfestation", "RimWorld.IncidentWorker_OrbitalDebris",
            "RimWorld.IncidentWorker_VoidCuriosity", "RimWorld.IncidentWorker_CrashedShipPart", "RimWorld.IncidentWorker_MechCluster",
            "RimWorld.IncidentWorker_DeepDrillInfestation", "RimWorld.IncidentWorker_CaravanMeeting",
        };
        static List<Type> deniedWorkers;

        static bool DeniedWorker(Type t)
        {
            if (deniedWorkers == null)
            {
                deniedWorkers = new List<Type>();
                foreach (var n in deniedWorkerNames) { var x = AccessTools.TypeByName(n); if (x != null) deniedWorkers.Add(x); }
            }
            if (t == null) return true;
            foreach (var d in deniedWorkers) if (d.IsAssignableFrom(t)) return true;
            return false;
        }

        /// <summary>The incident is good luck for the colony (before asking whether it can fire now).</summary>
        public static bool Good(IncidentDef d, bool quests)
        {
            if (d == null || d.category == null || d.workerClass == null || d.hidden) return false;
            if (deniedCategories.Contains(d.category.defName) || deniedDefs.Contains(d.defName)) return false;
            foreach (var pre in deniedPrefixes) if (d.defName.StartsWith(pre)) return false;
            if (!quests && d.category == IncidentCategoryDefOf.GiveQuest) return false;
            if (d.letterDef != null && deniedLetters.Contains(d.letterDef.defName)) return false;
            if (d.gameCondition != null && DNDMSkyLore.Harmful(d.gameCondition)) return false;
            return !DeniedWorker(d.workerClass);
        }

        /// <summary>The map when the incident may target it, else the world (aurora, eclipse ...), else null.</summary>
        public static IIncidentTarget TargetFor(IncidentDef d, Map map)
        {
            try
            {
                if (d.TargetAllowed(map)) return map;
                if (Find.World != null && d.TargetAllowed(Find.World)) return Find.World;
            }
            catch (Exception) { }
            return null;
        }

        public static IncidentParms Parms(IncidentDef d, IIncidentTarget target)
        {
            var p = StorytellerUtility.DefaultParmsNow(d.category, target);
            p.forced = true;
            return p;
        }

        /// <summary>Every good incident that can fire on <paramref name="map"/> right now, by label.</summary>
        public static List<IncidentDef> Available(Map map, bool quests)
        {
            var r = new List<IncidentDef>();
            foreach (var d in DefDatabase<IncidentDef>.AllDefsListForReading)
            {
                if (!Good(d, quests)) continue;
                var t = TargetFor(d, map);
                if (t == null) continue;
                try { if (d.Worker.CanFireNow(Parms(d, t))) r.Add(d); }
                catch (Exception e) { OtherMods.Once("fortunecan " + d.defName, "Fortune Altar: " + d.defName + " CanFireNow failed: " + e.Message); }
            }
            return r.OrderBy(x => x.label ?? x.defName).ToList();
        }

        /// <summary>Fires the incident now (forced: no storyteller cooldowns). True when the worker reports success.</summary>
        public static bool Fire(IncidentDef d, Map map)
        {
            var t = TargetFor(d, map);
            if (t == null) return false;
            try { return d.Worker.TryExecute(Parms(d, t)); }
            catch (Exception e) { OtherMods.Once("fortunefire " + d.defName, "Fortune Altar: " + d.defName + " failed: " + e.Message); return false; }
        }
    }

    // ===================================================================================================================== Fortune Altar
    /// <summary>Devil's Fortune Altar: pick any good incident that can happen now and it happens now; cooldown 3 / 1 / 0 days.</summary>
    public class CompDNDMFortuneAltar : CompDNDMSkyBase, IKitTierState
    {
        public int lastFireTick = -9999999;

        public int CooldownTicks => Mathf.RoundToInt((FortuneModule.Instance?.CooldownDays(Tier) ?? 3f) * GenDate.TicksPerDay);
        public int TicksLeft => Mathf.Max(0, lastFireTick + CooldownTicks - Find.TickManager.TicksGame);

        /// <summary>Fires <paramref name="d"/> if the altar is ready. Returns the message key of what happened.</summary>
        public bool TryFire(IncidentDef d, out string why)
        {
            why = null;
            if (!Works) { why = Stopped() ?? "DNDM_Sky_SwitchedOff".Translate(); return false; }
            if (TicksLeft > 0) { why = "DNDM_Fortune_Cooldown".Translate(TicksLeft.ToStringTicksToPeriod()); return false; }
            if (!DNDMFortuneLore.Fire(d, parent.Map)) { why = "DNDM_Fortune_Nothing".Translate(d.LabelCap); return false; }
            lastFireTick = Find.TickManager.TicksGame;
            return true;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            var cmd = new Command_Action
            {
                defaultLabel = "DNDM_Fortune_Call".Translate(),
                defaultDesc = "DNDM_Fortune_CallDesc".Translate(),
                icon = Icon,
                action = () =>
                {
                    var list = DNDMFortuneLore.Available(parent.Map, FortuneModule.Instance?.altarQuests ?? true)
                        .Select(d => new FloatMenuOption(d.LabelCap, () =>
                        {
                            if (TryFire(d, out string why)) Messages.Message("DNDM_Fortune_Fired".Translate(d.LabelCap), parent, MessageTypeDefOf.PositiveEvent, false);
                            else Messages.Message(why, parent, MessageTypeDefOf.RejectInput, false);
                        })).ToList();
                    if (list.Count == 0) list.Add(new FloatMenuOption("DNDM_Fortune_NoneNow".Translate(), null));
                    Find.WindowStack.Add(new FloatMenu(list));
                },
            };
            string off = Stopped();
            if (off != null) cmd.Disable(off);
            else if (TicksLeft > 0) cmd.Disable("DNDM_Fortune_Cooldown".Translate(TicksLeft.ToStringTicksToPeriod()));
            yield return cmd;
        }

        public override string CompInspectStringExtra()
        {
            string off = Stopped();
            if (off != null) return off;
            return TicksLeft > 0 ? "DNDM_Fortune_Cooldown".Translate(TicksLeft.ToStringTicksToPeriod()).Resolve() : "DNDM_Fortune_Ready".Translate().Resolve();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastFireTick, "dndmLastFire", -9999999);
        }

        public void CopyTierStateFrom(ThingComp other) { if (other is CompDNDMFortuneAltar o) lastFireTick = o.lastFireTick; }
    }

    // ===================================================================================================================== Sky Altar
    /// <summary>
    /// Devil's Sky Altar: keeps one good condition (default aurora) and/or clear weather; from Mk. II (setting) it ends harmful
    /// conditions on its map (and world-wide ones that reach it, setting), from Mk. III it turns new ones away as they start.
    /// Never touched: conditions of quests and of causer buildings, the ones the Angel's buildings keep, and the ones the player spared.
    /// </summary>
    public class CompDNDMSkyAltar : CompDNDMSkyBase, IKitTierState
    {
        public string good = "Aurora";
        public bool clear = true;
        public List<string> spared = new List<string>();
        List<int> keptIds = new List<int>();
        [JBFramework.KitTransient("inspect line of the last pulse, set again by the next pulse")] DNDMConditionKeeper.Result status;
        [JBFramework.KitTransient("inspect line of the last pulse, set again by the next pulse")] GameCondition statusCond;
        [JBFramework.KitTransient("diagnosis counter (tests) of the conditions this altar ended since it spawned")] public int ended;

        protected override void Pulse()
        {
            var map = parent.Map;
            if (!good.NullOrEmpty() && DNDMSkyLore.Good(DNDMSkyLore.DefOf(good)))
            {
                DNDMConditionKeeper.Release(map, parent, new[] { good });
                status = DNDMConditionKeeper.Keep(map, good, parent, keptIds, null, out statusCond);
            }
            else { DNDMConditionKeeper.Release(map, parent); status = DNDMConditionKeeper.Result.None; statusCond = null; }
            keptIds = DNDMConditionKeeper.IdsOf(map, parent);
            if (FortuneModule.Instance?.Ends(Tier) == true) EndHarmful(map);
            var st = DNDMSkyMaps.Get(map);
            var dec = map.weatherDecider;
            if (clear && st.skyLeader == parent && st.forcedWeather == WeatherDefOf.Clear && dec != null && dec.ForcedWeather == WeatherDefOf.Clear
                && map.weatherManager.curWeather != WeatherDefOf.Clear) dec.StartNextWeather();
        }

        protected override void Idle() { DNDMConditionKeeper.Release(parent.Map, parent); status = DNDMConditionKeeper.Result.None; }

        protected override IList<int> SavedIds => keptIds;
        protected override IEnumerable<string> WantedKeys => good.NullOrEmpty() ? Enumerable.Empty<string>() : new[] { good };

        protected override void Gone(Map map, DestroyMode mode) => DNDMConditionKeeper.Release(map, parent, null, mode != DestroyMode.WillReplace);

        /// <summary>Whether this altar may end or turn away <paramref name="c"/>.</summary>
        public bool MayEnd(GameCondition c)
        {
            if (c?.def == null || !DNDMSkyLore.Harmful(c.def) || c.def.defName == "Planetkiller") return false;
            if (c.quest != null || c.conditionCauser != null || c.psychicRitualDef != null) return false;
            if (DNDMConditionKeeper.Owned(c)) return false;
            if (KeptByAngelAltar(c)) return false;
            return !spared.Contains(c.def.defName);
        }

        /// <summary>Belt and braces next to the keeper's adoption at load: a condition a Weather Altar of this map saved as its own.</summary>
        bool KeptByAngelAltar(GameCondition c)
        {
            var sky = AngelSkyModule.Instance;
            if (sky == null || !parent.Spawned) return false;
            foreach (var d in sky.Defs(AngelSkyModule.Fam.WeatherAltar))
            {
                if (d == null) continue;
                var list = parent.Map.listerThings.ThingsOfDef(d);
                for (int i = 0; i < list.Count; i++)
                    if (list[i].TryGetComp<CompDNDMWeatherAltar>() is CompDNDMWeatherAltar w && w.SavedKeeps(c.uniqueID)) return true;
            }
            return false;
        }

        void EndHarmful(Map map)
        {
            var list = map.gameConditionManager.ActiveConditions.Where(MayEnd).ToList();
            if (FortuneModule.Instance?.skyWorld ?? true)
            {
                var w = Find.World?.gameConditionManager;
                if (w != null) list.AddRange(w.ActiveConditions.Where(c => c.CanApplyOnMap(map) && MayEnd(c)));
            }
            foreach (var c in list)
            {
                try { c.End(); ended++; }
                catch (Exception e) { OtherMods.Once("skyend " + c.def.defName, "Sky Altar could not end " + c.def.defName + ": " + e.Message); continue; }
                Messages.Message("DNDM_Fortune_SkyEnded".Translate(c.LabelCap), parent, MessageTypeDefOf.PositiveEvent, false);
            }
        }

        /// <summary>RegisterCondition postfix: a working altar of the blocking tier turns a new harmful condition away.</summary>
        internal static void TryBlock(GameConditionManager mgr, GameCondition cond)
        {
            var fo = FortuneModule.Instance;
            if (fo == null || cond == DNDMConditionKeeper.Starting || !mgr.ActiveConditions.Contains(cond)) return;
            if (!DNDMSkyLore.Harmful(cond.def)) return;
            IEnumerable<Map> maps = mgr.ownerMap != null ? new[] { mgr.ownerMap } : (fo.skyWorld ? Find.Maps.Where(m => cond.CanApplyOnMap(m)).ToList() : Enumerable.Empty<Map>());
            foreach (var m in maps)
            {
                foreach (var t in DNDMAngel.Working(m, fo.Defs(FortuneModule.Fam.SkyAltar)))
                {
                    var c = t.TryGetComp<CompDNDMSkyAltar>();
                    if (c == null || !fo.Blocks(c.Tier) || !c.MayEnd(cond)) continue;
                    cond.suppressEndMessage = true;
                    cond.End();
                    c.ended++;
                    Messages.Message("DNDM_Fortune_SkyBlocked".Translate(cond.LabelCap), t, MessageTypeDefOf.PositiveEvent, false);
                    return;
                }
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            yield return new Command_Action
            {
                defaultLabel = "DNDM_Fortune_SkyGood".Translate(DNDMSkyLore.Label(good)),
                defaultDesc = "DNDM_Fortune_SkyGoodDesc".Translate(),
                icon = Icon,
                action = () =>
                {
                    var list = new List<FloatMenuOption> { new FloatMenuOption("DNDM_Sky_None".Translate(), () => SetGood(null)) };
                    foreach (var k in DNDMSkyLore.Keys(DNDMSkyLore.Good)) { string key = k; list.Add(new FloatMenuOption(DNDMSkyLore.Label(k), () => SetGood(key))); }
                    Find.WindowStack.Add(new FloatMenu(list));
                },
            };
            yield return new Command_Toggle
            {
                defaultLabel = "DNDM_Fortune_SkyClear".Translate(),
                defaultDesc = "DNDM_Fortune_SkyClearDesc".Translate(),
                icon = Icon,
                isActive = () => clear,
                toggleAction = () => { clear = !clear; if (parent.Spawned) DNDMSkyMaps.Dirty(parent.Map); },
            };
            var fo = FortuneModule.Instance;
            if (fo != null && (fo.Ends(Tier) || fo.Blocks(Tier)))
                yield return new Command_Action
                {
                    defaultLabel = "DNDM_Fortune_SkySpare".Translate(spared.Count),
                    defaultDesc = "DNDM_Fortune_SkySpareDesc".Translate(),
                    icon = Icon,
                    action = () =>
                    {
                        var list = new List<FloatMenuOption>();
                        foreach (var d in DefDatabase<GameConditionDef>.AllDefsListForReading.Where(x => DNDMSkyLore.Harmful(x) && x.defName != "Planetkiller").OrderBy(x => x.label ?? x.defName))
                        {
                            var def = d;
                            bool sp = spared.Contains(d.defName);
                            list.Add(new FloatMenuOption((sp ? "DNDM_Fortune_Spared" : "DNDM_Fortune_Ended").Translate(d.LabelCap), () =>
                            {
                                if (spared.Contains(def.defName)) spared.Remove(def.defName); else spared.Add(def.defName);
                            }));
                        }
                        Find.WindowStack.Add(new FloatMenu(list));
                    },
                };
        }

        public void SetGood(string key)
        {
            good = key ?? "";
            if (Works) Pulse();   // a switched-off altar starts nothing
        }

        public override string CompInspectStringExtra()
        {
            string off = Stopped();
            if (off != null) return off;
            var sb = new System.Text.StringBuilder();
            sb.Append("DNDM_Fortune_SkyLine".Translate(DNDMSkyLore.Label(good), CompDNDMWeatherAltar.StatusText(status, statusCond)));
            if (clear) { sb.AppendLine(); sb.Append("DNDM_Fortune_SkyClearLine".Translate()); }
            var fo = FortuneModule.Instance;
            if (fo != null && fo.Blocks(Tier)) { sb.AppendLine(); sb.Append("DNDM_Fortune_SkyBlockLine".Translate()); }
            else if (fo != null && fo.Ends(Tier)) { sb.AppendLine(); sb.Append("DNDM_Fortune_SkyEndLine".Translate()); }
            return sb.ToString();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref good, "dndmGood", "Aurora");
            Scribe_Values.Look(ref clear, "dndmClear", true);
            Scribe_Collections.Look(ref spared, "dndmSpared", LookMode.Value);
            Scribe_Collections.Look(ref keptIds, "dndmKept", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (spared == null) spared = new List<string>();
                if (keptIds == null) keptIds = new List<int>();
                if (good == null) good = "";
            }
        }

        public void CopyTierStateFrom(ThingComp other)
        {
            if (!(other is CompDNDMSkyAltar o)) return;
            good = o.good; clear = o.clear; spared = new List<string>(o.spared); keptIds = new List<int>(o.keptIds);
            AdoptSaved();   // the swap spawned this building before copying: take the old one's aurora over at once
        }
    }

    // ===================================================================================================================== Peace Pipe
    /// <summary>Devil's Peace Pipe: every threat on its map comes with x0.5 / 0.25 / 0.1 the points (the strongest pipe counts).</summary>
    public class CompDNDMPeacePipe : CompDNDMSkyBase
    {
        public override string CompInspectStringExtra()
        {
            string off = Stopped();
            if (off != null) return off;
            float mine = FortuneModule.Instance?.PipeFactor(Tier) ?? 1f;
            string s = "DNDM_Fortune_PipeLine".Translate(DNDMText.Dec(mine, "0.##"));
            if (parent.Spawned)
            {
                float all = DNDMThreatPoints.FactorFor(parent.Map);
                if (Mathf.Abs(all - mine) > 0.001f) s += "\n" + "DNDM_Fortune_PipeAll".Translate(DNDMText.Dec(all, "0.##"));
            }
            return s;
        }
    }
}
