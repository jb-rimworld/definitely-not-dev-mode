using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's crown (Royalty): stricter nobles, psychic static. Two families, three tiers each, both work on the whole map
    /// (the strongest one counts, see <see cref="AngelFamilyTier"/>):
    ///  - Etiquette Board: royal throne room and bedroom impressiveness needs x1.5 / 2 / 3 (postfix on RoomRequirement_Impressiveness),
    ///    title mood penalties x Angel's factor (capped per thought; <see cref="AngelMoodRules"/>), permit cooldowns x2 / 3 / 5
    ///    (transpiler on every vanilla reader of RoyalTitlePermitDef.CooldownTicks).
    ///  - Psychic Static: psyfocus of the colonists falls x2 / 3 / 5 as fast (postfix on the psychic entropy tick), neural heat
    ///    recovers x0.5 / 0.3 / 0.1 (stat rule on PsychicEntropyRecoveryRate).
    /// Defs live in Areas/AngelCrown (only with Royalty).
    /// </summary>
    public sealed class AngelCrownModule : DNDMAngelModule
    {
        public static AngelCrownModule Instance;
        public AngelCrownModule() { Instance = this; }
        public override string Id => "AngelCrown";
        public override int Order => 2110;
        public override bool Available => ModsConfig.RoyaltyActive;

        public static readonly string[] FamName = { "Etiquette", "Static" };

        // ---------------- settings (tools/settings/parts/angelcrown.py) ----------------
        public bool[] on = { true, true };
        /// <summary>Etiquette: royal room impressiveness needs x this (Mk. I..III).</summary>
        public float[] roomFactor = { 1.5f, 2f, 3f };
        /// <summary>Etiquette: title mood penalties x (Angel's factor x this).</summary>
        public float moodScale = 1f;
        /// <summary>Etiquette: no single title thought costs more than this (mood points); thoughts already worse stay as they are.</summary>
        public float moodCap = 30f;
        /// <summary>Etiquette: permit cooldowns x this.</summary>
        public float[] permitFactor = { 2f, 3f, 5f };
        /// <summary>Static: psyfocus falls x this as fast.</summary>
        public float[] psyfocusFactor = { 2f, 3f, 5f };
        /// <summary>Static: neural heat recovery x this.</summary>
        public float[] heatRecovery = { 0.5f, 0.3f, 0.1f };

        public readonly AngelFamilyTier Etiquette = new AngelFamilyTier("AngelCrown", "Etiquette");
        public readonly AngelFamilyTier Static = new AngelFamilyTier("AngelCrown", "Static");

        /// <summary>Royal title requirements (throne room and bedroom of every title of every faction), the only ones Etiquette touches.</summary>
        readonly HashSet<RoomRequirement> royalReqs = new HashSet<RoomRequirement>();
        readonly HashSet<ThoughtDef> titleThoughts = new HashSet<ThoughtDef>();

        static readonly string[] TitleThoughtNames =
        {
            "TitleApparelRequirementNotMet", "TitleApparelMinQualityNotMet", "TitleThroneroomRequirementsNotMet", "TitleBedroomRequirementsNotMet",
            "TitleNoThroneRoom", "TitleNoPersonalBedroom", "AteFoodInappropriateForTitle", "DecreeUnmet", "DecreeFailed", "LostTitle",
        };

        public bool Live(int fam) => DNDMAreas.Works("AngelCrown/" + FamName[fam]);
        public int EtiquetteOn(Map map) => Etiquette.On(map);
        public bool EtiquetteAnywhere() => Etiquette.Anywhere() > 0;
        public int StaticOn(Map map) => Static.On(map);

        public float RoomFactor(int t) => Mathf.Max(1f, roomFactor[Mathf.Clamp(t, 1, 3) - 1]);
        public float MoodFactor(int t) => Mathf.Max(1f, DNDMAngel.Tier(t) * moodScale);
        public float PermitFactor(int t) => Mathf.Max(1f, permitFactor[Mathf.Clamp(t, 1, 3) - 1]);
        public float PsyfocusFactor(int t) => Mathf.Max(1f, psyfocusFactor[Mathf.Clamp(t, 1, 3) - 1]);
        public float HeatRecovery(int t) => Mathf.Clamp(heatRecovery[Mathf.Clamp(t, 1, 3) - 1], 0f, 1f);

        public bool IsRoyalRequirement(RoomRequirement r) => r != null && royalReqs.Contains(r);
        public bool IsTitleThought(ThoughtDef d) => d != null && titleThoughts.Contains(d);
        public IEnumerable<RoomRequirement> RoyalRequirements => royalReqs;

        /// <summary>Colonists and slaves of the player (no prisoners, no guests).</summary>
        public static bool Colonist(Pawn p) => p != null && p.Faction == Faction.OfPlayer && p.RaceProps != null && p.RaceProps.Humanlike && !p.IsPrisoner && !p.Dead;

        /// <summary>The permit cooldown every vanilla reader sees (transpiled call site): base ticks x the Etiquette factor of the home maps.</summary>
        public static int PermitCooldownTicks(RoyalTitlePermitDef def)
        {
            if (def == null) return 0;
            int ticks = def.CooldownTicks;
            var m = Instance;
            if (m == null || ticks <= 0) return ticks;
            int t = m.Etiquette.OnHomeMaps();
            if (t <= 0) return ticks;
            return (int)Math.Min(int.MaxValue / 2, (long)Math.Round(ticks * (double)m.PermitFactor(t)));
        }

        // ---------------- defs ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            Etiquette.Reset(); Static.Reset();
            royalReqs.Clear();
            foreach (var rt in DefDatabase<RoyalTitleDef>.AllDefsListForReading)
            {
                if (rt.throneRoomRequirements != null) foreach (var r in rt.throneRoomRequirements) if (r != null) royalReqs.Add(r);
                if (rt.bedroomRequirements != null) foreach (var r in rt.bedroomRequirements) if (r != null) royalReqs.Add(r);
            }
            titleThoughts.Clear();
            foreach (var n in TitleThoughtNames) { var d = DefDatabase<ThoughtDef>.GetNamedSilentFail(n); if (d != null) titleThoughts.Add(d); }
            foreach (var d in DefDatabase<ThoughtDef>.AllDefsListForReading)   // mods' title thoughts too (by worker / thought class)
            {
                string w = d.workerClass?.Name ?? "", c = d.thoughtClass?.Name ?? "";
                if (w.Contains("RoyalTitle") || w.Contains("Throneroom") || w.Contains("ThroneRoom") || c.Contains("RoyalTitle") || c.Contains("Decree"))
                    if (d.stages != null && d.stages.Any(s => s != null && s.baseMoodEffect < 0f)) titleThoughts.Add(d);
            }
            var stat = StatDefOf.PsychicEntropyRecoveryRate;
            DNDMStatRules.Add(stat, "AngelCrown.Static", StaticRule, () => "DNDM_AngelCrown_StatStatic".Translate().Resolve());
        }

        static bool StaticRule(StatRequest req, out float factor, out float offset)
        {
            factor = 1f; offset = 0f;
            var m = Instance;
            if (m == null || !(req.Thing is Pawn p) || !Colonist(p)) return false;
            int t = m.Static.On(p.MapHeld);
            if (t <= 0) return false;
            factor = m.HeatRecovery(t);
            return factor < 0.9999f;
        }

        public override void Apply()
        {
            Instance = this;
            for (int i = 0; i < 3; i++)
            {
                roomFactor[i] = Mathf.Clamp(roomFactor[i], 1f, 20f);
                permitFactor[i] = Mathf.Clamp(permitFactor[i], 1f, 100f);
                psyfocusFactor[i] = Mathf.Clamp(psyfocusFactor[i], 1f, 100f);
                heatRecovery[i] = Mathf.Clamp(heatRecovery[i], 0f, 1f);
            }
            moodScale = Mathf.Clamp(moodScale, 0f, 10f);
            moodCap = Mathf.Clamp(moodCap, 0f, 100f);
            AngelFamilyTier.ResetAll();
            var et = Etiquette.Defs; var st = Static.Defs;
            for (int t = 1; t <= 3; t++)
            {
                FaithUtil.SetText(et[t - 1], "DNDM_AngelCrown_Label_Etiquette", t, "DNDM_AngelCrown_Desc_Etiquette".Translate(
                    X(RoomFactor(t)), X(MoodFactor(t)), moodCap.ToString("0"), X(PermitFactor(t))).Resolve());
                FaithUtil.SetText(st[t - 1], "DNDM_AngelCrown_Label_Static", t, "DNDM_AngelCrown_Desc_Static".Translate(
                    X(PsyfocusFactor(t)), FaithUtil.Pct(HeatRecovery(t))).Resolve());
            }
            StatDefOf.PsychicEntropyRecoveryRate?.Worker?.TryClearCache();
        }

        static string X(float f) => DNDMText.Dec(f, "0.##");

        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
            {
                if (Etiquette.Owns(td)) return FamName[0];
                if (Static.Owns(td)) return FamName[1];
            }
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(FamName, sub);
            return i < 0 || on[i];
        }
    }
}
