"""The Millpond Leech, What the Wheel Brought Up (floor 6, Millpond).

A barrel-thick leech, slick black-green over a pale belly, with a ring mouth
of rootglass teeth and the broken paddles of the mill wheel lodged along its
back. It is drawn from the side (the game mirrors it) by one rig: a tube
along a spine curve. A leech has no bones, so the tube keeps its volume: it
goes long and thin when it lunges and short and fat when it rears, and its
rings travel along it when it breathes or swallows. Every frame is a spine
(a few control points), a mouth, and a handful of pose numbers fed to
`leech()`.

  bosses   leech               the leech (160 x 104)
  enemies  leechling           its spawn: a finger-long leech that loops along the ground
  props    leech_pond          a millpond: still dark water in a stone kerb (4 frames)
           leech_flood_1..3    the same pond over its banks, in three sizes
           leech_ripple        rings spreading from underneath (6 frames)
           leech_shadow        the shape of it under the surface (3 frames)
           leech_splash        water thrown up where it goes through the surface (5 frames)
           leech_wade          the ring round the legs of anyone standing in water (3 frames)
           leech_lily          lily pads (3 kinds)
           leech_slime_0..1    what it leaves on the ground behind a lunge (flat)
           leech_gust          a streak of air on its way into the mouth (3 frames)
           leech_wheel         the mill wheel, what is left of it
           leech_wall          the mill's wall, with the axle still in it
           leech_stone_flat    a millstone lying in the yard
           leech_stone_up      a millstone leaning on its block
           leech_sacks         meal sacks, long spoiled
           leech_reeds_0..1    reeds and bulrushes
           leech_post          a mooring post
           leech_boards        duckboards (flat)
           leech_remains       what is left of it afterwards
"""
import math, random
import numpy as np
from PIL import Image, ImageDraw
from core import *
from enemies import ghost

FW, FH = 160, 104
GROUND = 94
OX = 78
L0 = 104.0               # the body's length at rest
BELLY = ACCENT
WATER, DEEP = BLUE, DENIM

PAL = build_palette({
    SKIN: '#3d5548',     # slick black-green hide
    BELLY: '#cbc39c',    # the pale underside
    LIP: '#8f4a60',      # mouth flesh, and the wounds round the paddles
    BRASS: '#b08a3c',    # the dull stripe down each flank
    WOOD: '#84705a',     # mill timber, grey with water
    STEEL: '#6d727c',    # strap iron
    RUST: '#8c4f30',
    GRASS: '#5c7a4a',    # moss, duckweed, reeds
    STRAW: '#b5a26a',    # dead reed, sacking
    WATER: '#4d7478',    # pond water: slate with a little green in it
    DEEP: '#2f4d57',
    STONE: '#7f837c',
    DIRT: '#65553f',     # wet earth
    BONE: '#d9d2b8',
    OLIVE: '#97a24a',    # its slime
    LEATHER: '#6a4a34',  # bulrush heads
})

LIGHT3 = (-0.50, -0.74, 0.45)


# --------------------------------------------------------------- small tools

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


def dots(b, pts, ramp, shade):
    for (x, y) in pts:
        b.px(x, y, ramp, shade)


