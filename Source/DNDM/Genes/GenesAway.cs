using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Cheat genes never work for anyone but the player (PLAN G13d): when a pawn leaves the player's faction (kidnapped colonists
    /// that turn up in a raid, released or banished pawns, a faction change by the Console), its Devil's genes and the Devil's
    /// stomach/band hediffs are taken away and remembered; when the pawn joins the player again it gets them back. Saved per game
    /// through JB Framework. Setting <see cref="GenesModule.npcGenes"/> (default off) allows NPCs to keep them.
    /// </summary>
    public static class GenesAway
    {
        sealed class Entry : IExposable
        {
            public int pawnId;
            public List<string> endo = new List<string>(), xeno = new List<string>();

            public void ExposeData()
            {
                Scribe_Values.Look(ref pawnId, "pawnId", 0);
                Scribe_Collections.Look(ref endo, "endo", LookMode.Value);
                Scribe_Collections.Look(ref xeno, "xeno", LookMode.Value);
                if (Scribe.mode == LoadSaveMode.PostLoadInit) { if (endo == null) endo = new List<string>(); if (xeno == null) xeno = new List<string>(); }
            }
        }

        static List<Entry> away = new List<Entry>();

        /// <summary>Pawns whose Devil's genes wait for their return (tests and diagnosis).</summary>
        public static int Count => away.Count;
        public static bool Holds(Pawn p) => p != null && away.Any(e => e.pawnId == p.thingIDNumber);

        public static void Reset() => away = new List<Entry>();

        public static void Expose()
        {
            Scribe_Collections.Look(ref away, "pawns", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { if (away == null) away = new List<Entry>(); away.RemoveAll(e => e == null); }
        }

        static bool Active => ModsConfig.BiotechActive && GenesModule.Instance != null && !GenesModule.Instance.npcGenes;

        /// <summary>The pawn left the player: Devil's genes off (remembered), Devil's stomach and band gone.</summary>
        public static int Strip(Pawn p)
        {
            if (p?.genes == null || !Active) return 0;
            var e = new Entry { pawnId = p.thingIDNumber };
            foreach (var g in p.genes.GenesListForReading.Where(g => GenesModule.IsDevilsGene(g.def)).ToList())
            {
                (p.genes.Xenogenes.Contains(g) ? e.xeno : e.endo).Add(g.def.defName);
                p.genes.RemoveGene(g);
            }
            var m = GenesModule.Instance;
            foreach (var h in p.health.hediffSet.hediffs.Where(h => h.def == m.bandHediff || h.def == m.hungerHediff).ToList()) p.health.RemoveHediff(h);
            int n = e.endo.Count + e.xeno.Count;
            if (n > 0) { away.RemoveAll(x => x.pawnId == e.pawnId); away.Add(e); DNDMLog.Msg("genes: " + p.LabelShort + " left the colony, " + n + " Devil's genes kept back"); }
            return n;
        }

        /// <summary>The pawn joined the player again: its Devil's genes come back.</summary>
        public static int Restore(Pawn p)
        {
            if (p?.genes == null || !ModsConfig.BiotechActive) return 0;
            var e = away.FirstOrDefault(x => x.pawnId == p.thingIDNumber);
            if (e == null) return 0;
            away.Remove(e);
            int n = 0;
            foreach (var (names, xeno) in new[] { (e.endo, false), (e.xeno, true) })
                foreach (var name in names)
                {
                    var def = DefDatabase<GeneDef>.GetNamedSilentFail(name);
                    if (def == null || p.genes.HasActiveGene(def) || p.genes.GenesListForReading.Any(g => g.def == def)) continue;
                    p.genes.AddGene(def, xeno);
                    n++;
                }
            if (n > 0) DNDMLog.Msg("genes: " + p.LabelShort + " is back, " + n + " Devil's genes returned");
            return n;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction))]
    static class Patch_DNDMGenes_LeaveFaction
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Prefix(Pawn __instance, out bool __state) => __state = __instance?.Faction != null && __instance.Faction.IsPlayer;

        static void Postfix(Pawn __instance, bool __state)
        {
            try
            {
                if (__instance == null || __instance.Dead) return;
                bool now = __instance.Faction != null && __instance.Faction.IsPlayer;
                if (__state && !now) GenesAway.Strip(__instance);
                else if (!__state && now) GenesAway.Restore(__instance);
            }
            catch (Exception e) { DNDMMod.K?.Fail("genes", "LeaveFaction", e); }
        }
    }
}
