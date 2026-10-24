"""The First Arch, Where Every Copy Began (floor 20, the Rootbed).

The original gate: an arch of old stone that the living root has grown
through and over, standing on a round floor of woven root. A heart of teal
light hangs in its span inside a cage of roots. It does not move; what moves
is the root: the hanging tendrils in the span, the cage that opens when the
heart is bare, and two root arms that come up out of the floor wherever they
like.

Drawn in pieces:
  * the boss sheet `first_arch`: the arch, its roots and its heart, in every
    state of the fight (asleep, waking, idle, calling the arms, sending the
    spikes, sending shots back, remembering, bare, hit, dying);
  * `first_arch_arm`: a root arm in a few poses (up, sway, raise, slam, sink);
  * the memories the span shows (`first_arch_memory`), and the things the
    memories bring into the arena: a ghost of the harvester, its furrows, a
    pair of doors, the wind arrow, the bramble the wind drives you into;
  * spikes, the lash of a sweeping root, falling stones, dust and flares;
  * the floor (woven root tiles, the rim of the round floor, the arch's own
    spreading foot) and what is left when it falls.

Everything faces right where it has a facing; the game mirrors it."""
import math
import numpy as np
from PIL import Image, ImageDraw
from core import *

# ---------------------------------------------------------------- materials

ROOT = BONE            # pale living root
BARK = WOOD            # the darker old root
LIGHT = PORTAL         # the teal at its brightest
MOSS = OLIVE           # lichen in the joints of the stone
WEAVE = BURLAP         # the woven floor
LOAM = DIRT            # bare ground under the weave

PAL = build_palette({
    STONE: '#a39c8c',
    ROOT: '#d9cba4',
    BARK: '#7a5b45',
    LIGHT: '#5be3cb',
    MOSS: '#6d7a52',
    WEAVE: '#7c624c',
    LOAM: '#4a3a44',
    DARK: '#2e2433',
    VOID: '#5a4a78',
    BRASS: '#b99447',
})

FW, FH = 176, 164
CX, GROUND = 88, 158
SPRING = 72            # where the arch springs from the piers
R_OUT, R_IN = 68, 38   # the ring of voussoirs
HEART = (88, 110)


# ---------------------------------------------------------------- helpers

def h(n, salt=0):
    """A small stable hash: texture that is the same in every frame."""
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def put(b, mask, ramp, shade):
    b.ramp[mask] = ramp
    if isinstance(shade, np.ndarray):
        b.shade[mask] = np.clip(shade[mask], 0, 5).astype(np.uint8)
    else:
        b.shade[mask] = max(0, min(5, int(shade)))


def poly_mask(w, hgt, pts):
    im = Image.new('L', (w, hgt), 0)
    ImageDraw.Draw(im).polygon([(float(x), float(y)) for x, y in pts], fill=255)
    return np.array(im) > 0


def poly(b, pts, ramp, shade):
    m = poly_mask(b.w, b.h, pts)
    put(b, m, ramp, shade)
    return m


def _nb(f, dx, dy):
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


def smooth(pts, n=6):
    """Catmull-Rom through the points, for roots that bend instead of kink."""
    if len(pts) < 3:
        return pts
    P = [pts[0]] + list(pts) + [pts[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(n):
            t = k / n
            t2, t3 = t * t, t * t * t
            x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3)
            y = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)
            out.append((x, y))
    out.append(pts[-1])
    return out


def tube(b, pts, r0, r1, ramp=ROOT, base=3, dark=0, bark=0, seed=0, curve=True, glow=None):
    """A rounded root along a path, tapering from r0 to r1, lit from the
    upper left across its width. `bark` puts rings across it every so often.
    `glow` (a list of t values) puts a teal seam in it there."""
    if curve:
        pts = smooth(pts)
    # samples every half pixel along the path
    S = []
    total = 0.0
    seg = []
    for a, c in zip(pts[:-1], pts[1:]):
        L = math.hypot(c[0] - a[0], c[1] - a[1])
        seg.append((a, c, L))
        total += L
    acc = 0.0
    for a, c, L in seg:
        n = max(1, int(L * 2))
        for i in range(n):
            t = i / n
            S.append((a[0] + (c[0] - a[0]) * t, a[1] + (c[1] - a[1]) * t, (acc + L * t) / max(0.01, total)))
        acc += L
    S.append((pts[-1][0], pts[-1][1], 1.0))
    S = np.array(S, np.float32)
    rr = r0 + (r1 - r0) * S[:, 2]
    x0 = int(max(0, math.floor(S[:, 0].min() - r0 - 2)))
    x1 = int(min(b.w - 1, math.ceil(S[:, 0].max() + r0 + 2)))
    y0 = int(max(0, math.floor(S[:, 1].min() - r0 - 2)))
    y1 = int(min(b.h - 1, math.ceil(S[:, 1].max() + r0 + 2)))
    if x1 < x0 or y1 < y0:
        return np.zeros((b.h, b.w), bool)
    ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1]
    px = xs.ravel().astype(np.float32)
    py = ys.ravel().astype(np.float32)
    best = np.full(px.shape, 9.0, np.float32)
    bk = np.zeros(px.shape, np.float32)
    bt = np.zeros(px.shape, np.float32)
    for s0 in range(0, len(S), 256):
        Sx = S[s0:s0 + 256, 0][None, :]
        Sy = S[s0:s0 + 256, 1][None, :]
        R = rr[s0:s0 + 256][None, :]
        dx = px[:, None] - Sx
        dy = py[:, None] - Sy
        d = np.sqrt(dx * dx + dy * dy)
        ratio = d / np.maximum(0.5, R)
        j = np.argmin(ratio, axis=1)
        rat = ratio[np.arange(len(px)), j]
        better = rat < best
        ddx = dx[np.arange(len(px)), j]
        ddy = dy[np.arange(len(px)), j]
        dd = np.maximum(0.001, np.sqrt(ddx * ddx + ddy * ddy))
        k = (-0.62 * ddx - 0.78 * ddy) / dd * np.minimum(1.0, rat)
        best = np.where(better, rat, best)
        bk = np.where(better, k, bk)
        bt = np.where(better, S[s0:s0 + 256, 2][j], bt)
    inside = best <= 1.0
    m = np.zeros((b.h, b.w), bool)
    m[y0:y1 + 1, x0:x1 + 1] = inside.reshape(ys.shape)
    shade = np.full(px.shape, float(base - dark))
    big = r0 >= 1.6
    shade += np.where(bk > 0.30, 1, 0) + np.where((bk > 0.72) & big, 1, 0)
    shade -= np.where(bk < -0.25, 1, 0) + np.where((bk < -0.7) & big, 1, 0)
    if bark:
        ring = ((bt * total + seed * 3.7) % bark) < 1.0
        shade -= np.where(ring & (best > 0.2) & big, 1, 0)
    sh = np.zeros((b.h, b.w), np.float32)
    sh[y0:y1 + 1, x0:x1 + 1] = shade.reshape(ys.shape)
    put(b, m, ramp, np.clip(sh, 1, 5))
    if glow:
        tt = np.zeros((b.h, b.w), np.float32)
        tt[y0:y1 + 1, x0:x1 + 1] = bt.reshape(ys.shape)
        cen = np.zeros((b.h, b.w), np.float32)
        cen[y0:y1 + 1, x0:x1 + 1] = best.reshape(ys.shape)
        for (ta, tb, lvl) in glow:
            gm = m & (tt >= ta) & (tt <= tb) & (cen < 0.45)
            put(b, gm, LIGHT, lvl)
    return m


def root(b, pts, r0, r1, ramp=ROOT, dark=0, bark=4, seed=0, glow=None, ink=True):
    """A root as its own piece: drawn, then outlined, then laid over b."""
    one = Buf(b.w, b.h)
    tube(one, pts, r0, r1, ramp, 3, dark, bark, seed, glow=glow)
    if ink:
        one.outline()
    b.blit(one)
    return one


# ---------------------------------------------------------------- the arch

def ring_mask(w, hgt, cx, cy, ro, ri, bottom):
    ys, xs = np.mgrid[0:hgt, 0:w]
    d = np.sqrt((xs - cx) ** 2 + ((ys - cy) * 1.0) ** 2)
    return (d <= ro) & (d >= ri) & (ys <= bottom)


