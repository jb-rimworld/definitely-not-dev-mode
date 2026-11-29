#!/usr/bin/env python3
"""Static checks for the conditional area folders Areas/<AreaId>/ of Definitely Not Dev Mode. Called by static_check.py.
A conditional area loads only with its DLC / mod and JB Framework (LoadFolders.xml, IfModActiveAll). Everything below asks: does every
combination of active DLCs / mods still load cleanly?
1. LoadFolders.xml, DNDMAreas.All (C#), the Areas/ folders and each module's Available agree on the packageId
2. defs referenced from an area exist given its condition: DNDM defs only from Common or the same area, vanilla defs
   only from Core or the area's own DLC (elements under MayRequire are exempt); ParentName resolves in that scope;
   XML patches in an area only target defs of that scope; Common never references a def that lives in an area
3. EN/DE: per scope (Common, each area) the English and German Keyed key sets are equal; German DefInjected only
   targets defs of the same scope (or Common); every labelled def of an area has a German label (and description)
4. textures: every texPath / iconPath / uiIconPath of an area def exists (Common/Textures or the game's own textures)
5. no defName collisions: none twice inside the mod (same def type), none with vanilla or a DLC
6. nothing reaches NPCs or traders: every area building (and the Console) has tradeability None and no trade /
   thingSetMaker tags; no area def is a PawnKind, TraderKind, ThingSetMaker, Incident or Quest; area hediffs are not
   handed out by hediff givers
Prints "FAIL ..." lines; exit code 0 = all fine."""
import re, sys, xml.etree.ElementTree as ET
from pathlib import Path

R = Path(__file__).resolve().parents[2]
GAME = Path.home() / "Library/Application Support/Steam/steamapps/common/RimWorld/Data"
DLC_OF_PKG = {"Ludeon.RimWorld.Royalty": "Royalty", "Ludeon.RimWorld.Ideology": "Ideology", "Ludeon.RimWorld.Biotech": "Biotech",
              "Ludeon.RimWorld.Anomaly": "Anomaly", "Ludeon.RimWorld.Odyssey": "Odyssey"}
MODULE_CHECK = {"Royalty": "RoyaltyActive", "Ideology": "IdeologyActive", "Biotech": "BiotechActive",
                "Anomaly": "AnomalyActive", "Odyssey": "OdysseyActive"}
bad = []
fail = bad.append


def parse(f):
    try: return ET.parse(f).getroot()
    except ET.ParseError as e:
        fail(f"XML {f.relative_to(R)}: {e}")
        return None


# ---------- 1. LoadFolders <-> DNDMAreas.All <-> folders <-> module Available ----------
lf = parse(R / "LoadFolders.xml")
lf_areas = {}
FW = "juliusberger.jbframework"   # every folder loads only with JB Framework; without it only the guard (Guard, Guard/1.7)
for li in (lf.find("v1.7") if lf is not None else []):
    t = (li.text or "").strip()
    if t.startswith("Areas/"):
        aid = t.split("/", 1)[1]
        if aid in lf_areas: fail(f"LoadFolders: {t} listed twice")
        ids = [x.strip() for x in (li.get("IfModActiveAll") or "").split(",") if x.strip()]
        if li.get("IfModActive") or len(ids) != 2 or ids[0].lower() != FW:
            fail(f'LoadFolders: {t} needs IfModActiveAll="{FW},<its DLC or mod>" (gated by the framework AND its DLC/mod)')
            cond = ids[-1] if ids else li.get("IfModActive")
        else:
            cond = ids[1]
        lf_areas[aid] = cond
    elif t in ("Common", "1.7"):
        if (li.get("IfModActive") or "").lower() != FW: fail(f'LoadFolders: {t} needs IfModActive="{FW}"')
    elif t in ("Guard", "Guard/1.7"):
        if (li.get("IfModNotActive") or "").lower() != FW: fail(f'LoadFolders: {t} needs IfModNotActive="{FW}"')
        if not (R / t).is_dir(): fail(f"LoadFolders: {t} is listed but missing (build the mod: JBFramework/build/JBGuard.props)")
    else: fail(f"LoadFolders: unexpected folder {t}")
