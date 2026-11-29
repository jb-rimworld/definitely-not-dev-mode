#if JB_TESTS
// dndm.angelgravship: Angel's Gravity Snag (Odyssey). Real effects on a real grav engine on substructure with two vanilla chemfuel
// tanks: the engine's fuel use factor, the chemfuel a real Building_GravEngine.ConsumeFuel(tile) burns and the cooldown it sets.
//   JBFramework/tools/jbmod <DNDM> test dndm.angelgravship <label>
using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AngelGravshipSuite : KitTestSuite
    {
        public override string Name => "dndm.angelgravship";
        public override int MaxTicks => 6000;

        readonly List<Thing> made = new List<Thing>();
        readonly List<(IntVec3 c, TerrainDef t)> terrain = new List<(IntVec3, TerrainDef)>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef D(int tier) => AngelDlcAKit.Def("AngelGravship", "Snag", tier);

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            if (!ModsConfig.OdysseyActive) { t.Check(AngelGravshipModule.Instance == null || !AngelGravshipModule.Instance.Available, "without Odyssey the area is absent"); yield break; }
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                foreach (var (c, tr) in terrain) { var tg = t.Map.terrainGrid; if (tg.FoundationAt(c) != null) tg.RemoveFoundation(c, false); if (tr != null && !tr.isFoundation && tg.TerrainAt(c) != tr) tg.SetTerrain(c, tr); }
                terrain.Clear();
                AngelFamilyTier.ResetAll();
            }
        }

        /// <summary>A tile of the map's layer 8 to 14 tiles away (path cost 80 to 140 chemfuel: above vanilla's 50 minimum, below the tanks x3).</summary>
        static PlanetTile FarTile(PlanetTile from)
        {
            var seen = new HashSet<PlanetTile> { from };
            var frontier = new List<PlanetTile> { from };
            var nb = new List<PlanetTile>();
            for (int depth = 0; depth < 14 && frontier.Count > 0; depth++)
            {
                var next = new List<PlanetTile>();
                foreach (var f in frontier)
                {
                    nb.Clear();
                    Find.WorldGrid.GetTileNeighbors(f, nb);
                    foreach (var n in nb) if (seen.Add(n)) next.Add(n);
                }
                frontier = next;
                if (depth >= 8)
                    foreach (var c in frontier)
                    {
                        int d = Find.WorldGrid.TraversalDistanceBetween(from, c);
                        if (d >= 8 && d <= 14) return c;
                    }
            }
            return PlanetTile.Invalid;
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = AngelGravshipModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "AngelGravship module registered");
            if (m == null) yield break;
            AngelDlcAKit.CheckDefs(t, "AngelGravship", "Snag");
            t.Check(Patched(typeof(Building_GravEngine), "FuelSavingsPercent", HarmonyLib.MethodType.Getter) && Patched(typeof(Building_GravEngine), "ConsumeFuel"), "engine fuel savings and launch (ConsumeFuel) are patched");
            bool en = !(LanguageDatabase.activeLanguage?.folderName ?? "").StartsWith("German");
            t.Check(D(1).description.Contains(en ? "x1.5" : "x1,5") && D(3).description.Contains("x5"), "descriptions carry the numbers of the settings (fuel x1.5, cooldown x5)");
            if (!Field(map, 12, 10, out var r)) { t.Check(false, "a free 12x10 area"); yield break; }
            Clear(map, r);
            foreach (var c in r) { terrain.Add((c, map.terrainGrid.TerrainAt(c))); Substructure(map, c); }
            var engine = Keep(Put(map, ThingDefOf.GravEngine, r.CenterCell)) as Building_GravEngine;
            var tankA = Keep(Put(map, ThingDefOf.ChemfuelTank, r.CenterCell + new IntVec3(4, 0, 0)));
            var tankB = Keep(Put(map, ThingDefOf.ChemfuelTank, r.CenterCell + new IntVec3(-4, 0, 0)));
            yield return 30;
            var tanks = new[] { tankA, tankB }.Select(x => x?.TryGetComp<CompRefuelable>()).Where(x => x != null).ToList();
            void Fill() { foreach (var f in tanks) f.Refuel(f.Props.fuelCapacity - f.Fuel); }
            Fill();
            t.Check(engine != null && engine.Spawned && tanks.Count == 2 && engine.TotalFuel >= 499f, "a grav engine on substructure with two full chemfuel tanks (" + engine?.TotalFuel + ")");
            if (engine == null || engine.TotalFuel < 300f) yield break;
            var tile = FarTile(map.Tile);
            int dist = tile.Valid ? Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile) : -1;
            t.Check(tile.Valid, "a destination " + dist + " tiles away");
            if (!tile.Valid) yield break;
            int oldCd = engine.cooldownCompleteTick;

            // ---------------- baseline -----------------------------------------------------------------------------------------------
            float f0 = engine.FuelUseageFactor;
            AngelGravshipModule.PrimeFuelCost(engine, tile);
            float tot0 = engine.TotalFuel;
            engine.cooldownCompleteTick = -1;
            engine.ConsumeFuel(tile);
            float burn0 = tot0 - engine.TotalFuel;
            int cd0 = engine.cooldownCompleteTick - Find.TickManager.TicksGame;
            t.Check(burn0 > 51f && cd0 > 0, "vanilla launch: " + burn0.ToString("0.#") + " chemfuel, cooldown " + cd0 + " ticks (fuel factor " + f0 + ")");

            // ---------------- Snag Mk. I ---------------------------------------------------------------------------------------------
            var snag = Keep(AngelDlcAKit.Place(map, D(1), r.CenterCell + new IntVec3(0, 0, 6)));
            t.Check(m.SnagOn(map) == 1, "Gravity Snag Mk. I counts (it need not stand on the ship)");
            float f1 = engine.FuelUseageFactor;
            t.Check(Mathf.Abs(f1 - f0 * 1.5f) < 0.001f, "fuel use factor " + f0 + " → " + f1 + " (x1.5): range and cost in the destination picker follow");
            Fill();
            float tot1 = engine.TotalFuel;
            engine.cooldownCompleteTick = -1;
            engine.ConsumeFuel(tile);
            float burn1 = tot1 - engine.TotalFuel;
            int cd1 = engine.cooldownCompleteTick - Find.TickManager.TicksGame;
            t.Check(Mathf.Abs(burn1 - burn0 * 1.5f) < 1f, "launch with Mk. I burns " + burn0.ToString("0.#") + " → " + burn1.ToString("0.#") + " chemfuel (x1.5)");
            t.Check(Mathf.Abs(cd1 - cd0 * 2) <= 2, "cooldown " + cd0 + " → " + cd1 + " ticks (x2)");

            // ---------------- Mk. III by tier change -----------------------------------------------------------------------------------
            var snag3 = KitTiers.Swap(snag, KitTiers.SiblingAt(snag.def, 3)); made.Remove(snag); Keep(snag3);
            t.Check(snag3?.def == D(3) && m.SnagOn(map) == 3, "tier change Mk. I → Mk. III");
            Fill();
            float tot3 = engine.TotalFuel;
            engine.cooldownCompleteTick = -1;
            engine.ConsumeFuel(tile);
            float burn3 = tot3 - engine.TotalFuel;
            int cd3 = engine.cooldownCompleteTick - Find.TickManager.TicksGame;
            t.Check(Mathf.Abs(burn3 - burn0 * 3f) < 1.5f && Mathf.Abs(cd3 - cd0 * 5) <= 5, "Mk. III: " + burn3.ToString("0.#") + " chemfuel (x3), cooldown " + cd3 + " (x5)");

            // ---------------- off switch, switch-off rule, removal -----------------------------------------------------------------------
            snag3.TryGetComp<CompFlickable>().SwitchIsOn = false;
            t.Check(m.SnagOn(map) == 0 && Mathf.Abs(engine.FuelUseageFactor - f0) < 0.001f, "switched off: fuel factor back to " + engine.FuelUseageFactor);
            snag3.TryGetComp<CompFlickable>().SwitchIsOn = true;
            g.Set("dndm.angelgravshipOnSnag", false); g.Set("dndm.offStopsStanding", true); Apply();
            t.Check(m.SnagOn(map) == 0 && Mathf.Abs(engine.FuelUseageFactor - f0) < 0.001f, "family off + \"switched-off areas also stop\": no effect");
            g.Set("dndm.angelgravshipOnSnag", true); g.Set("dndm.offStopsStanding", false); Apply();
            t.Check(m.SnagOn(map) == 3, "family on again: Mk. III counts");
            Gone(snag3);
            Fill();
            float totB = engine.TotalFuel;
            engine.cooldownCompleteTick = -1;
            AngelGravshipModule.PrimeFuelCost(engine, tile);
            engine.ConsumeFuel(tile);
            float burnB = totB - engine.TotalFuel;
            int cdB = engine.cooldownCompleteTick - Find.TickManager.TicksGame;
            t.Check(Mathf.Abs(engine.FuelUseageFactor - f0) < 0.001f && Mathf.Abs(burnB - burn0) < 0.5f && Mathf.Abs(cdB - cd0) <= 1, "snag gone: factor, fuel and cooldown back to vanilla (" + burnB.ToString("0.#") + ", " + cdB + ")");
            engine.cooldownCompleteTick = oldCd;
        }
    }
}
#endif
