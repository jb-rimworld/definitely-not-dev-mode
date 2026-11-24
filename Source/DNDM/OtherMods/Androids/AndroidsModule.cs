using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's things for Vanilla Races Expanded - Android" (area id "Androids", only when VRE Android is active; defs in
    /// Areas/Androids, LoadFolders IfModActive="vanillaracesexpanded.android").
    /// One family: Devil's Android Bay (whole map). Every 250 ticks every android of the player on its map (a pawn with VRE's
    /// need <c>VREA_ReactorPower</c>) gets its reactor power and memory space to 100 % (vanilla <see cref="Need.CurLevel"/>;
    /// VRE's own setter writes the reactor), loses neutroloss (<c>VREA_NeutroLoss</c>) and has wounds healed. No reflection:
    /// only VRE's need and hediff defs, looked up by name. Neutroamine for VRE's pipes comes from the VEF area's Devil's Tap.
    /// Verified against VRE Android (Workshop 2975771801, updated 2026-10-14; About lists 1.7, LoadFolders v1.7 loads
    /// 1.6/Assemblies/VREAndroids.dll; 1.6/Defs NeedDefs + HediffDefs read).
    /// </summary>
    public sealed class AndroidsModule : DNDMModule
    {
        public const string PackageId = "vanillaracesexpanded.android";
        public static AndroidsModule Instance;

        public override string Id => "Androids";
        public override int Order => 1170;
        public override bool Available => OtherMods.Active(PackageId);
        public override int ArchitectSection => OtherMods.Section;

        /// <summary>Memory space to 100 % too (off = androids still need to defragment).</summary>
        public bool fillMemory = true;
        /// <summary>Remove neutroloss.</summary>
        public bool cureNeutroloss = true;
        /// <summary>Wound severity healed per android every 250 ticks (0 = none).</summary>
        public float healPerPulse = 5f;

        public AndroidsModule() { Instance = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref fillMemory, "Androids_fillMemory", true);
            Scribe_Values.Look(ref cureNeutroloss, "Androids_cureNeutroloss", true);
            Scribe_Values.Look(ref healPerPulse, "Androids_healPerPulse", 5f);
            healPerPulse = Mathf.Clamp(healPerPulse, 0f, 1000f);
        }
    }

    public class CompProperties_DevilsAndroidBay : CompProperties
    {
        public CompProperties_DevilsAndroidBay() { compClass = typeof(CompDevilsAndroidBay); }
    }

    public class CompDevilsAndroidBay : ThingComp
    {
        static NeedDef power, memory;
        static HediffDef neutroloss;
        static bool looked;
        int count;
        bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        static void Look()
        {
            if (looked) return;
            looked = true;
            power = DefDatabase<NeedDef>.GetNamedSilentFail("VREA_ReactorPower");
            memory = DefDatabase<NeedDef>.GetNamedSilentFail("VREA_MemorySpace");
            neutroloss = DefDatabase<HediffDef>.GetNamedSilentFail("VREA_NeutroLoss");
            if (power == null) OtherMods.Once("vreaneeds", "VRE Android need def VREA_ReactorPower not found; Devil's Android Bays stay idle. Probably a VRE Android update: tell the author.");
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !SwitchedOn) return;
            Look();
            if (power == null) return;
            var m = AndroidsModule.Instance;
            int n = 0;
            foreach (var p in FaithUtil.PlayerPawns(parent.Map))
            {
                Need pw = p.needs?.TryGetNeed(power);
                if (pw == null) continue;
                n++;
                if (pw.CurLevel < pw.MaxLevel) pw.CurLevel = pw.MaxLevel;
                if (m == null || m.fillMemory)
                {
                    Need mem = memory == null ? null : p.needs.TryGetNeed(memory);
                    if (mem != null && mem.CurLevel < mem.MaxLevel) mem.CurLevel = mem.MaxLevel;
                }
                if ((m == null || m.cureNeutroloss) && neutroloss != null)
                {
                    var h = p.health.hediffSet.GetFirstHediffOfDef(neutroloss);
                    if (h != null) p.health.RemoveHediff(h);
                }
                float heal = m != null ? m.healPerPulse : 5f;
                List<Hediff> hs = p.health.hediffSet.hediffs;
                for (int i = hs.Count - 1; i >= 0 && heal > 0f; i--)
                {
                    if (!(hs[i] is Hediff_Injury inj)) continue;
                    float a = Mathf.Min(heal, inj.Severity);
                    inj.Heal(a);
                    heal -= a;
                }
            }
            count = n;
        }

        public override string CompInspectStringExtra() => "DNDM_Androids_Status".Translate(count);
    }
}
