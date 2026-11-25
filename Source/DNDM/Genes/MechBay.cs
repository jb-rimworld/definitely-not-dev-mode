using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    // ================================================================ Band Node
    public class CompProperties_DNDMBandNode : CompProperties
    {
        public CompProperties_DNDMBandNode() { compClass = typeof(CompDNDMBandNode); }
    }

    /// <summary>
    /// Devil's Band Node: no tuning. Every 250 ticks it makes sure each player mechanitor on its map carries
    /// <see cref="Hediff_DNDMBand"/>; the hediff sums the bonus of every Devil's band node of the player on every map
    /// (so a mechanitor on a caravan keeps the bandwidth of the nodes at home) and is saved with the pawn (load-safe).
    /// </summary>
    public class CompDNDMBandNode : ThingComp
    {
        public int Bonus => GenesModule.Instance?.BandBonus(Mathf.Clamp(GenesModule.TierOf(parent.def), 1, 3)) ?? 0;

        public override void CompTickRare()
        {
            base.CompTickRare();
            HediffDef h = GenesModule.Instance?.bandHediff;
            if (h == null || !parent.Spawned || parent.Faction != Faction.OfPlayer) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
                if (MechanitorUtility.IsMechanitor(p) && p.health.hediffSet.GetFirstHediffOfDef(h) == null) p.health.AddHediff(h);
        }

        public override string CompInspectStringExtra() => "DNDM_Genes_BandInspect".Translate(Bonus);
    }

    public class Hediff_DNDMBand : Hediff
    {
        int bonus;
        HediffStage stage;

        public int Bonus => bonus;
        public override bool ShouldRemove => bonus <= 0;
        public override string LabelInBrackets => bonus > 0 ? "+" + bonus : null;

        public override HediffStage CurStage
        {
            get
            {
                if (stage == null && bonus > 0)
                    stage = new HediffStage { statOffsets = new List<StatModifier> { new StatModifier { stat = StatDefOf.MechBandwidth, value = bonus } } };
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
            if (pawn.IsHashIntervalTick(60, delta)) Recache();
        }

        public void Recache()
        {
            var m = GenesModule.Instance;
            int sum = 0;
            // only the player's own mechanitors (a kidnapped or departed one loses the band: G13d)
            if (m != null && pawn.Faction != null && pawn.Faction.IsPlayer && GenesModule.FamWorks(GenesModule.Fam.BandNode))
            {
                List<Map> maps = Find.Maps;
                for (int i = 0; i < maps.Count; i++)
                    for (int t = 0; t < 3; t++)
                    {
                        ThingDef d = m.bands[t];
                        if (d == null) continue;
                        List<Thing> list = maps[i].listerThings.ThingsOfDef(d);   // no LINQ: runs every 60 ticks per mechanitor
                        int n = 0;
                        for (int k = 0; k < list.Count; k++) if (list[k].Faction == Faction.OfPlayer) n++;
                        sum += n * m.BandBonus(t + 1);
                    }
            }
            if (sum != bonus)
            {
                bonus = sum;
                stage = null;
                pawn.mechanitor?.Notify_BandwidthChanged();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref bonus, "bonus", 0);
        }
    }

    // ================================================================ Gestator
    public class Building_DNDMGestator : Building
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;
            yield return DNDMAreas.Gate(new Command_Action
            {
                defaultLabel = "DNDM_Genes_MakeMech".Translate(),
                defaultDesc = "DNDM_Genes_MakeMech_Desc".Translate(),
                icon = def.uiIcon,
                action = ChooseMechanitor
            }, this);
        }

        void ChooseMechanitor()
        {
            if (!Spawned) return;
            var mechanitors = Map.mapPawns.FreeColonistsSpawned.Where(MechanitorUtility.IsMechanitor).ToList();
            if (mechanitors.Count == 0) { Messages.Message("DNDM_Genes_NoMechanitor".Translate(), this, MessageTypeDefOf.RejectInput, false); return; }
            if (mechanitors.Count == 1) { ChooseMech(mechanitors[0]); return; }
            Find.WindowStack.Add(new FloatMenu(mechanitors.Select(p => new FloatMenuOption(p.LabelShortCap, () => ChooseMech(p))).ToList()));
        }

        void ChooseMech(Pawn mechanitor)
        {
            var m = GenesModule.Instance;
            var seen = new HashSet<ThingDef>();
            var opts = new List<Dialog_DNDMPick.Option>();
            foreach (RecipeDef r in MechanitorUtility.MechRecipes)
            {
                ThingDef race = r.ProducedThingDef;
                if (race == null || !seen.Add(race)) continue;
                if (m != null && !m.gestatorAnyResearch && !r.AvailableNow) continue;
                if (!DefDatabase<PawnKindDef>.AllDefsListForReading.Any(k => k.race == race)) continue;
                int cost = Mathf.RoundToInt(race.GetStatValueAbstract(StatDefOf.BandwidthCost));
                ThingDef rr = race;
                opts.Add(new Dialog_DNDMPick.Option
                {
                    label = race.LabelCap,
                    sub = "DNDM_Genes_MechCost".Translate(cost),
                    sortKey = cost.ToString("000") + race.label,
                    tip = race.DescriptionDetailed,
                    icon = race.uiIcon,
                    iconColor = Color.white,
                    action = () => Make(mechanitor, rr)
                });
            }
            Find.WindowStack.Add(new Dialog_DNDMPick("DNDM_Genes_PickMech".Translate(mechanitor.LabelShortCap), opts.OrderBy(o => o.sortKey).ToList(), keepOpen: true));
        }

        void Make(Pawn mechanitor, ThingDef race)
        {
            if (!Spawned || mechanitor?.mechanitor == null || mechanitor.Dead || !GenesModule.FamWorks(GenesModule.Fam.Gestator)) return;
            int cost = Mathf.RoundToInt(race.GetStatValueAbstract(StatDefOf.BandwidthCost));
            var mt = mechanitor.mechanitor;
            int free = mt.TotalBandwidth - mt.UsedBandwidth;
            if (cost > free)
            {
                Messages.Message("DNDM_Genes_NoBandwidth".Translate(mechanitor.LabelShortCap, race.label, cost, free), this, MessageTypeDefOf.RejectInput, false);
                return;
            }
            PawnKindDef kind = DefDatabase<PawnKindDef>.AllDefsListForReading.First(k => k.race == race);
            Pawn mech = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, mechanitor.Faction, PawnGenerationContext.NonPlayer,
                allowDowned: true, developmentalStages: DevelopmentalStage.Newborn));
            mechanitor.relations.AddDirectRelation(PawnRelationDefOf.Overseer, mech);
            if (GenPlace.TryPlaceThing(mech, Position, Map, ThingPlaceMode.Near))
                Messages.Message("DNDM_Genes_MechMade".Translate(mech.LabelShortCap, mechanitor.LabelShortCap), mech, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    // ================================================================ Recharger
    public class CompProperties_DNDMRecharger : CompProperties
    {
        public CompProperties_DNDMRecharger() { compClass = typeof(CompDNDMRecharger); }
    }

    /// <summary>Every 250 ticks: colony mechs within the tier radius (999 = whole map) are set to full energy. No waste.</summary>
    public class CompDNDMRecharger : ThingComp
    {
        float Radius => GenesModule.Instance?.RechargerRadius(Mathf.Clamp(GenesModule.TierOf(parent.def), 1, 3)) ?? 8f;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer) return;
            float r = Radius;
            bool all = GenesModule.WholeMap(r);
            float r2 = r * r;
            var pawns = parent.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                Need_MechEnergy e = p.needs?.energy;
                if (e == null || !p.IsColonyMech) continue;
                if (!all && p.Position.DistanceToSquared(parent.Position) > r2) continue;
                if (e.CurLevel < e.MaxLevel) e.CurLevel = e.MaxLevel;
            }
        }

        public override string CompInspectStringExtra()
        {
            float r = Radius;
            return GenesModule.WholeMap(r) ? "DNDM_Genes_RechargerMap".Translate().Resolve() : "DNDM_Genes_RechargerRange".Translate(r.ToString("0")).Resolve();
        }
    }

    // ================================================================ pick dialog (genes, mechs)
    /// <summary>Searchable list: icon, label, sub line, click runs the action. Stays open for more picks when keepOpen.</summary>
    public class Dialog_DNDMPick : Window
    {
        public class Option
        {
            public string label, sub, sortKey, tip;
            public Texture2D icon;
            public Color iconColor = Color.white;
            public Action action;
        }

        readonly string title;
        readonly List<Option> all;
        readonly bool keepOpen;
        string filter = "";
        Vector2 scroll;

        public Dialog_DNDMPick(string title, List<Option> options, bool keepOpen)
        {
            this.title = title;
            all = options;
            this.keepOpen = keepOpen;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override Vector2 InitialSize => new Vector2(520f, 640f);

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 30f, 34f), title);
            Text.Font = GameFont.Small;
            var field = new Rect(inRect.x, inRect.y + 40f, inRect.width, 28f);
            GUI.SetNextControlName("DNDMPickSearch");
            filter = Widgets.TextField(field, filter);
            if (filter.NullOrEmpty()) { GUI.color = Color.gray; Widgets.Label(new Rect(field.x + 6f, field.y + 4f, field.width, 24f), "DNDM_Genes_Search".Translate()); GUI.color = Color.white; }
            string q = (filter ?? "").Trim().ToLowerInvariant();
            var shown = q.Length == 0 ? all : all.Where(o => (o.label ?? "").ToLowerInvariant().Contains(q) || (o.sub ?? "").ToLowerInvariant().Contains(q)).ToList();
            var outRect = new Rect(inRect.x, inRect.y + 76f, inRect.width, inRect.height - 76f);
            const float rowH = 40f;
            var view = new Rect(0f, 0f, outRect.width - 18f, shown.Count * rowH);
            Widgets.BeginScrollView(outRect, ref scroll, view);
            int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / rowH));
            int last = Mathf.Min(shown.Count - 1, Mathf.CeilToInt((scroll.y + outRect.height) / rowH));
            for (int i = first; i <= last; i++)
            {
                Option o = shown[i];
                var row = new Rect(0f, i * rowH, view.width, rowH - 2f);
                if (i % 2 == 0) Widgets.DrawLightHighlight(row);
                Widgets.DrawHighlightIfMouseover(row);
                if (o.icon != null)
                {
                    GUI.color = o.iconColor;
                    GUI.DrawTexture(new Rect(row.x + 2f, row.y + 2f, 34f, 34f), o.icon, ScaleMode.ScaleToFit);
                    GUI.color = Color.white;
                }
                Widgets.Label(new Rect(row.x + 42f, row.y + 1f, row.width - 46f, 22f), o.label);
                GUI.color = Color.gray;
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(row.x + 42f, row.y + 21f, row.width - 46f, 18f), o.sub);
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
                if (!o.tip.NullOrEmpty()) TooltipHandler.TipRegion(row, o.tip);
                if (Widgets.ButtonInvisible(row))
                {
                    try { o.action?.Invoke(); }
                    catch (Exception e) { DNDMLog.Err("Genes pick " + o.label + ": " + e); }
                    if (!keepOpen) Close();
                }
            }
            Widgets.EndScrollView();
        }
    }
}
