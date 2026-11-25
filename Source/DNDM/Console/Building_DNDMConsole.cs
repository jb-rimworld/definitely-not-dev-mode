using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The Devil's Console (2x2 dais) and the Pocket Console (1x1 plate). Pawns can stand on it. Its gizmo opens the
    /// console window for whoever stands on it (or anyone in range, or the whole map when the setting says so).
    /// The building itself holds no state; the ledger lives in <see cref="ConsoleState"/>.
    /// </summary>
    public class Building_DNDMConsole : Building
    {
        static ConsoleModule M => ConsoleModule.Instance;

        public float Radius => M?.RadiusOf(def) ?? 0f;

        public bool Allowed(Pawn p)
        {
            if (p == null || (p.Destroyed && !p.Dead)) return false;   // a dead pawn inside a corpse counts as destroyed
            if (M == null || M.allowStrangers) return true;
            return p.Faction == Faction.OfPlayer || p.IsPrisonerOfColony || p.IsSlaveOfColony || p.HostFaction == Faction.OfPlayer;
        }

        /// <summary>Living pawns standing on the console cells.</summary>
        public List<Pawn> PawnsOn()
        {
            var res = new List<Pawn>();
            if (!Spawned) return res;
            foreach (IntVec3 c in this.OccupiedRect())
                foreach (Thing t in Map.thingGrid.ThingsListAt(c))
                    if (t is Pawn p && !p.Dead && Allowed(p) && !res.Contains(p)) res.Add(p);
            return res;
        }

        /// <summary>Corpses lying on the console cells (resurrection candidates).</summary>
        public List<Corpse> CorpsesOn()
        {
            var res = new List<Corpse>();
            if (!Spawned) return res;
            foreach (IntVec3 c in this.OccupiedRect())
                foreach (Thing t in Map.thingGrid.ThingsListAt(c))
                    if (t is Corpse k && k.InnerPawn != null && Allowed(k.InnerPawn) && !res.Contains(k)) res.Add(k);
            return res;
        }

        /// <summary>Living pawns in range (not those standing on it), nearest first.</summary>
        public List<Pawn> PawnsInRange()
        {
            var res = new List<Pawn>();
            if (!Spawned) return res;
            CellRect rect = this.OccupiedRect();
            bool all = M != null && M.mapWide;
            float r = Radius;
            foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
            {
                if (p.Dead || rect.Contains(p.Position) || !Allowed(p)) continue;
                if (!all && rect.ClosestCellTo(p.Position).DistanceTo(p.Position) > r) continue;
                res.Add(p);
            }
            res.Sort((a, b) => rect.ClosestCellTo(a.Position).DistanceToSquared(a.Position).CompareTo(rect.ClosestCellTo(b.Position).DistanceToSquared(b.Position)));
            return res;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;
            var cmd = new Command_Action
            {
                defaultLabel = "DNDM_Console_Open".Translate(),
                defaultDesc = "DNDM_Console_Open_Desc".Translate(),
                icon = def.uiIcon,
                action = () =>
                {
                    Pawn first = PawnsOn().FirstOrDefault();
                    Thing pick = (Thing)first ?? CorpsesOn().FirstOrDefault() ?? (Thing)PawnsInRange().FirstOrDefault();
                    Find.WindowStack.Add(new Dialog_DNDMConsole(this, pick));
                },
            };
            if (!DNDMAreas.Works("Console")) cmd.Disable("DNDM_AreaOff".Translate());
            yield return cmd;
            // the world desk: things a cheat player looks for that are not about one pawn
            var join = new Command_Action
            {
                defaultLabel = "DNDM_Console_Newcomer".Translate(),
                defaultDesc = "DNDM_Console_Newcomer_Desc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Icons/QuestionMark", false) ?? def.uiIcon,
                action = () => { var p = ConsoleWorld.Newcomer(this); if (p != null) Messages.Message("DNDM_Console_Newcomer_Done".Translate(p.LabelShortCap), p, MessageTypeDefOf.PositiveEvent, false); },
            };
            if (!DNDMAreas.Works("Console")) join.Disable("DNDM_AreaOff".Translate());
            yield return join;
            var sky = new Command_Action
            {
                defaultLabel = "DNDM_Console_ClearSkies".Translate(),
                defaultDesc = "DNDM_Console_ClearSkies_Desc".Translate(),
                icon = def.uiIcon,
                action = () => { int n = ConsoleWorld.ClearSkies(Map); Messages.Message("DNDM_Console_ClearSkies_Done".Translate(n), this, MessageTypeDefOf.PositiveEvent, false); },
            };
            if (!DNDMAreas.Works("Console")) sky.Disable("DNDM_AreaOff".Translate());
            yield return sky;
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string add = M != null && M.mapWide ? "DNDM_Console_Inspect_Map".Translate().ToString()
                : "DNDM_Console_Inspect_Range".Translate(Radius.ToString("0.#")).ToString();
            return s.NullOrEmpty() ? add : s + "\n" + add;
        }

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            if (M == null || M.mapWide) return;
            float r = Radius;
            if (r >= 1f && r < GenRadial.MaxRadialPatternRadius) GenDraw.DrawRadiusRing(Position, r);
        }
    }

    /// <summary>"What the Devil did": the ledger, newest first. Toggle between this console and every console.</summary>
    public class ITab_DNDMConsoleLedger : ITab
    {
        Vector2 scroll;
        float viewH = 400f;
        bool onlyHere = true;

        public ITab_DNDMConsoleLedger()
        {
            size = new Vector2(460f, 420f);
            labelKey = "DNDM_Console_LedgerTab";
        }

        protected override void FillTab()
        {
            Rect r = new Rect(0f, 0f, size.x, size.y).ContractedBy(10f);
            var comp = ConsoleState.Get();
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(r.x, r.y, r.width, 32f), "DNDM_Console_LedgerTitle".Translate());
            Text.Font = GameFont.Small;
            var cb = new Rect(r.x, r.y + 34f, r.width, 24f);
            Widgets.CheckboxLabeled(cb, "DNDM_Console_LedgerOnlyHere".Translate(), ref onlyHere);
            Rect outR = new Rect(r.x, r.y + 62f, r.width, r.height - 62f);
            if (comp == null) return;
            int id = SelThing?.thingIDNumber ?? -1;
            var rows = new List<ConsoleLedgerEntry>();
            for (int i = comp.ledger.Count - 1; i >= 0; i--)
                if (!onlyHere || comp.ledger[i].consoleId == id) rows.Add(comp.ledger[i]);
            if (rows.Count == 0)
            {
                GUI.color = Color.gray;
                Widgets.Label(outR, "DNDM_Console_LedgerEmpty".Translate());
                GUI.color = Color.white;
                return;
            }
            Rect view = new Rect(0f, 0f, outR.width - 16f, viewH);
            Widgets.BeginScrollView(outR, ref scroll, view);
            float y = 0f;
            Text.Font = GameFont.Tiny;
            foreach (var e in rows)
            {
                string line = Dialog_DNDMConsole.Ago(e.tick) + "  " + e.pawnLabel + ": " + e.text;
                float h = Text.CalcHeight(line, view.width);
                if (e.final) GUI.color = new Color(1f, 0.75f, 0.6f);
                Widgets.Label(new Rect(0f, y, view.width, h), line);
                GUI.color = Color.white;
                y += h + 2f;
            }
            Text.Font = GameFont.Small;
            viewH = y + 4f;
            Widgets.EndScrollView();
        }
    }

    /// <summary>The Console's world desk: a new colonist on request, and clear skies (weather plus every bad map condition).</summary>
    public static class ConsoleWorld
    {
        /// <summary>A fresh adult colonist of the player's kind walks up next to the console (no letter, no quest, no strings).</summary>
        public static Pawn Newcomer(Thing near)
        {
            if (near?.Map == null) return null;
            var kind = Faction.OfPlayer.def.basicMemberKind ?? PawnKindDefOf.Colonist;
            var req = new PawnGenerationRequest(kind, Faction.OfPlayer, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                mustBeCapableOfViolence: false, developmentalStages: DevelopmentalStage.Adult);
            var p = PawnGenerator.GeneratePawn(req);
            var cell = CellFinder.StandableCellNear(near.Position, near.Map, 6f);
            if (!cell.IsValid) cell = near.Position;
            GenSpawn.Spawn(p, cell, near.Map);
            FleckMaker.ThrowSmoke(p.DrawPos, near.Map, 1.5f);
            ConsoleState.Get()?.Log(p, near.thingIDNumber, "DNDM_Console_Newcomer_Done".Translate(p.LabelShortCap), false);
            return p;
        }

        /// <summary>Clear weather now, and every bad condition of this map (toxic fallout, flashstorm, cold snap, ...) ends. Returns how many ended.</summary>
        public static int ClearSkies(Map map)
        {
            if (map == null) return 0;
            int n = 0;
            foreach (var c in map.gameConditionManager.ActiveConditions.ToList())
            {
                var l = c.def.letterDef;
                bool bad = l == LetterDefOf.NegativeEvent || l == LetterDefOf.ThreatSmall || l == LetterDefOf.ThreatBig;
                if (!bad || c.quest != null) continue;   // quest conditions belong to their quest
                c.End();
                n++;
            }
            map.weatherManager.TransitionTo(WeatherDefOf.Clear);
            return n;
        }
    }
}
