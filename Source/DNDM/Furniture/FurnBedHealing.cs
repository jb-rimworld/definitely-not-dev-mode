using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Healing/needs/psy logic for Devil's beds (and the psy part for the emanators). Rebuilt after the principle of
    /// Hospital Beds Gen 2 at maximum (wounds, infections/diseases, surgery-only conditions, scars, chronic, limbs),
    /// but without any dependency on it: everything is driven from a TickRare comp, no Harmony on Heal().
    /// </summary>
    public static class FurnBedHealing
    {
        public const float TicksPerHour = 2500f;
        public const float TicksPerDay = 60000f;
        public const float TicksPerSecond = 60f;

        /// <summary>Surgery-removable bad conditions (carcinoma, abasia, blood rot, scaria, quills, ...) + curated extras.</summary>
        public static readonly HashSet<HediffDef> SeriousCurable = new HashSet<HediffDef>();
        static readonly string[] ExtraCurableNames =
        {
            "HeartAttack", "Cirrhosis", "ChemicalDamageSevere", "ChemicalDamageModerate", "BloodLoss"
        };

        /// <summary>Ideology scarification is a permanent Hediff_Injury the pawn chose: never "heal" it.</summary>
        static HediffDef scarificationDef;

        static readonly List<Hediff> healBuf = new List<Hediff>();
        static readonly List<Hediff> drainBuf = new List<Hediff>();
        static AccessTools.FieldRef<Pawn_PsychicEntropyTracker, float> entropyRef;

        public static void Init()
        {
            SeriousCurable.Clear();
            foreach (var recipe in DefDatabase<RecipeDef>.AllDefsListForReading)
            {
                HediffDef rh = recipe.removesHediff;
                if (rh != null && rh.isBad && rh.addedPartProps == null && !IsElective(rh)) SeriousCurable.Add(rh);
            }
            foreach (var name in ExtraCurableNames)
            {
                var d = DefDatabase<HediffDef>.GetNamedSilentFail(name);
                if (d != null) SeriousCurable.Add(d);
            }
            scarificationDef = DefDatabase<HediffDef>.GetNamedSilentFail("Scarification");
            try { entropyRef = AccessTools.FieldRefAccess<Pawn_PsychicEntropyTracker, float>("currentEntropy"); }
            catch (Exception e) { entropyRef = null; DNDMLog.Warn("Furniture: currentEntropy field not found, using TryAddEntropy fallback (" + e.Message + ")"); }
        }

        /// <summary>Contraception/sterilisation are player choices, not injuries: never "cure" them.</summary>
        static bool IsElective(HediffDef def)
        {
            if (def.preventsPregnancy) return true;
            return def.tags != null && (def.tags.Contains("Sterilized") || def.tags.Contains("ReversibleSterilized"));
        }

        /// <summary>Regrowing-limb hediffs from LHM / Luciferium Overhaul are the limb coming back; never touch them.</summary>
        static bool IsRegrowing(Hediff h)
        {
            string n = h.def.defName;
            return n == "RegrowingBodypart" || n == "LO_RegrowingBodypart" || h.GetType().Name.Contains("Regrowing");
        }

        /// <summary>Everything a Devil's bed does to one occupant, scaled to <paramref name="ticks"/> elapsed.</summary>
        public static void Treat(Pawn pawn, FurnitureModule m, int ticks)
        {
            if (pawn == null || pawn.Dead || pawn.health == null || m == null) return;

            var needs = pawn.needs;
            if (needs != null)
            {
                if (m.bedInstantRest && needs.rest != null && !pawn.Awake()) needs.rest.CurLevel = needs.rest.MaxLevel;
                if (m.bedFillFood && needs.food != null) needs.food.CurLevel = needs.food.MaxLevel;
            }

            PsyBoost(pawn, m.bedPsyfocusPctPerDay, m.bedHeatPerSecond, ticks);

            HealBody(pawn,
                m.bedHealPerHour * ticks / TicksPerHour,
                m.bedCureScars, m.bedCureDiseases, m.bedCureChronic,
                m.bedCurePerDay * ticks / TicksPerDay,
                m.bedRegrowLimbs);
        }

        /// <summary>Psyfocus refill (percent per day) and neural heat drain (per second). No-op without a psylink.</summary>
        public static void PsyBoost(Pawn pawn, float psyfocusPctPerDay, float heatPerSecond, int ticks)
        {
            var pe = pawn?.psychicEntropy;
            if (pe == null || pe.Psylink == null) return;
            if (psyfocusPctPerDay > 0f) pe.OffsetPsyfocusDirectly(psyfocusPctPerDay / 100f * ticks / TicksPerDay);
            if (heatPerSecond > 0f && pe.EntropyValue > 0f)
            {
                float drain = heatPerSecond * ticks / TicksPerSecond;
                if (entropyRef != null) entropyRef(pe) = Mathf.Max(0f, entropyRef(pe) - drain);
                else pe.TryAddEntropy(-Mathf.Min(drain, pe.EntropyValue), null, scale: false);
            }
        }

        static void HealBody(Pawn pawn, float healHp, bool cureScars, bool cureDiseases, bool cureChronic, float drain, bool regrow)
        {
            var hs = pawn.health.hediffSet.hediffs;
            healBuf.Clear();
            drainBuf.Clear();
            for (int i = 0; i < hs.Count; i++)
            {
                Hediff h = hs[i];
                if (h?.def == null || IsRegrowing(h)) continue;
                if (h is Hediff_Injury)
                {
                    if (healHp > 0f && h.def != scarificationDef && (cureScars || !h.IsPermanent())) healBuf.Add(h);
                    continue;
                }
                if (drain <= 0f || !h.def.isBad || h is Hediff_MissingPart || h is Hediff_AddedPart) continue;
                bool disease = cureDiseases && h.def.HasComp(typeof(HediffComp_Immunizable));
                bool chronic = cureChronic && (h.def.chronic || SeriousCurable.Contains(h.def));
                if (disease || chronic) drainBuf.Add(h);
            }

            for (int i = 0; i < healBuf.Count; i++)
            {
                var h = healBuf[i];
                if (h.pawn == null) continue;
                h.Heal(Mathf.Min(healHp, h.Severity));
            }

            for (int i = 0; i < drainBuf.Count; i++)
            {
                var h = drainBuf[i];
                if (!pawn.health.hediffSet.hediffs.Contains(h)) continue;
                float floor = Mathf.Max(0.02f, h.def.minSeverity + 0.001f);
                if (h.Severity - drain <= floor) pawn.health.RemoveHediff(h);
                else h.Severity -= drain;
            }
            healBuf.Clear();
            drainBuf.Clear();

            if (regrow) RegrowOne(pawn);
        }

        /// <summary>Restores the biggest missing (natural) body part; prosthetic slots are left alone.</summary>
        static void RegrowOne(Pawn pawn)
        {
            var hset = pawn.health.hediffSet;
            BodyPartRecord best = null;
            var missing = hset.GetMissingPartsCommonAncestors();
            bool keepBlind = WantsBlindness(pawn);
            for (int i = 0; i < missing.Count; i++)
            {
                var part = missing[i]?.Part;
                if (part == null || hset.PartOrAnyAncestorHasDirectlyAddedParts(part) || HasRegrowingOn(hset, part)) continue;
                if (keepBlind && IsOrContainsSightSource(part)) continue;
                if (best == null || part.coverageAbsWithChildren > best.coverageAbsWithChildren) best = part;
            }
            if (best != null) pawn.health.RestorePart(best);
        }

        /// <summary>Ideology "blindness respected/elevated/sublime": eyes removed in a blinding ritual are a choice, not a loss.</summary>
        static bool WantsBlindness(Pawn pawn)
        {
            var precepts = pawn.Ideo?.PreceptsListForReading;
            if (precepts == null) return false;
            for (int i = 0; i < precepts.Count; i++)
            {
                var d = precepts[i]?.def;
                if (d?.issue != null && d.issue.defName == "Blindness" && d.defName != "Blinding_Horrible") return true;
            }
            return false;
        }

        static bool IsOrContainsSightSource(BodyPartRecord part)
        {
            var tag = BodyPartTagDefOf.SightSource;
            if (tag == null) return false;
            if (part.def?.tags != null && part.def.tags.Contains(tag)) return true;
            var kids = part.parts;
            if (kids != null)
                for (int i = 0; i < kids.Count; i++)
                    if (IsOrContainsSightSource(kids[i])) return true;
            return false;
        }

        /// <summary>RestorePart would wipe a foreign mod's regrowing hediff sitting on that part, so leave such parts alone.</summary>
        static bool HasRegrowingOn(HediffSet hset, BodyPartRecord part)
        {
            var hs = hset.hediffs;
            for (int i = 0; i < hs.Count; i++)
                if (hs[i]?.def != null && hs[i].Part == part && IsRegrowing(hs[i])) return true;
            return false;
        }
    }
}
