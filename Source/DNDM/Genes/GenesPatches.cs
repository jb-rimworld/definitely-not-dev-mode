using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// NPC guard. Vanilla keeps genes with canGenerateInGeneSet=false / selectionWeight 0 out of every random roll, but one
    /// path hands the player's custom xenotypes (made at game start) to factionless NPCs:
    /// PawnGenerator.AdjustXenotypeForFactionlessPawn picks one of Current.Game.customXenotypeDatabase.customXenotypes.
    /// If that pick contains a Devil's gene, the pick is redone among the def xenotypes exactly like vanilla's else branch.
    /// Not gated by the area switch on purpose: genes that already exist must stay away from NPCs even when the area is off.
    /// Setting <see cref="GenesModule.npcGenes"/> (default off) allows it.
    /// </summary>
    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.AdjustXenotypeForFactionlessPawn))]
    public static class Patch_DNDMGenes_NoNpcCustomXenotypes
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(ref PawnGenerationRequest request, ref XenotypeDef xenotype)
        {
            var m = GenesModule.Instance;
            if (m == null || m.npcGenes) return;
            CustomXenotype cx = request.ForcedCustomXenotype;
            if (cx?.genes == null || !cx.genes.Any(GenesModule.IsDevilsGene)) return;
            request.ForcedCustomXenotype = null;
            xenotype = DefDatabase<XenotypeDef>.AllDefs.TryRandomElementByWeight(x => x.factionlessGenerationWeight, out XenotypeDef r) ? r : XenotypeDefOf.Baseliner;
        }
    }

    /// <summary>Gene assemblers linked to a Devil's Gene Bank Mk. III need no archite capsules (setting bankWaiveArchite).</summary>
    public static class DNDMGenesArchite
    {
        public static bool Waived(Building_GeneAssembler a)
        {
            var m = GenesModule.Instance;
            if (m == null || !m.bankWaiveArchite || a == null || m.banks[2] == null || !GenesModule.FamWorks(GenesModule.Fam.GeneBank)) return false;
            var linked = a.ConnectedFacilities;
            if (linked == null) return false;
            for (int i = 0; i < linked.Count; i++)
                if (linked[i].def == m.banks[2] && linked[i].Spawned && !linked[i].Destroyed) return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Building_GeneAssembler), nameof(Building_GeneAssembler.ArchitesRequiredNow), MethodType.Getter)]
    public static class Patch_DNDMGenes_ArchitesRequiredNow
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(Building_GeneAssembler __instance, ref int __result)
        {
            if (__result <= 0 || GenesModule.Instance == null) return;
            if (DNDMGenesArchite.Waived(__instance)) __result = 0;
        }
    }

    [HarmonyPatch(typeof(Dialog_CreateXenogerm), "ColonyHasEnoughArchites")]
    public static class Patch_DNDMGenes_ColonyHasEnoughArchites
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(Building_GeneAssembler ___geneAssembler, ref bool __result)
        {
            if (__result || GenesModule.Instance == null) return;
            if (DNDMGenesArchite.Waived(___geneAssembler)) __result = true;
        }
    }

    /// <summary>
    /// Devil's Immortality gene: vanilla asks for the Deathless gene by def (<c>HasActiveGene(GeneDefOf.Deathless)</c>: death check,
    /// regeneration coma, executions, surgery, alerts), so a gene that only shares its class would die like anyone else. This
    /// postfix answers "yes" for Deathless when the pawn has an active Devil's Immortality gene. Cheap: one reference compare first.
    /// Found by the in-game suite dndm.genes (a destroyed heart killed the pawn).
    /// </summary>
    [HarmonyPatch(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.HasActiveGene))]
    public static class Patch_DNDMGenes_ImmortalIsDeathless
    {
        static GeneDef immortal;
        static bool tried;

        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(Pawn_GeneTracker __instance, GeneDef geneDef, ref bool __result)
        {
            if (__result || geneDef == null || geneDef != GeneDefOf.Deathless) return;
            if (!tried) { tried = true; immortal = DefDatabase<GeneDef>.GetNamedSilentFail("DNDM_Gene_Immortal"); }
            if (immortal != null && __instance.HasActiveGene(immortal)) __result = true;
        }
    }

    /// <summary>Mechanitors carrying Devil's band command their mechs anywhere on their map (setting bandUnlimitedRange).</summary>
    [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.CanCommandTo))]
    public static class Patch_DNDMGenes_CommandRange
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(LocalTargetInfo target, Pawn ___pawn, ref bool __result)
        {
            var m = GenesModule.Instance;
            if (__result || m == null || !m.bandUnlimitedRange || m.bandHediff == null || ___pawn?.MapHeld == null) return;
            if (!target.Cell.InBounds(___pawn.MapHeld)) return;
            if (___pawn.health.hediffSet.GetFirstHediffOfDef(m.bandHediff) is Hediff_DNDMBand h && h.Bonus > 0) __result = true;
        }
    }
}
