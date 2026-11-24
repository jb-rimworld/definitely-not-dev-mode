"""Furniture, extras and hospitality: beds, tables, dresser, bureau, emanators, auras, healing stations, ATM, concierge, critic,
shelves, research banks."""
import math
from .kit import *  # noqa: F401,F403
from .kit import D, P, TIER, TIER_NAME, OUT, light, dark, mix, Canvas, Frame, slab, cabinet, pips, plate, horns, horn, flame, sigil, \
    glowdot, plinth, crack, view_canvas, vents
from .reg import reg


def trim(c, f, col, ins=4, w=2.4):
    c.raw('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="5" fill="none" stroke="%s" stroke-width="%.1f"/>' % (
        *f.r(ins, ins, f.w - 2 * ins, f.h - 2 * ins), col, w))


def candle(c, x, y, s=1.0):
    c.rect(x - 4 * s, y - 12 * s, 8 * s, 14 * s, D["bone"], r=2, sw=1.8)
    c.glow(x, y - 18 * s, 14 * s, D["ember"], 0.45)
    flame(c, x, y - 11 * s, 11 * s, D["ember"], D["sun"], sw=1.2)


def skull(c, x, y, s=1.0):
    c.circle(x, y, 8 * s, D["bone"], sw=2)
    c.rect(x - 4.5 * s, y + 4 * s, 9 * s, 6 * s, D["bone"], r=2, sw=1.6, hl=False)
    c.dot(x - 3 * s, y, 2 * s, OUT)
    c.dot(x + 3 * s, y, 2 * s, OUT)
    horns(c, x, y - 5 * s, 7 * s, 5 * s, 0)


def book(c, x, y, w, h, col):
    c.rect(x, y, w, h, col, r=3, sw=2.2)
    c.rect(x + 3, y + 3, w / 2 - 4, h - 6, D["bone"], r=1.5, sw=1.2, hl=False, sh=False)
    c.rect(x + w / 2 + 1, y + 3, w / 2 - 4, h - 6, D["bone"], r=1.5, sw=1.2, hl=False, sh=False)
    for k in range(3):
        yy = y + 7 + k * (h - 14) / 2
        c.line(x + 6, yy, x + w / 2 - 4, yy, "#9c8f74", w=1.2)
        c.line(x + w / 2 + 4, yy, x + w - 6, yy, "#9c8f74", w=1.2)
    sigil(c, x + w * 0.75, y + h * 0.62, min(w, h) * 0.12, D["hell"])


# ---------------------------------------------------------------- beds (masked: green = sheet colour from the game)
def bed(cells):
    def fn(view, cl, masked):
        c = view_canvas(cells, view, masked)
        top_margin = 22 if view == "south" else 8
        X0, Y0, X1, Y1 = 8, top_margin, c.W - 8, c.H - 8
        ap = 14
        frame_c = D["obs"]
        c.rect(X0, Y1 - ap - 12, X1 - X0, ap + 12, dark(frame_c, .3), r=9, sw=3.5, m=None, hl=False)
        c.rect(X0, Y0, X1 - X0, Y1 - ap - Y0, frame_c, r=9, sw=3.5, m=None)
        f = Frame(view, (X0 + 7, Y0 + 7, X1 - X0 - 14, Y1 - ap - Y0 - 14))
        W, H = f.w, f.h
        # headboard (local y = 0), gold rail
        c.rect(*f.r(0, 0, W, 16), D["bas_l"], r=5, sw=2.6, m=None)
        c.rect(*f.r(4, 5, W - 8, 5), TIER[3], r=2, sw=1.4, hl=False, sh=False, m=None)
        # pillows (untinted)
        n = 2 if cells[0] >= 2 else 1
        for i in range(n):
            pw = (W - 12) / n - 6
            c.rect(*f.r(6 + i * (pw + 6) + 3, 20, pw, 26), D["bone"], r=9, sw=2.4, m=None)
        # blanket in the sheet colour (green mask) with a fold
        c.rect(*f.r(2, 52, W - 4, H - 54), "#e4e0da", r=8, sw=2.8, m="b")
        c.rect(*f.r(2, 52, W - 4, 14), "#f2efe9", r=6, sw=2.2, m="b")
        # devil sigil embroidered (untinted)
        sx, sy = f.pt(W / 2, 52 + (H - 54) * 0.55)
        sigil(c, sx, sy, 9, D["hell"])
        if view == "south":
            gap = (X1 - X0) * 0.34
            horns(c, (X0 + X1) / 2, Y0 + 4, 20, gap, 3)
        return c
    return fn


