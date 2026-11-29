"""2.1 area AngelThreats (Angel's tab): Herald (1x1), Choir (2x1), Doom Altar (2x2), Summoning Circle (3x3, flat), Trumpet (1x1),
Mk. I-III each. Paths: Things/DNDM/Angel/Threats/<Family>_Mk<I|II|III> (Graphic_Single)."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, TIER, TIER_NAME, OUT, light, dark, mix, halo, wings, wing, orb, marble, pedestal, seam, aplate, star, stars
from .reg import reg

P = "Things/DNDM/Angel/Threats/"


def robe(c, x, y, w, h, col=None):
    """a robed figure's body: trapezoid with folds, bottom centre (x, y)"""
    col = col or A["lilac"]
    c.poly([(x - w * 0.28, y - h), (x + w * 0.28, y - h), (x + w * 0.5, y), (x - w * 0.5, y)], col, sw=2.6)
    for f in (-0.18, 0.0, 0.18):
        c.line(x + w * f * 0.6, y - h * 0.85, x + w * f * 1.4, y - 3, dark(col, .25), w=1.4)
    c.line(x - w * 0.24, y - h + 4, x - w * 0.1, y - h * 0.4, light(col, .35), w=1.6)


def head(c, x, y, r):
    c.circle(x, y, r, A["mar_l"], sw=2.4)
    c.dot(x - r * 0.3, y - r * 0.3, r * 0.25, "#ffffff")


def horn_instr(c, x0, y0, x1, y1, bell, col=None, w=5):
    """a long golden trumpet from mouthpiece (x0, y0) to bell (x1, y1)"""
    col = col or A["gold"]
    c.line(x0, y0, x1, y1, OUT, w=w + 3)
    c.line(x0, y0, x1, y1, col, w=w)
    c.line(x0, y0 - 1, x1, y1 - 1, A["gold_l"], w=1.4)
    a = math.atan2(y1 - y0, x1 - x0)
    nx, ny = -math.sin(a), math.cos(a)
    bx, by = x1 + math.cos(a) * bell * 0.9, y1 + math.sin(a) * bell * 0.9
    c.poly([(x1 + nx * w * 0.5, y1 + ny * w * 0.5), (bx + nx * bell, by + ny * bell), (bx - nx * bell, by - ny * bell), (x1 - nx * w * 0.5, y1 - ny * w * 0.5)],
           col, sw=2.2)
    c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" transform="rotate(%.1f %.1f %.1f)" fill="%s" stroke="%s" stroke-width="2"/>' % (
        bx, by, bell * 0.32, bell, math.degrees(a), bx, by, A["gold_d"], OUT))
    return bx, by


# ---------------------------------------------------------------- Herald (1x1): a marble herald with a long trumpet and a banner
def herald(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        pedestal(c, 64, 96, 26, apron=10)
        wings(c, 64, 62, 30 + tier * 3, 9, tier)
        robe(c, 64, 94, 40, 42, A["lilac"] if tier < 3 else A["mar"])
        head(c, 64, 44, 10)
        halo(c, 64, 30, 12, tier)
        bx, by = horn_instr(c, 70, 48, 104, 22, 9 + tier)
        c.glow(bx, by, 16 + tier * 4, A["sky_l"], 0.35)
        # banner hanging from the trumpet: the colony's address, for everyone's convenience
        c.poly([(80, 41), (98, 29), (100, 54), (90, 50), (82, 60)], A["rose"], sw=2)
        c.dot(90, 44, 3, A["gold_l"])
        aplate(c, 64, 116, tier)
        return c
    return fn


# ---------------------------------------------------------------- Choir (2x1): three choristers on a marble bench, notes rising
def note(c, x, y, s, col=None):
    col = col or A["sky_d"]
    c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" transform="rotate(-25 %.1f %.1f)" fill="%s" stroke="%s" stroke-width="1.6"/>' % (
        x, y, s * 0.55, s * 0.4, x, y, col, OUT))
    c.line(x + s * 0.45, y - 1, x + s * 0.45, y - s * 1.6, OUT, w=2.6)
    c.line(x + s * 0.45, y - s * 1.6, x + s * 1.0, y - s * 1.25, OUT, w=2.6)


