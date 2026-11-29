"""2.2 area Armory (Devil's): the Devil's Armory bench (3x1, south/east/north), 27 weapons (128 px, read at 64 px in a pawn's hands),
18 apparel ground icons (64 px, tinted parts masked: the Mk. colour copper/silver/gold is the item's colour) and the area icon.

Weapon orientation follows vanilla: guns lie horizontally with the muzzle to the right (the game turns them to the aim angle);
melee weapons lie on the diagonal with the hilt at the lower left and the point at the upper right.
Tier marks: Mk. I copper, Mk. II silver, Mk. III gold bands (kit TIER), 1 / 2 / 3 ember pips, Mk. III gold horn tips and a hotter glow.
Worn apparel uses the vanilla worn textures (tinted), so only the ground icons are drawn here.
"""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, Canvas, horn, horns, flame, sigil, glowdot, view_canvas, plate, pips
from .kit import slab
from .reg import reg

P = "Things/DNDM/Armory/"
CLOTH = "#e4dfd8"     # light neutral: multiplied by the item colour (mask red)


def hot(t):
    """the glow colour of a tier: ember, brighter ember, sun"""
    return {1: D["ember"], 2: D["ember_l"], 3: D["sun"]}[t]


def band(c, x, y, w, h, t, r=2):
    c.rect(x, y, w, h, TIER[t], r=r, sw=2.4, hl=False, sh=False)


def pip_row(c, x, y, t, r=3.2, gap=8.5, vertical=False):
    for i in range(t):
        o = (i - (t - 1) / 2) * gap
        px, py = (x, y + o) if vertical else (x + o, y)
        c.circle(px, py, r, hot(t), sw=1.6, hl=False, sh=False)


def small_horn(c, x, y, s, side, t):
    horn(c, x, y, s, side, None, TIER[3] if t == 3 else None, sw=2.2)


# =============================================================================================================== guns (muzzle right)
def gun_pistol(c, t):
    c.glow(110, 52, 14 + 4 * t, hot(t), 0.25 + 0.1 * t)
    # grip (devil-red), frame, cylinder, heavy barrel
    c.poly([(34, 60), (54, 60), (50, 94), (28, 92)], D["hell_d"], sw=3.2)
    c.line(36, 70, 47, 70, D["brass"], w=2.2); c.line(34, 80, 46, 80, D["brass"], w=2.2)
    c.rect(30, 42, 34, 24, D["bas"], r=5, sw=3.4)
    c.rect(48, 38, 26, 30, D["obs"], r=7, sw=3.4)
    for k in range(3):
        c.line(52 + k * 8, 42, 52 + k * 8, 64, D["obs_l"], w=2.2)
    c.rect(70, 42, 44, 18, D["obs"], r=4, sw=3.4)
    c.line(76, 51, 104, 51, hot(t), w=3)
    band(c, 104, 41, 10, 20, t)
    c.raw('<path d="M44 66 Q44 80 58 78" fill="none" stroke="%s" stroke-width="3.4" stroke-linecap="round"/>' % OUT)
    small_horn(c, 36, 44, 16, -1, t)
    pip_row(c, 61, 33, t)


def gun_rifle(c, t):
    c.glow(118, 54, 12 + 4 * t, hot(t), 0.25 + 0.1 * t)
    c.poly([(4, 52), (30, 48), (34, 68), (8, 78)], D["hell_d"], sw=3.2)
    c.line(10, 58, 28, 56, D["brass"], w=2.2)
    c.poly([(48, 64), (60, 64), (66, 90), (54, 92)], D["brass_d"], sw=3.0)
    c.poly([(36, 62), (48, 62), (42, 82), (30, 80)], D["hell_d"], sw=3.0)
    c.rect(28, 44, 52, 22, D["obs"], r=5, sw=3.4)
    c.rect(76, 49, 48, 11, D["obs_d"], r=3, sw=3.2)
    c.rect(70, 45, 34, 19, D["bas"], r=4, sw=3.2)
    for k in range(4):
        c.line(76 + k * 7, 50, 76 + k * 7, 59, hot(t), w=2.4)
    band(c, 114, 47, 9, 15, t)
    c.line(34, 42, 72, 42, D["brass"], w=3)
    small_horn(c, 40, 42, 14, -1, t)
    small_horn(c, 64, 42, 14, 1, t)
    pip_row(c, 52, 55, t)


