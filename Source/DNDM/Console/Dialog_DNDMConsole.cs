using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The Devil's Console window. Left: who can be edited (on the console, in range, corpses on it). Right: one page per
    /// part of the pawn. Every edit is one step: a <see cref="ConsoleSnapshot"/> of what it touches is taken first, so
    /// "Undo" puts exactly that back (while the window is open). Steps vanilla cannot take back (recruit, faction,
    /// resurrect, mutants, training) ask first and are marked in the ledger.
    /// Size: designed for 1000 x 720 and shrunk to the screen (never larger than the screen).
    /// </summary>
    public partial class Dialog_DNDMConsole : Window
    {
        const float DesignW = 1000f, DesignH = 720f;
        const float RowH = 26f, Gap = 4f;

        readonly Building_DNDMConsole console;
        internal Pawn pawn;
        internal Corpse corpse;
        internal string tab = "Overview";
        internal string lastLine;

        sealed class Step
        {
            public Pawn pawn;
            public string label;
            public ConsoleSnapshot snap;
            public Action extra;
            /// <summary>The pawn's state right after the step: an undo only makes sense while it is still the same.</summary>
            public bool dead;
            public Faction faction;

            public bool StillValid => pawn != null && !pawn.Destroyed && pawn.Dead == dead && pawn.Faction == faction;
        }
        readonly List<Step> undo = new List<Step>();
        internal int UndoCount => undo.Count;
        internal string UndoTop => undo.Count > 0 ? undo[undo.Count - 1].label : null;

        // targets (refreshed twice a second)
        internal List<Pawn> pawnsOn = new List<Pawn>(), pawnsNear = new List<Pawn>();
        internal List<Corpse> corpses = new List<Corpse>();
        float nextRefresh;
        readonly QuickSearchWidget targetSearch = new QuickSearchWidget();
        Vector2 targetScroll;
        float targetViewH = 400f;

        static ConsoleModule M => ConsoleModule.Instance;

        public override Vector2 InitialSize => new Vector2(Mathf.Min(DesignW, UI.screenWidth - 24f), Mathf.Min(DesignH, UI.screenHeight - 24f));
        protected override float Margin => 12f;

        public Dialog_DNDMConsole(Building_DNDMConsole console, Thing pick)
        {
            this.console = console;
            doCloseX = true;
            draggable = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;
            forcePause = M == null || M.pauseWhileOpen;
            Select(pick);
        }

        // ---------------- selection ----------------
        internal void Select(Thing t)
        {
            pawn = t as Pawn;
            corpse = t as Corpse;
            ResetFields();
            pick = Pick.None;
            other = null;
            if (pawn == null && corpse == null) return;
            if (!Pages().Contains(tab)) tab = corpse != null ? "Corpse" : "Overview";
        }

        internal void RefreshTargets(bool force = false)
        {
            if (!force && Time.realtimeSinceStartup < nextRefresh) return;
            nextRefresh = Time.realtimeSinceStartup + 0.5f;
            pawnsOn = console.PawnsOn();
            pawnsNear = console.PawnsInRange();
            corpses = console.CorpsesOn();
            // a pawn that died while selected: its corpse (if it lies on the console) is the target now, else nothing
            if (pawn != null && (pawn.Destroyed || pawn.Dead)) Select(corpses.FirstOrDefault(c => c.InnerPawn == pawn));
            if (corpse != null && (corpse.Destroyed || corpse.InnerPawn == null)) Select(pawn != null && !pawn.Dead ? pawn : null);
        }

        // ---------------- steps ----------------
        /// <summary>One undoable step: snapshot of <paramref name="a"/>, then the edit.</summary>
        void Run(string label, ConsoleAspect a, Action op) => RunX(label, a, () => { op(); return null; });

        /// <summary>As <see cref="Run"/>, the edit may hand back an extra undo (for changes on other pawns).</summary>
        void RunX(string label, ConsoleAspect a, Func<Action> op)
        {
            Pawn p = pawn;
            if (p == null || p.Destroyed) return;
            if (p.Dead)
            {
                Messages.Message("DNDM_Console_DeadRefused".Translate(p.LabelShort), MessageTypeDefOf.RejectInput, false);
                RefreshTargets(true);
                return;
            }
            var snap = new ConsoleSnapshot(p, a);
            Action extra;
            try { extra = op(); }
            catch (Exception e)
            {
                DNDMLog.Warn("Console step '" + label + "' on " + p.LabelShort + ": " + e);
                Messages.Message("DNDM_Console_Failed".Translate(label, e.Message), MessageTypeDefOf.RejectInput, false);
                try { snap.Restore(); } catch { }
                return;
            }
            undo.Add(new Step { pawn = p, label = label, snap = snap, extra = extra, dead = p.Dead, faction = p.Faction });
            int depth = M?.undoDepth ?? 60;
            if (undo.Count > depth) undo.RemoveRange(0, undo.Count - depth);
            Done(p, label, false);
        }

        /// <summary>A step vanilla cannot take back: asks first (setting), clears nothing from the undo list, marked in the ledger.</summary>
        void RunFinal(string label, string warning, Action op)
        {
            Pawn p = pawn;
            Corpse c = corpse;
            Pawn who = p ?? c?.InnerPawn;        // the corpse's pawn is gone from it once it is resurrected
            void Go()
            {
                try { op(); }
                catch (Exception e)
                {
                    DNDMLog.Warn("Console step '" + label + "': " + e);
                    Messages.Message("DNDM_Console_Failed".Translate(label, e.Message), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                Done(who, label, true);
                RefreshTargets(true);
            }
            if (M == null || M.confirmFinal)
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(warning + "\n\n" + "DNDM_Console_NoUndo".Translate(), Go, destructive: true));
            else Go();
        }

        void Done(Pawn p, string label, bool final)
        {
            lastLine = (final ? "DNDM_Console_FinalMark".Translate().ToString() + " " : "") + label;
            ConsoleState.Get()?.Log(p, console.thingIDNumber, label, final);
            ResetFields();
            if (p != null && p.Spawned) DebugActionsUtility.DustPuffFrom(p);
        }

        internal void Undo()
        {
            if (undo.Count == 0) return;
            Step s = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            if (!s.StillValid)
            {
                // the pawn died, was destroyed or changed faction since: putting old health or genes back would make no sense
                // (a dead pawn with a healthy heart); every older step of that pawn goes too
                int dropped = 1 + undo.RemoveAll(x => x.pawn == s.pawn);
                string why = "DNDM_Console_UndoStale".Translate(s.pawn?.LabelShort ?? "?", dropped);
                lastLine = why;
                Messages.Message(why, MessageTypeDefOf.RejectInput, false);
                ResetFields();
                return;
            }
            try { s.extra?.Invoke(); } catch (Exception e) { DNDMLog.Warn("Console undo extra: " + e.Message); }
            s.snap.Restore();
            string line = "DNDM_Console_Undone".Translate(s.label);
            lastLine = line;
            ConsoleState.Get()?.Log(s.pawn, console.thingIDNumber, line, false);
            ResetFields();
        }

        // ---------------- window ----------------
        /// <summary>Where the parts of the window were drawn in the last frame (read by the in-game layout suite).</summary>
        internal struct LayoutInfo
        {
            public int Frame;
            public string Page;
            public Rect In, Targets, Header, UndoButton, Tabs, Body, Foot;
            public int TabRows;
            public string PageError;
        }
        internal LayoutInfo Last;

        public override void DoWindowContents(Rect inRect)
        {
            if (console == null || console.Destroyed || !console.Spawned) { Close(); return; }
            RefreshTargets();
            Text.Font = GameFont.Small;
            float lw = Mathf.Clamp(inRect.width * 0.21f, 150f, 210f);
            Last = new LayoutInfo { Frame = Time.frameCount, In = inRect, Targets = new Rect(inRect.x, inRect.y, lw, inRect.height) };
            DrawTargets(new Rect(inRect.x, inRect.y, lw, inRect.height));
            Rect right = new Rect(inRect.x + lw + 10f, inRect.y, inRect.width - lw - 10f, inRect.height);
            Widgets.DrawLineVertical(right.x - 5f, right.y, right.height);
            if (pawn == null && corpse == null)
            {
                GUI.color = Color.gray;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(right, "DNDM_Console_NoTarget".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
                return;
            }
            float y = right.y;
            Last.Header = new Rect(right.x, y, right.width - 30f, 44f);
            DrawHeader(Last.Header);
            y += 48f;
            float th = DrawPageTabs(new Rect(right.x, y, right.width, 200f));
            Last.Tabs = new Rect(right.x, y, right.width, th);
            Last.TabRows = Mathf.RoundToInt((th - 26f) / 28f) + 1;
            y += th + 6f;
            Rect foot = new Rect(right.x, right.yMax - 22f, right.width, 22f);
            Rect body = new Rect(right.x, y, right.width, foot.y - y - 4f);
            Last.Body = body;
            Last.Foot = foot;
            Last.Page = tab;
            try { DrawPage(body); }
            catch (Exception e)
            {
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
                DNDMLog.Warn("Console page " + tab + ": " + e);
                Last.PageError = tab + ": " + e.Message;
                tab = "Overview";
            }
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(1f, 1f, 1f, 0.6f);
            Widgets.Label(foot, lastLine ?? "DNDM_Console_Footer".Translate().ToString());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }

        void DrawTargets(Rect r)
        {
            targetSearch.OnGUI(new Rect(r.x, r.y, r.width, 24f));
            Rect outR = new Rect(r.x, r.y + 28f, r.width, r.height - 28f);
            Rect view = new Rect(0f, 0f, outR.width - 16f, Mathf.Max(targetViewH, outR.height - 4f));
            Widgets.BeginScrollView(outR, ref targetScroll, view);
            float y = 0f;
            void Section(string head, IEnumerable<Thing> list)
            {
                var items = list.Where(t => targetSearch.filter.Matches(LabelOf(t))).ToList();
                if (items.Count == 0) return;
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(1f, 0.6f, 0.45f);
                Widgets.Label(new Rect(0f, y, view.width, 18f), head);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                y += 18f;
                foreach (Thing t in items)
                {
                    Rect row = new Rect(0f, y, view.width, 30f);
                    bool sel = t == (Thing)pawn && corpse == null || t == corpse;
                    if (sel) Widgets.DrawHighlightSelected(row); else Widgets.DrawHighlightIfMouseover(row);
                    Widgets.ThingIcon(new Rect(2f, y + 3f, 24f, 24f), t is Corpse k ? k.InnerPawn : t);
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.Label(new Rect(30f, y, view.width - 30f, 18f).ContractedBy(0f), LabelOf(t).Truncate(view.width - 32f));
                    Text.Font = GameFont.Tiny;
                    GUI.color = Color.gray;
                    Widgets.Label(new Rect(30f, y + 15f, view.width - 30f, 15f), KindOf(t).Truncate(view.width - 32f));
                    GUI.color = Color.white;
                    Text.Font = GameFont.Small;
                    Text.Anchor = TextAnchor.UpperLeft;
                    if (Widgets.ButtonInvisible(row)) Select(t);
                    y += 31f;
                }
                y += 4f;
            }
            Section("DNDM_Console_OnConsole".Translate(), pawnsOn.Cast<Thing>());
            if (ConsoleModule.PageOn("Resurrect")) Section("DNDM_Console_CorpsesOn".Translate(), corpses.Cast<Thing>());
            Section(M != null && M.mapWide ? "DNDM_Console_OnMap".Translate() : "DNDM_Console_InRange".Translate(console.Radius.ToString("0.#")), pawnsNear.Cast<Thing>());
            if (pawnsOn.Count + pawnsNear.Count + corpses.Count == 0)
            {
                GUI.color = Color.gray;
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(0f, y, view.width, 60f), "DNDM_Console_NobodyHere".Translate());
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
                y += 60f;
            }
            targetViewH = y;
            Widgets.EndScrollView();
        }

        static string LabelOf(Thing t) => t is Corpse c ? c.InnerPawn?.LabelShortCap ?? c.LabelCap : t is Pawn p ? p.LabelShortCap : t.LabelCap;

        static string KindOf(Thing t)
        {
            Pawn p = t is Corpse c ? c.InnerPawn : t as Pawn;
            if (p == null) return "";
            if (t is Corpse) return "DNDM_Console_Dead".Translate();
            string s = p.KindLabel;
            if (p.IsPrisonerOfColony) s += ", " + "DNDM_Console_S_Prisoner".Translate();
            else if (p.IsSlaveOfColony) s += ", " + "DNDM_Console_S_Slave".Translate();
            else if (p.Faction != null && p.Faction != Faction.OfPlayer) s += ", " + p.Faction.Name;
            else if (p.Faction == null) s += ", " + "DNDM_Console_S_NoFaction".Translate();
            return s;
        }

        void DrawHeader(Rect r)
        {
            Thing shown = corpse != null ? (Thing)corpse.InnerPawn : pawn;
            if (shown == null) return;
            Widgets.ThingIcon(new Rect(r.x, r.y + 2f, 40f, 40f), shown);
            Text.Font = GameFont.Medium;
            float uw = Mathf.Min(220f, r.width * 0.35f);
            Widgets.Label(new Rect(r.x + 48f, r.y, r.width - 48f - uw, 30f), (shown is Pawn sp ? sp.LabelShortCap : shown.LabelCap).Truncate(r.width - 48f - uw));
            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(r.x + 48f, r.y + 28f, r.width - 48f - uw, 16f), KindOf(corpse != null ? corpse : (Thing)pawn).Truncate(r.width - 48f - uw));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Rect ub = new Rect(r.xMax - uw, r.y + 6f, uw, 30f);
            Last.UndoButton = ub;
            if (undo.Count > 0)
            {
                Step s = undo[undo.Count - 1];
                if (Widgets.ButtonText(ub, "DNDM_Console_Undo".Translate(undo.Count))) Undo();
                TooltipHandler.TipRegion(ub, "DNDM_Console_Undo_Tip".Translate(s.label, s.pawn.LabelShortCap));
            }
            else
            {
                Widgets.ButtonText(ub, "DNDM_Console_UndoNone".Translate(), active: false);
            }
        }

        // ---------------- pages ----------------
        internal List<string> Pages()
        {
            var res = new List<string>();
            if (corpse != null) { res.Add("Corpse"); return res; }
            Pawn p = pawn;
            if (p == null) return res;
            res.Add("Overview");
            if (p.skills != null) res.Add("Skills");
            if (p.story?.traits != null) res.Add("Traits");
            if (p.health != null) res.Add("Health");
            if (p.needs != null && p.needs.AllNeeds.Count > 0) res.Add("Needs");
            if (p.relations != null && (p.RaceProps.Humanlike || p.IsAnimal)) res.Add("Social");
            if (ModsConfig.BiotechActive && p.genes != null && ConsoleModule.PageOn("Genes")) res.Add("Genes");
            if (ModsConfig.IdeologyActive && p.ideo != null && ConsoleModule.PageOn("Faith")) res.Add("Faith");
            if (ModsConfig.RoyaltyActive && p.royalty != null && p.RaceProps.Humanlike && ConsoleModule.PageOn("Royalty")) res.Add("Royalty");
            if (ModsConfig.AnomalyActive && p.RaceProps.Humanlike && ConsoleModule.PageOn("Anomaly")) res.Add("Anomaly");
            if (p.IsAnimal) res.Add("Animal");
            if (p.RaceProps.IsMechanoid) res.Add("Mech");
            return res;
        }

        static string PageLabel(string id)
        {
            switch (id)
            {
                case "Overview": return "DNDM_Console_P_Overview".Translate();
                case "Skills": return "DNDM_Console_P_Skills".Translate();
                case "Traits": return "DNDM_Console_P_Traits".Translate();
                case "Health": return "DNDM_Console_P_Health".Translate();
                case "Needs": return "DNDM_Console_P_Needs".Translate();
                case "Social": return "DNDM_Console_P_Social".Translate();
                case "Genes": return "DNDM_Console_P_Genes".Translate();
                case "Faith": return "DNDM_Console_P_Faith".Translate();
                case "Royalty": return "DNDM_Console_P_Royalty".Translate();
                case "Anomaly": return "DNDM_Console_P_Anomaly".Translate();
                case "Animal": return "DNDM_Console_P_Animal".Translate();
                case "Mech": return "DNDM_Console_P_Mech".Translate();
                case "Corpse": return "DNDM_Console_P_Corpse".Translate();
                default: return "DNDM_Console_P_Log".Translate();
            }
        }

        /// <summary>Page buttons in as many rows as the width needs. Returns the height used.</summary>
        float DrawPageTabs(Rect r)
        {
            List<string> pages = Pages();
            if (!pages.Contains(tab)) tab = pages.FirstOrDefault() ?? "Overview";
            float x = r.x, y = r.y;
            foreach (string id in pages)
            {
                string label = PageLabel(id);
                float w = Mathf.Max(60f, Text.CalcSize(label).x + 18f);
                if (x + w > r.xMax && x > r.x) { x = r.x; y += 28f; }
                Rect b = new Rect(x, y, w, 26f);
                if (tab == id) Widgets.DrawBoxSolid(b, new Color(0.55f, 0.16f, 0.12f, 0.55f));
                if (Widgets.ButtonText(b, label, drawBackground: tab != id))
                {
                    tab = id;
                    pick = Pick.None;
                    ResetFields();
                }
                x += w + 4f;
            }
            return y - r.y + 26f;
        }

        void DrawPage(Rect r)
        {
            switch (tab)
            {
                case "Overview": PageOverview(r); break;
                case "Skills": PageSkills(r); break;
                case "Traits": PageTraits(r); break;
                case "Health": PageHealth(r); break;
                case "Needs": PageNeeds(r); break;
                case "Social": PageSocial(r); break;
                case "Genes": PageGenes(r); break;
                case "Faith": PageFaith(r); break;
                case "Royalty": PageRoyalty(r); break;
                case "Anomaly": PageAnomaly(r); break;
                case "Animal": PageAnimal(r); break;
                case "Mech": PageMech(r); break;
                case "Corpse": PageCorpse(r); break;
                default: PageOverview(r); break;
            }
        }
    }
}
