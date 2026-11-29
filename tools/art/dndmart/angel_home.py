"""Angel's home (2.1): Feather Floor (terrain), Righteous Turret (base, top, menu icon, bullet), Mercy Beacon, Tithe Box, Vanity Mirror.
Marble bodies, sky-blue glow, gold stars for the tier (see angelkit.py). Paths: Things/DNDM/Angel/Home/<Family>_Mk<I..III>[_Base|_Top|_MenuIcon]."""
import math
import random
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, TIER, OUT, light, dark, mix, aplate, star, stars, halo, wing, wings, orb, marble, pedestal, seam
from .floors import T_FEATHER, gray, floor_icon, icon_path
from .kit import octagon, plinth
from .reg import reg

ROM = ("I", "II", "III")
P_ = "Things/DNDM/Angel/Home/"


# ---------------------------------------------------------------- feather floor: the texture and the menu icons are made in floors.py
# (one calm gray texture for all three tiers, the tier is the colour; see floors.FLOOR_COLORS)


# ---------------------------------------------------------------- turret
def top_draw(c, cx, cy, s, tier):
    """turret top, barrel to the right, pivot at (cx, cy)"""
    rim = TIER[tier]
    k = s
    L = (70, 88, 108)[tier - 1] * k
    bh = (11, 12, 14)[tier - 1] * k
    # barrel: gold, with a sky-blue muzzle glow
    c.rect(cx, cy - bh / 2, L, bh, A["gold"], r=3 * k, sw=2.8)
    c.rect(cx + L - 12 * k, cy - bh / 2 - 2.5 * k, 14 * k, bh + 5 * k, A["gold_d"], r=2.5 * k, sw=2.4)
    if tier >= 2:
        for dy in (-1, 1):
            c.rect(cx + 18 * k, cy + dy * (bh / 2 + 7 * k) - 3 * k, L * 0.5, 6 * k, A["mar_d"], r=2 * k, sw=2)
    c.glow(cx + L + 4 * k, cy, 12 * k, A["sky"], 0.5)
    # back fins (feathers), top-down: two curved fins sweeping back from the housing
    hr = (22 + 4 * tier) * k
    hx = cx - 6 * k
    for sd in (-1, 1):
        pts = [(hx - hr * 0.2, cy + sd * hr * 0.6), (hx - hr * 1.5, cy + sd * hr * 1.55), (hx - hr * 1.0, cy + sd * hr * 0.95), (hx - hr * 1.15, cy + sd * hr * 0.6),
               (hx - hr * 0.8, cy + sd * hr * 0.42)]
        c.poly(pts, A["feather"], sw=2.8, hl=False)
        c.line(hx - hr * 0.5, cy + sd * hr * 0.65, hx - hr * 1.2, cy + sd * hr * 1.35, A["feather_d"], w=1.6)
    # housing: marble octagon with a sky-blue eye, gold ring
    pts = octagon(hx, cy, hr, 0.36)
    c.poly(pts, A["mar"], sw=3.4)
    c.pline([(hx - hr + 4, cy + hr * 0.5), (hx - hr + 4, cy - hr * 0.55), (hx - hr * 0.55, cy - hr + 4), (hx + hr * 0.5, cy - hr + 4)], light(A["mar"], .35), 2.2)
    c.circle(hx + 2 * k, cy, hr * 0.56, rim, sw=2.4)
    c.circle(hx + 2 * k, cy, hr * 0.36, A["mar_d"], sw=1.8, hl=False, sh=False)
    orb(c, hx + 2 * k, cy, hr * 0.2, A["sky"], 0.5)
    for i in range(tier):
        star(c, hx - hr * 0.55, cy + (i - (tier - 1) / 2) * 11 * k, 3.6 * k, A["gold_l"], sw=1.1)


TOPSIZE = {1: 1.8, 2: 2.6, 3: 2.8}
TOPSCALE = {1: 0.95, 2: 1.5, 3: 1.45}


def turret_top(tier):
    def fn(view, cells, masked):
        d = TOPSIZE[tier]
        c = Canvas(d, d)
        top_draw(c, c.W / 2, c.H / 2, TOPSCALE[tier], tier)
        return c
    return fn


