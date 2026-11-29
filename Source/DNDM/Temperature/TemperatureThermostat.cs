using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Which direction a thermostat device is allowed to push the room temperature (when strict mode is off).</summary>
    public enum ThermostatMode { Both, HeatOnly, CoolOnly }

    /// <summary>Live settings of the Temperature module, read by the comps (plain statics, no lookups in the tick).</summary>
    public static class TempRuntime
    {
        public const float MinTemp = -273.15f;
        public const float MaxTemp = 1000f;
        /// <summary>Ticks between two thermostat passes. 120 matches the vanilla room equalisation (see MapComponent).</summary>
        public static int interval = 120;
        /// <summary>0 = only the room the device stands in, 1 = also the rooms behind its doors.</summary>
        public static int reach = 0;
        /// <summary>true: every device forces its exact temperature (heaters also cool, coolers also heat).</summary>
        public static bool strict = true;
        /// <summary>true: powered devices only work while connected to a powered grid.</summary>
        public static bool requirePower = false;
        /// <summary>true (2.2): the devices of one room add up (each adds its target minus <see cref="neutral"/>); false: the last one wins.</summary>
        public static bool stack = true;
        /// <summary>The room temperature a device adds nothing to (°C).</summary>
        public static float neutral = 21f;
        /// <summary>Highest room temperature the devices may reach; 1000 is the game's own limit (anything above needs the setter patch).</summary>
        public static float capHot = 2000f;
        /// <summary>The highest temperature a room can have right now.</summary>
        public static float MaxRoom => Mathf.Max(MaxTemp, capHot);
    }

    /// <summary>
    /// The game clamps every room temperature to -273.15 .. 1000 °C. With "Highest room temperature" above 1000 the clamp's upper end is
    /// ours (only while the Temperature area works, so nothing else in the game changes).
    /// </summary>
    [HarmonyPatch]
    static class Patch_RoomTempCap
    {
        static readonly AccessTools.FieldRef<RoomTempTracker, float> temp = AccessTools.FieldRefAccess<RoomTempTracker, float>("temperatureInt");
        static System.Reflection.MethodBase TargetMethod() => AccessTools.PropertySetter(typeof(RoomTempTracker), nameof(RoomTempTracker.Temperature));

        static bool Prefix(RoomTempTracker __instance, float value)
        {
            if (TempRuntime.capHot <= TempRuntime.MaxTemp || !DNDMAreas.Works("Temperature")) return true;
            temp(__instance) = Mathf.Clamp(value, TempRuntime.MinTemp, TempRuntime.capHot);
            return false;
        }
    }

    public class CompProperties_DNDMThermostat : CompProperties
    {
        /// <summary>Settings key resolved by the Temperature module (Campfire, Cooler1..3, Hellfire, Freezer, Ultimate).</summary>
        public string settingKey;
        /// <summary>Direction used when strict mode is off.</summary>
        public ThermostatMode mode = ThermostatMode.Both;
        /// <summary>Multiplier on the "power per device" setting (only used when power is required).</summary>
        public float powerFactor = 1f;
        /// <summary>Written by TemperatureModule.Apply(): the target from the settings. Not loaded from XML.</summary>
        [Unsaved(false)] public float runtimeTarget = 21f;

        public CompProperties_DNDMThermostat()
        {
            compClass = typeof(CompDNDMThermostat);
        }
    }

    /// <summary>
    /// Sets the temperature of the room the building stands in directly to the target (no heating-power maths, so the room
    /// size does not matter). Driven by <see cref="DNDM.Thermostats"/> instead of a per-building ticker.
    /// Rooms that count as outdoors are skipped: their temperature is overwritten by the weather every equalisation anyway.
    /// </summary>
    public class CompDNDMThermostat : ThingComp
    {
        public enum Status { Ok, Off, NoPower, NoRoom, Outdoors }

        const float WarnHigh = 55f;
        const float WarnLow = -25f;
        /// <summary>Above this room temperature vanilla starts igniting flammable things on its own (SteadyEnvironmentEffects).</summary>
        public const float AutoIgnition = 240f;

        CompTempControl tempControl;
        CompPowerTrader trader;
        CompFlickable flick;
        static readonly List<Room> scratch = new List<Room>(32);

        public CompProperties_DNDMThermostat Props => (CompProperties_DNDMThermostat)props;

        /// <summary>User-set value (Ultimate unit, via CompTempControl) or the setting for this device kind.</summary>
        public float Target
        {
            get
            {
                float t = tempControl != null ? tempControl.TargetTemperature : Props.runtimeTarget;
                return Mathf.Clamp(t, TempRuntime.MinTemp, TempRuntime.MaxTemp);
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            tempControl = parent.GetComp<CompTempControl>();
            trader = parent.GetComp<CompPowerTrader>();
            flick = parent.GetComp<CompFlickable>();
            DNDMMaps.Thermostats(parent.Map)?.Register(this);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            DNDMMaps.Thermostats(map)?.Unregister(this);
        }

        public Status GetStatus(out Room room)
        {
            room = null;
            if (!parent.Spawned) return Status.NoRoom;
            if (flick != null && !flick.SwitchIsOn) return Status.Off;
            if (TempRuntime.requirePower && trader != null && !trader.PowerOn) return Status.NoPower;
            room = parent.GetRoom();
            if (room == null || room.Dereferenced) { room = null; return Status.NoRoom; }
            if (room.UsesOutdoorTemperature) return Status.Outdoors;
            return Status.Ok;
        }

        /// <summary>One thermostat pass. Called by the map component every <see cref="TempRuntime.interval"/> ticks; allocation free.</summary>
        public void DoWork()
        {
            Room room;
            if (GetStatus(out room) != Status.Ok) return;
            float target = Target;
            ThermostatMode mode = TempRuntime.strict ? ThermostatMode.Both : Props.mode;
            SetRoom(room, target, mode);
            if (TempRuntime.reach > 0)
            {
                CollectNeighbours(room);
                for (int n = 0; n < scratch.Count; n++) SetRoom(scratch[n], target, mode);
                scratch.Clear();
            }
        }

        /// <summary>
        /// Stacking pass (2.2): adds what this device contributes (its target minus the neutral temperature) to its room, and to the rooms
        /// behind its doors with "reach". Allocation free (the accumulator is the map's).
        /// </summary>
        public void Contribute(Thermostats acc)
        {
            Room room;
            if (GetStatus(out room) != Status.Ok) return;
            float delta = Target - TempRuntime.neutral;
            ThermostatMode mode = TempRuntime.strict ? ThermostatMode.Both : Props.mode;
            if (mode == ThermostatMode.HeatOnly && delta <= 0f) return;
            if (mode == ThermostatMode.CoolOnly && delta >= 0f) return;
            acc.Add(room, delta, mode);
            if (TempRuntime.reach > 0)
            {
                CollectNeighbours(room);
                for (int n = 0; n < scratch.Count; n++) acc.Add(scratch[n], delta, mode);
                scratch.Clear();
            }
        }

        static void SetRoom(Room r, float target, ThermostatMode mode)
        {
            if (r == null || r.Dereferenced || r.UsesOutdoorTemperature) return;
            float cur = r.Temperature;
            if (mode == ThermostatMode.HeatOnly && cur >= target) return;
            if (mode == ThermostatMode.CoolOnly && cur <= target) return;
            r.Temperature = target;
        }

        static void AddUnique(Room r)
        {
            if (r != null && scratch.Count < 32 && !scratch.Contains(r)) scratch.Add(r);
        }

        /// <summary>The rooms behind this room's doors (and the doorway rooms themselves). Capped at 32 rooms.</summary>
        static void CollectNeighbours(Room room)
        {
            scratch.Clear();
            List<District> districts = room.Districts;
            for (int d = 0; d < districts.Count; d++)
            {
                List<Region> regions = districts[d].Regions;
                for (int i = 0; i < regions.Count; i++)
                {
                    Region reg = regions[i];
                    List<RegionLink> links = reg.links;
                    for (int k = 0; k < links.Count; k++)
                    {
                        Region other = links[k].GetOtherRegion(reg);
                        if (other == null) continue;
                        Room otherRoom = other.Room;
                        if (otherRoom == null || otherRoom == room) continue;
                        AddUnique(otherRoom);
                        if (other.IsDoorway)
                        {
                            List<RegionLink> far = other.links;
                            for (int j = 0; j < far.Count; j++)
                            {
                                Region beyond = far[j].GetOtherRegion(other);
                                Room beyondRoom = beyond?.Room;
                                if (beyondRoom != null && beyondRoom != room) AddUnique(beyondRoom);
                            }
                        }
                    }
                }
            }
        }

        public override string CompInspectStringExtra()
        {
            var sb = new StringBuilder();
            float target = Target;
            sb.Append("DNDM_Temp_Insp_Target".Translate(target.ToStringTemperature("F0")).ToString());
            if (!TempRuntime.strict)
            {
                if (Props.mode == ThermostatMode.HeatOnly) sb.Append(" ").Append("DNDM_Temp_Insp_HeatOnly".Translate().ToString());
                else if (Props.mode == ThermostatMode.CoolOnly) sb.Append(" ").Append("DNDM_Temp_Insp_CoolOnly".Translate().ToString());
            }
            Room room;
            switch (GetStatus(out room))
            {
                case Status.Off: sb.AppendLine().Append("DNDM_Temp_Insp_Off".Translate().ToString()); break;
                case Status.NoPower: sb.AppendLine().Append("DNDM_Temp_Insp_NoPower".Translate().ToString()); break;
                case Status.NoRoom: sb.AppendLine().Append("DNDM_Temp_Insp_NoRoom".Translate().ToString()); break;
                case Status.Outdoors: sb.AppendLine().Append("DNDM_Temp_Insp_Outdoors".Translate().ToString()); break;
            }
            if (target > WarnHigh || target < WarnLow)
                sb.AppendLine().Append("DNDM_Temp_Insp_Warn".Translate().ToString());
            if (TempRuntime.stack)
                sb.AppendLine().Append("DNDM_Temp_Insp_Adds".Translate(DNDMText.Dec(target - TempRuntime.neutral, "+0.#;-0.#;0"), TempRuntime.neutral.ToStringTemperature("F0")).ToString());
            float shown = target;
            if (TempRuntime.stack && parent.Spawned)
            {
                if (GetStatus(out room) == Status.Ok && DNDMMaps.Thermostats(parent.Map)?.TotalFor(room, out float total, out int n) == true && n >= 2)
                {
                    sb.AppendLine().Append("DNDM_Temp_Insp_Total".Translate(total.ToStringTemperature("F0"), n, TempRuntime.MaxRoom.ToStringTemperature("F0")).ToString());
                    shown = Mathf.Max(shown, total);
                }
            }
            if (shown > AutoIgnition)
                sb.AppendLine().Append("DNDM_Temp_Insp_Fire".Translate().ToString());
            return sb.ToString();
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra()) yield return g;
            if (tempControl != null && parent.Faction == Faction.OfPlayer)
            {
                var cmd = new Command_Action();
                cmd.defaultLabel = "DNDM_Temp_Gizmo_Set".Translate().ToString();
                cmd.defaultDesc = "DNDM_Temp_Gizmo_SetDesc".Translate().ToString();
                cmd.icon = ContentFinder<Texture2D>.Get("UI/Commands/TempRaise");
                cmd.action = delegate
                {
                    Find.WindowStack.Add(new Dialog_Slider(
                        (int v) => "DNDM_Temp_SliderText".Translate(((float)v).ToStringTemperature("F0")).ToString()
                                   + (v > WarnHigh || v < WarnLow ? " " + "DNDM_Temp_SliderLethal".Translate().ToString() : ""),
                        -273, 1000,
                        (int v) => { tempControl.TargetTemperature = Mathf.Clamp((float)v, TempRuntime.MinTemp, TempRuntime.MaxTemp); },
                        Mathf.RoundToInt(tempControl.TargetTemperature)));
                };
                yield return cmd;
            }
        }
    }

    /// <summary>The map component of saves made before 2.0's save support (it held nothing). Kept so they load; never written again.</summary>
    public class MapComponent_DNDMThermostats : MapComponent
    {
        public MapComponent_DNDMThermostats(Map map) : base(map) { }
    }

    /// <summary>Drives all thermostat comps of one map from a single tick hook (no ticker on the buildings themselves). One per map (<see cref="DNDMMaps"/>).</summary>
    public sealed class Thermostats
    {
        readonly List<CompDNDMThermostat> comps = new List<CompDNDMThermostat>();

        struct Acc { public float sum; public int n; public bool allHeat, allCool; }
        readonly Dictionary<Room, Acc> acc = new Dictionary<Room, Acc>();
        readonly Dictionary<Room, (float total, int n)> totals = new Dictionary<Room, (float, int)>();

        /// <summary>One device's contribution to a room (stacking pass).</summary>
        public void Add(Room room, float delta, ThermostatMode mode)
        {
            if (room == null || room.Dereferenced || room.UsesOutdoorTemperature) return;
            if (!acc.TryGetValue(room, out var a)) a = new Acc { allHeat = true, allCool = true };
            a.sum += delta;
            a.n++;
            if (mode != ThermostatMode.HeatOnly) a.allHeat = false;
            if (mode != ThermostatMode.CoolOnly) a.allCool = false;
            acc[room] = a;
        }

        /// <summary>The temperature the devices of the last pass set for a room and how many of them there were.</summary>
        public bool TotalFor(Room room, out float total, out int n)
        {
            total = 0f; n = 0;
            if (room == null || !totals.TryGetValue(room, out var t)) return false;
            total = t.total; n = t.n;
            return true;
        }

        public void Register(CompDNDMThermostat c)
        {
            if (!comps.Contains(c)) comps.Add(c);
        }

        public void Unregister(CompDNDMThermostat c)
        {
            comps.Remove(c);
        }

        public void Tick()
        {
            if (comps.Count == 0) return;
            int interval = TempRuntime.interval;
            if (interval < 1) interval = 1;
            // Vanilla equalises room temperatures at ticks % 120 == 7 (MapTemperature). With the default interval of 120 we
            // run one tick later, so the room sits at the target for the other 119 ticks.
            if ((Find.TickManager.TicksGame - 8) % interval != 0) return;
            Pass();
        }

        /// <summary>One thermostat pass now (the tick calls it on schedule; tests call it directly).</summary>
        public void Pass()
        {
            if (comps.Count == 0) return;
            if (TempRuntime.stack) { StackPass(); return; }
            for (int i = 0; i < comps.Count; i++)
            {
                CompDNDMThermostat c = comps[i];
                if (c.parent.Spawned && !(DNDMAreas.OffStopsStanding && DNDMAreas.Stopped(c.parent))) c.DoWork();
            }
        }

        /// <summary>
        /// Stacking pass: every working device adds (target - neutral) to its room; the room is set to neutral + the sum, within -273.15 and
        /// the highest room temperature. One device = exactly its target, as before. Devices that only heat (or only cool, strict mode off)
        /// never pull a room the other way.
        /// </summary>
        void StackPass()
        {
            acc.Clear();
            for (int i = 0; i < comps.Count; i++)
            {
                CompDNDMThermostat c = comps[i];
                if (c.parent.Spawned && !(DNDMAreas.OffStopsStanding && DNDMAreas.Stopped(c.parent))) c.Contribute(this);
            }
            totals.Clear();
            float neutral = TempRuntime.neutral;
            foreach (var kv in acc)
            {
                Room r = kv.Key;
                if (r.Dereferenced || r.UsesOutdoorTemperature) continue;
                Acc a = kv.Value;
                float want = Mathf.Clamp(neutral + a.sum, TempRuntime.MinTemp, TempRuntime.MaxRoom);
                totals[r] = (want, a.n);
                if (!TempRuntime.strict)
                {
                    float cur = r.Temperature;
                    if (a.allHeat && cur >= want) continue;
                    if (a.allCool && cur <= want) continue;
                }
                r.Temperature = want;
            }
            acc.Clear();
        }
    }

    /// <summary>Power trader that stays silent in the inspect pane while the "needs power" setting is off.</summary>
    public class CompDNDMPowerTrader : CompPowerTrader
    {
        public override string CompInspectStringExtra()
        {
            if (!TempRuntime.requirePower) return null;
            return base.CompInspectStringExtra();
        }
    }

    /// <summary>CompTempControl whose inspect string is left to the thermostat comp (it shows target, state and warnings).</summary>
    public class CompDNDMTempControl : CompTempControl
    {
        public override string CompInspectStringExtra() => null;
    }

    /// <summary>Fire overlay that goes out when the building is switched off.</summary>
    public class CompDNDMTempFireOverlay : CompFireOverlay
    {
        CompFlickable flick;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            flick = parent.GetComp<CompFlickable>();
        }

        public override void PostDraw()
        {
            // Cached flickable instead of FlickUtility.WantsToBeOn: PostDraw runs every frame.
            if (flick != null && !flick.SwitchIsOn) return;
            base.PostDraw();
        }
    }
}
