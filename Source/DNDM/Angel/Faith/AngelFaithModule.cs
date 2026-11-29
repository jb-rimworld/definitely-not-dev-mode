using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's faith (Ideology): doubt, schisms, poor rituals. Two families, three tiers each, whole map (the strongest one counts):
    ///  - Heresy Pulpit: certainty of the colonists falls 2 / 5 / 12 % a day (one pulse every 250 ticks by the leading pulpit, never
    ///    below the floor setting), and believers of other ideoligions try to convert them x2 / 3 / 5 as often (setting).
    ///  - Schism Stone: negative thoughts from precepts of the colonist's own ideoligion x Angel's factor (capped per thought,
    ///    <see cref="AngelMoodRules"/>), rituals on the map end 10 / 25 / 50 points lower in quality.
    /// Defs live in Areas/AngelFaith (only with Ideology).
    /// </summary>
    public sealed class AngelFaithModule : DNDMAngelModule
    {
        public static AngelFaithModule Instance;
        public AngelFaithModule() { Instance = this; }
        public override string Id => "AngelFaith";
        public override int Order => 2120;
        public override bool Available => ModsConfig.IdeologyActive;

        public static readonly string[] FamName = { "Heresy", "Schism" };

        // ---------------- settings (tools/settings/parts/angelfaith.py) ----------------
        public bool[] on = { true, true };
        /// <summary>Heresy: certainty lost per day (0..1).</summary>
        public float[] certaintyPerDay = { 0.02f, 0.05f, 0.12f };
        /// <summary>Heresy: certainty never falls below this through the pulpit (0..1).</summary>
        public float certaintyFloor = 0.1f;
        /// <summary>Heresy: conversion attempts on your colonists come more often.</summary>
        public bool convertOften = true;
        public float[] convertFactor = { 2f, 3f, 5f };
        /// <summary>Schism: negative own-precept thoughts x (Angel's factor x this).</summary>
        public float moodScale = 1f;
        /// <summary>Schism: no single precept thought costs more than this (mood points).</summary>
        public float moodCap = 30f;
        /// <summary>Schism: ritual quality minus this (0..1, absolute points).</summary>
        public float[] ritualPenalty = { 0.10f, 0.25f, 0.50f };

        public readonly AngelFamilyTier Heresy = new AngelFamilyTier("AngelFaith", "Heresy");
        public readonly AngelFamilyTier Schism = new AngelFamilyTier("AngelFaith", "Schism");

        public int HeresyOn(Map map) => Heresy.On(map);
        public int SchismOn(Map map) => Schism.On(map);
        public bool SchismAnywhere() => Schism.Anywhere() > 0;

        public float PerDay(int t) => Mathf.Clamp01(certaintyPerDay[Mathf.Clamp(t, 1, 3) - 1]);
        public float ConvertFactor(int t) => Mathf.Max(1f, convertFactor[Mathf.Clamp(t, 1, 3) - 1]);
        public float MoodFactor(int t) => Mathf.Max(1f, DNDMAngel.Tier(t) * moodScale);
        public float RitualPenalty(int t) => Mathf.Clamp01(ritualPenalty[Mathf.Clamp(t, 1, 3) - 1]);

        /// <summary>Called from <see cref="CompAngelDlcA.CompTickRare"/> of every building of the three areas: the leading pulpit pulses.</summary>
        public void Tick(Thing building)
        {
            if (building?.def == null || !Heresy.Owns(building.def)) return;
            if (!ModsConfig.IdeologyActive || Find.IdeoManager == null || Find.IdeoManager.classicMode) return;
            var comp = building.TryGetComp<CompAngelDlcA>();
            if (comp == null || !comp.Leads()) return;
            HeresyPulse(building.Map, Heresy.On(building.Map), AngelFamilyTier.Interval);
        }

        /// <summary>One pulse over <paramref name="ticks"/> game ticks: every colonist and slave on the map loses certainty, down to the floor.</summary>
        public void HeresyPulse(Map map, int tier, int ticks)
        {
            if (map == null || tier <= 0) return;
            float d = PerDay(tier) * ticks / 60000f;
            if (d <= 0f) return;
            float floor = Mathf.Clamp01(certaintyFloor);
            foreach (var p in FaithUtil.PlayerPawns(map).ToList())
            {
                if (p.ideo == null || p.Ideo == null || p.DevelopmentalStage.Baby()) continue;
                float c = p.ideo.Certainty;
                if (c <= floor) continue;
                FaithUtil.SetCertainty(p, Mathf.Max(floor, c - d));
            }
        }

        // ---------------- defs ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            Heresy.Reset(); Schism.Reset();
        }

        public override void Apply()
        {
            Instance = this;
            for (int i = 0; i < 3; i++)
            {
                certaintyPerDay[i] = Mathf.Clamp01(certaintyPerDay[i]);
                convertFactor[i] = Mathf.Clamp(convertFactor[i], 1f, 100f);
                ritualPenalty[i] = Mathf.Clamp01(ritualPenalty[i]);
            }
            certaintyFloor = Mathf.Clamp01(certaintyFloor);
            moodScale = Mathf.Clamp(moodScale, 0f, 10f);
            moodCap = Mathf.Clamp(moodCap, 0f, 100f);
            AngelFamilyTier.ResetAll();
            var he = Heresy.Defs; var sc = Schism.Defs;
            for (int t = 1; t <= 3; t++)
            {
                string conv = convertOften ? "DNDM_AngelFaith_Desc_HeresyConvert".Translate(X(ConvertFactor(t))).Resolve() : "";
                FaithUtil.SetText(he[t - 1], "DNDM_AngelFaith_Label_Heresy", t, "DNDM_AngelFaith_Desc_Heresy".Translate(
                    FaithUtil.Pct(PerDay(t)), FaithUtil.Pct(certaintyFloor), conv).Resolve());
                FaithUtil.SetText(sc[t - 1], "DNDM_AngelFaith_Label_Schism", t, "DNDM_AngelFaith_Desc_Schism".Translate(
                    X(MoodFactor(t)), moodCap.ToString("0"), (RitualPenalty(t) * 100f).ToString("0")).Resolve());
            }
        }

        static string X(float f) => DNDMText.Dec(f, "0.##");

        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
            {
                if (Heresy.Owns(td)) return FamName[0];
                if (Schism.Owns(td)) return FamName[1];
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
