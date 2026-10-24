"""Modular character sprites.

A character is never drawn as one picture. Each frame is built from a small
skeleton (where the head, shoulders, hands, hips and feet are for this pose)
and every layer (body, face, hair, top, pants, shoes, armor, accessories)
draws itself onto that skeleton into its own buffer. Because all layers read
the same skeleton, any top fits any pants on any body in any animation frame.

Frame: 32 x 48 pixels, feet on row 43, centre column 16.
Directions: 'down' (towards the camera), 'side' (facing right; left is a
mirror at runtime) and 'up' (away from the camera).
Bands (draw order inside a frame): 0 behind the body, 1 legs and torso,
2 arms and things held in front, 3 head.
"""
import math
from core import *

FW, FH = 32, 48
CX = 16
FEET_Y = 43
DIRS = ['down', 'side', 'up']


class Rig:
    def __init__(self, gender, build):
        self.g = gender          # 'm' or 'f'
        self.build = build       # 0 slim, 1 average, 2 broad
        if gender == 'm':
            self.th = [4, 5, 5][build]        # half torso width at the shoulders
            self.arm_w = [2, 2, 3][build]
            self.hip = [3, 4, 4][build]       # half width at the hips
            self.waist = [3, 4, 5][build]
        else:
            self.th = [3, 3, 4][build]
            self.arm_w = 2
            self.hip = [3, 4, 4][build]
            self.waist = [2, 2, 3][build]
        self.leg_w = 3
        self.key = '%s%d' % (gender, build)


def default_pose():
    return {
        'bob': 0, 'head_dx': 0, 'head_dy': 0, 'lean': 0,
        # per leg: foot dx, lift (pixels off the ground), knee push
        'legL': (0, 0, 0), 'legR': (0, 0, 0),
        # per arm: hand dx, hand dy relative to the rest position, elbow push, in front (band 2) or behind (band 0)
        'armL': (0, 0, 0), 'armR': (0, 0, 0),
        'armL_front': True, 'armR_front': True,
        'squash': 0,          # lowers the whole upper body (crouch)
        'blink': False,
    }


