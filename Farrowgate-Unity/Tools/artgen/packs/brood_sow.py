"""Brood Sow Marrow, Mother of the Wallow (floor 3).

An enormous pale sow, wide and low, caked in mud to the belly line. A ridge
of rootglass shards has split her back open, and two rows of teats glow
teal. She is drawn from one side view (the game mirrors it) by a small rig:
a fat body between two contours, a head on a neck angle, four short legs.
Every animation frame is a set of pose numbers fed to `sow()`.

Also here: the litter (`sow_piglet`, an ordinary enemy), the wallows, the
broken sty, the mound she travels under, mud clods and splashes, and what
is left of her afterwards."""
import math, random
import numpy as np
from PIL import Image, ImageDraw
from core import *
from enemies import ghost

FW, FH = 144, 100
GROUND = 92
CX = 55
A = 45.0                 # half length of the body
HT, HB = 23.0, 24.0      # back and belly, from the spine line
BELLY = ACCENT           # the pale underside, shown when she rears

PAL = build_palette({
    SKIN: '#d2aaa6',     # pink-grey hide
    BELLY: '#f1d2c6',
    LIP: '#d7828c',      # snout disc, teats, the split in her back
    DIRT: '#6a5038',     # wet mud
    DARK: '#3b2f33',     # trotters
    BONE: '#e2d7b8',
    WOOD: '#8c7458',
    STRAW: '#b9a068',
})

LIGHT = (-0.50, -0.86)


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
    put(b, inside, ramp, band(lit, lo, hi) - dark)
    return inside


def poly(b, pts, ramp, shade):
    im = Image.new('L', (b.w, b.h), 0)
    ImageDraw.Draw(im).polygon([(float(x), float(y)) for x, y in pts], fill=255)
    m = np.array(im) > 0
    put(b, m, ramp, shade)
    return m


def dots(b, pts, ramp, shade):
    for (x, y) in pts:
        b.px(x, y, ramp, shade)


def h(n, salt=0):
    """A small stable hash, for texture that must not shimmer between frames."""
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def clod(b, x, y, size=2, ramp=DIRT):
    """A flying lump of mud."""
    x, y = int(round(x)), int(round(y))
    if size <= 1:
        b.px(x, y, ramp, 2)
        return
    c = Buf(b.w, b.h)
    c.rect(x, y, x + size - 1, y + size - 1, ramp, 3)
    c.px(x, y, ramp, 4)
    c.px(x + size - 1, y + size - 1, ramp, 2)
    if size >= 3:
        c.erase(x + size - 1, y)
        c.erase(x, y + size - 1)
    c.outline()
    b.blit(c)


def mud_rim(b, x0, x1, y, hgt=5, seed=0, lo=2):
    """Mud shoved up against something standing in it: a row of lumps of
    different sizes, with gaps, not a step. `hgt` is how high the big ones climb."""
    m = Buf(b.w, b.h)
    x0, x1 = int(x0), int(x1)
    x = float(x0 + 3)
    k = 0
    while x < x1 - 2:
        big = h(k, seed + 7) % 3
        r = [3.0, 4.5, 6.5][big] + (h(k, seed) % 2)
        top = max(2.0, hgt * [0.45, 0.8, 1.15][big])
        top *= min(1.0, (x - x0 + 2) / 8.0, (x1 - x + 2) / 8.0) ** 0.5
        base = y + 1 + (h(k, seed + 3) % 2)
        for yy in range(int(y - top - 1), base + 1):
            for xx in range(int(x - r - 1), int(x + r + 2)):
                dx = (xx - x) / r
                dy = (yy - y) / top if yy <= y else (yy - y) / 3.0
                if dx * dx + dy * dy <= 1.0:
                    s = 3
                    if dy < -0.72 and -0.5 < dx < 0.1:
                        s = 4
                    if dx > 0.45 or dy > -0.1:
                        s = 2
                    if yy >= base:
                        s = 1
                    m.px(xx, yy, DIRT, s)
        x += r * (1.35 + (h(k, seed + 11) % 3) * 0.2)
        k += 1
    m.outline(shade=1)
    b.blit(m)


# --------------------------------------------------------------- the sow

LEG_ANCHOR = {'fh': (-17, 15), 'ff': (31, 13), 'nh': (-26, 17), 'nf': (24, 16)}
SPINES = [(-35, 4, 4, 0.5), (-28, 9, 6, 0.45), (-20, 6, 5, 0.35), (-11, 15, 8, 0.35), (-2, 7, 5, 0.25),
          (6, 11, 6, 0.25), (15, 17, 8, 0.2), (24, 8, 5, 0.12), (31, 11, 6, 0.05), (37, 4, 4, 0.0)]


def default_pose():
    return dict(dx=0, dy=0, tilt=0.0, sink=0, breathe=0.0, stretch=1.0,
                head=(0, 0), nod=0.0, jaw=0, ear=0, eye='open', tongue=False,
                legs={'fh': (0, 0), 'ff': (0, 0), 'nh': (0, 0), 'nf': (0, 0)},
                hang=(), fold=(), glow=0, belly=0, tail=0, rim=0, rim_seed=0,
                spine_dim=False, spine_lost=(), extra=None, mud=1.0, squeal=0, flash=False)


