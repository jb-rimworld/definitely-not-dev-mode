using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>One replicable thing, with everything the dialog needs precomputed (no per-frame work).</summary>
    public sealed class ReplicatorEntry
    {
        public ThingDef def;
        public string label;
        /// <summary>Lower-case haystack: label, defName, mod name, category labels.</summary>
        public string haystack;
        public string labelLower;
        public string modName;
        public ModContentPack mod;
        public ThingCategoryDef topCategory;
        public ThingDef defaultStuff;
        public bool minified;
        public bool stackable;
        public bool hasQuality;
    }

    /// <summary>
    /// Builds the list of replicable things once (lazily, after defs are loaded) and filters it by the module settings.
    /// Criteria: haulable items, or minifiable buildings; never pawns, plants, corpses, frames, blueprints,
    /// unfinished things, minified wrappers, gene containers without genes, or DNDM's own defs.
    /// </summary>
    public static class ReplicatorCatalog
    {
        static List<ReplicatorEntry> all;
        static List<ReplicatorEntry> visible;
        static HashSet<ThingDef> visibleSet;
        static int version;
        static readonly HashSet<ThingDef> broken = new HashSet<ThingDef>();

        /// <summary>Bumped whenever the visible list may have changed; dialogs compare against it.</summary>
        public static int Version => version;

        public static void Invalidate()
        {
            visible = null;
            visibleSet = null;
            version++;
        }

        public static bool IsBroken(ThingDef d) => d != null && broken.Contains(d);

        public static List<ReplicatorEntry> All
        {
            get
            {
                if (all == null) Build();
                return all;
            }
        }

        /// <summary>Entries allowed by the current settings (cached until <see cref="Invalidate"/>).</summary>
        public static List<ReplicatorEntry> Visible
        {
            get
            {
                if (visible == null)
                {
                    var m = ReplicatorModule.S;
                    var list = new List<ReplicatorEntry>();
                    foreach (var e in All)
                    {
                        try
                        {
                            if (e.minified && !m.includeMinified) continue;
                            if (m.IsModExcluded(e.mod)) continue;
                            list.Add(e);
                        }
                        catch (Exception ex) { DNDMLog.Warn("Replicator: entry " + e?.def?.defName + " filtered out: " + ex.Message); }
                    }
                    visible = list;
                }
                return visible;
            }
        }

        /// <summary>Defs of <see cref="Visible"/> as a set (for preset resolution).</summary>
        public static HashSet<ThingDef> VisibleSet
        {
            get
            {
                if (visibleSet == null) visibleSet = new HashSet<ThingDef>(Visible.Select(e => e.def));
                return visibleSet;
            }
        }

        public static bool IsReplicable(ThingDef d)
        {
            if (d == null || d.thingClass == null || d.graphicData == null) return false;
            var dext = d.GetModExtension<DNDMDefExtension>();
            if (dext != null && !(dext.category == "Armory" && d.category == ThingCategory.Item)) return false;   // 2.2: the Devil's gear may be created
            if (d.race != null || d.plant != null || d.IsCorpse || d.isUnfinishedThing || d.IsBlueprint || d.IsFrame) return false;
            if (d.destroyOnDrop) return false;
            var tc = d.thingClass;
            if (typeof(Pawn).IsAssignableFrom(tc) || typeof(MinifiedThing).IsAssignableFrom(tc) || typeof(UnfinishedThing).IsAssignableFrom(tc)
                || typeof(Corpse).IsAssignableFrom(tc) || typeof(Filth).IsAssignableFrom(tc) || typeof(Projectile).IsAssignableFrom(tc)
                || typeof(Xenogerm).IsAssignableFrom(tc) || typeof(HumanEmbryo).IsAssignableFrom(tc) || typeof(HumanOvum).IsAssignableFrom(tc))
                return false;
            if (d.category == ThingCategory.Item) return d.EverHaulable;
            if (d.category == ThingCategory.Building) return d.Minifiable;
            return false;
        }

        static void Build()
        {
            var list = new List<ReplicatorEntry>();
            int skipped = 0;
            foreach (var d in DefDatabase<ThingDef>.AllDefs)
            {
                try
                {
                    if (!IsReplicable(d)) continue;
                    list.Add(MakeEntry(d));
                }
                catch (Exception e)
                {
                    skipped++;
                    if (skipped <= 5) DNDMLog.Warn("Replicator: skipped " + d?.defName + ": " + e.Message);
                }
            }
            list.Sort((a, b) => string.Compare(a.label, b.label, StringComparison.CurrentCultureIgnoreCase));
            all = list;
            visible = null;
            visibleSet = null;
            version++;
            DNDMLog.Msg("Replicator: " + list.Count + " replicable things indexed" + (skipped > 0 ? " (" + skipped + " skipped)" : "") + ".");
        }

        static ReplicatorEntry MakeEntry(ThingDef d)
        {
            var e = new ReplicatorEntry
            {
                def = d,
                label = d.LabelCap.ToString(),
                mod = d.modContentPack,
                modName = d.modContentPack?.Name ?? "?",
                minified = d.category == ThingCategory.Building,
                stackable = d.stackLimit > 1 && d.category == ThingCategory.Item,
                hasQuality = d.HasComp(typeof(CompQuality)),
                defaultStuff = d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null,
            };
            if (e.label.NullOrEmpty()) e.label = d.defName;
            e.labelLower = e.label.ToLowerInvariant();
            var sb = new System.Text.StringBuilder();
            sb.Append(e.labelLower).Append(' ').Append(d.defName.ToLowerInvariant()).Append(' ').Append(e.modName.ToLowerInvariant());
            var cat = d.FirstThingCategory;
            int guard = 0;
            while (cat != null && guard++ < 20)
            {
                if (!cat.label.NullOrEmpty()) sb.Append(' ').Append(cat.label.ToLowerInvariant());
                if (cat.parent == null || cat.parent == ThingCategoryDefOf.Root) { e.topCategory = cat; break; }
                cat = cat.parent;
            }
            e.haystack = sb.ToString();
            return e;
        }

        /// <summary>Mods (by content pack) that contribute replicable things, with counts; for the exclusion list.</summary>
        static List<(ModContentPack mod, int count)> modsCache;
        public static List<(ModContentPack mod, int count)> ModsWithThings()
        {
            if (modsCache == null)
                modsCache = All.Where(e => e.mod != null)
                               .GroupBy(e => e.mod)
                               .OrderBy(g => g.Key.IsOfficialMod ? 0 : 1).ThenBy(g => g.Key.Name)
                               .Select(g => (g.Key, g.Count()))
                               .ToList();
            return modsCache;
        }

        /// <summary>Safety net: can this thing be made at all? Remembers failures so the list can flag them.</summary>
        public static bool TestMake(ThingDef def, ThingDef stuff, out string error)
        {
            error = null;
            if (def == null) { error = "null"; return false; }
            try
            {
                var t = ThingMaker.MakeThing(def, stuff);
                if (t == null) { error = "ThingMaker returned null"; broken.Add(def); return false; }
                return true;
            }
            catch (Exception e)
            {
                broken.Add(def);
                error = e.GetType().Name + ": " + e.Message;
                DNDMLog.Warn("Replicator: " + def.defName + " cannot be made: " + e);
                return false;
            }
        }
    }
}
