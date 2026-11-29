#!/usr/bin/env python3
"""Static checks for the "Other mods" areas of Definitely Not Dev Mode (Areas/VEF, MiscRobots, DBH, VPE, Rimefeller, Rimatomics, Vehicles, Androids). Called by static_check.py.
1. every def of these areas lives in Areas/<AreaId>/Defs and carries DNDMDefExtension.category = AreaId (buildables)
2. buildables: label "Devil's ...", German label "Teufels-...", tradeability None, no cost list, every texPath exists
3. German DefInjected label + description for every ThingDef / HediffDef / DesignatorDropdownGroupDef of the areas
4. stat defs used in the hediffs exist (VEF 1.7 stat defs in the local Workshop copy, vanilla stats in the game data)
5. the other mods' members reached by reflection (and comp classes / fields named in our defs) exist in their 1.7 DLLs (metadata
   name search), def names we look up by string exist in their defs, vanilla members in the decompile
Prints "FAIL ..." lines; exit code 0 = all fine. A missing other-mod copy is reported as SKIP, not as a failure."""
import re, sys, xml.etree.ElementTree as ET
from pathlib import Path

R = Path(__file__).resolve().parents[2]
WS = Path.home() / "Library/Application Support/Steam/steamapps/workshop/content/294100"
CACHE = Path.home() / "Library/Caches/RimlingModCompat/dl/steamapps/workshop/content/294100"  # steamcmd copies, refreshed 2026-11-24
GAME = Path.home() / "Library/Application Support/Steam/steamapps/common/RimWorld/Data"
DECOMP = next((q / "_Planung_Hospitality_2026-11-22/research/_decomp/_vanilla_1.7" for q in R.parents if (q / "_Planung_Hospitality_2026-11-22").exists()), R.parent / "_Planung_Hospitality_2026-11-22/research/_decomp/_vanilla_1.7")  # works in worktrees too
AREAS = {
    "VEF": dict(pkg="OskarPotocki.VanillaFactionsExpanded.Core", ws="2023507013",
                dll={"1.7/Assemblies/PipeSystem.dll": ["PipeNetManager", "PipeNet", "PipeNetDef", "CompResourceTrader", "Resource",
                                                       "pipeNets", "networkGrid", "receiversOff", "NextTick", "ExtraProductionThisTick",
                                                       "ExtraConsumptionThisTick", "Consumption", "Production", "AvailableCapacity",
                                                       "RefillableAmount", "ThingConvertersMaxOutput", "resource", "name"]},
                stats="1.7/Defs/StatDefs"),
    "MiscRobots": dict(pkg="Haplo.Miscellaneous.Robots", ws="724602224", tex="1.7/Textures",
                       dll={"1.7/Assemblies/AIRobot.dll": ["AIRobot", "X2_AIRobot", "X2_ThingDef_AIRobot", "X2_Building_AIRobotRechargeStation",
                                                            "X2_ThingDef_AIRobot_Building_RechargeStation", "robotSpawnedOnce", "Notify_SpawnBot",
                                                            "spawnThingDef", "secondaryGraphicPath", "rechargeEfficiency", "robotWorkTypes",
                                                            "robotSkills", "allowLearning", "level"]},
                       defs={"1.7/Defs": ["Base_X2_AIRobot"]}, stats=None),
    # ---- wave 2 (24.11.2026): checked against the steamcmd copies in CACHE ----
    "DBH": dict(pkg="Dubwise.DubsBadHygiene", ws="836308268", root=CACHE, stats=None,
                dll={"1.7/Assemblies/BadHygiene.dll": ["CompPipe", "PlumbingNet", "CompWaterStorage", "ContaminationLevel", "Treated",
                                                         "pipeNet", "HotWaterTanks", "WaterTowers", "WaterQuality",
                                                         "CompProperties_Pipe", "mode", "Sewage", "CompProperties_WaterStorage", "WaterStorageCap",
                                                         "Auto", "AutoGenRate", "Tickrate", "CompProperties_WaterFiltration",
                                                         "CompProperties_SepticTank", "TreatedPerDay", "capacity", "priority", "CompHeatStore"],
                     "1.7/Assemblies/0DubCore.dll": ["HeatStore", "HeaterTemp", "CompProperties_HeatStore", "StoreCapacity", "RiseRate",
                                                      "FallRate", "ForRunningWater"]},
                defs={"1.7/Defs": ["Hygiene", "Bladder", "DBHThirst"]}),
    "VPE": dict(pkg="VanillaExpanded.VPsycastsE", ws="2842502659", root=CACHE, stats=None,
                dll={"1.7/Assemblies/VanillaPsycastsExpanded.dll": ["Hediff_PsycastAbilities", "PsycasterPathDef", "PsycastsMod", "PsycastSettings",
                                                                     "points", "unlockedPaths", "GainExperience", "CanPawnUnlock", "Settings",
                                                                     "maxLevel", "Hediff_Psylink_ChangeLevel"]},
                defs={"1.7/Defs": ["VPE_PsycastAbilityImplant"]}),
    "Rimefeller": dict(pkg="Dubwise.Rimefeller", ws="1321849735", root=CACHE, stats=None,
                       dll={"1.7/Assemblies/Rimefeller.dll": ["CompStorageTank", "CompProperties_StorageTank", "Storage", "StorageCap",
                                                               "Contents", "TankClass", "Oil", "Fuel", "CompProperties_Pipe"]}),
    "Rimatomics": dict(pkg="Dubwise.Rimatomics", ws="1127530465", root=CACHE, stats=None,
                       dll={"1.7/Assemblies/Rimatomics.dll": ["reactorCore", "Item_NuclearFuel", "RealTemp", "RealTempVelocity", "overheating",
                                                               "overheatingVelocity", "postReturnTemp", "FuelGrid", "StandardTemp", "FuelLevel",
                                                               "cracked", "RimatomicsResearch", "GameComp_RimatomicsResearch", "RimatomicResearchDef",
                                                               "ResearchStepDef", "_instance", "Purchased", "StepProgress", "Complete", "Steps",
                                                               "activate", "PointCost", "CompleteAction"]}),
    "Vehicles": dict(pkg="SmashPhil.VehicleFramework", ws="3014915404", root=CACHE, stats=None,
                     dll={"1.7/Assemblies/Vehicles.dll": ["VehiclePawn", "VehicleStatHandler", "VehicleComponent", "CompFueledTravel",
                                                          "statHandler", "components", "MarkAllDirty", "Health", "MaxHealth", "SetHealth",
                                                          "Fuel", "FuelCapacity", "Refuel"]}),
    "Androids": dict(pkg="vanillaracesexpanded.android", ws="2975771801", root=CACHE, stats=None,
                     dll={"1.6/Assemblies/VREAndroids.dll": ["Need_ReactorPower", "Need_MemorySpace"]},
                     defs={"1.6/Defs": ["VREA_ReactorPower", "VREA_MemorySpace", "VREA_NeutroLoss"]}),
}
# Android: its LoadFolders.xml <v1.7> loads "/" and "1.6" (no 1.7 folder), so 1.6/Assemblies is what runs on 1.7.
VANILLA = [
    ("Verse/HediffComp_Disappears.cs", r"public void ResetElapsedTicks\(\)"),
    ("Verse/HediffComp_Disappears.cs", r"public int ticksToDisappear;"),
    ("Verse/HediffComp_Disappears.cs", r"public int disappearsAfterTicks;"),
    ("Verse/HediffStage.cs", r"public float restFallFactor = 1f;"),
    ("Verse/HediffStage.cs", r"public List<StatModifier> statFactors;"),
    ("Verse/HediffStage.cs", r"public List<StatModifier> statOffsets;"),
    ("Verse/MapPawns.cs", r"public List<Pawn> SpawnedPawnsInFaction\(Faction faction\)"),
    ("Verse/Map.cs", r"public MapComponent GetComponent\(Type type\)"),
    ("RimWorld/CompFlickable.cs", r"public bool SwitchIsOn"),
    ("Verse/Hediff.cs", r"public virtual void Heal\(float amount\)"),
    ("Verse/BoolGrid.cs", r"public bool this\[IntVec3 c\]"),
    ("Verse/ModsConfig.cs", r"public static bool IsActive\(string id\)"),
    ("Verse/Pawn_HealthTracker.cs", r"public void AddHediff\(Hediff hediff, BodyPartRecord part = null"),
    ("Verse/DamageWorker_AddInjury.cs", r"StatDefOf\.IncomingDamageFactor"),
    ("RimWorld/Need_Rest.cs", r"hediffSet\.RestFallFactor"),
    # wave 2 (DBH, VPE, Rimatomics, Vehicles, Androids)
    ("RimWorld/PawnUtility.cs", r"public static void ChangePsylinkLevel\(this Pawn pawn, int levelOffset, bool sendLetter = true\)"),
    ("RimWorld/PawnUtility.cs", r"public static int GetPsylinkLevel\(this Pawn pawn\)"),
    ("RimWorld/Pawn_NeedsTracker.cs", r"public Need TryGetNeed\(NeedDef def\)"),
    ("RimWorld/Need.cs", r"public virtual float CurLevel"),
    ("Verse/ListerBuildings.cs", r"public readonly List<Building> allBuildingsColonist"),
    ("Verse/MapPawns.cs", r"public List<Pawn> PrisonersOfColonySpawned"),
    ("RimWorld/ResearchManager.cs", r"public void FinishProject\(ResearchProjectDef proj, bool doCompletionDialog = false, Pawn researcher = null, bool doCompletionLetter = true\)"),
]
bad, notes = [], []


