"""Armor, headwear, masks, back items, gloves and boss outfits.

Armor is never a recolour: each piece changes the outline of the character
(a brim, a collar, a long hem, shoulder plates), so it reads at a distance.

This file holds the first pieces (the Fieldhand set and the Harrowhide coat)
and the cosmetic accessories. The rest of the 21 armor sets are drawn in
armor_sets.py with the helpers in armor_lib.py."""
from core import *
from character import *
from wardrobe import _torso_part, _sleeves, blit_over

# =============================================================== gloves

GLOVES = [
    dict(id='fieldhand_gloves', name='Fieldhand gloves', ramp=LEATHER, start=0.74, cuff=True),
    dict(id='fingerless', name='Fingerless gloves', ramp=DARK, start=0.80, end=0.93),
]


def draw_gloves(buf, sk, D):
    r, d = sk.rig, sk.d
    for n in ('L', 'R'):
        far = d == 'side' and n == 'L'
        part = Buf(FW, FH)
        pix = sk.arms[n]
        if not pix:
            continue
        ts = [t for (_, _, t, _) in pix if t >= D['start']]
        tmin = min(ts) if ts else 1
        for (x, y, t, u) in pix:
            if t >= D['start'] and t <= D.get('end', 2):
                s = limb_shade(u, r.arm_w, far)
                if D.get('cuff') and t <= tmin + 0.08:
                    s = min(5, s + 1)
                part.px(x, y, D['ramp'], s)
        if not part.any():
            continue
        part.outline()
        if far:
            band = 0 if not sk.pose.get('armL_front_side', False) else 2
        else:
            band = 2 if sk.pose.get('arm%s_front' % n, True) else 0
        buf.blit(part, band=band)


# =============================================================== headwear

HATS = [
    dict(id='fieldhand_hat', name='Fieldhand straw hat'),
    dict(id='scout_cap', name='Scout cap'),
    dict(id='bandana', name='Red bandana'),
    dict(id='goggles', name='Gate goggles'),
]


