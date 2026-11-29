"""2.1 area AngelSky: Weather Altar (2x2), Storm Bell, Thermal Seal, Lightning Rod (1x1). Marble, gold, sky glow (angelkit)."""
import math
from .angelkit import *  # noqa: F401,F403
from .angelkit import A, Canvas, TIER, OUT, light, dark, mix, aplate, halo, wings, orb, marble, pedestal, seam, star
from .reg import reg

P = "Things/DNDM/Angel/Sky/"


def cloud(c, x, y, s, col=None, sw=2.4):
    """a fluffy cloud centred at (x, y), width about 2 s"""
    col = col or A["storm"]
    for dx, dy, r in ((-0.55, 0.1, 0.42), (-0.15, -0.2, 0.55), (0.35, -0.08, 0.48), (0.7, 0.15, 0.34), (0.05, 0.22, 0.45)):
        c.circle(x + dx * s, y + dy * s, r * s, col, sw=sw, hl=False, sh=False)
    for dx, dy, r in ((-0.15, -0.2, 0.55), (0.35, -0.08, 0.48)):
        c.circle(x + dx * s - r * s * 0.25, y + dy * s - r * s * 0.3, r * s * 0.35, light(col, .25), sw=0, hl=False, sh=False)


def bolt(c, x, y, s, col=None):
    """lightning bolt, top at (x, y), height s"""
    col = col or A["gold_l"]
    pts = [(x + s * 0.1, y), (x - s * 0.22, y + s * 0.52), (x + s * 0.02, y + s * 0.5), (x - s * 0.12, y + s), (x + s * 0.3, y + s * 0.38),
           (x + s * 0.06, y + s * 0.4), (x + s * 0.24, y)]
    c.poly(pts, col, sw=2, hl=False)


# ---------------------------------------------------------------- Weather Altar (2x2)
def weather_altar(tier):
    def fn(view, cells, masked):
        c = Canvas(2, 2)
        W = c.W
        cx, cy = W / 2, W / 2 + 18
        wings(c, cx, cy - 6, 70, 52, tier)
        pedestal(c, cx, cy, 78, A["mar"], apron=16)
        c.circle(cx, cy, 52, A["mar_d"], sw=2.6, hl=False, sh=False)
        c.raw('<circle cx="%.1f" cy="%.1f" r="46" fill="none" stroke="%s" stroke-width="2.4" stroke-dasharray="7 6"/>' % (cx, cy, A["gold_d"]))
        # the sky it keeps: a storm cloud raining on a glowing orb, one bolt per tier
        orb(c, cx, cy + 14, 14, A["sky"], 0.55)
        for i in range(6):
            x = cx - 46 + i * 18
            c.line(x, cy - 14, x - 5, cy - 2, A["sky_d"], w=2)
        for i in range(tier):
            bolt(c, cx - 30 + i * 26 + (14 if tier == 1 else (6 if tier == 2 else 0)), cy - 16, 30)
        cloud(c, cx - 6, cy - 44, 56, A["storm"])
        halo(c, cx, 26, 34, tier)
        aplate(c, cx, W - 18, tier)
        return c
    return fn


