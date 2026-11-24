"""Area "Rimatomics": Devil's Reactor Warden (2x2).
Texture lands in Common/Textures/DNDM/Rimatomics/ (texPath DNDM/Rimatomics/...). Design units: 128 per cell."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, OUT, light, dark, Canvas, horns, sigil, glowdot, vents, rivets
from .reg import reg

RAD, RAD_L = "#8fd14f", "#d6f59a"  # reactor green


# ---------------------------------------------------------------- Devil's Reactor Warden (2x2): control desk with a caged core and a cold thermometer
@lambda f: reg("DNDM/Rimatomics/DevilReactorWarden", f, cells=(2, 2))
def warden(view, cells, masked):
    c = Canvas(2, 2)
    # floor slab
    c.rect(10, 140, 236, 104, D["bas_d"], r=16, sw=3.4)
    # desk
    c.rect(18, 150, 220, 70, D["bas"], r=12, sw=3.4)
    for i, col in enumerate((D["jade"], D["jade"], D["ember"], D["hell_l"], D["jade"])):
        c.circle(46 + i * 18, 196, 5, col, sw=1.8, hl=False, sh=False)
    vents(c, 150, 182, 74, 26, 6, D["ice"])
    # caged core: a glowing sphere held by horned claws
    cx, cy = 128, 82
    c.glow(cx, cy, 82, RAD, 0.3)
    c.circle(cx, cy, 52, D["obs_d"], sw=3.4)
    c.circle(cx, cy, 36, RAD, sw=2.6)
    c.circle(cx - 10, cy - 10, 10, RAD_L, sw=0, hl=False, sh=False)
    # trefoil
    for k in range(3):
        a = math.radians(-90 + k * 120)
        b1, b2 = a - math.radians(30), a + math.radians(30)
        c.path("M%.1f %.1f L%.1f %.1f A26 26 0 0 1 %.1f %.1f Z" % (cx, cy, cx + math.cos(b1) * 26, cy + math.sin(b1) * 26,
                                                                    cx + math.cos(b2) * 26, cy + math.sin(b2) * 26), D["obs_d"], sw=0)
    c.circle(cx, cy, 6, RAD, sw=2, hl=False, sh=False)
    # cage bars
    for k in range(6):
        a = math.radians(k * 60 + 30)
        c.line(cx + math.cos(a) * 40, cy + math.sin(a) * 40, cx + math.cos(a) * 54, cy + math.sin(a) * 54, D["brass"], w=5)
    horns(c, cx, 36, 40, 30, 3)
    # thermometer pinned at "cold"
    c.rect(212, 30, 22, 110, D["bone"], r=10, sw=3)
    c.rect(219, 40, 8, 86, D["obs_d"], r=4, sw=0, hl=False, sh=False)
    c.rect(219, 104, 8, 22, D["ice"], r=4, sw=0, hl=False, sh=False)
    c.circle(223, 134, 11, D["ice"], sw=2.6)
    for y in (52, 70, 88, 106):
        c.line(228, y, 233, y, OUT, w=2)
    # rod rack: three full rods
    for i in range(3):
        x = 32 + i * 16
        c.rect(x, 40, 10, 76, D["obs"], r=4, sw=2.4)
        c.rect(x + 2, 44, 6, 68, RAD, r=3, sw=0, hl=False, sh=False)
    sigil(c, 196, 168, 14, D["ember"], D["obs_d"])
    rivets(c, [(22, 232), (234, 232)], r=2.6)
    return c
