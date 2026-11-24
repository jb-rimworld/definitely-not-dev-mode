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
    /// The building itself holds no state; the ledger lives in <see cref="GameComponent_DNDMConsole"/>.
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
            var comp = GameComponent_DNDMConsole.Get();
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
}
