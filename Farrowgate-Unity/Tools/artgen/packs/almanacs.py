"""The Twin Almanacs, Dusk and Dawn Never Agree (floor 18, the Almanac Hall).

Two robed readers who float a hand above the floor, each with a book as big
as a door. They are told apart by shape before colour:

  DAWN  a round sun-disc head with a ring of rays, a wide bell of a robe
        under a saffron cope, the book held open in front of her in both
        hands. Upright. Cream, saffron, gold.
  DUSK  a tall crescent for a head with one teal star between its horns, a
        narrow robe that runs down into a curling tail, long hanging
        sleeves, the book carried closed against the chest. Stooped.
        Indigo, violet, silver.

Each has two ways of standing: IN ITS HOUR (`idle`: book open, rays out,
upright) and OUT OF IT (`dim`: book shut and hugged, head bowed, rays drawn
in). Every attack has its own wind-up.

Sheets: `almanacs` (Dawn) and `almanacs_dusk`, the same list of animations.
Props: the orrery dial that turns the hall from day to night, the painted
floor (rings, the sun and the moon), shelves, book piles, lecterns, candle
stands, the things they throw (rays, crescents, pages, the well) and what is
left of them: two books closed on the same page.
"""
import math, os, sys
import numpy as np
if __name__ == '__main__':
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from PIL import Image, ImageDraw
from core import *
from enemies import ghost

FW, FH = 72, 96
CX, GROUND = 34, 92
YO = 16                    # the figures were laid out on a shorter frame: everything is this much lower

MANTLE = TOP               # Dawn's cope / Dusk's cowl
LINING = PANTS             # the inside of sleeves and hems
PAGE = BONE
COVER = LEATHER
MOON = EYEWHITE

DAWN_PAL = build_palette({
    LINEN: '#eadfbe',      # the robe
    MANTLE: '#d9812c',     # saffron cope
    LINING: '#a8552f',
    BRASS: '#e6b23c',      # the disc, trim
    COVER: '#8f4630',
    PAGE: '#f1e8cf',
    SKIN: '#c98d55',
    RED: '#c8473f',
    DARK: '#4a3a44',
})

DUSK_PAL = build_palette({
    LINEN: '#3d4189',      # the robe: indigo
    MANTLE: '#5d4a96',     # the cowl: violet
    LINING: '#6d4f9e',     # violet inside the sleeves
    BRASS: '#b4bdd4',      # silver trim
    MOON: '#e4e8f6',
    COVER: '#2b2e52',
    PAGE: '#cfd5ea',
    SKIN: '#a9b0d2',
    RED: '#7d6fc0',
    DARK: '#26284a',
    STEEL: '#b4bdd4',
})

LIGHT = (-0.55, -0.83)


# --------------------------------------------------------------- drawing helpers

def put(b, mask, ramp, shade):
    b.ramp[mask] = ramp
    if isinstance(shade, np.ndarray):
        b.shade[mask] = np.clip(shade[mask], 0, 5).astype(np.uint8)
    else:
        b.shade[mask] = max(0, min(5, int(shade)))


def band(lit, lo=1, hi=5):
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


def hsh(n, salt=0):
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def rnd(x):
    return int(math.floor(x + 0.5))


# --------------------------------------------------------------- the books

def book_open(b, sx, sy, pw=12, ph=14, vee=2, cover=COVER, lift=0, flutter=0, glow=0):
    """A great book held open toward us: the spine at (sx, sy) top, pages `pw`
    wide falling away to either side, their outer edges `vee` higher."""
    one = Buf(b.w, b.h)
    for side in (-1, 1):
        for i in range(pw + 2):
            x = sx + side * (i + 1) if side > 0 else sx - 1 - i
            rise = rnd(vee * (i / float(pw)) ** 1.3)
            y0 = sy - rise - (lift if i > pw * 0.5 else 0)
            y1 = y0 + ph
            if i >= pw:
                # the board of the cover showing past the pages
                one.vline(x, y0 + 1, y1 + 2, cover, 3 if side < 0 else 2)
                continue
            for y in range(y0, y1 + 1):
                s = 4 if side < 0 else 3
                if i == 0:
                    s = 2                           # the gutter
                elif i == 1 and side > 0:
                    s = 3
                elif side < 0 and i > pw - 4:
                    s = 5
                one.px(x, y, PAGE, s)
            # the block of pages under the top leaf, and the cover under that
            one.px(x, y1 + 1, PAGE, 2)
            one.px(x, y1 + 2, cover, 2 if side > 0 else 3)
            # lines of writing
            if 1 < i < pw - 1:
                for k, yy in enumerate(range(y0 + 2, y1 - 1, 2)):
                    if (hsh(i * 7 + k * 13 + (0 if side < 0 else 91)) % 5) != 0 and not (k % 4 == 3 and i > pw * 0.5):
                        one.px(x, yy, PAGE, 2)
        # an illuminated capital, top of the left page
    one.rect(sx - pw + 1, sy - vee + 2, sx - pw + 2, sy - vee + 3, RED, 3)
    if glow:
        for k in range(3):
            one.px(sx - 3 + k * 3, sy + 4 + (k % 2) * 4, BRASS, 5)
    if flutter:
        # a leaf standing up from the gutter, turning over
        for t in range(ph - 3):
            x = sx + rnd(math.sin(t / float(ph) * 2.2) * flutter)
            one.px(x, sy - 2 + t, PAGE, 5)
            one.px(x + (1 if flutter > 0 else -1), sy - 1 + t, PAGE, 4)
    one.outline()
    b.blit(one)


