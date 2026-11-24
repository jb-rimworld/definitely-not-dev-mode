"""Floors: seamless 1024 px terrain textures (16 x 16 cells at 64 px; one tile = one cell, like vanilla tile floors)."""
import io, math, random
import numpy as np
import resvg_py
from PIL import Image
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, OUT, light, dark, mix, Canvas, sigil
from .reg import reg

N = 16          # cells per texture side
C = 128         # design units per cell
W = N * C


def render(c, noise=3, seed=1):
    b = resvg_py.svg_to_bytes(svg_string=c.svg(), width=1024, height=1024)
    im = Image.open(io.BytesIO(bytes(b))).convert("RGBA")
    a = np.array(im).astype(np.int16)
    rng = np.random.default_rng(seed)
    if noise:
        # low-frequency mottling (tileable: built from a 16x16 grid with wrap) + fine grain
        g = rng.normal(0, 1, (16, 16))
        big = np.array(Image.fromarray(((g - g.min()) / (np.ptp(g) + 1e-6) * 255).astype(np.uint8)).resize((1024, 1024), Image.BICUBIC)).astype(np.int16) - 128
        d = big * noise // 40 + rng.integers(-noise, noise + 1, size=a.shape[:2])
        for ch in range(3):
            a[..., ch] = np.clip(a[..., ch] + d, 0, 255)
    a[..., 3] = 255
    return Image.fromarray(a.astype(np.uint8), "RGBA")


def wrap(fn, x, y, *a, **k):
    """draw at (x, y) and at the wrapped copies so the texture tiles seamlessly"""
    for dx in (-W, 0, W):
        for dy in (-W, 0, W):
            if -200 < x + dx < W + 200 and -200 < y + dy < W + 200:
                fn(x + dx, y + dy, *a, **k)


# ---------------------------------------------------------------- tile floors
def tier_slashes(c, x, y, tier, col, s=1.0):
    """Mk. I/II/III marker shared by every tiered floor: 1-3 ember slashes in a tile's bottom-left corner"""
    for k in range(tier):
        c.raw('<path d="M%.0f %.0f l%.0f %.0f h%.0f l%.0f %.0f z" fill="%s" stroke="%s" stroke-width="1.5"/>' % (
            x + 8 + k * 16 * s, y, 14 * s, -14 * s, 10 * s, -14 * s, 14 * s, col, D["bas_d"]))


def tile_floor(base, grout, var=0.06, inset=5, r=10, motif=None, motif_every=4, seam=None, seed=1, bevel=True, tier=0, mark=None):
    def fn():
        rnd = random.Random(seed)
        c = Canvas(N, N)
        c.raw('<rect width="%d" height="%d" fill="%s"/>' % (W, W, grout))
        for i in range(N):
            for j in range(N):
                t = rnd.uniform(-var, var)
                col = light(base, t) if t > 0 else dark(base, -t)
                x, y = i * C + inset, j * C + inset
                c.raw('<rect x="%d" y="%d" width="%d" height="%d" rx="%d" fill="%s"/>' % (x, y, C - 2 * inset, C - 2 * inset, r, col))
                if bevel:
                    c.raw('<path d="M%d %d H%d M%d %d V%d" stroke="%s" stroke-width="3" fill="none"/>' % (x + r, y + 3, x + C - 2 * inset - r, x + 3, y + r, y + C - 2 * inset - r, light(col, .18)))
                    c.raw('<path d="M%d %d H%d M%d %d V%d" stroke="%s" stroke-width="3" fill="none"/>' % (x + r, y + C - 2 * inset - 3, x + C - 2 * inset - r, x + C - 2 * inset - 3, y + r, y + C - 2 * inset - r, dark(col, .18)))
                if tier and (i + j) % 2 == 1:
                    tier_slashes(c, x, y + C - 2 * inset - 8, tier, mark or D["ember"])
                if motif and (i % motif_every == 1 and j % motif_every == 1):
                    motif(c, i * C + C / 2, j * C + C / 2)
        if seam:
            for k in range(0, N + 1, 2):
                c.raw('<line x1="%d" y1="0" x2="%d" y2="%d" stroke="%s" stroke-width="3" opacity="0.8"/>' % (k * C, k * C, W, seam))
                c.raw('<line x1="0" y1="%d" x2="%d" y2="%d" stroke="%s" stroke-width="3" opacity="0.8"/>' % (k * C, W, k * C, seam))
        return render(c, 2, seed)
    return fn


