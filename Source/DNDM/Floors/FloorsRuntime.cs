using JBFramework;
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DNDM
{
    /// <summary>What a Floors-module terrain does. Set per def via <c>&lt;li Class="DNDM.DNDMFloorExt"&gt;&lt;kind&gt;...</c>.</summary>
    public enum DNDMFloorKind { None, Mud, Plasteel, Reality, Heal, Light, Fertile, Prison }

    /// <summary>Marks a terrain def as one of the DNDM floors and says which effect it carries.</summary>
    public class DNDMFloorExt : DefModExtension
    {
        public DNDMFloorKind kind = DNDMFloorKind.None;
    }

    /// <summary>Static data of one DNDM floor. The numbers (speed, mud, heal) are computed live from the settings by
    /// <see cref="FloorsModule.MoveMultFor"/> / <see cref="FloorsModule.HealAmountFor"/>, so they stay correct even while
    /// the category is switched off (Apply is not called then) or the global tier factors change.</summary>
    public sealed class FloorsInfo
    {
        public TerrainDef def;
        public DNDMFloorKind kind;
        public int tier;
    }

    /// <summary>O(1) terrain lookup caches for the floor effects (no def-extension scans in hot paths).</summary>
    public static class FloorsCache
    {
        public static readonly Dictionary<TerrainDef, FloorsInfo> All = new Dictionary<TerrainDef, FloorsInfo>();
        /// <summary>True when at least one speed/mud floor exists (lets the move-cost patch bail out first thing).</summary>
        public static bool AnyMove;
        public static bool AnyHeal;
        public static bool AnyPrison;

        public static void Rebuild()
        {
            All.Clear();
            AnyMove = false;
            AnyHeal = false;
            AnyPrison = false;
            foreach (var def in DefDatabase<TerrainDef>.AllDefsListForReading)
            {
                var ext = def.GetModExtension<DNDMFloorExt>();
                if (ext == null || ext.kind == DNDMFloorKind.None) continue;
                var dnd = def.GetModExtension<DNDMDefExtension>();
                All[def] = new FloorsInfo { def = def, kind = ext.kind, tier = dnd != null ? dnd.tier : 0 };
                if (ext.kind == DNDMFloorKind.Mud || ext.kind == DNDMFloorKind.Plasteel || ext.kind == DNDMFloorKind.Reality) AnyMove = true;
                if (ext.kind == DNDMFloorKind.Heal) AnyHeal = true;
                if (ext.kind == DNDMFloorKind.Prison) { AnyPrison = true; AnyMove = true; }
            }
        }
    }

    /// <summary>
    /// Speed and mud effect. One postfix on the per-cell move cost (the same hook MudAndPlasteelFloor uses), with a
    /// recursion guard so a pawn that copies another pawn's locomotion is not scaled twice. Cheap: one dictionary
    /// lookup per cell entered, and nothing at all while no DNDM speed/mud floor exists.
    /// </summary>
    [HarmonyPatch]
    public static class FloorsMoveCostPatch
    {
        [ThreadStatic] static int depth;

        static MethodBase TargetMethod() => AccessTools.Method(typeof(Pawn_PathFollower), "CostToMoveIntoCell", new[] { typeof(Pawn), typeof(IntVec3) });

        // Harmony skips the whole patch (instead of throwing) when the vanilla method is gone.
        static bool Prepare()
        {
            if (TargetMethod() != null) return true;
            DNDMLog.Warn("Floors: Pawn_PathFollower.CostToMoveIntoCell(Pawn, IntVec3) not found; floor speed/mud effects disabled.");
            return false;
        }

        static void Prefix() { depth++; }

        static void Postfix(Pawn pawn, IntVec3 c, ref float __result)
        {
            if (depth != 1 || !FloorsCache.AnyMove) return;
            var m = FloorsModule.Instance;
            if (m == null || !m.Works) return;
            Map map = pawn?.Map;
            if (map == null) return;
            TerrainDef terrain = c.GetTerrain(map);
            if (terrain == null || !FloorsCache.All.TryGetValue(terrain, out FloorsInfo info)) return;

            switch (info.kind)
            {
                case DNDMFloorKind.Mud:
                    {
                        float mult = m.MoveMultFor(info);
                        if (mult > 1f && (m.mudAffectsEveryone || IsHostileToPlayer(pawn)))
                        {
                            // Vanilla never lets a cell take longer than 450 ticks anyway (it speeds payment up beyond that).
                            float slowed = Mathf.Min(__result * mult, 450f);
                            if (slowed > __result) __result = slowed;
                        }
                        break;
                    }
                case DNDMFloorKind.Plasteel:
                case DNDMFloorKind.Reality:
                    __result = Mathf.Max(1f, __result * m.MoveMultFor(info));
                    break;
                case DNDMFloorKind.Prison:
                    if (pawn.IsPrisonerOfColony || (m.prisonSlowSlaves && pawn.IsSlaveOfColony))
                    {
                        float slowed = Mathf.Min(__result * m.PrisonSlowFor(info.tier), 450f);
                        if (slowed > __result) __result = slowed;
                    }
                    break;
            }
        }

        static void Finalizer() { if (depth > 0) depth--; }

        static bool IsHostileToPlayer(Pawn pawn)
        {
            Faction player = Faction.OfPlayerSilentFail;
            return player != null && pawn.HostileTo(player);
        }
    }

    /// <summary>The map component of saves made before 2.0's save support (it held nothing). Kept so they load; never written again.</summary>
    public sealed class FloorsPulseComponent : MapComponent
    {
        public FloorsPulseComponent(Map map) : base(map) { }
    }

    /// <summary>
    /// Healing floors. Terrain has no tick of its own, so this pulse looks at the spawned pawns every
    /// <see cref="FloorsModule.healInterval"/> ticks (default 2 s) and heals those standing on a healing tile.
    /// No allocations; skipped entirely when no healing floor def is loaded. One per map (<see cref="DNDMMaps"/>), nothing saved.
    /// </summary>
    public sealed class FloorsPulse
    {
        const float IllnessFactor = 0.1f;
        const float BloodLossFactor = 0.1f;
        readonly Map map;

        public FloorsPulse(Map map) { this.map = map; }

        public void Tick()
        {
            if (!FloorsCache.AnyHeal && !FloorsCache.AnyPrison) return;
            var m = FloorsModule.Instance;
            if (m == null || !m.Works) return;
            int interval = m.healInterval < 15 ? 15 : m.healInterval;
            if ((Find.TickManager.TicksGame + map.uniqueID * 7) % interval != 0) return;

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            TerrainGrid grid = map.terrainGrid;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.health == null) continue;
                if (p.health.hediffSet.hediffs.Count == 0 && !(FloorsCache.AnyPrison && p.IsPrisonerOfColony)) continue;
                TerrainDef t = grid.TerrainAt(p.Position);
                if (t == null || !FloorsCache.All.TryGetValue(t, out FloorsInfo info)) continue;
                if (info.kind == DNDMFloorKind.Prison)
                {
                    if (p.IsPrisonerOfColony) PrisonPulse(p, info.tier, interval, m);
                    continue;
                }
                if (info.kind != DNDMFloorKind.Heal) continue;
                if (!m.healAllFactions && !IsFriendly(p)) continue;
                HealPawn(p, m.HealAmountFor(info.tier), m);
            }
        }

        // Pawn_IdeoTracker.Certainty has a private setter, and OffsetCertainty throws a text mote every pulse.
        static AccessTools.FieldRef<Pawn_IdeoTracker, float> certaintyRef;
        static bool certaintyTried;

        /// <summary>Prison floor: softens resistance, will and ideoligion certainty and (optionally) heals.
        /// Amounts are per day in the settings and scaled down to one pulse here.</summary>
        static void PrisonPulse(Pawn p, int tier, int interval, FloorsModule m)
        {
            float perPulse = interval / 60000f;
            Pawn_GuestTracker g = p.guest;
            if (g != null)
            {
                if (g.resistance > 0f) g.resistance = Mathf.Max(0f, g.resistance - m.PrisonResistancePerDay(tier) * perPulse);
                if (g.will > 0f) g.will = Mathf.Max(0f, g.will - m.PrisonWillPerDay(tier) * perPulse);
            }
            if (p.ideo != null && ModsConfig.IdeologyActive && Find.IdeoManager != null && !Find.IdeoManager.classicMode)
            {
                if (!certaintyTried)
                {
                    certaintyTried = true;
                    try
                    {
                        if (AccessTools.Field(typeof(Pawn_IdeoTracker), "certaintyInt") != null)
                            certaintyRef = AccessTools.FieldRefAccess<Pawn_IdeoTracker, float>("certaintyInt");
                        else DNDMLog.Warn("Floors: Pawn_IdeoTracker.certaintyInt not found; prison floor will not lower certainty.");
                    }
                    catch (Exception e) { DNDMLog.Warn("Floors: certainty field not usable (" + e.Message + ")."); }
                }
                if (certaintyRef != null)
                {
                    ref float c = ref certaintyRef(p.ideo);
                    if (c > 0f) c = Mathf.Clamp01(c - m.PrisonCertaintyPerDay(tier) * perPulse);
                }
            }
            if (m.prisonHeal && p.health.hediffSet.hediffs.Count > 0) HealPawn(p, m.HealAmountFor(tier), m);
        }

        static bool IsFriendly(Pawn p)
        {
            Faction player = Faction.OfPlayerSilentFail;
            if (player == null) return false;
            return p.Faction == player || p.HostFaction == player;
        }

        static void HealPawn(Pawn p, float amount, FloorsModule m)
        {
            if (amount <= 0f) return;
            List<Hediff> hediffs = p.health.hediffSet.hediffs;
            // illnesses: severity drain as before (a tenth of the wound amount), parasites by chance (their severity never moves)
            float drain = amount * IllnessFactor;
            float chance = Mathf.Clamp01(amount * IllnessFactor);
            KitHealMask mask = m.healIllness
                ? DNDMHeal.Mask(false, false, true, m.healParasites, m.healModded, false)
                : KitHealMask.None;
            for (int i = hediffs.Count - 1; i >= 0; i--)
            {
                if (i >= hediffs.Count) continue;
                Hediff h = hediffs[i];
                if (h?.def == null) continue;
                if (h is Hediff_Injury injury)
                {
                    if (!DNDMHeal.WoundOk(injury, m.healScars)) continue;
                    injury.Heal(amount);
                }
                else if (h.def == HediffDefOf.BloodLoss)
                {
                    // blood loss is the floor's own business, as in 2.1: drained whether "Also fight illnesses" is on or not
                    if (KitHealth.IsCurable(h, KitHealMask.Acute)) DNDMHeal.Step(h, amount * BloodLossFactor, 0f);
                }
                else if (mask != KitHealMask.None && KitHealth.IsCurable(h, mask))
                {
                    DNDMHeal.Step(h, drain, chance);
                }
            }
        }
    }
}
