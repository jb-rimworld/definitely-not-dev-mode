"""Angel's Crown (Royalty, 2.1): Etiquette Board Mk. I-III, Psychic Static Mk. I-III.
1x1, Graphic_Single, textures under Common/Textures/Things/DNDM/Angel/Crown/."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, TIER, OUT, light, dark, aplate, halo, wings, orb, marble, pedestal, seam, star
from .reg import reg

BASE = "Things/DNDM/Angel/Crown/"
R = {1: "MkI", 2: "MkII", 3: "MkIII"}


def crown(c, x, y, s, col=None):
    col = col or A["gold"]
    w, h = 26 * s, 15 * s
    c.poly([(x - w / 2, y + h / 2), (x - w / 2, y - h / 2), (x - w / 4, y), (x, y - h / 2 - 4 * s), (x + w / 4, y), (x + w / 2, y - h / 2), (x + w / 2, y + h / 2)], col, sw=2.2)
    for dx in (-w / 2, 0, w / 2):
        c.dot(x + dx, y - h / 2 - (4 * s if dx == 0 else 0) - 1, 2.4 * s, A["sky_l"])


def etiquette(tier):
    """an easel with a gilt-framed marble board of rules (one more rule per tier), a crown on top"""
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        # easel legs
        c.line(cx - 30, W * 0.86, cx - 18, W * 0.30, OUT, w=7)
        c.line(cx - 30, W * 0.86, cx - 18, W * 0.30, A["gold_d"], w=4)
        c.line(cx + 30, W * 0.86, cx + 18, W * 0.30, OUT, w=7)
        c.line(cx + 30, W * 0.86, cx + 18, W * 0.30, A["gold_d"], w=4)
        c.line(cx, W * 0.90, cx, W * 0.40, OUT, w=6)
        c.line(cx, W * 0.90, cx, W * 0.40, A["gold_d"], w=3)
        # board: gold frame, marble face
        c.rect(cx - 36, W * 0.25, 72, W * 0.46, A["gold"], r=5, sw=3)
        c.rect(cx - 31, W * 0.25 + 5, 62, W * 0.46 - 10, A["mar_l"], r=3, sw=2, hl=False)
        # rules: numbered lines with a strict red tick each; more rules on higher tiers
        n = 3 + tier
        top = W * 0.25 + 9
        step = (W * 0.46 - 18) / n
        for k in range(n):
            y = top + k * step + step * 0.45
            c.dot(cx - 23, y, 2.4, A["lilac_d"])
            c.line(cx - 17, y, cx + 24 - (k % 3) * 6, y, A["vein"], w=1.8)
        # a raised standard: an upward arrow on the right edge
        c.line(cx + 26, W * 0.64, cx + 26, W * 0.35, A["sky_d"], w=2.4)
        c.poly([(cx + 21, W * 0.37), (cx + 26, W * 0.31), (cx + 31, W * 0.37)], A["sky"], sw=1.6, hl=False)
        crown(c, cx, W * 0.20, 1.1)
        halo(c, cx, W * 0.10, 16, tier)
        aplate(c, cx, W - 10, tier, h=13)
        return c
    return fn


def static(tier):
    """a slim marble pylon with an orb that throws sky-blue static zigzags (more arcs per tier), little wings at its base"""
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        pedestal(c, cx, W * 0.80, W * 0.15, apron=7)
        wings(c, cx, W * 0.66, 24, 9, tier)
        # pylon: tapered marble shaft with gold rings
        c.poly([(cx - 10, W * 0.72), (cx - 6, W * 0.30), (cx + 6, W * 0.30), (cx + 10, W * 0.72)], A["mar"], sw=3)
        c.line(cx - 2, W * 0.34, cx + 1, W * 0.68, A["vein"], w=1.3)
        for y in (W * 0.42, W * 0.56):
            c.rect(cx - 10, y - 3, 20, 6, A["gold"], r=2, sw=2, hl=False)
        # the orb and its static
        orb(c, cx, W * 0.24, 11)
        rng = [(-1, -0.6), (1, -0.5), (-1, 0.15), (1, 0.25), (0, -1)]
        for i in range(1 + tier):
            sx, sy = rng[i]
            if sx == 0:
                pts = [(cx, W * 0.24 - 12), (cx - 5, W * 0.24 - 20), (cx + 4, W * 0.24 - 27), (cx - 3, W * 0.24 - 35)]
            else:
                x0, y0 = cx + sx * 12, W * 0.24 + sy * 10
                pts = [(x0, y0), (x0 + sx * 9, y0 - 6), (x0 + sx * 14, y0 + 3), (x0 + sx * 24, y0 - 4), (x0 + sx * 30, y0 + 4)]
            seam(c, pts, A["sky"], w=2.0)
        if tier >= 2:
            c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="1.6" stroke-dasharray="4 5" stroke-opacity="0.8"/>' % (cx, W * 0.24, 20 + tier * 3, A["sky_l"]))
        aplate(c, cx, W - 10, tier, h=13)
        return c
    return fn


for t in (1, 2, 3):
    reg(BASE + "EtiquetteBoard_" + R[t], etiquette(t))
    reg(BASE + "PsychicStatic_" + R[t], static(t))