class Skel:
    """Pixel lists for one pose in one direction. Limb pixels carry (x, y, t,
    u) where t runs 0..1 down the limb and u is the column across it."""

    def __init__(self, rig, pose, d):
        self.rig, self.pose, self.d = rig, pose, d
        p = pose
        self.by = int(p['bob']) + int(p['squash'])
        self.head_x = CX - 6 + int(p['head_dx'])
        self.head_y = 13 + self.by + int(p['head_dy'])
        self.sh_y = 25 + self.by
        self.hip_y = 33 + int(p['squash'] * 0.5)
        if d == 'side':
            self.head_x = CX - 6 + int(p['head_dx']) + int(p['lean'])
        self._torso()
        self._legs()
        self._arms()

    # ---- torso rows: list of (y, x0, x1)
    def _torso(self):
        r, p = self.rig, self.pose
        rows = []
        n = self.hip_y - self.sh_y        # rows from shoulder to just above the pelvis
        for i in range(n):
            y = self.sh_y + i
            f = i / max(1, n - 1)
            lean = int(round(p['lean'] * (1 - f)))
            if self.d == 'side':
                half_l, half_r = (3, 2) if r.g == 'm' else (2, 2)
                if r.build == 2:
                    half_l += 1
                if i == 0:
                    half_l -= 1
                if r.g == 'f' and 0.25 < f < 0.6:
                    half_r += 1           # bust in profile
                if r.g == 'f' and f > 0.6 and f < 0.85:
                    half_l -= 1           # small of the back
                if r.g == 'm' and r.build == 2 and f > 0.5:
                    half_r += 1           # belly
                rows.append((y, CX - half_l + lean, CX + half_r + lean))
                continue
            half = r.th
            if i == 0:
                half -= 1                 # sloped shoulders
            if r.g == 'm':
                if f > 0.6:
                    half = max(r.waist, r.th - 1)
            else:
                if 0.35 < f <= 0.7:
                    half = r.waist
                elif f > 0.7:
                    half = min(r.hip, r.waist + 1)
            rows.append((y, CX - half + lean, CX + half + lean))
        self.torso = rows
        # pelvis: two rows the pants own
        prow = []
        for i in range(2):
            y = self.hip_y + i
            if self.d == 'side':
                prow.append((y, CX - 2, CX + 2))
            else:
                prow.append((y, CX - r.hip, CX + r.hip))
        self.pelvis = prow

    def _limb(self, pts, w, anchor):
        """Stamp w-wide squares along a polyline. anchor: -1 grows left of
        the path, 0 centred, 1 grows right."""
        out = {}
        total = 0.0
        segs = []
        for a, b in zip(pts[:-1], pts[1:]):
            L = math.hypot(b[0] - a[0], b[1] - a[1])
            segs.append((a, b, L))
            total += L
        acc = 0.0
        for a, b, L in segs:
            n = int(L * 2) + 1
            for i in range(n + 1):
                tt = i / max(1, n)
                x = a[0] + (b[0] - a[0]) * tt
                y = a[1] + (b[1] - a[1]) * tt
                t = (acc + L * tt) / max(0.001, total)
                xi, yi = int(round(x)), int(round(y))
                for u in range(w):
                    if anchor < 0:
                        px = xi - (w - 1) + u
                    elif anchor > 0:
                        px = xi + u
                    else:
                        px = xi - w // 2 + u
                    key = (px, yi)
                    if key not in out or out[key][0] > t:
                        out[key] = (t, u)
            acc += L
        return [(x, y, t, u) for (x, y), (t, u) in out.items()]

    def _legs(self):
        r, p = self.rig, self.pose
        top = self.hip_y + 2
        self.legs = {}
        self.feet = {}
        if self.d == 'side':
            # near leg is 'R' (drawn in band 1), far leg is 'L' (band 0)
            for name, hipx in (('L', CX - 1), ('R', CX)):
                fdx, lift, knee = p['leg' + name]
                ankle_y = FEET_Y - 3 - lift
                fx = hipx + fdx
                pts = [(hipx, top), (hipx + fdx * 0.5 + knee, (top + ankle_y) / 2.0), (fx, ankle_y)]
                self.legs[name] = self._limb(pts, r.leg_w, 0)
                self.feet[name] = (fx, FEET_Y - lift)
        else:
            for name, hipx in (('L', CX - 2), ('R', CX + 2)):
                fdx, lift, knee = p['leg' + name]
                ankle_y = FEET_Y - 3 - lift
                fx = hipx + fdx
                pts = [(hipx, top), (fx, ankle_y)]
                self.legs[name] = self._limb(pts, r.leg_w, 0)
                self.feet[name] = (fx, FEET_Y - lift)

    def _arms(self):
        r, p = self.rig, self.pose
        self.arms = {}
        self.hands = {}
        sy = self.sh_y + 1
        rest_len = 8
        if self.d == 'side':
            lean = int(p['lean'])
            for name in ('L', 'R'):
                hdx, hdy, elbow = p['arm' + name]
                sx = CX + lean
                hx, hy = sx + hdx, sy + rest_len + hdy
                pts = [(sx, sy), ((sx + hx) / 2.0 - elbow, (sy + hy) / 2.0), (hx, hy)]
                self.arms[name] = self._limb(pts, r.arm_w, 0)
                self.hands[name] = (hx, hy)
        else:
            y0, x0, x1 = self.torso[1]
            for name, sx, anchor, sign in (('L', x0 - 1, -1, -1), ('R', x1 + 1, 1, 1)):
                hdx, hdy, elbow = p['arm' + name]
                hx, hy = sx + hdx, sy + rest_len + hdy
                pts = [(sx, sy), ((sx + hx) / 2.0 + sign * elbow, (sy + hy) / 2.0), (hx, hy)]
                self.arms[name] = self._limb(pts, r.arm_w, anchor)
                self.hands[name] = (hx, hy)


# --------------------------------------------------------------- heads

HEAD_W, HEAD_H = 13, 12
HEAD_FRONT = {
    'm': ["....33333....",
          "..334444333..",
          ".34444444333.",
          "3444444433332",
          "3444444333332",
          "3444443333332",
          "3444433333322",
          "3444333333322",
          "3343333333322",
          ".33333333322.",
          ".33333333222.",
          "...3332222..."],
    'f': ["....33333....",
          "..334444333..",
          ".34444444333.",
          "3444444433332",
          "3444444333332",
          "3444443333332",
          "3444433333322",
          "3444333333322",
          "3343333333322",
          ".33333333322.",
          "..333333322..",
          "....33222...."],
}
HEAD_SIDE = {
    'm': ["...333333...",
          ".3444444433.",
          "34444444433.",
          "34444444433.",
          "33444444433.",
          "33344444433.",
          "33344444333.",
          "333344443333",
          "233344433322",
          ".2333333332.",
          ".2233333322.",
          "...2233322.."],
    'f': ["...333333...",
          ".3444444433.",
          "34444444433.",
          "34444444433.",
          "33444444433.",
          "33344444433.",
          "33344444333.",
          "333344443333",
          "23334443332.",
          ".233333332..",
          "..23333322..",
          "....23322..."],
}
HEAD_BACK = ["....33333....",
             "..333333333..",
             ".33333333333.",
             "3333333333332",
             "3333333333332",
             "3333333333322",
             "3333333333322",
             "3333333333322",
             "3333333333322",
             ".33333333322.",
             "..333333222..",
             "....22222...."]

