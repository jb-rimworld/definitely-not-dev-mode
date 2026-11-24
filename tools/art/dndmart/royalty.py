"""Royalty area (faith wave): Devil's Notary, Psylink Font, Majordomo, Anima Stone.
All Graphic_Single (rotatable false), textures under Common/Textures/DNDM/Royalty/."""
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, mix, Canvas, pips, plate, horns, horn, flame, sigil, glowdot, plinth, crack, rivets
from .reg import reg

BASE = "DNDM/Royalty/"
ANIMA = "#5fd6c8"
ANIMA_L = "#b6f2ea"


def crown(c, x, y, s=1.0, col=None):
    col = col or TIER[3]
    w, h = 30 * s, 18 * s
    c.poly([(x - w / 2, y + h / 2), (x - w / 2, y - h / 2), (x - w / 4, y), (x, y - h / 2 - 4 * s), (x + w / 4, y), (x + w / 2, y - h / 2), (x + w / 2, y + h / 2)], col, sw=2.4)
    for dx in (-w / 2, 0, w / 2):
        c.dot(x + dx, y - h / 2 - (4 * s if dx == 0 else 0), 2.6 * s, D["hell_l"])


def seal(c, x, y, r):
    c.circle(x, y, r, D["hell"], sw=2.4)
    c.circle(x, y, r * 0.6, D["hell_l"], sw=0, hl=False, sh=False)
    sigil(c, x, y + 1, r * 0.5, D["hell_d"])


# ---------------------------------------------------------------- notary (2x2, untiered)
@lambda f: reg(BASE + "DevilNotary", f, cells=(2, 2))
def notary(view, cells, masked):
    c = Canvas(2, 2)
    W = c.W
    # heavy desk with a velvet top
    c.rect(W * 0.06, W * 0.16, W * 0.88, W * 0.60, D["obs"], r=12, sw=3.6)
    c.rect(W * 0.06, W * 0.68, W * 0.88, W * 0.14, dark(D["obs"], .3), r=8, sw=3.2)
    c.rect(W * 0.12, W * 0.22, W * 0.76, W * 0.44, D["hell_d"], r=8, sw=2.6)
    c.raw('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="6" fill="none" stroke="%s" stroke-width="2.4"/>' % (W * 0.15, W * 0.25, W * 0.70, W * 0.38, D["brass"]))
    # a deed with a wax seal, a big stamp, a crown on a cushion, an hourglass of honor points
    c.rect(W * 0.20, W * 0.30, W * 0.34, W * 0.30, D["bone"], r=3, sw=2.4)
    for k in range(5):
        c.line(W * 0.24, W * 0.35 + k * 9, W * 0.48, W * 0.35 + k * 9, "#9c8f74", w=1.6)
    seal(c, W * 0.47, W * 0.55, 12)
    c.circle(W * 0.70, W * 0.52, 22, D["hell"], sw=2.6)
    crown(c, W * 0.70, W * 0.50, 1.2)
    c.rect(W * 0.64, W * 0.26, 22, 20, D["obs_l"], r=4, sw=2.4)
    c.rect(W * 0.665, W * 0.20, 10, 14, D["brass_d"], r=3, sw=2, hl=False)
    c.circle(W * 0.69, W * 0.19, 8, D["brass"], sw=2)
    horns(c, W * 0.5, W * 0.18, 34, W * 0.32, 0)
    sigil(c, W * 0.5, W * 0.75, 12, D["ember"])
    return c


# ---------------------------------------------------------------- psylink font (2x2)
def font(tier):
    def fn(view, cells, masked):
        c = Canvas(2, 2)
        W = c.W
        cx, cy = W / 2, W * 0.46
        plinth(c, cx, cy, W * 0.38, D["obs"], apron=20)
        c.circle(cx, cy, W * 0.28, D["obs_d"], sw=3)
        c.glow(cx, cy, W * 0.42, D["violet"], 0.55)
        c.circle(cx, cy, W * 0.22, D["violet"], sw=2.4, hl=False, sh=False)
        for r_ in (0.07, 0.13, 0.19):
            c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="2.4" stroke-opacity="0.85"/>' % (cx, cy, W * r_, D["violet_l"]))
        c.dot(cx, cy, 7, "#f3e6ff")
        # four horned pylons
        for sx, sy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            x, y = cx + sx * W * 0.31, cy + sy * W * 0.31
            c.circle(x, y, 11, TIER[tier], sw=2.4)
            c.dot(x, y, 4, D["violet_l"])
        horns(c, cx, cy - W * 0.30, 40, W * 0.12, tier)
        plate(c, cx, cy + W * 0.38 + 16, tier)
        return c
    return fn


