using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Overview, Skills, Traits, Health and Needs pages.</summary>
    public partial class Dialog_DNDMConsole
    {
        enum Pick { None, Childhood, Adulthood, Inspiration, Faction, Xenotype, Title, Other }
        Pick pick = Pick.None;
        Faction pickFaction;
        Pawn other;
        bool geneXeno = true;
        bool titleRewards = true;
        BodyPartRecord hediffPart;
        bool hediffPartChosen;

        static readonly Color Good = new Color(0.55f, 0.9f, 0.55f);
        static readonly Color Warn = new Color(1f, 0.72f, 0.4f);

        // ---------------- def lists (built once) ----------------
        sealed class TraitOpt { public TraitDef def; public int degree; public string label; }
        static List<TraitOpt> traitOpts;
        static List<TraitOpt> TraitOpts => traitOpts ??= DefDatabase<TraitDef>.AllDefsListForReading
            .SelectMany(d => d.degreeDatas.Select(x => new TraitOpt { def = d, degree = x.degree, label = (x.label ?? d.defName).CapitalizeFirst() + (d.degreeDatas.Count > 1 ? " (" + x.degree + ")" : "") }))
            .OrderBy(o => o.label).ToList();

        static List<HediffDef> hediffDefs;
        static List<HediffDef> HediffDefs => hediffDefs ??= DefDatabase<HediffDef>.AllDefsListForReading.OrderBy(HediffLabel).ToList();
        static string HediffLabel(HediffDef d) => (d.label.NullOrEmpty() ? d.defName : (string)d.LabelCap) + (d.debugLabelExtra.NullOrEmpty() ? "" : " (" + d.debugLabelExtra + ")");

        static List<BackstoryDef> childhoods, adulthoods;
        static List<BackstoryDef> Backstories(BackstorySlot slot)
        {
            if (slot == BackstorySlot.Childhood)
                return childhoods ??= DefDatabase<BackstoryDef>.AllDefsListForReading.Where(b => b.slot == BackstorySlot.Childhood).OrderBy(b => b.title).ToList();
            return adulthoods ??= DefDatabase<BackstoryDef>.AllDefsListForReading.Where(b => b.slot == BackstorySlot.Adulthood).OrderBy(b => b.title).ToList();
        }

        // ================================================================ Overview
        void PageOverview(Rect r)
        {
            Pawn p = pawn;
            float lw = r.width * 0.56f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay l = BeginScroll("ov", left);

            Head(l, "DNDM_Console_H_Quick".Translate());
            Rect[] q = Cols(l.Next(), 0f, 0f);
            if (Btn(q[0], "DNDM_Console_DevilsDeal".Translate(), "DNDM_Console_DevilsDeal_Tip".Translate()))
                Run("DNDM_Console_L_Deal".Translate(), ConsoleAspect.Skills | ConsoleAspect.Health | ConsoleAspect.Needs | ConsoleAspect.Memories, () =>
                {
                    ConsoleOps.AllSkills(p, 20);
                    ConsoleOps.AllPassions(p, Passion.Major);
                    ConsoleOps.HealAll(p);
                    ConsoleOps.FillAll(p);
                    ConsoleOps.ClearBadMemories(p);
                });
            if (Btn(q[1], "DNDM_Console_HealAll".Translate(), "DNDM_Console_HealAll_Tip".Translate()))
                Run("DNDM_Console_L_HealAll".Translate(), ConsoleAspect.Health, () => ConsoleOps.HealAll(p));
            q = Cols(l.Next(), 0f, 0f);
            if (p.needs != null && Btn(q[0], "DNDM_Console_FillAll".Translate()))
                Run("DNDM_Console_L_FillAll".Translate(), ConsoleAspect.Needs, () => ConsoleOps.FillAll(p));
            if (p.needs?.mood != null && Btn(q[1], "DNDM_Console_ClearBad".Translate()))
                Run("DNDM_Console_L_ClearBad".Translate(), ConsoleAspect.Memories, () => ConsoleOps.ClearBadMemories(p));

            if (p.Name != null)
            {
                Head(l, "DNDM_Console_H_Identity".Translate());
                if (p.Name is NameTriple nt)
                {
                    Rect[] c = Cols(l.Next(), 0f, 0f, 0f, 80f);
                    string f = TextField(c[0], "first", nt.First);
                    string n = TextField(c[1], "nick", nt.Nick);
                    string la = TextField(c[2], "last", nt.Last);
                    TooltipHandler.TipRegion(c[0], "DNDM_Console_First".Translate());
                    TooltipHandler.TipRegion(c[1], "DNDM_Console_Nick".Translate());
                    TooltipHandler.TipRegion(c[2], "DNDM_Console_Last".Translate());
                    if (Btn(c[3], "DNDM_Console_Rename".Translate()))
                        Run("DNDM_Console_L_Name".Translate(f + " '" + n + "' " + la), ConsoleAspect.Story, () => ConsoleOps.SetName(p, f, n, la));
                }
                else
                {
                    Rect[] c = Cols(l.Next(), 0f, 80f);
                    string n = TextField(c[0], "single", p.Name.ToStringShort);
                    if (Btn(c[1], "DNDM_Console_Rename".Translate()))
                        Run("DNDM_Console_L_Name".Translate(n), ConsoleAspect.Story, () => ConsoleOps.SetName(p, n, n, null));
                }
                if (p.story != null)
                {
                    Rect[] c = Cols(l.Next(), 90f, 0f, 80f);
                    LabelMid(c[0], "DNDM_Console_Title".Translate());
                    string t = TextField(c[1], "title", p.story.Title);
                    if (Btn(c[2], "DNDM_Console_Set".Translate()))
                        Run("DNDM_Console_L_Title".Translate(t), ConsoleAspect.Story, () => p.story.Title = t);
                    c = Cols(l.Next(), 90f, 0f);
                    LabelMid(c[0], "DNDM_Console_Childhood".Translate());
                    if (Btn(c[1], p.story.Childhood?.TitleCapFor(p.gender) ?? "-")) pick = Pick.Childhood;
                    c = Cols(l.Next(), 90f, 0f);
                    LabelMid(c[0], "DNDM_Console_Adulthood".Translate());
                    if (Btn(c[1], p.story.Adulthood?.TitleCapFor(p.gender) ?? "-")) pick = Pick.Adulthood;
                }
            }

            if (p.ageTracker != null)
            {
                Head(l, "DNDM_Console_H_Age".Translate());
                Rect[] c = Cols(l.Next(), 120f, 70f, 70f, 0f);
                LabelMid(c[0], "DNDM_Console_AgeBio".Translate());
                float bio = NumField(c[1], "bio", (float)Math.Round(p.ageTracker.AgeBiologicalYearsFloat, 1), 0f, 100000f);
                if (Btn(c[2], "DNDM_Console_Set".Translate()))
                    Run("DNDM_Console_L_AgeBio".Translate(bio.ToString("0.#")), ConsoleAspect.Age | ConsoleAspect.Health, () => ConsoleOps.SetBioAge(p, bio));
                LabelMid(c[3], "DNDM_Console_AgeNow".Translate(p.ageTracker.AgeBiologicalYears, p.ageTracker.AgeChronologicalYears), Color.gray);
                c = Cols(l.Next(), 120f, 70f, 70f, 0f);
                LabelMid(c[0], "DNDM_Console_AgeChrono".Translate());
                float chrono = NumField(c[1], "chrono", p.ageTracker.AgeChronologicalYears, 0f, 100000f);
                if (Btn(c[2], "DNDM_Console_Set".Translate()))
                    Run("DNDM_Console_L_AgeChrono".Translate(chrono.ToString("0.#")), ConsoleAspect.Age, () => ConsoleOps.SetChronoAge(p, chrono));
                if (p.RaceProps.Humanlike) Note(l, "DNDM_Console_AgeNote".Translate());
            }

            if (p.mindState?.inspirationHandler != null && p.RaceProps.Humanlike)
            {
                Head(l, "DNDM_Console_H_Mind".Translate());
                Rect[] c = Cols(l.Next(), 120f, 0f);
                LabelMid(c[0], "DNDM_Console_Inspiration".Translate());
                InspirationDef cur = p.mindState.inspirationHandler.CurStateDef;
                if (Btn(c[1], cur != null ? (string)cur.LabelCap : "DNDM_Console_Grant".Translate().ToString())) pick = Pick.Inspiration;
                bool freed = GameComponent_DNDMConsole.Freed.Contains(p.thingIDNumber), was = freed;
                Widgets.CheckboxLabeled(l.Next(), "DNDM_Console_Freed".Translate(), ref freed);
                if (freed != was)
                    Run(freed ? "DNDM_Console_L_Freed".Translate() : "DNDM_Console_L_Unfreed".Translate(), ConsoleAspect.Freed, () => GameComponent_DNDMConsole.SetFreed(p, freed));
                Note(l, "DNDM_Console_FreedNote".Translate());
            }

            if (ConsoleModule.PageOn("Status")) DrawStatus(l, p);
            EndScroll("ov", l);

            DrawOverviewPick(right, p);
        }

        void DrawStatus(Lay l, Pawn p)
        {
            Head(l, "DNDM_Console_H_Status".Translate());
            Note(l, "DNDM_Console_StatusNow".Translate(KindOf(p)));
            bool colony = p.Faction == Faction.OfPlayer && !p.IsPrisoner && !p.IsSlave;
            Rect[] c = Cols(l.Next(), 0f, 0f);
            if (Btn(c[0], "DNDM_Console_Recruit".Translate(), "DNDM_Console_Recruit_Tip".Translate(), colony ? "DNDM_Console_AlreadyColony".Translate().ToString() : null))
                RunFinal("DNDM_Console_L_Recruit".Translate(), "DNDM_Console_Recruit_Warn".Translate(p.LabelShortCap), () => ConsoleOps.Recruit(p));
            string release = p.IsPrisonerOfColony || p.IsSlaveOfColony ? null : "DNDM_Console_NotCaptive".Translate().ToString();
            if (Btn(c[1], "DNDM_Console_Release".Translate(), null, release))
                RunFinal("DNDM_Console_L_Release".Translate(), "DNDM_Console_Release_Warn".Translate(p.LabelShortCap), () => ConsoleOps.Release(p));
            if (p.RaceProps.Humanlike && p.guest != null)
            {
                c = Cols(l.Next(), 0f, 0f);
                string pr = p.Faction == Faction.OfPlayer ? "DNDM_Console_OwnPeople".Translate().ToString() : p.IsPrisonerOfColony ? "DNDM_Console_AlreadyIs".Translate().ToString() : null;
                if (Btn(c[0], "DNDM_Console_MakePrisoner".Translate(), null, pr))
                    RunFinal("DNDM_Console_L_Prisoner".Translate(), "DNDM_Console_Prisoner_Warn".Translate(p.LabelShortCap), () => ConsoleOps.MakePrisoner(p));
                string sl = !ModsConfig.IdeologyActive ? "DNDM_Console_NeedsIdeology".Translate().ToString() : p.IsSlaveOfColony ? "DNDM_Console_AlreadyIs".Translate().ToString() : null;
                if (Btn(c[1], "DNDM_Console_MakeSlave".Translate(), null, sl))
                    RunFinal("DNDM_Console_L_Slave".Translate(), "DNDM_Console_Slave_Warn".Translate(p.LabelShortCap), () => ConsoleOps.MakeSlave(p));
            }
            if (Btn(l.Next(), "DNDM_Console_SetFaction".Translate(p.Faction?.Name ?? "DNDM_Console_S_NoFaction".Translate().ToString()))) pick = Pick.Faction;
        }

        void DrawOverviewPick(Rect r, Pawn p)
        {
            switch (pick)
            {
                case Pick.Childhood:
                case Pick.Adulthood:
                {
                    BackstorySlot slot = pick == Pick.Childhood ? BackstorySlot.Childhood : BackstorySlot.Adulthood;
                    if (Picker("bs" + slot, r, Backstories(slot), b => b.TitleCapFor(p.gender), out BackstoryDef b,
                        x => (x == (slot == BackstorySlot.Childhood ? p.story.Childhood : p.story.Adulthood) ? Good : (Color?)null, x.FullDescriptionFor(p).Resolve(), null),
                        slot == BackstorySlot.Childhood ? "DNDM_Console_Childhood".Translate() : "DNDM_Console_Adulthood".Translate()))
                        Run("DNDM_Console_L_Backstory".Translate(b.TitleCapFor(p.gender)), ConsoleAspect.Story | ConsoleAspect.Abilities, () => ConsoleOps.SetBackstory(p, b));
                    return;
                }
                case Pick.Inspiration:
                {
                    var list = DefDatabase<InspirationDef>.AllDefsListForReading;
                    if (Picker("insp", r, list, d => d.LabelCap, out InspirationDef d,
                        x => (null, x.description, x.Worker.InspirationCanOccur(p) ? null : "DNDM_Console_CannotOccur".Translate().ToString()),
                        "DNDM_Console_Inspiration".Translate()))
                        Run("DNDM_Console_L_Inspiration".Translate(d.LabelCap), ConsoleAspect.Inspiration, () =>
                        {
                            InspirationHandler h = p.mindState.inspirationHandler;
                            if (h.Inspired) h.EndInspiration(h.CurState);
                            h.TryStartInspiration(d, "DNDM_Console_Reason".Translate(), sendLetter: false);
                        });
                    return;
                }
                case Pick.Faction:
                {
                    var list = Find.FactionManager.AllFactionsVisibleInViewOrder.ToList();
                    if (Picker("fac", r, list, f => f.Name, out Faction f,
                        x => (x == p.Faction ? Good : (Color?)null, x.def.LabelCap, x == p.Faction ? "DNDM_Console_AlreadyIs".Translate().ToString() : null),
                        "DNDM_Console_H_Faction".Translate()))
                        RunFinal("DNDM_Console_L_Faction".Translate(f.Name), "DNDM_Console_Faction_Warn".Translate(p.LabelShortCap, f.Name), () => p.SetFaction(f));
                    return;
                }
            }
            // nothing to pick: the pawn's recent ledger
            Lay l = new Lay(r.x, r.y, r.width);
            Head(l, "DNDM_Console_H_Recent".Translate());
            var comp = GameComponent_DNDMConsole.Get();
            if (comp == null) return;
            Text.Font = GameFont.Tiny;
            int shown = 0;
            for (int i = comp.ledger.Count - 1; i >= 0 && shown < 14 && l.y < r.yMax - 20f; i--)
            {
                ConsoleLedgerEntry e = comp.ledger[i];
                if (e.pawnId != p.thingIDNumber) continue;
                string line = (e.final ? "DNDM_Console_FinalMark".Translate().ToString() + " " : "") + e.text;
                float h = Text.CalcHeight(line, l.w);
                Widgets.Label(l.Next(h), line);
                shown++;
            }
            if (shown == 0) { GUI.color = Color.gray; Widgets.Label(l.Next(40f), "DNDM_Console_LedgerEmptyPawn".Translate()); GUI.color = Color.white; }
            Text.Font = GameFont.Small;
        }

        // ================================================================ Skills
        void PageSkills(Rect r)
        {
            Pawn p = pawn;
            Lay l = BeginScroll("sk", r);
            Rect[] top = Cols(l.Next(), 110f, 60f, 70f, 0f, 0f, 0f);
            LabelMid(top[0], "DNDM_Console_AllTo".Translate());
            int all = IntField(top[1], "all", 20, 0, 20);
            if (Btn(top[2], "DNDM_Console_Set".Translate()))
                Run("DNDM_Console_L_AllSkills".Translate(all), ConsoleAspect.Skills, () => ConsoleOps.AllSkills(p, all));
            if (Btn(top[3], "DNDM_Console_AllMajor".Translate()))
                Run("DNDM_Console_L_AllMajor".Translate(), ConsoleAspect.Skills, () => ConsoleOps.AllPassions(p, Passion.Major));
            if (Btn(top[4], "DNDM_Console_AllMinor".Translate()))
                Run("DNDM_Console_L_AllMinor".Translate(), ConsoleAspect.Skills, () => ConsoleOps.AllPassions(p, Passion.Minor));
            if (Btn(top[5], "DNDM_Console_AllNone".Translate()))
                Run("DNDM_Console_L_AllNone".Translate(), ConsoleAspect.Skills, () => ConsoleOps.AllPassions(p, Passion.None));
            l.Skip(6f);
            foreach (SkillRecord s in p.skills.skills)
            {
                SkillDef d = s.def;
                Rect row = l.Next();
                Widgets.DrawHighlightIfMouseover(row);
                Rect[] c = Cols(row, 120f, 50f, 50f, 26f, 26f, 26f, 26f, 26f, 0f);
                LabelMid(c[0], d.skillLabel.CapitalizeFirst(), s.TotallyDisabled ? Color.gray : (Color?)null);
                int lv = IntField(c[1], "sk" + d.defName, s.Level, 0, 20);
                if (Btn(c[2], "DNDM_Console_Set".Translate(), null, lv == s.Level ? "DNDM_Console_Same".Translate().ToString() : null))
                    Run("DNDM_Console_L_Skill".Translate(d.skillLabel, lv), ConsoleAspect.Skills, () => ConsoleOps.SetSkill(p, d, lv));
                if (Btn(c[3], "-", null, s.Level <= 0 ? "" : null))
                    Run("DNDM_Console_L_Skill".Translate(d.skillLabel, s.Level - 1), ConsoleAspect.Skills, () => ConsoleOps.SetSkill(p, d, s.Level - 1));
                if (Btn(c[4], "+", null, s.Level >= 20 ? "" : null))
                    Run("DNDM_Console_L_Skill".Translate(d.skillLabel, s.Level + 1), ConsoleAspect.Skills, () => ConsoleOps.SetSkill(p, d, s.Level + 1));
                PassionButton(c[5], p, s, Passion.None, null);
                PassionButton(c[6], p, s, Passion.Minor, SkillUI.PassionMinorIcon);
                PassionButton(c[7], p, s, Passion.Major, SkillUI.PassionMajorIcon);
                Rect bar = c[8].ContractedBy(0f, 5f);
                Widgets.FillableBar(bar, s.Level / 20f);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(bar, s.TotallyDisabled ? "DNDM_Console_SkillDisabled".Translate().ToString() : s.Level + " / 20");
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }
            if (p.skills.skills.Any(s => s.TotallyDisabled)) Note(l, "DNDM_Console_SkillDisabledNote".Translate());
            EndScroll("sk", l);
        }

        void PassionButton(Rect r, Pawn p, SkillRecord s, Passion passion, Texture2D icon)
        {
            if (s.passion == passion) Widgets.DrawBoxSolid(r, new Color(0.55f, 0.16f, 0.12f, 0.6f));
            bool click;
            if (icon != null) click = Widgets.ButtonImage(r.ContractedBy(3f), icon);
            else click = Widgets.ButtonText(r, "-", drawBackground: false);
            string label = passion == Passion.None ? "DNDM_Console_PassionNone".Translate() : passion == Passion.Minor ? "DNDM_Console_PassionMinor".Translate() : "DNDM_Console_PassionMajor".Translate();
            TooltipHandler.TipRegion(r, label);
            if (click && s.passion != passion)
                Run("DNDM_Console_L_Passion".Translate(s.def.skillLabel, label), ConsoleAspect.Skills, () => ConsoleOps.SetPassion(p, s.def, passion));
        }

        // ================================================================ Traits
        void PageTraits(Rect r)
        {
            Pawn p = pawn;
            float lw = r.width * 0.45f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay l = BeginScroll("tr", left);
            Head(l, "DNDM_Console_H_Traits".Translate(p.story.traits.allTraits.Count));
            Trait remove = null;
            foreach (Trait t in p.story.traits.allTraits)
            {
                Rect row = l.Next();
                Widgets.DrawHighlightIfMouseover(row);
                Rect[] c = Cols(row, 0f, 26f);
                string label = t.LabelCap + (t.sourceGene != null ? " (" + "DNDM_Console_FromGene".Translate(t.sourceGene.LabelCap) + ")" : "") + (t.Suppressed ? " (" + "DNDM_Console_Suppressed".Translate() + ")" : "");
                LabelMid(c[0], label, t.sourceGene != null ? Color.gray : (Color?)null);
                TooltipHandler.TipRegion(c[0], t.TipString(p));
                if (t.sourceGene == null && Widgets.ButtonImage(c[1].ContractedBy(4f), TexButton.Delete)) remove = t;
            }
            if (remove != null) Run("DNDM_Console_L_TraitOff".Translate(remove.LabelCap), ConsoleAspect.Traits | ConsoleAspect.Abilities | ConsoleAspect.Skills, () => ConsoleOps.RemoveTrait(p, remove));
            if (p.story.traits.allTraits.Count == 0) Note(l, "DNDM_Console_NoTraits".Translate());
            l.Skip(6f);
            Note(l, "DNDM_Console_TraitNote".Translate());
            EndScroll("tr", l);

            if (Picker("traits", right, TraitOpts, o => o.label, out TraitOpt pickT, o =>
                {
                    if (p.story.traits.HasTrait(o.def, o.degree)) return (Good, null, "DNDM_Console_HasIt".Translate().ToString());
                    List<Trait> way = ConsoleOps.TraitsInTheWay(p, o.def);
                    if (way.Any(t => t.sourceGene != null)) return (null, null, "DNDM_Console_GeneBlocks".Translate(string.Join(", ", way.Where(t => t.sourceGene != null).Select(t => t.LabelCap))).ToString());
                    if (way.Count > 0) return (Warn, "DNDM_Console_Replaces".Translate(string.Join(", ", way.Select(t => t.LabelCap))).ToString(), null);
                    return (null, o.def.DataAtDegree(o.degree).description, null);
                }, "DNDM_Console_AddTrait".Translate()))
            {
                TraitOpt o = pickT;
                Run("DNDM_Console_L_TraitOn".Translate(o.label), ConsoleAspect.Traits | ConsoleAspect.Abilities | ConsoleAspect.Skills, () => ConsoleOps.AddTrait(p, o.def, o.degree));
            }
        }

        // ================================================================ Health
        void PageHealth(Rect r)
        {
            Pawn p = pawn;
            float lw = r.width * 0.52f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay l = BeginScroll("he", left);
            Rect[] c = Cols(l.Next(), 0f, 0f);
            int healable = p.health.hediffSet.hediffs.Count(h => ConsoleOps.HealRemoves(p, h));
            int missing = p.health.hediffSet.GetMissingPartsCommonAncestors().Count;
            if (Btn(c[0], "DNDM_Console_HealAll".Translate() + " (" + (healable + missing) + ")", "DNDM_Console_HealAll_Tip".Translate()))
                Run("DNDM_Console_L_HealAll".Translate(), ConsoleAspect.Health, () => ConsoleOps.HealAll(p));
            if (Btn(c[1], "DNDM_Console_RestoreAll".Translate() + " (" + missing + ")", null, missing == 0 ? "DNDM_Console_NothingMissing".Translate().ToString() : null))
                Run("DNDM_Console_L_RestoreAll".Translate(), ConsoleAspect.Health, () => ConsoleOps.RestoreAllParts(p));
            Head(l, "DNDM_Console_H_Hediffs".Translate(p.health.hediffSet.hediffs.Count));
            Hediff remove = null;
            foreach (Hediff h in p.health.hediffSet.hediffs)
            {
                Rect row = l.Next(24f);
                Widgets.DrawHighlightIfMouseover(row);
                Rect[] cc = Cols(row, 0f, 70f, 24f);
                string label = h.LabelCap + (h.Part != null ? " (" + h.Part.LabelCap + ")" : "");
                LabelMid(cc[0], label, h.def.isBad ? (Color?)null : Good);
                TooltipHandler.TipRegion(cc[0], h.GetTooltip(p, false));
                Text.Font = GameFont.Tiny;
                LabelMid(cc[1], h.Severity.ToString("0.##"), Color.gray);
                Text.Font = GameFont.Small;
                if (Widgets.ButtonImage(cc[2].ContractedBy(3f), TexButton.Delete)) remove = h;
                TooltipHandler.TipRegion(cc[2], h is Hediff_MissingPart ? "DNDM_Console_RestorePart".Translate() : "DNDM_Console_RemoveHediff".Translate());
            }
            if (remove != null)
                Run((remove is Hediff_MissingPart ? "DNDM_Console_L_Restore" : "DNDM_Console_L_HediffOff").Translate(remove.LabelCap + (remove.Part != null ? " (" + remove.Part.Label + ")" : "")), ConsoleAspect.Health | ConsoleAspect.Abilities, () => ConsoleOps.RemoveHediff(p, remove));
            EndScroll("he", l);

            // add any hediff: part (auto = surgery part of the implant) and severity, then pick
            Rect[] top = Cols(new Rect(right.x, right.y, right.width, RowH), 0f, 60f, 60f);
            string partLabel = hediffPartChosen ? (hediffPart?.LabelCap ?? "DNDM_Console_WholeBody".Translate().ToString()) : "DNDM_Console_PartAuto".Translate().ToString();
            if (Btn(top[0], "DNDM_Console_Part".Translate(partLabel), "DNDM_Console_Part_Tip".Translate()))
            {
                var opts = new List<FloatMenuOption>
                {
                    new FloatMenuOption("DNDM_Console_PartAuto".Translate(), () => { hediffPartChosen = false; hediffPart = null; }),
                    new FloatMenuOption("DNDM_Console_WholeBody".Translate(), () => { hediffPartChosen = true; hediffPart = null; }),
                };
                foreach (BodyPartRecord part in p.health.hediffSet.GetNotMissingParts().OrderBy(x => x.Label))
                {
                    BodyPartRecord local = part;
                    opts.Add(new FloatMenuOption(part.LabelCap, () => { hediffPartChosen = true; hediffPart = local; }));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            LabelMid(top[1], "DNDM_Console_Severity".Translate());
            float sev = NumField(top[2], "sev", 0f, 0f, 1000f);
            TooltipHandler.TipRegion(top[2], "DNDM_Console_Severity_Tip".Translate());
            Rect pr = new Rect(right.x, right.y + RowH + Gap, right.width, right.height - RowH - Gap);
            if (Picker("hediffs", pr, HediffDefs, HediffLabel, out HediffDef hd, d => (null, d.description, null), "DNDM_Console_AddHediff".Translate()))
            {
                BodyPartRecord part = hediffPartChosen ? hediffPart : ConsoleOps.DefaultPart(p, hd);
                float s = sev;
                Run("DNDM_Console_L_HediffOn".Translate(HediffLabel(hd) + (part != null ? " (" + part.Label + ")" : "")), ConsoleAspect.Health | ConsoleAspect.Abilities, () => ConsoleOps.AddHediff(p, hd, part, s));
            }
        }

        // ================================================================ Needs
        void PageNeeds(Rect r)
        {
            Pawn p = pawn;
            var comp = GameComponent_DNDMConsole.Get();
            bool hasMood = p.needs.mood?.thoughts?.memories != null;
            float lw = hasMood ? r.width * 0.5f : r.width;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Lay l = BeginScroll("ne", left);
            Rect[] top = Cols(l.Next(), 0f, 0f);
            if (Btn(top[0], "DNDM_Console_FillAll".Translate()))
                Run("DNDM_Console_L_FillAll".Translate(), ConsoleAspect.Needs, () => ConsoleOps.FillAll(p));
            if (comp != null && Btn(top[1], "DNDM_Console_FreezeAll".Translate(), "DNDM_Console_Freeze_Tip".Translate()))
                Run("DNDM_Console_L_FreezeAll".Translate(), ConsoleAspect.Frozen | ConsoleAspect.Needs, () =>
                {
                    foreach (Need n in p.needs.AllNeeds) { comp.SetFrozen(p, n.def, true); ConsoleOps.FillNeed(n); }
                });
            l.Skip(4f);
            foreach (Need n in p.needs.AllNeeds.ToList())
            {
                Rect row = l.Next();
                Rect[] c = Cols(row, 110f, 0f, 50f, 80f);
                LabelMid(c[0], n.LabelCap);
                Widgets.FillableBar(c[1].ContractedBy(0f, 6f), n.CurLevelPercentage);
                Text.Font = GameFont.Tiny;
                LabelMid(c[2], n.CurLevelPercentage.ToStringPercent(), Color.gray);
                Text.Font = GameFont.Small;
                Need local = n;
                if (Btn(c[3], "DNDM_Console_Fill".Translate()))
                    Run("DNDM_Console_L_Fill".Translate(n.LabelCap), ConsoleAspect.Needs, () => ConsoleOps.FillNeed(local));
                if (comp != null)
                {
                    bool fr = comp.IsFrozen(p, n.def), was = fr;
                    Widgets.CheckboxLabeled(l.Next(22f), "    " + "DNDM_Console_Freeze".Translate(), ref fr);
                    if (fr != was)
                        Run((fr ? "DNDM_Console_L_Freeze" : "DNDM_Console_L_Unfreeze").Translate(n.LabelCap), ConsoleAspect.Frozen | ConsoleAspect.Needs, () =>
                        {
                            comp.SetFrozen(p, local.def, fr);
                            if (fr) ConsoleOps.FillNeed(local);
                        });
                }
            }
            Note(l, "DNDM_Console_FreezeNote".Translate());
            EndScroll("ne", l);
            if (!hasMood) return;

            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay m = BeginScroll("mem", right);
            MemoryThoughtHandler mem = p.needs.mood.thoughts.memories;
            Head(m, "DNDM_Console_H_Memories".Translate(mem.Memories.Count));
            if (Btn(m.Next(), "DNDM_Console_ClearBad".Translate()))
                Run("DNDM_Console_L_ClearBad".Translate(), ConsoleAspect.Memories, () => ConsoleOps.ClearBadMemories(p));
            Thought_Memory remove = null;
            foreach (Thought_Memory t in mem.Memories)
            {
                Rect row = m.Next(24f);
                Widgets.DrawHighlightIfMouseover(row);
                Rect[] c = Cols(row, 0f, 50f, 24f);
                float mood = t.MoodOffset();
                string label = t.LabelCap + (t.otherPawn != null ? " (" + t.otherPawn.LabelShort + ")" : "");
                LabelMid(c[0], label);
                string val = t is Thought_MemorySocial s && mood == 0f ? s.opinionOffset.ToString("+0;-0") : mood.ToString("+0.#;-0.#");
                LabelMid(c[1], val, mood < 0f || (t is Thought_MemorySocial s2 && s2.opinionOffset < 0f) ? Warn : Good);
                if (Widgets.ButtonImage(c[2].ContractedBy(3f), TexButton.Delete)) remove = t;
            }
            if (remove != null) Run("DNDM_Console_L_MemoryOff".Translate(remove.LabelCap), ConsoleAspect.Memories, () => mem.RemoveMemory(remove));
            EndScroll("mem", m);
        }
    }
}
