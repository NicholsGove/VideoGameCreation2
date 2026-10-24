"""Captain Sorrel Vane, Last Muster of the Windbreak (floor 10, Vane's Muster).

A person, the player's size, and the first keeper who fights the way the
player does: a long wine-red militia coat, a slouch hat pinned up with a
brass weathervane arrow, a white scarf that trails behind her, a sabre in the
near hand and a heavy revolver in the far one. One eye is rootglass: she came
through the Arch too.

Sheets: `captain` (the boss) and `captain_muster` (the same captain in the
last phase: cracked with rootglass and doubled, like the rank she calls).
Props: the parade ground (sandbags, flagpole and flag, tents, stacked rifles,
cartridge crates, the drum, practice butts, chalk lines), the rank of
riflemen who answer the muster, smoke pots and smoke, and the remains (her
hat and scarf).

    python3 packs/captain.py      prints where the muzzle is in the aiming frames
                                  (the table in CaptainBoss.cs)
"""
import math, os, sys, random
if __name__ == '__main__':
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from core import *
from enemies import limb, limb_px
from props import blob, shadow
from PIL import Image

FW, FH = 80, 64
OX, G = 34, 58             # the ground point: between her boots

PAL = build_palette({
    TOP: '#a23341',        # the coat: militia wine
    RED: '#c8473f',        # the flag, facings
    LINEN: '#efe7d6',      # the scarf
    DARK: '#40363f',       # hat, boots
    PANTS: '#c4b494',      # breeches
    LEATHER: '#7a5236',    # belt, gloves, holster
    BRASS: '#e0b040',
    STEEL: '#aab4c0',
    SKIN: '#d8a47a',
    HAIR: '#a3542c',       # sorrel
    BURLAP: '#b39a6c',     # sandbags
    WOOD: '#8d6840',
    KHAKI: '#a89878',      # canvas
    DIRT: '#8c7a60',
    STONE: '#9a968c',
    OLIVE: '#6f7352',      # the riflemen's greatcoats
})

MUZZLES = {}               # (anim, frame) -> muzzle, from the ground point
TORN = False               # the muster sheet: the Rootbed shows through her


def seams(b, sh, hip, hx0, hy0):
    """Rootglass where the copy did not quite close: a crack down the coat, another across the skirt, a line
    under the eye. Only ever laid over what is already cloth or skin, so it follows every pose."""
    def lay(x, y, s, ramps):
        g = b.get(int(round(x)), int(round(y)))
        if g and g[0] in ramps and g[1] > 0:
            b.px(x, y, PORTAL, s)
    x, y = sh[0] - 2.0, sh[1] + 1.0
    for k in range(9):                                   # shoulder to belt, jagged
        lay(x, y, 5 if k % 3 != 2 else 4, (TOP,))
        x += (0.9, 0.0, 0.7, -0.4, 0.8, 0.2, 0.6, 0.0, 0.5)[k]
        y += 1.0
    x, y = hip[0] - 3.0, hip[1] + 2.0
    for k in range(5):                                   # the back of the skirt
        lay(x, y, 4 if k % 2 else 5, (TOP,))
        x += (-0.6, 0.3, -0.7, 0.0, -0.5)[k]
        y += 1.0
    lay(hip[0] + 1, hip[1] + 3, 5, (TOP,))
    lay(hip[0] + 2, hip[1] + 4, 4, (TOP,))
    lay(hx0 + 8, hy0 + 6, 5, (SKIN,))                    # it runs from the eye
    lay(hx0 + 8, hy0 + 7, 4, (SKIN,))
    lay(hx0 + 7, hy0 + 8, 4, (SKIN,))


def _h(a, b=0, c=0):
    return ((a * 7349 + b * 9151 + c * 3571 + ((a + 3) * (b + 5)) % 97 * 31) % 1000) / 1000.0


def pose(**kw):
    p = dict(
        hx=0, hy=0,             # hips: sideways, and sunk (crouch)
        lean=1,                 # shoulders ahead of the hips
        shy=0,                  # shoulders dropped toward the hips (hunch)
        fN=(3, 0), fF=(-3, 0),  # near and far boot: (x from the ground point, lift)
        head=(0, 0), nod=0,     # head offset; nod: -1 up, 0, 1 down
        hat=(0, 0), tilt=0,     # hat offset; tilt: -1 back, 0, 1 forward
        hatless=False,
        nH=(-3, 8), sab=115.0,  # near hand from the near shoulder; sabre direction in degrees (0 = ahead, 90 = down)
        sabre=True, near_behind=False,
        fH=(5, 6), gun=20.0,    # far hand from the far shoulder; gun direction
        gunshow=True, opened=False,   # the revolver; broken open for loading
        scarf=(-170.0, 0.0, 10),      # scarf tail: direction (degrees), wave phase, length
        skB=0, skF=0,           # coat skirt flared at the back / the front
        flash=0,                # muzzle flash: 0, 1 (big), 2 (fading)
        glint=None,             # a glint on the blade: distance along it
        smear=None,             # the arc the blade just cut: (from deg, to deg, radius)
        shells=(),              # spent cases in the air: (x, y) from the ground point
        pot=None,               # smoke pot in the far hand
        fingers=False,          # far hand at the mouth (whistle)
        stuck=None,             # the sabre standing in the ground on its own: x from the ground point
        shout=False,            # mouth open
        dropped=None,           # the revolver lying on the ground: x from the ground point
        load=False,             # a round between the fingers of the near hand
    )
    p.update(kw)
    return p


# ------------------------------------------------------------------ parts

HEAD = ["...hhhhhh...",
        ".hhHHHHhhh..",
        "hhHHHHHhhhh.",
        "hHHhhhhsssd.",
        "hHhhjsSSSsd.",
        "hhhjsSSkPsss",
        "jhhjsSSSSsSs",
        ".jhjdsSSsss.",
        ".jjjdsssmss.",
        "..jj.dsssd..",
        "..hj..ddd...",
        "..Hh........"]
HD = {'h': (HAIR, 3), 'H': (HAIR, 4), 'j': (HAIR, 2), 's': (SKIN, 3), 'S': (SKIN, 4), 'd': (SKIN, 2),
      'k': (INK, 0), 'P': (PORTAL, 5), 'm': (LIP, 1)}

HAT = ["......dDDDDd.......",
       ".....dDDDDDDd......",
       ".....dDDDDbDd......",
       ".....rbbbbbbb......",
       "D...dDDDDDbDDd.....",
       "dDDDDDDDDDDDDDDDd..",
       ".ddddddddddddddddDd",
       "...kkkkkkkkkkkkkk.."]
HT = {'D': (DARK, 4), 'd': (DARK, 3), 'k': (DARK, 1), 'r': (RED, 2), 'b': (BRASS, 4)}


def head(buf, hx, hy, nod=0):
    rows = HEAD
    buf.stamp(hx, hy, rows, HD)
    if nod > 0:                                   # looking down: the eye drops under the brim
        buf.px(hx + 7, hy + 5, SKIN, 3)
        buf.px(hx + 8, hy + 5, SKIN, 3)
        buf.px(hx + 7, hy + 6, INK, 0)
        buf.px(hx + 8, hy + 6, PORTAL, 4)
    elif nod < 0:
        buf.px(hx + 7, hy + 5, SKIN, 4)
        buf.px(hx + 8, hy + 5, SKIN, 4)
        buf.px(hx + 7, hy + 4, INK, 0)
        buf.px(hx + 8, hy + 4, PORTAL, 5)


def hat(buf, hx, hy, tilt=0):
    """The slouch hat. hx, hy: the head's corner."""
    x, y = hx - 3, hy - 4
    if tilt == 0:
        buf.stamp(x, y, HAT, HT)
        return
    for j, row in enumerate(HAT):
        for i, ch in enumerate(row):
            if ch in HT:
                dy = int(round((i - 9) * 0.22 * tilt))
                buf.px(x + i, y + j + dy, *HT[ch])


