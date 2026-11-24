"""Power, temperature, production and doors: batteries, reactors, wind turbine, solar field, Devil's Creator, coolers, heaters,
instant doors."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, P, TIER, TIER_NAME, OUT, light, dark, mix, Canvas, Frame, slab, cabinet, pips, plate, horns, horn, flame, sigil, \
    glowdot, plinth, crack, view_canvas, vents, octagon, rivets
from .reg import reg


# ---------------------------------------------------------------- batteries (1x2; the game draws the charge bar 1.3 x 0.4 in the middle)
def battery(tier):
    def fn(view, cells, masked):
        c = view_canvas((1, 2), view)
        f = slab(c, view, D["bas"], apron=14, m=None)
        W, H = f.w, f.h   # local: W across (1 cell), H along (2 cells)
        # recessed channel where the charge bar sits
        c.rect(*f.r(W * 0.22, H * 0.12, W * 0.56, H * 0.76), D["obs_d"], r=6, sw=2.6, hl=False)
        for k in range(1, 6):
            c.line(*f.pt(W * 0.26, H * (0.12 + k * 0.76 / 6)), *f.pt(W * 0.74, H * (0.12 + k * 0.76 / 6)), D["ember_d"], w=1.6)
        # terminals: horn-shaped poles at both ends
        for yy in (0.04, 0.96):
            x, y = f.pt(W * 0.5, H * yy)
            c.circle(x, y, 7, TIER[tier], sw=2.2)
            c.circle(x, y, 3, D["ember"], sw=0, hl=False, sh=False)
        for xx in (0.1, 0.9):
            for yy in (0.2, 0.5, 0.8):
                c.dot(*f.pt(W * xx, H * yy), 2.4, D["brass"])
        px, py = f.pt(W * 0.5, H * 0.92) if view != "north" else f.pt(W * 0.5, H * 0.08)
        if view == "east":
            px, py = c.W * 0.5, c.H - 15
        else:
            px, py = c.W / 2, c.H - 15
        plate(c, px, py, tier)
        return c
    return fn


# ---------------------------------------------------------------- hellfire reactors (single, 2x2 / 3x3)
def reactor(size, tier):
    def fn(view, cells, masked):
        c = Canvas(size, size)
        W = c.W
        cx, cy = W / 2, W / 2 - 8
        r = W * 0.42
        for ax, ay in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            x, y = cx + ax * r * 0.84, cy + ay * r * 0.84
            c.rect(x - 14, y - 22, 28, 40, D["obs"], r=6, sw=3)
            horn(c, x, y - 18, 22 + 4 * tier, ax, None, TIER[3] if tier == 3 else None)
        plinth(c, cx, cy, r * 0.86, D["bas"], apron=16)
        # pipes from pylons
        for ax, ay in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            c.line(cx + ax * r * 0.35, cy + ay * r * 0.35, cx + ax * r * 0.72, cy + ay * r * 0.72, OUT, w=11)
            c.line(cx + ax * r * 0.35, cy + ay * r * 0.35, cx + ax * r * 0.72, cy + ay * r * 0.72, D["brass_d"], w=7)
        # core pit with caged ember
        rc = r * 0.42
        c.circle(cx, cy, rc + 10, TIER[tier], sw=3)
        c.circle(cx, cy, rc, D["obs_d"], sw=2.6, hl=False, sh=False)
        c.glow(cx, cy, rc * 2.2, D["ember"], 0.55)
        c.circle(cx, cy, rc * 0.7, D["ember"], sw=0, hl=False, sh=False)
        c.circle(cx, cy, rc * 0.42, D["sun"], sw=0, hl=False, sh=False)
        for i in range(6):
            a = math.radians(i * 60)
            c.line(cx + math.cos(a) * rc * 0.2, cy + math.sin(a) * rc * 0.2, cx + math.cos(a) * rc, cy + math.sin(a) * rc, D["bas_d"], w=4)
        crack(c, [(cx - r * 0.75, cy + r * 0.2), (cx - r * 0.55, cy + r * 0.32), (cx - r * 0.42, cy + r * 0.26)], D["ember"], 2.2)
        plate(c, cx, cy + r * 0.86 + 8, tier)
        return c
    return fn


# ---------------------------------------------------------------- wind turbine body (5x2 drawSize on a 7x2 building, blades drawn by the game)
@lambda f: reg("Things/DNDM/Power/DevilWindTurbineBody", f, kind="multi", cells=(5, 2))
def windbody(view, cells, masked):
    c = view_canvas((5, 2), view)
    f = Frame(view, (0, 0, c.W, c.H))
    W, H = f.w, f.h  # local W along the blade axis (5 cells), H = 2 cells
    # long boom
    c.rect(*f.r(W * 0.04, H * 0.42, W * 0.92, H * 0.16), D["obs"], r=8, sw=3.4)
    for k in range(1, 12):
        x = W * (0.04 + 0.92 * k / 12)
        c.line(*f.pt(x, H * 0.43), *f.pt(x + W * 0.035, H * 0.57), D["obs_l"], w=2)
    # tower foot
    x, y, w, h = f.r(W * 0.4, H * 0.18, W * 0.2, H * 0.68)
    c.rect(x, y, w, h, D["bas"], r=12, sw=3.5)
    # nacelle hub with horns
    hx, hy = f.pt(W * 0.5, H * 0.5)
    c.circle(hx, hy, 36, D["bas_l"], sw=3.2)
    c.circle(hx, hy, 22, TIER[3], sw=2.6)
    sigil(c, hx, hy + 3, 12, D["ember"], D["obs_d"])
    for k in (-1, 1):
        ex, ey = f.pt(W * (0.5 + k * 0.46), H * 0.5)
        c.circle(ex, ey, 12, D["brass"], sw=2.4)
    return c


# ---------------------------------------------------------------- solar field (4x4)
@lambda f: reg("Things/DNDM/Power/DevilSolarPanel", f, cells=(4, 4))
def solar(view, cells, masked):
    c = Canvas(4, 4)
    W = c.W
    c.rect(14, 22, W - 28, W - 36, dark(D["bas"], .3), r=14, sw=3.5, hl=False)
    c.rect(14, 14, W - 28, W - 44, D["bas"], r=14, sw=3.5)
    n = 4
    cell = (W - 60) / n
    for i in range(n):
        for j in range(n):
            x, y = 30 + i * cell, 28 + j * (W - 74) / n
            c.rect(x + 4, y + 4, cell - 8, (W - 74) / n - 8, D["obs"], r=6, sw=2.6)
            c.line(x + 10, y + 12, x + cell * 0.45, y + 12, light(D["obs"], .35), w=2.4)
            for k in (1, 2):
                c.line(x + 4 + k * (cell - 8) / 3, y + 6, x + 4 + k * (cell - 8) / 3, y + (W - 74) / n - 6, D["ember_d"], w=1.6)
    cx, cy = W / 2, (W - 30) / 2 + 10
    c.circle(cx, cy, 40, D["bas_l"], sw=3)
    c.glow(cx, cy, 70, D["sun"], 0.4)
    sigil(c, cx, cy + 4, 24, D["sun"], D["obs_d"])
    for ax in (-1, 1):
        horn(c, cx + ax * 150, 26, 34, ax, None, TIER[3])
    return c


# ---------------------------------------------------------------- Devil's Creator (3x1 workbench)
def creator(tier):
    def fn(view, cells, masked):
        c = view_canvas((3, 1), view)
        f = slab(c, view, D["bas"], apron=18, m=None)
        W, H = f.w, f.h
        c.raw('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="5" fill="none" stroke="%s" stroke-width="2.4"/>' % (*f.r(4, 4, W - 8, H - 8), TIER[tier]))
        # summoning circle in the middle: where things appear
        cx, cy = f.pt(W * 0.5, H * 0.5)
        rr = min(W, H) * 0.36
        c.circle(cx, cy, rr, D["obs_d"], sw=2.6, hl=False, sh=False)
        c.glow(cx, cy, rr * 1.6, D["ember"], 0.4)
        c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="2.6"/>' % (cx, cy, rr * 0.8, D["ember"]))
        pts = [(cx + math.cos(math.radians(-90 + k * 144)) * rr * 0.78, cy + math.sin(math.radians(-90 + k * 144)) * rr * 0.78) for k in range(6)]
        c.pline(pts, D["ember_l"], 2)
        # contract scroll + quill (left), brass nozzle arm + crate of "output" (right)
        x, y, w, h = f.r(W * 0.06, H * 0.2, W * 0.22, H * 0.6)
        c.rect(x, y, w, h, D["bone"], r=3, sw=2.2)
        for k in range(3):
            if f.swap():
                c.line(x + 7 + k * 9, y + 6, x + 7 + k * 9, y + h - 6, "#a1957a", w=1.3)
            else:
                c.line(x + 6, y + 7 + k * 9, x + w - 6, y + 7 + k * 9, "#a1957a", w=1.3)
        sx, sy = f.pt(W * 0.22, H * 0.7)
        c.dot(sx, sy, 4, D["hell"])
        ax_, ay_ = f.pt(W * 0.8, H * 0.5)
        c.circle(ax_, ay_, 16, D["brass_d"], sw=2.6)
        c.circle(ax_, ay_, 7, D["ember"], sw=1.6, hl=False, sh=False)
        c.line(ax_, ay_, cx + (ax_ - cx) * 0.45, cy + (ay_ - cy) * 0.45, OUT, w=8)
        c.line(ax_, ay_, cx + (ax_ - cx) * 0.45, cy + (ay_ - cy) * 0.45, D["brass"], w=4)
        if view != "east":
            plate(c, c.W / 2, c.H - 16, tier)
        return c
    return fn


# ---------------------------------------------------------------- coolers, space freezer, heaters (1x1 boxes)
def tempbox(body, accent, fn_face, tier=0, flame_top=False):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.rect(14, 30, 100, 86, dark(body, .3), r=10, sw=3.5, hl=False)
        c.rect(14, 24, 100, 72, body, r=10, sw=3.5)
        horns(c, 64, 28, 18, 34, tier)
        fn_face(c, accent)
        if tier:
            plate(c, 64, 106, tier)
        return c
    return fn


def fan_face(c, col):
    c.circle(64, 60, 28, D["obs_d"], sw=3)
    c.circle(64, 60, 22, dark(col, .35), sw=2, hl=False, sh=False)
    c.glow(64, 60, 30, col, 0.35)
    for i in range(6):
        a = math.radians(i * 60 + 15)
        c.line(64 + math.cos(a) * 6, 60 + math.sin(a) * 6, 64 + math.cos(a + .6) * 21, 60 + math.sin(a + .6) * 21, col, w=4.4)
    c.circle(64, 60, 6, D["brass"], sw=2)
    # icicles hanging from the horns' bar
    for x in (28, 40, 88, 100):
        c.poly([(x - 4, 34), (x, 50), (x + 4, 34)], D["frost"], sw=1.6, hl=False)


def snow_face(c, col):
    fan_face(c, col)
    for i in range(3):
        a = math.radians(i * 60)
        c.line(64 - math.cos(a) * 14, 60 - math.sin(a) * 14, 64 + math.cos(a) * 14, 60 + math.sin(a) * 14, D["frost"], w=3)


def heater_face(c, col):
    c.rect(26, 38, 76, 46, D["obs_d"], r=6, sw=3)
    c.glow(64, 60, 50, D["ember"], 0.5)
    for k in range(5):
        x = 34 + k * 15
        c.line(x, 42, x, 80, D["ember"], w=3.4)
        c.line(x, 42, x, 80, D["sun"], w=1.2)


def utu_face(c, col):
    # half frost, half fire: a gauge in the middle
    c.rect(22, 38, 40, 46, D["ice_d"], r=6, sw=2.6)
    c.rect(66, 38, 40, 46, D["ember_d"], r=6, sw=2.6)
    flame(c, 86, 76, 30)
    for x in (32, 42, 52):
        c.poly([(x - 4, 42), (x, 58), (x + 4, 42)], D["frost"], sw=1.6, hl=False)
    c.circle(64, 60, 16, D["bone"], sw=2.6)
    c.line(64, 60, 72, 50, D["hell"], w=2.6)
    c.dot(64, 60, 3, OUT)


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg("Things/DNDM/Power/DevilBattery_%s" % tn, battery(t), kind="multi", cells=(1, 2))
    reg("Things/DNDM/Production/DevilCreator_%s" % tn, creator(t), kind="multi", cells=(3, 1))
    reg("Things/DNDM/Temperature/DevilCooler_%s" % tn, tempbox(D["bas"], D["ice"], fan_face, t))
reg("Things/DNDM/Power/DevilReactor_MkI", reactor(2, 1), cells=(2, 2))
reg("Things/DNDM/Power/DevilReactor_MkII", reactor(2, 2), cells=(2, 2))
reg("Things/DNDM/Power/DevilReactor_MkIII", reactor(3, 3), cells=(3, 3))
reg("Things/DNDM/Temperature/DevilSpaceFreezer", tempbox(D["obs"], D["ice_d"], snow_face, 0))
reg("Things/DNDM/Temperature/DevilHellfire", tempbox(D["bas"], D["ember"], heater_face, 0))
reg("Things/DNDM/Temperature/DevilUltimateTemperatureUnit", tempbox(D["obs"], D["violet"], utu_face, 0))


# ---------------------------------------------------------------- instant doors (stuff-tinted leaf: left half, the game mirrors it)
def door_leaf(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1, masked)
        body = D["pale"]
        c.rect(0, 8, 70, 112, body, r=5, sw=3.8, m="a")
        c.rect(6, 16, 56, 40, light(body, .1), r=4, sw=2.4, m="a")
        c.rect(6, 64, 56, 48, light(body, .1), r=4, sw=2.4, m="a")
        # ember seam on the meeting edge + brass horn handle + tier pips (untinted)
        c.rect(62, 10, 8, 108, D["ember_d"], r=2, sw=2, hl=False, sh=False, m=None)
        c.line(66, 14, 66, 114, D["ember_l"], w=2.4, m=None)
        c.raw('<path d="M48 60 Q56 52 54 42" fill="none" stroke="%s" stroke-width="7" stroke-linecap="round"/>' % OUT)
        c.raw('<path d="M48 60 Q56 52 54 42" fill="none" stroke="%s" stroke-width="3.6" stroke-linecap="round"/>' % D["bone"])
        c.mask.append('<path d="M48 60 Q56 52 54 42" fill="none" stroke="#000" stroke-width="7"/>')
        for i in range(tier):
            y = 26 + i * 10
            c.circle(20, y, 3.6, D["ember"], sw=1.6, hl=False, sh=False, m=None)
        return c
    return fn


def door_icon(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.rect(6, 4, 116, 120, D["bas"], r=8, sw=3.5)
        horns(c, 64, 10, 22, 40, tier)
        for s in (-1, 1):
            x0 = 14 if s < 0 else 64
            c.rect(x0, 14, 50, 106, D["pale"], r=4, sw=3)
            c.rect(x0 + 6, 22, 38, 36, light(D["pale"], .1), r=3, sw=2)
            c.rect(x0 + 6, 66, 38, 46, light(D["pale"], .1), r=3, sw=2)
        c.line(64, 16, 64, 118, D["ember"], w=3.4)
        pips(c, 64, 108, tier, r=3.6, gap=12)
        return c
    return fn


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg("Things/DNDM/Extras/DevilInstantDoor_%s_Mover" % tn, door_leaf(t), masked=True)
    reg("Things/DNDM/Extras/DevilInstantDoor_%s_MenuIcon" % tn, door_icon(t), grain=0)
