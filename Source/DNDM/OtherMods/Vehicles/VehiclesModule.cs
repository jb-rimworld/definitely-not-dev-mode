using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's things for Vehicle Framework" (area id "Vehicles", only when Vehicle Framework is active; defs in
    /// Areas/Vehicles, LoadFolders IfModActive="SmashPhil.VehicleFramework"). Covers every vehicle built on it (Vanilla
    /// Vehicles Expanded and the rest).
    /// One family: Devil's Motor Pool (whole map). Every 250 ticks every spawned player vehicle (class
    /// <c>Vehicles.VehiclePawn</c>) on its map gets a full tank and every component back to full health.
    /// Verified against Vehicle Framework 1.7 (Workshop 3014915404, updated 2026-11-18; Vehicles.dll decompiled).
    /// </summary>
    public sealed class VehiclesModule : DNDMModule
    {
        public const string PackageId = "SmashPhil.VehicleFramework";
        public static VehiclesModule Instance;

        public override string Id => "Vehicles";
        public override int Order => 1160;
        public override bool Available => OtherMods.Active(PackageId);
        public override int ArchitectSection => OtherMods.Section;

        /// <summary>Fill the fuel tank of every vehicle on the map.</summary>
        public bool refuel = true;
        /// <summary>Repair every vehicle component to full health.</summary>
        public bool repair = true;

        public VehiclesModule() { Instance = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref refuel, "Vehicles_refuel", true);
            Scribe_Values.Look(ref repair, "Vehicles_repair", true);
        }

        public override void OnDefsLoaded() => VehiclesBridge.Init();
    }

    /// <summary>
    /// Guarded reflection into Vehicle Framework 1.7: <c>VehiclePawn.statHandler</c> (VehicleStatHandler: field
    /// <c>components</c>, method <c>MarkAllDirty()</c>), <c>VehicleComponent.Health</c> / <c>MaxHealth</c> /
    /// <c>SetHealth(float)</c>, <c>CompFueledTravel.Fuel</c> / <c>FuelCapacity</c> / <c>Refuel(float)</c>.
    /// </summary>
    public static class VehiclesBridge
    {
        public static bool Ok { get; private set; }
        public static Type tVehicle;
        static Type tFuelComp;
        static FieldInfo fStat, fComps;
        static PropertyInfo pHealth, pMax, pFuel, pCap;
        static MethodInfo mSetHealth, mDirty, mRefuel;

        public static void Init()
        {
            try
            {
                tVehicle = AccessTools.TypeByName("Vehicles.VehiclePawn");
                var tStat = AccessTools.TypeByName("Vehicles.VehicleStatHandler");
                var tComp = AccessTools.TypeByName("Vehicles.VehicleComponent");
                tFuelComp = AccessTools.TypeByName("Vehicles.CompFueledTravel");
                if (tVehicle == null || tStat == null || tComp == null || tFuelComp == null) { Fail("types not found"); return; }
                fStat = AccessTools.Field(tVehicle, "statHandler");
                fComps = AccessTools.Field(tStat, "components");
                mDirty = AccessTools.Method(tStat, "MarkAllDirty");
                pHealth = AccessTools.Property(tComp, "Health");
                pMax = AccessTools.Property(tComp, "MaxHealth");
                mSetHealth = AccessTools.Method(tComp, "SetHealth", new[] { typeof(float) });
                pFuel = AccessTools.Property(tFuelComp, "Fuel");
                pCap = AccessTools.Property(tFuelComp, "FuelCapacity");
                mRefuel = AccessTools.Method(tFuelComp, "Refuel", new[] { typeof(float) });
                if (fStat == null || fComps == null || mDirty == null || pHealth == null || pMax == null || mSetHealth == null || pFuel == null || pCap == null || mRefuel == null)
                { Fail("members not found"); return; }
                Ok = true;
                DNDMLog.Msg("Vehicle Framework bridge ready (Devil's Motor Pool).");
            }
            catch (Exception e) { Fail(e.Message); }
        }

        static void Fail(string why)
        {
            Ok = false;
            OtherMods.Once("vfbridge", "Vehicle Framework not reachable (" + why + "); Devil's Motor Pools stay idle. Probably a Vehicle Framework update: tell the author.");
        }

        /// <summary>Tops up the fuel; true when something was added.</summary>
        public static bool Refuel(ThingWithComps v)
        {
            var comps = v.AllComps;
            bool did = false;
            for (int i = 0; i < comps.Count; i++)
            {
                var c = comps[i];
                if (!tFuelComp.IsInstanceOfType(c)) continue;
                float missing = (float)pCap.GetValue(c) - (float)pFuel.GetValue(c);
                if (missing > 0.01f) { mRefuel.Invoke(c, new object[] { missing }); did = true; }
            }
            return did;
        }

        /// <summary>Every component to full health; true when something was repaired.</summary>
        public static bool Repair(Thing v)
        {
            object stat = fStat.GetValue(v);
            if (stat == null || !(fComps.GetValue(stat) is IList comps)) return false;
            bool did = false;
            for (int i = 0; i < comps.Count; i++)
            {
                var c = comps[i];
                if (c == null) continue;
                float max = (float)pMax.GetValue(c);
                if ((float)pHealth.GetValue(c) < max) { mSetHealth.Invoke(c, new object[] { max }); did = true; }
            }
            if (did) mDirty.Invoke(stat, null);
            return did;
        }
    }

    public class CompProperties_DevilsMotorPool : CompProperties
    {
        public CompProperties_DevilsMotorPool() { compClass = typeof(CompDevilsMotorPool); }
    }

    public class CompDevilsMotorPool : ThingComp
    {
        int count;
        bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !VehiclesBridge.Ok || !SwitchedOn) return;
            var m = VehiclesModule.Instance;
            int n = 0;
            foreach (var p in new System.Collections.Generic.List<Pawn>(parent.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)))
            {
                if (!VehiclesBridge.tVehicle.IsInstanceOfType(p) || p.Dead) continue;
                n++;
                try
                {
                    if (m == null || m.refuel) VehiclesBridge.Refuel(p);
                    if (m == null || m.repair) VehiclesBridge.Repair(p);
                }
                catch (Exception e) { OtherMods.Once("vfpool", "Devil's Motor Pool could not service " + p + ": " + e.Message); }
            }
            count = n;
        }

        public override string CompInspectStringExtra()
        {
            if (!VehiclesBridge.Ok) return "DNDM_Vehicles_NoBridge".Translate();
            if (!SwitchedOn) return null;
            return "DNDM_Vehicles_Status".Translate(count);
        }
    }
}
