"""Gravship area (Odyssey): Devil's Thruster (multi), Fuel Tank, Field Extender, Flight Computer, Life Support, Grav Anchor.
Textures go to Common/Textures/DNDM/Gravship/."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, mix, Canvas, pips, plate, horns, horn, flame, sigil, glowdot, vents, plinth, octagon, rivets, crack
from .reg import reg

GP = "DNDM/Gravship/"


# ---------------------------------------------------------------- thruster (1x2, drawn nozzle-down = north view, rotated for the others)
def thruster_draw(c, tier):
    W, H = 128, 256
    rim = TIER[tier]
    # hull
    c.rect(14, 18, 100, 150, D["bas_d"], r=18, sw=3.6, hl=False)
    c.rect(14, 12, 100, 146, D["bas"], r=18, sw=3.6)
    # side fins with horn tips
    for s in (-1, 1):
        x = 64 + s * 50
        c.poly([(x, 40), (x + s * 12, 62), (x + s * 12, 132), (x, 150)], D["obs"], sw=3)
    horns(c, 64, 26, 26 + 4 * tier, 26, tier)
    # ember vents
    vents(c, 34, 60, 60, 24, 4 + tier)
    # tier plate
    plate(c, 64, 112, tier)
    # throat
    c.rect(40, 150, 48, 22, D["obs_d"], r=4, sw=3, hl=False)
    rivets(c, [(46, 161), (82, 161)], r=2.4)
    # nozzle bell (flares out to the bottom)
    bw = 46 + 8 * tier
    c.poly([(42, 170), (86, 170), (64 + bw, 246), (64 - bw, 246)], rim, sw=3.6)
    c.poly([(48, 176), (80, 176), (64 + bw - 10, 240), (64 - bw + 10, 240)], D["obs_d"], sw=2.4)
    for k in range(3):
        y = 190 + k * 16
        f = (y - 176) / 64
        c.line(64 - (16 + f * (bw - 26)), y, 64 + (16 + f * (bw - 26)), y, dark(rim, .35), w=2)
    c.glow(64, 236, 44 + 6 * tier, D["ember"], 0.55)
    c.ellipse(64, 238, bw - 16, 7, D["ember"], sw=2, hl=False, sh=False)
    c.ellipse(64, 238, (bw - 16) * 0.55, 3.5, D["sun"], sw=0, hl=False, sh=False)


def thruster(tier):
    def fn(view, cells, masked):
        if view == "east":
            c = Canvas(2, 1)
            c.raw('<g transform="translate(256,0) rotate(90)">')
        else:
            c = Canvas(1, 2)
            if view == "south":
                c.raw('<g transform="translate(128,256) rotate(180)">')
            else:
                c.raw('<g>')
        thruster_draw(c, tier)
        c.raw('</g>')
        return c
    return fn


# ---------------------------------------------------------------- fuel tank (2x2, round tank seen from above)
def fueltank(tier):
    def fn(view, cells, masked):
        c = Canvas(2, 2)
        cx, cy = 128, 122
        # feet
        for ax, ay in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            c.rect(cx + ax * 84 - 14, cy + ay * 84 - 14, 28, 34, D["obs"], r=6, sw=3)
        # drum
        c.circle(cx, cy + 8, 102, dark(D["bas"], .35), sw=3.6, hl=False, sh=False)
        c.circle(cx, cy, 102, D["bas"], sw=3.6)
        # bands in tier metal
        c.raw('<circle cx="%d" cy="%d" r="%d" fill="none" stroke="%s" stroke-width="7"/>' % (cx, cy, 86, TIER[tier]))
        c.raw('<circle cx="%d" cy="%d" r="%d" fill="none" stroke="%s" stroke-width="2"/>' % (cx, cy, 90, OUT))
        c.raw('<circle cx="%d" cy="%d" r="%d" fill="none" stroke="%s" stroke-width="2"/>' % (cx, cy, 82, OUT))
        # top hatch with the devil's mark
        c.circle(cx, cy, 60, D["obs"], sw=3)
        sigil(c, cx, cy + 6, 34, D["ember"], D["obs_d"])
        # bolts on the band
        for i in range(12):
            a = math.radians(i * 30 + 15)
            c.dot(cx + math.cos(a) * 86, cy + math.sin(a) * 86, 3.2, D["brass_d"])
        # always-full gauge (needle at the stop)
        gx, gy = cx + 66, cy - 66
        c.circle(gx, gy, 22, D["bone"], sw=3)
        c.raw('<path d="M%.1f %.1f A16 16 0 0 1 %.1f %.1f" fill="none" stroke="%s" stroke-width="4"/>' % (gx - 16, gy + 4, gx + 16, gy + 4, D["hell"]))
        c.line(gx, gy + 4, gx + 14, gy - 8, OUT, w=3.2)
        c.dot(gx, gy + 4, 3.4, OUT)
        horns(c, cx - 70, cy - 64, 30 + 4 * tier, 10, tier)
        plate(c, cx, cy + 92, tier)
        return c
    return fn


# ---------------------------------------------------------------- field extender (1x1, pylon with field rings)
def extender(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        cx, cy = 64, 58
        c.glow(cx, cy, 64, D["violet"], 0.35)
        for i in range(tier):
            r = 46 + i * 7
            c.raw('<circle cx="%d" cy="%d" r="%d" fill="none" stroke="%s" stroke-width="3.4" stroke-dasharray="12 6"/>' % (cx, cy, r, D["violet_l"]))
        plinth(c, cx, cy, 40, D["bas"], apron=10)
        c.circle(cx, cy, 22, D["obs_d"], sw=2.6, hl=False, sh=False)
        c.circle(cx, cy, 15, D["violet"], sw=2.6)
        c.circle(cx - 4, cy - 4, 5, D["violet_l"], sw=0, hl=False, sh=False)
        horns(c, cx, cy - 22, 18 + 3 * tier, 14, tier)
        plate(c, 64, 112, tier, h=13)
        return c
    return fn


# ---------------------------------------------------------------- flight computer (1x1 console)
def computer(view, cells, masked):
    c = Canvas(1, 1)
    c.rect(10, 36, 108, 80, D["bas_d"], r=12, sw=3.4, hl=False)
    c.rect(10, 30, 108, 74, D["bas"], r=12, sw=3.4)
    # screen with a perfect flight arc
    c.rect(20, 38, 88, 42, D["obs_d"], r=6, sw=2.6, hl=False)
    c.raw('<path d="M28 72 Q64 30 100 72" fill="none" stroke="%s" stroke-width="3" stroke-dasharray="5 4"/>' % D["ember_l"])
    c.circle(28, 72, 4, D["ember"], sw=1.6, hl=False, sh=False)
    c.circle(100, 72, 4, D["jade"], sw=1.6, hl=False, sh=False)
    c.glow(64, 58, 36, D["ember"], 0.18)
    # buttons + stick
    for i, col in enumerate((D["hell_l"], D["ember"], D["jade"])):
        c.circle(30 + i * 14, 92, 4.4, col, sw=1.8, hl=False, sh=False)
    c.line(92, 96, 98, 84, OUT, w=6)
    c.line(92, 96, 98, 84, D["brass"], w=3)
    c.circle(99, 82, 6, D["hell"], sw=2.2)
    horns(c, 64, 32, 24, 30, 0)
    return c


# ---------------------------------------------------------------- life support (1x1 cabinet with fan)
def lifesupport(tier):
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        c.rect(14, 26, 100, 92, D["bas_d"], r=12, sw=3.4, hl=False)
        c.rect(14, 18, 100, 92, D["bas"], r=12, sw=3.4)
        cx, cy = 64, 58
        c.circle(cx, cy, 32, D["obs_d"], sw=3)
        c.glow(cx, cy, 34, D["ice"], 0.35)
        for i in range(5):
            a = i * 72
            c.raw('<path d="M%d %d q14 -6 22 -24" transform="rotate(%d %d %d)" fill="none" stroke="%s" stroke-width="7" stroke-linecap="round"/>' % (cx, cy, a, cx, cy, D["ice"]))
        c.circle(cx, cy, 7, TIER[tier], sw=2)
        # air wisps rising
        for i in range(tier):
            x = 30 + i * 34
            c.raw('<path d="M%d 20 q6 -6 0 -12 t0 -10" fill="none" stroke="%s" stroke-opacity="0.85" stroke-width="3" stroke-linecap="round"/>' % (x + 6, D["frost"]))
        plate(c, 64, 100, tier, h=13)
        horn(c, 20, 26, 20, -1, None, TIER[3] if tier == 3 else None)
        horn(c, 108, 26, 20, 1, None, TIER[3] if tier == 3 else None)
        return c
    return fn


# ---------------------------------------------------------------- grav anchor (2x2: an anchor sunk into a basalt plinth)
def anchor(view, cells, masked):
    c = Canvas(2, 2)
    cx, cy = 128, 132
    plinth(c, cx, cy, 104, D["bas"], apron=16)
    c.circle(cx, cy, 78, D["obs"], sw=3)
    crack(c, [(cx - 70, cy + 20), (cx - 40, cy + 34), (cx - 10, cy + 26)], D["ember"], 2.4, glow=True)
    crack(c, [(cx + 20, cy - 50), (cx + 44, cy - 36), (cx + 66, cy - 42)], D["ember"], 2.2)
    # anchor: ring, shank, stock, flukes
    bone = D["bone"]
    c.circle(cx, cy - 72, 14, bone, sw=3)
    c.circle(cx, cy - 72, 6, D["obs"], sw=2, hl=False, sh=False)
    c.rect(cx - 9, cy - 60, 18, 104, bone, r=6, sw=3)
    c.rect(cx - 42, cy - 50, 84, 14, bone, r=6, sw=3)
    c.raw('<path d="M%d %d Q%d %d %d %d" fill="none" stroke="%s" stroke-width="22" stroke-linecap="round"/>' % (cx - 62, cy + 6, cx, cy + 82, cx + 62, cy + 6, OUT))
    c.raw('<path d="M%d %d Q%d %d %d %d" fill="none" stroke="%s" stroke-width="15" stroke-linecap="round"/>' % (cx - 62, cy + 6, cx, cy + 82, cx + 62, cy + 6, bone))
    for s in (-1, 1):
        c.poly([(cx + s * 52, cy - 4), (cx + s * 74, cy - 2), (cx + s * 62, cy + 20)], bone, sw=3)
    sigil(c, cx, cy + 8, 18, D["ember"], D["obs_d"])
    horns(c, cx, cy - 92, 30, 40, 0)
    return c


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg(GP + "DevilThruster_" + tn, thruster(t), kind="multi", cells=(1, 2))
    reg(GP + "DevilFuelTank_" + tn, fueltank(t), cells=(2, 2))
    reg(GP + "DevilFieldExtender_" + tn, extender(t))
    reg(GP + "DevilLifeSupport_" + tn, lifesupport(t))
reg(GP + "DevilFlightComputer", computer)
reg(GP + "DevilGravAnchor", anchor, cells=(2, 2))
