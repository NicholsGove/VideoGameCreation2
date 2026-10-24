"""Echo, It Learned You (floor 15, the Still Water).

In the fight Echo wears the player's own body: the game draws it from the
player's character sheet, darkened, with a teal edge. What is drawn here is
everything that is Echo's own.

  bosses   echo                what is underneath the copy: a figure of black glass with
                               blade legs, a crest of shards and a cracked porcelain mask.
                               It shows whenever the copy slips: rising out of the water,
                               knocked open against a pillar, between two places, casting,
                               and coming apart at the end (64 x 64)
  props    echo_pillar_a..c    glass pillars (2 frames: whole, about to burst)
           echo_refl_a..c      the same pillars as the water shows them (flat)
           echo_rubble_a..b    a pillar after Echo has gone through it (flat)
           echo_litter_a..b    slivers lying in the water (flat)
           echo_shard          a sliver in flight, pointing right (2 frames)
           echo_shard_big      a heavier one (2 frames)
           echo_ripple         a footstep on still water (5 frames, flat)
           echo_ring           a wide ring: something stood up, or landed (6 frames, flat)
           echo_glint          a star of light on glass (4 frames)
           echo_burst          glass breaking (6 frames)
           echo_slash          the arc of a copied swing (4 frames)
           echo_mask           the porcelain under the copied face (front, side)
           echo_shade          the reflection loose under the surface (4 frames, flat)
           echo_mark           where the water shows a pillar that is not there (4 frames, flat)
           echo_still          the still point in the middle of the floor (flat)
           echo_still_broken   the same once the mirror is broken (flat)
           echo_gloom_a..c     the cave roof, as the water shows it (flat)
           echo_stal_a..c      stalagmites standing in the shallows
           echo_rock_a..b      wet rocks
           echo_remains        what is left of it
  tiles    echo_water_0..5     still water
           echo_stir_0..2      the same water once the mirror is broken
           echo_shore_*        the rock rim (n, s, e, w, ne, nw, se, sw)
           echo_floor_0..2     wet cave rock
"""
import math, random
import numpy as np
from PIL import Image, ImageDraw
from core import *
from enemies import ghost

GLASS = DARK             # the black glass Echo is made of
EDGE = PORTAL            # the rootglass edge on everything of the Still Water
MASK = BONE              # porcelain
WATER, DEEP = BLUE, DENIM
CRYS = GREEN             # the pillars: clearer glass
ROCK = STONE

PAL = build_palette({
    GLASS: '#2c3550',
    MASK: '#e8e3d4',
    WATER: '#35565f',
    DEEP: '#27414c',
    CRYS: '#3e8e8a',
    ROCK: '#5f6577',
    DIRT: '#4b5263',     # wet rock in shadow
    VOID: '#6a5a8c',
    GRASS: '#4f7f72',    # cave moss
})

FW, FH = 64, 64
OX, GY = 32, 56          # the ground point of the figure


# --------------------------------------------------------------- small tools

def put(b, mask, ramp, shade):
    b.ramp[mask] = ramp
    b.shade[mask] = max(0, min(5, int(shade)))


def poly(b, pts, ramp, shade):
    im = Image.new('L', (b.w, b.h), 0)
    ImageDraw.Draw(im).polygon([(float(x), float(y)) for x, y in pts], fill=255, outline=255)
    m = np.array(im) > 0
    put(b, m, ramp, shade)
    return m


def hsh(n, salt=0):
    n = (int(n) * 374761393 + salt * 668265263) & 0x7fffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff
    return (n ^ (n >> 16)) & 0xffff


def blade(b, p0, p1, w0, w1, ramp=GLASS, lit=4, dark=2):
    """A tapering shard from p0 (w0 wide) to p1 (w1 wide). The half that
    faces up and to the left catches the light."""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    L = math.hypot(dx, dy) or 1.0
    nx, ny = -dy / L, dx / L
    if nx + ny * 1.3 > 0:
        nx, ny = -nx, -ny
    a0 = (p0[0] + nx * w0 / 2.0, p0[1] + ny * w0 / 2.0)
    a1 = (p1[0] + nx * w1 / 2.0, p1[1] + ny * w1 / 2.0)
    c0 = (p0[0] - nx * w0 / 2.0, p0[1] - ny * w0 / 2.0)
    c1 = (p1[0] - nx * w1 / 2.0, p1[1] - ny * w1 / 2.0)
    b.line(p0[0], p0[1], p1[0], p1[1], ramp, dark)
    poly(b, [a0, a1, c1, c0], ramp, dark)
    poly(b, [a0, a1, p1, p0], ramp, lit)


