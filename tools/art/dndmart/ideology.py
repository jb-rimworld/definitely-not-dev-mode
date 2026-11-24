"""Ideology area (faith wave): Devil's Altar, Lectern, Scriptorium, Reliquary, Overseer Post, Hourglass.
All Graphic_Single (rotatable false), textures under Common/Textures/DNDM/Ideology/."""
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, mix, Canvas, pips, plate, horns, horn, flame, sigil, glowdot, plinth, crack, rivets
from .reg import reg

BASE = "DNDM/Ideology/"


def candle(c, x, y, s=1.0):
    c.rect(x - 5 * s, y - 16 * s, 10 * s, 18 * s, D["bone"], r=2, sw=2)
    c.glow(x, y - 22 * s, 18 * s, D["ember"], 0.5)
    flame(c, x, y - 14 * s, 14 * s, D["ember"], D["sun"], sw=1.4)


def book(c, x, y, w, h, page=None):
    page = page or D["bone"]
    c.rect(x - 3, y - 3, w + 6, h + 6, D["hell_d"], r=4, sw=2.6)
    c.rect(x, y, w / 2 - 1, h, page, r=2, sw=1.8, hl=False)
    c.rect(x + w / 2 + 1, y, w / 2 - 1, h, page, r=2, sw=1.8, hl=False)
    for k in range(4):
        yy = y + 8 + k * (h - 16) / 3
        c.line(x + 6, yy, x + w / 2 - 6, yy, "#9c8f74", w=1.6)
        c.line(x + w / 2 + 6, yy, x + w - 6, yy, "#9c8f74", w=1.6)


def skull(c, x, y, s=1.0, col=None):
    col = col or D["bone"]
    c.circle(x, y, 10 * s, col, sw=2.2)
    c.rect(x - 6 * s, y + 5 * s, 12 * s, 8 * s, col, r=2, sw=1.8, hl=False)
    c.dot(x - 3.6 * s, y, 2.6 * s, OUT)
    c.dot(x + 3.6 * s, y, 2.6 * s, OUT)


# ---------------------------------------------------------------- altar (2x2)
def altar(tier):
    def fn(view, cells, masked):
        c = Canvas(2, 2)
        W = c.W
        cx, cy = W / 2, W * 0.46
        c.glow(cx, cy, W * 0.48, D["ember"], 0.28)
        plinth(c, cx, cy, W * 0.40, D["bas"], apron=22)
        # stone table top with a red runner
        c.rect(cx - W * 0.30, cy - W * 0.22, W * 0.60, W * 0.40, D["bas_l"], r=10, sw=3.2)
        c.rect(cx - W * 0.12, cy - W * 0.24, W * 0.24, W * 0.44, D["hell"], r=4, sw=2.6)
        for k in range(5):
            x = cx - W * 0.09 + k * W * 0.045
            c.line(x, cy + W * 0.20, x, cy + W * 0.25, D["brass"], w=2.4)
        sigil(c, cx, cy - W * 0.02, W * 0.085, D["ember_l"])
        # candles on the corners and horns on the back
        for sx, sy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            candle(c, cx + sx * W * 0.24, cy + sy * W * 0.13 + 8, 1.0)
        horns(c, cx, cy - W * 0.24, 46, W * 0.2, tier)
        plate(c, cx, cy + W * 0.40 + 18, tier)
        return c
    return fn


# ---------------------------------------------------------------- lectern (1x1)
def lectern(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        # pillar and a slanted reading board
        c.rect(cx - 9, W * 0.46, 18, W * 0.34, D["obs"], r=4, sw=2.8)
        c.rect(cx - 30, W * 0.76, 60, 14, D["obs_l"], r=5, sw=2.6)
        c.poly([(cx - 52, W * 0.20), (cx + 52, W * 0.20), (cx + 46, W * 0.52), (cx - 46, W * 0.52)], D["bas"], sw=3.2)
        c.glow(cx, W * 0.34, W * 0.34, D["ember"], 0.35)
        book(c, cx - 38, W * 0.22, 76, W * 0.26)
        sigil(c, cx + 19, W * 0.36, 8, D["hell"])
        horns(c, cx, W * 0.22, 22, 36, tier)
        plate(c, cx, W - 12, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- scriptorium (2x2, untiered)
@lambda f: reg(BASE + "DevilScriptorium", f, cells=(2, 2))
def scriptorium(view, cells, masked):
    c = Canvas(2, 2)
    W = c.W
    # big writing desk
    c.rect(W * 0.08, W * 0.18, W * 0.84, W * 0.56, D["bas"], r=12, sw=3.6)
    c.rect(W * 0.08, W * 0.66, W * 0.84, W * 0.14, dark(D["bas"], .3), r=8, sw=3.2)
    c.glow(W * 0.5, W * 0.42, W * 0.42, D["ember"], 0.22)
    # open ledger in the middle, quill in an ink pot, scroll stack, book stack
    book(c, W * 0.30, W * 0.26, W * 0.40, W * 0.28)
    crack(c, [(W * 0.36, W * 0.47), (W * 0.42, W * 0.44), (W * 0.47, W * 0.48)], D["ember"], w=2)
    c.circle(W * 0.80, W * 0.32, 15, D["obs_d"], sw=2.6)
    c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="7" stroke-linecap="round"/>' % (
        W * 0.80, W * 0.32, W * 0.86, W * 0.18, W * 0.94, W * 0.10, D["hell_l"]))
    c.line(W * 0.80, W * 0.32, W * 0.92, W * 0.11, OUT, w=2)
    for k in range(3):
        c.rect(W * 0.12, W * 0.24 + k * 22, W * 0.14, 18, D["bone"], r=9, sw=2.2)
        c.circle(W * 0.12 + 4, W * 0.24 + k * 22 + 9, 5, D["bone_d"], sw=1.6, hl=False, sh=False)
    for k, col in enumerate((D["hell"], D["obs_l"], D["jade_d"])):
        c.rect(W * 0.72, W * 0.48 - k * 13, W * 0.16, 12, col, r=2, sw=2, hl=False)
    sigil(c, W * 0.5, W * 0.73, 13, D["ember"])
    horns(c, W * 0.5, W * 0.2, 34, W * 0.3, 0)
    return c


