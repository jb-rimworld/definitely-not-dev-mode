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
    /// Devil's Lectern: rituals on a map with a Lectern get its tier bonus on the final quality (still capped by the ritual's
    /// own maximum). Postfix on the protected <c>RitualOutcomeEffectWorker_FromQuality.GetQuality</c>, which every
    /// quality-based ritual outcome uses. No Lectern on the map = no change.
    /// </summary>
    [HarmonyPatch(typeof(RitualOutcomeEffectWorker_FromQuality), "GetQuality")]
    public static class Patch_DevilsLecternQuality
    {
        static bool Prepare() => ModsConfig.IdeologyActive;

        static void Postfix(RitualOutcomeEffectWorker_FromQuality __instance, LordJob_Ritual jobRitual, ref float __result)
        {
            if (!IdeologyModule.Live(IdeologyModule.Fam.Lectern) || jobRitual == null) return;
            int tier = IdeologyModule.LecternTier(jobRitual.Map);
            if (tier <= 0) return;
            float cap = __instance.def != null ? __instance.def.maxQuality : 1f;
            __result = Mathf.Min(cap, __result + IdeologyModule.Instance.ritualBonus[tier - 1]);
        }
    }

    /// <summary>
    /// Devil's Lectern in the ritual's start window: its bonus is shown as its own quality line and in the expected quality
    /// (vanilla's preview does not run GetQuality, so without this the window would show the old odds). Only for rituals whose
    /// outcome worker is quality based, i.e. the ones <see cref="Patch_DevilsLecternQuality"/> raises.
    /// </summary>
    [HarmonyPatch(typeof(Dialog_BeginRitual), "PopulateQualityFactors")]
    public static class Patch_DevilsLecternPreview
    {
        static bool Prepare() => ModsConfig.IdeologyActive;

        static void Postfix(Map ___map, Precept_Ritual ___ritual, RitualOutcomeEffectDef ___outcome, ref FloatRange qualityRange, List<QualityFactor> __result)
        {
            try
            {
                var m = IdeologyModule.Instance;
                if (m == null || ___map == null || ___outcome == null || !IdeologyModule.Live(IdeologyModule.Fam.Lectern)) return;
                if (!(___ritual?.outcomeEffect is RitualOutcomeEffectWorker_FromQuality)) return;
                int tier = IdeologyModule.LecternTier(___map);
                if (tier <= 0) return;
                float bonus = m.ritualBonus[tier - 1];
                float cap = ___outcome.maxQuality;
                float added = Mathf.Clamp(cap - qualityRange.min, 0f, bonus);   // what the bonus really adds to the expected quality
                qualityRange = new FloatRange(Mathf.Min(cap, qualityRange.min + bonus), Mathf.Min(cap, qualityRange.max + bonus));
                if (__result == null) return;
                string tip = "DNDM_Ideology_Factor_LecternTip".Translate(FaithUtil.Pct(bonus)).Resolve();
                if (tier == 3 && m.bestOutcomeAtMkIII) tip += "\n\n" + "DNDM_Ideology_Desc_LecternBest".Translate().Resolve();
                __result.Add(new QualityFactor
                {
                    label = "DNDM_Ideology_Factor_Lectern".Translate(FaithUtil.Roman[tier - 1]).Resolve(),
                    qualityChange = "+" + added.ToStringPercent("F0"),
                    quality = bonus,
                    positive = true,
                    present = true,
                    noMiddleColumnInfo = true,
                    priority = 4f,
                    toolTip = tip
                });
            }
            catch (Exception e) { DNDMLog.Warn("Ideology: Lectern preview failed (" + e.Message + ")."); }
        }
    }

    /// <summary>
    /// Devil's Lectern Mk. III (setting bestOutcomeAtMkIII): the outcome is the best one the ritual allows instead of a roll.
    /// Postfix on the base <c>GetOutcome</c>; workers that override it (child birth, trial) keep rolling, with the quality bonus.
    /// </summary>
    [HarmonyPatch(typeof(RitualOutcomeEffectWorker_FromQuality), nameof(RitualOutcomeEffectWorker_FromQuality.GetOutcome))]
    public static class Patch_DevilsLecternBestOutcome
    {
        static Func<RitualOutcomeEffectWorker_FromQuality, RitualOutcomePossibility, LordJob_Ritual, bool> possible;

        static bool Prepare() => ModsConfig.IdeologyActive;

        static void Postfix(RitualOutcomeEffectWorker_FromQuality __instance, LordJob_Ritual ritual, ref RitualOutcomePossibility __result)
        {
            var m = IdeologyModule.Instance;
            if (m == null || !m.bestOutcomeAtMkIII || !IdeologyModule.Live(IdeologyModule.Fam.Lectern) || ritual == null || __instance.def?.outcomeChances == null) return;
            if (IdeologyModule.LecternTier(ritual.Map) < 3) return;
            if (possible == null)
            {
                var mi = AccessTools.Method(typeof(RitualOutcomeEffectWorker_FromQuality), "OutcomePossible");
                possible = mi == null ? (w, o, r) => true : AccessTools.MethodDelegate<Func<RitualOutcomeEffectWorker_FromQuality, RitualOutcomePossibility, LordJob_Ritual, bool>>(mi);
            }
            RitualOutcomePossibility best = null;
            foreach (var o in __instance.def.outcomeChances)
                if (possible(__instance, o, ritual) && (best == null || o.positivityIndex > best.positivityIndex)) best = o;
            if (best != null) __result = best;
        }
    }

    /// <summary>
    /// Devil's Scriptorium (setting reformNoLimit): while one stands on a home map, a fluid reform may change structure,
    /// memes and styles in the same reform. Postfix on the <c>Dialog_ReformIdeo.AnyChooseOneChanges</c> getter, which is
    /// what greys out the other sections after the first change.
    /// </summary>
    [HarmonyPatch(typeof(Dialog_ReformIdeo), nameof(Dialog_ReformIdeo.AnyChooseOneChanges), MethodType.Getter)]
    public static class Patch_DevilsReformNoLimit
    {
        static bool Prepare() => ModsConfig.IdeologyActive;

        static void Postfix(ref bool __result)
        {
            if (!__result) return;
            var m = IdeologyModule.Instance;
            if (m == null || !m.reformNoLimit || !IdeologyModule.Live(IdeologyModule.Fam.Scriptorium)) return;
            if (IdeologyModule.ScriptoriumStands()) __result = false;
        }
    }
}
