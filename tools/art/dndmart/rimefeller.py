"""Area "Rimefeller": Devil's Wellhead (2x2, crude) and Devil's Fuel Tank (2x2, chemfuel).
Textures land in Common/Textures/DNDM/Rimefeller/ (texPath DNDM/Rimefeller/...). Design units: 128 per cell."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, OUT, light, dark, Canvas, horns, sigil, glowdot, rivets, flame
from .reg import reg

CRUDE, CRUDE_L = "#2a2320", "#5b4a3f"
CHEM, CHEM_L = "#d98a2e", "#f5c46a"


def gauge(c, x, y, r):
    """always-full gauge: needle at the stop"""
    c.circle(x, y, r, D["bone"], sw=3)
    c.raw('<path d="M%.1f %.1f A%.1f %.1f 0 0 1 %.1f %.1f" fill="none" stroke="%s" stroke-width="4"/>' % (x - r * 0.72, y + 3, r * 0.72, r * 0.72, x + r * 0.72, y + 3, D["hell"]))
    c.line(x, y + 3, x + r * 0.62, y - r * 0.4, OUT, w=3)
    c.dot(x, y + 3, 3, OUT)


# ---------------------------------------------------------------- Devil's Wellhead (2x2): horned pump jack over a black pool
@lambda f: reg("DNDM/Rimefeller/DevilWellhead", f, cells=(2, 2))
def wellhead(view, cells, masked):
    c = Canvas(2, 2)
    # pad + oil pool
    c.rect(14, 150, 228, 92, D["bas_d"], r=16, sw=3.4)
    c.ellipse(128, 200, 86, 28, CRUDE, sw=3)
    c.raw('<path d="M66 196 Q96 186 126 194" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % CRUDE_L)
    c.glow(128, 200, 60, D["ember"], 0.18)
    # A-frame
    c.poly([(84, 196), (104, 70), (116, 70), (102, 196)], D["obs"], sw=3)
    c.poly([(172, 196), (152, 70), (140, 70), (154, 196)], D["obs"], sw=3)
    c.line(96, 150, 160, 150, D["brass_d"], w=4)
    # walking beam with a horse head (horned)
    c.raw('<g transform="rotate(-10 128 70)">')
    c.rect(30, 60, 200, 22, D["bas"], r=8, sw=3)
    c.path("M30 52 Q8 70 30 100 L42 100 L42 52 Z", D["hell"], sw=3)
    horns(c, 34, 54, 20, 7, 3)
    c.rect(200, 52, 36, 40, D["obs_d"], r=6, sw=3)
    c.raw('</g>')
    c.circle(128, 70, 10, D["brass"], sw=2.6)
    # polished rod into the well
    c.line(34, 104, 34, 186, D["bone_d"], w=4)
    c.rect(22, 180, 26, 18, D["brass_d"], r=4, sw=2.4)
    # sign: the devil's mark + full gauge
    sigil(c, 196, 186, 18, D["ember"], D["obs_d"])
    gauge(c, 64, 222, 13)
    rivets(c, [(24, 160), (232, 160), (24, 232), (232, 232)], r=2.6)
    return c


# ---------------------------------------------------------------- Devil's Fuel Tank (2x2): squat chemfuel drum with a flame window
@lambda f: reg("DNDM/Rimefeller/DevilFuelTank", f, cells=(2, 2))
def fueltank(view, cells, masked):
    c = Canvas(2, 2)
    cx, cy = 128, 124
    c.ellipse(cx, 228, 110, 16, D["bas_d"], sw=0, hl=False, sh=False)
    for x in (40, 216):
        c.rect(x - 14, 160, 28, 74, D["obs"], r=6, sw=3)
    # drum lying on its side
    c.rect(18, 54, 220, 150, D["bas"], r=60, sw=3.6)
    c.rect(18, 54, 220, 30, light(D["bas"], .1), r=28, sw=0, hl=False, sh=False)
    for x in (70, 186):
        c.line(x, 58, x, 200, D["brass_d"], w=5)
        rivets(c, [(x, 64 + k * 22) for k in range(7)], r=2.2)
    # fuel window
    c.rect(86, 92, 84, 76, D["obs_d"], r=14, sw=2.8, hl=False)
    c.rect(90, 110, 76, 54, CHEM, r=10, sw=0, hl=False, sh=False)
    c.raw('<path d="M90 112 Q109 104 128 112 T166 112" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % CHEM_L)
    c.glow(128, 136, 50, CHEM, 0.35)
    flame(c, 128, 158, 30, D["ember"], D["sun"])
    # filler cap with horns
    c.rect(116, 36, 24, 22, D["brass"], r=5, sw=2.6)
    horns(c, 128, 40, 26, 22, 3)
    gauge(c, 208, 92, 14)
    return c
