"""Floors (2.2): calm, vanilla-like terrain textures + one menu icon per floor.

How vanilla floors are made (1.7 shaders TerrainHard / TerrainFadeRough): ONE texture covers 16 x 16 cells and is MULTIPLIED by
TerrainDef.color. The textures are bright, low-contrast grayscale (GenericFloorTile: 16 x 16 plain tiles, a soft darker grout, mean
211 / std 14); the hue is the def's <color>. The Devil's floors work the same way now ("less is more", Julius 29.11.2026):

  * one grayscale texture per FAMILY, shared by Mk. I/II/III; the tier is only the colour (FLOOR_COLORS, written into the defs),
  * one soft seam per tile, no icons, studs, hazard slashes or seam grids in the texture (the identity lives in the menu icon),
  * 1024 px like vanilla (64 px per cell; 512 px mud looked soft next to vanilla Mud in game).

Textures (gray, RGB; floortex.py builds them, every one tiles exactly):
  Terrain/DNDM/DevilTile        healing and light floors: 1-cell tiles, grout like vanilla GenericFloorTile
  Terrain/DNDM/DevilPlate       plasteel and reality floors: 2 x 2-cell plates, thin seam, faintly brushed
  Terrain/DNDM/DevilPrisonTile  prison floors: small half-cell tiles (institutional)
  Terrain/DNDM/DevilMud, DevilSoil   mud and fertile floors (FadeRough edges)
  Things/DNDM/Angel/Home/FeatherFloor, Things/DNDM/Angel/Body/StubbingStone   the two Angel's floors
Menu icons (128 px, tinted crop + the family's motif + tier slashes): Things/DNDM/Floors/<Family>_Mk<I..III>_MenuIcon and
Things/DNDM/Angel/<Home|Body>/<Family>_Mk<I..III>_MenuIcon. A TerrainDef with uiIconPath draws its icon as painted (uiIconColor stays
white), so the icons carry the colour themselves.
"""
import base64
import io
import math
from PIL import Image
from . import floortex as ft
from .kit import D, TIER, OUT, light, dark, Canvas, sigil
from .reg import reg

N = 16          # cells per texture side (kept for older imports)
C = 128         # design units per cell
W = N * C

# ---------------------------------------------------------------- colours: <color> of every floor def (apply_defs.py writes them)
FLOOR_COLORS = {
    "DNDM_Floor_MudI": (104, 80, 60), "DNDM_Floor_MudII": (100, 68, 54), "DNDM_Floor_MudIII": (86, 62, 74),
    "DNDM_Floor_PlasteelI": (130, 136, 142), "DNDM_Floor_PlasteelII": (124, 136, 152), "DNDM_Floor_PlasteelIII": (132, 150, 170),
    "DNDM_Floor_Reality": (88, 78, 112),
    "DNDM_Floor_HealI": (128, 150, 134), "DNDM_Floor_HealII": (118, 152, 130), "DNDM_Floor_HealIII": (108, 154, 124),
    "DNDM_Floor_LightI": (186, 178, 158), "DNDM_Floor_LightII": (196, 184, 150), "DNDM_Floor_LightIII": (206, 190, 140),
    "DNDM_Floor_FertileI": (90, 72, 54), "DNDM_Floor_FertileII": (82, 64, 46), "DNDM_Floor_FertileIII": (74, 56, 38),
    "DNDM_Floor_PrisonI": (148, 122, 102), "DNDM_Floor_PrisonII": (156, 116, 92), "DNDM_Floor_PrisonIII": (164, 110, 80),
    "DNDM_AngelHome_FeatherFloor_MkI": (206, 200, 190), "DNDM_AngelHome_FeatherFloor_MkII": (194, 200, 212),
    "DNDM_AngelHome_FeatherFloor_MkIII": (214, 202, 170),
    "DNDM_AngelBody_StubbingStone_MkI": (150, 142, 128), "DNDM_AngelBody_StubbingStone_MkII": (140, 132, 120),
    "DNDM_AngelBody_StubbingStone_MkIII": (128, 120, 110),
}

# texture of every floor def (path below Textures, no extension)
T_TILE, T_PLATE, T_PRISON = "Terrain/DNDM/DevilTile", "Terrain/DNDM/DevilPlate", "Terrain/DNDM/DevilPrisonTile"
T_MUD, T_SOIL = "Terrain/DNDM/DevilMud", "Terrain/DNDM/DevilSoil"
T_FEATHER, T_STUB = "Things/DNDM/Angel/Home/FeatherFloor", "Things/DNDM/Angel/Body/StubbingStone"
ROM = ("I", "II", "III")


