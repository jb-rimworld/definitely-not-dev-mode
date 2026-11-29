using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The Devil's Armory (2.2): a 3x1 workbench Mk. I-III that turns one item of anything into absurd weapons and apparel.
    /// 9 weapon families (5 guns, 4 melee) and 6 apparel families, each in Mk. I-III, plain vanilla classes (ThingWithComps, Apparel):
    /// no quality, no art, never traded or generated for NPCs, worth 0 (zero wealth).
    ///
    /// Numbers: the XML holds the "balanced" set (Exaggeration 0, vanilla top tier); <see cref="Apply"/> blends in the Devil's
    /// numbers by the Exaggeration setting, only with stats vanilla already honours (RangedWeapon_*, MeleeWeapon_*, armour ratings,
    /// IncomingDamageFactor and the other equipped offsets, shield energy). Everything goes through the reversible def edits of the
    /// framework (group "armory"), so Apply can run again and again and switching the area off puts the XML numbers back.
    /// Guns fire <see cref="Projectile_DNDMArmoryBullet"/> / <see cref="Projectile_DNDMArmoryRocket"/> (never miss, no friendly fire).
    /// </summary>
    public sealed class ArmoryModule : DNDMModule, IDNDMRestorable
    {
        public static ArmoryModule Instance;
        public ArmoryModule() { Instance = this; }
        public override string Id => "Armory";
        public override int Order => 92;
        /// <summary>Next to the Creator in the Devil's tab (Creator = 8, uiOrder 2700; the Armory 2710).</summary>
        public override int ArchitectSection => 8;

        public const string Group = "armory";
        public static readonly string[] RangedFam = { "Pistol", "Rifle", "Sniper", "Minigun", "Launcher" };
        public static readonly string[] MeleeFam = { "Blade", "Hammer", "Spear", "Dagger" };
        public static readonly string[] ApparelFam = { "Shirt", "Duster", "Vest", "MarineArmor", "Helmet", "ShieldBelt" };
        public static IEnumerable<string> WeaponFam => RangedFam.Concat(MeleeFam);
        static readonly string[] Roman = { "I", "II", "III" };

        // ---------------------------------------------------------------- settings (tools/settings/parts/armory.py)
        public bool weapons = true;
        public bool apparel = true;
        public bool neverMiss = true;
        public bool noFriendlyFire = true;
        public float exaggeration = 1f;
        public float weaponDamageScale = 1f;
        public float weaponRateScale = 1f;
        public float armorScale = 1f;
        public float minCooldown = 0.25f;
        public float launcherRadiusMax = 6f;
        public int costItems = 1;
        public int workPerItem = 0;

        // ---------------------------------------------------------------- numbers
        // balanced (= the XML, tools/defgen/armory.py BAL*) and the family ratios of the guns
        internal static readonly float[] BalDamage = { 1f, 1.6f, 2.5f };
        internal static readonly float[] BalAp = { 1f, 1.3f, 1.7f };
        internal static readonly float[] BalRange = { 1f, 1.1f, 1.2f };
        internal static readonly Dictionary<string, (float ratio, float apr)> GunRatio = new Dictionary<string, (float, float)>
        {
            { "Pistol", (1.4f, 1f) }, { "Rifle", (1.2f, 1f) }, { "Sniper", (4f, 2f) }, { "Minigun", (0.8f, 1f) }, { "Launcher", (6f, 1f) },
        };
        static readonly float[] DevilHit = { 30f, 50f, 100f };     // melee hit chance offset (points: 30 = ~95 %, the curve ends at 98 %)
        static readonly float[] DevilDodge = { 10f, 25f, 60f };

        /// <summary>One stat of an apparel family: base stat or equipped offset, the Devil's value per tier, scaled by "Armour scale" or not.</summary>
        internal sealed class Row
        {
            public string stat; public bool offset; public float[] devil; public bool scaled;
            public Row(string s, bool o, float a, float b, float c, bool sc = false) { stat = s; offset = o; devil = new[] { a, b, c }; scaled = sc; }
        }

        internal static readonly Dictionary<string, Row[]> DevilApparel = new Dictionary<string, Row[]>
        {
            { "Shirt", new[] {
                new Row("WorkSpeedGlobal", true, 0.25f, 0.75f, 2f), new Row("MoveSpeed", true, 0.5f, 1.5f, 3f), new Row("GlobalLearningFactor", true, 0.5f, 1f, 3f),
                new Row("ImmunityGainSpeed", true, 0.5f, 2f, 10f), new Row("InjuryHealingFactor", true, 1f, 3f, 10f), new Row("IncomingDamageFactor", true, -0.1f, -0.3f, -0.5f) } },
            { "Duster", new[] {
                new Row("ArmorRating_Sharp", false, 1.5f, 3f, 8f, true), new Row("ArmorRating_Blunt", false, 1f, 2.5f, 6f, true), new Row("ArmorRating_Heat", false, 1.5f, 3f, 8f, true),
                new Row("Insulation_Cold", false, 40f, 80f, 200f), new Row("Insulation_Heat", false, 40f, 80f, 200f),
                new Row("MeleeDodgeChance", true, 20f, 60f, 200f), new Row("MoveSpeed", true, 1f, 2f, 4f) } },
            { "Vest", new[] {
                new Row("ArmorRating_Sharp", false, 2f, 5f, 15f, true), new Row("ArmorRating_Blunt", false, 2f, 5f, 15f, true), new Row("ArmorRating_Heat", false, 2f, 5f, 15f, true),
                new Row("Insulation_Cold", false, 5f, 10f, 20f),
                new Row("IncomingDamageFactor", true, -0.4f, -0.7f, -0.95f), new Row("PainShockThreshold", true, 0.5f, 1f, 5f) } },
            { "MarineArmor", new[] {
                new Row("ArmorRating_Sharp", false, 3f, 8f, 30f, true), new Row("ArmorRating_Blunt", false, 3f, 8f, 30f, true), new Row("ArmorRating_Heat", false, 3f, 8f, 30f, true),
                new Row("Insulation_Cold", false, 60f, 100f, 200f), new Row("Insulation_Heat", false, 20f, 40f, 100f),
                new Row("IncomingDamageFactor", true, -0.6f, -0.9f, -1f), new Row("ToxicEnvironmentResistance", true, 0.5f, 1f, 1f),
                new Row("VacuumResistance", true, 0.3f, 0.7f, 1f), new Row("EMPResistance", true, 0.5f, 1f, 1f), new Row("CarryingCapacity", true, 50f, 150f, 500f) } },
            { "Helmet", new[] {
                new Row("ArmorRating_Sharp", false, 3f, 8f, 30f, true), new Row("ArmorRating_Blunt", false, 3f, 8f, 30f, true), new Row("ArmorRating_Heat", false, 3f, 8f, 30f, true),
                new Row("Insulation_Cold", false, 5f, 10f, 20f), new Row("Insulation_Heat", false, 5f, 10f, 20f),
                new Row("ShootingAccuracyPawn", true, 5f, 10f, 20f), new Row("AimingDelayFactor", true, -0.3f, -0.6f, -0.95f), new Row("PsychicSensitivity", true, -0.5f, -1f, -1f),
                new Row("MentalBreakThreshold", true, -0.2f, -0.4f, -0.6f), new Row("ToxicEnvironmentResistance", true, 0.3f, 0.7f, 1f) } },
            { "ShieldBelt", new[] {
                new Row("EnergyShieldEnergyMax", false, 5f, 20f, 1000f, true), new Row("EnergyShieldRechargeRate", false, 2f, 10f, 1000f, true) } },
        };
        static readonly int[] DevilShieldReset = { 120, 60, 10 };
        static readonly float[] DevilShieldLoss = { 0.02f, 0.01f, 0.001f };

        // ---------------------------------------------------------------- defs
        public ThingDef[] Benches = new ThingDef[3];
        public readonly Dictionary<string, ThingDef[]> Items = new Dictionary<string, ThingDef[]>();
        public readonly Dictionary<ThingDef, RecipeDef> RecipeOf = new Dictionary<ThingDef, RecipeDef>();
        public readonly ThingDef[] Bullets = new ThingDef[3], Rockets = new ThingDef[3];
        readonly HashSet<Def> weaponSet = new HashSet<Def>(), apparelSet = new HashSet<Def>();
        readonly HashSet<RecipeDef> recipes = new HashSet<RecipeDef>();
        /// <summary>Every item def of the Armory (weapons and apparel; for the removal and the ingredient filters).</summary>
        public readonly HashSet<ThingDef> ItemDefs = new HashSet<ThingDef>();
        readonly HashSet<StatDef> touched = new HashSet<StatDef>();

        public ThingDef Item(string fam, int tier) => Items.TryGetValue(fam, out var a) && tier >= 1 && tier <= 3 ? a[tier - 1] : null;
        public bool IsRecipe(RecipeDef r) => r != null && recipes.Contains(r);
        public bool IsGun(ThingDef d) => d != null && d.IsRangedWeapon && ItemDefs.Contains(d);
        static int Ix(int tier) => Mathf.Clamp(tier, 1, 3) - 1;
        static float Lerp(float a, float b, float e) => a + (b - a) * e;
        float E => Mathf.Clamp01(exaggeration);
        static float F(int tier) => DNDMMod.Settings?.Tier(tier) ?? 1f;

        public override void OnDefsLoaded()
        {
            Instance = this;
            for (int t = 1; t <= 3; t++)
            {
                Benches[t - 1] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Armory_Bench_Mk" + Roman[t - 1]);
                Bullets[t - 1] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Armory_Bullet_Mk" + Roman[t - 1]);
                Rockets[t - 1] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Armory_Rocket_Mk" + Roman[t - 1]);
            }
            foreach (var fam in WeaponFam.Concat(ApparelFam))
            {
                var arr = new ThingDef[3];
                for (int t = 1; t <= 3; t++)
                {
                    var d = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Armory_" + fam + "_Mk" + Roman[t - 1]);
                    var r = DefDatabase<RecipeDef>.GetNamedSilentFail("DNDM_Armory_Make_" + fam + "_Mk" + Roman[t - 1]);
                    if (d == null || r == null) { DNDMLog.Warn("Armory: " + fam + " Mk. " + Roman[t - 1] + " (def or recipe) not found."); continue; }
                    arr[t - 1] = d;
                    RecipeOf[d] = r;
                    recipes.Add(r);
                    ItemDefs.Add(d);
                    var set = ApparelFam.Contains(fam) ? apparelSet : weaponSet;
                    set.Add(d); set.Add(r);
                }
                Items[fam] = arr;
            }
            if (Benches.Any(b => b == null)) DNDMLog.Warn("Armory: a Devil's Armory bench def is missing.");
            KitRemoval.AddStep(DNDMMod.K, SectionId, ArmoryRemoval.Run);
        }

        public override string SubAreaOf(Def d)
        {
            if (d == null) return null;
            if (weaponSet.Contains(d)) return "Weapons";
            if (apparelSet.Contains(d)) return "Apparel";
            return null;
        }

        public override bool SubAreaOn(string sub) => sub == "Weapons" ? weapons : sub == "Apparel" ? apparel : true;

        // ---------------------------------------------------------------- apply / restore
        public override void Apply()
        {
            Instance = this;
            var ed = DNDMEdits.Ed;
            if (ed == null) return;
            ed.Restore(Group);
            float e = E;
            for (int t = 1; t <= 3; t++)
            {
                var b = Benches[t - 1];
                if (b != null) Stat(b, StatDefOf.WorkTableWorkSpeedFactor, F(t));
            }
            foreach (var fam in RangedFam) for (int t = 1; t <= 3; t++) ApplyGun(fam, t, e);
            foreach (var fam in MeleeFam) for (int t = 1; t <= 3; t++) ApplyMelee(fam, t, e);
            foreach (var fam in ApparelFam) for (int t = 1; t <= 3; t++) ApplyApparel(fam, t, e);
            for (int t = 1; t <= 3; t++)
            {
                var r = Rockets[t - 1];
                if (r?.projectile != null && r.projectile.explosionRadius > launcherRadiusMax)
                    ed.Set(r, "projectile.explosionRadius", Mathf.Max(1f, launcherRadiusMax), Group);
            }
            foreach (var r in recipes) ApplyRecipe(r);
            UpdateTexts();
            ClearCaches();
        }

        /// <summary>Area switched off (and "also stop what stands"): the XML (balanced) numbers come back, the gear stays wearable.</summary>
        public void RestoreVanilla()
        {
            DNDMEdits.Ed?.Restore(Group);
            UpdateTexts();
            ClearCaches();
        }

        void Stat(BuildableDef d, StatDef s, float v)
        {
            if (d == null || s == null) return;
            DNDMEdits.Ed.SetStat(d, s, v, Group);
            touched.Add(s);
        }

        static float Base(ThingDef d, StatDef s) => d?.statBases?.FirstOrDefault(x => x.stat == s)?.value ?? s?.defaultBaseValue ?? 0f;

        void ApplyGun(string fam, int t, float e)
        {
            var d = Item(fam, t);
            if (d == null || !GunRatio.TryGetValue(fam, out var g)) return;
            int i = t - 1;
            float f = F(t), sq = Mathf.Sqrt(Mathf.Max(1f, f));
            Stat(d, StatDefOf.RangedWeapon_DamageMultiplier, g.ratio * Lerp(BalDamage[i], f * weaponDamageScale, e));
            Stat(d, StatDefOf.RangedWeapon_ArmorPenetrationMultiplier, g.apr * Lerp(BalAp[i], sq, e));
            Stat(d, StatDefOf.RangedWeapon_RangeMultiplier, Lerp(BalRange[i], 1f + 0.35f * i, e));
            Stat(d, StatDefOf.RangedWeapon_WarmupMultiplier, Lerp(1f, Mathf.Max(0.1f, 1f / sq), e));
            float cd = Base(d, StatDefOf.RangedWeapon_Cooldown);
            Stat(d, StatDefOf.RangedWeapon_Cooldown, Mathf.Max(Mathf.Max(0.01f, minCooldown), cd / Lerp(1f, sq * weaponRateScale, e)));
            foreach (var acc in new[] { StatDefOf.AccuracyTouch, StatDefOf.AccuracyShort, StatDefOf.AccuracyMedium, StatDefOf.AccuracyLong })
                Stat(d, acc, Lerp(Base(d, acc), 1f, e));
            if (noFriendlyFire && d.Verbs.Count > 0 && d.Verbs[0].ai_AvoidFriendlyFireRadius > 0f)
                DNDMEdits.Ed.Set(d, "verbs.0.ai_AvoidFriendlyFireRadius", 0f, Group);
        }

        void ApplyMelee(string fam, int t, float e)
        {
            var d = Item(fam, t);
            if (d == null) return;
            int i = t - 1;
            float f = F(t), sq = Mathf.Sqrt(Mathf.Max(1f, f));
            Stat(d, StatDefOf.MeleeWeapon_DamageMultiplier, Lerp(BalDamage[i], f * weaponDamageScale, e));
            Stat(d, StatDefOf.MeleeWeapon_CooldownMultiplier, Mathf.Max(0.05f, Lerp(1f, 1f / sq / Mathf.Max(0.01f, weaponRateScale), e)));
            var offs = Copy(d.equippedStatOffsets);
            SetOffset(offs, StatDefOf.MeleeHitChance, Lerp(Offset(d, StatDefOf.MeleeHitChance), DevilHit[i], e));
            SetOffset(offs, StatDefOf.MeleeDodgeChance, Lerp(Offset(d, StatDefOf.MeleeDodgeChance), DevilDodge[i], e));
            DNDMEdits.Ed.Set(d, "equippedStatOffsets", offs, Group);
        }

        void ApplyApparel(string fam, int t, float e)
        {
            var d = Item(fam, t);
            if (d == null || !DevilApparel.TryGetValue(fam, out var rows)) return;
            int i = t - 1;
            var offs = Copy(d.equippedStatOffsets);
            foreach (var row in rows)
            {
                var s = DefDatabase<StatDef>.GetNamedSilentFail(row.stat);
                if (s == null) continue;   // VacuumResistance without Odyssey
                float devil = row.devil[i] * (row.scaled ? armorScale : 1f);
                if (row.offset)
                {
                    SetOffset(offs, s, Lerp(Offset(d, s), devil, e));
                    touched.Add(s);
                }
                else Stat(d, s, Lerp(Base(d, s), devil, e));
            }
            DNDMEdits.Ed.Set(d, "equippedStatOffsets", offs, Group);
            var sh = d.GetCompProperties<CompProperties_Shield>();
            if (sh != null)
            {
                DNDMEdits.Comp<CompProperties_Shield>(d, "startingTicksToReset", Mathf.RoundToInt(Lerp(sh.startingTicksToReset, DevilShieldReset[i], e)), Group);
                DNDMEdits.Comp<CompProperties_Shield>(d, "energyLossPerDamage", Lerp(sh.energyLossPerDamage, DevilShieldLoss[i], e), Group);
                DNDMEdits.Comp<CompProperties_Shield>(d, "blocksRangedWeapons", false, Group);
            }
        }

        void ApplyRecipe(RecipeDef r)
        {
            var ed = DNDMEdits.Ed;
            ed.Set(r, "workAmount", (float)Mathf.Max(1, workPerItem), Group);
            var orig = r.ingredients;
            var list = new List<IngredientCount>();
            if (costItems > 0 && orig != null && orig.Count > 0)
            {
                var ic = new IngredientCount { filter = orig[0].filter };
                ic.SetBaseCount(costItems);
                list.Add(ic);
            }
            ed.Set(r, "ingredients", list, Group);
        }

        static List<StatModifier> Copy(List<StatModifier> l) => l == null ? new List<StatModifier>() : l.Select(x => new StatModifier { stat = x.stat, value = x.value }).ToList();
        static float Offset(ThingDef d, StatDef s) => d?.equippedStatOffsets?.FirstOrDefault(x => x.stat == s)?.value ?? 0f;
        static void SetOffset(List<StatModifier> l, StatDef s, float v)
        {
            var m = l.FirstOrDefault(x => x.stat == s);
            if (m == null) l.Add(new StatModifier { stat = s, value = v });
            else m.value = v;
        }

        /// <summary>Stat caches of the touched stats (things and pawns), so a live change shows at once.</summary>
        void ClearCaches()
        {
            foreach (var s in touched) { try { s.Worker?.TryClearCache(); } catch { } }
            foreach (var s in new[] { StatDefOf.MeleeHitChance, StatDefOf.MeleeDodgeChance, StatDefOf.IncomingDamageFactor, StatDefOf.MoveSpeed })
                try { s.Worker?.TryClearCache(); } catch { }
        }

        // ---------------------------------------------------------------- texts
        /// <summary>Descriptions = flavour text + the live numbers of the def (read from the def itself, so they are always true).</summary>
        public void UpdateTexts()
        {
            foreach (var fam in WeaponFam.Concat(ApparelFam))
                for (int t = 1; t <= 3; t++)
                {
                    var d = Item(fam, t);
                    if (d == null) continue;
                    try { DNDMSkyText.SetDesc(d, ("DNDM_Armory_Flavor_" + fam).Translate() + "\n\n" + Summary(d)); }
                    catch (Exception ex) { DNDMLog.Warn("Armory: description of " + d.defName + ": " + ex.Message); }
                }
        }

        public string Summary(ThingDef d)
        {
            var sb = new StringBuilder();
            if (d.IsRangedWeapon && d.Verbs.Count > 0)
            {
                var v = d.Verbs[0];
                var p = v.defaultProjectile?.projectile;
                float dmg = d.GetStatValueAbstract(StatDefOf.RangedWeapon_DamageMultiplier);
                float ap = d.GetStatValueAbstract(StatDefOf.RangedWeapon_ArmorPenetrationMultiplier);
                float range = v.range * d.GetStatValueAbstract(StatDefOf.RangedWeapon_RangeMultiplier);
                float cd = d.GetStatValueAbstract(StatDefOf.RangedWeapon_Cooldown);
                int baseDmg = p != null ? p.GetDamageAmount(1f, null) : 10;
                if (p != null && p.explosionRadius > 0f)
                    sb.Append("DNDM_Armory_Line_Rocket".Translate(Mathf.RoundToInt(baseDmg * dmg), DNDMText.Dec(p.explosionRadius, "0.#"),
                        DNDMText.Dec(range, "0"), DNDMText.Dec(cd, "0.##")).Resolve());
                else
                    sb.Append("DNDM_Armory_Line_Damage".Translate(Mathf.RoundToInt(baseDmg * dmg), Mathf.Max(1, v.burstShotCount),
                        ((p != null ? p.GetArmorPenetration((Thing)null) : 0.5f) * ap).ToStringPercent(), DNDMText.Dec(range, "0"), DNDMText.Dec(cd, "0.##")).Resolve());
                if (neverMiss) sb.Append(" ").Append("DNDM_Armory_Line_NeverMiss".Translate().Resolve());
                if (noFriendlyFire) sb.Append(" ").Append("DNDM_Armory_Line_NoFriendly".Translate().Resolve());
            }
            else if (d.IsMeleeWeapon)
            {
                float dmg = d.GetStatValueAbstract(StatDefOf.MeleeWeapon_DamageMultiplier);
                float cd = Mathf.Max(0.01f, d.GetStatValueAbstract(StatDefOf.MeleeWeapon_CooldownMultiplier));
                sb.Append("DNDM_Armory_Line_Melee".Translate(DNDMText.Dec(dmg, "0.##"), DNDMText.Dec(1f / cd, "0.##")).Resolve());
            }
            else if (d.IsApparel)
            {
                var parts = new List<string>();
                foreach (var sm in d.statBases ?? new List<StatModifier>())
                {
                    if (sm.stat == null || !IsShownApparelStat(sm.stat)) continue;
                    parts.Add(sm.stat.LabelCap + " " + sm.stat.ValueToString(sm.value, ToStringNumberSense.Absolute));
                }
                foreach (var sm in d.equippedStatOffsets ?? new List<StatModifier>())
                    if (sm.stat != null && Mathf.Abs(sm.value) > 1e-4f)
                        parts.Add(sm.stat.LabelCap + " " + sm.stat.ValueToString(sm.value, ToStringNumberSense.Offset, finalized: false));
                if (parts.Count > 0) sb.Append("DNDM_Armory_Line_Stats".Translate(string.Join(", ", parts)).Resolve());
            }
            var r = RecipeOf.TryGetValue(d, out var rec) ? rec : null;
            if (r != null)
            {
                int n = r.ingredients != null && r.ingredients.Count > 0 ? Mathf.RoundToInt(r.ingredients[0].GetBaseCount()) : 0;
                sb.Append("\n").Append(n > 0 ? "DNDM_Armory_Line_Cost".Translate(n).Resolve() : "DNDM_Armory_Line_Free".Translate().Resolve());
            }
            return sb.ToString();
        }

        static bool IsShownApparelStat(StatDef s)
        {
            string n = s.defName;
            return n.StartsWith("ArmorRating_") || n.StartsWith("Insulation_") || n.StartsWith("EnergyShield");
        }
    }
}
