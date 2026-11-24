using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Social, DLC pages (Genes, Faith, Royalty, Anomaly), Animal, Mech, Corpse and Log pages.</summary>
    public partial class Dialog_DNDMConsole
    {
        static List<GeneDef> geneDefs;
        static List<GeneDef> GeneDefs => geneDefs ??= DefDatabase<GeneDef>.AllDefsListForReading.OrderBy(g => g.label ?? g.defName).ToList();
        static List<XenotypeDef> xenoDefs;
        static List<XenotypeDef> XenoDefs => xenoDefs ??= DefDatabase<XenotypeDef>.AllDefsListForReading.OrderBy(x => x.label ?? x.defName).ToList();

        static string Cap(Def d) => d.label.NullOrEmpty() ? d.defName : (string)d.LabelCap;

        // ================================================================ Social
        void PageSocial(Rect r)
        {
            Pawn p = pawn;
            float lw = r.width * 0.55f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay l = BeginScroll("so", left);
            if (p.RaceProps.Humanlike && p.needs?.mood != null)
            {
                if (Btn(l.Next(), "DNDM_Console_ClearRivals".Translate(), "DNDM_Console_ClearRivals_Tip".Translate()))
                    RunX("DNDM_Console_L_ClearRivals".Translate(), ConsoleAspect.Memories, () => ConsoleOps.ClearRivalries(p, out _));
            }

            Head(l, "DNDM_Console_H_With".Translate(other != null ? other.LabelShortCap : "-"));
            if (other == null || other.Destroyed) { other = null; Note(l, "DNDM_Console_PickOther".Translate()); }
            else
            {
                Pawn o = other;
                bool bothHuman = p.RaceProps.Humanlike && o.RaceProps.Humanlike;
                if (bothHuman)
                {
                    Note(l, "DNDM_Console_Opinions".Translate(p.LabelShort, p.relations.OpinionOf(o), o.LabelShort, o.relations.OpinionOf(p)));
                    Rect[] c = Cols(l.Next(), 150f, 60f, 0f, 0f);
                    LabelMid(c[0], "DNDM_Console_Bonus".Translate());
                    float val = NumField(c[1], "bonus", 50f, -100f, 100f);
                    if (Btn(c[2], "DNDM_Console_BonusOne".Translate(p.LabelShort), "DNDM_Console_Bonus_Tip".Translate()))
                        Run("DNDM_Console_L_Bonus".Translate(o.LabelShort, val.ToString("+0;-0")), ConsoleAspect.Memories, () => ConsoleOps.SetOpinionBonus(p, o, val));
                    if (Btn(c[3], "DNDM_Console_BonusBoth".Translate(), "DNDM_Console_Bonus_Tip".Translate()))
                        RunX("DNDM_Console_L_BonusBoth".Translate(o.LabelShort, val.ToString("+0;-0")), ConsoleAspect.Memories, () =>
                        {
                            var back = new ConsoleSnapshot(o, ConsoleAspect.Memories);
                            ConsoleOps.SetOpinionBonus(p, o, val);
                            ConsoleOps.SetOpinionBonus(o, p, val);
                            return back.Restore;
                        });
                    string lovers = p.relations.DirectRelationExists(PawnRelationDefOf.Lover, o) || p.relations.DirectRelationExists(PawnRelationDefOf.Spouse, o) ? "DNDM_Console_AlreadyIs".Translate().ToString() : null;
                    if (Btn(l.Next(), "DNDM_Console_MakeLovers".Translate(), null, lovers))
                        RunX("DNDM_Console_L_Lovers".Translate(o.LabelShort), ConsoleAspect.Relations, () =>
                        {
                            var back = new ConsoleSnapshot(o, ConsoleAspect.Relations);
                            ConsoleOps.MakeLovers(p, o);
                            return back.Restore;
                        });
                }
                Pawn human = p.RaceProps.Humanlike ? p : o.RaceProps.Humanlike ? o : null;
                Pawn animal = p.IsAnimal ? p : o.IsAnimal ? o : null;
                if (human != null && animal != null)
                {
                    string bonded = human.relations.DirectRelationExists(PawnRelationDefOf.Bond, animal) ? "DNDM_Console_AlreadyIs".Translate().ToString() : null;
                    if (Btn(l.Next(), "DNDM_Console_Bond".Translate(), "DNDM_Console_Bond_Tip".Translate(), bonded))
                        RunX("DNDM_Console_L_Bond".Translate(human.LabelShort, animal.LabelShort), ConsoleAspect.Relations, () =>
                        {
                            var back = new ConsoleSnapshot(p == human ? animal : human, ConsoleAspect.Relations);
                            ConsoleOps.Bond(human, animal);
                            return back.Restore;
                        });
                }
            }

            Head(l, "DNDM_Console_H_Relations".Translate(p.relations.DirectRelations.Count));
            DirectPawnRelation remove = null;
            foreach (DirectPawnRelation rel in p.relations.DirectRelations)
            {
                Rect row = l.Next(24f);
                Widgets.DrawHighlightIfMouseover(row);
                Rect[] c = Cols(row, 0f, 24f);
                LabelMid(c[0], rel.def.GetGenderSpecificLabelCap(rel.otherPawn) + ": " + (rel.otherPawn?.LabelShortCap ?? "?"));
                if (Widgets.ButtonImage(c[1].ContractedBy(3f), TexButton.Delete)) remove = rel;
            }
            if (remove != null)
            {
                DirectPawnRelation rel = remove;
                RunX("DNDM_Console_L_RelationOff".Translate(rel.def.label, rel.otherPawn?.LabelShort ?? "?"), ConsoleAspect.Relations, () =>
                {
                    var back = rel.otherPawn != null ? new ConsoleSnapshot(rel.otherPawn, ConsoleAspect.Relations) : null;
                    p.relations.RemoveDirectRelation(rel);
                    return back != null ? back.Restore : (Action)null;
                });
            }
            EndScroll("so", l);

            List<Pawn> others = (p.MapHeld?.mapPawns.AllPawnsSpawned ?? new List<Pawn>())
                .Where(x => x != p && !x.Dead && (x.RaceProps.Humanlike || x.IsAnimal)).OrderByDescending(x => x.Faction == Faction.OfPlayer).ThenBy(x => x.LabelShort).ToList();
            if (Picker("others", right, others, x => x.LabelShortCap + " (" + x.KindLabel + ")", out Pawn picked,
                x => (x == other ? Good : (Color?)null, null, null), "DNDM_Console_PickOtherHead".Translate()))
            {
                other = picked;
                ResetFields();
            }
        }

        // ================================================================ Genes (Biotech)
        void PageGenes(Rect r)
        {
            Pawn p = pawn;
            Pawn_GeneTracker g = p.genes;
            float lw = r.width * 0.5f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay l = BeginScroll("ge", left);
            Rect[] c = Cols(l.Next(), 100f, 0f);
            LabelMid(c[0], "DNDM_Console_Xenotype".Translate());
            if (Btn(c[1], g.XenotypeLabelCap)) pick = pick == Pick.Xenotype ? Pick.None : Pick.Xenotype;
            c = Cols(l.Next(), 0f, 0f);
            if (Widgets.RadioButtonLabeled(c[0], "DNDM_Console_AsGermline".Translate(), !geneXeno)) geneXeno = false;
            if (Widgets.RadioButtonLabeled(c[1], "DNDM_Console_AsXenogene".Translate(), geneXeno)) geneXeno = true;
            Note(l, "DNDM_Console_GeneNote".Translate());
            Gene remove = null;
            void List(string head, List<Gene> genes)
            {
                Head(l, head.Formatted(genes.Count));
                foreach (Gene gene in genes)
                {
                    Rect row = l.Next(24f);
                    Widgets.DrawHighlightIfMouseover(row);
                    Rect[] cc = Cols(row, 0f, 24f);
                    LabelMid(cc[0], gene.LabelCap + (gene.Overridden ? " (" + "DNDM_Console_Overridden".Translate() + ")" : ""), gene.Overridden ? Color.gray : (Color?)null);
                    TooltipHandler.TipRegion(cc[0], gene.def.DescriptionFull);
                    if (Widgets.ButtonImage(cc[1].ContractedBy(3f), TexButton.Delete)) remove = gene;
                }
            }
            List("DNDM_Console_H_Germline".Translate(), g.Endogenes);
            List("DNDM_Console_H_Xenogenes".Translate(), g.Xenogenes);
            if (remove != null)
            {
                Gene x = remove;
                Run("DNDM_Console_L_GeneOff".Translate(x.LabelCap), GeneAspects, () => ConsoleOps.RemoveGene(p, x));
            }
            EndScroll("ge", l);

            if (pick == Pick.Xenotype)
            {
                if (Picker("xeno", right, XenoDefs, Cap, out XenotypeDef xd, x => (x == g.Xenotype ? Good : (Color?)null, x.description, null), "DNDM_Console_Xenotype".Translate()))
                    Run("DNDM_Console_L_Xenotype".Translate(Cap(xd)), GeneAspects, () => ConsoleOps.SetXenotype(p, xd));
                return;
            }
            if (Picker("genes", right, GeneDefs, Cap, out GeneDef gd, d =>
                {
                    bool has = geneXeno ? g.HasXenogene(d) : g.HasEndogene(d);
                    return (has ? Good : (Color?)null, d.DescriptionFull, has ? "DNDM_Console_HasIt".Translate().ToString() : null);
                }, geneXeno ? "DNDM_Console_AddXenogene".Translate() : "DNDM_Console_AddGermline".Translate()))
            {
                bool xeno = geneXeno;
                Run("DNDM_Console_L_GeneOn".Translate(Cap(gd), xeno ? "DNDM_Console_AsXenogene".Translate() : "DNDM_Console_AsGermline".Translate()), GeneAspects, () => ConsoleOps.AddGene(p, gd, xeno));
            }
        }

        const ConsoleAspect GeneAspects = ConsoleAspect.Genes | ConsoleAspect.Traits | ConsoleAspect.Skills | ConsoleAspect.Abilities | ConsoleAspect.Health;

        // ================================================================ Faith (Ideology)
        void PageFaith(Rect r)
        {
            Pawn p = pawn;
            float lw = r.width * 0.5f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay l = new Lay(left.x, left.y, left.width);
            Head(l, "DNDM_Console_H_Faith".Translate());
            LabelMid(l.Next(), "DNDM_Console_IdeoNow".Translate(p.Ideo?.name ?? "-"));
            Rect[] c = Cols(l.Next(), 150f, 60f, 70f);
            LabelMid(c[0], "DNDM_Console_Certainty".Translate(p.ideo.Certainty.ToStringPercent()));
            float pct = NumField(c[1], "cert", Mathf.Round(p.ideo.Certainty * 100f), 1f, 100f);
            if (Btn(c[2], "DNDM_Console_Set".Translate()))
                Run("DNDM_Console_L_Certainty".Translate(pct.ToString("0") + "%"), ConsoleAspect.Ideo, () => ConsoleOps.SetCertainty(p, pct / 100f));
            Note(l, "DNDM_Console_FaithNote".Translate());
            var ideos = Find.IdeoManager.IdeosInViewOrder.ToList();
            if (Picker("ideos", right, ideos, i => i.name, out Ideo pickedIdeo, i => (i == p.Ideo ? Good : (Color?)null, null, i == p.Ideo ? "DNDM_Console_AlreadyIs".Translate().ToString() : null), "DNDM_Console_Convert".Translate()))
            {
                Ideo i = pickedIdeo;
                Run("DNDM_Console_L_Convert".Translate(i.name), ConsoleAspect.Ideo | ConsoleAspect.Memories, () => ConsoleOps.SetIdeo(p, i));
            }
        }

        // ================================================================ Royalty
        void PageRoyalty(Rect r)
        {
            Pawn p = pawn;
            float lw = r.width * 0.55f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay l = BeginScroll("ro", left);
            Head(l, "DNDM_Console_H_Titles".Translate());
            Widgets.CheckboxLabeled(l.Next(), "DNDM_Console_TitleRewards".Translate(), ref titleRewards);
            Note(l, "DNDM_Console_TitleRewards_Tip".Translate());
            foreach (Faction f in ConsoleOps.TitleFactions())
            {
                Rect[] c = Cols(l.Next(), 0f, 0f);
                LabelMid(c[0], f.Name);
                RoyalTitleDef cur = p.royalty.GetCurrentTitle(f);
                if (Btn(c[1], cur != null ? cur.GetLabelCapFor(p) : "DNDM_Console_NoTitle".Translate().ToString())) { pick = Pick.Title; pickFaction = f; }
            }
            Head(l, "DNDM_Console_H_Psylink".Translate());
            int max = (int)HediffDefOf.PsychicAmplifier.maxSeverity;
            Rect[] cc = Cols(l.Next(), 150f, 60f, 70f);
            LabelMid(cc[0], "DNDM_Console_PsylinkNow".Translate(p.GetPsylinkLevel()));
            int lvl = IntField(cc[1], "psy", p.GetPsylinkLevel(), 0, max);
            if (Btn(cc[2], "DNDM_Console_Set".Translate()))
                Run("DNDM_Console_L_Psylink".Translate(lvl), ConsoleAspect.Health | ConsoleAspect.Abilities, () => ConsoleOps.SetPsylink(p, lvl));
            if (Btn(l.Next(), "DNDM_Console_LearnPsycasts".Translate(), null, p.GetPsylinkLevel() == 0 ? "DNDM_Console_NoPsylink".Translate().ToString() : null))
                Run("DNDM_Console_L_Psycasts".Translate(), ConsoleAspect.Abilities, () => ConsoleOps.LearnPsycasts(p));
            Note(l, "DNDM_Console_PsylinkNote".Translate(max));
            EndScroll("ro", l);

            if (pick == Pick.Title && pickFaction != null)
            {
                Faction f = pickFaction;
                var titles = new List<RoyalTitleDef> { null };
                titles.AddRange(f.def.RoyalTitlesAwardableInSeniorityOrderForReading);
                RoyalTitleDef cur = p.royalty.GetCurrentTitle(f);
                if (Picker("titles" + f.loadID, right, titles, t => t == null ? "DNDM_Console_NoTitle".Translate().ToString() : t.GetLabelCapFor(p), out RoyalTitleDef t2,
                    t => (t == cur ? Good : (Color?)null, null, t == cur ? "DNDM_Console_AlreadyIs".Translate().ToString() : null), f.Name))
                {
                    bool rewards = titleRewards;
                    string label = t2 == null ? "DNDM_Console_NoTitle".Translate().ToString() : t2.GetLabelCapFor(p);
                    Run("DNDM_Console_L_Title2".Translate(label, f.Name), ConsoleAspect.Titles | ConsoleAspect.Health | ConsoleAspect.Abilities, () => ConsoleOps.SetTitle(p, f, t2, rewards));
                }
            }
        }

        // ================================================================ Anomaly
        void PageAnomaly(Rect r)
        {
            Pawn p = pawn;
            Lay l = BeginScroll("an", r);
            Head(l, "DNDM_Console_H_Anomaly".Translate());
            bool ghoul = p.IsMutant && p.mutant.Def == MutantDefOf.Ghoul;
            Rect[] c = Cols(l.Next(), 0f, 0f);
            if (Btn(c[0], "DNDM_Console_MakeGhoul".Translate(), null, p.IsMutant ? "DNDM_Console_AlreadyMutant".Translate().ToString() : null))
                RunFinal("DNDM_Console_L_Ghoul".Translate(), "DNDM_Console_Ghoul_Warn".Translate(p.LabelShortCap), () => MutantUtility.SetPawnAsMutantInstantly(p, MutantDefOf.Ghoul));
            if (Btn(c[1], "DNDM_Console_RevertMutant".Translate(), null, !p.IsMutant ? "DNDM_Console_NotMutant".Translate().ToString() : null))
                RunFinal("DNDM_Console_L_Revert".Translate(), "DNDM_Console_Revert_Warn".Translate(p.LabelShortCap), () => ConsoleOps.RevertMutant(p));
            if (Btn(l.Next(), "DNDM_Console_GhoulUpgrades".Translate(), null, ghoul ? null : "DNDM_Console_NotGhoul".Translate().ToString()))
                Run("DNDM_Console_L_GhoulUp".Translate(), ConsoleAspect.Health, () => ConsoleOps.MaxGhoulUpgrades(p));
            c = Cols(l.Next(), 0f, 0f);
            bool inh = p.Inhumanized();
            if (Btn(c[0], "DNDM_Console_Rehumanize".Translate(), null, inh ? null : "DNDM_Console_NotInhuman".Translate().ToString()))
                Run("DNDM_Console_L_Rehumanize".Translate(), ConsoleAspect.Health, () => p.Rehumanize());
            if (Btn(c[1], "DNDM_Console_Inhumanize".Translate(), null, inh ? "DNDM_Console_AlreadyIs".Translate().ToString() : p.IsMutant ? "DNDM_Console_AlreadyMutant".Translate().ToString() : null))
                Run("DNDM_Console_L_Inhumanize".Translate(), ConsoleAspect.Health, () => p.health.AddHediff(HediffDefOf.Inhumanized));
            if (p.IsCreepJoiner && p.creepjoiner != null)
            {
                Head(l, "DNDM_Console_H_Creep".Translate());
                Pawn_CreepJoinerTracker cj = p.creepjoiner;
                Note(l, "DNDM_Console_CreepInfo".Translate(cj.form?.LabelCap ?? "-", cj.benefit?.LabelCap ?? "-", cj.downside?.LabelCap ?? "-"));
            }
            Note(l, "DNDM_Console_AnomalyNote".Translate());
            EndScroll("an", l);
        }

        // ================================================================ Animal
        void PageAnimal(Rect r)
        {
            Pawn p = pawn;
            float lw = r.width * 0.55f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Lay l = BeginScroll("ai", left);
            Head(l, "DNDM_Console_H_Animal".Translate());
            bool ours = p.Faction == Faction.OfPlayer;
            if (ConsoleModule.PageOn("Status") && Btn(l.Next(), "DNDM_Console_Tame".Translate(), null, ours ? "DNDM_Console_AlreadyColony".Translate().ToString() : null))
                RunFinal("DNDM_Console_L_Tame".Translate(), "DNDM_Console_Tame_Warn".Translate(p.LabelShortCap), () => ConsoleOps.Recruit(p));
            if (p.training != null)
            {
                if (Btn(l.Next(), "DNDM_Console_TrainAll".Translate(), null, ours ? null : "DNDM_Console_TameFirst".Translate().ToString()))
                    RunFinal("DNDM_Console_L_Train".Translate(), "DNDM_Console_Train_Warn".Translate(p.LabelShortCap), () => ConsoleOps.TrainAll(p));
                foreach (TrainableDef td in TrainableUtility.TrainableDefsInListOrder)
                {
                    AcceptanceReport can = p.training.CanAssignToTrain(td, out bool visible);
                    if (!visible) continue;
                    bool learned = p.training.HasLearned(td);
                    LabelMid(l.Next(22f), "  " + td.LabelCap + ": " + (learned ? "DNDM_Console_Learned".Translate().ToString() : can.Accepted ? "DNDM_Console_NotLearned".Translate().ToString() : can.Reason ?? "-"),
                        learned ? Good : (Color?)Color.gray);
                }
            }
            Note(l, "DNDM_Console_AnimalNote".Translate());
            EndScroll("ai", l);
        }

        // ================================================================ Mech
        void PageMech(Rect r)
        {
            Pawn p = pawn;
            Lay l = new Lay(r.x, r.y, r.width * 0.6f);
            Head(l, "DNDM_Console_H_Mech".Translate());
            Need_MechEnergy e = p.needs?.energy;
            if (e != null)
            {
                LabelMid(l.Next(), "DNDM_Console_Energy".Translate(e.CurLevelPercentage.ToStringPercent()));
                if (Btn(l.Next(), "DNDM_Console_FillEnergy".Translate()))
                    Run("DNDM_Console_L_Energy".Translate(), ConsoleAspect.Needs, () => ConsoleOps.FillNeed(e));
            }
            bool ours = p.Faction == Faction.OfPlayer;
            if (ConsoleModule.PageOn("Status") && Btn(l.Next(), "DNDM_Console_RecruitMech".Translate(), null, ours ? "DNDM_Console_AlreadyColony".Translate().ToString() : null))
                RunFinal("DNDM_Console_L_Recruit".Translate(), "DNDM_Console_Recruit_Warn".Translate(p.LabelShortCap), () => ConsoleOps.Recruit(p));
            Note(l, "DNDM_Console_MechNote".Translate());
        }

        // ================================================================ Corpse
        void PageCorpse(Rect r)
        {
            Corpse c = corpse;
            Lay l = new Lay(r.x, r.y, Mathf.Min(r.width, 520f));
            Head(l, "DNDM_Console_H_Corpse".Translate(c.InnerPawn.LabelShortCap));
            string blocked = !ConsoleModule.PageOn("Resurrect") ? "DNDM_AreaOff".Translate().ToString() : c.InnerPawn.Discarded ? "DNDM_Console_Discarded".Translate().ToString() : null;
            if (Btn(l.Next(32f), "DNDM_Console_Resurrect".Translate(), "DNDM_Console_Resurrect_Tip".Translate(), blocked))
            {
                Pawn inner = c.InnerPawn;
                RunFinal("DNDM_Console_L_Resurrect".Translate(), "DNDM_Console_Resurrect_Warn".Translate(inner.LabelShortCap), () =>
                {
                    if (ConsoleOps.Resurrect(c)) Select(inner);
                });
            }
            Note(l, "DNDM_Console_CorpseNote".Translate());
        }

        // ================================================================ Log
        void PageLog(Rect r)
        {
            Pawn p = pawn ?? corpse?.InnerPawn;
            var comp = GameComponent_DNDMConsole.Get();
            Lay l = BeginScroll("log", r);
            Head(l, "DNDM_Console_LedgerTitle".Translate());
            int n = 0;
            if (comp != null && p != null)
            {
                Text.Font = GameFont.Tiny;
                for (int i = comp.ledger.Count - 1; i >= 0; i--)
                {
                    ConsoleLedgerEntry e = comp.ledger[i];
                    if (e.pawnId != p.thingIDNumber) continue;
                    string line = GenDate.ToStringTicksToPeriod(Find.TickManager.TicksGame - e.tick, allowSeconds: false) + "  " + (e.final ? "DNDM_Console_FinalMark".Translate().ToString() + " " : "") + e.text;
                    float h = Text.CalcHeight(line, l.w);
                    if (e.final) GUI.color = Warn;
                    Widgets.Label(l.Next(h), line);
                    GUI.color = Color.white;
                    n++;
                }
                Text.Font = GameFont.Small;
            }
            if (n == 0) Note(l, "DNDM_Console_LedgerEmptyPawn".Translate());
            EndScroll("log", l);
        }
    }
}
