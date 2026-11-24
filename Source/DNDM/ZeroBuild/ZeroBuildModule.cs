using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "ZeroBuild": everything the player can build (buildings, floors, structures; vanilla and modded) costs no
    /// material, can be built by every colonist, takes (almost) no work and never fails. No defs of its own.
    ///
    /// How each part works in 1.7 (checked against Assembly-CSharp):
    ///  - Material cost: all construction code asks <c>CostListCalculator.CostListAdjusted</c>. For stuffed buildings that
    ///    method always demands at least one unit of stuff (<c>if (num &lt; 1) num = 1</c>), so emptying costStuffCount is
    ///    not enough; a tiny Harmony postfix returns an empty list for affected defs. The Blueprint then takes the vanilla
    ///    "no cost" path (<c>TotalMaterialCost().Count == 0</c> -> PlaceNoCostFrame). Raw def costs stay untouched by default
    ///    so market value / colony wealth / raid points do not move; "strip price tags" rewrites them too.
    ///  - Beds keep ONE unit of cost: <c>Toils_LayDown</c> hands out "slept on the ground" when a bed's adjusted cost list
    ///    is empty, which would turn every free bed into a mood penalty.
    ///  - Skill: <c>GenConstruct.CanConstruct</c> reads constructionSkillPrerequisite from the FRAME/BLUEPRINT def (generated
    ///    copies), so those are zeroed together with the building def.
    ///  - Work: WorkToBuild stat base, minimum 1 (a value of 0 divides by zero in the success roll).
    ///  - Success: <c>JobDriver_ConstructFinishFrame</c> fails with 1 - p^(work done / total work), p = ConstructSuccessChance.
    ///    With p == 1 that is 0. The stat (min 0, max 1) is pinned to 1 by raising its minValue: no patch needed.
    ///    Power / fuel of the finished buildings, research prerequisites and building prerequisites are not touched.
    /// </summary>
    public sealed class ZeroBuildModule : DNDMModule, IDNDMRestorable
    {
        public override string Id => "ZeroBuild";
        public override int Order => 910;

        public bool freeMaterials = true;
        public bool everyoneCanBuild = true;
        public float workPercent = 0f;
        public bool guaranteedSuccess = true;
        public bool includeTerrain = true;
        public bool researchedOnly = false;
        public bool devalue = false;
        public string excludedMods = "";

        // ---- read by the Harmony postfix. The dictionary is replaced wholesale, never mutated while visible.
        public static volatile bool CostActive;
        public static volatile bool ResearchedOnlyFlag;
        public static Dictionary<BuildableDef, int> CostKind = new Dictionary<BuildableDef, int>();
        // B5: one empty list per (def, material) instead of one shared list for every free building, so a caller that
        // appends to a cost list (some mods merge lists) cannot change the cost of every other building.
        static readonly Dictionary<(BuildableDef, ThingDef), List<ThingDefCountClass>> NoCostCache = new Dictionary<(BuildableDef, ThingDef), List<ThingDefCountClass>>();
        public static List<ThingDefCountClass> NoCostFor(BuildableDef d, ThingDef stuff)
        {
            var key = (d, stuff);
            if (!NoCostCache.TryGetValue(key, out var l)) { l = new List<ThingDefCountClass>(); NoCostCache[key] = l; }
            else if (l.Count != 0) l.Clear(); // somebody wrote into it: repair
            return l;
        }
        static readonly ConditionalWeakTable<List<ThingDefCountClass>, List<ThingDefCountClass>> MinimalCache
            = new ConditionalWeakTable<List<ThingDefCountClass>, List<ThingDefCountClass>>();
        static float? origConstructMin;

        sealed class Snap
        {
            public bool hasSkill; public int skillC, skillA;
            public bool hasFrame; public int frameC, frameA;
            public bool hasBp; public int bpC, bpA;
            public bool hasWork; public List<StatModifier> statBases;
            public bool hasCost; public List<ThingDefCountClass> costList; public int costStuffCount;
            public bool hasClfd; public List<ThingDefCountClass> clfdList; public int clfdCount;
        }

        readonly Dictionary<BuildableDef, Snap> snaps = new Dictionary<BuildableDef, Snap>();
        List<BuildableDef> candidates;
        List<ModContentPack> candidatePacks;
        int affected;
        bool touched;

        public ZeroBuildModule()
        {
            // Rewrites every buildable in the game: off until Julius switches it on.
            enabled = false;
        }

        // ------------------------------------------------------------ settings

        public override void ExposeData()
        {
            // see ProductionModule.ExposeData: Core's "enabled" key defaults to TRUE, our marker makes "never configured" mean off
            bool init = Scribe.mode == LoadSaveMode.Saving;
            Scribe_Values.Look(ref init, "ZeroBuild_init", false);
            if (Scribe.mode == LoadSaveMode.LoadingVars && !init) enabled = false;

            Scribe_Values.Look(ref freeMaterials, "ZeroBuild_freeMaterials", true);
            Scribe_Values.Look(ref everyoneCanBuild, "ZeroBuild_everyoneCanBuild", true);
            Scribe_Values.Look(ref workPercent, "ZeroBuild_workPercent", 0f);
            Scribe_Values.Look(ref guaranteedSuccess, "ZeroBuild_guaranteedSuccess", true);
            Scribe_Values.Look(ref includeTerrain, "ZeroBuild_includeTerrain", true);
            Scribe_Values.Look(ref researchedOnly, "ZeroBuild_researchedOnly", false);
            Scribe_Values.Look(ref devalue, "ZeroBuild_devalue", false);
            Scribe_Values.Look(ref excludedMods, "ZeroBuild_excludedMods", "");

            workPercent = Mathf.Clamp(workPercent, 0f, 100f);
            if (excludedMods == null) excludedMods = "";
        }

        public override void DrawSettings(Listing_Standard list)
        {
            list.Label(ProdUi.T("DNDM_ZB_Intro"));
            list.Gap(8f);

            Check(list, "DNDM_ZB_FreeMaterials", ref freeMaterials);
            Check(list, "DNDM_ZB_EveryoneCanBuild", ref everyoneCanBuild);
            Check(list, "DNDM_ZB_Guaranteed", ref guaranteedSuccess);
            Check(list, "DNDM_ZB_IncludeTerrain", ref includeTerrain);
            list.Gap(6f);

            Slider(list, "DNDM_ZB_Work", ref workPercent, 0f, 100f, "0");
            workPercent = Mathf.Round(workPercent);
            ProdUi.Hint(list, "DNDM_ZB_Work_Tip");
            list.Gap(6f);

            Check(list, "DNDM_ZB_ResearchedOnly", ref researchedOnly);
            Check(list, "DNDM_ZB_Devalue", ref devalue);
            list.Gap(8f);

            list.Label(ProdUi.T("DNDM_ZB_Excluded"));
            excludedMods = list.TextEntry(excludedMods, 2);
            if (list.ButtonText(ProdUi.T("DNDM_Prod_PickMods")))
            {
                EnsureCandidates();
                ProdModFilter.OpenPicker(() => excludedMods, v => excludedMods = v, candidatePacks ?? new List<ModContentPack>());
            }
            list.GapLine();

            list.Label(ProdUi.T("DNDM_ZB_Stats").Replace("{0}", affected.ToString()));
            if (list.ButtonText(ProdUi.T("DNDM_ReapplyNow"))) ProdLifecycle.ApplyAllNow();
        }

        // ------------------------------------------------------------ lifecycle

        public override void OnDefsLoaded() => EnsureCandidates();

        public void RestoreVanilla()
        {
            if (!touched) return;
            RestoreAll();
            SetConstructSuccess(false);
            affected = 0;
            touched = false;
            ResetCostCaches();
        }

        void EnsureCandidates()
        {
            if (candidates != null) return;
            if (DefDatabase<ThingDef>.DefCount == 0) return; // defs not loaded yet: try again later
            candidates = new List<BuildableDef>();
            foreach (var d in DefDatabase<ThingDef>.AllDefsListForReading)
                if (IsBuildableCandidate(d)) candidates.Add(d);
            foreach (var d in DefDatabase<TerrainDef>.AllDefsListForReading)
                if (IsBuildableCandidate(d)) candidates.Add(d);
            candidatePacks = candidates.Select(d => d.modContentPack).Where(p => p != null).Distinct().ToList();
        }

        static bool IsBuildableCandidate(BuildableDef d)
        {
            if (d == null || d.designationCategory == null) return false; // not buildable by the player
            if (d.GetModExtension<DNDMDefExtension>() != null || ProdModFilter.IsOwnMod(d)) return false; // our own defs are free already
            if (d is ThingDef td)
            {
                if (td.category != ThingCategory.Building) return false;
                if (td.recipeMaker != null) return false; // crafted, not built: that is Production's business
                if (td.thingClass != null && typeof(MonumentMarker).IsAssignableFrom(td.thingClass)) return false; // quest/ideology monument bookkeeping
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
            var kinds = new Dictionary<BuildableDef, int>();
            float wf = Mathf.Clamp01(workPercent / 100f);
            bool scaleWork = wf < 0.999f;
            int n = 0;

            foreach (var d in candidates)
            {
                if (!includeTerrain && d is TerrainDef) continue;
                if (ProdModFilter.IsExcluded(d, excluded)) continue;
                n++;
                if (freeMaterials)
                {
                    bool minimal = d is ThingDef td && td.IsBed;
                    kinds[d] = minimal ? 1 : 0;
                    if (devalue) StripRawCost(d, minimal);
                }
                if (everyoneCanBuild) ZeroSkillPrerequisites(d);
                if (scaleWork) ScaleWorkToBuild(d, wf);
            }

            ResearchedOnlyFlag = researchedOnly;
            CostKind = kinds;
            CostActive = freeMaterials;
            SetConstructSuccess(guaranteedSuccess);
            ResetCostCaches();
            affected = n;
            touched = true;
        }

        Snap SnapOf(BuildableDef d)
        {
            if (!snaps.TryGetValue(d, out var s)) { s = new Snap(); snaps[d] = s; }
            return s;
        }

        void RestoreAll()
        {
            CostActive = false;
            CostKind = new Dictionary<BuildableDef, int>();
            foreach (var kv in snaps)
            {
                var d = kv.Key; var s = kv.Value;
                try
                {
                    if (s.hasSkill) { d.constructionSkillPrerequisite = s.skillC; d.artisticSkillPrerequisite = s.skillA; }
                    if (s.hasFrame && d.frameDef != null) { d.frameDef.constructionSkillPrerequisite = s.frameC; d.frameDef.artisticSkillPrerequisite = s.frameA; }
                    if (s.hasBp && d.blueprintDef != null) { d.blueprintDef.constructionSkillPrerequisite = s.bpC; d.blueprintDef.artisticSkillPrerequisite = s.bpA; }
                    if (s.hasWork) d.statBases = s.statBases;
                    if (s.hasCost) { d.costList = s.costList; d.costStuffCount = s.costStuffCount; }
                    if (s.hasClfd && d.costListForDifficulty != null) { d.costListForDifficulty.costList = s.clfdList; d.costListForDifficulty.costStuffCount = s.clfdCount; }
                }
                catch (Exception e) { DNDMLog.Err("ZeroBuild restore " + d.defName + ": " + e.Message); }
            }
            snaps.Clear();
        }

        internal static void ResetCostCaches()
        {
            NoCostCache.Clear();
            try { CostListCalculator.Reset(); } catch (Exception e) { DNDMLog.Warn("CostListCalculator.Reset: " + e.Message); }
            try { GenConstruct.Reset(); } catch (Exception e) { DNDMLog.Warn("GenConstruct.Reset: " + e.Message); }
        }

        static void SetConstructSuccess(bool guaranteed)
        {
            var stat = StatDefOf.ConstructSuccessChance;
            if (stat == null) return;
            if (origConstructMin == null) origConstructMin = stat.minValue;
            stat.minValue = guaranteed ? Mathf.Max(origConstructMin.Value, 1f) : origConstructMin.Value;
            try { stat.Worker.TryClearCache(); } catch { /* cache only */ }
        }

        // ------------------------------------------------------------ the tweaks

        void ZeroSkillPrerequisites(BuildableDef d)
        {
            var s = SnapOf(d);
            s.hasSkill = true; s.skillC = d.constructionSkillPrerequisite; s.skillA = d.artisticSkillPrerequisite;
            d.constructionSkillPrerequisite = 0; d.artisticSkillPrerequisite = 0;
            // GenConstruct.CanConstruct checks the generated frame/blueprint defs, which copied the values at load.
            var fd = d.frameDef;
            if (fd != null)
            {
                s.hasFrame = true; s.frameC = fd.constructionSkillPrerequisite; s.frameA = fd.artisticSkillPrerequisite;
                fd.constructionSkillPrerequisite = 0; fd.artisticSkillPrerequisite = 0;
            }
            var bd = d.blueprintDef;
            if (bd != null)
            {
                s.hasBp = true; s.bpC = bd.constructionSkillPrerequisite; s.bpA = bd.artisticSkillPrerequisite;
                bd.constructionSkillPrerequisite = 0; bd.artisticSkillPrerequisite = 0;
            }
        }

        void ScaleWorkToBuild(BuildableDef d, float factor)
        {
            var stat = StatDefOf.WorkToBuild;
            float orig = stat.defaultBaseValue;
            if (d.statBases != null)
                foreach (var m in d.statBases)
                    if (m.stat == stat) { orig = m.value; break; }
            float nw = Mathf.Max(1f, orig * factor);
            if (nw >= orig - 0.01f) return;

            var s = SnapOf(d);
            s.hasWork = true;
            s.statBases = d.statBases; // original list object, put back as-is
            // New list + new modifier: statBases lists and modifiers can be shared between generated defs.
            var copy = new List<StatModifier>();
            if (d.statBases != null)
                foreach (var m in d.statBases)
                    if (m.stat != stat) copy.Add(m);
            copy.Add(new StatModifier { stat = stat, value = nw });
            d.statBases = copy;
        }

        void StripRawCost(BuildableDef d, bool minimal)
        {
            var s = SnapOf(d);
            s.hasCost = true; s.costList = d.costList; s.costStuffCount = d.costStuffCount;
            var clfd = d.costListForDifficulty;
            if (clfd != null) { s.hasClfd = true; s.clfdList = clfd.costList; s.clfdCount = clfd.costStuffCount; }

            ReduceCost(ref d.costList, ref d.costStuffCount, minimal);
            if (clfd != null) ReduceCost(ref clfd.costList, ref clfd.costStuffCount, minimal);
        }

        static void ReduceCost(ref List<ThingDefCountClass> list, ref int stuffCount, bool minimal)
        {
            if (!minimal) { list = null; stuffCount = 0; return; }
            if (stuffCount > 0) { stuffCount = 1; list = null; }
            else if (list != null && list.Count > 0) list = new List<ThingDefCountClass> { new ThingDefCountClass(list[0].thingDef, 1) };
        }

        /// <summary>One unit of the first vanilla cost entry (used for beds).</summary>
        public static List<ThingDefCountClass> MinimalOf(List<ThingDefCountClass> vanilla)
        {
            return MinimalCache.GetValue(vanilla, v => new List<ThingDefCountClass> { new ThingDefCountClass(v[0].thingDef, 1) });
        }
    }

    /// <summary>
    /// The one patch ZeroBuild needs. <c>CostListAdjusted</c> is the single place every construction path asks for the
    /// material list (blueprints, frames, designator preview, deconstruction refund). Postfix is a dictionary lookup.
    /// </summary>
    [HarmonyPatch]
    static class ZB_CostListAdjustedPatch
    {
        static MethodBase Find()
            => AccessTools.Method(typeof(CostListCalculator), "CostListAdjusted", new[] { typeof(BuildableDef), typeof(ThingDef), typeof(bool) });

        static bool Prepare()
        {
            if (Find() != null) return true;
            DNDMLog.Warn("CostListCalculator.CostListAdjusted not found - ZeroBuild can only empty raw costs (stuffed buildings will keep costing 1 unit).");
            return false;
        }

        static MethodBase TargetMethod() => Find();

        static void Postfix(BuildableDef __0, ThingDef __1, ref List<ThingDefCountClass> __result)
        {
            if (!ZeroBuildModule.CostActive || __0 == null || __result == null || __result.Count == 0) return;
            if (!ZeroBuildModule.CostKind.TryGetValue(__0, out int kind)) return;
            if (ZeroBuildModule.ResearchedOnlyFlag && !__0.IsResearchFinished) return;
            __result = kind == 0 ? ZeroBuildModule.NoCostFor(__0, __1) : ZeroBuildModule.MinimalOf(__result);
        }
    }

    /// <summary>
    /// B6: with "researched only" the answer changes when a project finishes. The postfix above decides per call, but
    /// GenConstruct caches "can get resources" per tick and blueprints placed earlier keep their material list in hand;
    /// finishing research clears the cost caches so every reader asks again.
    /// </summary>
    [HarmonyPatch]
    static class ZB_ResearchFinishedPatch
    {
        static MethodBase target;

        static bool Prepare()
        {
            target = AccessTools.Method(typeof(ResearchManager), nameof(ResearchManager.FinishProject));
            return target != null;
        }

        static MethodBase TargetMethod() => target;

        static void Postfix()
        {
            if (ZeroBuildModule.CostActive && ZeroBuildModule.ResearchedOnlyFlag) ZeroBuildModule.ResetCostCaches();
        }
    }
}
