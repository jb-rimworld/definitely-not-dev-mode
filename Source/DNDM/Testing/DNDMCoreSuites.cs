#if JB_TESTS
// In-game suites for the DNDM core (handoff DefinitelyNotDevMode.md, test cases 1-22). Run through JB Framework's harness:
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.*            (all core suites below except dndm.saveload)
//   JBFramework/tools/jbmod DefinitelyNotDevMode _two dndm_sl dndm.saveload,kit.saveload      (save → load with one of every thing)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;

namespace DNDM.Testing
{
    /// <summary>dndm.architect (tests 1-5): Devil's tab and its entries, mirrors, tab switch, B2 (vanilla designators untouched), area gate.</summary>
    sealed class ArchitectSuite : KitTestSuite
    {
        public override string Name => "dndm.architect";
        public override int MaxTicks => 3000;

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally { g.Restore(); }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var tab = DNDMArchitect.Devils;
            t.Check(tab != null, "the Devil's tab exists (" + DNDMArchitect.TabDefName + ")");
            if (tab == null) yield break;
            var angels = DNDMArchitect.Angels;
            t.Check(angels != null, "the Angel's tab exists (" + DNDMArchitect.AngelTabDefName + ")");
            int lowest = DefDatabase<DesignationCategoryDef>.AllDefsListForReading.Where(c => c != tab && c != angels).Min(c => c.order);
            t.Check(tab.order < lowest, "the Devil's tab is right of every vanilla and DLC tab (order " + tab.order + ", the other tabs from " + lowest + " up; higher order = further left)");
            t.Check(angels == null || angels.order < tab.order, "the Angel's tab is the last tab, right of the Devil's (order " + angels?.order + ")");

            // 1. entries: one per family of every available area, nothing of ours in the vanilla tabs
            var entries = VisibleEntries().Where(d => d is Designator_Place || d is Designator_Dropdown).ToList();   // not Cancel / Deconstruct / Remove floor
            var own = DefDatabase<ThingDef>.AllDefsListForReading.Cast<BuildableDef>().Concat(DefDatabase<TerrainDef>.AllDefsListForReading)
                .Where(d => d.GetModExtension<DNDMDefExtension>() != null && d.designationCategory == tab && d.canGenerateDefaultDesignator && DNDMAreas.DefOn(d)).ToList();
            var ownAngel = DefDatabase<ThingDef>.AllDefsListForReading.Cast<BuildableDef>().Concat(DefDatabase<TerrainDef>.AllDefsListForReading)
                .Where(d => d.GetModExtension<DNDMDefExtension>() != null && angels != null && d.designationCategory == angels && d.canGenerateDefaultDesignator && DNDMAreas.DefOn(d)).ToList();
            var angelEntries = VisibleEntries(angels).Where(d => d is Designator_Place || d is Designator_Dropdown).ToList();
            int angelFamilies = ownAngel.Select(d => (object)d.designatorDropdown ?? d).Distinct().Count();
            t.Check(angelEntries.Count == angelFamilies, "Angel's tab: one entry per family (" + angelEntries.Count + " entries, " + angelFamilies + " families)");
            t.Check(ownAngel.All(d => DNDMRegistry.ById(d.GetModExtension<DNDMDefExtension>().category)?.IsAngel == true)
                    && own.All(d => DNDMRegistry.ById(d.GetModExtension<DNDMDefExtension>().category)?.IsAngel != true),
                "Angel's buildings sit only in the Angel's tab, Devil's buildings only in the Devil's tab");
            var families = own.Select(d => (object)d.designatorDropdown ?? d).Distinct().Count();
            t.Note("Devil's tab: " + entries.Count + " visible entries for " + own.Count + " buildables (" + families + " families); modules: " + string.Join(", ", DNDMRegistry.Modules.Select(m => m.Id)));
            foreach (var e in entries)
            {
                var els = (e as Designator_Dropdown)?.Elements ?? new List<Designator> { e };
                var defsOf = els.Select(x => (x as Designator_Place)?.PlacingDef).ToList();
                if (defsOf.Any(d => d == null || !own.Contains(d)) || defsOf.Select(d => (object)d?.designatorDropdown ?? d).Distinct().Count() > 1)
                    t.Note("entry " + e.Label + ": " + string.Join(", ", defsOf.Select(d => d == null ? "?" : d.defName + (own.Contains(d) ? "" : " (not counted: " + (d.designationCategory?.defName ?? "-") + ", on " + DNDMAreas.DefOn(d) + ")"))));
            }
            t.Check(entries.Count == families, "one entry per family (" + entries.Count + " entries, " + families + " families)");
            var wallEntry = EntryOf(T("DNDM_Wall_Stuff_MkI"));
            t.Check(wallEntry != null && !wallEntry.Label.Contains("Mk. I...") && wallEntry.Label.EndsWith("..."), "a family entry shows its family name before a tier is picked: \"" + wallEntry?.Label + "\"");
            t.Check(entries.Count <= 72, "at most 72 entries even with every DLC and mod (" + entries.Count + ")");
            var withBuildings = DNDMRegistry.Modules.Where(m => m.HasBuildables && own.Any(d => d.GetModExtension<DNDMDefExtension>().category == m.Id)).Select(m => m.Id).ToList();
            var noEntry = DNDMRegistry.Modules.Where(m => m.HasBuildables && DNDMAreas.On(m.Id) && !own.Concat(ownAngel).Any(d => d.GetModExtension<DNDMDefExtension>().category == m.Id)).Select(m => m.Id).ToList();
            t.Check(noEntry.Count == 0 || noEntry.All(id => id == "Hospitality"), "every available area with buildings has entries" + (noEntry.Count > 0 ? " (none for " + string.Join(", ", noEntry) + ")" : ""));
            int leaked = 0;
            foreach (var cat in DefDatabase<DesignationCategoryDef>.AllDefsListForReading.Where(c => c != tab && c != angels))
                foreach (var d in cat.AllResolvedDesignators)
                    if (d.Visible && (d is Designator_DNDMDropdown || (d as Designator_Place)?.PlacingDef?.GetModExtension<DNDMDefExtension>() != null)) leaked++;
            t.Check(leaked == 0, "no Devil's entry visible in a vanilla tab by default (" + leaked + ")");

