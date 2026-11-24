#!/usr/bin/env python3
"""Static checks for Definitely Not Dev Mode (no game needed). Run: python3 -I tools/check/static_check.py
1. every XML under Common/ and About/ is well-formed
2. every <designatorDropdown> names a DesignatorDropdownGroupDef of this mod or vanilla
3. every Keyed key used in Source/ ("DNDM_...".Translate / Check(l, "DNDM_...") / Slider) exists in English and German
4. English and German Keyed files have the same keys
5. every German DefInjected entry points at a def of this mod
6. every DNDM def that is buildable has label and description (DesignatorDropdownGroupDef / DesignationCategoryDef too)
7. textures: tools/art/needs.py
8. the decompiled 1.7 source has every member this mod patches or reaches by name (list below)
Exit code 0 = all fine."""
import re, sys, subprocess, xml.etree.ElementTree as ET
from pathlib import Path
R = Path(__file__).resolve().parents[2]
DECOMP = R.parent / "_Planung_Hospitality_2026-11-22/research/_decomp/_vanilla_1.7"
if not DECOMP.exists(): DECOMP = R.parent.parent / "_Planung_Hospitality_2026-11-22/research/_decomp/_vanilla_1.7"  # [Console] worktrees live one level deeper
bad = []

xmls = list((R / "Common").rglob("*.xml")) + list((R / "About").rglob("*.xml")) + [R / "LoadFolders.xml"]
trees = {}
for f in xmls:
    try: trees[f] = ET.parse(f).getroot()
    except ET.ParseError as e: bad.append(f"XML {f.relative_to(R)}: {e}")

defs = {}
for f, r in trees.items():
    if "Defs" not in f.parts: continue
    for d in r:
        n = d.findtext("defName")
        if n: defs[(d.tag, n)] = d
groups = {n for (t, n) in defs if t == "DesignatorDropdownGroupDef"}
vanilla_groups = set()
G = Path.home() / "Library/Application Support/Steam/steamapps/common/RimWorld/Data"
for f in G.glob("*/Defs/**/*.xml"):
    vanilla_groups |= set(re.findall(r"<DesignatorDropdownGroupDef[^>]*>\s*<defName>([^<]+)", f.read_text(errors="ignore")))
for (t, n), d in defs.items():
    g = d.findtext("designatorDropdown")
    if g and g not in groups and g not in vanilla_groups: bad.append(f"designatorDropdown {g} of {n} does not exist")
    if t in ("DesignatorDropdownGroupDef", "DesignationCategoryDef") and n.startswith("DNDM_"):
        if not d.findtext("label") or not d.findtext("description"): bad.append(f"{t} {n} lacks label or description")

def keyed(lang):
    k = {}
    for f in (R / "Common/Languages" / lang / "Keyed").glob("*.xml"):
        r = trees.get(f)
        if r is None: continue
        for e in r: k[e.tag] = f.name
    return k
en, de = keyed("English"), keyed("German")
for k in en.keys() - de.keys(): bad.append(f"Keyed {k} missing in German")
for k in de.keys() - en.keys(): bad.append(f"Keyed {k} missing in English")
src = "\n".join(p.read_text() for p in (R / "Source").rglob("*.cs") if "/obj/" not in str(p))
used = set(re.findall(r'"(DNDM_[A-Za-z0-9_]+)"\.(?:Translate|CanTranslate)', src))
used |= set(re.findall(r'(?:Check|Slider|ProdUi\.T|ProdUi\.Hint|TierSliders)\([^"]*"(DNDM_[A-Za-z0-9_]+)"', src))
for k in sorted(used):
    if k not in en: bad.append(f"Keyed {k} used in code, missing in English")

for f in (R / "Common/Languages/German/DefInjected").rglob("*.xml"):
    r = trees.get(f)
    if r is None: continue
    typ = f.parent.name
    for e in r:
        n = e.tag.split(".")[0]
        if not any(t == typ and dn == n for (t, dn) in defs):
            bad.append(f"DefInjected {f.relative_to(R)}: {e.tag} -> no {typ} {n}")

p = subprocess.run([sys.executable, "-I", str(R / "tools/art/needs.py")], capture_output=True, text=True)
if p.returncode != 0: bad.append("textures: " + p.stdout.strip().splitlines()[-1])

