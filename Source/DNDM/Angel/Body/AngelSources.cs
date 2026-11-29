using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// A standing Angel's building of the Body and Decay areas that reaches cells around it (radius per tier from the area's
    /// settings through <see cref="DNDMAuras.RadiusOf"/>, 0 or less = the whole map) and may act now and then (a day counter that is
    /// saved with the building, so a reload never resets the clock). Registers itself while spawned, so rules that ask "is this
    /// plant / thing / pawn in range of a working source of family X?" are a short loop over the few sources, never a map scan.
    /// XML names the comp class per family (compClass) and the family key ("AngelDecay.Rust").
    /// </summary>
    public class CompProperties_DNDMAngelSource : CompProperties
    {
        public string family;
        /// <summary>Used when the area registered no radius for the family: cells, 0 or less = whole map.</summary>
        public float radius = 10f;
        public CompProperties_DNDMAngelSource() { compClass = typeof(CompDNDMAngelSource); }
    }

    public class CompDNDMAngelSource : ThingComp
    {
        public CompProperties_DNDMAngelSource Props => (CompProperties_DNDMAngelSource)props;

        int lastEvent = int.MinValue;
        [JBFramework.KitTransient("cache of Working/Radius, refreshed at most every 30 ticks (dropped on spawn)")] int workTick = -99999;
        [JBFramework.KitTransient("cache of Working, refreshed at most every 30 ticks")] bool workVal;
        [JBFramework.KitTransient("cache of Radius, refreshed at most every 30 ticks")] float radiusVal;

        public int Tier
        {
            get
            {
                int t = parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
                return t < 1 ? 1 : (t > 3 ? 3 : t);
            }
        }

        public bool SwitchedOn => (parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true) && DNDMAreas.DefWorks(parent.def);

        /// <summary>Spawned, area works, switch on. Re-evaluated at most every 30 ticks (rules ask this per plant or item).</summary>
        public bool Working
        {
            get
            {
                int now = Find.TickManager.TicksGame;
                if (now - workTick >= 30 || now < workTick) Refresh(now);
                return workVal;
            }
        }

        void Refresh(int now)
        {
            workTick = now;
            workVal = parent.Spawned && SwitchedOn;
            radiusVal = DNDMAuras.Radius(Props.family, Tier, Props.radius);
        }

        /// <summary>Forget the cached state (tests, settings changes).</summary>
        public void Invalidate() { workTick = -99999; }

        /// <summary>Cells around the building; 0 or less = the whole map.</summary>
        public float Radius { get { var _ = Working; return radiusVal; } }

        public bool Reaches(IntVec3 c)
        {
            float r = Radius;
            if (r <= 0f) return true;
            return (parent.Position - c).LengthHorizontalSquared <= r * r;
        }

        /// <summary>How often the building's rare tick came (tests, diagnosis).</summary>
        [JBFramework.KitTransient("diagnosis counter of rare ticks since the building spawned")] public int Pulses;

        public override void CompTickRare()
        {
            base.CompTickRare();
            Pulses++;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (lastEvent == int.MinValue || !respawningAfterLoad) lastEvent = Find.TickManager.TicksGame;
            workTick = -99999;
            AngelSources.Add(this);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            AngelSources.Remove(this);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastEvent, "angelLast", int.MinValue);
        }

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            if (signal == "FlickedOn" || signal == "FlickedOff") Invalidate();
        }

        /// <summary>True once every <paramref name="days"/> days of game time (the clock restarts when it fires).</summary>
        protected bool Due(float days)
        {
            int now = Find.TickManager.TicksGame;
            if (lastEvent == int.MinValue || now < lastEvent) { lastEvent = now; return false; }
            if (days <= 0f) return false;
            if (now - lastEvent < (int)(days * 60000f)) return false;
            lastEvent = now;
            return true;
        }

        /// <summary>Ticks until <see cref="Due"/> fires next (for the inspect line and tests).</summary>
        public int TicksUntilDue(float days)
        {
            if (days <= 0f || lastEvent == int.MinValue) return -1;
            return Mathf.Max(0, lastEvent + (int)(days * 60000f) - Find.TickManager.TicksGame);
        }

        /// <summary>Tests: makes the next <see cref="Due"/> of any interval fire now.</summary>
        public void ForceDueNow() { lastEvent = -2000000000; }

        /// <summary>The comp's wish for an inspect line about its timer ("next one in 3 days"), or null.</summary>
        protected virtual string TimerLine() => null;

        /// <summary>The same building also carries the generic aura comp, which already draws the ring and names the reach.</summary>
        bool AuraDraws => parent.GetComp<CompDNDMAngelAura>() != null;

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (AuraDraws) return;
            float r = Radius;
            if (r > 0f && r < GenRadial.MaxRadialPatternRadius) GenDraw.DrawRadiusRing(parent.Position, r);
        }

        public override string CompInspectStringExtra()
        {
            if (AuraDraws) return DNDMAreas.DefWorks(parent.def) ? TimerLine() : null;
            float r = Radius;
            string s = r > 0f ? "DNDM_Aura_Radius".Translate(DNDMText.Dec(r, "0.#")).Resolve() : "DNDM_Aura_WholeMap".Translate().Resolve();
            if (!DNDMAreas.DefWorks(parent.def)) return s + " (" + "DNDM_AngelAreaOffStopped".Translate() + ")";
            string t = TimerLine();
            return string.IsNullOrEmpty(t) ? s : s + "\n" + t;
        }

        /// <summary>"3 days" / "1 day" / "0.5 days" in the game's language.</summary>
        public static string DaysText(float days)
            => Mathf.Abs(days - 1f) < 0.001f ? "DNDM_AngelBody_Days1".Translate().Resolve() : "DNDM_AngelBody_DaysN".Translate(DNDMText.Dec(days, "0.##")).Resolve();

        /// <summary>"next in 2.3 days" line from a tick count.</summary>
        public static string NextText(int ticks)
        {
            if (ticks < 0) return null;
            float d = ticks / 60000f;
            return "DNDM_AngelBody_NextIn".Translate(d >= 0.1f ? DaysText(Mathf.Round(d * 10f) / 10f) : DNDMText.Ticks(ticks)).Resolve();
        }
    }

    /// <summary>The registry of every standing Angel's source by family key, plus the questions the rules ask it.</summary>
    public static class AngelSources
    {
        static readonly Dictionary<string, List<CompDNDMAngelSource>> all = new Dictionary<string, List<CompDNDMAngelSource>>();
        static readonly List<CompDNDMAngelSource> none = new List<CompDNDMAngelSource>();

        // the things of a game that was left are never despawned: forget them when the next game starts (or the maps are dropped)
        static AngelSources() { DNDMAngel.GameReset += Clear; }

        /// <summary>Forgets every registered source (a new game or a load; tests).</summary>
        public static void Clear() => all.Clear();

        /// <summary>The source still stands on a map of the running game.</summary>
        static bool Live(CompDNDMAngelSource c)
        {
            var t = c?.parent;
            if (t == null || t.Destroyed || !t.Spawned) return false;
            var m = t.Map;
            return m != null && Find.Maps.Contains(m);
        }

        internal static void Add(CompDNDMAngelSource c)
        {
            string f = c?.Props?.family;
            if (f == null) return;
            if (!all.TryGetValue(f, out var list)) all[f] = list = new List<CompDNDMAngelSource>();
            // sources of an earlier game or a removed map must not pile up
            list.RemoveAll(x => x == c || !Live(x));
            list.Add(c);
        }

        internal static void Remove(CompDNDMAngelSource c)
        {
            string f = c?.Props?.family;
            if (f != null && all.TryGetValue(f, out var list)) list.Remove(c);
        }

        /// <summary>True when any source of this family is registered at all (the cheap first test of every rule).</summary>
        public static bool Any(string family) => all.TryGetValue(family, out var l) && l.Count > 0;

        public static List<CompDNDMAngelSource> Of(string family) => all.TryGetValue(family, out var l) ? l : none;

        /// <summary>The highest tier among the working sources of the family on this map that reach the cell (0 = none).</summary>
        public static int TierAt(Map map, string family, IntVec3 cell)
        {
            if (map == null || !all.TryGetValue(family, out var l)) return 0;
            int best = 0;
            for (int i = 0; i < l.Count; i++)
            {
                var c = l[i];
                if (!Live(c) || c.parent.Map != map) continue;
                int t = c.Tier;
                if (t <= best || !c.Working || !c.Reaches(cell)) continue;
                best = t;
            }
            return best;
        }

        /// <summary>The highest tier among the working sources of the family on this map (0 = none), wherever they reach.</summary>
        public static int BestOn(Map map, string family)
        {
            if (map == null || !all.TryGetValue(family, out var l)) return 0;
            int best = 0;
            for (int i = 0; i < l.Count; i++)
            {
                var c = l[i];
                if (!Live(c) || c.parent.Map != map) continue;
                if (c.Tier > best && c.Working) best = c.Tier;
            }
            return best;
        }

        /// <summary>The highest tier of the family on any map (for rules that cannot tell which map they are on).</summary>
        public static int BestAnywhere(string family)
        {
            if (!all.TryGetValue(family, out var l)) return 0;
            int best = 0;
            for (int i = 0; i < l.Count; i++)
            {
                var c = l[i];
                if (c.Tier > best && Live(c) && c.Working) best = c.Tier;
            }
            return best;
        }
    }

    /// <summary>Small things both Angel's areas of this worker do to hediff stages and texts.</summary>
    public static class AngelUtil
    {
        public static void SetFactor(HediffStage st, StatDef stat, float v)
        {
            if (st == null || stat == null) return;
            if (st.statFactors == null) st.statFactors = new List<StatModifier>();
            var m = st.statFactors.Find(x => x.stat == stat);
            if (m == null) st.statFactors.Add(new StatModifier { stat = stat, value = v }); else m.value = v;
        }

        public static void SetPostFactor(HediffStage st, PawnCapacityDef cap, float v)
        {
            if (st == null || cap == null) return;
            if (st.capMods == null) st.capMods = new List<PawnCapacityModifier>();
            var m = st.capMods.Find(x => x.capacity == cap);
            if (m == null) st.capMods.Add(new PawnCapacityModifier { capacity = cap, postFactor = v }); else m.postFactor = v;
        }

        /// <summary>The hediff's tier (1..3) from its severity, 0 when the pawn does not have it.</summary>
        public static int TierOf(Pawn p, HediffDef def)
        {
            if (p?.health?.hediffSet == null || def == null) return 0;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null) return 0;
            return h.Severity >= 2.5f ? 3 : (h.Severity >= 1.5f ? 2 : 1);
        }

        // ThingDef caches its detailed description (info card) in a private field; Def caches LabelCap. Both must be reset or a
        // changed setting keeps showing the old numbers until restart.
        static AccessTools.FieldRef<ThingDef, string> descCache;
        static bool descCacheTried;

        public static void ClearTextCaches(ThingDef d)
        {
            if (d == null) return;
            d.ClearCachedData();
            if (!descCacheTried)
            {
                descCacheTried = true;
                try
                {
                    if (AccessTools.Field(typeof(ThingDef), "descriptionDetailedCached") != null)
                        descCache = AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached");
                }
                catch (Exception e) { DNDMLog.Warn("Angel: description cache not found (" + e.Message + "); info cards update after a restart."); }
            }
            if (descCache != null) descCache(d) = null;
        }

        /// <summary>Label and description of a building def (and its blueprint, frame and install blueprint) from translated text.</summary>
        public static void SetText(ThingDef d, string label, string desc)
        {
            if (d == null) return;
            d.label = label;
            d.description = desc;
            if (d.blueprintDef != null) d.blueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.installBlueprintDef != null) d.installBlueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.frameDef != null) d.frameDef.label = d.label + "FrameLabelExtra".Translate();
            ClearTextCaches(d);
            ClearTextCaches(d.blueprintDef);
            ClearTextCaches(d.installBlueprintDef);
            ClearTextCaches(d.frameDef);
        }

        public static void SetText(TerrainDef d, string label, string desc)
        {
            if (d == null) return;
            d.label = label;
            d.description = desc;
            d.ClearCachedData();
            if (d.blueprintDef != null) d.blueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
        }

        /// <summary>"within 10 tiles" / "anywhere on the map" for the descriptions.</summary>
        public static string RangeText(float r)
            => r > 0f ? "DNDM_AngelBody_RangeCells".Translate(DNDMText.Dec(r, "0.#")).Resolve() : "DNDM_AngelBody_RangeMap".Translate().Resolve();

        public static string Num(float v) => DNDMText.Dec(v, "0.##");
        public static string Pct(float f) => DNDMText.Dec(f * 100f, "0.#");
        public static string Days(float d) => CompDNDMAngelSource.DaysText(d);

        /// <summary>"every day" / "every 3 days" in the game's language.</summary>
        public static string Every(float d)
            => Mathf.Abs(d - 1f) < 0.001f ? "DNDM_AngelBody_Every1".Translate().Resolve() : "DNDM_AngelBody_EveryN".Translate(DNDMText.Dec(d, "0.##")).Resolve();
    }
}