SKIN_LEG = {'1': (SKIN, 1), '2': (SKIN, 2), '3': (SKIN, 3), '4': (SKIN, 4), '5': (SKIN, 5)}


def draw_head(buf, sk):
    """Bare head (skin only) with ears and neck."""
    r, d = sk.rig, sk.d
    hx, hy = sk.head_x, sk.head_y
    part = Buf(FW, FH)
    ny = hy + HEAD_H
    lean = int(sk.pose['lean']) if d == 'side' else 0
    part.rect(CX - 1 + lean, ny - 1, CX + 1 + lean, ny, SKIN, 2)
    if d == 'down':
        part.stamp(hx, hy, HEAD_FRONT[r.g], SKIN_LEG)
        part.px(hx - 1, hy + 6, SKIN, 3)
        part.px(hx - 1, hy + 7, SKIN, 2)
        part.px(hx + 13, hy + 6, SKIN, 2)
        part.px(hx + 13, hy + 7, SKIN, 2)
    elif d == 'side':
        part.stamp(hx, hy, HEAD_SIDE[r.g], SKIN_LEG)
        part.px(hx + 3, hy + 6, SKIN, 2)
        part.px(hx + 3, hy + 7, SKIN, 2)
        part.px(hx + 4, hy + 7, SKIN, 4)
        part.px(hx + 4, hy + 6, SKIN, 3)
    else:
        part.stamp(hx, hy, HEAD_BACK, SKIN_LEG)
        part.px(hx - 1, hy + 6, SKIN, 3)
        part.px(hx - 1, hy + 7, SKIN, 2)
        part.px(hx + 13, hy + 6, SKIN, 2)
        part.px(hx + 13, hy + 7, SKIN, 2)
    part.outline()
    buf.blit(part, band=3)


FACE_NAMES = {
    'm': ['Open', 'Stubble', 'Scarred', 'Bearded'],
    'f': ['Bright', 'Freckled', 'Sharp', 'Weathered'],
}
EYE_STYLE = {'m': 'F', 'f': 'F'}


def _eye(part, x, y, mirror, style, blink):
    """One eye, 2 px wide. (x, y) is the outer-top pixel of the eye itself;
    the lid sits on the row above."""
    xo, xi = (x + 1, x) if mirror else (x, x + 1)      # outer and inner columns
    LID = (INK, 1)
    part.px(xo, y - 1, *LID)
    part.px(xi, y - 1, *LID)
    if blink:
        part.px(xo, y, SKIN, 2)
        part.px(xi, y, SKIN, 2)
        if style in ('B', 'C', 'D', 'E', 'F'):
            part.px(xo, y - 1, SKIN, 3)
            part.px(xi, y - 1, SKIN, 3)
            part.px(xo, y, *LID)
            part.px(xi, y, *LID)
        return
    if style == 'A':
        part.px(xo, y, EYEWHITE, 4)
        part.px(xi, y, IRIS, 2)
    elif style == 'B':
        part.px(xo, y, EYEWHITE, 5)
        part.px(xo, y + 1, EYEWHITE, 3)
        part.px(xi, y, INK, 0)
        part.px(xi, y + 1, IRIS, 3)
    elif style == 'C':
        part.px(xo, y, IRIS, 2)
        part.px(xi, y, INK, 0)
        part.px(xo, y + 1, IRIS, 4)
        part.px(xi, y + 1, IRIS, 3)
    elif style == 'D':
        part.px(xo, y, IRIS, 3)
        part.px(xi, y, INK, 0)
        part.px(xo, y + 1, IRIS, 4)
        part.px(xi, y + 1, INK, 0)
    elif style == 'F':
        part.px(xo, y, EYEWHITE, 5)
        part.px(xo, y + 1, EYEWHITE, 3)
        part.px(xi, y, IRIS, 1)
        part.px(xi, y + 1, IRIS, 3)
    elif style == 'E':
        part.px(xo, y, EYEWHITE, 5)
        part.px(xi, y, INK, 0)
        part.px(xo, y + 1, IRIS, 4)
        part.px(xi, y + 1, IRIS, 2)


