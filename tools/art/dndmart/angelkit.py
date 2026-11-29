"""Definitely Not Dev Mode 2.1: the "Angel's" design language, the mirror image of the Devil's one (kit.py).

Shared look for every Angel's building (they make the game harder, but look holy and pleased with themselves):
- bodies in white / warm marble with pale grey veins (never pure white: the H&H warm outline still reads on them),
- sky-blue / cyan-white glow for anything that works (orbs, lenses, seams) instead of the Devil's ember,
- small golden halos and feathered wings as the signature motif, gold for trim and hinges,
- a tier marker that reads at 64 px per cell: little gold stars (Mk. I = 1, II = 2, III = 3) on a marble plate whose rim has the tier
  metal (Mk. I copper, Mk. II silver, Mk. III gold, same as the Devil's). Mk. III also gets a second halo ring.
Use it like kit.py:  from .angelkit import *   then  c = Canvas(1, 1) ...  reg("Things/DNDM/Angel/<Area>/<Family>_MkI", fn)
Art goes to Common/Textures/Things/DNDM/Angel/<Area>/ (one module per area: angel_<area>.py, auto-imported by build.py).
"""
import math
from .kit import *  # noqa: F401,F403  (Canvas, D, TIER, TIER_NAME, OUT, light, dark, mix, plinth, octagon, glowdot, view_canvas ...)
from .kit import Canvas, D, TIER, TIER_NAME, OUT, light, dark, mix, plinth, octagon, view_canvas

A = dict(
    mar="#e9e4da", mar_l="#f7f3ea", mar_d="#c8c0b2",          # marble bodies
    vein="#b3aa9b",                                           # marble veins
    sky="#7cc4f0", sky_l="#c8ecff", sky_d="#3f8fc8",          # holy glow (the Angel's "ember")
    gold="#e2b84a", gold_l="#f7dc86", gold_d="#a77d26",       # halos, trim
    feather="#f4f1ea", feather_d="#cfc8ba",                   # wings
    lilac="#b9a6e6", lilac_d="#7f68b8",                       # cloth, sashes
    rose="#e8a9b4", rose_d="#b56b7a",                         # soft accents (sermon, mercy)
    storm="#6f7d93", storm_d="#47526a",                       # sky / weather areas
    verd="#7fb7a0", verd_d="#4c8470",                         # verdigris on old brass (decay area)
)
STAR = {1: TIER[1], 2: TIER[2], 3: TIER[3]}


def star(c, x, y, r, col=None, sw=1.4):
    """five-pointed star centred at (x, y)"""
    col = col or A["gold"]
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.45
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    c.poly(pts, col, sw=sw, hl=False)


def stars(c, x, y, tier, r=4.6, gap=11, col=None):
    """tier stars centred at (x, y)"""
    if not tier:
        return
    for i in range(tier):
        star(c, x + (i - (tier - 1) / 2) * gap, y, r, col or A["gold_l"])


def aplate(c, x, y, tier, w=None, h=15):
    """tier plate centred at (x, y): marble plate, tier-metal rim, gold stars (the Angel's version of kit.plate)"""
    if not tier:
        return
    w = w or (14 + tier * 11)
    c.rect(x - w / 2, y - h / 2, w, h, TIER[tier], r=4, sw=2.4, hl=False, sh=False)
    c.rect(x - w / 2 + 3, y - h / 2 + 3, w - 6, h - 6, A["mar_d"], r=2.5, sw=0, hl=False, sh=False)
    stars(c, x, y, tier, r=3.6, gap=10, col=A["gold_l"])


def halo(c, x, y, rx, tier=1, col=None, sw=2.6):
    """golden halo (flat ellipse) centred at (x, y); Mk. III gets a second, thinner ring above"""
    col = col or A["gold"]
    c.glow(x, y, rx * 1.6, A["gold_l"], 0.25)
    c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="%.1f"/>' % (x, y, rx, rx * 0.32, OUT, sw + 2.6))
    c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="%.1f"/>' % (x, y, rx, rx * 0.32, col, sw))
    c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="1.2"/>' % (x, y - 1, rx * 0.9, rx * 0.25, A["gold_l"]))
    if tier >= 3:
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="%.1f"/>' % (x, y - rx * 0.42, rx * 0.72, rx * 0.22, OUT, sw + 1.6))
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="%.1f"/>' % (x, y - rx * 0.42, rx * 0.72, rx * 0.22, A["gold_l"], sw * 0.7))