def joint(a, b, l1, l2, side):
    """The elbow or knee between a and b for two bones l1, l2. side: +1 bends one way, -1 the other."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    d = math.hypot(dx, dy)
    if d < 0.01:
        return (a[0], a[1] + l1)
    d2 = min(d, l1 + l2 - 0.01)
    t = (l1 * l1 - l2 * l2 + d2 * d2) / (2 * d2)
    h = math.sqrt(max(0.0, l1 * l1 - t * t))
    ux, uy = dx / d, dy / d
    return (a[0] + ux * t - uy * h * side, a[1] + uy * t + ux * h * side)


def leg(buf, hip, foot, dark=0):
    """Cream breeches into a tall dark boot with a turned top."""
    knee = joint(hip, (foot[0], foot[1] - 1), 5.2, 5.2, -1)
    limb(buf, [hip, knee], 3, PANTS, dark=dark)
    for (x, y, t, u) in limb_px([knee, (foot[0], foot[1] - 1)], 3):
        buf.px(x, y, DARK, max(1, [4, 3, 2][min(u, 2)] - dark))
    kx, ky = int(round(knee[0])), int(round(knee[1]))
    for dx in (-1, 0, 1):
        buf.px(kx + dx, ky, DARK, max(1, 4 - dark))            # the boot top
    fx, fy = int(round(foot[0])), int(round(foot[1]))
    buf.rect(fx - 1, fy - 1, fx + 2, fy, DARK, max(1, 3 - dark))
    buf.px(fx + 2, fy - 1, DARK, max(1, 2 - dark))
    buf.px(fx - 1, fy - 1, DARK, max(1, 4 - dark))


def arm(buf, sh, hand, dark=0, bend=1):
    """A coat sleeve with a brass-buttoned cuff and a leather glove."""
    el = joint(sh, hand, 4.6, 4.6, bend)
    limb(buf, [sh, el, hand], 3, TOP, dark=dark)
    hx, hy = int(round(hand[0])), int(round(hand[1]))
    L = math.hypot(hand[0] - el[0], hand[1] - el[1])
    ux, uy = (hand[0] - el[0]) / max(0.01, L), (hand[1] - el[1]) / max(0.01, L)
    cx, cy = int(round(hand[0] - ux * 1.6)), int(round(hand[1] - uy * 1.6))
    for (dx, dy) in ((0, 0), (int(round(-uy)), int(round(ux))), (int(round(uy)), int(round(-ux)))):
        buf.px(cx + dx, cy + dy, LINEN, max(1, 3 - dark))       # the cuff
    buf.rect(hx - 1, hy - 1, hx, hy, LEATHER, max(1, 3 - dark))
    buf.px(hx - 1, hy - 1, LEATHER, max(1, 4 - dark))
    return el


def sabre(buf, hand, ang, glint=None):
    """A cavalry sabre: brass knuckle bow, a blade with a little curve in it."""
    a = math.radians(ang)
    dx, dy = math.cos(a), math.sin(a)
    px, py = -dy, dx
    cs = 1 if dx >= 0 else -1                    # the curve bows toward the back of the blade
    L = 15
    hx, hy = hand
    for i in range(-2, 0):                       # grip
        buf.px(hx + dx * i, hy + dy * i, LEATHER, 2)
    for i in range(1, L + 1):
        t = i / L
        c = -1.6 * cs * (t * t)                  # the curve
        x, y = hx + dx * i + px * c, hy + dy * i + py * c
        s = 4 if i < L - 1 else 5
        if glint is not None and abs(i - glint) <= 1:
            s = 5
        buf.px(x, y, STEEL, s)
        if i < L - 3:                            # the back of the blade
            buf.px(x - px * cs * 1.0, y - py * cs * 1.0, STEEL, 2 if not (glint is not None and abs(i - glint) < 1) else 4)
    # guard: a cross and a bow round the knuckles
    for k in (-2, -1, 0, 1, 2):
        buf.px(hx + dx * 0.6 + px * k, hy + dy * 0.6 + py * k, BRASS, 4 if k < 1 else 3)
    buf.px(hx - dx * 1 + px * 2 * cs, hy - dy * 1 + py * 2 * cs, BRASS, 3)
    buf.px(hx - dx * 2 + px * 1 * cs, hy - dy * 2 + py * 1 * cs, BRASS, 2)
    tip = (hx + dx * L - px * 1.6 * cs, hy + dy * L - py * 1.6 * cs)
    return tip


def revolver(buf, hand, ang, opened=False, dark=0):
    """A heavy revolver. Returns the muzzle."""
    a = math.radians(ang)
    dx, dy = math.cos(a), math.sin(a)
    px, py = -dy, dx
    if dx < -0.01:
        px, py = -px, -py                        # the grip always hangs below
    hx, hy = hand
    for i in (0, 1, 2):                          # grip
        buf.px(hx - dx * 0.8 * i + px * i, hy - dy * 0.8 * i + py * i, WOOD, 3 - (1 if i == 2 else 0))
        buf.px(hx - dx * 0.8 * i + px * i - dx, hy - dy * 0.8 * i + py * i - dy, WOOD, 2)
    bx, by = hx + dx * 1.0 - px * 1.0, hy + dy * 1.0 - py * 1.0
    for i in range(0, 9):
        s = 4 if i > 2 else 3
        buf.px(bx + dx * i, by + dy * i, STEEL, s - 1)
        buf.px(bx + dx * i - px, by + dy * i - py, STEEL, s)
    if opened:
        # the cylinder swung out to the side, its chambers showing
        for i in (1, 2, 3):
            for j in (1, 2, 3):
                buf.px(bx + dx * i + px * j, by + dy * i + py * j, STEEL, 2 if (i + j) % 2 else 3)
        buf.px(bx + dx * 2 + px * 2, by + dy * 2 + py * 2, BRASS, 5)
        buf.px(bx + dx * 1 + px * 1, by + dy * 1 + py * 1, BRASS, 4)
        buf.px(bx + dx * 3 + px * 3, by + dy * 3 + py * 3, DARK, 2)
        for i in (1, 2, 3):
            buf.px(bx + dx * i, by + dy * i, DARK, 2)
    else:
        # the cylinder, fat under the barrel
        for i in (1, 2, 3):
            buf.px(bx + dx * i + px, by + dy * i + py, STEEL, 2)
            buf.px(bx + dx * i, by + dy * i, DARK, 3)
        buf.px(bx + dx * 2, by + dy * 2, BRASS, 4)
    buf.px(bx - dx - px, by - dy - py, DARK, 3)  # the hammer
    buf.px(bx + dx * 8 - px * 2, by + dy * 8 - py * 2, STEEL, 2)   # the sight
    return (bx + dx * 9.5 - px * 0.5, by + dy * 9.5 - py * 0.5)


def scarf_tail(buf, at, ang, phase, length):
    """The scarf streaming from the nape: two pixels wide, a wave running down it, a notched end."""
    a = math.radians(ang)
    dx, dy = math.cos(a), math.sin(a)
    px, py = -dy, dx
    last = None
    for i in range(0, int(length) + 1):
        t = i / max(1.0, length)
        w = math.sin(phase + i * 0.75) * (0.4 + 1.8 * t)
        sag = 2.2 * t * t
        x, y = at[0] + dx * i + px * w, at[1] + dy * i + py * w + sag
        s = 4 if math.cos(phase + i * 0.75) > -0.2 else 3
        if i >= length - 1:
            buf.px(x, y, LINEN, s)
            buf.px(x, y + 2, LINEN, 3)
        else:
            buf.px(x, y, LINEN, s)
            buf.px(x, y + 1, LINEN, 3 if i % 4 else 2)
        last = (x, y)
    return last


def coat(buf, sh, hip, skB=0, skF=0, hem=5):
    """The body of the coat: a fitted chest with brass buttons, a belt, and a
    skirt that flares to the knee."""
    y0, y1 = int(sh[1]), int(hip[1])
    rows = {}
    n = max(1, y1 - y0)
    for y in range(y0, y1 + 1):
        t = (y - y0) / n
        cx = sh[0] + (hip[0] - sh[0]) * t
        hb = 3.6 - 0.6 * t if y > y0 else 2.6
        hf = 3.2 - 0.4 * t if y > y0 else 2.4
        rows[y] = (int(round(cx - hb)), int(round(cx + hf)))
    for k in range(1, hem + 1):                   # the skirt
        t = k / hem
        xl = hip[0] - 3.0 - (1.2 + skB) * t ** 0.8
        xr = hip[0] + 2.8 + (1.0 + skF) * t ** 0.8
        rows[y1 + k] = (int(round(xl)), int(round(xr)))
    ys = sorted(rows)
    for y in ys:
        xl, xr = rows[y]
        for x in range(xl, xr + 1):
            s = 3
            if x <= xl + 1:
                s = 4
            if x >= xr - 1:
                s = 2
            if y > y1 and x == xl + 2 and (y - y1) % 2 == 0:
                s = 2                                   # a fold in the skirt
            buf.px(x, y, TOP, s)
    # the hem: darker, and a lit lower edge at the back
    yb = ys[-1]
    xl, xr = rows[yb]
    for x in range(xl, xr + 1):
        buf.px(x, yb, TOP, 2 if x > xl + 2 else 3)
    # facings and buttons down the front
    for y in range(y0 + 1, y1):
        xl, xr = rows[y]
        buf.px(xr, y, RED, 2)
        if (y - y0) % 2 == 1:
            buf.px(xr - 1, y, BRASS, 5)
    # the belt and its buckle
    xl, xr = rows[y1]
    for x in range(xl, xr + 1):
        buf.px(x, y1, LEATHER, 2 if x > xl + 1 else 3)
    buf.px(xr - 1, y1, BRASS, 5)
    # the skirt's front edge, turned back
    for k in range(1, hem + 1):
        xl, xr = rows[y1 + k]
        buf.px(xr, y1 + k, RED, 2)
    return rows


# ------------------------------------------------------------------ the figure

def figure(p, key=None):
    b = Buf(FW, FH)
    hip = (OX + p['hx'], G - 11 + p['hy'])
    sh = (hip[0] + p['lean'], hip[1] - 8 + p['shy'])
    hx0 = int(round(sh[0] - 5 + p['head'][0]))
    hy0 = int(round(sh[1] - 12 + p['head'][1]))
    nape = (hx0 + 3, hy0 + 10)

    # the scarf, behind everything
    sc = Buf(FW, FH)
    ang, ph, ln = p['scarf']
    scarf_tail(sc, nape, ang, ph, ln)
    sc.outline()
    b.blit(sc)

    if p['stuck'] is not None:
        st = Buf(FW, FH)
        sabre(st, (OX + p['stuck'] - 2, G - 14), 82.0)
        st.outline()
        b.blit(st)
        b.px(OX + p['stuck'] - 1, G, DIRT, 2)
        b.px(OX + p['stuck'] + 1, G, DIRT, 4)

    def far_arm():
        fa = Buf(FW, FH)
        fsh = (sh[0] + 1, sh[1] + 2)
        fh = (fsh[0] + p['fH'][0], fsh[1] + p['fH'][1])
        if p['gunshow']:
            g = Buf(FW, FH)
            mz = revolver(g, fh, p['gun'], opened=p['opened'])
            g.outline()
            fa.blit(g)
            if key is not None:
                MUZZLES[key] = (int(round(mz[0])) - OX, int(round(mz[1])) - G)
            if p['flash']:
                a = math.radians(p['gun'])
                dx, dy = math.cos(a), math.sin(a)
                n = 5 if p['flash'] == 1 else 2
                for i in range(1, n + 1):
                    fa.px(mz[0] + dx * i, mz[1] + dy * i, EMBER, 5)
                    if p['flash'] == 1 and i < 4:
                        fa.px(mz[0] + dx * i - dy * 1, mz[1] + dy * i + dx * 1, EMBER, 4)
                        fa.px(mz[0] + dx * i + dy * 1, mz[1] + dy * i - dx * 1, EMBER, 4)
                if p['flash'] == 1:
                    fa.px(mz[0] + dx * 2 - dy * 2, mz[1] + dy * 2 + dx * 2, EMBER, 3)
                    fa.px(mz[0] + dx * 2 + dy * 2, mz[1] + dy * 2 - dx * 2, EMBER, 3)
                    fa.px(mz[0] + dx, mz[1] + dy, LINEN, 5)
        a2 = Buf(FW, FH)
        arm(a2, fsh, fh, dark=1)
        if p['pot'] is not None:
            px0, py0 = int(round(fh[0])), int(round(fh[1]))
            a2.rect(px0 - 1, py0 - 5, px0 + 2, py0 - 2, RUST, 3)
            a2.px(px0 - 1, py0 - 5, RUST, 4)
            a2.px(px0 + 2, py0 - 2, RUST, 2)
            a2.px(px0, py0 - 6, DARK, 3)
            a2.px(px0 + 1, py0 - 7, EMBER, 5)
        a2.outline()
        fa.blit(a2)
        return fa

    def near_arm():
        na = Buf(FW, FH)
        nsh = (sh[0] - 1, sh[1] + 2)
        nh = (nsh[0] + p['nH'][0], nsh[1] + p['nH'][1])
        if p['sabre']:
            s = Buf(FW, FH)
            sabre(s, nh, p['sab'], glint=p['glint'])
            s.outline()
            na.blit(s)
        a2 = Buf(FW, FH)
        arm(a2, nsh, nh)
        a2.px(nsh[0] - 2, nsh[1] - 1, BRASS, 4)        # the epaulette
        a2.px(nsh[0] - 1, nsh[1] - 1, BRASS, 5)
        a2.px(nsh[0], nsh[1] - 1, BRASS, 4)
        a2.px(nsh[0] + 1, nsh[1] - 1, BRASS, 3)
        a2.px(nsh[0] - 2, nsh[1], BRASS, 3)
        if p['load']:
            a2.px(nh[0] + 1, nh[1] - 1, BRASS, 5)
        a2.outline()
        na.blit(a2)
        return na

    # far leg, far arm
    fl = Buf(FW, FH)
    leg(fl, (hip[0] - 1, hip[1] + 1), (OX + p['fF'][0], G - p['fF'][1]), dark=1)
    fl.outline()
    b.blit(fl)
    b.blit(far_arm())
    if p['near_behind']:
        b.blit(near_arm())
    # near leg
    nl = Buf(FW, FH)
    leg(nl, (hip[0] + 1, hip[1] + 1), (OX + p['fN'][0], G - p['fN'][1]))
    nl.outline()
    b.blit(nl)
    # the coat
    ct = Buf(FW, FH)
    coat(ct, sh, hip, skB=p['skB'], skF=p['skF'])
    ct.outline()
    b.blit(ct)
    # head: the scarf wound at the neck, the face, the hat
    hd = Buf(FW, FH)
    head(hd, hx0, hy0, nod=p['nod'])
    if p['shout']:
        hd.px(hx0 + 8, hy0 + 8, INK, 0)
        hd.px(hx0 + 9, hy0 + 8, INK, 0)
        hd.px(hx0 + 8, hy0 + 9, LIP, 1)
    sx = int(round(sh[0]))
    for x in range(sx - 3, sx + 4):
        hd.px(x, hy0 + 11, LINEN, 4 if x < sx else 3)
        hd.px(x, hy0 + 12, LINEN, 3 if x < sx + 2 else 2)
    hd.px(sx - 4, hy0 + 11, LINEN, 4)
    if not p['hatless']:
        hat(hd, hx0 + p['hat'][0], hy0 + p['hat'][1], tilt=p['tilt'])
    hd.outline()
    b.blit(hd)
    if p['fingers']:
        b.px(hx0 + 10, hy0 + 8, LEATHER, 3)
        b.px(hx0 + 11, hy0 + 8, LEATHER, 4)
        b.px(hx0 + 10, hy0 + 9, LEATHER, 2)
    if TORN:
        seams(b, sh, hip, hx0, hy0)
    if not p['near_behind']:
        b.blit(near_arm())
    # things in the air
    if p['smear']:
        a0, a1, rad = p['smear']
        nsh = (sh[0] - 1, sh[1] + 2)
        cx, cy = nsh[0] + p['nH'][0] * 0.6, nsh[1] + p['nH'][1] * 0.6
        steps = int(abs(a1 - a0) / 4) + 1
        for k in range(steps + 1):
            t = k / steps
            a = math.radians(a0 + (a1 - a0) * t)
            for rr, s in ((rad, 5), (rad - 1, 4), (rad - 3, 3)):
                if rr == rad - 3 and t < 0.45:
                    continue
                if t < 0.2 and rr != rad:
                    continue
                x, y = int(round(cx + math.cos(a) * rr)), int(round(cy + math.sin(a) * rr))
                if not b.filled(x, y):
                    b.px(x, y, LINEN if rr == rad else STEEL, s)
    for (x, y) in p['shells']:
        b.px(OX + x, G + y, BRASS, 5)
        b.px(OX + x, G + y + 1, BRASS, 3)
    if p['dropped'] is not None:
        g = Buf(FW, FH)
        revolver(g, (OX + p['dropped'], G - 2), 8.0)
        g.outline()
        b.blit(g)
    return b


def roll_frame(k):
    """Tucked and turning: a ball of coat with the hat and boots going round it."""
    b = Buf(FW, FH)
    cx, cy = OX + 1, G - 8
    a = math.radians(k * 115.0 - 30.0)
    # the scarf drags behind the turn
    sc = Buf(FW, FH)
    for i in range(0, 12):
        aa = a + math.pi - i * 0.16
        rr = 8.5 + i * 0.25
        x, y = cx + math.cos(aa) * rr, cy + math.sin(aa) * rr * 0.92
        if y < G:
            sc.px(x, y, LINEN, 4 if i % 3 else 3)
            sc.px(x, y + 1, LINEN, 3)
    sc.outline()
    b.blit(sc)
    # boots
    bt = Buf(FW, FH)
    for off in (0.0, 0.5):
        aa = a + 0.2 + off
        x, y = cx + math.cos(aa) * 7.5, cy + math.sin(aa) * 7.0
        bt.rect(x - 1, y - 1, x + 2, y + 1, DARK, 3 if off == 0 else 2)
        bt.px(x - 1, y - 1, DARK, 4)
    bt.outline()
    b.blit(bt)
    # the body
    bd = Buf(FW, FH)
    for y in range(int(cy - 8), int(cy + 8)):
        for x in range(int(cx - 8), int(cx + 9)):
            dx, dy = (x - cx) / 7.2, (y - cy) / 6.6
            if dx * dx + dy * dy > 1.0:
                continue
            lit = -dx * 0.6 - dy * 0.8
            s = 3
            if lit > 0.4:
                s = 4
            if lit < -0.3:
                s = 2
            if lit < -0.75:
                s = 1
            bd.px(x, y, TOP, s)
    # the coat's skirt wrapped round, facings showing, the belt
    for i in range(-5, 6):
        aa = a + 1.9 + i * 0.09
        x, y = cx + math.cos(aa) * 5.6, cy + math.sin(aa) * 5.2
        bd.px(x, y, RED, 2)
    for i in range(-6, 7):
        aa = a - 1.2
        x, y = cx + math.cos(aa + math.pi / 2) * i * 0.9 + math.cos(aa) * 1.5, cy + math.sin(aa + math.pi / 2) * i * 0.9 + math.sin(aa) * 1.5
        if bd.filled(int(round(x)), int(round(y))):
            bd.px(x, y, LEATHER, 3 if i < 2 else 2)
    bd.outline()
    b.blit(bd)
    # the hat, held on
    ht = Buf(FW, FH)
    aa = a + math.pi + 0.5
    hx, hy = cx + math.cos(aa) * 6.5, cy + math.sin(aa) * 6.0
    tx, ty = -math.sin(aa), math.cos(aa)
    for i in range(-6, 7):
        ht.px(hx + tx * i, hy + ty * i, DARK, 3)
        ht.px(hx + tx * i + math.cos(aa), hy + ty * i + math.sin(aa), DARK, 4 if abs(i) < 5 else 3)
    for i in range(-3, 4):
        for j in (2, 3, 4):
            ht.px(hx + tx * i + math.cos(aa) * j, hy + ty * i + math.sin(aa) * j, DARK, 4 if j < 4 else 3)
    ht.px(hx + math.cos(aa) * 3, hy + math.sin(aa) * 3, BRASS, 5)
    ht.px(hx + math.cos(aa) * 3 + tx, hy + math.sin(aa) * 3 + ty, BRASS, 4)
    ht.outline()
    b.blit(ht)
    # the blade, held along the forearm
    sb = Buf(FW, FH)
    aa = a - 0.6
    x0, y0 = cx + math.cos(aa) * 4, cy + math.sin(aa) * 4
    for i in range(0, 13):
        sb.px(x0 + math.cos(aa + 1.3) * i, y0 + math.sin(aa + 1.3) * i, STEEL, 5 if i > 10 else 4)
    sb.px(x0, y0, BRASS, 4)
    sb.px(x0 + math.cos(aa), y0 + math.sin(aa), BRASS, 3)
    sb.outline()
    b.blit(sb)
    # dust under her
    for i in range(3):
        b.px(cx - 9 - i * 2 - k % 2, G - (i % 2), DIRT, 4 if i % 2 else 5)
    return b


HAT_FLAT = ["....dDDDDd.......",
            "...dDDDDbDd......",
            "...rbbbbbbb......",
            "D.dDDDDDbDDDd....",
            "dDDDDDDDDDDDDDDd.",
            ".dddddddddddddddd",
            "...kkkkkkkkkkk..."]


def hat_on_ground(buf, x, y):
    """The hat lying on the ground. x, y: the middle of the brim's lower edge."""
    h = Buf(buf.w, buf.h)
    h.stamp(x - 8, y - 6, HAT_FLAT, HT)
    h.outline()
    buf.blit(h)


