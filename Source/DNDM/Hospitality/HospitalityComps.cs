using System;
using System.Collections.Generic;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    public enum CroupierMode { Off = 0, HouseWins = 1, HouseLoses = 2 }

    // ---------------------------------------------------------------------------------------------- Concierge
    public class CompProperties_DevilsConcierge : CompProperties
    {
        public CompProperties_DevilsConcierge() { compClass = typeof(CompDevilsConcierge); }
    }

    /// <summary>Once a day lets guests arrive through H&amp;H's own arrival incident (Mk. I..III = more guests). Rare tick only.</summary>
    public class CompDevilsConcierge : ThingComp, IKitTierState
    {
        public const int Day = 60000, Unset = int.MinValue;
        int lastTick = Unset;
        string lastWhy;
        int lastCount = -1;

        int Tier => parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            // the first arrivals come about an hour after the building is finished
            if (!respawningAfterLoad && lastTick == Unset) lastTick = Find.TickManager.TicksGame - Day + 2500;
        }

        public override void CompTickRare()
        {
            if (!parent.Spawned || !HospitalityModule.Instance.Works) return;
            int now = Find.TickManager.TicksGame;
            if (lastTick == Unset) lastTick = now;
            if (now - lastTick < Day) return;
            lastTick = now;
            Run(parent.Map);
        }

        void Run(Map map)
        {
            var m = HospitalityModule.Instance;
            int want = m.GuestsPerDay(Tier), got = 0; lastWhy = null;
            int fails = 0;
            for (int tries = 0; got < want && tries < want + 8 && fails < 3; tries++)
            {
                int n = HHBridge.TryArrival(map, out string why);
                if (n <= 0) { lastWhy = why; fails++; continue; }   // one refusal (door policy, a faction that cannot come) is not the end of the day
                got += n;
            }
            lastCount = got;
            if (got > 0) Messages.Message("DNDM_Hospitality_ConciergeMsg".Translate(got, parent.LabelCap), parent, MessageTypeDefOf.PositiveEvent, false);
            else DNDMLog.Msg("Hospitality: " + parent.LabelCap + " found nobody to send (" + (lastWhy ?? "?") + ").");
        }

        public override string CompInspectStringExtra()
        {
            if (lastTick == Unset) return null;
            int left = Mathf.Max(0, Day - (Find.TickManager.TicksGame - lastTick));
            string s = "DNDM_Hospitality_ConciergeInspect".Translate(HospitalityModule.Instance.GuestsPerDay(Tier), left.ToStringTicksToPeriod()).Resolve();
            if (lastCount >= 0) s += "\n" + "DNDM_Hospitality_ConciergeLast".Translate(lastCount).Resolve() + (lastCount == 0 && lastWhy != null ? " (" + lastWhy + ")" : "");
            return s;
        }

        public override void PostExposeData() { Scribe_Values.Look(ref lastTick, "dndmLastTick", Unset); }

        /// <summary>Tier change keeps the daily rhythm (no fresh "first arrivals in an hour").</summary>
        public void CopyTierStateFrom(ThingComp other)
        {
            if (other is CompDevilsConcierge o) { lastTick = o.lastTick; lastWhy = o.lastWhy; lastCount = o.lastCount; }
        }
    }

    // ---------------------------------------------------------------------------------------------- ATM
    public class CompProperties_DevilsAtm : CompProperties
    {
        public CompProperties_DevilsAtm() { compClass = typeof(CompDevilsAtm); }
    }

    /// <summary>Once a day books silver into the Silverline colony account (not into the world as silver). Without an account: nothing happens.</summary>
    public class CompDevilsAtm : ThingComp, IKitTierState
    {
        int lastTick = CompDevilsConcierge.Unset;
        double lastAmount = -1;

        int Tier => parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            if (!respawningAfterLoad && lastTick == CompDevilsConcierge.Unset) lastTick = Find.TickManager.TicksGame - CompDevilsConcierge.Day + 2500;
        }

        public override void CompTickRare()
        {
            if (!parent.Spawned || !HospitalityModule.Instance.Works) return;
            int now = Find.TickManager.TicksGame;
            if (lastTick == CompDevilsConcierge.Unset) lastTick = now;
            if (now - lastTick < CompDevilsConcierge.Day) return;
            if (!HHBridge.BankReady) return;   // wait for an account instead of wasting the day; it pays on the first tick after one exists
            lastTick = now;
            double amount = HospitalityModule.Instance.AtmSilverPerDay(Tier);
            if (HHBridge.DepositToBank(amount, "Devil's ATM"))
            {
                lastAmount = amount;
                Messages.Message("DNDM_Hospitality_AtmMsg".Translate(amount.ToString("0"), parent.LabelCap), parent, MessageTypeDefOf.PositiveEvent, false);
            }
        }

        public override string CompInspectStringExtra()
        {
            if (!HHBridge.BankReady) return "DNDM_Hospitality_AtmNoAccount".Translate().Resolve();
            string s = "DNDM_Hospitality_AtmInspect".Translate(HospitalityModule.Instance.AtmSilverPerDay(Tier).ToString("0")).Resolve();
            if (lastAmount >= 0) s += "\n" + "DNDM_Hospitality_AtmLast".Translate(lastAmount.ToString("0")).Resolve();
            return s;
        }

        public override void PostExposeData() { Scribe_Values.Look(ref lastTick, "dndmLastTick", CompDevilsConcierge.Unset); }

        /// <summary>Tier change keeps the daily rhythm (no fresh payout an hour later).</summary>
        public void CopyTierStateFrom(ThingComp other)
        {
            if (other is CompDevilsAtm o) { lastTick = o.lastTick; lastAmount = o.lastAmount; }
        }
    }

    // ---------------------------------------------------------------------------------------------- Croupier
    public class CompProperties_DevilsCroupier : CompProperties
    {
        public CompProperties_DevilsCroupier() { compClass = typeof(CompDevilsCroupier); }
    }

    /// <summary>Holds the switch (vanilla odds / house always wins / house always loses). The actual work is one Harmony prefix in HHBridge.</summary>
    public class CompDevilsCroupier : ThingComp
    {
        public CroupierMode mode = CroupierMode.HouseWins;

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer) yield break;
            yield return new Command_Action
            {
                defaultLabel = ("DNDM_Hospitality_Mode_" + mode).Translate(),
                defaultDesc = "DNDM_Hospitality_ModeDesc".Translate(),
                icon = parent.def.uiIcon,
                action = () => mode = (CroupierMode)(((int)mode + 1) % 3),
            };
        }

        public override string CompInspectStringExtra() => ("DNDM_Hospitality_Inspect_" + mode).Translate().Resolve();

        public override void PostExposeData() { Scribe_Values.Look(ref mode, "dndmCroupierMode", CroupierMode.HouseWins); }
    }
}
