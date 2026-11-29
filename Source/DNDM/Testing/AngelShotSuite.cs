#if JB_TESTS
// dndm.angelshots: Workshop gallery pictures of the Angel's update, taken in a real test game on a 1920x1080 virtual screen:
//   dndm_angeltab      the architect on the Angel's tab (one entry per family, no tooltip)
//   dndm_angelfield    one building of every Angel's family on a plaza, Feather Floor and Stubbing Stones under a few, colonists around
//   dndm_angelfield2   Righteous Turret firing at a colonist, Weather Altar with a running toxic fallout, Mercy Beacon
//   dndm_settings      the settings window on its Overview page (group headings: rules, Devil's)
//   dndm_settings_groupsN  the same with the page list scrolled to N px (Devil's DLC areas, Angel's buildings headings);
//                      the engine puts a scroll position past the end back to the top, so a few steps are taken
//   dndm_worldrules    the settings window on the World rules page
//   dndm_fortune       the Devil's Fortune Altar selected, its menu of good events open
// Driven by frames: the game stands paused while a picture is set up, so nothing walks into it; the welcome card, letters, messages
// and the cell readout are kept out of the pictures, the pointer is parked where it shows no tooltip. Only with JB_UI_SHOTS:
//   JB_UI_SHOTS=1 JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.angelshots <label>
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AngelShotSuite : KitTestSuite
    {
        public override string Name => "dndm.angelshots";
        public override bool ExplicitOnly => true;
        public override bool DrivenByFrames => true;
        public override int MaxFrames => 30000;

        readonly List<Thing> made = new List<Thing>();
        readonly List<(IntVec3 c, TerrainDef t)> terrain = new List<(IntVec3, TerrainDef)>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }

        public override IEnumerable<int> Run(TestContext t)
        {
            t.Check(ShotDir != null, "JB_UI_SHOTS is set (" + ShotDir + ")");
            if (ShotDir == null) yield break;
            int mark = t.Mark();
            var g = new SettingsGuard();
            var tm = Find.TickManager;
            bool cardWas = Card(true);
            NoReadout(true);
            try
            {
                using (t.ScreenHeight(1080))
                {
                    foreach (var y in Body(t, g)) yield return y;
                }
            }
            finally
            {
                Hide(false);
                CloseAll();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                foreach (var (c, tr) in terrain) if (tr != null && t.Map.terrainGrid.TerrainAt(c) != tr) t.Map.terrainGrid.SetTerrain(c, tr);
                terrain.Clear();
                g.Restore();
                Card(cardWas);
                NoReadout(false);
                tm.CurTimeSpeed = TimeSpeed.Ultrafast;
            }
            t.CheckNoRedErrors(mark, "no red errors while the gallery pictures were taken");
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var map = t.Map;
            var tm = Find.TickManager;
            tm.CurTimeSpeed = TimeSpeed.Paused;
            CloseAll();
            foreach (var y in t.Frames(4)) yield return y;
            t.Note("virtual screen " + UI.screenWidth + "x" + UI.screenHeight + " (real " + Screen.width + "x" + Screen.height + ", UI scale " + Prefs.UIScale.ToString("0.##") + ")");
            var cal = new List<string>();
            foreach (var y in Calibrate(cal)) yield return y;
            foreach (var l in cal) t.Note(l);
            DNDMTestKit.Calm(t, map);
            Daylight(map);
            SkyTestKit.EndAll(map, c => true);

            // (a) the architect on the Angel's tab ----------------------------------------------------------------------------------------
            foreach (var y in ArchitectShot(t)) yield return y;

            // (b) a plaza with one building of every family ----------------------------------------------------------------------------
            if (!Field(map, 34, 24, out var r)) { t.Check(false, "a free 34x24 field"); yield break; }
            Clear(map, r);
            foreach (var y in FieldShot(t, r)) yield return y;
            foreach (var y in Field2Shot(t, r, g)) yield return y;

            // (e) the Fortune Altar with its menu ------------------------------------------------------------------------------------------
            foreach (var y in FortuneShot(t, r)) yield return y;

            // (c, d) the settings window ----------------------------------------------------------------------------------------------------
            foreach (var y in SettingsShots(t, g)) yield return y;
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> ArchitectShot(TestContext t)
        {
            var tab = DNDMArchitect.Angels;
            t.Check(tab != null, "the Angel's tab exists");
            if (tab == null) yield break;
            var entries = VisibleEntries(tab);
            t.Note("Angel's tab: " + entries.Count + " entries: " + string.Join(" | ", entries.Select(d => d.Label)));
            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Architect, false);
            foreach (var y in t.Frames(3)) yield return y;
            var arch = MainButtonDefOf.Architect.TabWindow as MainTabWindow_Architect;
            var panels = AccessTools.Field(typeof(MainTabWindow_Architect), "desPanelsCached")?.GetValue(arch) as List<ArchitectCategoryTab>;
            var mine = panels?.FirstOrDefault(p => p.def == tab);
            t.Check(mine != null, "the architect lists the Angel's tab (" + panels?.Count + " tabs)");
            if (arch != null && mine != null) arch.selectedDesPanel = mine;
            Park(new Vector2(UI.screenWidth * 0.62f, UI.screenHeight * 0.35f));
            Quiet();
            foreach (var y in t.Frames(8)) yield return y;
            t.Check(Shot(t, "dndm_angeltab"), "screenshot of the Angel's tab");
            foreach (var y in t.Frames(2)) yield return y;
            Find.MainTabsRoot.EscapeCurrentTab(false);
            foreach (var y in t.Frames(2)) yield return y;
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        static readonly string[] Roman = { "I", "II", "III" };

        /// <summary>One def per Angel's family (Mk. III unless the family looks better at another tier).</summary>
        static List<ThingDef> Families()
        {
            var tab = DNDMArchitect.Angels;
            var prefer = new Dictionary<string, int>();   // family group defName -> tier
            return DefDatabase<ThingDef>.AllDefsListForReading
                .Where(d => d.designationCategory == tab && d.BuildableByPlayer && d.designatorDropdown != null)
                .GroupBy(d => d.designatorDropdown)
                .Select(gr =>
                {
                    int want = prefer.TryGetValue(gr.Key.defName, out int w) ? w : 3;
                    return gr.OrderBy(d => Math.Abs((d.GetModExtension<DNDMDefExtension>()?.tier ?? 0) - want)).First();
                })
                .OrderByDescending(d => d.Size.x * d.Size.z).ThenBy(d => d.designatorDropdown.defName).ToList();
        }

        void Paint(Map map, IntVec3 c, TerrainDef def)
        {
            if (def == null || !c.InBounds(map)) return;
            if (!terrain.Any(x => x.c == c)) terrain.Add((c, map.terrainGrid.TerrainAt(c)));
            map.terrainGrid.SetTerrain(c, def);
        }

        IEnumerable<int> FieldShot(TestContext t, CellRect r)
        {
            var map = t.Map;
            var defs = Families();
            t.Note("families: " + defs.Count + " (" + string.Join(", ", defs.Select(d => d.defName)) + ")");
            var plank = DefDatabase<TerrainDef>.GetNamedSilentFail("WoodPlankFloor") ?? TerrainDefOf.Concrete;
            var feather = DefDatabase<TerrainDef>.GetNamedSilentFail("DNDM_AngelHome_FeatherFloor_MkIII");
            var stubbing = DefDatabase<TerrainDef>.GetNamedSilentFail("DNDM_AngelBody_StubbingStone_MkIII");
            t.Check(feather != null && stubbing != null, "Feather Floor and Stubbing Stones exist");
            // rows from the top, 1 cell between buildings, an aisle of 2 between rows; the row width that gives a 16:9 picture
            List<(ThingDef d, int row, int x, int top)> Lay(int w, out int width, out int height)
            {
                var res = new List<(ThingDef, int, int, int)>();
                int lx = 0, top = 0, rh = 0, row = 0, maxX = 0;
                foreach (var d in defs)
                {
                    var sz = d.Size;
                    if (lx > 0 && lx + sz.x > w) { lx = 0; top += rh + 2; rh = 0; row++; }
                    res.Add((d, row, lx, top));
                    maxX = Mathf.Max(maxX, lx + sz.x);
                    lx += sz.x + 1;
                    rh = Mathf.Max(rh, sz.z);
                }
                width = maxX; height = top + rh;
                return res;
            }
            float aspect = UI.screenWidth / (float)Mathf.Max(1, UI.screenHeight);
            int bestW = 20; float bestErr = float.MaxValue;
            for (int w = 12; w <= r.Width - 4; w++)
            {
                Lay(w, out int lw, out int lh);
                if (lh > r.Height - 4) continue;
                float err = Mathf.Abs(Mathf.Log((lw + 3f) / (lh + 3f) / aspect));
                if (err < bestErr - 0.001f) { bestErr = err; bestW = w; }
            }
            var plan = Lay(bestW, out int planW, out int planH);
            int ox = r.minX + (r.Width - planW) / 2, oz = r.maxZ - (r.Height - planH) / 2;   // top-left of the plan
            var bb = CellRect.FromLimits(ox, oz - planH + 1, ox + planW - 1, oz);
            t.Note("layout: rows of " + bestW + " cells, " + planW + "x" + planH + ", " + (plan.Max(e => e.row) + 1) + " rows");
            foreach (var c in bb.ExpandedBy(2)) if (r.Contains(c)) { if (map.terrainGrid.FoundationAt(c) == null) Paint(map, c, plank); map.roofGrid.SetRoof(c, null); }
            var placed = new List<(Thing th, int row)>();
            foreach (var (d, row, lx, top) in plan)
            {
                var size = d.Size;
                var rot = d.rotatable ? Rot4.South : Rot4.North;
                var cell = new IntVec3(ox + lx + (size.x - 1) / 2, 0, oz - top - size.z / 2);
                try { placed.Add((Keep(Put(map, d, cell, rot)), row)); } catch (Exception e) { t.Note(d.defName + ": " + e.Message); }
            }
            t.Check(placed.Count == defs.Count, placed.Count + " of " + defs.Count + " Angel's buildings placed");
            if (placed.Count == 0) yield break;
            // Feather Floor under a few of the second row, Stubbing Stones under a few of the last
            var byRow = placed.GroupBy(e => e.row).OrderBy(gr => gr.Key).Select(gr => gr.Select(e => e.th).OrderBy(th => th.Position.x).ToList()).ToList();
            void Patch(Thing th, TerrainDef def) { foreach (var c in th.OccupiedRect().ExpandedBy(1)) if (r.Contains(c)) Paint(map, c, def); }
            if (byRow.Count > 1) foreach (var th in byRow[1].Skip(1).Take(3)) Patch(th, feather);
            if (byRow.Count > 2) foreach (var th in byRow.Last().Skip(Math.Max(0, byRow.Last().Count - 4)).Take(3)) Patch(th, stubbing);
            else foreach (var th in byRow[0].Skip(1).Take(2)) Patch(th, stubbing);
            // the aisles: the cell right above the next row (two free cells between the rows)
            var rowTops = plan.GroupBy(e => e.row).OrderBy(gr => gr.Key).Select(gr => gr.First().top).ToList();
            var aisles = rowTops.Skip(1).Select(top => oz - top + 1).ToList();
            bool FreeColumn(IntVec3 c)
            {
                for (int dz = -2; dz <= 2; dz++) { var n = c + new IntVec3(0, 0, dz); if (n.InBounds(map) && n.GetFirstBuilding(map) != null) return false; }
                return true;
            }

            // colonists standing in the aisles
            var spots = new List<IntVec3>();
            var rnd = new System.Random(7);
            foreach (int az in aisles)
                foreach (float fx in new[] { 0.15f, 0.5f, 0.82f })
                {
                    var c0 = new IntVec3(bb.minX + Mathf.RoundToInt(bb.Width * fx), 0, az);
                    var c = c0;
                    foreach (int dx in new[] { 0, 1, -1, 2, -2, 3, -3 }) { var cand = c0 + new IntVec3(dx, 0, 0); if (FreeColumn(cand)) { c = cand; break; } }
                    if (c.InBounds(map) && c.Standable(map) && c.GetFirstBuilding(map) == null && !spots.Any(s => s.DistanceTo(c) < 4f)) spots.Add(c);
                }
            foreach (var c in spots.Take(6))
            {
                var p = Colonist(map, c);
                Keep(p);
                p.Position = c; p.Notify_Teleported(); p.jobs?.StopAll(); p.Rotation = rnd.Next(2) == 0 ? Rot4.South : Rot4.East;
            }
            t.Note("colonists placed: " + Math.Min(6, spots.Count));
            SkyTestKit.EndAll(map, c => true);
            Find.Selector.ClearSelection();
            Look(bb, 1.2f);
            Hide(true);
            Quiet();
            foreach (var y in t.Frames(10)) yield return y;
            t.Check(Shot(t, "dndm_angelfield"), "screenshot of the Angel's buildings");
            foreach (var y in t.Frames(3)) yield return y;
            Hide(false);
            foreach (var (th, _) in placed) Gone(th);
            foreach (var p in made.OfType<Pawn>().ToList()) { Gone(p); made.Remove(p); }
            Clear(map, r);
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> Field2Shot(TestContext t, CellRect r, SettingsGuard g)
        {
            var map = t.Map; var tm = Find.TickManager;
            var turretDef = T("DNDM_AngelHome_Turret_MkIII"); var altarDef = T("DNDM_AngelSky_WeatherAltar_MkI"); var mercyDef = T("DNDM_AngelHome_Mercy_MkIII");
            if (turretDef == null || altarDef == null || mercyDef == null) { t.Note("turret, altar or beacon missing: no second field"); yield break; }
            var mid = r.CenterCell;
            // a clean plank floor again, Feather Floor where the colonist stands (it slows only your own people)
            var plank = DefDatabase<TerrainDef>.GetNamedSilentFail("WoodPlankFloor") ?? TerrainDefOf.Concrete;
            var feather = DefDatabase<TerrainDef>.GetNamedSilentFail("DNDM_AngelHome_FeatherFloor_MkII");
            foreach (var c in r) if (map.terrainGrid.FoundationAt(c) == null) Paint(map, c, plank);
            foreach (var c in CellRect.CenteredOn(mid + new IntVec3(2, 0, 0), 1)) Paint(map, c, feather);
            var turret = Keep(Put(map, turretDef, mid + new IntVec3(-8, 0, 0)));
            var altar = Keep(Put(map, altarDef, mid + new IntVec3(-3, 0, 5)));
            var mercy = Keep(Put(map, mercyDef, mid + new IntVec3(-3, 0, -5)));
            Pawn Stand(IntVec3 at, bool drafted, Rot4 rot)
            {
                var x = Colonist(map, at); Keep(x);
                x.Position = at; x.Notify_Teleported(); x.jobs?.StopAll();
                if (drafted && x.drafter != null) x.drafter.Drafted = true;
                x.Rotation = rot;
                return x;
            }
            var p = Stand(mid + new IntVec3(2, 0, 0), true, Rot4.West);
            var p2 = Stand(mid + new IntVec3(7, 0, 4), false, Rot4.West);
            var p3 = Stand(mid + new IntVec3(6, 0, -4), false, Rot4.South);
            // the altar keeps a toxic fallout, faded in completely
            var ac = altar.TryGetComp<CompDNDMWeatherAltar>();
            ac?.SetPick(0, "ToxicFallout");
            SkyTestKit.Tick(altar);
            var fall = map.gameConditionManager.ActiveConditions.FirstOrDefault(c => c.def.defName == "ToxicFallout");
            t.Check(fall != null, "the Weather Altar keeps a toxic fallout (" + string.Join(", ", map.gameConditionManager.ActiveConditions.Select(c => c.def.defName)) + ")");
            if (fall != null) fall.startTick = tm.TicksGame - 20000;
            // the turret: run the game until a bullet flies
            var bullet = T("DNDM_AngelHome_TurretBullet_MkIII");
            Find.Selector.ClearSelection();
            Look(CellRect.FromLimits(mid.x - 10, mid.z - 6, mid.x + 8, mid.z + 6), 0.6f);
            Hide(true);
            tm.CurTimeSpeed = TimeSpeed.Normal;
            bool flying = false;
            for (int i = 0; i < 1800 && !flying; i++)
            {
                yield return 1;
                flying = map.listerThings.AllThings.OfType<Projectile>().Any(b => b.Launcher == turret && b.Position.x > turret.Position.x + 2 && b.Position.x < p.Position.x - 1);
                if (p.Downed || p.Dead) break;
            }
            tm.CurTimeSpeed = TimeSpeed.Paused;
            t.Check(flying, "a Righteous Turret bullet in flight towards the colonist (target " + (turret as Building_TurretGun)?.CurrentTarget + ", colonist downed " + p.Downed + ")");
            Quiet();
            foreach (var y in t.Frames(6)) yield return y;
            t.Check(Shot(t, "dndm_angelfield2"), "screenshot of turret, altar and beacon");
            foreach (var y in t.Frames(3)) yield return y;
            Hide(false);
            foreach (var th in new Thing[] { turret, altar, mercy, p, p2, p3 }) { Gone(th); made.Remove(th); }
            foreach (var b in bullet == null ? new List<Thing>() : map.listerThings.ThingsOfDef(bullet).ToList()) Gone(b);
            SkyTestKit.EndAll(map, c => true);
            Clear(map, r);
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> FortuneShot(TestContext t, CellRect r)
        {
            var map = t.Map;
            var def = T("DNDM_Fortune_FortuneAltar_MkIII");
            if (def == null) { t.Note("no Fortune Altar"); yield break; }
            var mid = r.CenterCell;
            var plank = DefDatabase<TerrainDef>.GetNamedSilentFail("WoodPlankFloor") ?? TerrainDefOf.Concrete;
            foreach (var c in r) if (map.terrainGrid.FoundationAt(c) == null) Paint(map, c, plank);
            var altar = Keep(Put(map, def, mid));
            var p = Colonist(map, mid + new IntVec3(2, 0, -1)); Keep(p);
            p.Position = mid + new IntVec3(2, 0, -1); p.Notify_Teleported(); p.jobs?.StopAll(); p.Rotation = Rot4.West;
            Find.Selector.ClearSelection();
            Find.Selector.Select(altar, false, false);
            Find.CameraDriver.SetRootPosAndSize(mid.ToVector3Shifted() + new Vector3(5f, 0f, -1f), 9f);
            foreach (var y in t.Frames(4)) yield return y;
            var cmd = altar.GetGizmos().OfType<Command_Action>().FirstOrDefault(c => c.defaultLabel == "DNDM_Fortune_Call".Translate().ToString());
            t.Check(cmd != null && !cmd.Disabled, "the Fortune Altar offers its call (" + cmd?.disabledReason + ")");
            if (cmd == null) yield break;
            Park(new Vector2(UI.screenWidth * 0.5f, UI.screenHeight * 0.28f));
            foreach (var y in t.Frames(3)) yield return y;
            cmd.action();
            var menu = TopMenu();
            t.Check(menu != null && Options(menu).Count > 1, "the menu of good events opens (" + Options(menu).Count + " options: " + string.Join(", ", Options(menu).Take(12).Select(o => o.Label)) + ")");
            if (menu != null) KeepMenu(t, menu);
            Quiet(menu);
            foreach (var y in t.Frames(6)) yield return y;
            t.Check(menu != null && menu.IsOpen, "the menu is still open for the picture");
            t.Check(Shot(t, "dndm_fortune"), "screenshot of the Fortune Altar's menu");
            foreach (var y in t.Frames(3)) yield return y;
            CloseMenus();
            Find.Selector.ClearSelection();
            Gone(altar); Gone(p); made.Remove(altar); made.Remove(p);
        }

        static void KeepMenu(TestContext t, FloatMenu m)
        {
            m.vanishIfMouseDistant = false;
            t.KeepOpen(m);
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> SettingsShots(TestContext t, SettingsGuard g)
        {
            var k = K;
            if (k?.Mod == null) { t.Check(false, "no mod context"); yield break; }
            g.Section("worldrules", true);
            Apply();
            foreach (var (page, name) in new[] { ("overview", "dndm_settings"), ("section:worldrules", "dndm_worldrules") })
            {
                CloseAll();
                foreach (var y in t.Frames(2)) yield return y;
                k.OpenSettings(page);
                var dlg = Find.WindowStack.WindowOfType<Dialog_ModSettings>();
                t.Check(dlg != null, page + ": the settings window opens");
                if (dlg == null) continue;
                t.KeepOpen(dlg);
                Park(new Vector2(dlg.windowRect.x + dlg.windowRect.width * 0.62f, dlg.windowRect.y + 20f));   // the empty title bar: no tooltip
                Quiet(dlg);
                foreach (var y in t.Frames(10)) yield return y;
                t.Check(dlg.IsOpen, page + ": still open");
                t.Check(Shot(t, name), page + ": screenshot");
                if (page == "overview")
                {
                    // the page list scrolled down to the Angel's headings as well
                    // step by step: a position past the end of the list puts the engine's scroll view back to the top
                    foreach (float sy in new[] { 380f, 440f, 500f })
                    {
                        Park(new Vector2(dlg.windowRect.x + 120f, dlg.windowRect.y + dlg.windowRect.height * 0.6f));   // over the page list
                        foreach (var y in t.Frames(2)) yield return y;
                        SideScroll(k, sy);
                        foreach (var y in t.Frames(3)) yield return y;
                        Park(new Vector2(dlg.windowRect.x + dlg.windowRect.width * 0.62f, dlg.windowRect.y + 20f));
                        foreach (var y in t.Frames(4)) yield return y;
                        t.Note("page list scrolled to " + sy + ", drawn at " + SideScroll(k));
                        t.Check(Shot(t, "dndm_settings_groups" + (int)sy), "overview with the page list at the Angel's headings (" + sy + "): screenshot");
                    }
                    SideScroll(k, 0f);
                }
                foreach (var y in t.Frames(3)) yield return y;
                dlg.Close(false);
                foreach (var y in t.Frames(2)) yield return y;
            }
        }

        // helpers ----------------------------------------------------------------------------------------------------------------------
        /// <summary>Noon, clear weather.</summary>
        static void Daylight(Map map)
        {
            int hour = GenLocalDate.HourOfDay(map);
            if (hour < 10 || hour > 14) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + ((36 - hour) % 24) * 2500);
            try
            {
                var wm = map.weatherManager;
                wm.curWeather = WeatherDefOf.Clear; wm.lastWeather = WeatherDefOf.Clear; wm.curWeatherAge = 10000;
            }
            catch (Exception e) { Log.Message("[DNDM test] weather: " + e.Message); }
        }

        /// <summary>The camera on a rectangle, the whole of it in view.</summary>
        static void Look(CellRect bb, float margin)
        {
            float aspect = UI.screenWidth / (float)Mathf.Max(1, UI.screenHeight);
            float size = Mathf.Max(bb.Height / 2f, bb.Width / 2f / aspect) + margin;
            var c = new Vector3(bb.minX + bb.Width / 2f, 0f, bb.minZ + bb.Height / 2f);
            Find.CameraDriver.SetRootPosAndSize(c, size);
        }

        /// <summary>No letters, messages, cards or debug windows in the picture (only the architect and <paramref name="keep"/> stay).</summary>
        static void Quiet(params Window[] keep)
        {
            try { foreach (var l in Find.LetterStack.LettersListForReading.ToList()) Find.LetterStack.RemoveLetter(l); } catch { }
            try { Messages.Clear(); } catch { }
            foreach (var w in Find.WindowStack.Windows.ToList())
                if (!(w is ImmediateWindow) && !(w is MainTabWindow) && !keep.Contains(w)) w.Close(false);
        }

        /// <summary>Sets the framework's welcome card suppression (internal there); returns the old value.</summary>
        static bool Card(bool suppressed)
        {
            try
            {
                var f = AccessTools.Field(AccessTools.TypeByName("JBFramework.KitFirstStartCard"), "Suppressed");
                bool was = (bool)f.GetValue(null);
                f.SetValue(null, suppressed);
                return was;
            }
            catch { return false; }
        }

        static void CloseAll()
        {
            foreach (var w in Find.WindowStack.Windows.Where(w => !(w is ImmediateWindow)).ToList()) w.Close(false);
        }

        /// <summary>The game's screenshot mode (F11): the world without the interface.</summary>
        static void Hide(bool on)
        {
            try
            {
                var root = Find.UIRoot;
                var f = AccessTools.Field(root.GetType(), "screenshotMode");
                var h = f?.GetValue(root);
                var a = h == null ? null : AccessTools.Field(h.GetType(), "active");
                a?.SetValue(h, on);
            }
            catch (Exception e) { Log.Message("[DNDM test] screenshot mode: " + e.Message); }
        }

        // the cell readout at the bottom left (terrain, light under the mouse) stays out of the pictures
        static Harmony harmony;
        static bool readoutHidden;
        static bool ReadoutPrefix() => !readoutHidden;

        static void NoReadout(bool on)
        {
            readoutHidden = on;
            if (!on || harmony != null) return;
            try
            {
                var m = AccessTools.Method(typeof(MouseoverReadout), "MouseoverReadoutOnGUI");
                if (m == null) return;
                harmony = new Harmony("juliusberger00.dndm.test.angelshots");
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(AngelShotSuite), nameof(ReadoutPrefix)));
            }
            catch (Exception e) { Log.Message("[DNDM test] readout patch: " + e.Message); }
        }

        static float SideScroll(JBFramework.KitMod k)
        {
            try
            {
                var w = Traverse.Create(k).Property("Window").GetValue() ?? Traverse.Create(k).Field("Window").GetValue();
                return w == null ? -1f : ((Vector2)AccessTools.Field(w.GetType(), "ScrollSide").GetValue(w)).y;
            }
            catch { return -1f; }
        }

        static void SideScroll(JBFramework.KitMod k, float y)
        {
            try
            {
                var w = Traverse.Create(k).Property("Window").GetValue() ?? Traverse.Create(k).Field("Window").GetValue();
                if (w != null) AccessTools.Field(w.GetType(), "ScrollSide").SetValue(w, new Vector2(0f, y));
            }
            catch (Exception e) { Log.Message("[DNDM test] side scroll: " + e.Message); }
        }

        // the harness's pointer injector (internal there): the mouse goes where it shows no tooltip
        static readonly Type uiInput = AccessTools.TypeByName("JBFramework.Testing.KitUiInput");

        static bool Park(Vector2 ui)
        {
            try
            {
                if (uiInput == null || !(bool)AccessTools.Property(uiInput, "Available").GetValue(null)) return false;
                AccessTools.Method(uiInput, "MoveTo").Invoke(null, new object[] { ui });
                return true;
            }
            catch { return false; }
        }

        static IEnumerable<int> Calibrate(List<string> result)
        {
            IEnumerable<int> it = null;
            try { it = AccessTools.Method(uiInput, "Calibrate")?.Invoke(null, new object[] { result }) as IEnumerable<int>; }
            catch (Exception e) { result.Add("calibration failed: " + e.Message); }
            if (it == null) yield break;
            foreach (var y in it) yield return y;
        }
    }
}
#endif
