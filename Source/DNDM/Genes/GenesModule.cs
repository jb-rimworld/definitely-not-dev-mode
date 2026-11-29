using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Area "Genes" (Biotech only): the Devil's Gene Lab (Gene Printer, Gene Bank Mk. I-III, Xenogerm Implanter, Growth Vat)
    /// and the Devil's Mech Bay (Band Node Mk. I-III, Gestator, Recharger Mk. I-III), plus 55 Devil's genes
    /// (Areas/Genes/Defs/Genes_DevilsGenes.xml, written by tools/defgen/genes.py).
    ///
    /// Defs load only with Biotech (LoadFolders condition), and the module is only registered when Biotech is active.
    /// Devil's genes never reach NPCs: vanilla's own exclusion flags (selectionWeight 0, canGenerateInGeneSet false) keep them
    /// out of random genepacks, traders, quests and appearance rolls, and <see cref="Patch_DNDMGenes_NoNpcCustomXenotypes"/>
    /// closes the one code path that hands player-made custom xenotypes to factionless NPCs.
    /// No settings UI here (the shared settings kit draws the fields below); every field has a Scribe line.
    /// </summary>
    public sealed class GenesModule : DNDMModule, IDNDMRestorable
    {
        public static GenesModule Instance;

        /// <summary>MechCore (2.2): the Devil's Core of the Devil's Mechs (no building of its own; made by the Gestator, <see cref="DevilsCore"/>).</summary>
        public enum Fam { GenePrinter = 0, GeneBank = 1, Implanter = 2, GrowthVat = 3, BandNode = 4, Gestator = 5, Recharger = 6, MechCore = 7 }
        public const int FamCount = 8;
        public static readonly string[] FamName = { "GenePrinter", "GeneBank", "Implanter", "GrowthVat", "BandNode", "Gestator", "Recharger", "MechCore" };
        static readonly string[] Roman = { "I", "II", "III" };

        public override string Id => "Genes";
        public override int Order => 1000;
        public override bool Available => ModsConfig.BiotechActive;
        /// <summary>After Hospitality (10) in the Devil's tab.</summary>
        public override int ArchitectSection => 11;

        // ---------------- settings (per family switch + numbers) ----------------
        public bool[] on = { true, true, true, true, true, true, true, true };

        /// <summary>Printer lists archite genes (no capsules needed for printing).</summary>
        public bool printerArchite = true;
        /// <summary>Printer lists the Devil's genes.</summary>
        public bool printerDevils = true;
        /// <summary>Printed packs go straight into a gene bank with room within <see cref="printerBankRange"/> cells.</summary>
        public bool printerIntoBank = true;
        public float printerBankRange = 20f;

        public int[] bankCapacity = { 20, 100, 1000 };
        public int[] bankComplexity = { 25, 100, 999 };
        /// <summary>Gene assemblers linked to a Devil's Gene Bank Mk. III need no archite capsules.</summary>
        public bool bankWaiveArchite = true;

        public float implanterRadius = 8f;
        /// <summary>Implanter also ends xenogermination comas and gene regrowing of player pawns in range.</summary>
        public bool implanterAura = true;

        /// <summary>Vat needs no power and no food.</summary>
        public bool vatNoUpkeep = true;

        public int[] bandBonus = { 20, 100, 1000 };
        /// <summary>Mechanitors with Devil's band command their mechs anywhere on the map.</summary>
        public bool bandUnlimitedRange = true;

        /// <summary>Gestator offers every mech, researched or not.</summary>
        public bool gestatorAnyResearch = true;

        /// <summary>Recharger radius per tier; 999 or more = the whole map.</summary>
        public float[] rechargerRadius = { 8f, 20f, 999f };

        // Devil's Mechs (family MechCore): a mech with a Devil's Core needs no mechanitor
        /// <summary>Devil's mechs take no damage (stage IncomingDamageFactor x0).</summary>
        public bool mechInvincible = true;
        /// <summary>Devil's mechs use no energy (stage MechEnergyUsageFactor x0, energy topped up every 250 ticks).</summary>
        public bool mechNoEnergy = true;
        /// <summary>Devil's mechs may do every job any mech race does, not only their own race's.</summary>
        public bool mechAllWork = true;
        public float[] mechWorkSpeed = { 2f, 4f, 8f };
        public float[] mechMoveBonus = { 1f, 3f, 6f };
        /// <summary>Wound severity a Devil's Core heals every 250 ticks.</summary>
        public float mechHealPerPulse = 5f;

        /// <summary>Off (default): factionless NPCs never get a player custom xenotype that contains a Devil's gene.</summary>
        public bool npcGenes = false;

        // ---------------- defs ----------------
        public ThingDef printer, implanter, vat, gestator;
        public readonly ThingDef[] banks = new ThingDef[3], bands = new ThingDef[3], rechargers = new ThingDef[3];
        public HediffDef bandHediff, hungerHediff;

        public GenesModule() { Instance = this; }

        public static float VatFactor(int tier) => Mathf.Max(1f, DNDMMod.Settings?.Tier(tier) ?? (tier == 1 ? 3f : tier == 2 ? 10f : 100f));
        public int BankCapacity(int tier) => Mathf.Clamp(bankCapacity[tier - 1], 1, 100000);
        public int BankComplexity(int tier) => Mathf.Clamp(bankComplexity[tier - 1], 0, 100000);
        public int BandBonus(int tier) => Mathf.Clamp(bandBonus[tier - 1], 0, 100000);
        public float RechargerRadius(int tier) => Mathf.Clamp(rechargerRadius[tier - 1], 1f, 999f);
        public static bool WholeMap(float r) => r >= 999f;

        public bool FamOn(Fam f) => DNDMAreas.On("Genes/" + FamName[(int)f]);
        /// <summary>Standing buildings of the family act (on, or off with standing ones kept working: the global switch-off rule).</summary>
        public static bool FamWorks(Fam f) => DNDMAreas.Works("Genes/" + FamName[(int)f]);

        public static int TierOf(Def d) => d?.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
        public static bool IsDevilsGene(GeneDef g) => g?.GetModExtension<DNDMDefExtension>()?.category == "Genes";

        // ---------------- save ----------------

        // ---------------- defs ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            printer = Get("DNDM_Genes_GenePrinter");
            implanter = Get("DNDM_Genes_Implanter");
            vat = Get("DNDM_Genes_GrowthVat");
            gestator = Get("DNDM_Mechs_Gestator");
            for (int t = 0; t < 3; t++)
            {
                banks[t] = Get("DNDM_Genes_GeneBank_Mk" + Roman[t]);
                bands[t] = Get("DNDM_Mechs_BandNode_Mk" + Roman[t]);
                rechargers[t] = Get("DNDM_Mechs_Recharger_Mk" + Roman[t]);
            }
            bandHediff = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_Mechs_DevilsBand");
            hungerHediff = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_Genes_DevilsStomach");
            DevilsCore.Def = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_Mechs_DevilsCore");
            if (DevilsCore.Def == null) DNDMLog.Warn("Genes: hediff DNDM_Mechs_DevilsCore not found (Devil's Mechs stay off).");
            if (bandHediff == null || hungerHediff == null) DNDMLog.Warn("Genes: a hediff def is missing (band or stomach).");
        }

        static ThingDef Get(string n)
        {
            ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
            if (d == null) DNDMLog.Warn("Genes: def " + n + " not found.");
            return d;
        }

        public override void Apply()
        {
            Instance = this;
            if (printer == null && banks[0] == null) OnDefsLoaded();
            Clamp();
            for (int t = 1; t <= 3; t++)
            {
                ThingDef b = banks[t - 1];
                if (b != null)
                {
                    var gp = b.GetCompProperties<CompProperties_GenepackContainer>();
                    if (gp != null) gp.maxCapacity = BankCapacity(t);
                    b.SetStatBaseValue(StatDefOf.GeneticComplexityIncrease, BankComplexity(t));
                }
                ThingDef r = rechargers[t - 1];
                if (r != null) r.specialDisplayRadius = WholeMap(RechargerRadius(t)) ? 0f : RechargerRadius(t);
            }
            if (implanter != null) implanter.specialDisplayRadius = implanterAura ? implanterRadius : 0f;
            StatDefOf.GeneticComplexityIncrease?.Worker?.TryClearCache();
            DevilsCore.Reset();
            UpdateTexts();
        }

        /// <summary>
        /// The area stopped (off with "switched-off areas also stop what stands"): no Apply runs then, so the Devil's Cores would keep the
        /// stage they cached (invincible, energy-free, fast) while the patches already treat the mechs as uncontrolled. The cores rebuild
        /// their stage (empty while the family does not work) and the mechs their allowed work types.
        /// </summary>
        public void RestoreVanilla()
        {
            Instance = this;
            DevilsCore.Reset();
        }

        void Clamp()
        {
            printerBankRange = Mathf.Clamp(printerBankRange, 1f, 200f);
            implanterRadius = Mathf.Clamp(implanterRadius, 1f, 50f);
            for (int i = 0; i < 3; i++)
            {
                bankCapacity[i] = Mathf.Clamp(bankCapacity[i], 1, 100000);
                bankComplexity[i] = Mathf.Clamp(bankComplexity[i], 0, 100000);
                bandBonus[i] = Mathf.Clamp(bandBonus[i], 0, 100000);
                rechargerRadius[i] = Mathf.Clamp(rechargerRadius[i], 1f, 999f);
                mechWorkSpeed[i] = Mathf.Clamp(mechWorkSpeed[i], 0.1f, 1000f);
                mechMoveBonus[i] = Mathf.Clamp(mechMoveBonus[i], 0f, 100f);
            }
            mechHealPerPulse = Mathf.Clamp(mechHealPerPulse, 0f, 1000f);
        }

        // ---------------- areas ----------------
        public override string SubAreaOf(Def d)
        {
            if (!(d is ThingDef td)) return null;
            if (td == printer) return FamName[(int)Fam.GenePrinter];
            if (td == implanter) return FamName[(int)Fam.Implanter];
            if (td == vat) return FamName[(int)Fam.GrowthVat];
            if (td == gestator) return FamName[(int)Fam.Gestator];
            if (Array.IndexOf(banks, td) >= 0) return FamName[(int)Fam.GeneBank];
            if (Array.IndexOf(bands, td) >= 0) return FamName[(int)Fam.BandNode];
            if (Array.IndexOf(rechargers, td) >= 0) return FamName[(int)Fam.Recharger];
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(FamName, sub);
            return i < 0 || on[i];
        }

        // ---------------- texts (numbers from the live settings / defs) ----------------
        void UpdateTexts()
        {
            if (printer != null)
            {
                string s = "DNDM_Genes_Desc_GenePrinter".Translate().Resolve();
                if (printerArchite) s += " " + "DNDM_Genes_Desc_GenePrinterArchite".Translate().Resolve();
                if (printerIntoBank) s += " " + "DNDM_Genes_Desc_GenePrinterBank".Translate(printerBankRange.ToString("0")).Resolve();
                SetDesc(printer, s);
            }
            for (int t = 1; t <= 3; t++)
            {
                ThingDef b = banks[t - 1];
                if (b != null)
                {
                    float dist = b.GetCompProperties<CompProperties_Facility>()?.maxDistance ?? 0f;
                    string s = "DNDM_Genes_Desc_GeneBank".Translate(BankCapacity(t), BankComplexity(t), dist.ToString("0.#")).Resolve();
                    if (t == 3 && bankWaiveArchite) s += " " + "DNDM_Genes_Desc_GeneBankArchite".Translate().Resolve();
                    SetDesc(b, s);
                }
                ThingDef n = bands[t - 1];
                if (n != null)
                {
                    string s = "DNDM_Genes_Desc_BandNode".Translate(BandBonus(t)).Resolve();
                    if (bandUnlimitedRange) s += " " + "DNDM_Genes_Desc_BandNodeRange".Translate().Resolve();
                    SetDesc(n, s + " " + "DNDM_Genes_Desc_BandNodeWarn".Translate().Resolve());
                }
                ThingDef r = rechargers[t - 1];
                if (r != null)
                {
                    float rad = RechargerRadius(t);
                    SetDesc(r, WholeMap(rad) ? "DNDM_Genes_Desc_RechargerMap".Translate().Resolve()
                                             : "DNDM_Genes_Desc_Recharger".Translate(rad.ToString("0")).Resolve());
                }
            }
            if (implanter != null)
            {
                string s = "DNDM_Genes_Desc_Implanter".Translate().Resolve();
                if (implanterAura) s += " " + "DNDM_Genes_Desc_ImplanterAura".Translate(implanterRadius.ToString("0")).Resolve();
                SetDesc(implanter, s);
            }
            if (vat != null)
            {
                string s = "DNDM_Genes_Desc_GrowthVat".Translate(VatFactor(1).ToString("0.#"), VatFactor(2).ToString("0.#"), VatFactor(3).ToString("0.#")).Resolve();
                if (vatNoUpkeep) s += " " + "DNDM_Genes_Desc_GrowthVatFree".Translate().Resolve();
                SetDesc(vat, s);
            }
            if (gestator != null)
            {
                string s = "DNDM_Genes_Desc_Gestator".Translate().Resolve();
                if (gestatorAnyResearch) s += " " + "DNDM_Genes_Desc_GestatorAll".Translate().Resolve();
                if (DevilsCore.Def != null && FamOn(Fam.MechCore)) s += " " + "DNDM_Genes_Desc_GestatorCore".Translate().Resolve();
                SetDesc(gestator, s);
            }
        }

        static AccessTools_DescCache cache;

        static void SetDesc(ThingDef d, string desc)
        {
            d.description = desc;
            (cache ??= new AccessTools_DescCache()).Clear(d);
        }
    }

    /// <summary>ThingDef caches its info card text in a private field (same reset as the Extras module).</summary>
    sealed class AccessTools_DescCache
    {
        readonly HarmonyLib.AccessTools.FieldRef<ThingDef, string> field;

        public AccessTools_DescCache()
        {
            try
            {
                if (HarmonyLib.AccessTools.Field(typeof(ThingDef), "descriptionDetailedCached") != null)
                    field = HarmonyLib.AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached");
            }
            catch (Exception e) { DNDMLog.Warn("Genes: description cache not found (" + e.Message + ")."); }
        }

        public void Clear(ThingDef d)
        {
            if (d == null) return;
            d.ClearCachedData();
            if (field != null) field(d) = null;
            if (d.blueprintDef != null) d.blueprintDef.ClearCachedData();
            if (d.frameDef != null) d.frameDef.ClearCachedData();
        }
    }
}
