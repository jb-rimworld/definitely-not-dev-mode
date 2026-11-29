using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using JBFramework;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The per-map runtime helpers (healing floors, growth lamp/aura/healing station, thermostats). Plain objects, one per map, ticked
    /// from the mod's OnTick: no MapComponent class of DNDM is ever written into a save (they hold nothing worth saving).
    /// </summary>
    public static class DNDMMaps
    {
        sealed class Per
        {
            public FloorsPulse floors;
            public ExtrasPulse extras;
            public Thermostats thermostats;
        }

        static readonly ConditionalWeakTable<Map, Per> table = new ConditionalWeakTable<Map, Per>();

        static Per Of(Map map)
        {
            if (map == null) return null;
            return table.GetValue(map, m => new Per { floors = new FloorsPulse(m), extras = new ExtrasPulse(m), thermostats = new Thermostats() });
        }

        /// <summary>The thermostat driver of a map (comps register on spawn).</summary>
        public static Thermostats Thermostats(Map map) => Of(map)?.thermostats;

        /// <summary>A map was removed or is about to be read from a save: its helpers start empty (framework MapData reset).</summary>
        public static void Forget(Map map) { if (map != null) table.Remove(map); }

        /// <summary>Every tick: the helpers of every map, each in the mod's error fence.</summary>
        public static void Tick()
        {
            var maps = Find.Maps;
            if (maps == null) return;
            for (int i = 0; i < maps.Count; i++)
            {
                var p = Of(maps[i]);
                if (p == null) continue;
                p.floors.Tick();
                p.extras.Tick();
                p.thermostats.Tick();
            }
        }
    }

    /// <summary>
    /// Everything of DNDM that lives in a save goes through JB Framework (no Game/Map component class of the mod in new saves),
    /// the old component classes are read once from old saves, and "Prepare for removal" cleans what inherently lives in a save.
    /// </summary>
    internal static class DNDMSave
    {
        internal static void Register(KitRegistry r)
        {
            r.SaveData(ExposeGame, ResetGame);
            r.MapData(m => { }, DNDMMaps.Forget);
            // saves made before 2.0's save support: read once, never written again, dropped after the load
            r.LegacyComponent(typeof(GameComponent_DNDMConsole));
            r.LegacyComponent(typeof(DNDMExtrasMapComponent));
            r.LegacyComponent(typeof(FloorsPulseComponent));
            r.LegacyComponent(typeof(MapComponent_DNDMThermostats));
        }

        /// <summary>The per-game data of DNDM inside JB Framework's game component: one node per part.</summary>
        static void ExposeGame()
        {
            if (Scribe.EnterNode("console")) { try { ConsoleState.Expose(); } finally { Scribe.ExitNode(); } }
            if (Scribe.EnterNode("genesAway")) { try { GenesAway.Expose(); } finally { Scribe.ExitNode(); } }
        }

        static void ResetGame()
        {
            ConsoleState.Reset();
            GenesAway.Reset();
        }

        // ---------------------------------------------------------------------------------------------------- removal
        static ModContentPack Pack => DNDMMod.K?.Content;
        static bool Ours(Def d) => d != null && Pack != null && d.modContentPack == Pack;

        /// <summary>
        /// The area a def of DNDM belongs to (module id): buildings and floors by their extension; genes, hediffs, thoughts and the
        /// Creator recipe by their defName; null for anything that is not DNDM's.
        /// </summary>
        internal static string AreaOf(Def d)
        {
            if (!Ours(d)) return null;
            var ext = d.GetModExtension<DNDMDefExtension>();
            if (ext != null) return ext.category;
            if (d is GeneDef) return "Genes";
            if (d is RecipeDef) return "Replicator";
            string n = d.defName ?? "";
            if (n.StartsWith("DNDM_Genes_") || n.StartsWith("DNDM_Mechs_")) return "Genes";
            if (n.StartsWith("DNDM_DevishEmanator")) return "Furniture";
            foreach (var m in DNDMRegistry.All)
                if (n.StartsWith("DNDM_" + m.Id + "_")) return m.Id;
            return null;
        }

        /// <summary>The removal step of one area: its things, floors, hediffs, genes (also in genepacks/xenogerms/embryos), thoughts and bills.</summary>
        internal static void RemoveArea(DNDMModule m, List<string> outReport)
        {
            string id = m.Id;
            var report = new List<string>();
            try { RemoveAreaSteps(id, report); }
            finally { outReport.AddRange(Useful(report).Select(l => m.Id + ": " + l)); }
        }

        /// <summary>Report lines worth showing ("0 things removed" lines are left out).</summary>
        static IEnumerable<string> Useful(IEnumerable<string> lines) => lines.Where(l => !string.IsNullOrEmpty(l) && !l.StartsWith("0 "));

        static void RemoveAreaSteps(string id, List<string> report)
        {
            RemoveBotStations(d => AreaOf(d) == id, report);
            KitRemoval.RemoveThings(d => AreaOf(d) == id, report);
            RemovePawns(d => AreaOf(d) == id, report);
            DevilsBots.ForgetDestroyedBots();
            RemoveFloors(d => AreaOf(d) == id, "floors", report);
            KitRemoval.RemoveHediffs(d => AreaOf(d) == id, report);
            if (ModsConfig.BiotechActive)
            {
                KitRemoval.RemoveGenes(d => AreaOf(d) == id, report);
                RemoveFromGeneSets(d => AreaOf(d) == id, report);
            }
            KitRemoval.RemoveThoughts(d => AreaOf(d) == id, report);
            KitRemoval.RemoveBills(d => AreaOf(d) == id, report);
        }

        /// <summary>
        /// "Prepare all": every area's step, then a sweep over everything else of DNDM (any def of the mod) and the old component
        /// classes. After it, a save names no class and no def of DNDM, so it loads without the mod and without a red error.
        /// </summary>
        internal static List<string> PrepareAll()
        {
            var report = new List<string>();
            var k = DNDMMod.K;
            if (k == null || Current.ProgramState != ProgramState.Playing) { report.Add("No game is running."); return report; }
            int flying = InFlight();
            if (flying > 0) report.Add("DNDM_Removal_InFlight".Translate(flying));
            // saves from now on are written as the game without DNDM reads them (DNDMHashLayout); not while a ship still carries ours
            DNDMHashLayout.Prepared = flying == 0;
            foreach (var m in DNDMRegistry.Modules)
            {
                if (!DNDMSettingsSetup.HasSection(m)) continue;
                try { report.AddRange(k.PrepareRemoval(m.SectionId)); }
                catch (Exception e) { report.Add(m.Id + ": " + e.Message); }
            }
            RemoveBotStations(d => Ours(d), report);
            KitRemoval.RemoveThings(d => Ours(d), report);
            RemovePawns(d => Ours(d), report);
            DevilsBots.ForgetDestroyedBots();
            RemoveFloors(d => Ours(d), "DNDM", report);
            KitRemoval.RemoveHediffs(d => Ours(d), report);
            if (ModsConfig.BiotechActive) { KitRemoval.RemoveGenes(d => Ours(d), report); RemoveFromGeneSets(d => Ours(d), report); }
            KitRemoval.RemoveThoughts(d => Ours(d), report);
            KitRemoval.RemoveBills(d => Ours(d), report);
            KitRemoval.RemoveComponents(t => t.Assembly == typeof(DNDMMod).Assembly, report);
            ConsoleState.Instance?.ClearAll(report);
            report = Useful(report).ToList();
            k.Log.Info("Removal", "prepare all: " + string.Join(" | ", report));
            return report;
        }

        /// <summary>Devil's buildings aboard gravships that are in flight right now (they can only be removed once the ship has landed).</summary>
        internal static int InFlight()
        {
            try
            {
                if (!ModsConfig.OdysseyActive || Find.WorldObjects == null) return 0;
                // ships on the world map, and the current one while its landing spot is being chosen (then it is no world object;
                // vanilla force-pauses, but the settings can still be opened); things already placed on a map do not count
                var ships = Find.WorldObjects.AllWorldObjects.OfType<RimWorld.Planet.Gravship>().ToList();
                var current = Current.Game?.Gravship;
                if (current != null && !ships.Contains(current)) ships.Add(current);
                return ships.Sum(g => g.Things.Count(t => t != null && !t.Spawned && Ours(t.def)));
            }
            catch { return 0; }
        }

        /// <summary>
        /// Devil's bot stations (Misc. Robots) before the generic sweep: each takes its bot along. The sweep would otherwise meet a bot
        /// before its station, and the station's own Destroy then destroys the bot a second time (red error, removal run 29.11.2026).
        /// </summary>
        internal static void RemoveBotStations(Func<Def, bool> which, List<string> report)
        {
            int n;
            try { n = DevilsBots.RemoveStationsFirst(which); }
            catch (Exception e) { report.Add("bot stations: " + e.Message); return; }
            if (n > 0) report.Add(n + " Devil's bot stations removed (with their bots)");
        }

        /// <summary>
        /// Pawns of DNDM's own races or pawn kinds (the Devil's Bots, 2.2): destroyed wherever they are (maps, caravans, world)
        /// and taken out of the world pawns at once, so no saved pawn names a def of the mod. KitRemoval.RemoveThings destroys the
        /// spawned ones, but a destroyed pawn is passed to the world pawns and would still be written into the save.
        /// </summary>
        internal static void RemovePawns(Func<Def, bool> which, List<string> report)
        {
            int n = 0;
            try
            {
                foreach (var p in PawnsFinder.All_AliveOrDead.ToList())
                {
                    if (p == null || !(which(p.def) || (p.kindDef != null && which(p.kindDef)))) continue;
                    if (!p.Destroyed)
                    {
                        if (!p.Spawned) p.holdingOwner?.Remove(p);
                        p.Destroy(DestroyMode.Vanish);
                    }
                    if (Find.WorldPawns.Contains(p)) Find.WorldPawns.RemoveAndDiscardPawnViaGC(p);
                    n++;
                }
                // a destroyed pawn may already sit among the dead world pawns without a map (PawnsFinder lists them too, this is the rest)
                foreach (var p in Find.WorldPawns.AllPawnsAliveOrDead.ToList())
                    if (p != null && (which(p.def) || (p.kindDef != null && which(p.kindDef)))) { Find.WorldPawns.RemoveAndDiscardPawnViaGC(p); n++; }
            }
            catch (Exception e) { report.Add("pawns: " + e.Message); return; }
            if (n > 0) report.Add(n + " Devil's pawns removed");
        }

        /// <summary>
        /// Devil's floors go back to what lies under them (top layer) or to soil (a Devil's floor under a vanilla floor), on every map.
        /// </summary>
        internal static void RemoveFloors(Func<TerrainDef, bool> which, string who, List<string> report)
        {
            if (Find.Maps == null) return;
            int n = 0;
            try
            {
                foreach (var map in Find.Maps)
                {
                    var g = map.terrainGrid;
                    foreach (var c in map.AllCells)
                    {
                        var top = g.TopTerrainAt(c);
                        var under = g.UnderTerrainAt(c);
                        bool topOurs = top != null && which(top), underOurs = under != null && which(under);
                        if (!topOurs && !underOurs) continue;
                        if (topOurs)
                        {
                            var keep = under != null && !underOurs ? under : TerrainDefOf.Soil;
                            g.SetTerrain(c, keep);
                        }
                        under = g.UnderTerrainAt(c);
                        if (under != null && which(under)) g.SetUnderTerrain(c, TerrainDefOf.Soil);
                        n++;
                    }
                }
            }
            catch (Exception e) { report.Add(who + ": floors could not all be removed (" + e.Message + ")"); return; }
            if (n > 0) report.Add(who + ": " + n + " Devil's floor tiles removed");
        }

        /// <summary>Devil's genes out of genepacks, xenogerms, embryos and pregnancies (an emptied genepack is deleted).</summary>
        internal static void RemoveFromGeneSets(Func<GeneDef, bool> which, List<string> report)
        {
            int genes = 0, packs = 0;
            try
            {
                void Strip(GeneSet gs)
                {
                    if (gs == null) return;
                    foreach (var g in gs.GenesListForReading.Where(which).ToList()) { gs.Debug_RemoveGene(g); genes++; }
                }
                if (Find.Maps != null)
                    foreach (var map in Find.Maps)
                    {
                        var all = new List<Thing>();
                        ThingOwnerUtility.GetAllThingsRecursively(map, all, false);
                        foreach (var t in all)
                        {
                            if (!(t is GeneSetHolderBase h) || h.GeneSet == null) continue;
                            Strip(h.GeneSet);
                            if (t is Genepack && h.GeneSet.Empty && !t.Destroyed) { t.Destroy(DestroyMode.Vanish); packs++; }
                        }
                    }
                foreach (var p in PawnsFinder.All_AliveOrDead)
                {
                    if (p?.health?.hediffSet == null) continue;
                    foreach (var hd in p.health.hediffSet.hediffs.OfType<HediffWithParents>()) Strip(hd.geneSet);
                }
            }
            catch (Exception e) { report.Add("gene sets: " + e.Message); return; }
            if (genes > 0) report.Add(genes + " Devil's genes taken out of genepacks, xenogerms and embryos (" + packs + " empty genepacks deleted)");
        }
    }
}
