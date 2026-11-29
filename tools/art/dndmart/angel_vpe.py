"""Area "AngelVPE" (Vanilla Psycasts Expanded): Angel's Psychic Censor Mk. I-III (1x1).
Textures land in Common/Textures/Things/DNDM/Angel/VPE/. Design units: 128 per cell.
A marble slab with a lilac psychic eye that the Angels have crossed out: one black censor bar per tier, a halo, tiny heat flames at the foot."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, OUT, light, dark, halo, aplate, marble
from .kit import TIER_NAME
from .reg import reg

PSY, PSY_L = "#4fc3d9", "#b6f0fa"   # VPE's psycast cyan, the same colour as the Devil's shrine; the Angels' own sky-blue stays on the halo


def censor(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.ellipse(64, 116, 36, 8, A["mar_d"], sw=3, hl=False)
        marble(c, 28, 50, 72, 62, r=8, sw=3.2, veins=2, seed=tier + 2)
        c.rect(24, 104, 80, 10, A["mar_d"], r=4, sw=3, hl=False)
        # the psychic eye
        c.glow(64, 78, 28, PSY, 0.3)
        c.path("M36 78 Q64 52 92 78 Q64 104 36 78 Z", A["mar_l"], sw=2.6)
        c.circle(64, 78, 11, PSY, sw=2.2, hl=False)
        c.circle(64, 78, 5, OUT, sw=0, hl=False, sh=False)
        c.dot(60, 74, 2.6, PSY_L)
        # censor bars across it
        for i in range(tier):
            y = 66 + i * 10 - (tier - 1) * 3
            c.rect(30, y, 68, 7.5, "#2b2630", r=1.5, sw=2.2, hl=False, sh=False)
        # heat: little flames growing with the tier at the foot of the slab
        for i in range(tier):
            fx = 64 + (i - (tier - 1) / 2) * 16
            c.path("M%.1f 112 Q%.1f 102 %.1f 92 Q%.1f 102 %.1f 112 Z" % (fx - 5, fx - 6, fx, fx + 6, fx + 5), "#f0a050", sw=1.8)
            c.path("M%.1f 112 Q%.1f 106 %.1f 100 Q%.1f 106 %.1f 112 Z" % (fx - 2.5, fx - 3, fx, fx + 3, fx + 2.5), "#ffe49a", sw=0)
        halo(c, 64, 28, 18, tier)
        aplate(c, 64, 122, tier, h=11)
        return c
    return fn


for _t in (1, 2, 3):
    reg("Things/DNDM/Angel/VPE/Censor_%s" % TIER_NAME[_t], censor(_t))