reg("Things/DNDM/Furniture/DevilBed", bed((1, 2)), kind="multi", cells=(1, 2), masked=True)
reg("Things/DNDM/Furniture/DevilDoubleBed", bed((2, 2)), kind="multi", cells=(2, 2), masked=True)


# ---------------------------------------------------------------- end table, dresser, noble bureau
@lambda f: reg("Things/DNDM/Furniture/DevilEndTable", f, kind="multi")
def endtable(view, cells, masked):
    c = view_canvas((1, 1), view)
    f = slab(c, view, D["bas"], apron=16, m=None)
    trim(c, f, D["brass"])
    candle(c, *f.pt(f.w * 0.3, f.h * 0.62), 1.4)
    skull(c, *f.pt(f.w * 0.7, f.h * 0.55), 1.4)
    return c


@lambda f: reg("Things/DNDM/Furniture/DevilDresser", f, kind="multi", cells=(2, 1))
def dresser(view, cells, masked):
    return dresser_draw(view, D["bas"], 0)


def dresser_draw(view, body, tier, concierge=False):
    c = view_canvas((2, 1), view)
    ap = 30 if view != "east" else 18
    f = slab(c, view, body, apron=ap, m=None)
    trim(c, f, TIER[tier] if tier else D["brass"])
    # drawers on the front face (only south/north show a long face)
    if view in ("south", "north"):
        y = c.H - 8 - ap / 2 - 6
        for i in range(3):
            x = 8 + (c.W - 16) * (i + 0.5) / 3
            c.line(x - 26, y - 9, x + 26, y - 9, dark(body, .5), w=1.6) if False else None
            c.rect(x - 22, y - 7, 44, 14, dark(body, .12), r=3, sw=2, hl=False)
            # horn handle
            c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % (x - 7, y + 1, x, y - 7, x + 7, y + 1, D["bone"]))
    if concierge:
        # reception: brass bell, signed contract, quill, key hook
        bx, by = f.pt(f.w * 0.78, f.h * 0.5)
        c.circle(bx, by, 12, D["brass"], sw=2.6)
        c.circle(bx - 3, by - 3, 3.5, light(D["brass"], .5), sw=0, hl=False, sh=False)
        cx_, cy_, cw, ch = f.r(f.w * 0.12, f.h * 0.18, f.w * 0.34, f.h * 0.64)
        c.rect(cx_, cy_, cw, ch, D["bone"], r=3, sw=2.2)
        for k in range(3):
            c.line(cx_ + 6, cy_ + 8 + k * 8, cx_ + cw - 8, cy_ + 8 + k * 8, "#a1957a", w=1.3)
        c.line(cx_ + cw * 0.5, cy_ + ch - 8, cx_ + cw - 6, cy_ + ch - 12, D["hell"], w=2.4)  # signature in red
        qx, qy = f.pt(f.w * 0.55, f.h * 0.55)
        c.line(qx, qy + 8, qx + 14, qy - 12, OUT, w=4.5)
        c.line(qx, qy + 8, qx + 14, qy - 12, D["hell_l"], w=2.2)
        if tier:
            px, py = f.pt(f.w * 0.55, f.h * 0.15)
            pips(c, px, py, tier, r=3.6, gap=10)
    else:
        # mirror stand with horns + perfume bottles
        mx, my = f.pt(f.w * 0.3, f.h * 0.45)
        c.ellipse(mx, my, 16, 12, D["brass"], sw=2.4)
        c.ellipse(mx, my, 11, 8, "#9cc4cf", sw=1.6, hl=False, sh=False)
        for k, col in enumerate((D["hell"], D["violet"], D["jade"])):
            bx, by = f.pt(f.w * (0.6 + k * 0.1), f.h * 0.5)
            c.rect(bx - 4, by - 8, 8, 14, col, r=3, sw=1.8)
    return c


