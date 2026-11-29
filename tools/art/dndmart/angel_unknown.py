"""Area AngelUnknown (Anomaly, Angel's side): Void Lure, Containment Breach, Mk. I-III each (1x1).
Textures: Common/Textures/Things/DNDM/Angel/Unknown/<Family>_Mk<I|II|III>.png (Graphic_Single, not rotatable)."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, OUT, light, dark, mix, pedestal, halo, wings, orb, aplate, seam, stars, marble
from .reg import reg

ROMAN = {1: "MkI", 2: "MkII", 3: "MkIII"}
P = "Things/DNDM/Angel/Unknown/"
VOID = "#2a1f3d"
VOID_L = "#5b3f86"


# ================================================================ Void Lure: a holy lantern that holds a piece of the void and rings for it
def lure(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        wings(c, cx, 70, 30, 20, tier)
        pedestal(c, cx, 96, 40, A["mar"], apron=10, sw=3)
        # lantern frame (gold) on the pedestal
        c.rect(cx - 22, 82, 44, 10, A["gold_d"], r=3, sw=2.6, hl=False)
        c.rect(cx - 20, 36, 40, 48, mix(A["mar_l"], A["sky_l"], .4), r=10, sw=3, hl=False, sh=False)
        # the void inside: dark orb with a lilac ring, tendrils reaching out of the glass
        c.glow(cx, 60, 30, VOID_L, 0.45)
        c.circle(cx, 60, 13, VOID, sw=2.4, hl=False, sh=False)
        c.raw('<ellipse cx="%.1f" cy="60" rx="16" ry="5" fill="none" stroke="%s" stroke-width="2" transform="rotate(-18 %.1f 60)"/>' % (cx, A["lilac"], cx))
        c.dot(cx - 4, 56, 2.6, A["lilac"])
        for k in range(tier + 1):
            a = -0.9 + k * (1.8 / max(1, tier))
            x0, y0 = cx + 18 * math.cos(a + math.pi), 60 + 22 * math.sin(a)
            c.pline([(cx + 8 * math.cos(a + math.pi), 60 + 8 * math.sin(a)), (x0, y0), (x0 - 6 * math.cos(a), y0 + 7)], VOID_L, 2.4)
        for x in (cx - 20, cx + 20):
            c.line(x, 38, x, 82, A["gold"], w=3)
        # roof + little bell on top
        c.poly([(cx - 26, 38), (cx, 22), (cx + 26, 38)], A["gold"], sw=3)
        c.path("M%.1f 22 Q%.1f 8 %.1f 22 Z" % (cx - 7, cx, cx + 7), A["gold_l"], sw=2.2)
        halo(c, cx, 8, 15, tier, sw=1.8)
        aplate(c, cx, 116, tier, h=12)
        return c
    return fn


# ================================================================ Containment Breach: a marble stele with a broken golden chain and a glowing crack
def breach(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        pedestal(c, cx, 98, 38, A["mar"], apron=9, sw=3)
        marble(c, cx - 26, 22, 52, 70, r=12, sw=3, veins=2, seed=tier)
        # crack, longer and brighter with the tier
        pts = [(cx + 2, 26), (cx - 6, 40), (cx + 5, 52), (cx - 4, 66), (cx + 6, 80)][: 2 + tier]
        seam(c, pts, VOID_L if tier < 3 else A["lilac"], w=2.4)
        # broken chain across the stele: links on the left, a snapped link on the right
        for i, (x, y) in enumerate(((cx - 44, 64), (cx - 32, 60), (cx - 20, 57))):
            c.raw('<ellipse cx="%.1f" cy="%.1f" rx="7" ry="4.2" fill="none" stroke="%s" stroke-width="5" transform="rotate(-15 %.1f %.1f)"/>' % (x, y, OUT, x, y))
            c.raw('<ellipse cx="%.1f" cy="%.1f" rx="7" ry="4.2" fill="none" stroke="%s" stroke-width="2.6" transform="rotate(-15 %.1f %.1f)"/>' % (x, y, A["gold"], x, y))
        for (x, y) in ((cx + 24, 54), (cx + 36, 58)):
            c.raw('<path d="M%.1f %.1f a7 4.2 0 1 1 6 4" fill="none" stroke="%s" stroke-width="5"/>' % (x - 6, y, OUT))
            c.raw('<path d="M%.1f %.1f a7 4.2 0 1 1 6 4" fill="none" stroke="%s" stroke-width="2.6"/>' % (x - 6, y, A["gold"]))
        c.glow(cx, 52, 26, A["lilac"], 0.25)
        halo(c, cx, 14, 16, tier, sw=1.8)
        aplate(c, cx, 116, tier, h=12)
        return c
    return fn


for t in (1, 2, 3):
    reg(P + "VoidLure_" + ROMAN[t], lure(t), cells=(1, 1))
    reg(P + "Breach_" + ROMAN[t], breach(t), cells=(1, 1))
