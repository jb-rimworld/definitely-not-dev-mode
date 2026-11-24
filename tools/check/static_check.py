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
for _up in R.parents:  # faith wave: worktrees sit one level deeper (DNDM_wt/<name>)
    if not DECOMP.exists() and (_up / "_Planung_Hospitality_2026-11-22").exists(): DECOMP = _up / "_Planung_Hospitality_2026-11-22/research/_decomp/_vanilla_1.7"
bad = []

xmls = list((R / "Common").rglob("*.xml")) + list((R / "About").rglob("*.xml")) + [R / "LoadFolders.xml"]
xmls += list((R / "Areas").rglob("*.xml")) if (R / "Areas").exists() else []  # faith wave: conditional area folders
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
    for f in list((R / "Common/Languages" / lang / "Keyed").glob("*.xml")) + list(R.glob("Areas/*/Languages/%s/Keyed/*.xml" % lang)):  # [Genes] + Areas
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
for k in re.findall(r'FaithUtil\.Cmd\([^"]*"(DNDM_[A-Za-z0-9_]+)"', src):  # faith wave: gizmo keys get _Label/_Desc
    used |= {k + "_Label", k + "_Desc"}
for area in ("Ideology", "Royalty"):  # faith wave: Label_<family>
    mf = R / "Source/DNDM" / area / (area + "Module.cs")
    for names in re.findall(r'FamName = \{([^}]*)\}', mf.read_text() if mf.exists() else ""):
        used |= {"DNDM_%s_Label_%s" % (area, n.strip().strip('"')) for n in names.split(",")}
for k in sorted(used):
    if k not in en: bad.append(f"Keyed {k} used in code, missing in English")

