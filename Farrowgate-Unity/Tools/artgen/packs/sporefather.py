"""The Sporefather, Breathe Deep (floor 14).

A mushroom the size of a barn that has learned to walk a little: a fat pale
stalk with a hollow that might be a face, a huge umber cap pulled low like a
hat, a fringe of glowing gills under the brim, two arms that are chains of
bracket fungus ending in a shelf as big as a door, and root feet.

He is drawn by a small rig. The stalk is a surface of revolution along a
leaning axis; the cap is a second one that can go from a drooping dome
(`open` 0) through a flat plate to a funnel blown inside out (`open` 1), which
is what shows the gills. Every animation frame is a set of pose numbers fed
to `father()`.

Also here: the sporeling (an ordinary enemy), puffballs in every stage of
ripeness, lantern moss, the spore clouds and what falls out of the cap, the
furniture of the cavern and its floor, and what is left of him afterwards."""
import math, random
import numpy as np
from PIL import Image, ImageDraw
from core import *
from enemies import ghost

FW, FH = 160, 148
GROUND = 138
CX = 78
ST = 66.0                # the stalk, base to where the cap sits
CAP_R = 50.0             # half width of the cap
CAP_H = 40.0             # the dome above the brim
KY = 0.28                # how much a level circle is squashed by the view

CAP = SKIN               # the cap's hide
VEIL = LINEN             # warts, the brim's edge, the ragged ring on the stalk
SHELF = STRAW            # bracket fungus
BARK = WOOD              # roots, the woody core of the arms
GLOW = GREEN             # the gills

PAL = build_palette({
    CAP: '#7b5644',      # umber
    BONE: '#d6c9aa',     # the stalk
    VEIL: '#ebe2c6',
    SHELF: '#b98b52',
    LEATHER: '#7d5334',  # the old growth of the brackets
    BARK: '#6a5142',
    DIRT: '#574c5e',     # cave loam
    GLOW: '#9fe06a',     # sickly green
    STONE: '#6c7186',
    GRASS: '#6f9a62',    # moss
    BRASS: '#f2c860',    # lantern light
})

LIGHT = (-0.47, -0.88)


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
    s[lit > 0.40] = 4
    s[lit > 0.80] = 5
    s[lit < -0.12] = 2
    s[lit < -0.62] = 1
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
        r = max(0.6, r)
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


def h(n, salt=0):
    """A small stable hash, for texture that must not shimmer between frames."""
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def hgrid(a, b_, salt=0):
    """The same hash over two integer arrays."""
    n = (a.astype(np.int64) * 374761393 + b_.astype(np.int64) * 668265263 + salt * 2147483647) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def blit_noline(dst, src):
    dst.blit(src)


# --------------------------------------------------------------- the Sporefather

# warts on the cap: an even scatter (a sunflower spiral), in disc coordinates
WARTS = []
for _i in range(30):
    _r = math.sqrt((_i + 0.6) / 30.0) * 0.95
    _a = _i * 2.39996 + 0.7
    WARTS.append((_r * math.cos(_a), _r * math.sin(_a), 0.75 + (h(_i, 3) % 50) / 100.0))

ROOTS = [  # (reach x, reach y, far side, thickness)
    (-33, -3, True, 5.0), (31, -4, True, 4.6),
    (-25, 5, False, 5.6), (-1, 8, False, 4.6), (26, 6, False, 5.8),
]


def default_pose():
    return dict(dx=0, dy=0, lean=0.0, swell=0.0, squat=0.0,
                open=0.0, tilt=0.0, droop=1.0, capdy=0.0, capw=1.0, glow=1,
                hollow=1.0, eye=1, pits=True,
                armR=(17, 20), armL=(-17, 20), arms=True, handR=0.0, handL=0.0, lenR=1.0, lenL=1.0,
                caph=1.0, torn=False,
                roots=None, feet=True, feet_under=False, sink=0, soil=0,
                spores=(), dust=(), dim=False, shed=0, collar=True)


