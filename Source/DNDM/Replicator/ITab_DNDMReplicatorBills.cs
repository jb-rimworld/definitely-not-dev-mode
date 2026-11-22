using System;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace DNDM
{
    /// <summary>
    /// Bills tab of the Devil's Creator. Same look as the vanilla tab, but "Add bill" opens the creator dialog
    /// (free choice or presets) instead of a recipe float menu (no recipe flood, no Harmony on the vanilla tab).
    /// Always the vanilla size: tab mods such as Nice Bill Tab widen ITab_Bills' static WinSize for their own
    /// two-pane layout, which this tab does not use.
    /// </summary>
    public class ITab_DNDMReplicatorBills : ITab_Bills
    {
        public static readonly Vector2 TabSize = new Vector2(420f, 480f);
        public static int MaxBills => ReplicatorModule.S.maxBills;
        Vector2 scroll;
        float viewHeight = 1000f;

        public ITab_DNDMReplicatorBills()
        {
            size = TabSize;
        }

        protected override void UpdateSize()
        {
            base.UpdateSize();
            size = TabSize;
        }

        protected override void FillTab()
        {
            size = TabSize;
            var table = SelThing as Building_WorkTable;
            var stack = table?.billStack;
            if (stack == null) return;
            try
            {
                DrawPaste(table, stack);
                Rect rect = new Rect(0f, 0f, size.x, size.y).ContractedBy(10f);
                Widgets.BeginGroup(rect);
                try
                {
                    Text.Font = GameFont.Small;
                    var addRect = new Rect(0f, 0f, 190f, 29f);
                    if (stack.Count < MaxBills)
                    {
                        if (Widgets.ButtonText(addRect, "DNDM_Replicator_AddBill".Translate()))
                        {
                            if (ReplicatorModule.Recipe == null)
                                Messages.Message("DNDM_Replicator_NoRecipe".Translate(), MessageTypeDefOf.RejectInput, false);
                            else
                                Find.WindowStack.Add(new Dialog_DNDMReplicate(stack, null));
                        }
                        TooltipHandler.TipRegion(addRect, "DNDM_Replicator_AddBill_Tip".Translate());
                    }
                    else
                    {
                        GUI.color = Color.gray;
                        Widgets.Label(addRect, "DNDM_Replicator_TooManyBills".Translate(MaxBills));
                        GUI.color = Color.white;
                    }
                    if (stack.Count > 1)
                    {
                        var clearRect = new Rect(addRect.xMax + 8f, 0f, 120f, 29f);
                        if (Widgets.ButtonText(clearRect, "DNDM_Replicator_ClearBills".Translate()))
                        {
                            var bs = stack;
                            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("DNDM_Replicator_ClearBillsConfirm".Translate(bs.Count),
                                () => { for (int i = bs.Count - 1; i >= 0; i--) bs.Delete(bs[i]); }, destructive: true));
                        }
                    }
                    Text.Anchor = TextAnchor.UpperLeft;
                    GUI.color = Color.white;
                    Rect outRect = new Rect(0f, 35f, rect.width, rect.height - 35f);
                    Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, viewHeight);
                    Widgets.BeginScrollView(outRect, ref scroll, viewRect);
                    float y = 0f;
                    for (int i = 0; i < stack.Count; i++)
                    {
                        Bill bill = stack[i];
                        if (bill == null) continue;
                        Rect r = bill.DoInterface(0f, y, viewRect.width, i);
                        y += r.height + 6f;
                    }
                    if (stack.Count == 0)
                    {
                        GUI.color = Color.gray;
                        Widgets.Label(new Rect(0f, 0f, viewRect.width, 60f), "DNDM_Replicator_NoBillsYet".Translate());
                        GUI.color = Color.white;
                        y = 60f;
                    }
                    if (Event.current.type == EventType.Layout) viewHeight = y + 60f;
                    Widgets.EndScrollView();
                }
                finally
                {
                    Widgets.EndGroup();
                    Text.Anchor = TextAnchor.UpperLeft;
                    Text.Font = GameFont.Small;
                    GUI.color = Color.white;
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[DNDM] Replicator tab: " + e, 0x0DD0BEEF);
            }
        }

        void DrawPaste(Building_WorkTable table, BillStack stack)
        {
            var clip = BillUtility.Clipboard;
            if (clip == null) return;
            Rect rect = new Rect(size.x - 48f, 3f, 24f, 24f);
            bool fits = table.def.AllRecipes.Contains(clip.recipe);
            if (!fits || stack.Count >= MaxBills)
            {
                GUI.color = Color.gray;
                Widgets.DrawTextureFitted(rect, TexButton.Paste, 1f);
                GUI.color = Color.white;
                if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, "ClipboardBillNotAvailableHere".Translate() + ": " + clip.LabelCap);
                return;
            }
            if (Widgets.ButtonImageFitted(rect, TexButton.Paste, Color.white))
            {
                Bill bill = clip.Clone();
                bill.InitializeAfterClone();
                stack.AddBill(bill);
                SoundDefOf.Tick_Low.PlayOneShotOnCamera();
            }
            if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, "PasteBillTip".Translate() + ": " + clip.LabelCap);
        }

        public override void TabUpdate() { }
    }
}