def choir(tier):
    def fn(view, cells, masked):
        c = view_canvas((2, 1), view)
        cols = [A["lilac"], A["mar"], A["rose"]]
        east = view == "east"

        def figure(i, x, dy):
            big = i == 1
            wings(c, x, 60 + dy, 22 + (4 if big else 0), 7, tier)
            robe(c, x, 86 + dy, 34 if big else 30, 40 if big else 34, cols[i])
            hy = (40 if big else 47) + dy
            head(c, x, hy, 9)
            c.circle(x, hy + 3, 2.6, dark(A["rose_d"], .2), sw=0, hl=False, sh=False)   # singing mouth
            halo(c, x, hy - 13, 10, tier if big else min(tier, 2))

        if east:
            # seen from the side the bench runs away from the viewer: choristers in a column, the first one in front
            marble(c, 26, 14, 76, 214, r=8, veins=4, seed=tier)
            c.glow(64, 120, 60, A["sky_l"], 0.18)
            for i, dy in ((2, -4), (1, 66), (0, 132)):
                figure(i, 64, dy)
            for k in range(tier + 1):
                note(c, 34 + (k % 2) * 60, 50 + k * 50, 8, A["sky_d"] if k % 2 == 0 else A["gold_d"])
            aplate(c, 64, 242, tier)
            return c
        marble(c, 18, 82, 220, 30, r=8, veins=4, seed=tier)
        for i, x in enumerate((70, 128, 186)):
            figure(i, x, 0)
        for k in range(tier + 1):
            note(c, 30 + k * 18, 52 - (k % 2) * 14, 8, A["sky_d"] if k % 2 == 0 else A["gold_d"])
            note(c, 214 - k * 16, 46 - (k % 2) * 12, 7, A["sky_d"])
        c.glow(128, 40, 60, A["sky_l"], 0.18)
        aplate(c, 128, 117, tier)
        return c
    return fn


# ---------------------------------------------------------------- Doom Altar (2x2): marble altar, open book, a sky orb over it, stormy aura
def doom(tier):
    def fn(view, cells, masked):
        c = Canvas(2, 2)
        cx = 128
        c.glow(cx, 110, 120, A["storm"], 0.25 + tier * 0.05)
        for side in (-1, 1):
            wing(c, cx + side * 62, 146, 38 + tier * 5, side, None, A["gold"] if tier == 3 else None)
        marble(c, 40, 132, 176, 84, r=12, veins=5, seed=2 + tier)
        # front panel: storm cloud with a bolt (the Angels' idea of a gift)
        c.rect(cx - 52, 156, 104, 44, A["storm_d"], r=8, sw=2.6, hl=False)
        for dx, dy, r in ((-24, 176, 12), (-6, 170, 15), (16, 174, 13), (32, 180, 9)):
            c.circle(cx + dx, dy, r, A["storm"], sw=1.8, hl=False, sh=False)
        c.poly([(cx + 4, 176), (cx - 8, 196), (cx, 194), (cx - 6, 210), (cx + 12, 188), (cx + 4, 190), (cx + 10, 176)], A["gold_l"], sw=1.6, hl=False)
        # altar cloth and the open book of grievances
        c.rect(cx - 70, 128, 140, 14, A["lilac"], r=4, sw=2.4)
        c.poly([(cx, 112), (cx - 44, 104), (cx - 44, 130), (cx, 136)], A["mar_l"], sw=2.2)
        c.poly([(cx, 112), (cx + 44, 104), (cx + 44, 130), (cx, 136)], A["mar_l"], sw=2.2)
        for f in (0, 1, 2, 3):
            c.line(cx - 38, 112 + f * 5, cx - 6, 118 + f * 5, A["vein"], w=1.2)
            c.line(cx + 6, 118 + f * 5, cx + 38, 112 + f * 5, A["vein"], w=1.2)
        # gold candles
        for x in (cx - 62, cx + 62):
            c.rect(x - 5, 100, 10, 28, A["mar_l"], r=3, sw=2)
            c.glow(x, 94, 14, A["gold_l"], 0.5)
            c.circle(x, 95, 4, A["gold_l"], sw=1.4, hl=False, sh=False)
        orb(c, cx, 66, 14 + tier * 2, A["sky"], 0.45)
        halo(c, cx, 40, 22, tier)
        aplate(c, cx, 236, tier)
        return c
    return fn


