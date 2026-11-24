"""Registry for the Devil's textures (own list, so the H&H textures are never imported or rendered here)."""
REG = []


def tex(path, kind="single", cells=(1, 1), masked=False, ppc=64, grain=2, **kw):
    """kind: single | multi (south/east/north) | atlas (linked 4x4 atlas, fn returns SVG string) | terrain (fn returns PIL image)
    cells: canvas size in cells (south orientation, = drawSize of the def)."""
    def deco(fn):
        REG.append(dict(path=path, kind=kind, cells=cells, masked=masked, ppc=ppc, grain=grain, fn=fn, **kw))
        return fn
    return deco


def reg(path, fn, **kw):
    """register a lambda/closure (for tier loops)"""
    return tex(path, **kw)(fn)