def death_frame(i):
    """She staggers, kneels on her sword, and comes apart into rootglass motes. The hat is what stays."""
    steps = [
        dict(lean=-2, head=(-1, 0), nod=-1, tilt=-1, nH=(-5, 5), sab=165, fH=(3, 3), gun=-30, scarf=(-20, 0.5, 9), fN=(4, 0), fF=(-4, 0)),
        dict(lean=1, hy=1, nod=1, nH=(6, 2), sab=88, fH=(2, 8), gunshow=False, dropped=11, scarf=(170, 1.2, 10), fN=(5, 0), fF=(-4, 0)),
        dict(lean=2, hy=5, nod=0, nH=(6, -2), sab=89, fH=(1, 8), gunshow=False, dropped=11, scarf=(140, 2.0, 10), fN=(6, 0), fF=(-6, 0), skB=2),
        dict(lean=2, hy=5, nod=1, tilt=1, nH=(6, -2), sab=89, fH=(1, 8), gunshow=False, dropped=11, scarf=(125, 2.6, 10), fN=(6, 0), fF=(-6, 0), skB=2),
        dict(lean=3, hy=6, nod=1, tilt=1, nH=(6, -2), sab=89, fH=(1, 8), gunshow=False, dropped=11, scarf=(120, 3.0, 10), fN=(6, 0), fF=(-6, 0), skB=2),
    ]
    diss = [0, 0, 0, 0.12, 0.34, 0.6, 0.85, 1.0, 1.0][i]
    hat_drop = [0, 0, 0, 0, 0, 3, 9, None, None][i]
    p = pose(**steps[min(i, 4)])
    p['hatless'] = i >= 4
    b = figure(p)
    hip = (OX + p['hx'], G - 11 + p['hy'])
    sh = (hip[0] + p['lean'], hip[1] - 8 + p['shy'])
    hx0, hy0 = int(round(sh[0] - 5)), int(round(sh[1] - 12))
    if diss > 0:
        for y in range(FH):
            for x in range(FW):
                if not b.filled(x, y):
                    continue
                # it goes from the edges and from the top, in grains
                hsh = _h(x, y, 7)
                edge = not (b.filled(x - 1, y) and b.filled(x + 1, y) and b.filled(x, y - 1) and b.filled(x, y + 1))
                lvl = hsh * 0.75 + (y - (G - 34)) / 34.0 * 0.25 - (0.12 if edge else 0)
                if lvl < diss:
                    b.erase(x, y)
                elif lvl < diss + 0.16:
                    b.px(x, y, PORTAL, 5 if hsh < 0.4 else 4)
        # motes going up
        n = int(18 * math.sin(min(1.0, diss) * math.pi) + 6 * diss)
        for k in range(n):
            mx = OX + 2 + int((_h(k, 3) - 0.5) * 22)
            my = G - 4 - int(_h(k, 5) * 30) - int(diss * 10 * _h(k, 9))
            b.px(mx, my, PORTAL, 5 if k % 3 else 4)
            if k % 4 == 0:
                b.px(mx, my + 1, PORTAL, 3)
    if i >= 4:
        if hat_drop is None:
            hat_on_ground(b, OX + 3, G)
        else:
            hd = Buf(FW, FH)
            hat(hd, hx0, hy0 + hat_drop, tilt=1 if i < 6 else 0)
            hd.outline()
            b.blit(hd)
    if i == 7:
        for k in range(5):
            b.px(OX + 3 + int((_h(k, 11) - 0.5) * 16), G - 9 - k * 3, PORTAL, 5 if k % 2 else 3)
    return b


