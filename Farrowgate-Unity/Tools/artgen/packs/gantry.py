"""Gantry, The Yard Still Loads (floor 9, the Rust Yards).

A rail crane. The cab rides a rail along the dock at the top of its yard; a
boom reaches out over the field and a claw as big as the player hangs from
it. The boom and the cable are drawn by the game as lines, so this pack
holds everything else:

  bosses  gantry                  the cab (104 x 96): one lamp for an eye, the
                                  operator's cabin beside the boom foot, the
                                  winch, the rail carriage. Every animation
                                  also exists with the lamp gone red ("_r").
  props   gantry_claw             the claw: open, half, shut, lodged in the
                                  ground; then the same four frames live
          gantry_claw_drag        the claw on its side, dragged by the lowered boom (plain, live)
          gantry_claw_dead        the claw where it fell
          gantry_sheave           the block at the tip of the boom
          gantry_crate            a yard crate (two looks)
          gantry_crate_break      a crate coming apart (4 frames)
          gantry_box_a..e         the wall of containers along the dock
          gantry_rail, _buffer    the track the cab rides, and its end stops
          gantry_bay_1..6         painted loading bays (flat)
          gantry_crack, _oil_*, _planks, _burn   marks on the ground (flat)
          gantry_spark            live ground behind the claw (4 frames)
          gantry_remains          the cab, dead on its rail
  tiles   gantry_slab_*           the concrete of the yard, with ragged edges
"""
import math, random
from PIL import Image
from core import *

FW, FH = 104, 108
BH = 96                     # the body is drawn in a 96 px tall space and set down TOP rows lower
TOP = 12                    # room above the roof for the mast
OX, OY = 52, 102            # the ground point: the rail under the middle of the carriage
PIVOT = (76, 30)            # the pin the boom hangs from, in body space (the game draws the boom from here)
APEX = (76, 5)              # the head of the mast, in frame space (the game hangs the stays from here)

PAL = build_palette({
    BRASS: '#dba42a',       # safety yellow
    RUST: '#8f4826',
    LEATHER: '#74391f',     # rust streaks
    DARK: '#37343e',        # black steel, hazard black
    STEEL: '#8b919b',
    DENIM: '#2f3d52',       # glass
    STONE: '#8a8580',       # smoke, concrete
    RED: '#d63e2b',
    WOOD: '#96683c',
    BLUE: '#8fd0ea',        # live current
})

YEL = BRASS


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


def rotated(src, cx, cy, deg, dx=0, dy=0):
    """A copy turned clockwise about (cx, cy) and then moved."""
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


def plate(b, x0, y0, x1, y1, ramp=YEL, base=3):
    """A flat painted panel: lit on the top and left edge, dark on the others."""
    b.rect(x0, y0, x1, y1, ramp, base)
    b.hline(x0, x1, y0, ramp, base + 1)
    b.vline(x0, y0, y1, ramp, base + 1)
    b.hline(x0, x1, y1, ramp, base - 1)
    b.vline(x1, y0, y1, ramp, base - 1)


def rust(b, x0, y0, x1, y1, seed, amount=1.0, ramps=(YEL,)):
    """Paint gone to rust: blooms that gather low and at the edges, each with
    a run of brown under it, and chips where the steel shows."""
    rnd = random.Random(seed)
    area = max(1, (x1 - x0) * (y1 - y0))
    for _ in range(int(area / 46 * amount) + 1):
        # low and near the sides more often than high in the middle
        x = rnd.randint(x0, x1)
        y = int(y0 + (y1 - y0) * (1 - rnd.random() ** 1.8))
        r = rnd.choice((1, 1, 2, 2, 3))
        for dy in range(-r, r + 1):
            for dx in range(-r - 1, r + 2):
                if dx * dx * 0.6 + dy * dy > r * r + rnd.random() * 1.5:
                    continue
                g = b.get(x + dx, y + dy)
                if g and g[0] in ramps and x0 <= x + dx <= x1 and y0 <= y + dy <= y1:
                    edge = dx * dx * 0.6 + dy * dy > r * r * 0.45
                    b.px(x + dx, y + dy, RUST, 3 if edge else 2)
                    if dy == -r and not edge:
                        b.px(x + dx, y + dy, RUST, 4)
        # the run under it
        L = rnd.randint(2, 6) if rnd.random() < 0.55 else 0
        for t in range(L):
            g = b.get(x, y + r + 1 + t)
            if g and g[0] in ramps and y + r + 1 + t <= y1:
                b.px(x, y + r + 1 + t, LEATHER if t < L - 1 else RUST, 3 if t < L - 1 else 4)
    for _ in range(int(area / 90 * amount) + 1):
        x, y = rnd.randint(x0, x1), rnd.randint(y0, y1)
        g = b.get(x, y)
        if g and g[0] in ramps:
            b.px(x, y, STEEL, 3)
            g2 = b.get(x, y + 1)
            if g2 and g2[0] in ramps:
                b.px(x, y + 1, DARK, 3)


