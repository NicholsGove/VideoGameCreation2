"""The Wickerwife, She Weaves What She Loves (floor 8, Wicker Fen).

A tall woman woven from reeds: a skirt of reeds that trails, a wicker cage
for a ribcage with an ember burning inside it, long woven arms that reach
the ground, a small plaited head under a crown of rushes. She glides. What
she weaves she burns, and she is made of the same stuff.

Sheets: `wickerwife` (the boss), `wickerwife_alight` (the same figure once
she has caught: charred, the ribs burst open, the ember bare) and the enemy
sheet `wickerwife_doll` (her children). Props: the cage posts, dry reed
stands, half-woven figures, fire, brands, scorch marks, the fen dressing and
the remains.
"""
import math, os, sys, random
if __name__ == '__main__':
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from core import *
from enemies import limb, limb_px, ghost
from PIL import Image

FW, FH = 124, 124
OX, G = 56, 118            # the ground point: under the middle of the skirt

PAL = build_palette({
    STRAW: '#d6b560',      # dry reed
    OLIVE: '#97a052',      # reed that is still green
    WOOD: '#7d5a38',       # willow withies: bindings, the ribs
    LEATHER: '#6b4630',    # cattail heads
    GREEN: '#6f9150',      # rush stems
    DARK: '#3b3038',       # char, the dark inside the weave
    DIRT: '#7d6a50',
    STONE: '#8d9499',      # ash
    BLUE: '#5f8f96',       # fen water
    KHAKI: '#b08a4a',      # the plaited arms: peeled willow
})

# once she is burning: the same reeds, scorched
PAL_ALIGHT = build_palette({
    STRAW: '#9c7240',
    OLIVE: '#6a5a3a',
    WOOD: '#4f3428',
    LEATHER: '#3e2a26',
    GREEN: '#5c5a3c',
    DARK: '#2e2228',
    DIRT: '#7d6a50',
    STONE: '#8d9499',
    EMBER: '#ff9a2e',
    KHAKI: '#7a5a38',
})


def _h(a, b=0, c=0):
    return ((a * 7349 + b * 9151 + c * 3571 + ((a + 3) * (b + 5)) % 97 * 31) % 1000) / 1000.0


def pose(**kw):
    p = dict(
        sway=0,                 # hips, sideways
        drop=0,                 # the whole upper body sinks into the skirt
        lean=1,                 # shoulders ahead of the hips
        head=(0, 0),            # head offset
        nod=0,                  # 0 looking ahead, 1 down, -1 up
        crown=0.0,              # sway phase of the rushes
        crown_len=1.0,
        nE=(7, 28), nH=(9, 61),         # near arm: elbow and hand, from the near shoulder
        fE=(-8, 28), fH=(-11, 59),      # far arm
        nF=(70, 40, 8), fF=(115, 40, 8),    # fingers: direction (degrees), spread, length
        trail=0,                # the hem lags behind (negative = to the left)
        flare=0,                # hem wider
        fringe=0,               # phase of the hem strands
        ribs=0,                 # 0 shut, 1 parted, 2 open
        ember=2,                # 0 out, 1 dim, 2 lit, 3 flaring
        brand=None,             # a lit brand in the near hand: flame frame
        threads=0,              # strands running from the fingers to the ground
        doll=None,              # the half-made doll on the ground: (x from the ground point, how far along 0..2)
        near_behind=False,      # near arm passes behind the body
    )
    p.update(kw)
    return p


# ------------------------------------------------------------------ parts

SK_RAMPS = [(STRAW, 0), (STRAW, 1), (OLIVE, 0), (STRAW, 0), (STRAW, -1), (OLIVE, -1), (STRAW, 0), (WOOD, 1), (STRAW, 0), (OLIVE, 0), (STRAW, -1)]
HEM = [1, 4, 0, 3, 2, 5, 0, 2, 4, 1, 3]
TIERS = (0.36, 0.66)


