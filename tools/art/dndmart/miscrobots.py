"""Area "MiscRobots" (Misc. Robots): Devil's Robot Station.
Texture lands in Common/Textures/DNDM/MiscRobots/ (texPath DNDM/MiscRobots/...). Design units: 128 per cell."""
from .kit import *  # noqa: F401,F403
from .kit import D, OUT, light, dark, Canvas, horns, sigil, glowdot, vents, rivets
from .reg import reg


# ---------------------------------------------------------------- Devil's Robot Station (1x1): charging pylon with horns and a wrench
@lambda f: reg("DNDM/MiscRobots/DevilRobotStation", f)
def station(view, cells, masked):
    c = Canvas(1, 1)
    # charging pad
    c.rect(10, 84, 108, 34, D["bas_d"], r=10, sw=3)
    c.rect(16, 88, 96, 24, D["bas"], r=7, sw=2.4)
    for x in (28, 46, 64, 82, 100):
        c.line(x, 92, x, 108, D["ember_d"], w=2)
    c.glow(64, 100, 40, D["ember"], 0.22)
    # pylon
    c.rect(38, 26, 52, 66, D["obs"], r=10, sw=3.2)
    c.line(44, 34, 44, 84, light(D["obs"], .3), w=2)
    vents(c, 46, 66, 36, 16, 4)
    # screen with the mark
    c.rect(46, 36, 36, 26, D["obs_d"], r=5, sw=2.4, hl=False)
    sigil(c, 64, 51, 9, D["ember"])
    # horns on top + antenna spark
    horns(c, 64, 28, 22, 18, 3)
    c.line(64, 26, 64, 10, D["brass_d"], w=3.2)
    glowdot(c, 64, 9, 4.2, D["ember_l"])
    # wrench leaning on the right side
    c.line(98, 86, 110, 40, OUT, w=9)
    c.line(98, 86, 110, 40, D["brass"], w=5)
    c.path("M104 40 C102 30 114 26 118 32 L112 36 L114 42 L120 40 C121 48 112 50 106 46 Z", D["brass"], sw=2.4)
    rivets(c, [(42, 30), (86, 30), (42, 88), (86, 88)], r=2.4)
    return c
