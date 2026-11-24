using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Bridge between the framework's settings (template + per-save profile) and the plain fields the module code reads.
    /// Every registration (DNDMSettingsTable.g.cs) binds one key to one field; <see cref="PullAll"/> copies the current values
    /// into the fields. A change marks the module of the key dirty; dirty modules are re-applied once, when the settings window
    /// is closed (or at once outside the window), so dragging a slider never rebuilds hundreds of defs per frame.
    /// </summary>
    public static class DNDMSync
    {
        sealed class Bind { public string Key; public Type Owner; public Action<object, float> Set; }

        static readonly List<Bind> binds = new List<Bind>();
        static readonly Dictionary<string, Bind> byKey = new Dictionary<string, Bind>();
        static readonly HashSet<DNDMModule> dirty = new HashSet<DNDMModule>();
        static bool dirtyAll, dirtyTabs;

        /// <summary>The object that holds the field of a binding: the settings cache or the module of that type.</summary>
        static object OwnerOf(Type t)
        {
            if (t == typeof(DNDMSettings)) return DNDMMod.Settings;
            foreach (var m in DNDMRegistry.All) if (m.GetType() == t) return m;
            return null;
        }

        static T Inst<T>() where T : class => OwnerOf(typeof(T)) as T;

        static KitSetting Add<T>(KitSetting s, string key, Action<T, float> set) where T : class
        {
            if (s == null) return null;
            var b = new Bind { Key = key, Owner = typeof(T), Set = (o, v) => set((T)o, v) };
            if (!byKey.ContainsKey(key)) { binds.Add(b); byKey[key] = b; }
            return s;
        }

        // registration helpers (called by the generated table): default = the field's current value ---------------------
        public static KitSetting B<T>(KitRegistry r, string sec, string key, Func<T, bool> get, Action<T, bool> set, string label, string desc) where T : class
            => Add<T>(r.Bool(sec, key, Inst<T>() is T o && get(o), label, desc), key, (x, v) => set(x, v >= 0.5f));

        public static KitSetting I<T>(KitRegistry r, string sec, string key, Func<T, int> get, Action<T, int> set, int min, int max, string label, string desc) where T : class
            => Add<T>(r.Int(sec, key, Inst<T>() is T o ? get(o) : min, min, max, label, desc), key, (x, v) => set(x, (int)Math.Round(v)));

        public static KitSetting F<T>(KitRegistry r, string sec, string key, Func<T, float> get, Action<T, float> set, float min, float max, string label, string desc) where T : class
            => Add<T>(r.Float(sec, key, Inst<T>() is T o ? get(o) : min, min, max, label, desc), key, set);

        public static KitSetting P<T>(KitRegistry r, string sec, string key, Func<T, float> get, Action<T, float> set, float min, float max, string label, string desc) where T : class
            => Add<T>(r.Percent(sec, key, Inst<T>() is T o ? get(o) : min, min, max, label, desc), key, set);

        public static KitSetting L<T>(KitRegistry r, string sec, string key, Func<T, float> get, Action<T, float> set, float min, float max, string label, string desc) where T : class
            => Add<T>(r.LogFloat(sec, key, Inst<T>() is T o ? get(o) : min, min, max, label, desc), key, set);

        public static KitSetting E<T, TE>(KitRegistry r, string sec, string key, Func<T, TE> get, Action<T, TE> set, string label, string desc)
            where T : class where TE : struct, IConvertible
            => Add<T>(r.Enum(sec, key, Inst<T>() is T o ? get(o) : default, label, desc), key, (x, v) => set(x, (TE)Enum.ToObject(typeof(TE), (int)Math.Round(v))));

        public static int Count => binds.Count;
        public static IEnumerable<string> Keys => binds.Select(b => b.Key);

        // sync ------------------------------------------------------------------------------------------------------------
        /// <summary>Copies every value of the current profile into its field.</summary>
        public static void PullAll()
        {
            var k = DNDMMod.K;
            if (k == null || k.Blocked) return;
            foreach (var b in binds) Pull(k, b);
        }

        static void Pull(KitMod k, Bind b)
        {
            var o = OwnerOf(b.Owner);
            if (o == null) return;
            try { b.Set(o, k.Get(b.Key)); }
            catch (Exception e) { DNDMLog.Warn("settings: could not apply " + b.Key + ": " + e.Message); }
        }

        /// <summary>The framework reports a change ("dndm.x", "section:x", "profile:loaded").</summary>
        public static void Changed(string key)
        {
            var k = DNDMMod.K;
            if (k == null || string.IsNullOrEmpty(key)) return;
            if (key == "profile:loaded" || key.StartsWith("profile:"))
            {
                PullAll(); dirtyAll = true; dirtyTabs = true;
            }
            else if (key.StartsWith("section:"))
            {
                string id = key.Substring(8);
                var m = DNDMRegistry.All.FirstOrDefault(x => x.SectionId == id);
                if (m != null) dirty.Add(m); else dirtyAll = true;
                dirtyTabs = true;
            }
            else if (byKey.TryGetValue(key, out var b))
            {
                Pull(k, b);
                if (b.Owner == typeof(DNDMSettings) || b.Owner == typeof(WealthModule))
                {
                    if (key == "dndm.useDevilsTab" || key == "dndm.alsoInVanillaTabs") dirtyTabs = true;
                    else if (b.Owner == typeof(WealthModule)) dirty.Add(DNDMRegistry.Get<WealthModule>());
                    else if (key.StartsWith("dndm.tierFactor")) dirtyAll = true;
                    // offStopsStanding / showFlavor are read live
                }
                else if (OwnerOf(b.Owner) is DNDMModule m) dirty.Add(m);
            }
            TryFlush();
        }

        static bool WindowOpen
        {
            get
            {
                try { return Find.WindowStack != null && Find.WindowStack.IsOpen<Dialog_ModSettings>(); }
                catch { return false; }
            }
        }

        /// <summary>Re-applies the dirty modules unless the settings window is still open (then on close).</summary>
        public static void TryFlush()
        {
            if (!dirtyAll && !dirtyTabs && dirty.Count == 0) return;
            if (!DNDMApply.Started || WindowOpen) return;
            var todo = dirtyAll ? DNDMRegistry.Modules.ToList() : dirty.Where(m => DNDMRegistry.Modules.Contains(m)).ToList();
            bool tabs = dirtyTabs || dirtyAll || dirty.Count > 0;
            dirty.Clear(); dirtyAll = false; dirtyTabs = false;
            foreach (var m in todo) DNDMApply.One(m);
            if (tabs) DNDMArchitect.RefreshTabs();
        }

        /// <summary>Re-apply one module at the next flush (window closed).</summary>
        public static void MarkDirty(DNDMModule m) { if (m != null) dirty.Add(m); TryFlush(); }

        /// <summary>True while changes wait for the settings window to close (tests).</summary>
        public static bool Pending => dirtyAll || dirtyTabs || dirty.Count > 0;
    }

    /// <summary>Delivers the settings changes made while the window was open, once it is closed (one cheap check per frame).</summary>
    // FW-REQUEST: a "settings window closed" hook (KitModBase.OnSettingsWindowClosed or change key "window:closed") would replace this
    // patch; see _Planung_Upgrade_2026-11-24/handoff/FW_requests/DefinitelyNotDevMode.md #5.
    [HarmonyPatch(typeof(Root), nameof(Root.Update))]
    static class Patch_DNDMSettingsFlush
    {
        static void Postfix()
        {
            if (!DNDMSync.Pending) return;
            try { DNDMSync.TryFlush(); }
            catch (Exception e) { DNDMMod.K?.Fail(KitMod.Core, "SettingsFlush", e); }
        }
    }
}
