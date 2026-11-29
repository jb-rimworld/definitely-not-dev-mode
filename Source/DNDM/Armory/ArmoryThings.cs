using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Shared rules of the Armory's projectiles (settings "Guns never miss" and "No friendly fire", only while the area works). Both are
    /// the player's privilege: a raider who picks up a Devil's gun shoots it with vanilla luck and vanilla manners.
    /// </summary>
    internal static class ArmoryShots
    {
        static ArmoryModule M => ArmoryModule.Instance;
        public static bool NeverMiss => M != null && M.neverMiss && M.Works;
        public static bool NoFriendlyFire => M != null && M.noFriendlyFire && M.Works;

        /// <summary>The shooter is the player's (a colonist, a colony mech, a slave): only then do the Armory's rules apply.</summary>
        public static bool Ours(Thing launcher) => launcher?.Faction != null && launcher.Faction.IsPlayer;

        /// <summary>
        /// Never miss: a launch that vanilla decided to be a wild shot or a hit on cover goes onto the intended target, and walls and
        /// cover can no longer catch it. Bystanders in the line of fire still can, unless "No friendly fire" is on as well (then only the
        /// target can be hit). No friendly fire: vanilla's own flag too.
        /// </summary>
        public static void Adjust(Thing launcher, ref LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget, ref ProjectileHitFlags hitFlags, ref bool preventFriendlyFire, ref ThingDef targetCoverDef)
        {
            if (!Ours(launcher)) return;
            if (NeverMiss && intendedTarget.IsValid && (!intendedTarget.HasThing || intendedTarget.Thing.Spawned))
            {
                usedTarget = intendedTarget;
                hitFlags = NoFriendlyFire ? ProjectileHitFlags.IntendedTarget : ProjectileHitFlags.IntendedTarget | ProjectileHitFlags.NonTargetPawns;
                targetCoverDef = null;
            }
            if (NoFriendlyFire) preventFriendlyFire = true;
        }

        /// <summary>
        /// Never miss at the end of the flight: vanilla's ImpactSomething still lets half the long shots at a pawn that is not standing
        /// (downed, crawling, lying) land on the ground, and a target sharing its cell with a full-fill thing falls into the random hit
        /// list. A shot of ours aimed at a thing that is still there hits it. False: let vanilla decide.
        /// </summary>
        public static bool HitsIntended(Projectile p, out Thing target)
        {
            target = null;
            if (!NeverMiss || !Ours(p.Launcher)) return false;
            var it = p.intendedTarget;
            if (!it.HasThing || p.usedTarget.Thing != it.Thing) return false;
            Thing th = it.Thing;
            if (th.Destroyed || !th.Spawned || th.Map != p.Map) return false;
            if (th is Pawn pawn && pawn.Dead) return false;
            target = th;
            return true;
        }

        /// <summary>A hit the shooter did not aim at, on someone friendly to the shooter's faction (own, allied, neutral, hosted guests).</summary>
        public static bool SpareHit(Thing launcher, LocalTargetInfo intended, Thing hit)
        {
            if (hit == null || !NoFriendlyFire || !Ours(launcher)) return false;
            if (intended.HasThing && intended.Thing == hit) return false;   // aimed at on purpose (also a neutral the player attacks)
            return DefenseUtil.IsFriendly(launcher?.Faction, hit);
        }
    }

    /// <summary>
    /// Bullet of the Devil's guns. Damage, armour penetration and range come from the weapon's stats (vanilla rules), the class only adds
    /// "never miss" and "no friendly fire". Deliberately NOT vanilla Bullet's exact type, so Combat Extended's gun auto-patcher skips the gun.
    /// </summary>
    public class Projectile_DNDMArmoryBullet : Bullet
    {
        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget,
            ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
        {
            ArmoryShots.Adjust(launcher, ref usedTarget, intendedTarget, ref hitFlags, ref preventFriendlyFire, ref targetCoverDef);
            base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
        }

        protected override void ImpactSomething()
        {
            if (!def.projectile.flyOverhead && ArmoryShots.HitsIntended(this, out var target)) { Impact(target); return; }
            base.ImpactSomething();
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            if (ArmoryShots.SpareHit(launcher, intendedTarget, hitThing)) hitThing = null;
            base.Impact(hitThing, blockedByShield);
        }
    }

    /// <summary>
    /// Rocket of the Devil's launcher: vanilla Projectile_Explosive, but the blast spares everyone friendly to the shooter (and their
    /// buildings) while "No friendly fire" is on, and the rocket lands on the target while "Guns never miss" is on.
    /// </summary>
    public class Projectile_DNDMArmoryRocket : Projectile_Explosive
    {
        static readonly List<Thing> ignored = new List<Thing>();

        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget,
            ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
        {
            ArmoryShots.Adjust(launcher, ref usedTarget, intendedTarget, ref hitFlags, ref preventFriendlyFire, ref targetCoverDef);
            base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
        }

        protected override void ImpactSomething()
        {
            if (!def.projectile.flyOverhead && ArmoryShots.HitsIntended(this, out var target)) { Impact(target); return; }
            base.ImpactSomething();
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            if (ArmoryShots.SpareHit(launcher, intendedTarget, hitThing)) hitThing = null;
            base.Impact(hitThing, blockedByShield);
        }

        /// <summary>Copy of vanilla Projectile_Explosive.Explode (1.7) with the friendly things of the blast area passed as ignoredThings.</summary>
        protected override void Explode()
        {
            Map map = Map;
            if (map == null || !ArmoryShots.NoFriendlyFire || !ArmoryShots.Ours(launcher)) { base.Explode(); return; }
            IntVec3 position = Position;
            float radius = def.projectile.explosionRadius;
            ignored.Clear();
            Faction own = launcher?.Faction;
            if (own != null)
                foreach (Thing t in GenRadial.RadialDistinctThingsAround(position, map, radius + 1f, true))
                    if (t != this && (!intendedTarget.HasThing || t != intendedTarget.Thing) && DefenseUtil.IsFriendly(own, t)) ignored.Add(t);
            var keep = new List<Thing>(ignored);
            Destroy();
            if (def.projectile.explosionEffect != null)
            {
                Effecter effecter = def.projectile.explosionEffect.Spawn();
                if (def.projectile.explosionEffectLifetimeTicks != 0)
                    map.effecterMaintainer.AddEffecterToMaintain(effecter, position.ToVector3().ToIntVec3(), def.projectile.explosionEffectLifetimeTicks);
                else
                {
                    effecter.Trigger(new TargetInfo(position, map), new TargetInfo(position, map));
                    effecter.Cleanup();
                }
            }
            var p = def.projectile;
            GenExplosion.DoExplosion(position, map, radius, DamageDef, launcher, DamageAmount, ArmorPenetration, p.soundExplode, equipmentDef, def,
                intendedTarget.Thing, p.postExplosionSpawnThingDef ?? (p.explosionSpawnsSingleFilth ? null : p.filth), p.postExplosionSpawnChance,
                p.postExplosionSpawnThingCount, p.postExplosionGasType, null, 255, p.applyDamageToExplosionCellsNeighbors, p.preExplosionSpawnThingDef,
                p.preExplosionSpawnChance, p.preExplosionSpawnThingCount, p.explosionChanceToStartFire, p.explosionDamageFalloff, origin.AngleToFlat(destination),
                keep, null, p.doExplosionVFX, DamageDef.expolosionPropagationSpeed, 0f, true, p.postExplosionSpawnThingDefWater, p.screenShakeFactor,
                null, null, p.postExplosionSpawnSingleThingDef, p.preExplosionSpawnSingleThingDef);
        }
    }

    /// <summary>
    /// The family switches (Devil's weapons / Devil's apparel) and the area switch hide the Armory's bills. RecipeDef.AvailableNow is
    /// read when bills are listed and added; the postfix is one set lookup for every other recipe.
    /// </summary>
    [HarmonyPatch(typeof(RecipeDef), nameof(RecipeDef.AvailableNow), MethodType.Getter)]
    static class Patch_DNDMArmoryRecipeAvailable
    {
        static bool Prepare()
        {
            bool ok = AccessTools.PropertyGetter(typeof(RecipeDef), nameof(RecipeDef.AvailableNow)) != null;
            if (!ok) DNDMLog.Warn("Armory: RecipeDef.AvailableNow not found; the family switches do not hide the Armory's bills.");
            return ok;
        }

        static void Postfix(RecipeDef __instance, ref bool __result)
        {
            if (!__result) return;
            var m = ArmoryModule.Instance;
            if (m == null || !m.IsRecipe(__instance)) return;
            try { __result = DNDMAreas.DefOn(__instance); }
            catch (Exception e) { Log.ErrorOnce("[DNDM] Armory recipe gate: " + e, 0x0A3C0F1); }
        }
    }
}
