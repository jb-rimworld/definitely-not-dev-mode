using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Short hashes of other mods' and the game's defs, independent of whether DNDM is installed.
    ///
    /// The map grids of a save store things and floors by short hash, not by name: the terrain grid every floor, the compressed thing
    /// grid every natural rock, ore vein and chunk. Vanilla gives the short hashes in defName order with "next free number" on a clash,
    /// so a def of DNDM that sorts first can push a game def to the next number: DNDM_Light_FloodLight takes MineableGold's number and
    /// gold veins are saved one higher. Without DNDM the same number means nothing (red "Map compressor decompression error", veins
    /// gone: seen in the prepared removal run p3b_remp2 on a landing map with gold); a colony that never had DNDM read with DNDM turns
    /// its gold into the flood light's number (a warning naming our def, veins gone).
    ///
    /// Each save says in its header which mods wrote it. Reading a save that names DNDM uses the game's own numbers (every save of
    /// 1.x and 2.0 was written that way). Reading a save that does not name DNDM (a colony started without it) uses the numbers the
    /// game would have given without DNDM; DNDM's own defs then take free numbers after them. A save made after "Prepare for removal"
    /// (while no Devil's building or floor is on a map) is written with those numbers and does not name DNDM in its header, so the game
    /// without DNDM reads it exactly. Only ThingDef and TerrainDef are touched (the two def types the map grids store by number).
    /// </summary>
    public static class DNDMHashLayout
    {
        static Game preparedGame;
        /// <summary>"Prepare for removal" ran in the running game and found nothing in flight (another game loaded or started: false).</summary>
        public static bool Prepared
        {
            get => preparedGame != null && preparedGame == Current.Game;
            set => preparedGame = value ? Current.Game : null;
        }
        /// <summary>The numbers in use now: false = the game's own, true = as without DNDM.</summary>
        public static bool Without { get; private set; }
        /// <summary>Game and other mods' defs whose number differs between the two layouts (computed once; for the inspect/tests).</summary>
        public static readonly List<string> Moved = new List<string>();

        static Dictionary<Def, ushort> normal, without;

        static bool Ours(Def d) => d != null && DNDMMod.K?.Content != null && d.modContentPack == DNDMMod.K.Content;

        static void Ensure()
        {
            if (normal != null) return;
            normal = new Dictionary<Def, ushort>();
            without = new Dictionary<Def, ushort>();
            Compute(DefDatabase<ThingDef>.AllDefsListForReading.Cast<Def>().ToList());
            Compute(DefDatabase<TerrainDef>.AllDefsListForReading.Cast<Def>().ToList());
        }

        /// <summary>The game's algorithm (ShortHashGiver.GiveShortHash), first over every def but ours, then over ours.</summary>
        static void Compute(List<Def> all)
        {
            foreach (var d in all) normal[d] = d.shortHash;
            var others = all.Where(d => !Ours(d)).ToList();
            var ours = all.Where(Ours).ToList();
            others.SortBy(d => d.defName);
            ours.SortBy(d => d.defName);
            var taken = new HashSet<ushort>();
            foreach (var d in others.Concat(ours))
            {
                ushort n = (ushort)(GenText.StableStringHash(d.defName) % 65535);
                int guard = 0;
                while ((n == 0 || taken.Contains(n)) && guard++ < 70000) n++;
                taken.Add(n);
                without[d] = n;
                if (!Ours(d) && n != d.shortHash) Moved.Add(d.defName + " " + d.shortHash + "→" + n);
            }
        }

        /// <summary>Puts the chosen numbers in place (and the game's lookup by number). Cheap when nothing changes.</summary>
        public static void Use(bool withoutDndm)
        {
            Ensure();
            if (Without == withoutDndm) return;
            var map = withoutDndm ? without : normal;
            foreach (var kv in map) kv.Key.shortHash = kv.Value;
            Rebuild<ThingDef>();
            Rebuild<TerrainDef>();
            Without = withoutDndm;
            DNDMMod.K?.Log.Info("Saves", "short hashes " + (withoutDndm ? "as without DNDM" : "of the game") + " (" + Moved.Count + " defs of the game or other mods differ)");
        }

        static void Rebuild<T>() where T : Def
        {
            if (AccessTools.Field(typeof(DefDatabase<T>), "defsByShortHash")?.GetValue(null) is Dictionary<ushort, T> dict) dict.Clear();
            DefDatabase<T>.InitializeShortHashDictionary();
        }

        /// <summary>
        /// Whether a save made now should be written as without DNDM: "Prepare for removal" ran in this game and no Devil's building or
        /// floor stands on any map (an area switched on again and used: the game's own numbers and a header naming DNDM, as always).
        /// </summary>
        public static bool WriteWithout()
        {
            if (!Prepared || Current.ProgramState != ProgramState.Playing || DNDMMod.K == null) return false;
            var things = DefDatabase<ThingDef>.AllDefsListForReading.Where(Ours).ToList();
            var floors = DefDatabase<TerrainDef>.AllDefsListForReading.Where(Ours).ToList();
            foreach (var map in Find.Maps)
            {
                foreach (var d in things) if (map.listerThings.ThingsOfDef(d).Count > 0) return false;
                if (floors.Count == 0) continue;
                var grid = map.terrainGrid;
                foreach (var c in map.AllCells) if (Ours(grid.TopTerrainAt(c)) || Ours(grid.UnderTerrainAt(c))) return false;
            }
            return true;
        }

        internal static bool SameMod(string id)
        {
            string ours = DNDMMod.K?.Content?.PackageId;
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(ours)) return false;
            // without case, Steam's "_steam" and the ".slotN" of a test run's copy (jbmod renames the packageId per slot)
            static string Plain(string s)
            {
                s = s.ToLowerInvariant();
                if (s.EndsWith("_steam", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 6);
                return System.Text.RegularExpressions.Regex.Replace(s, @"\.slot\d+$", "");
            }
            return Plain(id) == Plain(ours);
        }
    }

    /// <summary>Reading a game: the numbers of the mod set that wrote it (see <see cref="DNDMHashLayout"/>).</summary>
    [HarmonyPatch(typeof(ScribeMetaHeaderUtility), nameof(ScribeMetaHeaderUtility.LoadGameDataHeader))]
    public static class Patch_DNDMHashLayoutOnLoad
    {
        static void Postfix(ScribeMetaHeaderUtility.ScribeHeaderMode mode)
        {
            if (mode != ScribeMetaHeaderUtility.ScribeHeaderMode.Map) return;
            try
            {
                var ids = ScribeMetaHeaderUtility.loadedModIdsList;
                bool named = ids == null || ids.Any(DNDMHashLayout.SameMod);   // no list (very old save): the game's own numbers
                DNDMHashLayout.Use(!named);
            }
            catch (Exception e) { DNDMMod.K?.Log.Warn("Saves", "could not choose the short hashes for this save: " + e.Message); }
        }
    }

    /// <summary>Writing a game: the game's numbers, or after "Prepare for removal" the numbers without DNDM and a header without it.</summary>
    [HarmonyPatch(typeof(ScribeMetaHeaderUtility), nameof(ScribeMetaHeaderUtility.WriteMetaHeader))]
    public static class Patch_DNDMHashLayoutOnSave
    {
        static bool Prefix()
        {
            bool w;
            try { w = DNDMHashLayout.WriteWithout(); DNDMHashLayout.Use(w); }
            catch (Exception e) { DNDMMod.K?.Log.Warn("Saves", "could not choose the short hashes for this save: " + e.Message); return true; }
            if (!w) return true;
            // the game's own header (ScribeMetaHeaderUtility.WriteMetaHeader), every running mod but this one
            if (!Scribe.EnterNode("meta")) return false;
            try
            {
                string value = RimWorld.VersionControl.CurrentVersionStringWithRev;
                Scribe_Values.Look(ref value, "gameVersion");
                var mods = LoadedModManager.RunningMods.Where(m => !DNDMHashLayout.SameMod(m.PackageId)).ToList();
                var ids = mods.Select(m => m.PackageId).ToList();
                Scribe_Collections.Look(ref ids, "modIds", LookMode.Undefined);
                var steam = mods.Select(m => m.SteamAppId).ToList();
                Scribe_Collections.Look(ref steam, "modSteamIds", LookMode.Undefined);
                var names = mods.Select(m => m.Name).ToList();
                Scribe_Collections.Look(ref names, "modNames", LookMode.Undefined);
            }
            finally { Scribe.ExitNode(); }
            return false;
        }
    }
}
