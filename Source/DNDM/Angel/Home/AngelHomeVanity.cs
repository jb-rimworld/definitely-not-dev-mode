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
    /// Angel's Vanity Mirror: the beauty of every cell in range counts backwards (x -1). One postfix on BeautyUtility.CellBeauty, which is
    /// what a pawn's surroundings (Need_Beauty) and every room's beauty (and so its impressiveness) are made of.
    /// </summary>
    public class CompProperties_DNDMVanity : CompProperties
    {
        public CompProperties_DNDMVanity() { compClass = typeof(CompDNDMVanity); }
    }

    public static class AngelHomeVanity
    {
        public sealed class Mirror { public Thing thing; public int tier; public bool active; }

        static readonly List<Mirror> all = new List<Mirror>();
        static volatile Mirror[] snapshot = new Mirror[0];

        public static bool Any => snapshot.Length > 0;

        // mirrors of a game that was left are never despawned: forget them when the next game starts (or the maps are dropped)
        static AngelHomeVanity() { DNDMAngel.GameReset += Clear; }

        /// <summary>Forgets every mirror (a new game or a load; tests).</summary>
        public static void Clear()
        {
            all.Clear();
            snapshot = new Mirror[0];
        }

        static bool Live(Thing t) => t != null && !t.Destroyed && t.Spawned && t.Map != null && Find.Maps.Contains(t.Map);

        /// <summary>One line per mirror (tests, diagnosis).</summary>
        public static string Describe() => string.Join("; ", snapshot.Select(m => m.thing + " tier " + m.tier + " active " + m.active + " works " + DNDMAreas.DefWorks(m.thing.def) + " spawned " + m.thing.Spawned));

        internal static Mirror Add(Thing t)
        {
            var m = new Mirror { thing = t, tier = Mathf.Max(1, AngelHomeModule.TierOf(t.def)), active = true };
            all.RemoveAll(x => x.thing == t || !Live(x.thing));   // nothing of an earlier game or a removed map piles up
            all.Add(m);
            snapshot = all.ToArray();
            return m;
        }

        internal static void Remove(Mirror m)
        {
            if (m == null) return;
            all.Remove(m);
            snapshot = all.ToArray();
        }

        /// <summary>True when an active mirror on this map reaches the cell.</summary>
        public static bool Covers(Map map, IntVec3 c)
        {
            var list = snapshot;
            var mod = AngelHomeModule.Instance;
            if (list.Length == 0 || mod == null) return false;
            for (int i = 0; i < list.Length; i++)
            {
                Mirror m = list[i];
                if (!m.active || m.thing.Destroyed || !m.thing.Spawned || m.thing.Map != map) continue;
                float r = AngelHomeModule.At(mod.vanityRadius, m.tier);
                if ((c - m.thing.Position).LengthHorizontalSquared <= r * r) return true;
            }
            return false;
        }

        /// <summary>Rooms near a mirror recompute their stats (beauty, impressiveness) after it appears, vanishes or switches.</summary>
        public static void DirtyRooms(Thing mirror, float radius)
        {
            Map map = mirror.MapHeld;
            if (map == null) return;
            var seen = new HashSet<Room>();
            foreach (IntVec3 c in GenRadial.RadialCellsAround(mirror.Position, Mathf.Min(radius, GenRadial.MaxRadialPatternRadius - 1f), true))
            {
                if (!c.InBounds(map)) continue;
                Room r = c.GetRoom(map);
                if (r != null && seen.Add(r)) r.Notify_ContainedThingSpawnedOrDespawned(mirror);
            }
        }
    }

    /// <summary>
    /// Base of comps whose effect does not live in their own tick (the Vanity Mirror works through a patch on the beauty): they must keep ticking
    /// while their area is switched off, to notice it. DNDM's tick gate (Patch_DNDMAreaTickGate) only skips comps that derive straight from ThingComp.
    /// </summary>
    public abstract class CompDNDMLiveEffect : ThingComp { }

    public class CompDNDMVanity : CompDNDMLiveEffect
    {
        [JBFramework.KitTransient("registry entry of the mirror, made again in PostSpawnSetup after a load")]
        AngelHomeVanity.Mirror entry;

        int Tier => Mathf.Max(1, AngelHomeModule.TierOf(parent.def));
        float Radius => AngelHomeModule.At(AngelHomeModule.Instance.vanityRadius, Tier);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            entry = AngelHomeVanity.Add(parent);
            entry.active = Active;
            if (!respawningAfterLoad && AngelHomeModule.Instance != null) AngelHomeVanity.DirtyRooms(parent, Radius);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            if (entry != null) entry.active = false;
            AngelHomeVanity.Remove(entry);
            entry = null;
            if (AngelHomeModule.Instance != null && map != null)
            {
                // the parent is already off the map: dirty the rooms around its old cell through a neighbour cell lookup
                var seen = new HashSet<Room>();
                foreach (IntVec3 c in GenRadial.RadialCellsAround(parent.Position, Mathf.Min(Radius, GenRadial.MaxRadialPatternRadius - 1f), true))
                    if (c.InBounds(map)) { Room r = c.GetRoom(map); if (r != null && seen.Add(r)) r.Notify_ContainedThingSpawnedOrDespawned(parent); }
            }
        }

        /// <summary>The mirror inverts beauty right now: area works and the off switch is on.</summary>
        bool Active => AngelHomeModule.Instance != null && DNDMAreas.DefWorks(parent.def) && !DNDMAngel.FlickedOff(parent);

        public override void CompTickRare()
        {
            base.CompTickRare();
            Follow();
        }

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            if (DNDMAngel.IsFlickSignal(signal)) Follow();   // at once, not at the next rare tick
        }

        /// <summary>Takes the mirror's state over into its registry entry; rooms in range recompute their beauty when it changed.</summary>
        void Follow()
        {
            if (entry == null || !parent.Spawned) return;
            bool now = Active;
            if (now == entry.active) return;
            entry.active = now;
            AngelHomeVanity.DirtyRooms(parent, Radius);
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (AngelHomeModule.Instance != null) GenDraw.DrawRadiusRing(parent.Position, Radius);
        }

        public override string CompInspectStringExtra()
        {
            if (AngelHomeModule.Instance == null) return null;
            string s = AngelHomeModule.Fmt("DNDM_AngelHome_Inspect_Vanity", DNDMText.Dec(Radius, "0.#"));
            return s + DNDMAngel.OffSuffix(parent);
        }
    }

    [HarmonyPatch(typeof(BeautyUtility), nameof(BeautyUtility.CellBeauty))]
    static class Patch_AngelHomeVanityBeauty
    {
        static void Postfix(IntVec3 c, Map map, ref float __result)
        {
            if (!AngelHomeVanity.Any || __result == 0f) return;
            if (AngelHomeVanity.Covers(map, c)) __result = -__result;
        }
    }
}