folders = {p.name for p in (R / "Areas").iterdir() if p.is_dir()} if (R / "Areas").exists() else set()
for a in folders - lf_areas.keys(): fail(f"Areas/{a} exists but is not in LoadFolders.xml (never loaded)")
for a in lf_areas.keys() - folders: fail(f"LoadFolders lists Areas/{a}, folder missing")

cs = (R / "Source/DNDM/Architect/DNDMAreas.cs").read_text()
table = dict((i, None if p == "null" else p.strip('"')) for i, p in re.findall(r'\("(\w+)",\s*(null|"[^"]+")\)', cs.split("All =", 1)[1].split("};", 1)[0]))
mods_src = {}
for f in (R / "Source/DNDM").rglob("*Module.cs"):
    t = f.read_text()
    m = re.search(r'override string Id => "(\w+)"', t)
    if m: mods_src[m.group(1)] = t
for mid in mods_src.keys() - table.keys(): fail(f"module {mid} missing in DNDMAreas.All")
for aid in table.keys() - mods_src.keys(): fail(f"DNDMAreas.All lists {aid}, no module with that Id")
for aid, cond in lf_areas.items():
    if table.get(aid) != cond: fail(f"Areas/{aid}: LoadFolders condition {cond} != DNDMAreas.All {table.get(aid)}")
    t = mods_src.get(aid, "")
    av = re.search(r"override bool Available => ([^;]+);", t)
    want = MODULE_CHECK.get(DLC_OF_PKG.get(cond, ""))
    if not av: fail(f"module {aid}: no Available override although its folder is conditional")
    elif want and want not in av.group(1): fail(f"module {aid}: Available ({av.group(1)}) does not check {want}")
    elif not want and "PackageId" not in av.group(1) and cond not in av.group(1): fail(f"module {aid}: Available does not check {cond}")
    elif not want and f'PackageId = "{cond}"' not in t: fail(f"module {aid}: PackageId constant is not {cond}")
for aid, pkg in table.items():
    if pkg and aid not in lf_areas and aid != "Hospitality": fail(f"DNDMAreas.All: {aid} has a package but no load folder")

# ---------- vanilla index: defName / Name -> DLC folders ----------
van_defs, van_names, van_el = {}, {}, {}
for f in GAME.glob("*/Defs/**/*.xml"):
    dlc = f.relative_to(GAME).parts[0]
    try: root = ET.parse(f).getroot()
    except ET.ParseError: continue
    for d in root:
        n = d.findtext("defName")
        if n: van_defs.setdefault(n, {}).setdefault(d.tag, set()).add(dlc)
        if d.get("Name"): van_names.setdefault(d.get("Name"), set()).add(dlc); van_el[d.get("Name")] = d
if not van_defs: fail(f"game data not found at {GAME}")

# ---------- our index per scope ----------
def scope_of(f):
    p = f.relative_to(R).parts
    return p[1] if p[0] == "Areas" else "Common"
ours, our_names, files = {}, {}, {}
for f in sorted(list((R / "Common/Defs").rglob("*.xml")) + list(R.glob("Areas/*/Defs/**/*.xml"))):
    r = parse(f)
    if r is None: continue
    files[f] = r
    for d in r:
        n, s = d.findtext("defName"), scope_of(f)
        if n:
            key = (d.tag, n)
            if key in ours: fail(f"defName collision: {d.tag} {n} in {ours[key][1].relative_to(R)} and {f.relative_to(R)}")
            ours[key] = (s, f)
            if n in van_defs and d.tag in van_defs[n]: fail(f"defName collision with vanilla/DLC: {d.tag} {n} ({f.relative_to(R)})")
        if d.get("Name"):
            if d.get("Name") in our_names: fail(f"abstract Name collision: {d.get('Name')}")
            if d.get("Name") in van_names: fail(f"abstract Name {d.get('Name')} also exists in {sorted(van_names[d.get('Name')])}")
            our_names[d.get("Name")] = s
our_by_name = {}
for (t, n), (s, f) in ours.items(): our_by_name.setdefault(n, set()).add(s)

def allowed_dlcs(scope):
    cond = lf_areas.get(scope)
    d = DLC_OF_PKG.get(cond or "")
    return {"Core"} | ({d} if d else set())

IDENT = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
STATLISTS = {"statBases", "statOffsets", "statFactors", "equippedStatOffsets", "capMods"}

