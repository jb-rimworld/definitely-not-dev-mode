using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>What a console step touches; the snapshot of exactly these parts is the step's undo.</summary>
    [Flags]
    public enum ConsoleAspect
    {
        None = 0,
        Skills = 1,
        Traits = 2,
        Health = 4,
        Needs = 8,
        Memories = 16,
        Age = 32,
        Story = 64,
        Genes = 128,
        Ideo = 256,
        Relations = 512,
        Titles = 1024,
        Abilities = 2048,
        Freed = 4096,
        Frozen = 8192,
        Inspiration = 16384,
    }

    /// <summary>
    /// Captures the touched parts of one pawn before a step and puts them back on undo, through the same public calls
    /// (Level/passion fields, GainTrait/RemoveTrait, AddHediff/RemoveHediff, CurLevel, TryGainMemory/RemoveMemory,
    /// AddGene/RemoveGene/SetXenotypeDirect, SetIdeo, AddDirectRelation/RemoveDirectRelation, SetTitle,
    /// GainAbility/RemoveAbility). Objects that were removed are put back as the same objects where vanilla allows it.
    /// </summary>
    public sealed class ConsoleSnapshot
    {
        readonly Pawn p;
        readonly ConsoleAspect aspects;

        List<(SkillRecord rec, int level, float xp, Passion passion)> skills;
        List<Trait> traits;
        List<Hediff> hediffs;
        List<(Need need, float level)> needs;
        List<Thought_Memory> memories;
        long ageBio, ageChrono;
        BackstoryDef childhood, adulthood;
        string title;
        Name name;
        XenotypeDef xenotype;
        string xenotypeName;
        XenotypeIconDef xenoIcon;
        List<(Gene gene, bool xeno)> genes;
        Ideo ideo;
        float certainty;
        List<(PawnRelationDef def, Pawn other)> relations;
        List<(Faction f, RoyalTitleDef t)> titles;
        List<AbilityDef> abilities;
        bool freed;
        List<NeedDef> frozenNeeds;
        Inspiration inspiration;

        public ConsoleSnapshot(Pawn pawn, ConsoleAspect a)
        {
            p = pawn;
            aspects = a;
            if (Has(ConsoleAspect.Skills) && p.skills != null)
                skills = p.skills.skills.Select(s => (s, s.levelInt, s.xpSinceLastLevel, s.passion)).ToList();   // levelInt: Level adds gene/trait aptitudes, the setter does not
            if (Has(ConsoleAspect.Traits) && p.story?.traits != null)
                traits = p.story.traits.allTraits.ToList();
            if (Has(ConsoleAspect.Health) && p.health?.hediffSet != null)
                hediffs = p.health.hediffSet.hediffs.ToList();
            if (Has(ConsoleAspect.Needs) && p.needs != null)
                needs = p.needs.AllNeeds.Select(n => (n, n.CurLevel)).ToList();
            if (Has(ConsoleAspect.Memories) && p.needs?.mood?.thoughts?.memories != null)
                memories = p.needs.mood.thoughts.memories.Memories.ToList();
            if (Has(ConsoleAspect.Age) && p.ageTracker != null)
            {
                ageBio = p.ageTracker.AgeBiologicalTicks;
                ageChrono = p.ageTracker.AgeChronologicalTicks;
            }
            if (Has(ConsoleAspect.Story))
            {
                name = p.Name;
                if (p.story != null) { childhood = p.story.Childhood; adulthood = p.story.Adulthood; title = p.story.title; }
            }
            if (Has(ConsoleAspect.Genes) && p.genes != null)
            {
                xenotype = p.genes.Xenotype;
                xenotypeName = p.genes.xenotypeName;
                xenoIcon = p.genes.iconDef;
                genes = p.genes.Endogenes.Select(g => (g, false)).Concat(p.genes.Xenogenes.Select(g => (g, true))).ToList();
            }
            if (Has(ConsoleAspect.Ideo) && p.ideo != null) { ideo = p.ideo.Ideo; certainty = p.ideo.Certainty; }
            if (Has(ConsoleAspect.Relations) && p.relations != null)
                relations = p.relations.DirectRelations.Select(r => (r.def, r.otherPawn)).ToList();
            if (Has(ConsoleAspect.Titles) && p.royalty != null)
                titles = p.royalty.AllTitlesForReading.Select(t => (t.faction, t.def)).ToList();
            if (Has(ConsoleAspect.Abilities) && p.abilities != null)
                abilities = p.abilities.abilities.Select(x => x.def).ToList();
            if (Has(ConsoleAspect.Freed)) freed = ConsoleState.Freed.Contains(p.thingIDNumber);
            if (Has(ConsoleAspect.Frozen))
            {
                var comp = ConsoleState.Get();
                frozenNeeds = comp == null ? new List<NeedDef>() : comp.frozen.Where(f => f.pawnId == p.thingIDNumber).Select(f => f.need).ToList();
            }
            if (Has(ConsoleAspect.Inspiration)) inspiration = p.mindState?.inspirationHandler?.CurState;
        }

        bool Has(ConsoleAspect a) => (aspects & a) != 0;

        /// <summary>Puts the captured parts back. Each part is guarded on its own so one failure does not stop the rest.</summary>
        public void Restore()
        {
            Guard(() => { if (skills != null) foreach (var s in skills) { s.rec.levelInt = s.level; s.rec.xpSinceLastLevel = s.xp; s.rec.passion = s.passion; } });
            Guard(RestoreGenes); // before traits: genes bring forced traits
            Guard(RestoreTraits);
            Guard(RestoreHealth);
            Guard(RestoreAbilities);
            Guard(() => { if (needs != null) foreach (var n in needs) if (p.needs.AllNeeds.Contains(n.need)) n.need.CurLevel = n.level; });
            Guard(RestoreMemories);
            Guard(() =>
            {
                if (!Has(ConsoleAspect.Age) || p.ageTracker == null) return;
                p.ageTracker.AgeBiologicalTicks = ageBio;
                p.ageTracker.AgeChronologicalTicks = ageChrono;
            });
            Guard(() =>
            {
                if (!Has(ConsoleAspect.Story)) return;
                if (name != null) p.Name = name;
                if (p.story != null)
                {
                    if (childhood != null && p.story.Childhood != childhood) p.story.Childhood = childhood;
                    if (p.story.Adulthood != adulthood) p.story.Adulthood = adulthood;
                    p.story.title = title;
                    MeditationFocusTypeAvailabilityCache.ClearFor(p);
                }
            });
            Guard(() =>
            {
                if (!Has(ConsoleAspect.Ideo) || p.ideo == null || ideo == null) return;
                if (p.ideo.Ideo != ideo) p.ideo.SetIdeo(ideo);
                p.ideo.Debug_ReduceCertainty(p.ideo.Certainty - certainty);
            });
            Guard(RestoreRelations);
            Guard(() =>
            {
                if (titles == null) return;
                foreach (RoyalTitle t in p.royalty.AllTitlesForReading.ToList())
                    if (!titles.Any(x => x.f == t.faction)) p.royalty.SetTitle(t.faction, null, false, false, false);
                foreach (var t in titles)
                    if (p.royalty.GetCurrentTitle(t.f) != t.t) p.royalty.SetTitle(t.f, t.t, false, false, false);
            });
            Guard(() => { if (Has(ConsoleAspect.Freed)) ConsoleState.SetFreed(p, freed); });
            Guard(() =>
            {
                if (frozenNeeds == null) return;
                var comp = ConsoleState.Get();
                if (comp == null) return;
                comp.frozen.RemoveAll(f => f.pawnId == p.thingIDNumber);
                foreach (NeedDef d in frozenNeeds) comp.SetFrozen(p, d, true);
            });
            Guard(() =>
            {
                if (!Has(ConsoleAspect.Inspiration)) return;
                InspirationHandler h = p.mindState?.inspirationHandler;
                if (h != null && h.CurState != null && h.CurState != inspiration) h.EndInspiration(h.CurState);
            });
            p.Notify_DisabledWorkTypesChanged();
        }

        void Guard(Action a)
        {
            try { a(); }
            catch (Exception e) { DNDMLog.Warn("Console undo on " + p.LabelShort + ": " + e.Message); }
        }

        void RestoreTraits()
        {
            if (traits == null) return;
            TraitSet set = p.story.traits;
            foreach (Trait t in set.allTraits.ToList())
                if (!traits.Contains(t) && t.sourceGene == null) set.RemoveTrait(t);
            foreach (Trait t in traits)
                if (!set.allTraits.Contains(t) && t.sourceGene == null && !set.HasTrait(t.def)) set.GainTrait(t);
        }

        void RestoreHealth()
        {
            if (hediffs == null) return;
            Pawn_HealthTracker h = p.health;
            foreach (Hediff x in h.hediffSet.hediffs.ToList())
                if (!hediffs.Contains(x) && h.hediffSet.hediffs.Contains(x)) h.RemoveHediff(x);
            // missing parts first (they drop child hediffs on add), then everything else in the old order
            foreach (Hediff x in hediffs.Where(x => x is Hediff_MissingPart).Concat(hediffs.Where(x => !(x is Hediff_MissingPart))))
            {
                if (h.hediffSet.hediffs.Contains(x)) continue;
                if (x.Part != null && h.hediffSet.PartIsMissing(x.Part)) continue;
                h.AddHediff(x, x.Part);
                // a pregnancy (or another hediff with parents) unregistered its parents from the world pawns when it was removed;
                // vanilla registers them only in SetParents, so without this a later birth or abortion throws
                if (x is HediffWithParents hp && h.hediffSet.hediffs.Contains(x))
                {
                    Find.WorldPawns.AddPreservedPawnHediff(hp.Mother, hp);
                    Find.WorldPawns.AddPreservedPawnHediff(hp.Father, hp);
                }
            }
        }

        void RestoreAbilities()
        {
            if (abilities == null) return;
            foreach (Ability a in p.abilities.abilities.ToList())
                if (!abilities.Contains(a.def)) p.abilities.RemoveAbility(a.def);
            foreach (AbilityDef d in abilities)
                if (p.abilities.GetAbility(d) == null) p.abilities.GainAbility(d);
        }

        void RestoreMemories()
        {
            if (memories == null) return;
            MemoryThoughtHandler m = p.needs?.mood?.thoughts?.memories;
            if (m == null) return;
            foreach (Thought_Memory t in m.Memories.ToList())
                if (!memories.Contains(t)) m.RemoveMemory(t);
            foreach (Thought_Memory t in memories)
                if (!m.Memories.Contains(t)) m.TryGainMemory(t, t.otherPawn);
        }

        static readonly System.Reflection.MethodInfo addGeneObject =
            HarmonyLib.AccessTools.Method(typeof(Pawn_GeneTracker), "AddGene", new[] { typeof(Gene), typeof(bool) });

        void RestoreGenes()
        {
            if (genes == null) return;
            Pawn_GeneTracker g = p.genes;
            foreach (Gene x in g.GenesListForReading.ToList())
                if (!genes.Any(o => o.gene == x)) g.RemoveGene(x);
            foreach (var o in genes)
            {
                if (g.GenesListForReading.Contains(o.gene)) continue;
                // the same Gene object back (hemogen level, deathrest capacity and other gene state stay); def as the fallback
                bool same = false;
                if (addGeneObject != null)
                {
                    try { addGeneObject.Invoke(g, new object[] { o.gene, o.xeno }); same = g.GenesListForReading.Contains(o.gene); }
                    catch { same = false; }
                }
                if (!same) g.AddGene(o.gene.def, o.xeno);
            }
            g.SetXenotypeDirect(xenotype);
            g.xenotypeName = xenotypeName;
            g.iconDef = xenoIcon;
        }

        void RestoreRelations()
        {
            if (relations == null) return;
            foreach (DirectPawnRelation r in p.relations.DirectRelations.ToList())
                if (!relations.Any(o => o.def == r.def && o.other == r.otherPawn)) p.relations.RemoveDirectRelation(r);
            foreach (var o in relations)
                if (o.other != null && !p.relations.DirectRelationExists(o.def, o.other)) p.relations.AddDirectRelation(o.def, o.other);
        }
    }
}
