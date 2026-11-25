using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    // ------------------------------------------------------------------ beds
    /// <summary>
    /// Building_Bed paints a non-stuff bed completely in the sheet colour (DrawColor => DrawColorTwo), so the purple
    /// graphicData tint would never show. Frame = graphicData colour, sheets keep the owner-type sheet colour.
    /// </summary>
    public class Building_FurnBed : Building_Bed
    {
        public override Color DrawColor
        {
            get
            {
                if (Stuff != null || PaintColorDef != null || def.graphicData == null) return base.DrawColor;
                return def.graphicData.color;
            }
        }
    }

    public class CompProperties_FurnBed : CompProperties
    {
        public CompProperties_FurnBed() { compClass = typeof(CompFurnBed); }
    }

    /// <summary>Devil's bed: every TickRare (250 ticks) treats each occupant (rest, food, healing, psyfocus, neural heat).</summary>
    public class CompFurnBed : ThingComp
    {
        const int Interval = 250; // TickRare

        public override void CompTickRare()
        {
            if (!FurnitureModule.Active) return;
            if (!(parent is Building_Bed bed) || !bed.Spawned) return;
            var m = FurnitureModule.Instance;
            int slots = bed.SleepingSlotsCount;
            for (int i = 0; i < slots; i++)
            {
                Pawn p = bed.GetCurOccupant(i);
                if (p != null) FurnBedHealing.Treat(p, m, Interval);
            }
        }
    }

    // ------------------------------------------------------------------ emanators
    public class CompProperties_FurnEmanator : CompProperties
    {
        public CompProperties_FurnEmanator() { compClass = typeof(CompFurnEmanator); }
    }

    /// <summary>
    /// Devil's psychic emanator. Mood comes from <see cref="ThoughtWorker_FurnEmanator"/>; psyfocus/neural heat are applied
    /// once per map every 250 ticks by the "leader" emanator (first switched-on one), so overlapping fields never stack.
    /// </summary>
    public class CompFurnEmanator : ThingComp
    {
        const int Interval = 250;
        int tier = -1;

        public int Tier
        {
            get
            {
                if (tier < 0) tier = parent.def.GetModExtension<DNDMDefExtension>()?.tier ?? 1;
                return tier < 1 ? 1 : (tier > 3 ? 3 : tier);
            }
        }

        public float Radius => FurnitureModule.EmanatorRadius(Tier);

        public override void CompTick()
        {
            if (!parent.IsHashIntervalTick(Interval)) return;
            if (!FurnitureModule.Active || !parent.Spawned) return;
            if (!FurnitureModule.IsLeaderEmanator(parent)) return;
            FurnitureModule.Instance.EmanatorPulse(parent.Map, Interval);
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            float r = Radius;
            if (!FurnitureModule.CoversWholeMap(r) && r < GenRadial.MaxRadialPatternRadius)
                GenDraw.DrawRadiusRing(parent.Position, r);
        }

        public override string CompInspectStringExtra()
        {
            var m = FurnitureModule.Instance;
            if (m == null) return null;
            int i = Tier - 1;
            float heat = m.emHeatPerSecond[i];
            return (heat > 0.05f ? "DNDM_Furn_EmInspect" : "DNDM_Furn_EmInspectNoHeat").Translate(FurnitureModule.RadiusText(Tier), m.emMood[i].ToString("0"),
                m.emPsyfocusPctPerDay[i].ToString("0"), DNDMText.Dec(heat, "0.#")).Resolve();
        }
    }

    /// <summary>Situational mood thought: stage = highest emanator tier whose field covers the pawn.</summary>
    public class ThoughtWorker_FurnEmanator : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            var m = FurnitureModule.Instance;
            if (m == null || !m.Works || p == null || !p.Spawned) return false;
            if (m.emColonyOnly && !FurnitureModule.IsColonyPawn(p)) return false;
            int t = FurnitureModule.BestEmanatorTierAt(p.Map, p.Position);
            if (t == 0 || m.emMood[t - 1] <= 0f) return false;
            return ThoughtState.ActiveAtStage(t - 1);
        }
    }
}
