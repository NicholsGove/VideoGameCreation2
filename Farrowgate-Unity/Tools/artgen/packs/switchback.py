"""Switchback, Running Late Forever (floor 12, Switchback Cut).

A ghost locomotive: a black boiler with a cowcatcher of bone teeth that works
like a jaw, one lantern for an eye, a balloon stack, a teal firebox, and a
tear in the boiler with ribs showing. It pulls a tender, an open wagon of
freight and a guard's van. The train runs along lines the game lays across
its cut, so every vehicle exists in more than one view:

  bosses  switchback              the engine from the side (128 x 92): parked (idle),
                                  running, braking, the wind-ups (whistle, vent,
                                  cough), hit, off the rails, death
  props   switchback_engine_down  the engine coming down the screen (2 frames)
          switchback_engine_up    the engine going up the screen (2 frames)
          switchback_tender, _wagon, _wagon_bare, _van            the wagons from the side (2 frames: wheels)
          switchback_tender_v, _wagon_v, _wagon_bare_v, _van_v    the wagons seen along the track
          switchback_gate_h, _v   the rootglass gate a line begins and ends at, edge on and face on (4 frames: opening)
          switchback_buffer_h, _v the buffer stop the points send it into
          switchback_lever        a switch lever on its stand: 2 throws x (ready, spent)
          switchback_post         a crossing signal: dark, left lamp, right lamp
          switchback_tower        the water tower at the halt (spout up, spout down)
          switchback_bed_h        the old roadbed at the halt: ballast, and where sleepers lay (flat)
          switchback_platform     the halt's platform (flat)
          switchback_crate, _barrel, _splinters    freight the wagons shed
          switchback_smoke        bone-white smoke (5 sizes)
          switchback_steam        a jet of steam from the cylinder cocks (4 frames, blowing right)
          switchback_scorch       where something heavy went through (flat)
          switchback_remains, _remains_l   the engine where it finally stopped, facing right and left
  tiles   switchback_cinder_0..3  the floor of the cut: ash, clinker, the odd weed

The track itself is drawn by the game (two rails of teal light on pale sleepers), because
a line may run at any slope. A sloping line turns the side views; they are drawn so that
a turn of up to about twenty degrees still reads.
"""
import math, random
from PIL import Image
from core import *

FW, FH = 128, 92
OX, OY = 64, 80             # the ground point: the middle of the track under the engine
RAIL = OY + 6               # where the near wheels stand

PAL = build_palette({
    DARK: '#383642',        # black iron
    STEEL: '#8a909b',       # worn steel: tyres, rods, edges
    BRASS: '#b48d3c',       # dull brass
    BONE: '#e4dec8',        # bone, and bone-white smoke
    RUST: '#8a4a32',        # oxide red: wheels, old paint
    LEATHER: '#65392a',     # rust runs
    RED: '#b23b2e',         # buffer beams, the tail lamp
    WOOD: '#8c6c4a',        # wagon timber
    BURLAP: '#7a6a58',      # weathered planks, sleepers
    DENIM: '#2c3a4e',       # glass
    STONE: '#8f897c',       # ballast
    KHAKI: '#a39a82',       # canvas, labels
})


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


def plate(b, x0, y0, x1, y1, ramp=DARK, base=3):
    """A flat panel: lit on the top and left edge, dark on the others."""
    b.rect(x0, y0, x1, y1, ramp, base)
    b.hline(x0, x1, y0, ramp, base + 1)
    b.vline(x0, y0, y1, ramp, base + 1)
    b.hline(x0, x1, y1, ramp, base - 1)
    b.vline(x1, y0, y1, ramp, base - 1)


CYL = ((-0.84, 2), (-0.62, 3), (-0.46, 4), (-0.36, 5), (-0.16, 4), (0.36, 3), (0.74, 2), (9.0, 1))


def cyl_shade(t, table=CYL):
    """The shade of a round bar at t across it (-1 the lit edge .. 1 the dark edge)."""
    for lim, s in table:
        if t <= lim:
            return s
    return 1


def cyl_h(b, x0, x1, cy, r, ramp, dark=0):
    """A cylinder lying along x, lit from above."""
    for y in range(int(math.ceil(cy - r)), int(math.floor(cy + r)) + 1):
        s = cyl_shade((y - cy) / r) - dark
        b.hline(x0, x1, y, ramp, max(1, s))


def cyl_v(b, cx, y0, y1, r, ramp, dark=0):
    """A cylinder lying along y (seen from above), lit from the left."""
    for x in range(int(math.ceil(cx - r)), int(math.floor(cx + r)) + 1):
        s = cyl_shade((x - cx) / r) - dark
        b.vline(x, y0, y1, ramp, max(1, s))


def rivet_row(b, x0, x1, y, step=5):
    for x in range(x0, x1 + 1, step):
        g = b.get(x, y)
        if g:
            b.px(x, y, g[0], min(5, g[1] + 1))


def rivet_col(b, x, y0, y1, step=5):
    for y in range(y0, y1 + 1, step):
        g = b.get(x, y)
        if g:
            b.px(x, y, g[0], min(5, g[1] + 1))


def grime(b, x0, y0, x1, y1, seed, amount=1.0, ramps=(DARK,)):
    """Rust that gathers low on iron, with a run under each bloom."""
    rnd = random.Random(seed)
    area = max(1, (x1 - x0) * (y1 - y0))
    for _ in range(int(area / 70 * amount) + 1):
        x = rnd.randint(x0, x1)
        y = int(y0 + (y1 - y0) * (1 - rnd.random() ** 1.7))
        g = b.get(x, y)
        if not g or g[0] not in ramps:
            continue
        b.px(x, y, RUST, 2)
        if rnd.random() < 0.5:
            g2 = b.get(x + 1, y)
            if g2 and g2[0] in ramps:
                b.px(x + 1, y, RUST, 3)
        L = rnd.randint(1, 4) if rnd.random() < 0.5 else 0
        for t in range(L):
            g2 = b.get(x, y + 1 + t)
            if g2 and g2[0] in ramps and y + 1 + t <= y1:
                b.px(x, y + 1 + t, LEATHER, 2)


def spoked_wheel(b, cx, cy, r, ang, spokes=6, pin=True):
    """A locomotive wheel from the side: steel tyre, oxide-red spokes, an iron
    counterweight opposite the crank pin. `ang` (degrees, clockwise) is where
    the pin is."""
    b.ellipse(cx, cy, r, r, DARK, 1)
    for d in range(0, 360, 3):
        a = math.radians(d)
        s = 5 if 200 <= d <= 280 else (4 if 170 <= d < 200 or 280 < d <= 320 else (2 if 20 < d < 150 else 3))
        b.px(cx + math.cos(a) * (r - 0.4), cy + math.sin(a) * (r - 0.4), STEEL, s)
    b.ellipse(cx, cy, r - 2.2, r - 2.2, INK, 1)
    if r >= 8:
        for d in range(0, 360, 5):
            a = math.radians(d)
            b.px(cx + math.cos(a) * (r - 2.6), cy + math.sin(a) * (r - 2.6), RUST, 2 if 20 < d < 170 else 3)
    for k in range(spokes):
        a = math.radians(ang + k * 360.0 / spokes)
        x1, y1 = cx + math.cos(a) * (r - 2.6), cy + math.sin(a) * (r - 2.6)
        b.line(cx, cy, x1, y1, RUST, 4 if math.sin(a) < -0.3 else 3)
    if pin and r >= 8:
        # the counterweight: a block of iron filling the rim opposite the pin
        for d in range(-44, 45, 2):
            a = math.radians(ang + 180 + d)
            for t10 in range(int((r - 6.2) * 10), int((r - 2.4) * 10), 5):
                t = t10 / 10.0
                if t < r - 5 and abs(d) > 30:
                    continue
                b.px(cx + math.cos(a) * t, cy + math.sin(a) * t, DARK, 4 if t < r - 5 else 3)
    hub = 2.4 if r >= 8 else 1.4
    b.ellipse(cx, cy, hub, hub, STEEL, 3)
    b.px(cx - 1, cy - 1, STEEL, 5)
    b.px(cx + 1, cy + 1, STEEL, 2)


def pin_at(cx, cy, r, ang):
    a = math.radians(ang)
    return (cx + math.cos(a) * r * 0.55 - 0.5, cy + math.sin(a) * r * 0.55 - 0.5)


def puff(b, cx, cy, r, shade=4):
    """A small ball of bone-white steam."""
    b.ellipse(cx, cy, r, r * 0.85, BONE, shade)
    if r >= 2:
        b.ellipse(cx - r * 0.3, cy - r * 0.3, r * 0.5, r * 0.45, BONE, min(5, shade + 1))
        b.px(cx + r * 0.5, cy + r * 0.5, BONE, max(2, shade - 1))


# --------------------------------------------------------------- the engine, from the side

LAMP = (110, 33)            # the lantern's lens
STACK_X = 92                # the middle of the stack; smoke leaves from (STACK_X, STACK_TOP)
STACK_TOP = 10
WHISTLE = (56, 21)          # the top of the whistle
DRV = ((35, RAIL - 10), (58, RAIL - 10))
PILOT = ((83, RAIL - 5), (96, RAIL - 5))

POSE = dict(turn=0, oy=0, jaw=0, lamp='on', bell=0, fire=1, whistle=0, vent=0, cough=0, sparks=0, squash=0)

DIGIT = {'1': (".#.", "##.", ".#.", ".#.", "###"), '2': ("##.", "..#", ".#.", "#..", "###")}


def lantern(b, mode, cx, cy, drum=True):
    """The one eye: a brass drum with a hooded lens and a slit of dark in the light."""
    if drum:
        b.rect(cx - 9, cy - 5, cx - 3, cy + 5, BRASS, 2)
        b.hline(cx - 9, cx - 3, cy - 5, BRASS, 4)
        b.hline(cx - 9, cx - 3, cy + 5, BRASS, 1)
        b.vline(cx - 9, cy - 4, cy + 4, BRASS, 3)
        b.rect(cx - 8, cy + 6, cx - 5, cy + 7, DARK, 2)
    b.ellipse(cx, cy, 6.4, 6.4, BRASS, 2)
    for d in range(0, 360, 6):
        a = math.radians(d)
        s = 5 if 190 < d < 290 else (4 if 150 < d <= 190 or 290 <= d < 330 else 2)
        b.px(cx + math.cos(a) * 6, cy + math.sin(a) * 6, BRASS, s)
    # the hood: a brow over the top
    for d in range(205, 336, 4):
        a = math.radians(d)
        b.px(cx + math.cos(a) * 7.3, cy + math.sin(a) * 7.3, BRASS, 3)
    b.ellipse(cx, cy, 4.6, 4.6, INK, 1)
    if mode == 'off':
        b.ellipse(cx, cy, 4, 4, DENIM, 2)
        b.px(cx - 2, cy - 2, DENIM, 4)
    elif mode == 'burst':
        b.ellipse(cx, cy, 4, 4, INK, 1)
        for (dx, dy, s) in ((-3, -1, 4), (-2, 2, 3), (2, -3, 4), (3, 1, 3), (0, 3, 3)):
            b.px(cx + dx, cy + dy, DENIM, s)
        b.px(cx, cy, BRASS, 3)
    elif mode == 'dim':
        b.ellipse(cx, cy, 4, 4, DENIM, 2)
        b.ellipse(cx, cy, 2, 2, BONE, 2)
        b.px(cx, cy, BONE, 4)
        b.px(cx - 2, cy - 3, DENIM, 4)
    else:
        b.ellipse(cx, cy, 4, 4, BONE, 3)
        b.ellipse(cx, cy, 3.2, 3.2, BONE, 5)
        b.ellipse(cx, cy, 2.2 if mode != 'flare' else 3.2, 2.2 if mode != 'flare' else 3.2, EYEWHITE, 5)
        # the pupil: a slit, wider when it stares
        b.vline(cx, cy - 2, cy + 2, INK, 1)
        if mode == 'flare':
            b.vline(cx + 1, cy - 1, cy + 1, INK, 1)
        if mode == 'squint':
            b.rect(cx - 4, cy - 4, cx + 4, cy - 1, BRASS, 2)
            b.hline(cx - 4, cx + 4, cy - 1, BRASS, 1)


