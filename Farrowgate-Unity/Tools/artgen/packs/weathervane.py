"""The Weathervane, It Points at You (floor 4, Vane Hill).

A stone plinth carrying a tall iron mast: wind cups, a stack of insulators, a
crown of lightning rods and, on top, a rooster-and-arrow vane as wide as a
cart. It never moves, so everything that tells the player something is drawn
to turn, spin or light up:

  bosses  weathervane             the tower (128 x 132, the top 14 rows empty
                                  except while it falls): cups spinning, charge
                                  climbing the mast, the strike, holding the
                                  charge, earthed and smoking, the fall
  props   weathervane_vane_a/b/c  the vane at 17 drawn angles from straight up
                                  the screen to straight down, pointing right;
                                  the game mirrors them for the other half and
                                  places the one nearest the wind
          weathervane_rod         a grounding rod, cold
          weathervane_rod_live    the same rod holding the charge (4 frames)
          weathervane_orb         ball lightning (4 frames)
          weathervane_stone_0..2  boundary stones round the hilltop
          weathervane_scorch(_s)  what a strike leaves on the ground (flat)
          weathervane_tuft_0..1   wind-combed grass
          weathervane_gust        the chevrons laid on the ground to show the wind (17 angles)
          weathervane_remains     the plinth, the mast folded over, the vane in the earth

The chains that hang from the crown are drawn by the game, link by link, so
they can swing with the wind; the sheet only has the shackles they hang from.
"""
import math, random
from PIL import Image
from core import *
from packlib import glow

FW, FH = 128, 118
CX = 64
OX, OY = 64, 103            # the ground point: the middle of the plinth's foot
MAST_TOP = 18               # the vane's pivot sits 3 px above this
VANE_Y = 15
BREAK_Y = 68                # where the mast snaps when it dies
PAD = 14                    # empty rows above every frame on the sheet

PAL = build_palette({
    DARK: '#484655',        # blackened iron
    STEEL: '#8b95a3',       # worn edges
    GREEN: '#5aa590',       # verdigris
    BLUE: '#8fd0ea',        # the charge
    STONE: '#8e8b88',
    BONE: '#d9d2bf',        # porcelain insulators
    BRASS: '#c9a046',
})

SPARK, CORE = (BLUE, 4), (EYEWHITE, 5)


# --------------------------------------------------------------- small tools

def poly(b, pts, ramp, s):
    """Fill a polygon (even-odd scanlines)."""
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
    """A line w pixels thick in every direction."""
    n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
    for i in range(n + 1):
        t = i / max(1, n)
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        for dy in range(w):
            for dx in range(w):
                b.px(int(round(x)) + dx - (w - 1) // 2, int(round(y)) + dy - (w - 1) // 2, ramp, s)


def rotated(src, cx, cy, deg, dx=0, dy=0):
    """A copy turned clockwise about (cx, cy) and then moved. Thin lines
    survive: a pixel the centre sample misses is still filled when two of
    the samples around it land on something."""
    out = Buf(src.w, src.h)
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)

    def at(x, y):
        ux, uy = x - dx - cx, y - dy - cy
        return src.get(int(round(cx + ux * c + uy * s)), int(round(cy - ux * s + uy * c)))

    for y in range(src.h):
        for x in range(src.w):
            g = at(x, y)
            if not g:
                near = [h for h in (at(x - 0.4, y - 0.4), at(x + 0.4, y - 0.4), at(x - 0.4, y + 0.4), at(x + 0.4, y + 0.4)) if h]
                if len(near) >= 2:
                    g = near[0]
            if g:
                out.px(x, y, g[0], g[1])
    return out


