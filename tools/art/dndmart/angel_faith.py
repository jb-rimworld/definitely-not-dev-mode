"""Angel's Faith (Ideology, 2.1): Heresy Pulpit Mk. I-III, Schism Stone Mk. I-III.
1x1, Graphic_Single, textures under Common/Textures/Things/DNDM/Angel/Faith/."""
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, TIER, OUT, light, dark, aplate, halo, wings, orb, marble, pedestal, seam, star
from .reg import reg

BASE = "Things/DNDM/Angel/Faith/"
R = {1: "MkI", 2: "MkII", 3: "MkIII"}


def pulpit(tier):
    """a marble pulpit with a lilac drape, an open book on the lectern and a sky-blue question mark rising from it"""
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        # body: a tapering marble box, front drape with gold fringe
        c.poly([(cx - 34, W * 0.50), (cx + 34, W * 0.50), (cx + 26, W * 0.86), (cx - 26, W * 0.86)], A["mar"], sw=3.2)
        c.line(cx - 12, W * 0.56, cx - 6, W * 0.82, A["vein"], w=1.3)
        c.poly([(cx - 16, W * 0.50), (cx + 16, W * 0.50), (cx + 12, W * 0.76), (cx, W * 0.80), (cx - 12, W * 0.76)], A["lilac"], sw=2.4)
        c.line(cx - 12, W * 0.76, cx, W * 0.80, A["gold"], w=2.2)
        c.line(cx, W * 0.80, cx + 12, W * 0.76, A["gold"], w=2.2)
        star(c, cx, W * 0.62, 5, A["gold_l"], sw=1.2)
        # slanted lectern top with an open book
        c.poly([(cx - 38, W * 0.50), (cx + 38, W * 0.50), (cx + 30, W * 0.40), (cx - 30, W * 0.40)], A["mar_l"], sw=3)
        c.poly([(cx, W * 0.42), (cx - 22, W * 0.39), (cx - 22, W * 0.48), (cx, W * 0.49)], A["feather"], sw=2)
        c.poly([(cx, W * 0.42), (cx + 22, W * 0.39), (cx + 22, W * 0.48), (cx, W * 0.49)], A["feather"], sw=2)
        for k in range(2):
            c.line(cx - 18, W * 0.42 + k * 4, cx - 4, W * 0.435 + k * 4, A["vein"], w=1.1)
            c.line(cx + 4, W * 0.435 + k * 4, cx + 18, W * 0.42 + k * 4, A["vein"], w=1.1)
        # the doubt: a question mark of light (bigger and brighter per tier)
        s = 0.8 + tier * 0.12
        qx, qy = cx, W * 0.22
        c.glow(qx, qy, 18 * s, A["sky"], 0.35 + tier * 0.08)
        d = "M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f L%.1f %.1f" % (
            qx - 8 * s, qy - 6 * s, qx - 6 * s, qy - 16 * s, qx + 2 * s, qy - 15 * s, qx + 11 * s, qy - 12 * s, qx + 1 * s, qy + 1 * s, qx + 1 * s, qy + 6 * s)
        c.raw('<path d="%s" fill="none" stroke="%s" stroke-width="%.1f" stroke-linecap="round"/>' % (d, OUT, 7.2 * s))
        c.raw('<path d="%s" fill="none" stroke="%s" stroke-width="%.1f" stroke-linecap="round"/>' % (d, A["sky_l"], 4 * s))
        c.circle(qx + 1 * s, qy + 13 * s, 3 * s, A["sky_l"], sw=1.6, hl=False, sh=False)
        if tier >= 2:
            wings(c, cx, W * 0.46, 20, 30, tier)
        aplate(c, cx, W - 10, tier, h=13)
        return c
    return fn


def schism(tier):
    """a marble standing stone split down the middle by a glowing seam; the halves drift apart per tier, the halo is broken"""
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        gap = 2 + tier * 3
        c.glow(cx, W * 0.50, 30 + tier * 6, A["sky"], 0.25 + tier * 0.08)
        # left half
        c.poly([(cx - gap, W * 0.20), (cx - 22 - gap, W * 0.26), (cx - 30 - gap, W * 0.55), (cx - 26 - gap, W * 0.84),
                (cx - gap, W * 0.84), (cx - 5 - gap, W * 0.66), (cx + 3 - gap, W * 0.50), (cx - 4 - gap, W * 0.34)], A["mar"], sw=3.2)
        # right half
        c.poly([(cx + gap, W * 0.20), (cx + 4 + gap, W * 0.34), (cx + 3 + gap, W * 0.50),
                (cx + 5 + gap, W * 0.66), (cx + gap, W * 0.84), (cx + 28 + gap, W * 0.84), (cx + 31 + gap, W * 0.52), (cx + 22 + gap, W * 0.24)], A["mar_l"], sw=3.2)
        for x0, sgn in ((cx - 18 - gap, -1), (cx + 16 + gap, 1)):
            c.pline([(x0, W * 0.34), (x0 + sgn * 4, W * 0.50), (x0 - sgn * 2, W * 0.70)], A["vein"], 1.3)
        # the seam of light in the crack
        seam(c, [(cx, W * 0.18), (cx - 3, W * 0.34), (cx + 2, W * 0.50), (cx - 2, W * 0.66), (cx, W * 0.86)], A["sky"], w=1.6 + tier * 0.6)
        # broken halo: two arcs that no longer meet
        y = W * 0.11
        for sgn in (-1, 1):
            x = cx + sgn * (9 + gap)
            c.raw('<path d="M%.1f %.1f A16 5 0 0 %d %.1f %.1f" fill="none" stroke="%s" stroke-width="5.2"/>' % (x, y, 1 if sgn > 0 else 0, x + sgn * 18, y + 4, OUT))
            c.raw('<path d="M%.1f %.1f A16 5 0 0 %d %.1f %.1f" fill="none" stroke="%s" stroke-width="2.6"/>' % (x, y, 1 if sgn > 0 else 0, x + sgn * 18, y + 4, A["gold"]))
        # rubble
        c.circle(cx - 36, W * 0.86, 4, A["mar_d"], sw=2, hl=False)
        c.circle(cx + 38, W * 0.84, 3, A["mar_d"], sw=2, hl=False)
        aplate(c, cx, W - 10, tier, h=13)
        return c
    return fn


for t in (1, 2, 3):
    reg(BASE + "HeresyPulpit_" + R[t], pulpit(t))
    reg(BASE + "SchismStone_" + R[t], schism(t))
