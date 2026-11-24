"""Linked atlases (vanilla layout): 4x4 tiles, tile index = link bits (up 1, right 2, down 4, left 8),
column = index % 4, row from the BOTTOM = index // 4. The game samples only the centre 3/4 of each tile, the outer 1/8 is bleed.
Here: atlas 640 x 640, tile 160 units, visible cell = [20, 140]."""
from .kit import *  # noqa: F401,F403
from .kit import Canvas, D, OUT, light, dark

T = 160
Q = 20      # bleed
S = 120     # visible cell
_cid = [0]


def cid():
    _cid[0] += 1
    return "k%d" % _cid[0]


class Tile:
    """geometry of one tile for a block-style linked thing (walls, sandbags, barricades)"""

    def __init__(self, idx, inset=3, inset_top=3, face=34, bottom=2):
        self.idx = idx
        self.u, self.r, self.d, self.l = bool(idx & 1), bool(idx & 2), bool(idx & 4), bool(idx & 8)
        self.x0 = -12 if self.l else Q + inset
        self.x1 = T + 12 if self.r else Q + S - inset
        self.y0 = -12 if self.u else Q + inset_top
        self.y1 = T + 12 if self.d else Q + S - bottom
        self.face = 0 if self.d else face
        self.ytop1 = self.y1 - self.face  # end of the top surface


def atlas(tile_fn, px=640):
    """tile_fn(c, tile) draws one tile in local coordinates (0..160); returns the whole atlas SVG"""
    c = Canvas(5, 5)  # 640 units
    for idx in range(16):
        col, row = idx % 4, 3 - idx // 4
        k = cid()
        c.raw('<defs><clipPath id="%s"><rect x="0" y="0" width="%d" height="%d"/></clipPath></defs>' % (k, T, T))
        c.raw('<g transform="translate(%d %d)" clip-path="url(#%s)">' % (col * T, row * T, k))
        tile_fn(c, Tile(idx))
        c.raw('</g>')
    return c.svg()


def clip_rect(c, x, y, w, h):
    k = cid()
    c.raw('<defs><clipPath id="%s"><rect x="%.1f" y="%.1f" width="%.1f" height="%.1f"/></clipPath></defs><g clip-path="url(#%s)">' % (k, x, y, w, h, k))


def end_clip(c):
    c.raw('</g>')


def block(c, t, top, face, sw=4, r=7, edge_light=True):
    """draw the wall block of tile t: top surface + front face where nothing links below. returns nothing"""
    x0, x1, y0, y1 = t.x0, t.x1, t.y0, t.y1
    # whole silhouette with outline (outline outside the tile on linked sides is clipped away)
    c.rect(x0, y0, x1 - x0, y1 - y0, face if t.face else top, r=r, sw=sw, hl=False, sh=False)
    if t.face:
        c.rect(x0, y0, x1 - x0, t.ytop1 - y0, top, r=r, sw=sw, hl=False, sh=False)
        # face shading: light line under the top edge, darker bottom
        c.line(x0 + 4, t.ytop1 + 3.5, x1 - 4, t.ytop1 + 3.5, light(face, .25), w=2.2)
        c.line(x0 + 4, y1 - 4, x1 - 4, y1 - 4, dark(face, .3), w=2.2)
    if edge_light:
        if not t.u:
            c.line(x0 + 6, y0 + 4.5, x1 - 6, y0 + 4.5, light(top, .3), w=2.4)
        if not t.l:
            c.line(x0 + 4.5, y0 + 6, x0 + 4.5, t.ytop1 - 4, light(top, .22), w=2.4)
        if not t.r:
            c.line(x1 - 4.5, y0 + 6, x1 - 4.5, t.ytop1 - 4, dark(top, .28), w=2.4)


def pts_in(t, step, off=0, face=False):
    """grid points inside the visible part of the top surface (cell coordinates) for scattering details"""
    ys = (t.ytop1 + 4, min(t.y1, Q + S)) if face else (max(t.y0, Q), min(t.ytop1, Q + S))
    xs = (max(t.x0, Q), min(t.x1, Q + S))
    out = []
    y = ys[0] + off
    while y < ys[1]:
        x = xs[0] + off
        while x < xs[1]:
            out.append((x, y))
            x += step
        y += step
    return out
