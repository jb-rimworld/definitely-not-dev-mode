"""Walls (CornerFiller atlases), sandbags and barricade (Basic atlases) + their menu icons."""
import math, random
from .kit import *  # noqa: F401,F403
from .kit import D, TIER, TIER_NAME, OUT, light, dark, Canvas, pips, horns, crack, sigil
from .atlas import atlas, block, Q, S, T, clip_rect, end_clip, Tile
from .reg import reg

APPS = ("Smooth", "Planks", "Bricks", "Metal")
GREY_TOP, GREY_FACE = "#dcd8d2", "#b9b4ad"
CARVE = "#6e6862"   # dark carving on stuff walls (stays dark after the stuff tint)


def _face_mark(c, t, tier, col, dot=None, band=None):
    """tier marks on the front face: 1/2/3 upward chevrons (horn tips), big enough to count at 64 px per cell.
    band: optional dark basalt plinth drawn under them (stays dark under the stuff colour)"""
    if not t.face:
        return
    if band:
        by = t.ytop1 + 9
        x0 = t.x0 - 2 if t.l else t.x0 + 3
        x1 = t.x1 + 2 if t.r else t.x1 - 3
        c.rect(x0, by, x1 - x0, t.y1 - by - 3, band, r=3, sw=2.2, hl=False, sh=False)
        c.line(x0 + 3, by + 2.5, x1 - 3, by + 2.5, light(band, .25), w=1.6)
    fy = t.ytop1 + t.face / 2 + 4
    cx = Q + S / 2
    for i in range(tier):
        x = cx + (i - (tier - 1) / 2) * 22
        c.poly([(x - 8, fy + 6), (x, fy - 8), (x + 8, fy + 6), (x, fy + 1)], dot or col, sw=1.8, hl=False)


def _top_horns(c, t, col, w=2.4):
    """small carved horn pair on the top surface of end/free-standing pieces (never on the cell centre)"""
    if t.u:
        return
    cx, cy = Q + S / 2, max(t.y0, Q) + 16
    for s in (-1, 1):
        c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="%.1f" stroke-linecap="round"/>' % (
            cx + s * 5, cy + 6, cx + s * 19, cy + 6, cx + s * 21, cy - 9, col, w))


def _tier_carving(c, t, tier):
    """dark basalt inlay on the top surface (multiplying keeps it dark, so it reads on every material):
    Mk. I a thin coping line along the front edge, Mk. II plus a diamond stud per cell, Mk. III plus a horned sigil."""
    if t.face:
        x0 = t.x0 - 2 if t.l else t.x0 + 6
        x1 = t.x1 + 2 if t.r else t.x1 - 6
        c.rect(x0, t.ytop1 - 10, x1 - x0, 6, D["bas"], r=2, sw=0, hl=False, sh=False)
    cx, cy = Q + S / 2, Q + S / 2 - (6 if t.face else 0)
    if t.face and not t.u:
        cy = (max(t.y0, Q) + t.ytop1) / 2
    if tier >= 2:
        r = 9 if tier == 2 else 12
        c.poly([(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)], D["bas"], sw=2, hl=False, sh=False)
        c.dot(cx, cy, 2.6, D["bone_d"])
    if tier >= 3:
        for s_ in (-1, 1):
            c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="4" stroke-linecap="round"/>' % (
                cx + s_ * 8, cy - 8, cx + s_ * 20, cy - 12, cx + s_ * 20, cy - 26, D["bas"]))


