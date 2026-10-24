"""The Unsown, What Was Never Planted (floor 19, the Unsown Field).

A standing heap of pale seed husks with blank faces pressing out of it, too
many, none of them finished. It comes apart under damage and tries to come
back together, so it is drawn three times, each its own drawing of the same
creature:

    unsown        the great heap (about 88 x 88): a tall mound with two arms
                  of bound stalks and five unfinished faces
    unsown_half   a middle piece (about 52 x 52): low, wide, pushed forward
                  like something that charges, one big face and two buds
    unsown_small  a small piece (about 28 x 28): one seed-pod with one face,
                  on four thin stalk legs

Chaff white, dry ochre, a dull husk khaki, hollow dark eyes. No teal at
all: that is what is wrong with it.

The body is built from a few lobes (ellipsoids) whose surface is shaded from
its normal, then thatched with husks (lower rows first, so every row tucks
under the one above), then the faces are pushed out through it. Every
animation frame is a handful of pose numbers.

Props: the seed it throws and rains, a sown seed in the soil, the husk
spikes that come up out of it, the threads of a merge, chaff on the ground,
the arena's furniture (a seed drill left in the field, empty sacks, a bare
scarecrow cross, a heap of husks) and the remains."""
import math
import numpy as np
from PIL import Image, ImageDraw
from core import *
from enemies import ghost

CHAFF = BONE        # chaff white: faces and the palest husks
OCHRE = STRAW       # dry ochre husks
HUSK = KHAKI        # the dull middle husk
SOIL = DIRT
HOLLOW = DARK

PAL = build_palette({
    BONE: '#e6dec8',
    STRAW: '#c99b4f',
    KHAKI: '#a8956f',
    DIRT: '#6b5236',
    DARK: '#3b2f35',
    LINEN: '#f1ead8',
    WOOD: '#7d6146',
    RUST: '#8a4d2e',
    STEEL: '#7f8288',
    BURLAP: '#a68a60',
})

LIGHT3 = np.array([-0.55, -0.62, 0.56])
LIGHT3 = LIGHT3 / np.linalg.norm(LIGHT3)


def h(n, salt=0):
    """A small stable hash: texture that does not shimmer between frames."""
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def hf(n, salt=0):
    return h(n, salt) / 65535.0


def put(b, mask, ramp, shade):
    b.ramp[mask] = ramp
    if isinstance(shade, np.ndarray):
        b.shade[mask] = np.clip(shade[mask], 0, 5).astype(np.uint8)
    else:
        b.shade[mask] = max(0, min(5, int(shade)))


def band(lit, lo=1, hi=5):
    s = np.full(lit.shape, 3, np.int32)
    s[lit > 0.45] = 4
    s[lit > 0.82] = 5
    s[lit < 0.05] = 2
    s[lit < -0.45] = 1
    return np.clip(s, lo, hi)


def capsule(b, pts, r0, r1, ramp, lo=1, hi=5, dark=0):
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
            samples.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t, r0 + (r1 - r0) * k, k))
        acc += L
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    best = np.full((b.h, b.w), 9.0)
    nx = np.zeros((b.h, b.w))
    ny = np.zeros((b.h, b.w))
    kk = np.zeros((b.h, b.w))
    for (cx, cy, r, k) in samples:
        dx, dy = (xs - cx) / r, (ys - cy) / r
        d = dx * dx + dy * dy
        m = d < best
        best[m] = d[m]
        nx[m] = dx[m]
        ny[m] = dy[m]
        kk[m] = k
    inside = best <= 1.0
    nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))
    lit = nx * LIGHT3[0] + ny * LIGHT3[1] + nz * LIGHT3[2]
    put(b, inside, ramp, band(lit, lo, hi) - dark)
    return inside, kk, nx, ny


def poly(b, pts, ramp, shade):
    im = Image.new('L', (b.w, b.h), 0)
    ImageDraw.Draw(im).polygon([(float(x), float(y)) for x, y in pts], fill=255)
    m = np.array(im) > 0
    put(b, m, ramp, shade)
    return m


# =============================================================== the body