# ------------------------------------------------------------------ poses

AIM = {'': dict(fH=(9, 0), gun=0.0, nod=0, lean=0),
       '_up': dict(fH=(8, -4), gun=-36.0, nod=-1, lean=-1),
       '_dn': dict(fH=(7, 5), gun=42.0, nod=1, lean=2)}


def boss_pose(anim, i):
    if anim == 'wait':
        return pose(lean=0, fN=(2, 0), fF=(-2, 0), nH=(6, 2), sab=90, fH=(4, 2), gunshow=False,
                    scarf=(170 - i * 6, 0.6 + i * 0.9, 9), head=(0, [0, 1][i]))
    if anim == 'draw':
        return [pose(lean=0, fN=(2, 0), fF=(-2, 0), nH=(6, 1), sab=70, fH=(0, 7), gunshow=False, scarf=(175, 0.5, 9)),
                pose(lean=0, fN=(3, 0), fF=(-2, 0), nH=(5, -2), sab=-20, fH=(1, 6), gun=70, scarf=(-175, 1.2, 10), smear=(60, -20, 16)),
                pose(lean=1, fN=(3, 0), fF=(-3, 0), nH=(-1, 6), sab=110, fH=(5, 2), gun=-35, scarf=(-170, 2.0, 10), smear=(0, 105, 16)),
                pose(lean=1, nH=(-3, 8), sab=150, fH=(6, 5), gun=10, scarf=(-172, 2.8, 10))][i]
    if anim == 'idle':
        return pose(hy=[0, 0, 1, 1][i], head=(0, [0, 0, 0, -1][i]), scarf=(-172, i * 1.5, 10), sab=150,
                    nH=(-3, 8 - [0, 0, 1, 1][i]), fH=(6, 5 - [0, 1, 1, 0][i]), gun=10)
    if anim == 'walk':
        ph = i / 6.0 * math.tau
        s = math.sin(ph)
        c = math.cos(ph)
        return pose(hy=[0, 1, 0, 0, 1, 0][i], lean=2,
                    fN=(int(round(s * 5)), max(0, int(round(c * 2)))), fF=(int(round(-s * 5)), max(0, int(round(-c * 2)))),
                    scarf=(-178, i * 1.05, 12), sab=152 + s * 6, nH=(-3 - int(round(s)), 8), fH=(6, 5), gun=8 + c * 3,
                    skB=1 + (1 if s > 0.3 else 0), skF=1 if s < -0.3 else 0)
    if anim in ('aim', 'aim_up', 'aim_dn'):
        a = AIM[anim[3:]]
        return pose(fN=(5, 0), fF=(-4, 0), nH=(-4, 7), sab=160, scarf=(-170, i * 2.2, 10),
                    head=(0, 0), **a)
    if anim in ('fire', 'fire_up', 'fire_dn'):
        a = dict(AIM[anim[4:]])
        kick = [-14, -26, -8][i]
        back = [1, 2, 1][i]
        fx, fy = a['fH']
        a['fH'] = (fx - back, fy - [1, 2, 0][i])
        a['gun'] = a['gun'] + kick
        a['lean'] = a['lean'] - [1, 1, 0][i]
        return pose(fN=(5, 0), fF=(-4, 0), nH=(-4, 7), sab=160 + [3, 5, 2][i], scarf=(-170 + [14, 8, 2][i], 1.0 + i, 10),
                    head=([-1, -1, 0][i], 0), flash=[1, 2, 0][i], tilt=[-1, 0, 0][i], **a)
    if anim == 'reload_open':
        return [pose(lean=1, fN=(4, 0), fF=(-3, 0), nH=(8, 2), sab=90, fH=(3, 3), gun=-40, nod=1, scarf=(175, 0.4, 10)),
                pose(lean=1, fN=(4, 0), fF=(-3, 0), nH=(2, 7), sabre=False, stuck=16, fH=(4, 2), gun=-38, opened=True, nod=1,
                     scarf=(170, 1.2, 10), shells=((7, -12), (9, -8), (6, -5), (10, -3)))][i]
    if anim == 'reload_load':
        nh = [(1, 7), (4, 5), (6, 3), (4, 5)][i]
        return pose(lean=1, fN=(4, 0), fF=(-3, 0), nH=nh, sabre=False, stuck=16, fH=(4, 2), gun=-38, opened=True, nod=1,
                    load=i in (1, 2), scarf=(168, 1.5 + i * 0.8, 10), head=(0, [0, 0, 1, 0][i]),
                    shells=((9, -1),) if i == 0 else ())
    if anim == 'reload_close':
        return [pose(lean=1, fN=(4, 0), fF=(-3, 0), nH=(7, 3), sabre=False, stuck=16, fH=(4, 2), gun=-50, scarf=(175, 0.8, 10)),
                pose(lean=1, fN=(4, 0), fF=(-3, 0), nH=(6, 1), sab=40, fH=(6, 4), gun=-10, scarf=(-175, 1.6, 10), smear=(90, 40, 16))][i]
    if anim == 'slash_wind':
        return pose(lean=-1, fN=(5, 0), fF=(-3, 0), nH=(-4, -3), sab=[-150, -135][i], fH=(5, 6), gun=30, glint=[4, 10][i],
                    scarf=(-165, i * 1.5, 10), head=(0, 0), skB=1)
    if anim == 'slash':
        return [pose(lean=2, fN=(6, 0), fF=(-4, 0), nH=(6, -3), sab=-30, fH=(1, 7), gun=60, smear=(-140, -30, 18), scarf=(-175, 0.5, 11), skB=2),
                pose(lean=3, fN=(7, 0), fF=(-5, 0), nH=(7, 4), sab=40, fH=(-1, 7), gun=80, smear=(-40, 40, 18), scarf=(-178, 1.5, 12), skB=3),
                pose(lean=3, fN=(7, 0), fF=(-5, 0), nH=(6, 4), sab=58, fH=(-1, 7), gun=80, scarf=(-170, 2.5, 11), skB=1)][i]
    if anim == 'dash_wind':
        return pose(hy=[2, 3, 3][i], lean=[3, 4, 4][i], fN=(6, 0), fF=(-6, 0), nH=(-5, 5), sab=[10, 4, 4][i],
                    fH=(-2, 6), gun=140, nod=1, tilt=1, glint=[2, 7, 12][i], scarf=(-150, i * 2.0, 11), skB=[1, 2, 3][i])
    if anim == 'dash':
        return pose(hy=2, lean=7, shy=1, fN=(10, [0, 1][i]), fF=(-9, [1, 0][i]), nH=(9, 1), sab=0, fH=(-7, 2), gun=165,
                    nod=0, tilt=1, scarf=(180, i * 2.6, 15), skB=5, head=(1, 0), glint=[13, 9][i])
    if anim == 'dash_end':
        return [pose(hy=2, lean=3, fN=(9, 0), fF=(-5, 0), nH=(8, 3), sab=15, fH=(-5, 4), gun=150, scarf=(-178, 1.0, 13), skB=3),
                pose(hy=1, lean=0, fN=(8, 0), fF=(-3, 0), nH=(7, 6), sab=40, fH=(-2, 6), gun=110, scarf=(-140, 2.0, 11), skF=3)][i]
    if anim == 'overreach':
        return pose(hy=2 + i, lean=5, fN=(6, 0), fF=([-7, -5][i], [2, 0][i]), nH=(7, 3), sab=60, fH=([-6, -7][i], [-3, 0][i]),
                    gun=[-120, -160][i], nod=1, tilt=1, hat=(1, [0, 1][i]), scarf=([-30, 10][i], 1.0 + i, 10), skF=2, head=(1, 1))
    if anim == 'guard':
        return pose(lean=0, fN=(5, 0), fF=(-4, 0), nH=(8, 3), sab=-88, fH=(-3, 6), gun=115, glint=[3, 10][i],
                    scarf=(-170, i * 1.6, 10), hy=1)
    if anim == 'parry':
        return pose(lean=[1, 0][i], fN=(5, 0), fF=(-4, 0), nH=([8, 7][i], [1, 3][i]), sab=[-55, -100][i], fH=(-3, 6), gun=115,
                    glint=[12, 8][i], scarf=(-160, 1.0 + i, 10), hy=1, smear=[(-95, -55, 16), None][i])
    if anim == 'whistle':
        return pose(lean=[0, -1, -1][i], fN=(4, 0), fF=(-3, 0), nH=(-3, 8), sab=150, fH=(3, -5), gunshow=False, fingers=True,
                    nod=[0, -1, -1][i], scarf=(-170, i * 1.4, 10), head=(0, [0, -1, -1][i]))
    if anim == 'command_wind':
        return pose(lean=0, fN=(4, 0), fF=(-4, 0), nH=[(3, -2), (1, -6)][i], sab=[-55, -82][i], fH=(5, 6), gun=40,
                    scarf=(-170, i * 1.4, 10), smear=[(20, -55, 17), None][i])
    if anim == 'command':
        return pose(lean=0, fN=(4, 0), fF=(-4, 0), nH=(1, -7 + i), sab=[-84, -80][i], fH=(5, 6), gun=40, shout=True, nod=-1,
                    glint=[5, 11][i], scarf=(-170, i * 2.0, 11), head=(0, -1))
    if anim == 'command_fire':
        return [pose(lean=2, fN=(5, 0), fF=(-4, 0), nH=(6, -4), sab=-35, fH=(4, 7), gun=50, shout=True, smear=(-85, -35, 18), scarf=(-175, 0.5, 11)),
                pose(lean=3, fN=(6, 0), fF=(-4, 0), nH=(8, 2), sab=18, fH=(3, 7), gun=60, shout=True, smear=(-40, 18, 18), scarf=(-178, 1.4, 12), skB=2),
                pose(lean=3, fN=(6, 0), fF=(-4, 0), nH=(8, 3), sab=24, fH=(3, 7), gun=60, shout=True, scarf=(-172, 2.3, 11), skB=1)][i]
    if anim == 'throw':
        return [pose(lean=0, fN=(4, 0), fF=(-3, 0), nH=(-3, 8), sab=150, fH=(7, 0), gunshow=False, pot=1, scarf=(-170, 0.5, 10)),
                pose(lean=-1, fN=(5, 0), fF=(-3, 0), nH=(-2, 8), sab=140, fH=(4, 8), gunshow=False, pot=1, nod=0, scarf=(-160, 1.4, 10), hy=1),
                pose(lean=3, fN=(6, 0), fF=(-4, 0), nH=(-4, 7), sab=160, fH=(8, -3), gunshow=False, scarf=(-178, 2.2, 12), skB=2),
                pose(lean=3, fN=(6, 0), fF=(-4, 0), nH=(-4, 7), sab=160, fH=(6, -7), gunshow=False, nod=-1, scarf=(-172, 3.0, 11), skB=1)][i]
    if anim == 'hit':
        return pose(lean=-2, head=(-1, 0), nod=-1, tilt=-1, nH=(-5, 5), sab=165, fH=(3, 3), gun=-30, scarf=(-20, 0.5, 9), fN=(4, 0), fF=(-4, 0))
    if anim == 'stunned':
        return pose(lean=2, hy=5 + i, nod=1, tilt=1, nH=(6, -2 + i), sab=89, fH=(1, 8), gun=80, scarf=(125, 1.0 + i * 1.5, 10),
                    fN=(6, 0), fF=(-6, 0), skB=2)
    return pose()