def draw_hat(buf, sk, D):
    d = sk.d
    hx, hy = sk.head_x, sk.head_y
    part = Buf(FW, FH)
    kind = D['id']
    if kind == 'fieldhand_hat':
        if d == 'side':
            part.rect(hx + 2, hy - 4, hx + 8, hy - 4, STRAW, 4)
            part.rect(hx + 1, hy - 3, hx + 9, hy - 1, STRAW, 3)
            part.rect(hx + 1, hy, hx + 9, hy, LEATHER, 2)
            part.rect(hx - 3, hy + 1, hx + 14, hy + 1, STRAW, 4)
            part.rect(hx - 4, hy + 2, hx + 15, hy + 2, STRAW, 3)
            part.rect(hx - 3, hy + 3, hx + 14, hy + 3, STRAW, 1)
            part.px(hx + 9, hy - 2, STRAW, 2)
            part.px(hx + 9, hy - 1, STRAW, 2)
        else:
            part.rect(hx + 3, hy - 4, hx + 9, hy - 4, STRAW, 4)
            part.rect(hx + 2, hy - 3, hx + 10, hy - 1, STRAW, 3)
            part.rect(hx + 2, hy, hx + 10, hy, LEATHER, 2)
            part.px(hx + 6, hy, BRASS, 5) if d == 'down' else None
            part.rect(hx - 3, hy + 1, hx + 15, hy + 1, STRAW, 4)
            part.rect(hx - 4, hy + 2, hx + 16, hy + 2, STRAW, 3)
            part.rect(hx - 3, hy + 3, hx + 15, hy + 3, STRAW, 1)
            part.vline(hx + 10, hy - 3, hy - 1, STRAW, 2)
            part.px(hx + 3, hy - 3, STRAW, 5)
            part.px(hx + 4, hy - 3, STRAW, 5)
        # weave
        for y in range(hy - 3, hy + 3):
            for x in range(hx - 4, hx + 17):
                g = part.get(x, y)
                if g and g[0] == STRAW and (x + y * 2) % 4 == 0 and g[1] >= 3:
                    part.px(x, y, STRAW, g[1] - 1)
    elif kind == 'scout_cap':
        if d == 'side':
            part.rect(hx + 1, hy - 2, hx + 9, hy - 2, OLIVE, 4)
            part.rect(hx, hy - 1, hx + 10, hy + 2, OLIVE, 3)
            part.rect(hx + 9, hy + 2, hx + 14, hy + 2, OLIVE, 2)
            part.rect(hx + 10, hy + 3, hx + 14, hy + 3, OLIVE, 1)
            part.px(hx + 2, hy - 1, OLIVE, 5)
            part.px(hx + 3, hy - 1, OLIVE, 5)
        elif d == 'down':
            part.rect(hx + 3, hy - 2, hx + 9, hy - 2, OLIVE, 4)
            part.rect(hx + 1, hy - 1, hx + 11, hy + 1, OLIVE, 3)
            part.rect(hx, hy + 2, hx + 12, hy + 2, OLIVE, 3)
            part.rect(hx + 1, hy + 3, hx + 11, hy + 3, OLIVE, 2)
            part.rect(hx + 2, hy + 4, hx + 10, hy + 4, OLIVE, 1)
            part.px(hx + 6, hy, BRASS, 5)
            part.px(hx + 3, hy - 1, OLIVE, 5)
        else:
            part.rect(hx + 3, hy - 2, hx + 9, hy - 2, OLIVE, 4)
            part.rect(hx + 1, hy - 1, hx + 11, hy + 1, OLIVE, 3)
            part.rect(hx, hy + 2, hx + 12, hy + 3, OLIVE, 3)
            part.rect(hx + 4, hy + 4, hx + 8, hy + 4, OLIVE, 2)
            part.px(hx + 6, hy + 3, STEEL, 4)
    elif kind == 'bandana':
        if d == 'side':
            part.rect(hx - 1, hy + 2, hx + 10, hy + 3, RED, 3)
            part.hline(hx - 1, hx + 10, hy + 2, RED, 4)
            part.rect(hx - 3, hy + 3, hx - 2, hy + 4, RED, 3)
            part.px(hx - 4, hy + 5, RED, 2)
            part.px(hx - 2, hy + 6, RED, 2)
        else:
            part.rect(hx, hy + 2, hx + 12, hy + 3, RED, 3)
            part.hline(hx, hx + 12, hy + 2, RED, 4)
            part.px(hx + 12, hy + 3, RED, 2)
            if d == 'up':
                part.rect(hx + 5, hy + 4, hx + 6, hy + 6, RED, 3)
                part.px(hx + 8, hy + 4, RED, 2)
                part.px(hx + 8, hy + 5, RED, 2)
            else:
                part.px(hx + 13, hy + 4, RED, 2)
                part.px(hx + 14, hy + 5, RED, 3)
            for x in range(hx + 2, hx + 12, 3):
                part.px(x, hy + 3, LINEN, 5)
    elif kind == 'goggles':
        if d == 'side':
            part.hline(hx - 1, hx + 10, hy + 3, DARK, 2)
            part.rect(hx + 7, hy + 2, hx + 10, hy + 4, STEEL, 3)
            part.rect(hx + 8, hy + 3, hx + 9, hy + 3, PORTAL, 4)
        elif d == 'down':
            part.hline(hx, hx + 12, hy + 3, DARK, 2)
            part.rect(hx + 2, hy + 2, hx + 5, hy + 4, STEEL, 3)
            part.rect(hx + 7, hy + 2, hx + 10, hy + 4, STEEL, 3)
            part.rect(hx + 3, hy + 3, hx + 4, hy + 3, PORTAL, 4)
            part.rect(hx + 8, hy + 3, hx + 9, hy + 3, PORTAL, 4)
            part.px(hx + 3, hy + 3, PORTAL, 5)
            part.px(hx + 8, hy + 3, PORTAL, 5)
        else:
            part.hline(hx, hx + 12, hy + 3, DARK, 2)
            part.px(hx + 6, hy + 3, STEEL, 4)
    part.outline()
    buf.blit(part, band=3)


