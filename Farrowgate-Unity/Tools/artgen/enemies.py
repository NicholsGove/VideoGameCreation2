"""Enemies. Each family has its own skeleton and silhouette:
the Husk is a hunched, long-armed person regrown wrong; the Spitter is a
swollen sac on short legs; the Burrow Hog is a low six-legged boar.
All face right; the game mirrors them."""
import math, os, json
from core import *
from character import Skel
from PIL import Image

limb_px = lambda pts, w: Skel._limb(None, pts, w, 0)


def limb(buf, pts, w, ramp, dark=0, hi=True):
    for (x, y, t, u) in limb_px(pts, w):
        if w >= 3:
            s = [4, 3, 2][min(u, 2)]
        elif w == 2:
            s = [4, 3][u]
        else:
            s = 3
        buf.px(x, y, ramp, s - dark)


def ghost(img, dx, dy, alpha):
    """The afterimage: a faint copy that did not line up."""
    g = img.copy()
    a = g.split()[3].point(lambda v: int(v * alpha))
    g.putalpha(a)
    out = Image.new('RGBA', img.size, (0, 0, 0, 0))
    out.alpha_composite(g, (max(0, dx), max(0, dy)), (max(0, -dx), max(0, -dy)))
    out.alpha_composite(img)
    return out


# =============================================================== husk

HW, HH = 40, 44
HUSK_HEAD = ["..3333333..",
             ".344444333.",
             "3444443333.",
             "34kk433333.",
             "34kP4333332",
             "333333332..",
             ".3333kkk2..",
             ".332kkkkk2.",
             "..22ckck22.",
             "...2222222."]
HUSK_LEG = {'2': (SKIN, 2), '3': (SKIN, 3), '4': (SKIN, 4), 'k': (INK, 0), 'P': (PORTAL, 5), 'c': (BONE, 4)}