reg("Things/DNDM/Furniture/DevilNobleBureau", lambda v, cl, m: bureau(v), kind="multi")


def bureau(view):
    c = view_canvas((1, 1), view)
    f = slab(c, view, D["hell_d"], apron=18, m=None)
    trim(c, f, TIER[3])
    px, py, pw, ph = f.r(f.w * 0.12, f.h * 0.18, f.w * 0.5, f.h * 0.62)
    c.rect(px, py, pw, ph, D["bone"], r=3, sw=2.2)
    for k in range(3):
        c.line(px + 5, py + 8 + k * 7, px + pw - 6, py + 8 + k * 7, "#a1957a", w=1.2)
    c.circle(*f.pt(f.w * 0.78, f.h * 0.35), 7, D["obs"], sw=2)
    qx, qy = f.pt(f.w * 0.78, f.h * 0.35)
    c.line(qx, qy, qx + 6, qy - 18, OUT, w=4)
    c.line(qx, qy, qx + 6, qy - 18, D["bone"], w=2)
    # tiny crown
    cx_, cy_ = f.pt(f.w * 0.78, f.h * 0.75)
    c.poly([(cx_ - 9, cy_ + 5), (cx_ - 9, cy_ - 5), (cx_ - 4, cy_), (cx_, cy_ - 7), (cx_ + 4, cy_), (cx_ + 9, cy_ - 5), (cx_ + 9, cy_ + 5)], TIER[3], sw=2)
    return c


# ---------------------------------------------------------------- critic's armchair (throne)
@lambda f: reg("Things/DNDM/Hospitality/DevilCriticThrone", f, kind="multi")
def throne(view, cells, masked):
    c = view_canvas((1, 1), view)
    top = 26 if view == "south" else 10
    X0, Y0, X1, Y1 = 12, top, 116, 116
    f = Frame(view, (X0, Y0, X1 - X0, Y1 - Y0 - 12))
    c.rect(X0, Y1 - 22, X1 - X0, 22, D["obs_d"], r=8, sw=3.4, hl=False)
    W, H = f.w, f.h
    # back (local y 0..22), arms, seat
    c.rect(*f.r(0, 0, W, 24), D["obs"], r=8, sw=3.4)
    c.rect(*f.r(0, 18, 18, H - 18), D["obs"], r=7, sw=3.2)
    c.rect(*f.r(W - 18, 18, 18, H - 18), D["obs"], r=7, sw=3.2)
    c.rect(*f.r(16, 20, W - 32, H - 22), D["hell"], r=9, sw=3)
    c.rect(*f.r(22, 26, W - 44, 18), D["hell_l"], r=6, sw=2, hl=False)
    c.rect(*f.r(4, 6, W - 8, 6), TIER[3], r=2, sw=1.4, hl=False, sh=False)
    sx, sy = f.pt(W / 2, H * 0.68)
    sigil(c, sx, sy, 9, TIER[3])
    if view == "south":
        horns(c, 64, Y0 + 4, 22, 30, 3)
    return c


# ---------------------------------------------------------------- upright machines: healing station, ATM
def machine(view, body, face_fn, tier, horned=True):
    c = view_canvas((1, 1), view)
    if horned and view != "north":
        pass
    face = cabinet(c, view, body, w_frac=0.74, cap=16, margin=12, m=None)
    x, y, w, h = face
    if view == "south":
        face_fn(c, x, y, w, h)
    elif view == "north":
        for k in range(4):
            c.line(x + 8, y + 12 + k * 12, x + w - 8, y + 12 + k * 12, dark(body, .45), w=3)
    else:
        c.rect(x + w * 0.2, y + 10, w * 0.5, 10, D["obs_d"], r=3, sw=1.8, hl=False)
    if horned:
        bw = (c.W - 24) * (0.74 if view != "east" else 0.74 * 0.78)
        horns(c, 64, 14, 18, bw * 0.32, tier)
    if tier:
        plate(c, 64, c.H - 24, tier)
    return c


