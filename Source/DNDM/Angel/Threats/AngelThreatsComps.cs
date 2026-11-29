using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Comp of every Angel's threat building; the comp class (in XML) says what it does.</summary>
    public class CompProperties_DNDMAngelThreat : CompProperties
    {
        public CompProperties_DNDMAngelThreat() { compClass = typeof(CompDNDMAngelThreat); }
    }

    /// <summary>
    /// Base: tier, "works right now" (switch-off rule + CompFlickable), invalidates the per-map tier cache when it spawns, despawns
    /// or is flicked. Herald and Choir use this class as it is (they do nothing per tick; the cache answers the patches).
    /// </summary>
    public class CompDNDMAngelThreat : ThingComp
    {
        public int Tier
        {
            get
            {
                int t = parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1;
                return t < 1 ? 1 : (t > 3 ? 3 : t);
            }
        }

        protected static AngelThreatsModule M => AngelThreatsModule.Instance;

        public bool SwitchedOn => (parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true) && DNDMAreas.DefWorks(parent.def);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            AngelThreatsCache.Invalidate();
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            AngelThreatsCache.Invalidate();
        }

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            if (signal == "FlickedOn" || signal == "FlickedOff") AngelThreatsCache.Invalidate();
        }

        protected string OffNote()
        {
            if (!DNDMAreas.DefWorks(parent.def)) return "DNDM_AngelAreaOffStopped".Translate();
            if (!SwitchedOn) return "DNDM_AngelThreats_SwitchedOff".Translate();
            return null;
        }

        public override string CompInspectStringExtra()
        {
            var m = M;
            if (m == null) return null;
            string off = OffNote();
            string s = Describe(m);
            if (off != null) s = s.NullOrEmpty() ? off : s + "\n" + off;
            return s;
        }

        protected virtual string Describe(AngelThreatsModule m)
        {
            string fam = AngelThreatsModule.FamilyOf(parent.def);
            if (fam == "Herald")
            {
                float now = DNDMThreatPoints.FactorFor(parent.Map);
                return "DNDM_AngelThreats_HeraldInspect".Translate(DNDMText.Dec(m.HeraldFactor(Tier), "0.##"), DNDMText.Dec(now, "0.##"),
                    Mathf.RoundToInt(DNDMThreatPoints.MaxPoints)).Resolve() + "\n" + "DNDM_AngelThreats_CatsHerald".Translate(m.CatList(m.heraldCat)).Resolve();
            }
            if (fam == "Choir")
                return "DNDM_AngelThreats_ChoirInspect".Translate(m.ChoirExtra(Tier), (m.choirShare * 100f).ToString("0")).Resolve()
                       + "\n" + "DNDM_AngelThreats_CatsChoir".Translate(m.CatList(m.choirCat), m.choirNonRaidMax).Resolve();
            return null;
        }
    }

    /// <summary>
    /// Angel's Doom Altar: a gizmo lists every threat that can fire on this map now (vanilla, DLCs and mods: every IncidentDef of
    /// category ThreatBig / ThreatSmall or with a raid / manhunter / infestation / mech cluster worker) and fires the pick with the
    /// map's threat points x the Angel's factor. Cooldown 3 / 1 / 0 days. "By itself": a random one every N days (off per altar).
    /// </summary>
    public class CompDNDMDoomAltar : CompDNDMAngelThreat
    {
        public int lastFireTick = -999999999;
        public bool auto;
        public int nextAutoTick = -1;

        public float Factor => DNDMAngel.Tier(Tier);
        public int CooldownLeft => M == null ? 0 : Mathf.Max(0, lastFireTick + M.DoomCooldownTicks(Tier) - Find.TickManager.TicksGame);

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastFireTick, "dndmDoomLast", -999999999);
            Scribe_Values.Look(ref auto, "dndmDoomAuto", false);
            Scribe_Values.Look(ref nextAutoTick, "dndmDoomNext", -1);
        }

        /// <summary>What can fire now, with the parms the altar would use.</summary>
        public List<(IncidentDef def, IncidentParms parms)> Options()
            => parent.Spawned ? AngelThreatsFire.Options(parent.Map, Factor) : new List<(IncidentDef, IncidentParms)>();

        /// <summary>Fires <paramref name="def"/> now (no cooldown check: the gizmo does that). The parms used come back for the inspect / tests.</summary>
        public bool Fire(IncidentDef def, out IncidentParms parms)
        {
            parms = null;
            if (!parent.Spawned || def == null) return false;
            parms = AngelThreatsFire.MakeParms(def, parent.Map, Factor);
            AngelThreatsFire.Sign(parms, "DNDM_AngelThreats_DoomLetter".Translate(parent.LabelShort));
            bool ok = AngelThreatsFire.Fire(def, parms);
            if (ok) lastFireTick = Find.TickManager.TicksGame;
            else Messages.Message("DNDM_AngelThreats_DoomFailed".Translate(def.LabelCap), parent, MessageTypeDefOf.RejectInput, false);
            return ok;
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!auto || !parent.Spawned || M == null) return;
            int now = Find.TickManager.TicksGame;
            if (!SwitchedOn) { if (nextAutoTick >= 0) nextAutoTick += GenTicks.TickRareInterval; return; }
            if (nextAutoTick < 0) nextAutoTick = now + M.DoomAutoTicks;
            if (now < nextAutoTick) return;
            nextAutoTick = now + M.DoomAutoTicks;
            try
            {
                var opts = Options();
                if (opts.Count > 0) Fire(opts.RandomElement().def, out _);
            }
            catch (Exception e) { OtherMods.Once("doomaltar auto", "Doom Altar (by itself) failed: " + e.Message); }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            if (M == null) yield break;
            var call = new Command_Action
            {
                defaultLabel = "DNDM_AngelThreats_DoomCall".Translate(),
                defaultDesc = "DNDM_AngelThreats_DoomCallDesc".Translate(DNDMText.Dec(Factor, "0.##")),
                icon = parent.def.uiIcon,
                action = OpenMenu,
            };
            int left = CooldownLeft;
            if (left > 0) call.Disable("DNDM_AngelThreats_DoomCooling".Translate(AngelThreatsModule.Period(left)));
            else if (!SwitchedOn) call.Disable("DNDM_AngelThreats_SwitchedOff".Translate());
            yield return DNDMAreas.Gate(call, parent);
            var tog = new Command_Toggle
            {
                defaultLabel = "DNDM_AngelThreats_DoomAuto".Translate(),
                defaultDesc = "DNDM_AngelThreats_DoomAutoDesc".Translate(DNDMText.Dec(M.doomAutoDays, "0.##")),
                icon = parent.def.uiIcon,
                isActive = () => auto,
                toggleAction = () => { auto = !auto; nextAutoTick = auto ? Find.TickManager.TicksGame + M.DoomAutoTicks : -1; },
            };
            yield return DNDMAreas.Gate(tog, parent);
        }

        void OpenMenu()
        {
            var opts = Options();
            var menu = new List<FloatMenuOption>();
            foreach (var (def, parms) in opts.OrderBy(o => o.def.category == IncidentCategoryDefOf.ThreatBig ? 0 : 1).ThenBy(o => o.def.label))
            {
                var d = def;
                string pts = parms.points > 0f ? " (" + "DNDM_AngelThreats_Points".Translate(Mathf.RoundToInt(parms.points)) + ")" : "";
                menu.Add(new FloatMenuOption(d.LabelCap + pts, () => Fire(d, out _)));
            }
            if (menu.Count == 0) menu.Add(new FloatMenuOption("DNDM_AngelThreats_DoomNone".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(menu));
        }

        protected override string Describe(AngelThreatsModule m)
        {
            int left = CooldownLeft;
            string s = "DNDM_AngelThreats_DoomInspect".Translate(DNDMText.Dec(Factor, "0.##")).Resolve();
            s += "\n" + (left > 0 ? "DNDM_AngelThreats_DoomCooling".Translate(AngelThreatsModule.Period(left)).Resolve() : "DNDM_AngelThreats_DoomReady".Translate().Resolve());
            if (auto && nextAutoTick >= 0)
                s += "\n" + "DNDM_AngelThreats_DoomAutoInspect".Translate(AngelThreatsModule.Period(nextAutoTick - Find.TickManager.TicksGame)).Resolve();
            return s;
        }
    }

    /// <summary>A building that does something by itself every N days (Summoning Circle, Trumpet). Paused while off; restarts on (re)install.</summary>
    public abstract class CompDNDMAngelTimer : CompDNDMAngelThreat
    {
        public int nextTick = -1;
        protected abstract int Interval { get; }
        protected virtual int FirstDelay => Interval;
        /// <summary>Does the thing; true when it happened.</summary>
        public abstract bool Act();

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref nextTick, "dndmNext", -1);
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad || nextTick < 0) nextTick = Find.TickManager.TicksGame + FirstDelay;
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || M == null) return;
            if (!SwitchedOn) { nextTick += GenTicks.TickRareInterval; return; }
            int now = Find.TickManager.TicksGame;
            if (now < nextTick) return;
            nextTick = now + Interval;
            try { Act(); }
            catch (Exception e) { OtherMods.Once("angeltimer " + parent.def.defName, parent.def.defName + " failed: " + e.Message); }
        }

        protected string NextIn() => AngelThreatsModule.Period(nextTick - Find.TickManager.TicksGame);
    }

    /// <summary>Angel's Summoning Circle: a manhunter pack (or mechanoids, setting) of the map's threat points x 0.5 / 1 / 2 every 4 / 2 / 1 days.</summary>
    public class CompDNDMSummoning : CompDNDMAngelTimer
    {
        protected override int Interval => M?.SummonTicks(Tier) ?? GenDate.TicksPerDay * 4;
        public bool Mechs => M != null && M.summonMechs && Faction.OfMechanoids != null;

        public override bool Act()
        {
            if (!parent.Spawned) return false;
            Map map = parent.Map;
            float pts = AngelThreatsModule.Capped(StorytellerUtility.DefaultThreatPointsNow(map) * M.SummonShare(Tier), 0f);
            string line = "DNDM_AngelThreats_SummonLetter".Translate(parent.LabelShort);
            if (Mechs)
            {
                var parms = new IncidentParms
                {
                    target = map, points = Mathf.Max(pts, 100f), forced = true, faction = Faction.OfMechanoids,
                    raidStrategy = RaidStrategyDefOf.ImmediateAttack, raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn,
                };
                AngelThreatsFire.Sign(parms, line);
                if (AngelThreatsFire.Fire(IncidentDefOf.RaidEnemy, parms, choirJoins: false)) return true;
            }
            // a manhunter pack; too few points for any animal of the biome: double them (up to 4 times, within the cap)
            for (int i = 0; i < 5; i++)
            {
                var parms = new IncidentParms { target = map, points = pts, forced = true };
                AngelThreatsFire.Sign(parms, line);
                if (AngelThreatsFire.Fire(IncidentDefOf.ManhunterPack, parms, choirJoins: false)) return true;
                float more = AngelThreatsModule.Capped(Mathf.Max(pts * 2f, 100f), 0f);
                if (more <= pts) break;
                pts = more;
            }
            return false;
        }

        protected override string Describe(AngelThreatsModule m)
            => "DNDM_AngelThreats_SummonInspect".Translate(NextIn(), (m.SummonShare(Tier) * 100f).ToString("0"),
                (Mechs ? "DNDM_AngelThreats_Mechs" : "DNDM_AngelThreats_Animals").Translate()).Resolve();
    }

    /// <summary>Angel's Trumpet: one extra threat from the storyteller's own pool every 6 / 3 / 1 days; the first one a day after building it.</summary>
    public class CompDNDMTrumpet : CompDNDMAngelTimer
    {
        protected override int Interval => M?.TrumpetTicks(Tier) ?? GenDate.TicksPerDay * 6;
        protected override int FirstDelay => M?.TrumpetFirstTicks ?? GenDate.TicksPerDay;
        /// <summary>The last threat this trumpet called (inspect, tests).</summary>
        [JBFramework.KitTransient("diagnosis (inspect, tests): the last call since the game was loaded")] public IncidentDef last;

        public override bool Act()
        {
            if (!parent.Spawned) return false;
            if (!AngelThreatsFire.TrumpetPick(parent.Map, M.trumpetBigChance, out var def, out var parms)) return false;
            AngelThreatsFire.Sign(parms, "DNDM_AngelThreats_TrumpetLetter".Translate(parent.LabelShort));
            bool ok = AngelThreatsFire.Fire(def, parms, choirJoins: false);
            if (ok) last = def;
            return ok;
        }

        protected override string Describe(AngelThreatsModule m)
            => "DNDM_AngelThreats_TrumpetInspect".Translate(NextIn()).Resolve();
    }

    /// <summary>Finding and firing threats for the Doom Altar, the Summoning Circle and the Trumpet.</summary>
    public static class AngelThreatsFire
    {
        /// <summary>A threat: category ThreatBig / ThreatSmall, or a hostile raid / manhunter / infestation / mech cluster worker (mods included).</summary>
        public static bool IsThreat(IncidentDef d)
        {
            if (d == null || d.workerClass == null) return false;
            if (typeof(IncidentWorker_RaidFriendly).IsAssignableFrom(d.workerClass)) return false;
            if (d.category == IncidentCategoryDefOf.ThreatBig || d.category == IncidentCategoryDefOf.ThreatSmall) return true;
            Type w = d.workerClass;
            return typeof(IncidentWorker_Raid).IsAssignableFrom(w) || typeof(IncidentWorker_AggressiveAnimals).IsAssignableFrom(w)
                   || typeof(IncidentWorker_Infestation).IsAssignableFrom(w) || typeof(IncidentWorker_MechCluster).IsAssignableFrom(w);
        }

        static readonly Dictionary<IncidentDef, AngelThreatCat?> catCache = new Dictionary<IncidentDef, AngelThreatCat?>();

        /// <summary>The kind of threat an incident is (raid, manhunters, infestation, mech cluster, anomaly, other); null = not a threat, never touched.</summary>
        public static AngelThreatCat? CategoryOf(IncidentDef d)
        {
            if (d == null) return null;
            if (catCache.TryGetValue(d, out var c)) return c;
            c = ComputeCategory(d);
            catCache[d] = c;
            return c;
        }

        static AngelThreatCat? ComputeCategory(IncidentDef d)
        {
            Type w = d.workerClass;
            if (w == null || typeof(IncidentWorker_RaidFriendly).IsAssignableFrom(w)) return null;
            if (typeof(IncidentWorker_Raid).IsAssignableFrom(w)) return AngelThreatCat.Raid;
            if (typeof(IncidentWorker_AggressiveAnimals).IsAssignableFrom(w) || typeof(IncidentWorker_AnimalInsanityMass).IsAssignableFrom(w)
                || typeof(IncidentWorker_AnimalInsanitySingle).IsAssignableFrom(w)) return AngelThreatCat.Manhunter;
            if (typeof(IncidentWorker_Infestation).IsAssignableFrom(w)) return AngelThreatCat.Infestation;
            if (typeof(IncidentWorker_MechCluster).IsAssignableFrom(w)) return AngelThreatCat.MechCluster;
            if (!IsThreat(d)) return null;
            bool anomaly = false;
            try { anomaly = d.IsAnomalyIncident || (d.modContentPack != null && d.modContentPack.IsOfficialMod && ExpansionDefOf.Anomaly?.linkedMod == d.modContentPack.PackageId); }
            catch (Exception) { }
            return anomaly ? AngelThreatCat.Anomaly : AngelThreatCat.Other;
        }

        static bool NeedsPoints(IncidentDef d)
        {
            if (d.category != null && d.category.needsParmsPoints) return true;
            Type w = d.workerClass;
            return w != null && (typeof(IncidentWorker_Raid).IsAssignableFrom(w) || typeof(IncidentWorker_AggressiveAnimals).IsAssignableFrom(w)
                                 || typeof(IncidentWorker_Infestation).IsAssignableFrom(w) || typeof(IncidentWorker_MechCluster).IsAssignableFrom(w));
        }

        /// <summary>Forced parms for <paramref name="def"/> on the map: the map's threat points x <paramref name="factor"/> (within the cap).</summary>
        public static IncidentParms MakeParms(IncidentDef def, Map map, float factor)
        {
            var parms = StorytellerUtility.DefaultParmsNow(def.category ?? IncidentCategoryDefOf.ThreatBig, map);
            if (parms.points <= 0f && NeedsPoints(def)) parms.points = StorytellerUtility.DefaultThreatPointsNow(map);
            if (parms.points > 0f) parms.points = AngelThreatsModule.Capped(parms.points * factor, parms.points);
            parms.forced = true;
            return parms;
        }

        static bool AnomalyContentOff(IncidentDef d)
            => ModsConfig.AnomalyActive && !Find.Storyteller.difficulty.AnomalyPlaystyleDef.enableAnomalyContent && d.modContentPack != null
               && d.modContentPack.IsOfficialMod && ExpansionDefOf.Anomaly?.linkedMod == d.modContentPack.PackageId;

        /// <summary>Every threat that can fire on <paramref name="map"/> right now (forced, i.e. ignoring the storyteller's schedule).</summary>
        public static List<(IncidentDef def, IncidentParms parms)> Options(Map map, float factor)
        {
            var r = new List<(IncidentDef, IncidentParms)>();
            if (map == null) return r;
            foreach (var d in DefDatabase<IncidentDef>.AllDefsListForReading)
            {
                try
                {
                    if (!IsThreat(d) || !d.TargetAllowed(map) || AnomalyContentOff(d)) continue;
                    var parms = MakeParms(d, map, factor);
                    if (d.Worker.CanFireNow(parms)) r.Add((d, parms));
                }
                catch (Exception e) { OtherMods.Once("doomlist " + d.defName, "Threat " + d.defName + " could not be checked: " + e.Message); }
            }
            return r;
        }

        /// <summary>
        /// The Trumpet's pick: big (chance) or small threat from the storyteller's own pool, weighted like the storyteller does
        /// (base chance x chance factor now) among those <see cref="StorytellerAllows"/>. Parms come back forced (no storyteller bookkeeping).
        /// </summary>
        public static bool TrumpetPick(Map map, float bigChance, out IncidentDef def, out IncidentParms parms)
        {
            def = null; parms = null;
            if (map == null) return false;
            var cats = new List<IncidentCategoryDef>();
            bool bigFirst = Find.Storyteller.difficulty.allowBigThreats && Rand.Chance(bigChance);
            cats.Add(bigFirst ? IncidentCategoryDefOf.ThreatBig : IncidentCategoryDefOf.ThreatSmall);
            if (Find.Storyteller.difficulty.allowBigThreats || !bigFirst) cats.Add(bigFirst ? IncidentCategoryDefOf.ThreatSmall : IncidentCategoryDefOf.ThreatBig);
            foreach (var cat in cats)
            {
                if (cat == IncidentCategoryDefOf.ThreatBig && !Find.Storyteller.difficulty.allowBigThreats) continue;
                var p = StorytellerUtility.DefaultParmsNow(cat, map);
                var pool = new List<IncidentDef>();
                foreach (var d in DefDatabase<IncidentDef>.AllDefsListForReading)
                {
                    try
                    {
                        if (d.category != cat || d.workerClass == null || !StorytellerAllows(d, p, map)) continue;
                        var fp = p.ShallowCopy();
                        fp.forced = true;
                        if (d.Worker.CanFireNow(fp)) pool.Add(d);
                    }
                    catch (Exception) { }
                }
                if (pool.TryRandomElementByWeight(d => Mathf.Max(0f, d.Worker.BaseChanceThisGame * d.Worker.ChanceFactorNow(map)), out def)
                    || pool.TryRandomElement(out def))
                {
                    parms = p.ShallowCopy();
                    parms.forced = true;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The storyteller's rules for an incident (IncidentWorker.CanFireNow without "forced"), except the ones the Angels skip on
        /// purpose: the incident's earliest day and the first 3.3 days of a game without big threats (GameEnder.newWanderersCreatedTick
        /// starts at -99,999). The difficulty, the scenario, points, biomes, planet layers, refire days, population, anomaly level and
        /// conditions that prevent incidents all still count. The worker's own check (CanFireNowSub) runs separately (forced).
        /// </summary>
        public static bool StorytellerAllows(IncidentDef d, IncidentParms parms, Map map)
        {
            if (!d.TargetAllowed(map) || AnomalyContentOff(d)) return false;
            var diff = Find.Storyteller.difficulty;
            if (!diff.AllowedBy(d.disabledWhen) || (d.category == IncidentCategoryDefOf.ThreatBig && !diff.allowBigThreats)) return false;
            if (parms.points >= 0f && (parms.points < d.minThreatPoints || parms.points > d.maxThreatPoints)) return false;
            var biome = map.Biome;
            if (!d.allowedBiomes.NullOrEmpty() && !d.allowedBiomes.Contains(biome)) return false;
            if (!d.disallowedBiomes.NullOrEmpty() && d.disallowedBiomes.Contains(biome)) return false;
            if (map.Tile.Valid)
            {
                var layer = map.Tile.LayerDef;
                if (!d.layerWhitelist.NullOrEmpty() && !d.layerWhitelist.Contains(layer)) return false;
                if (!d.layerBlacklist.NullOrEmpty() && d.layerBlacklist.Contains(layer)) return false;
                if (!d.canOccurOnAllPlanetLayers && layer.onlyAllowWhitelistedIncidents && (d.layerWhitelist.NullOrEmpty() || !d.layerWhitelist.Contains(layer))) return false;
            }
            if (Find.Scenario.AllParts.Any(s => s is ScenPart_DisableIncident x && x.Incident == d)) return false;
            if (d.minPopulation > 0 && PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Count() < d.minPopulation) return false;
            if (d.Worker.FiredTooRecently(map)) return false;
            if (ModsConfig.AnomalyActive && d.IsAnomalyIncident && Find.Anomaly.LevelDef.anomalyThreatTier < d.minAnomalyThreatLevel && Find.Anomaly.GenerateMonolith) return false;
            foreach (var c in map.gameConditionManager.ActiveConditions) if (c.def.preventIncidents) return false;
            if (Find.GameEnder.gameEnding) return false;
            return true;
        }

        /// <summary>Adds the Angel's line under the incident's own letter text.</summary>
        public static void Sign(IncidentParms parms, string line)
        {
            if (parms == null || line.NullOrEmpty()) return;
            parms.customLetterText = (parms.customLetterText.NullOrEmpty() ? "{BASETEXT}" : parms.customLetterText) + "\n\n" + line;
        }

        [ThreadStatic] static int quiet;
        [ThreadStatic] static int firing;

        /// <summary>True while one of the Angel's buildings fires a threat itself (the Herald's category switches leave those points alone).</summary>
        public static bool AnyFiring => firing > 0;

        /// <summary>True while the Summoning Circle or the Trumpet fires: the Choir leaves these raids alone (unless its setting says otherwise).</summary>
        public static bool OwnFiring => quiet > 0;

        /// <summary>
        /// Fires through the storyteller (forced parms: no effect on its own schedule). <paramref name="choirJoins"/> false (Summoning
        /// Circle, Trumpet): a Choir on the map does not multiply the raid, so the building's own points are what arrives. The Doom
        /// Altar keeps the Choir (the contract: storyteller raids and the Doom Altar).
        /// </summary>
        public static bool Fire(IncidentDef def, IncidentParms parms, bool choirJoins = true)
        {
            if (def == null || parms == null) return false;
            firing++;
            try
            {
                if (choirJoins) return Find.Storyteller.TryFire(new FiringIncident(def, null, parms));
                quiet++;
                try { return Find.Storyteller.TryFire(new FiringIncident(def, null, parms)); }
                finally { quiet--; }
            }
            finally { firing--; }
        }
    }
}