def bolt(b, pts, seed, jag=2, core=True):
    """A jagged arc through the points, bright with a white core."""
    rnd = random.Random(seed)
    path = [pts[0]]
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(1, int(math.hypot(x1 - x0, y1 - y0) // 4))
        for k in range(1, n + 1):
            t = k / n
            j = 0 if k == n else rnd.randint(-jag, jag)
            nx, ny = -(y1 - y0), (x1 - x0)
            ln = math.hypot(nx, ny) or 1
            path.append((x0 + (x1 - x0) * t + nx / ln * j, y0 + (y1 - y0) * t + ny / ln * j))
    for (x0, y0), (x1, y1) in zip(path, path[1:]):
        b.line(x0, y0, x1, y1, *SPARK)
    if core:
        for k, (x, y) in enumerate(path):
            if k % 2 == 0:
                b.px(x, y, *CORE)


# --------------------------------------------------------------- the plinth

def tier(b, cy, rx, ry, h, seed):
    """One drum of the plinth: a lit top face and a wall of three facets."""
    rnd = random.Random(seed)
    b.ellipse(CX, cy + h, rx, ry, STONE, 3)
    b.rect(CX - rx, cy, CX + rx, cy + h, STONE, 3)
    for y in range(cy - ry - 1, cy + h + ry + 2):
        for x in range(CX - rx - 1, CX + rx + 2):
            g = b.get(x, y)
            if not g or g[0] != STONE:
                continue
            nx = (x - CX) / rx
            s = 4 if nx < -0.52 else (3 if nx < 0.5 else 2)
            if rnd.random() < 0.10:
                s -= 1
            b.px(x, y, STONE, max(1, s))
    # courses of stone
    mid = cy + ry + h // 2
    for x in range(CX - rx, CX + rx + 1):
        nx = (x - CX) / rx
        yy = mid + int(round(ry * (1 - math.sqrt(max(0, 1 - nx * nx))) * -1 + ry * 0.0))
        g = b.get(x, yy)
        if g and g[0] == STONE:
            b.px(x, yy, STONE, max(1, g[1] - 1))
    for k, fx in enumerate((-0.52, 0.5, -0.05, 0.28, -0.3)):
        x = CX + int(round(fx * rx))
        y0, y1 = (cy + 1, cy + h + ry) if k < 2 else ((cy + ry + 1, mid - 1) if k % 2 == 0 else (mid + 1, cy + h + ry))
        for y in range(y0, y1 + 1):
            g = b.get(x, y)
            if g and g[0] == STONE:
                b.px(x, y, STONE, max(1, g[1] - 1))
    # the top face
    for y in range(cy - ry - 1, cy + ry + 2):
        for x in range(CX - rx - 1, CX + rx + 2):
            dx, dy = (x - CX) / rx, (y - cy) / ry
            d = dx * dx + dy * dy
            if d > 1.0:
                continue
            s = 4
            if d > 0.62 and dy < 0.1 and dx < 0.3:
                s = 5
            if d > 0.7 and (dy > 0.45 or dx > 0.75):
                s = 3
            if rnd.random() < 0.07:
                s -= 1
            b.px(x, y, STONE, s)
    # the lip's shadow on the wall
    for x in range(CX - rx + 1, CX + rx):
        nx = (x - CX) / rx
        yy = cy + int(round(ry * math.sqrt(max(0, 1 - nx * nx)))) + 1
        g = b.get(x, yy)
        if g and g[0] == STONE and yy > cy:
            b.px(x, yy, STONE, max(1, g[1] - 1))


def plinth(ruined=False):
    b = Buf(FW, FH)
    tier(b, 93, 22, 6, 7, 11)
    # worn foot: moss where the rain runs off
    for (x, y, s) in ((43, 104, 3), (44, 105, 2), (45, 105, 3), (47, 106, 2), (79, 103, 2), (80, 102, 3), (81, 101, 2), (60, 106, 3), (61, 106, 2)):
        b.px(x, y, GRASS, s)
    up = Buf(FW, FH)
    tier(up, 82, 14, 4, 7, 23)
    # a bronze plate, gone green, with a line nobody can read
    up.rect(CX - 6, 87, CX + 5, 91, GREEN, 3)
    up.hline(CX - 6, CX + 5, 87, GREEN, 4)
    up.hline(CX - 6, CX + 5, 91, GREEN, 2)
    up.vline(CX + 5, 87, 91, GREEN, 2)
    up.hline(CX - 4, CX + 3, 89, DARK, 2)
    up.px(CX - 1, 89, GREEN, 3)
    up.px(CX - 6, 87, BRASS, 5)
    up.px(CX + 5, 91, BRASS, 3)
    b.blit(up)
    # iron staples the chains are shackled to
    for x in (CX - 18, CX + 17):
        b.rect(x, 94, x + 1, 95, DARK, 3)
        b.px(x, 94, STEEL, 4)
        b.px(x, 96, STONE, 2)
    # the Rootbed has found the hill: rootglass in a crack up the left side
    crack = [(46, 106), (47, 103), (46, 101), (48, 99), (49, 97), (51, 95), (52, 93), (52, 90), (53, 88)]
    if ruined:
        crack += [(54, 85), (56, 83), (57, 81)]
    for (x0, y0), (x1, y1) in zip(crack, crack[1:]):
        b.line(x0, y0, x1, y1, PORTAL, 2)
    for k, (x, y) in enumerate(crack):
        if k % 2 == 0:
            b.px(x, y, PORTAL, 5)
    b.outline()
    # shards pushing out at the foot
    for (x, y, hgt) in ((44, 106, 4), (46, 107, 3)) + (((49, 107, 5), (41, 105, 3)) if ruined else ()):
        for t in range(hgt):
            b.px(x, y - t, PORTAL, 5 if t >= hgt - 2 else 3)
        b.px(x - 1, y, PORTAL, 1)
        b.px(x + 1, y - 1, PORTAL, 2)
        b.px(x, y - hgt, INK, 0)
    return b


# --------------------------------------------------------------- the mast

def crawl(b, y0, y1, phase, x0=CX - 2, w=4):
    """Charge winding round the mast between two heights."""
    zig = (0, 1, 2, 3, 2, 1)
    for y in range(min(y0, y1), max(y0, y1) + 1):
        z = zig[(y + phase) % 6] * (w - 1) // 3
        b.px(x0 + z, y, *SPARK)
        if (y + phase) % 6 in (0, 3):
            b.px(x0 + z, y, *CORE)


def jut(b, x, y, side, seed):
    """A short spark standing off the iron."""
    rnd = random.Random(seed)
    b.px(x + side, y, *SPARK)
    b.px(x + side * 2, y - 1, *CORE)
    if rnd.random() < 0.6:
        b.px(x + side * 3, y - 1 - rnd.randint(0, 1), *SPARK)
    if rnd.random() < 0.5:
        b.px(x + side * 3, y + 1, *SPARK)


CUP_R = (17.0, 5.0)
HUB_Y = 59
RING_Y = 39
FOOT_Y = 81
INSUL = (45, 48, 51)
TIPS = [(-8, -18, 0), (8, -18, 0), (-17, -12, 1), (17, -12, 1), (-10, -9, 2), (10, -9, 2)]   # dx, dy from the ring, layer
BASES = [(-6, -3), (6, -3), (-11, 0), (11, 0), (-6, 3), (6, 3)]


def cups(b, ang, far, stopped=False, blur=False):
    """Three cups on arms. `far` picks the ones behind the mast."""
    for k in range(3):
        a = math.radians(ang + k * 120)
        depth = math.sin(a)
        if (depth < 0) != far:
            continue
        ex, ey = CX + math.cos(a) * CUP_R[0], HUB_Y + math.sin(a) * CUP_R[1] + (2 if stopped and k == 1 else 0)
        dk = 1 if far else 0
        b.line(CX, HUB_Y, ex, ey, DARK, 3 - dk)
        b.px((CX + ex) / 2, (HUB_Y + ey) / 2, STEEL, 4 - dk)
        ex, ey = int(round(ex)), int(round(ey))
        # the cup: a green copper bowl, open on its leading side
        b.rect(ex - 2, ey - 2, ex + 2, ey + 2, GREEN, 3 - dk)
        for (dx, dy) in ((-2, -2), (2, -2), (-2, 2), (2, 2)):
            b.erase(ex + dx, ey + dy)
        b.hline(ex - 1, ex + 1, ey - 2, GREEN, 4 - dk)
        b.px(ex - 1, ey - 1, GREEN, 5 - dk)
        b.hline(ex - 1, ex + 1, ey + 2, GREEN, 2 - dk if not far else 1)
        lead = 1 if -math.sin(a) >= 0 else -1          # which way it is travelling across the screen
        b.rect(ex + lead, ey - 1, ex + lead * 2, ey + 1, DARK, 1)
        b.px(ex + lead * 2, ey - 1, DARK, 2)
        if blur:
            for t in (1, 2):
                a2 = a - math.radians(14 * t)
                if (math.sin(a2) < 0) == far:
                    b.px(CX + math.cos(a2) * CUP_R[0], HUB_Y + math.sin(a2) * CUP_R[1], GREEN, 2)


def blur_ring(b, phase):
    """Cups too fast to see: a ring of streaks."""
    for d in range(0, 360, 9):
        if (d // 9 + phase) % 3 == 0:
            continue
        a = math.radians(d)
        if math.sin(a) > -0.2:
            b.px(CX + math.cos(a) * CUP_R[0], HUB_Y + math.sin(a) * CUP_R[1], STEEL, 4 if (d // 9 + phase) % 3 == 1 else 3)


def crown_back(b, glow_tips):
    """The far half of the crown: ring, struts and the two tall rods."""
    for d in range(180, 361, 6):
        a = math.radians(d)
        b.px(CX + math.cos(a) * 11, RING_Y + math.sin(a) * 3, DARK, 2)
    for i in (0, 1):
        (bx, by), (tx, ty, _) = BASES[i], TIPS[i]
        b.line(CX + bx, RING_Y + by, CX + tx, RING_Y + ty, DARK, 2)
        b.px(CX + tx, RING_Y + ty, STEEL, 4)
        b.px(CX + tx, RING_Y + ty - 1, STEEL, 5 if not glow_tips else 5)


def crown_front(b):
    """The near half: the ring's front arc, struts to the mast, four rods."""
    for d in range(0, 181, 5):
        a = math.radians(d)
        x, y = CX + math.cos(a) * 11, RING_Y + math.sin(a) * 3
        b.px(x, y, DARK, 4 if d > 100 else 3)
        b.px(x, y + 1, DARK, 2)
    for sx in (-1, 1):
        b.line(CX + sx * 3, RING_Y - 2, CX + sx * 10, RING_Y, DARK, 3)
    for i in (2, 3, 4, 5):
        (bx, by), (tx, ty, _) = BASES[i], TIPS[i]
        b.line(CX + bx, RING_Y + by, CX + tx, RING_Y + ty, DARK, 3)
        b.line(CX + bx, RING_Y + by, CX + (bx + tx) / 2, RING_Y + (by + ty) / 2, DARK, 4 if bx < 0 else 3)
        b.px(CX + tx, RING_Y + ty, STEEL, 4)
        b.px(CX + tx, RING_Y + ty - 1, STEEL, 5)
    # shackles for the chains
    for sx in (-1, 1):
        b.rect(CX + sx * 12 - (1 if sx < 0 else 0), RING_Y, CX + sx * 12 + (1 if sx > 0 else 0), RING_Y + 1, STEEL, 3)


def mast(b, y_top, y_bot, dead=False):
    """The pole itself with its collars, the hub and the insulators."""
    b.rect(CX - 2, y_top, CX + 1, y_bot, DARK, 3)
    b.vline(CX - 2, y_top, y_bot, DARK, 4)
    b.vline(CX + 1, y_top, y_bot, DARK, 2)
    for y in range(y_top + 3, y_bot, 9):
        b.px(CX - 1, y, STEEL, 4)
    # verdigris weeping down from every joint
    rnd = random.Random(5)
    for (y, n) in ((RING_Y + 3, 3), (HUB_Y + 4, 4), (75, 3), (27, 4)):
        if y_top <= y <= y_bot:
            for t in range(n):
                b.px(CX - 1 + (t % 2), min(y_bot, y + t), GREEN, 3 if t < n - 1 else 2)
    def collar(y, w=3):
        if not (y_top <= y <= y_bot):
            return
        b.rect(CX - w, y, CX + w - 1, y + 1, DARK, 3)
        b.hline(CX - w, CX + w - 1, y, DARK, 4)
        b.px(CX - w, y, STEEL, 5)
        b.px(CX + w - 1, y + 1, DARK, 2)
    collar(73)
    collar(25, 3)
    # insulators: three porcelain skirts under the crown
    for y in INSUL:
        if y_top <= y <= y_bot:
            b.rect(CX - 4, y, CX + 3, y + 1, BONE, 3)
            b.hline(CX - 4, CX + 2, y, BONE, 4)
            b.px(CX - 3, y, BONE, 5)
            b.px(CX + 3, y + 1, BONE, 2)
            b.px(CX + 3, y, BONE, 2)
    # hub of the cups
    if y_top <= HUB_Y <= y_bot:
        b.rect(CX - 4, HUB_Y - 2, CX + 3, HUB_Y + 2, DARK, 3)
        b.hline(CX - 4, CX + 3, HUB_Y - 2, DARK, 4)
        b.hline(CX - 4, CX + 3, HUB_Y + 2, DARK, 2)
        b.px(CX - 3, HUB_Y - 1, STEEL, 5)
        b.px(CX - 1, HUB_Y, BRASS, 4 if not dead else 2)
        b.px(CX, HUB_Y, BRASS, 3 if not dead else 2)
    # cap and the socket the vane turns in
    if y_top <= MAST_TOP:
        b.rect(CX - 3, MAST_TOP, CX + 2, MAST_TOP + 1, DARK, 3)
        b.hline(CX - 3, CX + 2, MAST_TOP, DARK, 4)
        b.px(CX - 3, MAST_TOP, STEEL, 5)


def foot(b):
    """The flange that bolts the mast to the stone."""
    b.ellipse(CX - 0.5, FOOT_Y, 7, 2.6, DARK, 3)
    b.hline(CX - 5, CX + 3, FOOT_Y - 2, DARK, 4)
    b.hline(CX - 5, CX + 4, FOOT_Y + 2, DARK, 2)
    for x in (CX - 6, CX + 5, CX - 1):
        b.px(x, FOOT_Y if x != CX - 1 else FOOT_Y + 2, STEEL, 5)


# --------------------------------------------------------------- the tower, frame by frame

def upper(st, outlined=True):
    """Everything above the break point, as one piece."""
    u = Buf(FW, FH)
    far = Buf(FW, FH)
    crown_back(far, st.get('crown', 0) > 0)
    cups(far, st['cup'], True, st.get('stopped', False), st.get('blur', False))
    if outlined:
        far.outline()
    u.blit(far)
    m = Buf(FW, FH)
    mast(m, MAST_TOP, BREAK_Y, st.get('dead', False))
    crown_front(m)
    if st.get('hot', False):
        # earthed: the porcelain and the rod tips still glow with what went through them
        for y in INSUL:
            m.hline(CX - 4, CX + 3, y, EMBER, 4)
            m.hline(CX - 4, CX + 3, y + 1, EMBER, 2)
            m.px(CX - 3, y, EMBER, 5)
        for i in (2, 3, 4, 5):
            tx, ty, _ = TIPS[i]
            m.px(CX + tx, RING_Y + ty, EMBER, 4)
            m.px(CX + tx, RING_Y + ty - 1, EMBER, 5)
            (bx, by) = BASES[i]
            m.px(CX + (bx + tx * 3) / 4.0, RING_Y + (by + ty * 3) / 4.0, EMBER, 3)
    if outlined:
        m.outline()
    u.blit(m)
    near = Buf(FW, FH)
    cups(near, st['cup'], False, st.get('stopped', False), st.get('blur', False))
    if outlined:
        near.outline()
    u.blit(near)
    if st.get('hot', False):
        for i in (0, 1):
            tx, ty, _ = TIPS[i]
            u.px(CX + tx, RING_Y + ty, EMBER, 4)
            u.px(CX + tx, RING_Y + ty - 1, EMBER, 5)
    if st.get('blur', False):
        blur_ring(u, int(st['cup']) // 10)
    return u


def lower(st):
    b = plinth(st.get('ruined', False))
    m = Buf(FW, FH)
    foot(m)
    mast(m, BREAK_Y + 1, FOOT_Y - 1, st.get('dead', False))
    m.outline()
    b.blit(m)
    return b


def charge_fx(b, st):
    """Everything that glows, drawn last and without an outline."""
    seed = st.get('seed', 0)
    rnd = random.Random(seed * 7 + 3)
    lvl = st.get('charge', 0.0)             # how far up the mast the charge has climbed, 0..1
    if lvl > 0:
        top = int(FOOT_Y - 1 - (FOOT_Y - 1 - MAST_TOP - 2) * lvl)
        crawl(b, top, FOOT_Y - 2, seed * 2)
        b.px(CX - 2 + rnd.randint(0, 3), top - 1, *CORE)
        for k in range(int(1 + lvl * 4)):
            y = rnd.randint(top, FOOT_Y - 3)
            jut(b, CX - 2 if k % 2 == 0 else CX + 1, y, -1 if k % 2 == 0 else 1, seed * 13 + k)
    for (y0, n) in st.get('motes', ()):     # short runs of charge wandering on the iron
        crawl(b, y0, y0 + n, seed * 2)
    crown = st.get('crown', 0)
    tips = [(CX + tx, RING_Y + ty - 1) for (tx, ty, _) in TIPS]
    if crown >= 1:
        for (x, y) in tips:
            b.px(x, y, *CORE)
            b.px(x, y + 1, *SPARK)
    if crown >= 2:
        order = [2, 0, 1, 3]                # round the back of the crown, left to right
        pick = seed % 3
        for k in range(len(order) - 1):
            if crown >= 3 or k == pick:
                bolt(b, [tips[order[k]], tips[order[k + 1]]], seed * 5 + k)
        if crown >= 3 or seed % 2 == 0:
            bolt(b, [tips[4], (CX - 1, RING_Y - 12 + seed % 3), tips[5]], seed * 3 + 9, jag=1)
    if crown >= 3:
        for (x, y) in tips:
            b.px(x - 1, y, *SPARK)
            b.px(x + 1, y, *SPARK)
            b.px(x, y - 1, *SPARK)
    if st.get('cupsparks', False):
        for k in range(3):
            a = math.radians(st['cup'] + k * 120 + 20)
            jut(b, int(CX + math.cos(a) * CUP_R[0]), int(HUB_Y + math.sin(a) * CUP_R[1]) - 3, 1 if math.cos(a) > 0 else -1, seed + k)
    if st.get('drain', None) is not None:   # the charge running out into the stone
        d = st['drain']
        for k, (x, y) in enumerate(((CX - 9, 83), (CX + 8, 84), (CX - 15, 95), (CX + 14, 95), (CX - 21, 104), (CX + 20, 104))):
            if (k + d) % 3 == 0:
                b.px(x, y, *CORE)
                b.px(x + (1 if k % 2 else -1), y + 1, *SPARK)
                b.px(x + (2 if k % 2 else -2), y + 1, *SPARK)
    if st.get('smoke', None) is not None:   # spent: thin smoke off the crown
        f = st['smoke']
        for k, (sx, sy) in enumerate(((-9, 0), (7, -3), (-1, -7))):
            yy = RING_Y - 16 + sy - ((f + k) % 4) * 3
            xx = CX + sx + [0, 1, 1, 0][(f + k) % 4]
            r = 1.2 + ((f + k) % 4) * 0.5
            b.ellipse(xx, yy, r, r, STONE, 4 if (f + k) % 4 < 2 else 3)


def flash_recolor(b, amount):
    """The strike: iron goes white-blue from the top down."""
    for y in range(b.h):
        for x in range(b.w):
            g = b.get(x, y)
            if not g or g[0] not in (DARK, STEEL, GREEN, BONE, BRASS):
                continue
            if y > FOOT_Y and amount < 2:
                continue
            if g[1] == 0:
                b.px(x, y, BLUE, 1 if amount >= 2 else 0)
            else:
                b.px(x, y, BLUE if amount < 2 or g[1] < 4 else EYEWHITE, min(5, g[1] + (2 if amount >= 2 else 1)))


def tower(st):
    b = lower(st)
    b.blit(upper(st))
    if st.get('flash', 0):
        flash_recolor(b, st['flash'])
    charge_fx(b, st)
    return b


def stump(ruined=True):
    """The plinth with the mast snapped off short."""
    b = plinth(ruined)
    m = Buf(FW, FH)
    foot(m)
    mast(m, BREAK_Y + 1, FOOT_Y - 1, True)
    # torn iron at the break
    m.px(CX - 2, BREAK_Y, DARK, 4)
    m.px(CX - 2, BREAK_Y - 1, DARK, 3)
    m.px(CX + 1, BREAK_Y, DARK, 2)
    m.px(CX, BREAK_Y + 1, INK, 1)
    m.outline()
    b.blit(m)
    return b


def fallen(deg, dx, dy, cup=40, vane=False, pad=0):
    """The top of the mast on its way down, turning about the break. `pad`
    adds rows above the frame so nothing is cut off while it is still high."""
    u = Buf(FW, FH + pad)
    u.blit(upper({'cup': cup, 'dead': True, 'stopped': True}, outlined=False), dy=pad)
    if vane:
        u.blit(vane_buf(0.0, outlined=False), dx=CX - VOX, dy=VANE_Y - VOY + pad)
    r = rotated(u, CX, BREAK_Y + pad, deg, dx, dy)
    r.outline()
    return r


def loose_vane(x, y, deg, pad=0):
    """The vane off its spindle, tumbling: the whole flat shape turned."""
    v = Buf(FW, FH + pad)
    v.blit(vane_buf(0.0, outlined=False, spindle=False), dx=x - VOX, dy=y - VOY + pad)
    r = rotated(v, x, y + pad, deg)
    r.outline()
    return r


def wreck():
    """The end: the stump, the mast folded over beside it with its crown in
    the dirt, and the vane come to rest against the stone."""
    b = Buf(FW, FH)
    # the vane has come down point first and stands in the earth, the rooster on its side
    v = loose_vane(CX - 38, 70, 97)
    for y in range(OY + 2, FH):
        for x in range(FW):
            v.erase(x, y)
    b.blit(v)
    dirt = Buf(FW, FH)
    dirt.ellipse(CX - 38, OY + 1, 5, 1.6, DIRT, 2)
    dirt.px(CX - 41, OY, DIRT, 3)
    dirt.px(CX - 35, OY, DIRT, 3)
    dirt.px(CX - 43, OY + 1, DIRT, 4)
    dirt.outline()
    b.blit(dirt)
    b.blit(stump())
    b.blit(fallen(128, 2, 2))
    # a cup knocked off, and the chains, slack
    extra = Buf(FW, FH)
    for (x, y, fl) in ((CX + 34, 106, 1), (CX - 30, 107, -1)):
        extra.rect(x - 2, y - 2, x + 2, y + 1, GREEN, 3)
        extra.erase(x - 2, y - 2)
        extra.erase(x + 2, y - 2)
        extra.hline(x - 1, x + 1, y - 2, GREEN, 5)
        extra.hline(x - 1, x + 1, y + 1, GREEN, 2)
        extra.rect(x - 1, y - 1, x + 1, y - 1, DARK, 1)
        extra.line(x + 2 * fl, y, x + 6 * fl, y + 1, DARK, 3)
    for k, (x, y) in enumerate(((CX + 18, 96), (CX + 20, 97), (CX + 21, 99), (CX + 23, 100), (CX + 25, 102), (CX + 26, 104), (CX + 28, 105),
                                (CX + 30, 105), (CX + 31, 107))):
        extra.px(x, y, STEEL if k % 2 else DARK, 4 if k % 2 else 3)
    extra.outline()
    b.blit(extra)
    return b


# --------------------------------------------------------------- the vane

VW, VH = 72, 64
VOX, VOY = 36, 38           # the pivot inside a vane frame
N_VANE = 17                 # -90 .. +90 degrees in steps of 11.25

ROOSTER = [
    "......................x.x...",
    "....####.............xxxxx..",
    "..########...........xxxxx..",
    ".####..####..........#####..",
    "###......###........###o###.",
    "##..####..###.......######bb",
    "#..######..###......#####w..",
    "..###..####.###....######w..",
    ".###.....###.###..#######...",
    ".##..###..###.############..",
    ".#..#####..###############..",
    "...###.###..##############..",
    "...##...###.#############...",
    "...#.....################...",
    "..........###############...",
    "...........#############....",
    "............###########.....",
    "..............########......",
    "...............#....#.......",
    "...............#....#.......",
    "...............#....#.......",
    "..............##...##.......",
]
R_W, R_H = len(ROOSTER[0]), len(ROOSTER)
R_FOOT = 17                 # the column that stands over the pivot


def vane_buf(theta, k=0.72, outlined=True, spindle=True):
    """The vane pointing along a ground angle (0 = screen right, positive =
    toward the viewer). The arrow is a solid thing that reads from every
    side; the rooster is a cut iron plate, so it thins as it turns edge-on."""
    b = Buf(VW, VH)
    c, s = math.cos(theta), math.sin(theta)
    ux, uy = c, s * k                               # one step along the arrow, on screen
    ln = math.hypot(ux, uy)
    nx, ny = -uy / ln, ux / ln                      # across it
    P = lambda u, w=0.0: (VOX + ux * u + nx * w, VOY + uy * u + ny * w)
    # the rooster plate, standing on the shaft
    sx = max(abs(c), 0.14)
    roo = Buf(VW, VH)
    half = R_W * sx * 0.5 + 4
    for X in range(int(-half) - 2, int(half) + 3):
        col = int(round(X / sx + R_FOOT))
        if not (0 <= col < R_W):
            continue
        base_y = VOY + uy * (col - R_FOOT) - 1      # the shaft's line under this column
        for row in range(R_H):
            ch = ROOSTER[row][col]
            if ch == '.':
                continue
            y = int(round(base_y - (R_H - 1 - row)))
            x = VOX + X
            if ch == 'o':
                roo.px(x, y, PORTAL, 5)
            elif ch == 'b':
                roo.px(x, y, BRASS, 4)
            elif ch in 'xw':
                roo.px(x, y, RUST, 3)
            else:
                roo.px(x, y, DARK, 3)
    # light the plate along its top edges, and let the green in from below
    for y in range(VH):
        for x in range(VW):
            g = roo.get(x, y)
            if not g or g[0] not in (DARK, RUST):
                continue
            if not roo.filled(x, y - 1):
                roo.px(x, y, g[0], 4)
            elif not roo.filled(x, y + 1):
                roo.px(x, y, g[0], 2)
            elif g[0] == DARK and (x * 3 + y * 5) % 11 == 0:
                roo.px(x, y, GREEN, 2)
            elif g[0] == DARK and (x * 7 + y * 3) % 17 == 0:
                roo.px(x, y, GREEN, 3)
    if outlined:
        roo.outline()
    arrow = Buf(VW, VH)
    tail, tip = -31, 33
    # fletching: two fins and a notch
    f0, f1 = P(tail - 2, -5.5), P(tail - 2, 5.5)
    poly(arrow, [f0, P(tail + 9, -2), P(tail + 9, 2), f1, P(tail + 2, 0)], GREEN, 3)
    poly(arrow, [f0, P(tail + 9, -2), P(tail + 9, 0), P(tail + 2, 0)], GREEN, 4 if ny >= 0 else 2)
    poly(arrow, [f1, P(tail + 9, 2), P(tail + 9, 0), P(tail + 2, 0)], GREEN, 2 if ny >= 0 else 4)
    # the head: broad, two facets
    h0, h1, hb = P(tip - 11, -6.5), P(tip - 11, 6.5), P(tip - 8, 0)
    poly(arrow, [P(tip, 0), h0, hb, h1], GREEN, 3)
    poly(arrow, [P(tip, 0), h0, hb], GREEN, 5 if ny >= 0 else 2)
    poly(arrow, [P(tip, 0), h1, hb], GREEN, 2 if ny >= 0 else 4)
    a0, a1 = P(tail + 4), P(tip - 8)
    thick(arrow, a0[0], a0[1], a1[0], a1[1], DARK, 3, 2)
    arrow.line(a0[0], a0[1], a1[0], a1[1], DARK, 4)
    # a balance weight behind the pivot
    q = P(-17)
    arrow.rect(int(q[0]) - 1, int(q[1]) - 1, int(q[0]) + 1, int(q[1]) + 1, DARK, 3)
    arrow.px(int(q[0]) - 1, int(q[1]) - 1, STEEL, 5)
    if outlined:
        arrow.outline()
    if s < -0.05:
        # pointing away: the arrow is behind the plate
        b.blit(arrow)
        b.blit(roo)
    else:
        b.blit(roo)
        b.blit(arrow)
    # the pivot: a brass ball on the spindle
    pv = Buf(VW, VH)
    if spindle:
        pv.rect(VOX - 1, VOY + 1, VOX, VOY + 3, DARK, 3)
        pv.px(VOX - 1, VOY + 1, DARK, 4)
    pv.rect(VOX - 2, VOY - 1, VOX + 1, VOY + 1, BRASS, 3)
    pv.hline(VOX - 1, VOX, VOY - 2, BRASS, 4)
    pv.px(VOX - 1, VOY - 1, BRASS, 5)
    pv.px(VOX + 1, VOY + 1, BRASS, 2)
    if outlined:
        pv.outline()
    b.blit(pv)
    return b


def vane_frames():
    return [vane_buf(math.radians(-90 + i * 180.0 / (N_VANE - 1))) for i in range(N_VANE)]


# --------------------------------------------------------------- animations

ANIMS = [
    ('idle', 6, 7, True),           # cups turning, a mote of charge wandering
    ('windup', 4, 12, True),        # the vane is swinging round: cups race
    ('gust', 4, 16, True),          # blowing: cups a blur
    ('charge', 6, 7, False),        # lightning coming: the charge climbs the mast
    ('strike', 3, 12, False),       # the flash
    ('live', 4, 11, True),          # holding the charge: nothing gets through
    ('grounded', 4, 6, True),       # earthed: dark, cups stopped, smoking
    ('storm', 4, 12, True),         # the last phase's idle
    ('hit', 2, 12, False),
    ('death', 6, 4, False),
]


def frame(anim, i):
    if anim == 'idle':
        return tower({'cup': i * 20, 'seed': i, 'motes': (((70 - i * 7) % 40 + 28, 4),)})
    if anim == 'windup':
        return tower({'cup': i * 30 + 10, 'seed': i, 'blur': i % 2 == 1, 'motes': ((66 - i * 9, 5), (38 + i * 3, 3)), 'crown': 1 if i % 2 else 0})
    if anim == 'gust':
        return tower({'cup': i * 30 + 15, 'seed': i, 'blur': True, 'motes': ((62 - i * 8, 4),)})
    if anim == 'charge':
        return tower({'cup': i * 30, 'seed': i, 'blur': i >= 3, 'charge': (i + 1) / 6.0, 'crown': [0, 0, 1, 1, 2, 3][i]})
    if anim == 'strike':
        return tower({'cup': i * 40, 'seed': i + 4, 'blur': True, 'charge': 1.0, 'crown': 3, 'flash': [2, 1, 0][i], 'cupsparks': True})
    if anim == 'live':
        return tower({'cup': i * 30 + 5, 'seed': i + 1, 'blur': True, 'charge': 1.0, 'crown': 2 + (i % 2), 'cupsparks': i % 2 == 0})
    if anim == 'grounded':
        return tower({'cup': 50, 'seed': i, 'stopped': True, 'dead': True, 'hot': True, 'drain': i, 'smoke': i})
    if anim == 'storm':
        return tower({'cup': i * 30, 'seed': i + 2, 'blur': True, 'charge': 0.45 + 0.1 * (i % 2), 'crown': 2, 'motes': ((30 + i * 2, 4),)})
    if anim == 'hit':
        b = tower({'cup': 35 + i * 15, 'seed': i + 6, 'motes': ((58, 3),)})
        return b.shifted(1, 0) if i == 0 else b
    # death: the charge lets go, the mast snaps above the collar and folds over
    if i == 0:
        return tower({'cup': 0, 'seed': 9, 'charge': 1.0, 'crown': 3, 'flash': 2, 'cupsparks': True, 'blur': True})
    if i == 1:
        b = tower({'cup': 30, 'seed': 10, 'charge': 0.5, 'crown': 2, 'flash': 1, 'stopped': True})
        bolt(b, [(CX - 2, BREAK_Y - 2), (CX + 6, BREAK_Y + 1), (CX + 3, BREAK_Y + 6)], 3)
        return b
    if i == 5:
        return wreck()
    b = Buf(FW, FH + PAD)
    b.blit(stump(), dy=PAD)
    if i == 2:
        b.blit(fallen(18, 1, 0, vane=True, pad=PAD))
    elif i == 3:
        b.blit(fallen(62, 2, 1, pad=PAD))
        b.blit(loose_vane(CX - 16, 30, 38, pad=PAD))
    else:
        b.blit(fallen(112, 2, 2, pad=PAD))
        b.blit(loose_vane(CX - 34, 56, 70, pad=PAD))
    for k in range(3 + i):
        rnd = random.Random(i * 11 + k)
        b.px(CX + rnd.randint(-6, 12), BREAK_Y + PAD + rnd.randint(-6, 8), *(CORE if k % 2 else SPARK))
    return b


def sheet_frame(anim, i):
    """Every frame on the sheet has PAD empty rows on top, room for the fall."""
    f = frame(anim, i)
    if f.h == FH + PAD:
        return f
    t = Buf(FW, FH + PAD)
    t.blit(f, dy=PAD)
    return t


# --------------------------------------------------------------- props

def rod(live=None):
    """A grounding rod: iron in a stone footing, two porcelain skirts, a
    copper ball on top and an earthing strap wound round the foot. `live` is
    a frame of the charge it is holding."""
    b = Buf(24, 46)
    ft = Buf(24, 46)
    ft.ellipse(11.5, 40, 7, 2.8, STONE, 3)
    ft.rect(5, 37, 18, 40, STONE, 3)
    ft.vline(5, 37, 40, STONE, 4)
    ft.rect(16, 37, 18, 41, STONE, 2)
    ft.ellipse(11.5, 37, 7, 2.6, STONE, 4)
    ft.px(7, 36, STONE, 5)
    ft.px(8, 35, STONE, 5)
    ft.px(9, 35, STONE, 5)
    ft.px(6, 42, GRASS, 3)
    ft.px(5, 41, GRASS, 2)
    ft.px(17, 42, GRASS, 2)
    ft.outline()
    b.blit(ft)
    r = Buf(24, 46)
    r.rect(11, 10, 12, 37, DARK, 3)
    r.vline(11, 10, 37, DARK, 4)
    r.vline(12, 22, 37, DARK, 2)
    r.rect(10, 26, 13, 26, DARK, 3)
    r.px(10, 26, STEEL, 5)
    # porcelain skirts
    for y in (13, 17):
        r.rect(9, y, 14, y + 1, BONE, 3)
        r.hline(9, 13, y, BONE, 4)
        r.px(10, y, BONE, 5)
        r.px(14, y + 1, BONE, 2)
    # the strap: copper wound round the foot, gone green
    for y in range(29, 37, 2):
        r.px(10, y, GREEN, 4)
        r.px(11, y, GREEN, 3)
        r.px(12, y + 1, GREEN, 3)
        r.px(13, y + 1, GREEN, 2)
    r.px(14, 37, GREEN, 3)
    r.px(15, 38, GREEN, 2)
    r.px(16, 38, GREEN, 3)
    # the ball and its point
    r.ellipse(11.5, 7, 2.9, 2.9, GREEN, 3)
    r.px(10, 5, GREEN, 5)
    r.px(11, 5, GREEN, 5)
    r.px(10, 6, GREEN, 5)
    r.px(9, 7, GREEN, 4)
    r.px(13, 9, GREEN, 2)
    r.px(14, 8, GREEN, 2)
    r.px(12, 9, GREEN, 2)
    r.vline(11, 1, 3, DARK, 4)
    r.px(12, 3, DARK, 3)
    r.outline()
    b.blit(r)
    if live is not None:
        f = live
        for y in range(10, 37):
            if (y + f * 3) % 8 < 5:
                z = (0, 1, 1, 0, -1, 0)[(y + f) % 6]
                b.px(11 + z + (1 if (y + f) % 2 else 0), y, *SPARK)
                if (y + f) % 3 == 0:
                    b.px(11 + z, y, *CORE)
        b.ellipse(11.5, 7, 2.0, 2.0, *CORE)
        for (x, y) in ((9, 7), (14, 7), (11, 4), (12, 10)):
            b.px(x, y, *SPARK)
        b.px(11, 2, *CORE)
        b.px(11, 1, *CORE)
        forks = [[(11, 1), (7, 1), (4, 4)], [(13, 6), (17, 4), (20, 7)], [(10, 8), (6, 10), (4, 14)], [(13, 8), (17, 11), (18, 15)]]
        bolt(b, forks[f % 4], f * 3 + 1, jag=1)
        bolt(b, forks[(f + 2) % 4], f * 5 + 2, jag=1)
        jut(b, 10 if f % 2 else 13, 20 + f * 3, -1 if f % 2 else 1, f)
        for k, (x, y) in enumerate(((4, 42), (19, 43), (2, 40), (21, 40))):
            if (k + f) % 2 == 0:
                b.px(x, y, *SPARK)
    return b


def orb(f):
    b = Buf(20, 20)
    cx = cy = 9.5
    core = Buf(20, 20)
    core.ellipse(cx, cy, 5.2, 5.2, BLUE, 3)
    core.ellipse(cx, cy, 4.0, 4.0, BLUE, 4)
    core.ellipse(cx - 0.5, cy - 0.5, 2.6, 2.6, EYEWHITE, 5)
    core.px(12, 12, BLUE, 5)
    core.px(13, 11, BLUE, 3)
    core.outline(shade=1)
    b.blit(core)
    for k in range(3):
        a = math.radians(f * 30 + k * 120)
        x0, y0 = cx + math.cos(a) * 5.5, cy + math.sin(a) * 5.5
        x1, y1 = cx + math.cos(a + 0.5) * 8.6, cy + math.sin(a + 0.5) * 8.6
        b.line(x0, y0, x1, y1, *SPARK)
        b.px(x1, y1, *CORE)
    return glow(b.image(PAL), (143, 208, 234), 2, 0.35)


def stone(kind):
    b = Buf(18, 16)
    r = Buf(18, 16)
    rnd = random.Random(kind * 7 + 1)
    if kind == 0:       # a squat marker, leaning
        poly(r, [(4, 13), (5, 4), (9, 2), (13, 5), (13, 13)], STONE, 3)
        poly(r, [(5, 5), (9, 3), (9, 13), (5, 13)], STONE, 4)
        r.px(8, 3, STONE, 5)
        r.px(6, 5, STONE, 5)
        r.line(10, 6, 11, 11, STONE, 2)
        r.px(5, 13, GRASS, 3)
        r.px(12, 13, GRASS, 2)
    elif kind == 1:     # a low round one
        r.ellipse(8.5, 10, 6, 3.6, STONE, 3)
        r.ellipse(7, 9, 4, 2.2, STONE, 4)
        r.px(5, 8, STONE, 5)
        r.px(6, 8, STONE, 5)
        r.px(12, 12, STONE, 2)
        r.px(11, 12, STONE, 2)
        r.px(3, 12, GRASS, 3)
    else:               # split by a strike, the crack still glassy
        poly(r, [(3, 13), (4, 6), (7, 4), (8, 13)], STONE, 4)
        poly(r, [(10, 13), (10, 5), (13, 7), (14, 13)], STONE, 3)
        r.px(5, 6, STONE, 5)
        r.px(11, 6, STONE, 4)
        r.vline(13, 9, 12, STONE, 2)
        r.px(9, 12, PORTAL, 3)
        r.px(9, 11, PORTAL, 5)
    for _ in range(4):
        x, y = rnd.randint(4, 13), rnd.randint(6, 12)
        g = r.get(x, y)
        if g and g[0] == STONE:
            r.px(x, y, STONE, max(1, g[1] - 1))
    r.outline()
    b.blit(r)
    return b


def scorch(kind):
    """A burn on the ground: flat, drawn under everything."""
    w, h = (30, 18) if kind == 0 else (22, 14)
    img = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    px = img.load()
    rnd = random.Random(kind + 20)
    cx, cy = w / 2 - 0.5, h / 2 - 0.5
    for y in range(h):
        for x in range(w):
            dx, dy = (x - cx) / (w / 2), (y - cy) / (h / 2)
            d = math.hypot(dx, dy) + (rnd.random() - 0.5) * 0.22
            if d < 0.42:
                px[x, y] = (36, 28, 38, 150)
            elif d < 0.72:
                px[x, y] = (52, 40, 44, 105) if (x + y) % 2 == 0 or d < 0.6 else (0, 0, 0, 0)
            elif d < 0.98 and (x * 3 + y * 5) % 4 == 0:
                px[x, y] = (60, 46, 46, 80)
    # glassed sand where the bolt went in
    for (x, y) in ((int(cx), int(cy)), (int(cx) + 1, int(cy)), (int(cx) - 2, int(cy) + 1)):
        px[x, y] = (150, 205, 222, 200)
    px[int(cx), int(cy) - 1] = (232, 244, 248, 220)
    return img


def tuft(kind):
    b = Buf(14, 10)
    t = Buf(14, 10)
    blades = ((2, 8, 6, 3), (4, 8, 9, 2), (6, 8, 11, 4), (8, 8, 12, 6)) if kind == 0 else ((3, 8, 5, 4), (5, 8, 9, 3), (7, 8, 10, 5))
    for k, (x0, y0, x1, y1) in enumerate(blades):
        t.line(x0, y0, x1, y1, GRASS, 2 + (k % 2))
        t.px(x1, y1, STRAW, 4)
    t.outline()
    b.blit(t)
    return b


def gust_frames():
    """The mark the game lays on the ground to show which way the wind will
    blow: a double chevron, drawn at the same 17 angles as the vane so it
    never has to be turned (and smeared) at run time."""
    out = []
    for i in range(N_VANE):
        th = math.radians(-90 + i * 180.0 / (N_VANE - 1))
        c, s = math.cos(th), math.sin(th)
        P = lambda u, w: (7.5 + c * u - s * w, 7.5 + s * u + c * w)
        img = Image.new('RGBA', (16, 16), (0, 0, 0, 0))
        px = img.load()
        for k, off in enumerate((-2.5, 2.5)):
            b = Buf(16, 16)
            tip, a1, a2 = P(off + 3.0, 0), P(off - 3.0, 4.0), P(off - 3.0, -4.0)
            thick(b, a1[0], a1[1], tip[0], tip[1], BLUE, 4, 2)
            thick(b, a2[0], a2[1], tip[0], tip[1], BLUE, 4, 2)
            for y in range(16):
                for x in range(16):
                    if b.filled(x, y):
                        px[x, y] = (226, 244, 250, 255) if k == 1 else (150, 208, 232, 255)
        # a dark edge so it holds on pale ground and under a marked zone
        src = img.copy().load()
        for y in range(16):
            for x in range(16):
                if src[x, y][3]:
                    continue
                if any(0 <= x + dx < 16 and 0 <= y + dy < 16 and src[x + dx, y + dy][3] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                    px[x, y] = (30, 40, 66, 150)
        out.append(img)
    return out


REMAINS_TOP = 26            # rows of the frame the wreck does not reach


def remains_img():
    b = wreck()
    img = b.image(PAL)
    # a soft shadow under the fallen mast
    sh = Image.new('RGBA', img.size, (0, 0, 0, 0))
    p = sh.load()
    for y in range(FH):
        for x in range(FW):
            d = ((x - (CX + 16)) / 50.0) ** 2 + ((y - 105) / 6.0) ** 2
            if d <= 1.0 and (d < 0.7 or (x + y) % 2 == 0):
                p[x, y] = (23, 17, 27, 70)
    sh.alpha_composite(img)
    return sh.crop((0, REMAINS_TOP, FW, FH))


def build(pack):
    pack.ground = 'arena'
    pack.boss('weathervane', sheet_frame, ANIMS, FW, FH + PAD, (OX, OY + PAD), pal=PAL)
    vf = vane_frames()
    pack.prop('weathervane_vane_a', vf[0:6], (VOX, VOY), pal=PAL)
    pack.prop('weathervane_vane_b', vf[6:12], (VOX, VOY), pal=PAL)
    pack.prop('weathervane_vane_c', vf[12:17], (VOX, VOY), pal=PAL)
    pack.prop('weathervane_rod', rod(), (12, 40), pal=PAL)
    pack.prop('weathervane_rod_live', [rod(f) for f in range(4)], (12, 40), pal=PAL)
    pack.prop('weathervane_orb', [orb(f) for f in range(4)], (10, 10))
    for k in range(3):
        pack.prop('weathervane_stone_%d' % k, stone(k), (9, 13), pal=PAL)
    pack.prop('weathervane_scorch', scorch(0), (15, 9))
    pack.prop('weathervane_scorch_s', scorch(1), (11, 7))
    for k in range(2):
        pack.prop('weathervane_tuft_%d' % k, tuft(k), (6, 8), pal=PAL)
    pack.prop('weathervane_gust', gust_frames(), (8, 8))
    pack.prop('weathervane_remains', remains_img(), (OX, OY - REMAINS_TOP))
