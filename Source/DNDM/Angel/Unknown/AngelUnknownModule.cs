using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's unknown (Anomaly): more horrors, weaker containment. Two families, each Mk. I-III:
    /// Void Lure (calls one Anomaly threat every few days, within what the monolith allows) and Containment Breach
    /// (holding platforms on the map hold less, held entities try to escape more often). Defs in Areas/AngelUnknown.
    /// </summary>
    public sealed class AngelUnknownModule : DNDMAngelModule
    {
        public static AngelUnknownModule Instance;
        public AngelUnknownModule() { Instance = this; }
        public override string Id => "AngelUnknown";
        public override int Order => 2140;
        public override bool Available => ModsConfig.AnomalyActive;

        public static readonly string[] Families = { "VoidLure", "Breach" };
        public const string Prefix = "DNDM_AngelUnknown_";

        // ---------------- settings (tools/settings/parts/angelunknown.py) ----------------
        public bool[] on = { true, true };
        /// <summary>Void Lure: days between two calls, Mk. I / II / III.</summary>
        public float[] lureDays = { 6f, 3f, 1f };
        /// <summary>Off (default): only Anomaly threats the monolith level allows (vanilla's own gate). On: any of them.</summary>
        public bool lureIgnoreMonolith = false;
        /// <summary>Containment Breach: factor on the containment strength of every holding platform on the map.</summary>
        public float[] breachStrength = { 0.7f, 0.5f, 0.25f };
        /// <summary>Containment Breach: escape attempts this many times more often.</summary>
        public float[] breachEscape = { 2f, 4f, 8f };

        public static string FamilyOf(Def d)
        {
            string n = d?.defName;
            if (n == null || !n.StartsWith(Prefix, StringComparison.Ordinal)) return null;
            n = n.Substring(Prefix.Length);
            int mk = n.IndexOf("_Mk", StringComparison.Ordinal);
            return mk < 0 ? n : n.Substring(0, mk);
        }

        public override string SubAreaOf(Def d) => d is ThingDef ? FamilyOf(d) : null;

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(Families, sub);
            return i < 0 || on[i];
        }

        public static int TierOn(Map map, string family) => AngelDlcbTiers.Tier(map, "AngelUnknown", family);

        static int Idx(int tier) => Mathf.Clamp(tier, 1, 3) - 1;
        public float LureDays(int tier) => Mathf.Clamp(lureDays[Idx(tier)], 0.01f, 365f);
        public int LureTicks(int tier) => Mathf.Max(250, Mathf.RoundToInt(LureDays(tier) * 60000f));
        public float BreachStrength(int tier) => Mathf.Clamp(breachStrength[Idx(tier)], 0f, 1f);
        public float BreachEscape(int tier) => Mathf.Clamp(breachEscape[Idx(tier)], 1f, 1000f);

        public override void OnDefsLoaded()
        {
            Instance = this;
            foreach (var f in Families)
                if (AngelDlcbTiers.Defs(Id, f).Any(x => x == null)) DNDMLog.Warn("AngelUnknown: a tier of " + f + " is missing.");
            AngelUnknownBreach.Install();
        }

        public override void Apply()
        {
            Instance = this;
            for (int i = 0; i < 3; i++)
            {
                lureDays[i] = Mathf.Clamp(lureDays[i], 0.01f, 365f);
                breachStrength[i] = Mathf.Clamp(breachStrength[i], 0f, 1f);
                breachEscape[i] = Mathf.Clamp(breachEscape[i], 1f, 1000f);
            }
            AngelDlcbTiers.Clear();
            StatDefOf.ContainmentStrength?.Worker?.TryClearCache();
        }
    }
}