def stone_arch(crack=0, dark=0, fall=0.0, seam=2):
    """The old stone, without its roots: two piers on plinths and a round
    arch of thirteen voussoirs with a keystone. `crack` 0..2 opens cracks;
    `fall` 0..1 (dying) drops the ring stone by stone."""
    b = Buf(FW, FH)
    ys, xs = np.mgrid[0:FH, 0:FW]
    # the top surface of the ring, seen from above: a lit band behind the face
    top = ring_mask(FW, FH, CX, SPRING - 5, R_OUT, R_IN + 6, SPRING - 2)
    put(b, top, STONE, 4 - dark)
    face = ring_mask(FW, FH, CX, SPRING, R_OUT, R_IN, SPRING)
    # piers
    pierL = (xs >= CX - R_OUT) & (xs <= CX - R_IN) & (ys >= SPRING) & (ys <= GROUND - 14)
    pierR = (xs >= CX + R_IN) & (xs <= CX + R_OUT) & (ys >= SPRING) & (ys <= GROUND - 14)
    # plinths, wider, with a lit top
    plL = (xs >= CX - R_OUT - 5) & (xs <= CX - R_IN + 4) & (ys >= GROUND - 16) & (ys <= GROUND - 1)
    plR = (xs >= CX + R_IN - 4) & (xs <= CX + R_OUT + 5) & (ys >= GROUND - 16) & (ys <= GROUND - 1)
    put(b, face | pierL | pierR, STONE, 3 - dark)
    put(b, pierR & ((xs + ys) % 5 != 0), STONE, 2 - dark + 0)
    put(b, plL | plR, STONE, 3 - dark)
    put(b, (plL | plR) & (ys <= GROUND - 14), STONE, 4 - dark)
    # the voussoirs: radial joints, each stone a little different
    n = 13
    ang = np.arctan2(-(ys - SPRING), xs - CX)              # 0 right, pi left, up is positive
    dist = np.sqrt((xs - CX) ** 2 + (ys - SPRING) ** 2)
    idx = np.floor(ang / (math.pi / n)).astype(int)
    frac = ang / (math.pi / n) - idx
    joint = face & ((frac < 0.06) | (frac > 0.97))
    stones = []
    for k in range(n):
        sm = face & (idx == k) & ~joint
        stones.append(sm)
        v = h(k, 5) % 4
        if v == 0 or k < 3:
            put(b, sm, STONE, 2 - dark)
        # each stone lit along its outer edge, dark along the inner
        put(b, sm & (dist > R_OUT - 2.2), STONE, 4 - dark)
        put(b, sm & (dist < R_IN + 2.0), STONE, max(1, 2 - dark))
    put(b, joint, STONE, 1)
    # the keystone stands proud of the ring
    key = poly_mask(FW, FH, [(CX - 8, SPRING - R_OUT - 4), (CX + 8, SPRING - R_OUT - 4), (CX + 5, SPRING - R_IN + 2), (CX - 5, SPRING - R_IN + 2)])
    put(b, key, STONE, 3 - dark)
    put(b, key & (ys <= SPRING - R_OUT - 2), STONE, 5 - dark)
    put(b, key & (xs >= CX + 4), STONE, 2 - dark)
    kj = poly_mask(FW, FH, [(CX - 9, SPRING - R_OUT - 4), (CX - 7, SPRING - R_OUT - 4), (CX - 4, SPRING - R_IN + 2), (CX - 6, SPRING - R_IN + 2)])
    # courses in the piers and plinths
    for (x0, x1) in ((CX - R_OUT, CX - R_IN), (CX + R_IN, CX + R_OUT)):
        y = SPRING
        row = 0
        while y < GROUND - 16:
            b.hline(x0, x1, y, STONE, 1)
            off = 6 if row % 2 else 0
            for x in range(x0 + 4 + off, x1, 13):
                b.vline(x, y + 1, min(GROUND - 17, y + 11), STONE, 1)
            for x in range(x0, x1 + 1):
                b.px(x, y + 1, STONE, 4 - dark)
            y += 12
            row += 1
        b.hline(x0 - 5 if x0 < CX else x0 - 4, x1 + 4 if x0 < CX else x1 + 5, GROUND - 16, STONE, 5 - dark)
        b.hline(x0 - 5 if x0 < CX else x0 - 4, x1 + 4 if x0 < CX else x1 + 5, GROUND - 9, STONE, 1)
    # wear: flecks, and lichen in some of the joints
    f = b.ramp != EMPTY
    for y in range(FH):
        for x in range(FW):
            if not f[y, x]:
                continue
            hv = h(x * 131 + y * 977, 11)
            s = int(b.shade[y, x])
            if hv % 23 == 0 and s >= 2:
                b.px(x, y, STONE, s - 1)
            elif hv % 61 == 0 and s >= 2 and s <= 3:
                b.px(x, y, MOSS, 3)
    # chipped edges
    for y in range(FH):
        for x in range(FW):
            if f[y, x] and h(x * 7 + y * 131, 3) % 19 == 0:
                if not (f[y - 1, x] if y > 0 else False) or not (f[y, x + 1] if x < FW - 1 else False):
                    b.erase(x, y)
    # rootglass in a few joints: where the copy is wrong
    for (k, t0, t1) in ((3, 0.2, 0.7), (8, 0.3, 0.9), (10, 0.1, 0.5)):
        a = (k + 1) * math.pi / n
        for tt in np.linspace(t0, t1, 18):
            r = R_IN + (R_OUT - R_IN) * tt
            b.px(CX + math.cos(a) * r, SPRING - math.sin(a) * r, LIGHT, seam)
    for (x, y0, y1) in ((CX - R_OUT + 13, SPRING + 30, SPRING + 41), (CX + R_IN + 17, SPRING + 50, SPRING + 59)):
        for y in range(y0, y1):
            b.px(x + (1 if (y // 4) % 2 else 0), y, LIGHT, seam)
    # cracks
    if crack >= 1:
        for (x, y, dx, dy, L) in ((CX + 2, SPRING - R_OUT - 2, 1, 1, 14), (CX - 50, SPRING - 30, -1, 1, 10), (CX + R_IN + 6, SPRING + 18, 1, 1, 12)):
            px_, py_ = x, y
            for i in range(L):
                b.px(px_, py_, DARK, 1)
                b.px(px_ + 1, py_, LIGHT, 3 if crack >= 2 else 2)
                px_ += dx if h(i, x) % 3 else 0
                py_ += dy
    if crack >= 2:
        for (x, y, L) in ((CX - R_OUT + 6, SPRING + 8, 20), (CX + 20, SPRING - 60, 10), (CX + R_OUT - 8, GROUND - 40, 14)):
            px_, py_ = x, y
            for i in range(L):
                b.px(px_, py_, DARK, 1)
                b.px(px_ - 1, py_, LIGHT, 4)
                px_ += -1 if h(i, y) % 2 else 1
                py_ += 1
    b.outline()
    return b


# ---------------------------------------------------------------- the roots on the arch

def arch_roots(b, t=0.0, strain=0.0, dark=0, slack=0.0, glow=1, feet=False):
    """The two great roots that climb the piers and meet over the keystone,
    and the lesser roots across the stone. `strain` 0..1 pulls them taut
    (calling the arms); `slack` 0..1 lets them sag (dying)."""
    sway = math.sin(t * math.tau) * 1.0
    pull = strain * 2.0
    sag = slack * 6.0
    g = [(0.12, 0.2, 2 + glow), (0.5, 0.56, 1 + glow)] if glow else None
    # calling the arms: the light runs down the trunks into the floor
    gf = [(0.0, 0.16, 5), (0.24, 0.3, 4)] if feet else None
    # the right trunk, older and darker, behind the pale one where they cross
    root(b, [(CX + R_OUT + 15, GROUND), (CX + R_OUT + 4, GROUND - 24), (CX + R_OUT - 11 + pull, SPRING + 40),
             (CX + R_OUT - 5 + pull, SPRING + 6), (CX + R_OUT - 6 + pull, SPRING - 22 + sag), (CX + 42, SPRING - 52 + sag),
             (CX + 17, SPRING - R_OUT + 1 + sag), (CX - 6, SPRING - R_OUT + 2 + sag), (CX - 22, SPRING - R_OUT + 11 + sag)],
         5.6, 1.6, BARK, dark, 5, 2, glow=gf)
    # a branch of it that goes down into the span
    root(b, [(CX + R_OUT - 9, SPRING + 30), (CX + R_IN + 6, SPRING + 20), (CX + R_IN - 2, SPRING + 30 + sway), (CX + R_IN - 4, SPRING + 46 + sway + sag)],
         2.4, 0.8, BARK, dark, 0)
    # the left trunk: out of the floor beside the plinth, across the pier, over the top
    root(b, [(CX - R_OUT - 15, GROUND), (CX - R_OUT - 4, GROUND - 26), (CX - R_OUT + 11 - pull, SPRING + 44),
             (CX - R_OUT + 6 - pull, SPRING + 14), (CX - R_OUT + 3 - pull, SPRING - 14 + sag), (CX - 51, SPRING - 45 + sag),
             (CX - 26, SPRING - R_OUT + 1 + sag), (CX - 3, SPRING - R_OUT - 2 + sag), (CX + 16, SPRING - R_OUT + 5 + sag),
             (CX + 30, SPRING - R_OUT + 14 + sag)], 6.4, 1.6, ROOT, dark, 5, 1, glow=g)
    root(b, [(CX - R_OUT + 11, SPRING + 44), (CX - R_IN - 4, SPRING + 30), (CX - R_IN + 2, SPRING + 36 - sway), (CX - R_IN + 4, SPRING + 52 - sway + sag)],
         2.6, 0.8, ROOT, dark, 0)
    # lesser roots across the stone
    root(b, [(CX + R_OUT - 2, SPRING + 66), (CX + R_IN + 18, SPRING + 56), (CX + R_IN + 6, SPRING + 60 - sway)], 2.0, 0.9, ROOT, dark, 0)
    root(b, [(CX - R_OUT - 3, SPRING - 22 + sag), (CX - 58, SPRING - 6), (CX - 57, SPRING + 8)], 1.8, 0.8, BARK, dark, 0)
    root(b, [(CX + 30, SPRING - R_OUT + 3 + sag), (CX + 36, SPRING - 46), (CX + 31, SPRING - 38)], 1.6, 0.8, ROOT, dark, 0)
    # their feet: roots spreading over the plinths into the floor
    for (pts, r0, ramp) in (
            ([(CX - R_OUT + 4, GROUND - 17), (CX - R_OUT - 2, GROUND - 8), (CX - R_OUT - 10, GROUND - 1)], 2.4, BARK),
            ([(CX - R_IN, GROUND - 16), (CX - R_IN + 6, GROUND - 6), (CX - R_IN + 13, GROUND - 1)], 2.2, ROOT),
            ([(CX + R_IN + 1, GROUND - 16), (CX + R_IN - 5, GROUND - 6), (CX + R_IN - 12, GROUND - 1)], 2.0, BARK)):
        root(b, pts, r0, 0.8, ramp, dark, 0, glow=[(0.55, 1.0, 5)] if feet else None)


def tendril_pts(x0, y0, length, t, phase, swing=2.0, hook=0.0, curl=0.0):
    """A root hanging from the underside of the ring, swaying."""
    pts = []
    for k in range(6):
        u = k / 5.0
        s = math.sin((t + phase) * math.tau + u * 2.4) * swing * u + math.sin(u * 5.0 + phase * 9) * curl * u
        pts.append((x0 + s + hook * u * u, y0 + length * u))
    return pts


TENDRILS = ((CX - 30, 40, 0.0, ROOT, 1.8, 2.0), (CX - 18, 56, 0.3, BARK, 1.9, 1.5), (CX + 21, 52, 0.6, ROOT, 1.9, 2.2),
            (CX + 31, 30, 0.15, BARK, 1.5, 1.0), (CX - 7, 24, 0.8, ROOT, 1.4, 1.0))


def span_roots(b, t=0.0, open_=0.0, reach=0.0, dark=0, slack=0.0):
    """The tendrils that hang in the span. `open_` 0..1 draws them aside
    (the heart is bare); `reach` 0..1 sends their tips down toward the floor
    (the spikes are coming)."""
    pull = open_ * 12
    for (x, L, ph, ramp, r0, curl) in TENDRILS:
        y0 = SPRING - int(math.sqrt(max(0, R_IN ** 2 - (x - CX) ** 2))) + 1
        side = -1 if x < CX else 1
        hook = side * pull * (0.9 if abs(x - CX) > 12 else 1.4)
        LL = L + (reach * (GROUND - 8 - (y0 + L)) * (0.95 if r0 > 1.7 else 0.4) if reach > 0 else reach * L) + slack * 10
        pts = tendril_pts(x, y0, LL, t, ph, 1.8 + slack * 2, hook, curl)
        root(b, pts, r0, 0.6, ramp, dark + (1 if ramp == BARK else 0), 0,
             glow=[(0.93, 1.0, 5 if reach > 0.7 else 4)] if reach > 0.3 and r0 > 1.7 else None)


def heart(b, pulse=0, bare=0.0, dark=0, dim=0):
    """The heart: teal light the size of a head, and the cage of roots round
    it. bare 0..1 opens the cage; dim 0..3 puts the light out (dying)."""
    hx, hy = HEART
    hy = hy - int(round(bare * 3))
    rx = 10 + (1 if pulse >= 2 else 0) + int(bare * 1.5)
    ry = 13 + (1 if pulse >= 1 else 0) + int(bare * 1.5)
    one = Buf(b.w, b.h)
    if dim < 3:
        ys, xs = np.mgrid[0:b.h, 0:b.w]
        # a seed shape: fuller below, a point at the top where it hangs
        yy = (ys - hy) / ry
        wid = rx * np.where(yy < 0, 1.0 + yy * 0.35, 1.0 - yy * yy * 0.15)
        d = ((xs - hx) / np.maximum(0.5, wid)) ** 2 + yy ** 2
        m = d <= 1.0
        dl = ((xs - hx + rx * 0.35) / rx) ** 2 + ((ys - hy + ry * 0.35) / ry) ** 2
        s = np.full(m.shape, 3.0)
        s = np.where(dl < 0.40, 4, s)
        s = np.where(dl < 0.10, 5, s)
        s = np.where(d > 0.60, 2, s)
        s = np.where((d > 0.55) & (xs > hx) & (ys > hy - 2), 1, s)
        s = s - dim
        put(one, m, LIGHT if dim < 2 else VOID, np.clip(s, 1, 5))
        if dim == 0:
            # the core, and the seam down the middle: the copy that did not close
            one.rect(hx - 1, hy - 2 - pulse, hx + 1, hy + 3 + pulse, LIGHT, 5)
            one.rect(hx - 2, hy, hx + 2, hy + 1, LIGHT, 5)
            for y in range(hy - ry + 3, hy + ry - 2):
                if (y - hy) % 4 != 0 and abs(y - hy) > 4:
                    one.px(hx + 3, y, LIGHT, 2)
        one.outline()
    b.blit(one)
    # the cage: a few roots wrapping the heart, closing beneath it into a tail
    cage = Buf(b.w, b.h)
    o = bare
    top = SPRING - R_IN + 1
    for (side, ramp, w0, k) in ((-1, ROOT, 1.8, 1.0), (1, BARK, 1.8, 1.0)):
        sx = side * (rx + 2 + o * 15) * k
        pts = [(hx + side * 2, top), (hx + side * (3 + o * 8), hy - ry - 1 - o * 5),
               (hx + sx, hy - 4 - o * 4), (hx + sx * 0.9, hy + 5 - o * 3),
               (hx + side * (3 + o * 10), hy + ry + 1 - o * 5)]
        if o < 0.5:
            pts.append((hx - side * 2, hy + ry + 6))
        root(cage, pts, w0, 1.0, ramp, dark + (1 if ramp == BARK else 0), 0)
    if o < 0.5:
        # one root across the face of it, and the tail the cage closes into
        root(cage, [(hx - rx + 1, hy - 7), (hx - 2, hy - 1), (hx + 3, hy + 6), (hx + rx - 1, hy + 9)], 1.3, 1.0, ROOT, dark, 0)
        root(cage, [(hx, hy + ry + 5), (hx + 2, hy + ry + 13), (hx - 1, hy + ry + 22)], 1.8, 0.6, ROOT, dark, 0)
    b.blit(cage)


def veil(fr=0, level=1):
    """The light that fills the span while it remembers: thin bright lines
    drifting up through a dim teal, like a picture seen through water."""
    b = Buf(FW, FH)
    ys, xs = np.mgrid[0:FH, 0:FW]
    d = np.sqrt((xs - CX) ** 2 + (ys - SPRING) ** 2)
    span = ((d < R_IN - 1) & (ys <= SPRING)) | ((xs > CX - R_IN) & (xs < CX + R_IN) & (ys > SPRING) & (ys < GROUND - 15))
    line = ((ys + fr * 2) % 7 == 0) & ((xs * 3 + ys) % 11 != 0)
    dots = ((ys + fr * 2) % 7 == 3) & ((xs + ys // 7) % 4 == 0)
    put(b, span & line, LIGHT, 3 + (1 if level >= 2 else 0))
    put(b, span & dots, LIGHT, 2)
    # the edge of the span lit
    rim = span & ~(_nb(span, 1, 0) & _nb(span, -1, 0) & _nb(span, 0, -1))
    put(b, rim, LIGHT, 4)
    return b


# ---------------------------------------------------------------- frames of the boss

ANIMS = [
    ('sleep', 2, 2, True),
    ('wake', 6, 6, False),
    ('idle', 4, 4, True),
    ('call', 3, 8, True),          # winding up the root arms (slam, sweep)
    ('reach', 3, 8, True),         # winding up the spikes: the tendrils go down into the floor
    ('send', 4, 10, False),        # sending back the shots it caught
    ('remember', 4, 8, True),      # the span shows a memory
    ('bare', 4, 6, True),          # the heart is bare
    ('hit', 1, 8, False),
    ('death', 8, 6, False),
]


def arch_frame(anim, i, crack=0):
    b = Buf(FW, FH)
    t = 0.0
    strain = reach = open_ = slack = 0.0
    pulse = 0
    dark = 0
    dim = 0
    glow = 1
    jx = 0
    show_veil = None
    if anim == 'sleep':
        dim, glow = 2, 0
        t = i * 0.12
    elif anim == 'wake':
        dim = [2, 2, 1, 1, 0, 0][i]
        glow = [0, 0, 1, 1, 1, 2][i]
        pulse = [0, 0, 0, 1, 2, 1][i]
        t = i / 6.0
        show_veil = [None, None, None, 1, 2, 1][i]
    elif anim == 'idle':
        t = i / 4.0
        pulse = [0, 1, 2, 1][i]
    elif anim == 'call':
        t = 0.1
        reach = [-0.3, -0.5, -0.55][i]
        strain = [0.5, 1.0, 1.0][i]
        pulse = [1, 2, 2][i]
        glow = 2
        jx = [0, 1, -1][i]
    elif anim == 'reach':
        t = i / 3.0
        reach = [0.4, 0.8, 1.0][i]
        pulse = [1, 1, 2][i]
    elif anim == 'send':
        pulse = [2, 2, 1, 0][i]
        open_ = [0.0, 0.25, 0.1, 0.0][i]
        glow = 2
        t = 0.3
    elif anim == 'remember':
        t = i / 4.0
        pulse = 1
        glow = 2
        show_veil = 1 + (i % 2)
    elif anim == 'bare':
        t = i / 4.0
        open_ = 1.0
        pulse = [1, 2, 2, 1][i]
    elif anim == 'hit':
        t = 0.2
        pulse = 2
        jx = 1
        open_ = 0.15
    elif anim == 'death':
        slack = [0.2, 0.5, 0.8, 1.0, 1.0, 1.0, 1.0, 1.0][i]
        dim = [0, 1, 2, 3, 3, 3, 3, 3][i]
        glow = [1, 1, 0, 0, 0, 0, 0, 0][i]
        open_ = [0.3, 0.6, 0.8, 1.0, 1.0, 1.0, 1.0, 1.0][i]
        jx = [0, 1, -1, 1, 0, 0, 0, 0][i]
    seam = 1 if anim == 'sleep' else 5 if anim == 'call' or (anim == 'send' and i < 2) else 4 if anim in ('remember', 'bare') else 2
    st = stone_arch(crack=crack if anim != 'death' else 2, dark=1 if anim == 'sleep' else 0, seam=seam)
    if anim == 'death' and i >= 3:
        st = fallen_arch(i - 5)
        b.blit(st)
        seed = Buf(FW, FH)
        sy = [0, 0, 0, HEART[1] + 6, GROUND - 22, GROUND - 6, GROUND - 6, GROUND - 6][i]
        seed.ellipse(CX + 4, sy, 7, 5, VOID, 2)
        seed.px(CX + 3, sy - 2, VOID, 4)
        seed.outline()
        b.blit(seed)
        return b
    if show_veil:
        b.blit(veil(i, show_veil))
    b.blit(st.shifted(jx, 0) if jx else st)
    span_roots(b, t, open_, reach, dark, slack)
    heart(b, pulse, open_, dark, dim)
    arch_roots(b, t, strain, dark, slack, glow, feet=(anim == 'call' and i >= 1))
    return b


def fallen_arch(k):
    """The ring gives way: k 0..2."""
    b = Buf(FW, FH)
    st = stone_arch(crack=2)
    # the piers stay; the ring comes down in a heap between them
    keep = Buf(FW, FH)
    ys, xs = np.mgrid[0:FH, 0:FW]
    if k == -2:
        # the keystone and its neighbours drop out of the crown
        m = (st.ramp != EMPTY) & ~((np.abs(xs - CX) < 17) & (ys < SPRING - R_IN + 6))
    elif k == -1:
        # the crown is gone; the haunches hang on
        m = (st.ramp != EMPTY) & ((ys > SPRING - 26) | (np.abs(xs - CX) > 48))
    else:
        m = (st.ramp != EMPTY) & ((ys > SPRING + 4 + k * 6) | ((xs < CX - R_IN - 4) & (ys > SPRING - 20 + k * 14)) | ((xs > CX + R_IN + 4) & (ys > SPRING - 14 + k * 16)))
    keep.ramp[m] = st.ramp[m]
    keep.shade[m] = st.shade[m]
    b.blit(keep)
    heap = Buf(FW, FH)
    if k < 0:
        # blocks of the crown in the air, falling through the span
        for j in range(3 if k == -2 else 6):
            x = CX - 18 + (h(j, 11) % 36) - 4
            y = (SPRING - R_IN + 10 + j * 9) if k == -2 else (SPRING - 10 + (h(j, 12) % 50))
            heap.rect(x, y, x + 8, y + 6, STONE, 3 - (j % 2))
            heap.hline(x, x + 8, y, STONE, 4)
        edges(heap)
        heap.outline()
        b.blit(heap)
        if k == -2:
            arch_roots(b, 0.0, 0.0, 1, 1.0, 0)
        else:
            fallen_roots(b, 0)
        return b
    for j in range(9 + k * 3):
        x = CX - 40 + (h(j, 7) % 80)
        y = GROUND - 6 - (h(j, 8) % (10 + k * 4))
        w = 7 + h(j, 9) % 6
        hh = 5 + h(j, 10) % 4
        heap.rect(x, y, x + w, y + hh, STONE, 3 - (j % 2))
        heap.hline(x, x + w, y, STONE, 4)
    edges(heap)
    heap.outline()
    b.blit(heap)
    fallen_roots(b, k)
    return b


def fallen_roots(b, k):
    """With the ring gone the great roots have nothing to climb: they fall
    across the heap, grey and slack."""
    drop = 10 + k * 10
    root(b, [(CX - R_OUT - 15, GROUND), (CX - R_OUT - 4, GROUND - 26), (CX - R_OUT + 11, SPRING + 44),
             (CX - R_OUT + 6, SPRING + 16 + k * 4), (CX - 40, SPRING + 10 + drop), (CX - 10, GROUND - 22 + k * 3),
             (CX + 18, GROUND - 8)], 6.0, 1.6, ROOT, 1, 5, 1)
    root(b, [(CX + R_OUT + 15, GROUND), (CX + R_OUT + 4, GROUND - 24), (CX + R_OUT - 11, SPRING + 40),
             (CX + R_OUT - 5, SPRING + 12 + k * 4), (CX + 42, SPRING + 14 + drop), (CX + 12, GROUND - 16 + k * 2),
             (CX - 14, GROUND - 4)], 5.4, 1.4, BARK, 1, 5, 2)
    for (pts, r0, ramp) in (
            ([(CX - R_OUT + 4, GROUND - 17), (CX - R_OUT - 2, GROUND - 8), (CX - R_OUT - 10, GROUND - 1)], 2.4, BARK),
            ([(CX + R_IN + 1, GROUND - 16), (CX + R_IN - 5, GROUND - 6), (CX + R_IN - 12, GROUND - 1)], 2.0, BARK)):
        root(b, pts, r0, 0.8, ramp, 1, 0)


def crack_overlay():
    """Cracks with light in them, laid over the arch once it is breaking."""
    full = stone_arch(crack=2)
    base = stone_arch(crack=0)
    b = Buf(FW, FH)
    diff = (full.ramp != base.ramp) | (full.shade != base.shade)
    m = diff & (full.ramp != EMPTY) & ((full.ramp == LIGHT) | (full.ramp == DARK))
    b.ramp[m] = full.ramp[m]
    b.shade[m] = full.shade[m]
    return b


def boss_frame(anim, i):
    return arch_frame(anim, i)


# ---------------------------------------------------------------- a root arm

AW, AH = 92, 100
AX, AG = 42, 94        # its root in the floor


def hole(b, cx, cy, size=1.0, fr=0):
    """Where an arm has come up: the weave torn open, dark below."""
    if size <= 0:
        return
    one = Buf(b.w, b.h)
    one.ellipse(cx, cy, 11 * size, 4 * size, DARK, 1)
    one.ellipse(cx - 1, cy - 1, 8 * size, 2.6 * size, DARK, 0)
    # broken strands of the weave round the lip
    for k in range(9):
        a = k / 9.0 * math.tau + 0.3
        x = cx + math.cos(a) * (12 * size)
        y = cy + math.sin(a) * (4.6 * size)
        L = 2 + h(k, fr) % 3
        dx = math.cos(a) * L
        one.line(x, y, x + dx, y + math.sin(a) * L * 0.4, WEAVE, 3 if math.sin(a) < 0 else 2)
    one.outline()
    b.blit(one)


def claw(b, wx, wy, ang, spread=1.0, curl=0.0, dark=0, glow=4):
    """The hand: four root fingers splaying from a knot of rootglass."""
    one = Buf(b.w, b.h)
    for k, (off, L, ramp) in enumerate(((-0.9, 15, ROOT), (-0.3, 19, ROOT), (0.3, 17, BARK), (0.85, 13, ROOT))):
        a = ang + off * 0.55 * spread
        c = a + curl * (1 if off > 0 else -1) * 0.9 - curl * 0.5
        p1 = (wx + math.cos(a) * L * 0.55, wy + math.sin(a) * L * 0.55)
        p2 = (p1[0] + math.cos(c) * L * 0.5, p1[1] + math.sin(c) * L * 0.5)
        tube(one, [(wx, wy), p1, p2], 2.0, 0.6, ramp, 3, dark + (1 if ramp == BARK else 0), 0)
    one.outline()
    b.blit(one)
    knot = Buf(b.w, b.h)
    knot.ellipse(wx, wy, 4.2, 3.6, BARK, 3 - dark)
    knot.ellipse(wx - 1, wy - 1, 2, 1.6, LIGHT, glow)
    knot.px(wx - 1, wy - 1, LIGHT, 5)
    knot.outline()
    b.blit(knot)


def arm_path(height, lean=0.0, bend=0.0, t=0.0):
    """Control points from the floor up: `lean` tips the top over (degrees,
    positive toward the right), `bend` puts an S in it."""
    pts = []
    for k in range(6):
        u = k / 5.0
        a = math.radians(lean) * (u ** 1.4)
        x = AX + math.sin(a) * height * u + math.sin(u * math.pi * 1.6 + t * math.tau) * bend * u
        y = AG - math.cos(a) * height * u
        pts.append((x, y))
    return pts


def arm(height, lean=0.0, bend=0.0, t=0.0, spread=1.0, curl=0.0, hole_size=1.0, dust=0, dark=0, glow=4, hand=True, flat=False):
    b = Buf(AW, AH)
    hole(b, AX, AG - 1, hole_size)
    if height <= 2:
        return b
    pts = arm_path(height, lean, bend, t)
    if flat:
        pts = [(AX, AG), (AX + 10, AG - 8), (AX + 24, AG - 6), (AX + 34, AG - 3)]
    r0 = 6.5 if height > 20 else 3 + height * 0.18
    one = Buf(AW, AH)
    tube(one, pts, r0, 2.6, ROOT, 3, dark, 5, 3, glow=[(0.35, 0.42, glow - 1), (0.7, 0.74, glow)])
    # a second, darker root twisting round the first
    twist = []
    for k, (x, y) in enumerate(smooth(pts)):
        if k % 3:
            continue
        u = k / max(1, len(smooth(pts)) - 1)
        twist.append((x + math.sin(u * 9 + 1) * r0 * 0.7 * (1 - u * 0.5), y))
    if len(twist) >= 3 and height > 24:
        tube(one, twist[:max(3, int(len(twist) * 0.75))], 2.2, 1.0, BARK, 3, dark + 1, 0, curve=False)
    one.outline()
    b.blit(one)
    if hand and height > 18:
        ex, ey = smooth(pts)[-1]
        px_, py_ = smooth(pts)[-4]
        ang = math.atan2(ey - py_, ex - px_)
        claw(b, ex, ey, ang, spread, curl, dark, glow)
    if dust:
        d = Buf(AW, AH)
        for k in range(5 + dust * 2):
            x = AX + (h(k, 31) % 30) - 15
            y = AG - 2 - (h(k, 32) % (3 + dust * 3))
            d.rect(x, y, x + 1, y, LOAM if k % 2 else WEAVE, 3)
        b.blit(d)
    return b


def slam_frame(k):
    """The arm comes down to the right; the hand lands about 28 px out."""
    b = Buf(AW, AH)
    hole(b, AX, AG - 1, 1.0)
    if k == 0:
        pts = [(AX, AG), (AX + 4, AG - 30), (AX + 16, AG - 50), (AX + 32, AG - 52)]
        ang, curl = 0.6, 0.2
    elif k == 1:
        pts = [(AX, AG), (AX + 6, AG - 22), (AX + 20, AG - 26), (AX + 34, AG - 10)]
        ang, curl = 1.4, 0.0
    else:
        pts = [(AX, AG), (AX + 6, AG - 16), (AX + 20, AG - 14), (AX + 30, AG - 4)]
        ang, curl = 1.0, -0.4
    one = Buf(AW, AH)
    tube(one, pts, 6.5, 2.8, ROOT, 3, 0, 5, 3, glow=[(0.35, 0.42, 3), (0.7, 0.74, 4)])
    one.outline()
    b.blit(one)
    ex, ey = smooth(pts)[-1]
    claw(b, ex, ey, ang, 1.3, curl, 0, 5)
    if k >= 1:
        d = Buf(AW, AH)
        for j in range(10):
            a = j / 10 * math.pi + math.pi
            r = 10 + k * 5
            d.rect(ex + 6 + math.cos(a) * r, AG - 3 + math.sin(a) * r * 0.35, ex + 7 + math.cos(a) * r, AG - 3 + math.sin(a) * r * 0.35, WEAVE if j % 2 else LOAM, 4 if j % 3 else 2)
        b.blit(d)
    return b


ARM_ANIMS = [
    ('emerge', 4, 14, False),
    ('sway', 4, 5, True),
    ('raise', 3, 8, False),        # the slam is coming: it rears back
    ('slam', 3, 14, False),
    ('stuck', 2, 4, True),         # after a slam the hand is in the floor
    ('sink', 3, 10, False),
    ('hit', 1, 8, False),
]


def arm_frame(anim, i):
    if anim == 'emerge':
        return arm([8, 28, 52, 66][i], [10, 4, -4, 0][i], 2, 0, [0.4, 0.6, 0.9, 1.0][i], 0.6 - i * 0.15, 1.0, [3, 2, 1, 0][i])
    if anim == 'sway':
        return arm(66 + [0, 1, 0, -1][i], [0, 3, 1, -2][i], 3, i / 4.0, 1.0 + [0, 0.1, 0.2, 0.1][i], 0.1)
    if anim == 'raise':
        return arm([68, 70, 70][i], [-14, -24, -30][i], 4, 0.25, 1.4 + i * 0.2, 0.15, glow=5)
    if anim == 'slam':
        return slam_frame(i)
    if anim == 'stuck':
        b = slam_frame(2)
        if i == 1:
            # the hand works at the floor it is caught in
            b = slam_frame(2)
            b.px(AX + 33, AG - 2, LIGHT, 5)
            b.px(AX + 36, AG - 4, WEAVE, 4)
        return b
    if anim == 'sink':
        return arm([46, 24, 6][i], [4, 8, 0][i], 2, 0, 0.5, 0.8, [1.0, 0.9, 0.6][i], [0, 1, 2][i])
    if anim == 'hit':
        return arm(64, -6, 2, 0.1, 0.8, 0.5, glow=5)
    return arm(66)


# ---------------------------------------------------------------- spikes and the lash

def spike(stage):
    """A cluster of root thorns out of the floor. 0 the weave splits, 1
    halfway, 2 and 3 full, 4 going back down."""
    b = Buf(24, 32)
    cx, gy = 12, 28
    hole(b, cx, gy, [0.45, 0.6, 0.7, 0.7, 0.55][stage])
    hgt = [0, 12, 22, 21, 9][stage]
    if hgt:
        for k, (dx, f, ramp) in enumerate(((-4, 0.7, BARK), (4, 0.8, ROOT), (0, 1.0, ROOT))):
            one = Buf(24, 32)
            top = gy - hgt * f
            lean = dx * 0.6
            pts = [(cx + dx, gy), (cx + dx * 0.8 + lean * 0.3, gy - hgt * f * 0.5), (cx + dx * 0.4 + lean, top)]
            tube(one, pts, 3.0 if k == 2 else 2.4, 0.4, ramp, 3, 1 if ramp == BARK else 0, 0, curve=False,
                 glow=[(0.88, 1.0, 5)] if k == 2 and stage in (2, 3) else None)
            one.outline()
            b.blit(one)
    if stage == 0:
        b.px(cx - 1, gy - 1, LIGHT, 4)
        b.px(cx + 2, gy, LIGHT, 3)
    return b


def lash(fr=0):
    """A stretch of the sweeping root, lying along the ground."""
    b = Buf(20, 14)
    pts = [(0, 8 + fr), (7, 6 - fr), (13, 8 + fr), (19, 7 - fr)]
    tube(b, pts, 3.2, 3.0, ROOT, 3, 0, 5, fr)
    b.outline()
    return b


def lash_tip(fr=0):
    b = Buf(24, 18)
    pts = [(0, 9), (8, 8 - fr), (15, 9 + fr)]
    tube(b, pts, 3.2, 1.4, ROOT, 3, 0, 5)
    claw(b, 15, 9 + fr, 0.0, 1.2, 0.3 * (1 if fr else -1), 0, 5)
    return b


def mote(fr=0):
    """A shot it caught, held in the span: a bead of teal with a dark ring."""
    b = Buf(7, 7)
    b.ellipse(3, 3, 2.2, 2.2, LIGHT, 3 + (fr % 2))
    b.px(2, 2, LIGHT, 5)
    b.outline()
    return b


# ---------------------------------------------------------------- what the memories bring

def to_ghost(img, alpha=200, pal=PAL, step=2, ink=False):
    """A memory: the shape of something remembered, in teal light, with the
    lines a little loose (every other row faint)."""
    a = np.array(img.convert('RGBA')).astype(np.int32)
    lum = (a[..., 0] * 3 + a[..., 1] * 6 + a[..., 2]) / 10.0
    m = a[..., 3] > 0
    ramp = pal[LIGHT]
    out = np.zeros_like(a)
    shade = np.clip((lum / 255.0 * 4.6 + 0.3).astype(int), 1, 5)
    edge = m & ~(_nb(m, 1, 0) & _nb(m, -1, 0) & _nb(m, 0, 1) & _nb(m, 0, -1))
    for s_ in range(6):
        sel = m & (shade == s_)
        out[sel, 0], out[sel, 1], out[sel, 2] = ramp[s_]
    out[edge, 0], out[edge, 1], out[edge, 2] = ramp[1]
    al = np.where(m, alpha, 0)
    ys = np.arange(a.shape[0])[:, None]
    al = np.where(m & (ys % step == 1), alpha * 0.55, al)
    al = np.where(edge, 255, al)
    out[..., 3] = al.astype(np.int32)
    if ink:
        ring = ~m & (_nb(m, 1, 0) | _nb(m, -1, 0) | _nb(m, 0, 1) | _nb(m, 0, -1))
        out[ring, 0], out[ring, 1], out[ring, 2] = INK_RAMP[0]
        out[ring, 3] = 255
    return Image.fromarray(out.astype(np.uint8), 'RGBA')


def harrow_ghost(fr=0):
    import os
    here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    src = Image.open(os.path.join(here, 'build', 'boss', 'harrow.png')).convert('RGBA')
    cell = src.crop((fr * 120, 0, fr * 120 + 120, 96))
    g = to_ghost(cell, 215)
    return g


def door(stage, fr=0):
    """One of a pair of doors, as the span remembers them: a small arch of
    light. stage 0..2 rising, 3 open (fr shimmers the veil)."""
    b = Buf(40, 54)
    cx, gy = 20, 50
    rise = [0.3, 0.6, 0.85, 1.0][stage]
    top = int(gy - 44 * rise)
    one = Buf(40, 54)
    # piers
    one.rect(cx - 15, top + 14, cx - 10, gy, STONE, 3)
    one.rect(cx + 10, top + 14, cx + 15, gy, STONE, 2)
    ys, xs = np.mgrid[0:54, 0:40]
    d = np.sqrt((xs - cx) ** 2 + (ys - (top + 15)) ** 2)
    put(one, (d <= 15) & (d >= 10) & (ys <= top + 15), STONE, 3)
    put(one, (d <= 15) & (d >= 13.6) & (ys <= top + 15) & (xs < cx + 4), STONE, 4)
    for x in (cx - 15, cx + 10):
        for y in range(top + 20, gy, 7):
            one.hline(x, x + 5, y, STONE, 1)
    one.rect(cx - 3, top - 1, cx + 3, top + 4, STONE, 4)
    one.rect(cx - 1, top + 1, cx + 1, top + 2, LIGHT, 5)
    one.outline()
    b.blit(one)
    if stage == 3:
        v = Buf(40, 54)
        span = ((d < 10) & (ys <= top + 15)) | ((xs > cx - 10) & (xs < cx + 10) & (ys > top + 15) & (ys < gy))
        put(v, span & ((ys + fr * 2) % 5 == 0), LIGHT, 4)
        put(v, span & ((ys + fr * 2) % 5 == 2) & ((xs + fr) % 3 == 0), LIGHT, 2)
        b.blit(v)
    return b


def furrow(v=0):
    """A furrow the ghost harvester left in the weave."""
    b = Buf(18, 10)
    b.ellipse(9, 5, 8, 2.6, LOAM, 2)
    b.ellipse(9, 5, 6, 1.4, DARK, 1)
    for x in range(2, 16, 3):
        b.px(x, 2 + (x + v) % 2, WEAVE, 4)
        b.px(x + 1, 8 - (x + v) % 2, WEAVE, 2)
    b.px(9 + v, 5, LIGHT, 2)
    return b


def bramble(fr=0):
    """Root thorns along the fence the wind drives you into."""
    b = Buf(32, 26)
    for k, (x, hgt, ramp) in enumerate(((5, 14, BARK), (12, 20, ROOT), (19, 16, BARK), (26, 19, ROOT), (9, 9, ROOT), (22, 10, ROOT))):
        one = Buf(32, 26)
        sw = math.sin(fr * 1.7 + k) * 1.5
        pts = [(x, 24), (x + sw * 0.5, 24 - hgt * 0.5), (x + sw + (k % 2) * 2 - 1, 24 - hgt)]
        tube(one, pts, 2.4, 0.4, ramp, 3, 1 if ramp == BARK else 0, 0, curve=False)
        # thorns
        for j in range(2):
            yy = 24 - hgt * (0.35 + j * 0.3)
            one.px(x + 2 + (j % 2) * -4, yy, ROOT, 5)
        one.outline()
        b.blit(one)
    return b


def fluff(fr=0):
    """A seed on the wind."""
    b = Buf(9, 7)
    b.px(4, 3, ROOT, 4)
    for k in range(4):
        a = k * math.pi / 2 + fr * 0.4
        b.px(4 + round(math.cos(a) * 2), 3 + round(math.sin(a) * 2), ROOT, 5 if k == 0 else 3)
    return b


def shards(fr=0):
    """The copy breaking: dark glass flying apart."""
    b = Buf(32, 32)
    for k in range(9):
        a = k / 9 * math.tau + 0.4
        r = 3 + fr * 4 + (k % 3)
        x, y = 16 + math.cos(a) * r, 18 + math.sin(a) * r * 0.8 - fr
        b.rect(x, y, x + 1, y + (k % 2), DARK, 3)
        b.px(x, y, LIGHT, 4 if fr < 2 else 2)
    if fr < 3:
        b.outline()
    return b


# ---------------------------------------------------------------- effects

def flare(fr=0):
    b = Buf(28, 28)
    r = [4, 8, 11, 13][fr]
    for k in range(10):
        a = k / 10 * math.tau + fr * 0.2
        r1 = r * (0.5 if k % 2 else 1.0)
        b.line(14 + math.cos(a) * (r1 * 0.3), 14 + math.sin(a) * (r1 * 0.3), 14 + math.cos(a) * r1, 14 + math.sin(a) * r1, LIGHT, 5 if fr < 2 else 3)
    if fr < 2:
        b.ellipse(14, 14, 3 - fr, 3 - fr, LIGHT, 5)
    return b


def dust(fr=0):
    b = Buf(36, 22)
    for k in range(7):
        x = 6 + k * 4 + (h(k, 41) % 3)
        r = 2.5 + fr * 1.3 - (k % 2)
        y = 16 - fr * 2 - (h(k, 42) % 3)
        if r > 0.5:
            b.ellipse(x, y, r, r * 0.8, LOAM if k % 3 else WEAVE, 4 - (fr >= 2) - (k % 2))
    if fr < 3:
        b.outline()
    return b


def falling_stone(fr=0):
    b = Buf(16, 14)
    b.rect(3, 3 + fr, 12, 10 + fr - 1, STONE, 3)
    b.hline(3, 12, 3 + fr, STONE, 5)
    b.vline(12, 4 + fr, 9 + fr, STONE, 2)
    b.px(6, 6 + fr, STONE, 2)
    b.px(9, 5 + fr, LIGHT, 3)
    b.outline()
    return b


# ---------------------------------------------------------------- the memories the span shows

MW, MH = 64, 64


def mem_harrow():
    import os
    here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    img = Image.open(os.path.join(here, 'build', 'boss', 'harrow.png')).convert('RGBA').crop((0, 0, 120, 96))
    # the harvester, small, coming at you
    small = img.crop((4, 20, 116, 92)).resize((56, 36), Image.NEAREST)
    out = Image.new('RGBA', (MW, MH), (0, 0, 0, 0))
    out.alpha_composite(small, (4, 22))
    return out


def mem_bell():
    b = Buf(MW, MH)
    cx = 32
    b.rect(cx - 1, 8, cx + 1, 14, STONE, 3)
    for y in range(14, 46):
        u = (y - 14) / 32.0
        w = 6 + u * u * 16
        b.hline(int(cx - w), int(cx + w), y, LIGHT, 3)
        b.px(int(cx - w), y, LIGHT, 4)
    b.hline(cx - 23, cx + 23, 46, LIGHT, 5)
    b.hline(cx - 22, cx + 22, 47, LIGHT, 2)
    b.ellipse(cx, 50, 3, 3, LIGHT, 4)
    for k in range(3):
        r = 26 + k * 4
        for j in range(18):
            a = math.pi * 0.15 + j / 17 * math.pi * 0.7
            if j in (8, 9, 10) and k == 1:
                continue
            b.px(cx + math.cos(a) * r, 30 + math.sin(a) * r * 0.5, LIGHT, 2 + (k == 0))
    b.outline(ramp_override=LIGHT, shade=1)
    return b


def mem_vane():
    b = Buf(MW, MH)
    cx = 32
    b.vline(cx, 14, 58, LIGHT, 3)
    b.hline(cx - 22, cx + 22, 26, LIGHT, 3)
    for k in range(4):
        b.line(cx + 22 - k, 26 - k, cx + 22 - k, 26 + k, LIGHT, 4)
    b.rect(cx - 24, 23, cx - 20, 29, LIGHT, 4)
    # the rooster
    b.ellipse(cx - 2, 14, 7, 4, LIGHT, 3)
    b.ellipse(cx + 5, 10, 2.5, 2.5, LIGHT, 4)
    b.px(cx + 8, 10, LIGHT, 5)
    b.line(cx - 9, 13, cx - 13, 7, LIGHT, 4)
    for y in range(36, 60, 6):
        b.line(4, y, 22, y - 3, LIGHT, 2)
        b.line(42, y + 2, 60, y - 1, LIGHT, 2)
    b.outline(ramp_override=LIGHT, shade=1)
    return b


def mem_doors():
    out = Image.new('RGBA', (MW, MH), (0, 0, 0, 0))
    d = door(3, 0).image(PAL)
    small = d.resize((24, 32), Image.NEAREST)
    out.alpha_composite(small, (3, 24))
    out.alpha_composite(small, (37, 24))
    dd = ImageDraw.Draw(out)
    c = PAL[LIGHT][4]
    for x in range(26, 38, 3):
        dd.point((x, 40), fill=c + (255,))
    return out


def mem_self():
    """A figure about the player's shape, and the same figure turned round
    across a line: the reflection."""
    one = Buf(MW, MH)
    cx = 17
    one.ellipse(cx, 22, 5, 5.5, LIGHT, 4)
    one.rect(cx - 5, 28, cx + 5, 42, LIGHT, 3)
    one.rect(cx - 4, 43, cx - 1, 54, LIGHT, 2)
    one.rect(cx + 1, 43, cx + 4, 54, LIGHT, 2)
    one.rect(cx + 6, 31, cx + 13, 33, LIGHT, 4)      # the arm and the gun, pointing across
    one.px(cx + 2, 21, LIGHT, 5)
    b = Buf(MW, MH)
    b.blit(one)
    other = one.flipped()
    other.recolor(LIGHT, LIGHT)
    for y in range(MH):
        for x in range(MW):
            g = other.get(x, y)
            if g:
                b.px(x, y, LIGHT, max(1, g[1] - 1))
    for y in range(14, 58, 3):
        b.px(31, y, LIGHT, 5)
        b.px(32, y + 1, LIGHT, 3)
    b.outline(ramp_override=LIGHT, shade=1)
    return b


def memory_frames():
    out = []
    for m in (mem_harrow(), mem_bell(), mem_vane(), mem_doors(), mem_self()):
        img = m if isinstance(m, Image.Image) else m.image(PAL)
        out.append(to_ghost(img, 255, step=99, ink=True))
    return out


# ---------------------------------------------------------------- the floor

def weave_tile(v=0):
    """Woven root, in a loose basket weave: two strands to a cell, the cells
    turning over and under. Kept low in contrast so that what is drawn on
    it (marked ground above all) reads first."""
    b = Buf(16, 16)
    b.rect(0, 0, 15, 15, WEAVE, 1)
    for cy in range(2):
        for cx in range(2):
            horiz = (cx + cy) % 2 == 0
            x0, y0 = cx * 8, cy * 8
            for k in range(2):
                if horiz:
                    y = y0 + k * 4
                    b.rect(x0, y, x0 + 7, y + 2, WEAVE, 2)
                    b.hline(x0 + 1, x0 + 6, y, WEAVE, 3)
                    b.px(x0 + 2 + (k * 3 + cx) % 4, y + 1, WEAVE, 3)
                else:
                    x = x0 + k * 4
                    b.rect(x, y0, x + 2, y0 + 7, WEAVE, 2)
                    b.vline(x, y0 + 1, y0 + 6, WEAVE, 3)
                    b.px(x + 1, y0 + 2 + (k * 3 + cy) % 4, WEAVE, 3)
    # variants: a paler strand, a knot, a seep of teal, a gap, a few bright fibres
    if v == 1:
        b.rect(0, 9, 7, 10, ROOT, 1)
        b.hline(1, 6, 8, ROOT, 2)
    elif v == 2:
        b.ellipse(11, 4, 2, 1.5, BARK, 2)
        b.px(10, 3, BARK, 3)
    elif v == 3:
        b.px(4, 13, LIGHT, 2)
        b.px(5, 13, LIGHT, 1)
        b.px(12, 5, LIGHT, 1)
    elif v == 4:
        b.rect(9, 9, 10, 12, DARK, 2)
    elif v == 5:
        for x in range(1, 16, 5):
            b.px(x, (x * 3) % 16, WEAVE, 4)
    return b


def loam_tile(v=0):
    """Outside the round floor: bare dark ground with root ends in it."""
    b = Buf(16, 16)
    b.rect(0, 0, 15, 15, LOAM, 2)
    for k in range(10):
        x, y = h(k + v * 17, 51) % 16, h(k + v * 17, 52) % 16
        b.px(x, y, LOAM, 3 if k % 3 else 1)
    if v == 1:
        b.line(3, 4, 8, 6, BARK, 2)
        b.px(8, 6, BARK, 3)
    elif v == 2:
        b.line(10, 11, 14, 9, ROOT, 1)
        b.px(2, 13, LIGHT, 1)
    return b


def rim(kind=0):
    """The edge of the round floor: the weave fraying out into loose strands."""
    b = Buf(28, 16)
    for k in range(5):
        x = 4 + k * 5 + (h(k, kind) % 2)
        L = 5 + h(k, kind + 9) % 6
        ang = -math.pi / 2 + (k - 2) * 0.38 + ((h(k, kind + 3) % 5) - 2) * 0.08
        pts = [(x, 13), (x + math.cos(ang) * L * 0.5 + (k % 2), 13 + math.sin(ang) * L * 0.5), (x + math.cos(ang) * L, 13 + math.sin(ang) * L)]
        tube(b, pts, 1.2, 0.5, WEAVE if k % 3 else BARK, 2, 0, 0)
    b.outline(shade=0)
    return b


def knot(kind=0):
    """A knot of old root in the floor, flat."""
    b = Buf(34, 20)
    for k in range(4):
        a = k * 1.6 + kind
        pts = [(17, 10), (17 + math.cos(a) * 8, 10 + math.sin(a) * 4), (17 + math.cos(a + 0.4) * 15, 10 + math.sin(a + 0.4) * 7)]
        tube(b, pts, 2.4, 0.7, BARK if k % 2 else WEAVE, 3, 0, 0)
    b.ellipse(17, 10, 4, 2.5, BARK, 3)
    b.px(16, 9, LIGHT, 3 if kind else 2)
    b.outline()
    return b


def foot():
    """The arch's own foot: its roots spreading over the floor in front of it."""
    b = Buf(240, 56)
    cx, gy = 120, 8
    for k, (dx, L, ang, ramp, r0) in enumerate((
            (-78, 46, 2.5, ROOT, 3.0), (-70, 38, 2.0, BARK, 2.6), (-50, 30, 1.7, ROOT, 2.2), (-34, 24, 1.3, BARK, 1.8),
            (78, 48, 0.6, BARK, 3.0), (70, 36, 1.1, ROOT, 2.6), (50, 28, 1.4, BARK, 2.2), (34, 26, 1.8, ROOT, 1.8),
            (-8, 34, 1.6, ROOT, 2.0), (10, 30, 1.45, BARK, 1.8))):
        x0 = cx + dx
        pts = [(x0, gy)]
        for j in range(1, 4):
            u = j / 3
            a = ang + math.sin(u * 3 + k) * 0.25
            pts.append((pts[-1][0] + math.cos(a) * L / 3, pts[-1][1] + abs(math.sin(a)) * L / 3 * 0.55))
        tube(b, pts, r0, 0.6, ramp, 3, 1, 0)
    b.outline()
    return b


def shoot(kind=0):
    """A young root standing up out of the floor near the fence."""
    b = Buf(16, 24)
    pts = [(8, 22), (7 + kind, 14), (9 - kind, 7), (8 + kind * 2, 3)]
    tube(b, pts, 2.0, 0.5, ROOT if kind == 0 else BARK, 3, 0, 0)
    b.px(8 + kind * 2, 3, LIGHT, 4)
    b.outline()
    return b


def remains():
    """What is left: the piers, the ring in a heap between them, the roots
    gone grey, and the heart a dark seed with one crack of light in it."""
    b = fallen_arch(2)
    s = Buf(FW, FH)
    s.ellipse(CX + 4, GROUND - 6, 7, 5, VOID, 2)
    s.px(CX + 3, GROUND - 8, VOID, 4)
    s.vline(CX + 5, GROUND - 9, GROUND - 4, LIGHT, 2)
    s.outline()
    b.blit(s)
    return b


# ---------------------------------------------------------------- build

def build(pack):
    pack.ground = 'rootbed'
    pack.boss('first_arch', boss_frame, ANIMS, FW, FH, (CX, GROUND), pal=PAL, cols=11)
    pack.boss('first_arch_arm', arm_frame, ARM_ANIMS, AW, AH, (AX, AG), pal=PAL)
    pack.prop('first_arch_cracks', crack_overlay(), (CX, GROUND), pal=PAL)
    pack.prop('first_arch_memory', memory_frames(), (MW // 2, MH // 2))
    pack.prop('first_arch_spike', [spike(k) for k in range(5)], (12, 28), pal=PAL)
    pack.prop('first_arch_lash', [lash(0), lash(1)], (10, 9), pal=PAL)
    pack.prop('first_arch_lash_tip', [lash_tip(0), lash_tip(1)], (2, 11), pal=PAL)
    pack.prop('first_arch_mote', [mote(0), mote(1)], (3, 3), pal=PAL)
    pack.prop('first_arch_harrow', [harrow_ghost(f) for f in range(4)], (60, 88))
    pack.prop('first_arch_furrow_a', furrow(0), (9, 5), pal=PAL)
    pack.prop('first_arch_furrow_b', furrow(1), (9, 5), pal=PAL)
    pack.prop('first_arch_door', [door(k, f) for (k, f) in ((0, 0), (1, 0), (2, 0), (3, 0), (3, 1), (3, 2), (3, 3))], (20, 50), pal=PAL)
    pack.prop('first_arch_bramble', [bramble(f) for f in range(3)], (16, 24), pal=PAL)
    pack.prop('first_arch_fluff', [fluff(f) for f in range(4)], (4, 3), pal=PAL)
    pack.prop('first_arch_shards', [shards(f) for f in range(4)], (16, 24), pal=PAL)
    pack.prop('first_arch_flare', [flare(f) for f in range(4)], (14, 14), pal=PAL)
    pack.prop('first_arch_dust', [dust(f) for f in range(4)], (18, 18), pal=PAL)
    pack.prop('first_arch_stone', [falling_stone(f) for f in range(2)], (8, 12), pal=PAL)
    pack.prop('first_arch_rim_a', rim(0), (20, 9), pal=PAL)
    pack.prop('first_arch_rim_b', rim(1), (20, 9), pal=PAL)
    pack.prop('first_arch_knot_a', knot(0), (17, 10), pal=PAL)
    pack.prop('first_arch_knot_b', knot(1), (17, 10), pal=PAL)
    pack.prop('first_arch_foot', foot(), (120, 8), pal=PAL)
    pack.prop('first_arch_shoot_a', shoot(0), (8, 22), pal=PAL)
    pack.prop('first_arch_shoot_b', shoot(1), (8, 22), pal=PAL)
    pack.prop('first_arch_remains', remains(), (CX, GROUND), pal=PAL)
    for v in range(6):
        pack.tile('first_arch_weave_%d' % v, weave_tile(v), pal=PAL)
    for v in range(3):
        pack.tile('first_arch_loam_%d' % v, loam_tile(v), pal=PAL)
