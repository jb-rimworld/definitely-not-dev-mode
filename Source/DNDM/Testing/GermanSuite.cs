#if JB_TESTS
// dndm.german (runs in every `test all`; checks only in a German game, GAME_LANG="German (Deutsch)"): every thing, floor, gene and
// architect family of DNDM that a player sees shows a German label, not the English one of the def files (player review: the Defense
// and Furniture names stayed English). The English labels are read from the mod's own Defs XML.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using JBFramework.Testing;
using Verse;

namespace DNDM.Testing
{
    sealed class GermanSuite : KitTestSuite
    {
        public override string Name => "dndm.german";
        public override int MaxTicks => 600;

        public override IEnumerable<int> Run(TestContext t)
        {
            string lang = LanguageDatabase.activeLanguage?.folderName ?? "";
            if (!lang.StartsWith("German")) { t.Note("not a German game (" + lang + "): nothing to check"); yield break; }
            var english = new Dictionary<string, string>();
            string root = DNDMMod.K.Content.RootDir;
            foreach (var dir in new[] { Path.Combine(root, "Common", "Defs") }.Concat(Directory.Exists(Path.Combine(root, "Areas")) ? Directory.GetDirectories(Path.Combine(root, "Areas")).Select(d => Path.Combine(d, "Defs")) : new string[0]))
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*.xml", SearchOption.AllDirectories))
                {
                    XDocument x;
                    try { x = XDocument.Load(f); } catch { continue; }
                    foreach (var e in x.Root?.Elements() ?? Enumerable.Empty<XElement>())
                    {
                        string n = e.Element("defName")?.Value, l = e.Element("label")?.Value;
                        if (n != null && l != null) english[e.Name.LocalName + "/" + n] = l;
                    }
                }
            }
            t.Check(english.Count > 100, "English labels read from the def files (" + english.Count + ")");
            var same = new List<string>();
            int seen = 0;
            void Look(Def d, string type)
            {
                if (d?.modContentPack != DNDMMod.K.Content) return;
                if (!english.TryGetValue(type + "/" + d.defName, out var en)) return;
                seen++;
                if (string.Equals(d.label, en, System.StringComparison.OrdinalIgnoreCase)) same.Add(d.defName + " \"" + d.label + "\"");
            }
            foreach (var d in DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.BuildableByPlayer || d.category == ThingCategory.Building)) Look(d, "ThingDef");
            foreach (var d in DefDatabase<TerrainDef>.AllDefsListForReading) Look(d, "TerrainDef");
            foreach (var d in DefDatabase<GeneDef>.AllDefsListForReading) Look(d, "GeneDef");
            foreach (var d in DefDatabase<DesignatorDropdownGroupDef>.AllDefsListForReading) Look(d, "DesignatorDropdownGroupDef");
            t.Check(seen > 100 && same.Count == 0, "every DNDM building, floor, gene and family has a German label (" + seen + " looked at"
                + (same.Count > 0 ? "; still English: " + string.Join(", ", same.Take(25)) + (same.Count > 25 ? " …" : "") : "") + ")");
            yield return 1;
        }
    }
}
#endif