ANIMS = [('wait', 2, 2, True), ('draw', 4, 8, False), ('idle', 4, 5, True), ('walk', 6, 10, True),
         ('aim', 2, 5, True), ('aim_up', 2, 5, True), ('aim_dn', 2, 5, True),
         ('fire', 3, 14, False), ('fire_up', 3, 14, False), ('fire_dn', 3, 14, False),
         ('roll', 6, 15, False),
         ('reload_open', 2, 7, False), ('reload_load', 4, 11, True), ('reload_close', 2, 9, False),
         ('slash_wind', 2, 8, False), ('slash', 3, 14, False),
         ('dash_wind', 3, 9, False), ('dash', 2, 16, True), ('dash_end', 2, 9, False), ('overreach', 2, 5, True),
         ('guard', 2, 6, True), ('parry', 2, 14, False),
         ('whistle', 3, 6, False), ('command_wind', 2, 8, False), ('command', 2, 5, True), ('command_fire', 3, 12, False),
         ('throw', 4, 11, False), ('hit', 1, 6, False), ('stunned', 2, 3, True), ('death', 9, 6, False)]


def frame(anim, i):
    if anim == 'roll':
        if i == 0:
            return figure(pose(hy=4, lean=6, shy=2, fN=(5, 0), fF=(-5, 0), nH=(4, 5), sab=20, fH=(5, 5), gun=60, nod=1, tilt=1,
                               scarf=(-160, 0.5, 10), skB=2))
        if i == 5:
            return figure(pose(hy=4, lean=2, fN=(6, 0), fF=(-5, 0), nH=(-3, 7), sab=165, fH=(6, 4), gun=10, scarf=(-120, 2.0, 10), skB=2))
        return roll_frame(i - 1)
    if anim == 'death':
        return death_frame(i)
    return figure(boss_pose(anim, i), key=(anim, i))


# ------------------------------------------------------------------ the parade ground

