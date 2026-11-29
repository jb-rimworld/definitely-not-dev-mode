using System;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The one place where Devil's healing sources (beds, healing station, healing floor) decide WHAT may be cured and HOW:
    /// the what comes from JB Framework's <see cref="KitHealth"/> classifier (gut worms, muscle parasites, plague, More Injuries
    /// conditions ...; anesthesia, addictions, implants and life support are never cured), the how is a severity drain for conditions
    /// whose severity moves and a chance of outright removal for those whose severity never moves (parasites). No state, nothing saved.
    /// </summary>
    public static class DNDMHeal
    {
        /// <summary>Cure-by-removal at or above this many "cures per day" counts as immediate (Devil's quality).</summary>
        public const float InstantPerDay = 24f;

        /// <summary>Mask of a source: wounds are handled by the caller (Injury and Scar kinds), this adds the rest.</summary>
        public static KitHealMask Mask(bool scars, bool chronic, bool diseases, bool parasites, bool modded, bool substances)
        {
            KitHealMask m = KitHealMask.None;
            if (scars) m |= KitHealMask.Scar;
            if (chronic) m |= KitHealMask.Chronic;
            if (diseases) m |= KitHealMask.Disease | KitHealMask.Acute | KitHealMask.Temporary;
            if (parasites) m |= KitHealMask.Parasite;
            if (modded) m |= KitHealMask.Modded;
            if (substances) m |= KitHealMask.Substances;
            return m;
        }

        /// <summary>
        /// True when the injury may be healed: any wound (<see cref="KitHealKind.Injury"/>), a permanent one only when
        /// <paramref name="scars"/>. Scarification, regrowing limbs and everything the classifier protects stay out.
        /// </summary>
        public static bool WoundOk(Hediff h, bool scars)
        {
            KitHealKind k = KitHealth.Kind(h);
            return k == KitHealKind.Injury || (k == KitHealKind.Scar && scars);
        }

        /// <summary>
        /// One pass on one non-wound hediff that <see cref="KitHealth.IsCurable(Hediff, KitHealMask)"/> accepted: a parasite goes with
        /// probability <paramref name="chance"/>, everything else loses <paramref name="drain"/> severity and is cured
        /// (HealthUtility.Cure semantics, both eyes of a cataract) once it is down to the floor. Linked (derived) conditions are left
        /// alone: they vanish with their cause. True when the hediff is gone afterwards.
        /// </summary>
        public static bool Step(Hediff h, float drain, float chance)
        {
            if (h?.pawn?.health?.hediffSet == null) return false;
            KitHealKind k = KitHealth.Kind(h);
            if (k == KitHealKind.Derived) return false;
            if (k == KitHealKind.Parasite)
                return (chance >= 1f || Rand.Chance(chance)) && KitHealth.Cure(h);
            if (drain <= 0f) return false;
            float floor = Mathf.Max(0.02f, h.def.minSeverity + 0.001f);
            if (h.Severity - drain <= floor) return KitHealth.Cure(h);
            h.Severity -= drain;
            return false;
        }

        /// <summary>Chance of removing a hediff without severity dynamics during <paramref name="ticks"/> at <paramref name="perDay"/> cures a day.</summary>
        public static float ChanceFor(float ticks, float perDay)
        {
            if (perDay <= 0f) return 0f;
            if (perDay >= InstantPerDay) return 1f;
            return KitHealth.Chance(ticks, 60000f / perDay);
        }
    }
}