            // 2. also in vanilla tabs
            g.Set("dndm.alsoInVanillaTabs", true); Apply();
            yield return 2;
            int mirrors = DefDatabase<DesignationCategoryDef>.AllDefsListForReading.Where(c => c != tab).Sum(c => c.AllResolvedDesignators.Count(d => d is Designator_DNDMDropdown dd && dd.mirror && dd.Visible));
            t.Check(mirrors > 0, "\"also list them in the vanilla tabs\" shows mirror entries at once (" + mirrors + ")");
            g.Set("dndm.alsoInVanillaTabs", false); Apply();
            yield return 2;
            mirrors = DefDatabase<DesignationCategoryDef>.AllDefsListForReading.Where(c => c != tab).Sum(c => c.AllResolvedDesignators.Count(d => d is Designator_DNDMDropdown dd && dd.mirror && dd.Visible));
            t.Check(mirrors == 0, "switched off again: mirrors hidden (" + mirrors + ")");

            // 3. Devil's tab off: the tab button goes, mirrors take over
            var win = MainButtonDefOf.Architect?.TabWindow as MainTabWindow_Architect;
            var cache = typeof(MainTabWindow_Architect).GetMethod("CacheDesPanels", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var panelsF = typeof(MainTabWindow_Architect).GetField("desPanelsCached", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            bool HasTab()
            {
                if (win == null || panelsF == null) return false;
                cache?.Invoke(win, null);
                return (panelsF.GetValue(win) as List<ArchitectCategoryTab>)?.Any(p => p.def == tab) == true;
            }
            t.Check(HasTab(), "the architect window lists the Devil's tab");
            g.Set("dndm.useDevilsTab", false); Apply();
            yield return 2;
            t.Check(!HasTab() && DNDMArchitect.ShowInVanillaTabs, "tab switched off: button gone, entries shown in the vanilla tabs");
            g.Set("dndm.useDevilsTab", true); Apply();
            yield return 2;
            t.Check(HasTab() && !DNDMArchitect.ShowInVanillaTabs, "tab switched on again: button back, mirrors hidden");

            // 4. B2: vanilla designators are never rebuilt by DNDM
            var wallDes = DefDatabase<DesignationCategoryDef>.GetNamed("Structure").AllResolvedDesignators.SelectMany(d => d is Designator_Dropdown dd ? dd.Elements : new List<Designator> { d })
                .OfType<Designator_Build>().FirstOrDefault(d => d.PlacingDef == ThingDefOf.Wall);
            t.Check(wallDes != null, "vanilla wall designator found in Structure");
            if (wallDes != null)
            {
                wallDes.SetStuffDef(ThingDefOf.Steel);
                g.Set("dndm.lightRadiusFactor", 2f); g.Section("walls", false); Apply();
                DNDMApply.All();
                yield return 2;
                var again = DefDatabase<DesignationCategoryDef>.GetNamed("Structure").AllResolvedDesignators.SelectMany(d => d is Designator_Dropdown dd ? dd.Elements : new List<Designator> { d })
                    .OfType<Designator_Build>().FirstOrDefault(d => d.PlacingDef == ThingDefOf.Wall);
                t.Check(ReferenceEquals(again, wallDes) && again.StuffDefRaw == ThingDefOf.Steel, "after settings changes and a re-apply the vanilla wall designator is the same object with the same material (B2)");
                g.Section("walls", true); Apply();
            }

            // 5. a family switched off: hidden, no new blueprints, standing ones keep working (or stop with the global rule)
            var door = T("DNDM_Extras_InstantDoor_MkI");
            var gate = door?.PlaceWorkers?.OfType<PlaceWorker_DNDMGate>().FirstOrDefault();
            t.Check(gate != null, "Devil's buildables carry the area gate");
            if (door == null || gate == null) yield break;
            var cell = t.FreeCellNearCenter();
            var standing = Spawn(t.Map, door, ThingDefOf.WoodLog, cell, Rot4.North);
            g.Set("dndm.extrasOnInstantDoor", false); Apply();
            yield return 2;
            t.Check(!gate.IsBuildDesignatorVisible(door), "Instant Door switched off: hidden in the architect");
            var other = CellFinder.StandableCellNear(cell + new IntVec3(3, 0, 0), t.Map, 4f);
            var rep = gate.AllowsPlacing(door, other, Rot4.North, t.Map);
            t.Check(!rep.Accepted && rep.Reason == "DNDM_AreaOff".Translate().ToString(), "a new blueprint is refused with \"" + rep.Reason + "\"");
            t.Check(gate.AllowsPlacing(door, other, Rot4.North, t.Map, null, standing).Accepted, "reinstalling a standing (minified) one stays allowed");
            t.Check(DNDMAreas.DefWorks(door) && standing.GetInspectString().Contains("DNDM_AreaOffKeeps".Translate().ToString()), "the standing door keeps working and says so in the inspect pane");
            g.Set("dndm.offStopsStanding", true); Apply();
            // doors never stop (a stopped door could trap pawns): the inspect pane says that instead of "stopped" (player review P1)
            t.Check(!DNDMAreas.DefWorks(door) && !DNDMAreas.Stopped(standing) && standing.GetInspectString().Contains("DNDM_AreaOffKeepsAlways".Translate().ToString()),
                "with \"switched-off areas also stop\": the area stops, the door keeps working and the inspect pane says so");
            g.Set("dndm.offStopsStanding", false); g.Set("dndm.extrasOnInstantDoor", true); Apply();
            t.Check(gate.IsBuildDesignatorVisible(door) && DNDMAreas.DefWorks(door), "switched on again: visible and working");
            standing.Destroy(DestroyMode.Vanish);
            t.Note("test 6 (Hearth & Harbor entries) needs H&H in the run: see dndm.hospitality / handoff");
        }
    }

    /// <summary>dndm.material (tests 7-9): tier menu → material menu, real construction with exactly 1 unit, 1 unit for silver/gold, missing material.</summary>
    sealed class MaterialSuite : KitTestSuite
    {
        public override string Name => "dndm.material";
        public override int MaxTicks => 24000;

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            var map = t.Map;
            var wall2 = T("DNDM_Wall_Stuff_MkII");
            var wall1 = T("DNDM_Wall_Stuff_MkI");
            t.Check(wall2 != null && wall1 != null && wall2.MadeFromStuff, "Devil's Wall Mk. I/II defs (stuffed)");
            if (wall2 == null || wall1 == null) yield break;

