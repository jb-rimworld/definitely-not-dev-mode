using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's things for Rimefeller" (area id "Rimefeller", only when Rimefeller is active; defs in Areas/Rimefeller,
    /// LoadFolders IfModActive="Dubwise.Rimefeller").
    /// One family, "Rig" (dropdown "Devil's Oil Rig"): Devil's Wellhead (a Rimefeller crude oil tank) and Devil's Fuel Tank (a
    /// Rimefeller chemfuel tank). Both are Rimefeller's own <c>CompProperties_StorageTank</c> in our def, so they join its pipe
    /// network like any tank; <see cref="CompDevilsBottomlessTank"/> fills them back to the brim every 30 ticks. Crackers,
    /// refineries, fuel power plants and chemfuel siphons on the net draw from them as from any tank.
    /// Verified against Rimefeller 1.7 (Workshop 1321849735, updated 2026-10-22; Rimefeller.dll decompiled).
    /// </summary>
    public sealed class RimefellerModule : DNDMModule
    {
        public const string PackageId = "Dubwise.Rimefeller";
        public static RimefellerModule Instance;

        public override string Id => "Rimefeller";
        public override int Order => 1140;
        public override bool Available => OtherMods.Active(PackageId);
        public override int ArchitectSection => OtherMods.Section;

        /// <summary>Refill interval of the bottomless tanks in ticks (30 = twice a second at speed 1).</summary>
        public int refillTicks = 30;

        public RimefellerModule() { Instance = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref refillTicks, "Rimefeller_refillTicks", 30);
            if (refillTicks < 1) refillTicks = 1;
            if (refillTicks > 2500) refillTicks = 2500;
        }

        public override void OnDefsLoaded() => RimefellerBridge.Init();
    }

    /// <summary>Guarded reflection: <c>Rimefeller.CompStorageTank.Storage</c> (double) and <c>CompProperties_StorageTank.StorageCap</c> (double).</summary>
    public static class RimefellerBridge
    {
        public static bool Ok { get; private set; }
        static Type tTank;
        static FieldInfo fStorage, fCap;

        public static void Init()
        {
            try
            {
                tTank = AccessTools.TypeByName("Rimefeller.CompStorageTank");
                var tProps = AccessTools.TypeByName("Rimefeller.CompProperties_StorageTank");
                if (tTank == null || tProps == null) { Fail("types not found"); return; }
                fStorage = AccessTools.Field(tTank, "Storage");
                fCap = AccessTools.Field(tProps, "StorageCap");
                if (fStorage?.FieldType != typeof(double) || fCap?.FieldType != typeof(double)) { Fail("members not found"); return; }
                Ok = true;
                DNDMLog.Msg("Rimefeller bridge ready (Devil's Oil Rig).");
            }
            catch (Exception e) { Fail(e.Message); }
        }

        static void Fail(string why)
        {
            Ok = false;
            OtherMods.Once("rfbridge", "Rimefeller tanks not reachable (" + why + "); Devil's Wellheads and Fuel Tanks work as plain empty tanks. Probably a Rimefeller update: tell the author.");
        }

        /// <summary>Fills every Rimefeller tank comp of the thing; returns the total capacity.</summary>
        public static double FillAll(ThingWithComps t)
        {
            double cap = 0;
            var comps = t.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                var c = comps[i];
                if (!tTank.IsInstanceOfType(c)) continue;
                double max = (double)fCap.GetValue(c.props);
                cap += max;
                if ((double)fStorage.GetValue(c) < max) fStorage.SetValue(c, max);
            }
            return cap;
        }
    }

    public class CompProperties_DevilsBottomlessTank : CompProperties
    {
        public CompProperties_DevilsBottomlessTank() { compClass = typeof(CompDevilsBottomlessTank); }
    }

    /// <summary>Keeps the Rimefeller tank comps of its building full. Flick switch = stops refilling (the tank then empties normally).</summary>
    public class CompDevilsBottomlessTank : ThingComp
    {
        double cap;
        bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        public override void CompTick()
        {
            base.CompTick();
            int every = RimefellerModule.Instance?.refillTicks ?? 30;
            if (!parent.IsHashIntervalTick(every) || !parent.Spawned || !RimefellerBridge.Ok || !SwitchedOn) return;
            try { cap = RimefellerBridge.FillAll(parent); }
            catch (Exception e) { OtherMods.Once("rftank", "Devil's Oil Rig could not refill: " + e.Message); }
        }

        public override string CompInspectStringExtra()
        {
            if (!RimefellerBridge.Ok) return "DNDM_Rimefeller_NoBridge".Translate();
            if (!SwitchedOn) return null;
            return "DNDM_Rimefeller_Status".Translate(cap.ToString("#,0"), RimefellerModule.Instance?.refillTicks ?? 30);
        }
    }
}
