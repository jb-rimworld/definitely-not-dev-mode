"""Definitely Not Dev Mode: the "Devil's" design language on top of the Hearth & Harbor house style.

Shared look for every Devil's building:
- bodies in dark basalt / obsidian (never pure black, the H&H warm outline still reads on them),
- ember-orange glow for anything that works (lamp glass, vents, cores, seams),
- small bone-coloured horns as the signature motif, brass for hinges and trim,
- a tier marker that reads at 64 px per cell: ember pips (Mk. I = 1, II = 2, III = 3) on a small plate whose rim has the tier
  metal (Mk. I copper, Mk. II silver, Mk. III gold). Mk. III also gets gold horn tips.
Library: H&H `hhart.style` (Canvas, Frame, slab, cabinet, palette). This module only adds the Devil's parts.
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[4] / "HearthHarbor" / "tools" / "art"))  # the hhart pipeline next to this repo
from hhart.style import *  # noqa: F401,F403  (Canvas, Frame, slab, cabinet, P, OUT, light, dark, mix, arc_pts, rrect_pts, U)
from hhart.style import Canvas, Frame, P, OUT, light, dark, mix, arc_pts  # explicit for linters

D = dict(
    bas="#3e3438", bas_l="#5a4c50", bas_d="#272024",          # basalt bodies
    obs="#2d2636", obs_l="#463c54", obs_d="#1d1824",          # obsidian (violet-black)
    ember="#f07a2a", ember_l="#ffc45e", ember_d="#b2421c",    # glow
    hell="#a3302a", hell_l="#cf4a3c", hell_d="#6c1f1c",       # devil red (velvet, cloth)
    brass="#c9a04e", brass_d="#8c6a30",
    bone="#eadfc4", bone_d="#b8a988",
    ice="#8fd6ec", ice_d="#4f9fbd", frost="#e4f6fb",
    jade="#5fc48a", jade_d="#2f8a5a",
    violet="#9a62d8", violet_l="#c49cf0",
    sun="#ffd85a",
    pale="#d6d2cc",  # neutral stone for stuff-tinted surfaces (multiplied by the stuff colour)
)
TIER = {0: "#9a62d8", 1: "#c0703c", 2: "#cdd2da", 3: "#efc24a"}  # rim metal: copper / silver / gold (0 = everlasting violet)
TIER_NAME = {1: "MkI", 2: "MkII", 3: "MkIII"}


def canvas(wc, hc, masked=False):
    return Canvas(wc, hc, masked)


def view_canvas(cells, view, masked=False):
    w, h = cells
    if view == "east":
        w, h = h, w
    return Canvas(w, h, masked)


# ---------------------------------------------------------------- parts
def horn(c, x, y, s, side=-1, col=None, tip=None, sw=2.6):
    """one curved horn rooted at (x, y), growing up and outward. side -1 = left horn, +1 = right horn. s = length"""
    col = col or D["bone"]
    w = s * 0.42
    pts = [(x - w / 2 * side * -1, y)]
    # outer curve
    outer = [(x + side * (w * 0.5), y), (x + side * (w * 0.9 + s * 0.15), y - s * 0.45), (x + side * (s * 0.55), y - s * 0.95)]
    inner = [(x + side * (s * 0.38), y - s * 0.62), (x + side * (w * 0.2), y - s * 0.28), (x - side * (w * 0.5), y)]
    d = "M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (
        outer[0][0], outer[0][1], outer[1][0], outer[1][1], outer[2][0], outer[2][1],
        inner[0][0], inner[0][1], inner[1][0], inner[1][1], inner[2][0], inner[2][1], pts[0][0], pts[0][1])
    c.path(d, col, sw=sw, m=None)
    # light line on the outer curve
    c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="1.6" stroke-linecap="round"/>' % (
        x + side * (w * 0.25), y - 2, x + side * (w * 0.7 + s * 0.12), y - s * 0.45, x + side * (s * 0.5), y - s * 0.86, light(col, .35)))
    if tip:
        tx, ty = x + side * (s * 0.55), y - s * 0.95
        c.circle(tx - side * s * 0.04, ty + s * 0.1, max(2.2, s * 0.13), tip, sw=1.4, hl=False, sh=False)


def horns(c, x, y, s, gap, tier=0, col=None):
    """pair of horns, roots at (x -/+ gap, y)"""
    tip = TIER[3] if tier == 3 else None
    horn(c, x - gap, y, s, -1, col, tip)
    horn(c, x + gap, y, s, +1, col, tip)


def pips(c, x, y, tier, r=4.2, gap=11, col=None):
    """tier pips centred at (x, y): ember dots with outline"""
    if not tier:
        return
    col = col or D["ember"]
    for i in range(tier):
        px = x + (i - (tier - 1) / 2) * gap
        c.circle(px, y, r, col, sw=1.8, hl=False, sh=False)
        c.dot(px - r * 0.3, y - r * 0.3, r * 0.38, D["ember_l"])


def plate(c, x, y, tier, w=None, h=15, body=None):
    """tier plate centred at (x, y): dark plate, tier-metal rim, ember pips"""
    if not tier:
        return
    w = w or (14 + tier * 11)
    c.rect(x - w / 2, y - h / 2, w, h, TIER[tier], r=4, sw=2.4, hl=False, sh=False)
    c.rect(x - w / 2 + 3, y - h / 2 + 3, w - 6, h - 6, body or D["obs_d"], r=2.5, sw=0, hl=False, sh=False)
    pips(c, x, y, tier, r=3.0, gap=10)


def flame(c, x, y, s, col=None, core=None, sw=2.4):
    """stylised flame, base centre (x, y), height s"""
    col = col or D["ember"]
    core = core or D["sun"]
    w = s * 0.42
    d = "M%.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f Z" % (
        x, y,
        x - w * 1.2, y, x - w * 1.1, y - s * 0.55, x - w * 0.2, y - s * 0.62,
        x - w * 0.3, y - s * 0.8, x + w * 0.1, y - s * 0.95, x + w * 0.15, y - s,
        x + w * 1.3, y - s * 0.55, x + w * 1.1, y, x, y)
    c.path(d, col, sw=sw, m=None)
    d2 = "M%.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f Z" % (
        x, y - s * 0.06, x - w * 0.6, y - s * 0.06, x - w * 0.4, y - s * 0.4, x + w * 0.05, y - s * 0.62,
        x + w * 0.7, y - s * 0.35, x + w * 0.5, y - s * 0.06, x, y - s * 0.06)
    c.path(d2, core, sw=0, m=None)


def sigil(c, x, y, r, col=None, bg=None, sw=2.6):
    """the Devil's mark: a ring with two little horns and a flame inside. Used as the brand on machines."""
    col = col or D["ember"]
    if bg:
        c.circle(x, y, r, bg, sw=sw, hl=False, sh=False)
    c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="%.1f"/>' % (x, y, r * 0.78, col, max(1.6, r * 0.16)))
    for side in (-1, 1):
        c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="%.1f" stroke-linecap="round"/>' % (
            x + side * r * 0.45, y - r * 0.62, x + side * r * 0.75, y - r * 1.05, x + side * r * 0.42, y - r * 1.32, col, max(1.6, r * 0.18)))
    fl = r * 0.9
    d = "M%.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f Z" % (
        x, y + fl * 0.45, x - fl * 0.5, y + fl * 0.4, x - fl * 0.35, y - fl * 0.1, x, y - fl * 0.55,
        x + fl * 0.35, y - fl * 0.1, x + fl * 0.5, y + fl * 0.4, x, y + fl * 0.45)
    c.raw('<path d="%s" fill="%s"/>' % (d, col))