# ---------------------------------------------------------------- stuff walls (grey, multiplied by the stuff colour)
def stuff_tile(app, tier):
    def fn(c, t):
        top, face = GREY_TOP, GREY_FACE
        block(c, t, top, face)
        # pattern on the top surface
        clip_rect(c, t.x0 + 3, t.y0 + 3, t.x1 - t.x0 - 6, t.ytop1 - t.y0 - 5)
        if app == "Planks":
            for k in range(-1, 5):
                x = Q + k * 40
                c.line(x, -20, x, 180, dark(top, .22), w=2.2)
            for k in range(-1, 5):
                y = Q + 20 + k * 60 + (k % 2) * 10
                c.line(Q + 6, y, Q + 34, y, dark(top, .15), w=1.6)
                c.line(Q + 86, y + 25, Q + 114, y + 25, dark(top, .15), w=1.6)
        elif app == "Bricks":
            for row in range(-1, 6):
                y = Q + row * 30
                c.line(-20, y, 180, y, dark(top, .22), w=2.2)
                for k in range(-1, 5):
                    x = Q + k * 40 + (20 if row % 2 else 0)
                    c.line(x, y, x, y + 30, dark(top, .22), w=2.2)
        elif app == "Metal":
            for k in range(-1, 3):
                c.line(Q + k * 60, -20, Q + k * 60, 180, dark(top, .25), w=2.4)
                c.line(-20, Q + k * 60, 180, Q + k * 60, dark(top, .25), w=2.4)
            for k in range(-1, 3):
                for j in range(-1, 3):
                    for dx, dy in ((8, 8), (52, 8), (8, 52), (52, 52)):
                        c.dot(Q + k * 60 + dx, Q + j * 60 + dy, 2.2, dark(top, .2))
        else:  # smooth: a faint inset groove that follows the cell
            c.raw('<rect x="%d" y="%d" width="%d" height="%d" rx="6" fill="none" stroke="%s" stroke-width="1.6"/>' % (Q + 12, Q + 12, S - 24, S - 24, dark(top, .1)))
        _top_horns(c, t, CARVE)
        _tier_carving(c, t, tier)
        end_clip(c)
        if t.face:
            clip_rect(c, t.x0 + 3, t.ytop1 + 2, t.x1 - t.x0 - 6, t.face - 4)
            fy0, fy1 = t.ytop1, t.y1
            if app == "Planks":
                for k in range(-1, 9):
                    c.line(Q + k * 20, fy0, Q + k * 20, fy1, dark(face, .25), w=1.8)
            elif app == "Bricks":
                c.line(-20, fy0 + t.face / 2, 180, fy0 + t.face / 2, dark(face, .25), w=1.8)
                for k in range(-1, 8):
                    c.line(Q + k * 30, fy0, Q + k * 30, fy0 + t.face / 2, dark(face, .25), w=1.8)
                    c.line(Q + k * 30 + 15, fy0 + t.face / 2, Q + k * 30 + 15, fy1, dark(face, .25), w=1.8)
            elif app == "Metal":
                for k in range(-1, 9):
                    c.dot(Q + k * 20 + 10, fy0 + 7, 2, dark(face, .3))
                    c.dot(Q + k * 20 + 10, fy1 - 8, 2, dark(face, .3))
            else:
                c.line(-20, fy0 + 12, 180, fy0 + 12, dark(face, .15), w=1.6)
            end_clip(c)
            _face_mark(c, t, tier, None, D["bone"], band=D["bas"])
    return fn


# ---------------------------------------------------------------- free walls (full colour basalt, ember seams, tier trim)
def free_tile(tier):
    rim = TIER[tier]

    def fn(c, t):
        top, face = D["bas"], D["bas_d"]
        block(c, t, top, face)
        clip_rect(c, t.x0 + 3, t.y0 + 3, t.x1 - t.x0 - 6, t.ytop1 - t.y0 - 5)
        # basalt columns (hex-ish joints) + an ember vein that runs through linked cells
        rnd = random.Random(7 + tier)
        for k in range(-1, 4):
            x = Q + k * 40
            c.pline([(x, Q - 20), (x + 6, Q + 30), (x - 4, Q + 70), (x + 5, Q + 140)], dark(top, .35), 2)
        if t.l or t.r or not (t.u or t.d):
            crack(c, [(-20, Q + 66), (Q + 18, Q + 60), (Q + 44, Q + 70), (Q + 78, Q + 58), (Q + 102, Q + 66), (180, Q + 62)], D["ember"], 2.4)
        if t.u or t.d:
            crack(c, [(Q + 62, -20), (Q + 56, Q + 30), (Q + 66, Q + 64), (Q + 58, Q + 96), (Q + 64, 180)], D["ember"], 2.4)
        if tier >= 2:  # Mk. II: a second, short vein; Mk. III: glowing gold-hot veins everywhere
            crack(c, [(Q + 10, Q + 22), (Q + 30, Q + 30), (Q + 46, Q + 18), (Q + 60, Q + 26)], D["ember_l"] if tier == 3 else D["ember"], 2.4)
        if tier >= 3:
            crack(c, [(Q + 70, Q + 100), (Q + 86, Q + 90), (Q + 104, Q + 102), (Q + 116, Q + 94)], D["ember_l"], 2.4)
            crack(c, [(Q + 84, Q + 20), (Q + 92, Q + 36), (Q + 108, Q + 40)], D["ember_l"], 2.2)
        for _ in range(5):
            x, y = Q + rnd.uniform(10, 110), Q + rnd.uniform(10, 110)
            c.dot(x, y, 1.6, light(top, .25))
        end_clip(c)
        if t.face:
            # tier-metal trim band + glowing pips
            fy = t.ytop1 + 4
            c.rect(t.x0 - 2 if t.l else t.x0 + 2, fy, (t.x1 - t.x0) + (4 if t.l else 0) - (0 if t.r else 4), 6, rim, r=2, sw=1.8, hl=False, sh=False)
            _face_mark(c, t, tier, None, D["ember_l"] if tier == 3 else D["ember"])
    return fn


