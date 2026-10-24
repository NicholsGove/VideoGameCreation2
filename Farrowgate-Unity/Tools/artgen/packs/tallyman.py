"""The Tallyman, Keeper of the Count (floor 2, Crow Acres).

A scarecrow on stilt legs: wide flat hat, a sack head with one lit ember
eye, a long coat shingled with ledger pages, an abacus of crow skulls across
the chest and one arm grown into a notched counting pole taller than he is.
The decoys are the same figure with the eye out: that is the whole fight.

Sheets: `tallyman` (the boss) and `tallyman_decoy` (the same drawing, eye
dark). Props: the scarecrow posts, crows (flying, perched), the burst of
crows he travels as, loose pages and feathers, field dressing, the remains.

    python3 packs/tallyman.py     prints where the eye is in every frame
                                  (the table in TallymanBoss.cs)
"""
import math, os, sys
if __name__ == '__main__':
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from core import *
from enemies import limb, ghost

FW, FH = 120, 140
OX, G = 50, 134            # the ground point: between the stilt tips
POLE_F, POLE_B = 59, 41    # the pole either side of the lashing

PAL = build_palette({
    TOP: '#5a4d61',        # the coat: ledger pages gone dark with ink and rain
    LINEN: '#d6caa4',      # pages that are still pale
    DARK: '#383240',       # the hat, the crows
    BURLAP: '#ad8d5e',     # the sack head
    WOOD: '#8b6f4c',       # stilts and the counting pole
    STRAW: '#c8a552',      # stuffing and twine
    BONE: '#ddd4ba',       # crow skulls
    RUST: '#8a4a34',       # the hatband
    DIRT: '#7d6a50',       # the field
})

# the crows are a shade bluer and lighter than his hat, so they read against the field
CROW_PAL = build_palette({DARK: '#4a4662', BONE: '#e6dcc0', STEEL: '#77809a', LINEN: '#d6caa4'})

# where the eye is in every frame of the boss sheet, for the game to hang a light on
EYES = {}


def pose(**kw):
    p = dict(
        sway=0,                 # hips, sideways
        drop=0,                 # the whole upper body sinks
        lean=0,                 # shoulders ahead of the hips
        footL=(-5, 0),          # far stilt: (x from the ground point, lift)
        footR=(5, 0),           # near stilt
        head=(0, 0),            # head offset
        hang=0,                 # 0 looking ahead .. 2 chin on the chest
        hat=(0, 0), tilt=0.0,   # hat offset and slope
        hand=(17, 8),           # where the pole is lashed to the arm, from the shoulder centre
        ang=87.0,               # direction of the pole's iron tip, degrees (90 = straight down)
        layer='front',          # front, split (the butt passes behind him), behind
        far=(-22, 4), far_front=False,   # the twig hand
        spread=0.0,             # coat flared (or gathered) at the hem
        opened=0,               # coat thrown open: 0..3
        flut=0,                 # flutter phase of the pages
        eye='lit',              # lit, flare, dim, dark
        beads=(0, 0),           # skulls slid along the two strings
        loose=(),               # pages in the air: (x, y, frame), from the ground point
        smear=None,             # the arc the pole just swept: (angle from, angle to)
        dust=0,                 # earth thrown up where the pole struck
        hatless=False, headless=False, poleless=False,
        coat_len=1.0,           # the coat emptying out
        free_pole=None,         # the pole standing on its own: degrees
        free_hat=None,          # the hat on its own: (x, y, tilt), from the ground point
    )
    p.update(kw)
    return p


# ------------------------------------------------------------------ parts

def stilt(buf, top, foot, dark=0):
    """A stilt leg: a pole that ends in a cut fence-post point."""
    x0, y0 = top
    x1, y1 = foot
    n = int(max(abs(y1 - y0), abs(x1 - x0)))
    for i in range(n + 1):
        t = i / max(1, n)
        x = int(round(x0 + (x1 - x0) * t))
        y = int(round(y0 + (y1 - y0) * t))
        rem = n - i
        if rem >= 6:
            cols = ((-1, 4), (0, 3), (1, 2))
        elif rem >= 3:
            cols = ((-1, 5), (0, 4))        # the fresh cut of the point
        else:
            cols = ((0, 5),)
        for c, s in cols:
            buf.px(x + c, y, WOOD, max(1, s - dark))
        # twine where the stilt is spliced, and a knot in the grain lower down
        if rem in (19, 20):
            for c in (-1, 0, 1):
                buf.px(x + c, y, STRAW, (3 if rem == 20 else 2) - dark)
        if rem == 11:
            buf.px(x, y, WOOD, 1)


def coat_rows(sh, hip, hem_y, spread):
    """Left and right edge of the coat for every row, shoulders to hem."""
    rows = []
    span = max(1, hem_y - sh[1])
    for y in range(sh[1], hem_y + 1):
        t = (y - sh[1]) / span
        cx = sh[0] + (hip[0] - sh[0]) * min(1.0, t * 1.2)
        hw = max(5.0, 7.0 + 5.5 * (t ** 0.8) + spread * t * t)
        rows.append((y, int(round(cx - hw)), int(round(cx + hw)), cx, t))
    return rows


HEM = [2, 0, 3, 1, 4, 0, 2, 3, 1, 2, 0, 3]
PALE = {1, 4, 8}


def _h(a, b, c=0):
    return ((a * 7349 + b * 9151 + c * 3571 + ((a + 3) * (b + 5)) % 97 * 31) % 1000) / 1000.0