# ---------------------------------------------------------------- Summoning Circle (3x3, flat): ring of white stones, glowing sigil, feathers
def summoning(tier):
    def fn(view, cells, masked):
        c = Canvas(3, 3)
        W = c.W
        cx = cy = W / 2
        R = W * 0.4
        c.glow(cx, cy, R * 1.25, A["sky"], 0.22 + tier * 0.06)
        c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" fill-opacity="0.55" stroke="none"/>' % (cx, cy, R * 0.95, A["mar_d"]))
        rings = [R * 0.78] + ([R * 0.6] if tier >= 2 else []) + ([R * 0.42] if tier >= 3 else [])
        for rr in rings:
            c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="7"/>' % (cx, cy, rr, dark(A["sky_d"], .4)))
            c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="3.4"/>' % (cx, cy, rr, A["sky_l"]))
        # the star in the middle (a pentagram, but holy)
        pts = [(cx + R * 0.74 * math.cos(-math.pi / 2 + k * 4 * math.pi / 5), cy + R * 0.74 * math.sin(-math.pi / 2 + k * 4 * math.pi / 5)) for k in range(6)]
        seam(c, pts, A["sky"], 3)
        orb(c, cx, cy, 12 + tier * 3, A["sky"], 0.4)
        # ring of standing stones
        n = 8 + tier * 2
        for k in range(n):
            a = k * 2 * math.pi / n
            x, y = cx + math.cos(a) * R, cy + math.sin(a) * R
            c.rect(x - 11, y - 16, 22, 26, A["mar_d"], r=6, sw=2.6, hl=False)
            c.rect(x - 11, y - 20, 22, 24, A["mar"], r=6, sw=2.6)
            if k % 2 == 0:
                c.circle(x, y - 9, 3.4, A["sky_l"], sw=1.2, hl=False, sh=False)
        # loose feathers
        for k, (fx, fy, rot) in enumerate(((cx - R * 0.5, cy + R * 0.2, 30), (cx + R * 0.45, cy - R * 0.3, -40), (cx + R * 0.15, cy + R * 0.55, 80))[:tier + 1]):
            c.raw('<g transform="rotate(%d %.1f %.1f)">' % (rot, fx, fy))
            c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (fx, fy - 18, fx + 9, fy, fx, fy + 18, fx - 9, fy, fx, fy - 18), A["feather"], sw=1.8)
            c.line(fx, fy - 16, fx, fy + 18, A["feather_d"], w=1.2)
            c.raw('</g>')
        aplate(c, cx, W - 22, tier)
        return c
    return fn


# ---------------------------------------------------------------- Trumpet (1x1): a golden trumpet on a little pedestal, pointing at the sky
def trumpet(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        pedestal(c, 64, 96, 24, apron=10)
        wings(c, 64, 84, 22 + tier * 2, 10, tier)
        # stand
        c.rect(60, 62, 8, 30, A["gold_d"], r=3, sw=2)
        bx, by = horn_instr(c, 36, 78, 88, 40, 12 + tier * 2, A["gold"], w=6)
        # a valve block
        c.rect(54, 56, 18, 12, A["gold"], r=3, sw=2)
        for k in range(3):
            c.circle(57 + k * 6, 54, 2.6, A["gold_l"], sw=1.2, hl=False, sh=False)
        c.glow(bx, by, 22 + tier * 5, A["sky_l"], 0.4)
        for k in range(tier):   # the fanfare
            a = -0.9 + k * 0.35
            c.pline([(bx + math.cos(a) * 14, by + math.sin(a) * 14), (bx + math.cos(a) * 26, by + math.sin(a) * 26)], A["sky_d"], 2.6)
        halo(c, 64, 26, 13, tier)
        aplate(c, 64, 116, tier)
        return c
    return fn


for _t in (1, 2, 3):
    _m = TIER_NAME[_t]
    reg(P + "Herald_" + _m, herald(_t))
    reg(P + "Choir_" + _m, choir(_t), kind="multi", cells=(2, 1))
    reg(P + "DoomAltar_" + _m, doom(_t), cells=(2, 2))
    reg(P + "Summoning_" + _m, summoning(_t), cells=(3, 3))
    reg(P + "Trumpet_" + _m, trumpet(_t))
