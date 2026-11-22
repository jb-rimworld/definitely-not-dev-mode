using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace DNDM
{
    /// <summary>
    /// A production bill that remembers WHAT to replicate (thing, stuff, quality, amount per run).
    /// Works with the vanilla bill machinery (repeat count, forever, "do until you have X", store modes, pawn restriction).
    /// </summary>
    public class Bill_DNDMReplicate : Bill_Production
    {
        public ThingDef targetDef;
        public ThingDef stuffDef;
        public int amount = 1;
        public QualityCategory quality = QualityCategory.Normal;

        /// <summary>Set by the GenRecipe prefix when it produced this iteration's things (else the fallback spawns them).</summary>
        [Unsaved] internal bool producedThisIteration;
        [Unsaved] string cachedLabel;
        [Unsaved] int cachedLabelVersion = -1;

        public Bill_DNDMReplicate() { }

        public Bill_DNDMReplicate(RecipeDef recipe, Precept_ThingStyle precept = null) : base(recipe, precept)
        {
            quality = ReplicatorModule.S.defaultQuality;
        }

        public bool HasTarget => targetDef != null;

        public void SetTarget(ThingDef def, ThingDef stuff, int count, QualityCategory q)
        {
            targetDef = def;
            stuffDef = def != null && def.MadeFromStuff ? (stuff ?? GenStuff.DefaultStuffFor(def)) : null;
            amount = Mathf.Clamp(count, 1, ReplicatorModule.HardMaxAmount);
            quality = q;
            cachedLabel = null;
        }

        public int EffectiveAmount
        {
            get
            {
                var m = ReplicatorModule.S;
                int n = Mathf.Clamp(amount, 1, m.maxAmount);
                if (targetDef != null && !(targetDef.stackLimit > 1 && targetDef.category == ThingCategory.Item)) n = Mathf.Min(n, m.maxSeparate);
                return Mathf.Max(1, n);
            }
        }

        /// <summary>
        /// Amount for the run that is finishing now. In "do until you have X" mode only the missing part is made
        /// (at least 1, at most <see cref="EffectiveAmount"/>), so 10,000 per run does not overshoot a target of 50.
        /// </summary>
        public int AmountThisRun()
        {
            int n = EffectiveAmount;
            try
            {
                if (repeatMode == BillRepeatModeDefOf.TargetCount && Map != null && recipe?.WorkerCounter != null
                    && recipe.WorkerCounter.CanCountProducts(this))
                {
                    // exact count: the colony resource counter is only refreshed every few seconds, and with
                    // 10,000 per run (Deep Stack & co.) a stale number overshoots by a whole run
                    int missing = targetCount - recipe.WorkerCounter.CountProducts(this);
                    // 0 is allowed: a second pawn may have started a run while the first one was still carrying its stack
                    n = Mathf.Clamp(missing, 0, n);
                }
            }
            catch (Exception e) { DNDMLog.Warn("Replicator: target count check failed: " + e.Message); }
            return n;
        }

        public QualityCategory EffectiveQuality => ReplicatorModule.S.allowQualityChoice ? quality : ReplicatorModule.S.defaultQuality;

        public override string Label
        {
            get
            {
                if (targetDef == null) return "DNDM_Replicator_BillLabelEmpty".Translate();
                if (cachedLabel == null || cachedLabelVersion != ReplicatorCatalog.Version)
                {
                    cachedLabelVersion = ReplicatorCatalog.Version;
                    string thing = GenLabel.ThingLabel(targetDef, stuffDef);
                    if (targetDef.HasComp(typeof(CompQuality))) thing += " (" + EffectiveQuality.GetLabel() + ")";
                    cachedLabel = "DNDM_Replicator_BillLabel".Translate(EffectiveAmount.ToString("N0"), thing);
                }
                return cachedLabel;
            }
        }

        public override bool ShouldDoNow()
        {
            if (targetDef == null) return false;
            return base.ShouldDoNow();
        }

        public override float GetWorkAmount(Thing thing = null)
        {
            var m = ReplicatorModule.S;
            if (m.workPerSilver <= 0f || targetDef == null) return 1f;
            float work = 1f;
            try
            {
                float value = targetDef.GetStatValueAbstract(StatDefOf.MarketValue, stuffDef);
                work = m.workPerSilver * Mathf.Max(0f, value) * AmountThisRun();
            }
            catch (Exception e) { DNDMLog.Warn("Replicator: work amount for " + targetDef.defName + ": " + e.Message); }
            int tier = (billStack?.billGiver as Thing)?.def?.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
            work /= Mathf.Max(0.01f, DNDMMod.Settings?.Tier(tier) ?? 1f);
            return Mathf.Max(1f, work);
        }

        public override void Notify_IterationCompleted(Pawn billDoer, List<Thing> ingredients)
        {
            if (!producedThisIteration && targetDef != null && billDoer != null && billDoer.Map != null)
            {
                // Fallback (GenRecipe patch missing/inlined): spawn next to the bill doer, haulers take it from there.
                foreach (var t in ReplicatorProduction.Make(this, billDoer))
                {
                    if (!GenPlace.TryPlaceThing(t, billDoer.Position, billDoer.Map, ThingPlaceMode.Near))
                        DNDMLog.Warn("Replicator: could not place " + t);
                }
            }
            producedThisIteration = false;
            base.Notify_IterationCompleted(billDoer, ingredients);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref targetDef, "dndmTarget");
            Scribe_Defs.Look(ref stuffDef, "dndmStuff");
            Scribe_Values.Look(ref amount, "dndmAmount", 1);
            Scribe_Values.Look(ref quality, "dndmQuality", QualityCategory.Normal);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                amount = Mathf.Clamp(amount, 1, ReplicatorModule.HardMaxAmount);
                if (targetDef != null && !targetDef.MadeFromStuff) stuffDef = null;
                if (targetDef != null && targetDef.MadeFromStuff && stuffDef == null) stuffDef = GenStuff.DefaultStuffFor(targetDef);
                cachedLabel = null;
            }
        }

        public override Bill Clone()
        {
            var b = (Bill_DNDMReplicate)base.Clone();
            b.targetDef = targetDef;
            b.stuffDef = stuffDef;
            b.amount = amount;
            b.quality = quality;
            return b;
        }

        protected override void DoConfigInterface(Rect baseRect, Color baseColor)
        {
            base.DoConfigInterface(baseRect, baseColor);
            // Item icon + click-on-label to change what this bill replicates.
            // icon in the second row next to the counter: the first row's right side belongs to vanilla and other mods' buttons
            var icon = new Rect(Mathf.Max(120f, baseRect.width - 250f), 28f, 22f, 22f);
            if (targetDef != null)
            {
                Widgets.ThingIcon(icon, targetDef, stuffDef);
                if (Mouse.IsOver(icon)) TooltipHandler.TipRegion(icon, "DNDM_Replicator_ChangeTip".Translate());
                if (Widgets.ButtonInvisible(icon) && billStack != null)
                {
                    SoundDefOf.Click.PlayOneShotOnCamera();
                    Find.WindowStack.Add(new Dialog_DNDMReplicate(billStack, this));
                }
            }
            var hot = new Rect(26f, 0f, Mathf.Max(40f, baseRect.width - 150f), 26f);
            if (Mouse.IsOver(hot))
            {
                Widgets.DrawHighlight(hot);
                TooltipHandler.TipRegion(hot, "DNDM_Replicator_ChangeTip".Translate());
            }
            if (Widgets.ButtonInvisible(hot) && billStack != null)
            {
                SoundDefOf.Click.PlayOneShotOnCamera();
                Find.WindowStack.Add(new Dialog_DNDMReplicate(billStack, this));
            }
        }

        public override string ToString() => base.ToString() + " -> " + (targetDef?.defName ?? "nothing") + " x" + amount;
    }

    /// <summary>Makes TargetCount ("do until you have X") work for the generic recipe by counting the bill's target.</summary>
    public class RecipeWorkerCounter_DNDMReplicate : RecipeWorkerCounter
    {

        public override bool CanCountProducts(Bill_Production bill) => bill is Bill_DNDMReplicate r && r.targetDef != null;

        public override int CountProducts(Bill_Production bill)
        {
            if (!(bill is Bill_DNDMReplicate r) || r.targetDef == null || bill.Map == null) return 0;
            var def = r.targetDef;
            var map = bill.Map;
            try
            {
                // Always an exact count (no map.resourceCounter shortcut): that counter is refreshed only every few
                // seconds, and with 10,000 per run (Deep Stack & co.) a stale number overshoots by whole runs.
                int n = 0;
                var include = bill.GetIncludeSlotGroup();
                if (include != null)
                {
                    foreach (var t in include.HeldThings)
                    {
                        var inner = t.GetInnerIfMinified();
                        if (inner != null && CountValidThing(inner, bill, def)) n += inner.stackCount;
                    }
                }
                else
                {
                    var list = map.listerThings.ThingsOfDef(def);
                    for (int i = 0; i < list.Count; i++)
                        if (CountValidThing(list[i], bill, def)) n += list[i].stackCount;
                    if (def.Minifiable)
                    {
                        var mins = map.listerThings.ThingsInGroup(ThingRequestGroup.MinifiedThing);
                        for (int i = 0; i < mins.Count; i++)
                            if (mins[i] is MinifiedThing mt && mt.InnerThing != null && CountValidThing(mt.InnerThing, bill, def))
                                n += mt.stackCount;
                    }
                }
                // Being carried right now (fresh products on their way to a stockpile).
                var pawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
                for (int i = 0; i < pawns.Count; i++)
                {
                    var c = pawns[i].carryTracker?.CarriedThing?.GetInnerIfMinified();
                    if (c != null && CountValidThing(c, bill, def)) n += pawns[i].carryTracker.CarriedThing.stackCount;
                }
                // Worn/carried by colonists (presets switch this on for gear, so "one per colonist" stops once everyone wears one).
                if (bill.includeEquipped)
                {
                    foreach (var p in map.mapPawns.FreeColonistsSpawned)
                    {
                        var eq = p.equipment?.AllEquipmentListForReading;
                        if (eq != null) for (int i = 0; i < eq.Count; i++) if (CountValidThing(eq[i], bill, def)) n += eq[i].stackCount;
                        var worn = p.apparel?.WornApparel;
                        if (worn != null) for (int i = 0; i < worn.Count; i++) if (CountValidThing(worn[i], bill, def)) n += worn[i].stackCount;
                        var inv = p.inventory?.GetDirectlyHeldThings();
                        if (inv != null) for (int i = 0; i < inv.Count; i++) if (CountValidThing(inv[i], bill, def)) n += inv[i].stackCount;
                    }
                }
                return n;
            }
            catch (Exception e)
            {
                DNDMLog.Warn("Replicator: counting " + def.defName + " failed: " + e.Message);
                return 0;
            }
        }

        public override string ProductsDescription(Bill_Production bill)
            => bill is Bill_DNDMReplicate r && r.targetDef != null ? r.targetDef.label : null;

        public override bool CanPossiblyStore(Bill_Production bill, ISlotGroup slotGroup)
        {
            if (!(bill is Bill_DNDMReplicate r) || r.targetDef == null || slotGroup?.Settings == null) return true;
            if (r.targetDef.Minifiable && r.targetDef.minifiedDef != null) return slotGroup.Settings.AllowedToAccept(r.targetDef.minifiedDef);
            return slotGroup.Settings.AllowedToAccept(r.targetDef);
        }
    }
}
