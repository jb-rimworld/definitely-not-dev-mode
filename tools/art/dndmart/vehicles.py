"""Area "Vehicles" (Vehicle Framework): Devil's Motor Pool (2x2).
Texture lands in Common/Textures/DNDM/Vehicles/ (texPath DNDM/Vehicles/...). Design units: 128 per cell."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, OUT, light, dark, Canvas, horns, sigil, glowdot, rivets, flame
from .reg import reg


def wrench(c, x1, y1, x2, y2, w=8):
    c.line(x1, y1, x2, y2, OUT, w=w + 4)
    c.line(x1, y1, x2, y2, D["brass"], w=w)
    a = math.atan2(y2 - y1, x2 - x1)
    hx, hy = x2 + math.cos(a) * 6, y2 + math.sin(a) * 6
    c.circle(hx, hy, w * 1.4, D["brass"], sw=2.6)
    c.circle(hx + math.cos(a) * w * 0.8, hy + math.sin(a) * w * 0.8, w * 0.7, D["bas_d"], sw=0, hl=False, sh=False)


# ---------------------------------------------------------------- Devil's Motor Pool (2x2): fuel pump + tool rack on a workshop pad
@lambda f: reg("DNDM/Vehicles/DevilMotorPool", f, cells=(2, 2))
def pool(view, cells, masked):
    c = Canvas(2, 2)
    # pad with hazard stripes
    c.rect(10, 120, 236, 124, D["bas_d"], r=14, sw=3.4)
    for i in range(8):
        x = 24 + i * 26
        c.poly([(x, 230), (x + 12, 230), (x + 24, 216), (x + 12, 216)], D["sun"] if i % 2 == 0 else D["obs_d"], sw=0)
    # fuel pump (left)
    c.rect(30, 40, 84, 150, D["hell"], r=14, sw=3.4)
    c.rect(42, 56, 60, 40, D["obs_d"], r=6, sw=2.6, hl=False)
    c.raw('<path d="M72 76 C64 64 50 64 50 76 C50 88 64 88 72 76 C80 64 94 64 94 76 C94 88 80 88 72 76 Z" fill="none" stroke="%s" stroke-width="4.4"/>' % D["ember_l"])
    c.glow(72, 76, 30, D["ember"], 0.3)
    flame(c, 72, 140, 28, D["ember"], D["sun"])
    horns(c, 72, 42, 26, 24, 3)
    # hose to the nozzle
    c.raw('<path d="M114 120 C140 120 140 170 160 170" fill="none" stroke="%s" stroke-width="9"/>' % OUT)
    c.raw('<path d="M114 120 C140 120 140 170 160 170" fill="none" stroke="%s" stroke-width="5"/>' % D["obs_l"])
    c.rect(156, 160, 26, 18, D["brass_d"], r=4, sw=2.4)
    # tool board (right) with two wrenches
    c.rect(148, 28, 88, 116, D["bas"], r=10, sw=3.2)
    c.rect(156, 36, 72, 100, D["obs"], r=6, sw=2.2, hl=False)
    wrench(c, 168, 126, 208, 56, 6)
    wrench(c, 220, 126, 180, 56, 6)
    sigil(c, 192, 98, 12, D["ember"], D["obs_d"])
    # a tyre leaning on the pump
    c.circle(124, 200, 26, D["obs_d"], sw=3.2)
    c.circle(124, 200, 13, D["bas_l"], sw=2.4)
    c.circle(124, 200, 5, D["brass"], sw=1.6, hl=False, sh=False)
    rivets(c, [(20, 130), (236, 130)], r=2.6)
    return c
