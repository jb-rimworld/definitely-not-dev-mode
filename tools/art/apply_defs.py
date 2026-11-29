#!/usr/bin/env python3
"""One-shot (idempotent) def update: point every Devil's building at its own drawn texture and drop the old tints.
defNames and all saved fields stay unchanged; only graphicData / uiIcon fields are touched.
  python3 tools/art/apply_defs.py
"""
import re
from pathlib import Path

DEFS = Path(__file__).resolve().parents[2] / "Common" / "Defs"
T = "Things/DNDM/"


def block_span(text, key):
    """span of the <ThingDef>/<TerrainDef> whose defName or Name attribute is key"""
    m = re.search(r"<defName>%s</defName>" % re.escape(key), text)
    if m:
        start = max(text.rfind("<ThingDef", 0, m.start()), text.rfind("<TerrainDef", 0, m.start()))
    else:
        m = re.search(r'<(ThingDef|TerrainDef)[^>]*Name="%s"' % re.escape(key), text)
        assert m, key
        start = m.start()
    tag = "ThingDef" if text.startswith("<ThingDef", start) else "TerrainDef"
    end = text.index("</%s>" % tag, start) + len("</%s>" % tag)
    return start, end


def gd_span(block):
    m = re.search(r"\n(\s*)<graphicData>", block)
    if not m:
        return None
    e = block.index("</graphicData>", m.end())
    return m.start(), e + len("</graphicData>"), m.group(1)


def edit(file, key, gd=None, gd_del=(), top=None, top_del=(), gd_create=False):
    """gd: {tag: value} set inside graphicData; gd_del: tags removed from graphicData; top: {tag: value} direct children;
    top_del: direct child tags to remove (single-line ones)."""
    p = DEFS / file
    text = p.read_text()
    s, e = block_span(text, key)
    b = text[s:e]
    ind = re.search(r"\n(\s*)<", b).group(1)
    g = gd_span(b)
    if (gd or gd_del) and g is None:
        assert gd_create, (file, key)
        ins = "\n%s<graphicData>\n%s</graphicData>" % (ind, ind)
        pos = b.index("\n", b.index("</description>")) if "</description>" in b else b.index("\n")
        b = b[:pos] + ins + b[pos:]
        g = gd_span(b)
    if g:
        gs, ge, gind = g
        gb = b[gs:ge]
        for t in gd_del:
            gb = re.sub(r"\n\s*<%s>[^<]*</%s>" % (t, t), "", gb)
        for t, v in (gd or {}).items():
            if re.search(r"<%s>[^<]*</%s>" % (t, t), gb):
                gb = re.sub(r"<%s>[^<]*</%s>" % (t, t), "<%s>%s</%s>" % (t, v, t), gb, count=1)
            else:
                gb = gb.replace("<graphicData>", "<graphicData>\n%s  <%s>%s</%s>" % (gind, t, v, t), 1)
        b = b[:gs] + gb + b[ge:]
    for t in top_del:
        b = re.sub(r"\n%s<%s>[^<]*</%s>" % (ind, t, t), "", b)
    for t, v in (top or {}).items():
        if t.startswith("RAW:"):
            if v.strip() not in b:
                cl = b.rindex("\n")
                b = b[:cl] + "\n" + ind + v.strip() + b[cl:]
            continue
        if re.search(r"\n%s<%s>[^<]*</%s>" % (ind, t, t), b):
            b = re.sub(r"(\n%s)<%s>[^<]*</%s>" % (ind, t, t), r"\1<%s>%s</%s>" % (t, v, t), b, count=1)
        else:
            g = gd_span(b)
            pos = g[1] if g else b.index("\n", b.index("</label>"))
            b = b[:pos] + "\n%s<%s>%s</%s>" % (ind, t, v, t) + b[pos:]
    text = text[:s] + b + text[e:]
    p.write_text(text)


TN = {1: "MkI", 2: "MkII", 3: "MkIII"}
NOCOL = ("color", "colorTwo")

# ---- defense
edit("Defense/Defense_Cover.xml", "DNDM_Defense_Sandbags", {"texPath": T + "Defense/DevilSandbags_Atlas"}, NOCOL,
     {"uiIconPath": T + "Defense/DevilSandbags_MenuIcon"}, ("uiIconColor",))