def father(**kw):
    p = default_pose()
    p.update(kw)
    b = Buf(FW, FH)
    ys, xs = np.mgrid[0:FH, 0:FW]
    Bx = CX + p['dx']
    By = GROUND - 2 + p['dy'] + p['sink']
    st = ST - p['squat']
    lean = p['lean']

    def axis(t):
        return Bx + lean * np.sign(t) * np.abs(t) ** 1.5

    def rad(t):
        r = 18.5 + 8.5 * np.exp(-(t / 0.24) ** 2) + 2.0 * np.clip((t - 0.78) / 0.22, 0, 1)
        r = r * (1.0 + p['swell'] * np.exp(-((t - 0.46) / 0.30) ** 2))
        return r * (1.0 + p['squat'] / 160.0)

    def sy(t):
        return By - st * t

    roots = p['roots'] or [(0, 0)] * 5
    DK = 1 if p['dim'] else 0

    def root(k):
        ex, ey, far, th = ROOTS[k]
        sw, lift = roots[k]
        r = Buf(FW, FH)
        sgn = 1 if ex >= 0 else -1
        if ex == -1:
            sgn = 0
        tipx, tipy = Bx + ex + sw, By + ey + 1 - lift
        p0 = (Bx + ex * 0.34, By - 4)
        p1 = (Bx + ex * 0.66 + sw * 0.5, By - 3 + ey * 0.5 - lift * 0.7 - 1.5)
        capsule(r, [p0, p1, (tipx, tipy)], th, 1.6, BARK, lo=1, hi=4, dark=(1 if far else 0))
        # a knuckle, and rootlets feeling for the ground
        kx, ky = int(round(p1[0])), int(round(p1[1] - th * 0.5))
        r.px(kx, ky, BARK, 4 if not far else 3)
        r.px(kx + 1, ky, BARK, 3 if not far else 2)
        tx, ty = int(round(tipx)), int(round(tipy))
        for (qx, qy) in ((2 * (sgn or 1), 1), (3 * (sgn or 1), 0), (1 * (sgn or 1), 2)):
            r.px(tx + qx, ty + qy - (1 if lift else 0), BARK, 2 if far else 3)
        if not far:
            r.px(tx + 4 * (sgn or 1), ty + 1, BONE, 2)
        r.outline()
        return r

    # ---- far roots
    if p['feet']:
        for k in ((0, 1, 2, 3, 4) if p['feet_under'] else (0, 1)):
            b.blit(root(k))

    # ---- the far arm (behind the stalk)
    def shoulder(side):
        t = 0.47
        return (float(axis(t)) + side * (float(rad(t)) + 2.0), float(sy(t)))

    def arm(side, hand, spin, far, ln=1.0):
        a = Buf(FW, FH)
        S = shoulder(side)
        L1, L2 = 15.0 * ln, 15.0 * ln
        dxh, dyh = hand
        dl = math.hypot(dxh, dyh)
        d = max(5.0, min(L1 + L2 - 0.5, dl))
        ux, uy = dxh / max(0.01, dl), dyh / max(0.01, dl)
        H = (S[0] + ux * d, S[1] + uy * d)
        aa = (L1 * L1 - L2 * L2 + d * d) / (2 * d)
        hh = math.sqrt(max(0.0, L1 * L1 - aa * aa))
        # two places the elbow could be: take the one further out from the body (and the higher, on a tie)
        e1 = (S[0] + ux * aa - uy * hh, S[1] + uy * aa + ux * hh)
        e2 = (S[0] + ux * aa + uy * hh, S[1] + uy * aa - ux * hh)
        E = e1 if (e1[0] * side - e1[1] * 0.35) > (e2[0] * side - e2[1] * 0.35) else e2
        dk = 1 if far else 0
        for (P, Q, r0, r1) in ((S, E, 5.6, 4.6), (E, H, 4.6, 4.0)):
            seg = Buf(FW, FH)
            conk(seg, P, Q, r0, r1, dk)
            seg.outline()
            a.blit(seg)
        # a shelf over the shoulder, like a pauldron, and one on the elbow
        for (P, sz) in ((S, 6.0), (E, 5.5)):
            sf = Buf(FW, FH)
            shelf(sf, P[0] + side * 1.0, P[1] - 3.0, sz, 3.2, side, dk)
            sf.outline()
            a.blit(sf)
        # the hand: one great shelf, a fan with its growth rings
        fa = math.atan2(H[1] - E[1], H[0] - E[0]) + spin
        hd = Buf(FW, FH)
        fan(hd, H[0], H[1], 13.0, fa, dk)
        hd.outline()
        a.blit(hd)
        return a

    if p['arms']:
        b.blit(arm(-1, p['armL'], p['handL'], True, p['lenL']))

    # ---- the stalk
    s = Buf(FW, FH)
    t = (By - ys) / st
    tt = np.clip(t, 0.0, 1.0)
    ax = axis(tt)
    rr = rad(tt)
    below = np.clip((ys - By) / 5.0, 0, 1)
    rr_eff = np.where(ys > By, rr * np.sqrt(np.maximum(0.0, 1 - below * below)), rr)
    nx = (xs - ax) / np.maximum(0.1, rr_eff)
    inside = (np.abs(nx) <= 1.0) & (t <= 1.02) & (ys <= By + 5)
    sh = np.full(nx.shape, 3, np.int32)
    sh[(nx > -0.86) & (nx < -0.18)] = 4
    sh[(nx > -0.62) & (nx < -0.42) & (tt > 0.10) & (tt < 0.52)] = 5
    sh[nx > 0.34] = 2
    sh[nx > 0.80] = 1
    sh[(nx > 0.93)] = 2                     # a little light coming back off the floor
    # the fibres of the stalk: broken vertical lines
    lx = np.round(xs - ax).astype(np.int64)
    seg = np.floor(ys / 7.0 + (hgrid(lx, lx * 0, 5) % 7)).astype(np.int64)
    fib = (hgrid(lx, lx * 0, 1) % 5 == 0) & (hgrid(lx, seg, 2) % 3 != 0) & (np.abs(nx) < 0.9)
    sh[fib] -= 1
    # pale flecks and old bruises
    fleck = (hgrid(xs, ys, 11) % 61 == 0) & (nx > -0.7) & (nx < 0.3)
    sh[fleck & (sh < 5)] += 1
    bruise = (np.hypot((xs - ax + 9) / 5.0, (ys - sy(0.30)) / 3.5) < 1) | (np.hypot((xs - ax - 12) / 3.0, (ys - sy(0.14)) / 4.0) < 1)
    sh[bruise & (sh > 1)] -= 1
    iy = np.round(ys - By).astype(np.int64)
    scurf = (tt > 0.60) & (iy % 5 == 0) & (hgrid(lx // 3, iy // 5, 41) % 2 == 0) & (np.abs(nx) < 0.85)
    sh[scurf] -= 1
    put(s, inside, BONE, np.clip(sh - DK, 1, 5))
    # loam caked on the bulb, a ragged line with streaks climbing from it
    hv = (hgrid(lx // 3, lx * 0, 7) % 9) / 9.0
    line = 0.085 + 0.03 * np.sin(lx * 0.4) + (hv - 0.5) * 0.07
    soil = inside & (tt < line)
    ssh = np.full(nx.shape, 2, np.int32)
    ssh[(tt > line - 0.035)] = 3
    ssh[nx > 0.3] = 1
    ssh[(nx < -0.3) & (tt > line - 0.05)] = 3
    put(s, soil, BARK, ssh)
    streak = inside & (tt >= line) & (tt < line + 0.07) & (hgrid(lx, lx * 0, 9) % 6 == 0)
    put(s, streak, BARK, 3)

    # the ragged ring: what is left of the veil, hanging like a collar
    if p['collar']:
        tr = 0.20
        yr = sy(tr) + 3.2 * np.sqrt(np.maximum(0.0, 1 - nx * nx)) - 1.0
        hang = 1 + (hgrid(lx // 2, lx * 0, 21) % 4)
        hang = np.where(hgrid(lx // 2, lx * 0, 23) % 5 == 0, hang + 2, hang)
        ring = inside & (ys >= yr - 1.5) & (ys <= yr + hang) & (t > 0)
        rsh = np.full(nx.shape, 4, np.int32)
        rsh[nx < -0.3] = 5
        rsh[nx > 0.35] = 3
        rsh[nx > 0.75] = 2
        rsh[ys > yr + 1.5] -= 1
        put(s, ring, VEIL, np.clip(rsh - DK, 1, 5))
        lip = inside & (ys >= yr - 2.6) & (ys < yr - 1.5)
        put(s, lip & (sh > 2), BONE, np.clip(sh - 1 - DK, 1, 5))
        shadow = inside & ~ring & (ys > yr + hang) & (ys <= yr + hang + 1.2)
        put(s, shadow, BONE, np.clip(sh - 1 - DK, 1, 5))

    # the hollow that might be a face
    fx = float(axis(0.40)) + 4.5
    fy = float(sy(0.40))
    gape = p['hollow']
    hw, hh2 = 6.2 + 0.6 * (gape - 1), 6.4 * gape
    # a sagging oval: wider at the bottom, pulled down at the right corner
    ex_ = (xs - fx) / hw
    ey_ = (ys - fy) / hh2
    sag = ey_ - 0.22 * ex_ - 0.10 * ex_ * ex_
    wide = 1.0 + 0.18 * np.clip(ey_, -1, 1)
    dd = np.hypot(ex_ / wide, sag)
    hol = inside & (dd <= 1.0)
    rim_out = inside & (dd > 1.0) & (dd <= 1.0 + 1.3 / hw + 0.06)
    put(s, rim_out & (ey_ < -0.1), BONE, np.clip(sh - 1 - DK, 1, 5))      # the brow over it, in shadow
    put(s, rim_out & (ey_ > 0.35), BONE, np.clip(sh + 1 - DK, 1, 5))      # the lip under it, catching the light
    put(s, hol, INK, 1)
    put(s, hol & (dd > 0.72) & (ey_ > 0.1), INK, 2)
    put(s, hol & (dd < 0.55), INK, 0)
    if p['pits']:
        for (qx, qy, qw, qh) in ((-3.5, -10.0, 2.4, 1.9), (7.5, -9.2, 1.8, 2.2)):
            pd = np.hypot((xs - fx - qx) / qw, (ys - fy - qy * (0.8 + 0.2 * gape)) / qh)
            pit = inside & (pd <= 1.0)
            put(s, pit, INK, 1)
            put(s, inside & (pd > 1.0) & (pd < 1.7) & (ys > fy + qy * (0.8 + 0.2 * gape)), BONE, np.clip(sh + 1 - DK, 1, 5))
    # something in the hollow looks back: one point of rootglass
    if p['eye'] > 0 and gape > 0.35:
        gx, gy = int(round(fx + 1)), int(round(fy + 0.5))
        s.px(gx, gy, PORTAL, 5 if p['eye'] >= 2 else 3)
        s.px(gx + 1, gy, PORTAL, 4 if p['eye'] >= 2 else 2)
        if p['eye'] >= 2:
            s.px(gx, gy - 1, PORTAL, 4)
            s.px(gx, gy + 1, PORTAL, 3)
            s.px(gx - 1, gy, PORTAL, 3)
            s.px(gx, gy, EYEWHITE, 5)
        if p['eye'] >= 3:
            s.px(gx + 2, gy, PORTAL, 3)
            s.px(gx + 1, gy - 1, PORTAL, 3)
            s.px(gx + 1, gy + 1, PORTAL, 2)
    # shelves growing out of the stalk itself
    s.outline()
    for (tq, side, sz) in ((0.33, -1, 6.5), (0.12, 1, 5.0), (0.72, 1, 5.5), (0.86, -1, 4.5)):
        sf = Buf(FW, FH)
        shelf(sf, float(axis(tq)) + side * (float(rad(tq)) - 1.5), float(sy(tq)), sz, 2.6, side, DK)
        sf.outline()
        s.blit(sf)
    b.blit(s)

    # ---- the cap
    Ax, Ay = float(axis(1.0)), float(sy(1.0)) - p['capdy']
    ca, sa = math.cos(p['tilt']), math.sin(p['tilt'])
    rx_, ry_ = xs - Ax, ys - Ay
    clx = rx_ * ca + ry_ * sa
    cly = -rx_ * sa + ry_ * ca
    R = CAP_R * p['capw']
    op = p['open']
    g = p['glow']
    gb = [(1, 1, 0), (3, 2, 0), (5, 3, 1), (5, 4, 2)][max(0, min(3, g))]

    def T(x, y):
        return (Ax + x * ca - y * sa, Ay + x * sa + y * ca)

    cap = Buf(FW, FH)
    if op < 0.5:
        o = op / 0.5
        H = CAP_H * (1.0 - 0.72 * o) * p['caph']
        R = R * (1.0 + 0.05 * o)
        c = (7.0 * p['droop']) * (1.0 - o) - 1.0
        ry0 = R * KY * (1.0 - 0.18 * o) * (0.9 + 0.1 * p['droop'])
        ur = clx / R
        un = np.clip(ur, -1, 1)
        # the brim hangs unevenly: slow waves, and bites taken out of it
        ilx = np.round(clx).astype(np.int64)
        wav = 1.0 + 0.10 * np.sin(clx * 0.19 + 0.8) + 0.06 * np.sin(clx * 0.47 + 2.0)
        notch = np.where(hgrid(ilx // 4, ilx * 0, 31) % 7 == 0, 0.90, 1.0)
        ryb = ry0 * wav * notch
        up = cly <= c
        dv = np.where(up, (cly - c) / H, (cly - c) / np.maximum(0.5, ryb))
        dome = ((ur * ur + dv * dv) <= 1.0) & (np.abs(ur) < 1.0)
        # the gills, peering out from under the brim (drawn first, the cap covers their roots)
        edge = c + ryb * np.sqrt(np.maximum(0.0, 1 - un * un))
        ln = 1.5 + 3.6 * np.sqrt(np.maximum(0.0, 1 - (un / 0.94) ** 2))
        fr = (np.abs(un) < 0.94) & (cly > c) & (cly <= edge + ln) & ~dome
        gcol = ilx % 3
        gs = np.where(gcol == 0, gb[0], np.where(gcol == 1, gb[1], gb[2]))
        gs = np.where((cly > edge + ln - 1.2) & (gcol == 0), np.maximum(1, gs - 1), gs)
        put(cap, fr & (gcol != 2), GLOW, gs)
        put(cap, fr & (gcol == 2), INK, 1)
        fringe_mask = fr.copy()
        # the hide of the cap
        nyv = np.where(up, dv, dv * 0.55 + 0.25)
        nz = np.sqrt(np.maximum(0.0, 1.0 - np.minimum(1.0, un * un + dv * dv)))
        lit = un * -0.40 + nyv * -0.62 + nz * 0.50
        csh = np.full(lit.shape, 3, np.int32)
        csh[lit > 0.60] = 4
        csh[(lit > 0.86)] = 5
        csh[lit < 0.24] = 2
        csh[lit < -0.10] = 1
        csh[~up & (csh > 2)] = 2
        rn = np.sqrt(un * un + dv * dv)
        ang = np.arctan2(dv, un)
        # blotches, and the fine lines that run to the brim
        blot = (np.hypot((clx + 6) / 11.0, (cly - c + 10) / 5.0) < 1) | (np.hypot((clx - 24) / 8.0, (cly - c + 21) / 4.0) < 1) | (np.hypot((clx + 30) / 6.0, (cly - c + 3) / 4.0) < 1)
        csh[blot & (csh > 1) & (csh < 5)] -= 1
        stri = (rn > 0.80) & (np.floor(ang * 30.0 / math.pi).astype(np.int64) % 2 == 0) & ~up
        csh[stri & (csh > 1)] -= 1
        stri2 = (rn > 0.90) & (np.floor(ang * 34.0 / math.pi).astype(np.int64) % 3 == 0) & up
        csh[stri2 & (csh > 1)] -= 1
        put(cap, dome, CAP, np.clip(csh - DK, 1, 5))
        crack = np.zeros(dome.shape, bool)
        if p['torn']:
            # the cap is splitting along its seams, and the light of the gills comes through
            def at(rq, aq):
                dvq = rq * math.sin(aq)
                return T(rq * math.cos(aq) * R, c + dvq * (H if dvq < 0 else ry0))
            for (a0, r0, wd_) in ((0.42 * math.pi, 0.36, 0.16), (-0.13 * math.pi, 0.42, 0.13), (-0.88 * math.pi, 0.40, 0.14),
                                 (-0.58 * math.pi, 0.60, 0.10), (-0.34 * math.pi, 0.68, 0.07), (0.90 * math.pi, 0.62, 0.08)):
                mid = at((r0 + 1.0) * 0.5, a0 + 0.05)
                wide = poly(Buf(FW, FH), [at(r0 - 0.04, a0), at(0.72, a0 - wd_ * 0.55 - 0.03), at(1.06, a0 - wd_ - 0.04), at(1.06, a0 + wd_ + 0.04), at(0.72, a0 + wd_ * 0.6 + 0.03)], CAP, 1)
                inner = poly(Buf(FW, FH), [at(r0, a0), at(0.72, a0 - wd_ * 0.55), at(1.06, a0 - wd_), at(1.06, a0 + wd_), at(0.72, a0 + wd_ * 0.6)], CAP, 1)
                core = poly(Buf(FW, FH), [at(r0 + 0.14, a0), at(1.06, a0 - wd_ * 0.45), at(1.06, a0 + wd_ * 0.45)], CAP, 1)
                put(cap, dome & wide, CAP, 1)
                put(cap, dome & inner, GLOW, gb[1])
                put(cap, dome & core, GLOW, gb[0])
                # the gills themselves, seen through the split
                lines = (np.floor(ang * 46.0 / math.pi).astype(np.int64) % 2 == 0)
                put(cap, dome & inner & lines & ~core, GLOW, max(0, gb[2]))
                put(cap, dome & core & lines, GLOW, gb[1])
                crack |= dome & wide
        # the pale edge of the brim, where the flesh shows
        brim = dome & ~up & (cly > edge - 2.2) & ~crack
        bsh = np.full(lit.shape, 3, np.int32)
        bsh[un < -0.25] = 4
        bsh[un > 0.55] = 2
        bsh[(hgrid(ilx // 3, ilx * 0, 37) % 4 == 0)] -= 1
        put(cap, brim, VEIL, np.clip(bsh - DK, 1, 5))
        put(cap, dome & ~up & (cly > edge - 3.4) & (cly <= edge - 2.2), CAP, 1)
        # warts: scales of the old veil, bigger on the crown
        for (wx, wy, wz) in WARTS:
            if wy > 0.55:
                continue
            if p['shed'] and (h(int(wx * 50) + int(wy * 90), 4) % 3 == 0):
                continue
            px0 = wx * R * 0.93
            py0 = c + (wy * H if wy < 0 else wy * ry0) * 0.90
            fore = 1.0 - 0.55 * (wx * wx + wy * wy)
            ww = max(1.2, 3.6 * wz * fore)
            wh = max(0.9, 2.3 * wz * fore * (1.0 - 0.35 * abs(wy)))
            wd = np.hypot((clx - px0) / ww, (cly - py0) / wh)
            wm = dome & (wd <= 1.0) & ~crack
            if not wm.any():
                continue
            wsh = np.clip(csh + 1, 2, 5)
            wsh = np.where((clx - px0) / ww + (cly - py0) / wh > 0.55, wsh - 1, wsh)
            put(cap, wm, VEIL, np.clip(wsh - DK, 1, 5))
            und = dome & ~wm & (np.hypot((clx - px0 - 0.6) / ww, (cly - py0 - 1.1) / wh) <= 1.0)
            put(cap, und, CAP, np.clip(csh - 1 - DK, 1, 5))
        cap.outline(skip_mask=fringe_mask)
    else:
        o = (op - 0.5) / 0.5
        rise = 3.0 + 37.0 * o
        R = R * (1.06 + 0.06 * o)
        ry0 = R * (KY - 0.03) * (0.86 + 0.14 * o)
        rt = float(rad(1.0)) * 0.92
        cy0 = -rise
        ur = clx / R
        un = np.clip(ur, -1, 1)
        ilx = np.round(clx).astype(np.int64)
        ell = ((ur * ur + ((cly - cy0) / ry0) ** 2) <= 1.0) & (np.abs(ur) < 1.0)
        low = cy0 + ry0 * np.sqrt(np.maximum(0.0, 1 - un * un))
        # the trumpet from the stalk up to the brim
        k = np.clip((2.0 - cly) / (rise + 2.0), 0.0, 1.0)
        side = rt + (R - rt) * k ** 1.55
        wall = (cly <= 2.5) & (cly >= cy0) & (np.abs(clx) <= side) & (cly >= low - 0.5)
        # the inside of the bowl: what used to be the top
        nyv = (cly - cy0) / ry0
        ish = np.full(un.shape, 2, np.int32)
        ish[(un * 0.7 + nyv * 0.6) < -0.30] = 1
        ish[(un * 0.6 - nyv * 0.5) > 0.42] = 3
        put(cap, ell, CAP, np.clip(ish - DK, 1, 5))
        # it deepens toward the middle, most of which the near side of the brim hides
        deep = ell & (np.hypot(un / (0.20 + 0.16 * o), (nyv - 0.42) / (0.30 + 0.16 * o)) <= 1.0)
        put(cap, deep, CAP, 1)
        deeper = ell & (np.hypot(un / (0.10 + 0.10 * o), (nyv - 0.55) / (0.2 + 0.1 * o)) <= 1.0)
        put(cap, deeper, INK, 2)
        for (wx, wy, wz) in WARTS[::2]:
            if wy > 0.3 or abs(wx) < 0.25 and wy > -0.2:
                continue
            px0, py0 = wx * R * 0.86, cy0 + wy * ry0 * 0.84
            wm = ell & ~deep & (np.hypot((clx - px0) / (2.6 * wz), (cly - py0) / (1.3 * wz)) <= 1.0)
            put(cap, wm, VEIL, np.clip(ish + 1 - DK, 1, 4))
        # the gills, bare: they run from the stalk to the brim
        u = np.clip(clx / np.maximum(1.0, side), -1, 1)
        th = np.arcsin(u)
        gi = np.floor((th / math.pi + 0.5) * 30.0 + 0.5).astype(np.int64)
        gsh = np.full(un.shape, gb[1], np.int32)
        gsh[u < -0.25] = gb[0]
        gsh[u > 0.55] = max(1, gb[1] - 1)
        gsh[(cly > -2.5)] = np.maximum(1, gsh[(cly > -2.5)] - 1)
        dark = (gi % 2 == 0)
        put(cap, wall & ~dark, GLOW, gsh)
        put(cap, wall & dark, GLOW, max(0, gb[2]))
        # the brim, turned up: its pale edge runs round the near side
        lipm = wall & (cly <= low + 2.2)
        lsh = np.full(un.shape, 4, np.int32)
        lsh[un < -0.3] = 5
        lsh[un > 0.5] = 3
        lsh[(hgrid(ilx // 3, ilx * 0, 37) % 4 == 0)] -= 1
        put(cap, lipm, VEIL, np.clip(lsh - DK, 1, 5))
        far_lip = ell & (((un * un + ((cly - cy0) / ry0) ** 2) > 0.86)) & (cly < cy0)
        put(cap, far_lip, CAP, np.clip(3 - DK, 1, 5))
        cap.outline()
    b.blit(cap)

    # ---- the near arm
    if p['arms']:
        b.blit(arm(1, p['armR'], p['handR'], False, p['lenR']))

    # ---- near roots
    if p['feet'] and not p['feet_under']:
        for k in (2, 3, 4):
            b.blit(root(k))

    # ---- sunk in the floor: cut it off at the ground and heap the loam round it
    if p['sink'] > 0:
        b.ramp[GROUND + 2:, :] = EMPTY
    if p['soil']:
        loam(b, Bx - p['soil'], Bx + p['soil'], GROUND + 1, seed=3)

    # ---- loose spores and dust
    for (x, y, sd) in p['spores']:
        b.px(Ax + x, Ay + y, GLOW, sd)
    for (x, y, sd) in p['dust']:
        b.px(Bx + x, GROUND + y, BONE, sd)
    return b


def conk(b, P, Q, r0, r1, dark=0):
    """A length of arm: brackets grown one out of another, so it is banded
    across like a stack of plates, each with a pale edge on its lit side."""
    L = math.hypot(Q[0] - P[0], Q[1] - P[1]) or 1.0
    ux, uy = (Q[0] - P[0]) / L, (Q[1] - P[1]) / L
    x0, x1 = int(min(P[0], Q[0]) - r0 - 2), int(max(P[0], Q[0]) + r0 + 3)
    y0, y1 = int(min(P[1], Q[1]) - r0 - 2), int(max(P[1], Q[1]) + r0 + 3)
    for y in range(y0, y1):
        for x in range(x0, x1):
            dx, dy = x - P[0], y - P[1]
            al = dx * ux + dy * uy
            ac = -dx * uy + dy * ux
            k = max(0.0, min(1.0, al / L))
            r = r0 + (r1 - r0) * k
            # each plate bulges a little
            plate = (al % 5.0) / 5.0
            r2 = r * (0.86 + 0.20 * math.sin(plate * math.pi))
            cxp, cyp = P[0] + ux * L * k, P[1] + uy * L * k
            dd = math.hypot(x - cxp, y - cyp)
            if dd > r2:
                continue
            nxx, nyy = (x - cxp) / r, (y - cyp) / r
            lit = nxx * LIGHT[0] + nyy * LIGHT[1]
            s = 3
            if lit > 0.35:
                s = 4
            if lit < -0.2:
                s = 2
            if lit < -0.65:
                s = 1
            rp = SHELF
            if plate < 0.24:
                rp, s = LEATHER, max(1, s - 1)             # the seam between plates
            elif lit > 0.55 and plate > 0.5:
                rp, s = VEIL, 4                            # the pale lip of a plate
            b.px(x, y, rp, max(1, s - dark))


def shelf(b, cx, cy, w, hgt, side, dark=0):
    """A bracket: a half disc growing out sideways, pale at its edge."""
    for y in range(int(cy - hgt - 1), int(cy + hgt + 2)):
        for x in range(int(cx - w - 1), int(cx + w + 2)):
            dx, dy = (x - cx) / w, (y - cy) / hgt
            if dx * side < -0.25:
                continue
            d = dx * dx + dy * dy
            if d > 1.0:
                continue
            if dy > 0.35:
                b.px(x, y, LEATHER, 2 - dark)                 # the pores underneath
            elif d > 0.62:
                b.px(x, y, VEIL, (4 if dy < -0.2 else 3) - dark)
            elif d > 0.30:
                b.px(x, y, SHELF, (4 if dy < -0.3 else 3) - dark)
            else:
                b.px(x, y, SHELF, 2 - dark)


def fan(b, cx, cy, r, ang, dark=0):
    """The hand: a great shelf seen flat, growth rings out to a pale margin."""
    ca, sa = math.cos(ang), math.sin(ang)
    for y in range(int(cy - r - 2), int(cy + r + 3)):
        for x in range(int(cx - r - 2), int(cx + r + 3)):
            dx, dy = x - cx, y - cy
            fx = dx * ca + dy * sa          # along the arm
            fy = -dx * sa + dy * ca
            # a fan: round at the front, pinched where it joins the wrist
            d = math.hypot((fx - 3.0) / r, fy / (r * 0.92))
            if d > 1.0 or fx < -5.0:
                continue
            if fx < 0 and abs(fy) > 4.5 + fx * 0.3:
                continue
            lit = -(dx * 0.5 + dy * 0.85) / r
            if d > 0.86:
                rp, s = VEIL, 4
            elif d > 0.66:
                rp, s = SHELF, 4
            elif d > 0.50:
                rp, s = SHELF, 2
            elif d > 0.30:
                rp, s = SHELF, 3
            else:
                rp, s = LEATHER, 3
            if lit > 0.45:
                s += 1
            elif lit < -0.35:
                s -= 1
            # ridges that run out from the wrist
            a2 = math.atan2(fy, fx - 3.0 + r * 0.9)
            if int(math.floor(a2 * 9.0)) % 3 == 0 and 0.3 < d < 0.86:
                s -= 1
            b.px(x, y, rp, max(1, min(5, s - dark)))


def loam(b, x0, x1, y, seed=0, hgt=4):
    """Cave loam heaved up round something standing in it: lumps, with gaps."""
    m = Buf(b.w, b.h)
    x = float(x0 + 3)
    k = 0
    while x < x1 - 2:
        big = h(k, seed + 7) % 3
        r = [3.0, 4.5, 6.0][big] + (h(k, seed) % 2)
        top = max(2.0, hgt * [0.5, 0.8, 1.15][big])
        top *= min(1.0, (x - x0 + 2) / 8.0, (x1 - x + 2) / 8.0) ** 0.5
        base = y + 1 + (h(k, seed + 3) % 2)
        for yy in range(int(y - top - 1), base + 1):
            for xx in range(int(x - r - 1), int(x + r + 2)):
                dx = (xx - x) / r
                dy = (yy - y) / top if yy <= y else (yy - y) / 3.0
                if dx * dx + dy * dy <= 1.0:
                    s = 3
                    if dy < -0.7 and -0.5 < dx < 0.1:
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


# --------------------------------------------------------------- his animations

REST_R, REST_L = (17, 20), (-17, 20)


def gait(i, n=6, amp=3.0):
    """Root feet for a step of the walk: two groups, turn and turn about."""
    ph = i / float(n) * math.tau
    a = (amp * math.sin(ph), max(0.0, 2.2 * math.cos(ph)))
    c = (amp * math.sin(ph + math.pi), max(0.0, 2.2 * math.cos(ph + math.pi)))
    return [a, c, c, a, a] if True else None


def specks(seed, n, x0, x1, y0, y1, shades=(5, 4, 3)):
    rnd = random.Random(seed)
    return [(rnd.uniform(x0, x1), rnd.uniform(y0, y1), shades[k % len(shades)]) for k in range(n)]


def frame(anim, i):
    torn = anim.endswith('_b')
    a = anim[:-2] if torn else anim
    kw = dict(torn=torn)
    if torn:
        # the last phase: the cap has split, it rides higher and the gills burn brighter
        kw.update(capdy=2, glow=2, droop=0.9)

    def F(**o):
        d = dict(kw)
        for k2, v in o.items():
            if k2 == 'glow' and torn:
                v = min(3, v + 1)
            if k2 == 'capdy' and torn:
                v = v + 2
            d[k2] = v
        return father(**d)

    if a == 'idle':
        return F(swell=[0.0, 0.03, 0.05, 0.03][i], capdy=[0, 0, 1, 1][i], droop=[1.0, 1.0, 0.94, 0.97][i], glow=[1, 1, 2, 1][i],
                 armR=(17, 20 - [0, 0, 1, 0][i]), armL=(-17, 20 - [0, 1, 1, 0][i]),
                 spores=specks(40 + i, 3, -44, 44, 16 + i * 3, 30 + i * 3, (3, 2)) if torn else ())
    if a == 'walk':
        ln = [-2.5, -1.0, 1.5, 2.5, 1.0, -1.5][i]
        return F(lean=ln, dy=[0, -1, -1, 0, -1, -1][i], tilt=-ln * 0.022, capdy=[0, 1, 0, 0, 1, 0][i], roots=gait(i),
                 armR=(17 - ln, 20 - abs(ln) * 0.4), armL=(-17 - ln, 20 - abs(ln) * 0.4), glow=1,
                 spores=specks(50 + i, 3, -44, 44, 16 + i * 2, 32, (3, 2)) if torn else ())
    if a == 'lumber':
        # coming to breathe: the same walk, but he is already beginning to fill, gills burning, hollow open
        ln = [-3.0, -1.0, 2.0, 3.0, 1.0, -2.0][i]
        return F(lean=ln, dy=[0, -1, -1, 0, -1, -1][i], tilt=-ln * 0.03 - 0.05, capdy=[2, 3, 2, 2, 3, 2][i], droop=0.8, roots=gait(i, amp=4.0),
                 swell=[0.06, 0.09, 0.06, 0.06, 0.09, 0.06][i], glow=[3, 2, 3, 2, 3, 2][i], eye=3, hollow=[1.3, 1.4, 1.3, 1.3, 1.4, 1.3][i],
                 armR=(23 - ln, 10 - abs(ln) * 0.5), armL=(-23 - ln, 10 - abs(ln) * 0.5))
    if a == 'sow':
        # the cap rocks back, then snaps forward and throws what it was carrying
        return F(tilt=[-0.14, -0.30, -0.34, 0.26, 0.10][i], lean=[-2, -4, -5, 5, 2][i], squat=[2, 5, 5, 0, 0][i], capdy=[0, 2, 3, 4, 1][i],
                 hollow=[1.0, 1.15, 1.2, 0.8, 1.0][i], eye=[1, 2, 2, 1, 1][i], glow=[1, 2, 3, 2, 1][i],
                 armR=[(17, 20), (20, 14), (21, 12), (16, 22), (17, 20)][i], armL=[(-17, 20), (-20, 14), (-21, 12), (-16, 22), (-17, 20)][i],
                 spores=specks(60 + i, 6, 10, 52, -52, -30) if i == 3 else ())
    if a == 'shed':
        # the whole cap shudders from side to side and the spores come down off the brim
        tl = [0.20, -0.04, -0.22, 0.04][i]
        up = [(24, 4), (20, 10), (18, 14), (20, 10)][i]
        dn = [(-18, 14), (-20, 10), (-24, 4), (-20, 10)][i]
        return F(tilt=tl, lean=[4, 0, -4, 0][i], capdy=[3, 1, 3, 1][i], glow=[2, 3, 2, 3][i], eye=2, hollow=1.15,
                 armR=up, armL=dn, roots=[(1, 0), (-1, 0), (1, 0), (0, 0), (-1, 0)] if i % 2 == 0 else None,
                 spores=specks(70 + i, 26, -52, 52, 10, 56))
    if a == 'raise':
        # the near arm goes up and back: everything about him leans away from where it will land
        return F(lean=[-1, -3, -4][i], tilt=[-0.04, -0.10, -0.13][i], eye=[2, 3, 3][i], hollow=[1.1, 1.25, 1.3][i], glow=[1, 2, 2][i],
                 armR=[(30, 4), (38, -12), (41, -25)][i], lenR=[1.2, 1.45, 1.65][i], handR=[-0.3, -0.5, -0.6][i],
                 armL=[(-18, 18), (-20, 15), (-21, 14)][i], roots=[(0, 0), (0, 0), (-1, 0), (0, 0), (2, 0)])
    if a == 'slam':
        return F(lean=[3, 6, 5, 2][i], tilt=[0.08, 0.16, 0.12, 0.04][i], squat=[0, 4, 3, 1][i], eye=[3, 2, 1, 1][i], hollow=[1.3, 0.8, 0.9, 1.0][i],
                 armR=[(42, 0), (37, 27), (35, 27), (24, 23)][i], lenR=[1.6, 1.6, 1.5, 1.2][i], handR=[0.2, 0.5, 0.5, 0.2][i],
                 armL=[(-20, 12), (-16, 22), (-16, 22), (-17, 20)][i],
                 dust=[(), specks(81, 12, 36, 76, -9, 1, (4, 3, 2)), specks(82, 10, 32, 80, -14, 0, (3, 2)), ()][i])
    if a == 'root':
        # both hands go into the floor and the light runs down him into it
        return F(squat=[3, 8, 9, 8][i], lean=[1, 3, 3, 3][i], tilt=[0.05, 0.13, 0.15, 0.13][i], glow=[2, 3, 2, 3][i], eye=[2, 3, 3, 3][i], hollow=[1.0, 0.8, 0.75, 0.8][i],
                 armR=[(22, 21), (24, 22), (24, 21), (24, 22)][i], armL=[(-22, 21), (-24, 22), (-24, 21), (-24, 22)][i], lenR=1.2, lenL=1.2, handR=0.5, handL=-0.5,
                 roots=[[(0, 0)] * 5, [(-2, 0), (2, 0), (-3, 0), (0, 0), (3, 0)], [(-3, 0), (3, 0), (-4, 0), (0, 0), (4, 0)], [(-3, 0), (3, 0), (-4, 0), (0, 0), (4, 0)]][i],
                 dust=[(), specks(85, 8, -46, 46, -5, 1, (4, 3)), specks(86, 10, -50, 50, -8, 1, (3, 2)), specks(87, 6, -52, 52, -4, 1, (3, 2))][i])
    if a == 'breath':
        # he fills: the stalk swells, the brim lifts, the hollow gapes
        return F(swell=[0.08, 0.16, 0.22, 0.19][i], capdy=[2, 4, 6, 5][i], droop=[0.8, 0.6, 0.45, 0.5][i], lean=[-1, -2, -3, -3][i], tilt=[-0.03, -0.06, -0.08, -0.07][i],
                 hollow=[1.3, 1.55, 1.75, 1.7][i], eye=[2, 2, 3, 3][i], glow=0, pits=True,
                 armR=[(20, 14), (23, 8), (25, 4), (25, 5)][i], armL=[(-20, 14), (-23, 8), (-25, 4), (-25, 5)][i])
    if a == 'open':
        return father(open=[0.30, 0.55, 0.80, 1.0][i], capdy=[4, 2, 0, 0][i], swell=[0.18, 0.10, 0.02, 0.0][i], squat=[0, 1, 2, 3][i], glow=[1, 2, 3, 3][i],
                      hollow=[1.5, 1.2, 0.9, 0.8][i], eye=3, armR=[(25, 2), (27, -4), (28, -8), (28, -9)][i], armL=[(-25, 2), (-27, -4), (-28, -8), (-28, -9)][i],
                      capw=[1.0, 1.0, 1.04, 1.0][i])
    if a == 'bloom':
        # the cap blown inside out: the gills bare, and everything in it going up
        return father(open=[1.0, 0.96, 1.0, 0.97][i], capw=[1.0, 1.03, 1.0, 1.02][i], tilt=[0.0, 0.03, 0.0, -0.03][i], squat=[3, 4, 3, 4][i], glow=3,
                      hollow=[0.8, 0.7, 0.8, 0.7][i], eye=3, armR=(28, -9 + (i % 2)), armL=(-28, -9 + ((i + 1) % 2)), lenR=1.05, lenL=1.05,
                      spores=specks(90 + i, 26, -46, 46, -84, -44) + specks(95 + i, 10, -30, 30, -52, -40, (5, 5, 4)))
    if a == 'spent':
        # emptied: the cap hangs open toward you, and he sags under it
        return father(open=[0.80, 0.78, 0.76, 0.78][i], tilt=[0.30, 0.31, 0.33, 0.31][i], capw=0.98, squat=[6, 7, 8, 7][i], lean=[5, 5, 6, 5][i],
                      swell=[0.0, 0.03, 0.05, 0.02][i], glow=[2, 1, 1, 2][i], hollow=[1.25, 1.3, 1.4, 1.3][i], eye=[1, 0, 0, 1][i],
                      armR=(11, 26), armL=(-12, 26), handR=0.4, handL=-0.4,
                      spores=specks(110 + i, 4, -20, 50, -30, 6, (3, 2)))
    if a == 'close':
        return F(open=[0.62, 0.40, 0.18][i], tilt=[0.22, 0.12, 0.04][i], squat=[5, 3, 1][i], lean=[4, 2, 1][i], glow=[2, 1, 1][i], hollow=1.1,
                 armR=[(13, 24), (15, 22), (17, 20)][i], armL=[(-13, 24), (-15, 22), (-17, 20)][i])
    if a == 'choke':
        # a breath of clean air: doubled up, coughing light
        cough = [(), [(8 + k * 3.2, -38 - (k % 3) * 2 + k * 0.4) for k in range(5)], [(10 + k * 4.0, -36 - (k % 2) * 3) for k in range(7)], [(14 + k * 4.4, -33 + (k % 3) * 2) for k in range(4)]][i]
        b = F(lean=[6, 8, 7, 8][i], squat=[5, 7, 6, 7][i], tilt=[0.20, 0.30, 0.24, 0.28][i], droop=1.1, glow=0, eye=0,
              hollow=[0.7, 1.7, 1.5, 0.8][i], armR=[(2, 6), (1, 4), (2, 5), (1, 5)][i], armL=[(-6, 8), (-4, 6), (-5, 7), (-4, 7)][i], handR=0.9, handL=-0.9)
        for k, (x, y) in enumerate(cough):
            b.px(CX + 12 + x, GROUND + y, BRASS, 5 if k % 2 == 0 else 4)
            if k % 3 == 0:
                b.px(CX + 13 + x, GROUND + y, EYEWHITE, 5)
        return b
    if a == 'hit':
        return F(lean=-4, tilt=-0.10, hollow=0.55, eye=2, squat=2, glow=2, armR=(21, 14), armL=(-21, 14))
    if a == 'sleep':
        # the largest cap in the cavern, and nothing else to see
        return father(sink=40, arms=False, feet=False, soil=40, droop=[1.25, 1.2][i], capdy=[-1, 0][i], glow=[0, 1][i], eye=0, tilt=0.03, collar=False)
    if a == 'wake':
        # it tilts, slowly, toward you
        sk = [38, 30, 18, 7, 0][i]
        return father(sink=sk, arms=sk < 10, feet=sk == 0, soil=[40, 38, 34, 30, 0][i], droop=[1.1, 1.0, 1.0, 1.0, 1.0][i], tilt=[-0.10, -0.20, -0.22, -0.12, 0.0][i],
                      capdy=[1, 2, 2, 1, 0][i], glow=[1, 1, 2, 2, 1][i], eye=[1, 2, 2, 2, 1][i], collar=sk < 20, armR=(17, 20), armL=(-17, 20),
                      dust=specks(120 + i, [4, 8, 10, 8, 0][i], -46, 46, -6, 1, (4, 3, 2)))
    if a == 'death':
        if i == 0:
            return F(lean=-5, tilt=-0.20, hollow=1.7, eye=3, glow=3, armR=(26, -6), armL=(-26, -4), squat=1)
        if i == 1:
            return F(lean=2, tilt=0.10, hollow=1.5, eye=2, glow=2, squat=8, droop=1.3, armR=(19, 16), armL=(-19, 16))
        if i == 2:
            return F(lean=4, tilt=0.15, hollow=1.3, eye=1, glow=1, squat=18, droop=1.6, capw=0.98, caph=0.92, armR=(19, 14), armL=(-19, 14), lenR=0.9, lenL=0.9)
        return remains_pose(i - 3, torn)
    return F()


def remains_pose(k, torn=False):
    """The cap folding down over what held it up. 0 and 1 are the fall, 2 is what stays."""
    k = max(0, min(2, k))
    return father(torn=torn, lean=[5, 3, 2][k], tilt=[0.16, 0.09, 0.07][k], hollow=0.6, eye=0, glow=[1, 0, 0][k], dim=(k == 2),
                  squat=[27, 34, 37][k], droop=[1.9, 2.1, 2.1][k], capw=[0.97, 0.97, 0.98][k], caph=[0.86, 0.70, 0.60][k], capdy=[0, 0, 0][k],
                  arms=True, armR=[(20, 9), (23, 7), (25, 6)][k], armL=[(-20, 9), (-23, 7), (-25, 6)][k], lenR=0.85, lenL=0.85, handR=0.6, handL=-0.6,
                  collar=False, pits=False, feet_under=True, roots=[(-2, 0), (2, 0), (-3, 0), (0, 0), (3, 0)],
                  dust=specks(130 + k, [12, 16, 5][k], -56, 56, -9, 1, (4, 3, 2)))


BASE_ANIMS = [('idle', 4, 4, True), ('walk', 6, 7, True), ('lumber', 6, 9, True), ('sow', 5, 8, False), ('shed', 4, 9, True), ('raise', 3, 7, False),
              ('slam', 4, 12, False), ('root', 4, 8, False), ('breath', 4, 5, False), ('open', 4, 12, False), ('bloom', 4, 8, True),
              ('spent', 4, 4, True), ('close', 3, 8, False), ('choke', 4, 7, True), ('hit', 1, 6, False), ('sleep', 2, 1.5, True),
              ('wake', 5, 4, False), ('death', 6, 4, False)]
TORN = ('idle', 'walk', 'lumber', 'sow', 'shed', 'raise', 'slam', 'root', 'breath', 'close', 'choke', 'hit', 'death')
ANIMS = BASE_ANIMS + [(n + '_b', c, f, l) for (n, c, f, l) in BASE_ANIMS if n in TORN]


def boss_frame(anim, i):
    return ghost(frame(anim, i).image(PAL), -2, -1, 0.22)


def remains():
    """What is left: the cap folded down on its own roots, gone dark, and dust."""
    b = remains_pose(2, True)          # he dies with the cap split
    loam(b, CX - 50, CX - 22, GROUND + 3, seed=11, hgt=3)
    loam(b, CX + 24, CX + 52, GROUND + 3, seed=12, hgt=3)
    for (x, y, sd) in specks(140, 14, -60, 60, -4, 6, (3, 2, 2)):
        b.px(CX + x, GROUND + y, BONE, sd)
    return b


# --------------------------------------------------------------- sporelings

SW_, SH_ = 32, 32
SG = 27


def sporeling(anim, i):
    """A cap on two root legs that has walked out of a puffball: knee high,
    in no hurry, and full of the same dust."""
    b = Buf(SW_, SH_)
    cx = 15
    bob = 0
    step = 0
    lean = 0
    capdy = 0
    squash = 0
    eye = 1
    burst = 0
    if anim == 'idle':
        bob = [0, 1][i]
    elif anim == 'walk':
        step = [2, 0, -2, 0][i]
        bob = [0, 1, 0, 1][i]
        lean = [1, 0, -1, 0][i]
    elif anim == 'attack':
        lean = [-2, 3, 1][i]
        capdy = [-2, 2, 0][i]
        eye = 2
        squash = [0, 1, 0][i]
    elif anim == 'hit':
        lean = -2
        capdy = -1
        eye = 2
    elif anim == 'death':
        burst = i + 1
    if burst >= 2:
        # the cap is gone: a split stalk, and its dust going up
        st = Buf(SW_, SH_)
        st.rect(cx - 3, SG - 5, cx + 2, SG - 1, BONE, 3)
        st.rect(cx - 3, SG - 5, cx - 2, SG - 1, BONE, 4)
        st.px(cx + 2, SG - 2, BONE, 2)
        for x in range(cx - 3, cx + 3):
            st.px(x, SG - 6 - (x % 2), BONE, 3 if x % 2 else 4)
        if burst >= 4:
            st = Buf(SW_, SH_)
            st.rect(cx - 4, SG - 2, cx + 3, SG - 1, BONE, 2)
            st.px(cx - 2, SG - 3, BONE, 3)
            st.px(cx + 1, SG - 3, BONE, 3)
        st.outline()
        b.blit(st)
        n = [0, 0, 14, 18, 10][burst]
        rr = [0, 0, 6, 10, 13][burst]
        for k in range(n):
            a2 = k * 2.39996
            r = rr * (0.45 + 0.55 * ((k * 7) % 5) / 4.0)
            b.px(cx + math.cos(a2) * r, SG - 9 - burst * 2 + math.sin(a2) * r * 0.6, GLOW, [5, 4, 3][k % 3] if burst < 4 else [3, 2][k % 2])
        return b
    by = SG - 1 + bob
    # legs: two bits of root
    lg = Buf(SW_, SH_)
    for (lx, sx, far) in ((cx - 3, -step, True), (cx + 2, step, False)):
        lift = 1 if (sx > 0 and anim == 'walk') else 0
        lg.line(lx, by - 5, lx + sx * 0.5, by - 2, BARK, 2 if far else 3)
        lg.line(lx + sx * 0.5, by - 2, lx + sx, SG - lift, BARK, 2 if far else 3)
        lg.px(lx + sx + 1, SG - lift, BARK, 2 if far else 4)
    lg.outline()
    b.blit(lg)
    # the stalk: a little barrel with its own hollow
    st = Buf(SW_, SH_)
    sx0 = cx - 4 + lean // 2
    st.rect(sx0, by - 11 + squash, sx0 + 7, by - 4, BONE, 3)
    st.rect(sx0 - 1, by - 7, sx0 + 8, by - 4, BONE, 3)
    st.rect(sx0, by - 3, sx0 + 7, by - 3, BONE, 2)
    for y in range(by - 11 + squash, by - 3):
        st.px(sx0 if y < by - 7 else sx0 - 1, y, BONE, 4)
        st.px(sx0 + 1, y, BONE, 4)
        st.px(sx0 + 7 if y < by - 7 else sx0 + 8, y, BONE, 2)
    st.px(sx0 + 3, by - 5, BONE, 2)
    # the hollow, and what looks out of it
    st.rect(sx0 + 4, by - 9 + squash, sx0 + 6, by - 7 + squash, INK, 1)
    st.px(sx0 + 5, by - 6 + squash, INK, 1)
    st.px(sx0 + 5, by - 8 + squash, PORTAL, 5 if eye >= 2 else 3)
    st.outline()
    b.blit(st)
    # gills under the brim
    cxx = cx + lean
    cyy = by - 13 + capdy + squash
    for x in range(cxx - 7, cxx + 8):
        if x % 2 == 0:
            b.px(x, cyy + 3 + (0 if abs(x - cxx) > 4 else 1), GLOW, 4 if anim != 'hit' else 5)
        else:
            b.px(x, cyy + 3 + (0 if abs(x - cxx) > 4 else 1), INK, 1)
    # the cap
    cp = Buf(SW_, SH_)
    for y in range(cyy - 7, cyy + 4):
        for x in range(cxx - 10, cxx + 11):
            dx = (x - cxx) / 9.2
            dy = (y - cyy) / (6.6 if y <= cyy else 3.0)
            if dx * dx + dy * dy > 1.0:
                continue
            lit = dx * -0.45 + dy * -0.75 + 0.2
            sd = 3
            if lit > 0.55:
                sd = 4
            if lit > 0.86:
                sd = 5
            if lit < 0.05:
                sd = 2
            if lit < -0.35 or y > cyy + 1:
                sd = 1 if y > cyy + 1 and dx > 0.2 else 2
            cp.px(x, y, CAP, sd)
    for (wx, wy) in ((-4, -4), (1, -5), (5, -2), (-6, 0), (-1, -1), (3, 1)):
        if cp.filled(cxx + wx, cyy + wy):
            cp.px(cxx + wx, cyy + wy, VEIL, 4)
            if cp.filled(cxx + wx + 1, cyy + wy) and (wx + wy) % 2 == 0:
                cp.px(cxx + wx + 1, cyy + wy, VEIL, 3)
    for x in range(cxx - 8, cxx + 9):
        if cp.filled(x, cyy + 2) and not cp.filled(x, cyy + 3):
            cp.px(x, cyy + 2, VEIL, 3 if x > cxx else 4)
    cp.outline()
    b.blit(cp)
    if anim == 'attack' and i == 1:
        for k in range(6):
            b.px(cxx + 9 + k % 3 * 2, cyy + 1 + (k * 5) % 6, GLOW, 5 - k % 2)
    if burst == 1:
        for k in range(8):
            a2 = k * 0.785
            b.px(cxx + math.cos(a2) * 11, cyy - 1 + math.sin(a2) * 7, GLOW, 5)
    return b


SPORELING_ANIMS = [('idle', 2, 3, True), ('walk', 4, 6, True), ('attack', 3, 9, False), ('hit', 1, 6, False), ('death', 4, 9, False)]


def sporeling_frame(anim, i):
    return ghost(sporeling(anim, i).image(PAL), -1, -1, 0.25)


# --------------------------------------------------------------- puffballs

PFW, PFH = 30, 28
PG = 23


def puffball(stage):
    """0 a button, 1 and 2 growing, 3 ripe, 4 ripe and straining, 5 hatching
    (split, something inside), 6 the empty skin."""
    b = Buf(PFW, PFH)
    cx = 15
    if stage == 6:
        sk = Buf(PFW, PFH)
        for k in range(9):
            a2 = k * 0.70 + 0.2
            r = 7.5 + (k % 3)
            x, y = cx + math.cos(a2) * r, PG - 1 + math.sin(a2) * r * 0.36
            sk.rect(x - 1, y - 1 - (k % 2), x + 1, y, VEIL, 3 if k % 3 else 4)
        sk.ellipse(cx, PG - 1, 6, 2.2, BARK, 2)
        sk.px(cx - 2, PG - 2, GLOW, 2)
        sk.px(cx + 2, PG - 1, GLOW, 3)
        sk.outline()
        b.blit(sk)
        return b
    rx = [3.0, 5.0, 7.5, 9.5, 10.5, 10.0][stage]
    ry = [2.6, 4.2, 6.2, 8.0, 8.6, 7.4][stage]
    cy = PG - ry * 0.86
    ball = Buf(PFW, PFH)
    for y in range(PFH):
        for x in range(PFW):
            dx, dy = (x - cx) / rx, (y - cy) / ry
            # a puffball sits fat on the floor: flattened underneath
            if dy > 0:
                dy *= 1.22
            d = dx * dx + dy * dy
            if d > 1.0:
                continue
            nz = math.sqrt(max(0.0, 1 - d))
            lit = dx * -0.42 + dy * -0.66 + nz * 0.46
            sd = 3
            if lit > 0.50:
                sd = 4
            if lit > 0.80:
                sd = 5
            if lit < 0.16:
                sd = 2
            if lit < -0.20:
                sd = 1
            rp = VEIL
            # it yellows toward the floor
            if dy > 0.45 and stage >= 1:
                rp, sd = BONE, max(1, sd)
            ball.px(x, y, rp, sd)
            # the skin is warty: rows of little pegs, each with its own shadow
            if stage >= 2 and d < 0.86:
                row = (y - int(cy)) // 2
                if (x + row * 2) % 4 == 0 and (y - int(cy)) % 2 == 0:
                    ball.px(x, y, rp, min(5, sd + 1))
                elif (x + row * 2) % 4 == 1 and (y - int(cy)) % 2 == 1 and sd > 1:
                    ball.px(x, y, rp, sd - 1)
    if stage >= 3:
        # ripe: the skin has split at the crown and what is inside shows through the seams
        top = int(round(cy - ry))
        ball.rect(cx - 1, top + 1, cx, top + 1, INK, 1)
        seams = [[(0, 2), (0, 3), (-1, 4), (-1, 5)], [(1, 2), (2, 3), (3, 3), (4, 4)], [(-2, 2), (-3, 2), (-4, 3), (-5, 4)]]
        if stage >= 4:
            seams = [sm + [(sm[-1][0] + (1 if sm[-1][0] > 0 else -1 if sm[-1][0] < -1 else 0), sm[-1][1] + 1), (sm[-1][0] + (2 if sm[-1][0] > 0 else -2 if sm[-1][0] < -1 else -1), sm[-1][1] + 2)] for sm in seams]
            seams.append([(2, 5), (3, 6), (-3, 5)])
        for sm in seams:
            for k, (qx, qy) in enumerate(sm):
                if ball.filled(cx + qx, top + qy):
                    ball.px(cx + qx, top + qy, GLOW, 5 if (k < 2 or stage >= 4) else 4)
    if stage == 5:
        # hatching: the split is wide and a small cap is coming up through it
        top = int(round(cy - ry))
        for y in range(top, top + 7):
            for x in range(cx - 4, cx + 5):
                if abs(x - cx) <= 4 - (y - top) * 0.5 and ball.filled(x, y):
                    ball.px(x, y, INK, 1)
        for y in range(top - 2, top + 3):
            for x in range(cx - 4, cx + 5):
                dx, dy = (x - cx) / 4.4, (y - top) / 2.6
                if dx * dx + dy * dy <= 1.0:
                    ball.px(x, y, CAP, 4 if dx < -0.1 and dy < 0 else 3 if dy < 0.3 else 2)
        ball.px(cx - 1, top - 1, VEIL, 4)
        ball.px(cx + 2, top, VEIL, 4)
        for x in range(cx - 3, cx + 4):
            ball.px(x, top + 3, GLOW, 5 if x % 2 else 3)
    ball.outline()
    b.blit(ball)
    # threads holding it to the floor
    if stage >= 1:
        for (qx, ln) in ((-rx - 1, 2), (rx + 1, 3), (-rx + 2, 1)):
            for t in range(int(ln)):
                b.px(cx + qx + (t if qx > 0 else -t), PG + (0 if t < 2 else 1), BONE, 2)
    return b


def puff(fr):
    """Dust let go all at once: a puffball bursting, a sporeling coming apart,
    a clump from the cap hitting the floor. No outline: it is not a thing."""
    w, hgt = 44, 36
    img = Image.new('RGBA', (w, hgt), (0, 0, 0, 0))
    px = img.load()
    cx, cy = 22, 22
    r = [6, 11, 15, 18, 20][fr]
    dens = [1.0, 0.95, 0.75, 0.5, 0.28][fr]
    rise = [0, 2, 4, 6, 8][fr]
    g = PAL[GLOW]
    rnd = random.Random(7)
    lobes = [(rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0.45, 0.75)) for _ in range(9)]
    for y in range(hgt):
        for x in range(w):
            best = 9.0
            for (lx, ly, lr) in lobes:
                d = math.hypot((x - cx - lx * r * 0.55) / (lr * r), (y - cy + rise - ly * r * 0.36) / (lr * r * 0.78))
                best = min(best, d)
            if best > 1.0:
                continue
            hsh = h(x * 57 + y * 131, fr) % 100 / 100.0
            if best > 0.72 and hsh > dens * (1.4 - best):
                continue
            if hsh > dens + 0.25:
                continue
            sd = 3
            if best < 0.5 and (y - cy + rise) < 0:
                sd = 4
            if best < 0.28 and fr < 3:
                sd = 5
            if (y - cy + rise) > r * 0.25:
                sd = 2
            c = g[sd]
            px[x, y] = (c[0], c[1], c[2], [235, 215, 190, 160, 120][fr])
    # motes thrown clear
    for k in range([6, 10, 12, 10, 6][fr]):
        a2 = k * 2.39996 + fr * 0.3
        rr = r * (1.0 + 0.25 * (k % 3))
        x, y = int(cx + math.cos(a2) * rr), int(cy - rise + math.sin(a2) * rr * 0.62)
        if 0 <= x < w and 0 <= y < hgt:
            c = g[5 if k % 2 else 4]
            px[x, y] = (c[0], c[1], c[2], 255 if fr < 3 else 170)
    return img


def cloud(kind):
    """A billow of the haze that hangs over poisoned ground. Drawn by the game
    over the marked circle, several to a cloud, so it is soft and see-through."""
    w, hgt = [(40, 24), (28, 18), (18, 12)][kind]
    img = Image.new('RGBA', (w, hgt), (0, 0, 0, 0))
    px = img.load()
    g = PAL[GLOW]
    rnd = random.Random(20 + kind)
    n = [6, 4, 3][kind]
    lobes = [(rnd.uniform(0.2, 0.8) * w, rnd.uniform(0.38, 0.66) * hgt, rnd.uniform(0.20, 0.30) * w) for _ in range(n)]
    for y in range(hgt):
        for x in range(w):
            best = 9.0
            top = False
            for (lx, ly, lr) in lobes:
                d = math.hypot((x - lx) / lr, (y - ly) / (lr * 0.62))
                if d < best:
                    best = d
                    top = (y - ly) < -lr * 0.25
            if best > 1.0:
                continue
            # ragged at the edge: a checker that thins out
            if best > 0.78 and (x + y) % 2 == 0:
                continue
            if best > 0.90 and (x + 2 * y) % 3 != 0:
                continue
            sd = 2
            if top and best > 0.45:
                sd = 4
            elif best < 0.55:
                sd = 3
            c = g[sd]
            px[x, y] = (c[0], c[1], c[2], 150 if sd >= 4 else 120)
    return img


def pod(fr):
    """What he throws to plant a puffball: a button of spawn, tumbling."""
    b = Buf(10, 10)
    c = Buf(10, 10)
    c.ellipse(4.5, 4.5, 3.2, 3.2, VEIL, 3)
    c.px(3, 3, VEIL, 5)
    c.px(4, 3, VEIL, 4)
    c.px(6, 6, VEIL, 2)
    c.px(5, 6, VEIL, 2)
    for (x, y) in [((3, 5), (4, 4), (5, 3)), ((3, 3), (4, 4), (5, 5)), ((4, 2), (4, 4), (4, 6)), ((2, 4), (4, 4), (6, 4))][fr % 4]:
        c.px(x, y, GLOW, 5)
    c.outline()
    b.blit(c)
    return b


def clump(fr):
    """A clump of spores on its way down out of the open cap."""
    img = Image.new('RGBA', (8, 16), (0, 0, 0, 0))
    px = img.load()
    g = PAL[GLOW]
    for (x, y, sd, a) in ((3, 12, 5, 255), (4, 12, 4, 255), (3, 13, 4, 255), (4, 13, 3, 255), (2, 12, 3, 255), (5, 13, 2, 255), (3, 11, 5, 255), (4, 11, 4, 255),
                          (3, 9, 4, 200), (4, 8, 3, 180), (3, 6, 3, 150), (4, 4, 2, 120), (3, 2, 2, 90)):
        yy = y - (fr % 2 if y < 10 else 0)
        px[x, yy] = g[sd] + (a,)
    return img


# --------------------------------------------------------------- lantern moss

def moss(fr, lit=True):
    """Lantern moss, a tuft at a time: 0 the first green, 1 a cushion, 2 and 3
    cushions with a lantern standing in them. Unlit, the lanterns are grey."""
    b = Buf(14, 14)
    m = Buf(14, 14)
    cx, gy = 7, 10
    if fr == 0:
        for (x, y, sd) in ((6, 10, 3), (7, 9, 4), (8, 10, 2), (5, 11, 2)):
            m.px(x, y, GRASS, sd)
        b.blit(m)
        return b
    rx, ry = (4.2, 2.4) if fr == 1 else (5.6, 3.2)
    for y in range(14):
        for x in range(14):
            dx, dy = (x - cx) / rx, (y - gy) / ry
            if dx * dx + dy * dy > 1.0:
                continue
            sd = 3
            if dy < -0.3 and dx < 0.3:
                sd = 4
            if dy > 0.35 or dx > 0.6:
                sd = 2
            if (x * 3 + y * 7 + fr) % 5 == 0:
                sd = min(5, sd + 1) if dy < 0 else max(1, sd - 1)
            m.px(x, y, GRASS, sd)
    m.outline(shade=1)
    b.blit(m)
    if fr >= 2:
        # the lantern: a hair of a stalk and a bead of light on it
        for (lx, hgt) in (((cx - 1, 5),) if fr == 2 else ((cx - 3, 4), (cx + 2, 6))):
            for t in range(1, hgt):
                b.px(lx, gy - 1 - t, GRASS, 2 if lit else 1)
            ty = gy - 1 - hgt
            if lit:
                b.px(lx, ty, EYEWHITE, 5)
                b.px(lx, ty - 1, BRASS, 5)
                b.px(lx - 1, ty, BRASS, 4)
                b.px(lx + 1, ty, BRASS, 4)
                b.px(lx, ty + 1, BRASS, 3)
            else:
                b.px(lx, ty, STONE, 3)
                b.px(lx, ty - 1, STONE, 2)
    return b


# --------------------------------------------------------------- the cavern

def dent():
    """Where a shelf the size of a door came down: the floor stove in, flat."""
    b = Buf(56, 30)
    cx, cy = 28, 15
    for y in range(30):
        for x in range(56):
            dx, dy = (x - cx) / 22.0, (y - cy) / 10.0
            d = dx * dx + dy * dy
            if d < 0.42 and (x * 7 + y * 3) % 9 != 0:
                b.px(x, y, DIRT, 1)
            elif d < 0.55 and (x + y) % 2 == 0:
                b.px(x, y, DIRT, 1)
    for k in range(9):
        a2 = k * 0.70 + 0.3
        r0, r1 = 0.55, 0.95 + 0.12 * (k % 3)
        x0, y0 = cx + math.cos(a2) * 22 * r0, cy + math.sin(a2) * 10 * r0
        x1, y1 = cx + math.cos(a2 + 0.12) * 22 * r1, cy + math.sin(a2 + 0.12) * 10 * r1
        b.line(x0, y0, x1, y1, INK, 2)
        if k % 2 == 0:
            b.px(x1 + 1, y1, DIRT, 4)
    for (x, y) in ((20, 10), (33, 12), (27, 19), (38, 17), (17, 16)):
        b.px(x, y, STONE, 3)
        b.px(x + 1, y, STONE, 2)
    return b


def shelves(fr):
    """What his slam sends up through the floor somewhere else: brackets, each
    the size of a door, standing out of the loam like teeth. 0 the floor
    splitting, 1 and 2 all the way up, 3 going back."""
    w, hgt = 76, 54
    b = Buf(w, hgt)
    gy = 42
    up = [0.22, 1.0, 0.93, 0.5][fr]
    # the floor heaved up round them
    rows = [(-25, -3, 10.0, -1.95, True), (2, -5, 12.0, -1.50, True), (24, -3, 9.5, -1.15, True),
            (-13, 3, 12.5, -1.80, False), (14, 4, 11.5, -1.32, False)]
    for far in (True, False):
        for (ox, oy, r, ang, isfar) in rows:
            if isfar != far:
                continue
            one = Buf(w, hgt)
            rr = r * (0.55 + 0.45 * up)
            # each stands on its root and leans out from the middle
            reach = rr * 0.9 * up
            cx = w / 2 + ox + math.cos(ang) * reach
            cy = gy + oy + math.sin(ang) * reach
            fan(one, cx, cy, rr, ang, 1 if far else 0)
            # it has to come out of the ground, not float on it
            one.ramp[int(gy + oy + 2):, :] = EMPTY
            one.outline()
            b.blit(one)
        if far:
            loam(b, w / 2 - 34, w / 2 + 34, gy - 2, seed=21 + fr, hgt=3)
    loam(b, w / 2 - 30, w / 2 + 32, gy + 5, seed=31, hgt=4 if fr in (1, 2) else 3)
    # clods thrown up
    if fr in (0, 1):
        for k in range(10):
            a2 = -math.pi * (0.1 + 0.8 * ((k * 0.37) % 1.0))
            rr = 22 + (k % 3) * 6 + fr * 6
            b.px(w / 2 + math.cos(a2) * rr, gy - 4 + math.sin(a2) * rr * 0.9, DIRT, 3 + k % 2)
            b.px(w / 2 + math.cos(a2) * rr + 1, gy - 4 + math.sin(a2) * rr * 0.9, DIRT, 2)
    return b


def stalagmite(kind):
    """Dripstone: 0 a tall one, 1 a broken stump, 2 a pair."""
    w, hgt = 30, 50
    b = Buf(w, hgt)
    gy = 45

    def one(cx, top, wd, seed):
        s = Buf(w, hgt)
        for y in range(top, gy + 1):
            k = (y - top) / float(gy - top)
            half = 1.2 + wd * (k ** 0.72) + (1.0 if (h(y // 5, seed) % 3 == 0) else 0.0)
            for x in range(int(cx - half), int(cx + half) + 1):
                nx = (x - cx) / max(0.5, half)
                sd = 3
                if nx < -0.25:
                    sd = 4
                if -0.62 < nx < -0.40 and k > 0.15:
                    sd = 5
                if nx > 0.30:
                    sd = 2
                if nx > 0.72:
                    sd = 1
                # the rings it grew by
                if (y + h(x // 3, seed) % 2) % 6 == 0 and sd > 1:
                    sd -= 1
                s.px(x, y, STONE, sd)
        # wet light on the tip, and a skirt at the foot
        s.px(cx - 1, top + 1, EYEWHITE, 4)
        s.ellipse(cx, gy, wd + 2.5, 2.0, STONE, 2)
        s.hline(int(cx - wd - 1), int(cx), gy - 1, STONE, 3)
        s.outline()
        return s

    if kind == 0:
        b.blit(one(15, 6, 7.0, 1))
    elif kind == 1:
        b.blit(one(15, 26, 8.0, 2))
        for x in range(10, 21):
            b.px(x, 26 + (x % 3 == 0), STONE, 4 if x < 15 else 2)
    else:
        b.blit(one(11, 16, 5.5, 3))
        b.blit(one(20, 28, 4.5, 4))
    # a little moss and one small cap at the foot
    for (x, y, sd) in ((7, gy + 1, 3), (8, gy, 4), (9, gy + 1, 2), (22, gy + 1, 3), (23, gy, 2)):
        b.px(x, y, GRASS, sd)
    return b


def cave_cap(b, cx, gy, hgt, rx, ry, ramp=CAP, lit=0, lean=0):
    """An ordinary cavern mushroom (nothing like as big as him)."""
    s = Buf(b.w, b.h)
    top = gy - hgt
    for y in range(top, gy + 1):
        k = (y - top) / float(max(1, hgt))
        xx = cx + lean * (1 - k) ** 1.4
        wd = 1.2 + 1.0 * k
        for x in range(int(round(xx - wd)), int(round(xx + wd)) + 1):
            s.px(x, y, BONE, 4 if x < xx else 3 if x < xx + wd - 0.4 else 2)
    s.outline()
    b.blit(s)
    c = Buf(b.w, b.h)
    ccx, ccy = cx + lean, top
    for x in range(int(ccx - rx), int(ccx + rx) + 1):
        if x % 2 == 0:
            b.px(x, ccy + int(ry * 0.45) + 1, GLOW, 3 + lit if lit else 2)
    for y in range(int(ccy - ry - 1), int(ccy + ry * 0.5) + 2):
        for x in range(int(ccx - rx - 1), int(ccx + rx) + 2):
            dx = (x - ccx) / rx
            dy = (y - ccy) / (ry if y <= ccy else ry * 0.45)
            if dx * dx + dy * dy > 1.0:
                continue
            l2 = dx * -0.45 + dy * -0.75 + 0.2
            sd = 3
            if l2 > 0.5:
                sd = 4
            if l2 > 0.85:
                sd = 5
            if l2 < 0.0:
                sd = 2
            if l2 < -0.4:
                sd = 1
            c.px(x, y, ramp, sd)
    for k in range(int(rx * 0.9)):
        wx, wy = int(ccx - rx * 0.6 + (k * 5) % int(rx * 1.4 + 1)), int(ccy - ry * 0.7 + (k * 3) % int(ry + 1))
        if c.filled(wx, wy):
            c.px(wx, wy, VEIL, 4)
    c.outline()
    b.blit(c)


def shrooms(kind):
    """Stands of cavern mushrooms for the edges of his field."""
    if kind == 0:
        b = Buf(40, 44)
        cave_cap(b, 12, 39, 22, 9, 6, lean=-2)
        cave_cap(b, 28, 39, 30, 11, 7, lean=2)
        cave_cap(b, 20, 40, 12, 6, 4)
        return b
    if kind == 1:
        b = Buf(24, 46)
        cave_cap(b, 12, 41, 32, 7, 5, ramp=LEATHER, lean=3, lit=1)
        cave_cap(b, 7, 42, 9, 4, 3, ramp=LEATHER)
        return b
    b = Buf(26, 18)
    for (x, hh, r) in ((5, 5, 3), (11, 8, 4), (17, 4, 3), (21, 7, 3)):
        cave_cap(b, x, 14, hh, r, 2.4)
    return b


def boulder():
    """A boulder that the brackets have taken."""
    b = Buf(40, 34)
    r = Buf(40, 34)
    for y in range(34):
        for x in range(40):
            dx, dy = (x - 19) / 15.0, (y - 19) / (10.0 if y < 19 else 8.0)
            d = dx * dx + dy * dy + 0.05 * math.sin(x * 0.9) + 0.04 * math.sin(y * 1.3 + x * 0.4)
            if d > 1.0:
                continue
            l2 = dx * -0.5 + dy * -0.8
            sd = 3
            if l2 > 0.3:
                sd = 4
            if l2 > 0.75:
                sd = 5
            if l2 < -0.15:
                sd = 2
            if l2 < -0.6:
                sd = 1
            if (x * 3 + y * 5) % 13 == 0:
                sd = max(1, sd - 1)
            r.px(x, y, STONE, sd)
    r.line(12, 12, 17, 20, STONE, 1)
    r.line(17, 20, 16, 25, STONE, 1)
    r.outline()
    b.blit(r)
    for (cx, cy, wd, side) in ((31, 17, 7.0, 1), (30, 22, 5.5, 1), (8, 20, 6.0, -1), (22, 11, 5.0, 1)):
        sf = Buf(40, 34)
        shelf(sf, cx, cy, wd, 2.8, side)
        sf.outline()
        b.blit(sf)
    for (x, y, sd) in ((10, 27, 3), (11, 26, 4), (12, 27, 2), (25, 27, 3), (26, 28, 2)):
        b.px(x, y, GRASS, sd)
    return b


def log():
    """A length of something that fell long ago, soft with rot, shelved over."""
    b = Buf(56, 26)
    l = Buf(56, 26)
    capsule(l, [(8, 16), (48, 14)], 6.5, 6.0, BARK, lo=1, hi=4)
    for x in range(6, 51):
        for y in range(6, 24):
            gq = l.get(x, y)
            if gq and (x * 3 + (y // 2) * 7) % 11 == 0:
                l.px(x, y, BARK, max(1, gq[1] - 1))
    # the cut end
    l.ellipse(8, 16, 3.2, 6.2, BONE, 2)
    l.ellipse(8, 16, 2.0, 4.2, BONE, 3)
    l.ellipse(8, 16, 0.8, 1.8, BARK, 2)
    l.outline()
    b.blit(l)
    for (cx, cy, wd, side) in ((22, 9, 6.0, 1), (33, 8, 5.0, -1), (41, 9, 6.5, 1), (28, 12, 4.0, 1)):
        sf = Buf(56, 26)
        shelf(sf, cx, cy, wd, 2.6, side)
        sf.outline()
        b.blit(sf)
    cave_cap(b, 47, 9, 6, 3, 2.2)
    cave_cap(b, 15, 10, 5, 3, 2.0)
    for (x, y, sd) in ((18, 22, 3), (19, 21, 4), (20, 22, 2), (36, 21, 3), (37, 20, 4), (38, 21, 2), (44, 21, 3)):
        b.px(x, y, GRASS, sd)
    return b


def veins(kind):
    """Mycelium showing through the loam, flat: fine pale threads that fork."""
    w, hgt = (56, 30) if kind == 0 else (40, 22)
    b = Buf(w, hgt)
    rnd = random.Random(300 + kind)

    def grow(x, y, a2, n, depth):
        for t in range(n):
            a2 += rnd.uniform(-0.45, 0.45)
            x += math.cos(a2) * 1.6
            y += math.sin(a2) * 0.9
            if not (1 <= x < w - 1 and 1 <= y < hgt - 1):
                return
            b.px(x, y, BONE, 2 if depth else 3)
            if depth < 2 and rnd.random() < 0.16:
                grow(x, y, a2 + rnd.choice((-1, 1)) * rnd.uniform(0.6, 1.1), n - t - 2, depth + 1)

    for k in range(5 if kind == 0 else 4):
        grow(w / 2, hgt / 2, k * 1.3 + 0.4, 16 if kind == 0 else 11, 0)
    b.px(w // 2, hgt // 2, BONE, 4)
    b.px(w // 2 + 1, hgt // 2, GLOW, 2)
    return b


def floor_tile(v):
    """The cavern floor: damp loam, trodden by nothing. 0..2 plain, 3 pebbles,
    4 a thread of mycelium, 5 a few spores caught and glowing faintly."""
    b = Buf(16, 16)
    rnd = random.Random(700 + v)
    for y in range(16):
        for x in range(16):
            b.px(x, y, DIRT, 2)
    # darker damp, in small pools that wrap round the tile's edge
    for _ in range(3):
        cx, cy = rnd.randint(0, 15), rnd.randint(0, 15)
        for (dx, dy) in ((0, 0), (1, 0), (0, 1), (-1, 0), (2, 1), (1, 1), (-1, 1), (1, -1))[:rnd.randint(3, 8)]:
            b.px((cx + dx) % 16, (cy + dy) % 16, DIRT, 1)
    # crumbs of drier loam
    for _ in range(6):
        b.px(rnd.randint(0, 15), rnd.randint(0, 15), DIRT, 3)
    if v == 3:
        for _ in range(3):
            x, y = rnd.randint(2, 12), rnd.randint(2, 13)
            b.px(x, y, STONE, 2)
            b.px(x + 1, y, STONE, 1)
            b.px(x, y - 1, STONE, 3)
    elif v == 4:
        x, y = 2.0, float(rnd.randint(4, 11))
        a2 = 0.1
        for t in range(9):
            a2 += rnd.uniform(-0.5, 0.5)
            x += 1.4
            y += math.sin(a2) * 0.9
            if 0 <= x < 16 and 0 <= y < 16:
                b.px(x, y, DIRT, 4)
    elif v == 5:
        for _ in range(2):
            x, y = rnd.randint(2, 13), rnd.randint(2, 13)
            b.px(x, y, GLOW, 1)
    return b


def buttons(kind):
    """The ring he grew in: button mushrooms no bigger than a thumb, flat to the floor."""
    b = Buf(22, 12)
    rnd = random.Random(900 + kind)
    spots = [(4, 6), (9, 4), (14, 7), (18, 5), (7, 9)] if kind == 0 else [(3, 5), (8, 8), (13, 4), (17, 8)]
    for (x, y) in spots:
        one = Buf(22, 12)
        big = rnd.random() < 0.5
        one.rect(x, y, x + (2 if big else 1), y, VEIL, 4)
        one.px(x, y, VEIL, 5)
        if big:
            one.rect(x, y + 1, x + 2, y + 1, VEIL, 3)
            one.px(x + 2, y + 1, VEIL, 2)
        one.px(x + (1 if big else 0), y + (2 if big else 1), BONE, 2)
        one.outline()
        b.blit(one)
    return b


def haze(kind):
    """A wide sheet of the haze that fills the cavern at the end: thin, ragged,
    drawn many times over so that no edge of it is ever seen for long."""
    w, hgt = 76, 42
    img = Image.new('RGBA', (w, hgt), (0, 0, 0, 0))
    px = img.load()
    g = PAL[GLOW]
    rnd = random.Random(40 + kind)
    lobes = [(rnd.uniform(0.14, 0.86) * w, rnd.uniform(0.30, 0.70) * hgt, rnd.uniform(0.13, 0.22) * w) for _ in range(9)]
    for y in range(hgt):
        for x in range(w):
            best = 9.0
            top = False
            for (lx, ly, lr) in lobes:
                d = math.hypot((x - lx) / lr, (y - ly) / (lr * 0.58))
                if d < best:
                    best = d
                    top = (y - ly) < -lr * 0.2
            if best > 1.0:
                continue
            if best > 0.62 and (x + y) % 2 == 0:
                continue
            if best > 0.84 and (x + 3 * y) % 4 != 0:
                continue
            if best < 0.5 and (x * 3 + y * 5) % 7 == 0:
                continue
            sd = 2
            if top and best > 0.35:
                sd = 3
            c = g[sd]
            px[x, y] = (c[0], c[1], c[2], 118 if sd == 3 else 96)
    return img


def build(pack):
    pack.ground = 'hollow'
    pack.boss('sporefather', boss_frame, ANIMS, FW, FH, (CX, GROUND), cols=12)
    pack.enemy('sporeling', sporeling_frame, SPORELING_ANIMS, SW_, SH_, (15, SG + 1))
    pack.prop('sporefather_puffball', [puffball(i) for i in range(7)], (15, PG), pal=PAL)
    pack.prop('sporefather_puff', [puff(i) for i in range(5)], (22, 24))
    pack.prop('sporefather_cloud_a', cloud(0), (20, 12))
    pack.prop('sporefather_cloud_b', cloud(1), (14, 9))
    pack.prop('sporefather_cloud_c', cloud(2), (9, 6))
    pack.prop('sporefather_pod', [pod(i) for i in range(4)], (5, 5), pal=PAL)
    pack.prop('sporefather_clump', [clump(0), clump(1)], (4, 13))
    pack.prop('sporefather_moss', [moss(i) for i in range(4)], (7, 10), pal=PAL)
    pack.prop('sporefather_moss_dark', [moss(i, False) for i in range(4)], (7, 10), pal=build_palette({GRASS: '#566a62', STONE: '#6c7186'}))
    pack.prop('sporefather_dent', dent(), (28, 15), pal=PAL)
    pack.prop('sporefather_shelves', [shelves(i) for i in range(4)], (38, 44), pal=PAL)
    pack.prop('sporefather_stalagmite', [stalagmite(i) for i in range(3)], (15, 45), pal=PAL)
    pack.prop('sporefather_shrooms_a', shrooms(0), (20, 40), pal=PAL)
    pack.prop('sporefather_shrooms_b', shrooms(1), (12, 42), pal=PAL)
    pack.prop('sporefather_shrooms_c', shrooms(2), (13, 14), pal=PAL)
    pack.prop('sporefather_boulder', boulder(), (19, 28), pal=PAL)
    pack.prop('sporefather_log', log(), (28, 21), pal=PAL)
    pack.prop('sporefather_veins_a', veins(0), (28, 15), pal=PAL)
    pack.prop('sporefather_veins_b', veins(1), (20, 11), pal=PAL)
    pack.prop('sporefather_buttons', [buttons(0), buttons(1)], (11, 7), pal=PAL)
    pack.prop('sporefather_haze_a', haze(0), (38, 21))
    pack.prop('sporefather_haze_b', haze(1), (38, 21))
    pack.prop('sporefather_remains', remains(), (CX, GROUND), pal=PAL)
    for v in range(6):
        pack.tile('sporefather_floor_%d' % v, floor_tile(v), pal=PAL)
