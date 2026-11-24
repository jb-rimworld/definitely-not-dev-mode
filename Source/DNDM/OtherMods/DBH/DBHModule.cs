using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's things for Dubs Bad Hygiene" (area id "DBH", only when DBH is active; defs in Areas/DBH, LoadFolders
    /// IfModActive="Dubwise.DubsBadHygiene").
    /// Families: "Tower" (Devil's Water Tower: built from DBH's own comps in our def: a self-filling water tower, a water
    /// filter and a septic tank that treats any amount, plus <see cref="CompDevilsWaterTower"/> for hot water and clean
    /// towers on the whole net) and "Aura" (Devil's Hygiene Aura Mk. I-III: hygiene, bladder and thirst of the player's pawns
    /// in range, plain vanilla <see cref="Need"/> API on DBH's need defs).
    /// Verified against DBH 1.7 (Workshop 836308268, updated 2026-10-26; BadHygiene.dll + 0DubCore.dll decompiled).
    /// </summary>
    public sealed class DBHModule : DNDMModule
    {
        public const string PackageId = "Dubwise.DubsBadHygiene";
        public static DBHModule Instance;

        public override string Id => "DBH";
        public override int Order => 1120;
        public override bool Available => OtherMods.Active(PackageId);
        public override int ArchitectSection => OtherMods.Section;

        // ---------------- settings (plain fields; the shared settings kit draws them) ----------------
        /// <summary>Family switch: Devil's Water Tower visible in the architect.</summary>
        public bool towerOn = true;
        /// <summary>Family switch: Devil's Hygiene Aura Mk. I-III visible in the architect.</summary>
        public bool auraOn = true;
        /// <summary>The tower keeps every hot water tank of its plumbing net at 100 % heat (showers and baths always hot).</summary>
        public bool towerHotWater = true;
        /// <summary>The tower marks every water tower of its net as treated (no contaminated water, no disease from it).</summary>
        public bool towerCleanNet = true;
        /// <summary>The aura fills hygiene / bladder / thirst (each can be left to DBH).</summary>
        public bool auraHygiene = true, auraBladder = true, auraThirst = true;
        /// <summary>The aura also covers prisoners of the colony (they use toilets too).</summary>
        public bool auraPrisoners = true;

        public DBHModule() { Instance = this; }

        public override string SubAreaOf(Def d)
        {
            if (d?.defName == null) return null;
            if (d.defName.StartsWith("DNDM_DBH_Tower")) return "Tower";
            if (d.defName.StartsWith("DNDM_DBH_Aura")) return "Aura";
            return null;
        }

        public override bool SubAreaOn(string sub) => sub == "Tower" ? towerOn : sub == "Aura" ? auraOn : true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref towerOn, "DBH_on_Tower", true);
            Scribe_Values.Look(ref auraOn, "DBH_on_Aura", true);
            Scribe_Values.Look(ref towerHotWater, "DBH_towerHotWater", true);
            Scribe_Values.Look(ref towerCleanNet, "DBH_towerCleanNet", true);
            Scribe_Values.Look(ref auraHygiene, "DBH_auraHygiene", true);
            Scribe_Values.Look(ref auraBladder, "DBH_auraBladder", true);
            Scribe_Values.Look(ref auraThirst, "DBH_auraThirst", true);
            Scribe_Values.Look(ref auraPrisoners, "DBH_auraPrisoners", true);
        }

        public override void OnDefsLoaded() => DBHBridge.Init();
    }

    /// <summary>
    /// Guarded reflection into DBH (verified against BadHygiene.dll / 0DubCore.dll of DBH 1.7, Workshop 836308268 updated
    /// 2026-10-26): <c>CompPipe.pipeNet</c> (PlumbingNet), <c>PlumbingNet.HotWaterTanks</c> (List of DubCore.HeatStore,
    /// property <c>HeaterTemp</c> 0..1), <c>PlumbingNet.WaterTowers</c> (List of CompWaterStorage, field
    /// <c>WaterQuality</c> of enum ContaminationLevel with the value <c>Treated</c>). Everything else of the tower is DBH's
    /// own comps in our def.
    /// </summary>
    public static class DBHBridge
    {
        public static bool Ok { get; private set; }
        static Type tPipe, tHeatStore, tQuality;
        static PropertyInfo pNet, pHeat;
        static FieldInfo fHotTanks, fTowers, fQuality;
        static object treated;

        public static void Init()
        {
            try
            {
                tPipe = AccessTools.TypeByName("DubsBadHygiene.CompPipe");
                var tNet = AccessTools.TypeByName("DubsBadHygiene.PlumbingNet");
                var tTower = AccessTools.TypeByName("DubsBadHygiene.CompWaterStorage");
                tHeatStore = AccessTools.TypeByName("DubCore.HeatStore");
                tQuality = AccessTools.TypeByName("DubsBadHygiene.ContaminationLevel");
                if (tPipe == null || tNet == null || tTower == null || tHeatStore == null || tQuality == null) { Fail("types not found"); return; }
                pNet = AccessTools.Property(tPipe, "pipeNet");
                pHeat = AccessTools.Property(tHeatStore, "HeaterTemp");
                fHotTanks = AccessTools.Field(tNet, "HotWaterTanks");
                fTowers = AccessTools.Field(tNet, "WaterTowers");
                fQuality = AccessTools.Field(tTower, "WaterQuality");
                treated = Enum.Parse(tQuality, "Treated");
                if (pNet == null || pHeat?.GetSetMethod() == null || fHotTanks == null || fTowers == null || fQuality == null) { Fail("members not found"); return; }
                Ok = true;
                DNDMLog.Msg("Dubs Bad Hygiene bridge ready (Devil's Water Tower).");
            }
            catch (Exception e) { Fail(e.Message); }
        }

        static void Fail(string why)
        {
            Ok = false;
            OtherMods.Once("dbhbridge", "Dubs Bad Hygiene plumbing not reachable (" + why + "); Devil's Water Towers still give water and take sewage, but no hot water or net-wide cleaning. Probably a DBH update: tell the author.");
        }

        /// <summary>The plumbing net of a thing's DBH pipe comp, or null.</summary>
        public static object NetOf(ThingWithComps t)
        {
            if (!Ok || t == null) return null;
            var comps = t.AllComps;
            for (int i = 0; i < comps.Count; i++)
                if (tPipe.IsInstanceOfType(comps[i])) return pNet.GetValue(comps[i]);
            return null;
        }

        /// <summary>Sets every hot water tank of the net to full heat; returns how many there are.</summary>
        public static int HeatAll(object net)
        {
            if (!(fHotTanks.GetValue(net) is IList tanks)) return 0;
            for (int i = 0; i < tanks.Count; i++)
                if (tanks[i] != null && (float)pHeat.GetValue(tanks[i]) < 1f) pHeat.SetValue(tanks[i], 1f);
            return tanks.Count;
        }

        /// <summary>Marks every water tower of the net as treated; returns how many there are.</summary>
        public static int CleanAll(object net)
        {
            if (!(fTowers.GetValue(net) is IList towers)) return 0;
            for (int i = 0; i < towers.Count; i++)
                if (towers[i] != null && !Equals(fQuality.GetValue(towers[i]), treated)) fQuality.SetValue(towers[i], treated);
            return towers.Count;
        }
    }

    /// <summary>
    /// Devil's Water Tower: the water, the filter and the sewage sink are DBH's own comps in the def. This comp adds, every
    /// 60 ticks, hot water (every hot water tank of the net at 100 %, the tower itself is one) and clean towers (every water
    /// tower of the net "treated"). Flick switch = DBH's comps stop too (they all ask FlickUtility.WantsToBeOn).
    /// </summary>
    public class CompProperties_DevilsWaterTower : CompProperties
    {
        public CompProperties_DevilsWaterTower() { compClass = typeof(CompDevilsWaterTower); }
    }

    public class CompDevilsWaterTower : ThingComp
    {
        int hot, towers;

        bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.IsHashIntervalTick(60) || !parent.Spawned || !DBHBridge.Ok || !SwitchedOn) return;
            var m = DBHModule.Instance;
            try
            {
                object net = DBHBridge.NetOf(parent);
                if (net == null) return;
                hot = m == null || m.towerHotWater ? DBHBridge.HeatAll(net) : 0;
                towers = m == null || m.towerCleanNet ? DBHBridge.CleanAll(net) : 0;
            }
            catch (Exception e) { OtherMods.Once("dbhtower", "Devil's Water Tower could not reach its plumbing net: " + e.Message); }
        }

        public override string CompInspectStringExtra()
        {
            if (!DBHBridge.Ok) return "DNDM_DBH_NoBridge".Translate();
            if (!SwitchedOn) return null;
            return "DNDM_DBH_TowerStatus".Translate(hot, towers);
        }
    }

    /// <summary>
    /// Devil's Hygiene Aura Mk. I-III: every 250 ticks the player's pawns in <see cref="radius"/> (0 = whole map) get
    /// <see cref="perHour"/> of DBH's hygiene, bladder and thirst needs back (a share of the full bar per in-game hour;
    /// 1 or more = full at every pulse). Overlapping auras do not stack: each pulse only raises a need, so the strongest
    /// aura wins.
    /// </summary>
    public class CompProperties_DevilsHygieneAura : CompProperties
    {
        public float radius = 9.9f;
        public float perHour = 0.25f;
        public CompProperties_DevilsHygieneAura() { compClass = typeof(CompDevilsHygieneAura); }
    }

    public class CompDevilsHygieneAura : ThingComp
    {
        static NeedDef hygiene, bladder, thirst;
        static bool looked;
        int lastCount;

        public CompProperties_DevilsHygieneAura Props => (CompProperties_DevilsHygieneAura)props;
        bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        static void Look()
        {
            if (looked) return;
            looked = true;
            hygiene = DefDatabase<NeedDef>.GetNamedSilentFail("Hygiene");
            bladder = DefDatabase<NeedDef>.GetNamedSilentFail("Bladder");
            thirst = DefDatabase<NeedDef>.GetNamedSilentFail("DBHThirst");
            if (hygiene == null && bladder == null && thirst == null)
                OtherMods.Once("dbhneeds", "Dubs Bad Hygiene need defs Hygiene / Bladder / DBHThirst not found; Devil's Hygiene Auras stay idle. Probably a DBH update: tell the author.");
        }

        static void Raise(Pawn p, NeedDef d, float add)
        {
            if (d == null) return;
            Need n = p.needs?.TryGetNeed(d);
            if (n == null || n.CurLevelPercentage >= 1f) return;
            n.CurLevel = Mathf.Min(n.MaxLevel, n.CurLevel + n.MaxLevel * add);
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !SwitchedOn) return;
            Look();
            var m = DBHModule.Instance;
            float add = Props.perHour >= 1f ? 1f : Props.perHour * 250f / 2500f;
            int n = 0;
            foreach (Pawn p in Pawns(m == null || m.auraPrisoners))
            {
                if (p.needs == null || p.Dead || !FaithUtil.InRange(parent, p.Position, Props.radius)) continue;
                n++;
                if (m == null || m.auraHygiene) Raise(p, hygiene, add);
                if (m == null || m.auraBladder) Raise(p, bladder, add);
                if (m == null || m.auraThirst) Raise(p, thirst, add);
            }
            lastCount = n;
        }

        IEnumerable<Pawn> Pawns(bool prisoners)
        {
            foreach (var p in FaithUtil.PlayerPawns(parent.Map)) yield return p;
            if (!prisoners) yield break;
            foreach (var p in parent.Map.mapPawns.PrisonersOfColonySpawned) yield return p;
        }

        public override string CompInspectStringExtra()
        {
            string rate = Props.perHour >= 1f ? "DNDM_DBH_AuraInstant".Translate().Resolve() : "DNDM_DBH_AuraRate".Translate(FaithUtil.Pct(Props.perHour)).Resolve();
            return "DNDM_DBH_AuraStatus".Translate(rate, FaithUtil.RadiusText(Props.radius), lastCount);
        }
    }
}
