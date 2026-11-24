"""Area "DBH" (Dubs Bad Hygiene): Devil's Water Tower (2x2), Devil's Hygiene Aura Mk. I-III (1x1).
Textures land in Common/Textures/DNDM/DBH/ (texPath DNDM/DBH/...). Design units: 128 per cell."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, Canvas, horns, sigil, glowdot, plate, plinth, rivets, crack
from .reg import reg

WATER, WATER_L, WATER_D = "#4fa9d6", "#a6dcf2", "#2a6f9a"


def drop(c, x, y, s, col=WATER, sw=2.4):
    """water drop, tip up, centre of the round part at (x, y), radius s"""
    d = "M%.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f A%.1f %.1f 0 1 1 %.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f Z" % (
        x, y - s * 2.0, x + s * 0.2, y - s * 1.4, x + s * 0.9, y - s * 0.9, x + s * 0.95, y - s * 0.2,
        s, s, x - s * 0.95, y - s * 0.2, x - s * 0.9, y - s * 0.9, x - s * 0.2, y - s * 1.4, x, y - s * 2.0)
    c.path(d, col, sw=sw, m=None)
    c.dot(x - s * 0.35, y - s * 0.25, s * 0.28, WATER_L)


# ---------------------------------------------------------------- Devil's Water Tower (2x2): a horned water tower on four legs
@lambda f: reg("DNDM/DBH/DevilWaterTower", f, cells=(2, 2))
def tower(view, cells, masked):
    c = Canvas(2, 2)
    cx = 128
    # legs + cross braces
    for x in (52, 204):
        c.rect(x - 9, 120, 18, 124, D["obs"], r=4, sw=3)
    for x in (92, 164):
        c.rect(x - 7, 130, 14, 110, dark(D["obs"], .15), r=3, sw=2.6)
    c.line(52, 150, 204, 226, D["brass_d"], w=4)
    c.line(204, 150, 52, 226, D["brass_d"], w=4)
    c.ellipse(cx, 240, 98, 10, D["bas_d"], sw=2.6, hl=False, sh=False)
    # pipe down into the plumbing
    c.rect(cx - 10, 150, 20, 92, D["brass_d"], r=4, sw=2.6)
    c.rect(cx - 16, 226, 32, 14, D["brass"], r=4, sw=2.4)
    # tank: obsidian drum with a water window
    c.rect(28, 40, 200, 104, D["bas"], r=26, sw=3.6)
    c.ellipse(cx, 44, 100, 22, light(D["bas"], .12), sw=3.2)
    c.rect(44, 60, 168, 64, D["obs_d"], r=14, sw=2.6, hl=False)
    c.rect(48, 78, 160, 42, WATER_D, r=10, sw=0, hl=False, sh=False)
    c.raw('<path d="M48 82 Q68 72 88 82 T128 82 T168 82 T208 82 L208 120 L48 120 Z" fill="%s"/>' % WATER)
    c.raw('<path d="M52 82 Q68 75 84 81" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % WATER_L)
    c.glow(cx, 100, 70, WATER, 0.22)
    # bands + rivets
    for y in (58, 128):
        c.line(32, y, 224, y, D["brass_d"], w=4)
    rivets(c, [(40 + i * 22, 58) for i in range(9)] + [(40 + i * 22, 128) for i in range(9)], r=2.4)
    # the devil's mark on the tank + horns on the roof
    sigil(c, cx, 100, 18, D["ember"], None)
    horns(c, cx, 30, 34, 44, 3)
    # hot-water ember vent on the side
    c.rect(214, 70, 20, 40, D["hell_d"], r=6, sw=2.6)
    c.glow(224, 90, 18, D["ember"], 0.5)
    c.line(224, 78, 224, 102, D["ember"], w=3)
    # overflow drop: it never runs dry
    drop(c, 22, 200, 9)
    return c


# ---------------------------------------------------------------- Devil's Hygiene Aura Mk. I-III (1x1): a horned basin fountain
def aura(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.ellipse(64, 114, 40, 10, D["bas_d"], sw=3)
        plinth(c, 64, 96, 34, D["bas"], apron=10, sw=3)
        # basin
        c.ellipse(64, 84, 36, 12, D["obs"], sw=3)
        c.ellipse(64, 83, 30, 8, WATER, sw=2, hl=False, sh=False)
        c.raw('<path d="M42 82 Q53 78 64 82" fill="none" stroke="%s" stroke-width="2.4" stroke-linecap="round"/>' % WATER_L)
        # column + bowl
        c.rect(56, 50, 16, 32, D["obs"], r=4, sw=2.8)
        c.ellipse(64, 50, 24, 8, D["bas"], sw=2.8)
        # water arcs, one more per tier
        for i in range(tier):
            s = 14 + i * 8
            for side in (-1, 1):
                c.raw('<path d="M64 44 Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="3.2" stroke-linecap="round"/>' % (
                    64 + side * s, 30 - i * 4, 64 + side * (s + 6), 80, WATER))
        c.glow(64, 40, 30 + tier * 6, WATER, 0.3)
        # the drop on top, horned
        drop(c, 64, 30, 8 + tier)
        horns(c, 64, 22, 13 + 2 * tier, 10, tier)
        plate(c, 64, 106, tier, h=13)
        return c
    return fn


for _t in (1, 2, 3):
    reg("DNDM/DBH/DevilHygieneAura_%s" % TIER_NAME[_t], aura(_t))