def hsh(n, salt=0):
    """A small stable hash, for texture that must not shimmer between frames."""
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def smooth(pts, per=0.5):
    """A Catmull-Rom curve through the points, resampled every `per` pixels."""
    P = [pts[0]] + list(pts) + [pts[-1]]
    dense = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(24):
            t = k / 24.0
            t2, t3 = t * t, t * t * t
            x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3)
            y = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)
            dense.append((x, y))
    dense.append(pts[-1])
    # arc length
    acc = [0.0]
    for a, b in zip(dense[:-1], dense[1:]):
        acc.append(acc[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    total = acc[-1] or 1.0
    n = max(2, int(total / per))
    out = []
    j = 0
    for i in range(n + 1):
        s = total * i / n
        while j < len(acc) - 2 and acc[j + 1] < s:
            j += 1
        seg = acc[j + 1] - acc[j] or 1.0
        f = (s - acc[j]) / seg
        out.append((dense[j][0] + (dense[j + 1][0] - dense[j][0]) * f, dense[j][1] + (dense[j + 1][1] - dense[j][1]) * f))
    return out, total


# --------------------------------------------------------------- the rig

def radius0(t):
    """How thick it is along its length, tail (0) to head (1), at rest."""
    # a sucker pad at the tail, the barrel a little behind the middle, a thick neck
    keys = [(0.0, 7.0), (0.03, 9.6), (0.075, 8.8), (0.18, 12.4), (0.32, 15.6), (0.46, 16.8), (0.60, 16.4), (0.74, 14.6),
            (0.86, 12.8), (0.94, 11.8), (1.0, 11.4)]
    for (a, ra), (b, rb) in zip(keys[:-1], keys[1:]):
        if t <= b:
            f = (t - a) / (b - a)
            f = f * f * (3 - 2 * f)
            return ra + (rb - ra) * f
    return keys[-1][1]


RW = 36.0        # the radius of the wheel the pieces on its back came from

# the two pieces of wheel in its back: where along the body, the arc of rim (radians
# either side of straight up), and the boards on it (angle, length, width, how it broke)
WHEEL = [
    dict(t=0.385, a0=-0.52, a1=0.40, boards=[(-0.40, 11, 9, 2), (-0.03, 17, 10, 0), (0.33, 9, 9, 3)], spoke=-0.20),
    dict(t=0.675, a0=-0.30, a1=0.30, boards=[(-0.18, 13, 9, 1), (0.21, 7, 8, 3)], spoke=0.02),
]


def wheel_board(w, h, at, phi, ln, wd, kind, dark=0):
    """One paddle board (a float) of the wheel, standing out from the rim at
    angle `phi`. `at(phi, radius)` places a point on the wheel."""
    hw = wd / 2.0 / RW
    r0, r1 = RW - 2.5, RW + 1.5 + ln
    tops = [[(-1.0, 1.0), (1.0, 1.0)],                                  # sawn square: this one is whole
            [(-1.0, 1.0), (0.05, 1.0), (0.25, 0.74), (1.0, 0.66)],      # a corner gone
            [(-1.0, 0.70), (-0.15, 0.78), (0.05, 1.0), (1.0, 1.0)],
            [(-1.0, 0.80), (-0.4, 1.0), (0.2, 0.66), (1.0, 0.86)]][kind % 4]   # snapped across
    pts = [at(phi - hw, r0)] + [at(phi + hw * v, r0 + (r1 - r0) * k) for (v, k) in tops] + [at(phi + hw, r0)]
    bd = Buf(w, h)
    m = poly(bd, pts, WOOD, 3 - dark)
    C = at(0.0, 0.0)
    up = at(0.0, 1.0)
    nr = (up[0] - C[0], up[1] - C[1])
    tg = (-nr[1], nr[0])
    ys_, xs_ = np.nonzero(m)
    for (y, x) in zip(ys_, xs_):
        rel = ((x - C[0]) * tg[0] + (y - C[1]) * tg[1], (x - C[0]) * nr[0] + (y - C[1]) * nr[1])
        v = ((math.atan2(rel[0], rel[1]) - phi + math.pi) % math.tau - math.pi) / hw
        rr = math.hypot(*rel)
        # lit from the upper left, whichever way the board happens to point
        px_, py_ = (x - at(phi, rr)[0]), (y - at(phi, rr)[1])
        lit = px_ * LIGHT3[0] + py_ * LIGHT3[1]
        s = 3
        if lit > wd * 0.20:
            s = 4
        elif lit < -wd * 0.22:
            s = 2
        if abs(v - 0.08) < 0.14 and int(rr * 0.5) % 4 != 0:
            s = 2                                    # the join between its two planks
        bd.px(x, y, WOOD, max(1, s - dark))
    # strap iron across it, and weed in the wet end
    for v in np.arange(-0.95, 0.96, 0.08):
        q = at(phi + hw * v, r0 + (r1 - r0) * (0.56 if kind % 2 else 0.44))
        if bd.filled(int(round(q[0])), int(round(q[1]))):
            bd.px(q[0], q[1], STEEL if kind % 3 else RUST, max(1, (3 if v < 0 else 2) - dark))
    for k in range(3):
        q = at(phi + hw * (0.6 - 0.6 * k), r0 + 4.5 + (k * 3) % 4)
        if bd.filled(int(round(q[0])), int(round(q[1]))):
            bd.px(q[0], q[1], GRASS, max(1, 3 - dark))
    bd.outline()
    return bd


def wheel_rim(w, h, at, a0, a1, dark=0, tyre=True, bolts=()):
    """An arc of the rim: two thicknesses of felloe with the iron tyre on the outside."""
    rim = Buf(w, h)
    steps = int((a1 - a0) * RW * 3) + 2
    for k in range(steps + 1):
        phi = a0 + (a1 - a0) * k / steps
        for (rad, ramp, s) in ((RW - 2.0, WOOD, 2), (RW - 1.0, WOOD, 3), (RW, WOOD, 4), (RW + 1.0, STEEL, 2), (RW + 1.7, STEEL, 4)):
            if rad > RW and (not tyre or k < 3 or k > steps - 4):
                continue                                 # the tyre is torn back from each broken end
            q = at(phi, rad)
            p0 = at(phi, RW)
            # the rim is a hoop: its lit side is whichever faces up and left
            lit = (q[0] - at(phi, 0.0)[0]) * LIGHT3[0] + (q[1] - at(phi, 0.0)[1]) * LIGHT3[1]
            ss = s
            if ramp == WOOD and lit < -RW * 0.45:
                ss = max(1, s - 1)
            rim.px(q[0], q[1], ramp, max(1, ss - dark))
    for phi in bolts:
        # a bolt head where each board is fixed, rust running from it
        q = at(phi - 0.02, RW - 0.5)
        rim.px(q[0], q[1], STEEL, 5 - dark)
        q = at(phi + 0.02, RW - 2.0)
        rim.px(q[0], q[1], RUST, 3 - dark)
    rim.outline()
    return rim


def wheel_piece(b, spec, S, tg, nr, r, dark=0, sag=0.0, clip=None):
    """A broken arc of the mill wheel's rim with its paddle boards still on
    it, standing in the back by a stub of spoke. Rigid: it turns with the
    body under it but does not bend."""
    one = Buf(b.w, b.h)
    ca, sa = math.cos(sag), math.sin(sag)
    nr = (nr[0] * ca - nr[1] * sa, nr[0] * sa + nr[1] * ca)
    tg = (tg[0] * ca - tg[1] * sa, tg[0] * sa + tg[1] * ca)
    C = (S[0] + nr[0] * (r + 3.5 - RW), S[1] + nr[1] * (r + 3.5 - RW))

    def at(phi, rad):
        return (C[0] + (nr[0] * math.cos(phi) + tg[0] * math.sin(phi)) * rad, C[1] + (nr[1] * math.cos(phi) + tg[1] * math.sin(phi)) * rad)

    # the spoke that went in
    sp = spec['spoke']
    st = Buf(b.w, b.h)
    poly(st, [at(sp - 0.05, RW - 11), at(sp - 0.05, RW - 1), at(sp + 0.05, RW - 1), at(sp + 0.05, RW - 11)], WOOD, 2 - dark)
    st.outline()
    one.blit(st)
    for (phi, ln, wd, kind) in spec['boards']:
        one.blit(wheel_board(b.w, b.h, at, phi, ln, wd, kind, dark))
    one.blit(wheel_rim(b.w, b.h, at, spec['a0'], spec['a1'], dark, bolts=[q[0] for q in spec['boards']]))
    if clip is not None:
        one.ramp[clip:, :] = EMPTY
    b.blit(one)



def default_pose():
    return dict(mouth=1.0, flare=0.0, wave=0.0, phase=0.0, waves=2.2, swell=1.0, roll=0.0, teeth=5, eye=True,
                water=None, wheel=True, lost=(), sag=0.0, split=None, head_bulge=0.0, extra=None,
                under=None, gulp=None, throat=0.0, dim=False, slack=0.0, turn=0.50)


def leech(ctrl, **kw):
    """Draw the leech along a spine. `ctrl` is a list of (x, lift) from the
    tail to the head: x from the ground point, lift how far its underside is
    off the ground there (0 where it lies). Its thickness is added on top, so
    a body lying flat is a row of zeros."""
    p = default_pose()
    p.update(kw)
    b = Buf(FW, FH)

    # ---- the spine: twice, because how fat it is depends on how long it has stretched
    base, total = smooth([(float(x), float(lf)) for (x, lf) in ctrl])
    rs = 1.0
    for _ in range(3):
        n = len(base)
        ts = np.linspace(0, 1, n)
        rad = np.array([radius0(t) for t in ts]) * rs
        sx = np.array([OX + q[0] for q in base])
        sy = np.array([GROUND - q[1] for q in base]) - rad + 0.5
        seg = np.hypot(np.diff(sx), np.diff(sy))
        total = float(seg.sum())
        rs = max(0.80, min(1.24, math.sqrt(L0 / max(40.0, total)))) * p['swell']
    arcs = np.concatenate([[0.0], np.cumsum(seg)])
    ker = np.ones(13) / 13.0
    tx = np.convolve(np.pad(np.gradient(sx), 6, mode='edge'), ker, mode='valid')
    ty = np.convolve(np.pad(np.gradient(sy), 6, mode='edge'), ker, mode='valid')
    tl = np.hypot(tx, ty) + 1e-6
    tx, ty = tx / tl, ty / tl
    # the back is on the left of the way it is heading (up, when it lies facing right)
    nx, ny = ty, -tx
    if p['wave']:
        rad = rad * (1 + p['wave'] * np.sin(math.tau * (p['waves'] * ts - p['phase'])) * np.clip(ts * 6, 0, 1) * np.clip((1 - ts) * 8, 0, 1))
    if p['gulp'] is not None:
        # something going down: one lump travelling from the head toward the tail
        rad = rad * (1 + 0.30 * np.exp(-((ts - p['gulp']) / 0.065) ** 2))
    if p['slack']:
        # emptied: the skin lies in folds
        rad = rad * (1 + p['slack'] * (0.6 * np.sin(arcs * 0.52 + 1.0) + 0.4 * np.sin(arcs * 1.13)))
    if p['head_bulge']:
        rad = rad * (1 + p['head_bulge'] * np.exp(-((ts - 0.86) / 0.10) ** 2))
    m = p['mouth']
    if m > 0 or p['flare']:
        # the lip flares into a trumpet as the mouth opens
        rad = rad + (1.5 * m + p['flare']) * np.clip((ts - 0.90) / 0.10, 0, 1) ** 2

    roll = p['roll']
    rolls = np.array([roll(t) for t in ts]) if callable(roll) else np.full(n, float(roll))
    ys, xs = np.mgrid[0:FH, 0:FW]
    hv_fn = np.vectorize(lambda c: hsh(c, 3) % 11)

    def tube(i0, i1):
        """Rasterise spine samples i0..i1 as one piece."""
        part = Buf(FW, FH)
        best = np.full((FH, FW), 9.0)
        bi = np.zeros((FH, FW), np.int32)
        for i in range(i0, i1 + 1, 1):
            dx, dy = (xs - sx[i]) / rad[i], (ys - sy[i]) / rad[i]
            d = dx * dx + dy * dy
            mk = d < best
            best[mk] = d[mk]
            bi[mk] = i
        inside = best <= 1.0
        # across the tube: +1 on the back, -1 on the belly
        v = ((xs - sx[bi]) * nx[bi] + (ys - sy[bi]) * ny[bi]) / rad[bi]
        v = np.clip(v, -1, 1)
        w = np.sqrt(np.maximum(0, 1 - v * v))
        lit = nx[bi] * v * LIGHT3[0] + ny[bi] * v * LIGHT3[1] + w * LIGHT3[2]
        t = ts[bi]
        arc = arcs[bi]
        # a wet black hide: mostly dark, one band of shine along the top, hard speculars in it
        sh = np.full(lit.shape, 2, np.int32)
        sh[lit > 0.66] = 3
        sh[lit > 0.845] = 4
        sh[lit < 0.26] = 1
        # the rings of its body: a darker line every few pixels, which also breaks the shine into wet dashes
        ring = (np.floor(arc / 4.6).astype(np.int64) != np.floor((arc + 1.0) / 4.6).astype(np.int64))
        sh[ring & (sh >= 3)] -= 1
        cell = (np.floor(arc / 4.6).astype(np.int64) * 31 + np.floor((v + 1) * 5).astype(np.int64))
        hv = hv_fn(cell)
        sh[(hv <= 2) & (sh == 4) & ~ring] = 5                 # the wet catching the light
        spot = hv_fn(np.round(arc).astype(np.int64) * 53 + np.round(v * 9).astype(np.int64))
        sh[(spot == 0) & (sh == 2)] = 1                       # mottling
        sh[(spot == 1) & (sh == 3)] = 2
        if p['dim']:
            sh[sh > 3] = 3
        put(part, inside, SKIN, np.clip(sh, 1, 5))
        # the pale belly: a sliver when it lies flat, half of it when it stands up
        # (rolled over, the belly comes round the near side and up to the top)
        steep = np.abs(ty[bi])
        alpha = np.degrees(np.arcsin(v))
        upper = np.degrees(np.arcsin(-0.60 + 0.56 * steep)) + rolls[bi]
        lower = upper - 128.0
        belly = inside & (alpha < upper) & (alpha > lower)
        bsh = np.full(lit.shape, 3, np.int32)
        bsh[lit > 0.40] = 4
        bsh[lit > 0.80] = 5
        bsh[lit < -0.30] = 2
        bsh[lit < -0.66] = 1
        bsh[ring & (bsh >= 3)] -= 1
        if p['slack']:
            bsh[ring] -= 1
            bsh[(np.floor(arc / 4.6).astype(np.int64) % 3 == 0) & (bsh >= 4)] -= 1
        put(part, belly, BELLY, np.clip(bsh, 1, 5))
        # the stripe down the flank, in dashes between the rings
        edge = ((alpha >= upper) & (alpha < upper + 5.0 + 4.0 * (np.abs(alpha) > 50))) | ((alpha <= lower) & (alpha > lower - 6.0))
        stripe = inside & edge & ~ring & (t > 0.10) & (t < 0.92) & (np.floor(arc / 4.6).astype(np.int64) % 4 != 0)
        put(part, stripe, BRASS, 2)
        return part

    def spine_at(t):
        i = int(round(max(0.0, min(1.0, t)) * (n - 1)))
        return i, (sx[i], sy[i]), (tx[i], ty[i]), (nx[i], ny[i]), rad[i]

    def draw_wheel(clip=None):
        if not p['wheel']:
            return
        for k, spec in enumerate(WHEEL):
            if k in p['lost']:
                continue
            i, c, tg, nr, r = spine_at(spec['t'])
            if rolls[i] > 75:
                continue                                 # rolled under it
            wheel_piece(b, spec, c, tg, nr, r - rolls[i] * 0.05, dark=1 if k == 1 else 0, sag=p['sag'] * (1 if k else -1), clip=clip)

    if p['under']:
        p['under'](b)

    # ---- the body, in one piece or two (so a coil can cross itself)
    cuts = [0, n - 1] if p['split'] is None else [0, int(p['split'] * (n - 1)), n - 1]
    for a, c in zip(cuts[:-1], cuts[1:]):
        part = tube(max(0, a - 2), c)
        part.outline()
        b.blit(part)

    # ---- the wheel in its back, and the wounds it stands in
    if True:
        draw_wheel()
        for k, spec in enumerate(WHEEL):
            i, c, tg, nr, r = spine_at(spec['t'])
            if rolls[i] > 75:
                continue
            C = (c[0] + nr[0] * (r + 4.5 - RW), c[1] + nr[1] * (r + 4.5 - RW))
            phi = spec['spoke']
            q = (C[0] + (nr[0] * math.cos(phi) + tg[0] * math.sin(phi)) * (RW - 7.5), C[1] + (nr[1] * math.cos(phi) + tg[1] * math.sin(phi)) * (RW - 7.5))
            if k in p['lost'] or not p['wheel']:
                # a piece that has come away leaves the hole
                if k in p['lost']:
                    dots(b, [(q[0] - 1, q[1]), (q[0], q[1]), (q[0] + 1, q[1])], LIP, 2)
                    b.px(q[0], q[1] + 1, LIP, 1)
                continue
            # proud flesh round the spoke, and rootglass starting in it
            for (dx, s_) in ((-3, 3), (-2, 3), (2, 2), (3, 2)):
                qq = (q[0] + tg[0] * dx, q[1] + tg[1] * dx)
                if b.filled(int(round(qq[0])), int(round(qq[1]))):
                    b.px(qq[0], qq[1], LIP, s_)
            g = (q[0] - tg[0] * 5 + nr[0] * 1, q[1] - tg[1] * 5 + nr[1] * 1)
            b.px(g[0], g[1], PORTAL, 2 if p['dim'] else 5)
            b.px(g[0] + nr[0], g[1] + nr[1], PORTAL, 2 if p['dim'] else 4)

    # ---- the tail: the sucker it holds on by
    ti, tc, tt, tn, tr = spine_at(0.0)
    if b.filled(int(round(tc[0])), int(round(tc[1]))) and p['water'] is None:
        q = (tc[0] - tt[0] * (tr - 1.2), tc[1] - tt[1] * (tr - 1.2))
        for k in (-3, -2, -1, 0, 1, 2, 3):
            qq = (q[0] + tn[0] * k + tt[0] * abs(k) * 0.5, q[1] + tn[1] * k + tt[1] * abs(k) * 0.5)
            if b.filled(int(round(qq[0])), int(round(qq[1]))):
                b.px(qq[0], qq[1], LIP, 1 if k == 0 else 2)

    # ---- the head: eye spots, and the ring mouth
    hi, hc, ht, hn, hr = spine_at(1.0)
    if p['eye']:
        for k, tt in enumerate((0.89, 0.925, 0.96)):
            i, c, tg, nr, r = spine_at(tt)
            ae = 30.0 - rolls[i]
            if ae < -80:
                continue
            s = math.sin(math.radians(ae)) / 0.5
            q = (c[0] + nr[0] * s * r * 0.50, c[1] + nr[1] * s * r * 0.50)
            if b.filled(int(round(q[0])), int(round(q[1]))):
                b.px(q[0] - nr[0], q[1] - nr[1], SKIN, 1)
                b.px(q[0], q[1], PORTAL, (2 if p['dim'] else 5) if k != 1 else (1 if p['dim'] else 4))
    md = Buf(FW, FH)
    R = hr * (0.70 + 0.17 * m) if m > 0 else 0.0
    if m <= 0:
        # shut: a pucker at the end of the snout
        q = (hc[0] + ht[0] * (hr - 1.0), hc[1] + ht[1] * (hr - 1.0))
        for k in (-3, -2, -1, 0, 1, 2, 3):
            b.px(q[0] + hn[0] * k * 1.0 - ht[0] * abs(k) * 0.7, q[1] + hn[1] * k - ht[1] * abs(k) * 0.7, LIP, 2 if k else 1)
        b.px(q[0] - ht[0] * 2.4 + hn[0] * 4.2, q[1] - ht[1] * 2.4 + hn[1] * 4.2, LIP, 3)
    else:
        kx = p['turn']                 # how far the ring is turned toward us
        cx, cy = hc[0] + ht[0] * (hr * 0.50), hc[1] + ht[1] * (hr * 0.50)
        ax, ay = hn[0] * R, hn[1] * R                   # across the mouth
        bx_, by_ = ht[0] * R * kx, ht[1] * R * kx       # along the way it faces, squashed
        det = ax * by_ - ay * bx_ or 1e-6
        u = ((xs - cx) * by_ - (ys - cy) * bx_) / det
        w = (-(xs - cx) * ay + (ys - cy) * ax) / det
        rr = np.hypot(u, w)
        lipm = rr <= 1.0
        lsh = np.full(rr.shape, 3, np.int32)
        ll = (xs - cx) * -0.5 + (ys - cy) * -0.8
        lsh[ll > R * 0.35] = 4
        lsh[ll < -R * 0.40] = 2
        put(md, lipm, LIP, lsh)
        put(md, rr <= 0.80, LIP, 1)
        put(md, rr <= 0.56, INK, 1)                     # the gullet
        if m >= 2.5:
            # all the way open there is a second ring further down, and the dark behind it
            th = p['throat']
            put(md, (rr <= 0.46 - 0.07 * th) & (rr > 0.34 - 0.07 * th), LIP, 2)
            put(md, rr <= 0.20 - 0.04 * th, INK, 0)
        # the teeth: rootglass, pointing in
        nt = 9 if R < 12.5 else 12
        tcol = p['teeth']
        for j in range(nt):
            a0 = math.tau * (j + 0.5) / nt
            for q in np.arange(0.86, 0.50, -0.03):
                wd = (q - 0.48) * 0.40
                for da in np.arange(-wd, wd + 0.001, 0.04):
                    px_ = cx + ax * math.cos(a0 + da) * q + bx_ * math.sin(a0 + da) * q
                    py_ = cy + ay * math.cos(a0 + da) * q + by_ * math.sin(a0 + da) * q
                    s_ = tcol if da < 0 else max(1, tcol - 2)
                    md.px(px_, py_, PORTAL, s_)
            if not p['dim'] and j % 3 == 0:
                px_ = cx + ax * math.cos(a0) * 0.56 + bx_ * math.sin(a0) * 0.56
                py_ = cy + ay * math.cos(a0) * 0.56 + by_ * math.sin(a0) * 0.56
                md.px(px_, py_, EYEWHITE, 5)
        md.outline()
        b.blit(md)

    # ---- standing in water: cut at the surface and ring it with foam
    if p['water'] is not None:
        x0, x1 = p['water']
        cut = np.zeros((FH, FW), bool)
        cut[GROUND + 1:, max(0, OX + x0):min(FW, OX + x1 + 1)] = True
        cut[GROUND - 1:, max(0, OX + x0):min(FW, OX + x1 + 1)] |= (b.shade[GROUND - 1:, max(0, OX + x0):min(FW, OX + x1 + 1)] == 0)
        b.ramp[cut] = EMPTY
        cols = [x for x in range(max(0, OX + x0), min(FW, OX + x1 + 1)) if b.ramp[GROUND - 2:GROUND + 1, x].min() != EMPTY]
        if cols:
            foam(b, min(cols) - 4, max(cols) + 4, GROUND, hsh(len(cols), 7))
    if p['extra']:
        p['extra'](b)
    return b


def foam(b, x0, x1, y, seed=0):
    """The ring of broken water round something standing in the pond."""
    f = Buf(b.w, b.h)
    cx, rx = (x0 + x1) / 2.0, (x1 - x0) / 2.0
    for x in range(int(x0), int(x1) + 1):
        dx = (x - cx) / max(1.0, rx)
        k = math.sqrt(max(0.0, 1 - dx * dx))
        top = y - (1 if k > 0.5 and hsh(x, seed) % 3 else 0)
        bot = y + int(round(2.4 * k))
        for yy in range(top, bot + 1):
            s = 4
            if yy == top:
                s = 5
            if yy == bot:
                s = 3
            f.px(x, yy, WATER, s)
        if hsh(x, seed + 1) % 4 == 0 and k > 0.3:
            f.px(x, top, EYEWHITE, 5)
    f.outline(shade=1)
    b.blit(f)


def drops(b, pts, big=()):
    """Water in the air."""
    for k, (x, y) in enumerate(pts):
        b.px(x, y, WATER, 5)
        if k in big:
            b.px(x + 1, y, WATER, 4)
            b.px(x, y + 1, WATER, 3)
            b.px(x, y - 1, EYEWHITE, 5)


def burst(cx, cy, r, n, seed, up=1.0):
    rnd = random.Random(seed)
    out = []
    for k in range(n):
        ang = -math.pi * (0.08 + 0.84 * (k + rnd.random() * 0.6) / n)
        rr = r * (0.55 + rnd.random() * 0.55)
        out.append((cx + math.cos(ang) * rr * 1.2, cy + math.sin(ang) * rr * up))
    return out


# --------------------------------------------------------------- the animations

def puddle(b, cx, rx, ry, seed=0):
    """Pond water run out onto the ground."""
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    dx, dy = (xs - cx) / rx, (ys - (GROUND + 1)) / ry
    ang = np.arctan2(dy, dx)
    dd = np.hypot(dx, dy)
    r = 1.0 + 0.07 * np.sin(ang * 5 + seed) + 0.05 * np.sin(ang * 9 + seed * 2)
    sh = np.full(dd.shape, 2, np.int32)
    sh[dd > r - 0.22] = 1
    sh[(dd < r - 0.45) & (dy < 0.0) & ((xs + seed) % 7 < 3)] = 3
    put(b, dd <= r, DEEP, sh)


def frame(anim, i):
    WET = (-90, 90)
    if anim == 'idle':
        # lying on the bank with its front end up, tasting the air; the rings of its body travelling
        hh = [0, 2, 4, 2][i]
        hx = [0, 1, 2, 1][i]
        return leech([(-54, 0), (-38, 0), (-12, 0), (12, 0), (30, 3), (42, 9 + hh * 0.8), (52 - hx, 12 + hh)], wave=0.05, phase=i / 4.0, mouth=[1.0, 1.0, 1.25, 1.1][i])
    if anim == 'crawl':
        # the way a leech walks: plant the head, draw the tail up into a loop, plant the tail, throw the head forward
        ctrl = [[(-58, 0), (-30, 0), (0, 0), (30, 0), (58, 0)],
                [(-30, 0), (-18, 9), (-2, 17), (14, 10), (30, 1), (44, 0)],
                [(-22, 0), (-17, 18), (-2, 33), (13, 34), (26, 18), (30, 0)],
                [(-34, 0), (-22, 6), (-4, 19), (16, 27), (34, 25), (45, 18)],
                [(-46, 0), (-28, 1), (-6, 6), (18, 8), (40, 7), (56, 3)]][i]
        return leech(ctrl, mouth=[1, 0.6, 0.4, 1.4, 1.2][i], wave=0.03, phase=i / 5.0)
    if anim == 'surface':
        # up through the surface: the crown of the head, then the neck, then all of it standing
        ctrl = [[(0, -78), (0, -44), (0, -15)],
                [(-3, -70), (-3, -36), (-1, -6), (3, 10)],
                [(-6, -52), (-6, -22), (-5, 8), (2, 30), (14, 40)],
                [(-8, -44), (-8, -12), (-7, 14), (0, 34), (13, 44), (27, 40), (36, 28)]][i]

        def ex(b, i=i):
            drops(b, burst(OX + [0, 0, 2, 6][i], GROUND - [6, 16, 28, 34][i], [16, 26, 36, 40][i], [6, 9, 11, 7][i], 20 + i, up=1.1), big=(1, 4, 7))
        return leech(ctrl, mouth=[0, 1.2, 2.0, 2.2][i], water=WET, extra=ex, turn=0.5)
    if anim in ('rear_w', 'rear'):
        # reared to strike: a fat arc, the head drawn back over it
        k = [0, 1, 2, 1][i]
        if anim == 'rear_w':
            ctrl = [(-8, -44), (-8, -12), (-7 - k * 0.5, 14), (-1 - k, 34 + k), (12 - k, 44 + k), (26 - k * 1.5, 41 + k), (35 - k * 2, 29 + k)]
            return leech(ctrl, mouth=2.2 + 0.2 * k, water=WET, wave=0.04, phase=i / 4.0, head_bulge=0.04 * k,
                         extra=lambda b, i=i: drops(b, [(OX - 20 + i * 2, GROUND - 30 + i * 8), (OX + 18, GROUND - 14 + i * 4), (OX + 30 - i, GROUND - 8 + i * 2)]))
        ctrl = [(-52, 0), (-34, 0), (-16, 1), (-3 - k * 0.5, 13), (2 - k, 31 + k), (13 - k, 42 + k), (27 - k * 1.5, 39 + k), (36 - k * 2, 27 + k)]
        return leech(ctrl, mouth=2.2 + 0.2 * k, wave=0.04, phase=i / 4.0, head_bulge=0.04 * k)
    if anim == 'lunge':
        # thrown out flat along the ground, long and thin, mouth first
        ctrl = [(-68, [4, 9, 6][i]), (-40, [8, 6, 9][i]), (-8, [6, 9, 6][i]), (24, [9, 7, 8][i]), (52, 9), (67, 9)]

        def ex(b, i=i):
            drops(b, [(OX - 60 - i * 5, GROUND - 22 + i * 3), (OX - 44 - i * 6, GROUND - 4), (OX - 26 - i * 7, GROUND - 26 + i * 2),
                      (OX - 72, GROUND - 2 - i * 3), (OX - 10 - i * 8, GROUND - 1)], big=(0, 2))
        return leech(ctrl, mouth=3.0, flare=1.0, wave=0.05, phase=i / 3.0, extra=ex, turn=0.42)
    if anim == 'latch':
        # fastened on, and drinking: each swallow travels down it
        k = [0, 1, 0, -1][i]
        return leech([(-52, 0), (-30, 0), (-8, 0), (14, 1), (32, 6 + k * 0.5), (46, 9 + k), (55, 8 + k)], mouth=1.0, flare=1.6, gulp=[0.84, 0.66, 0.48, 0.30][i],
                     head_bulge=[0.10, 0.0, 0.06, 0.0][i], turn=0.34)
    if anim == 'gape':
        ctrl = [[(-54, 0), (-34, 0), (-10, 0), (12, 2), (30, 9), (45, 16)],
                [(-52, 0), (-32, 0), (-10, 0), (10, 3), (28, 14), (42, 23)],
                [(-50, 0), (-32, 0), (-11, 0), (9, 5), (25, 18), (39, 27)]][i]
        return leech(ctrl, mouth=[1.7, 2.4, 3.0][i], swell=[1.0, 1.02, 1.05][i], turn=0.54)
    if anim == 'inhale':
        # the mouth as wide as it goes, the throat working, the whole body filling
        k = [0, 1, 2, 1][i]

        def ex(b, i=i):
            # what the air carries in: chaff, water, grit
            for q, (dx, dy) in enumerate(((36, -10), (44, 6), (30, 12), (52, -3), (40, -18))):
                f = ((i + q * 1.3) % 4) / 4.0
                x, y = OX + 62 + dx * (1 - f), GROUND - 40 + dy * (1 - f)
                b.px(x, y, STRAW if q % 2 else WATER, 5)
                if f < 0.5:
                    b.px(x + 1, y, STRAW if q % 2 else WATER, 4)
        return leech([(-50, 0), (-32, 0), (-12, 0), (8, 5), (24, 18 + k * 0.4), (38, 27 + k * 0.5)], mouth=3.3 + 0.12 * k, flare=1.0, throat=k,
                     swell=1.07 + 0.02 * k, wave=0.05, phase=-i / 4.0, waves=1.6, turn=0.58, extra=ex)
    if anim == 'swell':
        # full, and drawing back to throw it up: the head pulled in, the throat packed tight
        k = i
        return leech([(-48, 0), (-30, 0), (-10, 0), (6, 5 + k), (16 - k, 19 + k), (23 - k * 2, 30 + k)], mouth=0.0, head_bulge=0.30 + 0.10 * k,
                     swell=1.10 + 0.02 * k, wave=0.04, phase=k * 0.5, turn=0.5)
    if anim == 'spit':
        ctrl = [[(-48, 0), (-30, 0), (-10, 0), (6, 6), (17, 20), (25, 31)],
                [(-54, 0), (-34, 0), (-10, 0), (14, 2), (38, 9), (57, 13)],
                [(-54, 0), (-34, 0), (-10, 0), (14, 0), (36, 5), (54, 9)],
                [(-54, 0), (-37, 0), (-12, 0), (12, 0), (31, 3), (48, 10)]][i]

        def ex(b, i=i):
            if i in (1, 2):
                for q in range(9):
                    a = -0.5 + q * 0.125
                    rr = [0, 10, 22][i] + (q * 5) % 7
                    x, y = OX + 70 + math.cos(a) * rr, GROUND - 26 + math.sin(a) * rr * 1.4
                    b.px(x, y, BONE if q % 3 == 0 else WOOD if q % 3 == 1 else WATER, 5 if q % 2 else 4)
                    if q % 3 == 1:
                        b.px(x + 1, y, WOOD, 3)
        return leech(ctrl, mouth=[0.5, 2.8, 2.2, 1.2][i], head_bulge=[0.30, 0.0, 0.0, 0.0][i], swell=[1.10, 0.96, 1.0, 1.0][i], extra=ex, turn=0.5)
    if anim == 'choke':
        # on its back, gagging, the pale belly up
        k = [0, 1, 0, -1][i]
        tw = [0, 14, 0, -14][i]
        return leech([(-56, 5 + k), (-46, 0), (-28, 0), (-6, 0), (16, 0), (36, 1), (48, 6 + k * 2), (54, 12 + k * 3)], mouth=[2.2, 2.6, 2.0, 2.4][i],
                     roll=lambda t, tw=tw: 24 + tw * 0.5 + (146 + tw) * min(1.0, max(0.0, (t - 0.30) / 0.42)) ** 1.5,
                     wave=0.09, phase=i / 4.0, waves=3.0, turn=0.5, sag=-0.10 - 0.03 * k,
                     extra=lambda b, i=i: drops(b, [(OX + 66 + i * 2, GROUND - 30 - i * 3), (OX + 70 - i, GROUND - 22 + i * 2), (OX + 60 + i * 3, GROUND - 36 + i)][:1 + i % 3]))
    if anim == 'hit':
        return leech([(-52, 0), (-36, 0), (-16, 0), (2, 2), (17, 11), (27, 23)], mouth=1.5, swell=1.03, turn=0.5)
    if anim == 'dive':
        # over the kerb and down: nose first, the tail last
        if i == 4:
            b = Buf(FW, FH)
            foam(b, OX + 30, OX + 58, GROUND, 3)
            drops(b, burst(OX + 44, GROUND - 4, 22, 8, 44, up=1.2), big=(2, 5))
            return b
        ctrl = [[(-52, 0), (-30, 0), (-8, 2), (12, 15), (28, 25), (42, 21)],
                [(-48, 0), (-26, 2), (-6, 15), (14, 28), (32, 23), (42, 4), (46, -18)],
                [(-24, 2), (-8, 19), (10, 32), (28, 25), (38, 4), (42, -22), (42, -56)],
                [(8, 22), (19, 31), (30, 25), (38, 4), (41, -30), (41, -76)]][i]

        def ex(b, i=i):
            if i >= 1:
                drops(b, burst(OX + 44, GROUND - 6, [0, 18, 26, 30][i], [0, 6, 9, 8][i], 50 + i, up=1.2), big=(1, 4))
        return leech(ctrl, mouth=[1.0, 0.0, 0.0, 0.0][i], water=(26, 90), extra=ex)
    if anim == 'death':
        if i == 0:
            return leech([(-50, 0), (-30, 0), (-10, 3), (4, 20), (10, 40), (20, 50), (33, 47)], mouth=3.2, flare=1.0, throat=1, turn=0.56)
        if i == 1:
            return leech([(-52, 0), (-32, 0), (-10, 1), (8, 12), (23, 27), (38, 31)], mouth=2.6, turn=0.56, sag=0.12)
        sw = [0, 0, 1.0, 0.88, 0.76, 0.66][i]

        def un(b, i=i):
            puddle(b, OX + 2, [0, 0, 38, 54, 66, 74][i], [0, 0, 3.0, 4.5, 5.5, 6.5][i], 3)
            # the wheel comes out of its back as it goes over
            loose_wheel(b, OX - 30 + [0, 0, -6, -2, 0, 0][i], GROUND - [0, 0, 44, 24, 14, 14][i], 0)

        def ex(b, i=i):
            loose_wheel(b, OX + 30 + [0, 0, -8, -2, 0, 0][i], GROUND + [0, 0, -40, -12, 5, 5][i], 1)
            if i >= 4:
                loose_wheel(b, OX - 52, GROUND + 4, 1)
        roll = 168 if i >= 3 else (lambda t: 60 + 108 * min(1.0, max(0.0, (t - 0.1) / 0.5)))
        return leech([(-56, 3 if i == 2 else 0), (-46, 0), (-28, 0), (-6, 0), (16, 0), (38, 0), (53, [5, 2, 0, 0][i - 2])], roll=roll, mouth=[2.2, 1.8, 1.5, 1.3][i - 2],
                     swell=sw, dim=i >= 3, teeth=[5, 3, 2, 2][i - 2], eye=i < 4, wave=[0.08, 0.05, 0.0, 0.0][i - 2], phase=i * 0.3, turn=0.5,
                     slack=[0, 0, 0.0, 0.03, 0.06, 0.08][i], wheel=False, under=un, extra=ex)
    return leech([(-52, 0), (-30, 0), (0, 0), (26, 0), (50, 6)])


ANIMS = [('idle', 4, 5, True), ('crawl', 5, 9, True), ('surface', 4, 10, False), ('rear_w', 4, 9, True), ('rear', 4, 9, True),
         ('lunge', 3, 14, True), ('latch', 4, 7, True), ('gape', 3, 9, False), ('inhale', 4, 10, True), ('swell', 2, 8, True), ('spit', 4, 11, False),
         ('choke', 4, 6, True), ('hit', 1, 6, False), ('dive', 5, 10, False), ('death', 6, 5, False)]



def leech_frame(anim, i):
    return ghost(frame(anim, i).image(PAL), -2, -1, 0.22)


# --------------------------------------------------------------- water

LIGHT = (-0.50, -0.86)
POND_R = 46.0            # the water of a pond, inside its kerb
KERB = 7.0
FLOOD_R = (64.0, 82.0, 100.0)


def see_through(img, alpha, keep=None):
    """Make an image translucent (water you can see the ground through).
    `keep` is a mask of pixels that stay solid."""
    a = np.array(img)
    al = a[..., 3].astype(np.float32) * alpha
    if keep is not None:
        al[keep] = a[..., 3][keep]
    a[..., 3] = al.astype(np.uint8)
    return Image.fromarray(a, 'RGBA')


def pond(fr):
    """A millpond: still, dark water in a kerb of dressed stone. It lies
    flat, so it has no outline. Four frames: the light on it shifts."""
    S = 112
    b = Buf(S, S)
    c = S / 2.0 - 0.5
    ys, xs = np.mgrid[0:S, 0:S]

    def ring(dy_off):
        dx, dy = xs - c, ys - c - dy_off
        return np.hypot(dx, dy), np.arctan2(dy, dx)

    d, ang = ring(0)
    out_lit = np.cos(ang) * LIGHT[0] + np.sin(ang) * LIGHT[1]
    # the water: darkest in the middle where it is deep, the kerb's shadow lying on it at the top left
    water = d <= POND_R + 1
    sh = np.full(d.shape, 2, np.int32)
    sh[d < POND_R - 13 + 2.0 * np.sin(ang * 3 + 0.6)] = 1
    sh[(d > POND_R - 5) & (out_lit < -0.25)] = 3              # the far side shows a little of the bottom
    put(b, water, DEEP, np.clip(sh, 0, 5))
    put(b, water & (d > POND_R - 6.5 - 1.5 * out_lit) & (out_lit > 0.20), DEEP, 0)
    # the sky in it: a few level strokes, not moving much
    for k, (sx, sy, w) in enumerate(((-24, -20, 9), (-30, -12, 5), (-12, -29, 7), (6, -16, 4), (14, 22, 8), (-4, 30, 5), (24, 6, 4), (-20, 12, 3))):
        yy = int(c + sy)
        x0 = int(c + sx + [0, 1, 2, 1][(fr + k) % 4])
        for x in range(x0, x0 + w):
            if water[yy, x] and (x - x0 not in (2,) or w < 6):
                b.px(x, yy, WATER, 3 if k % 3 else 4)
    # duckweed gathered along the lee edge, and the Rootbed showing from underneath
    rnd = random.Random(11)
    for k in range(34):
        a2 = 0.2 + rnd.random() * 1.9
        rr = POND_R - 2 - rnd.random() * 7
        x, y = int(c + math.cos(a2) * rr), int(c + math.sin(a2) * rr)
        b.px(x + (1 if (fr + k) % 4 == 0 else 0), y, GRASS, 3 if k % 3 else 4)
    for (qx, qy) in ((-6, 4), (9, -8), (-15, -6), (3, 16)):
        b.px(c + qx, c + qy + (fr % 2), PORTAL, 1 + (fr + qx) % 2)

    # the kerb: a ring of dressed stones. Its wall shows below its top: inside on the far side, outside on the near.
    N = 28

    def stones(dy_off, face):
        d2, a2 = ring(dy_off)
        m = (d2 > POND_R) & (d2 <= POND_R + KERB)
        idx = np.floor((a2 + math.pi) / math.tau * N + 0.5).astype(np.int64) % N
        frac = ((a2 + math.pi) / math.tau * N + 0.5) % 1.0
        gone = np.isin(idx, (5, 17))                          # two have been pushed in
        m &= ~gone
        if face:
            fs = np.full(d2.shape, 2, np.int32)
            fs[np.sin(a2) < -0.2] = 1                          # the far wall, in its own shadow
            fs[(frac < 0.10)] = 1
            put(b, m, STONE, fs)
            return
        ol = np.cos(a2) * LIGHT[0] + np.sin(a2) * LIGHT[1]
        ts_ = np.full(d2.shape, 3, np.int32)
        hv = np.vectorize(lambda i_: hsh(i_, 9) % 5)(idx)
        ts_[hv == 0] = 4
        ts_[hv == 1] = 2
        ts_[(d2 < POND_R + 1.4) & (ol > 0.0)] = 4              # the worn inner edge catching light
        ts_[(d2 > POND_R + KERB - 1.4) & (ol < 0.0)] = 2
        ts_[(frac < 0.09) | (frac > 0.95)] = 1                 # the joints
        put(b, m, STONE, ts_)
        moss = m & (np.vectorize(lambda i_: hsh(i_, 4) % 3)(idx) == 0) & (d2 > POND_R + 2.5) & (frac > 0.2) & (frac < 0.8)
        put(b, moss, GRASS, 2)
        put(b, moss & (d2 > POND_R + 4.5), GRASS, 3)

    stones(3, True)
    stones(0, False)
    # trodden earth round it
    d3, a3 = ring(3)
    wet = (d3 > POND_R + KERB) & (d3 <= POND_R + KERB + 1.6 + 1.2 * np.sin(a3 * 9)) & (b.ramp == EMPTY)
    put(b, wet, DIRT, 1)
    return b


def flood(stage, fr):
    """The same pond over its banks: shallow water standing in the yard,
    with a hole in the middle where the pond and its kerb show through."""
    R = FLOOD_R[stage]
    S = int(2 * (R + 6))
    b = Buf(S, S)
    c = S / 2.0 - 0.5
    ys, xs = np.mgrid[0:S, 0:S]
    dx, dy = xs - c, ys - c
    d = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)
    edge = R + 2.6 * np.sin(ang * 3 + 1.0 + stage) + 1.8 * np.sin(ang * 7 + 0.4 + stage * 2) + 1.0 * np.sin(ang * 13 + stage)
    hole = np.hypot(dx, dy - 1.5) <= POND_R + KERB + 0.5
    water = (d <= edge) & ~hole
    sh = np.full(d.shape, 2, np.int32)
    sh[d > edge - 2.2] = 3                                    # thin at the edge: lighter
    # the furrows of the yard show through as darker lines
    sh[(ys % 4 == 1) & ((xs + ys * 3) % 23 < 15) & (d < edge - 4)] = 1
    put(b, water, WATER, sh)
    # the wet line it leaves on the ground
    put(b, (d > edge) & (d <= edge + 1.3), DIRT, 1)
    # foam and light along the edge, glints on the flat
    rnd = random.Random(stage * 7 + 1)
    n = int(R * 1.1)
    for k in range(n):
        a2 = math.tau * k / n
        if rnd.random() < 0.55:
            continue
        e = R + 2.6 * math.sin(a2 * 3 + 1.0 + stage) + 1.8 * math.sin(a2 * 7 + 0.4 + stage * 2) + 1.0 * math.sin(a2 * 13 + stage)
        rr = e - 1.0 - ((k + fr) % 3) * 0.8
        b.px(c + math.cos(a2) * rr, c + math.sin(a2) * rr, WATER, 5 if (k + fr) % 2 else 4)
    for k in range(int(R * 0.5)):
        a2 = rnd.random() * math.tau
        rr = POND_R + KERB + 5 + rnd.random() * (R - POND_R - KERB - 12)
        x, y = int(c + math.cos(a2) * rr), int(c + math.sin(a2) * rr * 0.98)
        w = 2 + k % 4
        x += [0, 1, 0, -1][(fr + k) % 4] if k % 2 else 0
        for q in range(w):
            if water[y, min(S - 1, x + q)]:
                b.px(x + q, y, WATER, 4 if k % 3 else 3)
    # the kerb, drowned: a darker ring just outside the hole
    kr = (np.hypot(dx, dy - 2.5) <= POND_R + KERB + 3.0) & water
    put(b, kr, WATER, 1)
    img = b.image(PAL)
    return see_through(img, 0.84)


def ripple(fr, n=6):
    """Rings spreading from one point underneath: something is coming up."""
    S = 84
    b = Buf(S, S)
    c = S / 2.0 - 0.5
    for k in range(3):
        f = ((fr / float(n)) + k / 3.0) % 1.0
        rr = 4 + f * 35
        strong = f < 0.7
        steps = int(rr * 5) + 8
        for q in range(steps):
            a2 = math.tau * q / steps
            # broken more and more as it widens
            gap = (math.sin(a2 * 5 + k * 2.1 + fr * 0.6) + math.sin(a2 * 9 + k)) * 0.5
            if gap < -0.55 + f * 0.9:
                continue
            x, y = c + math.cos(a2) * rr, c + math.sin(a2) * rr
            lit = math.cos(a2) * LIGHT[0] + math.sin(a2) * LIGHT[1]
            b.px(x, y, WATER, (5 if lit > 0.1 else 4) if strong else 4)
            if strong and lit < -0.2:
                b.px(x - math.cos(a2), y - math.sin(a2), DEEP, 0)       # the trough behind the crest
            if f < 0.35 and lit > 0.5 and q % 3 == 0:
                b.px(x, y, EYEWHITE, 5)
    return b


def under_shadow(fr):
    """The shape of it under the surface."""
    w, hgt = 64, 32
    b = Buf(w, hgt)
    bend = [0, 3, 0, -3][fr % 4]
    pts, _ = smooth([(8, 16 - bend), (20, 16 + bend * 0.6), (32, 16 - bend * 0.5), (44, 16 + bend * 0.4), (56, 16 + bend)])
    ys, xs = np.mgrid[0:hgt, 0:w]
    best = np.full((hgt, w), 9.0)
    for k, (x, y) in enumerate(pts):
        t = k / (len(pts) - 1.0)
        r = radius0(t) * 0.56
        dd = ((xs - x) / r) ** 2 + ((ys - y) / r) ** 2
        best = np.minimum(best, dd)
    put(b, best <= 1.0, DEEP, 0)
    img = b.image(PAL)
    a = np.array(img)
    al = np.zeros((hgt, w), np.float32)
    al[best <= 1.0] = 0.34
    al[best <= 0.55] = 0.56
    a[..., 3] = (al * 255).astype(np.uint8)
    return Image.fromarray(a, 'RGBA')


def splash(fr):
    """Water thrown up where it goes through the surface: a crown of white
    water that stands, curls over and falls back into its own ring."""
    w, hgt = 68, 56
    b = Buf(w, hgt)
    g0, cx = 48, 34
    r = [8, 15, 21, 25, 28][fr]
    top = [10, 25, 32, 22, 8][fr]
    m = Buf(w, hgt)
    n = 9
    tips = []
    for k in range(n):
        f = k / (n - 1.0)
        lean = -1.0 + 2.0 * f                                  # which way this jet falls
        hh = top * (0.60 + 0.40 * math.sin(k * 2.1 + 1)) * (1.0 - 0.45 * abs(lean))
        x0 = cx + lean * r * 0.55
        steps = int(hh * 2) + 2
        for q in range(steps + 1):
            t = q / float(steps)
            # up, and curling over outward as it loses its way
            x = x0 + lean * r * 0.5 * t * t * (1.5 if fr >= 2 else 1.0)
            y = g0 - 1 - hh * (t - (0.35 if fr >= 3 else 0.12) * t * t)
            wd = 2.2 * (1 - t) + 0.6
            for dx in np.arange(-wd, wd + 0.01, 0.5):
                s = 4
                if dx < -wd * 0.3:
                    s = 5
                elif dx > wd * 0.5:
                    s = 3
                m.px(x + dx, y, WATER, s)
            if q == steps:
                tips.append((x, y))
    # the ring it stands in
    m.ellipse(cx, g0, r * 0.95, 3.0, WATER, 4)
    m.ellipse(cx, g0 + 0.5, r * 0.70, 1.8, DEEP, 3)
    m.outline(shade=2)
    b.blit(m)
    # foam where it is thickest, and the drops off every tip
    for k, (x, y) in enumerate(tips):
        b.px(x, y, EYEWHITE, 5)
        if fr in (1, 2):
            b.px(x - 1, y + 1, EYEWHITE, 5)
        dy = [3, 4, 3, -2, -5][fr]
        b.px(x + (k - 4) * 0.5, y - dy, WATER, 5)
        if k % 2 == 0:
            b.px(x + (k - 4) * 0.9, y - dy - 3 + fr, EYEWHITE, 5)
    b.hline(cx - int(r * 0.6), cx - int(r * 0.1), g0 - 1, EYEWHITE, 5)
    drops(b, burst(cx, g0 - 6, r + 6, [3, 6, 8, 7, 5][fr], 70 + fr, up=(top + 8) / float(r + 6)), big=(0, 3))
    return b


def wade(fr):
    """The ring round the legs of anyone standing in water: it is drawn
    over their feet, so they are in it and not on it."""
    b = Buf(24, 11)
    cx, cy = 11.5, 5.0
    b.ellipse(cx, cy, 7.5, 2.6, WATER, 2)
    rr = [8.5, 10.0, 11.0][fr]
    n = 26
    for k in range(n):
        a2 = math.tau * k / n
        if (k + fr * 2) % [9, 5, 3][fr] == 0:
            continue
        x, y = cx + math.cos(a2) * rr, cy + math.sin(a2) * rr * 0.36
        b.px(x, y, WATER, 5 if math.sin(a2) < 0 else 4)
    b.px(cx - 4 + fr, cy - 1, EYEWHITE, 5)
    return b


def lily(kind):
    b = Buf(16, 12)
    m = Buf(16, 12)
    for (cx, cy, rx, ry) in [((6, 6, 5, 3.2),), ((5, 7, 4, 2.6), (11, 5, 3.4, 2.2)), ((7, 7, 5, 3.0),)][kind]:
        m.ellipse(cx, cy, rx, ry, GRASS, 3)
        m.ellipse(cx - 1, cy - 0.6, rx * 0.6, ry * 0.5, GRASS, 4)
        # the notch
        m.px(cx + rx - 1, cy, DEEP, 1)
        m.px(cx + rx - 2, cy, DEEP, 1)
        m.px(cx + rx - 1, cy + 1, GRASS, 2)
    m.outline(shade=1)
    b.blit(m)
    if kind == 2:
        # one is in flower
        dots(b, [(6, 5), (8, 5), (7, 4), (7, 6)], EYEWHITE, 5)
        dots(b, [(6, 4), (8, 6)], BONE, 4)
        b.px(7, 5, BRASS, 5)
    return b


def slime(kind):
    """What it leaves on the ground behind a lunge. Flat, wet, see-through."""
    w, hgt = 44, 26
    b = Buf(w, hgt)
    rnd = random.Random(kind * 5 + 2)
    ys, xs = np.mgrid[0:hgt, 0:w]
    inside = np.zeros((hgt, w), bool)
    for k in range(5):
        cx, cy = 8 + k * 7 + rnd.random() * 3, hgt / 2.0 + (rnd.random() - 0.5) * 7
        rx, ry = 6 + rnd.random() * 4, 4 + rnd.random() * 3
        inside |= ((xs - cx) / rx) ** 2 + ((ys - cy) / ry) ** 2 <= 1
    put(b, inside, OLIVE, 3)
    # darker in the middle of each bead, a wet edge, a shine
    er = np.zeros_like(inside)
    er[1:-1, 1:-1] = inside[1:-1, 1:-1] & ~(inside[:-2, 1:-1] & inside[2:, 1:-1] & inside[1:-1, :-2] & inside[1:-1, 2:])
    put(b, er, OLIVE, 2)
    for k in range(7):
        x, y = rnd.randint(6, w - 8), rnd.randint(6, hgt - 7)
        if inside[y, x] and inside[y, x + 2]:
            b.hline(x, x + 2, y, OLIVE, 5)
            b.px(x, y, EYEWHITE, 5)
    for k in range(5):
        x, y = rnd.randint(2, w - 3), rnd.randint(2, hgt - 3)
        if not inside[y, x]:
            b.px(x, y, OLIVE, 3)
    return see_through(b.image(PAL), 0.78)


# --------------------------------------------------------------- the mill yard

def mill_wheel():
    """The wheel that stopped: an undershot wheel standing in the head of
    the top pond, a quarter of its rim torn out. What is missing is in the
    leech's back: the same rim, the same boards."""
    w, hgt = 124, 116
    b = Buf(w, hgt)
    cx, cy = 60.0, 58.0
    water_y = 100
    far = (5.0, -3.0)
    GAP0, GAP1 = 0.42, 1.92            # the bite out of it, in radians clockwise from straight up

    def at_f(f):
        def at(phi, rad):
            return (cx + math.sin(phi) * rad + far[0] * f, cy - math.cos(phi) * rad + far[1] * f)
        return at

    near, back = at_f(0.0), at_f(1.0)
    # the far rim, in shadow
    b.blit(wheel_rim(w, hgt, back, GAP1 + 0.10, GAP0 + math.tau - 0.04, dark=1, tyre=False))
    # spokes: eight arms, the ones that led to the missing part snapped
    sp = Buf(w, hgt)
    for j in range(8):
        a = math.tau * j / 8 + 0.26
        ln = RW - 2
        if GAP0 < a < GAP1:
            ln = RW * (0.5 if j % 2 else 0.78)
        for rr in np.arange(4, ln, 0.5):
            for off in (-1.2, -0.4, 0.4, 1.2):
                q = (cx + math.sin(a) * rr + math.cos(a) * off + far[0] * 0.5, cy - math.cos(a) * rr + math.sin(a) * off + far[1] * 0.5)
                lit = math.cos(a) * off * LIGHT3[0] + math.sin(a) * off * LIGHT3[1]
                sp.px(q[0], q[1], WOOD, 3 if lit > 0 else 2)
        if ln < RW - 2:
            q = (cx + math.sin(a) * ln + far[0] * 0.5, cy - math.cos(a) * ln + far[1] * 0.5)
            sp.px(q[0], q[1], WOOD, 4)
            sp.px(q[0] + 1, q[1] - 1, WOOD, 4)
    sp.outline()
    b.blit(sp)
    # the floats, all the way round what is left
    bolts = []
    for j in range(16):
        a = math.tau * j / 16 + 0.10
        if GAP0 - 0.08 < a < GAP1 + 0.08:
            continue
        kind = [0, 3, 0, 1, 0, 2, 0, 0, 3, 0, 1, 0, 0, 2, 0, 3][j]
        ln = [11, 8, 12, 10, 11, 7, 12, 11, 9, 12, 10, 11, 12, 8, 11, 10][j]
        if j == 11:
            continue                               # one has simply dropped out
        b.blit(wheel_board(w, hgt, near, a, ln, 9, kind))
        bolts.append(a)
    # the near rim
    b.blit(wheel_rim(w, hgt, near, GAP1, GAP0 + math.tau, bolts=bolts))
    # the tyre, sprung out where the rim broke
    t0 = near(GAP0 + 0.08, RW + 1.5)
    tb = Buf(w, hgt)
    tb.line(t0[0], t0[1], t0[0] + 8, t0[1] - 6, STEEL, 3)
    tb.line(t0[0] + 8, t0[1] - 6, t0[0] + 15, t0[1] - 5, STEEL, 2)
    tb.line(t0[0] + 15, t0[1] - 5, t0[0] + 19, t0[1] - 1, STEEL, 2)
    tb.outline()
    b.blit(tb)
    for (a, sgn) in ((GAP0, 1), (GAP1, -1)):
        q = near(a, RW - 1)
        b.px(q[0] + sgn * 1, q[1] + 1, WOOD, 5)
        b.px(q[0] + sgn * 2, q[1], WOOD, 4)
        b.px(q[0] + sgn * 1, q[1] - 2, WOOD, 4)
    # the hub and the end of the axle
    hb = Buf(w, hgt)
    hb.line(cx, cy, cx + far[0], cy + far[1], WOOD, 2, width=11)
    hb.ellipse(cx + far[0], cy + far[1], 6, 6, WOOD, 2)
    hb.ellipse(cx, cy, 7.5, 7.5, WOOD, 3)
    hb.ellipse(cx - 1, cy - 1, 5, 5, WOOD, 4)
    for k in range(24):
        a = math.tau * k / 24
        hb.px(cx + math.cos(a) * 7, cy + math.sin(a) * 7, STEEL, 2 if (math.cos(a) * LIGHT3[0] + math.sin(a) * LIGHT3[1]) < 0 else 4)
    hb.rect(cx - 2, cy - 2, cx + 1, cy + 1, STEEL, 3)
    hb.rect(cx - 2, cy - 2, cx - 1, cy - 1, STEEL, 5)
    hb.px(cx + 1, cy + 1, STEEL, 2)
    hb.outline()
    b.blit(hb)
    # weed hanging from what was last under water
    for (a, ln) in ((2.5, 6), (2.9, 9), (3.4, 7), (3.8, 8), (4.3, 5)):
        q = near(a, RW + 6)
        for k in range(ln):
            b.px(q[0] + (k // 3) % 2, q[1] + k, GRASS, 3 if k < ln - 2 else 2)
    # it stands in the pond: cut at the surface
    b.ramp[water_y + 1:, :] = EMPTY
    cols = [x for x in range(w) if b.ramp[water_y - 1:water_y + 1, x].min() != EMPTY]
    foam(b, min(cols) - 3, max(cols) + 3, water_y, 5)
    return b, (int(cx), water_y)


def mill_wall():
    """What is left of the mill: one wall of coursed rubble, seen a little
    from above like every wall here (its top, then its face), with the hole
    the axle went through and a doorway nobody uses."""
    w, hgt = 148, 92
    b = Buf(w, hgt)
    g0 = hgt - 6
    DEEP_ = 8                      # how much of the top of the wall shows

    # the height of the face along its length: a gable stub on the left, fallen away to the right
    def top(x):
        if x < 6 or x > w - 7:
            return None
        if x < 40:
            return 20
        if x < 56:
            return 20 + ((x - 40) // 4) * 4
        if x < 104:
            return 36 + (2 if (x // 11) % 2 else 0)
        return 38 + ((x - 104) // 6) * 3 + (2 if (x // 5) % 2 else 0)

    m = Buf(w, hgt)
    for x in range(w):
        t = top(x)
        if t is None:
            continue
        for y in range(int(t), g0 + 1):
            m.px(x, y, STONE, 3)
    # courses of stone, every one a different length
    row = 0
    for y0 in range(14, g0 + 1, 6):
        x = -((row * 5) % 9)
        k = 0
        while x < w:
            ln = 7 + hsh(row * 31 + k, 2) % 8
            tone = [3, 2, 2, 3, 3, 2, 4][hsh(row * 17 + k, 5) % 7]
            for yy in range(y0, y0 + 6):
                for xx in range(x, x + ln):
                    if m.filled(xx, yy):
                        s = tone
                        if yy == y0 + 5 or xx == x + ln - 1:
                            s = 1                          # the joint
                        elif yy == y0 and tone >= 3 and (xx + row) % 4:
                            s = tone + 1
                        m.px(xx, yy, STONE, min(4, s))
            x += ln
            k += 1
        row += 1
    # the foot is dark with damp, and green
    for x in range(w):
        for yy in range(g0 - 7, g0 + 1):
            gp = m.get(x, yy)
            if gp and gp[1] > 1:
                if yy > g0 - 4 or hsh(x // 3 + yy * 7, 3) % 3 == 0:
                    m.px(x, yy, STONE, gp[1] - 1)
    rnd = random.Random(4)
    for k in range(110):
        x, y = rnd.randint(8, w - 9), g0 - int(abs(rnd.gauss(0, 7)))
        if m.filled(x, y):
            m.px(x, y, GRASS, 2 if k % 3 else 3)
    m.outline()
    b.blit(m)
    # the top of the wall: paler, a course deep, broken where the face is broken
    tp = Buf(w, hgt)
    for x in range(w):
        t = top(x)
        if t is None:
            continue
        for y in range(int(t) - DEEP_, int(t)):
            s = 4
            if y == int(t) - DEEP_:
                s = 5
            if y == int(t) - 1:
                s = 3
            if (x + (y // 4) * 5) % 11 == 0 or y == int(t) - 5:
                s = 3                                  # joints in the capping
            tp.px(x, y, STONE, s)
        if hsh(x // 3, 8) % 4 == 0:
            tp.px(x, int(t) - 2 - hsh(x, 2) % 4, GRASS, 3)
    tp.outline()
    b.blit(tp)
    # the axle hole: a round arch of cut stone, black inside, the stub of the axle in it
    hx, hy = 90, 58
    ar = Buf(w, hgt)
    ar.ellipse(hx, hy, 10, 10, STONE, 4)
    ar.rect(hx - 10, hy, hx + 10, hy + 9, STONE, 4)
    for k in range(9):
        a = math.pi + math.pi * k / 8
        ar.line(hx + math.cos(a) * 7, hy + math.sin(a) * 7, hx + math.cos(a) * 10, hy + math.sin(a) * 10, STONE, 1)
    ar.vline(hx - 10, hy, hy + 9, STONE, 5)
    ar.ellipse(hx, hy, 6.5, 6.5, INK, 1)
    ar.rect(hx - 6, hy, hx + 6, hy + 9, INK, 1)
    ar.rect(hx - 3, hy - 1, hx + 3, hy + 5, WOOD, 2)
    ar.rect(hx - 3, hy - 1, hx + 3, hy, WOOD, 3)
    ar.px(hx, hy + 2, WOOD, 1)
    ar.outline()
    b.blit(ar)
    # the doorway: a timber lintel, boarded
    dx0, dx1, dy0 = 18, 34, 46
    dr = Buf(w, hgt)
    dr.rect(dx0, dy0, dx1, g0, INK, 1)
    for x in range(dx0, dx1 + 1, 4):
        dr.rect(x, dy0 + 1, x + 2, g0, WOOD, 2 if (x // 4) % 2 else 1)
        dr.px(x, dy0 + 1, WOOD, 3)
    dr.line(dx0 + 1, dy0 + 8, dx1 - 1, dy0 + 20, WOOD, 3)
    dr.line(dx0 + 1, dy0 + 9, dx1 - 1, dy0 + 21, WOOD, 1)
    dr.rect(dx0 - 3, dy0 - 4, dx1 + 3, dy0 - 1, WOOD, 3)
    dr.hline(dx0 - 3, dx1 + 3, dy0 - 4, WOOD, 4)
    dr.hline(dx0 - 3, dx1 + 3, dy0 - 1, WOOD, 1)
    b.blit(dr)
    # a slit window, and an iron tie plate
    b.rect(60, 48, 62, 58, INK, 1)
    b.rect(59, 47, 63, 47, STONE, 4)
    b.rect(118, 62, 120, 68, RUST, 2)
    b.px(119, 65, STEEL, 5)
    # rootglass in the foot of it, where the water was
    for (x, y, hgt_) in ((130, g0 - 1, 5), (133, g0, 3), (10, g0, 4)):
        for t in range(hgt_):
            b.px(x, y - t, PORTAL, 5 if t > hgt_ - 3 else 3)
            b.px(x + 1, y - t + 1, PORTAL, 2)
    return b, (w // 2, g0)



def millstone(up):
    if not up:
        # lying flat in the yard: the dressed face up, its furrows full of rain
        b = Buf(40, 26)
        m = Buf(40, 26)
        cx, cy = 19.5, 10.0
        m.ellipse(cx, cy + 5, 17, 9.5, STONE, 2)
        m.rect(cx - 17, cy, cx + 17, cy + 5, STONE, 2)
        for x in range(2, 38):
            if (x * 7) % 5 == 0:
                m.vline(x, int(cy + 2), int(cy + 13), STONE, 1)
        m.ellipse(cx, cy, 17, 9.5, STONE, 3)
        m.ellipse(cx - 1, cy - 1, 15, 8, STONE, 4)
        for k in range(10):
            a = math.tau * k / 10 + 0.3
            m.line(cx + math.cos(a) * 4, cy + math.sin(a) * 2.2, cx + math.cos(a + 0.35) * 15, cy + math.sin(a + 0.35) * 8.2, STONE, 2)
        m.ellipse(cx, cy, 3.4, 2.0, INK, 1)
        m.ellipse(cx, cy + 0.6, 2.4, 1.2, DEEP, 2)
        m.px(cx - 8, cy - 4, STONE, 5)
        m.px(cx - 7, cy - 5, STONE, 5)
        for (x, y) in ((6, 14), (9, 17), (30, 17), (33, 13)):
            m.px(x, y, GRASS, 3)
        m.outline()
        b.blit(m)
        return b, (20, 21)
    # on edge against its block
    b = Buf(36, 40)
    g0 = 35
    blk = Buf(36, 40)
    blk.rect(20, g0 - 12, 32, g0, WOOD, 2)
    blk.rect(20, g0 - 12, 32, g0 - 10, WOOD, 3)
    blk.hline(20, 32, g0 - 12, WOOD, 4)
    blk.vline(26, g0 - 9, g0, WOOD, 1)
    blk.outline()
    b.blit(blk)
    m = Buf(36, 40)
    cx, cy = 15.0, g0 - 14.5
    m.ellipse(cx + 4, cy - 1, 12.5, 14.5, STONE, 2)                     # its thickness, behind
    m.ellipse(cx, cy, 12.5, 14.5, STONE, 3)
    m.ellipse(cx - 1, cy - 1, 10.5, 12.5, STONE, 4)
    for k in range(9):
        a = math.tau * k / 9 + 0.2
        m.line(cx + math.cos(a) * 3, cy + math.sin(a) * 3.5, cx + math.cos(a + 0.3) * 10.5, cy + math.sin(a + 0.3) * 12.5, STONE, 3 if k % 2 else 2)
    m.ellipse(cx, cy, 2.6, 3.0, INK, 1)
    m.px(cx - 6, cy - 9, STONE, 5)
    m.px(cx - 7, cy - 8, STONE, 5)
    for (x, y) in ((6, g0 - 3), (9, g0 - 1), (21, g0 - 1)):
        m.px(x, y, GRASS, 3)
    m.outline()
    b.blit(m)
    return b, (17, g0)


def sacks():
    b = Buf(40, 30)
    g0 = 25

    def sack(x, y, w_, h_, s, tie=True):
        one = Buf(40, 30)
        one.ellipse(x + w_ / 2.0, y + h_ / 2.0, w_ / 2.0, h_ / 2.0, STRAW, s)
        one.rect(x + 1, y + h_ // 2, x + w_ - 1, y + h_ - 1, STRAW, s)
        one.ellipse(x + w_ / 2.0 - 1, y + h_ / 2.0 - 1, w_ / 2.0 - 2, h_ / 2.0 - 2, STRAW, s + 1)
        for q in range(x + 2, x + w_ - 1, 3):
            one.px(q, y + h_ - 2, STRAW, s - 1)
        if tie:
            one.rect(x + w_ - 2, y + 1, x + w_ + 1, y + 3, STRAW, s)
            one.px(x + w_ - 2, y + 2, WOOD, 1)
        one.outline()
        b.blit(one)
    sack(3, g0 - 9, 15, 10, 2)
    sack(19, g0 - 10, 16, 11, 2)
    sack(10, g0 - 17, 16, 10, 3)
    # one has split: grey meal, and what grows in it
    b.rect(24, g0 - 2, 33, g0, BONE, 3)
    b.hline(26, 31, g0 - 3, BONE, 4)
    b.px(36, g0, BONE, 3)
    b.px(27, g0 - 4, STRAW, 1)
    b.px(28, g0 - 3, PORTAL, 4)
    b.px(31, g0 - 1, GRASS, 3)
    b.px(13, g0 - 12, GRASS, 2)
    return b, (20, g0)


def reeds(kind):
    b = Buf(24, 34)
    g0 = 30
    rnd = random.Random(kind + 3)
    m = Buf(24, 34)
    stalks = [(5, 20, -1), (9, 26, 0), (13, 22, 1), (17, 17, 2), (11, 14, -2)] if kind == 0 else [(6, 15, -2), (10, 24, 0), (15, 27, 1), (19, 19, 2)]
    for k, (x, hgt, lean) in enumerate(stalks):
        for t in range(hgt):
            xx = x + int(round(lean * (t / float(hgt)) ** 2 * 3))
            m.px(xx, g0 - t, GRASS, 3 if k % 2 else 2)
            if k % 2 == 0 and t < hgt - 6:
                m.px(xx + 1, g0 - t, GRASS, 2)
        xx = x + int(round(lean * 3))
        if k in (1, 2):
            # a bulrush head, gone to seed at the top
            for t in range(6):
                m.px(xx, g0 - hgt + 1 + t, LEATHER, 2)
                m.px(xx + 1, g0 - hgt + 1 + t, LEATHER, 3 if t > 1 else 4)
            m.px(xx, g0 - hgt - 1, STRAW, 4)
            m.px(xx, g0 - hgt, STRAW, 3)
        else:
            m.px(xx, g0 - hgt, STRAW, 3)
    # a dead blade bent over
    m.line(3, g0, 1, g0 - 8, STRAW, 2)
    m.line(1, g0 - 8, 4, g0 - 12, STRAW, 3)
    m.outline()
    b.blit(m)
    b.hline(3, 20, g0 + 1, DIRT, 1)
    return b, (11, g0)


def post():
    b = Buf(16, 28)
    g0 = 24
    m = Buf(16, 28)
    m.rect(6, 4, 10, g0, WOOD, 3)
    m.vline(6, 4, g0, WOOD, 4)
    m.vline(10, 4, g0, WOOD, 2)
    m.rect(6, 3, 10, 4, WOOD, 4)
    m.px(8, 9, WOOD, 2)
    m.px(8, 15, WOOD, 2)
    # a turn of rope, and the end of it
    m.rect(5, 10, 11, 12, STRAW, 3)
    m.hline(5, 11, 12, STRAW, 2)
    m.px(12, 13, STRAW, 3)
    m.px(12, 14, STRAW, 2)
    m.px(13, 15, STRAW, 3)
    m.rect(6, g0 - 2, 10, g0, GRASS, 2)
    m.outline()
    b.blit(m)
    return b, (8, g0)


def boards():
    """Duckboards somebody laid to keep their feet dry. Flat."""
    b = Buf(44, 18)
    for k in range(6):
        x = 2 + k * 7
        if k == 4:
            continue                                   # one has gone
        y0 = 2 + (k * 3) % 2
        b.rect(x, y0, x + 5, y0 + 12, WOOD, 3)
        b.vline(x, y0, y0 + 12, WOOD, 4)
        b.vline(x + 5, y0, y0 + 12, WOOD, 1)
        b.hline(x, x + 5, y0 + 12, WOOD, 1)
        b.px(x + 2, y0 + 2, STEEL, 2)
        b.px(x + 2, y0 + 10, STEEL, 2)
        if k % 2:
            b.px(x + 3, y0 + 6, WOOD, 2)
            b.px(x + 3, y0 + 7, WOOD, 2)
    b.hline(0, 43, 5, WOOD, 2)
    b.hline(0, 43, 13, WOOD, 2)
    b.px(30, 9, GRASS, 3)
    return b, (22, 9)


def loose_wheel(b, x, y, kind=0):
    """A piece of the wheel lying on the ground: the same rim and boards as
    in its back, seen flat."""
    rot = [0.25, 1.35, -1.2][kind % 3]
    sq = 0.6
    cx_, cy_ = x - math.sin(rot) * RW, y + math.cos(rot) * RW * sq

    def at(phi, rad):
        return (cx_ + math.sin(phi + rot) * rad, cy_ - math.cos(phi + rot) * rad * sq)

    if kind % 3 == 0:
        b.blit(wheel_board(b.w, b.h, at, -0.26, 11, 9, 1))
        b.blit(wheel_board(b.w, b.h, at, 0.20, 8, 9, 3))
        b.blit(wheel_rim(b.w, b.h, at, -0.44, 0.38, bolts=(-0.26, 0.20)))
    else:
        b.blit(wheel_board(b.w, b.h, at, 0.0, 12, 9, kind))


def remains():
    """What is left of it: the skin, slack, belly up in the water that ran
    out of it, the teeth gone dark, and the wheel given back."""
    out = Buf(FW, FH)
    puddle(out, OX + 2, 76, 7.0, 3)
    body = leech([(-56, 0), (-46, 0), (-28, 0), (-6, 0), (16, 0), (38, 0), (53, 0)], roll=168, mouth=1.3, swell=0.66, dim=True, teeth=2, eye=False, turn=0.5,
                 slack=0.08, wheel=False)
    loose_wheel(out, OX - 30, GROUND - 14, 0)
    out.blit(body)
    loose_wheel(out, OX + 30, GROUND + 5, 1)
    loose_wheel(out, OX - 52, GROUND + 4, 1)
    # light on the water, and one tooth lying out of the mouth
    for (x, y, w_) in ((OX - 40, GROUND + 5, 7), (OX + 8, GROUND + 6, 10), (OX + 46, GROUND + 3, 5)):
        out.hline(x, x + w_, y, WATER, 3)
    out.px(OX + 68, GROUND + 1, PORTAL, 3)
    out.px(OX + 69, GROUND, PORTAL, 2)
    return out


# --------------------------------------------------------------- the spawn

LW, LH = 30, 20
LGROUND = 16


def leechling(anim, i):
    """A leech the length of a hand. It loops along the ground the way its
    mother does."""
    b = Buf(LW, LH)
    cx = 13
    mouth = 1
    if anim == 'idle':
        ctrl = [[(-8, 0), (-3, 0), (3, 0), (7, 2)], [(-8, 0), (-3, 0), (3, 1), (7, 4)]][i]
    elif anim == 'walk':
        ctrl = [[(-9, 0), (-4, 0), (2, 0), (9, 0)],
                [(-5, 0), (-1, 4), (4, 2), (8, 0)],
                [(-2, 0), (1, 7), (5, 6), (7, 0)],
                [(-6, 0), (-2, 3), (4, 5), (9, 3)]][i]
    elif anim == 'attack':
        ctrl = [[(-8, 0), (-4, 1), (0, 5), (3, 8)], [(-9, 0), (-3, 1), (4, 3), (11, 4)], [(-8, 0), (-3, 0), (3, 1), (9, 2)]][i]
        mouth = [1, 2, 2][i]
    elif anim == 'hit':
        ctrl = [(-7, 0), (-3, 2), (1, 6), (2, 10)]
    else:
        ctrl = [[(-8, 0), (-3, 1), (2, 4), (5, 7)], [(-9, 0), (-4, 0), (2, 0), (8, 0)], [(-9, 0), (-4, 0), (2, 0), (8, 0)]][i]
    pts, total = smooth([(cx + x, LGROUND - lf) for (x, lf) in ctrl], per=0.4)
    n = len(pts)
    ys, xs = np.mgrid[0:LH, 0:LW]
    best = np.full((LH, LW), 9.0)
    bi = np.zeros((LH, LW), np.int32)
    rs = math.sqrt(19.0 / max(8.0, total))
    rad = []
    for k in range(n):
        t = k / (n - 1.0)
        r = (2.1 + 1.7 * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.7) * max(0.8, min(1.25, rs))
        if anim == 'death' and i >= 1:
            r *= 0.8
        rad.append(r)
    sx = np.array([q[0] for q in pts])
    sy = np.array([q[1] for q in pts]) - np.array(rad) + 0.5
    for k in range(n):
        dd = ((xs - sx[k]) / rad[k]) ** 2 + ((ys - sy[k]) / rad[k]) ** 2
        mk = dd < best
        best[mk] = dd[mk]
        bi[mk] = k
    inside = best <= 1.0
    tx, ty = np.gradient(sx), np.gradient(sy)
    tl = np.hypot(tx, ty) + 1e-6
    nx, ny = ty / tl, -tx / tl
    v = ((xs - sx[bi]) * nx[bi] + (ys - sy[bi]) * ny[bi]) / np.array(rad)[bi]
    sh = np.full(v.shape, 2, np.int32)
    sh[v > 0.15] = 3
    sh[(v > 0.5)] = 4
    # its rings, already
    arc_ = np.concatenate([[0.0], np.cumsum(np.hypot(np.diff(sx), np.diff(sy)))])[bi]
    sh[(np.floor(arc_ / 3.0) != np.floor((arc_ + 1.0) / 3.0)) & (sh > 2)] -= 1
    m = Buf(LW, LH)
    put(m, inside, SKIN, sh)
    flipped = anim == 'death' and i >= 1
    put(m, inside & ((v < -0.35) if not flipped else (v > -0.1)), BELLY, 3 if not flipped else 4)
    m.outline()
    b.blit(m)
    # the mouth: a ring of glass already
    hx, hy = sx[-1] + tx[-1] / tl[-1] * rad[-1] * 0.6, sy[-1] + ty[-1] / tl[-1] * rad[-1] * 0.6
    if anim == 'death' and i >= 1:
        b.px(hx, hy, PORTAL, 2)
    else:
        b.px(hx, hy, PORTAL, 5)
        b.px(hx + nx[-1], hy + ny[-1], PORTAL, 4)
        if mouth >= 2:
            b.px(hx - nx[-1], hy - ny[-1], PORTAL, 5)
            b.px(hx - tx[-1] / tl[-1], hy - ty[-1] / tl[-1], LIP, 1)
    if anim == 'death' and i == 0:
        dots(b, [(cx - 6, LGROUND - 9), (cx + 9, LGROUND - 8)], EYEWHITE, 5)
    if anim == 'death' and i == 2:
        b.hline(cx - 9, cx + 9, LGROUND + 1, DEEP, 2)
    return b


LING_ANIMS = [('idle', 2, 3, True), ('walk', 4, 8, True), ('attack', 3, 10, False), ('hit', 1, 6, False), ('death', 3, 8, False)]


def leechling_frame(anim, i):
    return ghost(leechling(anim, i).image(PAL), -1, -1, 0.25)


def build(pack):
    pack.ground = 'arena'
    pack.boss('leech', leech_frame, ANIMS, FW, FH, (OX, GROUND), cols=12)
    pack.enemy('leechling', leechling_frame, LING_ANIMS, LW, LH, (13, LGROUND + 1))
    pack.prop('leech_pond', [pond(i) for i in range(4)], (56, 56), pal=PAL)
    for k in range(3):
        S = int(2 * (FLOOD_R[k] + 6))
        pack.prop('leech_flood_%d' % (k + 1), [flood(k, i) for i in range([3, 2, 2][k])], (S // 2, S // 2))
    pack.prop('leech_ripple', [ripple(i) for i in range(6)], (42, 42), pal=PAL)
    pack.prop('leech_shadow', [under_shadow(i) for i in range(4)], (32, 16))
    pack.prop('leech_splash', [splash(i) for i in range(5)], (34, 48), pal=PAL)
    pack.prop('leech_wade', [wade(i) for i in range(3)], (12, 5), pal=PAL)
    pack.prop('leech_lily', [lily(i) for i in range(3)], (8, 6), pal=PAL)
    pack.prop('leech_slime_0', slime(0), (22, 13))
    pack.prop('leech_slime_1', slime(1), (22, 13))
    wb, wo = mill_wheel()
    pack.prop('leech_wheel', wb, wo, pal=PAL)
    lb, lo = mill_wall()
    pack.prop('leech_wall', lb, lo, pal=PAL)
    for name, (pb, po) in (('leech_stone_flat', millstone(False)), ('leech_stone_up', millstone(True)), ('leech_sacks', sacks()),
                           ('leech_reeds_0', reeds(0)), ('leech_reeds_1', reeds(1)), ('leech_post', post()), ('leech_boards', boards())):
        pack.prop(name, pb, po, pal=PAL)
    pack.prop('leech_remains', remains(), (OX, GROUND), pal=PAL)