def fail(m): bad.append(m)


game_stats = set()
for f in GAME.glob("*/Defs/**/*.xml"):
    game_stats |= set(re.findall(r"<StatDef[^>]*>\s*<defName>([^<]+)", f.read_text(errors="ignore")))

def tex_ok(area, info, tex):
    """Our own texture, or (areas that reuse their mod's art, info["tex"]) one of the mod's 1.7 textures, single or multi."""
    if (R / "Common/Textures" / (tex + ".png")).exists(): return True
    if not info.get("tex"): return False
    t = WS / info["ws"] / info["tex"]
    if not t.exists():
        notes.append(f"SKIP {area}: no local {t}")
        return True
    return (t / (tex + ".png")).exists() or (t / (tex + "_south.png")).exists()


for area, info in AREAS.items():
    base = R / "Areas" / area
    if not base.exists():
        fail(f"{area}: folder Areas/{area} missing")
        continue
    defs = {}
    for f in (base / "Defs").rglob("*.xml"):
        for d in ET.parse(f).getroot():
            n = d.findtext("defName")
            if n: defs[(d.tag, n)] = d
            elif d.get("Name"): defs[(d.tag, d.get("Name"))] = d
    de = {}
    for f in (base / "Languages/German/DefInjected").rglob("*.xml"):
        for e in ET.parse(f).getroot():
            de[(f.parent.name, e.tag)] = e.text or ""
    for (tag, n), d in defs.items():
        if not n.startswith("DNDM_"): fail(f"{area}: {tag} {n} without DNDM_ prefix")
        if tag in ("ThingDef", "HediffDef", "DesignatorDropdownGroupDef") and d.get("Abstract") != "True":
            for fld in ("label", "description"):
                own = d.findtext(fld)
                if own is not None and (tag, f"{n}.{fld}") not in de:
                    fail(f"{area}: German {tag} {n}.{fld} missing")
        if tag == "ThingDef" and d.get("Abstract") != "True":
            ext = d.find("modExtensions/li[@Class='DNDM.DNDMDefExtension']")
            if ext is None or ext.findtext("category") != area: fail(f"{area}: {n} lacks DNDMDefExtension category {area}")
            if not (d.findtext("label") or "").startswith("Devil's"): fail(f"{area}: {n} label is not Devil's ...")
            if not de.get(("ThingDef", f"{n}.label"), "").startswith("Teufels-"): fail(f"{area}: {n} German label is not Teufels-...")
            parent = defs.get(("ThingDef", d.get("ParentName", "")))
            def val(x):
                v = d.findtext(x)
                return v if v is not None or parent is None else parent.findtext(x)
            if val("tradeability") != "None": fail(f"{area}: {n} tradeability is not None")
            if d.find("costList") is not None or d.find("costStuffCount") is not None: fail(f"{area}: {n} has a cost")
            # pawn races (2.2 Devil's Bots) draw through their PawnKindDef, checked below with the other mod's textures
            if (d.get("Class") or "").endswith("X2_ThingDef_AIRobot"): continue
            tex = d.findtext("graphicData/texPath")
            if not tex or not tex_ok(area, info, tex): fail(f"{area}: {n} texture {tex} missing")
    for (tag, n), d in defs.items():
        if tag != "PawnKindDef": continue
        for e in d.iter("bodyGraphicData"):
            tex = e.findtext("texPath")
            if not tex or not tex_ok(area, info, tex): fail(f"{area}: PawnKindDef {n} body texture {tex} missing")
    # stats used by the area's hediffs
    vef_stats = set()
    if info["stats"]:
        sd = WS / info["ws"] / info["stats"]
        if sd.exists():
            for f in sd.rglob("*.xml"): vef_stats |= set(re.findall(r"<defName>([^<]+)</defName>", f.read_text(errors="ignore")))
        else: notes.append(f"SKIP {area}: no local {sd}")
    for (tag, n), d in defs.items():
        if tag != "HediffDef": continue
        for st in d.iter():
            if st.tag in ("statOffsets", "statFactors"):
                for s in st:
                    if s.tag in game_stats: continue
                    if s.tag.startswith(("VEF_", "VFE_")) and (s.tag in vef_stats or not vef_stats): continue
                    fail(f"{area}: stat {s.tag} in {n} not found")
    # reflection targets
    root = info.get("root", WS)
    for rel, names in info["dll"].items():
        dll = root / info["ws"] / rel
        if not dll.exists():
            notes.append(f"SKIP {area}: no local {dll}")
            continue
        blob = dll.read_bytes()
        for nm in names:
            # the #Strings heap may share suffixes ("NextTick" inside "get_NextTick"), so only the end is anchored
            if nm.encode() + b"\x00" not in blob: fail(f"{area}: {nm} not in {dll.name}")
    for rel, names in info.get("defs", {}).items():
        dd = root / info["ws"] / rel
        if not dd.exists():
            notes.append(f"SKIP {area}: no local {dd}")
            continue
        blob = "\n".join(f.read_text(errors="ignore") for f in dd.rglob("*.xml"))
        for nm in names:
            if f"<defName>{nm}</defName>" not in blob and f'Name="{nm}"' not in blob: fail(f"{area}: def {nm} not in {info['ws']}/{rel}")
    notes.append(f'{area}: LoadFolders needs <li IfModActiveAll="juliusberger.jbframework,{info["pkg"]}">Areas/{area}</li> inside <v1.7>')

if DECOMP.exists():
    for rel, rx in VANILLA:
        f = DECOMP / rel
        if not f.exists() or not re.search(rx, f.read_text()): fail(f"decomp: {rel} has no /{rx}/")
else:
    fail(f"decompiled source not found at {DECOMP}")

for n in notes: print(n)
for b in bad: print("FAIL", b)
print(f"othermods: {len(AREAS)} areas, {len(VANILLA)} vanilla members: {len(bad)} problem(s)")
sys.exit(1 if bad else 0)
