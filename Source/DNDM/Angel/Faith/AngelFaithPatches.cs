using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace DNDM
{
    /// <summary>
    /// Angel's Heresy Pulpit (setting convertOften): believers of another ideoligion pick "conversion attempt" x factor as often when the
    /// one they talk to is a colonist or slave of yours on a map with a working pulpit. Vanilla's own rules (same ideo, babies, classic
    /// mode, no social skill = weight 0) stay: only a weight above 0 grows.
    /// </summary>
    [HarmonyPatch(typeof(InteractionWorker_ConvertIdeoAttempt), nameof(InteractionWorker_ConvertIdeoAttempt.RandomSelectionWeight))]
    public static class Patch_AngelHeresyConversion
    {
        static bool Prepare() => ModsConfig.IdeologyActive;

        static void Postfix(Pawn initiator, Pawn recipient, ref float __result)
        {
            if (__result <= 0f) return;
            var m = AngelFaithModule.Instance;
            if (m == null || !m.convertOften || !AngelCrownModule.Colonist(recipient)) return;
            int t = m.HeresyOn(recipient.MapHeld);
            if (t > 0) __result *= m.ConvertFactor(t);
        }
    }

    /// <summary>Angel's Schism Stone: rituals on its map end lower in quality (absolute points, never below the ritual's minimum).</summary>
    [HarmonyPatch(typeof(RitualOutcomeEffectWorker_FromQuality), "GetQuality")]
    public static class Patch_AngelSchismRitual
    {
        static bool Prepare() => ModsConfig.IdeologyActive;

        static void Postfix(RitualOutcomeEffectWorker_FromQuality __instance, LordJob_Ritual jobRitual, ref float __result)
        {
            var m = AngelFaithModule.Instance;
            if (m == null || jobRitual == null) return;
            Map map;
            try { map = jobRitual.Map; } catch (Exception) { return; }
            int t = m.SchismOn(map);
            if (t <= 0) return;
            float min = __instance.def != null ? __instance.def.minQuality : 0f;
            __result = Mathf.Max(min, __result - m.RitualPenalty(t));
        }
    }

    /// <summary>The ritual start window shows the Schism Stone as its own negative quality line and in the expected quality.</summary>
    [HarmonyPatch(typeof(Dialog_BeginRitual), "PopulateQualityFactors")]
    public static class Patch_AngelSchismPreview
    {
        static bool Prepare() => ModsConfig.IdeologyActive;

        static void Postfix(Map ___map, Precept_Ritual ___ritual, RitualOutcomeEffectDef ___outcome, ref FloatRange qualityRange, List<QualityFactor> __result)
        {
            try
            {
                var m = AngelFaithModule.Instance;
                if (m == null || ___map == null || ___outcome == null) return;
                if (!(___ritual?.outcomeEffect is RitualOutcomeEffectWorker_FromQuality)) return;
                int t = m.SchismOn(___map);
                if (t <= 0) return;
                float pen = m.RitualPenalty(t);
                float min = ___outcome.minQuality;
                float taken = Mathf.Clamp(qualityRange.min - min, 0f, pen);
                qualityRange = new FloatRange(Mathf.Max(min, qualityRange.min - pen), Mathf.Max(min, qualityRange.max - pen));
                __result?.Add(new QualityFactor
                {
                    label = "DNDM_AngelFaith_Factor_Schism".Translate(FaithUtil.Roman[t - 1]).Resolve(),
                    qualityChange = "-" + taken.ToStringPercent("F0"),
                    quality = -pen,
                    positive = false,
                    present = true,
                    noMiddleColumnInfo = true,
                    priority = 4f,
                    toolTip = "DNDM_AngelFaith_Factor_SchismTip".Translate(FaithUtil.Pct(pen)).Resolve()
                });
            }
            catch (Exception e) { DNDMLog.Warn("AngelFaith: Schism preview failed (" + e.Message + ")."); }
        }
    }
}