edit("Defense/Defense_Cover.xml", "DNDM_Defense_Barricade", {"texPath": T + "Defense/DevilBarricade_Atlas"}, NOCOL,
     {"uiIconPath": T + "Defense/DevilBarricade_MenuIcon"}, ("uiIconColor",))
for t in (1, 2, 3):
    n = TN[t]
    edit("Defense/Defense_Traps.xml", "DNDM_Defense_SpikeTrap" + n, {"texPath": T + "Defense/DevilSpikeTrap_" + n}, NOCOL, None, ("uiIconColor",))
    edit("Defense/Defense_Turrets.xml", "DNDM_Defense_Bullet" + n, {"texPath": T + "Defense/DevilBullet_" + n}, NOCOL)
    edit("Defense/Defense_Turrets.xml", "DNDM_Defense_TurretGun" + n, {"texPath": T + "Defense/DevilTurret_%s_Top" % n}, NOCOL)
    edit("Defense/Defense_Turrets.xml", "DNDM_Defense_Turret" + n,
         {"texPath": T + "Defense/DevilTurret_%s_Base" % n, "drawSize": "(1,1)" if t == 1 else "(2,2)"}, NOCOL + ("drawOffset",),
         {"uiIconPath": T + "Defense/DevilTurret_%s_MenuIcon" % n}, ("uiIconColor",))
# Mk I: make the default top size explicit (the top texture is drawn for 2 cells)
p = DEFS / "Defense/Defense_Turrets.xml"
x = p.read_text()
if "<turretGunDef>DNDM_Defense_TurretGunMkI</turretGunDef>\n" in x and "DNDM_Defense_TurretGunMkI</turretGunDef>\n      <turretTopDrawSize>" not in x:
    x = x.replace("<turretGunDef>DNDM_Defense_TurretGunMkI</turretGunDef>\n", "<turretGunDef>DNDM_Defense_TurretGunMkI</turretGunDef>\n      <turretTopDrawSize>2</turretTopDrawSize>\n", 1)
    p.write_text(x)

# ---- extras
edit("Extras/Extras_Doors.xml", "DNDM_ExtrasDoorBase", {"shaderType": "CutoutComplex"})
for t in (1, 2, 3):
    n = TN[t]
    edit("Extras/Extras_Doors.xml", "DNDM_Extras_InstantDoor_" + n, {"texPath": T + "Extras/DevilInstantDoor_%s_Mover" % n}, NOCOL,
         {"uiIconPath": T + "Extras/DevilInstantDoor_%s_MenuIcon" % n})
    edit("Extras/Extras_GrowthLamps.xml", "DNDM_Extras_GrowthLamp_" + n, {"texPath": T + "Extras/DevilGrowthLamp_" + n}, NOCOL)
    edit("Extras/Extras_HealingStations.xml", "DNDM_Extras_HealingStation_" + n, {"texPath": T + "Extras/DevilHealingStation_" + n}, NOCOL)
    edit("Extras/Extras_MoodAuras.xml", "DNDM_Extras_MoodAura_" + n, {"texPath": T + "Extras/DevilMoodAura_" + n}, NOCOL)
    edit("Extras/Extras_Shelves.xml", "DNDM_Extras_InfiniteShelf_" + n, {"texPath": T + "Extras/DevilShelf_" + n}, NOCOL)
    edit("Extras/Extras_ResearchBanks.xml", "DNDM_Extras_ResearchBank_" + n,
         {"texPath": T + "Extras/DevilResearchBank_" + n, "drawSize": "(3,2)" if t == 1 else "(5,2)"}, NOCOL + ("shaderType",))
edit("Extras/Extras_MoodAuras.xml", "DNDM_ExtrasAuraBase", {"drawSize": "(1.5,1.5)"})
edit("Extras/Extras_Shelves.xml", "DNDM_ExtrasShelfBase", {"drawSize": "(2,1)"})