def book_closed(b, x0, y0, w=11, h=16, cover=COVER, emblem='sun', lean=0):
    """Shut, upright, front board toward us. (x0, y0) is its top-left."""
    one = Buf(b.w, b.h)
    for j in range(h):
        dx = rnd(lean * (j / float(h) - 0.5))
        for i in range(w):
            s = 3
            if i == 0 or j == 0:
                s = 4
            if i == w - 1 or j == h - 1:
                s = 2
            one.px(x0 + i + dx, y0 + j, cover, s)
        # the fore-edge: pages
        one.px(x0 + w + dx, y0 + j, PAGE, 3 if 0 < j < h - 1 else 2)
        one.px(x0 + w + 1 + dx, y0 + j, PAGE, 2 if j % 3 else 3)
    # corner pieces and the clasp
    for (i, j) in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        one.px(x0 + i, y0 + j, BRASS, 4)
    one.px(x0 + 1, y0, BRASS, 3)
    one.px(x0, y0 + 1, BRASS, 3)
    one.px(x0 + w - 2, y0 + h - 1, BRASS, 2)
    one.px(x0 + w - 1, y0 + h - 2, BRASS, 2)
    one.rect(x0 + w - 1, y0 + h // 2 - 1, x0 + w + 1, y0 + h // 2, BRASS, 4)
    cx, cy = x0 + w // 2, y0 + h // 2
    if emblem == 'sun':
        one.rect(cx - 1, cy - 1, cx + 1, cy + 1, BRASS, 4)
        for (dx, dy) in ((0, -3), (0, 3), (-3, 0), (3, 0)):
            one.px(cx + dx, cy + dy, BRASS, 3)
        one.px(cx - 1, cy - 1, BRASS, 5)
    else:
        for (dx, dy, s) in ((-1, -3, 5), (-2, -2, 5), (-2, -1, 4), (-2, 0, 4), (-2, 1, 4), (-1, 2, 4), (0, 3, 3), (1, 3, 3), (0, -3, 4)):
            one.px(cx + dx, cy + dy, BRASS, s)
        one.px(cx + 1, cy - 1, PORTAL, 5)
    one.outline()
    b.blit(one)


def sleeve(b, sh, el, ha, ramp=LINEN, dark=0, droop=5, r0=2.9, r1=3.3, hand_on=True, trim=True, db=5.0):
    """An arm in a wide sleeve: shoulder, elbow, wrist. The mouth of the
    sleeve hangs open below the wrist (`droop` pixels) and shows its lining;
    the hand comes out of it."""
    one = Buf(b.w, b.h)
    dx, dy = ha[0] - el[0], ha[1] - el[1]
    L = math.hypot(dx, dy) or 1.0
    dx, dy = dx / L, dy / L
    if droop > 0:
        # the hanging point of the sleeve: it always falls straight down
        left = ha[0] - (r1 + 0.5) - max(0.0, dx) * db * 0.7
        right = ha[0] + (r1 + 0.5) + max(0.0, -dx) * db * 0.7
        tipx, tipy = (left + right) / 2 - dx * 1.5, ha[1] + droop + r1 * abs(dx)
        m = poly(one, [(left, ha[1] - abs(dx) * 1.0), (right, ha[1] + 0.5), (tipx, tipy)], ramp, 3 - dark)
        for y in range(b.h):
            xs = np.nonzero(m[y])[0]
            if len(xs) > 1:
                one.px(xs[-1], y, LINING, 2)
                if len(xs) > 3:
                    one.px(xs[-2], y, LINING, 3)
        if trim:
            one.px(rnd(tipx), rnd(tipy), BRASS, 4 - dark)
            one.px(rnd(tipx), rnd(tipy) - 1, BRASS, 3 - dark)
    capsule(one, [sh, el], r0, r0 - 0.2, ramp, lo=2, hi=4, dark=dark)
    capsule(one, [el, ha], r0 - 0.2, r1, ramp, lo=2, hi=4, dark=dark)
    if trim:
        for k in range(-rnd(r1), rnd(r1) + 1):
            x, y = ha[0] - dy * k, ha[1] + dx * k
            one.px(x, y, BRASS, (3 if k > 0 else 4) - dark)
    one.outline()
    b.blit(one)
    if hand_on:
        hd = Buf(b.w, b.h)
        hx, hy = rnd(ha[0] + dx * 2.2), rnd(ha[1] + dy * 2.2)
        hd.rect(hx - 1, hy - 1, hx + 1, hy + 1, SKIN, 3 - dark)
        hd.px(hx - 1, hy - 1, SKIN, 4 - dark)
        hd.px(hx + 1, hy + 1, SKIN, 2)
        hd.outline()
        b.blit(hd)


# --------------------------------------------------------------- Dawn

def dawn_pose():
    return dict(
        bob=0,                   # the whole figure, up (negative) or down
        lean=0.0,                # shoulders and head forward (to the right)
        head=(0, 0), tilt=0.0,   # the disc: offset, and how far the face is turned down
        rays=1.0, spin=0.0, blaze=0,   # ray length (1 = in her hour), turn, and the flare of a big casting
        eyes=1,                  # 1 open, 0 shut, 2 wide
        book='open',             # open, closed, high, drop, none
        bk=(3, 40),              # the spine (open) or the top-left (closed), from (CX, 0)
        vee=2, flutter=0, glow=0,
        lh=None, rh=None,        # hands (left = far side); None = on the book
        hem=0.0, flare=0.0,      # the hem's sway and how far the robe has blown open
        sink=0,                  # dying: the robe empties onto the floor
        disc=True, discfall=None, crack=0,
        extra=None)


def robe_bell(b, top, hem, cl, hw, phase, flare=0.0, ramp=LINEN, trim=True, sink=0):
    """A wide robe: `cl(y)` the middle, `hw(y)` the half width. Folds fall
    from the shoulders and swing with `phase`; a gold band follows the hem."""
    one = Buf(b.w, b.h)
    folds = (-0.52, -0.12, 0.34, 0.66)
    for x in range(b.w):
        for y in range(top, hem + 4):
            c = cl(y)
            w = hw(y) + flare * max(0.0, (y - top) / float(hem - top)) ** 2 * 4.0
            t = (x - c) / max(1.0, w)
            if abs(t) > 1.0:
                continue
            hy = hem + rnd(1.3 * math.sin(t * 5.2 + phase)) + (1 if abs(t) < 0.35 else 0)
            if y > hy:
                continue
            f = (y - top) / float(hem - top)
            s = 4 if t < -0.55 else 3 if t < 0.3 else 2
            for k, u in enumerate(folds):
                fu = u + 0.05 * math.sin(phase + k * 1.7) * f
                fx = c + fu * w
                if f > 0.22 + 0.1 * (k % 2) and rnd(fx) == x:
                    s -= 1
                elif f > 0.22 + 0.1 * (k % 2) and rnd(fx) + 1 == x:
                    s = min(4, s + 1)
            r = ramp
            if trim and y >= hy - 2:
                r, s = BRASS, (4 if t < -0.2 else 3 if t < 0.5 else 2)
                if y == hy - 2:
                    s = max(1, s - 1) if (x + rnd(phase)) % 3 == 0 else s
            elif trim and y == hy - 4 and (x % 2 == 0):
                r, s = MANTLE, 3
            one.px(x, y, r, max(1, s))
    return one


def sun_disc(b, cx, cy, R=8, rays=1.0, spin=0.0, tilt=0.0, eyes=1, blaze=0, crack=0, dark=0):
    """The head: a beaten gold disc with a woodcut face, in a ring of rays."""
    ry = Buf(b.w, b.h)
    n = 8
    for k in range(n):
        a = spin + k * math.tau / n
        long = (k % 2 == 0)
        L = (6.5 if long else 3.5) * rays + (3 if blaze and long else 1 if blaze else 0)
        if rays < 0.4:
            L = 2.0 if long else 1.0
        wv = 0.34 if long else 0.26
        tip = (cx + math.cos(a) * (R + L), cy + math.sin(a) * (R + L))
        p1 = (cx + math.cos(a - wv) * (R - 0.5), cy + math.sin(a - wv) * (R - 0.5))
        p2 = (cx + math.cos(a + wv) * (R - 0.5), cy + math.sin(a + wv) * (R - 0.5))
        lit = math.cos(a) * LIGHT[0] + math.sin(a) * LIGHT[1]
        s = 5 if lit > 0.3 else 4 if lit > -0.4 else 3
        if rays < 0.4:
            s -= 1
        m = poly(ry, [tip, p1, p2], BRASS, s - dark)
        ry.px(rnd(tip[0]), rnd(tip[1]), BRASS, min(5, s + (1 if blaze else 0)) - dark)
    ry.outline()
    b.blit(ry)
    d = Buf(b.w, b.h)
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    dx, dy = (xs - cx) / float(R), (ys - cy) / float(R)
    rr = np.sqrt(dx * dx + dy * dy)
    inside = rr <= 1.0
    lit = dx * LIGHT[0] + dy * LIGHT[1]
    s = np.full(lit.shape, 3, np.int32)
    s[(lit > 0.25)] = 4
    s[(lit > 0.62) & (rr > 0.55)] = 5
    s[(lit < -0.35)] = 2
    s[(lit < -0.72) & (rr > 0.6)] = 1
    # the raised rim, and the chased ring inside it
    ring = (rr > 0.66) & (rr <= 0.80)
    s[ring] -= 1
    put(d, inside, BRASS, np.clip(s - dark, 1, 5))
    # the face, turned a little toward where she is going
    fx, fy = cx + 1, cy + rnd(tilt * 3)
    if tilt < 0.9:
        if eyes == 0:
            d.hline(fx - 4, fx - 2, fy - 1, BRASS, 1)
            d.hline(fx + 1, fx + 3, fy - 1, BRASS, 1)
        else:
            d.hline(fx - 4, fx - 2, fy - 2, BRASS, 1)
            d.px(fx - 3, fy - 1, INK, 0)
            d.hline(fx + 1, fx + 3, fy - 2, BRASS, 1)
            d.px(fx + 2, fy - 1, INK, 0)
            if eyes == 2:
                d.px(fx - 3, fy, INK, 0)
                d.px(fx + 2, fy, INK, 0)
                d.px(fx - 3, fy - 1, PORTAL, 5)
                d.px(fx + 2, fy - 1, PORTAL, 5)
        d.px(fx, fy, BRASS, 2)
        d.px(fx, fy + 1, BRASS, 2)
        d.px(fx - 1, fy + 1, BRASS, 5)
        # the mouth
        if eyes == 2:
            d.rect(fx - 1, fy + 3, fx + 1, fy + 4, INK, 1)
        else:
            d.hline(fx - 2, fx + 1, fy + 3, BRASS, 1)
            d.px(fx - 3, fy + 2, BRASS, 2)
            d.px(fx + 2, fy + 2, BRASS, 2)
    if crack:
        x, y = cx - 2, cy - R
        for i in range(crack * 5):
            d.px(x, y, INK, 0)
            y += 1
            if i % 2 == 0:
                x += 1 if (i // 2) % 2 == 0 else -1
            if i % 3 == 1:
                d.px(x + 1, y, PORTAL, 4)
    d.outline()
    b.blit(d)


def dawn_draw(p):
    b = Buf(FW, FH)
    bob = p['bob']
    sink = p['sink']
    lean = p['lean']
    top = 29 + YO + bob + sink
    hem = 69 + YO + bob
    if top > hem - 6:
        top = hem - 6
    shx = CX + lean
    span = float(max(1, hem - top))

    def cl(y):
        f = (y - top) / span
        return CX + lean * (1.0 - f) + math.sin(p['hem'] + 1.0) * 0.8 * f

    def hw(y):
        f = max(0.0, (y - top) / span)
        return 7.0 + 9.5 * f ** 0.9 + (sink * 0.3 if sink else 0)

    hx, hy = CX + rnd(lean * 1.5) + p['head'][0], 17 + YO + bob + sink + p['head'][1]

    # the rays and the disc sit behind the cope's collar when she bows; in front otherwise
    def head():
        if p['disc']:
            sun_disc(b, hx, hy, rays=p['rays'], spin=p['spin'], tilt=p['tilt'], eyes=p['eyes'], blaze=p['blaze'], crack=p['crack'])

    bk = p['book']
    bx, by = CX + p['bk'][0] + rnd(lean), p['bk'][1] + YO + bob + (sink if bk != 'drop' else 0)
    lsh, rsh = (shx - 7, top + 4), (shx + 7, top + 4)
    lh, rh = p['lh'], p['rh']
    if lh is None:
        lh = (bx - 11, by + 13) if bk == 'open' else (bx - 9, by - 2) if bk == 'high' else (bx + 2, by + 9)
    else:
        lh = (CX + lh[0], lh[1] + YO + bob)
    if rh is None:
        rh = (bx + 11, by + 13) if bk == 'open' else (bx + 9, by - 2) if bk == 'high' else (bx + 10, by + 6)
    else:
        rh = (CX + rh[0], rh[1] + YO + bob)

    if bk == 'high':
        # the book over her head, behind the rays
        book_open(b, bx, by - 14, pw=12, ph=12, vee=p['vee'], flutter=p['flutter'], glow=p['glow'])
    if bk == 'high' or p['tilt'] < 0.5:
        pass
    # far arm
    if sink < 20:
        el = ((lsh[0] + lh[0]) / 2 - 3, (lsh[1] + lh[1]) / 2 + (3 if lh[1] > lsh[1] else -1))
        sleeve(b, lsh, el, lh, dark=1)
    body = robe_bell(b, top, hem, cl, hw, p['hem'], p['flare'], sink=sink)
    # the orphrey: a gold band down the front, set with small suns
    for y in range(top + 9, hem - 3):
        c = rnd(cl(y) + 2)
        g = body.get(c, y)
        if g and g[0] == LINEN:
            body.px(c, y, BRASS, 3)
            body.px(c - 1, y, BRASS, 4)
            body.px(c + 1, y, BRASS, 2)
            if (y - top) % 6 == 3:
                body.px(c, y, RED, 3)
                body.px(c - 1, y, BRASS, 5)
    body.outline()
    b.blit(body)
    # the cope: a short cape over the shoulders
    cp = Buf(FW, FH)
    ch = 11 if sink < 8 else max(4, 11 - sink // 3)
    for y in range(top - 2, top + ch + 1):
        f = (y - (top - 2)) / float(ch + 2)
        w = 5.5 + 7.5 * f ** 0.6
        c = shx + 0.3
        for x in range(rnd(c - w), rnd(c + w) + 1):
            t = (x - c) / w
            edge = top + ch - (1 if abs(t) > 0.7 else 0) - (1 if (x + 1) % 4 == 0 else 0)
            if y > edge:
                continue
            s = 4 if t < -0.45 else 3 if t < 0.35 else 2
            if y == top - 2:
                s = min(5, s + 1)
            r = MANTLE
            if y >= edge - 1:
                r, s = BRASS, (4 if t < 0 else 3)
            elif abs(x - rnd(c + 1)) <= 0 and y > top + 1:
                s = max(1, s - 1)                  # where it meets at the throat
            cp.px(x, y, r, s)
    # the morse: a clasp at the throat
    cp.rect(rnd(shx), top + 1, rnd(shx) + 2, top + 3, BRASS, 4)
    cp.px(rnd(shx) + 1, top + 2, PORTAL, 5)
    cp.outline()
    if p['tilt'] >= 0.5:
        head()
        b.blit(cp)
    else:
        b.blit(cp)
        head()
    # the book
    if bk == 'open':
        book_open(b, bx, by, vee=p['vee'], flutter=p['flutter'], glow=p['glow'])
    elif bk == 'closed':
        book_closed(b, bx, by, emblem='sun')
    elif bk == 'drop':
        book_closed(b, bx, by, emblem='sun', lean=p['vee'])
    # near arm, then both hands over the book
    if sink < 20:
        el = ((rsh[0] + rh[0]) / 2 + 3, (rsh[1] + rh[1]) / 2 + (3 if rh[1] > rsh[1] else -1))
        sleeve(b, rsh, el, rh)
    if p['discfall'] is not None:
        fx, fy, cr = p['discfall']
        sun_disc(b, CX + fx, fy + YO, rays=0.2, spin=0.4 + fx * 0.1, tilt=1.0, eyes=0, crack=cr, dark=1)
    if p['extra']:
        p['extra'](b, p)
    return b


def dawn_frame(anim, i):
    p = dawn_pose()
    fl = [0, -1, -1, 0]
    if anim == 'sleep':
        # reading: head bowed into the open book
        p.update(bob=[0, 1][i], tilt=0.6, head=(2, 5), rays=0.3, eyes=0, bk=(3, 42), hem=i * 0.8)
    elif anim == 'wake':
        k = [0, 1, 2][i]
        p.update(bob=[0, -1, -1][i], tilt=[0.5, 0.2, 0][i], head=([2, 1, 0][i], [4, 2, 0][i]), rays=[0.3, 0.7, 1.0][i],
                 eyes=[0, 1, 2][i], bk=(3, [42, 41, 40][i]), spin=k * 0.13, hem=k * 0.9)
    elif anim == 'idle':
        p.update(bob=fl[i], spin=i * math.tau / 32, hem=i * math.tau / 4, bk=(3, 40 + [0, 0, 1, 0][i]), flutter=[0, 0, 2, 0][i])
    elif anim == 'dim':
        p.update(bob=[1, 1, 2, 2][i], tilt=0.45, head=(1, 4), rays=0.3, eyes=0, book='closed', bk=(-3, 37), hem=i * math.tau / 4 * 0.6,
                 lean=1)
    elif anim == 'turn_on':
        p.update(bob=[1, 0, -1][i], tilt=[0.3, 0.1, 0][i], head=([1, 0, 0][i], [3, 1, 0][i]), rays=[0.5, 0.8, 1.2][i], eyes=[0, 1, 2][i],
                 book=['closed', 'open', 'open'][i], bk=[(-3, 37), (3, 41), (3, 40)][i], vee=[0, 4, 2][i], spin=i * 0.2, hem=i, flare=[0, 0.3, 0.6][i])
    elif anim == 'turn_off':
        p.update(bob=[-1, 0, 1][i], tilt=[0.1, 0.3, 0.45][i], head=([0, 1, 1][i], [1, 3, 4][i]), rays=[0.8, 0.5, 0.3][i], eyes=[1, 0, 0][i],
                 book=['open', 'closed', 'closed'][i], bk=[(3, 41), (-3, 38), (-3, 37)][i], vee=[4, 0, 0][i], spin=-i * 0.2, hem=-i, lean=[0, 1, 1][i])
    elif anim == 'cast':
        # the hours: the book in the far arm, the near hand thrown out along the beam
        p.update(bob=[-1, -2, -2][i], lean=[1, 2, 3][i], book='closed', bk=[(-6, 37), (-8, 36), (-8, 36)][i],
                 rh=[(14, 36), (19, 31), (23, 29)][i], lh=[(-4, 45), (-5, 44), (-5, 44)][i], rays=[1.1, 1.2, 1.3][i], spin=i * 0.2, eyes=2,
                 hem=1.5 + i, flare=[0.2, 0.6, 0.8][i])

        def ex(b, q, i=i):
            x, y = CX + [14, 19, 23][i] + 3, [36, 31, 29][i] + YO + q['bob']
            for k in range(1 + i * 2):
                b.px(x + k * 2, y - k // 2, BRASS, 5)
        p['extra'] = ex
    elif anim == 'call':
        # the flare: one hand straight up, a spark over it
        p.update(bob=[0, -1, -2][i], book='closed', bk=[(-5, 38), (-6, 38), (-6, 38)][i], rh=[(11, 30), (10, 20), (9, 12)][i],
                 lh=[(-3, 46), (-4, 46), (-4, 46)][i], rays=[1.0, 1.1, 1.3][i], spin=-i * 0.2, eyes=1, head=(-1, 0), hem=i * 0.9, flare=[0, 0.2, 0.4][i])

        def ex(b, q, i=i):
            x, y = CX + [11, 10, 9][i], [30, 20, 12][i] + YO + q['bob'] - 4
            b.px(x, y, BRASS, 5)
            if i >= 1:
                for (dx, dy) in ((0, -2), (-2, 0), (2, 0), (0, 2)):
                    b.px(x + dx, y + dy, BRASS, 5 if i == 2 else 4)
            if i == 2:
                for (dx, dy) in ((-3, -3), (3, -3), (0, -4)):
                    b.px(x + dx, y + dy, EMBER, 5)
        p['extra'] = ex
    elif anim == 'loose':
        p.update(bob=[-1, 0][i], lean=[-2, -1][i], book='closed', bk=(-6, 38), rh=[(15, 40), (12, 43)][i], lh=(-4, 46), rays=[1.4, 1.0][i],
                 spin=0.5, eyes=1, hem=4 + i, flare=[0.9, 0.4][i])
    elif anim == 'big':
        # noon: the book overhead, every ray out
        p.update(bob=[-3, -4, -3, -4][i], book='high', bk=(0, 16), vee=[3, 4, 3, 4][i], glow=1, flutter=[2, -2, 2, -2][i],
                 rays=1.25, blaze=1, spin=i * math.tau / 16, eyes=2, hem=i * 1.6, flare=[0.8, 1.0, 0.8, 1.0][i], head=(0, 2))
    elif anim == 'page':
        p.update(bob=[0, -1, 0][i], lean=[0, 2, 1][i], bk=[(4, 41), (7, 39), (6, 40)][i], vee=[3, 5, 3][i], flutter=[3, -3, 2][i],
                 rays=1.0, spin=i * 0.15, hem=i, eyes=1)

        def ex(b, q, i=i):
            for k in range(i + 1):
                x, y = CX + 16 + k * 5 + i * 2, 34 + YO - k * 3 + q['bob'] + (k % 2) * 4
                b.rect(x, y, x + 2, y + 1, PAGE, 5)
                b.px(x + 3, y + 1, PAGE, 3)
                b.px(x - 1, y, PAGE, 3)
        p['extra'] = ex
    elif anim == 'hit':
        p.update(bob=1, lean=-3, tilt=0.2, head=(-2, 1), rays=0.3, eyes=0, book='closed', bk=(-5, 38), hem=2.0, flare=0.5, spin=0.3)
    elif anim == 'stun':
        # contradicted: the book hangs from one hand, the rays droop
        p.update(bob=[2, 3][i], lean=-1, tilt=0.35, head=([-2, -1][i], [4, 5][i]), rays=0.3, eyes=0, book='drop', bk=([8, 9][i], 46),
                 vee=[3, -3][i], rh=([11, 12][i], 46), lh=([-9, -10][i], 50), hem=i * 2.0, spin=[0.25, 0.4][i])
    elif anim == 'death':
        s = [0, 6, 16, 26, 32][i]
        p.update(bob=[1, 2, 2, 2, 2][i], sink=s, tilt=[0.3, 0.6, 1, 1, 1][i], head=([-1, -2, 0, 0, 0][i], [2, 4, 0, 0, 0][i]),
                 rays=[0.3, 0.2, 0.2, 0.2, 0.2][i], eyes=0, book=['drop', 'drop', 'drop', 'drop', 'drop'][i],
                 bk=[(8, 46), (10, 50), (11, 54), (12, 56), (12, 56)][i], vee=[2, 4, 7, 9, 9][i], rh=(12, 48), lh=(-9, 52),
                 hem=i * 0.7, flare=[0.3, 0.8, 1.4, 1.8, 2.0][i], crack=[1, 1, 0, 0, 0][i], disc=i < 2,
                 discfall=[None, None, (-6, 46), (-10, 60), (-11, 63)][i])
        if i >= 2:
            p['discfall'] = (p['discfall'][0], p['discfall'][1], [0, 0, 2, 2, 3][i])
    return dawn_draw(p)


# --------------------------------------------------------------- Dusk

def dusk_pose():
    return dict(
        bob=0,
        lean=3.0,                # how far she stoops forward (to the right)
        head=(0, 0), nod=0.0,    # the crescent: offset, and how far its horns are turned down (radians)
        star=1,                  # the teal star between the horns: 0 out, 1 lit, 2 flaring
        blaze=0,
        book='open',             # open, closed, high, drop
        bk=(11, 44),             # the spine (open) or the top-left (closed), from (CX, 0)
        vee=2, flutter=0, glow=0, pw=9, ph=11,
        lh=None, rh=None,
        tail=0.0, curl=1.0, flare=0.0,
        sink=0, moon=True, moonfall=None, crack=0,
        extra=None)


def crescent(b, cx, cy, R=9.5, face=0.0, star=1, blaze=0, crack=0, dark=0):
    """The head: a tall crescent, horns toward `face` (0 = the way she is
    going), one eye shut on its cheek and a star where the rest of the face
    would be."""
    d = Buf(b.w, b.h)
    ys, xs = np.mgrid[0:b.h, 0:b.w]
    ox, oy = cx + math.cos(face) * 5.6, cy + math.sin(face) * 5.6
    r1 = np.sqrt((xs - cx) ** 2 + ((ys - cy) * 0.92) ** 2)
    r2 = np.sqrt((xs - ox) ** 2 + ((ys - oy) * 0.92) ** 2)
    m = (r1 <= R) & (r2 > R - 1.6)
    nx, ny = (xs - cx) / R, (ys - cy) / R
    lit = nx * LIGHT[0] + ny * LIGHT[1]
    s = np.full(lit.shape, 3, np.int32)
    s[lit > 0.15] = 4
    s[(lit > 0.6) & (r1 > R - 2.5)] = 5
    s[lit < -0.45] = 2
    s[(r2 < R - 0.4)] -= 1                 # the inner edge turns away
    put(d, m, MOON, np.clip(s - dark, 1, 5))
    # the cheek: a shut eye and the line of a nose on the inner edge
    bx_, by_ = -math.cos(face), -math.sin(face)
    ex, ey = cx + bx_ * 5.0 - by_ * 1.5, cy + by_ * 5.0 + bx_ * 1.5 - 1
    if d.filled(rnd(ex), rnd(ey)):
        d.px(rnd(ex), rnd(ey), MOON, 1)
        d.px(rnd(ex) + 1, rnd(ey), MOON, 1)
        d.px(rnd(ex) + 2, rnd(ey) + 1, MOON, 2)
    # craters
    for (u, v) in ((6.5, -4.0), (6.0, 4.5)):
        qx, qy = rnd(cx + bx_ * u - by_ * v), rnd(cy + by_ * u + bx_ * v)
        if d.filled(qx, qy):
            d.px(qx, qy, MOON, 2)
    if crack:
        x, y = rnd(cx + bx_ * 6), rnd(cy - R * 0.6)
        for i in range(crack * 5):
            if d.filled(x, y):
                d.px(x, y, INK, 0)
            y += 1
            x += (1 if (i // 2) % 2 == 0 else -1) if i % 2 == 0 else 0
    d.outline()
    b.blit(d)
    if star:
        sx, sy = rnd(cx + math.cos(face) * 4.5), rnd(cy + math.sin(face) * 4.5)
        st = Buf(b.w, b.h)
        st.px(sx, sy, PORTAL, 5)
        if star >= 1:
            for (dx, dy) in ((0, -1), (0, 1), (-1, 0), (1, 0)):
                st.px(sx + dx, sy + dy, PORTAL, 4)
        if star >= 2 or blaze:
            for (dx, dy) in ((0, -2), (0, 2), (-2, 0), (2, 0)):
                st.px(sx + dx, sy + dy, PORTAL, 5)
            st.px(sx, sy, EYEWHITE, 5)
        st.outline(ramp_override=INK)
        b.blit(st)


def dusk_draw(p):
    b = Buf(FW, FH)
    bob = p['bob']
    sink = p['sink']
    lean = p['lean'] * 0.6
    top = 30 + YO + bob + sink
    hem = 73 + YO + bob
    if top > hem - 8:
        top = hem - 8
    span = float(max(1, hem - top))
    curl = p['curl']
    ph = p['tail']
    sx0 = CX - 2

    def cl(y):
        f = max(0.0, (y - top) / span)
        g = max(0.0, (f - 0.5) / 0.5)
        return sx0 + lean * (1.0 - f) ** 1.2 - curl * 7.0 * g ** 1.8 + math.sin(ph + f * 3.2) * 1.6 * g

    def hw(y):
        f = max(0.0, (y - top) / span)
        g = max(0.0, (f - 0.5) / 0.5)
        w = 6.0 + 2.6 * min(1.0, f / 0.5) ** 0.7 + p['flare'] * 2.5 * math.sin(min(1.0, f / 0.8) * math.pi)
        if g > 0:
            w = w * (1.0 - g ** 1.25) + 0.8
        return w + (sink * 0.5 * (1 - f) if sink else 0)

    shx = sx0 + lean
    hx, hy = rnd(shx + lean * 1.2 + 2 + p['head'][0]), 18 + YO + bob + sink + p['head'][1]
    bk = p['book']
    bx, by = CX + p['bk'][0], p['bk'][1] + YO + bob + (sink if bk != 'drop' else 0)
    lsh, rsh = (shx - 5, top + 4), (shx + 5, top + 4)
    lh, rh = p['lh'], p['rh']
    if lh is None:
        lh = (bx - 6, by + 2) if bk == 'open' else (bx - 9, by) if bk == 'high' else (bx + 9, by + 11)
    else:
        lh = (CX + lh[0], lh[1] + YO + bob)
    if rh is None:
        rh = (bx + 3, by + p['ph'] + 2) if bk == 'open' else (bx + 9, by) if bk == 'high' else (bx + 2, by + 7)
    else:
        rh = (CX + rh[0], rh[1] + YO + bob)

    if bk == 'high':
        book_open(b, bx, by - 13, pw=10, ph=11, vee=p['vee'], flutter=p['flutter'], glow=p['glow'])
    # far sleeve: long, hanging
    if sink < 22:
        el = ((lsh[0] + lh[0]) / 2 - 2, (lsh[1] + lh[1]) / 2 + (2 if lh[1] > lsh[1] else -1))
        sleeve(b, lsh, el, lh, dark=1, droop=10, r0=2.5, r1=2.9, db=7.0)
    # the robe: narrow, and it runs out into a tail that curls behind her
    body = Buf(FW, FH)
    for y in range(top, hem + 1):
        c, w = cl(y), hw(y)
        f = (y - top) / span
        if w < 0.6:
            w = 0.6
        for x in range(rnd(c - w), rnd(c + w) + 1):
            t = (x - c) / max(1.0, w)
            s = 4 if t < -0.5 else 3 if t < 0.25 else 2
            if f < 0.6:
                for k, u in enumerate((-0.35, 0.45)):
                    fx = rnd(c + (u + 0.06 * math.sin(ph + k * 2)) * w)
                    if f > 0.15 + 0.1 * k and x == fx:
                        s -= 1
                    elif f > 0.15 + 0.1 * k and x == fx + 1 and s < 4:
                        s += 1
            body.px(x, y, LINEN, max(1, s))
        # the silver edge of the opening, down the front
        if f < 0.72 and w > 2:
            body.px(rnd(c + w * 0.12), y, BRASS, 4 if f < 0.4 else 3)
    # the end of the tail curls up behind her
    tx, ty = cl(hem), hem
    capsule(body, [(tx, ty - 1), (tx - 2.5 * curl - 1, ty), (tx - 4.5 * curl - 1, ty - 3)], 1.5, 0.9, LINEN, lo=2, hi=4)
    # stars sewn into it
    for k in range(26):
        yy = top + 6 + hsh(k, 3) % int(span - 8)
        f = (yy - top) / span
        xx = rnd(cl(yy) + ((hsh(k, 5) % 100) / 50.0 - 1.0) * hw(yy) * 0.8)
        g = body.get(xx, yy)
        if g and g[0] == LINEN and g[1] >= 2:
            body.px(xx, yy, BRASS, 5 if k % 3 == 0 else 3)
    body.outline()
    b.blit(body)
    # the cowl: a collar standing up behind the neck, two points
    cw = Buf(FW, FH)
    for y in range(top - 5, top + 8):
        f = (y - (top - 5)) / 13.0
        w = 2.5 + 6.5 * f ** 0.7
        c = shx + 0.5 + (1 - f) * lean * 0.5
        for x in range(rnd(c - w), rnd(c + w) + 1):
            t = (x - c) / w
            if y < top - 1 and abs(t) < 0.45 - f * 0.2:
                continue                            # the notch the neck sits in
            if y > top + 5 and (x + y) % 3 == 0 and abs(t) > 0.3:
                continue                            # a ragged edge
            s = 4 if t < -0.4 else 3 if t < 0.3 else 2
            cw.px(x, y, MANTLE, s)
    cw.px(rnd(shx) + 1, top + 2, BRASS, 5)
    cw.px(rnd(shx) + 1, top + 3, BRASS, 3)
    cw.outline()
    b.blit(cw)
    if p['moon']:
        crescent(b, hx, hy, face=p['nod'], star=p['star'], blaze=p['blaze'], crack=p['crack'])
    if bk == 'open':
        book_open(b, bx, by, pw=p['pw'], ph=p['ph'], vee=p['vee'], flutter=p['flutter'], glow=p['glow'])
    elif bk == 'closed':
        book_closed(b, bx, by, w=10, h=15, emblem='moon')
    elif bk == 'drop':
        book_closed(b, bx, by, w=10, h=15, emblem='moon', lean=p['vee'])
    if sink < 22:
        el = ((rsh[0] + rh[0]) / 2 + 3, (rsh[1] + rh[1]) / 2 + (3 if rh[1] > rsh[1] else -2))
        sleeve(b, rsh, el, rh, droop=p.get('droop', 11), r0=2.6, r1=3.0, db=7.0)
    if p['moonfall'] is not None:
        fx, fy, cr, ang = p['moonfall']
        crescent(b, CX + fx, fy + YO, face=ang, star=0, crack=cr, dark=1)
    if p['extra']:
        p['extra'](b, p)
    return b


def dusk_frame(anim, i):
    p = dusk_pose()
    fl = [0, 1, 1, 0]
    if anim == 'sleep':
        p.update(bob=[1, 2][i], nod=0.75, head=(0, 3), star=0, bk=(10, 45), tail=i * 0.9, lean=4)
    elif anim == 'wake':
        p.update(bob=[1, 0, 0][i], nod=[0.6, 0.3, 0.0][i], head=(0, [2, 1, 0][i]), star=[0, 1, 2][i], bk=(10, [45, 44, 44][i]), tail=i * 0.9,
                 lean=[4, 3.5, 3][i])
    elif anim == 'idle':
        p.update(bob=fl[i], tail=i * math.tau / 4, star=[1, 2, 1, 1][i], bk=(11, 44 + [0, 0, 1, 1][i]), flutter=[0, 0, -2, 0][i],
                 lh=[(3, 40), (4, 39), (4, 38), (3, 39)][i])
    elif anim == 'dim':
        p.update(bob=[1, 2, 2, 1][i], lean=4.5, nod=0.85, head=(-1, 4), star=0, book='closed', bk=(-5, 40), tail=i * math.tau / 4 * 0.6, curl=1.2,
                 rh=(8, 49), lh=(-1, 48), droop=9)
    elif anim == 'turn_on':
        p.update(bob=[1, 0, 0][i], lean=[4.5, 3.5, 3][i], nod=[0.6, 0.2, -0.1][i], head=([-1, 0, 0][i], [3, 1, 0][i]), star=[0, 1, 2][i],
                 book=['closed', 'open', 'open'][i], bk=[(1, 37), (10, 45), (11, 44)][i], vee=[0, 4, 2][i], tail=i, flare=[0, 0.4, 0.7][i])
    elif anim == 'turn_off':
        p.update(bob=[0, 1, 1][i], lean=[3, 4, 4.5][i], nod=[0.2, 0.6, 0.85][i], head=([0, -1, -1][i], [1, 3, 4][i]), star=[1, 0, 0][i],
                 book=['open', 'closed', 'closed'][i], bk=[(10, 45), (1, 38), (1, 37)][i], vee=[4, 0, 0][i], tail=-i, curl=[1, 1.1, 1.2][i])
    elif anim == 'cast':
        # the crescents: the free arm drawn back across her, then flung out and down
        p.update(bob=[0, -1, 0][i], lean=[2, 3, 5][i], nod=[-0.2, 0, 0.3][i], book='closed', bk=[(-7, 39), (-8, 38), (-7, 39)][i],
                 lh=[(-2, 46), (-3, 45), (-2, 46)][i], rh=[(-2, 30), (14, 24), (21, 40)][i], star=2, tail=1 + i, flare=[0.2, 0.5, 0.8][i])

        def ex(b, q, i=i):
            if i == 0:
                return
            # the sweep of the hand, a sliver of moon
            c = (CX + 4, 36 + YO + q['bob'])
            a0, a1 = (-1.9, -0.9) if i == 1 else (-1.0, 0.25)
            for k in range(14):
                a = a0 + (a1 - a0) * k / 13.0
                r = 19 + (1 if 3 < k < 10 else 0)
                b.px(c[0] + math.cos(a) * r, c[1] + math.sin(a) * r, MOON, 5 if 2 < k < 11 else 3)
                if 4 < k < 9:
                    b.px(c[0] + math.cos(a) * (r - 1), c[1] + math.sin(a) * (r - 1), MOON, 4)
        p['extra'] = ex
    elif anim == 'call':
        # the well: she bends over the floor and lets the dark fall out of her sleeve
        p.update(bob=[0, 1, 2][i], lean=[4, 6, 7][i], nod=[0.5, 0.9, 1.15][i], head=([0, 1, 1][i], [1, 3, 5][i]), book='closed',
                 bk=[(-6, 39), (-6, 40), (-5, 41)][i], lh=[(-1, 47), (-1, 48), (0, 49)][i], rh=[(13, 42), (16, 49), (17, 55)][i], star=1,
                 tail=i * 0.8, curl=[1, 1.2, 1.4][i])

        def ex(b, q, i=i):
            x, y = CX + [13, 16, 17][i] + 1, [42, 49, 55][i] + YO + q['bob'] + 5
            for k in range(1 + i * 2):
                b.px(x + (k % 2), y + k * 2 + 1, LINING, 3 if k % 2 else 4)
            if i == 2:
                b.hline(x - 3, x + 4, FH - 6, LINING, 2)
                b.hline(x - 1, x + 2, FH - 7, LINING, 3)
                b.px(x, FH - 7, PORTAL, 5)
        p['extra'] = ex
    elif anim == 'loose':
        p.update(bob=[0, 0][i], lean=[1, 2][i], nod=[-0.3, -0.1][i], book='closed', bk=(-7, 39), lh=(-2, 46), rh=[(13, 45), (10, 47)][i],
                 star=1, tail=4 + i, flare=[0.7, 0.3][i])
    elif anim == 'big':
        # midnight: the book overhead, the horns thrown back, the tail whipping
        p.update(bob=[-3, -4, -3, -4][i], lean=1, nod=-0.45, head=(0, 3), book='high', bk=(3, 15), vee=[3, 4, 3, 4][i], glow=1,
                 flutter=[2, -2, 2, -2][i], star=2, blaze=1, tail=i * 1.6, curl=[0.4, 0.2, 0.4, 0.6][i], flare=[0.9, 1.2, 0.9, 1.2][i])
    elif anim == 'page':
        p.update(bob=[0, -1, 0][i], lean=[3, 5, 4][i], bk=[(11, 44), (14, 41), (13, 42)][i], vee=[3, 5, 3][i], flutter=[3, -3, 2][i],
                 lh=[(3, 40), (2, 38), (3, 39)][i], star=1, tail=i)

        def ex(b, q, i=i):
            for k in range(i + 1):
                x, y = CX + 24 + k * 4 + i * 2, 36 + YO - k * 3 + q['bob'] + (k % 2) * 4
                b.rect(x, y, x + 2, y + 1, PAGE, 5)
                b.px(x + 3, y + 1, PAGE, 3)
                b.px(x - 1, y, PAGE, 3)
        p['extra'] = ex
    elif anim == 'hit':
        p.update(bob=1, lean=0, nod=-0.5, head=(-2, 1), star=0, book='closed', bk=(-1, 38), tail=2.0, flare=0.5, curl=0.5)
    elif anim == 'stun':
        p.update(bob=[2, 3][i], lean=5, nod=[1.1, 1.3][i], head=([0, 1][i], [5, 6][i]), star=0, book='drop', bk=([9, 10][i], 50),
                 vee=[3, -3][i], rh=([12, 13][i], 49), lh=([-4, -5][i], 52), tail=i * 2.0, curl=1.3)
    elif anim == 'death':
        s = [0, 8, 18, 28, 34][i]
        p.update(bob=[1, 2, 2, 2, 2][i], sink=s, lean=[3, 2, 1, 0, 0][i], nod=[0.9, 1.3, 0, 0, 0][i], head=([0, 1, 0, 0, 0][i], [3, 6, 0, 0, 0][i]),
                 star=0, book='drop', bk=[(9, 49), (11, 53), (12, 57), (13, 59), (13, 59)][i], vee=[2, 4, 7, 9, 9][i], rh=(12, 50), lh=(-4, 54),
                 tail=i * 0.7, curl=[1.2, 1.0, 0.7, 0.4, 0.3][i], flare=[0.3, 0.8, 1.2, 1.5, 1.6][i], crack=[1, 1, 0, 0, 0][i], moon=i < 2,
                 moonfall=[None, None, (-4, 48, 2, 1.2), (-8, 61, 2, -1.2), (-9, 64, 3, -1.45)][i])
    return dusk_draw(p)


# --------------------------------------------------------------- the hall

HALL = build_palette({
    WOOD: '#6f4b36',       # walnut cases
    STONE: '#a79d8a',
    BRASS: '#d9a93c',
    STEEL: '#aeb7cc',
    LINEN: '#e8dfc6',      # paper
    RED: '#a6453c', GREEN: '#4f7a5c', BLUE: '#4b6096', DARK: '#3b3446', LEATHER: '#8b5337',
    VOID: '#6b509a', DENIM: '#3d4189', KHAKI: '#b89b62', MOON: '#e4e8f6', EMBER: '#f39a2e',
})
DAY_T = build_palette({STONE: '#b3a07c', BRASS: '#c9993a'})
NIGHT_T = build_palette({STONE: '#414462', BRASS: '#8f98b4', STEEL: '#8f98b4'})
DARK_T = build_palette({STONE: '#5a5560'})


def flag_tile(q, v, salt):
    """A quarter of a 32 px flagstone: q = 0 top-left, 1 top-right, 2 bottom-left, 3 bottom-right."""
    b = Buf(16, 16)
    b.rect(0, 0, 15, 15, STONE, 3)
    for k in range(9 + v * 4):
        x, y = hsh(k, salt + q * 7 + v * 31) % 16, hsh(k, salt + 99 + q * 5 + v * 17) % 16
        b.px(x, y, STONE, 2 if k % 3 else 4)
    if q in (0, 1):
        b.hline(0, 15, 0, STONE, 1)
        b.hline(0, 15, 1, STONE, 4)
    if q in (0, 2):
        b.vline(0, 0, 15, STONE, 1)
        b.vline(1, 1 if q == 0 else 0, 15, STONE, 4)
    if q == 0:
        b.px(1, 1, STONE, 4)
    if v == 1:
        # a hairline crack
        x, y = 4 + salt % 5, 3
        for i in range(9):
            b.px(x, y, STONE, 1)
            y += 1
            x += (hsh(i, salt + q) % 3) - 1
    return b


def meridian_tile(side, par):
    """The brass strip the hall is divided by: `side` -1 = the day tile (strip on its right edge)."""
    b = flag_tile(1 if par == 0 else 3, 0, 5 + par) if side < 0 else flag_tile(0 if par == 0 else 2, 0, 9 + par)
    xs = (13, 14, 15) if side < 0 else (0, 1, 2)
    for y in range(16):
        for k, x in enumerate(xs):
            edge = (k == 0 and side < 0) or (k == 2 and side > 0)
            b.px(x, y, BRASS, 2 if edge else 4 if (k == 1) else 3)
        if y in (7, 8):
            # a degree mark
            for x in ((10, 11, 12) if side < 0 else (3, 4, 5)):
                b.px(x, y, BRASS, 3 if y == 7 else 2)
    inner = 15 if side < 0 else 0
    b.vline(inner, 0, 15, BRASS, 1)
    return b


def ring_quadrant(qx, qy, ramp):
    """A quarter of what is painted on the floor round the dial: the track
    the two of them keep to, its hour marks, and the small ring inside it."""
    N = 124
    b = Buf(N, N)
    ox = N if qx < 0 else 0
    oy = N if qy < 0 else 0
    for j in range(N):
        for i in range(N):
            dx, dy = i - ox + 0.5, j - oy + 0.5
            d = math.hypot(dx, dy)
            a = math.degrees(math.atan2(dy, dx)) % 360.0
            worn = hsh(i * 131 + j * 7, 3) % 9 == 0
            s = None
            if abs(d - 110) < 1.3:
                s = 2
            elif abs(d - 114) < 0.6 and int(a / 3) % 2 == 0:
                s = 3
            elif abs(d - 44) < 0.8:
                s = 2
            else:
                near15 = min(a % 15.0, 15.0 - a % 15.0)
                near30 = min(a % 30.0, 30.0 - a % 30.0)
                arc = math.radians(near15) * d
                arc30 = math.radians(near30) * d
                if 100 < d < 109 and arc30 < 1.0:
                    s = 2
                elif 104 < d < 109 and arc < 0.7:
                    s = 3
                elif 46 < d < 52 and arc30 < 0.8:
                    s = 3
                elif abs(d - 121) < 2.2 and arc30 < 2.2 and (abs(d - 121) + arc30) < 2.6:
                    s = 2                           # a lozenge outside each hour
            if s is not None and not worn:
                b.px(i, j, ramp, s)
    return b, (ox, oy)


def floor_sun():
    b = Buf(72, 72)
    c = 36
    for j in range(72):
        for i in range(72):
            dx, dy = i - c + 0.5, j - c + 0.5
            d = math.hypot(dx, dy)
            a = math.atan2(dy, dx)
            worn = hsh(i * 17 + j * 191, 11) % 8 == 0
            s = None
            if d < 13:
                s = 3 if d < 11 else 2
                if d < 11 and dx + dy < -6:
                    s = 4
            elif d < 15.5:
                s = None
            else:
                k = (a % (math.tau / 12)) / (math.tau / 12)
                wedge = abs(k - 0.5) * 2          # 0 on a ray's axis
                long = int((a % math.tau) / (math.tau / 12)) % 2 == 0
                L = 33 if long else 26
                if d < L and wedge < (1.0 - (d - 15) / (L - 15.0)) * 0.62:
                    s = 2 if wedge > 0.25 else 3
            if s is not None and not worn:
                b.px(i, j, BRASS, s)
    # the face, as on the title page of an almanac
    for (x, y) in ((31, 33), (32, 33), (39, 33), (40, 33), (35, 36), (35, 37), (32, 41), (33, 42), (34, 42), (35, 42), (36, 42), (37, 42), (38, 41)):
        b.px(x, y, BRASS, 1)
    return b


def floor_moon():
    b = Buf(72, 72)
    c = 36
    for j in range(72):
        for i in range(72):
            dx, dy = i - c + 0.5, j - c + 0.5
            d = math.hypot(dx, dy)
            d2 = math.hypot(dx - 9, dy + 3)
            worn = hsh(i * 17 + j * 191, 13) % 8 == 0
            if d < 22 and d2 > 19 and not worn:
                b.px(i, j, STEEL, 3 if d < 20 else 2)
                if d < 20 and dx + dy < -14:
                    b.px(i, j, STEEL, 4)
    for k, (x, y, big) in enumerate(((48, 22, 1), (56, 40, 0), (46, 52, 1), (60, 26, 0), (52, 34, 0), (40, 60, 0), (58, 54, 0))):
        b.px(x, y, STEEL, 4)
        if big:
            for (dx, dy) in ((0, -1), (0, 1), (-1, 0), (1, 0), (0, -2), (0, 2), (-2, 0), (2, 0)):
                b.px(x + dx, y + dy, STEEL, 3)
    b.px(47, 30, PORTAL, 4)
    return b


def dais():
    """The round stone the dial stands on, flat on the floor: twelve sockets for the hours."""
    N = 72
    b = Buf(N, N)
    c = N / 2.0
    for j in range(N):
        for i in range(N):
            dx, dy = i - c + 0.5, j - c + 0.5
            d = math.hypot(dx, dy)
            if d > 33:
                continue
            s = 3
            if d > 31.5:
                s = 1
            elif d > 29:
                s = 4 if dx + dy < 0 else 2
            elif abs(d - 19) < 0.8:
                s = 2
            elif d < 19 and (hsh(i * 3 + j * 57, 5) % 11 == 0):
                s = 2
            elif d >= 19 and hsh(i * 13 + j * 7, 2) % 13 == 0:
                s = 4
            b.px(i, j, STONE, s)
            if 19.8 < d < 29 and abs(dx) < 0.9:
                b.px(i, j, BRASS, 2)
    for k in range(12):
        a = -math.pi / 2 + k * math.tau / 12
        x, y = rnd(c + math.cos(a) * 24.5 - 0.5), rnd(c + math.sin(a) * 24.5 - 0.5)
        b.rect(x - 1, y - 1, x + 1, y + 1, INK, 2)
        b.px(x - 1, y - 1, STONE, 1)
        b.px(x + 1, y + 1, STONE, 4)
    return b


def orrery(k, wreck=False):
    """The dial: a stone drum, a plate that is half day and half night, and
    over it two rings with a sun and a moon that are never on the same side.
    Frame k: the sun stands at 90 + 45k degrees (0 = the sun in front: day)."""
    W, H = 48, 60
    cx, base = 24, 55
    b = Buf(W, H)
    # the drum
    dr = Buf(W, H)
    for y in range(base - 12, base + 1):
        for x in range(cx - 13, cx + 14):
            t = (x - cx) / 13.0
            ed = math.sqrt(max(0.0, 1 - t * t)) * 4.0
            if y > base - 4 + ed or y < base - 12 - ed + 4:
                continue
            s = 4 if t < -0.5 else 3 if t < 0.3 else 2
            if y == base - 5 or y == base - 4:
                s = max(1, s - 1)                  # a groove
            dr.px(x, y, STONE, s)
    # its top, and the plate set into it
    for y in range(base - 18, base - 7):
        for x in range(cx - 14, cx + 15):
            dx, dy = (x - cx) / 14.0, (y - (base - 13)) / 5.0
            d = dx * dx + dy * dy
            if d > 1:
                continue
            if d > 0.72:
                dr.px(x, y, STONE, 5 if dy < 0 else 4)
            else:
                day = x < cx
                dr.px(x, y, BRASS if day else DENIM, 4 if (d < 0.3) else 3)
                if abs(x - cx) < 1:
                    dr.px(x, y, INK, 2)
    for kk in range(6):
        a = kk * math.tau / 12 + 0.26
        for sgn in (-1, 1):
            x, y = rnd(cx + sgn * math.cos(a) * 9), rnd(base - 13 + math.sin(a) * 3.2 * (1 if kk % 2 else -1))
            dr.px(x, y, INK, 2)
    dr.outline()
    b.blit(dr)
    rc = (cx, base - 31)
    R = 13.0
    th = math.radians(90 + 45 * k)
    sun = (rc[0] + math.cos(th) * R, rc[1] + math.sin(th) * 4.2)
    moon = (rc[0] - math.cos(th) * R, rc[1] - math.sin(th) * 4.2)

    def ball(at, ramp, r):
        o = Buf(W, H)
        capsule(o, [at], r, r, ramp, lo=2, hi=5)
        if ramp == BRASS:
            for kk in range(4):
                a = kk * math.tau / 4 + 0.78
                o.px(at[0] + math.cos(a) * (r + 1.2), at[1] + math.sin(a) * (r + 1.2), BRASS, 5)
        else:
            o.px(at[0] + 1, at[1] - 1, STEEL, 2)
        o.outline()
        b.blit(o)

    def ring(front):
        o = Buf(W, H)
        for i in range(140):
            a = i / 140.0 * math.tau
            if (math.sin(a) > 0) != front:
                continue
            x, y = rc[0] + math.cos(a) * R, rc[1] + math.sin(a) * 4.2
            o.px(x, y, BRASS, 4 if math.cos(a) < 0.2 else 3)
            if front:
                o.px(x, y + 1, BRASS, 2)
        o.outline()
        b.blit(o)

    # what is behind the post first
    ring(False)
    if math.sin(th) <= 0:
        ball(sun, BRASS, 3.4)
    else:
        ball(moon, STEEL, 2.9)
    # the post and the upright ring
    po = Buf(W, H)
    po.rect(cx - 1, base - 44, cx, base - 15, BRASS, 3)
    po.vline(cx - 1, base - 44, base - 15, BRASS, 4)
    for i in range(160):
        a = i / 160.0 * math.tau
        x, y = rc[0] + math.cos(a) * 5.0, rc[1] + math.sin(a) * R
        po.px(x, y, BRASS, 4 if (math.cos(a) < 0 or math.sin(a) < -0.5) else 2)
    po.rect(cx - 2, base - 17, cx + 1, base - 15, BRASS, 2)
    po.rect(cx - 3, base - 15, cx + 2, base - 14, BRASS, 3)
    # the finial: a splinter of rootglass
    po.px(cx - 1, base - 46, PORTAL, 5)
    po.px(cx, base - 46, PORTAL, 3)
    po.px(cx - 1, base - 47, PORTAL, 4)
    po.px(cx - 1, base - 45, BRASS, 5)
    po.outline()
    b.blit(po)
    ring(True)
    if math.sin(th) > 0:
        ball(sun, BRASS, 3.4)
    else:
        ball(moon, STEEL, 2.9)
    return b


def bookcase(kind):
    """A walnut case, taller than the readers, seen from the front."""
    W, H = 48, 66
    b = Buf(W, H)
    b.rect(1, 6, W - 2, H - 3, WOOD, 2)
    b.rect(3, 9, W - 4, H - 7, INK, 2)                       # the dark inside
    # cornice and plinth
    b.rect(0, 3, W - 1, 6, WOOD, 3)
    b.hline(0, W - 1, 3, WOOD, 4)
    b.rect(2, 1, W - 3, 2, WOOD, 3)
    b.hline(2, W - 3, 1, WOOD, 5)
    b.rect(0, H - 6, W - 1, H - 3, WOOD, 3)
    b.hline(0, W - 1, H - 6, WOOD, 4)
    b.vline(1, 7, H - 7, WOOD, 4)
    b.vline(2, 7, H - 7, WOOD, 3)
    b.vline(W - 2, 7, H - 7, WOOD, 1)
    b.vline(W - 3, 7, H - 7, WOOD, 2)
    cols = (RED, BLUE, GREEN, LEATHER, DARK, KHAKI, VOID, LINEN)
    for row in range(4):
        y1 = 21 + row * 13
        b.hline(3, W - 4, y1 + 1, WOOD, 4)
        b.hline(3, W - 4, y1 + 2, WOOD, 2)
        x = 4
        n = 0
        while x < W - 5:
            hh = hsh(row * 37 + n * 11 + kind * 101, 7)
            w = 2 + hh % 3
            h_ = 7 + (hh >> 3) % 5
            ramp = cols[(hh >> 6) % len(cols)]
            gap = (kind == 2 and (hh >> 9) % 3 == 0) or (hh >> 9) % 9 == 0
            if x + w > W - 4:
                break
            if not gap:
                lean = (hh >> 11) % 11 == 0
                for i in range(w):
                    for j in range(h_):
                        s = 3 if i > 0 else 4
                        if i == w - 1 and w > 2:
                            s = 2
                        b.px(x + i + (1 if lean and j < h_ // 2 else 0), y1 - j, ramp, s)
                # a band of gilt on the spine
                if w >= 3 and (hh >> 4) % 2 == 0:
                    b.hline(x, x + w - 1, y1 - h_ + 2, BRASS, 4)
                elif (hh >> 4) % 3 == 0:
                    b.px(x + w // 2, y1 - h_ // 2, BRASS, 5 if kind == 0 else 3)
            elif (hh >> 12) % 2 == 0 and x + 6 < W - 4:
                # a few lying flat instead
                b.rect(x, y1 - 1, x + 5, y1, cols[(hh >> 5) % len(cols)], 3)
                b.rect(x + 1, y1 - 3, x + 5, y1 - 2, cols[(hh >> 7) % len(cols)], 3)
                b.hline(x, x + 5, y1 - 1, LINEN, 3)
                w = 6
            x += w + (1 if (hh >> 2) % 5 == 0 else 0)
            n += 1
    if kind == 1:
        # a ladder left against it
        for y in range(10, H - 2):
            xl = 30 + (H - 2 - y) // 9
            b.px(xl, y, KHAKI, 4)
            b.px(xl + 1, y, KHAKI, 2)
            b.px(xl + 9, y, KHAKI, 4)
            b.px(xl + 10, y, KHAKI, 2)
            if y % 7 == 3:
                b.hline(xl + 2, xl + 8, y, KHAKI, 3)
                b.hline(xl + 2, xl + 8, y + 1, INK, 2)
    b.outline()
    return b


def window_piece():
    """The great window of the hall: one light shows morning, the other night."""
    W, H = 64, 70
    b = Buf(W, H)
    for y in range(H - 2):
        for x in range(W):
            t = (x - 31.5) / 30.0
            arch = 6 + 18 * (1 - math.sqrt(max(0.0, 1 - t * t)))
            if y < arch or abs(t) > 1:
                continue
            frame = y < arch + 3 or abs(t) > 0.9 or abs(x - 31.5) < 2 or y > H - 7
            if frame:
                b.px(x, y, STONE, 4 if (x < 31 and abs(t) > 0.9) or y < arch + 1.5 else 2 if abs(t) > 0.9 else 3)
            elif x < 31:
                f = (y - 10) / float(H - 16)
                b.px(x, y, EMBER if f > 0.72 else BRASS, 4 if f > 0.55 else 3 if f > 0.3 else 2)
                if (x - 16) ** 2 + (y - 50) ** 2 < 60:
                    b.px(x, y, BRASS, 5)
            else:
                b.px(x, y, DENIM, 2 if (x + y) % 9 else 3)
                if (x - 46) ** 2 + (y - 30) ** 2 < 40 and (x - 49) ** 2 + (y - 28) ** 2 > 34:
                    b.px(x, y, MOON, 4)
                elif hsh(x * 7 + y * 131, 4) % 37 == 0:
                    b.px(x, y, MOON, 4)
            # leading
            if not frame and (y % 14 == 3 or (x % 15 == 7)):
                b.px(x, y, INK, 3)
    b.outline()
    return b


def book_pile(kind):
    W, H = 32, 30
    b = Buf(W, H)
    cols = (RED, BLUE, GREEN, LEATHER, DARK, VOID, KHAKI)
    stacks = ((3, 7, 0), (15, 5, 3)) if kind == 0 else ((2, 4, 5), (13, 8, 1), (24, 2, 4))
    for (x0, n, salt) in stacks:
        y = H - 4
        for k in range(n):
            hh = hsh(k * 13 + salt * 7 + kind * 3, 21)
            w = 9 + hh % 4 if kind == 0 else 7 + hh % 3
            dx = (hh >> 3) % 3 - 1
            ramp = cols[(hh >> 5) % len(cols)]
            b.rect(x0 + dx, y - 2, x0 + dx + w, y, ramp, 3)
            b.hline(x0 + dx, x0 + dx + w, y - 2, ramp, 4)
            b.hline(x0 + dx + 1, x0 + dx + w, y, ramp, 2)
            b.vline(x0 + dx + w, y - 1, y - 1, LINEN, 3)
            b.px(x0 + dx + w, y - 1, LINEN, 4)
            if (hh >> 8) % 2:
                b.px(x0 + dx + 2, y - 1, BRASS, 4)
            y -= 3
        if kind == 0 and salt == 0:
            # one left open on top
            b.rect(x0, y - 1, x0 + 11, y, LINEN, 4)
            b.px(x0 + 5, y - 1, LINEN, 2)
            b.px(x0 + 6, y, LINEN, 2)
            b.hline(x0 + 1, x0 + 3, y - 1, LINEN, 3)
            b.hline(x0 + 8, x0 + 10, y, LINEN, 3)
    b.outline()
    return b


def lectern():
    W, H = 24, 36
    b = Buf(W, H)
    b.rect(10, 14, 13, H - 6, WOOD, 3)
    b.vline(10, 14, H - 6, WOOD, 4)
    b.vline(13, 14, H - 6, WOOD, 2)
    b.rect(5, H - 6, 18, H - 4, WOOD, 3)
    b.hline(5, 18, H - 6, WOOD, 4)
    b.rect(8, H - 8, 15, H - 7, WOOD, 2)
    # the sloped desk and the book on it
    for i in range(18):
        y = 12 - i // 4
        b.vline(3 + i, y, y + 3, WOOD, 3 if i < 14 else 2)
        b.px(3 + i, y, WOOD, 5)
    for i in range(14):
        y = 9 - i // 4
        b.vline(5 + i, y - 3, y + 1, LINEN, 4 if i < 7 else 3)
        if i == 7:
            b.vline(5 + i, y - 3, y + 1, LINEN, 2)
        elif i % 2 == 0 and i not in (0, 13):
            b.px(5 + i, y - 1, LINEN, 2)
    b.px(6, 7, RED, 3)
    b.outline()
    return b


def candle(i):
    W, H = 16, 42
    b = Buf(W, H)
    b.rect(7, 12, 8, H - 6, BRASS, 3)
    b.vline(7, 12, H - 6, BRASS, 4)
    b.rect(4, H - 6, 11, H - 4, BRASS, 3)
    b.hline(4, 11, H - 6, BRASS, 5)
    b.hline(5, 11, H - 4, BRASS, 2)
    b.rect(5, 22, 10, 23, BRASS, 4)
    b.rect(4, 10, 11, 12, BRASS, 3)
    b.hline(4, 11, 10, BRASS, 5)
    b.rect(6, 5, 9, 10, LINEN, 4)
    b.vline(9, 5, 10, LINEN, 2)
    b.px(6, 6, LINEN, 5)
    b.px(5, 9, LINEN, 3)                                   # a run of wax
    b.outline()
    fx = 7 + (i % 2)
    b.px(7, 4, INK, 0)
    b.rect(fx, 1, fx + 1, 3, EMBER, 5)
    b.px(fx + (i % 2), 0, EMBER, 4)
    b.px(7, 3, EYEWHITE, 5)
    return b


def globe():
    """A star globe in its stand."""
    W, H = 28, 40
    b = Buf(W, H)
    st = Buf(W, H)
    for (x0, x1) in ((6, 8), (19, 21)):
        st.rect(x0, 22, x1, H - 5, WOOD, 3)
        st.vline(x0, 22, H - 5, WOOD, 4)
    st.rect(4, H - 5, 23, H - 4, WOOD, 3)
    st.rect(5, 26, 22, 27, WOOD, 2)
    st.outline()
    b.blit(st)
    g = Buf(W, H)
    capsule(g, [(14, 15)], 11, 11, DENIM, lo=1, hi=5)
    for k in range(18):
        x, y = 5 + hsh(k, 41) % 18, 6 + hsh(k, 43) % 18
        if g.filled(x, y):
            g.px(x, y, MOON, 4 if k % 3 else 5)
    for i in range(60):
        a = i / 60.0 * math.tau
        x, y = 14 + math.cos(a) * 11.6, 15 + math.sin(a) * 3.6
        if math.sin(a) > -0.1:
            g.px(x, y, BRASS, 4 if math.cos(a) < 0 else 3)
    g.outline()
    b.blit(g)
    return b


def loose_leaf(kind):
    b = Buf(12, 10)
    if kind == 0:
        b.rect(2, 2, 8, 6, LINEN, 4)
        b.hline(3, 9, 7, LINEN, 3)
        b.hline(3, 6, 4, LINEN, 2)
        b.px(3, 3, RED, 3)
    else:
        b.rect(1, 3, 9, 7, LINEN, 3)
        b.hline(2, 10, 2, LINEN, 4)
        b.hline(3, 7, 5, LINEN, 2)
        b.hline(3, 5, 6, LINEN, 2)
    b.outline()
    return b


# --------------------------------------------------------------- what they throw

def page_frame(i):
    """A leaf torn from a book, turning over as it flies."""
    b = Buf(14, 14)
    w = [5, 3, 1, 3][i]
    tilt = [1, 2, 0, -2][i]
    for x in range(-w, w + 1):
        y0 = 3 + rnd(tilt * x / float(max(1, w)))
        for y in range(y0, y0 + 7):
            s = 5 if x < 0 else 4
            if i == 2:
                s = 3
            b.px(7 + x, y, PAGE, s)
        if abs(x) < w and x % 2 == 0 and w > 1:
            b.px(7 + x, y0 + 2, PAGE, 2)
            b.px(7 + x, y0 + 4, PAGE, 2)
    b.outline()
    return b


def crescent_shot(i):
    """A sliver of moon, flying horns first (to the right)."""
    N = 18
    b = Buf(N, N)
    c = N / 2.0
    for y in range(N):
        for x in range(N):
            dx, dy = x - c + 0.5 + 2, y - c + 0.5
            d = math.hypot(dx, dy)
            d2 = math.hypot(dx - 4.6, dy)
            if d < 7.2 and d2 > 6.1:
                s = 5 if dx < -3 and abs(dy) < 4 else 4
                if d2 < 6.9:
                    s = 3
                b.px(x, y, MOON, s)
    if i == 1:
        b.px(3, 9, PORTAL, 5)
    b.outline(ramp_override=LINEN)
    return b


def ray_shot(i):
    """A splinter of daylight, point first."""
    b = Buf(16, 9)
    for x in range(2, 14):
        hw_ = 0 if x > 11 else 1 if x > 7 or x < 4 else 2
        for y in range(4 - hw_, 4 + hw_ + 1):
            b.px(x, y, BRASS, 5 if abs(y - 4) < max(1, hw_) else 4)
    b.hline(5, 11, 4, EYEWHITE, 5)
    if i == 1:
        b.px(1, 4, BRASS, 4)
        b.px(0, 4, BRASS, 3)
    b.outline(ramp_override=EMBER)
    return b


def well_frame(i):
    """Dusk's well, flat on the floor: night running down a drain."""
    N = 64
    b = Buf(N, N)
    c = N / 2.0
    for y in range(N):
        for x in range(N):
            dx, dy = x - c + 0.5, y - c + 0.5
            d = math.hypot(dx, dy)
            if d > 30:
                continue
            a = math.atan2(dy, dx)
            sp = math.sin(a * 3 + d * 0.34 - i * math.tau / 4)
            if d < 5:
                b.px(x, y, INK, 0)
            elif d < 8:
                b.px(x, y, PORTAL, 4 if sp > 0 else 3)
            elif sp > 0.55 and d < 28:
                b.px(x, y, LINING, 4 if sp > 0.85 else 3)
            elif sp > -0.2 and d < 29 - (hsh(x * 7 + y * 3, 9) % 3):
                b.px(x, y, DARK, 2 if d > 20 else 1)
            elif d < 24:
                b.px(x, y, INK, 1)
    return b


def remains():
    """Two books closed on the same page, one on the other, and what the readers wore."""
    W, H = 64, 40
    b = Buf(W, H)
    # the two robes, emptied onto the floor
    cl_ = Buf(W, H)
    for x in range(4, 34):
        t = (x - 19) / 15.0
        top = H - 9 + rnd(3 * t * t) - (2 if 12 < x < 24 else 0)
        for y in range(top, H - 4):
            cl_.px(x, y, LINEN, 4 if y == top else 3 if x < 22 else 2)
        cl_.px(x, H - 4, BRASS, 3 if x % 3 else 4)
    cl_.outline()
    b.blit(cl_)
    nb = Buf(W, H)
    for x in range(30, 60):
        t = (x - 45) / 15.0
        top = H - 9 + rnd(3 * t * t) - (2 if 40 < x < 50 else 0)
        for y in range(top, H - 3):
            nb.px(x, y, DENIM, 4 if y == top else 3 if x < 48 else 2)
            if hsh(x * 5 + y * 11, 8) % 14 == 0:
                nb.px(x, y, STEEL, 5)
    capsule(nb, [(58, H - 5), (61, H - 6), (62, H - 9)], 1.6, 0.9, DENIM, lo=2, hi=4)
    nb.outline()
    b.blit(nb)
    # the books: Dusk's lying on Dawn's, corners together
    bk = Buf(W, H)
    for (x0, y0, w, ramp, em) in ((20, H - 16, 24, LEATHER, 0), (22, H - 21, 22, DARK, 1)):
        bk.rect(x0, y0, x0 + w, y0 + 4, ramp, 3)
        bk.hline(x0, x0 + w, y0, ramp, 4)
        bk.hline(x0 + 1, x0 + w, y0 + 4, ramp, 2)
        bk.rect(x0 + 1, y0 + 1, x0 + w - 1, y0 + 3, ramp, 3)
        bk.vline(x0 + w, y0 + 1, y0 + 3, LINEN, 3)
        bk.vline(x0 + w - 1, y0 + 1, y0 + 3, LINEN, 4)
        bk.px(x0, y0, BRASS, 5)
        bk.px(x0 + w - 2, y0, BRASS, 4)
        bk.rect(x0 + w // 2 - 1, y0 + 1, x0 + w // 2 + 1, y0 + 2, BRASS if em == 0 else STEEL, 4)
    # one ribbon marks the same place in both
    bk.vline(31, H - 21, H - 10, RED, 3)
    bk.px(31, H - 9, RED, 2)
    bk.px(32, H - 9, RED, 3)
    bk.outline()
    b.blit(bk)
    # the disc, leaning on the pile, cracked; the crescent on its back
    sun_disc(b, 12, H - 16, R=7, rays=0.2, spin=0.3, tilt=1.0, eyes=0, crack=2, dark=1)
    m = Buf(W, H)
    for y in range(H):
        for x in range(W):
            dx, dy = x - 50.5, y - (H - 17.5)
            d, d2 = math.hypot(dx, dy), math.hypot(dx - 1.5, dy + 5.0)
            if d < 8.2 and d2 > 7.2:
                m.px(x, y, MOON, 4 if dx < -1 else 3 if dy < 6 else 2)
    m.px(50, H - 13, INK, 0)
    m.px(51, H - 12, INK, 0)
    m.outline()
    b.blit(m)
    return b


ANIMS = [('sleep', 2, 2, True), ('wake', 3, 7, False), ('idle', 4, 5, True), ('dim', 4, 4, True), ('turn_on', 3, 10, False),
         ('turn_off', 3, 10, False), ('cast', 3, 9, False), ('call', 3, 9, False), ('loose', 2, 8, False), ('big', 4, 9, True),
         ('page', 3, 10, False), ('hit', 1, 6, False), ('stun', 2, 5, True), ('death', 5, 6, False)]


def build(pack):
    pack.ground = 'threshold'

    def dawn(anim, i):
        return ghost(dawn_frame(anim, i).image(DAWN_PAL), -2, -1, 0.22)
    pack.boss('almanacs', dawn, ANIMS, FW, FH, (CX, GROUND))

    def dusk(anim, i):
        return ghost(dusk_frame(anim, i).image(DUSK_PAL), -2, -1, 0.22)
    pack.boss('almanacs_dusk', dusk, ANIMS, FW, FH, (CX, GROUND))

    # ---- the hall
    for q in range(4):
        for v in range(2):
            pack.tile('almanacs_day_%d%d' % (q, v), flag_tile(q, v, 3), pal=DAY_T)
            pack.tile('almanacs_night_%d%d' % (q, v), flag_tile(q, v, 17), pal=NIGHT_T)
        pack.tile('almanacs_dark_%d' % q, flag_tile(q, 0, 29), pal=DARK_T)
    for par in range(2):
        pack.tile('almanacs_mer_d%d' % par, meridian_tile(-1, par), pal=DAY_T)
        pack.tile('almanacs_mer_n%d' % par, meridian_tile(1, par), pal=NIGHT_T)
    for (name, qx, qy, ramp, pal) in (('almanacs_ring_dn', -1, -1, BRASS, DAY_T), ('almanacs_ring_ds', -1, 1, BRASS, DAY_T),
                                      ('almanacs_ring_nn', 1, -1, STEEL, NIGHT_T), ('almanacs_ring_ns', 1, 1, STEEL, NIGHT_T)):
        buf, origin = ring_quadrant(qx, qy, ramp)
        pack.prop(name, buf, origin, pal=pal)
    pack.prop('almanacs_sun', floor_sun(), (36, 36), pal=DAY_T)
    pack.prop('almanacs_moon', floor_moon(), (36, 36), pal=NIGHT_T)
    pack.prop('almanacs_dais', dais(), (36, 36), pal=HALL)
    pack.prop('almanacs_dial', [orrery(k) for k in range(8)], (24, 55), pal=HALL)
    for k in range(3):
        pack.prop('almanacs_shelf_%s' % 'abc'[k], bookcase(k), (24, 62), pal=HALL)
    pack.prop('almanacs_window', window_piece(), (32, 67), pal=HALL)
    pack.prop('almanacs_books_a', book_pile(0), (15, 26), pal=HALL)
    pack.prop('almanacs_books_b', book_pile(1), (16, 26), pal=HALL)
    pack.prop('almanacs_lectern', lectern(), (12, 32), pal=HALL)
    pack.prop('almanacs_candle', [candle(i) for i in range(4)], (8, 38), pal=HALL)
    pack.prop('almanacs_globe', globe(), (14, 36), pal=HALL)
    pack.prop('almanacs_leaf_a', loose_leaf(0), (6, 5), pal=HALL)
    pack.prop('almanacs_leaf_b', loose_leaf(1), (6, 5), pal=HALL)

    # ---- what they throw
    pack.prop('almanacs_page', [page_frame(i) for i in range(4)], (7, 7), pal=DAWN_PAL)
    pack.prop('almanacs_page_n', [page_frame(i) for i in range(4)], (7, 7), pal=DUSK_PAL)
    pack.prop('almanacs_crescent', [crescent_shot(i) for i in range(2)], (9, 9), pal=DUSK_PAL)
    pack.prop('almanacs_ray', [ray_shot(i) for i in range(2)], (8, 4), pal=DAWN_PAL)
    pack.prop('almanacs_well', [well_frame(i) for i in range(4)], (32, 32), pal=DUSK_PAL)
    pack.prop('almanacs_remains', remains(), (32, 34), pal=build_palette({
        LINEN: '#eadfbe', BRASS: '#e6b23c', DENIM: '#3d4189', STEEL: '#b4bdd4', LEATHER: '#8f4630', DARK: '#2b2e52', MOON: '#e4e8f6',
        RED: '#c8473f'}))
