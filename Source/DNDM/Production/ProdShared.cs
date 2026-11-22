using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Modules that rewrite foreign defs (Production, ZeroBuild, Wealth) implement this so they can put the vanilla
    /// state back when their category is switched off. Core only calls <c>Apply()</c> for enabled modules, so without
    /// this a disabled module would keep its changes until the next game start.
    /// </summary>
    public interface IDNDMRestorable
    {
        void RestoreVanilla();
    }

    /// <summary>Puts the vanilla state back for every restorable module whose category is switched off.</summary>
    public static class ProdLifecycle
    {
        public static void RestoreDisabledModules()
        {
            foreach (var m in DNDMRegistry.Modules)
            {
                if (m.enabled || !(m is IDNDMRestorable r)) continue;
                try { r.RestoreVanilla(); }
                catch (Exception e) { DNDMLog.Err("RestoreVanilla " + m.Id + ": " + e); }
            }
        }

        /// <summary>The "Re-apply" button of the module tabs: Core's apply, then the restores Core does not do.</summary>
        public static void ApplyAllNow()
        {
            DNDMApply.All();
            RestoreDisabledModules();
        }
    }

    /// <summary>
    /// Narrow Harmony postfix on <c>DNDMMod.WriteSettings</c> (settings window closed): Core re-applies every ENABLED module
    /// but never tells a disabled one to let go, so Production / ZeroBuild / Wealth are asked to restore here.
    /// Deliberately NOT a patch on <c>DNDMApply.All</c>: that class has a startup constructor which must not be triggered
    /// early by Harmony (defs are not loaded yet while the mod constructor patches).
    /// Skipped (and logged) if the target is missing.
    /// </summary>
    [HarmonyPatch]
    static class ProdShared_RestoreDisabledModules
    {
        static MethodBase Find() => AccessTools.DeclaredMethod(typeof(DNDMMod), "WriteSettings");

        static bool Prepare()
        {
            if (Find() != null) return true;
            DNDMLog.Warn("DNDMMod.WriteSettings not found - disabled Production/ZeroBuild/Wealth modules will only revert on restart.");
            return false;
        }

        static MethodBase TargetMethod() => Find();

        static void Postfix() => ProdLifecycle.RestoreDisabledModules();
    }

    /// <summary>Mod exclusion list (package ids) shared by Production and ZeroBuild.</summary>
    public static class ProdModFilter
    {
        static readonly char[] Separators = { ',', ';', '\n', '\r', '\t', ' ' };

        public static HashSet<string> Parse(string text)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(text)) return set;
            foreach (var part in text.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
                set.Add(part.Trim());
            return set;
        }

        public static string Join(IEnumerable<string> ids) => string.Join(", ", ids.OrderBy(s => s, StringComparer.OrdinalIgnoreCase));

        public static bool IsExcluded(Def d, HashSet<string> set)
        {
            if (set == null || set.Count == 0) return false;
            var pack = d.modContentPack;
            if (pack == null) return false;
            return set.Contains(pack.PackageId ?? "") || set.Contains(pack.PackageIdPlayerFacing ?? "");
        }

        /// <summary>True for defs that belong to this very mod (never touch our own defs).</summary>
        public static bool IsOwnMod(Def d)
        {
            string id = d.modContentPack?.PackageId;
            return id != null && id.IndexOf("definitelynotdevmode", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Opens a menu listing the given mods with a check mark when excluded; a click toggles the mod.</summary>
        public static void OpenPicker(Func<string> getter, Action<string> setter, IEnumerable<ModContentPack> packs)
        {
            var options = new List<FloatMenuOption>();
            foreach (var pack in packs.Where(p => p != null && !string.IsNullOrEmpty(p.PackageId)).Distinct().OrderBy(p => p.Name))
            {
                string id = pack.PackageId;
                bool on = Parse(getter()).Contains(id);
                string label = (on ? "[x] " : "[  ] ") + pack.Name + "  (" + id + ")";
                options.Add(new FloatMenuOption(label, delegate
                {
                    var set = Parse(getter());
                    if (!set.Remove(id)) set.Add(id);
                    setter(Join(set));
                }));
            }
            if (options.Count == 0) options.Add(new FloatMenuOption("-", null));
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }

    /// <summary>Small settings-UI helpers for the Production / ZeroBuild / Wealth tabs.</summary>
    public static class ProdUi
    {
        public static string T(string key) => key.Translate().ToString();

        /// <summary>Logarithmic slider (e.g. 0.1 .. 100) that snaps to friendly values; returns the new value.</summary>
        public static float LogSlider(Listing_Standard l, string label, float value, float min, float max)
        {
            value = Mathf.Clamp(value, min, max);
            l.Label(label + ": x" + value.ToString("0.##"));
            float t = Mathf.Log10(value / min) / Mathf.Log10(max / min);
            float nt = l.Slider(t, 0f, 1f);
            if (Mathf.Abs(nt - t) < 0.0001f) return value;
            return Snap(min * Mathf.Pow(max / min, nt), min, max);
        }

        static float Snap(float v, float min, float max)
        {
            if (v < 1f) v = Mathf.Round(v * 10f) / 10f;
            else if (v < 10f) v = Mathf.Round(v * 2f) / 2f;
            else v = Mathf.Round(v);
            return Mathf.Clamp(v, min, max);
        }

        public static void Hint(Listing_Standard l, string key)
        {
            Text.Font = GameFont.Tiny;
            l.Label(T(key));
            Text.Font = GameFont.Small;
        }
    }
}