# ---- floors (2.2): one gray texture per family, the tier is the tint, a painted menu icon; all three come from dndmart/floors.py
# (needs numpy/pillow/resvg like build.py: uv run --with resvg-py --with pillow --with numpy python3 tools/art/apply_defs.py)
import sys  # noqa: E402
sys.path.insert(0, str(Path(__file__).resolve().parent))
from dndmart import floors as FLOORS  # noqa: E402
for d, col in FLOORS.FLOOR_COLORS.items():
    if d.startswith("DNDM_Floor_"):
        edit("Floors/Floors_Terrain.xml", d, None, (), {"texturePath": FLOORS.floor_texture(d), "color": "(%d,%d,%d)" % col, "uiIconPath": FLOORS.icon_path(d)})
    elif d.startswith("DNDM_AngelHome_"):
        edit("AngelHome/AngelHome_FeatherFloor.xml", d, None, (), {"texturePath": FLOORS.floor_texture(d), "color": "(%d,%d,%d)" % col, "uiIconPath": FLOORS.icon_path(d)})
    # DNDM_AngelBody_* (Stubbing Stones): tools/defgen/angel_body_decay.py writes them

# ---- furniture
edit("Furniture/Furniture_Beds.xml", "DNDM_Bed", {"texPath": T + "Furniture/DevilBed", "drawSize": "(1,2)", "color": "(255,255,255)"})
edit("Furniture/Furniture_Beds.xml", "DNDM_DoubleBed", {"texPath": T + "Furniture/DevilDoubleBed", "drawSize": "(2,2)", "color": "(255,255,255)"})
edit("Furniture/Furniture_Emanator.xml", "DNDM_FurnEmanatorBase", {"drawSize": "(1.5,1.5)"})
for t in (1, 2, 3):
    edit("Furniture/Furniture_Emanator.xml", "DNDM_PsychicEmanator_" + "I" * t, {"texPath": T + "Furniture/DevilEmanator_" + TN[t]}, NOCOL)
edit("Furniture/Furniture_Room.xml", "DNDM_EndTable", {"texPath": T + "Furniture/DevilEndTable"}, NOCOL)
edit("Furniture/Furniture_Room.xml", "DNDM_Dresser", {"texPath": T + "Furniture/DevilDresser"}, NOCOL)
edit("Furniture/Furniture_Room.xml", "DNDM_NobleBureau", {"texPath": T + "Furniture/DevilNobleBureau"}, NOCOL)

# ---- hospitality
for t in (1, 2, 3):
    n = TN[t]
    edit("Hospitality/Hospitality_Devils.xml", "DNDM_Hospitality_Concierge_" + n, {"texPath": T + "Hospitality/DevilConcierge_" + n}, NOCOL)
    edit("Hospitality/Hospitality_Devils.xml", "DNDM_Hospitality_Atm_" + n, {"texPath": T + "Hospitality/DevilATM_" + n}, NOCOL)
edit("Hospitality/Hospitality_Devils.xml", "DNDM_Hospitality_Croupier", {"texPath": T + "Hospitality/DevilCroupier", "drawSize": "(1.5,1.5)"}, NOCOL)
edit("Hospitality/Hospitality_Devils.xml", "DNDM_Hospitality_Critic", {"texPath": T + "Hospitality/DevilCriticThrone", "drawSize": "(1,1)"}, NOCOL)

# ---- light
edit("Light/Light_Lamps.xml", "DNDM_Light_StandingLamp", {"texPath": T + "Light/DevilStandingLamp"}, NOCOL)
edit("Light/Light_Lamps.xml", "DNDM_Light_WallLamp", {"texPath": T + "Light/DevilWallLamp"}, NOCOL, {"uiIconPath": T + "Light/DevilWallLamp_north"})
edit("Light/Light_Lamps.xml", "DNDM_Light_FloodLight", {"texPath": T + "Light/DevilFloodLight", "drawSize": "2"}, NOCOL)
edit("Light/Light_Lamps.xml", "DNDM_Light_SunLampMkI", {"texPath": T + "Light/DevilSunLamp_MkI"}, NOCOL)
edit("Light/Light_Lamps.xml", "DNDM_Light_SunLampMkII", {"texPath": T + "Light/DevilSunLamp_MkII"}, NOCOL)
edit("Light/Light_Torches.xml", "DNDM_Light_Torch", {"texPath": T + "Light/DevilTorch"}, NOCOL, {"uiIconPath": T + "Light/DevilTorch_MenuIcon"})
edit("Light/Light_Torches.xml", "DNDM_Light_WallTorch", {"texPath": T + "Light/DevilWallTorch"}, NOCOL, {"uiIconPath": T + "Light/DevilWallTorch_north"})

