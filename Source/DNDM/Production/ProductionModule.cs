using System;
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
    /// "Production": rewrites ordinary crafting recipes of every workbench (vanilla and modded) so they need fewer or
    /// no ingredients, no skill, less work, and give more output. No defs of its own, no Architect entry.
    ///
    /// What counts as an "ordinary crafting recipe" (everything else is left strictly alone):
    ///  - plain <see cref="RecipeWorker"/> (no custom worker class), at least one product, every product an Item (or a packable building)
    ///  - no special products (butchering, smelting), no hediff changes (surgery), no mech/gestation recipes
    /// Safety rules baked in:
    ///  - recipes whose products are made from stuff, "productHasIngredientStuff" or use an unfinished thing can never
    ///    go to zero ingredients (the crafting code dereferences the dominant ingredient); they keep ONE stuff ingredient
    ///  - non-stackable products (weapons, apparel, art, packed buildings) cannot have a stack of 5: since 2.2 they are made several
    ///    times at runtime instead (Prod_OutputPatch, setting "also for single items"); oversize stacks are split there too
    ///  - items whose market value is (or could become) derived from their recipe get that value pinned first, so
    ///    trade prices, quest rewards and colony wealth do not silently collapse
    ///  - work of stuff-dependent recipes (workAmount &lt; 0, product made from stuff) is scaled by a narrow postfix on
    ///    <c>RecipeDef.WorkAmountTotal</c> (only for recipes in <see cref="ProdStuffWork"/>), because it is a stat of
    ///    the product per stuff and cannot be written into the recipe
    ///  - every original value is snapshotted and restored on every Apply, so Apply is idempotent
    /// </summary>
    /// <summary>The ingredient rule of the Production area (stored as its number: never renumber).</summary>
    public enum DNDMIngredientMode { Vanilla = 0, OneUnit = 1, None = 2 }

    public sealed class ProductionModule : DNDMModule, IDNDMRestorable
    {
        /// <summary>A rule area without buildings: off means off (its section is off by default).</summary>
        public override bool HasBuildables => false;
        public override string Id => "Production";
        public override int Order => 900;

        public const int IngOff = 0, IngOne = 1, IngNone = 2;

        public int ingredientMode = IngOne;
        public bool zeroSkills = true;
        public float workFactor = 0.5f;
        public float outputFactor = 2f;
        /// <summary>2.2: single-stack products (weapons, apparel, packed buildings) are made several times at factors above 1.</summary>
        public bool outputSingles = true;
        /// <summary>2.2: most extra copies of a single item per finished bill.</summary>
        public int outputMaxExtra = 20;
        public string excludedMods = "";

        static readonly FieldInfo PremultipliedField = AccessTools.Field(typeof(RecipeDef), "premultipliedSmallIngredients");

        sealed class Snap
        {
            public bool hasIng; public List<IngredientCount> ing; public float[] ingCounts;
            public bool hasSkill; public List<SkillRequirement> skills;
            public bool hasWork; public float work;
            public bool hasStuffWork;
            public bool hasOut; public int[] outCounts;
            public ThingDef pinDef; public StatModifier pin;
        }

        readonly Dictionary<RecipeDef, Snap> snaps = new Dictionary<RecipeDef, Snap>();
        List<RecipeDef> candidates;
        List<ModContentPack> candidatePacks;
        int modifiedCount, eligibleCount;


        // ------------------------------------------------------------ settings

        /// <summary>The "Production: mods" settings page: mods whose recipes stay untouched, and the effect count.</summary>
        public void DrawModsPage(Listing_Standard list)
        {
            list.Label(ProdUi.T("DNDM_Prod_Excluded"));
            string before = excludedMods;
            excludedMods = list.TextEntry(excludedMods ?? "", 2);
            if (list.ButtonText(ProdUi.T("DNDM_Prod_PickMods")))
            {
                EnsureCandidates();
                ProdModFilter.OpenPicker(() => excludedMods, v => { excludedMods = v; DNDMPages.ExtraChanged(this); }, candidatePacks ?? new List<ModContentPack>());
            }
            ProdUi.Hint(list, "DNDM_Prod_Excluded_Tip");
            if (before != excludedMods) DNDMPages.ExtraChanged(this);
            list.GapLine();
            list.Label(ProdUi.T("DNDM_Prod_Stats").Replace("{0}", modifiedCount.ToString()).Replace("{1}", eligibleCount.ToString()));
            if (list.ButtonText(ProdUi.T("DNDM_ReapplyNow"))) ProdLifecycle.ApplyAllNow();
        }



        // ------------------------------------------------------------ lifecycle

        public override void OnDefsLoaded() => EnsureCandidates();

        public void RestoreVanilla()
        {
            if (snaps.Count == 0 && modifiedCount == 0) return;
            RestoreAll();
            modifiedCount = 0;
        }

        /// <summary>Called after vanilla regenerated cost-based recipe ingredients (difficulty change / game load).</summary>
        public void OnRecipesRegenerated()
        {
            foreach (var kv in snaps)
                if (kv.Key.regenerateOnDifficultyChange) kv.Value.hasIng = false; // baseline is now whatever vanilla just wrote
            if (Works && candidates != null)
            {
                try { Apply(); }
                catch (Exception e) { DNDMLog.Err("Production re-apply after regeneration: " + e); }
            }
        }

        void EnsureCandidates()
        {
            if (candidates != null) return;
            if (DefDatabase<RecipeDef>.DefCount == 0) { candidates = null; return; } // defs not loaded yet: try again later
            candidates = new List<RecipeDef>();
            foreach (var r in DefDatabase<RecipeDef>.AllDefsListForReading)
                if (IsOrdinaryCraftingRecipe(r)) candidates.Add(r);
            candidatePacks = candidates.Select(r => r.modContentPack).Where(p => p != null).Distinct().ToList();
        }

        static bool IsOrdinaryCraftingRecipe(RecipeDef r)
        {
            if (r == null || r.workerClass != typeof(RecipeWorker)) return false;
            if (r.defName != null && r.defName.StartsWith("DNDM_")) return false;
            if (ProdModFilter.IsOwnMod(r)) return false;
            if (r.specialProducts != null) return false;
            if (r.products == null || r.products.Count == 0) return false;
            if (r.addsHediff != null || r.removesHediff != null || r.changesHediffLevel != null || r.addsHediffOnFailure != null) return false;
            if (r.mechanitorOnlyRecipe || r.gestationCycles != 0 || r.mechResurrection || r.formingTicks != 0) return false;
            foreach (var p in r.products)
            {
                if (p == null || p.thingDef == null) return false;
                if (p.thingDef.category == ThingCategory.Item) continue;
                if (p.thingDef.category == ThingCategory.Building && p.thingDef.Minifiable) continue;   // 2.2: recipes that make packed buildings
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------ apply

        public override void Apply()
        {
            EnsureCandidates();
            RestoreAll();
            if (candidates == null) return;

            var excluded = ProdModFilter.Parse(excludedMods);
            var work = new List<RecipeDef>(candidates.Count);
            foreach (var r in candidates)
                if (!ProdModFilter.IsExcluded(r, excluded)) work.Add(r);

            bool wantWork = Mathf.Abs(workFactor - 1f) > 0.001f;
            bool wantOut = Mathf.Abs(outputFactor - 1f) > 0.001f;
            bool wantIng = ingredientMode != IngOff;

            // Pin first: the market value of recipe-derived items must be computed from the pristine recipes.
            if (wantIng || wantWork || wantOut) PinDerivedMarketValues(work);

            int changed = 0;
            foreach (var r in work)
            {
                bool any = false;
                if (zeroSkills) any |= ZeroSkills(r);
                if (wantIng) any |= ReduceIngredients(r);
                if (wantWork) any |= ScaleWork(r);
                if (wantOut) any |= ScaleOutput(r);
                if (any) changed++;
            }
            modifiedCount = changed;
            eligibleCount = work.Count;

            // the runtime side of the output factor (oversize stacks, single items): only recipes that were in the work list
            ProdOutput.Recipes.Clear();
            if (wantOut)
            {
                foreach (var r in work) ProdOutput.Recipes.Add(r);
                ProdOutput.Factor = outputFactor;
                ProdOutput.Singles = outputSingles;
                ProdOutput.MaxExtra = Mathf.Clamp(outputMaxExtra, 1, 50);
            }
        }

        Snap SnapOf(RecipeDef r)
        {
            if (!snaps.TryGetValue(r, out var s)) { s = new Snap(); snaps[r] = s; }
            return s;
        }

        void RestoreAll()
        {
            foreach (var kv in snaps)
            {
                var r = kv.Key; var s = kv.Value;
                try
                {
                    if (s.hasIng)
                    {
                        r.ingredients.Clear();
                        r.ingredients.AddRange(s.ing);
                        for (int i = 0; i < s.ing.Count; i++) s.ing[i].SetBaseCount(s.ingCounts[i]);
                        ResetPremultiplied(r);
                    }
                    if (s.hasSkill) r.skillRequirements = s.skills;
                    if (s.hasWork) r.workAmount = s.work;
                    if (s.hasOut)
                        for (int i = 0; i < s.outCounts.Length && i < r.products.Count; i++) r.products[i].count = s.outCounts[i];
                    if (s.pin != null && s.pinDef?.statBases != null) s.pinDef.statBases.Remove(s.pin);
                }
                catch (Exception e) { DNDMLog.Err("Production restore " + r.defName + ": " + e.Message); }
            }
            snaps.Clear();
            ProdOutput.Recipes.Clear();
            ProdStuffWork.Recipes.Clear();
            ProdStuffWork.Factor = 1f;
        }

        static void ResetPremultiplied(RecipeDef r)
        {
            try { PremultipliedField?.SetValue(r, null); } catch { /* cache only */ }
        }

        // ------------------------------------------------------------ the four tweaks

        bool ZeroSkills(RecipeDef r)
        {
            if (r.skillRequirements == null || r.skillRequirements.Count == 0) return false;
            bool any = false;
            foreach (var sr in r.skillRequirements) if (sr != null && sr.minLevel > 0) { any = true; break; }
            if (!any) return false;
            var s = SnapOf(r);
            s.hasSkill = true;
            s.skills = r.skillRequirements; // the original list object is kept and put back as-is
            // New list + new objects: generated recipes share SkillRequirement instances with their recipeMaker.
            var zeroed = new List<SkillRequirement>(r.skillRequirements.Count);
            foreach (var sr in r.skillRequirements)
                if (sr != null) zeroed.Add(new SkillRequirement { skill = sr.skill, minLevel = 0 });
            r.skillRequirements = zeroed;
            return true;
        }

        bool ReduceIngredients(RecipeDef r)
        {
            if (r.ingredients == null || r.ingredients.Count == 0) return false;

            bool needStuff = r.productHasIngredientStuff
                || r.products.Any(p => p.thingDef.MadeFromStuff)
                || (r.unfinishedThingDef != null && r.unfinishedThingDef.MadeFromStuff);
            bool needAny = needStuff || r.unfinishedThingDef != null;
            bool none = ingredientMode == IngNone && !needAny;

            IngredientCount keep = null;
            if (!none)
            {
                foreach (var ic in r.ingredients)
                {
                    if (ic == null || ic.filter == null) continue;
                    if (needStuff && !AllAllowedAreStuff(ic)) continue;
                    keep = ic;
                    break;
                }
                if (keep == null) return false; // no safe ingredient to keep: leave the recipe alone
                if (r.ingredients.Count == 1 && keep.GetBaseCount() <= MinUnitCount(r, keep) + 0.0001f) return false; // already minimal
            }

            var s = SnapOf(r);
            s.hasIng = true;
            s.ing = new List<IngredientCount>(r.ingredients);
            s.ingCounts = new float[s.ing.Count];
            for (int i = 0; i < s.ing.Count; i++) s.ingCounts[i] = s.ing[i].GetBaseCount();

            r.ingredients.Clear();
            if (keep != null)
            {
                r.ingredients.Add(keep);
                keep.SetBaseCount(Mathf.Min(keep.GetBaseCount(), MinUnitCount(r, keep)));
            }
            ResetPremultiplied(r);
            return true;
        }

        static bool AllAllowedAreStuff(IngredientCount ic)
        {
            bool any = false;
            foreach (var d in ic.filter.AllowedThingDefs)
            {
                if (!d.IsStuff) return false;
                any = true;
            }
            return any;
        }

        /// <summary>The smallest base count that still demands exactly one unit of any allowed ingredient.</summary>
        static float MinUnitCount(RecipeDef r, IngredientCount ic)
        {
            float min = float.MaxValue;
            bool fixedIng = ic.IsFixedIngredient;
            foreach (var d in ic.filter.AllowedThingDefs)
            {
                if (!fixedIng && r.fixedIngredientFilter != null && !r.fixedIngredientFilter.Allows(d)) continue;
                float v = r.IngredientValueGetter.ValuePerUnitOf(d);
                if (v > 0.0001f && v < min) min = v;
            }
            return min == float.MaxValue ? 1f : min;
        }

        bool ScaleWork(RecipeDef r)
        {
            float baseWork = r.workAmount;
            if (baseWork < 0f)
            {
                // Derived from the product's WorkToMake stat. Without stuff it can be frozen into the recipe; with stuff
                // it differs per material, so the postfix on RecipeDef.WorkAmountTotal scales it at use time instead.
                if (r.products.Any(p => p.thingDef.MadeFromStuff))
                {
                    if (!Prod_StuffWorkPatch.Available) return false;
                    ProdStuffWork.Recipes.Add(r);
                    ProdStuffWork.Factor = workFactor;
                    SnapOf(r).hasStuffWork = true;
                    return true;
                }
                baseWork = r.WorkAmountForStuff(null);
            }
            if (baseWork <= 0f) return false;
            float nw = Mathf.Max(1f, baseWork * workFactor);
            if (Mathf.Abs(nw - baseWork) < 0.01f) return false;
            var s = SnapOf(r);
            s.hasWork = true;
            s.work = r.workAmount;
            r.workAmount = nw;
            return true;
        }

        bool ScaleOutput(RecipeDef r)
        {
            int[] orig = null;
            for (int i = 0; i < r.products.Count; i++)
            {
                var p = r.products[i];
                if (p.thingDef.stackLimit <= 1) continue; // cannot stack: weapons, apparel, art ... stay at vanilla count
                int nc = Mathf.Clamp(Mathf.RoundToInt(p.count * outputFactor), 1, 1000000);
                if (nc == p.count) continue;
                if (orig == null)
                {
                    orig = new int[r.products.Count];
                    for (int k = 0; k < orig.Length; k++) orig[k] = r.products[k].count;
                }
                p.count = nc;
            }
            if (orig == null) return false;
            var s = SnapOf(r);
            s.hasOut = true;
            s.outCounts = orig;
            return true;
        }

        // ------------------------------------------------------------ market value pinning

        static bool HasStat(List<StatModifier> list, StatDef stat)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++) if (list[i].stat == stat) return true;
            return false;
        }

        /// <summary>
        /// Items without an explicit MarketValue/costList are priced from their recipe (ingredients + work / count).
        /// Free or multiplied recipes would make them nearly worthless, so their vanilla price is written down first.
        /// Vanilla (<c>StatWorker_MarketValue.CalculableRecipe</c>) looks at the FIRST single-product recipe of the item
        /// and uses it only when all its ingredients are fixed. Dropping ingredients can make a recipe "calculable" that
        /// was not before (price would switch from WorkToMake to the stripped recipe), so the pin is decided by
        /// "is r that first recipe", not by the pristine CalculableRecipe result.
        /// </summary>
        void PinDerivedMarketValues(List<RecipeDef> work)
        {
            var firstRecipe = new Dictionary<ThingDef, RecipeDef>();
            foreach (var rd in DefDatabase<RecipeDef>.AllDefsListForReading)
            {
                if (rd.products == null || rd.products.Count != 1) continue;
                var pd = rd.products[0].thingDef;
                if (pd != null && !firstRecipe.ContainsKey(pd)) firstRecipe[pd] = rd;
            }

            foreach (var r in work)
            {
                if (r.products.Count != 1) continue;
                var def = r.products[0].thingDef;
                if (HasStat(def.statBases, StatDefOf.MarketValue)) continue;
                if (!def.CostList.NullOrEmpty() || def.CostStuffCount > 0) continue;
                try
                {
                    if (!firstRecipe.TryGetValue(def, out var first) || first != r) continue;
                    float v = StatWorker_MarketValue.CalculatedBaseMarketValue(def, null);
                    var mod = new StatModifier { stat = StatDefOf.MarketValue, value = v };
                    if (def.statBases == null) def.statBases = new List<StatModifier>();
                    def.statBases.Add(mod);
                    var s = SnapOf(r);
                    s.pinDef = def;
                    s.pin = mod;
                }
                catch (Exception e) { DNDMLog.Warn("Production: could not pin value of " + def.defName + ": " + e.Message); }
            }
        }
    }

    /// <summary>The recipes the output factor reaches at runtime (<see cref="Prod_OutputPatch"/>) and its live values (filled by Apply).</summary>
    public static class ProdOutput
    {
        public static readonly HashSet<RecipeDef> Recipes = new HashSet<RecipeDef>();
        public static float Factor = 1f;
        public static bool Singles = true;
        public static int MaxExtra = 20;
        /// <summary>Extra copies the last call made (tests, inspect).</summary>
        public static int LastExtras;
    }

    /// <summary>
    /// Postfix on <c>GenRecipe.MakeRecipeProducts</c> (2.2): the output factor for what the recipe's product counts cannot carry.
    ///  - a stack above its stack limit (factor x100 on a stackable product) is split into stacks of at most the limit, so no path that
    ///    spawns the product directly truncates it ("Spawned ... with stackCount ... Truncating");
    ///  - single-stack products (weapons, apparel, art, packed buildings) are made again: factor 3 gives three of them, each rolled
    ///    through the game's own product code (own quality, art, style). Factors below 1 never go under one.
    /// Only for recipes of <see cref="ProdOutput.Recipes"/> (one HashSet lookup for everything else). The extras come after the primary
    /// products, so what the game hauls to the bill's storage is still the first product.
    /// </summary>
    [HarmonyPatch]
    static class Prod_OutputPatch
    {
        [ThreadStatic] static int depth;
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(GenRecipe), nameof(GenRecipe.MakeRecipeProducts));
            if (target == null) DNDMLog.Warn("GenRecipe.MakeRecipeProducts not found - the output factor stays on the recipe counts.");
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static void Postfix(RecipeDef recipeDef, Pawn worker, List<Thing> ingredients, Thing dominantIngredient, IBillGiver billGiver,
                            Precept_ThingStyle precept, ThingStyleDef style, int? overrideGraphicIndex, ref IEnumerable<Thing> __result)
        {
            if (depth > 0 || ProdOutput.Recipes.Count == 0 || recipeDef == null || !ProdOutput.Recipes.Contains(recipeDef) || __result == null) return;
            if (recipeDef == ReplicatorModule.Recipe || !DNDMAreas.Works("Production")) return;
            depth++;
            try
            {
                var list = new List<Thing>(__result);
                int extras = 0;
                bool hasSingle = false;
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    if (t == null) continue;
                    if (t.def.stackLimit <= 1) hasSingle = true;
                }
                if (ProdOutput.Singles && hasSingle && ProdOutput.Factor > 1.0001f)
                {
                    int copies = Mathf.Clamp(GenMath.RoundRandom(ProdOutput.Factor), 1, 1 + ProdOutput.MaxExtra);
                    for (int c = 1; c < copies; c++)
                    {
                        // the game's own product code again: quality, art and style are rolled per copy
                        foreach (var more in GenRecipe.MakeRecipeProducts(recipeDef, worker, ingredients, dominantIngredient, billGiver, precept, style, overrideGraphicIndex))
                        {
                            if (more != null && more.def.stackLimit <= 1) { list.Add(more); extras++; }
                            else more?.Destroy();
                        }
                    }
                }
                int n = list.Count;
                for (int i = 0; i < n; i++)
                {
                    var t = list[i];
                    if (t == null || t.def.stackLimit <= 1) continue;
                    int limit = t.def.stackLimit;
                    while (t.stackCount > limit) list.Add(t.SplitOff(limit));
                }
                ProdOutput.LastExtras = extras;
                __result = list;
            }
            catch (Exception e) { OtherMods.Once("prod output", "Production output factor (runtime) failed: " + e.Message); }
            finally { depth--; }
        }
    }

    /// <summary>Recipes whose stuff-dependent work is scaled by <see cref="Prod_StuffWorkPatch"/> (filled by Apply).</summary>
    public static class ProdStuffWork
    {
        public static readonly HashSet<RecipeDef> Recipes = new HashSet<RecipeDef>();
        public static float Factor = 1f;
    }

    /// <summary>
    /// Postfix on <c>RecipeDef.WorkAmountTotal(Thing)</c>: the work of stuff-made products (weapons, apparel, furniture)
    /// comes from the product's WorkToMake stat for the chosen stuff, so it is scaled here (only for listed recipes, one
    /// HashSet lookup). Skipped and logged when the method is missing; then those recipes keep vanilla work.
    /// </summary>
    [HarmonyPatch]
    static class Prod_StuffWorkPatch
    {
        public static bool Available;

        static MethodBase Find() => AccessTools.Method(typeof(RecipeDef), "WorkAmountTotal", new[] { typeof(Thing) });

        static bool Prepare()
        {
            Available = Find() != null;
            if (!Available) DNDMLog.Warn("RecipeDef.WorkAmountTotal not found - Production work factor will skip stuff-made products.");
            return Available;
        }

        static MethodBase TargetMethod() => Find();

        static void Postfix(RecipeDef __instance, ref float __result)
        {
            if (ProdStuffWork.Recipes.Count == 0 || __instance.workAmount >= 0f || !ProdStuffWork.Recipes.Contains(__instance)) return;
            __result = Mathf.Max(1f, __result * ProdStuffWork.Factor);
        }
    }

    /// <summary>Vanilla rewrites the ingredients of cost-based recipes on game start / difficulty change; follow up.</summary>
    [HarmonyPatch]
    static class Prod_RecipeRegenerationPatch
    {
        static MethodBase Find() => AccessTools.Method(typeof(RecipeDefGenerator), "ResetRecipeIngredientsForDifficulty");
        static bool Prepare() => Find() != null;
        static MethodBase TargetMethod() => Find();

        static void Postfix()
        {
            DNDMRegistry.Get<ProductionModule>()?.OnRecipesRegenerated();
        }
    }
}
