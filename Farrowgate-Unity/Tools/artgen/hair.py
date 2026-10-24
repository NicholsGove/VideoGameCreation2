"""Hair styles. Each style lists, per direction, which pixels are hair
(relative to the top-left of the 13 x 12 head) and which sit behind the
body. Shading, shine and the selective outline are applied afterwards so
every style gets the same treatment."""
import math
from core import *
from character import *

HAIR_STYLES = ['cropped', 'side_swept', 'buzz', 'mohawk', 'curly', 'afro',
               'shoulder', 'bob', 'bun', 'ponytail', 'braid', 'locs']
HAIR_NAMES = ['Cropped', 'Side-swept', 'Buzz cut', 'Mohawk', 'Curly mop', 'Afro',
              'Shoulder length', 'Bob', 'Top bun', 'Ponytail', 'Long braid', 'Locs']

CAP = {
    'down': {-1: [(3, 9)], 0: [(1, 11)], 1: [(0, 12)], 2: [(0, 12)]},
    'side': {-1: [(2, 8)], 0: [(0, 9)], 1: [(-1, 10)], 2: [(-1, 10)], 3: [(-1, 3)], 4: [(-1, 3)], 5: [(-1, 2)], 6: [(0, 2)]},
    'up': {-1: [(3, 9)], 0: [(1, 11)], 1: [(0, 12)], 2: [(0, 12)], 3: [(0, 12)], 4: [(0, 12)], 5: [(0, 12)], 6: [(0, 12)], 7: [(1, 11)]},
}


def _spans(d, extra=None, cap=True):
    rows = {}
    if cap:
        for k, v in CAP[d].items():
            rows[k] = list(v)
    if extra:
        for k, v in extra.items():
            rows.setdefault(k, [])
            rows[k] = rows[k] + list(v)
    return rows


def _disk(cx, cy, rx, ry, keep=None):
    rows = {}
    for y in range(int(cy - ry - 1), int(cy + ry + 2)):
        xs = [x for x in range(int(cx - rx - 1), int(cx + rx + 2))
              if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0 and (keep is None or keep(x, y))]
        for x in xs:
            rows.setdefault(y, []).append((x, x))
    return rows