def lobes_field(W, H, lobes, crack=0.0, cx=0.0, jag_seed=0):
    """Height field of a union of ellipsoids. lobes: (x, y, rx, ry, rz) in
    frame pixels. With `crack`, everything left of a jagged line through cx
    moves left by crack px and everything right of it moves right."""
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float64)
    z = np.full((H, W), -1.0)

    def field(xx):
        zz = np.full((H, W), -1.0)
        for (lx, ly, rx, ry, rz) in lobes:
            d = ((xx - lx) / rx) ** 2 + ((ys - ly) / ry) ** 2
            v = np.where(d <= 1.0, np.sqrt(np.clip(1 - d, 0, 1)) * rz, -1.0)
            zz = np.maximum(zz, v)
        return zz

    if crack <= 0:
        return field(xs)
    jag = np.array([((h(y // 3, jag_seed) % 5) - 2) * 0.8 for y in range(H)])[:, None]
    line = cx + jag
    left = field(xs + crack)
    right = field(xs - crack)
    zl = np.where(xs + crack < line, left, -1.0)
    zr = np.where(xs - crack >= line, right, -1.0)
    return np.maximum(zl, zr)


def shade_field(z):
    """Lighting from a height field: normals from its slope."""
    inside = z >= 0
    zz = np.where(inside, z, 0.0)
    gy, gx = np.gradient(zz)
    n = np.stack([-gx, -gy, np.ones_like(zz)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    lit = n[..., 0] * LIGHT3[0] + n[..., 1] * LIGHT3[1] + n[..., 2] * LIGHT3[2]
    lit = (lit - 0.45) * 2.3
    return inside, lit, n


def husk_scale(b, mask, lit, sx, sy, L, Wd, ang, ramp, seed, under=None, bias=0):
    """One husk lying on the body, tip down: a pointed lens. Its shading
    follows the body's light; its lower edge casts a crease onto what is
    under it; a lit upper-left rim on the sunny side."""
    ca, sa = math.cos(ang), math.sin(ang)
    x0, x1 = int(sx - L - 2), int(sx + L + 3)
    y0, y1 = int(sy - L - 2), int(sy + L + 3)
    pts = []
    for y in range(max(0, y0), min(b.h, y1)):
        for x in range(max(0, x0), min(b.w, x1)):
            if not mask[y, x]:
                continue
            dx, dy = x - sx, y - sy
            u = dx * ca + dy * sa           # along the husk (tip at +L/2)
            v = -dx * sa + dy * ca          # across
            t = u / (L * 0.5)
            if abs(t) > 1.0:
                continue
            half = Wd * 0.5 * (1 - t * t) ** 0.6 * (1.0 - 0.15 * t)
            if abs(v) <= half:
                pts.append((x, y, t, v / max(0.5, half)))
    if not pts:
        return
    S = set((x, y) for (x, y, _, _) in pts)
    for (x, y, t, vv) in pts:
        s = int(band(np.array([[lit[y, x]]]))[0, 0]) + bias
        if vv < -0.45 and t < 0.4 and lit[y, x] > -0.3:
            s += 1                              # the lit rim
        if vv > 0.55:
            s -= 1
        if abs(vv) < 0.2 and -0.5 < t < 0.6 and (h(x * 7 + y, seed) % 3 == 0):
            s -= 1                              # the seam down the middle
        b.px(x, y, ramp, max(1, min(5, s)))
    # the crease under the tip, onto whatever lies below
    for (x, y, t, vv) in pts:
        if t > 0.2:
            for (ox, oy) in ((0, 1), (1, 1)):
                q = (x + ox, y + oy)
                if q not in S and 0 <= q[0] < b.w and 0 <= q[1] < b.h and mask[q[1], q[0]]:
                    g = b.get(q[0], q[1])
                    if g is not None:
                        b.px(q[0], q[1], g[0], max(1, g[1] - 2))


SOCKETS = {
    # width class -> socket pattern (k deep hollow, d the hollow's rim)
    'big': [".kk", "kkk", "kkk", "dk."],
    'mid': ["kk", "kk", "d."],
    'small': ["k", "k"],
}


def face(b, fx, fy, fw, fh, kind='full', look=(0, 0), lit_bias=0, eyes='open', mouth=0, rim=True, seed=0, turn=0.0):
    """A blank face pressing out of the husks: a pale, long dome with deep
    hollow sockets set low, as if the face was pushed out from behind
    before anyone finished it. kind: full, oneeye, mouthonly, smear (the
    lower half not through yet), bare (no features at all), two (an extra
    mouth). `turn` (-1..1) turns it to one side."""
    f = Buf(b.w, b.h)
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    dx, dy = (xs - fx) / (fw / 2.0), (ys - fy) / (fh / 2.0)
    dx = dx * (1 + 0.22 * np.clip(dy, 0, 1)) - turn * 0.15 * dy     # narrower at the chin
    d = dx * dx + dy * dy
    m = d <= 1.0
    nz = np.sqrt(np.clip(1 - d, 0, 1))
    lit = dx * LIGHT3[0] + dy * LIGHT3[1] + nz * LIGHT3[2]
    lit = (lit - 0.40) * 2.4
    s = band(lit, 2, 5) + lit_bias
    put(f, m, CHAFF, np.clip(s, 1, 5))
    cls = 'big' if fw >= 12 else 'mid' if fw >= 8 else 'small'
    pat = SOCKETS[cls]
    pw, ph = len(pat[0]), len(pat)
    gap = max(1.5, fw * 0.24)
    ey = fy - fh * 0.04 + look[1]
    centres = []
    if kind in ('full', 'smear', 'two'):
        centres = [(fx - gap + look[0] + turn * 1.5, False), (fx + gap + look[0] + turn * 1.5, True)]
    elif kind == 'oneeye':
        centres = [(fx - gap * 0.8 + look[0] + turn * 1.5, False)]
        # where the other eye should be, only a dent
        f.px(int(round(fx + gap + look[0])), int(round(ey)), CHAFF, 2)
    for (sx, right) in centres:
        x0 = int(round(sx - pw / 2.0))
        y0 = int(round(ey - ph / 2.0))
        if eyes == 'shut':
            f.hline(x0, x0 + pw - 1, y0 + ph // 2, CHAFF, 1)
            continue
        rows = pat if not right else [r[::-1] for r in pat]
        if eyes == 'wide':
            rows = [rows[0]] + rows
            y0 -= 1
        # the brow throws a shadow, the lower lid catches light
        f.hline(x0, x0 + pw - 1, y0 - 1, CHAFF, 2)
        f.hline(x0, x0 + pw - 1, y0 + len(rows), CHAFF, 5 if not right else 4)
        for j, row in enumerate(rows):
            for i, ch in enumerate(row):
                if ch == 'k':
                    f.px(x0 + i, y0 + j, INK, 0)
                elif ch == 'd':
                    f.px(x0 + i, y0 + j, HOLLOW, 1)
    if kind in ('full', 'oneeye', 'smear', 'two') and fh >= 9:
        nx_ = int(round(fx + look[0] * 0.5 + turn * 2))
        ny_ = int(round(ey + ph * 0.5 + 1))
        f.px(nx_, ny_, CHAFF, 5)
        f.px(nx_ + 1, ny_ + 1, CHAFF, 2)
    if kind in ('mouthonly', 'two') or mouth > 0 or (kind == 'full' and fh >= 14):
        my = int(round(fy + fh * 0.30))
        mw = max(1, int(fw * 0.12)) + (1 if mouth else 0)
        mx = fx + look[0] * 0.5 + turn * 1.5
        if mouth >= 2:
            f.ellipse(mx, my, mw * 0.7 + 0.4, mouth * 0.55 + 0.3, INK, 0)
        else:
            f.hline(int(round(mx - mw)), int(round(mx + mw - 1)), my, HOLLOW, 1)
            f.hline(int(round(mx - mw)), int(round(mx + mw - 1)), my + 1, CHAFF, 4)
        if kind == 'two':
            f.hline(int(round(mx - mw)), int(round(mx + mw)), my + 3, HOLLOW, 1)
    if kind == 'smear':
        # the lower half has not come through yet: husks still lie over it
        for x in range(int(fx - fw / 2) - 1, int(fx + fw / 2) + 2):
            u = ((x - fx) / 3.0) % 1.0
            edge = fy + fh * 0.12 + 2.5 * (1 - abs(2 * u - 1))
            for y in range(int(fy - 2), int(fy + fh / 2) + 2):
                if y >= edge and f.filled(x, y):
                    f.px(x, y, OCHRE if int((x - fx) // 3) % 2 else HUSK, 3 if y < edge + 1 else 2)
    f.outline(shade=1)
    b.blit(f)
    if rim:
        # where it pushes through, the husks round it are pressed back and
        # throw a crease below and to the right
        for y in range(int(fy - fh / 2) - 2, int(fy + fh / 2) + 3):
            for x in range(int(fx - fw / 2) - 2, int(fx + fw / 2) + 3):
                if not (0 <= x < b.w and 0 <= y < b.h) or f.filled(x, y) or not b.filled(x, y):
                    continue
                ddx, ddy = (x - fx) / (fw / 2.0 + 1.5), (y - fy) / (fh / 2.0 + 1.5)
                dd = ddx * ddx + ddy * ddy
                if dd <= 1.0 and (ddx * 0.6 + ddy) > 0.1:
                    g = b.get(x, y)
                    b.px(x, y, g[0], max(1, g[1] - 2))
                elif dd <= 1.0 and (ddx * 0.6 + ddy) < -0.5:
                    g = b.get(x, y)
                    b.px(x, y, g[0], min(5, g[1] + 1))


def stalk_arm(b, pts, r0, r1, dark=0, hand=1.0, spread=0.0, seed=0, ramp=OCHRE, nstalk=4):
    """An arm of bound stalks: several stalks side by side along a tube, a
    binding near the end, and a hand of long husk claws."""
    a = Buf(b.w, b.h)
    # sample the polyline
    samples = []
    total = sum(math.hypot(q[0] - p[0], q[1] - p[1]) for p, q in zip(pts[:-1], pts[1:])) or 1.0
    acc = 0.0
    for p, q in zip(pts[:-1], pts[1:]):
        L = math.hypot(q[0] - p[0], q[1] - p[1]) or 1.0
        n = max(1, int(L * 2))
        tx, ty = (q[0] - p[0]) / L, (q[1] - p[1]) / L
        for i in range(n + 1):
            t = i / n
            k = (acc + L * t) / total
            samples.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t, r0 + (r1 - r0) * k, k, -ty, tx))
        acc += L
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    best = np.full((b.h, b.w), 9.0)
    vv = np.zeros((b.h, b.w))
    kk = np.zeros((b.h, b.w))
    nxa = np.zeros((b.h, b.w))
    nya = np.zeros((b.h, b.w))
    for (cx, cy, r, k, px_, py_) in samples:
        dx, dy = (xs - cx) / r, (ys - cy) / r
        d = dx * dx + dy * dy
        m = d < best
        best[m] = d[m]
        vv[m] = (dx * px_ + dy * py_)[m]
        kk[m] = k
        nxa[m] = dx[m]
        nya[m] = dy[m]
    inside = best <= 1.0
    nz = np.sqrt(np.clip(1 - nxa ** 2 - nya ** 2, 0, 1))
    lit = nxa * LIGHT3[0] + nya * LIGHT3[1] + nz * LIGHT3[2]
    s = band((lit - 0.35) * 2.2, 1, 5) - dark
    # the stalks: a seam between each, a lit edge on each
    idx = np.floor((vv + 1) * nstalk / 2.0 + kk * 0.0)
    frac = (vv + 1) * nstalk / 2.0 - idx
    s = s - (frac < 0.22) * 1 + ((frac > 0.3) & (frac < 0.55) & (lit > 0)) * 1
    mat = np.where((idx.astype(int) + seed) % 3 == 1, CHAFF, ramp)
    for rp in (CHAFF, ramp):
        put(a, inside & (mat == rp), rp, np.clip(s, 1, 5))
    bind = inside & (np.abs(kk - 0.8) < 0.045)
    put(a, bind, SOIL, np.clip(band(lit, 1, 4) - 1 - dark, 1, 4))
    # loose stalk ends sticking out at the shoulder
    a.outline()
    b.blit(a)
    # the hand: long husk claws fanning out past the end
    ex, ey = pts[-1]
    px_, py_ = pts[-2]
    ang = math.atan2(ey - py_, ex - px_)
    hd = Buf(b.w, b.h)
    nf = 4
    for k in range(nf):
        fa = ang + (k - (nf - 1) / 2.0) * (0.42 + spread)
        L = (6 + (1 if k in (1, 2) else 0)) * hand
        for t in np.linspace(0, 1, int(L * 2) + 2):
            x = ex + math.cos(fa) * L * t
            y = ey + math.sin(fa) * L * t
            w = 1.2 * (1 - t) ** 0.7 * hand
            for o in (-w * 0.5, w * 0.5):
                xx = x - math.sin(fa) * o
                yy = y + math.cos(fa) * o
                hd.px(xx, yy, CHAFF, (5 if o < 0 else 3) - dark)
    hd.ellipse(ex, ey, 2.3 * hand, 2.1 * hand, ramp, 3 - dark)
    hd.px(ex - 1, ey - 1, ramp, 4 - dark)
    hd.outline()
    b.blit(hd)


def chaff_bits(b, cx, cy, n, spread, seed, ramp_cycle=(CHAFF, OCHRE, HUSK), up=1.0, size=1):
    """Loose husks in the air: tiny two- or three-pixel slivers."""
    c = Buf(b.w, b.h)
    for k in range(n):
        a = hf(k, seed) * math.tau
        r = spread * (0.35 + 0.65 * hf(k, seed + 1))
        x = cx + math.cos(a) * r
        y = cy + math.sin(a) * r * 0.8 * up
        rp = ramp_cycle[k % len(ramp_cycle)]
        d = h(k, seed + 2) % 3
        c.px(x, y, rp, 4)
        if size >= 1:
            c.px(x + (1 if d == 0 else 0), y + (1 if d else 0), rp, 2)
        if size >= 2 and d == 2:
            c.px(x + 1, y + 2, rp, 2)
    c.outline(shade=1)
    b.blit(c)


def spill(b, x0, x1, y, seed, n=None, ramp_cycle=(OCHRE, CHAFF, HUSK)):
    """Husks spilled on the ground round the base."""
    s = Buf(b.w, b.h)
    n = n or int((x1 - x0) / 3)
    for k in range(n):
        x = x0 + (x1 - x0) * hf(k, seed)
        yy = y + (h(k, seed + 1) % 3) - 1
        rp = ramp_cycle[k % len(ramp_cycle)]
        horiz = h(k, seed + 2) % 2
        s.px(x, yy, rp, 4)
        s.px(x + horiz, yy + (1 - horiz), rp, 2)
        if h(k, seed + 3) % 3 == 0:
            s.px(x - 1, yy, rp, 3)
    s.outline(shade=1)
    b.blit(s)


def build_body(W, H, lobes, crack=0.0, cx=0.0, seed=1, tip_w=7, row_h=5, amp=3.0, mats=None, gy=None, dark=0, curve=0.35,
               notch=True):
    """The thatched mass: rows of husk tips, each row tucked under the one
    above, the rows bending with the surface. Returns Buf, mask, light."""
    z = lobes_field(W, H, lobes, crack, cx, seed)
    inside, lit, n = shade_field(z)
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float64)
    if gy is not None:
        lit = lit - np.clip((ys - (gy - 8)) / 8.0, 0, 1) * 0.45
    lit = lit - dark * 0.6
    b = Buf(W, H)
    if not inside.any():
        return b, inside, lit
    zz = np.where(inside, z, 0.0)
    # rows bend down over the front of each lobe
    yv = ys - zz * curve
    if crack > 0:
        side = np.where(xs < cx, crack, -crack)
        xv = xs + side
    else:
        xv = xs
    y0 = yv[inside].min() - row_h
    owner = np.full((H, W), -1, np.int32)
    depth = np.zeros((H, W))
    tipu = np.zeros((H, W))
    tipid = np.zeros((H, W), np.int64)
    nrows = int((yv[inside].max() - y0) / row_h) + 3
    for r in range(nrows):
        off = (r % 2) * tip_w * 0.5 + (h(r, seed) % 3)
        u = ((xv - off) / tip_w) % 1.0
        k = np.floor((xv - off) / tip_w).astype(np.int64)
        kid = k * 131 + r * 17
        hk = ((kid * 2654435761 + seed * 41) >> 9) & 0xff
        a_k = amp * (0.65 + 0.55 * (hk / 255.0))
        sk = ((hk * 7) & 0xff) / 255.0 - 0.5            # tips lean a little left or right
        uu = np.clip(u + sk * 0.25 * (1 - np.abs(2 * u - 1)), 0, 1)
        prof = a_k * (1 - np.abs(2 * uu - 1)) ** 0.8
        bottom = y0 + r * row_h + prof + ((hk >> 3) & 1)
        m = inside & (owner < 0) & (yv <= bottom)
        owner[m] = r
        depth[m] = (bottom - yv)[m]
        tipu[m] = u[m]
        tipid[m] = kid[m]
    s = band(lit, 1, 5)
    # a tip catches the light at its end and sinks into shade where it tucks under
    s = s + np.where(depth < 1.6, 1, 0) * (lit > -0.2) - np.where(depth > row_h + amp - 1.5, 1, 0)
    if notch:
        seam = (np.minimum(tipu, 1 - tipu) < 0.09) & (depth < amp + 1.5)
        s = s - seam.astype(np.int32)
    # the shadow each row throws on the row below it
    shadow = np.zeros((H, W), bool)
    for dy in (1, 2):
        up = np.full((H, W), -1, np.int32)
        up[dy:, :] = owner[:-dy, :]
        shadow |= inside & (up >= 0) & (up < owner)
    s = np.clip(s, 2, 5)
    s = s - shadow.astype(np.int32) * 1
    mats = mats or (CHAFF, CHAFF, CHAFF, OCHRE, CHAFF, HUSK, CHAFF, OCHRE)
    mat = np.zeros((H, W), np.int32)
    ids = tipid[inside]
    hh = ((ids * 2654435761 + seed * 97) >> 7) & 0xffff
    hh = (hh ^ (hh >> 5)) * 31 & 0xffff
    mat[inside] = np.array(mats)[hh % len(mats)]
    for rp in set(mats):
        mm = inside & (mat == rp)
        put(b, mm, rp, np.clip(s, 1, 5))
    if crack > 0:
        # the torn edges show the hollow inside
        jag = np.array([((h(y // 3, seed) % 5) - 2) * 0.8 for y in range(H)])[:, None]
        line = cx + jag
        edge = inside & (((xs + crack < line) & (xs + crack >= line - 3)) | ((xs - crack >= line) & (xs - crack < line + 2)))
        deep = inside & (((xs + crack < line) & (xs + crack >= line - 1.5)) | ((xs - crack >= line) & (xs - crack < line + 1)))
        put(b, edge, HUSK, 2)
        put(b, deep, HOLLOW, 1)
    return b, inside, lit


# =============================================================== the great heap

GW, GH = 128, 120
GCX, GGY = 62, 113          # the ground point in the frame


def great_pose():
    return dict(hgt=1.0, lean=0.0, bulge=0.0, dx=0, dy=0, crack=0.0,
                arms=((0.0, 0.0), (0.0, 0.0)), arm_lift=(0.0, 0.0), arm_fwd=(0.0, 0.0),
                look=(0, 0), eyes='open', mouth=0, top_lift=0.0, faces_out=0, faces=1.0,
                chaff=0, chaff_seed=0, dust=0, slump=0.0, flat=0.0, spill_n=None)


GREAT_LOBES = [(0, -13, 44, 15, 15), (-3, -32, 37, 22, 22), (2, -52, 30, 21, 21), (5, -70, 21, 16, 16), (7, -82, 11, 9, 9),
               (-26, -24, 14, 13, 12), (27, -27, 15, 15, 13)]

GREAT_FACES = [
    # x, y (from the ground point, at full height), w, h, kind
    (4, -57, 13, 17, 'full'),
    (-17, -39, 11, 14, 'oneeye'),
    (17, -31, 10, 13, 'smear'),
    (-6, -78, 9, 12, 'full'),
    (-23, -62, 8, 11, 'mouthonly'),
    (2, -22, 10, 11, 'two'),
]


def great(**kw):
    p = great_pose()
    p.update(kw)
    W, H = GW, GH
    cx, gy = GCX + p['dx'], GGY
    hgt = p['hgt']
    b = Buf(W, H)

    def L(x, y):
        """A point on the body at full height -> frame pixels for this pose."""
        yy = y * hgt
        return (cx + x * (1 + p['bulge'] * 0.4) - yy * p['lean'], gy + yy + p['dy'])

    lobes = []
    for (x, y, rx, ry, rz) in GREAT_LOBES:
        X, Y = L(x, y)
        sq = 1.0 + (1.0 - hgt) * 0.5 if hgt < 1 else 1.0
        lobes.append((X, Y, rx * (1 + p['bulge']) * sq, max(3.0, ry * hgt), rz))
    if p['flat'] > 0:
        # collapsing: the heap spreads out over the ground
        f = p['flat']
        lobes = [(x + (x - cx) * f * 0.5, gy - 4 - (gy - y) * (1 - f * 0.85), rx * (1 + f * 0.45), max(3.0, ry * (1 - f * 0.7)), rz) for (x, y, rx, ry, rz) in lobes]

    # ---- the far arm (behind, darker)
    def arm(side, far):
        lift, fwd = p['arm_lift'][side], p['arm_fwd'][side]
        sx = -1 if side == 0 else 1
        sh = L(sx * 29, -44)
        if lift > 0.5:
            # raised overhead
            el = (sh[0] + sx * 8 + fwd * 6, sh[1] - 16 * lift)
            hand = (sh[0] + sx * 4 + fwd * 10, sh[1] - 36 * lift)
        elif fwd > 0.5:
            # slammed down in front
            base_x = cx + (50 if side == 1 else 44)
            hand = (sh[0] + (base_x - sh[0]) * fwd, gy - 5 + p['dy'] - (4 if side == 0 else 0))
            el = ((sh[0] + hand[0]) / 2 + 2, (sh[1] + hand[1]) / 2 - 3)
        else:
            sw = p['arms'][side]
            el = (sh[0] + sx * 12 + sw[0], sh[1] + 16 + sw[1])
            hand = (sh[0] + sx * 16 + sw[0] * 1.6, sh[1] + 34 + sw[1] * 1.4)
            hand = (hand[0], min(hand[1], gy - 6))
        stalk_arm(b, [sh, el, hand], 6.0, 4.0, dark=1 if far else 0, hand=1.2, seed=side)

    if p['flat'] < 0.5 and hgt > 0.55:
        arm(0, True)

    body, inside, lit = build_body(W, H, lobes, crack=p['crack'], cx=cx, seed=11, tip_w=6, row_h=5, amp=5.0, gy=gy + p['dy'])
    body.outline()
    b.blit(body)

    if 1.5 < p['crack'] < 14:
        # threads of fibre still strung across the tear
        th = Buf(W, H)
        for k in range(3 if p['crack'] < 9 else 2):
            ya = gy - 18 - k * 21 * hgt - (h(k, 5) % 6)
            yb = ya + (h(k, 6) % 9) - 4
            x0, x1 = cx - p['crack'] - 1, cx + p['crack'] + 1
            sag = 1.5 + p['crack'] * 0.25
            for x in range(int(x0), int(x1) + 1):
                t = (x - x0) / max(1.0, x1 - x0)
                th.px(x, ya + (yb - ya) * t + sag * 4 * t * (1 - t), CHAFF, 4 if k % 2 else 3)
        b.blit(th)

    # ---- faces pressing out
    if p['faces'] > 0 and p['flat'] < 0.8:
        n = int(round(len(GREAT_FACES) * p['faces']))
        for k, (fx, fy, fw, fh, kind) in enumerate(GREAT_FACES[:n]):
            X, Y = L(fx, fy)
            if p['crack'] > 0:
                X += -p['crack'] if fx < 0 else p['crack']
            if p['flat'] > 0:
                Y = gy - 4 - (gy - Y) * (1 - p['flat'] * 0.85)
                X = X + (X - cx) * p['flat'] * 0.5
            out = p['faces_out'] if k % 2 == 0 else -p['faces_out']
            if not inside[min(H - 1, max(0, int(Y))), min(W - 1, max(0, int(X)))]:
                continue
            face(b, X + out * 0.5, Y, fw + max(0, out), fh + max(0, out), kind, look=p['look'], eyes=p['eyes'],
                 mouth=p['mouth'] if k == 0 else 0, seed=k)

    # ---- the near arm
    if p['flat'] < 0.5 and hgt > 0.55:
        arm(1, False)

    if p['top_lift'] > 0:
        # husks lifting off the top of the heap: the seed rain is coming
        tx, ty = L(5, -84)
        chaff_bits(b, tx, ty - 6 * p['top_lift'], int(10 + 10 * p['top_lift']), 10 + 12 * p['top_lift'], 33 + int(p['top_lift'] * 5), up=1.0, size=2)
    if p['chaff']:
        chaff_bits(b, cx + 4, gy - 50 * hgt, p['chaff'], 46, p['chaff_seed'], size=1)
    spill(b, cx - 46, cx + 46, gy, 5, n=p['spill_n'])
    if p['dust']:
        chaff_bits(b, cx + 38, gy - 6, p['dust'], 10 + p['dust'] * 1.2, 70 + p['dust'], ramp_cycle=(SOIL, HUSK, SOIL), up=0.5, size=2)
    return b


def mound(t, seed=3, w=46):
    """The bare ground before it stands up: a ploughed ridge with husks in it."""
    b = Buf(GW, GH)
    cx, gy = GCX, GGY
    lobes = [(cx - 16, gy - 4, w * 0.45, 5 + 3 * t, 5), (cx + 10, gy - 5, w * 0.5, 6 + 4 * t, 6), (cx - 2, gy - 7 - 6 * t, 18 + 6 * t, 6 + 6 * t, 7)]
    body, inside, lit = build_body(GW, GH, lobes, seed=seed, tip_w=6, row_h=4, amp=2.5, mats=(SOIL, HUSK, CHAFF, OCHRE, SOIL, HUSK), gy=gy)
    body.outline()
    b.blit(body)
    spill(b, cx - 44, cx + 44, gy, 9, ramp_cycle=(SOIL, HUSK, OCHRE))
    return b


def great_frame_buf(anim, i):
    if anim == 'sleep':
        return mound(0.0 + 0.1 * i)
    if anim == 'rise':
        # the bare ground stands up, and it has too many faces
        if i == 0:
            return mound(0.6)
        if i == 1:
            return mound(1.3)
        f = [0, 0, 0.75, 0.5, 0.25, 0.0, 0.0][i]
        return great(hgt=[0, 0, 0.8, 0.9, 0.97, 1.04, 1.0][i], flat=f, faces=[0, 0, 0.0, 0.34, 0.67, 1.0, 1.0][i],
                     chaff=[0, 0, 16, 12, 8, 4, 0][i], chaff_seed=i, dust=[0, 0, 6, 4, 2, 0, 0][i],
                     arms=((0, 4), (0, 4)), look=(0, -1) if i >= 5 else (0, 0), eyes='wide' if i == 5 else 'open')
    if anim == 'idle':
        k = [0, 1, 2, 1][i]
        return great(hgt=1.0 - 0.012 * k, bulge=0.012 * k, faces_out=[0, 1, 0, -1][i] if False else 0,
                     arms=((0, k), (0, k)), look=(0, 0) if i < 2 else (1, 0))
    if anim == 'walk':
        # it heaves itself along: lean into it, drag the base
        ph = i / 6.0 * math.tau
        return great(hgt=1.0 - 0.03 * abs(math.sin(ph)), lean=0.08 * math.sin(ph) - 0.05, dx=int(round(math.sin(ph) * 1)),
                     arms=((-3 + 4 * math.sin(ph), 2), (3 - 4 * math.sin(ph), 1)), dust=3 if i % 3 == 0 else 0)
    if anim == 'slam_windup':
        k = [0.3, 0.7, 1.0, 1.0][i]
        return great(hgt=1.0 + 0.05 * k, lean=0.12 * k, bulge=-0.04 * k, arm_lift=(k, k), arm_fwd=(-0.3 * k, -0.3 * k),
                     look=(0, -1), eyes='wide' if i >= 2 else 'open', mouth=2 if i >= 2 else 0, dx=-int(2 * k))
    if anim == 'slam':
        return great(hgt=[0.84, 0.9, 0.96][i], lean=[-0.2, -0.12, -0.05][i], bulge=[0.1, 0.05, 0.02][i],
                     arm_fwd=(1.0, 1.0) if i < 2 else (0.75, 0.75), dust=[16, 10, 4][i], dx=[4, 3, 1][i], mouth=2 if i == 0 else 0,
                     eyes='wide' if i == 0 else 'open')
    if anim == 'rain_windup':
        k = [0.3, 0.6, 0.85, 1.0][i]
        return great(hgt=1.0 - 0.06 * k * (i % 2), bulge=0.05 * k * ((i + 1) % 2), dx=(-1 if i % 2 else 1),
                     top_lift=k, look=(0, -2), eyes='wide', arms=((-6 * k, -8 * k), (6 * k, -8 * k)))
    if anim == 'rain':
        return great(hgt=[1.06, 1.02][i], top_lift=0.0, chaff=[18, 8][i], chaff_seed=40 + i, look=(0, -2), mouth=2,
                     arms=((-8, -12), (8, -12)))
    if anim == 'hit':
        return great(hgt=0.96, lean=0.06, bulge=0.04, eyes='shut', arms=((-3, -2), (-3, -2)), chaff=6, chaff_seed=91)
    if anim == 'stun':
        return great(hgt=0.9 - 0.02 * i, lean=0.03 * (1 if i else -1), bulge=0.06, eyes='shut', arms=((0, 8), (0, 8)), look=(0, 1))
    if anim == 'split':
        # it comes apart down the middle
        cr = [0, 1, 3, 6, 10, 15][i]
        return great(hgt=[1.02, 1.0, 0.96, 0.9, 0.84, 0.78][i], bulge=[0.06, 0.08, 0.1, 0.1, 0.12, 0.14][i], crack=cr,
                     eyes='wide', mouth=2 if i >= 1 else 0, chaff=[0, 6, 12, 16, 20, 14][i], chaff_seed=60 + i,
                     arms=((-6, -4), (6, -4)))
    if anim == 'form':
        # two halves knit back into one
        cr = [12, 7, 3, 0][i]
        return great(hgt=[0.8, 0.88, 0.96, 1.02][i], bulge=[0.12, 0.08, 0.04, 0.0][i], crack=cr, chaff=[12, 8, 4, 0][i],
                     chaff_seed=80 + i, look=(0, -1))
    if anim == 'death':
        f = [0.0, 0.25, 0.5, 0.75, 1.0][i]
        return great(hgt=1.0 - 0.1 * f, flat=f, faces=1.0, eyes='shut' if i >= 2 else 'wide', mouth=2 if i < 2 else 0,
                     chaff=[10, 18, 14, 8, 2][i], chaff_seed=100 + i, spill_n=40)
    return great()


GREAT_ANIMS = [('sleep', 2, 1.5, True), ('rise', 7, 6, False), ('idle', 4, 3, True), ('walk', 6, 6, True),
               ('slam_windup', 4, 6, False), ('slam', 3, 10, False), ('rain_windup', 4, 7, False), ('rain', 2, 8, False),
               ('hit', 1, 6, False), ('stun', 2, 3, True), ('split', 6, 8, False), ('form', 4, 7, False), ('death', 5, 6, False)]


def great_frame(anim, i):
    return ghost(great_frame_buf(anim, i).image(PAL), -2, -1, 0.2)


# =============================================================== the middle pieces

HW_, HH_ = 84, 72
HCX, HGY = 40, 66

HALF_LOBES = [(0, -10, 27, 11, 11), (1, -23, 22, 15, 16), (11, -31, 14, 12, 13), (-14, -19, 12, 11, 10), (-4, -38, 10, 8, 8)]
HALF_FACES = [
    (12, -31, 12, 15, 'full'),
    (-9, -35, 7, 9, 'smear'),
    (-3, -15, 8, 10, 'oneeye'),
    (-18, -21, 6, 8, 'mouthonly'),
]


def half_pose():
    return dict(hgt=1.0, lean=0.0, bulge=0.0, dx=0, dy=0, crack=0.0, look=(0, 0), eyes='open', mouth=0,
                legs=((0, 0), (0, 0)), legs_back=0.0, stretch=1.0, chaff=0, chaff_seed=0, dust=0, flat=0.0, reach=0.0,
                bristle=0, faces=1.0, spill_n=None)


def half(**kw):
    p = half_pose()
    p.update(kw)
    W, H = HW_, HH_
    cx, gy = HCX + p['dx'], HGY
    hgt = p['hgt']
    b = Buf(W, H)

    def L(x, y):
        yy = y * hgt
        return (cx + x * (1 + p['bulge'] * 0.4) - yy * p['lean'], gy + yy + p['dy'])

    lobes = []
    for (x, y, rx, ry, rz) in HALF_LOBES:
        X, Y = L(x, y)
        if p['reach'] > 0 and x > 5:
            X += p['reach'] * 6
        X = cx + (X - cx) * p['stretch']
        lobes.append((X, Y, rx * (1 + p['bulge']) * p['stretch'], max(3.0, ry * hgt), rz))
    if p['reach'] > 0:
        # stretching toward its other half
        X, Y = L(24, -22)
        lobes.append((X + p['reach'] * 8, Y, 7 + 3 * p['reach'], 8, 8))
    if p['flat'] > 0:
        f = p['flat']
        lobes = [(x + (x - cx) * f * 0.5, gy - 3 - (gy - y) * (1 - f * 0.85), rx * (1 + f * 0.45), max(2.5, ry * (1 - f * 0.7)), rz) for (x, y, rx, ry, rz) in lobes]

    def leg(side, far):
        # a stubby arm of bound stalks it knuckle-walks on
        sw, lift = p['legs'][side]
        sh = L(19 if side == 1 else 9, -12)
        if p['legs_back'] > 0:
            hand = (sh[0] - 14 * p['legs_back'] + sw, gy - 2 - lift)
            el = (sh[0] - 6 * p['legs_back'], sh[1] + 9)
        else:
            hand = (sh[0] + 8 + sw, gy - 2 - lift)
            el = (sh[0] + 8 + sw * 0.5, sh[1] + 4 - lift * 0.5)
        stalk_arm(b, [sh, el, hand], 4.2, 3.0, dark=1 if far else 0, hand=0.85, seed=side + 3, nstalk=3)

    if p['flat'] < 0.5:
        leg(0, True)
    body, inside, lit = build_body(W, H, lobes, crack=p['crack'], cx=cx, seed=23, tip_w=6, row_h=4, amp=4.5, gy=gy + p['dy'])
    body.outline()
    b.blit(body)
    if p['faces'] > 0 and p['flat'] < 0.8:
        for k, (fx, fy, fw, fh, kind) in enumerate(HALF_FACES):
            X, Y = L(fx, fy)
            X = cx + (X - cx) * p['stretch']
            if p['reach'] > 0 and fx > 5:
                X += p['reach'] * 6
            if p['crack'] > 0:
                X += -p['crack'] if fx < 0 else p['crack']
            if p['flat'] > 0:
                Y = gy - 3 - (gy - Y) * (1 - p['flat'] * 0.85)
                X = X + (X - cx) * p['flat'] * 0.5
            iy, ix = min(H - 1, max(0, int(Y))), min(W - 1, max(0, int(X)))
            if not inside[iy, ix]:
                continue
            face(b, X, Y, fw, fh, kind, look=p['look'], eyes=p['eyes'] if k != 1 else 'open', mouth=p['mouth'] if k == 0 else 0,
                 seed=k + 7, turn=0.5 if k == 0 else 0.0)
    if p['flat'] < 0.5:
        leg(1, False)
    if p['bristle']:
        tx, ty = L(-2, -42)
        chaff_bits(b, tx, ty, p['bristle'], 8 + p['bristle'] * 0.6, 120 + p['bristle'], up=0.7, size=2)
    if p['chaff']:
        chaff_bits(b, cx, gy - 26 * hgt, p['chaff'], 28, p['chaff_seed'], size=1)
    if 1.5 < p['crack'] < 12:
        th = Buf(W, H)
        for k in range(2):
            ya = gy - 12 - k * 14 * hgt - (h(k, 15) % 4)
            yb = ya + (h(k, 16) % 7) - 3
            x0, x1 = cx - p['crack'] - 1, cx + p['crack'] + 1
            sag = 1.2 + p['crack'] * 0.25
            for x in range(int(x0), int(x1) + 1):
                t = (x - x0) / max(1.0, x1 - x0)
                th.px(x, ya + (yb - ya) * t + sag * 4 * t * (1 - t), CHAFF, 4 if k % 2 else 3)
        b.blit(th)
    if p['reach'] > 0.3:
        # fibres reaching out ahead of it
        th = Buf(W, H)
        X, Y = L(28, -22)
        X += p['reach'] * 10
        for k in range(4):
            a = -0.6 + k * 0.4
            Lr = 5 + 5 * p['reach'] + (k % 2) * 2
            for t in np.linspace(0, 1, int(Lr) + 2):
                th.px(X + math.cos(a) * Lr * t, Y + math.sin(a) * Lr * t + 2 * t * t, CHAFF, 4 if k % 2 else 3)
        b.blit(th)
    spill(b, cx - 30, cx + 30, gy, 17, n=p['spill_n'])
    if p['dust']:
        chaff_bits(b, cx - 26, gy - 4, p['dust'], 8 + p['dust'], 140 + p['dust'], ramp_cycle=(SOIL, HUSK, SOIL), up=0.5, size=2)
    return b


def half_frame_buf(anim, i):
    if anim == 'idle':
        k = [0, 1, 2, 1][i]
        return half(hgt=1.0 - 0.02 * k, bulge=0.015 * k, legs=((0, 0), (0, 0)), look=(1, 0) if i >= 2 else (0, 0))
    if anim == 'walk':
        ph = i / 6.0 * math.tau
        return half(hgt=1.0 - 0.04 * abs(math.sin(ph)), lean=-0.06 + 0.04 * math.sin(ph),
                    legs=((round(3 * math.sin(ph)), max(0, round(2 * math.cos(ph)))), (round(-3 * math.sin(ph)), max(0, round(-2 * math.cos(ph))))),
                    dust=2 if i % 3 == 0 else 0)
    if anim == 'charge_windup':
        k = [0.3, 0.6, 0.9, 1.0][i]
        return half(hgt=1.0 - 0.16 * k, lean=0.3 * k, bulge=0.1 * k, dx=-int(4 * k), legs=((-3, 0), (-3, 0)), bristle=int(12 * k),
                    eyes='wide', look=(1, 0), dust=3 if i == 3 else 0)
    if anim == 'charge':
        return half(hgt=0.8 + 0.03 * (i % 2), lean=-0.32, stretch=1.16, bulge=0.0, dx=4, legs_back=1.0 if i % 2 else 0.7,
                    legs=((-(i % 2) * 2, i % 2), ((i % 2) * 2, 1 - i % 2)), dust=[6, 9, 6, 9][i], eyes='wide', mouth=2)
    if anim == 'throw_windup':
        k = [0.4, 0.8, 1.0][i]
        return half(hgt=1.0 + 0.06 * k, bulge=0.1 * k, lean=0.08 * k, eyes='wide', mouth=1 + int(2 * k), look=(1, -1), bristle=int(6 * k))
    if anim == 'throw':
        return half(hgt=[0.92, 0.97][i], lean=-0.12, bulge=-0.02, mouth=3 if i == 0 else 1, look=(1, 0), chaff=[10, 4][i], chaff_seed=150 + i)
    if anim == 'cling':
        r = [0.5, 0.8, 1.0, 0.8][i]
        return half(reach=r, hgt=0.96 + 0.02 * (i % 2), lean=-0.06, eyes='open', look=(2, 0), legs=((2, 0), (3, 0)))
    if anim == 'hit':
        return half(hgt=0.94, lean=0.1, bulge=0.04, eyes='shut', chaff=6, chaff_seed=171)
    if anim == 'stun':
        return half(hgt=0.86 - 0.02 * i, lean=0.04 * (1 if i else -1), bulge=0.08, eyes='shut', look=(0, 1), legs=((-3, 0), (4, 0)))
    if anim == 'split':
        cr = [0, 1, 2, 4, 7, 10][i]
        return half(hgt=[1.02, 1.0, 0.96, 0.9, 0.84, 0.78][i], bulge=[0.06, 0.08, 0.1, 0.1, 0.12, 0.14][i], crack=cr, eyes='wide',
                    mouth=2 if i >= 1 else 0, chaff=[0, 4, 8, 12, 14, 10][i], chaff_seed=180 + i)
    if anim == 'form':
        cr = [8, 5, 2, 0][i]
        return half(hgt=[0.8, 0.88, 0.96, 1.02][i], bulge=[0.12, 0.08, 0.04, 0.0][i], crack=cr, chaff=[10, 6, 3, 0][i], chaff_seed=190 + i)
    if anim == 'death':
        f = [0.0, 0.25, 0.5, 0.75, 1.0][i]
        return half(hgt=1.0 - 0.1 * f, flat=f, eyes='shut' if i >= 2 else 'wide', mouth=2 if i < 2 else 0,
                    chaff=[8, 14, 10, 6, 2][i], chaff_seed=200 + i, spill_n=26)
    return half()


HALF_ANIMS = [('idle', 4, 4, True), ('walk', 6, 8, True), ('charge_windup', 4, 7, False), ('charge', 4, 12, True),
              ('throw_windup', 3, 6, False), ('throw', 2, 8, False), ('cling', 4, 6, True), ('hit', 1, 6, False),
              ('stun', 2, 3, True), ('split', 6, 9, False), ('form', 4, 7, False), ('death', 5, 7, False)]


def half_frame(anim, i):
    return ghost(half_frame_buf(anim, i).image(PAL), -2, -1, 0.2)


# =============================================================== the small pieces

SW_, SH_ = 40, 40
SCX, SGY = 19, 35


def small_pose():
    return dict(hgt=1.0, lean=0.0, bulge=0.0, dx=0, dy=0, air=0, look=(0, 0), eyes='open', mouth=0,
                legs=(0, 0, 0, 0), tuck=0.0, stab=0.0, chaff=0, chaff_seed=0, dust=0, flat=0.0, reach=0.0, bristle=0)


def small(**kw):
    p = small_pose()
    p.update(kw)
    W, H = SW_, SH_
    cx, gy = SCX + p['dx'], SGY
    hgt = p['hgt']
    b = Buf(W, H)
    up = p['air']
    # the pod: a seed standing on end, pointed at the top
    pcx, pcy = cx - p['lean'] * 10, gy - 15 * hgt - up + p['dy']
    lobes = [(pcx, pcy, 9.0 * (1 + p['bulge']), 9.5 * hgt, 9), (pcx + 1 - p['lean'] * 6, pcy - 7 * hgt, 6.0 * (1 + p['bulge']), 6.5 * hgt, 7),
             (pcx + 2 - p['lean'] * 10, pcy - 12 * hgt, 2.8, 3.5 * hgt, 4)]
    if p['reach'] > 0:
        lobes.append((pcx + 8 + 4 * p['reach'], pcy + 1, 3 + 2 * p['reach'], 4, 4))
    if p['flat'] > 0:
        f = p['flat']
        lobes = [(x + (x - cx) * f * 0.6, gy - 2 - (gy - y) * (1 - f * 0.85), rx * (1 + f * 0.5), max(2.0, ry * (1 - f * 0.75)), rz) for (x, y, rx, ry, rz) in lobes]
    # four stalk legs: far pair first
    legs = Buf(W, H)
    hip_y = pcy + 6 * hgt
    feet = []
    for k, (hx, fx0) in enumerate(((-4, -9), (3, 8), (-2, -6), (5, 11))):
        far = k < 2
        sw = p['legs'][k]
        if p['flat'] > 0.4:
            continue
        hx_ = pcx + hx
        if p['tuck'] > 0:
            fx_, fy_ = hx_ + fx0 * 0.4, hip_y + 5 - p['tuck'] * 1
            kx, ky = hx_ + fx0 * 0.6, hip_y + 2
        else:
            side = 1 if fx0 > 0 else -1
            fx_, fy_ = cx + fx0 * 1.25 + sw, gy - 1 - (1 if (sw != 0 and k % 2 == 0) else 0)
            if p['stab'] > 0 and k == 3:
                fx_, fy_ = cx + 9, gy + 0
            kx, ky = hx_ + side * 7 + sw * 0.4, hip_y - 5
        legs.line(hx_, hip_y, kx, ky, OCHRE, 2 if far else 4)
        legs.line(kx, ky, fx_, fy_, OCHRE, 1 if far else 3)
        legs.px(fx_, fy_, CHAFF, 3 if far else 5)
        feet.append((fx_, fy_))
    legs.outline()
    # two husk leaves (the glumes) standing up behind the pod
    gl = Buf(W, H)
    if p['flat'] < 0.5:
        for side in (-1, 1):
            bx, by = pcx + side * 6, pcy + 4 * hgt
            tx, ty = pcx + side * (9 + p['bulge'] * 8) - p['lean'] * 8, pcy - 15 * hgt
            for t in np.linspace(0, 1, 24):
                w = 2.6 * math.sin(math.pi * min(1.0, t * 1.15)) + 0.3
                x = bx + (tx - bx) * t + side * 2.5 * math.sin(math.pi * t)
                y = by + (ty - by) * t
                for o in np.linspace(-w, w, 6):
                    gl.px(x + o, y, OCHRE, 3 if o * side > 0.6 else (4 if o * side < -0.8 else 3) - (1 if side > 0 else 0))
            gl.px(tx, ty - 1, CHAFF, 4)
        gl.outline()
    farlegs = Buf(W, H)
    body, inside, lit = build_body(W, H, lobes, seed=37, tip_w=4, row_h=3, amp=2.6, gy=gy + 2 - up, curve=0.25,
                                   mats=(CHAFF, CHAFF, OCHRE, CHAFF, HUSK))
    body.outline()
    b.blit(legs)
    b.blit(gl)
    b.blit(body)
    if p['flat'] < 0.8:
        fxp, fyp = pcx + 3 - p['lean'] * 4, pcy - 1 * hgt
        if p['flat'] > 0:
            fyp = gy - 2 - (gy - fyp) * (1 - p['flat'] * 0.85)
        face(b, fxp, fyp, 8, 10, 'full', look=p['look'], eyes=p['eyes'], mouth=p['mouth'], seed=3, turn=0.6)
    if p['bristle']:
        chaff_bits(b, pcx + 2, pcy - 13 * hgt, p['bristle'], 5 + p['bristle'] * 0.5, 220 + p['bristle'], up=0.6, size=1)
    if p['chaff']:
        chaff_bits(b, pcx, pcy, p['chaff'], 14, p['chaff_seed'], size=1)
    if p['stab'] > 0:
        # a seed pushed into the soil
        b.px(cx + 9, gy + 1, OCHRE, 4)
        b.px(cx + 10, gy + 1, OCHRE, 2)
        chaff_bits(b, cx + 9, gy - 1, 3, 4, 230, ramp_cycle=(SOIL,), up=0.4)
    if p['reach'] > 0.3:
        th = Buf(W, H)
        X, Y = pcx + 11 + 5 * p['reach'], pcy + 1
        for k in range(3):
            a = -0.5 + k * 0.5
            Lr = 3 + 3 * p['reach']
            for t in np.linspace(0, 1, int(Lr) + 2):
                th.px(X + math.cos(a) * Lr * t, Y + math.sin(a) * Lr * t, CHAFF, 4 if k % 2 else 3)
        b.blit(th)
    if p['dust']:
        chaff_bits(b, cx - 6, gy - 2, p['dust'], 5 + p['dust'], 240 + p['dust'], ramp_cycle=(SOIL, HUSK), up=0.5)
    if p['flat'] > 0:
        spill(b, cx - 12, cx + 12, gy, 27, n=10)
    return b


def small_frame_buf(anim, i):
    if anim == 'idle':
        return small(hgt=[1.0, 0.96][i], bulge=[0, 0.04][i], look=(0, 0))
    if anim == 'walk':
        # a quick scuttle on four stalks
        s = [(3, -3, -3, 3), (0, 0, 0, 0), (-3, 3, 3, -3), (0, 0, 0, 0)][i]
        return small(legs=s, dy=[0, -1, 0, -1][i], lean=-0.06)
    if anim == 'hop_windup':
        k = [0.4, 0.8, 1.0][i]
        return small(hgt=1.0 - 0.18 * k, bulge=0.1 * k, dy=int(2 * k), lean=0.1 * k, eyes='wide', look=(1, 0), legs=(-1, 1, -1, 1))
    if anim == 'hop':
        return small(air=[6, 9, 4][i], tuck=1.0 if i < 2 else 0.4, hgt=[1.08, 1.04, 1.0][i], lean=-0.15, eyes='wide', mouth=2 if i == 1 else 0)
    if anim == 'plant':
        k = [0.4, 1.0, 1.0, 0.5][i]
        return small(lean=-0.25 * k, hgt=1.0 - 0.08 * k, stab=1.0 if i in (1, 2) else 0.0, look=(1, 1), legs=(0, 0, 0, 2))
    if anim == 'call':
        return small(hgt=[1.06, 1.1][i], look=(0, -2), mouth=2 + i, eyes='wide', bristle=4 + 3 * i)
    if anim == 'cling':
        return small(reach=[0.6, 1.0][i], look=(2, 0), legs=(1, 1, 1, 1))
    if anim == 'hit':
        return small(hgt=0.92, lean=0.12, eyes='shut', chaff=4, chaff_seed=251)
    if anim == 'stun':
        return small(hgt=0.82, bulge=0.1, lean=0.06 * (1 if i else -1), eyes='shut', legs=(-3, 3, -2, 3), dy=2)
    if anim == 'death':
        f = [0.0, 0.35, 0.7, 1.0][i]
        return small(hgt=1.0 - 0.1 * f, flat=f, eyes='shut' if i >= 1 else 'wide', chaff=[6, 8, 4, 1][i], chaff_seed=260 + i)
    return small()


SMALL_ANIMS = [('idle', 2, 4, True), ('walk', 4, 12, True), ('hop_windup', 3, 8, False), ('hop', 3, 8, False),
               ('plant', 4, 8, False), ('call', 2, 5, True), ('cling', 2, 6, True), ('hit', 1, 6, False),
               ('stun', 2, 3, True), ('death', 4, 8, False)]


def small_frame(anim, i):
    return ghost(small_frame_buf(anim, i).image(PAL), -1, -1, 0.2)


# =============================================================== props

def lens(b, cx, cy, L, Wd, ang, ramp, lo=2, hi=5, seam=True):
    """A single husk or seed: a pointed lens, lit from the upper left."""
    ca, sa = math.cos(ang), math.sin(ang)
    for y in range(int(cy - L - 2), int(cy + L + 3)):
        for x in range(int(cx - L - 2), int(cx + L + 3)):
            dx, dy = x - cx, y - cy
            u = (dx * ca + dy * sa) / (L * 0.5)
            v = -dx * sa + dy * ca
            if abs(u) > 1:
                continue
            half_ = Wd * 0.5 * (1 - u * u) ** 0.7
            if abs(v) > half_ + 0.01:
                continue
            nv = v / max(0.5, half_)
            # light from the upper left: which side of the seam faces it
            side = -sa * -0.6 + ca * -0.8
            lit = -nv * (1 if side >= 0 else -1)
            s = 3 + (1 if lit > 0.3 else 0) + (1 if lit > 0.75 and abs(u) < 0.5 else 0) - (1 if lit < -0.4 else 0)
            if seam and abs(nv) < 0.25 and abs(u) < 0.6 and Wd >= 4:
                s -= 1
            b.px(x, y, ramp, max(lo, min(hi, s)))


def seed_prop(fr):
    b = Buf(11, 11)
    lens(b, 5, 5, 9, 4.5, fr * math.pi / 4 + 0.3, OCHRE)
    b.px(5 + round(math.cos(fr * math.pi / 4 + 0.3) * 4), 5 + round(math.sin(fr * math.pi / 4 + 0.3) * 4), CHAFF, 5)
    b.outline()
    return b


def sown_prop(fr):
    """A seed pushed into the soil, swelling: something is about to come up."""
    b = Buf(16, 12)
    # the soil it was pushed into
    s = Buf(16, 12)
    s.ellipse(8, 9, 6.5, 2.2, SOIL, 2)
    s.ellipse(7, 8.5, 4.5, 1.4, SOIL, 3)
    s.outline(shade=1)
    b.blit(s)
    sd = Buf(16, 12)
    k = [0, 1, 2][fr]
    lens(sd, 8, 6 - k * 0.5, 7 + k, 4 + k * 0.6, -math.pi / 2 + 0.25, OCHRE)
    if k >= 1:
        # it splits along its seam: chaff white shows through
        sd.line(8, 3 - k, 8, 8, CHAFF, 5)
    if k >= 2:
        sd.px(7, 1, CHAFF, 4)
        sd.px(9, 1, CHAFF, 4)
    sd.outline()
    b.blit(sd)
    for (x, y) in ((3, 10), (12, 9), (13, 10)):
        b.px(x, y, SOIL, 4)
    return b


def spike_prop(fr):
    """Husk blades bursting up out of the sown ground."""
    W, H = 34, 34
    b = Buf(W, H)
    gy = 30
    grow = [0.45, 1.0, 0.9, 0.6][fr]
    # the broken ground
    g = Buf(W, H)
    g.ellipse(17, gy, 12, 3.2, SOIL, 2)
    g.ellipse(16, gy - 0.5, 8, 2, SOIL, 3)
    g.outline(shade=1)
    b.blit(g)
    blades = [(-7, 14, -0.5, OCHRE), (6, 16, 0.42, OCHRE), (-2, 22, -0.12, CHAFF), (3, 19, 0.18, CHAFF), (-10, 9, -0.8, HUSK), (10, 10, 0.75, HUSK)]
    order = [4, 5, 0, 1, 2, 3]
    for k in order:
        dx, L, lean, rp = blades[k]
        Lk = L * grow
        if Lk < 2:
            continue
        bl = Buf(W, H)
        bx, by = 17 + dx * 0.6, gy
        tx, ty = bx + math.sin(lean) * Lk, by - math.cos(lean) * Lk
        n = int(Lk * 2) + 2
        for i in range(n):
            t = i / (n - 1)
            w = 2.4 * (1 - t) ** 0.8 + 0.2
            x = bx + (tx - bx) * t
            y = by + (ty - by) * t
            for o in np.linspace(-w, w, 7):
                s = 4 if o < -0.6 else (2 if o > 0.8 else 3)
                bl.px(x + o, y, rp, s)
        bl.px(tx, ty, CHAFF, 5)
        bl.outline()
        b.blit(bl)
    if fr == 3:
        chaff_bits(b, 17, gy - 14, 8, 10, 301, up=0.8)
    if fr == 0:
        chaff_bits(b, 17, gy - 6, 10, 9, 302, ramp_cycle=(SOIL, HUSK, CHAFF), up=0.6, size=2)
    return b


def remains_prop():
    """What is left: a spread of husks, faces looking up at nothing."""
    W, H = 92, 34
    b = Buf(W, H)
    cx, gy = 46, 28
    lobes = [(cx - 18, gy - 4, 22, 5, 5), (cx + 14, gy - 5, 24, 6, 6), (cx - 2, gy - 8, 16, 6, 7)]
    body, inside, lit = build_body(W, H, lobes, seed=303, tip_w=6, row_h=3, amp=3.0, gy=gy, mats=(CHAFF, OCHRE, HUSK, CHAFF, SOIL))
    body.outline()
    b.blit(body)
    face(b, cx - 6, gy - 9, 10, 8, 'full', eyes='shut', look=(0, -1), seed=1)
    face(b, cx + 18, gy - 6, 7, 6, 'oneeye', seed=2)
    face(b, cx - 27, gy - 5, 6, 5, 'bare', seed=3)
    spill(b, cx - 44, cx + 44, gy + 1, 305, n=36)
    return b


def drill_prop():
    """A seed drill left in the field: a long hopper on two iron wheels, the
    coulters rusted into the soil. It never sowed anything here."""
    W, H = 64, 40
    b = Buf(W, H)
    gy = 36
    # far wheel
    w = Buf(W, H)
    w.ellipse(50, gy - 9, 8, 9, STEEL, 2)
    w.ellipse(50, gy - 9, 5.5, 6.5, HOLLOW, 1)
    w.ellipse(50, gy - 9, 2, 2, STEEL, 3)
    w.outline()
    b.blit(w)
    # the hopper: a long wooden box tipped a little
    hp = Buf(W, H)
    poly(hp, [(8, gy - 26), (54, gy - 24), (50, gy - 12), (12, gy - 13)], WOOD, 3)
    poly(hp, [(8, gy - 26), (54, gy - 24), (52, gy - 28), (11, gy - 30)], WOOD, 4)
    for x in range(12, 52, 7):
        hp.line(x, gy - 25 + (x - 8) * 0.04, x - 1, gy - 13, WOOD, 2)
    hp.line(8, gy - 26, 54, gy - 24, WOOD, 5)
    hp.line(12, gy - 13, 50, gy - 12, WOOD, 1)
    # husks spilling out of the top: what it was full of
    for k in range(10):
        x = 14 + k * 4 + (h(k, 401) % 3)
        hp.px(x, gy - 29 + (h(k, 402) % 2), CHAFF if k % 3 else OCHRE, 4)
        hp.px(x + 1, gy - 28, OCHRE, 3)
    hp.outline()
    b.blit(hp)
    # coulters: iron tubes down into the soil
    cl = Buf(W, H)
    for k in range(6):
        x = 16 + k * 6
        cl.line(x, gy - 12, x + 1, gy - 2, RUST, 3 if k % 2 else 2)
        cl.px(x + 1, gy - 1, RUST, 1)
    cl.outline()
    b.blit(cl)
    # the shafts, to a horse that is not there
    sf = Buf(W, H)
    sf.line(4, gy - 16, 14, gy - 15, WOOD, 3)
    sf.line(0, gy - 13, 12, gy - 13, WOOD, 2)
    sf.outline()
    b.blit(sf)
    # near wheel
    w2 = Buf(W, H)
    w2.ellipse(20, gy - 9, 8.5, 9, STEEL, 3)
    w2.ellipse(20, gy - 9, 6, 6.5, HOLLOW, 2)
    for a in range(6):
        aa = a * math.pi / 3 + 0.2
        w2.line(20, gy - 9, 20 + math.cos(aa) * 6, gy - 9 + math.sin(aa) * 6.5, STEEL, 2)
    w2.ellipse(20, gy - 9, 1.5, 1.5, STEEL, 4)
    w2.px(15, gy - 15, STEEL, 5)
    w2.outline()
    b.blit(w2)
    spill(b, 6, 58, gy, 410, n=12)
    return b


def sacks_prop():
    """Seed sacks, emptied and slumped."""
    W, H = 36, 22
    b = Buf(W, H)
    gy = 19
    for (cx, w, hgt, seed) in ((11, 9, 12, 1), (24, 10, 9, 2)):
        s = Buf(W, H)
        s.ellipse(cx, gy - hgt * 0.45, w, hgt * 0.5, BURLAP, 3)
        s.ellipse(cx - 2, gy - hgt * 0.6, w * 0.6, hgt * 0.3, BURLAP, 4)
        s.ellipse(cx + 3, gy - hgt * 0.25, w * 0.6, hgt * 0.25, BURLAP, 2)
        # the tied neck, fallen over
        s.rect(cx + w - 3, gy - hgt * 0.7, cx + w + 1, gy - hgt * 0.45, BURLAP, 3)
        s.px(cx + w - 3, gy - hgt * 0.6, SOIL, 2)
        for k in range(4):
            s.px(cx - w + 3 + k * 4, gy - 2 - (k % 2), BURLAP, 2)
        s.outline()
        b.blit(s)
    spill(b, 4, 32, gy, 420, n=8)
    return b


def cross_prop():
    """A bare scarecrow cross. Whatever stood on it walked off."""
    W, H = 30, 56
    b = Buf(W, H)
    gy = 52
    p = Buf(W, H)
    p.rect(14, 6, 16, gy, WOOD, 3)
    p.vline(14, 6, gy, WOOD, 4)
    p.vline(16, 6, gy, WOOD, 2)
    p.rect(2, 15, 28, 17, WOOD, 3)
    p.hline(2, 28, 15, WOOD, 4)
    p.hline(2, 28, 17, WOOD, 2)
    p.rect(13, gy - 2, 17, gy, SOIL, 2)
    p.outline()
    b.blit(p)
    # rags of binding twine, and one husk still caught on it
    t = Buf(W, H)
    t.line(13, 14, 17, 19, OCHRE, 3)
    t.line(17, 14, 13, 19, OCHRE, 3)
    t.line(4, 18, 5, 23, OCHRE, 3)
    t.line(26, 18, 25, 22, OCHRE, 2)
    lens(t, 25, 26, 7, 3.5, math.pi / 2 + 0.15, CHAFF)
    t.outline()
    b.blit(t)
    return b


def chaff_patch(seed, w=28, hgt=12):
    """Flat: chaff blown into a drift on the ground."""
    b = Buf(w, hgt)
    for k in range(int(w * 0.9)):
        x = 2 + (w - 4) * hf(k, seed)
        y = hgt / 2 + (hf(k, seed + 1) - 0.5) * (hgt - 4) * (1 - abs(x - w / 2) / (w / 2)) ** 0.5
        rp = (CHAFF, OCHRE, HUSK)[k % 3]
        horiz = h(k, seed + 2) % 2
        b.px(x, y, rp, 4 if k % 2 else 3)
        b.px(x + horiz, y + 1 - horiz, rp, 2)
    b.outline(shade=1)
    return b


def heap_prop():
    """A small heap of husks in the furrows, with one half-made face sunk in it."""
    W, H = 36, 22
    b = Buf(W, H)
    gy = 19
    lobes = [(18, gy - 4, 13, 5, 5), (17, gy - 8, 8, 5, 6)]
    body, inside, lit = build_body(W, H, lobes, seed=431, tip_w=4, row_h=3, amp=2.5, gy=gy, mats=(CHAFF, OCHRE, HUSK, CHAFF))
    body.outline()
    b.blit(body)
    face(b, 20, gy - 7, 6, 6, 'oneeye', seed=4, rim=False)
    spill(b, 4, 32, gy, 432, n=8)
    return b


def knot_prop(fr):
    """The knot of fibres where two pieces are knitting together."""
    b = Buf(14, 14)
    for k in range(7):
        a = k * 0.9 + fr * 0.5
        r = 3 + (k % 3)
        b.line(7, 7, 7 + math.cos(a) * r, 7 + math.sin(a) * r * 0.8, CHAFF if k % 2 else OCHRE, 4 if k % 2 else 3)
    b.px(7, 7, CHAFF, 5)
    b.outline(shade=1)
    return b


def props(pack):
    pack.prop('unsown_seed', [seed_prop(i) for i in range(4)], (5, 5), pal=PAL)
    pack.prop('unsown_sown', [sown_prop(i) for i in range(3)], (8, 9), pal=PAL)
    pack.prop('unsown_spike', [spike_prop(i) for i in range(4)], (17, 30), pal=PAL)
    pack.prop('unsown_knot', [knot_prop(i) for i in range(3)], (7, 7), pal=PAL)
    pack.prop('unsown_remains', remains_prop(), (46, 28), pal=PAL)
    pack.prop('unsown_drill', drill_prop(), (30, 36), pal=PAL)
    pack.prop('unsown_sacks', sacks_prop(), (18, 19), pal=PAL)
    pack.prop('unsown_cross', cross_prop(), (15, 52), pal=PAL)
    pack.prop('unsown_heap', heap_prop(), (18, 19), pal=PAL)
    pack.prop('unsown_chaff_a', chaff_patch(441), (14, 6), pal=PAL)
    pack.prop('unsown_chaff_b', chaff_patch(442, 22, 10), (11, 5), pal=PAL)


# =============================================================== build

def build(pack):
    pack.ground = 'arena'
    pack.boss('unsown', great_frame, GREAT_ANIMS, GW, GH, (GCX, GGY), cols=12)
    pack.boss('unsown_half', half_frame, HALF_ANIMS, HW_, HH_, (HCX, HGY), cols=12)
    pack.boss('unsown_small', small_frame, SMALL_ANIMS, SW_, SH_, (SCX, SGY), cols=16)
    props(pack)
