"""Grafter Wyle, Who Made Two Trees One (floor 5, The Grafted Rows).

An orchard keeper who has grafted himself onto his own three-legged picking
ladder: two rails with their rungs for front legs, the prop pole for a third,
every joint bound in grafting tape and weeping teal sap. A straw hat with a
beekeeper's veil, a gaunt body wound in tape, and one arm that ends in a
grafting knife as long as a person. He lives in the crowns of six great
trees, each made of two kinds that were never meant to share a trunk.

Sheets: `grafter` (the boss) and `grafter_scion` (the figures he cuts out of
the trunks). Props: the trees in three pairings (a trunk each: whole, notched,
nearly through; and a crown each, drawn separately so the game can thin it
when somebody stands behind it), stumps, what a felled tree leaves, roots and
thorns, the knives, the bough he drops, the clippings, fruit and thorns that
fly, leaves and tape in the air, the orchard's furniture and what is left of
him.

    python3 packs/grafter.py     prints where the eye is in every frame
                                 (the table in GrafterBoss.cs)

Frames of the boss that are drawn "in the tree" (work, notice, perch,
throws, cuts, leaps, landings) sit PERCH_Y pixels above the sheet's ground
point, so that the hanging pole has room; GrafterBoss.cs knows the number.
"""
import math, os, random, sys
if __name__ == '__main__':
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from PIL import Image
from core import *
from enemies import limb, ghost
from props import blob
from character import Skel


def Skel_limb(pts, w):
    """The pixels of a limb w wide along a polyline: (x, y, how far along, which column)."""
    return Skel._limb(None, pts, w, 0)

FW, FH = 120, 104
OX, G = 52, 98             # the ground point: under the ladder's apex
PERCH_Y = 30               # frames drawn in a tree sit this far above the ground point
L1, L2 = 21.0, 27.0        # a rail above and below its taped joint
KNIFE = 26

PAL = build_palette({
    LINEN: '#dbd1b0',      # grafting tape
    LEATHER: '#5e4735',    # what is under the tape: bark, more or less
    WOOD: '#b59c74',       # the ladder: ash, gone pale with weather
    STRAW: '#c9ad62',      # the hat
    DARK: '#3d3b48',       # the veil
    GREEN: '#7c9a3e',      # moss and the scion growing out of his shoulder
    STEEL: '#aeb8be',      # the knife
    BURLAP: '#7a6447',     # the apron
    RUST: '#8f4d36',       # the hatband
    DIRT: '#8a765a',
})


def pose(**kw):
    p = dict(
        air=False,              # drawn in the tree (PERCH_Y above the ground point)
        hip=(0, 44),            # the ladder's apex: x from the ground point, height above it
        lean=3, tors=17,        # shoulders ahead of the hips; length of the body
        near=(15, 0), far=(4, 1), pole=(-19, 2),      # feet: (x, lift)
        bend=(-1, -1, 1),       # which way each joint bows: -1 forward, 1 back
        head=(0, 0), tilt=0.0, hat=(0, 0), eye='lit', hatless=False,
        hand=(10, 9), ang=24.0, kfront=True, blade=True,      # the knife hand from the shoulder; where the blade points
        off=(-7, 10), item=None, off_front=False,             # the other hand; 'knife' when it holds one to throw
        flut=0,                 # the tape ends
        smear=None,             # the arc the blade just cut: (angle from, angle to)
        leaves=(),              # leaves in the air: (x, y, frame)
        dust=0,
        fold=0.0,               # the ladder closing (death)
        lines=0,                # speed lines behind him
        sap=0,                  # sap welling at the joints: 0 a bead, 1 running, 2 bright
    )
    p.update(kw)
    return p


# ------------------------------------------------------------------ parts

