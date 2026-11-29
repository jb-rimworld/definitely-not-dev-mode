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
    /// <summary>Angel's Feather Floor: terrain lookup (tier by terrain) for the move-cost patch.</summary>
    public static class AngelHomeFloor
    {
        static readonly Dictionary<TerrainDef, int> tiers = new Dictionary<TerrainDef, int>();
        public static bool Any => tiers.Count > 0;

        internal static void Rebuild(TerrainDef[] floors)
        {
            tiers.Clear();
            for (int i = 0; i < floors.Length; i++) if (floors[i] != null) tiers[floors[i]] = i + 1;
        }

        public static bool TryTier(TerrainDef t, out int tier) => tiers.TryGetValue(t, out tier);

        /// <summary>Who the floor slows: colonists and slaves of the player, and (setting) the player's animals. Nobody else.</summary>
        public static bool Slows(Pawn p, AngelHomeModule m)
        {
            if (p == null || p.Faction != Faction.OfPlayerSilentFail) return false;
            if (p.RaceProps.Humanlike) return true;
            return m.featherAnimals && p.RaceProps.Animal;
        }

        /// <summary>The move cost of a cell of this terrain after the floor: the vanilla number divided by the floor's speed (never above vanilla's 450).</summary>
        public static float Slowed(float cost, int tier, AngelHomeModule m)
        {
            float speed = Mathf.Clamp(AngelHomeModule.At(m.featherSpeed, tier), 0.05f, 1f);
            float slowed = Mathf.Min(cost / speed, 450f);
            return slowed > cost ? slowed : cost;
        }
    }

    /// <summary>
    /// The per-cell move cost (the same hook the Devil's mud floor uses): on a Feather Floor only the player's colonists (and colony
    /// animals) pay more. A recursion guard keeps a pawn that copies another pawn's locomotion from being scaled twice.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_AngelHomeFeatherFloor
    {
        [ThreadStatic] static int depth;

        static MethodBase TargetMethod() => AccessTools.Method(typeof(Pawn_PathFollower), "CostToMoveIntoCell", new[] { typeof(Pawn), typeof(IntVec3) });

        static bool Prepare()
        {
            if (TargetMethod() != null) return true;
            DNDMLog.Warn("AngelHome: Pawn_PathFollower.CostToMoveIntoCell(Pawn, IntVec3) not found; the Feather Floor does nothing.");
            return false;
        }

        static void Prefix() { depth++; }

        static void Postfix(Pawn pawn, IntVec3 c, ref float __result)
        {
            if (depth != 1 || !AngelHomeFloor.Any) return;
            Map map = pawn?.Map;
            if (map == null) return;
            if (!AngelHomeFloor.TryTier(c.GetTerrain(map), out int tier)) return;
            var m = AngelHomeModule.Instance;
            if (m == null || !AngelHomeModule.FamWorks(AngelHomeModule.FeatherFloor)) return;
            if (!AngelHomeFloor.Slows(pawn, m)) return;
            __result = AngelHomeFloor.Slowed(__result, tier, m);
        }

        static void Finalizer() { if (depth > 0) depth--; }
    }
}
