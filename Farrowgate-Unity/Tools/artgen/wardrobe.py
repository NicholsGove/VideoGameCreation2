"""Clothing, hair, armor and accessories. Every function draws one layer for
one frame onto the skeleton, so all of it animates for free."""
from core import *
from character import *

# =============================================================== helpers

def _torso_part(sk, ramp, hem=0, widen=0):
    """Fill the torso rows (plus `hem` rows over the pelvis) with directional
    shading. Returns the part and the list of rows used."""
    part = Buf(FW, FH)
    rows = list(sk.torso)
    last = rows[-1]
    for i in range(hem):
        if i < len(sk.pelvis):
            py, px0, px1 = sk.pelvis[i]
            rows.append((py, min(px0, last[1]) - (1 if i > 0 else 0) * 0, max(px1, last[2])))
        else:
            rows.append((last[0] + i + 1 - 0, sk.pelvis[-1][1], sk.pelvis[-1][2]))
    out_rows = []
    for (y, x0, x1) in rows:
        x0 -= widen
        x1 += widen
        for x in range(x0, x1 + 1):
            s = 3
            if x == x0:
                s = 4
            elif x == x1:
                s = 2
            part.px(x, y, ramp, s)
        out_rows.append((y, x0, x1))
    return part, out_rows


def arm_mask(sk):
    """The pixels (grown by one, for their outline) of the arms that pass in
    front of the body in this pose."""
    m = getattr(sk, '_arm_mask', None)
    if m is not None:
        return m
    import numpy as np
    a = np.zeros((FH, FW), bool)
    for n in ('L', 'R'):
        if sk.d == 'side' and n == 'L':
            front = sk.pose.get('armL_front_side', False)
        else:
            front = sk.pose.get('arm%s_front' % n, True)
        if not front:
            continue
        for (x, y, t, u) in sk.arms[n]:
            if 0 <= x < FW and 0 <= y < FH:
                a[y, x] = True
    m = a.copy()
    m[1:] |= a[:-1]
    m[:-1] |= a[1:]
    m[:, 1:] |= a[:, :-1]
    m[:, :-1] |= a[:, 1:]
    sk._arm_mask = m
    return m


def blit_over(buf, part, sk, y0=0, y1=FH - 1, low=1):
    """Blit a finished part in band `low`, then lift rows y0..y1 of it above
    the legs and boots (band 2) everywhere except under an arm that passes
    in front. Long hems and skirts hang over boots this way, and armor
    boots sit over trouser legs, while hands still swing in front of both."""
    buf.blit(part, band=low)
    top = part.copy()
    m = arm_mask(sk).copy()
    m[:max(0, y0)] = True
    m[min(FH, y1 + 1):] = True
    top.ramp[m] = EMPTY
    buf.blit(top, band=2)


def _bust(part, sk, rows, ramp):
    if sk.rig.g != 'f' or sk.d != 'down':
        return
    y = rows[2][0]
    part.px(CX - 2, y, ramp, 4)
    part.px(CX + 1, y, ramp, 4)
    part.hline(CX - 2, CX - 1, y + 1, ramp, 2)
    part.hline(CX + 1, CX + 2, y + 1, ramp, 2)


def _sleeves(buf, sk, ramp, length, cuff=None, far_dark=True, cuff_ramp=None):
    """Sleeves follow the arm pixels down to `length` (0..1)."""
    r, d = sk.rig, sk.d
    names = ['L', 'R']
    for n in names:
        far = d == 'side' and n == 'L'
        arm = Buf(FW, FH)
        pix = sk.arms[n]
        if not pix:
            continue
        tmax = max(t for (_, _, t, _) in pix if t <= length) if any(t <= length for (_, _, t, _) in pix) else -1
        for (x, y, t, u) in pix:
            if t <= length:
                s = limb_shade(u, r.arm_w, far)
                rr = ramp
                if cuff is not None and t >= tmax - 0.10:
                    rr = cuff_ramp if cuff_ramp is not None else ramp
                    s = min(5, s + cuff)
                arm.px(x, y, rr, s)
        if not arm.any():
            continue
        arm.outline()
        if far:
            band = 0 if not sk.pose.get('armL_front_side', False) else 2
        else:
            band = 2 if sk.pose.get('arm%s_front' % n, True) else 0
        buf.blit(arm, band=band)