for f in list((R / "Common/Languages/German/DefInjected").rglob("*.xml")) + list(R.glob("Areas/*/Languages/German/DefInjected/**/*.xml")):  # faith wave: + Areas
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
    # faith wave (Ideology + Royalty areas): patched / reflected members
    ("RimWorld/RitualOutcomeEffectWorker_FromQuality.cs", r"protected float GetQuality\(LordJob_Ritual jobRitual, float progress\)"),
    ("RimWorld/RitualOutcomeEffectWorker_FromQuality.cs", r"public virtual RitualOutcomePossibility GetOutcome\(float quality, LordJob_Ritual ritual\)"),
    ("RimWorld/RitualOutcomeEffectWorker_FromQuality.cs", r"protected virtual bool OutcomePossible\(RitualOutcomePossibility chance, LordJob_Ritual ritual\)"),
    ("RimWorld/Dialog_ReformIdeo.cs", r"public bool AnyChooseOneChanges"),
    ("RimWorld/Pawn_IdeoTracker.cs", r"private float certaintyInt;"),
    ("RimWorld/CompBiosculpterPod.cs", r"private float currentCycleTicksRemaining;"),
    ("RimWorld/CompRechargeable.cs", r"private int ticksUntilCharged;"),
    ("RimWorld/RoomRequirement.cs", r"public virtual bool Disabled\(Room room, Pawn p = null\)"),
    ("RimWorld/FoodUtility.cs", r"public static bool InappropriateForTitle\(ThingDef food, Pawn p, bool allowIfStarving\)"),
    ("RimWorld/ThoughtWorker_RoyalTitleApparelRequirementNotMet.cs", r"protected override ThoughtState CurrentStateInternal\(Pawn p\)"),
    ("RimWorld/ThoughtWorker_RoyalTitleApparelMinQualityNotMet.cs", r"protected override ThoughtState CurrentStateInternal\(Pawn p\)"),
    ("RimWorld/IdeoDevelopmentTracker.cs", r"public int reformCount;"),
    ("RimWorld/Precept_Relic.cs", r"public Thing GenerateRelic\(\)"),
    ("RimWorld/CompSpawnSubplant.cs", r"public void AddProgress\(float progressPerTick, bool ignoreMultiplier = false\)"),
    ("RimWorld/PawnUtility.cs", r"public static void ChangePsylinkLevel\(this Pawn pawn, int levelOffset, bool sendLetter = true\)"),
    ("RimWorld/Pawn_RoyaltyTracker.cs", r"public void SetTitle\(Faction faction, RoyalTitleDef title, bool grantRewards, bool rewardsOnlyForNewestTitle = false, bool sendLetter = true\)"),
    ("RimWorld/FactionPermit.cs", r"public void ResetCooldown\(\)"),
    ("RimWorld/Ability.cs", r"public void ResetCooldown\(\)"),
]
# [Genes] area Genes (Biotech): patched / reflected / subclassed members
members += [
    ("Verse/PawnGenerator.cs", r"public static void AdjustXenotypeForFactionlessPawn\(Pawn pawn, ref PawnGenerationRequest request, ref XenotypeDef xenotype\)"),
    ("RimWorld/Building_GeneAssembler.cs", r"public int ArchitesRequiredNow =>"),
    ("RimWorld/Building_GeneAssembler.cs", r"public List<Thing> ConnectedFacilities =>"),
    ("RimWorld/Dialog_CreateXenogerm.cs", r"private bool ColonyHasEnoughArchites\(\)"),
    ("RimWorld/Dialog_CreateXenogerm.cs", r"private Building_GeneAssembler geneAssembler;"),
    ("RimWorld/Pawn_MechanitorTracker.cs", r"public bool CanCommandTo\(LocalTargetInfo target\)"),
    ("RimWorld/Pawn_MechanitorTracker.cs", r"private Pawn pawn;"),
    ("RimWorld/Building_GrowthVat.cs", r"private float containedNutrition;"),
    ("RimWorld/Building_GrowthVat.cs", r"protected override void Tick\(\)"),
    ("RimWorld/Building_GrowthVat.cs", r"public const int AgeTicksPerTickInGrowthVat = 20;"),
    ("RimWorld/Building_Enterable.cs", r"protected int startTick = -1;"),
    ("Verse/Pawn_AgeTracker.cs", r"public void Notify_TickedInGrowthVat\(int ticks\)"),
    ("RimWorld/CompGenepackContainer.cs", r"innerContainer.ClearAndDestroyContents\(\);"),
    ("RimWorld/GeneSet.cs", r"if \(!gene.canGenerateInGeneSet\)"),
    ("RimWorld/GeneUtility.cs", r"TryRandomElementByWeight\(\(GeneDef x\) => x.selectionWeight"),
    ("RimWorld/GeneUtility.cs", r"public static void ImplantXenogermItem\(Pawn pawn, Xenogerm xenogerm\)"),
    ("RimWorld/Genepack.cs", r"public void Initialize\(List<GeneDef> genes\)"),
    ("Verse/Hediff_BandNode.cs", r"pawn.mechanitor\?.Notify_BandwidthChanged\(\);"),
    ("MechanitorUtility.cs", r"public static List<RecipeDef> MechRecipes"),
    ("RimWorld/Bill_ProductionMech.cs", r"AddDirectRelation\(PawnRelationDefOf.Overseer, pawn2\)"),
]
# [Genes] every Devil's gene inherits DNDM_GeneBase, and the base carries the NPC/budget/wealth flags
for f, r in trees.items():
    if "Genes" not in f.parts or "Defs" not in f.parts: continue
    for d in r:
        if d.tag != "GeneDef": continue
        if d.get("Name") == "DNDM_GeneBase":
            want = {"biostatCpx": "0", "biostatMet": "0", "biostatArc": "0", "selectionWeight": "0", "canGenerateInGeneSet": "false", "marketValueFactor": "0"}
            for k, v in want.items():
                if d.findtext(k) != v: bad.append(f"DNDM_GeneBase: {k} must be {v}")
        elif d.get("ParentName") != "DNDM_GeneBase" or any(d.find(k) is not None for k in ("biostatCpx", "biostatMet", "biostatArc", "selectionWeight", "canGenerateInGeneSet")):
            bad.append(f"GeneDef {d.findtext('defName')}: must inherit DNDM_GeneBase and not override its flags")
if DECOMP.exists():
    for rel, rx in members:
        f = DECOMP / rel
        if not f.exists() or not re.search(rx, f.read_text()): bad.append(f"decomp: {rel} has no /{rx}/")
else:
    bad.append(f"decompiled source not found at {DECOMP}")

for b in bad: print("FAIL", b)
print(f"{len(trees)} XML files, {len(defs)} defs, {len(en)} keyed keys, {len(used)} keys used in code, {len(members)} members checked: {len(bad)} problem(s)")
sys.exit(1 if bad else 0)
