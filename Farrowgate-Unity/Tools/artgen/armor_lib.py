"""Building blocks for worn armor (see armor_sets.py for the designs).

Armor is drawn onto the same posed skeleton as clothing, so one design is
written once and appears in every frame and view. The helpers here turn a
short description (where a glove starts, how a hem flares, an ASCII picture
of a helmet) into pixels on that skeleton.

Draw order inside a frame is the band: 0 behind the body, 1 legs and torso,
2 arms, 3 head. Two rules keep mixed pieces looking right:

* armor boots are worn over trouser legs, so they are lifted to band 2;
* long hems, skirts and robes hang over boots, so they are lifted to band 2
  as well and, coming later in the layer order, win.

`blit_over` does the lifting and leaves a hole for any arm that passes in
front, so hands still swing in front of coats and boots."""
import numpy as np
from core import *
from character import *
from wardrobe import _torso_part, arm_mask, blit_over


def cx_of(sk):
    return CX + (int(sk.pose['lean']) if sk.d == 'side' else 0)


def is_far(sk, n):
    return sk.d == 'side' and n == 'L'


def arm_band(sk, n):
    if is_far(sk, n):
        return 2 if sk.pose.get('armL_front_side', False) else 0
    return 2 if sk.pose.get('arm%s_front' % n, True) else 0


def out_dir(sk, n):
    """Which way is 'outward' for a limb: away from the body seen from the
    front or back, forward seen from the side."""
    if sk.d == 'side':
        return 1
    return -1 if n == 'L' else 1


def outer_u(sk, n, w):
    if sk.d == 'side':
        return w - 1
    return 0 if n == 'L' else w - 1


class Px:
    """One limb pixel handed to a design's `fx` hook."""
    __slots__ = ('n', 'x', 'y', 't', 'u', 's', 'd', 'far', 'w', 'outer', 'inner', 'seam', 'row', 'top', 'last')


