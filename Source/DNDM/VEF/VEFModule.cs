using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's things for Vanilla Expanded Framework" (area id "VEF", only when VEF is active; defs in Areas/VEF, loaded by
    /// LoadFolders IfModActive="OskarPotocki.VanillaFactionsExpanded.Core").
    /// Families: "Tap" (Devil's Tap: feeds every VEF pipe network it touches, any resource) and "Totem" (Devil's War Totem
    /// Mk. I-III: VEF combat/mood stats through a hediff, plain stat defs, no code in VEF touched).
    /// The tap reaches VEF's PipeSystem only through <see cref="PipeBridge"/> (reflection, fails soft with one log line).
    /// </summary>
    public sealed class VEFModule : DNDMModule
    {
        public const string PackageId = "OskarPotocki.VanillaFactionsExpanded.Core";
        public static VEFModule Instance;

        public override string Id => "VEF";
        public override int Order => 1100;
        public override bool Available => OtherMods.Active(PackageId);
        public override int ArchitectSection => OtherMods.Section;

        // ---------------- settings (plain fields; the shared settings kit draws them) ----------------
        /// <summary>Family switch: Devil's Tap visible in the architect.</summary>
        public bool tapOn = true;
        /// <summary>Family switch: Devil's War Totem Mk. I-III visible in the architect.</summary>
        public bool totemOn = true;
        /// <summary>Extra units a day a tap pushes on top of what the network needs right now (lets processors, overflow
        /// and freshly built consumers start). 0 = only exactly what is needed.</summary>
        public float tapSurplusPerDay = 6000f;
        /// <summary>Also fill "thing converters" (buildings that turn the resource back into items). On = endless items.</summary>
        public bool tapFeedsConverters = true;

        public VEFModule() { Instance = this; }

        public override string SubAreaOf(Def d)
        {
            if (d?.defName == null) return null;
            if (d.defName.StartsWith("DNDM_VEF_Tap")) return "Tap";
            if (d.defName.StartsWith("DNDM_VEF_Totem")) return "Totem";
            return null;
        }

        public override bool SubAreaOn(string sub) => sub == "Tap" ? tapOn : sub == "Totem" ? totemOn : true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref tapOn, "VEF_on_Tap", true);
            Scribe_Values.Look(ref totemOn, "VEF_on_Totem", true);
            Scribe_Values.Look(ref tapSurplusPerDay, "VEF_tapSurplusPerDay", 6000f);
            Scribe_Values.Look(ref tapFeedsConverters, "VEF_tapFeedsConverters", true);
            tapSurplusPerDay = Mathf.Clamp(tapSurplusPerDay, 0f, 1000000f);
        }

        public override void OnDefsLoaded() => PipeBridge.Init();
    }

    /// <summary>
    /// Guarded reflection into VEF's PipeSystem (verified against VEF 1.7 PipeSystem.dll of 2026-11-21, Workshop 2023507013
    /// updated 2026-11-20). PipeNetManager (MapComponent) holds <c>pipeNets</c>; every net ticks every 100 game ticks
    /// (PipeNetManager.PipeNetTickInterval) and in <c>PipeNet.PipeSystemTick</c> adds <c>ExtraProductionThisTick</c> to its
    /// production, then resets it to 0. Setting that public property once per net cycle is the supported way for an outside
    /// producer to push resource into a net.
    /// </summary>
    public static class PipeBridge
    {
        public static bool Ok { get; private set; }
        static Type tManager, tNet, tTrader;
        static FieldInfo fPipeNets, fGrid, fDef, fReceiversOff;
        static PropertyInfo pNextTick, pExtraProd, pExtraCons, pCons, pProd, pCap, pRefill, pConv, pTraderCons;
        static FieldInfo fResource, fResName;

        public static void Init()
        {
            try
            {
                tManager = AccessTools.TypeByName("PipeSystem.PipeNetManager");
                tNet = AccessTools.TypeByName("PipeSystem.PipeNet");
                tTrader = AccessTools.TypeByName("PipeSystem.CompResourceTrader");
                var tDef = AccessTools.TypeByName("PipeSystem.PipeNetDef");
                var tRes = AccessTools.TypeByName("PipeSystem.Resource");
                if (tManager == null || tNet == null || tTrader == null || tDef == null) { Fail("PipeSystem types not found"); return; }
                fPipeNets = AccessTools.Field(tManager, "pipeNets");
                fGrid = AccessTools.Field(tNet, "networkGrid");
                fDef = AccessTools.Field(tNet, "def");
                fReceiversOff = AccessTools.Field(tNet, "receiversOff");
                pNextTick = AccessTools.Property(tNet, "NextTick");
                pExtraProd = AccessTools.Property(tNet, "ExtraProductionThisTick");
                pExtraCons = AccessTools.Property(tNet, "ExtraConsumptionThisTick");
                pCons = AccessTools.Property(tNet, "Consumption");
                pProd = AccessTools.Property(tNet, "Production");
                pCap = AccessTools.Property(tNet, "AvailableCapacity");
                pRefill = AccessTools.Property(tNet, "RefillableAmount");
                pConv = AccessTools.Property(tNet, "ThingConvertersMaxOutput");
                pTraderCons = AccessTools.Property(tTrader, "Consumption");
                fResource = AccessTools.Field(tDef, "resource");
                fResName = tRes != null ? AccessTools.Field(tRes, "name") : null;
                if (fPipeNets == null || fGrid == null || fDef == null || pNextTick == null || pExtraProd?.GetSetMethod() == null || pCons == null || pProd == null || pCap == null)
                { Fail("PipeSystem members not found"); return; }
                Ok = true;
                DNDMLog.Msg("VEF pipe bridge ready (Devil's Tap).");
            }
            catch (Exception e) { Fail(e.Message); }
        }

        static void Fail(string why)
        {
            Ok = false;
            OtherMods.Once("pipebridge", "VEF pipe networks not reachable (" + why + "); Devil's Taps stay idle. Probably a VEF update: tell the author.");
        }

        static float F(PropertyInfo p, object o) => p == null ? 0f : (float)p.GetValue(o);

        /// <summary>All pipe nets of the map that have a cell in <paramref name="cells"/>.</summary>
        public static void NetsTouching(Map map, IEnumerable<IntVec3> cells, List<object> into)
        {
            into.Clear();
            if (!Ok || map == null) return;
            try
            {
                var mgr = map.GetComponent(tManager);
                if (mgr == null) return;
                if (!(fPipeNets.GetValue(mgr) is System.Collections.IList nets)) return;
                foreach (var cell in cells)
                {
                    if (!cell.InBounds(map)) continue;
                    for (int i = 0; i < nets.Count; i++)
                    {
                        object net = nets[i];
                        if (net == null || into.Contains(net)) continue;
                        if (fGrid.GetValue(net) is BoolGrid g && g[cell]) into.Add(net);
                    }
                }
            }
            catch (Exception e) { Fail(e.Message); into.Clear(); }
        }

        public static int NextTick(object net) => (int)pNextTick.GetValue(net);

        public static string Label(object net)
        {
            try
            {
                var def = fDef.GetValue(net) as Def;
                object res = def != null && fResource != null ? fResource.GetValue(def) : null;
                string n = res != null && fResName != null ? fResName.GetValue(res) as string : null;
                return !n.NullOrEmpty() ? n : def?.label ?? def?.defName ?? "?";
            }
            catch (Exception) { return "?"; }
        }

        /// <summary>
        /// Units one net still needs this cycle: its deficit (consumption incl. extra minus production incl. extra), free storage,
        /// fuel its refillables lack, what switched-off consumers would draw, optionally what thing converters could take, plus
        /// <paramref name="surplus"/>.
        /// </summary>
        public static float Need(object net, float surplus, bool converters)
        {
            float need = F(pCons, net) + F(pExtraCons, net) - F(pProd, net) - F(pExtraProd, net);
            if (need < 0f) need = 0f;
            need += F(pCap, net) + F(pRefill, net);
            if (converters) need += F(pConv, net);
            if (fReceiversOff?.GetValue(net) is System.Collections.IList off && pTraderCons != null)
                for (int i = 0; i < off.Count; i++)
                    if (off[i] != null) { float c = (float)pTraderCons.GetValue(off[i]); if (c > 0f) need += c; }
            return need + surplus;
        }

        public static void AddProduction(object net, float amount)
        {
            pExtraProd.SetValue(net, F(pExtraProd, net) + amount);
        }
    }

    /// <summary>
    /// Devil's Tap: every 25 ticks looks for VEF pipe nets on its own cell and the four cells next to it, and once per net cycle
    /// (100 ticks) adds exactly what each net still needs as production (<see cref="PipeBridge.Need"/>). Several taps on one
    /// net feed it once per cycle in total. Flick switch = on/off.
    /// </summary>
    public class CompProperties_DevilsTap : CompProperties
    {
        public CompProperties_DevilsTap() { compClass = typeof(CompDevilsTap); }
    }

    public class CompDevilsTap : ThingComp
    {
        /// <summary>net -> the NextTick value it was last fed for (shared by all taps, weak so dead nets vanish).</summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, StrongBox> fed = new System.Runtime.CompilerServices.ConditionalWeakTable<object, StrongBox>();
        sealed class StrongBox { public int v = int.MinValue; }

        readonly List<object> nets = new List<object>();
        List<IntVec3> cells;
        float lastDay;

        bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        List<IntVec3> Cells()
        {
            if (cells == null)
            {
                cells = parent.OccupiedRect().Cells.ToList();
                cells.AddRange(GenAdj.CellsAdjacentCardinal(parent));
            }
            return cells;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad) { base.PostSpawnSetup(respawningAfterLoad); cells = null; }

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.IsHashIntervalTick(25) || !parent.Spawned || !PipeBridge.Ok || !SwitchedOn) return;
            var m = VEFModule.Instance;
            float surplus = m != null ? m.tapSurplusPerDay * 100f / 60000f : 10f;
            bool conv = m == null || m.tapFeedsConverters;
            PipeBridge.NetsTouching(parent.Map, Cells(), nets);
            float sum = 0f;
            for (int i = 0; i < nets.Count; i++)
            {
                object net = nets[i];
                try
                {
                    int next = PipeBridge.NextTick(net);
                    var box = fed.GetOrCreateValue(net);
                    if (box.v == next) continue;
                    box.v = next;
                    float a = PipeBridge.Need(net, surplus, conv);
                    if (a > 0f) { PipeBridge.AddProduction(net, a); sum += a; }
                }
                catch (Exception e) { OtherMods.Once("tap", "Devil's Tap could not feed a pipe network: " + e.Message); }
            }
            if (sum > 0f) lastDay = sum * 600f; // per 100-tick cycle -> per day (shown only as a hint)
        }

        public override string CompInspectStringExtra()
        {
            if (!PipeBridge.Ok) return "DNDM_VEF_TapNoBridge".Translate();
            if (!parent.Spawned) return null;
            if (nets.Count == 0) PipeBridge.NetsTouching(parent.Map, Cells(), nets);
            if (nets.Count == 0) return "DNDM_VEF_TapNoNet".Translate();
            string names = string.Join(", ", nets.Select(PipeBridge.Label).Distinct());
            return "DNDM_VEF_TapFeeding".Translate(names, lastDay.ToString("0"));
        }
    }
}
