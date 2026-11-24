"""Light: lamps, sun/growth lamps, torches, campfire (the fire itself is the game's FireOverlay)."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, Canvas, pips, plate, horns, horn, flame, sigil, glowdot, plinth, crack, view_canvas
from .reg import reg


def lantern(c, x, y, s, glass=None, tier=0):
    """horned lantern head centred at (x, y), s = half width"""
    glass = glass or D["ember_l"]
    c.glow(x, y, s * 3.2, D["ember"], 0.35)
    horns(c, x, y - s * 1.05, s * 1.0, s * 0.55, tier)
    c.rect(x - s * 0.75, y - s * 1.25, s * 1.5, s * 0.4, D["brass"], r=3, sw=2.2)
    c.rect(x - s, y - s * 0.9, 2 * s, s * 1.8, D["obs"], r=s * 0.35, sw=2.8)
    c.rect(x - s * 0.68, y - s * 0.6, s * 1.36, s * 1.2, glass, r=s * 0.2, sw=2, hl=False, sh=False)
    flame(c, x, y + s * 0.5, s * 1.0, D["ember"], D["sun"], sw=1.4)
    c.line(x, y - s * 0.6, x, y + s * 0.6, D["obs"], w=2)
    c.rect(x - s * 0.75, y + s * 0.88, s * 1.5, s * 0.36, D["brass"], r=3, sw=2.2)


# ---------------------------------------------------------------- standing lamp
@lambda f: reg("Things/DNDM/Light/DevilStandingLamp", f)
def standing_lamp(view, cells, masked):
    c = Canvas(1, 1)
    c.ellipse(64, 112, 30, 11, D["bas_d"], sw=3)
    c.ellipse(64, 108, 26, 9, D["bas"], sw=2.6)
    c.rect(59, 50, 10, 60, D["obs"], r=4, sw=2.8)
    c.line(61.5, 54, 61.5, 104, light(D["obs"], .3), w=1.8)
    lantern(c, 64, 40, 19)
    return c


# ---------------------------------------------------------------- wall lamp / wall torch (drawn over the wall cell, see def offsets)
def wall_mount(kind):
    """north: front of the wall cell, item centred. south: item on the far side, only the top shows at the top edge.
    east: wall to the east, item hangs at the left edge of the wall cell (flame/light at x~6, y~19)."""
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        if view == "north":
            c.rect(46, 40, 36, 54, D["bas"], r=8, sw=3)  # back plate
            sigil(c, 64, 82, 7, D["ember"])
            if kind == "lamp":
                lantern(c, 64, 60, 15)
            else:
                c.rect(60, 58, 8, 32, D["brass_d"], r=3, sw=2.4)
                bowl(c, 64, 56, 15)
        elif view == "south":
            c.rect(44, 0, 40, 14, D["bas"], r=5, sw=3)
            if kind == "lamp":
                c.rect(50, 2, 28, 16, D["obs"], r=5, sw=2.6)
                c.rect(55, 4, 18, 9, D["ember_l"], r=3, sw=1.6, hl=False, sh=False)
                horns(c, 64, 4, 10, 9, 0)
            else:
                bowl(c, 64, 6, 12)
        else:  # east
            c.rect(2, 10, 26, 60, D["bas"], r=6, sw=3)
            if kind == "lamp":
                c.line(14, 42, 14, 30, D["brass_d"], w=4)
                lantern(c, 12, 26, 11)
            else:
                c.line(18, 56, 10, 34, OUT, w=7)
                c.line(18, 56, 10, 34, D["brass_d"], w=3.6)
                bowl(c, 8, 26, 11)
        return c
    return fn


def bowl(c, x, y, s):
    """horned brazier bowl, rim centre (x, y)"""
    horns(c, x, y + 2, s * 0.9, s * 0.8, 0)
    c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (x - s, y, x - s * 0.8, y + s * 1.1, x, y + s * 1.1, x + s * 0.8, y + s * 1.1, x + s, y), D["obs"], sw=2.6)
    c.ellipse(x, y, s, s * 0.38, D["ember_d"], sw=2.4, hl=False, sh=False)
    c.ellipse(x, y, s * 0.65, s * 0.22, D["ember_l"], sw=0, hl=False, sh=False)
    c.line(x - s * 0.8, y + s * 0.5, x + s * 0.8, y + s * 0.5, D["brass"], w=2)


reg("Things/DNDM/Light/DevilWallLamp", wall_mount("lamp"), kind="multi")
reg("Things/DNDM/Light/DevilWallTorch", wall_mount("torch"), kind="multi")


# ---------------------------------------------------------------- flood light (2x2 drawn on a 1x1 building)
@lambda f: reg("Things/DNDM/Light/DevilFloodLight", f, cells=(2, 2))
def flood(view, cells, masked):
    c = Canvas(2, 2)
    cx = 128
    for dx in (-44, 44):
        c.line(cx, 150, cx + dx, 214, OUT, w=9)
        c.line(cx, 150, cx + dx, 214, D["obs"], w=5)
    c.line(cx, 150, cx, 220, OUT, w=9)
    c.line(cx, 150, cx, 220, D["obs"], w=5)
    c.rect(cx - 10, 140, 20, 22, D["brass_d"], r=4, sw=2.6)
    c.glow(cx, 92, 120, D["ember_l"], 0.35)
    horns(c, cx, 52, 36, 34, 0)
    c.rect(cx - 56, 48, 112, 92, D["bas"], r=22, sw=3.5)
    c.rect(cx - 46, 58, 92, 72, D["obs_d"], r=16, sw=2.6, hl=False, sh=False)
    c.rect(cx - 40, 64, 80, 60, D["sun"], r=12, sw=2, hl=False, sh=False)
    for i in range(1, 4):
        c.line(cx - 40 + i * 20, 64, cx - 40 + i * 20, 124, D["ember"], w=2.4)
    c.line(cx - 40, 94, cx + 40, 94, D["ember"], w=2.4)
    return c


# ---------------------------------------------------------------- sun lamp + growth lamps
def sunlamp(size, tier, growth=False):
    def fn(view, cells, masked):
        c = Canvas(size, size)
        W = c.W
        cx = W / 2
        k = W / 128
        # tripod base
        c.ellipse(cx, W - 16 * k, 34 * k, 11 * k, D["bas_d"], sw=3)
        for dx in (-22, 0, 22):
            c.line(cx, 70 * k, cx + dx * k, W - 18 * k, OUT, w=7)
            c.line(cx, 70 * k, cx + dx * k, W - 18 * k, D["obs"], w=3.6)
        # the infernal sun: orb in brass rings, horned crown
        orb = D["sun"] if not growth else "#f6e06a"
        c.glow(cx, 50 * k, 66 * k, D["sun"], 0.45)
        horns(c, cx, 26 * k, 18 * k, 14 * k, tier)
        c.circle(cx, 50 * k, 30 * k, D["brass"], sw=3)
        c.circle(cx, 50 * k, 24 * k, D["obs"], sw=2.4, hl=False, sh=False)
        c.circle(cx, 50 * k, 19 * k, orb, sw=2)
        c.circle(cx - 6 * k, 44 * k, 6 * k, "#fff6c8", sw=0, hl=False, sh=False)
        for i in range(8):
            a = math.radians(i * 45)
            c.line(cx + math.cos(a) * 31 * k, 50 * k + math.sin(a) * 31 * k, cx + math.cos(a) * 38 * k, 50 * k + math.sin(a) * 38 * k, D["ember"], w=3)
        if growth:
            # leaf sprouting on the base: growth lamp
            c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (cx + 8 * k, W - 26 * k, cx + 30 * k, W - 50 * k, cx + 40 * k, W - 34 * k, cx + 26 * k, W - 20 * k, cx + 8 * k, W - 26 * k), D["jade"], sw=2.2)
        if tier:
            plate(c, cx - 22 * k if growth else cx, W - 30 * k, tier)
        return c
    return fn


reg("Things/DNDM/Light/DevilSunLamp_MkI", sunlamp(1, 1))
reg("Things/DNDM/Light/DevilSunLamp_MkII", sunlamp(1.35, 2), cells=(1.35, 1.35))
for t in (1, 2, 3):
    reg("Things/DNDM/Extras/DevilGrowthLamp_%s" % TIER_NAME[t], sunlamp(1, t, True))


# ---------------------------------------------------------------- torch (fire overlay at +0.2 above centre: bowl rim at y ~ 46)
@lambda f: reg("Things/DNDM/Light/DevilTorch", f)
def torch(view, cells, masked):
    c = Canvas(1, 1)
    c.ellipse(64, 114, 20, 7, D["bas_d"], sw=2.6)
    c.rect(58, 58, 12, 56, D["obs"], r=4, sw=2.8)
    c.line(60.5, 62, 60.5, 108, light(D["obs"], .3), w=1.6)
    for y in (70, 90):
        c.rect(56, y, 16, 6, D["brass"], r=2, sw=1.8, hl=False)
    bowl(c, 64, 46, 18)
    return c


@lambda f: reg("Things/DNDM/Light/DevilTorch_MenuIcon", f, grain=0)
def torch_icon(view, cells, masked):
    c = torch(view, cells, masked)
    flame(c, 64, 46, 34)
    return c


# ---------------------------------------------------------------- campfire (fire overlay draws the flames)
def campfire_draw(c, with_fire):
    for i in range(10):
        a = math.radians(i * 36 + 10)
        x, y = 64 + math.cos(a) * 44, 68 + math.sin(a) * 34
        c.ellipse(x, y, 13, 10, D["bas"] if i % 2 else D["bas_l"], sw=2.6)
    c.ellipse(64, 68, 32, 24, D["ember_d"], sw=2.6, hl=False, sh=False)
    c.ellipse(64, 68, 24, 17, D["ember"], sw=0, hl=False, sh=False)
    for (x1, y1, x2, y2) in ((40, 60, 88, 78), (40, 78, 88, 58)):
        c.line(x1, y1, x2, y2, OUT, w=11)
        c.line(x1, y1, x2, y2, D["obs_l"], w=7)
    for x, y in ((50, 72), (76, 64), (64, 80), (58, 60)):
        c.dot(x, y, 2.4, D["sun"])
    # horned skull keystone at the front stone
    c.circle(64, 104, 9, D["bone"], sw=2.4)
    c.dot(60.5, 103, 2.2, OUT)
    c.dot(67.5, 103, 2.2, OUT)
    horns(c, 64, 98, 9, 6, 0)
    if with_fire:
        flame(c, 64, 74, 56)


reg("Things/DNDM/Temperature/DevilCampfire", lambda v, cl, m: (lambda c: (campfire_draw(c, False), c)[1])(Canvas(1, 1)))
reg("Things/DNDM/Temperature/DevilCampfire_MenuIcon", lambda v, cl, m: (lambda c: (campfire_draw(c, True), c)[1])(Canvas(1, 1)), grain=0)