def _plaid(part, rows, ramp, step=3):
    for (y, x0, x1) in rows:
        for x in range(x0, x1 + 1):
            if part.get(x, y) and part.get(x, y)[0] == ramp:
                if (x - CX) % step == 0 or (y % step == 0):
                    s = part.get(x, y)[1]
                    part.px(x, y, ramp, max(1, s - 1))
                if (x - CX) % step == 0 and (y % step == 0):
                    part.px(x, y, ACCENT, 4)


def _hstripes(part, rows, ramp, stripe_ramp=ACCENT, every=2):
    for i, (y, x0, x1) in enumerate(rows):
        if i % every == 1:
            for x in range(x0, x1 + 1):
                g = part.get(x, y)
                if g and g[0] == ramp:
                    part.px(x, y, stripe_ramp, g[1])


# =============================================================== tops

TOP_DESIGNS = [
    dict(id='work_shirt', name='Farmhand work shirt', sleeve=1.0, collar='shirt', front='buttons', accent=LINEN),
    dict(id='flannel', name='Survivor flannel', sleeve=0.5, cuff=1, collar='shirt', front='buttons', pattern='plaid', accent=LINEN),
    dict(id='field_vest', name='Explorer field vest', sleeve=0.3, collar='v', vest=True, pockets=True, accent=KHAKI),
    dict(id='knit_jumper', name='Knit jumper', sleeve=1.0, cuff=1, collar='turtle', pattern='knit', accent=LINEN),
    dict(id='hunter_jacket', name='Hunter quilted jacket', sleeve=1.0, collar='fur', front='zip', pattern='quilt', accent=LINEN, hem=1),
    dict(id='braces_shirt', name='Worker shirt and braces', sleeve=0.5, cuff=1, collar='shirt', braces=True, accent=LINEN),
    dict(id='striped_tee', name='Casual striped tee', sleeve=0.3, collar='round', pattern='hstripes', accent=LINEN),
    dict(id='scout_hoodie', name='Scout hooded pullover', sleeve=1.0, collar='hood', pouch=True, accent=LINEN, hem=1),
    dict(id='mechanic_coverall', name='Mechanic coverall top', sleeve=1.0, collar='shirt', front='zip', patch=True, pockets=True, accent=STEEL),
    dict(id='adventurer_tunic', name='Adventurer tunic', sleeve=0.65, collar='v', embroidery=True, belt=True, accent=BRASS, hem=2),
    dict(id='wasteland_poncho', name='Wasteland poncho', sleeve=1.0, collar='scarf', poncho=True, accent=LINEN, hem=1),
    dict(id='tactical_tank', name='Tactical tank and harness', sleeve=0.0, collar='round', harness=True, accent=DARK),
]


