using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Devil's luck on demand: good events, good skies, smaller raids. Three families, three tiers each:
    /// Fortune Altar (fires any good incident that can happen now, cooldown 3 / 1 / 0 days), Sky Altar (keeps a good condition and/or
    /// clear weather; Mk. II also ends harmful conditions, Mk. III turns new ones away), Peace Pipe (threat points x0.5 / 0.25 / 0.1).
    /// </summary>
    public sealed class FortuneModule : DNDMModule
    {
        public static FortuneModule Instance;
        public FortuneModule() { Instance = this; }
        public override string Id => "Fortune";
        public override int Order => 940;

        public enum Fam { FortuneAltar = 0, SkyAltar = 1, PeacePipe = 2 }
        public static readonly string[] FamName = { "FortuneAltar", "SkyAltar", "PeacePipe" };
        static readonly string[] Roman = { "I", "II", "III" };
        public const string ThreatKey = "Fortune.PeacePipe";

        // ---------------- settings (tools/settings/parts/fortune.py) ----------------
        public bool[] on = { true, true, true };
        public float[] altarCooldown = { 3f, 1f, 0f };
        public bool altarQuests = true;
        public float skyEndFromTier = 2f;   // 1..4 (whole numbers, 4 = never)
        public float skyBlockFromTier = 3f;
        public bool skyWorld = true;
        public float[] pipeFactor = { 0.5f, 0.25f, 0.1f };

        readonly ThingDef[][] defs = new ThingDef[3][];

        public ThingDef[] Defs(Fam f) => defs[(int)f] ?? (defs[(int)f] = DNDMAngel.Tiers(Id, FamName[(int)f]));

        static int Ix(int tier) => Mathf.Clamp(tier, 1, 3) - 1;
        public float CooldownDays(int tier) => Mathf.Clamp(altarCooldown[Ix(tier)], 0f, 60f);
        public bool Ends(int tier) { int f = Mathf.RoundToInt(skyEndFromTier); return f <= 3 && tier >= f; }
        public bool Blocks(int tier) { int f = Mathf.RoundToInt(skyBlockFromTier); return f <= 3 && tier >= f; }
        public float PipeFactor(int tier) => Mathf.Clamp(pipeFactor[Ix(tier)], 0.01f, 1f);

        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int f = 0; f < FamName.Length; f++)
            {
                defs[f] = DNDMAngel.Tiers(Id, FamName[f]);
                for (int t = 0; t < 3; t++) if (defs[f][t] == null) DNDMLog.Warn("Fortune: def DNDM_Fortune_" + FamName[f] + "_Mk" + Roman[t] + " not found.");
            }
            DNDMThreatPoints.Provide(ThreatKey, PipeFactorFor);
        }

        /// <summary>The Peace Pipe's factor on a map: the strongest working pipe counts, 1 without one (or while the area does not work).</summary>
        public float PipeFactorFor(Map map)
        {
            if (map == null || !Works) return 1f;
            int t = DNDMSkyMaps.Get(map)?.pipeTier ?? 0;
            return t > 0 ? PipeFactor(t) : 1f;
        }

        public override void Apply()
        {
            Instance = this;
            DNDMThreatPoints.Provide(ThreatKey, PipeFactorFor);
            for (int t = 1; t <= 3; t++)
            {
                float cd = CooldownDays(t);
                DNDMSkyText.SetDesc(Defs(Fam.FortuneAltar)[t - 1], cd > 0f
                    ? "DNDM_Fortune_Desc_FortuneAltar".Translate(Mathf.RoundToInt(cd * GenDate.TicksPerDay).ToStringTicksToPeriod())
                    : "DNDM_Fortune_Desc_FortuneAltarFree".Translate());
                string sky = "DNDM_Fortune_Desc_SkyAltar".Translate();
                if (Ends(t)) sky += " " + "DNDM_Fortune_Desc_SkyAltarEnds".Translate();
                if (Blocks(t)) sky += " " + "DNDM_Fortune_Desc_SkyAltarBlocks".Translate();
                DNDMSkyText.SetDesc(Defs(Fam.SkyAltar)[t - 1], sky);
                DNDMSkyText.SetDesc(Defs(Fam.PeacePipe)[t - 1], "DNDM_Fortune_Desc_PeacePipe".Translate(DNDMText.Dec(PipeFactor(t), "0.##")));
            }
            if (Current.ProgramState == ProgramState.Playing && Find.Maps != null) foreach (var m in Find.Maps) DNDMSkyMaps.Dirty(m);
        }

        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
                for (int f = 0; f < FamName.Length; f++)
                    if (Defs((Fam)f).Contains(td)) return FamName[f];
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(FamName, sub);
            return i < 0 || on[i];
        }
    }
}