def sow(**kw):
    p = default_pose()
    legs = dict(p['legs'])
    legs.update(kw.pop('legs', {}))
    p.update(kw)
    p['legs'] = legs
    b = Buf(FW, FH)
    a = p['tilt']
    ca, sa = math.cos(a), math.sin(a)
    Aa = A * p['stretch']
    Ht = HT + p['breathe']
    Hb = HB + p['breathe'] * 0.6 - (p['stretch'] - 1.0) * 30
    cy0 = GROUND - 8 - HB
    PL = (-28.0, 14.0)
    PF = (CX + PL[0] + p['dx'], cy0 + PL[1] + p['dy'] + p['sink'])

    def T(x, v):
        dx, dv = x - PL[0], v - PL[1]
        return (PF[0] + dx * ca + dv * sa, PF[1] - dx * sa + dv * ca)

    def top(u):
        return -Ht * (1 - u * u) ** 0.44 * (1 + 0.10 * np.exp(-((u - 0.46) / 0.26) ** 2) + 0.07 * np.exp(-((u + 0.50) / 0.26) ** 2) - 0.05 * np.exp(-((u + 0.02) / 0.2) ** 2))

    def bot(u):
        return Hb * (1 - u * u) ** 0.42 * (1 + 0.12 * np.exp(-((u + 0.05) / 0.5) ** 2))

    floor_y = GROUND + 1

    def leg(name, far):
        lx, lv = LEG_ANCHOR[name]
        ax, ay = T(lx * p['stretch'], lv)
        sw, lift = p['legs'][name]
        lg = Buf(FW, FH)
        if name in p['fold']:
            # sat back on her haunches: the thigh lies along the ground
            fx, fy = ax + 13 + sw, floor_y - 3
            capsule(lg, [(ax, ay), (ax + 5, fy - 1), (fx, fy)], 6.5, 4.0, DIRT, dark=1 if far else 0)
            lg.rect(fx + 2, fy - 1, fx + 5, fy + 2, DARK, 2 if far else 3)
            lg.px(fx + 5, fy, DARK, 1)
        elif name in p['hang']:
            # off the ground: the leg hangs from the body
            L = 12
            kx, ky = ax + (sw * 0.5) * ca + (L * 0.5) * sa, ay - (sw * 0.5) * sa + (L * 0.5) * ca
            fx, fy = ax + sw * ca + L * sa + lift, ay - sw * sa + L * ca
            capsule(lg, [(ax, ay), (kx, ky), (fx, fy)], 5.0, 3.4, DIRT, dark=1 if far else 0)
            hx, hy = fx + (fx - kx) * 0.35, fy + (fy - ky) * 0.35
            capsule(lg, [(fx, fy), (hx, hy)], 3.0, 2.6, DARK, lo=1, hi=3, dark=1 if far else 0)
        else:
            fx, fy = ax + sw, floor_y - 2 - lift
            kx = ax + sw * 0.35 + (1.5 if name[1] == 'h' else -1)
            capsule(lg, [(ax, ay), (kx, (ay + fy) / 2), (fx, fy - 2)], 5.2, 3.6, DIRT, dark=1 if far else 0)
            # the cloven trotter
            lg.rect(fx - 3, fy - 1, fx + 3, fy + 1, DARK, 2 if far else 3)
            lg.px(fx - 3, fy - 1, DARK, 4 if not far else 3)
            lg.px(fx, fy + 1, DARK, 1)
            lg.px(fx, fy, DARK, 1)
            lg.px(fx + 3, fy + 1, DARK, 1)
        lg.outline()
        return lg

    # ---- far legs
    for name in ('fh', 'ff'):
        if p['legs'][name] is not None:
            b.blit(leg(name, True))

    # ---- tail: a tight curl off the rump
    tl = Buf(FW, FH)
    tx, ty = T(-Aa + 1, -6)
    curl = [[(0, 0), (-3, -2), (-5, -5), (-3, -8), (-1, -6), (-3, -4)],
            [(0, 0), (-4, -1), (-7, -3), (-6, -7), (-3, -7), (-4, -4)],
            [(0, 0), (-4, 1), (-8, 0), (-9, -4), (-6, -5), (-6, -2)]][p['tail'] % 3]
    pts = [(tx + x, ty + y) for (x, y) in curl]
    capsule(tl, pts, 2.0, 1.2, SKIN, lo=2, hi=4)
    tl.outline()
    b.blit(tl)

    # ---- body
    bd = Buf(FW, FH)
    ys, xs = np.mgrid[0:FH, 0:FW]
    rx, ry = xs - PF[0], ys - PF[1]
    lx = PL[0] + rx * ca - ry * sa
    lv = PL[1] + rx * sa + ry * ca
    u = np.clip(lx / Aa, -0.9999, 0.9999)
    tp, bt = top(u), bot(u)
    inside = (np.abs(lx) < Aa) & (lv >= tp) & (lv <= bt)
    t = (lv - tp) / np.maximum(0.01, bt - tp)
    # a pseudo normal: round across the barrel, turning away at both ends
    nyl = np.clip(2 * t - 1, -1, 1)
    nxl = np.sign(u) * np.abs(u) ** 2.6
    nyl = nyl * np.sqrt(np.maximum(0, 1 - nxl * nxl))
    nxs = nxl * ca + nyl * sa
    nys = -nxl * sa + nyl * ca
    lit = nxs * LIGHT[0] + nys * LIGHT[1]
    sh = np.full(lit.shape, 3, np.int32)
    sh[lit > 0.50] = 4
    sh[(lit > 0.86) & (u < 0.45)] = 5
    sh[lit < -0.02] = 2
    sh[lit < -0.62] = 1
    # the haunch and the shoulder: two creases that give her weight
    dh = np.hypot(lx + 20, lv - 3)
    crease = (np.abs(dh - 20) < 0.75) & (lx > -14) & (lv > -13) & (lv < 16)
    ds = np.hypot(lx - 22, lv - 2)
    crease |= (np.abs(ds - 17) < 0.75) & (lx < 14) & (lv > -12) & (lv < 14)
    # folds of the neck
    for fx in (33.0, 38.0):
        crease |= (np.abs(lx - fx - (lv * lv) * 0.012) < 0.6) & (lv > -15) & (lv < 6)
    sh[crease] -= 1
    # the pale patch of light that sits on the haunch and the shoulder
    sh[(np.hypot((lx + 24) / 9.0, (lv + 9) / 5.0) < 1) & (sh == 3)] = 4
    sh[(np.hypot((lx - 18) / 8.0, (lv + 11) / 4.0) < 1) & (sh == 3)] = 4
    # coarse bristles and old scars on the upper flank
    ix, iv = np.round(lx).astype(np.int64), np.round(lv).astype(np.int64)
    bristle = ((ix * 7 + iv * 13) % 29 == 0) & (t > 0.14) & (t < 0.5)
    sh[bristle] -= 1
    blotch = (np.hypot((lx + 4) / 8.0, (lv + 7) / 4.5) < 1) | (np.hypot((lx + 35) / 3.5, (lv - 1) / 5.0) < 1) | (np.hypot((lx - 9) / 3.0, (lv + 14) / 2.0) < 1)
    sh[blotch & (sh >= 3)] -= 1
    put(bd, inside, SKIN, np.clip(sh, 1, 5))

    # the mud line: caked to the belly, ragged, dripping
    col = np.round(lx).astype(np.int64)
    hv = np.vectorize(lambda c: (h(c // 3, 5) % 9) / 9.0)(col)
    hv2 = np.vectorize(lambda c: (h(c // 2, 9) % 7) / 7.0)(col)
    mline = 0.60 + 0.05 * np.sin(lx * 0.31 + 1.0) + 0.035 * np.sin(lx * 0.83) + (hv - 0.5) * 0.10
    mline = mline + (1.0 - p['mud']) * 0.5
    mud = inside & (t > mline)
    msh = np.full(lit.shape, 2, np.int32)
    msh[t < mline + 0.10] = 3
    msh[(t < mline + 0.05) & (hv2 > 0.7)] = 4
    msh[t > 0.90] = 1
    msh[lit < -0.80] = 1
    # splashes above the line
    splash = inside & (t > mline - 0.16) & (t <= mline) & ((ix * 5 + iv * 11) % 17 == 0)
    if p['belly']:
        bl = mline - 0.16
        soft = inside & (t > bl + 0.02) & (u > -0.50) & (u < 0.93)
        bsh = np.full(lit.shape, 4, np.int32)
        bsh[(t > 0.60) & (t < 0.80) & (u < 0.6)] = 5
        bsh[t > 0.90] = 3
        bsh[t > 0.96] = 2
        bsh[(t < bl + 0.07)] = 3
        bsh[u > 0.82] = 3
        mud = mud & (u <= -0.50)
        mline = bl
        put(bd, mud & ~soft, DIRT, msh)
        put(bd, soft, BELLY, bsh)
        # mud still streaks down across it
        streak = soft & (t < mline + 0.11) & (hv > 0.60) & ((ix % 3) == 0)
        put(bd, streak, DIRT, 3)
    else:
        put(bd, mud, DIRT, msh)
    put(bd, splash, DIRT, 3)

    # the split along her back, where the rootglass came through
    split = inside & (t < 0.085) & (u > -0.80) & (u < 0.72)
    put(bd, split & (t > 0.035), LIP, 1)
    put(bd, split & (t <= 0.035), LIP, 2)
    bd.outline()
    b.blit(bd)

    # ---- the ridge of rootglass: shards of every size, grown through the split
    sp = Buf(FW, FH)
    for k, (sx, hgt, wd, lean) in enumerate(SPINES):
        if k in p['spine_lost']:
            hgt, wd = 3, 5
        uu = max(-0.999, min(0.999, sx / A))
        tv = float(top(np.array(uu)))
        sx2 = sx * p['stretch']
        base_l, base_r = T(sx2 - wd / 2.0, tv + 3), T(sx2 + wd / 2.0, tv + 3)
        tip = T(sx2 - hgt * lean, tv - hgt)
        mid = T(sx2 + wd * 0.12, tv + 3)
        hi_s, mid_s, lo_s = (2, 1, 1) if p['spine_dim'] else (5, 4, 2)
        if p['flash']:
            hi_s, mid_s, lo_s = 5, 5, 4
        one = Buf(FW, FH)
        poly(one, [base_l, tip, base_r], PORTAL, mid_s)
        poly(one, [mid, tip, base_r], PORTAL, lo_s)
        one.line(base_l[0], base_l[1], tip[0], tip[1], PORTAL, hi_s)
        if k in p['spine_lost']:
            one.px(tip[0], tip[1], PORTAL, lo_s)
        elif hgt >= 11:
            # a facet catching the light, and a chip out of the edge
            f0 = T(sx2 - hgt * lean * 0.45 - 0.5, tv - hgt * 0.45)
            one.px(f0[0] + 1, f0[1], EYEWHITE if not p['spine_dim'] else PORTAL, 5 if not p['spine_dim'] else 2)
            one.px(f0[0] + 1, f0[1] + 1, PORTAL, hi_s)
            q = T(sx2 + wd * 0.2, tv - hgt * 0.3)
            one.px(q[0], q[1], PORTAL, lo_s - 1)
        one.outline()
        sp.blit(one)
    b.blit(sp)

    # ---- near legs
    for name in ('nh', 'nf'):
        if p['legs'][name] is not None:
            b.blit(leg(name, False))

    # ---- teats: two rows, lit from inside
    tt = Buf(FW, FH)
    g = p['glow']
    if p['belly']:
        for (tr, n, x0, stepx) in ((0.66, 5, -10, 11.0), (0.86, 5, -15, 11.0)):
            for k in range(n):
                x = (x0 + k * stepx) * p['stretch']
                uu = max(-0.999, min(0.999, x / Aa))
                v = float(top(np.array(uu)) + tr * (bot(np.array(uu)) - top(np.array(uu))))
                fx, fy = T(x, v)
                fx, fy = int(round(fx)), int(round(fy))
                one = Buf(FW, FH)
                one.rect(fx - 1, fy - 1, fx + 2, fy + 2, LIP, 3)
                for (qx, qy) in ((-1, -1), (2, -1), (-1, 2), (2, 2)):
                    one.erase(fx + qx, fy + qy)
                one.px(fx, fy - 1, LIP, 4)
                one.rect(fx, fy, fx + 1, fy + 1, PORTAL, 5 if g >= 2 else 4)
                one.px(fx, fy, EYEWHITE if g >= 2 else PORTAL, 5)
                one.px(fx + 1, fy + 1, PORTAL, 3 if g < 2 else 4)
                tt.blit(one)
    else:
        far = Buf(FW, FH)
        for k in range(5):
            x = (-12 + k * 8.0) * p['stretch']
            uu = max(-0.999, min(0.999, x / Aa))
            fx, fy = T(x, float(bot(np.array(uu))) - 3.0)
            fx, fy = int(round(fx)), int(round(fy))
            far.rect(fx, fy, fx + 1, fy + 2, LIP, 1)
            far.px(fx, fy + 3, PORTAL, [2, 3, 4][min(2, g)])
        tt.blit(far)
        for k in range(5):
            x = (-16 + k * 8.0) * p['stretch']
            uu = max(-0.999, min(0.999, x / Aa))
            fx, fy = T(x, float(bot(np.array(uu))) - 1.5)
            fx, fy = int(round(fx)), int(round(fy))
            one = Buf(FW, FH)
            one.rect(fx - 1, fy, fx + 1, fy + 2, LIP, 3)
            one.px(fx - 1, fy, LIP, 4)
            one.px(fx + 1, fy + 2, LIP, 2)
            one.rect(fx - 1, fy + 3, fx, fy + 4, PORTAL, [3, 4, 5][min(2, g)])
            one.px(fx - 1, fy + 3, PORTAL, [4, 5, 5][min(2, g)])
            if g >= 2:
                one.px(fx - 1, fy + 3, EYEWHITE, 5)
                one.px(fx + 1, fy + 4, PORTAL, 4)
            one.outline(only_ramp=[LIP])
            tt.blit(one)
    b.blit(tt)

    # ---- head: a heavy wedge on a thick neck
    hd = Buf(FW, FH)
    ha = a + p['nod']
    d = (math.cos(ha), -math.sin(ha))
    nn = (math.sin(ha), math.cos(ha))
    hc = T(Aa + 1 + p['head'][0], 3 + p['head'][1])

    def Hh(x, y):
        return (hc[0] + d[0] * x + nn[0] * y, hc[1] + d[1] * x + nn[1] * y)

    jaw = p['jaw']
    # the neck: rolls of fat between shoulder and skull
    nk = Buf(FW, FH)
    n0 = T(Aa - 13, 1)
    capsule(nk, [n0, Hh(-6, 1)], 17.0, 14.5, SKIN, lo=2, hi=4)
    for kx in (0.35, 0.68):
        q0 = (n0[0] + (hc[0] - n0[0]) * kx, n0[1] + (hc[1] - n0[1]) * kx)
        for j in range(-11, 9):
            qx, qy = q0[0] + nn[0] * j + d[0] * (j * j) * 0.02, q0[1] + nn[1] * j + d[1] * (j * j) * 0.02
            gp = nk.get(int(round(qx)), int(round(qy)))
            if gp and gp[1] > 1:
                nk.px(qx, qy, SKIN, gp[1] - 1)
    # mud under the throat
    nm = nk.ramp != EMPTY
    for y in range(FH):
        for x in range(FW):
            if nm[y, x]:
                ly = (x - hc[0]) * nn[0] + (y - hc[1]) * nn[1]
                if ly > 8 + (h(x // 3, 2) % 4):
                    nk.px(x, y, DIRT, 2 if ly > 12 else 3)
    nk.outline(skip_mask=(b.ramp != EMPTY))
    hd.blit(nk)
    ear_tip = {0: (-5, 6), 1: (-19, -2), -1: (-3, -21), 2: (-14, 3)}[p['ear']]
    # far ear
    fe = Buf(FW, FH)
    poly(fe, [Hh(-6, -11), Hh(2, -12), Hh(ear_tip[0] + 6, ear_tip[1] - 3)], SKIN, 2)
    fe.outline()
    hd.blit(fe)
    # far tusk
    ft = Buf(FW, FH)
    capsule(ft, [Hh(17, 8), Hh(21, 8), Hh(23.5, 3)], 1.7, 0.9, BONE, lo=2, hi=3)
    ft.outline()
    hd.blit(ft)
    # lower jaw
    lj = Buf(FW, FH)
    jd = jaw * 2.4
    capsule(lj, [Hh(0, 8 + jd * 0.3), Hh(9, 9.5 + jd * 0.7), Hh(18, 9 + jd)], 5.5, 3.2, SKIN, lo=1, hi=3)
    if jaw:
        poly(lj, [Hh(6, 6), Hh(20, 5), Hh(18, 7 + jd), Hh(7, 7 + jd * 0.6)], INK, 1)
        if jaw >= 2:
            poly(lj, [Hh(9, 7 + jd * 0.5), Hh(16, 6.5 + jd * 0.8), Hh(14, 8 + jd * 0.8), Hh(9, 8 + jd * 0.5)], LIP, 2)
    lj.outline()
    hd.blit(lj)
    # skull, jowl, snout
    sk = Buf(FW, FH)
    capsule(sk, [Hh(-4, 0), Hh(3, 0)], 14.0, 13.0, SKIN, hi=4)
    capsule(sk, [Hh(4, 1.5), Hh(21, 2.0)], 9.5, 6.5, SKIN, hi=4)
    # a highlight on the crown and along the top of the snout
    for (x0, y0, x1, y1) in ((-9, -10, -2, -12), (9, -5, 18, -3.5)):
        p0, p1 = Hh(x0, y0), Hh(x1, y1)
        n = int(max(abs(p1[0] - p0[0]), abs(p1[1] - p0[1]))) + 1
        for i in range(n + 1):
            x, y = p0[0] + (p1[0] - p0[0]) * i / n, p0[1] + (p1[1] - p0[1]) * i / n
            if sk.get(int(round(x)), int(round(y))):
                sk.px(x, y, SKIN, 5)
    # brow ridge, cheek fold, the wrinkles over the snout
    for (x0, y0, x1, y1) in ((4, -8, 12, -5), (-7, 6, 3, 10), (13, -3, 14, 3), (17, -2, 18, 3)):
        p0, p1 = Hh(x0, y0), Hh(x1, y1)
        n = int(max(abs(p1[0] - p0[0]), abs(p1[1] - p0[1]))) + 1
        for i in range(n + 1):
            x, y = int(round(p0[0] + (p1[0] - p0[0]) * i / n)), int(round(p0[1] + (p1[1] - p0[1]) * i / n))
            gp = sk.get(x, y)
            if gp:
                sk.px(x, y, SKIN, max(1, gp[1] - 1))
    # mud on the chin and snout from rooting
    for k in range(40):
        x, y = Hh(5 + (k * 5) % 17, 5 + (k * 3) % 5)
        gp = sk.get(int(round(x)), int(round(y)))
        if gp and (k % 4 != 1):
            sk.px(x, y, DIRT, 3 if k % 2 else 2)
    # the snout disc
    disc = Buf(FW, FH)
    capsule(disc, [Hh(23.5, -2.5), Hh(23.5, 6.5)], 3.6, 3.6, LIP, lo=2, hi=5)
    sk.blit(disc)
    for (qx, qy) in ((24.5, 0.0), (24.5, 4.0)):
        n1 = Hh(qx, qy)
        sk.px(n1[0], n1[1], INK, 0)
        sk.px(n1[0], n1[1] + 1, INK, 1)
    # the eye: tiny, deep set
    e = Hh(8, -4.5)
    ex, ey = int(round(e[0])), int(round(e[1]))
    if p['eye'] == 'shut':
        sk.rect(ex - 1, ey, ex + 2, ey, INK, 0)
        sk.px(ex - 2, ey - 1, SKIN, 1)
        sk.px(ex + 3, ey - 1, SKIN, 1)
    elif p['eye'] == 'x':
        for (qx, qy) in ((-1, -1), (1, 1), (-1, 1), (1, -1), (0, 0)):
            sk.px(ex + qx, ey + qy, INK, 0)
    else:
        sk.rect(ex - 2, ey - 1, ex + 2, ey + 1, SKIN, 1)
        sk.rect(ex - 1, ey - 2, ex + 1, ey - 2, SKIN, 1)
        sk.rect(ex - 1, ey - 1, ex + 1, ey, INK, 0)
        sk.px(ex + 1, ey - 1, EYEWHITE, 5)
        if p['eye'] == 'wide':
            sk.rect(ex - 2, ey - 2, ex + 2, ey + 1, EYEWHITE, 4)
            sk.rect(ex, ey - 1, ex + 1, ey, INK, 0)
        if p['eye'] == 'rage':
            sk.px(ex, ey, PORTAL, 5)
            sk.px(ex, ey - 1, PORTAL, 4)
            for (qx, qy) in ((-2, -3), (-1, -3), (0, -2), (1, -2), (2, -1), (3, -1)):
                sk.px(ex + qx, ey + qy, INK, 1)
    sk.outline()
    hd.blit(sk)
    # near tusk: long, curved back over the snout
    tk = Buf(FW, FH)
    capsule(tk, [Hh(12, 9.5), Hh(17.0, 10.5), Hh(20.5, 6.0), Hh(19.5, 0.0)], 2.5, 1.0, BONE, lo=2, hi=5)
    tk.outline()
    hd.blit(tk)
    # near ear: a heavy lop ear, a leaf of darker skin so it reads as a flap whichever way it lies
    er = Buf(FW, FH)
    bc = Hh(-7, -10)
    tip = Hh(*ear_tip)
    ax_ = (tip[0] - bc[0], tip[1] - bc[1])
    al = math.hypot(*ax_) or 1.0
    ux_, uy_ = ax_[0] / al, ax_[1] / al
    sx_, sy_ = -uy_, ux_
    if sy_ < 0:
        sx_, sy_ = -sx_, -sy_                 # `s` is the side that faces down, into shadow

    def E(k, w):
        return (bc[0] + ax_[0] * k + sx_ * w, bc[1] + ax_[1] * k + sy_ * w)

    poly(er, [E(0.0, -5.5), E(0.35, -6.5), E(0.75, -4.0), E(1.0, 0.0), E(0.75, 4.0), E(0.35, 6.0), E(0.0, 5.0)], SKIN, 2)
    poly(er, [E(0.05, 0.5), E(0.4, 0.5), E(0.95, 0.0), E(0.75, 4.0), E(0.35, 6.0), E(0.0, 5.0)], SKIN, 1)
    p0, p1, p2 = E(0.0, -5.5), E(0.35, -6.5), E(0.75, -4.0)
    er.line(p0[0], p0[1], p1[0], p1[1], SKIN, 3)
    er.line(p1[0], p1[1], p2[0], p2[1], SKIN, 3)
    er.px(tip[0], tip[1], LIP, 2)
    er.outline()
    hd.blit(er)
    if p['tongue']:
        tg = Buf(FW, FH)
        capsule(tg, [Hh(15, 10), Hh(18, 14), Hh(17, 17)], 1.8, 1.5, LIP, lo=2, hi=4)
        tg.outline()
        hd.blit(tg)
    b.blit(hd)

    # the squeal: arcs of sound off the open mouth
    if p['squeal']:
        for k in range(p['squeal']):
            r = 6 + k * 5
            for j in range(-(3 + k), 4 + k):
                ang = j * (0.62 / (3 + k))
                q = Hh(27 + math.cos(ang) * r, 5 + math.sin(ang) * r)
                b.px(q[0], q[1], EYEWHITE, 5 if k < 2 else 4)
                if k == 0:
                    b.px(q[0] + 1, q[1], EYEWHITE, 4)

    # ---- sunk into the ground: cut at the surface and heap mud against her
    if p['sink'] > 0 or p['rim']:
        b.ramp[GROUND + 1:, :] = EMPTY
        cols = np.where((b.ramp[GROUND - 2:GROUND + 1, :] != EMPTY).any(axis=0))[0]
        if len(cols):
            mud_rim(b, int(cols.min()) - 4, int(cols.max()) + 4, GROUND, hgt=4 + p['rim'], seed=p['rim_seed'])
    if p['extra']:
        p['extra'](b)
    return b


# --------------------------------------------------------------- the animations

def spray_clods(b, pts, sizes=(4, 3, 2, 3, 2, 3, 2, 1)):
    for k, (x, y) in enumerate(pts):
        clod(b, x, y, sizes[k % len(sizes)])


def burst(cx, cy, r, n, seed, up=1.0, sizes=(3, 2, 2, 1)):
    rnd = random.Random(seed)
    out = []
    for k in range(n):
        ang = -math.pi * (0.08 + 0.84 * (k + rnd.random() * 0.6) / n)
        rr = r * (0.55 + rnd.random() * 0.55)
        out.append((cx + math.cos(ang) * rr * 1.25, cy + math.sin(ang) * rr * up))
    return out


def dust(b, x, y, n, seed):
    rnd = random.Random(seed)
    for k in range(n):
        xx, yy = x + rnd.randint(-5, 5), y - rnd.randint(0, 4)
        b.px(xx, yy, STRAW, 4 if k % 2 else 3)
        if k % 3 == 0:
            b.px(xx + 1, yy, STRAW, 3)


def frame(anim, i):
    L = {}
    if anim == 'idle':
        br = [0, 0.6, 1.0, 0.5][i]
        return sow(breathe=br, dy=-[0, 0, 1, 0][i], head=(0, [0, 0, 1, 1][i]), tail=[0, 0, 1, 1][i], glow=[0, 0, 1, 0][i],
                   ear=0, extra=(lambda b: clod(b, 44, GROUND - 3, 1)) if i == 2 else None)
    if anim == 'walk':
        ph = i / 6.0 * math.tau
        s, c = math.sin(ph), math.cos(ph)
        legs = {'nf': (round(5 * s), max(0, round(2.6 * c))), 'fh': (round(4 * s), max(0, round(2.2 * c))),
                'ff': (round(-5 * s), max(0, round(-2.6 * c))), 'nh': (round(-4 * s), max(0, round(-2.2 * c)))}
        bob = [0, 1, 0, 0, 1, 0][i]
        return sow(legs=legs, dy=bob - 1, head=(0, [1, 2, 1, 0, 1, 0][i]), nod=-0.05, tail=i % 3, breathe=0.3 * bob,
                   ear=0, glow=0)
    if anim == 'paw':
        # the charge is coming: head down, rump up, one trotter tearing the ground
        k = [0, 1, 2, 1][i]
        legs = {'nf': ([9, 3, -9, -3][i], [6, 4, 0, 2][i]), 'nh': (-2, 0), 'fh': (-3, 0)}

        def ex(b, i=i):
            # what the trotter throws back
            if i == 2:
                spray_clods(b, [(70, GROUND - 5), (62, GROUND - 9), (76, GROUND - 2)], (3, 2, 2))
            elif i == 3:
                spray_clods(b, [(60, GROUND - 12), (50, GROUND - 8), (68, GROUND - 5), (44, GROUND - 3)], (3, 2, 2, 1))
            elif i == 0:
                spray_clods(b, [(46, GROUND - 9), (38, GROUND - 4)], (2, 1))
            # a snort
            for q, (sx, sy) in enumerate(((132, 76), (135, 73), (137, 77), (139, 71))[:2 + k]):
                b.px(sx + (i % 2), sy - k, EYEWHITE, 5 if q < 2 else 4)
                b.px(sx + 1 + (i % 2), sy - k, STONE, 5)
        return sow(tilt=-0.09 - 0.02 * k, dy=[1, 0, 1, 2][i], head=(-1, 6 + k), nod=-0.40 - 0.03 * k, legs=legs, ear=1, eye='rage', glow=1,
                   tail=[2, 1, 2, 0][i], breathe=0.6 * k, extra=ex)
    if anim == 'charge':
        legs = [{'nf': (-7, 3), 'ff': (-4, 4), 'nh': (7, 1), 'fh': (9, 2)},
                {'nf': (9, 4), 'ff': (12, 3), 'nh': (-8, 3), 'fh': (-5, 4)},
                {'nf': (10, 0), 'ff': (6, 1), 'nh': (-10, 4), 'fh': (-8, 5)},
                {'nf': (1, 0), 'ff': (-3, 2), 'nh': (2, 3), 'fh': (5, 2)}][i]

        def ex(b, i=i):
            spray_clods(b, [(18 - 4 * i, GROUND - 5 - 2 * i), (10 + 3 * i, GROUND - 2), (24 - 6 * (i % 2), GROUND - 9 + i), (6, GROUND - 8 + 2 * i)], (3, 2, 2, 1))
            dust(b, 30 - i * 3, GROUND, 5, i)
        return sow(legs=legs, tilt=[-0.07, 0.03, -0.03, -0.08][i], dy=[-1, -4, -2, 0][i], stretch=[0.96, 1.04, 1.02, 0.97][i],
                   head=(1, 5), nod=-0.30, ear=1, eye='rage', glow=1, tail=2, jaw=1, extra=ex)
    if anim == 'stuck':
        # sunk to the shoulders in a wallow, heaving to get out
        return sow(sink=25, rim=1, rim_seed=i, tilt=[0.07, 0.0, 0.10][i], dy=[0, 1, -1][i], head=(0, [-5, -1, -7][i]), nod=[0.34, 0.12, 0.46][i],
                   jaw=[2, 1, 2][i], eye='wide', ear=[0, 2, -1][i], tail=i, glow=1, legs={'nf': None, 'ff': None, 'nh': None, 'fh': None},
                   extra=lambda b, i=i: spray_clods(b, [(20 + i * 9, GROUND - 12 - i * 3), (104 - i * 6, GROUND - 9 - (i % 2) * 6), (62 + i * 4, GROUND - 6), (126 - i * 3, GROUND - 14 + i * 4)], (3, 2, 2, 2)))
    if anim == 'dive':
        # nose first into the ground
        tilt = [-0.18, -0.38, -0.55, -0.62, -0.62][i]
        sink = [3, 12, 26, 42, 60][i]

        def ex(b, i=i):
            n = [3, 6, 9, 8, 5][i]
            spray_clods(b, burst(84 - i * 3, GROUND - 4, 12 + i * 5, n, 40 + i))
        return sow(tilt=tilt, sink=sink, dx=[2, 6, 10, 12, 12][i], rim=[1, 2, 3, 3, 2][i], rim_seed=i, head=(0, 5), nod=-0.5, ear=1, eye='shut',
                   legs={'nf': None, 'ff': None, 'nh': (-3, 0) if i < 2 else None, 'fh': (-2, 0) if i < 1 else None}, hang=(), tail=i, extra=ex)
    if anim == 'erupt':
        # up through the ground, front first
        tilt = [0.62, 0.58, 0.54, 0.50][i]
        sink = [44, 24, 9, 0][i]

        def ex(b, i=i):
            n = [10, 14, 12, 7][i]
            spray_clods(b, burst(66, GROUND - 6, [18, 32, 44, 52][i], n, 60 + i, up=1.15))
        return sow(tilt=tilt, sink=sink, dx=10, dy=[0, 0, 1, 3][i], rim=[3, 3, 2, 0][i], rim_seed=i + 5, belly=1, glow=2, jaw=2, eye='rage', ear=1,
                   nod=0.10, head=(0, -2), legs={'nh': None if i < 3 else (0, 0), 'fh': None if i < 3 else (0, 0), 'nf': (2 * i, 0), 'ff': (-2 * i, 0)},
                   hang=('nf', 'ff'), fold=('nh', 'fh') if i == 3 else (), tail=i, mud=0.9, extra=ex)
    if anim == 'rear':
        # reared back on her haunches: the belly is open
        w = [0.0, 0.03, 0.0, -0.03][i]
        return sow(tilt=0.52 + w, dx=10, dy=3, belly=1, glow=[2, 1, 2, 1][i], jaw=[2, 2, 1, 2][i], eye='rage', ear=[1, 1, 2, 1][i],
                   nod=[0.12, 0.2, 0.1, 0.02][i], head=(0, -2), legs={'nf': ([3, 6, 2, -3][i], 0), 'ff': ([-4, -1, 4, 5][i], 0), 'nh': (0, 0), 'fh': (0, 0)},
                   hang=('nf', 'ff'), fold=('nh', 'fh'), tail=i % 3,
                   extra=lambda b, i=i: spray_clods(b, [(40 + i * 3, GROUND - 14 + i * 3), (96 - i * 2, GROUND - 22 + i * 5)], (1, 2)))
    if anim == 'drop':
        tilt = [0.30, 0.08, -0.04][i]

        def ex(b, i=i):
            if i >= 1:
                dust(b, 100, GROUND, 8, i)
                dust(b, 20, GROUND, 6, i + 3)
                spray_clods(b, [(108 + i * 3, GROUND - 6 - i * 3), (112, GROUND - 2), (14 - i * 2, GROUND - 5)], (2, 1, 2))
        return sow(tilt=tilt, dx=[6, 2, 0][i], dy=[2, 1, 2][i], belly=1 if i == 0 else 0, glow=1, jaw=1, eye='open', ear=[1, 2, 0][i], nod=[0.0, -0.1, -0.15][i],
                   head=(0, [0, 2, 4][i]), legs={'nf': (4, 0), 'ff': (2, 0)}, hang=('nf', 'ff') if i == 0 else (), fold=('nh', 'fh') if i == 0 else (),
                   breathe=[0, 0, -1.0][i], extra=ex)
    if anim == 'scoop':
        # snout ploughed into the mud, loading up
        k = [0, 1, 2][i]

        def ex(b, i=i):
            mud_rim(b, 104, 132, GROUND, hgt=3 + i, seed=20 + i)
            spray_clods(b, [(130, GROUND - 9 - i * 2), (108 - i, GROUND - 10 - i)], (2, 2))
        return sow(tilt=-0.12 - 0.02 * k, dy=1, head=(-3 - k, 4 + k), nod=-0.50 - 0.05 * k, ear=2, eye='rage', glow=1, tail=k,
                   legs={'nf': (3, 0), 'ff': (5, 0)}, extra=ex)
    if anim == 'fling':
        tilt = [0.05, 0.14, 0.08][i]

        def ex(b, i=i):
            pts = [[(112, 44), (118, 52), (106, 38), (121, 60)],
                   [(116, 26), (124, 38), (108, 18), (122, 48), (101, 30), (126, 56)],
                   [(120, 12), (126, 26), (112, 6), (104, 14), (125, 44)]][i]
            spray_clods(b, pts, (3, 3, 2, 2, 2, 1))
        return sow(tilt=tilt, dy=[0, -1, 0][i], head=(1, [-3, -7, -5][i]), nod=[0.35, 0.62, 0.45][i], jaw=2, ear=[1, 1, 2][i], eye='rage',
                   glow=1, tail=2, legs={'nf': (2, [0, 2, 0][i]), 'ff': (5, [1, 3, 0][i])}, extra=ex)
    if anim == 'call':
        # the farrowing call: haunches down, head thrown up, every teat alight
        k = [0, 1, 2, 1][i]
        return sow(tilt=0.16 + 0.01 * k, dy=2, head=(0, -3 - k), nod=0.50 + 0.04 * k, jaw=[2, 3, 3, 2][i], ear=1, eye='shut', glow=2,
                   squeal=[1, 2, 3, 2][i], tail=i % 3, breathe=[0, 0.8, 1.2, 0.6][i], legs={'nf': (2, 0), 'ff': (4, 0)}, fold=('nh', 'fh'))
    if anim == 'hit':
        return sow(dx=-2, tilt=0.05, head=(-2, -2), nod=0.15, eye='shut', ear=2, jaw=1, flash=True, tail=1, glow=0,
                   legs={'nf': (-2, 0), 'nh': (-2, 0)})
    if anim == 'dazed':
        return sow(tilt=-0.03, dy=2, head=(0, [6, 7][i]), nod=-0.30 - 0.04 * i, eye='x', ear=2, jaw=1, tongue=True, glow=0, tail=1 + i,
                   breathe=[0, 0.8][i], legs={'nf': (4, 0), 'ff': (-3, 0), 'nh': (-4, 0), 'fh': (3, 0)},
                   extra=lambda b, i=i: dots(b, [(104 + i * 5, 34 - i), (112 - i * 6, 30 + i), (98 + i * 9, 38)], BRASS, 5))
    if anim == 'death':
        # she settles into the mud for the last time
        sink = [0, 3, 8, 14, 19, 22][i]
        tilt = [0.06, -0.04, -0.08, -0.10, -0.11, -0.11][i]
        legs = None if i >= 2 else (0, 0)
        return sow(sink=sink, tilt=tilt, rim=[0, 1, 2, 2, 3, 3][i], rim_seed=30, head=(0, [-2, 2, 3, 0, -4, -6][i]), nod=[0.2, -0.1, -0.2, -0.16, -0.12, -0.10][i],
                   jaw=[2, 1, 1, 0, 0, 0][i], eye=['wide', 'shut', 'shut', 'shut', 'shut', 'shut'][i], ear=[1, 2, 2, 0, 0, 0][i], glow=[2, 1, 1, 0, 0, 0][i],
                   spine_dim=i >= 3, spine_lost=() if i < 4 else (2, 5), flash=i == 0, tail=min(2, i),
                   legs={'nf': legs, 'ff': legs, 'nh': legs, 'fh': legs},
                   extra=(lambda b, i=i: spray_clods(b, burst(58, GROUND - 4, 20 + i * 8, 6, 80 + i), (2, 1, 2))) if 1 <= i <= 3 else None)
    return sow()


SOW_ANIMS = [('idle', 4, 5, True), ('walk', 6, 9, True), ('paw', 4, 9, True), ('charge', 4, 13, True), ('stuck', 3, 6, True),
             ('dive', 5, 9, False), ('erupt', 4, 11, False), ('rear', 4, 6, True), ('drop', 3, 9, False), ('scoop', 3, 7, True),
             ('fling', 3, 10, False), ('call', 4, 7, True), ('hit', 1, 6, False), ('dazed', 2, 4, True), ('death', 6, 6, False)]


def sow_frame(anim, i):
    return ghost(frame(anim, i).image(PAL), -2, -1, 0.22)


# --------------------------------------------------------------- the litter

PW, PH = 28, 22
PGROUND = PH - 4


def piglet(anim, i):
    b = Buf(PW, PH)
    cx, cy = 12, PGROUND - 6
    bob = 0
    legs = [0, 0, 0, 0]
    lift = [0, 0, 0, 0]
    head = (0, 0)
    ear = 0
    mouth = 0
    side = 0
    if anim == 'idle':
        bob = [0, 1][i]
        ear = i
    elif anim == 'walk':
        ph = i / 4.0 * math.tau
        legs = [round(2 * math.sin(ph)), round(-2 * math.sin(ph)), round(-2 * math.sin(ph)), round(2 * math.sin(ph))]
        lift = [max(0, round(math.cos(ph))), max(0, round(-math.cos(ph))), max(0, round(-math.cos(ph))), max(0, round(math.cos(ph)))]
        bob = [0, -1, 0, -1][i]
        ear = i % 2
    elif anim == 'attack':
        head = [(-1, 1), (3, -2), (2, 0)][i]
        bob = [1, -2, 0][i]
        mouth = [0, 1, 1][i]
        legs = [[-1, -1, 1, 1], [2, 3, -2, -2], [1, 1, 0, 0]][i]
        lift = [[0, 0, 0, 0], [2, 2, 1, 1], [0, 0, 0, 0]][i]
    elif anim == 'hit':
        head = (-2, -1)
        bob = -1
    elif anim == 'death':
        side = i + 1
        bob = [1, 3, 4][i]
    cy += bob
    if side >= 2:
        # flopped on its side
        bd = Buf(PW, PH)
        capsule(bd, [(cx - 4, PGROUND - 2), (cx + 4, PGROUND - 2)], 4.0, 3.6, SKIN, lo=2, hi=4)
        capsule(bd, [(cx + 7, PGROUND - 2), (cx + 10, PGROUND - 1)], 3.2, 2.2, SKIN, lo=2, hi=4)
        bd.px(cx + 12, PGROUND - 1, LIP, 3)
        bd.px(cx + 8, PGROUND - 3, INK, 0)
        for k, lx in enumerate((cx - 4, cx - 1, cx + 3, cx + 5)):
            bd.line(lx, PGROUND - 5 if side == 2 else PGROUND - 4, lx + 1, PGROUND - 7 if side == 2 else PGROUND - 5, DIRT, 2)
        bd.px(cx - 1, PGROUND - 5, PORTAL, 2)
        bd.rect(cx - 6, PGROUND + 1, cx + 9, PGROUND + 1, DIRT, 2)
        bd.outline()
        b.blit(bd)
        return b
    # far legs
    lg = Buf(PW, PH)
    for k, lx in ((1, cx - 3), (3, cx + 4)):
        lg.rect(lx + legs[k], cy + 3, lx + legs[k] + 1, PGROUND - lift[k], DIRT, 1)
    lg.outline()
    b.blit(lg)
    bd = Buf(PW, PH)
    capsule(bd, [(cx - 3, cy), (cx + 3, cy)], 4.6, 4.2, SKIN, lo=1, hi=5)
    # mud to the belly, like its mother
    for x in range(cx - 8, cx + 8):
        for y in range(cy + 2, cy + 6):
            if bd.filled(x, y) and (y > cy + 2 or (x * 3) % 5 < 2):
                bd.px(x, y, DIRT, 3 if y == cy + 2 else 2)
    # tail
    bd.px(cx - 8, cy - 2, SKIN, 3)
    bd.px(cx - 9, cy - 3, SKIN, 4)
    bd.px(cx - 8, cy - 4, SKIN, 3)
    # one shard already through the back
    bd.px(cx - 1, cy - 5, PORTAL, 5)
    bd.px(cx - 1, cy - 6, PORTAL, 4)
    bd.px(cx, cy - 5, PORTAL, 3)
    bd.px(cx + 2, cy - 5, PORTAL, 4)
    bd.outline()
    b.blit(bd)
    # near legs
    lg = Buf(PW, PH)
    for k, lx in ((0, cx - 5), (2, cx + 2)):
        lg.rect(lx + legs[k], cy + 3, lx + legs[k] + 1, PGROUND - lift[k], DIRT, 3)
        lg.px(lx + legs[k], PGROUND - lift[k], DARK, 2)
        lg.px(lx + legs[k] + 1, PGROUND - lift[k], DARK, 2)
    lg.outline()
    b.blit(lg)
    # head
    hd = Buf(PW, PH)
    hx, hy = cx + 7 + head[0], cy - 1 + head[1]
    capsule(hd, [(hx - 1, hy), (hx + 1, hy)], 4.0, 3.6, SKIN, lo=2, hi=5)
    hd.rect(hx + 3, hy, hx + 6, hy + 2, SKIN, 3)
    hd.rect(hx + 5, hy, hx + 6, hy + 2, LIP, 3)
    hd.px(hx + 6, hy, LIP, 4)
    hd.px(hx + 6, hy + 1, INK, 0)
    hd.px(hx + 3, hy, SKIN, 4)
    if mouth:
        hd.rect(hx + 3, hy + 3, hx + 5, hy + 3, INK, 0)
        hd.px(hx + 5, hy + 4, SKIN, 2)
        hd.px(hx + 4, hy + 4, SKIN, 2)
    # eye: the one thing about it that is wrong
    hd.px(hx + 1, hy - 1, PORTAL, 5)
    hd.px(hx + 2, hy - 1, INK, 0)
    # ear
    if ear:
        hd.rect(hx - 3, hy - 4, hx - 1, hy - 3, SKIN, 2)
        hd.px(hx - 3, hy - 5, SKIN, 3)
        hd.px(hx - 4, hy - 4, LIP, 3)
    else:
        hd.rect(hx - 2, hy - 4, hx, hy - 3, SKIN, 2)
        hd.px(hx - 1, hy - 5, SKIN, 3)
        hd.px(hx - 2, hy - 5, LIP, 3)
    hd.outline()
    b.blit(hd)
    if side == 1:
        dots(b, [(cx - 6, cy - 7), (cx + 9, cy - 6), (cx + 2, cy - 9)], EYEWHITE, 5)
    return b


PIG_ANIMS = [('idle', 2, 4, True), ('walk', 4, 12, True), ('attack', 3, 10, False), ('hit', 1, 6, False), ('death', 3, 8, False)]


def piglet_frame(anim, i):
    return ghost(piglet(anim, i).image(PAL), -1, -1, 0.25)


# --------------------------------------------------------------- the arena

WAL = 100         # the wallow prop is a square of this size, centred on its ground point
WAL_R = 42.0


def wallow(fr):
    """A round pool of liquid mud inside a bank of churned earth. Frames 0
    to 2 are the surface moving; frame 3 is the wallow churned dry (Marrow
    has just dragged herself out of it). It lies flat, so it has no outline."""
    b = Buf(WAL, WAL)
    c = WAL / 2.0 - 0.5
    drained = fr == 3
    ys, xs = np.mgrid[0:WAL, 0:WAL]
    dx, dy = xs - c, ys - c
    ang = np.arctan2(dy, dx)
    d = np.hypot(dx, dy)
    edge = WAL_R + 2.2 * np.sin(ang * 3 + 1.0) + 1.5 * np.sin(ang * 7 + 0.4) + 0.8 * np.sin(ang * 13)
    rim_out = edge + 5.0 + 1.4 * np.sin(ang * 9 + 2) + 0.9 * np.sin(ang * 17 + 1)
    # the bank: a low ring of earth, lit on whichever slope faces the upper left
    bank = (d <= rim_out) & (d > edge - 0.5)
    frac = (d - edge) / np.maximum(0.1, rim_out - edge)
    out_lit = np.cos(ang) * LIGHT[0] + np.sin(ang) * LIGHT[1]
    lit = np.where(frac < 0.45, -out_lit, out_lit)
    bsh = np.full(d.shape, 3, np.int32)
    bsh[lit > 0.30] = 4
    bsh[lit < -0.30] = 2
    bsh[frac > 0.82] = 2
    bsh[((xs * 7 + ys * 5) % 11 == 0)] -= 1
    put(b, bank, DIRT, np.clip(bsh, 1, 5))
    # clods kicked out onto the field
    for k in range(22):
        a0 = k * math.tau / 22 + 0.2
        r0 = WAL_R + 6.5 + (h(k, 3) % 4)
        x, y = int(c + math.cos(a0) * r0), int(c + math.sin(a0) * r0)
        if h(k, 5) % 3:
            b.px(x, y, DIRT, 3)
            b.px(x + 1, y, DIRT, 2)
            b.px(x, y + 1, DIRT, 1)
    pool = d <= edge - 0.5
    psh = np.full(d.shape, 1, np.int32)
    psh[(d > edge - 3.5) & (out_lit > 0.15)] = 0        # the bank's shadow on the surface
    psh[(d > edge - 2.0) & (out_lit < -0.35)] = 2       # the far side shines
    if drained:
        psh[:] = 2
        psh[(d > edge - 5.0)] = 1                       # the wall of the hole
        psh[(d > edge - 6.5) & (d <= edge - 5.0) & (out_lit < -0.2)] = 3
        psh[((xs * 5 - ys * 3) % 19 == 0) & (d < edge - 6)] = 3
        put(b, pool, DIRT, np.clip(psh, 0, 5))
        # what is left: a puddle in the middle, hoof holes, slabs of drying mud
        b.ellipse(c + 2, c + 3, 11, 6, DIRT, 1)
        b.ellipse(c + 1, c + 2, 8, 3.5, DIRT, 0)
        b.hline(int(c - 4), int(c + 1), int(c + 1), STONE, 2)
        for (hx, hy) in ((-22, -12), (10, -20), (22, 6), (-8, 18), (-26, 8), (14, 20), (-4, -24), (26, -10)):
            b.rect(c + hx, c + hy, c + hx + 1, c + hy + 3, DIRT, 0)
            b.rect(c + hx + 3, c + hy, c + hx + 4, c + hy + 3, DIRT, 0)
            b.hline(int(c + hx), int(c + hx + 4), int(c + hy + 4), DIRT, 3)
        for (x0, y0, x1, y1) in ((-30, -2, -16, 2), (-12, -14, -2, -8), (8, -8, 20, -12), (12, 10, 4, 14), (-18, 12, -12, 24)):
            b.line(c + x0, c + y0, c + x1, c + y1, DIRT, 1)
        return b
    put(b, pool, DIRT, np.clip(psh, 0, 5))
    # slow ripples: broken rings of a lighter mud, turning a little each frame
    for (rr, a0, a1) in ((27, 0.3 + fr * 0.22, 1.9 + fr * 0.22), (18, 2.6 - fr * 0.3, 4.4 - fr * 0.3), (32, 3.5 + fr * 0.15, 4.5 + fr * 0.15), (10, 5.0 + fr * 0.3, 6.8 + fr * 0.3), (23, 5.4 - fr * 0.2, 6.2 - fr * 0.2)):
        n = int(rr * (a1 - a0)) + 2
        for k in range(n):
            a2 = a0 + (a1 - a0) * k / n
            x, y = c + math.cos(a2) * rr, c + math.sin(a2) * rr * 0.94
            if pool[int(round(y)), int(round(x))]:
                b.px(x, y, DIRT, 2)
    # the wet shine: short strokes toward the light
    for (sx, sy, w) in ((-20, -22, 8), (-26, -15, 4), (-9, -28, 5), (12, 18, 4), (-2, -12, 3)):
        b.hline(int(c + sx), int(c + sx + w), int(c + sy + (fr % 2)), DIRT, 3)
        b.px(c + sx + 1, c + sy + (fr % 2), STONE, 4)
    # bubbles: they swell, and burst into a ring
    for k, (bx, by) in enumerate(((-11, 8), (14, -9), (4, 20), (-21, -4), (22, 12), (-4, -18), (-18, 20))):
        st = (fr + k) % 3
        x, y = int(c + bx), int(c + by)
        if st == 0:
            b.px(x, y, DIRT, 3)
        elif st == 1:
            b.rect(x - 1, y - 1, x + 1, y + 1, DIRT, 3)
            b.px(x - 1, y - 1, STONE, 5)
            b.px(x + 1, y + 1, DIRT, 0)
            b.px(x, y, DIRT, 2)
        else:
            dots(b, [(x - 2, y), (x + 2, y), (x, y - 2), (x, y + 2), (x - 1, y - 2), (x + 2, y + 1)], DIRT, 3)
    # the Rootbed is under here too
    for (qx, qy) in ((-4, -5), (7, 4), (-12, 16), (17, -14)):
        b.px(c + qx, c + qy + (fr == 1), PORTAL, 2 + (fr + qx) % 2)
    return b


def mud_patch(seed, w=40, hgt=24):
    """Churned ground: flat, under everything."""
    b = Buf(w, hgt)
    rnd = random.Random(seed)
    cx, cy = w / 2.0, hgt / 2.0
    for y in range(hgt):
        for x in range(w):
            dx, dy = (x - cx) / (w / 2.0 - 1), (y - cy) / (hgt / 2.0 - 1)
            a2 = math.atan2(dy, dx)
            r = 0.82 + 0.12 * math.sin(a2 * 3 + seed) + 0.08 * math.sin(a2 * 5 + seed * 2)
            dd = math.hypot(dx, dy)
            if dd < r:
                s = 2
                if dd > r - 0.16:
                    s = 3 if (x + y) % 2 else 2
                if (x * 5 + y * 3 + seed) % 13 == 0:
                    s = 1
                if (x * 3 - y * 7 + seed) % 17 == 0:
                    s = 3
                b.px(x, y, DIRT, s)
    # hoof prints
    for k in range(4):
        x, y = rnd.randint(8, w - 10), rnd.randint(6, hgt - 8)
        b.rect(x, y, x + 1, y + 2, DIRT, 0)
        b.rect(x + 3, y, x + 4, y + 2, DIRT, 0)
        b.px(x + 2, y + 3, DIRT, 3)
    return b


def fence(kind):
    """A length of the old sty: grey rails on leaning posts. It is low:
    shots go over it, a sow goes through it."""
    b = Buf(40, 28)
    g0 = 24

    def post(x, lean, top, s=3):
        pb = Buf(40, 28)
        for y in range(top, g0 + 1):
            xx = x + int(round(lean * (g0 - y) / 12.0))
            pb.rect(xx, y, xx + 2, y, WOOD, s)
            pb.px(xx, y, WOOD, s + 1)
            pb.px(xx + 2, y, WOOD, s - 1)
        xx = x + int(round(lean * (g0 - top) / 12.0))
        pb.px(xx + 1, top - 1, WOOD, s + 1)
        pb.outline()
        return pb

    def rail(x0, y0, x1, y1, s=3):
        rb = Buf(40, 28)
        rb.line(x0, y0, x1, y1, WOOD, s + 1)
        rb.line(x0, y0 + 1, x1, y1 + 1, WOOD, s)
        rb.line(x0, y0 + 2, x1, y1 + 2, WOOD, s - 1)
        for x in range(int(x0) + 3, int(x1), 7):
            y = y0 + (y1 - y0) * (x - x0) / max(1, x1 - x0)
            rb.px(x, y + 1, WOOD, s - 1)
        rb.outline()
        return rb

    if kind == 0:
        b.blit(rail(3, 9, 36, 11))
        b.blit(rail(3, 16, 36, 17))
        b.blit(post(4, 1, 5))
        b.blit(post(33, -1, 6))
        b.blit(post(19, 0, 8, 2))
    else:
        # one rail has dropped at the far end
        b.blit(rail(3, 9, 30, 19))
        b.blit(rail(3, 16, 22, 17))
        b.blit(post(4, 2, 5))
        b.blit(post(20, -2, 9))
        b.rect(30, 20, 36, 21, WOOD, 2)
        b.px(37, 21, WOOD, 1)
    # mud climbing the feet of the posts, a nail, a scrap of rootglass
    for x in (4, 19, 33) if kind == 0 else (5, 19):
        b.rect(x - 1, g0 - 1, x + 3, g0, DIRT, 2)
        b.px(x, g0 - 2, DIRT, 3)
    b.px(12, 10, STEEL, 5)
    b.px(27, 11 if kind == 0 else 18, STEEL, 4)
    b.outline(only_ramp=[DIRT])
    return b


def fence_bits():
    b = Buf(44, 22)
    for (x0, y0, x1, y1, s) in ((3, 6, 18, 9, 3), (16, 14, 34, 11, 3), (24, 4, 38, 7, 2), (6, 16, 14, 18, 2), (30, 16, 40, 18, 3)):
        b.line(x0, y0, x1, y1, WOOD, s + 1)
        b.line(x0, y0 + 1, x1, y1 + 1, WOOD, s - 1)
    for (x, y) in ((10, 12), (21, 8), (36, 13), (4, 11), (28, 19), (19, 18)):
        b.px(x, y, WOOD, 4)
        b.px(x + 1, y, WOOD, 2)
    b.outline()
    return b


def trough():
    b = Buf(40, 22)
    g0 = 18
    # a plank trough, tipped and half full of slop
    b.rect(3, 8, 36, g0, WOOD, 3)
    b.hline(3, 36, 8, WOOD, 4)
    b.hline(3, 36, g0, WOOD, 1)
    b.hline(3, 36, 13, WOOD, 2)
    b.rect(5, 5, 34, 8, WOOD, 2)
    b.rect(6, 6, 33, 7, DIRT, 1)
    b.hline(8, 14, 6, DIRT, 3)
    b.hline(20, 23, 7, DIRT, 3)
    b.px(27, 6, PORTAL, 4)
    b.px(11, 7, PORTAL, 3)
    b.hline(5, 34, 4, WOOD, 4)
    for x in (3, 4, 35, 36):
        b.vline(x, 5, g0 + 1, WOOD, 2)
    b.vline(3, 5, g0 + 1, WOOD, 4)
    for x in (12, 21, 29):
        b.px(x, 10, STEEL, 5)
        b.px(x, 16, STEEL, 4)
        b.vline(x + 2, 9, g0 - 1, WOOD, 2)
    b.rect(2, g0, 8, g0 + 1, DIRT, 2)
    b.rect(28, g0, 37, g0 + 1, DIRT, 2)
    b.px(5, g0 - 1, DIRT, 3)
    b.outline()
    return b


def mound(fr, big=False):
    """Earth heaving over something that is moving underneath. The big one
    is Marrow asleep in her bed before the fight; the small one is Marrow
    hunting. The tips of her spines break the surface: that is how you know."""
    w, hgt = (120, 60) if big else (88, 46)
    b = Buf(w, hgt)
    g0 = hgt - 10
    cx = w / 2.0
    rx, ry = (52.0, 24.0) if big else (37.0, 17.0)
    heave = [0, 1, 0, -1][fr % 4] if not big else [0, 1, 2, 1][fr % 4]
    m = Buf(w, hgt)
    ys, xs = np.mgrid[0:hgt, 0:w]
    dx = (xs - cx) / rx
    arc = np.sqrt(np.maximum(0, 1 - dx * dx))
    lump = 1 + 0.10 * np.sin(xs * 0.33 + 1.0 + (0 if big else fr * 1.1)) + 0.06 * np.sin(xs * 0.71 + (0 if big else fr * 0.7))
    top = g0 - (ry + heave) * arc ** 0.8 * lump
    base = g0 + 5.0 * arc
    inside = (np.abs(dx) < 1) & (ys >= top) & (ys <= base)
    t = (ys - top) / np.maximum(1.0, (base - top))
    sh = np.full(t.shape, 3, np.int32)
    sh[(t < 0.26) & (dx < 0.45)] = 4
    sh[t > 0.58] = 2
    sh[dx > 0.70] = 2
    sh[(t > 0.86) | ((dx > 0.86) & (t > 0.4))] = 1
    sh[((xs * 5 + ys * 9) % 13 == 0)] -= 1
    sh[((xs * 3 - ys * 7) % 23 == 0) & (t < 0.5)] += 1
    put(m, inside, DIRT, np.clip(sh, 1, 5))
    m.outline()
    b.blit(m)
    # her spines, and the ground splitting around each of them
    sp = Buf(w, hgt)
    tips = [(-0.56, 5, 5), (-0.30, 9, 6), (-0.04, 13, 8), (0.22, 8, 6), (0.44, 11, 7), (0.66, 4, 4)] if big else [(-0.40, 4, 4), (-0.10, 9, 6), (0.18, 6, 5), (0.44, 3, 4)]
    for k, (ux, th, wd) in enumerate(tips):
        x = int(cx + ux * rx)
        yb = int(g0 - (ry + heave) * (max(0.0, 1 - ux * ux) ** 0.4) * float(lump[0, max(0, min(w - 1, x))])) + 3
        th2 = th + (1 if (fr + k) % 4 == 1 else 0)
        for q in range(3 + th // 3):
            for sgn in (-1, 1):
                xx = x + sgn * (wd // 2 + 1 + q) + ((q + k) % 3 == 0)
                if b.filled(xx, yb + q + 1):
                    b.px(xx, yb + q + 1, DIRT, 0 if q < 2 + th // 3 else 1)
        one = Buf(w, hgt)
        poly(one, [(x - wd / 2.0, yb), (x - 1 - th2 * 0.25, yb - th2), (x + wd / 2.0, yb)], PORTAL, 4)
        poly(one, [(x + 0.5, yb), (x - 1 - th2 * 0.25, yb - th2), (x + wd / 2.0, yb)], PORTAL, 2)
        one.line(x - wd / 2.0, yb, x - 1 - th2 * 0.25, yb - th2, PORTAL, 5)
        one.outline()
        sp.blit(one)
    b.blit(sp)
    # loose earth rolling off
    rnd = random.Random(fr * 3 + (9 if big else 0))
    for k in range(12 if big else 8):
        x = int(cx + (rnd.random() * 2 - 1) * (rx + 4))
        y = int(g0 + 5 * math.sqrt(max(0.0, 1 - ((x - cx) / (rx + 5)) ** 2))) + rnd.randint(0, 2)
        clod(b, x, y, 2 if k % 3 else 1)
    return b


def track():
    """What the mound leaves behind: a ridge of turned earth."""
    b = Buf(18, 12)
    for (x, y, s) in ((3, 6, 2), (5, 4, 3), (8, 5, 3), (11, 4, 2), (13, 7, 2), (7, 8, 2), (10, 8, 1), (5, 8, 1)):
        b.rect(x, y, x + 2, y + 1, DIRT, s)
    b.px(6, 4, DIRT, 4)
    b.px(9, 5, DIRT, 4)
    b.px(12, 4, DIRT, 4)
    b.outline()
    return b


def clod_prop(fr):
    b = Buf(12, 12)
    c = Buf(12, 12)
    shapes = [[(3, 3, 8, 8)], [(2, 4, 9, 7), (4, 3, 7, 8)], [(4, 2, 7, 9), (3, 4, 8, 7)], [(3, 3, 8, 8), (2, 5, 9, 6)]]
    for (x0, y0, x1, y1) in shapes[fr % 4]:
        c.rect(x0, y0, x1, y1, DIRT, 3)
    c.shade_dir()
    c.px(4 + fr % 2, 4, DIRT, 5)
    c.px(7, 7 - fr % 2, DIRT, 1)
    c.outline()
    b.blit(c)
    return b


def splash(fr):
    """Mud thrown up: where a clod lands, where a piglet comes out."""
    b = Buf(36, 28)
    g0 = 23
    cx = 18
    r = [5, 9, 13, 15][fr]
    hgt = [6, 12, 10, 4][fr]
    m = Buf(36, 28)
    # the crown
    n = 7
    for k in range(n):
        a2 = -math.pi * (0.1 + 0.8 * k / (n - 1))
        x1, y1 = cx + math.cos(a2) * r, g0 + math.sin(a2) * hgt
        x0, y0 = cx + math.cos(a2) * r * 0.45, g0 - 1
        if fr < 3:
            m.line(x0, y0, x1, y1, DIRT, 3, width=2)
            m.px(x1, y1 - 1, DIRT, 4)
        else:
            m.rect(x1, g0 - 2 - (k % 2), x1 + 1, g0 - 1, DIRT, 3)
    # the pool it leaves
    m.ellipse(cx, g0, r * 0.9, 2.2, DIRT, 2)
    m.hline(cx - int(r * 0.5), cx + int(r * 0.3), g0 - 1, DIRT, 3)
    m.outline()
    b.blit(m)
    # droplets
    for k in range([3, 6, 7, 4][fr]):
        a2 = -math.pi * (0.15 + 0.7 * ((k * 0.37) % 1.0))
        rr = r + 3 + (k % 3) * 2
        b.px(cx + math.cos(a2) * rr, g0 + math.sin(a2) * (hgt + 3 + k % 2), DIRT, 2 + k % 2)
    return b


def remains():
    """Marrow, settled into the mud for the last time. The glass has gone
    dark, and the mud is already closing over her."""
    body = frame('death', 5)
    out = Buf(FW, FH + 10)
    # the wet ground she sank into, spreading wider than she is
    ys, xs = np.mgrid[0:FH + 10, 0:FW]
    dx, dy = (xs - 58) / 64.0, (ys - (GROUND + 1)) / 8.5
    ang = np.arctan2(dy, dx)
    dd = np.hypot(dx, dy)
    r = 1.0 + 0.05 * np.sin(ang * 5 + 1) + 0.04 * np.sin(ang * 11)
    sh = np.full(dd.shape, 2, np.int32)
    sh[dd > r - 0.16] = 3
    sh[(dd < r - 0.3) & (dy < 0.2)] = 1
    sh[((xs * 5 + ys * 7) % 17 == 0)] = 3
    put(out, dd <= r, DIRT, sh)
    out.blit(body)
    # a few lumps in front, a shine on the wet, and a shard lying where it fell
    for (x0, x1, hh, sd) in ((10, 34, 4, 71), (52, 80, 3, 72), (92, 112, 4, 73)):
        mud_rim(out, x0, x1, GROUND + 3, hgt=hh, seed=sd)
    for (x, y, w) in ((22, GROUND + 6, 6), (70, GROUND + 7, 9), (100, GROUND - 1, 4), (40, GROUND + 5, 3)):
        out.hline(x, x + w, y, DIRT, 4)
    shd = Buf(FW, FH + 10)
    poly(shd, [(18, GROUND + 6), (30, GROUND + 3), (31, GROUND + 6), (20, GROUND + 8)], PORTAL, 2)
    shd.line(18, GROUND + 6, 30, GROUND + 3, PORTAL, 3)
    shd.outline()
    out.blit(shd)
    return out


def build(pack):
    pack.ground = 'arena'
    pack.boss('brood_sow', sow_frame, SOW_ANIMS, FW, FH, (CX + 2, GROUND), cols=16)
    pack.enemy('sow_piglet', piglet_frame, PIG_ANIMS, PW, PH, (12, PGROUND + 1))
    pack.prop('brood_sow_wallow', [wallow(i) for i in range(4)], (WAL // 2, WAL // 2), pal=PAL)
    pack.prop('brood_sow_mound', [mound(i) for i in range(4)], (44, 38), pal=PAL)
    pack.prop('brood_sow_sleep', [mound(i, True) for i in range(4)], (60, 52), pal=PAL)
    pack.prop('brood_sow_track', track(), (9, 7), pal=PAL)
    pack.prop('brood_sow_clod', [clod_prop(i) for i in range(4)], (6, 6), pal=PAL)
    pack.prop('brood_sow_splash', [splash(i) for i in range(4)], (18, 23), pal=PAL)
    pack.prop('brood_sow_fence', [fence(0), fence(1)], (20, 24), pal=PAL)
    pack.prop('brood_sow_fence_bits', fence_bits(), (22, 12), pal=PAL)
    pack.prop('brood_sow_trough', trough(), (20, 18), pal=PAL)
    pack.prop('brood_sow_mud_a', mud_patch(1), (20, 12), pal=PAL)
    pack.prop('brood_sow_mud_b', mud_patch(2, 52, 30), (26, 15), pal=PAL)
    pack.prop('brood_sow_mud_c', mud_patch(5, 30, 18), (15, 9), pal=PAL)
    pack.prop('brood_sow_remains', remains(), (CX + 2, GROUND), pal=PAL)