def base_draw(c, tier):
    W_ = c.W
    cx, cy = W_ / 2, W_ / 2 - W_ * 0.035
    r = W_ * 0.42
    if tier >= 2:
        for ax, ay in ((-1, -1), (1, -1), (-1, 1), (1, 1)):   # little golden finials on the diagonal corners
            x, y = cx + ax * r * 0.86, cy + ay * r * 0.86
            c.circle(x, y + 4, 9, A["gold"], sw=2.4)
            star(c, x, y + 4, 5, A["gold_l"], sw=1)
    plinth(c, cx, cy, r, A["mar"], apron=int(W_ * 0.08))
    c.line(cx - r * 0.4, cy + r + W_ * 0.04, cx + r * 0.4, cy + r + W_ * 0.04, A["sky"], w=2.6)
    c.circle(cx, cy, r * 0.62, A["mar_d"], sw=3)
    c.circle(cx, cy, r * 0.5, TIER[tier], sw=2.6)
    c.circle(cx, cy, r * 0.38, A["mar_l"], sw=2.2, hl=False, sh=False)
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        c.dot(cx + math.cos(a) * r * 0.82, cy + math.sin(a) * r * 0.82, 2.4 if tier == 1 else 3, A["gold"])
    return cx, cy


def turret_base(tier):
    def fn(view, cells, masked):
        c = Canvas(*cells)
        base_draw(c, tier)
        return c
    return fn


def turret_icon(tier):
    def fn(view, cells, masked):
        c = Canvas(*cells)
        cx, cy = base_draw(c, tier)
        top_draw(c, cx - c.W * 0.12, cy, TOPSCALE[tier] * (0.62 if tier == 1 else 0.8), tier)
        return c
    return fn


def bullet(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        col = {1: A["sky"], 2: A["sky"], 3: A["gold"]}[tier]
        core = {1: A["sky_l"], 2: "#ffffff", 3: A["gold_l"]}[tier]
        L = {1: 50, 2: 66, 3: 84}[tier]
        w = {1: 6, 2: 8, 3: 10}[tier]
        cx, ty = 64, 64 - L / 2
        c.raw('<defs><linearGradient id="t" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="%s" stop-opacity="1"/><stop offset="1" stop-color="%s" stop-opacity="0"/></linearGradient></defs>' % (col, col))
        c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f L%.1f %.1f Q%.1f %.1f %.1f %.1f Z" fill="url(#t)"/>' % (
            cx, ty, cx + w * 1.4, ty + w * 2, cx + w * 0.8, ty + L * 0.4, cx, ty + L, cx - w * 0.8, ty + L * 0.4, cx - w * 1.4, ty + w * 2))
        c.glow(cx, ty + w * 1.6, w * 3.2, col, 0.55)
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s"/>' % (cx, ty + w * 1.5, w * 0.6, w * 1.6, core))
        return c
    return fn


reg(T_FEATHER, lambda: gray(T_FEATHER), kind="terrain")
for t in (1, 2, 3):
    r = ROM[t - 1]
    reg(icon_path("DNDM_AngelHome_FeatherFloor_Mk" + r), floor_icon("DNDM_AngelHome_FeatherFloor_Mk" + r), cells=(1, 1), ppc=128, grain=0)
    reg(P_ + "Turret_Mk%s_Top" % r, turret_top(t), cells=(TOPSIZE[t], TOPSIZE[t]))
    reg(P_ + "Turret_Mk%s_Base" % r, turret_base(t), cells=(1, 1) if t == 1 else (2, 2))
    reg(P_ + "Turret_Mk%s_MenuIcon" % r, turret_icon(t), cells=(1, 1) if t == 1 else (2, 2), grain=0)
    reg(P_ + "Bullet_Mk%s" % r, bullet(t), grain=0)


# ---------------------------------------------------------------- 1.5-cell pedestal buildings
def pedestal_base(c, tier):
    W_ = c.W
    cx = W_ / 2
    plinth(c, cx, W_ * 0.66, W_ * 0.27, A["mar"], apron=14)
    aplate(c, cx, W_ * 0.66 + W_ * 0.27 + 8, tier)
    return cx


def mercy(tier):
    def fn(view, cells, masked):
        c = Canvas(1.5, 1.5)
        cx = pedestal_base(c, tier)
        W_ = c.W
        if tier >= 2:
            wings(c, cx, W_ * 0.5, (30, 34)[tier - 2], 20, tier)
        # lantern: gold cap and foot, a glass belly with the sky-blue light inside
        c.glow(cx, W_ * 0.42, W_ * 0.34, A["sky"], 0.45)
        c.poly([(cx - 20, W_ * 0.28), (cx, W_ * 0.17), (cx + 20, W_ * 0.28)], A["gold"], sw=2.8)
        c.rect(cx - 22, W_ * 0.28, 44, W_ * 0.3, A["sky_l"], r=10, sw=3)
        c.rect(cx - 24, W_ * 0.57, 48, 9, A["gold"], r=3, sw=2.6)
        orb(c, cx, W_ * 0.42, 9, A["sky"], 0.55)
        # a tiny cross of mercy on the glass
        c.line(cx, W_ * 0.32, cx, W_ * 0.5, A["gold_d"], w=2)
        c.line(cx - 8, W_ * 0.4, cx + 8, W_ * 0.4, A["gold_d"], w=2)
        halo(c, cx, W_ * 0.11, 17 if tier < 3 else 20, tier)
        return c
    return fn


