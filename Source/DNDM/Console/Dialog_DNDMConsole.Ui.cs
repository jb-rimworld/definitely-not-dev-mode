using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Small layout helpers of the console window: a row lister, cached text/number fields, scroll areas and the searchable picker.</summary>
    public partial class Dialog_DNDMConsole
    {
        /// <summary>Row lister inside a column.</summary>
        sealed class Lay
        {
            public float x, y, w;
            public Lay(float x, float y, float w) { this.x = x; this.y = y; this.w = w; }
            public Rect Next(float h = RowH) { var r = new Rect(x, y, w, h); y += h + Gap; return r; }
            public void Skip(float h = 8f) => y += h;
        }

        /// <summary>Splits a row into pieces: fixed widths, the remaining width goes to entries of 0.</summary>
        static Rect[] Cols(Rect r, params float[] widths)
        {
            float fixedW = widths.Where(w => w > 0f).Sum() + Gap * (widths.Length - 1);
            int flex = Mathf.Max(1, widths.Count(w => w <= 0f));
            float fw = Mathf.Max(20f, (r.width - fixedW) / flex);
            var res = new Rect[widths.Length];
            float x = r.x;
            for (int i = 0; i < widths.Length; i++)
            {
                float w = widths[i] > 0f ? widths[i] : fw;
                res[i] = new Rect(x, r.y, w, r.height);
                x += w + Gap;
            }
            return res;
        }

        static void Head(Lay l, string text)
        {
            l.Skip(4f);
            Rect r = l.Next(24f);
            GUI.color = new Color(1f, 0.62f, 0.45f);
            Widgets.Label(r, text);
            GUI.color = new Color(1f, 0.62f, 0.45f, 0.4f);
            Widgets.DrawLineHorizontal(r.x, r.yMax - 1f, r.width);
            GUI.color = Color.white;
        }

        static void Note(Lay l, string text)
        {
            Text.Font = GameFont.Tiny;
            float h = Text.CalcHeight(text, l.w);
            GUI.color = Color.gray;
            Widgets.Label(l.Next(h), text);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }

        static void LabelMid(Rect r, string text, Color? c = null)
        {
            Text.Anchor = TextAnchor.MiddleLeft;
            if (c.HasValue) GUI.color = c.Value;
            Widgets.Label(r, text.Truncate(r.width));
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        // ---------------- fields (buffers reset after every step and on pawn change) ----------------
        readonly Dictionary<string, string> texts = new Dictionary<string, string>();
        readonly Dictionary<string, float> nums = new Dictionary<string, float>();
        readonly Dictionary<string, string> numBufs = new Dictionary<string, string>();

        void ResetFields()
        {
            texts.Clear();
            nums.Clear();
            numBufs.Clear();
        }

        string TextField(Rect r, string key, string initial)
        {
            if (!texts.TryGetValue(key, out string s)) s = initial ?? "";
            s = Widgets.TextField(r, s, 40);
            texts[key] = s;
            return s;
        }

        float NumField(Rect r, string key, float initial, float min, float max)
        {
            if (!nums.TryGetValue(key, out float v)) v = initial;
            numBufs.TryGetValue(key, out string b);
            Widgets.TextFieldNumeric(r, ref v, ref b, min, max);
            nums[key] = v;
            numBufs[key] = b;
            return v;
        }

        int IntField(Rect r, string key, int initial, int min, int max)
        {
            if (!nums.TryGetValue(key, out float fv)) fv = initial;
            int v = Mathf.RoundToInt(fv);
            numBufs.TryGetValue(key, out string b);
            Widgets.TextFieldNumeric(r, ref v, ref b, min, max);
            nums[key] = v;
            numBufs[key] = b;
            return v;
        }

        // ---------------- scroll areas ----------------
        sealed class ScrollState { public Vector2 pos; public float h = 300f; }
        readonly Dictionary<string, ScrollState> scrolls = new Dictionary<string, ScrollState>();

        ScrollState S(string key)
        {
            if (!scrolls.TryGetValue(key, out ScrollState s)) scrolls[key] = s = new ScrollState();
            return s;
        }

        /// <summary>Begins a vertical scroll area; draw rows with the returned lister, then call <see cref="EndScroll"/>.</summary>
        Lay BeginScroll(string key, Rect outR)
        {
            ScrollState s = S(key);
            Rect view = new Rect(0f, 0f, outR.width - 16f, Mathf.Max(s.h, outR.height - 2f));
            Widgets.BeginScrollView(outR, ref s.pos, view);
            return new Lay(0f, 0f, view.width);
        }

        void EndScroll(string key, Lay l)
        {
            S(key).h = l.y + 6f;
            Widgets.EndScrollView();
        }

        // ---------------- searchable picker ----------------
        sealed class PickerState
        {
            public QuickSearchWidget search = new QuickSearchWidget();
            public string lastText;
            public object lastSource;
            public int lastCount = -1;
            public List<int> filtered = new List<int>();
            public Vector2 pos;
        }
        readonly Dictionary<string, PickerState> pickers = new Dictionary<string, PickerState>();

        /// <summary>
        /// Search field + list. Only visible rows are drawn, so lists with thousands of defs stay fast.
        /// <paramref name="state"/> may colour a row and give it a tooltip; a row with a non-null "blocked" reason is greyed and not clickable.
        /// </summary>
        bool Picker<T>(string key, Rect r, IList<T> items, Func<T, string> label, out T picked,
            Func<T, (Color? color, string tip, string blocked)> state = null, string header = null)
        {
            picked = default;
            if (!pickers.TryGetValue(key, out PickerState ps)) pickers[key] = ps = new PickerState();
            float y = r.y;
            if (header != null)
            {
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(1f, 0.62f, 0.45f);
                Widgets.Label(new Rect(r.x, y, r.width, 18f), header);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                y += 18f;
            }
            ps.search.OnGUI(new Rect(r.x, y, r.width, 24f));
            y += 28f;
            string text = ps.search.filter.Text ?? "";
            if (text != ps.lastText || !ReferenceEquals(ps.lastSource, items) || items.Count != ps.lastCount)
            {
                ps.filtered.Clear();
                for (int i = 0; i < items.Count; i++)
                    if (ps.search.filter.Matches(label(items[i]) ?? "")) ps.filtered.Add(i);
                ps.lastText = text;
                ps.lastSource = items;
                ps.lastCount = items.Count;
            }
            Rect outR = new Rect(r.x, y, r.width, r.yMax - y);
            const float rh = 24f;
            Rect view = new Rect(0f, 0f, outR.width - 16f, Mathf.Max(ps.filtered.Count * rh, outR.height - 2f));
            Widgets.DrawMenuSection(outR);
            Widgets.BeginScrollView(outR, ref ps.pos, view);
            int first = Mathf.Max(0, Mathf.FloorToInt(ps.pos.y / rh));
            int last = Mathf.Min(ps.filtered.Count - 1, first + Mathf.CeilToInt(outR.height / rh) + 1);
            bool hit = false;
            for (int n = first; n <= last; n++)
            {
                T item = items[ps.filtered[n]];
                Rect row = new Rect(0f, n * rh, view.width, rh);
                var st = state != null ? state(item) : (null, null, null);
                Widgets.DrawHighlightIfMouseover(row);
                Color c = st.blocked != null ? Color.gray : st.color ?? Color.white;
                LabelMid(new Rect(row.x + 6f, row.y, row.width - 8f, rh), label(item), c);
                string tip = st.blocked ?? st.tip;
                if (!tip.NullOrEmpty()) TooltipHandler.TipRegion(row, tip);
                if (st.blocked == null && Widgets.ButtonInvisible(row)) { picked = item; hit = true; }
            }
            if (ps.filtered.Count == 0)
            {
                GUI.color = Color.gray;
                Widgets.Label(new Rect(6f, 4f, view.width - 8f, 40f), "DNDM_Console_NoMatch".Translate());
                GUI.color = Color.white;
            }
            Widgets.EndScrollView();
            return hit;
        }

        /// <summary>Button that runs a step; greyed with a reason when <paramref name="blocked"/> is set.</summary>
        static bool Btn(Rect r, string label, string tip = null, string blocked = null)
        {
            bool click = Widgets.ButtonText(r, label.Truncate(r.width - 8f), active: blocked == null);
            string t = blocked ?? tip;
            if (!t.NullOrEmpty()) TooltipHandler.TipRegion(r, t);
            return click && blocked == null;
        }
    }
}