def ik(a, b, l1, l2, side):
    """The joint of a two-piece leg from a to b."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    d = math.hypot(dx, dy)
    if d < 0.01:
        return (a[0] + l1, a[1])
    ux, uy = dx / d, dy / d
    if d >= l1 + l2 - 0.05:
        return (a[0] + ux * l1, a[1] + uy * l1)
    x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    h = math.sqrt(max(0.0, l1 * l1 - x * x))
    return (a[0] + ux * x - uy * h * side, a[1] + uy * x + ux * h * side)


def stick(buf, a, b, ramp, lit, dim, w=2):
    """A straight length of timber, two pixels wide: a lit edge and a dark one."""
    n = int(max(abs(b[0] - a[0]), abs(b[1] - a[1])) * 2) + 1
    steep = abs(b[1] - a[1]) >= abs(b[0] - a[0])
    for i in range(n + 1):
        t = i / max(1, n)
        x = int(round(a[0] + (b[0] - a[0]) * t))
        y = int(round(a[1] + (b[1] - a[1]) * t))
        buf.px(x, y, ramp, lit)
        if w >= 2:
            if steep:
                buf.px(x + 1, y, ramp, dim)
            else:
                buf.px(x, y + 1, ramp, dim)


def along(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def joint(buf, k, sap, dark=0):
    """Tape wound round a joint, and what comes out of it."""
    x, y = int(round(k[0])), int(round(k[1]))
    buf.rect(x - 1, y - 1, x + 2, y + 1, LINEN, 3 - dark)
    buf.hline(x - 1, x + 1, y - 1, LINEN, 4 - dark)
    buf.px(x + 2, y + 1, LINEN, 2 - dark)
    buf.px(x, y, LINEN, 2 - dark)
    buf.px(x + 1, y, PORTAL, 5 if sap else 4)
    if sap >= 1:
        buf.px(x + 1, y + 2, PORTAL, 4)
        buf.px(x + 1, y + 3, PORTAL, 3)
    if sap >= 2:
        buf.px(x, y + 1, PORTAL, 5)
        buf.px(x - 1, y + 2, PORTAL, 4)


def rail(buf, hip, knee, foot, dark, sap, shoe=True):
    lit, dim = 4 - dark, 2 - dark
    stick(buf, hip, knee, WOOD, lit, max(1, dim))
    stick(buf, knee, foot, WOOD, lit, max(1, dim))
    fx, fy = int(round(foot[0])), int(round(foot[1]))
    if shoe:
        # the foot: worn round, green where it stands in wet grass
        buf.rect(fx - 1, fy - 1, fx + 2, fy, WOOD, max(1, 2 - dark))
        buf.px(fx - 1, fy - 1, WOOD, 3 - dark)
        buf.px(fx, fy - 3, GREEN, 3 - dark)
        buf.px(fx + 1, fy - 2, GREEN, 2)
    joint(buf, knee, sap, dark)


def rungs(buf, hn, kn, fn, hf, kf, ff, dark=1):
    """What is left of the rungs: whole where the rails are still close,
    snapped to stubs where his stride has pulled them apart."""
    marks = [(hn, kn, hf, kf, 0.42), (hn, kn, hf, kf, 0.86), (kn, fn, kf, ff, 0.3), (kn, fn, kf, ff, 0.58), (kn, fn, kf, ff, 0.84)]
    for n, (a0, a1, b0, b1, t) in enumerate(marks):
        pn, pf = along(a0, a1, t), along(b0, b1, t)
        d = math.hypot(pn[0] - pf[0], pn[1] - pf[1])
        if d <= 20:
            stick(buf, pf, pn, WOOD, 3, 1)
        else:
            ux, uy = (pn[0] - pf[0]) / d, (pn[1] - pf[1]) / d
            stick(buf, pf, (pf[0] + ux * 4, pf[1] + uy * 4), WOOD, 3, 1)
            stick(buf, (pn[0] - ux * 4, pn[1] - uy * 4), pn, WOOD, 3, 1)
            if n % 2 == 0 and d <= 34:
                # a strand of tape still holds the two ends together
                m = ((pn[0] + pf[0]) / 2, (pn[1] + pf[1]) / 2 + min(5, d * 0.14))
                for (u, v) in ((pf, m), (m, pn)):
                    k = int(max(abs(v[0] - u[0]), abs(v[1] - u[1]))) + 1
                    for i in range(0, k + 1, 2):
                        q = along(u, v, i / max(1, k))
                        buf.px(q[0], q[1], LINEN, 2)


def torso(buf, hip, sh, sap=0):
    """Gaunt and bent, wound in tape. The bark shows where the winding gaps."""
    hx, hy = int(round(hip[0])), int(round(hip[1]))
    sx, sy = int(round(sh[0])), int(round(sh[1]))
    n = max(4, hy - sy)
    for r in range(n + 1):
        t = r / n
        y = hy - r
        cx = hip[0] + (sh[0] - hip[0]) * (t ** 1.4) - 1.8 * math.sin(math.pi * t)       # the stoop
        hw = 2.2 + 1.3 * t
        x0, x1 = int(round(cx - hw)), int(round(cx + hw))
        for x in range(x0, x1 + 1):
            s = 3
            if x <= x0 + 1:
                s = 4
            if x >= x1 - 1:
                s = 2
            turn = (r + (x - x0) // 2) % 3
            if turn == 0:
                s -= 1                               # the edge of a turn of tape
            ramp = LINEN
            if r in (5, 6, 11) and x0 + 1 < x < x1 and (x + r) % 2 == 0:
                ramp, s = LEATHER, 2                 # a gap in the winding: bark
            buf.px(x, y, ramp, max(1, s))
    # the shoulders are wider than anything under them
    buf.rect(sx - 5, sy - 1, sx + 4, sy + 1, LINEN, 3)
    buf.hline(sx - 5, sx + 2, sy - 1, LINEN, 4)
    buf.hline(sx - 3, sx + 4, sy + 1, LINEN, 2)
    buf.px(sx + 4, sy, LINEN, 2)
    buf.px(sx - 5, sy - 1, LINEN, 5)
    buf.px(sx - 2, sy, LINEN, 2)
    buf.px(sx + 1, sy, LINEN, 2)
    # moss in the creases
    buf.px(sx - 3, sy + 3, GREEN, 3)
    buf.px(sx - 4, sy + 2, GREEN, 4)
    # the apron: a pruner's belt with small knives in it, and a stiff bib of sacking below
    buf.rect(hx - 3, hy - 6, hx + 4, hy - 5, LEATHER, 3)
    buf.hline(hx - 3, hx + 3, hy - 6, LEATHER, 4)
    for k in (-2, 0, 2):
        buf.px(hx + k, hy - 8, STEEL, 5)
        buf.px(hx + k, hy - 7, STEEL, 3)
    for j in range(0, 9):
        w0, w1 = hx - 2 - (1 if j > 1 else 0), hx + 4 + (1 if 1 < j < 7 else 0)
        for x in range(w0, w1 + 1):
            s = 3
            if x == w0:
                s = 4
            if x >= w1 - 1:
                s = 2
            if j == 8 and (x % 2):
                continue                             # the frayed hem
            if (x * 3 + j * 5) % 11 == 0:
                s -= 1
            buf.px(x, hy - 4 + j, BURLAP, max(1, s))
    # where he was joined to the ladder: it weeps through the sacking
    buf.px(hx + 1, hy - 1, PORTAL, 5)
    buf.px(hx + 2, hy, PORTAL, 4)
    buf.px(hx + 2, hy + 1, PORTAL, 3)
    if sap >= 1:
        buf.px(hx, hy + 2, PORTAL, 4)
        buf.px(hx - 1, hy, PORTAL, 4)
    if sap >= 2:
        buf.px(hx, hy - 2, PORTAL, 5)
        buf.px(hx + 1, hy + 3, PORTAL, 5)


def veil_head(buf, cx, by, tilt=0.0, eye='lit', hat=(0, 0), hatless=False):
    """The veil hangs in folds from the brim to the collar. Something looks out of it."""
    for j in range(11):
        y = by - j
        hw = 4 + int(round(3.2 * (j / 10.0) ** 0.6))
        for x in range(cx - hw, cx + hw + 1):
            s = 2
            if x <= cx - hw + 1:
                s = 3
            if x >= cx + hw - 1:
                s = 1
            if (x + y) % 2 == 0 and cx - hw + 1 < x < cx + hw - 1:
                s = max(1, s - 1)                       # the mesh
            buf.px(x, y, DARK, s)
    # folds catching the light
    for j in range(2, 10):
        buf.px(cx - 3 - (1 if j > 6 else 0), by - j, DARK, 4 if j % 2 else 3)
        if j > 3:
            buf.px(cx + 5 + (1 if j > 7 else 0), by - j, DARK, 2)
    # a face, or the shape of one, pressed against the mesh from inside
    for (dx, dy, s) in ((0, -8, 3), (1, -9, 3), (2, -9, 4), (3, -9, 3), (4, -8, 3), (0, -7, 3), (4, -7, 3), (0, -6, 3),
                        (1, -5, 3), (4, -5, 3), (1, -4, 3), (2, -3, 3), (3, -3, 3), (3, -4, 2), (2, -6, 3), (2, -7, 4), (1, -8, 4), (3, -8, 4)):
        buf.px(cx + dx, by + dy, DARK, s)
    buf.px(cx + 1, by - 7, INK, 0)                       # the socket that is only a socket
    if eye in ('lit', 'flare'):
        buf.px(cx + 3, by - 7, PORTAL, 5)
        buf.px(cx + 3, by - 6, PORTAL, 3)
        if eye == 'flare':
            buf.px(cx + 3, by - 8, PORTAL, 4)
            buf.px(cx + 4, by - 7, PORTAL, 5)
            buf.px(cx + 2, by - 7, PORTAL, 4)
            buf.px(cx + 3, by - 6, PORTAL, 4)
    elif eye == 'dim':
        buf.px(cx + 3, by - 7, PORTAL, 2)
    else:
        buf.px(cx + 3, by - 7, INK, 0)
    # gathered at the collar with a turn of tape
    buf.hline(cx - 4, cx + 4, by, LINEN, 3)
    buf.hline(cx - 4, cx + 1, by, LINEN, 4)
    buf.px(cx + 4, by, LINEN, 2)
    if hatless:
        buf.hline(cx - 6, cx + 6, by - 11, DARK, 3)
        return
    hat_at(buf, cx + hat[0], by - 11 + hat[1], tilt)


def hat_at(buf, cx, y0, tilt=0.0):
    """A straw hat, wide enough to carry the veil clear of the face."""
    def sl(x):
        return int(round((x - cx) * tilt))
    for x in range(cx - 12, cx + 13):
        d = abs(x - cx)
        y = y0 + sl(x)
        buf.px(x, y, STRAW, 4 if x < cx + 3 else 3)
        if d <= 11:
            buf.px(x, y + 1, STRAW, 2 if x < cx + 6 else 1)
        if d <= 10 and (x % 3 == 0):
            buf.px(x, y, STRAW, 3 if x < cx + 3 else 2)        # the plait
    buf.px(cx - 12, y0 + sl(cx - 12), STRAW, 5)
    for x in range(cx - 6, cx + 7):                           # the crown
        y = y0 + sl(x)
        top = 6 if abs(x - cx) <= 4 else 5
        for j in range(1, top + 1):
            s = 3
            if x <= cx - 4:
                s = 4
            if x >= cx + 4:
                s = 2
            if j == top:
                s = 5 if x < cx + 2 else 4
            buf.px(x, y - j, STRAW, s)
        buf.px(x, y - 1, RUST, 3 if x < cx + 3 else 2)        # the band
    buf.px(cx - 3, y0 + sl(cx - 3) - 4, STRAW, 5)
    # a broken straw standing out of the brim, and a sprig tucked in the band
    buf.px(cx + 12, y0 + sl(cx + 12) - 1, STRAW, 4)
    buf.px(cx + 5, y0 + sl(cx + 5) - 2, GREEN, 4)
    buf.px(cx + 6, y0 + sl(cx + 6) - 3, GREEN, 5)
    buf.px(cx + 7, y0 + sl(cx + 7) - 2, GREEN, 3)


def blade(buf, hand, ang, length=KNIFE):
    """A grafting knife grown to the length of a person: straight back, a
    bright edge, and the hooked beak of a pruning knife at the end."""
    a = math.radians(ang)
    d = (math.cos(a), math.sin(a))
    n = (-math.sin(a), math.cos(a))                # the side the edge is on
    for i2 in range(length * 2 + 1):
        i = i2 / 2.0
        t = i / length
        c = 3.2 * (max(0.0, t - 0.6) / 0.4) ** 2
        cx = hand[0] + d[0] * i + n[0] * c
        cy = hand[1] + d[1] * i + n[1] * c
        if i < 4:
            buf.px(cx, cy, LEATHER, 3)
            buf.px(cx + n[0], cy + n[1], LEATHER, 2)
            continue
        w = 3 if t < 0.62 else 2 if t < 0.9 else 1
        for k in range(w):
            s = 2 if k == 0 else 5 if k == w - 1 else 4
            if w == 1:
                s = 5
            if k == 0 and int(i) % 6 == 0 and w == 3:
                s = 3
            buf.px(cx + n[0] * (k - 0.5), cy + n[1] * (k - 0.5), STEEL, s)
    # the ferrule
    for k in (-1, 0, 1, 2):
        buf.px(hand[0] + d[0] * 4 + n[0] * k * 0.8, hand[1] + d[1] * 4 + n[1] * k * 0.8, BRASS, 4 if k < 1 else 2)


def arm(buf, sh, hand, side, dark=0, l1=10.0, l2=11.0):
    el = ik(sh, hand, l1, l2, side)
    limb(buf, [sh, el, hand], 2, LINEN, dark=dark)
    # turns of tape down the arm
    for t in (0.3, 0.62, 0.9):
        q = along(sh, el, t / 0.5) if t < 0.5 else along(el, hand, (t - 0.5) / 0.5)
        g = buf.get(int(round(q[0])), int(round(q[1])))
        if g:
            buf.px(q[0], q[1], LINEN, max(1, g[1] - 1))
    return el


def tape_tail(buf, x, y, n, f, droop=0.35, dark=0):
    """A loose end of tape."""
    for j in range(n):
        yy = y + int(round(j * droop + math.sin((j + f * 1.7) * 0.9) * 1.4))
        buf.px(x - j, yy, LINEN, (4 if j % 3 else 3) - dark)
        if j % 2 == 0:
            buf.px(x - j, yy + 1, LINEN, 2 - dark)


LEAF = [[".54.", "443.", ".3.."],
        ["....", "5443", ".33."],
        [".4..", "453.", ".43."],
        ["....", "3445", ".33."]]
LF = {'5': (GREEN, 5), '4': (GREEN, 4), '3': (GREEN, 2)}


# ------------------------------------------------------------------ the figure

def figure(p, key=None):
    b = Buf(FW, FH)
    g0 = G - (PERCH_Y if p['air'] else 0)
    hx, hy = OX + p['hip'][0], g0 - p['hip'][1]
    hip = (hx, hy)
    sh = (hx + p['lean'], hy - p['tors'])
    f = p['flut']
    sap = p['sap']
    fold = p['fold']

    def foot(v, base):
        x, lift = v
        return (OX + x * (1 - fold) + (p['hip'][0] + base) * fold, g0 - lift)
    fn, ff, fp = foot(p['near'], 4), foot(p['far'], 1), foot(p['pole'], -2)
    hn, hf, hp = (hx + 2, hy), (hx - 1, hy), (hx - 2, hy + 1)
    kn = ik(hn, fn, L1, L2, p['bend'][0])
    kf = ik(hf, ff, L1, L2, p['bend'][1])
    kp = ik(hp, fp, L1, L2, p['bend'][2])

    # speed lines
    for k in range(p['lines']):
        y = hy - 20 + k * 9 + (k * 5) % 4
        x1 = hx - 14 - (k * 7) % 9
        for x in range(x1 - 14 - (k * 3) % 8, x1):
            b.px(x, y, LINEN, 4 if (x + k) % 4 else 3)

    # the pole: the third leg, on the far side
    pl = Buf(FW, FH)
    stick(pl, hp, kp, WOOD, 2, 1)
    stick(pl, kp, fp, WOOD, 2, 1)
    px_, py_ = int(round(fp[0])), int(round(fp[1]))
    pl.px(px_, py_, STEEL, 4)                               # its iron spike
    pl.px(px_ + 1, py_, STEEL, 2)
    pl.px(px_, py_ - 1, STEEL, 3)
    joint(pl, kp, sap, 1)
    pl.outline()
    b.blit(pl)
    # the far rail and the rungs
    fr = Buf(FW, FH)
    rungs(fr, hn, kn, fn, hf, kf, ff)
    rail(fr, hf, kf, ff, 1, sap)
    fr.outline()
    b.blit(fr)
    # the far arm
    shf = (sh[0] - 3, sh[1] + 1)
    hof = (sh[0] + p['off'][0], sh[1] + p['off'][1])

    def off_arm(dark):
        a_ = Buf(FW, FH)
        arm(a_, shf, hof, -1, dark=dark, l1=9.0, l2=10.0)
        ox_, oy_ = int(round(hof[0])), int(round(hof[1]))
        a_.rect(ox_ - 1, oy_ - 1, ox_ + 1, oy_ + 1, LEATHER, 3)       # a hand like a knot of root
        a_.px(ox_ - 1, oy_ - 1, LEATHER, 4)
        a_.px(ox_ + 1, oy_ + 1, LEATHER, 2)
        if p['item'] == 'knife':
            for j in range(1, 10):
                a_.px(ox_ - (1 if j > 5 else 0), oy_ - 1 - j, STEEL, 5 if j > 2 else 3)
                if 2 < j < 8:
                    a_.px(ox_ - 1 - (1 if j > 5 else 0), oy_ - 1 - j, STEEL, 3)
            a_.px(ox_ - 2, oy_ - 12, LINEN, 5)                         # the glint
            a_.px(ox_ - 3, oy_ - 12, LINEN, 5)
            a_.px(ox_ - 2, oy_ - 13, LINEN, 5)
            a_.px(ox_ - 2, oy_ - 11, LINEN, 5)
            a_.px(ox_ - 1, oy_ - 12, LINEN, 5)
        a_.outline()
        b.blit(a_)
    if not p['off_front']:
        off_arm(1)
    # tape ends streaming off his back
    tt = Buf(FW, FH)
    tape_tail(tt, int(sh[0]) - 6, int(sh[1]), 10, f, 0.15)
    tape_tail(tt, int(hx) - 4, int(hy) - 5, 7, f + 2, 0.45)
    tt.outline()
    b.blit(tt)
    # the near rail
    nr = Buf(FW, FH)
    rail(nr, hn, kn, fn, 0, sap)
    nr.outline()
    b.blit(nr)
    # the knife arm, when it reaches across behind the body
    shn = (sh[0] + 3, sh[1] + 1)
    hand = (sh[0] + p['hand'][0], sh[1] + p['hand'][1])

    def knife_arm():
        ar = Buf(FW, FH)
        if p['blade']:
            blade(ar, hand, p['ang'])
        if p['smear']:
            a0, a1 = p['smear']
            n = int(abs(a1 - a0) / 3) + 2
            for k in range(n + 1):
                aa = math.radians(a0 + (a1 - a0) * k / n)
                u = k / n
                if u > 0.2:
                    ar.px(hand[0] + math.cos(aa) * KNIFE, hand[1] + math.sin(aa) * KNIFE, LINEN, 5)
                if u > 0.45:
                    ar.px(hand[0] + math.cos(aa) * (KNIFE - 1), hand[1] + math.sin(aa) * (KNIFE - 1), STEEL, 5)
                if u > 0.55 and k % 2 == 0:
                    ar.px(hand[0] + math.cos(aa) * (KNIFE - 7), hand[1] + math.sin(aa) * (KNIFE - 7), LINEN, 4)
        arm(ar, shn, hand, -1)
        hx2, hy2 = int(round(hand[0])), int(round(hand[1]))
        ar.rect(hx2 - 1, hy2 - 1, hx2 + 1, hy2 + 1, LINEN, 3)          # the graft: there is no hand
        ar.px(hx2 - 1, hy2 - 1, LINEN, 4)
        ar.px(hx2 + 1, hy2 + 1, LINEN, 2)
        ar.px(hx2, hy2, PORTAL, 5)
        ar.px(hx2 + 1, hy2, PORTAL, 4 if sap < 2 else 5)
        if sap >= 1:
            ar.px(hx2, hy2 + 2, PORTAL, 4)
        ar.outline()
        b.blit(ar)
    if not p['kfront']:
        knife_arm()
    # the body
    tr = Buf(FW, FH)
    torso(tr, hip, sh, sap)
    # a scion that took: it grows out of his shoulder
    sx, sy = int(round(sh[0])), int(round(sh[1]))
    for (dx, dy, r_, s_) in ((-4, -2, WOOD, 2), (-5, -3, WOOD, 2), (-6, -5, WOOD, 3), (-6, -4, WOOD, 2),
                             (-7, -6, GREEN, 4), (-8, -5, GREEN, 3), (-5, -6, GREEN, 5), (-7, -3, GREEN, 3)):
        tr.px(sx + dx, sy + dy, r_, s_)
    tr.outline()
    b.blit(tr)
    # the head
    hd = Buf(FW, FH)
    cx, by = sx + 2 + p['head'][0], sy - 2 + p['head'][1]
    veil_head(hd, cx, by, p['tilt'], p['eye'], p['hat'], p['hatless'])
    hd.outline()
    b.blit(hd)
    if key is not None:
        EYES[key] = (cx + 3 - OX, by - 6 - G)
    if p['off_front']:
        off_arm(0)
    if p['kfront']:
        knife_arm()
    for (x, y, fr_) in p['leaves']:
        lf = Buf(FW, FH)
        lf.stamp(OX + int(x), G + int(y), LEAF[fr_ % 4], LF)
        lf.outline()
        b.blit(lf)
    if p['dust']:
        for k in range(p['dust'] * 5):
            aa = k * 0.83
            rr = 5 + (k * 7) % (5 + p['dust'] * 4)
            b.px(OX + 6 + math.cos(aa) * rr * 2.0, g0 - 1 - abs(math.sin(aa)) * rr * 0.6, DIRT, 5 if k % 2 else 4)
    return b


EYES = {}


# ------------------------------------------------------------------ animation

def frame_pose(anim, i):
    def air(**kw):
        d = dict(air=True, hip=(0, 12), tors=16, lean=2, near=(26, -3), far=(-24, -3), pole=(-2, -34), bend=(-1, 1, 1),
                 hand=(11, 8), ang=58.0, off=(-6, 12))
        d.update(kw)
        return pose(**d)

    # ---- in the tree
    if anim == 'work':
        # bent over a branch, sawing: the last ordinary thing he does
        k = (0, 2, 4, 2)[i]
        return air(lean=6, head=(3, 3), tilt=0.1, hand=(9 + k, 9 + k // 2), ang=62, off=(13, 5), off_front=True,
                   flut=i, eye='dim', leaves=((24, -PERCH_Y - 6 + i * 3, i),) if i % 2 else ())
    if anim == 'notice':
        return air(lean=(6, 3, 1)[i], head=((3, 3), (1, 0), (0, -1))[i], tilt=(0.1, 0.0, -0.05)[i],
                   hand=((11, 10), (11, 8), (10, 6))[i], ang=(62, 50, 36)[i], off=((13, 5), (-3, 10), (-6, 11))[i],
                   off_front=i == 0, eye=('dim', 'lit', 'flare')[i], flut=i, hip=(0, (13, 13, 14)[i]))
    if anim == 'perch':
        return air(hip=(0, 13 + (0, 0, 1, 1)[i]), head=(0, (0, 1, 0, 0)[i]), hand=(11, 8 + (0, 1, 1, 0)[i]),
                   ang=58 + (0, 2, 3, 1)[i], pole=(-2 + (0, 1, 0, -1)[i], -33), flut=i)
    if anim == 'perch_hit':
        return air(lean=-2, head=(-2, -1), hat=(-1, -1), tilt=-0.1, hand=(12, 4), ang=30, off=(-9, 6), flut=2, hip=(-1, 12))
    if anim == 'throw_wind':
        return air(lean=(-1, -3)[i], head=(-1, 0), off=((-9, -9), (-12, -8))[i], item='knife', eye='flare',
                   hand=(11, 9), ang=64, flut=i, hip=(-1, 13))
    if anim == 'throw':
        return air(lean=(3, 6, 4)[i], head=((1, 0), (2, 1), (1, 0))[i], off=((7, -9), (15, 1), (10, 7))[i], off_front=True,
                   item='knife' if i == 0 else None, hand=((9, 10), (7, 11), (9, 10))[i], ang=(70, 78, 66)[i], flut=i + 1,
                   hip=((1, 13), (2, 12), (1, 13))[i])
    if anim == 'cut_wind':
        return air(lean=(0, -2)[i], hand=((6, -9), (3, -11))[i], ang=(-78, -104)[i], head=(0, (-1, -2)[i]), tilt=-0.06,
                   off=((2, -6), (0, -9))[i], off_front=True, eye='flare', flut=i, hip=(0, (14, 15)[i]))
    if anim == 'cut':
        return air(lean=(4, 7, 6)[i], hand=((13, -2), (11, 10), (10, 10))[i], ang=(-24, 74, 82)[i],
                   smear=((-104, -24), (-24, 74), None)[i], head=((1, 0), (3, 3), (2, 2))[i], tilt=(0.0, 0.12, 0.08)[i],
                   off=((-6, 4), (-8, 9), (-7, 11))[i], flut=i + 1, hip=(0, (13, 11, 12)[i]),
                   leaves=((26, -PERCH_Y - 2, 1), (18, -PERCH_Y + 8, 2)) if i == 1 else ())
    if anim == 'leap_wind':
        return air(hip=(0, (10, 7)[i]), lean=(4, 6)[i], tors=(15, 14)[i], head=(1, (1, 2)[i]), hand=((9, 6), (5, 3))[i],
                   ang=(30, 10)[i], near=(21, -3), far=(-19, -3), pole=(-6, (-30, -27)[i]), eye='flare', flut=i)
    if anim == 'leap':
        return air(hip=(0, 16), lean=9, tors=16, near=((-6, -24), (-9, -22))[i], far=((-17, -20), (-20, -17))[i],
                   pole=((-27, -9), (-28, -5))[i], bend=(1, 1, 1), hand=(13, 1 + i), ang=(4, 8)[i], off=(-9, 2 - i),
                   head=(2, 1), tilt=0.1, flut=i * 2, lines=2)
    if anim == 'land':
        return air(hip=(0, (6, 9, 12)[i]), tors=(14, 15, 16)[i], lean=(6, 4, 3)[i], near=((24, -3), (22, -3), (20, -3))[i],
                   far=((-22, -3), (-20, -3), (-18, -3))[i], pole=((-10, -26), (-5, -31), (-3, -33))[i],
                   head=((2, 3), (1, 1), (0, 0))[i], tilt=(0.12, 0.05, 0.0)[i], hand=((12, 11), (11, 10), (11, 9))[i],
                   ang=(84, 76, 64)[i], off=((-10, 6), (-8, 10), (-6, 12))[i], flut=i,
                   leaves=(((-30, -PERCH_Y - 14, 0), (28, -PERCH_Y - 18, 1), (-18, -PERCH_Y + 4, 2), (34, -PERCH_Y - 2, 3)),
                           ((-36, -PERCH_Y - 8, 1), (34, -PERCH_Y - 12, 2), (-22, -PERCH_Y + 10, 3)), ())[i])
    if anim == 'fall':
        # out of the tree, legs over head
        return air(hip=((-2, 16), (-4, 12))[i], lean=(-7, -10)[i], tors=15, near=((16, 34), (20, 26))[i], far=((0, 40), (4, 36))[i],
                   pole=((-18, 30), (-22, 22))[i], bend=(-1, -1, 1), head=((-2, 0), (-3, 1))[i], tilt=-0.2, hat=((-3, -5), (-5, -9))[i],
                   hand=((10, -6), (12, -9))[i], ang=(-40, -70)[i], off=((-10, -6), (-11, -9))[i], eye='dim', flut=i * 2,
                   leaves=((10, -PERCH_Y - 40, i), (-24, -PERCH_Y - 30, i + 1)))

    # ---- on the ground
    if anim == 'idle':
        return pose(hip=(0, 44 - (0, 0, 1, 1)[i]), head=(0, (0, 0, 1, 0)[i]), hand=(10, 9 + (0, 0, 1, 1)[i]),
                    ang=24 + (0, 1, 2, 1)[i], flut=i, off=(-6, 13 + (0, 1, 1, 0)[i]))
    if anim == 'walk':
        def step(base, amp, off, hgt):
            ph = math.tau * (i / 6.0 + off)
            return (base - round(amp * math.cos(ph)), round(max(0.0, math.sin(ph)) * hgt))
        return pose(hip=((0, 1, 1, 0, 1, 1)[i] + 1, 43 + (0, 1, 0, 0, 1, 0)[i]), lean=4,
                    near=step(15, 8, 0.0, 7), far=step(4, 8, 0.5, 7), pole=step(-19, 7, 0.25, 6),
                    head=(1, (0, 0, 1, 0, 0, 1)[i]), hand=(10, 8 + (0, 1, 2, 1, 0, 1)[i]), ang=20 + (0, 3, 5, 3, 0, 2)[i],
                    off=(-6 + (0, 1, 2, 1, 0, -1)[i], 13), flut=i)
    if anim == 'crouch':
        return pose(hip=(0, (32, 27)[i]), lean=(4, 6)[i], tors=16, near=(21, 0), far=(8, 1), pole=(-23, 2),
                    hand=((7, -2), (4, -5))[i], ang=(-50, -72)[i], head=(1, (1, 2)[i]), eye='flare', flut=i, off=(-8, 9))
    if anim == 'gland':
        return pose(hip=(0, (20, 30, 40)[i]), lean=(7, 5, 3)[i], tors=(15, 16, 17)[i], near=((27, 0), (22, 0), (17, 0))[i],
                    far=((12, 1), (8, 1), (5, 1))[i], pole=((-30, 2), (-25, 2), (-21, 2))[i], hand=((12, 12), (11, 10), (10, 9))[i],
                    ang=(86, 60, 34)[i], head=((2, 3), (1, 1), (0, 0))[i], tilt=(0.12, 0.05, 0)[i], dust=(3, 2, 0)[i], flut=i,
                    off=((-10, 8), (-8, 11), (-6, 13))[i])
    if anim == 'dash_wind':
        return pose(hip=((-3, 35), (-5, 31))[i], lean=(8, 10)[i], tors=16, near=(19, 0), far=(9, 1), pole=((-25, 2), (-27, 2))[i],
                    hand=((4, 7), (0, 8))[i], ang=(2, -2)[i], head=(2, (2, 3)[i]), tilt=0.1, eye='flare', off=((-9, 6), (-11, 5))[i],
                    flut=i, sap=1)
    if anim == 'dash':
        return pose(hip=(5, (36, 35)[i]), lean=12, tors=16, near=((4, 3), (0, 5))[i], far=((-8, 5), (-11, 3))[i],
                    pole=((-30, 9), (-32, 7))[i], bend=(1, 1, 1), hand=(14, 5), ang=(-2, 1)[i], head=(3, 3), tilt=0.14,
                    off=(-12, 2 + i), flut=i * 2, lines=3, eye='flare', sap=1)
    if anim == 'skid':
        return pose(hip=((-2, 37), (-1, 40))[i], lean=(-1, 1)[i], near=((24, 0), (20, 0))[i], far=((13, 1), (9, 1))[i],
                    pole=((-12, 2), (-16, 2))[i], hand=((11, -3), (11, 4))[i], ang=(-62, -10)[i], smear=((0, -62), None)[i],
                    head=(0, 0), dust=(3, 1)[i], flut=i + 1, off=(-9, 9))
    if anim == 'gthrow_wind':
        return pose(lean=(0, -2)[i], head=(-1, 0), off=((-9, -8), (-11, -6))[i], item='knife', eye='flare', hand=(10, 10), ang=40, flut=i,
                    hip=(-1, 43))
    if anim == 'gthrow':
        return pose(lean=(4, 7, 5)[i], head=((1, 0), (2, 1), (1, 0))[i], off=((7, -9), (15, 1), (10, 7))[i], off_front=True,
                    item='knife' if i == 0 else None, hand=((9, 10), (7, 11), (9, 10))[i], ang=(46, 58, 40)[i], flut=i + 1,
                    hip=((1, 43), (2, 42), (1, 43))[i])
    if anim == 'tired':
        return pose(hip=(1, (37, 36)[i]), lean=8, tors=15, near=(18, 0), far=(6, 1), pole=(-22, 2), head=(2, (4, 5)[i]), tilt=0.16,
                    hand=(9, 13), ang=86, off=(-2, (13, 14)[i]), eye='dim', flut=i * 2, sap=2)
    if anim == 'hit':
        return pose(lean=-1, hip=(-2, 43), head=(-2, -1), hat=(-1, -1), tilt=-0.12, hand=(12, 5), ang=6, off=(-10, 7), flut=2)
    if anim in ('stunned', 'getup'):
        if anim == 'stunned':
            u = 0.0
        else:
            u = (0.3, 0.6, 0.85)[i]

        def mix(a, b):
            return a + (b - a) * u

        def mix2(a, b):
            return (mix(a[0], b[0]), mix(a[1], b[1]))
        j = i if anim == 'stunned' else 0
        return pose(hip=(0, round(mix(9, 44))), lean=round(mix(6, 3)), tors=round(mix(14, 17)), near=mix2((31, 0), (15, 0)),
                    far=mix2((-27, 0), (4, 1)), pole=mix2((-12, 12), (-19, 2)) if u < 0.5 else mix2((-25, 2), (-19, 2)),
                    bend=(-1, 1 if u < 0.5 else -1, 1), head=(round(mix(3, 0)), round(mix(5 + j, 0))), tilt=mix(0.22, 0.0),
                    hat=(round(mix(2, 0)), round(mix(1, 0))), hand=(round(mix(12, 10)), round(mix(11, 9))), ang=mix(6 + j * 3, 24),
                    off=(round(mix(-9, -6)), round(mix(11, 13))), eye=('dim', 'dark')[j] if anim == 'stunned' else 'lit', flut=i * 2,
                    sap=2 if anim == 'stunned' else 1)
    if anim == 'death':
        if i == 0:
            return pose(lean=-3, hip=(-2, 44), head=(-2, -2), hat=(-2, -3), tilt=-0.18, hand=(12, 0), ang=-30, off=(-11, 2),
                        eye='flare', flut=1, sap=2)
        if i == 1:
            return pose(lean=-1, hip=(-7, 46), fold=0.55, head=(-1, 0), hat=(-3, -8), tilt=-0.3, hand=(10, 6), ang=50, off=(-8, 8),
                        eye='lit', flut=2, sap=2, bend=(-1, -1, 1))
        return pose(lean=1, hip=(-15, 48), fold=1.0, head=(0, 2), hatless=True, hand=(7, 12), ang=84, off=(-4, 13), eye='dim',
                    flut=3, sap=2, bend=(-1, -1, 1))
    return pose()


ANIMS = [('work', 4, 5, True), ('notice', 3, 6, False), ('perch', 4, 4, True), ('perch_hit', 1, 6, False),
         ('throw_wind', 2, 6, False), ('throw', 3, 12, False), ('cut_wind', 2, 6, False), ('cut', 3, 12, False),
         ('leap_wind', 2, 6, False), ('leap', 2, 8, True), ('land', 3, 9, False), ('fall', 2, 6, True),
         ('idle', 4, 4, True), ('walk', 6, 9, True), ('crouch', 2, 6, False), ('gland', 3, 9, False),
         ('dash_wind', 2, 6, False), ('dash', 2, 12, True), ('skid', 2, 7, False),
         ('gthrow_wind', 2, 6, False), ('gthrow', 3, 12, False), ('tired', 2, 3, True), ('hit', 1, 6, False),
         ('stunned', 2, 3, True), ('getup', 3, 8, False), ('death', 6, 5, False)]


def remains_buf(stage=2):
    """What is left: an ordinary picking ladder lying closed in the grass,
    a drift of tape that has let go of whatever it held, the hat, the empty
    veil, and the knife standing where it fell. stage 0 is the moment it
    lands (dust, tape still in the air), 2 is settled."""
    b = Buf(FW, FH)
    # the ladder, closed: two rails and their rungs, whole again, and the pole beside it
    ld = Buf(FW, FH)
    a0, a1 = (OX - 42, G - 9), (OX + 12, G - 14)
    b0, b1 = (OX - 39, G), (OX + 15, G - 5)
    for k in range(1, 8):
        t = k / 8.0 - 0.03
        stick(ld, along(a0, a1, t), along(b0, b1, t), WOOD, 3, 1)
    stick(ld, a0, a1, WOOD, 4, 2)
    stick(ld, b0, b1, WOOD, 4, 2)
    for (q, s) in ((along(a0, a1, 0.44), 0), (along(b0, b1, 0.44), 0)):
        joint(ld, q, 0)
    ld.px(a0[0], a0[1] - 1, GREEN, 3)
    ld.px(b0[0] + 1, b0[1] - 1, GREEN, 4)
    ld.outline()
    pl = Buf(FW, FH)
    p0, p1 = (OX - 45, G - 13), (OX + 6, G - 19)
    stick(pl, p0, p1, WOOD, 2, 1)
    pl.px(p0[0], p0[1], STEEL, 4)
    pl.px(p0[0] - 1, p0[1], STEEL, 3)
    joint(pl, along(p0, p1, 0.5), 0, 1)
    pl.outline()
    b.blit(pl)
    b.blit(ld)
    # the knife, point down in the ground
    kn = Buf(FW, FH)
    kx, ky = OX + 38, G
    for j in range(0, 17):
        w = 1 if j < 2 else 2 if j < 6 else 3
        for k in range(w):
            kn.px(kx - k + (1 if j > 12 else 0), ky - j, STEEL, 5 if k == 0 else 3 if k == w - 1 else 4)
    kn.rect(kx - 3, ky - 18, kx + 2, ky - 17, BRASS, 3)
    kn.hline(kx - 3, kx + 1, ky - 18, BRASS, 4)
    kn.rect(kx - 2, ky - 23, kx + 1, ky - 19, LEATHER, 3)
    kn.vline(kx - 2, ky - 23, ky - 19, LEATHER, 4)
    kn.px(kx - 1, ky - 24, LINEN, 4)                      # a turn of tape still on the grip
    kn.px(kx, ky - 24, LINEN, 3)
    kn.px(kx, ky - 21, PORTAL, 4)
    kn.outline()
    b.blit(kn)
    # the tape, in a drift where the body was
    up = (2 - stage) * 2
    tp = Buf(FW, FH)
    cx, cy, rx, ry = OX + 20, G - 5 - up // 2, 13.0, 6.0 + up
    for y in range(int(cy - ry) - 1, G + 2):
        for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
            dx, dy = (x - cx) / rx, (y - cy) / ry
            if dx * dx + dy * dy > 1.0 or y > G:
                continue
            s = 3
            if dy < -0.3 and dx < 0.3:
                s = 4
            if dx > 0.45 or dy > 0.45:
                s = 2
            c = (x * 2 + y * 3) % 7                      # loops lying over one another
            if c == 0:
                s -= 1
            if c == 3 and s == 4:
                s = 5
            tp.px(x, y, LINEN, max(1, s))
    for (x, y) in ((cx - 4, cy - 1), (cx + 5, cy + 1), (cx - 8, cy + 2)):
        tp.px(x, y, LEATHER, 2)                           # bark, where there is still some of him
        tp.px(x + 1, y, LEATHER, 3)
    tp.px(cx + 1, cy - 2, PORTAL, 4)
    tp.px(cx + 2, cy - 1, PORTAL, 3)
    # ends of tape that came off the ladder
    for (x0, y0, n, f, d) in ((OX + 34, G - 2, 6, 3, -0.1), (OX + 2, G + 2, 7, 2, 0.1)):
        tape_tail(tp, x0, y0, n, f, d)
    tp.outline()
    b.blit(tp)
    # the veil, empty
    vl = Buf(FW, FH)
    vx, vy = OX + 9, G - 4
    for j in range(6):
        hw = (6, 7, 7, 6, 5, 3)[j]
        for x in range(vx - hw, vx + hw + 1):
            s = 2 if x < vx + 2 else 1
            if x <= vx - hw + 1:
                s = 3
            if (x + j) % 2 == 0:
                s = max(1, s - 1)
            vl.px(x, vy - j + (1 if x > vx + 3 else 0), DARK, s)
    vl.px(vx - 3, vy - 4, DARK, 4)
    vl.px(vx - 1, vy - 2, DARK, 4)
    vl.outline()
    b.blit(vl)
    # the hat, on top of it all
    ht = Buf(FW, FH)
    hat_at(ht, OX + 17, G - 13 - up * 2, 0.16)
    ht.outline()
    b.blit(ht)
    # windfall leaves
    for k, (x, y) in enumerate(((-40, 1), (30, 3), (-12, 4), (44, -3))):
        lf = Buf(FW, FH)
        lf.stamp(OX + x, G + y - 3, LEAF[(k + stage) % 4], LF)
        lf.outline()
        b.blit(lf)
    if stage < 2:
        for k in range(18):
            aa = k * 0.7
            rr = 16 + (k * 7) % 14 + (1 - stage) * 4
            b.px(OX + 6 + math.cos(aa) * rr * 1.6, G - 2 - abs(math.sin(aa)) * rr * 0.5, DIRT, 5 if k % 2 else 4)
    return b


def boss_frame(anim, i):
    if anim == 'death' and i >= 3:
        if i == 5:
            img = remains_buf(1).image(PAL)
        else:
            # the closed ladder goes over like a ladder does
            base = figure(frame_pose('death', 2)).image(PAL)
            img = base.rotate(-(32, 66)[i - 3], resample=Image.NEAREST, center=(OX - 14, G))
        return ghost(img, -2, -1, 0.26)
    p = frame_pose(anim, i)
    b = figure(p, (anim, i))
    return ghost(b.image(PAL), -2, -1, 0.26)


# ------------------------------------------------------------------ the trees

TW, TH = 104, 100
TOX, TG = 52, 93           # the ground point: the middle of the foot of the trunk
SEAT = 46                  # how far up he sits (GrafterBoss.cs: PerchH)

# Each tree is two kinds on one stock. The left kind is drawn in the GREEN
# ramp with OLIVE bark, the right kind in the GRASS ramp with RUST bark, and
# every pairing gets its own palette. Fruit: RED on the left, BRASS on the right.
TREES = [
    # apple and cherry in blossom
    dict(pal={GREEN: '#5d9440', GRASS: '#d992a8', OLIVE: '#8a8f86', RUST: '#7d4436', RED: '#c8402f', BRASS: '#f3d9df',
              WOOD: '#6f5540', LINEN: '#dbd1b0'},
         fruit=(4, 3), seed=11, bare=(False, False)),
    # copper beech and plum
    dict(pal={GREEN: '#c0702c', GRASS: '#3f7a5c', OLIVE: '#6a5a50', RUST: '#4f4a52', RED: '#f0b04a', BRASS: '#7a4a92',
              WOOD: '#74593f', LINEN: '#dbd1b0'},
         fruit=(0, 4), seed=23, bare=(False, False)),
    # quince and a silver thing that has nearly given up
    dict(pal={GREEN: '#a3ad3c', GRASS: '#93a79a', OLIVE: '#77664a', RUST: '#b9b7a8', RED: '#e9c93a', BRASS: '#dfe8dc',
              WOOD: '#6a5440', LINEN: '#dbd1b0'},
         fruit=(4, 0), seed=37, bare=(False, True)),
]
TREE_PALS = [build_palette(t['pal']) for t in TREES]


def bark(buf, x, y, ramp, s, k):
    """One pixel of bark: the grain is drawn in, not sprinkled."""
    if k % 5 == 0:
        s -= 1
    buf.px(x, y, ramp, max(1, min(5, s)))


def trunk(buf, cut=0):
    """The stock, the union bound in tape, and the two leaders that grew from it."""
    # the stock: wide at the foot, with roots running out
    for y in range(TG - 30, TG + 1):
        t = (TG - y) / 30.0
        hw = 6.0 + 4.5 * (1 - t) ** 2.2 + (1.5 if t < 0.08 else 0)
        x0, x1 = int(round(TOX - hw)), int(round(TOX + hw))
        for x in range(x0, x1 + 1):
            u = (x - x0) / max(1, x1 - x0)
            s = 4 if u < 0.22 else 3 if u < 0.6 else 2
            if u > 0.86:
                s = 1
            bark(buf, x, y, WOOD, s, (x * 3 + (y // 2) * 5 + (x - x0) // 3) % 5 + (0 if (y + x // 2) % 6 < 4 else 1))
    for (rx_, ry_, n, sgn) in ((-10, TG - 2, 6, -1), (9, TG - 1, 7, 1), (-5, TG + 1, 3, -1)):
        for k in range(n):
            buf.px(TOX + rx_ + sgn * k, ry_ + (k // 3), WOOD, 3 if sgn < 0 else 2)
            buf.px(TOX + rx_ + sgn * k, ry_ + (k // 3) + 1, WOOD, 2 if sgn < 0 else 1)
    # a knot, and moss on the weather side
    buf.rect(TOX - 3, TG - 14, TOX - 1, TG - 12, WOOD, 1)
    buf.px(TOX - 2, TG - 13, WOOD, 2)
    for (dx, dy) in ((-7, -6), (-8, -4), (-7, -3), (-6, -9), (-9, -1)):
        buf.px(TOX + dx, TG + dy, GREEN, 2)
    # the two leaders
    for side, ramp in ((-1, OLIVE), (1, RUST)):
        pts = [(TOX + side * 3, TG - 28), (TOX + side * 8, TG - 38), (TOX + side * 15, TG - 50)]
        for (x, y, t, u) in Skel_limb(pts, 7):
            s = [4, 4, 3, 3, 2, 2, 1][min(u, 6)]
            bark(buf, x, y, ramp, s, (x + y * 2) % 5 if side < 0 else (x * 2 + y) % 5)
            if side > 0 and (y % 4 == 0) and u in (1, 2, 3):
                buf.px(x, y, ramp, 1)                     # the rings a cherry has
            if side < 0 and (x + y) % 7 == 0 and u > 1:
                buf.px(x, y, INK, 1)                      # and the ticks of the other
    # the union: turn on turn of tape, and what the tape cannot hold in
    for j in range(7):
        y = TG - 33 + j
        hw = 7 + (1 if j in (2, 3, 4) else 0)
        for x in range(TOX - hw, TOX + hw + 1):
            s = 3
            if x < TOX - hw + 3:
                s = 4
            if x > TOX + hw - 3:
                s = 2
            if (x + j * 2) % 4 == 0:
                s -= 1
            buf.px(x, y, LINEN, max(1, s))
    buf.hline(TOX - 6, TOX + 2, TG - 33, LINEN, 5)
    for (dx, dy, s) in ((1, -30, 5), (2, -29, 5), (2, -28, 4), (2, -26, 4), (2, -25, 3), (3, -23, 4), (-4, -31, 4), (-4, -27, 3), (6, -30, 3)):
        buf.px(TOX + dx, TG + dy, PORTAL, s)
    buf.px(TOX - 9, TG - 28, LINEN, 4)                    # a loose end
    buf.px(TOX - 10, TG - 27, LINEN, 3)
    buf.px(TOX - 10, TG - 26, LINEN, 3)
    if cut:
        # the notch: pale heartwood, wider every time
        d = (0, 5, 10)[cut]
        for j in range(-d // 2 - 1, d // 2 + 2):
            y = TG - 10 + j
            w = int(round((d + 1) * (1 - abs(j) / (d / 2.0 + 1.5))))
            edge = max((x for x in range(TOX, TOX + 14) if buf.filled(x, y)), default=TOX + 7)
            for k in range(max(0, w)):
                x = edge - k
                buf.px(x, y, STRAW, 3 if j < 0 else 4 if j == 0 else 5)
            if w > 0:
                buf.px(edge - w, y, WOOD, 1)
                buf.erase(edge, y) if abs(j) < 2 and cut == 2 else None
        for k, (dx, dy) in enumerate(((13, 0), (16, -1), (12, 2), (18, 1), (15, 3), (20, -1), (10, 3), (22, 2))[:cut * 4]):
            buf.px(TOX + dx, TG + dy, STRAW, 5 if k % 2 else 4)
            buf.px(TOX + dx + 1, TG + dy, STRAW, 3)
        if cut == 2:
            for j in range(6):                            # it has begun to go
                buf.px(TOX - 2 + (j % 2), TG - 12 - j, INK, 1)


def crown(side, t, sway=0):
    """One kind's half of the head of the tree, as a list of lumps (back to front)."""
    rnd = random.Random(t['seed'] * 7 + (1 if side > 0 else 0))
    c = TOX + side * 21
    lumps = [(c + side * 4, 46, 17, 11), (c - side * 8, 44, 14, 10), (c + side * 14, 38, 13, 11), (c - side * 2, 34, 17, 12),
             (c - side * 13, 30, 12, 10), (c + side * 8, 26, 15, 11), (c - side * 4, 20, 15, 10), (c + side * 4, 14, 12, 8),
             (c - side * 12, 39, 10, 8)]
    out = []
    for (x, y, rx, ry) in lumps:
        out.append((x + rnd.randint(-2, 2) + sway, y + rnd.randint(-1, 1), rx, ry * 1.12))
    return out