def plasteel(tier):
    base = {1: "#8e969a", 2: "#7f95aa", 3: "#9fb2c2"}[tier]
    rim = TIER[tier]

    def motif(c, x, y):
        sigil(c, x, y + 4, 18, dark(base, .35))

    def fn():
        rnd = random.Random(tier)
        c = Canvas(N, N)
        c.raw('<rect width="%d" height="%d" fill="%s"/>' % (W, W, dark(base, .45)))
        for i in range(N):
            for j in range(N):
                t = rnd.uniform(-.05, .05)
                col = light(base, t) if t > 0 else dark(base, -t)
                x, y = i * C + 3, j * C + 3
                c.raw('<rect x="%d" y="%d" width="%d" height="%d" rx="4" fill="%s"/>' % (x, y, C - 6, C - 6, col))
                c.raw('<path d="M%d %d H%d M%d %d V%d" stroke="%s" stroke-width="3"/>' % (x + 4, y + 3, x + C - 10, x + 3, y + 4, y + C - 10, light(col, .2)))
                for dx, dy in ((12, 12), (C - 18, 12), (12, C - 18), (C - 18, C - 18)):
                    c.raw('<circle cx="%d" cy="%d" r="4" fill="%s"/>' % (x + dx, y + dy, dark(col, .25)))
                if (i + j) % 2 == 0:
                    for k in range(3):
                        c.raw('<line x1="%d" y1="%d" x2="%d" y2="%d" stroke="%s" stroke-width="2"/>' % (x + 34, y + 44 + k * 18, x + C - 40, y + 44 + k * 18, dark(col, .1)))
                if (i + j) % 2 == 1:
                    tier_slashes(c, x, y + C - 14, tier, D["ember"])
                if i % 4 == 1 and j % 4 == 1:
                    motif(c, i * C + C / 2, j * C + C / 2)
        for k in range(0, N + 1, 4):
            c.raw('<line x1="%d" y1="0" x2="%d" y2="%d" stroke="%s" stroke-width="5"/>' % (k * C, k * C, W, rim))
            c.raw('<line x1="0" y1="%d" x2="%d" y2="%d" stroke="%s" stroke-width="5"/>' % (k * C, W, k * C, rim))
        return render(c, 2, 10 + tier)
    return fn


# ---------------------------------------------------------------- organic floors (mud, soil)
def organic(base, blob_cols, speck_cols, n_blobs=90, n_specks=900, seed=1, cracks=None, sprouts=0):
    def fn():
        rnd = random.Random(seed)
        c = Canvas(N, N)
        c.raw('<rect width="%d" height="%d" fill="%s"/>' % (W, W, base))
        for _ in range(n_blobs):
            x, y = rnd.uniform(0, W), rnd.uniform(0, W)
            rx, ry, col = rnd.uniform(30, 120), rnd.uniform(20, 70), rnd.choice(blob_cols)
            a = rnd.uniform(0, 180)
            wrap(lambda X, Y: c.raw('<ellipse cx="%.0f" cy="%.0f" rx="%.0f" ry="%.0f" transform="rotate(%.0f %.0f %.0f)" fill="%s" opacity="0.55"/>' % (X, Y, rx, ry, a, X, Y, col)), x, y)
        if cracks:
            for _ in range(26):
                x, y = rnd.uniform(0, W), rnd.uniform(0, W)
                pts = [(0, 0)]
                for _k in range(4):
                    pts.append((pts[-1][0] + rnd.uniform(-40, 40), pts[-1][1] + rnd.uniform(-40, 40)))
                col = cracks
                wrap(lambda X, Y: c.raw('<path d="M%s" fill="none" stroke="%s" stroke-width="5" stroke-linecap="round" stroke-linejoin="round"/>' % (
                    " L".join("%.0f %.0f" % (X + px, Y + py) for px, py in pts), col)), x, y)
        for _ in range(n_specks):
            x, y = rnd.uniform(0, W), rnd.uniform(0, W)
            r_, col = rnd.uniform(2, 6), rnd.choice(speck_cols)
            wrap(lambda X, Y: c.raw('<circle cx="%.0f" cy="%.0f" r="%.1f" fill="%s"/>' % (X, Y, r_, col)), x, y)
        for _ in range(sprouts):
            x, y = rnd.uniform(0, W), rnd.uniform(0, W)

            def sp(X, Y):
                c.raw('<path d="M%.0f %.0f q-10 -14 -2 -24 q10 8 2 24 z M%.0f %.0f q12 -10 22 -4 q-8 10 -22 4 z" fill="%s" stroke="%s" stroke-width="2"/>' % (
                    X, Y, X, Y, D["jade"], dark(D["jade_d"], .3)))
            wrap(sp, x, y)
        return render(c, 4, seed)
    return fn


# ---------------------------------------------------------------- motifs
def heart(col):
    def m(c, x, y):
        c.raw('<path d="M%.0f %.0f c-24 -18 -14 -38 0 -26 c14 -12 24 8 0 26 z" fill="%s" opacity="0.75"/>' % (x, y + 14, col))
    return m


def sun(col):
    def m(c, x, y):
        c.raw('<circle cx="%.0f" cy="%.0f" r="14" fill="%s" opacity="0.8"/>' % (x, y, col))
        for k in range(8):
            a = math.radians(k * 45)
            c.raw('<line x1="%.0f" y1="%.0f" x2="%.0f" y2="%.0f" stroke="%s" stroke-width="5" stroke-linecap="round" opacity="0.8"/>' % (
                x + math.cos(a) * 22, y + math.sin(a) * 22, x + math.cos(a) * 32, y + math.sin(a) * 32, col))
    return m


