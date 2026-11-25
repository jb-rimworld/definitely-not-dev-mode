using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    static class RoyalHelp
    {
        /// <summary>Free colonists on the map who can hold titles (royalty tracker present).</summary>
        public static IEnumerable<Pawn> Nobles(Map map)
        {
            if (map == null) yield break;
            foreach (var p in map.mapPawns.FreeColonistsSpawned) if (p.royalty != null && !p.IsQuestLodger()) yield return p;
        }

        /// <summary>Every faction that awards royal titles (the player's own excluded).</summary>
        public static IEnumerable<Faction> TitleFactions()
            => Find.FactionManager.AllFactionsListForReading.Where(f => !f.IsPlayer && f.def.HasRoyalTitles);

        public static int ResetPermits(Pawn p)
        {
            int n = 0;
            if (p?.royalty == null) return 0;
            foreach (var fp in p.royalty.AllFactionPermits) if (fp.OnCooldown) { fp.ResetCooldown(); n++; }
            foreach (var a in p.royalty.AllAbilitiesForReading) if (a.OnCooldown) { a.ResetCooldown(); n++; }
            return n;
        }
    }

    // ---------------------------------------------------------------------------------------------- Notary
    /// <summary>Devil's Notary: opens <see cref="Dialog_DevilsNotary"/> (honor, any title, permits) and resets permit cooldowns of everyone on the map.</summary>
    public class CompDevilsNotary : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var open = FaithUtil.Cmd(parent, "DNDM_Royalty_Cmd_Notary", () => Find.WindowStack.Add(new Dialog_DevilsNotary(parent.Map)));
            if (!RoyalHelp.Nobles(parent.Map).Any()) open.Disable("DNDM_Royalty_Off_NoColonist".Translate());
            else if (!RoyalHelp.TitleFactions().Any()) open.Disable("DNDM_Royalty_Off_NoTitleFaction".Translate());
            yield return open;
            yield return FaithUtil.Cmd(parent, "DNDM_Royalty_Cmd_Permits", () =>
            {
                int n = 0;
                foreach (var p in RoyalHelp.Nobles(parent.Map)) n += RoyalHelp.ResetPermits(p);
                Messages.Message("DNDM_Royalty_Msg_Permits".Translate(n), parent, MessageTypeDefOf.PositiveEvent, false);
            });
        }
    }

    // ---------------------------------------------------------------------------------------------- Psylink Font
    /// <summary>Devil's Psylink Font Mk. I-III: "+1 psylink level" for a chosen colonist (no neuroformer, no anima tree); aura in range removes neural heat and adds psyfocus per hour.</summary>
    public class CompDevilsFont : ThingComp
    {
        int Tier => FaithUtil.TierOf(parent);

        public override void CompTickRare()
        {
            if (!parent.Spawned || !RoyaltyModule.Live(RoyaltyModule.Fam.Font)) return;
            var m = RoyaltyModule.Instance;
            float r = m.Radius(Tier), share = m.fontPerHour[Mathf.Clamp(Tier, 1, 3) - 1] * 250f / 2500f;
            if (share <= 0f) return;
            foreach (var p in FaithUtil.PlayerPawns(parent.Map))
            {
                var pe = p.psychicEntropy;
                if (pe == null || !p.HasPsylink || !FaithUtil.InRange(parent, p.Position, r)) continue;
                FaithUtil.CoolNeuralHeat(pe, Mathf.Max(pe.MaxEntropy, 1f) * share, parent);
                pe.OffsetPsyfocusDirectly(share);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var pawns = FaithUtil.PlayerPawns(parent.Map).Where(p => p.RaceProps.Humanlike && p.health?.hediffSet?.GetBrain() != null).ToList();
            var c = FaithUtil.Cmd(parent, "DNDM_Royalty_Cmd_Psylink", () =>
            {
                var opts = new List<FloatMenuOption>();
                foreach (var p in pawns)
                {
                    var pp = p;
                    int lvl = pp.GetPsylinkLevel(), max = pp.GetMaxPsylinkLevel();
                    string label = "DNDM_Royalty_Opt_Psylink".Translate(pp.LabelShortCap, lvl, max).Resolve();
                    if (lvl >= max) opts.Add(new FloatMenuOption(label + " (" + "DNDM_Royalty_Off_MaxPsylink".Translate().Resolve() + ")", null));
                    else opts.Add(new FloatMenuOption(label, () => pp.ChangePsylinkLevel(1, sendLetter: false)));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            });
            if (pawns.Count == 0) c.Disable("DNDM_Royalty_Off_NoColonist".Translate());
            yield return c;
        }

        public override string CompInspectStringExtra()
        {
            var m = RoyaltyModule.Instance; if (m == null) return null;
            return "DNDM_Royalty_Inspect_Font".Translate(FaithUtil.Pct(m.fontPerHour[Mathf.Clamp(Tier, 1, 3) - 1]), FaithUtil.RadiusText(m.Radius(Tier))).Resolve();
        }
    }

    // ---------------------------------------------------------------------------------------------- Majordomo
    /// <summary>Devil's Majordomo Mk. I-III: the work is in <see cref="Patch_DevilsMajordomoRooms"/>; this comp only explains the range.</summary>
    public class CompDevilsMajordomo : ThingComp
    {
        public override string CompInspectStringExtra()
            => RoyaltyModule.Instance == null ? null : "DNDM_Royalty_Inspect_Majordomo".Translate(FaithUtil.RadiusText(RoyaltyModule.Instance.Radius(FaithUtil.TierOf(parent)))).Resolve();
    }

    // ---------------------------------------------------------------------------------------------- Anima Stone
    /// <summary>Devil's Anima Stone: whoever meditates on it has full psyfocus (checked every 250 ticks, any focus type, any focus strength); grows anima grass at every anima tree on the map.</summary>
    public class CompDevilsAnimaStone : ThingComp
    {
        public override void CompTickRare()
        {
            if (!parent.Spawned || !RoyaltyModule.Live(RoyaltyModule.Fam.AnimaStone)) return;
            foreach (var p in FaithUtil.PlayerPawns(parent.Map))
            {
                var job = p.CurJob;
                if (job == null || job.def != JobDefOf.Meditate || job.targetC.Thing != parent || p.psychicEntropy == null) continue;
                p.psychicEntropy.RechargePsyfocus();
            }
        }

        static Map treesMap;
        static int treesTick = -1;
        static List<(Thing tree, CompSpawnSubplant grass, int want)> treesCache = new List<(Thing, CompSpawnSubplant, int)>();

        /// <summary>The anima trees of a map, scanned at most once per 250 ticks (the gizmo is built every frame while selected).</summary>
        static List<(Thing tree, CompSpawnSubplant grass, int want)> Trees(Map map)
        {
            int now = Find.TickManager.TicksGame;
            if (map != treesMap || treesTick < 0 || now - treesTick >= 250 || now < treesTick)
            {
                treesMap = map; treesTick = now;
                treesCache = ScanTrees(map).ToList();
            }
            treesCache.RemoveAll(x => x.tree == null || x.tree.Destroyed);
            return treesCache;
        }

        static IEnumerable<(Thing tree, CompSpawnSubplant grass, int want)> ScanTrees(Map map)
        {
            foreach (var t in map.listerThings.AllThings)
            {
                if (!t.Spawned) continue;
                var g = t.TryGetComp<CompSpawnSubplant>();
                var l = t.TryGetComp<CompPsylinkable>();
                if (g == null || l == null) continue;
                var need = l.Props.requiredSubplantCountPerPsylinkLevel;
                int want = need == null || need.Count == 0 ? 0 : need.Max();
                if (want > 0) yield return (t, g, want);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var trees = Trees(parent.Map).ToList();
            var c = FaithUtil.Cmd(parent, "DNDM_Royalty_Cmd_Grass", () =>
            {
                int grown = 0;
                foreach (var (tree, grass, want) in trees)
                {
                    grass.Cleanup();
                    for (int i = 0; i < want * 3 && grass.SubplantsForReading.Count < want; i++)
                    {
                        int before = grass.SubplantsForReading.Count;
                        grass.AddProgress(1f, ignoreMultiplier: true);
                        grown += grass.SubplantsForReading.Count - before;
                    }
                }
                Messages.Message("DNDM_Royalty_Msg_Grass".Translate(grown, trees.Count), parent, MessageTypeDefOf.PositiveEvent, false);
            }, trees.Count);
            if (trees.Count == 0) c.Disable("DNDM_Royalty_Off_NoAnimaTree".Translate());
            yield return c;
        }
    }
}
