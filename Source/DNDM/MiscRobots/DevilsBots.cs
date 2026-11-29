using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Devil's Bots (area MiscRobots, sub area "Bots"; defs written by tools/defgen/miscrobots_bots.py): 10 kinds x Mk. I/II/III of
    /// Misc. Robots' own pawn class with a free, powerless station each. No reference to AIRobot.dll: bot defs are recognised by
    /// their thingClass name, the two station members we need (robotSpawnedOnce, Notify_SpawnBot) are reached once by reflection.
    /// The live settings are written onto the bot defs (stat bases, skill levels of Misc. Robots' robotSkills list); stats on the
    /// def apply to every bot of that kind at once, survive save/load and leave nothing on the pawn that a removal must clean.
    /// Misc. Robots bots are workers only (no drafting, no fighting): combat robots are the Devil's Mechs of the Genes area.
    /// </summary>
    public static class DevilsBots
    {
        public const string StationClass = "AIRobot.X2_Building_AIRobotRechargeStation";
        public static readonly List<ThingDef> Bots = new List<ThingDef>();
        public static readonly List<ThingDef> Stations = new List<ThingDef>();

        public static void Collect()
        {
            collected = true;
            Bots.Clear(); Stations.Clear();
            foreach (var d in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                var ext = d.GetModExtension<DNDMDefExtension>();
                if (ext?.category != "MiscRobots" || d.thingClass == null) continue;
                if (d.thingClass.FullName == MiscRobotsModule.RobotClass) Bots.Add(d);
                else if (d.thingClass.FullName == StationClass) Stations.Add(d);
            }
        }

        static bool collected;
        static void Ensure() { if (!collected) { collected = true; Collect(); } }

        public static bool IsDevilsBot(ThingDef d) { Ensure(); return d != null && Bots.Contains(d); }
        public static bool IsBotDef(Def d)
        {
            Ensure();
            return d is ThingDef td ? Bots.Contains(td) || Stations.Contains(td) : d is PawnKindDef k && Bots.Contains(k.race);
        }

        static FieldInfo skillsField, levelField;

        /// <summary>
        /// Writes the settings onto every Devil's bot def (invincible, battery, speeds, carry, skill level). While the family does not work
        /// (switched off with "switched-off areas also stop what stands") the bots are plain robots instead (<see cref="Plain"/>).
        /// </summary>
        public static void Apply(MiscRobotsModule m)
        {
            Ensure();
            if (!DNDMAreas.Works("MiscRobots/Bots")) { Plain(); return; }
            foreach (var d in Bots)
            {
                int t = Mathf.Clamp(d.GetModExtension<DNDMDefExtension>()?.tier ?? 1, 1, 3) - 1;
                d.SetStatBaseValue(StatDefOf.IncomingDamageFactor, m.botInvincible ? 0f : 1f);
                d.SetStatBaseValue(StatDefOf.RestFallRateFactor, m.botNoBattery ? 0.0001f : 1f);
                d.SetStatBaseValue(StatDefOf.WorkSpeedGlobal, m.botWorkSpeed[t]);
                d.SetStatBaseValue(StatDefOf.MoveSpeed, m.botMoveSpeed[t]);
                d.SetStatBaseValue(StatDefOf.CarryingCapacity, m.botCarry[t]);
                SetSkills(d, m.botSkill[t]);
            }
            ClearStatCaches();
        }

        /// <summary>
        /// A stopped Devil's bot is an ordinary robot: the stats of Misc. Robots' own hauler (AIRobot_Hauler; without it the stats'
        /// defaults), damage and battery drain as usual. Skill levels stay (they are rolled once, when a bot is made).
        /// </summary>
        public static void Plain()
        {
            Ensure();
            var refBot = DefDatabase<ThingDef>.GetNamedSilentFail("AIRobot_Hauler");
            float Of(StatDef s) => refBot != null ? refBot.GetStatValueAbstract(s) : s.defaultBaseValue;
            float dmg = Of(StatDefOf.IncomingDamageFactor), rest = Of(StatDefOf.RestFallRateFactor), work = Of(StatDefOf.WorkSpeedGlobal),
                  move = Of(StatDefOf.MoveSpeed), carry = Of(StatDefOf.CarryingCapacity);
            foreach (var d in Bots)
            {
                d.SetStatBaseValue(StatDefOf.IncomingDamageFactor, dmg);
                d.SetStatBaseValue(StatDefOf.RestFallRateFactor, rest);
                d.SetStatBaseValue(StatDefOf.WorkSpeedGlobal, work);
                d.SetStatBaseValue(StatDefOf.MoveSpeed, move);
                d.SetStatBaseValue(StatDefOf.CarryingCapacity, carry);
            }
            ClearStatCaches();
        }

        static void ClearStatCaches()
        {
            StatDefOf.IncomingDamageFactor.Worker?.TryClearCache();
            StatDefOf.RestFallRateFactor.Worker?.TryClearCache();
            StatDefOf.WorkSpeedGlobal.Worker?.TryClearCache();
            StatDefOf.MoveSpeed.Worker?.TryClearCache();
            StatDefOf.CarryingCapacity.Worker?.TryClearCache();
        }

        static void SetSkills(ThingDef d, int level)
        {
            try
            {
                skillsField ??= AccessTools.Field(d.GetType(), "robotSkills");
                if (!(skillsField?.GetValue(d) is IList list)) return;
                foreach (var s in list)
                {
                    if (s == null) continue;
                    levelField ??= AccessTools.Field(s.GetType(), "level");
                    levelField?.SetValue(s, level);
                }
            }
            catch (Exception e) { OtherMods.Once("botskills", "Devil's Bots: skill levels could not be set (" + e.Message + "). Probably a Misc. Robots update: tell the author."); }
        }

        // ---------------- the station's two members (reflection, once) ----------------
        static bool looked;
        static FieldInfo spawnedOnce;
        static MethodInfo notifySpawn;

        static bool Members(Thing station)
        {
            if (!looked)
            {
                looked = true;
                var t = AccessTools.TypeByName(StationClass);
                spawnedOnce = t == null ? null : AccessTools.Field(t, "robotSpawnedOnce");
                notifySpawn = t == null ? null : AccessTools.Method(t, "Notify_SpawnBot");
                if (spawnedOnce == null || notifySpawn == null)
                    OtherMods.Once("botstation", "Misc. Robots: station members robotSpawnedOnce / Notify_SpawnBot not found; Devil's bot stations do not send their bot out by themselves (the station's own button still works). Probably a Misc. Robots update: tell the author.");
            }
            return spawnedOnce != null && notifySpawn != null && spawnedOnce.DeclaringType.IsInstanceOfType(station);
        }

        /// <summary>True once the station has sent its bot out at least once (Misc. Robots' own flag).</summary>
        public static bool SpawnedOnce(Thing station) => Members(station) && (bool)spawnedOnce.GetValue(station);

        /// <summary>Asks the station to send its bot out (Misc. Robots spawns it within 15 ticks).</summary>
        public static bool RequestSpawn(Thing station)
        {
            if (!Members(station)) return false;
            notifySpawn.Invoke(station, null);
            return true;
        }
    }

    public class CompProperties_DNDMBotStation : CompProperties
    {
        public CompProperties_DNDMBotStation() { compClass = typeof(CompDNDMBotStation); }
    }

    /// <summary>
    /// A Devil's bot station sends its bot out by itself the first time it stands (setting botAutoSpawn). Checked every 250 ticks
    /// from the station's own tick (Misc. Robots stations tick normally); after that Misc. Robots' own station logic takes over.
    /// </summary>
    public class CompDNDMBotStation : ThingComp
    {
        public override void CompTick()
        {
            base.CompTick();
            if (!parent.IsHashIntervalTick(250)) return;
            var m = MiscRobotsModule.Instance;
            if (m == null || !m.botAutoSpawn || !parent.Spawned || parent.Faction != Faction.OfPlayer || !DNDMAreas.DefWorks(parent.def)) return;
            if (!DevilsBots.SpawnedOnce(parent)) DevilsBots.RequestSpawn(parent);
        }
    }
}