def gun_sniper(c, t):
    c.glow(122, 56, 10 + 4 * t, hot(t), 0.25 + 0.1 * t)
    c.poly([(2, 54), (28, 50), (32, 66), (6, 74)], D["hell_d"], sw=3.0)
    c.poly([(34, 62), (44, 62), (40, 80), (30, 78)], D["hell_d"], sw=3.0)
    c.rect(26, 50, 40, 15, D["obs"], r=4, sw=3.2)
    c.rect(62, 53, 64, 8, D["obs_d"], r=3, sw=3.0)
    band(c, 118, 51, 8, 12, t)
    band(c, 86, 51, 6, 12, t)
    # scope with a glowing lens
    c.line(42, 50, 42, 44, OUT, w=3); c.line(62, 50, 62, 44, OUT, w=3)
    c.rect(32, 32, 42, 13, D["bas"], r=5, sw=3.2)
    c.circle(76, 38, 6.5, hot(t), sw=2.6, hl=False, sh=False)
    c.dot(74, 36, 2.2, light(hot(t), .6))
    small_horn(c, 36, 33, 12, -1, t)
    pip_row(c, 46, 57, t)


def gun_minigun(c, t):
    c.glow(118, 58, 14 + 4 * t, hot(t), 0.25 + 0.1 * t)
    c.rect(6, 58, 22, 24, D["brass_d"], r=4, sw=3.0)
    c.line(12, 64, 22, 64, D["ember_d"], w=2.2); c.line(12, 72, 22, 72, D["ember_d"], w=2.2)
    c.poly([(30, 72), (44, 72), (40, 94), (28, 92)], D["hell_d"], sw=3.0)
    c.rect(24, 42, 42, 32, D["bas"], r=6, sw=3.4)
    for k, y in enumerate((45, 54, 63)):
        c.rect(62, y, 54, 8, D["obs_d"], r=3, sw=2.8)
    c.rect(106, 42, 10, 31, TIER[t], r=3, sw=2.6, hl=False, sh=False)
    c.rect(60, 40, 10, 35, D["obs"], r=3, sw=2.8)
    c.raw('<path d="M30 42 Q44 22 58 42" fill="none" stroke="%s" stroke-width="7" stroke-linecap="round"/>' % OUT)
    c.raw('<path d="M30 42 Q44 22 58 42" fill="none" stroke="%s" stroke-width="3.4" stroke-linecap="round"/>' % D["brass"])
    for k in range(3):
        c.line(32 + k * 9, 52, 32 + k * 9, 66, hot(t), w=2.4)
    pip_row(c, 45, 70, t)
    small_horn(c, 26, 44, 13, -1, t)


def gun_launcher(c, t):
    c.glow(118, 57, 16 + 5 * t, hot(t), 0.3 + 0.1 * t)
    c.poly([(48, 68), (60, 68), (56, 92), (44, 90)], D["hell_d"], sw=3.0)
    c.rect(6, 38, 16, 38, D["bas"], r=4, sw=3.2)
    c.rect(16, 42, 92, 30, D["obs"], r=12, sw=3.4)
    c.line(26, 50, 96, 50, D["obs_l"], w=2.4)
    band(c, 34, 41, 8, 32, t, r=3)
    band(c, 86, 41, 8, 32, t, r=3)
    # the rocket head in the mouth
    c.path("M106 46 L118 46 Q128 57 118 68 L106 68 Z", D["hell"], sw=3.0)
    c.dot(116, 52, 2.4, light(D["hell"], .5))
    flame(c, 14, 92, 16 + 3 * t, hot(t))
    c.rect(54, 32, 18, 10, D["bas"], r=3, sw=2.6)
    small_horn(c, 58, 34, 12, -1, t)
    small_horn(c, 68, 34, 12, 1, t)
    pip_row(c, 62, 62, t)


