"""Area Genes (Biotech): Devil's Gene Lab and Mech Bay buildings + the 55 Devil's gene icons.
Textures go to Common/Textures/DNDM/Genes/{Buildings,Icons}/ (texPath DNDM/Genes/...)."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, OUT, light, dark, Canvas, Frame, slab, pips, plate, horns, horn, flame, sigil, glowdot, plinth, crack, \
    view_canvas, vents, octagon, rivets
from .reg import reg

ROMAN = {1: "MkI", 2: "MkII", 3: "MkIII"}
B = "DNDM/Genes/Buildings/"
I = "DNDM/Genes/Icons/"


def helix(c, x0, y0, x1, y1, amp, n=3, a=None, b=None, w=3.2):
    """two twisted strands from (x0,y0) to (x1,y1) with rungs"""
    a = a or D["ember"]
    b = b or D["jade"]
    L = math.hypot(x1 - x0, y1 - y0)
    ux, uy = (x1 - x0) / L, (y1 - y0) / L
    nx, ny = -uy, ux
    s1, s2 = [], []
    steps = 28
    for i in range(steps + 1):
        t = i / steps
        ph = t * n * 2 * math.pi
        px, py = x0 + ux * L * t, y0 + uy * L * t
        s1.append((px + nx * amp * math.sin(ph), py + ny * amp * math.sin(ph)))
        s2.append((px - nx * amp * math.sin(ph), py - ny * amp * math.sin(ph)))
    for i in range(2, steps, 3):
        c.line(s1[i][0], s1[i][1], s2[i][0], s2[i][1], D["bone_d"], w=w * 0.6)
    c.pline(s1, OUT, w + 2.4)
    c.pline(s1, a, w)
    c.pline(s2, OUT, w + 2.4)
    c.pline(s2, b, w)


def vial(c, x, y, w, h, fluid=None):
    fluid = fluid or D["jade"]
    c.rect(x, y, w, h, D["obs_d"], r=w * 0.35, sw=2.2, hl=False)
    c.rect(x + 2.5, y + h * 0.35, w - 5, h * 0.62, fluid, r=w * 0.25, sw=0, hl=False, sh=False)
    c.line(x + w * 0.3, y + 4, x + w * 0.3, y + h - 5, light(fluid, .5), w=1.4)


# ================================================================ buildings
@lambda f: reg(B + "DevilGenePrinter", f, cells=(2, 2))
def printer(view, cells, masked):
    c = Canvas(2, 2)
    W = c.W
    cx, cy = W / 2, W / 2 - 6
    for ax in (-1, 1):
        x = cx + ax * 88
        c.rect(x - 16, 36, 32, 150, D["obs"], r=8, sw=3)
        horn(c, x, 40, 30, ax, None, None)
    plinth(c, cx, cy, 86, D["bas"], apron=18)
    # screen with helix
    c.rect(cx - 58, cy - 62, 116, 64, D["obs_d"], r=10, sw=3)
    helix(c, cx - 48, cy - 30, cx + 48, cy - 30, 16, n=2)
    c.glow(cx, cy - 30, 60, D["jade"], 0.18)
    # print slot + the genepack sliding out
    c.rect(cx - 50, cy + 14, 100, 16, D["obs_d"], r=5, sw=2.6, hl=False)
    c.line(cx - 44, cy + 22, cx + 44, cy + 22, D["ember"], w=3)
    c.rect(cx - 30, cy + 26, 60, 38, D["bone"], r=6, sw=2.6)
    c.rect(cx - 22, cy + 34, 44, 12, D["jade"], r=4, sw=1.8, hl=False, sh=False)
    sigil(c, cx, cy + 56, 7, D["hell"])
    rivets(c, [(cx - 70, cy - 70), (cx + 70, cy - 70), (cx - 70, cy + 70), (cx + 70, cy + 70)])
    return c


def bank(tier):
    def fn(view, cells, masked):
        c = view_canvas((2, 1), view)
        f = slab(c, view, D["bas"], apron=16, m=None)
        W, H = f.w, f.h
        # row of capsule slots
        n = 4 + tier
        for i in range(n):
            x = W * 0.06 + i * (W * 0.88 / n)
            vx, vy, vw, vh = f.r(x + 3, H * 0.12, W * 0.88 / n - 6, H * 0.62)
            if view == "east":
                c.rect(vx, vy, vw, vh, D["obs_d"], r=6, sw=2.2, hl=False)
                c.rect(vx + 3, vy + vh * 0.2, vw * 0.6, vh * 0.6, D["jade"] if i % 2 == 0 else D["violet"], r=4, sw=0, hl=False, sh=False)
            else:
                vial(c, vx, vy, vw, vh, D["jade"] if i % 2 == 0 else D["violet"])
        # ember seam
        a = f.pt(W * 0.05, H * 0.86)
        b = f.pt(W * 0.95, H * 0.86)
        c.line(a[0], a[1], b[0], b[1], D["ember"], w=2.6)
        for side in (-1, 1):
            hx, hy = f.pt(W * (0.5 + side * 0.46), H * 0.05)
            horn(c, hx - side * 8, hy + 10, 22, side, None, TIER[3] if tier == 3 else None, sw=2.4)
        plate(c, c.W / 2, c.H - 14, tier)
        return c
    return fn


for _t in (1, 2, 3):
    reg(B + "DevilGeneBank_" + ROMAN[_t], bank(_t), kind="multi", cells=(2, 1))


@lambda f: reg(B + "DevilImplanter", f)
def implanter(view, cells, masked):
    c = Canvas(1, 1)
    c.ellipse(64, 108, 52, 16, D["bas_d"], sw=3)
    c.ellipse(64, 102, 46, 13, D["bas"], sw=2.6)
    c.rect(54, 46, 20, 58, D["obs"], r=6, sw=2.8)
    glowdot(c, 64, 78, 7, D["jade"])
    # syringe arm with a xenogerm cartridge
    c.rect(22, 24, 76, 22, D["bone"], r=8, sw=2.8)
    c.rect(30, 29, 46, 12, D["jade"], r=4, sw=0, hl=False, sh=False)
    c.line(98, 35, 120, 35, OUT, w=6)
    c.line(98, 35, 120, 35, "#b9b2a3", w=2.6)
    c.rect(12, 22, 12, 26, D["brass"], r=3, sw=2.4)
    horns(c, 64, 26, 20, 14, 0)
    sigil(c, 64, 100, 8, D["ember"])
    return c


@lambda f: reg(B + "DevilGrowthVat", f, kind="multi", cells=(1, 2))
def growth_vat(view, cells, masked):
    c = view_canvas((1, 2), view)
    f = slab(c, view, D["obs"], apron=16, m=None)
    W, H = f.w, f.h
    x, y, w, h = f.r(W * 0.1, H * 0.08, W * 0.8, H * 0.84)
    c.rect(x, y, w, h, D["obs_d"], r=22, sw=3)
    c.rect(x + 6, y + 6, w - 12, h - 12, D["hell"], r=18, sw=0, hl=False, sh=False)
    c.glow(x + w / 2, y + h / 2, max(w, h) * 0.45, D["ember"], 0.35)
    for k in range(5):
        bx, by = f.pt(W * (0.3 + 0.1 * (k % 3)), H * (0.2 + 0.15 * k))
        c.circle(bx, by, 3 + k % 2 * 2, light(D["hell"], .35), sw=1.2, hl=False, sh=False)
    for side in (-1, 1):
        hx, hy = f.pt(W * (0.5 + side * 0.3), H * 0.02)
        if view == "east":
            hx, hy = (c.W / 2 + side * 26, 22)
        horn(c, hx, hy + 6, 18, side, None, TIER[3], sw=2.2)
    sigil(c, c.W / 2, c.H - 14, 8, D["ember"], D["obs_d"])
    return c


def band(tier):
    # Art pass 24.11. (screenshot suite dndm.shots): the old node was a slim mast on a small plinth and read as a 1x1 thing on a
    # 2x2 footprint. Now a wide base with two relay boxes fills the footprint; mast and rings are bigger.
    def fn(view, cells, masked):
        c = Canvas(2, 2)
        W = c.W
        cx, cy = W / 2, W / 2 + 10
        plinth(c, cx, cy + 30, 104, D["bas"], apron=20)
        # relay boxes left and right, cabled to the mast
        for s in (-1, 1):
            bx = cx + s * 72
            c.line(bx, cy + 18, cx + s * 16, cy + 18, OUT, w=8)
            c.line(bx, cy + 18, cx + s * 16, cy + 18, D["violet_l"], w=3.4)
            c.rect(bx - 22, cy - 4, 44, 50, D["obs"], r=8, sw=3)
            c.rect(bx - 14, cy + 4, 28, 14, D["obs_d"], r=4, sw=2, hl=False)
            glowdot(c, bx, cy + 11, 5, D["violet_l"] if s < 0 else D["ember"])
            for k in range(3):
                c.dot(bx - 9 + k * 9, cy + 32, 2.6, D["brass"])
        # mast
        c.rect(cx - 16, 40, 32, cy, D["obs"], r=7, sw=3.2)
        c.rect(cx - 8, 52, 16, cy - 24, D["obs_d"], r=4, sw=2, hl=False)
        # signal rings
        for k in range(tier + 1):
            r = 42 + k * 24
            c.raw('<path d="M%.1f %.1f A%.1f %.1f 0 0 1 %.1f %.1f" fill="none" stroke="%s" stroke-width="%.1f" stroke-linecap="round"/>'
                  % (cx - r * 0.82, 54 - r * 0.12, r, r, cx + r * 0.82, 54 - r * 0.12, OUT, 9))
            c.raw('<path d="M%.1f %.1f A%.1f %.1f 0 0 1 %.1f %.1f" fill="none" stroke="%s" stroke-width="%.1f" stroke-linecap="round"/>'
                  % (cx - r * 0.82, 54 - r * 0.12, r, r, cx + r * 0.82, 54 - r * 0.12, D["ember"] if k % 2 == 0 else D["violet_l"], 4.6))
        glowdot(c, cx, 46, 14, D["ember"])
        horns(c, cx, 38, 26, 12, tier)
        sigil(c, cx, cy + 34, 18, D["ember"], D["obs_d"])
        plate(c, cx, W - 18, tier)
        return c
    return fn


for _t in (1, 2, 3):
    reg(B + "DevilBandNode_" + ROMAN[_t], band(_t), cells=(2, 2))


@lambda f: reg(B + "DevilGestator", f, cells=(2, 2))
def gestator(view, cells, masked):
    c = Canvas(2, 2)
    W = c.W
    cx, cy = W / 2, W / 2 - 4
    plinth(c, cx, cy, 104, D["bas"], apron=20)
    # tank
    c.circle(cx, cy, 70, TIER[3], sw=3.4)
    c.circle(cx, cy, 62, D["obs_d"], sw=2.6, hl=False, sh=False)
    c.circle(cx, cy, 54, D["hell"], sw=0, hl=False, sh=False)
    c.glow(cx, cy, 90, D["ember"], 0.35)
    # mech silhouette: dome head with one eye, shoulders, two legs
    for side in (-1, 1):
        c.line(cx + side * 12, cy + 14, cx + side * 20, cy + 40, OUT, w=9)
        c.line(cx + side * 12, cy + 14, cx + side * 20, cy + 40, D["obs_l"], w=5)
        c.line(cx + side * 26, cy - 2, cx + side * 36, cy + 20, OUT, w=8)
        c.line(cx + side * 26, cy - 2, cx + side * 36, cy + 20, D["obs_l"], w=4.5)
    c.rect(cx - 28, cy - 8, 56, 26, D["obs"], r=8, sw=3)
    c.path("M%.1f %.1f A26 24 0 0 1 %.1f %.1f Z" % (cx - 24, cy - 6, cx + 24, cy - 6), D["bas_l"], sw=3)
    glowdot(c, cx, cy - 18, 6, D["ember_l"])
    for a in range(0, 360, 45):
        r = math.radians(a)
        c.dot(cx + math.cos(r) * 66, cy + math.sin(r) * 66, 3, D["brass"])
    for ax in (-1, 1):
        horn(c, cx + ax * 70, cy - 70, 30, ax, None, TIER[3])
    sigil(c, cx, cy + 92, 10, D["ember"], D["obs_d"])
    return c


def recharger(tier):
    # Art pass 24.11.: the charger body was 0.38 of the cell wide and read as a speck at game zoom; now a broad charging post on a pad.
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.ellipse(64, 106, 54, 16, D["bas_d"], sw=3)
        c.ellipse(64, 101, 46, 12, D["bas"], sw=2.4)
        c.rect(26, 26, 76, 78, D["obs"], r=12, sw=3.2)
        c.rect(36, 36, 56, 52, D["obs_d"], r=8, sw=2.4, hl=False)
        for s in (-1, 1):
            c.rect(64 + s * 44 - 5, 48, 10, 30, D["brass"], r=3, sw=2.2)
        bolt = [(72, 38), (50, 68), (63, 68), (56, 92), (80, 58), (67, 58), (75, 38)]
        c.glow(64, 62, 44, D["sun"], 0.45)
        c.poly(bolt, D["sun"], sw=2.6)
        horns(c, 64, 28, 22, 14, tier)
        plate(c, 64, 114, tier)
        return c
    return fn


for _t in (1, 2, 3):
    reg(B + "DevilRecharger_" + ROMAN[_t], recharger(_t))


# ================================================================ gene icons (128 px, transparent, badge + symbol + tier pips)
def badge(c, tier):
    pts = octagon(64, 66, 52, 0.3)
    c.poly(pts, D["obs"], sw=4)
    c.poly(octagon(64, 66, 45, 0.3), D["obs_d"], sw=0)
    rim = TIER[tier] if tier else D["hell"]
    c.raw('<polygon points="%s" fill="none" stroke="%s" stroke-width="3.2"/>' % (" ".join("%.1f,%.1f" % p for p in octagon(64, 66, 48.5, 0.3)), rim))
    for side in (-1, 1):
        horn(c, 64 + side * 30, 22, 20, side, None, TIER[3] if tier == 3 else None, sw=2.2)
    if tier:
        pips(c, 64, 108, tier, r=4.6, gap=13)


def s_hammer(c):
    c.line(46, 88, 76, 52, OUT, w=11)
    c.line(46, 88, 76, 52, D["brass"], w=6)
    c.poly([(62, 42), (86, 62), (96, 52), (72, 32)], D["bas_l"], sw=3)


def s_book(c):
    c.path("M36 50 Q50 44 64 52 L64 90 Q50 82 36 88 Z", D["bone"], sw=3)
    c.path("M92 50 Q78 44 64 52 L64 90 Q78 82 92 88 Z", D["bone_d"], sw=3)
    for y in (60, 68, 76):
        c.line(42, y, 58, y + 2, D["obs_l"], w=1.6)
        c.line(70, y + 2, 86, y, D["obs_l"], w=1.6)


def s_shield(c, mark="drop"):
    c.path("M64 38 L90 46 Q90 78 64 94 Q38 78 38 46 Z", D["jade"], sw=3.4)
    if mark == "drop":
        c.path("M64 52 Q74 66 70 74 Q64 82 58 74 Q54 66 64 52 Z", D["hell_l"], sw=2.2)
    else:
        c.rect(59, 52, 10, 30, D["bone"], r=2, sw=2, hl=False)
        c.rect(49, 62, 30, 10, D["bone"], r=2, sw=2, hl=False)


def s_heart(c):
    c.path("M64 92 L40 66 Q32 54 42 46 Q54 38 64 52 Q74 38 86 46 Q96 54 88 66 Z", D["hell_l"], sw=3.4)
    c.line(52, 62, 76, 62, D["bone"], w=3)
    for x in (56, 64, 72):
        c.line(x, 57, x, 67, D["bone"], w=2)


def s_crate(c):
    c.rect(40, 50, 48, 40, D["brass_d"], r=4, sw=3)
    c.line(40, 70, 88, 70, OUT, w=2.4)
    c.line(64, 50, 64, 90, OUT, w=2.4)
    c.path("M64 32 L74 44 L68 44 L68 50 L60 50 L60 44 L54 44 Z", D["ember"], sw=2)


def s_bowl(c):
    c.path("M36 62 L92 62 Q90 90 64 90 Q38 90 36 62 Z", D["bone"], sw=3)
    c.ellipse(64, 62, 28, 6, D["ember_d"], sw=2.4, hl=False, sh=False)
    for x in (54, 64, 74):
        c.raw('<path d="M%d 54 q4 -6 0 -12" fill="none" stroke="%s" stroke-width="2.4" stroke-linecap="round"/>' % (x, D["bone_d"]))


def s_eye(c, closed=True):
    if closed:
        c.raw('<path d="M36 64 Q64 84 92 64" fill="none" stroke="%s" stroke-width="7" stroke-linecap="round"/>' % OUT)
        c.raw('<path d="M36 64 Q64 84 92 64" fill="none" stroke="%s" stroke-width="3.5" stroke-linecap="round"/>' % D["bone"])
        for x, y in ((46, 72), (64, 76), (82, 72)):
            c.line(x, y, x - 2, y + 9, D["bone"], w=2.4)
        c.raw('<text x="78" y="50" font-family="Arial" font-weight="bold" font-size="18" fill="%s">z</text>' % D["violet_l"])
    else:
        c.path("M34 66 Q64 40 94 66 Q64 92 34 66 Z", D["bone"], sw=3.2)
        c.circle(64, 66, 12, D["ember"], sw=2.4, hl=False, sh=False)
        c.dot(64, 66, 5, OUT)
        for x, y in ((40, 44), (88, 44)):
            c.dot(x, y, 3, D["sun"])


def s_bolt(c, col=None):
    c.poly([(70, 34), (50, 68), (62, 68), (56, 96), (80, 58), (67, 58), (74, 34)], col or D["sun"], sw=3)


def s_brain(c, up=True):
    c.path("M44 76 Q34 66 42 54 Q44 42 58 42 Q64 36 72 42 Q86 42 88 56 Q94 66 84 76 Z", D["violet"], sw=3.2)
    c.raw('<path d="M64 44 L64 76 M50 56 q6 4 0 10 M78 56 q-6 4 0 10" fill="none" stroke="%s" stroke-width="2.4"/>' % D["violet_l"])
    if up:
        for r in (8, 15):
            c.raw('<path d="M%.1f 36 A%d %d 0 0 1 %.1f 36" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>'
                  % (64 - r, r, r, 64 + r, D["ember"]))
        c.path("M58 98 L70 98 L70 90 L77 90 L64 78 L51 90 L58 90 Z", D["ember"], sw=2)
    else:
        c.path("M58 78 L70 78 L70 86 L77 86 L64 98 L51 86 L58 86 Z", D["jade"], sw=2)


def s_boot(c):
    c.path("M52 40 L68 40 L68 72 L88 78 Q92 90 84 90 L50 90 Z", D["hell"], sw=3)
    for y in (52, 64, 76):
        c.line(26, y, 42, y, D["ember"], w=3)


def s_crosshair(c):
    c.circle(64, 66, 24, D["obs_d"], sw=3)
    c.raw('<circle cx="64" cy="66" r="24" fill="none" stroke="%s" stroke-width="3"/>' % D["hell_l"])
    for a, b2, x2, y2 in ((64, 36, 64, 52), (64, 80, 64, 96), (34, 66, 50, 66), (78, 66, 94, 66)):
        c.line(a, b2, x2, y2, D["bone"], w=3.4)
    c.dot(64, 66, 4.5, D["ember"])


def s_dagger(c):
    c.poly([(64, 30), (76, 68), (52, 68)], D["bone"], sw=3)
    c.line(64, 36, 64, 64, D["bone_d"], w=2)
    c.rect(42, 68, 44, 10, D["brass"], r=3, sw=2.6)
    c.rect(58, 78, 12, 18, D["hell"], r=3, sw=2.6)


def s_star(c):
    pts = []
    for i in range(8):
        r = 30 if i % 2 == 0 else 11
        a = math.radians(i * 45 - 90)
        pts.append((64 + math.cos(a) * r, 66 + math.sin(a) * r))
    c.poly(pts, D["sun"], sw=3)
    c.dot(86, 46, 3.5, D["bone"])
    c.dot(42, 88, 3, D["bone"])


def s_grin(c):
    c.circle(64, 66, 28, D["ember"], sw=3.4)
    c.dot(54, 60, 4, OUT)
    c.dot(74, 60, 4, OUT)
    c.raw('<path d="M48 70 Q64 88 80 70" fill="%s" stroke="%s" stroke-width="3"/>' % (D["bone"], OUT))


def s_hourglass(c):
    c.rect(42, 36, 44, 7, D["brass"], r=3, sw=2.4)
    c.rect(42, 89, 44, 7, D["brass"], r=3, sw=2.4)
    c.path("M48 43 L80 43 L66 66 L80 89 L48 89 L62 66 Z", D["ice"], sw=3)
    c.path("M54 47 L74 47 L64 62 Z", D["sun"], sw=0)


def s_skull(c):
    c.path("M44 64 Q44 38 64 38 Q84 38 84 64 L78 74 L78 86 L50 86 L50 74 Z", D["bone"], sw=3.2)
    c.circle(55, 62, 6, OUT, sw=0, hl=False, sh=False)
    c.circle(73, 62, 6, OUT, sw=0, hl=False, sh=False)
    for x in (58, 64, 70):
        c.line(x, 78, x, 86, OUT, w=2)
    c.raw('<ellipse cx="64" cy="32" rx="18" ry="5" fill="none" stroke="%s" stroke-width="3"/>' % D["sun"])


def s_bone(c):
    c.line(46, 84, 82, 48, OUT, w=13)
    c.line(46, 84, 82, 48, D["bone"], w=8)
    for x, y in ((42, 82), (48, 90), (80, 42), (88, 50)):
        c.circle(x, y, 7, D["bone"], sw=2.6, hl=False)


def s_cloud(c):
    c.path("M40 78 Q30 70 40 60 Q42 46 56 50 Q64 38 76 46 Q92 46 90 62 Q98 72 86 80 Z", D["jade_d"], sw=3)
    c.raw('<path d="M50 66 L60 74 L78 56" fill="none" stroke="%s" stroke-width="5" stroke-linecap="round" stroke-linejoin="round"/>' % D["bone"])


def s_temp(c):
    flame(c, 50, 90, 46, D["ember"], D["sun"])
    for a in range(0, 180, 60):
        r = math.radians(a)
        c.line(80 - math.cos(r) * 16, 60 - math.sin(r) * 16, 80 + math.cos(r) * 16, 60 + math.sin(r) * 16, D["frost"], w=3.4)


def s_diamond(c):
    c.poly([(64, 34), (90, 60), (64, 96), (38, 60)], D["ice"], sw=3.4)
    c.poly([(64, 34), (76, 60), (64, 96), (52, 60)], D["frost"], sw=0)


def s_bandage(c):
    c.raw('<g transform="rotate(-40 64 66)"><rect x="30" y="54" width="68" height="24" rx="11" fill="%s" stroke="%s" stroke-width="3"/>'
          '<rect x="52" y="56" width="24" height="20" fill="%s"/></g>' % (D["bone"], OUT, D["bone_d"]))
    for x, y in ((60, 64), (68, 68), (64, 72)):
        c.dot(x, y, 1.8, OUT)


def s_nofork(c):
    c.rect(60, 40, 8, 52, D["bone"], r=3, sw=2.6)
    for x in (52, 64, 76):
        c.line(x, 34, x, 50, D["bone"], w=4)
    c.line(52, 50, 76, 50, D["bone"], w=4)
    c.raw('<circle cx="64" cy="66" r="30" fill="none" stroke="%s" stroke-width="6"/>' % D["hell_l"])
    c.line(43, 45, 85, 87, D["hell_l"], w=6)


SYM = {
    "Work": s_hammer, "Learning": s_book, "Immunity": lambda c: s_shield(c, "drop"), "Healing": s_heart, "Carry": s_crate,
    "Hunger": s_bowl, "Sleep": lambda c: s_eye(c, True), "Pain": s_bolt, "PsyDown": lambda c: s_brain(c, False),
    "PsyUp": lambda c: s_brain(c, True), "Move": s_boot, "Aim": s_crosshair, "Melee": s_dagger, "Beauty": s_star, "Mood": s_grin,
    "Youth": s_hourglass, "Immortal": s_skull, "Disease": lambda c: s_shield(c, "cross"), "Senescence": s_bone, "Toxic": s_cloud,
    "Temperature": s_temp, "Unbreakable": s_diamond, "Scars": s_bandage, "Fast": s_nofork, "Insomnia": lambda c: s_eye(c, False),
}
TIERED = ["Work", "Learning", "Immunity", "Healing", "Carry", "Hunger", "Sleep", "Pain", "PsyDown", "PsyUp", "Move", "Aim", "Melee", "Beauty", "Mood"]


def gene_icon(fam, tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        badge(c, tier)
        SYM[fam](c)
        return c
    return fn


for _f in TIERED:
    for _t in (1, 2, 3):
        reg(I + "Gene_%s_%s" % (_f, ROMAN[_t]), gene_icon(_f, _t), ppc=128, grain=0)
for _f in SYM:
    if _f not in TIERED:
        reg(I + "Gene_%s" % _f, gene_icon(_f, 0), ppc=128, grain=0)