def floor_texture(defname):
    for key, tex in (("_Mud", T_MUD), ("_Plasteel", T_PLATE), ("_Reality", T_PLATE), ("_Heal", T_TILE), ("_Light", T_TILE),
                     ("_Fertile", T_SOIL), ("_Prison", T_PRISON), ("FeatherFloor", T_FEATHER), ("StubbingStone", T_STUB)):
        if key in defname:
            return tex
    raise KeyError(defname)


def icon_path(defname):
    if defname.startswith("DNDM_AngelHome_"):
        return "Things/DNDM/Angel/Home/" + defname[len("DNDM_AngelHome_"):] + "_MenuIcon"
    if defname.startswith("DNDM_AngelBody_"):
        return "Things/DNDM/Angel/Body/" + defname[len("DNDM_AngelBody_"):] + "_MenuIcon"
    fam, tier = _family(defname)
    return "Things/DNDM/Floors/%sFloor%s_MenuIcon" % (fam, "" if tier == 0 else "_Mk" + ROM[tier - 1])


def _family(defname):
    """DNDM_Floor_MudII -> (Mud, 2); DNDM_Floor_Reality -> (Reality, 0); DNDM_AngelHome_FeatherFloor_MkIII -> (FeatherFloor, 3)"""
    parts = defname.split("_")
    if parts[-1].startswith("Mk"):
        return parts[-2], len(parts[-1]) - 2
    s = parts[-1]
    for r in ("III", "II", "I"):
        if s.endswith(r) and s[:-len(r)]:
            return s[:-len(r)], len(r)
    return s, 0


# ---------------------------------------------------------------- gray textures (memoised: icons crop them)
_CACHE = {}


def gray(path):
    if path not in _CACHE:
        _CACHE[path] = _BUILD[path]()
    return _CACHE[path]


def devil_tile(seed=1):
    """vanilla GenericFloorTile, a touch softer: 1-cell tiles, 6 px grout 9 % darker, faint tile-to-tile tone, soft mottling"""
    n = 1024
    off, _ = ft.tiles(n, 64, grout=6, depth=19, seed=seed, var=0.018, bevel=3)
    lum = 216 + off + ft.fbm(n, [(70, 3.0), (10, 1.4)], seed) + ft.grain(n, 1.5, seed)
    return ft.finish(lum, mean=210, std_max=13, name="DevilTile")


def devil_plate(seed=2):
    """plasteel: 2 x 2-cell plates, a thin dark seam with a light lip, faintly brushed metal (horizontal streaks)"""
    n = 1024
    off, _ = ft.tiles(n, 128, grout=3, depth=26, seed=seed, var=0.02, bevel=6)
    brushed = ft.noise(n, 0.9, seed, aniso=60, angle=0) * 1.3
    lum = 214 + off + brushed + ft.fbm(n, [(80, 2.5), (12, 1.0)], seed) + ft.grain(n, 1.0, seed)
    return ft.finish(lum, mean=210, std_max=13, name="DevilPlate")


def prison_tile(seed=3):
    """small half-cell tiles with a firm grout: the washable institutional floor"""
    n = 1024
    off, _ = ft.tiles(n, 32, grout=3, depth=17, seed=seed, var=0.02, bevel=2)
    lum = 214 + off + ft.fbm(n, [(60, 3.5), (6, 1.2)], seed) + ft.grain(n, 1.5, seed)
    return ft.finish(lum, mean=206, std_max=14, name="DevilPrisonTile")


def devil_mud(seed=4):
    """soft trampled mud: clouds, a few soft ruts and wet patches, specks (no outlines, no shapes that repeat)"""
    n = 1024
    lum = 200 + ft.fbm(n, [(80, 11.0), (26, 9.0), (8, 7.0), (2.5, 6.0), (1.0, 4.0)], seed)
    lum += ft.strokes(n, 10, 280, 16, -15, seed, curl=1.2, soft=6.0)
    lum += ft.specks(n, 5000, 1.4, -24, seed) + ft.specks(n, 2600, 1.2, 16, seed + 5)
    lum += ft.grain(n, 5, seed)
    return ft.finish(lum, mean=200, std_max=24, name="DevilMud")


def devil_soil(seed=5):
    """loose dark soil: finer crumbs than the mud, no ruts"""
    n = 1024
    lum = 200 + ft.fbm(n, [(60, 10.0), (16, 8.0), (5, 7.0), (2.0, 5.0)], seed)
    lum += ft.specks(n, 9000, 1.8, -26, seed) + ft.specks(n, 6000, 1.5, 20, seed + 5)
    lum += ft.grain(n, 6, seed)
    return ft.finish(lum, mean=200, std_max=24, name="DevilSoil")


