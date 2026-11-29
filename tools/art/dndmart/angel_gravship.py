"""Angel's Gravship (Odyssey, 2.1): Gravity Snag Mk. I-III.
1x1, Graphic_Single, textures under Common/Textures/Things/DNDM/Angel/Gravship/."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, TIER, OUT, light, dark, aplate, halo, wings, orb, marble, pedestal, seam
from .reg import reg

BASE = "Things/DNDM/Angel/Gravship/"
R = {1: "MkI", 2: "MkII", 3: "MkIII"}


def snag(tier):
    """a golden grapple hook driven into a marble anchor block, its chain pulled taut by a sky-blue gravity well; more prongs per tier"""
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        # gravity well under the block: concentric storm rings
        for k, r in enumerate((44, 34, 24)):
            c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="2.2" stroke-opacity="%.2f"/>' % (
                cx, W * 0.80, r, r * 0.3, A["storm_d"] if k % 2 else A["sky_d"], 0.5 + 0.15 * k))
        # marble anchor block
        marble(c, cx - 26, W * 0.58, 52, W * 0.26, r=6, veins=2, seed=tier)
        # chain from the block up to the hook
        for k in range(4):
            y = W * 0.56 - k * 9
            c.raw('<ellipse cx="%.1f" cy="%.1f" rx="4" ry="6" fill="none" stroke="%s" stroke-width="4.6"/>' % (cx, y, OUT))
            c.raw('<ellipse cx="%.1f" cy="%.1f" rx="4" ry="6" fill="none" stroke="%s" stroke-width="2.4"/>' % (cx, y, A["gold_d"] if k % 2 else A["gold"]))
        # grapple: shaft and prongs (2 / 3 / 4 hooks), hooked into the ground of the block
        top = W * 0.18
        c.rect(cx - 4, top, 8, W * 0.12, A["gold"], r=3, sw=2.4)
        n = tier + 1
        for i in range(n):
            a = math.pi * (0.15 + 0.7 * (i / max(1, n - 1)))
            ex, ey = cx + math.cos(a) * -26, top + W * 0.10 + math.sin(a) * 4
            c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="7"/>' % (cx, top + 6, (cx + ex) / 2, top - 6, ex, ey, OUT))
            c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="3.6"/>' % (cx, top + 6, (cx + ex) / 2, top - 6, ex, ey, A["gold"]))
            c.poly([(ex - 3, ey - 2), (ex + 3, ey - 2), (ex, ey + 6)], A["gold_l"], sw=1.6, hl=False)
        orb(c, cx, top - 2, 5)
        if tier >= 2:
            wings(c, cx, W * 0.66, 22, 28, tier)
        halo(c, cx, W * 0.07, 12, tier)
        aplate(c, cx, W - 10, tier, h=13)
        return c
    return fn


for t in (1, 2, 3):
    reg(BASE + "GravitySnag_" + R[t], snag(t))
