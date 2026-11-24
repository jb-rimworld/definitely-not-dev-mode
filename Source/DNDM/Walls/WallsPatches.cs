using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// M3, the building rule: Devil's things are free; Devil's Walls and Instant Doors take exactly one unit of any material.
    /// Vanilla turns costStuffCount 1 into round(1 / VolumePerUnit) units, i.e. 10 for small-volume materials (silver,
    /// gold, ...). This postfix pins every stuffed DNDM def to exactly 1 unit. One list per (def, material), never shared.
    /// </summary>
    [HarmonyPatch]
    static class Patch_DNDMOneUnit
    {
        static MethodBase target;
        static readonly Dictionary<(BuildableDef, ThingDef), List<ThingDefCountClass>> cache = new Dictionary<(BuildableDef, ThingDef), List<ThingDefCountClass>>();
        static HashSet<BuildableDef> stuffed;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(CostListCalculator), "CostListAdjusted", new[] { typeof(BuildableDef), typeof(ThingDef), typeof(bool) });
            if (target == null) DNDMLog.Warn("Walls: CostListCalculator.CostListAdjusted not found; small-volume materials cost 10 units for Devil's walls and doors.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static bool IsOneUnitDef(BuildableDef d)
        {
            if (stuffed == null)
            {
                if (DefDatabase<ThingDef>.DefCount == 0) return false;
                stuffed = new HashSet<BuildableDef>();
                foreach (var t in DefDatabase<ThingDef>.AllDefsListForReading)
                    if (t.MadeFromStuff && t.GetModExtension<DNDMDefExtension>() != null) stuffed.Add(t);
            }
            return stuffed.Contains(d);
        }

        static void Postfix(BuildableDef __0, ThingDef __1, ref List<ThingDefCountClass> __result)
        {
            if (__0 == null || __1 == null || !IsOneUnitDef(__0)) return;
            var key = (__0, __1);
            if (!cache.TryGetValue(key, out var list))
            {
                list = new List<ThingDefCountClass> { new ThingDefCountClass(__1, 1) };
                cache[key] = list;
            }
            __result = list;
        }
    }

    /// <summary>
    /// B3: a door blueprint on a Devil's wall. Vanilla's BlocksConstruction has a "door over wall" exception for
    /// <c>ThingDefOf.Wall</c> that sits behind an earlier SpawningWipes check, so in 1.7 a builder first deconstructs the wall
    /// (vanilla walls included). For Devil's walls the blocker is dropped: the frame then replaces the wall when it is placed
    /// (Blueprint.TryReplaceWithSolidThing wipes it with DestroyMode.Deconstruct, so the unit of material comes back).
    /// Also applies to other mods' doors (anything with building.canPlaceOverWall).
    /// </summary>
    [HarmonyPatch]
    static class Patch_DoorOverDevilsWall
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(GenConstruct), nameof(GenConstruct.BlocksConstruction), new[] { typeof(Thing), typeof(Thing) });
            if (target == null) DNDMLog.Warn("Walls: GenConstruct.BlocksConstruction not found; doors on Devil's walls deconstruct the wall first.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static void Postfix(Thing constructible, Thing t, ref bool __result)
        {
            if (!__result || t == null || constructible == null) return;
            if (t.def.GetModExtension<DNDMWallExt>() == null) return;
            if (!(constructible is Blueprint) && !(constructible is Frame)) return;
            var built = constructible.def.entityDefToBuild as ThingDef;
            if (built?.building != null && built.building.canPlaceOverWall) __result = false;
        }
    }
}
