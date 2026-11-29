#!/usr/bin/env python3
"""Render every Devil's texture of Definitely Not Dev Mode into Common/Textures/Things/DNDM/... and build the contact sheet.

  uv run --with resvg-py --with pillow --with numpy python3 tools/art/build.py            # everything
  uv run --with resvg-py --with pillow --with numpy python3 tools/art/build.py Turret     # only paths containing "Turret"
  ... build.py --sheet-only

Style + primitives come from Hearth & Harbor (hhart.style, read-only import); the Devil's parts live in dndmart/kit.py.
"""
import io, random, sys, zlib
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "HearthHarbor" / "tools" / "art"))  # the hhart pipeline next to this repo
import numpy as np
import resvg_py
from PIL import Image, ImageDraw, ImageFont
from dndmart.reg import REG
import dndmart.all  # noqa: F401
import dndmart.genes  # noqa: F401  [Genes] area Genes (Biotech)
import dndmart.ideology, dndmart.royalty  # noqa: F401,E401  (faith wave: Ideology + Royalty areas)
import dndmart.gravship, dndmart.anomaly  # noqa: F401  [areas Gravship/Anomaly]
import dndmart.console  # noqa: F401  (area Console)
import dndmart.vef, dndmart.miscrobots  # noqa: F401,E401  (Other mods areas: VEF, MiscRobots)
import dndmart.dbh, dndmart.vpe, dndmart.rimefeller, dndmart.rimatomics, dndmart.vehicles, dndmart.androids  # noqa: F401,E401  (Other mods areas, wave 2)
import dndmart.armory  # noqa: F401  (2.2: area Armory)
import importlib as _il  # 2.1: every dndmart/angel_*.py and fortune*.py / worldrules*.py module registers itself (one per area)
for _m in sorted(p.stem for p in (HERE / "dndmart").glob("*.py") if p.stem.startswith(("angel_", "fortune", "worldrules"))):
    _il.import_module("dndmart." + _m)

ROOT = HERE.parents[1]
TEX = ROOT / "Common" / "Textures"
OUT = HERE / "out"


def render_svg(svg, w, h):
    b = resvg_py.svg_to_bytes(svg_string=svg, width=int(w), height=int(h))
    return Image.open(io.BytesIO(bytes(b))).convert("RGBA")


def grain(im, key, amount=2):
    if not amount:
        return im
    a = np.array(im).astype(np.int16)
    rng = np.random.default_rng(zlib.crc32(key.encode()))
    d = rng.integers(-amount, amount + 1, size=a.shape[:2])
    m = a[..., 3] > 200
    for ch in range(3):
        a[..., ch] = np.where(m, np.clip(a[..., ch] + d, 0, 255), a[..., ch])
    return Image.fromarray(a.astype(np.uint8), "RGBA")


def outputs(e):
    p = e["path"]
    k = e["kind"]
    if k == "multi":
        for v in ("south", "east", "north"):
            yield "%s_%s.png" % (p, v), v, False
            if e["masked"]:
                yield "%s_%sm.png" % (p, v), v, True
    else:
        yield "%s.png" % p, "single", False
        if e["masked"]:
            yield "%s_m.png" % p, "single", True


def render_entry(e):
    res = []
    for rel, view, ismask in outputs(e):
        k = e["kind"]
        if k == "terrain":
            im = e["fn"]()
        elif k == "atlas":
            svg = e["fn"]()
            im = render_svg(svg, e.get("px", 640), e.get("px", 640))
            im = grain(im, rel, e["grain"])
        else:
            cv = e["fn"](view, e["cells"], e["masked"])
            w, h = round(cv.wc * e["ppc"]), round(cv.hc * e["ppc"])
            im = render_svg(cv.svg(mask=ismask), w, h)
            if not ismask:
                im = grain(im, rel, e["grain"])
        dst = TEX / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        im.save(dst, optimize=True)
        res.append(rel)
    return res


# ---------------------------------------------------------------- contact sheet
def font(sz):
    for p in ("/System/Library/Fonts/Supplemental/Arial.ttf", "/System/Library/Fonts/Helvetica.ttc"):
        try:
            return ImageFont.truetype(p, sz)
        except Exception:
            pass
    return ImageFont.load_default()


def floor_bg(w, h, cell):
    """neutral concrete-tile floor so every texture is seen in context"""
    im = Image.new("RGB", (w, h), (128, 124, 116))
    d = ImageDraw.Draw(im)
    rnd = random.Random(3)
    for y in range(0, h, cell):
        for x in range(0, w, cell):
            v = rnd.randint(-5, 5)
            d.rectangle([x, y, x + cell - 1, y + cell - 1], fill=(128 + v, 124 + v, 116 + v), outline=(110, 106, 99))
    return im