            // 7a. the real UI path: entry → tier menu → material menu → designator with that material
            CloseMenus();
            var entry = EntryOf(wall2);
            t.Check(entry != null, "the Devil's Wall entry in the Devil's tab");
            if (entry != null)
            {
                entry.ProcessInput(new Event());
                var tierMenu = TopMenu();
                var tierOpts = Options(tierMenu);
                t.Note("tier menu: " + string.Join(" | ", tierOpts.Select(o => o.Label)));
                var pick = tierOpts.FirstOrDefault(o => o.Label == wall2.LabelCap.ToString() || o.Label.Contains("Mk. II") && !o.Label.Contains("Mk. III"));
                t.Check(pick != null, "the tier menu offers Mk. II");
                pick?.action?.Invoke();
                var matMenu = TopMenu();
                var matOpts = Options(matMenu);
                t.Note("material menu: " + string.Join(" | ", matOpts.Take(12).Select(o => o.Label)));
                t.Check(matMenu != null && !ReferenceEquals(matMenu, tierMenu) && matOpts.Count > 0, "picking the tier opens the material menu at once (B1)");
                string graniteLabel = GenLabel.ThingLabel(wall2, ThingDefOf.BlocksGranite).CapitalizeFirst();
                var gr = matOpts.FirstOrDefault(o => o.Label.StartsWith(graniteLabel));
                if (gr == null)
                {
                    var otherOpt = matOpts.FirstOrDefault(o => o.Label.Contains("..."));
                    otherOpt?.action?.Invoke();
                    gr = Options(TopMenu()).FirstOrDefault(o => o.Label.StartsWith(graniteLabel));
                }
                t.Check(gr != null, "granite blocks are offered (" + graniteLabel + ")");
                gr?.action?.Invoke();
                var sel = Find.DesignatorManager.SelectedDesignator as Designator_Build;
                t.Check(sel != null && sel.PlacingDef == wall2 && sel.StuffDefRaw == ThingDefOf.BlocksGranite, "the selected designator is Devil's Wall Mk. II in granite (" + sel?.PlacingDef?.defName + ", " + sel?.StuffDefRaw?.defName + ")");
                CloseMenus();
            }

            // 8. exactly one unit, also for small-volume materials
            foreach (var s in new[] { ThingDefOf.Silver, ThingDefOf.Gold, ThingDefOf.BlocksGranite, ThingDefOf.Steel })
            {
                var cost = wall1.CostListAdjusted(s);
                t.Check(cost.Count == 1 && cost[0].thingDef == s && cost[0].count == 1, "Devil's Wall Mk. I in " + s.defName + " costs exactly 1 (" + string.Join(", ", cost.Select(c => c.thingDef.defName + "x" + c.count)) + ")");
            }
            var doorI = T("DNDM_Extras_InstantDoor_MkI");
            if (doorI != null)
            {
                var dc = doorI.CostListAdjusted(ThingDefOf.Silver);
                t.Check(dc.Count == 1 && dc[0].count == 1, "Instant Door Mk. I in silver costs exactly 1");
            }

            // 7b. real construction: blueprint → one colonist hauls exactly 1 block → frame → wall
            if (!Rect(map, 5, 5, out var r)) { t.Check(false, "a free 5x5 area for construction"); yield break; }
            var builder = Builder(map, r.CenterCell);
            t.Check(builder != null, "a builder colonist (construction 20)");
            var c0 = r.CenterCell;
            Drop(map, ThingDefOf.BlocksGranite, 1, r.Min);
            int graniteBefore = map.listerThings.ThingsOfDef(ThingDefOf.BlocksGranite).Sum(x => x.stackCount);
            var bp = GenConstruct.PlaceBlueprintForBuild(wall2, c0, map, Rot4.North, Faction.OfPlayer, ThingDefOf.BlocksGranite);
            t.Check(bp != null, "blueprint placed");
            var w = new Wait();
            foreach (var y in w.Until(() => At(map, c0, wall2) != null, 9000)) yield return y;
            var built = At(map, c0, wall2);
            t.Check(w.Ok && built != null, "a colonist built the wall (" + w.Ticks + " ticks)");
            if (built != null)
            {
                int graniteAfter = map.listerThings.ThingsOfDef(ThingDefOf.BlocksGranite).Sum(x => x.stackCount);
                t.Check(built.Stuff == ThingDefOf.BlocksGranite, "its material is granite blocks");
                t.Check(built.LabelNoCount.IndexOf(ThingDefOf.BlocksGranite.stuffProps?.stuffAdjective ?? "granite", StringComparison.OrdinalIgnoreCase) >= 0, "label names the material: " + built.LabelCap);
                t.Check(graniteBefore - graniteAfter == 1, "exactly 1 granite block was used (" + graniteBefore + " → " + graniteAfter + ")");
                // deconstruct refund (informational: vanilla rounds the 1-unit refund)
                built.Destroy(DestroyMode.Deconstruct);
                yield return 2;
                int graniteRefund = map.listerThings.ThingsOfDef(ThingDefOf.BlocksGranite).Sum(x => x.stackCount) - graniteAfter;
                t.Note("deconstructing gave back " + graniteRefund + " granite block(s)");
            }

            // 9. material not on the map: menu marks it, the blueprint waits, 1 unit arriving lets it be built
            var jade = T("Jade");
            if (jade != null && GenStuff.AllowedStuffsFor(wall1).Contains(jade))
            {
                RemoveAll(map, jade);
                var entry1 = EntryOf(wall1);
                var des1 = entry1?.Elements.OfType<Designator_Build>().FirstOrDefault(d => d.PlacingDef == wall1);
                if (des1 != null)
                {
                    KitMaterialMenu.Open(des1);
                    var opts = Options(TopMenu());
                    var otherOpt = opts.FirstOrDefault(o => o.Label.Contains("..."));
                    otherOpt?.action?.Invoke();
                    var sub = Options(TopMenu());
                    var jadeOpt = sub.Concat(opts).FirstOrDefault(o => o.Label.StartsWith(GenLabel.ThingLabel(wall1, jade).CapitalizeFirst()));
                    t.Check(jadeOpt != null && jadeOpt.Label.Length > GenLabel.ThingLabel(wall1, jade).Length + 3, "jade (none on the map) is offered and marked: " + jadeOpt?.Label);
                    CloseMenus();
                }
                var c1 = r.CenterCell + IntVec3.East;
                GenConstruct.PlaceBlueprintForBuild(wall1, c1, map, Rot4.North, Faction.OfPlayer, jade);
                yield return 900;
                t.Check(At(map, c1, wall1) == null && !c1.GetThingList(map).Any(x => x is Frame), "without jade the blueprint waits (no frame, no wall after 900 ticks)");
                Drop(map, jade, 1, r.Min);
                foreach (var y in w.Until(() => At(map, c1, wall1) != null, 9000)) yield return y;
                t.Check(w.Ok && At(map, c1, wall1)?.Stuff == jade, "one jade arrives and the wall is built in jade (" + w.Ticks + " ticks)");
            }
            else t.Note("no jade in this game: test 9 skipped");
            if (builder != null && builder.Spawned) builder.Destroy();
            Clear(map, r);
        }
    }

