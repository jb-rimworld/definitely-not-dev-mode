"""Anomaly area: Devil's Holding Platform, Warden, Bioferrite Harvester, Electroharvester, Research Lectern, Monolith Dial,
Ritual Focus, Ghoul Trough. Textures go to Common/Textures/DNDM/Anomaly/."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, mix, Canvas, pips, plate, horns, horn, flame, sigil, glowdot, vents, plinth, octagon, rivets, crack
from .reg import reg

AP = "DNDM/Anomaly/"
BIO = "#7a2e3a"     # bioferrite red-brown
BIO_L = "#b04a56"


def star_pts(cx, cy, r, n=5, rot=-90):
    return [(cx + math.cos(math.radians(rot + i * 360 / n)) * r, cy + math.sin(math.radians(rot + i * 360 / n)) * r) for i in range(n)]


# ---------------------------------------------------------------- holding platform (3x3)
def platform(tier):
    def fn(view, cells, masked):
        c = Canvas(3, 3)
        cx, cy = 192, 186
        plinth(c, cx, cy, 168, D["bas"], apron=18, k=0.3)
        c.poly(octagon(cx, cy, 140, 0.3), D["obs"], sw=3)
        rim = TIER[tier]
        c.raw('<circle cx="%d" cy="%d" r="%d" fill="none" stroke="%s" stroke-width="8"/>' % (cx, cy, 112, rim))
        c.raw('<circle cx="%d" cy="%d" r="%d" fill="none" stroke="%s" stroke-width="2.4"/>' % (cx, cy, 117, OUT))
        c.raw('<circle cx="%d" cy="%d" r="%d" fill="none" stroke="%s" stroke-width="2.4"/>' % (cx, cy, 107, OUT))
        # ember runes in the ring
        for i in range(10 + tier * 4):
            a = math.radians(i * 360 / (10 + tier * 4))
            x, y = cx + math.cos(a) * 94, cy + math.sin(a) * 94
            c.line(x - 4, y - 5, x + 4, y + 5, D["ember"], w=2.4)
        # binding star
        pts = star_pts(cx, cy, 82)
        order = [pts[i % 5] for i in (0, 2, 4, 1, 3, 0)]
        c.glow(cx, cy, 120, D["hell"], 0.25)
        c.pline(order, OUT, 7)
        c.pline(order, D["hell_l"] if tier < 3 else D["ember"], 4)
        # corner eyelets with chains
        for ax, ay in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            x, y = cx + ax * 128, cy + ay * 128
            c.circle(x, y, 16, D["brass"], sw=3)
            c.circle(x, y, 7, D["obs_d"], sw=2, hl=False, sh=False)
            for k in range(1, 4):
                lx, ly = x - ax * k * 14, y - ay * k * 14
                c.ellipse(lx, ly, 6, 4, D["pale"], sw=2, hl=False, sh=False)
        # horns on the north edge
        horns(c, cx, cy - 136, 34 + 4 * tier, 46, tier)
        plate(c, cx, cy + 150, tier, w=60 + tier * 14, h=20)
        return c
    return fn


# ---------------------------------------------------------------- warden (1x1: chained obelisk with a shut eye)
def warden(view, cells, masked):
    c = Canvas(1, 1)
    c.ellipse(64, 112, 40, 10, dark(D["bas"], .4), sw=0, hl=False, sh=False)
    c.poly([(42, 112), (48, 22), (64, 10), (80, 22), (86, 112)], D["obs"], sw=3.4)
    c.pline([(48, 106), (52, 26), (64, 16)], light(D["obs"], .25), 2)
    # shut eye
    c.raw('<path d="M46 56 Q64 72 82 56" fill="none" stroke="%s" stroke-width="4" stroke-linecap="round"/>' % D["ember"])
    for x in (52, 64, 76):
        c.line(x, 63 if x == 64 else 61, x + (0 if x == 64 else (x - 64) * 0.2), 70, D["ember"], w=2.4)
    c.glow(64, 60, 26, D["ember"], 0.3)
    # chain wrapped across
    for i in range(7):
        x = 34 + i * 10
        y = 84 + (i - 3) * 2
        c.ellipse(x, y, 6, 4, D["pale"], sw=2, hl=False, sh=False)
    horns(c, 64, 22, 20, 12, 0)
    return c


# ---------------------------------------------------------------- bioferrite harvester (1x1: glass tank of bioferrite)
def bioferrite(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.rect(16, 92, 96, 26, D["bas_d"], r=8, sw=3, hl=False)
        c.rect(16, 86, 96, 26, D["bas"], r=8, sw=3)
        # glass tank
        c.rect(30, 16, 68, 76, mix(D["ice"], D["obs"], .65), r=14, sw=3.4)
        lvl = {1: 52, 2: 40, 3: 28}[tier]
        c.rect(34, lvl, 60, 88 - lvl, BIO, r=10, sw=0, hl=False, sh=False)
        c.line(38, lvl + 3, 90, lvl + 3, BIO_L, w=2.4)
        for bx, by in ((48, 74), (70, 66), (60, 80)):
            if by > lvl + 6:
                c.circle(bx, by, 3.2, BIO_L, sw=0, hl=False, sh=False)
        c.line(40, 22, 40, 82, light(D["ice"], .3), w=2.2)
        # pipes
        c.line(98, 40, 116, 40, OUT, w=9)
        c.line(98, 40, 116, 40, D["brass_d"], w=5)
        horns(c, 64, 18, 18 + 3 * tier, 22, tier)
        plate(c, 64, 99, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- electroharvester (1x1: coil with lightning)
def electro(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        plinth(c, 64, 82, 40, D["bas"], apron=10)
        c.rect(48, 26, 32, 58, D["obs"], r=8, sw=3)
        for k in range(5):
            y = 32 + k * 10
            c.line(46, y, 82, y + 4, TIER[tier], w=3.4)
        c.circle(64, 22, 12, D["violet"], sw=2.6)
        c.glow(64, 22, 30 + 4 * tier, D["violet_l"], 0.5)
        for s in (-1, 1):
            pts = [(64 + s * 10, 18), (64 + s * 26, 10), (64 + s * 22, 22), (64 + s * 38, 16)]
            c.pline(pts, D["violet_l"], 2.6)
        horn(c, 40, 74, 18, -1, None, TIER[3] if tier == 3 else None)
        horn(c, 88, 74, 18, 1, None, TIER[3] if tier == 3 else None)
        plate(c, 64, 110, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- research lectern (1x1: open tome on a stand)
def lectern(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.rect(48, 70, 32, 44, D["bas"], r=6, sw=3)
        c.rect(36, 108, 56, 12, D["bas_d"], r=4, sw=3, hl=False)
        c.poly([(16, 62), (64, 48), (112, 62), (104, 82), (24, 82)], D["hell_d"], sw=3.4)
        c.poly([(22, 60), (62, 50), (62, 76), (26, 78)], D["bone"], sw=2.6)
        c.poly([(66, 50), (106, 60), (102, 78), (66, 76)], D["bone"], sw=2.6)
        for k in range(4):
            c.line(28, 60 + k * 4.5, 56, 54 + k * 4.5, D["bone_d"], w=1.6)
            c.line(72, 54 + k * 4.5, 100, 60 + k * 4.5, D["bone_d"], w=1.6)
        sigil(c, 84, 70, 6, D["hell"])
        # candle
        c.rect(14, 22, 10, 26, D["bone"], r=3, sw=2.2)
        flame(c, 19, 22, 14)
        c.glow(19, 14, 18, D["ember"], 0.4)
        # quill
        c.line(92, 44, 112, 14, OUT, w=4)
        c.line(92, 44, 112, 14, D["obs_l"], w=2)
        horns(c, 64, 48, 14 + 2 * tier, 10, tier)
        plate(c, 64, 96, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- monolith dial (1x1)
def dial(view, cells, masked):
    c = Canvas(1, 1)
    plinth(c, 64, 70, 46, D["bas"], apron=10)
    c.circle(64, 66, 36, D["bone"], sw=3)
    for i in range(5):
        a = math.radians(200 + i * 35)
        c.line(64 + math.cos(a) * 26, 66 + math.sin(a) * 26, 64 + math.cos(a) * 32, 66 + math.sin(a) * 32, OUT, w=2.6)
    # small monolith in the middle
    c.poly([(58, 84), (60, 50), (64, 46), (68, 50), (70, 84)], D["obs"], sw=2.4)
    c.line(64, 54, 64, 78, D["ember"], w=1.8)
    # needle
    c.line(64, 66, 88, 46, D["hell"], w=4)
    c.dot(64, 66, 4, OUT)
    # hold lever
    c.rect(98, 74, 12, 30, D["obs"], r=4, sw=2.4)
    c.circle(104, 72, 7, D["hell_l"], sw=2.2)
    horns(c, 64, 32, 20, 18, 0)
    return c


# ---------------------------------------------------------------- ritual focus (1x1: tripod brazier with void flame)
def focus(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        for x0, x1 in ((40, 52), (88, 76), (64, 64)):
            c.line(x0, 116, x1, 70, OUT, w=7)
            c.line(x0, 116, x1, 70, D["brass_d"], w=4)
        c.ellipse(64, 70, 34, 12, D["obs"], sw=3)
        c.ellipse(64, 66, 28, 8, D["obs_d"], sw=2, hl=False, sh=False)
        c.glow(64, 46, 40 + 6 * tier, D["violet"], 0.5)
        flame(c, 64, 68, 40 + 8 * tier, D["violet"], D["violet_l"])
        for i in range(tier):
            a = math.radians(-90 + (i - (tier - 1) / 2) * 50)
            c.circle(64 + math.cos(a) * 46, 52 + math.sin(a) * 30, 4, D["ember"], sw=1.6, hl=False, sh=False)
        horns(c, 64, 66, 16, 26, tier)
        plate(c, 64, 100, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- ghoul trough (2x1, empty)
def trough(view, cells, masked):
    if view == "east":
        c = view_canvas((2, 1), view)
        c.rect(30, 14, 84, 232, D["bas_d"], r=16, sw=3.6, hl=False)
        c.rect(30, 6, 84, 232, D["bas"], r=16, sw=3.6)
        c.rect(42, 22, 60, 190, D["obs_d"], r=12, sw=3, hl=False)
        crack(c, [(62, 40), (70, 90), (60, 130), (68, 176), (64, 206)], D["hell_l"], 2)
        c.rect(36, 14, 8, 204, D["bone"], r=4, sw=2.2, hl=False)
        c.line(78, 150, 86, 180, OUT, w=8)
        c.line(78, 150, 86, 180, D["bone"], w=5)
        for x, y in ((78, 150), (86, 180)):
            c.circle(x - 2, y, 4, D["bone"], sw=1.6, hl=False, sh=False)
            c.circle(x + 3, y, 4, D["bone"], sw=1.6, hl=False, sh=False)
        horn(c, 72, 16, 26, -1)
        horn(c, 76, 16, 26, 1)
        sigil(c, 72, 226, 9, D["ember"])
        return c
    c = Canvas(2, 1)
    c.rect(14, 40, 228, 76, D["bas_d"], r=16, sw=3.6, hl=False)
    c.rect(14, 30, 228, 76, D["bas"], r=16, sw=3.6)
    c.rect(30, 42, 196, 46, D["obs_d"], r=12, sw=3, hl=False)
    crack(c, [(50, 66), (90, 72), (128, 62), (170, 70), (206, 64)], D["hell_l"], 2)
    # bone rim and a lonely bone
    c.rect(26, 36, 204, 8, D["bone"], r=4, sw=2.2, hl=False)
    c.line(150, 78, 180, 72, OUT, w=8)
    c.line(150, 78, 180, 72, D["bone"], w=5)
    for x, y in ((150, 78), (180, 72)):
        c.circle(x, y - 2, 4, D["bone"], sw=1.6, hl=False, sh=False)
        c.circle(x, y + 3, 4, D["bone"], sw=1.6, hl=False, sh=False)
    horn(c, 22, 36, 26, -1)
    horn(c, 234, 36, 26, 1)
    sigil(c, 128, 98, 9, D["ember"])
    return c


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg(AP + "DevilHoldingPlatform_" + tn, platform(t), cells=(3, 3))
    reg(AP + "DevilBioferriteHarvester_" + tn, bioferrite(t))
    reg(AP + "DevilElectroharvester_" + tn, electro(t))
    reg(AP + "DevilResearchLectern_" + tn, lectern(t))
    reg(AP + "DevilRitualFocus_" + tn, focus(t))
reg(AP + "DevilWarden", warden)
reg(AP + "DevilMonolithDial", dial)
reg(AP + "DevilGhoulTrough", trough, kind="multi", cells=(2, 1))
