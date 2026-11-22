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

        public static bool TurretsActive => Instance != null && Instance.enabled && Instance.turrets;
        public static bool TrapsActive => Instance != null && Instance.enabled && Instance.traps;
        public static bool CoverActive => Instance != null && Instance.enabled && Instance.cover;

        /// <summary>Chance that a missed shot of this bullet def gets redirected onto its intended target.</summary>
        public static float PrecisionFor(ThingDef bulletDef)
        {
            if (Instance == null || bulletDef == null) return 0f;
            for (int i = 0; i < 3; i++)
                if (Instance.bulletDefs[i] == bulletDef) return Mathf.Clamp01(Instance.precision[i]);
            return 0f;
        }

        // =====================================================================================
        public override void ExposeData()
        {
            Scribe_Values.Look(ref turrets, "Defense_turrets", true);
            Scribe_Values.Look(ref traps, "Defense_traps", true);
            Scribe_Values.Look(ref cover, "Defense_cover", true);
            float[] rDef = { 45f, 62f, 79f };
            float[] pDef = { 0.5f, 0.8f, 1f };
            for (int i = 0; i < 3; i++)
            {
                Scribe_Values.Look(ref range[i], "Defense_range" + (i + 1), rDef[i]);
                Scribe_Values.Look(ref precision[i], "Defense_precision" + (i + 1), pDef[i]);
            }
            Scribe_Values.Look(ref damageScale, "Defense_damageScale", 1f);
            Scribe_Values.Look(ref fireRateScale, "Defense_fireRateScale", 1f);
            Scribe_Values.Look(ref minCooldown, "Defense_minCooldown", 0.25f);
            Scribe_Values.Look(ref trapDamageScale, "Defense_trapDamageScale", 1f);
            Scribe_Values.Look(ref trapSingleUse, "Defense_trapSingleUse", false);
            Scribe_Values.Look(ref coverBlock, "Defense_coverBlock", 0.95f);
        }

        public override void DrawSettings(Listing_Standard l)
        {
            l.Label("DNDM_Defense_Intro".Translate());
            l.GapLine();

            // ---- turrets ----
            Check(l, "DNDM_Defense_Turrets", ref turrets);
            if (turrets)
            {
                for (int i = 0; i < 3; i++)
                {
                    l.Label("DNDM_Defense_Range".Translate(Roman[i]) + ": " + range[i].ToString("0"));
                    range[i] = SnapRange(l.Slider(range[i], MinRange, MaxRange));
                }
                l.Label("DNDM_Defense_RangeNote".Translate(RingMax.ToString("0"), VanillaRingCutoff.ToString("0"), AvoidGridMaxRange.ToString("0")));
                for (int i = 0; i < 3; i++)
                {
                    l.Label("DNDM_Defense_Precision".Translate(Roman[i]) + ": " + precision[i].ToStringPercent());
                    precision[i] = Mathf.Round(l.Slider(precision[i], 0f, 1f) * 20f) / 20f;
                }
                Slider(l, "DNDM_Defense_DamageScale", ref damageScale, 0.1f, 10f, "0.##");
                Slider(l, "DNDM_Defense_FireRateScale", ref fireRateScale, 0.1f, 10f, "0.##");
                Slider(l, "DNDM_Defense_MinCooldown", ref minCooldown, 0.1f, 5f, "0.##");
                l.Label("DNDM_Defense_TurretSummary".Translate(SummaryLine(0), SummaryLine(1), SummaryLine(2)));
                l.Label("DNDM_Defense_CENote".Translate());
            }
            l.GapLine();

            // ---- traps ----
            Check(l, "DNDM_Defense_Traps", ref traps);
            if (traps)
            {
                Slider(l, "DNDM_Defense_TrapDamageScale", ref trapDamageScale, 0.1f, 10f, "0.##");
                Check(l, "DNDM_Defense_TrapSingleUse", ref trapSingleUse);
                l.Label("DNDM_Defense_TrapSummary".Translate(TrapDamage(1).ToString("0"), TrapDamage(2).ToString("0"), TrapDamage(3).ToString("0")));
            }
            l.GapLine();

            // ---- cover ----
            Check(l, "DNDM_Defense_Cover", ref cover);
            if (cover)
            {
                l.Label("DNDM_Defense_CoverBlock".Translate() + ": " + coverBlock.ToStringPercent());
                coverBlock = Mathf.Round(l.Slider(coverBlock, 0.5f, 0.99f) * 100f) / 100f;
                l.Label("DNDM_Defense_CoverNote".Translate());
            }
        }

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