# ---------------------------------------------------------------- Storm Bell (1x1)
def storm_bell(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        # marble frame: two posts and a beam
        c.rect(18, 30, 14, 76, A["mar"], r=4, sw=2.6)
        c.rect(W - 32, 30, 14, 76, A["mar"], r=4, sw=2.6)
        c.rect(12, 22, W - 24, 14, A["mar_l"], r=5, sw=2.6)
        c.rect(10, 102, W - 20, 14, A["mar_d"], r=4, sw=2.6)
        if tier >= 3:
            c.glow(W / 2, 66, 40, A["sky"], 0.35)
        # the bell
        c.line(W / 2, 36, W / 2, 46, A["gold_d"], w=3)
        c.path("M%.1f %.1f Q%.1f %.1f %.1f %.1f L%.1f %.1f Q%.1f %.1f %.1f %.1f Q%.1f %.1f %.1f %.1f Z" % (
            W / 2 - 14, 52, W / 2, 38, W / 2 + 14, 52, W / 2 + 22, 84, W / 2 + 26, 90, W / 2, 90, W / 2 - 26, 90, W / 2 - 22, 84),
            A["gold"], sw=2.6)
        c.line(W / 2 - 9, 58, W / 2 - 13, 82, A["gold_l"], w=2)
        c.circle(W / 2, 93, 5, A["gold_d"], sw=1.8, hl=False)
        # lightning around it (more with the tier)
        bolt(c, 30, 44, 26, A["sky_l"])
        if tier >= 2:
            bolt(c, W - 42, 44, 26, A["sky_l"])
        halo(c, W / 2, 14, 20, tier)
        aplate(c, W / 2, W - 10, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- Thermal Seal (1x1)
def thermal_seal(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx, cy = W / 2, W / 2 - 4
        pedestal(c, cx, cy + 10, 44, A["mar"], apron=10, sw=3)
        c.circle(cx, cy, 34, A["gold"], sw=3)
        c.raw('<path d="M%.1f %.1f A28 28 0 0 0 %.1f %.1f Z" fill="%s"/>' % (cx, cy - 28, cx, cy + 28, A["sky_l"]))
        c.raw('<path d="M%.1f %.1f A28 28 0 0 1 %.1f %.1f Z" fill="%s"/>' % (cx, cy - 28, cx, cy + 28, "#f6c27a"))
        c.raw('<circle cx="%.1f" cy="%.1f" r="28" fill="none" stroke="%s" stroke-width="2.4"/>' % (cx, cy, OUT))
        # snowflake (left), sun (right)
        sx = cx - 13
        for a in range(3):
            ang = math.radians(a * 60)
            c.line(sx - math.cos(ang) * 10, cy - math.sin(ang) * 10, sx + math.cos(ang) * 10, cy + math.sin(ang) * 10, A["sky_d"], w=2.4)
        rx = cx + 13
        for a in range(8):
            ang = math.radians(a * 45)
            c.line(rx + math.cos(ang) * 6, cy + math.sin(ang) * 6, rx + math.cos(ang) * 11, cy + math.sin(ang) * 11, "#c9762a", w=2)
        c.circle(rx, cy, 5, "#e8963a", sw=1.6, hl=False, sh=False)
        c.line(cx, cy - 28, cx, cy + 28, OUT, w=2)
        halo(c, cx, 16, 22, tier)
        aplate(c, cx, W - 10, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- Lightning Rod (1x1)
def lightning_rod(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        W = c.W
        cx = W / 2
        marble(c, cx - 22, 92, 44, 22, r=5, sw=2.8, veins=1, seed=tier)
        c.rect(cx - 4, 22, 8, 74, A["gold"], r=3, sw=2.4)
        c.line(cx - 1, 26, cx - 1, 90, A["gold_l"], w=1.6)
        for y in (40, 58, 76):
            c.rect(cx - 9, y, 18, 5, A["gold_d"], r=2, sw=1.6, hl=False, sh=False)
        orb(c, cx, 20, 9, A["sky"], 0.6)
        # sparks drawn TO it (it attracts, not diverts)
        for i in range(tier + 1):
            ang = math.radians(-160 + i * (140 / max(1, tier)))
            x0, y0 = cx + math.cos(ang) * 44, 22 + math.sin(ang) * 18 + 22
            seam(c, [(x0, y0), ((x0 + cx) / 2 + 4, (y0 + 22) / 2 + 3), (cx + math.cos(ang) * 10, 24)], A["sky_l"], 1.6)
        if tier >= 2:
            wings(c, cx, 100, 24, 20, tier)
        aplate(c, cx, W - 9, tier, h=12)
        return c
    return fn


for t in (1, 2, 3):
    mk = "Mk" + ["I", "II", "III"][t - 1]
    reg(P + "WeatherAltar_" + mk, weather_altar(t), cells=(2, 2))
    reg(P + "StormBell_" + mk, storm_bell(t))
    reg(P + "ThermalSeal_" + mk, thermal_seal(t))
    reg(P + "LightningRod_" + mk, lightning_rod(t))
