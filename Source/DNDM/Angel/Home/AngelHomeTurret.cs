using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DNDM
{
    /// <summary>
    /// Angel's Righteous Turret: a vanilla gun turret that only ever aims at the player's own colonists (and, by setting, colony animals).
    /// No power, no ammo. Its target search ignores everyone else; downed pawns are left alone unless "real bullets" and "shoot the downed"
    /// are both on. Hostile pawns are never targeted, so raiders walk past it.
    /// </summary>
    public class Building_DNDMRighteousTurret : Building_TurretGun
    {
        protected override bool CanSetForcedTarget => false;

        /// <summary>Spawned, its family and area work and its off switch is on.</summary>
        public bool Works => Spawned && AngelHomeModule.Instance != null && AngelHomeModule.FamWorks(AngelHomeModule.Turret) && DNDMAngel.On(this);

        protected override void Tick()
        {
            // switched off (or stopped): drop the target, an aimed shot and a running burst, then let vanilla tick on without one
            // (TryFindNewTarget finds nobody while off, so it never starts a new one)
            if (!Works && Spawned)
            {
                currentTargetInt = LocalTargetInfo.Invalid;
                burstWarmupTicksLeft = 0;
                Verb v = AttackVerb;
                if (v != null && v.state == VerbState.Bursting)
                {
                    v.Reset();
                    v.castCompleteCallback = BurstComplete;   // Reset clears it; vanilla sets it only once (UpdateGunVerbs)
                }
            }
            base.Tick();
        }

        public override LocalTargetInfo TryFindNewTarget()
        {
            var m = AngelHomeModule.Instance;
            Verb verb = AttackVerb;
            if (m == null || verb == null || !Works) return LocalTargetInfo.Invalid;
            Faction player = Faction.OfPlayerSilentFail;
            if (player == null) return LocalTargetInfo.Invalid;
            float range = verb.EffectiveRange;
            float r2 = range * range;
            Pawn best = null;
            float bestD = float.MaxValue;
            IReadOnlyList<Pawn> pawns = Map.mapPawns.PawnsInFaction(player);
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (!Wanted(p, m)) continue;
                float d = (p.Position - Position).LengthHorizontalSquared;
                if (d > r2 || d >= bestD) continue;
                if (!verb.CanHitTarget(p)) continue;
                best = p;
                bestD = d;
            }
            return best != null ? new LocalTargetInfo(best) : LocalTargetInfo.Invalid;
        }

        /// <summary>The pawns this turret is for: the player's humanlike pawns and, by setting, the player's animals.</summary>
        public static bool Wanted(Pawn p, AngelHomeModule m)
        {
            if (p == null || p.Dead || !p.Spawned || p.IsPrisoner || p.HostFaction != null) return false;
            if (p.Faction != Faction.OfPlayerSilentFail) return false;
            if (p.Downed && !(m.turretRealBullets && m.turretDowned)) return false;
            if (p.RaceProps.Humanlike) return true;
            return m.turretAnimals && p.RaceProps.Animal;
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            var m = AngelHomeModule.Instance;
            string line = AngelHomeModule.Fmt(m != null && m.turretRealBullets ? "DNDM_AngelHome_Inspect_TurretReal" : "DNDM_AngelHome_Inspect_TurretCorrective")
                          + DNDMAngel.OffSuffix(this);
            return string.IsNullOrEmpty(s) ? line : s + "\n" + line;
        }
    }

    /// <summary>
    /// The turret's shot: never wild, never hits anything but the intended target. In the default "corrective" mode it does not wound:
    /// a short stun and, while the target is healthy and not in pain, a small bruise. With "real bullets" it is an ordinary bullet.
    /// </summary>
    public class Projectile_DNDMRighteous : Bullet
    {
        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget,
            ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
        {
            if (intendedTarget.HasThing && intendedTarget.Thing.Spawned) usedTarget = intendedTarget;
            base.Launch(launcher, origin, usedTarget, intendedTarget, ProjectileHitFlags.IntendedTarget, false, equipment, targetCoverDef);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            var m = AngelHomeModule.Instance;
            if (!(hitThing is Pawn p) || m == null || m.turretRealBullets)
            {
                base.Impact(hitThing, blockedByShield);
                return;
            }
            Thing from = launcher;
            float angle = ExactRotation.eulerAngles.y;
            int tier = AngelHomeModule.TierOf(def);
            base.Impact(null, true);   // the projectile ends here, without damage
            AngelHomeTurret.Correct(p, from, tier == 0 ? 1 : tier, angle, m);
        }
    }

    public static class AngelHomeTurret
    {
        /// <summary>
        /// "Corrective" hit: a stun (half the bruise number, at least 1, 30 ticks per point) and a blunt bruise, the bruise only while the
        /// pawn is above 60 % health and below 40 % pain, so a corrective turret cannot down or kill anybody by itself.
        /// </summary>
        public static void Correct(Pawn p, Thing from, int tier, float angle, AngelHomeModule m)
        {
            if (p == null || p.Dead || !p.Spawned || p.health == null) return;
            float bruise = AngelHomeModule.At(m.turretBruise, tier);
            float stun = Mathf.Max(1f, Mathf.Round(bruise / 2f));
            p.TakeDamage(new DamageInfo(DamageDefOf.Stun, stun, 0f, angle, from));
            if (p.Dead || !p.Spawned || p.health == null) return;
            if (p.health.summaryHealth.SummaryHealthPercent > 0.6f && p.health.hediffSet.PainTotal < 0.4f)
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, bruise, 0f, angle, from));
        }
    }
}