def heal_face(c, x, y, w, h):
    c.rect(x + 4, y + 2, w - 8, h * 0.48, D["obs_d"], r=5, sw=2.4, hl=False)
    pts = [(x + 8, y + h * 0.27), (x + w * 0.3, y + h * 0.27), (x + w * 0.4, y + h * 0.1), (x + w * 0.5, y + h * 0.42), (x + w * 0.6, y + h * 0.2), (x + w * 0.68, y + h * 0.27), (x + w - 8, y + h * 0.27)]
    c.pline(pts, D["jade"], 2.6)
    c.glow(x + w / 2, y + h * 0.25, w * 0.5, D["jade"], 0.25)
    # jade heart with tiny horns
    hx, hy = x + w / 2, y + h * 0.66
    c.path("M%.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f C%.1f %.1f %.1f %.1f %.1f %.1f Z" % (
        hx, hy + 9, hx - 14, hy - 1, hx - 8, hy - 12, hx, hy - 5, hx + 8, hy - 12, hx + 14, hy - 1, hx, hy + 9), D["jade"], sw=2.2)


def atm_face(c, x, y, w, h):
    c.rect(x + 4, y + 2, w - 8, h * 0.4, D["obs_d"], r=5, sw=2.4, hl=False)
    c.raw('<text x="%.1f" y="%.1f" font-family="Arial" font-weight="bold" font-size="20" text-anchor="middle" fill="%s">$</text>' % (x + w / 2, y + h * 0.31, D["ember_l"]))
    c.glow(x + w / 2, y + h * 0.2, w * 0.5, D["ember"], 0.22)
    for r_ in range(2):
        for k in range(3):
            c.rect(x + 8 + k * (w - 16) / 3, y + h * 0.5 + r_ * 11, (w - 16) / 3 - 4, 8, D["bas_l"], r=2, sw=1.4, hl=False, sh=False)
    c.rect(x + w * 0.2, y + h * 0.82, w * 0.6, 5, "#100c0b", r=2, sw=0, hl=False, sh=False)


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg("Things/DNDM/Extras/DevilHealingStation_%s" % tn, (lambda t: lambda v, cl, m: machine(v, D["bas"], heal_face, t))(t), kind="multi")
    reg("Things/DNDM/Hospitality/DevilATM_%s" % tn, (lambda t: lambda v, cl, m: machine(v, D["hell_d"], atm_face, t))(t), kind="multi")
    reg("Things/DNDM/Hospitality/DevilConcierge_%s" % tn, (lambda t: lambda v, cl, m: dresser_draw(v, D["obs"], t, True))(t), kind="multi", cells=(2, 1))


# ---------------------------------------------------------------- emanators, mood auras, croupier (1x1 buildings drawn at 1.5)
def pedestal(c, tier, top_col=None):
    W = c.W
    cx = W / 2
    plinth(c, cx, W * 0.64, W * 0.27, top_col or D["bas"], apron=14)
    if tier:
        plate(c, cx, W * 0.64 + W * 0.27 + 7, tier)
    return cx


def emanator(tier):
    def fn(view, cells, masked):
        c = Canvas(1.5, 1.5)
        cx = pedestal(c, tier, D["obs"])
        W = c.W
        # obsidian tuning fork with violet psychic rings
        c.glow(cx, W * 0.36, W * 0.36, D["violet"], 0.4)
        for r_ in (0.2, 0.28):
            c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="2.4" stroke-opacity="0.8"/>' % (cx, W * 0.42, W * r_, W * r_ * 0.38, D["violet_l"]))
        c.rect(cx - 8, W * 0.42, 16, W * 0.3, D["obs_l"], r=4, sw=2.8)
        for s in (-1, 1):
            c.rect(cx + s * 16 - 6, W * 0.12, 12, W * 0.34, D["obs_l"], r=5, sw=2.8)
        c.rect(cx - 22, W * 0.4, 44, 12, D["obs_l"], r=5, sw=2.6)
        for s in (-1, 1):
            c.circle(cx + s * 16, W * 0.12, 6, D["violet_l"], sw=2)
        glowdot(c, cx, W * 0.6, 6, D["violet"], 0.4)
        return c
    return fn


