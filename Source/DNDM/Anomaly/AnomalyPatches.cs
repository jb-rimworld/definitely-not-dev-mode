using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    // Every patch: Prepare() skips it without Anomaly; the body first asks AnomalyModule.Works (which reads DNDMAreas.On).

    /// <summary>Absolute containment (Mk. III platform or a Warden on the map): no escape attempt, and no joining someone else's.
    /// -1 is vanilla's own "cannot escape" value (CaptivityTick and the join roll both skip it).</summary>
    [HarmonyPatch(typeof(ContainmentUtility), nameof(ContainmentUtility.InitiateEscapeMtbDays))]
    public static class Patch_DNDMNoEscape
    {
        static bool Prepare() => ModsConfig.AnomalyActive;

        static void Postfix(Pawn pawn, StringBuilder sb, ref float __result)
        {
            if (__result < 0f) return;
            if (!AnomalyModule.Works("HoldingPlatform") && !AnomalyModule.Works("Warden")) return;
            if (!AnomalyModule.HeldAbsolutely(pawn)) return;
            __result = -1f;
            if (sb != null) { sb.AppendLineIfNotEmpty(); sb.Append("  - " + "DNDM_Anomaly_EscapeNever".Translate()); }
        }
    }

    /// <summary>Absolute containment: activity of a held entity stays at zero, so nothing breaks out by going active (nociosphere and friends).</summary>
    [HarmonyPatch(typeof(CompActivity), nameof(CompActivity.SetActivity))]
    public static class Patch_DNDMNoActivity
    {
        static bool Prepare() => ModsConfig.AnomalyActive;

        static void Prefix(CompActivity __instance, ref float activity)
        {
            if (activity <= 0f || !(__instance.parent is Pawn p) || !(p.ParentHolder is Building_HoldingPlatform)) return;
            if (!AnomalyModule.Works("HoldingPlatform") && !AnomalyModule.Works("Warden")) return;
            if (AnomalyModule.HeldAbsolutely(p)) activity = 0f;
        }
    }

    /// <summary>Research Lectern: Anomaly knowledge from every study on the map x the strongest lectern's factor (the one choke point: StudyManager.StudyAnomaly).</summary>
    [HarmonyPatch(typeof(StudyManager), nameof(StudyManager.StudyAnomaly))]
    public static class Patch_DNDMLecternKnowledge
    {
        static bool Prepare() => ModsConfig.AnomalyActive;

        static void Prefix(Thing studiedThing, ref float knowledgeAmount)
        {
            if (knowledgeAmount <= 0f || !AnomalyModule.Works("ResearchLectern")) return;
            float f = AnomalyModule.LecternFactor(studiedThing?.MapHeld);
            if (f > 1f) knowledgeAmount *= f;
        }
    }

    /// <summary>Changing the tier of an occupied holding platform would eject the entity (DeSpawn ejects): refuse with a message instead.</summary>
    [HarmonyPatch(typeof(TierSwap), nameof(TierSwap.Swap))]
    public static class Patch_DNDMNoSwapOccupiedPlatform
    {
        static bool Prepare() => ModsConfig.AnomalyActive;

        static bool Prefix(Thing old, ref Thing __result)
        {
            if (old is Building_HoldingPlatform hp && hp.Occupied)
            {
                Messages.Message("DNDM_Anomaly_SwapOccupied".Translate(), hp, MessageTypeDefOf.RejectInput, false);
                __result = null;
                return false;
            }
            return true;
        }
    }
}
