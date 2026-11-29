#if JB_TESTS
// dndm.rotate: every rotatable DNDM building places in all four rotations (footprint swaps, graphic resolves, interaction cell turns with it),
// every non-square building is rotatable, rotating Graphic_Single defs do not start upside down, and the art of every Graphic_Multi
// building exists for south, east and north (west is the mirrored east).
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.rotate <label>
using System;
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
    sealed class RotateSuite : KitTestSuite
    {
        public override string Name => "dndm.rotate";
        public override int MaxTicks => 20000;

        // buildings that are fixed on purpose: they live in a wall line, snap to a facing of their own, or are upright 1x1 art (see README "Rotation")
        static bool IsDndmBuilding(ThingDef d) => d.category == ThingCategory.Building && !d.IsBlueprint && !d.IsFrame
            && d.GetModExtension<DNDMDefExtension>() != null && d.designationCategory != null;

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            var all = DefDatabase<ThingDef>.AllDefsListForReading.Where(IsDndmBuilding).OrderBy(d => d.defName).ToList();
            t.Check(all.Count > 200, all.Count + " DNDM buildings found");
            var rotatable = all.Where(d => d.rotatable).ToList();
            var fixedOnes = all.Where(d => !d.rotatable).ToList();
            t.Note(rotatable.Count + " rotatable, " + fixedOnes.Count + " fixed");

            // rule 1: no non-square building is fixed (a 2x1 slab that cannot turn wastes space)
            var nonSquareFixed = fixedOnes.Where(d => d.size.x != d.size.z).Select(d => d.defName).ToList();
            t.Check(nonSquareFixed.Count == 0, "no non-square DNDM building is fixed" + (nonSquareFixed.Count > 0 ? ": " + string.Join(", ", nonSquareFixed) : ""));

            // rule 2: a rotating single sprite must not start upside down (menu icon and first ghost)
            var upsideDown = rotatable.Where(d => d.graphicData != null && d.graphicData.graphicClass == typeof(Graphic_Single) && d.graphicData.drawRotated
                && d.defaultPlacingRot == Rot4.South).Select(d => d.defName).ToList();
            t.Check(upsideDown.Count == 0, "no rotating Graphic_Single starts facing south" + (upsideDown.Count > 0 ? ": " + string.Join(", ", upsideDown) : ""));

            // rule 3: the plates and slabs of this round are rotatable (regression guard)
            string[] mustTurn = { "DNDM_Gravship_FuelTank_MkI", "DNDM_Gravship_GravAnchor", "DNDM_SolarPanel", "DNDM_Reactor_MkIII", "DNDM_Ideology_Altar_MkII",
                "DNDM_Fortune_SkyAltar_MkI", "DNDM_Royalty_Font_MkI", "DNDM_AngelThreats_Summoning_MkIII", "DNDM_Mechs_Gestator", "DNDM_Anomaly_HoldingPlatform_MkII",
                "DNDM_AngelThreats_Choir_MkI", "DNDM_Fortune_FortuneAltar_MkIII", "DNDM_Anomaly_GhoulTrough" };
            foreach (var n in mustTurn)
            {
                var d = T(n);
                if (d == null) { t.Note(n + ": def absent (DLC or mod missing)"); continue; }
                t.Check(d.rotatable, n + " is rotatable");
            }

            if (!Field(map, 22, 22, out var r)) { t.Check(false, "a free 22x22 field"); yield break; }
            var centre = r.CenterCell;
            int placed = 0, bad = 0;
            var problems = new List<string>();
            foreach (var d in rotatable)
            {
                var errs = new List<string>();
                for (int ri = 0; ri < 4; ri++)
                {
                    var rot = new Rot4(ri);
                    Clear(map, r);
                    Thing th = null;
                    try
                    {
                        th = Put(map, d, centre, rot);
                        if (th == null || !th.Spawned) { errs.Add(rot + ": not spawned"); continue; }
                        if (th.Rotation != rot) errs.Add(rot + ": rotation is " + th.Rotation);
                        var rect = th.OccupiedRect();
                        int ew = rot.IsHorizontal ? d.size.z : d.size.x, eh = rot.IsHorizontal ? d.size.x : d.size.z;
                        if (rect.Width != ew || rect.Height != eh) errs.Add(rot + ": footprint " + rect.Width + "x" + rect.Height + " expected " + ew + "x" + eh);
                        if (!rect.Cells.All(c => c.InBounds(map))) errs.Add(rot + ": cells out of the map");
                        var g = th.Graphic;
                        if (g == null) errs.Add(rot + ": no graphic");
                        else
                        {
                            var mat = g.MatAt(rot, th);
                            if (mat == null || mat == BaseContent.BadMat) errs.Add(rot + ": graphic " + g.GetType().Name + " has no material for this rotation");
                        }
                        if (d.hasInteractionCell)
                        {
                            var ic = th.InteractionCell;
                            if (rect.Contains(ic)) errs.Add(rot + ": interaction cell " + ic + " inside the footprint");
                            else if (!ic.InBounds(map)) errs.Add(rot + ": interaction cell out of the map");
                            else
                            {
                                var expected = ThingUtility.InteractionCellWhenAt(d, th.Position, rot, map);
                                if (expected != ic) errs.Add(rot + ": interaction cell " + ic + " vs " + expected);
                                // the cell turns with the building: its offset from the centre rotates by 90 degrees per step
                                var off = d.interactionCellOffset.RotatedBy(rot);
                                if (ic != th.Position + off) errs.Add(rot + ": interaction cell " + ic + " is not position + rotated offset " + off);
                            }
                        }
                        placed++;
                    }
                    catch (Exception e) { errs.Add(rot + ": " + e.GetType().Name + " " + e.Message); }
                    finally { if (th != null) Gone(th); }
                }
                if (errs.Count > 0) { bad++; problems.Add(d.defName + " -> " + string.Join("; ", errs)); }
                if (placed % 40 == 0) yield return 1;
            }
            Clear(map, r);
            t.Check(placed == rotatable.Count * 4, placed + " placements of " + rotatable.Count * 4 + " (every rotatable def x 4 rotations)");
            t.Check(bad == 0, "every rotatable def places in all four rotations with graphic and footprint" + (bad > 0 ? ": " + bad + " bad" : ""));
            foreach (var p in problems.Take(30)) t.Note(p);

            // Graphic_Multi art: south, east and north exist as textures, east is the swapped footprint of south
            int multi = 0;
            foreach (var d in rotatable.Where(x => x.graphicData?.graphicClass == typeof(Graphic_Multi)))
            {
                multi++;
                foreach (var v in new[] { "south", "east", "north" })
                {
                    var tex = ContentFinder<Texture2D>.Get(d.graphicData.texPath + "_" + v, false);
                    if (tex == null) { t.Check(false, d.defName + ": texture " + d.graphicData.texPath + "_" + v + " is missing"); bad++; }
                }
            }

            // gallery (only with JB_UI_SHOTS): the changed buildings, each in all four rotations in a row, one picture per group
            if (ShotDir != null)
            {
                int hour = GenLocalDate.HourOfDay(map);
                if (hour < 9 || hour > 16) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + ((36 - hour) % 24) * 2500);
                var groups = new[]
                {
                    new[] { "DNDM_SolarPanel" },   // sacrificed: the harness drops the first picture of a run
                    new[] { "DNDM_AngelThreats_Choir_MkI", "DNDM_AngelThreats_Choir_MkIII", "DNDM_Fortune_FortuneAltar_MkII", "DNDM_Anomaly_GhoulTrough" },
                    new[] { "DNDM_AngelThreats_Summoning_MkII", "DNDM_Anomaly_HoldingPlatform_MkI", "DNDM_Ideology_Altar_MkI", "DNDM_Fortune_SkyAltar_MkII" },
                    new[] { "DNDM_Gravship_FuelTank_MkII", "DNDM_Gravship_GravAnchor", "DNDM_Reactor_MkII", "DNDM_Royalty_Font_MkIII", "DNDM_Mechs_Gestator" },
                };
                int gi = 0;
                foreach (var y in t.Frames(30)) yield return y;   // the first picture of a run is lost without a warm-up
                foreach (var g in groups)
                {
                    gi++;
                    Clear(map, r);
                    foreach (var c in r) { if (map.terrainGrid.FoundationAt(c) == null) map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete); map.roofGrid.SetRoof(c, null); }
                    int z = r.maxZ - 1;
                    foreach (var n in g)
                    {
                        var d = T(n);
                        if (d == null) continue;
                        int span = Mathf.Max(d.size.x, d.size.z);
                        int x = r.minX + 1;
                        for (int ri = 0; ri < 4; ri++)
                        {
                            var rot = new Rot4(ri);
                            var cell = new IntVec3(x + span / 2, 0, z - span / 2);
                            try { Put(map, d, cell, rot); } catch (Exception e) { t.Note(d.defName + ": " + e.Message); }
                            x += span + 1;
                        }
                        z -= span + 1;
                    }
                    Find.Selector.ClearSelection();
                    Find.CameraDriver.SetRootPosAndSize(r.CenterCell.ToVector3Shifted(), 13f);
                    foreach (var y in t.Frames(8)) yield return y;
                    t.Check(Shot(t, "dndm_rotate_" + gi), "rotation picture " + gi);
                }
                Clear(map, r);
            }
            t.Note(multi + " Graphic_Multi defs checked for their three views");
            t.Check(bad == 0, "no missing views");
        }
    }
}
#endif
