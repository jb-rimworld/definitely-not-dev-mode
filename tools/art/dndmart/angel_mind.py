"""Angel's mind (2.1): six marble pedestals, each with the holy gadget that makes colonists' heads worse. Mk. I / II / III = 1 / 2 / 3 gold stars,
Mk. III adds a second halo. Textures: Things/DNDM/Angel/Mind/<Family>_Mk<I|II|III> (1.5 x 1.5 cells, drawn on a 1x1 building)."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, TIER, OUT, light, dark, pedestal, aplate, halo, wings, orb, seam, star
from .kit import TIER_NAME
from .reg import reg


def base(tier):
    c = Canvas(1.5, 1.5)
    W = c.W
    cx = W / 2
    pedestal(c, cx, W * 0.66, W * 0.26, apron=14)
    aplate(c, cx, W * 0.66 + W * 0.26 + 7, tier)
    return c, cx, W


def sermon(tier):
    def fn(view, cells, masked):
        c, cx, W = base(tier)
        y = W * 0.4
        c.glow(cx, y, W * 0.4, A["rose"], 0.35)
        # lectern post + golden horn pointing at the viewer's left, sound arcs
        c.rect(cx - 6, y + 4, 12, W * 0.2, A["gold_d"], r=4, sw=2.6)
        c.poly([(cx + 4, y - 4), (cx - 40, y - 24), (cx - 40, y + 14)], A["gold"], sw=3)
        c.poly([(cx + 4, y - 8), (cx + 24, y - 12), (cx + 24, y + 4), (cx + 4, y + 2)], A["gold_d"], sw=2.6)
        for i, r in enumerate((14, 24, 34)):
            if i < tier + 0:
                c.raw('<path d="M%.1f %.1f A%.1f %.1f 0 0 0 %.1f %.1f" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % (
                    cx - 46 - i * 8, y - 12 - r * 0.5, r, r, cx - 46 - i * 8, y - 12 + r * 0.5 + 0, A["rose_d"]))
        halo(c, cx, y - 38, 20, tier)
        return c
    return fn


def dimwit(tier):
    def fn(view, cells, masked):
        c, cx, W = base(tier)
        y = W * 0.42
        c.glow(cx, y, W * 0.36, A["lilac"], 0.35)
        # a lilac fool's cap with a bobble, on a marble bust block
        c.rect(cx - 22, y + 6, 44, 24, A["mar_l"], r=6, sw=3)
        c.poly([(cx - 26, y + 8), (cx + 26, y + 8), (cx + 4, y - 44)], A["lilac"], sw=3)
        c.circle(cx + 6, y - 46, 6, A["gold"], sw=2.2, hl=False)
        for dx, dy in ((-8, -2), (8, -14), (0, -26)):
            star(c, cx + dx, y + dy, 4.2, A["gold_l"], sw=1.2)
        c.dot(cx - 8, y + 18, 2.6, OUT)
        c.dot(cx + 8, y + 18, 2.6, OUT)
        c.line(cx - 6, y + 25, cx + 6, y + 25, OUT, w=2.2)
        halo(c, cx, y - 56, 16, tier)
        return c
    return fn


def insomnia(tier):
    def fn(view, cells, masked):
        c, cx, W = base(tier)
        y = W * 0.4
        c.glow(cx, y - 6, W * 0.38, A["sky"], 0.4)
        # chime frame with a hanging bell and a crescent moon
        c.line(cx - 34, y - 36, cx + 34, y - 36, A["gold_d"], w=5)
        c.line(cx - 30, y - 36, cx - 30, y + 22, A["gold_d"], w=4)
        c.line(cx + 30, y - 36, cx + 30, y + 22, A["gold_d"], w=4)
        c.line(cx, y - 36, cx, y - 14, A["gold_d"], w=2)
        c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f L%.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (cx - 16, y + 12, cx - 16, y - 16, cx, y - 16, cx, y - 16, cx + 16, y - 16, cx + 16, y + 12), A["gold"], sw=3)
        c.rect(cx - 20, y + 8, 40, 7, A["gold_d"], r=3, sw=2.4, hl=False)
        c.circle(cx, y + 20, 4.5, A["gold_l"], sw=1.8, hl=False)
        c.path("M%.1f %.1f A18 18 0 1 0 %.1f %.1f A14 14 0 1 1 %.1f %.1f Z" % (cx + 44, y - 50, cx + 44, y - 14, cx + 44, y - 50), A["sky_l"], sw=2.4)
        halo(c, cx - 34, y - 52, 14, tier)
        return c
    return fn


def glutton(tier):
    def fn(view, cells, masked):
        c, cx, W = base(tier)
        y = W * 0.44
        c.glow(cx, y - 8, W * 0.36, A["gold_l"], 0.35)
        # silver cloche on a plate, small bell on top, fork and spoon
        c.path("M%.1f %.1f A44 44 0 0 1 %.1f %.1f Z" % (cx - 44, y + 12, cx + 44, y + 12), "#d8dde6", sw=3)
        c.rect(cx - 52, y + 10, 104, 9, A["mar_l"], r=4, sw=2.6)
        c.circle(cx, y - 40, 7, A["gold"], sw=2.2, hl=False)
        c.pline([(cx - 20, y - 6), (cx - 10, y - 24)], "#f4f6fa", 3)
        for sx, col in ((-1, A["gold_d"]), (1, A["gold_d"])):
            c.line(cx + sx * 58, y - 8, cx + sx * 58, y + 14, col, w=3)
        c.line(cx - 62, y - 8, cx - 54, y - 8, A["gold_d"], w=2)
        halo(c, cx, y - 60, 16, tier)
        return c
    return fn


def breaking(tier):
    def fn(view, cells, masked):
        c, cx, W = base(tier)
        y = W * 0.42
        c.glow(cx, y, W * 0.38, A["sky"], 0.3)
        # marble arch shrine with a heart that is cracked and glows through the crack
        c.rect(cx - 40, y - 28, 80, 62, A["mar"], r=24, sw=3.4)
        c.rect(cx - 26, y - 14, 52, 46, A["mar_d"], r=18, sw=2.4, hl=False)
        c.path("M%.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f Z" % (
            cx, y + 22, cx - 30, y + 2, cx - 16, y - 18, cx, y - 6, cx + 16, y - 18, cx + 30, y + 2, cx, y + 22), A["rose"], sw=2.6)
        seam(c, [(cx - 2, y - 7), (cx + 5, y + 2), (cx - 4, y + 9), (cx + 3, y + 19)], A["sky"], 2.2)
        halo(c, cx, y - 42, 20, tier)
        return c
    return fn


def gossip(tier):
    def fn(view, cells, masked):
        c, cx, W = base(tier)
        y = W * 0.44
        # marble bench with two speech bubbles
        c.rect(cx - 46, y + 4, 92, 14, A["mar_l"], r=5, sw=3)
        for dx in (-38, 38):
            c.rect(cx + dx - 5, y + 16, 10, 16, A["mar_d"], r=3, sw=2.4, hl=False)
        c.rect(cx - 46, y - 18, 92, 10, A["mar"], r=5, sw=3)
        for dx, col, k in ((-26, A["lilac"], 1), (24, A["rose"], -1)):
            c.rect(cx + dx - 22, y - 62 + (6 if k < 0 else 0), 44, 28, col, r=10, sw=2.8)
            c.poly([(cx + dx - 6 * k, y - 34 + (6 if k < 0 else 0)), (cx + dx + 8 * k, y - 34 + (6 if k < 0 else 0)), (cx + dx - 2 * k, y - 24 + (6 if k < 0 else 0))], col, sw=2.4)
            for i in range(3):
                c.dot(cx + dx - 10 + i * 10, y - 48 + (6 if k < 0 else 0), 2.6, OUT)
        halo(c, cx, y - 72, 18, tier)
        return c
    return fn


for fam, f in (("Sermon", sermon), ("Dimwit", dimwit), ("Insomnia", insomnia), ("Glutton", glutton), ("BreakingPoint", breaking), ("Gossip", gossip)):
    for t in (1, 2, 3):
        reg("Things/DNDM/Angel/Mind/%s_%s" % (fam, TIER_NAME[t]), f(t), cells=(1.5, 1.5))
