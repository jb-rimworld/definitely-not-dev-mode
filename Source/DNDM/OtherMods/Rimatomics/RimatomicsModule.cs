using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's things for Rimatomics" (area id "Rimatomics", only when Rimatomics is active; defs in Areas/Rimatomics,
    /// LoadFolders IfModActive="Dubwise.Rimatomics").
    /// One family: Devil's Reactor Warden (whole map). Every tick it holds every player reactor core (class
    /// <c>Rimatomics.reactorCore</c>, all three core sizes) at or below its working temperature (<c>StandardTemp</c>: 315 °C,
    /// breeder 375 °C), which is full power and well below the 400 °C where cores start to burn, crack rods and melt.
    /// Every 250 ticks it repairs the cores and puts every fuel rod back to 100 % and uncracked. Its button finishes all
    /// Rimatomics research (Rimatomics' own research tree, not the vanilla one).
    /// Verified against Rimatomics 1.7 (Workshop 1127530465, updated 2026-10-23; Rimatomics.dll decompiled).
    /// </summary>
    public sealed class RimatomicsModule : DNDMModule
    {
        public const string PackageId = "Dubwise.Rimatomics";
        public static RimatomicsModule Instance;

        public override string Id => "Rimatomics";
        public override int Order => 1150;
        public override bool Available => OtherMods.Active(PackageId);
        public override int ArchitectSection => OtherMods.Section;

        // ---------------- settings ----------------
        /// <summary>Hold the core temperature at its working temperature (no overheating, no meltdown).</summary>
        public bool capTemperature = true;
        /// <summary>Fuel rods stay at 100 % and never crack.</summary>
        public bool endlessFuel = true;
        /// <summary>Cores are repaired to full hit points (no radiation leak, no smoke).</summary>
        public bool repairCores = true;

        public RimatomicsModule() { Instance = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref capTemperature, "Rimatomics_capTemperature", true);
            Scribe_Values.Look(ref endlessFuel, "Rimatomics_endlessFuel", true);
            Scribe_Values.Look(ref repairCores, "Rimatomics_repairCores", true);
        }

        public override void OnDefsLoaded() => RimatomicsBridge.Init();
    }

    /// <summary>
    /// Guarded reflection into Rimatomics 1.7: <c>reactorCore</c> fields <c>RealTemp</c>, <c>RealTempVelocity</c>,
    /// <c>overheating</c>, <c>overheatingVelocity</c>, <c>postReturnTemp</c> (floats), <c>FuelGrid</c>
    /// (List&lt;Item_NuclearFuel&gt;), property <c>StandardTemp</c>; <c>Item_NuclearFuel.FuelLevel</c> (float, 1 = new) and
    /// <c>cracked</c> (bool); research: <c>RimatomicsResearch._instance</c>, its <c>Purchased</c> / <c>StepProgress</c>
    /// dictionaries and <c>Complete(ResearchStepDef)</c>, <c>RimatomicResearchDef.Steps</c> / <c>activate</c>,
    /// <c>ResearchStepDef.PointCost</c> / <c>CompleteAction()</c>.
    /// </summary>
    public static class RimatomicsBridge
    {
        public static bool Ok { get; private set; }
        public static bool ResearchOk { get; private set; }
        public static Type tCore;
        static FieldInfo fTemp, fTempVel, fOver, fOverVel, fPost, fGrid, fFuel, fCracked;
        static PropertyInfo pStd;
        static Type tProj, tStep;
        static FieldInfo fInst, fPurchased, fProgress, fSteps, fActivate, fCost;
        static MethodInfo mComplete, mAction;

        public static void Init()
        {
            try
            {
                tCore = AccessTools.TypeByName("Rimatomics.reactorCore");
                var tFuel = AccessTools.TypeByName("Rimatomics.Item_NuclearFuel");
                if (tCore == null || tFuel == null) { Fail("types not found"); return; }
                fTemp = AccessTools.Field(tCore, "RealTemp");
                fTempVel = AccessTools.Field(tCore, "RealTempVelocity");
                fOver = AccessTools.Field(tCore, "overheating");
                fOverVel = AccessTools.Field(tCore, "overheatingVelocity");
                fPost = AccessTools.Field(tCore, "postReturnTemp");
                fGrid = AccessTools.Field(tCore, "FuelGrid");
                pStd = AccessTools.Property(tCore, "StandardTemp");
                fFuel = AccessTools.Field(tFuel, "FuelLevel");
                fCracked = AccessTools.Field(tFuel, "cracked");
                if (fTemp == null || fTempVel == null || fOver == null || fOverVel == null || fPost == null || fGrid == null || pStd == null || fFuel == null || fCracked == null)
                { Fail("reactor members not found"); return; }
                Ok = true;
                DNDMLog.Msg("Rimatomics bridge ready (Devil's Reactor Warden).");
            }
            catch (Exception e) { Fail(e.Message); }
            try
            {
                var tRes = AccessTools.TypeByName("Rimatomics.RimatomicsResearch");
                var tBase = AccessTools.TypeByName("Rimatomics.GameComp_RimatomicsResearch");
                tProj = AccessTools.TypeByName("Rimatomics.RimatomicResearchDef");
                tStep = AccessTools.TypeByName("Rimatomics.ResearchStepDef");
                if (tRes == null || tBase == null || tProj == null || tStep == null) { FailResearch("types not found"); return; }
                fInst = AccessTools.Field(tRes, "_instance");
                fPurchased = AccessTools.Field(tBase, "Purchased");
                fProgress = AccessTools.Field(tBase, "StepProgress");
                mComplete = AccessTools.Method(tBase, "Complete", new[] { tStep });
                fSteps = AccessTools.Field(tProj, "Steps");
                fActivate = AccessTools.Field(tProj, "activate");
                fCost = AccessTools.Field(tStep, "PointCost");
                mAction = AccessTools.Method(tStep, "CompleteAction");
                if (fInst == null || fPurchased == null || fProgress == null || mComplete == null || fSteps == null || fCost == null || mAction == null) { FailResearch("members not found"); return; }
                ResearchOk = true;
            }
            catch (Exception e) { FailResearch(e.Message); }
        }

        static void Fail(string why)
        {
            Ok = false;
            OtherMods.Once("rabridge", "Rimatomics reactors not reachable (" + why + "); Devil's Reactor Wardens stay idle. Probably a Rimatomics update: tell the author.");
        }

        static void FailResearch(string why)
        {
            ResearchOk = false;
            OtherMods.Once("raresearch", "Rimatomics research not reachable (" + why + "); the Devil's Reactor Warden research button is disabled. Probably a Rimatomics update: tell the author.");
        }

        /// <summary>Holds the core at or below its working temperature. Returns true when it had to cool.</summary>
        public static bool Cool(Thing core)
        {
            float std = (float)pStd.GetValue(core);
            float post = (float)fPost.GetValue(core);
            if (post <= std) return false;
            float t = Mathf.Min((float)fTemp.GetValue(core), std);
            fTemp.SetValue(core, t);
            fOver.SetValue(core, Mathf.Max(0f, std - t));
            fOverVel.SetValue(core, 0f);
            if (t >= std) fTempVel.SetValue(core, 0f);
            fPost.SetValue(core, std);
            return true;
        }

        /// <summary>Every rod of the core back to 100 % and uncracked; returns the rod count.</summary>
        public static int Refuel(Thing core)
        {
            if (!(fGrid.GetValue(core) is IList rods)) return 0;
            for (int i = 0; i < rods.Count; i++)
            {
                var r = rods[i];
                if (r == null) continue;
                if ((float)fFuel.GetValue(r) < 1f) fFuel.SetValue(r, 1f);
                if ((bool)fCracked.GetValue(r)) fCracked.SetValue(r, false);
            }
            return rods.Count;
        }

        /// <summary>Finishes every Rimatomics project and step; returns how many projects were not finished before.</summary>
        public static int FinishAllResearch()
        {
            object res = fInst.GetValue(null);
            if (res == null) return 0;
            var purchased = fPurchased.GetValue(res) as IDictionary;
            var progress = fProgress.GetValue(res) as IDictionary;
            var all = typeof(DefDatabase<>).MakeGenericType(tProj).GetProperty("AllDefsListForReading")?.GetValue(null) as IEnumerable;
            if (all == null || progress == null) return 0;
            int n = 0;
            foreach (Def proj in all.Cast<Def>().ToList())
            {
                bool any = false;
                if (fActivate?.GetValue(proj) is ResearchProjectDef act && !act.IsFinished)
                    Find.ResearchManager.FinishProject(act, false, null, false);
                if (purchased != null) purchased[proj] = true;
                if (fSteps.GetValue(proj) is IList steps)
                    foreach (var step in steps)
                    {
                        if (step == null) continue;
                        progress[step] = fCost.GetValue(step);
                        mComplete.Invoke(res, new[] { step });
                        try { mAction.Invoke(step, null); } catch (Exception) { }
                        any = true;
                    }
                if (any) n++;
            }
            return n;
        }
    }

    public class CompProperties_DevilsReactorWarden : CompProperties
    {
        public CompProperties_DevilsReactorWarden() { compClass = typeof(CompDevilsReactorWarden); }
    }

    /// <summary>Devil's Reactor Warden: see <see cref="RimatomicsModule"/>. Several wardens on one map do the same work twice, harmlessly.</summary>
    public class CompDevilsReactorWarden : ThingComp
    {
        readonly List<Thing> cores = new List<Thing>();
        int rods, cooled;
        bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        void Recache()
        {
            cores.Clear();
            foreach (var b in parent.Map.listerBuildings.allBuildingsColonist)
                if (RimatomicsBridge.tCore.IsInstanceOfType(b)) cores.Add(b);
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.Spawned || !RimatomicsBridge.Ok || !SwitchedOn) return;
            var m = RimatomicsModule.Instance;
            try
            {
                if (parent.IsHashIntervalTick(250) || cores.Count == 0 && parent.IsHashIntervalTick(60))
                {
                    Recache();
                    rods = 0;
                    cooled = 0;
                    for (int i = 0; i < cores.Count; i++)
                    {
                        var c = cores[i];
                        if (!c.Spawned) continue;
                        if (m == null || m.repairCores) { if (c.HitPoints < c.MaxHitPoints) c.HitPoints = c.MaxHitPoints; }
                        if (m == null || m.endlessFuel) rods += RimatomicsBridge.Refuel(c);
                    }
                }
                if (m == null || m.capTemperature)
                    for (int i = 0; i < cores.Count; i++)
                        if (cores[i].Spawned && RimatomicsBridge.Cool(cores[i])) cooled++;
            }
            catch (Exception e) { OtherMods.Once("rawarden", "Devil's Reactor Warden could not reach a reactor: " + e.Message); }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var c = FaithUtil.Cmd(parent, "DNDM_Rimatomics_Cmd_Research", () =>
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("DNDM_Rimatomics_ResearchConfirm".Translate(), () =>
                {
                    int n = 0;
                    try { n = RimatomicsBridge.FinishAllResearch(); }
                    catch (Exception e) { OtherMods.Once("raresearchrun", "Devil's Reactor Warden could not finish Rimatomics research: " + e.Message); }
                    Messages.Message("DNDM_Rimatomics_Msg_Research".Translate(n), parent, MessageTypeDefOf.PositiveEvent, false);
                }, destructive: true)));
            if (!RimatomicsBridge.ResearchOk) c.Disable("DNDM_Rimatomics_NoBridge".Translate());
            yield return c;
        }

        public override string CompInspectStringExtra()
        {
            if (!RimatomicsBridge.Ok) return "DNDM_Rimatomics_NoBridge".Translate();
            if (!SwitchedOn) return null;
            return "DNDM_Rimatomics_Status".Translate(cores.Count, rods, cooled > 0 ? "DNDM_Rimatomics_Cooling".Translate().Resolve() : "");
        }
    }
}
