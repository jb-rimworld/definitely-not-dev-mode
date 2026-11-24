"""Area "Androids" (Vanilla Races Expanded - Android): Devil's Android Bay (1x1).
Texture lands in Common/Textures/DNDM/Androids/ (texPath DNDM/Androids/...). Design units: 128 per cell."""
from .kit import *  # noqa: F401,F403
from .kit import D, OUT, light, dark, Canvas, horns, sigil, glowdot, vents, rivets
from .reg import reg

NEUTRO, NEUTRO_L = "#6fd3c4", "#c4f5ec"  # neutroamine teal


# ---------------------------------------------------------------- Devil's Android Bay (1x1): charging cradle with a reactor heart
@lambda f: reg("DNDM/Androids/DevilAndroidBay", f)
def bay(view, cells, masked):
    c = Canvas(1, 1)
    c.rect(10, 92, 108, 28, D["bas_d"], r=9, sw=3)
    # cradle arch
    c.path("M22 100 L22 46 Q22 16 64 16 Q106 16 106 46 L106 100 L90 100 L90 48 Q90 32 64 32 Q38 32 38 48 L38 100 Z", D["obs"], sw=3)
    c.line(28, 96, 28, 50, light(D["obs"], .3), w=2)
    # reactor heart in the middle
    c.glow(64, 66, 34, NEUTRO, 0.35)
    c.circle(64, 66, 20, D["obs_d"], sw=2.8)
    c.path("M64 78 C50 68 50 56 58 54 C62 53 64 57 64 59 C64 57 66 53 70 54 C78 56 78 68 64 78 Z", NEUTRO, sw=2.2)
    c.dot(59, 60, 2.4, NEUTRO_L)
    # drip line + charge bars
    c.line(64, 32, 64, 46, NEUTRO, w=3)
    for i in range(4):
        c.rect(44 + i * 11, 104, 8, 10, D["jade"] if i < 4 else D["obs_d"], r=2, sw=1.6, hl=False, sh=False)
    horns(c, 64, 20, 20, 22, 3)
    rivets(c, [(30, 100), (98, 100)], r=2.4)
    return c
