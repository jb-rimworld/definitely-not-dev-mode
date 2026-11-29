"""Area AngelGenes (Biotech, Angel's side): Mutation Chamber (2x2), Smog Stack, Bandwidth Leech, Mk. I-III each.
Textures: Common/Textures/Things/DNDM/Angel/Genes/<Family>_Mk<I|II|III>.png (Graphic_Single, not rotatable)."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, OUT, light, dark, mix, pedestal, halo, wings, orb, aplate, seam, stars, marble
from .reg import reg

ROMAN = {1: "MkI", 2: "MkII", 3: "MkIII"}
P = "Things/DNDM/Angel/Genes/"


def strands(c, x, y0, y1, amp, turns, a, b, w=3.0):
    """a double helix standing upright from y0 (top) to y1"""
    s1, s2 = [], []
    n = 30
    for i in range(n + 1):
        t = i / n
        yy = y0 + (y1 - y0) * t
        ph = t * turns * 2 * math.pi
        s1.append((x + amp * math.sin(ph), yy))
        s2.append((x - amp * math.sin(ph), yy))
    for i in range(2, n, 3):
        c.line(s1[i][0], s1[i][1], s2[i][0], s2[i][1], A["vein"], w=w * 0.55)
    for s, col in ((s1, a), (s2, b)):
        c.pline(s, OUT, w + 2.2)
        c.pline(s, col, w)


# ================================================================ Mutation Chamber (2x2)
def mutation(tier):
    def fn(view, cells, masked):
        c = Canvas(2, 2)
        W = c.W
        cx = W / 2
        wings(c, cx, 100, 52 + tier * 4, 46, tier)
        pedestal(c, cx, 176, 92, A["mar"], apron=18)
        # inner ring of the floor
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="66" ry="30" fill="%s" stroke="%s" stroke-width="3"/>' % (cx, 170, A["mar_d"], OUT))
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="56" ry="24" fill="none" stroke="%s" stroke-width="2.2"/>' % (cx, 170, A["sky_d"]))
        # glass capsule
        gx, gy, gw, gh = cx - 42, 54, 84, 120
        c.glow(cx, 116, 70, A["sky"], 0.3)
        c.rect(gx, gy, gw, gh, mix(A["sky_l"], A["mar_l"], .5), r=40, sw=3.4, hl=False, sh=False)
        c.raw('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="34" fill="%s" fill-opacity="0.35"/>' % (gx + 6, gy + 6, gw - 12, gh - 12, A["sky"]))
        strands(c, cx, gy + 16, gy + gh - 16, 20, 1.5 + tier * 0.5, A["lilac_d"], A["rose_d"], w=3.2)
        # the "improvement": a few wrong rungs glowing rose
        for i in range(tier):
            yy = gy + 30 + i * 26
            c.dot(cx + (10 if i % 2 else -10), yy, 4.2, A["rose"])
        c.line(gx + 16, gy + 14, gx + 16, gy + gh - 22, "#ffffff", w=2.2, extra='stroke-opacity="0.7"')
        # gold caps top and bottom
        c.rect(cx - 50, gy - 10, 100, 18, A["gold"], r=7, sw=3)
        c.rect(cx - 50, gy + gh - 8, 100, 18, A["gold"], r=7, sw=3)
        halo(c, cx, 30, 30, tier)
        aplate(c, cx, 222, tier)
        return c
    return fn


# ================================================================ Smog Stack (1x1)
def smog(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        pedestal(c, cx, 100, 38, A["mar"], apron=10, sw=3)
        # chimney: marble with gold rings, slightly tapering
        top, bot = 44, 100
        c.poly([(cx - 15, bot), (cx - 11, top), (cx + 11, top), (cx + 15, bot)], A["mar_l"], sw=3)
        c.line(cx - 5, top + 6, cx - 7, bot - 6, A["vein"], w=1.3)
        for yy in ((60,), (58, 78), (56, 70, 84))[tier - 1]:
            c.rect(cx - 15 + (yy - top) * 0.07, yy - 3, 30 - (yy - top) * 0.14, 7, A["gold"], r=2.5, sw=2.2, hl=False, sh=False)
        c.rect(cx - 14, top - 6, 28, 10, A["gold_d"], r=3, sw=2.6, hl=False)
        halo(c, cx, top + 1, 17, tier, sw=1.8)
        # smog: grey-green puffs rising, more with the tier
        puffs = [(cx + 2, 30, 10), (cx + 14, 20, 8), (cx - 10, 19, 8), (cx + 24, 11, 7), (cx - 20, 10, 6)][: 2 + tier]
        c.glow(cx + 4, 22, 34, A["verd"], 0.35)
        for px, py, r in puffs:
            c.circle(px, py, r, mix(A["storm"], A["verd"], .45), sw=2.2, hl=False, sh=False)
            c.dot(px - r * 0.3, py - r * 0.3, r * 0.35, light(A["verd"], .3))
        aplate(c, cx, 118, tier, h=12)
        return c
    return fn


# ================================================================ Bandwidth Leech (1x1)
def leech(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        wings(c, cx, 66, 30, 22, tier)
        pedestal(c, cx, 94, 40, A["mar"], apron=10, sw=3)
        # the antenna the bandwidth gets drunk from
        c.line(cx, 86, cx, 34, OUT, w=6)
        c.line(cx, 86, cx, 34, A["gold_d"], w=3)
        for r in (14, 22, 30)[:tier]:
            c.raw('<path d="M%.1f %.1f A%d %d 0 0 1 %.1f %.1f" fill="none" stroke="%s" stroke-width="2.4" stroke-opacity="0.8"/>' % (cx - r, 34, r, r, cx + r, 34, A["sky"]))
        orb(c, cx, 34, 8)
        # the leech: a lilac, segmented, very pleased worm wrapped round the post, mouth on the orb
        pts = [(cx - 20, 82), (cx + 18, 74), (cx - 16, 62), (cx + 14, 52), (cx + 4, 40)]
        c.pline(pts, OUT, 15)
        c.pline(pts, A["lilac"], 11)
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            mx, my = (x0 + x1) / 2, (y0 + y1) / 2
            c.line(mx - 3, my - 4, mx + 3, my + 4, A["lilac_d"], w=1.6)
        c.circle(cx + 4, 40, 6, A["rose"], sw=2.2, hl=False, sh=False)
        c.dot(cx + 4, 40, 2.2, OUT)
        halo(c, cx, 12, 16, tier, sw=2.0)
        aplate(c, cx, 116, tier, h=12)
        return c
    return fn


for t in (1, 2, 3):
    reg(P + "Mutation_" + ROMAN[t], mutation(t), cells=(2, 2))
    reg(P + "Smog_" + ROMAN[t], smog(t), cells=(1, 1))
    reg(P + "Leech_" + ROMAN[t], leech(t), cells=(1, 1))
