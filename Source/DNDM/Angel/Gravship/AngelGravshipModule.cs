using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's gravship (Odyssey): slower engines, thirstier fuel. One family, three tiers, whole map (the strongest one counts):
    /// Gravity Snag: a grav engine on its map cools down x2 / 3 / 5 as long after a launch and its flights burn x1.5 / 2 / 3 the fuel
    /// (range planning and the real consumption; see <see cref="Patch_AngelSnagFuelUse"/> and <see cref="Patch_AngelSnagLaunch"/>).
    /// Defs live in Areas/AngelGravship (only with Odyssey).
    /// </summary>
    public sealed class AngelGravshipModule : DNDMAngelModule
    {
        public static AngelGravshipModule Instance;
        public AngelGravshipModule() { Instance = this; }
        public override string Id => "AngelGravship";
        public override int Order => 2150;
        public override bool Available => ModsConfig.OdysseyActive;

        public static readonly string[] FamName = { "Snag" };

        // ---------------- settings (tools/settings/parts/angelgravship.py) ----------------
        public bool[] on = { true };
        public float[] cooldownFactor = { 2f, 3f, 5f };
        public float[] fuelFactor = { 1.5f, 2f, 3f };

        public readonly AngelFamilyTier Snag = new AngelFamilyTier("AngelGravship", "Snag");

        public int SnagOn(Map map) => Snag.On(map);
        public float CooldownFactor(int t) => Mathf.Max(1f, cooldownFactor[Mathf.Clamp(t, 1, 3) - 1]);
        public float FuelFactor(int t) => Mathf.Max(1f, fuelFactor[Mathf.Clamp(t, 1, 3) - 1]);

        public override void OnDefsLoaded() { Instance = this; Snag.Reset(); }

        public override void Apply()
        {
            Instance = this;
            for (int i = 0; i < 3; i++)
            {
                cooldownFactor[i] = Mathf.Clamp(cooldownFactor[i], 1f, 100f);
                fuelFactor[i] = Mathf.Clamp(fuelFactor[i], 1f, 20f);
            }
            AngelFamilyTier.ResetAll();
            var d = Snag.Defs;
            for (int t = 1; t <= 3; t++)
                FaithUtil.SetText(d[t - 1], "DNDM_AngelGravship_Label_Snag", t, "DNDM_AngelGravship_Desc_Snag".Translate(
                    DNDMText.Dec(CooldownFactor(t), "0.##"), DNDMText.Dec(FuelFactor(t), "0.##")).Resolve());
        }

        public override string SubAreaOf(Def d) => d is ThingDef td && Snag.Owns(td) ? FamName[0] : null;

        public override bool SubAreaOn(string sub) => sub != FamName[0] || on[0];

        // ---------------- the path fuel cost cache of GravshipUtility ----------------
        static System.Reflection.FieldInfo cachedOrigin;
        static bool cacheTried;

        /// <summary>
        /// Vanilla caches the last path fuel cost by origin and destination only (not by the fuel factor) and the launch itself asks
        /// without a factor, so it burns whatever the destination picker computed last. Before a launch with a Snag the cache is
        /// forgotten and filled again with the engine's real factor: the launch burns exactly the cost the player was shown.
        /// </summary>
        public static void PrimeFuelCost(Building_GravEngine engine, PlanetTile to)
        {
            if (engine?.Map == null) return;
            if (!cacheTried)
            {
                cacheTried = true;
                try { cachedOrigin = AccessTools.Field(typeof(GravshipUtility), "cachedOrigin"); if (cachedOrigin != null && cachedOrigin.FieldType != typeof(PlanetTile)) cachedOrigin = null; }
                catch (Exception e) { DNDMLog.Warn("AngelGravship: fuel cost cache not found (" + e.Message + ")."); }
            }
            if (cachedOrigin == null) return;
            cachedOrigin.SetValue(null, PlanetTile.Invalid);
            GravshipUtility.TryGetPathFuelCost(engine.Map.Tile, to, out _, out _, 10f, engine.FuelUseageFactor);
        }
    }

    /// <summary>
    /// Angel's Gravity Snag: the engine's fuel use factor (1 - fuel savings) x factor. Postfix on the savings getter (a loop, never
    /// inlined) instead of the one-line FuelUseageFactor: savings = 1 - k x (1 - savings), so FuelUseageFactor = k x vanilla. Range
    /// planning (MaxDistForFuel), the destination check and the inspect pane all read it.
    /// </summary>
    [HarmonyPatch(typeof(Building_GravEngine), nameof(Building_GravEngine.FuelSavingsPercent), MethodType.Getter)]
    public static class Patch_AngelSnagFuelUse
    {
        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Postfix(Building_GravEngine __instance, ref float __result)
        {
            var m = AngelGravshipModule.Instance;
            if (m == null || __instance?.Map == null) return;
            int t = m.SnagOn(__instance.Map);
            if (t <= 0) return;
            __result = 1f - m.FuelFactor(t) * (1f - __result);
        }
    }

    /// <summary>
    /// Angel's Gravity Snag at launch (Building_GravEngine.ConsumeFuel: fuel and cooldown): the fuel cost is computed with the raised
    /// factor (<see cref="AngelGravshipModule.PrimeFuelCost"/>), and the cooldown vanilla just set is stretched x factor.
    /// </summary>
    [HarmonyPatch(typeof(Building_GravEngine), nameof(Building_GravEngine.ConsumeFuel))]
    public static class Patch_AngelSnagLaunch
    {
        static bool Prepare() => ModsConfig.OdysseyActive;

        static void Prefix(Building_GravEngine __instance, PlanetTile tile, out int __state)
        {
            __state = 0;
            var m = AngelGravshipModule.Instance;
            if (m == null || __instance?.Map == null) return;
            __state = m.SnagOn(__instance.Map);
            if (__state <= 0) return;
            try { AngelGravshipModule.PrimeFuelCost(__instance, tile); }
            catch (Exception e) { OtherMods.Once("angelsnagfuel", "Angel's Gravity Snag: fuel cost failed (" + e.Message + ")."); }
        }

        static void Postfix(Building_GravEngine __instance, int __state)
        {
            var m = AngelGravshipModule.Instance;
            if (m == null || __state <= 0) return;
            int now = GenTicks.TicksGame;
            int left = __instance.cooldownCompleteTick - now;
            if (left <= 0) return;
            __instance.cooldownCompleteTick = now + (int)Math.Min(int.MaxValue / 4, (long)Math.Round(left * (double)m.CooldownFactor(__state)));
        }
    }
}