def coat(buf, sh, hip, hem_y, spread=0.0, flut=0, opened=0):
    """A long coat shingled with ledger pages: each sheet has a lit lower
    edge and throws a line of shadow on the one beneath it."""
    rows = coat_rows(sh, hip, hem_y, spread)
    y0 = sh[1]
    inside = {}
    for (y, xl, xr, cx, t) in rows:
        for x in range(xl, xr + 1):
            inside[(x, y)] = (xl, xr)
            buf.px(x, y, TOP, 2)
    r = 0
    y = y0 + 1
    while y <= hem_y:
        hgt = 6 if r % 3 else 5
        (_, xl, xr, cx, t) = rows[min(len(rows) - 1, y - y0)]
        x = xl - (r * 3) % 5
        k = 0
        while x <= xr + 3:
            w = 5 + int(_h(r, k) * 3)
            tone = -1 if _h(r, k, 1) < 0.22 else 0
            sag = 1 if _h(r, k, 2) < 0.35 else 0
            pale = _h(r, k, 3) < 0.15 and r > 2
            lit = _h(r, k, 5) < 0.7
            ramp = LINEN if pale else TOP
            for yy in range(y, y + hgt + sag):
                for xx in range(x, x + w):
                    if (xx, yy) not in inside:
                        continue
                    el, er = inside[(xx, yy)]
                    s = 3 + tone
                    if xx <= el + 1:
                        s += 1
                    if xx >= er - 3:
                        s -= 1
                    if yy == y:
                        s -= 1                              # under the sheet above
                    if yy == y + hgt + sag - 1 and lit:
                        s += 1                              # the lit lower edge
                    if xx == x + w - 1 and yy < y + hgt + sag - 1 and yy > y + 1:
                        s -= 1                              # the gap to the next sheet
                    if pale:
                        s = max(2, min(4, s))
                    buf.px(xx, yy, ramp, max(1, min(5, s)))
            if pale:
                for xx in range(x + 1, x + w - 2):
                    if (xx, y + 2) in inside:
                        buf.px(xx, y + 2, LINEN, 1)         # a ruled line of figures
            x += w
            k += 1
        y += hgt
        r += 1
    for (yy, xl, xr, cx, t) in rows:
        buf.px(xr, yy, TOP, 1)
    # the hem: page corners of different lengths, some still pale
    (y, xl, xr, cx, t) = rows[-1]
    for x in range(xl, xr + 1):
        k = (x - xl) // 3
        n = HEM[k % len(HEM)] + (1 if (k + flut) % 4 == 0 else 0)
        pale = (k % 9) in PALE
        for j in range(1, n + 1):
            if pale:
                buf.px(x, y + j, LINEN, 3 if (x - xl) % 3 else 4)
            else:
                buf.px(x, y + j, TOP, 2 if x >= xr - 3 else 3)
        if pale and n >= 2:
            buf.px(xl + k * 3 + 1, y + 1, LINEN, 1)
    # the front edge
    for (y, xl, xr, cx, t) in rows:
        x = int(round(cx)) + 3
        if opened <= 0:
            if t > 0.1:
                buf.px(x, y, TOP, 1)
                if (y - y0) % 9 == 4:
                    buf.px(x - 1, y, BONE, 3)             # a bone toggle
        else:
            # thrown open: the dark inside, and what lives in it
            if t < 0.1:
                continue
            w = 1.0 + opened * 2.2 * math.sin(min(1.0, t * 1.2) * math.pi * 0.5)
            for xx in range(int(round(x - w)), int(round(x + w)) + 1):
                if xl + 1 < xx < xr - 1:
                    buf.px(xx, y, INK, 0 if abs(xx - x) < w - 1 else 1)
    if opened >= 2:
        n = len(rows)
        for (ty, dx) in ((0.36, -2), (0.36, 0), (0.56, 2), (0.56, 4), (0.76, -3), (0.76, -1)):
            (y, xl, xr, cx, t) = rows[int(ty * (n - 1))]
            buf.px(int(round(cx)) + 3 + dx, y, EMBER, 4)   # eyes in the dark
    # collar: two pale sheets folded back
    x = sh[0]
    buf.rect(x - 5, y0, x - 1, y0 + 2, LINEN, 3)
    buf.hline(x - 5, x - 2, y0, LINEN, 4)
    buf.px(x - 1, y0 + 3, LINEN, 2)
    buf.px(x - 2, y0 + 3, LINEN, 3)
    buf.rect(x + 3, y0, x + 7, y0 + 2, LINEN, 3)
    buf.px(x + 3, y0 + 3, LINEN, 2)
    buf.hline(x + 4, x + 7, y0 + 2, LINEN, 2)
    return rows


SKULL = ["45.",
         "k43",
         ".2."]
SK = {'5': (BONE, 5), '4': (BONE, 4), '3': (BONE, 3), '2': (BONE, 2), 'k': (INK, 0)}


def abacus(buf, rows, beads):
    """Two sagging strings of crow skulls across the chest."""
    for r, (dy, n) in enumerate(((8, 3), (15, 4))):
        if dy >= len(rows) - 2:
            continue
        (y, xl, xr, cx, t) = rows[dy]
        w = xr - xl

        def sag(x):
            return int(round(math.sin((x - xl) / max(1, w) * math.pi) * 2.2))
        for x in range(xl + 1, xr):
            buf.px(x, y + sag(x), INK, 1)
        step = (w - 4) / n
        for k in range(n):
            x = int(round(xl + 2 + k * step + step * 0.25)) + (beads[r] if k >= n - 2 else 0)
            buf.stamp(x, y + sag(x + 1) - 1, SKULL, SK)


SACK = ["....3444443....",
        "..344444444333.",
        ".34444444433332",
        ".34444443333332",
        "344444433333322",
        "344443333333322",
        "344433333333322",
        "344333333333222",
        "343333333332222",
        ".33333333322222",
        ".3333333322222.",
        "..33333322222..",
        "...333rrrrr2...",
        "....3s3.s2s...."]
SL = {'2': (BURLAP, 2), '3': (BURLAP, 3), '4': (BURLAP, 4), 'r': (STRAW, 2), 's': (STRAW, 4)}
HEAD_W = 15


def head(buf, hx, hy, eye, hang=0):
    """The sack. Returns where the eye is."""
    buf.stamp(hx, hy, SACK, SL)
    for (dx, dy) in ((2, 5), (3, 9), (4, 11), (1, 7), (6, 12)):          # the weave
        g = buf.get(hx + dx, hy + dy)
        if g and g[0] == BURLAP:
            buf.px(hx + dx, hy + dy, BURLAP, max(1, g[1] - 1))
    fy = hy + 6 + hang
    ex, ey = hx + 7, fy
    # the far eye was never cut: a cross of thread
    for (dx, dy) in ((12, -1), (13, 0), (12, 1), (14, -1), (14, 1)):
        buf.px(hx + dx, fy + dy, INK, 1)
    # the near eye: a hole burnt through the sack
    buf.rect(ex - 1, ey - 1, ex + 2, ey + 2, INK, 0)
    buf.px(ex - 1, ey - 1, BURLAP, 2)
    buf.px(ex + 2, ey + 2, BURLAP, 2)
    buf.px(ex - 2, ey, BURLAP, 2)
    buf.px(ex, ey + 3, BURLAP, 2)
    if eye in ('lit', 'flare'):
        buf.rect(ex, ey, ex + 1, ey + 1, EMBER, 5)
        buf.px(ex + 1, ey + 1, EMBER, 3)
        if eye == 'flare':
            buf.rect(ex - 1, ey, ex + 2, ey + 1, EMBER, 4)
            buf.rect(ex, ey - 1, ex + 1, ey + 2, EMBER, 4)
            buf.rect(ex, ey, ex + 1, ey + 1, LINEN, 5)
    elif eye == 'dim':
        buf.px(ex, ey + 1, EMBER, 2)
        buf.px(ex + 1, ey + 1, EMBER, 1)
    # the mouth: a slit sewn shut, not quite
    my = fy + 5
    buf.hline(hx + 6, hx + 13, my, INK, 0)
    for dx in (7, 9, 11):
        buf.px(hx + dx, my - 1, INK, 2)
        buf.px(hx + dx, my + 1, INK, 2)
    buf.px(hx + 13, my - 1, PORTAL, 4)                    # one thread the Rootbed put in
    buf.px(hx + 13, my + 1, PORTAL, 3)
    return ex, ey


