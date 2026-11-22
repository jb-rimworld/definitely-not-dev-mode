using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Wealth": decides whether DNDM things count for colony wealth (and with it raid points, quest scaling, expectations).
    ///
    /// Verified in 1.7 Assembly-CSharp:
    ///  - <c>Map.PlayerWealthForStoryteller = WealthItems + WealthBuildings * 0.5 + WealthPawns</c>, fed by WealthWatcher.
    ///  - WealthWatcher values buildings with <c>thing.GetStatValue(MarketValueIgnoreHp)</c>, items with <c>Thing.MarketValue</c>
    ///    and floors with <c>cachedTerrainMarketValue[terrain.index]</c>. Core's StatPart sits on MarketValue AND
    ///    MarketValueIgnoreHp, so buildings and items are covered live (neither stat is cached: StatWorker_MarketValue is
    ///    never "immutable").
    ///  - GAP: <c>cachedTerrainMarketValue</c> is computed ONCE in <c>WealthWatcher.ResetStaticData()</c> during
    ///    PlayDataLoader.ResetStaticDataPost, i.e. before Core's [StaticConstructorOnStartup] adds the StatPart. DNDM floors
    ///    would therefore keep their full value. This module (re)runs <c>WealthWatcher.ResetStaticData()</c> once the part is in
    ///    place and whenever the switch changes, and forces a recount on the running maps.
    /// Default (module off, or switch off): DNDM things count for nothing, exactly what Core does on its own.
    /// </summary>
    public sealed class WealthModule : DNDMModule, IDNDMRestorable
    {
        public override string Id => "Wealth";
        public override int Order => 920;

        /// <summary>false (default) = DNDM things are worth 0 for wealth / raid points; true = they count like anything else.</summary>
        public bool countDndmThings = false;

        bool refreshedOnce;
        bool lastActive = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref countDndmThings, "Wealth_countDndmThings", false);
        }

        public override void DrawSettings(Listing_Standard list)
        {
            list.Label(ProdUi.T("DNDM_Wealth_Intro"));
            list.Gap(8f);
            Check(list, "DNDM_Wealth_Count", ref countDndmThings);
            ProdUi.Hint(list, "DNDM_Wealth_Count_Tip2");
            list.GapLine();

            if (Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null)
            {
                var w = Find.CurrentMap.wealthWatcher;
                list.Label(ProdUi.T("DNDM_Wealth_Now")
                    .Replace("{0}", w.WealthItems.ToString("F0"))
                    .Replace("{1}", w.WealthBuildings.ToString("F0"))
                    .Replace("{2}", w.WealthFloorsOnly.ToString("F0"))
                    .Replace("{3}", Find.CurrentMap.PlayerWealthForStoryteller.ToString("F0")));
            }
            if (list.ButtonText(ProdUi.T("DNDM_ReapplyNow"))) ProdLifecycle.ApplyAllNow();
        }

        public override void OnDefsLoaded() => EnsureStatPart();

        public override void Apply()
        {
            EnsureStatPart();
            SetActive(!countDndmThings);
        }

        /// <summary>Module switched off: back to the default (DNDM things are worth nothing).</summary>
        public void RestoreVanilla()
        {
            if (!StatPart_DNDMZeroWealth.Active) SetActive(true);
        }

        void SetActive(bool zeroWealth)
        {
            bool changed = StatPart_DNDMZeroWealth.Active != zeroWealth || !refreshedOnce || lastActive != zeroWealth;
            StatPart_DNDMZeroWealth.Active = zeroWealth;
            lastActive = zeroWealth;
            if (changed) Refresh();
        }

        /// <summary>Core installs the part in its own startup constructor; make sure it is there whichever runs first.</summary>
        static void EnsureStatPart()
        {
            foreach (var stat in new[] { StatDefOf.MarketValue, StatDefOf.MarketValueIgnoreHp })
            {
                if (stat == null) continue;
                if (stat.parts == null) stat.parts = new List<StatPart>();
                if (!stat.parts.Any(p => p is StatPart_DNDMZeroWealth))
                    stat.parts.Add(new StatPart_DNDMZeroWealth { parentStat = stat });
            }
        }

        void Refresh()
        {
            // Terrain wealth is cached per terrain def once; rebuild it with the StatPart in place.
            try { WealthWatcher.ResetStaticData(); refreshedOnce = true; }
            catch (Exception e) { DNDMLog.Warn("WealthWatcher.ResetStaticData: " + e.Message); }

            if (Current.ProgramState != ProgramState.Playing || Find.Maps == null) return;
            foreach (var map in Find.Maps)
            {
                try { map.wealthWatcher.ForceRecount(); }
                catch (Exception e) { DNDMLog.Warn("Wealth recount: " + e.Message); }
            }
        }
    }
}