def hazard(b, x0, y0, x1, y1, phase=0, seed=0, wear=0.12):
    """Black and yellow diagonal stripes, worn."""
    rnd = random.Random(seed)
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            k = ((x + (y1 - y) + phase) // 4) % 2
            if k == 0:
                s = 4 if y == y0 else (2 if y == y1 else 3)
                b.px(x, y, YEL, s)
            else:
                b.px(x, y, DARK, 3 if y == y0 else 2)
            if rnd.random() < wear:
                b.px(x, y, RUST, 3 if k == 0 else 2)


def rivet_row(b, x0, x1, y, step=6):
    for x in range(x0, x1 + 1, step):
        g = b.get(x, y)
        if g:
            b.px(x, y, g[0], min(5, g[1] + 1))
            g2 = b.get(x, y + 1)
            if g2 and g2[0] != DARK:
                b.px(x, y + 1, g2[0], max(1, g2[1] - 1))


def rail_wheel(b, cx, cy, turn):
    """A flanged rail wheel, seen from the front quarter."""
    b.ellipse(cx, cy, 5, 5, DARK, 2)
    b.ellipse(cx, cy, 4, 4, STEEL, 2)
    b.ellipse(cx - 0.5, cy - 0.5, 3, 3, STEEL, 3)
    for k in range(3):
        a = turn * 0.5 + k * math.tau / 3
        b.line(cx, cy, cx + math.cos(a) * 3, cy + math.sin(a) * 3, DARK, 3)
    b.ellipse(cx, cy, 1.2, 1.2, STEEL, 5)
    b.px(cx - 2, cy - 3, STEEL, 5)
    b.px(cx - 3, cy - 2, STEEL, 4)
    # the flange bites below the rail head
    b.hline(cx - 3, cx + 3, cy + 5, DARK, 1)


def smoke_puffs(b, x, y, f, heavy=False, ramp=STONE):
    """Exhaust rising off a stack: puffs that climb, swell and thin."""
    n = 3
    for k in range(n):
        ph = (f + k * 4.0 / n) % 4
        yy = y - 2 - ph * (3.0 if heavy else 2.4)
        xx = x + ph * 0.9 + (k % 2)
        r = (1.6 if not heavy else 2.2) + ph * (0.55 if heavy else 0.4)
        if yy - r < 0:
            continue
        b.ellipse(xx, yy, r, r * 0.85, ramp, 2 if ph < 1 else (3 if ph < 2.5 else 4))
        b.px(xx - r * 0.5, yy - r * 0.5, ramp, 4 if ph < 2.5 else 5)
        if ph >= 3 and not heavy:
            b.erase(int(xx), int(yy))


def mast():
    """The A-frame over the boom foot: two lattice legs to a sheave at the
    head. The stays that hold the boom up run from here (the game draws them)."""
    b = Buf(FW, FH)
    ax, ay = APEX
    feet = ((63, 34), (89, 34))
    for (fx, fy) in feet:
        thick(b, fx, fy, ax + (-2 if fx < ax else 2), ay + 3, YEL, 3, 2)
        b.line(fx, fy, ax + (-2 if fx < ax else 2), ay + 3, YEL, 4 if fx < ax else 2)
    # lattice
    for k, y in enumerate((28, 21, 14)):
        t = (34 - y) / 29.0
        x0 = 63 + (ax - 2 - 63) * t
        x1 = 89 + (ax + 2 - 89) * t
        b.hline(int(x0) + 1, int(x1), y, YEL, 2)
        t2 = (34 - (y - 7)) / 29.0
        nx0 = 63 + (ax - 2 - 63) * t2
        nx1 = 89 + (ax + 2 - 89) * t2
        if k % 2 == 0:
            b.line(int(x0) + 1, y, int(nx1), y - 7, DARK, 3)
        else:
            b.line(int(x1), y, int(nx0) + 1, y - 7, DARK, 3)
    for (x, y) in ((66, 30), (84, 25), (70, 20), (80, 12)):
        b.px(x, y, RUST, 3)
    # the head sheave
    b.ellipse(ax, ay, 3.4, 3.4, DARK, 2)
    b.ellipse(ax, ay, 2.4, 2.4, STEEL, 3)
    b.px(ax - 1, ay - 1, STEEL, 5)
    b.px(ax, ay, DARK, 2)
    # foot plates
    for (fx, fy) in feet:
        b.rect(fx - 2, fy, fx + 2, fy + 1, DARK, 3)
        b.hline(fx - 2, fx + 2, fy, STEEL, 4)
    b.outline()
    return b


# --------------------------------------------------------------- the cab, part by part

LAMP = (36, 53)


def lamp(b, mode, seed=0):
    cx, cy = LAMP
    # hood over the lamp: a heavy brow
    b.ellipse(cx, cy, 10.4, 10.4, DARK, 2)
    b.ellipse(cx, cy, 9.2, 9.2, STEEL, 3)
    for d in range(0, 360, 6):
        a = math.radians(d)
        x, y = cx + math.cos(a) * 9, cy + math.sin(a) * 9
        s = 5 if 180 < d < 290 else (2 if 20 < d < 130 else 3)
        b.px(x, y, STEEL, s)
    # the brow, over the top third of the rim
    for d in range(200, 341, 4):
        a = math.radians(d)
        for t in (10.4, 11.4):
            b.px(cx + math.cos(a) * t, cy + math.sin(a) * t - 0.5, DARK, 3 if t > 11 else 2)
    for d in range(215, 326, 5):
        a = math.radians(d)
        b.px(cx + math.cos(a) * 12.2, cy + math.sin(a) * 12.2 - 0.5, DARK, 4)
    b.ellipse(cx, cy, 7.4, 7.4, DARK, 1)
    if mode == 'off':
        b.ellipse(cx, cy, 6.4, 6.4, DENIM, 2)
        b.ellipse(cx - 1, cy - 1, 4, 4, DENIM, 3)
        b.px(cx - 3, cy - 3, DENIM, 5)
        b.px(cx - 2, cy - 4, DENIM, 4)
    elif mode == 'dim':
        b.ellipse(cx, cy, 6.4, 6.4, DENIM, 2)
        b.ellipse(cx, cy, 3.2 if seed % 2 == 0 else 2.2, 3.2 if seed % 2 == 0 else 2.2, BONE, 2)
        b.px(cx, cy, BONE, 4 if seed % 2 == 0 else 3)
        b.px(cx - 3, cy - 3, DENIM, 4)
    elif mode == 'burst':
        b.ellipse(cx, cy, 6.4, 6.4, INK, 1)
        for (dx, dy, s) in ((-5, -2, 4), (-4, 3, 3), (3, -5, 4), (5, 1, 3), (1, 5, 3), (-2, -5, 3)):
            b.px(cx + dx, cy + dy, DENIM, s)
        b.line(cx - 2, cy - 1, cx + 1, cy + 2, RUST, 3)
        b.px(cx + 2, cy + 3, BRASS, 4)
        b.px(cx - 1, cy, STEEL, 4)
    else:
        red = mode.startswith('red')
        flare = mode.endswith('flare')
        ring, mid, core = ((RED, 2), (RED, 4), (EMBER, 5)) if red else ((BONE, 2), (BONE, 4), (EYEWHITE, 5))
        b.ellipse(cx, cy, 6.4, 6.4, *ring)
        b.ellipse(cx, cy, 5.2, 5.2, *mid)
        b.ellipse(cx, cy, 4.2 if flare else 3.2, 4.2 if flare else 3.2, *core)
        if red:
            b.ellipse(cx, cy, 1.4 if not flare else 2.2, 1.4 if not flare else 2.2, EYEWHITE, 5)
        # the reflector's ribs
        for d in (40, 130, 220, 310):
            a = math.radians(d + (seed % 2) * 45)
            b.px(cx + math.cos(a) * 5.4, cy + math.sin(a) * 5.4, ring[0], 3)
        if flare:
            for d in range(0, 360, 45):
                a = math.radians(d)
                for t in (12, 13, 14, 15):
                    if d % 90 == 0 or t < 14:
                        b.px(cx + math.cos(a) * t, cy + math.sin(a) * t, EYEWHITE, 5)
def beacon(b, x, y, state, red):
    """A turning warning light on the cabin roof. state: 0 dark, 1 lit left, 2 lit right, 3 full."""
    b.rect(x - 2, y + 4, x + 3, y + 5, DARK, 3)
    b.hline(x - 2, x + 3, y + 4, STEEL, 4)
    ramp = RED if red else EMBER
    b.rect(x - 1, y, x + 2, y + 3, ramp, 2 if state == 0 else 3)
    b.hline(x, x + 1, y - 1, ramp, 2 if state == 0 else 4)
    if state == 0:
        b.px(x - 1, y, ramp, 3)
    elif state == 1:
        b.rect(x - 1, y, x, y + 2, ramp, 5)
        b.px(x - 1, y, EYEWHITE, 5)
    elif state == 2:
        b.rect(x + 1, y, x + 2, y + 2, ramp, 5)
        b.px(x + 2, y, EYEWHITE, 5)
    else:
        b.rect(x - 1, y, x + 2, y + 3, ramp, 5)
        b.rect(x, y, x + 1, y + 1, EYEWHITE, 5)


def horn(b, x, y, n, loud):
    """A klaxon lying on the cabin roof, bell to the right. n is its length."""
    for t in range(n):
        h = 1 + (t * 3) // n
        b.vline(x + t, y - h, y + h, BRASS, 3 if t < n - 1 else 2)
        b.px(x + t, y - h, BRASS, 5 if t % 2 == 0 else 4)
        b.px(x + t, y + h, BRASS, 2)
    b.vline(x + n, y - 3, y + 3, BRASS, 4)
    b.vline(x + n + 1, y - 2, y + 2, DARK, 1)
    b.rect(x - 2, y - 1, x - 1, y + 1, DARK, 3)
    if loud:
        for k in (3, 6):
            for dy in range(-k // 2 - 1, k // 2 + 2):
                b.px(x + n + k - (1 if abs(dy) > k // 2 else 0), y + dy, EYEWHITE, 5)


def house(st):
    """The machinery house: the long yellow box everything else sits on."""
    b = Buf(FW, BH)
    seed = 7
    # counterweight slab riding at the back of the roof, chevroned
    plate(b, 60, 10, 95, 20, DARK, 3)
    b.hline(60, 95, 10, STEEL, 3)
    b.hline(60, 95, 11, DARK, 4)
    for x in range(62, 92, 8):
        b.line(x, 19, x + 3, 14, YEL, 3)
        b.line(x + 3, 14, x + 6, 19, YEL, 2)
    b.px(70, 17, RUST, 3)
    b.px(86, 16, RUST, 3)
    # roof: the lit top face, seen from above
    plate(b, 10, 20, 95, 29, YEL, 4)
    b.hline(10, 95, 20, YEL, 5)
    b.hline(10, 95, 29, YEL, 2)
    for x in range(62, 94, 5):                       # tread plate ribbing
        b.vline(x, 22, 27, YEL, 3)
    rust(b, 11, 21, 94, 28, 3, 0.8)
    # front wall
    plate(b, 12, 30, 93, 70, YEL, 3)
    for x in (60, 90):
        b.vline(x, 31, 69, YEL, 2)
        b.vline(x + 1, 31, 69, YEL, 4)
    b.hline(13, 92, 50, YEL, 2)
    b.hline(13, 92, 51, YEL, 4)
    rivet_row(b, 15, 92, 32)
    rivet_row(b, 15, 92, 67)
    rust(b, 13, 31, 92, 69, seed, 1.1)
    # the right flank is in shadow
    for y in range(30, 71):
        for x in range(90, 94):
            g = b.get(x, y)
            if g and g[1] > 1:
                b.px(x, y, g[0], g[1] - 1)
    return b


def boom_bay(b, st):
    """Right of the cabin: the open bay where the boom is pinned, and the winch under it."""
    # the opening
    b.rect(62, 31, 89, 65, DARK, 1)
    b.hline(62, 89, 31, INK, 1)
    b.vline(62, 31, 65, INK, 1)
    b.vline(89, 32, 65, DARK, 2)
    b.hline(63, 89, 65, DARK, 3)
    # winch drum: a fat spool of cable
    ph = int(st.get('drum', 0))
    blur = st.get('drumblur', False)
    b.rect(65, 47, 86, 61, STEEL, 2)
    for x in range(66, 86):
        k = (x + ph) % 4
        s = (4, 3, 2, 3)[k] if not blur else (3 if (x + ph) % 2 else 4)
        b.vline(x, 48, 60, STEEL, s)
    b.hline(66, 85, 48, STEEL, 5 if not blur else 4)
    b.hline(66, 85, 60, DARK, 3)
    b.hline(66, 85, 61, DARK, 2)
    for x in (64, 87):                               # the cheeks of the drum
        b.rect(x, 45, x + 1, 63, DARK, 3)
        b.vline(x, 45, 63, STEEL, 3)
        b.px(x, 45, STEEL, 5)
    b.px(75 + (ph % 3), 54, BRASS, 4)               # a brass grease cap coming round
    # the A-frame and its pin
    for (x0, x1) in ((66, 70), (82, 86)):
        poly(b, [(x0, 46), (x0 + 1, 27), (x1, 27), (x1 + (1 if x0 > 70 else -1) * 0, 46)], YEL, 3)
        b.vline(x0, 28, 45, YEL, 4)
        b.vline(x1, 28, 45, YEL, 2)
        b.px(x0 + 2, 36, RUST, 3)
        b.px(x0 + 2, 37, LEATHER, 3)
        b.px(x0 + 1, 42, RUST, 2)
    b.rect(66, 28, 86, 32, STEEL, 3)
    b.hline(66, 86, 28, STEEL, 5)
    b.hline(66, 86, 32, DARK, 3)
    px, py = PIVOT
    b.ellipse(px, py, 3.2, 3.2, DARK, 2)
    b.ellipse(px, py, 2.2, 2.2, STEEL, 4)
    b.px(px - 1, py - 1, STEEL, 5)
    # the fall of the cable from the pin to the drum
    b.vline(px, py + 4, 47, DARK, 3)
    b.vline(px + 1, py + 4, 47, STEEL, 3 if ph % 2 == 0 else 4)


def shard(b, x, y, h, lean, w=2):
    """One blade of rootglass standing on (x, y)."""
    for t in range(h):
        ww = max(1, int(round(w * (1 - t / h) + 0.4)))
        xx = x + int(round(lean * t / h))
        for k in range(ww):
            b.px(xx + k, y - t, PORTAL, 5 if (k == 0 and t > 0) or t >= h - 2 else (3 if k < ww - 1 else 2))
    b.px(x + int(round(lean)), y - h, EYEWHITE, 5)


def cabin(st):
    """The operator's cabin: stands proud of the house on the left, and wears the lamp."""
    b = Buf(FW, BH)
    mode = st.get('lamp', 'white')
    # roof: a lit top face with a hatch, and the slab's front edge
    plate(b, 12, 15, 59, 23, YEL, 4)
    b.hline(12, 59, 15, YEL, 5)
    b.rect(12, 24, 59, 25, YEL, 2)
    b.hline(12, 59, 26, DARK, 2)
    rust(b, 13, 16, 58, 23, 21, 0.9)
    # walls
    plate(b, 14, 27, 57, 70, YEL, 3)
    b.vline(57, 27, 70, YEL, 1)
    b.vline(56, 28, 70, YEL, 2)
    # windows: a pair that do not match
    for (x0, y0, x1, y1) in ((17, 29, 33, 39), (37, 29, 54, 37)):
        b.rect(x0 - 1, y0 - 1, x1 + 1, y1 + 1, DARK, 2)
        b.rect(x0, y0, x1, y1, DENIM, 2)
        b.hline(x0, x1, y0, DENIM, 1)
        b.line(x0 + 8, y1 - 1, x0 + 13, y0 + 1, DENIM, 4)
        b.line(x0 + 11, y1 - 1, x0 + 15, y0 + 2, DENIM, 3)
        b.px(x0 - 1, y0 - 1, STEEL, 4)
    # the right pane is cracked through
    b.line(46, 29, 49, 33, INK, 1)
    b.line(49, 33, 47, 37, INK, 1)
    b.line(49, 33, 53, 34, INK, 1)
    b.px(50, 32, DENIM, 5)
    # panel lines, rust
    b.hline(15, 56, 41, YEL, 2)
    b.hline(15, 56, 42, YEL, 4)
    rivet_row(b, 17, 55, 67, 6)
    rust(b, 15, 43, 56, 69, 13, 1.0)
    # a louvred vent beside the lamp
    for y in range(47, 62, 3):
        b.hline(50, 55, y, DARK, 2)
        b.hline(50, 55, y + 1, YEL, 4)
    # the yard number, stencilled and half gone
    for (x, y) in ((17, 63), (18, 62), (19, 62), (20, 63), (20, 64), (19, 65), (18, 65), (17, 64), (20, 65), (20, 66), (19, 67), (18, 67)):
        b.px(x, y, DARK, 2)
    # rootglass has grown where the driver sat, and out through the pane
    shard(b, 19, 39, 6, -1)
    shard(b, 22, 39, 12, 2, 3)
    shard(b, 26, 39, 8, 3)
    shard(b, 29, 39, 4, 1)
    # a seam of it down the corner post
    for k, (x, y) in enumerate(((15, 42), (15, 45), (16, 47), (15, 50), (16, 54), (15, 58), (16, 62), (15, 66))):
        b.px(x, y, PORTAL, 4 if k % 2 == 0 else 2)
    lamp(b, mode, st.get('seed', 0))
    return b


def carriage(st):
    """The skirt, the beam and four flanged wheels."""
    b = Buf(FW, BH)
    turn = st.get('wheel', 0)
    hazard(b, 10, 70, 95, 76, 0, 5, 0.07)
    b.hline(10, 95, 70, DARK, 2)
    # the beam
    b.rect(7, 77, 98, 82, DARK, 3)
    b.hline(7, 98, 77, STEEL, 3)
    b.hline(7, 98, 82, DARK, 1)
    for x in range(10, 98, 9):
        b.px(x, 79, STEEL, 4)
    # buffers at each end of the beam
    for (x, s) in ((4, 1), (99, -1)):
        b.rect(min(x, x + 2 * s), 77, max(x, x + 2 * s), 81, STEEL, 3)
        b.vline(x, 77, 81, STEEL, 4 if s > 0 else 2)
    # axle boxes with a leaf spring over each pair
    for (x0, x1) in ((14, 40), (64, 90)):
        b.hline(x0 + 2, x1 - 2, 83, DARK, 2)
        b.hline(x0 + 5, x1 - 5, 84, STEEL, 2)
    for cx in (18, 37, 67, 86):
        rail_wheel(b, cx, 84, turn + cx)
    if st.get('brake', False):
        rnd = random.Random(st.get('seed', 0) + 50)
        for cx in (18, 86):
            for _ in range(3):
                b.px(cx + rnd.randint(-7, 7), 88 - rnd.randint(0, 3), EMBER, 5)
            b.px(cx + rnd.randint(-5, 5), 89, EYEWHITE, 5)
    return b


def stack(b, x, f, heavy, dead=False):
    """Exhaust stack with a rain cap."""
    b.rect(x, 8, x + 3, 24, DARK, 3)
    b.vline(x, 8, 24, STEEL, 3)
    b.vline(x + 3, 8, 24, DARK, 2)
    b.rect(x - 1, 12, x + 4, 13, STEEL, 3)
    b.px(x - 1, 12, STEEL, 5)
    b.rect(x - 1, 6, x + 4, 7, DARK, 2)
    b.hline(x - 1, x + 4, 6, STEEL, 4)
    b.px(x + 1, 16, RUST, 3)
    b.px(x + 1, 17, LEATHER, 3)
    b.px(x + 2, 21, RUST, 2)


STACK_X = 49


def body(st, outlined=True):
    """Everything that rides on the springs, in body space."""
    f = st.get('f', 0)
    red = st.get('red', False)
    top = Buf(FW, BH)
    if st.get('stack', True):
        back = Buf(FW, BH)
        stack(back, STACK_X, f, st.get('heavy', False))
        if outlined:
            back.outline()
        top.blit(back)
    h = house(st)
    boom_bay(h, st)
    if outlined:
        h.outline()
    top.blit(h)
    c = cabin(st)
    beacon(c, 17, 9, st.get('beacon', 0), red)
    horn(c, 27 + (1 if st.get('horn', False) else 0), 19, 9, st.get('horn', False))
    if outlined:
        c.outline()
    top.blit(c)
    return top


def cab(st):
    """One whole frame of the cab from its pose numbers."""
    oy = st.get('oy', 0)
    dx = st.get('dx', 0)
    f = st.get('f', 0)
    out = Buf(FW, FH)
    cg = carriage(st)
    cg.outline()
    out.blit(cg, dy=TOP)
    out.blit(body(st), dx=dx, dy=TOP + oy)
    out.blit(mast(), dx=dx, dy=oy)
    # things that glow or drift, drawn last and without an outline
    if st.get('smoke', True):
        smoke_puffs(out, STACK_X + 2 + dx, TOP + 6 + oy, f, st.get('heavy', False))
    if st.get('steam', False):
        smoke_puffs(out, 76 + dx, TOP + 44 + oy, f + 1, True, STONE)
    sp = st.get('sparks', 0)
    if sp:
        rnd = random.Random(st.get('seed', 0) * 13 + 5)
        for _ in range(sp):
            x, y = rnd.randint(60, 90) + dx, TOP + rnd.randint(28, 64) + oy
            out.px(x, y, EYEWHITE, 5)
            out.px(x + rnd.choice((-1, 1)), y + rnd.choice((-1, 1)), EMBER, 5)
    return out


# --------------------------------------------------------------- animations

BASE_ANIMS = [
    ('idle', 4, 6, True),           # the engine ticking over
    ('move', 4, 10, True),          # trundling along the rail
    ('slam', 4, 10, False),         # the winch lets go: the claw is coming down
    ('winch', 4, 10, True),         # hauling the claw (or a crate) up
    ('sweep', 4, 8, True),          # beacon and horns: the boom is coming round
    ('hit', 2, 12, False),
    ('stun', 4, 6, True),           # jammed or broken: the lamp gutters
]
ANIMS = [('sleep', 1, 1, True), ('wake', 5, 7, False)] + BASE_ANIMS + [(n + '_r', c, f, l) for (n, c, f, l) in BASE_ANIMS] + [('death', 6, 4, False)]


def frame(anim, i):
    red = anim.endswith('_r')
    if red:
        anim = anim[:-2]
    on, flare = ('red', 'redflare') if red else ('white', 'flare')
    st = {'red': red, 'f': i, 'seed': i, 'lamp': on}
    if anim == 'sleep':
        st.update(lamp='off', smoke=False)
    elif anim == 'wake':
        st.update(lamp=['off', 'dim', 'off', 'dim', 'flare'][i], seed=i // 2, smoke=i >= 2, oy=[0, 0, 1, 0, 0][i], beacon=[0, 0, 1, 2, 3][i])
    elif anim == 'idle':
        st.update(oy=[0, 0, 1, 0][i], drum=0, beacon=3 if red and i % 2 == 0 else 0)
    elif anim == 'move':
        st.update(wheel=i * 1.6, dx=[0, 1, 0, -1][i], oy=[0, 1, 0, 1][i], drum=0, beacon=(1 if i < 2 else 2) if red else 0, brake=i == 3)
    elif anim == 'slam':
        st.update(lamp=[on, flare, flare, on][i], oy=[0, 1, 2, 1][i], drum=i * 2, drumblur=True, heavy=True, beacon=3 if red else [0, 3, 3, 0][i], sparks=[0, 2, 3, 1][i])
    elif anim == 'winch':
        st.update(oy=[0, 1, 0, 1][i], drum=i, heavy=True, beacon=(1 if i % 2 else 2) if red else 0)
    elif anim == 'sweep':
        st.update(lamp=[flare, on, flare, on][i], dx=[0, 1, 1, 0][i], beacon=[1, 3, 2, 3][i], horn=i % 2 == 0, drum=0, heavy=i % 2 == 1)
    elif anim == 'hit':
        st.update(lamp='dim' if i == 0 else on, dx=[1, 0][i], oy=[1, 0][i], sparks=2 if i == 0 else 0)
    elif anim == 'stun':
        st.update(lamp='dim', oy=1, steam=True, sparks=[2, 0, 3, 1][i], smoke=False, beacon=0, drum=1)
    elif anim == 'death':
        return death_frame(i)
    return cab(st)


def dead_cab(tilt, drop, stack_on=True, seed=0, mast_deg=0):
    """The cab off its springs: the house leaning, the lamp out, the mast folding."""
    st = {'lamp': 'burst', 'smoke': False, 'seed': seed, 'f': 0, 'beacon': 0, 'drum': 2, 'stack': stack_on}
    top = Buf(FW, FH)
    top.blit(body(st, outlined=False), dy=TOP)
    if tilt:
        top = rotated(top, 20, TOP + 74, tilt, 0, drop)
    elif drop:
        top = top.shifted(0, drop)
    top.outline()
    b = Buf(FW, FH)
    cg = carriage({'wheel': 3})
    cg.outline()
    b.blit(cg, dy=TOP)
    b.blit(top)
    m = mast()
    if mast_deg:
        m2 = Buf(FW, FH)
        m2.blit(m)
        m = rotated(m2, 89, 34, mast_deg, 0, drop + 1)
    else:
        m = m.shifted(0, drop)
    b.blit(m)
    return b


def death_frame(i):
    if i == 0:
        return cab({'lamp': 'flare', 'f': 0, 'seed': 3, 'sparks': 5, 'beacon': 3, 'heavy': True, 'oy': 1})
    if i == 1:
        b = cab({'lamp': 'burst', 'f': 1, 'seed': 4, 'sparks': 6, 'beacon': 0, 'heavy': True, 'oy': 2, 'steam': True})
        cx, cy = LAMP[0], LAMP[1] + TOP
        for d in range(0, 360, 40):
            a = math.radians(d + 10)
            b.px(cx + math.cos(a) * 12, cy + 2 + math.sin(a) * 12, EYEWHITE, 5)
            b.px(cx + math.cos(a) * 15, cy + 2 + math.sin(a) * 15, BONE, 4)
        return b
    tilt = [0, 0, 2, 4, 6, 6][i]
    drop = [0, 0, 2, 3, 4, 4][i]
    b = dead_cab(tilt, drop, stack_on=i < 4, seed=i, mast_deg=[0, 0, 14, 38, 66, 74][i])
    if i >= 4:
        fallen_stack(b)
    if i < 5:
        smoke_puffs(b, 60, TOP + 26 + drop, i, True)
        smoke_puffs(b, 80, TOP + 40 + drop, i + 2, True)
        rnd = random.Random(i * 5)
        for _ in range(7 - i):
            b.px(rnd.randint(18, 90), TOP + rnd.randint(24, 70), EYEWHITE if rnd.random() < 0.5 else EMBER, 5)
    else:
        smoke_puffs(b, 62, TOP + 28 + drop, 1, False)
    return b


def fallen_stack(b):
    """The exhaust stack, come off and lying across the carriage end."""
    s = Buf(FW, FH)
    y = TOP + 84
    s.rect(2, y, 19, y + 3, DARK, 3)
    s.hline(2, 19, y, STEEL, 3)
    s.hline(2, 19, y + 3, DARK, 2)
    s.rect(10, y - 1, 11, y + 4, STEEL, 3)
    s.rect(2, y - 1, 3, y + 4, DARK, 2)
    s.px(14, y + 1, RUST, 3)
    s.outline()
    b.blit(s)


# --------------------------------------------------------------- the claw

CW, CH = 48, 50
COX, COY = 24, 45           # the ground point under the closed tips
CCX = 24


def talon(side, spread, far=False):
    """One of the two side talons: a heavy curved tine from the hub out and
    down to a point. spread 0 = shut, 1 = wide open."""
    b = Buf(CW, CH)
    sx = side
    p = (CCX + sx * 5, 19)
    e = (CCX + sx * (12 + 9 * spread), 27 - 5 * spread)
    t = (CCX + sx * (1 + 19 * spread), 44 - 3 * spread)
    c = (e[0] + sx * 4, e[1] + 3)                    # pull the curve outward at the elbow
    n = 46
    pts = []
    for i in range(n + 1):
        u = i / n
        if u < 0.5:
            v = u * 2
            x = p[0] * (1 - v) ** 2 + (p[0] + sx * (6 + 5 * spread)) * 2 * v * (1 - v) + e[0] * v * v
            y = p[1] * (1 - v) ** 2 + (p[1] - 1) * 2 * v * (1 - v) + e[1] * v * v
        else:
            v = (u - 0.5) * 2
            x = e[0] * (1 - v) ** 2 + c[0] * 2 * v * (1 - v) + t[0] * v * v
            y = e[1] * (1 - v) ** 2 + (c[1] + 6) * 2 * v * (1 - v) + t[1] * v * v
        w = 3.1 if u < 0.55 else 3.1 - (u - 0.55) / 0.45 * 2.5
        pts.append((x, y, w, u))
    for (x, y, w, u) in pts:
        b.ellipse(x, y, w, w, DARK, 3)
    b.shade_dir()
    # worn steel along the outer edge, bright at the point
    for (x, y, w, u) in pts[::2]:
        ox = x + sx * (w - 0.6)
        g = b.get(int(round(ox)), int(round(y)))
        if g and u > 0.25:
            b.px(ox, y, STEEL, 4 if sx < 0 else 3)
    b.px(t[0], t[1], STEEL, 5)
    b.px(t[0], t[1] - 1, STEEL, 5)
    b.px(t[0] - sx, t[1] - 2, STEEL, 4)
    # what is left of the paint on the upper arm
    for (x, y, w, u) in pts[2:16:2]:
        b.px(x, y - 1, YEL, 3 if sx < 0 else 2)
        b.px(x + sx, y - 1, YEL, 4 if sx < 0 else 3)
    for (x, y, w, u) in pts[9:14:2]:
        b.px(x, y, RUST, 3)
    # the knuckle pin
    b.ellipse(e[0], e[1], 1.3, 1.3, STEEL, 4)
    b.px(e[0], e[1], STEEL, 5)
    if far:
        for yy in range(CH):
            for xx in range(CW):
                g = b.get(xx, yy)
                if g and g[1] > 1:
                    b.px(xx, yy, g[0], g[1] - 1)
    b.outline()
    return b, e, t


def claw(spread, live=None, lodged=False):
    """The whole claw hanging from its swivel."""
    b = Buf(CW, CH)
    # back tine: seen end on, behind the hub; it lifts as the claw opens
    back = Buf(CW, CH)
    by = 36 - 8 * spread
    poly(back, [(CCX - 3, 20), (CCX + 3, 20), (CCX + 1, by), (CCX - 1, by)], DARK, 2)
    back.outline()
    b.blit(back)
    tl, el, tipl = talon(-1, spread)
    tr, er, tipr = talon(1, spread)
    b.blit(tr)
    b.blit(tl)
    # hub: the yellow housing with its black band
    hub = Buf(CW, CH)
    hub.rect(CCX - 7, 12, CCX + 7, 21, YEL, 3)
    for (x, y) in ((CCX - 7, 12), (CCX + 7, 12), (CCX - 7, 21), (CCX + 7, 21)):
        hub.erase(x, y)
    hub.hline(CCX - 6, CCX + 6, 12, YEL, 5)
    hub.vline(CCX - 7, 13, 20, YEL, 4)
    hub.vline(CCX + 7, 13, 20, YEL, 2)
    hazard(hub, CCX - 6, 17, CCX + 6, 20, 1, 9, 0.05)
    hub.hline(CCX - 6, CCX + 6, 21, DARK, 2)
    hub.px(CCX - 4, 14, RUST, 3)
    hub.px(CCX - 3, 14, RUST, 2)
    hub.px(CCX + 3, 15, RUST, 3)
    hub.px(CCX, 14, STEEL, 5)
    hub.px(CCX, 15, DARK, 3)
    # swivel and shackle
    hub.rect(CCX - 3, 6, CCX + 3, 11, STEEL, 3)
    hub.hline(CCX - 3, CCX + 3, 6, STEEL, 5)
    hub.vline(CCX + 3, 7, 11, STEEL, 2)
    hub.hline(CCX - 3, CCX + 3, 9, DARK, 3)
    hub.rect(CCX - 1, 2, CCX + 1, 5, DARK, 3)
    hub.px(CCX, 3, INK, 1)
    hub.px(CCX - 1, 2, STEEL, 4)
    hub.outline()
    # rams from the hub to each knuckle
    for (e, sx) in ((el, -1), (er, 1)):
        b.line(CCX + sx * 6, 15, e[0], e[1] - 2, STEEL, 4 if sx < 0 else 3)
        b.line(CCX + sx * 6, 16, e[0], e[1] - 1, DARK, 2)
    b.blit(hub)
    # front tine: comes toward the viewer as the claw opens
    front = Buf(CW, CH)
    fy = 41 + 4 * spread
    wdt = 2 + int(round(spread * 1.2))
    poly(front, [(CCX - wdt - 1, 22), (CCX + wdt + 1, 22), (CCX + 1, fy), (CCX - 1, fy)], DARK, 3)
    for y in range(22, int(fy) + 1):
        g = front.get(CCX - wdt, y) or front.get(CCX - 1, y)
        front.px(CCX - (wdt * (fy - y) / (fy - 22.0)) - 0.2, y, DARK, 4)
        if y > fy - 6:
            front.px(CCX, y, STEEL, 4)
    front.px(CCX, fy, STEEL, 5)
    front.px(CCX, fy - 1, STEEL, 5)
    front.hline(CCX - wdt, CCX + wdt, 23, YEL, 3)
    front.px(CCX - 1, 26, RUST, 3)
    front.outline()
    b.blit(front)
    if lodged:
        # driven in: the tips are under the yard, and it has thrown up what it broke
        low = Buf(CW, CH)
        low.blit(b, dy=6)
        for y in range(43, CH):
            for x in range(CW):
                low.erase(x, y)
        b = low
        rub = Buf(CW, CH)
        rnd = random.Random(31)
        for (x, y, w, h, s) in ((7, 43, 6, 3, 3), (14, 44, 5, 3, 4), (20, 42, 4, 3, 3), (27, 44, 6, 3, 4), (33, 42, 5, 4, 3), (38, 44, 5, 2, 2), (11, 41, 3, 2, 4), (30, 41, 3, 2, 3)):
            rub.rect(x, y, x + w - 1, y + h - 1, STONE, s)
            rub.hline(x, x + w - 2, y, STONE, min(5, s + 1))
            rub.px(x + w - 1, y + h - 1, STONE, max(1, s - 1))
        rub.outline()
        b.blit(rub)
    if live is not None:
        f = live
        # current: it crawls the tines and jumps the gap between the points
        tips = [(tipl[0], tipl[1]), (CCX, fy), (tipr[0], tipr[1])]
        if lodged:
            tips = [(11, 40), (CCX, 38), (37, 40)]
        zig(b, [tips[f % 3], ((tips[f % 3][0] + tips[(f + 1) % 3][0]) / 2, tips[f % 3][1] - 5 + (f % 2) * 3), tips[(f + 1) % 3]], f * 3 + 1)
        zig(b, [(CCX + (-6 if f % 2 else 6), 16), (el if f % 2 else er)], f * 5 + 2, 1)
        for k, (x, y) in enumerate(tips):
            if (k + f) % 2 == 0:
                b.px(x, y, EYEWHITE, 5)
                b.px(x + 1, y - 1, BLUE, 4)
                b.px(x - 1, y + 1, BLUE, 4)
        b.px(CCX - 7 + (f * 5) % 14, 12 + (f * 3) % 8, EYEWHITE, 5)
    return b


def zig(b, pts, seed, jag=2):
    """A jagged arc of current through the points."""
    rnd = random.Random(seed)
    path = [pts[0]]
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(1, int(math.hypot(x1 - x0, y1 - y0) // 4))
        for k in range(1, n + 1):
            u = k / n
            j = 0 if k == n else rnd.randint(-jag, jag)
            nx, ny = -(y1 - y0), (x1 - x0)
            ln = math.hypot(nx, ny) or 1
            path.append((x0 + (x1 - x0) * u + nx / ln * j, y0 + (y1 - y0) * u + ny / ln * j))
    for (x0, y0), (x1, y1) in zip(path, path[1:]):
        b.line(x0, y0, x1, y1, BLUE, 4)
    for k, (x, y) in enumerate(path):
        if k % 2 == 0:
            b.px(x, y, EYEWHITE, 5)


def claw_frames():
    out = [claw(1.0), claw(0.5), claw(0.0), claw(0.3, lodged=True)]
    out += [claw(1.0, live=0), claw(0.5, live=1), claw(0.0, live=2), claw(0.3, live=3, lodged=True)]
    return out


SW, SH = 60, 50
SOX, SOY = 30, 45


def claw_side(live=None, heap=False):
    """The claw on its side: dragged at the end of the lowered boom, or lying
    where it fell with its cable in a heap. The shackle is to the right."""
    big = Buf(80, 80)
    big.blit(claw(0.7, live=live), dx=16, dy=15)
    r = rotated(big, 40, 40, 82)
    # find it, and set it down with its lowest point on the ground line
    ys = [y for y in range(80) for x in range(80) if r.filled(x, y)]
    xs = [x for y in range(80) for x in range(80) if r.filled(x, y)]
    out = Buf(SW, SH)
    out.blit(r, dx=SOX - (min(xs) + max(xs)) // 2, dy=SOY - max(ys))
    if heap:
        cab_ = Buf(SW, SH)
        for k, (x, y) in enumerate(((3, 36), (4, 37), (5, 39), (7, 40), (9, 39), (10, 37), (8, 36), (6, 37), (7, 42), (9, 43), (11, 42), (12, 40), (13, 38))):
            cab_.px(x + 43, y - 6, STEEL if k % 2 else DARK, 4 if k % 2 else 3)
        cab_.outline()
        out.blit(cab_)
    return out


def sheave():
    """The block at the tip of the boom the cable runs over."""
    b = Buf(14, 14)
    b.rect(2, 2, 11, 9, YEL, 3)
    b.hline(2, 11, 2, YEL, 5)
    b.vline(11, 3, 9, YEL, 2)
    b.hline(2, 11, 9, YEL, 2)
    b.ellipse(6.5, 6.5, 3.2, 3.2, DARK, 2)
    b.ellipse(6.5, 6.5, 2.2, 2.2, STEEL, 3)
    b.px(6, 6, STEEL, 5)
    b.px(7, 7, DARK, 2)
    b.px(3, 8, RUST, 3)
    b.px(10, 3, RUST, 3)
    b.rect(6, 10, 7, 12, DARK, 3)
    b.outline()
    return b


# --------------------------------------------------------------- crates

KW, KH = 30, 32
KOX, KOY = 15, 28


def crate(kind=0, crack=0):
    """A yard crate, big enough to hide behind. kind 0 is bare boards with
    steel straps, kind 1 is banded in the yard's yellow."""
    b = Buf(KW, KH)
    x0, x1 = 2, 27
    top0, top1 = 3, 11                              # the lid, seen from above
    f0, f1 = 13, 28                                 # the front
    # lid: pale boards running back, a darker rim
    b.rect(x0, top0, x1, top1, WOOD, 5)
    for x in range(x0 + 4, x1, 5):
        b.vline(x, top0 + 1, top1 - 1, WOOD, 4)
    b.hline(x0, x1, top0, WOOD, 4)
    b.vline(x0, top0, top1, WOOD, 4)
    b.vline(x1, top0, top1, WOOD, 4)
    b.hline(x0, x1, top1, WOOD, 3)
    b.hline(x0, x1, top1 + 1, WOOD, 1)             # the lip's shadow on the front
    # front: three courses of board
    b.rect(x0, f0, x1, f1, WOOD, 3)
    for y in (f0 + 5, f0 + 10):
        b.hline(x0, x1, y, WOOD, 1)
        b.hline(x0, x1, y + 1, WOOD, 4)
    b.hline(x0, x1, f1, WOOD, 2)
    rnd = random.Random(40 + kind)
    for _ in range(12):
        x, y = rnd.randint(x0 + 3, x1 - 3), rnd.randint(f0 + 1, f1 - 1)
        g = b.get(x, y)
        if g and g[1] == 3:
            b.px(x, y, WOOD, 2)
            b.px(x + 1, y, WOOD, 2)
    # corner posts
    for x in (x0, x1 - 2):
        b.rect(x, f0, x + 2, f1, WOOD, 4 if x == x0 else 2)
        b.vline(x + (2 if x == x0 else 0), f0, f1, WOOD, 1)
    if kind == 1:
        # banded in yellow, and a hazard flash on the lid
        for y in (f0 + 2, f1 - 3):
            b.hline(x0, x1, y, YEL, 4)
            b.hline(x0, x1, y + 1, YEL, 2)
        for x in range(x0 + 2, x1 - 1):
            if ((x + 1) // 3) % 2 == 0:
                b.vline(x, top0 + 3, top0 + 5, YEL, 4)
            else:
                b.vline(x, top0 + 3, top0 + 5, DARK, 3)
        b.px(x0 + 8, f0 + 2, RUST, 3)
        b.px(x1 - 6, f1 - 3, RUST, 3)
        b.px(x1 - 7, f1 - 3, RUST, 2)
    else:
        # steel straps over the lid and down the front
        for x in (x0 + 7, x1 - 8):
            b.vline(x, top0, f1, STEEL, 3)
            b.vline(x + 1, top0, f1, DARK, 3)
            b.vline(x, top0, top1, STEEL, 5)
            b.px(x, f0, STEEL, 5)
            b.px(x, f0 + 8, RUST, 3)
    # a stencil: this way up
    ax = 14
    for (dx, dy) in ((0, 0), (-1, 1), (0, 1), (1, 1), (-2, 2), (0, 2), (2, 2), (0, 3), (0, 4)):
        b.px(ax + dx, f0 + 6 + dy - (2 if kind == 1 else 0), DARK, 2)
    if crack:
        b.line(9, f0, 13, f0 + 7, INK, 1)
        b.line(13, f0 + 7, 11, f1, INK, 1)
        b.line(13, f0 + 7, 19, f0 + 10, INK, 1)
        b.line(12, top0 + 2, 11, top1, INK, 1)
    b.outline()
    return b


def plank(b, x, y, ang, L, s=3):
    """A broken board: three pixels wide, pale on its upper edge."""
    c, sn = math.cos(ang), math.sin(ang)
    x0, y0, x1, y1 = x - c * L / 2, y - sn * L / 2, x + c * L / 2, y + sn * L / 2
    thick(b, x0, y0, x1, y1, WOOD, s, 3)
    b.line(x0 - 1, y0 - 1, x1 - 1, y1 - 1, WOOD, min(5, s + 1))
    b.px(x1, y1, WOOD, 1)


def crate_break():
    """A crate coming apart: cracked, burst, falling, settled."""
    out = []
    W, H = 56, 46
    ox, oy = 28, 40
    boards = [(-1.0, -0.2, 0.5), (0.9, -0.5, -0.4), (-0.5, 0.8, 1.3), (0.6, 0.9, 0.2), (0.0, -1.0, 1.5), (-0.9, 0.5, -0.9), (1.0, 0.3, 0.9)]
    for f in range(4):
        b = Buf(W, H)
        rnd = random.Random(77)
        if f == 0:
            b.blit(crate(0, crack=1), dx=ox - KOX, dy=oy - KOY)
            out.append(b)
            continue
        pl = Buf(W, H)
        reach = [0, 11, 18, 20][f]
        lift = [0, 12, 7, 0][f]
        if f == 1:
            # the bottom boards still hold for a moment
            pl.rect(ox - 11, oy - 9, ox + 11, oy - 1, WOOD, 2)
            pl.hline(ox - 11, ox + 11, oy - 9, WOOD, 4)
            pl.rect(ox - 8, oy - 7, ox + 8, oy - 2, INK, 1)
            pl.hline(ox - 11, ox + 11, oy - 1, WOOD, 1)
        for k, (dx, dy, a) in enumerate(boards):
            x = ox + dx * reach
            y = oy - 8 + dy * reach * 0.45 - lift * (0.6 + 0.4 * ((k * 7) % 3) / 2.0)
            if f == 3:
                y = oy - 4 + dy * 5
            plank(pl, x, y, a + f * (0.5 if k % 2 else -0.4), 8 + (k % 3) * 2, 2 + k % 3)
        if f >= 2:
            pl.px(ox + 3, oy - 3, STEEL, 4)
            pl.px(ox - 7, oy - 5, STEEL, 3)
            pl.px(ox - 6, oy - 5, STEEL, 5)
        pl.outline()
        b.blit(pl)
        # dust and splinters
        for k in range([0, 12, 8, 2][f]):
            a = rnd.random() * math.tau
            d = [0, 15, 21, 22][f] * (0.5 + 0.5 * rnd.random())
            b.px(ox + math.cos(a) * d, oy - 10 + math.sin(a) * d * 0.6 - [0, 6, 3, 0][f], BONE if k % 2 else STRAW, 4)
        out.append(b)
    return out, (ox, oy)


# --------------------------------------------------------------- the dock

XW, XH = 48, 56


def container(seed, rooted=False, crates_on_top=False):
    """One shipping box of the wall behind the rail, doors to the yard. It is
    drawn in the BURLAP ramp so each can be given its own paint."""
    b = Buf(XW, XH + 16)
    T = 16
    P = BURLAP
    rnd = random.Random(seed)
    # roof
    b.rect(0, T + 0, 47, T + 8, P, 4)
    b.hline(0, 47, T, P, 5)
    for x in range(3, 47, 4):
        b.vline(x, T + 1, T + 7, P, 3)
    b.hline(0, 47, T + 8, P, 2)
    # frame
    b.rect(0, T + 9, 47, T + 55, P, 2)
    b.hline(0, 47, T + 9, P, 3)
    # two doors, ribbed
    for (x0, x1) in ((2, 22), (25, 45)):
        b.rect(x0, T + 11, x1, T + 52, P, 3)
        for x in range(x0 + 1, x1, 4):
            b.vline(x, T + 12, T + 51, P, 4)
            b.vline(x + 1, T + 12, T + 51, P, 2)
        b.hline(x0, x1, T + 11, P, 4)
        b.hline(x0, x1, T + 52, P, 1)
    # locking bars and their handles
    for x in (7, 17, 30, 40):
        b.vline(x, T + 10, T + 53, STEEL, 3)
        b.vline(x + 1, T + 10, T + 53, DARK, 3)
        b.px(x, T + 10, STEEL, 5)
        b.rect(x - 1, T + 32, x + 2, T + 33, STEEL, 4)
        b.px(x + 2, T + 34, DARK, 2)
    # corner castings
    for (x, y) in ((0, T + 9), (45, T + 9), (0, T + 53), (45, T + 53)):
        b.rect(x, y, x + 2, y + 2, DARK, 3)
        b.px(x, y, STEEL, 4)
    # a placard and a number nobody reads any more
    px_ = 27 if seed % 2 == 0 else 4
    b.rect(px_, T + 16, px_ + 8, T + 21, BONE, 3)
    b.hline(px_, px_ + 8, T + 16, BONE, 4)
    for k in range(3):
        b.hline(px_ + 1, px_ + 4 + (k * 2) % 4, T + 17 + k * 1 + (k > 0), DARK, 2)
    # rust: from the roof seam down, and along the sill
    for _ in range(9):
        x = rnd.randint(1, 46)
        L = rnd.randint(3, 12)
        for t in range(L):
            g = b.get(x, T + 10 + t)
            if g and g[0] == P:
                b.px(x, T + 10 + t, RUST, 3 if t < L - 2 else 2)
    for _ in range(14):
        x, y = rnd.randint(1, 46), T + 54 - int(rnd.random() ** 2 * 16)
        for dx in range(rnd.randint(1, 3)):
            g = b.get(x + dx, y)
            if g and g[0] == P:
                b.px(x + dx, y, RUST, 2 + rnd.randint(0, 1))
    for _ in range(5):
        x, y = rnd.randint(2, 44), rnd.randint(T + 2, T + 6)
        b.px(x, y, RUST, 3)
        b.px(x + 1, y, RUST, 4)
    if rooted:
        # the Rootbed has come up through the seam between the doors
        for k, (x, y) in enumerate(((23, T + 52), (24, T + 48), (23, T + 44), (24, T + 40), (23, T + 37), (24, T + 33), (23, T + 29))):
            b.px(x, y, PORTAL, 4 if k % 2 == 0 else 2)
            b.px(x, y + 1, PORTAL, 2)
        shard(b, 21, T + 54, 9, -2, 3)
        shard(b, 25, T + 54, 13, 2, 3)
        shard(b, 28, T + 54, 6, 3)
        shard(b, 18, T + 54, 5, -3)
    if crates_on_top:
        b.blit(crate(seed % 2), dx=3 + (seed % 3) * 4, dy=T - 21)
    b.outline()
    return b


BOX_PAINT = ['#93482f', '#3f7d7a', '#b98a2e', '#5d6c80', '#7d6a58']


def rail():
    """A length of the track along the dock (flat, 32 px, repeats)."""
    b = Buf(32, 20)
    rnd = random.Random(8)
    # ballast
    for y in range(1, 19):
        for x in range(32):
            edge = y in (1, 18)
            if edge and (x * 7 + y * 3) % 3 == 0:
                continue
            r = rnd.random()
            b.px(x, y, STONE, 2 if r < 0.25 else (3 if r < 0.85 else 4))
    # sleepers
    for x in (2, 10, 18, 26):
        b.rect(x, 2, x + 4, 17, WOOD, 2)
        b.vline(x, 2, 17, WOOD, 3)
        b.vline(x + 4, 2, 17, WOOD, 1)
        b.px(x + 2, 6, WOOD, 1)
        b.px(x + 1, 13, WOOD, 3)
    # rails, with the far one a little duller
    for (y, far) in ((4, True), (14, False)):
        b.hline(0, 31, y, STEEL, 4 if not far else 3)
        b.hline(0, 31, y + 1, STEEL, 2)
        b.hline(0, 31, y + 2, DARK, 2)
        for x in range(4, 32, 8):
            b.px(x, y, STEEL, 5)
            b.px(x + 1, y + 2, RUST, 2)
            b.px(x - 2, y + 1, RUST, 3)
    return b


def buffer_stop():
    """The end of the line: a timber beam on a steel frame, and a dead lamp."""
    b = Buf(24, 28)
    fr = Buf(24, 28)
    for (x0, x1) in ((4, 9), (19, 14)):
        thick(fr, x0, 25, x1, 9, DARK, 3, 2)
        fr.line(x0, 25, x1, 9, STEEL, 3)
    fr.rect(3, 24, 20, 25, DARK, 2)
    fr.outline()
    b.blit(fr)
    bm = Buf(24, 28)
    bm.rect(2, 8, 21, 14, WOOD, 3)
    bm.hline(2, 21, 8, WOOD, 4)
    bm.hline(2, 21, 14, WOOD, 2)
    for x in range(2, 22):
        if ((x + 1) // 4) % 2 == 0:
            bm.vline(x, 9, 13, RED, 3)
        else:
            bm.vline(x, 9, 13, BONE, 3)
    bm.px(5, 11, RUST, 3)
    bm.px(16, 12, WOOD, 2)
    bm.rect(10, 3, 13, 7, DARK, 3)
    bm.rect(11, 4, 12, 5, RED, 2)
    bm.px(11, 4, RED, 4)
    bm.outline()
    b.blit(bm)
    return b


# --------------------------------------------------------------- the yard floor

DIGITS = {
    '1': ["..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###."],
    '2': [".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####"],
    '3': ["####.", "....#", "....#", ".###.", "....#", "....#", "####."],
    '4': ["...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#."],
    '5': ["#####", "#....", "####.", "....#", "....#", "#...#", ".###."],
    '6': [".###.", "#....", "#....", "####.", "#...#", "#...#", ".###."],
}
BAY_W, BAY_H = 80, 48


def bay(n):
    """A painted loading bay: a worn yellow box on the concrete with its
    number. Flat, drawn under everything."""
    img = Image.new('RGBA', (BAY_W, BAY_H), (0, 0, 0, 0))
    px = img.load()
    rnd = random.Random(60 + n)
    paint = [(214, 172, 62), (196, 152, 50), (230, 196, 96)]

    def dab(x, y, wear=0.22):
        if not (0 <= x < BAY_W and 0 <= y < BAY_H):
            return
        if rnd.random() < wear:
            return
        c = paint[0] if rnd.random() < 0.7 else paint[rnd.randint(1, 2)]
        px[x, y] = (c[0], c[1], c[2], 215)

    # the border, two pixels wide, with heavier corners
    for x in range(BAY_W):
        for t in (0, 1):
            dab(x, t)
            dab(x, BAY_H - 1 - t)
    for y in range(BAY_H):
        for t in (0, 1):
            dab(t, y)
            dab(BAY_W - 1 - t, y)
    for (cx, cy, sx, sy) in ((0, 0, 1, 1), (BAY_W - 1, 0, -1, 1), (0, BAY_H - 1, 1, -1), (BAY_W - 1, BAY_H - 1, -1, -1)):
        for k in range(9):
            for t in (2, 3):
                dab(cx + sx * k, cy + sy * t, 0.1)
                dab(cx + sx * t, cy + sy * k, 0.1)
    # hatching across the floor of the bay, mostly worn away
    for y in range(4, BAY_H - 4):
        for x in range(4, BAY_W - 4):
            if (x + y) % 12 < 2:
                dab(x, y, 0.55)
    # the number
    rows = DIGITS[str(n)]
    ox, oy = BAY_W // 2 - 7, BAY_H // 2 - 10
    for j, row in enumerate(rows):
        for i, ch in enumerate(row):
            if ch == '#':
                for dy in range(3):
                    for dx in range(3):
                        x, y = ox + i * 3 + dx, oy + j * 3 + dy
                        if rnd.random() < 0.12:
                            px[x, y] = (0, 0, 0, 0)
                        else:
                            px[x, y] = (236, 226, 196, 225)
            else:
                # clear the hatching behind the number
                for dy in range(3):
                    for dx in range(3):
                        x, y = ox + i * 3 + dx, oy + j * 3 + dy
                        px[x, y] = (0, 0, 0, 0)
    return img


def crack_mark():
    """What a slam leaves: a starred break in the concrete."""
    W, H = 48, 30
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    px = img.load()
    rnd = random.Random(15)
    cx, cy = W / 2 - 0.5, H / 2 - 0.5
    for y in range(H):
        for x in range(W):
            d = math.hypot((x - cx) / 9.0, (y - cy) / 5.0)
            if d < 1.0 + (rnd.random() - 0.5) * 0.3:
                px[x, y] = (40, 32, 42, 170) if d < 0.6 else (62, 54, 60, 130)
    for k in range(9):
        a = k / 9.0 * math.tau + rnd.random() * 0.4
        L = rnd.randint(9, 20)
        x, y = cx, cy
        for t in range(L):
            a += (rnd.random() - 0.5) * 0.5
            x += math.cos(a)
            y += math.sin(a) * 0.6
            if 0 <= int(x) < W and 0 <= int(y) < H:
                px[int(x), int(y)] = (38, 30, 40, 200 if t < L - 3 else 120)
                if t % 3 == 0 and int(y) + 1 < H:
                    px[int(x), int(y) + 1] = (160, 154, 146, 120)
    return img


def oil(kind):
    W, H = (34, 20) if kind == 0 else (22, 14)
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    px = img.load()
    rnd = random.Random(90 + kind)
    cx, cy = W / 2 - 0.5, H / 2 - 0.5
    lobes = [(rnd.uniform(-0.3, 0.3), rnd.uniform(-0.25, 0.25), rnd.uniform(0.45, 0.8)) for _ in range(4)]
    for y in range(H):
        for x in range(W):
            nx, ny = (x - cx) / (W / 2), (y - cy) / (H / 2)
            v = min(math.hypot(nx - lx, ny - ly) / lr for (lx, ly, lr) in lobes)
            if v < 0.72:
                px[x, y] = (34, 28, 38, 150)
            elif v < 0.95:
                px[x, y] = (46, 40, 48, 95)
            elif v < 1.05 and (x + y) % 2 == 0:
                px[x, y] = (46, 40, 48, 60)
    for (x, y, c) in ((int(cx) - 3, int(cy) - 1, (120, 150, 170, 150)), (int(cx) - 2, int(cy) - 2, (150, 130, 170, 140)), (int(cx) + 2, int(cy), (130, 160, 140, 120))):
        px[x, y] = c
    return img


def planks_flat():
    """Broken boards left where a crate burst (flat)."""
    b = Buf(34, 18)
    plank(b, 10, 7, 0.3, 12, 3)
    plank(b, 23, 11, -0.5, 11, 2)
    plank(b, 15, 13, 1.25, 8, 3)
    plank(b, 26, 4, 0.1, 7, 4)
    b.px(6, 14, STEEL, 4)
    b.px(19, 3, STEEL, 3)
    b.outline()
    return b


def burn():
    img = Image.new('RGBA', (20, 12), (0, 0, 0, 0))
    px = img.load()
    rnd = random.Random(4)
    for y in range(12):
        for x in range(20):
            d = math.hypot((x - 9.5) / 9.0, (y - 5.5) / 5.0) + (rnd.random() - 0.5) * 0.25
            if d < 0.5:
                px[x, y] = (36, 30, 44, 150)
            elif d < 0.9 and (x + y) % 2 == 0:
                px[x, y] = (50, 44, 56, 100)
    px[9, 5] = (150, 210, 232, 190)
    px[10, 6] = (220, 240, 248, 200)
    return img


def spark(f):
    """Live ground: current standing on the concrete where the claw dragged.
    A hot core with a blue fringe, so it reads on pale concrete."""
    core = Buf(22, 18)
    rnd = random.Random(f * 9 + 2)
    base = [(3, 15), (8, 16), (13, 15), (18, 16)]
    tops = [(5 + rnd.randint(-2, 2), 6 + rnd.randint(-3, 3)), (11 + rnd.randint(-2, 2), 3 + rnd.randint(0, 4)), (16 + rnd.randint(-2, 2), 7 + rnd.randint(-3, 3))]
    zig(core, [base[f % 4], tops[f % 3], base[(f + 2) % 4]], f * 7 + 1, 2)
    zig(core, [base[(f + 1) % 4], tops[(f + 1) % 3]], f * 11 + 3, 1)
    b = Buf(22, 18)
    for y in range(18):
        for x in range(22):
            if core.filled(x, y):
                for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    if not core.filled(x + dx, y + dy):
                        b.px(x + dx, y + dy, BLUE, 2)
    for y in range(18):
        for x in range(22):
            g = core.get(x, y)
            if g:
                b.px(x, y, EYEWHITE, 5) if g[0] == EYEWHITE else b.px(x, y, BLUE, 5)
    # where it stands on the ground: a white point and a flick either side
    for k, (x, y) in enumerate(base):
        if (k + f) % 2 == 0:
            b.px(x, y, EYEWHITE, 5)
            b.px(x - 1, y, BLUE, 4)
            b.px(x + 1, y, BLUE, 4)
            b.px(x, y + 1, BLUE, 2)
    return b


def remains():
    """The cab dead on its rail, with a little shadow."""
    b = death_frame(5)
    img = b.image(PAL)
    sh = Image.new('RGBA', img.size, (0, 0, 0, 0))
    p = sh.load()
    for y in range(FH):
        for x in range(FW):
            d = ((x - 52) / 52.0) ** 2 + ((y - (OY + 1)) / 4.0) ** 2
            if d <= 1.0 and (d < 0.7 or (x + y) % 2 == 0):
                p[x, y] = (23, 17, 27, 80)
    sh.alpha_composite(img)
    return sh


def slab(joint, variant):
    """Concrete of the yard. joint bit 0: an expansion joint on the left
    edge; bit 1: one on the top edge. Slabs are two tiles square."""
    img = Image.new('RGBA', (16, 16), (0, 0, 0, 255))
    px = img.load()
    rnd = random.Random(joint * 10 + variant + 300)
    base, lite, dark, seam, lip = (128, 123, 117), (140, 135, 128), (115, 110, 106), (88, 82, 86), (150, 145, 138)
    for y in range(16):
        for x in range(16):
            r = rnd.random()
            c = base if r < 0.9 else (lite if r < 0.95 else dark)
            px[x, y] = c + (255,)
    # trowel marks: faint level bands
    for y in (rnd.randint(2, 6), rnd.randint(9, 14)):
        for x in range(16):
            if rnd.random() < 0.55:
                px[x, y] = dark + (255,)
    if variant == 1:
        # a crack wandering through
        x, y = rnd.randint(2, 6), 0
        while y < 16 and 0 <= x < 16:
            px[x, y] = seam + (255,)
            if x + 1 < 16 and rnd.random() < 0.5:
                px[x + 1, y] = lip + (255,)
            x += rnd.choice((-1, 0, 0, 1, 1))
            y += 1
    elif variant == 2:
        # a patch and grit
        for _ in range(7):
            x, y = rnd.randint(1, 14), rnd.randint(1, 14)
            px[x, y] = dark + (255,)
            px[x + 1, y] = (102, 98, 98, 255)
        for _ in range(3):
            x, y = rnd.randint(1, 14), rnd.randint(1, 14)
            px[x, y] = lip + (255,)
    if joint & 1:
        for y in range(16):
            px[0, y] = seam + (255,)
            px[1, y] = lip + (255,)
    if joint & 2:
        for x in range(16):
            px[x, 0] = seam + (255,)
            px[x, 1] = lip + (255,) if not (joint & 1 and x == 0) else seam + (255,)
    return img


def build(pack):
    pack.ground = 'yards'
    pack.boss('gantry', frame, ANIMS, FW, FH, (OX, OY), pal=PAL)
    pack.prop('gantry_claw', claw_frames(), (COX, COY), pal=PAL)
    pack.prop('gantry_claw_drag', [claw_side(), claw_side(live=1)], (SOX, SOY), pal=PAL)
    pack.prop('gantry_claw_dead', claw_side(heap=True), (SOX, SOY), pal=PAL)
    pack.prop('gantry_sheave', sheave(), (7, 7), pal=PAL)
    pack.prop('gantry_crate', [crate(0), crate(1)], (KOX, KOY), pal=PAL)
    brk, borg = crate_break()
    pack.prop('gantry_crate_break', brk, borg, pal=PAL)
    for k, name in enumerate('abcde'):
        pal = build_palette({BURLAP: BOX_PAINT[k], RUST: '#8f4826' if k != 0 else '#5e2c1c', STEEL: '#8b919b', DARK: '#37343e', WOOD: '#96683c', BRASS: '#dba42a'})
        pack.prop('gantry_box_' + name, container(k + 1, rooted=(k == 3), crates_on_top=(k in (1, 4))), (24, XH + 16 - 2), pal=pal)
    pack.prop('gantry_rail', rail(), (16, 16), pal=PAL)
    pack.prop('gantry_buffer', buffer_stop(), (12, 25), pal=PAL)
    for n in range(1, 7):
        pack.prop('gantry_bay_%d' % n, bay(n), (BAY_W // 2, BAY_H // 2))
    pack.prop('gantry_crack', crack_mark(), (24, 15))
    pack.prop('gantry_oil_a', oil(0), (17, 10))
    pack.prop('gantry_oil_b', oil(1), (11, 7))
    pack.prop('gantry_planks', planks_flat(), (17, 9), pal=PAL)
    pack.prop('gantry_burn', burn(), (10, 6))
    pack.prop('gantry_spark', [spark(f) for f in range(4)], (11, 15), pal=PAL)
    pack.prop('gantry_remains', remains(), (OX, OY))
    for j in range(4):
        for v in range(3):
            pack.tile('gantry_slab_%d%d' % (j, v), slab(j, v))
