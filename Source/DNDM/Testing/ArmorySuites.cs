#if JB_TESTS
// dndm.armory: area Armory (2.2, Devil's weapons and apparel): defs, worn graphics, live stats (Exaggeration), the bench (built by a
// colonist, bills made by a colonist, price and work settings, family switches), combat (real shots and swings, never miss, no friendly
// fire, friendly-safe rockets), armour and shield, the Creator, and the removal (gear, filters, wounds, battle log; a real save is
// searched for every name of the Armory's defs).
//   JBFramework/tools/jbmod <DNDM> test dndm.armory <label>
// dndm.armorysave (explicit, two phases): gear worn, held, stored and a bench with a bill survive a real save/load with their numbers.
//   JBFramework/tools/jbmod <DNDM> saveload <label> --suites dndm.armorysave
// dndm.armoryshots (explicit, JB_UI_SHOTS): pictures of drafted colonists of every body type holding and wearing the gear (south, east,
// north, aiming), next to a vanilla assault rifle and longsword for the orientation, and every piece on the ground.
//   JB_UI_SHOTS=<dir> JBFramework/tools/jbmod <DNDM> test dndm.armoryshots <label>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    internal static class ArmoryKit
    {
        public static ArmoryModule M => ArmoryModule.Instance;
        public static ThingDef A(string fam, int tier) => M?.Item(fam, tier);
        public static float F(int tier) => DNDMMod.Settings.Tier(tier);

        /// <summary>A pawn who can fight (violence capable), no weapon, no apparel of its own beyond what generation gave.</summary>
        public static Pawn Fighter(Map map, IntVec3 at, Faction faction, BodyTypeDef body = null)
        {
            Pawn p = null;
            for (int i = 0; i < 20 && p == null; i++)
            {
                var req = new PawnGenerationRequest(PawnKindDefOf.Colonist, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                    canGeneratePawnRelations: false, mustBeCapableOfViolence: true, allowAddictions: false, allowFood: false,
                    developmentalStages: DevelopmentalStage.Adult);
                var c = PawnGenerator.GeneratePawn(req);
                if (c.WorkTagIsDisabled(WorkTags.Violent)) { c.Destroy(); continue; }
                p = c;
            }
            p.equipment?.DestroyAllEquipment();
            p.inventory?.DestroyAll();
            if (body != null && p.story != null) p.story.bodyType = body;
            GenSpawn.Spawn(p, at, map, Rot4.South, WipeMode.Vanish);
            if (p.needs?.food != null) p.needs.food.CurLevelPercentage = 1f;
            if (p.needs?.rest != null) p.needs.rest.CurLevelPercentage = 1f;
            if (p.needs?.mood != null) p.needs.mood.CurLevel = 1f;
            return p;
        }

        public static ThingWithComps Equip(Pawn p, ThingDef def)
        {
            p.equipment.DestroyAllEquipment();
            var w = (ThingWithComps)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            p.equipment.AddEquipment(w);
            return w;
        }

        public static Apparel Wear(Pawn p, ThingDef def)
        {
            var a = (Apparel)ThingMaker.MakeThing(def);
            p.apparel.Wear(a, false, false);
            return a;
        }

        public static int Injuries(Pawn p) => p?.health?.hediffSet?.hediffs.Count(h => h is Hediff_Injury || h is Hediff_MissingPart) ?? 0;
        public static bool Hurt(Pawn p, int before) => p.Dead || p.Destroyed || Injuries(p) > before;

        public static Faction Enemy() => Find.FactionManager.RandomEnemyFaction(false, false, false) ?? Find.FactionManager.RandomEnemyFaction();
    }

    sealed class ArmorySuite : KitTestSuite
    {
        public override string Name => "dndm.armory";
        public override int MaxTicks => 40000;

        readonly List<Thing> made = new List<Thing>();
        T Keep<T>(T x) where T : Thing { if (x != null) made.Add(x); return x; }
        static readonly string[] Roman = { "I", "II", "III" };

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            int mark = t.Mark();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
            }
            t.CheckNoRedErrors(mark, "no red errors during dndm.armory");
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = ArmoryKit.M;
            var map = t.Map;
            t.Check(m != null && m.Available && DNDMRegistry.Modules.Contains(m), "Armory module registered");
            if (m == null) yield break;
            Calm(t, map);
            g.Section("armory", true);
            g.Set("dndm.armoryExaggeration", 1f);
            Apply();

            // 1. defs ------------------------------------------------------------------------------------------------------------------
            var items = ArmoryModule.RangedFam.Concat(ArmoryModule.MeleeFam).Concat(ArmoryModule.ApparelFam)
                .SelectMany(f => new[] { 1, 2, 3 }.Select(n => ArmoryKit.A(f, n))).ToList();
            t.Check(items.Count == 45 && items.All(d => d != null), "45 pieces (" + items.Count(d => d != null) + "): 27 weapons, 18 apparel");
            t.Check(m.Benches.All(b => b != null), "3 benches");
            t.Check(DefDatabase<RecipeDef>.AllDefsListForReading.Count(r => r.defName.StartsWith("DNDM_Armory_Make_")) == 45, "45 recipes");
            t.Check(DefDatabase<WorkGiverDef>.GetNamedSilentFail("DNDM_Armory_DoBills") != null, "the WorkGiver");
            t.Check(m.Bullets.All(b => b != null) && m.Rockets.All(b => b != null), "6 projectiles");
            var badExt = items.Where(d => d != null && (d.GetModExtension<DNDMDefExtension>()?.category != "Armory" || d.GetModExtension<DNDMDefExtension>()?.tier < 1)).ToList();
            t.Check(badExt.Count == 0, "every piece carries the Armory extension with its tier " + string.Join(",", badExt.Select(d => d.defName)));
            var priced = items.Where(d => d != null && d.GetStatValueAbstract(StatDefOf.MarketValue) != 0f).ToList();
            t.Check(priced.Count == 0, "every piece is worth 0 " + string.Join(",", priced.Select(d => d.defName)));
            var quality = items.Where(d => d != null && (d.HasComp(typeof(CompQuality)) || d.HasComp(typeof(CompArt)))).ToList();
            t.Check(quality.Count == 0, "no quality, no art " + string.Join(",", quality.Select(d => d.defName)));
            t.Check(items.All(d => d == null || (d.tradeability == Tradeability.None && d.generateCommonality == 0f)), "never traded, never generated");
            var noTex = items.Where(d => d != null && ContentFinder<Texture2D>.Get(d.graphicData.texPath, false) == null).Select(d => d.defName).ToList();
            noTex.AddRange(items.Where(d => d != null && d.IsApparel && ContentFinder<Texture2D>.Get(d.graphicData.texPath + "_m", false) == null).Select(d => d.defName + "_m"));
            t.Check(noTex.Count == 0, "every texture loads (with the apparel masks) " + string.Join(",", noTex));
            t.Check(m.Benches.All(b => b != null && b.rotatable && b.graphicData.graphicClass == typeof(Graphic_Multi)
                                        && new[] { "_south", "_east", "_north" }.All(s => ContentFinder<Texture2D>.Get(b.graphicData.texPath + s, false) != null)),
                "the benches rotate, with own south/east/north views");
            t.Check(DefDatabase<RecipeDef>.AllDefsListForReading.Where(r => r.defName.StartsWith("DNDM_Armory_Make_")).All(r => r.recipeUsers.Count == 3 && m.Benches.All(r.recipeUsers.Contains)),
                "every recipe is made at the three benches");
            t.Check(m.Benches.All(b => b.designationCategory == DNDMArchitect.Devils), "the benches are in the Devil's tab");

            // 2. worn graphics on every body type ---------------------------------------------------------------------------------
            var bodies = new[] { BodyTypeDefOf.Male, BodyTypeDefOf.Female, BodyTypeDefOf.Thin, BodyTypeDefOf.Hulk, BodyTypeDefOf.Fat };
            var badWorn = new List<string>();
            foreach (var d in items.Where(d => d != null && d.IsApparel))
            {
                var ap = (Apparel)ThingMaker.MakeThing(d);
                if (d.apparel.wornGraphicPath.NullOrEmpty()) { if (!d.HasComp(typeof(CompShield))) badWorn.Add(d.defName + " (no worn graphic)"); continue; }
                foreach (var bt in bodies)
                {
                    if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(ap, bt, false, out var rec) || rec.graphic == null) { badWorn.Add(d.defName + "/" + bt.defName); continue; }
                    foreach (var rot in new[] { Rot4.South, Rot4.East, Rot4.North })
                        if (rec.graphic.MatAt(rot) == BaseContent.BadMat) badWorn.Add(d.defName + "/" + bt.defName + "/" + rot);
                }
                Color want = d.colorGenerator.NewRandomizedColor();
                if (Mathf.Abs(ap.DrawColor.r - want.r) > 0.02f) badWorn.Add(d.defName + " colour " + ap.DrawColor);
            }
            t.Check(badWorn.Count == 0, "worn graphics for every body type and view, coloured by the Mk. " + string.Join(", ", badWorn.Take(10)));

            // 3. live stats ---------------------------------------------------------------------------------------------------------
            var rifle2 = (ThingWithComps)ThingMaker.MakeThing(ArmoryKit.A("Rifle", 2));
            var blade1 = (ThingWithComps)ThingMaker.MakeThing(ArmoryKit.A("Blade", 1));
            var belt3 = (Apparel)ThingMaker.MakeThing(ArmoryKit.A("ShieldBelt", 3));
            float d1 = rifle2.GetStatValue(StatDefOf.RangedWeapon_DamageMultiplier);
            t.Check(Mathf.Abs(d1 - 1.2f * ArmoryKit.F(2)) < 0.01f, "Rifle Mk. II at Exaggeration 1: damage x" + d1.ToString("0.##") + " (1.2 x Mk. II factor " + ArmoryKit.F(2) + ")");
            int perShot = ArmoryKit.A("Rifle", 2).Verbs[0].defaultProjectile.projectile.GetDamageAmount(rifle2);
            t.Check(perShot == Mathf.RoundToInt(10f * 1.2f * ArmoryKit.F(2)), "one bullet of it deals " + perShot);
            float bl = blade1.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier);
            var edge = ArmoryKit.A("Blade", 1).tools.First(x => x.label == "edge");
            float sw = edge.AdjustedBaseMeleeDamageAmount(blade1, DamageDefOf.Cut);
            t.Check(Mathf.Abs(bl - ArmoryKit.F(1)) < 0.01f && Mathf.Abs(sw - 24f * ArmoryKit.F(1)) < 0.5f, "Hell Edge Mk. I: x" + bl.ToString("0.##") + ", edge " + sw.ToString("0.#"));
            t.Check(Mathf.Abs(belt3.GetStatValue(StatDefOf.EnergyShieldEnergyMax) - 1000f) < 0.5f, "Shield Belt Mk. III: energy " + belt3.GetStatValue(StatDefOf.EnergyShieldEnergyMax));
            t.Check(Mathf.Abs(ArmoryKit.A("MarineArmor", 3).equippedStatOffsets.GetStatOffsetFromList(StatDefOf.IncomingDamageFactor) + 1f) < 0.001f, "Marine Armour Mk. III: incoming damage -100 %");
            g.Set("dndm.armoryExaggeration", 0f); Apply();
            float d0 = rifle2.GetStatValue(StatDefOf.RangedWeapon_DamageMultiplier);
            t.Check(Mathf.Abs(d0 - 1.2f * 1.6f) < 0.01f, "Exaggeration 0: the same rifle (already made) now x" + d0.ToString("0.##") + " (balanced 1.92)");
            t.Check(Mathf.Abs(belt3.GetStatValue(StatDefOf.EnergyShieldEnergyMax) - 6.6f) < 0.05f, "and the belt is back to 6.6 energy");
            t.Check(Mathf.Abs(ArmoryKit.A("MarineArmor", 3).equippedStatOffsets.GetStatOffsetFromList(StatDefOf.IncomingDamageFactor) + 0.05f) < 0.001f, "marine armour back to -5 %");
            g.Set("dndm.armoryExaggeration", 0.5f); Apply();
            float dh = rifle2.GetStatValue(StatDefOf.RangedWeapon_DamageMultiplier);
            t.Check(Mathf.Abs(dh - 1.2f * (1.6f + (ArmoryKit.F(2) - 1.6f) * 0.5f)) < 0.01f, "Exaggeration 0.5 blends: x" + dh.ToString("0.##"));
            g.Set("dndm.armoryExaggeration", 1f); g.Set("dndm.armoryWeaponDamageScale", 2f); Apply();
            t.Check(Mathf.Abs(rifle2.GetStatValue(StatDefOf.RangedWeapon_DamageMultiplier) - 1.2f * ArmoryKit.F(2) * 2f) < 0.02f, "damage scale x2 doubles the Devil's damage");
            g.Set("dndm.armoryWeaponDamageScale", 1f); g.Set("dndm.armoryLauncherRadiusMax", 4f); Apply();
            t.Check(Mathf.Abs(m.Rockets[2].projectile.explosionRadius - 4f) < 0.01f && Mathf.Abs(m.Rockets[0].projectile.explosionRadius - 3f) < 0.01f, "the blast cap 4 trims Mk. III (6 → 4), Mk. I stays 3");
            g.Set("dndm.armoryLauncherRadiusMax", 6f); Apply();
            string desc = ArmoryKit.A("Rifle", 3).description;
            t.Check(desc.Contains(Mathf.RoundToInt(12f * ArmoryKit.F(3)).ToString()), "the Mk. III rifle's description carries the live damage: " + desc.Replace("\n", " | "));
            rifle2.Destroy(); blade1.Destroy(); belt3.Destroy();

            // 4. the bench: built by a colonist, bills made by a colonist -------------------------------------------------------------
            if (!Field(map, 18, 12, out var r)) { t.Check(false, "a free 18x12 field"); yield break; }
            Clear(map, r);
            var worker = Keep(Builder(map, r.Min + new IntVec3(2, 0, 2)));
            t.Check(worker != null, "a worker colonist (construction, hauling, basic work)");
            if (worker == null) yield break;
            var basic = DefDatabase<WorkTypeDef>.GetNamed("BasicWorker"); if (!worker.WorkTypeIsDisabled(basic)) worker.workSettings.SetPriority(basic, 1);
            var bpCell = r.Min + new IntVec3(6, 0, 6);
            var bp = GenConstruct.PlaceBlueprintForBuild(m.Benches[0], bpCell, map, Rot4.North, Faction.OfPlayer, null);
            t.Check(bp != null, "a blueprint of the Devil's Armory Mk. I");
            var wt = new Wait();
            foreach (var y in wt.Until(() => map.listerThings.ThingsOfDef(m.Benches[0]).Any(x => x.Position == bpCell), 6000)) yield return y;
            var bench = Keep(map.listerThings.ThingsOfDef(m.Benches[0]).FirstOrDefault(x => x.Position == bpCell) as Building_WorkTable);
            t.Check(wt.Ok && bench != null, "a colonist built it (" + wt.Ticks + " ticks)");
            if (bench == null) { t.Note(BuilderState(worker, map)); yield break; }
            t.Check(Mathf.Abs(m.Benches[0].GetStatValueAbstract(StatDefOf.WorkTableWorkSpeedFactor) - ArmoryKit.F(1)) < 0.01f, "work speed x" + m.Benches[0].GetStatValueAbstract(StatDefOf.WorkTableWorkSpeedFactor) + " (this one outdoors: x" + bench.GetStatValue(StatDefOf.WorkTableWorkSpeedFactor).ToString("0.##") + ")");
            var steel = Drop(map, ThingDefOf.Steel, 10, r.Min + new IntVec3(10, 0, 3));
            int steel0 = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
            var rifleDef = ArmoryKit.A("Rifle", 1);
            int rifles0 = map.listerThings.ThingsOfDef(rifleDef).Count;
            var bill = (Bill_Production)m.RecipeOf[rifleDef].MakeNewBill();
            bench.BillStack.AddBill(bill);
            foreach (var y in wt.Until(() => map.listerThings.ThingsOfDef(rifleDef).Count > rifles0, 6000)) yield return y;
            int steel1 = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
            t.Check(wt.Ok, "a colonist made a Devil's Rifle Mk. I at the bench (" + wt.Ticks + " ticks)");
            if (!wt.Ok) t.Note(BuilderState(worker, map) + "; bills " + bench.BillStack.Count + ", steel " + steel1);
            t.Check(steel0 - steel1 == 1, "it cost exactly one item: steel " + steel0 + " → " + steel1);
            foreach (var x in map.listerThings.ThingsOfDef(rifleDef).ToList()) Keep(x);
            g.Set("dndm.armoryCostItems", 0); Apply();
            var vestDef = ArmoryKit.A("Vest", 1);
            t.Check(m.RecipeOf[vestDef].ingredients.Count == 0, "price 0: the recipe needs nothing");
            int vests0 = map.listerThings.ThingsOfDef(vestDef).Count;
            bench.BillStack.AddBill(m.RecipeOf[vestDef].MakeNewBill());
            foreach (var y in wt.Until(() => map.listerThings.ThingsOfDef(vestDef).Count > vests0, 6000)) yield return y;
            int steel2 = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
            t.Check(wt.Ok && steel2 == steel1, "a Devil's Vest Mk. I made out of nothing (" + wt.Ticks + " ticks, steel " + steel1 + " → " + steel2 + ")");
            foreach (var x in map.listerThings.ThingsOfDef(vestDef).ToList()) Keep(x);
            g.Set("dndm.armoryWorkPerItem", 600); Apply();
            t.Check(Mathf.Abs(m.RecipeOf[vestDef].workAmount - 600f) < 0.1f, "work per piece 600 → recipe work " + m.RecipeOf[vestDef].workAmount);
            g.Set("dndm.armoryWorkPerItem", 0); g.Set("dndm.armoryCostItems", 1); Apply();
            t.Check(m.RecipeOf[vestDef].ingredients.Count == 1 && Mathf.Abs(m.RecipeOf[vestDef].ingredients[0].GetBaseCount() - 1f) < 0.01f && m.RecipeOf[vestDef].workAmount <= 1.01f, "back to one item and work 1");
            var gunRecipe = m.RecipeOf[rifleDef];
            var appRecipe = m.RecipeOf[vestDef];
            t.Check(gunRecipe.AvailableNow && appRecipe.AvailableNow, "both families' bills are available");
            g.Set("dndm.armoryWeapons", false); Apply();
            t.Check(!gunRecipe.AvailableNow && appRecipe.AvailableNow, "Devil's weapons off: the weapon bills are hidden, the apparel ones stay");
            g.Set("dndm.armoryWeapons", true); g.Section("armory", false); Apply();
            t.Check(!appRecipe.AvailableNow && !gunRecipe.AvailableNow, "the whole area off: no Armory bill");
            g.Section("armory", true); Apply();
            t.Check(gunRecipe.AvailableNow, "on again: available again");
            Gone(worker);
            var east = Keep(Put(map, m.Benches[1], r.Min + new IntVec3(3, 0, 9), Rot4.East));
            t.Check(east.Rotation == Rot4.East && east.def.hasInteractionCell && east.InteractionCell == east.Position + new IntVec3(-1, 0, 0)
                    && east.Graphic.MatAt(Rot4.East) != BaseContent.BadMat && east.OccupiedRect().Width == 1 && east.OccupiedRect().Height == 3,
                "a bench turned east: 1x3, the work spot on its west side, its own east view (" + east.InteractionCell + ")");

            // 5. combat ------------------------------------------------------------------------------------------------------------
            Clear(map, r);
            var enemy = ArmoryKit.Enemy();
            t.Check(enemy != null, "an enemy faction");
            if (enemy == null) yield break;
            var shooter = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(2, 0, 6), Faction.OfPlayer));
            var gun = ArmoryKit.Equip(shooter, ArmoryKit.A("Rifle", 2));
            shooter.drafter.Drafted = true;
            var foe = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(16, 0, 6), enemy));
            foe.equipment.DestroyAllEquipment();
            int foeHurt = ArmoryKit.Injuries(foe);
            bool started = shooter.TryStartAttack(foe);
            foreach (var y in wt.Until(() => ArmoryKit.Hurt(foe, foeHurt), 900)) yield return y;
            t.Check(started && wt.Ok, "a drafted colonist fires the Devil's Rifle Mk. II at a raider 14 cells away and hits (" + wt.Ticks + " ticks, foe " + (foe.Dead ? "dead" : foe.health.summaryHealth.SummaryHealthPercent.ToStringPercent()) + ")");
            shooter.jobs.StopAll();
            Gone(foe);

            // never miss: a launch vanilla decided to be a miss goes onto the target
            foe = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(12, 0, 6), enemy));
            foe.equipment.DestroyAllEquipment();
            var miss = foe.Position + new IntVec3(0, 0, 3);
            g.Set("dndm.armoryNeverMiss", true); Apply();
            var b1 = (Projectile)GenSpawn.Spawn(m.Bullets[1], shooter.Position, map);
            b1.Launch(shooter, shooter.DrawPos, new LocalTargetInfo(miss), new LocalTargetInfo(foe), ProjectileHitFlags.All, false, gun);
            t.Check(b1.usedTarget.Thing == foe && b1.HitFlags == ProjectileHitFlags.IntendedTarget, "never miss: a wild shot is turned onto the target, nothing else can be hit");
            b1.Destroy();
            g.Set("dndm.armoryNeverMiss", false); Apply();
            var b2 = (Projectile)GenSpawn.Spawn(m.Bullets[1], shooter.Position, map);
            b2.Launch(shooter, shooter.DrawPos, new LocalTargetInfo(miss), new LocalTargetInfo(foe), ProjectileHitFlags.All, false, gun);
            t.Check(!b2.usedTarget.HasThing && b2.usedTarget.Cell == miss, "setting off: the wild shot stays wild");
            b2.Destroy();

            // never miss and friendly fire are independent: with friendly fire allowed, people in the line of fire can still be hit
            g.Set("dndm.armoryNeverMiss", true); g.Set("dndm.armoryNoFriendlyFire", false); Apply();
            var b5 = (Projectile)GenSpawn.Spawn(m.Bullets[1], shooter.Position, map);
            b5.Launch(shooter, shooter.DrawPos, new LocalTargetInfo(miss), new LocalTargetInfo(foe), ProjectileHitFlags.All, false, gun);
            t.Check(b5.usedTarget.Thing == foe && (b5.HitFlags & ProjectileHitFlags.NonTargetPawns) != 0 && (b5.HitFlags & ProjectileHitFlags.NonTargetWorld) == 0,
                "never miss with friendly fire allowed: onto the target, no wall or cover catches it, people in the way still can (" + b5.HitFlags + ")");
            b5.Destroy();
            g.Set("dndm.armoryNoFriendlyFire", true); Apply();

            // never miss also against pawns that lie on the ground (vanilla drops half the long shots at them into the dirt)
            int lyingHits = 0, lyingShots = 0;
            for (int i = 0; i < 8; i++)
            {
                var lying = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(13, 0, 2), enemy));
                lying.equipment.DestroyAllEquipment();
                var an = HediffMaker.MakeHediff(HediffDefOf.Anesthetic, lying); an.Severity = 1f;
                lying.health.AddHediff(an);
                if (!lying.Downed || lying.GetPosture() == PawnPosture.Standing) { Gone(lying); continue; }
                int lh = ArmoryKit.Injuries(lying);
                var shot = (Projectile)GenSpawn.Spawn(m.Bullets[0], shooter.Position, map);
                shot.Launch(shooter, shooter.DrawPos, new LocalTargetInfo(lying), new LocalTargetInfo(lying), ProjectileHitFlags.All, false, null);
                foreach (var y in wt.Until(() => shot.Destroyed, 300)) yield return y;
                yield return 1;
                lyingShots++;
                if (ArmoryKit.Hurt(lying, lh)) lyingHits++;
                Gone(lying);
            }
            t.Check(lyingShots >= 6 && lyingHits == lyingShots, "never miss: " + lyingHits + " of " + lyingShots + " shots from 11 cells hit a downed raider (vanilla: about half)");

            // a raider who picks up a Devil's gun gets vanilla luck and vanilla manners
            var raider = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(6, 0, 9), enemy));
            var wild = shooter.Position + new IntVec3(0, 0, -3);
            var b4 = (Projectile)GenSpawn.Spawn(m.Bullets[1], raider.Position, map);
            b4.Launch(raider, raider.DrawPos, new LocalTargetInfo(wild), new LocalTargetInfo(shooter), ProjectileHitFlags.All, false, null);
            t.Check(!b4.usedTarget.HasThing && b4.usedTarget.Cell == wild && b4.HitFlags == ProjectileHitFlags.All,
                "a raider's shot with a Devil's gun stays wild, nothing is turned onto the colonist (" + b4.HitFlags + ")");
            b4.Destroy();
            t.Check(!ArmoryShots.SpareHit(raider, new LocalTargetInfo(shooter), foe) && ArmoryShots.SpareHit(shooter, new LocalTargetInfo(foe), raider) == false
                    && !ArmoryShots.Ours(raider) && ArmoryShots.Ours(shooter),
                "and his bullets do not spare his own side (only the player's shots are friendly-safe)");
            Gone(raider);

            // no friendly fire: a shot that lands on a colonist in the way does nothing (setting off: it hurts)
            var friend = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(6, 0, 6), Faction.OfPlayer));
            friend.drafter.Drafted = true;
            foreach (var spare in new[] { true, false })
            {
                g.Set("dndm.armoryNoFriendlyFire", spare); Apply();
                int fh = ArmoryKit.Injuries(friend);
                var b3 = (Projectile)GenSpawn.Spawn(m.Bullets[0], shooter.Position, map);
                b3.Launch(shooter, shooter.DrawPos, new LocalTargetInfo(friend), new LocalTargetInfo(foe), ProjectileHitFlags.All, false, null);
                foreach (var y in wt.Until(() => b3.Destroyed, 300)) yield return y;
                yield return 2;
                t.Check(spare ? ArmoryKit.Injuries(friend) == fh : ArmoryKit.Hurt(friend, fh),
                    spare ? "no friendly fire: the colonist in the way is not hurt" : "setting off: the same shot hurts him (" + ArmoryKit.Injuries(friend) + " wounds)");
            }
            g.Set("dndm.armoryNeverMiss", true); g.Set("dndm.armoryNoFriendlyFire", true); Apply();
            foreach (var h in friend.health.hediffSet.hediffs.Where(h => h is Hediff_Injury).ToList()) friend.health.RemoveHediff(h);

            // a rocket next to a colonist: the raider gets the blast, the colonist does not
            friend.Position = foe.Position + new IntVec3(0, 0, 1); friend.Notify_Teleported();
            var launcher = (ThingWithComps)ThingMaker.MakeThing(ArmoryKit.A("Launcher", 1));
            int fh2 = ArmoryKit.Injuries(friend), foe2 = ArmoryKit.Injuries(foe);
            var rk = (Projectile)GenSpawn.Spawn(m.Rockets[0], shooter.Position, map);
            rk.Launch(shooter, shooter.DrawPos, new LocalTargetInfo(foe), new LocalTargetInfo(foe), ProjectileHitFlags.All, false, launcher);
            foreach (var y in wt.Until(() => rk.Destroyed, 600)) yield return y;
            yield return 5;
            t.Check(ArmoryKit.Hurt(foe, foe2), "the rocket hits the raider (" + (foe.Dead ? "dead" : ArmoryKit.Injuries(foe) + " wounds") + ")");
            t.Check(ArmoryKit.Injuries(friend) == fh2 && !friend.Dead, "the colonist one cell away is untouched");
            launcher.Destroy();
            Gone(foe);

            // melee: a Hell Edge Mk. I against a raider next to the colonist
            var fighter = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(4, 0, 2), Faction.OfPlayer));
            ArmoryKit.Equip(fighter, ArmoryKit.A("Blade", 1));
            fighter.drafter.Drafted = true;
            var foe3 = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(5, 0, 2), enemy));
            foe3.equipment.DestroyAllEquipment();
            int foe3h = ArmoryKit.Injuries(foe3);
            bool swung = fighter.meleeVerbs.TryMeleeAttack(foe3, null, true);
            foreach (var y in wt.Until(() => ArmoryKit.Hurt(foe3, foe3h), 600)) yield return y;
            t.Check(swung && wt.Ok, "the Hell Edge Mk. I strikes (" + wt.Ticks + " ticks, foe " + (foe3.Dead ? "dead" : foe3.health.summaryHealth.SummaryHealthPercent.ToStringPercent()) + ")");
            float hit = fighter.GetStatValue(StatDefOf.MeleeHitChance);
            t.Check(hit >= 0.9f, "melee hit chance with it " + hit.ToStringPercent());
            Gone(foe3);

            // 6. armour and shield ------------------------------------------------------------------------------------------------
            var tank = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(8, 0, 2), Faction.OfPlayer));
            var armor = ArmoryKit.Wear(tank, ArmoryKit.A("MarineArmor", 3));
            ArmoryKit.Wear(tank, ArmoryKit.A("Helmet", 3));
            var belt = ArmoryKit.Wear(tank, ArmoryKit.A("ShieldBelt", 3));
            yield return 300;
            t.Check(tank.GetStatValue(StatDefOf.IncomingDamageFactor) <= 0.0001f, "Mk. III marine armour + helmet: incoming damage x" + tank.GetStatValue(StatDefOf.IncomingDamageFactor));
            var shield = belt.GetComp<CompShield>();
            t.Check(shield != null && shield.Energy >= 999f, "the Mk. III shield belt charged to " + shield?.Energy.ToString("0"));
            t.Check(shield != null && shield.CompAllowVerbCast(gun.GetComp<CompEquippable>().PrimaryVerb), "and lets its wearer shoot");
            belt.Destroy();
            int th = ArmoryKit.Injuries(tank);
            for (int i = 0; i < 5; i++) tank.TakeDamage(new DamageInfo(DamageDefOf.Bullet, 200f, 1f, -1f, null));
            t.Check(ArmoryKit.Injuries(tank) == th && !tank.Dead && !tank.Downed, "five 200-damage bullets (AP 100 %) leave him unhurt");
            t.Check(armor.HitPoints >= armor.MaxHitPoints * 0.99f, "the armour keeps its hit points (" + armor.HitPoints + "/" + armor.MaxHitPoints + ")");

            // 7. the Creator --------------------------------------------------------------------------------------------------------
            t.Check(ReplicatorCatalog.IsReplicable(ArmoryKit.A("Rifle", 3)) && ReplicatorCatalog.IsReplicable(ArmoryKit.A("Helmet", 1)), "the Creator can make the gear");
            t.Check(!ReplicatorCatalog.IsReplicable(m.Benches[0]) && !ReplicatorCatalog.IsReplicable(m.Bullets[0]), "but not the bench or a bullet");
            var preset = DefDatabase<CreatorPresetDef>.GetNamedSilentFail("DNDM_CP_Armory_Ranged_MkIII");
            var lines = preset?.Resolve(null, 1, false, false);
            t.Check(lines != null && lines.Count == 5, "the preset \"devil's guns Mk. III\" resolves to 5 lines (" + lines?.Count + ")");
            var all = DefDatabase<CreatorPresetDef>.GetNamedSilentFail("DNDM_CP_Armory_Armory_All")?.Resolve(null, 1, false, false);
            t.Check(all != null && all.Count == 45, "\"the whole Devil's Armory\": 45 lines (" + all?.Count + ")");

            // 8. removal ------------------------------------------------------------------------------------------------------------
            foreach (var y in Removal(t, r, enemy)) yield return y;
        }

        IEnumerable<int> Removal(TestContext t, CellRect r, Faction enemy)
        {
            var m = ArmoryKit.M;
            var map = t.Map;
            Clear(map, r);
            var rifle = ArmoryKit.A("Rifle", 2);
            var holder = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(2, 0, 2), Faction.OfPlayer));
            ArmoryKit.Equip(holder, rifle);
            ArmoryKit.Wear(holder, ArmoryKit.A("Vest", 1));
            holder.inventory.innerContainer.TryAdd(ThingMaker.MakeThing(ArmoryKit.A("Pistol", 1)));
            var zoneCells = CellRect.CenteredOn(r.Min + new IntVec3(6, 0, 6), 1);
            var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            foreach (var c in zoneCells) zone.AddCell(c);
            GenSpawn.Spawn(ThingMaker.MakeThing(ArmoryKit.A("Blade", 3)), zoneCells.CenterCell, map);
            var shelf = Keep(Put(map, ThingDefOf.Shelf, r.Min + new IntVec3(10, 0, 3)));
            GenSpawn.Spawn(ThingMaker.MakeThing(ArmoryKit.A("Dagger", 2)), shelf.Position, map);
            var bench = Keep(Put(map, m.Benches[2], r.Min + new IntVec3(10, 0, 8)) as Building_WorkTable);
            bench.BillStack.AddBill(m.RecipeOf[ArmoryKit.A("Helmet", 2)].MakeNewBill());
            var victim = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(14, 0, 2), enemy));
            var wound = HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamedSilentFail("Gunshot") ?? HediffDefOf.Cut, victim, victim.health.hediffSet.GetNotMissingParts().First(p => p.def == BodyPartDefOf.Torso));
            wound.Severity = 2f;
            wound.sourceDef = rifle;
            victim.health.AddHediff(wound);
            var entry = new BattleLogEntry_RangedFire(holder, victim, rifle, m.Bullets[1], false);
            Find.BattleLog.Add(entry);
            wound.combatLogEntry = new Verse.WeakReference<LogEntry>(entry);
            t.Check(Find.BattleLog.IsEntryActive(entry), "the wound links to the log entry, and the log has cached it as active (as an earlier save does)");
            // a packed shelf (its inner storage settings are saved with it) and a queued job of the Armory's work giver
            var packedShelf = ThingMaker.MakeThing(ThingDefOf.Shelf, GenStuff.DefaultStuffFor(ThingDefOf.Shelf));
            var innerSettings = (packedShelf as Building_Storage)?.GetStoreSettings();
            innerSettings?.filter.SetAllow(rifle, true);
            var packed = GenSpawn.Spawn(packedShelf.MakeMinified(), r.Min + new IntVec3(12, 0, 6), map);
            t.Check(innerSettings != null && innerSettings.filter.Allows(rifle), "a packed shelf whose filter allows the Devil's rifle");
            var giver = DefDatabase<WorkGiverDef>.AllDefsListForReading.FirstOrDefault(w => w.defName.StartsWith("DNDM_Armory"));
            var queued = JobMaker.MakeJob(JobDefOf.DoBill, bench);
            queued.workGiverDef = giver;
            queued.bill = bench.BillStack.Bills.FirstOrDefault();
            holder.jobs.jobQueue.EnqueueLast(queued);
            t.Check(giver != null && holder.jobs.jobQueue.Contains(queued), "a queued Armory bill job (" + giver?.defName + ")");
            var outfit = Current.Game.outfitDatabase.AllOutfits.FirstOrDefault(o => o.filter.Allows(ArmoryKit.A("Shirt", 1)));
            t.Check(outfit != null, "an outfit policy that allows the Devil's shirt (" + outfit?.label + ")");
            t.Check(zone.settings.filter.Allows(rifle), "a stockpile that allows the Devil's rifle");

            var report = DNDMMod.K.PrepareRemoval("armory").ToList();
            t.Note("removal: " + string.Join(" | ", report));
            yield return 2;
            var left = map.listerThings.AllThings.Where(x => m.ItemDefs.Contains(x.def) || m.Benches.Contains(x.def)).Select(x => x.def.defName).ToList();
            t.Check(left.Count == 0, "no Devil's gear or bench left on the map " + string.Join(",", left));
            t.Check(holder.equipment.Primary == null && !holder.apparel.WornApparel.Any(a => m.ItemDefs.Contains(a.def)) && !holder.inventory.innerContainer.Any(x => m.ItemDefs.Contains(x.def)),
                "the colonist's rifle, vest and pistol in his pack are gone");
            t.Check(!m.ItemDefs.Any(d => zone.settings.filter.Allows(d)) && !Current.Game.outfitDatabase.AllOutfits.Any(o => m.ItemDefs.Any(d => o.filter.Allows(d))),
                "stockpiles and outfit policies no longer name the gear");
            t.Check(wound.sourceDef == null && !victim.Dead, "the raider's wound forgot the weapon that made it (the wound stays)");
            t.Check(!Find.BattleLog.Battles.Any(b => b.Entries.Contains(entry)), "the battle log entry about the Devil's rifle is gone");
            t.Check(!Find.BattleLog.IsEntryActive(entry) && wound.combatLogEntry == null, "the log no longer counts it as active and the wound forgot the link (no dangling reference in the save)");
            t.Check(innerSettings == null || !m.ItemDefs.Any(d => innerSettings.filter.Allows(d)), "the packed shelf no longer names the gear");
            t.Check(!holder.jobs.jobQueue.Contains(queued), "the queued Armory job is gone");

            // the real proof: a save written now names none of the Armory's defs
            foreach (var p in new Pawn[] { holder, victim }) Gone(p);
            const string name = "jb_armory_removal";
            string path = GenFilePaths.FilePathForSavedGame(name);
            bool saved = false;
            try { GameDataSaveLoader.SaveGame(name); saved = File.Exists(path); }
            catch (Exception e) { t.Note("saving failed: " + e.Message); }
            t.Check(saved, "a save was written (" + path + ")");
            if (saved)
            {
                string text = File.ReadAllText(path);
                var hits = Regex.Matches(text, "DNDM_Armory_[A-Za-z_]+").Cast<Match>().ToList();
                var ctx = hits.Take(6).Select(h => text.Substring(Math.Max(0, h.Index - 80), Math.Min(160, text.Length - Math.Max(0, h.Index - 80))).Replace("\n", " ").Replace("\r", " "));
                t.Check(hits.Count == 0, "the save names no def of the Armory (" + hits.Count + " hits" + (hits.Count > 0 ? ": " + string.Join(" || ", ctx) : "") + ")");
                try { File.Delete(path); } catch { }
            }
            if (!packed.Destroyed) packed.Destroy();
            zone.Delete(); // Delete, not DeregisterZone: that leaves the cells in the zone and slot group grids (later spawns there log "clearing group grid")
            yield return 1;
        }
    }

    /// <summary>Two phases: gear worn, held, in a shelf and a bench with a bill, through a real save and load.</summary>
    sealed class ArmorySaveSuite : KitTestSuite
    {
        public override string Name => "dndm.armorysave";
        public override int MaxTicks => 6000;
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;
        static string ListFile => Path.Combine(Path.GetTempPath(), "dndm_armorysave.txt");

        public override IEnumerable<int> Run(TestContext t)
        {
            var it = t.Phase == 2 ? Load(t) : Build(t);
            foreach (var y in it) yield return y;
        }

        IEnumerable<int> Build(TestContext t)
        {
            var map = t.Map;
            var m = ArmoryKit.M;
            if (File.Exists(ListFile)) File.Delete(ListFile);
            if (!Field(map, 12, 8, out var r)) { t.Check(false, "a free 12x8 field"); yield break; }
            Clear(map, r);
            var p = ArmoryKit.Fighter(map, r.Min + new IntVec3(2, 0, 2), Faction.OfPlayer);
            ArmoryKit.Equip(p, ArmoryKit.A("Minigun", 3));
            ArmoryKit.Wear(p, ArmoryKit.A("MarineArmor", 3));
            ArmoryKit.Wear(p, ArmoryKit.A("Helmet", 2));
            ArmoryKit.Wear(p, ArmoryKit.A("ShieldBelt", 1));
            var shelf = Put(map, ThingDefOf.Shelf, r.Min + new IntVec3(6, 0, 2));
            GenSpawn.Spawn(ThingMaker.MakeThing(ArmoryKit.A("Spear", 1)), shelf.Position, map);
            var bench = Put(map, m.Benches[1], r.Min + new IntVec3(6, 0, 5), Rot4.East) as Building_WorkTable;
            bench.BillStack.AddBill(m.RecipeOf[ArmoryKit.A("Duster", 3)].MakeNewBill());
            yield return 60;
            t.Check(p.apparel.WornApparel.Count(a => m.ItemDefs.Contains(a.def)) == 3 && p.equipment.Primary?.def == ArmoryKit.A("Minigun", 3), "phase 1: a colonist in Devil's gear with a Mk. III minigun");
            File.WriteAllLines(ListFile, new[] { "pawn|" + p.ThingID, "shelf|" + shelf.ThingID, "bench|" + bench.ThingID });
        }

        IEnumerable<int> Load(TestContext t)
        {
            var map = t.Map;
            var m = ArmoryKit.M;
            t.Check(File.Exists(ListFile), "phase 2: the list of phase 1");
            if (!File.Exists(ListFile)) yield break;
            var ids = File.ReadAllLines(ListFile).Select(l => l.Split('|')).ToDictionary(a => a[0], a => a[1]);
            yield return 60;
            var p = map.mapPawns.AllPawnsSpawned.FirstOrDefault(x => x.ThingID == ids["pawn"]);
            t.Check(p != null, "phase 2: the colonist is back");
            if (p == null) yield break;
            t.Check(p.equipment.Primary?.def == ArmoryKit.A("Minigun", 3), "still holding the Devil's Minigun Mk. III");
            t.Check(p.apparel.WornApparel.Count(a => m.ItemDefs.Contains(a.def)) == 3, "still wearing marine armour, helmet and shield belt");
            float dmg = p.equipment.Primary.GetStatValue(StatDefOf.RangedWeapon_DamageMultiplier);
            float want = 0.8f * Mathf.Lerp(2.5f, ArmoryKit.F(3) * m.weaponDamageScale, Mathf.Clamp01(m.exaggeration));
            t.Check(Mathf.Abs(dmg - want) < 0.05f, "its damage after the load is the live setting's x" + dmg.ToString("0.##"));
            t.Check(p.GetStatValue(StatDefOf.IncomingDamageFactor) <= 0.0001f || m.exaggeration < 1f, "the wearer still takes x" + p.GetStatValue(StatDefOf.IncomingDamageFactor) + " damage");
            var shelf = map.listerThings.AllThings.FirstOrDefault(x => x.ThingID == ids["shelf"]);
            t.Check(shelf != null && shelf.Position.GetThingList(map).Any(x => x.def == ArmoryKit.A("Spear", 1)), "the spear is still in the shelf");
            var bench = map.listerThings.AllThings.FirstOrDefault(x => x.ThingID == ids["bench"]) as Building_WorkTable;
            t.Check(bench != null && bench.Rotation == Rot4.East && bench.BillStack.Bills.Any(b => b.recipe == m.RecipeOf[ArmoryKit.A("Duster", 3)]), "the east-facing bench keeps its bill");
        }
    }

    /// <summary>Pictures: drafted colonists of every body type in the gear (S/E/N, aiming) next to a vanilla rifle and longsword; every piece on the ground.</summary>
    sealed class ArmoryShotSuite : KitTestSuite
    {
        public override string Name => "dndm.armoryshots";
        public override bool ExplicitOnly => true;
        public override bool DrivenByFrames => true;
        public override int MaxFrames => 6000;

        readonly List<Thing> made = new List<Thing>();
        T Keep<T>(T x) where T : Thing { if (x != null) made.Add(x); return x; }

        public override IEnumerable<int> Run(TestContext t)
        {
            t.Check(ShotDir != null, "JB_UI_SHOTS is set (" + ShotDir + ")");
            if (ShotDir == null) yield break;
            int mark = t.Mark();
            var tm = Find.TickManager;
            try
            {
                using (t.ScreenHeight(1080))
                {
                    foreach (var y in Body(t)) yield return y;
                }
            }
            finally
            {
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                tm.CurTimeSpeed = TimeSpeed.Ultrafast;
            }
            t.CheckNoRedErrors(mark, "no red errors while the pictures were taken");
        }

        static void Quiet()
        {
            try { foreach (var l in Find.LetterStack.LettersListForReading.ToList()) Find.LetterStack.RemoveLetter(l); } catch { }
            try { Messages.Clear(); } catch { }
            foreach (var w in Find.WindowStack.Windows.ToList()) if (!(w is ImmediateWindow)) w.Close(false);
            Find.Selector.ClearSelection();
        }

        static string RotName(Rot4 r) => r == Rot4.South ? "south" : r == Rot4.East ? "east" : r == Rot4.North ? "north" : "west";

        static void Look(IntVec3 center, float size) => Find.CameraDriver.SetRootPosAndSize(center.ToVector3Shifted(), size);

        IEnumerable<int> Body(TestContext t)
        {
            var map = t.Map;
            var m = ArmoryKit.M;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Quiet();
            foreach (var y in t.Frames(3)) yield return y;
            Calm(t, map);
            if (!Field(map, 26, 14, out var r)) { t.Check(false, "a free 26x14 field"); yield break; }
            Clear(map, r);
            try { var wm = map.weatherManager; wm.curWeather = WeatherDefOf.Clear; wm.lastWeather = WeatherDefOf.Clear; } catch { }
            int hour = GenLocalDate.HourOfDay(map);
            if (hour < 10 || hour > 14) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + ((36 - hour) % 24) * 2500);

            // row of drafted colonists: one per body type, in Mk. I / II / III outfits, guns and blades; vanilla references at the end
            var bodies = new[] { BodyTypeDefOf.Male, BodyTypeDefOf.Female, BodyTypeDefOf.Thin, BodyTypeDefOf.Hulk, BodyTypeDefOf.Fat };
            var outfits = new[]
            {
                new[] { ("Shirt", 1), ("Duster", 1), ("Helmet", 1) },
                new[] { ("Shirt", 2), ("Vest", 2), ("Helmet", 2), ("ShieldBelt", 2) },
                new[] { ("Shirt", 3), ("MarineArmor", 3), ("Helmet", 3) },
                new[] { ("Shirt", 3), ("Duster", 3), ("Vest", 3) },
                new[] { ("MarineArmor", 1), ("Helmet", 3), ("ShieldBelt", 3) },
            };
            var weapons = new[] { ("Rifle", 1), ("Blade", 2), ("Sniper", 3), ("Hammer", 3), ("Minigun", 2), ("Pistol", 3), ("Spear", 1), ("Launcher", 3), ("Dagger", 3) };
            var pawns = new List<Pawn>();
            int n = 0;
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 5; i++)
                {
                    var p = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(2 + i * 2, 0, 9 - row * 3), Faction.OfPlayer, bodies[i]));
                    p.apparel.DestroyAll();
                    foreach (var (f, tier) in outfits[(i + row * 2) % outfits.Length]) ArmoryKit.Wear(p, ArmoryKit.A(f, tier));
                    var (wf, wt) = weapons[n++ % weapons.Length];
                    ArmoryKit.Equip(p, ArmoryKit.A(wf, wt));
                    p.drafter.Drafted = true;
                    p.Drawer.renderer.SetAllGraphicsDirty();
                    pawns.Add(p);
                }
            var refRifle = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(13, 0, 9), Faction.OfPlayer, BodyTypeDefOf.Male));
            ArmoryKit.Equip(refRifle, DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle"));
            var refSword = Keep(ArmoryKit.Fighter(map, r.Min + new IntVec3(13, 0, 6), Faction.OfPlayer, BodyTypeDefOf.Male));
            ArmoryKit.Equip(refSword, DefDatabase<ThingDef>.GetNamed("MeleeWeapon_LongSword"));
            foreach (var p in new[] { refRifle, refSword }) { p.drafter.Drafted = true; pawns.Add(p); }
            // a job is needed for the game to draw the weapon (PawnRenderUtility.DrawEquipmentAndApparelExtras); drafted pawns wait in combat
            foreach (var p in pawns) { p.jobs.StopAll(); p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait_Combat), JobCondition.InterruptForced); }
            var center = r.Min + new IntVec3(8, 0, 7);
            foreach (var rot in new[] { Rot4.South, Rot4.East, Rot4.North })
            {
                foreach (var p in pawns) p.Rotation = rot;
                Quiet();
                // the first frames after new pawn graphics (and a camera jump) draw no pawns on the offscreen screen: settle, then look
                Look(center, 5.5f);
                foreach (var y in t.Frames(8)) yield return y;
                Look(center, 5f);   // camera size 5 on the 1080 px screen = about 64 px per cell, the normal play zoom
                foreach (var y in t.Frames(30)) yield return y;
                t.Check(Shot(t, "armory_pawns_" + RotName(rot)), "picture: colonists facing " + RotName(rot) + " at about 64 px per cell");
            }
            // aiming east at a target cell (the stance makes the game draw the weapon at the aim angle)
            var aimAt = new LocalTargetInfo(r.Min + new IntVec3(24, 0, 7));
            foreach (var p in pawns)
            {
                p.Rotation = Rot4.East;
                var v = p.equipment.PrimaryEq?.PrimaryVerb;
                if (v != null) p.stances.SetStance(new Stance_Warmup(100000, aimAt, v));
            }
            Quiet();
            Look(center, 5f);
            foreach (var y in t.Frames(8)) yield return y;
            t.Check(Shot(t, "armory_pawns_aiming"), "picture: everybody aiming east");
            foreach (var p in pawns) { p.stances.CancelBusyStanceHard(); p.drafter.Drafted = false; }
            foreach (var p in pawns.ToList()) { Gone(p); made.Remove(p); }

            // every piece on the ground, benches in three rotations
            Clear(map, r);
            int k = 0;
            foreach (var fam in ArmoryModule.RangedFam.Concat(ArmoryModule.MeleeFam).Concat(ArmoryModule.ApparelFam))
            {
                for (int tier = 1; tier <= 3; tier++)
                {
                    var th = ThingMaker.MakeThing(ArmoryKit.A(fam, tier));
                    Keep(GenSpawn.Spawn(th, r.Min + new IntVec3(1 + k % 15, 0, 1 + (k / 15) * 1 + tier * 0), map));
                    k++;
                }
            }
            Keep(Put(map, m.Benches[0], r.Min + new IntVec3(2, 0, 10), Rot4.North));
            Keep(Put(map, m.Benches[1], r.Min + new IntVec3(7, 0, 10), Rot4.South));
            Keep(Put(map, m.Benches[2], r.Min + new IntVec3(11, 0, 9), Rot4.East));
            Keep(Put(map, m.Benches[2], r.Min + new IntVec3(14, 0, 10), Rot4.West));
            Quiet();
            Look(r.Min + new IntVec3(8, 0, 6), 7f);
            foreach (var y in t.Frames(8)) yield return y;
            t.Check(Shot(t, "armory_ground"), "picture: every piece on the ground and the benches turned four ways");
        }
    }
}
#endif
