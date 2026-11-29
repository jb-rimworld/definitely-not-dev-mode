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
    /// Angel's home (2.1): five families that work against your own colony.
    /// Feather Floor (slows only your people), Righteous Turret (shoots only your people, by default with stun and bruises),
    /// Mercy Beacon (heals hostile pawns), Tithe Box (a share of the silver vanishes every midnight), Vanity Mirror (beauty counts backwards).
    /// Numbers come from the settings (tools/settings/parts/angelhome.py); <see cref="Apply"/> writes them into the defs and descriptions.
    /// Nothing ticks per building except the three rare-tick comps (Mercy, Tithe, Vanity); nothing is saved as a class of this mod.
    /// </summary>
    public sealed class AngelHomeModule : DNDMAngelModule
    {
        public static AngelHomeModule Instance;
        public AngelHomeModule() { Instance = this; }
        public override string Id => "AngelHome";
        public override int Order => 2050;

        public const int FeatherFloor = 0, Turret = 1, Mercy = 2, Tithe = 3, Vanity = 4;
        /// <summary>Family names as they appear in defNames and in "AngelHome/&lt;family&gt;" area ids.</summary>
        public static readonly string[] Fam = { "FeatherFloor", "Turret", "Mercy", "Tithe", "Vanity" };
        static readonly string[] Roman = { "I", "II", "III" };

        // ---------------------------------------------------------------- settings (bound in tools/settings/parts/angelhome.py)
        /// <summary>Family switches: shown in the architect menu (what stands keeps working).</summary>
        public bool[] on = { true, true, true, true, true };

        // Feather floor: speed of your colonists on it (1 = normal)
        public float[] featherSpeed = { 0.6f, 0.4f, 0.2f };
        public bool featherAnimals = true;

        // Righteous turret
        public float[] turretRange = { 20f, 26f, 32f };
        public float[] turretCooldown = { 2.0f, 1.6f, 1.2f };
        public float[] turretBruise = { 2f, 4f, 8f };
        public float[] turretReal = { 10f, 20f, 40f };
        public bool turretRealBullets = false;
        public bool turretAnimals = true;
        public bool turretDowned = false;

        // Mercy beacon
        public float[] mercyHeal = { 10f, 30f, 100f };
        public float[] mercyRadius = { 10f, 16f, 24f };
        public bool mercyRevive = true;

        // Tithe box
        public float[] tithePercent = { 0.05f, 0.15f, 0.40f };
        public float titheKeep = 0.10f;
        public bool titheGold = false;

        // Vanity mirror
        public float[] vanityRadius = { 6f, 10f, 16f };

        // ---------------------------------------------------------------- resolved defs
        readonly ThingDef[,] things = new ThingDef[5, 3];   // [family, tier-1]; the feather floor row stays empty (terrain)
        readonly TerrainDef[] floors = new TerrainDef[3];
        readonly ThingDef[] guns = new ThingDef[3];
        readonly ThingDef[] bullets = new ThingDef[3];
        static FieldInfo damageAmountBaseField;

        public ThingDef GetDef(int fam, int tier) => things[fam, Mathf.Clamp(tier, 1, 3) - 1];
        public TerrainDef GetFloor(int tier) => floors[Mathf.Clamp(tier, 1, 3) - 1];
        public static string DefName(string fam, int tier) => "DNDM_AngelHome_" + fam + "_Mk" + Roman[Mathf.Clamp(tier, 1, 3) - 1];

        public static float At(float[] a, int tier) => a[Mathf.Clamp(tier, 1, 3) - 1];

        /// <summary>Tier (1..3) of a def of this area, 0 when it has none.</summary>
        public static int TierOf(Def d)
        {
            int t = d?.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
            return t < 1 ? 0 : (t > 3 ? 3 : t);
        }

        public override string SubAreaOf(Def d)
        {
            string n = d?.defName;
            if (n == null || !n.StartsWith("DNDM_AngelHome_", StringComparison.Ordinal)) return null;
            for (int i = 0; i < Fam.Length; i++)
                if (n.StartsWith("DNDM_AngelHome_" + Fam[i] + "_Mk", StringComparison.Ordinal)) return Fam[i];
            return null;
        }

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(Fam, sub);
            return i < 0 || on[i];
        }

        /// <summary>The family works right now (section on, or off while "switched-off areas also stop" is off).</summary>
        public static bool FamWorks(int fam) => DNDMAreas.Works("AngelHome/" + Fam[fam]);

        // ---------------------------------------------------------------- defs
        public override void OnDefsLoaded()
        {
            for (int t = 1; t <= 3; t++)
            {
                for (int f = 0; f < Fam.Length; f++)
                {
                    if (f == FeatherFloor) continue;
                    things[f, t - 1] = DefDatabase<ThingDef>.GetNamedSilentFail(DefName(Fam[f], t));
                    if (things[f, t - 1] == null) DNDMLog.Warn("AngelHome: def " + DefName(Fam[f], t) + " not found.");
                }
                floors[t - 1] = DefDatabase<TerrainDef>.GetNamedSilentFail(DefName(Fam[FeatherFloor], t));
                if (floors[t - 1] == null) DNDMLog.Warn("AngelHome: terrain " + DefName(Fam[FeatherFloor], t) + " not found.");
                guns[t - 1] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_AngelHome_TurretGun_Mk" + Roman[t - 1]);
                bullets[t - 1] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_AngelHome_TurretBullet_Mk" + Roman[t - 1]);
            }
            damageAmountBaseField = AccessTools.Field(typeof(ProjectileProperties), "damageAmountBase");
            if (damageAmountBaseField == null) DNDMLog.Warn("AngelHome: ProjectileProperties.damageAmountBase not found; real turret bullets keep the XML damage.");
            AngelHomeFloor.Rebuild(floors);
            Clamp();
        }

        void Clamp()
        {
            for (int i = 0; i < 3; i++)
            {
                featherSpeed[i] = Mathf.Clamp(featherSpeed[i], 0.05f, 1f);
                turretRange[i] = Mathf.Clamp(Mathf.Round(turretRange[i]), 5f, 60f);
                turretCooldown[i] = Mathf.Clamp(turretCooldown[i], 0.25f, 30f);
                turretBruise[i] = Mathf.Clamp(Mathf.Round(turretBruise[i]), 1f, 50f);
                turretReal[i] = Mathf.Clamp(Mathf.Round(turretReal[i]), 1f, 500f);
                mercyHeal[i] = Mathf.Clamp(mercyHeal[i], 1f, 5000f);
                mercyRadius[i] = Mathf.Clamp(mercyRadius[i], 2f, 40f);
                tithePercent[i] = Mathf.Clamp(tithePercent[i], 0f, 0.9f);
                vanityRadius[i] = Mathf.Clamp(vanityRadius[i], 2f, 40f);
            }
            titheKeep = Mathf.Clamp(titheKeep, 0f, 0.9f);
        }

        public override void Apply()
        {
            if (things[Turret, 0] == null && floors[0] == null) OnDefsLoaded();
            Clamp();
            for (int t = 1; t <= 3; t++)
            {
                int i = t - 1;
                // turret: range, burst cooldown, bullet damage (the corrective mode reads the bruise numbers live)
                ThingDef gun = guns[i], bullet = bullets[i], turret = things[Turret, i];
                if (gun?.Verbs != null && gun.Verbs.Count > 0) gun.Verbs[0].range = turretRange[i];
                if (turret?.building != null) { turret.building.turretBurstCooldownTime = turretCooldown[i]; turret.specialDisplayRadius = turretRange[i]; }
                gun?.SetStatBaseValue(StatDefOf.RangedWeapon_Cooldown, turretCooldown[i]);
                if (bullet?.projectile != null && damageAmountBaseField != null)
                {
                    try { damageAmountBaseField.SetValue(bullet.projectile, Mathf.RoundToInt(turretReal[i])); }
                    catch (Exception e) { DNDMLog.Warn("AngelHome: could not set bullet damage: " + e.Message); }
                }
                // rings when placing and selecting
                if (things[Mercy, i] != null) things[Mercy, i].specialDisplayRadius = mercyRadius[i];
                if (things[Vanity, i] != null) things[Vanity, i].specialDisplayRadius = vanityRadius[i];
                UpdateTexts(t);
            }
        }

        // ---------------------------------------------------------------- live texts
        static string Pct(float v) => DNDMText.Dec(v * 100f, "0.#") + " %";
        static string N(float v, string f = "0.#") => DNDMText.Dec(v, f);

        /// <summary>A Keyed text with {0}, {1} ... filled by plain replacement (the engine's own formatting would capitalise after the colon of "Kolonist:innen").</summary>
        public static string Fmt(string key, params string[] args)
        {
            if (!key.CanTranslate()) return key;
            string s = key.Translate().RawText;
            for (int i = 0; i < args.Length; i++) s = s.Replace("{" + i + "}", args[i]);
            return s;
        }

        static string Who(string plain, string withAnimals, bool animals) => Fmt(animals ? withAnimals : plain);

        void UpdateTexts(int t)
        {
            int i = t - 1;
            string d;
            d = Text("FeatherFloor", t, Pct(featherSpeed[i]), Who("DNDM_AngelHome_Who_Colonists", "DNDM_AngelHome_Who_ColonistsAnimals", featherAnimals));
            if (floors[i] != null) SetDesc(floors[i], d);
            string dmg = turretRealBullets
                ? Fmt("DNDM_AngelHome_Dmg_Real", N(turretReal[i], "0"))
                : Fmt("DNDM_AngelHome_Dmg_Corrective", N(turretBruise[i], "0"));
            d = Text("Turret", t, N(turretRange[i], "0"), dmg, N(turretCooldown[i], "0.##"),
                Who("DNDM_AngelHome_Who_Colonists", "DNDM_AngelHome_Who_ColonistsAnimals", turretAnimals));
            SetDesc(things[Turret, i], d);
            d = Text("Mercy", t, N(mercyHeal[i], "0.#"), N(mercyRadius[i], "0.#"), mercyRevive ? Fmt("DNDM_AngelHome_Revive_On") : "");
            SetDesc(things[Mercy, i], d);
            d = Text("Tithe", t, Pct(tithePercent[i]), Fmt(titheGold ? "DNDM_AngelHome_Silver_Gold" : "DNDM_AngelHome_Silver_Only"), Pct(titheKeep));
            SetDesc(things[Tithe, i], d);
            d = Text("Vanity", t, N(vanityRadius[i], "0.#"));
            SetDesc(things[Vanity, i], d);
        }

        static string Text(string fam, int tier, params string[] args)
        {
            string key = "DNDM_AngelHome_Desc_" + fam + tier;
            if (!key.CanTranslate()) return null;
            return Fmt(key, args);
        }

        static readonly FieldInfo thingDescCache = AccessTools.Field(typeof(ThingDef), "descriptionDetailedCached");

        static void SetDesc(BuildableDef def, string desc)
        {
            if (def == null || desc == null || desc == def.description) return;
            def.description = desc;
            if (def is ThingDef td) thingDescCache?.SetValue(td, null);   // info card / architect tooltip cache
            def.ClearCachedData();
        }
    }
}
