"""Queen Tessel, Every Thread Remembers (floor 13, the Loom Caves).

A spider that is also a loom. Her abdomen is a great weaving shuttle of black
lacquer with a window in its side where the crimson thread is wound, and a
bone bow over it strung with warp threads like a harp. Eight legs, each a
lacquered thigh and a long bone needle threaded at the knee. Where the head
should be there is a small white porcelain doll's face with one eye that is
not paint.

She is drawn from the side (the game mirrors her) by one rig: a thorax, a
shuttle that can swing up over her back, a face, and eight two-part legs
whose knees are found from where the hip and the foot are. Every frame is a
handful of pose numbers fed to `spider()`.

  bosses   tessel               the queen (128 x 96)
           tessel_frayed        the same rig in the last phase: the shuttle half unwound,
                                strings broken, the face cracked and lit from inside
  enemies  tessel_spiderling    her brood: thumb-sized, needle-legged, a chip of porcelain for a face
  props    tessel_peg           a loom peg: threads are tied off on these (2 frames: bare, wound)
           tessel_cocoon        a cocoon on its distaff (6 frames: 2 hanging, 2 ripe, torn, slack)
           tessel_needle        a needle come down from the dark on its thread (4 frames)
           tessel_snag          silk caught round the ankles (2 frames)
           tessel_dust          the puff where something heavy lands (4 frames)
           tessel_web_a..c      cobweb on the cave floor (flat)
           tessel_drape         silk sheeted over a fence
           tessel_bundle_0..1   something wrapped and left
           tessel_stalag_0..2   stalagmites
           tessel_spool         a spent bobbin lying about (flat)
           tessel_remains       what is left of her
  tiles    tessel_floor_0..3    the cave floor
"""
import math, random
import numpy as np
from PIL import Image, ImageDraw
from core import *
from enemies import ghost, limb

FW, FH = 128, 96
GROUND = 86
OX = 62

LACQ = DARK              # black lacquer
SILK = LINEN             # raw silk
PORC = EYEWHITE          # porcelain
THREAD = RED             # the crimson thread

PAL = build_palette({
    LACQ: '#3b3547',     # black lacquer with violet in it
    BONE: '#e2d8be',     # needles, inlay, the bow
    THREAD: '#c4283c',   # crimson
    PORC: '#f6f1e8',
    LIP: '#d98890',      # the blush on a doll's cheek
    STEEL: '#aeb6c6',    # needle points
    SILK: '#d9d6cf',
    STONE: '#62647a',    # cave rock
    DIRT: '#6d6f88',     # the cave floor
    BRASS: '#b8924a',    # ferrules on the shuttle
    WOOD: '#5a4636',     # old dark wood
    KHAKI: '#a79f8c',    # dusty silk, old web
})


# --------------------------------------------------------------- small tools

def hsh(n, salt=0):
    """A small stable hash, for texture that must not shimmer between frames."""
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def tline(b, x0, y0, x1, y1, ramp, shade, w=1):
    """A line that is `w` thick across its own direction (not always in x)."""
    n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
    steep = abs(y1 - y0) > abs(x1 - x0)
    for i in range(n + 1):
        t = i / max(1, n)
        x = x0 + (x1 - x0) * t
        y = y0 + (y1 - y0) * t
        for k in range(w):
            o = k - (w - 1) // 2
            if steep:
                b.px(x + o, y, ramp, shade)
            else:
                b.px(x, y + o, ramp, shade)


def curve(pts, n=24):
    """Points along a quadratic through three control points."""
    (x0, y0), (x1, y1), (x2, y2) = pts
    out = []
    for i in range(n + 1):
        t = i / n
        a, c, d = (1 - t) ** 2, 2 * t * (1 - t), t * t
        out.append((a * x0 + c * x1 + d * x2, a * y0 + c * y1 + d * y2))
    return out


def strand(b, pts, ramp, shade, alt=None):
    """A thread along a polyline, one pixel wide."""
    for k, ((xa, ya), (xb, yb)) in enumerate(zip(pts[:-1], pts[1:])):
        n = int(max(abs(xb - xa), abs(yb - ya))) + 1
        for i in range(n + 1):
            t = i / max(1, n)
            x, y = xa + (xb - xa) * t, ya + (yb - ya) * t
            s = shade if alt is None or (int(round(x)) + int(round(y))) % 3 else alt
            b.px(x, y, ramp, s)


# --------------------------------------------------------------- the rig

# hips on the thorax (relative to its centre) and where the feet stand at rest
# (relative to the ground point), front to back. The near four, then the far four.
HIPS_N = [(6, 2), (2, 3), (-3, 3), (-7, 2)]
HIPS_F = [(6, -3), (2, -4), (-3, -4), (-7, -3)]
FEET_N = [(38, 0), (22, 2), (-15, 2), (-39, 0)]
FEET_F = [(45, -11), (28, -13), (-10, -13), (-35, -11)]
LIFT = [31, 37, 37, 31]            # how far the knee stands above the line from hip to foot
REACH = [0.46, 0.40, 0.40, 0.46]   # where along that line the knee is


def needle_leg(hip, foot, lift, reach, dark=0, knee=None, fray=False, eye=True, k=0):
    """One leg: a lacquered thigh up to the knee, then a bone needle down to
    its point. The needle's eye is just under the knee, and it is threaded."""
    lg = Buf(FW, FH)
    hx, hy = hip
    fx, fy = foot
    kx = hx + (fx - hx) * reach
    ky = hy + (fy - hy) * reach - lift
    if knee is not None:
        kx, ky = knee
    # the thigh: thick at the hip, thinner at the knee
    mid = ((hx + kx) / 2 + (1 if kx > hx else -1) * 1.5, (hy + ky) / 2 - 2)
    limb(lg, [(hx, hy), mid, (kx, ky)], 3, LACQ, dark=dark)
    # a line of light down the lacquer
    if not dark:
        for (x, y) in curve([(hx, hy - 1), (mid[0], mid[1] - 1), (kx, ky)], 10)[2:8:2]:
            if lg.filled(int(round(x)), int(round(y))):
                lg.px(x, y, LACQ, 5)
    lg.outline()
    nd = Buf(FW, FH)
    L = math.hypot(fx - kx, fy - ky)
    n = int(L) + 1
    steep = abs(fy - ky) >= abs(fx - kx)
    for i in range(n + 1):
        t = i / max(1, n)
        x, y = kx + (fx - kx) * t, ky + (fy - ky) * t
        if t < 0.62:
            # two pixels: the lit one and the one in shade
            if steep:
                nd.px(x, y, BONE, 5 - dark)
                nd.px(x + 1, y, BONE, 3 - dark)
            else:
                nd.px(x, y, BONE, 5 - dark)
                nd.px(x, y + 1, BONE, 3 - dark)
        elif t < 0.9:
            nd.px(x, y, BONE, 4 - dark)
        else:
            nd.px(x, y, STEEL, 5 - dark)
    nd.outline()
    lg.blit(nd)
    # the knee: a bone knuckle, and the thread through the needle's eye
    kn = Buf(FW, FH)
    kxi, kyi = int(round(kx)), int(round(ky))
    kn.rect(kxi - 1, kyi - 1, kxi + 1, kyi + 1, BONE, 3 - dark)
    kn.px(kxi - 1, kyi - 1, BONE, 5 - dark)
    kn.px(kxi, kyi - 1, BONE, 4 - dark)
    kn.outline()
    lg.blit(kn)
    if eye:
        t = 0.16
        ex, ey = kx + (fx - kx) * t, ky + (fy - ky) * t
        exi, eyi = int(round(ex)), int(round(ey))
        if steep:
            lg.px(exi - 1, eyi, THREAD, 2 - dark if dark else 2)
            lg.px(exi, eyi, THREAD, 4 - dark)
            lg.px(exi + 1, eyi, THREAD, 3 - dark)
            lg.px(exi + 2, eyi, THREAD, 2)
            lg.px(exi, eyi + 1, THREAD, 3 - dark)
            lg.px(exi + 1, eyi + 1, THREAD, 2)
        else:
            lg.px(exi, eyi - 1, THREAD, 3 - dark)
            lg.px(exi, eyi, THREAD, 4 - dark)
            lg.px(exi, eyi + 1, THREAD, 3 - dark)
            lg.px(exi, eyi + 2, THREAD, 2)
            lg.px(exi + 1, eyi, THREAD, 3 - dark)
            lg.px(exi + 1, eyi + 1, THREAD, 2)
        if fray and k % 2 == 0:
            # the thread has come out of the eye and hangs
            for j in range(5 + k):
                lg.px(exi - (1 if j > 2 else 0) + (1 if steep else 0), eyi + 2 + j, THREAD, 3 if j % 2 else 2)
    return lg, (kx, ky)


