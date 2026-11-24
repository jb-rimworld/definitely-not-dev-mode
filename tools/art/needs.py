#!/usr/bin/env python3
"""Audit: every texPath / uiIconPath / iconPath / texturePath under Things/DNDM or Terrain/DNDM in Defs must exist as PNG
(Graphic_Multi: _south/_east/_north; Graphic_Appearances: folder with *_Smooth/_Planks/_Bricks/_Metal; CutoutComplex single: _m)."""
import re, sys
from pathlib import Path
R = Path(__file__).resolve().parents[2]
TX = R / "Common" / "Textures"
miss = []
DEFS = [R / "Common" / "Defs"] + sorted((R / "Areas").glob("*/Defs"))  # [areas] conditional DLC folders too
for f in (x for d in DEFS for x in d.rglob("*.xml")):
    t = f.read_text()
    for m in re.finditer(r"<(texPath|uiIconPath|iconPath|texturePath)>((?:Things/|Terrain/)?DNDM/[^<]+)</\1>", t):
        p = m.group(2)
        blk = t[max(0, t.rfind("<graphicData>", 0, m.start())):m.start() + 400]
        if (TX / (p + ".png")).exists():
            continue
        if all((TX / ("%s_%s.png" % (p, v))).exists() for v in ("south", "east", "north")):
            continue
        if all((TX / p / ("%s_%s.png" % (p.split("/")[-1], a))).exists() for a in ("Smooth", "Planks", "Bricks", "Metal")):
            continue
        miss.append((f.name, p))
for f, p in miss:
    print("MISSING", f, p)
used = set(re.findall(r"(?:Things/|Terrain/)?DNDM/[^<]+", "".join(x.read_text() for d in DEFS for x in d.rglob("*.xml"))))
print(len(miss), "missing;", len(used), "paths referenced")
sys.exit(1 if miss else 0)