# =============================================================== masks

MASKS = [
    dict(id='dust_mask', name='Dust bandana'),
    dict(id='respirator', name='Respirator'),
]


def draw_mask(buf, sk, D):
    d = sk.d
    if d == 'up':
        part = Buf(FW, FH)
        hx, hy = sk.head_x, sk.head_y
        if D['id'] == 'dust_mask':
            part.hline(hx + 1, hx + 11, hy + 8, RED, 2)
            part.rect(hx + 5, hy + 9, hx + 7, hy + 10, RED, 3)
        else:
            part.hline(hx + 1, hx + 11, hy + 8, DARK, 2)
        buf.blit(part, band=3)
        return
    hx, hy = sk.head_x, sk.head_y
    part = Buf(FW, FH)
    g = sk.rig.g
    tpl = HEAD_FRONT[g] if d == 'down' else HEAD_SIDE[g]
    if D['id'] == 'dust_mask':
        for y in range(8, 12):
            for x, ch in enumerate(tpl[y]):
                if ch != '.' and (d == 'down' or x >= 3):
                    s = 3
                    if x <= 3:
                        s = 4
                    if x >= 9 or y == 11:
                        s = 2
                    part.px(hx + x, hy + y, RED, s)
        if d == 'down':
            part.px(hx + 6, hy + 12, RED, 2)
            part.px(hx + 5, hy + 12, RED, 3)
            part.px(hx + 4, hy + 9, LINEN, 5)
            part.px(hx + 8, hy + 10, LINEN, 5)
        else:
            part.px(hx + 6, hy + 10, LINEN, 5)
            part.hline(hx + 1, hx + 2, hy + 8, RED, 2)
    else:
        if d == 'down':
            part.hline(hx, hx + 12, hy + 8, DARK, 2)
            part.rect(hx + 3, hy + 8, hx + 9, hy + 11, DARK, 3)
            part.rect(hx + 4, hy + 8, hx + 5, hy + 9, DARK, 4)
            part.rect(hx + 1, hy + 9, hx + 2, hy + 10, STEEL, 3)
            part.rect(hx + 10, hy + 9, hx + 11, hy + 10, STEEL, 2)
            part.px(hx + 1, hy + 9, STEEL, 5)
            part.hline(hx + 5, hx + 7, hy + 10, DARK, 1)
        else:
            part.hline(hx + 1, hx + 10, hy + 8, DARK, 2)
            part.rect(hx + 7, hy + 8, hx + 11, hy + 11, DARK, 3)
            part.rect(hx + 5, hy + 9, hx + 6, hy + 10, STEEL, 3)
            part.px(hx + 5, hy + 9, STEEL, 5)
            part.px(hx + 8, hy + 8, DARK, 4)
    buf.blit(part, band=3)


# =============================================================== back items

BACKS = [
    dict(id='backpack', name='Field backpack'),
    dict(id='bedroll', name='Bedroll and strap'),
]