def shuttle(b, front, ang, spin=0.0, fray=False, strings=None, glow=False, crack=0, bow=True, dark=0, L=27.0, H=13.0, sag=0.0):
    """The abdomen: a weaving shuttle whose front tip sits at `front`, lying
    back along `ang` (radians above the horizontal, so its tail rises). In
    its side is the window where the thread is wound; over its back a bone
    bow strung with warp threads."""
    ca, sa = math.cos(ang), math.sin(ang)
    # the long axis runs from the tail to the front tip
    ax = (ca, sa)
    up = (sa, -ca)                 # the back of the shuttle (up, when it lies level)
    cx, cy = front[0] - ax[0] * L, front[1] - ax[1] * L
    hull = Buf(FW, FH)

    def half(u):
        a = max(0.0, 1.0 - abs(u) ** 1.75)
        return H * a ** 0.72

    x0, x1 = int(cx - L - 3), int(cx + L + 4)
    y0, y1 = int(cy - L - 3), int(cy + L + 4)
    for y in range(max(0, y0), min(FH, y1)):
        for x in range(max(0, x0), min(FW, x1)):
            dx, dy = x - cx, y - cy
            u = (dx * ax[0] + dy * ax[1]) / L
            w = dx * up[0] + dy * up[1]          # + toward the back
            if abs(u) > 1.0:
                continue
            h = half(u)
            if abs(w) > h or h < 0.6:
                continue
            v = w / max(0.6, h)                  # +1 on the back, -1 on the belly
            # lacquer: dark, with one hard line of light along the shoulder
            lit = v * (-up[1]) + (-u) * 0.25 * (-ax[1])
            s = 2
            if v > 0.35:
                s = 3
            if v < -0.45:
                s = 1
            if 0.50 < v < 0.74 and abs(u) < 0.78:
                s = 4
                if hsh(int((u + 1) * L * 0.5), 5) % 4 != 0:
                    s = 5
            ramp = LACQ
            # the ferrules on its points
            if abs(u) > 0.80:
                ramp = BRASS
                s = 4 if v > 0.1 else 2
                if abs(u) > 0.93:
                    ramp, s = STEEL, (5 if v > 0 else 3)
            elif abs(u) > 0.76:
                ramp, s = BRASS, 1
            # the inlay line under the shoulder
            elif -0.02 < v - 0.86 < 0.2 and h > 5 and abs(u) < 0.72:
                ramp, s = BONE, 3
            # the window, and what is wound in it
            wu, wv = abs(u) / 0.50, abs(v + 0.08) / 0.52
            inside = wu ** 2.6 + wv ** 2.6
            if inside < 1.0:
                ww = w + H * 0.08
                if fray:
                    # nearly bare: the spindle, a few last turns, the hollow behind
                    ramp, s = INK, 1
                    if abs(ww) < 1.2:
                        ramp, s = BONE, (4 if ww > 0 else 2)
                    turn = int(math.floor((u * L + spin) / 2.0))
                    if abs(ww) < 3.2 and turn % 5 in (0, 1) and abs(u) < 0.4:
                        ramp, s = THREAD, (4 if ww > 0.5 else 2)
                else:
                    turn = int(math.floor((u * L + ww * 0.55 + spin) / 2.0))
                    ramp = THREAD
                    s = 3
                    if turn % 2 == 0:
                        s = 2
                    if ww > H * 0.18:
                        s += 1
                    if ww > H * 0.34 and turn % 2:
                        s = 5
                    if ww < -H * 0.30:
                        s = max(1, s - 1)
                    # the pile is fatter in the middle
                    if abs(u) > 0.40 and abs(ww) > H * 0.30:
                        ramp, s = INK, 1
            elif inside < 1.42:
                ramp, s = BONE, (4 if v > 0.1 else 2)
                if u > 0.3 and v < 0:
                    s = 2
            if crack and ramp in (LACQ, BONE) and abs(u) < 0.7:
                # split along the grain
                cu = -0.55 + 0.25 * math.sin(v * 3.0)
                if abs(u - cu) < 0.035 or (crack > 1 and abs(u - 0.58 + 0.1 * v) < 0.03 and v > -0.2):
                    ramp, s = INK, 0
            hull.px(x, y, ramp, max(1, s - dark) if ramp != INK else s)
    hull.outline()

    def at(u, w):
        return (cx + ax[0] * u * L + up[0] * w, cy + ax[1] * u * L + up[1] * w)

    if bow:
        # the bow over the back, and the warp strung from it to the hull
        hgt = 12.0 - sag
        us = [-0.60, -0.42, -0.24, -0.06, 0.12, 0.30, 0.48]
        keep = strings if strings is not None else ([0, 2, 5] if fray else list(range(7)))
        st = Buf(FW, FH)
        for k, u in enumerate(us):
            top = at(u, half(u) + hgt * (1 - (u / 0.84) ** 2) - 1)
            bot = at(u, half(u) - 1)
            if k in keep:
                strand(st, [bot, top], THREAD, 4 if k % 2 == 0 else 3)
            elif fray or strings is not None:
                # snapped: a curl hanging from the bow, a stub on the hull
                c = at(u - 0.10, half(u) + hgt * 0.55)
                strand(st, [top, c, (c[0] - 2, c[1] + 2)], THREAD if k % 2 == 0 else SILK, 3)
                st.px(bot[0], bot[1] - 1, THREAD, 2)
        b.blit(st)
        bw = Buf(FW, FH)
        n = 40
        for i in range(n + 1):
            u = -0.84 + 1.68 * i / n
            p = at(u, half(u) + hgt * (1 - (u / 0.84) ** 2))
            bw.px(p[0], p[1], BONE, 4 - dark)
            q = at(u, half(u) + hgt * (1 - (u / 0.84) ** 2) - 1)
            if 2 < i < n - 2:
                bw.px(q[0], q[1], BONE, 2 - dark if dark else 2)
        if fray:
            # the bow has cracked through
            p = at(0.36, half(0.36) + hgt * (1 - (0.36 / 0.84) ** 2))
            bw.erase(int(round(p[0])), int(round(p[1])))
            bw.erase(int(round(p[0])), int(round(p[1])) + 1)
        bw.outline()
        b.blit(bw)
    b.blit(hull)
    if glow:
        # rootglass showing through the split
        for (u, v) in ((-0.55, 0.3), (-0.50, 0.0), (-0.58, -0.3)):
            p = at(u, v * half(u))
            b.px(p[0], p[1], PORTAL, 5 if v == 0.0 else 4)
    return (cx, cy), at


FACE = ["...hhhhhhh...",
        "..hhHHhhhhhh.",
        ".hhHhhhhhhhh.",
        ".hhhhhhhhhhhh",
        "hhhWWWhWWWwhh",
        "hhWWWWWWWWwhh",
        "hWWeeWWWEEwwh",
        "hWWeeWWWEEwwh",
        "hWWWWWWWWWwwh",
        "hWrrWWWWWrrwh",
        "hhWWWWmmWwwwh",
        ".hWWWWWWWwwh.",
        "..WWWWWWwww..",
        "...WWWWwww..."]
FACE_LEG = {'h': (LACQ, 2), 'H': (LACQ, 5), 'W': (PORC, 5), 'w': (PORC, 3), 'e': (INK, 0), 'E': (PORTAL, 5),
            'r': (LIP, 4), 'm': (THREAD, 3)}


def face(b, x, y, tilt=0, fray=False, shut=False, dark=False):
    """The doll's face, its top left at (x, y). One eye is painted; the other is not."""
    hd = Buf(FW, FH)
    rows = FACE
    leg = dict(FACE_LEG)
    if dark:
        leg['E'] = (INK, 0)
    for j, row in enumerate(rows):
        if shut and j == 6:
            row = row.replace('e', 'W').replace('E', 'W')
        elif shut:
            leg['e'] = (INK, 2)
            leg['E'] = (INK, 2)
        # a tilt slides the rows sideways a little, top against bottom
        sx = int(round(tilt * (j - 7) / 7.0))
        hd.stamp(x + sx, y + j, [row], leg)
    if fray:
        # a crack from the hairline through the painted eye, lit from behind
        for (cx_, cy_, s) in ((4, 4, 5), (4, 5, 4), (5, 6, 5), (5, 7, 5), (4, 8, 4), (4, 9, 5), (5, 10, 4), (5, 11, 5)):
            hd.px(x + cx_, y + cy_, PORTAL, s)
        hd.px(x + 9, y + 4, INK, 1)
        hd.px(x + 10, y + 5, INK, 1)
        hd.px(x + 8, y + 12, INK, 1)
    hd.outline()
    b.blit(hd)