def husk_frame(anim, i, elite=False):
    b = Buf(HW, HH)
    ground = HH - 4
    hip = [15, 28]
    lean = 5
    arm_reach = 0
    head_dy = 0
    jaw = 0
    step = 0
    lift_f = lift_b = 0
    fall = 0
    if anim == 'idle':
        head_dy = [0, 1][i]
        arm_reach = [0, 1][i]
    elif anim == 'walk':
        ph = i / 6.0 * math.tau
        step = int(round(math.sin(ph) * 4))
        lift_f = max(0, int(round(math.cos(ph) * 2)))
        lift_b = max(0, int(round(-math.cos(ph) * 2)))
        hip[1] += [0, 1, 0, 0, 1, 0][i]
        head_dy = [0, 1, 1, 0, 1, 1][i]
        arm_reach = [0, 1, 2, 1, 0, -1][i]
    elif anim == 'attack':
        lean = [3, 2, 8, 6][i]
        arm_reach = [-3, -5, 7, 4][i]
        jaw = [1, 2, 2, 0][i]
        hip[0] += [0, -1, 2, 1][i]
    elif anim == 'hit':
        lean = 1
        head_dy = -1
        arm_reach = -3
    elif anim == 'death':
        lean = [1, 6, 11, 12][i]
        fall = [0, 5, 12, 15][i]
        arm_reach = [-2, 2, 5, 5][i]
        hip[1] += [0, 3, 6, 7][i]
    sh = [hip[0] + lean, hip[1] - 11 + fall]
    if sh[1] > ground - 3:
        sh[1] = ground - 3
    # back leg, back arm (far side, darker)
    far = Buf(HW, HH)
    bf = [hip[0] - 3 - step, ground - lift_b]
    limb(far, [(hip[0] - 1, hip[1]), (hip[0] - 1 - step * 0.4, (hip[1] + ground) / 2 + 1), bf], 3, PANTS, dark=1)
    far.rect(bf[0] - 1, bf[1], bf[0] + 2, bf[1] + 1, SKIN, 2)
    limb(far, [(sh[0] - 1, sh[1] + 1), (sh[0], sh[1] + 5), (sh[0] + 2 + arm_reach * 0.4, sh[1] + 8)], 2, SKIN, dark=1)
    far.outline()
    b.blit(far)
    # root tendrils growing out of the back
    roots = Buf(HW, HH)
    for k, (dx, dy) in enumerate(((-6, -5), (-8, -1), (-5, 3))):
        ex, ey = sh[0] + dx - (2 if elite else 0), sh[1] + dy - (3 if elite and k == 0 else 0)
        limb(roots, [(sh[0] - 2, sh[1] + 2 + k * 2), ((sh[0] + ex) / 2 - 1, (sh[1] + ey) / 2 - 2), (ex, ey)], 1, BONE)
        roots.px(ex, ey, PORTAL, 5)
    if elite:
        # rootglass shards
        for (dx, dy, hgt) in ((-4, -6, 5), (-1, -8, 7), (2, -7, 4)):
            for t in range(hgt):
                roots.px(sh[0] + dx, sh[1] + dy - t + 4, PORTAL, 5 if t > hgt - 3 else 3)
                roots.px(sh[0] + dx + 1, sh[1] + dy - t + 5, PORTAL, 2)
    roots.outline(ramp_override=INK)
    b.blit(roots)
    # front leg
    leg = Buf(HW, HH)
    ff = [hip[0] + 2 + step, ground - lift_f]
    limb(leg, [(hip[0] + 1, hip[1]), (hip[0] + 3 + step * 0.5, (hip[1] + ground) / 2), ff], 3, PANTS)
    leg.rect(ff[0] - 1, ff[1], ff[0] + 3, ff[1] + 1, SKIN, 3)
    # ragged trouser ends
    leg.px(ff[0] - 1, ff[1] - 2, SKIN, 3)
    leg.outline()
    b.blit(leg)
    # torso: a ragged shirt hanging off a bent spine
    tor = Buf(HW, HH)
    limb(tor, [(hip[0], hip[1]), ((hip[0] + sh[0]) / 2 - 1, (hip[1] + sh[1]) / 2), (sh[0], sh[1])], 7, TOP)
    for (x, y, t, u) in limb_px([(hip[0], hip[1]), ((hip[0] + sh[0]) / 2 - 1, (hip[1] + sh[1]) / 2), (sh[0], sh[1])], 7):
        s = [4, 4, 3, 3, 3, 2, 2][min(u, 6)]
        tor.px(x, y, TOP, s)
        if t < 0.35 and u in (3, 4, 5):
            tor.px(x, y, INK, 1)                    # torn open at the ribs
            if int(t * 20) % 2 == 0:
                tor.px(x, y, BONE, 3)
        if (x * 5 + y * 3) % 13 == 0 and t > 0.4:
            tor.px(x, y, TOP, 1)                    # stains
    # torn hem
    for x in range(hip[0] - 4, hip[0] + 4):
        if x % 2 == 0:
            tor.px(x, hip[1] + 1, TOP, 2)
    tor.outline()
    b.blit(tor)
    # head
    hd = Buf(HW, HH)
    hx, hy = sh[0] - 1, sh[1] - 9 + head_dy
    hd.stamp(hx, hy, HUSK_HEAD, HUSK_LEG)
    for j in range(jaw):
        hd.rect(hx + 3, hy + 9 + j, hx + 8, hy + 9 + j, SKIN, 2)
        hd.px(hx + 5, hy + 8 + j, INK, 0)
        hd.px(hx + 6, hy + 8 + j, INK, 0)
    # thin hair
    for (dx, dy) in ((1, -1), (2, -1), (0, 0), (0, 1), (4, -1)):
        hd.px(hx + dx, hy + dy, DARK, 2)
    if elite:
        # the twin: a second, smaller head budding from the shoulder
        hd.rect(hx - 5, hy + 4, hx - 1, hy + 8, SKIN, 3)
        hd.rect(hx - 4, hy + 3, hx - 2, hy + 3, SKIN, 4)
        hd.px(hx - 3, hy + 6, INK, 0)
        hd.px(hx - 2, hy + 6, PORTAL, 5)
        hd.rect(hx - 3, hy + 8, hx - 2, hy + 8, INK, 0)
    hd.outline()
    b.blit(hd)
    # front arm: long, reaching, clawed
    arm = Buf(HW, HH)
    hand = (sh[0] + 6 + arm_reach, sh[1] + 9 - max(0, arm_reach) * 0.6 + (2 if anim == 'death' else 0))
    limb(arm, [(sh[0] + 1, sh[1] + 1), (sh[0] + 4 + arm_reach * 0.5, sh[1] + 6), hand], 2, SKIN)
    hx2, hy2 = int(round(hand[0])), int(round(hand[1]))
    arm.px(hx2 + 2, hy2 + 1, BONE, 4)
    arm.px(hx2 + 2, hy2 - 1, BONE, 4)
    arm.px(hx2 + 1, hy2 + 2, BONE, 3)
    arm.outline()
    b.blit(arm)
    if anim == 'death' and i == 3:
        # roots take the body back
        for x in range(8, 32, 3):
            b.px(x, ground + 1, BONE, 3)
            b.px(x + 1, ground, PORTAL, 4)
    return b