def tokens(d):
    """(token, exempt) for every element text that looks like a def name, plus stat tags of stat lists."""
    def walk(e, exempt):
        exempt = exempt or e.get("MayRequire") is not None or e.get("MayRequireAnyOf") is not None
        txt = (e.text or "").strip()
        if IDENT.match(txt) and e.tag not in ("defName", "label", "description", "compClass", "thingClass", "workerClass", "graphicClass"):
            yield txt, exempt
        if e.tag in STATLISTS:
            for c in e: yield c.tag, exempt
        for c in e: yield from walk(c, exempt)
    yield from walk(d, False)

# abstract defs of another mod that an area of that mod may name as ParentName (checked to exist by othermods_check.py)
MOD_PARENTS = {"MiscRobots": ("Base_X2_AIRobot",)}

nref = 0
for f, r in files.items():
    s = scope_of(f)
    for d in r:
        name = d.findtext("defName") or d.get("Name")
        pn = d.get("ParentName")
        if pn:
            ok = our_names.get(pn) in ("Common", s) or (van_names.get(pn, set()) & allowed_dlcs(s) if s != "Common" else van_names.get(pn))
            # a mod area may build on its mod's own abstract bases (2.2 Devil's Bots: Misc. Robots' Base_X2_AIRobot)
            ok = ok or (pn in MOD_PARENTS.get(s, ()))
            if not ok: fail(f"{s}: {name} ParentName {pn} not available under its condition")
        for tok, exempt in tokens(d):
            nref += 1
            if tok.startswith("DNDM_") and tok in our_by_name:
                if not ({"Common", s} & our_by_name[tok]):
                    fail(f"{s}: {name} references {tok}, which only exists in {sorted(our_by_name[tok])}")
                continue
            if s == "Common" or exempt or tok in our_by_name: continue
            dl = set().union(*van_defs[tok].values()) if tok in van_defs else set()
            if dl and not dl & allowed_dlcs(s):
                fail(f"{s}: {name} references {tok}, which only exists in {sorted(dl)} (area loads with {sorted(allowed_dlcs(s))})")

# XML patches inside an area: targets must exist under the condition
for f in R.glob("Areas/*/Patches/**/*.xml"):
    s, r = scope_of(f), parse(f)
    if r is None: continue
    for x in r.iter("xpath"):
        for tok in re.findall(r'defName\s*=\s*"([^"]+)"', x.text or ""):
            nref += 1
            if tok in our_by_name and {"Common", s} & our_by_name[tok]: continue
            dl = set().union(*van_defs[tok].values()) if tok in van_defs else set()
            if dl & allowed_dlcs(s): continue
            if lf_areas.get(s) in DLC_OF_PKG or dl:  # a DLC area may only patch Core/own DLC; a mod area may patch its mod's defs
                fail(f"{s}: patch {f.name} targets {tok}, not available under its condition")

# ---------- 3. EN/DE per scope ----------
def keyed(scope, lang):
    base = R / "Common" if scope == "Common" else R / "Areas" / scope
    k = set()
    for f in (base / "Languages" / lang / "Keyed").glob("*.xml"):
        r = parse(f)
        if r is not None: k |= {e.tag for e in r}
    return k
for s in ["Common"] + sorted(folders):
    en, de = keyed(s, "English"), keyed(s, "German")
    for k in sorted(en - de): fail(f"{s}: Keyed {k} in English, not in German")
    for k in sorted(de - en): fail(f"{s}: Keyed {k} in German, not in English")
de_inj = {}
for f in list((R / "Common/Languages/German/DefInjected").rglob("*.xml")) + list(R.glob("Areas/*/Languages/German/DefInjected/**/*.xml")):
    s, r = scope_of(f), parse(f)
    if r is None: continue
    typ = f.parent.name
    for e in r:
        n = e.tag.split(".")[0]
        de_inj.setdefault((typ, n), set()).add(e.tag.split(".", 1)[1] if "." in e.tag else "")
        hit = ours.get((typ, n))
        if hit and hit[0] not in ("Common", s): fail(f"{s}: German DefInjected {e.tag} targets a def of {hit[0]}")
