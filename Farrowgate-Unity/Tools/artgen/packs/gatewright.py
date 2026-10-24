"""The Gatewright, Every Door Is His (floor 17, the Mason's Stair).

A mason built of his own work: courses of pale dressed stone under a slate
robe, a keystone for a head, a maul in one hand and a pair of brass dividers
in the other. Violet light shows in every joint, where mortar should be.
Two small arches float behind his shoulders; they are a separate prop
(`gatewright_wing`) so that the game can let them drift, and in the last
phase send them round him on their own.

He is drawn from one view (the game mirrors it) by a small rig: every frame
is a set of pose numbers fed to `mason()`.

Also here: the doors he sets (an arch, its veil, its keystone, how it rises
and how it falls), the walls he raises out of the paving, the door that
opens in the floor, the landing itself (paving, stair treads, sockets where
doors stand, balustrade, half-built arches, the banker, the hoist, the
stacks of dressed stone) and what is left of him."""
import math, random
import numpy as np
from PIL import Image, ImageDraw
from core import *

FW, FH = 148, 116
CX, GROUND = 74, 110

ROBE = TOP               # slate cloth
TRIM = ACCENT            # the pale border of the robe
LIT = VOID               # the light in the joints
PAVE = DENIM             # the landing
TEAL = PORTAL            # the second pair of doors
PAVE2 = KHAKI            # the paler flags

PAL = build_palette({
    STONE: '#c6beaa',    # pale dressed stone
    ROBE: '#4d566c',
    TRIM: '#9aa0b4',
    LIT: '#a985ee',
    BRASS: '#c99c3e',
    WOOD: '#8c6444',
    STEEL: '#9ca3b0',
    DARK: '#383642',
    PAVE: '#6d707c',     # slate flags, darker than anything that stands on them
    PAVE2: '#777986',
    BONE: '#d9d2bd',     # chalk, lime
    LEATHER: '#7a5638',
    DIRT: '#8a8478',     # stone dust
})


# --------------------------------------------------------------- drawing helpers

def put(b, mask, ramp, shade):
    b.ramp[mask] = ramp
    if isinstance(shade, np.ndarray):
        b.shade[mask] = np.clip(shade[mask], 0, 5).astype(np.uint8)
    else:
        b.shade[mask] = max(0, min(5, int(shade)))


def poly(b, pts, ramp, shade):
    im = Image.new('L', (b.w, b.h), 0)
    ImageDraw.Draw(im).polygon([(float(x), float(y)) for x, y in pts], fill=255)
    m = np.array(im) > 0
    put(b, m, ramp, shade)
    return m


def h(n, salt=0):
    """A small stable hash, for texture that must not shimmer between frames."""
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def _nb(f, dx, dy):
    """f shifted so that out[y, x] = f[y + dy, x + dx] (False outside)."""
    out = np.zeros_like(f)
    hh, ww = f.shape
    ys = slice(max(0, -dy), hh - max(0, dy))
    yd = slice(max(0, dy), hh - max(0, -dy))
    xs = slice(max(0, -dx), ww - max(0, dx))
    xd = slice(max(0, dx), ww - max(0, -dx))
    out[ys, xs] = f[yd, xd]
    return out


def edges(b, strength=1, mask=None):
    """Light from the upper left on the edges of whatever is drawn."""
    f = b.ramp != EMPTY
    lit = ~_nb(f, -1, 0) | ~_nb(f, 0, -1)
    dark = ~_nb(f, 1, 0) | ~_nb(f, 0, 1)
    s = b.shade.astype(np.int32)
    up = f & lit & ~dark
    dn = f & dark & ~lit
    if mask is not None:
        up &= mask
        dn &= mask
    s[up] += strength
    s[dn] -= strength
    b.shade = np.clip(s, 1, 5).astype(np.uint8)


def tool(b, mask, ramp, seed, every=17, base=None):
    """The marks of the chisel: a few darker flecks, the same in every frame."""
    ys, xs = np.nonzero(mask)
    for x, y in zip(xs, ys):
        if h(x * 131 + y * 977, seed) % every == 0:
            g = b.get(int(x), int(y))
            if g and g[0] == ramp and g[1] >= 3:
                b.px(int(x), int(y), ramp, g[1] - 1)


def ashlar(b, x0, y0, x1, y1, ramp=STONE, base=3, seed=0, flecks=True):
    """One dressed block, square to the picture: lit along the top and the
    left arris, dark along the bottom and the right."""
    x0, y0, x1, y1 = int(x0), int(y0), int(x1), int(y1)
    if x1 < x0 or y1 < y0:
        return
    b.rect(x0, y0, x1, y1, ramp, base)
    b.hline(x0, x1, y0, ramp, base + 1)
    b.vline(x0, y0, y1, ramp, base + 1)
    b.hline(x0, x1, y1, ramp, base - 1)
    b.vline(x1, y0, y1, ramp, base - 1)
    b.px(x0, y0, ramp, base + 2)
    if flecks:
        for y in range(y0 + 1, y1):
            for x in range(x0 + 1, x1):
                if h(x * 131 + y * 977, seed) % 19 == 0:
                    b.px(x, y, ramp, base - 1)


def rect_pts(p0, p1, thick, ext=0.0):
    """The corners of a bar from p0 to p1."""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    L = math.hypot(dx, dy) or 1.0
    ux, uy = dx / L, dy / L
    nx, ny = -uy * thick / 2.0, ux * thick / 2.0
    a = (p0[0] - ux * ext, p0[1] - uy * ext)
    c = (p1[0] + ux * ext, p1[1] + uy * ext)
    return [(a[0] + nx, a[1] + ny), (c[0] + nx, c[1] + ny), (c[0] - nx, c[1] - ny), (a[0] - nx, a[1] - ny)]


def rblock(b, p0, p1, thick, ramp=STONE, base=3, seed=0, ext=0.5, outline=True, dark=0):
    """A block lying along p0 -> p1, shaded and outlined as its own piece."""
    one = Buf(b.w, b.h)
    m = poly(one, rect_pts(p0, p1, thick, ext), ramp, base - dark)
    edges(one)
    if seed:
        tool(one, m, ramp, seed, 23)
    if outline:
        one.outline()
    b.blit(one)
    return m


def ang(deg, L=1.0):
    """0 is straight down, positive swings toward the right of the picture."""
    a = math.radians(deg)
    return (math.sin(a) * L, math.cos(a) * L)


def add(a, b):
    return (a[0] + b[0], a[1] + b[1])


