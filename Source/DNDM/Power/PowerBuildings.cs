using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Devil's battery. Derives from the vanilla Building_Battery (so "is Building_Battery" checks, e.g. Alert_NeedBatteries, keep
    /// working and the fill bar is the vanilla one) but never explodes: the def does not tick (tickerType Never, so no wick countdown
    /// and no per-tick self-discharge), and the wick that a flame hit would start is cleared right away.
    /// </summary>
    public class Building_DNDMBattery : Building_Battery
    {
        static readonly AccessTools.FieldRef<Building_Battery, int> TicksToExplode = Make();
        static AccessTools.FieldRef<Building_Battery, int> Make()
        {
            try { return AccessTools.FieldRefAccess<Building_Battery, int>("ticksToExplode"); }
            catch (Exception e) { DNDMLog.Warn("Power: Building_Battery.ticksToExplode not found, burning-wick overlay can stay on: " + e.Message); return null; }
        }

        public override void PostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            // Vanilla only lights the wick when ticksToExplode == 0. A non-zero sentinel during the base call skips it entirely,
            // so the hiss sustainer is never started either (clearing it afterwards would leave a short hiss).
            if (TicksToExplode != null) TicksToExplode(this) = -1;
            try { base.PostApplyDamage(dinfo, totalDamageDealt); }
            finally { if (TicksToExplode != null) TicksToExplode(this) = 0; }
        }

        static string selfDischargeTag;

        /// <summary>The vanilla battery comp always prints "Self-discharging: 5 W"; ours does not tick, so drop that line.</summary>
        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            if (string.IsNullOrEmpty(s)) return s;
            if (selfDischargeTag == null) selfDischargeTag = "SelfDischarging".Translate().ToString();
            int idx = s.IndexOf(selfDischargeTag, StringComparison.Ordinal);
            if (idx < 0) return s;
            int end = s.IndexOf('\n', idx);
            return end < 0 ? s.Substring(0, idx).TrimEnd('\n', '\r') : s.Remove(idx, end - idx + 1);
        }
    }

    /// <summary>
    /// ShortCircuitUtility.DoShortCircuit drains EVERY battery of the grid and blows up the culprit conduit with radius up to 14.9
    /// (Flame + Bomb). With 60,000 Wd batteries on the grid that is a pure punishment, so (setting "noShortCircuit", default on) the
    /// incident fizzles on grids that contain Devil's power gear. Rare event, so the patch costs nothing.
    /// </summary>
    [HarmonyPatch]
    static class PowerShortCircuitPatch
    {
        static readonly MethodBase Target = AccessTools.Method(typeof(ShortCircuitUtility), "DoShortCircuit");

        static bool Prepare()
        {
            if (Target == null) DNDMLog.Warn("Power: ShortCircuitUtility.DoShortCircuit not found, short-circuit protection skipped.");
            return Target != null;
        }

        static MethodBase TargetMethod() => Target;

        // __0 instead of the parameter name: robust against renamed parameters (seen on 1.7 elsewhere).
        static bool Prefix(Building __0)
        {
            Building culprit = __0;
            var m = DNDMRegistry.Get<PowerModule>();
            if (m == null || !m.enabled || !m.noShortCircuit || culprit == null) return true;
            PowerNet net = culprit.PowerComp?.PowerNet;
            if (!PowerModule.NetHasDevishGear(net)) return true;
            string key = DNDMMod.Settings == null || DNDMMod.Settings.showFlavor ? "DNDM_Power_ShortCircuitFizzled" : "DNDM_Power_ShortCircuitFizzled_Plain";
            if (culprit.Spawned)
                Messages.Message(key.Translate().ToString(), new TargetInfo(culprit.Position, culprit.Map), MessageTypeDefOf.NeutralEvent, historical: false);
            return false;
        }
    }
}
