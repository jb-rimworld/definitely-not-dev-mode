"""Area "VPE" (Vanilla Psycasts Expanded): Devil's Psycaster Shrine Mk. I-III (1x1).
Textures land in Common/Textures/DNDM/VPE/ (texPath DNDM/VPE/...). Design units: 128 per cell.
Deliberately not the Royalty Psylink Font look (that is a violet basin): this is an upright obelisk with an open book of casts."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, Canvas, horns, sigil, glowdot, plate, plinth, crack
from .reg import reg

PSY, PSY_L = "#4fc3d9", "#b6f0fa"  # psycast cyan (VPE's colour), the violet stays with the Royalty font


def shrine(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.ellipse(64, 115, 40, 10, D["bas_d"], sw=3)
        plinth(c, 64, 100, 32, D["bas"], apron=10, sw=3)
        # orbiting psy rings, one per tier
        for i in range(tier):
            rx, ry = 34 + i * 8, 9 + i * 2
            c.raw('<ellipse cx="64" cy="%d" rx="%d" ry="%d" fill="none" stroke="%s" stroke-width="2.6" stroke-dasharray="10 5"/>' % (60 - i * 10, rx, ry, PSY_L))
        c.glow(64, 46, 40 + 6 * tier, PSY, 0.32)
        # obelisk
        c.poly([(52, 96), (76, 96), (72, 30), (64, 20), (56, 30)], D["obs"], sw=3)
        c.line(58, 92, 60, 32, light(D["obs"], .3), w=2)
        crack(c, [(64, 40), (61, 52), (66, 62), (62, 74)], PSY, 2.0)
        # open book of casts on the plinth
        c.path("M34 98 Q48 90 63 96 L63 108 Q48 102 34 108 Z", D["bone"], sw=2.4)
        c.path("M94 98 Q80 90 65 96 L65 108 Q80 102 94 108 Z", D["bone"], sw=2.4)
        for k in range(3):
            c.line(39, 100 + k * 3, 58, 98 + k * 3, D["bone_d"], w=1.2)
            c.line(70, 98 + k * 3, 89, 100 + k * 3, D["bone_d"], w=1.2)
        # third eye at the top, horns
        horns(c, 64, 26, 14 + 2 * tier, 9, tier)
        c.ellipse(64, 36, 7, 4.5, PSY_L, sw=1.8, hl=False, sh=False)
        c.dot(64, 36, 2.2, OUT)
        plate(c, 64, 116, tier, h=11)
        return c
    return fn


for _t in (1, 2, 3):
    reg("DNDM/VPE/DevilPsycasterShrine_%s" % TIER_NAME[_t], shrine(_t))
