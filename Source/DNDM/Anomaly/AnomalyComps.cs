using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    // ======================================================================= Devil's Holding Platform
    public class CompProperties_DevilsPlatform : CompProperties
    {
        /// <summary>Mk. III: nothing escapes, activity stays at zero (setting mk3Absolute).</summary>
        public bool absolute;
        public CompProperties_DevilsPlatform() { compClass = typeof(CompDevilsPlatform); }
    }

    public class CompDevilsPlatform : ThingComp
    {
        public CompProperties_DevilsPlatform Props => (CompProperties_DevilsPlatform)props;

        public override string CompInspectStringExtra()
        {
            var m = AnomalyModule.Instance;
            if (Props.absolute && m != null && m.mk3Absolute && AnomalyModule.FamWorks("HoldingPlatform")) return "DNDM_Anomaly_PlatformAbsolute".Translate();
            return null;
        }
    }

    // ======================================================================= Devil's Warden
    public class CompProperties_DevilsWarden : CompProperties
    {
        public CompProperties_DevilsWarden() { compClass = typeof(CompDevilsWarden); }
    }

    public class CompDevilsWarden : ThingComp
    {
        public override string CompInspectStringExtra()
        {
            if (!parent.Spawned) return null;
            if (!AnomalyModule.FamWorks("Warden")) return "DNDM_Anomaly_WardenOff".Translate();
            return "DNDM_Anomaly_WardenInspect".Translate(AnomalyModule.OccupiedPlatforms(parent.Map).Count());
        }
    }

    // ======================================================================= Devil's Bioferrite Harvester
    public class CompProperties_DevilsBioferrite : CompProperties
    {
        /// <summary>Multiplier on the vanilla bioferrite rate of every held entity on the map.</summary>
        public float factor = 3f;
        public CompProperties_DevilsBioferrite() { compClass = typeof(CompDevilsBioferrite); }
    }

    /// <summary>
    /// Every rare tick: sums CompProducesBioferrite.BioferritePerDay of every occupied holding platform on the map
    /// (vanilla rule: body size x density, nothing after extraction), multiplies by the factor and drops whole units
    /// next to itself. Needs no cable and does not touch the entities or vanilla harvesters.
    /// </summary>
    public class CompDevilsBioferrite : ThingComp, IKitTierState
    {
        public CompProperties_DevilsBioferrite Props => (CompProperties_DevilsBioferrite)props;
        float stored;

        public float PerDay(Map map)
        {
            float sum = 0f;
            foreach (var p in AnomalyModule.OccupiedPlatforms(map)) sum += CompProducesBioferrite.BioferritePerDay(p.HeldPawn);
            return sum * Props.factor;
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            var map = parent.Map;
            if (map == null || !AnomalyModule.FamWorks("BioferriteHarvester")) return;
            stored += PerDay(map) * 250f / 60000f;
            int whole = Mathf.FloorToInt(stored);
            if (whole < 1) return;
            stored -= whole;
            while (whole > 0)
            {
                int n = Mathf.Min(whole, ThingDefOf.Bioferrite.stackLimit);
                whole -= n;
                Thing t = ThingMaker.MakeThing(ThingDefOf.Bioferrite);
                t.stackCount = n;
                if (!GenPlace.TryPlaceThing(t, parent.InteractionCell.IsValid ? parent.InteractionCell : parent.Position, map, ThingPlaceMode.Near)) { t.Destroy(); break; }
            }
        }

        // the rate is computed when shown (only while selected): a cached copy was not saved and showed 0 for up to 250 ticks after a load
        float ShownPerDay => parent.Map != null && AnomalyModule.FamWorks("BioferriteHarvester") ? PerDay(parent.Map) : 0f;

        public override string CompInspectStringExtra()
            => "DNDM_Anomaly_BioferriteInspect".Translate(ShownPerDay.ToString("0.##"), Props.factor.ToString("0.#"), stored.ToString("0.00"));

        public override void PostExposeData() { base.PostExposeData(); Scribe_Values.Look(ref stored, "dndmStored", 0f); }

        public void CopyTierStateFrom(ThingComp other) { if (other is CompDevilsBioferrite o) stored = o.stored; }
    }

    // ======================================================================= Devil's Electroharvester
    public class CompProperties_DevilsElectro : CompProperties_Power
    {
        /// <summary>Multiplier on the vanilla electroharvester rate (watts per body size, setting electroWattsPerBodySize).</summary>
        public float factor = 3f;
        public CompProperties_DevilsElectro() { compClass = typeof(CompPowerPlantDevilsElectro); }
    }

    /// <summary>Power from every held entity on the map: body size x watts per body size (vanilla 200) x factor. No vanilla cap, no damage to the entity.</summary>
    public class CompPowerPlantDevilsElectro : CompPowerPlant
    {
        [JBFramework.KitTransient("output of the last calculation, recomputed every 250 ticks")] float cached;
        [JBFramework.KitTransient("tick of the last output calculation, recomputed every 250 ticks")] int cachedTick = -9999;

        CompProperties_DevilsElectro P => (CompProperties_DevilsElectro)props;

        protected override float DesiredPowerOutput
        {
            get
            {
                int now = GenTicks.TicksGame;
                if (now - cachedTick >= 250 || now < cachedTick)
                {
                    cachedTick = now;
                    cached = 0f;
                    var m = AnomalyModule.Instance;
                    if (m != null && parent.Spawned && AnomalyModule.FamWorks("Electroharvester"))
                    {
                        float body = 0f;
                        foreach (var p in AnomalyModule.OccupiedPlatforms(parent.Map)) body += p.HeldPawn.BodySize;
                        cached = body * m.electroWattsPerBodySize * P.factor;
                    }
                }
                return cached;
            }
        }
    }

    // ======================================================================= Devil's Research Lectern
    public class CompProperties_DevilsResearchLectern : CompProperties
    {
        /// <summary>Multiplier on Anomaly knowledge from every study on the map (strongest lectern counts).</summary>
        public float factor = 3f;
        public CompProperties_DevilsResearchLectern() { compClass = typeof(CompDevilsResearchLectern); }
    }

    public class CompDevilsResearchLectern : ThingComp
    {
        public override string CompInspectStringExtra()
            => parent.Spawned ? "DNDM_Anomaly_LecternInspect".Translate(AnomalyModule.LecternFactor(parent.Map).ToString("0.#")) : null;
    }

    // ======================================================================= Devil's Monolith Dial
    public class CompProperties_DevilsMonolithDial : CompProperties
    {
        public CompProperties_DevilsMonolithDial() { compClass = typeof(CompDevilsMonolithDial); }
    }

    /// <summary>
    /// "Advance the monolith": activates the void monolith one level (vanilla Activate, discovery requirements skipped).
    /// "Hold the monolith": while on, the monolith never activates by itself (its private autoActivateTick is cleared).
    /// Both ask first; holding can stall quests that wait for the next level.
    /// </summary>
    public class CompDevilsMonolithDial : ThingComp
    {
        public bool hold;
        /// <summary>The monolith's own auto-activation tick (set by a quest) that Hold cleared; given back, at least a day ahead, when Hold is switched off.</summary>
        public int heldAutoTick = -1;
        static readonly AccessTools.FieldRef<Building_VoidMonolith, int> autoTickRef = AccessTools.FieldRefAccess<Building_VoidMonolith, int>("autoActivateTick");

        static Building_VoidMonolith Monolith => Find.Anomaly?.monolith is Building_VoidMonolith b && b.Spawned ? b : null;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!hold || !AnomalyModule.FamWorks("MonolithDial")) return;
            var mono = Monolith;
            if (mono != null && autoTickRef(mono) > 0) { heldAutoTick = autoTickRef(mono); autoTickRef(mono) = -99999; }
        }

        void Release()
        {
            hold = false;
            var mono = Monolith;
            if (mono != null && heldAutoTick > 0 && autoTickRef(mono) <= 0) autoTickRef(mono) = System.Math.Max(heldAutoTick, Find.TickManager.TicksGame + GenDate.TicksPerDay);
            heldAutoTick = -1;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref hold, "dndmHold", false);
            Scribe_Values.Look(ref heldAutoTick, "dndmHeldAutoTick", -1);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var g in base.CompGetGizmosExtra()) yield return g;
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer) yield break;
            var mono = Monolith;
            var next = Find.Anomaly?.NextLevelDef;
            var adv = new Command_Action
            {
                defaultLabel = "DNDM_Anomaly_DialAdvance".Translate(),
                defaultDesc = "DNDM_Anomaly_DialAdvanceDesc".Translate(),
                icon = parent.def.uiIcon,
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("DNDM_Anomaly_DialAdvanceConfirm".Translate(next?.label ?? "?"), () =>
                {
                    var m2 = Monolith;
                    if (m2 == null || Find.Anomaly.NextLevelDef == null) return;
                    Pawn who = m2.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault() ?? parent.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
                    if (who == null) { Messages.Message("DNDM_Anomaly_DialNoColonist".Translate(), MessageTypeDefOf.RejectInput, false); return; }
                    m2.Activate(who);
                }, destructive: true))
            };
            if (mono == null) adv.Disable("DNDM_Anomaly_DialNoMonolith".Translate());
            else if (next == null) adv.Disable("DNDM_Anomaly_DialNoNext".Translate());
            yield return DNDMAreas.Gate(adv, parent);

            yield return DNDMAreas.Gate(new Command_Toggle
            {
                defaultLabel = "DNDM_Anomaly_DialHold".Translate(),
                defaultDesc = "DNDM_Anomaly_DialHoldDesc".Translate(),
                icon = parent.def.uiIcon,
                isActive = () => hold,
                toggleAction = () =>
                {
                    if (hold) { Release(); return; }
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("DNDM_Anomaly_DialHoldConfirm".Translate(), () => hold = true, destructive: true));
                }
            }, parent);
        }

        public override string CompInspectStringExtra()
        {
            var a = Find.Anomaly;
            if (a == null) return null;
            string s = "DNDM_Anomaly_DialInspect".Translate(a.LevelDef?.label ?? "?");
            if (hold) s += "\n" + "DNDM_Anomaly_DialHeld".Translate();
            return s;
        }
    }

    // ======================================================================= Devil's Ritual Focus
    public class CompProperties_DevilsRitualFocus : CompProperties
    {
        public CompProperties_DevilsRitualFocus() { compClass = typeof(CompDevilsRitualFocus); }
    }

    /// <summary>Quality comes from the facility stat offset (PsychicRitualQuality, read by vanilla). This comp clears every psychic ritual cooldown each rare tick.</summary>
    public class CompDevilsRitualFocus : ThingComp
    {
        public override void CompTickRare()
        {
            base.CompTickRare();
            var m = AnomalyModule.Instance;
            if (m == null || !m.noRitualCooldown || !AnomalyModule.FamWorks("RitualFocus")) return;
            var mgr = Find.PsychicRitualManager;
            if (mgr == null) return;
            foreach (var d in DefDatabase<PsychicRitualDef>.AllDefsListForReading) mgr.ClearCooldown(d);
        }

        public override string CompInspectStringExtra()
        {
            var m = AnomalyModule.Instance;
            return m != null && m.noRitualCooldown ? "DNDM_Anomaly_FocusInspect".Translate() : null;
        }
    }

    // ======================================================================= Devil's Ghoul Trough
    public class CompProperties_DevilsGhoulTrough : CompProperties
    {
        public CompProperties_DevilsGhoulTrough() { compClass = typeof(CompDevilsGhoulTrough); }
    }

    /// <summary>Every rare tick: every ghoul of the player on this map has a full stomach. No meat changes hands.</summary>
    public class CompDevilsGhoulTrough : ThingComp
    {
        int fed;

        public override void CompTickRare()
        {
            base.CompTickRare();
            fed = 0;
            var map = parent.Map;
            if (map == null || !AnomalyModule.FamWorks("GhoulTrough")) return;
            foreach (var p in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
            {
                if (!p.IsGhoul) continue;
                var food = p.needs?.food;
                if (food == null) continue;
                fed++;
                if (food.CurLevel < food.MaxLevel) food.CurLevel = food.MaxLevel;
            }
        }

        public override string CompInspectStringExtra() => "DNDM_Anomaly_TroughInspect".Translate(fed);
    }
}