# ---------------------------------------------------------------- majordomo (1x1)
def majordomo(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        plinth(c, cx, W * 0.72, W * 0.18, D["bas"], apron=8)
        c.rect(cx - 8, W * 0.40, 16, W * 0.32, D["obs"], r=4, sw=2.6)
        # clipboard with ticks, a bow tie on top, a service bell
        c.rect(cx - 34, W * 0.12, 68, W * 0.38, D["brass_d"], r=5, sw=2.8)
        c.rect(cx - 28, W * 0.17, 56, W * 0.30, D["bone"], r=3, sw=2, hl=False)
        for k in range(3):
            y = W * 0.23 + k * 12
            c.raw('<path d="M%.1f %.1f l4 4 l7 -8" fill="none" stroke="%s" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"/>' % (cx - 22, y, D["jade_d"]))
            c.line(cx - 6, y + 1, cx + 22, y + 1, "#9c8f74", w=1.6)
        c.poly([(cx - 18, W * 0.07), (cx, W * 0.12), (cx - 18, W * 0.17)], D["hell"], sw=2.2)
        c.poly([(cx + 18, W * 0.07), (cx, W * 0.12), (cx + 18, W * 0.17)], D["hell"], sw=2.2)
        c.circle(cx, W * 0.12, 4.5, D["hell_d"], sw=1.8, hl=False, sh=False)
        c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (cx + 22, W * 0.70, cx + 32, W * 0.52, cx + 42, W * 0.70), TIER[3], sw=2.2)
        c.dot(cx + 32, W * 0.535, 3, D["brass_d"])
        horns(c, cx - 4, W * 0.08, 14, 26, tier)
        plate(c, cx, W - 11, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- anima stone (2x2, untiered)
@lambda f: reg(BASE + "DevilAnimaStone", f, cells=(2, 2))
def anima_stone(view, cells, masked):
    c = Canvas(2, 2)
    W = c.W
    cx, cy = W / 2, W * 0.52
    # grass ring
    for i in range(22):
        import math
        a = i / 22 * 2 * math.pi
        x, y = cx + math.cos(a) * W * 0.40, cy + 12 + math.sin(a) * W * 0.34
        c.raw('<path d="M%.1f %.1f q-4 -14 -2 -26 M%.1f %.1f q3 -12 9 -20 M%.1f %.1f q-2 -10 -10 -16" fill="none" stroke="%s" stroke-width="5.4" stroke-linecap="round"/>' % (
            x, y, x, y, x, y, OUT))
        c.raw('<path d="M%.1f %.1f q-4 -14 -2 -26 M%.1f %.1f q3 -12 9 -20 M%.1f %.1f q-2 -10 -10 -16" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % (
            x, y, x, y, x, y, ANIMA if i % 2 else "#3fae9c"))
    c.glow(cx, cy - 10, W * 0.46, ANIMA, 0.45)
    # the stone: a rounded monolith of basalt with ember runes
    c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (
        cx - W * 0.26, cy + W * 0.20, cx - W * 0.32, cy - W * 0.10, cx - W * 0.12, cy - W * 0.30,
        cx + W * 0.04, cy - W * 0.40, cx + W * 0.18, cy - W * 0.26, cx + W * 0.34, cy - W * 0.06, cx + W * 0.26, cy + W * 0.20,
        cx, cy + W * 0.28, cx - W * 0.26, cy + W * 0.20), D["bas"], sw=3.6)
    c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="2.4" stroke-linecap="round"/>' % (
        cx - W * 0.22, cy + W * 0.08, cx - W * 0.22, cy - W * 0.16, cx - W * 0.04, cy - W * 0.30, light(D["bas"], .3)))
    crack(c, [(cx - 20, cy - 40), (cx - 6, cy - 20), (cx - 14, cy), (cx + 4, cy + 22)], ANIMA, w=3, glow=True)
    crack(c, [(cx + 18, cy - 30), (cx + 28, cy - 8), (cx + 20, cy + 12)], D["ember"], w=2.4)
    sigil(c, cx + 4, cy + W * 0.13, 12, ANIMA_L)
    horns(c, cx + 4, cy - W * 0.30, 30, W * 0.10, 0)
    for x, y in ((cx - W * 0.33, cy + W * 0.26), (cx + W * 0.36, cy + W * 0.22), (cx - W * 0.05, cy + W * 0.38)):
        glowdot(c, x, y, 4, ANIMA, 0.5)
    return c


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg(BASE + "DevilFont_" + tn, font(t), cells=(2, 2))
    reg(BASE + "DevilMajordomo_" + tn, majordomo(t), cells=(1, 1))
