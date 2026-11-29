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
9. conditional areas Areas/<AreaId>/: tools/check/areas_check.py (LoadFolders <-> DNDMAreas.All <-> modules, references
   available under each area's condition, EN/DE parity per scope, textures, no defName collisions with each other or vanilla/DLC)
10. Other mods areas: tools/check/othermods_check.py
11. the JB Framework settings table and its English/German texts are generated and current: tools/settings/gen.py --check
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
src = "\n".join(p.read_text() for p in (R / "Source").rglob("*.cs") if "/obj/" not in str(p) and "/Testing/" not in str(p))  # test code (JB_TESTS) never ships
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
    # [areas Gravship/Anomaly] patched or reached by name
    ("RimWorld/RitualOutcomeEffectWorker_GravshipLaunch.cs", r"public override void Apply\(float progress, Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual\)"),
    ("Verse/WorldComponent_GravshipController.cs", r"private void LandingEnded\(\)"),
    ("Verse/WorldComponent_GravshipController.cs", r"private Gravship gravship;"),
    ("Verse/WorldComponent_GravshipController.cs", r"private bool mapHasGravAnchor;"),
    ("Verse/WorldComponent_GravshipController.cs", r"public void InitiateTakeoff\(Building_GravEngine engine, PlanetTile targetTile\)"),
    ("Verse/Map.cs", r"public bool AnyBuildingBlockingMapRemoval"),
    ("RimWorld/GravshipUtility.cs", r"public static void PreLaunchConfirmation\(Building_GravEngine engine, Action launchAction\)"),
    ("Verse/Room.cs", r"public float Vacuum"),
    ("RimWorld/Building_GravEngine.cs", r"public int cooldownCompleteTick = -1;"),
    ("RimWorld/Building_GravEngine.cs", r"public bool OnValidSubstructure\(Thing thing\)"),
    ("RimWorld/Building_GravEngine.cs", r"public void Inspect\(bool silent = false\)"),
    ("RimWorld/CompGravshipFacility.cs", r"public Building_GravEngine engine;"),
    ("Verse/ContainmentUtility.cs", r"public static float InitiateEscapeMtbDays\(Pawn pawn, StringBuilder sb = null\)"),
    ("RimWorld/CompActivity.cs", r"public void SetActivity\(float activity, bool dontDirtyGraphic = false\)"),
    ("RimWorld/StudyManager.cs", r"public void StudyAnomaly\(Thing studiedThing, Pawn studier, float knowledgeAmount, KnowledgeCategoryDef knowledgeCategory\)"),
    ("RimWorld/Building_VoidMonolith.cs", r"private int autoActivateTick = -99999;"),
    ("RimWorld/Building_VoidMonolith.cs", r"public void Activate\(Pawn pawn\)"),
    ("RimWorld/GameComponent_PsychicRitualManager.cs", r"public void ClearCooldown\(PsychicRitualDef psychicRitualDef\)"),
    ("RimWorld/CompProducesBioferrite.cs", r"public static float BioferritePerDay\(Pawn pawn\)"),
    ("RimWorld/CompPowerPlant.cs", r"protected virtual float DesiredPowerOutput"),
    ("RimWorld/Building_HoldingPlatform.cs", r"public Pawn HeldPawn"),
    # [Console] patched getters and the debug-action calls the console window reuses
    ("Verse/Pawn.cs", r"public WorkTags CombinedDisabledWorkTags"), ("Verse/Pawn.cs", r"public List<WorkTypeDef> GetDisabledWorkTypes\(bool permanentOnly = false\)"),
    ("Verse/Pawn_AgeTracker.cs", r"public void DebugSetAge\(long finalAgeTicks\)"), ("RimWorld/Pawn_IdeoTracker.cs", r"public void Debug_ReduceCertainty\(float amt\)"),
    ("RimWorld/InteractionWorker_RecruitAttempt.cs", r"public static void DoRecruit\(Pawn recruiter, Pawn recruitee, bool useAudiovisualEffects = true\)"),
    ("RimWorld/ResurrectionUtility.cs", r"public static bool TryResurrect\(Pawn pawn, ResurrectionParams parms = null\)"),
    ("RimWorld/Pawn_RoyaltyTracker.cs", r"public void SetTitle\(Faction faction, RoyalTitleDef title, bool grantRewards, bool rewardsOnlyForNewestTitle = false, bool sendLetter = true\)"),
    ("Verse/Hediff_Psylink.cs", r"public void ChangeLevel\(int levelOffset, bool sendLetter\)"), ("RimWorld/Pawn_GeneTracker.cs", r"public void SetXenotypeDirect\(XenotypeDef xenotype\)"),
    ("RimWorld/MutantUtility.cs", r"public static void SetPawnAsMutantInstantly\(Pawn pawn, MutantDef mutant"), ("RimWorld/Thought_MemorySocial.cs", r"public float opinionOffset;"),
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
# --- Other mods areas (VEF, MiscRobots): own checks, see tools/check/othermods_check.py ---
p = subprocess.run([sys.executable, "-I", str(R / "tools/check/othermods_check.py")], capture_output=True, text=True)
if p.returncode != 0: bad += [l for l in p.stdout.splitlines() if l.startswith("FAIL")] or ["othermods_check failed: " + p.stderr.strip()[-200:]]
# --- end Other mods areas ---
p = subprocess.run([sys.executable, "-I", str(R / "tools/check/areas_check.py")], capture_output=True, text=True)
print(p.stdout.splitlines()[0] if p.stdout else "[areas] no output")
if p.returncode != 0: bad += [l[5:] for l in p.stdout.splitlines() if l.startswith("FAIL")] or ["areas_check failed: " + p.stderr.strip()[-200:]]
if DECOMP.exists():
    for rel, rx in members:
        f = DECOMP / rel
        if not f.exists() or not re.search(rx, f.read_text()): bad.append(f"decomp: {rel} has no /{rx}/")
else:
    bad.append(f"decompiled source not found at {DECOMP}")

# [areas Gravship/Anomaly] numbers in descriptions (EN def + DE DefInjected) are the def's own numbers
def _num_ok(text, v):
    t = re.sub(r"(?<=\d)[.,](?=\d{3}\b)", "", text or "")
    return any(x in t for x in {v, v.rstrip("0").rstrip(".") if "." in v else v, v.replace(".", ",")})
NUMTAGS = ("GravshipRange", "fuelCapacity", "SubstructureSupport", "ContainmentStrength", "factor", "radius")
de_txt = {}
for f in (R / "Areas").glob("*/Languages/German/DefInjected/ThingDef/*.xml"):
    for e in trees.get(f, []): de_txt[e.tag] = e.text
nchecked = 0
for (t, n), d in defs.items():
    if t != "ThingDef" or not (n.startswith("DNDM_Gravship_") or n.startswith("DNDM_Anomaly_")): continue
    for tag in NUMTAGS:
        for el in d.iter(tag):
            v = (el.text or "").strip()
            if not v or float(v) in (0.0, 1.0) or tag == "radius" and d.find(".//li[@Class='DNDM.CompProperties_DevilsLifeSupport']") is None and float(v) < 20: continue
            nchecked += 1
            if not _num_ok(d.findtext("description"), v): bad.append(f"{n}: {tag} {v} not in the English description")
            if not _num_ok(de_txt.get(n + ".description"), v): bad.append(f"{n}: {tag} {v} not in the German description")
    q = d.find(".//PsychicRitualQuality")
    if q is not None:
        nchecked += 1
        pct = str(round(float(q.text) * 100))
        if pct + "%" not in d.findtext("description") or pct + " %" not in (de_txt.get(n + ".description") or ""): bad.append(f"{n}: quality {pct} % not in the descriptions")
print(f"[areas] {nchecked} description numbers checked against def data")

# [rotation] (2.2) every non-square DNDM building can turn, a rotating single sprite never starts upside down, Graphic_Multi art has its three views
import struct
named = {}
for f, r in trees.items():
    if "Defs" not in f.parts: continue
    for d in r:
        if d.get("Name"): named[d.get("Name")] = d
def _res(d, tag, depth=0):
    """value of a child tag with ParentName inheritance through our own abstract bases; None when it ends in a vanilla parent"""
    while d is not None and depth < 12:
        v = d.find(tag)
        if v is not None: return v
        pn = d.get("ParentName")
        if not pn: return None
        d = named.get(pn); depth += 1
    return None
def _png_size(p):
    try:
        with open(p, "rb") as fh: h = fh.read(24)
        return struct.unpack(">II", h[16:24])
    except OSError: return None
texroots = [R / "Common/Textures"] + sorted((R / "Areas").glob("*/Textures"))
def _tex(rel):
    for tr in texroots:
        if (tr / (rel + ".png")).exists(): return tr / (rel + ".png")
nrot = nmulti = 0
for (t, n), d in defs.items():
    if t != "ThingDef" or not n.startswith("DNDM_") or d.get("Abstract") == "True": continue
    if d.findtext("designationCategory") is None and _res(d, "designationCategory") is None: continue
    if d.find(".//li[@Class='DNDM.DNDMDefExtension']") is None: continue
    rot = _res(d, "rotatable"); rot = None if rot is None else (rot.text or "").strip() == "true"
    sz = _res(d, "size"); sx, sz_ = (1, 1) if sz is None else [int(x) for x in re.findall(r"\d+", sz.text)[:2]]
    gc = d.findtext("graphicData/graphicClass") or ""
    if rot is False and sx != sz_ and not (d.get("ParentName") or "").endswith(("DoorBase", "Wall")):
        bad.append(f"{n}: non-square ({sx}x{sz_}) but not rotatable"); nrot += 1
    if rot is True:
        nrot += 1
        if gc == "Graphic_Single" and d.findtext("defaultPlacingRot") == "South" and d.findtext("graphicData/drawRotated") != "false":
            bad.append(f"{n}: rotating Graphic_Single with defaultPlacingRot South (the sprite would start upside down)")
    if gc == "Graphic_Multi":
        tp = d.findtext("graphicData/texPath")
        if not tp.startswith("Things/DNDM"): continue  # another mod's art (Misc. Robots stations): othermods_check looks at it
        nmulti += 1
        sizes = {}
        for v in ("south", "east", "north"):
            f = _tex(tp + "_" + v)
            if f is None: bad.append(f"{n}: Graphic_Multi texture {tp}_{v} is missing"); continue
            sizes[v] = _png_size(f)
        if len(sizes) == 3 and sizes["east"] != (sizes["south"][1], sizes["south"][0]) and sx != sz_:
            bad.append(f"{n}: east view {sizes['east']} is not the swapped south view {sizes['south']}")
print(f"[rotation] {nrot} rotation facts and {nmulti} Graphic_Multi defs checked")

# [kit adoption] the generated settings table and its EN/DE texts are current (tools/settings/gen.py)
p = subprocess.run([sys.executable, "-I", str(R / "tools/settings/gen.py"), "--check"], capture_output=True, text=True)
print("[settings] " + (p.stdout.strip().splitlines() or ["?"])[0])
if p.returncode != 0: bad += [l for l in p.stdout.splitlines() if l.startswith(("ERROR", "not current"))] or ["settings gen --check failed: " + p.stderr.strip()[-200:]]

for b in bad: print("FAIL", b)
print(f"{len(trees)} XML files, {len(defs)} defs, {len(en)} keyed keys, {len(used)} keys used in code, {len(members)} members checked: {len(bad)} problem(s)")
sys.exit(1 if bad else 0)
