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
    /// <summary>One thing inside a preset. Thing/stuff are defName strings so missing DLCs/mods simply drop the line.</summary>
    public class CreatorPresetItem
    {
        public string thing;
        public string stuff;
        /// <summary>Target in stacks (stackable things). -1 = preset default.</summary>
        public int stacks = -1;
        /// <summary>Absolute target count. -1 = preset default (stacks for stackables, count otherwise).</summary>
        public int count = -1;
        public string quality;
    }

    /// <summary>
    /// "Devil's Creator" preset: one click adds one bill per thing ("do until X", one stack per run).
    /// Tree: tab (level 1) → group (level 2, optional) → preset. Dynamic presets pull all creatable things of
    /// ThingCategoryDefs, so they include modded items. See _Planung_DevMode/creator/PRESET_VERTRAG.md.
    /// </summary>
    public class CreatorPresetDef : Def
    {
        public string tab = "Items";
        public string group;
        public int order = 100;
        public string quality;
        public int stacks = 1;
        public int count = 1;
        public bool perColonist;
        public bool withAmmo;
        public int maxItems = 60;
        /// <summary>Special dynamic presets: "ColonyAmmo" = CE default ammo for every ranged weapon the colony has.</summary>
        public string special;
        public List<CreatorPresetItem> items = new List<CreatorPresetItem>();
        public List<string> categories = new List<string>();
        public List<string> excludeCategories = new List<string>();
        public List<string> excludeThings = new List<string>();

        [Unsaved] int cachedCountVersion = -1;
        [Unsaved] int cachedCount;
        [Unsaved] string cachedHaystack;

        public static readonly string[] Tabs = { "RawResources", "RawFood", "Meals", "Manufactured", "Medical", "Apparel", "Weapons", "Implants", "Items", "Buildings", "Kits",
            /* [area Gravship/Anomaly] DLC tabs; their presets and tab labels live in Areas/<AreaId> */ "Odyssey", "Anomaly" };

        public bool HasQualityThings => Resolve(null, 1, false, false).Any(l => l.hasQuality);

        /// <summary>Number of lines this preset produces with the current settings/mods (cached per catalog version).</summary>
        public int AvailableCount
        {
            get
            {
                if (cachedCountVersion != ReplicatorCatalog.Version)
                {
                    cachedCountVersion = ReplicatorCatalog.Version;
                    try { cachedCount = special == "ColonyAmmo" ? (CEAmmo.Active ? 1 : 0) : Resolve(null, 1, false, false).Count; }
                    catch (Exception e) { cachedCount = 0; DNDMLog.Warn("Creator: preset " + defName + " failed to resolve: " + e.Message); }
                }
                return cachedCount;
            }
        }

        /// <summary>Lower-case search text: label, group, description, item labels.</summary>
        public string Haystack
        {
            get
            {
                if (cachedHaystack == null)
                {
                    var sb = new System.Text.StringBuilder();
                    sb.Append(label).Append(' ').Append(group).Append(' ').Append(description).Append(' ');
                    foreach (var it in items)
                    {
                        var d = DefDatabase<ThingDef>.GetNamedSilentFail(it.thing ?? "");
                        if (d != null) sb.Append(d.label).Append(' ');
                    }
                    cachedHaystack = sb.ToString().ToLowerInvariant();
                }
                return cachedHaystack;
            }
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (var e in base.ConfigErrors()) yield return e;
            if (!Tabs.Contains(tab)) yield return "unknown tab " + tab;
        }

        public static QualityCategory? ParseQuality(string s)
        {
            if (s.NullOrEmpty()) return null;
            return Enum.TryParse(s, true, out QualityCategory q) ? q : (QualityCategory?)null;
        }

        /// <summary>
        /// Resolves the preset into bill lines. <paramref name="qualityOverride"/> replaces every quality; colonists is
        /// the multiplier used when perColonist applies; ammo lines are added if requested and Combat Extended is active.
        /// </summary>
        public List<CreatorLine> Resolve(QualityCategory? qualityOverride, int colonists, bool perColonistOn, bool ammo, Map map = null)
        {
            var lines = new List<CreatorLine>();
            if (special == "ColonyAmmo")
            {
                if (map != null && CEAmmo.Active) ColonyAmmo(lines, map, Mathf.Max(1, stacks));
                return lines;
            }
            var m = ReplicatorModule.S;
            var defaultQ = ParseQuality(quality) ?? m.defaultQuality;
            int mult = perColonistOn ? Mathf.Max(1, colonists) : 1;
            var visible = ReplicatorCatalog.VisibleSet;

            foreach (var it in items)
            {
                if (it?.thing == null) continue;
                var def = DefDatabase<ThingDef>.GetNamedSilentFail(it.thing);
                if (def == null || !visible.Contains(def)) continue;
                ThingDef st = null;
                if (def.MadeFromStuff)
                {
                    var want = it.stuff != null ? DefDatabase<ThingDef>.GetNamedSilentFail(it.stuff) : null;
                    st = want != null && GenStuff.AllowedStuffsFor(def).Contains(want) ? want : GenStuff.DefaultStuffFor(def);
                }
                bool stackable = CreatorLine.IsStackable(def);
                int target;
                if (it.count > 0) target = it.count;
                else if (stackable) target = Mathf.Max(1, it.stacks > 0 ? it.stacks : stacks) * def.stackLimit;
                else target = Mathf.Max(1, count);
                var q = qualityOverride ?? ParseQuality(it.quality) ?? defaultQ;
                Add(lines, def, st, q, target * mult);
            }

            if (!categories.NullOrEmpty())
            {
                var inc = new HashSet<ThingCategoryDef>();
                foreach (var c in categories)
                {
                    var cd = DefDatabase<ThingCategoryDef>.GetNamedSilentFail(c ?? "");
                    if (cd != null) foreach (var sub in cd.ThisAndChildCategoryDefs) inc.Add(sub);
                }
                foreach (var c in excludeCategories)
                {
                    var cd = DefDatabase<ThingCategoryDef>.GetNamedSilentFail(c ?? "");
                    if (cd != null) foreach (var sub in cd.ThisAndChildCategoryDefs) inc.Remove(sub);
                }
                var exclude = new HashSet<string>(excludeThings ?? new List<string>());
                int added = 0;
                foreach (var e in ReplicatorCatalog.Visible)
                {
                    if (added >= Mathf.Max(1, maxItems)) break;
                    var def = e.def;
                    if (exclude.Contains(def.defName) || def.thingCategories == null) continue;
                    bool hit = false;
                    for (int i = 0; i < def.thingCategories.Count; i++)
                        if (inc.Contains(def.thingCategories[i])) { hit = true; break; }
                    if (!hit) continue;
                    if (lines.Any(l => l.def == def)) continue;
                    int target = e.stackable ? Mathf.Max(1, stacks) * def.stackLimit : Mathf.Max(1, count);
                    Add(lines, def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null, qualityOverride ?? defaultQ, target * mult);
                    added++;
                }
            }

            if (ammo && CEAmmo.Active)
            {
                var weapons = lines.Where(l => l.def.IsRangedWeapon).ToList();
                foreach (var w in weapons)
                {
                    var am = CEAmmo.DefaultAmmoFor(w.def);
                    if (am == null || !CreatorLine.IsStackable(am)) continue;
                    int perGun = Mathf.Clamp(am.stackLimit, 1, 300); // ~300 rounds per gun, fewer for rockets & co.
                    Add(lines, am, null, defaultQ, perGun * Mathf.Max(1, w.target), true);
                }
            }
            return lines;
        }

        /// <summary>Default CE ammo for every ranged weapon worn by colonists or lying around on the map, ~300 rounds per gun.</summary>
        static void ColonyAmmo(List<CreatorLine> lines, Map map, int mult)
        {
            var guns = new Dictionary<ThingDef, int>();
            void Count(Thing t)
            {
                var d = t?.def;
                if (d != null && d.IsRangedWeapon) guns[d] = guns.TryGetValue(d, out int n) ? n + 1 : 1;
            }
            foreach (var p in map.mapPawns.FreeColonistsSpawned)
            {
                var eq = p.equipment?.AllEquipmentListForReading;
                if (eq != null) foreach (var t in eq) Count(t);
                var inv = p.inventory?.GetDirectlyHeldThings();
                if (inv != null) foreach (var t in inv) Count(t);
            }
            foreach (var t in map.listerThings.ThingsInGroup(ThingRequestGroup.Weapon))
                if (!t.IsForbidden(Faction.OfPlayer)) Count(t);
            foreach (var kv in guns.OrderBy(k => k.Key.label))
            {
                var am = CEAmmo.DefaultAmmoFor(kv.Key);
                if (am == null || !CreatorLine.IsStackable(am)) continue;
                Add(lines, am, null, QualityCategory.Normal, Mathf.Clamp(am.stackLimit, 1, 300) * kv.Value * mult, true);
            }
        }

        static void Add(List<CreatorLine> lines, ThingDef def, ThingDef stuff, QualityCategory q, int target, bool isAmmo = false)
        {
            target = Mathf.Clamp(target, 1, 1000000);
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                if (l.def == def && l.stuff == stuff && (!l.hasQuality || l.quality == q))
                {
                    l.target = Mathf.Min(1000000, l.target + target);
                    return;
                }
            }
            lines.Add(new CreatorLine { def = def, stuff = stuff, quality = q, target = target, hasQuality = def.HasComp(typeof(CompQuality)), ammo = isAmmo });
        }
    }

    /// <summary>One resolved bill of a preset.</summary>
    public class CreatorLine
    {
        public ThingDef def;
        public ThingDef stuff;
        public QualityCategory quality;
        public bool hasQuality;
        public bool ammo;
        /// <summary>Total wanted ("do until X" target, or total produced for X-times mode).</summary>
        public int target;

        public static bool IsStackable(ThingDef d) => d != null && d.stackLimit > 1 && d.category == ThingCategory.Item;

        /// <summary>One stack per run for stackables (capped by settings/target), one thing otherwise.</summary>
        public int AmountPerRun
        {
            get
            {
                var m = ReplicatorModule.S;
                int n = IsStackable(def) ? Mathf.Min(def.stackLimit, target) : 1;
                return Mathf.Clamp(n, 1, Mathf.Max(1, m.maxAmount));
            }
        }

        public string Label
        {
            get
            {
                string s = GenLabel.ThingLabel(def, stuff).CapitalizeFirst();
                if (hasQuality) s += " (" + quality.GetLabel() + ")";
                return s;
            }
        }
    }

    /// <summary>Combat Extended ammo lookup via reflection (no hard reference): weapon comp props → ammoSet → ammoTypes[0].ammo.</summary>
    public static class CEAmmo
    {
        static bool? active;
        public static bool Active
        {
            get
            {
                if (active == null) active = ModsConfig.IsActive("CETeam.CombatExtended") || ModsConfig.IsActive("CETeam.CombatExtended_steam");
                return active.Value;
            }
        }

        static readonly Dictionary<ThingDef, ThingDef> cache = new Dictionary<ThingDef, ThingDef>();

        public static ThingDef DefaultAmmoFor(ThingDef weapon)
        {
            if (weapon == null) return null;
            if (cache.TryGetValue(weapon, out var hit)) return hit;
            ThingDef found = null;
            try
            {
                if (weapon.comps != null)
                    foreach (var cp in weapon.comps)
                    {
                        if (cp == null) continue;
                        var f = AccessTools.Field(cp.GetType(), "ammoSet");
                        var set = f?.GetValue(cp);
                        if (set == null) continue;
                        var types = AccessTools.Field(set.GetType(), "ammoTypes")?.GetValue(set) as System.Collections.IList;
                        if (types == null || types.Count == 0) continue;
                        var first = types[0];
                        found = first == null ? null : AccessTools.Field(first.GetType(), "ammo")?.GetValue(first) as ThingDef;
                        if (found != null) break;
                    }
            }
            catch (Exception e) { DNDMLog.Warn("Creator: CE ammo lookup for " + weapon.defName + " failed: " + e.Message); }
            cache[weapon] = found;
            return found;
        }
    }
}
