#if JB_TESTS
// dndm.shots: every building of the DLC areas placed on a test field, one screenshot per area at a close and at the normal game zoom.
// (The Angel's gallery pictures: dndm.angelshots, AngelShotSuite.cs.)
// Only with JB_UI_SHOTS (screenshots land in that folder):
//   JB_UI_SHOTS=1 JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.shots <label>
using System.Collections.Generic;
using System.Linq;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AreaShotSuite : KitTestSuite
    {
        public override string Name => "dndm.shots";
        public override int MaxTicks => 20000;
        public override bool ExplicitOnly => true;

        static readonly string[] Areas = { "Genes", "Ideology", "Royalty", "Gravship", "Anomaly" };

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            t.Check(ShotDir != null, "JB_UI_SHOTS is set (" + ShotDir + ")");
            if (ShotDir == null) yield break;
            if (!Field(map, 26, 14, out var r)) { t.Check(false, "a free 26x14 field"); yield break; }
            // daylight: put the clock to noon so the shots show the art, not the night
            int hour = GenLocalDate.HourOfDay(map);
            if (hour < 9 || hour > 16) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + ((36 - hour) % 24) * 2500);
            foreach (var area in Areas)
            {
                var defs = AreaDefs(area);
                if (defs.Count == 0) { t.Note(area + ": no buildings (DLC missing)"); continue; }
                Clear(map, r);
                foreach (var c in r) { if (area == "Gravship") Substructure(map, c); else if (map.terrainGrid.FoundationAt(c) == null) map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete); }
                var made = new List<Thing>();
                int x = r.minX + 1, z = r.maxZ - 1, rowH = 0;
                foreach (var d in defs)
                {
                    var size = d.Size;
                    if (x + size.x > r.maxX) { x = r.minX + 1; z -= rowH + 2; rowH = 0; }
                    if (z - size.z < r.minZ) { t.Note(area + ": field full, " + d.defName + " not placed"); break; }
                    var rot = d.rotatable ? Rot4.South : Rot4.North;
                    var cell = new IntVec3(x + (size.x - 1) / 2, 0, z - size.z / 2);
                    try { made.Add(Put(map, d, cell, rot)); } catch (System.Exception e) { t.Note(d.defName + ": " + e.Message); }
                    x += size.x + 2;
                    rowH = Mathf.Max(rowH, size.z);
                }
                t.Check(made.Count == defs.Count, area + ": " + made.Count + " of " + defs.Count + " buildings placed");
                Find.Selector.ClearSelection();
                foreach (var size in new[] { 9f, 16f })
                {
                    foreach (var w in Find.WindowStack.Windows.ToList()) if (w is LudeonTK.EditWindow_Log || w is Dialog_MessageBox || w is FloatMenu) w.Close(false);
                    Find.CameraDriver.SetRootPosAndSize(r.CenterCell.ToVector3Shifted(), size);
                    foreach (var y in t.Frames(6)) yield return y;
                    t.Check(Shot(t, "dndm_area_" + area + "_" + (size < 12f ? "close" : "normal")), area + " screenshot at zoom " + size);
                    foreach (var y in t.Frames(3)) yield return y;
                }
                foreach (var m in made) Gone(m);
            }
            Clear(map, r);
        }
    }
}
#endif