def feather_floor(seed=6):
    """cloud-soft: fine fibre like vanilla carpet, quilted in soft 2 x 2-cell squares"""
    n = 1024
    q, _ = ft.lines(n, 128, 3.0, -11, edge_soft=1.8)
    lum = 222 + q + ft.fbm(n, [(60, 3.0), (14, 1.6)], seed) + ft.noise(n, 0.7, seed + 9) * 3.5 + ft.specks(n, 500, 0.8, 9, seed)
    return ft.finish(lum, mean=214, std_max=12, name="FeatherFloor")


def stubbing_stone(seed=7):
    """set stones (cobbles), about two per cell: dark joints, each stone its own tone, slightly domed"""
    n = 1024
    d1, d2, idm = ft.cells_voronoi(n, 32, seed, jitter=0.7)
    edge = d2 - d1
    joint = ft._band(edge, 1.6, 1.2)
    rng = __import__("numpy").random.default_rng(seed)
    tone = rng.uniform(-0.045, 0.045, idm.max() + 1)[idm] * 210
    dome = -0.25 * __import__("numpy").clip(d1 - 6, 0, 30)
    lum = 214 + (tone + dome) * (1 - joint) - 30 * joint + ft.fbm(n, [(40, 2.5), (1.5, 2.0)], seed)
    return ft.finish(lum, mean=200, std_max=20, name="StubbingStone")


_BUILD = {T_TILE: devil_tile, T_PLATE: devil_plate, T_PRISON: prison_tile, T_MUD: devil_mud, T_SOIL: devil_soil,
          T_FEATHER: feather_floor, T_STUB: stubbing_stone}


# ---------------------------------------------------------------- menu icons: the tinted floor + the family's motif
def heart(c, x, y, s, col):
    c.raw('<path d="M%.1f %.1f c%.1f %.1f %.1f %.1f 0 %.1f c%.1f %.1f %.1f %.1f 0 %.1f z" fill="%s" stroke="%s" stroke-width="3.5" stroke-linejoin="round"/>' % (
        x, y + s * 0.62, -s * 1.05, -s * 0.72, -s * 0.62, -s * 1.62, -s * 1.1, s * 0.62, -s * 0.48, s * 1.05, s * 0.52, s * 1.1, col, OUT))


def sun(c, x, y, s, col):
    for k in range(8):
        a = math.radians(k * 45 + 22.5)
        c.raw('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="6" stroke-linecap="round"/>' % (
            x + math.cos(a) * s * 0.62, y + math.sin(a) * s * 0.62, x + math.cos(a) * s * 0.95, y + math.sin(a) * s * 0.95, col))
    c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="3.5"/>' % (x, y, s * 0.45, col, OUT))


def chain(c, x, y, s, col):
    for k in (-1, 0, 1):
        rot = 0 if k == 0 else 90
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="9" transform="rotate(%d %.1f %.1f)"/>' % (
            x + k * s * 0.62, y, s * 0.42, s * 0.24, OUT, rot, x + k * s * 0.62, y))
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="5" transform="rotate(%d %.1f %.1f)"/>' % (
            x + k * s * 0.62, y, s * 0.42, s * 0.24, col, rot, x + k * s * 0.62, y))


def star4(c, x, y, r, col):
    c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" fill="%s" stroke="%s" stroke-width="2.5" stroke-linejoin="round"/>' % (
        x, y - r, x, y, x + r, y, x, y, x, y + r, x, y, x - r, y, x, y, x, y - r, col, OUT))


def stars(c, x, y, s, col):
    for dx, dy, r in ((-0.3, -0.25, 0.55), (0.45, 0.25, 0.4), (-0.25, 0.55, 0.28)):
        star4(c, x + dx * s, y + dy * s, r * s, col)


def sprout(c, x, y, s, col):
    c.raw('<path d="M%.1f %.1f V%.1f" stroke="%s" stroke-width="9" stroke-linecap="round"/>' % (x, y + s * 0.7, y - s * 0.1, OUT))
    c.raw('<path d="M%.1f %.1f V%.1f" stroke="%s" stroke-width="5" stroke-linecap="round"/>' % (x, y + s * 0.7, y - s * 0.1, col))
    for side in (-1, 1):
        c.raw('<path d="M%.1f %.1f q%.1f %.1f %.1f %.1f q%.1f %.1f %.1f %.1f z" fill="%s" stroke="%s" stroke-width="3.5" stroke-linejoin="round"/>' % (
            x, y + s * 0.05, side * s * 0.25, -s * 0.6, side * s * 0.85, -s * 0.55, -side * s * 0.05, s * 0.5, -side * s * 0.85, s * 0.55, col, OUT))


