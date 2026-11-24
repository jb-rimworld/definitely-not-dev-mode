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
    /// "Defense": Devil's Turret Mk. I/II/III (own gun + projectile defs, no ammo, no power, no friendly fire),
    /// Devil's Spike Trap Mk. I/II/III (only enemies, self re-arming), Devil's Barricade / Sandbags
    /// (allies behind them are almost never hit, shooting out is unaffected). Every sub-category can be switched off.
    /// </summary>
    public sealed class DefenseModule : DNDMModule
    {
        public static DefenseModule Instance;

        public override string Id => "Defense";
        public override int Order => 60;

        // ---- constants ----
        /// <summary>Vanilla mini-turret bullet damage; Mk. I/II/III = this x tier factor x damageScale.</summary>
        public const float BaseDamage = 12f;
        /// <summary>Vanilla mini-turret burst cooldown (s); divided by tier factor x fireRateScale.</summary>
        public const float BaseCooldown = 4.8f;
        /// <summary>Vanilla spike trap TrapMeleeDamage = damage per spring (the stat worker splits it over 5 stabs).</summary>
        public const float BaseTrapDamage = 100f;
        public const float MinRange = 10f;
        public const float MaxRange = 150f;
        /// <summary>Building_TurretGun draws its selection ring only below this range.</summary>
        public const float VanillaRingCutoff = 90f;
        /// <summary>Up to this range the turret stays ai_combatDangerous, i.e. raiders path around it via the AvoidGrid.
        /// AvoidGrid.PrintAvoidGridAroundTurret walks GenRadial cells up to range + 4 (Log.Error "Not enough squares" from
        /// ~76 tiles on) and does one line-of-sight check per cell on every regeneration, so beyond the longest vanilla
        /// turret range (45.9) the flag is switched off to keep that cost at vanilla level.</summary>
        public const float AvoidGridMaxRange = 46f;

        static readonly string[] Roman = { "I", "II", "III" };

        // ---- settings ----
        public bool turrets = true;
        public bool traps = true;
        public bool cover = true;
        public float[] range = { 45f, 62f, 79f };
        public float[] precision = { 0.5f, 0.8f, 1f };
        public float damageScale = 1f;
        public float fireRateScale = 1f;
        public float minCooldown = 0.25f;
        public float trapDamageScale = 1f;
        public bool trapSingleUse = false;
        public float coverBlock = 0.95f;

        // ---- resolved defs ----
        readonly ThingDef[] turretDefs = new ThingDef[3];
        readonly ThingDef[] gunDefs = new ThingDef[3];
        readonly ThingDef[] bulletDefs = new ThingDef[3];
        readonly ThingDef[] trapDefs = new ThingDef[3];
        ThingDef barricadeDef, sandbagsDef;
        /// <summary>Devil's cover defs (lookup for the cover postfix).</summary>
        public static readonly HashSet<ThingDef> CoverDefs = new HashSet<ThingDef>();
        static FieldInfo damageAmountBaseField;

        public DefenseModule() { Instance = this; }

        /// <summary>Largest radius GenDraw can draw a ring for (precalculated radial pattern), with a little margin.</summary>
        public static float RingMax => Mathf.Min(79f, GenRadial.MaxRadialPatternRadius - 0.5f);

        public static bool TurretsActive => Instance != null && DNDMAreas.Works("Defense/Turrets");
        public static bool TrapsActive => Instance != null && DNDMAreas.Works("Defense/Traps");
        public static bool CoverActive => Instance != null && DNDMAreas.Works("Defense/Cover");

        /// <summary>Families (sub areas): Turrets, Traps, Cover; each hidden from the architect by its own switch.</summary>
        public override string SubAreaOf(Def d)
        {
            if (d == null) return null;
            for (int i = 0; i < 3; i++)
            {
                if (turretDefs[i] == d) return "Turrets";
                if (trapDefs[i] == d) return "Traps";
            }
            if (d == barricadeDef || d == sandbagsDef) return "Cover";
            return null;
        }

        public override bool SubAreaOn(string sub) => sub == "Turrets" ? turrets : sub == "Traps" ? traps : sub == "Cover" ? cover : true;

        /// <summary>Chance that a missed shot of this bullet def gets redirected onto its intended target.</summary>
        public static float PrecisionFor(ThingDef bulletDef)
        {
            if (Instance == null || bulletDef == null) return 0f;
            for (int i = 0; i < 3; i++)
                if (Instance.bulletDefs[i] == bulletDef) return Mathf.Clamp01(Instance.precision[i]);
            return 0f;
        }

        // =====================================================================================


        string SummaryLine(int i)
            => "DNDM_Defense_SummaryLine".Translate(Roman[i], Damage(i + 1).ToString(), Cooldown(i + 1).ToString("0.##"), range[i].ToString("0")).ToString();

        // =====================================================================================
        public override void OnDefsLoaded()
        {
            for (int i = 0; i < 3; i++)
            {
                turretDefs[i] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Defense_TurretMk" + new[] { "I", "II", "III" }[i]);
                gunDefs[i] = turretDefs[i]?.building?.turretGunDef;
                bulletDefs[i] = gunDefs[i]?.Verbs?.FirstOrDefault()?.defaultProjectile;
                trapDefs[i] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Defense_SpikeTrapMk" + new[] { "I", "II", "III" }[i]);
                if (turretDefs[i] == null || gunDefs[i] == null || bulletDefs[i] == null) DNDMLog.Warn("Defense: turret Mk. " + Roman[i] + " defs incomplete.");
                if (trapDefs[i] == null) DNDMLog.Warn("Defense: spike trap Mk. " + Roman[i] + " def missing.");
            }
            barricadeDef = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Defense_Barricade");
            sandbagsDef = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Defense_Sandbags");
            CoverDefs.Clear();
            if (barricadeDef != null) CoverDefs.Add(barricadeDef);
            if (sandbagsDef != null) CoverDefs.Add(sandbagsDef);
            damageAmountBaseField = AccessTools.Field(typeof(ProjectileProperties), "damageAmountBase");
            if (damageAmountBaseField == null) DNDMLog.Warn("Defense: ProjectileProperties.damageAmountBase not found; turret damage stays at XML values.");
        }

        static float SnapRange(float r)
        {
            r = Mathf.Clamp(Mathf.Round(r), MinRange, MaxRange);
            float ring = Mathf.Floor(RingMax);
            // between the drawable ring limit and the vanilla cutoff the base class would log "cannot draw radius ring"
            if (r > ring && r < VanillaRingCutoff) r = (r - ring <= VanillaRingCutoff - r) ? ring : VanillaRingCutoff;
            return r;
        }

        int Damage(int tier) => Mathf.Clamp(Mathf.RoundToInt(BaseDamage * DNDMMod.Settings.Tier(tier) * damageScale), 1, 100000);

        float Cooldown(int tier)
            => Mathf.Clamp(BaseCooldown / Mathf.Max(0.01f, DNDMMod.Settings.Tier(tier) * fireRateScale), Mathf.Max(0.1f, minCooldown), 30f);

        float TrapDamage(int tier) => Mathf.Clamp(BaseTrapDamage * DNDMMod.Settings.Tier(tier) * trapDamageScale, 1f, 1000000f);

        public override void Apply()
        {
            if (turretDefs[0] == null && trapDefs[0] == null) OnDefsLoaded();
            damageScale = Mathf.Clamp(damageScale, 0.1f, 10f);
            fireRateScale = Mathf.Clamp(fireRateScale, 0.1f, 10f);
            minCooldown = Mathf.Clamp(minCooldown, 0.1f, 5f);
            trapDamageScale = Mathf.Clamp(trapDamageScale, 0.1f, 10f);
            coverBlock = Mathf.Clamp(coverBlock, 0.5f, 0.99f);
            for (int i = 0; i < 3; i++)
            {
                range[i] = SnapRange(range[i]);
                precision[i] = Mathf.Clamp01(precision[i]);
            }

            bool hiddenChanged = false;

            // ---- turrets ----
            for (int i = 0; i < 3; i++)
            {
                ThingDef t = turretDefs[i], g = gunDefs[i], b = bulletDefs[i];
                if (t == null || g == null || b == null) continue;
                int tier = i + 1;
                VerbProperties vp = g.Verbs[0];
                vp.range = range[i];
                float cd = Cooldown(tier);
                t.building.turretBurstCooldownTime = cd;
                g.SetStatBaseValue(StatDefOf.RangedWeapon_Cooldown, cd);
                int dmg = Damage(tier);
                if (damageAmountBaseField != null)
                {
                    try { damageAmountBaseField.SetValue(b.projectile, dmg); }
                    catch (Exception e) { DNDMLog.Warn("Defense: could not set bullet damage: " + e.Message); }
                }
                SetDescription(t, "DNDM_Defense_Desc_TurretMk" + tier, range[i].ToString("0"), dmg.ToString(), cd.ToString("0.##"), precision[i].ToStringPercent());
                t.building.ai_combatDangerous = range[i] <= AvoidGridMaxRange;
                hiddenChanged |= HideIf(t, !turrets);
            }

            // ---- spike traps ----
            for (int i = 0; i < 3; i++)
            {
                ThingDef d = trapDefs[i];
                if (d == null) continue;
                float dmg = TrapDamage(i + 1);
                d.SetStatBaseValue(StatDefOf.TrapMeleeDamage, dmg);
                if (d.building != null) d.building.trapDestroyOnSpring = trapSingleUse;
                SetDescription(d, "DNDM_Defense_Desc_SpikeTrapMk" + (i + 1), dmg.ToString("0"),
                    (trapSingleUse ? "DNDM_Defense_TrapModeSingle" : "DNDM_Defense_TrapModeRearm").Translate().ToString());
                hiddenChanged |= HideIf(d, !traps);
            }

            // ---- cover ----
            foreach (ThingDef d in new[] { barricadeDef, sandbagsDef })
            {
                if (d == null) continue;
                SetDescription(d, "DNDM_Defense_Desc_" + d.defName.Substring("DNDM_Defense_".Length), coverBlock.ToStringPercent());
                hiddenChanged |= HideIf(d, !cover);
            }

            if (hiddenChanged)
                DefDatabase<DesignationCategoryDef>.AllDefs.ToList().ForEach(c => c.ResolveReferences());
        }

        /// <summary>Sub-category switch: hides the def from the architect menu (the core already restored the original
        /// designationCategory for an enabled module right before Apply).</summary>
        static bool HideIf(ThingDef d, bool hide)
        {
            if (!hide || d.designationCategory == null) return false;
            d.designationCategory = null;
            return true;
        }

        static readonly FieldInfo descCacheField = AccessTools.Field(typeof(ThingDef), "descriptionDetailedCached");

        static void SetDescription(ThingDef d, string key, params string[] args)
        {
            if (!key.CanTranslate()) return;
            string desc = key.Translate(args.Select(a => (NamedArgument)a).ToArray()).Resolve();
            if (desc == d.description) return;
            d.description = desc;
            descCacheField?.SetValue(d, null); // info card / architect tooltip cache
        }
    }

    /// <summary>Shared friend/foe rules for the Defense module.</summary>
    public static class DefenseUtil
    {
        /// <summary>True for things the owner faction must never hurt: own/allied/neutral faction things, pawns hosted by
        /// the owner (prisoners, guests). Wild animals and hostile factions are not friendly.</summary>
        public static bool IsFriendly(Faction owner, Thing t)
        {
            if (owner == null || t == null) return false;
            if (t is Pawn p && p.HostFaction == owner) return true;
            Faction tf = t.Faction;
            if (tf == null) return false;
            return tf == owner || !tf.HostileTo(owner);
        }
    }
}
