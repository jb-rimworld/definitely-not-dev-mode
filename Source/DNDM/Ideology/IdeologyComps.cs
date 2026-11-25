using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    static class IdeoHelp
    {
        public static Ideo Primary => Faction.OfPlayer?.ideos?.PrimaryIdeo;
        public static bool Classic => Find.IdeoManager == null || Find.IdeoManager.classicMode;
        public const int Rare = 250, Day = 60000;
    }

    // ---------------------------------------------------------------------------------------------- Altar
    /// <summary>Devil's Altar Mk. I-III: certainty aura in range (per day by tier), "Certainty 100 %" for every believer on the map, "Convert..." a chosen pawn.</summary>
    public class CompDevilsAltar : ThingComp
    {
        int Tier => FaithUtil.TierOf(parent);

        public override void CompTickRare()
        {
            if (!parent.Spawned || !IdeologyModule.Live(IdeologyModule.Fam.Altar) || IdeoHelp.Classic) return;
            var ideo = IdeoHelp.Primary; if (ideo == null) return;
            var m = IdeologyModule.Instance;
            float r = m.Radius(Tier), gain = m.certaintyPerDay[Mathf.Clamp(Tier, 1, 3) - 1] * IdeoHelp.Rare / IdeoHelp.Day;
            if (gain <= 0f) return;
            foreach (var p in FaithUtil.PlayerPawns(parent.Map))
                if (p.Ideo == ideo && FaithUtil.InRange(parent, p.Position, r)) FaithUtil.SetCertainty(p, p.ideo.Certainty + gain);
        }

        static IEnumerable<Pawn> Convertible(Map map, Ideo ideo)
        {
            foreach (var p in FaithUtil.PlayerPawns(map)) if (p.ideo != null && p.Ideo != ideo && !p.DevelopmentalStage.Baby()) yield return p;
            foreach (var p in map.mapPawns.PrisonersOfColonySpawned) if (p.ideo != null && p.Ideo != ideo && !p.DevelopmentalStage.Baby() && !p.IsQuestLodger()) yield return p;
        }

        public static void Convert(Pawn p, Ideo ideo)
        {
            if (p?.ideo == null || ideo == null) return;
            p.ideo.SetIdeo(ideo);
            FaithUtil.SetCertainty(p, 1f);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var ideo = IdeoHelp.Primary;
            var believers = FaithUtil.PlayerPawns(parent.Map).Where(p => p.Ideo == ideo && !p.DevelopmentalStage.Baby()).ToList();
            var sure = FaithUtil.Cmd(parent, "DNDM_Ideology_Cmd_Certainty", () =>
            {
                foreach (var p in believers) FaithUtil.SetCertainty(p, 1f);
                Messages.Message("DNDM_Ideology_Msg_Certainty".Translate(believers.Count), parent, MessageTypeDefOf.PositiveEvent, false);
            }, believers.Count);
            if (IdeoHelp.Classic) sure.Disable("DNDM_Ideology_Off_Classic".Translate());
            else if (ideo == null || believers.Count == 0) sure.Disable("DNDM_Ideology_Off_NoBelievers".Translate());
            yield return sure;

            var conv = FaithUtil.Cmd(parent, "DNDM_Ideology_Cmd_Convert", () =>
            {
                var list = Convertible(parent.Map, ideo).ToList();
                var opts = new List<FloatMenuOption>();
                foreach (var p in list)
                {
                    var pp = p;
                    opts.Add(new FloatMenuOption("DNDM_Ideology_Opt_Convert".Translate(pp.LabelShortCap, pp.Ideo.name).Resolve(), () =>
                    {
                        Convert(pp, ideo);
                        Messages.Message("DNDM_Ideology_Msg_Converted".Translate(pp.LabelShortCap, ideo.name), pp, MessageTypeDefOf.PositiveEvent, false);
                    }));
                }
                if (list.Count > 1)
                    opts.Add(new FloatMenuOption("DNDM_Ideology_Opt_ConvertAll".Translate(list.Count).Resolve(), () =>
                    {
                        foreach (var p in list) Convert(p, ideo);
                        Messages.Message("DNDM_Ideology_Msg_ConvertedAll".Translate(list.Count, ideo.name), parent, MessageTypeDefOf.PositiveEvent, false);
                    }));
                Find.WindowStack.Add(new FloatMenu(opts));
            });
            if (IdeoHelp.Classic) conv.Disable("DNDM_Ideology_Off_Classic".Translate());
            else if (ideo == null || !Convertible(parent.Map, ideo).Any()) conv.Disable("DNDM_Ideology_Off_NobodyToConvert".Translate());
            yield return conv;
        }

        public override string CompInspectStringExtra()
        {
            var m = IdeologyModule.Instance; if (m == null) return null;
            return "DNDM_Ideology_Inspect_Altar".Translate(FaithUtil.Pct(m.certaintyPerDay[Mathf.Clamp(Tier, 1, 3) - 1]), FaithUtil.RadiusText(m.Radius(Tier))).Resolve();
        }
    }

    // ---------------------------------------------------------------------------------------------- Lectern
    /// <summary>Devil's Lectern Mk. I-III: the quality bonus lives in <see cref="Patch_DevilsLecternQuality"/>; here only the two cooldown gizmos.</summary>
    public class CompDevilsLectern : ThingComp
    {
        int Tier => FaithUtil.TierOf(parent);

        public static int ResetRituals(Ideo ideo)
        {
            int n = 0;
            if (ideo == null) return 0;
            foreach (var pr in ideo.PreceptsListForReading)
                if (pr is Precept_Ritual r && (r.lastFinishedTick != -1 || r.abilityOnCooldownUntilTick != -1))
                {
                    r.lastFinishedTick = -1; r.abilityOnCooldownUntilTick = -1; n++;
                }
            return n;
        }

        public static int ResetRoleAbilities(Map map)
        {
            int n = 0;
            foreach (var p in FaithUtil.PlayerPawns(map))
            {
                if (p.abilities == null) continue;
                foreach (var a in p.abilities.AllAbilitiesForReading)
                    if (a.sourcePrecept != null && a.OnCooldown) { a.ResetCooldown(); n++; }
            }
            return n;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var ideo = IdeoHelp.Primary;
            var a = FaithUtil.Cmd(parent, "DNDM_Ideology_Cmd_ResetRituals", () =>
                Messages.Message("DNDM_Ideology_Msg_ResetRituals".Translate(ResetRituals(ideo)), parent, MessageTypeDefOf.PositiveEvent, false));
            if (ideo == null) a.Disable("DNDM_Ideology_Off_NoIdeo".Translate());
            yield return a;
            yield return FaithUtil.Cmd(parent, "DNDM_Ideology_Cmd_ResetRoles", () =>
                Messages.Message("DNDM_Ideology_Msg_ResetRoles".Translate(ResetRoleAbilities(parent.Map)), parent, MessageTypeDefOf.PositiveEvent, false));
        }

        public override string CompInspectStringExtra()
        {
            var m = IdeologyModule.Instance; if (m == null) return null;
            int best = IdeologyModule.LecternTier(parent.Map);
            string s = "DNDM_Ideology_Inspect_Lectern".Translate(FaithUtil.Pct(m.ritualBonus[Mathf.Clamp(Tier, 1, 3) - 1])).Resolve();
            if (best > Tier) s += "\n" + "DNDM_Ideology_Inspect_LecternOutranked".Translate(FaithUtil.Roman[best - 1]).Resolve();
            return s;
        }
    }

    // ---------------------------------------------------------------------------------------------- Scriptorium
    /// <summary>Devil's Scriptorium: development points to the next reform, reform cost back to the first one, make the ideoligion fluid. Unlimited reform changes: <see cref="Patch_DevilsReformNoLimit"/>.</summary>
    public class CompDevilsScriptorium : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var ideo = IdeoHelp.Primary;
            var dev = ideo?.development;
            var fill = FaithUtil.Cmd(parent, "DNDM_Ideology_Cmd_FillPoints", () =>
            {
                dev.points = dev.NextReformationDevelopmentPoints;
                Messages.Message("DNDM_Ideology_Msg_FillPoints".Translate(ideo.name, dev.points), parent, MessageTypeDefOf.PositiveEvent, false);
            });
            if (ideo == null) fill.Disable("DNDM_Ideology_Off_NoIdeo".Translate());
            else if (!ideo.Fluid || dev == null) fill.Disable("DNDM_Ideology_Off_NotFluid".Translate());
            else if (dev.CanReformNow) fill.Disable("DNDM_Ideology_Off_AlreadyFull".Translate());
            yield return fill;

            var cost = FaithUtil.Cmd(parent, "DNDM_Ideology_Cmd_ResetReformCost", () =>
            {
                dev.reformCount = 0;
                if (dev.points > dev.NextReformationDevelopmentPoints) dev.points = dev.NextReformationDevelopmentPoints;
                Messages.Message("DNDM_Ideology_Msg_ResetReformCost".Translate(dev.NextReformationDevelopmentPoints), parent, MessageTypeDefOf.PositiveEvent, false);
            });
            if (ideo == null || !ideo.Fluid || dev == null) cost.Disable("DNDM_Ideology_Off_NotFluid".Translate());
            else if (dev.reformCount == 0) cost.Disable("DNDM_Ideology_Off_CostLowest".Translate());
            yield return cost;

            if (ideo != null && !ideo.Fluid)
            {
                yield return FaithUtil.Cmd(parent, "DNDM_Ideology_Cmd_MakeFluid", () =>
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("DNDM_Ideology_Confirm_MakeFluid".Translate(ideo.name), () =>
                    {
                        ideo.Fluid = true;
                        Messages.Message("DNDM_Ideology_Msg_MadeFluid".Translate(ideo.name), parent, MessageTypeDefOf.PositiveEvent, false);
                    }, destructive: true)));
            }
        }

        public override string CompInspectStringExtra()
        {
            var ideo = IdeoHelp.Primary;
            if (ideo?.development == null || !ideo.Fluid) return null;
            return "DNDM_Ideology_Inspect_Scriptorium".Translate(ideo.development.Points, ideo.development.NextReformationDevelopmentPoints, ideo.development.reformCount).Resolve();
        }
    }

    // ---------------------------------------------------------------------------------------------- Reliquary
    /// <summary>Devil's Reliquary: any relic of the colony's ideoligion that is not in the colony's hands appears next to it.</summary>
    public class CompDevilsReliquary : ThingComp
    {
        static IEnumerable<Precept_Relic> Missing(Ideo ideo)
        {
            if (ideo == null) yield break;
            foreach (var pr in ideo.PreceptsListForReading)
                if (pr is Precept_Relic r && r.ThingDef != null && !r.RelicInPlayerPossession) yield return r;
        }

        void Deliver(Precept_Relic r)
        {
            var old = r.GeneratedRelic;
            if (old != null && !old.Destroyed) old.StyleSourcePrecept = null; // the old copy forgets it was holy (no "relic lost" for it later)
            var t = r.GenerateRelic();
            if (GenPlace.TryPlaceThing(t, parent.Position, parent.Map, ThingPlaceMode.Near))
                Messages.Message("DNDM_Ideology_Msg_Relic".Translate(r.LabelCap), t, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>
        /// A relic hunt (vanilla quest chain) is under way: it will generate its own copy of every relic nobody found yet, so a relic
        /// that was never generated is not delivered meanwhile (no double relic). Relics that were found and lost are always delivered.
        /// </summary>
        internal static bool HuntUnderWay()
        {
            try
            {
                return Find.QuestManager.QuestsListForReading.Any(q => q?.root?.defName != null && q.root.defName.Contains("RelicHunt")
                                                                       && (q.State == QuestState.Ongoing || q.State == QuestState.NotYetAccepted));
            }
            catch { return false; }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var ideo = IdeoHelp.Primary;
            bool hunt = HuntUnderWay();
            var missing = Missing(ideo).Where(r => !hunt || r.GeneratedRelic != null).ToList();
            var c = FaithUtil.Cmd(parent, "DNDM_Ideology_Cmd_Relic", () =>
            {
                var opts = missing.Select(r => new FloatMenuOption("DNDM_Ideology_Opt_Relic".Translate(r.LabelCap, r.ThingDef.LabelCap).Resolve(), () => Deliver(r))).ToList();
                if (missing.Count > 1) opts.Add(new FloatMenuOption("DNDM_Ideology_Opt_RelicAll".Translate(missing.Count).Resolve(), () => { foreach (var r in missing) Deliver(r); }));
                Find.WindowStack.Add(new FloatMenu(opts));
            }, missing.Count);
            if (ideo == null) c.Disable("DNDM_Ideology_Off_NoIdeo".Translate());
            else if (missing.Count == 0) c.Disable((hunt && Missing(ideo).Any() ? "DNDM_Ideology_Off_RelicHunt" : "DNDM_Ideology_Off_NoRelicMissing").Translate());
            yield return c;
        }
    }

    // ---------------------------------------------------------------------------------------------- Overseer Post
    /// <summary>Devil's Overseer Post Mk. I-III: suppression of every slave of the colony in range is pinned at 100 %.</summary>
    public class CompDevilsOverseer : ThingComp
    {
        int Tier => FaithUtil.TierOf(parent);

        public override void CompTickRare()
        {
            if (!parent.Spawned || !IdeologyModule.Live(IdeologyModule.Fam.Overseer)) return;
            float r = IdeologyModule.Instance.Radius(Tier);
            foreach (var p in parent.Map.mapPawns.SlavesOfColonySpawned)
            {
                if (!FaithUtil.InRange(parent, p.Position, r)) continue;
                var n = p.needs?.TryGetNeed<Need_Suppression>();
                if (n != null && n.CurLevel < 1f) n.CurLevel = 1f;
            }
        }

        public override string CompInspectStringExtra()
            => IdeologyModule.Instance == null ? null : "DNDM_Ideology_Inspect_Range".Translate(FaithUtil.RadiusText(IdeologyModule.Instance.Radius(Tier))).Resolve();
    }

    // ---------------------------------------------------------------------------------------------- Hourglass
    /// <summary>Devil's Hourglass Mk. I-III: running biosculpter cycles in range finish on the next pod tick, neural superchargers in range recharge at once (both still need power).</summary>
    public class CompDevilsHourglass : ThingComp
    {
        int Tier => FaithUtil.TierOf(parent);
        static AccessTools.FieldRef<CompBiosculpterPod, float> podLeft;
        static AccessTools.FieldRef<CompRechargeable, int> chargeLeft;
        static bool tried;

        static void Resolve()
        {
            if (tried) return;
            tried = true;
            try { if (AccessTools.Field(typeof(CompBiosculpterPod), "currentCycleTicksRemaining") != null) podLeft = AccessTools.FieldRefAccess<CompBiosculpterPod, float>("currentCycleTicksRemaining"); }
            catch (Exception e) { DNDMLog.Warn("Ideology: biosculpter field not found (" + e.Message + ")."); }
            try { if (AccessTools.Field(typeof(CompRechargeable), "ticksUntilCharged") != null) chargeLeft = AccessTools.FieldRefAccess<CompRechargeable, int>("ticksUntilCharged"); }
            catch (Exception e) { DNDMLog.Warn("Ideology: supercharger field not found (" + e.Message + ")."); }
        }

        public override void CompTickRare()
        {
            if (!parent.Spawned || !IdeologyModule.Live(IdeologyModule.Fam.Hourglass)) return;
            Resolve();
            float r = IdeologyModule.Instance.Radius(Tier);
            var list = parent.Map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (!FaithUtil.InRange(parent, b.Position, r)) continue;
                if (podLeft != null && b.TryGetComp<CompBiosculpterPod>() is CompBiosculpterPod pod && pod.State == BiosculpterPodState.Occupied && podLeft(pod) > 1f) podLeft(pod) = 1f;
                if (chargeLeft != null && b.TryGetComp<CompNeuralSupercharger>() is CompNeuralSupercharger sc && chargeLeft(sc) > 1) chargeLeft(sc) = 1;
            }
        }

        public override string CompInspectStringExtra()
            => IdeologyModule.Instance == null ? null : "DNDM_Ideology_Inspect_Range".Translate(FaithUtil.RadiusText(IdeologyModule.Instance.Radius(Tier))).Resolve();
    }
}
