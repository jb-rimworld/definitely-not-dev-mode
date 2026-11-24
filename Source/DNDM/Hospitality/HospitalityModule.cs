using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's Hospitality": four buildings for Hearth &amp; Harbor players (Concierge Mk. I-III, ATM Mk. I-III, Croupier, Critic).
    /// The module exists only when H&amp;H is active (<see cref="Available"/>); the defs carry MayRequire as well. H&amp;H is reached through
    /// <see cref="HHBridge"/> only: no compile-time reference.
    /// </summary>
    public sealed class HospitalityModule : DNDMModule
    {
        public static HospitalityModule Instance;
        public enum Fam { Concierge = 0, Atm = 1, Croupier = 2, Critic = 3 }
        static readonly string[] FamName = { "Concierge", "Atm", "Croupier", "Critic" };
        static readonly string[] Roman = { "I", "II", "III" };

        public override string Id => "Hospitality";
        public override int Order => 950;
        public override bool Available => HHBridge.Active;

        // ---------------- settings ----------------
        public bool[] on = { true, true, true, true };
        public float guestsBase = 1f;        // guests a day at factor x1 (Mk. I = x3 by default ...)
        public float guestsCap = 30f;        // hard cap per day and Concierge (every guest is a real pawn)
        public float atmBase = 100f;         // silver a day at x1
        public float croupierLoseFactor = 3f; // "house always loses": every round pays at least this many stakes

        readonly ThingDef[,] defs = new ThingDef[4, 3];

        public HospitalityModule() { Instance = this; }

        static float T(int tier) => DNDMMod.Settings != null ? DNDMMod.Settings.Tier(tier) : (tier == 1 ? 3f : tier == 2 ? 10f : 100f);

        public int GuestsPerDay(int tier) => Mathf.Clamp(Mathf.RoundToInt(guestsBase * T(tier)), 1, Mathf.Max(1, Mathf.RoundToInt(guestsCap)));
        public double AtmSilverPerDay(int tier) => Math.Max(1.0, Math.Round(atmBase * T(tier)));

        public static string DefNameOf(Fam f, int tier) => f == Fam.Concierge || f == Fam.Atm ? "DNDM_Hospitality_" + FamName[(int)f] + "_Mk" + Roman[tier - 1] : "DNDM_Hospitality_" + FamName[(int)f];

        // ---------------- what the patches ask ----------------
        static ThingDef croupierDef, criticDef;

        /// <summary>Mode of the Devil's Croupier on this map (Loses beats Wins when there are several); Off when there is none or the item is switched off.</summary>
        public static CroupierMode CroupierModeOn(Map map)
        {
            var m = Instance;
            if (m == null || !m.enabled || !m.on[(int)Fam.Croupier] || map == null) return CroupierMode.Off;
            if (croupierDef == null) croupierDef = m.defs[(int)Fam.Croupier, 0];
            if (croupierDef == null) return CroupierMode.Off;
            var best = CroupierMode.Off;
            foreach (var b in map.listerBuildings.AllBuildingsColonistOfDef(croupierDef))
            {
                var c = b.GetComp<CompDevilsCroupier>(); if (c == null) continue;
                if (c.mode == CroupierMode.HouseLoses) return c.mode;
                if (c.mode == CroupierMode.HouseWins) best = c.mode;
            }
            return best;
        }

        /// <summary>A Devil's Critic stands on any of the player's home maps.</summary>
        public static bool CriticStands()
        {
            var m = Instance;
            if (m == null || !m.enabled || !m.on[(int)Fam.Critic]) return false;
            if (criticDef == null) criticDef = m.defs[(int)Fam.Critic, 0];
            if (criticDef == null) return false;
            foreach (var map in Find.Maps) if (map.IsPlayerHome && map.listerBuildings.ColonistsHaveBuilding(criticDef)) return true;
            return false;
        }

        // ---------------- save ----------------
        public override void ExposeData()
        {
            for (int i = 0; i < 4; i++) Scribe_Values.Look(ref on[i], "Hospitality_on_" + FamName[i], true);
            Scribe_Values.Look(ref guestsBase, "Hospitality_guestsBase", 1f);
            Scribe_Values.Look(ref guestsCap, "Hospitality_guestsCap", 30f);
            Scribe_Values.Look(ref atmBase, "Hospitality_atmBase", 100f);
            Scribe_Values.Look(ref croupierLoseFactor, "Hospitality_croupierLoseFactor", 3f);
        }

        // ---------------- settings UI ----------------
        public override void DrawSettings(Listing_Standard l)
        {
            l.Label("DNDM_Hospitality_Intro".Translate());
            l.GapLine();
            Check(l, "DNDM_Hospitality_On_Concierge", ref on[(int)Fam.Concierge]);
            if (on[(int)Fam.Concierge])
            {
                Slider(l, "DNDM_Hospitality_GuestsBase", ref guestsBase, 1f, 10f, "0"); guestsBase = Mathf.Round(guestsBase);
                Slider(l, "DNDM_Hospitality_GuestsCap", ref guestsCap, 1f, 100f, "0"); guestsCap = Mathf.Round(guestsCap);
                l.Label("DNDM_Hospitality_GuestsPreview".Translate(GuestsPerDay(1), GuestsPerDay(2), GuestsPerDay(3)));
            }
            l.GapLine();
            Check(l, "DNDM_Hospitality_On_Atm", ref on[(int)Fam.Atm]);
            if (on[(int)Fam.Atm])
            {
                Slider(l, "DNDM_Hospitality_AtmBase", ref atmBase, 10f, 1000f, "0"); atmBase = Mathf.Round(atmBase / 10f) * 10f;
                l.Label("DNDM_Hospitality_AtmPreview".Translate(AtmSilverPerDay(1).ToString("0"), AtmSilverPerDay(2).ToString("0"), AtmSilverPerDay(3).ToString("0")));
            }
            l.GapLine();
            Check(l, "DNDM_Hospitality_On_Croupier", ref on[(int)Fam.Croupier]);
            if (on[(int)Fam.Croupier])
            {
                Slider(l, "DNDM_Hospitality_LoseFactor", ref croupierLoseFactor, 1f, 20f, "0.#");
                l.Label("DNDM_Hospitality_CroupierNote".Translate());
            }
            l.GapLine();
            Check(l, "DNDM_Hospitality_On_Critic", ref on[(int)Fam.Critic]);
        }

        // ---------------- defs ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int f = 0; f < 4; f++)
                for (int t = 1; t <= (f < 2 ? 3 : 1); t++)
                {
                    string n = DefNameOf((Fam)f, t);
                    var d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                    if (d == null) DNDMLog.Warn("Hospitality: def " + n + " not found.");
                    defs[f, t - 1] = d;
                }
            HHBridge.ApplyPatches(DNDMMod.Harmony);
        }

        public override void Apply()
        {
            Instance = this;
            if (defs[0, 0] == null && defs[3, 0] == null) OnDefsLoaded();
            guestsBase = Mathf.Clamp(guestsBase, 1f, 10f); guestsCap = Mathf.Clamp(guestsCap, 1f, 100f);
            atmBase = Mathf.Clamp(atmBase, 10f, 1000f); croupierLoseFactor = Mathf.Clamp(croupierLoseFactor, 1f, 20f);
            for (int t = 1; t <= 3; t++)
            {
                string mk = " Mk. " + Roman[t - 1];
                SetText(defs[0, t - 1], "DNDM_Hospitality_Label_Concierge", mk, "DNDM_Hospitality_Desc_Concierge".Translate(GuestsPerDay(t)).Resolve());
                SetText(defs[1, t - 1], "DNDM_Hospitality_Label_Atm", mk, "DNDM_Hospitality_Desc_Atm".Translate(AtmSilverPerDay(t).ToString("0")).Resolve());
            }
            SetText(defs[2, 0], "DNDM_Hospitality_Label_Croupier", "", "DNDM_Hospitality_Desc_Croupier".Translate(croupierLoseFactor.ToString("0.#")).Resolve());
            SetText(defs[3, 0], "DNDM_Hospitality_Label_Critic", "", "DNDM_Hospitality_Desc_Critic".Translate().Resolve());
        }

        // Areas: read by DNDMAreas / PlaceWorker_DNDMGate (B2: no category rebuild).
        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
                for (int f = 0; f < 4; f++)
                    for (int t = 0; t < 3; t++)
                        if (ReferenceEquals(defs[f, t], td)) return FamName[f];
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(FamName, sub);
            return i < 0 || on[i];
        }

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
                catch (Exception e) { DNDMLog.Warn("Hospitality: description cache not found (" + e.Message + ")."); }
            }
            if (descCache != null) descCache(d) = null;
        }

        static void SetText(ThingDef d, string labelKey, string mk, string desc)
        {
            if (d == null) return;
            if (labelKey.CanTranslate()) d.label = labelKey.Translate().Resolve() + mk;
            d.description = desc;
            if (d.blueprintDef != null) d.blueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.installBlueprintDef != null) d.installBlueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.frameDef != null) d.frameDef.label = d.label + "FrameLabelExtra".Translate();
            ClearTextCaches(d); ClearTextCaches(d.blueprintDef); ClearTextCaches(d.installBlueprintDef); ClearTextCaches(d.frameDef);
        }
    }
}