def tree(n, cut=0, parts='all'):
    t = TREES[n]
    b = Buf(TW, TH)
    rnd = random.Random(t['seed'])
    if parts in ('all', 'trunk'):
        tr = Buf(TW, TH)
        trunk(tr, cut)
        # boughs reaching into each crown
        for side, ramp in ((-1, OLIVE), (1, RUST)):
            for (pts, w) in (([(TOX + side * 14, TG - 49), (TOX + side * 24, TG - 58), (TOX + side * 32, TG - 60)], 3),
                             ([(TOX + side * 13, TG - 48), (TOX + side * 12, TG - 62), (TOX + side * 16, TG - 72)], 3),
                             ([(TOX + side * 24, TG - 57), (TOX + side * 28, TG - 68), (TOX + side * 26, TG - 76)], 2),
                             ([(TOX + side * 9, TG - 40), (TOX + side * 22, TG - 44), (TOX + side * 34, TG - 48)], 2)):
                limb(tr, pts, w, ramp)
            if t['bare'][0 if side < 0 else 1]:
                for (pts, w) in (([(TOX + side * 32, TG - 60), (TOX + side * 40, TG - 66), (TOX + side * 44, TG - 74)], 2),
                                 ([(TOX + side * 16, TG - 72), (TOX + side * 20, TG - 80), (TOX + side * 18, TG - 86)], 2),
                                 ([(TOX + side * 26, TG - 76), (TOX + side * 34, TG - 82), (TOX + side * 38, TG - 80)], 1),
                                 ([(TOX + side * 34, TG - 48), (TOX + side * 42, TG - 50), (TOX + side * 46, TG - 56)], 1),
                                 ([(TOX + side * 40, TG - 66), (TOX + side * 46, TG - 64)], 1),
                                 ([(TOX + side * 20, TG - 80), (TOX + side * 26, TG - 86)], 1)):
                    limb(tr, pts, w, ramp)
        tr.outline(ramp_override=INK)
        b.blit(tr)
    if parts == 'trunk':
        return b
    b = Buf(TW, TH) if parts == 'crown' else b
    # the hollow where the two heads meet: deep shade, and the place he sits
    hl = Buf(TW, TH)
    for (cx, cy, rx, ry, ramp) in ((TOX - 5, 36, 10, 12, GREEN), (TOX + 6, 34, 10, 12, GRASS)):
        for y in range(int(cy - ry), int(cy + ry) + 1):
            for x in range(int(cx - rx), int(cx + rx) + 1):
                if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0:
                    hl.px(x, y, ramp, 1 if (x * 3 + y * 5) % 7 else 2)
    hl.outline()
    b.blit(hl)
    # the two crowns, lump by lump, the far ones first; they mingle where they meet
    both = []
    for side, ramp, fr, fruit in ((-1, GREEN, RED, t['fruit'][0]), (1, GRASS, BRASS, t['fruit'][1])):
        bare = t['bare'][0 if side < 0 else 1]
        for k, l in enumerate(crown(side, t)):
            if bare and k not in (0, 3, 5, 8):
                continue
            both.append((k, side, ramp, fr, fruit, bare, l))
    both.sort(key=lambda v: (v[0], v[1]))
    for (k, side, ramp, fr, fruit, bare, (cx, cy, rx, ry)) in both:
        if bare:
            rx, ry = rx * 0.62, ry * 0.6
        cn = Buf(TW, TH)
        blob(cn, cx, cy, rx, ry, ramp, t['seed'] * 31 + k * 2 + (side > 0), 0.16)
        # leaves catching the light, in sprays rather than specks
        for _ in range(5):
            lx, ly = cx + rnd.randint(-int(rx) + 2, 2), cy + rnd.randint(-int(ry) + 1, 0)
            if cn.filled(lx, ly) and cn.filled(lx + 2, ly + 1):
                cn.px(lx, ly, ramp, 5)
                cn.px(lx + 1, ly, ramp, 5)
                cn.px(lx + 1, ly + 1, ramp, 4)
                cn.px(lx - 1, ly + 1, ramp, 4)
        # and the dark between the sprays
        for _ in range(4):
            lx, ly = cx + rnd.randint(-2, int(rx) - 2), cy + rnd.randint(0, int(ry) - 2)
            if cn.filled(lx, ly) and cn.filled(lx + 1, ly + 1):
                cn.px(lx, ly, ramp, 1)
                cn.px(lx + 1, ly, ramp, 1)
                cn.px(lx, ly + 1, ramp, 2)
        if fruit and k in (0, 2, 3, 5, 6):
            for _ in range(2 if k % 2 else 1):
                ax, ay = cx + rnd.randint(-int(rx) + 3, int(rx) - 4), cy + rnd.randint(-int(ry) + 3, int(ry) - 3)
                if cn.filled(ax, ay) and cn.filled(ax + 1, ay + 1):
                    cn.px(ax, ay, fr, 5)
                    cn.px(ax + 1, ay, fr, fruit)
                    cn.px(ax, ay + 1, fr, fruit - 1 if fruit > 2 else 3)
                    cn.px(ax + 1, ay + 1, fr, 2)
        cn.outline()
        b.blit(cn)
    # something small that should not be on a tree
    b.px(TOX - 22 + rnd.randint(-3, 3), 30 + rnd.randint(-3, 3), PORTAL, 5)
    b.px(TOX + 24 + rnd.randint(-3, 3), 24 + rnd.randint(-3, 3), PORTAL, 4)
    return b