# =============================================================================================================== melee (drawn flat, then put on the diagonal)
def melee_frame(c, draw, t):
    """draw() paints a horizontal weapon (hilt left at x~0, tip right at x~150, centre line y=64) in local units;
    the group is rotated so the tip points to the upper right."""
    c.raw('<g transform="rotate(-45 64 64)">')
    draw(c, t)
    c.raw('</g>')


def blade(c, t):
    c.glow(118, 64, 18 + 4 * t, hot(t), 0.18 + 0.08 * t)
    c.circle(-8, 64, 8, TIER[t], sw=2.8)
    c.rect(-4, 59, 30, 10, D["hell_d"], r=3, sw=2.8)
    for x in (4, 12, 20):
        c.line(x, 59, x, 69, D["brass"], w=2)
    c.rect(24, 46, 8, 36, D["brass"], r=3, sw=2.8)
    small_horn(c, 28, 47, 12, 1, t)
    c.poly([(32, 55), (124, 55), (148, 64), (124, 73), (32, 73)], D["obs"], sw=3.2)
    c.line(36, 64, 128, 64, hot(t), w=3)
    c.line(36, 58, 120, 58, light(D["obs"], .35), w=1.8)
    pip_row(c, 44, 64, t, r=2.6, gap=7)


def hammer(c, t):
    c.glow(112, 64, 20 + 4 * t, hot(t), 0.18 + 0.08 * t)
    c.circle(-4, 64, 6, TIER[t], sw=2.6)
    c.rect(0, 60, 98, 8, D["bas"], r=3, sw=2.8)
    for x in (8, 18, 28):
        c.line(x, 60, x, 68, D["brass"], w=2)
    c.rect(92, 45, 34, 38, D["obs"], r=6, sw=3.4)
    c.rect(96, 50, 26, 6, TIER[t], r=2, sw=2.0, hl=False, sh=False)
    c.rect(96, 72, 26, 6, TIER[t], r=2, sw=2.0, hl=False, sh=False)
    c.line(109, 58, 109, 70, hot(t), w=4)
    small_horn(c, 98, 46, 9, -1, t)
    small_horn(c, 120, 46, 9, 1, t)
    pip_row(c, 50, 64, t, r=2.4, gap=7)


def spear(c, t):
    c.glow(130, 64, 16 + 4 * t, hot(t), 0.2 + 0.08 * t)
    c.rect(-14, 60.5, 124, 7, D["hell_d"], r=3, sw=2.6)
    for x in (-4, 40, 96):
        c.rect(x, 58, 6, 12, D["brass"], r=2, sw=2, hl=False, sh=False)
    band(c, 104, 56, 8, 16, t)
    c.poly([(110, 64), (124, 52), (150, 64), (124, 76)], D["obs"], sw=3.2)
    c.line(116, 64, 142, 64, hot(t), w=3)
    small_horn(c, 108, 58, 11, -1, t)
    pip_row(c, 20, 64, t, r=2.4, gap=7)


def dagger(c, t):
    c.glow(100, 60, 16 + 4 * t, hot(t), 0.2 + 0.08 * t)
    c.circle(16, 64, 7, TIER[t], sw=2.6)
    c.rect(20, 59, 26, 10, D["hell_d"], r=3, sw=2.6)
    c.line(30, 59, 30, 69, D["brass"], w=2); c.line(38, 59, 38, 69, D["brass"], w=2)
    c.rect(44, 50, 7, 28, D["brass"], r=2, sw=2.6)
    # a curved fang: bone blade with a glowing edge
    c.path("M51 56 Q90 50 120 40 Q104 64 51 72 Z", D["bone"], sw=3.2)
    c.raw('<path d="M56 66 Q88 62 112 46" fill="none" stroke="%s" stroke-width="2.6" stroke-linecap="round"/>' % hot(t))
    pip_row(c, 33, 64, t, r=2.2, gap=6)