    /// <summary>dndm.doors (tests 10-12): instant doors in any material, a door on a Devil's wall replaces it, free walls hidden by default.</summary>
    sealed class DoorsSuite : KitTestSuite
    {
        public override string Name => "dndm.doors";
        public override int MaxTicks => 30000;

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally { g.Restore(); }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var map = t.Map;
            if (!Rect(map, 9, 7, out var r)) { t.Check(false, "a free 9x7 area"); yield break; }
            var doors = new[] { T("DNDM_Extras_InstantDoor_MkI"), T("DNDM_Extras_InstantDoor_MkII"), T("DNDM_Extras_InstantDoor_MkIII") };
            t.Check(doors.All(d => d != null), "Instant Door Mk. I-III defs");
            if (doors.Any(d => d == null)) yield break;

            // 10. opening time per tier is the same in every material
            var stuffs = new[] { ThingDefOf.WoodLog, ThingDefOf.Steel, ThingDefOf.BlocksGranite };
            var ticks = new int[3, 3];
            int x0 = r.minX;
            for (int i = 0; i < 3; i++)
                for (int s = 0; s < 3; s++)
                {
                    var c = new IntVec3(x0 + i * 3 + s, 0, r.minZ);
                    var d = (Building_Door)Spawn(map, doors[i], stuffs[s], c, Rot4.North);
                    ticks[i, s] = d.TicksToOpenNow;
                    d.Destroy(DestroyMode.Vanish);
                }
            for (int i = 0; i < 3; i++)
                t.Check(ticks[i, 0] == ticks[i, 1] && ticks[i, 1] == ticks[i, 2], "Mk. " + KitTiers.Roman(i + 1) + " opens in " + ticks[i, 0] + " ticks in wood, steel and granite (" + ticks[i, 0] + "/" + ticks[i, 1] + "/" + ticks[i, 2] + ")");
            t.Check(ticks[0, 0] >= ticks[1, 0] && ticks[1, 0] >= ticks[2, 0] && ticks[0, 0] < 45, "faster with every tier and faster than a vanilla door (45)");

            // 10b + 11. a door blueprint on a Devil's wall: no deconstruct job, the frame replaces the wall, one colonist builds it
            var builder = Builder(map, r.CenterCell);
            t.Check(builder != null, "a builder colonist");
            var cases = new List<(ThingDef wall, ThingDef stuff, ThingDef door, ThingDef doorStuff)>
            {
                (T("DNDM_Wall_Stuff_MkI"), ThingDefOf.BlocksGranite, doors[1], ThingDefOf.Steel),
                (T("DNDM_Wall_Everlasting"), null, doors[0], ThingDefOf.WoodLog),
                (T("DNDM_Wall_Free_MkII"), null, T("Door"), ThingDefOf.WoodLog),
            };
            int z = r.minZ + 2, col = r.minX + 1;
            foreach (var (wallDef, wallStuff, doorDef, doorStuff) in cases)
            {
                if (wallDef == null || doorDef == null) { t.Check(false, "defs for the door-on-wall case"); continue; }
                var c = new IntVec3(col, 0, z); col += 3;
                // the test field may lie on soft ground (marsh, sand): a door needs Light, a spawned wall does not ask (run final1 failed so)
                var need = doorDef.terrainAffordanceNeeded;
                if (need != null && !map.terrainGrid.TerrainAt(c).affordances.Contains(need)) map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
                var wall = Spawn(map, wallDef, wallStuff, c, Rot4.North);
                Drop(map, doorStuff, Math.Max(5, doorDef.CostListAdjusted(doorStuff).Sum(x => x.count) + 5), r.CenterCell);
                var ok = GenConstruct.CanPlaceBlueprintAt(doorDef, c, Rot4.North, map, false, null, null, doorStuff);
                t.Check(ok.Accepted, doorDef.defName + " may be placed on " + wallDef.defName + (ok.Accepted ? "" : ": " + ok.Reason));
                var bp = GenConstruct.PlaceBlueprintForBuild(doorDef, c, map, Rot4.North, Faction.OfPlayer, doorStuff);
                yield return 2;
                bool decon = wall.Spawned && map.designationManager.DesignationOn(wall, DesignationDefOf.Deconstruct) != null;
                t.Check(bp != null && !decon, "no deconstruct job for the wall");
                var w = new Wait();
                // the builder was downed by something else on the map in two runs (dar2, dar3; no injury, cause unseen): a downed or
                // dead builder is described in full and replaced by a fresh one, so the door case tests the door, not the map
                int replaced = 0;
                foreach (var y in w.Until(() =>
                {
                    if (At(map, c, doorDef) != null) return true;
                    if (builder == null || builder.Dead || builder.Downed || !builder.Spawned)
                    {
                        if (replaced < 2)
                        {
                            t.Note("builder unable to work, replaced: " + BuilderState(builder, map));
                            if (builder != null && !builder.Destroyed) builder.Destroy(DestroyMode.Vanish);
                            builder = Builder(map, r.CenterCell);
                            replaced++;
                        }
                    }
                    return false;
                }, 12000)) yield return y;
                if (replaced > 0) t.Note(replaced + " builder(s) replaced in this case (see the notes above for the cause)");
                if (!w.Ok)
                {
                    var here = c.GetThingList(map).Select(x => x.def.defName + (x is Frame f ? " (frame, work left " + f.WorkLeft.ToString("0") + ", material " + string.Join("/", f.TotalMaterialCost().Select(cc => cc.thingDef.defName + " " + f.resourceContainer.TotalStackCountOfDef(cc.thingDef) + "/" + cc.count)) + ")" : ""));
                    t.Note("door case not built: on the cell " + string.Join(", ", here) + "; builder job " + builder?.CurJobDef?.defName + " at " + builder?.Position + ", downed " + builder?.Downed + ", mental " + builder?.MentalStateDef?.defName + ", hediffs " + string.Join("/", builder?.health?.hediffSet?.hediffs?.Select(h => h.def.defName + (h.Part != null ? "@" + h.Part.def.defName : "")) ?? new string[0]) + "; hostiles on the map " + string.Join("/", map.mapPawns.AllPawnsSpawned.Where(p => p.HostileTo(Faction.OfPlayer)).Select(p => p.def.defName + "@" + p.Position)) + "; " + doorStuff.defName + " on the map " + map.listerThings.ThingsOfDef(doorStuff).Sum(x => x.stackCount));
                }
                t.Check(w.Ok && !wall.Spawned, doorDef.defName + " built where " + wallDef.defName + " stood (" + w.Ticks + " ticks)");
            }
            if (builder != null && builder.Spawned) builder.Destroy();