def fang(b, x, y, L, down=True, lean=0):
    """One bone tooth from its root at (x, y): two wide, then a point."""
    for t in range(L):
        w = 2 if t < L - 2 else 1
        yy = y + t if down else y - t
        xx = x + (t * lean) // 4
        b.rect(xx, yy, xx + w - 1, yy, BONE, 3 if w == 2 else 4)
        b.px(xx, yy, BONE, 5 if t < L - 1 else 4)


def jaw_parts(open_px, oy=0, cx=103):
    """The cowcatcher: a wedge of bone bars over a dark throat. The upper
    teeth hang from the buffer beam, the lower rise from the pilot's bottom
    bar, and the whole thing opens like a mouth. Returns (throat, lower, upper)."""
    lift = min(open_px, 4)
    drop = min(max(0, open_px - 1), 2)
    top = 64 + oy - lift
    bot = RAIL - 2 + drop
    tipx = cx + 15
    throat = Buf(FW, FH)
    poly(throat, [(cx, top + 2), (cx + 10, top + 2), (tipx, bot - 5), (tipx, bot), (cx, bot)], INK, 1)
    if open_px >= 2:
        throat.px(cx + 3, (top + bot) // 2, PORTAL, 2)
        throat.px(cx + 4, (top + bot) // 2 + 1, PORTAL, 4 if open_px >= 3 else 3)
        throat.px(cx + 5, (top + bot) // 2, PORTAL, 2)
    lo = Buf(FW, FH)
    lo.rect(cx - 1, bot, tipx, bot + 1, BONE, 3)
    lo.hline(cx - 1, tipx, bot, BONE, 5)
    lo.hline(cx - 1, tipx + 1, bot + 2, BONE, 2)
    lo.px(tipx + 1, bot + 1, BONE, 3)
    for (x, L) in ((cx + 1, 8), (cx + 5, 9), (cx + 9, 8), (cx + 13, 5)):
        fang(lo, x, bot - 1, L, down=False)
    lo.outline()
    up = Buf(FW, FH)
    up.rect(cx - 2, 63 + oy, cx + 1, 69 + oy, RED, 3)              # the beam, end on
    up.vline(cx - 2, 63 + oy, 69 + oy, RED, 4)
    up.hline(cx - 2, cx + 1, 63 + oy, RED, 4)
    up.hline(cx - 2, cx + 1, 69 + oy, RED, 2)
    up.rect(cx + 1, top, cx + 11, top + 2, BONE, 3)                 # the gum
    up.hline(cx + 1, cx + 11, top, BONE, 5)
    up.hline(cx + 1, cx + 12, top + 3, BONE, 2)
    for (x, L) in ((cx + 3, 9), (cx + 7, 8), (cx + 11, 6)):
        fang(up, x, top + 4, L, down=True, lean=1)
    up.outline()
    return throat, lo, up


def engine_side(**kw):
    p = dict(POSE)
    p.update(kw)
    oy = p['oy']
    ang = p['turn']
    f = p['fire']
    b = Buf(FW, FH)

    # ---- what is under the footplate: frames, the ashpan with the firebox over it
    under = Buf(FW, FH)
    under.rect(24, 68 + oy, 79, 73 + oy, DARK, 1)
    under.rect(78, 74 + oy, 101, 77 + oy, DARK, 2)               # the pilot truck's frame
    under.hline(78, 101, 74 + oy, DARK, 3)
    plate(under, 17, 67 + oy, 27, RAIL - 6, DARK, 2)
    for k, y in enumerate((70, 73, 76)):
        under.hline(19, 25, y + oy, PORTAL, (2, 3, 4)[f] if k != 1 else (3, 4, 5)[f])
        under.px(19, y + oy, PORTAL, (3, 4, 5)[f])
    under.outline()
    b.blit(under)
    if f == 2:
        b.px(21, RAIL - 3, PORTAL, 4)
        b.px(24, RAIL - 1, PORTAL, 3)

    # ---- wheels
    wh = Buf(FW, FH)
    for i, (cx, cy) in enumerate(DRV):
        spoked_wheel(wh, cx, cy, 10, ang)
    # the firebox shows between the spokes of the rear driver, low and to the back
    cx, cy = DRV[0]
    for y in range(cy - 8, cy + 9):
        for x in range(cx - 8, cx + 9):
            g = wh.get(x, y)
            if g and g[0] == INK:
                d = math.hypot(x - (cx - 5), y - (cy - 2))
                if d < 3.5 + f:
                    wh.px(x, y, PORTAL, 3 if d < 2 + f * 0.5 else 2)
                elif d < 6 + f:
                    wh.px(x, y, PORTAL, 1)
    for (cx, cy) in PILOT:
        spoked_wheel(wh, cx, cy, 5, ang * 2 + 20, spokes=4, pin=False)
    wh.outline()
    b.blit(wh)

    # ---- rods: the coupling rod between the drivers, the main rod to the crosshead
    rd = Buf(FW, FH)
    p0 = pin_at(DRV[0][0], DRV[0][1], 10, ang)
    p1 = pin_at(DRV[1][0], DRV[1][1], 10, ang)
    xh = 72 + math.cos(math.radians(ang)) * 3                      # the crosshead slides with the pin
    thick(rd, p1[0], p1[1], xh, 69 + oy, STEEL, 3, 2)
    rd.line(p1[0], p1[1] - 0.5, xh, 68.5 + oy, STEEL, 4)
    thick(rd, p0[0], p0[1], p1[0], p1[1], STEEL, 4, 2)
    rd.line(p0[0], p0[1] + 1, p1[0], p1[1] + 1, STEEL, 2)
    for q in (p0, p1):
        rd.rect(int(round(q[0])), int(round(q[1])), int(round(q[0])) + 1, int(round(q[1])) + 1, BRASS, 4)
        rd.px(int(round(q[0])), int(round(q[1])), BRASS, 5)
    rd.hline(64, 80, 66 + oy, STEEL, 2)                             # the slide bar
    rd.rect(int(round(xh)) - 1, 67 + oy, int(round(xh)) + 2, 70 + oy, STEEL, 3)
    rd.px(int(round(xh)) - 1, 67 + oy, STEEL, 5)
    rd.hline(int(round(xh)) + 3, 80, 69 + oy, STEEL, 4)           # the piston rod
    rd.outline()
    b.blit(rd)

    # ---- the cylinder and its valve chest
    cy_ = Buf(FW, FH)
    cyl_h(cy_, 79, 93, 68.5 + oy, 5.5, DARK)
    cy_.vline(79, 64 + oy, 73 + oy, BRASS, 3)
    cy_.vline(93, 64 + oy, 73 + oy, BRASS, 2)
    cy_.px(79, 65 + oy, BRASS, 5)
    cy_.px(93, 65 + oy, BRASS, 4)
    cy_.rect(81, 60 + oy, 91, 62 + oy, DARK, 3)
    cy_.hline(81, 91, 60 + oy, DARK, 5)
    cy_.px(84, 75 + oy, BRASS, 3)                                    # the drain cocks
    cy_.px(89, 75 + oy, BRASS, 3)
    cy_.outline()
    b.blit(cy_)
    v = p['vent']
    if v:
        # the cocks are open: steam squirts down and out before it lets go
        for k in range(v):
            puff(b, 83 - k * 5, 78 + oy + k, 2.0 + k * 1.3, 4)
            puff(b, 91 + k * 5, 78 + oy + k, 2.0 + k * 1.3, 5 if k == v - 1 else 4)

    # ---- the footplate
    fp = Buf(FW, FH)
    fp.rect(17, 64 + oy, 103, 66 + oy, DARK, 2)
    fp.hline(17, 103, 64 + oy, DARK, 5)
    fp.hline(17, 103, 66 + oy, DARK, 1)
    for x in range(21, 102, 7):
        fp.px(x, 65 + oy, STEEL, 3)
    fp.rect(13, 68 + oy, 16, 70 + oy, STEEL, 2)                       # the rear coupler
    fp.px(13, 68 + oy, STEEL, 4)
    fp.outline()
    b.blit(fp)

    # ---- the boiler
    bo = Buf(FW, FH)
    sq = p['squash']
    cyl_h(bo, 43, 88, 50 + oy, 13 + sq * 0.5, DARK)
    for x in (49, 62, 75):
        for y in range(36 + oy, 65 + oy):
            g = bo.get(x, y)
            if g:
                bo.px(x, y, BRASS, max(1, g[1] - 1))
                bo.px(x + 1, y, BRASS, max(1, g[1]))
    # the smokebox: fatter, blacker, riveted
    cyl_h(bo, 86, 102, 50 + oy, 14, DARK, dark=1)
    for y in range(36 + oy, 65 + oy):
        g = bo.get(86, y)
        if g:
            bo.px(86, y, DARK, min(5, g[1] + 1))
    for y in range(38 + oy, 63 + oy, 3):
        g = bo.get(88, y)
        if g:
            bo.px(88, y, STEEL, min(4, g[1] + 1))
    # its door, seen edge on
    for y in range(39 + oy, 62 + oy):
        t = (y - 50 - oy) / 12.0
        bo.px(103, y, DARK, cyl_shade(t))
        if abs(t) < 0.75:
            bo.px(104, y, STEEL, 2 if t > 0 else 3)
    bo.px(104, 50 + oy, BRASS, 4)
    # a handrail on stanchions
    bo.hline(46, 84, 48 + oy, STEEL, 4)
    bo.hline(46, 84, 49 + oy, DARK, 1)
    for x in (47, 59, 71, 83):
        bo.px(x, 49 + oy, STEEL, 2)
    grime(bo, 44, 54 + oy, 100, 62 + oy, 7, 0.8)
    # the tear: plates gone, ribs across the dark, and the wrong light inside
    hole = [(52, 53), (55, 50), (60, 51), (66, 50), (71, 52), (73, 56), (70, 60), (63, 61), (56, 60), (53, 57)]
    poly(bo, [(x, y + oy) for (x, y) in hole], INK, 1)
    for (x, y, s) in ((61, 55, 3), (62, 55, 5), (63, 55, 3), (62, 54, 4), (62, 56, 4), (61, 57, 2), (63, 57, 2), (62, 58, 3), (60, 56, 2), (64, 56, 2)):
        bo.px(x, y + oy, PORTAL, min(5, s + (1 if f == 2 else 0)))
    for k, x0 in enumerate((56, 61, 67)):
        for y in range(49, 62):
            x = x0 + (1 if y > 57 else 0) - (1 if y < 52 and k == 0 else 0)
            g = bo.get(x, y + oy)
            if g and g[0] in (INK, PORTAL):
                bo.px(x, y + oy, BONE, 4 if y < 55 else 3)
                g2 = bo.get(x + 1, y + oy)
                if g2 and g2[0] in (INK, PORTAL) and k != 1:
                    bo.px(x + 1, y + oy, BONE, 2)
    for (x, y) in ((51, 54), (54, 50), (66, 49), (72, 51), (74, 56), (71, 61)):
        bo.px(x, y + oy, DARK, 5)
    for (x, y) in ((52, 58), (74, 58), (66, 62), (58, 62)):
        bo.px(x, y + oy, RUST, 3)
    bo.outline()
    b.blit(bo)

    # ---- the cab
    cab = Buf(FW, FH)
    plate(cab, 17, 26 + oy, 44, 64 + oy, DARK, 3)
    cab.vline(44, 26 + oy, 64 + oy, DARK, 2)
    cab.rect(18, 47 + oy, 43, 48 + oy, DARK, 2)                       # the waist rail
    cab.hline(18, 43, 47 + oy, DARK, 4)
    rivet_row(cab, 20, 42, 50 + oy, 4)
    rivet_row(cab, 20, 42, 62 + oy, 4)
    grime(cab, 18, 50 + oy, 43, 63 + oy, 3, 1.2)
    # the window: brass frame, the firebox's light on the glass
    cab.rect(22, 30 + oy, 38, 45 + oy, BRASS, 3)
    cab.hline(22, 38, 30 + oy, BRASS, 5)
    cab.vline(22, 30 + oy, 45 + oy, BRASS, 4)
    cab.hline(22, 38, 45 + oy, BRASS, 2)
    cab.vline(38, 30 + oy, 45 + oy, BRASS, 2)
    cab.rect(24, 32 + oy, 36, 43 + oy, PORTAL, 1 + f // 2)
    for y in range(32, 44):
        for x in range(24, 37):
            d = math.hypot((x - 34) * 0.9, y - 43)
            if d < 5 + f:
                cab.px(x, y + oy, PORTAL, 3 + (1 if d < 2.5 + f * 0.5 else 0))
            elif d < 9 + f:
                cab.px(x, y + oy, PORTAL, 2)
    cab.vline(30, 32 + oy, 43 + oy, BRASS, 2)
    cab.line(25, 37 + oy, 28, 33 + oy, PORTAL, 4)                     # a glint
    # the number plate
    cab.rect(23, 52 + oy, 37, 60 + oy, BRASS, 3)
    cab.hline(23, 37, 52 + oy, BRASS, 5)
    cab.hline(23, 37, 60 + oy, BRASS, 1)
    cab.vline(37, 53 + oy, 60 + oy, BRASS, 2)
    for k, ch in enumerate('12'):
        for j, row in enumerate(DIGIT[ch]):
            for i, c in enumerate(row):
                if c == '#':
                    cab.px(26 + k * 5 + i, 54 + oy + j, DARK, 1)
    # the roof: curved, overhanging
    for x in range(13, 49):
        t = (x - 30.5) / 18.0
        top = 22 + int(round(t * t * 3)) + oy
        cab.vline(x, top, top + 2, DARK, 3)
        cab.px(x, top, DARK, 5 if x < 40 else 4)
        cab.px(x, top + 2, DARK, 1)
    cab.rect(27, 20 + oy, 33, 21 + oy, DARK, 3)                       # a roof vent
    cab.hline(27, 33, 20 + oy, DARK, 5)
    # steps down from the cab
    cab.rect(15, 70 + oy, 16, 79 + oy, DARK, 3)
    cab.hline(13, 16, 74 + oy, STEEL, 3)
    cab.hline(13, 16, 79 + oy, STEEL, 3)
    cab.outline()
    b.blit(cab)

    # ---- on top of the boiler: steam dome with the whistle, sand dome, bell
    top = Buf(FW, FH)
    by = 37 + oy
    # steam dome: straight sides, a round cap, a flange
    for y in range(by - 10, by + 1):
        t = (y - (by - 10)) / 10.0
        hw = 5 if t > 0.4 else (2.2 + math.sqrt(max(0.0, 1 - (1 - t / 0.4) ** 2)) * 2.8)
        for x in range(int(math.ceil(WHISTLE[0] - hw)), int(math.floor(WHISTLE[0] + hw)) + 1):
            top.px(x, y, BRASS, cyl_shade((x - WHISTLE[0]) / (hw + 0.5), ((-0.7, 3), (-0.3, 5), (0.05, 4), (0.5, 3), (0.8, 2), (9, 1))))
    top.hline(WHISTLE[0] - 6, WHISTLE[0] + 6, by, BRASS, 2)
    top.hline(WHISTLE[0] - 6, WHISTLE[0] + 5, by - 1, BRASS, 4)
    # the whistle on top of it
    wx, wy = WHISTLE
    top.vline(wx, wy + 2 + oy, by - 11, BRASS, 2)
    top.rect(wx - 1, wy + oy, wx + 1, wy + 3 + oy, BRASS, 3)
    top.vline(wx - 1, wy + oy, wy + 3 + oy, BRASS, 5)
    top.px(wx + 1, wy + 3 + oy, BRASS, 1)
    top.px(wx, wy + 2 + oy, DARK, 1)
    # sand dome
    for y in range(by - 7, by + 1):
        t = (y - (by - 7)) / 7.0
        hw = 4 if t > 0.5 else (1.6 + math.sqrt(max(0.0, 1 - (1 - t / 0.5) ** 2)) * 2.4)
        for x in range(int(math.ceil(68 - hw)), int(math.floor(68 + hw)) + 1):
            top.px(x, y, DARK, cyl_shade((x - 68) / (hw + 0.5)))
    top.hline(67, 69, by - 8, BRASS, 4)
    top.hline(63, 73, by, DARK, 2)
    # the bell in its yoke
    sw = p['bell']
    top.vline(76, by - 11, by, DARK, 3)
    top.vline(84, by - 11, by, DARK, 2)
    top.hline(76, 84, by - 12, DARK, 4)
    top.px(76, by - 12, DARK, 5)
    bx = 80 + sw
    top.rect(bx - 1, by - 10, bx + 1, by - 9, BRASS, 4)
    top.rect(bx - 2, by - 8, bx + 2, by - 5, BRASS, 3)
    top.vline(bx - 2 + (1 if sw > 0 else 0), by - 8, by - 5, BRASS, 5)
    top.rect(bx - 3 + sw, by - 4, bx + 3 + sw, by - 3, BRASS, 3)
    top.px(bx - 3 + sw, by - 4, BRASS, 5)
    top.hline(bx - 3 + sw, bx + 3 + sw, by - 3, BRASS, 2)
    top.px(bx + sw * 2, by - 2, STEEL, 4)
    top.outline()
    b.blit(top)

    # ---- the stack: a balloon on a narrow neck, with a brass lip
    st = Buf(FW, FH)
    cgh = p['cough']
    bulge = (0, 2.0, 3.4, -1)[cgh]
    lift = (0, 1, 2, -3)[cgh]
    sy0 = STACK_TOP + oy + lift
    sy1 = 37 + oy
    for y in range(sy0, sy1 + 1):
        t = (y - sy0) / float(sy1 - sy0)
        if t < 0.10:
            hw = 5.5
        elif t < 0.38:
            hw = 5.5 + math.sin((t - 0.10) / 0.28 * math.pi / 2) * 3.0
        elif t < 0.80:
            hw = 8.5 - (t - 0.38) / 0.42 * 5.2
        else:
            hw = 3.3
        if 0.15 < t < 0.75:
            hw += bulge
        for x in range(int(math.ceil(STACK_X - hw)), int(math.floor(STACK_X + hw)) + 1):
            st.px(x, y, DARK, cyl_shade((x - STACK_X) / (hw + 0.5)))
    st.hline(STACK_X - 5, STACK_X + 5, sy0, BRASS, 4)
    st.hline(STACK_X - 5, STACK_X + 5, sy0 + 1, BRASS, 2)
    st.px(STACK_X - 5, sy0, BRASS, 5)
    st.px(STACK_X - 4, sy0, BRASS, 5)
    st.hline(STACK_X - 4, STACK_X + 4, sy1, DARK, 4)
    if cgh in (1, 2):
        # something is coming up: the wrong light shows at the lip and through the seams
        st.hline(STACK_X - 3, STACK_X + 3, sy0, PORTAL, 3 + cgh)
        for (dx, dy, s) in ((-3, 6, 3), (2, 9, 4), (-1, 12, 3), (4, 5, 3), (-5, 10, 2)):
            st.px(STACK_X + dx, sy0 + dy, PORTAL, min(5, s + cgh - 1))
    st.outline()
    b.blit(st)
    if cgh == 3:
        # it coughs: cinders the colour of the firebox
        for (dx, dy, s) in ((-2, -1, 5), (2, -2, 4), (0, -3, 5), (-4, -3, 3), (4, -1, 4), (3, -4, 3), (-1, -5, 4), (-6, -1, 3), (6, -3, 3), (1, -1, 5)):
            if sy0 + dy >= 0:
                b.px(STACK_X + dx, sy0 + dy, PORTAL, s)
                b.px(STACK_X + dx + 1, sy0 + dy, PORTAL, max(2, s - 1))
    elif cgh == 2:
        for (dx, dy, s) in ((-1, -2, 5), (1, -3, 4), (0, -5, 3)):
            b.px(STACK_X + dx, sy0 + dy, PORTAL, s)

    # ---- the whistle blowing
    w = p['whistle']
    if w:
        wx, wy = WHISTLE
        for k in range(w + 1):
            puff(b, wx - 1 - k * 3.4, wy - 3 - k * 3.6 + oy, 1.8 + k * 1.2, 5 if k < 3 else 4)
        b.px(wx, wy - 1 + oy, EYEWHITE, 5)

    # ---- the lantern on its bracket
    lm = Buf(FW, FH)
    lantern(lm, p['lamp'], LAMP[0], LAMP[1] + oy)
    lm.outline()
    b.blit(lm)

    # ---- the jaw
    throat, lo, up = jaw_parts(p['jaw'], oy)
    b.blit(throat)
    b.blit(lo)
    b.blit(up)

    # ---- sparks under locked wheels
    if p['sparks']:
        rnd = random.Random(90 + p['sparks'])
        for (cx, cy) in DRV + PILOT:
            for k in range(3):
                x = cx + 2 + rnd.randint(0, 7)
                y = RAIL - rnd.randint(0, 3)
                b.px(x, y, EMBER if k else EYEWHITE, 5)
    return b



# --------------------------------------------------------------- the engine's animations

ANIMS = [('idle', 4, 5, True), ('run', 6, 16, True), ('brake', 3, 10, True), ('whistle', 4, 7, False),
         ('vent', 4, 7, False), ('cough', 4, 7, False), ('hit', 1, 8, False), ('derail', 2, 7, True),
         ('death', 5, 4, False)]


def tilt(b, deg, dy=0, dx=0):
    """The engine heeled over about the middle of its wheelbase."""
    return rotated(b, 60, RAIL, deg, dx=dx, dy=dy)


def frame(an, i):
    if an == 'idle':
        # parked: the boiler swells and sinks, the firebox breathes with it
        return engine_side(squash=(0, 1, 2, 1)[i], fire=(0, 1, 2, 1)[i], lamp=('on', 'on', 'on', 'dim')[i], jaw=(0, 0, 1, 0)[i])
    if an == 'run':
        return engine_side(turn=i * 60, oy=(0, -1, 0, 0, -1, 0)[i], jaw=(3, 4, 3, 2, 4, 3)[i], lamp='flare' if i % 3 == 0 else 'on',
                           bell=(-1, 0, 1, 1, 0, -1)[i], fire=2)
    if an == 'brake':
        return engine_side(turn=20, oy=1, jaw=2, lamp='squint', sparks=i + 1, squash=1, fire=1, bell=(1, 0, -1)[i])
    if an == 'whistle':
        return engine_side(whistle=(1, 2, 3, 4)[i], lamp='flare', jaw=(1, 2, 3, 4)[i], fire=2, oy=(0, 0, -1, -1)[i], bell=(0, 1, 0, -1)[i])
    if an == 'vent':
        return engine_side(vent=(1, 2, 3, 3)[i], squash=(1, 2, 3, 3)[i], lamp='squint', jaw=0, fire=(1, 1, 2, 2)[i], oy=(0, 0, 0, 1)[i])
    if an == 'cough':
        return engine_side(cough=(1, 2, 2, 3)[i], lamp='on', jaw=(1, 1, 2, 3)[i], fire=(1, 2, 2, 2)[i], oy=(0, 1, 1, -1)[i])
    if an == 'hit':
        return engine_side(oy=1, lamp='dim', jaw=2, fire=0, squash=-1)
    if an == 'derail':
        b = engine_side(turn=i * 95 + 10, lamp=('dim', 'burst')[i], jaw=(4, 3)[i], fire=(2, 0)[i], sparks=i + 4)
        return tilt(b, -9 + i, dy=-1)
    if an == 'death':
        b = engine_side(turn=40, lamp=('flare', 'dim', 'burst', 'burst', 'off')[i], jaw=(4, 4, 3, 2, 2)[i], fire=(2, 2, 2, 1, 0)[i],
                        cough=(3, 0, 3, 0, 0)[i], vent=(0, 2, 3, 0, 0)[i], squash=(2, 3, 1, 0, -1)[i])
        return tilt(b, (-3, -6, -10, -13, -15)[i], dy=(0, 0, 1, 2, 3)[i])
    return engine_side()


# --------------------------------------------------------------- wagons, from the side

WW, WH = 84, 60
WOX, WOY = 42, 48
WRAIL = WOY + 6


def small_wheel(b, cx, cy, turn):
    spoked_wheel(b, cx, cy, 5, turn, spokes=4, pin=False)


def wagon_under(b, turn, x0=6, x1=77):
    """What every wagon stands on: a frame, two axles, a coupler at each end."""
    u = Buf(WW, WH)
    u.rect(x0 + 2, WRAIL - 13, x1 - 2, WRAIL - 10, DARK, 2)
    u.hline(x0 + 2, x1 - 2, WRAIL - 13, DARK, 4)
    for cx in (x0 + 12, x1 - 12):
        u.rect(cx - 7, WRAIL - 9, cx + 7, WRAIL - 7, DARK, 2)          # axle box
        u.px(cx, WRAIL - 8, BRASS, 3)
    u.rect(x0 - 4, WRAIL - 13, x0 + 1, WRAIL - 11, STEEL, 2)
    u.px(x0 - 4, WRAIL - 13, STEEL, 4)
    u.rect(x1 - 1, WRAIL - 13, x1 + 4, WRAIL - 11, STEEL, 2)
    u.px(x1 - 1, WRAIL - 13, STEEL, 4)
    u.outline()
    b.blit(u)
    wh = Buf(WW, WH)
    for cx in (x0 + 12, x1 - 12):
        small_wheel(wh, cx, WRAIL - 5, turn)
    wh.outline()
    b.blit(wh)


def tender_side(fr=0):
    b = Buf(WW, WH)
    wagon_under(b, fr * 45)
    t = Buf(WW, WH)
    y0, y1 = WRAIL - 36, WRAIL - 14
    plate(t, 6, y0, 77, y1, DARK, 3)
    t.rect(6, y0, 77, y0 + 2, DARK, 4)                              # a flared rim
    t.hline(5, 78, y0, DARK, 5)
    t.hline(6, 77, y0 + 3, DARK, 2)
    t.rect(8, y0 + 6, 75, y0 + 7, BRASS, 3)                          # a brass waist band
    t.hline(8, 75, y0 + 6, BRASS, 5)
    rivet_row(t, 9, 75, y1 - 2, 4)
    rivet_col(t, 30, y0 + 9, y1 - 3, 4)
    rivet_col(t, 54, y0 + 9, y1 - 3, 4)
    grime(t, 7, y0 + 10, 76, y1 - 1, 21, 1.3)
    # the number, again
    t.rect(36, y0 + 10, 49, y0 + 18, BRASS, 3)
    t.hline(36, 49, y0 + 10, BRASS, 5)
    t.hline(36, 49, y0 + 18, BRASS, 1)
    for k, ch in enumerate('12'):
        for j, row in enumerate(DIGIT[ch]):
            for i, c in enumerate(row):
                if c == '#':
                    t.px(39 + k * 5 + i, y0 + 12 + j, DARK, 1)
    # coal heaped above the rim, with bones in it
    rnd = random.Random(5)
    for x in range(12, 72):
        h = int(3 + 4 * math.sin((x - 12) / 60.0 * math.pi) + rnd.random() * 2.2)
        for k in range(h):
            t.px(x, y0 - 1 - k, INK, 3 if k == h - 1 else (2 if rnd.random() < 0.7 else 1))
    for (x, y, L) in ((22, y0 - 5, 6), (44, y0 - 8, 7), (58, y0 - 5, 5)):
        t.hline(x, x + L, y, BONE, 4)
        t.px(x, y - 1, BONE, 5)
        t.px(x + L, y + 1, BONE, 3)
        t.px(x + L, y - 1, BONE, 4)
    for (x, y) in ((30, y0 - 4), (51, y0 - 6), (66, y0 - 3)):
        t.px(x, y, PORTAL, 4)
    # a ladder at the back
    t.vline(9, y0 + 4, y1, STEEL, 3)
    t.vline(13, y0 + 4, y1, STEEL, 2)
    for y in range(y0 + 6, y1, 4):
        t.hline(9, 13, y, STEEL, 4)
    t.outline()
    b.blit(t)
    return b


def crate_on(b, x, y, w=11, h=9, seed=0):
    """A small crate with its base at y."""
    plate(b, x, y - h + 1, x + w - 1, y, WOOD, 3)
    b.line(x + 1, y - 1, x + w - 2, y - h + 2, WOOD, 2)
    b.hline(x, x + w - 1, y - h + 1, WOOD, 5)
    b.px(x + w - 3, y - h + 3, KHAKI, 4)
    b.px(x + w - 4, y - h + 3, KHAKI, 4)


def barrel_on(b, x, y, h=11):
    """A barrel standing with its base at y."""
    for yy in range(y - h + 1, y + 1):
        t = (yy - (y - h / 2.0)) / (h / 2.0)
        hw = 3 if abs(t) > 0.7 else 4
        for xx in range(x - hw, x + hw + 1):
            b.px(xx, yy, RUST, cyl_shade((xx - x) / (hw + 0.6)))
    for yy in (y - h + 3, y - 2):
        for xx in range(x - 4, x + 5):
            g = b.get(xx, yy)
            if g:
                b.px(xx, yy, STEEL, max(2, g[1]))
    b.hline(x - 2, x + 2, y - h + 1, RUST, 5)


def wagon_side(fr=0, bare=False):
    b = Buf(WW, WH)
    wagon_under(b, fr * 45 + 15)
    t = Buf(WW, WH)
    y0, y1 = WRAIL - 27, WRAIL - 14
    if not bare:
        # the load, standing behind the near side
        ld = Buf(WW, WH)
        crate_on(ld, 12, y0 + 2, 13, 11)
        crate_on(ld, 27, y0 + 2, 11, 9)
        crate_on(ld, 21, y0 - 8, 11, 8)
        barrel_on(ld, 45, y0 + 2, 12)
        barrel_on(ld, 55, y0 + 2, 12)
        crate_on(ld, 62, y0 + 2, 12, 12)
        barrel_on(ld, 50, y0 - 9, 10)
        ld.outline()
        t.blit(ld)
        # a rope over it
        t.line(10, y0, 24, y0 - 16, KHAKI, 3)
        t.line(24, y0 - 16, 40, y0 - 2, KHAKI, 2)
        t.line(40, y0 - 2, 51, y0 - 19, KHAKI, 3)
        t.line(51, y0 - 19, 74, y0, KHAKI, 2)
    side = Buf(WW, WH)
    for k, x in enumerate(range(7, 77, 7)):
        plate(side, x, y0, min(76, x + 6), y1, BURLAP if k % 3 else WOOD, 3)
    side.hline(7, 76, y0, WOOD, 5)
    for x in (7, 30, 53, 75):
        side.rect(x, y0 - 2, x + 1, y1, DARK, 3)                    # iron stakes
        side.px(x, y0 - 2, DARK, 5)
    side.hline(7, 76, y1 - 3, DARK, 2)
    rivet_row(side, 9, 75, y1 - 3, 6)
    grime(side, 8, y0 + 4, 75, y1, 33, 0.8, ramps=(BURLAP, WOOD))
    if bare:
        # what was left: a broken board, a rope end
        for x in range(38, 45):
            for y in range(y0, y0 + 5 - (x % 3)):
                side.erase(x, y)
        side.line(60, y0 - 1, 66, y0 + 6, KHAKI, 3)
    side.outline()
    t.blit(side)
    b.blit(t)
    return b


def van_side(fr=0):
    b = Buf(WW, WH)
    wagon_under(b, fr * 45 + 30)
    t = Buf(WW, WH)
    y0, y1 = WRAIL - 40, WRAIL - 14
    # the body: boards, a window with the wrong light in it, a door
    for k, x in enumerate(range(14, 76, 5)):
        plate(t, x, y0, min(76, x + 4), y1, RED if k % 4 else RUST, 2 if k % 4 else 3)
    grime(t, 15, y0 + 10, 75, y1, 44, 1.0, ramps=(RED, RUST))
    t.rect(14, y1 - 2, 76, y1, DARK, 2)
    t.hline(14, 76, y1 - 2, DARK, 4)
    t.rect(40, y0 + 6, 53, y0 + 16, BRASS, 2)
    t.hline(40, 53, y0 + 6, BRASS, 4)
    t.rect(42, y0 + 8, 51, y0 + 14, PORTAL, 2)
    t.rect(42, y0 + 11, 46, y0 + 14, PORTAL, 3)
    t.px(43, y0 + 13, PORTAL, 5)
    t.vline(47, y0 + 8, y0 + 14, BRASS, 2)
    t.rect(60, y0 + 5, 70, y1 - 3, RUST, 2)                           # the door
    t.vline(60, y0 + 5, y1 - 3, RUST, 4)
    t.px(68, y0 + 15, BRASS, 5)
    # the veranda at the back, with a rail and the tail lamp
    t.rect(6, y1 - 2, 14, y1, DARK, 2)
    t.vline(7, y1 - 14, y1 - 3, STEEL, 3)
    t.hline(7, 13, y1 - 14, STEEL, 4)
    t.hline(7, 13, y1 - 8, STEEL, 2)
    t.rect(9, y1 - 20, 12, y1 - 16, RED, 3 + (fr % 2))
    t.px(10, y1 - 19, EYEWHITE if fr % 2 else RED, 5)
    t.hline(9, 12, y1 - 21, BRASS, 4)
    # the roof, and the lookout on top of it
    for x in range(4, 80):
        tt = (x - 42) / 38.0
        top = y0 - 4 + int(round(tt * tt * 3))
        t.vline(x, top, top + 2, DARK, 3)
        t.px(x, top, DARK, 5 if x < 60 else 4)
        t.px(x, top + 2, DARK, 1)
    plate(t, 30, y0 - 13, 50, y0 - 4, RED, 2)
    t.rect(33, y0 - 11, 38, y0 - 7, PORTAL, 2)
    t.rect(42, y0 - 11, 47, y0 - 7, PORTAL, 1)
    t.px(34, y0 - 8, PORTAL, 4)
    for x in range(27, 54):
        t.px(x, y0 - 15, DARK, 4)
        t.px(x, y0 - 14, DARK, 2)
    t.rect(70, y0 - 9, 72, y0 - 5, DARK, 3)                           # a stove pipe
    t.hline(69, 73, y0 - 10, DARK, 4)
    t.outline()
    b.blit(t)
    return b


# --------------------------------------------------------------- the train seen along the track

VW, VH = 52, 134
VCX = 26
ENG_L = 54                  # how much ground the engine covers when it runs up or down the screen
WAG_L = 46


def stack_front(b, cx, base, lift=0):
    """The balloon stack standing up, seen from the front or the back."""
    sy0, sy1 = base - 26 - lift, base
    for y in range(sy0, sy1 + 1):
        t = (y - sy0) / float(sy1 - sy0)
        if t < 0.10:
            hw = 5.5
        elif t < 0.38:
            hw = 5.5 + math.sin((t - 0.10) / 0.28 * math.pi / 2) * 3.0
        elif t < 0.80:
            hw = 8.5 - (t - 0.38) / 0.42 * 5.2
        else:
            hw = 3.3
        for x in range(int(math.ceil(cx - hw)), int(math.floor(cx + hw)) + 1):
            b.px(x, y, DARK, cyl_shade((x - cx) / (hw + 0.5)))
    b.hline(cx - 5, cx + 5, sy0, BRASS, 4)
    b.hline(cx - 5, cx + 5, sy0 + 1, BRASS, 2)
    b.px(cx - 5, sy0, BRASS, 5)
    b.px(cx - 4, sy0, BRASS, 5)
    b.hline(cx - 3, cx + 3, sy0 - 1, BRASS, 3)                     # the far lip, and the dark inside it
    b.hline(cx - 3, cx + 3, sy0, INK, 1)
    return sy0


def roof_v(b, x0, x1, y0, y1, ramp=DARK, dark=0):
    """A shallow arched roof seen from above: a bright left edge, a sheen beside it, a dark right edge, seams across."""
    w = x1 - x0
    for x in range(x0, x1 + 1):
        k = x - x0
        s = 3
        if k == 1:
            s = 5
        elif 2 <= k <= 2 + w // 5:
            s = 4
        elif k >= w - 3:
            s = 2
        if k == 0:
            s = 3
        if k == w:
            s = 1
        b.vline(x, y0, y1, ramp, max(1, s - dark))
    for y in range(y0 + 5, y1 - 2, 7):
        for x in range(x0 + 1, x1):
            g = b.get(x, y)
            b.px(x, y, ramp, max(1, g[1] - 1))
    for x in range(x0, x1 + 1):
        g = b.get(x, y1)
        b.px(x, y1, ramp, max(1, g[1] - 1))
        g = b.get(x, y0)
        b.px(x, y0, ramp, min(5, g[1] + 1))


def jaw_front(b, top, open_px):
    """The cowcatcher from the front: a grin of bone under the buffer beam."""
    bot = top + 21 + min(open_px, 3)
    th = Buf(b.w, b.h)
    poly(th, [(VCX - 15, top), (VCX + 15, top), (VCX + 12, bot), (VCX - 12, bot)], INK, 1)
    if open_px >= 2:
        for (dx, dy, s) in ((0, 0, 4), (-1, 1, 2), (1, 1, 2), (0, 2, 3), (-4, 1, 2), (4, 0, 2)):
            th.px(VCX + dx, (top + bot) // 2 + dy, PORTAL, s + (1 if open_px >= 4 else 0))
    b.blit(th)
    j = Buf(b.w, b.h)
    # the lower jaw: a bar that sags in the middle, teeth standing on it
    for x in range(VCX - 13, VCX + 14):
        sag = int(round(2 - 2 * ((x - VCX) / 13.0) ** 2))
        j.px(x, bot + sag, BONE, 5)
        j.px(x, bot + sag + 1, BONE, 3)
        j.px(x, bot + sag + 2, BONE, 2)
    for k, x in enumerate(range(VCX - 11, VCX + 11, 4)):
        L = (6, 8, 9, 9, 8, 6)[k]
        sag = int(round(2 - 2 * ((x - VCX) / 13.0) ** 2))
        fang(j, x, bot + sag - 1, L, down=False)
    # the upper teeth, hanging from the beam
    j.rect(VCX - 14, top - 1, VCX + 14, top + 1, BONE, 3)
    j.hline(VCX - 14, VCX + 14, top - 1, BONE, 5)
    j.hline(VCX - 14, VCX + 14, top + 2, BONE, 2)
    for k, x in enumerate(range(VCX - 13, VCX + 13, 4)):
        L = (5, 7, 8, 8, 8, 7, 5)[k]
        fang(j, x, top + 3, L, down=True)
    j.outline()
    b.blit(j)


def engine_down(fr=0):
    """Coming down the screen, at you: the round door, the eye over it, the grin under it."""
    b = Buf(VW, VH)
    yb, yf = 66, 120
    # the cab: its roof from above, its front wall with two spectacle glasses
    cab = Buf(VW, VH)
    roof_v(cab, 7, 45, yb - 64, yb - 64 + 15)
    cab.rect(23, yb - 62, 29, yb - 58, DARK, 2)
    cab.hline(23, 29, yb - 62, DARK, 5)
    plate(cab, 9, yb - 64 + 16, 43, yb - 64 + 32, DARK, 2)
    for x0 in (11, 36):
        cab.rect(x0, yb - 44, x0 + 5, yb - 37, BRASS, 3)
        cab.rect(x0 + 1, yb - 43, x0 + 4, yb - 38, PORTAL, 2 + (fr % 2))
        cab.px(x0 + 1, yb - 43, PORTAL, 5)
    cab.outline()
    b.blit(cab)
    # the boiler and smokebox from above
    bo = Buf(VW, VH)
    cyl_v(bo, VCX, yb + 16 - 49, yf - 12 - 49, 13, DARK)
    for y in (yb + 16 - 49 + 6, yb + 16 - 49 + 17):
        for x in range(13, 40):
            g = bo.get(x, y)
            if g:
                bo.px(x, y, BRASS, max(1, g[1] - 1))
    cyl_v(bo, VCX, yf - 12 - 50, yf - 50, 14, DARK, dark=1)
    bo.outline()
    b.blit(bo)
    # the steam dome, in front of the cab
    dm = Buf(VW, VH)
    for y in range(yb - 40, yb - 30):
        t = (y - (yb - 40)) / 10.0
        hw = 4.5 if t > 0.4 else (2 + math.sqrt(max(0.0, 1 - (1 - t / 0.4) ** 2)) * 2.5)
        for x in range(int(math.ceil(VCX - hw)), int(math.floor(VCX + hw)) + 1):
            dm.px(x, y, BRASS, cyl_shade((x - VCX) / (hw + 0.5), ((-0.7, 3), (-0.3, 5), (0.05, 4), (0.5, 3), (0.8, 2), (9, 1))))
    dm.outline()
    b.blit(dm)
    # the cylinders, low at each side
    cy_ = Buf(VW, VH)
    for x0 in (4, 42):
        plate(cy_, x0, yf - 26, x0 + 5, yf - 14, DARK, 3)
        cy_.hline(x0, x0 + 5, yf - 26, BRASS, 4)
        cy_.px(x0 + 2, yf - 13, BRASS, 3)
    cy_.rect(10, yf - 8, 41, yf, DARK, 1)                           # the dark under it
    cy_.outline()
    b.blit(cy_)
    # the stack, standing behind the lamp
    st = Buf(VW, VH)
    stack_front(st, VCX, yf - 8 - 50, lift=(0, 1)[fr % 2])
    st.outline()
    b.blit(st)
    # the face: the smokebox door
    fc = Buf(VW, VH)
    fy = yf - 36
    fc.ellipse(VCX, fy, 14, 14, DARK, 2)
    for d in range(0, 360, 4):
        a = math.radians(d)
        s = 5 if 200 <= d <= 270 else (4 if 170 <= d < 200 or 270 < d <= 310 else (1 if 20 < d < 150 else 3))
        fc.px(VCX + math.cos(a) * 13.4, fy + math.sin(a) * 13.4, DARK, s)
    fc.ellipse(VCX, fy, 10.5, 10.5, DARK, 3)
    fc.ellipse(VCX - 1, fy - 1, 8, 8, DARK, 3)
    for d in range(0, 360, 30):
        a = math.radians(d + 15)
        fc.px(VCX + math.cos(a) * 12, fy + math.sin(a) * 12, STEEL, 4 if math.sin(a) < 0 else 2)
    for d in range(200, 290, 5):
        a = math.radians(d)
        fc.px(VCX + math.cos(a) * 9.6, fy + math.sin(a) * 9.6, DARK, 5)
    for d in range(20, 110, 5):
        a = math.radians(d)
        fc.px(VCX + math.cos(a) * 10, fy + math.sin(a) * 10, DARK, 1)
    fc.rect(VCX - 1, fy + 1, VCX + 1, fy + 3, BRASS, 4)              # the door's dart
    fc.px(VCX - 1, fy + 1, BRASS, 5)
    fc.line(VCX, fy + 4, VCX + 3, fy + 8, BRASS, 3)
    fc.vline(VCX - 10, fy - 3, fy + 3, STEEL, 3)                     # hinges
    grime(fc, VCX - 10, fy + 2, VCX + 10, fy + 12, 9, 1.4)
    fc.outline()
    b.blit(fc)
    # the buffer beam
    bm = Buf(VW, VH)
    plate(bm, 7, yf - 23, 45, yf - 17, RED, 3)
    for x in (10, 41):
        bm.rect(x - 1, yf - 22, x + 1, yf - 18, STEEL, 3)
        bm.px(x - 1, yf - 22, STEEL, 5)
    bm.rect(VCX - 2, yf - 21, VCX + 2, yf - 19, DARK, 2)
    bm.outline()
    b.blit(bm)
    # the lantern, on the brow
    lm = Buf(VW, VH)
    lm.rect(VCX - 2, yf - 46, VCX + 2, yf - 44, BRASS, 2)
    lantern(lm, ('on', 'flare')[fr % 2], VCX, yf - 53, drum=False)
    lm.outline()
    b.blit(lm)
    jaw_front(b, yf - 16, (3, 4)[fr % 2])
    return b


def engine_up(fr=0):
    """Going up the screen, away: the back of the cab with the fire in it."""
    b = Buf(VW, VH)
    yb, yf = 128, 74            # the back is nearest
    # the boiler and smokebox, beyond the roof
    bo = Buf(VW, VH)
    cyl_v(bo, VCX, yf - 50, yf + 12 - 50, 14, DARK, dark=1)
    cyl_v(bo, VCX, yf + 12 - 49, yb - 16 - 49, 13, DARK)
    for x in range(13, 40):
        g = bo.get(x, yf + 12 - 49 + 5)
        if g:
            bo.px(x, yf + 12 - 49 + 5, BRASS, max(1, g[1] - 1))
    bo.outline()
    b.blit(bo)
    st = Buf(VW, VH)
    stack_front(st, VCX, yf + 8 - 50, lift=(0, 1)[fr % 2])
    st.outline()
    b.blit(st)
    dm = Buf(VW, VH)
    for y in range(yb - 22 - 49 - 9, yb - 22 - 49 + 1):
        t = (y - (yb - 22 - 49 - 9)) / 10.0
        hw = 4.5 if t > 0.4 else (2 + math.sqrt(max(0.0, 1 - (1 - t / 0.4) ** 2)) * 2.5)
        for x in range(int(math.ceil(VCX - hw)), int(math.floor(VCX + hw)) + 1):
            dm.px(x, y, BRASS, cyl_shade((x - VCX) / (hw + 0.5), ((-0.7, 3), (-0.3, 5), (0.05, 4), (0.5, 3), (0.8, 2), (9, 1))))
    dm.outline()
    b.blit(dm)
    # under the footplate: frames, the ashpan glowing, wheels edge on, the coupler
    un = Buf(VW, VH)
    un.rect(11, yb - 22, 41, yb - 2, DARK, 1)
    for x0 in (10, 39):
        un.rect(x0, yb - 20, x0 + 2, yb, STEEL, 2)
        un.vline(x0, yb - 20, yb, STEEL, 4)
    plate(un, 17, yb - 20, 35, yb - 8, DARK, 2)
    f = (1, 2)[fr % 2]
    for k, y in enumerate((yb - 18, yb - 15, yb - 12)):
        un.hline(19, 33, y, PORTAL, (2, 3, 4)[f] if k != 1 else (3, 4, 5)[f])
    un.rect(VCX - 2, yb - 7, VCX + 2, yb - 4, STEEL, 2)
    un.px(VCX - 2, yb - 7, STEEL, 4)
    un.outline()
    b.blit(un)
    # the cab: roof from above, then the back wall
    cab = Buf(VW, VH)
    roof_v(cab, 7, 45, yb - 16 - 64, yb - 64)
    cab.rect(23, yb - 76, 29, yb - 72, DARK, 2)
    cab.hline(23, 29, yb - 76, DARK, 5)
    plate(cab, 9, yb - 63, 43, yb - 22, DARK, 3)
    cab.rect(9, yb - 24, 43, yb - 22, DARK, 2)
    cab.hline(9, 43, yb - 24, DARK, 5)
    rivet_row(cab, 11, 42, yb - 27, 4)
    grime(cab, 10, yb - 40, 42, yb - 25, 12, 1.2)
    # the doorway, and the firebox door inside it
    cab.rect(18, yb - 56, 34, yb - 25, INK, 1)
    cab.rect(17, yb - 57, 35, yb - 57, BRASS, 4)
    cab.vline(17, yb - 56, yb - 25, BRASS, 3)
    cab.vline(35, yb - 56, yb - 25, BRASS, 2)
    for y in range(yb - 46, yb - 26):
        for x in range(19, 34):
            d = math.hypot(x - VCX, (y - (yb - 34)) * 0.9)
            if d < 3.5 + f:
                cab.px(x, y, PORTAL, 5 if d < 2 else 4)
            elif d < 6 + f:
                cab.px(x, y, PORTAL, 3)
            elif d < 8.5 + f:
                cab.px(x, y, PORTAL, 1 + (1 if f == 2 else 0))
    cab.hline(22, 30, yb - 34, INK, 2)                                # the door's bars
    cab.vline(VCX, yb - 39, yb - 29, INK, 2)
    for x0 in (11, 38):
        cab.rect(x0, yb - 54, x0 + 3, yb - 47, BRASS, 3)
        cab.rect(x0 + 1, yb - 53, x0 + 2, yb - 48, PORTAL, 2 + (fr % 2))
    cab.outline()
    b.blit(cab)
    return b


WVW, WVH = 44, 100
WVX = 22


def wagon_v_under(b, ys, wide=30):
    """The end of a wagon's frame: buffer beam, coupler, wheels edge on."""
    u = Buf(WVW, WVH)
    u.rect(WVX - 12, ys - 10, WVX + 12, ys - 2, DARK, 1)
    for x0 in (WVX - 13, WVX + 11):
        u.rect(x0, ys - 10, x0 + 2, ys, STEEL, 2)
        u.vline(x0, ys - 10, ys, STEEL, 4)
    plate(u, WVX - wide // 2, ys - 14, WVX + wide // 2, ys - 10, DARK, 2)
    u.rect(WVX - 2, ys - 9, WVX + 2, ys - 6, STEEL, 2)
    u.px(WVX - 2, ys - 9, STEEL, 4)
    for x in (WVX - 11, WVX + 11):
        u.px(x, ys - 12, STEEL, 4)
    u.outline()
    b.blit(u)


def tender_v():
    b = Buf(WVW, WVH)
    ys, yn, h = 92, 92 - WAG_L, 36
    wagon_v_under(b, ys)
    t = Buf(WVW, WVH)
    # the top: a rim round a well of coal
    t.rect(WVX - 15, yn - h, WVX + 15, ys - h, DARK, 3)
    t.vline(WVX - 15, yn - h, ys - h, DARK, 5)
    t.vline(WVX - 14, yn - h, ys - h, DARK, 4)
    t.vline(WVX + 15, yn - h, ys - h, DARK, 2)
    t.hline(WVX - 15, WVX + 15, yn - h, DARK, 4)
    rnd = random.Random(8)
    for y in range(yn - h + 2, ys - h - 1):
        for x in range(WVX - 12, WVX + 13):
            d = math.hypot((x - WVX) / 12.0, (y - (yn + ys) / 2.0 + h) / (WAG_L / 2.0))
            s = 3 if (d < 0.5 and rnd.random() < 0.5) else (2 if rnd.random() < 0.6 else 1)
            t.px(x, y, INK, s)
    for (x, y, L) in ((WVX - 7, yn - h + 10, 6), (WVX + 1, yn - h + 22, 7), (WVX - 9, yn - h + 33, 5)):
        t.hline(x, x + L, y, BONE, 4)
        t.px(x, y - 1, BONE, 5)
        t.px(x + L, y + 1, BONE, 3)
    for (x, y) in ((WVX + 6, yn - h + 8), (WVX - 3, yn - h + 28), (WVX + 8, yn - h + 37)):
        t.px(x, y, PORTAL, 4)
    # the end wall
    plate(t, WVX - 15, ys - h + 1, WVX + 15, ys - 15, DARK, 3)
    t.rect(WVX - 15, ys - h + 1, WVX + 15, ys - h + 3, DARK, 4)
    t.hline(WVX - 15, WVX + 15, ys - h + 1, DARK, 5)
    t.rect(WVX - 13, ys - h + 6, WVX + 13, ys - h + 7, BRASS, 3)
    t.hline(WVX - 13, WVX + 13, ys - h + 6, BRASS, 5)
    rivet_row(t, WVX - 13, WVX + 13, ys - 17, 4)
    grime(t, WVX - 14, ys - h + 9, WVX + 14, ys - 16, 23, 1.3)
    t.vline(WVX - 3, ys - h + 9, ys - 16, STEEL, 3)                 # a ladder
    t.vline(WVX + 3, ys - h + 9, ys - 16, STEEL, 2)
    for y in range(ys - h + 10, ys - 16, 4):
        t.hline(WVX - 3, WVX + 3, y, STEEL, 4)
    t.outline()
    b.blit(t)
    return b


def wagon_v(bare=False):
    b = Buf(WVW, WVH)
    ys, yn, h = 92, 92 - WAG_L, 27
    wagon_v_under(b, ys)
    t = Buf(WVW, WVH)
    # the floor of the wagon between its sides, seen from above
    t.rect(WVX - 15, yn - h, WVX + 15, ys - h, WOOD, 2)
    for y in range(yn - h, ys - h, 5):
        t.hline(WVX - 13, WVX + 13, y, WOOD, 1)
    t.vline(WVX - 15, yn - h, ys - h, WOOD, 5)
    t.vline(WVX - 14, yn - h, ys - h, BURLAP, 4)
    t.vline(WVX + 15, yn - h, ys - h, BURLAP, 2)
    t.vline(WVX + 14, yn - h, ys - h, BURLAP, 3)
    t.hline(WVX - 15, WVX + 15, yn - h, WOOD, 4)
    t.outline()
    b.blit(t)
    if not bare:
        ld = Buf(WVW, WVH)
        base = yn - h
        crate_on(ld, WVX - 12, base + 13, 12, 11)
        barrel_on(ld, WVX + 7, base + 13, 11)
        ld.outline()
        b.blit(ld)
        ld = Buf(WVW, WVH)
        barrel_on(ld, WVX - 8, base + 27, 12)
        crate_on(ld, WVX - 1, base + 28, 13, 12)
        crate_on(ld, WVX - 5, base + 16, 10, 8)
        ld.outline()
        b.blit(ld)
        ld = Buf(WVW, WVH)
        crate_on(ld, WVX - 13, base + 42, 11, 10)
        barrel_on(ld, WVX + 2, base + 42, 12)
        barrel_on(ld, WVX + 10, base + 43, 11)
        ld.outline()
        b.blit(ld)
        b.line(WVX - 14, base + 20, WVX + 14, base + 30, KHAKI, 3)
    e = Buf(WVW, WVH)
    for k, x in enumerate(range(WVX - 15, WVX + 15, 6)):
        plate(e, x, ys - h + 1, min(WVX + 15, x + 5), ys - 15, BURLAP if k % 2 else WOOD, 3)
    e.hline(WVX - 15, WVX + 15, ys - h + 1, WOOD, 5)
    for x in (WVX - 15, WVX + 14):
        e.rect(x, ys - h - 1, x + 1, ys - 15, DARK, 3)
        e.px(x, ys - h - 1, DARK, 5)
    e.hline(WVX - 15, WVX + 15, ys - 18, DARK, 2)
    grime(e, WVX - 14, ys - h + 4, WVX + 14, ys - 15, 31, 0.9, ramps=(BURLAP, WOOD))
    if bare:
        for x in range(WVX + 2, WVX + 8):
            for y in range(ys - h + 1, ys - h + 5 - (x % 3)):
                e.erase(x, y)
    e.outline()
    b.blit(e)
    return b


def van_v(fr=0):
    b = Buf(WVW, WVH)
    ys, yn, h = 92, 92 - WAG_L, 40
    wagon_v_under(b, ys)
    t = Buf(WVW, WVH)
    # the roof from above, the lookout standing on it
    roof_v(t, WVX - 17, WVX + 17, yn - h - 4, ys - h - 4)
    t.rect(WVX + 9, yn - h + 2, WVX + 11, yn - h + 4, DARK, 4)       # the stove pipe
    t.outline()
    b.blit(t)
    lk = Buf(WVW, WVH)
    ly = (yn + ys) // 2 - h - 4
    roof_v(lk, WVX - 10, WVX + 10, ly - 18, ly - 6, dark=0)
    plate(lk, WVX - 9, ly - 5, WVX + 9, ly + 3, RED, 2)
    lk.rect(WVX - 7, ly - 3, WVX - 2, ly + 1, PORTAL, 2)
    lk.rect(WVX + 2, ly - 3, WVX + 7, ly + 1, PORTAL, 1)
    lk.px(WVX - 6, ly, PORTAL, 4)
    lk.outline()
    b.blit(lk)
    # the end wall: boards, a door with a glass, the tail lamp
    e = Buf(WVW, WVH)
    for k, x in enumerate(range(WVX - 15, WVX + 15, 5)):
        plate(e, x, ys - h - 3, min(WVX + 15, x + 4), ys - 15, RED if k % 3 else RUST, 2 if k % 3 else 3)
    for x in range(WVX - 15, WVX + 16):
        tt = (x - WVX) / 15.0
        for y in range(ys - h - 3, ys - h - 3 + int(round(tt * tt * 3))):
            e.erase(x, y)
    grime(e, WVX - 14, ys - h + 8, WVX + 14, ys - 15, 45, 1.0, ramps=(RED, RUST))
    e.rect(WVX - 5, ys - h + 2, WVX + 5, ys - 15, RUST, 2)
    e.vline(WVX - 5, ys - h + 2, ys - 15, RUST, 4)
    e.rect(WVX - 3, ys - h + 4, WVX + 3, ys - h + 10, BRASS, 2)
    e.rect(WVX - 2, ys - h + 5, WVX + 2, ys - h + 9, PORTAL, 2)
    e.px(WVX - 2, ys - h + 8, PORTAL, 4)
    e.px(WVX + 3, ys - h + 14, BRASS, 5)
    e.rect(WVX + 9, ys - h + 6, WVX + 12, ys - h + 10, RED, 3 + (fr % 2))
    e.px(WVX + 10, ys - h + 7, EYEWHITE if fr % 2 else RED, 5)
    e.hline(WVX + 9, WVX + 12, ys - h + 5, BRASS, 4)
    e.outline()
    b.blit(e)
    # the veranda rail across the end
    r = Buf(WVW, WVH)
    r.hline(WVX - 15, WVX + 15, ys - 24, STEEL, 4)
    for x in range(WVX - 15, WVX + 16, 6):
        r.vline(x, ys - 24, ys - 15, STEEL, 3)
    r.outline()
    b.blit(r)
    return b


# --------------------------------------------------------------- the cut and its furniture

def shard(b, x, y0, y1, lean, w=3, bright=0):
    """A crooked post of rootglass: faceted, lit on the left."""
    for y in range(y0, y1 + 1):
        t = (y - y0) / float(max(1, y1 - y0))
        xx = x + int(round(lean * (1 - t) ** 2 + math.sin(t * 7 + x) * 0.8))
        ww = max(1, int(round(w * (0.35 + 0.65 * min(1.0, t * 2.2)))))
        for k in range(ww):
            s = (5, 3, 2, 2)[min(3, k)] if ww > 1 else 4
            if int(t * 9) % 3 == 0 and k == 1:
                s = 4
            b.px(xx + k, y, PORTAL, min(5, s + bright))
    b.px(x + lean, y0 - 1, PORTAL, 5)


def gate_h(fr):
    """The veil a line begins and ends at, seen edge on (a line that runs across the screen)."""
    b = Buf(24, 68)
    rnd = random.Random(40 + fr)
    op = (0, 1, 2, 3)[fr]
    back = Buf(24, 68)
    shard(back, 13, 10, 60, 2, 3)
    shard(back, 16, 34, 61, 3, 2)
    back.outline()
    b.blit(back)
    if op:
        c = Buf(24, 68)
        for y in range(10, 61):
            hw = op * (1.1 + 0.5 * math.sin(y * 0.7 + fr * 2))
            for x in range(int(round(11 - hw)), int(round(11 + hw)) + 1):
                c.px(x, y, PORTAL, 5 if abs(x - 11) < 1 else (4 if rnd.random() < 0.6 else 3))
        for k in range(op * 3):
            c.px(11 + rnd.randint(-5, 5), rnd.randint(10, 60), EYEWHITE, 5)
        b.blit(c)
    front = Buf(24, 68)
    shard(front, 6, 6, 62, -2, 3)
    shard(front, 3, 40, 62, -2, 2)
    front.outline()
    b.blit(front)
    return b


def gate_v(fr):
    """The veil face on (a line that runs up or down the screen): an arch of wrong light."""
    b = Buf(56, 66)
    rnd = random.Random(50 + fr)
    op = (0, 1, 2, 3)[fr]
    if op:
        c = Buf(56, 66)
        for y in range(10, 62):
            t = (y - 10) / 52.0
            hw = (17 if t > 0.25 else 17 * math.sqrt(max(0.0, 1 - (1 - t / 0.25) ** 2))) * (0.35 + 0.22 * op)
            for x in range(int(round(28 - hw)), int(round(28 + hw)) + 1):
                d = abs(x - 28) / max(1.0, hw)
                v = rnd.random()
                c.px(x, y, PORTAL, 5 if (d > 0.84 or v < 0.07) else (2 if v < 0.5 else 3))
        for k in range(4 + op * 3):
            c.px(28 + rnd.randint(-12, 12), rnd.randint(14, 58), EYEWHITE, 5)
        b.blit(c)
    posts = Buf(56, 66)
    shard(posts, 7, 5, 62, 6, 4)
    shard(posts, 3, 38, 62, 3, 3)
    shard(posts, 13, 46, 62, 2, 2)
    shard(posts, 45, 4, 62, -5, 4)
    shard(posts, 50, 36, 62, -3, 3)
    shard(posts, 41, 48, 62, -1, 2)
    posts.outline()
    b.blit(posts)
    return b


def lever(fr):
    """A switch lever on its stand. Frames: thrown left, thrown right, then the same two spent."""
    b = Buf(28, 36)
    right = fr % 2 == 1
    spent = fr >= 2
    st = Buf(28, 36)
    plate(st, 6, 27, 21, 31, DARK, 3)                                # the base casting
    st.rect(9, 23, 18, 26, DARK, 2)
    st.hline(9, 18, 23, DARK, 4)
    for x in (8, 19):
        st.px(x, 29, STEEL, 4)
    st.rect(11, 18, 16, 22, DARK, 3)                                 # the quadrant
    st.hline(11, 16, 18, STEEL, 4)
    st.outline()
    b.blit(st)
    # the target: a disc that shows which way the points lie
    tg = Buf(28, 36)
    tg.vline(22, 8, 26, STEEL, 3)
    tg.ellipse(22, 7, 3.2, 3.2, RED if spent else BONE, 2 if spent else 4)
    tg.px(21, 6, RED if spent else EYEWHITE, 4 if spent else 5)
    if not spent:
        tg.px(22, 7, PORTAL, 4)
    tg.outline()
    b.blit(tg)
    lv = Buf(28, 36)
    x1 = 20 if right else 6
    thick(lv, 13, 21, x1, 6, STEEL, 3, 2)
    lv.line(13, 20, x1, 5, STEEL, 5)
    lv.rect(x1 - 1, 3, x1 + 1, 7, BRASS, 3 if spent else 4)
    lv.px(x1 - 1, 3, BRASS, 5)
    lv.outline()
    b.blit(lv)
    return b


def buffer_h():
    """A buffer stop from the side: what the train meets when the points are thrown."""
    b = Buf(36, 34)
    f = Buf(36, 34)
    thick(f, 6, 30, 22, 10, STEEL, 2, 2)                              # rails bent up into a frame
    thick(f, 26, 30, 22, 10, STEEL, 3, 2)
    f.hline(4, 30, 30, STEEL, 3)
    f.hline(4, 30, 31, STEEL, 2)
    f.outline()
    b.blit(f)
    bm = Buf(36, 34)
    plate(bm, 20, 7, 27, 17, RED, 3)
    bm.rect(21, 9, 26, 10, BONE, 4)
    bm.rect(28, 9, 31, 11, STEEL, 3)                                 # the buffer itself, facing the train
    bm.rect(31, 7, 32, 13, STEEL, 4)
    bm.px(31, 7, STEEL, 5)
    bm.outline()
    b.blit(bm)
    return b


def buffer_v():
    """A buffer stop face on."""
    b = Buf(40, 34)
    f = Buf(40, 34)
    for x in (9, 30):
        f.rect(x, 12, x + 1, 31, STEEL, 3)
        f.vline(x, 12, 31, STEEL, 4)
    thick(f, 4, 31, 10, 16, STEEL, 2, 2)
    thick(f, 35, 31, 30, 16, STEEL, 2, 2)
    f.outline()
    b.blit(f)
    bm = Buf(40, 34)
    plate(bm, 5, 8, 34, 16, RED, 3)
    bm.rect(7, 10, 32, 11, BONE, 4)
    for x in (11, 28):
        bm.ellipse(x, 12, 3, 3, STEEL, 3)
        bm.px(x - 1, 11, STEEL, 5)
        bm.px(x + 1, 13, STEEL, 2)
    bm.outline()
    b.blit(bm)
    return b


def post(fr):
    """A crossing signal: a crossbuck over two lamps that take turns. Frames: dark, left, right."""
    b = Buf(26, 50)
    p = Buf(26, 50)
    p.rect(12, 12, 13, 45, STEEL, 3)
    p.vline(12, 12, 45, STEEL, 4)
    p.rect(9, 44, 16, 46, DARK, 2)
    p.hline(9, 16, 44, DARK, 4)
    p.outline()
    b.blit(p)
    x_ = Buf(26, 50)
    thick(x_, 4, 3, 21, 13, BONE, 4, 2)
    thick(x_, 21, 3, 4, 13, BONE, 3, 2)
    x_.px(4, 3, BONE, 5)
    x_.px(12, 8, DARK, 2)
    x_.px(13, 8, DARK, 2)
    x_.outline()
    b.blit(x_)
    lm = Buf(26, 50)
    lm.rect(5, 19, 20, 20, DARK, 3)
    for k, cx in enumerate((6, 19)):
        lit = fr == k + 1
        lm.ellipse(cx, 20, 3.4, 3.4, DARK, 2)
        lm.ellipse(cx, 20, 2.2, 2.2, RED if not lit else EMBER, 2 if not lit else 4)
        if lit:
            lm.px(cx, 20, EYEWHITE, 5)
            lm.px(cx - 1, 19, EMBER, 5)
        lm.hline(cx - 3, cx + 3, 16, DARK, 4)                         # a hood
    lm.outline()
    b.blit(lm)
    # the bell on top
    bl = Buf(26, 50)
    bl.rect(11, 0, 14, 2, BRASS, 4)
    bl.px(11, 0, BRASS, 5)
    bl.hline(10, 15, 3, BRASS, 3)
    bl.outline()
    b.blit(bl)
    return b


def tower(fr):
    """The water tower at the halt. Frames: spout up, spout down."""
    b = Buf(52, 80)
    lg = Buf(52, 80)
    for (x0, x1) in ((10, 6), (40, 44), (20, 18), (30, 32)):
        thick(lg, x0, 40, x1, 74, BURLAP, 2 if x0 in (20, 30) else 3, 2)
    lg.line(8, 60, 42, 46, BURLAP, 2)
    lg.line(42, 60, 8, 46, BURLAP, 2)
    lg.hline(7, 43, 56, WOOD, 2)
    lg.outline()
    b.blit(lg)
    tk = Buf(52, 80)
    for y in range(10, 41):
        for x in range(6, 45):
            tk.px(x, y, WOOD if (x // 4) % 3 else BURLAP, cyl_shade((x - 25) / 20.5, ((-0.8, 2), (-0.55, 4), (-0.35, 5), (0.0, 4), (0.45, 3), (0.8, 2), (9, 1))))
    for y in (15, 26, 37):
        for x in range(6, 45):
            g = tk.get(x, y)
            tk.px(x, y, STEEL, max(2, g[1] - 1))
    for x in range(4, 47):
        t = (x - 25) / 21.0
        top = 4 + int(round(t * t * 5))
        tk.vline(x, top, 9, DARK, 3 if x < 30 else 2)
        tk.px(x, top, DARK, 5 if x < 26 else 4)
    tk.px(25, 2, BRASS, 4)
    tk.px(25, 3, BRASS, 3)
    grime(tk, 8, 28, 43, 40, 61, 0.8, ramps=(WOOD, BURLAP))
    for (x, y, L) in ((14, 30, 6), (33, 22, 9)):                     # wet streaks, the wrong colour
        tk.vline(x, y, y + L, PORTAL, 2)
    tk.px(14, 30, PORTAL, 4)
    tk.outline()
    b.blit(tk)
    sp = Buf(52, 80)
    if fr == 0:
        thick(sp, 40, 36, 49, 24, DARK, 3, 3)
        sp.px(49, 23, STEEL, 4)
    else:
        thick(sp, 40, 36, 50, 44, DARK, 3, 3)
        sp.px(50, 46, PORTAL, 4)
        sp.px(50, 49, PORTAL, 3)
    sp.line(42, 12, 47, 26 if fr == 0 else 36, KHAKI, 2)              # the pull chain
    sp.outline()
    b.blit(sp)
    return b


def bed_h():
    """A length of the old roadbed: ballast, and the ghosts of sleepers (flat on the ground)."""
    b = Buf(32, 30)
    rnd = random.Random(77)
    for y in range(3, 27):
        for x in range(32):
            edge = min(y - 3, 26 - y)
            if edge < 2 and rnd.random() < 0.5 - edge * 0.2:
                continue
            v = rnd.random()
            b.px(x, y, STONE, 2 if v < 0.55 else (3 if v < 0.9 else 1))
    for x0 in (3, 11, 19, 27):
        for y in range(6, 24):
            if rnd.random() < 0.85:
                b.px(x0, y, BURLAP, 1)
            if rnd.random() < 0.7:
                b.px(x0 + 1, y, BURLAP, 2)
            if rnd.random() < 0.5:
                b.px(x0 + 2, y, BURLAP, 1)
    for x in range(32):
        if rnd.random() < 0.25:
            b.px(x, 9, RUST, 2)
        if rnd.random() < 0.25:
            b.px(x, 21, RUST, 2)
    return b


def platform():
    """The halt's platform: a low deck of sleepers."""
    b = Buf(72, 26)
    d = Buf(72, 26)
    for k, x in enumerate(range(2, 70, 6)):
        plate(d, x, 4, x + 5, 16, BURLAP if k % 3 else WOOD, 3)
    d.rect(2, 17, 69, 21, WOOD, 1)
    d.hline(2, 69, 17, WOOD, 2)
    for x in (6, 34, 62):
        d.rect(x, 18, x + 2, 23, BURLAP, 2)
    grime(d, 3, 6, 68, 16, 17, 0.5, ramps=(BURLAP, WOOD))
    for x in range(40, 47):
        for y in range(4, 8 - (x % 2)):
            d.erase(x, y)
    d.outline()
    b.blit(d)
    return b


def crate(fr=0):
    b = Buf(22, 24)
    c = Buf(22, 24)
    plate(c, 3, 3, 18, 9, WOOD, 4)                                    # the lid, seen from above
    c.line(4, 8, 17, 4, WOOD, 3)
    plate(c, 3, 10, 18, 20, WOOD, 3)
    c.line(4, 19, 17, 11, WOOD, 2)
    c.line(4, 11, 17, 19, WOOD, 2)
    c.rect(3, 10, 4, 20, BURLAP, 3)
    c.rect(17, 10, 18, 20, BURLAP, 2)
    c.rect(8, 13, 13, 16, KHAKI, 4)
    c.px(9, 14, DARK, 2)
    c.px(11, 15, DARK, 2)
    if fr:
        for (x, y) in ((6, 12), (7, 13), (7, 14), (15, 18), (14, 17), (10, 5), (11, 6)):
            c.px(x, y, INK, 2)
        c.px(12, 10, PORTAL, 3)
    c.outline()
    b.blit(c)
    return b


def barrel(fr=0):
    b = Buf(18, 24)
    c = Buf(18, 24)
    barrel_on(c, 9, 20, 15)
    c.ellipse(9, 6, 4, 2, RUST, 4)
    c.ellipse(9, 6, 2.5, 1, RUST, 2)
    c.px(8, 6, PORTAL, 4 if fr else 3)
    if fr:
        c.vline(11, 8, 14, PORTAL, 3)
        c.px(11, 15, PORTAL, 5)
    c.outline()
    b.blit(c)
    return b


def splinters():
    b = Buf(26, 16)
    rnd = random.Random(3)
    for k in range(9):
        x, y = rnd.randint(3, 20), rnd.randint(3, 12)
        L = rnd.randint(3, 6)
        dx = rnd.choice((-1, 0, 1))
        for t in range(L):
            b.px(x + t, y + (t * dx) // 2, WOOD if k % 2 else BURLAP, 3 if t else 4)
    for k in range(5):
        b.px(rnd.randint(2, 23), rnd.randint(2, 13), STEEL, 3)
    b.outline()
    return b


def smoke(k):
    """Bone-white smoke: five sizes, smallest first."""
    b = Buf(24, 24)
    r = (2.5, 4, 5.5, 7, 8.5)[k]
    c = Buf(24, 24)
    rnd = random.Random(k)
    lobes = [(0, 0, r)] + [(math.cos(a) * r * 0.55, math.sin(a) * r * 0.5, r * 0.6) for a in (0.6, 2.4, 3.9, 5.3)][:k + 1]
    for (dx, dy, rr) in lobes:
        c.ellipse(12 + dx, 12 + dy, rr, rr * 0.9, BONE, 4)
    for (dx, dy, rr) in lobes:
        c.ellipse(12 + dx - rr * 0.25, 12 + dy - rr * 0.3, rr * 0.55, rr * 0.5, BONE, 5)
    for y in range(24):
        for x in range(24):
            g = c.get(x, y)
            if g and g[1] == 4 and c.get(x, y + 1) is None:
                c.px(x, y, BONE, 3)
    if k >= 3:
        # it thins as it spreads
        for y in range(24):
            for x in range(24):
                if c.get(x, y) and (x + y) % 2 == 0 and rnd.random() < 0.18 * (k - 2):
                    c.erase(x, y)
    b.blit(c)
    return b


def steam(fr):
    """A jet of steam from the cylinder cocks, blowing to the right (4 frames)."""
    b = Buf(40, 20)
    L = (10, 20, 30, 34)[fr]
    for k in range(0, L, 4):
        t = k / 34.0
        r = 1.5 + t * 5
        if fr == 3 and k < 10:
            continue
        puff(b, 3 + k, 10 + math.sin(k * 0.9 + fr) * 1.5, r, 5 if t < 0.5 else 4)
    return b


def scorch():
    b = Buf(40, 20)
    rnd = random.Random(21)
    for y in range(20):
        for x in range(40):
            d = math.hypot((x - 20) / 19.0, (y - 10) / 9.0)
            if d < 1 and rnd.random() < 1.15 - d:
                b.px(x, y, INK, 2 if d < 0.5 else 3)
    for k in range(6):
        b.px(rnd.randint(8, 32), rnd.randint(5, 15), PORTAL, 2)
    return b


def remains():
    """Where it finally stopped: heeled over, the lamp out, the fire gone grey."""
    e = engine_side(turn=40, lamp='off', jaw=2, fire=0, squash=-1)
    b = tilt(e, -15, dy=3)
    out = Buf(FW, FH)
    # a bank of cinders it ploughed up
    rnd = random.Random(15)
    for x in range(8, 124):
        h = int(2 + 3 * math.sin((x - 8) / 116.0 * math.pi) + rnd.random() * 2)
        for k in range(h):
            out.px(x, FH - 3 - k, STONE, 2 if k < h - 1 else 3)
    out.outline()
    b.blit(out)
    # the teal is gone out of it
    b.recolor(PORTAL, STONE)
    for (x, y) in ((30, FH - 9), (31, FH - 10), (32, FH - 9), (96, FH - 8), (97, FH - 9)):
        b.px(x, y, BONE, 4)
    return b


def cinder(v):
    """The floor of the cut: ash and clinker."""
    b = Buf(16, 16)
    rnd = random.Random(900 + v)
    b.rect(0, 0, 15, 15, STONE, 2)
    for k in range(26):
        b.px(rnd.randint(0, 15), rnd.randint(0, 15), STONE, 1 if rnd.random() < 0.6 else 3)
    if v == 1:
        for k in range(5):
            x, y = rnd.randint(1, 13), rnd.randint(1, 13)
            b.px(x, y, DARK, 2)
            b.px(x + 1, y, DARK, 3)
    if v == 2:
        for (x, y) in ((4, 9), (5, 8), (5, 7), (11, 4), (11, 3)):
            b.px(x, y, OLIVE, 3)
        b.px(6, 6, OLIVE, 4)
    if v == 3:
        b.hline(2, 9, 11, RUST, 2)
        b.px(10, 11, RUST, 3)
    return b


CUT_PAL = build_palette({STONE: '#6b655f', DARK: '#3d3940', OLIVE: '#6f7450', RUST: '#7a4a36'})


# --------------------------------------------------------------- build

def build(pack):
    pack.ground = 'yards'
    pack.boss('switchback', frame, ANIMS, FW, FH, (OX, OY), pal=PAL)
    pack.prop('switchback_tender', [tender_side(f) for f in range(2)], (WOX, WOY), pal=PAL)
    pack.prop('switchback_wagon', [wagon_side(f) for f in range(2)], (WOX, WOY), pal=PAL)
    pack.prop('switchback_wagon_bare', [wagon_side(f, bare=True) for f in range(2)], (WOX, WOY), pal=PAL)
    pack.prop('switchback_van', [van_side(f) for f in range(2)], (WOX, WOY), pal=PAL)
    pack.prop('switchback_engine_down', [engine_down(f) for f in range(2)], (VCX, 93), pal=PAL)
    pack.prop('switchback_engine_up', [engine_up(f) for f in range(2)], (VCX, 101), pal=PAL)
    pack.prop('switchback_tender_v', tender_v(), (WVX, 92 - WAG_L // 2), pal=PAL)
    pack.prop('switchback_wagon_v', wagon_v(), (WVX, 92 - WAG_L // 2), pal=PAL)
    pack.prop('switchback_wagon_bare_v', wagon_v(bare=True), (WVX, 92 - WAG_L // 2), pal=PAL)
    pack.prop('switchback_van_v', [van_v(f) for f in range(2)], (WVX, 92 - WAG_L // 2), pal=PAL)
    pack.prop('switchback_gate_h', [gate_h(f) for f in range(4)], (11, 60), pal=PAL)
    pack.prop('switchback_gate_v', [gate_v(f) for f in range(4)], (28, 60), pal=PAL)
    pack.prop('switchback_lever', [lever(f) for f in range(4)], (14, 31), pal=PAL)
    pack.prop('switchback_buffer_h', buffer_h(), (18, 28), pal=PAL)
    pack.prop('switchback_buffer_v', buffer_v(), (20, 28), pal=PAL)
    pack.prop('switchback_post', [post(f) for f in range(3)], (13, 46), pal=PAL)
    pack.prop('switchback_tower', [tower(f) for f in range(2)], (25, 74), pal=PAL)
    pack.prop('switchback_bed_h', bed_h(), (16, 15), pal=PAL)
    pack.prop('switchback_platform', platform(), (36, 20), pal=PAL)
    pack.prop('switchback_crate', [crate(0), crate(1)], (11, 19), pal=PAL)
    pack.prop('switchback_barrel', [barrel(0), barrel(1)], (9, 20), pal=PAL)
    pack.prop('switchback_splinters', splinters(), (13, 8), pal=PAL)
    pack.prop('switchback_smoke', [smoke(k) for k in range(5)], (12, 12), pal=PAL)
    pack.prop('switchback_steam', [steam(f) for f in range(4)], (2, 10), pal=PAL)
    pack.prop('switchback_scorch', scorch(), (20, 10), pal=PAL)
    pack.prop('switchback_remains', remains(), (OX, OY), pal=PAL)
    pack.prop('switchback_remains_l', remains().flipped(), (FW - 1 - OX, OY), pal=PAL)
    for v in range(4):
        pack.tile('switchback_cinder_%d' % v, cinder(v), pal=CUT_PAL)
