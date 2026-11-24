"""Area "VEF" (Vanilla Expanded Framework): Devil's Tap, Devil's War Totem Mk. I-III.
Textures land in Common/Textures/DNDM/VEF/ (texPath DNDM/VEF/...). Design units: 128 per cell."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, Canvas, pips, plate, horns, horn, flame, sigil, glowdot, plinth, crack
from .reg import reg


# ---------------------------------------------------------------- Devil's Tap (1x1): a horned hydrant with a valve wheel
@lambda f: reg("DNDM/VEF/DevilTap", f)
def tap(view, cells, masked):
    c = Canvas(1, 1)
    # floor flange where it sits on the pipe
    c.ellipse(64, 108, 44, 14, D["bas_d"], sw=3)
    c.ellipse(64, 104, 38, 11, D["bas"], sw=2.6)
    for a in range(0, 360, 60):
        x, y = 64 + math.cos(math.radians(a)) * 31, 104 + math.sin(math.radians(a)) * 8.5
        c.dot(x, y, 2.6, D["brass"])
    # body: squat obsidian barrel
    c.rect(36, 50, 56, 56, D["obs"], r=14, sw=3.2)
    c.line(42, 58, 42, 98, light(D["obs"], .3), w=2)
    # side spout (left) with an ember drip
    c.rect(14, 66, 26, 16, D["brass_d"], r=5, sw=2.8)
    c.rect(10, 62, 10, 24, D["brass"], r=3, sw=2.4)
    c.glow(15, 96, 12, D["ember"], 0.5)
    c.path("M15 86 C11 93 12 99 15 100 C18 99 19 93 15 86 Z", D["ember"], sw=1.6)
    # band with the devil's mark
    c.rect(34, 74, 60, 14, D["hell"], r=4, sw=2.6)
    sigil(c, 64, 81, 8, D["ember_l"])
    # cap + valve wheel
    c.rect(44, 40, 40, 14, D["bas"], r=5, sw=2.8)
    horns(c, 64, 42, 20, 16, 3)
    c.line(64, 40, 64, 24, D["brass_d"], w=5)
    c.raw('<ellipse cx="64" cy="22" rx="22" ry="8" fill="none" stroke="%s" stroke-width="8"/>' % OUT)
    c.raw('<ellipse cx="64" cy="22" rx="22" ry="8" fill="none" stroke="%s" stroke-width="4.6"/>' % D["brass"])
    for a in (0, 60, 120):
        dx, dy = math.cos(math.radians(a)) * 21, math.sin(math.radians(a)) * 7.5
        c.line(64 - dx, 22 - dy, 64 + dx, 22 + dy, D["brass_d"], w=3)
    c.circle(64, 22, 5, D["ember"], sw=2, hl=False, sh=False)
    return c


# ---------------------------------------------------------------- Devil's War Totem Mk. I-III (1x1): carved pole, horned mask
def totem(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.ellipse(64, 114, 32, 10, D["bas_d"], sw=3)
        plinth(c, 64, 100, 26, D["bas"], apron=10, sw=3)
        # pole
        c.rect(54, 42, 20, 62, D["obs"], r=6, sw=3)
        for y in (52, 68, 84):
            c.line(56, y, 72, y + 4, D["obs_l"], w=2)
        crack(c, [(60, 60), (64, 70), (61, 80)], D["ember"], 2.0)
        # pennants: one per tier, devil red
        for i in range(tier):
            y = 52 + i * 14
            side = -1 if i % 2 == 0 else 1
            x0 = 54 if side < 0 else 74
            c.poly([(x0, y), (x0 + side * 30, y + 5), (x0 + side * 22, y + 9), (x0 + side * 28, y + 13), (x0, y + 12)], D["hell"], sw=2.4)
            c.line(x0 + side * 4, y + 4, x0 + side * 20, y + 7, D["hell_l"], w=1.6)
        # horned mask (top kept 6+ units below the canvas edge so the horn tips are not cut)
        horns(c, 64, 30, 18 + 3 * tier, 15, tier)
        c.path("M44 22 Q64 12 84 22 L80 42 Q64 54 48 42 Z", D["bas"], sw=3)
        c.line(48, 28, 80, 28, light(D["bas"], .25), w=1.8)
        for ex in (55, 73):
            c.glow(ex, 33, 8, D["ember"], 0.55)
            c.poly([(ex - 6, 30), (ex + 6, 30), (ex, 36)], D["ember_l"], sw=1.6)
        c.line(56, 44, 72, 44, D["obs_d"], w=3)
        plate(c, 64, 107, tier)
        return c
    return fn


for _t in (1, 2, 3):
    reg("DNDM/VEF/DevilWarTotem_%s" % TIER_NAME[_t], totem(_t))
