using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Everything DNDM tells the framework in Register: one section per area (with its DLC/mod condition), the settings table,
    /// presets, compatibility entries, custom pages, known-mod tags and the shared functions (material menu, tier change).
    /// Texts: English here and in DNDMSettingsTable.g.cs, German in Common/Languages/German/Keyed/DNDM_Settings.xml (both from
    /// tools/settings/spec.py).
    /// </summary>
    internal static class DNDMSettingsSetup
    {
        static readonly Dictionary<string, KitSection> sections = new Dictionary<string, KitSection>();
        static readonly HashSet<string> sectionModules = new HashSet<string>();

        /// <summary>Does this module have a framework section? (Wealth does not: its one switch lives on the General page.)</summary>
        public static bool HasSection(DNDMModule m) => m != null && sectionModules.Contains(m.Id);

        internal static void Register(KitRegistry r)
        {
            var k = r.Kit;
            DNDMSettingsTable.Sections(r, sections);
            int order = 10;
            foreach (var (id, module, only, onlyName, off, legacy) in DNDMSettingsTable.SectionInfo)
            {
                if (!sections.TryGetValue(id, out var s) || s == null) continue;
                var m = DNDMRegistry.All.FirstOrDefault(x => x.GetType().Name == module);
                if (m == null) { k.Log.Warn("Core", "Section " + id + ": module class " + module + " not found"); continue; }
                if (m.SectionId != id) k.Log.Warn("Core", "Section " + id + " does not match module " + m.Id + " (" + m.SectionId + ")");
                sectionModules.Add(m.Id);
                s.WithOrder(order); order += 10;
                if (off) s.OffByDefault();
                if (legacy != null) s.LegacyEnabled(legacy);
                if (only != null)
                {
                    if (m is HospitalityModule) s.AvailableWhen(() => m.Available, "Needs Hearth & Harbor.");   // soft detection by HHBridge
                    else s.OnlyWith(only, onlyName);
                }
                var mm = m;
                s.WhenSwitched(on => DNDMMod.K?.Log.Info(mm.Id, "area switched " + (on ? "on" : "off")));
                s.WithDiagnosis(() => AreaLines(mm));
                s.WithRemoval(rep => KitRemoval.RemoveThings(d => d.GetModExtension<DNDMDefExtension>()?.category == mm.Id, rep));
                s.WithRemoval(rep => RemoveFloors(mm, rep));
            }
            DNDMSettingsTable.Settings(r);
            DNDMSettingsTable.Presets(r);
            DNDMSettingsTable.Compat(r);
            DNDMSettingsTable.Pages(r);
            KitKnown.Declare(k, KitTags.ChangesArchitect, KitTags.ReplacesConstruction, KitTags.ChangesStorage, KitTags.Editor,
                KitTags.AddsPipeNetworks, KitTags.Robots, KitTags.Psycasts, KitTags.Genes, KitTags.ChangesBillsUi, KitTags.Guests, KitTags.Multiplayer);

            // shared functions of the framework (replace DNDM's own material menu and tier change)
            KitMaterialMenu.AfterDropdownPick(k, d => d.GetModExtension<DNDMDefExtension>() != null && d.MadeFromStuff, true);
            // an occupied holding platform would eject its entity on a swap (DeSpawn ejects): no tier gizmo while occupied
            KitTiers.Families(k, TierFamily, TierOfDef, t => !(t is Building_HoldingPlatform hp && hp.Occupied), AfterTierSwap);
        }

        /// <summary>"Prepare for removal": Devil's floors of the area go back to what lies under them (a save without the mod then has no unknown terrain).</summary>
        static void RemoveFloors(DNDMModule m, List<string> report)
        {
            if (Find.Maps == null) return;
            int n = 0;
            foreach (var map in Find.Maps)
                foreach (var c in map.AllCells)
                {
                    var t = map.terrainGrid.TerrainAt(c);
                    if (t?.GetModExtension<DNDMDefExtension>()?.category != m.Id) continue;
                    map.terrainGrid.RemoveTopLayer(c, false);
                    if (map.terrainGrid.TerrainAt(c)?.GetModExtension<DNDMDefExtension>() != null) map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
                    n++;
                }
            if (n > 0) report.Add(m.Id + ": " + n + " Devil's floor tiles removed");
        }

        /// <summary>Tier family of a DNDM building: its architect family (dropdown group) and, for walls, the wall kind.</summary>
        static string TierFamily(ThingDef d)
        {
            var ext = d.GetModExtension<DNDMDefExtension>();
            if (ext == null || ext.tier < 1 || ext.tier > 3 || d.designatorDropdown == null) return null;
            var kind = d.GetModExtension<DNDMWallExt>()?.kind ?? DNDMWallKind.None;
            return d.designatorDropdown.defName + "|" + kind;
        }

        static int TierOfDef(ThingDef d) => d.GetModExtension<DNDMDefExtension>()?.tier ?? 0;

        /// <summary>
        /// After a tier change: a battery keeps its charge as a share of its capacity (handoff test 16: half full stays half full; the
        /// framework keeps the absolute energy, capped).
        /// </summary>
        static void AfterTierSwap(Thing old, Thing neu)
        {
            var ob = old.TryGetComp<CompPowerBattery>();
            var nb = neu.TryGetComp<CompPowerBattery>();
            if (ob != null && nb != null && ob.Props.storedEnergyMax > 0f) nb.SetStoredEnergyPct(Mathf.Clamp01(ob.StoredEnergy / ob.Props.storedEnergyMax));
        }

        static IEnumerable<string> AreaLines(DNDMModule m)
        {
            int defs = 0, standing = 0;
            foreach (var d in DefDatabase<ThingDef>.AllDefsListForReading)
                if (d.GetModExtension<DNDMDefExtension>()?.category == m.Id) defs++;
            if (Current.ProgramState == ProgramState.Playing && Find.Maps != null)
                foreach (var map in Find.Maps)
                    foreach (var t in map.listerThings.AllThings)
                        if (t.def.GetModExtension<DNDMDefExtension>()?.category == m.Id) standing++;
            yield return m.Id + ": " + defs + " defs, " + standing + " placed in this game, " + (m.Works ? "working" : "not working")
                         + (DNDMAreas.On(m.Id) ? "" : " (switched off" + (DNDMAreas.OffStopsStanding ? ", standing ones stop)" : ", standing ones keep working)"));
        }

        internal static IEnumerable<string> Diagnosis()
        {
            yield return "modules: " + DNDMRegistry.Modules.Count + " available of " + DNDMRegistry.All.Count + " (" + string.Join(", ", DNDMRegistry.Modules.Select(m => m.Id)) + ")";
            yield return "bound settings: " + DNDMSync.Count + "; tier factors x" + string.Join(" / x", (DNDMMod.Settings?.tierFactor ?? new float[0]).Select(f => f.ToString("0.##")));
            yield return "switched-off areas: " + (DNDMAreas.OffStopsStanding ? "stop what stands" : "only hidden, standing ones keep working");
            yield return "Devil's tab: " + (DNDMArchitect.ShowDevilsTab ? "on" : "off") + ", entries in vanilla tabs: " + (DNDMArchitect.ShowInVanillaTabs ? "shown" : "hidden");
        }
    }
}