def lerp(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def light(b, x, y, level=1, w=1, hgt=1):
    """Violet in a joint. level 0 is nearly out, 2 is flaring."""
    s = (2, 4, 5)[max(0, min(2, level))]
    for yy in range(int(y), int(y) + hgt):
        for xx in range(int(x), int(x) + w):
            b.px(xx, yy, LIT, s)


# --------------------------------------------------------------- the mason

def default_pose():
    return dict(
        bob=0,                  # the whole upper body sinks
        lean=0,                 # shoulders ahead of the hem
        sway=0,                 # the hem, sideways
        head=(0, 0), tilt=0.0,  # the keystone: offset, and how far it has slipped (degrees)
        lift=0,                 # the keystone rides higher on its light
        glow=1,                 # 0 nearly out, 1 steady, 2 flaring
        hem=(0, 0, 0),          # how far each of the three hem blocks is off the floor
        m_up=-6, m_fore=6,      # maul arm: upper arm and forearm, degrees from straight down
        m_ang=-14,              # the maul's handle, from the grip toward the head
        m_back=False,           # the maul passes behind the head
        c_up=10, c_fore=58,     # dividers arm
        c_ang=4, c_open=22,     # the dividers: which way they point, and how wide
        c_spark=0,              # light at the points: 0..2
        face=1,                 # the mark on the keystone: 0 dark, 1 lit, 2 flaring
        flare=0.0,              # the robe thrown wider at the hem
        bobswing=0,             # the plumb bob at his waist
        dust=0, dust_at=(CX, GROUND - 2), crack=0,
        nohead=0,               # the keystone is out: how tall the light stands in its place
        head_at=None,           # the keystone somewhere else: (x, y, tilt)
        nomaul=False, nodiv=False,
        scribe=0,               # the line he is drawing on the floor, in steps
        flash=0,                # the dividers have just let go
    )


def rot_buf(one, cx, cy, deg):
    """Turn everything drawn in a buffer about a point (nearest pixel, no holes)."""
    if abs(deg) < 0.01:
        return one
    a = math.radians(deg)
    ca, sa = math.cos(a), math.sin(a)
    ys, xs = np.mgrid[0:one.h, 0:one.w]
    dx, dy = xs - cx, ys - cy
    sx_ = np.rint(cx + dx * ca + dy * sa).astype(np.int32)
    sy_ = np.rint(cy - dx * sa + dy * ca).astype(np.int32)
    ok = (sx_ >= 0) & (sx_ < one.w) & (sy_ >= 0) & (sy_ < one.h)
    out = Buf(one.w, one.h)
    out.ramp[ok] = one.ramp[sy_[ok], sx_[ok]]
    out.shade[ok] = one.shade[sy_[ok], sx_[ok]]
    return out


KEYHOLE = (".XXX.", "XXXXX", "XXXXX", ".XXX.", "..X..", "..X..", ".XXX.", ".XXX.", "XXXXX")


def draw_keystone(b, hx, hy, tilt=0.0, face=1, dark=0, cracked=False):
    """The head: a wedge, wider at the top. (hx, hy) is the middle of its top
    edge; it turns about the middle of its narrow end."""
    one = Buf(b.w, b.h)
    hx, hy = int(round(hx)), int(round(hy))
    m = poly(one, [(hx - 10, hy), (hx + 10, hy), (hx + 6, hy + 20), (hx - 6, hy + 20)], STONE, 3 - dark)
    edges(one)
    # the side of the wedge that is turned away, and the lit top
    side = poly(Buf(b.w, b.h), [(hx + 6, hy), (hx + 10, hy), (hx + 6, hy + 20), (hx + 3.2, hy + 20)], STONE, 2)
    put(one, side & m, STONE, 2 - dark)
    cap = poly(Buf(b.w, b.h), [(hx - 10, hy), (hx + 10, hy), (hx + 9.4, hy + 2.2), (hx - 9.4, hy + 2.2)], STONE, 5)
    put(one, cap & m, STONE, 4 - dark)
    for x in range(hx - 9, hx + 6):
        if one.filled(x, hy):
            one.px(x, hy, STONE, 5 - dark)
    tool(one, m & ~side, STONE, 77, 21)
    # the mark cut in its face: a keyhole, with his light behind it
    for j, row in enumerate(KEYHOLE):
        for i, ch in enumerate(row):
            if ch != 'X':
                continue
            x, y = hx + i - 4, hy + j + 5
            if face == 0:
                one.px(x, y, INK, 1)
            else:
                bright = i == 2 or (j in (1, 2) and i in (1, 2, 3))
                one.px(x, y, LIT, (0, 4, 5)[face] if bright else (0, 3, 4)[face])
    for i in range(5):
        one.px(hx + i - 4, hy + 14, STONE, 4 - dark)
    if cracked:
        x, y = hx - 5, hy + 1
        for t in range(10):
            one.px(x, y, INK, 1)
            x += 0.9 + (h(t, 3) % 2) * 0.5
            y += 1.7
    one = rot_buf(one, hx, hy + 20, tilt)
    one.outline()
    b.blit(one)


def maul(b, grip, deg, dark=0, glow=1):
    """A mason's maul: an ash handle and a head of two stones bound with light."""
    d = ang(deg)
    n = (d[1], -d[0])
    tail = add(grip, (-d[0] * 5, -d[1] * 5))
    neck = add(grip, (d[0] * 19, d[1] * 19))
    one = Buf(b.w, b.h)
    poly(one, rect_pts(tail, neck, 2.6, 0.5), WOOD, 3 - dark)
    edges(one)
    one.outline()
    b.blit(one)
    hc = add(grip, (d[0] * 24, d[1] * 24))
    a0 = add(hc, (n[0] * 9, n[1] * 9))
    a1 = add(hc, (-n[0] * 9, -n[1] * 9))
    one = Buf(b.w, b.h)
    m = poly(one, rect_pts(a0, a1, 11, 0.5), STONE, 3 - dark)
    edges(one)
    tool(one, m, STONE, 51, 19)
    # the joint between its two stones
    j0 = add(hc, (d[0] * 5.5, d[1] * 5.5))
    j1 = add(hc, (-d[0] * 5.5, -d[1] * 5.5))
    one.line(j0[0], j0[1], j1[0], j1[1], LIT, (2, 4, 5)[glow])
    one.outline()
    b.blit(one)
    return hc


def dividers(b, hinge, deg, spread, dark=0, spark=0):
    """Brass dividers, hinge in the hand. Returns the two points."""
    one = Buf(b.w, b.h)
    tips = []
    for sgn in (-1, 1):
        d = ang(deg + sgn * spread / 2.0)
        tip = add(hinge, (d[0] * 27, d[1] * 27))
        mid = add(hinge, (d[0] * 21, d[1] * 21))
        poly(one, rect_pts(hinge, mid, 2.6, 0.3), BRASS, (4 if sgn < 0 else 3) - dark)
        one.line(mid[0], mid[1], tip[0], tip[1], STEEL, 4 - dark)
        tips.append(tip)
    # the quadrant that holds the setting
    q = []
    for k in range(7):
        t = k / 6.0
        d = ang(deg - spread / 2.0 + spread * t)
        q.append(add(hinge, (d[0] * 13, d[1] * 13)))
    for p, r in zip(q[:-1], q[1:]):
        one.line(p[0], p[1], r[0], r[1], BRASS, 2 - dark if dark else 2)
    one.ellipse(hinge[0], hinge[1], 2.3, 2.3, BRASS, 4 - dark)
    one.px(hinge[0], hinge[1], BRASS, 5)
    one.outline()
    b.blit(one)
    if spark:
        for tip in tips:
            b.px(tip[0], tip[1], LIT, 5)
            if spark > 1:
                b.px(tip[0] + 1, tip[1], LIT, 4)
                b.px(tip[0], tip[1] + 1, LIT, 4)
                b.px(tip[0] - 1, tip[1], LIT, 4)
                b.px(tip[0], tip[1] - 1, LIT, 4)
    return tips


def arm_points(sh, up, fore, l1=12.5, l2=11.5):
    el = add(sh, ang(up, l1))
    ha = add(el, ang(fore, l2))
    return el, ha


def sleeve(b, sh, el, w0, w1, dark=0):
    """The upper arm: a slate sleeve that widens to a bordered cuff at the elbow."""
    dx, dy = el[0] - sh[0], el[1] - sh[1]
    L = math.hypot(dx, dy) or 1.0
    ux, uy = dx / L, dy / L
    nx, ny = -uy, ux
    e2 = (el[0] + ux * 1.5, el[1] + uy * 1.5)
    pts = [(sh[0] + nx * w0 / 2, sh[1] + ny * w0 / 2), (e2[0] + nx * w1 / 2, e2[1] + ny * w1 / 2),
           (e2[0] - nx * w1 / 2, e2[1] - ny * w1 / 2), (sh[0] - nx * w0 / 2, sh[1] - ny * w0 / 2)]
    one = Buf(b.w, b.h)
    m = poly(one, pts, ROBE, 3 - dark)
    edges(one)
    # a fold down its length
    mid0, mid1 = add(sh, (ux * 2 + nx * 1.0, uy * 2 + ny * 1.0)), add(el, (nx * 1.5 - ux * 2, ny * 1.5 - uy * 2))
    one.line(mid0[0], mid0[1], mid1[0], mid1[1], ROBE, max(1, 2 - dark))
    # the border at the cuff
    c0 = (el[0] + nx * w1 / 2, el[1] + ny * w1 / 2)
    c1 = (el[0] - nx * w1 / 2, el[1] - ny * w1 / 2)
    cuff = poly(Buf(b.w, b.h), rect_pts(c0, c1, 2.2, 0.0), TRIM, 3)
    put(one, cuff & m, TRIM, 3 - dark)
    one.outline()
    b.blit(one)


def robe_half(t, flare=0.0):
    """Half the width of the robe, from the chest (0) to the hem (1)."""
    return 11.0 + 1.5 * t + 6.5 * t ** 1.7 + flare * t


def mason(**kw):
    p = default_pose()
    p.update(kw)
    b = Buf(FW, FH)
    bob, lean, sway, glow = p['bob'], p['lean'], p['sway'], p['glow']
    gl = (2, 4, 5)[glow]
    sx = CX + lean
    sy = 48 + bob                       # top of the shoulder stones
    hem_y = 100
    msh = (sx - 15, sy + 5)             # maul shoulder (nearer to us)
    csh = (sx + 15, sy + 5)             # dividers shoulder
    mel, mha = arm_points(msh, p['m_up'], p['m_fore'])
    cel, cha = arm_points(csh, p['c_up'], p['c_fore'], 11.5, 11.0)

    # ---- far sleeve, behind the body
    sleeve(b, csh, cel, 7.0, 8.5, dark=1)

    # ---- the maul, when it is behind him
    if p['m_back']:
        maul(b, mha, p['m_ang'], glow=glow)

    # ---- the hem course: three blocks that do his walking for him
    hem = Buf(FW, FH)
    spans = ((-18, -8), (-6, 5), (7, 18))
    for i, (x0, x1) in enumerate(spans):
        one = Buf(FW, FH)
        up = p['hem'][i]
        ashlar(one, CX + sway + x0, hem_y + 1 - up, CX + sway + x1, hem_y + 6 - up, seed=11 + i)
        one.outline()
        hem.blit(one)
        # light under a block that is off the floor
        if up > 0:
            for x in range(CX + sway + x0 + 1, CX + sway + x1, 2):
                hem.px(x, hem_y + 8, LIT, 4 if up > 1 else 3)
    b.blit(hem)

    # ---- the robe
    robe = Buf(FW, FH)
    top_y = sy + 5
    flare = p['flare']

    def mid(t):
        return sx + (CX + sway - sx) * t

    n = 12
    left = [(mid(k / n) - robe_half(k / n, flare), top_y + (hem_y + 1 - top_y) * k / n) for k in range(n + 1)]
    right = [(mid(k / n) + robe_half(k / n, flare), top_y + (hem_y + 1 - top_y) * k / n) for k in range(n + 1)]
    m = poly(robe, left + right[::-1], ROBE, 3)
    ys, xs = np.nonzero(m)
    for x, y in zip(xs, ys):
        t = (y - top_y) / max(1.0, (hem_y + 1 - top_y))
        hw = robe_half(t, flare)
        u = (x - (mid(t) - hw)) / max(1.0, 2 * hw)
        s = 3
        if u < 0.12:
            s = 4
        elif u > 0.82:
            s = 2
        # folds: they hang straight and widen toward the hem
        for k, fu in enumerate((0.22, 0.70, 0.91)):
            if abs(u - fu) < 0.018 + 0.012 * t and t > 0.16 + 0.12 * k:
                s = 2 if k < 2 else 1
        if abs(u - 0.29) < 0.02 and t > 0.45:
            s = 4
        robe.px(int(x), int(y), ROBE, s)
    # the open front: his courses show, laid to bond
    rows = []
    y = hem_y - 1
    k = 0
    while y > top_y + 2:
        y0 = max(top_y + 2, y - 7)
        rows.append((y0, y, k))
        y = y0 - 1
        k += 1
    for (y0, y1, k) in rows:
        t = ((y0 + y1) / 2.0 - top_y) / max(1.0, hem_y - top_y)
        c = int(round(mid(t) + 3))
        hw = 5
        if k % 2 == 0:
            ashlar(robe, c - hw, y0, c + hw, y1 - 1, seed=40 + k)
        else:
            ashlar(robe, c - hw, y0, c - 1, y1 - 1, seed=40 + k)
            ashlar(robe, c + 1, y0, c + hw, y1 - 1, seed=60 + k)
            robe.vline(c, y0, y1 - 1, LIT, gl)
        # the joint under it
        for x in range(c - hw, c + hw + 1):
            robe.px(x, y1, LIT, max(2, gl - 1) if (x + k) % 4 else gl)
        # the border of the robe either side
        for yy in range(y0, y1 + 1):
            robe.px(c - hw - 1, yy, ROBE, 1)
            robe.px(c + hw + 1, yy, ROBE, 1)
            robe.px(c - hw - 2, yy, TRIM, 3)
            robe.px(c + hw + 2, yy, TRIM, 2)
    # the border along the hem
    for x in range(FW):
        g = robe.get(x, hem_y)
        if g and g[0] == ROBE:
            robe.px(x, hem_y, TRIM, 2)
            robe.px(x, hem_y - 1, TRIM, 3 if x % 4 else 4)
    # a cord at the waist, and his plumb bob on it
    t = 0.34
    by = int(top_y + (hem_y - top_y) * t)
    for x in range(FW):
        g = robe.get(x, by)
        if g and g[0] == ROBE:
            robe.px(x, by, LEATHER, 3 if g[1] >= 3 else 2)
            robe.px(x, by + 1, ROBE, 1)
    px = int(mid(t) - robe_half(t, flare) * 0.52)
    swing = p['bobswing']
    for k in range(1, 9):
        robe.px(px + int(round(swing * k / 8.0)), by + k, BONE, 3)
    bx, bby = px + swing, by + 9
    for (dx, dy, s) in ((0, 0, 4), (-1, 1, 4), (0, 1, 5), (1, 1, 3), (-1, 2, 3), (0, 2, 4), (1, 2, 2), (0, 3, 3), (0, 4, 2)):
        robe.px(bx + dx, bby + dy, BRASS, s)
    robe.outline()
    b.blit(robe)

    # ---- the shoulders: two impost stones
    shl = Buf(FW, FH)
    ashlar(shl, sx - 20, sy, sx - 1, sy + 6, seed=21)
    ashlar(shl, sx, sy, sx + 19, sy + 6, seed=22)
    shl.hline(sx - 19, sx - 2, sy, STONE, 5)
    shl.hline(sx + 1, sx + 18, sy, STONE, 5)
    shl.hline(sx - 19, sx - 2, sy + 1, STONE, 4)
    shl.hline(sx + 1, sx + 18, sy + 1, STONE, 4)
    shl.vline(sx - 1, sy + 1, sy + 5, LIT, gl)
    shl.outline()
    b.blit(shl)

    # ---- the keystone, riding on its light
    hx = sx + 2 + p['head'][0]
    lift = p['lift']
    hy = sy - 23 + p['head'][1] - lift
    if p['nohead']:
        # the light it rode on, with nothing to hold it down
        for k in range(p['nohead']):
            for xx in range(sx - 1, sx + 6):
                if (xx + k) % 2 == 0 or k < 3:
                    b.px(xx, sy - 1 - k, LIT, 5 if k < 2 else 4 if k < 5 else 3)
    else:
        for yy in range(hy + 20, sy):
            w = 3 if yy > hy + 21 else 4
            for xx in range(hx - w, hx + w + 1):
                b.px(xx, yy, LIT, (5 if abs(xx - hx) < 2 else 4) if glow else 2)
        if lift > 2:
            for yy in range(hy + 21, sy, 2):
                b.px(hx - 5, yy, LIT, 3)
                b.px(hx + 5, yy + 1, LIT, 3)
        draw_keystone(b, hx, hy, p['tilt'], p['face'])
    if p['head_at']:
        (ax, ay, at_tilt) = p['head_at']
        draw_keystone(b, ax, ay, at_tilt, p['face'], cracked=p['face'] == 0)

    # ---- the far forearm and the dividers come forward
    rblock(b, cel, cha, 5.5, seed=33, dark=1)
    light(b, cel[0] - 0.5, cel[1] - 0.5, glow)
    hinge = add(cha, ang(p['c_fore'], 3.0))
    tips = []
    if not p['nodiv']:
        tips = dividers(b, hinge, p['c_ang'], p['c_open'], spark=p['c_spark'])
    hand = Buf(FW, FH)
    ashlar(hand, cha[0] - 2, cha[1] - 2, cha[0] + 2, cha[1] + 2, base=3, flecks=False)
    hand.outline()
    b.blit(hand)
    if p['scribe'] and tips:
        # the line he is setting out on the paving
        tx, ty = max(tips, key=lambda q: q[0])
        for k in range(p['scribe']):
            b.px(tx - 2 - k * 2, GROUND - 1 - (k % 2), LIT, 5 if k < 2 else 4)
            b.px(tx - 3 - k * 2, GROUND - 1, LIT, 3)
    if p['flash'] and tips:
        mx = (tips[0][0] + tips[1][0]) / 2.0
        my = (tips[0][1] + tips[1][1]) / 2.0
        d = ang(p['c_ang'])
        for k in range(1, 3 + p['flash'] * 2):
            b.px(mx + d[0] * k, my + d[1] * k, LIT, 5)
        for sgn in (-1, 1):
            b.px(mx + d[0] * 2 - d[1] * 2 * sgn, my + d[1] * 2 + d[0] * 2 * sgn, LIT, 4)
            b.px(mx + d[0] * 4 - d[1] * 3 * sgn, my + d[1] * 4 + d[0] * 3 * sgn, EYEWHITE, 4)

    # ---- the maul arm, nearest
    if not p['m_back'] and not p['nomaul']:
        maul(b, mha, p['m_ang'], glow=glow)
    sleeve(b, msh, mel, 7.5, 9.5)
    rblock(b, mel, mha, 6.0, seed=37)
    light(b, mel[0] - 0.5, mel[1] - 0.5, glow)
    hand = Buf(FW, FH)
    ashlar(hand, mha[0] - 3, mha[1] - 2, mha[0] + 2, mha[1] + 3, base=3, flecks=False)
    hand.outline()
    b.blit(hand)

    # ---- dust and grit thrown up from the paving
    for k in range(p['dust']):
        dx0, dy0 = p['dust_at']
        x = dx0 - 12 + (h(k, 91) % 25)
        y = dy0 - (h(k, 93) % (4 + p['dust'] // 3))
        b.px(x, y, DIRT if k % 3 else STONE, 4 if k % 2 else 5)
    if p['crack']:
        cx0, cy0 = p['dust_at']
        for k in range(p['crack'] * 4):
            sgn = 1 if k % 2 else -1
            b.px(cx0 + sgn * (2 + k * 1.5), cy0 + 1 - (h(k, 97) % 2), INK, 1)
    return b


def squash(img, f, k):
    """Turned edge-on: the whole figure narrows about its middle and goes over
    to light, the way a door looks as it swings shut on you."""
    a = np.array(img)
    out = np.zeros_like(a)
    hh, ww = a.shape[:2]
    for x in range(ww):
        src = int(round(CX + (x - CX) / max(0.05, f)))
        if 0 <= src < ww:
            out[:, x] = a[:, src]
    vio = np.array(PAL[LIT][5 if k >= 2 else 4], np.float32)
    solid = out[..., 3] > 0
    rgb = out[..., :3].astype(np.float32)
    mix = (0.0, 0.25, 0.55, 0.85)[k]
    rgb = rgb * (1 - mix) + vio * mix
    out[..., :3] = np.where(solid[..., None], np.clip(rgb, 0, 255), 0).astype(np.uint8)
    if k >= 2:
        # the line of the door he went through
        top = 22 if k == 2 else 14
        for y in range(top, GROUND - 1):
            for dx in (0,) if k == 3 else (-1, 0):
                if not solid[y, CX + dx]:
                    out[y, CX + dx] = (*PAL[LIT][5], 255)
    return Image.fromarray(out, 'RGBA')


# --------------------------------------------------------------- what is left

def heap(stage, full=False):
    """He comes down in a heap: 0 still falling, 2 at rest."""
    b = Buf(FW, FH)
    g = GROUND
    # the maul and the dividers, let go
    maul(b, (CX - 13, g - 4 - (2 - stage)), -98 - (2 - stage) * 10, glow=0)
    dividers(b, (CX + 22, g - 9 + stage), 62, 46)
    # the robe, with nothing in it
    robe = Buf(FW, FH)
    hgt = (30, 19, 13)[stage]
    hw = (19, 22, 24)[stage]
    pts = [(CX - hw, g - 1), (CX - hw + 3, g - hgt * 0.55), (CX - 7, g - hgt), (CX + 6, g - hgt + 2), (CX + hw - 4, g - hgt * 0.5), (CX + hw, g - 1)]
    m = poly(robe, pts, ROBE, 3)
    ys, xs = np.nonzero(m)
    for x, y in zip(xs, ys):
        u = (x - (CX - hw)) / (2.0 * hw)
        v = (g - y) / float(hgt)
        s = 3
        if u < 0.2 and v > 0.3:
            s = 4
        if u > 0.72:
            s = 2
        if abs(((u * 5.0 + v * 0.8) % 1.0) - 0.5) < 0.09:
            s = max(1, s - 1)
        robe.px(int(x), int(y), ROBE, s)
    for x in range(CX - hw + 1, CX + hw):
        if robe.filled(x, g - 1):
            robe.px(x, g - 1, TRIM, 2)
            robe.px(x, g - 2, TRIM, 3 if x % 4 else 4)
    robe.outline()
    b.blit(robe)
    # his courses, spilled
    spill = [(-23, 0, 8, 6, 0), (-10, 1, 7, 6, 14), (16, 0, 7, 5, -8), (27, 1, 6, 5, 0), (-30, 0, 5, 4, 20), (5, 2, 8, 6, 4)]
    for k, (dx, dy, w, hh2, rot) in enumerate(spill):
        fall = (2 - stage) * (5 + k * 2)
        c = (CX + dx, g - 3 - hh2 / 2.0 + dy - fall)
        d = ang(90 + rot + (2 - stage) * 25 * (1 if k % 2 else -1), w / 2.0)
        rblock(b, (c[0] - d[0], c[1] - d[1]), (c[0] + d[0], c[1] + d[1]), hh2, seed=70 + k)
    # the shoulder stones, lying on the cloth
    drop = (2 - stage) * 7
    rblock(b, (CX - 15, g - hgt + 2 - drop * 0.3), (CX + 2, g - hgt + 7 - drop * 0.3), 7, seed=21)
    rblock(b, (CX + 4, g - hgt + 9), (CX + 19, g - hgt + 5 + stage * 2), 7, seed=22)
    # the keystone, on its side, the keyhole dark
    kx, ky, kt = [(CX + 23, g - 46, 70), (CX + 30, g - 27, 96), (CX + 32, g - 25, 104)][stage]
    draw_keystone(b, kx, ky, kt, 0, cracked=True)
    if stage == 2 and not full:
        b.px(CX + 5, g - hgt - 1, LIT, 3)
    if stage < 2:
        for k in range(10 - stage * 3):
            b.px(CX - 24 + (h(k, 5) % 50), g - 4 - (h(k, 7) % (22 - stage * 8)), DIRT, 4 if k % 2 else 5)
    return b


ANIMS = [
    ('idle', 4, 4, True),
    ('walk', 6, 8, True),
    ('scribe', 4, 9, False),            # sets out a wall on the paving
    ('slam_wind', 3, 9, False),
    ('slam', 3, 14, False),
    ('cast', 3, 9, False),              # the dividers come up: chips
    ('fire', 2, 10, False),
    ('drive_wind', 3, 9, False),        # the maul goes back: a block through a door
    ('drive', 3, 14, False),
    ('set', 4, 8, False),               # raises a pair of doors
    ('twist', 4, 8, True),              # opens a door in the floor
    ('step_in', 4, 12, False),
    ('step_out', 4, 12, False),
    ('hit', 1, 6, False),
    ('stunned', 2, 3, True),
    ('death', 6, 7, False),
]


def frame(anim, i):
    if anim == 'idle':
        return mason(bob=(0, 0, 1, 1)[i], lift=(1, 2, 2, 1)[i], glow=(1, 1, 2, 1)[i], hem=((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))[i],
                     bobswing=(0, 0, 1, 0)[i], c_ang=(4, 4, 5, 5)[i])
    if anim == 'walk':
        hems = ((2, 0, 0), (1, 1, 0), (0, 2, 0), (0, 1, 1), (0, 0, 2), (1, 0, 1))[i]
        return mason(bob=(0, 1, 0, 0, 1, 0)[i], lean=2, sway=(0, 1, 1, 0, -1, -1)[i], hem=hems, flare=1.0,
                     m_up=(-10, -6, -2, -4, -8, -12)[i], m_fore=(2, 6, 10, 8, 4, 0)[i], m_ang=(-18, -14, -10, -12, -16, -20)[i],
                     c_up=(14, 12, 8, 10, 12, 16)[i], c_fore=(62, 58, 54, 56, 60, 64)[i], c_ang=(8, 4, 0, 2, 6, 10)[i],
                     bobswing=(-1, 0, 1, 1, 0, -1)[i], lift=(1, 2, 1, 1, 2, 1)[i])
    if anim == 'scribe':
        return mason(bob=(1, 3, 5, 5)[i], lean=(1, 3, 4, 4)[i], c_up=(24, 34, 40, 42)[i], c_fore=(50, 36, 26, 22)[i], c_ang=(6, 4, 2, -2)[i],
                     c_open=(22, 30, 38, 40)[i], c_spark=(0, 1, 2, 2)[i], scribe=(0, 0, 3, 7)[i], glow=(1, 1, 2, 2)[i],
                     m_up=-10, m_fore=-2, m_ang=-22, head=((0, 0), (1, 1), (2, 1), (2, 1))[i], hem=(0, 0, 0))
    if anim == 'slam_wind':
        return mason(bob=(0, -1, -1)[i], lean=(0, -2, -3)[i], m_up=(-70, -112, -120)[i], m_fore=(-110, -186, -194)[i], m_ang=(-128, -160, -170)[i],
                     m_back=i > 0, lift=(2, 3, 4)[i], glow=(1, 2, 2)[i], face=(1, 2, 2)[i], c_up=(4, -2, -6)[i], c_fore=(40, 30, 24)[i],
                     c_ang=(0, -4, -8)[i], hem=((0, 0, 0), (0, 1, 0), (1, 1, 1))[i], flare=(0, 1, 1.5)[i])
    if anim == 'slam':
        return mason(bob=(2, 6, 5)[i], lean=(3, 6, 5)[i], m_up=(96, 32, 36)[i], m_fore=(70, 42, 46)[i], m_ang=(58, 26, 30)[i],
                     lift=(2, 0, 1)[i], glow=(2, 2, 1)[i], face=(2, 2, 1)[i], c_up=(-10, -18, -12)[i], c_fore=(20, 10, 16)[i], c_ang=(-10, -16, -10)[i],
                     head=((1, 0), (3, 2), (2, 1))[i], dust=(0, 16, 10)[i], dust_at=(CX + 18, GROUND - 2), crack=(0, 2, 3)[i], hem=(0, 0, 0),
                     flare=(1, 0, 0)[i])
    if anim == 'cast':
        return mason(lean=(0, -1, -1)[i], c_up=(40, 64, 68)[i], c_fore=(84, 96, 98)[i], c_ang=(70, 92, 92)[i], c_open=(14, 30, 44)[i],
                     c_spark=(0, 1, 2)[i], lift=(1, 2, 3)[i], glow=(1, 1, 2)[i], face=(1, 2, 2)[i], m_up=(-8, -12, -14)[i], m_fore=(4, -2, -4)[i],
                     m_ang=(-16, -20, -22)[i], hem=((0, 0, 0), (0, 0, 1), (0, 0, 1))[i])
    if anim == 'fire':
        return mason(lean=(-3, -2)[i], c_up=(60, 64)[i], c_fore=(104, 98)[i], c_ang=(94, 92)[i], c_open=(50, 40)[i], c_spark=2, flash=(2, 1)[i],
                     lift=(4, 2)[i], glow=2, face=2, m_up=-16, m_fore=-6, m_ang=-24, head=((-1, 0), (0, 0))[i], hem=((0, 1, 1), (0, 0, 1))[i])
    if anim == 'drive_wind':
        return mason(lean=(-1, -3, -4)[i], bob=(0, 1, 1)[i], m_up=(-40, -72, -80)[i], m_fore=(-70, -104, -112)[i], m_ang=(-70, -92, -100)[i],
                     c_up=(40, 60, 64)[i], c_fore=(80, 92, 94)[i], c_ang=(80, 90, 90)[i], c_open=(12, 8, 6)[i], c_spark=(0, 0, 1)[i],
                     lift=(1, 2, 3)[i], glow=(1, 2, 2)[i], face=(1, 1, 2)[i], head=((0, 0), (-1, 0), (-1, 0))[i], hem=((0, 0, 0), (1, 0, 0), (1, 1, 0))[i])
    if anim == 'drive':
        return mason(lean=(2, 5, 4)[i], bob=(1, 2, 1)[i], m_up=(10, 58, 74)[i], m_fore=(40, 92, 118)[i], m_ang=(60, 104, 132)[i],
                     c_up=(30, 4, 0)[i], c_fore=(60, 30, 24)[i], c_ang=(40, 0, -6)[i], c_open=(10, 16, 18)[i],
                     lift=(2, 1, 1)[i], glow=(2, 2, 1)[i], face=2, head=((1, 0), (3, 1), (2, 1))[i], hem=((0, 0, 1), (0, 0, 0), (0, 0, 0))[i],
                     flare=(1, 1.5, 1)[i], dust=(0, 6, 3)[i], dust_at=(CX + 30, GROUND - 44))
    if anim == 'set':
        return mason(bob=(1, 0, -1, -1)[i], m_up=(-50, -100, -124, -126)[i], m_fore=(-90, -150, -168, -172)[i], m_ang=(-110, -150, -176, -180)[i],
                     c_up=(60, 104, 128, 130)[i], c_fore=(110, 150, 170, 174)[i], c_ang=(120, 160, 180, 184)[i], c_open=(20, 34, 48, 52)[i],
                     c_spark=(0, 1, 2, 2)[i], lift=(2, 4, 6, 7)[i], glow=(1, 2, 2, 2)[i], face=(1, 2, 2, 2)[i], flare=(0, 1, 2, 2.5)[i],
                     hem=((0, 0, 0), (1, 0, 1), (2, 1, 2), (2, 2, 2))[i])
    if anim == 'twist':
        return mason(bob=(2, 2, 3, 2)[i], lean=1, c_up=(132, 136, 132, 128)[i], c_fore=(176, 182, 176, 170)[i], c_ang=(150, 176, 204, 176)[i],
                     c_open=(56, 64, 56, 64)[i], c_spark=2, m_up=-4, m_fore=8, m_ang=-6, tilt=(-5, 0, 5, 0)[i], lift=(3, 4, 3, 4)[i],
                     glow=2, face=2, hem=((0, 1, 0), (1, 0, 1), (0, 1, 0), (1, 0, 1))[i])
    if anim == 'hit':
        return mason(lean=-2, head=(-2, 1), tilt=-9, lift=0, glow=0, face=0, m_up=-14, m_fore=-8, m_ang=-26, c_up=20, c_fore=70, c_ang=14,
                     hem=(0, 1, 0), bobswing=-2)
    if anim == 'stunned':
        return mason(bob=4, lean=(1, 1)[i], head=((5, 4), (5, 5))[i], tilt=(17, 15)[i], lift=0, glow=0, face=(0, 1)[i],
                     m_up=4, m_fore=2, m_ang=(-34, -34)[i], c_up=4, c_fore=(8, 10)[i], c_ang=(2, 4)[i], c_open=30, hem=(0, 0, 0),
                     bobswing=(1, 0)[i])
    if anim == 'death':
        if i == 0:
            return mason(bob=2, lean=-2, head=(4, 2), tilt=20, lift=3, glow=2, face=2, m_up=-20, m_fore=-10, m_ang=-30, c_up=30, c_fore=80,
                         c_ang=30, c_open=40, hem=(1, 0, 1))
        if i == 1:
            return mason(bob=4, lean=-1, nohead=9, head_at=(CX + 20, 42, 52), glow=1, face=1, m_up=0, m_fore=0, m_ang=-40, c_up=6, c_fore=20,
                         c_ang=10, c_open=34, hem=(0, 0, 0))
        if i == 2:
            return mason(bob=16, lean=1, nohead=4, head_at=(CX + 27, GROUND - 36, 84), glow=0, face=0, m_up=6, m_fore=4, m_ang=-70, c_up=6,
                         c_fore=10, c_ang=20, c_open=40, hem=(0, 0, 0), flare=2.0, dust=10, dust_at=(CX + 30, GROUND - 3))
        return heap(i - 3)
    return mason()


def boss_frame(anim, i):
    if anim == 'step_in':
        return squash(frame('idle', 0).image(PAL), (0.78, 0.52, 0.28, 0.1)[i], i)
    if anim == 'step_out':
        return squash(frame('idle', 0).image(PAL), (0.1, 0.28, 0.52, 0.78)[i], 3 - i)
    return frame(anim, i).image(PAL)


# --------------------------------------------------------------- arches

def arch_stones(w_open=28, pier_w=9, pier_h=32, ring=9, n=7, courses=3, plinth=True, key_extra=3):
    """The stones of a round arch on two piers, in local coordinates: x across,
    y up from the ground is negative, the middle of the threshold at (0, 0).
    Returns a list of (kind, points, seed); the keystone is kind 'key'."""
    out = []
    xi, xo = w_open / 2.0, w_open / 2.0 + pier_w
    for sgn in (-1, 1):
        y = 0.0
        ch = pier_h / float(courses)
        for c in range(courses):
            x0, x1 = sgn * xi, sgn * xo
            ext = 1.2 if (c == 0 and plinth) or c == courses - 1 else 0.0
            lo, hi = min(x0, x1) - (ext if sgn < 0 else 0) - (0 if sgn < 0 else 0), max(x0, x1) + (ext if sgn > 0 else 0)
            if ext and sgn < 0:
                lo = min(x0, x1) - ext
            out.append(('pier', [(lo, y), (hi, y), (hi, y - ch), (lo, y - ch)], 100 + c + (10 if sgn > 0 else 0)))
            y -= ch
    ys = -pier_h
    ri, ro = w_open / 2.0, w_open / 2.0 + ring
    step = 180.0 / n
    for k in range(n):
        a0, a1 = 180.0 - k * step, 180.0 - (k + 1) * step
        kind = 'key' if k == n // 2 else 'vous'
        r_o = ro + (key_extra if kind == 'key' else 0)
        pts = []
        for t in range(5):
            aa = math.radians(a0 + (a1 - a0) * t / 4.0)
            pts.append((math.cos(aa) * r_o, ys - math.sin(aa) * r_o))
        for t in range(5):
            aa = math.radians(a1 + (a0 - a1) * t / 4.0)
            pts.append((math.cos(aa) * ri, ys - math.sin(aa) * ri))
        if kind == 'key':
            # a keystone is a wedge that stands proud and flares at the top
            c = math.radians(90)
            pts = [(-step * 0.5 * ri / 57.3 - 0.4, ys - ri + 0.5), (step * 0.5 * ri / 57.3 + 0.4, ys - ri + 0.5),
                   (4.6, ys - r_o), (-4.6, ys - r_o)]
        out.append((kind, pts, 200 + k))
    return out


def tf(pts, ox, oy, dx=0.0, dy=0.0, rot=0.0, pivot=None):
    """Local stone points to the picture: turned about `pivot` (local), moved, placed at (ox, oy)."""
    if pivot is None:
        pivot = (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts))
    a = math.radians(rot)
    ca, sa = math.cos(a), math.sin(a)
    out = []
    for (x, y) in pts:
        rx, ry = x - pivot[0], y - pivot[1]
        out.append((ox + pivot[0] + rx * ca - ry * sa + dx, oy + pivot[1] + rx * sa + ry * ca + dy))
    return out


def inset(pts, d=0.7):
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)
    out = []
    for (x, y) in pts:
        vx, vy = x - cx, y - cy
        L = math.hypot(vx, vy) or 1.0
        k = max(0.0, (L - d) / L)
        out.append((cx + vx * k, cy + vy * k))
    return out


def lay(b, stones, ox, oy, glow_ramp=LIT, glow=3, skip=('key',), each=None, top_light=True, dark=0):
    """Lay stones with light (or dark mortar) in the joints. `each(kind, pts, seed)`
    may return (dx, dy, rot) to move a stone (then it is drawn on its own,
    outlined, with no mortar)."""
    whole = Buf(b.w, b.h)
    loose = []
    for (kind, pts, seed) in stones:
        if kind in skip:
            continue
        mv = each(kind, pts, seed) if each else None
        if mv:
            loose.append((kind, pts, seed, mv))
            continue
        P = tf(pts, ox, oy)
        if glow_ramp is not None:
            poly(whole, P, glow_ramp, glow)
        else:
            poly(whole, P, STONE, 1)
    for (kind, pts, seed) in stones:
        if kind in skip:
            continue
        if each and each(kind, pts, seed):
            continue
        one = Buf(b.w, b.h)
        m = poly(one, inset(tf(pts, ox, oy), 0.75), STONE, 3 - dark)
        edges(one)
        tool(one, m, STONE, seed, 13)
        whole.blit(one)
    if top_light:
        # the tops of things catch the light: the extrados and the imposts
        f = whole.ramp == STONE
        up = f & ~_nb(f, 0, -1) & ~_nb(whole.ramp != EMPTY, 0, -1)
        whole.shade[up] = np.minimum(5, whole.shade[up] + 1)
    whole.outline(ramp_override=STONE)
    b.blit(whole)
    for (kind, pts, seed, mv) in loose:
        one = Buf(b.w, b.h)
        m = poly(one, inset(tf(pts, ox, oy, mv[0], mv[1], mv[2]), 0.3), STONE, 3 - dark)
        edges(one)
        tool(one, m, STONE, seed, 13)
        one.outline()
        b.blit(one)


def opening_mask(w, hgt, ox, oy, w_open=28, pier_h=32, shrink=0.0):
    """The hole in an arch (where the veil hangs), as a mask."""
    one = Buf(w, hgt)
    r = w_open / 2.0 - shrink
    pts = [(-r, 0), (r, 0), (r, -pier_h)]
    for t in range(1, 16):
        aa = math.radians(180.0 * t / 16.0)
        pts.append((math.cos(aa) * r, -pier_h - math.sin(aa) * r))
    pts.append((-r, -pier_h))
    return poly(one, tf(pts, ox, oy, pivot=(0, 0)), STONE, 3)


GW, GH = 52, 66
GO = (26, 62)             # the middle of the threshold
GATE = arch_stones()


def gate(ramp=LIT, rise=1.0):
    """A door he has set: the arch, with the light in its joints. `rise` 0..1
    is how far it has come up out of the paving."""
    b = Buf(GW, GH)
    full = Buf(GW, GH)
    lay(full, GATE, GO[0], GO[1], glow_ramp=ramp, glow=3)
    # the reveal: the inner face of the right pier and the soffit, in shadow
    hole = opening_mask(GW, GH, GO[0], GO[1])
    edge = hole & ~_nb(hole, 1, 0)
    soffit = hole & ~_nb(hole, 0, -1)
    put(full, edge | (soffit & ~_nb(soffit, 0, -1)), STONE, 1)
    put(full, hole & ~_nb(hole, 1, 0) & _nb(hole, -1, 0) & ~_nb(edge, 0, 0), STONE, 1)
    for y in range(GH):
        for x in range(GW):
            if edge[y, x] and full.filled(x - 1, y) and hole[y, x - 1]:
                full.px(x - 1, y, STONE, 2)
    if rise >= 1.0:
        return full
    full.blit(keystone_piece(ramp, 0))
    off = int(round((GO[1] - 4) * (1.0 - rise)))
    b.blit(full, dy=off)
    for y in range(GO[1] + 1, GH):
        for x in range(GW):
            b.erase(x, y)
    # the paving heaves where it comes up
    for k in range(14):
        x = GO[0] - 22 + (h(k, 31 + off) % 45)
        b.px(x, GO[1] - (h(k, 37) % 3), DIRT if k % 3 else PAVE, 4 if k % 2 else 3)
    for k in range(8):
        sgn = 1 if k % 2 else -1
        b.px(GO[0] + sgn * (6 + k * 2), GO[1] + 1, INK, 1)
    return b


def keystone_piece(ramp=LIT, wear=0):
    """The keystone of a door, on its own so the game can chip it out."""
    b = Buf(GW, GH)
    key = [st for st in GATE if st[0] == 'key'][0]
    one = Buf(GW, GH)
    P = tf(key[1], GO[0], GO[1])
    m = poly(one, P, STONE, 4 if wear == 0 else 3)
    edges(one)
    tool(one, m, STONE, 9, 11)
    ys, xs = np.nonzero(m)
    cx, top = int(round(xs.mean())), ys.min()
    # its mark: the keyhole, small
    for (dx, dy) in ((0, 3), (-1, 4), (0, 4), (1, 4), (0, 5), (0, 6), (-1, 7), (0, 7), (1, 7)):
        one.px(cx + dx, top + dy, ramp, 5 if wear < 2 else 4)
    if wear >= 1:
        # a corner gone, and a crack with the light coming through it
        one.erase(cx + 4, top)
        one.erase(cx + 3, top)
        one.erase(cx + 4, top + 1)
        for k in range(5):
            one.px(cx - 3 + k // 2, top + 1 + k * 2, ramp, 4)
    if wear >= 2:
        for k in range(6):
            one.px(cx + 3 - k // 2, top + 3 + k * 2, ramp, 5)
        one.erase(cx - 4, top)
        one.erase(cx - 5, top)
    one.outline()
    b.blit(one)
    return b


def veil(ramp=LIT, fr=0, alpha=210):
    """What hangs in an open door: light, moving upward."""
    b = Buf(GW, GH)
    hole = opening_mask(GW, GH, GO[0], GO[1], shrink=0.5)
    ys, xs = np.nonzero(hole)
    for x, y in zip(xs, ys):
        u = (x - GO[0]) / 14.0
        v = (GO[1] - y)
        wave = math.sin(v * 0.42 + fr * 1.57 + u * 2.2) + 0.6 * math.sin(v * 0.21 - fr * 0.785 + u * 4.0)
        s = 2
        if wave > 0.9:
            s = 3
        if wave > 1.35:
            s = 4
        if abs(u) > 0.82:
            s = 1
        if h(x * 7 + y * 13 + fr * 31, 5) % 97 == 0:
            s = 5
        b.px(int(x), int(y), ramp, s)
    im = b.image(PAL)
    a = np.array(im)
    a[..., 3] = np.where(a[..., 3] > 0, alpha, 0)
    return Image.fromarray(a, 'RGBA')


def gate_fall(stage):
    """A door coming down: the keystone is out and the rest follows."""
    b = Buf(GW + 16, GH)
    ox, oy = GO[0] + 8, GO[1]
    t = (0.35, 0.65, 1.0)[stage] if stage < 3 else 1.0

    def each(kind, pts, seed):
        cy = sum(p[1] for p in pts) / len(pts)
        cx = sum(p[0] for p in pts) / len(pts)
        if kind == 'vous':
            fall = min(-cy - 4 - (h(seed, 3) % 4), 70 * t * t)
            return (cx * 0.35 * t + (h(seed, 1) % 5 - 2) * t, fall, (14 + h(seed, 2) % 26) * t * (1 if cx > 0 else -1))
        if kind == 'pier':
            hgt = -cy
            if hgt > 12:
                lean = 1 if cx > 0 else -1
                return (lean * hgt * 0.5 * t, min(hgt - 5, 34 * t * t), lean * 30 * t)
        return None
    lay(b, GATE, ox, oy, glow_ramp=None, each=each, dark=0)
    if stage >= 1:
        for k in range(10 + stage * 6):
            b.px(ox - 26 + (h(k, 41 + stage) % 52), oy - 2 - (h(k, 43 + stage) % (8 + stage * 4)), DIRT if k % 3 else STONE, 4 if k % 2 else 5)
    return b


def rubble(seed=1, w=52, hgt=22):
    """What a fallen door leaves: a low heap of its stones."""
    b = Buf(w, hgt)
    rnd = random.Random(seed)
    ox, oy = w // 2, hgt - 4
    pieces = []
    for k in range(9):
        x = rnd.uniform(-19, 19)
        y = -rnd.uniform(0, 7 - abs(x) * 0.25)
        pieces.append((y, x, rnd.uniform(5, 9), rnd.uniform(4, 6), rnd.uniform(-35, 35), k))
    pieces.sort()
    for (y, x, w0, h0, r, k) in pieces:
        c = (ox + x, oy + y - h0 / 2.0)
        d = ang(90 + r, w0 / 2.0)
        rblock(b, (c[0] - d[0], c[1] - d[1]), (c[0] + d[0], c[1] + d[1]), h0, seed=300 + seed * 10 + k)
    for k in range(16):
        b.px(ox - 22 + rnd.randint(0, 44), oy + rnd.randint(-2, 2), DIRT, rnd.choice((3, 4, 5)))
    return b


WINGW, WINGH = 30, 36
WING = arch_stones(w_open=12, pier_w=4, pier_h=11, ring=5, n=5, courses=2, key_extra=2)


def wing(level=0, tilt=-12):
    """One of the little arches that float behind his shoulders."""
    b = Buf(WINGW, WINGH)
    ox, oy = WINGW // 2, WINGH - 6
    hole = opening_mask(WINGW, WINGH, ox, oy, w_open=12, pier_h=11, shrink=0.3)
    ys, xs = np.nonzero(hole)
    for x, y in zip(xs, ys):
        v = oy - y
        s = (1, 2, 4)[level]
        if level and (v + x) % 4 == 0:
            s += 1
        if level == 2 and abs(x - ox) < 2 and v > 3:
            s = 5
        b.px(int(x), int(y), LIT, min(5, s))
    lay(b, WING, ox, oy, glow_ramp=LIT, glow=(3, 4, 5)[level], skip=())
    if level == 2:
        b.px(ox, oy - 21, LIT, 5)
    b = rot_buf(b, ox, oy - 10, tilt)
    return b


# --------------------------------------------------------------- the landing

def disc_pts(cx, cy, r, n=24):
    return [(cx + math.cos(math.tau * k / n) * r, cy + math.sin(math.tau * k / n) * r) for k in range(n)]


def sill(ramp=LIT, fr=0):
    """The threshold of a door, on the floor: what crosses this ring goes through."""
    b = Buf(28, 28)
    c = 13.5
    for k in range(32):
        a = math.tau * (k + fr * 0.5) / 32.0
        on = (k % 4) != 3
        if not on:
            continue
        x, y = c + math.cos(a) * 12, c + math.sin(a) * 12
        b.px(x, y, ramp, 5 if k % 4 == 1 else 4)
    for k in range(16):
        a = math.tau * (k - fr * 0.5) / 16.0 + 0.2
        if k % 2 == 0:
            b.px(c + math.cos(a) * 8, c + math.sin(a) * 8, ramp, 3)
    return b


def socket():
    """Where a door can stand: a ring let into the paving, a brass rose in the middle."""
    b = Buf(32, 32)
    c = 15.5
    for y in range(32):
        for x in range(32):
            d = math.hypot(x - c, y - c)
            if 11.5 <= d <= 14.2:
                b.px(x, y, PAVE, 1 if d > 13.2 else 2)
            elif 10.8 <= d < 11.5:
                b.px(x, y, PAVE, 4)
    for k in range(8):
        a = math.tau * k / 8.0
        b.px(c + math.cos(a) * 12.8, c + math.sin(a) * 12.8, BRASS, 4 if k % 2 == 0 else 2)
    for (dx, dy, s) in ((0, -3, 5), (0, -2, 4), (0, 2, 3), (0, 3, 2), (-3, 0, 4), (-2, 0, 4), (2, 0, 3), (3, 0, 2), (0, 0, 5), (-1, -1, 4), (1, 1, 2), (1, -1, 3), (-1, 1, 3)):
        b.px(16 + dx, 16 + dy, BRASS, s)
    return b


def trap(fr=0):
    """A door in the floor, seen from above: a ring of stones round a turning light."""
    S = 44
    b = Buf(S, S)
    c = S / 2.0 - 0.5
    for y in range(S):
        for x in range(S):
            dx, dy = x - c, y - c
            d = math.hypot(dx, dy)
            if d < 14:
                a = math.atan2(dy, dx)
                sw = math.sin(a * 3 + d * 0.45 - fr * 1.57)
                s = 2
                if sw > 0.35:
                    s = 3
                if sw > 0.8:
                    s = 4
                if d < 3:
                    s = 5
                if d > 12.6:
                    s = 1
                b.px(x, y, LIT, s)
    stones = Buf(S, S)
    for k in range(12):
        a0, a1 = math.tau * k / 12.0 + 0.04, math.tau * (k + 1) / 12.0 - 0.04
        pts = [(c + math.cos(a0 + (a1 - a0) * t / 3) * 19.5, c + math.sin(a0 + (a1 - a0) * t / 3) * 19.5) for t in range(4)]
        pts += [(c + math.cos(a1 - (a1 - a0) * t / 3) * 14, c + math.sin(a1 - (a1 - a0) * t / 3) * 14) for t in range(4)]
        one = Buf(S, S)
        m = poly(one, pts, STONE, 4 if math.sin(a0 + 0.3) < 0 else 3)
        edges(one)
        tool(one, m, STONE, 500 + k, 9)
        stones.blit(one)
    for y in range(S):
        for x in range(S):
            d = math.hypot(x - c, y - c)
            if 13.6 < d < 20 and not stones.filled(x, y):
                stones.px(x, y, LIT, 4)
    stones.outline(ramp_override=STONE)
    b.blit(stones)
    return b


WALLW, WALLH = 18, 30
WALLO = (9, 27)


def wall_block(kind='m', rise=1.0, var=0):
    """One block of a wall he raises out of the paving: an 8 deep top, an 18 high
    front with two courses. Kinds: l, m, r (ends and middles of a run), s (alone)."""
    b = Buf(WALLW, WALLH)
    one = Buf(WALLW, WALLH)
    x0, x1 = 1, 16
    g = WALLO[1]
    one.rect(x0, g - 26, x1, g - 19, STONE, 4)          # top
    one.rect(x0, g - 18, x1, g, STONE, 3)               # front
    one.hline(x0, x1, g - 18, STONE, 5)                 # the arris catches the light
    one.hline(x0, x1, g - 26, STONE, 5)
    one.hline(x0, x1, g, STONE, 2)
    for y in range(g - 17, g):
        one.px(x1, y, STONE, 2)
    tool(one, one.ramp != EMPTY, STONE, 600 + var, 11)
    # courses, with his light in the joints
    one.hline(x0, x1, g - 9, LIT, 4)
    jx = (8, 5)[var]
    one.vline(x0 + jx, g - 17, g - 10, LIT, 4)
    one.vline(x0 + (jx + 7) % 15, g - 8, g - 1, LIT, 3)
    if kind in ('m', 'r'):
        one.vline(x0, g - 25, g - 1, LIT, 3)
    one.hline(x0 + 2, x1 - 2, g - 22, STONE, 3)
    if kind in ('l', 's'):
        one.vline(x0, g - 25, g - 1, STONE, 4)
    one.outline(ramp_override=STONE)
    if kind in ('m', 'r'):
        for y in range(WALLH):
            if one.get(0, y) and one.get(0, y)[1] == 0:
                one.erase(0, y)
    if kind in ('m', 'l'):
        for y in range(WALLH):
            if one.get(17, y) and one.get(17, y)[1] == 0:
                one.erase(17, y)
    if rise >= 1.0:
        return one
    off = int(round(26 * (1.0 - rise)))
    b.blit(one, dy=off)
    for y in range(g + 1, WALLH):
        for x in range(WALLW):
            b.erase(x, y)
    for k in range(7):
        b.px(1 + h(k, 70 + off) % 16, g - (h(k, 71) % 2), DIRT, 4 if k % 2 else 5)
    return b


def flare(ramp=LIT, fr=0):
    """A shot going through a door: a ring of light that opens and goes."""
    b = Buf(24, 24)
    c = 11.5
    r = (3, 6, 9, 11)[fr]
    n = 14
    for k in range(n):
        a = math.tau * k / n + fr * 0.2
        if fr == 3 and k % 2:
            continue
        b.px(c + math.cos(a) * r, c + math.sin(a) * r, ramp, 5 if fr < 2 else 4)
        if fr < 2:
            b.px(c + math.cos(a) * (r - 1), c + math.sin(a) * (r - 1), ramp, 3)
    if fr == 0:
        b.rect(c - 1, c - 1, c + 1, c + 1, EYEWHITE, 5)
    return b


def dust(fr=0):
    b = Buf(36, 22)
    for k in range(9):
        cx = 18 + (h(k, 801) % 25) - 12 + (fr * (1 if k % 2 else -1)) * 2
        cy = 15 - fr * 2 - (h(k, 803) % 5)
        r = 2.5 + (h(k, 805) % 3) + fr * 0.6
        if fr == 3 and k % 2:
            continue
        b.ellipse(cx, cy, r, r * 0.8, DIRT, (4, 4, 3, 3)[fr] + (1 if k % 3 == 0 else 0))
    edges(b)
    return b


def tread(v=0):
    """A step of the great stair, 16 x 16: a tread and the riser under its nosing."""
    b = Buf(16, 16)
    b.rect(0, 0, 15, 11, PAVE, 4)
    b.hline(0, 15, 0, PAVE, 5)
    b.hline(0, 15, 11, PAVE, 5)
    b.rect(0, 12, 15, 15, PAVE, 2)
    b.hline(0, 15, 15, PAVE, 1)
    if v == 1:
        b.vline(15, 1, 10, PAVE, 2)
        b.vline(15, 12, 15, PAVE, 1)
    for k in range(4):
        b.px(h(k, 900 + v) % 16, 2 + h(k, 901 + v) % 8, PAVE, 3)
    return b


def pave(v=0):
    """The landing: square slate flags, 32 x 32, each made of four tiles.
    v: 0..3 the four corners of a flag (top left, top right, bottom left,
    bottom right) in the common slate, 4..7 the same in the paler one,
    8 a top left with a crack, 9 a bottom right worn hollow."""
    b = Buf(16, 16)
    corner = v % 4 if v < 8 else (0 if v == 8 else 3)
    ramp = PAVE2 if 4 <= v < 8 else PAVE
    top, left = corner in (0, 1), corner in (0, 2)
    b.rect(0, 0, 15, 15, ramp, 3)
    if top:
        b.hline(0, 15, 0, PAVE, 1)
        b.hline(0 if not left else 1, 15, 1, ramp, 4)
    if left:
        b.vline(0, 0, 15, PAVE, 1)
        b.vline(1, 1 if top else 0, 15, ramp, 4)
    if not top:
        b.hline(0 if not left else 2, 15, 15, ramp, 2)
    if not left:
        b.vline(15, 0 if not top else 2, 15, ramp, 2)
    rnd = random.Random(1000 + v)
    for _ in range(4):
        x, y = rnd.randint(2, 13), rnd.randint(2, 13)
        b.px(x, y, ramp, 2 if rnd.random() < 0.7 else 4)
    if v == 8:
        x, y = 4, 2
        for t in range(14):
            b.px(x, y, ramp, 1)
            x += 1 if h(t, 8) % 3 else 0
            y += 1
            if y > 15 or x > 15:
                break
    if v == 9:
        for (x, y) in ((3, 5), (4, 5), (5, 6), (4, 6), (6, 6), (7, 7), (5, 7), (6, 8)):
            b.px(x, y, ramp, 4)
        b.px(4, 4, ramp, 2)
        b.px(5, 4, ramp, 2)
    return b


def baluster_run():
    """A length of balustrade along the top of the landing: coping, five
    turned balusters, a plinth."""
    W, H = 34, 28
    b = Buf(W, H)
    g = H - 3
    body = Buf(W, H)
    ashlar(body, 1, g - 4, W - 2, g, seed=1)
    for k in range(5):
        x = 4 + k * 6
        for y in range(g - 18, g - 4):
            t = (y - (g - 18)) / 14.0
            wv = 1 if t < 0.25 else 2 if t < 0.45 else 3 if t < 0.8 else 2
            for dx in range(-wv // 2 - (1 if wv == 3 else 0), wv // 2 + 1):
                body.px(x + dx, y, STONE, 4 if dx < 0 else 3 if dx == 0 else 2)
    ashlar(body, 0, g - 23, W - 1, g - 18, seed=2)
    body.hline(0, W - 1, g - 23, STONE, 5)
    body.hline(0, W - 1, g - 22, STONE, 4)
    body.outline(ramp_override=STONE)
    b.blit(body)
    return b


def newel():
    W, H = 16, 38
    b = Buf(W, H)
    g = H - 3
    one = Buf(W, H)
    ashlar(one, 2, g - 24, 13, g, seed=5)
    one.rect(2, g - 28, 13, g - 25, STONE, 4)
    one.hline(2, 13, g - 28, STONE, 5)
    one.ellipse(7.5, g - 31, 3.4, 3.2, STONE, 3)
    one.px(6, g - 33, STONE, 5)
    one.px(7, g - 33, STONE, 4)
    one.px(6, g - 32, STONE, 4)
    one.vline(13, g - 23, g - 1, STONE, 2)
    one.hline(3, 12, g - 12, STONE, 2)
    one.outline(ramp_override=STONE)
    b.blit(one)
    return b


def timber(b, p0, p1, w=2.4, dark=0):
    one = Buf(b.w, b.h)
    poly(one, rect_pts(p0, p1, w, 0.4), WOOD, 3 - dark)
    edges(one)
    one.outline()
    b.blit(one)


def half_arch(kind=0):
    """An arch he has not finished: piers, a few voussoirs, the timber centring
    they are built on. kind 1 has only the piers, the centring and a ladder."""
    W, H = 60, 70
    b = Buf(W, H)
    ox, oy = W // 2, H - 5
    ri = 14.0
    if kind == 0:
        keep = [st for st in GATE if st[0] == 'pier' or (st[0] == 'vous' and st[2] in (200, 201))]
    else:
        keep = [st for st in GATE if st[0] == 'pier' and st[2] in (100, 101, 110, 111)]
    # the centring: a timber rib on two props
    ys = oy - 32 if kind == 0 else oy - 21
    pts = [(ox + math.cos(math.radians(180 - 180 * t / 10.0)) * (ri - 1.5), ys - math.sin(math.radians(180 - 180 * t / 10.0)) * (ri - 1.5)) for t in range(11)]
    for p0, p1 in zip(pts[:-1], pts[1:]):
        timber(b, p0, p1, 2.6)
    timber(b, (ox - ri + 2, ys + 1), (ox + ri - 2, ys + 1), 2.4)
    timber(b, (ox, ys - ri + 2), (ox, ys + 1), 2.0, dark=1)
    timber(b, (ox - 8, ys - 9), (ox, ys + 1), 2.0, dark=1)
    timber(b, (ox + 8, ys - 9), (ox, ys + 1), 2.0, dark=1)
    lay(b, keep, ox, oy, glow_ramp=STONE, glow=1)
    if kind == 0:
        timber(b, (ox + 9, oy), (ox + 9, ys + 2), 2.6)
        timber(b, (ox - 9, oy), (ox - 9, ys + 2), 2.6, dark=1)
        # a voussoir waiting on the ground, and a lewis rope
        rblock(b, (ox + 13, oy - 3), (ox + 22, oy - 3), 6, seed=711)
    else:
        # a ladder leant on the right pier
        for sgn in (0, 6):
            timber(b, (ox + 26 + sgn, oy), (ox + 15 + sgn, oy - 34), 1.8)
        for k in range(5):
            y = oy - 5 - k * 7
            t = (oy - y) / 34.0
            x = ox + 26 - 11 * t
            b.line(x, y, x + 6, y, WOOD, 4)
    return b


def stack():
    """Dressed stone on a pallet, ready to set."""
    W, H = 36, 30
    b = Buf(W, H)
    g = H - 4
    pal = Buf(W, H)
    pal.rect(2, g - 3, W - 3, g, WOOD, 3)
    pal.hline(2, W - 3, g - 3, WOOD, 4)
    for x in (4, 17, W - 6):
        pal.rect(x, g - 1, x + 2, g, WOOD, 1)
    pal.outline()
    b.blit(pal)
    for (x0, y0, w, hh2, seed) in ((3, g - 12, 14, 8, 1), (18, g - 12, 14, 8, 2), (9, g - 21, 15, 8, 3)):
        one = Buf(W, H)
        one.rect(x0, y0 - 3, x0 + w, y0 - 1, STONE, 4)
        one.hline(x0, x0 + w, y0 - 3, STONE, 5)
        ashlar(one, x0, y0, x0 + w, y0 + hh2, seed=seed)
        one.outline(ramp_override=STONE)
        b.blit(one)
    # a chalk mark on the top one: where it goes
    b.line(14, g - 17, 18, g - 17, BONE, 5)
    b.px(16, g - 18, BONE, 5)
    return b


def banker():
    """A mason's banker with a block on it, half dressed, and his tools."""
    W, H = 38, 30
    b = Buf(W, H)
    g = H - 4
    one = Buf(W, H)
    ashlar(one, 4, g - 10, W - 5, g, seed=9)
    one.rect(3, g - 14, W - 4, g - 11, STONE, 4)
    one.hline(3, W - 4, g - 14, STONE, 5)
    one.outline(ramp_override=STONE)
    b.blit(one)
    blk = Buf(W, H)
    blk.rect(9, g - 20, 22, g - 18, STONE, 5)
    ashlar(blk, 9, g - 17, 22, g - 15, seed=10)
    for x in range(9, 23, 2):
        blk.px(x, g - 16, STONE, 2)                  # the tooled face
    blk.outline(ramp_override=STONE)
    b.blit(blk)
    # a chisel and a square
    b.line(25, g - 16, 31, g - 18, STEEL, 4)
    b.px(25, g - 16, WOOD, 3)
    b.px(24, g - 16, WOOD, 3)
    b.line(26, g - 15, 32, g - 15, BRASS, 4)
    b.line(32, g - 15, 32, g - 19, BRASS, 3)
    for k in range(6):
        b.px(6 + h(k, 33) % 26, g + 1 - h(k, 34) % 2, DIRT, 4)
    return b


def hoist():
    """Sheerlegs: two poles, a pulley, and a block hanging in a lewis."""
    W, H = 40, 64
    b = Buf(W, H)
    g = H - 4
    top = (W // 2, 5)
    timber(b, (W // 2 + 13, g), top, 2.6, dark=1)
    timber(b, (W // 2 - 13, g), top, 2.8)
    timber(b, (W // 2 - 9, g - 12), (W // 2 + 9, g - 12), 2.0, dark=1)
    b.ellipse(top[0], top[1] + 3, 2.2, 2.2, STEEL, 3)
    b.px(top[0] - 1, top[1] + 2, STEEL, 5)
    for y in range(top[1] + 5, g - 30):
        b.px(top[0] + 1, y, STRAW, 3 if y % 3 else 4)
    # the rope comes down to the windlass on the left leg
    b.line(top[0] - 1, top[1] + 5, W // 2 - 10, g - 14, STRAW, 3)
    blk = Buf(W, H)
    blk.rect(top[0] - 6, g - 33, top[0] + 7, g - 31, STONE, 5)
    ashlar(blk, top[0] - 6, g - 30, top[0] + 7, g - 23, seed=12)
    blk.px(top[0] + 1, g - 32, STEEL, 2)
    blk.outline(ramp_override=STONE)
    b.blit(blk)
    b.ellipse(W // 2 - 10, g - 14, 2.5, 2.5, WOOD, 3)
    b.px(W // 2 - 11, g - 15, WOOD, 5)
    return b


def tub():
    W, H = 20, 16
    b = Buf(W, H)
    g = H - 3
    one = Buf(W, H)
    one.rect(2, g - 7, W - 3, g, WOOD, 3)
    one.hline(2, W - 3, g - 7, WOOD, 4)
    one.rect(3, g - 7, W - 4, g - 5, BONE, 3)
    one.hline(3, W - 4, g - 7, BONE, 4)
    one.vline(W - 3, g - 6, g, WOOD, 2)
    one.outline()
    b.blit(one)
    b.line(9, g - 7, 14, g - 11, STEEL, 4)
    b.px(15, g - 12, WOOD, 3)
    return b


def chips(seed=1):
    W, H = 30, 12
    b = Buf(W, H)
    rnd = random.Random(40 + seed)
    for k in range(22):
        x, y = rnd.randint(1, W - 2), rnd.randint(2, H - 2)
        s = rnd.choice((3, 4, 5))
        b.px(x, y, STONE, s)
        if rnd.random() < 0.3:
            b.px(x + 1, y, STONE, s - 1)
            b.px(x, y + 1, PAVE, 1)
    return b


def chalk(kind=0):
    """His setting-out on the paving: a line with ticks and an arc struck from a point."""
    W, H = 60, 30
    b = Buf(W, H)
    if kind == 0:
        b.line(2, 20, 57, 14, BONE, 4)
        for k in range(5):
            x = 8 + k * 11
            y = 20 - (x - 2) * 6 / 55.0
            b.line(x, y - 2, x, y + 2, BONE, 3)
        b.px(30, 17, BONE, 5)
        for t in range(26):
            a = math.radians(200 + t * 5.6)
            b.px(30 + math.cos(a) * 14, 17 + math.sin(a) * 9, BONE, 3 if t % 3 else 4)
    else:
        for t in range(40):
            a = math.radians(10 + t * 4)
            b.px(30 + math.cos(a) * 24, 4 + math.sin(a) * 18, BONE, 3 if t % 4 else 4)
        b.line(30, 4, 30, 26, BONE, 3)
        b.line(22, 22, 38, 22, BONE, 4)
        b.px(30, 4, BONE, 5)
    # chalk is not solid: it goes faint in places
    for y in range(H):
        for x in range(W):
            if b.filled(x, y) and h(x * 17 + y * 5, 11 + kind) % 4 == 0:
                b.erase(x, y)
    return b


def remains():
    b = heap(2, full=True)
    # two stones of his little arches, and the chips
    rblock(b, (CX - 44, GROUND - 4), (CX - 36, GROUND - 6), 6, seed=801)
    rblock(b, (CX + 40, GROUND - 3), (CX + 47, GROUND - 2), 5, seed=802)
    for k in range(14):
        b.px(CX - 40 + (h(k, 811) % 82), GROUND - 1 + (h(k, 813) % 3), STONE, 4 if k % 2 else 5)
    return b


def block(fr=0):
    """A block he drives through a door, tumbling."""
    b = Buf(14, 14)
    d = ang(90 + fr * 22.5, 4.0)
    c = (6.5, 6.5)
    rblock(b, (c[0] - d[0], c[1] - d[1]), (c[0] + d[0], c[1] + d[1]), 7, seed=900 + fr)
    b.px(c[0], c[1], LIT, 4)
    return b


def cropped(buf, origin, pad=1):
    a = buf.ramp != EMPTY
    ys, xs = np.nonzero(a)
    x0, x1 = max(0, xs.min() - pad), min(buf.w - 1, xs.max() + pad)
    y0, y1 = max(0, ys.min() - pad), min(buf.h - 1, ys.max() + pad)
    out = Buf(x1 - x0 + 1, y1 - y0 + 1)
    out.blit(buf, dx=-x0, dy=-y0)
    return out, (int(origin[0] - x0), int(origin[1] - y0))


def build(pack):
    pack.ground = 'threshold'
    pack.boss('gatewright', boss_frame, ANIMS, FW, FH, (CX, GROUND), cols=12)
    pack.prop('gatewright_wing', [wing(0), wing(1), wing(2)], (WINGW // 2, WINGH - 6), pal=PAL)
    pack.prop('gatewright_gate_a', [gate(LIT, r) for r in (0.3, 0.6, 0.85, 1.0)], GO, pal=PAL)
    pack.prop('gatewright_gate_b', [gate(TEAL, r) for r in (0.3, 0.6, 0.85, 1.0)], GO, pal=PAL)
    pack.prop('gatewright_key_a', [keystone_piece(LIT, k) for k in range(3)], GO, pal=PAL)
    pack.prop('gatewright_key_b', [keystone_piece(TEAL, k) for k in range(3)], GO, pal=PAL)
    pack.prop('gatewright_veil_a', [veil(LIT, f) for f in range(4)], GO)
    pack.prop('gatewright_veil_b', [veil(TEAL, f) for f in range(4)], GO)
    pack.prop('gatewright_gate_fall', [gate_fall(k) for k in range(3)], (GO[0] + 8, GO[1]), pal=PAL)
    pack.prop('gatewright_rubble', [rubble(1), rubble(2)], (26, 18), pal=PAL)
    pack.prop('gatewright_sill_a', [sill(LIT, f) for f in range(4)], (14, 14), pal=PAL)
    pack.prop('gatewright_sill_b', [sill(TEAL, f) for f in range(4)], (14, 14), pal=PAL)
    pack.prop('gatewright_socket', socket(), (16, 16), pal=PAL)
    pack.prop('gatewright_trap', [trap(f) for f in range(4)], (22, 22), pal=PAL)
    pack.prop('gatewright_wall', [wall_block(k, r, v) for (k, v) in (('l', 0), ('m', 0), ('m', 1), ('r', 1), ('s', 0)) for r in (0.35, 0.7, 1.0)], WALLO, pal=PAL)
    pack.prop('gatewright_flare_a', [flare(LIT, f) for f in range(4)], (12, 12), pal=PAL)
    pack.prop('gatewright_flare_b', [flare(TEAL, f) for f in range(4)], (12, 12), pal=PAL)
    pack.prop('gatewright_dust', [dust(f) for f in range(4)], (18, 18), pal=PAL)
    pack.prop('gatewright_baluster', baluster_run(), (17, 25), pal=PAL)
    pack.prop('gatewright_newel', newel(), (8, 35), pal=PAL)
    pack.prop('gatewright_halfarch_a', half_arch(0), (30, 65), pal=PAL)
    pack.prop('gatewright_halfarch_b', half_arch(1), (30, 65), pal=PAL)
    pack.prop('gatewright_stack', stack(), (18, 26), pal=PAL)
    pack.prop('gatewright_banker', banker(), (19, 26), pal=PAL)
    pack.prop('gatewright_hoist', hoist(), (20, 60), pal=PAL)
    pack.prop('gatewright_tub', tub(), (10, 13), pal=PAL)
    pack.prop('gatewright_chips_a', chips(1), (15, 6), pal=PAL)
    pack.prop('gatewright_chips_b', chips(2), (15, 6), pal=PAL)
    pack.prop('gatewright_chalk_a', chalk(0), (30, 15), pal=PAL)
    pack.prop('gatewright_chalk_b', chalk(1), (30, 15), pal=PAL)
    pack.prop('gatewright_block', [block(f) for f in range(4)], (7, 10), pal=PAL)
    rem, ro = cropped(remains(), (CX, GROUND))
    pack.prop('gatewright_remains', rem, ro, pal=PAL)
    for v in range(10):
        pack.tile('gatewright_pave_%d' % v, pave(v), pal=PAL)
    for v in range(2):
        pack.tile('gatewright_tread_%d' % v, tread(v), pal=PAL)
