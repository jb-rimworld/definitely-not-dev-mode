using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Shared helpers of the two "faith" areas (Ideology: Devil's Altar family, Royalty: Devil's Notary family).
    /// Range rule for every ranged Devil's building of these areas: a radius per tier from the settings; 0 or less means
    /// "the whole map".
    /// </summary>
    public static class FaithUtil
    {
        public static readonly string[] Roman = { "I", "II", "III" };

        public static int TierOf(Thing t) => t?.def.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
        public static int TierOf(ThingDef d) => d?.GetModExtension<DNDMDefExtension>()?.tier ?? 0;

        /// <summary>Radius of a tier from a 3-element settings array (index 0 = Mk. I). Untiered things use Mk. I.</summary>
        public static float Radius(float[] radii, int tier) => radii[Mathf.Clamp(tier, 1, 3) - 1];

        public static bool InRange(Thing source, IntVec3 cell, float radius)
            => radius <= 0f || cell.InHorDistOf(source.Position, radius);

        public static string RadiusText(float radius)
            => radius <= 0f ? "DNDM_Faith_WholeMap".Translate().Resolve() : "DNDM_Faith_Radius".Translate(radius.ToString("0.#")).Resolve();

        /// <summary>Player buildings of any of these defs on the map (no allocation when there are none).</summary>
        public static IEnumerable<Building> Standing(Map map, ThingDef[] defs)
        {
            if (map == null || defs == null) yield break;
            foreach (var d in defs)
            {
                if (d == null) continue;
                var list = map.listerBuildings.AllBuildingsColonistOfDef(d);
                for (int i = 0; i < list.Count; i++) if (list[i].Spawned) yield return list[i];
            }
        }

        public static bool AnyOnHomeMaps(ThingDef[] defs)
        {
            foreach (var map in Find.Maps)
            {
                if (!map.IsPlayerHome) continue;
                foreach (var _ in Standing(map, defs)) return true;
            }
            return false;
        }

        /// <summary>Humanlike player pawns on the map: free colonists, then slaves (no prisoners, no guests, no quest lodgers).</summary>
        public static IEnumerable<Pawn> PlayerPawns(Map map)
        {
            if (map == null) yield break;
            foreach (var p in map.mapPawns.FreeColonistsSpawned) if (!p.IsQuestLodger()) yield return p;
            foreach (var p in map.mapPawns.SlavesOfColonySpawned) if (!p.IsQuestLodger()) yield return p;
        }

        // ------------------------------------------------------------------ certainty (private field, written directly)
        static AccessTools.FieldRef<Pawn_IdeoTracker, float> certainty;
        static bool certaintyTried;

        /// <summary>Sets certainty to an exact value (0..1). Falls back to the public OffsetCertainty if the field is not there.</summary>
        public static void SetCertainty(Pawn p, float value)
        {
            if (p?.ideo == null || p.DevelopmentalStage.Baby()) return;
            if (!certaintyTried)
            {
                certaintyTried = true;
                try { if (AccessTools.Field(typeof(Pawn_IdeoTracker), "certaintyInt") != null) certainty = AccessTools.FieldRefAccess<Pawn_IdeoTracker, float>("certaintyInt"); }
                catch (Exception e) { DNDMLog.Warn("Ideology: certainty field not found (" + e.Message + ")."); }
            }
            value = Mathf.Clamp01(value);
            if (certainty != null) certainty(p.ideo) = value;
            else p.ideo.OffsetCertainty(value - p.ideo.Certainty);
        }

        // ------------------------------------------------------------------ texts from Keyed (numbers from the settings)
        static AccessTools.FieldRef<ThingDef, string> descCache;
        static bool descCacheTried;

        static void ClearTextCaches(ThingDef d)
        {
            if (d == null) return;
            d.ClearCachedData();
            if (!descCacheTried)
            {
                descCacheTried = true;
                try { if (AccessTools.Field(typeof(ThingDef), "descriptionDetailedCached") != null) descCache = AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached"); }
                catch (Exception e) { DNDMLog.Warn("Faith: description cache not found (" + e.Message + ")."); }
            }
            if (descCache != null) descCache(d) = null;
        }

        /// <summary>Label (Keyed + " Mk. X") and description of a def, also on its blueprint and frame.</summary>
        public static void SetText(ThingDef d, string labelKey, int tier, string desc)
        {
            if (d == null) return;
            string mk = tier >= 1 && tier <= 3 ? " Mk. " + Roman[tier - 1] : "";
            if (labelKey.CanTranslate()) d.label = labelKey.Translate().Resolve() + mk;
            d.description = desc;
            if (d.blueprintDef != null) d.blueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.installBlueprintDef != null) d.installBlueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.frameDef != null) d.frameDef.label = d.label + "FrameLabelExtra".Translate();
            ClearTextCaches(d); ClearTextCaches(d.blueprintDef); ClearTextCaches(d.installBlueprintDef); ClearTextCaches(d.frameDef);
        }

        public static string Pct(float f) => (f * 100f).ToString("0.#") + " %";

        // ------------------------------------------------------------------ neural heat (private field, written directly)
        static AccessTools.FieldRef<Pawn_PsychicEntropyTracker, float> entropy;
        static bool entropyTried;

        /// <summary>
        /// Lowers neural heat by <paramref name="amount"/> without TryAddEntropy: a negative TryAddEntropy would tell every hediff
        /// "entropy gained" with a negative value (vanilla never does that; the psychic link hediff would pass it on and spawn a mote).
        /// Falls back to TryAddEntropy when the field is missing.
        /// </summary>
        public static void CoolNeuralHeat(Pawn_PsychicEntropyTracker pe, float amount, Thing source)
        {
            if (pe == null || amount <= 0f || pe.EntropyValue <= 0f) return;
            if (!entropyTried)
            {
                entropyTried = true;
                try { if (AccessTools.Field(typeof(Pawn_PsychicEntropyTracker), "currentEntropy") != null) entropy = AccessTools.FieldRefAccess<Pawn_PsychicEntropyTracker, float>("currentEntropy"); }
                catch (Exception e) { DNDMLog.Warn("Royalty: neural heat field not found (" + e.Message + ")."); }
            }
            if (entropy != null) entropy(pe) = Mathf.Max(0f, pe.EntropyValue - amount);
            else pe.TryAddEntropy(-amount, source, scale: false);
        }

        /// <summary>A Command_Action with the building's own icon.</summary>
        public static Command_Action Cmd(Thing parent, string key, Action act, int count = -1)
        {
            var c = new Command_Action
            {
                defaultLabel = count >= 0 ? (key + "_Label").Translate(count).Resolve() : (key + "_Label").Translate().Resolve(),
                defaultDesc = (key + "_Desc").Translate().Resolve(),
                icon = parent.def.uiIcon,
                action = act
            };
            return DNDMAreas.Gate(c, parent);
        }
    }
}
