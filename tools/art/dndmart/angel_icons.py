"""2.1 area icons for the settings window: one medallion per new area (Angel's areas, Devil's Fortune, World rules).
Paths: Things/DNDM/Angel/<Area>/AreaIcon, Things/DNDM/Fortune/AreaIcon, Things/DNDM/WorldRules/AreaIcon."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, D, TIER, OUT, light, dark, emblem, halo, star, orb, wings
from .kit import sigil, horns, flame, glowdot
from .reg import reg


def g_trumpet(c, x, y, s):
    c.poly([(x - s * 0.9, y - 3), (x + s * 0.2, y - 5), (x + s * 0.85, y - s * 0.55), (x + s * 0.85, y + s * 0.55), (x + s * 0.2, y + 5), (x - s * 0.9, y + 3)], A["gold"], sw=2.2)
    c.circle(x - s * 0.9, y, 4, A["gold_d"], sw=1.6, hl=False)


def g_storm(c, x, y, s):
    for dx, dy, r in ((-8, -2, 9), (4, -6, 11), (12, 1, 8), (-2, 3, 9)):
        c.circle(x + dx, y + dy - 4, r, A["storm"], sw=2, hl=False)
    c.poly([(x + 2, y + 2), (x - 6, y + 14), (x, y + 13), (x - 4, y + 22), (x + 8, y + 9), (x + 2, y + 10), (x + 6, y + 2)], A["gold_l"], sw=1.8, hl=False)


def g_tear(c, x, y, s):
    c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f A%.1f %.1f 0 1 1 %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (
        x, y - s * 0.85, x + s * 0.55, y, x + s * 0.5, y + s * 0.25, s * 0.5, s * 0.5, x - s * 0.5, y + s * 0.25, x - s * 0.55, y, x, y - s * 0.85),
        A["sky"], sw=2.2)
    c.dot(x - s * 0.18, y + s * 0.1, s * 0.12, A["sky_l"])


def g_bone(c, x, y, s):
    c.raw('<g transform="rotate(-35 %.1f %.1f)">' % (x, y))
    c.rect(x - s * 0.7, y - 4, s * 1.4, 8, A["feather"], r=4, sw=2)
    for ex in (-s * 0.75, s * 0.75):
        c.circle(x + ex, y - 5, 5.5, A["feather"], sw=2, hl=False)
        c.circle(x + ex, y + 5, 5.5, A["feather"], sw=2, hl=False)
    c.raw('</g>')
    c.pline([(x - 3, y - 9), (x + 1, y - 2), (x - 2, y + 3), (x + 3, y + 9)], dark(A["rose_d"], .2), 2)


def g_house(c, x, y, s):
    c.poly([(x - s * 0.75, y), (x, y - s * 0.75), (x + s * 0.75, y)], A["rose"], sw=2.2)
    c.rect(x - s * 0.55, y, s * 1.1, s * 0.7, A["mar_l"], r=2, sw=2.2)
    c.rect(x - 4, y + s * 0.25, 8, s * 0.45, A["gold_d"], r=1.5, sw=1.6, hl=False)


def g_gear(c, x, y, s):
    for i in range(8):
        a = i * math.pi / 4
        c.rect(x + math.cos(a) * s * 0.72 - 4, y + math.sin(a) * s * 0.72 - 4, 8, 8, A["verd_d"], r=1.5, sw=1.6, hl=False, sh=False)
    c.circle(x, y, s * 0.62, A["verd"], sw=2.2)
    c.circle(x, y, s * 0.24, A["mar"], sw=1.8, hl=False)


def g_crown(c, x, y, s):
    c.poly([(x - s * 0.8, y + s * 0.4), (x - s * 0.8, y - s * 0.35), (x - s * 0.4, y), (x, y - s * 0.6), (x + s * 0.4, y), (x + s * 0.8, y - s * 0.35), (x + s * 0.8, y + s * 0.4)], A["gold"], sw=2.2)
    for px in (-s * 0.8, 0, s * 0.8):
        c.circle(x + px, y - s * (0.6 if px == 0 else 0.35) - 3, 3, A["sky_l"], sw=1.4, hl=False, sh=False)


def g_book(c, x, y, s):
    c.poly([(x, y - s * 0.4), (x - s * 0.8, y - s * 0.55), (x - s * 0.8, y + s * 0.45), (x, y + s * 0.6)], A["mar_l"], sw=2)
    c.poly([(x, y - s * 0.4), (x + s * 0.8, y - s * 0.55), (x + s * 0.8, y + s * 0.45), (x, y + s * 0.6)], A["mar_l"], sw=2)
    for f in (-0.15, 0.1, 0.35):
        c.line(x - s * 0.65, y + s * f - 4, x - s * 0.12, y + s * f, A["vein"], w=1.3)
        c.line(x + s * 0.12, y + s * f, x + s * 0.65, y + s * f - 4, A["vein"], w=1.3)


def g_helix(c, x, y, s):
    pa, pb = [], []
    for i in range(13):
        t = i / 12.0
        yy = y - s * 0.8 + t * s * 1.6
        pa.append((x + math.sin(t * math.pi * 2) * s * 0.45, yy))
        pb.append((x - math.sin(t * math.pi * 2) * s * 0.45, yy))
    for i in range(1, 12, 2):
        c.line(pa[i][0], pa[i][1], pb[i][0], pb[i][1], A["vein"], w=1.6)
    c.pline(pa, A["lilac_d"], 3)
    c.pline(pb, A["sky_d"], 3)


def g_eye(c, x, y, s):
    c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (x - s * 0.85, y, x, y - s * 0.8, x + s * 0.85, y, x, y + s * 0.8, x - s * 0.85, y), A["mar_l"], sw=2.2)
    c.circle(x, y, s * 0.32, A["lilac_d"], sw=1.8, hl=False)
    c.circle(x, y, s * 0.13, OUT, sw=0, hl=False, sh=False)


def g_orbit(c, x, y, s):
    c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="3" transform="rotate(-25 %.1f %.1f)"/>' % (x, y, s * 0.85, s * 0.35, A["storm_d"], x, y))
    c.circle(x, y, s * 0.35, A["storm"], sw=2)
    c.circle(x + s * 0.7, y - s * 0.32, 4, A["gold_l"], sw=1.4, hl=False)


def g_drop(c, x, y, s):
    g_tear(c, x, y, s)


def g_wave(c, x, y, s):
    for i, r in enumerate((0.35, 0.6, 0.85)):
        c.raw('<path d="M%.1f %.1f A%.1f %.1f 0 0 1 %.1f %.1f" fill="none" stroke="%s" stroke-width="3"/>' % (
            x - s * r, y + 4, s * r, s * r, x + s * r, y + 4, A["lilac_d"] if i % 2 else A["sky_d"]))
    c.circle(x, y + 4, 4, A["sky_l"], sw=1.4, hl=False)


def g_bullet(c, x, y, s):
    c.rect(x - 6, y - s * 0.2, 12, s * 0.9, A["gold"], r=2, sw=2)
    c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (x - 6, y - s * 0.2, x, y - s * 1.0, x + 6, y - s * 0.2), A["gold_d"], sw=2)


def g_scales(c, x, y, s):
    c.line(x, y - s * 0.7, x, y + s * 0.6, A["gold_d"], w=3)
    c.line(x - s * 0.75, y - s * 0.45, x + s * 0.75, y - s * 0.55, A["gold_d"], w=3)
    for px, py in ((-s * 0.75, -s * 0.45), (s * 0.75, -s * 0.55)):
        c.line(x + px, y + py, x + px - 7, y + py + 14, A["gold_d"], w=1.4)
        c.line(x + px, y + py, x + px + 7, y + py + 14, A["gold_d"], w=1.4)
        c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (x + px - 9, y + py + 14, x + px, y + py + 22, x + px + 9, y + py + 14), A["gold"], sw=1.8)
    c.rect(x - s * 0.35, y + s * 0.55, s * 0.7, 6, A["gold_d"], r=2, sw=1.8, hl=False)


def angel_icon(glyph):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        emblem(c, glyph)
        return c
    return fn


for area, glyph in (("Threats", g_trumpet), ("Sky", g_storm), ("Mind", g_tear), ("Body", g_bone), ("Home", g_house), ("Decay", g_gear),
                    ("Crown", g_crown), ("Faith", g_book), ("Genes", g_helix), ("Unknown", g_eye), ("Gravship", g_orbit),
                    ("DBH", g_drop), ("VPE", g_wave), ("CE", g_bullet)):
    reg("Things/DNDM/Angel/%s/AreaIcon" % area, angel_icon(glyph), grain=0)


def fortune_icon(view, cells, masked):
    """Devil's Fortune: a coin with the Devil's horns and a four-leaf clover (Devil's colours)"""
    c = Canvas(1, 1)
    c.glow(64, 70, 46, D["ember"], 0.3)
    horns(c, 64, 46, 26, 18, 3)
    c.circle(64, 72, 34, D["brass"], sw=3.2)
    c.circle(64, 72, 27, light(D["brass"], .25), sw=2, hl=False)
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        c.circle(64 + math.cos(ang) * 9, 72 + math.sin(ang) * 9, 8.5, D["jade"], sw=2, hl=False)
    c.line(64, 72, 70, 88, D["jade_d"], w=2.6)
    return c


def rules_icon(view, cells, masked):
    """World rules: golden scales on a split medallion, half Devil (basalt), half Angel (marble)"""
    c = Canvas(1, 1)
    c.circle(64, 66, 40, A["gold"], sw=3.2)
    c.raw('<path d="M64 30 A36 36 0 0 0 64 102 Z" fill="%s"/>' % D["bas"])
    c.raw('<path d="M64 30 A36 36 0 0 1 64 102 Z" fill="%s"/>' % A["mar"])
    g_scales(c, 64, 66, 28)
    return c


reg("Things/DNDM/Fortune/AreaIcon", fortune_icon, grain=0)
reg("Things/DNDM/WorldRules/AreaIcon", rules_icon, grain=0)