def wing(c, x, y, s, side=-1, col=None, tip=None, sw=2.4):
    """one feathered wing rooted at (x, y), spreading up and outward. side -1 = left, +1 = right. s = span"""
    col = col or A["feather"]
    tip = tip or A["feather_d"]
    k = side
    # main shape
    pts = [(x, y), (x + k * s * 0.35, y - s * 0.55), (x + k * s * 0.85, y - s * 0.78), (x + k * s * 1.0, y - s * 0.55),
           (x + k * s * 0.9, y - s * 0.35), (x + k * s * 0.98, y - s * 0.18), (x + k * s * 0.8, y - s * 0.02),
           (x + k * s * 0.82, y + s * 0.14), (x + k * s * 0.55, y + s * 0.12), (x + k * s * 0.25, y + s * 0.1)]
    c.poly(pts, col, sw=sw, hl=False)
    # feather lines
    for f in (0.35, 0.55, 0.75):
        c.line(x + k * s * 0.18, y - s * 0.05, x + k * s * f, y - s * (0.55 - f * 0.45), tip, w=1.4)
    c.line(x + k * s * 0.3, y - s * 0.45, x + k * s * 0.82, y - s * 0.68, light(col, .5), w=1.4)


def wings(c, x, y, s, gap, tier=0, col=None):
    """pair of wings, roots at (x -/+ gap, y); Mk. III gets gold tips"""
    tip = A["gold"] if tier == 3 else None
    wing(c, x - gap, y, s, -1, col, tip)
    wing(c, x + gap, y, s, +1, col, tip)


def orb(c, x, y, r, col=None, op=0.5):
    """the Angel's light: soft sky glow + bright core (the one allowed gradient, like the Devil's glowdot)"""
    col = col or A["sky"]
    c.glow(x, y, r * 3.0, col, op)
    c.circle(x, y, r, A["sky_l"], sw=1.8, hl=False, sh=False)
    c.dot(x - r * 0.3, y - r * 0.3, r * 0.4, "#ffffff")


def marble(c, x, y, w, h, r=8, sw=3.2, veins=2, seed=0):
    """a marble block with a few veins"""
    c.rect(x, y + 4, w, h, A["mar_d"], r=r, sw=sw, hl=False)
    c.rect(x, y, w, h - 2, A["mar"], r=r, sw=sw)
    for i in range(veins):
        f = (seed * 37 + i * 53) % 100 / 100.0
        x0 = x + w * (0.15 + 0.6 * f)
        c.pline([(x0, y + h * 0.2), (x0 + w * 0.08, y + h * 0.45), (x0 - w * 0.04, y + h * 0.75)], A["vein"], 1.3)


def pedestal(c, cx, cy, r, top=None, apron=12, sw=3.5):
    """octagonal marble pedestal in 3/4 view (kit.plinth in marble)"""
    plinth(c, cx, cy, r, top or A["mar"], apron=apron, sw=sw)


def seam(c, pts, col=None, w=2.2):
    """glowing sky-blue seam (polyline) with a dark rim: the Angel's version of kit.crack"""
    col = col or A["sky"]
    c.pline(pts, dark(col, .45), w + 2.2)
    c.pline(pts, col, w)


def emblem(c, glyph, ring=None, bg=None):
    """area icon for the settings window: marble medallion with halo, wings and a glyph function glyph(c, cx, cy, s)"""
    ring = ring or A["gold"]
    bg = bg or A["mar"]
    wings(c, 64, 70, 40, 22, 0)
    c.circle(64, 66, 34, ring, sw=3.2)
    c.circle(64, 66, 28, bg, sw=2.2, hl=False)
    glyph(c, 64, 66, 22)
    halo(c, 64, 22, 22, 1)
