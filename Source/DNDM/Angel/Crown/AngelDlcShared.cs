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
    /// <summary>
    /// The best working tier of one Angel's family per map (W6a: Crown, Faith, Gravship). Every family of these three areas works on
    /// the whole map ("the strongest one counts"), so the hot paths (mood, stats, ticks) only ask this cache: one dictionary lookup,
    /// refreshed at most every 250 ticks, cleared at once when a building of these areas spawns, despawns or is flicked.
    /// </summary>
    public sealed class AngelFamilyTier
    {
        static readonly List<AngelFamilyTier> all = new List<AngelFamilyTier>();
        public const int Interval = 250;

        // the maps of a game that was left must not stay in the caches (a new game's ticks start low again)
        static AngelFamilyTier() { DNDMAngel.GameReset += ResetAll; }

        readonly string area, family;
        ThingDef[] defs;
        readonly Dictionary<Map, int> tier = new Dictionary<Map, int>();
        readonly Dictionary<Map, int> tick = new Dictionary<Map, int>();
        int homeTick = -99999, homeTier;

        public AngelFamilyTier(string area, string family)
        {
            this.area = area; this.family = family;
            all.Add(this);
        }

        public string Area => area;
        public string Family => family;
        /// <summary>The three tier defs (missing ones are null; all null when the area's folder is not loaded).</summary>
        public ThingDef[] Defs => defs ?? (defs = DNDMAngel.Tiers(area, family));
        public bool Owns(ThingDef d) => d != null && Array.IndexOf(Defs, d) >= 0;

        static int Now => Find.TickManager?.TicksGame ?? 0;
        static bool Playing => Current.ProgramState == ProgramState.Playing && Find.Maps != null;

        /// <summary>Highest working tier of this family on the map (0 = none).</summary>
        public int On(Map map)
        {
            if (map == null || !Playing) return 0;
            int now = Now;
            if (tick.TryGetValue(map, out int t0) && now - t0 < Interval && now >= t0) return tier[map];
            if (tick.Count > 64) { tick.Clear(); tier.Clear(); }
            int v = DNDMAngel.BestTier(map, Defs);
            tier[map] = v; tick[map] = now;
            return v;
        }

        /// <summary>Highest working tier on any of the player's home maps (for effects without a map of their own, like permits).</summary>
        public int OnHomeMaps()
        {
            if (!Playing) return 0;
            int now = Now;
            if (now - homeTick < Interval && now >= homeTick) return homeTier;
            int best = 0;
            foreach (var m in Find.Maps)
                if (m.IsPlayerHome) best = Mathf.Max(best, On(m));
            homeTier = best; homeTick = now;
            return best;
        }

        /// <summary>Highest working tier on any map (fast "is anything of this family active at all").</summary>
        public int Anywhere()
        {
            if (!Playing) return 0;
            int best = 0;
            foreach (var m in Find.Maps) best = Mathf.Max(best, On(m));
            return best;
        }

        public void Reset() { tier.Clear(); tick.Clear(); homeTick = -99999; }

        /// <summary>Forgets every cached tier (a building of these areas came or went).</summary>
        public static void ResetAll() { foreach (var f in all) f.Reset(); AngelMoodRules.Reset(); }

        /// <summary>The family of a def of these areas, or null.</summary>
        public static AngelFamilyTier Of(ThingDef d)
        {
            foreach (var f in all) if (f.Owns(d)) return f;
            return null;
        }
    }

    /// <summary>Area-specific work of the buildings of Crown, Faith and Gravship (all map-wide, the strongest one counts).</summary>
    public class CompProperties_AngelDlcA : CompProperties
    {
        public CompProperties_AngelDlcA() { compClass = typeof(CompAngelDlcA); }
    }

    public class CompAngelDlcA : ThingComp
    {
        public int Tier => Mathf.Clamp(parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1, 1, 3);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            AngelFamilyTier.ResetAll();
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            AngelFamilyTier.ResetAll();
        }

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            if (signal == CompFlickable.FlickedOnSignal || signal == CompFlickable.FlickedOffSignal) AngelFamilyTier.ResetAll();
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned) return;
            try { AngelFaithModule.Instance?.Tick(parent); }
            catch (Exception e) { OtherMods.Once("angeldlca " + parent.def.defName, "Angel's " + parent.def.defName + " failed: " + e.Message); }
        }

        /// <summary>True when this building is the one that does the map's work (the first working one of the strongest tier).</summary>
        public bool Leads()
        {
            var fam = AngelFamilyTier.Of(parent.def);
            if (fam == null || !parent.Spawned) return false;
            int best = fam.On(parent.Map);
            if (best <= 0 || Tier != best) return false;
            foreach (var t in DNDMAngel.Working(parent.Map, fam.Defs))
                if ((t.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1) == best) return ReferenceEquals(t, parent);
            return false;
        }

        public override string CompInspectStringExtra()
        {
            var fam = AngelFamilyTier.Of(parent.def);
            string area = parent.def.GetModExtension<DNDMDefExtension>()?.category ?? "";
            if (fam == null) return null;
            if (!DNDMAreas.DefWorks(parent.def)) return "DNDM_AngelAreaOffStopped".Translate();
            if (parent.TryGetComp<CompFlickable>() is CompFlickable fl && !fl.SwitchIsOn) return ("DNDM_" + area + "_InspectOff").Translate();
            int best = fam.On(parent.Map);
            return ("DNDM_" + area + "_Inspect").Translate(FaithUtil.Roman[Mathf.Clamp(best, 1, 3) - 1]);
        }
    }

    /// <summary>
    /// Mood rules of Crown (title penalties) and Faith (penalties from the colonist's own precepts): a factor on the NEGATIVE mood
    /// offset of a thought, capped so one thought never costs more than the area's cap (a thought that was already worse stays as it was).
    /// </summary>
    public static class AngelMoodRules
    {
        static int checkTick = -99999;
        static bool any;

        public static void Reset() { checkTick = -99999; }

        /// <summary>Anything of Crown's Etiquette or Faith's Schism works on any map (refreshed every 250 ticks).</summary>
        public static bool Any
        {
            get
            {
                if (Current.ProgramState != ProgramState.Playing) return false;
                int now = Find.TickManager?.TicksGame ?? 0;
                if (now - checkTick < AngelFamilyTier.Interval && now >= checkTick) return any;
                checkTick = now;
                any = (AngelCrownModule.Instance?.EtiquetteAnywhere() ?? false) || (AngelFaithModule.Instance?.SchismAnywhere() ?? false);
                return any;
            }
        }

        public static bool PlayerPawn(Pawn p) => p != null && p.Faction == Faction.OfPlayer && p.RaceProps != null && p.RaceProps.Humanlike && !p.Dead;

        public static float Apply(Thought th, float value)
        {
            if (value >= 0f || th?.def == null) return value;
            Pawn p = th.pawn;
            if (!PlayerPawn(p)) return value;
            Map map = p.MapHeld;
            if (map == null) return value;
            float f = 1f, cap = 0f;
            var crown = AngelCrownModule.Instance;
            if (crown != null && crown.IsTitleThought(th.def))
            {
                int t = crown.EtiquetteOn(map);
                if (t > 0) { f = Mathf.Max(f, crown.MoodFactor(t)); cap = Mathf.Max(cap, crown.moodCap); }
            }
            var faith = AngelFaithModule.Instance;
            if (faith != null && th.sourcePrecept?.ideo != null && th.sourcePrecept.ideo == p.Ideo)
            {
                int t = faith.SchismOn(map);
                if (t > 0) { f = Mathf.Max(f, faith.MoodFactor(t)); cap = Mathf.Max(cap, faith.moodCap); }
            }
            if (f <= 1.0001f) return value;
            float v = value * f;
            if (cap > 0f) v = Mathf.Max(v, -cap);
            return Mathf.Min(value, v);
        }
    }

    /// <summary>
    /// <see cref="AngelMoodRules"/> on every MoodOffset of every thought class (vanilla, DLCs, mods): several overrides do not call the
    /// base method (Thought_DecreeUnmet, the precept situationals), others do (Thought_Memory). A depth counter makes sure only the
    /// outermost MoodOffset of a thought is changed, exactly once; the finalizer puts the counter back even when the method throws.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_AngelMoodOffset
    {
        [ThreadStatic] static int depth;

        static bool Prepare() => ModsConfig.RoyaltyActive || ModsConfig.IdeologyActive;

        static IEnumerable<MethodBase> TargetMethods()
        {
            var seen = new HashSet<MethodBase>();
            foreach (var t in AccessTools.AllTypes())
            {
                MethodInfo m = null;
                try
                {
                    if (t == null || !typeof(Thought).IsAssignableFrom(t) || t.ContainsGenericParameters) continue;
                    m = t.GetMethod(nameof(Thought.MoodOffset), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                }
                catch (Exception) { m = null; }
                if (m != null && !m.IsAbstract && m.ReturnType == typeof(float) && m.GetMethodBody() != null && seen.Add(m)) yield return m;
            }
        }

        static void Prefix(out int __state) { __state = depth; depth = __state + 1; }

        static void Finalizer(Thought __instance, Exception __exception, int __state, ref float __result)
        {
            depth = __state;
            if (__state != 0 || __exception != null || __result >= 0f) return;
            if (!AngelMoodRules.Any) return;
            try { __result = AngelMoodRules.Apply(__instance, __result); }
            catch (Exception e) { OtherMods.Once("angelmood", "Angel's mood rule failed: " + e.Message); }
        }
    }
}