def draw_back(buf, sk, D):
    d = sk.d
    rows = sk.torso
    n = len(rows)
    lean = int(sk.pose['lean']) if d == 'side' else 0
    cx = CX + lean
    kind = D['id']
    if kind == 'backpack':
        if d == 'down':
            behind = Buf(FW, FH)
            for i in range(1, min(n, 7)):
                y, x0, x1 = rows[i]
                behind.px(x0 - 1, y, KHAKI, 3)
                behind.px(x1 + 1, y, KHAKI, 2)
            behind.outline()
            buf.blit(behind, band=0)
            straps = Buf(FW, FH)
            for i in range(0, min(n, 6)):
                y, x0, x1 = rows[i]
                straps.px(x0 + 1, y, LEATHER, 3)
                straps.px(x1 - 1, y, LEATHER, 2)
            buf.blit(straps, band=1)
        elif d == 'up':
            pk = Buf(FW, FH)
            y0 = rows[0][0]
            x0, x1 = rows[1][1] + 1, rows[1][2] - 1
            pk.rect(x0, y0 + 1, x1, y0 + 7, KHAKI, 3)
            pk.vline(x0, y0 + 1, y0 + 7, KHAKI, 4)
            pk.vline(x1, y0 + 1, y0 + 7, KHAKI, 2)
            pk.rect(x0, y0 + 1, x1, y0 + 2, KHAKI, 4)
            pk.hline(x0, x1, y0 + 3, KHAKI, 2)
            pk.px(cx, y0 + 3, BRASS, 5)
            pk.rect(x0 + 1, y0 + 5, x1 - 1, y0 + 6, KHAKI, 2)
            pk.hline(x0 + 1, x1 - 1, y0 + 5, KHAKI, 3)
            # bedroll on top
            pk.rect(x0 - 1, y0 - 1, x1 + 1, y0, RED, 3)
            pk.hline(x0 - 1, x1 + 1, y0 - 1, RED, 4)
            pk.px(x0 + 1, y0, LINEN, 4)
            pk.px(x1 - 1, y0, LINEN, 4)
            pk.outline()
            buf.blit(pk, band=2)
        else:
            pk = Buf(FW, FH)
            y0 = rows[0][0]
            x1 = rows[1][1] - 1
            pk.rect(x1 - 4, y0 + 1, x1, y0 + 7, KHAKI, 3)
            pk.vline(x1 - 4, y0 + 1, y0 + 7, KHAKI, 4)
            pk.rect(x1 - 4, y0 + 1, x1, y0 + 2, KHAKI, 4)
            pk.hline(x1 - 4, x1, y0 + 3, KHAKI, 2)
            pk.rect(x1 - 5, y0 + 5, x1 - 4, y0 + 6, KHAKI, 2)
            pk.rect(x1 - 3, y0 - 1, x1, y0, RED, 3)
            pk.px(x1 - 3, y0 - 1, RED, 4)
            pk.outline()
            buf.blit(pk, band=1)
            st = Buf(FW, FH)
            for i in range(0, min(n, 5)):
                y, a, b = rows[i]
                st.px(min(b, a + 1 + i), y, LEATHER, 3)
            buf.blit(st, band=1)
    else:  # bedroll
        y0 = rows[0][0]
        if d == 'down':
            st = Buf(FW, FH)
            for i in range(0, n):
                y, x0, x1 = rows[i]
                st.px(max(x0, min(x1, x1 - i)), y, LEATHER, 3)
            buf.blit(st, band=1)
            roll = Buf(FW, FH)
            y, x0, x1 = rows[min(n - 1, 6)]
            roll.rect(x0 - 2, y, x0 - 1, y + 1, GREEN, 3)
            roll.rect(x1 + 1, y, x1 + 2, y + 1, GREEN, 2)
            roll.outline()
            buf.blit(roll, band=0)
        elif d == 'up':
            roll = Buf(FW, FH)
            y, x0, x1 = rows[min(n - 1, 5)]
            roll.rect(x0 - 2, y, x1 + 2, y + 2, GREEN, 3)
            roll.hline(x0 - 2, x1 + 2, y, GREEN, 4)
            roll.hline(x0 - 2, x1 + 2, y + 2, GREEN, 2)
            roll.vline(x0, y, y + 2, LEATHER, 3)
            roll.vline(x1, y, y + 2, LEATHER, 2)
            for i in range(0, min(n, 5)):
                yy, a, b = rows[i]
                roll.px(max(a, min(b, a + i)), yy, LEATHER, 3)
            roll.outline()
            buf.blit(roll, band=2)
        else:
            roll = Buf(FW, FH)
            y, x0, x1 = rows[min(n - 1, 5)]
            roll.rect(x0 - 3, y, x0 - 1, y + 2, GREEN, 3)
            roll.px(x0 - 3, y, GREEN, 4)
            roll.px(x0 - 2, y + 1, GREEN, 5)
            roll.outline()
            buf.blit(roll, band=1)
            st = Buf(FW, FH)
            for i in range(0, min(n, 6)):
                yy, a, b = rows[i]
                st.px(max(a, b - i), yy, LEATHER, 3)
            buf.blit(st, band=1)


