using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's quartermaster (Combat Extended). One family: Angel's Quartermaster Mk. I-III. While one works on a map,
    /// (1) every day at midnight 3 / 8 / 20 % of every ammunition stack lying on the map vanishes "for audit" (ammunition = a thing whose
    /// def is a <c>CombatExtended.AmmoDef</c>, found by class name only: no compile reference), and (2) colonists reload 1.5 / 2 / 3 times
    /// slower: CE divides every reload time by the pawn's <c>ReloadSpeed</c> stat (<c>JobDriver_Reload</c>, <c>JobDriver_ReloadTurret</c>,
    /// verified against CombatExtended.dll 16.7), so one <see cref="DNDMStatRules"/> rule on that stat does it.
    /// CE has no 1.7 build yet: this area is written and checked against the 1.6 build and its code; its own test runs with a stand-in
    /// stat and stand-in ammunition (see <see cref="IsAmmoTest"/>), and the real thing works as soon as CE loads on 1.7.
    /// </summary>
    public sealed class AngelCEModule : DNDMAngelModule
    {
        public const string PackageId = "CETeam.CombatExtended";
        public static AngelCEModule Instance;
        public AngelCEModule() { Instance = this; }
        public override string Id => "AngelCE";
        public override int Order => 2230;
        public override bool Available => OtherMods.Active(PackageId);

        // ---------------- settings (bound in tools/settings/parts/angelce.py) ----------------
        /// <summary>Share of every ammunition stack that vanishes each day, Mk. I / II / III.</summary>
        public float[] auditShare = { 0.03f, 0.08f, 0.20f };
        /// <summary>How many times slower colonists reload, Mk. I / II / III.</summary>
        public float[] reloadSlower = { 1.5f, 2f, 3f };
        /// <summary>The audit also takes ammunition that colonists carry in their inventory (off: only what lies around or sits in storage).</summary>
        public bool auditCarried = false;

        public static bool ReloadHooked;

        public override void OnDefsLoaded()
        {
            HookReload(DefDatabase<StatDef>.GetNamedSilentFail("ReloadSpeed"));
            AngelModSources.InspectText("AngelCE", "Quartermaster", t => "DNDM_AngelCE_Status".Translate(DNDMText.Dec(AngelModSources.At(auditShare, t) * 100f, "0.#"), DNDMText.Dec(AngelModSources.At(reloadSlower, t), "0.##")).Resolve());
        }

        public override void Apply() => AngelModSources.Reset();

        /// <summary>Puts the "slower reloads" rule on CE's ReloadSpeed stat (tests pass a stand-in stat).</summary>
        internal static void HookReload(StatDef reloadSpeed)
        {
            if (reloadSpeed == null)
            {
                OtherMods.Once("angelce.reload", "Angel's Quartermaster: Combat Extended's ReloadSpeed stat not found (CE for this game version not loaded, or a CE update?): reloads are not slowed down, the daily audit still works.");
                return;
            }
            ReloadHooked = true;
            AngelModSources.StatRule(reloadSpeed, "AngelCE.Reload", "AngelCE", "Quartermaster", "DNDM_AngelCE_Label", t => 1f / Mathf.Max(1f, AngelModSources.At(Instance.reloadSlower, t)));
        }

        /// <summary>Test hook: when set, replaces "is this def Combat Extended ammunition" (CE itself is not loadable on 1.7 yet).</summary>
        internal static Func<ThingDef, bool> IsAmmoTest;

        static readonly Dictionary<ThingDef, bool> ammoDefs = new Dictionary<ThingDef, bool>();

        /// <summary>True for Combat Extended ammunition: a def whose class is <c>CombatExtended.AmmoDef</c>.</summary>
        public static bool IsAmmo(ThingDef d)
        {
            if (d == null) return false;
            if (IsAmmoTest != null) return IsAmmoTest(d);
            if (!ammoDefs.TryGetValue(d, out bool b)) ammoDefs[d] = b = d.GetType().FullName == "CombatExtended.AmmoDef";
            return b;
        }
    }

    /// <summary>
    /// The Quartermaster's audit: once per local day and map, at midnight. The audited day is saved on every Quartermaster of the map
    /// (a vanilla int in its comp node), so a load inside the midnight hour does not audit the same day twice; the per-session table
    /// only covers maps whose quartermasters were all rebuilt, and it is forgotten when another game starts (map ids repeat).
    /// </summary>
    public static class DNDMQuartermaster
    {
        static readonly Dictionary<int, int> lastDay = new Dictionary<int, int>();

        static DNDMQuartermaster() { DNDMAngel.GameReset += Forget; }

        /// <summary>A new game or a load: the map ids of the old game mean nothing any more.</summary>
        public static void Forget() => lastDay.Clear();

        /// <summary>Tests: forget which days were audited (also the days saved on the quartermasters).</summary>
        internal static void ResetForTests()
        {
            lastDay.Clear();
            foreach (var map in Find.Maps)
                foreach (var q in Quartermasters(map)) q.auditedDay = -1;
        }

        static IEnumerable<CompDNDMQuartermaster> Quartermasters(Map map)
        {
            foreach (var d in DNDMAngel.Tiers("AngelCE", "Quartermaster"))
            {
                if (d == null) continue;
                var list = map.listerThings.ThingsOfDef(d);
                for (int i = 0; i < list.Count; i++)
                    if (list[i].TryGetComp<CompDNDMQuartermaster>() is CompDNDMQuartermaster q) yield return q;
            }
        }

        /// <summary>
        /// Called every 250 ticks by each Quartermaster. At local hour 0 of a day that was not audited yet it takes the strongest working
        /// quartermaster's share of every ammunition stack on the map. Returns the number of items that vanished, -1 when nothing was due.
        /// <paramref name="hour"/> is the local hour (tests pass their own).
        /// </summary>
        public static int Pulse(Map map, int hour, Thing source = null)
        {
            var m = AngelCEModule.Instance;
            if (m == null || map == null || hour != 0) return -1;
            int day = GenLocalDate.Year(map) * 1000 + GenLocalDate.DayOfYear(map);
            if (lastDay.TryGetValue(map.uniqueID, out int d) && d == day) return -1;
            var qms = Quartermasters(map).ToList();
            if (qms.Any(q => q.auditedDay == day)) { lastDay[map.uniqueID] = day; return -1; }   // audited before the last load
            int tier = AngelModSources.TierOn(map, "AngelCE", "Quartermaster");
            if (tier <= 0) return -1;
            lastDay[map.uniqueID] = day;
            foreach (var q in qms) q.auditedDay = day;
            return Audit(map, AngelModSources.At(m.auditShare, tier), source);
        }

        /// <summary>Takes <paramref name="share"/> (0..1) of every ammunition stack on the map, rounded at random so small stacks lose their share on average.</summary>
        public static int Audit(Map map, float share, Thing source = null)
        {
            var m = AngelCEModule.Instance;
            share = Mathf.Clamp01(share);
            if (m == null || map == null || share <= 0f) return 0;
            int gone = 0;
            var stacks = new List<Thing>();
            foreach (var t in map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
                if (t.stackCount > 0 && AngelCEModule.IsAmmo(t.def)) stacks.Add(t);
            if (m.auditCarried)
                foreach (var p in map.mapPawns.FreeColonistsSpawned)
                    if (p.inventory?.innerContainer != null)
                        foreach (var t in p.inventory.innerContainer)
                            if (t.stackCount > 0 && AngelCEModule.IsAmmo(t.def)) stacks.Add(t);
            foreach (var t in stacks)
            {
                int take = Mathf.Min(t.stackCount, GenMath.RoundRandom(t.stackCount * share));
                if (take <= 0) continue;
                gone += take;
                if (take >= t.stackCount) t.Destroy(DestroyMode.Vanish);
                else t.stackCount -= take;
            }
            if (gone > 0)
                Messages.Message("DNDM_AngelCE_Audited".Translate(gone), source != null && source.Spawned ? new TargetInfo(source) : TargetInfo.Invalid, MessageTypeDefOf.NegativeEvent, false);
            return gone;
        }
    }

    /// <summary>The Quartermaster building: the shared source comp plus the daily audit.</summary>
    public class CompDNDMQuartermaster : CompDNDMAngelModSource
    {
        /// <summary>The local day (year x 1000 + day of year) of the last audit on this map; saved, so a load does not audit twice.</summary>
        public int auditedDay = -1;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref auditedDay, "dndmAuditedDay", -1);
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !SwitchedOn || !DNDMAreas.DefWorks(parent.def)) return;
            try { DNDMQuartermaster.Pulse(parent.Map, GenLocalDate.HourInteger(parent.Map), parent); }
            catch (Exception e) { OtherMods.Once("angelce.audit", "Angel's Quartermaster audit failed: " + e.Message); }
        }
    }
}