def tithe(tier):
    def fn(view, cells, masked):
        c = Canvas(1.5, 1.5)
        W_ = c.W
        cx = W_ / 2
        if tier >= 2:
            wings(c, cx, W_ * 0.5, (28, 32)[tier - 2], 30, tier)
        c.rect(cx - 38, W_ * 0.62 + 4, 76, 14, A["mar_d"], r=4, sw=2.8, hl=False)             # foot
        c.rect(cx - 36, W_ * 0.36, 72, W_ * 0.28, A["mar"], r=7, sw=3.2)                       # the box
        c.rect(cx - 36, W_ * 0.36, 72, 12, A["gold"], r=5, sw=2.4)                             # lid band
        c.rect(cx - 16, W_ * 0.36 + 3, 32, 5, "#2e2a24", r=2.5, sw=0, hl=False, sh=False)     # coin slot
        c.rect(cx - 36, W_ * 0.5, 72, 7, A["gold"], r=3, sw=2, hl=False)                       # lower band
        c.circle(cx, W_ * 0.57, 7, A["gold_l"], sw=2.2, hl=False)                              # keyhole medallion
        for dx, dy in ((-6, 0), (4, -5), (14, 1))[:tier]:
            c.circle(cx + dx + 8, W_ * 0.3 + dy, 6, A["gold_l"], sw=2, hl=False)               # coins on the lid
        c.raw('<text x="%.1f" y="%.1f" font-family="Arial" font-weight="bold" font-size="22" text-anchor="middle" fill="%s">%%</text>' % (cx, W_ * 0.5 - 2, A["gold_d"]))
        aplate(c, cx, W_ * 0.66 + 26, tier)
        halo(c, cx, W_ * 0.2, 16 if tier < 3 else 19, tier)
        return c
    return fn


def vanity(tier):
    def fn(view, cells, masked):
        c = Canvas(1.5, 1.5)
        W_ = c.W
        cx = W_ / 2
        cy = W_ * 0.4
        rx, ry = (26, 30, 34)[tier - 1], (38, 42, 46)[tier - 1]
        if tier >= 2:
            wings(c, cx, W_ * 0.42, (32, 36)[tier - 2], 28, tier)
        plinth(c, cx, W_ * 0.7, W_ * 0.2, A["mar"], apron=10)                                   # base
        c.rect(cx - 5, cy + ry - 6, 10, W_ * 0.7 - cy - ry + 2, A["gold_d"], r=3, sw=2.2, hl=False)   # stem
        c.ellipse(cx, cy, rx + 7, ry + 7, A["gold"], sw=3.4)                                    # frame
        c.ellipse(cx, cy, rx, ry, A["sky_l"], sw=2.4, hl=False)                                 # glass
        c.pline([(cx - rx * 0.55, cy - ry * 0.4), (cx - rx * 0.15, cy - ry * 0.75)], "#ffffff", 3)
        c.pline([(cx - rx * 0.62, cy - ry * 0.12), (cx - rx * 0.4, cy - ry * 0.3)], "#ffffff", 2.2)
        c.circle(cx, cy - ry - 11, 5, A["rose"], sw=2, hl=False)                                # rose-gold finial
        for sd in (-1, 1):
            c.circle(cx + sd * (rx + 7), cy, 4.5, A["rose"], sw=1.8, hl=False, sh=False)
        aplate(c, cx, W_ * 0.7 + W_ * 0.2 + 7, tier)
        halo(c, cx, W_ * 0.07, 14 if tier < 3 else 17, tier)
        return c
    return fn


for t in (1, 2, 3):
    r = ROM[t - 1]
    reg(P_ + "Mercy_Mk%s" % r, mercy(t), cells=(1.5, 1.5))
    reg(P_ + "Tithe_Mk%s" % r, tithe(t), cells=(1.5, 1.5))
    reg(P_ + "Vanity_Mk%s" % r, vanity(t), cells=(1.5, 1.5))
