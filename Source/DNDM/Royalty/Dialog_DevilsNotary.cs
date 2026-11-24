using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The Devil's Notary desk: pick a colonist, then per title faction "+honor" buttons and a searchable list of every
    /// awardable title of every faction that has them ("No title" included). Changes apply at once.
    /// </summary>
    public class Dialog_DevilsNotary : Window
    {
        readonly Map map;
        Pawn pawn;
        string search = "";
        Vector2 scroll;
        float viewH = 400f;

        public override Vector2 InitialSize => new Vector2(620f, 640f);

        public Dialog_DevilsNotary(Map map)
        {
            this.map = map;
            pawn = RoyalHelp.Nobles(map).FirstOrDefault();
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            var m = RoyaltyModule.Instance;
            if (m == null) { Close(); return; }
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), "DNDM_Royalty_Notary_Title".Translate());
            Text.Font = GameFont.Small;
            float y = inRect.y + 40f;

            // pawn picker
            Widgets.Label(new Rect(inRect.x, y + 4f, 110f, 26f), "DNDM_Royalty_Notary_Pawn".Translate());
            if (Widgets.ButtonText(new Rect(inRect.x + 115f, y, 240f, 28f), pawn?.LabelShortCap ?? "-"))
            {
                var opts = RoyalHelp.Nobles(map).Select(p => new FloatMenuOption(p.LabelShortCap, () => pawn = p)).ToList();
                if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
            }
            if (pawn != null)
            {
                // the button takes the room right of the pawn picker; a long translation drops to the small font instead of being cut
                string reset = "DNDM_Royalty_Notary_ResetPermits".Translate();
                float bw = Mathf.Min(inRect.width - 365f, Mathf.Max(220f, Text.CalcSize(reset).x + 20f));
                if (Text.CalcSize(reset).x + 12f > bw) Text.Font = GameFont.Tiny;
                bool click = Widgets.ButtonText(new Rect(inRect.xMax - bw, y, bw, 28f), reset);
                Text.Font = GameFont.Small;
                if (click) Messages.Message("DNDM_Royalty_Msg_Permits".Translate(RoyalHelp.ResetPermits(pawn)), MessageTypeDefOf.PositiveEvent, false);
            }
            y += 36f;

            Widgets.Label(new Rect(inRect.x, y + 4f, 110f, 26f), "DNDM_Royalty_Notary_Search".Translate());
            search = Widgets.TextField(new Rect(inRect.x + 115f, y, inRect.width - 115f, 28f), search ?? "");
            y += 36f;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 40f), "DNDM_Royalty_Notary_Warn".Translate());
            GUI.color = Color.white;
            y += 42f;

            if (pawn == null || pawn.royalty == null || pawn.Destroyed) return;
            var outRect = new Rect(inRect.x, y, inRect.width, inRect.yMax - y);
            var view = new Rect(0f, 0f, outRect.width - 18f, viewH);
            Widgets.BeginScrollView(outRect, ref scroll, view);
            float vy = 0f;
            string s = (search ?? "").Trim().ToLowerInvariant();
            foreach (var f in RoyalHelp.TitleFactions())
            {
                var titles = f.def.RoyalTitlesAwardableInSeniorityOrderForReading;
                bool facHit = s.Length == 0 || f.Name.ToLowerInvariant().Contains(s);
                var shown = titles.Where(t => facHit || t.GetLabelFor(pawn).ToLowerInvariant().Contains(s) || t.defName.ToLowerInvariant().Contains(s)).ToList();
                if (!facHit && shown.Count == 0) continue;

                // faction header: name, current title, honor and the three honor buttons
                var cur = pawn.royalty.GetCurrentTitle(f);
                Widgets.DrawLightHighlight(new Rect(0f, vy, view.width, 30f));
                Widgets.Label(new Rect(6f, vy + 4f, view.width - 260f, 26f), "DNDM_Royalty_Notary_Faction".Translate(f.Name, cur != null ? cur.GetLabelCapFor(pawn) : "DNDM_Royalty_Notary_NoTitle".Translate().Resolve(), pawn.royalty.GetFavor(f)));
                float bx = view.width - 252f;
                foreach (int step in m.honorSteps)
                {
                    if (Widgets.ButtonText(new Rect(bx, vy + 2f, 80f, 26f), "+" + step))
                    {
                        pawn.royalty.GainFavor(f, step);
                        Messages.Message("DNDM_Royalty_Msg_Honor".Translate(pawn.LabelShortCap, step, f.Name), pawn, MessageTypeDefOf.PositiveEvent, false);
                    }
                    bx += 84f;
                }
                vy += 32f;

                // titles (lowest first), "No title" on top
                if (cur != null && (facHit || "DNDM_Royalty_Notary_NoTitle".Translate().Resolve().ToLowerInvariant().Contains(s)))
                {
                    if (Widgets.ButtonText(new Rect(20f, vy, view.width - 20f, 26f), "DNDM_Royalty_Notary_RemoveTitle".Translate(), drawBackground: false))
                        pawn.royalty.SetTitle(f, null, grantRewards: false, sendLetter: true);
                    vy += 28f;
                }
                foreach (var t in shown)
                {
                    var r = new Rect(20f, vy, view.width - 20f, 26f);
                    bool isCur = t == cur;
                    if (isCur) Widgets.DrawHighlightSelected(r);
                    else if (Mouse.IsOver(r)) Widgets.DrawHighlight(r);
                    Widgets.Label(new Rect(r.x + 4f, r.y + 3f, r.width - 120f, 24f), "DNDM_Royalty_Notary_TitleRow".Translate(t.GetLabelCapFor(pawn), t.seniority));
                    if (!isCur && Widgets.ButtonText(new Rect(r.xMax - 110f, r.y, 110f, 26f), "DNDM_Royalty_Notary_Grant".Translate()))
                    {
                        pawn.royalty.SetTitle(f, t, grantRewards: m.titleGrantsRewards, rewardsOnlyForNewestTitle: false, sendLetter: true);
                    }
                    vy += 28f;
                }
                vy += 8f;
            }
            viewH = Mathf.Max(vy, 40f);
            Widgets.EndScrollView();
        }
    }
}