def draw_face(buf, sk, face, eye_style=None):
    r, d, p = sk.rig, sk.d, sk.pose
    if d == 'up':
        return
    hx, hy = sk.head_x, sk.head_y
    part = Buf(FW, FH)
    g = r.g
    blink = p.get('blink', False)
    style = eye_style or EYE_STYLE[g]
    tall = style != 'A'
    LID = (INK, 1)
    if d == 'down':
        ey = hy + 7
        _eye(part, hx + 3, ey, False, style, blink)
        _eye(part, hx + 8, ey, True, style, blink)
        if g == 'm':
            by_ = hy + 5 if not tall else hy + 5
            if face == 1:
                part.hline(hx + 2, hx + 4, by_, HAIR, 1)
                part.hline(hx + 8, hx + 10, by_, HAIR, 1)
            elif face == 2:
                part.hline(hx + 3, hx + 4, by_, HAIR, 1)
                part.hline(hx + 8, hx + 9, by_ - 1, HAIR, 1)
            else:
                part.hline(hx + 3, hx + 4, by_, HAIR, 1)
                part.hline(hx + 8, hx + 9, by_, HAIR, 1)
            ny = hy + 8 + (1 if tall else 0)
            part.px(hx + 6, ny, SKIN, 2)
            part.hline(hx + 5, hx + 7, hy + 10, SKIN, 1)
            part.px(hx + 6, hy + 10, LIP, 2)
            if face == 1:
                for (x, y) in ((1, 9), (2, 10), (3, 10), (9, 10), (10, 9), (10, 10), (4, 11), (7, 11), (8, 10), (4, 10), (2, 9)):
                    part.px(hx + x, hy + y, HAIR, 4)
            elif face == 2:
                part.px(hx + 9, hy + 5, LIP, 4)
                part.px(hx + 9, hy + 8, LIP, 4)
                part.px(hx + 10, hy + 9, LIP, 4)
            elif face == 3:
                for y in range(8, 12):
                    for x in range(0, 13):
                        if HEAD_FRONT['m'][y][x] != '.' and not (y == 8 and 2 <= x <= 10) and not (y == 9 and 4 <= x <= 8):
                            part.px(hx + x, hy + y, HAIR, 3 if x < 8 else 2)
                part.hline(hx + 5, hx + 7, hy + 10, LIP, 2)
                part.px(hx + 4, hy + 9, HAIR, 4)
                part.px(hx + 2, hy + 10, HAIR, 4)
        else:
            # lash flick, softer brows, blush
            part.px(hx + 2, ey - 1, *LID)
            part.px(hx + 10, ey - 1, *LID)
            if face == 2:
                part.px(hx + 1, ey - 2, *LID)
                part.px(hx + 11, ey - 2, *LID)
            if face == 3:
                part.hline(hx + 3, hx + 4, hy + 4, HAIR, 1)
                part.hline(hx + 8, hx + 9, hy + 4, HAIR, 1)
            else:
                part.hline(hx + 3, hx + 4, hy + 4, HAIR, 2)
                part.hline(hx + 8, hx + 9, hy + 4, HAIR, 2)
            part.px(hx + 2, hy + 9, LIP, 5)
            part.px(hx + 10, hy + 9, LIP, 5)
            part.px(hx + 6, hy + 9, SKIN, 2)
            if face == 2:
                part.hline(hx + 5, hx + 7, hy + 10, RED, 3)
            else:
                part.hline(hx + 5, hx + 6, hy + 10, LIP, 3)
            if face == 1:
                for (x, y) in ((1, 8), (3, 9), (2, 9), (9, 9), (11, 8), (10, 9), (4, 9)):
                    part.px(hx + x, hy + y, SKIN, 2)
            elif face == 2:
                part.px(hx + 8, hy + 10, INK, 2)
            elif face == 3:
                part.px(hx + 3, ey + 2, SKIN, 2)
                part.px(hx + 9, ey + 2, SKIN, 2)
                part.px(hx + 1, hy + 5, LIP, 4)
                part.px(hx + 1, hy + 8, LIP, 4)
    else:  # side: one eye, facing right
        ey = hy + 7
        _eye(part, hx + 8, ey, True, style, blink)
        if g == 'm':
            part.hline(hx + 8, hx + 9, hy + 5, HAIR, 1)
            part.px(hx + 9, hy + 10, SKIN, 1)
            part.px(hx + 10, hy + 10, LIP, 2)
            if face == 1:
                for (x, y) in ((6, 9), (7, 10), (5, 10), (6, 11), (8, 11), (4, 10)):
                    part.px(hx + x, hy + y, HAIR, 4)
            elif face == 2:
                part.px(hx + 9, hy + 4, LIP, 4)
                part.px(hx + 9, hy + 9, LIP, 4)
            elif face == 3:
                for y in range(8, 12):
                    for x in range(3, 11):
                        if HEAD_SIDE['m'][y][x] != '.' and not (y == 8 and x >= 6) and not (y == 9 and x >= 8):
                            part.px(hx + x, hy + y, HAIR, 3 if x > 5 else 2)
                part.hline(hx + 9, hx + 10, hy + 10, LIP, 2)
        else:
            part.px(hx + 7, ey - 1, *LID)
            part.hline(hx + 8, hx + 9, hy + 4, HAIR, 2)
            if face == 2:
                part.px(hx + 6, ey - 2, *LID)
            part.px(hx + 7, hy + 9, LIP, 5)
            if face == 2:
                part.hline(hx + 8, hx + 9, hy + 10, RED, 3)
            else:
                part.px(hx + 9, hy + 10, LIP, 3)
            if face == 1:
                for (x, y) in ((6, 9), (5, 8), (7, 10)):
                    part.px(hx + x, hy + y, SKIN, 2)
            elif face == 3:
                part.px(hx + 6, hy + 5, LIP, 4)
                part.px(hx + 6, hy + 9, LIP, 4)
    buf.blit(part, band=3)


