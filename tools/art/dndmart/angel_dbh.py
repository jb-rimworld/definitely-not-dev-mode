"""Area "AngelDBH" (Dubs Bad Hygiene): Angel's Leaky Pipe Mk. I-III (1x1).
Textures land in Common/Textures/Things/DNDM/Angel/DBH/. Design units: 128 per cell.
A holy brass pipe on a marble plinth that leaks sky-blue water on purpose: one drip per tier, a growing puddle, a halo (Mk. III: two)."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, OUT, light, dark, halo, aplate, pedestal
from .kit import TIER_NAME
from .reg import reg


def drop(c, x, y, s, col=None):
    col = col or A["sky"]
    c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f A%.1f %.1f 0 1 1 %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (
        x, y - s * 1.1, x + s * 0.55, y - s * 0.2, x + s * 0.5, y + s * 0.2, s * 0.5, s * 0.5, x - s * 0.5, y + s * 0.2,
        x - s * 0.55, y - s * 0.2, x, y - s * 1.1), col, sw=2.0)
    c.dot(x - s * 0.15, y + s * 0.08, s * 0.14, A["sky_l"])


def leaky(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.ellipse(64, 116, 40, 9, A["mar_d"], sw=3, hl=False)
        pedestal(c, 64, 96, 30, apron=10, sw=3)
        # puddle on the plinth, bigger with the tier
        c.glow(89, 100, 18 + 6 * tier, A["sky"], 0.35)
        c.ellipse(89, 101, 8 + 4 * tier, 3.5 + tier, A["sky_l"], sw=1.6, hl=False, sh=False)
        # riser and elbow
        c.rect(40, 54, 13, 44, A["gold"], r=3, sw=3)
        c.rect(36, 66, 21, 7, A["gold_d"], r=2, sw=2.2, hl=False)           # flange
        c.rect(36, 88, 21, 7, A["gold_d"], r=2, sw=2.2, hl=False)
        c.rect(40, 44, 54, 13, A["gold"], r=5, sw=3)
        c.rect(83, 44, 13, 22, A["gold"], r=3, sw=3)                          # nozzle
        c.rect(80, 62, 19, 6, A["gold_d"], r=2, sw=2, hl=False)
        c.circle(46, 50, 3.2, A["gold_l"], sw=1.2, hl=False, sh=False)
        # the leak: a crack of light on the elbow and one drop per tier
        c.pline([(62, 46), (65, 52), (61, 55)], dark(A["sky_d"], .3), 3.0)
        c.pline([(62, 46), (65, 52), (61, 55)], A["sky_l"], 1.6)
        for i in range(tier):
            drop(c, 89.5, 80 + i * 11, 6.2 - i * 0.6)
        halo(c, 64, 22, 18, tier)
        aplate(c, 40, 117, tier, h=12)
        return c
    return fn


for _t in (1, 2, 3):
    reg("Things/DNDM/Angel/DBH/LeakyPipe_%s" % TIER_NAME[_t], leaky(_t))