def glowdot(c, x, y, r, col=None, op=0.55):
    """small light: soft glow + bright core (glow is the one allowed gradient, like H&H lamps)"""
    col = col or D["ember"]
    c.glow(x, y, r * 2.6, col, op)
    c.circle(x, y, r, col, sw=2, hl=False, sh=False)
    c.dot(x - r * 0.3, y - r * 0.3, r * 0.45, light(col, .6))


def vents(c, x, y, w, h, n, col=None, glow=True):
    """row of ember vent slits inside a dark box"""
    c.rect(x, y, w, h, D["obs_d"], r=3, sw=2.2, hl=False, sh=False)
    col = col or D["ember"]
    for i in range(n):
        sx = x + 5 + i * (w - 10) / max(1, n - 1) if n > 1 else x + w / 2
        c.line(sx, y + 4, sx, y + h - 4, col, w=2.6)
    if glow:
        c.glow(x + w / 2, y + h / 2, max(w, h) * 0.7, col, 0.25)


def rivets(c, pts, r=2.2, col=None):
    for x, y in pts:
        c.circle(x, y, r, col or D["brass"], sw=1.2, hl=False, sh=False)


def crack(c, pts, col=None, w=2.4, glow=False):
    """glowing ember crack (polyline) with a dark rim"""
    col = col or D["ember"]
    c.pline(pts, D["obs_d"], w + 2.4)
    c.pline(pts, col, w)
    if glow:
        mx = sum(p[0] for p in pts) / len(pts)
        my = sum(p[1] for p in pts) / len(pts)
        c.glow(mx, my, 22, col, 0.22)


def octagon(cx, cy, r, k=0.41):
    """regular-ish octagon points around (cx, cy), r = half width, k = corner cut fraction"""
    a = r
    b = r * (1 - k)
    return [(cx - b, cy - a), (cx + b, cy - a), (cx + a, cy - b), (cx + a, cy + b), (cx + b, cy + a), (cx - b, cy + a), (cx - a, cy + b), (cx - a, cy - b)]


def plinth(c, cx, cy, r, top, apron=12, sw=3.5, k=0.41, m=None):
    """octagonal block in 3/4 view: front faces below the top"""
    pts = octagon(cx, cy, r, k)
    front = dark(top, .3)
    for off in range(apron, 0, -3):
        c.poly([(x, y + off) for x, y in pts], front, sw=sw if off == apron else 0, m=m)
    c.poly(pts, top, sw=sw, m=m)
    # light line top-left
    b = r * (1 - k)
    c.pline([(cx - r + 4, cy + b - 2), (cx - r + 4, cy - b), (cx - b, cy - r + 4), (cx + b - 2, cy - r + 4)], light(top, .22), 2)
