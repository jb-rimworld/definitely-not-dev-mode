using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Power trader that switches itself on and stays on (0 W, never shown as "needs power"). For vanilla classes that read
    /// CompPowerTrader.PowerOn (gene bank container, growth vat). In a grid it draws nothing, so the grid never sheds it.
    /// </summary>
    public class CompDNDMFreePower : CompPowerTrader
    {
        void EnsureOn()
        {
            if (!PowerOn && parent.Spawned && FlickUtility.WantsToBeOn(parent) && !parent.IsBrokenDown()) PowerOn = true;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            EnsureOn();
        }

        public override void CompTick() { base.CompTick(); EnsureOn(); }
        public override void CompTickRare() { base.CompTickRare(); EnsureOn(); }
        public override string CompInspectStringExtra() => null;
    }

    /// <summary>
    /// Genepack container of the Devil's Gene Bank. A tier change destroys the building with WillReplace, and vanilla
    /// destroys the contents then (ClearAndDestroyContents); this comp hands the packs to the new tier instead.
    /// </summary>
    public class CompDNDMGeneBank : CompGenepackContainer, IKitTierState
    {
        List<Thing> handOver;

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            if (mode == DestroyMode.WillReplace && innerContainer != null && innerContainer.Count > 0)
            {
                handOver = innerContainer.ToList();
                innerContainer.Clear(); // removes without destroying
            }
            base.PostDestroy(mode, previousMap);
        }

        public void CopyTierStateFrom(ThingComp other)
        {
            if (!(other is CompDNDMGeneBank old) || old.handOver == null) return;
            autoLoad = old.autoLoad;
            foreach (Thing t in old.handOver)
            {
                if (t == null || t.Destroyed) continue;
                if (!innerContainer.TryAdd(t) && parent.Map != null) GenPlace.TryPlaceThing(t, parent.Position, parent.Map, ThingPlaceMode.Near);
            }
            old.handOver = null;
        }
    }

    // ================================================================ Gene Printer
    public class Building_DNDMGenePrinter : Building
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;
            yield return DNDMAreas.Gate(new Command_Action
            {
                defaultLabel = "DNDM_Genes_Print".Translate(),
                defaultDesc = "DNDM_Genes_Print_Desc".Translate(),
                icon = def.uiIcon,
                action = () => Find.WindowStack.Add(new Dialog_DNDMPick("DNDM_Genes_PickGene".Translate(), GeneOptions(), keepOpen: true))
            }, this);
        }

        List<Dialog_DNDMPick.Option> GeneOptions()
        {
            var m = GenesModule.Instance;
            var list = new List<Dialog_DNDMPick.Option>();
            foreach (GeneDef g in DefDatabase<GeneDef>.AllDefsListForReading)
            {
                if (g.endogeneCategory == EndogeneCategory.Melanin) continue;
                bool devil = GenesModule.IsDevilsGene(g);
                if (devil && m != null && !m.printerDevils) continue;
                if (g.biostatArc > 0 && m != null && !m.printerArchite) continue;
                GeneDef gene = g;
                string cat = g.displayCategory?.LabelCap ?? "";
                list.Add(new Dialog_DNDMPick.Option
                {
                    label = g.LabelCap + (g.biostatArc > 0 ? "DNDM_Genes_ArchiteTag".Translate().Resolve() : ""),
                    sub = cat,
                    sortKey = (devil ? "0" : "1") + cat + "|" + g.label,
                    tip = g.DescriptionFull,
                    icon = g.Icon,
                    iconColor = g.IconColor,
                    action = () => Print(gene)
                });
            }
            return list.OrderBy(o => o.sortKey).ToList();
        }

        void Print(GeneDef gene)
        {
            if (!Spawned || !GenesModule.FamWorks(GenesModule.Fam.GenePrinter)) return;
            var pack = (Genepack)ThingMaker.MakeThing(ThingDefOf.Genepack);
            pack.Initialize(new List<GeneDef> { gene });
            var m = GenesModule.Instance;
            CompGenepackContainer into = null;
            if (m == null || m.printerIntoBank)
            {
                float r = m?.printerBankRange ?? 20f;
                into = Map.listerThings.ThingsInGroup(ThingRequestGroup.GenepackHolder)
                    .Where(t => t.Faction == Faction.OfPlayer && t.Position.DistanceTo(Position) <= r)
                    .OrderBy(t => t.Position.DistanceToSquared(Position))
                    .Select(t => t.TryGetComp<CompGenepackContainer>())
                    .FirstOrDefault(c => c != null && c.innerContainer != null && !c.Full);
            }
            if (into != null && into.innerContainer.TryAdd(pack))
                Messages.Message("DNDM_Genes_PrintedInto".Translate(gene.LabelCap, into.parent.LabelShort), into.parent, MessageTypeDefOf.SilentInput, false);
            else if (GenPlace.TryPlaceThing(pack, Position, Map, ThingPlaceMode.Near))
                Messages.Message("DNDM_Genes_Printed".Translate(gene.LabelCap), pack, MessageTypeDefOf.SilentInput, false);
        }
    }

    // ================================================================ Xenogerm Implanter
    public class Building_DNDMImplanter : Building
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;
            yield return DNDMAreas.Gate(new Command_Action
            {
                defaultLabel = "DNDM_Genes_Implant".Translate(),
                defaultDesc = "DNDM_Genes_Implant_Desc".Translate(),
                icon = def.uiIcon,
                action = ChooseXenogerm
            }, this);
        }

        static bool Receiver(Pawn p) => p.RaceProps.Humanlike && p.genes != null && !p.Dead
            && (p.Faction == Faction.OfPlayer || p.IsPrisonerOfColony || p.IsSlaveOfColony);

        void ChooseXenogerm()
        {
            if (!Spawned) return;
            var germs = Map.listerThings.ThingsOfDef(ThingDefOf.Xenogerm).OfType<Xenogerm>()
                .Where(x => x.Spawned && !x.Position.Fogged(Map) && x.GeneSet != null).ToList();
            if (germs.Count == 0) { Messages.Message("DNDM_Genes_NoXenogerm".Translate(), this, MessageTypeDefOf.RejectInput, false); return; }
            var opts = germs.Select(x => new FloatMenuOption(x.LabelCap, () => ChoosePawn(x))).ToList();
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        void ChoosePawn(Xenogerm germ)
        {
            var pawns = Map.mapPawns.AllPawnsSpawned.Where(Receiver).ToList();
            if (pawns.Count == 0) { Messages.Message("DNDM_Genes_NoReceiver".Translate(), this, MessageTypeDefOf.RejectInput, false); return; }
            var opts = pawns.Select(p => new FloatMenuOption(p.LabelShortCap, () => Implant(p, germ))).ToList();
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        void Implant(Pawn p, Xenogerm germ)
        {
            if (germ == null || germ.Destroyed || p == null || p.Dead || p.genes == null) return;
            GeneUtility.ImplantXenogermItem(p, germ);
            ClearComa(p);
            string name = germ.LabelCap;
            germ.Destroy();
            Messages.Message("DNDM_Genes_Implanted".Translate(p.LabelShortCap, name), p, MessageTypeDefOf.PositiveEvent, false);
        }

        public static void ClearComa(Pawn p)
        {
            foreach (HediffDef h in new[] { HediffDefOf.XenogermReplicating, HediffDefOf.XenogerminationComa })
            {
                Hediff x = h != null ? p.health.hediffSet.GetFirstHediffOfDef(h) : null;
                if (x != null) p.health.RemoveHediff(x);
            }
        }

        public override void TickRare()
        {
            base.TickRare();
            var m = GenesModule.Instance;
            if (m == null || !m.implanterAura || !Spawned || Faction != Faction.OfPlayer || !GenesModule.FamWorks(GenesModule.Fam.Implanter)) return;
            float r2 = m.implanterRadius * m.implanterRadius;
            var pawns = Map.mapPawns.AllPawnsSpawned;
            for (int i = pawns.Count - 1; i >= 0; i--)
            {
                Pawn p = pawns[i];
                if (Receiver(p) && p.Position.DistanceToSquared(Position) <= r2) ClearComa(p);
            }
        }
    }

    // ================================================================ Growth Vat
    /// <summary>
    /// Vanilla growth vat with extra speed: every 250 ticks the occupant gets (factor - 1) x the vanilla age gain on top
    /// (vanilla: 20 age ticks per tick x GrowthVatOccupantSpeed), an embryo's birth tick moves closer by the same factor.
    /// Speed tier is per vat (gizmo), so changing it never touches the occupant. With "no upkeep" the vat keeps its own
    /// power on (CompDNDMFreePower) and its nutrition topped up. Vat learning keeps up with the speed: the VatLearning hediff
    /// gets (factor - 1) x its vanilla growth on top, so a child grown at x10 learns as much per year of age as in a vanilla vat.
    /// With "switched-off areas also stop" the extra speed stops; the upkeep stays (a stopped vat must never starve its occupant).
    /// </summary>
    public class Building_DNDMGrowthVat : Building_GrowthVat
    {
        public int speedTier = 2;
        static readonly AccessTools.FieldRef<Building_GrowthVat, float> Nutrition = AccessTools.FieldRefAccess<Building_GrowthVat, float>("containedNutrition");

        protected override void Tick()
        {
            var m = GenesModule.Instance;
            if (m == null || m.vatNoUpkeep)
            {
                if (Nutrition(this) < 5f) Nutrition(this) = 10f;
            }
            base.Tick();
            if (!Spawned || !Working || !this.IsHashIntervalTick(250) || !GenesModule.FamWorks(GenesModule.Fam.GrowthVat)) return;
            float extra = GenesModule.VatFactor(speedTier) - 1f;
            if (extra <= 0f) return;
            Pawn p = SelectedPawn;
            if (p != null && innerContainer.Contains(p))
            {
                float left = (18f - p.ageTracker.AgeBiologicalYearsFloat) * GenDate.TicksPerYear;
                if (left <= 0f) return;
                float ticks = 20f * p.GetStatValue(StatDefOf.GrowthVatOccupantSpeed) * extra * 250f;
                float given = Mathf.Min(ticks, left + 1f);
                p.ageTracker.Notify_TickedInGrowthVat(Mathf.Max(1, Mathf.RoundToInt(given)));
                LearnFaster(p, extra * (ticks > 0f ? given / ticks : 1f));
            }
            else if (selectedEmbryo != null)
            {
                startTick -= Mathf.RoundToInt(extra * 250f);
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;
            yield return new Command_Action
            {
                defaultLabel = "DNDM_Genes_VatSpeed".Translate(KitTiers.Roman(speedTier), GenesModule.VatFactor(speedTier).ToString("0.#")),
                defaultDesc = "DNDM_Genes_VatSpeed_Desc".Translate(),
                icon = def.uiIcon,
                action = () => speedTier = speedTier % 3 + 1
            };
        }

        /// <summary>Extra vat learning for <paramref name="extra"/> x 250 vanilla ticks (vanilla: severity per day, a skill lesson at max severity).</summary>
        static void LearnFaster(Pawn p, float extra)
        {
            if (extra <= 0f || HediffDefOf.VatLearning == null) return;
            if (!(p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.VatLearning) is Hediff_VatLearning h)) return;
            float perDay = h.def.CompProps<HediffCompProperties_SeverityPerDay>()?.severityPerDay ?? 0f;
            if (perDay <= 0f) return;
            float add = perDay * 250f / GenDate.TicksPerDay * extra;
            for (int guard = 0; add > 0f && guard < 50; guard++)
            {
                float room = h.def.maxSeverity - h.Severity;
                if (add < room) { h.Severity += add; break; }
                add -= Mathf.Max(0f, room);
                h.Learn();   // vanilla: one skill lesson, severity back to the start
            }
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string line = "DNDM_Genes_VatSpeed".Translate(KitTiers.Roman(speedTier), GenesModule.VatFactor(speedTier).ToString("0.#"));
            return s.NullOrEmpty() ? line : s + "\n" + line;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref speedTier, "DNDM_speedTier", 2);
            if (speedTier < 1 || speedTier > 3) speedTier = 2;
        }
    }

    // ================================================================ hunger gene + hediff
    public class DNDMGeneHunger : DefModExtension
    {
        public List<float> factors;
    }

    /// <summary>Devil's stomach gene: keeps the hunger hediff on the pawn (hunger has no stat in 1.7).</summary>
    public class Gene_DNDMHunger : Gene
    {
        public override void PostAdd()
        {
            base.PostAdd();
            Ensure();
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(2500, delta)) Ensure();
        }

        void Ensure()
        {
            HediffDef h = GenesModule.Instance?.hungerHediff;
            if (h == null || pawn?.health?.hediffSet == null || !Active) return;
            if (pawn.health.hediffSet.GetFirstHediffOfDef(h) == null) pawn.health.AddHediff(h);
        }
    }

    public class Hediff_DNDMHunger : Hediff
    {
        int tier;
        HediffStage stage;

        public override bool ShouldRemove => tier <= 0;
        public override string LabelInBrackets => tier > 0 ? "Mk. " + KitTiers.Roman(tier) : null;

        public override HediffStage CurStage
        {
            get
            {
                if (stage == null && tier > 0)
                {
                    var f = def.GetModExtension<DNDMGeneHunger>()?.factors;
                    float v = f != null && f.Count >= tier ? f[tier - 1] : 1f;
                    stage = new HediffStage { hungerRateFactor = v };
                }
                return stage;
            }
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            Recache();
        }

        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            if (pawn.IsHashIntervalTick(250, delta)) Recache();
        }

        void Recache()
        {
            int best = 0;
            var genes = pawn.genes?.GenesListForReading;
            if (genes != null)
                for (int i = 0; i < genes.Count; i++)
                    if (genes[i] is Gene_DNDMHunger && genes[i].Active) best = Math.Max(best, GenesModule.TierOf(genes[i].def));
            if (best != tier) { tier = best; stage = null; }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tier, "tier", 0);
        }
    }

    // ================================================================ mood gene
    public class ThoughtWorker_DNDMGeneMood : ThoughtWorker
    {
        static List<GeneDef> moodGenes;

        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p.genes == null) return ThoughtState.Inactive;
            moodGenes ??= DefDatabase<GeneDef>.AllDefsListForReading.Where(g => g.defName.StartsWith("DNDM_Gene_Mood_")).ToList();
            int best = 0;
            for (int i = 0; i < moodGenes.Count; i++)
                if (p.genes.HasActiveGene(moodGenes[i])) best = Math.Max(best, GenesModule.TierOf(moodGenes[i]));
            return best > 0 ? ThoughtState.ActiveAtStage(Mathf.Min(best, def.stages.Count) - 1) : ThoughtState.Inactive;
        }
    }
}
