using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Turns a replicate bill into actual things (stack-split, stuff, quality, minified for buildings).</summary>
    public static class ReplicatorProduction
    {
        /// <summary>Logs every run when the DNDM_TEST environment variable is set (test harness only).</summary>
        static readonly bool DebugRuns = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("DNDM_TEST"));

        public static List<Thing> Make(Bill_DNDMReplicate bill, Pawn worker)
        {
            var result = new List<Thing>();
            if (bill?.targetDef == null) return result;
            var def = bill.targetDef;
            ThingDef stuff = def.MadeFromStuff ? (bill.stuffDef ?? GenStuff.DefaultStuffFor(def)) : null;
            int remaining = bill.AmountThisRun();
            if (DebugRuns) DNDMLog.Msg("Creator run: " + def.defName + " x" + remaining + " (bill target " + bill.targetCount + ", have " + (bill.recipe?.WorkerCounter?.CountProducts(bill) ?? -1) + ")");
            bool stackable = def.stackLimit > 1 && def.category == ThingCategory.Item;
            var q = bill.EffectiveQuality;
            int guard = 0;
            while (remaining > 0 && guard++ < ReplicatorModule.HardMaxAmount + 10)
            {
                Thing t;
                try
                {
                    t = ThingMaker.MakeThing(def, stuff);
                }
                catch (Exception e)
                {
                    DNDMLog.Err("Replicator: making " + def.defName + " failed, bill run aborted: " + e);
                    break;
                }
                if (t == null) break;
                int n = stackable ? Mathf.Min(remaining, def.stackLimit) : 1;
                t.stackCount = n;
                remaining -= n;
                try
                {
                    var cq = t.TryGetComp<CompQuality>();
                    if (cq != null) cq.SetQuality(q, ArtGenerationContext.Colony);
                    // No Notify_RecipeProduced: that would roll food poisoning / metalhorror infection. Replicas are clean.
                    if (worker != null) t.TryGetComp<CompArt>()?.JustCreatedBy(worker);
                    if (def.Minifiable && def.category == ThingCategory.Building) t = t.MakeMinified();
                }
                catch (Exception e)
                {
                    DNDMLog.Warn("Replicator: post-processing " + def.defName + ": " + e.Message);
                }
                if (t != null) result.Add(t);
            }
            return result;
        }
    }

    /// <summary>
    /// GenRecipe.MakeRecipeProducts: for DNDM_Replicate, return the bill's things instead of the (empty) recipe products.
    /// Not a hot path (runs once per finished bill run). If missing, Bill_DNDMReplicate spawns the things itself.
    /// </summary>
    [HarmonyPatch]
    static class Patch_ReplicatorMakeProducts
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(GenRecipe), nameof(GenRecipe.MakeRecipeProducts));
            if (target == null) DNDMLog.Warn("Replicator: GenRecipe.MakeRecipeProducts not found, using fallback spawning.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static bool Prefix(RecipeDef recipeDef, Pawn worker, ref IEnumerable<Thing> __result)
        {
            if (recipeDef == null || recipeDef != ReplicatorModule.Recipe) return true;
            try
            {
                if (worker?.CurJob?.bill is Bill_DNDMReplicate bill)
                {
                    __result = ReplicatorProduction.Make(bill, worker);
                    bill.producedThisIteration = true;
                }
                else __result = new List<Thing>();
            }
            catch (Exception e)
            {
                DNDMLog.Err("Replicator: production failed: " + e);
                __result = new List<Thing>();
            }
            return false;
        }
    }

    /// <summary>
    /// BillUtility.MakeNewBill: whoever creates a bill for DNDM_Replicate (other mods, tutorials, ...) gets a
    /// Bill_DNDMReplicate (empty until the player picks a thing) instead of a plain Bill_Production.
    /// </summary>
    [HarmonyPatch]
    static class Patch_ReplicatorMakeNewBill
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(BillUtility), nameof(BillUtility.MakeNewBill));
            if (target == null) DNDMLog.Warn("Replicator: BillUtility.MakeNewBill not found; only the replicator's own tab creates proper bills.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static void Postfix(RecipeDef recipe, Precept_ThingStyle precept, ref Bill __result)
        {
            if (recipe == null || recipe != ReplicatorModule.Recipe || __result is Bill_DNDMReplicate) return;
            try { __result = new Bill_DNDMReplicate(recipe, precept); }
            catch (Exception e) { DNDMLog.Warn("Replicator: MakeNewBill redirect failed: " + e.Message); }
        }
    }
}