# Some areas rewrite ThingDef label/description at startup from Keyed (Hospitality pattern): those need no DefInjected.
CODE_DIRS = {"Royalty": ["Royalty", "Ideology"]}  # Royalty uses Ideology/FaithUtil.ApplyTexts
code_text = {}
for s in folders:
    src = "".join(p.read_text() for d in CODE_DIRS.get(s, [s]) for p in (R / "Source/DNDM" / d).glob("*.cs"))
    code_text[s] = {fld for fld in ("label", "description") if re.search(r"\bd\.%s = " % fld, src)}
for (t, n), (s, f) in ours.items():
    if s == "Common": continue
    d = next(x for x in files[f] if x.findtext("defName") == n)
    for fld in ("label", "description"):
        if t == "ThingDef" and fld in code_text.get(s, set()): continue
        if d.findtext(fld) and fld not in de_inj.get((t, n), set()): fail(f"{s}: {t} {n} has an English {fld}, no German DefInjected {fld}")

# ---------- 4. textures of area defs ----------
TX = R / "Common/Textures"
game_tex = GAME.parent / "RimWorld.app"  # vanilla textures are packed; trust non-DNDM paths
for f, r in files.items():
    if scope_of(f) == "Common": continue
    for e in r.iter():
        if e.tag in ("texPath", "iconPath", "uiIconPath") and e.text and "DNDM/" in e.text:
            p = e.text.strip()
            if not ((TX / (p + ".png")).exists() or any((TX / (p + sfx + ".png")).exists() for sfx in ("_north", "_south", "_east", "_a"))
                    or (TX / p).is_dir()):
                fail(f"{scope_of(f)}: texture {p} missing ({f.name})")

# ---------- 6. NPC / trader reach ----------
our_el = {}
for f, r in files.items():
    for d in r:
        if d.get("Name"): our_el[d.get("Name")] = d
def inherited(d, path):
    seen = 0
    while d is not None and seen < 20:
        e = d.find(path)
        if e is not None: return e
        pn = d.get("ParentName"); d = our_el.get(pn, van_el.get(pn)) if pn else None; seen += 1
    return None
for f, r in files.items():
    s = scope_of(f)
    if s == "Common" and "Console" not in f.parts: continue
    for d in r:
        n = d.findtext("defName")
        if not n or d.get("Abstract") == "True": continue
        # 2.2: the Devil's Bots need a PawnKindDef per bot (Misc. Robots' station spawns by kind name); no faction, trader or
        # incident names them, they only ever come out of their own station
        if d.tag == "PawnKindDef" and s == "MiscRobots" and n.startswith("DNDM_Bot_"): continue
        if d.tag in ("PawnKindDef", "TraderKindDef", "ThingSetMakerDef", "IncidentDef", "QuestScriptDef", "HediffGiverSetDef"):
            fail(f"{s}: {d.tag} {n} could reach NPC generation / traders")
        if d.tag != "ThingDef": continue
        cat = inherited(d, "category")
        if cat is not None and cat.text == "Building":
            tr = inherited(d, "tradeability")
            if tr is None or tr.text != "None": fail(f"{s}: building {n} is tradeable ({tr.text if tr is not None else 'default All'})")
        # vanilla config error (ThingDef.ConfigErrors): impassable player buildings must fill their cell completely
        pa = inherited(d, "passability")
        if pa is not None and pa.text == "Impassable" and d.findtext("designationCategory") is not None or (pa is not None and pa.text == "Impassable" and inherited(d, "designationCategory") is not None):
            fp = inherited(d, "fillPercent")
            if (fp is None or float(fp.text) < 1.0) and "Door" not in (inherited(d, "thingClass").text if inherited(d, "thingClass") is not None else ""):
                fail(f"{s}: {n} is impassable but can be shot over (fillPercent {fp.text if fp is not None else 'default'}): vanilla config error")
        for tag in ("tradeTags", "thingSetMakerTags"):
            e = inherited(d, tag)
            if e is not None and len(e): fail(f"{s}: {n} has {tag} {[x.text for x in e]}")
area_hediffs = {n for (t, n), (sc, f) in ours.items() if t == "HediffDef" and sc != "Common"}
for f, r in files.items():
    for e in r.iter("hediff"):
        if (e.text or "").strip() in area_hediffs and any(x.tag == "HediffGiverSetDef" for x in r): fail(f"hediff giver hands out {e.text}")

print(f"[areas] {len(folders)} conditional areas, {len(ours)} defs, {nref} references checked")
for b in bad: print("FAIL", b)
sys.exit(1 if bad else 0)
