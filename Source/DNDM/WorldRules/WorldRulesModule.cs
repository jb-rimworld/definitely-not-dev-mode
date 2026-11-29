using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// World rules (2.1): global input and output factors without any building, both ways (easier or harder). One switch for the
    /// whole area (off by default); while it is on, only the factors that differ from 1 (offsets: from 0) do anything.
    /// Everything is read live from the plain fields below (filled by <see cref="DNDMSync"/>), nothing is written into defs:
    /// pawn stats go through <see cref="DNDMStatRules"/> (one rule per stat, shown in the stat explanation as "World rules"), the rest
    /// through the small patches in <see cref="WorldRulesPatches"/>, the threat points through <see cref="DNDMThreatPoints"/> and the
    /// mood through one situational thought (<see cref="Thought_DNDMWorldMood"/>, never saved: situational thoughts are recomputed).
    /// "Colonists" = <see cref="Pawn.IsColonist"/> (free colonists and slaves, no prisoners, animals or mechs).
    /// </summary>
    public sealed class WorldRulesModule : DNDMModule, IDNDMRestorable
    {
        public static WorldRulesModule Instance;
        public WorldRulesModule() { Instance = this; }
        public override string Id => "WorldRules";
        public override int Order => 915;
        public override bool HasBuildables => false;

        // ---------------- settings (bound in tools/settings/parts/worldrules.py) ----------------
        // Work
        public float workSpeed = 1f, researchSpeed = 1f, learningSpeed = 1f, miningYield = 1f, harvestYield = 1f, butcheryYield = 1f, buildSpeed = 1f;
        // Body
        public float moveSpeed = 1f, damageColonists = 1f, damageEnemies = 1f, healSpeed = 1f, immunityGain = 1f, painTolerance = 1f;
        // Needs
        public float hungerRate = 1f, restFallRate = 1f, joyFallRate = 1f;
        // Mind (offsets: 0 = nothing)
        public float moodOffset = 0f, breakOffset = 0f;
        // World
        public float threatPoints = 1f, plantGrowth = 1f, buyPrice = 1f, sellPrice = 1f, foodRot = 1f;

        /// <summary>True while the area is switched on and applied (set by <see cref="Apply"/> / <see cref="RestoreVanilla"/>; the rules read it instead of asking the settings).</summary>
        public static bool Active;

        /// <summary>Test hook: forces <see cref="Active"/> without the section (never set outside tests).</summary>
        internal static bool IgnoreSwitch;

        static bool On => Active || IgnoreSwitch;

        static readonly List<StatDef> hooked = new List<StatDef>();
        static bool registered;

        public override void OnDefsLoaded()
        {
            Register();
            DNDMThreatPoints.Provide("WorldRules", map => On && Instance != null ? Instance.threatPoints : 1f);
        }

        public override void Apply()
        {
            Active = true;
            Refresh();
        }

        public void RestoreVanilla()
        {
            if (!Active) return;
            Active = false;
            Refresh();
        }

        /// <summary>The values changed (or the area was switched): drop cached stat values and re-evaluate the situational mood thought.</summary>
        internal static void Refresh()
        {
            foreach (var s in hooked) { try { s.Worker.TryClearCache(); } catch (Exception) { } }
            if (Current.ProgramState != ProgramState.Playing) return;
            try
            {
                foreach (var map in Find.Maps)
                    foreach (var p in map.mapPawns.AllPawnsSpawned)
                        p.needs?.mood?.thoughts?.situational?.Notify_SituationalThoughtsDirty();
            }
            catch (Exception e) { DNDMLog.Warn("world rules: refreshing moods failed: " + e.Message); }
        }

        // ---------------- the rules ----------------

        static float Col(Pawn p, float v) => p.IsColonist ? v : 1f;

        /// <summary>A pawn that fights against the colony: hostile to the player and not part of it.</summary>
        internal static bool IsEnemy(Pawn p)
        {
            var player = Faction.OfPlayer;
            if (player == null || p.Faction == player || p.IsColonist) return false;
            return p.HostileTo(player);
        }

        static void Rule(StatDef stat, string key, Func<Pawn, float> factor)
        {
            if (stat == null) return;
            if (!hooked.Contains(stat)) hooked.Add(stat);
            DNDMStatRules.Add(stat, "WorldRules." + key, (StatRequest req, out float f, out float o) =>
            {
                f = 1f; o = 0f;
                if (!On || !(req.Thing is Pawn p)) return false;
                float v = factor(p);
                if (Mathf.Abs(v - 1f) < 0.0001f || v <= 0f) return false;
                f = v;
                return true;
            }, Label);
        }

        static void Offset(StatDef stat, string key, Func<Pawn, float> offset)
        {
            if (stat == null) return;
            if (!hooked.Contains(stat)) hooked.Add(stat);
            DNDMStatRules.Add(stat, "WorldRules." + key, (StatRequest req, out float f, out float o) =>
            {
                f = 1f; o = 0f;
                if (!On || !(req.Thing is Pawn p)) return false;
                float v = offset(p);
                if (Mathf.Abs(v) < 0.0001f) return false;
                o = v;
                return true;
            }, Label);
        }

        static string Label() => "DNDM_WorldRules_Label".Translate().Resolve();

        static StatDef S(string name) => DefDatabase<StatDef>.GetNamedSilentFail(name);

        void Register()
        {
            if (registered) return;
            registered = true;
            // Work
            Rule(StatDefOf.WorkSpeedGlobal, "WorkSpeed", p => Col(p, workSpeed));
            Rule(StatDefOf.ResearchSpeed, "ResearchSpeed", p => Col(p, researchSpeed));
            Rule(StatDefOf.GlobalLearningFactor, "Learning", p => Col(p, learningSpeed));
            Rule(StatDefOf.MiningYield, "MiningYield", p => Col(p, miningYield));
            Rule(StatDefOf.PlantHarvestYield, "HarvestYield", p => Col(p, harvestYield));
            Rule(S("ButcheryFleshEfficiency"), "ButcheryFlesh", p => Col(p, butcheryYield));
            Rule(S("ButcheryMechanoidEfficiency"), "ButcheryMech", p => Col(p, butcheryYield));
            Rule(StatDefOf.ConstructionSpeed, "BuildSpeed", p => Col(p, buildSpeed));
            // Body
            Rule(StatDefOf.MoveSpeed, "MoveSpeed", p => Col(p, moveSpeed));
            Rule(StatDefOf.IncomingDamageFactor, "DamageColonists", p => Col(p, damageColonists));
            Rule(StatDefOf.IncomingDamageFactor, "DamageEnemies", p => IsEnemy(p) ? damageEnemies : 1f);
            Rule(StatDefOf.InjuryHealingFactor, "Healing", p => Col(p, healSpeed));
            Rule(StatDefOf.ImmunityGainSpeed, "Immunity", p => Col(p, immunityGain));
            Rule(StatDefOf.PainShockThreshold, "Pain", p => Col(p, painTolerance));
            // Needs (hunger has no stat: see WorldRulesPatches.FoodFall)
            Rule(StatDefOf.RestFallRateFactor, "RestFall", p => Col(p, restFallRate));
            Rule(StatDefOf.JoyFallRateFactor, "JoyFall", p => Col(p, joyFallRate));
            // Mind
            Offset(StatDefOf.MentalBreakThreshold, "BreakThreshold", p => p.IsColonist ? breakOffset : 0f);
        }

        // ---------------- values for the patches (all return 1 when nothing applies) ----------------

        /// <summary>Factor on the hunger rate of this pawn (colonists only).</summary>
        public static float HungerFactor(Pawn p) => On && Instance != null && p != null ? Col(p, Instance.hungerRate) : 1f;

        /// <summary>Factor on how fast plants grow.</summary>
        public static float PlantFactor => On && Instance != null ? Instance.plantGrowth : 1f;

        /// <summary>Factor on what the colony pays (buys) or gets (sells) in a trade.</summary>
        public static float PriceFactor(TradeAction action) => On && Instance != null ? (action == TradeAction.PlayerBuys ? Instance.buyPrice : Instance.sellPrice) : 1f;

        /// <summary>Factor on how fast food rots.</summary>
        public static float RotFactor => On && Instance != null ? Instance.foodRot : 1f;

        /// <summary>The flat mood offset for a pawn (colonists only), in mood points (the same unit as thoughts: 10 = +10 %).</summary>
        public static float MoodFor(Pawn p) => On && Instance != null && p != null && p.IsColonist ? Instance.moodOffset : 0f;
    }

    /// <summary>The world rules' mood: ONE situational thought per colonist whose value is the setting itself.</summary>
    public class ThoughtWorker_DNDMWorldMood : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            return Mathf.Abs(WorldRulesModule.MoodFor(p)) >= 0.0001f ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
        }
    }

    /// <summary>Situational, so it is recomputed and never saved; only the value is dynamic.</summary>
    public class Thought_DNDMWorldMood : Thought_Situational
    {
        protected override float BaseMoodOffset => WorldRulesModule.MoodFor(pawn);
    }
}
