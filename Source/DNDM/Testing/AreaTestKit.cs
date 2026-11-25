#if JB_TESTS
// Helpers of the DLC area suites (GenesSuites.cs, IdeologySuites.cs, RoyaltySuites.cs, GravshipSuites.cs, AnomalySuites.cs, AreaShotSuite.cs).
// Compiled only with -p:JBTests=true, never shipped.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM.Testing
{
    internal static class AreaKit
    {
        public const string HarmonyId = "juliusberger00.definitelynotdevmode";

        /// <summary>True when DNDM has a patch (prefix/postfix/transpiler) on the method.</summary>
        public static bool Patched(MethodBase m)
        {
            if (m == null) return false;
            var info = Harmony.GetPatchInfo(m);
            return info != null && info.Owners.Any(o => o.StartsWith(HarmonyId));   // test slots rename the packageId (…slotN)
        }

        public static bool Patched(Type t, string method, MethodType kind = MethodType.Normal)
        {
            MethodBase m = kind == MethodType.Getter ? AccessTools.PropertyGetter(t, method) : AccessTools.Method(t, method);
            return Patched(m);
        }

        /// <summary>A command of a thing whose label starts with the translated text of <paramref name="labelStart"/>.</summary>
        public static Command Gizmo(Thing t, string labelStart)
        {
            if (t == null) return null;
            return t.GetGizmos().OfType<Command>().FirstOrDefault(c => !c.Label.NullOrEmpty() && c.Label.StartsWith(labelStart));
        }

        /// <summary>The command's label prefix for a FaithUtil key ("..._Label" translated, cut before the first argument).</summary>
        public static string LabelStart(string key)
        {
            string s = (key + "_Label").Translate().ToString();
            int i = s.IndexOf('{');
            return (i > 0 ? s.Substring(0, i) : s).Trim();
        }

        public static string KeyStart(string key)
        {
            string s = key.Translate().ToString();
            int i = s.IndexOf('{');
            return (i > 0 ? s.Substring(0, i) : s).Trim();
        }

        /// <summary>A plain player colonist (no work), spawned near <paramref name="near"/>.</summary>
        public static Pawn Colonist(Map map, IntVec3 near, Gender? gender = null, Faction faction = null, bool spawn = true)
        {
            var req = new PawnGenerationRequest(PawnKindDefOf.Colonist, faction ?? Faction.OfPlayer, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                canGeneratePawnRelations: false, mustBeCapableOfViolence: false, allowAddictions: false, allowFood: false, fixedGender: gender,
                developmentalStages: DevelopmentalStage.Adult);
            var p = PawnGenerator.GeneratePawn(req);
            if (spawn)
            {
                var c = CellFinder.StandableCellNear(near, map, 6f);
                if (!c.IsValid) c = CellFinder.RandomClosewalkCellNear(near.ClampInsideMap(map), map, 15);
                if (!c.IsValid || !c.InBounds(map)) c = TestCells.Anchor(map);
                GenSpawn.Spawn(p, c, map);
            }
            if (p.needs?.food != null) p.needs.food.CurLevelPercentage = 1f;
            if (p.needs?.rest != null) p.needs.rest.CurLevelPercentage = 1f;
            if (p.needs?.mood != null) p.needs.mood.CurLevel = 1f;
            return p;
        }

        /// <summary>Destroys a test pawn quietly (also when it is held somewhere).</summary>
        public static void Gone(Pawn p)
        {
            if (p == null || p.Destroyed) return;
            try
            {
                if (!p.Spawned && p.ParentHolder is IThingHolder h) h.GetDirectlyHeldThings()?.Remove(p);
                p.Destroy(DestroyMode.Vanish);
            }
            catch (Exception e) { Log.Warning("[DNDM test] could not remove test pawn " + p + ": " + e.Message); }
        }

        public static void Gone(Thing t)
        {
            if (t == null || t.Destroyed) return;
            if (t is Pawn p) { Gone(p); return; }
            try { t.Destroy(DestroyMode.Vanish); } catch (Exception e) { Log.Warning("[DNDM test] could not remove " + t + ": " + e.Message); }
        }

        /// <summary>Spawns a finished building of the player, any def (stuff = default), on a free cell near <paramref name="cell"/>.</summary>
        public static Thing Put(Map map, ThingDef def, IntVec3 cell, Rot4? rot = null, Faction faction = null)
        {
            var t = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            if (def.CanHaveFaction) t.SetFaction(faction ?? Faction.OfPlayer);
            return GenSpawn.Spawn(t, cell, map, rot ?? Rot4.North, WipeMode.Vanish);
        }

        /// <summary>
        /// A test field of w x h cells: a free rectangle near the map anchor if there is one (TestCells), otherwise the rectangle around
        /// the anchor is made free: everything but pawns removed (rock too), unbuildable ground (water, mud) turned into concrete, roof off.
        /// </summary>
        public static bool Field(Map map, int w, int h, out CellRect r)
        {
            if (TestCells.TryFindFreeRect(map, w, h, out r) || TestCells.TryFindFreeRect(map, w, h, out r, 3, 70f)) return true;
            var a = TestCells.Anchor(map);
            r = new CellRect(a.x - w / 2, a.z - h / 2, w, h).ClipInsideMap(map);
            if (r.Width < w || r.Height < h) return false;
            var ring = r.ExpandedBy(1).ClipInsideMap(map);
            var pawns = new List<Pawn>();
            foreach (var c in ring)
            {
                foreach (var t in c.GetThingList(map).ToList())
                {
                    if (t is Pawn p) { pawns.Add(p); continue; }
                    if (!t.Destroyed && t.def.destroyable) t.Destroy(DestroyMode.Vanish);
                }
                var ter = c.GetTerrain(map);
                if (ter.passability != Traversability.Standable || !ter.affordances.Contains(TerrainAffordanceDefOf.Heavy)) map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
                map.roofGrid.SetRoof(c, null);
            }
            map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms();
            foreach (var p in pawns)
            {
                var to = CellFinder.RandomClosewalkCellNear(r.ExpandedBy(3).ClipInsideMap(map).EdgeCells.First(), map, 4);
                if (to.IsValid) { p.Position = to; p.Notify_Teleported(); }
            }
            return true;
        }

        /// <summary>
        /// Makes a titled colonist one vanilla makes apparel demands of: vanilla drops every apparel demand of a nudist (the Nudist
        /// trait, or an ideoligion that prefers nudity; ApparelUtility.IsRequirementActive). Removes the trait, moves the pawn to an
        /// ideoligion without nudity when there is one, drops the cached requirement lists. Returns a note for the check text.
        /// </summary>
        public static string MakeDemanding(Pawn p)
        {
            string note = "";
            var nudistDef = DefDatabase<TraitDef>.GetNamedSilentFail("Nudist");
            var nudist = nudistDef == null ? null : p.story?.traits.GetTrait(nudistDef);
            if (nudist != null) { p.story.traits.RemoveTrait(nudist); note += ", Nudist trait removed"; }
            if (ModsConfig.IdeologyActive && p.Ideo != null && p.Ideo.IdeoPrefersNudity())
            {
                var clothed = Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => !i.IdeoPrefersNudity());
                note += ", ideoligion " + p.Ideo.name + " prefers nudity: moved to " + (clothed?.name ?? "(none found)");
                if (clothed != null) p.ideo.SetIdeo(clothed);
            }
            p.apparel?.Notify_TitleChanged();
            return note;
        }

        /// <summary>Gravship substructure on a cell (top layers removed first: substructure is a foundation and refuses a floor above).</summary>
        public static void Substructure(Map map, IntVec3 c)
        {
            var tg = map.terrainGrid;
            for (int i = 0; i < 4 && tg.UnderTerrainAt(c) != null; i++) tg.RemoveTopLayer(c, false);
            if (tg.FoundationAt(c) != null) tg.RemoveFoundation(c, false);
            tg.SetTerrain(c, TerrainDefOf.Substructure);
        }

        /// <summary>A sealed room: walls (vanilla steel walls) around an inner rectangle, roofed. Returns the room of the centre cell.</summary>
        public static Room BuildRoom(Map map, CellRect inner, List<Thing> made)
        {
            var outer = inner.ExpandedBy(1);
            foreach (var c in outer.EdgeCells)
            {
                var w = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel);
                w.SetFaction(Faction.OfPlayer);
                made?.Add(GenSpawn.Spawn(w, c, map, WipeMode.Vanish));
            }
            foreach (var c in outer) map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
            map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms();
            return inner.CenterCell.GetRoom(map);
        }

        public static void Unroof(Map map, CellRect r)
        {
            foreach (var c in r.ExpandedBy(1)) if (c.InBounds(map)) map.roofGrid.SetRoof(c, null);
        }

        public static object Call(object target, string method, params object[] args)
        {
            MethodInfo m = null;
            if (args.All(a => a != null))
                m = target.GetType().GetMethods(AccessTools.all).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length
                    && x.GetParameters().Select((p, i) => p.ParameterType.IsInstanceOfType(args[i])).All(b => b));
            m ??= AccessTools.Method(target.GetType(), method);
            if (m == null) throw new MissingMethodException(target.GetType().Name, method);
            return m.Invoke(target, args);
        }

        public static T Field<T>(object target, string field)
        {
            var f = AccessTools.Field(target.GetType(), field);
            return f == null ? default : (T)f.GetValue(target);
        }

        public static void SetField(object target, string field, object value)
        {
            var f = AccessTools.Field(target.GetType(), field);
            f?.SetValue(target, value);
        }

        // screenshots -------------------------------------------------------------------------------------------------------
        /// <summary>Screenshot folder from JB_UI_SHOTS (a folder, "1" = the game's screenshot folder), or null.</summary>
        public static string ShotDir
        {
            get
            {
                string v = Environment.GetEnvironmentVariable("JB_UI_SHOTS");
                if (string.IsNullOrEmpty(v) || v == "0") return null;
                if (v == "1") { try { return GenFilePaths.ScreenshotFolderPath; } catch { return null; } }
                return v;
            }
        }

        /// <summary>A screenshot through the harness when JB_UI_SHOTS is set; true when one was taken.</summary>
        public static bool Shot(TestContext t, string name)
        {
            if (ShotDir == null) return false;
            t.Shot(name);
            return true;
        }

        /// <summary>Every buildable DNDM ThingDef of an area (module id), sorted by family and tier.</summary>
        public static List<ThingDef> AreaDefs(string moduleId)
            => DefDatabase<ThingDef>.AllDefsListForReading
                .Where(d => d.GetModExtension<DNDMDefExtension>()?.category == moduleId && d.BuildableByPlayer)
                .OrderBy(d => d.designatorDropdown?.defName ?? d.defName).ThenBy(d => d.GetModExtension<DNDMDefExtension>()?.tier ?? 0).ToList();
    }
}
#endif