def aura(tier):
    def fn(view, cells, masked):
        c = Canvas(1.5, 1.5)
        cx = pedestal(c, tier)
        W = c.W
        # floating smiling ember orb with horns: mood, but make it hellish
        y = W * 0.38
        c.glow(cx, y, W * 0.4, D["ember"], 0.45)
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="2.6" stroke-dasharray="8 6"/>' % (cx, W * 0.66, W * 0.26, W * 0.08, D["ember_l"]))
        horns(c, cx, y - 22, 20, 14, tier)
        c.circle(cx, y, 26, D["ember"], sw=3)
        c.circle(cx - 8, y - 8, 7, D["ember_l"], sw=0, hl=False, sh=False)
        c.dot(cx - 9, y - 2, 3.4, OUT)
        c.dot(cx + 9, y - 2, 3.4, OUT)
        c.raw('<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" fill="none" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % (cx - 11, y + 7, cx, y + 16, cx + 11, y + 7, OUT))
        return c
    return fn


@lambda f: reg("Things/DNDM/Hospitality/DevilCroupier", f, cells=(1.5, 1.5))
def croupier(view, cells, masked):
    c = Canvas(1.5, 1.5)
    cx = pedestal(c, 0, P["felt"])
    W = c.W
    c.glow(cx, W * 0.38, W * 0.38, D["hell_l"], 0.35)
    # top hat with horns poking through, two dice
    y = W * 0.4
    c.rect(cx - 30, y + 14, 60, 10, D["obs"], r=4, sw=2.8)
    c.rect(cx - 20, y - 22, 40, 40, D["obs"], r=5, sw=2.8)
    c.rect(cx - 20, y + 4, 40, 8, D["hell"], r=2, sw=1.8, hl=False)
    horns(c, cx, y - 14, 18, 24, 3)
    for dx, rot in ((-34, -12), (30, 14)):
        x0, y0 = cx + dx, y + 46
        c.raw('<g transform="rotate(%d %.1f %.1f)">' % (rot, x0, y0))
        c.rect(x0 - 10, y0 - 10, 20, 20, D["bone"], r=4, sw=2.2)
        c.dot(x0 - 4, y0 - 4, 2.2, D["hell"])
        c.dot(x0 + 4, y0 + 4, 2.2, D["hell"])
        c.dot(x0, y0, 2.2, D["hell"])
        c.raw('</g>')
    return c


for t in (1, 2, 3):
    tn = TIER_NAME[t]
    reg("Things/DNDM/Furniture/DevilEmanator_%s" % tn, emanator(t), cells=(1.5, 1.5))
    reg("Things/DNDM/Extras/DevilMoodAura_%s" % tn, aura(t), cells=(1.5, 1.5))


# ---------------------------------------------------------------- infinite shelves (2x1)
def shelf(tier):
    def fn(view, cells, masked):
        c = view_canvas((2, 1), view)
        f = slab(c, view, D["obs"], apron=16, m=None)
        W, H = f.w, f.h
        c.rect(*f.r(4, 4, W - 8, H - 8), D["bas_l"], r=4, sw=2.4, hl=False)
        for k in (1, 2):
            c.rect(*f.r(W * k / 3 - 3, 2, 6, H - 4), D["obs"], r=2, sw=2, hl=False, sh=False)
        for k in range(1, 4):
            c.line(*f.pt(8, H * k / 4), *f.pt(W - 8, H * k / 4), dark(D["bas_l"], .25), w=1.6)
        # endless-depth rune in the middle bay
        sx, sy = f.pt(W / 2, H / 2)
        c.glow(sx, sy, 26, D["ember"], 0.3)
        rune = "M%.1f %.1f c-14 -16 -30 0 -15 8 c15 8 15 -24 30 -16 c15 8 -1 24 -15 8" % (sx, sy)
        c.raw('<path d="%s" fill="none" stroke="%s" stroke-width="7" stroke-linecap="round"/>' % (rune, OUT))
        c.raw('<path d="%s" fill="none" stroke="%s" stroke-width="3.6" stroke-linecap="round"/>' % (rune, D["ember_l"]))
        for px_, py_ in ((0, 0), (W, 0)):
            x, y = f.pt(px_, py_)
            c.circle(x, y, 6, TIER[tier], sw=2)
        if view != "east":
            plate(c, c.W / 2, c.H - 16, tier)
        else:
            plate(c, c.W / 2, c.H - 16, tier, w=None)
        return c
    return fn


for t in (1, 2, 3):
    reg("Things/DNDM/Extras/DevilShelf_%s" % TIER_NAME[t], shelf(t), kind="multi", cells=(2, 1))


# ---------------------------------------------------------------- research banks (3x2 / 5x2)
def research(cells, tier):
    def fn(view, cl, masked):
        c = view_canvas(cells, view)
        f = slab(c, view, D["bas"], apron=20, m=None)
        W, H = f.w, f.h
        trim(c, f, TIER[tier])
        # ember monitors along the back edge
        n = 1 if cells[0] <= 3 else 2
        for i in range(n):
            mx = W * (0.55 + i * 0.25) if n == 2 else W * 0.62
            x, y, w, h = f.r(mx - W * 0.1, 8, W * 0.2, H * 0.32)
            c.rect(x, y, w, h, D["obs_d"], r=5, sw=2.6)
            c.rect(x + 5, y + 5, w - 10, h - 10, D["ember_d"], r=3, sw=0, hl=False, sh=False)
            c.glow(x + w / 2, y + h / 2, max(w, h) * 0.6, D["ember"], 0.25)
            for k in range(3):
                if f.swap():
                    c.line(x + 10 + k * (w - 20) / 2, y + 9, x + 10 + k * (w - 20) / 2, y + h - 9, D["ember_l"], w=1.6)
                else:
                    c.line(x + 9, y + 10 + k * (h - 20) / 2, x + w - 9, y + 10 + k * (h - 20) / 2, D["ember_l"], w=1.6)
        # open grimoire, skull candle, orrery
        bx, by, bw, bh = f.r(W * 0.08, H * 0.35, W * 0.26, H * 0.5)
        book(c, bx, by, bw, bh, D["hell_d"])
        rx_, ry_ = f.pt(W * (0.5 if n == 1 else 0.36), H * 0.62)
        rr = min(W, H) * 0.2
        c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="3"/>' % (rx_, ry_, rr, D["hell_l"]))
        c.raw('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="none" stroke="%s" stroke-width="2" stroke-dasharray="6 5"/>' % (rx_, ry_, rr * 0.78, D["hell_l"]))
        sigil(c, rx_, ry_ + rr * 0.1, rr * 0.45, D["ember"])
        for k in range(5):
            a = math.radians(-90 + k * 72)
            candle(c, rx_ + math.cos(a) * rr, ry_ + math.sin(a) * rr + 6, 1.3)
        skull(c, *f.pt(W * 0.08 + 14, H * 0.18), 1.6)
        for k in range(3):
            px_, py_, pw_, ph_ = f.r(W * (0.2 + k * 0.05), H * 0.08 + k * 6, 30, 22)
            c.rect(px_, py_, pw_, ph_, D["bone"], r=2, sw=1.8)
        ox, oy = f.pt(W * (0.86 if n == 1 else 0.86), H * 0.74)
        c.circle(ox, oy, 15, D["brass_d"], sw=2.4)
        c.raw('<ellipse cx="%.1f" cy="%.1f" rx="22" ry="8" fill="none" stroke="%s" stroke-width="2.2"/>' % (ox, oy, D["brass"]))
        c.circle(ox, oy, 6, D["ember"], sw=1.6, hl=False, sh=False)
        c.circle(ox + 20, oy - 3, 3.4, D["ice"], sw=1.2, hl=False, sh=False)
        if view != "east":
            plate(c, c.W / 2, c.H - 18, tier)
        return c
    return fn


reg("Things/DNDM/Extras/DevilResearchBank_MkI", research((3, 2), 1), kind="multi", cells=(3, 2))
reg("Things/DNDM/Extras/DevilResearchBank_MkII", research((5, 2), 2), kind="multi", cells=(5, 2))
reg("Things/DNDM/Extras/DevilResearchBank_MkIII", research((5, 2), 3), kind="multi", cells=(5, 2))