def stump(n, fresh=True):
    """What a felled tree leaves: the foot of the stock, a pale cut face and the hinge that tore."""
    b = Buf(TW, TH)
    tr = Buf(TW, TH)
    trunk(tr, 0)
    for y in range(0, TG - 11):
        for x in range(TW):
            tr.erase(x, y)
    for x in range(TW):
        if abs(x - TOX) > 13:
            for y in range(0, TG - 3):
                tr.erase(x, y)
    # the cut face, seen from above: rings
    cx, cy = TOX, TG - 12
    for y in range(cy - 4, cy + 4):
        for x in range(cx - 9, cx + 10):
            dx, dy = (x - cx) / 8.6, (y - cy + 0.5) / 3.6
            d = dx * dx + dy * dy
            if d > 1.0:
                continue
            s = 4
            if d > 0.72:
                s = 3
            if 0.3 < d < 0.42 or 0.08 < d < 0.13:
                s = 3
            if dx < -0.2 and dy < -0.1 and d < 0.7:
                s = 5
            tr.px(x, y, STRAW, s)
    tr.px(cx, cy, STRAW, 2)
    # the hinge: a ragged fin of splinters along one side
    for k, hgt in enumerate((2, 4, 3, 6, 4, 2)):
        for j in range(hgt):
            tr.px(cx - 8 + k, cy - 3 - j + abs(k - 3) // 2, STRAW, 5 if j == hgt - 1 else 3)
    if fresh:
        tr.px(cx + 3, cy + 1, PORTAL, 5)
        tr.px(cx + 4, cy + 1, PORTAL, 4)
        tr.px(cx + 6, cy + 3, PORTAL, 4)
        tr.px(cx + 6, cy + 5, PORTAL, 3)
    tr.outline(ramp_override=INK)
    b.blit(tr)
    return b


def crop(buf, x0, y0, x1, y1):
    out = Buf(x1 - x0, y1 - y0)
    out.blit(buf, dx=-x0, dy=-y0)
    return out


def log(n):
    """Flat on the ground where the head of the tree came down: a length of
    one leader, snapped boughs, and a drift of both kinds of leaf."""
    t = TREES[n]
    rnd = random.Random(t['seed'] + 100)
    b = Buf(72, 34)
    # the drift
    for k in range(46):
        x, y = rnd.randint(4, 66), rnd.randint(5, 30)
        if ((x - 36) / 34.0) ** 2 + ((y - 18) / 14.0) ** 2 > 1.0:
            continue
        ramp = GREEN if x < 36 + rnd.randint(-8, 8) else GRASS
        if t['bare'][1] and ramp == GRASS and k % 2:
            continue
        b.px(x, y, ramp, rnd.choice((2, 3, 3, 4)))
        b.px(x + 1, y, ramp, rnd.choice((3, 4, 5)))
        if k % 3 == 0:
            b.px(x, y + 1, ramp, 2)
    lg = Buf(72, 34)
    # the leader, lying
    for x in range(18, 50):
        for j in range(7):
            s = (4, 4, 3, 3, 2, 2, 1)[j]
            bark(lg, x, 13 + j + (1 if x > 36 else 0), OLIVE if n != 1 else RUST, s, (x * 2 + j * 3) % 5)
    for y in range(13, 21):                       # the torn end
        lg.px(17 - (y % 3), y, STRAW, 4 if y < 17 else 3)
        lg.px(18, y, STRAW, 5 if y < 16 else 4)
    lg.rect(42, 13, 45, 20, LINEN, 3)             # a turn of tape still round it
    lg.vline(42, 13, 20, LINEN, 4)
    lg.px(44, 16, PORTAL, 5)
    lg.px(44, 18, PORTAL, 3)
    for (pts, w) in (([(50, 16), (58, 12), (64, 6)], 2), ([(56, 13), (62, 16), (67, 15)], 1), ([(30, 13), (26, 7), (20, 4)], 2),
                     ([(26, 7), (30, 3)], 1), ([(34, 20), (38, 26), (46, 29)], 2)):
        limb(lg, pts, w, OLIVE if n != 1 else RUST)
    lg.outline(ramp_override=INK)
    b.blit(lg)
    # leaves over it, and the fruit that came down with them
    for k in range(9):
        x, y = rnd.randint(10, 60), rnd.randint(6, 28)
        ramp = GREEN if k % 2 else GRASS
        b.px(x, y, ramp, 4)
        b.px(x + 1, y, ramp, 5)
        b.px(x, y + 1, ramp, 2)
    for k in range(3):
        x, y = rnd.randint(8, 62), rnd.randint(22, 30)
        fr = RED if t['fruit'][0] else BRASS
        if t['fruit'][0] or t['fruit'][1]:
            b.px(x, y, fr, 5)
            b.px(x + 1, y, fr, 3)
            b.px(x, y + 1, fr, 3)
            b.px(x + 1, y + 1, fr, 2)
    return b


def leaf_frames(n):
    """Leaves in the air: two frames of each kind."""
    out = []
    for ramp in (GREEN, GRASS):
        for k in (0, 2):
            b = Buf(7, 6)
            b.stamp(1, 1, LEAF[k], {'5': (ramp, 5), '4': (ramp, 4), '3': (ramp, 2)})
            b.outline()
            out.append(b)
    return out


def tuft_frames(n):
    """A spray of leaves drawn over his feet, so that he sits in the tree and not on it."""
    out = []
    for ramp, sd in ((GREEN, 3), (GRASS, 4)):
        b = Buf(22, 14)
        blob(b, 10, 8, 8, 4.5, ramp, TREES[n]['seed'] + sd, 0.16)
        blob(b, 6, 6, 5, 3.5, ramp, TREES[n]['seed'] + sd + 9, 0.16)
        b.px(5, 4, ramp, 5)
        b.px(6, 4, ramp, 5)
        b.px(11, 6, ramp, 5)
        b.outline()
        out.append(b)
    return out


def shade():
    """The dark under a great tree. Flat, a little see-through, hard-edged."""
    w, h = 104, 40
    img = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    px = img.load()
    for y in range(h):
        for x in range(w):
            dx, dy = (x - w / 2 + 0.5) / (w / 2 - 1), (y - h / 2 + 0.5) / (h / 2 - 1)
            d = dx * dx + dy * dy + 0.05 * math.sin(x * 0.7) * math.cos(y * 0.9)
            if d <= 1.0:
                px[x, y] = (30, 26, 38, 66)
            if d <= 0.55:
                px[x, y] = (30, 26, 38, 92)
    return img


# ------------------------------------------------------------------ roots, thorns, knives

ROOT_PAL = build_palette({WOOD: '#7a5c44', DIRT: '#6c5a46', LINEN: '#dbd1b0'})


def root_frames():
    """A root humping the soil up: asleep (two shapes), then with the sap moving in it."""
    out = []
    for lit in (0, 1):
        for v in (0, 1):
            b = Buf(14, 10)
            # broken soil either side
            for (x, y, s) in ((1, 7, 2), (2, 8, 1), (11, 7, 2), (12, 8, 1), (4, 8, 1), (9, 8, 2), (0, 8, 1), (13, 7, 1)):
                b.px(x, y, DIRT, s)
            r = Buf(14, 10)
            for x in range(2, 12):
                top = 6 - int(round(math.sin((x - 2) / 9.0 * math.pi) * (3 if v == 0 else 2))) + (1 if v and x in (5, 6) else 0)
                for y in range(top, 8):
                    s = 4 if y == top else 3 if y == top + 1 else 2
                    if x > 9:
                        s -= 1
                    r.px(x, y, WOOD, max(1, s))
            r.px(4 + v * 3, 6, WOOD, 1)                     # a crack
            if lit:
                for x in range(3, 11, 2):
                    r.px(x, 6 - (1 if 4 < x < 9 else 0), PORTAL, 5)
                r.px(6, 4 if v == 0 else 5, PORTAL, 5)
                r.px(7, 6, PORTAL, 4)
            else:
                r.px(6 + v, 5, PORTAL, 3)
            r.outline(ramp_override=INK)
            b.blit(r)
            out.append(b)
    return out


def thorn_frames():
    """The root comes up: a hooked spike with thorns on it, soil flying, then back down."""
    out = []
    for k, hgt in enumerate((7, 15, 22, 21, 12)):
        b = Buf(18, 28)
        g = 24
        r = Buf(18, 28)
        for j in range(hgt):
            t = j / 22.0
            cx = 9 + math.sin(t * 2.6) * 2.5 - t * 1.5
            w = 3 if j < hgt * 0.45 else 2 if j < hgt * 0.8 else 1
            for u in range(w):
                x = int(round(cx - w / 2.0 + u + 0.5))
                s = 4 if u == 0 else 2 if u == w - 1 and w > 1 else 3
                r.px(x, g - j, WOOD, s)
            if j in (6, 12, 17) and j < hgt - 2:
                sgn = -1 if j != 12 else 1
                x = int(round(cx)) + sgn * 2
                r.px(x, g - j, WOOD, 3)
                r.px(x + sgn, g - j - 1, LINEN, 4)          # the thorn's pale point
        tipx = int(round(9 + math.sin(hgt / 22.0 * 2.6) * 2.5 - hgt / 22.0 * 1.5))
        r.px(tipx, g - hgt, LINEN, 5)
        if k in (2, 3):
            r.px(tipx, g - hgt + 3, PORTAL, 5)
            r.px(tipx, g - hgt + 6, PORTAL, 4)
            r.px(tipx + 1, g - 9, PORTAL, 4)
        r.outline(ramp_override=INK)
        b.blit(r)
        # the soil it broke
        for (x, y, s) in ((4, g, 2), (5, g + 1, 1), (13, g, 2), (12, g + 1, 1), (7, g + 1, 2), (10, g + 1, 2), (3, g + 1, 1), (14, g + 1, 1)):
            b.px(x, y, DIRT, s)
        if k < 3:
            for q in range(4):
                b.px(3 + q * 4 + (k % 2), g - 3 - k * 2 - (q % 2) * 2, DIRT, 4 if q % 2 else 3)
        out.append(b)
    return out


def knife_frames():
    """A small grafting knife, turning over in the air."""
    out = []
    for k in range(4):
        b = Buf(15, 15)
        a = math.radians(k * 45)
        d = (math.cos(a), math.sin(a))
        nrm = (-d[1], d[0])
        for i2 in range(-12, 13):
            i = i2 / 2.0
            x, y = 7 + d[0] * i, 7 + d[1] * i
            if i < -2:
                b.px(x, y, LEATHER, 3)
                b.px(x + nrm[0], y + nrm[1], LEATHER, 2)
            elif i < -1:
                b.px(x, y, BRASS, 4)
                b.px(x + nrm[0], y + nrm[1], BRASS, 3)
            else:
                b.px(x, y, STEEL, 5)
                if i < 4.5:
                    b.px(x + nrm[0], y + nrm[1], STEEL, 3)
        b.outline()
        out.append(b)
    return out


def knife_stuck():
    b = Buf(11, 14)
    for j in range(8):
        b.px(5 - j // 3, 11 - j, STEEL, 5)
        b.px(6 - j // 3, 11 - j, STEEL, 3)
    b.rect(2, 2, 4, 3, BRASS, 4)
    b.px(4, 3, BRASS, 2)
    b.rect(1, 0, 2, 1, LEATHER, 3)
    b.px(2, 1, LEATHER, 2)
    b.outline()
    for (x, y) in ((3, 12), (7, 12), (5, 13), (8, 11)):
        b.px(x, y, DIRT, 2)
    return b


def bough_frames():
    """The bough he saws off over your head: coming down, and where it lies."""
    out = []
    pal_ramp = GREEN
    for k in (0, 1):
        b = Buf(48, 30)
        br = Buf(48, 30)
        if k == 0:
            limb(br, [(6, 20), (20, 16), (40, 18)], 3, OLIVE)
            limb(br, [(20, 16), (26, 8)], 2, OLIVE)
            limb(br, [(30, 17), (36, 24)], 2, OLIVE)
            br.px(5, 19, STRAW, 5)
            br.px(5, 20, STRAW, 4)
            br.px(5, 21, STRAW, 4)
        else:
            limb(br, [(4, 22), (22, 20), (44, 22)], 3, OLIVE)
            limb(br, [(22, 20), (30, 14)], 2, OLIVE)
            br.px(3, 21, STRAW, 5)
            br.px(3, 22, STRAW, 4)
            br.px(3, 23, STRAW, 4)
        br.outline(ramp_override=INK)
        b.blit(br)
        lumps = ((14, 12, 8, 6), (26, 9, 9, 6), (36, 13, 8, 6), (30, 20, 7, 4), (20, 19, 6, 4)) if k == 0 else \
                ((12, 19, 8, 4), (26, 16, 10, 5), (38, 20, 7, 4), (30, 23, 8, 3))
        for q, (cx, cy, rx, ry) in enumerate(lumps):
            cn = Buf(48, 30)
            blob(cn, cx, cy, rx, ry, pal_ramp, 50 + q + k * 9, 0.16)
            cn.px(cx - 2, cy - 2, pal_ramp, 5)
            cn.px(cx - 1, cy - 2, pal_ramp, 5)
            cn.outline()
            b.blit(cn)
        b.px(24, 12, RED, 5)
        b.px(25, 12, RED, 3)
        b.px(24, 13, RED, 3)
        out.append(b)
    return out


def cutmark_frames():
    """The shape he scores into a trunk: first only scored, then lit, then an empty doorway."""
    shape = ["....3333....",
             "...3....3...",
             "..3......3..",
             "..3......3..",
             "..3......3..",
             "...3....3...",
             ".333....333.",
             "3..........3",
             "3..........3",
             "3..........3",
             "3..........3",
             "3..........3",
             "3..........3",
             "3..........3",
             "3..........3",
             "3..........3",
             ".3........3.",
             ".3........3.",
             ".3........3.",
             ".3........3.",
             ".3..3333..3.",
             ".3..3..3..3.",
             ".3..3..3..3.",
             ".3333..3333."]
    out = []
    for k in range(3):
        b = Buf(14, 26)
        if k == 2:
            # hollow: fill the inside
            for j, row in enumerate(shape):
                xs = [i for i, ch in enumerate(row) if ch == '3']
                for x in range(min(xs), max(xs) + 1):
                    if j >= 20 and 5 <= x <= 6:
                        continue
                    b.px(x + 1, j + 1, INK, 0 if (x + j) % 5 else 1)
            b.stamp(1, 1, shape, {'3': (STRAW, 3)})
            b.px(5, 4, PORTAL, 3)
        else:
            b.stamp(1, 1, shape, {'3': (STRAW, 4) if k == 0 else (PORTAL, 5)})
            if k == 1:
                for (x, y) in ((6, 1), (0, 12), (13, 12), (6, 25)):
                    b.px(x, y, LINEN, 5)
        out.append(b)
    return out


# ------------------------------------------------------------------ the orchard's furniture

ORCH_PAL = build_palette({GRASS: '#6f8452', GREEN: '#5d9440', WOOD: '#8a6c48', LINEN: '#dbd1b0', RED: '#c8402f', BRASS: '#e9c93a',
                          STRAW: '#c9ad62', DIRT: '#7d6a50', OLIVE: '#77664a', BURLAP: '#9a8258'})


def turf(w, h, seed):
    """A patch of the old orchard sward, flat on the soil: mown, with a ragged edge."""
    rnd = random.Random(seed)
    b = Buf(w, h)
    cx, cy = w / 2.0 - 0.5, h / 2.0 - 0.5
    for y in range(h):
        for x in range(w):
            dx, dy = (x - cx) / (w / 2.0 - 1), (y - cy) / (h / 2.0 - 1)
            edge = 1.0 + 0.16 * math.sin(x * 0.55 + seed) + 0.12 * math.cos(y * 0.9 + x * 0.21 + seed * 2)
            d = dx * dx + dy * dy
            if d > edge * 0.86:
                continue
            s = 3
            if d > edge * 0.7 and (x + y) % 2 == 0:
                continue                                  # the edge breaks up into the soil
            if d > edge * 0.6:
                s = 2
            b.px(x, y, GRASS, s)
    for _ in range(w * h // 46):
        x, y = rnd.randint(3, w - 5), rnd.randint(3, h - 3)
        if b.filled(x, y) and b.filled(x + 2, y) and b.filled(x + 1, y + 1):
            b.px(x, y - 1, GRASS, 4)
            b.px(x + 1, y, GRASS, 4)
            b.px(x + 2, y - 1, GRASS, 4)
            b.px(x + 1, y + 1, GRASS, 2)
    for _ in range(w * h // 150):
        x, y = rnd.randint(4, w - 5), rnd.randint(3, h - 4)
        if b.filled(x, y):
            b.px(x, y, STRAW if rnd.random() < 0.5 else LINEN, 4)      # a daisy, a buttercup
    return b


def litter(seed, ramps):
    rnd = random.Random(seed)
    b = Buf(28, 14)
    for _ in range(11):
        x, y = rnd.randint(1, 24), rnd.randint(1, 11)
        if ((x - 13) / 13.0) ** 2 + ((y - 6) / 6.0) ** 2 > 1:
            continue
        ramp = rnd.choice(ramps)
        b.px(x, y, ramp, rnd.choice((3, 4)))
        b.px(x + 1, y, ramp, 5)
        b.px(x, y + 1, ramp, 2)
    return b


def windfall(seed):
    """Fruit that fell and was left."""
    rnd = random.Random(seed)
    b = Buf(26, 14)
    for k in range(4):
        x, y = rnd.randint(2, 21), rnd.randint(2, 10)
        fr = RED if (k + seed) % 3 else BRASS
        ap = Buf(26, 14)
        ap.rect(x, y, x + 2, y + 2, fr, 3)
        ap.px(x, y, fr, 5)
        ap.px(x + 1, y, fr, 4)
        ap.px(x + 2, y + 2, fr, 2)
        ap.px(x + 1, y - 1, WOOD, 2)
        if k == 1:
            ap.px(x + 2, y + 1, DIRT, 1)                  # gone soft
            ap.px(x + 1, y + 2, PORTAL, 4)
        ap.outline()
        b.blit(ap)
    return b


def basket():
    """A picking basket, half full."""
    b = Buf(20, 18)
    for y in range(7, 16):
        hw = 7 - (y - 7) // 4
        for x in range(10 - hw, 10 + hw + 1):
            s = 4 if x < 7 else 3 if x < 12 else 2
            if (x + y) % 3 == 0:
                s -= 1
            if y % 3 == 0:
                s = max(1, s - 1)
            b.px(x, y, STRAW, s)
    b.hline(2, 18, 6, STRAW, 4)
    b.hline(3, 17, 7, STRAW, 2)
    for x in range(5, 16):                                # the handle
        b.px(x, 3 - int(round(math.sin((x - 5) / 10.0 * math.pi) * 2)), STRAW, 3 if x < 12 else 2)
    for (x, c) in ((5, RED), (8, RED), (11, BRASS), (14, RED)):
        b.rect(x, 4, x + 2, 6, c, 3)
        b.px(x, 4, c, 5)
        b.px(x + 2, 6, c, 2)
    b.px(10, 3, GREEN, 4)
    b.outline()
    return b


def crates():
    """Orchard boxes, stacked, the top one still full."""
    b = Buf(26, 26)
    for (x0, y0, full) in ((2, 13, False), (5, 3, True)):
        c = Buf(26, 26)
        c.rect(x0, y0 + 3, x0 + 17, y0 + 10, WOOD, 3)
        for y in (y0 + 3, y0 + 6, y0 + 9):
            c.hline(x0, x0 + 17, y, WOOD, 4)
            c.hline(x0, x0 + 17, y + 1, WOOD, 2 if y < y0 + 9 else 1)
        c.vline(x0, y0 + 3, y0 + 10, WOOD, 4)
        c.vline(x0 + 17, y0 + 3, y0 + 10, WOOD, 1)
        c.vline(x0 + 8, y0 + 3, y0 + 10, WOOD, 2)
        c.rect(x0 + 1, y0, x0 + 16, y0 + 2, WOOD, 1)       # inside
        if full:
            for k, x in enumerate(range(x0 + 1, x0 + 15, 3)):
                fr = RED if k % 3 else BRASS
                c.rect(x, y0, x + 2, y0 + 2, fr, 3)
                c.px(x, y0, fr, 5)
                c.px(x + 2, y0 + 2, fr, 2)
            c.px(x0 + 9, y0 - 1, GREEN, 4)
        c.outline()
        b.blit(c)
    return b


def spare_ladder():
    """A picking ladder that is only a ladder: two rails, their rungs, the prop pole."""
    b = Buf(30, 50)
    pl = Buf(30, 50)
    stick(pl, (14, 4), (26, 43), WOOD, 2, 1)
    pl.px(26, 44, STEEL, 4)
    pl.outline()
    b.blit(pl)
    ld = Buf(30, 50)
    a0, a1 = (12, 3), (3, 46)
    b0, b1 = (15, 3), (17, 46)
    for k in range(1, 7):
        t = k / 7.0 + 0.04
        stick(ld, along(a0, a1, t), along(b0, b1, t), WOOD, 3, 1)
    stick(ld, a0, a1, WOOD, 4, 2)
    stick(ld, b0, b1, WOOD, 4, 2)
    ld.rect(11, 2, 16, 4, WOOD, 3)
    ld.hline(11, 15, 2, WOOD, 4)
    ld.px(3, 44, GREEN, 3)
    ld.px(17, 45, GREEN, 3)
    ld.outline()
    b.blit(ld)
    return b


def bench():
    """Where the grafting was done: jars of what he binds with, knives, tape, cut scions in a jug."""
    b = Buf(48, 34)
    lg = Buf(48, 34)
    for x in (4, 40):
        lg.rect(x, 18, x + 2, 30, WOOD, 2)
        lg.vline(x, 18, 30, WOOD, 3)
    lg.hline(6, 40, 26, WOOD, 1)
    lg.outline()
    b.blit(lg)
    tp = Buf(48, 34)
    tp.rect(1, 13, 45, 18, WOOD, 3)
    tp.hline(1, 45, 13, WOOD, 5)
    tp.hline(1, 44, 14, WOOD, 4)
    tp.hline(1, 45, 18, WOOD, 1)
    tp.hline(2, 45, 17, WOOD, 2)
    for x in (12, 24, 35):
        tp.vline(x, 14, 16, WOOD, 2)
    tp.px(18, 15, PORTAL, 4)                               # a spill
    tp.px(19, 15, PORTAL, 5)
    tp.px(20, 16, PORTAL, 3)
    tp.outline()
    b.blit(tp)
    th = Buf(48, 34)
    for (x, hgt, lvl) in ((5, 8, 5), (11, 6, 3)):          # jars
        th.rect(x, 12 - hgt, x + 4, 12, STEEL, 4)
        th.vline(x, 12 - hgt, 12, STEEL, 5)
        th.vline(x + 4, 12 - hgt, 12, STEEL, 2)
        th.rect(x + 1, 12 - lvl, x + 3, 11, PORTAL, 4)
        th.px(x + 1, 12 - lvl, PORTAL, 5)
        th.hline(x, x + 4, 12 - hgt, LINEN, 3)
    th.outline()
    b.blit(th)
    th = Buf(48, 34)
    th.rect(20, 9, 24, 12, LINEN, 3)                       # tape, on the roll
    th.hline(20, 24, 9, LINEN, 4)
    th.px(22, 10, DIRT, 1)
    th.px(22, 11, DIRT, 1)
    th.hline(25, 28, 12, LINEN, 4)
    th.outline()
    b.blit(th)
    th = Buf(48, 34)
    th.rect(35, 6, 40, 12, BURLAP, 3)                      # the jug of scions
    th.vline(35, 6, 12, BURLAP, 4)
    th.vline(40, 7, 12, BURLAP, 2)
    for k, (dx, hgt) in enumerate(((0, 7), (2, 9), (4, 6), (5, 8))):
        for j in range(hgt):
            th.px(35 + dx + (j // 4) * (1 if k % 2 else -1), 5 - j, OLIVE, 3 if j < hgt - 2 else 2)
        th.px(35 + dx + (1 if k % 2 else -1), 5 - hgt, GREEN, 4 + (k % 2))
    th.outline()
    b.blit(th)
    th = Buf(48, 34)
    for j in range(8):                                     # a knife left across the corner
        th.px(28 + j, 11 - j // 4, STEEL, 5 if j > 2 else 3)
    th.rect(26, 11, 28, 12, LEATHER, 3)
    th.outline()
    b.blit(th)
    return b


def sapling(v):
    """A whip grafted last season: a stake, a binding, a label nobody will read."""
    b = Buf(18, 34)
    st = Buf(18, 34)
    st.rect(11, 8, 12, 30, WOOD, 3)
    st.vline(11, 8, 30, WOOD, 4)
    st.px(11, 7, WOOD, 5)
    st.outline()
    b.blit(st)
    wh = Buf(18, 34)
    for y in range(6, 31):
        x = 7 + (1 if (y // 7) % 2 else 0)
        wh.px(x, y, OLIVE, 3)
        wh.px(x + 1, y, OLIVE, 2)
    for y in (17, 18, 19, 20):
        wh.rect(6, y, 9, y, LINEN, 4 if y % 2 else 3)       # the binding
    wh.px(8, 21, PORTAL, 5)
    wh.px(8, 23, PORTAL, 3)
    wh.rect(9, 11, 12, 12, LINEN, 2)                       # tied to the stake
    wh.outline()
    b.blit(wh)
    lf = Buf(18, 34)
    if v == 0:
        blob(lf, 8, 5, 5, 4, GREEN, 3, 0.2)
        blob(lf, 4, 9, 3, 2.5, GREEN, 4, 0.2)
        lf.px(6, 3, GREEN, 5)
    else:
        for (x, y) in ((6, 4), (9, 2), (5, 8), (10, 6)):   # it did not take
            lf.px(x, y, OLIVE, 3)
            lf.px(x + 1, y - 1, OLIVE, 4)
        lf.px(7, 5, DIRT, 3)
    lf.outline()
    b.blit(lf)
    b.rect(13, 14, 16, 17, LINEN, 4)                       # the label
    b.px(14, 15, INK, 2)
    b.px(15, 16, INK, 2)
    b.px(12, 13, INK, 1)
    return b


def brush():
    """Prunings, raked into a heap."""
    b = Buf(36, 20)
    rnd = random.Random(8)
    for k in range(14):
        x0, y0 = rnd.randint(3, 20), rnd.randint(8, 16)
        x1, y1 = x0 + rnd.randint(8, 14), y0 + rnd.randint(-6, 3)
        tw = Buf(36, 20)
        limb(tw, [(x0, y0), ((x0 + x1) / 2, (y0 + y1) / 2 - 1), (x1, y1)], 1 if k % 3 else 2, OLIVE if k % 2 else WOOD)
        if k % 3 == 0:
            tw.px(x1, y1 - 1, GREEN, 4)
            tw.px(x1 + 1, y1, GREEN, 3)
        tw.outline(ramp_override=INK)
        b.blit(tw)
    return b


def spool():
    b = Buf(14, 8)
    b.rect(1, 2, 5, 5, LINEN, 3)
    b.hline(1, 5, 2, LINEN, 4)
    b.px(3, 3, DIRT, 1)
    b.px(3, 4, DIRT, 1)
    b.outline()
    for x in range(6, 13):
        b.px(x, 5 + (1 if x % 4 == 0 else 0), LINEN, 4 if x % 2 else 3)
    return b


# ------------------------------------------------------------------ the scions

SW_, SH_ = 40, 44
SCION_PAL = build_palette({WOOD: '#6f5540', STRAW: '#d9bf86', GREEN: '#6f9a40', LINEN: '#dbd1b0', OLIVE: '#8a8f86'})
SCION_ANIMS = [('idle', 2, 3, True), ('walk', 6, 8, True), ('attack', 4, 10, False), ('hit', 1, 6, False), ('death', 4, 8, False)]


def scion_frame(anim, i):
    """A figure cut out of a trunk: bark down its back, pale new wood for a
    face and chest, one arm a branch still in leaf, the other a stake. It
    walks the way a plank would."""
    b = Buf(SW_, SH_)
    ground = SH_ - 4
    hx, hy = 15, ground - 11
    lean = 1
    step = 0
    lift_f = lift_b = 0
    stake = 0           # the stake arm: how far it is thrust
    raise_ = 0
    bob = 0
    split = 0
    if anim == 'idle':
        bob = (0, 1)[i]
    elif anim == 'walk':
        ph = i / 6.0 * math.tau
        step = int(round(math.sin(ph) * 3))
        lift_f = max(0, int(round(math.cos(ph) * 2)))
        lift_b = max(0, int(round(-math.cos(ph) * 2)))
        bob = (0, 1, 0, 0, 1, 0)[i]
        lean = 2
    elif anim == 'attack':
        lean = (0, -1, 4, 3)[i]
        stake = (-3, -5, 8, 5)[i]
        raise_ = (2, 4, 0, 0)[i]
    elif anim == 'hit':
        lean = -2
        stake = -2
    elif anim == 'death':
        split = i + 1
        lean = (0, 2, 3, 3)[i]
    hy += bob
    if split >= 3:
        # two halves, lying where they fell, already taking root
        lg = Buf(SW_, SH_)
        for (x0, flip) in ((4, False), (21, True)):
            for x in range(x0, x0 + 14):
                for j in range(5 if split == 3 else 4):
                    y = ground - 4 + j + (1 if split == 3 and not flip else 0)
                    face = (j < 2) != flip
                    lg.px(x, y, STRAW if face else WOOD, (5 if j == 0 else 4) if face else (3 if j < 4 else 2))
            lg.px(x0 + 6, ground - 3, INK, 0)
        lg.rect(17, ground - 2, 19, ground, LINEN, 3)
        lg.px(18, ground - 1, PORTAL, 5)
        lg.outline(ramp_override=INK)
        b.blit(lg)
        for k, (x, y) in enumerate(((7, ground - 7), (26, ground - 8), (31, ground - 5), (12, ground - 6))):
            b.px(x, y, GREEN, 4 + (k % 2))
            b.px(x + 1, y + 1, GREEN, 3)
        if split == 4:
            for x in (6, 15, 24, 31):
                b.px(x, ground + 1, PORTAL, 4)
        return b
    sx, sy = hx + lean, hy - 14
    gap = (0, 1, 3)[min(split, 2)]
    # legs: two wedges
    for far in (True, False):
        lg = Buf(SW_, SH_)
        fx = hx + (-2 - step if far else 2 + step)
        lf = lift_b if far else lift_f
        for j in range(10 - lf):
            y = hy + 1 + j
            w = 3 if j < 6 else 2
            x0 = int(round(hx + (-2 if far else 1) + (fx - (hx + (-2 if far else 1))) * j / 9.0))
            for u in range(w):
                lg.px(x0 + u, y, WOOD, (3 if u == 0 else 2) - (1 if far else 0))
        lg.rect(fx - 1, ground - lf, fx + 3, ground + 1 - lf, WOOD, 2 if far else 3)
        lg.px(fx + 3, ground - lf, STRAW, 4 if not far else 3)
        lg.outline(ramp_override=INK)
        b.blit(lg)
    # the branch arm, behind: still in leaf
    ar = Buf(SW_, SH_)
    limb(ar, [(sx - 3, sy + 3), (sx - 7, sy + 1 - raise_), (sx - 9, sy - 5 - raise_)], 2, OLIVE, dark=1)
    limb(ar, [(sx - 7, sy + 1 - raise_), (sx - 11, sy - 1 - raise_)], 1, OLIVE)
    ar.outline(ramp_override=INK)
    b.blit(ar)
    lv = Buf(SW_, SH_)
    blob(lv, sx - 10, sy - 8 - raise_, 4, 3, GREEN, 5, 0.2)
    blob(lv, sx - 13, sy - 3 - raise_, 3, 2.5, GREEN, 6, 0.2)
    lv.px(sx - 11, sy - 10 - raise_, GREEN, 5)
    lv.outline()
    b.blit(lv)
    # the body: a slab. Bark behind, new wood in front, the saw's marks across it
    bd = Buf(SW_, SH_)
    for r in range(15):
        y = hy - r
        cx = hx + lean * r / 14.0
        x0, x1 = int(round(cx - 4)), int(round(cx + 4))
        for x in range(x0, x1 + 1):
            if split and abs(x - int(round(cx))) < gap:
                continue
            if x <= x0 + 3:
                s = 3 if x > x0 else 4
                bark(bd, x, y, WOOD, s - (1 if x == x0 + 3 else 0), (x * 2 + y * 3) % 5)
            else:
                s = 5 if x == x0 + 4 else 4 if x < x1 else 3
                if r % 4 == 2:
                    s -= 1                               # kerf
                bd.px(x, y, STRAW, s)
    bd.rect(hx - 4, hy - 6, hx + 5, hy - 5, LINEN, 3)       # bound at the waist, the way he binds everything
    bd.hline(hx - 4, hx + 3, hy - 6, LINEN, 4)
    bd.px(hx + 3, hy - 5, PORTAL, 5)
    bd.px(hx + 3, hy - 3, PORTAL, 4)
    if split:
        bd.px(hx + lean, hy - 9, PORTAL, 5)
        bd.px(hx + lean, hy - 2, PORTAL, 4)
    bd.outline(ramp_override=INK)
    b.blit(bd)
    # the head: the same slab, smaller, with a knot for an eye
    hd = Buf(SW_, SH_)
    hx0, hy0 = sx - 4 + (1 if anim == 'attack' and i >= 2 else 0) - (2 if split == 2 else 0), sy - 8 + (1 if anim == 'hit' else 0)
    for j in range(8):
        for x in range(hx0, hx0 + 9):
            if j == 0 and x in (hx0, hx0 + 8):
                continue
            if x <= hx0 + 2:
                bark(hd, x, hy0 + j, WOOD, 4 if x == hx0 else 3, (x + j * 2) % 5)
            else:
                hd.px(x, hy0 + j, STRAW, 5 if (x == hx0 + 3 or j == 0) else 4 if x < hx0 + 8 else 3)
    hd.rect(hx0 + 5, hy0 + 2, hx0 + 7, hy0 + 4, INK, 0)     # the knot
    hd.px(hx0 + 6, hy0 + 3, PORTAL, 5 if anim != 'death' else 2)
    hd.px(hx0 + 5, hy0 + 2, STRAW, 3)
    hd.px(hx0 + 7, hy0 + 4, STRAW, 3)
    hd.hline(hx0 + 5, hx0 + 8, hy0 + 6, INK, 1)             # a kerf where a mouth would be
    hd.px(hx0 + 1, hy0 - 1, GREEN, 4)                       # a shoot off the top
    hd.px(hx0 + 2, hy0 - 2, GREEN, 5)
    hd.px(hx0 + 1, hy0 - 2, OLIVE, 2)
    hd.outline(ramp_override=INK)
    b.blit(hd)
    # the stake arm
    st = Buf(SW_, SH_)
    hand = (sx + 6 + stake, sy + 7 - max(0, stake) * 0.5)
    limb(st, [(sx + 2, sy + 3), (sx + 4 + stake * 0.4, sy + 7), hand], 2, WOOD)
    x2, y2 = int(round(hand[0])), int(round(hand[1]))
    for k in range(7):
        st.px(x2 + k, y2 - k // 3, STRAW, 5 if k > 3 else 4)
        if k < 5:
            st.px(x2 + k, y2 - k // 3 + 1, STRAW, 3)
    st.outline(ramp_override=INK)
    b.blit(st)
    if split:
        for k in range(6):
            b.px(hx + 8 + k * 2 + split * 2, hy - 12 + (k * 5) % 9, STRAW, 5 if k % 2 else 4)       # splinters
    return b


def scion_img(anim, i):
    return ghost(scion_frame(anim, i).image(SCION_PAL), -2, -1, 0.28)


def clip_frames(n):
    """What the knife takes out of a crown: a snip of twig with its leaves on, one of each kind."""
    out = []
    for ramp, bk in ((GREEN, OLIVE), (GRASS, RUST)):
        b = Buf(13, 13)
        tw = Buf(13, 13)
        limb(tw, [(2, 9), (6, 6), (10, 5)], 1, bk)
        tw.px(2, 10, STRAW, 5)                       # the fresh cut
        tw.outline(ramp_override=INK)
        b.blit(tw)
        lf = Buf(13, 13)
        for (x, y, rows) in ((5, 2, ["45.", "443", ".32"]), (8, 6, ["44.", "342", ".2."]), (2, 4, [".5.", "443", "32."])):
            lf.stamp(x, y, rows, {'5': (ramp, 5), '4': (ramp, 4), '3': (ramp, 3), '2': (ramp, 2)})
        lf.outline()
        b.blit(lf)
        out.append(b)
    return out


def fruit_frames(n):
    """What a tree throws when he lands in it: one frame for each of its two kinds."""
    out = []
    t = TREES[n]
    for side, (ramp, leaf) in enumerate(((RED, GREEN), (BRASS, GRASS))):
        b = Buf(11, 11)
        if n == 0 and side == 1:
            # blossom: five petals round a dark eye
            for (x, y) in ((5, 2), (2, 4), (8, 4), (3, 7), (7, 7)):
                b.rect(x - 1, y - 1, x + 1, y + 1, BRASS, 4)
                b.px(x - 1, y - 1, BRASS, 5)
                b.px(x + 1, y + 1, GRASS, 3)
            b.rect(4, 4, 6, 6, GRASS, 2)
            b.px(5, 5, STRAW, 5)
        elif n == 2 and side == 1:
            # the silver thing's seed: a pale pod with something lit in it
            b.ellipse(5, 5, 3.4, 2.6, BRASS, 3)
            b.px(3, 4, BRASS, 5)
            b.px(4, 4, BRASS, 5)
            b.px(6, 6, BRASS, 2)
            b.px(5, 5, PORTAL, 5)
            b.px(8, 3, GRASS, 3)
            b.px(9, 2, GRASS, 4)
        else:
            b.ellipse(5, 6, 3.3, 3.2, ramp, 3)
            b.px(3, 4, ramp, 5)
            b.px(4, 4, ramp, 5)
            b.px(3, 5, ramp, 4)
            b.px(7, 7, ramp, 2)
            b.px(6, 8, ramp, 2)
            b.px(7, 8, ramp, 1)
            b.px(5, 2, WOOD, 2)                      # the stalk, and a leaf still on it
            b.px(6, 1, leaf, 4)
            b.px(7, 1, leaf, 3)
            if n == 1 and side == 0:
                for (x, y) in ((2, 6), (8, 5), (5, 9), (5, 3)):
                    b.px(x, y, ramp, 1)              # beech mast is all prickles
        b.outline()
        out.append(b)
    return out


def dart():
    """A thorn off the roots, point first (it flies to the right; the game turns it)."""
    b = Buf(11, 7)
    for x in range(1, 10):
        hw = 1 if x < 5 else 0
        for y in range(3 - hw, 3 + hw + 1):
            b.px(x, y, WOOD if x < 4 else LINEN, (3 if y <= 3 else 2) if x < 4 else (5 if y <= 3 else 3))
    b.px(9, 3, LINEN, 5)
    b.px(1, 3, PORTAL, 5)                            # sap at the root of it
    b.outline(ramp_override=INK)
    return b


def build(pack):
    pack.ground = 'arena'
    pack.boss('grafter', boss_frame, ANIMS, FW, FH, (OX, G))
    pack.enemy('grafter_scion', scion_img, SCION_ANIMS, SW_, SH_, (16, SH_ - 3))

    for n in range(3):
        pal = TREE_PALS[n]
        # the trunk is the obstacle; the crown is drawn over it by the game, and thins when somebody walks behind it
        pack.prop('grafter_trunk_%d' % n, [tree(n, c, 'trunk') for c in range(3)], (TOX, TG), pal)
        pack.prop('grafter_crown_%d' % n, tree(n, 0, 'crown'), (TOX, TG), pal)
        pack.prop('grafter_stump_%d' % n, crop(stump(n), TOX - 16, TG - 20, TOX + 16, TG + 4), (16, 20), pal)
        pack.prop('grafter_log_%d' % n, log(n), (36, 18), pal)
        pack.prop('grafter_leaf_%d' % n, leaf_frames(n), (3, 3), pal)
        pack.prop('grafter_tuft_%d' % n, tuft_frames(n), (10, 9), pal)
        pack.prop('grafter_clip_%d' % n, clip_frames(n), (6, 6), pal)
        pack.prop('grafter_fruit_%d' % n, fruit_frames(n), (5, 5), pal)
    pack.prop('grafter_shade', shade(), (52, 20))
    pack.prop('grafter_root', root_frames(), (7, 7), ROOT_PAL)
    pack.prop('grafter_thorn', thorn_frames(), (9, 24), ROOT_PAL)
    pack.prop('grafter_dart', dart(), (5, 3), ROOT_PAL)
    pack.prop('grafter_knife', knife_frames(), (7, 7), PAL)
    pack.prop('grafter_knife_stuck', knife_stuck(), (5, 12), PAL)
    pack.prop('grafter_bough', bough_frames(), (24, 24), TREE_PALS[0])
    pack.prop('grafter_cutmark', cutmark_frames(), (7, 25), PAL)
    tp = []
    for k in range(3):
        t_ = Buf(9, 7)
        tape_tail(t_, 7, 2 + (k % 2), 7, k * 2, 0.2)
        t_.outline()
        tp.append(t_)
    pack.prop('grafter_tape', tp, (4, 3), PAL)

    pack.prop('grafter_turf_a', turf(64, 26, 1), (32, 13), ORCH_PAL)
    pack.prop('grafter_turf_b', turf(44, 20, 2), (22, 10), ORCH_PAL)
    pack.prop('grafter_turf_c', turf(88, 30, 3), (44, 15), ORCH_PAL)
    pack.prop('grafter_litter_a', litter(1, (GREEN, GREEN, STRAW)), (14, 7), ORCH_PAL)
    pack.prop('grafter_litter_b', litter(2, (STRAW, RED, GREEN)), (14, 7), ORCH_PAL)
    pack.prop('grafter_windfall_a', windfall(1), (13, 7), ORCH_PAL)
    pack.prop('grafter_windfall_b', windfall(2), (13, 7), ORCH_PAL)
    pack.prop('grafter_basket', basket(), (10, 16), ORCH_PAL)
    pack.prop('grafter_crates', crates(), (12, 24), ORCH_PAL)
    pack.prop('grafter_ladder', spare_ladder(), (13, 46), PAL)
    pack.prop('grafter_bench', bench(), (24, 30), ORCH_PAL)
    pack.prop('grafter_sapling_a', sapling(0), (9, 31), ORCH_PAL)
    pack.prop('grafter_sapling_b', sapling(1), (9, 31), ORCH_PAL)
    pack.prop('grafter_brush', brush(), (18, 17), ORCH_PAL)
    pack.prop('grafter_spool', spool(), (7, 5), PAL)

    rem = remains_buf(2)
    pack.prop('grafter_remains', crop(rem, OX - 50, G - 34, OX + 50, G + 6), (50, 34), PAL)


if __name__ == '__main__':
    # where the eye is in every frame, for the light the game hangs on it
    for (an, n, fps, loop) in ANIMS:
        for i in range(n):
            boss_frame(an, i)
    for (an, n, fps, loop) in ANIMS:
        print('{ "%s", new[] { %s } },' % (an, ', '.join('%d, %d' % EYES.get((an, i), (0, 0)) for i in range(n))))
