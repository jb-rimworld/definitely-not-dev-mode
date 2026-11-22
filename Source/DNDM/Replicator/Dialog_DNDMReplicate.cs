using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace DNDM
{
    /// <summary>
    /// "What are we definitely not creating today?" Two modes:
    /// Free choice: search list of every creatable thing + amount/stuff/quality + repeat mode (do until X / X times / forever).
    /// Presets: tree (tab → group → preset) of CreatorPresetDefs; one click adds one bill per thing ("do until X", one stack per run).
    /// Add creates bills; editing changes an existing one (free mode only). Cancel creates nothing.
    /// All heavy work (filtering, resolving) happens only when input changes, never per frame.
    /// </summary>
    public class Dialog_DNDMReplicate : Window
    {
        enum Mode { Free, Presets }

        const float RowH = 28f;
        const float TreeRowH = 26f;
        static readonly int[] QuickAmounts = { 1, 10, 100, 1000, 10000 };
        static readonly int[] Multipliers = { 1, 2, 5, 10 };

        // remembered between openings (per game session)
        static Mode lastMode = Mode.Free;
        static readonly HashSet<string> expanded = new HashSet<string>();

        readonly BillStack stack;
        readonly Bill_DNDMReplicate editing;
        readonly QuickSearchWidget search = new QuickSearchWidget();
        Mode mode;

        // ---- free choice ----
        List<ReplicatorEntry> filtered = new List<ReplicatorEntry>();
        int lastVersion = -1;
        ThingCategoryDef categoryFilter;
        bool needsRefilter = true;

        ReplicatorEntry selected;
        ThingDef stuff;
        QualityCategory quality;
        int amount = 1;
        string amountBuffer = "1";
        Vector2 listScroll;
        Vector2 descScroll;
        int scrollToIndex = -1;
        BillRepeatModeDef repeatMode;
        int repeatX = 1;
        string repeatXBuffer = "1";
        bool repeatXTouched;

        string cachedInfo;
        bool infoDirty = true;

        // ---- presets ----
        sealed class TreeRow
        {
            public int level;
            public string key;
            public string label;
            public int count;
            public CreatorPresetDef preset;
        }
        List<TreeRow> treeRows = new List<TreeRow>();
        bool treeDirty = true;
        Vector2 treeScroll;
        Vector2 linesScroll;
        CreatorPresetDef preset;
        QualityCategory? presetQuality;
        BillRepeatModeDef presetRepeat;
        int presetMult = 1;
        bool presetPerColonist;
        bool presetAmmo;
        bool skipExisting = true;
        List<CreatorLine> presetLines = new List<CreatorLine>();
        bool linesDirty = true;
        int colonists = 1;
        bool scrollTreeToSelection = true;

        public override Vector2 InitialSize => new Vector2(Mathf.Min(920f, UI.screenWidth - 40f), Mathf.Min(700f, UI.screenHeight - 40f));
        // Window draws CommonSearchWidget itself (once per frame). We only move it to the top of the left column
        // instead of the default bottom-left spot (which would sit on the Cancel button). Never draw it a second time.
        public override QuickSearchWidget CommonSearchWidget => search;
        const float CatButtonW = 170f;
        const float TopY = 74f; // title 34 + mode buttons 32 + gap

        protected override Rect QuickSearchWidgetRect(Rect winRect, Rect inRect)
        {
            float leftW = Mathf.Floor(inRect.width * 0.5f);
            float w = mode == Mode.Free ? leftW - CatButtonW - 8f : leftW;
            return new Rect(inRect.x, inRect.y + TopY + 1f, Mathf.Max(80f, w), 24f);
        }

        public override void Notify_CommonSearchChanged()
        {
            needsRefilter = true;
            treeDirty = true;
        }

        public Dialog_DNDMReplicate(BillStack stack, Bill_DNDMReplicate editing)
        {
            this.stack = stack;
            this.editing = editing;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            draggable = true;
            onlyOneOfTypeAllowed = true;
            forcePause = false;
            search.maxSearchTextLength = 60;
            quality = ReplicatorModule.S.defaultQuality;
            repeatMode = BillRepeatModeDefOf.TargetCount;
            presetRepeat = BillRepeatModeDefOf.TargetCount;
            mode = editing != null ? Mode.Free : lastMode;
            try { colonists = Mathf.Max(1, (stack?.billGiver as Thing)?.Map?.mapPawns?.FreeColonistsCount ?? 1); } catch { colonists = 1; }
            if (editing != null && editing.targetDef != null)
            {
                selected = ReplicatorCatalog.All.FirstOrDefault(e => e.def == editing.targetDef)
                           ?? new ReplicatorEntry { def = editing.targetDef, label = editing.targetDef.LabelCap.ToString(), modName = editing.targetDef.modContentPack?.Name ?? "?", mod = editing.targetDef.modContentPack, stackable = CreatorLine.IsStackable(editing.targetDef), minified = editing.targetDef.category == ThingCategory.Building, hasQuality = editing.targetDef.HasComp(typeof(CompQuality)) };
                stuff = editing.stuffDef;
                quality = editing.quality;
                SetAmount(editing.amount);
                repeatMode = editing.repeatMode ?? BillRepeatModeDefOf.TargetCount;
                int x = repeatMode == BillRepeatModeDefOf.TargetCount ? editing.targetCount : editing.repeatCount;
                SetRepeatX(x);
                repeatXTouched = true;
            }
        }

        public override void PostOpen()
        {
            base.PostOpen();
            try { search.Focus(); } catch { }
            Refilter();
            if (selected != null) scrollToIndex = filtered.IndexOf(selected);
        }

        public override void PostClose()
        {
            base.PostClose();
            if (editing == null) lastMode = mode;
        }

        public override void OnAcceptKeyPressed()
        {
            if (mode == Mode.Free && selected != null) Accept();
            else if (mode == Mode.Presets && preset != null) AcceptPreset();
        }

        // ================================================================== filtering (free)

        void Refilter()
        {
            needsRefilter = false;
            lastVersion = ReplicatorCatalog.Version;
            string q = (search.filter.Text ?? "").Trim().ToLowerInvariant();
            string[] tokens = q.Length == 0 ? Array.Empty<string>() : q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var first = new List<ReplicatorEntry>();
            var rest = new List<ReplicatorEntry>();
            foreach (var e in ReplicatorCatalog.Visible)
            {
                if (categoryFilter != null && e.topCategory != categoryFilter) continue;
                bool ok = true;
                for (int i = 0; i < tokens.Length; i++)
                    if (e.haystack.IndexOf(tokens[i], StringComparison.Ordinal) < 0) { ok = false; break; }
                if (!ok) continue;
                if (q.Length > 0 && e.labelLower.StartsWith(q, StringComparison.Ordinal)) first.Add(e); else rest.Add(e);
            }
            first.AddRange(rest);
            filtered = first;
            if (mode == Mode.Free) search.noResultsMatched = filtered.Count == 0;
            listScroll = Vector2.zero;
        }

        void Select(ReplicatorEntry e)
        {
            if (e == null || e == selected) return;
            selected = e;
            descScroll = Vector2.zero;
            stuff = e.def.MadeFromStuff ? (e.defaultStuff ?? GenStuff.DefaultStuffFor(e.def)) : null;
            // sensible default amount: one full stack for stackables, one thing otherwise
            SetAmount(e.stackable ? Mathf.Min(e.def.stackLimit, MaxFor(e)) : 1);
            if (!repeatXTouched) SetRepeatX(repeatMode == BillRepeatModeDefOf.TargetCount ? amount : 1);
            infoDirty = true;
        }

        int MaxFor(ReplicatorEntry e)
        {
            var m = ReplicatorModule.S;
            int max = m.maxAmount;
            if (e != null && !e.stackable) max = Mathf.Min(max, m.maxSeparate);
            return Mathf.Max(1, max);
        }

        void SetAmount(int n)
        {
            amount = Mathf.Clamp(n, 1, MaxFor(selected));
            amountBuffer = amount.ToString();
            if (!repeatXTouched && repeatMode == BillRepeatModeDefOf.TargetCount) SetRepeatX(amount);
            infoDirty = true;
        }

        void SetRepeatX(int n)
        {
            repeatX = Mathf.Clamp(n, 1, 999999);
            repeatXBuffer = repeatX.ToString();
            infoDirty = true;
        }

        // ================================================================== drawing (common)

        public override void DoWindowContents(Rect inRect)
        {
            try
            {
                if (mode == Mode.Free && (needsRefilter || lastVersion != ReplicatorCatalog.Version)) Refilter();
                if (mode == Mode.Presets && (treeDirty || lastVersion != ReplicatorCatalog.Version)) RebuildTree();

                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 40f, 34f),
                    (editing != null ? "DNDM_Replicator_DialogTitleEdit" : "DNDM_Replicator_DialogTitle").Translate());
                Text.Font = GameFont.Small;

                DrawModeButtons(new Rect(inRect.x, inRect.y + 36f, inRect.width, 30f));

                float top = inRect.y + TopY;
                float bottomH = 40f;
                float leftW = Mathf.Floor(inRect.width * 0.5f);
                var left = new Rect(inRect.x, top, leftW, inRect.height - (top - inRect.y) - bottomH - 6f);
                var right = new Rect(left.xMax + 12f, top, inRect.width - leftW - 12f, left.height);

                if (mode == Mode.Free)
                {
                    DrawLeft(left);
                    DrawRight(right);
                }
                else
                {
                    DrawTree(left);
                    DrawPreset(right);
                }
                DrawBottom(new Rect(inRect.x, inRect.yMax - bottomH, inRect.width, bottomH));
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[DNDM] Creator dialog: " + e, 0x0DD0BEF0);
            }
            finally
            {
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
            }
        }

        void DrawModeButtons(Rect r)
        {
            float w = 200f;
            var free = new Rect(r.x, r.y, w, r.height);
            var pre = new Rect(free.xMax + 6f, r.y, w, r.height);
            DrawModeButton(free, "DNDM_Creator_ModeFree", Mode.Free, true);
            DrawModeButton(pre, "DNDM_Creator_ModePresets", Mode.Presets, editing == null);
            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            Text.Anchor = TextAnchor.MiddleLeft;
            var hint = new Rect(pre.xMax + 12f, r.y, r.xMax - pre.xMax - 12f, r.height);
            Widgets.Label(hint, (mode == Mode.Free ? "DNDM_Creator_ModeFreeHint" : "DNDM_Creator_ModePresetsHint").Translate().ToString().Truncate(hint.width));
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }

        void DrawModeButton(Rect r, string key, Mode m, bool enabled)
        {
            bool on = mode == m;
            if (on) Widgets.DrawBoxSolid(r, new Color(1f, 1f, 1f, 0.12f));
            if (Widgets.ButtonText(r, key.Translate(), drawBackground: true, doMouseoverSound: true, active: enabled) && enabled && !on)
            {
                mode = m;
                needsRefilter = true;
                treeDirty = true;
                search.noResultsMatched = false;
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
            if (on) Widgets.DrawBox(r, 2);
            if (!enabled && Mouse.IsOver(r)) TooltipHandler.TipRegion(r, "DNDM_Creator_PresetsWhileEditing".Translate());
        }

        // ================================================================== free choice

        void DrawLeft(Rect r)
        {
            // search (drawn by Window via CommonSearchWidget/QuickSearchWidgetRect) + category
            var catRect = new Rect(r.xMax - CatButtonW, r.y, CatButtonW, 26f);
            string catLabel = categoryFilter != null ? categoryFilter.LabelCap.ToString() : "DNDM_Replicator_AllCategories".Translate().ToString();
            if (Widgets.ButtonText(catRect, catLabel.Truncate(catRect.width - 12f)))
                OpenCategoryMenu();

            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(r.x, r.y + 28f, r.width, 18f),
                "DNDM_Replicator_Matches".Translate(filtered.Count.ToString("N0"), ReplicatorCatalog.Visible.Count.ToString("N0")));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;

            var outRect = new Rect(r.x, r.y + 48f, r.width, r.height - 48f);
            Widgets.DrawMenuSection(outRect);
            outRect = outRect.ContractedBy(2f);
            var view = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(filtered.Count * RowH, outRect.height));
            if (scrollToIndex >= 0)
            {
                listScroll.y = Mathf.Max(0f, scrollToIndex * RowH - outRect.height / 2f);
                scrollToIndex = -1;
            }
            Widgets.BeginScrollView(outRect, ref listScroll, view);
            try
            {
                if (filtered.Count == 0)
                {
                    GUI.color = Color.gray;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(new Rect(0f, 0f, view.width, 60f), "DNDM_Replicator_NoMatches".Translate());
                    Text.Anchor = TextAnchor.UpperLeft;
                    GUI.color = Color.white;
                }
                int firstRow = Mathf.Max(0, Mathf.FloorToInt(listScroll.y / RowH));
                int lastRow = Mathf.Min(filtered.Count - 1, Mathf.CeilToInt((listScroll.y + outRect.height) / RowH));
                for (int i = firstRow; i <= lastRow; i++)
                    DrawRow(new Rect(0f, i * RowH, view.width, RowH), filtered[i], i);
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }

        void DrawRow(Rect row, ReplicatorEntry e, int index)
        {
            if (e == null || e.def == null) return;
            if (index % 2 == 1) Widgets.DrawAltRect(row);
            if (e == selected) Widgets.DrawHighlightSelected(row);
            else Widgets.DrawHighlightIfMouseover(row);

            var icon = new Rect(row.x + 4f, row.y + 2f, RowH - 4f, RowH - 4f);
            Widgets.ThingIcon(icon, e.def, e.defaultStuff);

            var info = new Rect(row.xMax - 26f, row.y + 2f, 24f, 24f);
            float modW = Mathf.Min(140f, row.width * 0.32f);
            var labelRect = new Rect(icon.xMax + 6f, row.y, row.width - icon.width - modW - 44f, row.height);
            var modRect = new Rect(labelRect.xMax + 4f, row.y, modW, row.height);

            Text.Anchor = TextAnchor.MiddleLeft;
            bool broken = ReplicatorCatalog.IsBroken(e.def);
            if (broken) GUI.color = ColorLibrary.RedReadable;
            Widgets.Label(labelRect, e.label.Truncate(labelRect.width));
            GUI.color = new Color(0.65f, 0.65f, 0.65f);
            Text.Font = GameFont.Tiny;
            string tag = e.minified ? "DNDM_Replicator_TagMinified".Translate().ToString()
                       : e.stackable ? "x" + e.def.stackLimit : "";
            Widgets.Label(modRect, (e.modName + (tag.Length > 0 ? " · " + tag : "")).Truncate(modRect.width));
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            Widgets.InfoCardButton(info.x, info.y, e.def, e.defaultStuff);
            var click = new Rect(row.x, row.y, row.width - 30f, row.height);
            if (Widgets.ButtonInvisible(click))
            {
                Select(e);
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
        }

        void OpenCategoryMenu()
        {
            var opts = new List<FloatMenuOption>
            {
                new FloatMenuOption("DNDM_Replicator_AllCategories".Translate(), () => { categoryFilter = null; needsRefilter = true; })
            };
            foreach (var cat in ReplicatorCatalog.Visible.Select(e => e.topCategory).Where(c => c != null).Distinct().OrderBy(c => c.label))
            {
                var c = cat;
                int count = ReplicatorCatalog.Visible.Count(e => e.topCategory == c);
                opts.Add(new FloatMenuOption(c.LabelCap + " (" + count + ")", () => { categoryFilter = c; needsRefilter = true; }));
            }
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        void DrawRight(Rect r)
        {
            Widgets.DrawMenuSection(r);
            r = r.ContractedBy(10f);
            if (selected == null || selected.def == null)
            {
                GUI.color = Color.gray;
                Widgets.Label(r, "DNDM_Replicator_PickSomething".Translate());
                GUI.color = Color.white;
                return;
            }
            var def = selected.def;
            float y = r.y;

            // header: icon + name
            var big = new Rect(r.x, y, 64f, 64f);
            Widgets.ThingIcon(big, def, stuff);
            Text.Font = GameFont.Medium;
            var nameRect = new Rect(big.xMax + 10f, y, r.width - 74f - 28f, 40f);
            Widgets.Label(nameRect, GenLabel.ThingLabel(def, stuff).CapitalizeFirst().Truncate(nameRect.width));
            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(big.xMax + 10f, y + 38f, r.width - 74f, 26f), (selected.modName + " · " + def.defName).Truncate(r.width - 74f));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Widgets.InfoCardButton(r.xMax - 24f, y, def, stuff);
            y += 68f;

            // description (short, scrollable)
            var descRect = new Rect(r.x, y, r.width, 54f);
            Text.Font = GameFont.Tiny;
            Widgets.LabelScrollable(descRect, def.description ?? "", ref descScroll);
            Text.Font = GameFont.Small;
            y += 58f;

            // stuff
            if (def.MadeFromStuff)
            {
                var row = new Rect(r.x, y, r.width, 28f);
                Widgets.Label(row.LeftPartPixels(110f), "DNDM_Replicator_Stuff".Translate());
                var btn = new Rect(row.x + 110f, row.y, row.width - 110f, 28f);
                if (Widgets.ButtonText(btn, (stuff != null ? stuff.LabelAsStuff.CapitalizeFirst() : "-").Truncate(btn.width - 10f)))
                    OpenStuffMenu(def);
                y += 32f;
            }

            // quality
            if (selected.hasQuality)
            {
                var row = new Rect(r.x, y, r.width, 28f);
                Widgets.Label(row.LeftPartPixels(110f), "DNDM_Replicator_Quality".Translate());
                var btn = new Rect(row.x + 110f, row.y, row.width - 110f, 28f);
                if (ReplicatorModule.S.allowQualityChoice)
                {
                    if (Widgets.ButtonText(btn, quality.GetLabel().CapitalizeFirst()))
                    {
                        var opts = new List<FloatMenuOption>();
                        foreach (QualityCategory q in Enum.GetValues(typeof(QualityCategory)))
                        {
                            var qq = q;
                            opts.Add(new FloatMenuOption(qq.GetLabel().CapitalizeFirst(), () => { quality = qq; infoDirty = true; }));
                        }
                        Find.WindowStack.Add(new FloatMenu(opts));
                    }
                }
                else
                {
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.Label(btn, ReplicatorModule.S.defaultQuality.GetLabel().CapitalizeFirst() + " " + "DNDM_Replicator_QualityFixed".Translate());
                    Text.Anchor = TextAnchor.UpperLeft;
                }
                y += 32f;
            }

            // amount per run
            int max = MaxFor(selected);
            Widgets.Label(new Rect(r.x, y, r.width, 24f), "DNDM_Replicator_Amount".Translate(max.ToString("N0")));
            y += 24f;
            var minus = new Rect(r.x, y, 30f, 28f);
            var field = new Rect(minus.xMax + 4f, y, r.width - 76f, 28f);
            var plus = new Rect(field.xMax + 4f, y, 30f, 28f);
            int mult = GenUI.CurrentAdjustmentMultiplier();
            if (Widgets.ButtonText(minus, "-")) SetAmount(amount - mult);
            int before = amount;
            Widgets.TextFieldNumeric(field, ref amount, ref amountBuffer, 1f, max);
            if (amount != before)
            {
                infoDirty = true;
                if (!repeatXTouched && repeatMode == BillRepeatModeDefOf.TargetCount) SetRepeatX(amount);
            }
            if (Widgets.ButtonText(plus, "+")) SetAmount(amount + mult);
            y += 32f;

            // quick buttons
            var quick = new List<(string label, int value)>();
            foreach (int v in QuickAmounts) if (v <= max) quick.Add((v.ToString("N0"), v));
            if (selected.stackable && def.stackLimit <= max && !QuickAmounts.Contains(def.stackLimit)) quick.Add(("DNDM_Replicator_OneStack".Translate().ToString(), def.stackLimit));
            if (!QuickAmounts.Contains(max)) quick.Add(("DNDM_Replicator_MaxBtn".Translate().ToString(), max));
            int perRow = 4;
            float bw = (r.width - (perRow - 1) * 4f) / perRow;
            for (int i = 0; i < quick.Count; i++)
            {
                var b = new Rect(r.x + (i % perRow) * (bw + 4f), y + (i / perRow) * 30f, bw, 26f);
                if (Widgets.ButtonText(b, quick[i].label)) SetAmount(quick[i].value);
            }
            y += ((quick.Count + perRow - 1) / perRow) * 30f + 4f;

            // repeat mode: do until X (default) / do X times / forever
            y = DrawRepeatRow(r.x, y, r.width, repeatMode, m => { repeatMode = m; if (!repeatXTouched) SetRepeatX(m == BillRepeatModeDefOf.TargetCount ? amount : 1); infoDirty = true; });
            if (repeatMode != BillRepeatModeDefOf.Forever)
            {
                var xLabel = new Rect(r.x, y, 110f, 28f);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(xLabel, (repeatMode == BillRepeatModeDefOf.TargetCount ? "DNDM_Creator_TargetX" : "DNDM_Creator_TimesX").Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                var xField = new Rect(r.x + 110f, y, r.width - 110f, 28f);
                int bx = repeatX;
                Widgets.TextFieldNumeric(xField, ref repeatX, ref repeatXBuffer, 1f, 999999f);
                if (bx != repeatX) { repeatXTouched = true; infoDirty = true; }
                y += 32f;
            }

            // info (output split, value, work)
            if (infoDirty) RebuildInfo();
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            Widgets.Label(new Rect(r.x, y, r.width, Mathf.Max(20f, r.yMax - y)), cachedInfo ?? "");
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }

        /// <summary>"Repeat:" label + mode dropdown. Returns the new y.</summary>
        static float DrawRepeatRow(float x, float y, float width, BillRepeatModeDef current, Action<BillRepeatModeDef> set)
        {
            var label = new Rect(x, y, 110f, 28f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(label, "DNDM_Creator_Repeat".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            var btn = new Rect(x + 110f, y, width - 110f, 28f);
            if (Widgets.ButtonText(btn, RepeatLabel(current).Truncate(btn.width - 10f)))
            {
                var opts = new List<FloatMenuOption>();
                foreach (var m in new[] { BillRepeatModeDefOf.TargetCount, BillRepeatModeDefOf.RepeatCount, BillRepeatModeDefOf.Forever })
                {
                    var mm = m;
                    opts.Add(new FloatMenuOption(RepeatLabel(mm), () => set(mm)));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            return y + 32f;
        }

        static string RepeatLabel(BillRepeatModeDef m)
        {
            if (m == BillRepeatModeDefOf.TargetCount) return "DNDM_Creator_RepeatUntil".Translate();
            if (m == BillRepeatModeDefOf.RepeatCount) return "DNDM_Creator_RepeatTimes".Translate();
            if (m == BillRepeatModeDefOf.Forever) return "DNDM_Creator_RepeatForever".Translate();
            return m?.LabelCap ?? "?";
        }

        void OpenStuffMenu(ThingDef def)
        {
            var opts = new List<FloatMenuOption>();
            foreach (var s in GenStuff.AllowedStuffsFor(def).OrderBy(s => s.label))
            {
                var ss = s;
                opts.Add(new FloatMenuOption(ss.LabelAsStuff.CapitalizeFirst(), () => { stuff = ss; infoDirty = true; }, ss));
            }
            if (opts.Count == 0) opts.Add(new FloatMenuOption("NoneBrackets".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        void RebuildInfo()
        {
            infoDirty = false;
            if (selected?.def == null) { cachedInfo = null; return; }
            var def = selected.def;
            var m = ReplicatorModule.S;
            var sb = new System.Text.StringBuilder();
            try
            {
                if (selected.stackable)
                {
                    int stacks = Mathf.CeilToInt(amount / (float)Mathf.Max(1, def.stackLimit));
                    sb.AppendLine("DNDM_Replicator_InfoStacks".Translate(stacks.ToString("N0"), def.stackLimit.ToString("N0")));
                }
                else
                {
                    sb.AppendLine("DNDM_Replicator_InfoSeparate".Translate(amount.ToString("N0")));
                    if (selected.minified) sb.AppendLine("DNDM_Replicator_InfoMinified".Translate());
                }
                if (repeatMode == BillRepeatModeDefOf.TargetCount) sb.AppendLine("DNDM_Creator_InfoUntil".Translate(repeatX.ToString("N0")));
                else if (repeatMode == BillRepeatModeDefOf.RepeatCount) sb.AppendLine("DNDM_Creator_InfoTimes".Translate(repeatX.ToString("N0"), ((long)repeatX * amount).ToString("N0")));
                else sb.AppendLine("DNDM_Creator_InfoForever".Translate());
                float value = def.GetStatValueAbstract(StatDefOf.MarketValue, stuff) * amount;
                sb.AppendLine("DNDM_Replicator_InfoValue".Translate(value.ToStringMoney()));
                if (m.workPerSilver <= 0f) sb.AppendLine("DNDM_Replicator_InfoInstant".Translate());
                else
                {
                    float work = m.workPerSilver * value;
                    int tier = (stack?.billGiver as Thing)?.def?.GetModExtension<DNDMDefExtension>()?.tier ?? 0;
                    work /= Mathf.Max(0.01f, DNDMMod.Settings?.Tier(tier) ?? 1f);
                    sb.AppendLine("DNDM_Replicator_InfoWork".Translate(Mathf.Max(1f, work).ToStringWorkAmount()));
                }
                if (ReplicatorCatalog.IsBroken(def)) sb.AppendLine("DNDM_Replicator_InfoBroken".Translate());
            }
            catch (Exception e)
            {
                sb.AppendLine("?? " + e.Message);
            }
            cachedInfo = sb.ToString().TrimEnd();
        }

        // ================================================================== presets: tree

        void RebuildTree()
        {
            treeDirty = false;
            lastVersion = ReplicatorCatalog.Version;
            string q = (search.filter.Text ?? "").Trim().ToLowerInvariant();
            string[] tokens = q.Length == 0 ? Array.Empty<string>() : q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            bool searching = tokens.Length > 0;
            var rows = new List<TreeRow>();
            var all = DefDatabase<CreatorPresetDef>.AllDefsListForReading;
            int shown = 0;
            foreach (var tab in CreatorPresetDef.Tabs)
            {
                var inTab = new List<CreatorPresetDef>();
                foreach (var p in all)
                {
                    if (p.tab != tab || p.AvailableCount == 0) continue;
                    bool ok = true;
                    for (int i = 0; i < tokens.Length; i++)
                        if (p.Haystack.IndexOf(tokens[i], StringComparison.Ordinal) < 0) { ok = false; break; }
                    if (ok) inTab.Add(p);
                }
                if (inTab.Count == 0) continue;
                shown += inTab.Count;
                string tabKey = "T:" + tab;
                bool tabOpen = searching || expanded.Contains(tabKey);
                rows.Add(new TreeRow { level = 0, key = tabKey, label = ("DNDM_Creator_Tab_" + tab).Translate(), count = inTab.Count });
                if (!tabOpen) continue;
                // groups first (ordered by their smallest order), then loose presets
                var groups = inTab.Where(p => !p.group.NullOrEmpty())
                                  .GroupBy(p => p.group)
                                  .OrderBy(g => g.Min(p => p.order)).ThenBy(g => g.Key);
                foreach (var g in groups)
                {
                    string gKey = tabKey + "/" + g.Key;
                    bool gOpen = searching || expanded.Contains(gKey);
                    rows.Add(new TreeRow { level = 1, key = gKey, label = g.Key.CapitalizeFirst(), count = g.Count() });
                    if (!gOpen) continue;
                    foreach (var p in g.OrderBy(p => p.order).ThenBy(p => p.label))
                        rows.Add(new TreeRow { level = 2, key = p.defName, label = p.LabelCap, count = p.AvailableCount, preset = p });
                }
                foreach (var p in inTab.Where(p => p.group.NullOrEmpty()).OrderBy(p => p.order).ThenBy(p => p.label))
                    rows.Add(new TreeRow { level = 1, key = p.defName, label = p.LabelCap, count = p.AvailableCount, preset = p });
            }
            treeRows = rows;
            search.noResultsMatched = shown == 0;
            if (scrollTreeToSelection && preset != null)
            {
                scrollTreeToSelection = false;
                int idx = rows.FindIndex(r => r.preset == preset);
                if (idx >= 0) treeScroll.y = Mathf.Max(0f, idx * TreeRowH - 120f);
            }
        }

        void DrawTree(Rect r)
        {
            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            int total = DefDatabase<CreatorPresetDef>.DefCount;
            Widgets.Label(new Rect(r.x, r.y + 28f, r.width, 18f), "DNDM_Creator_PresetCount".Translate(total.ToString("N0")));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;

            var outRect = new Rect(r.x, r.y + 48f, r.width, r.height - 48f);
            Widgets.DrawMenuSection(outRect);
            outRect = outRect.ContractedBy(2f);
            var view = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(treeRows.Count * TreeRowH, outRect.height));
            Widgets.BeginScrollView(outRect, ref treeScroll, view);
            try
            {
                if (treeRows.Count == 0)
                {
                    GUI.color = Color.gray;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(new Rect(0f, 0f, view.width, 60f), "DNDM_Creator_NoPresets".Translate());
                    Text.Anchor = TextAnchor.UpperLeft;
                    GUI.color = Color.white;
                }
                int firstRow = Mathf.Max(0, Mathf.FloorToInt(treeScroll.y / TreeRowH));
                int lastRow = Mathf.Min(treeRows.Count - 1, Mathf.CeilToInt((treeScroll.y + outRect.height) / TreeRowH));
                for (int i = firstRow; i <= lastRow; i++)
                    DrawTreeRow(new Rect(0f, i * TreeRowH, view.width, TreeRowH), treeRows[i], i);
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }

        void DrawTreeRow(Rect row, TreeRow t, int index)
        {
            if (index % 2 == 1) Widgets.DrawAltRect(row);
            bool isSel = t.preset != null && t.preset == preset;
            if (isSel) Widgets.DrawHighlightSelected(row);
            else Widgets.DrawHighlightIfMouseover(row);
            float x = row.x + 4f + t.level * 18f;
            bool folder = t.preset == null;
            if (folder)
            {
                bool open = expanded.Contains(t.key) || (search.filter.Text ?? "").Trim().Length > 0;
                var arrow = new Rect(x, row.y + 5f, 16f, 16f);
                GUI.DrawTexture(arrow, open ? TexButton.Collapse : TexButton.Reveal);
                x += 20f;
            }
            else
            {
                // first item of the preset as icon
                var first = FirstThing(t.preset);
                if (first != null) Widgets.ThingIcon(new Rect(x, row.y + 2f, 22f, 22f), first);
                x += 26f;
            }
            var labelRect = new Rect(x, row.y, row.xMax - x - 44f, row.height);
            Text.Anchor = TextAnchor.MiddleLeft;
            if (t.level == 0) GUI.color = new Color(1f, 0.85f, 0.55f);
            Widgets.Label(labelRect, t.label.Truncate(labelRect.width));
            GUI.color = new Color(0.6f, 0.6f, 0.6f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(row.xMax - 44f, row.y, 40f, row.height), t.count.ToString());
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if (t.preset != null && !t.preset.description.NullOrEmpty() && Mouse.IsOver(row))
                TooltipHandler.TipRegion(row, t.preset.description);
            if (Widgets.ButtonInvisible(row))
            {
                if (folder)
                {
                    if (!expanded.Remove(t.key)) expanded.Add(t.key);
                    treeDirty = true;
                }
                else SelectPreset(t.preset);
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
        }

        static readonly Dictionary<CreatorPresetDef, ThingDef> firstThingCache = new Dictionary<CreatorPresetDef, ThingDef>();
        static ThingDef FirstThing(CreatorPresetDef p)
        {
            if (p == null) return null;
            if (!firstThingCache.TryGetValue(p, out var d))
            {
                try { d = p.Resolve(null, 1, false, false).FirstOrDefault()?.def; } catch { d = null; }
                firstThingCache[p] = d;
            }
            return d;
        }

        void SelectPreset(CreatorPresetDef p)
        {
            if (p == null || p == preset) return;
            preset = p;
            presetQuality = null;
            presetMult = 1;
            presetPerColonist = p.perColonist;
            presetAmmo = p.withAmmo;
            linesScroll = Vector2.zero;
            linesDirty = true;
        }

        // ================================================================== presets: detail

        void DrawPreset(Rect r)
        {
            Widgets.DrawMenuSection(r);
            r = r.ContractedBy(10f);
            if (preset == null)
            {
                GUI.color = Color.gray;
                Widgets.Label(r, "DNDM_Creator_PickPreset".Translate());
                GUI.color = Color.white;
                return;
            }
            if (linesDirty) RebuildLines();
            float y = r.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(r.x, y, r.width, 34f), preset.LabelCap.ToString().Truncate(r.width));
            Text.Font = GameFont.Small;
            y += 34f;
            if (!preset.description.NullOrEmpty())
            {
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.8f, 0.8f, 0.8f);
                float h = Mathf.Min(44f, Text.CalcHeight(preset.description, r.width));
                Widgets.Label(new Rect(r.x, y, r.width, h), preset.description);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                y += h + 4f;
            }

            // quality override
            bool anyQuality = presetLines.Any(l => l.hasQuality);
            if (anyQuality && ReplicatorModule.S.allowQualityChoice)
            {
                var row = new Rect(r.x, y, r.width, 28f);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(row.LeftPartPixels(110f), "DNDM_Replicator_Quality".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                var btn = new Rect(row.x + 110f, row.y, row.width - 110f, 28f);
                string ql = presetQuality.HasValue ? presetQuality.Value.GetLabel().CapitalizeFirst() : "DNDM_Creator_PresetQuality".Translate().ToString();
                if (Widgets.ButtonText(btn, ql))
                {
                    var opts = new List<FloatMenuOption> { new FloatMenuOption("DNDM_Creator_PresetQuality".Translate(), () => { presetQuality = null; linesDirty = true; }) };
                    foreach (QualityCategory q in Enum.GetValues(typeof(QualityCategory)))
                    {
                        var qq = q;
                        opts.Add(new FloatMenuOption(qq.GetLabel().CapitalizeFirst(), () => { presetQuality = qq; linesDirty = true; }));
                    }
                    Find.WindowStack.Add(new FloatMenu(opts));
                }
                y += 32f;
            }

            // repeat mode
            y = DrawRepeatRow(r.x, y, r.width, presetRepeat, m => { presetRepeat = m; });

            // multiplier
            {
                var lab = new Rect(r.x, y, 110f, 28f);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(lab, "DNDM_Creator_Multiplier".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                float bw = (r.width - 110f - (Multipliers.Length - 1) * 4f) / Multipliers.Length;
                for (int i = 0; i < Multipliers.Length; i++)
                {
                    var b = new Rect(r.x + 110f + i * (bw + 4f), y, bw, 28f);
                    if (presetMult == Multipliers[i]) Widgets.DrawBoxSolid(b, new Color(1f, 1f, 1f, 0.15f));
                    if (Widgets.ButtonText(b, "×" + Multipliers[i])) { presetMult = Multipliers[i]; linesDirty = true; }
                }
                y += 32f;
            }

            // toggles
            bool pc = presetPerColonist;
            Widgets.CheckboxLabeled(new Rect(r.x, y, r.width, 24f), "DNDM_Creator_PerColonist".Translate(colonists), ref presetPerColonist);
            if (pc != presetPerColonist) linesDirty = true;
            y += 26f;
            if (CEAmmo.Active && presetLines.Any(l => l.def.IsRangedWeapon) || presetLines.Any(l => l.ammo))
            {
                bool am = presetAmmo;
                Widgets.CheckboxLabeled(new Rect(r.x, y, r.width, 24f), "DNDM_Creator_WithAmmo".Translate(), ref presetAmmo);
                if (am != presetAmmo) linesDirty = true;
                y += 26f;
            }
            Widgets.CheckboxLabeled(new Rect(r.x, y, r.width, 24f), "DNDM_Creator_SkipExisting".Translate(), ref skipExisting);
            y += 28f;

            // lines
            int free = Mathf.Max(0, ITab_DNDMReplicatorBills.MaxBills - (stack?.Count ?? 0));
            int willAdd = Mathf.Min(free, CountToAdd());
            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(r.x, y, r.width, 18f), "DNDM_Creator_LinesInfo".Translate(presetLines.Count, willAdd, stack?.Count ?? 0, ITab_DNDMReplicatorBills.MaxBills));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            y += 20f;
            var outRect = new Rect(r.x, y, r.width, r.yMax - y);
            if (outRect.height < 40f) return;
            Widgets.DrawMenuSection(outRect);
            outRect = outRect.ContractedBy(2f);
            var view = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(presetLines.Count * 24f, outRect.height));
            Widgets.BeginScrollView(outRect, ref linesScroll, view);
            try
            {
                int firstRow = Mathf.Max(0, Mathf.FloorToInt(linesScroll.y / 24f));
                int lastRow = Mathf.Min(presetLines.Count - 1, Mathf.CeilToInt((linesScroll.y + outRect.height) / 24f));
                for (int i = firstRow; i <= lastRow; i++)
                {
                    var l = presetLines[i];
                    var row = new Rect(0f, i * 24f, view.width, 24f);
                    if (i % 2 == 1) Widgets.DrawAltRect(row);
                    bool exists = skipExisting && HasBillFor(l);
                    Widgets.ThingIcon(new Rect(row.x + 2f, row.y + 1f, 22f, 22f), l.def, l.stuff);
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Text.Font = GameFont.Tiny;
                    if (exists) GUI.color = Color.gray;
                    var lr = new Rect(row.x + 28f, row.y, row.width - 28f - 90f, row.height);
                    Widgets.Label(lr, (l.Label + (exists ? " · " + "DNDM_Creator_AlreadyBilled".Translate() : "")).Truncate(lr.width));
                    Text.Anchor = TextAnchor.MiddleRight;
                    Widgets.Label(new Rect(row.xMax - 90f, row.y, 86f, row.height), TargetText(l));
                    Text.Anchor = TextAnchor.UpperLeft;
                    Text.Font = GameFont.Small;
                    GUI.color = Color.white;
                    if (Mouse.IsOver(row)) TooltipHandler.TipRegion(row, l.def.description ?? "");
                }
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }

        string TargetText(CreatorLine l)
        {
            if (presetRepeat == BillRepeatModeDefOf.Forever) return "×" + l.AmountPerRun.ToString("N0") + " ∞";
            if (presetRepeat == BillRepeatModeDefOf.RepeatCount)
                return Mathf.CeilToInt(l.target / (float)l.AmountPerRun) + " × " + l.AmountPerRun.ToString("N0");
            return "→ " + l.target.ToString("N0");
        }

        void RebuildLines()
        {
            linesDirty = false;
            try
            {
                var lines = preset.Resolve(presetQuality, colonists, presetPerColonist, presetAmmo, (stack?.billGiver as Thing)?.Map);
                if (presetMult > 1) foreach (var l in lines) l.target = Mathf.Min(1000000, l.target * presetMult);
                presetLines = lines;
            }
            catch (Exception e)
            {
                presetLines = new List<CreatorLine>();
                Log.ErrorOnce("[DNDM] Creator preset " + preset?.defName + ": " + e, 0x0DD0BEF1);
            }
        }

        bool HasBillFor(CreatorLine l) => CreatorBills.HasBillFor(stack, l);

        int CountToAdd()
        {
            int n = 0;
            foreach (var l in presetLines) if (!(skipExisting && HasBillFor(l))) n++;
            return n;
        }

        // ================================================================== bottom + accept

        void DrawBottom(Rect r)
        {
            var cancel = new Rect(r.x, r.y, 160f, r.height);
            var add = new Rect(r.xMax - 240f, r.y, 240f, r.height);
            if (Widgets.ButtonText(cancel, "CancelButton".Translate()))
            {
                Close();
                return;
            }
            if (mode == Mode.Free)
            {
                bool can = selected != null && stack != null;
                string addLabel = (editing != null ? "DNDM_Replicator_ApplyBtn" : "DNDM_Replicator_AddBtn").Translate();
                if (Widgets.ButtonText(add, addLabel, active: can) && can) Accept();
                if (!can && Mouse.IsOver(add)) TooltipHandler.TipRegion(add, "DNDM_Replicator_PickSomething".Translate());
            }
            else
            {
                int free = Mathf.Max(0, ITab_DNDMReplicatorBills.MaxBills - (stack?.Count ?? 0));
                int n = preset == null ? 0 : Mathf.Min(free, CountToAdd());
                bool can = n > 0 && stack != null;
                if (Widgets.ButtonText(add, "DNDM_Creator_AddPresetBtn".Translate(n), active: can) && can) AcceptPreset();
                if (!can && Mouse.IsOver(add))
                    TooltipHandler.TipRegion(add, preset == null ? "DNDM_Creator_PickPreset".Translate() : free == 0 ? "DNDM_Replicator_TooManyBills".Translate(ITab_DNDMReplicatorBills.MaxBills) : "DNDM_Creator_NothingNew".Translate());
            }
        }

        bool GiverGone()
        {
            if (stack?.billGiver is Thing giver && (giver.Destroyed || !giver.Spawned))
            {
                Close();
                return true;
            }
            return false;
        }

        void Accept()
        {
            if (selected?.def == null || stack == null || GiverGone()) return;
            var def = selected.def;
            var useStuff = def.MadeFromStuff ? (stuff ?? GenStuff.DefaultStuffFor(def)) : null;
            if (!ReplicatorCatalog.TestMake(def, useStuff, out string err))
            {
                infoDirty = true;
                Messages.Message("DNDM_Replicator_CannotMake".Translate(selected.label, err ?? "?"), MessageTypeDefOf.RejectInput, false);
                return;
            }
            amount = Mathf.Clamp(amount, 1, MaxFor(selected));
            Bill_DNDMReplicate bill;
            if (editing != null && !editing.deleted)
            {
                bill = editing;
                bill.SetTarget(def, useStuff, amount, quality);
            }
            else
            {
                if (ReplicatorModule.Recipe == null)
                {
                    Messages.Message("DNDM_Replicator_NoRecipe".Translate(), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                if (stack.Count >= ITab_DNDMReplicatorBills.MaxBills)
                {
                    Messages.Message("DNDM_Replicator_TooManyBills".Translate(ITab_DNDMReplicatorBills.MaxBills), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                bill = new Bill_DNDMReplicate(ReplicatorModule.Recipe);
                bill.SetTarget(def, useStuff, amount, quality);
                stack.AddBill(bill);
            }
            CreatorBills.ApplyRepeat(bill, repeatMode, repeatX, amount);
            SoundDefOf.Click.PlayOneShotOnCamera();
            Close();
        }

        void AcceptPreset()
        {
            if (preset == null || stack == null || GiverGone()) return;
            if (ReplicatorModule.Recipe == null)
            {
                Messages.Message("DNDM_Replicator_NoRecipe".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (linesDirty) RebuildLines();
            var r = CreatorBills.AddLines(stack, presetLines, presetRepeat, skipExisting);
            int added = r.added, skipped = r.skipped, failed = r.failed, capped = r.capped;
            string msg = "DNDM_Creator_PresetAdded".Translate(added, preset.LabelCap);
            if (skipped > 0) msg += " " + "DNDM_Creator_PresetSkipped".Translate(skipped);
            if (capped > 0) msg += " " + "DNDM_Creator_PresetCapped".Translate(capped, ITab_DNDMReplicatorBills.MaxBills);
            if (failed > 0) msg += " " + "DNDM_Creator_PresetFailed".Translate(failed);
            Messages.Message(msg, added > 0 ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.RejectInput, false);
            if (added > 0)
            {
                SoundDefOf.Click.PlayOneShotOnCamera();
                Close();
            }
        }
    }
}