members = [  # file, regex that must match (signature as patched / reflected)
    ("Verse/DesignationCategoryDef.cs", r"private void ResolveDesignators\(\)"),
    ("Verse/DesignationCategoryDef.cs", r"public List<Designator> AllResolvedDesignators"),
    ("RimWorld/MainTabWindow_Architect.cs", r"private void CacheDesPanels\(\)"),
    ("RimWorld/MainTabWindow_Architect.cs", r"private List<ArchitectCategoryTab> desPanelsCached"),
    ("RimWorld/Designator_Dropdown.cs", r"private Designator activeDesignator;"),
    ("RimWorld/Designator_Dropdown.cs", r"public void SetActiveDesignator\(Designator des, bool explicitySet = true\)"),
    ("RimWorld/Designator_Build.cs", r"private bool writeStuff;"),
    ("RimWorld/Designator_Build.cs", r"public void SetStuffDef\(ThingDef stuffDef\)"),
    ("Verse/PlaceWorker.cs", r"public virtual bool IsBuildDesignatorVisible\(BuildableDef def\)"),
    ("Verse/PlaceWorker.cs", r"public virtual AcceptanceReport AllowsPlacing\(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null\)"),
    ("RimWorld/CostListCalculator.cs", r"public static List<ThingDefCountClass> CostListAdjusted\(this BuildableDef entDef, ThingDef stuff, bool errorOnNullStuff = true\)"),
    ("RimWorld/GenConstruct.cs", r"public static bool BlocksConstruction\(Thing constructible, Thing t\)"),
    ("RimWorld/Building_Door.cs", r"public override void ExposeData\(\)"),
    ("RimWorld/ResearchManager.cs", r"public void FinishProject\(ResearchProjectDef proj"),
    ("Verse/Building.cs", r"public void ChangePaint\(ColorDef colorDef\)"),
    ("Verse/Building.cs", r"mode != DestroyMode.WillReplace"),
    ("RimWorld/CompPowerBattery.cs", r"public void SetStoredEnergyPct\(float pct\)"),
    ("RimWorld/StorageSettings.cs", r"public void CopyFrom\(StorageSettings other\)"),
    ("RimWorld/BillStack.cs", r"public void AddBill\(Bill bill\)"),
    ("Verse/Gizmo.cs", r"public virtual void ProcessGroupInput\(Event ev, List<Gizmo> group\)"),
    ("Verse/WipeMode.cs", r"VanishOrMoveAside"),
    # [Console] patched getters and the debug-action calls the console window reuses
    ("Verse/Pawn.cs", r"public WorkTags CombinedDisabledWorkTags"), ("Verse/Pawn.cs", r"public List<WorkTypeDef> GetDisabledWorkTypes\(bool permanentOnly = false\)"),
    ("Verse/Pawn_AgeTracker.cs", r"public void DebugSetAge\(long finalAgeTicks\)"), ("RimWorld/Pawn_IdeoTracker.cs", r"public void Debug_ReduceCertainty\(float amt\)"),
    ("RimWorld/InteractionWorker_RecruitAttempt.cs", r"public static void DoRecruit\(Pawn recruiter, Pawn recruitee, bool useAudiovisualEffects = true\)"),
    ("RimWorld/ResurrectionUtility.cs", r"public static bool TryResurrect\(Pawn pawn, ResurrectionParams parms = null\)"),
    ("RimWorld/Pawn_RoyaltyTracker.cs", r"public void SetTitle\(Faction faction, RoyalTitleDef title, bool grantRewards, bool rewardsOnlyForNewestTitle = false, bool sendLetter = true\)"),
    ("Verse/Hediff_Psylink.cs", r"public void ChangeLevel\(int levelOffset, bool sendLetter\)"), ("RimWorld/Pawn_GeneTracker.cs", r"public void SetXenotypeDirect\(XenotypeDef xenotype\)"),
    ("RimWorld/MutantUtility.cs", r"public static void SetPawnAsMutantInstantly\(Pawn pawn, MutantDef mutant"), ("RimWorld/Thought_MemorySocial.cs", r"public float opinionOffset;"),
]
if DECOMP.exists():
    for rel, rx in members:
        f = DECOMP / rel
        if not f.exists() or not re.search(rx, f.read_text()): bad.append(f"decomp: {rel} has no /{rx}/")
else:
    bad.append(f"decompiled source not found at {DECOMP}")

for b in bad: print("FAIL", b)
print(f"{len(trees)} XML files, {len(defs)} defs, {len(en)} keyed keys, {len(used)} keys used in code, {len(members)} members checked: {len(bad)} problem(s)")
sys.exit(1 if bad else 0)