def everlasting_tile(c, t):
    top, face = D["obs"], D["obs_d"]
    block(c, t, top, face)
    clip_rect(c, t.x0 + 3, t.y0 + 3, t.x1 - t.x0 - 6, t.ytop1 - t.y0 - 5)
    # faceted obsidian: a few long diagonal facets + violet runes off-centre
    for k in range(-2, 4):
        c.line(Q + k * 48, Q - 20, Q + k * 48 + 70, Q + 150, light(top, .12), w=2)
    c.raw('<circle cx="%d" cy="%d" r="11" fill="none" stroke="%s" stroke-width="2.4"/>' % (Q + 26, Q + 28, D["violet_l"]))
    c.line(Q + 26, Q + 19, Q + 26, Q + 37, D["violet_l"], w=2.2)
    c.line(Q + 90, Q + 84, Q + 102, Q + 96, D["violet"], w=2.2)
    c.line(Q + 102, Q + 84, Q + 90, Q + 96, D["violet"], w=2.2)
    _top_horns(c, t, D["violet_l"], 2.2)
    end_clip(c)
    if t.face:
        fy = t.ytop1 + 7
        c.rect(t.x0 - 2 if t.l else t.x0 + 2, fy, (t.x1 - t.x0) + (4 if t.l else 0) - (0 if t.r else 4), 8, TIER[3], r=2, sw=2, hl=False, sh=False)
        cx = Q + S / 2
        fy2 = t.ytop1 + t.face / 2 + 4
        c.poly([(cx, fy2 - 7), (cx + 7, fy2), (cx, fy2 + 7), (cx - 7, fy2)], D["violet"], sw=1.8, hl=False)


# ---------------------------------------------------------------- sandbags + barricade (Basic link, low cover)
def sandbag_tile(c, t):
    t2 = Tile(t.idx, inset=10, inset_top=18, face=26, bottom=10)
    sack, sack_d = "#6a4a3c", "#4e3429"
    block(c, t2, sack, sack_d, r=14)
    clip_rect(c, t2.x0 + 3, t2.y0 + 3, t2.x1 - t2.x0 - 6, t2.ytop1 - t2.y0 - 4)
    # sacks in a brick bond, ember-red cord ties
    for row in range(-1, 5):
        y = Q + row * 30 + 4
        for k in range(-1, 5):
            x = Q + k * 40 + (20 if row % 2 else 0)
            c.rect(x + 2, y + 2, 36, 26, light(sack, .06), r=11, sw=2.2, hl=True, sh=True)
            c.line(x + 20, y + 6, x + 20, y + 24, D["hell_l"], w=2.2)
    end_clip(c)
    if t2.face:
        clip_rect(c, t2.x0 + 3, t2.ytop1 + 2, t2.x1 - t2.x0 - 6, t2.face - 4)
        for k in range(-1, 8):
            c.line(Q + k * 20 + 10, t2.ytop1, Q + k * 20 + 10, t2.y1, dark(sack_d, .3), w=1.8)
        end_clip(c)


