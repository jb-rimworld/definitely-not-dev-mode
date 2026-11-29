using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DNDM
{
    /// <summary>
    /// Angel's Plague Censer: besides the slow immunity (a hediff aura on the same building) one colonist in range catches a
    /// disease every few days (days per tier: setting). The clock is saved with the building. The disease comes from every disease
    /// the storyteller knows (incident defs name them; flu, gut worms, muscle parasites, sleeping sickness, malaria, plague and
    /// whatever mods add); plague and malaria need the setting "deadly diseases from Mk." (default Mk. III).
    /// </summary>
    public class CompDNDMAngelPlague : CompDNDMAngelSource
    {
        /// <summary>Tests: who caught what last.</summary>
        [JBFramework.KitTransient("diagnosis (tests): the last victim since the game was loaded")] public Pawn LastVictim;
        [JBFramework.KitTransient("diagnosis (tests): the last disease since the game was loaded")] public HediffDef LastDisease;

        protected override string TimerLine()
        {
            var m = AngelBodyModule.Instance;
            return m == null ? null : NextText(TicksUntilDue(m.PlagueDays(Tier)));
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !Working) return;
            var m = AngelBodyModule.Instance;
            if (m == null) return;
            try { if (Due(m.PlagueDays(Tier))) Infect(); }
            catch (Exception e) { OtherMods.Once("angelplague", "Plague Censer failed: " + e.Message); }
        }

        /// <summary>One colonist in range catches one disease now (only <paramref name="only"/> when given: tests). False when nobody could.</summary>
        public bool Infect(Pawn only = null)
        {
            var m = AngelBodyModule.Instance;
            if (m == null || !parent.Spawned) return false;
            int tier = Tier;
            var victims = new List<Pawn>();
            foreach (var p in parent.Map.mapPawns.AllPawnsSpawned)
            {
                if (p.Dead || p.health?.hediffSet == null || !p.RaceProps.IsFlesh || p.DevelopmentalStage.Baby()) continue;
                if (only != null && p != only) continue;
                if (!DNDMAuras.Reaches(DNDMAuraWho.Colonists, p) || !Reaches(p.Position)) continue;
                victims.Add(p);
            }
            victims.Shuffle();
            var pool = m.DiseasePool(tier);
            foreach (var p in victims)
            {
                pool.Shuffle();
                foreach (var d in pool)
                {
                    if (p.health.hediffSet.HasHediff(d)) continue;
                    if (!Rand.Chance(p.health.immunity.DiseaseContractChanceFactor(d))) continue;
                    if (!HediffGiverUtility.TryApply(p, d, m.PartsOf(d))) continue;
                    LastVictim = p;
                    LastDisease = d;
                    Messages.Message("DNDM_AngelBody_PlagueMsg".Translate(p.LabelShortCap, d.label), p, MessageTypeDefOf.NegativeEvent);
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>Clumsy Totem: whatever a clumsy colonist makes comes out worse (crafted items, frames, sculptures).</summary>
    [HarmonyPatch(typeof(QualityUtility), nameof(QualityUtility.GenerateQualityCreatedByPawn), new[] { typeof(Pawn), typeof(SkillDef), typeof(bool) })]
    static class Patch_AngelClumsyQuality
    {
        static void Postfix(Pawn pawn, ref QualityCategory __result)
        {
            try
            {
                var m = AngelBodyModule.Instance;
                if (m == null || m.clumsyHediff == null) return;
                int tier = AngelUtil.TierOf(pawn, m.clumsyHediff);
                if (tier == 0) return;
                int lose = m.ClumsyQuality(tier);
                if (lose > 0) __result = (QualityCategory)Mathf.Max(0, (int)__result - lose);
            }
            catch (Exception e) { OtherMods.Once("angelclumsyquality", "Clumsy Totem quality patch failed: " + e.Message); }
        }
    }

    /// <summary>Stubbing Stones: a colonist who enters a cell of that terrain may stub a toe.</summary>
    [HarmonyPatch(typeof(Pawn_PathFollower), "TryEnterNextPathCell")]
    static class Patch_AngelStub
    {
        static void Prefix(Pawn ___pawn, out IntVec3 __state) { __state = ___pawn.Position; }

        static void Postfix(Pawn ___pawn, IntVec3 __state)
        {
            if (___pawn.Position == __state) return;
            AngelStubs.OnEnteredCell(___pawn);
        }
    }

    public static class AngelStubs
    {
        /// <summary>How many toes were stubbed since the game started (tests, diagnosis).</summary>
        public static int Stubbed;
        /// <summary>Stubs of one pawn only (tests: other colonists may cross the stones meanwhile).</summary>
        public static Pawn Watch;
        public static int WatchStubbed;
        static BodyPartDef foot, toe;
        static bool resolved;

        /// <summary>Tier (1..3) of the Stubbing Stones terrain, 0 for anything else.</summary>
        public static int TierOf(TerrainDef t)
        {
            var m = AngelBodyModule.Instance;
            if (m == null || t == null) return 0;
            for (int i = 1; i <= 3; i++) if (ReferenceEquals(m.Stone(i), t)) return i;
            return 0;
        }

        public static void OnEnteredCell(Pawn p)
        {
            var m = AngelBodyModule.Instance;
            if (m == null || m.Stone(1) == null) return;
            try
            {
                if (!p.Spawned || !p.IsColonist || p.Dead) return;
                var terrain = p.Position.GetTerrain(p.Map);
                int tier = TierOf(terrain);
                if (tier == 0 || !DNDMAreas.DefWorks(terrain)) return;
                if (!Rand.Chance(m.StubChance(tier))) return;
                Stub(p, tier);
            }
            catch (Exception e) { OtherMods.Once("angelstub", "Stubbing Stones failed: " + e.Message); }
        }

        /// <summary>The bruise itself: Blunt damage on a foot or toe (any part when the pawn has none). True when it hurt.</summary>
        public static bool Stub(Pawn p, int tier)
        {
            var m = AngelBodyModule.Instance;
            if (m == null || p?.health?.hediffSet == null || !p.Spawned) return false;
            if (!resolved)
            {
                resolved = true;
                foot = DefDatabase<BodyPartDef>.GetNamedSilentFail("Foot");
                toe = DefDatabase<BodyPartDef>.GetNamedSilentFail("Toe");
            }
            BodyPartRecord part = null;
            var parts = p.health.hediffSet.GetNotMissingParts().Where(r => r.def == foot || r.def == toe).ToList();
            if (parts.Count > 0) part = parts.RandomElement();
            var dinfo = new DamageInfo(DamageDefOf.Blunt, m.StubDamage(tier), 0f, -1f, null, part);
            dinfo.SetIgnoreArmor(true);   // a stub is a stub, boots or not: the numbers in the text are the numbers that hit
            p.TakeDamage(dinfo);
            Stubbed++;
            if (p == Watch) WatchStubbed++;
            MoteMaker.ThrowText(p.DrawPos, p.Map, "DNDM_AngelBody_Stub".Translate().Resolve(), new Color(1f, 0.55f, 0.45f), 2f);
            return true;
        }
    }
}
