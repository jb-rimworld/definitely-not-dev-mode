using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's Altar" family for Ideology. Six buildings, each its own family (sub area) and architect entry:
    /// Altar Mk. I-III (certainty aura, convert, certainty 100 %), Lectern Mk. I-III (ritual quality bonus, best outcome at
    /// Mk. III, ritual and role cooldowns), Scriptorium (development points, reform cost, fluid, unlimited reform changes),
    /// Reliquary (relic delivered), Overseer Post Mk. I-III (slave suppression 100 % in range), Hourglass Mk. I-III
    /// (biosculpter cycles and neural superchargers done at once in range).
    /// Exists only with the Ideology DLC (<see cref="Available"/>); its defs live in Areas/Ideology (LoadFolders condition).
    /// No settings UI here (shared kit next wave): plain fields + Scribe lines.
    /// </summary>
    public sealed class IdeologyModule : DNDMModule
    {
        public static IdeologyModule Instance;
        public enum Fam { Altar = 0, Lectern = 1, Scriptorium = 2, Reliquary = 3, Overseer = 4, Hourglass = 5 }
        public static readonly string[] FamName = { "Altar", "Lectern", "Scriptorium", "Reliquary", "Overseer", "Hourglass" };
        static readonly bool[] Tiered = { true, true, false, false, true, true };

        public override string Id => "Ideology";
        public override int Order => 960;
        public override bool Available => ModsConfig.IdeologyActive;
        public override int ArchitectSection => 23;  // merge step: own block in the Devil's tab (Genes 11, Console 12, Gravship 21, Anomaly 22, Ideology 23, Royalty 24, other mods 30)

        // ---------------- settings (field, Scribe key "Ideology_<field>") ----------------
        /// <summary>Family switches (sub areas), index = <see cref="Fam"/>.</summary>
        public bool[] on = { true, true, true, true, true, true };
        /// <summary>Radius per tier for Altar, Overseer Post and Hourglass (cells, 0 = whole map).</summary>
        public float[] radius = { 9.9f, 19.9f, 0f };
        /// <summary>Altar aura: certainty gained per day per tier (0..1).</summary>
        public float[] certaintyPerDay = { 0.25f, 0.5f, 0.99f };
        /// <summary>Lectern: ritual quality bonus per tier (0..1, added before the ritual's own cap).</summary>
        public float[] ritualBonus = { 0.25f, 0.5f, 0.99f };
        /// <summary>Lectern Mk. III also picks the best possible outcome instead of rolling.</summary>
        public bool bestOutcomeAtMkIII = true;
        /// <summary>Scriptorium standing: a reform may change structure, memes and styles at once.</summary>
        public bool reformNoLimit = true;
        /// <summary>Patches keep working while the area is switched off as long as a building stands ("standing buildings keep working").</summary>
        public bool standingKeepWorking = true;

        readonly ThingDef[][] defs = new ThingDef[6][];

        public IdeologyModule() { Instance = this; }

        public static string DefNameOf(Fam f, int tier) => Tiered[(int)f] ? "DNDM_Ideology_" + FamName[(int)f] + "_Mk" + FaithUtil.Roman[tier - 1] : "DNDM_Ideology_" + FamName[(int)f];
        public ThingDef[] Defs(Fam f) => defs[(int)f];

        /// <summary>Effect gate for patches and comps: the family is on, or standing buildings keep working.</summary>
        public static bool Live(Fam f)
        {
            var m = Instance;
            if (m == null || !m.Available) return false;
            return DNDMAreas.On("Ideology/" + FamName[(int)f]) || m.standingKeepWorking;
        }

        public float Radius(int tier) => FaithUtil.Radius(radius, tier);

        /// <summary>Highest Lectern tier standing on the map (0 = none).</summary>
        public static int LecternTier(Map map)
        {
            var m = Instance; if (m == null || map == null) return 0;
            int best = 0;
            foreach (var b in FaithUtil.Standing(map, m.defs[(int)Fam.Lectern])) best = Math.Max(best, FaithUtil.TierOf(b));
            return best;
        }

        public static bool ScriptoriumStands()
        {
            var m = Instance; return m != null && FaithUtil.AnyOnHomeMaps(m.defs[(int)Fam.Scriptorium]);
        }

        // ---------------- save ----------------
        public override void ExposeData()
        {
            for (int i = 0; i < on.Length; i++) Scribe_Values.Look(ref on[i], "Ideology_on_" + FamName[i], true);
            float[] r0 = { 9.9f, 19.9f, 0f }, c0 = { 0.25f, 0.5f, 0.99f };
            for (int t = 0; t < 3; t++)
            {
                Scribe_Values.Look(ref radius[t], "Ideology_radius_Mk" + FaithUtil.Roman[t], r0[t]);
                Scribe_Values.Look(ref certaintyPerDay[t], "Ideology_certaintyPerDay_Mk" + FaithUtil.Roman[t], c0[t]);
                Scribe_Values.Look(ref ritualBonus[t], "Ideology_ritualBonus_Mk" + FaithUtil.Roman[t], c0[t]);
            }
            Scribe_Values.Look(ref bestOutcomeAtMkIII, "Ideology_bestOutcomeAtMkIII", true);
            Scribe_Values.Look(ref reformNoLimit, "Ideology_reformNoLimit", true);
            Scribe_Values.Look(ref standingKeepWorking, "Ideology_standingKeepWorking", true);
        }

        // ---------------- defs ----------------
        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int f = 0; f < 6; f++)
            {
                int n = Tiered[f] ? 3 : 1;
                defs[f] = new ThingDef[n];
                for (int t = 1; t <= n; t++)
                {
                    string dn = DefNameOf((Fam)f, t);
                    var d = DefDatabase<ThingDef>.GetNamedSilentFail(dn);
                    if (d == null) DNDMLog.Warn("Ideology: def " + dn + " not found (Areas/Ideology not loaded?).");
                    defs[f][t - 1] = d;
                }
            }
        }

        public override void Apply()
        {
            Instance = this;
            if (defs[0] == null) OnDefsLoaded();
            for (int t = 0; t < 3; t++)
            {
                radius[t] = Mathf.Clamp(radius[t], 0f, 200f);
                certaintyPerDay[t] = Mathf.Clamp01(certaintyPerDay[t]);
                ritualBonus[t] = Mathf.Clamp01(ritualBonus[t]);
            }
            for (int t = 1; t <= 3; t++)
            {
                string r = FaithUtil.RadiusText(Radius(t));
                Text(Fam.Altar, t, "DNDM_Ideology_Desc_Altar".Translate(FaithUtil.Pct(certaintyPerDay[t - 1]), r).Resolve());
                string best = t == 3 && bestOutcomeAtMkIII ? "\n\n" + "DNDM_Ideology_Desc_LecternBest".Translate().Resolve() : "";
                Text(Fam.Lectern, t, "DNDM_Ideology_Desc_Lectern".Translate(FaithUtil.Pct(ritualBonus[t - 1])).Resolve() + best);
                Text(Fam.Overseer, t, "DNDM_Ideology_Desc_Overseer".Translate(r).Resolve());
                Text(Fam.Hourglass, t, "DNDM_Ideology_Desc_Hourglass".Translate(r).Resolve());
                SetRing(Fam.Altar, t); SetRing(Fam.Overseer, t); SetRing(Fam.Hourglass, t);
            }
            Text(Fam.Scriptorium, 0, "DNDM_Ideology_Desc_Scriptorium".Translate().Resolve()
                + (reformNoLimit ? "\n\n" + "DNDM_Ideology_Desc_ScriptoriumNoLimit".Translate().Resolve() : ""));
            Text(Fam.Reliquary, 0, "DNDM_Ideology_Desc_Reliquary".Translate().Resolve());
        }

        void Text(Fam f, int tier, string desc)
        {
            var arr = defs[(int)f]; if (arr == null) return;
            var d = arr[Mathf.Clamp(tier, 1, arr.Length) - 1];
            FaithUtil.SetText(d, "DNDM_Ideology_Label_" + FamName[(int)f], Tiered[(int)f] ? tier : 0, desc);
        }

        void SetRing(Fam f, int tier)
        {
            var d = defs[(int)f]?[tier - 1]; if (d == null) return;
            float r = Radius(tier);
            d.specialDisplayRadius = r > 0f && r < GenRadial.MaxRadialPatternRadius ? r : 0f;
        }

        // Areas: read by DNDMAreas / PlaceWorker_DNDMGate.
        public override string SubAreaOf(Def d)
        {
            if (d is ThingDef td)
                for (int f = 0; f < 6; f++)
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
