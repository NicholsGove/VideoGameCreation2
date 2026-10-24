"""The Rootwyrm, The Floor Is Its Back (floor 16).

A serpent of root and bark, as long as the tunnel is wide: a head like a log
split down its length (the two halves are its jaws, the pale wood inside is its
mouth, and the teeth set in it are rootglass), four eyes, a crest of splintered
stubs, a dozen plated segments with pale root hairs and a thorn each, three of
them split open and glowing with sap, and a bulb at the tail.

It turns every way, so nothing here is drawn from one side. The head and the
segments are small solid models (a handful of rounded shapes) that are looked
at from above and in front, the way everything in the game is, turned to the
heading that is wanted, lit from the upper left and cut down to the ramps'
shades. `render()` does that; the rest of the file says what the shapes are
and what is painted on them. Heads come in eight headings, segments in sixteen.

Also here: the columns it gets its teeth stuck in, the holes it leaves, the
mound that runs ahead of it underground, the crawling pieces it sheds, burning
sap, the tunnel's floor and dressing, and what is left afterwards."""
import math, random
import numpy as np
from PIL import Image
from core import *
from enemies import ghost

KZ = 0.8                 # how far one unit of height lifts a point on the screen

BARK = WOOD              # the plates and the outside of the head
UNDER = LEATHER          # the body under the plates
PALE = STRAW             # split wood: the inside of the jaws, the end grain
MOUTH = LIP              # the throat
SAP = PORTAL             # rootglass and what runs in it
EYE = EMBER
HAIR_ = BONE             # root hairs, thorns, the rims of the plates

BASE_PAL = {
    BARK: '#6e4a30',
    UNDER: '#4a3530',
    PALE: '#d9b77c',
    MOUTH: '#7c2f3c',
    BONE: '#d8ccaa',
    EYE: '#f2a53c',
    STONE: '#74778a',
    DIRT: '#4c4556',
    DARK: '#2e2a38',
    GRASS: '#5f7f62',
}
PAL = build_palette(BASE_PAL)
# what it is when it is dead: the same wood, gone grey, the sap gone dull
_DEAD = dict(BASE_PAL)
_DEAD.update({BARK: '#6f6258', UNDER: '#4d443f', PALE: '#a89c82', SAP: '#4f7f7a', BONE: '#b3aa92', EYE: '#3a3440', MOUTH: '#4a3038'})
DEAD_PAL = build_palette(_DEAD)

_L = np.array([-0.55, 0.30, 0.78])
LIGHT = _L / np.linalg.norm(_L)


# --------------------------------------------------------------- small maths

def hsh(a, b=0, salt=0):
    """A stable hash of integer arrays (or numbers): texture must not shimmer between frames."""
    a = np.asarray(a).astype(np.int64)
    b = np.asarray(b).astype(np.int64)
    n = (a * 374761393 + b * 668265263 + salt * 2147483647) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def band(lit, lo=1, hi=5):
    """A lighting value (-1..1) as one of a ramp's shades."""
    s = np.full(lit.shape, 3, np.int32)
    s[lit > 0.86] = 4
    s[lit > 0.97] = 5
    s[lit < 0.30] = 2
    s[lit < -0.15] = 1
    return np.clip(s, lo, hi)


def rot_y(P, ang, pivot):
    """Turn points about a sideways axis through `pivot` (x, z). Positive lifts the nose."""
    c, s = math.cos(ang), math.sin(ang)
    x = P[:, 0] - pivot[0]
    z = P[:, 2] - pivot[1]
    out = P.copy()
    out[:, 0] = x * c + z * s + pivot[0]
    out[:, 2] = -x * s + z * c + pivot[1]
    return out


def sd_ellipsoid(P, c, r):
    q = (P - np.asarray(c)) / np.asarray(r)
    k = np.sqrt((q * q).sum(1))
    return (k - 1.0) * min(r)


def sd_sphere(P, c, r):
    return np.sqrt(((P - np.asarray(c)) ** 2).sum(1)) - r


def sd_capsule(P, a, b, ra, rb=None):
    """A rounded stick from a to b, thinner at b when rb is given."""
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    rb = ra if rb is None else rb
    ab = b - a
    t = np.clip(((P - a) @ ab) / max(1e-6, ab @ ab), 0.0, 1.0)
    q = P - (a + t[:, None] * ab)
    return np.sqrt((q * q).sum(1)) - (ra + (rb - ra) * t)


# --------------------------------------------------------------- the renderer

class Model:
    """Shapes, each with a distance function and a painter. Model space: x is
    forward (the way the thing is heading), y is its left-to-right, z is up, the
    ground is z = 0."""

    def __init__(self):
        self.prims = []          # (sdf(P) -> d, paint(P, N, lit) -> (ramp, shade))
        self.marks = []          # (point, fn(buf, x, y)): pixels put on afterwards where a point shows
        self.hairs = []          # (from, to, ramp, shade): thin lines that stick out past the outline

    def add(self, sdf, paint):
        self.prims.append((sdf, paint))

    def dist(self, P):
        d = np.full(len(P), 1e9)
        k = np.zeros(len(P), np.int32)
        for i, (sdf, _) in enumerate(self.prims):
            di = sdf(P)
            m = di < d
            d[m] = di[m]
            k[m] = i
        return d, k


def flat(ramp, lo=1, hi=5, bias=0):
    def paint(P, N, lit):
        return np.full(len(P), ramp, np.int32), np.clip(band(lit, lo, hi) + bias, 1, 5)
    return paint