            // 12. free walls: hidden by default, visible with the switch, standing ones work
            var free = T("DNDM_Wall_Free_MkI");
            var gate = free?.PlaceWorkers?.OfType<PlaceWorker_DNDMGate>().FirstOrDefault();
            t.Check(gate != null && !gate.IsBuildDesignatorVisible(free), "Devil's Free Wall hidden by default");
            g.Set("dndm.wallsShowFreeWalls", true); Apply();
            t.Check(gate != null && gate.IsBuildDesignatorVisible(free), "\"Devil's Free Wall\" switch on: visible");
            g.Set("dndm.wallsShowFreeWalls", false); Apply();
            var fw = Spawn(map, free, null, new IntVec3(r.maxX, 0, r.maxZ), Rot4.North);
            t.Check(fw.Spawned && DNDMAreas.DefWorks(free) && fw.HitPoints > 0, "a standing free wall stays and works while hidden");
            Clear(map, r);
            t.Note("test 13 (1.x save with stuffless doors) is manual: no 1.x save with such doors on this machine");
        }
    }

    /// <summary>dndm.tiers (tests 14-18, 20): change tier in place keeps storage, bills, charge, paint, attachments, roof, HP ratio, forbidden.</summary>
    sealed class TiersSuite : KitTestSuite
    {
        public override string Name => "dndm.tiers";
        public override int MaxTicks => 6000;

        static ThingDef Sib(Thing x, int tier) => KitTiers.SiblingAt(x.def, tier);

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            if (!Rect(map, 11, 9, out var r)) { t.Check(false, "a free 11x9 area"); yield break; }
            var c = r.Min + new IntVec3(1, 0, 1);

            // 14. shelf: items stay, filter stays, still selected; downgrade with overflow loses nothing
            var shelf1 = T("DNDM_Extras_InfiniteShelf_MkI");
            t.Check(KitTiers.SiblingsOf(shelf1)?.Count == 3, "Infinite Shelf has 3 tiers (" + KitTiers.SiblingsOf(shelf1)?.Count + ")");
            var shelf = (Building_Storage)Spawn(map, shelf1, ThingDefOf.Steel, c, Rot4.North);
            shelf.settings.filter.SetDisallowAll();
            shelf.settings.filter.SetAllow(ThingDefOf.Steel, true);
            shelf.settings.filter.SetAllow(ThingDefOf.WoodLog, true);
            var cells = shelf.AllSlotCellsList();
            foreach (var cell in cells) { var s = ThingMaker.MakeThing(ThingDefOf.Steel); s.stackCount = 50; GenSpawn.Spawn(s, cell, map); }
            int itemsBefore = cells.Sum(cc => cc.GetThingList(map).Where(x => x.def == ThingDefOf.Steel).Sum(x => x.stackCount));
            Find.Selector.ClearSelection(); Find.Selector.Select(shelf, false, false);
            var shelf3 = KitTiers.Swap(shelf, Sib(shelf, 3)) as Building_Storage;
            t.Check(shelf3 != null && shelf3.def == Sib(shelf3, 3), "shelf Mk. I → Mk. III");
            if (shelf3 != null)
            {
                int itemsAfter = cells.Sum(cc => cc.GetThingList(map).Where(x => x.def == ThingDefOf.Steel).Sum(x => x.stackCount));
                t.Check(itemsAfter == itemsBefore, "items stay on the cells (" + itemsBefore + " → " + itemsAfter + ")");
                t.Check(shelf3.settings.filter.Allows(ThingDefOf.Steel) && shelf3.settings.filter.Allows(ThingDefOf.WoodLog) && !shelf3.settings.filter.Allows(ThingDefOf.ComponentIndustrial), "storage filter kept");
                t.Check(Find.Selector.IsSelected(shelf3), "still selected");
                if (shelf3.def.MadeFromStuff) t.Check(shelf3.Stuff == ThingDefOf.Steel, "material kept");
                foreach (var cell in cells) for (int i = 0; i < 6; i++) { var s = ThingMaker.MakeThing(ThingDefOf.Steel); s.stackCount = 75; GenPlace.TryPlaceThing(s, cell, map, ThingPlaceMode.Direct); }
                int full = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
                var back = KitTiers.Swap(shelf3, Sib(shelf3, 1));
                yield return 60;
                int fullAfter = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
                t.Check(back != null && fullAfter == full, "downgrade with more stacks than Mk. I holds: nothing vanishes (" + full + " → " + fullAfter + " steel on the map)");
                back?.Destroy(DestroyMode.Vanish);
            }
            Clear(map, r);

            // 15. Creator: bills move with it, same order
            var cre1 = T("DNDM_Replicator_MkI");
            var cre = (Building_WorkTable)Spawn(map, cre1, null, c, Rot4.North);
            var targets = new[] { ThingDefOf.Steel, ThingDefOf.WoodLog, ThingDefOf.Silver, ThingDefOf.ComponentIndustrial, ThingDefOf.MedicineIndustrial };
            foreach (var td in targets) { var b = new Bill_DNDMReplicate(ReplicatorModule.Recipe); b.SetTarget(td, null, 10, QualityCategory.Normal); cre.billStack.AddBill(b); }
            var cre2 = KitTiers.Swap(cre, Sib(cre, 2)) as Building_WorkTable;
            var order = cre2?.billStack.Bills.OfType<Bill_DNDMReplicate>().Select(b => b.targetDef).ToList();
            t.Check(cre2 != null && order != null && order.SequenceEqual(targets), "Creator Mk. I → Mk. II keeps its 5 bills in order (" + (order == null ? "-" : string.Join(", ", order.Select(o => o?.defName))) + ")");
            t.Check(cre2 != null && cre2.billStack.Bills.All(b => b.billStack == cre2.billStack && !b.DeletedOrDereferenced), "the bills belong to the new Creator and are alive");
            cre2?.Destroy(DestroyMode.Vanish);
            t.Note("bill in progress by a pawn during the change: not automated (handoff test 15, manual)");

            // 16. battery charge as a share of the new capacity
            var bat3 = (Building)Spawn(map, T("DNDM_Battery_MkIII"), null, c, Rot4.North);
            bat3.TryGetComp<CompPowerBattery>()?.SetStoredEnergyPct(1f);
            var bat1 = KitTiers.Swap(bat3, Sib(bat3, 1));
            float p1 = bat1?.TryGetComp<CompPowerBattery>()?.StoredEnergyPct ?? -1f;
            t.Check(Mathf.Abs(p1 - 1f) < 0.01f, "battery Mk. III full → Mk. I full (" + p1.ToStringPercent() + ")");
            bat1?.TryGetComp<CompPowerBattery>()?.SetStoredEnergyPct(0.5f);
            var bat3b = bat1 == null ? null : KitTiers.Swap(bat1, Sib(bat1, 3));
            float p3 = bat3b?.TryGetComp<CompPowerBattery>()?.StoredEnergyPct ?? -1f;
            t.Check(Mathf.Abs(p3 - 0.5f) < 0.01f, "battery Mk. I half → Mk. III half (" + p3.ToStringPercent() + ")");
            bat3b?.Destroy(DestroyMode.Vanish);

            // 17. painted wall with a wall lamp, under a roof: paint, lamp, roof and room stay
            var wall1 = T("DNDM_Wall_Stuff_MkI");
            var ring = CellRect.CenteredOn(r.CenterCell, 5, 5);
            var walls = new List<Thing>();
            foreach (var cell in ring.EdgeCells) walls.Add(Spawn(map, wall1, ThingDefOf.BlocksGranite, cell, Rot4.North));
            foreach (var cell in ring) map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
            var target = walls.First(x => x.Position == new IntVec3(ring.CenterCell.x, 0, ring.maxZ));
            var paint = DefDatabase<ColorDef>.AllDefsListForReading.FirstOrDefault(cd => cd.colorType == ColorType.Structure);
            if (paint != null) ((Building)target).ChangePaint(paint);
            Thing lamp = null;
            var lampDef = T("DNDM_Light_WallLamp");
            var lampCell = target.Position + IntVec3.South;
            if (lampDef != null) lamp = Spawn(map, lampDef, null, lampCell, Rot4.North);
            yield return 2;
            var roomBefore = lampCell.GetRoom(map);
            var target3 = KitTiers.Swap(target, Sib(target, 3)) as Building;
            yield return 30;
            t.Check(target3 != null && target3.def == Sib(target3, 3), "painted wall Mk. I → Mk. III");
            if (target3 != null)
            {
                t.Check(paint == null || target3.PaintColorDef == paint, "paint kept (" + target3.PaintColorDef?.defName + ")");
                t.Check(lamp == null || lamp.Spawned, "the wall lamp on it is still there");
                t.Check(ring.Cells.All(cell => map.roofGrid.RoofAt(cell) != null), "the roof did not collapse");
                var roomAfter = lampCell.GetRoom(map);
                t.Check(roomAfter != null && !roomAfter.PsychologicallyOutdoors && roomAfter.CellCount == 9, "the room stays a room (" + roomAfter?.CellCount + " cells" + (roomBefore != null ? ", was " + roomBefore.CellCount : "") + ")");
            }
            foreach (var cell in ring) map.roofGrid.SetRoof(cell, null);
            Clear(map, ring);

            // 18. hit point ratio and forbidden state
            var tur = Spawn(map, T("DNDM_Defense_TurretMkII"), null, c, Rot4.North);
            tur.HitPoints = tur.MaxHitPoints / 2;
            var tur2 = KitTiers.Swap(tur, Sib(tur, 3));
            t.Note("turret family: " + string.Join(", ", KitTiers.SiblingsOf(tur.def)?.Select(d => d.defName + " " + d.size) ?? new string[0]) + " (Mk. I is 1x1, so it is its own family)");
            float ratio = tur2 == null ? -1f : (float)tur2.HitPoints / tur2.MaxHitPoints;
            t.Check(Mathf.Abs(ratio - 0.5f) < 0.02f, "damaged turret (50 %) → other tier at " + ratio.ToStringPercent());
            tur2?.Destroy(DestroyMode.Vanish);
            var door = Spawn(map, T("DNDM_Extras_InstantDoor_MkI"), ThingDefOf.Steel, c, Rot4.North);
            door.SetForbidden(true, false);
            var door2 = KitTiers.Swap(door, Sib(door, 3));
            t.Check(door2 != null && door2.IsForbidden(Faction.OfPlayer) && door2.Stuff == ThingDefOf.Steel, "forbidden steel door stays forbidden and steel");
            door2?.Destroy(DestroyMode.Vanish);

            // 20. one gizmo for a mixed selection, one menu option per tier, all change
            var group = new List<Thing>();
            for (int i = 0; i < 3; i++) group.Add(Spawn(map, shelf1, ThingDefOf.Steel, r.Min + new IntVec3(i * 2, 0, 6), Rot4.North));
            for (int i = 0; i < 2; i++) group.Add(Spawn(map, T("DNDM_Defense_TurretMkIII"), null, r.Min + new IntVec3(7 + i * 2, 0, 6), Rot4.North));
            var gizmos = group.SelectMany(x => ((ThingWithComps)x).GetGizmos()).OfType<Command_KitTierSwap>().ToList();
            t.Check(gizmos.Count == 5 && gizmos.All(gz => gz.GroupsWith(gizmos[0])), "every selected building has the tier gizmo and they group into one (" + gizmos.Count + ")");
            if (gizmos.Count > 0)
            {
                CloseMenus();
                gizmos[0].ProcessGroupInput(new Event(), gizmos.Cast<Gizmo>().ToList());
                var opts = Options(TopMenu());
                t.Note("tier menu: " + string.Join(" | ", opts.Select(o => o.Label)));
                var two = opts.FirstOrDefault(o => o.Label.Contains("(5"));
                t.Check(two != null, "an option changes all five at once");
                two?.action?.Invoke();
                CloseMenus();
                var now = r.Cells.SelectMany(cell => cell.GetThingList(map)).Distinct().Where(x => KitTiers.TierOf(x.def) == 2).Select(x => x.def.defName).ToList();
                t.Check(now.Count == 5, "all five are Mk. II now (" + string.Join(", ", now) + ")");
            }
            Clear(map, r);
        }
    }

    /// <summary>dndm.zerobuild (test 21): "researched only" follows research at once; a cost list changed by another mod does not leak.</summary>
    sealed class ZeroBuildSuite : KitTestSuite
    {
        public override string Name => "dndm.zerobuild";
        public override int MaxTicks => 3000;

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally { g.Restore(); }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            t.Check(!DNDMMod.K.Current.SectionOn("zerobuild") && !DNDMMod.K.Current.SectionOn("production"), "Zero Build and Production are off by default");
            var d = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(x => x.BuildableByPlayer && !x.MadeFromStuff && x.costList != null && x.costList.Count > 0
                && x.GetModExtension<DNDMDefExtension>() == null && x.researchPrerequisites != null && x.researchPrerequisites.Count > 0 && x.researchPrerequisites.Any(p => !p.IsFinished));
            t.Check(d != null, "an unresearched building with a cost list: " + d?.defName);
            if (d == null) yield break;
            var others = DefDatabase<ThingDef>.AllDefsListForReading.Where(x => x != d && x.BuildableByPlayer && !x.MadeFromStuff && x.costList != null && x.costList.Count > 0 && x.GetModExtension<DNDMDefExtension>() == null && x.IsResearchFinished).Take(2).ToList();
            g.Section("zerobuild", true); g.Set("dndm.zeroBuildResearchedOnly", true); Apply();
            yield return 2;
            var before = d.CostListAdjusted(null);
            t.Check(before.Count > 0, "before the research: full cost (" + string.Join(", ", before.Select(c => c.thingDef.defName + "x" + c.count)) + ")");
            foreach (var p in d.researchPrerequisites.ToList()) if (!p.IsFinished) Find.ResearchManager.FinishProject(p, false, null, false);
            var after = d.CostListAdjusted(null);
            t.Check(after.Count == 0, "after FinishProject: free at once (" + after.Count + " entries)");
            if (others.Count == 2)
            {
                var l1 = others[0].CostListAdjusted(null);
                t.Check(l1.Count == 0, others[0].defName + " is free");
                l1.Add(new ThingDefCountClass(ThingDefOf.Steel, 5));    // another mod appends to the returned list
                var l2 = others[1].CostListAdjusted(null);
                var l1b = others[0].CostListAdjusted(null);
                t.Check(l2.Count == 0 && l1b.Count == 0, "a list changed by someone else does not leak to another building and is repaired (" + l2.Count + ", " + l1b.Count + ")");
            }
            g.Section("zerobuild", false); Apply();
            yield return 2;
            t.Check(d.CostListAdjusted(null).Count > 0, "Zero Build switched off: costs are back");
        }
    }

    /// <summary>dndm.rules: G13 rules for the core: no trading, settings reach the code at once, per save, the switch-off rule in the tick gate.</summary>
    sealed class RulesSuite : KitTestSuite
    {
        public override string Name => "dndm.rules";
        public override int MaxTicks => 3000;

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally { g.Restore(); }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var ours = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.GetModExtension<DNDMDefExtension>() != null).ToList();
            var tradeable = ours.Where(d => d.tradeability != Tradeability.None || (d.tradeTags != null && d.tradeTags.Count > 0) || (d.thingSetMakerTags != null && d.thingSetMakerTags.Count > 0)).Select(d => d.defName).ToList();
            t.Check(tradeable.Count == 0, "every Devil's thing (" + ours.Count + ") has tradeability None and no trade/loot tags" + (tradeable.Count > 0 ? ": " + string.Join(", ", tradeable.Take(10)) : ""));
            var minifiable = ours.FirstOrDefault(d => d.Minifiable);
            if (minifiable != null)
            {
                var inner = ThingMaker.MakeThing(minifiable, minifiable.MadeFromStuff ? GenStuff.DefaultStuffFor(minifiable) : null);
                var mini = inner.MakeMinified();
                t.Check(mini != null && !TradeUtility.EverPlayerSellable(mini.GetInnerIfMinified().def), "a packed Devil's building cannot be sold (" + minifiable.defName + ")");
                mini?.Destroy(DestroyMode.Vanish);
            }

            // settings → fields, immediately; per save
            var k = DNDMMod.K;
            t.Check(k.HasSaveProfile && ReferenceEquals(k.Current, k.SaveProfile), "values are per save in this game");
            var walls = DNDMRegistry.Get<WallsModule>();
            g.Set("dndm.wallsHpBase", 1200f); Apply();
            t.Check(walls.hpBase == 1200f, "a changed value reaches the module field (Walls hp base " + walls.hpBase + ")");
            g.Set("dndm.tierFactor2", 25f); Apply();
            t.Check(DNDMMod.Settings.Tier(2) == 25f, "a changed Mk. factor reaches the code (" + DNDMMod.Settings.Tier(2) + ")");
            float hp = T("DNDM_Wall_Stuff_MkII").GetStatValueAbstract(StatDefOf.MaxHitPoints, ThingDefOf.BlocksGranite);
            t.Note("Devil's Wall Mk. II in granite with hp base 1200 and factor 25: " + hp + " HP");
            t.Check(DNDMSync.Count >= 300, "bound settings: " + DNDMSync.Count);

            // the switch-off rule reaches the comps (tick gate) only with the global setting
            var lamp = T("DNDM_Extras_GrowthLamp_MkI");
            if (lamp != null)
            {
                g.Set("dndm.extrasOnGrowthLamp", false); Apply();
                t.Check(DNDMAreas.DefWorks(lamp), "growth lamp family off: still working (default rule)");
                g.Set("dndm.offStopsStanding", true); Apply();
                t.Check(!DNDMAreas.DefWorks(lamp), "with the global rule: stopped");
            }
            yield return 1;
        }
    }

    /// <summary>
    /// dndm.saveload (test 22, explicit): phase 1 spawns one of every Devil's building of the available areas (with a material where
    /// it needs one) and writes the list; phase 2 (after the load) finds every one of them again with the same def and material.
    /// The Angel's buildings (2.1) are switched off right after spawning: switched on they would act on the colony during the round
    /// trip (turrets shoot the colonists, raids come, needs fall faster) and make the other suites of the run depend on chance. Their
    /// switch state goes through the save too.
    /// Run: jbmod DefinitelyNotDevMode _two dndm_sl dndm.saveload,kit.saveload
    /// </summary>
    sealed class SaveLoadSuite : KitTestSuite
    {
        public override string Name => "dndm.saveload";
        public override int MaxTicks => 3000;
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;

        static string ListFile => Path.Combine(Path.GetTempPath(), "dndm_saveload_things.txt");   // same in both phases (each phase has its own fake HOME)

        static bool IsAngel(ThingDef d) => DNDMRegistry.ById(d.GetModExtension<DNDMDefExtension>()?.category)?.IsAngel == true;

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            var existing = map.listerThings.AllThings.Where(x => x.def.GetModExtension<DNDMDefExtension>() != null && x.Faction == Faction.OfPlayer).ToList();
            if (t.Phase == 1)   // the framework knows the phase (a save of another suite may hold Devil's things too)
            {
                var defs = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.GetModExtension<DNDMDefExtension>() != null && d.BuildableByPlayer && d.category == ThingCategory.Building).ToList();
                var lines = new List<string>();
                int placed = 0, failed = 0, angelOff = 0;
                var noSwitch = new List<string>();
                foreach (var d in defs)
                {
                    bool done = false;
                    bool Free(IntVec3 c)
                    {
                        var rect = GenAdj.OccupiedRect(c, Rot4.North, d.Size).ExpandedBy(1);
                        return rect.InBounds(map) && !rect.Cells.Any(x => !x.Standable(map) || x.GetFirstBuilding(map) != null || x.GetFirstPawn(map) != null || x.GetFirstItem(map) != null);
                    }
                    // random cells near the middle first; a map with mountains or water near the middle gets an ordered scan of the
                    // whole map (nearest first) instead of a failed check
                    IEnumerable<IntVec3> Cells()
                    {
                        for (int tries = 0; tries < 400; tries++) yield return CellFinder.RandomClosewalkCellNear(t.Center, map, 45);
                        foreach (var c in map.AllCells.Where(x => !x.Fogged(map)).OrderBy(x => x.DistanceToSquared(t.Center))) yield return c;
                    }
                    foreach (var c in Cells())
                    {
                        if (done) break;
                        if (!Free(c)) continue;
                        try
                        {
                            var th = Spawn(map, d, null, c, Rot4.North);
                            if (IsAngel(d))
                            {
                                if (Flick(th, false)) angelOff++; else noSwitch.Add(d.defName);
                            }
                            lines.Add(th.def.defName + "|" + (th.Stuff?.defName ?? "-") + "|" + th.Position.x + "," + th.Position.z + "|" + (IsAngel(d) ? "off" : "-"));
                            done = true; placed++;
                        }
                        catch (Exception e) { t.Note("could not spawn " + d.defName + ": " + e.Message); break; }
                    }
                    if (!done) failed++;
                }
                File.WriteAllLines(ListFile, lines);
                t.Check(placed > 0 && failed == 0, "phase 1: one of every Devil's building spawned (" + placed + " of " + defs.Count + ")");
                t.Check(angelOff > 0 && noSwitch.Count == 0, "phase 1: every Angel's building has an off switch and is switched off for the round trip (" + angelOff
                    + (noSwitch.Count > 0 ? "; without a switch: " + string.Join(", ", noSwitch) : "") + ")");
                yield return 60;
                yield break;
            }
            t.Note("phase 2: " + existing.Count + " Devil's things in the loaded save");
            var want = File.Exists(ListFile) ? File.ReadAllLines(ListFile).ToList() : new List<string>();
            t.Check(want.Count > 0, "the list of phase 1 exists (" + want.Count + ")");
            var missing = new List<string>();
            var turnedOn = new List<string>();
            int wantOff = 0;
            foreach (var l in want)
            {
                var p = l.Split('|'); var xy = p[2].Split(',');
                var c = new IntVec3(int.Parse(xy[0]), 0, int.Parse(xy[1]));
                var th = c.GetThingList(map).FirstOrDefault(x => x.def.defName == p[0]);
                if (th == null || (th.Stuff?.defName ?? "-") != p[1]) { missing.Add(l); continue; }
                if (p.Length > 3 && p[3] == "off")
                {
                    wantOff++;
                    if (!DNDMAngel.FlickedOff(th)) turnedOn.Add(p[0]);
                }
            }
            t.Check(missing.Count == 0, "every Devil's building came back with its def, tier and material (" + (want.Count - missing.Count) + "/" + want.Count + (missing.Count > 0 ? "; missing " + string.Join(", ", missing.Take(8)) : "") + ")");
            t.Check(wantOff > 0 && turnedOn.Count == 0, "the Angel's buildings came back switched off (" + (wantOff - turnedOn.Count) + "/" + wantOff + (turnedOn.Count > 0 ? "; on: " + string.Join(", ", turnedOn.Take(8)) : "") + ")");
            yield return 600;
            t.Note("red errors after the load are counted by the harness for the whole run (exit code)");
        }
    }

    /// <summary>dndm.hospitality (tests 6 and 19, explicit: needs Hearth &amp; Harbor in the run): four entries appear, Concierge/ATM keep their timer on a tier change.</summary>
    sealed class HospitalitySuite : KitTestSuite
    {
        public override string Name => "dndm.hospitality";
        public override int MaxTicks => 3000;
        public override bool ExplicitOnly => true;

        public override IEnumerable<int> Run(TestContext t)
        {
            var m = DNDMRegistry.Get<HospitalityModule>();
            t.Check(m != null && m.Available && DNDMMod.K.On("hospitality"), "Hearth & Harbor found: the Hospitality area is available and on");
            if (m == null || !m.Available) yield break;
            var groups = new[] { "Concierge", "Atm", "Croupier", "Critic" }.Select(n => T("DNDM_Hospitality_" + n) ?? T("DNDM_Hospitality_" + n + "_MkI")).ToList();
            t.Check(groups.All(d => d != null), "the four Hospitality defs exist");
            var entries = groups.Where(d => d != null).Select(d => EntryOf(d) ?? (Designator)DNDMArchitect.Devils.AllResolvedDesignators.FirstOrDefault(x => (x as Designator_Place)?.PlacingDef == d)).ToList();
            t.Check(entries.Count == 4 && entries.All(e => e != null && e.Visible), "four visible Hospitality entries in the Devil's tab (" + entries.Count(e => e != null && e.Visible) + ")");
            var map = t.Map;
            foreach (var n in new[] { "Concierge", "Atm" })
            {
                var d1 = T("DNDM_Hospitality_" + n + "_MkI");
                if (d1 == null) { t.Check(false, n + " Mk. I def"); continue; }
                var th = (ThingWithComps)Spawn(map, d1, null, t.FreeCellNearCenter(), Rot4.North);
                var comp = th.AllComps.FirstOrDefault(c => c is IKitTierState);
                var f = comp?.GetType().GetField("lastTick", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f == null) { t.Check(false, n + ": timer field found"); th.Destroy(); continue; }
                f.SetValue(comp, 12345);
                var neu = KitTiers.Swap(th, KitTiers.SiblingAt(d1, 3)) as ThingWithComps;
                var comp2 = neu?.AllComps.FirstOrDefault(c => c.GetType() == comp.GetType());
                t.Check(comp2 != null && (int)f.GetValue(comp2) == 12345, n + " Mk. I → Mk. III keeps its daily timer");
                neu?.Destroy(DestroyMode.Vanish);
            }
            yield return 1;
        }
    }
}
#endif
