"""Bell-Ringer Osk, He Still Keeps the Hours (floor 7, the Sunken Chapel).

A huge hunched sexton who carries the chapel's great bell on his back like a
shell: he sleeps under it, and stands up with it. A cowl pulled down over
whatever face is left, a wet grey cassock, and one long arm wound with
bell-rope that ends in a hand-bell the size of a barrel.

He is drawn from one side view (the game mirrors it) by a small rig: every
frame is a set of pose numbers fed to `osk()`. The bells (the one on his
back, the one in his fist, the ones that fall from the dark) all come from
`bell()`, a tilted solid of revolution shaded as cast bronze.

Also here: the nave (flagstones, the hour dial set in the floor, pews,
columns, pools of standing water), the fallen bells and what is left of him."""
import math, random
import numpy as np
from PIL import Image, ImageDraw
from core import *
from enemies import ghost

FW, FH = 128, 112
GROUND = 104
CX = 58

VERD = GREEN             # verdigris
COWL = PANTS             # the hood: darker and wetter than the cassock
ROPE = STRAW

PAL = build_palette({
    BRASS: '#a2733a',    # bell bronze
    VERD: '#5f9484',     # verdigris: duller and greyer than rootglass
    TOP: '#7d8796',      # wet grey cloth
    COWL: '#3f4658',
    SKIN: '#a3aba2',     # hands that have been under water a long time
    ROPE: '#bca672',
    LEATHER: '#6d4d38',
    WOOD: '#80634a',     # damp oak
    STONE: '#868d94',
    DARK: '#3a3944',
})

LIGHT = (-0.50, -0.86)
L3 = (-0.42, -0.72, 0.55)


# --------------------------------------------------------------- drawing helpers

def put(b, mask, ramp, shade):
    b.ramp[mask] = ramp
    if isinstance(shade, np.ndarray):
        b.shade[mask] = np.clip(shade[mask], 0, 5).astype(np.uint8)
    else:
        b.shade[mask] = max(0, min(5, int(shade)))


def band(lit, lo=1, hi=5):
    """A lighting value (-1..1) as one of the ramp's shades."""
    s = np.full(lit.shape, 3, np.int32)
    s[lit > 0.38] = 4
    s[lit > 0.80] = 5
    s[lit < -0.18] = 2
    s[lit < -0.66] = 1
    return np.clip(s, lo, hi)


def capsule(b, pts, r0, r1, ramp, lo=1, hi=5, dark=0, light=LIGHT):
    """A rounded limb along a polyline, thicker at one end, shaded as a tube."""
    samples = []
    total = sum(math.hypot(q[0] - p[0], q[1] - p[1]) for p, q in zip(pts[:-1], pts[1:])) or 1.0
    acc = 0.0
    for p, q in zip(pts[:-1], pts[1:]):
        L = math.hypot(q[0] - p[0], q[1] - p[1])
        n = max(1, int(L * 2))
        for i in range(n + 1):
            t = i / n
            k = (acc + L * t) / total
            samples.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t, r0 + (r1 - r0) * k))
        acc += L
    if len(pts) == 1:
        samples = [(pts[0][0], pts[0][1], r0)]
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    best = np.full((b.h, b.w), 9.0)
    nx = np.zeros((b.h, b.w))
    ny = np.zeros((b.h, b.w))
    for (cx, cy, r) in samples:
        dx, dy = (xs - cx) / r, (ys - cy) / r
        d = dx * dx + dy * dy
        m = d < best
        best[m] = d[m]
        nx[m] = dx[m]
        ny[m] = dy[m]
    inside = best <= 1.0
    lit = nx * light[0] + ny * light[1]
    put(b, inside, ramp, np.clip(band(lit, lo, hi) - dark, 1, 5))
    return inside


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


