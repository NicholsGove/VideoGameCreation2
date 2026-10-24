"""The Furnace Choir, Three Mouths, One Fire (floor 11, the Smelt).

A beehive kiln of sooty firebrick, as wide as a house, with a stove built
against each side of it. Three iron chimney-heads grow out of it on short
necks: masks with grille mouths that glow when they sing. Two bellows lie on
its shoulders like folded wings. It never walks.

  bosses  furnace_choir            the kiln (208 x 104): door shut, door
                                   falling, the core bare, breathing in and
                                   out, and every one of those again with
                                   the brick split and glowing ("_c")
          furnace_choir_bass       the left head: a wide bucket jaw (lobs slag)
          furnace_choir_tenor      the middle head: a long mask under a
                                   pointed cowl (breathes a lane of flame)
          furnace_choir_treble     the right head: a small round mask with a
                                   crest of whistle pipes (sprays embers)
  props   furnace_choir_remains    the kiln cold and fallen in
          furnace_choir_wall_*     the back wall of the smelt
          furnace_choir_chan_*     the casting channels cut in the floor (flat)
          furnace_choir_slag, _slagfire, _flame, _scorch, ...   what it throws
  tiles   furnace_choir_floor_*    the foundry floor
"""
import math, random
from PIL import Image
from core import *

BW, BH = 208, 112
CX, GY = 104, 98            # the ground point: the middle of the kiln's foot
DR, DRUM, CAP = 58, 26, 34  # half width, height of the straight wall, height of the dome over it
STOVE_X = 80                # the stoves' centres, either side
ANCHOR = {'bass': (-STOVE_X, -25), 'tenor': (0, -38), 'treble': (STOVE_X, -25)}   # where each neck is rooted

PAL = build_palette({
    RUST: '#84483a',        # firebrick
    LEATHER: '#523a3a',     # brick gone dark with soot, mortar
    DARK: '#37343f',        # black iron
    STEEL: '#7a808c',       # iron where it is worn bright
    STONE: '#80786f',       # ash, the arch stones, smoke
    EMBER: '#f08a2a',
    BRASS: '#ffc64a',       # yellow fire
    LINEN: '#fff1cc',       # white heat
    RED: '#b5341f',
    WOOD: '#7f5836',
    BURLAP: '#8f6c4c',      # bellows leather
    DIRT: '#5a4a44',        # the floor: packed ash and sand
    KHAKI: '#b08a3e',       # the treble's whistles: tarnished brass
})


# --------------------------------------------------------------- small tools