def boot(c, x, y, s, col):
    """mud: two footprints, left and right, a step apart"""
    for dx, dy, rot in ((-0.42, 0.25, -12), (0.42, -0.35, 12)):
        fx, fy = x + dx * s, y + dy * s
        c.raw('<g transform="rotate(%d %.1f %.1f)">' % (rot, fx, fy))
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" stroke="%s" stroke-width="3"/>' % (fx, fy - s * 0.18, s * 0.24, s * 0.4, col, OUT))
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" stroke="%s" stroke-width="3"/>' % (fx, fy + s * 0.48, s * 0.18, s * 0.2, col, OUT))
        c.raw('</g>')


def plasteel_mark(c, x, y, s, col):
    sigil(c, x, y + s * 0.1, s * 0.8, col)


def feather(c, x, y, s, col):
    c.raw('<g transform="rotate(-38 %.1f %.1f)">' % (x, y))
    c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" fill="%s" stroke="%s" stroke-width="3.5" stroke-linejoin="round"/>' % (
        x, y - s, x + s * 0.55, y - s * 0.1, x, y + s * 0.8, x - s * 0.55, y - s * 0.1, x, y - s, col, OUT))
    c.raw('<path d="M%.1f %.1f L%.1f %.1f" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % (x, y - s * 0.85, x, y + s * 1.05, OUT))
    c.raw('</g>')


def spike(c, x, y, s, col):
    c.raw('<path d="M%.1f %.1f L%.1f %.1f L%.1f %.1f Z" fill="%s" stroke="%s" stroke-width="3.5" stroke-linejoin="round"/>' % (
        x, y - s * 0.75, x + s * 0.7, y + s * 0.55, x - s * 0.7, y + s * 0.55, col, OUT))
    c.raw('<path d="M%.1f %.1f L%.1f %.1f L%.1f %.1f Z" fill="%s"/>' % (x, y - s * 0.75, x - s * 0.7, y + s * 0.55, x - s * 0.15, y + s * 0.55, light(col, .25)))


MOTIF = {"Mud": (boot, D["bone_d"]), "Plasteel": (plasteel_mark, D["ember"]), "Reality": (stars, D["violet_l"]),
         "Heal": (heart, "#c8443c"), "Light": (sun, D["sun"]), "Fertile": (sprout, D["jade"]), "Prison": (chain, "#c9c2b8"),
         "FeatherFloor": (feather, "#fbfaf6"), "StubbingStone": (spike, "#d8d1c0")}


def tinted_png_b64(path, color, cells=2):
    g = gray(path)
    px = g.width // 16 * cells
    im = ft.tint(g.crop((0, 0, px, px)), color).resize((128, 128), Image.LANCZOS)
    b = io.BytesIO()
    im.save(b, "PNG")
    return base64.b64encode(b.getvalue()).decode()


def floor_icon(defname):
    fam, tier = _family(defname)
    fn, col = MOTIF[fam]

    def make(view, cells, masked):
        c = Canvas(1, 1)
        c.raw('<defs><clipPath id="r"><rect x="3" y="3" width="122" height="122" rx="12"/></clipPath></defs>')
        c.raw('<image x="0" y="0" width="128" height="128" clip-path="url(#r)" href="data:image/png;base64,%s"/>' %
              tinted_png_b64(floor_texture(defname), FLOOR_COLORS[defname]))
        fn(c, 64, 60, 30, col)
        for k in range(tier):    # the tier, as on every Devil's machine: ember slashes bottom left
            c.raw('<path d="M%.0f 112 l12 -16 h9 l-12 16 z" fill="%s" stroke="%s" stroke-width="2"/>' % (14 + k * 15, TIER[tier] if tier else D["ember"], OUT))
        c.raw('<rect x="3" y="3" width="122" height="122" rx="12" fill="none" stroke="#1c1412" stroke-width="4"/>')
        return c
    return make


# ---------------------------------------------------------------- registration
for _p in (T_TILE, T_PLATE, T_PRISON, T_MUD, T_SOIL):
    reg(_p, (lambda p: lambda: gray(p))(_p), kind="terrain")
for _d in FLOOR_COLORS:
    if _d.startswith("DNDM_Floor_"):
        reg(icon_path(_d), floor_icon(_d), cells=(1, 1), ppc=128, grain=0)