def lerp(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def add(a, b):
    return (a[0] + b[0], a[1] + b[1])


# --------------------------------------------------------------- bells

def _prof(u):
    """Radius of a bell along its axis, 0 at the crown to 1 at the lip, as a
    fraction of the lip radius: a square shoulder, a straight waist, a flare."""
    t = np.clip(u / 0.2, 0, 1)
    return 0.34 + 0.2 * np.sqrt(1 - (1 - t) ** 2) + 0.46 * np.clip(u, 0, 1) ** 3.2


def bell(b, crown, ang, L, R, mouth=0.3, look_in=False, crack=0.0, crack_t=0.25, verd=1.0, seed=1, dark=0,
         glow=0, loop=True, clapper=None, wires=True):
    """Cast bronze, tilted any way. `crown` is the middle of the flat top,
    `ang` the direction from crown to mouth, `L` the height and `R` the lip
    radius. `mouth` is how round the lip looks (0 = seen dead from the side);
    with `look_in` the mouth is turned toward us and we see into it.
    `crack` 0..1 runs a split up from the lip (teal shows in it when `glow`).
    Returns the buffer's mask of the bell."""
    ax, ay = math.cos(ang), math.sin(ang)
    nx, ny = -ay, ax
    one = Buf(b.w, b.h)
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    rx, ry = xs - crown[0], ys - crown[1]
    du = rx * ax + ry * ay
    dv = rx * nx + ry * ny
    u = du / L
    f = _prof(u)
    Rr = np.maximum(0.01, R * f)
    k = abs(mouth)
    lipx = np.sqrt(np.clip(1 - (dv / R) ** 2, 0, 1))
    wall = (u >= 0) & (u <= 1) & (np.abs(dv) <= Rr)
    cap = (u < 0) & ((du / 2.2) ** 2 + (dv / (R * 0.33)) ** 2 <= 1)
    lip = (u > 1) & (np.abs(dv) <= R) & (du - L <= k * R * lipx)
    body = wall | cap | lip
    # the lit side of a turned surface: across the bell, and tipping back where it flares
    t = np.clip(dv / Rr, -1, 1)
    slope = R * (_prof(u + 0.02) - _prof(u - 0.02)) / (0.04 * L)
    n2x = nx * t - ax * slope * 0.7
    n2y = ny * t - ay * slope * 0.7
    nz = np.sqrt(np.clip(1 - t * t, 0, 1))
    ln = np.sqrt(n2x * n2x + n2y * n2y + nz * nz) + 1e-6
    lit = (n2x * L3[0] + n2y * L3[1] + nz * L3[2]) / ln
    sh = np.full(lit.shape, 3, np.int32)
    sh[lit > 0.80] = 4
    sh[lit > 0.955] = 5
    sh[lit < 0.42] = 2
    sh[lit < 0.02] = 1
    # the top is a flat plate; the lip a thick rolled edge
    sh[cap] = 4 if (ny * L3[1] + nx * L3[0]) * 0 + (-ax * L3[0] - ay * L3[1]) > 0.1 else 2
    side = dv * (nx * L3[0] + ny * L3[1])
    sh[lip & (side > 0)] = 4
    sh[lip & (side <= 0)] = 2
    sh[lip & (du - L > k * R * lipx - 1.2)] = 1
    if wires:
        # moulding wires round the shoulder and above the sound bow
        w1 = wall & (np.abs(du - L * 0.25) < 0.55)
        w2 = wall & (np.abs(du - L * 0.86) < 0.55)
        sh[w1 | w2] -= 1
        w3 = wall & (np.abs(du - L * 0.25 - 1.4) < 0.5) & (sh < 5)
        w4 = wall & (np.abs(du - L * 0.86 - 1.4) < 0.5) & (sh < 5)
        sh[w3 | w4] += 1
    sh = np.clip(sh - dark, 1, 5)
    put(one, body, BRASS, sh)
    # verdigris: blooms in the hollows and streaks that ran down from the wires
    if verd > 0:
        s1 = np.sin(du * 0.61 + seed * 1.3) + np.sin(dv * 0.53 + seed * 2.1) + np.sin((du - dv) * 0.37 + seed * 0.7)
        bloom = wall & (s1 > 2.62 - 0.42 * verd)
        col = np.round(dv).astype(np.int64)
        hv = np.vectorize(lambda c: h(c, seed) % 11)(col)
        run = np.vectorize(lambda c: 3 + h(c, seed + 5) % max(2, int(L * 0.3)))(col)
        streak = wall & (hv < 1 + int(verd * 1.2)) & (du > L * 0.27) & (du < L * 0.27 + run)
        streak |= wall & (hv == 7) & (du > L * 0.88) & (du < L * 0.88 + run * 0.5) & (verd >= 1)
        v = (bloom | streak)
        put(one, v, VERD, np.clip(sh, 2, 4))
    if look_in:
        # the mouth is turned to us: the dark inside, with the far wall catching a little light
        e = ((du - L) / max(0.01, k * R)) ** 2 + (dv / R) ** 2
        inside = e <= 0.78
        put(one, inside, INK, 1)
        far = inside & (du - L > k * R * 0.05)
        put(one, far, BRASS, 1)
        put(one, far & (du - L > k * R * 0.5) & (side > 0), BRASS, 2)
    if loop:
        # the cannons: the loop it hung by
        c0 = (crown[0] - ax * 2.0, crown[1] - ay * 2.0)
        w = max(2.0, R * 0.2)
        hgt = max(3.0, L * 0.13)
        lp = ((du + hgt * 0.5 + 1.5) / (hgt * 0.5 + 1.0)) ** 2 + (dv / (w + 1.0)) ** 2 <= 1
        hole = ((du + hgt * 0.5 + 1.5) / max(0.6, hgt * 0.5 - 0.6)) ** 2 + (dv / max(0.6, w - 1.2)) ** 2 <= 1
        m = lp & ~hole & (u < 0) & ~cap
        put(one, m, BRASS, np.clip(np.where(side > 0, 4, 2) - dark, 1, 5))
    if crack > 0:
        # a split climbing from the lip
        n = int(L * crack * 0.72) * 2
        for i in range(n + 1):
            uu = 1.0 + (k * R / L) * 0.8 - (i / max(1, n)) * (crack * 0.72 + (k * R / L) * 0.8)
            tt = crack_t + 0.10 * math.sin(uu * 17 + seed) + 0.05 * math.sin(uu * 43 + seed * 2)
            rr = R * float(_prof(np.array(min(1.0, uu))))
            x = crown[0] + ax * uu * L + nx * tt * rr
            y = crown[1] + ay * uu * L + ny * tt * rr
            xi, yi = int(round(x)), int(round(y))
            if one.filled(xi, yi):
                wide = crack > 0.75 and uu > 0.72
                one.px(xi, yi, INK, 0)
                if one.filled(xi, yi + 1) and i % 2 == 0:
                    one.px(xi, yi + 1, INK, 1)
                if wide:
                    one.px(xi + 1, yi, INK, 1)
                if glow and i % 3 == 1:
                    one.px(xi, yi, PORTAL, 5 if glow > 1 else 4)
                    if glow > 1 and wide:
                        one.px(xi + 1, yi, PORTAL, 4)
    one.outline()
    if clapper is not None:
        # hangs out of the mouth on its strap
        cl = Buf(b.w, b.h)
        mx, my = crown[0] + ax * L, crown[1] + ay * L
        x0, y0 = mx + nx * clapper[0] * R, my + ny * clapper[0] * R
        x1, y1 = x0 + clapper[1], y0 + clapper[2]
        cl.line(x0, y0, x1, y1, LEATHER, 2)
        capsule(cl, [(x1, y1), (x1 + (x1 - x0) * 0.25, y1 + (y1 - y0) * 0.25 + 1)], 2.4, 2.8, STEEL, lo=2, hi=5)
        cl.outline()
        b.blit(cl)
    b.blit(one)
    return body


# --------------------------------------------------------------- Osk

BL, BR = 37.0, 25.0      # the great bell: height, lip radius
HL, HR = 15.0, 10.5      # the hand-bell


def default_pose():
    return dict(
        dx=0, dy=0,
        hip=(-6, -27), neck=(15, -54),         # relative to (CX, GROUND)
        head=(0, 0), nod=0.0, eye=1,
        elbow=(24, -29), fist=(40, -24),       # the long arm
        hb=(90.0, 0, 0),                        # the hand-bell: angle of its axis in degrees, offset from the fist; None = let go
        hb_crack=0.0,
        rope=0,                                 # slack hanging off the fist
        far=((19, -39), (23, -33)),            # far arm: elbow, hand
        feet=((2, 0), (-11, 0)),               # near foot (x, lift), far foot
        tilt=0.0, shell=(0, 0),                # the great bell: extra tilt, offset
        clap=(0, 0),                           # the clapper's swing
        crack=0.8, glow=1,
        hem=0, cowl=0, extra=None, under=None, no_legs=False, body=True, shell_on=True, arm_front=True)


def boot(buf, at, dark):
    x, y = at
    capsule(buf, [(x - 2, y - 3.5), (x + 6, y - 3)], 3.6, 3.0, LEATHER, lo=1, hi=4, dark=dark)
    buf.rect(x - 5, y - 1, x + 9, y, LEATHER, 1)
    buf.px(x + 9, y - 1, LEATHER, 2 - dark)
    buf.px(x + 9, y - 2, LEATHER, 3 - dark)
    # wrappings
    for k in (0, 3):
        buf.px(x + k, y - 5, ROPE, 3 - dark)
        buf.px(x + k + 1, y - 4, ROPE, 2 - dark)


def arm(b, sh_, el, fi, hb, hb_crack, rope, dark=0):
    """The long arm: a sleeve to the elbow, a forearm wound with bell-rope,
    a fist, and (unless he has let go of it) the hand-bell."""
    fdx, fdy = fi[0] - el[0], fi[1] - el[1]
    fl_ = math.hypot(fdx, fdy) or 1.0
    fdx, fdy = fdx / fl_, fdy / fl_
    if hb is not None:
        ha = math.radians(hb[0])
        hcx, hcy = fi[0] + math.cos(ha) * 6 + hb[1], fi[1] + math.sin(ha) * 6 + hb[2]
        hbuf = Buf(FW, FH)
        # the wooden stock the rope is made fast to
        hbuf.line(fi[0], fi[1], hcx, hcy, WOOD, 3, width=3)
        hbuf.line(fi[0] + 1, fi[1], hcx + 1, hcy, WOOD, 2)
        hbuf.outline()
        b.blit(hbuf)
        bell(b, (hcx, hcy), ha, HL, HR, mouth=0.3, crack=hb_crack, seed=7, verd=0.5, loop=False)
    if rope:
        # a loop of slack off the back of the fist
        rp = Buf(FW, FH)
        last = (fi[0] - fdx * 3, fi[1] - fdy * 3)
        for i in range(1, rope + 1):
            t = i / float(rope)
            q = (fi[0] - fdx * 3 - 5 * math.sin(t * math.pi) - 2.0 * t, fi[1] - fdy * 3 + rope * t)
            rp.line(last[0], last[1], q[0], q[1], ROPE, 3)
            last = q
        rp.px(last[0], last[1] + 1, ROPE, 2)
        rp.outline()
        b.blit(rp)
    ar = Buf(FW, FH)
    udx, udy = el[0] - sh_[0], el[1] - sh_[1]
    ul = math.hypot(udx, udy) or 1.0
    udx, udy = udx / ul, udy / ul
    capsule(ar, [sh_, el], 6.6, 5.6, ROPE, lo=2, hi=4, dark=dark)
    for c in range(int(ul / 2.6) + 2):
        d0 = 2.0 + c * 2.6
        for j in range(-9, 10):
            q = (sh_[0] + udx * (d0 + j * 0.34) - udy * j, sh_[1] + udy * (d0 + j * 0.34) + udx * j)
            xi, yi = int(round(q[0])), int(round(q[1]))
            gp = ar.get(xi, yi)
            if gp and gp[0] == ROPE:
                ar.px(xi, yi, ROPE, 1)
    # what is left of the sleeve
    capsule(ar, [(sh_[0] - udx * 1, sh_[1] - udy * 1), (sh_[0] + udx * 3.0, sh_[1] + udy * 3.0)], 7.0, 6.6, TOP, lo=1, hi=4, dark=dark)
    for k in range(-7, 8):
        q = (sh_[0] + udx * 6 - udy * k, sh_[1] + udy * 6 + udx * k)
        d = h(k, 51) % 4
        for t in range(d):
            gp = ar.get(int(round(q[0] + udx * t)), int(round(q[1] + udy * t)))
            if gp:
                ar.px(q[0] + udx * t, q[1] + udy * t, TOP, 2)
    ar.outline()
    fo = Buf(FW, FH)
    w0 = (el[0] - fdx * 1, el[1] - fdy * 1)
    capsule(fo, [w0, fi], 5.4, 5.8, ROPE, lo=2, hi=4, dark=dark)
    # the turns of the rope: a dark line between each coil and the next
    n = int(fl_ / 2.6)
    for c in range(n + 1):
        d0 = 1.0 + c * 2.6
        for j in range(-8, 9):
            q = (w0[0] + fdx * (d0 + j * 0.34) - fdy * j, w0[1] + fdy * (d0 + j * 0.34) + fdx * j)
            xi, yi = int(round(q[0])), int(round(q[1]))
            gp = fo.get(xi, yi)
            if gp and gp[0] == ROPE:
                fo.px(xi, yi, ROPE, 1)
    # the fist
    capsule(fo, [fi, (fi[0] + fdx * 2.5, fi[1] + fdy * 2.5)], 6.4, 5.8, SKIN, lo=1, hi=4, dark=dark)
    for k in (-2.5, 0.5, 3.5):
        for d in (3.5, 4.5, 5.5, 6.5):
            q = (fi[0] + fdx * d - fdy * k, fi[1] + fdy * d + fdx * k)
            gp = fo.get(int(round(q[0])), int(round(q[1])))
            if gp and gp[0] == SKIN:
                fo.px(q[0], q[1], SKIN, max(1, gp[1] - 2))
    fo.outline()
    b.blit(ar)
    b.blit(fo)


def osk(**kw):
    p = default_pose()
    p.update(kw)
    b = Buf(FW, FH)
    ox, oy = CX + p['dx'], GROUND + p['dy']

    def P(v):
        return (ox + v[0], oy + v[1])

    hip, neck = P(p['hip']), P(p['neck'])
    sl = math.hypot(neck[0] - hip[0], neck[1] - hip[1]) or 1.0
    sx, sy = (neck[0] - hip[0]) / sl, (neck[1] - hip[1]) / sl          # up the spine
    bx, by = sy, -sx                                                   # out of the back
    if bx > 0:
        bx, by = -bx, -by
    near_foot = (ox + p['feet'][0][0], GROUND - p['feet'][0][1])
    far_foot = (ox + p['feet'][1][0], GROUND - p['feet'][1][1])
    if p['under']:
        p['under'](b)
    sh_ = (neck[0] - 7, neck[1] + 14)

    # ---- far leg and far arm
    if not p['no_legs'] and p['body']:
        fl = Buf(FW, FH)
        capsule(fl, [(hip[0] - 1, hip[1] + 6), (far_foot[0] + 1, far_foot[1] - 8)], 6.0, 4.6, COWL, lo=1, hi=3, dark=1)
        boot(fl, far_foot, 1)
        fl.outline()
        b.blit(fl)
    if p['far'] and p['body']:
        fa = Buf(FW, FH)
        fs = (neck[0] + 4, neck[1] + 7)
        fe, fh_ = P(p['far'][0]), P(p['far'][1])
        capsule(fa, [fs, fe], 5.0, 4.4, TOP, lo=1, hi=3, dark=1)
        capsule(fa, [fe, fh_], 4.0, 3.6, SKIN, lo=1, hi=3, dark=1)
        capsule(fa, [fh_], 4.0, 4.0, SKIN, lo=1, hi=3, dark=1)
        fa.outline()
        b.blit(fa)
    if not p['arm_front'] and p['fist'] is not None and p['body']:
        arm(b, sh_, P(p['elbow']), P(p['fist']), p['hb'], p['hb_crack'], p['rope'], dark=1)

    # ---- the great bell: he wears it like a shell, mouth to his back, crown up and behind
    mid = ((hip[0] + neck[0]) / 2.0 + bx * 4 + p['shell'][0], (hip[1] + neck[1]) / 2.0 + by * 4 + p['shell'][1])
    if p['shell_on']:
        ang = math.atan2(-by, -bx) + p['tilt']
        ca, sa = math.cos(ang), math.sin(ang)
        crown = (mid[0] - ca * BL, mid[1] - sa * BL)
        bell(b, crown, ang, BL, BR, mouth=0.24, look_in=True, crack=p['crack'], crack_t=-0.2, glow=p['glow'], seed=3, verd=1.0)
        lowlip = (mid[0] - sa * BR, mid[1] + ca * BR)
        if lowlip[1] < mid[1]:
            lowlip = (mid[0] + sa * BR, mid[1] - ca * BR)
    else:
        lowlip = None

    if p['body']:
        # ---- the cassock: a barrel of wet cloth from hip to neck, and a skirt to the shins
        rb = Buf(FW, FH)
        belly = (hip[0] + sx * sl * 0.5 - bx * 6.5, hip[1] + sy * sl * 0.5 - by * 6.5)
        tor = capsule(rb, [(hip[0] - bx * 2, hip[1] - by * 2), belly, (neck[0] - bx * 3 - sx * 4, neck[1] - by * 3 - sy * 4)], 12.0, 10.5, TOP, lo=1, hi=3)
        if not p['no_legs']:
            hem_y = GROUND - 12
            left = min(far_foot[0], near_foot[0]) - 7
            right = max(far_foot[0], near_foot[0]) + 6
            knee = (near_foot[0] + 6, GROUND - 20 - p['feet'][0][1])
            sk = poly(rb, [(hip[0] - 5, hip[1] - 3), (hip[0] + 13, hip[1] + 1), knee, (right + 1, hem_y - 2), (right, hem_y), (left, hem_y), (left - 1, hem_y - 5), (hip[0] - 8, hip[1] + 8)], TOP, 3)
            ys, xs = np.mgrid[0:FH, 0:FW]
            shs = np.full(xs.shape, 3, np.int32)
            w = max(1.0, right - left)
            tt = (xs - left) / w
            shs[tt < 0.20] = 2
            shs[(tt > 0.42) & (tt < 0.7)] = 4
            shs[tt > 0.92] = 2
            # folds that fall from the hip
            for k in range(6):
                fx = left + 2 + k * (w / 5.6) + (h(k, 3) % 2)
                fold = (np.abs(xs - fx - (ys - hip[1]) * 0.07 * (k - 2.5)) < 0.6) & (ys > hip[1] + 2 + (h(k, 9) % 6))
                shs[fold] -= 1
            # the wet line: the bottom of the cassock has been in the water
            wl = np.vectorize(lambda c: h(c // 2, 21) % 3)(xs)
            shs[ys > hem_y - 7 + wl] -= 1
            shs[(ys > hip[1] - 4) & (ys < hip[1] + 3) & (shs > 2)] -= 1          # tucked under the belly
            put(rb, sk & ~tor, TOP, np.clip(shs, 1, 5))
            # a torn hem
            for x in range(int(left), int(right) + 1):
                d = h(x // 2, 31 + p['hem']) % 4
                for t in range(d):
                    rb.px(x, hem_y + 1 + t, TOP, 1 if t else 2)
        # creases across the barrel
        for k, off in enumerate((0.3, 0.52, 0.74)):
            c0 = (hip[0] + sx * sl * off, hip[1] + sy * sl * off)
            for j in range(-11, 2):
                q = (c0[0] - bx * j + sx * (j * j) * 0.018, c0[1] - by * j + sy * (j * j) * 0.018)
                xi, yi = int(round(q[0])), int(round(q[1]))
                gp = rb.get(xi, yi)
                if gp and gp[1] > 2 and (j + k) % 5 != 0:
                    rb.px(xi, yi, TOP, gp[1] - 1)
        rb.outline()
        # ---- near leg under the skirt: only the boot shows
        if not p['no_legs']:
            nl = Buf(FW, FH)
            capsule(nl, [(hip[0] + 4, hip[1] + 8), (near_foot[0] + 1, near_foot[1] - 8)], 6.0, 4.6, COWL, lo=1, hi=4)
            boot(nl, near_foot, 0)
            nl.outline()
            b.blit(nl)
        b.blit(rb)

        # ---- the strap that holds the bell on: over the shoulder, across the chest, back under the arm
        st = Buf(FW, FH)
        top = (neck[0] + sx * 3 + bx * 4, neck[1] + sy * 3 + by * 4)
        front = (belly[0] - bx * 10 + sx * 4, belly[1] - by * 10 + sy * 4)
        back = (hip[0] + bx * 6 + sx * 5, hip[1] + by * 6 + sy * 5)
        last = top
        for i in range(1, 21):
            t = i / 20.0
            q = ((1 - t) ** 2 * top[0] + 2 * t * (1 - t) * front[0] + t * t * back[0], (1 - t) ** 2 * top[1] + 2 * t * (1 - t) * front[1] + t * t * back[1])
            for (ddx, ddy, s) in ((0, 0, 3), (0, 1, 2), (1, 0, 3), (1, 1, 1)):
                x0, y0 = int(round(last[0])) + ddx, int(round(last[1])) + ddy
                if rb.filled(x0, y0):
                    st.line(last[0] + ddx, last[1] + ddy, q[0] + ddx, q[1] + ddy, LEATHER, s)
            last = q
        bk = lerp(top, front, 0.55)
        st.rect(bk[0] - 1, bk[1] - 1, bk[0] + 1, bk[1] + 1, STEEL, 4)
        st.px(bk[0], bk[1], INK, 1)
        b.blit(st)

    # ---- the clapper hangs from the low end of the lip, like a tail
    if lowlip is not None:
        cl = Buf(FW, FH)
        c0 = (lowlip[0] + bx * 4 - sx * 1, lowlip[1] + by * 4 - sy * 1)
        c1 = (c0[0] + p['clap'][0], c0[1] + 10 + p['clap'][1])
        cl.line(c0[0], c0[1], c1[0], c1[1], LEATHER, 2)
        cl.line(c0[0] + 1, c0[1], c1[0] + 1, c1[1], LEATHER, 3)
        capsule(cl, [c1, (c1[0] + p['clap'][0] * 0.3, c1[1] + 4.5)], 2.2, 3.4, DARK, lo=2, hi=5)
        cl.outline()
        b.blit(cl)

    if p['body']:
        # ---- the head: nothing but a cowl, pulled down
        hd = Buf(FW, FH)
        hc = (neck[0] + 12 + p['head'][0], neck[1] + 7 + p['head'][1])
        na = p['nod']
        cn, sn = math.cos(na), math.sin(na)

        def Hh(x, y):
            return (hc[0] + x * cn - y * sn, hc[1] + x * sn + y * cn)

        capsule(hd, [(neck[0] + 1, neck[1] + 5), Hh(-4, 0)], 7.5, 9.0, COWL, lo=1, hi=4)
        capsule(hd, [Hh(-3, -1), Hh(3, 1)], 9.6, 8.4, COWL, lo=1, hi=4)
        # the peak of the hood droops past where a face would be
        dr = p['cowl']
        poly(hd, [Hh(0, -9), Hh(9, -7), Hh(13, -1), Hh(14, 5 + dr), Hh(11, 9 + dr), Hh(7, 2)], COWL, 3)
        for (a0, a1, s) in ((Hh(1, -9), Hh(9, -7), 4), (Hh(9, -7), Hh(13, -1), 4), (Hh(13, -1), Hh(14, 5 + dr), 3)):
            hd.line(a0[0], a0[1], a1[0], a1[1], COWL, s)
        # the dark under it
        poly(hd, [Hh(4, 1), Hh(11, 3), Hh(11, 9 + dr), Hh(5, 10), Hh(1, 6)], INK, 1)
        poly(hd, [Hh(5, 3), Hh(10, 5), Hh(9, 8 + dr * 0.5), Hh(5, 8)], INK, 0)
        if p['eye']:
            e = Hh(8, 5)
            hd.px(e[0], e[1], PORTAL, 5 if p['eye'] > 1 else 3)
            if p['eye'] > 1:
                hd.px(e[0] - 1, e[1], PORTAL, 3)
                hd.px(e[0], e[1] + 1, PORTAL, 2)
        # a seam and a fold
        for (x0, y0, x1, y1) in ((-7, -7, -3, 6), (-11, -1, -8, 6)):
            a0, a1 = Hh(x0, y0), Hh(x1, y1)
            n = int(max(abs(a1[0] - a0[0]), abs(a1[1] - a0[1]))) + 1
            for i in range(n + 1):
                x, y = int(round(a0[0] + (a1[0] - a0[0]) * i / n)), int(round(a0[1] + (a1[1] - a0[1]) * i / n))
                gp = hd.get(x, y)
                if gp and gp[0] == COWL and gp[1] > 1:
                    hd.px(x, y, COWL, gp[1] - 1)
        hd.outline()
        b.blit(hd)

    # ---- the long arm, wound with bell-rope, and the hand-bell
    if p['arm_front'] and p['fist'] is not None and p['body']:
        arm(b, sh_, P(p['elbow']), P(p['fist']), p['hb'], p['hb_crack'], p['rope'])
    if p['extra']:
        p['extra'](b)
    return b


# --------------------------------------------------------------- things around him

def sparks(b, x, y, n, seed, r=7, ramp=EYEWHITE):
    """A clang: short bright strokes flying off a point."""
    rnd = random.Random(seed)
    for k in range(n):
        a = rnd.random() * math.tau
        r0, r1 = r * (0.45 + rnd.random() * 0.3), r * (0.9 + rnd.random() * 0.5)
        b.line(x + math.cos(a) * r0, y + math.sin(a) * r0, x + math.cos(a) * r1, y + math.sin(a) * r1, ramp, 5)
        if k % 2 == 0:
            b.px(x + math.cos(a) * (r1 + 2), y + math.sin(a) * (r1 + 2), BRASS, 5)


def floor_ring(b, cx, cy, rx, n=3, shade=5):
    """The toll leaving the floor: arcs of a flat ring, seen from above and in front."""
    for side in (-1, 1):
        for j in range(-n, n + 1):
            a = j * (0.5 / n)
            x = cx + side * math.cos(a) * rx
            y = cy + math.sin(a) * rx * 0.42
            b.px(x, y, EYEWHITE, shade)
            if abs(j) < n - 1:
                b.px(x + side, y, BRASS, 5)


def dust(b, x, y, n, seed, ramp=STONE):
    rnd = random.Random(seed)
    for k in range(n):
        xx, yy = x + rnd.randint(-6, 6), y - rnd.randint(0, 4)
        b.px(xx, yy, ramp, 5 if k % 2 else 4)
        if k % 3 == 0:
            b.px(xx + 1, yy, ramp, 4)


def lying_bell(b, crown, ang, crack=0.0, glow=0, dark=0):
    """The hand-bell out of his hand, on the floor."""
    st = Buf(b.w, b.h)
    st.line(crown[0], crown[1], crown[0] - math.cos(ang) * 6, crown[1] - math.sin(ang) * 6, WOOD, 3, width=3)
    st.outline()
    b.blit(st)
    bell(b, crown, ang, HL, HR, mouth=0.3, crack=crack, seed=7, verd=0.5, loop=False, glow=glow, dark=dark)


def cloth_heap(b, pts, r0, r1, ramp=TOP, dark=0, folds=3, seed=0):
    one = Buf(b.w, b.h)
    m = capsule(one, pts, r0, r1, ramp, lo=1, hi=4, dark=dark)
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    for k in range(folds):
        fx = pts[0][0] + (pts[-1][0] - pts[0][0]) * (k + 0.6) / (folds + 0.4)
        fold = m & (np.abs(xs - fx - (ys - pts[0][1]) * 0.3 * ((h(k, seed) % 3) - 1)) < 0.6)
        one.shade[fold] = np.maximum(1, one.shade[fold].astype(np.int32) - 1)
    one.outline()
    b.blit(one)


def asleep(lift=0, tilt=0.0, peek=0, glow=1, breath=0):
    """Before the fight: the great bell stands on the floor of the nave with
    its mouth down, and he is under it. The hand-bell waits beside it."""
    b = Buf(FW, FH)
    gx, gy = CX - 4, GROUND
    if lift > 0:
        # what shows under the lip as it comes up
        cloth_heap(b, [(gx - 14, gy - 5), (gx + 16, gy - 5)], 6.0, 6.5, TOP, dark=1)
        if peek:
            hd = Buf(FW, FH)
            capsule(hd, [(gx + 14, gy - 8 - peek), (gx + 21, gy - 6 - peek)], 7.5, 6.5, COWL, lo=1, hi=4)
            poly(hd, [(gx + 20, gy - 9 - peek), (gx + 27, gy - 7 - peek), (gx + 26, gy - 2 - peek * 0.5), (gx + 20, gy - 2 - peek * 0.5)], INK, 0)
            hd.px(gx + 24, gy - 5 - peek, PORTAL, 5)
            hd.px(gx + 23, gy - 5 - peek, PORTAL, 3)
            hd.outline()
            b.blit(hd)
    else:
        # only a hem of wet cloth, and the toe of a boot
        cl = Buf(FW, FH)
        for x in range(gx - 22, gx + 25):
            d = 1 + h(x // 2, 77) % 3
            for t in range(d):
                cl.px(x, gy - t, TOP, 2 if t else 1)
        bt = Buf(FW, FH)
        boot(bt, (gx + 22, gy), 0)
        bt.outline()
        cl.outline()
        b.blit(cl)
        b.blit(bt)
    ang = math.pi / 2 + tilt
    top = (gx - math.cos(ang) * (BL + 6) - tilt * 14, gy - 6 - lift - math.sin(ang) * BL - breath)
    bell(b, top, ang, BL + breath, BR, mouth=0.24, crack=0.8, crack_t=0.28, glow=glow, seed=3, verd=1.0)
    # the rope runs out from under it to the hand-bell
    rp = Buf(FW, FH)
    last = (gx + 24, gy - 2)
    for i in range(1, 9):
        q = (gx + 24 + i * 1.9, gy - 2 + math.sin(i * 0.9) * 1.6)
        rp.line(last[0], last[1], q[0], q[1], ROPE, 3 if i % 2 else 2)
        last = q
    rp.outline()
    b.blit(rp)
    lying_bell(b, (gx + 46, gy - 19), math.pi / 2)
    return b


def fallen(stage, roll=None):
    """The end: he is down, the great bell has rolled off him and split."""
    b = Buf(FW, FH)
    gy = GROUND
    glow = [2, 1, 0][stage]
    X = CX - 8
    # the great bell on its side behind him, mouth toward us, cracked through
    if roll is None:
        roll = [0.10, 0.03, 0.0][stage]
    bell(b, (X - 44, gy - 27 - roll * 22), 0.12 - roll, BL, BR, mouth=0.42, look_in=True, crack=1.0, crack_t=0.1, glow=glow, seed=3, verd=1.0,
         clapper=(0.2, 3, 9))
    # the piece that came out of the lip
    sh = Buf(FW, FH)
    poly(sh, [(X - 2, gy - 3), (X + 5, gy - 8), (X + 9, gy - 4), (X + 4, gy - 1)], BRASS, 3)
    sh.line(X - 2, gy - 3, X + 5, gy - 8, BRASS, 5)
    sh.line(X + 4, gy - 1, X + 9, gy - 4, BRASS, 1)
    sh.outline()
    b.blit(sh)
    # the cassock, emptied
    sink = [0, 2, 3][stage]
    cloth_heap(b, [(X + 6, gy - 10 + sink), (X + 20, gy - 13 + sink), (X + 36, gy - 9 + sink)], 9.5 - sink * 0.5, 7.5 - sink * 0.5, TOP, folds=5, seed=4)
    # the long arm thrown out in front, the rope come loose
    ar = Buf(FW, FH)
    capsule(ar, [(X + 34, gy - 8), (X + 46, gy - 5), (X + 54, gy - 5)], 4.8, 4.4, ROPE, lo=2, hi=4)
    for c in range(8):
        x = X + 34 + c * 2.7
        for j in range(-5, 6):
            gp = ar.get(int(x + j * 0.3), gy - 6 + j)
            if gp:
                ar.px(int(x + j * 0.3), gy - 6 + j, ROPE, 1)
    capsule(ar, [(X + 55, gy - 5), (X + 58, gy - 5)], 4.8, 4.4, SKIN, lo=1, hi=4)
    ar.outline()
    b.blit(ar)
    # the cowl, flat
    hd = Buf(FW, FH)
    capsule(hd, [(X + 28, gy - 14 + sink), (X + 37, gy - 11 + sink)], 8.0 - sink * 0.5, 6.5 - sink * 0.5, COWL, lo=1, hi=4)
    poly(hd, [(X + 37, gy - 15 + sink), (X + 46, gy - 9 + sink), (X + 44, gy - 4), (X + 36, gy - 5)], COWL, 2)
    poly(hd, [(X + 39, gy - 11 + sink), (X + 44, gy - 9 + sink), (X + 43, gy - 5), (X + 39, gy - 6)], INK, 0)
    if stage == 0:
        hd.px(X + 42, gy - 8 + sink, PORTAL, 4)
    hd.outline()
    b.blit(hd)
    return b


# --------------------------------------------------------------- the animations

def frame(anim, i):
    if anim == 'sleep':
        return asleep(breath=[0, 1][i], glow=[1, 2][i])
    if anim == 'wake':
        if i == 0:
            return asleep(lift=5, tilt=-0.06, peek=1, glow=2)
        if i == 1:
            return asleep(lift=13, tilt=-0.16, peek=5, glow=2)
        if i == 2:
            return osk(hip=(-6, -19), neck=(11, -42), head=(1, 2), elbow=(25, -21), fist=(41, -24), far=((17, -30), (24, -22)),
                       tilt=0.10, eye=2, glow=2, clap=(1, -2))
        return osk(hip=(-6, -24), neck=(14, -50), head=(0, 1), elbow=(24, -26), fist=(40, -24), eye=2, glow=2)
    if anim == 'idle':
        k = [0, 1, 1, 0][i]
        return osk(neck=(15, -54 + k), head=(0, [0, 0, 1, 1][i]), shell=(0, k * 0.5), clap=([0, 0, 1, 0][i], 0),
                   elbow=(24, -29 + k), eye=[1, 1, 2, 1][i])
    if anim == 'walk':
        ph = i / 6.0 * math.tau
        sn, cs = math.sin(ph), math.cos(ph)
        bob = [0, 1, 0, 0, 1, 0][i]
        return osk(dy=0, hip=(-6, -27 + bob), neck=(15 + round(sn), -54 + bob), head=(0, [0, 1, 1, 0, 1, 1][i]),
                   feet=((2 + round(6 * sn), max(0, round(2.6 * cs))), (-11 - round(6 * sn), max(0, round(-2.6 * cs)))),
                   elbow=(24 - round(2 * sn), -30 + bob), fist=(39 - round(3 * sn), -28 + bob), hb=(90 + 9 * math.sin(ph + 0.6), 0, 0),
                   clap=(round(-2 * sn), 0), tilt=0.025 * cs, shell=(0, bob * 0.5), hem=i % 2, rope=0)
    if anim == 'raise':
        # the toll is coming: the hand-bell goes up over his head
        return osk(hip=(-6, -27), neck=[(14, -55), (12, -57), (9, -58)][i], head=[(0, -1), (-1, -3), (-2, -4)][i], nod=[-0.1, -0.3, -0.5][i],
                   elbow=[(26, -40), (25, -54), (17, -62)][i], fist=[(41, -40), (36, -66), (15, -77)][i],
                   hb=[(110, 0, 0), (-25, 0, 0), (-97, 0, 0)][i], eye=2, tilt=[0.02, 0.06, 0.1][i], clap=([1, 2, 3][i], [0, -1, -1][i]),
                   glow=[1, 1, 2][i], feet=((2, 0), (-12, 0)))
    if anim == 'strike':
        # and comes down on the floor
        def ex(b, i=i):
            if i == 0:
                sparks(b, CX + 44, GROUND - 2, 7, 3, r=8)
                floor_ring(b, CX + 44, GROUND - 1, 15)
            elif i == 1:
                floor_ring(b, CX + 44, GROUND - 1, 24, n=4)
                floor_ring(b, CX + 44, GROUND - 1, 16, n=2, shade=4)
                dust(b, CX + 30, GROUND, 4, 5)
                dust(b, CX + 58, GROUND, 4, 6)
            else:
                dust(b, CX + 62, GROUND - 1, 3, 9)
        return osk(dx=[2, 1, 0][i], hip=(-6, -26), neck=[(20, -49), (19, -50), (16, -53)][i], head=[(2, 3), (1, 2), (0, 0)][i], nod=[0.3, 0.2, 0.0][i],
                   elbow=[(27, -30), (26, -31), (24, -30)][i], fist=[(41, -22), (41, -26), (40, -25)][i], hb=[(90, 0, 0), (86, 0, 0), (90, 0, 0)][i],
                   eye=2, tilt=[-0.08, -0.04, 0.0][i], clap=([-3, -1, 0][i], 0), feet=((5, 0), (-12, 0)) if i < 2 else ((3, 0), (-11, 0)), glow=[2, 1, 1][i], extra=ex)
    if anim == 'wind':
        # the sweep is coming: he drags the hand-bell round behind him on its rope
        return osk(neck=[(14, -54), (12, -55), (11, -55)][i], head=[(0, 0), (1, -1), (2, -1)][i], nod=[0.0, -0.1, -0.15][i],
                   elbow=[(20, -24), (10, -24), (2, -26)][i], fist=[(26, -17), (6, -14), (-10, -16)][i],
                   hb=[(120, 0, -1), (155, 0, -1), (176, 0, 0)][i], rope=[0, 3, 5][i], eye=2, tilt=[0.0, -0.03, -0.06][i],
                   feet=((4, 0), (-12, 0)), clap=([0, 1, 2][i], 0), hem=i % 2)
    if anim == 'swing':
        # the bell is out on the end of the rope (the game draws it): the arm follows it round
        def ex(b, i=i):
            if i in (1, 2):
                dust(b, CX - 8 + i * 10, GROUND, 4, 20 + i)
        return osk(dx=[0, 2, 3, 1][i], neck=[(13, -56), (18, -53), (20, -50), (17, -52)][i], head=[(0, -1), (1, 0), (2, 2), (1, 1)][i], nod=[-0.1, 0.1, 0.25, 0.1][i],
                   elbow=[(4, -46), (24, -52), (30, -38), (26, -28)][i], fist=[(-8, -58), (40, -56), (47, -34), (40, -18)][i], hb=None,
                   eye=2, tilt=[0.08, -0.04, -0.1, -0.05][i], clap=([3, -2, -4, -1][i], [-1, 0, 0, 0][i]),
                   feet=[((3, 0), (-12, 0)), ((6, 1), (-12, 0)), ((8, 0), (-13, 0)), ((6, 0), (-12, 0))][i], extra=ex)
    if anim == 'call':
        # the peal: he beats the hand-bell on the great bell, and the dark answers
        hit = i in (1, 3)

        def ex(b, i=i):
            if i in (1, 3):
                sparks(b, CX - 12, GROUND - 76, 6, 30 + i, r=7)
        return osk(neck=[(12, -56), (13, -55), (12, -56), (13, -55)][i], head=[(-1, -3), (0, -2), (-1, -3), (0, -2)][i], nod=-0.35,
                   elbow=[(18, -58), (16, -56), (17, -58), (16, -56)][i], fist=[(10, -74), (2, -69), (8, -73), (2, -69)][i],
                   hb=[(238, 0, 0), (200, 0, 0), (228, 0, 0), (200, 0, 0)][i], eye=2, glow=2 if hit else 1,
                   tilt=[0.03, -0.03, 0.02, -0.03][i], shell=(0, 1 if hit else 0), clap=([2, -2, 1, -2][i], 0), extra=ex)
    if anim == 'spent':
        # the hour is rung and there is nothing left in him: the opening
        k = [0, 1, 2][i]

        def ex(b, i=i):
            # breath, hanging in the cold
            for q, (x, y) in enumerate(((46, -42), (50, -45), (53, -41))[:1 + i]):
                b.px(CX + x, GROUND + y - i, EYEWHITE, 5 if q < 2 else 4)
                b.px(CX + x + 1, GROUND + y - i, STONE, 5)
        return osk(hip=(-6, -25), neck=(18, -48 + k), head=(1, 5 + (k > 0)), nod=0.42, eye=0, cowl=1,
                   elbow=(27, -20 + (k > 1)), fist=(38, -8), hb=(6, 0, -4), rope=0, far=((21, -34), (27, -22 + k)),
                   tilt=-0.10 - 0.01 * k, shell=(0, k * 0.6), clap=(-1, 0), glow=0, feet=((4, 0), (-12, 0)), extra=ex)
    if anim == 'crouch':
        # the charge is coming: head down behind the hand-bell, one boot scraping
        def ex(b, i=i):
            dust(b, CX - 16 - i * 4, GROUND, 4, 40 + i)
        return osk(hip=(-8, -24), neck=(19, -47 + i), head=(2, 3), nod=0.25, eye=2, glow=2,
                   elbow=(26, -30), fist=(40, -31 + i), hb=(8, 0, 0), tilt=-0.14, clap=([2, 4][i], -1),
                   feet=[((4, 0), (-8, 2)), ((4, 0), (-15, 0))][i], far=((22, -36), (30, -30)), extra=ex)
    if anim == 'charge':
        legs = [((9, 0), (-17, 3)), ((2, 3), (-9, 0)), ((-6, 2), (2, 0)), ((3, 0), (-12, 4))][i]

        def ex(b, i=i):
            dust(b, CX - 22 - (i % 2) * 5, GROUND, 5, 50 + i)
            dust(b, CX - 34, GROUND - 3, 3, 60 + i)
        return osk(dy=[0, -2, -1, 0][i], hip=(-8, -25), neck=(21, -46), head=(2, 3), nod=0.3, eye=2, glow=2,
                   elbow=(27, -31), fist=(42, -33 + [0, 1, 0, -1][i]), hb=(4, 0, 0), tilt=-0.16 + [0, 0.03, 0, -0.03][i],
                   clap=([4, 5, 3, 5][i], -2), feet=legs, far=((23, -36), (31, -31)), hem=i % 2, extra=ex)
    if anim == 'hit':
        return osk(dx=-2, neck=(12, -55), head=(-2, -2), nod=-0.25, eye=0, elbow=(23, -32), fist=(38, -29), hb=(78, 0, 0),
                   tilt=0.07, clap=(3, -1), glow=2, feet=((1, 0), (-12, 0)))
    if anim == 'stunned':
        # deafened: the hand-bell is on the floor and his free hand is at his head
        k = [0, 1][i]

        def under(b, i=i):
            lying_bell(b, (CX + 46, GROUND - 11), math.radians(12))
        return osk(neck=(14 + 2 * k, -52 + k), head=(0 + k, 2), nod=[-0.3, 0.3][i], eye=0, cowl=k,
                   elbow=(22, -24), fist=(30, -9), hb=None, rope=3, far=((30, -40), (33, -50 + k)),
                   tilt=[0.07, -0.05][i], clap=([3, -3][i], 0), glow=0, feet=((4, 0), (-13, 0)), under=under,
                   extra=lambda b, i=i: [b.px(CX + x, GROUND + y, BRASS, 5) for (x, y) in ((34 + i * 5, -66 - i), (18 - i * 6, -70 + i), (40 + i * 2, -58))])
    if anim == 'death':
        if i == 0:
            return osk(dx=-2, neck=(11, -55), head=(-3, -3), nod=-0.5, eye=2, elbow=(24, -44), fist=(38, -52), hb=(60, 0, 0),
                       tilt=0.12, clap=(4, -2), glow=2, crack=1.0, feet=((1, 0), (-12, 0)),
                       extra=lambda b: sparks(b, CX - 14, GROUND - 58, 8, 71, r=9, ramp=PORTAL))
        if i == 1:
            return osk(hip=(-6, -20), neck=(17, -42), head=(1, 4), nod=0.4, eye=1, elbow=(26, -22), fist=(38, -12), hb=None,
                       tilt=0.22, shell=(-3, 0), clap=(-2, 0), glow=2, crack=1.0, feet=((5, 0), (-13, 0)),
                       under=lambda b: lying_bell(b, (CX + 50, GROUND - 11), math.radians(20)),
                       extra=lambda b: sparks(b, CX - 20, GROUND - 46, 6, 72, r=8, ramp=PORTAL))
        b = fallen(max(0, i - 3), roll=0.55 if i == 2 else None)
        lying_bell(b, (CX + 55, GROUND - 16), math.radians(72), crack=0.5)
        if i in (2, 3):
            dust(b, CX - 44 + i * 2, GROUND, 7, 74 + i)
            dust(b, CX + 16, GROUND, 5, 75 + i)
        if i == 2:
            sparks(b, CX - 22, GROUND - 30, 7, 77, r=9, ramp=PORTAL)
        return b
    return osk()


ANIMS = [('sleep', 2, 1.2, True), ('wake', 4, 5, False), ('idle', 4, 4, True), ('walk', 6, 7, True), ('raise', 3, 7, False),
         ('strike', 3, 10, False), ('wind', 3, 6, False), ('swing', 4, 12, False), ('call', 4, 6, True), ('spent', 3, 3, True),
         ('crouch', 2, 5, True), ('charge', 4, 12, True), ('hit', 1, 6, False), ('stunned', 2, 3, True), ('death', 6, 5, False)]


def osk_frame(anim, i):
    return ghost(frame(anim, i).image(PAL), -2, -1, 0.22)


# --------------------------------------------------------------- the bells that fall

FBW, FBH = 44, 46
FB_ORIGIN = (22, 40)


def fallen_bell(stage):
    """A bell from the dark, standing where it landed. 0 whole, 1 and 2
    cracking, 3 split and silent."""
    b = Buf(FBW, FBH)
    if stage < 3:
        bell(b, (22, 9), math.pi / 2, 26.0, 15.5, mouth=0.24, crack=[0.0, 0.5, 0.85][stage], crack_t=0.12, glow=1, seed=11 + stage * 0, verd=0.8)
        # chips of the floor it broke
        for (x, y, s_) in ((5, 39, 4), (37, 40, 3), (9, 42, 3), (33, 43, 4)):
            b.px(x, y, STONE, s_)
            b.px(x + 1, y, STONE, s_ - 1)
    else:
        bell(b, (20, 10), math.pi / 2 + 0.16, 26.0, 15.5, mouth=0.24, crack=1.0, crack_t=0.12, glow=0, seed=11, verd=0.8, dark=1)
        # the piece that came away, and the gap it left
        for (x0, y0, x1, y1) in ((23, 28, 26, 39), (24, 22, 25, 27), (22, 34, 27, 40)):
            for y in range(y0, y1 + 1):
                for x in range(x0, x1 + 1):
                    if b.filled(x, y):
                        b.px(x, y, INK, 1 if (x + y) % 3 else 0)
        sh = Buf(FBW, FBH)
        poly(sh, [(31, 41), (38, 36), (41, 40), (36, 44)], BRASS, 2)
        sh.line(31, 41, 38, 36, BRASS, 4)
        sh.outline()
        b.blit(sh)
    return b


HBW = 44


def flying_bell(k, n=16):
    """The hand-bell out on the end of its rope, mouth leading. Frame k
    points along the angle k/n of a turn (0 = to the right, turning clockwise
    on the screen)."""
    b = Buf(HBW, HBW)
    a = k / float(n) * math.tau
    c = (HBW / 2 - math.cos(a) * 8, HBW / 2 - math.sin(a) * 8)
    lying_bell(b, c, a)
    return b


# --------------------------------------------------------------- the nave

def flag(v):
    """A flagstone of the nave floor, 16 x 16. Calm on purpose: the marks
    the fight draws on it have to read."""
    b = Buf(16, 16)
    b.rect(0, 0, 15, 15, STONE, 3)
    rnd = random.Random(700 + v)
    # one stone, or two, with a dark joint and a worn light edge
    if v in (0, 1, 4):
        b.hline(0, 15, 15, STONE, 2)
        b.vline(15, 0, 15, STONE, 2)
        b.hline(0, 14, 0, STONE, 4)
    elif v == 2:
        b.hline(0, 15, 15, STONE, 2)
        b.hline(0, 15, 7, STONE, 2)
        b.vline(15, 0, 7, STONE, 2)
        b.vline(6, 8, 15, STONE, 2)
        b.hline(0, 14, 0, STONE, 4)
        b.hline(0, 5, 8, STONE, 4)
    elif v == 3:
        b.hline(0, 15, 15, STONE, 2)
        b.vline(15, 0, 15, STONE, 2)
        b.vline(8, 0, 15, STONE, 2)
        b.hline(0, 7, 0, STONE, 4)
    else:
        b.hline(0, 15, 15, STONE, 2)
        b.vline(15, 0, 15, STONE, 2)
    for _ in range(3 + v % 2):
        x, y = rnd.randint(1, 13), rnd.randint(2, 13)
        b.px(x, y, STONE, 2)
        if rnd.random() < 0.5:
            b.px(x + 1, y, STONE, 2)
    if v == 1:
        # a crack
        x, y = 3, 3
        for t in range(9):
            b.px(x, y, STONE, 1)
            x += 1
            y += (h(t, 5) % 3) - 0
            if y > 13:
                break
    if v == 4:
        # damp
        for (x, y) in ((4, 9), (5, 9), (5, 10), (6, 10), (9, 5), (10, 5), (10, 4)):
            b.px(x, y, STONE, 2)
        b.px(11, 11, VERD, 2)
        b.px(12, 11, VERD, 2)
    if v == 5:
        b.hline(0, 14, 0, STONE, 4)
        b.px(7, 7, STONE, 4)
        b.px(8, 7, STONE, 4)
    return b


def footing(v):
    """The stump of the chapel wall, flush with the floor: the edge of the nave."""
    b = Buf(16, 16)
    b.rect(0, 0, 15, 15, STONE, 2)
    rnd = random.Random(800 + v)
    for (x0, y0, x1, y1) in ((0, 0, 7, 7), (8, 0, 15, 5), (0, 8, 5, 15), (6, 8, 15, 15), (8, 6, 15, 7)):
        b.rect(x0, y0, x1, y1, STONE, 2)
        b.hline(x0, x1, y1, STONE, 1)
        b.vline(x1, y0, y1, STONE, 1)
        if rnd.random() < 0.6:
            b.hline(x0, x1 - 1, y0, STONE, 3)
    for _ in range(4):
        b.px(rnd.randint(1, 14), rnd.randint(1, 14), VERD if rnd.random() < 0.4 else STONE, 2 if rnd.random() < 0.5 else 1)
    return b


ROMAN = {1: 'I', 2: 'II', 3: 'III', 4: 'IV', 5: 'V', 6: 'VI', 7: 'VII', 8: 'VIII', 9: 'IX', 10: 'X', 11: 'XI', 12: 'XII'}
GLYPH = {'I': ["#", "#", "#", "#", "#"],
         'V': ["#.#", "#.#", "#.#", "#.#", ".#."],
         'X': ["#.#", "#.#", ".#.", "#.#", "#.#"]}
DIAL = 160
DIAL_R = 70


def numeral(b, cx, cy, n, ramp, shade):
    txt = ROMAN[n]
    w = sum(len(GLYPH[c][0]) + 1 for c in txt) - 1
    x = int(round(cx - w / 2.0))
    for c in txt:
        g = GLYPH[c]
        for j, row in enumerate(g):
            for i_, ch in enumerate(row):
                if ch == '#':
                    b.px(x + i_, int(round(cy)) - 2 + j, ramp, shade)
        x += len(g[0]) + 1


def dial():
    """The hours, inlaid in the floor of the nave in bronze: where he stands
    to ring them. Flat, and worn nearly away."""
    b = Buf(DIAL, DIAL)
    c = DIAL / 2.0
    ys, xs = np.mgrid[0:DIAL, 0:DIAL]
    d = np.hypot(xs - c + 0.5, ys - c + 0.5)
    ang = np.arctan2(ys - c + 0.5, xs - c + 0.5)
    # the outer band and the inner ring: darker stone, set flush
    put(b, (d <= DIAL_R + 1) & (d > DIAL_R - 1.2), STONE, 1)
    put(b, (d <= DIAL_R - 1.2) & (d > DIAL_R - 15), STONE, 2)
    put(b, (d <= DIAL_R - 15) & (d > DIAL_R - 16.4), STONE, 1)
    put(b, (d <= 13) & (d > 11.6), STONE, 1)
    put(b, d <= 11.6, STONE, 2)
    # wear: the band is scuffed through here and there
    scuff = ((np.sin(xs * 0.9 + ys * 0.37) + np.sin(ys * 0.71 - xs * 0.23)) > 1.45) & (d <= DIAL_R - 1.2) & (d > DIAL_R - 15)
    put(b, scuff, STONE, 3)
    # the rays between the hours, cut into the flags
    for k in range(12):
        a = -math.pi / 2 + (k + 0.5) * math.tau / 12
        for r in range(15, DIAL_R - 16):
            if (r // 3) % 2 == 0:
                b.px(c + math.cos(a) * r, c + math.sin(a) * r, STONE, 2)
    # bronze: a stud and a numeral for every hour, a boss in the middle
    for k in range(1, 13):
        a = -math.pi / 2 + k * math.tau / 12
        numeral(b, c + math.cos(a) * (DIAL_R - 8), c + math.sin(a) * (DIAL_R - 8), k, BRASS, 3 if k % 3 else 4)
        tx, ty = c + math.cos(a) * (DIAL_R - 17.5), c + math.sin(a) * (DIAL_R - 17.5)
        b.rect(tx - 1, ty - 1, tx, ty, BRASS, 2)
        b.px(tx - 1, ty - 1, BRASS, 4)
    for k in range(8):
        a = k * math.tau / 8
        for r in range(2, 10 if k % 2 == 0 else 7):
            b.px(c + math.cos(a) * r, c + math.sin(a) * r, BRASS, 2 if r > 3 else 3)
    b.rect(c - 1, c - 1, c, c, BRASS, 4)
    # verdigris has crept along the inlay
    for (k, r) in ((2, DIAL_R - 3), (5, DIAL_R - 12), (7, DIAL_R - 4), (10, DIAL_R - 11), (11, DIAL_R - 5)):
        a = -math.pi / 2 + (k + 0.3) * math.tau / 12
        x, y = c + math.cos(a) * r, c + math.sin(a) * r
        b.px(x, y, VERD, 2)
        b.px(x + 1, y, VERD, 3)
        b.px(x, y + 1, VERD, 2)
    return b


def pew(broken=0, seed=0):
    """A pew, seen from behind (the altar is at the top of the field)."""
    W, H = 48, 30
    b = Buf(W, H)
    g = H - 4
    one = Buf(W, H)
    x0, x1 = 4, W - 5
    if broken == 2:
        x1 = 26
    # the back
    top = g - 15
    one.rect(x0, top, x1, g - 2, WOOD, 3)
    one.hline(x0, x1, top, WOOD, 5)
    one.hline(x0, x1, top + 1, WOOD, 4)
    one.hline(x0, x1, top + 4, WOOD, 2)
    one.hline(x0, x1, g - 2, WOOD, 1)
    one.hline(x0, x1, g - 3, WOOD, 2)
    for x in range(x0 + 5, x1, 7):
        one.vline(x, top + 5, g - 4, WOOD, 2)
    for k in range(10):
        x, y = x0 + 2 + h(k, 90 + seed) % max(1, (x1 - x0 - 3)), top + 6 + h(k, 91 + seed) % 7
        one.px(x, y, WOOD, 2 if k % 2 else 4)
    # damp along the bottom
    for x in range(x0, x1 + 1):
        if h(x // 2, 95 + seed) % 3 == 0:
            one.px(x, g - 4, WOOD, 2)
            one.px(x, g - 5, VERD if h(x, 96) % 4 == 0 else WOOD, 2)
    if broken:
        # splintered where it was struck
        for x in range(x1 - 8, x1 + 1):
            d = (x - (x1 - 8))
            for y in range(top, top + 2 + d + (h(x, 97 + seed) % 3)):
                one.erase(x, y)
        for (x, y) in ((x1 - 5, top + 5), (x1 - 2, top + 9), (x1 - 7, top + 3)):
            one.px(x, y, WOOD, 5)
    # the ends: carved, a little taller than the back
    for ex in ((x0 - 2,) if broken == 2 else (x0 - 2, x1 - 1)):
        one.rect(ex, top - 3, ex + 3, g - 1, WOOD, 3)
        one.rect(ex + 1, top - 5, ex + 2, top - 4, WOOD, 4)
        one.vline(ex, top - 3, g - 1, WOOD, 4)
        one.vline(ex + 3, top - 3, g - 1, WOOD, 2)
        one.px(ex + 1, top - 5, WOOD, 5)
        one.hline(ex, ex + 3, g - 1, WOOD, 1)
    one.outline()
    b.blit(one)
    if broken == 2:
        # the other half, on the floor
        fl = Buf(W, H)
        poly(fl, [(28, g - 4), (44, g - 6), (45, g - 2), (29, g)], WOOD, 2)
        fl.line(28, g - 4, 44, g - 6, WOOD, 4)
        fl.line(31, g - 9, 38, g - 4, WOOD, 3)
        fl.outline()
        b.blit(fl)
    return b


def pew_bits(seed=0):
    """What is left where a pew was."""
    b = Buf(48, 22)
    rnd = random.Random(900 + seed)
    one = Buf(48, 22)
    for k in range(6):
        x, y = rnd.randint(4, 36), rnd.randint(4, 16)
        L = rnd.randint(5, 11)
        dy = rnd.choice((-2, -1, 0, 1, 2))
        pl = Buf(48, 22)
        pl.line(x, y, x + L, y + dy, WOOD, 3, width=1)
        pl.line(x, y + 1, x + L, y + dy + 1, WOOD, 2, width=1)
        pl.px(x, y, WOOD, 5)
        pl.outline()
        one.blit(pl)
    b.blit(one)
    for k in range(7):
        b.px(rnd.randint(2, 45), rnd.randint(2, 19), WOOD, 4 if k % 2 else 2)
    return b


def column(kind=0):
    """A pier of the nave arcade, broken off. kind 0 stands shoulder high,
    1 is a stump."""
    W, H = 30, 52
    b = Buf(W, H)
    g = H - 5
    one = Buf(W, H)
    hgt = [36, 15][kind]
    top = g - hgt
    ys, xs = np.mgrid[0:H, 0:W]
    cx = W / 2.0 - 0.5
    # the plinth
    pl = (np.abs(xs - cx) <= 12) & (ys >= g - 5) & (ys <= g)
    pl |= ((xs - cx) / 12.5) ** 2 + ((ys - g) / 3.5) ** 2 <= 1
    t = (xs - cx) / 12.0
    put(one, pl, STONE, np.where(t < -0.45, 4, np.where(t > 0.5, 2, 3)))
    put(one, pl & (ys == g - 5), STONE, 5)
    # the drums
    sh = (np.abs(xs - cx) <= 9) & (ys >= top) & (ys < g - 5)
    t = (xs - cx) / 9.0
    shd = np.where(t < -0.7, 3, np.where(t < -0.2, 4, np.where(t < 0.35, 3, np.where(t < 0.75, 2, 1))))
    put(one, sh, STONE, shd)
    for y in range(g - 6 - 9, top, -10):
        put(one, sh & (ys == y), STONE, np.clip(shd - 1, 1, 5))
        put(one, sh & (ys == y + 1), STONE, np.clip(shd + 1, 1, 5))
    # the break: a ragged slope across the top
    for x in range(W):
        cut = top + int(round((x - cx) * (0.45 if kind == 0 else -0.3))) + (h(x // 2, 60 + kind) % 3)
        for y in range(0, cut):
            one.erase(x, y)
    cap = sh & (ys <= top + 9)
    for x in range(W):
        col = [y for y in range(H) if one.filled(x, y)]
        if col and abs(x - cx) <= 9:
            y0 = col[0]
            one.px(x, y0, STONE, 5)
            one.px(x, y0 + 1, STONE, 4 if x < cx else 3)
    # moss in the joints, a stain
    for (x, y) in ((8, g - 16), (9, g - 16), (19, g - 26), (20, g - 26), (12, g - 6), (13, g - 6), (14, g - 6), (21, g - 6)):
        if one.filled(x, y):
            one.px(x, y, VERD, 2)
    one.outline()
    b.blit(one)
    return b


def drum():
    """A fallen drum of the same pier, lying where it rolled."""
    b = Buf(34, 24)
    one = Buf(34, 24)
    ys, xs = np.mgrid[0:24, 0:34]
    body = (xs >= 6) & (xs <= 25) & (np.abs(ys - 12) <= 8)
    t = (ys - 12) / 8.0
    put(one, body, STONE, np.where(t < -0.6, 5, np.where(t < -0.1, 4, np.where(t < 0.45, 3, 2))))
    end = ((xs - 25) / 4.5) ** 2 + ((ys - 12) / 8.5) ** 2 <= 1
    put(one, end, STONE, 3)
    put(one, end & (((xs - 25) / 2.6) ** 2 + ((ys - 12) / 6.0) ** 2 <= 1), STONE, 2)
    back = ((xs - 6) / 4.5) ** 2 + ((ys - 12) / 8.5) ** 2 <= 1
    put(one, back & (xs < 6), STONE, 3)
    for (x, y) in ((10, 6), (11, 6), (15, 18), (16, 18), (20, 9)):
        one.px(x, y, VERD if x % 2 else STONE, 2)
    one.outline()
    b.blit(one)
    return b


def altar():
    """The altar at the head of the nave, its cloth gone green."""
    W, H = 64, 40
    b = Buf(W, H)
    g = H - 4
    one = Buf(W, H)
    one.rect(6, g - 18, W - 7, g, STONE, 3)
    one.rect(4, g - 22, W - 5, g - 18, STONE, 4)
    one.hline(4, W - 5, g - 22, STONE, 5)
    one.hline(4, W - 5, g - 18, STONE, 2)
    one.hline(6, W - 7, g, STONE, 1)
    one.hline(6, W - 7, g - 1, STONE, 2)
    for x in (18, 31, 44):
        one.vline(x, g - 17, g - 2, STONE, 2)
    # a recessed panel with a bell cut in it
    one.rect(26, g - 15, 37, g - 4, STONE, 2)
    for (x, y) in ((31, g - 13), (32, g - 13), (30, g - 12), (33, g - 12), (30, g - 11), (33, g - 11), (29, g - 10), (34, g - 10), (29, g - 9), (34, g - 9),
                   (28, g - 8), (35, g - 8), (28, g - 7), (29, g - 7), (30, g - 7), (31, g - 7), (32, g - 7), (33, g - 7), (34, g - 7), (35, g - 7), (31, g - 5), (32, g - 5)):
        one.px(x, y, BRASS, 2)
    # the cloth: hangs over the left end, rotted to a rag
    for x in range(4, 24):
        d = 6 + (h(x // 2, 41) % 6) + (3 if x < 12 else 0)
        for t in range(d):
            one.px(x, g - 22 + t, VERD, 3 if t < 2 else (2 if (x + t) % 4 else 3))
        one.px(x, g - 22, VERD, 4)
    one.outline()
    b.blit(one)
    return b


def candles(lit, fr=0):
    """A pricket stand with three candles: the only light when midnight comes."""
    W, H = 20, 40
    b = Buf(W, H)
    g = H - 4
    one = Buf(W, H)
    one.vline(9, g - 24, g - 2, DARK, 3)
    one.vline(10, g - 24, g - 2, DARK, 2)
    one.rect(6, g - 1, 13, g, DARK, 2)
    one.hline(7, 12, g - 2, DARK, 3)
    one.rect(8, g - 14, 11, g - 13, DARK, 4)
    one.hline(3, 16, g - 24, DARK, 3)
    one.hline(3, 16, g - 23, DARK, 2)
    for k, (x, hgt) in enumerate(((4, 5), (9, 8), (15, 4))):
        one.rect(x, g - 24 - hgt, x + 1, g - 25, BONE, 4)
        one.vline(x + 1, g - 24 - hgt, g - 25, BONE, 3)
        one.px(x, g - 22, BONE, 3)
    one.outline()
    b.blit(one)
    if lit:
        for k, (x, hgt) in enumerate(((4, 5), (9, 8), (15, 4))):
            y = g - 25 - hgt
            lean = [0, 1, 0, -1][(fr + k) % 4]
            b.px(x, y - 1, EMBER, 5)
            b.px(x + lean * 0 , y - 2, EMBER, 5)
            b.px(x + (1 if lean > 0 else 0), y - 1, EMBER, 4)
            b.px(x + lean, y - 3, EMBER, 3 if (fr + k) % 2 else 4)
            b.px(x, y, EYEWHITE, 5)
    return b


def crack(seed, glass=True):
    """A split in the flags, with rootglass coming up through it."""
    W, H = 46, 26
    b = Buf(W, H)
    rnd = random.Random(1000 + seed)
    x, y = 3.0, H / 2.0 + rnd.randint(-3, 3)
    pts = [(x, y)]
    while x < W - 5:
        x += rnd.randint(3, 6)
        y = max(4, min(H - 5, y + rnd.randint(-4, 4)))
        pts.append((x, y))
    for (p0, p1) in zip(pts[:-1], pts[1:]):
        b.line(p0[0], p0[1], p1[0], p1[1], INK, 1)
        b.line(p0[0], p0[1] + 1, p1[0], p1[1] + 1, STONE, 1)
    for k in range(3):
        p0 = pts[1 + k * 2 % (len(pts) - 1)]
        b.line(p0[0], p0[1], p0[0] + rnd.randint(-5, 5), p0[1] + rnd.choice((-6, 6)), STONE, 1)
    if glass:
        for k in (2, 4):
            if k < len(pts):
                gx, gy = int(pts[k][0]), int(pts[k][1])
                sh = Buf(W, H)
                poly(sh, [(gx - 2, gy + 1), (gx, gy - 5), (gx + 2, gy + 1)], PORTAL, 4)
                sh.line(gx - 2, gy + 1, gx, gy - 5, PORTAL, 5)
                sh.px(gx + 1, gy, PORTAL, 2)
                sh.outline()
                b.blit(sh)
    return b


def rubble(seed):
    W, H = 30, 18
    b = Buf(W, H)
    rnd = random.Random(1100 + seed)
    for k in range(6):
        x, y = rnd.randint(3, W - 9), rnd.randint(3, H - 7)
        w, hh = rnd.randint(3, 6), rnd.randint(2, 4)
        one = Buf(W, H)
        one.rect(x, y, x + w, y + hh, STONE, 3)
        one.hline(x, x + w, y, STONE, 5 if k % 2 else 4)
        one.hline(x, x + w, y + hh, STONE, 2)
        one.erase(x + w, y)
        one.outline()
        b.blit(one)
    for k in range(5):
        b.px(rnd.randint(1, W - 2), rnd.randint(1, H - 2), STONE, 4)
    return b


def pool(w, hh, seed):
    """Standing water on the flags: a dark sheet you can see the floor through,
    with a pale edge and a few lines of light on it. An RGBA picture, because
    it is glass, not paint."""
    img = Image.new('RGBA', (w, hh), (0, 0, 0, 0))
    px = img.load()
    cx, cy = w / 2.0, hh / 2.0
    rnd = random.Random(1200 + seed)
    ph = [rnd.random() * 6.28 for _ in range(4)]

    def rad(a):
        return 1.0 + 0.10 * math.sin(a * 2 + ph[0]) + 0.07 * math.sin(a * 3 + ph[1]) + 0.05 * math.sin(a * 5 + ph[2])

    body = (38, 58, 74)
    for y in range(hh):
        for x in range(w):
            dx, dy = (x - cx + 0.5) / (cx - 2), (y - cy + 0.5) / (cy - 2)
            d = math.hypot(dx, dy) / rad(math.atan2(dy, dx))
            if d <= 1.0:
                a = 118
                c = body
                if d > 0.90:
                    c, a = (150, 180, 186), 120            # the pale edge where it thins
                elif d > 0.80:
                    a = 84
                elif dy > 0.25 and d > 0.55:
                    c, a = (28, 44, 60), 128               # deeper toward us
                px[x, y] = (c[0], c[1], c[2], a)
    # light lying on it
    for k in range(max(3, w // 14)):
        x0 = rnd.randint(int(w * 0.2), int(w * 0.75))
        y0 = rnd.randint(int(hh * 0.25), int(hh * 0.75))
        L = rnd.randint(4, 9)
        for x in range(x0, x0 + L):
            if 0 <= x < w and px[x, y0][3] > 100:
                px[x, y0] = (196, 222, 224, 150)
    return img


def ripple(i, n=5):
    """A toll crossing standing water: a ring that widens and thins. Frame i
    of n; an RGBA picture like the pools it lies on."""
    W, H = 60, 30
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    px = img.load()
    t = (i + 1) / float(n)
    rx, ry = 5 + 22 * t, 2.5 + 10 * t
    alpha = int(210 * (1 - 0.72 * t))
    for k in range(180):
        a = k / 180.0 * math.tau
        # broken where the far side of the ring falls away, so it reads as water and not as a hoop
        if (k + i * 7) % 30 < (4 + i * 2) or (math.sin(a) < -0.55 and k % 3 == 0):
            continue
        x, y = int(round(W / 2 + math.cos(a) * rx - 0.5)), int(round(H / 2 + math.sin(a) * ry - 0.5))
        if 0 <= x < W and 0 <= y < H:
            near = math.sin(a) > 0.2
            px[x, y] = (214, 232, 232, alpha) if near else (150, 180, 186, int(alpha * 0.8))
    if i < 2:
        # a second, smaller ring inside while it is young
        for k in range(90):
            a = k / 90.0 * math.tau
            if k % 9 < 3:
                continue
            x, y = int(round(W / 2 + math.cos(a) * rx * 0.45 - 0.5)), int(round(H / 2 + math.sin(a) * ry * 0.45 - 0.5))
            px[x, y] = (196, 222, 224, int(alpha * 0.7))
    return img


def remains():
    """What the last toll left: the great bell on its side, split, and an
    empty cassock."""
    return frame('death', 5)


def cropped(buf_or_img, origin, pad=1):
    """Trim a frame to what is drawn in it; returns the image and the moved origin."""
    img = buf_or_img.image(PAL) if isinstance(buf_or_img, Buf) else buf_or_img
    box = img.getbbox()
    x0, y0, x1, y1 = max(0, box[0] - pad), max(0, box[1] - pad), min(img.width, box[2] + pad), min(img.height, box[3] + pad)
    return img.crop((x0, y0, x1, y1)), (origin[0] - x0, origin[1] - y0)


def build(pack):
    pack.ground = 'threshold'
    pack.boss('bellringer', osk_frame, ANIMS, FW, FH, (CX, GROUND), cols=16)
    pack.prop('bellringer_bell', [fallen_bell(i) for i in range(4)], FB_ORIGIN, pal=PAL)
    pack.prop('bellringer_handbell', [flying_bell(k) for k in range(8)], (HBW // 2, HBW // 2), pal=PAL)
    pack.prop('bellringer_handbell_b', [flying_bell(k) for k in range(8, 16)], (HBW // 2, HBW // 2), pal=PAL)
    pack.prop('bellringer_dial', dial(), (DIAL // 2, DIAL // 2), pal=PAL)
    pack.prop('bellringer_pew', [pew(0, 1), pew(1, 2), pew(2, 3)], (24, 26), pal=PAL)
    pack.prop('bellringer_pew_bits', [pew_bits(0), pew_bits(1)], (24, 11), pal=PAL)
    pack.prop('bellringer_column', [column(0), column(1)], (15, 47), pal=PAL)
    pack.prop('bellringer_drum', drum(), (16, 20), pal=PAL)
    pack.prop('bellringer_altar', altar(), (32, 36), pal=PAL)
    pack.prop('bellringer_candles', [candles(True, f) for f in range(4)], (10, 36), pal=PAL)
    pack.prop('bellringer_candles_out', candles(False), (10, 36), pal=PAL)
    pack.prop('bellringer_crack_a', crack(1), (23, 13), pal=PAL)
    pack.prop('bellringer_crack_b', crack(2, False), (23, 13), pal=PAL)
    pack.prop('bellringer_rubble_a', rubble(1), (15, 9), pal=PAL)
    pack.prop('bellringer_rubble_b', rubble(2), (15, 9), pal=PAL)
    pack.prop('bellringer_pool_a', pool(112, 58, 1), (56, 29))
    pack.prop('bellringer_pool_b', pool(76, 40, 2), (38, 20))
    pack.prop('bellringer_pool_c', pool(48, 26, 3), (24, 13))
    pack.prop('bellringer_ripple', [ripple(i) for i in range(5)], (30, 15))
    rem, ro = cropped(remains(), (CX, GROUND))
    pack.prop('bellringer_remains', rem, ro)
    for v in range(6):
        pack.tile('bellringer_flag_%d' % v, flag(v), pal=PAL)
    for v in range(3):
        pack.tile('bellringer_foot_%d' % v, footing(v), pal=PAL)