def sandbags(n, rows, seed):
    """A wall of sandbags, laid like bricks. Returns the buffer; the ground point is the middle of its foot."""
    rnd = random.Random(seed)
    bw, bh = 10, 5
    W, H = n * bw + 8, rows * (bh - 1) + 9
    b = Buf(W, H)
    shadow(b, W // 2, H - 3, n * bw // 2 + 2, 2)
    for r in range(rows):                               # bottom row first
        row = rows - 1 - r
        y = H - 4 - (r + 1) * (bh - 1) - 1
        off = 0 if r % 2 == 0 else bw // 2
        cnt = n if r % 2 == 0 else n - 1
        for k in range(cnt):
            x = 4 + off + k * bw + (rnd.randint(-1, 1) if 0 < k < cnt - 1 else 0)
            bag = Buf(W, H)
            sag = 1 if rnd.random() < 0.3 else 0
            base = 3 if row > 0 else 4
            bag.rect(x + 1, y + sag, x + bw - 2, y + bh - 1, BURLAP, base)
            bag.rect(x, y + 1 + sag, x + bw - 1, y + bh - 2, BURLAP, base)
            for xx in range(x + 1, x + bw - 1):          # the lit top, the dark belly
                bag.px(xx, y + sag, BURLAP, min(5, base + 1))
                bag.px(xx, y + bh - 1, BURLAP, base - 1)
            bag.px(x, y + bh - 2, BURLAP, base - 1)
            bag.px(x + bw - 1, y + 1 + sag, BURLAP, base - 1)
            bag.px(x + bw - 1, y + bh - 2, BURLAP, base - 2)
            if rnd.random() < 0.6:                       # the stitched end
                bag.px(x + bw - 2, y + 2 + sag, BURLAP, base - 2)
            if rnd.random() < 0.35:
                bag.px(x + 3 + rnd.randint(0, 3), y + 2 + sag, BURLAP, base - 1)
            if row == 0 and rnd.random() < 0.5:
                bag.px(x + 2, y + sag, BURLAP, 5)
                bag.px(x + 3, y + sag, BURLAP, 5)
            bag.outline()
            b.blit(bag)
    # a bullet scar or two, and grit at the foot
    for _ in range(2):
        x, y = rnd.randint(8, W - 9), rnd.randint(H - rows * 4 - 2, H - 7)
        if b.filled(x, y):
            b.px(x, y, DARK, 1)
            b.px(x + 1, y + 1, BURLAP, 1)
    for _ in range(n):
        x = rnd.randint(3, W - 4)
        if not b.filled(x, H - 3) or b.band[H - 3, x] == 3:
            b.px(x, H - 3, DIRT, rnd.choice((2, 4)))
    return b


def tent(seed):
    """A ridge tent seen from its long side: a canvas slope, a dark door, guy ropes and pegs."""
    rnd = random.Random(seed)
    W, H = 64, 44
    b = Buf(W, H)
    shadow(b, 32, H - 4, 29, 3)
    c = Buf(W, H)
    top, eave = 6, H - 6
    x0t, x1t = 16, 47                    # the ridge
    x0b, x1b = 4, 59                     # the eaves
    for y in range(top, eave + 1):
        t = (y - top) / (eave - top)
        xl = x0t + (x0b - x0t) * t
        xr = x1t + (x1b - x1t) * t
        for x in range(int(round(xl)), int(round(xr)) + 1):
            s = 4 if t < 0.34 else 3
            if t > 0.8:
                s = 2
            if x >= xr - 3 - 3 * t:
                s = max(1, s - 1)                      # the end that turns away from the light
            if x <= xl + 1:
                s = min(5, s + 1)
            c.px(x, y, KHAKI, s)
    # seams where the panels are sewn, sagging between them
    for k, sx in enumerate((24, 39)):
        for y in range(top + 1, eave):
            t = (y - top) / (eave - top)
            x = sx + (sx - 31.5) * 0.55 * t
            g = c.get(int(round(x)), y)
            if g:
                c.px(x, y, KHAKI, max(1, g[1] - 1))
    for x in range(x0t, x1t + 1):
        c.px(x, top, KHAKI, 5)
        if (x * 7 + seed) % 5 == 0:
            c.px(x, top + 1, KHAKI, 5)
    # a patch, stains
    px0, py0 = (11, 24) if seed % 2 else (44, 20)
    for yy in range(py0, py0 + 5):
        for xx in range(px0, px0 + 6):
            if c.filled(xx, yy):
                c.px(xx, yy, BURLAP, 3 if (xx + yy) % 5 else 2)
    for _ in range(26):
        x, y = rnd.randint(6, 57), rnd.randint(top + 3, eave - 1)
        g = c.get(x, y)
        if g and g[0] == KHAKI:
            c.px(x, y, KHAKI, max(1, g[1] - 1))
            if rnd.random() < 0.5 and c.filled(x, y + 1):
                c.px(x, y + 1, KHAKI, max(1, g[1] - 1))
    # the door: a dark slit, one flap tied back
    dx = 31
    for y in range(eave - 17, eave + 1):
        t = (y - (eave - 17)) / 17.0
        hw = 1 + int(round(4 * t))
        for x in range(dx - hw, dx + hw + 1):
            c.px(x, y, DARK, 1 if x < dx + hw - 1 else 2)
        c.px(dx - hw - 1, y, KHAKI, 5)                  # the flap's lit edge
        c.px(dx + hw + 1, y, KHAKI, 2)
    for y in range(eave - 9, eave - 2):
        c.px(dx + 5 + (y - eave + 9) // 3, y, KHAKI, 4)
    c.px(dx + 7, eave - 6, LINEN, 4)                    # the tie
    c.outline()
    b.blit(c)
    # the ridge pole pokes out at both ends
    p = Buf(W, H)
    p.rect(x0t - 3, top - 1, x0t - 1, top, WOOD, 4)
    p.rect(x1t + 1, top - 1, x1t + 3, top, WOOD, 3)
    p.outline()
    b.blit(p)
    # guy ropes and pegs
    for (ax, ay, bx, by) in ((x0b + 2, eave - 10, 0, eave + 1), (x1b - 2, eave - 10, W - 1, eave + 1), (x0b + 12, eave, x0b + 10, eave + 3), (x1b - 12, eave, x1b - 10, eave + 3)):
        n = int(max(abs(bx - ax), abs(by - ay)))
        for i in range(n + 1):
            x, y = ax + (bx - ax) * i / max(1, n), ay + (by - ay) * i / max(1, n)
            if not c.filled(int(round(x)), int(round(y))) and i % 3 != 2:
                b.px(x, y, LINEN, 2)
        b.px(bx, by, WOOD, 2)
        b.px(bx, by + 1, WOOD, 1)
    return b


def flagpole():
    """The muster's flagpole: a tall whitewashed pole in a ring of stones, a brass vane arrow on top."""
    W, H = 28, 100
    b = Buf(W, H)
    cx, gy = 14, H - 6
    shadow(b, cx + 1, gy + 1, 9, 3)
    st = Buf(W, H)
    for (x, y, rx, ry, s) in ((cx - 6, gy, 3, 2, 3), (cx + 6, gy, 3, 2, 2), (cx - 2, gy + 2, 3, 2, 4), (cx + 3, gy + 2, 3, 2, 3), (cx, gy - 2, 4, 2, 3)):
        one = Buf(W, H)
        blob(one, x, y, rx, ry, STONE, seed=x * 3 + y)
        one.outline()
        st.blit(one)
    b.blit(st)
    p = Buf(W, H)
    for y in range(10, gy):
        p.px(cx, y, LINEN, 4 if y % 23 not in (0, 1) else 3)
        p.px(cx + 1, y, LINEN, 2 if y % 23 not in (0, 1) else 1)
    for y in range(gy - 12, gy):                         # the foot is tarred
        p.px(cx, y, DARK, 3)
        p.px(cx + 1, y, DARK, 2)
    for y in (gy - 13, gy - 30):                         # the cleat and its rope
        p.px(cx + 2, y, BRASS, 3)
    p.outline()
    b.blit(p)
    for y in range(13, gy - 13):                         # the halyard
        if y % 2 == 0:
            b.px(cx + 3, y, LINEN, 2)
    v = Buf(W, H)                                        # the vane: an arrow
    v.rect(cx, 7, cx + 1, 9, BRASS, 3)
    v.px(cx, 6, BRASS, 5)
    for x in range(cx - 8, cx + 10):
        v.px(x, 4, BRASS, 4 if x < cx + 4 else 5)
    for k in range(1, 4):                                # the head
        v.px(cx + 10 - k, 4 - k, BRASS, 5)
        v.px(cx + 10 - k, 4 + k, BRASS, 3)
    v.px(cx + 10, 4, BRASS, 5)
    for k in range(0, 3):                                # the fletching
        v.px(cx - 8 - k, 4 - k, BRASS, 4)
        v.px(cx - 8 - k, 4 + k, BRASS, 2)
        v.px(cx - 7 - k, 4 - k, BRASS, 4)
        v.px(cx - 7 - k, 4 + k, BRASS, 3)
    v.outline()
    b.blit(v)
    return b


def flag(k):
    """The muster flag, four frames of it in the wind: wine red, the brass vane arrow, a white hoist, a torn fly."""
    W, H = 34, 24
    b = Buf(W, H)
    L, hh = 26, 14
    for i in range(L):
        t = i / (L - 1.0)
        wave = math.sin(k * math.tau / 4.0 - i * 0.42) * (0.4 + 2.3 * t)
        y0 = 3 + wave + 1.2 * t
        lit = math.cos(k * math.tau / 4.0 - i * 0.42)
        for j in range(hh):
            if i >= L - 3 and ((j * 5 + i * 3) % 7 < 2 or (i == L - 1 and j % 3 == 1)):
                continue                                 # the fly is in rags
            s = 3
            if lit > 0.45:
                s = 4
            if lit < -0.5:
                s = 2
            if j == 0:
                s = min(5, s + 1)
            if j >= hh - 2:
                s = max(1, s - 1)
            r = RED
            if i < 3:
                r, s = LINEN, max(2, s)
            b.px(2 + i, y0 + j, r, s)
        # the arrow, across the field
        if 7 <= i <= 21:
            b.px(2 + i, y0 + 7, BRASS, 5 if lit > -0.2 else 4)
        if i in (19, 20):
            d = 21 - i
            b.px(2 + i, y0 + 7 - d, BRASS, 5)
            b.px(2 + i, y0 + 7 + d, BRASS, 3)
        if i in (7, 8, 9):
            b.px(2 + i, y0 + 6 - (9 - i) // 2, BRASS, 4)
            b.px(2 + i, y0 + 8 + (9 - i) // 2, BRASS, 3)
    b.outline()
    b.px(0, 4, BRASS, 3)                                 # the toggles on the halyard
    b.px(0, 15, BRASS, 3)
    return b


def rifle(buf, grip, ang, L=21, bayonet=True):
    """A long service rifle. grip: the hand at the wrist of the stock. Returns the muzzle."""
    a = math.radians(ang)
    dx, dy = math.cos(a), math.sin(a)
    px, py = -dy, dx
    if dx < -0.01:
        px, py = -px, -py
    gx, gy = grip
    for i in range(-7, 0):                               # the butt, widening
        w = 1 if i > -3 else 2
        for j in range(w + 1):
            buf.px(gx + dx * i + px * (j + (0 if i > -4 else 1)), gy + dy * i + py * (j + (0 if i > -4 else 1)), WOOD, 3 if j == 0 else 2)
    for i in range(0, L):
        buf.px(gx + dx * i, gy + dy * i, STEEL, 4 if i > 3 else 3)
        if i < L - 5:
            buf.px(gx + dx * i + px, gy + dy * i + py, WOOD, 3 if i % 6 else 2)
    buf.px(gx + dx * 2 + px * 2, gy + dy * 2 + py * 2, DARK, 2)       # the guard
    buf.px(gx + dx * (L - 6) + px, gy + dy * (L - 6) + py, BRASS, 4)  # the band
    if bayonet:
        for i in range(L, L + 5):
            buf.px(gx + dx * i + px, gy + dy * i + py, STEEL, 5)
    return (gx + dx * L, gy + dy * L)


KEPI = [".....dddddd....",
        "....dDDDDDDd...",
        "....dDDDDDDDd..",
        "....rrrrrrrbr..",
        "....ddddddddddd",
        ".....kkkkkkkkkk"]
RHEAD = ["..jjjjjj...",
         ".jjhhhhhj..",
         ".jhhjjjddd.",
         ".jhjjdddddd",
         ".jjjddkPddd",
         "..jjddddddd",
         "..jjjddddd.",
         "...jjdddd..",
         "....jddd..."]
RHD = {'h': (HAIR, 2), 'j': (HAIR, 1), 'd': (SKIN, 2), 'k': (INK, 0), 'P': (PORTAL, 5), 'D': (DARK, 4), 'r': (RED, 2),
       'b': (BRASS, 4)}
RKD = {'D': (DARK, 4), 'd': (DARK, 3), 'k': (DARK, 1), 'r': (RED, 3), 'b': (BRASS, 5)}


def rifleman(k):
    """One of the rank: a militiaman in a greatcoat and kepi, his face in shadow but for one rootglass eye.
    Frames: 0 at the port, 1 presenting, 2 aiming, 3 firing, 4 recovering."""
    W, H = 64, 48
    ox, g = 22, 43
    b = Buf(W, H)
    kneel = 0
    lean = [0, 1, 2, 0, 1][k]
    hip = (ox, g - 11 + kneel)
    sh = (hip[0] + lean, hip[1] - 8)
    hx0, hy0 = int(round(sh[0] - 5)), int(round(sh[1] - 10))
    grip = [(sh[0] + 2, sh[1] + 5), (sh[0] + 4, sh[1] + 3), (sh[0] + 4, sh[1] + 2), (sh[0] + 2, sh[1] + 1), (sh[0] + 3, sh[1] + 5)][k]
    ang = [-62.0, -24.0, 0.0, -9.0, 22.0][k]
    fore = 9
    a = math.radians(ang)
    fh = (grip[0] + math.cos(a) * fore, grip[1] + math.sin(a) * fore)
    # far leg, far arm (the one under the barrel)
    fl = Buf(W, H)
    leg(fl, (hip[0] - 1, hip[1] + 1), (ox - 4, g), dark=1)
    fl.outline()
    b.blit(fl)
    fa = Buf(W, H)
    arm(fa, (sh[0] + 1, sh[1] + 2), fh, dark=1)
    fa.outline()
    b.blit(fa)
    nl = Buf(W, H)
    leg(nl, (hip[0] + 1, hip[1] + 1), (ox + 4, g))
    nl.outline()
    b.blit(nl)
    ct = Buf(W, H)
    coat(ct, sh, hip, skB=1, skF=0, hem=6)
    # crossbelts and a cartridge box
    for i in range(0, 8):
        x, y = int(round(sh[0] - 3 + i * 0.8)), int(round(sh[1] + 1 + i))
        if ct.filled(x, y):
            ct.px(x, y, LINEN, 3 if i % 3 else 2)
    ct.rect(hip[0] - 4, hip[1] - 1, hip[0] - 2, hip[1] + 1, DARK, 3)
    ct.outline()
    b.blit(ct)
    hd = Buf(W, H)
    hd.stamp(hx0, hy0, RHEAD, RHD)
    hd.stamp(hx0 - 2, hy0 - 4, KEPI, RKD)
    hd.outline()
    b.blit(hd)
    # the rifle, and the near arm at its wrist
    rf = Buf(W, H)
    mz = rifle(rf, grip, ang)
    rf.outline()
    b.blit(rf)
    na = Buf(W, H)
    arm(na, (sh[0] - 1, sh[1] + 2), (grip[0] - 1, grip[1] + 1))
    na.outline()
    b.blit(na)
    if k == 3:
        dx, dy = math.cos(a), math.sin(a)
        for i in range(2, 9):
            b.px(mz[0] + dx * i, mz[1] + dy * i, EMBER, 5)
            if i < 6:
                b.px(mz[0] + dx * i - dy, mz[1] + dy * i + dx, EMBER, 4)
                b.px(mz[0] + dx * i + dy, mz[1] + dy * i - dx, EMBER, 4)
        for (u, v) in ((3, 3), (3, -3), (5, 2), (5, -2)):
            b.px(mz[0] + dx * u - dy * v, mz[1] + dy * u + dx * v, EMBER, 3)
        b.px(mz[0] + dx * 2, mz[1] + dy * 2, LINEN, 5)
        b.px(mz[0] + dx * 3, mz[1] + dy * 3, LINEN, 5)
    if k == 4:                                           # powder smoke at the muzzle
        for (u, v, s) in ((2, -2, 4), (4, -4, 3), (3, -6, 4), (6, -5, 3), (5, -8, 3)):
            b.px(mz[0] + u, mz[1] + v, STONE, s + 1)
    return b


PAL_RANK = build_palette({
    TOP: '#66705a', RED: '#8a4b47', LINEN: '#d6d2c0', DARK: '#3c3a44', PANTS: '#8f8a78', LEATHER: '#5f4a38',
    BRASS: '#c9a548', STEEL: '#a6b0bb', SKIN: '#93a59a', HAIR: '#4a5560', WOOD: '#7c5d3e', STONE: '#b9b7b0',
})


def rifleman_img(k):
    """The rank is an echo: what the Rootbed kept of the muster. Faint, and doubled."""
    from enemies import ghost
    im = rifleman(k).image(PAL_RANK)
    return ghost(im, -2, -1, 0.3)


def rifle_stack():
    """Three rifles piled, muzzles together."""
    W, H = 24, 32
    b = Buf(W, H)
    shadow(b, 12, H - 4, 8, 2)
    for (bx, a, dark) in ((5, -70.0, 1), (19, -110.0, 0), (12, -88.0, 0)):
        r = Buf(W, H)
        rifle(r, (bx, H - 10 if bx != 12 else H - 8), a, L=17, bayonet=False)
        if dark:
            for y in range(H):
                for x in range(W):
                    g = r.get(x, y)
                    if g:
                        r.px(x, y, g[0], max(1, g[1] - 1))
        r.outline()
        b.blit(r)
    b.px(12, 6, LINEN, 3)                                # the sling that holds the pile
    b.px(11, 7, LINEN, 4)
    b.px(13, 7, LINEN, 2)
    return b


def drum():
    """A field drum on its side rim, the sticks laid across the head."""
    W, H = 20, 20
    b = Buf(W, H)
    shadow(b, 10, H - 4, 8, 2)
    d = Buf(W, H)
    for y in range(6, H - 4):
        for x in range(3, 17):
            s = 4 if x < 6 else (3 if x < 12 else 2)
            d.px(x, y, RED, s)
    for k, y in enumerate(range(7, H - 5)):              # the cords, zigzag
        for x in range(3, 17):
            if (x + (y if (x // 4) % 2 else -y)) % 4 == 0:
                d.px(x, y, LINEN, 3)
    for x in range(3, 17):
        d.px(x, 6, BRASS, 4 if x < 12 else 3)
        d.px(x, H - 5, BRASS, 3 if x < 12 else 2)
    d.ellipse(9.5, 5, 7, 2.4, LINEN, 4)                  # the head
    for x in range(4, 9):
        d.px(x, 4, LINEN, 5)
    d.outline()
    b.blit(d)
    s = Buf(W, H)
    s.line(4, 2, 13, 6, WOOD, 4)
    s.line(15, 2, 7, 6, WOOD, 3)
    s.outline()
    b.blit(s)
    return b


def ammo_crate():
    """An open cartridge crate, the lid leaning on it."""
    W, H = 26, 22
    b = Buf(W, H)
    shadow(b, 12, H - 4, 11, 2)
    c = Buf(W, H)
    c.rect(3, 9, 19, H - 5, WOOD, 3)
    for x in range(3, 20):
        c.px(x, 9, WOOD, 4)
        c.px(x, H - 5, WOOD, 2)
    for y in range(9, H - 4):
        c.px(3, y, WOOD, 4)
        c.px(19, y, WOOD, 2)
        c.px(11, y, WOOD, 2)
    c.rect(4, 6, 18, 8, DARK, 2)                         # the dark inside
    for x in range(5, 18, 2):                            # rounds, standing in rows
        c.px(x, 7, BRASS, 5)
        c.px(x, 8, BRASS, 3)
    for x in range(6, 18, 2):
        c.px(x, 6, BRASS, 4)
    c.px(7, 13, RED, 3)                                  # the stencil
    c.px(8, 13, RED, 3)
    c.px(8, 14, RED, 3)
    c.px(14, 13, RED, 3)
    c.px(15, 14, RED, 3)
    c.outline()
    b.blit(c)
    l = Buf(W, H)                                        # the lid
    for i in range(0, 9):
        l.px(20 + i * 0.35, 8 + i, WOOD, 4)
        l.px(21 + i * 0.35, 8 + i, WOOD, 3)
        l.px(22 + i * 0.35, 8 + i, WOOD, 2)
    l.outline()
    b.blit(l)
    return b


def target():
    """A practice butt: a straw roundel on a trestle, shot ragged round the middle."""
    W, H = 26, 36
    b = Buf(W, H)
    shadow(b, 13, H - 4, 9, 2)
    t = Buf(W, H)
    t.line(6, H - 5, 11, 12, WOOD, 3)
    t.line(20, H - 5, 15, 12, WOOD, 2)
    t.line(13, H - 6, 13, 14, WOOD, 2)
    t.outline()
    b.blit(t)
    r = Buf(W, H)
    cx, cy = 12.5, 12.5
    for y in range(1, 25):
        for x in range(1, 25):
            d = math.hypot((x - cx) / 10.5, (y - cy) / 11.5)
            if d > 1.0:
                continue
            lit = -(x - cx) / 10.5 * 0.6 - (y - cy) / 11.5 * 0.8
            if d > 0.78:
                rp, s = STRAW, 3
            elif d > 0.52:
                rp, s = LINEN, 3
            elif d > 0.26:
                rp, s = RED, 3
            else:
                rp, s = LINEN, 4
            if lit > 0.45:
                s += 1
            if lit < -0.45:
                s -= 1
            r.px(x, y, rp, s)
    for (x, y) in ((12, 12), (14, 11), (11, 14), (15, 15), (9, 9), (17, 8), (13, 18)):
        r.px(x, y, DARK, 1)
    for (x, y) in ((6, 20), (19, 21), (4, 13)):          # straw coming out
        r.px(x, y, STRAW, 5)
    r.outline()
    b.blit(r)
    return b


def chalk(kind):
    """Lines limed on the parade ground, worn by boots. Flat on the ground."""
    rnd = random.Random(kind * 17 + 5)
    if kind == 0:                                        # a run of line, east to west
        b = Buf(48, 4)
        for x in range(48):
            if rnd.random() < 0.2 or (x // 6) % 5 == 3 and rnd.random() < 0.6:
                continue
            b.px(x, 1, LINEN, 3 if rnd.random() < 0.7 else 2)
            if rnd.random() < 0.45:
                b.px(x, 2, LINEN, 2 if rnd.random() < 0.7 else 3)
        return b
    if kind == 1:                                        # north to south
        b = Buf(4, 48)
        for y in range(48):
            if rnd.random() < 0.2 or (y // 6) % 5 == 3 and rnd.random() < 0.6:
                continue
            b.px(1, y, LINEN, 3 if rnd.random() < 0.7 else 2)
            if rnd.random() < 0.45:
                b.px(2, y, LINEN, 2 if rnd.random() < 0.7 else 3)
        return b
    if kind == 2:                                        # a marker where a soldier stood
        b = Buf(8, 6)
        for (x, y) in ((1, 1), (2, 2), (3, 3), (4, 2), (5, 1), (2, 4), (4, 4), (3, 2)):
            if rnd.random() < 0.85:
                b.px(x, y, LINEN, 2 if rnd.random() < 0.4 else 3)
        return b
    b = Buf(40, 22)                                      # the duelling ring: a quarter of it (mirrored four ways)
    for i in range(0, 200):
        a = math.pi + (math.pi / 2) * i / 199.0
        x, y = 39.5 + math.cos(a) * 38, 21.5 + math.sin(a) * 20
        if rnd.random() < 0.8:
            b.px(x, y, LINEN, 3 if rnd.random() < 0.6 else 2)
    return b


def smoke_puff(k):
    """One billow of powder smoke. Four shapes; the game heaps and drifts them."""
    rnd = random.Random(40 + k)
    W, H = 44, 34
    b = Buf(W, H)
    lobes = [(22, 20, 13, 9)]
    for i in range(5):
        a = i * 1.26 + k * 0.7
        lobes.append((22 + math.cos(a) * (9 + rnd.random() * 3), 18 + math.sin(a) * (5 + rnd.random() * 2) - 2, 7 + rnd.random() * 3, 5 + rnd.random() * 2.5))
    for y in range(H):
        for x in range(W):
            best = 9.0
            top = 0.0
            for (cx, cy, rx, ry) in lobes:
                d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2
                if d < best:
                    best = d
                    top = -(y - cy) / ry * 0.8 - (x - cx) / rx * 0.5
            if best > 1.0:
                continue
            s = 4
            if top > 0.35:
                s = 5
            if top < -0.3:
                s = 3
            if top < -0.75:
                s = 2
            b.px(x, y, STONE, s)
    return b


PAL_SMOKE = build_palette({STONE: '#c2beb6'})


def smoke_img(k):
    im = smoke_puff(k).image(PAL_SMOKE).copy()
    # soft-edged: the rim is thinner than the heart
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b_, a = px[x, y]
            if a == 0:
                continue
            edge = False
            for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                xx, yy = x + dx, y + dy
                if not (0 <= xx < im.width and 0 <= yy < im.height) or px[xx, yy][3] == 0:
                    edge = True
            px[x, y] = (r, g, b_, 150 if edge else 232)
    return im


def smoke_pot(k):
    """A tin smoke pot with a burning fuse. 0, 1: tumbling through the air; 2, 3: on the ground, pouring smoke."""
    W, H = 16, 18
    b = Buf(W, H)
    c = Buf(W, H)
    if k < 2:
        if k == 0:
            c.rect(5, 7, 10, 13, RUST, 3)
            for y in range(7, 14):
                c.px(5, y, RUST, 4)
                c.px(10, y, RUST, 2)
            c.rect(5, 9, 10, 9, BRASS, 3)
            c.px(8, 6, DARK, 3)
            c.px(9, 5, EMBER, 5)
            c.px(10, 4, EMBER, 4)
        else:
            c.rect(4, 8, 11, 12, RUST, 3)
            for x in range(4, 12):
                c.px(x, 8, RUST, 4)
                c.px(x, 12, RUST, 2)
            c.rect(9, 8, 9, 12, BRASS, 3)
            c.px(12, 10, DARK, 3)
            c.px(13, 9, EMBER, 5)
            c.px(14, 8, EMBER, 4)
        c.outline()
        b.blit(c)
        return b
    shadow(b, 8, H - 3, 5, 2)
    c.rect(5, 9, 10, H - 4, RUST, 3)
    for y in range(9, H - 3):
        c.px(5, y, RUST, 4)
        c.px(10, y, RUST, 2)
    c.rect(5, 11, 10, 11, BRASS, 3)
    c.rect(6, 8, 9, 8, DARK, 2)
    c.outline()
    b.blit(c)
    for (x, y, s) in (((7, 6, 5), (8, 4, 4), (6, 2, 4)) if k == 2 else ((8, 6, 5), (7, 4, 4), (9, 2, 4))):
        b.px(x, y, STONE, s)
        b.px(x + 1, y, STONE, s - 1)
    b.px(7 if k == 2 else 8, 7, EMBER, 5)
    return b


def remains():
    """What is left: her hat, lying where she knelt."""
    W, H = 28, 18
    b = Buf(W, H)
    shadow(b, 14, H - 4, 10, 2)
    hat_on_ground(b, 14, H - 4)
    # the scarf did not go with her either
    s = Buf(W, H)
    for i, (x, y) in enumerate(((20, H - 5), (21, H - 4), (22, H - 4), (23, H - 5), (24, H - 4), (25, H - 4))):
        s.px(x, y, LINEN, 4 if i % 2 else 3)
    s.outline()
    b.blit(s)
    return b


def frame_muster(anim, i):
    """The same captain once the muster is called: cracked with rootglass, and doubled, like her rank."""
    global TORN
    from enemies import ghost
    TORN = True
    try:
        b = frame(anim, i)
    finally:
        TORN = False
    if anim == 'roll' and 1 <= i <= 4:                   # the tucked ball: a seam round it
        cx, cy = OX + 1, G - 8
        a = math.radians((i - 1) * 115.0 - 30.0)
        for k in range(-4, 5):
            x, y = cx + math.cos(a + 2.6 + k * 0.1) * 6.3, cy + math.sin(a + 2.6 + k * 0.1) * 5.8
            g = b.get(int(round(x)), int(round(y)))
            if g and g[0] == TOP and k % 3 != 0:
                b.px(x, y, PORTAL, 5 if k % 2 else 4)
    return ghost(b.image(PAL), -2, -1, 0.3)


def build(pack):
    pack.ground = 'arena'
    pack.boss('captain', frame, ANIMS, FW, FH, (OX, G), pal=PAL)
    pack.boss('captain_muster', frame_muster, ANIMS, FW, FH, (OX, G))

    sb = sandbags(4, 3, 3)
    pack.prop('captain_sandbags', [sb, sandbags(4, 3, 8), sandbags(4, 2, 5)], (sb.w // 2, sb.h - 4), pal=PAL)
    sb2 = sandbags(2, 2, 11)
    pack.prop('captain_sandbags_end', [sb2, sandbags(2, 2, 12)], (sb2.w // 2, sb2.h - 4), pal=PAL)
    pack.prop('captain_tent', [tent(1), tent(2)], (32, 38), pal=PAL)
    pack.prop('captain_flagpole', flagpole(), (14, 94), pal=PAL)
    pack.prop('captain_flag', [flag(k) for k in range(4)], (1, 4), pal=PAL)
    pack.prop('captain_rifleman', [rifleman_img(k) for k in range(5)], (22, 43))
    pack.prop('captain_rifles', rifle_stack(), (12, 28), pal=PAL)
    pack.prop('captain_drum', drum(), (10, 16), pal=PAL)
    pack.prop('captain_ammo', ammo_crate(), (12, 18), pal=PAL)
    pack.prop('captain_target', target(), (13, 32), pal=PAL)
    pack.prop('captain_chalk_h', chalk(0), (24, 2), pal=PAL)
    pack.prop('captain_chalk_v', chalk(1), (2, 24), pal=PAL)
    pack.prop('captain_chalk_x', chalk(2), (4, 3), pal=PAL)
    pack.prop('captain_chalk_ring', chalk(3), (40, 22), pal=PAL)
    pack.prop('captain_smoke', [smoke_img(k) for k in range(4)], (22, 26))
    pack.prop('captain_pot', [smoke_pot(k) for k in range(4)], (8, 15), pal=PAL)
    pack.prop('captain_remains', remains(), (11, 14), pal=PAL)


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else None
    fr = [frame(a, k) for (a, n, f, l) in ANIMS for k in range(n)]
    for a in ('aim', 'aim_up', 'aim_dn'):
        print(a, MUZZLES[(a, 0)])