WEAPONS = {"Pistol": gun_pistol, "Rifle": gun_rifle, "Sniper": gun_sniper, "Minigun": gun_minigun, "Launcher": gun_launcher,
           "Blade": blade, "Hammer": hammer, "Spear": spear, "Dagger": dagger}
MELEE = {"Blade", "Hammer", "Spear", "Dagger"}


def weapon(fam, t):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        if fam in MELEE:
            melee_frame(c, WEAPONS[fam], t)
        else:
            WEAPONS[fam](c, t)
        return c
    return fn


# =============================================================================================================== apparel ground icons (masked)
def app_shirt(c, t):
    c.poly([(30, 34), (50, 26), (64, 34), (78, 26), (98, 34), (112, 56), (96, 64), (92, 56), (92, 104), (36, 104), (36, 56), (32, 64), (16, 56)],
           CLOTH, sw=3.4, m="a")
    c.raw('<path d="M50 27 Q64 42 78 27" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % OUT)
    sigil(c, 64, 70, 13, hot(t), D["obs_d"])


def app_duster(c, t):
    c.poly([(40, 22), (64, 30), (88, 22), (104, 40), (108, 110), (72, 112), (64, 60), (56, 112), (20, 110), (24, 40)], CLOTH, sw=3.4, m="a")
    c.poly([(48, 22), (64, 40), (80, 22), (64, 30)], dark(CLOTH, .25), sw=2.6, m="a")
    for y in (52, 66, 80):
        c.circle(70, y, 3.2, D["brass"], sw=1.6, hl=False, sh=False)
    c.line(64, 60, 64, 112, OUT, w=2.6)


def app_vest(c, t):
    c.poly([(34, 26), (54, 26), (64, 46), (74, 26), (94, 26), (100, 104), (28, 104)], CLOTH, sw=3.4, m="a")
    for x, y in ((40, 56), (70, 56), (40, 80), (70, 80)):
        c.rect(x, y, 20, 18, dark(CLOTH, .2), r=3, sw=2.4, m="a")
    for x, y in ((44, 60), (56, 60), (74, 60), (86, 60)):
        c.circle(x, y, 1.8, D["brass"], sw=0, hl=False, sh=False)


def app_marine(c, t):
    c.circle(26, 44, 16, CLOTH, sw=3.2, m="a")
    c.circle(102, 44, 16, CLOTH, sw=3.2, m="a")
    c.poly([(36, 30), (92, 30), (98, 86), (84, 108), (44, 108), (30, 86)], CLOTH, sw=3.4, m="a")
    c.line(40, 70, 88, 70, dark(CLOTH, .3), w=2.6, m=None)
    c.line(44, 88, 84, 88, dark(CLOTH, .3), w=2.6, m=None)
    c.circle(64, 52, 9, D["obs_d"], sw=2.4, hl=False, sh=False)
    c.glow(64, 52, 16, hot(t), 0.45)
    c.circle(64, 52, 5, hot(t), sw=0, hl=False, sh=False)
    horns(c, 64, 30, 16, 20, t)


def app_helmet(c, t):
    c.path("M26 78 Q26 26 64 26 Q102 26 102 78 L94 100 L34 100 Z", CLOTH, sw=3.4, m="a")
    c.rect(38, 58, 52, 14, D["obs_d"], r=6, sw=2.8, hl=False)
    c.glow(64, 65, 26, hot(t), 0.35)
    c.line(44, 65, 84, 65, hot(t), w=4)
    c.line(64, 76, 64, 98, dark(CLOTH, .3), w=2.6)
    horns(c, 64, 34, 18, 22, t)


def app_shieldbelt(c, t):
    c.raw('<path d="M14 66 Q64 92 114 66" fill="none" stroke="%s" stroke-width="20" stroke-linecap="round"/>' % OUT)
    c.raw('<path d="M14 66 Q64 92 114 66" fill="none" stroke="%s" stroke-width="13" stroke-linecap="round"/>' % CLOTH)
    c.mask.append('<path d="M14 66 Q64 92 114 66" fill="none" stroke="#ff0000" stroke-width="13" stroke-linecap="round"/>')
    c.rect(46, 60, 36, 30, D["obs"], r=7, sw=3.2)
    c.glow(64, 75, 30, D["ice"], 0.4)
    c.circle(64, 75, 9, D["ice"], sw=2.4, hl=False, sh=False)
    c.raw('<circle cx="64" cy="58" r="34" fill="none" stroke="%s" stroke-width="2.6" stroke-opacity="0.55" stroke-dasharray="6 5"/>' % D["ice"])


APPAREL = {"Shirt": app_shirt, "Duster": app_duster, "Vest": app_vest, "MarineArmor": app_marine, "Helmet": app_helmet, "ShieldBelt": app_shieldbelt}


def apparel(fam, t):
    def fn(view, cells, masked):
        c = Canvas(1, 1, masked)
        APPAREL[fam](c, t)
        plate(c, 64, 116, t, h=13)
        return c
    return fn


# =============================================================================================================== the bench (3x1)
def bench(t):
    def fn(view, cells, masked):
        c = view_canvas((3, 1), view)
        f = slab(c, view, D["bas"], apron=18, m=None)
        W, H = f.w, f.h
        c.raw('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="5" fill="none" stroke="%s" stroke-width="2.4"/>' % (*f.r(4, 4, W - 8, H - 8), TIER[t]))
        P_ = f.pts
        # left: a rack board with a Devil's rifle and a hell edge lying on it
        x, y, w, h = f.r(W * 0.03, H * 0.1, W * 0.32, H * 0.8)
        c.rect(x, y, w, h, D["obs"], r=5, sw=2.8)
        X0, Y0, RW, RH = W * 0.03, H * 0.1, W * 0.32, H * 0.8
        gy = Y0 + RH * 0.32
        c.poly(P_([(X0 + RW * 0.06, gy - 5), (X0 + RW * 0.25, gy - 8), (X0 + RW * 0.25, gy + 8), (X0 + RW * 0.08, gy + 10)]), D["hell_d"], sw=2.4)
        c.poly(P_([(X0 + RW * 0.24, gy - 7), (X0 + RW * 0.62, gy - 7), (X0 + RW * 0.62, gy + 7), (X0 + RW * 0.24, gy + 7)]), D["obs_l"], sw=2.4)
        c.poly(P_([(X0 + RW * 0.6, gy - 3.5), (X0 + RW * 0.94, gy - 3.5), (X0 + RW * 0.94, gy + 3.5), (X0 + RW * 0.6, gy + 3.5)]), D["obs_d"], sw=2.2)
        c.pline(P_([(X0 + RW * 0.3, gy), (X0 + RW * 0.56, gy)]), hot(t), 2.6)
        by = Y0 + RH * 0.72
        c.poly(P_([(X0 + RW * 0.22, by - 5), (X0 + RW * 0.86, by - 5), (X0 + RW * 0.96, by), (X0 + RW * 0.86, by + 5), (X0 + RW * 0.22, by + 5)]), D["obs_l"], sw=2.4)
        c.pline(P_([(X0 + RW * 0.26, by), (X0 + RW * 0.88, by)]), hot(t), 2.2)
        c.poly(P_([(X0 + RW * 0.18, by - 10), (X0 + RW * 0.22, by - 10), (X0 + RW * 0.22, by + 10), (X0 + RW * 0.18, by + 10)]), D["brass"], sw=2)
        c.poly(P_([(X0 + RW * 0.05, by - 3), (X0 + RW * 0.18, by - 3), (X0 + RW * 0.18, by + 3), (X0 + RW * 0.05, by + 3)]), D["hell_d"], sw=2)
        # middle: an anvil on an ember-lit plate
        cx, cy = f.pt(W * 0.5, H * 0.5)
        c.glow(cx, cy, min(W, H) * 0.75, D["ember"], 0.4)
        A0, AW = W * 0.39, W * 0.22
        c.poly(P_([(A0 + AW * 0.18, H * 0.66), (A0 + AW * 0.82, H * 0.66), (A0 + AW * 0.92, H * 0.84), (A0 + AW * 0.08, H * 0.84)]), D["obs_d"], sw=2.6)
        c.poly(P_([(A0 + AW * 0.36, H * 0.42), (A0 + AW * 0.64, H * 0.42), (A0 + AW * 0.7, H * 0.68), (A0 + AW * 0.3, H * 0.68)]), D["obs"], sw=2.6)
        c.poly(P_([(A0 - AW * 0.08, H * 0.24), (A0 + AW * 0.18, H * 0.2), (A0 + AW * 1.0, H * 0.2), (A0 + AW * 1.0, H * 0.44), (A0 + AW * 0.2, H * 0.44)]), D["bas_l"], sw=2.8)
        c.pline(P_([(A0 + AW * 0.3, H * 0.27), (A0 + AW * 0.9, H * 0.27)]), light(D["bas_l"], .35), 2)
        c.pline(P_([(A0 + AW * 0.35, H * 0.36), (A0 + AW * 0.7, H * 0.36)]), hot(t), 3)
        # right: an armour stand (shoulders, chest plate, helmet with a glowing visor)
        mx, my = f.pt(W * 0.8, H * 0.5)
        sx, sy, sw_, sh_ = f.r(W * 0.67, H * 0.3, W * 0.26, H * 0.4)
        c.rect(sx, sy, sw_, sh_, D["hell_d"], r=9, sw=2.8)
        ch = f.r(W * 0.74, H * 0.18, W * 0.12, H * 0.64)
        c.rect(*ch, TIER[t], r=6, sw=2.6, hl=False)
        c.circle(mx, my, min(W, H) * 0.14, D["obs"], sw=2.6)
        c.pline(P_([(W * 0.77, H * 0.5), (W * 0.83, H * 0.5)]), hot(t), 3)
        if view != "east":
            plate(c, c.W / 2, c.H - 16, t)
        return c
    return fn


def area_icon(view, cells, masked):
    """Devil's Armory: a crossed hell edge and rifle on a basalt badge with horns"""
    c = Canvas(1, 1)
    c.glow(64, 70, 50, D["ember"], 0.3)
    horns(c, 64, 40, 24, 22, 3)
    c.circle(64, 72, 38, D["bas"], sw=3.2)
    c.circle(64, 72, 31, D["obs"], sw=2, hl=False)
    c.raw('<g transform="rotate(-45 64 72)">')
    c.rect(26, 69, 76, 7, D["obs_l"], r=2, sw=2.4)
    c.line(30, 72.5, 96, 72.5, D["ember"], w=2.2)
    c.rect(36, 62, 5, 21, D["brass"], r=2, sw=2)
    c.raw('</g><g transform="rotate(45 64 72)">')
    c.rect(28, 66, 70, 11, D["bas_l"], r=3, sw=2.4)
    c.rect(86, 64, 8, 15, TIER[3], r=2, sw=2, hl=False, sh=False)
    c.raw('</g>')
    return c


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg(P + "DevilArmory_%s" % tn, bench(t), kind="multi", cells=(3, 1))
    for fam in WEAPONS:
        reg(P + "Wpn_%s_%s" % (fam, tn), weapon(fam, t), ppc=128, grain=0)
    for fam in APPAREL:
        reg(P + "App_%s_%s" % (fam, tn), apparel(fam, t), masked=True, grain=0)
reg(P + "AreaIcon", area_icon, grain=0)