# ---------------------------------------------------------------- reliquary (1x1, untiered)
@lambda f: reg(BASE + "DevilReliquary", f, cells=(1, 1))
def reliquary(view, cells, masked):
    c = Canvas(1, 1)
    W = c.W
    cx = W / 2
    c.rect(W * 0.12, W * 0.30, W * 0.76, W * 0.60, D["obs"], r=10, sw=3.4)
    c.rect(W * 0.18, W * 0.36, W * 0.64, W * 0.40, D["obs_d"], r=6, sw=2.4, hl=False)
    c.glow(cx, W * 0.52, W * 0.36, D["sun"], 0.45)
    # golden shrine box with a skull on a cushion
    c.rect(cx - 30, W * 0.44, 60, 34, D["hell"], r=6, sw=2.4)
    skull(c, cx, W * 0.46, 1.4, D["bone"])
    c.poly([(cx - 34, W * 0.40), (cx, W * 0.18), (cx + 34, W * 0.40)], TIER[3], sw=3)
    c.circle(cx, W * 0.30, 6, D["ember"], sw=2, hl=False, sh=False)
    rivets(c, [(W * 0.18, W * 0.84), (W * 0.82, W * 0.84)], r=3)
    horns(c, cx, W * 0.32, 26, 40, 3)
    return c


# ---------------------------------------------------------------- overseer post (1x1)
def overseer(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        plinth(c, cx, W * 0.70, W * 0.20, D["bas"], apron=10)
        c.rect(cx - 10, W * 0.24, 20, W * 0.46, D["obs"], r=4, sw=2.8)
        # chain hanging from a cross bar
        c.rect(cx - 40, W * 0.26, 80, 12, D["obs_l"], r=4, sw=2.6)
        for s in (-1, 1):
            for k in range(3):
                c.raw('<ellipse cx="%.1f" cy="%.1f" rx="4" ry="6" fill="none" stroke="%s" stroke-width="2.6"/>' % (cx + s * 32, W * 0.36 + k * 11, "#9aa0a8"))
        # the eye that never blinks
        c.glow(cx, W * 0.16, 30, D["ember"], 0.5)
        c.ellipse(cx, W * 0.16, 24, 14, D["bone"], sw=2.6)
        c.circle(cx, W * 0.16, 8, D["ember"], sw=2, hl=False, sh=False)
        c.dot(cx, W * 0.16, 3.4, OUT)
        horns(c, cx, W * 0.08, 16, 18, tier)
        plate(c, cx, W - 12, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- hourglass (1x1)
def hourglass(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        top, bot = W * 0.10, W * 0.78
        c.glow(cx, W * 0.45, W * 0.40, D["ember"], 0.35)
        c.rect(cx - 40, bot, 80, 14, D["obs_l"], r=5, sw=2.8)
        c.rect(cx - 40, top - 4, 80, 14, D["obs_l"], r=5, sw=2.8)
        for s in (-1, 1):
            c.rect(cx + s * 34 - 4, top + 8, 8, bot - top - 8, D["brass_d"], r=3, sw=2, hl=False)
        mid = (top + bot) / 2 + 4
        glass = "#d8eef4"
        c.path("M%.1f %.1f L%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f L%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (
            cx - 26, top + 10, cx + 26, top + 10, cx + 24, mid - 12, cx + 4, mid, cx + 24, mid + 12, cx + 26, bot,
            cx - 26, bot, cx - 24, mid + 12, cx - 4, mid, cx - 24, mid - 12, cx - 26, top + 10), glass, sw=2.6)
        # ember sand: almost all of it already fell
        c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f L%.1f %.1f L%.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (
            cx - 22, bot - 2, cx - 18, mid + 18, cx, mid + 12, cx, mid + 12, cx, mid + 12, cx + 18, mid + 18, cx + 22, bot - 2), D["ember"], sw=0)
        c.line(cx, mid - 2, cx, mid + 14, D["ember_l"], w=2.4)
        c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (cx - 10, mid - 14, cx, mid - 4, cx + 10, mid - 14), D["ember"], sw=0)
        horns(c, cx, top - 2, 16, 24, tier)
        plate(c, cx, W - 11, tier, h=13)
        return c
    return fn


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg(BASE + "DevilAltar_" + tn, altar(t), cells=(2, 2))
    reg(BASE + "DevilLectern_" + tn, lectern(t), cells=(1, 1))
    reg(BASE + "DevilOverseer_" + tn, overseer(t), cells=(1, 1))
    reg(BASE + "DevilHourglass_" + tn, hourglass(t), cells=(1, 1))
