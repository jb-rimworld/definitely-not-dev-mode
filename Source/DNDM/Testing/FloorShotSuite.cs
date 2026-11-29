#if JB_TESTS
// dndm.floorshots (2.2): every Devil's and Angel's floor painted next to the vanilla floors it has to sit beside, in a real test game,
// photographed. The floors use one grayscale texture per family and take hue and tier from <color>, like vanilla stone tiles.
// Patches of 5 x 5 cells, rows from the top:
//   1  TileGranite   | Plasteel I   | Plasteel II  | Plasteel III  | MetalTile      | Reality
//   2  SterileTile   | Heal I       | Heal II      | Heal III      | Concrete       | Light I
//   3  Light II      | Light III    | WoodPlank    | Prison I      | Prison II      | Prison III
//   4  Soil          | Mud I        | Mud II       | Mud III       | Mud (vanilla)  | SoilRich
//   5  Fertile I     | Fertile II   | Fertile III  | Carpet        | Feather I      | Feather II
//   6  Feather III   | TileSandstone| Stubbing I   | Stubbing II   | Stubbing III   | FlagstoneGranite
// Pictures: dndm_floors_all (the whole field), dndm_floors_rows12, _rows34, _rows56 (about 60 px per cell).
// Checks what the pictures cannot: the textures are loaded (shared per family, 1024 px), every tier has its own tint, the menu icons
// are loaded and drawn untinted, the Stubbing Stones have hard edges, every cell carries its terrain. Only with JB_UI_SHOTS:
//   JB_UI_SHOTS=1 JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.floorshots <label>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class FloorShotSuite : KitTestSuite
    {
        public override string Name => "dndm.floorshots";
        public override bool ExplicitOnly => true;
        public override bool DrivenByFrames => true;
        public override int MaxFrames => 8000;

        const int P = 5;

        static readonly string[][] Families =
        {
            new[] { "DNDM_Floor_MudI", "DNDM_Floor_MudII", "DNDM_Floor_MudIII" },
            new[] { "DNDM_Floor_PlasteelI", "DNDM_Floor_PlasteelII", "DNDM_Floor_PlasteelIII", "DNDM_Floor_Reality" },
            new[] { "DNDM_Floor_HealI", "DNDM_Floor_HealII", "DNDM_Floor_HealIII", "DNDM_Floor_LightI", "DNDM_Floor_LightII", "DNDM_Floor_LightIII" },
            new[] { "DNDM_Floor_FertileI", "DNDM_Floor_FertileII", "DNDM_Floor_FertileIII" },
            new[] { "DNDM_Floor_PrisonI", "DNDM_Floor_PrisonII", "DNDM_Floor_PrisonIII" },
            new[] { "DNDM_AngelHome_FeatherFloor_MkI", "DNDM_AngelHome_FeatherFloor_MkII", "DNDM_AngelHome_FeatherFloor_MkIII" },
            new[] { "DNDM_AngelBody_StubbingStone_MkI", "DNDM_AngelBody_StubbingStone_MkII", "DNDM_AngelBody_StubbingStone_MkIII" },
        };

        readonly List<(IntVec3 c, TerrainDef t)> undo = new List<(IntVec3, TerrainDef)>();

        public override IEnumerable<int> Run(TestContext t)
        {
            string dir = ShotDir;
            t.Check(dir != null, "JB_UI_SHOTS is set (" + dir + ")");
            int mark = t.Mark();
            var map = t.Map;

            // (1) what the pictures cannot show -------------------------------------------------------------------------------------------
            foreach (var fam in Families)
            {
                var defs = fam.Select(n => DefDatabase<TerrainDef>.GetNamedSilentFail(n)).ToList();
                t.Check(defs.All(d => d != null), "floors exist: " + string.Join(", ", fam));
                if (defs.Any(d => d == null)) continue;
                var tex = defs.Select(d => d.graphic?.MatSingle?.mainTexture).ToList();
                t.Check(tex.All(x => x != null && x.width == 1024 && x.height == 1024), fam[0] + "…: textures loaded at 1024 px (" + string.Join(", ", tex.Select(x => x == null ? "none" : x.width.ToString())) + ")");
                t.Check(defs.Select(d => d.texturePath).Distinct().Count() == 1, fam[0] + "…: one texture for the family (" + defs[0].texturePath + ")");
                t.Check(defs.All(d => d.DrawColor != Color.white) && defs.Select(d => d.DrawColor).Distinct().Count() == defs.Count,
                    fam[0] + "…: every floor has its own tint (" + string.Join(" ", defs.Select(d => "(" + Mathf.RoundToInt(d.DrawColor.r * 255) + "," + Mathf.RoundToInt(d.DrawColor.g * 255) + "," + Mathf.RoundToInt(d.DrawColor.b * 255) + ")")) + ")");
                foreach (var d in defs)
                    t.Check(d.uiIcon != null && d.uiIcon != BaseContent.BadTex && d.uiIcon.width == 128 && d.uiIconColor == Color.white,
                        d.defName + ": menu icon " + d.uiIconPath + " loaded (" + d.uiIcon?.width + " px), drawn untinted");
            }
            foreach (var n in Families[6])
            {
                var d = DefDatabase<TerrainDef>.GetNamedSilentFail(n);
                t.Check(d != null && d.edgeType == TerrainDef.TerrainEdgeType.Hard, n + ": hard edge (" + d?.edgeType + ")");
            }
            if (dir == null) yield break;

            // (2) the field ----------------------------------------------------------------------------------------------------------------
            TerrainDef T(string n) => DefDatabase<TerrainDef>.GetNamedSilentFail(n) ?? TerrainDefOf.Concrete;
            var carpet = DefDatabase<TerrainDef>.AllDefs.FirstOrDefault(d => d.IsCarpet && d.defName.StartsWith("Carpet", StringComparison.Ordinal)) ?? TerrainDefOf.Concrete;
            var rows = new[]
            {
                new[] { T("TileGranite"), T("DNDM_Floor_PlasteelI"), T("DNDM_Floor_PlasteelII"), T("DNDM_Floor_PlasteelIII"), T("MetalTile"), T("DNDM_Floor_Reality") },
                new[] { T("SterileTile"), T("DNDM_Floor_HealI"), T("DNDM_Floor_HealII"), T("DNDM_Floor_HealIII"), T("Concrete"), T("DNDM_Floor_LightI") },
                new[] { T("DNDM_Floor_LightII"), T("DNDM_Floor_LightIII"), T("WoodPlankFloor"), T("DNDM_Floor_PrisonI"), T("DNDM_Floor_PrisonII"), T("DNDM_Floor_PrisonIII") },
                new[] { T("Soil"), T("DNDM_Floor_MudI"), T("DNDM_Floor_MudII"), T("DNDM_Floor_MudIII"), T("Mud"), T("SoilRich") },
                new[] { T("DNDM_Floor_FertileI"), T("DNDM_Floor_FertileII"), T("DNDM_Floor_FertileIII"), carpet, T("DNDM_AngelHome_FeatherFloor_MkI"), T("DNDM_AngelHome_FeatherFloor_MkII") },
                new[] { T("DNDM_AngelHome_FeatherFloor_MkIII"), T("TileSandstone"), T("DNDM_AngelBody_StubbingStone_MkI"), T("DNDM_AngelBody_StubbingStone_MkII"), T("DNDM_AngelBody_StubbingStone_MkIII"), T("FlagstoneGranite") },
            };
            int w = rows[0].Length * P, h = rows.Length * P;
            if (!TestCells.TryFindFreeRect(map, w + 2, h + 2, out var field, 3, 70f))
            {
                var a = TestCells.Anchor(map);
                field = new CellRect(a.x - (w + 2) / 2, a.z - (h + 2) / 2, w + 2, h + 2).ClipInsideMap(map);
                t.Note("no free field: clearing " + field + " around " + a);
            }
            t.Check(field.Width == w + 2 && field.Height == h + 2, "a " + (w + 2) + "x" + (h + 2) + " field (" + field + ")");
            var r = new CellRect(field.minX + 1, field.minZ + 1, w, h);
            var tm = Find.TickManager;
            tm.CurTimeSpeed = TimeSpeed.Paused;
            int painted = 0, wrong = 0;
            try
            {
                foreach (var c in field)
                {
                    foreach (var th in c.GetThingList(map).ToList()) if (!(th is Pawn) && !th.Destroyed && th.def.destroyable) th.Destroy(DestroyMode.Vanish);
                    map.roofGrid.SetRoof(c, null);
                    map.snowGrid.SetDepth(c, 0f);
                    if (map.fogGrid.IsFogged(c)) map.fogGrid.Unfog(c);
                }
                for (int i = 0; i < rows.Length; i++)
                    for (int j = 0; j < rows[i].Length; j++)
                        for (int dx = 0; dx < P; dx++)
                            for (int dz = 0; dz < P; dz++)
                            {
                                var c = new IntVec3(r.minX + j * P + dx, 0, r.maxZ - i * P - dz);
                                undo.Add((c, map.terrainGrid.TerrainAt(c)));
                                map.terrainGrid.SetTerrain(c, rows[i][j]);
                                painted++;
                                if (map.terrainGrid.TerrainAt(c) != rows[i][j]) wrong++;
                            }
                t.Check(wrong == 0, painted + " cells painted, " + wrong + " show another terrain");
                t.Note("field " + r + ": " + string.Join(" / ", rows.Select(rw => string.Join(", ", rw.Select(d => d.defName)))));
                foreach (var p in map.mapPawns.AllPawnsSpawned.ToList()) if (field.ExpandedBy(6).Contains(p.Position) && p.Faction != Faction.OfPlayer) p.DeSpawn();
                var away = field.ExpandedBy(10).ClipInsideMap(map).EdgeCells.Where(x => x.Standable(map)).ToList();
                foreach (var p in map.mapPawns.FreeColonistsSpawned.ToList())
                    if (field.ExpandedBy(6).Contains(p.Position) && away.Count > 0) { p.Position = away[p.thingIDNumber % away.Count]; p.Notify_Teleported(); }
            }
            catch (Exception e) { t.Check(false, "painting the field: " + e); }

            Daylight(map);
            Hide(true);
            Quiet();
            try
            {
                float aspect = UI.screenWidth / (float)Mathf.Max(1, UI.screenHeight);
                var shots = new List<(string name, Vector3 at, float size)>
                {
                    ("dndm_floors_all", new Vector3(r.minX + w / 2f, 0, r.minZ + h / 2f), Mathf.Max(h / 2f, w / 2f / aspect) + 1f),
                };
                for (int k = 0; k < 3; k++)
                    shots.Add(("dndm_floors_rows" + (2 * k + 1) + (2 * k + 2), new Vector3(r.minX + w / 2f, 0, r.maxZ + 1 - (2 * k + 1) * P), Mathf.Max(P * 1.1f, w / 2f / aspect)));
                foreach (var (name, at, size) in shots)
                {
                    Find.CameraDriver.SetRootPosAndSize(at, size);
                    foreach (var y in t.Frames(8)) yield return y;
                    t.Shot(name);
                    string file = Path.Combine(dir, name + ".png");
                    for (int k = 0; k < 120 && !File.Exists(file); k++) yield return 1;
                    t.Check(File.Exists(file), name + ".png written (camera size " + size.ToString("0.0") + ")");
                }
            }
            finally
            {
                Hide(false);
                foreach (var (c, tr) in Enumerable.Reverse(undo)) if (tr != null) map.terrainGrid.SetTerrain(c, tr);
                undo.Clear();
                tm.CurTimeSpeed = TimeSpeed.Ultrafast;
            }
            t.CheckNoRedErrors(mark, "no red errors while the floors were photographed");
        }

        static void Daylight(Map map)
        {
            int hour = GenLocalDate.HourOfDay(map);
            if (hour < 10 || hour > 14) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + ((36 - hour) % 24) * 2500);
            try { var wm = map.weatherManager; wm.curWeather = WeatherDefOf.Clear; wm.lastWeather = WeatherDefOf.Clear; wm.curWeatherAge = 10000; }
            catch (Exception e) { Log.Message("[DNDM test] weather: " + e.Message); }
        }

        static void Quiet()
        {
            try { foreach (var l in Find.LetterStack.LettersListForReading.ToList()) Find.LetterStack.RemoveLetter(l); } catch { }
            try { Messages.Clear(); } catch { }
            foreach (var win in Find.WindowStack.Windows.ToList()) if (!(win is ImmediateWindow)) win.Close(false);
        }

        /// <summary>The game's screenshot mode (F11): the world without the interface.</summary>
        static void Hide(bool on)
        {
            try
            {
                var root = Find.UIRoot;
                var hnd = AccessTools.Field(root.GetType(), "screenshotMode")?.GetValue(root);
                if (hnd != null) AccessTools.Field(hnd.GetType(), "active")?.SetValue(hnd, on);
            }
            catch (Exception e) { Log.Message("[DNDM test] screenshot mode: " + e.Message); }
        }
    }
}
#endif