def _px(sk, n, x, y, t, u, s, w, far):
    c = Px()
    c.n, c.x, c.y, c.t, c.u, c.s, c.d, c.far, c.w = n, x, y, t, u, s, sk.d, far, w
    ou = outer_u(sk, n, w)
    c.outer = u == ou
    c.inner = u == (w - 1 - ou)
    # the seam a stripe runs down: the outside of the limb, or its middle in profile
    c.seam = (u == w // 2) if sk.d == 'side' else c.outer
    c.row = 0
    c.top = False
    c.last = False
    return c


def _limb_dir(pix):
    """Unit step (dx, dy) pointing out of the end of a limb."""
    a = [(x, y) for (x, y, t, u) in pix if 0.45 <= t <= 0.8]
    b = [(x, y) for (x, y, t, u) in pix if t >= 0.9]
    if not a or not b:
        return (0, 1)
    ax, ay = sum(p[0] for p in a) / len(a), sum(p[1] for p in a) / len(a)
    bx, by = sum(p[0] for p in b) / len(b), sum(p[1] for p in b) / len(b)
    vx, vy = bx - ax, by - ay
    m = max(abs(vx), abs(vy), 0.001)
    sx = (1 if vx > 0 else -1) if abs(vx) >= m * 0.6 else 0
    sy = (1 if vy > 0 else -1) if abs(vy) >= m * 0.6 else 0
    return (sx, sy)


# =============================================================== arms: gloves and sleeves

def arm_cover(buf, sk, G):
    """Covers each arm from t=start to t=end (0 shoulder .. 1 fingertips).

    ramp          base material; `L` / `R` may hold overrides for one hand
    fx(c)         -> (ramp, shade) or None for a pixel (c is a Px)
    cuff          (ramp, shade change, length) at the upper end
    flare         px the cuff stands out from the arm
    bulk          (t0, t1, px) thickens the limb outward between t0 and t1
    bands         (ramp, shade change, period) wraps: every `period`-th row
    tip           (ramp, shade) for the fingertips
    claws         (ramp, shade, length[, True: outer columns only | 'outer': one point]) points past the hand
    frill         (ramp, shade) ticks standing off the outer edge
    """
    r, d = sk.rig, sk.d
    w = r.arm_w
    for n in ('L', 'R'):
        g = dict(G)
        g.update(G.get(n, {}))
        pix = sk.arms[n]
        if not pix:
            continue
        far = is_far(sk, n)
        dk = 1 if far else 0
        start, end = g.get('start', 0.0), g.get('end', 2.0)
        sel = [p for p in pix if start <= p[2] <= end]
        if not sel:
            continue
        tmin = min(p[2] for p in sel)
        tmax = max(p[2] for p in sel)
        ou, od = outer_u(sk, n, w), out_dir(sk, n)
        part = Buf(FW, FH)
        ramp = g['ramp']
        fx = g.get('fx')
        cuff = g.get('cuff')
        bands = g.get('bands')
        tip = g.get('tip')
        ecuff = g.get('end_cuff')
        dim = g.get('dim', 0)
        for (x, y, t, u) in sel:
            s = max(1, limb_shade(u, w, far) - dim)
            rr = ramp
            if g.get('gloss') and u == 0 and not far:
                s = g['gloss'] if g['gloss'] is not True else 5
            if ecuff and t >= tmax - ecuff[2]:
                rr = ecuff[0] if ecuff[0] is not None else rr
                s = max(1, min(5, s + ecuff[1]))
            if bands and (y % bands[2]) == 0:
                rr = bands[0] if bands[0] is not None else rr
                s = max(1, min(5, s + bands[1]))
            if cuff and t <= tmin + cuff[2]:
                rr = cuff[0] if cuff[0] is not None else rr
                s = max(1, min(5, s + cuff[1]))
            if tip and t >= 0.90:
                rr, s = tip[0], max(1, tip[1] - dk)
            if fx:
                res = fx(_px(sk, n, x, y, t, u, s, w, far))
                if res:
                    rr, s = res[0], max(1, res[1] - dk)
            part.px(x, y, rr, s)
        # things that stand off the arm
        add = []
        fl = g.get('flare', 0)
        if fl:
            clen = cuff[2] if cuff else 0.10
            for (x, y, t, u) in sel:
                if t <= tmin + clen and u == ou:
                    gp = part.get(x, y)
                    for k in range(1, fl + 1):
                        add.append((x + od * k, y, gp[0], gp[1]))
                    if d == 'side' and fl:
                        add.append((x - (w - 1) - 1, y, gp[0], max(1, gp[1] - 1)))
        bk = g.get('bulk')
        if bk:
            for (x, y, t, u) in sel:
                if bk[0] <= t <= bk[1] and u == ou:
                    gp = part.get(x, y)
                    for k in range(1, bk[2] + 1):
                        add.append((x + od * k, y, gp[0], max(1, gp[1] - (1 if od > 0 else 0))))
        fr = g.get('frill')
        if fr:
            for (x, y, t, u) in sel:
                if u == ou and y % 2 == 0 and t < 0.9:
                    add.append((x + od, y, fr[0], max(1, fr[1] - dk)))
        cl = g.get('claws')
        if cl:
            sx, sy = _limb_dir(pix)
            ends = [p for p in sel if p[2] >= tmax - 0.02]
            for (x, y, t, u) in ends:
                if len(cl) > 3 and cl[3] == 'outer' and u != ou:
                    continue
                if len(cl) > 3 and cl[3] is True and u not in (0, w - 1):
                    continue
                for k in range(1, cl[2] + 1):
                    add.append((x + sx * k, y + sy * k, cl[0], max(1, cl[1] - dk)))
        for (x, y, rr, s) in add:
            if not part.filled(x, y):
                part.px(x, y, rr, s)
        post = g.get('post')
        if post:
            post(part, sk, n, sel, far)
        part.outline()
        buf.blit(part, band=arm_band(sk, n))


# =============================================================== legs

def leg_extents(sk):
    """{y: (min x, max x)} over both legs, for hems that follow the stride."""
    ext = {}
    for n in ('L', 'R'):
        for (x, y, t, u) in sk.legs[n]:
            a = ext.get(y)
            ext[y] = (x, x) if a is None else (min(a[0], x), max(a[1], x))
    return ext


def drape_rows(sk, y_top, x0, x1, n, grow=0, pad=1, max_y=FEET_Y - 3, follow=True):
    """Rows of cloth hanging from (y_top, x0..x1) downward for n rows. With
    `follow` the cloth widens to cover the legs striding beneath it, so a
    long hem swings with the walk instead of the legs poking through."""
    ext = leg_extents(sk) if follow else {}
    out = []
    for i in range(1, n + 1):
        y = y_top + i
        if y > max_y:
            break
        g = grow(i) if callable(grow) else grow
        a, b = x0 - g, x1 + g
        if y in ext:
            a = min(a, ext[y][0] - pad)
            b = max(b, ext[y][1] + pad)
        out.append((y, a, b))
    return out


def fill_rows(part, rows, ramp, edge=True):
    for (y, x0, x1) in rows:
        for x in range(x0, x1 + 1):
            s = 3
            if edge and x == x0:
                s = 4
            elif edge and x == x1:
                s = 2
            part.px(x, y, ramp, s)


def leg_cover(buf, sk, L):
    """Armor for the legs; it replaces the trousers.

    ramp, length  as for trousers
    fx(c)         -> (ramp, shade) or None per leg pixel
    wide          [(t0, t1, both sides in profile)] thickens the leg outward
    fringe        (ramp, shade, t0, t1) ticks along the outer seam
    pelvis        ramp for the two hip rows (default: ramp)
    belt          (ramp, shade, buckle ramp or None)
    skirt         dict: n rows, ramp, grow, fx(x, y, i, x0, x1, last), ragged, split, max_y
    extra(part, sk)   anything else drawn on the near part before its outline
    """
    r, d = sk.rig, sk.d
    w = r.leg_w
    ramp = L['ramp']
    length = L.get('length', 1.0)
    fx = L.get('fx')

    def one(names, far):
        part = Buf(FW, FH)
        dk = 1 if far else 0
        for n in names:
            pix = sk.legs[n]
            if not pix:
                continue
            ys = sorted(set(y for (_, y, _, _) in pix))
            ou, od = outer_u(sk, n, w), out_dir(sk, n)
            for (x, y, t, u) in pix:
                if t > length:
                    continue
                s = max(1, limb_shade(u, w, far) - L.get('dim', 0))
                rr = ramp
                if fx:
                    c = _px(sk, n, x, y, t, u, s, w, far)
                    c.row = ys.index(y)
                    c.last = y == ys[-1]
                    res = fx(c)
                    if res:
                        rr, s = res[0], max(1, res[1] - dk)
                part.px(x, y, rr, s)
            for wd in L.get('wide', []):
                t0, t1, both = wd[0], wd[1], wd[2]
                for (x, y, t, u) in pix:
                    if t0 <= t <= t1 and t <= length:
                        if u == ou:
                            gp = part.get(x, y)
                            if not part.filled(x + od, y):
                                part.px(x + od, y, gp[0], max(1, gp[1] - (1 if od > 0 else -1) * (0 if far else 1)))
                        if both and d == 'side' and u == 0:
                            gp = part.get(x, y)
                            if not part.filled(x - 1, y):
                                part.px(x - 1, y, gp[0], gp[1])
            fr = L.get('fringe')
            if fr:
                for (x, y, t, u) in pix:
                    if u == ou and fr[2] <= t <= fr[3] and y % 2 == 0 and t <= length:
                        xx = x + od * (2 if any(wd[0] <= t <= wd[1] for wd in L.get('wide', [])) else 1)
                        if d == 'side':
                            xx = x - (w - 1) - 1      # fringe trails behind in profile
                        if not part.filled(xx, y):
                            part.px(xx, y, fr[0], max(1, fr[1] - dk))
        return part

    if d == 'side':
        farp = one(['L'], True)
        farp.outline()
        buf.blit(farp, band=0)
        names = ['R']
    else:
        names = ['L', 'R']
    part = one(names, False)
    pr = L.get('pelvis', ramp)
    for i, (y, x0, x1) in enumerate(sk.pelvis):
        for x in range(x0, x1 + 1):
            part.px(x, y, pr, max(1, (4 if x == x0 else (2 if x == x1 else 3)) - L.get('pelvis_dim', L.get('dim', 0))))
    py, px0, px1 = sk.pelvis[0]
    belt = L.get('belt')
    if belt:
        part.hline(px0, px1, py, belt[0], belt[1])
        if belt[2] is not None:
            if d == 'down':
                part.px(CX, py, belt[2], 5)
            elif d == 'side':
                part.px(px1, py, belt[2], 5)
    if d == 'down' and not L.get('skirt') and not L.get('no_fly'):
        g = part.get(CX, sk.pelvis[1][0])
        if g:
            part.px(CX, sk.pelvis[1][0], g[0], 2)
    ex = L.get('extra')
    if ex:
        ex(part, sk)
    part.outline()
    buf.blit(part, band=1)

    S = L.get('skirt')
    if S:
        sp = Buf(FW, FH)
        y_top = sk.pelvis[1][0]
        a, b = (CX - 2, CX + 2) if d == 'side' else (px0, px1)
        rows = drape_rows(sk, y_top, a, b, S['n'], grow=S.get('grow', 0), max_y=S.get('max_y', FEET_Y - 3),
                          pad=S.get('pad', 1))
        sr = S.get('ramp', ramp)
        fill_rows(sp, rows, sr)
        sfx = S.get('fx')
        for i, (y, x0, x1) in enumerate(rows):
            last = i == len(rows) - 1
            for x in range(x0, x1 + 1):
                if sfx:
                    res = sfx(x, y, i, x0, x1, last, d)
                    if res == 'erase':
                        sp.erase(x, y)
                    elif res:
                        sp.px(x, y, res[0], res[1])
        sp.outline()
        # the top row of the skirt tucks under the belt; everything below hangs over boots
        blit_over(buf, sp, sk, y0=y_top + 1)


# =============================================================== boots

def boot_cover(buf, sk, B):
    """Armor boots, worn over the trouser legs.

    ramp, height      shaft material and how many rows of leg it covers
    fx(c)             -> (ramp, shade) or None per shaft pixel (c.row from the top)
    cuff              (ramp, shade change) for the top row
    turn              px the top row stands out (turned or flared tops)
    wide              the whole shaft stands out by one (chunky boots)
    sole              (ramp, shade); thick: the sole takes two rows
    toe               (ramp, shade) cap
    foot              ramp of the foot if not the shaft's
    shape             'boot', 'point', 'cloven', 'split', 'stump', 'sandal', 'slipper'
    post(part, sk, n, fx, fy, far)   extra pixels before the outline
    """
    r, d = sk.rig, sk.d
    ramp = B['ramp']
    h = B.get('height', 2)
    sole = B.get('sole', (DARK, 2))
    shape = B.get('shape', 'boot')
    w = r.leg_w

    def one(n, far):
        part = Buf(FW, FH)
        fx_, fy = sk.feet[n]
        dk = 1 if far else 0
        pix = sk.legs[n]
        ou, od = outer_u(sk, n, w), out_dir(sk, n)
        if h > 0 and pix and shape != 'sandal':
            ys = sorted(set(y for (_, y, _, _) in pix))
            keep = ys[-h:] if h <= len(ys) else ys
            top_y = keep[0]
            hook = B.get('fx')
            for (x, y, t, u) in pix:
                if y not in keep:
                    continue
                s = max(1, limb_shade(u, w, far) - B.get('dim', 0))
                rr = ramp
                if B.get('gloss') and u == 0 and not far:
                    s = B['gloss'] if B['gloss'] is not True else 5
                if B.get('cuff') and y == top_y:
                    rr = B['cuff'][0]
                    s = max(1, min(5, s + B['cuff'][1]))
                if hook:
                    c = _px(sk, n, x, y, t, u, s, w, far)
                    c.row = keep.index(y)
                    c.top = y == top_y
                    c.last = y == keep[-1]
                    res = hook(c)
                    if res:
                        rr, s = res[0], max(1, res[1] - dk)
                part.px(x, y, rr, s)
                if u == ou and (B.get('wide') or (B.get('turn') and y == top_y)):
                    k = 1 if not (B.get('turn') and y == top_y) else B.get('turn', 1) + (1 if B.get('wide') else 0)
                    for j in range(1, k + 1):
                        if not part.filled(x + od * j, y):
                            part.px(x + od * j, y, rr, max(1, s - (1 if od > 0 and not far else 0)))
                if u == 0 and d == 'side' and (B.get('wide') or (B.get('turn') and y == top_y)):
                    if not part.filled(x - 1, y):
                        part.px(x - 1, y, rr, s)
        # the foot
        fr = B.get('foot', ramp)
        dk = dk + B.get('foot_dim', B.get('dim', 0))
        sr, ss = sole
        ss = max(1, ss - dk)
        thick = B.get('thick', False)
        if d == 'side':
            x0, x1 = fx_ - 1, fx_ + 3
            if shape == 'sandal':
                part.hline(x0, x1, fy, sr, ss)
            else:
                if shape == 'point':
                    x1 += 1
                part.hline(fx_ - 1, fx_ + 1, fy - 2, fr, 4 - dk)
                part.hline(x0, x1, fy - 1, fr, 3 - dk)
                part.px(x0, fy - 1, fr, 4 - dk)
                part.px(x1, fy - 1, fr, 2)
                if shape in ('slipper',):
                    part.erase(fx_ - 1, fy - 2)
                if thick:
                    part.hline(x0, x1, fy - 1, sr, min(5, ss + 1))
                    part.hline(fx_ - 1, fx_ + 2, fy - 2, fr, 3 - dk)
                    part.px(fx_ - 1, fy - 2, fr, 4 - dk)
                part.hline(x0, x1, fy, sr, ss)
                if B.get('toe'):
                    tr, ts = B['toe']
                    ty = fy - 2 if thick else fy - 1
                    part.hline(x1 - 1 - (1 if thick else 0), x1 - (1 if thick else 0), ty, tr, max(1, ts - dk))
        else:
            if n == 'L':
                x0, x1 = fx_ - 2, fx_ + 1
            else:
                x0, x1 = fx_ - 1, fx_ + 2
            if shape == 'sandal':
                part.hline(x0, x1, fy, sr, ss)
            else:
                if shape == 'point':
                    x0, x1 = fx_ - 1, fx_ + 1
                part.hline(fx_ - 1, fx_ + 1, fy - 2, fr, 3)
                part.px(fx_ - 1, fy - 2, fr, 4)
                part.hline(x0, x1, fy - 1, fr, 3)
                part.px(x0, fy - 1, fr, 4)
                part.px(x1, fy - 1, fr, 2)
                if thick:
                    part.hline(x0, x1, fy - 1, sr, min(5, ss + 1))
                part.hline(x0, x1, fy, sr, ss)
                if B.get('toe') and d == 'down':
                    tr, ts = B['toe']
                    ty = fy - 2 if thick else fy - 1
                    if thick:
                        part.hline(fx_ - 1, fx_ + 1, ty, tr, ts)
                    else:
                        part.hline(x0 + (0 if n == 'L' else 1), x1 - (1 if n == 'L' else 0), ty, tr, ts)
                elif d == 'up' and not thick:
                    part.px(fx_, fy - 1, fr, 2)          # heel seam
        post = B.get('post')
        if post:
            post(part, sk, n, fx_, fy, far)
        part.outline()
        return part

    if d == 'side':
        buf.blit(one('L', True), band=1)
        blit_over(buf, one('R', False), sk)
    else:
        p = one('L', False)
        p.blit(one('R', False))
        blit_over(buf, p, sk)


# =============================================================== chests

class Chest:
    """A torso piece under construction: `part` is the buffer, `rows` the
    torso rows (y, x0, x1) from the shoulders down, `tail` the rows of a
    long hem below the hips."""

    def __init__(self, sk, ramp, hem=0, widen=0):
        self.sk, self.d, self.ramp = sk, sk.d, ramp
        self.part, self.rows = _torso_part(sk, ramp, hem=hem, widen=widen)
        self.cx = cx_of(sk)
        self.tail = []
        self.n = len(self.rows)

    def row(self, i):
        return self.rows[max(0, min(len(self.rows) - 1, i))]

    def hang(self, n, grow=0, ramp=None, pad=1, max_y=FEET_Y - 3, follow=True):
        """Continue the coat n rows below its last row."""
        ly, lx0, lx1 = self.rows[-1]
        new = drape_rows(self.sk, ly, lx0, lx1, n, grow=grow, pad=pad, max_y=max_y, follow=follow)
        fill_rows(self.part, new, ramp if ramp is not None else self.ramp)
        self.tail = new
        self.rows = self.rows + new
        return new

    def each(self, fn, rows=None):
        """fn(x, y, i, x0, x1, (ramp, shade)) -> (ramp, shade) | 'erase' | None for every filled pixel."""
        for i, (y, x0, x1) in enumerate(self.rows if rows is None else rows):
            for x in range(x0, x1 + 1):
                g = self.part.get(x, y)
                if not g:
                    continue
                res = fn(x, y, i, x0, x1, g)
                if res == 'erase':
                    self.part.erase(x, y)
                elif res:
                    self.part.px(x, y, res[0], res[1])

    def done(self, buf, lift_from=None):
        """Outline and place: the torso in band 1, the hanging hem lifted over boots."""
        self.part.outline()
        if self.tail:
            y0 = self.tail[0][0] if lift_from is None else lift_from
            blit_over(buf, self.part, self.sk, y0=y0)
        else:
            buf.blit(self.part, band=1)


def shoulder_part(buf, sk, draw, band=2):
    """Pauldrons and anything else sitting on the shoulders over the arms.
    draw(part, y0, x0, x1, cx, d) with the top torso row."""
    part = Buf(FW, FH)
    y0, x0, x1 = sk.torso[0]
    draw(part, y0, x0, x1, cx_of(sk), sk.d)
    if part.any():
        part.outline()
        buf.blit(part, band=band)


# =============================================================== helmets

def stamp_helm(buf, sk, T):
    """A helmet from ASCII pictures, one per view, placed on the head.

    T[view] is a list of (dx, dy, rows) stamps relative to the head's top
    left corner (the head is 13 wide seen from the front or back, 12 in
    profile, and 12 tall). T['legend'] maps characters to (ramp, shade).
    If T has no 'up', the back view is the front picture with T['up_sub']
    applied character by character (',' usually marks the face opening,
    which is cloth or metal from behind).

    T['after']  characters stamped after the outline (an open mesh)
    T['open']   a window (x0, y0, x1, y1), or one per view, that gets no
                outline inside it, so the face shows through a slot or veil
    T['post']   post(part, sk, hx, hy) for pieces easier drawn in code"""
    d = sk.d
    hx, hy = sk.head_x, sk.head_y
    leg = T['legend']
    stamps = T.get(d)
    sub = None
    if stamps is None and d == 'up':
        stamps = T['down']
        sub = T.get('up_sub', {})
    part = Buf(FW, FH)
    late = []                       # T['after']: characters laid on after the outline (open mesh, glints)
    after = T.get('after', '')
    for st in stamps:
        dx, dy, rows = st[0], st[1], st[2]
        band = st[3] if len(st) > 3 else 3
        tgt = part
        if band != 3:
            tgt = Buf(FW, FH)
        for j, row in enumerate(rows):
            for i, ch in enumerate(row):
                if sub is not None and ch in sub:
                    ch = sub[ch]
                v = leg.get(ch)
                if v is None:
                    continue
                if ch in after:
                    late.append((hx + dx + i, hy + dy + j, v))
                else:
                    tgt.px(hx + dx + i, hy + dy + j, v[0], v[1])
        if band != 3:
            tgt.outline()
            buf.blit(tgt, band=band)
    post = T.get('post')
    if post:
        post(part, sk, hx, hy)
    part.outline(skip_mask=_mask(T.get('open'), sk, sub is not None))
    for (x, y, v) in late:
        part.px(x, y, v[0], v[1])
    buf.blit(part, band=3)


def _mask(spec, sk, back):
    """T['open'] = (x0, y0, x1, y1) relative to the head: a window that gets
    no outline inside it (a veil the face shows through)."""
    if spec is None or back:
        return None
    spec = spec[sk.d] if isinstance(spec, dict) else spec
    if spec is None:
        return None
    m = np.zeros((FH, FW), bool)
    x0, y0, x1, y1 = spec
    hx, hy = sk.head_x, sk.head_y
    m[max(0, hy + y0):max(0, hy + y1 + 1), max(0, hx + x0):max(0, hx + x1 + 1)] = True
    return m
