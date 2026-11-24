using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's Notary" family for Royalty. Four buildings, each its own family (sub area) and architect entry:
    /// Notary (honor, any title, permit cooldowns; waives royal apparel and food demands while it stands), Psylink Font
    /// Mk. I-III (+1 psylink level for a chosen pawn; aura cools neural heat and refills psyfocus), Majordomo Mk. I-III
    /// (throne room and bedroom requirements count as met for rooms in range), Anima Stone (meditation focus of every type
    /// that fills psyfocus to 100 %, grows anima grass at once).
    /// Exists only with the Royalty DLC (<see cref="Available"/>); its defs live in Areas/Royalty (LoadFolders condition).
    /// </summary>
    public sealed class RoyaltyModule : DNDMModule
    {
        public static RoyaltyModule Instance;
        public enum Fam { Notary = 0, Font = 1, Majordomo = 2, AnimaStone = 3 }
        public static readonly string[] FamName = { "Notary", "Font", "Majordomo", "AnimaStone" };
        static readonly bool[] Tiered = { false, true, true, false };

        public override string Id => "Royalty";
        public override int Order => 970;
        public override bool Available => ModsConfig.RoyaltyActive;
        public override int ArchitectSection => 24;  // merge step: own block in the Devil's tab (Genes 11, Console 12, Gravship 21, Anomaly 22, Ideology 23, Royalty 24, other mods 30)

        // ---------------- settings (Scribe key "Royalty_<field>") ----------------
        public bool[] on = { true, true, true, true };
        /// <summary>Radius per tier for Psylink Font and Majordomo (cells, 0 = whole map).</summary>
        public float[] radius = { 9.9f, 19.9f, 0f };
        /// <summary>Psylink Font aura per in-game hour and tier: share of max neural heat removed and psyfocus added (0..1).</summary>
        public float[] fontPerHour = { 0.25f, 0.5f, 0.99f };
        /// <summary>Notary "set title" also hands out the title's rewards (vanilla bestowing behaviour).</summary>
        public bool titleGrantsRewards = true;
        /// <summary>While a Notary stands on a home map, royal apparel and food demands never upset anyone.</summary>
        public bool waiveApparelFood = true;
        /// <summary>Honor amounts of the three Notary buttons.</summary>
        public int[] honorSteps = { 1, 10, 100 };
        public bool standingKeepWorking = true;

        readonly ThingDef[][] defs = new ThingDef[4][];

        public RoyaltyModule() { Instance = this; }

        public static string DefNameOf(Fam f, int tier) => Tiered[(int)f] ? "DNDM_Royalty_" + FamName[(int)f] + "_Mk" + FaithUtil.Roman[tier - 1] : "DNDM_Royalty_" + FamName[(int)f];
        public ThingDef[] Defs(Fam f) => defs[(int)f];
        public float Radius(int tier) => FaithUtil.Radius(radius, tier);

        public static bool Live(Fam f)
        {
            var m = Instance;
            if (m == null || !m.Available) return false;
            return DNDMAreas.On("Royalty/" + FamName[(int)f]) || m.standingKeepWorking;
        }

        public static bool NotaryStands()
        {
            var m = Instance; return m != null && FaithUtil.AnyOnHomeMaps(m.defs[(int)Fam.Notary]);
        }

        // ---------------- Majordomo: rooms in range (cached for 250 ticks per room) ----------------
        static readonly Dictionary<Room, (int tick, bool covered)> roomCache = new Dictionary<Room, (int, bool)>();

        public static bool RoomCovered(Room room)
        {
            var m = Instance;
            if (m == null || room == null) return false;
            Map map = room.Map; if (map == null) return false;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (roomCache.TryGetValue(room, out var e) && now - e.tick < 250 && now >= e.tick) return e.covered;
            if (roomCache.Count > 4000) roomCache.Clear();
            bool cov = false;
            foreach (var b in FaithUtil.Standing(map, m.defs[(int)Fam.Majordomo]))
            {
                float r = m.Radius(FaithUtil.TierOf(b));
                if (r <= 0f || b.GetRoom() == room) { cov = true; break; }
                if (room.TouchesMapEdge) continue; // outdoors: never walk every cell of the map
                foreach (var c in room.Cells) if (c.InHorDistOf(b.Position, r)) { cov = true; break; }
                if (cov) break;
            }
            roomCache[room] = (now, cov);
            return cov;
        }

        // ---------------- save ----------------
        public override void ExposeData()
        {
            for (int i = 0; i < on.Length; i++) Scribe_Values.Look(ref on[i], "Royalty_on_" + FamName[i], true);
            float[] r0 = { 9.9f, 19.9f, 0f }, f0 = { 0.25f, 0.5f, 0.99f };
            int[] h0 = { 1, 10, 100 };
            for (int t = 0; t < 3; t++)
            {
                Scribe_Values.Look(ref radius[t], "Royalty_radius_Mk" + FaithUtil.Roman[t], r0[t]);
                Scribe_Values.Look(ref fontPerHour[t], "Royalty_fontPerHour_Mk" + FaithUtil.Roman[t], f0[t]);
                Scribe_Values.Look(ref honorSteps[t], "Royalty_honorStep" + (t + 1), h0[t]);
            }
            Scribe_Values.Look(ref titleGrantsRewards, "Royalty_titleGrantsRewards", true);
            Scribe_Values.Look(ref waiveApparelFood, "Royalty_waiveApparelFood", true);
            Scribe_Values.Look(ref standingKeepWorking, "Royalty_standingKeepWorking", true);
        }

        // ---------------- defs ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int f = 0; f < 4; f++)
            {
                int n = Tiered[f] ? 3 : 1;
                defs[f] = new ThingDef[n];
                for (int t = 1; t <= n; t++)
                {
                    string dn = DefNameOf((Fam)f, t);
                    var d = DefDatabase<ThingDef>.GetNamedSilentFail(dn);
                    if (d == null) DNDMLog.Warn("Royalty: def " + dn + " not found (Areas/Royalty not loaded?).");
                    defs[f][t - 1] = d;
                }
            }
            // Anima Stone: a meditation focus of every type there is (Natural, Dignified, Artistic, ... Void with Anomaly, modded ones too).
            var stone = defs[(int)Fam.AnimaStone][0];
            var props = stone?.GetCompProperties<CompProperties_MeditationFocus>();
            if (props != null)
                foreach (var fd in DefDatabase<MeditationFocusDef>.AllDefsListForReading)
                    if (!props.focusTypes.Contains(fd)) props.focusTypes.Add(fd);
        }

        public override void Apply()
        {
            Instance = this;
            if (defs[0] == null) OnDefsLoaded();
            for (int t = 0; t < 3; t++)
            {
                radius[t] = Mathf.Clamp(radius[t], 0f, 200f);
                fontPerHour[t] = Mathf.Clamp01(fontPerHour[t]);
                honorSteps[t] = Mathf.Clamp(honorSteps[t], 1, 10000);
            }
            roomCache.Clear();
            for (int t = 1; t <= 3; t++)
            {
                string r = FaithUtil.RadiusText(Radius(t));
                Text(Fam.Font, t, "DNDM_Royalty_Desc_Font".Translate(FaithUtil.Pct(fontPerHour[t - 1]), r).Resolve());
                Text(Fam.Majordomo, t, "DNDM_Royalty_Desc_Majordomo".Translate(r).Resolve());
                SetRing(Fam.Font, t); SetRing(Fam.Majordomo, t);
            }
            Text(Fam.Notary, 0, "DNDM_Royalty_Desc_Notary".Translate(honorSteps[0], honorSteps[1], honorSteps[2]).Resolve()
                + (waiveApparelFood ? "\n\n" + "DNDM_Royalty_Desc_NotaryWaive".Translate().Resolve() : ""));
            Text(Fam.AnimaStone, 0, "DNDM_Royalty_Desc_AnimaStone".Translate().Resolve());
        }

        void Text(Fam f, int tier, string desc)
        {
            var arr = defs[(int)f]; if (arr == null) return;
            var d = arr[Mathf.Clamp(tier, 1, arr.Length) - 1];
            FaithUtil.SetText(d, "DNDM_Royalty_Label_" + FamName[(int)f], Tiered[(int)f] ? tier : 0, desc);
        }

        void SetRing(Fam f, int tier)
        {
            var d = defs[(int)f]?[tier - 1]; if (d == null) return;
            float r = Radius(tier);
            d.specialDisplayRadius = r > 0f && r < GenRadial.MaxRadialPatternRadius ? r : 0f;
        }

        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
                for (int f = 0; f < 4; f++)
                    if (defs[f] != null) foreach (var x in defs[f]) if (ReferenceEquals(x, td)) return FamName[f];
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(FamName, sub);
            return i < 0 || on[i];
        }
    }
}
