using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    // ------------------------------------------------------------------------------------------------------------------------
    // Rust Halo
    // ------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Rust Halo: items in range deteriorate x3 / x10 / x30 (also indoors, see <see cref="StatPart_DNDMRust"/>), food and corpses
    /// rot x2 / x5 / x10 (<see cref="Patch_AngelRot"/>); buildings do not deteriorate in vanilla, so this comp wears them down:
    /// every 250 ticks each player building in range loses a random share of the hit points per day the settings name (default 0.5
    /// at x1, times the deterioration factor). Never touches this mod's own buildings.
    /// </summary>
    public class CompDNDMAngelRust : CompDNDMAngelSource
    {
        /// <summary>Hit points this halo has taken from buildings since it was spawned (tests, diagnosis).</summary>
        [JBFramework.KitTransient("diagnosis counter since the halo spawned")] public int Worn;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !Working) return;
            try { Corrode(250); }
            catch (Exception e) { OtherMods.Once("angelrust", "Rust Halo failed: " + e.Message); }
        }

        /// <summary>One pulse of building wear for <paramref name="ticks"/> ticks of game time. Returns the hit points taken.</summary>
        public int Corrode(int ticks)
        {
            var m = AngelDecayModule.Instance;
            if (m == null) return 0;
            float perDay = m.RustBuildingHp(Tier);
            if (perDay <= 0f) return 0;
            float share = perDay * ticks / 60000f;
            int total = 0;
            var list = parent.Map.listerBuildings.allBuildingsColonist;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;   // a building burst while we looped
                Building b = list[i];
                if (b == null || b.Destroyed || !b.def.useHitPoints || b.HitPoints <= 0) continue;
                if (b.def.GetModExtension<DNDMDefExtension>() != null) continue;
                if (!Reaches(b.Position)) continue;
                int hp = GenMath.RoundRandom(share);
                if (hp <= 0) continue;
                total += hp;
                b.TakeDamage(new DamageInfo(DamageDefOf.Deterioration, hp));
            }
            Worn += total;
            return total;
        }
    }

    /// <summary>
    /// The deterioration rate of things in range of a Rust Halo: at least the plain rate (so indoors too), times the factor. Things a
    /// building protects (a shelf: SteadyEnvironmentEffects.ProtectedByEdifice) keep vanilla's protection: their own rate times the factor.
    /// </summary>
    public sealed class StatPart_DNDMRust : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!AngelSources.Any(AngelDecayModule.RustFamily)) return;
            Thing t = req.Thing;
            if (t == null || !t.Spawned) return;
            var m = AngelDecayModule.Instance;
            if (m == null) return;
            int tier = AngelSources.TierAt(t.Map, AngelDecayModule.RustFamily, t.Position);
            if (tier == 0) return;
            float plain = t.def.GetStatValueAbstract(StatDefOf.DeteriorationRate);
            if (plain <= 0f) return;
            if (SteadyEnvironmentEffects.ProtectedByEdifice(t.Position, t.Map)) val *= m.RustDeterioration(tier);   // shelves still protect
            else val = Mathf.Max(val, plain) * m.RustDeterioration(tier);
        }

        public override string ExplanationPart(StatRequest req)
        {
            Thing t = req.Thing;
            if (t == null || !t.Spawned || !AngelSources.Any(AngelDecayModule.RustFamily)) return null;
            var m = AngelDecayModule.Instance;
            int tier = m == null ? 0 : AngelSources.TierAt(t.Map, AngelDecayModule.RustFamily, t.Position);
            if (tier == 0 || t.def.GetStatValueAbstract(StatDefOf.DeteriorationRate) <= 0f) return null;
            return "DNDM_AngelDecay_RustStat".Translate().Resolve() + ": x" + m.RustDeterioration(tier).ToStringByStyle(ToStringStyle.FloatMaxTwo);
        }
    }

    /// <summary>Rust Halo: rot progress of food and corpses in range runs x2 / x5 / x10 (the delta of the vanilla tick is stretched).</summary>
    [HarmonyPatch(typeof(CompRottable), "TickInterval")]
    static class Patch_AngelRot
    {
        static void Prefix(CompRottable __instance, ref int delta)
        {
            if (!AngelSources.Any(AngelDecayModule.RustFamily)) return;
            Thing t = __instance.parent;
            Map map = t.MapHeld;
            if (map == null) return;
            int tier = AngelSources.TierAt(map, AngelDecayModule.RustFamily, t.PositionHeld);
            if (tier == 0) return;
            var m = AngelDecayModule.Instance;
            if (m != null) delta = Mathf.Max(delta, Mathf.RoundToInt(delta * m.RustRot(tier)));
        }
    }

    // ------------------------------------------------------------------------------------------------------------------------
    // Blight Lamp
    // ------------------------------------------------------------------------------------------------------------------------

    /// <summary>Blight Lamp: every few days one sown crop in range catches blight (vanilla blight, cut it out or lose the field).</summary>
    public class CompDNDMAngelBlight : CompDNDMAngelSource
    {
        protected override string TimerLine()
        {
            var m = AngelDecayModule.Instance;
            return m == null ? null : NextText(TicksUntilDue(m.BlightDays(Tier)));
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !Working) return;
            var m = AngelDecayModule.Instance;
            if (m == null) return;
            try { if (Due(m.BlightDays(Tier))) Blight(); }
            catch (Exception e) { OtherMods.Once("angelblight", "Blight Lamp failed: " + e.Message); }
        }

        /// <summary>One crop in range catches blight now. False when there is none to catch it.</summary>
        public bool Blight()
        {
            var map = parent.Map;
            Plant pick = null;
            int seen = 0;
            foreach (var th in map.listerThings.ThingsInGroup(ThingRequestGroup.Plant))
            {
                if (!(th is Plant p) || !p.Spawned || !p.BlightableNow || !Reaches(p.Position)) continue;
                seen++;
                if (Rand.Range(0, seen) == 0) pick = p;   // reservoir sample: no list, no allocation
            }
            if (pick == null) return false;
            pick.CropBlighted();
            Messages.Message("DNDM_AngelDecay_BlightMsg".Translate(pick.LabelCap), pick, MessageTypeDefOf.NegativeEvent);
            return true;
        }
    }

    /// <summary>Blight Lamp: plants in range of a lamp grow x0.6 / 0.3 / 0.1 (the strongest lamp counts).</summary>
    [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRate), MethodType.Getter)]
    static class Patch_AngelBlightGrowth
    {
        static void Postfix(Plant __instance, ref float __result)
        {
            if (__result <= 0f || !AngelSources.Any(AngelDecayModule.BlightFamily) || !__instance.Spawned) return;
            int tier = AngelSources.TierAt(__instance.Map, AngelDecayModule.BlightFamily, __instance.Position);
            if (tier == 0) return;
            var m = AngelDecayModule.Instance;
            if (m != null) __result *= m.BlightGrowth(tier);
        }
    }

    // ------------------------------------------------------------------------------------------------------------------------
    // Spark Font
    // ------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Spark Font: short circuits on the map's live power grid every few days (the vanilla short circuit: it drains batteries
    /// into an explosion, or sets a fire at the conduit); from Mk. III (setting) also a small fire within reach every day.
    /// </summary>
    public class CompDNDMAngelSpark : CompDNDMAngelSource
    {
        int fireLast = int.MinValue;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (fireLast == int.MinValue || !respawningAfterLoad) fireLast = Find.TickManager.TicksGame;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref fireLast, "angelFireLast", int.MinValue);
        }

        protected override string TimerLine()
        {
            var m = AngelDecayModule.Instance;
            if (m == null) return null;
            return NextText(TicksUntilDue(m.SparkDays(Tier)));
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !Working) return;
            var m = AngelDecayModule.Instance;
            if (m == null) return;
            try
            {
                if (Due(m.SparkDays(Tier))) Zap();
                if (m.SparkFires(Tier) && FireDue(m.sparkFireDays)) Ignite();
            }
            catch (Exception e) { OtherMods.Once("angelspark", "Spark Font failed: " + e.Message); }
        }

        bool FireDue(float days)
        {
            int now = Find.TickManager.TicksGame;
            if (now < fireLast) { fireLast = now; return false; }
            if (now - fireLast < (int)(days * 60000f)) return false;
            fireLast = now;
            return true;
        }

        /// <summary>Tests: the next fire is due now.</summary>
        public void ForceFireDueNow() { fireLast = -2000000000; }

        /// <summary>A short circuit on this map's powered conduits. False when no conduit has live power.</summary>
        public bool Zap()
        {
            if (!ShortCircuitUtility.GetShortCircuitablePowerConduits(parent.Map).TryRandomElement(out Building culprit)) return false;
            ShortCircuitUtility.DoShortCircuit(culprit);
            return true;
        }

        /// <summary>A small fire on a flammable cell within reach. False when none of 40 random cells would burn.</summary>
        public bool Ignite()
        {
            var map = parent.Map;
            float r = Mathf.Clamp(Radius, 2f, GenRadial.MaxRadialPatternRadius - 1f);
            int n = GenRadial.NumCellsInRadius(r);
            for (int i = 0; i < 40; i++)
            {
                IntVec3 c = parent.Position + GenRadial.RadialPattern[Rand.Range(1, n)];
                if (!c.InBounds(map) || c.Fogged(map)) continue;
                if (FireUtility.TryStartFireIn(c, map, 0.1f, parent)) return true;
            }
            return false;
        }
    }

    // ------------------------------------------------------------------------------------------------------------------------
    // Wildness Whistle
    // ------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Wildness Whistle: every day each tame animal in range forgets one step of its training (the last trainable it learned
    /// anything of); from Mk. III (setting) an animal may also snap into the vanilla manhunter state. The revenge chance of wild
    /// animals that were hurt is stretched on the whole map by <see cref="Patch_AngelRevenge"/>.
    /// </summary>
    public class CompDNDMAngelWildness : CompDNDMAngelSource
    {
        protected override string TimerLine()
        {
            var m = AngelDecayModule.Instance;
            return m == null ? null : NextText(TicksUntilDue(m.WildForgetDays));
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !Working) return;
            var m = AngelDecayModule.Instance;
            if (m == null) return;
            try { if (Due(m.WildForgetDays)) Forget(); }
            catch (Exception e) { OtherMods.Once("angelwild", "Wildness Whistle failed: " + e.Message); }
        }

        /// <summary>Every colony animal in range forgets one step (and Mk. III may turn some manhunter). Returns how many forgot something.</summary>
        public int Forget()
        {
            var m = AngelDecayModule.Instance;
            int forgot = 0;
            bool hunt = m != null && m.WildManhunter(Tier);
            foreach (var p in parent.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).ToList())
            {
                if (p.Dead || !p.RaceProps.Animal || p.training == null || !Reaches(p.Position)) continue;
                if (AngelWild.ForgetOneStep(p) != null) forgot++;
                if (hunt && !p.InMentalState && Rand.Chance(m.wildManhunterChance)) AngelWild.GoManhunter(p);
            }
            return forgot;
        }
    }

    public static class AngelWild
    {
        static readonly FieldInfo stepsField = AccessTools.Field(typeof(Pawn_TrainingTracker), "steps");
        static readonly FieldInfo learnedField = AccessTools.Field(typeof(Pawn_TrainingTracker), "learned");

        /// <summary>The animal forgets one step of the last trainable it knows anything of; null when it knows nothing.</summary>
        public static TrainableDef ForgetOneStep(Pawn p)
        {
            if (p?.training == null || stepsField == null) return null;
            var steps = stepsField.GetValue(p.training) as DefMap<TrainableDef, int>;
            var learned = learnedField?.GetValue(p.training) as DefMap<TrainableDef, bool>;
            if (steps == null) return null;
            var order = TrainableUtility.TrainableDefsInListOrder;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var td = order[i];
                if (steps[td] <= 0) continue;
                steps[td] = steps[td] - 1;
                if (learned != null && steps[td] < td.steps) learned[td] = false;
                return td;
            }
            return null;
        }

        public static bool GoManhunter(Pawn p)
        {
            if (p?.mindState?.mentalStateHandler == null || MentalStateDefOf.Manhunter == null) return false;
            bool ok = p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter, "DNDM_AngelDecay_ManhunterReason".Translate().Resolve(), forced: true);
            if (ok) Messages.Message("DNDM_AngelDecay_ManhunterMsg".Translate(p.LabelShortCap), p, MessageTypeDefOf.ThreatSmall);
            return ok;
        }
    }

    /// <summary>Wildness Whistle: a hurt wild animal's revenge chance (the chance to go manhunter) is x2 / x5 / x10 on the whole map.</summary>
    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.GetManhunterOnDamageChance), new[] { typeof(ThingDef) })]
    static class Patch_AngelRevenge
    {
        static void Postfix(ref float __result)
        {
            if (__result <= 0f || !AngelSources.Any(AngelDecayModule.WildnessFamily)) return;
            int tier = AngelSources.BestAnywhere(AngelDecayModule.WildnessFamily);
            if (tier == 0) return;
            var m = AngelDecayModule.Instance;
            if (m != null) __result = Mathf.Min(1f, __result * m.WildRevenge(tier));
        }
    }
}