def style_pixels(style, d, g):
    """Returns (front_rows, behind_rows, extras). extras is a list of
    (x, y, ramp, shade) accents such as ties and beads."""
    F, B, X = {}, {}, []
    if style == 'cropped':
        if d == 'down':
            F = _spans(d, {-2: [(4, 8)], 3: [(0, 2), (4, 6), (10, 12)], 4: [(0, 0), (12, 12)], 5: [(0, 0)]})
        elif d == 'side':
            F = _spans(d, {-2: [(3, 7)], 3: [(4, 9)], 4: [(4, 5), (8, 9)], 5: [(3, 4)]})
        else:
            F = _spans(d, {-2: [(4, 8)], 8: [(2, 10)]})
    elif style == 'side_swept':
        if d == 'down':
            F = _spans(d, {-2: [(4, 10)], -1: [(2, 11)], 0: [(1, 12)], 1: [(0, 13)], 2: [(0, 13)],
                           3: [(0, 1), (5, 13)], 4: [(0, 0), (8, 13)], 5: [(11, 13)], 6: [(12, 13)]}, cap=False)
        elif d == 'side':
            F = _spans(d, {-2: [(3, 9)], 2: [(-1, 11)], 3: [(4, 11)], 4: [(7, 11)], 5: [(10, 11)]})
        else:
            F = _spans(d, {-2: [(3, 8)], 8: [(3, 9)]})
            F[3] = [(-1, 12)]
            F[4] = [(-1, 12)]
    elif style == 'buzz':
        if d == 'down':
            F = {0: [(3, 9)], 1: [(1, 11)], 2: [(0, 12)], 3: [(0, 0), (12, 12)]}
        elif d == 'side':
            F = {0: [(2, 8)], 1: [(0, 10)], 2: [(0, 10)], 3: [(0, 4)], 4: [(0, 3)], 5: [(0, 2)]}
        else:
            F = {0: [(3, 9)], 1: [(1, 11)], 2: [(0, 12)], 3: [(0, 12)], 4: [(0, 12)], 5: [(0, 12)], 6: [(1, 11)]}
    elif style == 'mohawk':
        if d == 'down':
            F = {-5: [(6, 6)], -4: [(5, 7)], -3: [(5, 7)], -2: [(5, 7)], -1: [(5, 7)], 0: [(4, 8)], 1: [(4, 8)], 2: [(5, 7)]}
        elif d == 'side':
            F = {-5: [(2, 3), (6, 7)], -4: [(1, 8)], -3: [(0, 9)], -2: [(0, 9)], -1: [(0, 9)], 0: [(0, 9)], 1: [(-1, 1)], 2: [(-1, 0)], 3: [(-1, 0)]}
        else:
            F = {-5: [(6, 6)], -4: [(5, 7)], -3: [(5, 7)], -2: [(5, 7)], -1: [(5, 7)], 0: [(5, 7)], 1: [(5, 7)], 2: [(5, 7)], 3: [(5, 7)], 4: [(5, 7)], 5: [(5, 7)], 6: [(6, 6)]}
    elif style == 'curly':
        if d == 'down':
            F = {-3: [(4, 5), (8, 9)], -2: [(2, 10)], -1: [(1, 11)], 0: [(0, 12)], 1: [(-1, 13)], 2: [(-1, 13)],
                 3: [(-1, 2), (4, 5), (8, 9), (11, 13)], 4: [(-1, 0), (12, 13)], 5: [(-1, -1), (13, 13)]}
        elif d == 'side':
            F = {-3: [(2, 3), (6, 7)], -2: [(1, 9)], -1: [(0, 10)], 0: [(-1, 10)], 1: [(-2, 11)], 2: [(-2, 11)],
                 3: [(-2, 3), (5, 6), (9, 11)], 4: [(-2, 3)], 5: [(-2, 2)], 6: [(-1, 2)], 7: [(0, 1)]}
        else:
            F = {-3: [(4, 5), (8, 9)], -2: [(2, 10)], -1: [(1, 11)], 0: [(0, 12)], 1: [(-1, 13)], 2: [(-1, 13)], 3: [(-1, 13)],
                 4: [(-1, 13)], 5: [(-1, 13)], 6: [(0, 12)], 7: [(0, 12)], 8: [(1, 2), (4, 8), (10, 11)]}
    elif style == 'afro':
        if d == 'down':
            F = _disk(6, 1.5, 9.4, 8.2, keep=lambda x, y: not (y >= 3 and 1 <= x <= 11) and y <= 8)
        elif d == 'side':
            F = _disk(4.2, 1.5, 9.0, 8.2, keep=lambda x, y: not (y >= 3 and x >= 5) and y <= 9)
        else:
            F = _disk(6, 2.0, 9.4, 8.6, keep=lambda x, y: y <= 10)
    elif style == 'shoulder':
        if d == 'down':
            F = _spans(d, {-2: [(4, 8)], 3: [(0, 4), (8, 12)], 4: [(0, 2), (10, 12)]})
            for y in range(1, 14):
                F.setdefault(y, [])
                F[y] += [(-1, 0 if y < 9 else 1), (12 if y < 9 else 11, 13)]
            F[14] = [(-1, 1), (11, 13)]
            for y in range(9, 14):
                B[y] = [(1, 11)]
        elif d == 'side':
            F = _spans(d, {-2: [(3, 7)], 3: [(4, 9)], 4: [(7, 9)]})
            for y in range(3, 15):
                F.setdefault(y, [])
                F[y] += [(-2 if y > 4 else -1, 3 if y < 7 else 2)]
            F[15] = [(-1, 2)]
        else:
            F = _spans(d, {-2: [(4, 8)]})
            for y in range(1, 15):
                F[y] = [(-1, 13)]
            F[15] = [(0, 12)]
            F[16] = [(1, 3), (5, 7), (9, 11)]
    elif style == 'bob':
        if d == 'down':
            F = _spans(d, {-2: [(4, 8)], 3: [(0, 12)], 4: [(0, 3), (6, 6), (9, 12)]})
            for y in range(1, 10):
                F.setdefault(y, [])
                F[y] += [(-1, 1 if y > 4 else 0), (11 if y > 4 else 12, 13)]
            F[10] = [(0, 1), (11, 12)]
        elif d == 'side':
            F = _spans(d, {-2: [(3, 7)], 3: [(4, 10)], 4: [(8, 10)]})
            for y in range(3, 10):
                F.setdefault(y, [])
                F[y] += [(-2, 4)]
            F[10] = [(-1, 4)]
        else:
            F = _spans(d, {-2: [(4, 8)]})
            for y in range(1, 10):
                F[y] = [(-1, 13)]
            F[10] = [(0, 12)]
    elif style == 'bun':
        bun = {-6: [(5, 7)], -5: [(4, 8)], -4: [(4, 8)], -3: [(4, 8)], -2: [(5, 7)]}
        if d == 'down':
            F = _spans(d, {3: [(0, 1), (11, 12)], 4: [(0, 0), (12, 12)]})
            F.update(bun)
        elif d == 'side':
            F = _spans(d, {3: [(4, 6)]})
            F.update({-5: [(-1, 1)], -4: [(-2, 2)], -3: [(-2, 2)], -2: [(-2, 2)], 0: [(-2, 9)]})
            F[-1] = [(-1, 8)]
        else:
            F = _spans(d, {8: [(3, 9)]})
            F.update(bun)
        X = [(6 if d != 'side' else 0, -2, RED, 3)]
    elif style == 'ponytail':
        if d == 'down':
            F = _spans(d, {-2: [(4, 8)], 3: [(0, 3), (9, 12)], 4: [(0, 1), (11, 12)]})
            for y in range(4, 13):
                B[y] = [(12, 14 if y < 11 else 13)]
        elif d == 'side':
            F = _spans(d, {-2: [(3, 7)], 3: [(4, 9)], 4: [(8, 9)]})
            F.update({1: [(-1, 10), (-4, -3)], 2: [(-1, 10), (-5, -2)]})
            for y in range(3, 12):
                F.setdefault(y, [])
                F[y] += [(-5, -3)]
            F[12] = [(-4, -3)]
            X = [(-2, 2, RED, 3), (-2, 1, RED, 4)]
        else:
            F = _spans(d, {-2: [(4, 8)], 8: [(2, 10)]})
            for y in range(3, 14):
                F.setdefault(y, [])
            X = [(5, 2, RED, 3), (6, 2, RED, 4), (7, 2, RED, 2)]
            for y in range(9, 15):
                F.setdefault(y, [])
                F[y] += [(5, 7)]
            F[15] = [(6, 6)]
    elif style == 'braid':
        if d == 'down':
            F = _spans(d, {-2: [(4, 8)], 3: [(0, 2), (4, 5), (10, 12)], 4: [(0, 0), (12, 12)]})
            for y in range(1, 9):
                F.setdefault(y, [])
                F[y] += [(12, 13)]
            for y in range(9, 19):
                F[y] = [(10, 11)]
            X = [(10, 19, RED, 3), (11, 19, RED, 2)]
            F[19] = []
            F[20] = [(10, 11)]
        elif d == 'side':
            F = _spans(d, {-2: [(3, 7)], 3: [(4, 9)], 4: [(8, 9)]})
            for y in range(6, 18):
                F.setdefault(y, [])
                F[y] += [(-2, -1)]
            X = [(-2, 18, RED, 3), (-1, 18, RED, 2)]
            F[19] = [(-2, -1)]
        else:
            F = _spans(d, {-2: [(4, 8)], 8: [(2, 10)]})
            for y in range(8, 19):
                F.setdefault(y, [])
                F[y] += [(5, 7)] if y < 17 else [(6, 7)]
            X = [(6, 19, RED, 3), (7, 19, RED, 2)]
            F[20] = [(6, 7)]
    elif style == 'locs':
        if d == 'down':
            F = _spans(d, {-2: [(3, 9)], 3: [(0, 1), (11, 12)]})
            for y in range(3, 14):
                F.setdefault(y, [])
                F[y] += [(-2, -2), (0, 0), (12, 12), (14, 14)] if y > 4 else [(-1, 0), (12, 13)]
            for y in range(9, 15):
                B[y] = [(2, 2), (4, 4), (6, 6), (8, 8), (10, 10)]
            X = [(-2, 14, BRASS, 5), (0, 14, BRASS, 4), (12, 14, BRASS, 5), (14, 14, BRASS, 4)]
        elif d == 'side':
            F = _spans(d, {-2: [(2, 8)], 3: [(4, 7)]})
            for y in range(4, 14):
                F.setdefault(y, [])
                F[y] += [(-3, -3), (-1, -1), (1, 1), (3, 3)]
            X = [(-3, 14, BRASS, 5), (-1, 14, BRASS, 4), (1, 14, BRASS, 5), (3, 14, BRASS, 4)]
        else:
            F = _spans(d, {-2: [(3, 9)]})
            for y in range(8, 15):
                F[y] = [(x, x) for x in range(-1, 14, 2)]
            X = [(x, 15, BRASS, 5 if x < 6 else 4) for x in range(-1, 14, 2)]
    return F, B, X