def sheet(entries, scale_cell, name, width=2400, only=None):
    items = []
    for e in entries:
        if only and not only(e):
            continue
        for rel, view, ismask in outputs(e):
            if ismask:
                continue
            f = TEX / rel
            if not f.exists():
                continue
            im = Image.open(f).convert("RGBA")
            if e["kind"] == "terrain":
                im = im.crop((0, 0, 256, 256))  # 4x4 cells
                tw = th = int(4 * scale_cell)
            elif e["kind"] == "atlas":
                tw = th = int(e.get("sheet_cells", 4) * scale_cell * 4 / 3)
            else:
                w, h = e["cells"]
                if e["kind"] == "multi" and view == "east":
                    w, h = h, w
                tw, th = int(w * scale_cell), int(h * scale_cell)
            im = im.resize((max(1, tw), max(1, th)), Image.LANCZOS)
            lab = e["path"].split("/")[-1].replace("_MenuIcon", " icon") + ("" if view == "single" else " " + view[0])
            items.append((lab, im))
    pad, labh = 24, 26
    x = y = pad
    rowh = 0
    place = []
    f = font(15)
    for lab, im in items:
        wbox = max(im.width, int(f.getlength(lab)) + 6)
        if x + wbox > width - pad:
            x = pad
            y += rowh + labh + pad
            rowh = 0
        place.append((x, y, lab, im))
        x += wbox + pad
        rowh = max(rowh, im.height)
    H = y + rowh + labh + pad
    bg = floor_bg(width, H, int(scale_cell))
    d = ImageDraw.Draw(bg)
    f = font(15)
    for x, y, lab, im in place:
        bg.paste(im, (x, y), im)
        d.text((x, y + im.height + 4), lab, fill=(20, 16, 14), font=f)
    OUT.mkdir(parents=True, exist_ok=True)
    bg.save(OUT / name)
    return OUT / name


def linked_demo(e, scale_cell=64):
    """assemble an atlas into a small wall layout to check that links and corners read right"""
    atlas = Image.open(TEX / ("%s.png" % e["path"])).convert("RGBA")
    T = atlas.width // 4
    vis = T * 3 // 4
    off = T // 8
    layout = ["XXXXX..X", "X...X..X", "X.XXXXXX", "X...X...", "XXXXX.X."]
    Hc, Wc = len(layout), len(layout[0])
    out = Image.new("RGBA", (Wc * scale_cell, Hc * scale_cell), (0, 0, 0, 0))

    def has(r, c_):
        return 0 <= r < Hc and 0 <= c_ < Wc and layout[r][c_] == "X"
    for r in range(Hc):
        for c_ in range(Wc):
            if not has(r, c_):
                continue
            idx = (1 if has(r - 1, c_) else 0) | (2 if has(r, c_ + 1) else 0) | (4 if has(r + 1, c_) else 0) | (8 if has(r, c_ - 1) else 0)
            col, row = idx % 4, 3 - idx // 4
            tile = atlas.crop((col * T + off, row * T + off, col * T + off + vis, row * T + off + vis)).resize((scale_cell, scale_cell), Image.LANCZOS)
            out.alpha_composite(tile, (c_ * scale_cell, r * scale_cell))
    return out


def walls_sheet(entries):
    demos = [(e["path"].split("/")[-1], linked_demo(e)) for e in entries if e["kind"] == "atlas"]
    if not demos:
        return
    cols = 3
    w0, h0 = demos[0][1].size
    W = cols * (w0 + 30) + 30
    H = ((len(demos) + cols - 1) // cols) * (h0 + 50) + 30
    bg = floor_bg(W, H, 64)
    d = ImageDraw.Draw(bg)
    for i, (lab, im) in enumerate(demos):
        x = 30 + (i % cols) * (w0 + 30)
        y = 30 + (i // cols) * (h0 + 50)
        bg.paste(im, (x, y), im)
        d.text((x, y + h0 + 4), lab, fill=(20, 16, 14), font=font(15))
    bg.save(OUT / "contact_sheet_walls.png")


def main(argv):
    flt = [a for a in argv if not a.startswith("--")]
    if "--sheet-only" not in argv:
        n = 0
        for e in REG:
            if flt and not any(s in e["path"] for s in flt):
                continue
            n += len(render_entry(e))
        print("rendered", n, "png")
    sheet([e for e in REG if e["kind"] in ("single", "multi")], 128, "contact_sheet.png")
    sheet([e for e in REG if e["kind"] == "terrain"], 64, "contact_sheet_floors.png")
    walls_sheet(REG)
    mod = lambda p: p.split("/")[2] if p.startswith(("Things/", "Terrain/")) else p.split("/")[1]  # faith wave: DNDM/<Area>/... paths
    mods = sorted({mod(e["path"]) for e in REG if e["kind"] in ("single", "multi")})
    for m in mods:
        sheet([e for e in REG if e["kind"] in ("single", "multi") and mod(e["path"]) == m], 128, "module_%s.png" % m, width=1800)
    print("sheets in", OUT)


if __name__ == "__main__":
    main(sys.argv[1:])
