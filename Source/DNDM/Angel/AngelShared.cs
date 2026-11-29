using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Base of every Angel's area (2.1): the game "the way the developers really meant it", i.e. harder. Its buildings sit in the
    /// "Angel's" architect tab (<see cref="DNDMArchitect.Angels"/>) and scale with the Angel's tier factors
    /// (<see cref="DNDMSettings.AngelTier"/>, default x3 / x5 / x10). Everything else is a normal <see cref="DNDMModule"/>:
    /// a section in the settings, families by DNDMDefExtension.category, the same switch-off rule, the same removal.
    /// </summary>
    public abstract class DNDMAngelModule : DNDMModule
    {
        public override bool IsAngel => true;
        public override int ArchitectSection => 40 + (Order - 2000) / 10;
    }

    /// <summary>Who an Angel's (or Devil's) aura reaches.</summary>
    public enum DNDMAuraWho
    {
        /// <summary>Free colonists and slaves of the player (no animals, no mechs, no prisoners).</summary>
        Colonists,
        /// <summary>Colonists plus prisoners of the colony.</summary>
        ColonistsAndPrisoners,
        /// <summary>Humanlike pawns hostile to the player.</summary>
        Hostiles,
        /// <summary>Every humanlike pawn on the map.</summary>
        Humanlike,
        /// <summary>Animals of the player faction.</summary>
        ColonyAnimals,
        /// <summary>Every living pawn on the map.</summary>
        Everyone,
    }

    /// <summary>
    /// A generic aura for the Angel's (and new Devil's) families: every 250 ticks (tickerType Rare) pawns around the building
    /// (or the whole map) get a hediff and/or a mood memory whose stage is the building's tier. The strongest building in range
    /// wins, nothing stacks. Radius and "whole map from tier N" come from the area's settings through <see cref="DNDMAuras"/>
    /// (key = <see cref="family"/>), so XML only names the family. Extra per-pawn work (insults, injuries, ...) registers with
    /// <see cref="DNDMAuras.OnPulse"/>.
    /// Hediff: needs HediffCompProperties_Disappears (wears off when no building refreshes it) and stages with minSeverity
    /// 0 / 1.5 / 2.5 for Mk. I / II / III. Thought: a Thought_Memory with three stages (forced stage = tier - 1).
    /// The building works only while <see cref="DNDMAreas.DefWorks"/> says so (switch-off rule) and its CompFlickable is on.
    /// </summary>
    public class CompProperties_DNDMAngelAura : CompProperties
    {
        public string family;
        public HediffDef hediff;
        public ThoughtDef thought;
        public DNDMAuraWho who = DNDMAuraWho.Colonists;
        /// <summary>Used when no settings provider registered for <see cref="family"/>: cells, 0 or less = whole map.</summary>
        public float radius = 8f;
        public CompProperties_DNDMAngelAura() { compClass = typeof(CompDNDMAngelAura); }
    }

    public class CompDNDMAngelAura : ThingComp
    {
        public CompProperties_DNDMAngelAura Props => (CompProperties_DNDMAngelAura)props;

        public int Tier
        {
            get
            {
                int t = parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
                return t < 1 ? 1 : (t > 3 ? 3 : t);
            }
        }

        public bool SwitchedOn => (parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true) && DNDMAreas.DefWorks(parent.def);

        /// <summary>Current radius in cells; 0 or less = whole map.</summary>
        public float Radius => DNDMAuras.Radius(Props.family, Tier, Props.radius);

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !SwitchedOn) return;
            try { Pulse(); }
            catch (Exception e) { OtherMods.Once("angelaura " + parent.def.defName, "Aura " + parent.def.defName + " failed: " + e.Message); }
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            float r = Radius;
            if (r > 0f && r < GenRadial.MaxRadialPatternRadius) GenDraw.DrawRadiusRing(parent.Position, r);
        }

        public override string CompInspectStringExtra()
        {
            float r = Radius;
            string where = r > 0f ? "DNDM_Aura_Radius".Translate(DNDMText.Dec(r, "0.#")).Resolve() : "DNDM_Aura_WholeMap".Translate().Resolve();
            if (!DNDMAreas.DefWorks(parent.def)) where += " (" + "DNDM_AngelAreaOffStopped".Translate() + ")";
            return where;
        }

        [JBFramework.KitTransient("scratch list of one pulse, empty between pulses")] readonly List<Pawn> buf = new List<Pawn>();

        void Pulse()
        {
            Map map = parent.Map;
            buf.Clear();
            buf.AddRange(map.mapPawns.AllPawnsSpawned);
            float r = Radius;
            float r2 = r > 0f ? r * r : float.MaxValue;
            IntVec3 c = parent.Position;
            int tier = Tier;
            for (int i = 0; i < buf.Count; i++)
            {
                Pawn p = buf[i];
                if (p == null || p.Dead || p.health?.hediffSet == null) continue;
                if (r > 0f && (p.Position - c).LengthHorizontalSquared > r2) continue;
                if (!DNDMAuras.Reaches(Props.who, p)) continue;
                if (Props.hediff != null) Give(p, Props.hediff, tier);
                if (Props.thought != null) Remember(p, Props.thought, tier);
                DNDMAuras.RunPulse(Props.family, p, tier, parent);
            }
            buf.Clear();
        }

        /// <summary>Adds or refreshes the hediff: the strongest building of the current pulse round wins (see <see cref="DNDMPulseMax"/>).</summary>
        public static Hediff Give(Pawn p, HediffDef def, float sev) => CompDNDMHediffAura.Give(p, def, sev);

        /// <summary>Adds or renews a mood memory at stage tier - 1 (strongest wins within one pulse round, see <see cref="DNDMPulseMax"/>).</summary>
        public static void Remember(Pawn p, ThoughtDef def, int tier)
        {
            var mem = p.needs?.mood?.thoughts?.memories;
            if (mem == null) return;
            Thought_Memory th = mem.GetFirstMemoryOfDef(def);
            bool gained = false;
            if (th == null)
            {
                mem.TryGainMemory(def);
                th = mem.GetFirstMemoryOfDef(def);
                if (th == null) return;   // the pawn cannot have this thought (trait, ideo): fine
                gained = true;
            }
            int stage = Mathf.Clamp(tier - 1, 0, def.stages.Count - 1);
            // the strongest building of the current pulse round wins; a stronger one that is gone stops counting after one round
            int want = Mathf.Clamp(Mathf.RoundToInt(DNDMPulseMax.Merge(th, stage, gained ? float.MinValue : th.CurStageIndex)), 0, def.stages.Count - 1);
            if (want != th.CurStageIndex) th.SetForcedStage(want);
            th.Renew();
        }
    }

    /// <summary>
    /// Settings and hooks of the generic auras, by family key ("AngelMind.Sermon"): the area registers in OnDefsLoaded how far a
    /// family reaches (per tier; 0 = whole map) and, optionally, what else happens to each pawn on a pulse.
    /// </summary>
    public static class DNDMAuras
    {
        static readonly Dictionary<string, Func<int, float>> radius = new Dictionary<string, Func<int, float>>();
        static readonly Dictionary<string, Action<Pawn, int, Thing>> pulse = new Dictionary<string, Action<Pawn, int, Thing>>();

        /// <summary>The family's reach: radius per tier (1..3); return 0 or less for "whole map".</summary>
        public static void RadiusOf(string family, Func<int, float> byTier) { if (family != null) radius[family] = byTier; }

        /// <summary>Extra work on every pawn the family's aura reaches (pawn, tier, building). Fenced per call.</summary>
        public static void OnPulse(string family, Action<Pawn, int, Thing> act) { if (family != null) pulse[family] = act; }

        public static float Radius(string family, int tier, float fallback)
        {
            if (family != null && radius.TryGetValue(family, out var f))
            {
                try { return f(tier); } catch (Exception) { return fallback; }
            }
            return fallback;
        }

        internal static void RunPulse(string family, Pawn p, int tier, Thing src)
        {
            if (family == null || !pulse.TryGetValue(family, out var a)) return;
            try { a(p, tier, src); }
            catch (Exception e) { OtherMods.Once("aurapulse " + family, "Aura family " + family + " failed on " + p + ": " + e.Message); }
        }

        public static bool Reaches(DNDMAuraWho who, Pawn p)
        {
            switch (who)
            {
                case DNDMAuraWho.Colonists: return p.IsColonist && !p.IsPrisoner;
                case DNDMAuraWho.ColonistsAndPrisoners: return p.IsColonist || p.IsPrisonerOfColony;
                case DNDMAuraWho.Hostiles: return p.RaceProps.Humanlike && p.HostileTo(Faction.OfPlayer);
                case DNDMAuraWho.Humanlike: return p.RaceProps.Humanlike;
                case DNDMAuraWho.ColonyAnimals: return p.RaceProps.Animal && p.Faction == Faction.OfPlayer;
                default: return true;
            }
        }
    }

    /// <summary>
    /// One multiplier on every threat's points on a map (raids, manhunter packs, mech clusters, infestations, quest enemies), fed by
    /// several areas: Angel's Herald (more), Devil's Peace Pipe (less), the world rules. Each provider says its factor for a map
    /// (1 = no change). Postfix on StorytellerUtility.DefaultThreatPointsNow; the product is clamped to [0.01, 100].
    /// </summary>
    public static class DNDMThreatPoints
    {
        static readonly List<(string key, Func<Map, float> f)> providers = new List<(string, Func<Map, float>)>();
        /// <summary>Upper limit for the resulting points (setting of the Angel's threats; protects the game from 500 raiders).</summary>
        public static float MaxPoints = 20000f;

        public static void Provide(string key, Func<Map, float> factor)
        {
            providers.RemoveAll(x => x.key == key);
            if (factor != null) providers.Add((key, factor));
        }

        /// <summary>The product of every provider for this map (1 when none applies).</summary>
        public static float FactorFor(Map map)
        {
            if (map == null || providers.Count == 0) return 1f;
            float f = 1f;
            for (int i = 0; i < providers.Count; i++)
            {
                float v;
                try { v = providers[i].f(map); } catch (Exception) { v = 1f; }
                if (v > 0f && !float.IsNaN(v) && !float.IsInfinity(v)) f *= v;
            }
            return Mathf.Clamp(f, 0.01f, 100f);
        }

        /// <summary>What each provider gives right now (inspect strings, tests).</summary>
        public static IEnumerable<(string key, float factor)> Explain(Map map)
        {
            foreach (var (key, f) in providers)
            {
                float v;
                try { v = f(map); } catch (Exception) { v = 1f; }
                if (Mathf.Abs(v - 1f) > 0.0001f) yield return (key, v);
            }
        }
    }

    [HarmonyPatch(typeof(StorytellerUtility), nameof(StorytellerUtility.DefaultThreatPointsNow))]
    static class Patch_DNDMThreatPoints
    {
        static void Postfix(IIncidentTarget target, ref float __result)
        {
            if (!(target is Map map)) return;
            float f = DNDMThreatPoints.FactorFor(map);
            if (Mathf.Abs(f - 1f) < 0.0001f) return;
            float v = __result * f;
            if (f > 1f) v = Mathf.Min(v, Mathf.Max(__result, DNDMThreatPoints.MaxPoints));
            __result = v;
        }
    }

    /// <summary>
    /// Rules on stats without a building or with a whole-map building: the world rules (global input/output factors) and areas that
    /// change a stat for many pawns at once. A rule returns true when it applies and then gives a factor and/or an offset and its
    /// label for the stat explanation. One StatPart per stat, installed on first use. Keep rules cheap: TransformValue runs often.
    /// </summary>
    public static class DNDMStatRules
    {
        public delegate bool Rule(StatRequest req, out float factor, out float offset);

        sealed class Entry { public string key; public Rule rule; public Func<string> label; }
        static readonly Dictionary<StatDef, List<Entry>> byStat = new Dictionary<StatDef, List<Entry>>();

        /// <summary>Adds (or replaces, same key) a rule on <paramref name="stat"/>. <paramref name="label"/> names it in the stat explanation.</summary>
        public static void Add(StatDef stat, string key, Rule rule, Func<string> label)
        {
            if (stat == null || key == null || rule == null) return;
            if (!byStat.TryGetValue(stat, out var list))
            {
                list = new List<Entry>();
                byStat[stat] = list;
                if (stat.parts == null) stat.parts = new List<StatPart>();
                if (!stat.parts.Any(p => p is StatPart_DNDMRules)) stat.parts.Add(new StatPart_DNDMRules { parentStat = stat });
            }
            list.RemoveAll(e => e.key == key);
            list.Add(new Entry { key = key, rule = rule, label = label });
        }

        /// <summary>Removes the rule of that key from every stat.</summary>
        public static void Remove(string key)
        {
            foreach (var l in byStat.Values) l.RemoveAll(e => e.key == key);
        }

        internal static void Transform(StatDef stat, StatRequest req, ref float val)
        {
            if (!byStat.TryGetValue(stat, out var list) || list.Count == 0) return;
            for (int i = 0; i < list.Count; i++)
            {
                bool hit; float f = 1f, o = 0f;
                try { hit = list[i].rule(req, out f, out o); } catch (Exception) { hit = false; }
                if (!hit) continue;
                val = val * f + o;
            }
        }

        internal static string Explain(StatDef stat, StatRequest req)
        {
            if (!byStat.TryGetValue(stat, out var list) || list.Count == 0) return null;
            var lines = new List<string>();
            foreach (var e in list)
            {
                bool hit; float f = 1f, o = 0f;
                try { hit = e.rule(req, out f, out o); } catch (Exception) { hit = false; }
                if (!hit) continue;
                string lab = null;
                try { lab = e.label?.Invoke(); } catch (Exception) { }
                lab = lab ?? e.key;
                if (Mathf.Abs(f - 1f) > 0.0001f) lines.Add(lab + ": x" + f.ToStringByStyle(ToStringStyle.FloatMaxTwo));
                if (Mathf.Abs(o) > 0.0001f) lines.Add(lab + ": " + o.ToStringByStyle(stat.toStringStyle, ToStringNumberSense.Offset));
            }
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }
    }

    public sealed class StatPart_DNDMRules : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val) => DNDMStatRules.Transform(parentStat, req, ref val);
        public override string ExplanationPart(StatRequest req) => DNDMStatRules.Explain(parentStat, req);
    }

    /// <summary>Small helpers every Angel's area needs.</summary>
    public static class DNDMAngel
    {
        /// <summary>
        /// A game is left or another one starts (new colony, load, back to the main menu). RimWorld does not despawn the things of the
        /// old game, so PostDeSpawn never runs for them: every static registry or per-map cache of the Angel's and Fortune areas
        /// subscribes here (usually in its static constructor) and forgets everything. Fired by <see cref="ResetGameStatics"/>, which
        /// runs at the start of Game.InitNewGame / Game.LoadGame (Game.ClearCaches, before any thing of the new game spawns) and when
        /// the maps of a game are thrown away (MemoryUtility.ClearAllMapsAndWorld).
        /// </summary>
        public static event Action GameReset;

        /// <summary>Number of resets since the start (tests, diagnosis).</summary>
        public static int Resets { get; private set; }

        /// <summary>Fires <see cref="GameReset"/>; every subscriber is fenced on its own.</summary>
        public static void ResetGameStatics()
        {
            Resets++;
            var h = GameReset;
            if (h == null) return;
            foreach (Action a in h.GetInvocationList())
            {
                try { a(); }
                catch (Exception e) { OtherMods.Once("angelreset " + a.Method?.DeclaringType?.Name, "Angel's reset of " + a.Method?.DeclaringType?.Name + " failed: " + e.Message); }
            }
        }

        /// <summary>True when the thing has an off switch (CompFlickable) and it is switched off.</summary>
        public static bool FlickedOff(Thing t) => t is ThingWithComps tw && tw.GetComp<CompFlickable>() is CompFlickable f && !f.SwitchIsOn;

        /// <summary>Spawned, its area works (switch-off rule) and its off switch, if it has one, is on.</summary>
        public static bool On(Thing t) => t != null && t.Spawned && DNDMAreas.DefWorks(t.def) && !FlickedOff(t);

        /// <summary>A flick signal (CompFlickable.FlickedOnSignal / FlickedOffSignal).</summary>
        public static bool IsFlickSignal(string signal) => signal == CompFlickable.FlickedOnSignal || signal == CompFlickable.FlickedOffSignal;

        /// <summary>" (switched off)" / " (area stopped)" for an inspect line, or "" while the thing works.</summary>
        public static string OffSuffix(Thing t)
        {
            if (t == null) return "";
            if (!DNDMAreas.DefWorks(t.def)) return " (" + "DNDM_AngelAreaOffStopped".Translate().Resolve() + ")";
            if (FlickedOff(t)) return "\n" + "DNDM_AngelSwitchedOff".Translate().Resolve();
            return "";
        }

        /// <summary>The Angel's factor of a tier (settings; default x3 / x5 / x10).</summary>
        public static float Tier(int tier) => DNDMMod.Settings?.AngelTier(tier) ?? 1f;

        /// <summary>The live, working buildings of the given defs on a map (spawned, area works, CompFlickable on).</summary>
        public static IEnumerable<Thing> Working(Map map, IEnumerable<ThingDef> defs)
        {
            if (map == null || defs == null) yield break;
            foreach (var d in defs)
            {
                if (d == null) continue;
                var list = map.listerThings.ThingsOfDef(d);
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    if (!t.Spawned || !DNDMAreas.DefWorks(t.def)) continue;
                    if (t.TryGetComp<CompFlickable>() is CompFlickable fl && !fl.SwitchIsOn) continue;
                    yield return t;
                }
            }
        }

        /// <summary>The highest tier among the working buildings of these defs on the map (0 = none).</summary>
        public static int BestTier(Map map, IEnumerable<ThingDef> defs)
        {
            int best = 0;
            foreach (var t in Working(map, defs))
            {
                int tier = t.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1;
                if (tier < 1) tier = 1;
                if (tier > best) best = tier;
            }
            return best;
        }

        /// <summary>The three tier defs "DNDM_&lt;area&gt;_&lt;family&gt;_MkI/II/III" (missing ones are null).</summary>
        public static ThingDef[] Tiers(string area, string family)
        {
            var r = new ThingDef[3];
            string[] roman = { "I", "II", "III" };
            for (int i = 0; i < 3; i++) r[i] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_" + area + "_" + family + "_Mk" + roman[i]);
            return r;
        }
    }

    /// <summary>A new game or a load starts (both call Game.ClearCaches first, before anything spawns): stale statics go.</summary>
    [HarmonyPatch(typeof(Game), nameof(Game.ClearCaches))]
    static class Patch_DNDMAngelResetOnNewGame
    {
        static void Postfix() => DNDMAngel.ResetGameStatics();
    }

    /// <summary>The maps of a game are thrown away (back to the main menu, before a load): the registries let go of them at once.</summary>
    [HarmonyPatch(typeof(Verse.Profile.MemoryUtility), nameof(Verse.Profile.MemoryUtility.ClearAllMapsAndWorld))]
    static class Patch_DNDMAngelResetOnClearMaps
    {
        static void Prefix() => DNDMAngel.ResetGameStatics();
    }
}