def default_pose():
    return dict(
        body=(0, 0),            # the thorax, moved from where it rests
        rear=0.0,               # the front of the body lifted (pixels at the head)
        ang=0.30,               # the shuttle's tilt
        spin=0.0,               # how far the thread on the bobbin has turned
        head=(0, 0), tilt=0,
        feet={},                # leg index -> (dx, dy) moved from rest; 0..3 near, 4..7 far
        knee={},                # leg index -> extra lift
        tip={},                 # leg index -> an absolute foot position (a leg held in the air)
        kneeat={},              # leg index -> an absolute knee position (for a leg that is doing something)
        shut=False, sag=0.0, strings=None, crack=0, glow=False, mask=True, bow=True,
        under=None, extra=None,
    )


def spider(fray=False, **kw):
    p = default_pose()
    p.update(kw)
    b = Buf(FW, FH)
    bx, by = p['body']
    T = (OX + 10 + bx, GROUND - 23 + by)            # the middle of the thorax
    rear = p['rear']

    def hip(off):
        # rearing lifts the front hips more than the back ones
        k = (off[0] + 7) / 13.0
        return (T[0] + off[0], T[1] + off[1] - rear * 0.55 * k)

    def foot(i, near):
        base = (FEET_N if near else FEET_F)[i]
        idx = i if near else i + 4
        if idx in p['tip']:
            return p['tip'][idx]
        d = p['feet'].get(idx, (0, 0))
        return (OX + base[0] + d[0], GROUND + base[1] + d[1])

    if p['under']:
        p['under'](b)

    # ---- the far legs
    for i in (3, 0, 2, 1):
        lg, _ = needle_leg(hip(HIPS_F[i]), foot(i, False), LIFT[i] - 3 + p['knee'].get(i + 4, 0), REACH[i], dark=1, knee=p['kneeat'].get(i + 4), fray=fray, k=i + 1)
        b.blit(lg)

    # ---- the shuttle
    waist = (T[0] - 10, T[1] - 3 - rear * 0.1)
    centre, at = shuttle(b, waist, p['ang'] + 0.12, p['spin'], fray=fray, strings=p['strings'], glow=p['glow'] or fray, crack=p['crack'] or (1 if fray else 0),
                         bow=p['bow'], sag=p['sag'])
    if fray:
        # what has come off the bobbin trails behind her
        tr = Buf(FW, FH)
        ph = p['spin']
        for k, (u, w, ln) in enumerate(((-0.98, 0.0, 30), (-0.25, -9.0, 22), (0.15, -10.0, 15), (-0.6, 9.0, 12))):
            x, y = at(u, w)
            pts = [(x, y)]
            for j in range(1, ln):
                if w > 0 and j < 5:
                    x -= 1.0
                    y -= 0.6 - j * 0.3
                else:
                    x -= 0.45 + 0.4 * math.sin(j * 0.6 + ph + k * 1.7)
                    y += 1.0
                if y > GROUND + 1:
                    y = GROUND + 1
                    x -= 1.3
                pts.append((x, y))
            strand(tr, pts, THREAD, 4 if k % 2 == 0 else 3, alt=2)
        b.blit(tr)

    # ---- the thorax
    th = Buf(FW, FH)
    th.ellipse(T[0], T[1] - rear * 0.25, 10, 7, LACQ, 2)
    for y in range(FH):
        for x in range(FW):
            if not th.filled(x, y):
                continue
            dx, dy = (x - T[0]) / 10.0, (y - (T[1] - rear * 0.25)) / 7.0
            s = 2
            if dy < -0.25 and dx < 0.5:
                s = 3
            if dy > 0.45:
                s = 1
            if -0.72 < dy < -0.5 and -0.6 < dx < 0.35:
                s = 5 if (x % 5) else 4
            th.px(x, y, LACQ, s)
    # a bone seam across it and a waist ring
    for x in range(int(T[0] - 6), int(T[0] + 5)):
        yy = int(round(T[1] - rear * 0.25 + 2 + 0.03 * (x - T[0]) ** 2))
        if th.filled(x, yy):
            th.px(x, yy, BONE, 3 if x % 3 else 2)
    th.outline()
    b.blit(th)
    wr = Buf(FW, FH)
    wr.rect(waist[0] - 1, waist[1] - 2, waist[0] + 1, waist[1] + 2, BRASS, 3)
    wr.px(waist[0] - 1, waist[1] - 2, BRASS, 5)
    wr.px(waist[0] + 1, waist[1] + 2, BRASS, 1)
    wr.outline()
    b.blit(wr)

    # ---- the near legs, back ones first
    for i in (3, 2, 1, 0):
        lg, _ = needle_leg(hip(HIPS_N[i]), foot(i, True), LIFT[i] + p['knee'].get(i, 0), REACH[i], knee=p['kneeat'].get(i), fray=fray, k=i)
        b.blit(lg)

    # ---- the face, held out in front on a jointed neck
    hx, hy = p['head']
    fx, fy = int(round(T[0] + 21 + hx)), int(round(T[1] - 18 - rear * 0.8 + hy))
    if p['mask']:
        nk = Buf(FW, FH)
        n0 = (T[0] + 8, T[1] - 3 - rear * 0.4)
        n1 = (fx + 5, fy + 11)
        limb(nk, [n0, ((n0[0] + n1[0]) / 2, (n0[1] + n1[1]) / 2 + 2), n1], 4, LACQ)
        # bone rings on the neck
        for t in (0.35, 0.62):
            qx, qy = n0[0] + (n1[0] - n0[0]) * t, n0[1] + (n1[1] - n0[1]) * t + 1
            for d in (-1, 0, 1, 2):
                if nk.filled(int(round(qx)), int(round(qy + d))):
                    nk.px(qx, qy + d, BONE, 4 if d < 1 else 2)
        nk.outline()
        b.blit(nk)
        # two short black palps under the chin
        pl = Buf(FW, FH)
        pl.rect(fx + 3, fy + 13, fx + 4, fy + 16, LACQ, 3)
        pl.rect(fx + 8, fy + 13, fx + 9, fy + 15, LACQ, 2)
        pl.px(fx + 3, fy + 17, BONE, 4)
        pl.px(fx + 9, fy + 16, BONE, 4)
        pl.outline()
        b.blit(pl)
        face(b, fx, fy, p['tilt'], fray=fray, shut=p['shut'])
    if p['extra']:
        p['extra'](b, T, at)
    return b


# --------------------------------------------------------------- her animations

ANIMS = [('idle', 4, 5, True), ('walk', 6, 11, True), ('stab_up', 2, 7, True), ('stab', 3, 11, False),
         ('cast', 4, 9, False), ('aim', 2, 7, True), ('throw', 2, 9, False), ('reel', 4, 10, True),
         ('climb', 3, 9, False), ('hang', 2, 4, True), ('land', 3, 8, False), ('spent', 2, 3, True),
         ('poise', 2, 8, True), ('dash', 2, 14, True),
         ('hit', 1, 6, False), ('dazed', 2, 5, True), ('death', 6, 6, False)]


def gait(i, n=6, amp=6, lift=4):
    """Two sets of four legs, half a step apart."""
    feet, knee = {}, {}
    for idx in range(8):
        near = idx < 4
        k = idx % 4
        grp = (k + (0 if near else 1)) % 2
        ph = (i / float(n) + 0.5 * grp) * math.tau
        dx = math.sin(ph) * amp
        up = max(0.0, math.cos(ph)) * lift
        feet[idx] = (round(dx), -round(up))
        knee[idx] = round(up * 0.6)
    return feet, knee


def dust(b, pts):
    for (x, y, s) in pts:
        b.px(x, y, STONE, s)
        b.px(x + 1, y, STONE, max(1, s - 1))


