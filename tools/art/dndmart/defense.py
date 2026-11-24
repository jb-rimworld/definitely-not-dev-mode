"""Defense: spike traps, turrets (base, top, menu icon), bullets."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, mix, Canvas, pips, plate, horns, horn, flame, sigil, glowdot, vents, plinth, octagon, crack
from .reg import reg


def rot_horn(c, x, y, s, angle, side, tier):
    c.raw('<g transform="rotate(%.1f %.1f %.1f)">' % (angle, x, y))
    horn(c, x, y, s, side, None, TIER[3] if tier == 3 else None, sw=2.4)
    c.raw('</g>')


# ---------------------------------------------------------------- spike trap
def spiketrap(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        body = D["bas"]
        c.rect(12, 34, 104, 78, dark(body, .3), r=10, sw=3.4, hl=False)
        c.rect(12, 30, 104, 66, body, r=10, sw=3.4)
        crack(c, [(22, 64), (40, 58), (58, 68), (80, 60), (104, 66)], D["ember"], 2)
        n = {1: [(36, 52), (64, 44), (92, 52)], 2: [(30, 54), (52, 44), (76, 44), (98, 54), (64, 70)],
             3: [(26, 56), (46, 44), (64, 58), (82, 44), (102, 56), (40, 76), (88, 76)]}[tier]
        tip = TIER[3] if tier == 3 else D["bone"]
        for x, y in sorted(n, key=lambda p: p[1]):
            c.ellipse(x, y + 8, 9, 4, D["obs_d"], sw=1.8, hl=False, sh=False)
            c.poly([(x - 8, y + 8), (x, y - 20), (x + 8, y + 8)], D["bone"], sw=2.4, hl=False)
            c.line(x - 4, y + 4, x - 0.6, y - 14, light(D["bone"], .4), w=1.6)
            c.poly([(x - 2.6, y - 12), (x, y - 20), (x + 2.6, y - 12)], tip, sw=1.2, hl=False)
        plate(c, 64, 102, tier)
        return c
    return fn


# ---------------------------------------------------------------- turret tops (barrel points to the right, pivot = canvas centre)
def top_draw(c, cx, cy, s, tier):
    rim = TIER[tier]
    k = s
    # barrels
    if tier == 1:
        L, bh = 74 * k, 11 * k
        c.rect(cx, cy - bh / 2, L, bh, D["obs"], r=3 * k, sw=2.8)
        c.rect(cx + L - 10 * k, cy - bh / 2 - 2.5 * k, 12 * k, bh + 5 * k, D["brass"], r=2.5 * k, sw=2.4)
    elif tier == 2:
        L, bh = 92 * k, 10 * k
        for dy in (-9 * k, 9 * k):
            c.rect(cx, cy + dy - bh / 2, L, bh, D["obs"], r=3 * k, sw=2.8)
            c.rect(cx + L - 11 * k, cy + dy - bh / 2 - 2 * k, 12 * k, bh + 4 * k, rim, r=2.5 * k, sw=2.2)
        c.rect(cx + 30 * k, cy - 14 * k, 10 * k, 28 * k, D["bas_d"], r=2 * k, sw=2.2)
    else:
        L, bh = 118 * k, 13 * k
        c.rect(cx, cy - bh / 2, L, bh, D["obs"], r=3 * k, sw=3)
        for i in range(3):
            c.rect(cx + 30 * k + i * 22 * k, cy - bh / 2 - 2 * k, 6 * k, bh + 4 * k, D["bas_d"], r=1.5 * k, sw=1.8, hl=False, sh=False)
        # flame-shaped muzzle brake
        mx = cx + L
        c.poly([(mx - 14 * k, cy - 12 * k), (mx + 6 * k, cy - 7 * k), (mx + 2 * k, cy), (mx + 6 * k, cy + 7 * k), (mx - 14 * k, cy + 12 * k)], rim, sw=2.6)
    # housing: rounded hexagon, horns sweeping back
    hr = (24 + 4 * tier) * k
    hx = cx - 8 * k
    pts = [(hx - hr, cy - hr * 0.55), (hx - hr * 0.45, cy - hr), (hx + hr * 0.7, cy - hr * 0.85), (hx + hr, cy - hr * 0.3),
           (hx + hr, cy + hr * 0.3), (hx + hr * 0.7, cy + hr * 0.85), (hx - hr * 0.45, cy + hr), (hx - hr, cy + hr * 0.55)]
    c.poly(pts, D["bas"], sw=3.4)
    c.pline([(hx - hr + 4, cy + hr * 0.4), (hx - hr + 4, cy - hr * 0.5), (hx - hr * 0.45, cy - hr + 4), (hx + hr * 0.6, cy - hr * 0.8 + 3)], light(D["bas"], .25), 2.2)
    c.circle(hx + 2 * k, cy, hr * 0.52, rim, sw=2.4)
    c.circle(hx + 2 * k, cy, hr * 0.32, D["obs_d"], sw=1.8, hl=False, sh=False)
    glowdot(c, hx + 2 * k, cy, hr * 0.17, D["ember"], 0.5)
    hs = (26 + 4 * tier) * k
    rot_horn(c, hx - hr * 0.55, cy - hr * 0.62, hs, -90, 1, tier)
    rot_horn(c, hx - hr * 0.55, cy + hr * 0.62, hs, -90, -1, tier)
    for i in range(tier):
        c.circle(hx - hr * 0.62, cy + (i - (tier - 1) / 2) * 9 * k, 3.2 * k, D["ember"], sw=1.6, hl=False, sh=False)


TOPSIZE = {1: 2.0, 2: 2.7, 3: 2.7}
TOPSCALE = {1: 1.0, 2: 1.6, 3: 1.35}


def turret_top(tier):
    def fn(view, cells, masked):
        d = TOPSIZE[tier]
        c = Canvas(d, d)
        top_draw(c, c.W / 2, c.H / 2, TOPSCALE[tier], tier)
        return c
    return fn


# ---------------------------------------------------------------- turret bases
def base_draw(c, tier):
    W = c.W
    cx, cy = W / 2, W / 2 - W * 0.035
    r = W * 0.42
    if tier >= 2:
        # bone spikes on the four diagonal corners (behind the plinth)
        for ax, ay in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            x, y = cx + ax * r * 0.86, cy + ay * r * 0.86
            c.poly([(x - 9, y + 8), (x + ax * 10, y - 20 if ay < 0 else y - 14), (x + 9, y + 8)], D["bone"], sw=2.4, hl=False)
    plinth(c, cx, cy, r, D["bas"], apron=int(W * 0.08))
    # ember vents on the front faces
    c.line(cx - r * 0.4, cy + r + W * 0.04, cx + r * 0.4, cy + r + W * 0.04, D["ember"], w=2.6)
    # turntable ring
    c.circle(cx, cy, r * 0.62, D["bas_d"], sw=3)
    c.circle(cx, cy, r * 0.5, TIER[tier], sw=2.6)
    c.circle(cx, cy, r * 0.38, D["obs"], sw=2.2, hl=False, sh=False)
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        c.dot(cx + math.cos(a) * r * 0.82, cy + math.sin(a) * r * 0.82, 2.4 if tier == 1 else 3, D["brass"])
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


# ---------------------------------------------------------------- bullets (point up, Transparent shader)
def bullet(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        col = {1: D["ember"], 2: D["ember"], 3: D["violet"]}[tier]
        core = {1: D["ember_l"], 2: D["sun"], 3: TIER[3]}[tier]
        L = {1: 52, 2: 70, 3: 88}[tier]
        w = {1: 6, 2: 8, 3: 10}[tier]
        cx, ty = 64, 64 - L / 2
        c.raw('<defs><linearGradient id="t" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="%s" stop-opacity="1"/><stop offset="1" stop-color="%s" stop-opacity="0"/></linearGradient></defs>' % (col, col))
        c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f L%.1f %.1f Q%.1f %.1f %.1f %.1f Z" fill="url(#t)"/>' % (
            cx, ty, cx + w * 1.4, ty + w * 2, cx + w * 0.8, ty + L * 0.4, cx, ty + L, cx - w * 0.8, ty + L * 0.4, cx - w * 1.4, ty + w * 2))
        c.glow(cx, ty + w * 1.6, w * 3.2, col, 0.55)
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s"/>' % (cx, ty + w * 1.5, w * 0.6, w * 1.6, core))
        return c
    return fn


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg("Things/DNDM/Defense/DevilSpikeTrap_%s" % tn, spiketrap(t))
    reg("Things/DNDM/Defense/DevilTurret_%s_Top" % tn, turret_top(t), cells=(TOPSIZE[t], TOPSIZE[t]))
    reg("Things/DNDM/Defense/DevilTurret_%s_Base" % tn, turret_base(t), cells=(1, 1) if t == 1 else (2, 2))
    reg("Things/DNDM/Defense/DevilTurret_%s_MenuIcon" % tn, turret_icon(t), cells=(1, 1) if t == 1 else (2, 2), grain=0)
    reg("Things/DNDM/Defense/DevilBullet_%s" % tn, bullet(t), grain=0)
