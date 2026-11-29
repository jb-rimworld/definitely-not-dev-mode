"""Angel's decay (2.1): Rust Halo, Blight Lamp, Spark Font and Wildness Whistle.
Same marble / gold language as the rest of the Angel's side, with the decay mark of each family (rust orange, sick green, bright sparks, feathers).
Paths: Things/DNDM/Angel/Decay/<Family>_Mk<I|II|III>."""
import math
import random
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, OUT, TIER, light, dark, mix, aplate, halo, wings, wing, orb, marble, pedestal, seam, star
from .reg import reg

P_ = "Things/DNDM/Angel/Decay/"
ROM = ["I", "II", "III"]
RUST, RUST_L, RUST_D = "#b5602e", "#d98a4a", "#7a3a1c"
BLIGHT, BLIGHT_L, BLIGHT_D = "#9aa83a", "#d3df6a", "#5f6a24"


# ---------------------------------------------------------------- Rust Halo: a halo that has seen weather, over a pedestal with a rusty orb
def rust(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        pedestal(c, 64, 90, 30, apron=12)
        # flakes lying around
        random.seed(10 + tier)
        for _ in range(3 + tier * 2):
            fx, fy = random.uniform(30, 98), random.uniform(98, 114)
            c.poly([(fx, fy), (fx + 6, fy - 2), (fx + 4, fy + 4)], RUST, sw=1.4, hl=False)
        # the orb
        c.circle(64, 66, 17, RUST, sw=3)
        c.circle(58, 60, 6, RUST_L, sw=0, hl=False, sh=False)
        for dx, dy, r in ((6, 8, 4), (-8, 9, 3), (9, -4, 3)):
            c.dot(64 + dx, 66 + dy, r, RUST_D)
        c.dot(63, 74, 3, A["verd"])
        # the halo: a rust-coloured ring with drips, one more ring per tier above Mk. I
        for k in range(1 if tier < 3 else 2):
            yy = 30 - k * 10
            rx = 28 - k * 6
            c.raw('<ellipse cx="64" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="9"/>' % (yy, rx, rx * 0.32, OUT))
            c.raw('<ellipse cx="64" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="6"/>' % (yy, rx, rx * 0.32, RUST))
            c.raw('<ellipse cx="64" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="1.8"/>' % (yy - 1, rx * 0.92, rx * 0.3, RUST_L))
        for dx in (-22, -9, 16, 26):
            ln = 8 + (dx * 7) % 9
            c.line(64 + dx, 34, 64 + dx, 34 + ln, RUST_D, w=3.2)
            c.dot(64 + dx, 36 + ln, 2.6, RUST)
        aplate(c, 64, 110, tier)
        return c
    return fn


# ---------------------------------------------------------------- Blight Lamp: a lamp post with a sick green bulb and wilted leaves
def blight(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        pedestal(c, 64, 100, 24, apron=10)
        c.rect(59, 40, 10, 62, A["mar"], r=4, sw=3)
        cx, cy = 64, 34
        c.glow(cx, cy, 36 + tier * 4, BLIGHT_L, 0.5)
        # bulb: a lantern cage around a sick glow
        c.circle(cx, cy, 18, BLIGHT_L, sw=3.2)
        c.circle(cx - 6, cy - 6, 5, "#f4f9c0", sw=0, hl=False, sh=False)
        for dx, dy, r in ((6, 6, 5), (-8, 7, 3.5), (8, -7, 3)):
            c.dot(cx + dx, cy + dy, r, BLIGHT_D)
        c.pline([(cx - 18, cy), (cx, cy + 6), (cx + 18, cy)], A["gold_d"], 2.4)
        c.rect(cx - 10, cy - 24, 20, 8, A["gold"], r=3, sw=2.6)
        # wilted leaves drooping from the post
        for side in (-1, 1):
            for k in range(tier):
                ly = 70 + k * 12
                lx = 64 + side * 4
                c.path("M%.1f %.1f q%.1f %.1f %.1f %.1f q-4 6 -12 2 q-6 -2 -%.1f -%.1f z" % (lx, ly, side * 14, 2, side * 20, 16 + k * 2, side * 8, 6),
                       "#6c7a3a", sw=2.2)
        # spores
        random.seed(20 + tier)
        for _ in range(4 + tier * 3):
            c.dot(random.uniform(20, 108), random.uniform(10, 70), random.uniform(1.4, 2.8), BLIGHT)
        aplate(c, 64, 114, tier)
        return c
    return fn


# ---------------------------------------------------------------- Spark Font: a marble basin with sparks instead of water
def spark(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        pedestal(c, 64, 88, 36, apron=14)
        c.ellipse(64, 76, 28, 14, A["mar_d"], sw=3, hl=False)
        c.ellipse(64, 74, 22, 10, "#2a3350", sw=0, hl=False, sh=False)
        c.glow(64, 66, 34 + tier * 5, A["sky_l"], 0.55)
        # bolts shooting up
        bolts = [[(64, 70), (58, 52), (66, 44), (60, 26), (66, 14)],
                 [(60, 70), (48, 58), (54, 48), (42, 36)],
                 [(68, 70), (80, 56), (74, 48), (88, 34)],
                 [(64, 70), (70, 56), (62, 46)],
                 [(62, 72), (38, 66), (30, 52)]]
        for pts in bolts[:1 + tier]:
            c.pline(pts, OUT, 6)
            c.pline(pts, A["gold_l"], 3)
            c.pline(pts, "#ffffff", 1.2)
        for sx, sy in ((30, 30), (96, 24), (104, 52), (24, 56))[:tier + 1]:
            star(c, sx, sy, 4.5, A["gold_l"], sw=1)
        halo(c, 64, 12, 12 + tier * 2, 1 if tier < 3 else 3)
        aplate(c, 64, 108, tier)
        return c
    return fn


# ---------------------------------------------------------------- Wildness Whistle: a gold whistle on a pedestal, sound waves, feathers
def wildness(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        pedestal(c, 64, 92, 30, apron=12)
        # whistle body
        c.rect(30, 52, 56, 22, A["gold"], r=10, sw=3.2)
        c.rect(78, 56, 24, 14, A["gold_d"], r=4, sw=3)
        c.rect(46, 44, 20, 12, A["gold_d"], r=4, sw=2.8)
        c.circle(52, 63, 5.5, OUT, sw=0, hl=False, sh=False)
        c.line(36, 58, 80, 58, A["gold_l"], w=2)
        # feathers hanging from the ring
        wing(c, 42, 54, 22, -1, tip=A["gold"] if tier == 3 else None)
        # sound waves: more arcs per tier, flung toward the wild
        for k in range(tier + 1):
            r = 12 + k * 9
            c.raw('<path d="M%.1f %.1f A%.1f %.1f 0 0 1 %.1f %.1f" fill="none" stroke="%s" stroke-width="3.2" stroke-linecap="round" opacity="%.2f"/>' % (
                104 + k * 2, 63 - r * 0.8, r, r, 104 + k * 2, 63 + r * 0.8, A["sky_d"], 1 - k * 0.18))
        halo(c, 64, 16, 14 + tier * 2, tier)
        aplate(c, 64, 110, tier)
        return c
    return fn


for t in (1, 2, 3):
    reg(P_ + "Rust_Mk" + ROM[t - 1], rust(t))
    reg(P_ + "Blight_Mk" + ROM[t - 1], blight(t))
    reg(P_ + "Spark_Mk" + ROM[t - 1], spark(t))
    reg(P_ + "Wildness_Mk" + ROM[t - 1], wildness(t))
