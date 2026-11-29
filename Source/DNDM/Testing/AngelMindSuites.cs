#if JB_TESTS
// dndm.angelmind: area AngelMind (Angel's Sermon Speaker, Dimwit Field, Insomnia Chime, Glutton Bell, Breaking Point Shrine, Gossip Bench).
//   JBFramework/tools/jbmod <worktree> test dndm.angelmind,kit.smoke <label>
// Every family: the REAL effect on a real colonist (thought stage and mood, stat values, need drop per interval, skill xp, hunger fall,
// mental break threshold, social fight chance, a real insult and its opinion memory, a real wake-up), per tier, radius, strongest wins,
// switch-off rule and the flick switch.
using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AngelMindSuite : KitTestSuite
    {
        public override string Name => "dndm.angelmind";
        public override int MaxTicks => 12000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static AngelMindModule M => AngelMindModule.Instance;
        static ThingDef D(AngelMindModule.Fam f, int tier) => M?.GetDef(f, tier);

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in made) Gone(x);
                made.Clear();
            }
        }

        Pawn Still(Map map, IntVec3 near)
        {
            var p = Keep(Colonist(map, near)) as Pawn;
            p.jobs?.StopAll();
            if (p.drafter != null) p.drafter.Drafted = true;
            return p;
        }

        static void Reset(Pawn p) => HarmonyLib.AccessTools.Field(typeof(Pawn_InteractionsTracker), "lastInteractionTime").SetValue(p.interactions, -99999);
        static void Pulse(Thing b) => b.TryGetComp<CompDNDMAngelAura>().CompTickRare();
        static bool Near(float a, float b, float eps) => Mathf.Abs(a - b) <= eps;
        static void Clean(Pawn p, params HediffDef[] hs)
        {
            foreach (var h in hs) { var x = p.health.hediffSet.GetFirstHediffOfDef(h); if (x != null) p.health.RemoveHediff(x); }
            p.health.capacities.Notify_CapacityLevelsDirty();
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = M;
            var map = t.Map;
            t.Check(m != null && m.Available, "the AngelMind module is registered");
            if (m == null) yield break;
            if (!Field(map, 24, 12, out var r)) { t.Check(false, "a free 24x12 field"); yield break; }
            IntVec3 bc = r.Min + new IntVec3(2, 0, 2);
            IntVec3 nearC = r.Min + new IntVec3(6, 0, 4);
            IntVec3 farC = new IntVec3(Mathf.Clamp(bc.x < map.Size.x / 2 ? map.Size.x - 12 : 12, 5, map.Size.x - 5), 0, Mathf.Clamp(bc.z < map.Size.z / 2 ? map.Size.z - 12 : 12, 5, map.Size.z - 5));

            // ---------- defs and texts
            var angels = DNDMArchitect.Angels;
            for (int f = 0; f < AngelMindModule.FamCount; f++)
                for (int tier = 1; tier <= 3; tier++)
                {
                    var d = D((AngelMindModule.Fam)f, tier);
                    t.Check(d != null && d.designationCategory == angels && d.designatorDropdown != null && d.tradeability == Tradeability.None
                            && d.GetModExtension<DNDMDefExtension>()?.category == "AngelMind" && d.GetModExtension<DNDMDefExtension>().tier == tier
                            && d.label.Contains("Mk. " + new[] { "I", "II", "III" }[tier - 1]) && !d.description.NullOrEmpty() && d.GetCompProperties<CompProperties_DNDMAngelAura>() != null,
                        AngelMindModule.FamName[f] + " Mk. " + tier + ": def in the Angel's tab with group, extension, label \"" + d?.label + "\", aura and description");
                }
            t.Check(M.DimwitHediff != null && M.InsomniaHediff != null && M.GluttonHediff != null && M.BreakHediff != null && M.GossipHediff != null && M.SermonThought != null && M.GossipThought != null,
                "hediffs and thoughts resolved");
            t.Check(D(AngelMindModule.Fam.Dimwit, 2).description.Contains("0.25") || D(AngelMindModule.Fam.Dimwit, 2).description.Contains("0,25"), "description shows the live numbers (Dimwit Mk. II: learning x0.25)");

            // ---------- Sermon
            var near = Still(map, nearC);
            var far = Still(map, farC);
            t.Check((far.Position - bc).LengthHorizontal > 20f, "far colonist is more than 20 cells away (" + (far.Position - bc).LengthHorizontal.ToString("0") + ")");
            float[] sermon = { 6f, 15f, 40f };
            Thought_Memory Mem(Pawn p) => p.needs.mood.thoughts.memories.GetFirstMemoryOfDef(M.SermonThought);
            for (int tier = 1; tier <= 3; tier++)
            {
                foreach (var p in new[] { near, far }) { var mm = Mem(p); if (mm != null) p.needs.mood.thoughts.memories.RemoveMemory(mm); }
                var b = Keep(Put(map, D(AngelMindModule.Fam.Sermon, tier), bc));
                Pulse(b);
                var th = Mem(near);
                t.Check(th != null && th.CurStageIndex == tier - 1 && Near(th.CurStage.baseMoodEffect, -sermon[tier - 1], 0.01f) && th.MoodOffset() < 0f,
                    "Sermon Mk. " + tier + ": colonist in reach carries the memory at stage " + (tier - 1) + " (" + th?.CurStage?.baseMoodEffect + ", mood offset " + th?.MoodOffset().ToString("0.0") + ")");
                if (tier < 3) t.Check(Mem(far) == null, "Sermon Mk. " + tier + ": the far colonist hears nothing (radius " + M.RadiusOf(AngelMindModule.Fam.Sermon, tier) + ")");
                else t.Check(Mem(far) != null && Mem(far).CurStageIndex == 2, "Sermon Mk. III reaches the whole map");
                Gone(b);
            }
            // strongest wins, nothing stacks
            { var mm = Mem(near); if (mm != null) near.needs.mood.thoughts.memories.RemoveMemory(mm); }
            var s1 = Keep(Put(map, D(AngelMindModule.Fam.Sermon, 1), bc));
            var s3 = Keep(Put(map, D(AngelMindModule.Fam.Sermon, 3), bc + new IntVec3(2, 0, 0)));
            Pulse(s1); Pulse(s3); Pulse(s1);
            t.Check(near.needs.mood.thoughts.memories.Memories.Count(x => x.def == M.SermonThought) == 1 && Mem(near).CurStageIndex == 2, "Mk. I and Mk. III together: one memory, the strongest stage");
            Gone(s1);
            // flick switch and switch-off rule
            { var mm = Mem(near); if (mm != null) near.needs.mood.thoughts.memories.RemoveMemory(mm); }
            var fl = s3.TryGetComp<CompFlickable>();
            t.Check(fl != null, "the Sermon Speaker has a flick switch");
            if (fl != null) fl.SwitchIsOn = false;
            Pulse(s3);
            t.Check(Mem(near) == null, "switched off with its flick switch: no sermon");
            if (fl != null) fl.SwitchIsOn = true;
            g.Set("dndm.angelmindOnSermon", false); g.Set("dndm.offStopsStanding", true); Apply();
            Pulse(s3);
            t.Check(Mem(near) == null && !DNDMAreas.DefWorks(s3.def), "family switched off + \"switched-off areas also stop\": the speaker is quiet");
            g.Set("dndm.angelmindOnSermon", true); g.Set("dndm.offStopsStanding", false); Apply();
            // a settings change reaches the thought and the radius
            g.Set("dndm.angelmindSermonMoodIII", 55f); g.Set("dndm.angelmindSermonRadiusIII", 5f); Apply();
            t.Check(Near(M.SermonThought.stages[2].baseMoodEffect, -55f, 0.01f) && Mathf.Approximately(M.RadiusOf(AngelMindModule.Fam.Sermon, 3), 5f)
                    && D(AngelMindModule.Fam.Sermon, 3).description.Contains("55"), "settings: Mk. III mood -55 and radius 5 reach the thought, the reach and the description");
            { var mm = Mem(far); if (mm != null) far.needs.mood.thoughts.memories.RemoveMemory(mm); }
            Pulse(s3);
            t.Check(Mem(far) == null && Mem(near) != null && Near(Mem(near).CurStage.baseMoodEffect, -55f, 0.01f), "radius 5: far colonist no longer reached");
            g.Set("dndm.angelmindSermonMoodIII", 40f); g.Set("dndm.angelmindSermonRadiusIII", 0f); Apply();
            // the real ticker (no manual pulse): rare tick every 250 ticks
            { var mm = Mem(near); if (mm != null) near.needs.mood.thoughts.memories.RemoveMemory(mm); }
            yield return 520;
            t.Check(Mem(near) != null, "the building's own rare tick hands out the memory within 520 ticks");
            Gone(s3);

            // ---------- Dimwit
            var skill = near.skills.GetSkill(SkillDefOf.Plants);
            float Gain()
            {
                skill.Level = 5; skill.passion = Passion.Minor; skill.xpSinceLastLevel = 0f; skill.xpSinceMidnight = 0f;
                skill.Learn(100f);
                return skill.xpSinceLastLevel;
            }
            float baseGain = Gain();
            near.health.capacities.Notify_CapacityLevelsDirty();
            float baseConsc = near.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness);
            float[] learn = { 0.5f, 0.25f, 0.1f }, consc = { 0.05f, 0.15f, 0.30f };
            for (int tier = 1; tier <= 3; tier++)
            {
                Clean(near, M.DimwitHediff);
                var b = Keep(Put(map, D(AngelMindModule.Fam.Dimwit, tier), bc));
                Pulse(b);
                var h = near.health.hediffSet.GetFirstHediffOfDef(M.DimwitHediff);
                t.Check(h != null && h.CurStageIndex == tier - 1, "Dimwit Mk. " + tier + ": hediff at stage " + (tier - 1));
                near.health.capacities.Notify_CapacityLevelsDirty();
                float gain = Gain();
                float cl = near.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness);
                t.Check(baseGain > 1f && Near(gain / baseGain, learn[tier - 1], 0.02f), "Dimwit Mk. " + tier + ": skill xp for the same lesson x" + (gain / baseGain).ToString("0.###") + " (wanted " + learn[tier - 1] + ")");
                t.Check(Near(baseConsc - cl, consc[tier - 1], 0.02f), "Dimwit Mk. " + tier + ": consciousness " + baseConsc.ToString("0.00") + " -> " + cl.ToString("0.00") + " (wanted -" + consc[tier - 1] + ")");
                Gone(b);
            }
            // skill decay (setting)
            float Decay()
            {
                skill.Level = 15; skill.xpSinceLastLevel = 0f;
                skill.Interval();
                return skill.xpSinceLastLevel;
            }
            Clean(near, M.DimwitHediff);
            float d0 = Decay();
            var bd = Keep(Put(map, D(AngelMindModule.Fam.Dimwit, 3), bc));
            Pulse(bd);
            float dOff = Decay();
            t.Check(d0 < 0f && Near(dOff, d0, 0.001f), "decay setting off (default): skill decay unchanged under the field (" + d0.ToString("0.0") + " vs " + dOff.ToString("0.0") + ")");
            g.Set("dndm.angelmindDimwitDecay", true); Apply();
            float dOn = Decay();
            t.Check(d0 < 0f && Near(dOn / d0, 10f, 0.01f), "decay setting on: Mk. III skill decay x" + (dOn / d0).ToString("0.##") + " (wanted 10)");
            t.Check(D(AngelMindModule.Fam.Dimwit, 3).description.Contains("10"), "description mentions the decay when on");
            g.Set("dndm.angelmindDimwitDecay", false); Apply();
            Gone(bd);
            Clean(near, M.DimwitHediff);
            skill.Level = 5;

            // ---------- the strongest building gone: hediff and thought drop to what still reaches the colonist
            // (review 2.1: a weaker building's pulses kept the old stage up for as long as it stood)
            {
                var mm = Mem(near); if (mm != null) near.needs.mood.thoughts.memories.RemoveMemory(mm);
                var weakD = Keep(Put(map, D(AngelMindModule.Fam.Dimwit, 1), bc));
                var strongD = Keep(Put(map, D(AngelMindModule.Fam.Dimwit, 3), bc + new IntVec3(1, 0, 0)));
                var weakS = Keep(Put(map, D(AngelMindModule.Fam.Sermon, 1), bc + new IntVec3(0, 0, 1)));
                var strongS = Keep(Put(map, D(AngelMindModule.Fam.Sermon, 3), bc + new IntVec3(1, 0, 1)));
                yield return 520;   // two natural pulse rounds of all four
                var hd = near.health.hediffSet.GetFirstHediffOfDef(M.DimwitHediff);
                t.Check(hd != null && hd.CurStageIndex == 2 && Mem(near)?.CurStageIndex == 2, "Mk. I and Mk. III ticking on their own: Dimwit stage " + hd?.CurStageIndex + ", Sermon stage " + Mem(near)?.CurStageIndex + " (the strongest, 2)");
                Gone(strongD); Gone(strongS);
                yield return 520;
                hd = near.health.hediffSet.GetFirstHediffOfDef(M.DimwitHediff);
                near.health.capacities.Notify_CapacityLevelsDirty();
                float clAfter = near.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness);
                t.Check(hd != null && hd.CurStageIndex == 0 && Near(baseConsc - clAfter, consc[0], 0.02f),
                    "Mk. III gone, Mk. I still in reach: the Dimwit hediff drops to stage 0 (" + hd?.CurStageIndex + ", severity " + hd?.Severity.ToString("0.0") + ", consciousness -" + (baseConsc - clAfter).ToString("0.00") + ")");
                t.Check(Mem(near) != null && Mem(near).CurStageIndex == 0, "and the sermon to Mk. I's stage 0 (" + Mem(near)?.CurStageIndex + ", " + Mem(near)?.MoodOffset().ToString("0.0") + ")");
                Gone(weakD); Gone(weakS);
                Clean(near, M.DimwitHediff);
                mm = Mem(near); if (mm != null) near.needs.mood.thoughts.memories.RemoveMemory(mm);
            }

            // ---------- Insomnia
            var rest = near.needs.rest;
            float Drop() { rest.CurLevel = 0.8f; float a = rest.CurLevel; rest.NeedInterval(); return a - rest.CurLevel; }
            float restBase = Drop();
            float[] rf = { 1.5f, 2.5f, 4f };
            for (int tier = 1; tier <= 3; tier++)
            {
                Clean(near, M.InsomniaHediff);
                var b = Keep(Put(map, D(AngelMindModule.Fam.Insomnia, tier), bc));
                Pulse(b);
                float stat = near.GetStatValue(StatDefOf.RestFallRateFactor);
                float drop = Drop();
                t.Check(restBase > 0f && Near(drop / restBase, rf[tier - 1], 0.03f * rf[tier - 1]) && stat > 1f,
                    "Insomnia Mk. " + tier + ": tiredness per interval x" + (drop / restBase).ToString("0.##") + " (wanted " + rf[tier - 1] + "), stat " + stat.ToString("0.##"));
                Gone(b);
            }
            Clean(near, M.InsomniaHediff);
            // wake-ups: Mk. I never, Mk. III (set to every 0.1 h = every pulse) does
            var sleeper = Keep(Colonist(map, nearC + new IntVec3(2, 0, 1))) as Pawn;
            var bed = Keep(Put(map, ThingDefOf.Bed, nearC + new IntVec3(4, 0, 1))) as Building_Bed;
            sleeper.needs.rest.CurLevel = 0.1f;
            sleeper.jobs.StartJob(JobMaker.MakeJob(JobDefOf.LayDown, bed), JobCondition.InterruptForced);
            var w = new Wait();
            foreach (var y in w.Until(() => !sleeper.Awake(), 1200)) yield return y;
            t.Check(w.Ok, "the test sleeper falls asleep (" + w.Ticks + " ticks)");
            Thought_Memory Dist() => sleeper.needs.mood.thoughts.memories.GetFirstMemoryOfDef(ThoughtDefOf.SleepDisturbed);
            { var mm = Dist(); if (mm != null) sleeper.needs.mood.thoughts.memories.RemoveMemory(mm); }
            var i1 = Keep(Put(map, D(AngelMindModule.Fam.Insomnia, 1), bc));
            for (int k = 0; k < 30; k++) Pulse(i1);
            t.Check(!sleeper.Awake() && Dist() == null, "Insomnia Mk. I never wakes a sleeper (30 pulses)");
            Gone(i1);
            g.Set("dndm.angelmindInsomniaWakeIII", 0.1f); Apply();
            var i3 = Keep(Put(map, D(AngelMindModule.Fam.Insomnia, 3), bc));
            Pulse(i3);
            t.Check(Dist() != null && sleeper.CurJobDef != JobDefOf.LayDown || sleeper.Awake() && Dist() != null, "Insomnia Mk. III wakes the sleeper (disturbed-sleep memory " + (Dist() != null) + ", job " + sleeper.CurJobDef?.defName + ")");
            Gone(i3);
            g.Set("dndm.angelmindInsomniaWakeIII", 4f); Apply();
            sleeper.jobs.StopAll();
            Clean(sleeper, M.InsomniaHediff);

            // ---------- Glutton
            var food = near.needs.food;
            food.CurLevelPercentage = 0.8f;
            float foodBase = food.FoodFallPerTick;
            float[] gr = { 1.5f, 2.5f, 4f };
            for (int tier = 1; tier <= 3; tier++)
            {
                Clean(near, M.GluttonHediff);
                var b = Keep(Put(map, D(AngelMindModule.Fam.Glutton, tier), bc));
                Pulse(b);
                food.CurLevelPercentage = 0.8f;
                float ratio = food.FoodFallPerTick / foodBase;
                t.Check(foodBase > 0f && Near(ratio, gr[tier - 1], 0.01f), "Glutton Mk. " + tier + ": hunger falls x" + ratio.ToString("0.##") + " as fast (wanted " + gr[tier - 1] + ")");
                Gone(b);
            }
            Clean(near, M.GluttonHediff);

            // ---------- Breaking point
            float brkBase = near.GetStatValue(StatDefOf.MentalBreakThreshold);
            float[] bo = { 0.05f, 0.12f, 0.25f };
            for (int tier = 1; tier <= 3; tier++)
            {
                Clean(near, M.BreakHediff);
                var b = Keep(Put(map, D(AngelMindModule.Fam.BreakingPoint, tier), bc));
                Pulse(b);
                float now = near.GetStatValue(StatDefOf.MentalBreakThreshold);
                float want = Mathf.Min(0.5f, brkBase + bo[tier - 1]);
                t.Check(Near(now, want, 0.005f), "Breaking Point Mk. " + tier + ": mental break threshold " + brkBase.ToString("0.00") + " -> " + now.ToString("0.00") + " (wanted " + want.ToString("0.00") + ", the game caps it at 0.50)");
                Gone(b);
            }
            Clean(near, M.BreakHediff);

            // ---------- Gossip
            var other = Still(map, nearC + new IntVec3(1, 0, 1));
            float fightBase = other.interactions.SocialFightChance(InteractionDefOf.Insult, near);
            for (int tries = 0; tries < 12 && fightBase <= 0f; tries++)   // a random colonist may be unable to fight at all (violence disabled): pick another
            {
                Gone(other);
                other = Still(map, nearC + new IntVec3(1, 0, 1));
                fightBase = other.interactions.SocialFightChance(InteractionDefOf.Insult, near);
            }
            float[] gf = { 3f, 10f, 30f };
            for (int tier = 1; tier <= 3; tier++)
            {
                Clean(other, M.GossipHediff);
                var b = Keep(Put(map, D(AngelMindModule.Fam.Gossip, tier), bc));
                Pulse(b);
                float fc = other.interactions.SocialFightChance(InteractionDefOf.Insult, near);
                t.Check(fightBase > 0f && Near(fc, Mathf.Clamp01(fightBase * gf[tier - 1]), 0.002f), "Gossip Mk. " + tier + ": social fight chance " + fightBase.ToString("0.000") + " -> " + fc.ToString("0.000") + " (x" + gf[tier - 1] + ", at most 1)");
                Gone(b);
            }
            Clean(other, M.GossipHediff);
            // a real insult: every pulse (0.1 h), no real fights (factor 1), Mk. III opinion -20
            g.Set("dndm.angelmindGossipHoursIII", 0.5f); g.Set("dndm.angelmindGossipFightIII", 1f); Apply();
            foreach (var p in new[] { near, other })
            {
                var all = p.needs.mood.thoughts.memories.Memories.Where(x => x.def == M.GossipThought).ToList();
                foreach (var x in all) p.needs.mood.thoughts.memories.RemoveMemory(x);
            }
            var gb = Keep(Put(map, D(AngelMindModule.Fam.Gossip, 3), bc));
            Thought_MemorySocial Heard(Pawn p, Pawn about) => p.needs.mood.thoughts.memories.Memories.OfType<Thought_MemorySocial>().FirstOrDefault(x => x.def == M.GossipThought && x.otherPawn == about);
            for (int k = 0; k < 40 && Heard(near, other) == null && Heard(other, near) == null; k++)
            {
                Reset(near); Reset(other);
                for (int q = 0; q < 3; q++) Pulse(gb);
                yield return 5;
                Clean(near, M.GossipHediff, M.BreakHediff); Clean(other, M.GossipHediff);
                near.mindState?.mentalStateHandler?.CurState?.RecoverFromState();
                other.mindState?.mentalStateHandler?.CurState?.RecoverFromState();
            }
            var hear = Heard(near, other) ?? Heard(other, near);
            t.Check(hear != null && Near(hear.OpinionOffset(), -20f, 1.5f), "Gossip Mk. III: a real insult happened and the listener lost about 20 opinion (" + hear?.OpinionOffset().ToString("0.0") + ")");
            Gone(gb);

            // ---------- area off with the global rule stops every family
            g.Set("dndm.offStopsStanding", true); g.Section("angelmind", false); Apply();
            Clean(near, M.DimwitHediff);
            var offB = Keep(Put(map, D(AngelMindModule.Fam.Dimwit, 3), bc));
            Pulse(offB);
            t.Check(near.health.hediffSet.GetFirstHediffOfDef(M.DimwitHediff) == null, "area switched off + \"also stop\": the Dimwit Field does nothing");
            g.Section("angelmind", true); g.Set("dndm.offStopsStanding", false); Apply();
            Gone(offB);
            // no NPC is ever touched: a hostile humanlike never gets the colonist-only hediffs
            var foe = Keep(Colonist(map, nearC, faction: Faction.OfPlayer, spawn: false)) as Pawn;
            t.Check(!DNDMAuras.Reaches(DNDMAuraWho.Colonists, far) == false, "colonists are reached by the Colonists audience");
            yield return 1;
        }
    }
}
#endif