def pose(anim, i):
    if anim == 'idle':
        dy = [0, 1, 1, 0][i]
        return dict(body=(0, dy), ang=0.30 + [0, 0.02, 0.04, 0.02][i], head=(0, [0, 0, 1, 0][i]), spin=i * 0.5,
                    feet={0: (0, -[0, 0, 3, 0][i])}, knee={0: [0, 0, 2, 0][i]}, tilt=[0, 0, 0, 1][i])
    if anim == 'walk':
        feet, knee = gait(i)
        return dict(body=(0, [0, -1, 0, 0, -1, 0][i]), feet=feet, knee=knee, ang=0.30 + 0.05 * math.sin(i / 6.0 * math.tau * 2), spin=i * 1.0,
                    head=(1, [0, 0, 1, 0, 0, 1][i]))
    if anim == 'stab_up':
        # the wind-up for the needles: reared right back, the two front needles held up like spears
        k = [0, 1][i]
        return dict(body=(-5, -6), rear=16, ang=0.06, head=(-2, -2 - k), tilt=-1,
                    kneeat={0: (OX + 30, GROUND - 52 - k), 4: (OX + 22, GROUND - 60 + k)},
                    tip={0: (OX + 52 + k, GROUND - 78 - k), 4: (OX + 41 - k, GROUND - 83 + k)},
                    knee={1: 4, 5: 4}, feet={1: (5, 0), 5: (5, 0), 2: (-2, 0), 3: (-3, 0)})
    if anim == 'stab':
        # down they come, into the floor well out in front
        if i == 0:
            def ex(b, T, at):
                dust(b, [(OX + 60, GROUND - 4, 4), (OX + 50, GROUND - 6, 3), (OX + 63, GROUND - 9, 5), (OX + 55, GROUND + 3, 3)])
            return dict(body=(8, 5), rear=-5, ang=0.50, head=(3, 4), tilt=2,
                        kneeat={0: (OX + 38, GROUND - 34), 4: (OX + 44, GROUND - 42)},
                        tip={0: (OX + 56, GROUND + 2), 4: (OX + 62, GROUND - 9)}, feet={3: (4, 0), 7: (4, 0)}, extra=ex)
        if i == 1:
            def ex(b, T, at):
                dust(b, [(OX + 63, GROUND - 8, 3), (OX + 48, GROUND - 10, 3), (OX + 64, GROUND - 14, 4), (OX + 57, GROUND - 2, 2)])
            return dict(body=(7, 4), rear=-4, ang=0.46, head=(3, 3), tilt=1,
                        kneeat={0: (OX + 38, GROUND - 36), 4: (OX + 44, GROUND - 44)},
                        tip={0: (OX + 56, GROUND + 2), 4: (OX + 62, GROUND - 9)}, feet={3: (4, 0), 7: (4, 0)}, extra=ex)
        return dict(body=(2, 1), rear=3, ang=0.34, feet={0: (6, -4), 4: (5, -5)}, knee={0: 4, 4: 4})
    if anim == 'cast':
        # the shuttle comes up over her back and looses a thread at the roof
        ang = [0.62, 0.98, 1.30, 1.24][i]

        def ex(b, T, at, i=i):
            if i >= 2:
                tip = at(-1.0, 0.0)
                st = Buf(FW, FH)
                x = tip[0]
                for y in range(int(tip[1]) - 1, -1, -1):
                    st.px(x + (0.6 * math.sin(y * 0.5 + i)), y, THREAD, 4 if y % 3 else 5)
                b.blit(st)
        return dict(body=(1, [2, 4, 5, 5][i]), rear=-[1, 3, 4, 4][i], ang=ang, spin=i * 1.5, head=(1, [1, 2, 3, 3][i]), tilt=1,
                    feet={0: (3, 0), 3: (-3, 0), 4: (3, 0), 7: (-3, 0)}, knee={k: -[2, 4, 5, 5][i] for k in range(8)}, extra=ex)
    if anim == 'aim':
        # threading the needle: crouched back, a line drawn taut between the two front points
        k = [0, 1][i]
        a, c = (OX + 55, GROUND - 46 - k), (OX + 58, GROUND - 12 + k)
        nock = (OX + 44 - 2 * k, GROUND - 29)

        def ex(b, T, at):
            st = Buf(FW, FH)
            strand(st, [a, nock, c], THREAD, 4, alt=5)
            b.blit(st)
        return dict(body=(-6 - k, 5), rear=4, ang=0.16, head=(-1, 1), tilt=-1, tip={0: c, 4: a},
                    kneeat={0: (OX + 36, GROUND - 26), 4: (OX + 34, GROUND - 50)},
                    feet={1: (4, 0), 5: (4, 0), 3: (-5, 0), 7: (-5, 0)}, extra=ex)
    if anim == 'throw':
        # and lets it go: both points flung wide, the line out past the edge of sight
        a, c = [(OX + 50, GROUND - 60), (OX + 44, GROUND - 56)][i], [(OX + 62, GROUND - 6), (OX + 58, GROUND - 3)][i]

        def ex(b, T, at):
            st = Buf(FW, FH)
            strand(st, [(T[0] + 30, T[1] - 4), (FW - 1, T[1] - 6 + i)], THREAD, 4, alt=5)
            b.blit(st)
        return dict(body=([8, 5][i], 3), rear=-2, ang=[0.48, 0.38][i], head=(3, 1), tilt=1, tip={0: c, 4: a},
                    kneeat={0: (OX + 42, GROUND - 28), 4: (OX + 34, GROUND - 48)}, feet={1: (6, 0), 5: (6, 0)}, extra=ex)
    if anim == 'reel':
        # hauling in, hand over hand; the bobbin spins
        k = i % 2
        a = (OX + 44 + [6, 0, -4, 2][i], GROUND - 34 + [0, 4, 10, 4][i])
        c = (OX + 44 + [-4, 2, 6, 0][i], GROUND - 22 + [10, 4, 0, 4][i])

        def ex(b, T, at):
            st = Buf(FW, FH)
            strand(st, [(T[0] + 12, T[1] - 2), a], THREAD, 4, alt=5)
            strand(st, [a, (FW - 1, GROUND - 30 + (i % 2))], THREAD, 4, alt=5)
            b.blit(st)
        return dict(body=(-3 - k, 1), rear=7, ang=0.22 + 0.05 * k, spin=i * 2.2, head=(-1, -1 + k), tilt=-1,
                    tip={0: c, 4: a}, knee={0: 3, 4: 7}, feet={1: (3, 0), 5: (3, 0), 3: (-3, 0), 7: (-3, 0)}, extra=ex)
    if anim in ('climb', 'hang'):
        # gathered up on her own line
        if anim == 'climb':
            g = [0.35, 0.75, 1.0][i]
            by = [3, -2, -6][i]
        else:
            g = 1.0
            by = -6 + [0, 1][i]
        top = (OX + 9, 2)
        tip = {}
        knee = {}
        for idx in range(8):
            near = idx < 4
            k = idx % 4
            base = (FEET_N if near else FEET_F)[k]
            rest = (OX + base[0], GROUND + base[1])
            # each needle folds in under her and points down
            hang = (OX + 10 + (base[0]) * 0.36, GROUND - 12 + (0 if near else -7) + abs(base[0]) * 0.10 + by)
            tip[idx] = (rest[0] + (hang[0] - rest[0]) * g, rest[1] + (hang[1] - rest[1]) * g)
            knee[idx] = round(-8 * g)

        def ex(b, T, at):
            st = Buf(FW, FH)
            strand(st, [(T[0] - 1, T[1] - 7), (T[0] - 1 + (0.5 if anim == 'hang' and i else 0), 0)], THREAD, 4, alt=5)
            b.blit(st)
        return dict(body=(0, by), ang=0.30 + 0.5 * g, tip=tip, knee=knee, head=(0, round(2 * g)), tilt=1, extra=ex if g > 0.5 else None,
                    under=None)
    if anim == 'land':
        k = [1.0, 0.7, 0.3][i]
        feet = {0: (round(9 * k), 0), 1: (round(5 * k), round(2 * k)), 2: (round(-5 * k), round(2 * k)), 3: (round(-9 * k), 0),
                4: (round(9 * k), 0), 5: (round(5 * k), -round(1 * k)), 6: (round(-5 * k), -round(1 * k)), 7: (round(-9 * k), 0)}

        def ex(b, T, at, i=i):
            if i == 0:
                dust(b, [(OX - 44, GROUND - 3, 4), (OX + 56, GROUND - 4, 4), (OX - 30, GROUND + 4, 3), (OX + 40, GROUND + 5, 3), (OX + 4, GROUND + 6, 4)])
            elif i == 1:
                dust(b, [(OX - 50, GROUND - 7, 3), (OX + 62, GROUND - 8, 3), (OX - 34, GROUND + 3, 2), (OX + 46, GROUND + 4, 2)])
        return dict(body=(0, round(11 * k)), feet=feet, knee={j: -round(13 * k) for j in range(8)}, ang=0.30 - 0.22 * k, head=(1, round(3 * k)),
                    shut=i == 0, sag=2 * k, extra=ex)
    if anim == 'spent':
        k = [0, 1][i]
        feet = {0: (7, 0), 1: (4, 1), 2: (-4, 1), 3: (-7, 0), 4: (7, 0), 5: (4, 0), 6: (-4, 0), 7: (-7, 0)}
        return dict(body=(0, 8 + k), feet=feet, knee={j: -10 - k for j in range(8)}, ang=0.10 + 0.03 * k, head=(1, 4 + k), tilt=1, shut=True, sag=1)
    if anim == 'poise':
        # coiled on her thread like a shuttle in the hand: low, drawn back, every point set
        k = [0, 1][i]
        feet = {0: (8, 0), 1: (6, 1), 2: (-3, 1), 3: (-6, 0), 4: (8, 0), 5: (6, 0), 6: (-3, 0), 7: (-6, 0)}
        return dict(body=(-7 - k, 7), rear=-2, ang=0.52 + 0.05 * k, head=(1, 1), tilt=0, feet=feet, knee={j: -9 + (k if j % 2 else 0) for j in range(8)},
                    spin=i * 2.0)
    if anim == 'dash':
        # thrown: everything swept back, the thread paying out behind
        k = [0, 1][i]
        feet = {0: (-10 - 6 * k, -2 * (1 - k)), 1: (-12 + 6 * k, -2 * k), 2: (-8 - 5 * k, -2 * (1 - k)), 3: (-4 + 3 * k, 0),
                4: (-12 + 6 * k, -2 * k), 5: (-10 - 6 * k, 0), 6: (-8 + 5 * k, 0), 7: (-5 - 3 * k, 0)}

        def ex(b, T, at, k=k):
            st = Buf(FW, FH)
            tail = at(-1.0, 0.0)
            strand(st, [tail, (tail[0] - 12, tail[1] + 4 + k), (0, tail[1] + 6 - k)], THREAD, 4, alt=5)
            b.blit(st)
            for (x, y, ln) in ((8 + 5 * k, GROUND - 2, 9), (20 - 4 * k, GROUND + 3, 7), (2 + 3 * k, GROUND - 12, 6)):
                for j in range(ln):
                    b.px(x + j, y, STONE, 5 if j > ln // 2 else 4)
        return dict(body=(8, 3 - k), rear=-5, ang=0.34 + 0.05 * k, head=(4, 4), tilt=2, feet=feet, knee={j: -7 for j in range(8)}, spin=i * 3.0, extra=ex)
    if anim == 'hit':
        return dict(body=(-4, -1), rear=5, ang=0.40, head=(-2, -2), tilt=-2, shut=True, feet={0: (-3, -3), 4: (-2, -2)}, knee={0: 3, 4: 3})
    if anim == 'dazed':
        # off her feet: down on her belly, legs in the air and not agreeing
        k = [0, 1][i]
        tip = {0: (OX + 58 + k, GROUND - 22 - 3 * k), 4: (OX + 50 - k, GROUND - 58 + 2 * k), 5: (OX + 22 + 2 * k, GROUND - 64 - k), 6: (OX - 14 - k, GROUND - 60 + 2 * k),
               7: (OX - 44, GROUND - 30 - 2 * k), 2: (OX - 26 + k, GROUND - 2)}
        kneeat = {0: (OX + 36, GROUND - 30 + k), 4: (OX + 30, GROUND - 40), 5: (OX + 18, GROUND - 42 + k), 6: (OX, GROUND - 42), 7: (OX - 16, GROUND - 36 - k),
                  2: (OX - 6, GROUND - 26)}
        return dict(body=(0, 12), rear=-2, ang=0.0, head=(2, 6 + k), tilt=2 - k, shut=True, tip=tip, kneeat=kneeat,
                    feet={1: (10, 1), 3: (-8, 1)}, knee={1: -18, 3: -16}, sag=2)
    if anim == 'death':
        return death_pose(i)
    return {}


def death_pose(i):
    """She comes down, the legs draw in the way a spider's do, the strings go, the face falls."""
    if i == 0:
        return dict(body=(-3, 2), rear=6, ang=0.42, head=(-2, -2), tilt=-2, shut=True, feet={0: (-4, -4), 4: (-3, -3)})
    if i == 1:
        return dict(body=(0, 9), ang=0.12, head=(1, 4), tilt=1, shut=True, knee={j: -10 for j in range(8)}, strings=[0, 1, 3, 5, 6], sag=1,
                    feet={0: (4, 0), 3: (-4, 0), 4: (4, 0), 7: (-4, 0)})
    # the curl: every foot comes in under the body
    g = [0, 0, 0.45, 0.8, 1.0, 1.0][i]
    tip = {}
    knee = {}
    for idx in range(8):
        near = idx < 4
        k = idx % 4
        base = (FEET_N if near else FEET_F)[k]
        rest = (OX + base[0], GROUND + base[1])
        curl = (OX + 10 + base[0] * 0.30, GROUND - 2 + (0 if near else -8) - (3 if k in (1, 2) else 0))
        tip[idx] = (rest[0] + (curl[0] - rest[0]) * g, rest[1] + (curl[1] - rest[1]) * g)
        knee[idx] = round(-12 - 6 * g)
    strings = [[0, 3, 6], [3], [], []][i - 2]

    def ex(b, T, at, i=i):
        if i >= 4:
            # the face has come away and lies in front of her
            mx, my = OX + 34 + (i - 4) * 3, GROUND - 8 + (i - 4) * 2
            face(b, mx, my, tilt=2, shut=True, dark=True)
            # thread run out along the ground
            st = Buf(FW, FH)
            strand(st, [(OX - 30, GROUND - 3), (OX - 44, GROUND + 2), (OX - 52, GROUND + 1)], THREAD, 3, alt=2)
            strand(st, [(OX - 8, GROUND + 3), (OX + 8, GROUND + 5), (OX + 22, GROUND + 3)], THREAD, 3, alt=2)
            b.blit(st)
    return dict(body=(0, 12 + (1 if i >= 4 else 0)), ang=0.06 - 0.03 * (i - 2), head=(2, 5), tilt=2, shut=True, tip=tip, knee=knee, strings=strings,
                sag=2 + (i - 2), crack=1 if i == 3 else 2 if i > 3 else 0, mask=i < 4, extra=ex)


def frame(anim, i, fray=False):
    return spider(fray=fray, **pose(anim, i))


def tessel_frame(anim, i):
    return ghost(frame(anim, i).image(PAL), -2, -1, 0.22)


def frayed_frame(anim, i):
    return ghost(frame(anim, i, fray=True).image(PAL), -2, -1, 0.22)


# --------------------------------------------------------------- her brood

SW, SH = 30, 22
SGROUND = 18
SOX = 14

SPIDERLING_ANIMS = [('idle', 2, 4, True), ('walk', 4, 14, True), ('attack', 3, 10, False), ('hit', 1, 6, False), ('death', 3, 8, False)]

# three legs a side that can be seen: where each stands (from the ground point), front to back
S_FEET = [(12, 0), (-3, 1), (-11, 0)]
S_HIPS = [(2, 0), (-1, 1), (-2, 0)]


def spiderling(anim, i):
    """Thumb-sized: a bead of lacquer, a chip of porcelain, six needles. Its
    legs are a pixel wide, so they are drawn bare (an outline would treble them)."""
    b = Buf(SW, SH)
    bob = 0
    lunge = 0
    rear = 0
    curl = 0.0
    step = [0, 0, 0]
    lift = [0, 0, 0]
    if anim == 'idle':
        bob = [0, 1][i]
    elif anim == 'walk':
        for k in range(3):
            ph = (i / 4.0 + k * 0.5) * math.tau
            step[k] = round(math.sin(ph) * 2)
            lift[k] = max(0, round(math.cos(ph) * 2))
        bob = [0, -1, 0, -1][i]
    elif anim == 'attack':
        rear = [3, 4, 0][i]
        lunge = [-1, 3, 1][i]
    elif anim == 'hit':
        lunge = -2
        rear = 1
    elif anim == 'death':
        curl = [0.4, 0.8, 1.0][i]
        bob = [1, 3, 5][i]
    cx, cy = SOX + lunge, SGROUND - 7 + bob

    def legs(near):
        lg = Buf(SW, SH)
        for k in range(3):
            fx, fy = S_FEET[k]
            st = step[k] * (1 if near else -1)
            lf = lift[k] if near else lift[(k + 1) % 3]
            hx, hy = cx + S_HIPS[k][0], cy + S_HIPS[k][1] - (0 if near else 2)
            tx, ty = SOX + fx + st + (0 if near else 2), SGROUND + fy - lf - (0 if near else 4)
            kx, ky = (hx + tx) / 2.0 + (2 if fx > 0 else -2), cy - 7 - (0 if near else 1) - (1 if k == 1 else 0)
            if anim == 'attack' and k == 0:
                # the front pair come up and go in
                tx, ty = cx + 11 + (2 if i == 1 else 0), cy - 8 + (9 if i == 1 else 0) - (0 if near else 2)
                kx, ky = cx + 6, cy - 9 - rear + (4 if i == 1 else 0)
            if curl:
                tx = hx + (tx - hx) * (1 - curl * 0.7)
                ty = ty + (cy + 2 - ty) * curl * 0.6
                ky += curl * 5
                kx = hx + (kx - hx) * (1 - curl * 0.4)
            tline(lg, hx, hy, kx, ky, LACQ, 2 if near else 1)
            tline(lg, kx, ky, tx, ty, BONE, 5 if near else 3)
            lg.px(tx, ty, STEEL if near else BONE, 5 if near else 2)
            lg.px(kx, ky, THREAD, 4 if near else 2)
        return lg

    b.blit(legs(False))
    bd = Buf(SW, SH)
    # the abdomen: a bead of lacquer with a red window in it, carried high behind
    ax, ay = cx - 6, cy - 2 - (1 if anim == 'attack' and i < 2 else 0) + round(curl * 2)
    bd.ellipse(ax, ay, 4.4, 3.6, LACQ, 2)
    bd.px(ax - 2, ay - 2, LACQ, 4)
    bd.px(ax - 1, ay - 3, LACQ, 5)
    bd.px(ax, ay - 3, LACQ, 4)
    bd.px(ax + 2, ay + 2, LACQ, 1)
    bd.px(ax + 1, ay + 3, LACQ, 1)
    bd.rect(ax - 1, ay - 1, ax + 1, ay + 1, THREAD, 3)
    bd.px(ax - 1, ay - 1, THREAD, 5)
    bd.px(ax, ay - 1, THREAD, 4)
    bd.px(ax + 1, ay + 1, THREAD, 2)
    # thorax
    bd.rect(cx - 2, cy - 1 - rear // 2, cx + 2, cy + 2, LACQ, 2)
    bd.px(cx - 1, cy - 1 - rear // 2, LACQ, 4)
    bd.px(cx, cy - 1 - rear // 2, LACQ, 4)
    # the face: a chip of porcelain under a black fringe
    fx, fy = cx + 3, cy - 3 - rear + round(curl * 3)
    bd.rect(fx, fy, fx + 3, fy + 4, PORC, 5)
    bd.rect(fx + 3, fy + 2, fx + 3, fy + 4, PORC, 3)
    bd.rect(fx, fy, fx + 3, fy, LACQ, 2)
    bd.px(fx, fy + 1, LACQ, 2)
    bd.px(fx + 1, fy + 2, INK, 0)
    bd.px(fx + 3, fy + 2, PORTAL, 5 if anim != 'death' else 2)
    if anim == 'attack' and i == 1:
        bd.px(fx + 2, fy + 4, THREAD, 3)
    bd.outline()
    b.blit(bd)
    b.blit(legs(True))
    return b


def spiderling_frame(anim, i):
    return ghost(spiderling(anim, i).image(PAL), -1, -1, 0.25)


# --------------------------------------------------------------- the loom the cave has become

def wood_bar(b, x0, y0, x1, y1, ramp=WOOD):
    """A round bar seen from a little above: lit along the top, dark underneath."""
    hgt = y1 - y0 + 1
    for y in range(y0, y1 + 1):
        t = (y - y0) / max(1, hgt - 1)
        s = 4 if t < 0.2 else 3 if t < 0.55 else 2 if t < 0.85 else 1
        for x in range(x0, x1 + 1):
            ss = s
            if hsh(x * 7 + y * 3, 2) % 9 == 0:
                ss = max(1, s - 1)
            b.px(x, y, ramp, ss)


def beam_h(kind):
    """A length of the loom's beam along the top or bottom of the field (32 px, tiles end to end).
    0 bare, 1 wound with silk, 2 wound with crimson, 3 an end with its cap."""
    b = Buf(32, 14)
    wood_bar(b, 0, 3, 31, 10)
    if kind in (1, 2):
        ramp = SILK if kind == 1 else THREAD
        for x in range(4, 28):
            for y in range(2, 12):
                t = (y - 2) / 9.0
                s = 5 if t < 0.2 else 4 if t < 0.45 else 3 if t < 0.75 else 2
                if (x + (y // 2)) % 3 == 0:
                    s = max(1, s - 1)
                if x in (4, 27) and y in (2, 11):
                    continue
                b.px(x, y, ramp, s)
        # a loose end
        b.px(9, 12, ramp, 3)
        b.px(9, 13, ramp, 2)
    elif kind == 0:
        # pegs to tie off on
        for x in (7, 23):
            b.rect(x, 0, x + 1, 4, BONE, 4)
            b.px(x + 1, 1, BONE, 2)
            b.px(x + 1, 3, BONE, 2)
            b.px(x, 0, BONE, 5)
    elif kind == 3:
        b.rect(26, 2, 31, 11, BONE, 3)
        b.rect(26, 2, 31, 3, BONE, 5)
        b.rect(26, 10, 31, 11, BONE, 2)
        b.rect(28, 2, 28, 11, BONE, 2)
        for x in (7,):
            b.rect(x, 0, x + 1, 4, BONE, 4)
            b.px(x, 0, BONE, 5)
    b.outline()
    return b


def beam_v(kind):
    """The same beam running up the side of the field (32 px tall). 0 bare, 1 silk, 2 crimson."""
    b = Buf(12, 32)
    for x in range(2, 10):
        t = (x - 2) / 7.0
        s = 4 if t < 0.2 else 3 if t < 0.55 else 2 if t < 0.85 else 1
        for y in range(0, 32):
            ss = s
            if hsh(x * 5 + y * 11, 4) % 9 == 0:
                ss = max(1, s - 1)
            b.px(x, y, WOOD, ss)
    if kind in (1, 2):
        ramp = SILK if kind == 1 else THREAD
        for y in range(5, 27):
            for x in range(1, 11):
                t = (x - 1) / 9.0
                s = 5 if t < 0.2 else 4 if t < 0.45 else 3 if t < 0.75 else 2
                if (y + (x // 2)) % 3 == 0:
                    s = max(1, s - 1)
                b.px(x, y, ramp, s)
    else:
        for y in (8, 22):
            b.rect(9, y, 11, y + 1, BONE, 4)
            b.px(11, y + 1, BONE, 2)
    b.outline()
    return b


def cocoon(fr):
    """A cocoon on its distaff. 0, 1 hanging; 2, 3 ripe (something moving in it); 4 torn open; 5 slack."""
    W, H = 32, 50
    b = Buf(W, H)
    base = (12, 46)
    # the distaff: a crook of dark wood, shod with bone
    st = Buf(W, H)
    pts = [(12, 46), (12, 30), (12, 14), (13, 7), (17, 3), (22, 4), (24, 8)]
    limb(st, pts, 2, WOOD)
    st.rect(11, 43, 13, 46, BONE, 3)
    st.px(11, 43, BONE, 5)
    st.px(24, 9, BONE, 4)
    st.outline()
    b.blit(st)
    sway = 1 if fr in (1, 3) else 0
    cx, cy = 23 + sway, 26
    # the line it hangs by
    ln = Buf(W, H)
    strand(ln, [(24, 9), (cx, cy - 12)], SILK, 4)
    b.blit(ln)
    cc = Buf(W, H)
    if fr <= 3:
        ripe = fr >= 2
        rx, ry = (7.6, 12.2) if ripe else (6.4, 11.2)
        if fr == 3:
            rx += 0.8
        for y in range(H):
            for x in range(W):
                dy = (y - cy) / ry
                # a teardrop: narrow at the top where it is tied
                wide = rx * (0.55 + 0.45 * min(1.0, (dy + 1) * 0.9)) if dy < 0.2 else rx
                dx = (x - cx) / max(0.1, wide)
                if dx * dx + dy * dy > 1.0:
                    continue
                lit = -dx * 0.6 - dy * 0.5
                s = 3
                if lit > 0.25:
                    s = 4
                if lit > 0.62:
                    s = 5
                if lit < -0.3:
                    s = 2
                if lit < -0.72:
                    s = 1
                # the wrapping: turn on turn of silk, a line every few pixels
                band = (y * 2 + x + (3 if ripe else 0)) % 7
                if band == 0 and s > 1:
                    s -= 1
                cc.px(x, y, SILK, s)
                if ripe:
                    # what is inside shows through, and it has started to move
                    ix, iy = (x - cx - (1 if fr == 3 else 0)) / 3.6, (y - cy - 2) / 5.5
                    if ix * ix + iy * iy < 1.0 and band != 0 and (x + y) % 2 == 0:
                        cc.px(x, y, KHAKI, 2)
        if ripe:
            cc.px(cx - 1 + (1 if fr == 3 else 0), cy + 1, PORTAL, 5)
            cc.px(cx + 2 + (1 if fr == 3 else 0), cy + 1, PORTAL, 4)
        # ties at the neck
        cc.rect(cx - 2, cy - 12, cx + 1, cy - 11, THREAD, 3)
        cc.px(cx - 2, cy - 12, THREAD, 5)
        cc.outline()
        if fr == 3:
            # a needle is through the silk
            cc.px(cx + 8, cy + 5, BONE, 5)
            cc.px(cx + 9, cy + 6, BONE, 4)
            cc.px(cx + 10, cy + 8, STEEL, 5)
    elif fr == 4:
        # torn open from inside: the top still tied, the rest hanging in strips
        for y in range(cy - 11, cy + 2):
            dy = (y - cy) / 11.2
            wide = 6.4 * (0.55 + 0.45 * min(1.0, (dy + 1) * 0.9))
            for x in range(W):
                if abs(x - cx) <= wide:
                    s = 4 if x < cx - 1 else 3 if x < cx + 3 else 2
                    if (y * 2 + x) % 7 == 0:
                        s -= 1
                    cc.px(x, y, SILK, s)
        for (x0, ln_, s) in ((cx - 6, 9, 4), (cx - 3, 5, 3), (cx, 11, 3), (cx + 3, 6, 2), (cx + 5, 10, 2)):
            for j in range(ln_):
                cc.px(x0 + (1 if j > ln_ - 3 else 0), cy + 2 + j, SILK, s if j % 4 else s - 1)
        # the hollow it left
        for y in range(cy - 3, cy + 2):
            for x in range(cx - 3, cx + 3):
                if (x - cx + 0.5) ** 2 / 9.0 + (y - cy + 1) ** 2 / 6.0 < 1.0:
                    cc.px(x, y, INK, 1)
        cc.rect(cx - 2, cy - 12, cx + 1, cy - 11, THREAD, 3)
        cc.outline()
    else:
        # slack: nothing in it and nothing coming
        for j in range(20):
            wdt = 2 if j < 14 else 1
            for k in range(-wdt, wdt + 1):
                cc.px(cx + k + (1 if j > 10 else 0), cy - 11 + j, KHAKI, 3 if k < 0 else 2)
        cc.rect(cx - 2, cy - 12, cx + 1, cy - 11, THREAD, 2)
        cc.outline()
    b.blit(cc)
    return b


def needle(fr):
    """One of the needles that comes down out of the dark on its thread. The
    point is at the ground point. 0 as it lands, 1 standing in the floor, 2 and 3 drawn out again."""
    W, H = 20, 66
    b = Buf(W, H)
    cx = 9
    FLOOR = 61
    top = [3, 3, 3, 3][fr]
    bot = [FLOOR, FLOOR + 1, FLOOR - 9, FLOOR - 26][fr]
    top = bot - 56 if fr >= 2 else top
    top = max(0, top)
    nd = Buf(W, H)
    for y in range(top, bot + 1):
        t = (y - (bot - 58)) / 58.0
        half = 2 if t < 0.5 else 1 if t < 0.86 else 0
        for x in range(cx - half, cx + half + 1):
            k = x - cx
            if half == 2:
                s = 5 if k == -1 else 4 if k in (-2, 0) else 3 if k == 1 else 2
            elif half == 1:
                s = 5 if k == -1 else 4 if k == 0 else 2
            else:
                s = 5
            nd.px(x, y, BONE if t < 0.86 else STEEL, s)
    # the eye, and the thread through it
    if fr < 2:
        nd.rect(cx - 1, top + 3, cx, top + 7, INK, 1)
    nd.outline()
    b.blit(nd)
    if fr < 2:
        th = Buf(W, H)
        strand(th, [(cx, top + 5), (cx - 1, top + 1), (cx, 0)], THREAD, 4, alt=5)
        th.px(cx - 1, top + 5, THREAD, 4)
        th.px(cx, top + 6, THREAD, 3)
        b.blit(th)
    # the floor where it went in
    fl = Buf(W, H)
    for (dx, dy, s) in ((-4, 0, 1), (-3, 1, 1), (3, 0, 1), (5, 1, 1), (-6, 1, 1), (2, 2, 1), (-1, 2, 1)):
        fl.px(cx + dx, FLOOR + 1 + dy, INK, s)
    if fr == 0:
        for (dx, dy) in ((-7, -3), (6, -4), (-4, -6), (8, -1), (-9, 0)):
            fl.px(cx + dx, FLOOR + 1 + dy, STONE, 5)
    b.blit(fl)
    return b


def snag(fr):
    """Silk caught round the ankles."""
    b = Buf(18, 9)
    pts = [[(1, 6), (5, 3), (9, 5), (13, 3), (16, 6)], [(1, 5), (5, 5), (9, 3), (13, 5), (16, 4)]][fr]
    strand(b, pts, THREAD, 4, alt=3)
    strand(b, [(x, y + 2) for (x, y) in pts[1:4]], SILK, 4)
    b.px(pts[0][0], pts[0][1] + 1, THREAD, 2)
    b.px(pts[-1][0], pts[-1][1] + 1, THREAD, 2)
    return b


def dust_puff(fr):
    b = Buf(48, 20)
    rnd = random.Random(7)
    r = [8, 14, 19, 22][fr]
    n = [16, 14, 10, 6][fr]
    for k in range(n):
        a = k / float(n) * math.tau + 0.3
        x, y = 24 + math.cos(a) * r, 11 + math.sin(a) * r * 0.36
        sz = [2, 2, 1, 1][fr] + (1 if k % 3 == 0 and fr < 2 else 0)
        for dx in range(sz):
            for dy in range(sz if fr < 3 else 1):
                b.px(x + dx, y + dy - (fr if k % 2 else 0), STONE if k % 2 else KHAKI, 5 if dy == 0 else 4)
    return b


def floor_web(kind):
    """Old web on the cave floor (flat). 0 a full wheel, 1 a quarter for a corner, 2 a tatter."""
    W, H = (64, 44) if kind == 0 else (56, 40) if kind == 1 else (30, 20)
    b = Buf(W, H)
    rnd = random.Random(11 + kind)
    if kind == 0:
        c = (32, 22)
        spokes = [k / 11.0 * math.tau + 0.1 for k in range(11)]
        rmax = 29
    elif kind == 1:
        c = (2, 2)
        spokes = [0.02 + k * (math.pi / 2 - 0.04) / 5 for k in range(6)]
        rmax = 54
    else:
        c = (15, 10)
        spokes = [k / 6.0 * math.tau + 0.4 for k in range(6)]
        rmax = 13
    ends = []
    for k, a in enumerate(spokes):
        r = rmax * (0.72 + 0.28 * rnd.random())
        e = (c[0] + math.cos(a) * r, c[1] + math.sin(a) * r * 0.68)
        ends.append((a, r))
        strand(b, [c, e], SILK, 4, alt=3)
    # the rings, sagging between the spokes, with gaps where it has gone
    rings = [0.28, 0.5, 0.72, 0.92] if kind != 2 else [0.45, 0.85]
    for q in rings:
        for k in range(len(spokes) - (0 if kind != 1 else 1)):
            if rnd.random() < 0.22:
                continue
            a0, r0 = ends[k]
            a1, r1 = ends[(k + 1) % len(ends)]
            p0 = (c[0] + math.cos(a0) * r0 * q, c[1] + math.sin(a0) * r0 * q * 0.68)
            p1 = (c[0] + math.cos(a1) * r1 * q, c[1] + math.sin(a1) * r1 * q * 0.68)
            mid = ((p0[0] + p1[0]) / 2 + (c[0] - (p0[0] + p1[0]) / 2) * 0.12, (p0[1] + p1[1]) / 2 + (c[1] - (p0[1] + p1[1]) / 2) * 0.12)
            strand(b, curve([p0, mid, p1], 8), SILK, 3, alt=2)
    # the web is translucent on the floor: thin it
    for y in range(H):
        for x in range(W):
            if b.filled(x, y) and hsh(x * 31 + y * 17, kind) % 5 == 0:
                b.erase(x, y)
    return b


def drape():
    """Silk sheeted over a length of fence: hung thick at the top, ragged at the hem."""
    W, H = 34, 26
    b = Buf(W, H)
    for x in range(1, W - 1):
        top = 2 + (1 if x % 9 in (0, 1) else 0) + (1 if x in (1, W - 2) else 0)
        hem = 15 + int(4 * math.sin(x * 0.55) + 3 * math.sin(x * 0.21 + 1)) + (hsh(x, 3) % 3)
        for y in range(top, min(H - 1, hem)):
            t = (y - top) / max(1.0, hem - top)
            s = 4 if t < 0.25 else 3 if t < 0.7 else 2
            fold = math.sin(x * 0.9 + y * 0.12)
            if fold > 0.72:
                s = min(5, s + 1)
            elif fold < -0.78:
                s = max(1, s - 1)
            if t > 0.75 and (x + y) % 3 == 0:
                continue                           # worn through near the hem
            b.px(x, y, SILK, s)
    # a thread or two of crimson caught in it
    strand(b, [(6, 4), (11, 9), (15, 8)], THREAD, 3)
    strand(b, [(22, 5), (26, 11)], THREAD, 3)
    b.outline()
    return b


def bundle(kind):
    """Something wrapped and left. 0 lies on the floor and is the size of a person; 1 is small and stands."""
    if kind == 0:
        W, H = 40, 18
        b = Buf(W, H)
        for y in range(H):
            for x in range(W):
                dx = (x - 19.5) / 17.0
                # head, shoulders, tapering to the feet
                wide = 5.2 * (1.0 - 0.45 * max(0.0, dx)) * (0.72 if dx < -0.72 else 1.0)
                if abs(dx) > 1 or abs(y - 9) > wide * math.sqrt(max(0.0, 1 - dx * dx * 0.82)):
                    continue
                t = (y - 9) / max(1.0, wide)
                s = 5 if t < -0.6 else 4 if t < -0.1 else 3 if t < 0.5 else 2
                if (x * 2 + y) % 6 == 0:
                    s = max(1, s - 1)
                b.px(x, y, SILK, s)
        strand(b, [(8, 6), (9, 12)], THREAD, 3)
        strand(b, [(21, 5), (22, 13)], THREAD, 3)
        strand(b, [(31, 7), (31, 11)], THREAD, 3)
        b.outline()
        return b
    W, H = 18, 26
    b = Buf(W, H)
    for y in range(3, 23):
        t = (y - 3) / 19.0
        wide = 3.0 + 3.6 * math.sin(min(1.0, t * 1.15) * math.pi) ** 0.7
        for x in range(W):
            dx = (x - 8.5) / wide
            if abs(dx) > 1:
                continue
            s = 5 if dx < -0.55 else 4 if dx < -0.05 else 3 if dx < 0.55 else 2
            if (y * 2 + x) % 6 == 0:
                s = max(1, s - 1)
            b.px(x, y, SILK, s)
    strand(b, [(5, 9), (12, 10)], THREAD, 3)
    strand(b, [(5, 16), (12, 17)], THREAD, 3)
    # a boot it did not cover
    b.rect(7, 22, 11, 23, LEATHER, 2)
    b.px(7, 22, LEATHER, 4)
    b.outline()
    return b


def stalag(kind):
    W, H = [(14, 22), (20, 34), (30, 40)][kind]
    b = Buf(W, H)
    rnd = random.Random(31 + kind)
    spikes = [[(6, 20, 5.5, 19)], [(9, 31, 7.5, 29), (15, 31, 4, 13)], [(11, 37, 8.5, 35), (21, 37, 6.5, 23), (5, 37, 4, 12)]][kind]
    for (cx, base, half, hgt) in spikes:
        for j in range(hgt):
            t = j / float(hgt)
            wide = half * (1 - t) ** 0.85 + 0.4
            y = base - j
            for x in range(int(cx - wide), int(cx + wide) + 1):
                k = (x - cx) / max(0.5, wide)
                s = 5 if k < -0.6 else 4 if k < -0.15 else 3 if k < 0.4 else 2
                if j % 6 == 5 and s > 1:
                    s -= 1                          # the rings it grew in
                if rnd.random() < 0.06:
                    s = max(1, s - 1)
                b.px(x, y, STONE, s)
    # silk caught on it
    if kind >= 1:
        cx, base, half, hgt = spikes[0]
        strand(b, [(cx - 2, base - hgt + 6), (cx + 6, base - hgt + 13), (min(W - 2, cx + 9), base - 6)], SILK, 4, alt=3)
    b.outline()
    return b


def spool():
    b = Buf(16, 10)
    wood_bar(b, 1, 3, 14, 6)
    b.rect(4, 2, 11, 7, THREAD, 3)
    b.rect(4, 2, 11, 3, THREAD, 4)
    b.rect(4, 7, 11, 7, THREAD, 2)
    for x in (5, 8, 11):
        b.px(x, 4, THREAD, 2)
    b.rect(1, 2, 2, 7, BONE, 3)
    b.rect(13, 2, 14, 7, BONE, 3)
    b.px(1, 2, BONE, 5)
    b.px(13, 2, BONE, 5)
    b.outline()
    # a tail of thread
    b.px(12, 8, THREAD, 3)
    b.px(13, 9, THREAD, 3)
    b.px(15, 9, THREAD, 2)
    return b


def remains():
    """What is left: the legs drawn in, the shuttle split, the face in the dust in front of her."""
    return frame('death', 5)


def ground_shadow(w, h, alpha=96):
    """Her shadow on the cave floor: one flat ellipse with a hard edge, like the game's own."""
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    px = im.load()
    for y in range(h):
        for x in range(w):
            dx, dy = (x - (w - 1) / 2.0) / (w / 2.0), (y - (h - 1) / 2.0) / (h / 2.0)
            d = dx * dx + dy * dy
            if d <= 1.0:
                # a ragged rim one pixel deep keeps it from looking like a coin
                if d > 0.86 and (x + y) % 2 == 0:
                    continue
                px[x, y] = (23, 17, 27, alpha)
    return im


def floor_tile(kind):
    """The cave floor: worn stone, calm, with a seam or a pebble here and there
    and silk dust in the low places."""
    b = Buf(16, 16)
    b.rect(0, 0, 15, 15, DIRT, 3)
    # a few flecks, placed by hand so that the floor does not crawl
    flecks = [[(3, 4, 2), (11, 9, 2), (7, 13, 4), (13, 2, 4)],
              [(12, 12, 2), (2, 11, 4)],
              [(1, 2, 2), (9, 14, 2), (14, 7, 4)],
              [(13, 4, 2), (2, 13, 2)]][kind]
    for (x, y, s) in flecks:
        b.px(x, y, DIRT, s)
        if s == 2:
            b.px(x + 1, y, DIRT, 2)
    if kind == 1:
        # a shallow seam: dark along the lip, light where the stone turns up
        for (x, y) in ((2, 5), (3, 5), (4, 6), (5, 6), (6, 6), (7, 7), (8, 7), (9, 7), (10, 8)):
            b.px(x, y, DIRT, 2)
            b.px(x, y + 1, DIRT, 4)
    elif kind == 2:
        # flat pebbles
        for (x, y) in ((4, 9), (10, 3)):
            b.rect(x, y, x + 2, y + 1, DIRT, 4)
            b.px(x + 2, y + 1, DIRT, 3)
            b.rect(x, y + 2, x + 2, y + 2, DIRT, 2)
            b.px(x, y, DIRT, 5)
    elif kind == 3:
        # silk dust
        for (x, y) in ((4, 3), (5, 4), (6, 3), (9, 10), (10, 11), (11, 10), (10, 9)):
            b.px(x, y, DIRT, 5 if (x + y) % 2 else 4)
    return b


def build(pack):
    pack.ground = 'hollow'
    pack.boss('tessel', tessel_frame, ANIMS, FW, FH, (OX, GROUND), cols=16)
    pack.boss('tessel_frayed', frayed_frame, ANIMS, FW, FH, (OX, GROUND), cols=16)
    pack.enemy('tessel_spiderling', spiderling_frame, SPIDERLING_ANIMS, SW, SH, (SOX, SGROUND))
    for k in range(4):
        pack.prop('tessel_beam_h%d' % k, beam_h(k), (0, 12), pal=PAL)
    for k in range(3):
        pack.prop('tessel_beam_v%d' % k, beam_v(k), (6, 31), pal=PAL)
    pack.prop('tessel_cocoon', [cocoon(k) for k in range(6)], (12, 46), pal=PAL)
    pack.prop('tessel_needle', [needle(k) for k in range(4)], (9, 62), pal=PAL)
    pack.prop('tessel_snag', [snag(k) for k in range(2)], (9, 6), pal=PAL)
    pack.prop('tessel_dust', [dust_puff(k) for k in range(4)], (24, 11), pal=PAL)
    pack.prop('tessel_web_a', floor_web(0), (32, 22), pal=PAL)
    pack.prop('tessel_web_b', floor_web(1), (2, 2), pal=PAL)
    pack.prop('tessel_web_c', floor_web(2), (15, 10), pal=PAL)
    pack.prop('tessel_drape', drape(), (17, 22), pal=PAL)
    pack.prop('tessel_bundle_0', bundle(0), (20, 15), pal=PAL)
    pack.prop('tessel_bundle_1', bundle(1), (9, 23), pal=PAL)
    for k in range(3):
        pack.prop('tessel_stalag_%d' % k, stalag(k), ([7, 10, 14][k], [20, 31, 37][k]), pal=PAL)
    pack.prop('tessel_spool', spool(), (8, 6), pal=PAL)
    pack.prop('tessel_shadow', ground_shadow(92, 26), (46, 13))
    pack.prop('tessel_remains', remains(), (OX, GROUND), pal=PAL)
    pack.prop('tessel_remains_l', remains().flipped(), (FW - OX, GROUND), pal=PAL)
    for k in range(4):
        pack.tile('tessel_floor_%d' % k, floor_tile(k), pal=PAL)