def skirt(buf, waist, hem_y, trail=0, flare=0, fringe=0, alight=False):
    """A bell of reeds from the waist to the ground. Every strand is a
    reed: its own tone, a dark gap beside it lower down, its own length."""
    wx, wy = waist
    span = max(1, hem_y - wy)
    NS = len(SK_RAMPS)
    edges = {}
    for y in range(wy, hem_y + 6):
        t = min(1.25, (y - wy) / span)
        cx = wx + trail * (min(1.0, t) ** 1.7)
        hw = 3.2 + (12.0 + flare) * (min(1.0, t) ** 0.72)
        xl, xr = int(round(cx - hw)), int(round(cx + hw))
        for x in range(xl, xr + 1):
            u = (x - (cx - hw)) / max(1.0, 2 * hw)
            k = min(NS - 1, max(0, int(u * NS)))
            # strand length: the hem is ragged, and burnt shorter once she is alight
            end = hem_y - HEM[(k + (1 if (fringe + k) % 5 == 0 else 0)) % len(HEM)] + (2 if k in (0, 1) and trail < -3 else 0)
            if alight:
                end -= (3, 7, 2, 9, 4, 6, 1, 8, 3, 5, 10)[k]
            if y > end:
                continue
            ramp, tone = SK_RAMPS[k]
            s = 3 + tone
            if u < 0.16:
                s += 1                      # lit flank
            if u > 0.72:
                s -= 1                      # shadow flank
            if t < 0.12:
                s -= 1                      # under the cage
            # the gap to the next strand opens as the skirt widens
            kn = (u * NS) - k
            if t > 0.42 and kn > 0.72 and k % 2 == 0 and hw > 8:
                ramp, s = INK, 1
            if t > 0.7 and kn > 0.78 and k % 2 == 1 and hw > 11:
                ramp, s = INK, 1
            # thatch: three tiers, each with a row of pale cut ends over the shadow it throws
            for tt in TIERS:
                ty = wy + int(round(span * tt)) + ((k * 3) % 2)
                if y == ty and ramp != INK:
                    s = min(5, s + 1)
                elif y == ty + 1:
                    ramp, s = (WOOD, 1) if k % 3 else (INK, 1)
                elif y == ty + 2 and ramp != INK:
                    s = max(1, s - 1)
            if y == end and ramp != INK:
                s = min(5, s + 1)           # cut ends catch the light
                if alight:
                    ramp, s = EMBER, 4 if (k + fringe) % 3 else 5
            elif alight and y >= end - 2 and ramp != INK:
                ramp, s = DARK, 2
            buf.px(x, y, ramp, max(1, min(5, s)))
        edges[y] = (xl, xr, cx, hw)
    # bindings: a twisted withy at the waist and another lower down
    for (ty, shade) in ((0.0, 2),):
        y = int(round(wy + span * ty))
        if y in edges:
            xl, xr, cx, hw = edges[y]
            for x in range(xl, xr + 1):
                buf.px(x, y, WOOD, shade + (1 if (x + y) % 3 == 0 else 0))
                if ty > 0 and (x - xl) % 4 == 1:
                    buf.px(x, y + 1, WOOD, 1)
    # strands that drag on the ground behind her
    if trail < -2 and not alight:
        xl = edges[hem_y][0]
        for k, ln in enumerate((7, 4, 9)):
            yy = hem_y - 1 - k * 2 + (1 if (fringe + k) % 2 else 0)
            for j in range(ln + (fringe + k) % 3):
                buf.px(xl - 1 - j, yy + (1 if j > ln // 2 else 0), STRAW if k != 1 else OLIVE, 3 if j % 3 else 4)
    return edges


def ribcage(buf, cx, cy, ribs=0, ember=2, alight=False, flick=0):
    """The cage: bent withies over a hollow, and the ember in it."""
    rx, ry = 9.0, 10.5
    # the hollow
    for y in range(int(cy - ry), int(cy + ry) + 1):
        for x in range(int(cx - rx), int(cx + rx) + 1):
            dx, dy = (x - cx) / rx, (y - cy) / ry
            if dx * dx + dy * dy <= 1.0:
                buf.px(x, y, INK, 0 if dx * dx + dy * dy < 0.72 else 1)
    # the ember, and what it lights on the inside of the weave
    ex, ey = int(cx + 1), int(cy + 1)
    if ember >= 1:
        r = (0, 1.6, 2.4, 3.4)[ember] + (0.5 if alight else 0)
        for y in range(ey - 5, ey + 6):
            for x in range(ex - 5, ex + 6):
                d = math.hypot(x - ex, (y - ey) * 1.1)
                if d <= r:
                    buf.px(x, y, EMBER, 5 if d < r * 0.45 else 4 if d < r * 0.8 else 3)
                elif d <= r + 1.6 and ember >= 2 and (x + y + flick) % 2 == 0:
                    buf.px(x, y, EMBER, 1)
        if ember >= 2:
            buf.px(ex - (flick % 2), ey - int(r) - 1, EMBER, 4)
            if ember == 3 or alight:
                buf.px(ex + 1, ey - int(r) - 2 - flick % 2, EMBER, 5)
    else:
        buf.px(ex, ey, DARK, 3)
        buf.px(ex + 1, ey, DARK, 2)
        buf.px(ex, ey + 1, DARK, 2)
    # the ribs: meridians of the egg. The front ones part, then break.
    for k in (-3, -2, -1, 0, 1, 2, 3):
        f = k / 3.0
        if ribs >= 2 and k in (0, 1):
            continue
        if alight and k in (0, 1, 2) and ribs >= 1:
            continue
        for y in range(int(cy - ry), int(cy + ry) + 1):
            dy = (y - cy) / ry
            if abs(dy) > 1:
                continue
            w = math.sqrt(max(0.0, 1 - dy * dy))
            off = 0.0
            if ribs >= 1 and k in (0, 1):
                off = (-1.5 if k == 0 else 1.5) * w       # parted
            if ribs >= 2 and k in (-1, 2):
                off = (-1.2 if k == -1 else 1.2) * w
            if alight and k in (0, 1):
                # burst: the front ribs are stubs
                if abs(dy) < 0.55:
                    continue
            x = cx + f * rx * w * 0.96 + off
            s = 4 if k <= -2 else 3 if k <= 0 else 2
            if dy < -0.6:
                s += 1
            if dy > 0.7:
                s -= 1
            # the ember shows on the ribs nearest to it
            if ember >= 2 and abs(k) <= 1 and abs(dy) < 0.45 and not alight:
                s = min(5, s + 1)
            buf.px(x, y, STRAW if k % 2 == 0 else WOOD, max(1, min(5, s + (1 if k % 2 else 0))))
    # hoops
    for (dy, sh) in ((-0.58, 3), (0.5, 2)):
        y = int(round(cy + dy * ry))
        w = math.sqrt(max(0.0, 1 - dy * dy)) * rx
        for x in range(int(round(cx - w)), int(round(cx + w)) + 1):
            if alight and abs(x - (cx + 1.5)) < 3.2 and dy > 0:
                continue
            if ribs >= 2 and abs(x - (cx + 1.5)) < 2.6:
                continue
            buf.px(x, y, WOOD, sh + (1 if x < cx - 3 else 0))
    # the yoke: a bundle across the shoulders
    y = int(cy - ry) - 1
    for x in range(int(cx - 8), int(cx + 9)):
        buf.px(x, y, STRAW, 4 if x < cx - 2 else 3)
        buf.px(x, y + 1, STRAW, 3 if x < cx + 3 else 2)
        if (x - int(cx)) % 4 == 0:
            buf.px(x, y, WOOD, 2)
            buf.px(x, y + 1, WOOD, 1)
    return ex, ey


HEAD = ["...344443..",
        "..34434343.",
        ".344343433.",
        "34434343432",
        "34343434332",
        "344kk43kk32",
        "34343433322",
        "34434343322",
        ".34t3t3t22.",
        "..3433322..",
        "...33322..."]
HD = {'2': (STRAW, 2), '3': (STRAW, 3), '4': (STRAW, 4), 'k': (INK, 0), 't': (PORTAL, 4)}
HEAD_UP = ["...344443..",
           "..3kk43kk3.",
           ".344343433.",
           "34434343432",
           "34343434332",
           "3443t3t3t32",
           "34343433322",
           "34434343322",
           ".3434333322",
           "..3433322..",
           "...33322..."]
HEAD_DOWN = ["...344443..",
             "..34434343.",
             ".344343433.",
             "34434343432",
             "34343434332",
             "34434343432",
             "34343433322",
             "344kk43kk22",
             ".3434333322",
             "..3t3t3t2..",
             "...33322..."]


def head(buf, hx, hy, nod=0, alight=False):
    """A plaited ball of a head: two gaps for eyes, a seam of teal thread."""
    rows = HEAD if nod == 0 else HEAD_DOWN if nod > 0 else HEAD_UP
    buf.stamp(hx - 1, hy - 2, rows, HD)
    # the neck
    buf.rect(hx + 3, hy + 9, hx + 5, hy + 11, WOOD, 2)
    buf.vline(hx + 3, hy + 9, hy + 11, WOOD, 3)
    if alight:
        ey = hy - 2 + (5 if nod == 0 else 7 if nod > 0 else 1)
        buf.px(hx + 3, ey, EMBER, 5)
        buf.px(hx + 7, ey, EMBER, 4)


CROWN = [(-66, 9, 0), (-46, 13, 1), (-27, 17, 0), (-9, 15, 1), (8, 19, 0), (26, 14, 1), (46, 11, 0), (66, 8, 0)]


def crown(buf, cx, by, phase=0.0, scale=1.0, alight=False, rot=0.0):
    """Rushes standing up out of the plait, some with their brown heads on."""
    for k, (ang, ln, cat) in enumerate(CROWN):
        a = math.radians(ang + math.sin(phase + k * 1.3) * 5.0 - 90 + rot)
        ln = ln * scale
        if alight:
            ln *= (0.75, 0.6, 0.8, 0.55, 0.7, 0.6, 0.8, 0.7)[k]
        x0, y0 = cx + (k - 3.5) * 1.3, by
        if rot:
            x0, y0 = cx, by + (k - 3.5) * 1.0
        n = int(ln)
        for i in range(n + 1):
            # rushes bow outward a little toward the tip
            bow = (i / max(1, n)) ** 2 * (ang / 40.0) if not rot else 0.0
            x = x0 + math.cos(a) * i + bow
            y = y0 + math.sin(a) * i
            ramp, s = (GREEN, 3) if k % 3 else (OLIVE, 3)
            if ang < -10:
                s += 1
            if cat and i >= n - 4 and not alight:
                ramp, s = LEATHER, 3 if i < n - 1 else 4
                buf.px(x + 1, y, LEATHER, 2)
            elif i >= n - 1:
                ramp, s = (STRAW, 5) if not alight else (EMBER, 5 if k % 2 else 4)
            elif alight and i >= n - 3:
                ramp, s = DARK, 2
            buf.px(x, y, ramp, s)
    if rot:
        return
    # the circlet they are bound into
    for x in range(int(cx - 5), int(cx + 6)):
        buf.px(x, by + 1, WOOD, 3 if x < cx else 2)
    buf.px(int(cx + 2), by + 1, PORTAL, 5)


def arm(buf, sh, el, hd, fing, dark=0, alight=False, curl=0):
    """A long plaited arm and its withy fingers. fing: (direction, spread, length)."""
    pts = [sh, el, hd]
    limb(buf, pts, 3, KHAKI, dark=dark)
    # thinner below the elbow (a forearm lying nearly flat is already a thin run of pixels:
    # taking its last column off would take all of it)
    if abs(hd[1] - el[1]) >= abs(hd[0] - el[0]) * 1.2:
        for (x, y, t, u) in limb_px([el, hd], 3):
            if u == 2 and t > 0.25:
                buf.erase(x, y)
    # the plait: a binding every few pixels
    acc = 0.0
    for a, b in zip(pts[:-1], pts[1:]):
        L = math.hypot(b[0] - a[0], b[1] - a[1])
        n = int(L)
        for i in range(n + 1):
            if int(acc + i) % 6 == 4:
                x = a[0] + (b[0] - a[0]) * i / max(1, n)
                y = a[1] + (b[1] - a[1]) * i / max(1, n)
                for d in (-1, 0, 1):
                    if buf.filled(int(round(x)) + d, int(round(y))):
                        buf.px(x + d, y, WOOD, max(1, 2 - dark))
        acc += L
    # the elbow: a knot
    buf.px(el[0], el[1], WOOD, max(1, 3 - dark))
    buf.px(el[0] - 1, el[1], WOOD, max(1, 2 - dark))
    # fingers
    ang, spread, ln = fing
    for k in range(4):
        a = math.radians(ang + spread * (k - 1.5) / 1.5)
        l2 = ln * (0.85, 1.1, 1.0, 0.75)[k]
        for i in range(1, int(l2) + 1):
            c = (i / max(1.0, l2)) ** 2 * curl * (1 if k < 2 else -1)
            x = hd[0] + math.cos(a) * i - math.sin(a) * c
            y = hd[1] + math.sin(a) * i + math.cos(a) * c
            s = (4 if k < 2 else 3) - dark
            ramp = KHAKI
            if i >= int(l2):
                ramp, s = (STRAW, 5 - dark) if not alight else (EMBER, 4)
            buf.px(x, y, ramp, max(1, s))


FLAME = [[".....5....", "....55....", "....454...", "...4554...", "...45543..", "..345543..", "..3455443.", "..3445543.", "...34443..", "....333..."],
         ["....5.....", "....55....", "...4554...", "...4554...", "..345543..", "..345544..", ".3445543..", ".3455443..", "..34443...", "...333...."],
         ["......5...", ".....55...", "....455...", "...45543..", "...45544..", "..3455443.", "..3445543.", "..3455443.", "...34443..", "....333..."]]
FL = {'5': (EMBER, 5), '4': (EMBER, 4), '3': (EMBER, 3), '2': (RED, 3)}


def brand(buf, hx, hy, f=0, ang=-90):
    """A twist of dry reed, lit at the end."""
    a = math.radians(ang)
    for i in range(-3, 9):
        x, y = hx + math.cos(a) * i, hy + math.sin(a) * i
        buf.px(x, y, STRAW, 4 if i % 3 else 3)
        buf.px(x + 1, y, WOOD if i % 4 == 0 else STRAW, 2)
    tx, ty = hx + math.cos(a) * 9, hy + math.sin(a) * 9
    buf.stamp(int(round(tx)) - 5, int(round(ty)) - 8, FLAME[f % 3], FL)


def doll_wip(buf, x, y, stage):
    """The doll she was making when you walked in."""
    # a body of bent reeds, lying on its back
    n = (6, 10, 13)[stage]
    for i in range(n):
        buf.px(x + i, y, STRAW, 4 if i % 3 else 3)
        buf.px(x + i, y + 1, STRAW, 3 if i % 2 else 2)
        if i % 4 == 2:
            buf.px(x + i, y, WOOD, 2)
            buf.px(x + i, y + 1, WOOD, 1)
    if stage >= 1:
        buf.rect(x + n, y - 1, x + n + 2, y + 1, STRAW, 3)       # the head
        buf.px(x + n, y - 1, STRAW, 4)
        buf.px(x + n + 1, y, INK, 0)
    if stage >= 2:
        for (dx, dy) in ((4, -1), (5, -2), (6, -3), (8, 2), (9, 3)):
            buf.px(x + dx, y + dy, STRAW, 3)
    # loose reeds beside it
    for k in range(3):
        for i in range(5 + k):
            buf.px(x - 3 + i + k * 2, y + 3 + k % 2, OLIVE if k == 1 else STRAW, 3 if i % 2 else 2)


# ------------------------------------------------------------------ the figure

def figure(p, alight=False):
    b = Buf(FW, FH)
    drop = p['drop']
    waist = (OX + p['sway'], G - 44 + drop)
    flare = p['flare'] + drop * 0.35
    cage = (waist[0] + p['lean'] * 0.5, waist[1] - 11)
    sh_y = waist[1] - 22
    shx = waist[0] + p['lean']
    nS = (shx + 6, sh_y + 2)
    fS = (shx - 6, sh_y + 2)
    nE = (nS[0] + p['nE'][0], nS[1] + p['nE'][1])
    nH = (nS[0] + p['nH'][0], nS[1] + p['nH'][1])
    fE = (fS[0] + p['fE'][0], fS[1] + p['fE'][1])
    fH = (fS[0] + p['fH'][0], fS[1] + p['fH'][1])
    f = p['fringe']

    def clampg(pt):
        return (pt[0], min(pt[1], G - 1))
    nH, fH, nE, fE = clampg(nH), clampg(fH), clampg(nE), clampg(fE)

    # the doll on the ground, behind everything
    if p['doll'] is not None:
        d = Buf(FW, FH)
        doll_wip(d, OX + p['doll'][0], G - 4, p['doll'][1])
        d.outline()
        b.blit(d)
    # far arm
    fa = Buf(FW, FH)
    arm(fa, fS, fE, fH, p['fF'], dark=1, alight=alight)
    fa.outline()
    b.blit(fa)
    if p['near_behind']:
        na = Buf(FW, FH)
        arm(na, nS, nE, nH, p['nF'], alight=alight)
        na.outline()
        b.blit(na)
    # the skirt
    sk = Buf(FW, FH)
    skirt(sk, waist, G, p['trail'], flare, f, alight)
    sk.outline()
    b.blit(sk)
    # the cage
    cg = Buf(FW, FH)
    ribcage(cg, cage[0], cage[1], p['ribs'], p['ember'], alight, f)
    cg.outline()
    b.blit(cg)
    # head and crown
    hx = int(round(shx - 3 + p['head'][0]))
    hy = int(round(sh_y - 12 + p['head'][1]))
    cr = Buf(FW, FH)
    crown(cr, hx + 4, hy - 2, p['crown'], p['crown_len'], alight)
    cr.outline()
    b.blit(cr)
    hd = Buf(FW, FH)
    head(hd, hx, hy, p['nod'], alight)
    hd.outline()
    b.blit(hd)
    # near arm, over the body
    if not p['near_behind']:
        na = Buf(FW, FH)
        arm(na, nS, nE, nH, p['nF'], alight=alight)
        if p['brand'] is not None:
            brand(na, nH[0], nH[1], p['brand'], p['nF'][0])
        na.outline()
        b.blit(na)
    # strands she is drawing up out of the ground
    if p['threads']:
        for (hand, k) in ((nH, 0), (fH, 1)):
            for j in range(p['threads']):
                x0 = hand[0] + (j - 1) * 3
                gx = x0 + (6 if k == 0 else -6) + j * 2
                n = int(G - hand[1])
                for i in range(2, n):
                    if (i + j * 2 + f * 3) % 5 < 3:
                        b.px(x0 + (gx - x0) * i / max(1, n), hand[1] + i, STRAW, 4 if j % 2 else 3)
    return b


# ------------------------------------------------------------------ poses

def boss_pose(anim, i):
    S = math.sin
    if anim == 'wait':
        # sunk down over her work, hands going
        w = (0, 1, 0, -1)[i]
        return pose(drop=20, lean=7, head=(4, 3), nod=1, crown=i * 0.8, ember=(2, 2, 1, 2)[i],
                    nE=(8, 10), nH=(18 + w, 34 - abs(w)), fE=(2, 12), fH=(22 - w, 32 + abs(w)),
                    nF=(60, 30, 6), fF=(70, 30, 6), flare=2, fringe=i)
    if anim == 'rise':
        k = (0.2, 0.5, 0.8, 1.0)[i]
        return pose(drop=int(20 * (1 - k)), lean=int(7 - 6 * k), head=(int(4 * (1 - k)), int(3 * (1 - k))), nod=1 if k < 0.6 else 0,
                    crown=i * 0.7, ember=(2, 3, 3, 2)[i],
                    nE=(8 - 4 * k, 10 + 19 * k), nH=(18 - 15 * k, 34 + 26 * k), fE=(2 - 7 * k, 12 + 17 * k), fH=(22 - 29 * k, 32 + 26 * k),
                    nF=(60 + 35 * k, 30, 7), fF=(70 + 30 * k, 30, 7), flare=2 * (1 - k), fringe=i)
    if anim == 'idle':
        s = (0, 1, 0, -1)[i]
        return pose(sway=s, lean=1 - s, drop=(0, 0, 1, 0)[i], crown=i * 1.57, ember=(2, 3, 2, 2)[i], fringe=i,
                    nH=(9 + s, 61), fH=(-11 + s, 59), nE=(7 + s, 28), fE=(-8, 28))
    if anim == 'glide':
        ph = i / 6.0 * math.tau
        return pose(sway=0, lean=5, drop=(0, 1, 1, 0, -1, 0)[i], head=(1, 0), crown=ph + 2, ember=2 + (i % 3 == 0),
                    trail=-8 + int(round(S(ph) * 2)), fringe=i, flare=1,
                    nE=(-1, 28), nH=(-9 + int(round(S(ph) * 2)), 55), fE=(-9, 27), fH=(-17 + int(round(S(ph + 1) * 2)), 51),
                    nF=(150, 24, 8), fF=(155, 24, 8))
    if anim == 'weave_wind':
        # both arms go up, fingers spread: she is choosing where
        k = (0, 1, 2)[i]
        return pose(lean=-1, head=(0, -1), nod=-1, crown=k * 1.2, ember=3 if k == 1 else 2, fringe=k, flare=1,
                    nE=(13, -7 - k), nH=(17 + k, -29 - k * 2), fE=(-12, -8 - k), fH=(-15 - k, -30 - k * 2),
                    nF=(-80, 70, 9), fF=(-100, 70, 9))
    if anim == 'weave':
        # hand over hand, drawing the walls up out of the ground
        a = ((16, -30), (20, -8), (14, 12), (19, -12))[i]
        c = ((-13, 10), (-18, -10), (-15, -30), (-19, -8))[i]
        return pose(lean=0, sway=(1, 0, -1, 0)[i], head=(0, 0), crown=i * 1.5, ember=3 if i % 2 else 2, fringe=i, flare=1,
                    nE=(12, -4 if a[1] < 0 else 8), nH=a, fE=(-12, -4 if c[1] < 0 else 8), fH=c,
                    nF=(100 if a[1] > -20 else -70, 50, 8), fF=(80 if c[1] > -20 else -110, 50, 8), threads=2)
    if anim == 'brand_wind':
        # a hand into her own ribs, and out with fire in it
        if i == 0:
            return pose(lean=0, nE=(9, 12), nH=(-2, 12), nF=(180, 20, 4), ribs=1, ember=3, head=(0, 1), nod=1, crown=0.5)
        if i == 1:
            return pose(lean=0, nE=(10, 11), nH=(-3, 13), nF=(180, 20, 3), ribs=2, ember=3, head=(0, 1), nod=1, crown=1.0, fringe=1)
        if i == 2:
            return pose(lean=-1, nE=(12, 4), nH=(10, -12), nF=(-80, 10, 3), ribs=1, ember=2, brand=0, crown=1.6, fringe=2)
        return pose(lean=-4, nE=(6, -10), nH=(-2, -30), nF=(-100, 10, 3), ribs=0, ember=2, brand=1, head=(-1, 0), nod=-1, crown=2.2, fringe=3,
                    fE=(-2, 26), fH=(6, 50), fF=(60, 26, 7))
    if anim == 'brand_hold':
        return pose(lean=-4, nE=(6, -10), nH=(-2 - i, -30 - i), nF=(-100, 10, 3), brand=1 + i, head=(-1, 0), nod=-1, crown=2.2 + i, fringe=i,
                    fE=(-2, 26), fH=(6, 50), fF=(60, 26, 7), ember=2 + i)
    if anim == 'brand_throw':
        if i == 0:
            return pose(lean=3, nE=(12, -12), nH=(22, -22), nF=(-30, 40, 8), head=(1, 0), crown=3.0, trail=-2, fringe=1,
                        fE=(-8, 24), fH=(-14, 46), fF=(140, 26, 7))
        if i == 1:
            return pose(lean=7, nE=(16, 0), nH=(32, 8), nF=(20, 50, 9), head=(2, 1), nod=1, crown=3.6, trail=-4, fringe=2,
                        fE=(-10, 22), fH=(-18, 42), fF=(150, 26, 7))
        return pose(lean=4, nE=(12, 14), nH=(18, 40), nF=(70, 40, 8), head=(1, 0), crown=4.2, trail=-2, fringe=3,
                    fE=(-8, 26), fH=(-12, 50), fF=(130, 26, 7))
    if anim == 'lash_wind':
        k = i
        return pose(lean=-4 - k, sway=-k, head=(-1, 0), crown=k * 1.1, ember=2 + (k == 2), fringe=k, trail=2,
                    nE=(-4, -12 - k), nH=(-16 - k * 2, -24 - k * 2), nF=(-140, 30, 9), near_behind=False,
                    fE=(4, 26), fH=(14, 52), fF=(40, 26, 8))
    if anim == 'lash':
        if i == 0:
            return pose(lean=6, head=(2, 1), nod=1, crown=3.3, trail=-4, fringe=1,
                        nE=(18, -4), nH=(40, 10), nF=(25, 16, 12), fE=(-8, 24), fH=(-16, 44), fF=(150, 26, 7))
        if i == 1:
            return pose(lean=9, head=(3, 2), nod=1, crown=3.9, trail=-6, fringe=2, drop=2,
                        nE=(22, 14), nH=(38, 46), nF=(10, 12, 11), fE=(-10, 22), fH=(-20, 40), fF=(160, 26, 7))
        return pose(lean=7, head=(2, 1), nod=1, crown=4.4, trail=-4, fringe=3, drop=1,
                    nE=(20, 16), nH=(38, 48), nF=(20, 20, 10), fE=(-9, 24), fH=(-16, 44), fF=(150, 26, 7))
    if anim == 'call':
        # she bows to the ground and her children get up out of it
        k = (0, 1, 2, 3)[i]
        d = (6, 14, 16, 10)[i]
        return pose(drop=d, lean=6 + (2 if k in (1, 2) else 0), head=(3, 2), nod=1, crown=k * 0.9, ember=3 if k >= 2 else 2, flare=3, fringe=k,
                    nE=(12, 12), nH=((24, 40), (30, 34), (28, 22), (22, 6))[i], fE=(-10, 12), fH=((-20, 40), (-26, 34), (-24, 22), (-20, 6))[i],
                    nF=(60 if k < 2 else -60, 50, 9), fF=(120 if k < 2 else -120, 50, 9), threads=1 if k >= 2 else 0)
    if anim == 'rush_wind':
        k = i
        return pose(lean=4 + k, drop=2, head=(2, 2), nod=1, crown=k * 1.3, ember=3, fringe=k, flare=2, trail=1,
                    nE=(14, -2 - k), nH=(30 + k, -8 - k * 2), fE=(-14, -2 - k), fH=(-28 - k, -8 - k * 2),
                    nF=(-20, 70, 10), fF=(-160, 70, 10))
    if anim == 'rush':
        ph = i / 4.0 * math.tau
        return pose(lean=10, drop=3, head=(3, 2), nod=0, crown=ph + 2, ember=3, trail=-13 + int(round(S(ph) * 2)), fringe=i, flare=2,
                    nE=(14, 2), nH=(32, 6 + int(round(S(ph) * 3))), fE=(6, -6), fH=(24, -16 - int(round(S(ph) * 3))),
                    nF=(10, 60, 11), fF=(-10, 60, 11))
    if anim == 'stride':
        # she comes for you: arms held out, hem streaming
        ph = i / 6.0 * math.tau
        return pose(lean=6, drop=(0, 1, 1, 0, -1, 0)[i], head=(2, 0), crown=ph + 1, ember=3 if i % 3 == 0 else 2,
                    trail=-9 + int(round(S(ph) * 2)), fringe=i, flare=1,
                    nE=(13, 6), nH=(27, 2 + int(round(S(ph) * 2))), fE=(8, -2), fH=(22, -12 - int(round(S(ph) * 2))),
                    nF=(-5, 60, 10), fF=(-20, 60, 10))
    if anim == 'clasp':
        if i == 0:
            return pose(lean=7, drop=2, head=(3, 1), nod=1, crown=2.0, ember=3, trail=-4, fringe=1, flare=2,
                        nE=(16, 0), nH=(34, 10), fE=(-14, 0), fH=(-28, 12), nF=(60, 50, 10), fF=(120, 50, 10))
        if i == 1:
            return pose(lean=8, drop=4, head=(4, 2), nod=1, crown=2.6, ember=3, trail=-2, fringe=2, flare=3,
                        nE=(15, 12), nH=(-2, 22), fE=(-13, 12), fH=(8, 24), nF=(170, 40, 10), fF=(10, 40, 10))
        return pose(lean=5, drop=2, head=(2, 1), nod=1, crown=3.2, ember=2, fringe=3, flare=2,
                    nE=(13, 14), nH=(8, 34), fE=(-12, 14), fH=(-6, 34), nF=(120, 40, 9), fF=(60, 40, 9))
    if anim == 'hit':
        return pose(lean=-5, sway=-1, head=(-2, -1), nod=-1, crown=1.0, ember=3, trail=3, fringe=2,
                    nE=(10, 20), nH=(16, 44), fE=(-10, 18), fH=(-18, 40), nF=(60, 50, 8), fF=(140, 50, 8))
    if anim == 'panic':
        # she has caught: beating at herself
        k = i
        up = k % 2 == 0
        return pose(sway=(-3, 2, 3, -2)[k], lean=(-3, 4, 3, -4)[k], head=((-2, -1), (2, 0), (2, -1), (-2, 0))[k], nod=-1, crown=k * 1.9, ember=3, fringe=k,
                    trail=(3, -3, -3, 3)[k], flare=2,
                    nE=(12, -6) if up else (10, 10), nH=(8, -30) if up else (-2, 4), fE=(-10, 8) if up else (-12, -6), fH=(2, 6) if up else (-10, -30),
                    nF=(-90 if up else 170, 60, 9), fF=(10 if up else -90, 60, 9))
    if anim == 'dazed':
        k = i
        return pose(drop=12 + (k % 2), lean=8, sway=(0, 1, 0, -1)[k], head=(5, 5 + (k % 2)), nod=1, crown=4.0 + k * 0.4, crown_len=0.9, ember=1, flare=3, fringe=k,
                    nE=(8, 16), nH=(20, 38), fE=(-4, 18), fH=(10, 40), nF=(20, 40, 8), fF=(30, 40, 8))
    if anim == 'ignite':
        if i == 0:
            return pose(lean=-1, drop=2, head=(0, 1), nod=1, ribs=1, ember=3, nE=(9, 12), nH=(-1, 12), fE=(-8, 12), fH=(4, 14), nF=(180, 20, 4), fF=(0, 20, 4), crown=0.4)
        if i == 1:
            return pose(lean=-2, drop=3, head=(-1, 0), nod=-1, ribs=2, ember=3, nE=(12, 8), nH=(8, 10), fE=(-12, 8), fH=(-6, 12), nF=(60, 40, 6), fF=(120, 40, 6), crown=1.0, fringe=1)
        if i == 2:
            return pose(lean=-4, head=(-2, -1), nod=-1, ribs=2, ember=3, nE=(14, -4), nH=(26, -18), fE=(-14, -4), fH=(-26, -18), nF=(-50, 70, 10), fF=(-130, 70, 10), crown=1.8, fringe=2, flare=3)
        return pose(lean=0, head=(0, 0), ribs=2, ember=3, nE=(12, 4), nH=(20, 22), fE=(-12, 4), fH=(-20, 22), nF=(60, 60, 9), fF=(120, 60, 9), crown=2.5, fringe=3, flare=2)
    return pose()


def heap(k=1.0, alight=False, ember=1):
    """What is left when the weave lets go: the skirt slumped into a low
    stook, the cage on its side with the ember out, the head beside it and
    the crown spilled across the ground. k: 0 just fallen .. 1 settled."""
    b = Buf(FW, FH)
    top = int(21 - 5 * k)
    # far arm, flung out behind
    fa = Buf(FW, FH)
    arm(fa, (OX - 22, G - 6), (OX - 32, G - 2), (OX - 42 - 2 * k, G - 1), (175, 40, 7), dark=1, alight=alight)
    fa.outline()
    b.blit(fa)
    # the cage, over on its side
    sq = Buf(40, 40)
    ribcage(sq, 20, 21, 0, 0, alight)
    sq = sq.rot90(1)
    cg = Buf(FW, FH)
    cg.blit(sq, dx=OX - 37, dy=G - 30 - int(3 * (1 - k)))
    if ember > 1:
        cg.px(OX - 17, G - 11, EMBER, 3)
    cg.outline()
    b.blit(cg)
    # the crown, spilled to the right, and the head
    hx, hy = OX + 19 + int(2 * k), G - 10 - int(3 * (1 - k))
    cr = Buf(FW, FH)
    crown(cr, hx + 8, hy + 5, 2.0, 1.0, alight, rot=78 - 14 * (1 - k))
    cr.outline()
    b.blit(cr)
    hd = Buf(FW, FH)
    hd.stamp(hx - 1, hy, HEAD_DOWN[:10], HD)
    hd.outline()
    b.blit(hd)
    # the skirt: a low stook
    sk = Buf(FW, FH)
    skirt(sk, (OX + 3, G - top), G, 0, 4 + 4 * k, 2, alight)
    sk.outline()
    b.blit(sk)
    # near arm across the front
    na = Buf(FW, FH)
    arm(na, (OX - 2, G - 9), (OX - 12, G - 2), (OX - 24 + 2 * k, G), (170, 50, 7), alight=alight)
    na.outline()
    b.blit(na)
    return b


def death_frame(i, alight):
    if i == 0:
        return figure(pose(lean=-5, sway=-1, head=(-2, -1), nod=-1, crown=1.0, ember=3, ribs=2, trail=3,
                           nE=(12, 0), nH=(22, -14), fE=(-12, 0), fH=(-22, -12), nF=(-60, 60, 9), fF=(-120, 60, 9)), alight)
    if i == 1:
        return figure(pose(lean=2, drop=8, head=(2, 3), nod=1, crown=2.0, ember=1, ribs=2, flare=3,
                           nE=(10, 14), nH=(16, 34), fE=(-10, 14), fH=(-16, 34), nF=(80, 40, 8), fF=(100, 40, 8)), alight)
    if i == 2:
        return figure(pose(lean=6, drop=24, head=(5, 6), nod=1, crown=3.0, crown_len=0.9, ember=1, ribs=2, flare=5,
                           nE=(10, 10), nH=(22, 22), fE=(-8, 10), fH=(-20, 22), nF=(40, 40, 8), fF=(140, 40, 8)), alight)
    if i == 3:
        return figure(pose(lean=9, drop=29, head=(8, 9), nod=1, crown=3.6, crown_len=0.85, ember=0, ribs=2, flare=4,
                           nE=(8, 6), nH=(22, 12), fE=(-10, 6), fH=(-24, 10), nF=(20, 40, 8), fF=(160, 40, 8)), alight)
    return heap((0.0, 1.0)[i - 4], alight, 1)


ANIMS = [('wait', 4, 3, True), ('rise', 4, 6, False), ('idle', 4, 4, True), ('glide', 6, 8, True),
         ('weave_wind', 3, 8, True), ('weave', 4, 8, True),
         ('brand_wind', 4, 9, False), ('brand_hold', 2, 8, True), ('brand_throw', 3, 10, False),
         ('lash_wind', 3, 7, False), ('lash', 3, 10, False), ('call', 4, 5, False),
         ('rush_wind', 3, 8, True), ('rush', 4, 12, True), ('stride', 6, 9, True), ('clasp', 3, 9, False),
         ('hit', 1, 6, False), ('panic', 4, 10, True), ('dazed', 4, 4, True), ('ignite', 4, 5, False),
         ('death', 6, 5, False)]


def make_frame(alight):
    pal = PAL_ALIGHT if alight else PAL

    def fn(anim, i):
        if anim == 'death':
            b = death_frame(i, alight)
        elif anim == 'ignite' and not alight and i >= 2:
            return ghost(figure(boss_pose(anim, i), True).image(PAL_ALIGHT), -2, -1, 0.24)
        else:
            b = figure(boss_pose(anim, i), alight)
        return ghost(b.image(pal), -2, -1, 0.24)
    return fn


# ------------------------------------------------------------------ her children

DW, DH = 36, 40
DOX, DG = 17, 35

DOLL_PAL = build_palette({
    STRAW: '#dcbc68', OLIVE: '#97a052', WOOD: '#7d5a38', KHAKI: '#b08a4a', DARK: '#3b3038',
})

DHEAD = [".3443.",
         "344332",
         "3k43k2",
         "343322",
         ".3t32."]
DHD = {'2': (STRAW, 2), '3': (STRAW, 3), '4': (STRAW, 4), 'k': (INK, 0), 't': (PORTAL, 4)}


def doll_frame(anim, i):
    """A corn dolly as high as a knee: a plaited head, a twist for arms, a
    skirt of reed ends it shuffles along on, and a coal where a heart goes."""
    b = Buf(DW, DH)
    tilt = 0            # the whole doll rocks from side to side
    hop = 0
    arms = 0            # -1 hanging, 0 out, 1 up
    ember = 1
    burn = 0            # 0 none .. 3 well alight
    sink = 0            # rising out of the ground
    apart = 0           # falling apart 0..3
    if anim == 'idle':
        hop = (0, 0)[i]
        tilt = (0, 0)[i]
        ember = (1, 2)[i]
    elif anim == 'walk':
        tilt = (-2, 0, 2, 0)[i]
        hop = (0, 1, 0, 1)[i]
        arms = (0, -1, 0, -1)[i]
    elif anim == 'flare':
        arms = 1
        hop = (0, 1, 2, 2)[i]
        ember = (2, 3, 3, 3)[i]
        burn = (0, 1, 2, 3)[i]
        tilt = (0, -1, 1, 0)[i]
    elif anim == 'hit':
        tilt = -3
        arms = 1
    elif anim == 'rise':
        sink = (16, 10, 4)[i]
        arms = (-1, 0, 1)[i]
        tilt = (1, -1, 0)[i]
    elif anim == 'death':
        apart = i + 1
        tilt = (-2, -4, -5, -5)[i]
        ember = (1, 1, 0, 0)[i]
    base = DG + sink
    cx = DOX
    top = base - 20 - hop

    def sx(y):
        """Lean: columns shift with height."""
        return int(round(tilt * (base - y) / 20.0))
    if apart >= 3:
        # a scatter of reeds and the head
        for n in range(9):
            x0 = cx - 9 + n * 2 + (n % 3)
            for j in range(4 + n % 3):
                b.px(x0 + j * (1 if n % 2 else -1) * 0.8, DG - (n % 3) - (0 if apart == 4 else j % 2), STRAW if n % 3 else OLIVE, 3 if j % 2 else 2)
        b.stamp(cx + 4, DG - 5, DHEAD, DHD)
        if apart == 3:
            b.px(cx - 2, DG - 3, EMBER, 2)
        b.outline()
        return b
    # the skirt: a cone of reed ends
    sk = Buf(DW, DH)
    wy = top + 9
    for y in range(wy, base + 1):
        t = (y - wy) / max(1.0, base - wy)
        hw = 1.6 + 5.2 * (t ** 0.8) + (1.5 if apart else 0) * t
        for x in range(int(round(cx - hw)), int(round(cx + hw)) + 1):
            u = (x - (cx - hw)) / max(1.0, 2 * hw)
            k = int(u * 6)
            if y > base - (0, 2, 0, 1, 2, 0, 1)[k % 7]:
                continue
            ramp = OLIVE if k in (2, 5) else STRAW
            s = 3 + (1 if u < 0.25 else 0) - (1 if u > 0.7 else 0)
            if t > 0.5 and (u * 6) - k > 0.7 and k % 2 == 0:
                ramp, s = INK, 1
            if burn >= 2 and y >= base - 2 - burn:
                ramp, s = (DARK, 2) if (x + y) % 2 else (EMBER, 4)
            sk.px(x + sx(y), y, ramp, s)
    for x in range(cx - 2, cx + 3):
        sk.px(x + sx(wy), wy, WOOD, 2 if x > cx else 3)
    sk.outline()
    # arms: one twist of straw through the shoulders
    ar = Buf(DW, DH)
    ay = top + 7
    for side in (-1, 1):
        dy = (2, 0, -3)[arms + 1] if apart < 2 else 3
        ex, ey = cx + side * 8, ay + dy + (1 if side > 0 and arms == 0 else 0)
        n = 8
        for j in range(n + 1):
            x = cx + side * j
            y = ay + (ey - ay) * (j / n) ** 1.5
            ar.px(x + sx(ay), y, KHAKI, 4 if side < 0 else 3)
            if j == n:
                ar.px(x + sx(ay) + side, y - 1, STRAW, 4)
                ar.px(x + sx(ay) + side, y + 1, STRAW, 3)
                if burn >= 1:
                    ar.px(x + sx(ay) + side, y - 2, EMBER, 5)
                    ar.px(x + sx(ay) + side, y - 3, EMBER, 4)
            if j == 5:
                ar.px(x + sx(ay), y, WOOD, 2)
    ar.outline()
    b.blit(ar)
    b.blit(sk)
    # chest: a knot, and the coal in it
    ch = Buf(DW, DH)
    cyy = top + 7
    ch.rect(cx - 2 + sx(cyy), cyy - 1, cx + 2 + sx(cyy), cyy + 2, STRAW, 3)
    ch.px(cx - 2 + sx(cyy), cyy - 1, STRAW, 4)
    ch.px(cx + 2 + sx(cyy), cyy + 2, STRAW, 2)
    if ember:
        ch.px(cx + sx(cyy), cyy, EMBER, 3 + min(2, ember))
        ch.px(cx + 1 + sx(cyy), cyy, EMBER, 2 + min(2, ember))
        if ember >= 2:
            ch.px(cx + sx(cyy), cyy + 1, EMBER, 3)
        if ember >= 3:
            ch.px(cx + sx(cyy), cyy - 1, EMBER, 5)
            ch.px(cx - 1 + sx(cyy), cyy, EMBER, 4)
    else:
        ch.px(cx + sx(cyy), cyy, INK, 0)
    ch.outline()
    b.blit(ch)
    # head, with three rush ends for hair
    hd = Buf(DW, DH)
    hx, hy = cx - 3 + sx(top + 2) + (2 if apart == 2 else 0), top + (3 if apart == 2 else 0)
    hd.stamp(hx, hy, DHEAD, DHD)
    for (dx, ln) in ((1, 3), (3, 4), (5, 2)):
        for j in range(ln):
            hd.px(hx + dx + (1 if j > 1 and dx > 2 else 0) - (1 if j > 1 and dx < 2 else 0), hy - 1 - j, GREEN if dx != 3 else OLIVE, 3 if j < ln - 1 else 4)
            if burn >= 2 and j == ln - 1:
                hd.px(hx + dx, hy - 1 - j, EMBER, 5)
    hd.outline()
    b.blit(hd)
    if burn >= 1:
        # flames getting up
        f = Buf(DW, DH)
        pts = ((cx - 3, top + 4), (cx + 4, top + 8), (cx, top - 3))[:burn]
        for n, (fx, fy) in enumerate(pts):
            f.stamp(fx - 4 + sx(fy), fy - 6, [r[2:8] for r in FLAME[(i + n) % 3][2:]], FL)
        b.blit(f)
    if sink:
        # the ground it is climbing out of
        for y in range(DG + 1, DH):
            for x in range(DW):
                b.erase(x, y)
        for x in range(cx - 8, cx + 9):
            if (x * 7) % 3:
                b.px(x, DG, DIRT, 2 if x % 2 else 3)
            if (x * 5) % 4 == 0:
                b.px(x, DG - 1, DIRT, 4)
    return b


DOLL_ANIMS = [('idle', 2, 3, True), ('walk', 4, 7, True), ('flare', 4, 7, False), ('hit', 1, 6, False),
              ('rise', 3, 7, False), ('death', 4, 9, False)]


def doll_img(anim, i):
    return ghost(doll_frame(anim, i).image(DOLL_PAL), -1, -1, 0.25)


# ------------------------------------------------------------------ what she weaves and what grows

PW, PH = 26, 38
POX, PG = 13, 33


def post(stage, variant=0, charred=False):
    """One hurdle of the cage: three stakes with reed woven between them.
    stage 0..2 coming up out of the ground, 3 standing."""
    b = Buf(PW, PH)
    hgt = (6, 13, 20, 25)[stage]
    top = PG - hgt
    stakes = (POX - 9, POX, POX + 9)
    wv = Buf(PW, PH)
    if stage >= 1:
        # the weave: reeds over and under the stakes
        rows = range(top + 4, PG - 1)
        for y in rows:
            r = (y - top) // 2
            for x in range(POX - 11, POX + 12):
                seg = (x - (POX - 11)) // 5
                over = (seg + r) % 2 == 0
                ramp = OLIVE if (r + variant) % 4 == 2 else STRAW
                s = 3
                if (y - top) % 2 == 0:
                    s = 4 if over else 3
                else:
                    s = 3 if over else 2
                if x in (POX - 11, POX + 11):
                    s -= 1
                if not over and (x - (POX - 11)) % 5 == 4:
                    ramp, s = INK, 1
                if charred:
                    ramp, s = (DARK, 2 + (1 if over else 0)) if (x * 3 + y * 5 + variant) % 7 else (EMBER, 4)
                wv.px(x, y, ramp, max(1, s))
        # ragged top edge
        for x in range(POX - 11, POX + 12):
            if (x * 7 + variant * 3) % 5 == 0:
                wv.erase(x, top + 4)
    wv.outline()
    st = Buf(PW, PH)
    for k, x in enumerate(stakes):
        t0 = top + (2, 0, 3)[(k + variant) % 3]
        for y in range(t0, PG + 1):
            if stage >= 1 and (y - top) // 4 % 2 == (k % 2) and y > top + 5 and y < PG - 1:
                continue                                  # the weave passes in front here
            st.px(x, y, WOOD if not charred else DARK, 4 if y < t0 + 2 else 3)
            st.px(x + 1, y, WOOD if not charred else DARK, 2)
        st.px(x, t0 - 1, WOOD if not charred else EMBER, 4)   # cut to a point
    st.outline()
    b.blit(wv)
    b.blit(st)
    if stage < 3:
        # shoots still growing: pale tips, and earth turned up at the foot
        for k, x in enumerate((POX - 6, POX - 2, POX + 4, POX + 7)):
            for j in range(3 + (k + stage) % 3):
                b.px(x + (1 if j > 2 else 0), top - j + 3, OLIVE if k % 2 else STRAW, 4 if j else 3)
            b.px(x, top + 3 - (3 + (k + stage) % 3), STRAW, 5)
        for x in range(POX - 11, POX + 12, 3):
            b.px(x + stage % 2, PG + 1, DIRT, 4 if x % 2 else 2)
            b.px(x + 1, PG + 2, DIRT, 2)
    return b


def post_stub(variant=0):
    b = Buf(26, 10)
    for k, x in enumerate((4, 13, 22)):
        h = (3, 2, 4)[(k + variant) % 3]
        for y in range(7 - h, 8):
            b.px(x, y, WOOD, 3 if y > 7 - h else 4)
            b.px(x + 1, y, WOOD, 2)
    for x in range(2, 24):
        if (x * 5 + variant) % 4 == 0:
            b.px(x, 7, STRAW, 3 if x % 2 else 2)
        if (x * 3 + variant) % 7 == 0:
            b.px(x, 8, OLIVE, 2)
    b.outline()
    return b


RW, RH = 28, 44
ROX, RG = 14, 39


def reeds(stage, sway=0, seed=0):
    """A stand of dry reed, plumes and all. stage 0, 1 growing; 2 grown."""
    b = Buf(RW, RH)
    rnd = random.Random(31 + seed)
    stems = []
    for k in range(11):
        x0 = ROX - 7 + k * 1.4 + rnd.uniform(-0.6, 0.6)
        full = rnd.uniform(22, 33)
        lean = (k - 5) * 0.9 + rnd.uniform(-1.5, 1.5)
        stems.append((x0, full, lean, k))
    stems.sort(key=lambda s: -abs(s[3] - 5))
    part = Buf(RW, RH)
    for (x0, full, lean, k) in stems:
        ln = full * (0.3, 0.62, 1.0)[stage]
        n = int(ln)
        ramp = OLIVE if k % 4 == 1 else STRAW
        for i in range(n + 1):
            t = i / max(1.0, full)
            x = x0 + lean * t * t + sway * t * t * 1.5
            y = RG - i
            s = 3 + (1 if k < 4 else 0) - (1 if k > 7 else 0)
            if i % 7 == 5:
                s -= 1                                   # a joint in the stem
            part.px(x, y, ramp, max(1, s))
        if stage == 2 and k % 2 == 0:
            # the plume: a pale feather leaning with the stem
            tx = x0 + lean + sway * 1.5
            for j in range(6):
                part.px(tx + (j // 2) * (1 if lean >= 0 else -1), RG - n - j + 3, LINEN, 4 if j % 2 else 3)
                if j in (1, 2, 3):
                    part.px(tx + (j // 2 + 1) * (1 if lean >= 0 else -1), RG - n - j + 4, LINEN, 2)
        elif stage < 2:
            part.px(x0 + lean * (ln / full) ** 2, RG - n - 1, STRAW, 5)
    # dead leaves folded down at the foot
    for k in range(5):
        x0 = ROX - 8 + k * 4
        d = -1 if k < 2 else 1
        for j in range(4 + k % 2):
            part.px(x0 + d * j, RG - 3 + j // 2 - (stage == 0) * 0, STRAW if k % 2 else OLIVE, 2 if j > 1 else 3)
    part.outline()
    b.blit(part)
    return b


def effigy(variant):
    """Something she started and left: a shape that almost stands up."""
    b = Buf(30, 48)
    cx, g = 14, 43
    st = Buf(30, 48)
    # the stake it is propped on
    for y in range(g - 34, g + 1):
        st.px(cx + (1 if variant else 0), y, WOOD, 3)
        st.px(cx + 1 + (1 if variant else 0), y, WOOD, 2)
    st.outline()
    b.blit(st)
    bd = Buf(30, 48)
    lean = 3 if variant == 0 else -2
    # a body of bundled reed, bound in three places, coming undone at the bottom
    for y in range(g - 30, g - 3):
        t = (y - (g - 30)) / 27.0
        hw = 4.5 + 2.5 * math.sin(t * math.pi) + (2.5 * t if variant else 0)
        x0 = cx + lean * (1 - t)
        for x in range(int(round(x0 - hw)), int(round(x0 + hw)) + 1):
            u = (x - (x0 - hw)) / (2 * hw)
            k = int(u * 7)
            ramp = OLIVE if k in (1, 4) else STRAW
            s = 3 + (1 if u < 0.25 else 0) - (1 if u > 0.72 else 0)
            if (u * 7) - k > 0.75 and k % 2 == 0 and t > 0.3:
                ramp, s = INK, 1
            if y > g - 8 and (x + y * 2 + variant) % 3 == 0:
                continue
            bd.px(x, y, ramp, s)
        if int(t * 27) in (4, 13, 21):
            for x in range(int(round(x0 - hw)), int(round(x0 + hw)) + 1):
                bd.px(x, y, WOOD, 2 if x > x0 else 3)
    bd.outline()
    b.blit(bd)
    # the head: started, never closed
    hd = Buf(30, 48)
    hx, hy = cx + lean - 4, g - 40
    hd.stamp(hx, hy, HEAD[:9] if variant == 0 else HEAD_DOWN[:9], HD)
    if variant:
        for (dx, dy) in ((8, 1), (9, 2), (9, 3), (10, 4), (8, 0)):
            hd.erase(hx + dx, hy + dy)                    # the weave was never finished on this side
        for j in range(5):
            hd.px(hx + 9 + j // 2, hy - 1 - j, STRAW, 4 if j % 2 else 3)
    hd.outline()
    b.blit(hd)
    # one arm, or the start of one
    ar = Buf(30, 48)
    if variant == 0:
        limb(ar, [(cx + lean + 4, g - 26), (cx + lean + 10, g - 20), (cx + lean + 11, g - 10)], 2, KHAKI)
        for k in range(3):
            ar.px(cx + lean + 10 + k, g - 9 + k, KHAKI, 3)
    else:
        limb(ar, [(cx + lean - 5, g - 26), (cx + lean - 11, g - 28), (cx + lean - 13, g - 34)], 2, KHAKI)
        ar.px(cx + lean - 14, g - 36, STRAW, 4)
        ar.px(cx + lean - 12, g - 36, STRAW, 4)
    ar.outline()
    b.blit(ar)
    # loose reeds at the foot
    for k in range(4):
        for j in range(6 + k):
            b.px(cx - 10 + j + k * 3, g - 1 + (k % 2) + (1 if j > 4 else 0), STRAW if k % 2 else OLIVE, 3 if j % 2 else 2)
    return b


def fire_frames(n=6, w=26, h=34, tongues=4, seed=5):
    """Reed fire: quick, tall, pale at the heart."""
    out = []
    for f in range(n):
        b = Buf(w, h)
        base = h - 4
        for k in range(tongues):
            ph = f / n * math.tau + k * 1.9
            x0 = w / 2 + (k - (tongues - 1) / 2) * (w - 10) / max(1, tongues - 1) * 0.8
            hgt = (h - 10) * (0.55 + 0.4 * (0.5 + 0.5 * math.sin(ph))) * (1.0 if k in (1, 2) else 0.7)
            for t in range(int(hgt)):
                u = t / max(1.0, hgt)
                wv = math.sin(u * 4 + ph) * 1.6 * u
                half = (1 - u) ** 0.8 * (4.2 if k in (1, 2) else 3.2)
                for x in range(int(round(x0 + wv - half)), int(round(x0 + wv + half)) + 1):
                    d = abs(x - (x0 + wv)) / max(0.5, half)
                    if d < 0.35 and u < 0.5:
                        ramp, s = EMBER, 5
                    elif d < 0.7 and u < 0.75:
                        ramp, s = EMBER, 4
                    elif u > 0.8:
                        ramp, s = RED, 3
                    else:
                        ramp, s = EMBER, 3
                    b.px(x, base - t, ramp, s)
            # a loose tongue above
            if (f + k) % 3 == 0:
                ty = base - int(hgt) - 3
                b.px(x0 + wv, ty, EMBER, 4)
                b.px(x0 + wv, ty - 1, EMBER, 3)
        # the bed of coals
        for x in range(4, w - 4):
            if (x * 3 + f) % 4:
                b.px(x, base + 1, EMBER if (x + f) % 3 else RED, 4 if (x + f) % 3 == 0 else 3)
            if (x * 5 + f) % 3 == 0:
                b.px(x, base + 2, RED, 2)
        out.append(b)
    return out


def brand_frames():
    out = []
    for f in range(4):
        b = Buf(18, 18)
        a = math.radians(f * 90 + 20)
        for i in range(-5, 5):
            x, y = 9 + math.cos(a) * i, 9 + math.sin(a) * i
            b.px(x, y, STRAW, 4 if i % 3 else 3)
            b.px(x + (0 if abs(math.cos(a)) > 0.7 else 1), y + (1 if abs(math.cos(a)) > 0.7 else 0), WOOD, 2)
        b.outline()
        tx, ty = 9 + math.cos(a) * 5, 9 + math.sin(a) * 5
        for (dx, dy, s) in ((0, 0, 5), (1, 0, 4), (0, -1, 5), (-1, 0, 4), (0, 1, 4), (0, -2, 4), (1, -1, 3), (-1, -1, 3), (0, -3, 3)):
            b.px(tx + dx, ty + dy, EMBER, s)
        out.append(b)
    return out


def scorch(variant):
    """Burnt ground: a ragged patch of char with ash on it. Drawn part see-through by the game."""
    b = Buf(30, 16)
    rnd = random.Random(90 + variant)
    for y in range(16):
        for x in range(30):
            dx, dy = (x - 15) / 12.0, (y - 8) / 5.5
            d = dx * dx + dy * dy + rnd.uniform(-0.2, 0.2)
            if d < 0.5:
                if (x + y * 2 + variant) % 5:
                    b.px(x, y, DARK, 2 if (x + y) % 3 else 3)
            elif d < 0.95 and (x * 3 + y * 5 + variant) % 3 == 0:
                b.px(x, y, DARK, 3)
    for k in range(5):
        x, y = 7 + rnd.randint(0, 16), 5 + rnd.randint(0, 6)
        b.px(x, y, STONE, 4)
        if k % 2:
            b.px(x + 1, y, STONE, 3)
    for k in range(3):
        x, y = 9 + k * 6 + rnd.randint(-1, 1), 8 + rnd.randint(-2, 2)
        b.px(x, y, INK, 1)
        b.px(x, y - 1, DARK, 3)
        if variant == 0 and k == 1:
            b.px(x, y - 2, EMBER, 2)
    return b


def reedbed(variant):
    """The fen at the edge of the clearing: green reed, thick, with cattails."""
    w, h = (52, 48) if variant < 2 else (38, 42)
    b = Buf(w, h)
    g = h - 5
    rnd = random.Random(60 + variant)
    n = 26 if variant < 2 else 17
    stems = []
    for k in range(n):
        x0 = 5 + k * (w - 10) / (n - 1) + rnd.uniform(-1, 1)
        stems.append((x0, rnd.uniform(h * 0.45, h * 0.8), rnd.uniform(-3, 3) + (k - n / 2) * 0.25, k, rnd.random()))
    back = Buf(w, h)
    front = Buf(w, h)
    for (x0, ln, lean, k, r) in stems:
        tgt = back if k % 2 else front
        ramp = GREEN if r < 0.55 else OLIVE if r < 0.85 else STRAW
        for i in range(int(ln) + 1):
            t = i / ln
            x = x0 + lean * t * t
            s = (3 if k % 2 == 0 else 2) + (1 if x0 < w * 0.35 else 0)
            if i % 9 == 7:
                s -= 1
            tgt.px(x, g - i - (k % 2) * 2, ramp, max(1, s))
            if k % 3 == 0 and i > 3:
                tgt.px(x + 1, g - i - (k % 2) * 2, ramp, max(1, s - 1))
        tx, ty = x0 + lean, g - int(ln) - (k % 2) * 2
        if r > 0.6 and k % 3 != 1:
            for j in range(6):                            # a cattail
                tgt.px(tx, ty - j, LEATHER, 4 if j in (4, 5) else 3)
                tgt.px(tx + 1, ty - j, LEATHER, 2)
            tgt.px(tx, ty - 6, STRAW, 4)
            tgt.px(tx, ty - 7, STRAW, 3)
        else:
            tgt.px(tx, ty - 1, STRAW if r > 0.3 else GREEN, 4)
    # bent blades
    for k in range(5):
        x0 = 8 + k * (w - 16) / 4
        d = -1 if k % 2 else 1
        for j in range(9):
            front.px(x0 + d * j, g - 12 + (j * j) // 7, GREEN, 4 if j < 6 else 3)
    back.outline()
    b.blit(back)
    front.outline()
    b.blit(front)
    # the wet at the foot
    for x in range(3, w - 3):
        if (x * 7 + variant) % 5 < 3:
            b.px(x, g + 1, BLUE, 2 if x % 2 else 3)
        if (x * 3 + variant) % 7 == 0:
            b.px(x, g + 2, BLUE, 4)
    return b


def fen_pool(w, h, seed):
    b = Buf(w, h)
    rnd = random.Random(seed)
    cx, cy = w / 2, h / 2
    lobes = [(rnd.uniform(-0.3, 0.3), rnd.uniform(-0.2, 0.2), rnd.uniform(0.55, 0.8)) for _ in range(3)]
    for y in range(h):
        for x in range(w):
            best = 9.0
            for (lx, ly, lr) in lobes + [(0, 0, 0.8)]:
                dx, dy = (x - cx) / (w / 2) - lx, (y - cy) / (h / 2) - ly
                best = min(best, (dx * dx + dy * dy) / (lr * lr))
            if best < 0.72:
                s = 2
                if (y - cy) < -h * 0.12 and best < 0.5:
                    s = 3
                b.px(x, y, BLUE, s)
            elif best < 1.0:
                b.px(x, y, DIRT, 2 if (x + y) % 2 else 1)
    # light on the water, duckweed, a reed or two
    for k in range(3):
        x, y = int(cx - w * 0.2 + k * w * 0.16), int(cy - h * 0.14 + (k % 2) * 3)
        for j in range(5 - k):
            if b.get(x + j, y) and b.get(x + j, y)[0] == BLUE:
                b.px(x + j, y, BLUE, 5)
    for k in range(8):
        x, y = rnd.randint(4, w - 5), rnd.randint(3, h - 4)
        if b.get(x, y) and b.get(x, y)[0] == BLUE:
            b.px(x, y, GREEN, 4)
            if k % 2:
                b.px(x + 1, y, GREEN, 3)
    return b


def tuft(seed):
    b = Buf(18, 16)
    rnd = random.Random(seed)
    for k in range(9):
        x0 = 4 + k * 1.2
        lean = (k - 4) * rnd.uniform(0.5, 1.0)
        ln = rnd.randint(5, 10)
        for i in range(ln):
            t = i / ln
            b.px(x0 + lean * t * t, 12 - i, GREEN if k % 3 else OLIVE, 4 if i == ln - 1 else 3 if k < 5 else 2)
    b.outline()
    return b


def crop(buf, x0, y0, x1, y1):
    out = Buf(x1 - x0, y1 - y0)
    out.blit(buf, dx=-x0, dy=-y0)
    return out


def build(pack):
    pack.ground = 'arena'
    pack.boss('wickerwife', make_frame(False), ANIMS, FW, FH, (OX, G))
    pack.boss('wickerwife_alight', make_frame(True), ANIMS, FW, FH, (OX, G))
    pack.enemy('wickerwife_doll', doll_img, DOLL_ANIMS, DW, DH, (DOX, DG))
    pack.prop('wickerwife_post', [post(0), post(1), post(2), post(3, 0), post(3, 1), post(3, 0, True)], (POX, PG), PAL)
    pack.prop('wickerwife_stub', [post_stub(0), post_stub(1)], (13, 7), PAL)
    pack.prop('wickerwife_reeds', [reeds(0), reeds(1), reeds(2, 0), reeds(2, 1), reeds(2, 0, 3), reeds(2, -1, 3)], (ROX, RG), PAL)
    pack.prop('wickerwife_effigy', [effigy(0), effigy(1)], (14, 43), PAL)
    pack.prop('wickerwife_fire', fire_frames(), (13, 30), PAL)
    pack.prop('wickerwife_flame', fire_frames(4, 14, 20, 2, 9), (7, 16), PAL)
    pack.prop('wickerwife_brand', brand_frames(), (9, 9), PAL)
    pack.prop('wickerwife_scorch', [scorch(0), scorch(1)], (15, 8), PAL)
    pack.prop('wickerwife_reedbed_a', reedbed(0), (26, 43), PAL)
    pack.prop('wickerwife_reedbed_b', reedbed(1), (26, 43), PAL)
    pack.prop('wickerwife_reedbed_c', reedbed(2), (19, 37), PAL)
    pack.prop('wickerwife_pool_a', fen_pool(56, 26, 3), (28, 13), PAL)
    pack.prop('wickerwife_pool_b', fen_pool(38, 18, 8), (19, 9), PAL)
    pack.prop('wickerwife_tuft_a', tuft(1), (9, 13), PAL)
    pack.prop('wickerwife_tuft_b', tuft(5), (9, 13), PAL)
    # the doll she was making when you walked in: it lies where she left it
    wk = Buf(28, 12)
    doll_wip(wk, 6, 5, 1)
    wk.outline()
    pack.prop('wickerwife_work', wk, (14, 9), PAL)
    rem = heap(1.0, True, 1)
    pack.prop('wickerwife_remains', crop(rem, OX - 50, G - 30, OX + 46, G + 4).image(PAL_ALIGHT), (50, 30))
