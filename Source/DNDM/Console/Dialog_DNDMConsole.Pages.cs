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
        internal Pawn other;
        /// <summary>Opens one of the right-hand pickers by name (Childhood, Adulthood, Inspiration, Faction, Xenotype).</summary>
        internal void OpenPick(string which) { if (System.Enum.TryParse(which, out Pick k)) pick = k; }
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
            float lw = r.width * 0.54f;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Rect right = new Rect(r.x + lw + 10f, r.y, r.width - lw - 10f, r.height);
            Lay l = BeginScroll("ov", left);

            Head(l, "DNDM_Console_H_Quick".Translate());
            Rect[] q = Cols(l.Next(), 0f, 0f);
            if (Btn(q[0], "DNDM_Console_DevilsDeal".Translate(), "DNDM_Console_DevilsDeal_Tip".Translate()))
                ActDeal();
            if (Btn(q[1], "DNDM_Console_HealAll".Translate(), "DNDM_Console_HealAll_Tip".Translate()))
                ActHealAll();
            q = Cols(l.Next(), 0f, 0f);
            if (p.needs != null && Btn(q[0], "DNDM_Console_FillAll".Translate()))
                ActFillAll();
            if (p.needs?.mood != null && Btn(q[1], "DNDM_Console_ClearBad".Translate()))
                ActClearBad();

            if (p.Name != null)
            {
                Head(l, "DNDM_Console_H_Identity".Translate());
                if (p.Name is NameTriple nt)
                {
                    Rect[] c = Cols(l.Next(), 0f, 0f, 0f, 100f);
                    string f = TextField(c[0], "first", nt.First);
                    string n = TextField(c[1], "nick", nt.Nick);
                    string la = TextField(c[2], "last", nt.Last);
                    TooltipHandler.TipRegion(c[0], "DNDM_Console_First".Translate());
                    TooltipHandler.TipRegion(c[1], "DNDM_Console_Nick".Translate());
                    TooltipHandler.TipRegion(c[2], "DNDM_Console_Last".Translate());
                    if (Btn(c[3], "DNDM_Console_Rename".Translate()))
                        ActName(f, n, la);
                }
                else
                {
                    Rect[] c = Cols(l.Next(), 0f, 100f);
                    string n = TextField(c[0], "single", p.Name.ToStringShort);
                    if (Btn(c[1], "DNDM_Console_Rename".Translate()))
                        ActName(n, n, null);
                }
                if (p.story != null)
                {
                    Rect[] c = Cols(l.Next(), 110f, 0f, 80f);
                    LabelMid(c[0], "DNDM_Console_Title".Translate());
                    string t = TextField(c[1], "title", p.story.Title);
                    if (Btn(c[2], "DNDM_Console_Set".Translate()))
                        ActTitle(t);
                    c = Cols(l.Next(), 110f, 0f);
                    LabelMid(c[0], "DNDM_Console_Childhood".Translate());
                    if (Btn(c[1], p.story.Childhood?.TitleCapFor(p.gender) ?? "-")) pick = Pick.Childhood;
                    c = Cols(l.Next(), 110f, 0f);
                    LabelMid(c[0], "DNDM_Console_Adulthood".Translate());
                    if (Btn(c[1], p.story.Adulthood?.TitleCapFor(p.gender) ?? "-")) pick = Pick.Adulthood;
                }
            }

            if (p.ageTracker != null)
            {
                Head(l, "DNDM_Console_H_Age".Translate());
                Rect[] c = Cols(l.Next(), 160f, 70f, 70f, 0f);
                LabelMid(c[0], "DNDM_Console_AgeBio".Translate());
                float bio = NumField(c[1], "bio", (float)Math.Round(p.ageTracker.AgeBiologicalYearsFloat, 1), 0f, 100000f);
                if (Btn(c[2], "DNDM_Console_Set".Translate()))
                    ActBioAge(bio);
                LabelMid(c[3], "DNDM_Console_AgeNow".Translate(p.ageTracker.AgeBiologicalYears, p.ageTracker.AgeChronologicalYears), Color.gray);
                c = Cols(l.Next(), 160f, 70f, 70f, 0f);
                LabelMid(c[0], "DNDM_Console_AgeChrono".Translate());
                float chrono = NumField(c[1], "chrono", p.ageTracker.AgeChronologicalYears, 0f, 100000f);
                if (Btn(c[2], "DNDM_Console_Set".Translate()))
                    ActChronoAge(chrono);
                if (p.RaceProps.Humanlike) Note(l, "DNDM_Console_AgeNote".Translate());
            }

            EndScroll("ov", l);

            DrawOverviewPick(right, p);
        }

        void DrawMind(Lay l, Pawn p)
        {
            if (p.mindState?.inspirationHandler == null || !p.RaceProps.Humanlike) return;
            Head(l, "DNDM_Console_H_Mind".Translate());
            Rect[] c = Cols(l.Next(), 100f, 0f);
            LabelMid(c[0], "DNDM_Console_Inspiration".Translate());
            InspirationDef cur = p.mindState.inspirationHandler.CurStateDef;
            if (Btn(c[1], cur != null ? (string)cur.LabelCap : "DNDM_Console_Grant".Translate().ToString())) pick = Pick.Inspiration;
            bool freed = ConsoleState.Freed.Contains(p.thingIDNumber), was = freed;
            Rect fr = l.Next();
            Widgets.CheckboxLabeled(fr, "DNDM_Console_Freed".Translate(), ref freed);
            TooltipHandler.TipRegion(fr, "DNDM_Console_FreedNote".Translate());
            if (freed != was) ActFreed(freed);
        }

        /// <summary>Only the status steps that make sense for this pawn right now (a colonist sees no "recruit", a visitor no "release").</summary>
        void DrawStatus(Lay l, Pawn p)
        {
            Head(l, "DNDM_Console_H_Status".Translate());
            Note(l, "DNDM_Console_StatusNow".Translate(KindOf(p)));
            bool colony = p.Faction == Faction.OfPlayer && !p.IsPrisoner && !p.IsSlave;
            bool captive = p.IsPrisonerOfColony || p.IsSlaveOfColony;
            var steps = new List<(string label, string tip, Action act)>();
            if (!colony) steps.Add(("DNDM_Console_Recruit".Translate(), "DNDM_Console_Recruit_Tip".Translate(), ActRecruit));
            if (p.RaceProps.Humanlike && p.guest != null)
            {
                if (p.Faction != Faction.OfPlayer && !p.IsPrisonerOfColony) steps.Add(("DNDM_Console_MakePrisoner".Translate(), null, ActPrisoner));
                if (ModsConfig.IdeologyActive && !p.IsSlaveOfColony) steps.Add(("DNDM_Console_MakeSlave".Translate(), null, ActSlave));
            }
            if (captive) steps.Add(("DNDM_Console_Release".Translate(), null, ActRelease));
            for (int i = 0; i < steps.Count; i += 2)
            {
                Rect[] c = i + 1 < steps.Count ? Cols(l.Next(), 0f, 0f) : new[] { l.Next() };
                for (int k = 0; k < c.Length; k++)
                    if (Btn(c[k], steps[i + k].label, steps[i + k].tip)) steps[i + k].act();
            }
            if (Btn(l.Next(), "DNDM_Console_SetFaction".Translate(p.Faction?.Name ?? "DNDM_Console_S_NoFaction".Translate().ToString()))) pick = Pick.Faction;
        }

        void DrawOverviewPick(Rect r, Pawn p)
        {
            if (pick != Pick.None)
            {
                // a picker replaces the right column until "Back" (or another page) is chosen
                if (Widgets.ButtonText(new Rect(r.xMax - 90f, r.y, 90f, 24f), "DNDM_Console_Back".Translate())) { pick = Pick.None; return; }
                r = new Rect(r.x, r.y + 28f, r.width, r.height - 28f);
            }
            switch (pick)
            {
                case Pick.Childhood:
                case Pick.Adulthood:
                {
                    BackstorySlot slot = pick == Pick.Childhood ? BackstorySlot.Childhood : BackstorySlot.Adulthood;
                    if (Picker("bs" + slot, r, Backstories(slot), b => b.TitleCapFor(p.gender), out BackstoryDef b,
                        x => (x == (slot == BackstorySlot.Childhood ? p.story.Childhood : p.story.Adulthood) ? Good : (Color?)null, x.FullDescriptionFor(p).Resolve(), null),
                        slot == BackstorySlot.Childhood ? "DNDM_Console_Childhood".Translate() : "DNDM_Console_Adulthood".Translate()))
                        ActBackstory(b);
                    return;
                }
                case Pick.Inspiration:
                {
                    var list = DefDatabase<InspirationDef>.AllDefsListForReading;
                    if (Picker("insp", r, list, d => d.LabelCap, out InspirationDef d,
                        x => (null, x.description, x.Worker.InspirationCanOccur(p) ? null : "DNDM_Console_CannotOccur".Translate().ToString()),
                        "DNDM_Console_Inspiration".Translate()))
                        ActInspiration(d);
                    return;
                }
                case Pick.Faction:
                {
                    var list = Find.FactionManager.AllFactionsVisibleInViewOrder.ToList();
                    if (Picker("fac", r, list, f => f.Name, out Faction f,
                        x => (x == p.Faction ? Good : (Color?)null, x.def.LabelCap, x == p.Faction ? "DNDM_Console_AlreadyIs".Translate().ToString() : null),
                        "DNDM_Console_H_Faction".Translate()))
                        ActFaction(f);
                    return;
                }
            }
            // nothing to pick: mind and work, status, and what the Devil did to this pawn
            Lay l = BeginScroll("ovr", r);
            DrawMind(l, p);
            if (ConsoleModule.PageOn("Status")) DrawStatus(l, p);
            Head(l, "DNDM_Console_H_Recent".Translate());
            DrawPawnLedger(l, p);
            EndScroll("ovr", l);
        }

        /// <summary>"just now" for less than an in-game hour, else "3 hours ago" / "2 days ago".</summary>
        internal static string Ago(int tick)
        {
            int d = Find.TickManager.TicksGame - tick;
            return d < GenDate.TicksPerHour ? "DNDM_Console_JustNow".Translate().ToString() : "DNDM_Console_Ago".Translate(d.ToStringTicksToPeriod(allowSeconds: false)).ToString();
        }

        /// <summary>This pawn's ledger lines, newest first, with how long ago.</summary>
        void DrawPawnLedger(Lay l, Pawn p)
        {
            var comp = ConsoleState.Get();
            int n = 0;
            if (comp != null && p != null)
            {
                Text.Font = GameFont.Tiny;
                for (int i = comp.ledger.Count - 1; i >= 0; i--)
                {
                    ConsoleLedgerEntry e = comp.ledger[i];
                    if (e.pawnId != p.thingIDNumber) continue;
                    string line = Ago(e.tick) + "  " + (e.final ? "DNDM_Console_FinalMark".Translate().ToString() + " " : "") + e.text;
                    float h = Text.CalcHeight(line, l.w);
                    if (e.final) GUI.color = Warn;
                    Widgets.Label(l.Next(h), line);
                    GUI.color = Color.white;
                    n++;
                }
                Text.Font = GameFont.Small;
            }
            if (n == 0) Note(l, "DNDM_Console_LedgerEmptyPawn".Translate());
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
                ActAllSkills(all);
            if (Btn(top[3], "DNDM_Console_AllMajor".Translate()))
                ActAllPassions(Passion.Major);
            if (Btn(top[4], "DNDM_Console_AllMinor".Translate()))
                ActAllPassions(Passion.Minor);
            if (Btn(top[5], "DNDM_Console_AllNone".Translate()))
                ActAllPassions(Passion.None);
            l.Skip(6f);
            foreach (SkillRecord s in p.skills.skills)
            {
                SkillDef d = s.def;
                Rect row = l.Next();
                Widgets.DrawHighlightIfMouseover(row);
                Rect[] c = Cols(row, 120f, 50f, 70f, 26f, 26f, 26f, 0f);   // 70: German "Setzen" fits at 1280x720
                LabelMid(c[0], d.skillLabel.CapitalizeFirst(), s.TotallyDisabled ? Color.gray : (Color?)null);
                int lv = IntField(c[1], "sk" + d.defName, s.Level, 0, 20);
                if (Btn(c[2], "DNDM_Console_Set".Translate(), null, lv == s.Level ? "DNDM_Console_Same".Translate().ToString() : null))
                    ActSkill(d, lv);
                if (Btn(c[3], "-", null, s.Level <= 0 ? "" : null))
                    ActSkill(d, s.Level - 1);
                if (Btn(c[4], "+", null, s.Level >= 20 ? "" : null))
                    ActSkill(d, s.Level + 1);
                PassionButton(c[5], p, s);
                Rect bar = c[6].ContractedBy(0f, 5f);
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

        /// <summary>One passion button like the vanilla skill bar: shows the current passion, a click goes none, interested, burning, none.</summary>
        void PassionButton(Rect r, Pawn p, SkillRecord s)
        {
            Widgets.DrawBoxSolid(r, new Color(1f, 1f, 1f, 0.06f));
            Widgets.DrawHighlightIfMouseover(r);
            Texture2D icon = s.passion == Passion.Major ? SkillUI.PassionMajorIcon : s.passion == Passion.Minor ? SkillUI.PassionMinorIcon : null;
            if (icon != null) GUI.DrawTexture(r.ContractedBy(3f), icon);
            Passion next = s.passion == Passion.None ? Passion.Minor : s.passion == Passion.Minor ? Passion.Major : Passion.None;
            TooltipHandler.TipRegion(r, "DNDM_Console_PassionTip".Translate(PassionLabel(s.passion), PassionLabel(next)));
            if (Widgets.ButtonInvisible(r)) ActPassion(s.def, next);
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
            if (remove != null) ActTraitOff(remove);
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
                ActTraitOn(pickT.def, pickT.degree, pickT.label);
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
                ActHealAll();
            if (Btn(c[1], "DNDM_Console_RestoreAll".Translate() + " (" + missing + ")", null, missing == 0 ? "DNDM_Console_NothingMissing".Translate().ToString() : null))
                ActRestoreAll();
            // like the vanilla health tab: parts that are missing because a parent part is missing or replaced are not listed
            HediffSet set = p.health.hediffSet;
            var common = set.GetMissingPartsCommonAncestors();
            var shown = set.hediffs.Where(h => !(h is Hediff_MissingPart mp) || (common.Contains(mp) && !set.PartOrAnyAncestorHasDirectlyAddedParts(mp.Part))).ToList();
            Head(l, "DNDM_Console_H_Hediffs".Translate(shown.Count));
            Hediff remove = null;
            foreach (Hediff h in shown)
            {
                Rect row = l.Next(24f);
                Widgets.DrawHighlightIfMouseover(row);
                Rect[] cc = Cols(row, 0f, 70f, 24f);
                string label = h.LabelCap + (h.Part != null ? " (" + h.Part.LabelCap + ")" : "");
                LabelMid(cc[0], label, h.def.isBad ? (Color?)null : Good);
                TooltipHandler.TipRegion(cc[0], h.GetTooltip(p, false));
                Text.Font = GameFont.Tiny;
                if (!(h is Hediff_MissingPart) && !(h is Hediff_AddedPart)) LabelMid(cc[1], h.Severity.ToString("0.##"), Color.gray);
                Text.Font = GameFont.Small;
                if (Widgets.ButtonImage(cc[2].ContractedBy(3f), TexButton.Delete)) remove = h;
                TooltipHandler.TipRegion(cc[2], h is Hediff_MissingPart ? "DNDM_Console_RestorePart".Translate() : "DNDM_Console_RemoveHediff".Translate());
            }
            if (remove != null) ActHediffOff(remove);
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
                ActHediffOn(hd, hediffPartChosen, hediffPart, sev);
        }

        // ================================================================ Needs
        void PageNeeds(Rect r)
        {
            Pawn p = pawn;
            var comp = ConsoleState.Get();
            bool hasMood = p.needs.mood?.thoughts?.memories != null;
            float lw = hasMood ? r.width * 0.5f : r.width;
            Rect left = new Rect(r.x, r.y, lw, r.height);
            Lay l = BeginScroll("ne", left);
            Rect[] top = Cols(l.Next(), 0f, 0f);
            if (Btn(top[0], "DNDM_Console_FillAll".Translate()))
                ActFillAll();
            if (comp != null && Btn(top[1], "DNDM_Console_FreezeAll".Translate(), "DNDM_Console_Freeze_Tip".Translate()))
                ActFreezeAll();
            l.Skip(4f);
            // one row per need: name, bar, percent, Fill, and the "keep full" box in its own column
            if (comp != null)
            {
                Rect[] h = Cols(l.Next(18f), 110f, 0f, 44f, 70f, 70f);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                Widgets.Label(h[4], "DNDM_Console_Freeze".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }
            foreach (Need n in p.needs.AllNeeds.ToList())
            {
                Rect row = l.Next();
                Widgets.DrawHighlightIfMouseover(row);
                Rect[] c = Cols(row, 110f, 0f, 44f, 70f, 70f);
                LabelMid(c[0], n.LabelCap);
                Widgets.FillableBar(c[1].ContractedBy(0f, 6f), n.CurLevelPercentage);
                Text.Font = GameFont.Tiny;
                LabelMid(c[2], n.CurLevelPercentage.ToStringPercent(), Color.gray);
                Text.Font = GameFont.Small;
                Need local = n;
                if (Btn(c[3], "DNDM_Console_Fill".Translate()))
                    ActFill(local);
                if (comp != null)
                {
                    bool fr = comp.IsFrozen(p, n.def), was = fr;
                    Widgets.Checkbox(new Vector2(c[4].center.x - 12f, c[4].y + 1f), ref fr);
                    TooltipHandler.TipRegion(c[4], "DNDM_Console_Freeze_Tip".Translate());
                    if (fr != was) ActFreeze(local, fr);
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
                ActClearBad();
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
            if (remove != null) ActMemoryOff(remove);
            EndScroll("mem", m);
        }
    }
}
