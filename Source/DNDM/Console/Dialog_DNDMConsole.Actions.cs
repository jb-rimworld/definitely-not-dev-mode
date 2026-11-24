using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Every button of the console window as one method: the page code only draws and calls these, so the in-game suites
    /// (Testing/ConsoleSuites.cs) run exactly what a click runs, with the same undo aspects and ledger lines.
    /// All act on the selected pawn (<see cref="pawn"/>) or corpse.
    /// </summary>
    public partial class Dialog_DNDMConsole
    {
        // ---------------- overview ----------------
        internal void ActDeal()
        {
            Pawn p = pawn;
            Run("DNDM_Console_L_Deal".Translate(), ConsoleAspect.Skills | ConsoleAspect.Health | ConsoleAspect.Needs | ConsoleAspect.Memories, () =>
            {
                ConsoleOps.AllSkills(p, 20);
                ConsoleOps.AllPassions(p, Passion.Major);
                ConsoleOps.HealAll(p);
                ConsoleOps.FillAll(p);
                ConsoleOps.ClearBadMemories(p);
            });
        }

        internal void ActHealAll() { Pawn p = pawn; Run("DNDM_Console_L_HealAll".Translate(), ConsoleAspect.Health, () => ConsoleOps.HealAll(p)); }
        internal void ActRestoreAll() { Pawn p = pawn; Run("DNDM_Console_L_RestoreAll".Translate(), ConsoleAspect.Health, () => ConsoleOps.RestoreAllParts(p)); }
        internal void ActFillAll() { Pawn p = pawn; Run("DNDM_Console_L_FillAll".Translate(), ConsoleAspect.Needs, () => ConsoleOps.FillAll(p)); }
        internal void ActClearBad() { Pawn p = pawn; Run("DNDM_Console_L_ClearBad".Translate(), ConsoleAspect.Memories, () => ConsoleOps.ClearBadMemories(p)); }

        internal void ActName(string first, string nick, string last)
        {
            Pawn p = pawn;
            string shown = p.Name is NameTriple ? first + " '" + nick + "' " + last : first;
            Run("DNDM_Console_L_Name".Translate(shown), ConsoleAspect.Story, () => ConsoleOps.SetName(p, first, nick, last));
        }

        internal void ActTitle(string t) { Pawn p = pawn; Run("DNDM_Console_L_Title".Translate(t), ConsoleAspect.Story, () => p.story.Title = t); }

        internal void ActBackstory(BackstoryDef b)
        {
            Pawn p = pawn;
            Run("DNDM_Console_L_Backstory".Translate(b.TitleCapFor(p.gender)), ConsoleAspect.Story | ConsoleAspect.Abilities | ConsoleAspect.Skills, () => ConsoleOps.SetBackstory(p, b));
        }

        internal void ActBioAge(float years)
        {
            Pawn p = pawn;
            Run("DNDM_Console_L_AgeBio".Translate(years.ToString("0.#")), ConsoleAspect.Age | ConsoleAspect.Health, () => ConsoleOps.SetBioAge(p, years));
        }

        internal void ActChronoAge(float years) { Pawn p = pawn; Run("DNDM_Console_L_AgeChrono".Translate(years.ToString("0.#")), ConsoleAspect.Age, () => ConsoleOps.SetChronoAge(p, years)); }

        internal void ActInspiration(InspirationDef d)
        {
            Pawn p = pawn;
            Run("DNDM_Console_L_Inspiration".Translate(d.LabelCap), ConsoleAspect.Inspiration, () =>
            {
                InspirationHandler h = p.mindState.inspirationHandler;
                if (h.Inspired) h.EndInspiration(h.CurState);
                h.TryStartInspiration(d, "DNDM_Console_Reason".Translate(), sendLetter: false);
            });
        }

        internal void ActFreed(bool on)
        {
            Pawn p = pawn;
            Run(on ? "DNDM_Console_L_Freed".Translate() : "DNDM_Console_L_Unfreed".Translate(), ConsoleAspect.Freed, () => GameComponent_DNDMConsole.SetFreed(p, on));
        }

        // ---------------- status (final) ----------------
        internal void ActRecruit() { Pawn p = pawn; RunFinal("DNDM_Console_L_Recruit".Translate(), "DNDM_Console_Recruit_Warn".Translate(p.LabelShortCap), () => ConsoleOps.Recruit(p)); }
        internal void ActRelease() { Pawn p = pawn; RunFinal("DNDM_Console_L_Release".Translate(), "DNDM_Console_Release_Warn".Translate(p.LabelShortCap), () => ConsoleOps.Release(p)); }
        internal void ActPrisoner() { Pawn p = pawn; RunFinal("DNDM_Console_L_Prisoner".Translate(), "DNDM_Console_Prisoner_Warn".Translate(p.LabelShortCap), () => ConsoleOps.MakePrisoner(p)); }
        internal void ActSlave() { Pawn p = pawn; RunFinal("DNDM_Console_L_Slave".Translate(), "DNDM_Console_Slave_Warn".Translate(p.LabelShortCap), () => ConsoleOps.MakeSlave(p)); }

        internal void ActFaction(Faction f)
        {
            Pawn p = pawn;
            RunFinal("DNDM_Console_L_Faction".Translate(f.Name), "DNDM_Console_Faction_Warn".Translate(p.LabelShortCap, f.Name), () => ConsoleOps.SetFaction(p, f));
        }

        // ---------------- skills ----------------
        internal void ActSkill(SkillDef d, int level) { Pawn p = pawn; Run("DNDM_Console_L_Skill".Translate(d.skillLabel, level), ConsoleAspect.Skills, () => ConsoleOps.SetSkill(p, d, level)); }
        internal void ActAllSkills(int level) { Pawn p = pawn; Run("DNDM_Console_L_AllSkills".Translate(level), ConsoleAspect.Skills, () => ConsoleOps.AllSkills(p, level)); }

        internal void ActAllPassions(Passion passion)
        {
            Pawn p = pawn;
            string key = passion == Passion.Major ? "DNDM_Console_L_AllMajor" : passion == Passion.Minor ? "DNDM_Console_L_AllMinor" : "DNDM_Console_L_AllNone";
            Run(key.Translate(), ConsoleAspect.Skills, () => ConsoleOps.AllPassions(p, passion));
        }

        internal void ActPassion(SkillDef d, Passion passion)
        {
            Pawn p = pawn;
            Run("DNDM_Console_L_Passion".Translate(d.skillLabel, PassionLabel(passion)), ConsoleAspect.Skills, () => ConsoleOps.SetPassion(p, d, passion));
        }

        static string PassionLabel(Passion passion) => passion == Passion.None ? "DNDM_Console_PassionNone".Translate() : passion == Passion.Minor ? "DNDM_Console_PassionMinor".Translate() : "DNDM_Console_PassionMajor".Translate();

        // ---------------- traits ----------------
        const ConsoleAspect TraitAspects = ConsoleAspect.Traits | ConsoleAspect.Abilities | ConsoleAspect.Skills;
        internal void ActTraitOn(TraitDef def, int degree, string label) { Pawn p = pawn; Run("DNDM_Console_L_TraitOn".Translate(label), TraitAspects, () => ConsoleOps.AddTrait(p, def, degree)); }
        internal void ActTraitOff(Trait t) { Pawn p = pawn; Run("DNDM_Console_L_TraitOff".Translate(t.LabelCap), TraitAspects, () => ConsoleOps.RemoveTrait(p, t)); }

        // ---------------- health ----------------
        internal void ActHediffOff(Hediff h)
        {
            Pawn p = pawn;
            Run((h is Hediff_MissingPart ? "DNDM_Console_L_Restore" : "DNDM_Console_L_HediffOff").Translate(h.LabelCap + (h.Part != null ? " (" + h.Part.Label + ")" : "")),
                ConsoleAspect.Health | ConsoleAspect.Abilities, () => ConsoleOps.RemoveHediff(p, h));
        }

        /// <summary>Adds a hediff; <paramref name="chosen"/> false = automatic part.</summary>
        internal void ActHediffOn(HediffDef hd, bool chosen, BodyPartRecord chosenPart, float severity)
        {
            Pawn p = pawn;
            BodyPartRecord part = chosen ? chosenPart : ConsoleOps.DefaultPart(p, hd);
            Run("DNDM_Console_L_HediffOn".Translate(HediffLabel(hd) + (part != null ? " (" + part.Label + ")" : "")), ConsoleAspect.Health | ConsoleAspect.Abilities,
                () => ConsoleOps.AddHediff(p, hd, part, severity));
        }

        // ---------------- needs and memories ----------------
        internal void ActFill(Need n) { Pawn p = pawn; Run("DNDM_Console_L_Fill".Translate(n.LabelCap), ConsoleAspect.Needs, () => ConsoleOps.FillNeed(n)); }

        internal void ActFreezeAll()
        {
            Pawn p = pawn;
            var comp = GameComponent_DNDMConsole.Get();
            if (comp == null) return;
            Run("DNDM_Console_L_FreezeAll".Translate(), ConsoleAspect.Frozen | ConsoleAspect.Needs, () =>
            {
                foreach (Need n in p.needs.AllNeeds) { comp.SetFrozen(p, n.def, true); ConsoleOps.FillNeed(n); }
            });
        }

        internal void ActFreeze(Need n, bool on)
        {
            Pawn p = pawn;
            var comp = GameComponent_DNDMConsole.Get();
            if (comp == null) return;
            Run((on ? "DNDM_Console_L_Freeze" : "DNDM_Console_L_Unfreeze").Translate(n.LabelCap), ConsoleAspect.Frozen | ConsoleAspect.Needs, () =>
            {
                comp.SetFrozen(p, n.def, on);
                if (on) ConsoleOps.FillNeed(n);
            });
        }

        internal void ActMemoryOff(Thought_Memory t)
        {
            Pawn p = pawn;
            Run("DNDM_Console_L_MemoryOff".Translate(t.LabelCap), ConsoleAspect.Memories, () => p.needs.mood.thoughts.memories.RemoveMemory(t));
        }

        // ---------------- social ----------------
        internal void ActClearRivals() { Pawn p = pawn; RunX("DNDM_Console_L_ClearRivals".Translate(), ConsoleAspect.Memories, () => ConsoleOps.ClearRivalries(p, out _)); }

        internal void ActBonusOne(Pawn o, float val)
        {
            Pawn p = pawn;
            Run("DNDM_Console_L_Bonus".Translate(o.LabelShort, val.ToString("+0;-0")), ConsoleAspect.Memories, () => ConsoleOps.SetOpinionBonus(p, o, val));
        }

        internal void ActBonusBoth(Pawn o, float val)
        {
            Pawn p = pawn;
            RunX("DNDM_Console_L_BonusBoth".Translate(o.LabelShort, val.ToString("+0;-0")), ConsoleAspect.Memories, () =>
            {
                var back = new ConsoleSnapshot(o, ConsoleAspect.Memories);
                ConsoleOps.SetOpinionBonus(p, o, val);
                ConsoleOps.SetOpinionBonus(o, p, val);
                return back.Restore;
            });
        }

        internal void ActLovers(Pawn o)
        {
            Pawn p = pawn;
            RunX("DNDM_Console_L_Lovers".Translate(o.LabelShort), ConsoleAspect.Relations, () =>
            {
                var back = new ConsoleSnapshot(o, ConsoleAspect.Relations);
                ConsoleOps.MakeLovers(p, o);
                return back.Restore;
            });
        }

        internal void ActBond(Pawn human, Pawn animal)
        {
            Pawn p = pawn;
            RunX("DNDM_Console_L_Bond".Translate(human.LabelShort, animal.LabelShort), ConsoleAspect.Relations, () =>
            {
                var back = new ConsoleSnapshot(p == human ? animal : human, ConsoleAspect.Relations);
                if (!ConsoleOps.Bond(human, animal)) throw new InvalidOperationException("DNDM_Console_BondRefused".Translate(animal.LabelShort));
                return back.Restore;
            });
        }

        internal void ActRelationOff(DirectPawnRelation rel)
        {
            Pawn p = pawn;
            RunX("DNDM_Console_L_RelationOff".Translate(rel.def.label, rel.otherPawn?.LabelShort ?? "?"), ConsoleAspect.Relations, () =>
            {
                var back = rel.otherPawn != null ? new ConsoleSnapshot(rel.otherPawn, ConsoleAspect.Relations) : null;
                p.relations.RemoveDirectRelation(rel);
                return back != null ? back.Restore : (Action)null;
            });
        }

        // ---------------- genes ----------------
        internal void ActGeneOn(GeneDef gd, bool xeno)
        {
            Pawn p = pawn;
            Run("DNDM_Console_L_GeneOn".Translate(Cap(gd), xeno ? "DNDM_Console_AsXenogene".Translate() : "DNDM_Console_AsGermline".Translate()), GeneAspects, () => ConsoleOps.AddGene(p, gd, xeno));
        }

        internal void ActGeneOff(Gene g) { Pawn p = pawn; Run("DNDM_Console_L_GeneOff".Translate(g.LabelCap), GeneAspects, () => ConsoleOps.RemoveGene(p, g)); }
        internal void ActXenotype(XenotypeDef xd) { Pawn p = pawn; Run("DNDM_Console_L_Xenotype".Translate(Cap(xd)), GeneAspects, () => ConsoleOps.SetXenotype(p, xd)); }

        // ---------------- faith ----------------
        internal void ActCertainty(float pct) { Pawn p = pawn; Run("DNDM_Console_L_Certainty".Translate(pct.ToString("0") + "%"), ConsoleAspect.Ideo, () => ConsoleOps.SetCertainty(p, pct / 100f)); }
        internal void ActConvert(Ideo i) { Pawn p = pawn; Run("DNDM_Console_L_Convert".Translate(i.name), ConsoleAspect.Ideo | ConsoleAspect.Memories, () => ConsoleOps.SetIdeo(p, i)); }

        // ---------------- royalty ----------------
        internal void ActRoyalTitle(Faction f, RoyalTitleDef t, bool rewards)
        {
            Pawn p = pawn;
            string label = t == null ? "DNDM_Console_NoTitle".Translate().ToString() : t.GetLabelCapFor(p);
            Run("DNDM_Console_L_Title2".Translate(label, f.Name), ConsoleAspect.Titles | ConsoleAspect.Health | ConsoleAspect.Abilities, () => ConsoleOps.SetTitle(p, f, t, rewards));
        }

        internal void ActPsylink(int level) { Pawn p = pawn; Run("DNDM_Console_L_Psylink".Translate(level), ConsoleAspect.Health | ConsoleAspect.Abilities, () => ConsoleOps.SetPsylink(p, level)); }
        internal void ActPsycasts() { Pawn p = pawn; Run("DNDM_Console_L_Psycasts".Translate(), ConsoleAspect.Abilities, () => ConsoleOps.LearnPsycasts(p)); }

        // ---------------- anomaly ----------------
        internal void ActGhoul() { Pawn p = pawn; RunFinal("DNDM_Console_L_Ghoul".Translate(), "DNDM_Console_Ghoul_Warn".Translate(p.LabelShortCap), () => MutantUtility.SetPawnAsMutantInstantly(p, MutantDefOf.Ghoul)); }
        internal void ActRevertMutant() { Pawn p = pawn; RunFinal("DNDM_Console_L_Revert".Translate(), "DNDM_Console_Revert_Warn".Translate(p.LabelShortCap), () => ConsoleOps.RevertMutant(p)); }
        internal void ActGhoulUpgrades() { Pawn p = pawn; Run("DNDM_Console_L_GhoulUp".Translate(), ConsoleAspect.Health, () => ConsoleOps.MaxGhoulUpgrades(p)); }
        internal void ActRehumanize() { Pawn p = pawn; Run("DNDM_Console_L_Rehumanize".Translate(), ConsoleAspect.Health, () => p.Rehumanize()); }
        internal void ActInhumanize() { Pawn p = pawn; Run("DNDM_Console_L_Inhumanize".Translate(), ConsoleAspect.Health, () => p.health.AddHediff(HediffDefOf.Inhumanized)); }

        // ---------------- animals, mechs, corpses ----------------
        internal void ActTame() { Pawn p = pawn; RunFinal("DNDM_Console_L_Tame".Translate(), "DNDM_Console_Tame_Warn".Translate(p.LabelShortCap), () => ConsoleOps.Recruit(p)); }
        internal void ActTrainAll() { Pawn p = pawn; RunFinal("DNDM_Console_L_Train".Translate(), "DNDM_Console_Train_Warn".Translate(p.LabelShortCap), () => ConsoleOps.TrainAll(p)); }
        internal void ActEnergy(Need_MechEnergy e) { Run("DNDM_Console_L_Energy".Translate(), ConsoleAspect.Needs, () => ConsoleOps.FillNeed(e)); }
        internal void ActMechControl() { Pawn p = pawn; RunFinal("DNDM_Console_L_Recruit".Translate(), "DNDM_Console_Recruit_Warn".Translate(p.LabelShortCap), () => ConsoleOps.Recruit(p)); }

        internal void ActResurrect()
        {
            Corpse c = corpse;
            Pawn inner = c?.InnerPawn;
            if (inner == null || ResurrectBlocked(c) != null) return;
            RunFinal("DNDM_Console_L_Resurrect".Translate(), "DNDM_Console_Resurrect_Warn".Translate(inner.LabelShortCap), () =>
            {
                if (!ConsoleOps.Resurrect(c)) throw new InvalidOperationException("DNDM_Console_ResurrectRefused".Translate(inner.LabelShortCap));
                Select(inner);
            });
        }
    }
}