# ---- power
for t in (1, 2, 3):
    n = TN[t]
    edit("Power/Power_Batteries.xml", "DNDM_Battery_" + n, {"texPath": T + "Power/DevilBattery_" + n, "drawSize": "(1,2)"}, NOCOL)
    edit("Power/Power_Reactors.xml", "DNDM_Reactor_" + n, {"texPath": T + "Power/DevilReactor_" + n}, NOCOL)
edit("Power/Power_Renewables.xml", "DNDM_WindTurbine", {"texPath": T + "Power/DevilWindTurbineBody"}, NOCOL, {"uiIconPath": T + "Power/DevilWindTurbineBody_south"})
edit("Power/Power_Renewables.xml", "DNDM_SolarPanel", {"texPath": T + "Power/DevilSolarPanel"}, NOCOL)

# ---- creator
edit("Replicator/Replicator_Buildings.xml", "DNDM_ReplicatorBase", {"drawSize": "(3,1)"}, ("shaderType",))
for t in (1, 2, 3):
    edit("Replicator/Replicator_Buildings.xml", "DNDM_Replicator_" + TN[t], {"texPath": T + "Production/DevilCreator_" + TN[t]}, NOCOL)

# ---- temperature
edit("Temperature/DNDM_Temperature_Things.xml", "DNDM_Campfire", {"texPath": T + "Temperature/DevilCampfire"}, NOCOL, {"uiIconPath": T + "Temperature/DevilCampfire_MenuIcon"})
for t in (1, 2, 3):
    edit("Temperature/DNDM_Temperature_Things.xml", "DNDM_Cooler" + TN[t], {"texPath": T + "Temperature/DevilCooler_" + TN[t]}, NOCOL)
edit("Temperature/DNDM_Temperature_Things.xml", "DNDM_Hellfire", {"texPath": T + "Temperature/DevilHellfire"}, NOCOL)
edit("Temperature/DNDM_Temperature_Things.xml", "DNDM_SpaceFreezer", {"texPath": T + "Temperature/DevilSpaceFreezer"}, NOCOL)
edit("Temperature/DNDM_Temperature_Things.xml", "DNDM_UltimateTemperatureUnit", {"texPath": T + "Temperature/DevilUltimateTemperatureUnit"}, NOCOL)

# ---- walls
W = T + "Walls/"
for t in (1, 2, 3):
    n = TN[t]
    stuff_icons = ("<uiIconPathsStuff Inherit=\"False\">" + "".join(
        "<li><appearance>%s</appearance><iconPath>%sIcons/DevilWall_%s_%s_MenuIcon</iconPath></li>" % (a, W, n, a) for a in ("Planks", "Bricks", "Metal")) + "</uiIconPathsStuff>")
    edit("Walls/Walls.xml", "DNDM_Wall_Stuff_" + n, {"texPath": W + "DevilWall_" + n}, (), {"uiIconPath": W + "Icons/DevilWall_%s_Smooth_MenuIcon" % n, "RAW:icons": stuff_icons}, gd_create=True)
    edit("Walls/Walls.xml", "DNDM_Wall_Free_" + n, {"texPath": W + "DevilFreeWall_" + n, "graphicClass": "Graphic_Single"}, NOCOL,
         {"uiIconPath": W + "Icons/DevilFreeWall_%s_MenuIcon" % n, "RAW:icons": "<uiIconPathsStuff Inherit=\"False\" />"})
edit("Walls/Walls.xml", "DNDM_Wall_Everlasting", {"texPath": W + "DevilEverlastingWall", "graphicClass": "Graphic_Single"}, NOCOL,
     {"uiIconPath": W + "Icons/DevilEverlastingWall_MenuIcon", "RAW:icons": "<uiIconPathsStuff Inherit=\"False\" />"})
print("defs updated")
