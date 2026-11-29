using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Angel's Mercy Beacon: heals hostile pawns around it, every 250 ticks (a tenth of the hourly number).</summary>
    public class CompProperties_DNDMMercy : CompProperties
    {
        public CompProperties_DNDMMercy() { compClass = typeof(CompDNDMMercy); }
    }

    public class CompDNDMMercy : ThingComp
    {
        public const int Interval = 250;
        /// <summary>Downed hostile pawns heal this many times faster at Mk. III (setting "stands them back up").</summary>
        public const float ReviveBoost = 10f;

        int Tier => Mathf.Max(1, AngelHomeModule.TierOf(parent.def));
        float Radius => AngelHomeModule.At(AngelHomeModule.Instance.mercyRadius, Tier);
        float HpPerHour => AngelHomeModule.At(AngelHomeModule.Instance.mercyHeal, Tier);
        /// <summary>Spawned, the area works and the off switch is on.</summary>
        public bool Working => AngelHomeModule.Instance != null && DNDMAngel.On(parent);

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!Working) return;
            try { Pulse(); }
            catch (Exception e) { OtherMods.Once("angelmercy", "Mercy Beacon failed: " + e.Message); }
        }

        [JBFramework.KitTransient("scratch list of one pulse, empty between pulses")] readonly List<Pawn> buf = new List<Pawn>();

        /// <summary>One pass: every hostile pawn in range gets this pass's share of the hourly healing.</summary>
        public void Pulse()
        {
            var m = AngelHomeModule.Instance;
            Faction player = Faction.OfPlayerSilentFail;
            if (m == null || player == null) return;
            float pool = HpPerHour * Interval / 2500f;
            float r2 = Radius * Radius;
            bool revive = Tier >= 3 && m.mercyRevive;
            buf.Clear();
            buf.AddRange(parent.Map.mapPawns.AllPawnsSpawned);
            for (int i = 0; i < buf.Count; i++)
            {
                Pawn p = buf[i];
                if (p == null || p.Dead || p.health?.hediffSet == null) continue;
                if ((p.Position - parent.Position).LengthHorizontalSquared > r2) continue;
                if (!p.HostileTo(player) || p.IsPrisoner) continue;
                HealPawn(p, revive && p.Downed ? pool * ReviveBoost : pool);
            }
            buf.Clear();
        }

        /// <summary>Spends <paramref name="pool"/> hit points on the pawn's wounds (largest first), and a sliver on blood loss.</summary>
        public static float HealPawn(Pawn p, float pool)
        {
            float start = pool;
            var hs = p.health.hediffSet.hediffs;
            for (int guard = 0; guard < 64 && pool > 0.0001f; guard++)
            {
                Hediff_Injury best = null;
                for (int i = 0; i < hs.Count; i++)
                    if (hs[i] is Hediff_Injury inj && !inj.IsPermanent() && (best == null || inj.Severity > best.Severity)) best = inj;
                if (best == null) break;
                float take = Mathf.Min(pool, best.Severity);
                best.Heal(take);
                pool -= take;
                if (best.Severity <= 0.01f) p.health.RemoveHediff(best);
            }
            Hediff blood = p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
            if (blood != null) { blood.Severity -= start * 0.02f; if (blood.Severity <= 0.001f) p.health.RemoveHediff(blood); }
            return start - pool;
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (AngelHomeModule.Instance != null) GenDraw.DrawRadiusRing(parent.Position, Radius);
        }

        public override string CompInspectStringExtra()
        {
            if (AngelHomeModule.Instance == null) return null;
            string s = AngelHomeModule.Fmt("DNDM_AngelHome_Inspect_Mercy", DNDMText.Dec(HpPerHour, "0.#"), DNDMText.Dec(Radius, "0.#"));
            return s + DNDMAngel.OffSuffix(parent);
        }
    }
}
