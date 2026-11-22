using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DNDM
{
    /// <summary>
    /// Devil's bullet. Friendly fire is impossible by construction:
    /// - hit flags are forced to IntendedTarget only, so Projectile.CanHit() rejects every non-target pawn/building on the
    ///   way (no free intercepts, no "hit something near the landing cell"); preventFriendlyFire is set as well;
    /// - Impact() drops any hit on a friendly thing (own/allied/neutral faction, hosted prisoners/guests), e.g. a
    ///   berserk colonist the turret was pointed at by force.
    /// Precision: a launch that vanilla decided to be a miss (wild shot or "into cover") is redirected onto the intended
    /// target with the per-tier chance from the settings.
    /// The class is deliberately NOT vanilla Bullet's exact type, so Combat Extended's gun auto-patcher skips the gun.
    /// </summary>
    public class Projectile_DNDMBullet : Bullet
    {
        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget,
            ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
        {
            if (intendedTarget.HasThing && usedTarget != intendedTarget && intendedTarget.Thing.Spawned
                && Rand.Chance(DefenseModule.PrecisionFor(def)))
                usedTarget = intendedTarget;
            base.Launch(launcher, origin, usedTarget, intendedTarget, ProjectileHitFlags.IntendedTarget, true, equipment, targetCoverDef);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            if (hitThing != null && DefenseUtil.IsFriendly(launcher?.Faction, hitThing)) hitThing = null;
            base.Impact(hitThing, blockedByShield);
        }
    }

    /// <summary>
    /// Devil's turret: vanilla Building_TurretGun with a tinted top, no power/fuel/barrel comps (defined in XML),
    /// forced targeting for the player, a target search that never picks friendly things, and a clamped range ring.
    /// </summary>
    public class Building_DNDMTurret : Building_TurretGun
    {
        static readonly Dictionary<ThingDef, Material> topMats = new Dictionary<ThingDef, Material>();

        public override Material TurretTopMaterial
        {
            get
            {
                ThingDef gunDef = def.building?.turretGunDef;
                if (gunDef?.graphicData == null) return base.TurretTopMaterial;
                if (!topMats.TryGetValue(def, out Material m) || m == null)
                {
                    m = MaterialPool.MatFrom(gunDef.graphicData.texPath, ShaderDatabase.Cutout, gunDef.graphicData.color);
                    topMats[def] = m;
                }
                return m;
            }
        }

        protected override bool CanSetForcedTarget => Faction == Faction.OfPlayer;

        public override LocalTargetInfo TryFindNewTarget()
        {
            if (AttackVerb == null) return LocalTargetInfo.Invalid;
            TargetScanFlags flags = TargetScanFlags.NeedThreat | TargetScanFlags.NeedAutoTargetable
                                    | TargetScanFlags.NeedLOSToAll | TargetScanFlags.LOSBlockableByGas;
            Faction own = Faction;
            IAttackTarget t = AttackTargetFinder.BestShootTargetFromCurrentPosition(this, flags, x =>
            {
                if (x is Pawn p)
                {
                    if (own == Faction.OfPlayer && p.IsPrisoner) return false;
                    if (GenAI.MachinesLike(own, p)) return false;
                }
                return !DefenseUtil.IsFriendly(own, x);
            });
            return t?.Thing;
        }

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            // vanilla draws no ring at all from 90 tiles on; show the largest ring the engine can draw instead
            if (AttackVerb != null && AttackVerb.EffectiveRange >= DefenseModule.VanillaRingCutoff)
                GenDraw.DrawRadiusRing(Position, DefenseModule.RingMax, new Color(1f, 0.6f, 0.2f));
        }
    }

    /// <summary>Range ring for placement (vanilla PlaceWorker_ShowTurretRadius only accepts exactly Verb_Shoot and can't
    /// draw beyond the precalculated radial pattern). Clamped to what GenDraw can draw.</summary>
    public class PlaceWorker_DNDMTurretRadius : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            List<VerbProperties> verbs = def?.building?.turretGunDef?.Verbs;
            if (verbs == null || verbs.Count == 0) return;
            float r = verbs[0].range;
            if (r <= 0f) return;
            if (r <= DefenseModule.RingMax) GenDraw.DrawRadiusRing(center, r);
            else GenDraw.DrawRadiusRing(center, DefenseModule.RingMax, new Color(1f, 0.6f, 0.2f));
        }
    }

    /// <summary>
    /// Devil's spike trap: springs with 100 % on enemies (even ones that "know" about traps), never on own/allied pawns,
    /// hosted prisoners/guests or peaceful wildlife. Friendly pawns path over it like over floor.
    /// Re-arms itself unless "single use" is set (then it is rebuilt for free via the vanilla auto-rearm blueprint).
    /// </summary>
    public class Building_DNDMSpikeTrap : Building_TrapDamager, IPathFindCostProvider
    {
        bool IsEnemy(Pawn p)
        {
            if (p == null) return false;
            Faction own = Faction;
            if (own != null && (p.Faction == own || p.HostFaction == own)) return false;
            return p.HostileTo(this);
        }

        protected override float SpringChance(Pawn p)
        {
            if (p == null || p.kindDef == null || p.kindDef.immuneToTraps) return 0f;
            return IsEnemy(p) ? 1f : 0f;
        }

        ushort IPathFindCostProvider.PathFindCostFor(Pawn p) => IsEnemy(p) ? PathFindCostFor(p) : (ushort)0;

        public override ushort PathWalkCostFor(Pawn p) => IsEnemy(p) ? base.PathWalkCostFor(p) : (ushort)0;

        public override bool IsDangerousFor(Pawn p) => IsEnemy(p) && base.IsDangerousFor(p);
    }

    /// <summary>
    /// Devil's cover magic. Vanilla: a shot at a pawn first rolls ShotReport.PassCoverChance = 1 - CalculateOverallBlockChance;
    /// a failed roll sends the bullet into a random adjacent cover thing instead (Verb_LaunchProjectile.TryCastShot).
    /// This postfix raises that block chance to the configured value when the target is next to Devil's cover owned by a
    /// non-hostile faction and the cover lies towards the shooter (the same angle gate vanilla uses, so the cover is
    /// guaranteed to be in CalculateCoverGiverSet and GetRandomCoverToMissInto never returns null).
    /// Shooting out is untouched: vanilla never reduces the shooter's accuracy for cover next to the shooter, and
    /// projectiles cannot be intercepted within 5 tiles of their origin.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_DNDMCoverBlockChance
    {
        static MethodBase targetMethod;

        static bool Prepare()
        {
            targetMethod = AccessTools.Method(typeof(CoverUtility), nameof(CoverUtility.CalculateOverallBlockChance),
                new[] { typeof(LocalTargetInfo), typeof(IntVec3), typeof(Map) });
            if (targetMethod == null) DNDMLog.Warn("Defense: CoverUtility.CalculateOverallBlockChance not found, Devil's cover is just cover.");
            return targetMethod != null;
        }

        static MethodBase TargetMethod() => targetMethod;

        static void Postfix(LocalTargetInfo target, IntVec3 shooterLoc, Map map, ref float __result)
        {
            try
            {
                if (!DefenseModule.CoverActive || DefenseModule.CoverDefs.Count == 0 || map == null) return;
                float block = DefenseModule.Instance.coverBlock;
                if (__result >= block || !target.HasThing) return;
                Thing t = target.Thing;
                Faction tf = t.Faction;
                if (tf == null || !t.def.CanBenefitFromCover) return;
                IntVec3 cell = target.Cell;
                if (shooterLoc == cell) return;
                float shotAngle = (shooterLoc - cell).AngleFlat;
                for (int i = 0; i < 8; i++)
                {
                    IntVec3 adj = cell + GenAdj.AdjacentCells[i];
                    if (adj == shooterLoc || !adj.InBounds(map)) continue;
                    Thing cover = adj.GetCover(map);
                    if (cover == null || cover == t || !DefenseModule.CoverDefs.Contains(cover.def)) continue;
                    Faction cf = cover.Faction;
                    if (cf == null || (tf != cf && tf.HostileTo(cf))) continue;
                    float diff = GenGeo.AngleDifferenceBetween((adj - cell).AngleFlat, shotAngle);
                    if (!cell.AdjacentToCardinal(adj)) diff *= 1.75f;
                    if (diff >= 65f) continue; // vanilla ignores cover beyond this angle
                    __result = block;
                    return;
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[DNDM] Defense cover postfix: " + e, 0x0DEF0C0);
            }
        }
    }
}
