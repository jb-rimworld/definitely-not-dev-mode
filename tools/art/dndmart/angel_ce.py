"""Area "AngelCE" (Combat Extended): Angel's Quartermaster Mk. I-III (1x1).
Textures land in Common/Textures/Things/DNDM/Angel/CE/. Design units: 128 per cell.
A marble ammunition crate with gold clasps and a halo-topped audit stamp. Nine rounds sit in the open crate; one row per tier is drawn as an
empty outline (taken "for audit")."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, OUT, light, dark, halo, aplate, marble
from .kit import TIER_NAME
from .reg import reg


def round_(c, x, y, ghost):
    if ghost:
        c.raw('<rect x="%.1f" y="%.1f" width="9" height="20" rx="3" fill="none" stroke="%s" stroke-width="2" stroke-dasharray="3 2.5"/>' % (x - 4.5, y - 4, A["storm"]))
        return
    c.rect(x - 4.5, y, 9, 15, A["gold"], r=2, sw=2, hl=False)
    c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (x - 4.5, y, x, y - 11, x + 4.5, y), A["gold_d"], sw=2)


def quartermaster(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.ellipse(64, 116, 44, 9, A["mar_d"], sw=3, hl=False)
        # crate body
        c.rect(18, 66, 92, 46, A["mar"], r=6, sw=3.2)
        c.rect(18, 66, 92, 10, A["mar_d"], r=4, sw=0, hl=False, sh=False)
        # open interior with three rows of rounds, the last `tier` rows (from the right) empty
        c.rect(24, 52, 80, 22, dark(A["mar_d"], .15), r=4, sw=2.6, hl=False, sh=False)
        cols = [38, 64, 90]
        for ci, x in enumerate(cols):
            ghost = ci >= 3 - tier
            round_(c, x, 58, ghost)
        # gold clasps and a vein
        for x in (30, 92):
            c.rect(x, 80, 8, 24, A["gold"], r=2, sw=2.2, hl=False)
            c.circle(x + 4, 92, 2.4, A["gold_d"], sw=1, hl=False, sh=False)
        c.pline([(56, 82), (60, 92), (55, 102)], A["vein"], 1.3)
        # the audit stamp (a gold seal on a small marble handle)
        c.rect(98, 32, 9, 22, A["mar_l"], r=3, sw=2.4, hl=False)
        c.rect(93, 52, 19, 8, A["gold"], r=3, sw=2.6, hl=False)
        halo(c, 64, 26, 17, tier)
        aplate(c, 64, 122, tier, h=11)
        return c
    return fn


for _t in (1, 2, 3):
    reg("Things/DNDM/Angel/CE/Quartermaster_%s" % TIER_NAME[_t], quartermaster(_t))
