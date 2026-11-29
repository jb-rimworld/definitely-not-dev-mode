"""Angel's body (2.1): Fragility Field, Clumsy Totem, Plague Censer and the Stubbing Stones floor.
Marble, gold and sky-blue glow (angelkit); every tier adds one more star on the plate, and Mk. III gets the second halo ring.
Paths: Things/DNDM/Angel/Body/<Family>_Mk<I|II|III> (floors: the same path, kind terrain)."""
import math
import random
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, OUT, TIER, light, dark, mix, aplate, halo, wings, wing, orb, marble, pedestal, seam, star
from .floors import tile_floor
from .reg import reg

P_ = "Things/DNDM/Angel/Body/"
ROM = ["I", "II", "III"]


# ---------------------------------------------------------------- Fragility Field: a cracked sky crystal floating over a pedestal
def fragility(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        wings(c, 64, 62, 34, 24, tier)
        pedestal(c, 64, 86, 30, apron=12)
        cx, cy = 64, 50
        c.glow(cx, cy, 44, A["sky_l"], 0.45)
        # the crystal: a tall faceted egg, cracked more with every tier
        c.poly([(cx, cy - 30), (cx + 20, cy - 10), (cx + 16, cy + 18), (cx, cy + 28), (cx - 16, cy + 18), (cx - 20, cy - 10)], A["sky_l"], sw=3.2)
        c.poly([(cx, cy - 30), (cx + 20, cy - 10), (cx, cy - 2)], light(A["sky_l"], .3), sw=0, hl=False)
        c.pline([(cx - 20, cy - 10), (cx, cy - 2), (cx + 16, cy + 18)], A["sky_d"], 1.6)
        c.pline([(cx, cy - 2), (cx, cy + 28)], A["sky_d"], 1.6)
        zig = [[(cx - 4, cy - 28), (cx + 3, cy - 14), (cx - 5, cy - 4), (cx + 2, cy + 8)],
               [(cx + 12, cy - 6), (cx + 4, cy + 4), (cx + 10, cy + 14)],
               [(cx - 14, cy + 2), (cx - 5, cy + 10), (cx - 10, cy + 20)]]
        for pts in zig[:tier]:
            c.pline(pts, OUT, 4.2)
            c.pline(pts, A["gold_l"], 2)
        if tier >= 3:   # shards that did not make it
            for sx, sy in ((cx - 30, cy - 6), (cx + 31, cy + 10), (cx + 24, cy - 30)):
                c.poly([(sx, sy - 5), (sx + 5, sy + 4), (sx - 4, sy + 3)], A["sky_l"], sw=1.8, hl=False)
        halo(c, 64, 14, 16 + tier * 2, tier)
        aplate(c, 64, 108, tier)
        return c
    return fn


# ---------------------------------------------------------------- Clumsy Totem: stacked marble blocks, a bit off, a face with crossed eyes
def clumsy(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        n = tier + 1                      # blocks under the head
        bh = 17 if tier == 3 else 19
        y = 116
        lean = [0, -4, 6, -7]
        shift = [0, 3, -4, 5]
        for k in range(n):
            y -= bh
            w = 54 - k * 4
            cx = 64 + shift[k]
            c.raw('<g transform="rotate(%s %.1f %.1f)">' % (lean[k], cx, y + bh / 2))
            marble(c, cx - w / 2, y, w, bh, r=5, sw=3, veins=1, seed=k + tier)
            if k == 0:
                aplate(c, cx, y + bh / 2 + 3, tier, h=12)
            else:   # a gold band on every block
                c.rect(cx - w / 2 + 4, y + bh - 7, w - 8, 4, A["gold"], r=1.5, sw=1.2, hl=False, sh=False)
            c.raw('</g>')
        # head: a block with a face; eyes crossed, tongue out
        hy = y - 30
        hx = 64 + shift[min(n, 3)] if n <= 3 else 64
        c.raw('<g transform="rotate(%s %.1f %.1f)">' % (9 if tier > 1 else 5, hx, hy + 15))
        wing(c, hx - 24, hy + 18, 22, -1)
        wing(c, hx + 24, hy + 18, 22, +1)
        marble(c, hx - 25, hy, 50, 32, r=7, sw=3.2, veins=1, seed=7)
        for ex in (-11, 11):
            c.circle(hx + ex, hy + 12, 7, A["mar_l"], sw=2, hl=False, sh=False)
            c.line(hx + ex - 3, hy + 9, hx + ex + 3, hy + 15, OUT, w=2)
            c.line(hx + ex + 3, hy + 9, hx + ex - 3, hy + 15, OUT, w=2)
        c.path("M%.1f %.1f q8 5 16 0 v6 q-8 6 -16 0 z" % (hx - 8, hy + 22), A["rose"], sw=2)
        c.raw('</g>')
        halo(c, hx + 3, hy - 10, 15, tier)
        return c
    return fn


# ---------------------------------------------------------------- Plague Censer: a hanging gold censer with sickly smoke
def plague(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        # stand: marble base and an arm with the chain
        pedestal(c, 64, 98, 24, apron=10)
        c.rect(58, 36, 12, 62, A["mar"], r=4, sw=3)
        c.rect(58, 34, 44, 9, A["mar"], r=4, sw=3)
        c.line(96, 42, 96, 56, A["gold_d"], w=3.2)
        c.line(96, 56, 90, 56, A["gold_d"], w=3.2)
        # the censer (hangs from the chain): a gold sphere with holes and a lid
        cx, cy = 90, 72
        c.circle(cx, cy, 15, A["gold"], sw=3)
        c.rect(cx - 9, cy - 22, 18, 9, A["gold_d"], r=3, sw=2.4)
        for dx, dy in ((-6, -4), (5, -6), (-3, 5), (7, 4), (-9, 5)):
            c.dot(cx + dx, cy + dy, 2.1, OUT)
        # smoke rises from the lid and drifts left: more puffs, darker, with every tier
        n = 3 + tier * 2
        for k in range(n):
            t = k / float(n)
            sx = 90 - t * 34 + math.sin(k * 1.7) * 5
            sy = 46 - t * 34
            r = 5 + t * 6
            c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" fill-opacity="%.2f" stroke="%s" stroke-width="1.8" stroke-opacity="0.85"/>' % (
                sx, sy, r, A["verd"] if tier < 3 else "#8fae58", 0.9 - t * 0.35, A["verd_d"]))
        halo(c, 64, 15, 13 + tier * 2, tier)
        aplate(c, 52, 112, tier, h=13)
        return c
    return fn


for t in (1, 2, 3):
    reg(P_ + "Fragility_Mk" + ROM[t - 1], fragility(t))
    reg(P_ + "Clumsy_Mk" + ROM[t - 1], clumsy(t))
    reg(P_ + "Plague_Mk" + ROM[t - 1], plague(t))


# ---------------------------------------------------------------- Stubbing Stones: marble paving with one stone in a few that sticks up (terrain, 16 x 16 cells)
def spike(tier):
    def motif(c, x, y):
        n = tier
        for k in range(n):
            ox = (k - (n - 1) / 2) * 34
            c.raw('<ellipse cx="%.0f" cy="%.0f" rx="17" ry="5" fill="#000" opacity="0.22"/>' % (x + ox + 5, y + 14))
            c.raw('<path d="M%.0f %.0f l-16 30 h32 z" fill="#b9b09d" stroke="#4d473b" stroke-width="3.5" stroke-linejoin="round"/>' % (x + ox, y - 18))
            c.raw('<path d="M%.0f %.0f l-16 30 h14 z" fill="#d8d1c0" opacity="0.8"/>' % (x + ox, y - 18))
            c.raw('<circle cx="%.0f" cy="%.0f" r="4" fill="%s" stroke="#4d473b" stroke-width="1.6"/>' % (x + ox, y - 17, A["gold"]))
    return motif


for t in (1, 2, 3):
    reg(P_ + "StubbingStone_Mk" + ROM[t - 1],
        tile_floor(["#d9d3c6", "#dcd6c8", "#d2cbbb"][t - 1], "#8d8678", var=0.05, inset=5, r=12, motif=spike(t), motif_every=2, seed=60 + t, tier=0), kind="terrain")