def barricade_tile(c, t):
    t2 = Tile(t.idx, inset=14, inset_top=30, face=30, bottom=16)
    body = D["bas"]
    # bone spikes sticking up behind the slab (drawn first)
    spikes = []
    if not (t.u or t.d) or t.l or t.r:
        spikes += [(Q + 20, t2.y0 + 6), (Q + 60, t2.y0 + 2), (Q + 100, t2.y0 + 6)]
    if t.u or t.d:
        spikes += [(t2.x0 + 10 if not t.l else Q + 22, Q + 40), (t2.x1 - 10 if not t.r else Q + 98, Q + 80)]
    block(c, t2, body, D["bas_d"], r=8)
    clip_rect(c, t2.x0 + 3, t2.y0 + 3, t2.x1 - t2.x0 - 6, t2.ytop1 - t2.y0 - 4)
    for k in range(-1, 5):
        c.line(Q + k * 40 + 20, -20, Q + k * 40 + 20, 180, dark(body, .35), w=2)
        c.line(-20, Q + k * 40 + 20, 180, Q + k * 40 + 20, dark(body, .35), w=2)
    end_clip(c)
    for x, y in spikes:
        c.poly([(x - 7, y + 10), (x, y - 16), (x + 7, y + 10)], D["bone"], sw=2.4, hl=False)
        c.line(x - 3, y + 6, x - 0.5, y - 10, light(D["bone"], .4), w=1.4)
    if t2.face:
        clip_rect(c, t2.x0 + 3, t2.ytop1 + 2, t2.x1 - t2.x0 - 6, t2.face - 4)
        for k in range(-1, 8):
            c.dot(Q + k * 20 + 10, t2.ytop1 + t2.face / 2, 2.4, D["ember"])
        end_clip(c)


def tile_icon(tile_fn, idx=0, ppc=64):
    """menu icon: one free-standing tile cut out of the atlas geometry, rendered on a 1x1 canvas"""
    def fn(view, cells, masked):
        c = Canvas(1, 1)
        # map tile (Q..Q+S) onto 0..128 with a little margin
        sc = 128 / S
        c.raw('<g transform="scale(%.4f) translate(%d %d)">' % (sc, -Q, -Q))
        tile_fn(c, Tile(idx))
        c.raw('</g>')
        return c
    return fn


# ---------------------------------------------------------------- registration
for tier in (1, 2, 3):
    tn = TIER_NAME[tier]
    for app in APPS:
        reg("Things/DNDM/Walls/DevilWall_%s/DevilWall_%s_%s" % (tn, tn, app), (lambda f: (lambda: atlas(f)))(stuff_tile(app, tier)), kind="atlas", grain=1)
        reg("Things/DNDM/Walls/Icons/DevilWall_%s_%s_MenuIcon" % (tn, app), tile_icon(stuff_tile(app, tier)), grain=0)
    reg("Things/DNDM/Walls/DevilFreeWall_%s" % tn, (lambda f: (lambda: atlas(f)))(free_tile(tier)), kind="atlas")
    reg("Things/DNDM/Walls/Icons/DevilFreeWall_%s_MenuIcon" % tn, tile_icon(free_tile(tier)), grain=0)
reg("Things/DNDM/Walls/DevilEverlastingWall", lambda: atlas(everlasting_tile), kind="atlas")
reg("Things/DNDM/Walls/Icons/DevilEverlastingWall_MenuIcon", tile_icon(everlasting_tile), grain=0)
reg("Things/DNDM/Defense/DevilSandbags_Atlas", lambda: atlas(sandbag_tile), kind="atlas")
reg("Things/DNDM/Defense/DevilSandbags_MenuIcon", tile_icon(sandbag_tile, 10), grain=0)
reg("Things/DNDM/Defense/DevilBarricade_Atlas", lambda: atlas(barricade_tile), kind="atlas")
reg("Things/DNDM/Defense/DevilBarricade_MenuIcon", tile_icon(barricade_tile, 10), grain=0)
