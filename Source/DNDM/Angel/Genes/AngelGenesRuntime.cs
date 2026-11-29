using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    // ================================================================ shared bits of the three families
    /// <summary>Tier and switch of an Angel's building (DNDMDefExtension.tier, switch-off rule, CompFlickable).</summary>
    public static class AngelDlcbComp
    {
        public static int TierOf(Thing t)
        {
            int n = t?.def?.GetModExtension<DNDMDefExtension>()?.tier ?? 1;
            return Mathf.Clamp(n, 1, 3);
        }

        public static bool Works(Thing t) => t != null && DNDMAreas.DefWorks(t.def) && (t.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true);

        /// <summary>The working building of the family on its map that does the map-wide work: highest tier, then lowest id.</summary>
        public static bool IsLeader(Thing self, ThingDef[] defs)
        {
            if (self?.Map == null) return false;
            Thing best = null; int bt = 0;
            foreach (var t in DNDMAngel.Working(self.Map, defs))
            {
                int tier = TierOf(t);
                if (best == null || tier > bt || (tier == bt && t.thingIDNumber < best.thingIDNumber)) { best = t; bt = tier; }
            }
            return best == self;
        }

        public static string Stopped(Thing t)
        {
            if (!DNDMAreas.DefWorks(t.def)) return "\n" + "DNDM_AngelAreaOffStopped".Translate().Resolve();
            if (DNDMAngel.FlickedOff(t)) return "\n" + "DNDM_AngelSwitchedOff".Translate().Resolve();
            return null;
        }

        /// <summary>
        /// Base of the W6b comps whose effect sits in a stat rule or patch that asks the cached tier of the map (<see cref="AngelDlcbTiers"/>):
        /// the cache is dropped when one of them spawns, leaves the map or is switched on or off, so the effect follows at once.
        /// </summary>
        public abstract class TierComp : ThingComp
        {
            public override void PostSpawnSetup(bool respawningAfterLoad) { base.PostSpawnSetup(respawningAfterLoad); AngelDlcbTiers.Clear(); }
            public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish) { base.PostDeSpawn(map, mode); AngelDlcbTiers.Clear(); }
            public override void ReceiveCompSignal(string signal) { base.ReceiveCompSignal(signal); if (DNDMAngel.IsFlickSignal(signal)) AngelDlcbTiers.Clear(); }
        }
    }

    // ================================================================ Mutation Chamber
    public static class AngelGenesMutation
    {
        static List<GeneDef> pool;

        public static void ResetPool() => pool = null;

        /// <summary>A gene the chamber may hand out: a downside (positive metabolism), no archites, nothing that kills
        /// (chemical dependencies end in death without the drug, cell instability raises the cancer rate), not one of the Devil's genes.</summary>
        public static bool Bad(GeneDef g)
        {
            if (g == null || g.biostatMet <= 0 || g.biostatArc > 0 || g.chemical != null) return false;
            if (g.defName.StartsWith("DNDM_", StringComparison.Ordinal)) return false;
            if (g.statFactors != null && g.statFactors.Any(s => s.stat == StatDefOf.CancerRate && s.value > 1f)) return false;
            var m = AngelGenesModule.Instance;
            if (m != null && !m.mutationModGenes && g.modContentPack != null && !g.modContentPack.IsOfficialMod) return false;
            return true;
        }

        public static List<GeneDef> Pool => pool ?? (pool = DefDatabase<GeneDef>.AllDefsListForReading.Where(Bad).ToList());

        public static bool Subject(Pawn p)
        {
            if (p == null || p.Dead || p.genes == null || !p.RaceProps.Humanlike) return false;
            if (p.IsColonist && !p.IsPrisoner) return true;
            var m = AngelGenesModule.Instance;
            return (m == null || m.mutationPrisoners) && (p.IsPrisonerOfColony || p.IsSlaveOfColony);
        }

        /// <summary>Genes the pawn could still get (not active yet, not already a xenogene, prerequisite active).</summary>
        public static List<GeneDef> Candidates(Pawn p)
        {
            var r = new List<GeneDef>();
            if (p?.genes == null) return r;
            foreach (var g in Pool)
            {
                if (p.genes.HasActiveGene(g) || p.genes.HasXenogene(g)) continue;
                if (g.prerequisite != null && !p.genes.HasActiveGene(g.prerequisite)) continue;
                r.Add(g);
            }
            return r;
        }

        /// <summary>Adds up to <paramref name="count"/> random bad genes as xenogenes. Never removes a gene. Returns what was added.</summary>
        public static List<GeneDef> Mutate(Pawn p, int count, int tier)
        {
            var added = new List<GeneDef>();
            if (p?.genes == null) return added;
            for (int i = 0; i < count; i++)
            {
                var c = Candidates(p);   // again after every gene: a new one can unlock a prerequisite (Hemogenic → Deathrest)
                if (c.Count == 0) break;
                var g = c.RandomElement();
                if (p.genes.AddGene(g, true) != null) added.Add(g);
            }
            if (added.Count > 0 && AngelGenesModule.Instance?.mutationMood != false)
            {
                var th = AngelGenesModule.Instance?.MutatedThought;
                var mem = p.needs?.mood?.thoughts?.memories;
                if (th != null && mem != null)
                    mem.TryGainMemory(ThoughtMaker.MakeThought(th, Mathf.Clamp(tier - 1, 0, th.stages.Count - 1)));
            }
            return added;
        }
    }

    public class CompProperties_DNDMAngelMutation : CompProperties
    {
        public CompProperties_DNDMAngelMutation() { compClass = typeof(CompDNDMAngelMutation); }
    }

    public class CompDNDMAngelMutation : ThingComp
    {
        public int Tier => AngelDlcbComp.TierOf(parent);
        int Count => AngelGenesModule.Instance?.GenesPerUse(Tier) ?? Tier;

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            if (parent.Faction != Faction.OfPlayer) yield break;
            var cmd = DNDMAreas.Gate(new Command_Action
            {
                defaultLabel = "DNDM_AngelGenes_Mutate".Translate(),
                defaultDesc = "DNDM_AngelGenes_Mutate_Desc".Translate(Count),
                icon = parent.def.uiIcon,
                action = Choose
            }, parent);
            if (!cmd.Disabled && DNDMAngel.FlickedOff(parent)) cmd.Disable("DNDM_AngelSwitchedOff".Translate());
            yield return cmd;
        }

        void Choose()
        {
            if (!parent.Spawned) return;
            var pawns = parent.Map.mapPawns.AllPawnsSpawned.Where(AngelGenesMutation.Subject).ToList();
            if (pawns.Count == 0) { Messages.Message("DNDM_AngelGenes_NoSubject".Translate(), parent, MessageTypeDefOf.RejectInput, false); return; }
            Find.WindowStack.Add(new FloatMenu(pawns.Select(p => new FloatMenuOption(p.LabelShortCap, () => MutateNow(p))).ToList()));
        }

        /// <summary>The gizmo's action (also used by the tests).</summary>
        public List<GeneDef> MutateNow(Pawn p)
        {
            if (!parent.Spawned || !AngelDlcbComp.Works(parent) || p == null || p.Dead) return new List<GeneDef>();
            var added = AngelGenesMutation.Mutate(p, Count, Tier);
            if (added.Count == 0) Messages.Message("DNDM_AngelGenes_NothingLeft".Translate(p.LabelShortCap), p, MessageTypeDefOf.RejectInput, false);
            else Messages.Message("DNDM_AngelGenes_Mutated".Translate(p.LabelShortCap, string.Join(", ", added.Select(g => g.label))), p, MessageTypeDefOf.NegativeEvent, false);
            return added;
        }

        public override string CompInspectStringExtra()
            => "DNDM_AngelGenes_MutationInspect".Translate(Count, AngelGenesMutation.Pool.Count).Resolve() + AngelDlcbComp.Stopped(parent);
    }

    // ================================================================ Smog Stack
    public class CompProperties_DNDMAngelSmog : CompProperties
    {
        public CompProperties_DNDMAngelSmog() { compClass = typeof(CompDNDMAngelSmog); }
    }

    /// <summary>Pollutes cells around it through the vanilla pollution grid (GrowPollutionAt: the nearest cells first, then outward,
    /// like a dissolving wastepack). Rare tick, a running fraction of the next cell (saved with the stack).</summary>
    public class CompDNDMAngelSmog : ThingComp
    {
        float acc = -1f;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref acc, "dndmSmogAcc", -1f);
        }
        public int Tier => AngelDlcbComp.TierOf(parent);
        public float PerDay => AngelGenesModule.Instance?.SmogPerDay(Tier) ?? 0f;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !AngelDlcbComp.Works(parent) || !ModsConfig.BiotechActive) return;
            if (acc < 0f) acc = Rand.Value;   // spread the first cell of many stacks
            acc += PerDay * 250f / 60000f;
            int n = Mathf.FloorToInt(acc);
            if (n <= 0) return;
            acc -= n;
            Pollute(Mathf.Min(n, 2000));
        }

        public void Pollute(int n)
        {
            if (n <= 0 || !parent.Spawned) return;
            try { PollutionUtility.GrowPollutionAt(parent.Position, parent.Map, n); }
            catch (Exception e) { OtherMods.Once("angelsmog", "Smog Stack: pollution failed (" + e.Message + ")"); }
        }

        public override string CompInspectStringExtra()
            => "DNDM_AngelGenes_SmogInspect".Translate(DNDMText.Dec(PerDay, "0.#")).Resolve() + AngelDlcbComp.Stopped(parent);
    }

    // ================================================================ Bandwidth Leech
    public class CompProperties_DNDMAngelLeech : CompProperties
    {
        public CompProperties_DNDMAngelLeech() { compClass = typeof(CompDNDMAngelLeech); }
    }

    public class CompDNDMAngelLeech : AngelDlcbComp.TierComp
    {
        public override string CompInspectStringExtra()
        {
            var m = AngelGenesModule.Instance;
            if (m == null) return null;
            int t = AngelDlcbComp.TierOf(parent);
            string s = "DNDM_AngelGenes_LeechInspect".Translate(m.LeechTake(t), m.LeechWork(t).ToStringPercent()).Resolve();
            if (m.leechKeepUsed) s += " " + "DNDM_AngelGenes_LeechKeepUsed".Translate().Resolve();
            if (AngelGenesModule.TierOn(parent.Map, "Leech") > t) s += "\n" + "DNDM_AngelGenes_Stronger".Translate().Resolve();
            return s + AngelDlcbComp.Stopped(parent);
        }
    }

    /// <summary>The leech's effects: a stat part on MechBandwidth (it needs the value it changes, for "spare bandwidth only")
    /// and a world-style stat rule on WorkSpeedGlobal for colony mechs. Both ask the cached best tier of the pawn's map.</summary>
    public static class AngelGenesLeech
    {
        public const string RuleKey = "AngelGenes.Leech";

        public static void Install()
        {
            var bw = StatDefOf.MechBandwidth;
            if (bw != null)
            {
                if (bw.parts == null) bw.parts = new List<StatPart>();
                if (!bw.parts.Any(p => p is StatPart_DNDMAngelLeech)) bw.parts.Add(new StatPart_DNDMAngelLeech { parentStat = bw });
            }
            DNDMStatRules.Add(StatDefOf.WorkSpeedGlobal, RuleKey, WorkRule, () => "DNDM_AngelGenes_LeechLabel".Translate().Resolve());
        }

        static bool Active => AngelGenesModule.Instance != null && DNDMAreas.Works("AngelGenes/Leech");

        public static int TierFor(Pawn p) => p?.MapHeld == null || !Active ? 0 : AngelGenesModule.TierOn(p.MapHeld, "Leech");

        static bool WorkRule(StatRequest req, out float factor, out float offset)
        {
            factor = 1f; offset = 0f;
            if (!(req.Thing is Pawn p) || p.Faction != Faction.OfPlayer || !p.RaceProps.IsMechanoid) return false;
            int t = TierFor(p);
            if (t == 0) return false;
            factor = AngelGenesModule.Instance.LeechWork(t);
            return true;
        }

        /// <summary>Bandwidth after the leech: minus the tier's take, never below 0 and (setting) never below what is in use.</summary>
        public static float Leeched(Pawn p, float val, out int taken)
        {
            taken = 0;
            if (p == null || p.Faction != Faction.OfPlayer || p.mechanitor == null) return val;
            int t = TierFor(p);
            if (t == 0) return val;
            var m = AngelGenesModule.Instance;
            float floor = 0f;
            if (m.leechKeepUsed)
            {
                try { floor = Mathf.Min(val, p.mechanitor.UsedBandwidth); } catch (Exception) { floor = 0f; }
            }
            float nv = Mathf.Max(floor, val - m.LeechTake(t));
            taken = Mathf.RoundToInt(val - nv);
            return nv;
        }
    }

    public sealed class StatPart_DNDMAngelLeech : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.Thing is Pawn p) val = AngelGenesLeech.Leeched(p, val, out _);
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!(req.Thing is Pawn p)) return null;
            int t = AngelGenesLeech.TierFor(p);
            if (t == 0) return null;
            return "DNDM_AngelGenes_LeechLabel".Translate().Resolve() + ": -" + AngelGenesModule.Instance.LeechTake(t)
                   + (AngelGenesModule.Instance.leechKeepUsed ? " " + "DNDM_AngelGenes_LeechKeepUsed".Translate().Resolve() : "");
        }
    }
}
