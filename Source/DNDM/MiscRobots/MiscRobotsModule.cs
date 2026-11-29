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
    /// Family Station (no switch): Devil's Robot Station. Every player bot on its map gets the hediff DNDM_MiscRobots_Warranty
    /// (restFallFactor 0 = the battery never drains, IncomingDamageFactor x0 = no damage), its battery topped up and its
    /// wounds healed. A bot is recognised by its class AIRobot.X2_AIRobot (guarded reflection, one log line if it is gone).
    /// Family Bots (2.2, switch <see cref="botsOn"/>): the Devil's Bots, 10 kinds x Mk. I/II/III with a free station each
    /// (<see cref="DevilsBots"/>).
    /// </summary>
    public sealed class MiscRobotsModule : DNDMModule, IDNDMRestorable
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

        /// <summary>Devil's Bots in the architect menu (family "Bots").</summary>
        public bool botsOn = true;
        /// <summary>Devil's bots take no damage (IncomingDamageFactor 0 on their defs).</summary>
        public bool botInvincible = true;
        /// <summary>Devil's bots' battery practically never drains (RestFallRateFactor at vanilla's minimum 0.0001).</summary>
        public bool botNoBattery = true;
        /// <summary>A new Devil's bot station sends its bot out by itself.</summary>
        public bool botAutoSpawn = true;
        public float[] botWorkSpeed = { 3f, 6f, 12f };
        public float[] botMoveSpeed = { 8f, 14f, 24f };
        public float[] botCarry = { 150f, 600f, 3000f };
        public int[] botSkill = { 12, 20, 20 };

        static Type robotType;
        static bool looked;

        public MiscRobotsModule() { Instance = this; }


        public override void OnDefsLoaded()
        {
            RobotType();
            DevilsBots.Collect();
        }

        public override void Apply()
        {
            Instance = this;
            for (int i = 0; i < 3; i++)
            {
                botWorkSpeed[i] = Mathf.Clamp(botWorkSpeed[i], 0.1f, 1000f);
                botMoveSpeed[i] = Mathf.Clamp(botMoveSpeed[i], 0.5f, 200f);
                botCarry[i] = Mathf.Clamp(botCarry[i], 1f, 100000f);
                botSkill[i] = Mathf.Clamp(botSkill[i], 0, 20);
            }
            DevilsBots.Apply(this);
        }

        /// <summary>The area stopped (off with "also stop what stands"): the Devil's bots become plain robots (<see cref="DevilsBots.Plain"/>).</summary>
        public void RestoreVanilla()
        {
            Instance = this;
            DevilsBots.Plain();
        }

        public override string SubAreaOf(Def d) => DevilsBots.IsBotDef(d) ? "Bots" : null;
        public override bool SubAreaOn(string sub) => sub != "Bots" || botsOn;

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