def poly(b, pts, ramp, s):
    ys = [p[1] for p in pts]
    for y in range(int(math.floor(min(ys))), int(math.ceil(max(ys))) + 1):
        xs = []
        yc = y + 0.01
        n = len(pts)
        for i in range(n):
            (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
            if (y0 <= yc < y1) or (y1 <= yc < y0):
                xs.append(x0 + (yc - y0) * (x1 - x0) / (y1 - y0))
        xs.sort()
        for i in range(0, len(xs) - 1, 2):
            for x in range(int(round(xs[i])), int(round(xs[i + 1])) + 1):
                b.px(x, y, ramp, s)


def thick(b, x0, y0, x1, y1, ramp, s, w=2):
    n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
    for i in range(n + 1):
        t = i / max(1, n)
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        for dy in range(w):
            for dx in range(w):
                b.px(int(round(x)) + dx - (w - 1) // 2, int(round(y)) + dy - (w - 1) // 2, ramp, s)


def hsh(a, b=0, c=0):
    n = (a * 374761393 + b * 668265263 + c * 2147483647) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0


def crop(buf, x0, y0, x1, y1):
    out = Buf(x1 - x0, y1 - y0)
    out.blit(buf, dx=-x0, dy=-y0)
    return out


def fire_px(b, x, y, heat):
    """One pixel of fire by how hot it is (0 deep red .. 1 white)."""
    if heat > 0.86:
        b.px(x, y, LINEN, 4)
    elif heat > 0.66:
        b.px(x, y, BRASS, 4)
    elif heat > 0.46:
        b.px(x, y, EMBER, 4)
    elif heat > 0.26:
        b.px(x, y, EMBER, 3)
    elif heat > 0.1:
        b.px(x, y, RED, 3)
    else:
        b.px(x, y, RED, 2)


def smoke(b, x, y, f, n=3, rise=3.0, ramp=STONE, drift=0.7):
    """Puffs that climb, swell and thin: f runs 0..3."""
    for k in range(n):
        ph = (f + k * 4.0 / n) % 4
        yy = y - 1 - ph * rise
        xx = x + ph * drift + (k % 2)
        r = 1.2 + ph * 0.5
        if yy - r < 0:
            continue
        b.ellipse(xx, yy, r, r * 0.85, ramp, 2 if ph < 1.3 else 3)
        b.px(xx - r * 0.5, yy - r * 0.5, ramp, 4)


# --------------------------------------------------------------- the kiln

def half_width(y):
    """Half the kiln's width at a height (frame y)."""
    if y >= GY - DRUM:
        return DR
    h = (GY - DRUM - y) / CAP
    return DR * math.sqrt(max(0.0, 1 - h * h))


def sag(x, k=4.0):
    u = min(1.0, abs(x - CX) / DR)
    return k * (1 - math.sqrt(1 - u * u))


def in_kiln(x, y):
    w = half_width(y)
    return w > 0.5 and abs(x - CX) <= w and y <= GY - sag(x)


def course_v(x, y):
    """Height up the wall, measured along the curve of the courses."""
    k = 4.0 + 5.0 * max(0.0, min(1.0, (GY - DRUM - y) / CAP))
    return GY - y - sag(x, k)


def lon(x, y):
    w = half_width(y)
    return math.asin(max(-1.0, min(1.0, (x - CX) / max(1.0, w))))


def in_arch(x, y, grow=0):
    """The door's opening (grow > 0: the ring of stones round it)."""
    dx = abs(x - CX)
    if y > GY - 1 or dx > 14 + grow:
        return False
    if y >= GY - 17:
        return True
    return dx * dx + (GY - 17 - y) ** 2 <= (14 + grow) ** 2


CRACKS = [
    [(-44, -30), (-39, -38), (-41, -45), (-33, -52), (-35, -58)],
    [(-39, -38), (-31, -36), (-27, -30)],
    [(30, -12), (34, -22), (31, -30), (38, -39), (36, -47), (42, -52)],
    [(34, -22), (42, -24), (47, -19)],
    [(-22, -8), (-25, -17), (-20, -24)],
    [(20, -50), (24, -57), (21, -63)],
]


def cut_line(x, c):
    """How high the wall still stands at x once the dome has come down (c 0..1)."""
    top = (DRUM + CAP) - c * (CAP + DRUM * 0.3)
    return top + (hsh(x // 3, 77) - 0.5) * 9 * c + (hsh(x, 5) - 0.5) * 2 - (x - CX) / float(DR) * 5 * c


def gone(x, y, c, hole):
    """Brick that has fallen: above the broken rim, or inside the breach in the crown."""
    if c > 0 and GY - y > cut_line(x, c):
        return True
    if hole > 0:
        d = math.hypot(x - (CX + 5), (y - (GY - DRUM - CAP + 9)) * 1.25)
        if d < hole + (hsh(x // 2, y // 2, 31) - 0.5) * 5:
            return True
    return False


def kiln(b, cracked=False, fire=0, soot_seed=7, c=0.0, hole=0.0, arch=True):
    """Brick, bands and the stones of the arch. No door, no stoves."""
    for y in range(0, GY + 1):
        for x in range(CX - DR - 1, CX + DR + 2):
            if not in_kiln(x, y):
                continue
            if gone(x, y, c, hole):
                if hole > 0 and not (c > 0 and GY - y > cut_line(x, c)):
                    # through the breach: the dark inside, and the fire still in it
                    d = math.hypot(x - (CX + 5), (y - (GY - DRUM - CAP + 9)) * 1.25)
                    if d > hole - 3:
                        b.px(x, y, LEATHER, 1)
                    elif fire >= 0 and y > GY - DRUM - CAP + 9 + hole * 0.25:
                        fire_px(b, x, y, 0.3 + 0.25 * math.sin(x * 0.9 + fire) + (y - (GY - DRUM - CAP + 9)) * 0.03)
                    else:
                        b.px(x, y, INK, 1)
                continue
            v = course_v(x, y)
            w = half_width(y)
            nx = (x - CX) / max(1.0, w)
            h = max(0.0, (GY - DRUM - y) / CAP)
            lit = -nx * 0.78 + h * 0.55 - 0.08
            s = 3
            if lit > 0.5:
                s = 4
            if lit < -0.3:
                s = 2
            if lit < -0.72:
                s = 1
            j = int(v // 5)
            a = lon(x, y) * (w if y < GY - DRUM else DR) + (4.5 if j % 2 else 0) + 400
            bi = int(a // 9)
            mortar = int(v) % 5 == 0 or int(a) % 9 == 0
            # soot: thick over the crown and in a plume above the door
            soot = h * h * 1.1 + hsh(bi, j, soot_seed) * 0.5
            if abs(x - CX) < 22 and v > 30:
                soot += 0.5 - abs(x - CX) / 44.0
            r = hsh(bi, j, 3)
            # heat has blackened the brick round the door
            da = math.hypot(x - CX, min(0, y - (GY - 17)) * 1.0) if y < GY - 17 else abs(x - CX)
            if da < 27:
                soot += (27 - da) / 14.0
            ramp = RUST
            if soot > 0.95:
                ramp = LEATHER
                s = max(1, s - (1 if soot > 1.5 else 0))
            elif r < 0.2:
                ramp = LEATHER
                s = min(5, s + 1)
            elif r > 0.93:
                s = min(5, s + 1)
            elif r > 0.74:
                s = max(1, s - 1)
            if r > 0.985 and v > 8:
                ramp, s = LEATHER, 1            # a brick gone
            if mortar:
                b.px(x, y, LEATHER, 1 if s <= 2 else 2)
            else:
                b.px(x, y, ramp, s)
    # iron bands round the wall
    for (v0, v1) in ((3, 5), (25, 28)):
        for y in range(GY - 40, GY + 1):
            for x in range(CX - DR, CX + DR + 1):
                if not in_kiln(x, y) or gone(x, y, c, hole):
                    continue
                v = GY - y - sag(x)
                if v0 <= v < v1 + 1:
                    nx = (x - CX) / DR
                    top = v >= v1
                    b.px(x, y, DARK, (4 if nx < 0.2 else 3) if top else (3 if nx < 0.5 else 2))
                    a = int(lon(x, y) * DR + 400)
                    if top and a % 8 == 0:
                        b.px(x, y, STEEL, 5 if nx < 0.3 else 4)
    # straps over the dome, down to the upper band
    for l0 in (-1.05, -0.5, 0.5, 1.05):
        for y in range(GY - DRUM - CAP, GY - DRUM):
            w = half_width(y)
            x = CX + math.sin(l0) * w
            if w < 6:
                continue
            for dx in (0, 1):
                if in_kiln(int(round(x)) + dx, y) and not gone(int(round(x)) + dx, y, c, hole):
                    b.px(int(round(x)) + dx, y, DARK, 3 if (dx == 0 and l0 < 0.6) else 2)
            if (GY - y) % 7 == 0 and in_kiln(int(round(x)), y) and not gone(int(round(x)), y, c, hole):
                b.px(int(round(x)), y, STEEL, 4)
    # the split brick of the last phase: fire shows through
    if cracked:
        for ci, pts in enumerate(CRACKS):
            hot = (fire + ci) % 3
            for i in range(len(pts) - 1):
                (x0, y0), (x1, y1) = pts[i], pts[i + 1]
                n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
                for t in range(n + 1):
                    x = int(round(CX + x0 + (x1 - x0) * t / n))
                    y = int(round(GY + y0 + (y1 - y0) * t / n))
                    if not in_kiln(x, y) or in_arch(x, y, 5) or gone(x, y, c, hole):
                        continue
                    for (ox, oy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        g = b.get(x + ox, y + oy)
                        if g and g[0] in (RUST, LEATHER):
                            b.px(x + ox, y + oy, RED, 2 if hot else 3)
                    if cracked == 2:
                        b.px(x, y, LINEN, 4)
                    else:
                        b.px(x, y, EMBER if hot != 1 else BRASS, 4)
    # the stones of the arch
    if not arch:
        return
    for y in range(GY - 40, GY):
        for x in range(CX - 22, CX + 23):
            if in_arch(x, y, 5) and not in_arch(x, y) and not (c > 0 and GY - y > cut_line(x, c) + 3):
                ang = math.atan2(GY - 17 - y, x - CX) if y < GY - 17 else (0.0 if x > CX else math.pi)
                k = int((ang + 0.001) / (math.pi / 9)) if y < GY - 17 else 20 + (GY - y) // 6
                joint = (y >= GY - 17 and (GY - y) % 6 == 0) or (y < GY - 17 and abs(((ang + 0.001) / (math.pi / 9)) % 1.0) < 0.14)
                s = 3 + (1 if x < CX - 4 else 0) - (1 if x > CX + 9 else 0)
                if k % 2:
                    s -= 1
                if abs(x - CX) <= 2 and y < GY - 30:
                    s = 4                       # the keystone
                b.px(x, y, STONE, 1 if joint else max(2, s))


def grate_fire(b, gx, glow, f):
    """The inside of a stove's grate and its bars: that head's own fire."""
    for y in range(GY - 14, GY - 2):
        for x in range(gx - 6, gx + 7):
            dx = abs(x - gx)
            if not (y >= GY - 9 or dx * dx + (GY - 9 - y) ** 2 <= 36):
                continue
            if glow <= 0:
                b.px(x, y, INK, 1 if (x + y) % 5 else 2)
            else:
                heat = 0.25 + 0.2 * glow - (GY - 3 - y) * 0.045 + 0.12 * math.sin(x * 1.9 + f * 2.1)
                fire_px(b, x, y, heat)
    for x in (gx - 4, gx, gx + 4):
        b.vline(x, GY - 13, GY - 3, DARK, 2)


def stove(b, side, glow=2, f=0):
    """A brick stove against the kiln's flank, with its own small grate."""
    xc = CX + side * STOVE_X
    x0, x1 = xc - 20, xc + 20
    top, face = GY - 28, GY - 23
    # the top we look down on
    for y in range(top, face):
        for x in range(x0 + (face - y) // 2, x1 - (face - y) // 2 + 1):
            b.px(x, y, RUST if (x + y) % 9 else LEATHER, 4 if y > top else 5)
    b.hline(x0 + 2, x1 - 2, top, DARK, 3)
    b.hline(x0, x1, face, DARK, 4)
    b.hline(x0, x1, face + 1, DARK, 2)
    # the front
    for y in range(face + 2, GY):
        for x in range(x0, x1 + 1):
            v = GY - 1 - y
            j = v // 5
            a = x + (4 if j % 2 else 0) + side * 3
            mortar = v % 5 == 4 or a % 9 == 0
            r = hsh(a // 9, j, 11 + side)
            s = 3
            if x - x0 < 4:
                s = 4
            if x1 - x < 5:
                s = 2
            if r > 0.82:
                s -= 1
            ramp = LEATHER if r < 0.2 else RUST
            b.px(x, y, LEATHER if mortar else ramp, (1 if s <= 2 else 2) if mortar else max(1, s))
    for x in (x0, x1):
        b.vline(x, face + 2, GY - 1, DARK, 3 if x == x0 else 2)
    b.hline(x0, x1, GY - 1, DARK, 2)
    # the collar the neck stands in
    b.ellipse(xc, top + 2, 8, 2.6, DARK, 2)
    b.ellipse(xc, top + 1, 7, 2, DARK, 3)
    b.hline(xc - 5, xc + 1, top, STEEL, 4)
    # the grate: a low arch with three bars
    gx = xc
    for y in range(GY - 14, GY - 2):
        for x in range(gx - 7, gx + 8):
            dx = abs(x - gx)
            inside = dx <= 6 and (y >= GY - 9 or dx * dx + (GY - 9 - y) ** 2 <= 36)
            ring = dx <= 7 and (y >= GY - 9 or dx * dx + (GY - 9 - y) ** 2 <= 52)
            if ring and not inside:
                b.px(x, y, DARK, 3 if x < gx else 2)
    grate_fire(b, gx, glow, f)
    b.hline(gx - 8, gx + 8, GY - 2, STONE, 2)
    # an iron sleeve where it joins the kiln
    jx = xc - side * 21
    b.rect(min(jx, jx - side * 3), GY - 19, max(jx, jx - side * 3), GY - 9, DARK, 3)
    b.vline(jx, GY - 19, GY - 9, STEEL, 3)
    for y in (GY - 17, GY - 11):
        b.px(jx - side * 2, y, STEEL, 5)


def bellows(b, side, lift):
    """A bellows on the kiln's shoulder: hinged at the crown, opening
    outward like a wing. lift 0 (flat) .. 1 (full of air)."""
    hx, hy = CX + side * 17, GY - 59
    ex, ey = CX + side * 55, GY - 45
    base = math.atan2(ey - hy, (ex - hx) * side)          # the lower board's slope
    L = math.hypot(ex - hx, ey - hy)
    ang = base - math.radians(9 + 36 * lift)
    tx, ty = hx + side * math.cos(ang) * L, hy + math.sin(ang) * L
    # leather: a fan of pleats, light and dark turn about
    folds = 3 + int(round(3 * lift))
    span = base - ang
    x0, x1 = int(min(hx, ex, tx)) - 1, int(max(hx, ex, tx)) + 1
    y0, y1 = int(min(hy, ey, ty)) - 1, int(max(hy, ey, ty)) + 1
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            dx, dy = (x - hx) * side, y - hy
            d = math.hypot(dx, dy)
            if d < 2 or d > L:
                continue
            a = base - math.atan2(dy, dx)
            if a < 0 or a > span:
                continue
            t = a / max(0.01, span) * folds
            k = int(t)
            fr = t - k
            s = 4 if fr < 0.45 else (3 if fr < 0.75 else 2)
            if d > L - 2:
                s = 1 if fr > 0.75 or fr < 0.12 else s          # the scalloped far edge
            if fr < 0.12 and d > 9:
                s = 1
            b.px(x, y, BURLAP, s)
    # the boards
    thick(b, hx, hy, ex, ey, WOOD, 2, 2)
    thick(b, hx, hy - 1, tx, ty, WOOD, 4, 2)
    b.line(hx, hy, tx, ty, WOOD, 3)
    for (px, py) in ((ex, ey), (tx, ty)):
        b.rect(int(px) - 1, int(py) - 1, int(px) + 1, int(py) + 1, DARK, 3)
        b.px(int(px) - 1, int(py) - 1, STEEL, 5)
    # a handle on the upper board
    b.line(tx, ty, tx + side * 4, ty - 1, DARK, 3)
    b.px(tx + side * 5, ty - 1, STEEL, 4)


def windbox(b):
    """The iron box at the crown where both bellows blow in."""
    b.rect(CX - 19, GY - 65, CX + 19, GY - 57, DARK, 3)
    b.hline(CX - 19, CX + 19, GY - 65, DARK, 4)
    b.hline(CX - 19, CX + 19, GY - 57, DARK, 2)
    b.vline(CX - 19, GY - 65, GY - 57, STEEL, 3)
    for x in range(CX - 16, CX + 18, 6):
        b.px(x, GY - 63, STEEL, 5)
        b.px(x, GY - 59, STEEL, 3)


def core(b, f, heat=1.0):
    """What is behind the door: the one fire, and the thing it burns round."""
    for y in range(GY - 32, GY):
        for x in range(CX - 14, CX + 15):
            if not in_arch(x, y):
                continue
            dx = (x - CX) / 14.0
            up = (GY - 1 - y) / 31.0
            lick = 0.18 * math.sin(x * 0.9 + f * 1.6 + up * 5) + 0.1 * math.sin(x * 2.3 - f * 2.2)
            h = (1.05 - up * 0.75 - dx * dx * 0.55 + lick) * heat
            if h < 0.08:
                b.px(x, y, INK, 1)
            else:
                fire_px(b, x, y, h)
    # the heart: a shard of rootglass, the wrong colour for a fire
    cy = GY - 14 + (1 if f % 4 == 2 else 0)
    r = 4 + (1 if f % 2 else 0)
    for y in range(cy - r - 3, cy + r + 4):
        for x in range(CX - r, CX + r + 1):
            d = abs(x - CX) / r + abs(y - cy) / (r + 3.0)
            if d <= 1.0:
                s = 3
                if x < CX and y < cy:
                    s = 5
                elif x < CX or y < cy:
                    s = 4
                if d > 0.82:
                    s = 2
                b.px(x, y, PORTAL, s)
    b.px(CX - 1, cy - 3, LINEN, 5)
    b.px(CX - 2, cy - 2, LINEN, 5)
    b.px(CX + 1, cy + 3, PORTAL, 5)


def door(b, drop=0.0, slats='glow', f=0, glow=2):
    """The iron door, hinged at the sill and hung on two chains. drop 0 is
    shut, 1 is flat on the ground in front."""
    top = GY - 31
    if drop <= 0.01:
        for y in range(top, GY):
            for x in range(CX - 14, CX + 15):
                if in_arch(x, y):
                    b.px(x, y, DARK, 3 if x < CX - 6 else 2)
        # five slots the fire shows through
        for k, x in enumerate((CX - 9, CX - 5, CX - 1, CX + 3, CX + 7)):
            for y in range(GY - 26, GY - 6):
                if not in_arch(x, y) or not in_arch(x + 1, y - 2):
                    continue
                for dx in (0, 1):
                    if slats == 'dark':
                        b.px(x + dx, y, INK, 1)
                    elif slats == 'white':
                        b.px(x + dx, y, LINEN if dx == 0 else BRASS, 4)
                    else:
                        heat = 0.3 + 0.17 * glow + 0.16 * math.sin(y * 0.8 + k * 2.1 + f * 1.9) - (GY - 6 - y) * 0.012
                        fire_px(b, x + dx, y, heat)
        # the bar across it, the hinges, the ring
        b.rect(CX - 13, GY - 18, CX + 13, GY - 16, DARK, 3)
        b.hline(CX - 13, CX + 13, GY - 18, DARK, 4)
        for x in range(CX - 11, CX + 13, 5):
            b.px(x, GY - 17, STEEL, 5)
        b.rect(CX - 12, GY - 4, CX - 8, GY - 2, DARK, 4)
        b.rect(CX + 8, GY - 4, CX + 12, GY - 2, DARK, 4)
        b.px(CX, GY - 11, STEEL, 4)
        b.px(CX, GY - 10, STEEL, 3)
        return
    # falling: the plate leans out and the fire shows over its top edge
    h = int(round(30 * (1 - drop)))
    y0 = GY - 1 - h
    if drop >= 0.99:
        # flat on the ground: a plate seen from above, the chains slack
        poly(b, [(CX - 15, GY + 1), (CX + 15, GY + 1), (CX + 19, GY + 10), (CX - 19, GY + 10)], DARK, 3)
        b.hline(CX - 15, CX + 15, GY + 1, DARK, 4)
        b.hline(CX - 19, CX + 19, GY + 10, DARK, 1)
        for x, x2 in ((CX - 10, CX - 12), (CX - 5, CX - 6), (CX, CX), (CX + 5, CX + 6), (CX + 10, CX + 12)):
            b.line(x, GY + 3, x2, GY + 8, INK, 1)
        b.hline(CX - 16, CX + 16, GY + 5, DARK, 4)
        for x in range(CX - 14, CX + 16, 7):
            b.px(x, GY + 5, STEEL, 5)
        for sx in (-1, 1):
            for y in range(GY - 27, GY + 1):
                if y % 2:
                    b.px(CX + sx * 12 + (1 if (y // 2) % 2 else 0), y, STEEL, 4 if sx < 0 else 3)
            b.line(CX + sx * 12, GY + 1, CX + sx * 16, GY + 9, STEEL, 3)
        return
    for y in range(y0, GY):
        wgt = (y - y0) / max(1.0, GY - 1 - y0)
        half = int(round(14 + (1 - wgt) * 4 * drop))
        for x in range(CX - half, CX + half + 1):
            b.px(x, y, DARK, 4 if y == y0 else (3 if x < CX - 6 else 2))
    for x in (CX - 9, CX - 5, CX - 1, CX + 3, CX + 7):
        b.vline(x, y0 + 2, GY - 4, INK, 1)
    b.hline(CX - 13, CX + 13, (y0 + GY) // 2, DARK, 4)
    for sx in (-1, 1):
        b.line(CX + sx * 13, GY - 29, CX + sx * (14 + int(4 * drop)), y0, STEEL, 3)


def spout(b, running=False):
    """The lip the slag runs over, into the channel in the floor."""
    b.rect(CX - 6, GY, CX + 6, GY + 2, STONE, 2)
    b.hline(CX - 6, CX + 6, GY, STONE, 3)
    b.rect(CX - 3, GY + 1, CX + 3, GY + 3, DARK, 1)
    if running:
        b.rect(CX - 2, GY + 1, CX + 2, GY + 3, EMBER, 4)
        b.vline(CX, GY + 1, GY + 3, BRASS, 4)


def body(lift_l=0.2, lift_r=0.2, drop=0.0, f=0, cracked=False, jolt=0, core_heat=1.0, spout_on=False):
    """The kiln with every fire of its own out: the grates, the slots in the
    door and the cracks are laid over it by the game (see the props)."""
    b = Buf(BW, BH)
    k = Buf(BW, BH)
    kiln(k, cracked, f)
    if drop > 0.01:
        core(k, f, core_heat)
    k.outline()
    wb = Buf(BW, BH)
    windbox(wb)
    wb.outline()
    b.blit(wb, dy=jolt)
    for side, lift in ((-1, lift_l), (1, lift_r)):
        w = Buf(BW, BH)
        bellows(w, side, lift)
        w.outline()
        b.blit(w, dy=jolt)
    b.blit(k)
    d = Buf(BW, BH)
    door(d, drop, 'dark', f, 0)
    if drop > 0.01:
        d.outline()
    b.blit(d)
    # the tenor's collar on the brow of the dome
    c = Buf(BW, BH)
    c.ellipse(CX, GY - 38, 9, 3, DARK, 2)
    c.ellipse(CX, GY - 39, 8, 2.4, DARK, 3)
    c.hline(CX - 6, CX, GY - 41, STEEL, 4)
    c.outline()
    b.blit(c)
    for side in (-1, 1):
        st = Buf(BW, BH)
        stove(st, side, 0, f)
        st.outline()
        b.blit(st)
    sp = Buf(BW, BH)
    spout(sp, spout_on or drop > 0.5)
    sp.outline()
    if drop < 0.99:
        b.blit(sp)
    return b


def rubble(b, cx, cy, rx, ry, seed, n=None):
    """Fallen brick: a heap of small blocks."""
    rnd = random.Random(seed)
    n = n or int(rx * ry * 0.5)
    for _ in range(n):
        a = rnd.random() * math.tau
        d = math.sqrt(rnd.random())
        x = int(cx + math.cos(a) * d * rx)
        y = int(cy + math.sin(a) * d * ry)
        w = rnd.choice((2, 3, 3, 4))
        ramp = RUST if rnd.random() < 0.6 else LEATHER
        s = rnd.choice((2, 3, 3, 4))
        b.rect(x, y, x + w, y + 1, ramp, s)
        b.hline(x, x + w, y, ramp, min(5, s + 1))
        b.px(x + w, y + 1, ramp, 1)


def ruin(c, hole=0.0, f=0, white=False, dust=0, masks=False, cold=False):
    """The kiln coming down: c 0 (whole) .. 1 (a broken ring of wall)."""
    b = Buf(BW, BH)
    if c < 0.45:
        # the bellows fly up, then hang
        for side in (-1, 1):
            w = Buf(BW, BH)
            bellows(w, side, 1.0 if c < 0.2 else 0.0)
            w.outline()
            b.blit(w, dy=int(c * 20))
        wb = Buf(BW, BH)
        windbox(wb)
        wb.outline()
        b.blit(wb, dy=int(c * 26), dx=int(c * 8))
    k = Buf(BW, BH)
    if c > 0.3:
        # the far side of the wall, seen over the broken rim, and what fell inside
        top = (DRUM + CAP) - c * (CAP + DRUM * 0.3)
        ry = 8 + 3 * c
        for y in range(int(GY - top - ry - 6), int(GY - top + ry)):
            for x in range(CX - DR + 2, CX + DR - 1):
                dx = (x - CX) / float(DR - 2)
                dy = (y - (GY - top)) / ry
                if dx * dx + dy * dy > 1.0:
                    continue
                v = GY - top - ry - 2 + (hsh(x // 4, 61) - 0.5) * 5
                if dy < -0.55 and y > v:
                    k.px(x, y, LEATHER, 2 if (x // 4 + y // 3) % 2 else 1)
                else:
                    k.px(x, y, INK, 1)
        rubble(k, CX + 2, GY - top + 1, DR - 14, ry - 3, 5 + int(c * 10))
        if not cold:
            for i in range(9):
                x = CX - 30 + int(hsh(i, 91) * 60)
                y = int(GY - top + (hsh(i, 92) - 0.5) * ry)
                k.px(x, y, EMBER if (i + f) % 2 else RED, 4 if (i + f) % 3 else 3)
        else:
            # what it burned round, gone dull
            k.px(CX - 9, GY - top + 2, PORTAL, 2)
            k.px(CX - 8, GY - top + 2, PORTAL, 3)
            k.px(CX - 9, GY - top + 3, PORTAL, 1)
    kiln(k, 2 if white else (c < 0.6 and not cold), f if not cold else -1, c=c, hole=hole)
    k.outline()
    b.blit(k)
    d = Buf(BW, BH)
    if c < 0.5:
        door(d, 0.0, 'white' if white else 'dark', f, 0)
    else:
        door(d, 1.0, 'dark', f, 0)
        d.outline()
        # the arch is choked with brick
        rubble(d, CX, GY - 9, 11, 8, 23)
    b.blit(d)
    for side in (-1, 1):
        st = Buf(BW, BH)
        stove(st, side, 0, f)
        if c > 0.5:
            # the top has caved where the neck stood
            xc = CX + side * STOVE_X
            for y in range(GY - 29, GY - 21):
                for x in range(xc - 9, xc + 10):
                    if abs(x - xc) + (y - (GY - 29)) * 1.4 < 9 + hsh(x, y, 3) * 3:
                        st.px(x, y, INK if y > GY - 27 else LEATHER, 1)
        st.outline()
        b.blit(st)
    if c > 0.2:
        # brick at its foot
        fr = Buf(BW, BH)
        rubble(fr, CX - 34, GY - 1, 16 * min(1.0, c * 1.4), 3, 41, n=int(26 * c))
        rubble(fr, CX + 36, GY, 18 * min(1.0, c * 1.4), 3, 43, n=int(30 * c))
        if c > 0.7:
            rubble(fr, CX + 2, GY + 5, 26, 3, 47, n=18)
        fr.outline()
        b.blit(fr)
    if c > 0.6:
        # boards of the bellows, where they fell
        w = Buf(BW, BH)
        thick(w, CX - 62, GY - 30, CX - 44, GY - 20, WOOD, 3, 2)
        thick(w, CX + 46, GY - 24, CX + 66, GY - 31, WOOD, 2, 2)
        for x in range(CX + 49, CX + 63, 3):
            w.px(x, GY - 24 - (x - CX - 46) // 3, BURLAP, 3)
            w.px(x, GY - 23 - (x - CX - 46) // 3, BURLAP, 2)
        w.outline()
        b.blit(w)
    if masks:
        m = Buf(BW, BH)
        bass_mask(m, CX - STOVE_X + 3, GY - 38, 0.0, 0, 0, True)
        m.outline()
        b.blit(m)
        m = Buf(BW, BH)
        treble_mask(m, CX + STOVE_X - 4, GY - 34, 0.0, 0, 0, True)
        m.outline()
        b.blit(m)
        m = Buf(BW, BH)
        tenor_mask(m, CX + 24, GY - 17, 0.0, 0, 0, True)
        m.outline()
        b.blit(m)
    if dust:
        for i in range(7):
            x = CX - 54 + i * 18 + int(hsh(i, dust) * 8)
            y = GY - 34 - int(hsh(i, dust + 1) * 22) - dust * 3
            r = 3 + hsh(i, 7) * 3 - dust * 0.5
            if r > 1:
                b.ellipse(x, y, r, r * 0.8, STONE, 3 if i % 2 else 2)
                b.px(x - 1, y - 1, STONE, 4)
    return b


KILN_ANIMS = [('idle', 4, 3, True), ('sleep', 1, 1, True), ('inhale', 4, 4, False), ('exhale', 3, 9, False),
              ('open', 3, 9, False), ('core', 4, 9, True), ('shut', 3, 8, False), ('hit', 1, 8, False),
              ('stun', 2, 4, True), ('pour', 2, 6, True), ('death', 6, 4.5, False)]
_kiln_cache = {}


def kiln_frame(anim, i):
    key = (anim, i)
    if key in _kiln_cache:
        return _kiln_cache[key]
    if anim == 'idle':
        l = (0.12, 0.26, 0.4, 0.26)[i]
        b = body(l, l)
    elif anim == 'sleep':
        b = body(0.0, 0.0)
    elif anim == 'inhale':
        l = (0.5, 0.75, 0.95, 1.0)[i]
        b = body(l, l)
    elif anim == 'exhale':
        b = body((0.0, 0.0, 0.1)[i], (0.0, 0.0, 0.1)[i], jolt=(2, 1, 0)[i])
    elif anim == 'open':
        b = body(0.1, 0.1, drop=(0.3, 0.65, 1.0)[i], f=i)
    elif anim == 'core':
        b = body(0.05, 0.05, drop=1.0, f=i)
    elif anim == 'shut':
        b = body(0.1, 0.1, drop=(0.65, 0.3, 0.0)[i], f=i)
    elif anim == 'hit':
        b = body(0.3, 0.2, jolt=1).shifted(1, 0)
    elif anim == 'stun':
        b = body(0.0, (0.0, 0.08)[i], jolt=1)
    elif anim == 'pour':
        b = body(0.3, 0.3, spout_on=True, f=i)
    else:
        b = [ruin(0.0, 0, 0, white=True), ruin(0.12, 9, 1, white=True), ruin(0.3, 17, 2, dust=1),
             ruin(0.58, 0, 3, dust=2), ruin(0.85, 0, 4, dust=3, masks=True), ruin(1.0, 0, 0, masks=True, cold=True)][i]
    _kiln_cache[key] = b
    return b


def crop_origin(buf, ox, oy):
    """Trim a buffer to what is drawn in it; returns it with the origin moved to match."""
    f = buf.ramp != EMPTY
    ys, xs = f.any(1).nonzero()[0], f.any(0).nonzero()[0]
    x0, x1, y0, y1 = xs[0], xs[-1] + 1, ys[0], ys[-1] + 1
    x0, x1, y0, y1 = int(x0), int(x1), int(y0), int(y1)
    return crop(buf, x0, y0, x1, y1), (ox - x0, oy - y0)


def lit_grates():
    """A stove's grate burning: laid over the dark one while its head is alight."""
    out = []
    for f in range(4):
        g = Buf(BW, BH)
        grate_fire(g, CX, 2, f)
        out.append(crop(g, CX - 7, GY - 14, CX + 8, GY - 2))
    return out, (7, 14)


def lit_slots():
    """The slots of the door with the tenor's fire behind them."""
    out = []
    for f in range(4):
        d = Buf(BW, BH)
        door(d, 0.0, 'glow', f, 2)
        out.append(crop(d, CX - 14, GY - 31, CX + 15, GY))
    return out, (14, 31)


def crack_frames():
    """The split brick of the last phase, to lay over the kiln."""
    plain = Buf(BW, BH)
    kiln(plain, False, 0)
    out = []
    for f in range(3):
        k = Buf(BW, BH)
        kiln(k, True, f)
        o = Buf(BW, BH)
        for y in range(BH):
            for x in range(BW):
                g = k.get(x, y)
                if g and g != plain.get(x, y):
                    o.px(x, y, g[0], g[1])
        out.append(o)
    x0, y0, x1, y1 = CX - 50, GY - 66, CX + 52, GY
    return [crop(o, x0, y0, x1, y1) for o in out], (CX - x0, GY - y0)


# --------------------------------------------------------------- the three heads

HW, HH = 56, 76
HOX, HOY = 28, 70           # the neck's root, in the collar


def hot(b, x, y, glow, k=0.0):
    """A pixel of a mouth or an eye: how bright the head is burning."""
    if glow <= 0:
        b.px(x, y, INK, 1)
    else:
        fire_px(b, x, y, 0.14 + 0.21 * glow + k)


def pipe(b, x0, y0, x1, y1, w):
    """A neck: a jointed iron flue from the collar up to the mask."""
    n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
    for i in range(n + 1):
        t = i / max(1, n)
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        ring = int(round(y)) % 4 == 0
        for k in range(w):
            u = k / max(1, w - 1)
            s = 4 if u < 0.25 else (3 if u < 0.65 else 2)
            if ring:
                s = max(1, s - 1)
            b.px(int(round(x)) - w // 2 + k, int(round(y)), DARK, s)
        if ring:
            b.px(int(round(x)) - w // 2, int(round(y)), STEEL, 4)


def eye_slit(b, x0, x1, y, slant, glow, shut=False):
    """A slot of an eye, lower at the inner end when it frowns."""
    n = abs(x1 - x0)
    for i in range(n + 1):
        x = x0 + (i if x1 >= x0 else -i)
        yy = y + int(round(slant * i / max(1, n)))
        hot(b, x, yy, glow, 0.25)
        if not shut:
            hot(b, x, yy + 1, glow, 0.0)


def bass_mask(b, cx, cy, jaw=0.0, glow=2, f=0, squint=False):
    """A squat iron hood with a bucket for a lower jaw: a ladle that tips."""
    j = int(round(6 * jaw))
    # the hood: a riveted dome, narrower than the jaw that hangs under it
    for y in range(cy - 15, cy + 4):
        half = 14
        if y < cy - 10:
            half = 14 - ((cy - 10 - y) * (cy - 10 - y) + 2) // 4
        for x in range(cx - half, cx + half + 1):
            u = (x - (cx - half)) / max(1.0, 2.0 * half)
            s = 3
            if u < 0.18 or (y <= cy - 13 and u < 0.6):
                s = 4
            if u > 0.7:
                s = 2
            if u > 0.92:
                s = 1
            b.px(x, y, DARK, s)
    b.hline(cx - 8, cx + 1, cy - 15, STEEL, 3)
    b.px(cx - 10, cy - 13, STEEL, 4)
    # a flue stub on the crown, soot-black
    b.rect(cx + 5, cy - 18, cx + 9, cy - 15, DARK, 2)
    b.hline(cx + 4, cx + 10, cy - 19, DARK, 3)
    b.px(cx + 4, cy - 19, STEEL, 4)
    # the brow: a heavy bar bolted across, overhanging the eyes
    b.rect(cx - 16, cy - 8, cx + 16, cy - 6, DARK, 3)
    b.hline(cx - 16, cx + 16, cy - 9, DARK, 4)
    b.hline(cx - 15, cx - 4, cy - 9, STEEL, 3)
    b.hline(cx - 15, cx + 16, cy - 5, INK, 2)
    for x in range(cx - 14, cx + 16, 7):
        b.px(x, cy - 7, STEEL, 5)
    # eyes: two slots under the brow, frowning
    eye_slit(b, cx - 11, cx - 5, cy - 4, 2, glow, squint)
    eye_slit(b, cx + 11, cx + 5, cy - 4, 2, glow, squint)
    # the nose: a blunt wedge
    b.vline(cx, cy - 4, cy + 1, DARK, 4)
    b.vline(cx + 1, cy - 3, cy + 1, DARK, 1)
    # the upper lip and its bars: the grille is the top row of teeth
    b.hline(cx - 14, cx + 14, cy + 3, DARK, 2)
    top, bot = cy + 4, cy + 6 + j
    for y in range(top, bot + 1):
        for x in range(cx - 12, cx + 13):
            hot(b, x, y, glow, 0.5 * (y - top) / max(1, bot - top) - 0.25 + 0.1 * math.sin(x * 1.7 + f * 2.2))
    for x in range(cx - 10, cx + 12, 4):
        b.vline(x, top, top + 2 + j // 3, DARK, 2)
    # the trunnions and the chains the jaw hangs from
    for sx in (-1, 1):
        tx = cx + sx * 16
        b.rect(tx - 1, cy - 2, tx + 1, cy + 1, STEEL, 3 if sx < 0 else 2)
        b.px(tx - 1, cy - 2, STEEL, 5 if sx < 0 else 3)
        for y in range(cy + 2, bot + 2):
            if y % 2 == 0:
                b.px(cx + sx * 17, y, STEEL, 4 if sx < 0 else 3)
    # the jaw: a bucket, wide at the rim, with a lip to pour over
    jy = bot + 1
    for y in range(jy, jy + 9):
        k = y - jy
        half = 18 - (k * k) // 9 - (1 if k > 5 else 0)
        for x in range(cx - half, cx + half + 1):
            u = (x - (cx - half)) / max(1.0, 2.0 * half)
            s = 3
            if u < 0.16:
                s = 4
            if u > 0.68:
                s = 2
            if u > 0.9 or k == 8:
                s = 1 if u > 0.4 else 2
            b.px(x, y, DARK, s)
    b.hline(cx - 18, cx + 18, jy, STEEL, 3)
    b.hline(cx - 18, cx - 5, jy, STEEL, 5)
    b.hline(cx - 17, cx + 17, jy + 1, DARK, 4)
    b.hline(cx - 16, cx + 16, jy + 4, DARK, 2)                    # a hoop round the bucket
    for x in (cx - 12, cx - 4, cx + 4, cx + 12):
        b.px(x, jy + 4, STEEL, 4)
    b.rect(cx - 3, jy + 8, cx + 3, jy + 9, DARK, 3)               # the pouring lip
    b.hline(cx - 3, cx + 3, jy + 9, DARK, 1)
    b.px(cx - 3, jy + 8, STEEL, 4)
    if glow > 0 and jaw > 0.25:
        # it is full: slag stands along the rim
        for x in range(cx - 15, cx + 16):
            b.px(x, jy - 1, LINEN if (x + f) % 3 else BRASS, 4)
        for x in range(cx - 13, cx + 14):
            b.px(x, jy, BRASS if (x + f) % 2 else EMBER, 4)
        if jaw > 0.8:
            b.vline(cx, jy + 8, jy + 10, BRASS, 4)
            b.px(cx, jy + 8, LINEN, 4)


def tenor_mask(b, cx, cy, jaw=0.0, glow=2, f=0, squint=False):
    """A long narrow face under a pointed cowl, with a tall wailing mouth."""
    j = int(round(6 * jaw))
    # the face: long, hollow-cheeked, narrowing to a chin that slides down when it sings
    for y in range(cy - 12, cy + 16 + j):
        half = 9
        if cy - 2 <= y <= cy + 4:
            half = 8                                    # the cheeks are drawn in
        if y > cy + 8 + j:
            half = 9 - (y - (cy + 8 + j)) * 6 // 7
        for x in range(cx - half, cx + half + 1):
            u = (x - (cx - half)) / max(1.0, 2.0 * half)
            s = 3
            if u < 0.2:
                s = 4
            if u > 0.66:
                s = 2
            if u > 0.9:
                s = 1
            b.px(x, y, DARK, s)
    for sx in (-1, 1):
        b.px(cx + sx * 7, cy + 7 + j, STEEL, 5 if sx < 0 else 3)
        b.px(cx + sx * 7, cy - 9, STEEL, 5 if sx < 0 else 3)
    # the cowl: a chimney's pointed cap with a wide brim
    ax, ay = cx + 1, cy - 32
    for y in range(ay, cy - 12):
        t = (y - ay) / float(cy - 12 - ay)
        half = 1.2 + t * 11.5
        for x in range(int(round(ax - half)), int(round(ax + half)) + 1):
            u = (x - (ax - half)) / max(1.0, 2 * half)
            s = 3
            if u < 0.3:
                s = 4
            if u > 0.6:
                s = 2
            if u > 0.86:
                s = 1
            b.px(x, y, DARK, s)
    b.line(ax - 1, ay + 3, cx - 6, cy - 14, STEEL, 4)            # the seam catches the light
    for k, y in enumerate((cy - 22, cy - 18)):                      # vents under the cap
        b.hline(cx + 2, cx + 5 + k, y, INK, 1)
    b.rect(cx - 15, cy - 13, cx + 15, cy - 12, DARK, 3)
    b.hline(cx - 15, cx + 15, cy - 13, DARK, 4)
    b.hline(cx - 14, cx - 3, cy - 13, STEEL, 4)
    b.hline(cx - 14, cx + 15, cy - 11, INK, 2)
    b.px(cx - 16, cy - 12, DARK, 3)
    b.px(cx + 16, cy - 12, DARK, 2)
    b.rect(ax - 1, ay - 3, ax + 1, ay - 1, STEEL, 3)               # the finial
    b.px(ax - 1, ay - 3, STEEL, 5)
    b.px(ax, ay - 4, STEEL, 4)
    # eyes: slanted and hollow, grieving
    for sx in (-1, 1):
        for k in range(4):
            x = cx + sx * (2 + k)
            y = cy - 8 + k
            hot(b, x, y, glow, 0.25)
            if not squint and k > 0:
                hot(b, x, y + 1, glow, 0.0)
            if not squint and k > 1:
                hot(b, x, y + 2, glow, -0.15)
    # the long nose
    b.vline(cx, cy - 7, cy, STEEL, 3)
    b.px(cx, cy - 7, STEEL, 4)
    b.px(cx + 1, cy, DARK, 1)
    # the mouth: a tall wail, narrow above and wide below, behind three bars
    top, bot = cy + 3, cy + 12 + j
    for y in range(top, bot + 1):
        t = (y - top) / float(max(1, bot - top))
        half = 1 if t < 0.12 else (2 if t < 0.3 else (3 if t < 0.9 else 2))
        for x in range(cx - half, cx + half + 1):
            hot(b, x, y, glow, 0.5 * t - 0.2 + 0.1 * math.sin(y * 1.3 + f * 2.2))
    for x in (cx - 2, cx, cx + 2):
        b.vline(x, top + (0 if x == cx else 2), top + 4 + j // 2, DARK, 2)
    if glow > 0 and jaw > 0.8:
        # the breath is already in its throat
        for k, x in enumerate((cx - 1, cx, cx + 1)):
            b.vline(x, bot + 1, bot + 2 + (f + k) % 2, LINEN if x == cx else BRASS, 4)


def treble_mask(b, cx, cy, jaw=0.0, glow=2, f=0, squint=False, steam=0):
    """A small round face crowned with whistle pipes."""
    j = int(round(2 * jaw))
    # the pipes first: the face stands in front of them
    heights = (9, 14, 18, 13, 8)
    for k, h in enumerate(heights):
        x = cx - 9 + k * 4 + (1 if k > 2 else 0)
        y0 = cy - 7 - h
        b.rect(x, y0, x + 2, cy - 6, KHAKI, 3)
        b.vline(x, y0, cy - 6, KHAKI, 5 if k < 3 else 4)
        b.vline(x + 2, y0, cy - 6, KHAKI, 2)
        b.hline(x, x + 2, y0, KHAKI, 4)
        b.px(x + 1, y0, INK, 1)                                   # the open top
        b.hline(x, x + 2, y0 + 4, INK, 1)                          # the whistle's lip
        b.px(x, y0 + 5, KHAKI, 2)
        if steam:
            ph = (f + k * 2) % 4
            if steam > 1 or k % 2 == f % 2:
                smoke(b, x + 1, y0, ph, n=2, rise=2.4, ramp=LINEN, drift=0.5)
    # the face
    for y in range(cy - 10, cy + 11):
        for x in range(cx - 11, cx + 12):
            dx, dy = (x - cx) / 11.0, (y - cy) / 10.5
            d = dx * dx + dy * dy
            if d > 1.0:
                continue
            lit = -dx * 0.7 - dy * 0.6
            s = 3
            if lit > 0.42:
                s = 4
            if lit < -0.3:
                s = 2
            if lit < -0.68:
                s = 1
            b.px(x, y, DARK, s)
    b.px(cx - 6, cy - 7, STEEL, 4)
    b.px(cx - 7, cy - 6, STEEL, 4)
    # the band that holds the pipes
    for x in range(cx - 10, cx + 11):
        if ((x - cx) / 11.0) ** 2 + (7 / 10.5) ** 2 <= 1.0:
            b.px(x, cy - 7, DARK, 4)
            b.px(x, cy - 6, INK, 2)
    for x in (cx - 6, cx, cx + 6):
        b.px(x, cy - 7, STEEL, 5)
    # eyes: round holes, wide
    for sx in (-1, 1):
        ex = cx + sx * 5
        for (ox, oy) in ((0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)):
            if squint and oy != 0:
                continue
            hot(b, ex + ox, cy - 2 + oy, glow, 0.3 if (ox, oy) == (0, 0) else 0.0)
    # the mouth: an O with a cross in it
    my = cy + 5
    r = 2 + j
    for y in range(my - r, my + r + 1):
        for x in range(cx - r - 1, cx + r + 2):
            if ((x - cx) / (r + 1.0)) ** 2 + ((y - my) / float(r + 0.4)) ** 2 <= 1.0:
                hot(b, x, y, glow, 0.3 - 0.1 * abs(x - cx) + 0.1 * math.sin(f * 2.2 + x))
    b.vline(cx, my - r, my + r, DARK, 2)
    if j < 2:
        b.hline(cx - r - 1, cx + r + 1, my, DARK, 2)
    # seam down the cheek
    b.vline(cx + 8, cy - 2, cy + 3, DARK, 1)


MASKS = {'bass': bass_mask, 'tenor': tenor_mask, 'treble': treble_mask}
NECK_W = {'bass': 11, 'tenor': 8, 'treble': 6}
MASK_UP = {'bass': 21, 'tenor': 24, 'treble': 17}      # the face's centre above the collar
MASK_LOW = {'bass': 21, 'tenor': 19, 'treble': 11}     # how far the face reaches below its centre


def head_buf(kind, lean=0, rise=0, jaw=0.0, glow=2, f=0, squint=False, steam=0, wisp=-1, sparks=0):
    """One frame of a head: neck, then mask. lean and rise move the face
    (pixels right, pixels up); wisp >= 0 is a thread of smoke from a dead mouth."""
    b = Buf(HW, HH)
    cx, cy = HOX + lean, HOY - MASK_UP[kind] - rise
    n = Buf(HW, HH)
    pipe(n, HOX, HOY, cx, cy + MASK_LOW[kind] - 6, NECK_W[kind])
    n.outline()
    b.blit(n)
    m = Buf(HW, HH)
    if kind == 'treble':
        treble_mask(m, cx, cy, jaw, glow, f, squint, steam)
    else:
        MASKS[kind](m, cx, cy, jaw, glow, f, squint)
    m.outline()
    b.blit(m)
    if wisp >= 0:
        mouth_y = cy + (8 if kind == 'bass' else 6)
        smoke(b, cx + (0 if kind != 'bass' else -6), mouth_y, wisp, n=2, rise=3.2, ramp=STONE, drift=0.9)
    if sparks:
        rnd = random.Random(sparks * 7 + f)
        for _ in range(7):
            a = rnd.random() * math.tau
            d = 12 + rnd.random() * 9
            b.px(cx + math.cos(a) * d, cy + 4 + math.sin(a) * d * 0.8, LINEN if rnd.random() < 0.5 else BRASS, 4)
    return b


HEAD_ANIMS = [('dark', 2, 2, True), ('idle', 4, 5, True), ('sing', 4, 7, False), ('loose', 3, 9, True),
              ('hit', 1, 8, False), ('out', 3, 7, False), ('relight', 3, 9, False)]


def head_frame(kind):
    def fn(anim, i):
        if anim == 'dark':
            return head_buf(kind, 0, -4, 0.0, 0, i, wisp=i * 2)
        if anim == 'idle':
            return head_buf(kind, (0, 0, 1, 0)[i] if kind == 'tenor' else 0, (0, 1, 1, 0)[i], 0.0, 2, i)
        if anim == 'sing':
            if kind == 'bass':        # rears back, the bucket fills and drops
                return head_buf(kind, 0, (1, 3, 4, 5)[i], (0.3, 0.6, 0.9, 1.0)[i], (2, 3, 3, 3)[i], i)
            if kind == 'tenor':       # the cowl tips back and the mouth grows long
                return head_buf(kind, (0, -1, -1, -1)[i], (2, 4, 5, 6)[i], (0.3, 0.6, 1.0, 1.0)[i], (2, 3, 3, 3)[i], i)
            return head_buf(kind, (-2, 2, -2, 2)[i], (1, 2, 3, 3)[i], (0.0, 0.5, 1.0, 1.0)[i], (2, 3, 3, 3)[i], i, steam=1 if i < 2 else 2)
        if anim == 'loose':
            if kind == 'bass':        # the bucket snaps up: the throw
                return head_buf(kind, 0, (0, 3, 4)[i], (0.2, 0.7, 1.0)[i], 3, i)
            if kind == 'tenor':
                return head_buf(kind, 0, (5, 4, 5)[i], 1.0, 3, i)
            return head_buf(kind, (-1, 1, 0)[i], 3, 1.0, 3, i, steam=2)
        if anim == 'hit':
            return head_buf(kind, 2, 2, 0.0, 1, 0, squint=True)
        if anim == 'out':
            return head_buf(kind, (1, 0, 0)[i], (0, -2, -4)[i], 0.0, (1, 1, 0)[i], i, squint=i > 0, wisp=i)
        if anim == 'relight':
            return head_buf(kind, 0, (-2, 2, 1)[i], (0.6, 0.3, 0.0)[i], (3, 3, 2)[i], i, sparks=i + 1 if i < 2 else 0)
        return head_buf(kind)
    return fn


# --------------------------------------------------------------- what it throws

def slag_glob(f):
    """A gobbet of slag in the air: white inside a crust that is already cooling."""
    b = Buf(14, 14)
    rnd = random.Random(40 + f)
    cx, cy = 6.5, 6.5
    for y in range(14):
        for x in range(14):
            d = math.hypot(x - cx, (y - cy) * 1.05) + (hsh(x, y, f) - 0.5) * 1.2
            if d > 5.2:
                continue
            if d < 2.2:
                b.px(x, y, LINEN, 4)
            elif d < 3.4:
                b.px(x, y, BRASS, 4)
            elif d < 4.4:
                b.px(x, y, EMBER, 4 if (x + y + f) % 3 else 3)
            else:
                b.px(x, y, RED, 3 if (x * 3 + y + f) % 4 else 2)
    # crust riding on it, turning as it flies
    for k in range(3):
        a = f * 1.6 + k * 2.1
        x, y = cx + math.cos(a) * 3.2, cy + math.sin(a) * 3.2
        b.px(x, y, RED, 1)
        b.px(x + 1, y, RED, 2)
    b.outline(ramp_override=RED)
    return b


def flame_shape(b, cx, base, h, w, f, seed=0):
    """A tongue of flame standing on `base`."""
    for y in range(int(base - h), int(base) + 1):
        t = (base - y) / float(h)                   # 0 at the foot, 1 at the tip
        sway = math.sin(t * 3.0 + f * 1.7 + seed) * (1.5 * t)
        half = w * (1 - t) ** 0.7 * (0.85 + 0.15 * math.sin(f * 2.4 + seed + t * 5))
        for x in range(int(round(cx + sway - half)), int(round(cx + sway + half)) + 1):
            u = abs(x - (cx + sway)) / max(0.6, half)
            heat = 1.0 - t * 0.75 - u * 0.55
            if heat > 0.62:
                b.px(x, y, LINEN, 4)
            elif heat > 0.42:
                b.px(x, y, BRASS, 4)
            elif heat > 0.2:
                b.px(x, y, EMBER, 4)
            else:
                b.px(x, y, EMBER if (x + y) % 2 else RED, 3)


def slag_fire(f):
    """Slag where it landed, burning: the thing a marked circle leaves."""
    b = Buf(34, 30)
    cx, base = 17, 22
    # the puddle
    for y in range(base - 6, base + 6):
        for x in range(2, 32):
            d = math.hypot((x - cx) / 14.0, (y - base) / 5.2) + (hsh(x // 2, y, 9) - 0.5) * 0.18
            if d > 1.0:
                continue
            if d > 0.8:
                b.px(x, y, RED, 2 if (x + y) % 3 else 1)
            elif d > 0.5:
                b.px(x, y, EMBER, 3 if (x + y + f) % 4 else 4)
            else:
                b.px(x, y, BRASS if (x + f) % 5 else LINEN, 4)
    b.outline(ramp_override=RED)
    fl = Buf(34, 30)
    flame_shape(fl, cx - 7, base - 1, 11 + (f % 2) * 2, 3.2, f, 1)
    flame_shape(fl, cx + 6, base, 13 - (f % 2) * 2, 3.4, f, 4)
    flame_shape(fl, cx, base + 1, 17 + (f % 3), 4.2, f, 2)
    b.blit(fl)
    return b


def breath_flame(f):
    """One tongue of the tenor's breath: a row of them is the lane."""
    b = Buf(22, 28)
    flame_shape(b, 6, 24, 14 + (f % 2) * 3, 3.6, f, 3)
    flame_shape(b, 15, 25, 12 + ((f + 1) % 2) * 3, 3.4, f, 6)
    flame_shape(b, 11, 26, 20 + (f % 3) * 2, 4.6, f, 0)
    return b


def lick(f):
    """A small flame: a ring of them is one stroke of the bellows."""
    b = Buf(12, 18)
    flame_shape(b, 5.5, 15, 9 + (f % 2) * 3 + (f == 3), 3.0, f, 5)
    return b


def puff(f, ramp=STONE):
    b = Buf(18, 18)
    r = 2.4 + f * 0.9
    for k, (ox, oy) in enumerate(((0, 0), (-3, 2), (3, 1), (1, -3))):
        rr = r * (1.0 - 0.18 * k) - (f * 0.5 if k else 0)
        if rr < 1:
            continue
        b.ellipse(9 + ox * (1 + f * 0.25), 9 + oy * (1 + f * 0.2) - f, rr, rr * 0.85, ramp, 3 if k % 2 == 0 else 2)
    b.px(7, 6 - f, ramp, 4)
    b.px(8, 6 - f, ramp, 4)
    if f < 3:
        b.outline()
    return b


def scorch(seed, w=30, h=16):
    """A burn on the floor (flat, half see-through)."""
    img = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    px = img.load()
    rnd = random.Random(seed)
    for y in range(h):
        for x in range(w):
            d = math.hypot((x - w / 2 + 0.5) / (w / 2 - 1.0), (y - h / 2 + 0.5) / (h / 2 - 1.0)) + (rnd.random() - 0.5) * 0.28
            if d < 0.55:
                px[x, y] = (30, 24, 34, 165)
            elif d < 0.95 and (x + y) % 2 == 0:
                px[x, y] = (40, 32, 42, 110)
    return img


def splat(hot):
    """Slag gone cold where it burned (flat): hot is the moment it stops burning."""
    b = Buf(32, 16)
    for y in range(16):
        for x in range(32):
            d = math.hypot((x - 15.5) / 14.0, (y - 7.5) / 6.0) + (hsh(x // 2, y, 12) - 0.5) * 0.22
            if d > 1.0:
                continue
            if hot:
                b.px(x, y, RED, 2 if d > 0.6 else 3)
                if d < 0.45 and (x + y) % 3 == 0:
                    b.px(x, y, EMBER, 3)
            else:
                b.px(x, y, STONE, 1 if d > 0.75 else (2 if hsh(x // 3, y // 2, 4) > 0.35 else 1))
                if d < 0.55 and hsh(x, y, 8) > 0.86:
                    b.px(x, y, STONE, 3)
    b.outline()
    return b


# --------------------------------------------------------------- the smelt

def brick_px(x, y, seed, soot=0.0):
    """Wall brick by position: (ramp, shade)."""
    j = y // 5
    a = x + (4 if j % 2 else 0)
    if y % 5 == 4 or a % 9 == 0:
        return (LEATHER, 1)
    r = hsh(a // 9, j, seed)
    st = soot + hsh(a // 9, j, seed + 1) * 0.35
    s = 3
    if r > 0.8:
        s = 2
    if r < 0.12:
        s = 4
    if st > 0.75:
        return (LEATHER, 2 if s >= 3 else 1)
    if r < 0.24:
        return (LEATHER, s)
    return (RUST, s)


WALL_W, WALL_H = 64, 58


def wall(kind):
    """The back wall of the smelt, in lengths of 64. 0 plain, 1 an arched
    hearth banked down, 2 a pipe run with a valve, 3 a rack of tools."""
    b = Buf(WALL_W, WALL_H)
    top, foot = 6, WALL_H - 7
    for y in range(top, foot):
        for x in range(WALL_W):
            soot = max(0.0, 0.9 - (y - top) / 14.0) + (0.5 if kind == 1 and abs(x - 34) < 18 and y < 24 else 0)
            ramp, s = brick_px(x, y, 20 + kind, soot)
            # the wall stands in its own shade at the foot
            if y > foot - 5 and s > 1:
                s -= 1
            b.px(x, y, ramp, s)
    # coping stones
    for x in range(WALL_W):
        j = (x + 5) // 16
        edge = (x + 5) % 16 == 0
        b.px(x, top - 4, STONE, 1 if edge else 4)
        b.px(x, top - 3, STONE, 1 if edge else 3)
        b.px(x, top - 2, STONE, 1 if edge else 3)
        b.px(x, top - 1, STONE, 2)
        b.px(x, top, INK, 2)
    # the footing
    for y in range(foot, WALL_H - 1):
        for x in range(WALL_W):
            edge = (x + 11) % 21 == 0
            b.px(x, y, STONE, 1 if edge else (3 if y == foot else 2))
    b.hline(0, WALL_W - 1, WALL_H - 2, STONE, 1)
    # a pilaster with an iron strap at one end, so lengths join
    for y in range(top - 5, WALL_H - 1):
        for x in range(0, 7):
            ramp, s = brick_px(x * 2 + 100, y, 31)
            b.px(x, y, ramp, min(5, s + 1) if x < 2 else s)
        b.px(7, y, INK, 2)
    b.hline(0, 6, top - 6, STONE, 4)
    b.hline(0, 6, top - 5, STONE, 3)
    for y in (top + 8, foot - 9):
        b.rect(0, y, 7, y + 1, DARK, 3)
        b.hline(0, 7, y, DARK, 4)
        b.px(2, y + 1, STEEL, 5)
        b.px(5, y + 1, STEEL, 4)
    if kind == 1:
        # an arched hearth, banked down behind bars
        ax, ay = 34, foot - 1
        for y in range(top + 8, foot):
            for x in range(ax - 15, ax + 16):
                dx = abs(x - ax)
                inside = dx <= 11 and (y >= ay - 14 or dx * dx + (ay - 14 - y) ** 2 <= 121)
                ring = dx <= 14 and (y >= ay - 14 or dx * dx + (ay - 14 - y) ** 2 <= 196)
                if inside:
                    depth = (ay - y)
                    if depth < 3:
                        b.px(x, y, RED, 2 if (x + y) % 2 else 3)
                    elif depth < 5 and (x * 7 + y) % 5 == 0:
                        b.px(x, y, EMBER, 3)
                    else:
                        b.px(x, y, INK, 1 if (x + y) % 7 else 2)
                elif ring:
                    b.px(x, y, STONE, 3 if x < ax - 3 else 2)
                    if (x + y * 2) % 7 == 0:
                        b.px(x, y, STONE, 1)
        for x in range(ax - 9, ax + 10, 4):
            b.vline(x, ay - 22, ay, DARK, 2)
            b.px(x, ay - 22, DARK, 3)
        b.hline(ax - 11, ax + 11, ay - 12, DARK, 3)
    elif kind == 2:
        # a pipe along the wall, strapped, with a valve wheel
        y0 = top + 13
        for x in range(8, WALL_W):
            b.px(x, y0 - 1, DARK, 4)
            b.px(x, y0, DARK, 3)
            b.px(x, y0 + 1, DARK, 3)
            b.px(x, y0 + 2, DARK, 2)
            b.px(x, y0 + 3, INK, 2)
        for x in (18, 50):
            b.rect(x, y0 - 2, x + 2, y0 + 3, DARK, 2)
            b.vline(x, y0 - 2, y0 + 3, STEEL, 4)
        vx, vy = 36, y0 + 1
        for a in range(0, 360, 12):
            b.px(vx + math.cos(math.radians(a)) * 5, vy + math.sin(math.radians(a)) * 5, RED, 3 if 90 < a < 270 else 2)
        b.hline(vx - 4, vx + 4, vy, RED, 2)
        b.vline(vx, vy - 4, vy + 4, RED, 2)
        b.px(vx, vy, STEEL, 5)
        # a drip of rust under a joint
        for y in range(y0 + 4, y0 + 15):
            b.px(50, y, RUST, 2 if y % 3 else 1)
    elif kind == 3:
        # a bar with hooks: tongs, a rake, a ladle on a long handle
        y0 = top + 10
        b.hline(12, 58, y0, DARK, 4)
        b.hline(12, 58, y0 + 1, DARK, 2)
        for x in (12, 58):
            b.px(x, y0 - 1, STEEL, 5)
        # tongs
        b.line(20, y0 + 2, 18, y0 + 24, DARK, 3)
        b.line(22, y0 + 2, 24, y0 + 24, DARK, 3)
        b.px(21, y0 + 9, STEEL, 5)
        b.line(18, y0 + 24, 20, y0 + 28, DARK, 2)
        b.line(24, y0 + 24, 22, y0 + 28, DARK, 2)
        # rake
        b.vline(34, y0 + 2, y0 + 27, WOOD, 3)
        b.vline(35, y0 + 2, y0 + 27, WOOD, 2)
        b.hline(30, 39, y0 + 28, DARK, 3)
        for x in range(30, 40, 3):
            b.vline(x, y0 + 28, y0 + 31, DARK, 2)
        # ladle
        b.vline(48, y0 + 2, y0 + 22, DARK, 3)
        b.rect(45, y0 + 22, 52, y0 + 28, DARK, 3)
        b.hline(45, 52, y0 + 22, STEEL, 4)
        b.hline(46, 51, y0 + 28, DARK, 1)
        b.px(46, y0 + 24, STEEL, 4)
    return b


def pigs():
    """Pig iron, stacked crosswise: cover."""
    b = Buf(34, 26)
    # three courses: bars seen end-on, then side-on, then end-on
    def end_row(y, x0, n):
        for k in range(n):
            x = x0 + k * 6
            b.rect(x, y, x + 4, y + 4, DARK, 3)
            b.hline(x, x + 4, y, STEEL, 3)
            b.vline(x, y, y + 4, DARK, 4)
            b.hline(x + 1, x + 4, y + 4, DARK, 1)
            b.px(x + 1, y + 1, STEEL, 4)
    end_row(17, 2, 5)
    b.rect(3, 11, 30, 16, DARK, 3)
    b.hline(3, 30, 11, STEEL, 4)
    b.hline(3, 30, 12, STEEL, 3)
    b.hline(3, 30, 14, DARK, 2)
    b.hline(3, 30, 16, DARK, 1)
    for x in (3, 30):
        b.vline(x, 11, 16, DARK, 4 if x == 3 else 1)
    end_row(5, 5, 4)
    # rust on the old ones
    for (x, y) in ((9, 19), (22, 8), (27, 20), (15, 14), (6, 13)):
        b.px(x, y, RUST, 3)
        b.px(x + 1, y, RUST, 2)
    b.outline()
    return b


def ladle():
    """A casting ladle on its bogie, crusted and cold: cover."""
    b = Buf(32, 38)
    cx = 16
    # the bogie
    w = Buf(32, 38)
    w.rect(4, 29, 27, 31, DARK, 2)
    w.hline(4, 27, 29, DARK, 3)
    for x in (8, 23):
        for a in range(0, 360, 20):
            w.px(x + math.cos(math.radians(a)) * 3, 32 + math.sin(math.radians(a)) * 3, DARK, 2)
        w.ellipse(x, 32, 2, 2, DARK, 3)
        w.px(x, 32, STEEL, 4)
    w.outline()
    b.blit(w)
    # the bail it hangs in
    y = Buf(32, 38)
    for sx in (-1, 1):
        y.vline(cx + sx * 13, 6, 29, DARK, 3 if sx < 0 else 2)
        y.vline(cx + sx * 12, 6, 29, DARK, 4 if sx < 0 else 3)
    y.hline(cx - 12, cx + 12, 5, DARK, 4)
    y.hline(cx - 12, cx + 12, 6, DARK, 2)
    y.rect(cx - 2, 2, cx + 2, 4, DARK, 3)
    y.px(cx, 3, INK, 1)
    y.outline()
    b.blit(y)
    # the pot
    pt = Buf(32, 38)
    for yy in range(10, 29):
        t = (yy - 10) / 18.0
        half = 10 - t * 2.5
        for x in range(int(round(cx - half)), int(round(cx + half)) + 1):
            u = (x - (cx - half)) / (2 * half)
            s = 3
            if u < 0.2:
                s = 4
            if u > 0.62:
                s = 2
            if u > 0.86:
                s = 1
            pt.px(x, yy, DARK, s)
    pt.ellipse(cx, 10, 10, 2.6, DARK, 4)
    pt.ellipse(cx, 10, 8, 1.8, INK, 2)
    for x in range(cx - 7, cx + 7):
        if hsh(x, 3) > 0.45:
            pt.px(x, 10, RED, 1 if hsh(x, 5) > 0.5 else 2)
    pt.hline(cx - 9, cx + 8, 17, DARK, 2)
    for x in range(cx - 8, cx + 8, 4):
        pt.px(x, 17, STEEL, 4)
    for sx in (-1, 1):
        pt.rect(cx + sx * 11 - (1 if sx < 0 else 0), 15, cx + sx * 11 + (1 if sx > 0 else 0), 18, STEEL, 3 if sx < 0 else 2)
    # slag that ran down the side long ago
    for (x, y0, y1) in ((cx - 5, 11, 20), (cx + 3, 11, 16), (cx + 6, 12, 23)):
        pt.vline(x, y0, y1, LEATHER, 2)
        pt.px(x, y1, RUST, 2)
    pt.outline()
    b.blit(pt)
    return b


def heap(kind):
    """0 coal, 1 casting sand with a shovel stuck in it."""
    b = Buf(46, 30)
    rnd = random.Random(60 + kind)
    for y in range(6, 28):
        for x in range(1, 45):
            ridge = 26 - 17 * math.exp(-((x - 21) / 13.0) ** 2) - 6 * math.exp(-((x - 34) / 6.0) ** 2)
            if y < ridge or y > 27:
                continue
            lit = (21 - x) / 30.0 + (ridge + 6 - y) / 14.0
            s = 3 if lit > 0.3 else 2
            if lit > 0.75:
                s = 4
            if y > 25:
                s = 1
            if kind == 0:
                r = rnd.random()
                b.px(x, y, INK if r < 0.5 else DARK, min(5, s + (1 if r > 0.93 else 0)) if r >= 0.5 else max(1, s - 1))
                if r > 0.975:
                    b.px(x, y, STEEL, 4)
            else:
                b.px(x, y, BURLAP, s + (1 if rnd.random() > 0.94 else 0))
    if kind == 1:
        b.line(30, 3, 26, 17, WOOD, 3)
        b.line(31, 3, 27, 17, WOOD, 2)
        b.rect(29, 1, 32, 2, WOOD, 4)
        b.rect(23, 16, 28, 21, STEEL, 3)
        b.vline(23, 16, 21, STEEL, 4)
    b.outline()
    return b


def barrow():
    """A slag barrow: one iron wheel, two handles, a load of clinker."""
    b = Buf(34, 24)
    for y in range(6, 15):
        t = (y - 6) / 8.0
        for x in range(int(8 + t * 3), int(27 - t * 2) + 1):
            b.px(x, y, DARK, 3 if x < 14 else 2)
    b.hline(8, 27, 6, STEEL, 3)
    for x in range(10, 26):
        h = 2 + int(hsh(x // 2, 71) * 3)
        for y in range(6 - h, 6):
            b.px(x, y, LEATHER if hsh(x, y, 2) > 0.4 else DARK, 2 + int(hsh(x, y, 9) * 2))
    b.line(26, 9, 33, 5, WOOD, 3)
    b.line(26, 10, 33, 6, WOOD, 2)
    b.line(14, 15, 17, 20, DARK, 2)
    for a in range(0, 360, 18):
        b.px(9 + math.cos(math.radians(a)) * 4, 18 + math.sin(math.radians(a)) * 4, DARK, 3)
    b.ellipse(9, 18, 3, 3, DARK, 2)
    b.px(9, 18, STEEL, 5)
    b.vline(24, 15, 21, DARK, 2)
    b.outline()
    return b


# --------------------------------------------------------------- the floor

SAND = ((114, 101, 96), (124, 111, 104), (101, 89, 87), (86, 75, 77))        # base, light, dark, deep
IRONP = ((70, 66, 78), (92, 88, 100), (52, 48, 60), (124, 122, 132))    # plate, lit, shade, rivet
PAVE = ((132, 124, 116), (144, 136, 126), (120, 112, 106), (92, 84, 84))  # flagstone, light, dark, joint
KERB = ((168, 160, 146), (126, 116, 110), (78, 70, 74))


def sand_px(x, y, variant, rnd):
    r = rnd.random()
    c = SAND[0] if r < 0.88 else (SAND[1] if r < 0.94 else SAND[2])
    return c


def floor_tile(variant):
    """The foundry floor: black casting sand trodden hard. 0..2 plain,
    3 an iron plate, 4 brick paving (the ledge), 5 the kerb of the ledge."""
    img = Image.new('RGBA', (16, 16), (0, 0, 0, 255))
    px = img.load()
    rnd = random.Random(500 + variant)
    for y in range(16):
        for x in range(16):
            px[x, y] = sand_px(x, y, variant, rnd) + (255,)
    if variant in (0, 1, 2):
        # the drag of a rake: a faint broken line or two
        for y in ((3, 11), (7,), (5, 13))[variant]:
            for x in range(16):
                if rnd.random() < 0.5:
                    px[x, y] = SAND[2] + (255,)
        if variant == 1:
            for _ in range(4):
                x, y = rnd.randint(1, 13), rnd.randint(1, 14)
                px[x, y] = SAND[3] + (255,)
                px[x + 1, y] = SAND[2] + (255,)
        if variant == 2:
            for _ in range(3):
                x, y = rnd.randint(1, 14), rnd.randint(1, 14)
                px[x, y] = (132, 120, 110, 255)            # ash
    elif variant == 3:
        for y in range(16):
            for x in range(16):
                c = IRONP[0]
                if x == 0 or y == 0:
                    c = IRONP[1]
                if x == 15 or y == 15:
                    c = IRONP[2]
                elif (x + y) % 4 == 0 and 2 < x < 13 and 2 < y < 13 and (x - y) % 8 == 0:
                    c = IRONP[1]
                elif (x - y) % 4 == 0 and 2 < x < 13 and 2 < y < 13 and (x + y) % 8 == 2:
                    c = IRONP[2]
                px[x, y] = c + (255,)
        for (x, y) in ((2, 2), (13, 2), (2, 13), (13, 13)):
            px[x, y] = IRONP[3] + (255,)
            px[x, y + 1] = IRONP[2] + (255,)
    elif variant in (4, 5):
        # the ledge: flagstones, two tiles to a flag, worn and sooty
        for y in range(16):
            for x in range(16):
                r = rnd.random()
                c = PAVE[0] if r < 0.86 else (PAVE[1] if r < 0.93 else PAVE[2])
                if y == 15 or x == 0:
                    c = PAVE[3]
                elif y == 0 or x == 1:
                    c = PAVE[1]
                px[x, y] = c + (255,)
        for _ in range(3):
            x, y = rnd.randint(3, 13), rnd.randint(2, 12)
            px[x, y] = PAVE[2] + (255,)
            px[x + 1, y] = PAVE[2] + (255,)
        if variant == 5:
            for x in range(16):
                joint = x % 8 == 3
                px[x, 7] = PAVE[3] + (255,)
                px[x, 8] = KERB[0] + (255,)
                px[x, 9] = (KERB[1] if joint else KERB[0]) + (255,)
                px[x, 10] = (KERB[2] if joint else KERB[1]) + (255,)
                px[x, 11] = (KERB[2] if joint else KERB[1]) + (255,)
                px[x, 12] = (KERB[2] if joint else KERB[1]) + (255,)
                px[x, 13] = KERB[2] + (255,)
                px[x, 14] = (62, 54, 60, 255)
                px[x, 15] = SAND[3] + (255,)
    return img


def in_groove(x, y, mask, mould):
    """Is this pixel of a channel tile in the trough? mask: 1 north, 2 east, 4 south, 8 west."""
    if mould:
        return (4 <= x <= 11 and y <= 3) or (2 <= x <= 13 and 3 <= y <= 12)
    if 4 <= x <= 11 and 4 <= y <= 11:
        return True
    if mask & 1 and 4 <= x <= 11 and y < 4:
        return True
    if mask & 4 and 4 <= x <= 11 and y > 11:
        return True
    if mask & 8 and 4 <= y <= 11 and x < 4:
        return True
    if mask & 2 and 4 <= y <= 11 and x > 11:
        return True
    return False


def channel_tile(mask, state, f=0, mould=False, base=0):
    """A casting channel cut in the floor. state 0 cold, 1 about to run, 2 running (f 0..3).
    base is the floor it is cut in: 0 the yard's sand, 4 the ledge's paving, 5 the kerb."""
    img = floor_tile(base)
    px = img.load()
    rnd = random.Random(700 + mask * 7 + state + base)
    g = lambda x, y: in_groove(min(15, max(0, x)), min(15, max(0, y)), mask, mould)
    for y in range(16):
        for x in range(16):
            if g(x, y):
                # which way the slag runs here, and how far across the trough this pixel is
                horizontal = (4 <= y <= 11) and (x < 4 or x > 11) and not mould
                along = x if horizontal else y
                across = (y - 4) if horizontal else (x - 4)
                if mould and y >= 3:
                    across = min(x - 2, 13 - x, y - 3, 12 - y, 3)
                    along = y + x
                shade = not g(x - 1, y) or not g(x, y - 1)            # the wall of the trough that is in its own shadow
                far = not g(x + 1, y) or not g(x, y + 1)
                if state == 0:
                    c = (72, 62, 70)
                    r = rnd.random()
                    if shade:
                        c = (42, 34, 46)
                    elif far:
                        c = (62, 53, 62)
                    elif r < 0.3:
                        c = (92, 81, 84)              # cold slag, in lumps
                    elif r < 0.4:
                        c = (112, 96, 92)
                    elif r < 0.45:
                        c = (118, 72, 58)             # a rusty one
                elif state == 1:
                    c = (104, 44, 38)
                    r = rnd.random()
                    if shade:
                        c = (62, 28, 34)
                    elif r < 0.26:
                        c = (196, 78, 32)
                    elif r < 0.36:
                        c = (244, 150, 48)
                else:
                    d = (along - 4 * f) % 16
                    side = across in (0, 7) or (mould and across == 0)
                    c = (240, 138, 42)
                    if side:
                        c = (196, 70, 30)
                    elif across in (3, 4) and d in (0, 1, 2, 3):
                        c = (255, 244, 214)
                    elif across in (2, 5) and d in (8, 9, 10):
                        c = (255, 214, 110)
                    elif across in (1, 6) and d in (4, 5):
                        c = (224, 104, 34)
                    elif across in (2, 3, 4, 5):
                        c = (255, 198, 74)
                    if mould and not side:
                        c = (255, 214, 110) if (x * 2 + y + f) % 5 else (255, 244, 214)
                px[x, y] = c + (255,)
            else:
                # the iron lip of the trough: bright where it faces the light
                right = g(x + 1, y) or g(x, y + 1)
                left = g(x - 1, y) or g(x, y - 1)
                diag = g(x + 1, y + 1) or g(x - 1, y - 1)
                if right:
                    px[x, y] = ((172, 166, 162) if state < 2 else (236, 170, 110)) + (255,)
                elif left:
                    px[x, y] = ((84, 74, 80) if state < 2 else (140, 70, 50)) + (255,)
                elif diag:
                    px[x, y] = ((104, 96, 100) if state < 2 else (180, 110, 70)) + (255,)
    return img


CHAN_SHAPES = [('v', 5, False, 0), ('kv', 5, False, 5), ('end', 1, True, 0), ('ph', 10, False, 4), ('pcl', 6, False, 4), ('pcr', 12, False, 4), ('pt', 14, False, 4)]


def clinker(seed):
    """Bits of slag trodden into the floor (flat)."""
    b = Buf(20, 10)
    rnd = random.Random(seed)
    for _ in range(6):
        x, y = rnd.randint(1, 16), rnd.randint(1, 7)
        b.rect(x, y, x + rnd.randint(0, 2), y + rnd.randint(0, 1), DARK if rnd.random() < 0.6 else LEATHER, rnd.choice((2, 3)))
        b.px(x, y, STEEL if rnd.random() < 0.3 else DARK, 4)
    return b


def spout_run(f):
    """Slag coming over the lip under the door and down to the channel."""
    b = Buf(9, 14)
    for y in range(14):
        for x in range(2, 7):
            d = (y - 3 * f) % 6
            if x in (2, 6):
                b.px(x, y, EMBER, 3)
            elif x == 4 and d < 2:
                b.px(x, y, LINEN, 4)
            else:
                b.px(x, y, BRASS if d < 4 else EMBER, 4)
    b.outline(ramp_override=RED)
    return b


def build(pack):
    pack.ground = 'dark'
    pack.boss('furnace_choir', kiln_frame, KILN_ANIMS, BW, BH, (CX, GY), pal=PAL)
    for kind in ('bass', 'tenor', 'treble'):
        pack.boss('furnace_choir_' + kind, head_frame(kind), HEAD_ANIMS, HW, HH, (HOX, HOY), pal=PAL)

    rem, rorg = crop_origin(kiln_frame('death', 5), CX, GY)
    pack.prop('furnace_choir_remains', rem, rorg, pal=PAL)
    fr, org = lit_grates()
    pack.prop('furnace_choir_grate', fr, org, pal=PAL)
    fr, org = lit_slots()
    pack.prop('furnace_choir_slots', fr, org, pal=PAL)
    fr, org = crack_frames()
    pack.prop('furnace_choir_cracks', fr, org, pal=PAL)
    pack.prop('furnace_choir_run', [spout_run(f) for f in range(2)], (4, 0), pal=PAL)

    pack.prop('furnace_choir_slag', [slag_glob(f) for f in range(4)], (7, 7), pal=PAL)
    pack.prop('furnace_choir_slagfire', [slag_fire(f) for f in range(4)], (17, 22), pal=PAL)
    pack.prop('furnace_choir_flame', [breath_flame(f) for f in range(4)], (11, 24), pal=PAL)
    pack.prop('furnace_choir_lick', [lick(f) for f in range(4)], (5, 15), pal=PAL)
    pack.prop('furnace_choir_puff', [puff(f) for f in range(4)], (9, 9), pal=PAL)
    pack.prop('furnace_choir_steam', [puff(f, LINEN) for f in range(4)], (9, 9), pal=PAL)
    pack.prop('furnace_choir_scorch', scorch(3), (15, 8))
    pack.prop('furnace_choir_scorch_s', scorch(5, 20, 11), (10, 5))
    pack.prop('furnace_choir_splat', [splat(True), splat(False)], (16, 8), pal=PAL)

    for k in range(4):
        pack.prop('furnace_choir_wall_%d' % k, wall(k), (0, WALL_H - 1), pal=PAL)
    pack.prop('furnace_choir_pigs', pigs(), (17, 23), pal=PAL)
    pack.prop('furnace_choir_ladle', ladle(), (16, 34), pal=PAL)
    pack.prop('furnace_choir_coal', heap(0), (22, 27), pal=PAL)
    pack.prop('furnace_choir_sand', heap(1), (22, 27), pal=PAL)
    pack.prop('furnace_choir_barrow', barrow(), (17, 22), pal=PAL)
    pack.prop('furnace_choir_clinker_a', clinker(1), (10, 5), pal=PAL)
    pack.prop('furnace_choir_clinker_b', clinker(2), (10, 5), pal=PAL)

    for v in range(6):
        pack.tile('furnace_choir_floor_%d' % v, floor_tile(v))
    for name, mask, mould, base in CHAN_SHAPES:
        pack.tile('furnace_choir_ch_%s_c' % name, channel_tile(mask, 0, 0, mould, base))
        pack.tile('furnace_choir_ch_%s_w' % name, channel_tile(mask, 1, 0, mould, base))
        for f in range(4):
            pack.tile('furnace_choir_ch_%s_h%d' % (name, f), channel_tile(mask, 2, f, mould, base))
