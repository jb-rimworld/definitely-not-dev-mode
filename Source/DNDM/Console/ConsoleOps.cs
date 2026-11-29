using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace DNDM
{
    /// <summary>
    /// The console's edits. Each one is the call the matching dev-mode debug action makes (Verse.DebugToolsPawns,
    /// DebugTools_Health, DebugActionsRoyalty/Ideo) or the public game method behind it. No reflection, no private fields.
    /// </summary>
    public static class ConsoleOps
    {
        // ---------------- skills (DebugToolsPawns.SetSkill / SetPassion / MaxAllSkills) ----------------
        public static void SetSkill(Pawn p, SkillDef s, int level)
        {
            SkillRecord r = p.skills?.GetSkill(s);
            if (r == null) return;
            r.Level = level;
            r.xpSinceLastLevel = r.XpRequiredForLevelUp / 2f;
        }

        public static void SetPassion(Pawn p, SkillDef s, Passion passion)
        {
            SkillRecord r = p.skills?.GetSkill(s);
            if (r != null) r.passion = passion;
        }

        public static void AllSkills(Pawn p, int level)
        {
            if (p.skills == null) return;
            foreach (SkillRecord r in p.skills.skills) { r.Level = level; r.xpSinceLastLevel = r.XpRequiredForLevelUp / 2f; }
        }

        public static void AllPassions(Pawn p, Passion passion)
        {
            if (p.skills == null) return;
            foreach (SkillRecord r in p.skills.skills) r.passion = passion;
        }

        // ---------------- traits (DebugToolsPawns.GiveTrait / RemoveAllTraits) ----------------
        /// <summary>Traits that would have to go for (def, degree): same def at another degree, or a conflict.</summary>
        public static List<Trait> TraitsInTheWay(Pawn p, TraitDef def)
        {
            var res = new List<Trait>();
            if (p.story?.traits == null) return res;
            foreach (Trait t in p.story.traits.allTraits)
                if (t.def == def || def.ConflictsWith(t)) res.Add(t);
            return res;
        }

        /// <summary>Removes what is in the way (not gene traits), then gains the trait. False if a gene trait blocks it.</summary>
        public static bool AddTrait(Pawn p, TraitDef def, int degree)
        {
            List<Trait> way = TraitsInTheWay(p, def);
            if (way.Any(t => t.sourceGene != null)) return false;
            foreach (Trait t in way) p.story.traits.RemoveTrait(t);
            p.story.traits.GainTrait(new Trait(def, degree));
            return true;
        }

        public static void RemoveTrait(Pawn p, Trait t)
        {
            if (t.sourceGene == null) p.story.traits.RemoveTrait(t);
        }

        // ---------------- health (DebugTools_Health, HealthUtility) ----------------
        /// <summary>Hediffs "heal all" removes: everything bad except implants, added parts, the mutant's own hediff and inhumanity (Anomaly page).</summary>
        public static bool HealRemoves(Pawn p, Hediff h)
        {
            if (h == null || h is Hediff_MissingPart) return false;
            if (!h.def.isBad || h is Hediff_AddedPart || h is Hediff_Implant || h.def.countsAsAddedPartOrImplant) return false;
            if (p.IsMutant && p.mutant.Hediff == h) return false;
            if (IsLifeSupport(h.def)) return false;
            if (ModsConfig.AnomalyActive && h.def == HediffDefOf.Inhumanized) return false;
            return true;
        }

        /// <summary>More Injuries: Organ Failure's ventilator, dialysis and ECMO hediffs are bad by default but are the treatment: "heal all" keeps them.</summary>
        static bool IsLifeSupport(HediffDef d)
        {
            if (d.comps == null) return false;
            for (int i = 0; i < d.comps.Count; i++)
                if (d.comps[i]?.GetType().Name.Contains("ExternalOrganSupport") == true) return true;
            return false;
        }

        public static int HealAll(Pawn p)
        {
            int n = 0;
            foreach (Hediff h in p.health.hediffSet.hediffs.ToList())
                if (HealRemoves(p, h) && p.health.hediffSet.hediffs.Contains(h)) { p.health.RemoveHediff(h); n++; }
            n += RestoreAllParts(p);
            return n;
        }

        public static int RestoreAllParts(Pawn p)
        {
            int n = 0;
            for (int guard = 0; guard < 50; guard++)
            {
                List<Hediff_MissingPart> miss = p.health.hediffSet.GetMissingPartsCommonAncestors();
                if (miss.NullOrEmpty()) break;
                p.health.RestorePart(miss[0].Part);
                n++;
            }
            return n;
        }

        public static void RemoveHediff(Pawn p, Hediff h)
        {
            if (h is Hediff_MissingPart mp) p.health.RestorePart(mp.Part);
            else if (p.health.hediffSet.hediffs.Contains(h)) p.health.RemoveHediff(h);
        }

        /// <summary>Same as the debug "Add hediff" (AddHediff + PostDebugAdd); severity &lt;= 0 keeps the def's start value.</summary>
        public static Hediff AddHediff(Pawn p, HediffDef def, BodyPartRecord part, float severity)
        {
            if (part != null && p.health.hediffSet.PartIsMissing(part)) part = null;
            Hediff h = p.health.AddHediff(def, part);
            h.PostDebugAdd();
            if (severity > 0f && p.health.hediffSet.hediffs.Contains(h)) h.Severity = severity;
            return h;
        }

        /// <summary>Default part for an implant: the first fixed part of a surgery recipe that installs it, else the def's default part, else whole body.</summary>
        public static BodyPartRecord DefaultPart(Pawn p, HediffDef def)
        {
            List<BodyPartRecord> parts = p.RaceProps.body.AllParts;
            foreach (RecipeDef r in DefDatabase<RecipeDef>.AllDefsListForReading)
            {
                if (r.addsHediff != def || r.appliedOnFixedBodyParts.NullOrEmpty()) continue;
                foreach (BodyPartDef bd in r.appliedOnFixedBodyParts)
                {
                    BodyPartRecord rec = parts.FirstOrDefault(x => x.def == bd && !p.health.hediffSet.PartIsMissing(x) && !p.health.hediffSet.hediffs.Any(h => h.Part == x && h.def == def));
                    if (rec != null) return rec;
                }
            }
            if (def.defaultInstallPart != null)
                return parts.FirstOrDefault(x => x.def == def.defaultInstallPart && !p.health.hediffSet.PartIsMissing(x));
            if (typeof(Hediff_Injury).IsAssignableFrom(def.hediffClass) || typeof(Hediff_MissingPart).IsAssignableFrom(def.hediffClass))
                return parts.FirstOrDefault(x => x.depth == BodyPartDepth.Outside && !p.health.hediffSet.PartIsMissing(x) && x.parent != null);
            return null;
        }

        // ---------------- needs and memories ----------------
        public static void FillNeed(Need n) => n.CurLevel = n.MaxLevel;

        public static void FillAll(Pawn p)
        {
            if (p.needs == null) return;
            foreach (Need n in p.needs.AllNeeds) FillNeed(n);
        }

        /// <summary>Removes every memory with a negative mood effect (and negative social memories). Returns how many.</summary>
        public static int ClearBadMemories(Pawn p)
        {
            MemoryThoughtHandler m = p.needs?.mood?.thoughts?.memories;
            if (m == null) return 0;
            int n = 0;
            foreach (Thought_Memory t in m.Memories.ToList())
            {
                bool bad = t.MoodOffset() < 0f || (t is Thought_MemorySocial s && s.opinionOffset < 0f);
                if (bad) { m.RemoveMemory(t); n++; }
            }
            return n;
        }

        // ---------------- age and story ----------------
        public const long TicksPerYear = 3600000L;

        /// <summary>Older: DebugSetAge (birthdays fire like in vanilla). Younger: the AgeBiologicalTicks setter (life stage recalculated).</summary>
        public static void SetBioAge(Pawn p, float years)
        {
            long target = (long)(Mathf.Max(0f, years) * TicksPerYear);
            if (target > p.ageTracker.AgeBiologicalTicks) p.ageTracker.DebugSetAge(target);
            else p.ageTracker.AgeBiologicalTicks = target;
            if (p.ageTracker.AgeChronologicalTicks < p.ageTracker.AgeBiologicalTicks)
                p.ageTracker.AgeChronologicalTicks = p.ageTracker.AgeBiologicalTicks;
        }

        public static void SetChronoAge(Pawn p, float years)
        {
            long target = (long)(Mathf.Max(0f, years) * TicksPerYear);
            p.ageTracker.AgeChronologicalTicks = Math.Max(target, p.ageTracker.AgeBiologicalTicks);
        }

        public static void SetBackstory(Pawn p, BackstoryDef b)
        {
            if (b.slot == BackstorySlot.Adulthood) p.story.Adulthood = b; else p.story.Childhood = b;
            MeditationFocusTypeAvailabilityCache.ClearFor(p);
            p.Notify_DisabledWorkTypesChanged();
        }

        public static void SetName(Pawn p, string first, string nick, string last)
        {
            if (p.Name is NameTriple)
                p.Name = new NameTriple(first.NullOrEmpty() ? "?" : first, nick.NullOrEmpty() ? first : nick, last ?? "");
            else
                p.Name = new NameSingle(nick.NullOrEmpty() ? first : nick);
        }

        // ---------------- social ----------------
        public static ThoughtDef FavorDef => DefDatabase<ThoughtDef>.GetNamedSilentFail("DNDM_Console_DevilsWord");

        /// <summary>Replaces the Devil's opinion memory of <paramref name="p"/> about <paramref name="other"/>; 0 removes it.</summary>
        public static bool SetOpinionBonus(Pawn p, Pawn other, float value)
        {
            MemoryThoughtHandler m = p.needs?.mood?.thoughts?.memories;
            ThoughtDef d = FavorDef;
            if (m == null || d == null || other == null) return false;
            m.RemoveMemoriesOfDefWhereOtherPawnIs(d, other);
            if (Mathf.Abs(value) < 0.01f) return true;
            var t = (Thought_MemorySocial)ThoughtMaker.MakeThought(d);
            t.opinionOffset = Mathf.Clamp(value, -100f, 100f);
            m.TryGainMemory(t, other);
            return true;
        }

        public static void MakeLovers(Pawn a, Pawn b)
        {
            if (!a.relations.DirectRelationExists(PawnRelationDefOf.Lover, b))
                a.relations.AddDirectRelation(PawnRelationDefOf.Lover, b);
        }

        /// <summary>
        /// The vanilla bond (TryDevelopBondRelation with certainty: tale, thoughts). Where vanilla would refuse (too dumb an animal, a
        /// psychopath, a bond factor of 0, an ideoligion against it, an animal bonded elsewhere), the Devil adds the relation anyway.
        /// Only real animals.
        /// </summary>
        public static bool Bond(Pawn humanlike, Pawn animal)
        {
            if (!animal.IsAnimal || !humanlike.RaceProps.Humanlike) return false;
            if (humanlike.relations.DirectRelationExists(PawnRelationDefOf.Bond, animal)) return true;
            if (RelationsUtility.TryDevelopBondRelation(humanlike, animal, 999999f)) return true;
            humanlike.relations.AddDirectRelation(PawnRelationDefOf.Bond, animal);
            return true;
        }

        /// <summary>
        /// Removes negative social memories between <paramref name="p"/> and everyone on the map, in both directions.
        /// Returns the undo (puts the same memories back). Opinions from situational thoughts (looks, ideoligion) stay.
        /// </summary>
        public static Action ClearRivalries(Pawn p, out int count)
        {
            var removed = new List<(Pawn owner, Thought_Memory t)>();
            IEnumerable<Pawn> others = p.MapHeld != null ? p.MapHeld.mapPawns.AllPawns.Where(x => x != p && x.RaceProps.Humanlike) : Enumerable.Empty<Pawn>();
            void Strip(Pawn owner, Func<Thought_MemorySocial, bool> which)
            {
                MemoryThoughtHandler m = owner.needs?.mood?.thoughts?.memories;
                if (m == null) return;
                foreach (Thought_Memory t in m.Memories.ToList())
                    if (t is Thought_MemorySocial s && s.opinionOffset < 0f && which(s)) { m.RemoveMemory(t); removed.Add((owner, t)); }
            }
            Strip(p, s => s.otherPawn != null);
            foreach (Pawn o in others) Strip(o, s => s.otherPawn == p);
            count = removed.Count;
            return () =>
            {
                foreach (var (owner, t) in removed)
                {
                    MemoryThoughtHandler m = owner.needs?.mood?.thoughts?.memories;
                    if (m != null && !m.Memories.Contains(t) && t.otherPawn != null) m.TryGainMemory(t, t.otherPawn);
                }
            };
        }

        // ---------------- status (cannot be undone) ----------------
        /// <summary>DebugToolsPawns.Recruit / TameAnimal: InteractionWorker_RecruitAttempt.DoRecruit without a recruiter (no letter, no tale); mechs SetFaction.</summary>
        public static void Recruit(Pawn p)
        {
            if (p.Faction == Faction.OfPlayer && !p.IsPrisoner && !p.IsSlave) return;
            if (p.RaceProps.IsMechanoid) { if (p.Faction != Faction.OfPlayer) p.SetFaction(Faction.OfPlayer); return; }
            InteractionWorker_RecruitAttempt.DoRecruit(null, p, false);
        }

        /// <summary>
        /// A real capture (Pawn_GuestTracker.CapturedBy without a capturing pawn): the home faction takes the vanilla goodwill hit for a
        /// captured member (the warning says so), the pawn leaves its group, no tale. A pawn without a home faction just becomes a prisoner.
        /// </summary>
        public static void MakePrisoner(Pawn p)
        {
            if (p.HomeFaction != null && p.HomeFaction != Faction.OfPlayer) p.guest.CapturedBy(Faction.OfPlayer);
            else p.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
        }

        /// <summary>
        /// Moves a pawn to another faction. Vanilla's SetFaction leaves a pawn of another faction on your map without a group, standing
        /// around; so a pawn that ends up there gets the group a vanilla pawn of that faction would have: hostile = attacks the colony,
        /// otherwise it walks off the map to its new people. Prisoners and slaves keep their status (vanilla rule of SetFaction).
        /// </summary>
        public static void SetFaction(Pawn p, Faction f)
        {
            if (p.Faction == f) return;
            if (p.IsPrisonerOfColony || p.IsSlaveOfColony) { p.SetFaction(f); return; }
            p.SetFaction(f);
            if (f == Faction.OfPlayer || !p.Spawned || p.Dead || p.Downed || p.GetLord() != null) return;
            Map map = p.Map;
            if (p.jobs != null) p.jobs.StopAll();
            if (f.HostileTo(Faction.OfPlayer))
                Verse.AI.Group.LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, canKidnap: false, canTimeoutOrFlee: true, canSteal: false), map, new[] { p });
            else
                Verse.AI.Group.LordMaker.MakeNewLord(f, new Verse.AI.Group.LordJob_ExitMapBest(Verse.AI.LocomotionUrgency.Walk, canDig: false, canDefendSelf: true), map, new[] { p });
        }

        /// <summary>DebugToolsPawns.AddGuest(Slave) path (Ideology).</summary>
        public static void MakeSlave(Pawn p)
        {
            p.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Slave);
        }

        public static void Release(Pawn p)
        {
            if (p.IsSlaveOfColony) GenGuest.SlaveRelease(p);
            else if (p.IsPrisonerOfColony) GenGuest.PrisonerRelease(p);
        }

        public static bool Resurrect(Corpse c)
        {
            Pawn p = c?.InnerPawn;
            return p != null && p.Dead && ResurrectionUtility.TryResurrect(p);
        }

        // ---------------- genes (Biotech; DebugToolsPawns.AddGene / RemoveGene / SetXenotype) ----------------
        public static void AddGene(Pawn p, GeneDef d, bool xenogene) => p.genes?.AddGene(d, xenogene);
        public static void RemoveGene(Pawn p, Gene g) => p.genes?.RemoveGene(g);
        public static void SetXenotype(Pawn p, XenotypeDef x) => p.genes?.SetXenotype(x);

        // ---------------- ideoligion (Ideology) ----------------
        public static void SetIdeo(Pawn p, Ideo i)
        {
            if (p.ideo != null && p.ideo.Ideo != i) p.ideo.SetIdeo(i);
        }

        /// <summary>Pawn_IdeoTracker.Debug_ReduceCertainty by the difference (the debug "Certainty - 20%" call).</summary>
        public static void SetCertainty(Pawn p, float pct)
        {
            if (p.ideo == null) return;
            float target = Mathf.Clamp(pct, 0.01f, 1f);
            p.ideo.Debug_ReduceCertainty(p.ideo.Certainty - target);
        }

        // ---------------- royalty ----------------
        public static IEnumerable<Faction> TitleFactions()
            => Find.FactionManager.AllFactions.Where(f => !f.Hidden && f.def.RoyalTitlesAwardableInSeniorityOrderForReading.Count > 0);

        public static void SetTitle(Pawn p, Faction f, RoyalTitleDef t, bool rewards) => p.royalty.SetTitle(f, t, rewards, false, false);

        /// <summary>DebugToolsPawns.GivePsylink: add the amplifier to the brain if missing, then ChangeLevel without letters; 0 removes it.</summary>
        public static void SetPsylink(Pawn p, int level)
        {
            Hediff_Psylink h = p.GetMainPsylinkSource();
            int max = (int)HediffDefOf.PsychicAmplifier.maxSeverity;
            level = Mathf.Clamp(level, 0, max);
            if (level == 0) { if (h != null) p.health.RemoveHediff(h); return; }
            if (h == null)
            {
                BodyPartRecord brain = p.health.hediffSet.GetBrain();
                if (brain == null) return;
                h = (Hediff_Psylink)HediffMaker.MakeHediff(HediffDefOf.PsychicAmplifier, p, brain);
                h.suppressPostAddLetter = true;
                p.health.AddHediff(h);
            }
            h.ChangeLevel(level - h.level, false);
        }

        /// <summary>Every psycast up to the pawn's psylink level (DebugToolsPawns.GiveAbility, filtered).</summary>
        public static int LearnPsycasts(Pawn p)
        {
            int lvl = p.GetPsylinkLevel(), n = 0;
            foreach (AbilityDef d in DefDatabase<AbilityDef>.AllDefsListForReading)
                if (d.IsPsycast && d.level <= lvl && p.abilities.GetAbility(d) == null) { p.abilities.GainAbility(d); n++; }
            return n;
        }

        // ---------------- anomaly ----------------
        /// <summary>DebugToolsPawns.MaxGhoulUpgrades.</summary>
        public static void MaxGhoulUpgrades(Pawn p)
        {
            BodyPartRecord torso = p.health.hediffSet.GetBodyPartRecord(BodyPartDefOf.Torso);
            BodyPartRecord heart = p.health.hediffSet.GetBodyPartRecord(BodyPartDefOf.Heart);
            if (!p.health.hediffSet.HasHediff(HediffDefOf.GhoulBarbs)) p.health.AddHediff(HediffDefOf.GhoulBarbs, torso);
            if (!p.health.hediffSet.HasHediff(HediffDefOf.GhoulPlating)) p.health.AddHediff(HediffDefOf.GhoulPlating, torso);
            if (heart != null && !p.health.hediffSet.HasHediff(HediffDefOf.AdrenalHeart)) p.health.AddHediff(HediffDefOf.AdrenalHeart, heart);
        }

        /// <summary>DebugToolsPawns.RevertMutant.</summary>
        public static void RevertMutant(Pawn p)
        {
            if (!p.IsMutant) return;
            p.mutant.Revert();
            p.mutant = null;
        }

        // ---------------- animals and mechs ----------------
        /// <summary>DebugToolsPawns.TrainAnimal: everything the animal can be assigned to, complete.</summary>
        public static int TrainAll(Pawn p)
        {
            if (p.training == null) return 0;
            int n = 0;
            foreach (TrainableDef td in TrainableUtility.TrainableDefsInListOrder)
                if (!p.training.HasLearned(td) && p.training.CanAssignToTrain(td).Accepted) { p.training.Train(td, null, complete: true); n++; }
            return n;
        }
    }
}
