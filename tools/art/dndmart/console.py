"""Console: the Devil's Console (2x2 dais with a terminal at the back) and the Pocket Console (1x1 plate).
Pawns stand on both, so the floor part stays flat and low in contrast: a thin ember summoning circle; the eye-catcher is
the terminal with its hell-red screen and bone horns at the back edge."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, OUT, light, dark, mix, Canvas, horns, sigil, glowdot, rivets, flame
from .reg import reg


def dais(c, x0, y0, x1, y1, apron, r=14):
    """flat basalt platform in 3/4 view: dark front face, top plate with a brass trim line"""
    c.rect(x0, y1 - apron - 10, x1 - x0, apron + 10, dark(D["bas"], .35), r=r, sw=3.6, hl=False)
    c.rect(x0, y0, x1 - x0, y1 - apron - y0, D["bas"], r=r, sw=3.6)
    c.raw('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="%.1f" fill="none" stroke="%s" stroke-width="2.2" opacity="0.9"/>' % (
        x0 + 7, y0 + 7, x1 - x0 - 14, y1 - apron - y0 - 14, r - 5, D["brass_d"]))
    return (x0, y0, x1, y1 - apron)


def circle_inlay(c, cx, cy, r, points=5, ticks=16, w=2.4):
    """thin ember summoning circle with a star and rune ticks (flat inlay, readable but quiet)"""
    col = D["ember_d"]
    c.glow(cx, cy, r * 1.05, D["ember"], 0.10)
    for rr, ww in ((r, w + 0.8), (r * 0.84, w * 0.7)):
        c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="%.1f"/>' % (cx, cy, rr, col, ww))
    pts = [(cx + r * 0.82 * math.sin(2 * math.pi * i / points), cy - r * 0.82 * math.cos(2 * math.pi * i / points)) for i in range(points)]
    order = [pts[(i * 2) % points] for i in range(points)] + [pts[0]]
    c.raw('<polyline points="%s" fill="none" stroke="%s" stroke-width="%.1f" stroke-linejoin="round" opacity="0.85"/>' % (
        " ".join("%.1f,%.1f" % p for p in order), D["ember"], w * 0.75))
    for i in range(ticks):
        a = 2 * math.pi * (i + 0.5) / ticks
        x1, y1 = cx + r * 0.87 * math.sin(a), cy - r * 0.87 * math.cos(a)
        x2, y2 = cx + r * 0.97 * math.sin(a), cy - r * 0.97 * math.cos(a)
        c.line(x1, y1, x2, y2, D["ember"], w=1.6)


def terminal(c, cx, top, w, h, s=1.0):
    """lectern terminal: obsidian body, hell-red glowing screen with text lines, keyboard lip, bone horns"""
    x0 = cx - w / 2
    # body and its front face
    c.rect(x0, top + h * 0.72, w, h * 0.34, dark(D["obs"], .3), r=7 * s, sw=3.2, hl=False)
    c.rect(x0, top, w, h * 0.8, D["obs"], r=8 * s, sw=3.4)
    # screen
    sx, sy, sw_, sh = x0 + 9 * s, top + 8 * s, w - 18 * s, h * 0.5
    c.glow(cx, sy + sh / 2, w * 0.62, D["hell_l"], 0.32)
    c.rect(sx, sy, sw_, sh, D["hell_d"], r=4 * s, sw=2.6, hl=False, sh=False)
    c.rect(sx + 3 * s, sy + 3 * s, sw_ - 6 * s, sh - 6 * s, D["hell"], r=3 * s, sw=0, hl=False, sh=False)
    lines = 4 if h > 50 else 2
    for i in range(lines):
        ly = sy + 7 * s + i * (sh - 14 * s) / max(1, lines - 1)
        lw = (sw_ - 16 * s) * (0.9 if i % 2 == 0 else 0.6)
        c.line(sx + 7 * s, ly, sx + 7 * s + lw, ly, D["ember_l"], w=2.0 * s)
    c.dot(sx + sw_ - 9 * s, sy + sh - 8 * s, 2.6 * s, D["sun"])  # cursor
    # keyboard lip
    ky = top + h * 0.62
    c.rect(x0 + 6 * s, ky, w - 12 * s, h * 0.14, D["obs_l"], r=3 * s, sw=2.2, hl=False)
    n = max(4, int(w / (12 * s)))
    for i in range(n):
        kx = x0 + 11 * s + i * (w - 22 * s) / max(1, n - 1)
        c.line(kx, ky + 3 * s, kx, ky + h * 0.14 - 3 * s, dark(D["obs_l"], .4), w=1.4)
    # horns on the top corners
    horns(c, cx, top + 12 * s, 36 * s, w / 2 - 16 * s, 0)


@lambda f: reg("Things/DNDM/Console/DevilConsole", f, cells=(2, 2))
def devil_console(view, cells, masked):
    c = Canvas(2, 2)
    X0, Y0, X1, Y1 = dais(c, 10, 30, 246, 248, apron=16, r=18)
    # corner studs
    rivets(c, [(X0 + 16, Y0 + 16), (X1 - 16, Y0 + 16), (X0 + 16, Y1 - 16), (X1 - 16, Y1 - 16)], r=4.2)
    # the circle where the customer stands
    circle_inlay(c, 128, 150, 66, ticks=20, w=2.6)
    # cables from the terminal into the floor
    for dx in (-30, 30):
        c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="5" stroke-linecap="round"/>' % (
            128 + dx, 88, 128 + dx * 1.9, 98, 128 + dx * 2.4, 128, OUT))
        c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="2.6" stroke-linecap="round"/>' % (
            128 + dx, 88, 128 + dx * 1.9, 98, 128 + dx * 2.4, 128, D["hell_d"]))
    # terminal at the back edge
    terminal(c, 128, 14, 118, 84)
    # candles at the front corners
    for x in (X0 + 22, X1 - 22):
        c.rect(x - 5, Y1 - 34, 10, 18, D["bone"], r=2.5, sw=2)
        c.glow(x, Y1 - 42, 16, D["ember"], 0.45)
        flame(c, x, Y1 - 33, 13, D["ember"], D["sun"], sw=1.4)
    return c


@lambda f: reg("Things/DNDM/Console/DevilPocketConsole", f, cells=(1, 1))
def pocket_console(view, cells, masked):
    c = Canvas(1, 1)
    X0, Y0, X1, Y1 = dais(c, 6, 22, 122, 124, apron=10, r=12)
    circle_inlay(c, 64, 84, 28, ticks=12, w=2.0)
    terminal(c, 64, 10, 64, 44, s=0.62)
    rivets(c, [(X0 + 10, Y1 - 10), (X1 - 10, Y1 - 10)], r=3.2)
    return c
