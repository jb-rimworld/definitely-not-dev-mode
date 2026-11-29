#!/usr/bin/env python3
"""Contact sheet of the floors as the game shows them: every gray floor texture x its def colour (the shader multiplies), 5 x 5 cells at
64 px per cell, next to vanilla floors when decoded vanilla textures are given (TileStone.png, GenericFloorTile.png, WoodFloor.png,
Carpet.png from RimWorld's Assets.zip). Also checks that every texture tiles and stays in the vanilla range, and shows the menu icons.

  uv run --with resvg-py --with pillow --with numpy python3 tools/art/floor_sheet.py [--ref <dir>]
  -> tools/art/out/contact_sheet_floors_tinted.png
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from dndmart import floors as F  # noqa: E402
from dndmart import floortex as ft  # noqa: E402

TEX = HERE.parents[1] / "Common" / "Textures"
OUT = HERE / "out"
VANILLA = [("TileSandstone", "TileStone", (126, 104, 94)), ("TileGranite", "TileStone", (105, 95, 97)), ("MetalTile", "GenericFloorTile", (94, 94, 94)),
           ("SterileTile", "GenericFloorTile", (181, 181, 181)), ("WoodPlankFloor", "WoodFloor", (108, 78, 55)), ("Carpet (white)", "Carpet", (200, 200, 200))]


def font(sz):
    for p in ("/System/Library/Fonts/Supplemental/Arial.ttf", "/System/Library/Fonts/Helvetica.ttc"):
        try:
            return ImageFont.truetype(p, sz)
        except Exception:
            pass
    return ImageFont.load_default()


def view(gray, color, cells=5, ppc=64):
    px = gray.width // 16 * cells
    return ft.tint(gray.crop((0, 0, px, px)), color).resize((cells * ppc, cells * ppc), Image.LANCZOS)


def main(argv):
    ref = argv[argv.index("--ref") + 1] if "--ref" in argv else None
    cards, problems = [], []
    if ref:
        for lab, tex, col in VANILLA:
            p = Path(ref) / (tex + ".png")
            if p.exists():
                cards.append(("vanilla " + lab, view(Image.open(p).convert("RGB"), col), None))
    seen = set()
    for d, col in F.FLOOR_COLORS.items():
        path = F.floor_texture(d)
        g = Image.open(TEX / (path + ".png")).convert("RGB")
        if path not in seen:
            seen.add(path)
            edge, lim = ft.seam_delta(g)
            m, s = ft.stats(g)
            print("%-40s %4d px  gray %5.1f / %4.1f  wrap step %.2f (inside up to %.2f)" % (path, g.width, m, s, edge, lim))
            if edge > lim:
                problems.append("%s does not tile" % path)
            if g.mode != "RGB" or g.width not in (512, 1024):
                problems.append("%s: %s %d px" % (path, g.mode, g.width))
        ic = TEX / (F.icon_path(d) + ".png")
        if not ic.exists():
            problems.append("missing icon " + F.icon_path(d))
        cards.append((d.replace("DNDM_", "").replace("Floor_", ""), view(g, col), Image.open(ic).convert("RGBA") if ic.exists() else None))
    w, pad, lab = 320, 16, 22
    cols = 6
    rows = (len(cards) + cols - 1) // cols
    sh = Image.new("RGB", (cols * (w + pad) + pad, rows * (w + lab + pad) + pad), (40, 38, 36))
    dr = ImageDraw.Draw(sh)
    f = font(15)
    for k, (t, im, icon) in enumerate(cards):
        x, y = pad + (k % cols) * (w + pad), pad + (k // cols) * (w + lab + pad)
        sh.paste(im, (x, y))
        if icon is not None:
            sh.paste(icon.resize((80, 80), Image.LANCZOS), (x + w - 86, y + 6), icon.resize((80, 80), Image.LANCZOS))
        a = np.asarray(im.convert("L"), float)
        dr.text((x, y + w + 3), "%s  (%.0f / %.1f)" % (t, a.mean(), a.std()), fill=(235, 230, 220), font=f)
    OUT.mkdir(parents=True, exist_ok=True)
    sh.save(OUT / "contact_sheet_floors_tinted.png")
    if problems:
        raise SystemExit("floor problems:\n  " + "\n  ".join(problems))
    print("ok ->", OUT / "contact_sheet_floors_tinted.png")


if __name__ == "__main__":
    main(sys.argv[1:])
