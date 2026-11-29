"""2.1 area Fortune (Devil's): Fortune Altar (2x1), Sky Altar (2x2), Peace Pipe (1x1). Basalt, ember, brass, horns (kit)."""
import math
from .kit import *  # noqa: F401,F403
from .kit import view_canvas, D, TIER, OUT, light, dark, Canvas, plate, horns, horn, sigil, glowdot, plinth, crack, rivets
from .reg import reg

P = "Things/DNDM/Fortune/"


def clover(c, x, y, r, col=None):
    col = col or D["jade"]
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        c.circle(x + math.cos(ang) * r * 0.95, y + math.sin(ang) * r * 0.95, r, col, sw=2, hl=False)
    c.line(x, y, x + r * 0.8, y + r * 2.1, D["jade_d"], w=2.4)
    c.circle(x, y, r * 0.35, light(col, .3), sw=0, hl=False, sh=False)


def coin(c, x, y, r):
    c.circle(x, y, r, D["brass"], sw=2, hl=False)
    c.circle(x, y, r * 0.62, light(D["brass"], .3), sw=0, hl=False, sh=False)


# ---------------------------------------------------------------- Fortune Altar (2x1)
def fortune_altar(tier):
    def fn(view, cells, masked):
        c = view_canvas((2, 1), view)
        W, H = c.W, c.H
        if view == "east":
            c.rect(14, 22, W - 28, H - 36, dark(D["bas"], .3), r=10, sw=3.2, hl=False)
            c.rect(14, 12, W - 28, H - 40, D["bas"], r=10, sw=3.2)
            c.raw('<rect x="20" y="18" width="%.1f" height="%.1f" rx="7" fill="none" stroke="%s" stroke-width="2.2"/>' % (W - 40, H - 52, TIER[tier]))
            for by in (H * 0.2, H * 0.8):
                for i in range(2 + tier):
                    coin(c, W / 2 + ((i * 7) % 15) - 7, by - i * 6, 9)
            c.glow(W / 2, H / 2, 40, D["ember"], 0.35)
            c.circle(W / 2, H / 2, 24, D["obs_d"], sw=2.4, hl=False, sh=False)
            clover(c, W / 2 - 2, H / 2 - 4, 8)
            horns(c, W / 2, 26, 22, 20, tier)
            plate(c, W / 2, H - 12, tier, h=13)
            return c
        c.rect(10, 26, W - 20, H - 40, dark(D["bas"], .3), r=10, sw=3.2, hl=False)
        c.rect(10, 16, W - 20, H - 44, D["bas"], r=10, sw=3.2)
        c.raw('<rect x="16" y="22" width="%.1f" height="%.1f" rx="7" fill="none" stroke="%s" stroke-width="2.2"/>' % (W - 32, H - 56, TIER[tier]))
        # coin heaps left and right (bigger with the tier)
        for side in (-1, 1):
            bx = W / 2 + side * 72
            for i in range(2 + tier):
                coin(c, bx + ((i * 7) % 15) - 7, 58 - i * 6, 9)
        # the clover sigil with a glow in the middle
        c.glow(W / 2, 46, 40, D["ember"], 0.35)
        c.circle(W / 2, 46, 24, D["obs_d"], sw=2.4, hl=False, sh=False)
        clover(c, W / 2 - 2, 42, 8)
        horns(c, W / 2, 24, 22, 20, tier)
        plate(c, W / 2, H - 12, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- Sky Altar (2x2)
def sky_altar(tier):
    def fn(view, cells, masked):
        c = Canvas(2, 2)
        W = c.W
        cx, cy = W / 2, W / 2 + 18
        for ax in (-1, 1):
            horn(c, cx + ax * 70, cy - 40, 40, ax, None, TIER[3] if tier == 3 else None)
        plinth(c, cx, cy, 78, D["bas"], apron=16)
        c.circle(cx, cy, 52, D["obs_d"], sw=2.6, hl=False, sh=False)
        # a clear, friendly sun
        c.glow(cx, cy - 6, 70, D["sun"], 0.45)
        for a in range(12):
            ang = math.radians(a * 30)
            c.line(cx + math.cos(ang) * 26, cy - 6 + math.sin(ang) * 26, cx + math.cos(ang) * 42, cy - 6 + math.sin(ang) * 42, D["sun"], w=3.2)
        c.circle(cx, cy - 6, 22, D["sun"], sw=2.6, hl=False)
        c.circle(cx - 6, cy - 12, 7, light(D["sun"], .5), sw=0, hl=False, sh=False)
        # a little aurora band above
        for i, col in enumerate((D["jade"], D["violet_l"], D["ice"])):
            c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="4" stroke-linecap="round" opacity="0.85"/>' % (
                cx - 70, 52 + i * 8, cx, 22 + i * 8, cx + 70, 52 + i * 8, col))
        # broken storm cloud pieces at the rim (Mk. II and III end them)
        if tier >= 2:
            crack(c, [(cx - 66, cy + 30), (cx - 54, cy + 40), (cx - 44, cy + 34)], D["ember"], 2.2)
            crack(c, [(cx + 44, cy + 34), (cx + 56, cy + 42), (cx + 66, cy + 30)], D["ember"], 2.2)
        plate(c, cx, W - 18, tier)
        return c
    return fn


# ---------------------------------------------------------------- Peace Pipe (1x1)
def peace_pipe(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        # little basalt stand
        c.rect(22, 84, W - 44, 22, dark(D["bas"], .3), r=6, sw=2.8, hl=False)
        c.rect(22, 78, W - 44, 20, D["bas"], r=6, sw=2.8)
        # the pipe: long stem, bowl with ember
        c.raw('<path d="M24 70 L94 58" stroke="%s" stroke-width="10" stroke-linecap="round"/>' % OUT)
        c.raw('<path d="M24 70 L94 58" stroke="%s" stroke-width="6" stroke-linecap="round"/>' % D["brass_d"])
        c.rect(88, 42, 20, 26, D["bone"], r=6, sw=2.6)
        c.circle(98, 44, 7, D["obs_d"], sw=1.8, hl=False, sh=False)
        glowdot(c, 98, 44, 4, D["ember"], 0.5)
        for k in range(3):
            c.circle(34 + k * 20, 66 - k * 3.5, 2.4, TIER[tier], sw=1, hl=False, sh=False)
        # smoke rings (more with the tier)
        for i in range(tier):
            c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="3" opacity="0.85"/>' % (
                92 - i * 16, 28 - i * 6, 9 - i, 5, light(D["pale"], .3)))
        for ax in (-1, 1):
            horn(c, 64 + ax * 38, 80, 16, ax, None, TIER[3] if tier == 3 else None)
        plate(c, W / 2, W - 10, tier, h=13)
        return c
    return fn


for t in (1, 2, 3):
    mk = "Mk" + ["I", "II", "III"][t - 1]
    reg(P + "FortuneAltar_" + mk, fortune_altar(t), kind="multi", cells=(2, 1))
    reg(P + "SkyAltar_" + mk, sky_altar(t), cells=(2, 2))
    reg(P + "PeacePipe_" + mk, peace_pipe(t))