def _head_mask(d, g):
    tpl = HEAD_FRONT[g] if d == 'down' else (HEAD_SIDE[g] if d == 'side' else HEAD_BACK)
    return set((x, y) for y, row in enumerate(tpl) for x, ch in enumerate(row) if ch != '.')


def draw_hair(buf, sk, style):
    r, d = sk.rig, sk.d
    hx, hy = sk.head_x, sk.head_y
    F, Bk, X = style_pixels(style, d, r.g)
    head = _head_mask(d, r.g)

    def build(rows):
        part = Buf(FW, FH)
        pts = set()
        for y, spans in rows.items():
            for (x0, x1) in spans:
                for x in range(x0, x1 + 1):
                    pts.add((x, y))
        if not pts:
            return part, pts
        ys = [p[1] for p in pts]
        ymin = min(ys)
        for (x, y) in pts:
            s = 3
            width_c = 6 if d != 'side' else 4.5
            if x - width_c >= 3.5:
                s = 2                                   # away from the light
            if (x, y + 1) not in pts and y > 2:
                s = min(s, 2)                           # tips
            if (x - 1, y) not in pts and (x, y - 1) in pts and x < width_c:
                s = max(s, 4)                           # lit edge
            if style in ('curly', 'afro') and (x * 3 + y * 5) % 7 == 0:
                s = max(1, s - 1)
            if style in ('curly', 'afro') and (x * 5 + y * 3) % 11 == 0 and x < width_c + 2:
                s = min(5, s + 1)
            if style == 'buzz':
                s = 2 if (x + y) % 2 == 0 else 3
            if style in ('braid',) and y >= 9 and d != 'side' or (style == 'braid' and d == 'side' and y >= 6 and x < 0):
                s = 4 if y % 2 == 0 else 2
            if style == 'locs' and y > 4 and (y % 3 == 0):
                s = 2
            if d == 'up' and style in ('shoulder', 'bob') and y >= 5:
                # seen from behind, long hair falls in strands
                if x % 3 == 0:
                    s = min(s, 2)
                elif x % 3 == 1 and x < width_c + 1 and y % 5 != 0:
                    s = max(s, 4)
            part.px(hx + x, hy + y, HAIR, s)
        # shine: a short bright arc on the upper left
        if style not in ('buzz', 'curly', 'afro'):
            sy = ymin + 2 if (ymin + 2) <= 1 else 1
            sx0 = 3 if d != 'side' else 2
            for i, x in enumerate(range(sx0, sx0 + 4)):
                if (x, sy) in pts:
                    part.px(hx + x, hy + sy, HAIR, 5 if 0 < i < 3 else 4)
            if (sx0 - 1, sy + 1) in pts:
                part.px(hx + sx0 - 1, hy + sy + 1, HAIR, 4)
            if (sx0 + 4, sy - 1) in pts:
                part.px(hx + sx0 + 4, hy + sy - 1, HAIR, 4)
        elif style in ('curly', 'afro'):
            for (x, y) in pts:
                dxx, dyy = x - 2.5, y - (ymin + 2.5)
                if dxx * dxx + dyy * dyy < 5 and (x + y) % 2 == 0:
                    part.px(hx + x, hy + y, HAIR, 5)
        return part, pts

    front, pts = build(F)
    # shadow the fringe casts on the forehead
    for (x, y) in pts:
        if (x, y + 1) not in pts and (x, y + 1) in head and 2 <= y + 1 <= 6 and d != 'up':
            front.px(hx + x, hy + y + 1, SKIN, 2)
    import numpy as np
    mask = np.zeros((FH, FW), bool)
    for (x, y) in head:
        if 0 <= hx + x < FW and 0 <= hy + y < FH:
            mask[hy + y, hx + x] = True
    # selective outline: only where hair meets the outside world, not the face
    front.outline(only_ramp=[HAIR], skip_mask=mask)
    for (x, y, rr, ss) in X:
        front.px(hx + x, hy + y, rr, ss)
    buf.blit(front, band=3)
    if Bk:
        back, _ = build(Bk)
        back.outline()
        buf.blit(back, band=0)