# --------------------------------------------------------------- body

def limb_shade(u, w, far=False):
    if w >= 3:
        s = [4, 3, 2][min(u, 2)]
    else:
        s = [4, 3][min(u, 1)]
    return s - (1 if far else 0)


def draw_body(buf, sk):
    """Skin: legs, torso, arms, hands, head."""
    r, d = sk.rig, sk.d
    # far limbs first (side view)
    if d == 'side':
        far = Buf(FW, FH)
        for (x, y, t, u) in sk.legs['L']:
            far.px(x, y, SKIN, limb_shade(u, r.leg_w, True))
        fx, fy = sk.feet['L']
        far.rect(fx - 1, fy - 2, fx + 2, fy, SKIN, 2)
        far.outline()
        buf.blit(far, band=0)
        fa = Buf(FW, FH)
        for (x, y, t, u) in sk.arms['L']:
            fa.px(x, y, SKIN, limb_shade(u, r.arm_w, True))
        fa.outline()
        buf.blit(fa, band=0 if not sk.pose.get('armL_front_side', False) else 2)
    # legs and feet
    legs = Buf(FW, FH)
    names = ['R'] if d == 'side' else ['L', 'R']
    for n in names:
        for (x, y, t, u) in sk.legs[n]:
            legs.px(x, y, SKIN, limb_shade(u, r.leg_w))
        fx, fy = sk.feet[n]
        if d == 'side':
            legs.rect(fx - 1, fy - 2, fx + 2, fy, SKIN, 3)
        else:
            legs.rect(fx - 1, fy - 2, fx + 1, fy, SKIN, 3)
    for (y, x0, x1) in sk.pelvis:
        legs.rect(x0, y, x1, y, SKIN, 3)
    legs.outline()
    buf.blit(legs, band=1)
    # torso
    tor = Buf(FW, FH)
    for (y, x0, x1) in sk.torso:
        for x in range(x0, x1 + 1):
            s = 3
            if x == x0:
                s = 4
            elif x >= x1:
                s = 2
            tor.px(x, y, SKIN, s)
    if d == 'down':
        y1 = sk.torso[2][0]
        if r.g == 'm':
            tor.hline(CX - 2, CX + 2, y1 + 2, SKIN, 2)       # under the chest
            tor.px(CX, y1 + 4, SKIN, 2)
        else:
            tor.hline(CX - 2, CX - 1, y1 + 1, SKIN, 2)
            tor.hline(CX + 1, CX + 2, y1 + 1, SKIN, 2)
    tor.outline()
    buf.blit(tor, band=1)
    # arms
    names = ['R'] if d == 'side' else ['L', 'R']
    for n in names:
        arm = Buf(FW, FH)
        for (x, y, t, u) in sk.arms[n]:
            arm.px(x, y, SKIN, limb_shade(u, r.arm_w))
        arm.outline()
        front = sk.pose.get('arm%s_front' % n, True)
        buf.blit(arm, band=2 if front else 0)
    draw_head(buf, sk)