# =============================================================== chest armor and coats

CHESTS = [
    dict(id='fieldhand_jacket', name='Fieldhand jacket'),
    dict(id='harrowhide_coat', name='Harrowhide coat'),
]


def draw_chest(buf, sk, D):
    r, d = sk.rig, sk.d
    lean = int(sk.pose['lean']) if d == 'side' else 0
    cx = CX + lean
    kind = D['id']
    if kind == 'fieldhand_jacket':
        part, rows = _torso_part(sk, LEATHER, hem=1)
        n = len(rows)
        if d == 'down':
            for (y, x0, x1) in rows:
                for x in range(cx - 1, cx + 2):
                    part.erase(x, y)                        # open front shows the top
            for i, (y, x0, x1) in enumerate(rows):
                if i % 2 == 1:
                    part.px(cx - 2, y, LINEN, 5)            # stitching
                    part.px(cx + 2, y, LINEN, 4)
            part.rect(rows[2][1] + 1, rows[2][0], rows[2][1] + 2, rows[3][0], KHAKI, 3)
            part.px(rows[2][1] + 1, rows[2][0], KHAKI, 5)
            by_ = rows[min(n - 1, 6)][0]
            part.hline(rows[min(n - 1, 6)][1], rows[min(n - 1, 6)][2], by_, DARK, 3)
            part.px(cx, by_, BRASS, 5)
            part.px(cx - 1, by_, DARK, 3)
            part.px(cx + 1, by_, DARK, 3)
        elif d == 'up':
            part.hline(rows[1][1] + 1, rows[1][2] - 1, rows[2][0], LEATHER, 2)
            for x in range(rows[2][1] + 2, rows[2][2] - 1, 2):
                part.px(x, rows[2][0], LINEN, 5)
            part.rect(cx - 2, rows[4][0], cx + 1, rows[5][0], KHAKI, 3)
            part.px(cx - 2, rows[4][0], KHAKI, 5)
            by_ = rows[min(n - 1, 6)][0]
            part.hline(rows[min(n - 1, 6)][1], rows[min(n - 1, 6)][2], by_, DARK, 3)
        else:
            for (y, x0, x1) in rows:
                part.erase(x1, y)
            for i, (y, x0, x1) in enumerate(rows):
                if i % 2 == 1:
                    part.px(x1 - 1, y, LINEN, 5)
            by_ = rows[min(n - 1, 6)][0]
            part.hline(rows[min(n - 1, 6)][1], rows[min(n - 1, 6)][2] - 1, by_, DARK, 3)
        # padded shoulders push the silhouette out
        y0, x0, x1 = rows[0]
        if d != 'side':
            part.rect(x0 - 1, y0, x0, y0 + 1, LEATHER, 4)
            part.rect(x1, y0, x1 + 1, y0 + 1, LEATHER, 2)
            part.px(x0 - 1, y0, LEATHER, 5)
        else:
            part.rect(x0, y0 - 1, x0 + 3, y0, LEATHER, 4)
        part.outline()
        buf.blit(part, band=1)
        # short leather caps over the upper arms
        _sleeves(buf, sk, LEATHER, 0.22, cuff=1)
    elif kind == 'harrowhide_coat':
        part, rows = _torso_part(sk, RUST, hem=2)
        n = len(rows)
        # the coat flares and runs down over the thighs
        ly, lx0, lx1 = rows[-1]
        for i in range(1, 6):
            y = ly + i
            grow = 1 if i >= 2 else 0
            if d == 'side':
                x0, x1 = lx0 - grow, lx1 + grow
            else:
                x0, x1 = lx0 - grow, lx1 + grow
            for x in range(x0, x1 + 1):
                s = 3
                if x == x0:
                    s = 4
                elif x == x1:
                    s = 2
                part.px(x, y, RUST, s)
            rows.append((y, x0, x1))
            if d == 'down' and i >= 2:
                part.erase(cx, y)                           # split tails
            if d == 'up' and i >= 3:
                part.erase(cx, y)
        n = len(rows)
        # hide patches
        for i, (y, x0, x1) in enumerate(rows):
            for x in range(x0, x1 + 1):
                g = part.get(x, y)
                if not g:
                    continue
                if ((x * 7 + y * 3) % 11 in (0, 1)) and g[0] == RUST:
                    part.px(x, y, LEATHER, max(1, g[1] - 1))
        if d == 'down':
            for (y, x0, x1) in rows[:9]:
                part.erase(cx, y)
            for i, (y, x0, x1) in enumerate(rows[:9]):
                if i in (2, 4, 6):
                    part.px(cx - 1, y, BONE, 5)            # horn toggles
                    part.px(cx + 1, y, BONE, 4)
            by_ = rows[7][0]
            part.hline(rows[7][1], rows[7][2], by_, DARK, 3)
            part.px(cx - 1, by_, BRASS, 5)
        elif d == 'up':
            for i, (y, x0, x1) in enumerate(rows):
                if 1 <= i <= 9 and i % 2 == 1:
                    part.px(cx, y, BONE, 5)                # spine of bone studs
            by_ = rows[7][0]
            part.hline(rows[7][1], rows[7][2], by_, DARK, 3)
        else:
            for i, (y, x0, x1) in enumerate(rows[:9]):
                if i in (2, 4, 6):
                    part.px(x1, y, BONE, 5)
            by_ = rows[7][0]
            part.hline(rows[7][1], rows[7][2], by_, DARK, 3)
        # heavy fur collar that widens the shoulders
        y0, x0, x1 = rows[0]
        if d == 'side':
            part.rect(x0 - 1, y0 - 1, x1 + 1, y0 + 1, BONE, 3)
            part.hline(x0 - 1, x1 + 1, y0 - 1, BONE, 4)
            part.px(x1 + 1, y0 + 1, BONE, 2)
            part.px(x0 - 1, y0, BONE, 5)
        else:
            part.rect(x0 - 2, y0 - 1, x1 + 2, y0 + 1, BONE, 3)
            part.hline(x0 - 2, x1 + 2, y0 - 1, BONE, 4)
            part.px(x0 - 2, y0, BONE, 5)
            part.px(x0 - 1, y0 - 1, BONE, 5)
            part.px(x1 + 2, y0 + 1, BONE, 2)
            part.px(x1 + 1, y0 + 1, BONE, 2)
            if d == 'down':
                part.rect(cx - 1, y0, cx + 1, y0 + 1, RUST, 1)
                part.px(cx, y0, SKIN, 2)
            for x in range(x0 - 2, x1 + 3, 2):
                part.px(x, y0 + 1, BONE, 2)
        part.outline()
        blit_over(buf, part, sk, y0=ly + 1)                 # the tails hang over armor boots
        _sleeves(buf, sk, RUST, 0.80, cuff=2, cuff_ramp=BONE)