def render(model, yaw_deg, w, h, ox, oy, zmax=56.0, ink=True):
    """Look at a model turned to `yaw_deg` (0 = heading right, 90 = heading down
    the screen, toward the viewer). Returns (Buf, depth, project) where project
    maps a model point to the pixel it lands on and how deep it is."""
    yaw = math.radians(yaw_deg)
    cy, sy_ = math.cos(yaw), math.sin(yaw)
    ys, xs = np.mgrid[0:h, 0:w]
    sx = (xs - ox).astype(np.float64).ravel()
    sy = (ys - oy).astype(np.float64).ravel()
    n = len(sx)
    norm = math.sqrt(1.0 + KZ * KZ)
    # a ray keeps its place on the screen: as it falls, it moves away from the viewer
    O = np.stack([sx, sy + KZ * zmax, np.full(n, zmax)], 1)
    D = np.array([0.0, -KZ, -1.0]) / norm
    tmax = zmax * norm

    def to_model(Pw):
        out = Pw.copy()
        out[:, 0] = Pw[:, 0] * cy + Pw[:, 1] * sy_
        out[:, 1] = -Pw[:, 0] * sy_ + Pw[:, 1] * cy
        return out

    t = np.zeros(n)
    hit = np.zeros(n, bool)
    live = np.ones(n, bool)
    for _ in range(90):
        idx = np.nonzero(live)[0]
        if len(idx) == 0:
            break
        P = to_model(O[idx] + t[idx, None] * D)
        d, _k = model.dist(P)
        got = d < 0.22
        hit[idx[got]] = True
        live[idx[got]] = False
        adv = ~got
        t[idx[adv]] += np.maximum(d[adv] * 0.85, 0.25)
        gone = t[idx] > tmax
        live[idx[gone & adv]] = False
    b = Buf(w, h)
    depth = np.full(n, 1e9)
    idx = np.nonzero(hit)[0]
    if len(idx):
        P = to_model(O[idx] + t[idx, None] * D)
        d, k = model.dist(P)
        e = 0.55
        N = np.zeros((len(idx), 3))
        for a in range(3):
            dv = np.zeros(3)
            dv[a] = e
            N[:, a] = model.dist(P + dv)[0] - model.dist(P - dv)[0]
        N /= np.maximum(1e-6, np.sqrt((N * N).sum(1)))[:, None]
        # the light is in the world, so turn the normals back out of model space
        Nw = N.copy()
        Nw[:, 0] = N[:, 0] * cy - N[:, 1] * sy_
        Nw[:, 1] = N[:, 0] * sy_ + N[:, 1] * cy
        lit = Nw @ LIGHT
        ramp = np.zeros(len(idx), np.int32)
        shade = np.zeros(len(idx), np.int32)
        for i, (_, paint) in enumerate(model.prims):
            m = k == i
            if m.any():
                r_, s_ = paint(P[m], N[m], lit[m])
                ramp[m] = r_
                shade[m] = s_
        b.ramp.ravel()[idx] = ramp.astype(np.uint8)
        b.shade.ravel()[idx] = np.clip(shade, 0, 5).astype(np.uint8)
        depth[idx] = t[idx]
    depth = depth.reshape(h, w)
    if ink:
        # where something nearer stands in front of something further, the further thing gets a dark edge
        f = b.ramp != EMPTY
        dark = np.zeros((h, w), np.int32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            nd = np.roll(np.roll(depth, dy, 0), dx, 1)
            gap = depth - nd
            dark = np.maximum(dark, np.where(f & (nd < 1e8) & (gap > 2.4), np.where(gap > 4.5, 2, 1), 0))
        sh = b.shade.astype(np.int32)
        sh = np.where(dark == 2, 0, np.where(dark == 1, np.minimum(sh, 1), sh))
        b.shade = sh.astype(np.uint8)

    def project(p):
        """Model point -> (pixel x, pixel y, depth along the ray)."""
        wx = p[0] * cy - p[1] * sy_
        wy = p[0] * sy_ + p[1] * cy
        px = wx + ox
        py = wy - KZ * p[2] + oy
        return px, py, (zmax - p[2]) * norm

    def shows(p, slack=1.6):
        px, py, dz = project(p)
        ix, iy = int(round(px)), int(round(py))
        if not (0 <= ix < w and 0 <= iy < h):
            return False
        return dz <= depth[iy, ix] + slack

    return b, depth, project, shows


def finish(model, b, project, shows, outline=True):
    """Marks, the outline, then the hairs that stick out past it."""
    for (p, fn) in model.marks:
        if shows(p):
            px, py, _ = project(p)
            fn(b, int(round(px)), int(round(py)))
    if outline:
        b.outline()
    for (p0, p1, ramp, shade) in model.hairs:
        if not shows(p0, 2.5):
            continue
        x0, y0, _ = project(p0)
        x1, y1, _ = project(p1)
        nn = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        # a hair hangs: it leaves the body sideways and then drops
        for i in range(nn + 1):
            tt = i / max(1, nn)
            x = int(round(x0 + (x1 - x0) * (1.0 - (1.0 - tt) ** 2)))
            y = int(round(y0 + (y1 - y0) * tt * tt))
            if b.inside(x, y) and (not b.filled(x, y) or b.get(x, y)[1] == 0):
                b.px(x, y, ramp, shade if tt < 0.7 else max(1, shade - 1))
    return b


# --------------------------------------------------------------- bark

def bark_paint(axis_z, radius, ramp=BARK, salt=0, lo=1, hi=5, rim=None):
    """Bark on a log lying along x: long furrows that jog and break, the odd pale ridge."""
    def paint(P, N, lit):
        ang = np.arctan2(P[:, 1], P[:, 2] - axis_z)
        arc = ang * radius                       # distance round the log, in pixels
        col = np.floor(arc / 4.0 + 0.35 * np.sin(P[:, 0] * 0.31 + salt)).astype(np.int64)
        fr = arc / 4.0 + 0.35 * np.sin(P[:, 0] * 0.31 + salt) - col
        run = np.floor((P[:, 0] + (hsh(col, 0, salt) % 9)) / 9.0).astype(np.int64)
        gapy = (hsh(col, run, salt + 1) % 5) == 0   # a furrow does not run the whole length
        s = band(lit, lo, hi)
        furrow = (fr < 0.27) & ~gapy
        ridge = (fr > 0.55) & (fr < 0.80) & ((hsh(col, run, salt + 2) % 4) == 0)
        s = np.where(furrow, s - 1, s)
        s = np.where(ridge & (s >= 3), s + 1, s)
        r = np.full(len(P), ramp, np.int32)
        return r, np.clip(s, lo, hi)
    return paint


# --------------------------------------------------------------- body segments

SEG_W, SEG_H = 36, 40
SEG_OX, SEG_OY = 18, 29


def segment(kind='plate', scale=1.0, glow=1, swell=0.0, dead=False):
    """One link of the body: a bead of root with a saddle of bark over its back
    and a thorn on the saddle. `soft` links have the saddle split along the
    spine and sap showing; the `bulb` is the tail."""
    m = Model()
    R = 10.4 * scale
    cz = R + 0.6
    C = (0.0, 0.0, cz)
    if kind == 'bulb':
        Rb = 11.6 * scale
        cz = Rb + 0.4
        C = (0.5, 0.0, cz)
        sw = 1.0 + swell * 0.12

        def paint_bulb(P, N, lit):
            s = band(lit, 1, 5)
            r = np.full(len(P), BARK, np.int32)
            x, y, z = P[:, 0] - C[0], P[:, 1], P[:, 2] - cz
            # petals of bark that have not opened: seams run from the crown down, sap in them
            ang = np.arctan2(y, x)
            seam = np.abs(((ang + math.pi / 4) % (math.pi / 2)) - math.pi / 4)
            rho = np.sqrt(x * x + y * y)
            wide = 0.75 + swell * 1.6
            on = (seam * rho < wide) & (z > -3.5)
            crown = (rho < 2.2 + swell * 2.5) & (z > 0)
            r = np.where(on | crown, SAP, r)
            if dead:
                s = np.where(on | crown, 1, s)
            else:
                s = np.where(on | crown, np.clip(2 + glow + (rho < 5) * 1, 2, 5), s)
            # the petals overlap like an onion's: a dark line under each edge
            edge = (seam * rho >= wide) & (seam * rho < wide + 1.1) & (z > -3.5)
            s = np.where(edge & ~crown, np.maximum(1, s - 1), s)
            low = z < -5.5
            r = np.where(low, UNDER, r)
            s = np.where(low, np.clip(s, 1, 3), s)
            return r, s
        m.add(lambda P: sd_ellipsoid(P, C, (Rb * sw, Rb * sw, Rb * sw)), paint_bulb)
        # the sting: a rootlet out of the back of it
        m.add(lambda P: sd_capsule(P, (-Rb + 2, 0, cz - 2), (-Rb - 6.5, 0, cz + 1.5), 2.6, 0.7), flat(BONE, 2, 5))
        for sgn in (-1, 1):
            m.hairs.append(((-4, sgn * Rb * 0.92, cz - 5), (-8, sgn * (Rb + 4.5), 1.0), BONE, 3))
            m.hairs.append(((3, sgn * Rb * 0.95, cz - 5), (2, sgn * (Rb + 4.0), 0.5), BONE, 4))
        return m

    soft = kind == 'soft'
    # the bead
    def paint_under(P, N, lit):
        s = band(lit, 1, 4)
        r = np.full(len(P), UNDER, np.int32)
        # rings round it, like a root's
        ring = (np.floor((P[:, 0] + 40) / 3.0).astype(np.int64) % 2) == 0
        s = np.where(ring & (s > 1), s - 1, s)
        return r, np.clip(s, 1, 4)
    m.add(lambda P: sd_ellipsoid(P, C, (12.6 * scale, R, R)), paint_under)

    # the saddle of bark
    Rp = R + 1.5
    x_back, x_front = -8.6 * scale, 11.4 * scale
    z_cut = cz - 2.6 * scale
    split = (3.3 + swell * 1.6) * scale if soft else 0.0

    def sd_plate(P):
        d = sd_ellipsoid(P, C, (13.6 * scale, Rp, Rp))
        d = np.maximum(d, z_cut - P[:, 2])
        d = np.maximum(d, P[:, 0] - x_front)
        d = np.maximum(d, x_back - P[:, 0])
        if soft:
            # torn open along the spine, wider in the middle
            half = split * (1.0 - (P[:, 0] / (12.5 * scale)) ** 2).clip(0.15, 1)
            d = np.maximum(d, half - np.abs(P[:, 1]))
        return d
    bark = bark_paint(cz, Rp, BARK, salt=3)

    def paint_plate(P, N, lit):
        r, s = bark(P, N, lit)
        # the edges of the saddle are pale where the bark is thin
        rim = (P[:, 2] < z_cut + 1.0) | (P[:, 0] < x_back + 1.0)
        if soft:
            half = split * (1.0 - (P[:, 0] / (12.5 * scale)) ** 2).clip(0.15, 1)
            rim |= np.abs(P[:, 1]) < half + 1.15
        r = np.where(rim, PALE, r)
        s = np.where(rim, np.clip(band(lit, 2, 4), 2, 4), s)
        if dead:
            s = np.where(rim, np.minimum(s, 3), s)
        return r, s
    m.add(sd_plate, paint_plate)

    if soft:
        # what is under the split: sap, brightest along the middle
        def paint_sap(P, N, lit):
            a = np.abs(P[:, 1])
            if dead:
                s = np.where(a < 1.2, 2, 1)
            else:
                s = np.where(a < 1.3 + swell, 3 + glow, np.where(a < 2.6 + swell, 2 + glow, 1 + glow))
            s = np.where(N[:, 2] < 0.35, np.minimum(s, 2), s)
            return np.full(len(P), SAP, np.int32), np.clip(s, 1, 5)
        bz = cz + swell * 2.2
        m.add(lambda P: sd_ellipsoid(P, (0, 0, bz), (11.0 * scale, (R - 0.3), R + 0.9 + swell * 1.2)), paint_sap)
    else:
        # a thorn on the saddle, leaning back
        top = cz + Rp
        m.add(lambda P: sd_capsule(P, (1.5 * scale, 0, top - 2.0), (-4.2 * scale, 0, top + 4.6 * scale), 2.5 * scale, 0.6),
              flat(BONE, 2, 5))
    # root hairs under the saddle
    for sgn in (-1, 1):
        for (x, reach, drop, sd) in ((-5.5, 4.5, 1.0, 4), (0.5, 5.5, 0.0, 3), (6.0, 4.0, 1.5, 4)):
            m.hairs.append(((x * scale, sgn * R * 0.97, cz - 4.2), ((x - 2.0) * scale, sgn * (R + reach), drop), BONE, sd))
    return m


def seg_frame(yaw, kind='plate', scale=1.0, glow=1, swell=0.0, dead=False, pal=None, roots=0):
    m = segment(kind, scale, glow, swell, dead)
    b, depth, project, shows = render(m, yaw, SEG_W, SEG_H, SEG_OX, SEG_OY, zmax=40.0)
    finish(m, b, project, shows)
    if roots:
        overgrow(b, roots + int(yaw))
    return b


def overgrow(b, seed, n=3, ramp=GRASS):
    """Rootlets and moss over something that has stopped moving."""
    rnd = random.Random(seed)
    f = b.ramp != EMPTY
    ys, xs = np.nonzero(f)
    if len(xs) == 0:
        return
    for _ in range(n):
        i = rnd.randrange(len(xs))
        x, y = int(xs[i]), int(ys[i])
        for t in range(rnd.randint(4, 8)):
            if b.filled(x, y) and b.get(x, y)[1] > 0:
                b.px(x, y, BONE if t % 3 else ramp, 3 if t % 2 else 2)
            x += rnd.choice((-1, 0, 1))
            y += rnd.choice((0, 1, 1))


YAWS16 = [i * 22.5 for i in range(16)]


def seg_set(pack, name, pal=PAL, **kw):
    """Sixteen headings of one link, in two props of eight (a prop sheet is 512 wide)."""
    frames = [seg_frame(y, **kw) for y in YAWS16]
    pack.prop(name + '_0', frames[:8], (SEG_OX, SEG_OY), pal=pal)
    pack.prop(name + '_1', frames[8:], (SEG_OX, SEG_OY), pal=pal)
    return frames


# --------------------------------------------------------------- the head

HW, HH = 80, 92
HOX, HOY = 40, 56
AZ = 14.0                # the height of the log's axis
HR = 12.6                # the log's radius
XH = -2.0                # where the split ends: the hinge of the jaws
XU, XL = 27.0, 24.5      # the ends of the upper and lower jaw
TAPER = 0.105            # how much narrower the jaws get toward the front


def head_pose(**kw):
    p = dict(pitch=0.16, ju=0.06, jl=0.08, lift=2.0, sink=0.0, eyes=1, dead=False, glow=1,
             mound=0.0, roll=0.0, crest=True, drip=0, piv=-15.0)
    p.update(kw)
    return p


def head_model(p):
    m = Model()
    lift = p['lift'] - p['sink']
    pitch = p['pitch']
    ju, jl = p['ju'], p['jl']
    dead = p['dead']

    def to_head(P):
        Q = P.copy()
        Q[:, 2] -= lift
        return rot_y(Q, -pitch, (p['piv'], AZ))

    def jaw_up(Q):
        return rot_y(Q, -ju, (XH, AZ))

    def jaw_lo(Q):
        return rot_y(Q, jl, (XH, AZ))

    def radial(Q):
        return np.sqrt(Q[:, 1] ** 2 + (Q[:, 2] - AZ) ** 2)

    bark = bark_paint(AZ, HR, BARK, salt=7)

    # the back of the skull, rounded
    def sd_skull(P):
        Q = to_head(P)
        d = np.maximum(radial(Q) - HR, Q[:, 0] - (XH + 1.0))
        d = np.maximum(d, -11.0 - Q[:, 0])
        return np.minimum(d, sd_ellipsoid(Q, (-11.0, 0, AZ), (7.5, HR, HR)))

    def paint_skull(P, N, lit):
        Q = to_head(P)
        r, s = bark(Q, N, lit)
        # the face of the skull inside the mouth is the throat
        throat = Q[:, 0] > XH + 0.2
        r = np.where(throat, MOUTH, r)
        s = np.where(throat, 1, s)
        return r, s
    m.add(sd_skull, paint_skull)

    def jaw_sd(Q, upper):
        x = Q[:, 0]
        rad = HR - TAPER * np.clip(x - XH, 0, None) - (0 if upper else 0.6)
        d = np.maximum(radial(Q) - rad, x - (XU if upper else XL))
        d = np.maximum(d, (XH - 4.0) - x)
        if upper:
            d = np.maximum(d, (AZ + 0.55) - Q[:, 2])
        else:
            d = np.maximum(d, Q[:, 2] - (AZ - 0.55))
        return d

    def jaw_paint(Q, N, lit, upper):
        r, s = bark(Q, N, lit)
        x = Q[:, 0]
        rho = radial(Q)
        rad = HR - TAPER * np.clip(x - XH, 0, None) - (0 if upper else 0.6)
        front = XU if upper else XL
        cap = x > front - 0.85
        cut = (np.abs(Q[:, 2] - AZ) < 1.45) & ~cap
        # end grain: growth rings, the bark round it, the pith
        ring = (np.floor(rho / 2.4).astype(np.int64) % 2) == 0
        cs = np.where(ring, 3, 4)
        cs = np.where(rho < 1.5, 2, cs)
        cs = np.where(lit < 0.0, cs - 1, cs)
        rimc = rho > rad - 1.7
        r = np.where(cap & ~rimc, PALE, r)
        s = np.where(cap & ~rimc, cs, s)
        s = np.where(cap & rimc, 1, s)
        # the split faces: pale wood with the grain running back, red and dark toward the throat
        grain = (np.floor((Q[:, 1] + 30) / 2.2).astype(np.int64) % 3) == 0
        deep = x < front - 5.0
        r = np.where(cut & ~deep, PALE, r)
        s = np.where(cut & ~deep, np.where(grain, 2, 3), s)
        r = np.where(cut & deep, MOUTH, r)
        s = np.where(cut & deep, np.where(x < XH + 5, 1, np.where(grain, 2, 3)), s)
        return r, np.clip(s, 1, 5)

    m.add(lambda P: jaw_sd(jaw_up(to_head(P)), True), lambda P, N, lit: jaw_paint(jaw_up(to_head(P)), N, lit, True))
    m.add(lambda P: jaw_sd(jaw_lo(to_head(P)), False), lambda P, N, lit: jaw_paint(jaw_lo(to_head(P)), N, lit, False))

    # rootglass teeth, set in the split faces
    up_teeth = []
    for x in (6.5, 11.5, 16.5, 21.5):
        rad = HR - TAPER * (x - XH) - 2.4
        for sg in (-1, 1):
            up_teeth.append(((x, sg * rad, AZ + 1.0), (x + 0.8, sg * (rad - 0.4), AZ - 3.6 - (x % 2)), 1.5))
    for y in (-5.0, 0.0, 5.0):
        up_teeth.append(((XU - 2.2, y, AZ + 1.0), (XU - 1.6, y, AZ - 4.2 + abs(y) * 0.15), 1.6))
    lo_teeth = []
    for x in (4.0, 9.0, 14.0, 19.0):
        rad = HR - TAPER * (x - XH) - 2.4
        for sg in (-1, 1):
            lo_teeth.append(((x, sg * rad, AZ - 1.0), (x + 0.6, sg * (rad - 0.3), AZ + 3.2), 1.4))
    for y in (-3.5, 3.5):
        lo_teeth.append(((XL - 2.0, y, AZ - 1.0), (XL - 1.4, y, AZ + 3.4), 1.5))

    def teeth_sd(Q, teeth):
        d = np.full(len(Q), 1e9)
        for (a, b_, r0) in teeth:
            d = np.minimum(d, sd_capsule(Q, a, b_, r0, 0.35))
        return d

    def paint_tooth(P, N, lit):
        s = np.clip(band(lit, 2, 5) + 1, 3, 5)
        if dead:
            s = np.clip(s - 2, 1, 3)
        return np.full(len(P), SAP, np.int32), s
    m.add(lambda P: teeth_sd(jaw_up(to_head(P)), up_teeth), paint_tooth)
    m.add(lambda P: teeth_sd(jaw_lo(to_head(P)), lo_teeth), paint_tooth)

    # four eyes on the upper jaw: a pair forward and high, a pair back and wide
    eyes = []
    for sg in (-1, 1):
        eyes.append(((8.0, sg * HR * 0.50, AZ + HR * 0.80), 2.9))
        eyes.append(((1.0, sg * HR * 0.78, AZ + HR * 0.56), 2.7))

    def eyes_sd(P):
        Q = jaw_up(to_head(P))
        d = np.full(len(Q), 1e9)
        for (c, r0) in eyes:
            d = np.minimum(d, sd_sphere(Q, c, r0))
        return d

    def paint_eye(P, N, lit):
        if dead or p['eyes'] == 0:
            return np.full(len(P), DARK, np.int32), np.clip(band(lit, 1, 3), 1, 3)
        s = np.clip(band(lit, 3, 5) + (p['eyes'] - 1), 3, 5)
        return np.full(len(P), EYE, np.int32), s
    m.add(eyes_sd, paint_eye)

    # a brow of bark over each eye, so it glares
    def brow_sd(P):
        Q = jaw_up(to_head(P))
        d = np.full(len(Q), 1e9)
        for sg in (-1, 1):
            d = np.minimum(d, sd_capsule(Q, (4.0, sg * HR * 0.50, AZ + HR * 0.93), (10.5, sg * HR * 0.70, AZ + HR * 0.80), 1.5, 1.0))
            d = np.minimum(d, sd_capsule(Q, (-2.5, sg * HR * 0.80, AZ + HR * 0.70), (3.0, sg * HR * 0.98, AZ + HR * 0.55), 1.4, 0.9))
        return d
    m.add(brow_sd, lambda P, N, lit: (np.full(len(P), BARK, np.int32), np.clip(band(lit, 1, 5) - 1, 1, 4)))

    # the crest: splintered stubs along the spine, and two broken branches swept back like horns
    def crest_sd(P):
        Q = to_head(P)
        d = np.full(len(Q), 1e9)
        if p['crest']:
            for (x, hgt) in ((-14.0, 6.0), (-8.5, 9.0), (-3.0, 7.0)):
                d = np.minimum(d, sd_capsule(Q, (x, 0, AZ + HR - 2.0), (x - 5.0, 0, AZ + HR + hgt), 2.6, 0.7))
        for sg in (-1, 1):
            d = np.minimum(d, sd_capsule(Q, (-8.0, sg * (HR - 3.0), AZ + 5.0), (-17.0, sg * (HR + 6.5), AZ + 11.0), 3.2, 1.8))
        return d

    def paint_crest(P, N, lit):
        Q = to_head(P)
        s = band(lit, 1, 5)
        r = np.full(len(P), BARK, np.int32)
        tip = (Q[:, 2] > AZ + HR + 4.0) | (np.abs(Q[:, 1]) > HR + 4.5)
        r = np.where(tip, PALE, r)
        s = np.where(tip, np.clip(s, 2, 4), s)
        return r, s
    m.add(crest_sd, paint_crest)

    # pupils: a dark slit in each eye, put on afterwards where the eye shows
    if not dead and p['eyes'] > 0:
        def to_world_eye(c):
            # an eye's centre, from jaw space back to model space
            Q = np.array([c], float)
            Q = rot_y(Q, ju, (XH, AZ))
            Q = rot_y(Q, pitch, (p['piv'], AZ))
            Q[:, 2] += lift
            return Q[0]
        for (c, r0) in eyes:
            # the point on the eye's surface that faces out, a little forward
            out = np.array([c[0] + 0.6, c[1] * 1.0 + np.sign(c[1]) * r0 * 0.55, c[2] + r0 * 0.6])
            m.marks.append((to_world_eye(out), lambda b, x, y: b.px(x, y, INK, 0)))

    # root hairs trailing from under the skull, and a beard under the lower jaw
    for sg in (-1, 1):
        if p['sink'] < 4:
            m.hairs.append(((-12.0, sg * HR * 0.9, AZ - 5.0 + lift), (-17.0, sg * (HR + 4.0), 0.5), BONE, 3))
            m.hairs.append(((-6.0, sg * HR * 0.95, AZ - 6.0 + lift), (-9.0, sg * (HR + 5.0), 0.0), BONE, 4))
    if p['mound'] > 0:
        add_mound(m, p['mound'], at=(p['piv'] + 4.0, 0.0))
    return m


def add_mound(m, amount, at=(14.0, 0.0)):
    """Torn-up earth round where the head goes into the ground or comes out of it."""
    rnd = random.Random(31)
    lumps = []
    for i in range(11):
        a = i / 11.0 * math.tau + rnd.uniform(-0.2, 0.2)
        r0 = 15.0 + rnd.uniform(-1.5, 2.5)
        lumps.append(((at[0] + math.cos(a) * r0, at[1] + math.sin(a) * r0 * 1.05, -1.0), (rnd.uniform(4.5, 6.5), rnd.uniform(4.0, 5.5), (2.5 + rnd.uniform(0, 2.0)) * amount)))

    def sd(P):
        d = np.full(len(P), 1e9)
        for (c, r) in lumps:
            d = np.minimum(d, sd_ellipsoid(P, c, r))
        return d
    m.add(sd, lambda P, N, lit: (np.full(len(P), DIRT, np.int32), np.clip(band(lit, 1, 4), 1, 4)))


VIEWS = [i * 45.0 for i in range(8)]          # 0 right, 90 down, 180 left, 270 up


def head_frame(p, yaw):
    m = head_model(p)
    b, depth, project, shows = render(m, yaw, HW, HH, HOX, HOY, zmax=64.0)
    finish(m, b, project, shows)
    f = b.ramp != EMPTY
    if f[0, :].any() or f[-1, :].any() or f[:, 0].any() or f[:, -1].any():
        print('warning: head frame touches the edge', yaw, p)
    return b


def head_anim_pose(a, i):
    """The pose for frame i of animation a (the same in every view)."""
    P = head_pose
    if a == 'idle':
        return P(pitch=0.16 + [0, 0.03, 0.05, 0.02][i], ju=0.05 + [0, 0.03, 0.05, 0.02][i], jl=0.06 + [0, 0.04, 0.07, 0.03][i],
                 lift=2.0 + [0, 0.5, 1.0, 0.5][i])
    if a == 'windup':
        return P(pitch=[0.34, 0.5, 0.56][i], ju=[0.22, 0.42, 0.52][i], jl=[0.28, 0.52, 0.62][i], lift=[3.0, 5.0, 6.0][i], eyes=2)
    if a == 'lunge':
        return P(pitch=[0.02, -0.04][i], ju=[0.55, 0.6][i], jl=[0.62, 0.7][i], lift=1.0, eyes=2)
    if a == 'snap':
        return P(pitch=[-0.08, 0.06][i], ju=[0.0, 0.04][i], jl=[0.0, 0.04][i], lift=[0.5, 1.5][i])
    if a == 'stuck':
        return P(pitch=[-0.06, -0.02][i], ju=[0.13, 0.17][i], jl=[0.18, 0.22][i], lift=1.0, eyes=[2, 1][i])
    if a == 'hit':
        return P(pitch=0.3, ju=0.18, jl=0.1, lift=1.5, eyes=0)
    if a == 'roar':
        return P(pitch=[0.55, 0.62, 0.58][i], ju=[0.6, 0.72, 0.66][i], jl=[0.68, 0.78, 0.72][i], lift=[5.0, 6.0, 5.5][i], eyes=2)
    if a == 'dive':
        return P(pitch=[0.45, -0.55, -0.95, -1.2][i], sink=[0, 5, 14, 24][i], lift=[5.0, 2.0, 0.0, 0.0][i], mound=[0.0, 0.7, 1.0, 1.0][i],
                 ju=[0.4, 0.1, 0.05, 0.05][i], jl=[0.45, 0.1, 0.05, 0.05][i], piv=4.0)
    if a == 'erupt':
        return P(pitch=[1.15, 0.85, 0.55, 0.3][i], sink=[22, 10, 2, 0][i], lift=[0.0, 2.0, 6.0, 4.0][i], mound=[1.0, 1.0, 0.8, 0.5][i],
                 ju=[0.45, 0.7, 0.62, 0.3][i], jl=[0.5, 0.75, 0.66, 0.35][i], eyes=2, piv=4.0)
    if a == 'death':
        return P(pitch=[0.6, 0.22, -0.1, -0.12, -0.12][i], ju=[0.62, 0.4, 0.08, 0.06, 0.06][i], jl=[0.72, 0.45, 0.32, 0.3, 0.3][i],
                 lift=[6.0, 3.0, -1.0, -1.5, -1.5][i], eyes=[2, 1, 1, 0, 0][i], dead=(i == 4))
    raise ValueError(a)


HEAD_ANIMS = [('idle', 4, 5, True), ('windup', 3, 7, False), ('lunge', 2, 12, True), ('snap', 2, 8, False), ('stuck', 2, 9, True),
              ('hit', 1, 6, False), ('roar', 3, 8, True), ('dive', 4, 9, False), ('erupt', 4, 10, False), ('death', 5, 5, False)]


def boss_anims():
    out = []
    for (a, n, fps, loop) in HEAD_ANIMS:
        for v in range(8):
            out.append(('%s_%d' % (a, v), n, fps, loop))
    return out


def boss_frame(anim, i):
    a, v = anim.rsplit('_', 1)
    b = head_frame(head_anim_pose(a, i), VIEWS[int(v)])
    return ghost(b.image(PAL), -2, -1, 0.2)


# --------------------------------------------------------------- the dead

def remains_frames():
    """The head where it fell, gone grey, roots already over it: eight headings,
    so it lies the way it was going."""
    out = []
    pose = head_anim_pose('death', 4)
    pose['dead'] = True
    for k, yaw in enumerate(VIEWS):
        m = head_model(pose)
        b, depth, project, shows = render(m, yaw, 64, HH, 30, HOY, zmax=64.0)
        finish(m, b, project, shows)
        overgrow(b, 60 + k, n=5)
        out.append(b)
    return out


# --------------------------------------------------------------- the tunnel

def column_model(state):
    """A stone column where a stalactite met a stalagmite, wrapped in roots.
    0 whole, 1 bitten (cracked, with teeth left in it), 2 brought down."""
    m = Model()
    top = 58.0 if state < 2 else 13.0

    def rad(z):
        # waisted: wide at the floor, narrow in the middle, flaring again where it meets the roof
        return 10.5 - 3.4 * np.exp(-((z - 34.0) / 18.0) ** 2) + 2.0 * np.exp(-(z / 6.0) ** 2) + 1.6 * np.clip((z - 52.0) / 14.0, 0, 1)

    def sd_col(P):
        r = np.sqrt(P[:, 0] ** 2 + P[:, 1] ** 2)
        d = np.maximum(r - rad(P[:, 2]), P[:, 2] - top)
        if state == 2:
            # a broken top, jagged
            jag = 2.5 * np.sin(np.arctan2(P[:, 1], P[:, 0]) * 3.0 + 1.0) + 1.5 * np.sin(np.arctan2(P[:, 1], P[:, 0]) * 7.0)
            d = np.maximum(r - rad(P[:, 2]), P[:, 2] - (top + jag))
        return d

    def paint_col(P, N, lit):
        s = band(lit, 1, 5)
        z = P[:, 2]
        ang = np.arctan2(P[:, 1], P[:, 0])
        strata = (np.floor((z + 1.5 * np.sin(ang * 2.0)) / 4.0).astype(np.int64) % 4) == 0
        s = np.where(strata & (s > 1), s - 1, s)
        if state >= 1:
            # cracks running up from where the teeth went in
            cr = np.abs(np.sin(ang * 5.0 + z * 0.22)) < 0.10
            s = np.where(cr & (z > 12) & (z < 46), 0, s)
        r = np.full(len(P), STONE, np.int32)
        top_face = (N[:, 2] > 0.6) & (z > top - 4)
        # the top is where it broke from the roof: rough, with roots coming down into it
        rough = (hsh(np.floor(P[:, 0] / 3).astype(np.int64), np.floor(P[:, 1] / 3).astype(np.int64), 4) % 3) == 0
        s = np.where(top_face & (state < 2), np.where(rough, 2, 3), s)
        return r, np.clip(s, 0, 5)
    m.add(sd_col, paint_col)

    # roots wrapped round it, coming down from the roof and into the floor
    rnd = random.Random(5 + state)
    roots = []
    for k in range(3):
        a0 = k * 2.1 + 0.4
        pts = []
        for j in range(9):
            z = 62.0 - j * 8.0
            a = a0 + j * 0.42
            r = float(rad(np.array([z]))[0]) + 0.8
            pts.append((math.cos(a) * r, math.sin(a) * r, z))
        roots.append(pts)

    def sd_roots(P):
        d = np.full(len(P), 1e9)
        for pts in roots:
            for a, b_ in zip(pts[:-1], pts[1:]):
                if min(a[2], b_[2]) > top:
                    continue
                d = np.minimum(d, sd_capsule(P, a, b_, 1.7, 1.5))
        return d
    m.add(sd_roots, bark_paint(0.0, 2.0, BARK, salt=11))

    if state >= 1:
        # rootglass teeth broken off in the stone
        teeth = [((-3.0, 9.0, 26.0), (-3.5, 13.5, 28.0)), ((1.5, 9.4, 28.0), (2.0, 14.0, 30.5)), ((5.0, 8.4, 25.0), (6.5, 12.5, 26.5))]
        if state == 2:
            teeth = [((-2.0, 9.0, 8.0), (-2.5, 13.0, 10.0))]
        m.add(lambda P: np.min(np.stack([sd_capsule(P, a, b_, 1.5, 0.4) for a, b_ in teeth]), 0),
              lambda P, N, lit: (np.full(len(P), SAP, np.int32), np.clip(band(lit, 3, 5) + 1, 3, 5)))
    if state == 2:
        # what came down lies round the stump
        lumps = [((rnd.uniform(-20, 20), rnd.uniform(-14, 16), 0.0), (rnd.uniform(3.5, 6.5), rnd.uniform(3.0, 5.5), rnd.uniform(2.5, 5.0))) for _ in range(9)]
        m.add(lambda P: np.min(np.stack([sd_ellipsoid(P, c, r) for c, r in lumps]), 0), flat(STONE, 1, 5))
    return m


def column_frame(state):
    m = column_model(state)
    b, depth, project, shows = render(m, 0.0, 52, 86, 26, 74, zmax=72.0)
    finish(m, b, project, shows)
    return b


def floor_tile(v):
    """The tunnel floor: loam packed hard and polished smooth by something
    long going over it. 0..2 plain, 3 grit, 4 a long scrape, 5 a flake of rootglass."""
    b = Buf(16, 16)
    rnd = random.Random(1600 + v)
    for y in range(16):
        for x in range(16):
            b.px(x, y, DIRT, 2)
    for _ in range(4):
        cx, cy = rnd.randint(0, 15), rnd.randint(0, 15)
        for (dx, dy) in ((0, 0), (1, 0), (2, 0), (-1, 0), (1, 1), (0, 1), (3, 1))[:rnd.randint(3, 7)]:
            b.px((cx + dx) % 16, (cy + dy) % 16, DIRT, 1)
    for _ in range(5):
        b.px(rnd.randint(0, 15), rnd.randint(0, 15), DIRT, 3)
    if v == 3:
        for _ in range(4):
            x, y = rnd.randint(1, 14), rnd.randint(1, 14)
            b.px(x, y, STONE, 2)
            b.px(x, y - 1, STONE, 3)
    elif v == 4:
        y = rnd.randint(4, 11)
        for x in range(16):
            yy = y + (1 if 5 <= x <= 10 else 0)
            b.px(x, yy, DIRT, 1)
            b.px(x, yy - 1, DIRT, 3)
    elif v == 5:
        x, y = rnd.randint(3, 12), rnd.randint(3, 12)
        b.px(x, y, SAP, 2)
        b.px(x + 1, y, SAP, 1)
    return b


def roots_model(kind):
    """Roots as thick as a leg, breaking up through the floor and going back down."""
    m = Model()
    rnd = random.Random(70 + kind)
    arches = []
    n = 3 if kind == 0 else 2
    for k in range(n):
        x0 = -24 + k * 6 + rnd.uniform(-3, 3) if kind == 0 else -14 + k * 5
        span = rnd.uniform(30, 40) if kind == 0 else rnd.uniform(20, 26)
        y = -8 + k * 7 + rnd.uniform(-2, 2)
        hgt = rnd.uniform(9, 14) if kind == 0 else rnd.uniform(6, 9)
        r = rnd.uniform(3.0, 4.0) if kind == 0 else rnd.uniform(2.3, 3.0)
        pts = [(x0 + span * t / 6.0, y + math.sin(t) * 2.0, -1.0 + hgt * math.sin(math.pi * t / 6.0)) for t in range(7)]
        arches.append((pts, r))

    def sd(P):
        d = np.full(len(P), 1e9)
        for pts, r in arches:
            for a, b_ in zip(pts[:-1], pts[1:]):
                d = np.minimum(d, sd_capsule(P, a, b_, r, r * 0.9))
        return d
    def paint(P, N, lit):
        s = band(lit, 1, 4)
        ring = (np.floor((P[:, 0] + P[:, 1] * 0.3 + 50) / 3.0).astype(np.int64) % 3) == 0
        s = np.where(ring & (s > 1), s - 1, s)
        return np.full(len(P), BARK, np.int32), s
    m.add(sd, paint)
    for pts, r in arches:
        for t in (1, 3, 5):
            a = pts[t]
            m.hairs.append(((a[0], a[1] + r * 0.9, a[2] - 1.0), (a[0] - 1.5, a[1] + r + 3.0, 0.0), BONE, 3))
    return m


def roots_frame(kind):
    m = roots_model(kind)
    w, h = (72, 44) if kind == 0 else (48, 34)
    b, depth, project, shows = render(m, 0.0, w, h, w // 2, h - 13, zmax=28.0)
    finish(m, b, project, shows)
    return b


def shed_frame():
    """A plate it grew out of, lying where it fell: hollow, pale at the edges."""
    m = segment('plate', 1.0, dead=True)
    m.prims = m.prims[1:2] + m.prims[2:]      # no bead inside: it is empty
    m.hairs = []
    b, depth, project, shows = render(m, 30.0, SEG_W, SEG_H, SEG_OX, SEG_OY, zmax=40.0)
    finish(m, b, project, shows)
    # it has sunk into the floor a little: cut the bottom rows
    for y in range(SEG_OY + 2, SEG_H):
        for x in range(SEG_W):
            b.erase(x, y)
    b.outline()
    return b


def scrape_frame():
    """Where it goes round and round: grooves worn into the floor, too smooth to be dug."""
    b = Buf(72, 26)
    for k in range(3):
        for x in range(4, 68):
            t = (x - 36) / 32.0
            y = 6 + k * 6 + int(round(t * t * 6.0))
            if (x * 7 + k * 3) % 23 == 0:
                continue
            b.px(x, y, DIRT, 1)
            b.px(x, y - 1, DIRT, 3)
    return b


def glass_frame():
    b = Buf(16, 14)
    for (x, y, hgt) in ((5, 11, 5), (8, 12, 7), (11, 11, 4), (3, 12, 2)):
        for t in range(hgt):
            b.px(x, y - t, SAP, 5 if t > hgt - 3 else 3)
            b.px(x + 1, y - t + 1, SAP, 2)
    b.outline()
    return b


def rubble_frame(seed):
    m = Model()
    rnd = random.Random(seed)
    lumps = [((rnd.uniform(-10, 10), rnd.uniform(-5, 6), 0.0), (rnd.uniform(2.5, 5.0), rnd.uniform(2.0, 4.0), rnd.uniform(2.0, 4.0))) for _ in range(6)]
    m.add(lambda P: np.min(np.stack([sd_ellipsoid(P, c, r) for c, r in lumps]), 0), flat(STONE, 1, 4, -1))
    b, depth, project, shows = render(m, 0.0, 32, 22, 16, 14, zmax=16.0)
    finish(m, b, project, shows)
    return b


# --------------------------------------------------------------- what it does to the ground

def hole_frame(k):
    """The burrow it goes down or comes up out of. k: 0 fresh, 1 falling in, 2 nearly closed."""
    b = Buf(48, 30)
    cx, cy = 24, 15
    rx = [15, 12, 8][k]
    ry = rx * 0.55
    rnd = random.Random(90)
    # torn-up earth all round
    for i in range(16):
        a = i / 16.0 * math.tau + rnd.uniform(-0.15, 0.15)
        x = cx + math.cos(a) * (rx + 4.0)
        y = cy + math.sin(a) * (ry + 3.0)
        r = rnd.uniform(2.2, 3.6) * (1.0 if k < 2 else 0.8)
        b.ellipse(x, y, r, r * 0.8, DIRT, 3)
        b.px(x - 1, y - 1, DIRT, 4)
    b.ellipse(cx, cy, rx + 1, ry + 1, DIRT, 1)
    b.ellipse(cx, cy + 0.5, rx, ry, INK, 0 if k < 2 else 1)
    b.ellipse(cx, cy - ry * 0.35, rx - 1, ry * 0.45, DARK, 1)
    # roots hanging into it
    for x in (cx - rx + 4, cx - 2, cx + rx - 5):
        for t in range(3 + (x % 2)):
            b.px(x, cy - ry + 1 + t, BONE, 2)
    b.outline()
    return b


def mound_frame(k):
    """The ground heaving over it as it goes along underneath."""
    b = Buf(36, 22)
    rnd = random.Random(40 + k)
    for i in range(9):
        x = 18 + rnd.uniform(-10, 10)
        y = 12 + rnd.uniform(-4, 4)
        r = rnd.uniform(3.0, 5.0)
        b.ellipse(x, y, r, r * 0.75, DIRT, 3)
    for i in range(9):
        x = 18 + rnd.uniform(-10, 10)
        y = 10 + rnd.uniform(-4, 3)
        b.px(x, y, DIRT, 4)
    # cracks open on the crown and close again
    for i in range(3):
        a = k * 0.9 + i * 2.1
        for t in range(6):
            x = 18 + math.cos(a) * t * 1.6
            y = 11 + math.sin(a) * t * 0.9
            b.px(x, y, INK, 1)
    b.shade_dir()
    b.outline()
    return b


def rim_frame(k):
    """The lip of loose soil along the front of a piece of it that is under the floor."""
    b = Buf(34, 12)
    rnd = random.Random(20 + k)
    for i in range(8):
        x = 4 + i * 3.6 + rnd.uniform(-1, 1)
        y = 6 + abs(i - 3.5) * 0.5 + rnd.uniform(-0.5, 0.5)
        r = rnd.uniform(2.0, 3.2)
        b.ellipse(x, y, r, r * 0.7, DIRT, 3 if i % 2 else 2)
        b.px(x - 1, y - 1, DIRT, 4)
    b.outline()
    return b


# --------------------------------------------------------------- what it sheds, and burning sap

MW, MH = 40, 38
MOX, MOY = 20, 29


def mine_frame(k):
    """A link it has let go of, walking on its own root hairs. 0..3 crawling,
    4..5 about to burst (the saddle splits and the sap shows)."""
    armed = k >= 4
    m = segment('soft' if armed else 'plate', 0.82, glow=2 if armed else 1, swell=(0.6 if k == 4 else 1.0) if armed else 0.0)
    m.hairs = []
    b, depth, project, shows = render(m, 90.0, MW, MH, MOX, MOY, zmax=40.0)
    finish(m, b, project, shows)
    # legs: three pairs of root, scuttling
    ph = k % 4
    for side in (-1, 1):
        for j, y0 in enumerate((-12, -7, -2)):
            sw = [0, 1, 0, -1][(ph + j + (side > 0) * 2) % 4]
            x0 = MOX + side * 8
            yy = MOY + y0
            x1 = MOX + side * (14 + (j == 1) * 1)
            y1 = MOY + y0 + 7 + sw
            for t in range(9):
                tt = t / 8.0
                x = int(round(x0 + (x1 - x0) * tt))
                y = int(round(yy + (y1 - yy) * tt * tt - (1 - tt) * tt * 6))
                if not b.filled(x, y) or b.get(x, y)[1] == 0:
                    b.px(x, y, BARK if t < 6 else BONE, 2 if t < 6 else 3)
    return b


def sap_frame(k):
    """Sap leaking from it, alight: a teal smear with small flames licking along it."""
    b = Buf(24, 18)
    rnd = random.Random(300 + k)
    b.ellipse(12, 13, 8.5, 3.0, SAP, 2)
    b.ellipse(10, 12.6, 4.5, 1.4, SAP, 3)
    b.px(8, 12, SAP, 4)
    for (x, y) in ((4, 12), (19, 14), (15, 15)):
        b.px(x, y, SAP, 1)
    b.outline()
    for (x, hgt) in ((7, 5), (12, 8), (16, 5)):
        hgt = hgt + rnd.randint(-1, 2) + ((k + x) % 2)
        sway = rnd.choice((-1, 0, 1))
        for t in range(hgt):
            w = 1 if t < hgt * 0.45 else 0
            xx = x + int(round(sway * t / hgt * 1.5))
            for dx in range(-w, w + 1):
                sd = 5 if dx == 0 and t < hgt * 0.5 else 4 if dx == 0 else 3
                b.px(xx + dx, 12 - t, EMBER, sd)
    return b


def build(pack):
    pack.ground = 'hollow'
    pack.boss('rootwyrm', boss_frame, boss_anims(), HW, HH, (HOX, HOY))
    seg_set(pack, 'rootwyrm_seg_a', kind='plate', scale=1.0)
    seg_set(pack, 'rootwyrm_seg_b', kind='plate', scale=0.9)
    seg_set(pack, 'rootwyrm_seg_c', kind='plate', scale=0.8)
    seg_set(pack, 'rootwyrm_soft_a', kind='soft', glow=0)
    seg_set(pack, 'rootwyrm_soft_b', kind='soft', glow=1)
    seg_set(pack, 'rootwyrm_soft_c', kind='soft', glow=2, swell=1.0)
    seg_set(pack, 'rootwyrm_bulb', kind='bulb')
    seg_set(pack, 'rootwyrm_dead_a', pal=DEAD_PAL, kind='plate', scale=1.0, dead=True, roots=1)
    seg_set(pack, 'rootwyrm_dead_b', pal=DEAD_PAL, kind='plate', scale=0.9, dead=True, roots=2)
    seg_set(pack, 'rootwyrm_dead_c', pal=DEAD_PAL, kind='plate', scale=0.8, dead=True, roots=3)
    seg_set(pack, 'rootwyrm_dead_soft', pal=DEAD_PAL, kind='soft', dead=True, roots=4)
    seg_set(pack, 'rootwyrm_dead_bulb', pal=DEAD_PAL, kind='bulb', dead=True, roots=5)
    pack.prop('rootwyrm_remains', remains_frames(), (30, HOY), pal=DEAD_PAL)
    pack.prop('rootwyrm_column', [column_frame(k) for k in range(3)], (26, 74), pal=PAL)
    pack.prop('rootwyrm_roots_a', roots_frame(0), (36, 31), pal=PAL)
    pack.prop('rootwyrm_roots_b', roots_frame(1), (24, 21), pal=PAL)
    pack.prop('rootwyrm_shed', shed_frame(), (SEG_OX, SEG_OY), pal=DEAD_PAL)
    pack.prop('rootwyrm_scrape', scrape_frame(), (36, 13), pal=PAL)
    pack.prop('rootwyrm_glass', glass_frame(), (8, 12), pal=PAL)
    pack.prop('rootwyrm_rubble', [rubble_frame(5), rubble_frame(6)], (16, 14), pal=PAL)
    pack.prop('rootwyrm_hole', [hole_frame(k) for k in range(3)], (24, 15), pal=PAL)
    pack.prop('rootwyrm_mound', [mound_frame(k) for k in range(3)], (18, 14), pal=PAL)
    pack.prop('rootwyrm_rim', [rim_frame(k) for k in range(2)], (17, 6), pal=PAL)
    pack.prop('rootwyrm_mine', [mine_frame(k) for k in range(6)], (MOX, MOY), pal=PAL)
    pack.prop('rootwyrm_sap', [sap_frame(k) for k in range(4)], (12, 13), pal=PAL)
    for v in range(6):
        pack.tile('rootwyrm_floor_%d' % v, floor_tile(v), pal=PAL)