def chains(col):
    def m(c, x, y):
        for k in range(-1, 2):
            c.raw('<ellipse cx="%.0f" cy="%.0f" rx="14" ry="9" fill="none" stroke="%s" stroke-width="5" transform="rotate(%d %.0f %.0f)"/>' % (
                x + k * 22, y, col, 0 if k % 2 == 0 else 90, x + k * 22, y))
    return m


def stars(col):
    def m(c, x, y):
        for dx, dy, r in ((-20, -14, 5), (18, 8, 7), (-6, 22, 4), (24, -22, 3)):
            c.raw('<path d="M%.0f %.0f l%.1f %.1f l%.1f %.1f l%.1f %.1f l%.1f %.1f z" fill="%s"/>' % (
                x + dx, y + dy - r * 2, r * .6, r * 1.4, r * 1.4, r * .6, -r * 1.4, r * .6, -r * .6, r * 1.4, col))
    return m


def hazard_tile(base, stripe, tier):
    def fn():
        rnd = random.Random(30 + tier)
        c = Canvas(N, N)
        c.raw('<rect width="%d" height="%d" fill="%s"/>' % (W, W, dark(base, .4)))
        for i in range(N):
            for j in range(N):
                t = rnd.uniform(-.06, .06)
                col = light(base, t) if t > 0 else dark(base, -t)
                x, y = i * C + 5, j * C + 5
                c.raw('<rect x="%d" y="%d" width="%d" height="%d" rx="6" fill="%s"/>' % (x, y, C - 10, C - 10, col))
                c.raw('<path d="M%d %d H%d M%d %d V%d" stroke="%s" stroke-width="3"/>' % (x + 6, y + 3, x + C - 16, x + 3, y + 6, y + C - 16, light(col, .18)))
                # drain grate every other cell, orange warning corner stripes
                if (i + j) % 2 == 0:
                    for k in range(4):
                        c.raw('<rect x="%d" y="%d" width="%d" height="6" rx="2" fill="%s"/>' % (x + 34, y + 38 + k * 14, C - 78, dark(col, .45)))
                tier_slashes(c, x, y + C - 16, tier, stripe)
                if i % 4 == 2 and j % 4 == 2:
                    chains(dark(base, .45))(c, i * C + C / 2, j * C + C / 2)
        return render(c, 2, 30 + tier)
    return fn


# ---------------------------------------------------------------- registration
P_ = "Terrain/DNDM/"
reg(P_ + "DevilMud_MkI", organic("#6b4f3a", ["#5a4130", "#7c5d44", "#4c3727"], ["#3e2c20", "#8a6a50"], seed=1), kind="terrain")
reg(P_ + "DevilMud_MkII", organic("#6a3d31", ["#55302a", "#7e4a3a", "#43241f"], ["#3a1e19", "#f07a2a", "#8a5240"], seed=2, cracks="#3a1e19"), kind="terrain")
reg(P_ + "DevilMud_MkIII", organic("#4a3442", ["#3b2735", "#5d4255", "#2d1e29"], ["#e9d35a", "#2a1c26", "#f07a2a"], seed=3, cracks="#f07a2a"), kind="terrain")
for t in (1, 2, 3):
    reg(P_ + "DevilPlasteel_Mk%s" % ("I" * t), plasteel(t), kind="terrain")
reg(P_ + "DevilRealityFloor", tile_floor("#3a2c52", "#1d1628", var=.12, motif=stars("#c49cf0"), motif_every=3, seed=7, seam="#9a62d8"), kind="terrain")
for t, base in ((1, "#7fb894"), (2, "#5fae84"), (3, "#3fa274")):
    reg(P_ + "DevilHealFloor_Mk%s" % ("I" * t), tile_floor(base, D["bas"], var=.07, inset=7, motif=heart("#b8322c"), motif_every=4, seed=20 + t,
                                                          seam=D["ember_d"], tier=t), kind="terrain")
for t, base in ((1, "#dccfae"), (2, "#e6d49a"), (3, "#f0d77c")):
    reg(P_ + "DevilLightFloor_Mk%s" % ("I" * t), tile_floor(base, D["bas"], var=.05, inset=7, motif=sun("#e0781e"), motif_every=4, seed=40 + t,
                                                           seam=D["ember_d"], tier=t), kind="terrain")
for t in (1, 2, 3):
    reg(P_ + "DevilFertileSoil_Mk%s" % ("I" * t),
        organic(["#4c3a2a", "#43301f", "#3a2717"][t - 1], ["#3c2c1e", "#5a4430", "#2f2115"], ["#2a1d12", "#6b5238", "#f07a2a"] if t > 1 else ["#2a1d12", "#6b5238"],
                seed=50 + t, sprouts=[20, 45, 80][t - 1]), kind="terrain")
for t, stripe in ((1, "#e0903a"), (2, "#ea7a2a"), (3, "#f05a20")):
    reg(P_ + "DevilPrisonFloor_Mk%s" % ("I" * t), hazard_tile("#57504c", stripe, t), kind="terrain")
