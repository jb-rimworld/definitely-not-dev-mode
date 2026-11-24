using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>A comp that carries state worth keeping when its building changes tier (timers, modes).</summary>
    public interface IDNDMTierState
    {
        void CopyTierStateFrom(ThingComp other);
    }

    public class CompProperties_DNDMTierSwap : CompProperties
    {
        public CompProperties_DNDMTierSwap() { compClass = typeof(CompDNDMTierSwap); }
    }

    /// <summary>Gives every tiered DNDM building the "Change tier" gizmo (M1b). Added in code at startup, saves nothing.</summary>
    public class CompDNDMTierSwap : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            if (TierSwap.Siblings(parent.def) == null) yield break;
            yield return new Command_DNDMTierSwap(parent);
        }
    }

    /// <summary>One gizmo for all selected tiered buildings: a menu "Make it Mk. I / II / III".</summary>
    public class Command_DNDMTierSwap : Command
    {
        public readonly Thing thing;

        public Command_DNDMTierSwap(Thing t)
        {
            thing = t;
            defaultLabel = "DNDM_Tier_Change".Translate();
            defaultDesc = "DNDM_Tier_ChangeDesc".Translate();
            var next = TierSwap.Siblings(t.def)?.FirstOrDefault(s => s != t.def);
            icon = next?.uiIcon ?? t.def.uiIcon;
            alsoClickIfOtherInGroupClicked = false;
        }

        public override bool GroupsWith(Gizmo other) => other is Command_DNDMTierSwap;

        public override void ProcessGroupInput(Event ev, List<Gizmo> group)
        {
            var things = new List<Thing>();
            if (group != null) foreach (var g in group) if (g is Command_DNDMTierSwap c && c.thing != null && c.thing.Spawned) things.Add(c.thing);
            if (!things.Contains(thing) && thing.Spawned) things.Add(thing);
            var opts = new List<FloatMenuOption>();
            for (int tier = 1; tier <= 3; tier++)
            {
                int tt = tier;
                var movers = things.Where(x => TierSwap.SiblingAt(x.def, tt) is ThingDef to && to != x.def).ToList();
                if (movers.Count == 0) continue;
                ThingDef shown = TierSwap.SiblingAt(movers[0].def, tt);
                string label = movers.Count == 1
                    ? "DNDM_Tier_MakeIt".Translate(shown.LabelCap).ToString()
                    : "DNDM_Tier_MakeItCount".Translate(TierSwap.Roman(tt), movers.Count).ToString();
                opts.Add(new FloatMenuOption(label, () =>
                {
                    int done = 0;
                    foreach (var x in movers) if (TierSwap.Swap(x, TierSwap.SiblingAt(x.def, tt)) != null) done++;
                    if (done < movers.Count) Messages.Message("DNDM_Tier_SomeFailed".Translate(movers.Count - done), MessageTypeDefOf.RejectInput, false);
                }, shown));
            }
            if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
        }
    }

    /// <summary>
    /// Upgrade / downgrade in place: replaces a building with its sibling tier at the same cell and rotation, free and
    /// instant. Keeps faction, material, hit point ratio, paint, forbidden state, storage settings (items stay on their
    /// cells), bills (Creator), stored battery energy (up to the new capacity), attached wall lamps (WillReplace keeps
    /// them and does not touch the roof) and comp state of <see cref="IDNDMTierState"/> comps.
    /// Siblings = same designatorDropdown family, same wall kind, tier 1..3, same size.
    /// </summary>
    public static class TierSwap
    {
        static readonly string[] RomanN = { "I", "II", "III" };
        public static string Roman(int tier) => tier >= 1 && tier <= 3 ? RomanN[tier - 1] : tier.ToString();

        static Dictionary<ThingDef, List<ThingDef>> siblings;

        static object KindOf(ThingDef d) => d.GetModExtension<DNDMWallExt>()?.kind ?? DNDMWallKind.None;

        static void Build()
        {
            siblings = new Dictionary<ThingDef, List<ThingDef>>();
            var tiered = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(d => d.GetModExtension<DNDMDefExtension>() is DNDMDefExtension e && e.tier >= 1 && e.tier <= 3 && d.designatorDropdown != null && d.category == ThingCategory.Building)
                .ToList();
            foreach (var grp in tiered.GroupBy(d => (d.designatorDropdown, KindOf(d), d.size)))
            {
                var list = grp.OrderBy(d => d.GetModExtension<DNDMDefExtension>().tier).ToList();
                if (list.Count < 2 || list.Select(d => d.GetModExtension<DNDMDefExtension>().tier).Distinct().Count() != list.Count) continue;
                foreach (var d in list) siblings[d] = list;
            }
        }

        public static List<ThingDef> Siblings(ThingDef d)
        {
            if (siblings == null) Build();
            return d != null && siblings.TryGetValue(d, out var l) ? l : null;
        }

        public static ThingDef SiblingAt(ThingDef d, int tier)
            => Siblings(d)?.FirstOrDefault(s => s.GetModExtension<DNDMDefExtension>().tier == tier);

        /// <summary>Called once from <see cref="DNDMArchitect.Prepare"/> (after families got their dropdown groups).</summary>
        public static void InstallComps()
        {
            siblings = null;
            Build();
            foreach (var d in siblings.Keys)
            {
                if (d.comps == null) d.comps = new List<CompProperties>();
                if (!d.comps.Any(c => c is CompProperties_DNDMTierSwap)) d.comps.Add(new CompProperties_DNDMTierSwap());
            }
        }

        public static Thing Swap(Thing old, ThingDef to)
        {
            try
            {
                if (old == null || to == null || !old.Spawned || old.def == to || old.def.size != to.size) return null;
                Map map = old.Map;
                IntVec3 pos = old.Position;
                Rot4 rot = old.Rotation;
                Faction fac = old.Faction;
                bool selected = Find.Selector.IsSelected(old);
                float hpFrac = old.def.useHitPoints && old.MaxHitPoints > 0 ? (float)old.HitPoints / old.MaxHitPoints : 1f;
                ColorDef paint = (old as Building)?.PaintColorDef;
                bool forbidden = old.IsForbidden(Faction.OfPlayer);

                StorageSettings storage = null;
                if (old is Building_Storage bs && bs.settings != null) { storage = new StorageSettings(); storage.CopyFrom(bs.settings); }

                List<Bill> bills = null;
                if (old is Building_WorkTable wt && wt.billStack != null && wt.billStack.Count > 0)
                {
                    bills = wt.billStack.Bills.ToList();
                    wt.billStack.Clear(); // moved, not deleted: no Notify_BillDeleted, no "deleted" flag
                }

                float? energy = old.TryGetComp<CompPowerBattery>()?.StoredEnergy;
                var oldComps = (old as ThingWithComps)?.AllComps?.ToList() ?? new List<ThingComp>();

                ThingDef stuff = to.MadeFromStuff ? (old.Stuff ?? GenStuff.DefaultStuffFor(to)) : null;
                Thing neu = ThingMaker.MakeThing(to, stuff);
                if (fac != null) neu.SetFaction(fac);

                old.Destroy(DestroyMode.WillReplace);
                GenSpawn.Spawn(neu, pos, map, rot, WipeMode.VanishOrMoveAside);

                if (neu.def.useHitPoints) neu.HitPoints = Mathf.Clamp(Mathf.RoundToInt(hpFrac * neu.MaxHitPoints), 1, neu.MaxHitPoints);
                if (paint != null && neu is Building nb) nb.ChangePaint(paint);
                if (storage != null && neu is Building_Storage ns && ns.settings != null) ns.settings.CopyFrom(storage);
                if (bills != null && neu is Building_WorkTable nt && nt.billStack != null)
                    foreach (var b in bills) nt.billStack.AddBill(b);
                if (energy.HasValue && neu.TryGetComp<CompPowerBattery>() is CompPowerBattery bat && bat.Props.storedEnergyMax > 0f)
                    bat.SetStoredEnergyPct(Mathf.Clamp01(energy.Value / bat.Props.storedEnergyMax));
                if (neu is ThingWithComps nc)
                    foreach (var c in nc.AllComps)
                        if (c is IDNDMTierState st)
                        {
                            var src = oldComps.FirstOrDefault(o => o.GetType() == c.GetType());
                            if (src != null) st.CopyTierStateFrom(src);
                        }
                if (forbidden) neu.SetForbidden(true, false);
                if (selected) Find.Selector.Select(neu, false, false);
                return neu;
            }
            catch (Exception e)
            {
                DNDMLog.Err("Tier change " + old?.def?.defName + " -> " + to?.defName + ": " + e);
                return null;
            }
        }
    }
}