# =============================================================== armor boots

BOOTS = [
    dict(id='fieldhand_boots', name='Fieldhand boots', height=4, sole=DARK, cuff=KHAKI, buckle=True, ramp=LEATHER, over=True),
]


# =============================================================== boss outfits

OUTFITS = [
    dict(id='scarecrow', name='Sunday Scarecrow', boss='Old Harrow'),
]


def draw_outfit(buf, sk, D):
    """Sunday Scarecrow: stitched burlap coat, rope belt, straw bursting from
    every seam, ember buttons, and a crooked wide hat with a crow feather."""
    r, d = sk.rig, sk.d
    lean = int(sk.pose['lean']) if d == 'side' else 0
    cx = CX + lean
    part, rows = _torso_part(sk, BURLAP, hem=2)
    ly, lx0, lx1 = rows[-1]
    for i in range(1, 5):
        y = ly + i
        grow = 1 if i >= 2 else 0
        x0, x1 = lx0 - grow, lx1 + grow
        for x in range(x0, x1 + 1):
            part.px(x, y, BURLAP, 4 if x == x0 else (2 if x == x1 else 3))
        rows.append((y, x0, x1))
    # ragged hem
    hy_, hx0, hx1 = rows[-1]
    for x in range(hx0, hx1 + 1):
        if (x + 1) % 3 == 0:
            part.erase(x, hy_)
        elif x % 3 == 0:
            part.px(x, hy_ + 1, STRAW, 4)
    # weave texture and patches
    for (y, x0, x1) in rows:
        for x in range(x0, x1 + 1):
            g = part.get(x, y)
            if g and g[0] == BURLAP and (x + y) % 2 == 0 and g[1] == 3:
                part.px(x, y, BURLAP, 2 if (x * 3 + y) % 5 == 0 else 3)
    if d == 'down':
        part.rect(cx - 4, rows[3][0], cx - 2, rows[4][0], RED, 3)
        part.px(cx - 4, rows[3][0], RED, 4)
        part.px(cx - 1, rows[4][0], LINEN, 5)
        part.rect(cx + 2, rows[8][0], cx + 3, rows[9][0], GREEN, 3)
        part.px(cx + 1, rows[8][0], LINEN, 5)
        for i in (1, 3, 5):
            part.px(cx, rows[i][0], EMBER, 4)              # ember buttons
            part.px(cx, rows[i][0] + 1, EMBER, 2)
        by_ = rows[7][0]
        part.hline(rows[7][1], rows[7][2], by_, STRAW, 2)
        part.px(cx + 1, by_, STRAW, 5)
        part.vline(cx + 1, by_ + 1, by_ + 3, STRAW, 3)
        # straw at the collar
        y0 = rows[0][0]
        for x in (cx - 3, cx - 1, cx + 2, cx + 4):
            part.px(x, y0 - 1, STRAW, 4)
        part.hline(cx - 3, cx + 3, y0, STRAW, 3)
        part.px(cx, y0, SKIN, 2)
    elif d == 'up':
        part.rect(cx - 1, rows[3][0], cx + 2, rows[5][0], RED, 3)
        part.px(cx - 1, rows[3][0], RED, 4)
        for x in (cx - 2, cx + 3):
            part.px(x, rows[4][0], LINEN, 5)
        part.rect(cx - 4, rows[8][0], cx - 3, rows[9][0], GREEN, 3)
        by_ = rows[7][0]
        part.hline(rows[7][1], rows[7][2], by_, STRAW, 2)
        y0 = rows[0][0]
        part.hline(cx - 3, cx + 3, y0, STRAW, 3)
        for x in (cx - 3, cx, cx + 3):
            part.px(x, y0 - 1, STRAW, 4)
    else:
        part.rect(cx - 1, rows[3][0], cx, rows[4][0], RED, 3)
        for i in (1, 3, 5):
            part.px(rows[i][2], rows[i][0], EMBER, 4)
        by_ = rows[7][0]
        part.hline(rows[7][1], rows[7][2], by_, STRAW, 2)
        y0 = rows[0][0]
        part.hline(rows[0][1], rows[0][2], y0, STRAW, 3)
        part.px(rows[0][1], y0 - 1, STRAW, 4)
        part.px(rows[0][2], y0 - 1, STRAW, 4)
    part.outline()
    blit_over(buf, part, sk, y0=ly + 1)                     # the coat hangs over armor boots
    _sleeves(buf, sk, BURLAP, 0.80, cuff=2, cuff_ramp=STRAW)
    # straw bursting from the cuffs
    for n in ('L', 'R'):
        pix = sk.arms[n]
        if not pix:
            continue
        far = d == 'side' and n == 'L'
        cuff = [(x, y) for (x, y, t, u) in pix if 0.74 <= t <= 0.80]
        st = Buf(FW, FH)
        for (x, y) in cuff[:2]:
            st.px(x + (-1 if n == 'L' else 1), y, STRAW, 5)
        if far:
            band = 0 if not sk.pose.get('armL_front_side', False) else 2
        else:
            band = 2 if sk.pose.get('arm%s_front' % n, True) else 0
        buf.blit(st, band=band)

    # the hat: wide, crooked, patched, with a crow feather
    hx, hy = sk.head_x, sk.head_y
    hat = Buf(FW, FH)
    if d == 'side':
        hat.rect(hx - 4, hy + 1, hx + 15, hy + 2, DARK, 3)
        hat.hline(hx - 4, hx + 15, hy + 1, DARK, 4)
        hat.hline(hx - 3, hx + 14, hy + 3, DARK, 1)
        hat.rect(hx + 1, hy - 3, hx + 9, hy, DARK, 3)
        hat.rect(hx + 1, hy - 5, hx + 7, hy - 4, DARK, 3)
        hat.rect(hx, hy - 7, hx + 4, hy - 6, DARK, 3)
        hat.rect(hx - 2, hy - 8, hx + 1, hy - 8, DARK, 2)
        hat.hline(hx + 1, hx + 9, hy, RED, 3)
        hat.px(hx + 6, hy - 2, BURLAP, 4)
        hat.px(hx + 7, hy - 2, BURLAP, 3)
        hat.px(hx + 2, hy - 4, DARK, 5)
        hat.line(hx + 8, hy - 1, hx + 12, hy - 6, INK, 2)
        hat.px(hx + 12, hy - 6, STEEL, 4)
        for x in (hx - 2, hx + 2, hx + 13):
            hat.px(x, hy + 3, STRAW, 4)
    else:
        hat.rect(hx - 4, hy + 1, hx + 16, hy + 2, DARK, 3)
        hat.hline(hx - 4, hx + 16, hy + 1, DARK, 4)
        hat.hline(hx - 3, hx + 15, hy + 3, DARK, 1)
        hat.rect(hx + 2, hy - 3, hx + 10, hy, DARK, 3)
        hat.rect(hx + 3, hy - 5, hx + 9, hy - 4, DARK, 3)
        hat.rect(hx + 5, hy - 7, hx + 9, hy - 6, DARK, 3)
        hat.rect(hx + 8, hy - 8, hx + 11, hy - 8, DARK, 2)
        hat.vline(hx + 10, hy - 3, hy, DARK, 2)
        hat.hline(hx + 2, hx + 10, hy, RED, 3)
        hat.px(hx + 10, hy, RED, 2)
        hat.rect(hx + 3, hy - 2, hx + 4, hy - 2, BURLAP, 4)
        hat.px(hx + 4, hy - 4, DARK, 5)
        hat.px(hx + 5, hy - 6, DARK, 5)
        if d == 'down':
            hat.px(hx + 6, hy, EMBER, 4)
        hat.line(hx + 1, hy - 1, hx - 3, hy - 6, INK, 2)
        hat.px(hx - 3, hy - 6, STEEL, 4)
        for x in (hx - 1, hx + 3, hx + 9, hx + 13):
            hat.px(x, hy + 3, STRAW, 4)
    hat.outline()
    buf.blit(hat, band=3)