def exterior(f):
    """The empty pixels that can be reached from the border of a filled mask."""
    h, w = f.shape
    ext = np.zeros_like(f)
    stack = [(x, 0) for x in range(w)] + [(x, h - 1) for x in range(w)] + [(0, y) for y in range(h)] + [(w - 1, y) for y in range(h)]
    while stack:
        x, y = stack.pop()
        if x < 0 or y < 0 or x >= w or y >= h or ext[y, x] or f[y, x]:
            continue
        ext[y, x] = True
        stack.extend(((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))
    return ext


def rim(b, ramps=(GLASS,), top=4, side=3):
    """The teal edge. Call after outline(): the outline itself turns to
    rootglass where the glass under it faces up or to the left, so the
    thing is black inside and lit along one side."""
    f = b.ramp != EMPTY
    ext = exterior(f)
    todo = []
    for y in range(b.h):
        for x in range(b.w):
            if not f[y, x] or b.shade[y, x] != 0:
                continue
            below = y + 1 < b.h and f[y + 1, x] and b.shade[y + 1, x] > 0 and b.ramp[y + 1, x] in ramps
            right = x + 1 < b.w and f[y, x + 1] and b.shade[y, x + 1] > 0 and b.ramp[y, x + 1] in ramps
            up_out = y == 0 or ext[y - 1, x]
            left_out = x == 0 or ext[y, x - 1]
            if below and up_out:
                todo.append((x, y, top))
            elif right and left_out:
                todo.append((x, y, side))
    for x, y, sh in todo:
        b.px(x, y, EDGE, sh)


def part(dst, src, edge=False, ramps=(GLASS,)):
    src.outline()
    if edge:
        rim(src, ramps)
    dst.blit(src)


# --------------------------------------------------------------- the figure under the copy

REST = {
    'hx': 0, 'hy': 0,            # hips
    'lean': 0, 'sq': 0,          # shoulders: forward lean, and how far they have sunk
    'hdx': 0, 'hdy': 0,          # head
    'armF': (2, 7, 3, 15),       # elbow and blade tip, from the shoulder (the near arm)
    'armB': (-2, 7, -2, 14),
    'legF': (4, 0, 1),           # foot dx from the hip, lift, knee push
    'legB': (-4, 0, -1),
    'crest': 0,                  # the crest flares
    'crack': 0,
    'mask': (0, 0, True),
    'frag': 0.0,                 # where the loose slivers are in their drift
    'fragn': 2,
    'eye': 5,
}


def pose(**kw):
    p = dict(REST)
    p.update(kw)
    return p


def mask_plate(b, hx, hy, dx=0, dy=0, eye=5):
    """Half a porcelain face: one dark socket with a light in it, one crack."""
    x, y = hx + 1 + dx, hy - 4 + dy
    rows = [".MMm.",
            "MMMMm",
            "MkkMm",
            "MekMm",
            "MMMcm",
            "MMcMm",
            ".MMm.",
            "..m.."]
    leg = {'M': (MASK, 5), 'm': (MASK, 3), 'k': (INK, 0), 'e': (EDGE, eye), 'c': (INK, 2)}
    if eye <= 0:
        leg['e'] = (INK, 0)
    b.stamp(x, y, rows, leg)


def spike(b, p0, p1, w, lit=3, dark=2):
    """A sliver with a flat root and a point."""
    blade(b, p0, p1, w, 1, lit=lit, dark=dark)


def figure(P, with_mask=True):
    """What is under the copy: wide shoulders over a narrow waist, arms and
    legs that are blades, a crest of slivers, half a porcelain face."""
    far = Buf(FW, FH)
    b = Buf(FW, FH)
    hip = (OX + P['hx'], GY - 14 + P['hy'])
    sh = (hip[0] + P['lean'], hip[1] - 11 + P['sq'])
    hd = (sh[0] + 1 + P['hdx'], sh[1] - 7 + P['hdy'])
    ground = GY - 1

    def leg(dst, spec, is_far):
        fdx, lift, knee = spec
        lg = Buf(FW, FH)
        top = (hip[0] + (-2 if is_far else 1), hip[1])
        foot = (hip[0] + fdx, ground - lift)
        kn = ((top[0] + foot[0]) / 2.0 + knee, (top[1] + foot[1]) / 2.0)
        lit, dark = (2, 1) if is_far else (3, 2)
        blade(lg, top, kn, 4, 3, lit=lit, dark=dark)
        blade(lg, kn, foot, 3, 1, lit=lit, dark=dark)
        if not is_far:
            lg.px(kn[0] - 1, kn[1] - 1, GLASS, 4)      # light on the knee
        part(dst, lg)

    def arm(dst, spec, is_far):
        ex, ey, hx_, hy_ = spec
        ar = Buf(FW, FH)
        s0 = (sh[0] + (-4 if is_far else 4), sh[1] + 1)
        el = (s0[0] + ex, s0[1] + ey)
        tip = (s0[0] + hx_, s0[1] + hy_)
        lit, dark = (2, 1) if is_far else (4, 2)
        blade(ar, s0, el, 4, 3, lit=3 if not is_far else 2, dark=dark)
        blade(ar, el, tip, 3, 1, lit=lit, dark=dark)
        part(dst, ar)

    # the far side first, darker and without the lit edge
    leg(far, P['legB'], True)
    arm(far, P['armB'], True)

    # loose slivers that drift behind the shoulders
    for k in range(P['fragn']):
        a = P['frag'] + k * 2.1
        fx = sh[0] - 11 - k * 2 + math.cos(a) * 1.4
        fy = sh[1] + 1 + k * 7 + math.sin(a) * 1.6
        fr = Buf(FW, FH)
        blade(fr, (fx, fy - 2), (fx + 1 - k % 2, fy + 2), 2, 1, lit=3, dark=2)
        part(b, fr)

    # torso: wide at the shoulders, a point at the waist
    to = Buf(FW, FH)
    L, R = sh[0] - 5, sh[0] + 5
    poly(to, [(L, sh[1]), (R, sh[1]), (R, sh[1] + 2), (hip[0] + 2, hip[1] + 1), (hip[0] - 2, hip[1] + 1), (L, sh[1] + 2)], GLASS, 2)
    poly(to, [(L, sh[1]), (sh[0], sh[1]), (hip[0] - 1, hip[1] + 1), (hip[0] - 2, hip[1] + 1), (L, sh[1] + 2)], GLASS, 3)
    to.line(L + 1, sh[1] + 1, hip[0] - 2, hip[1] - 2, GLASS, 4)      # one streak of light down the chest
    to.px(L + 1, sh[1] + 1, GLASS, 5)
    to.px(L + 2, sh[1] + 2, GLASS, 5)
    to.rect(sh[0], sh[1] - 2, sh[0] + 1, sh[1] - 1, GLASS, 1)        # the neck
    to.px(sh[0] + 2, sh[1] + 3, EDGE, 5)                             # the wrong thing in the chest
    to.px(sh[0] + 2, sh[1] + 4, EDGE, 3)
    c = P['crack']
    if c >= 1:
        for (x, y) in ((2, 5), (1, 6), (1, 7), (3, 2)):
            to.px(sh[0] + x, sh[1] + y, EDGE, 4)
    if c >= 2:
        for (x, y) in ((0, 8), (-1, 9), (-3, 3), (-2, 4), (4, 1)):
            to.px(sh[0] + x, sh[1] + y, EDGE, 4)
    if c >= 3:
        for (x, y) in ((-4, 1), (0, 10), (-1, 5), (2, 8)):
            to.px(sh[0] + x, sh[1] + y, EYEWHITE, 5)
    part(b, to)

    leg(b, P['legF'], False)

    # head: a cut stone, with a crest of three slivers swept back
    fl = P['crest']
    for (p0, p1, w) in (((hd[0] - 3, hd[1] + 1), (hd[0] - 10 - fl, hd[1] - 1 - fl), 3),
                        ((hd[0] - 2, hd[1] - 2), (hd[0] - 9 - fl, hd[1] - 8 - fl), 4),
                        ((hd[0] + 1, hd[1] - 4), (hd[0] - 2, hd[1] - 12 - fl), 3)):
        cr = Buf(FW, FH)
        spike(cr, p0, p1, w)
        part(b, cr)
    he = Buf(FW, FH)
    pts = [(-4, -2), (-1, -5), (3, -5), (5, -1), (5, 2), (2, 5), (-1, 5), (-4, 2)]
    poly(he, [(hd[0] + x, hd[1] + y) for x, y in pts], GLASS, 2)
    poly(he, [(hd[0] + x, hd[1] + y) for x, y in [(-4, -2), (-1, -5), (3, -5), (0, 0), (-4, 2)]], GLASS, 3)
    he.px(hd[0] - 2, hd[1] - 2, GLASS, 5)
    he.px(hd[0] - 1, hd[1] - 3, GLASS, 4)
    mdx, mdy, mvis = P['mask']
    if with_mask and mvis:
        mask_plate(he, hd[0], hd[1], mdx, mdy, P['eye'])
    else:
        # the bare face: a socket with the light still in it
        he.rect(hd[0] + 2, hd[1] - 2, hd[0] + 3, hd[1] - 1, INK, 0)
        he.px(hd[0] + 3, hd[1] - 1, EDGE, max(1, P['eye']))
    if c >= 2:
        he.px(hd[0] - 1, hd[1] + 1, EDGE, 4)
        he.px(hd[0] - 2, hd[1] + 2, EDGE, 4)
    part(b, he)

    arm(b, P['armF'], False)
    rim(b)
    far.blit(b)
    return far


# ---- breaking and mending

def explode(img, amt, seed, gone=0.0, grav=0.0, n=16, floor=None, center=None):
    """Break a picture into slivers and throw them outward. `gone` is the
    share of slivers that have already winked out."""
    a = np.array(img)
    ys, xs = np.nonzero(a[..., 3] > 0)
    out = np.zeros_like(a)
    if len(xs) == 0:
        return Image.fromarray(out, 'RGBA')
    rnd = random.Random(seed)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    seeds = [(rnd.uniform(x0, x1), rnd.uniform(y0, y1)) for _ in range(n)]
    order = [rnd.random() for _ in range(n)]
    push = [rnd.uniform(0.6, 1.4) for _ in range(n)]
    cx, cy = center if center else ((x0 + x1) / 2.0, (y0 + y1) / 2.0 + 3)
    sx = np.array([s[0] for s in seeds])
    sy = np.array([s[1] for s in seeds])
    d2 = (xs[:, None] - sx[None, :]) ** 2 + ((ys[:, None] - sy[None, :]) * 0.7) ** 2
    own = d2.argmin(1)
    H, W = a.shape[:2]
    for k in range(n):
        if order[k] < gone:
            continue
        vx, vy = seeds[k][0] - cx, seeds[k][1] - cy
        L = math.hypot(vx, vy) or 1.0
        ddx = int(round(vx / L * amt * 9 * push[k]))
        ddy = int(round(vy / L * amt * 7 * push[k] + grav * push[k]))
        sel = own == k
        px, py = xs[sel] + ddx, ys[sel] + ddy
        if floor is not None:
            over = py.max() - floor if len(py) else 0
            if over > 0:
                py = py - over
        ok = (px >= 0) & (px < W) & (py >= 0) & (py < H)
        out[py[ok], px[ok]] = a[ys[sel][ok], xs[sel][ok]]
    return Image.fromarray(out, 'RGBA').copy()


def sparkle(img, pts):
    img = img.copy()
    px = img.load()
    for (x, y, bright) in pts:
        x, y = int(round(x)), int(round(y))
        if 0 <= x < img.width and 0 <= y < img.height:
            px[x, y] = (240, 255, 250, 255) if bright else tuple(PAL[EDGE][4]) + (255,)
    return img


def water_ring(b, cx, cy, rx, ry, strong=True, gap=0):
    """A ring on the water round something standing in it."""
    n = int((rx + ry) * 4) + 8
    for q in range(n):
        a = math.tau * q / n
        if gap and (q // 2) % gap == 0:
            continue
        x, y = cx + math.cos(a) * rx, cy + math.sin(a) * ry
        lit = -math.cos(a) * 0.5 - math.sin(a) * 0.8
        b.px(x, y, WATER, (5 if lit > 0.2 else 4) if strong else 4)


# ---- the heap it leaves

def mask_down(b, x, y):
    """The mask lying face up where it fell."""
    rows = [".MMMMm.",
            "MMkkMMm",
            "MMekMcm",
            ".mMMcm."]
    b.stamp(x, y, rows, {'M': (MASK, 5), 'm': (MASK, 3), 'k': (INK, 0), 'e': (EDGE, 2), 'c': (INK, 2)})


def heap(b, cx, gy, mask_at=None, settle=1.0, mask_flat=False):
    """What is left: a low drift of slivers, some still standing in it."""
    ring = Buf(b.w, b.h)
    water_ring(ring, cx, gy, 18, 4, strong=False, gap=3)
    b.blit(ring)
    hp = Buf(b.w, b.h)
    # slivers standing and leaning in it: root, tip, width
    lay = [(-10, 0, -15, -5, 3), (-6, -1, -8, -9, 4), (-1, -1, 1, -12, 4), (4, -1, 9, -8, 4), (9, 0, 15, -4, 3),
           (-3, 0, -12, -2, 3), (2, 0, 11, -2, 3)]
    for k, (x0, y0, x1, y1, w) in enumerate(lay):
        s = Buf(b.w, b.h)
        blade(s, (cx + x0, gy + y0 - 1), (cx + x0 + (x1 - x0) * settle, gy - 1 + y1 * settle), w, 1, lit=3 if k % 2 else 4, dark=2)
        s.outline()
        hp.blit(s)
    base = Buf(b.w, b.h)
    base.ellipse(cx, gy - 1, 13, 2.6, GLASS, 2)
    base.ellipse(cx - 2, gy - 2, 8, 1.6, GLASS, 3)
    base.outline()
    base.blit(hp)
    hp = base
    rim(hp)
    b.blit(hp)
    for (x, y) in ((-18, 1), (17, 0), (-8, 3), (11, 3), (1, 3)):
        b.px(cx + x, gy + y, EDGE, 4)
        b.px(cx + x + 1, gy + y, GLASS, 2)
    if mask_at is not None:
        mk = Buf(b.w, b.h)
        if mask_flat:
            mask_down(mk, mask_at[0], mask_at[1])
        else:
            mask_plate(mk, mask_at[0], mask_at[1], eye=0)
        mk.outline()
        b.blit(mk)
    return b


def remains_buf():
    b = Buf(FW, FH)
    heap(b, OX, GY - 2, mask_at=(OX + 2, GY - 6), mask_flat=True)
    return b


# ---- the animations

ANIMS = [('idle', 4, 5, True), ('rise', 9, 10, False), ('shatter', 5, 16, False), ('form', 5, 16, False),
         ('stagger', 4, 6, True), ('cast', 6, 10, False), ('hit', 2, 9, False), ('death', 8, 7, False)]


def fig_img(P, **kw):
    return figure(P, **kw).image(PAL)


def frame(anim, i):
    if anim == 'idle':
        P = pose(sq=[0, 0, 1, 1][i], hdy=[0, 0, 0, 1][i], frag=i * 1.57,
                 armF=[(0, 6, 2, 12), (0, 6, 2, 12), (0, 6, 3, 12), (0, 6, 3, 12)][i], crest=[0, 0, 1, 0][i])
        return fig_img(P)

    if anim == 'rise':
        # it stands up out of the water: first a darkness with a light in it, then a head, then all of it
        out = Image.new('RGBA', (FW, FH), (0, 0, 0, 0))
        wl = GY - 1
        rb = Buf(FW, FH)
        if i == 0:
            rb.ellipse(OX, wl, 7, 2, GLASS, 1)
            rb.px(OX + 2, wl, EDGE, 5)
            water_ring(rb, OX, wl, 10, 3, strong=False, gap=2)
            return rb.image(PAL)
        sink = [0, 31, 25, 18, 11, 5, 1, 0, 0][i]
        P = pose(sq=[0, 3, 3, 3, 2, 2, 1, 0, 0][i], lean=[0, 3, 3, 3, 2, 2, 1, 0, 0][i], hdy=[0, 3, 3, 2, 2, 1, 1, 0, 0][i],
                 armF=[(0, 0, 0, 0), (1, 5, 1, 10), (1, 5, 1, 10), (1, 6, 2, 11), (2, 6, 2, 12), (2, 6, 3, 12), (3, 5, 5, 11), (1, 6, 3, 12), (0, 6, 2, 12)][i],
                 fragn=[0, 0, 0, 0, 0, 1, 2, 2, 2][i], frag=i * 0.9, crest=[0, -2, -2, -1, 0, 1, 2, 1, 0][i],
                 mask=(0, 0, i >= 6), eye=5)
        f = fig_img(P)
        if sink > 0:
            a = np.array(f)
            moved = np.zeros_like(a)
            moved[sink:, :] = a[:FH - sink, :]
            moved[wl + 1:, :] = 0
            f = Image.fromarray(moved, 'RGBA')
        rx = [0, 9, 11, 13, 14, 15, 16, 0, 0][i]
        if rx:
            water_ring(rb, OX, wl, rx, max(2, rx // 4), strong=i < 5, gap=0 if i < 4 else 2)
            if i < 6:
                water_ring(rb, OX, wl, rx - 5, max(1, (rx - 5) // 4), strong=True)
        out.alpha_composite(rb.image(PAL))
        out.alpha_composite(f)
        if 1 <= i <= 5:
            # water running off it
            out = sparkle(out, [(OX - 5 + k * 3, wl - 2 - (k * 7 + i * 3) % 6, k % 2 == 0) for k in range(4)])
        return out if i < 6 else out

    if anim in ('shatter', 'form'):
        k = i if anim == 'shatter' else 4 - i
        P = pose(sq=1, lean=-1 if anim == 'shatter' else 0, crest=2, crack=3, armF=(4, 4, 8, 6), armB=(-4, 4, -7, 7), fragn=0)
        base = fig_img(P)
        amt = [0.1, 0.35, 0.7, 1.05, 1.4][k]
        gone = [0.0, 0.0, 0.12, 0.4, 0.72][k]
        f = explode(base, amt, 7 if anim == 'shatter' else 23, gone=gone, n=18, center=(OX, GY - 20))
        pts = []
        rnd = random.Random(40 + k + (0 if anim == 'shatter' else 9))
        for q in range([2, 6, 9, 8, 5][k]):
            a = rnd.uniform(0, math.tau)
            r = rnd.uniform(4, 8 + amt * 9)
            pts.append((OX + math.cos(a) * r, GY - 20 + math.sin(a) * r * 0.9, q % 3 == 0))
        return sparkle(f, pts)

    if anim == 'stagger':
        # knocked open: on one knee, a hand in the water, the light showing through the cracks
        sway = [0, 1, 0, -1][i]
        P = pose(hy=5, hx=-1, sq=3, lean=5 + sway, hdx=1, hdy=3 + (1 if i in (1, 2) else 0),
                 legF=(6, 0, 2), legB=(-7, 0, -3), armF=(3, 5, 6, 11 - (0 if i < 2 else 0)), armB=(-3, 5, -5, 9),
                 crack=3, crest=-1, mask=(1, 1 + (i % 2), True), eye=[2, 4, 2, 5][i], fragn=0)
        b = figure(P)
        # slivers knocked loose, hanging in the air round it
        fr = Buf(FW, FH)
        for k in range(5):
            a = i * 0.8 + k * 1.3
            fx = OX + [-15, -10, 12, 16, 2][k] + math.cos(a) * 1.5
            fy = GY - [26, 34, 30, 18, 38][k] + math.sin(a) * 2
            one = Buf(FW, FH)
            blade(one, (fx, fy - 2 - k % 2), (fx + (2 if k % 2 else -2), fy + 3), 2, 1, lit=3, dark=2)
            one.outline()
            rim(one)
            fr.blit(one)
        b.blit(fr)
        wr = Buf(FW, FH)
        water_ring(wr, OX + 2, GY - 1, 13 + (i % 2), 3, strong=False, gap=2)
        wr.blit(b)
        return wr.image(PAL)

    if anim == 'cast':
        # arms out and back, the crest up, a fan of slivers lifting behind it
        up = [0, 1, 2, 3, 3, 3][i]
        P = pose(sq=[1, 0, -1, -1, -1, -1][i], lean=[1, 0, -1, -2, -2, -2][i], hdy=[1, 0, -1, -1, -1, -1][i],
                 armF=[(3, 5, 5, 10), (5, 3, 8, 4), (5, 0, 9, -3), (5, -2, 8, -7), (5, -2, 8, -7), (5, -2, 9, -6)][i],
                 armB=[(-3, 5, -4, 10), (-5, 3, -8, 5), (-6, 0, -9, -3), (-6, -2, -9, -7), (-6, -2, -9, -7), (-6, -2, -10, -6)][i],
                 crest=[0, 1, 2, 3, 3, 2][i], fragn=0, legF=(4, 0, 1), legB=(-4, 0, 0), eye=5)
        b = Buf(FW, FH)
        fan = Buf(FW, FH)
        if up >= 1:
            n = [0, 3, 5, 7][up]
            for k in range(n):
                t = (k + 0.5) / n
                a = math.pi * (1.08 + 0.84 * t)             # an arc over the head
                r0, r1 = 13 + up, 19 + up * 2 + (1 if (k + i) % 2 else 0)
                c0 = (OX + math.cos(a) * r0, GY - 27 + math.sin(a) * r0 * 0.9)
                c1 = (OX + math.cos(a) * r1, GY - 27 + math.sin(a) * r1 * 0.9)
                s = Buf(FW, FH)
                blade(s, c0, c1, 4, 1, lit=3, dark=2)
                s.outline()
                rim(s)
                fan.blit(s)
        b.blit(fan)
        b.blit(figure(P))
        im = b.image(PAL)
        if i >= 3:
            im = sparkle(im, [(OX + math.cos(math.pi * (1.1 + 0.2 * k)) * 26, GY - 27 + math.sin(math.pi * (1.1 + 0.2 * k)) * 24, (k + i) % 2 == 0) for k in range(5)])
        return im

    if anim == 'hit':
        P = pose(lean=[-3, -1][i], hdx=[-2, -1][i], hdy=[-1, 0][i], sq=[1, 0][i], crack=1,
                 armF=[(4, 3, 8, 3), (3, 5, 5, 10)][i], armB=[(-4, 4, -8, 5), (-3, 5, -4, 10)][i], crest=[2, 1][i], frag=i)
        return fig_img(P)

    if anim == 'death':
        if i <= 2:
            P = pose(lean=[-3, -2, -1][i], hdx=[-2, -2, -1][i], hdy=[-1, -1, 1][i], sq=[1, 1, 3][i], hy=[0, 1, 3][i],
                     crack=[1, 2, 3][i], crest=[2, 2, 1][i], fragn=[2, 1, 0][i], frag=i,
                     armF=[(4, 3, 8, 3), (5, 2, 9, 0), (4, 5, 7, 9)][i], armB=[(-4, 4, -8, 5), (-5, 2, -9, 1), (-4, 5, -6, 9)][i],
                     legF=[(3, 0, 1), (4, 0, 2), (5, 0, 3)][i], legB=[(-3, 0, 0), (-4, 0, -1), (-5, 0, -2)][i],
                     mask=[(0, 0, True), (1, 0, True), (0, 0, False)][i], eye=[5, 3, 1][i])
            im = fig_img(P)
            if i == 2:
                mk = Buf(FW, FH)
                mask_plate(mk, OX + 3, GY - 31, eye=0)
                mk.outline()
                im.alpha_composite(mk.image(PAL))
            return im
        if i <= 4:
            P = pose(sq=3, hy=3, crack=3, fragn=0, mask=(0, 0, False), eye=0, lean=-1, legF=(5, 0, 3), legB=(-5, 0, -2),
                     armF=(4, 5, 7, 9), armB=(-4, 5, -6, 9))
            f = explode(fig_img(P), [0.55, 1.0][i - 3], 5, gone=[0.0, 0.15][i - 3], grav=[4, 13][i - 3], n=20, floor=GY - 1, center=(OX, GY - 22))
            mk = Buf(FW, FH)
            mask_plate(mk, OX + [5, 3][i - 3], GY - [37, 30][i - 3], eye=0)
            mk.outline()
            f.alpha_composite(mk.image(PAL))
            return sparkle(f, [(OX - 12 + k * 5, GY - 30 + (k * 11 + i * 5) % 22, k % 2 == 0) for k in range(6)])
        b = Buf(FW, FH)
        settle = [0.55, 0.85, 1.0][i - 5]
        if i == 7:
            heap(b, OX, GY - 2, mask_at=(OX + 2, GY - 6), settle=settle, mask_flat=True)
        else:
            heap(b, OX, GY - 2, mask_at=(OX + [4, 3][i - 5], GY - 6 - [14, 5][i - 5]), settle=settle)
        im = b.image(PAL)
        if i == 5:
            im = sparkle(im, [(OX - 14 + k * 6, GY - 12 - (k * 5) % 9, k % 2 == 0) for k in range(5)])
        return im
    return Buf(FW, FH)


# --------------------------------------------------------------- pillars

def pillar_buf(kind, state=0):
    """A column of clear rootglass standing in the water. state 1: about to burst."""
    W, H = 32, 64
    b = Buf(W, H)
    cx, gy = 16, 58
    spec = [(46, 7, -2, [(-8, 20, 3, 1)]), (53, 6, 2, [(7, 26, 3, -1), (-7, 14, 2, 1)]), (39, 8, 1, [(8, 16, 3, -1)])][kind]
    hgt, hw, tip, twins = spec

    def column(buf, x, base, height, half, tip_dx, seed):
        top = base - height
        cap = max(4, half + 2)
        # three faces: lit, middle, dark
        xl, xm, xr = x - half, x - half + max(2, half * 2 // 3), x + half
        poly(buf, [(xl, base), (xl, top + cap), (xm, top + cap + 2), (xm, base + 1)], CRYS, 4)
        poly(buf, [(xm, base + 1), (xm, top + cap + 2), (xr - 1, top + cap), (xr - 1, base)], CRYS, 3)
        poly(buf, [(xr - 1, base), (xr - 1, top + cap), (xr, top + cap + 1), (xr, base - 1)], CRYS, 1)
        # the cut top: a point, off centre
        px_ = x + tip_dx
        poly(buf, [(xl, top + cap), (px_, top), (xm, top + cap + 2)], CRYS, 5)
        poly(buf, [(xm, top + cap + 2), (px_, top), (xr, top + cap + 1)], CRYS, 2)
        # what is inside: a darker core and one bright seam
        for y in range(top + cap + 4, base - 2):
            if hsh(y, seed) % 5 != 0:
                buf.px(xm + 1, y, CRYS, 2)
            if half >= 5 and hsh(y, seed + 3) % 3 != 0:
                buf.px(xm + 2, y, CRYS, 2)
        for y in range(top + cap + 3, base - 6, 1):
            if (y + seed) % 9 < 6:
                buf.px(xl + 1, y, EDGE, 5 if (y + seed) % 9 < 2 else 4)
        # sky caught in the lit face
        for (yy, ln) in ((top + cap + 6, 3), (top + cap + 14, 2)):
            if yy < base - 6:
                for q in range(ln):
                    buf.px(xl + 2 + (q % 2), yy + q, EYEWHITE, 5)
        # a flaw or two
        for q in range(2):
            fy = top + cap + 8 + hsh(seed, q) % max(4, height - cap - 16)
            buf.px(xm - 1, fy, CRYS, 5)
            buf.px(xm, fy + 1, CRYS, 5)

    for (dx, th, thw, tdx) in twins:
        t = Buf(W, H)
        column(t, cx + dx, gy - 1, th, thw, tdx, kind * 7 + dx)
        t.outline()
        b.blit(t)
    m = Buf(W, H)
    column(m, cx, gy, hgt, hw, tip, kind * 13 + 1)
    if state == 1:
        # cracks running up it, lit from inside
        rnd = random.Random(kind + 50)
        x, y = cx - 1, gy - 3
        while y > gy - hgt + 6:
            m.px(x, y, EYEWHITE, 5)
            if rnd.random() < 0.5:
                m.px(x + 1, y, EDGE, 5)
            x += rnd.choice((-1, 0, 0, 1))
            x = max(cx - hw + 1, min(cx + hw - 2, x))
            y -= 1
            if rnd.random() < 0.18:
                for q in range(1, 4):
                    m.px(x + q * rnd.choice((-1, 1)), y - q // 2, EYEWHITE, 5)
        for yy in range(gy - hgt + 8, gy - 2):
            for xx in range(cx - hw, cx + hw + 1):
                g = m.get(xx, yy)
                if g and g[0] == CRYS and g[1] <= 3:
                    m.px(xx, yy, CRYS, g[1] + 1)
    m.outline()
    b.blit(m)
    # where it meets the water
    wr = Buf(W, H)
    water_ring(wr, cx, gy + 1, hw + 5, 3, strong=True, gap=3)
    for (x, s) in ((-hw - 1, 4), (hw + 2, 2), (-2, 5), (3, 3)):
        wr.px(cx + x, gy + 1, CRYS, s)
    out = Buf(W, H)
    out.blit(wr)
    out.blit(b)
    return out


def reflection(buf, pal, alpha=0.46, wave=1, top_cut=6):
    """What the water shows of something standing in it: upside down,
    dimmer, bluer, and broken by a slow wave. The top row is the waterline."""
    im = buf.image(pal)
    a = np.array(im)
    ys = np.nonzero(a[..., 3].any(1))[0]
    y1 = ys.max() - top_cut
    a = a[:y1 + 1][::-1].copy()
    H, W = a.shape[:2]
    out = np.zeros((H, W, 4), np.uint8)
    wc = np.array(PAL[WATER][3], np.float32)
    for y in range(H):
        sh = int(round(math.sin(y * 0.55) * wave)) if y > 4 else 0
        row = np.roll(a[y], sh, 0)
        fade = max(0.0, 1.0 - y / float(H) * 0.75)
        rgb = row[:, :3].astype(np.float32) * 0.62 + wc * 0.38
        out[y, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
        al = row[:, 3].astype(np.float32) * alpha * fade
        if y % 5 == 4:
            al *= 0.55                                   # a ripple line across it
        out[y, :, 3] = al.astype(np.uint8)
    return Image.fromarray(out, 'RGBA')


def rubble(kind):
    """A pillar after Echo has gone through it: a stump of slivers in the water."""
    W, H = 44, 24
    b = Buf(W, H)
    cx, gy = 22, 15
    wr = Buf(W, H)
    water_ring(wr, cx, gy, 17, 5, strong=False, gap=2)
    b.blit(wr)
    rnd = random.Random(kind * 9 + 4)
    st = Buf(W, H)
    # the stump: a jagged ring
    for k in range(5):
        x = cx - 6 + k * 3
        h = rnd.randint(3, 8)
        s = Buf(W, H)
        blade(s, (x, gy + 1), (x + rnd.choice((-1, 0, 1)), gy - h), 4, 1, ramp=CRYS, lit=4, dark=2)
        s.outline()
        st.blit(s)
    b.blit(st)
    for k in range(9):
        a = rnd.uniform(0, math.tau)
        r = rnd.uniform(8, 18)
        x, y = cx + math.cos(a) * r, gy + math.sin(a) * r * 0.42
        s = Buf(W, H)
        blade(s, (x, y), (x + rnd.uniform(-4, 4), y + rnd.uniform(-1.5, 1.5)), 2, 1, ramp=CRYS, lit=5 if k % 3 == 0 else 4, dark=2)
        s.outline()
        b.blit(s)
    return b


def litter(kind):
    W, H = 24, 12
    b = Buf(W, H)
    rnd = random.Random(kind * 3 + 11)
    for k in range(4 + kind):
        x, y = rnd.uniform(4, 20), rnd.uniform(3, 9)
        s = Buf(W, H)
        blade(s, (x, y), (x + rnd.uniform(-4, 4), y + rnd.uniform(-1.5, 1.5)), 2, 1, ramp=GLASS if k % 2 else CRYS, lit=4, dark=2)
        s.outline()
        if k % 2:
            rim(s)
        b.blit(s)
    return b


# --------------------------------------------------------------- things in the air

def shard(big, fr):
    """A sliver in flight, pointing right: bright, so it can be seen over dark water."""
    W, H = (16, 9) if big else (12, 7)
    b = Buf(W, H)
    cy = H // 2
    if big:
        poly(b, [(1, cy), (6, cy - 2), (14, cy), (6, cy + 2)], EDGE, 3)
        poly(b, [(2, cy), (6, cy - 2), (14, cy)], EDGE, 5)
        b.hline(5, 13, cy, EYEWHITE, 5)
        b.px(3 + fr, cy + 1, GLASS, 3)
        b.px(8 - fr, cy - 1, EYEWHITE, 5)
    else:
        poly(b, [(1, cy), (5, cy - 1), (10, cy), (5, cy + 1)], EDGE, 3)
        b.hline(3, 8, cy - 1, EDGE, 5)
        b.hline(4, 10, cy, EYEWHITE, 5)
        b.px(2 + fr, cy, EDGE, 4)
    b.outline(ramp_override=GLASS)
    return b


def ripple(fr, n=5):
    S = 24
    b = Buf(S, S)
    c = S / 2.0 - 0.5
    f = fr / float(n)
    r = 2.0 + f * 8
    steps = int(r * 6) + 8
    for q in range(steps):
        a = math.tau * q / steps
        if fr >= 2 and (q * 7 + fr) % (7 - fr if fr < 5 else 2) == 0:
            continue
        x, y = c + math.cos(a) * r, c + math.sin(a) * r
        lit = -math.cos(a) * 0.5 - math.sin(a) * 0.8
        b.px(x, y, WATER, 5 if (lit > 0.1 and fr < 3) else 4)
    if fr == 0:
        b.px(c, c, EYEWHITE, 5)
    return b


def ring(fr, n=6):
    S = 84
    b = Buf(S, S)
    c = S / 2.0 - 0.5
    for k in range(2):
        f = fr / float(n) + k * 0.28
        if f > 1.05:
            continue
        r = 5 + f * 34
        steps = int(r * 5) + 8
        for q in range(steps):
            a = math.tau * q / steps
            gap = math.sin(a * 6 + k * 2.1 + fr * 0.7) * 0.5 + math.sin(a * 11 + k) * 0.5
            if gap < -0.75 + f * 1.1:
                continue
            x, y = c + math.cos(a) * r, c + math.sin(a) * r
            lit = -math.cos(a) * 0.5 - math.sin(a) * 0.8
            b.px(x, y, WATER, 5 if lit > 0.1 and f < 0.6 else 4)
            if lit < -0.3 and f < 0.5:
                b.px(x - math.cos(a), y - math.sin(a), DEEP, 1)
            if f < 0.3 and lit > 0.55 and q % 3 == 0:
                b.px(x, y, EYEWHITE, 5)
    return b


def glint(fr):
    S = 15
    b = Buf(S, S)
    c = 7
    ln = [2, 5, 7, 3][fr]
    for d in range(ln + 1):
        s = 5 if d < ln - 1 else 4
        for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            b.px(c + dx * d, c + dy * d, EYEWHITE if d < max(1, ln - 2) else EDGE, s)
    if fr in (1, 2):
        for (dx, dy) in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
            b.px(c + dx, c + dy, EDGE, 5)
            if fr == 2:
                b.px(c + dx * 2, c + dy * 2, EDGE, 4)
    return b


def burst(fr):
    """Glass breaking: slivers thrown out of one point."""
    S = 48
    b = Buf(S, S)
    c = 24
    rnd = random.Random(77)
    n = 13
    f = (fr + 1) / 6.0
    for k in range(n):
        a = math.tau * k / n + rnd.uniform(-0.2, 0.2)
        sp = rnd.uniform(0.6, 1.0)
        ln = rnd.uniform(3, 7) * (1.0 - f * 0.5)
        r0 = 2 + f * 19 * sp
        if fr >= 4 and k % 2 == 0:
            continue
        if fr >= 5 and k % 3 != 1:
            b.px(c + math.cos(a) * (r0 + 2), c + math.sin(a) * (r0 + 2) * 0.85 + f * f * 5, EDGE, 4)
            continue
        p0 = (c + math.cos(a) * r0, c + math.sin(a) * r0 * 0.85 + f * f * 5)
        p1 = (c + math.cos(a) * (r0 + ln), c + math.sin(a) * (r0 + ln) * 0.85 + f * f * 5)
        s = Buf(S, S)
        blade(s, p0, p1, 3 if fr < 3 else 2, 1, ramp=GLASS if k % 3 else CRYS, lit=3 if k % 3 else 4)
        s.outline()
        if k % 3:
            rim(s)
        b.blit(s)
    if fr == 0:
        for d in range(6):
            for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                b.px(c + dx * d, c + dy * d, EYEWHITE, 5)
        b.ellipse(c, c, 3, 3, EYEWHITE, 5)
    elif fr == 1:
        b.ellipse(c, c, 2, 2, EDGE, 5)
    return b


def slash(fr):
    """The arc of a swing that was copied: glass-thin, pointing right."""
    S = 48
    b = Buf(S, S)
    c = 24
    a0 = [-1.25, -0.9, -0.3, 0.35][fr]
    a1 = [-0.35, 0.55, 1.05, 1.25][fr]
    r_out, r_in = 21, [15, 13, 15, 18][fr]
    steps = 60
    for q in range(steps + 1):
        t = q / float(steps)
        a = a0 + (a1 - a0) * t
        w = math.sin(t * math.pi)
        ro = r_out
        ri = r_out - (r_out - r_in) * w
        for rr in np.arange(ri, ro + 0.5, 0.5):
            x, y = c + math.cos(a) * rr, c + math.sin(a) * rr
            edge = rr > ro - 1.2
            b.px(x, y, EYEWHITE if edge and fr < 3 else EDGE, 5 if (edge or fr == 1) else 4 if fr < 3 else 3)
    return b


def mask_prop(side):
    b = Buf(12, 12)
    if side:
        # in profile: the front of the face
        rows = ["..Mm",
                ".MMm",
                "MkMm",
                "MeMm",
                "MMcm",
                ".Mc.",
                "..m."]
        b.stamp(4, 2, rows, {'M': (MASK, 5), 'm': (MASK, 3), 'k': (INK, 0), 'e': (EDGE, 5), 'c': (INK, 2)})
    else:
        # from the front: the left half, broken off along a crack
        rows = [".MMMm..",
                "MMMMMm.",
                "MkkMMc.",
                "MeeMc..",
                "MMMMc..",
                ".MMMm..",
                "..MMm..",
                "...m..."]
        b.stamp(2, 2, rows, {'M': (MASK, 5), 'm': (MASK, 3), 'k': (INK, 0), 'e': (EDGE, 5), 'c': (INK, 2)})
    b.outline()
    return b


def shade(fr):
    """The reflection loose under the surface: a dark shape with two lights."""
    W, H = 40, 20
    b = Buf(W, H)
    cx, cy = 20, 10
    wob = [0, 1, 0, -1][fr]
    b.ellipse(cx, cy, 13 + wob, 5, DEEP, 1)
    b.ellipse(cx - 1, cy, 9 + wob, 3, GLASS, 1)
    for x in range(cx - 16, cx + 17, 2):
        if (x + fr) % 4 < 2:
            b.px(x, cy + (1 if x % 4 else -1), DEEP, 1)
    b.px(cx + 3, cy - 1, EDGE, 5)
    b.px(cx + 7, cy - 1, EDGE, 5)
    b.px(cx + 4, cy - 1, EDGE, 3)
    b.px(cx + 8, cy - 1, EDGE, 3)
    return b


def mark(fr):
    """Where the water shows a pillar that is not there: a ring to stand in."""
    S = 32
    b = Buf(S, S)
    c = S / 2.0 - 0.5
    r = 10
    steps = 56
    for q in range(steps):
        a = math.tau * q / steps
        if (q + fr * 2) % 8 >= 5:
            continue
        b.px(c + math.cos(a) * r, c + math.sin(a) * r, EDGE, 5 if (q + fr * 2) % 8 == 0 else 4)
    for (dx, dy) in ((0, -13), (13, 0), (0, 13), (-13, 0)):
        if fr % 2 == 0:
            b.px(c + dx, c + dy, EDGE, 4)
    return b


def still_point(broken=False):
    """The middle of the floor, where the mirror turns: a ring of old rootglass set in the rock under the water.
    Broken: the same ring once the mirror has gone, cracked across and dark."""
    S = 72
    b = Buf(S, S)
    c = S / 2.0 - 0.5
    rnd = random.Random(31)
    lost = set(rnd.sample(range(16), 6)) if broken else set()
    for y in range(S):
        for x in range(S):
            d = math.hypot(x - c, y - c)
            a = math.atan2(y - c, x - c)
            seg = int((a + math.pi) / math.tau * 16) % 16
            if d <= 33.5:
                b.px(x, y, DEEP, 3 if d > 27 else 2)
            if 27 <= d <= 30:
                if seg in lost:
                    b.px(x, y, DEEP, 1 if (x + y) % 3 else 2)
                else:
                    b.px(x, y, EDGE, (1 if seg % 2 else 2) if broken else (2 if seg % 2 else 3))
                if abs(((a + math.pi) / math.tau * 16) % 1.0 - 0.5) > 0.42:
                    b.px(x, y, DEEP, 1)
            if d <= 5.5:
                b.px(x, y, EDGE, (1 if d > 3 else 2) if broken else (3 if d > 3 else 4))
            if 13 <= d <= 14 and int((a + math.pi) / math.tau * 24) % 3 != 0:
                b.px(x, y, DEEP, 4 if not broken else 3)
    # two halves that do not quite meet
    for k in range(-26, 27):
        if abs(k) > 6:
            b.px(c + k, c - k * 0.12 + (1 if k > 0 else 0), DEEP, 1)
    if not broken:
        b.px(c - 1, c - 1, EYEWHITE, 5)
        return b
    # cracks from the middle to the rim, each with a hair of light left in it
    for k in range(5):
        a = k * 1.26 + 0.4
        x, y = c, c
        for q in range(30):
            a += rnd.uniform(-0.35, 0.35)
            x += math.cos(a)
            y += math.sin(a)
            if math.hypot(x - c, y - c) > 32:
                break
            b.px(x, y, INK, 1)
            if q % 5 == 2:
                b.px(x + 1, y, EDGE, 3)
            if q in (9, 17) and k % 2 == 0:
                bx, by, ba = x, y, a + (1.1 if k % 4 == 0 else -1.1)
                for w in range(6):
                    bx += math.cos(ba)
                    by += math.sin(ba)
                    b.px(bx, by, INK, 1)
    return b


def gloom(kind):
    """The cave roof as the water shows it: teeth of rock hanging down."""
    W, H = [(64, 30), (48, 26), (36, 20)][kind]
    b = Buf(W, H)
    rnd = random.Random(kind * 5 + 2)
    x = 2
    while x < W - 4:
        w = rnd.randint(4, 9)
        h = rnd.randint(H // 3, H - 3)
        poly(b, [(x, 0), (x + w, 0), (x + w * 0.5 + rnd.uniform(-1, 1), h)], DEEP, 2)
        x += w + rnd.randint(-1, 3)
    b.rect(0, 0, W - 1, 1, DEEP, 2)
    a = b.to_rgba(PAL)
    for y in range(H):
        f = 1.0 - y / float(H) * 0.6
        row = a[y, :, 3].astype(np.float32) * 0.7 * f
        if y % 4 == 3:
            row *= 0.5
        a[y, :, 3] = row.astype(np.uint8)
    return Image.fromarray(a, 'RGBA')


def stalagmite(kind):
    W, H = 28, 44
    b = Buf(W, H)
    gy = 38
    specs = [[(13, 30, 6)], [(10, 22, 5), (19, 14, 4)], [(8, 12, 4), (15, 26, 5), (22, 9, 3)]][kind]
    wr = Buf(W, H)
    xs = [s[0] for s in specs]
    water_ring(wr, (min(xs) + max(xs)) / 2.0, gy + 1, (max(xs) - min(xs)) / 2.0 + 9, 3, strong=True, gap=3)
    b.blit(wr)
    for k, (x, h, hw) in enumerate(specs):
        s = Buf(W, H)
        # a spire with a shoulder a third of the way up, not a cone
        sy = gy - h * 0.38
        sw = hw * 0.62
        outline_pts = [(x - hw, gy), (x - sw - 1, sy), (x - sw + 1, sy - 2), (x - 1, gy - h), (x + sw - 1, sy - 3), (x + sw, sy + 1), (x + hw, gy)]
        poly(s, outline_pts, ROCK, 2)
        poly(s, [(x - hw, gy), (x - sw - 1, sy), (x - sw + 1, sy - 2), (x - 1, gy - h), (x - 1, gy)], ROCK, 3)
        poly(s, [(x - hw, gy), (x - sw - 1, sy), (x - sw + 1, sy - 2), (x - 1, gy - h), (x - sw + 2, sy), (x - hw + 3, gy)], ROCK, 4)
        s.ellipse(x, gy, hw, 1.5, ROCK, 2)
        # mineral bands: darker rings where the water has stood
        for yy in range(int(gy - h + 5), gy, 6):
            for xx in range(x - hw, x + hw + 1):
                g_ = s.get(xx, yy)
                if g_ and (xx + yy + k) % 4:
                    s.px(xx, yy, ROCK, max(1, g_[1] - 1))
        # a wet light down the lit side, and a bead of rootglass at the tip
        for yy in range(int(gy - h + 4), int(sy - 3), 3):
            s.px(x - 2, yy, ROCK, 5)
        s.px(x - 1, gy - h + 1, EDGE, 4)
        s.px(x - 1, gy - h + 2, EDGE, 2)
        s.px(x - hw + 2, gy - 2, GRASS, 2)
        s.px(x - hw + 3, gy - 1, GRASS, 3)
        s.outline()
        b.blit(s)
    return b


def rock(kind):
    W, H = 28, 20
    b = Buf(W, H)
    gy = 15
    wr = Buf(W, H)
    water_ring(wr, 14, gy + 1, 12, 3, strong=True, gap=3)
    b.blit(wr)
    s = Buf(W, H)
    if kind == 0:
        pts = [(4, gy), (6, gy - 6), (12, gy - 9), (19, gy - 7), (23, gy - 2), (22, gy)]
        poly(s, pts, ROCK, 2)
        poly(s, [(4, gy), (6, gy - 6), (12, gy - 9), (14, gy - 4), (10, gy)], ROCK, 3)
        poly(s, [(6, gy - 6), (12, gy - 9), (13, gy - 6), (8, gy - 4)], ROCK, 4)
    else:
        pts = [(6, gy), (7, gy - 4), (13, gy - 6), (20, gy - 4), (21, gy)]
        poly(s, pts, ROCK, 2)
        poly(s, [(6, gy), (7, gy - 4), (13, gy - 6), (13, gy)], ROCK, 3)
        poly(s, [(7, gy - 4), (13, gy - 6), (12, gy - 3)], ROCK, 4)
    s.px(15, gy - 3, EDGE, 4)
    s.px(16, gy - 2, EDGE, 3)
    s.outline()
    b.blit(s)
    return b


# --------------------------------------------------------------- the floor

def water_tile(v, stirred=False):
    b = Buf(16, 16)
    b.rect(0, 0, 15, 15, WATER, 3)
    rnd = random.Random(v * 17 + (900 if stirred else 3))
    if stirred:
        # the mirror is broken: short creases that do not line up
        for k in range(2):
            y = [4, 11][k] + rnd.randint(-1, 1)
            x = rnd.randint(1, 8)
            ln = rnd.randint(3, 5)
            for q in range(ln):
                b.px(x + q, y + (1 if q in (0, ln - 1) else 0), WATER, 4)
            for q in range(ln - 2):
                b.px(x + q + 1, y + 1, WATER, 2)
        return b
    if v == 1:
        # a long calm glint
        b.hline(4, 9, 6, WATER, 4)
        b.hline(6, 8, 7, WATER, 4)
    elif v == 2:
        b.hline(9, 12, 11, WATER, 4)
        b.px(2, 3, WATER, 4)
        b.px(3, 3, WATER, 4)
    elif v == 3:
        # depth: a darker patch
        for (x, y, w) in ((4, 7, 6), (2, 8, 10), (1, 9, 12), (3, 10, 9), (6, 11, 5)):
            b.hline(x, x + w - 1, y, WATER, 2)
    elif v == 4:
        b.hline(11, 12, 4, WATER, 4)
        b.hline(3, 5, 12, WATER, 4)
    elif v == 5:
        for (x, y, w) in ((8, 3, 5), (6, 4, 8), (7, 5, 6)):
            b.hline(x, x + w - 1, y, WATER, 2)
        b.px(4, 10, WATER, 4)
    return b


def floor_tile(v):
    b = Buf(16, 16)
    b.rect(0, 0, 15, 15, ROCK, 2)
    rnd = random.Random(v * 31 + 5)
    for k in range(5 + v):
        x, y = rnd.randint(0, 15), rnd.randint(0, 15)
        b.px(x, y, ROCK, 1)
        b.px((x + 1) % 16, y, ROCK, 1)
    for k in range(3):
        x, y = rnd.randint(1, 13), rnd.randint(1, 13)
        b.px(x, y, ROCK, 3)
        b.px(x + 1, y, ROCK, 3)
    if v == 2:
        # a crack
        x, y = 3, 2
        for q in range(9):
            b.px(x, y, DIRT, 0)
            x += rnd.choice((0, 1, 1))
            y += 1
    return b


def shore_tile(side):
    """Rock rim meeting the water. `side` names where the rock is: n, s, e, w, or a corner."""
    b = Buf(16, 16)
    rock_t = floor_tile(0)
    wat = water_tile(0)

    def is_rock(x, y):
        wob = [0, 1, 1, 0, -1, 0, 1, 0, 0, -1, -1, 0, 1, 1, 0, 0]
        n = 6 + wob[x]
        w = 6 + wob[y]
        if side == 'n':
            return y < n
        if side == 's':
            return y > 15 - n
        if side == 'w':
            return x < w
        if side == 'e':
            return x > 15 - w
        cx = 0 if 'w' in side else 15
        cy = 0 if 'n' in side else 15
        return math.hypot(x - cx, y - cy) < 21.5 - 15 + 6 + wob[(x + y) % 16] if False else (
            (y < n if 'n' in side else y > 15 - n) or (x < w if 'w' in side else x > 15 - w))

    for y in range(16):
        for x in range(16):
            if is_rock(x, y):
                g = rock_t.get(x, y)
            else:
                g = wat.get(x, y)
            b.px(x, y, g[0], g[1])
    # the wet line: dark where the rock overhangs the water (below and right of rock), light where water laps it
    for y in range(16):
        for x in range(16):
            if is_rock(x, y):
                continue
            up = y > 0 and is_rock(x, y - 1)
            left = x > 0 and is_rock(x - 1, y)
            down = y < 15 and is_rock(x, y + 1)
            right = x < 15 and is_rock(x + 1, y)
            if up or left:
                b.px(x, y, DEEP, 1)
            elif down or right:
                b.px(x, y, WATER, 4)
    for y in range(16):
        for x in range(16):
            if not is_rock(x, y):
                continue
            edge = (y < 15 and not is_rock(x, y + 1)) or (x < 15 and not is_rock(x + 1, y))
            edge2 = (y > 0 and not is_rock(x, y - 1)) or (x > 0 and not is_rock(x - 1, y))
            if edge:
                b.px(x, y, ROCK, 1)
            elif edge2:
                b.px(x, y, ROCK, 3)
    return b


# --------------------------------------------------------------- the pack

def build(pack):
    pack.ground = 'hollow'
    pack.boss('echo', frame, ANIMS, FW, FH, (OX, GY), cols=10)
    for k, n in enumerate('abc'):
        frames = [pillar_buf(k, 0), pillar_buf(k, 1)]
        pack.prop('echo_pillar_' + n, frames, (16, 59), pal=PAL)
        pack.prop('echo_refl_' + n, reflection(frames[0], PAL), (16, 0))
    for k, n in enumerate('ab'):
        pack.prop('echo_rubble_' + n, rubble(k), (22, 15), pal=PAL)
        pack.prop('echo_litter_' + n, litter(k), (12, 6), pal=PAL)
    pack.prop('echo_shard', [shard(False, i) for i in range(2)], (6, 3), pal=PAL)
    pack.prop('echo_shard_big', [shard(True, i) for i in range(2)], (8, 4), pal=PAL)
    pack.prop('echo_ripple', [ripple(i) for i in range(5)], (12, 12), pal=PAL)
    pack.prop('echo_ring', [ring(i) for i in range(6)], (42, 42), pal=PAL)
    pack.prop('echo_glint', [glint(i) for i in range(4)], (7, 7), pal=PAL)
    pack.prop('echo_burst', [burst(i) for i in range(6)], (24, 24), pal=PAL)
    pack.prop('echo_slash', [slash(i) for i in range(4)], (24, 24), pal=PAL)
    pack.prop('echo_mask', [mask_prop(False), mask_prop(True)], (6, 6), pal=PAL)
    pack.prop('echo_shade', [shade(i) for i in range(4)], (20, 10), pal=PAL)
    pack.prop('echo_mark', [mark(i) for i in range(4)], (16, 16), pal=PAL)
    pack.prop('echo_still', still_point(), (36, 36), pal=PAL)
    pack.prop('echo_still_broken', still_point(True), (36, 36), pal=PAL)
    for k, n in enumerate('abc'):
        g = gloom(k)
        pack.prop('echo_gloom_' + n, g, (g.width // 2, 0))
        pack.prop('echo_stal_' + n, stalagmite(k), (14, 39), pal=PAL)
    for k, n in enumerate('ab'):
        pack.prop('echo_rock_' + n, rock(k), (14, 16), pal=PAL)
    pack.prop('echo_remains', remains_buf(), (OX, GY), pal=PAL)
    for v in range(6):
        pack.tile('echo_water_%d' % v, water_tile(v), pal=PAL)
    for v in range(3):
        pack.tile('echo_stir_%d' % v, water_tile(v, True), pal=PAL)
        pack.tile('echo_floor_%d' % v, floor_tile(v), pal=PAL)
    for s in ('n', 's', 'e', 'w', 'ne', 'nw', 'se', 'sw'):
        pack.tile('echo_shore_' + s, shore_tile(s), pal=PAL)
