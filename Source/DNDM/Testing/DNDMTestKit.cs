#if JB_TESTS
// In-game test helpers of Definitely Not Dev Mode (compiled only with -p:JBTests=true, never shipped). Used by the core suites
// (DNDMCoreSuites.cs) and meant for the area suites: real construction (blueprint → haul → frame → building) with a fresh
// builder colonist, free rectangles, settings changes that are put back, float menu inspection.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DNDM.Testing
{
    /// <summary>Result holder for a coroutine wait (C# iterators cannot return values).</summary>
    internal sealed class Wait
    {
        public bool Ok;
        public int Ticks;
        /// <summary>Yields 30-tick steps until <paramref name="cond"/> is true or <paramref name="max"/> ticks passed.</summary>
        public IEnumerable<int> Until(Func<bool> cond, int max)
        {
            Ok = false; Ticks = 0;
            while (Ticks < max)
            {
                bool c = false;
                try { c = cond(); } catch { c = false; }
                if (c) { Ok = true; yield break; }
                Ticks += 30;
                yield return 30;
            }
            try { Ok = cond(); } catch { Ok = false; }
        }
    }

    internal static class DNDMTestKit
    {
        public static ThingDef T(string defName) => DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        public static KitMod K => DNDMMod.K;

        /// <summary>A fresh player colonist next to <paramref name="near"/> who can build and haul (construction 20), everything else off.</summary>
        public static Pawn Builder(Map map, IntVec3 near)
        {
            Pawn p = null;
            for (int i = 0; i < 20; i++)
            {
                var req = new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                    canGeneratePawnRelations: false, mustBeCapableOfViolence: false, allowAddictions: false, allowFood: false);
                var c = PawnGenerator.GeneratePawn(req);
                if (!c.WorkTypeIsDisabled(WorkTypeDefOf.Construction) && !c.WorkTypeIsDisabled(WorkTypeDefOf.Hauling)) { p = c; break; }
                c.Destroy();
            }
            if (p == null) return null;
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(near, map, 5f), map);
            var sk = p.skills?.GetSkill(SkillDefOf.Construction);
            if (sk != null) { sk.Level = 20; sk.passion = Passion.None; }
            p.workSettings.EnableAndInitialize();
            foreach (var w in DefDatabase<WorkTypeDef>.AllDefsListForReading) if (!p.WorkTypeIsDisabled(w)) p.workSettings.SetPriority(w, 0);
            p.workSettings.SetPriority(WorkTypeDefOf.Construction, 1);
            p.workSettings.SetPriority(WorkTypeDefOf.Hauling, 1);
            if (p.needs?.food != null) p.needs.food.CurLevelPercentage = 1f;
            if (p.needs?.rest != null) p.needs.rest.CurLevelPercentage = 1f;
            if (p.needs?.joy != null) p.needs.joy.CurLevelPercentage = 1f;
            if (p.needs?.mood != null) p.needs.mood.CurLevel = 1f;
            return p;
        }

        /// <summary>
        /// Map hygiene at the start of a suite that needs calm colonists (doors, material, royalty, gravship): earlier suites of a
        /// long run can leave a hostile or aggressive pawn behind (run dfin_all: bites and scratches, a colonist fleeing instead of
        /// meditating; the door builder downed in dar2/dar3). They are named in a note and removed; colonists' wounds are healed.
        /// </summary>
        public static void Calm(TestContext t, Map map)
        {
            try
            {
                var bad = map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && (p.HostileTo(Faction.OfPlayer) || (p.InMentalState && p.MentalStateDef.IsAggro))).ToList();
                if (bad.Count > 0)
                    t.Note("map calmed before the suite: " + string.Join(", ", bad.Select(p => p.LabelShort + " (" + p.def.defName + ", " + (p.MentalStateDef?.defName ?? p.Faction?.Name ?? "no faction") + ") at " + p.Position)));
                foreach (var p in bad) if (!p.Destroyed) p.Destroy(DestroyMode.Vanish);
                foreach (var c in map.mapPawns.FreeColonistsSpawned.ToList())
                {
                    foreach (var h in c.health.hediffSet.hediffs.Where(h => h is Hediff_Injury || h.def == HediffDefOf.BloodLoss).ToList()) c.health.RemoveHediff(h);
                    if (c.InMentalState) c.MentalState.RecoverFromState();
                    c.jobs?.StopAll();
                }
            }
            catch (Exception e) { t.Note("calming the map failed: " + e.Message); }
        }

        /// <summary>Everything that can keep a builder from working: downed/dead, hediffs, capacities, temperature, vacuum, gas, mental state, hostiles.</summary>
        public static string BuilderState(Pawn p, Map map)
        {
            if (p == null) return "no builder";
            var parts = new List<string> { "dead " + p.Dead, "downed " + p.Downed, "spawned " + p.Spawned, "job " + p.CurJobDef?.defName, "at " + p.Position };
            try
            {
                parts.Add("hediffs " + string.Join("/", p.health.hediffSet.hediffs.Select(h => h.def.defName + (h.Part != null ? "@" + h.Part.def.defName : "") + "=" + h.Severity.ToString("0.##"))));
                parts.Add("consciousness " + p.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness).ToString("0.##") + ", moving " + p.health.capacities.GetLevel(PawnCapacityDefOf.Moving).ToString("0.##"));
                parts.Add("pain " + p.health.hediffSet.PainTotal.ToString("0.##") + ", forced downed " + p.health.forceDowned);
                if (p.Spawned) parts.Add("temperature " + p.AmbientTemperature.ToString("0") + " °C, vacuum " + p.Position.GetVacuum(p.Map).ToString("0.##") + ", gas " + (p.Position.AnyGas(p.Map, GasType.ToxGas) ? "tox" : "-"));
                parts.Add("mental " + p.MentalStateDef?.defName);
                if (map != null) parts.Add("hostiles " + string.Join("/", map.mapPawns.AllPawnsSpawned.Where(x => x.HostileTo(Faction.OfPlayer)).Select(x => x.def.defName + "@" + x.Position)));
                if (map != null) parts.Add("conditions " + string.Join("/", map.gameConditionManager.ActiveConditions.Select(x => x.def.defName)));
            }
            catch (Exception e) { parts.Add("(diagnosis failed: " + e.Message + ")"); }
            return string.Join("; ", parts);
        }

        /// <summary>A free, reachable rectangle near the map anchor (ring around it free too).</summary>
        public static bool Rect(Map map, int w, int h, out CellRect r) => TestCells.TryFindFreeRect(map, w, h, out r);

        /// <summary>Drops <paramref name="count"/> of <paramref name="def"/> near <paramref name="cell"/>, not forbidden.</summary>
        public static Thing Drop(Map map, ThingDef def, int count, IntVec3 cell)
        {
            var t = ThingMaker.MakeThing(def);
            t.stackCount = count;
            GenPlace.TryPlaceThing(t, cell, map, ThingPlaceMode.Near, out Thing placed);
            placed?.SetForbidden(false, false);
            return placed ?? t;
        }

        /// <summary>Spawns a finished player building (no construction), for tier and save tests.</summary>
        public static Thing Spawn(Map map, ThingDef def, ThingDef stuff, IntVec3 cell, Rot4 rot)
        {
            var t = ThingMaker.MakeThing(def, def.MadeFromStuff ? (stuff ?? GenStuff.DefaultStuffFor(def)) : null);
            t.SetFaction(Faction.OfPlayer);
            return GenSpawn.Spawn(t, cell, map, rot, WipeMode.Vanish);
        }

        /// <summary>Removes every thing of the given defs from a rectangle (clean slate for the next step).</summary>
        public static void Clear(Map map, CellRect r)
        {
            foreach (var c in r)
                foreach (var t in c.GetThingList(map).ToList())
                    if (!(t is Pawn) && !t.Destroyed && t.def.destroyable) t.Destroy(DestroyMode.Vanish);
        }

        /// <summary>Removes all things of <paramref name="def"/> on the map (so "no material on the map" is true).</summary>
        public static void RemoveAll(Map map, ThingDef def)
        {
            foreach (var t in map.listerThings.ThingsOfDef(def).ToList()) t.Destroy(DestroyMode.Vanish);
        }

        /// <summary>The first thing of a def on a cell.</summary>
        public static Thing At(Map map, IntVec3 c, ThingDef def) => c.GetThingList(map).FirstOrDefault(t => t.def == def);

        static readonly FieldInfo wantSwitchOnField = AccessTools.Field(typeof(CompFlickable), "wantSwitchOn");

        /// <summary>
        /// Switches a building's CompFlickable like a colonist who walked over (switch and wish both, so no flick job is left behind).
        /// Returns false when the thing has no off switch.
        /// </summary>
        public static bool Flick(Thing th, bool on)
        {
            var fl = (th as ThingWithComps)?.GetComp<CompFlickable>();
            if (fl == null) return false;
            fl.SwitchIsOn = on;
            wantSwitchOnField?.SetValue(fl, on);
            return true;
        }

        // settings that are put back ---------------------------------------------------------------------------------------
        /// <summary>Remembers values and section switches, restores them with <see cref="Restore"/>.</summary>
        internal sealed class SettingsGuard
        {
            readonly Dictionary<string, float> vals = new Dictionary<string, float>();
            readonly Dictionary<string, bool> secs = new Dictionary<string, bool>();
            public void Set(string key, float v) { if (!vals.ContainsKey(key)) vals[key] = K.Get(key); K.Set(key, v); }
            public void Set(string key, bool v) => Set(key, v ? 1f : 0f);
            public void Section(string id, bool on) { if (!secs.ContainsKey(id)) secs[id] = K.Current.SectionOn(id); K.Current.SetSection(id, on); }
            public void Restore()
            {
                foreach (var kv in vals)
                {
                    K.Reset(kv.Key);                                        // back to "not changed" when it was the default
                    if (Math.Abs(K.Get(kv.Key) - kv.Value) > 1e-5f) K.Set(kv.Key, kv.Value);
                }
                foreach (var kv in secs) K.Current.SetSection(kv.Key, kv.Value);
                Apply();
            }
        }

        /// <summary>Takes the changed settings now (the framework would deliver them on the next frame) and re-applies every area.</summary>
        public static void Apply() => DNDMSync.ApplyNow();

        // menus --------------------------------------------------------------------------------------------------------------
        static readonly FieldInfo optionsField = typeof(FloatMenu).GetField("options", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>The topmost open float menu (the last one opened), or null.</summary>
        public static FloatMenu TopMenu() => Find.WindowStack.Windows.OfType<FloatMenu>().LastOrDefault();

        public static List<FloatMenuOption> Options(FloatMenu m) => m == null ? new List<FloatMenuOption>() : (optionsField?.GetValue(m) as List<FloatMenuOption>) ?? new List<FloatMenuOption>();

        public static void CloseMenus()
        {
            foreach (var w in Find.WindowStack.Windows.OfType<FloatMenu>().ToList()) w.Close(false);
            Find.DesignatorManager.Deselect();
        }

        /// <summary>The Devil's tab entry whose elements include <paramref name="def"/>.</summary>
        public static Designator_DNDMDropdown EntryOf(BuildableDef def)
        {
            var tab = DNDMArchitect.Devils;
            return tab?.AllResolvedDesignators.OfType<Designator_DNDMDropdown>().FirstOrDefault(d => !d.mirror && d.Elements.Any(e => (e as Designator_Place)?.PlacingDef == def));
        }

        /// <summary>Visible entries in the Devil's tab.</summary>
        public static List<Designator> VisibleEntries() => VisibleEntries(DNDMArchitect.Devils);
        /// <summary>Visible designators of one DNDM tab (Devil's or Angel's).</summary>
        public static List<Designator> VisibleEntries(DesignationCategoryDef tab) => tab?.AllResolvedDesignators.Where(d => d.Visible).ToList() ?? new List<Designator>();
    }
}
#endif