# =============================================================== spitter

SW, SH = 40, 44


def spitter_frame(anim, i):
    b = Buf(SW, SH)
    ground = SH - 4
    cx, cy = 17, 25
    rx, ry = 10.0, 10.0
    head_dx = head_dy = 0
    mouth = 1
    bob = 0
    step = 0
    burst = 0
    if anim == 'idle':
        rx += [0, 0.6, 1.0, 0.6][i]
        ry += [0, 0.3, 0.6, 0.3][i]
    elif anim == 'walk':
        step = [2, 0, -2, 0][i]
        bob = [0, 1, 0, 1][i]
        rx += [0, 0.5, 0, 0.5][i]
    elif anim == 'attack':
        rx += [1.5, 2.5, -1.0, 0][i]
        ry += [1.0, 2.0, -1.0, 0][i]
        head_dx = [-1, -2, 2, 1][i]
        head_dy = [-1, -2, 1, 0][i]
        mouth = [1, 2, 3, 2][i]
    elif anim == 'hit':
        rx -= 1
        head_dx = -2
    elif anim == 'death':
        burst = i + 1
        rx += [2, 3, 0, 0][i]
        ry += [1, -2, -6, -8][i]
        cy += [0, 2, 6, 8][i]
    cy += bob
    # legs: short and thick
    legs = Buf(SW, SH)
    for k, lx in enumerate((cx - 5 + step, cx + 3 - step)):
        legs.rect(lx, ground - 5, lx + 3, ground - 1, SKIN, 2 if k == 0 else 3)
        legs.rect(lx - 1, ground, lx + 4, ground + 1, SKIN, 2)
        legs.px(lx, ground - 5, SKIN, 4)
    legs.outline()
    b.blit(legs)
    if burst >= 3:
        # a spreading puddle
        pud = Buf(SW, SH)
        pud.ellipse(cx, ground, 12 + burst, 2.5, GREEN, 3)
        pud.ellipse(cx - 2, ground - 1, 6, 1.2, GREEN, 5)
        pud.outline()
        b.blit(pud)
    # the sac
    sac = Buf(SW, SH)
    sac.ellipse(cx, cy, rx, ry, GREEN, 3)
    for y in range(SH):
        for x in range(SW):
            if not sac.filled(x, y):
                continue
            dx, dy = (x - cx) / rx, (y - cy) / ry
            d2 = (dx + 0.35) ** 2 + (dy + 0.4) ** 2
            s = 3
            if d2 < 0.12:
                s = 5
            elif d2 < 0.45:
                s = 4
            elif dx > 0.45 or dy > 0.55:
                s = 2
            if dx > 0.75 or dy > 0.8:
                s = 1
            sac.px(x, y, GREEN, s)
            # skin stretched over the back half
            if dx < -0.15 + dy * 0.3:
                sac.px(x, y, SKIN, max(1, s - 1) if (x + y) % 5 else s)
            # veins
            if abs(math.sin(x * 0.9 + y * 0.35)) < 0.13 and dx > -0.1:
                sac.px(x, y, GREEN, max(1, s - 2))
    # pustules
    for (px, py) in ((cx + 4, cy - 5), (cx + 6, cy + 2), (cx - 1, cy + 5)):
        if sac.filled(px, py):
            sac.px(px, py, BRASS, 5)
            sac.px(px + 1, py, BRASS, 3)
    sac.outline()
    b.blit(sac)
    # stubby arm
    arm = Buf(SW, SH)
    limb(arm, [(cx + 5, cy - 3), (cx + 9, cy + 1), (cx + 10 + (1 if mouth >= 3 else 0), cy + 4)], 2, SKIN)
    arm.outline()
    b.blit(arm)
    # head sunk into the shoulders, mouth a forward tube
    if burst < 3:
        hd = Buf(SW, SH)
        hx, hy = cx + 3 + head_dx, int(cy - ry - 5 + head_dy)
        hd.rect(hx, hy + 1, hx + 7, hy + 7, SKIN, 3)
        hd.rect(hx + 1, hy, hx + 6, hy, SKIN, 4)
        hd.rect(hx, hy + 1, hx + 1, hy + 3, SKIN, 4)
        hd.rect(hx + 6, hy + 4, hx + 7, hy + 7, SKIN, 2)
        hd.px(hx + 4, hy + 2, INK, 0)
        hd.px(hx + 5, hy + 2, BRASS, 5)
        # mouth tube
        tw = 2 + mouth
        hd.rect(hx + 7, hy + 4 - mouth // 2, hx + 7 + tw, hy + 6 + mouth // 2, SKIN, 3)
        hd.rect(hx + 8 + tw - 2, hy + 5 - mouth // 2, hx + 7 + tw, hy + 5 + mouth // 2, INK, 0)
        hd.px(hx + 7 + tw, hy + 4 - mouth // 2, BONE, 4)
        hd.px(hx + 7 + tw, hy + 6 + mouth // 2, BONE, 4)
        if mouth >= 3:
            hd.px(hx + 9 + tw, hy + 5, GREEN, 5)
            hd.px(hx + 10 + tw, hy + 6, GREEN, 4)
        hd.outline()
        b.blit(hd)
    if burst in (2, 3):
        for k in range(10):
            a = k * 0.63
            r = 8 + burst * 4
            b.px(cx + math.cos(a) * r, cy - 4 + math.sin(a) * r * 0.7, GREEN, 5 if k % 2 else 3)
    return b


# =============================================================== burrow hog

GW, GH = 48, 32


def hog_frame(anim, i):
    b = Buf(GW, GH)
    ground = GH - 4
    if anim == 'hidden':
        # a mound of tall grass. Look for the snout.
        m = Buf(GW, GH)
        for (cx, cy, r) in ((16, ground - 4, 8), (24, ground - 6, 9), (32, ground - 4, 8)):
            m.ellipse(cx, cy, r, r * 0.75, GRASS, 2)
        for x in range(8, 40):
            hgt = 3 + ((x * 7) % 5) + (1 if (x + i) % 4 == 0 else 0)
            for t in range(hgt):
                yy = ground - 9 - t + abs(x - 24) // 3
                m.px(x, yy, GRASS, 4 if t > hgt - 2 else 3 if x % 3 else 2)
        m.rect(27, ground - 5 - (i % 2), 31, ground - 3 - (i % 2), LEATHER, 3)
        m.px(31, ground - 4 - (i % 2), LIP, 3)
        m.px(26, ground - 6 - (i % 2), EMBER, 5)
        m.outline(ramp_override=INK)
        b.blit(m)
        return b
    cx, cy = 21, ground - 10
    bob = 0
    head_dy = 0
    legs_ph = None
    flat = False
    if anim == 'idle':
        bob = [0, 1][i]
    elif anim == 'walk':
        legs_ph = i / 4.0
        bob = [0, 1, 0, 1][i]
    elif anim == 'windup':
        head_dy = [2, 3][i]
        bob = 1
        legs_ph = [0.0, 0.1][i]
    elif anim == 'charge':
        legs_ph = i / 4.0
        bob = [0, -1, 0, 1][i]
        head_dy = 2
    elif anim == 'hit':
        head_dy = -2
    elif anim == 'death':
        flat = i >= 1
        bob = [1, 3, 4][i]
    cy += bob
    # six legs: the far three first
    for far in (True, False):
        lg = Buf(GW, GH)
        for k, lx in enumerate((cx - 8, cx - 1, cx + 6)):
            sw = 0
            lift = 0
            if legs_ph is not None:
                ph = (legs_ph + k * 0.33 + (0.5 if far else 0)) * math.tau
                sw = int(round(math.sin(ph) * (3 if anim == 'charge' else 2)))
                lift = max(0, int(round(math.cos(ph) * 2)))
            x0 = lx + (1 if far else 0)
            if flat:
                lg.rect(x0 + 2, cy + 4, x0 + 6, cy + 5, LEATHER, 1 if far else 2)
                lg.px(x0 + 7, cy + 5, DARK, 2)
            else:
                limb(lg, [(x0, cy + 5), (x0 + sw * 0.5, cy + 8), (x0 + sw, ground - lift)], 2, LEATHER, dark=1 if far else 0)
                lg.rect(x0 + sw - 1, ground - lift, x0 + sw + 1, ground + 1 - lift, DARK, 2)
        lg.outline(ramp_override=INK)
        if far:
            b.blit(lg)
        else:
            near = lg
    # body
    bd = Buf(GW, GH)
    bd.ellipse(cx, cy, 12, 7.5, LEATHER, 3)
    for y in range(GH):
        for x in range(GW):
            if not bd.filled(x, y):
                continue
            dx, dy = (x - cx) / 12.0, (y - cy) / 7.5
            s = 3
            if dy < -0.45 and dx < 0.4:
                s = 4
            if dy > 0.35:
                s = 2
            if dy > 0.7:
                s = 1
            if (x * 3 + y * 7) % 11 == 0:
                s = max(1, s - 1)                  # coarse hair
            bd.px(x, y, LEATHER, s)
    # bristle ridge
    for x in range(cx - 10, cx + 9):
        hgt = 2 + (x * 5) % 3
        for t in range(hgt):
            bd.px(x, cy - 7 - t + abs(x - cx) // 5, DARK, 3 if t == hgt - 1 else 2)
    # curly tail
    bd.px(cx - 13, cy - 2, LEATHER, 3)
    bd.px(cx - 14, cy - 3, LEATHER, 3)
    bd.px(cx - 14, cy - 5, LEATHER, 4)
    bd.px(cx - 13, cy - 5, LEATHER, 3)
    bd.outline(ramp_override=INK)
    b.blit(bd)
    b.blit(near)
    # head
    hd = Buf(GW, GH)
    hx, hy = cx + 12, cy - 1 + head_dy
    hd.ellipse(hx, hy, 6.5, 5.5, LEATHER, 3)
    hd.ellipse(hx - 1, hy - 2, 4, 2.5, LEATHER, 4)
    hd.rect(hx + 5, hy, hx + 9, hy + 3, LEATHER, 3)       # snout
    hd.rect(hx + 8, hy, hx + 9, hy + 3, LIP, 3)
    hd.px(hx + 9, hy + 1, INK, 0)
    hd.px(hx + 9, hy + 3, INK, 0)
    # tusks: two pairs, because the copy came out with extras
    for (tx, ty) in ((hx + 6, hy + 4), (hx + 3, hy + 5)):
        hd.px(tx, ty, BONE, 3)
        hd.px(tx + 1, ty - 1, BONE, 4)
        hd.px(tx + 1, ty - 2, BONE, 5)
    # ear and eye
    hd.rect(hx - 3, hy - 7, hx - 1, hy - 5, LEATHER, 2)
    hd.px(hx - 2, hy - 8, LEATHER, 3)
    hd.px(hx + 2, hy - 2, EMBER, 5)
    hd.px(hx + 3, hy - 2, EMBER, 3)
    hd.px(hx + 2, hy - 3, INK, 0)
    hd.px(hx + 3, hy - 3, INK, 0)
    if anim == 'death':
        hd.px(hx + 2, hy - 2, INK, 0)
        hd.px(hx + 3, hy - 2, INK, 0)
    hd.outline(ramp_override=INK)
    b.blit(hd)
    if anim == 'windup':
        b.px(hx + 12, hy + 1 - i, STONE, 5)
        b.px(hx + 13, hy - 1 - i, STONE, 4)
        b.px(cx - 4, ground + 1, DIRT, 4)
        b.px(cx - 6 - i, ground, DIRT, 3)
    return b


# =============================================================== sheets

HUSK_ANIMS = [('idle', 2, 3, True), ('walk', 6, 8, True), ('attack', 4, 10, False), ('hit', 1, 6, False), ('death', 4, 8, False)]
SPIT_ANIMS = [('idle', 4, 5, True), ('walk', 4, 6, True), ('attack', 4, 8, False), ('hit', 1, 6, False), ('death', 4, 8, False)]
HOG_ANIMS = [('hidden', 2, 2, True), ('idle', 2, 3, True), ('walk', 4, 8, True), ('windup', 2, 6, True), ('charge', 4, 14, True), ('hit', 1, 6, False), ('death', 3, 7, False)]

HUSK_DAY = {SKIN: '#9cae93', TOP: '#8a7a5c', PANTS: '#5c5a52', PORTAL: '#4fc7b4'}
HUSK_NIGHT = {SKIN: '#8291b5', TOP: '#5f6680', PANTS: '#444a5e', PORTAL: '#8ff0e0'}
SPIT_DAY = {SKIN: '#b5a98a', GREEN: '#a6c23a'}
SPIT_NIGHT = {SKIN: '#8f93b0', GREEN: '#5fd0b0'}
HOG_DAY = {LEATHER: '#7a5a3e', GRASS: '#566b5e', DIRT: '#8a8474'}
HOG_NIGHT = {LEATHER: '#585070', GRASS: '#566b5e', DIRT: '#8a8474', EMBER: '#ff5a3a'}


def _sheet(frame_fn, anims, fw, fh, pal, ghosted=True, **kw):
    n = sum(a[1] for a in anims)
    img = Image.new('RGBA', (fw * n, fh), (0, 0, 0, 0))
    x = 0
    for name, count, fps, loop in anims:
        for i in range(count):
            f = frame_fn(name, i, **kw).image(pal)
            if ghosted:
                f = ghost(f, -2, -1, 0.28)
            img.alpha_composite(f, (x * fw, 0))
            x += 1
    return img


def write_all(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    meta = {}

    def anim_meta(anims):
        m = {}
        o = 0
        for name, count, fps, loop in anims:
            m[name] = {'start': o, 'count': count, 'fps': fps, 'loop': loop}
            o += count
        return m

    rows = [
        ('husk', husk_frame, HUSK_ANIMS, HW, HH, HUSK_DAY, {}),
        ('husk_night', husk_frame, HUSK_ANIMS, HW, HH, HUSK_NIGHT, {}),
        ('husk_elite', husk_frame, HUSK_ANIMS, HW, HH, HUSK_DAY, {'elite': True}),
        ('husk_elite_night', husk_frame, HUSK_ANIMS, HW, HH, HUSK_NIGHT, {'elite': True}),
        ('spitter', spitter_frame, SPIT_ANIMS, SW, SH, SPIT_DAY, {}),
        ('spitter_night', spitter_frame, SPIT_ANIMS, SW, SH, SPIT_NIGHT, {}),
        ('hog', hog_frame, HOG_ANIMS, GW, GH, HOG_DAY, {}),
        ('hog_night', hog_frame, HOG_ANIMS, GW, GH, HOG_NIGHT, {}),
    ]
    for name, fn, anims, fw, fh, pal_over, kw in rows:
        pal = build_palette(pal_over)
        img = _sheet(fn, anims, fw, fh, pal, **kw)
        img.save(os.path.join(out_dir, name + '.png'), optimize=True)
        meta[name] = {'frame': [fw, fh], 'origin': [fw // 2 - 4, fh - 3], 'anims': anim_meta(anims)}
    meta['hog']['origin'] = [21, GH - 3]
    meta['hog_night']['origin'] = [21, GH - 3]
    with open(os.path.join(out_dir, 'enemies.json'), 'w') as f:
        json.dump(meta, f, indent=1)
    return meta


if __name__ == '__main__':
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build', 'enemies')
    write_all(out)
    names = ['husk', 'husk_elite', 'husk_night', 'spitter', 'spitter_night', 'hog', 'hog_night']
    ims = [Image.open(os.path.join(out, n + '.png')) for n in names]
    W = max(i.width for i in ims)
    Ht = sum(i.height for i in ims)
    bg = Image.new('RGBA', (W, Ht), (95, 116, 102, 255))
    y = 0
    for im in ims:
        bg.alpha_composite(im, (0, y))
        y += im.height
    upscale(bg, 2).save('/tmp/enemies.png')
