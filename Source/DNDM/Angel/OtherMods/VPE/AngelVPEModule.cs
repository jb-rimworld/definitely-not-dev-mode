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
    /// Angel's psycasts (Vanilla Psycasts Expanded). One family: Angel's Psychic Censor Mk. I-III. While one works on a map, its colonists
    /// gain psycaster experience slower (x0.5 / x0.25 / x0.1) and their psycasts cost more neural heat (x1.5 / x2 / x3).
    /// Two small Harmony patches applied by hand once VPE's types are found (no compile reference; if a hook is missing it is logged once
    /// and the other one keeps working): a prefix on <c>Hediff_PsycastAbilities.GainExperience(float, bool)</c> and a postfix on
    /// <c>AbilityExtension_Psycast.GetEntropyUsedByPawn(Pawn)</c> (both verified against VanillaPsycastsExpanded.dll 1.7; the cast, the
    /// "would overflow" check and the tooltip all ask that one method).
    /// </summary>
    public sealed class AngelVPEModule : DNDMAngelModule
    {
        public const string PackageId = "VanillaExpanded.VPsycastsE";
        public static AngelVPEModule Instance;
        public AngelVPEModule() { Instance = this; }
        public override string Id => "AngelVPE";
        public override int Order => 2220;
        public override bool Available => OtherMods.Active(PackageId);

        // ---------------- settings (bound in tools/settings/parts/angelvpe.py) ----------------
        /// <summary>Experience gain of colonists, Mk. I / II / III (1 = vanilla).</summary>
        public float[] xpFactor = { 0.5f, 0.25f, 0.1f };
        /// <summary>Neural heat of every psycast of colonists, Mk. I / II / III (1 = vanilla).</summary>
        public float[] heatFactor = { 1.5f, 2f, 3f };


        public static bool XpHooked, HeatHooked;

        public override void OnDefsLoaded()
        {
            AngelVPEHooks.Init();
            AngelModSources.InspectText("AngelVPE", "Censor", t => "DNDM_AngelVPE_Status".Translate(DNDMText.Dec(AngelModSources.At(xpFactor, t), "0.##"), DNDMText.Dec(AngelModSources.At(heatFactor, t), "0.##")).Resolve());
        }

        public override void Apply() => AngelModSources.Reset();

        /// <summary>The factor on a colonist's psycaster experience right now (1 = nothing).</summary>
        public static float XpFactorFor(Pawn p)
        {
            var m = Instance;
            if (m == null || p == null || !p.IsColonist) return 1f;
            int t = AngelModSources.TierOn(p.MapHeld, "AngelVPE", "Censor");
            return t <= 0 ? 1f : AngelModSources.At(m.xpFactor, t);
        }

        /// <summary>The factor on the neural heat of a colonist's psycast right now (1 = nothing).</summary>
        public static float HeatFactorFor(Pawn p)
        {
            var m = Instance;
            if (m == null || p == null || !p.IsColonist) return 1f;
            int t = AngelModSources.TierOn(p.MapHeld, "AngelVPE", "Censor");
            return t <= 0 ? 1f : AngelModSources.At(m.heatFactor, t);
        }
    }

    /// <summary>The two hand-applied patches into VPE (see <see cref="AngelVPEModule"/>).</summary>
    public static class AngelVPEHooks
    {
        public static void Init()
        {
            // each hook on its own: one that breaks after a VPE update must not take the other one with it
            Type tHediff = null, tExt = null;
            try
            {
                tHediff = AccessTools.TypeByName("VanillaPsycastsExpanded.Hediff_PsycastAbilities");
                tExt = AccessTools.TypeByName("VanillaPsycastsExpanded.AbilityExtension_Psycast");
            }
            catch (Exception e) { OtherMods.Once("angelvpe.types", "Angel's Psychic Censor could not look up VPE's types: " + e.Message); }
            var h = DNDMMod.Harmony;
            try
            {
                var gain = tHediff == null ? null : AccessTools.Method(tHediff, "GainExperience", new[] { typeof(float), typeof(bool) });
                if (gain != null)
                {
                    h.Patch(gain, prefix: new HarmonyMethod(typeof(AngelVPEHooks), nameof(XpPrefix)));
                    AngelVPEModule.XpHooked = true;
                }
                else OtherMods.Once("angelvpe.xp", "Angel's Psychic Censor: Hediff_PsycastAbilities.GainExperience not found (a VPE update?): experience is not slowed down.");
            }
            catch (Exception e) { OtherMods.Once("angelvpe.xp", "Angel's Psychic Censor could not hook VPE's experience gain (" + e.Message + "): experience is not slowed down, neural heat still is."); }
            try
            {
                var heat = tExt == null ? null : AccessTools.Method(tExt, "GetEntropyUsedByPawn", new[] { typeof(Pawn) });
                if (heat != null)
                {
                    h.Patch(heat, postfix: new HarmonyMethod(typeof(AngelVPEHooks), nameof(HeatPostfix)));
                    AngelVPEModule.HeatHooked = true;
                }
                else OtherMods.Once("angelvpe.heat", "Angel's Psychic Censor: AbilityExtension_Psycast.GetEntropyUsedByPawn not found (a VPE update?): psycasts do not run hotter.");
            }
            catch (Exception e) { OtherMods.Once("angelvpe.heat", "Angel's Psychic Censor could not hook VPE's neural heat (" + e.Message + "): psycasts do not run hotter, experience is still slowed."); }
        }

        // parameters by position (__0): a renamed parameter in a VPE update must not break the patch
        static void XpPrefix(Hediff __instance, ref float __0)
        {
            if (__0 <= 0f) return;
            float f = AngelVPEModule.XpFactorFor(__instance?.pawn);
            if (f != 1f) __0 *= f;
        }

        static void HeatPostfix(Pawn __0, ref float __result)
        {
            if (__result <= 0f) return;
            float f = AngelVPEModule.HeatFactorFor(__0);
            if (f != 1f) __result *= f;
        }
    }
}