def hat(buf, cx, by, tilt=0.0):
    """Wide and flat. cx, by: the middle of the brim."""
    def sl(x):
        return int(round((x - cx) * tilt))
    for x in range(cx - 18, cx + 19):
        d = abs(x - cx)
        y = by + sl(x)
        if d <= 15:
            buf.px(x, y - 1, DARK, 4 if x < cx - 2 else 3)
        buf.px(x, y, DARK, 3 if x < cx - 6 else 2)
        if d <= 17:
            buf.px(x, y + 1, DARK, 1)
    for x in range(cx - 7, cx + 8):                        # the crown
        y = by + sl(x)
        for j in range(2, 11):
            s = 3
            if x <= cx - 6:
                s = 4
            if x >= cx + 4:
                s = 2
            if j == 10:
                s = 4 if x < cx + 3 else 3
            if j == 10 and abs(x - cx) == 7:
                continue
            buf.px(x, y - j, DARK, s)
        buf.px(x, y - 2, RUST, 2)                          # the band
        buf.px(x, y - 3, RUST, 3 if x < cx + 3 else 2)
    for x in (cx - 4, cx - 2, cx, cx + 2):                 # the count, scratched into it
        buf.px(x, by + sl(x) - 3, BONE, 4)
    buf.px(cx - 3, by + sl(cx - 3) - 2, BONE, 3)
    fx = cx - 8                                            # a crow feather in the band
    fy = by + sl(fx) - 3
    for k in range(6):
        buf.px(fx - k // 2, fy - k, STEEL, 2 if k < 4 else 3)
    buf.px(fx - 2, fy - 3, STEEL, 1)
    buf.px(fx - 3, fy - 5, STEEL, 1)


CROWSKULL = [".4554...",
             "45k4433.",
             "44443322",
             ".433...."]
CS = {'5': (BONE, 5), '4': (BONE, 4), '3': (BONE, 3), '2': (BONE, 2), 'k': (INK, 0)}


def pole(buf, a, b, skull=True):
    """The counting pole from the butt `a` (a crow skull, feathers) to the iron tip `b`."""
    L = math.hypot(b[0] - a[0], b[1] - a[1])
    if L < 1:
        return
    dx, dy = (b[0] - a[0]) / L, (b[1] - a[1]) / L
    steep = abs(dy) >= abs(dx)
    n = int(L)
    for i in range(n + 1):
        xi, yi = int(round(a[0] + dx * i)), int(round(a[1] + dy * i))
        tip = n - i
        if tip <= 5:
            r, s0, s1 = STEEL, 4, 2
            if tip <= 1:
                s0 = s1 = 5
        else:
            r, s0, s1 = WOOD, 4, 2
            if i % 7 == 5:
                s0, s1 = 2, 1            # the notches of the count
        buf.px(xi, yi, r, s0)
        if tip > 1:
            if steep:
                buf.px(xi + 1, yi, r, s1)
            else:
                buf.px(xi, yi + 1, r, s1)
    if skull:
        sx, sy = int(round(a[0])), int(round(a[1]))
        buf.stamp(sx - 3, sy - 3, CROWSKULL, CS, flip=dx < -0.3 and not steep)
        for k, off in enumerate((-2, 2)):                  # feathers tied under it
            fx = sx + off - (1 if steep else 0)
            for j in range(3 + k):
                buf.px(fx, sy + 2 + j, STEEL, 1 if j % 2 else 2)
        buf.px(sx, sy + 1, RUST, 3)


def far_arm(buf, shoulder, hand, f=0, bend=0, dark=0):
    """A sleeve on a stick, straw at the cuff, twigs for fingers."""
    mid = ((shoulder[0] + hand[0]) / 2, (shoulder[1] + hand[1]) / 2 + bend)
    limb(buf, [shoulder, mid, hand], 4, TOP, dark=dark)
    L = math.hypot(hand[0] - shoulder[0], hand[1] - shoulder[1])
    ux, uy = (hand[0] - shoulder[0]) / max(1, L), (hand[1] - shoulder[1]) / max(1, L)
    if abs(ux) > 0.6:                                      # the sleeve hangs in tatters under the arm
        for k in range(2, int(L) - 1, 3):
            x = shoulder[0] + ux * k
            y = shoulder[1] + uy * k + bend * math.sin(k / max(1, L) * math.pi)
            for j in range(1 + (k * 5 + f) % 3):
                buf.px(x, y + 2 + j, TOP, 2)
    hx, hy = int(round(hand[0])), int(round(hand[1]))
    px, py = -uy, ux
    for k in (-2, -1, 0, 1, 2):                            # straw cuff
        buf.px(hx + ux + px * k, hy + uy + py * k, STRAW, 4 if k < 0 else 3 if k < 2 else 2)
    for (along, side, s) in ((2, 0, 3), (3, 0, 3), (4, 0, 3), (5, 0, 4), (3, -1, 4), (4, -2, 4), (5, -3, 4),
                             (3, 1, 2), (4, 2, 2), (5, 3, 2)):       # twig fingers
        buf.px(hx + ux * along + px * side, hy + uy * along + py * side, WOOD, max(1, s - dark))


PAGE = [["444.", "313.", "333.", ".22."],
        [".44.", "4113", "3333", "...."],
        ["..4.", ".43.", "413.", "33.."],
        ["....", "4443", "3112", "...."]]
PG = {'4': (LINEN, 4), '3': (LINEN, 3), '2': (LINEN, 2), '1': (LINEN, 1)}


# ------------------------------------------------------------------ the figure

def figure(p, decoy=False, key=None):
    b = Buf(FW, FH)
    hip = (OX + p['sway'], G - 37 + p['drop'])
    sh = (hip[0] + p['lean'], hip[1] - 30)
    hem_y = hip[1] + 5
    if p['coat_len'] < 1.0:
        hem_y = int(sh[1] + (hem_y - sh[1]) * p['coat_len'])
    eye = p['eye']
    if decoy and eye in ('lit', 'flare', 'dim'):
        eye = 'dark'
    f = p['flut']

    hand = (sh[0] + p['hand'][0], sh[1] + p['hand'][1])
    a = math.radians(p['ang'])
    d = (math.cos(a), math.sin(a))
    tip = (hand[0] + d[0] * POLE_F, hand[1] + d[1] * POLE_F)
    butt = (hand[0] - d[0] * POLE_B, hand[1] - d[1] * POLE_B)
    has_pole = not p['poleless']

    # the pole on its own: still standing where he planted it
    if p['free_pole'] is not None:
        fp = Buf(FW, FH)
        a2 = math.radians(p['free_pole'])
        t2 = (OX + 22, G)
        pole(fp, (t2[0] - math.cos(a2) * (POLE_F + POLE_B), t2[1] - math.sin(a2) * (POLE_F + POLE_B)), t2)
        fp.outline()
        b.blit(fp)
    # far stilt
    far = Buf(FW, FH)
    stilt(far, (hip[0] - 4, hip[1]), (OX + p['footL'][0], G - p['footL'][1]), dark=1)
    far.outline()
    b.blit(far)
    # the pole, where it passes behind him
    if has_pole and p['layer'] in ('split', 'behind'):
        pb = Buf(FW, FH)
        pole(pb, butt, tip)
        pb.outline()
        b.blit(pb)
    # the twig arm: held out on the crossbar, the way a scarecrow's is
    if not p['far_front']:
        fa = Buf(FW, FH)
        far_arm(fa, (sh[0] - 6, sh[1] + 2), (sh[0] + p['far'][0], sh[1] + p['far'][1]), f=f)
        fa.outline()
        b.blit(fa)
    # sheets lifting off the back of the coat
    if p['coat_len'] >= 0.7:
        tr = Buf(FW, FH)
        for k, (ty, ln) in enumerate(((0.5, 4), (0.82, 5))):
            y = int(sh[1] + (hem_y - sh[1]) * ty)
            x = int(hip[0] - 7 - 5 * ty - p['spread'] * ty * ty)
            lift = (0, 1, 2, 1)[(f + k * 2) % 4]
            for j in range(ln):
                yy = y - (j * lift) // 2
                tr.px(x - j, yy, LINEN, 4)
                tr.px(x - j, yy + 1, LINEN, 1 if j in (1, 2) else 3)
                tr.px(x - j, yy + 2, LINEN, 3 if j < ln - 1 else 2)
        tr.outline()
        b.blit(tr)
    # near stilt
    nr = Buf(FW, FH)
    stilt(nr, (hip[0] + 4, hip[1]), (OX + p['footR'][0], G - p['footR'][1]))
    nr.outline()
    b.blit(nr)
    # the coat
    ct = Buf(FW, FH)
    rows = coat(ct, sh, hip, hem_y, p['spread'], f, p['opened'])
    if p['opened'] < 2:
        abacus(ct, rows, p['beads'])
    for dx in (-2, 0, 1, 3):                               # straw at the neck
        ct.px(sh[0] + dx, sh[1] - 1, STRAW, 3 if dx % 2 else 4)
    ct.outline()
    b.blit(ct)
    # the head and the hat
    hx = sh[0] - 6 + p['head'][0]
    hy = sh[1] - 15 + p['head'][1]
    if not p['headless']:
        hd = Buf(FW, FH)
        ex, ey = head(hd, hx, hy, eye, p['hang'])
        hd.outline()
        b.blit(hd)
        if key is not None:
            EYES[key] = (ex + 1 - OX, ey + 1 - G)
    if not p['hatless'] and not p['headless']:
        ht = Buf(FW, FH)
        hat(ht, hx + 8 + p['hat'][0], hy + 1 + p['hat'][1], p['tilt'])
        ht.outline()
        b.blit(ht)
        yy = hy + 3 + p['hat'][1]                          # the brim keeps the brow in shadow
        for x in range(hx, hx + HEAD_W):
            g = b.get(x, yy)
            if g and g[0] == BURLAP:
                b.px(x, yy, BURLAP, max(1, g[1] - 1))
    if p['free_hat'] is not None:
        ht = Buf(FW, FH)
        hat(ht, OX + p['free_hat'][0], G + p['free_hat'][1], p['free_hat'][2])
        ht.outline()
        b.blit(ht)
    # the twig arm in front (flicking beads, clutching the coat shut)
    if p['far_front']:
        fa = Buf(FW, FH)
        far_arm(fa, (sh[0] - 6, sh[1] + 2), (sh[0] + p['far'][0], sh[1] + p['far'][1]), f=f, bend=3)
        fa.outline()
        b.blit(fa)
    # the pole arm: a sleeve that ends in the pole itself
    if has_pole:
        ar = Buf(FW, FH)
        if p['layer'] == 'front':
            pole(ar, butt, tip)
        elif p['layer'] == 'split':
            pole(ar, hand, tip, skull=False)
        if p['smear']:
            a0, a1 = p['smear']
            n = int(abs(a1 - a0) / 3) + 2
            for k in range(n + 1):
                aa = math.radians(a0 + (a1 - a0) * k / n)
                u = k / n
                if u > 0.25:
                    ar.px(hand[0] + math.cos(aa) * POLE_F, hand[1] + math.sin(aa) * POLE_F, LINEN, 5)
                if u > 0.5:
                    ar.px(hand[0] + math.cos(aa) * (POLE_F - 1), hand[1] + math.sin(aa) * (POLE_F - 1), LINEN, 4)
                if u > 0.6 and k % 2 == 0:
                    ar.px(hand[0] + math.cos(aa) * (POLE_F - 8), hand[1] + math.sin(aa) * (POLE_F - 8), LINEN, 3)
        elbow = ((sh[0] + 7 + hand[0]) / 2 + 1, (sh[1] + 2 + hand[1]) / 2 + 2)
        limb(ar, [(sh[0] + 6, sh[1] + 2), elbow, hand], 3, TOP)
        hx2, hy2 = int(round(hand[0])), int(round(hand[1]))
        ar.rect(hx2 - 1, hy2 - 2, hx2 + 2, hy2 + 1, STRAW, 3)       # the lashing
        ar.hline(hx2 - 1, hx2 + 2, hy2 - 2, STRAW, 4)
        ar.hline(hx2 - 1, hx2 + 2, hy2, STRAW, 2)
        ar.px(hx2 + 2, hy2 - 1, PORTAL, 5)                          # where wood was grown into arm
        ar.px(hx2 + 1, hy2 + 1, PORTAL, 3)
        ar.outline()
        b.blit(ar)
        if p['dust']:
            tx, ty = int(round(tip[0])), int(round(tip[1]))
            for k in range(p['dust'] * 4):
                aa = math.pi + k * 0.9
                rr = 3 + (k * 5) % (4 + p['dust'] * 3)
                b.px(tx + math.cos(aa) * rr * 1.4, ty - 1 - abs(math.sin(aa)) * rr, DIRT, 5 if k % 2 else 3)
    for (x, y, fr) in p['loose']:                          # pages in the air
        pg = Buf(FW, FH)
        pg.stamp(OX + int(x), G + int(y), PAGE[fr % 4], PG)
        pg.outline()
        b.blit(pg)
    return b


def heap(stage=2, eye_dark=True):
    """What is left: the coat in a drift of pages, the hat on top, the
    stilts fallen across each other, the pole still standing where he
    planted it. stage 0 is the moment it lands, 2 is settled."""
    b = Buf(FW, FH)
    fp = Buf(FW, FH)
    a2 = math.radians(83)
    t2 = (OX + 22, G)
    pole(fp, (t2[0] - math.cos(a2) * (POLE_F + POLE_B), t2[1] - math.sin(a2) * (POLE_F + POLE_B)), t2)
    fp.outline()
    b.blit(fp)
    st = Buf(FW, FH)                                       # the stilts
    stilt(st, (OX + 4, G - 5), (OX - 30, G - 1), dark=1)
    st.outline()
    b.blit(st)
    st = Buf(FW, FH)
    stilt(st, (OX - 6, G - 3), (OX + 16, G - 26 - (2 - stage) * 2))
    st.outline()
    b.blit(st)
    up = (2 - stage) * 3
    md = Buf(FW, FH)                                       # the coat, emptied
    cx, cy, rx, ry = OX - 1, G - 6 - up // 2, 18.0, 7.0 + up
    for y in range(int(cy - ry) - 1, G + 2):
        for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
            dx, dy = (x - cx) / rx, (y - cy) / ry
            if dx * dx + dy * dy > 1.0 or y > G:
                continue
            s = 3
            if dy < -0.35 and dx < 0.3:
                s = 4
            if dx > 0.5 or dy > 0.5:
                s = 2
            md.px(x, y, TOP, s)
    for k in range(15):                                    # sheets lying every way
        px = int(-15 + _h(k, 2) * 28)
        py = int(-ry + 1 + _h(k, 5) * (ry * 1.7))
        w, hh = 4 + k % 3, 3 + (k // 2) % 2
        pale = k % 4 == 1
        for yy in range(hh):
            for xx in range(w):
                x, y = int(cx + px + xx + (yy if k % 3 == 0 else 0)), int(cy + py + yy)
                g = md.get(x, y)
                if not g:
                    continue
                if pale:
                    md.px(x, y, LINEN, 4 if yy == 0 else 1 if (yy == 2 and 0 < xx < w - 1) else 3)
                else:
                    md.px(x, y, TOP, min(5, g[1] + 1) if yy == 0 else max(1, g[1] - 1) if yy == hh - 1 else g[1])
    md.outline()
    b.blit(md)
    hd = Buf(FW, FH)                                       # the sack, slumped against it
    head(hd, OX - 24, G - 16 - up // 2, 'dark' if eye_dark else 'dim', 1)
    hd.outline()
    b.blit(hd)
    ht = Buf(FW, FH)
    hat(ht, OX + 2, G - 12 - up * 2, 0.14)
    ht.outline()
    b.blit(ht)
    sk = Buf(FW, FH)                                       # skulls off the strings, pages on the ground
    for (x, y) in ((-6, 0), (9, -1), (15, 1), (-13, 2)):
        sk.stamp(OX + x, G + y - 1, SKULL, SK)
    for k, (x, y) in enumerate(((-36, -2), (26, 1), (33, -4), (-20, 2))):
        sk.stamp(OX + x, G + y - 2, PAGE[(k + stage) % 4], PG)
    sk.outline()
    b.blit(sk)
    if stage < 2:
        for k in range(16):                                # dust
            aa = k * 0.7
            rr = 14 + (k * 7) % 12 + (1 - stage) * 4
            b.px(OX + math.cos(aa) * rr * 1.5, G - 2 - abs(math.sin(aa)) * rr * 0.6, DIRT, 5 if k % 2 else 4)
    return b


# ------------------------------------------------------------------ animation

def frame_pose(anim, i):
    if anim == 'sleep':
        return pose(lean=1, head=(1, 3), hang=2, hat=(1, 2), tilt=0.12, eye='dark', far=(-21, 8), hand=(17, 9), ang=85)
    if anim == 'wake':
        return pose(lean=(1, 1, 0, 0)[i], head=((1, 3), (1, 2), (0, 0), (0, -1))[i], hang=(2, 1, 0, 0)[i],
                    hat=((1, 2), (1, 1), (0, 0), (0, -1))[i], tilt=(0.12, 0.06, 0, 0)[i],
                    eye=('dark', 'dim', 'lit', 'flare')[i], far=((-21, 8), (-22, 6), (-22, 4), (-22, 2))[i],
                    hand=(17, (9, 9, 8, 7)[i]), ang=(85, 86, 87, 87)[i], flut=i)
    if anim == 'idle':
        return pose(flut=i, head=(0, (0, 0, 1, 1)[i]), lean=(0, 0, 1, 0)[i],
                    hand=(17, (8, 8, 9, 9)[i]), far=(-22, (4, 4, 5, 5)[i]),
                    loose=((-34 - i * 4, -62 - i * 3 + (i % 2), i),) if i else ())
    if anim == 'walk':
        th = math.tau * i / 8.0
        return pose(footR=(5 + round(9 * math.cos(th)), round(max(0.0, -math.sin(th)) * 12)),
                    footL=(-5 + round(9 * math.cos(th + math.pi)), round(max(0.0, math.sin(th)) * 12)),
                    drop=(1, 0, -1, 0, 1, 0, -1, 0)[i], lean=3, sway=(0, 1, 1, 0, 0, -1, -1, 0)[i], flut=i % 4, spread=1,
                    hand=(17, 8 + (0, -1, -3, -1, 0, -1, -3, -1)[i]), ang=87 + (-5, -3, 0, 3, 5, 3, 0, -3)[i],
                    far=(-21, 4 + (2, 1, 0, -1, -2, -1, 0, 1)[i]), head=(1, (1, 0, 0, 0, 1, 0, 0, 0)[i]),
                    dust=1 if i in (0, 4) else 0)
    if anim == 'point':
        return pose(layer='split', lean=(-1, 1, 3)[i], hand=((15, 5), (13, 3), (12, 4))[i], ang=(62, 44, 34)[i],
                    far=((-21, -2), (-20, -6), (-19, -9))[i], eye=('flare', 'flare', 'lit')[i],
                    head=((0, -1), (0, 0), (1, 0))[i], flut=i)
    if anim == 'count':
        if i == 0:
            return pose(layer='split', lean=3, hand=(12, 4), ang=34, far=(-19, -9), head=(1, 0), flut=0)
        return pose(layer='split', lean=4, hand=(12, 6), ang=38, far_front=True, far=(-3, 10), beads=(1, 0),
                    eye='flare', head=(1, 1), hang=1, flut=2)
    if anim == 'tally':
        return pose(far_front=True, far=((-2, 9), (0, 9), (-2, 15), (0, 15))[i], beads=((0, 0), (1, 0), (1, 0), (1, 1))[i],
                    head=(0, 1), hang=1, flut=i, eye=('lit', 'flare', 'lit', 'flare')[i])
    if anim == 'caw':
        if i == 0:
            return pose(drop=2, lean=-1, far_front=True, far=(1, 11), head=(0, 1), hang=1, tilt=0.08, spread=-1,
                        eye='flare', hand=(16, 7), ang=88)
        if i == 1:
            return pose(drop=3, lean=-2, far_front=True, far=(2, 10), head=(0, 1), hang=1, opened=1, spread=-1,
                        eye='flare', hand=(16, 6), ang=89, flut=1)
        if i == 2:
            return pose(drop=-1, lean=-3, far=(-21, -9), opened=3, spread=3, head=(-1, -2), hat=(-1, -2), tilt=-0.08,
                        eye='flare', hand=(19, 8), ang=92, flut=2, loose=((16, -52, 1), (-30, -50, 2)))
        return pose(lean=-2, far=(-22, -6), opened=3, spread=4, head=(-1, -1), hat=(-1, -1), tilt=-0.05,
                    hand=(19, 8), ang=92, flut=3, loose=((22, -58, 2), (-36, -57, 3), (10, -30, 0)))
    if anim in ('burst', 'appear'):
        k = i if anim == 'burst' else 2 - i
        dark = anim == 'appear' and i == 0
        if k == 0:
            return pose(drop=3, far_front=True, far=(3, 9), spread=-1 if anim == 'burst' else 3, hang=1, head=(0, 1), hat=(0, 1),
                        eye='flare', hand=(17, 5), flut=1,
                        loose=((-30, -50, 1), (20, -64, 2)) if anim == 'appear' else ())
        if k == 1:
            return pose(drop=8, far_front=True, far=(4, 8), spread=-2, hang=2, head=(1, 3), hat=(1, 3), tilt=0.1,
                        ang=85, hand=(17, 0), eye='flare' if anim == 'burst' else 'lit', flut=2)
        return pose(drop=13, lean=1, far_front=True, far=(4, 7), spread=-3, hang=2, head=(1, 4), hat=(1, 4), tilt=0.15,
                    ang=84, hand=(16, -5), eye='dark' if dark else 'flare', flut=3)
    if anim == 'sweep_wind':
        if i == 0:
            return pose(lean=-1, hand=(8, 8), ang=125, far=(-20, 0), eye='flare')
        return pose(lean=-3, sway=-1, hand=(14, 4), ang=196, layer='behind', far=(-16, -6), head=(-1, 0), eye='flare', flut=1)
    if anim == 'sweep':
        if i == 0:
            return pose(lean=0, hand=(9, 10), ang=140, smear=(196, 140), far=(-18, -4), eye='flare', spread=2, flut=1)
        if i == 1:
            return pose(lean=3, hand=(8, 12), ang=18, smear=(140, 18), far=(-22, 0), eye='flare', spread=3, flut=2)
        return pose(lean=2, hand=(11, 8), ang=-25, smear=(18, -25), far=(-22, 2), spread=2, flut=3)
    if anim == 'slam_wind':
        if i == 0:
            return pose(lean=-2, hand=(15, 0), ang=-60, far=(-20, -6), eye='flare', flut=1)
        return pose(lean=-4, hand=(13, -6), ang=-95, far=(-18, -12), head=(-1, -2), hat=(-1, -2), tilt=-0.1, eye='flare', flut=2)
    if anim == 'slam':
        if i == 0:
            return pose(lean=1, hand=(14, 6), ang=-30, smear=(-95, -30), far=(-20, -4), eye='flare', flut=3)
        return pose(layer='split', lean=3, drop=4 - (i - 1), hand=(14, 14), ang=56, smear=(-30, 56) if i == 1 else None, far=(-21, 6),
                    eye='flare' if i == 1 else 'lit', hang=1, head=(2, 2), hat=(2, 2), tilt=0.12, dust=i, flut=i)
    if anim == 'plant':
        return pose(hand=(17, (3, 9, 8)[i]), drop=(0, 1, 0)[i], far=((-18, -12), (-19, -13), (-22, -3))[i],
                    head=(0, (-1, 0, 0)[i]), eye=('flare', 'flare', 'lit')[i], dust=(0, 2, 1)[i], flut=i)
    if anim == 'hit':
        return pose(lean=-3, head=(-2, -1), hat=(-2, -2), tilt=-0.1, far=(-21, 0), hand=(18, 7), ang=90,
                    loose=((-34, -70, 1),), flut=2)
    if anim == 'stunned':
        return pose(drop=3, lean=4, head=(2, 4), hang=2, hat=(3, 3), tilt=0.2, eye=('dim', 'dark')[i], hand=(13, 5), ang=80,
                    far=(-8, 20), flut=i * 2, beads=(-1, 1))
    if anim in ('death', 'fall'):
        k = i if anim == 'death' else (1, 2, 3, 5)[i]
        if k == 0:
            return pose(lean=-3, head=(-2, -2), hat=(-3, -4), tilt=-0.15, eye='flare', far=(-20, -8), hand=(18, 6), ang=92,
                        spread=2, loose=((-34, -70, 1), (24, -66, 2), (-8, -98, 3)), flut=1)
        if k == 1:
            return pose(lean=-1, drop=3, head=(0, 2), hang=1, hatless=True, free_hat=(-6, -100, -0.3), eye='lit', far=(-16, 12),
                        poleless=True, free_pole=86, coat_len=0.9, spread=1, footL=(-7, 0), footR=(8, 0),
                        loose=((-40, -60, 2), (30, -74, 3), (-14, -108, 0), (14, -40, 1)), flut=2)
        if k == 2:
            return pose(drop=11, lean=2, head=(2, 6), hang=2, hatless=True, free_hat=(-16, -74, -0.5), eye='dim', far=(-9, 18),
                        poleless=True, free_pole=85, coat_len=0.75, footL=(-11, 0), footR=(12, 0),
                        loose=((-44, -44, 3), (34, -60, 0), (-22, -100, 1), (20, -24, 2)), flut=3)
        if k == 3:
            return pose(drop=24, lean=3, head=(3, 9), hang=2, hatless=True, free_hat=(-20, -30, -0.3), eye='dark', far=(-9, 12),
                        poleless=True, free_pole=84, coat_len=0.8, spread=3, footL=(-20, 0), footR=(21, 0),
                        loose=((-46, -24, 0), (36, -40, 1), (-26, -80, 2)), flut=0)
        return None                                        # the heap
    return pose()


ANIMS = [('sleep', 1, 1, True), ('wake', 4, 6, False), ('idle', 4, 4, True), ('walk', 8, 7, True),
         ('point', 3, 9, False), ('count', 2, 5, True), ('tally', 4, 6, True),
         ('caw', 4, 8, False), ('burst', 3, 10, False), ('appear', 3, 10, False),
         ('sweep_wind', 2, 6, False), ('sweep', 3, 12, False), ('slam_wind', 2, 6, False), ('slam', 3, 12, False),
         ('plant', 3, 6, False), ('hit', 1, 6, False), ('stunned', 2, 3, True), ('death', 6, 4, False),
         ('fall', 4, 9, False)]


def make_frame(decoy):
    def fn(anim, i):
        p = frame_pose(anim, i)
        if p is None:
            b = heap(0 if (anim == 'death' and i == 4) else 2)
        else:
            b = figure(p, decoy, None if decoy else (anim, i))
        return ghost(b.image(PAL), -2, -1, 0.26)
    return fn


# ------------------------------------------------------------------ crows

def crow(buf, cx, cy, wing, flip=False, dark=0):
    """A crow in flight, facing right. wing: 0 up, 1 level, 2 down."""
    s = -1 if flip else 1
    for dx in range(-4, 4):                                # body
        buf.px(cx + s * dx, cy, DARK, 3 - dark)
        if -3 <= dx <= 2:
            buf.px(cx + s * dx, cy + 1, DARK, 2 - dark if dark < 2 else 1)
    buf.px(cx - s * 5, cy, DARK, 2)                        # tail
    buf.px(cx - s * 6, cy, DARK, 2)
    buf.px(cx - s * 6, cy + 1, DARK, 1)
    buf.rect(min(cx + s * 3, cx + s * 5), cy - 2, max(cx + s * 3, cx + s * 5), cy - 1, DARK, 3 - dark)   # head
    buf.px(cx + s * 5, cy, DARK, 2)
    buf.px(cx + s * 4, cy - 2, EMBER, 5)                   # the eye
    buf.px(cx + s * 6, cy - 1, BONE, 4)                    # the beak
    buf.px(cx + s * 7, cy - 1, BONE, 2)
    if wing == 0:
        pts = ((-1, -1, 5), (-1, -2, 5), (-2, -3, 4), (-2, -4, 4), (-3, -5, 3), (-3, -6, 2), (-4, -7, 1))
    elif wing == 1:
        pts = ((-1, -1, 6), (-2, -2, 5), (-4, -3, 4))
    else:
        pts = ((-1, 1, 5), (-1, 2, 5), (-2, 3, 4), (-2, 4, 3), (-3, 5, 2), (-3, 6, 1))
    for (dx, dy, w) in pts:
        for k in range(w):
            sd = 4 if (k == w - 1 and wing != 2) else 3
            if wing == 2:
                sd = 2 if k < w - 1 else 3
            buf.px(cx + s * (dx + k), cy + dy, DARK, max(1, sd - dark))


def crow_frames():
    out = []
    for wing in (0, 1, 2, 1):
        b = Buf(18, 18)
        crow(b, 8, 9, wing)
        b.outline(ramp_override=INK)
        out.append(b)
    return out


def perch_frames():
    out = []
    for k in range(3):
        b = Buf(14, 14)
        b.ellipse(6, 8, 3.5, 3, DARK, 3)                   # body
        b.px(4, 6, DARK, 4)
        b.px(5, 6, DARK, 4)
        b.rect(2, 9, 3, 11, DARK, 2)                       # tail
        b.px(2, 12, DARK, 1)
        b.rect(7, 10, 8, 10, DARK, 1)
        if k == 0:                                         # looking right
            b.rect(7, 3, 9, 5, DARK, 3)
            b.px(8, 4, EMBER, 5)
            b.px(10, 4, BONE, 4)
            b.px(11, 5, BONE, 2)
        elif k == 1:                                       # looking left
            b.rect(5, 3, 7, 5, DARK, 3)
            b.px(6, 4, EMBER, 5)
            b.px(4, 4, BONE, 4)
            b.px(3, 5, BONE, 2)
        else:                                              # head down, at something in the straw
            b.rect(9, 7, 11, 9, DARK, 3)
            b.px(10, 8, EMBER, 5)
            b.px(12, 10, BONE, 4)
            b.px(12, 11, BONE, 2)
        b.px(6, 12, BONE, 2)                               # feet
        b.px(8, 12, BONE, 2)
        b.outline(ramp_override=INK)
        out.append(b)
    return out


def burst_frames():
    """He comes apart into crows: a column of wings that scatters."""
    W, H, cx, gy = 84, 116, 42, 108
    out = []
    for k in range(6):
        b = Buf(W, H)
        n = (20, 18, 15, 12, 7, 0)[k]
        spread = (0, 9, 20, 30, 38, 0)[k]
        for j in range(n):
            a = j * 2.399 + 0.6
            rr = spread * math.sqrt((j + 0.5) / n) * (0.8 + 0.4 * _h(j, 3))
            # they start as a column the height of a man and fly outward from where they were
            col_x = cx + (-7, 6, -2, 8, -6, 2, 0, -9, 9, 3)[j % 10] * (1.0 if k < 2 else 0.4)
            col_y = gy - 8 - (j * 37 % 80)
            x = col_x + math.cos(a) * rr * 1.05
            y = col_y * (1.0 if k == 0 else 0.75 if k == 1 else 0.5) + (gy - 46) * (0.0 if k == 0 else 0.25 if k == 1 else 0.5) + math.sin(a) * rr * 1.15 - k * 3
            if not (9 < x < W - 9 and 9 < y < H - 9):
                continue
            c = Buf(W, H)
            crow(c, int(x), int(y), (j + k) % 3, flip=math.cos(a) < 0, dark=0 if j % 3 else 1)
            c.outline(ramp_override=INK)
            b.blit(c)
        for j in range((0, 6, 10, 12, 12, 8)[k]):          # feathers and a page or two
            a = j * 1.7 + k * 0.4
            rr = (4, 12, 20, 28, 36, 42)[k] * (0.4 + 0.6 * _h(j, 9))
            x = cx + math.cos(a) * rr
            y = gy - 44 + math.sin(a) * rr * 1.2 + (k * k) * 0.6
            if j % 5 == 4:
                b.stamp(int(x), int(y), PAGE[(j + k) % 4], PG)
            else:
                b.px(x, y, DARK, 3)
                b.px(x + 1, y + 1, DARK, 2)
                b.px(x + 1, y + 2, STEEL, 2)
        out.append(b)
    return out, (cx, gy)


def feather_frames():
    out = []
    for rows in (["..4.", ".43.", "32..", "2..."], [".4..", ".33.", "..32", "...2"], ["....", "4332", ".22.", "...."]):
        b = Buf(6, 6)
        b.stamp(1, 1, rows, {'4': (STEEL, 3), '3': (DARK, 3), '2': (DARK, 2)})
        b.outline(ramp_override=INK)
        out.append(b)
    return out


def page_frames():
    out = []
    for k in range(4):
        b = Buf(6, 6)
        b.stamp(1, 1, PAGE[k], PG)
        b.outline()
        out.append(b)
    return out


# ------------------------------------------------------------------ the field

def post_frames():
    """A bare scarecrow post, and the same spot with somebody standing on it."""
    out = []
    for k in range(2):
        b = Buf(40, 70)
        cx, gy = 20, 64
        m = Buf(40, 70)                                    # the heaped earth it is set in
        for (dx, w, y) in ((0, 9, 0), (0, 7, -1), (-1, 5, -2), (0, 2, -3)):
            for x in range(cx + dx - w, cx + dx + w + 1):
                m.px(x, gy + y, DIRT, 2 if y == 0 else 3 if x > cx - 2 else 4)
        m.px(cx - 6, gy - 1, STONE, 4)
        m.px(cx + 7, gy, STONE, 3)
        m.outline()
        b.blit(m)
        if k == 0:
            w = Buf(40, 70)
            for y in range(gy - 56, gy - 1):               # the upright
                w.px(cx - 1, y, WOOD, 4)
                w.px(cx, y, WOOD, 3)
                w.px(cx + 1, y, WOOD, 2)
                if y % 9 == 3:
                    w.px(cx, y, WOOD, 1)
            w.px(cx - 1, gy - 57, WOOD, 5)
            w.px(cx, gy - 57, WOOD, 4)
            by = gy - 44                                   # the crossbar, sagging a little
            for x in range(cx - 15, cx + 16):
                yy = by + (1 if abs(x - cx) > 9 else 0)
                w.px(x, yy - 1, WOOD, 4)
                w.px(x, yy, WOOD, 3)
                w.px(x, yy + 1, WOOD, 2)
            w.px(cx - 16, by, WOOD, 5)
            w.px(cx + 16, by + 1, WOOD, 2)
            w.rect(cx - 2, by - 2, cx + 2, by + 2, STRAW, 3)       # twine
            w.hline(cx - 2, cx + 2, by - 2, STRAW, 4)
            w.hline(cx - 2, cx + 2, by + 2, STRAW, 2)
            w.px(cx - 2, by, STRAW, 2)
            w.px(cx + 2, by, STRAW, 2)
            for (x, n) in ((cx - 13, 5), (cx - 12, 7), (cx - 11, 4), (cx + 10, 3), (cx + 11, 6), (cx + 12, 4)):   # what is left of a sleeve
                for j in range(n):
                    w.px(x, by + 2 + j, TOP, 3 if j < n - 1 else 2)
            w.rect(cx + 2, gy - 30, cx + 5, gy - 25, LINEN, 3)     # a page nailed to it
            w.hline(cx + 2, cx + 5, gy - 30, LINEN, 4)
            w.hline(cx + 3, cx + 4, gy - 28, LINEN, 1)
            w.px(cx + 3, gy - 30, STEEL, 2)
            for (dx, dy) in ((-3, -3), (-4, -5), (3, -2), (4, -4), (2, -6)):   # straw at the foot
                w.px(cx + dx, gy + dy, STRAW, 3)
            w.outline()
            b.blit(w)
        else:
            for (dx, dy) in ((-4, -3), (-5, -4), (4, -2), (5, -4), (-1, -4), (2, -3), (-7, -1), (8, -1)):
                b.px(cx + dx, gy + dy, STRAW, 3 if dx % 2 else 4)
        out.append(b)
    return out, (20, 64)


def stalks(seed):
    """Last year's corn, still standing: dry stalks and a few hanging leaves."""
    b = Buf(26, 40)
    gy = 36
    n = 4 + seed % 2
    for k in range(n):
        x = 4 + k * 4 + int(_h(seed, k) * 3)
        hgt = 20 + int(_h(seed, k, 1) * 12)
        ln = 1 if _h(seed, k, 2) < 0.5 else -1
        s = Buf(26, 40)
        for j in range(hgt):
            xx = x + (ln * j) // 11
            s.px(xx, gy - j, KHAKI, 3 if j % 7 else 2)
            if j > 5 and j % 9 == (2 + k * 4) % 9:         # a leaf, folded down
                d = 1 if (j // 9 + k) % 2 else -1
                for t in range(1, 5):
                    s.px(xx + d * t, gy - j + (t * t) // 3, KHAKI, 4 if t < 3 else 2)
        if _h(seed, k, 4) < 0.6:                           # a tassel
            s.px(x + (ln * hgt) // 11, gy - hgt, KHAKI, 5)
            s.px(x + (ln * hgt) // 11 + 1, gy - hgt - 1, KHAKI, 4)
            s.px(x + (ln * hgt) // 11 - 1, gy - hgt - 1, KHAKI, 4)
        s.outline()
        b.blit(s)
    return b


def stook():
    """A sheaf of stalks stood up and tied."""
    b = Buf(30, 38)
    cx, gy = 15, 34
    for y in range(gy - 28, gy + 1):
        t = (y - (gy - 28)) / 28.0
        if t < 0.2:
            hw = 2.0 + (0.2 - t) * 16                      # the heads, splayed above the tie
        else:
            hw = 2.0 + (t - 0.2) * 12.5                    # the butts, spread on the ground
        for x in range(int(round(cx - hw)), int(round(cx + hw)) + 1):
            u = (x - cx) / max(1.0, hw)
            s = 3
            if u < -0.35:
                s = 4
            if u > 0.4:
                s = 2
            col = int(round(u * 5))                        # the stalks run top to bottom
            if col % 2 == 0 and abs(u) < 0.9:
                s = max(1, s - 1)
            if t < 0.2 and (x + y) % 3 == 0:
                s = min(5, s + 1)
            b.px(x, y, KHAKI, s)
    for x in range(cx - 2, cx + 3):                        # the tie
        b.px(x, gy - 23, WOOD, 2)
        b.px(x, gy - 22, WOOD, 3)
    b.outline()
    return b


def stubble(seed):
    """Cut stalks in a row: flat on the ground."""
    b = Buf(20, 10)
    for k in range(5):
        x = 2 + k * 4 + int(_h(seed, k) * 2)
        y = 6 + int(_h(seed, k, 1) * 2) - (k % 2)
        b.px(x, y, KHAKI, 2)
        b.px(x, y - 1, KHAKI, 3)
        if _h(seed, k, 2) < 0.6:
            b.px(x, y - 2, KHAKI, 4)
        if _h(seed, k, 3) < 0.4:
            b.px(x + 1, y, KHAKI, 2)
        b.px(x + 1, y + 1, INK, 2)
    return b


def pages_flat(seed):
    """Ledger pages trodden into the field."""
    b = Buf(22, 12)
    sheets = ((2, 3, 5, 0), (12, 6, 4, 1)) if seed % 2 == 0 else ((4, 5, 5, 1), (13, 2, 4, 0), (16, 8, 3, 0))
    for (x, y, w, slant) in sheets:
        for j in range(3):                                 # seen flat on the ground: wide and short
            xx = x + (j if slant else 0)
            b.hline(xx, xx + w - 1, y + j, LINEN, 3 if j == 0 else 2)
        b.px(x + 1 + slant, y + 1, LINEN, 1)
        b.px(x + 3 + slant, y + 1, LINEN, 1)
        b.px(x + w - 1 + (2 if slant else 0), y + 2, DIRT, 4)          # a corner trodden under
    return b


def cropped(buf_or_img, origin, pad=1):
    """Trim an image to what is drawn. Returns the image and its new origin."""
    img = buf_or_img.image(PAL) if isinstance(buf_or_img, Buf) else buf_or_img
    box = img.getbbox()
    x0, y0, x1, y1 = max(0, box[0] - pad), max(0, box[1] - pad), min(img.width, box[2] + pad), min(img.height, box[3] + pad)
    return img.crop((x0, y0, x1, y1)), (origin[0] - x0, origin[1] - y0)


def build(pack):
    pack.ground = 'arena'
    pack.boss('tallyman', make_frame(False), ANIMS, FW, FH, (OX, G), pal=PAL)
    pack.boss('tallyman_decoy', make_frame(True), ANIMS, FW, FH, (OX, G), pal=PAL)

    frames, o = post_frames()
    pack.prop('tallyman_post', frames, o, pal=PAL)
    img, o = cropped(heap(2), (OX, G))
    pack.prop('tallyman_remains', img, o)
    pack.prop('tallyman_crow', crow_frames(), (8, 9), pal=CROW_PAL)
    pack.prop('tallyman_crow_perch', perch_frames(), (7, 12), pal=CROW_PAL)
    frames, o = burst_frames()
    pack.prop('tallyman_burst', frames, o, pal=CROW_PAL)
    pack.prop('tallyman_feather', feather_frames(), (3, 3), pal=CROW_PAL)
    pack.prop('tallyman_page', page_frames(), (3, 3), pal=PAL)
    pack.prop('tallyman_stalks_a', stalks(1), (13, 36), pal=PAL)
    pack.prop('tallyman_stalks_b', stalks(4), (13, 36), pal=PAL)
    pack.prop('tallyman_stook', stook(), (15, 34), pal=PAL)
    pack.prop('tallyman_stubble_a', stubble(2), (10, 6), pal=PAL)
    pack.prop('tallyman_stubble_b', stubble(7), (10, 6), pal=PAL)
    pack.prop('tallyman_pages_a', pages_flat(0), (11, 6), pal=PAL)
    pack.prop('tallyman_pages_b', pages_flat(1), (11, 6), pal=PAL)


if __name__ == '__main__':
    # the eye table for TallymanBoss.cs
    for (an, n, fps, loop) in ANIMS:
        pts = []
        for i in range(n):
            p = frame_pose(an, i)
            if p is not None:
                figure(p, False, (an, i))
            e = EYES.get((an, i))
            if e:
                pts.append('%d, %d' % e)
        if pts:
            print('{ "%s", new[] { %s } },' % (an, ', '.join(pts)))