def draw_top(buf, sk, D):
    r, d = sk.rig, sk.d
    ramp = TOP
    hem = D.get('hem', 0)
    part, rows = _torso_part(sk, ramp, hem=hem)
    y0 = rows[0][0]
    nrow = len(rows)
    lean = int(sk.pose['lean']) if d == 'side' else 0
    cx = CX + lean

    # cloth folds: a darker tick at the waist and a lighter chest
    if d != 'side':
        part.px(rows[1][1] + 1, rows[1][0], ramp, 4)
        part.px(rows[2][1] + 1, rows[2][0], ramp, 4)
        wy = rows[min(nrow - 1, 5)][0]
        part.px(rows[min(nrow - 1, 5)][2] - 1, wy, ramp, 2)
        part.px(rows[min(nrow - 1, 5)][1] + 2, wy, ramp, 2)
    _bust(part, sk, rows, ramp)

    pattern = D.get('pattern')
    if pattern == 'plaid':
        _plaid(part, rows, ramp)
    elif pattern == 'hstripes':
        _hstripes(part, rows[1:], ramp)
    elif pattern == 'knit':
        for (y, x0, x1) in rows:
            for x in range(x0, x1 + 1):
                if (x + y) % 2 == 0:
                    g = part.get(x, y)
                    if g:
                        part.px(x, y, ramp, max(1, g[1] - 1) if (y - y0) % 3 == 2 else g[1])
        ly, lx0, lx1 = rows[-1]
        part.hline(lx0, lx1, ly, ramp, 2)
    elif pattern == 'quilt':
        for (y, x0, x1) in rows:
            for x in range(x0, x1 + 1):
                if (x + y) % 4 == 0 or (x - y) % 4 == 0:
                    g = part.get(x, y)
                    if g:
                        part.px(x, y, ramp, max(1, g[1] - 1))

    if D.get('vest'):
        # leather vest over the shirt: sides in leather, shirt down the middle
        for (y, x0, x1) in rows:
            for x in range(x0, x1 + 1):
                if d == 'up' or abs(x - cx) >= 2:
                    g = part.get(x, y)
                    part.px(x, y, LEATHER, g[1] if g else 3)
    if D.get('poncho'):
        # a draped triangle that hides the upper arms
        for i, (y, x0, x1) in enumerate(rows):
            extra = 3 if i < 2 else max(0, 3 - (i - 1) // 2)
            if d == 'side':
                extra = min(extra, 2)
            for x in range(x0 - extra, x1 + extra + 1):
                s = 3
                if x <= x0 - extra:
                    s = 4
                elif x >= x1 + extra:
                    s = 2
                part.px(x, y, ramp, s)
            if i in (2, 5):
                part.hline(x0 - extra, x1 + extra, y, ACCENT, 3)
            if i == 3:
                part.hline(x0 - extra, x1 + extra, y, ramp, 2)
        # fringe
        ly, lx0, lx1 = rows[-1]
        for x in range(lx0, lx1 + 1, 2):
            part.px(x, ly + 1, ramp, 2)

    # front details
    front = D.get('front')
    if d == 'down':
        if front == 'buttons':
            for i in range(2, nrow, 2):
                part.px(cx, rows[i][0], ACCENT, 5)
            part.vline(cx + 1, rows[1][0], rows[-1][0], ramp, 2)
        elif front == 'zip':
            part.vline(cx, rows[1][0], rows[-1][0], STEEL, 4)
            part.px(cx, rows[1][0], STEEL, 5)
        if D.get('pockets'):
            py = rows[2][0]
            pr = LEATHER if D.get('vest') else ramp
            part.hline(cx - 4, cx - 2, py, pr, 2)
            part.hline(cx + 2, cx + 4, py, pr, 2)
            part.px(cx - 3, py + 1, pr, 4)
            part.px(cx + 3, py + 1, pr, 4)
        if D.get('patch'):
            part.hline(cx + 2, cx + 3, rows[2][0], ACCENT, 5)
            part.hline(cx + 2, cx + 3, rows[3][0], RED, 3)
        if D.get('pouch'):
            py = rows[min(nrow - 1, 5)][0]
            part.hline(cx - 2, cx + 2, py, ramp, 2)
            part.px(cx - 1, rows[2][0], ACCENT, 5)
            part.px(cx + 1, rows[2][0], ACCENT, 5)
            part.px(cx - 1, rows[3][0], ACCENT, 4)
            part.px(cx + 1, rows[3][0], ACCENT, 4)
        if D.get('braces'):
            for (y, x0, x1) in rows:
                part.px(cx - 2, y, LEATHER, 3)
                part.px(cx + 2, y, LEATHER, 2)
            part.px(cx - 2, rows[-1][0], BRASS, 4)
            part.px(cx + 2, rows[-1][0], BRASS, 4)
        if D.get('harness'):
            for i, (y, x0, x1) in enumerate(rows):
                part.px(x0 + 1 + min(i, 3), y, DARK, 4) if i < 4 else None
                part.px(x1 - 1 - min(i, 3), y, DARK, 3) if i < 4 else None
            hy = rows[4][0]
            part.hline(rows[4][1], rows[4][2], hy, DARK, 3)
            part.px(cx, hy, STEEL, 5)
            part.hline(cx - 3, cx - 2, hy + 1, DARK, 4)
        if D.get('embroidery'):
            ly, lx0, lx1 = rows[-1]
            for x in range(lx0, lx1 + 1):
                part.px(x, ly, ACCENT, 4 if (x % 2 == 0) else 2)
        if D.get('belt'):
            byy = rows[min(nrow - 1, 6)][0]
            part.hline(rows[min(nrow - 1, 6)][1], rows[min(nrow - 1, 6)][2], byy, LEATHER, 2)
            part.px(cx, byy, BRASS, 5)
    elif d == 'up':
        # back: a yoke seam and matching details
        part.hline(rows[1][1] + 1, rows[1][2] - 1, rows[2][0], ramp, 2) if not D.get('poncho') else None
        if D.get('braces'):
            for i, (y, x0, x1) in enumerate(rows):
                off = max(0, 2 - i // 2)
                part.px(cx - off, y, LEATHER, 3)
                part.px(cx + off, y, LEATHER, 2)
        if D.get('harness'):
            for i, (y, x0, x1) in enumerate(rows[:5]):
                part.px(x0 + 1 + i, y, DARK, 4)
                part.px(x1 - 1 - i, y, DARK, 3)
        if D.get('embroidery'):
            ly, lx0, lx1 = rows[-1]
            for x in range(lx0, lx1 + 1):
                part.px(x, ly, ACCENT, 4 if (x % 2 == 0) else 2)
        if D.get('belt'):
            byy = rows[min(nrow - 1, 6)][0]
            part.hline(rows[min(nrow - 1, 6)][1], rows[min(nrow - 1, 6)][2], byy, LEATHER, 2)
        if D.get('patch'):
            part.hline(cx - 2, cx + 2, rows[3][0], ACCENT, 4)
    else:
        # side: details ride the front edge
        if front == 'buttons':
            for i in range(2, nrow, 2):
                part.px(rows[i][2], rows[i][0], ACCENT, 5)
        elif front == 'zip':
            for (y, x0, x1) in rows[1:]:
                part.px(x1, y, STEEL, 4)
        if D.get('braces'):
            for (y, x0, x1) in rows:
                part.px(x1 - 1, y, LEATHER, 3)
        if D.get('harness'):
            hy = rows[4][0]
            part.hline(rows[4][1], rows[4][2], hy, DARK, 3)
            for i, (y, x0, x1) in enumerate(rows[:4]):
                part.px(x1 - 1, y, DARK, 4)
        if D.get('pockets'):
            part.hline(rows[2][2] - 2, rows[2][2] - 1, rows[2][0], LEATHER if D.get('vest') else ramp, 2)
        if D.get('embroidery'):
            ly, lx0, lx1 = rows[-1]
            for x in range(lx0, lx1 + 1):
                part.px(x, ly, ACCENT, 4 if (x % 2 == 0) else 2)
        if D.get('belt'):
            byy = rows[min(nrow - 1, 6)][0]
            part.hline(rows[min(nrow - 1, 6)][1], rows[min(nrow - 1, 6)][2], byy, LEATHER, 2)
        if D.get('pouch'):
            part.px(rows[5][2], rows[5][0], ramp, 2)

    # collars
    collar = D.get('collar')
    ny = rows[0][0]
    if d == 'down':
        if collar == 'shirt':
            part.px(cx - 2, ny, ramp, 5)
            part.px(cx + 2, ny, ramp, 4)
            part.px(cx - 1, ny + 1, ramp, 5)
            part.px(cx + 1, ny + 1, ramp, 4)
            part.px(cx, ny, SKIN, 2)
            part.px(cx - 1, ny, SKIN, 3)
            part.px(cx + 1, ny, SKIN, 2)
            part.px(cx, ny + 1, SKIN, 2)
        elif collar == 'v':
            part.hline(cx - 1, cx + 1, ny, SKIN, 3)
            part.px(cx, ny + 1, SKIN, 2)
            part.px(cx + 1, ny, SKIN, 2)
        elif collar == 'round':
            part.hline(cx - 1, cx + 1, ny, SKIN, 3)
            part.px(cx + 1, ny, SKIN, 2)
        elif collar == 'turtle':
            part.hline(cx - 2, cx + 2, ny - 1, ramp, 4)
            part.hline(cx - 2, cx + 2, ny, ramp, 3)
            part.px(cx + 2, ny, ramp, 2)
        elif collar == 'fur':
            part.hline(cx - 3, cx + 3, ny, LINEN, 4)
            part.hline(cx - 2, cx - 1, ny + 1, LINEN, 3)
            part.hline(cx + 1, cx + 2, ny + 1, LINEN, 2)
            part.px(cx, ny, SKIN, 2)
        elif collar == 'hood':
            part.hline(cx - 3, cx + 3, ny, ramp, 2)
            part.hline(cx - 1, cx + 1, ny, SKIN, 3)
            part.px(cx - 2, ny, ramp, 5)
        elif collar == 'scarf':
            part.hline(cx - 3, cx + 3, ny - 1, ACCENT, 4)
            part.hline(cx - 3, cx + 3, ny, ACCENT, 3)
            part.px(cx + 3, ny, ACCENT, 2)
            part.vline(cx + 2, ny + 1, ny + 3, ACCENT, 3)
            part.px(cx + 2, ny + 4, ACCENT, 2)
    elif d == 'up':
        if collar in ('shirt', 'fur', 'turtle'):
            cr = LINEN if collar == 'fur' else ramp
            part.hline(cx - 2, cx + 2, ny, cr, 4)
            if collar == 'turtle':
                part.hline(cx - 2, cx + 2, ny - 1, ramp, 3)
        elif collar == 'hood':
            # the hood hangs down the back
            part.hline(cx - 3, cx + 3, ny, ramp, 4)
            part.hline(cx - 3, cx + 3, ny + 1, ramp, 3)
            part.hline(cx - 2, cx + 2, ny + 2, ramp, 2)
            part.px(cx - 3, ny + 1, ramp, 4)
        elif collar == 'scarf':
            part.hline(cx - 3, cx + 3, ny - 1, ACCENT, 4)
            part.hline(cx - 3, cx + 3, ny, ACCENT, 3)
    else:
        x1 = rows[0][2]
        x0 = rows[0][1]
        if collar == 'shirt':
            part.px(x1, ny, ramp, 5)
            part.px(x1, ny + 1, ramp, 5)
        elif collar == 'turtle':
            part.hline(cx - 1, cx + 1, ny - 1, ramp, 4)
        elif collar == 'fur':
            part.hline(x0, x1, ny, LINEN, 4)
            part.px(x1, ny + 1, LINEN, 3)
        elif collar == 'hood':
            part.hline(x0 - 1, x0 + 1, ny, ramp, 4)
            part.hline(x0 - 1, x0, ny + 1, ramp, 3)
            part.px(x0 - 1, ny + 2, ramp, 2)
        elif collar == 'scarf':
            part.hline(x0, x1, ny - 1, ACCENT, 4)
            part.hline(x0, x1, ny, ACCENT, 3)
            part.vline(x0, ny + 1, ny + 3, ACCENT, 3)
        elif collar in ('v', 'round'):
            part.px(x1, ny, SKIN, 3)

    part.outline()
    buf.blit(part, band=1)

    # sleeves
    sl = D.get('sleeve', 1.0)
    if D.get('poncho'):
        sl = 0.0
    if sl > 0:
        length = 0.80 if sl >= 1.0 else sl
        sr = LEATHER if (D.get('vest') and False) else ramp
        _sleeves(buf, sk, sr, length, cuff=D.get('cuff'))
    if D.get('vest') or D.get('harness'):
        pass


# =============================================================== pants

PANTS_DESIGNS = [
    dict(id='work_trousers', name='Canvas work trousers', length=1.0, belt=True),
    dict(id='patched_denims', name='Patched denims', length=1.0, patches=True, belt=True),
    dict(id='overalls', name='Farmer overalls', length=1.0, bib=True),
    dict(id='cargo', name='Explorer cargo trousers', length=1.0, cargo=True, belt=True),
    dict(id='corduroys', name='Corduroys', length=1.0, cord=True),
    dict(id='linens', name='Drawstring linens', length=0.85, drawstring=True, baggy=True),
    dict(id='shorts', name='Knee-length shorts', length=0.45, belt=True),
    dict(id='wrap', name='Wrap skirt', name_m='Scout kilt', skirt=5, wrap=True, belt=True),
    dict(id='pleated', name='Pleated skirt and leggings', name_m='Hunter chaps', skirt=3, pleats=True, leggings=True, chaps=True),
    dict(id='breeches', name='Riding breeches', length=1.0, two_tone=True),
    dict(id='rain', name='Waxed rain trousers', length=1.0, gloss=True, baggy=True),
    dict(id='tactical', name='Tactical trousers', length=1.0, kneepads=True, belt=True, cargo=True),
]


def _leg_part(sk, names, ramp, length, far=False, dark=0):
    part = Buf(FW, FH)
    w = sk.rig.leg_w
    for n in names:
        for (x, y, t, u) in sk.legs[n]:
            if t <= length:
                part.px(x, y, ramp, limb_shade(u, w, far) - dark)
    return part


def draw_pants(buf, sk, D):
    r, d = sk.rig, sk.d
    ramp = PANTS
    male = r.g == 'm'
    length = D.get('length', 1.0)
    skirt = D.get('skirt', 0)
    chaps = D.get('chaps') and male
    if male and D.get('skirt') and D.get('chaps'):
        skirt = 0
        length = 1.0
    if D.get('leggings') and not male:
        length = 1.0

    def decorate(part, names, far):
        w = r.leg_w
        for n in names:
            pix = sk.legs[n]
            if not pix:
                continue
            tmax = max(t for (_, _, t, _) in pix if t <= length) if any(t <= length for (_, _, t, _) in pix) else 0
            for (x, y, t, u) in pix:
                if t > length:
                    continue
                base = limb_shade(u, w, far)
                if D.get('leggings') and not male:
                    part.px(x, y, DARK, base)
                    continue
                if D.get('patches') and 0.42 <= t <= 0.62 and u <= 1 and n == 'L':
                    part.px(x, y, KHAKI, base)
                if D.get('patches') and 0.70 <= t <= 0.85 and u >= 1 and n == 'R':
                    part.px(x, y, RUST, base)
                if D.get('kneepads') and 0.40 <= t <= 0.60:
                    part.px(x, y, DARK, base + 1)
                if D.get('cargo') and 0.18 <= t <= 0.40 and ((n == 'L' and u == 0) or (n == 'R' and u == w - 1) or d == 'side'):
                    part.px(x, y, ramp, max(1, base - 1))
                if D.get('cord') and u == 1:
                    part.px(x, y, ramp, max(1, base - 1))
                if D.get('gloss') and u == 0 and 0.2 <= t <= 0.7:
                    part.px(x, y, ramp, 5)
                if D.get('two_tone') and ((n == 'L' and u == w - 1) or (n == 'R' and u == 0)) and t < 0.75 and d != 'side':
                    part.px(x, y, LEATHER, base)
                if D.get('two_tone') and d == 'side' and u == w - 1 and t < 0.75:
                    part.px(x, y, LEATHER, base)
                if chaps and ((n == 'L' and u == 0) or (n == 'R' and u == w - 1) or d == 'side') and t > 0.1:
                    part.px(x, y, LEATHER, base)
                if chaps and t > 0.1 and int(t * 20) % 4 == 0 and ((n == 'L' and u == 0) or (n == 'R' and u == w - 1)):
                    part.px(x, y, LEATHER, 5)
                if t >= tmax - 0.07 and length < 1.0 and not D.get('leggings'):
                    part.px(x, y, ramp, min(5, base + 1))      # rolled cuff
                if t >= tmax - 0.05 and length >= 1.0 and D.get('drawstring'):
                    part.px(x, y, ramp, 2)

    if d == 'side':
        far = _leg_part(sk, ['L'], ramp, length, far=True)
        decorate(far, ['L'], True)
        far.outline()
        buf.blit(far, band=0)
        names = ['R']
    else:
        names = ['L', 'R']
    part = _leg_part(sk, names, ramp, length)
    decorate(part, names, False)
    # pelvis
    for i, (y, x0, x1) in enumerate(sk.pelvis):
        for x in range(x0, x1 + 1):
            s = 3
            if x == x0:
                s = 4
            elif x == x1:
                s = 2
            part.px(x, y, DARK if (D.get('leggings') and not male and not skirt) else ramp, s)
    py, px0, px1 = sk.pelvis[0]
    if D.get('baggy') and d != 'side':
        y2 = sk.pelvis[1][0] + 1
        part.px(CX, y2, ramp, 2)
        part.px(CX, y2 + 1, ramp, 2)
    if D.get('belt'):
        part.hline(px0, px1, py, LEATHER, 2)
        if d == 'down':
            part.px(CX, py, BRASS, 5)
        elif d == 'side':
            part.px(px1, py, BRASS, 5)
    if D.get('drawstring') and d == 'down':
        part.px(CX, py, LINEN, 5)
        part.px(CX - 1, py + 1, LINEN, 5)
        part.px(CX + 1, py + 1, LINEN, 4)
    if d == 'down' and not skirt:
        part.px(CX, sk.pelvis[1][0], ramp, 2)       # fly shadow

    if skirt:
        y0s = py
        for i in range(skirt + 2):
            y = y0s + i
            grow = 1 if i >= 2 else 0
            if d == 'side':
                x0, x1 = CX - 2 - grow, CX + 2 + grow
            else:
                x0, x1 = px0 - grow, px1 + grow
            for x in range(x0, x1 + 1):
                s = 3
                if x == x0:
                    s = 4
                elif x == x1:
                    s = 2
                if D.get('pleats') and (x - CX) % 2 == 0:
                    s = max(1, s - 1)
                part.px(x, y, ramp, s)
            if D.get('wrap') and d == 'down':
                part.px(CX + 1 - (i // 2), y, ramp, 2)
            if i == skirt + 1:
                for x in range(x0, x1 + 1):
                    g = part.get(x, y)
                    part.px(x, y, ramp, max(1, g[1] - 1))
        if D.get('belt'):
            part.hline(px0, px1, py, LEATHER, 2)
            if d == 'down':
                part.px(CX - 1, py, BRASS, 5)
    part.outline()
    if skirt:
        # a skirt hangs over the tops of armor boots; nothing else changes
        blit_over(buf, part, sk, y0=py + 3, y1=py + skirt + 2)
    else:
        buf.blit(part, band=1)

    if D.get('bib'):
        # overalls: a bib and two straps that sit over the top
        bib = Buf(FW, FH)
        rows = sk.torso
        n = len(rows)
        lean = int(sk.pose['lean']) if d == 'side' else 0
        cx = CX + lean
        if d == 'down':
            for i in range(max(2, n - 5), n):
                y, x0, x1 = rows[i]
                for x in range(cx - 2, cx + 3):
                    bib.px(x, y, ramp, 4 if x == cx - 2 else (2 if x == cx + 2 else 3))
            ty = rows[max(2, n - 5)][0]
            bib.px(cx - 2, ty, BRASS, 5)
            bib.px(cx + 2, ty, BRASS, 4)
            bib.hline(cx - 1, cx + 1, ty + 2, ramp, 2)
            for i in range(0, max(2, n - 5)):
                y, x0, x1 = rows[i]
                bib.px(cx - 2, y, ramp, 3)
                bib.px(cx + 2, y, ramp, 2)
        elif d == 'up':
            for i in range(0, n):
                y, x0, x1 = rows[i]
                off = max(0, 2 - i // 2)
                bib.px(cx - off, y, ramp, 3)
                bib.px(cx + off, y, ramp, 2)
            for i in range(n - 2, n):
                y, x0, x1 = rows[i]
                bib.hline(x0, x1, y, ramp, 3)
        else:
            for i in range(0, n):
                y, x0, x1 = rows[i]
                if i >= n - 4:
                    bib.hline(x1 - 2, x1, y, ramp, 3)
                else:
                    bib.px(x1 - 1, y, ramp, 3)
            bib.px(rows[n - 4][2], rows[n - 4][0], BRASS, 5)
        bib.outline()
        buf.blit(bib, band=2)


# =============================================================== shoes

SHOE_DESIGNS = [
    dict(id='work_boots', name='Leather work boots', height=2, sole=DARK, laces=LINEN),
    dict(id='rubber_boots', name='Rubber field boots', height=4, sole=DARK, gloss=True),
    dict(id='sneakers', name='Canvas sneakers', height=1, sole=LINEN, toe=LINEN, laces=LINEN),
    dict(id='hikers', name='Lace-up hikers', height=2, sole=DARK, laces=RED, cuff=KHAKI),
    dict(id='sandals', name='Strap sandals', height=0, sandal=True, sole=LEATHER),
    dict(id='riding_boots', name='Riding boots', height=5, sole=DARK, cuff=LEATHER, gloss=True),
    dict(id='clogs', name='Wooden clogs', height=0, sole=WOOD, clog=True),
    dict(id='steel_toe', name='Steel-toe boots', height=2, sole=DARK, toe=STEEL),
    dict(id='wraps', name='Wrapped cloth shoes', height=3, sole=BURLAP, wraps=True),
    dict(id='ankle_boots', name='Scout ankle boots', height=1, sole=DARK, cuff=None, buckle=True),
    dict(id='winter_boots', name='Fur-lined winter boots', height=3, sole=DARK, cuff=LINEN),
    dict(id='moccasins', name='Hunter moccasins', height=1, sole=LEATHER, fringe=True),
]


def draw_shoes(buf, sk, D):
    r, d = sk.rig, sk.d
    ramp = D.get('ramp', SHOES)
    h = D.get('height', 1)
    sole = D.get('sole', DARK)

    def one(n, far):
        part = Buf(FW, FH)
        fx, fy = sk.feet[n]
        dk = 1 if far else 0
        # upper part on the leg
        pix = sk.legs[n]
        if h > 0 and pix:
            ys = sorted(set(y for (_, y, _, _) in pix))
            keep = set(ys[-h:]) if h <= len(ys) else set(ys)
            top_y = min(keep)
            for (x, y, t, u) in pix:
                if y in keep and not D.get('sandal'):
                    s = limb_shade(u, r.leg_w, far)
                    rr = ramp
                    if D.get('cuff') is not None and y == top_y:
                        rr = D['cuff']
                        s = min(5, s + 1)
                    if D.get('wraps') and (y % 2 == 0):
                        s = max(1, s - 1)
                    if D.get('gloss') and u == 0:
                        s = 5
                    part.px(x, y, rr, s)
        # the foot
        if d == 'side':
            x0, x1 = fx - 1, fx + 3
            if D.get('sandal'):
                part.hline(x0, x1, fy, sole, 2 - dk)
                part.px(fx + 1, fy - 1, ramp, 3 - dk)
                part.px(fx, fy - 2, ramp, 3 - dk)
                part.px(fx - 1, fy - 1, ramp, 2)
            else:
                part.hline(fx - 1, fx + 1, fy - 2, ramp, 4 - dk)
                part.hline(x0, x1, fy - 1, ramp, 3 - dk)
                part.px(x0, fy - 1, ramp, 4 - dk)
                part.px(x1, fy - 1, ramp, 2)
                part.hline(x0, x1, fy, sole, 2 - dk if sole == DARK else 3 - dk)
                if D.get('toe') is not None:
                    part.hline(x1 - 1, x1, fy - 1, D['toe'], 4 - dk)
                if D.get('laces') is not None:
                    part.px(fx + 1, fy - 2, D['laces'], 5 - dk)
                if D.get('buckle'):
                    part.px(fx, fy - 2, BRASS, 5)
                if D.get('fringe'):
                    part.px(fx - 1, fy - 2, ramp, 5)
                    part.px(fx + 1, fy - 2, ramp, 5)
                if D.get('clog'):
                    part.hline(x0, x1, fy - 1, WOOD, 4 - dk)
        else:
            if n == 'L':
                x0, x1 = fx - 2, fx + 1
            else:
                x0, x1 = fx - 1, fx + 2
            if D.get('sandal'):
                part.hline(x0, x1, fy, sole, 2)
                if d == 'down':
                    part.hline(x0 + 1, x1 - 1, fy - 1, ramp, 3)
                    part.px(fx, fy - 2, ramp, 3)
                else:
                    part.hline(x0 + 1, x1 - 1, fy - 2, ramp, 3)
            else:
                part.hline(fx - 1, fx + 1, fy - 2, ramp, 3)
                part.px(fx - 1, fy - 2, ramp, 4)
                part.hline(x0, x1, fy - 1, ramp, 3)
                part.px(x0, fy - 1, ramp, 4)
                part.px(x1, fy - 1, ramp, 2)
                part.hline(x0, x1, fy, sole, 2 if sole == DARK else 3)
                if d == 'down':
                    if D.get('toe') is not None:
                        part.hline(x0 + (0 if n == 'L' else 1), x1 - (1 if n == 'L' else 0), fy - 1, D['toe'], 4)
                    if D.get('laces') is not None:
                        part.px(fx, fy - 2, D['laces'], 5)
                    if D.get('buckle'):
                        part.px(fx + (1 if n == 'R' else -1), fy - 2, BRASS, 5)
                    if D.get('fringe'):
                        part.px(fx - 1, fy - 2, ramp, 5)
                        part.px(fx + 1, fy - 2, ramp, 5)
                    if D.get('clog'):
                        part.hline(x0, x1, fy - 1, WOOD, 4)
                else:
                    part.px(fx, fy - 1, ramp, 2)       # heel seam
        part.outline()
        return part

    if D.get('over'):
        # armor boots are worn over the trouser legs (see blit_over)
        if d == 'side':
            buf.blit(one('L', True), band=1)
            blit_over(buf, one('R', False), sk)
        else:
            p = one('L', False)
            p.blit(one('R', False))
            blit_over(buf, p, sk)
    elif d == 'side':
        buf.blit(one('L', True), band=0)
        buf.blit(one('R', False), band=1)
    else:
        p = one('L', False)
        p.blit(one('R', False))
        buf.blit(p, band=1)
