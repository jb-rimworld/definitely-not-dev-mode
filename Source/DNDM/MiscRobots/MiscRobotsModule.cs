using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's things for Misc. Robots" (area id "MiscRobots", only when Misc. Robots is active; defs in Areas/MiscRobots,
    /// LoadFolders IfModActive="Haplo.Miscellaneous.Robots"; Misc. Robots++ bots count too, they are the same pawn class).
    /// One family: Devil's Robot Station. Every player bot on its map gets the hediff DNDM_MiscRobots_Warranty
    /// (restFallFactor 0 = the battery never drains, IncomingDamageFactor x0 = no damage), its battery topped up and its
    /// wounds healed. A bot is recognised by its class AIRobot.X2_AIRobot (guarded reflection, one log line if it is gone).
    /// </summary>
    public sealed class MiscRobotsModule : DNDMModule
    {
        public const string PackageId = "Haplo.Miscellaneous.Robots";
        public const string RobotClass = "AIRobot.X2_AIRobot";
        public static MiscRobotsModule Instance;

        public override string Id => "MiscRobots";
        public override int Order => 1110;
        public override bool Available => OtherMods.Active(PackageId);
        public override int ArchitectSection => OtherMods.Section;

        // ---------------- settings ----------------
        /// <summary>Set the bot's battery (Need_Rest) to full on every pulse.</summary>
        public bool topUpBattery = true;
        /// <summary>Severity of wounds healed per bot and pulse (250 ticks). 0 = no healing (bots still take no new damage).</summary>
        public float healPerPulse = 5f;

        static Type robotType;
        static bool looked;

        public MiscRobotsModule() { Instance = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref topUpBattery, "MiscRobots_topUpBattery", true);
            Scribe_Values.Look(ref healPerPulse, "MiscRobots_healPerPulse", 5f);
            healPerPulse = Mathf.Clamp(healPerPulse, 0f, 1000f);
        }

        public override void OnDefsLoaded() => RobotType();

        public static Type RobotType()
        {
            if (!looked)
            {
                looked = true;
                robotType = AccessTools.TypeByName(RobotClass);
                if (robotType == null) OtherMods.Once("robottype", "Misc. Robots: class " + RobotClass + " not found; Devil's Robot Stations stay idle. Probably a Misc. Robots update: tell the author.");
            }
            return robotType;
        }

        public static bool IsRobot(Pawn p)
        {
            var t = RobotType();
            return t != null && t.IsInstanceOfType(p);
        }
    }

    public class CompDevilsRobotStation : CompDNDMHediffAura
    {
        protected override bool Wants(Pawn p) => MiscRobotsModule.IsRobot(p);

        protected override void OnPulse(Pawn p, Hediff h)
        {
            var m = MiscRobotsModule.Instance;
            if (m == null || m.topUpBattery)
            {
                var rest = p.needs?.rest;
                if (rest != null && rest.CurLevel < 1f) rest.CurLevel = 1f;
            }
            float heal = m != null ? m.healPerPulse : 5f;
            if (heal <= 0f) return;
            List<Hediff> hs = p.health.hediffSet.hediffs;
            for (int i = hs.Count - 1; i >= 0 && heal > 0f; i--)
            {
                if (!(hs[i] is Hediff_Injury inj)) continue;
                float a = Mathf.Min(heal, inj.Severity);
                inj.Heal(a);
                heal -= a;
            }
        }

        public override string CompInspectStringExtra()
        {
            if (MiscRobotsModule.RobotType() == null) return "DNDM_MiscRobots_NoClass".Translate();
            if (!parent.Spawned) return null;
            int n = 0;
            foreach (var p in parent.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)) if (MiscRobotsModule.IsRobot(p)) n++;
            return "DNDM_MiscRobots_Covered".Translate(n);
        }
    }
}
