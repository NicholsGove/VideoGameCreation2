"""Superpowers: the Summoner's companions in every form, the dragon, the
class and power icons, and the shrines where elements and trials are found.

Companions are drawn facing right like everything else and grow with their
evolution: each stage is the same animal bigger, with something that tells
you at a glance how far it has come (a Dire Wolf's ridge of bristles, an
Alpha's pale mane and scar; a War Bear's straps and plates, an Ancient
Bear's moss and antler-like growths; a Swift Squirrel's streaked tail, the
Arcane Squirrel's glowing runes; a Raven's size, a Storm Raven's lightning).
They are not Rootbed copies, so they carry no afterimage: they are warm and
solid, to be told from enemies at a glance.

  enemies   sum_wolf_0..2, sum_bear_0..2, sum_squirrel_0..2, sum_crow_0..2, sum_dragon
  icons     class_knight, class_mage, class_summoner, pw_<ability id>
  props     shrine_storm, shrine_force, shrine_rift, shrine_wellspring (4 frames each)
            sanctum_seal_<class>, sanctum_gate_<class>, sanctum_reliquary_<class>[_open]
  icons     relic_<id> for the six legendary class relics
  enemies   sum_wraith (the Reaper's risen dead)
  icons     class_paladin, class_chronomancer, class_reaper, the hidden powers' pw_<id>, fu_<fusion id>
"""
import math
from core import *
from enemies import limb
from props import blob, shadow
from boss import box
from items import LEG, tpl

TAU = math.tau
ANIMS = [('idle', 4, 5, True), ('walk', 4, 10, True), ('attack', 3, 10, False), ('hit', 1, 6, False), ('death', 3, 8, False)]
FLY = [('idle', 4, 10, True), ('walk', 4, 12, True), ('attack', 3, 10, False), ('hit', 1, 6, False), ('death', 3, 8, False)]


def pal(d):
    names = {'SKIN': SKIN, 'TOP': TOP, 'LEATHER': LEATHER, 'DARK': DARK, 'STEEL': STEEL, 'BRASS': BRASS, 'RED': RED,
             'GREEN': GREEN, 'BONE': BONE, 'PORTAL': PORTAL, 'EMBER': EMBER, 'VOID': VOID, 'LINEN': LINEN, 'STRAW': STRAW, 'BLUE': BLUE,
             'WOOD': WOOD, 'STONE': STONE}
    return build_palette({names[k]: v for k, v in d.items()})


# =============================================================== quadrupeds (wolf, bear)

def quad(anim, i, fw, fh, body_rx, body_ry, leg_len, leg_w, head_r, snout, ramp_body, ramp_dark, extras=None, ears='point', tail='brush'):
    b = Buf(fw, fh)
    ground = fh - 3
    cx = fw // 2 - 3
    bob = {'idle': [0, 1, 1, 0], 'walk': [0, 1, 0, 1]}.get(anim, [0] * 4)[i % 4] if anim in ('idle', 'walk') else 0
    lunge = {'attack': [-2, 3, 1]}.get(anim, [0, 0, 0])[i % 3] if anim == 'attack' else 0
    down = {'death': [2, 5, 7]}.get(anim, [0, 0, 0])[i % 3] if anim == 'death' else 0
    cy = ground - leg_len - body_ry + 2 + bob + down
    ph = i / 4.0 * TAU
    legs_x = (cx - body_rx * 0.6, cx + body_rx * 0.55)
    # far legs
    for far in (True, False):
        lg = Buf(fw, fh)
        for k, lx in enumerate(legs_x):
            sw = int(round(math.sin(ph + k * math.pi + (math.pi / 2 if far else 0)) * 3)) if anim == 'walk' else 0
            if anim == 'death':
                lg.rect(lx - 1, ground - 2, lx + 4, ground - 1, ramp_body, 1 if far else 2)
                continue
            foot = (lx + sw + lunge * 0.5 + (1 if far else 0), ground)
            limb(lg, [(lx + (1 if far else 0), cy + body_ry * 0.5), (lx + sw * 0.5, cy + body_ry + leg_len * 0.4), foot], leg_w, ramp_body, dark=1 if far else 0)
            lg.rect(foot[0] - 1, ground, foot[0] + 2, ground, ramp_dark, 2)
        lg.outline(ramp_override=INK)
        if far:
            b.blit(lg)
        else:
            near = lg
    # tail
    tl = Buf(fw, fh)
    tx = cx - body_rx
    if tail == 'brush':
        limb(tl, [(tx + 1, cy - 1), (tx - 4, cy - 3 - bob), (tx - 8, cy - 1 - bob)], 3, ramp_body)
        tl.px(tx - 8, cy - 1 - bob, ramp_dark, 4)
    elif tail == 'stub':
        tl.ellipse(tx, cy - 1, 2, 2, ramp_body, 3)
    tl.outline(ramp_override=INK)
    b.blit(tl)
    # body
    bd = Buf(fw, fh)
    bd.ellipse(cx + lunge, cy, body_rx, body_ry, ramp_body, 3)
    for y in range(fh):
        for x in range(fw):
            if not bd.filled(x, y):
                continue
            dy = (y - cy) / body_ry
            s = 4 if dy < -0.4 else 2 if dy > 0.45 else 3
            if (x * 3 + y * 5) % 9 == 0 and dy > -0.4:
                s = max(1, s - 1)
            bd.px(x, y, ramp_body, s)
    bd.outline(ramp_override=INK)
    b.blit(bd)
    b.blit(near)
    # head
    hd = Buf(fw, fh)
    hx, hy = cx + body_rx + lunge - 1, cy - body_ry * 0.6 + (2 if anim == 'death' else 0)
    hd.ellipse(hx, hy, head_r, head_r * 0.9, ramp_body, 3)
    hd.ellipse(hx - 1, hy - 1, head_r * 0.6, head_r * 0.5, ramp_body, 4)
    jaw = 2 if anim == 'attack' and i == 1 else 0
    hd.rect(hx + head_r - 1, hy - 1, hx + head_r + snout, hy + 1 + jaw, ramp_body, 3)
    hd.px(hx + head_r + snout, hy - 1, INK, 0)
    if jaw:
        hd.rect(hx + head_r, hy + 1, hx + head_r + snout - 1, hy + 1, INK, 0)
        hd.px(hx + head_r + 1, hy + 2, BONE, 5)
    hd.px(hx + 1, hy - 1, INK, 0 if anim != 'death' else 1)
    hd.px(hx + 2, hy - 1, EMBER if anim != 'death' else INK, 5 if anim != 'death' else 0)
    if ears == 'point':
        for dx in (-2, 0):
            hd.px(hx + dx, hy - head_r - 1, ramp_body, 4)
            hd.px(hx + dx, hy - head_r, ramp_body, 3)
            hd.px(hx + dx + 1, hy - head_r, ramp_body, 2)
    else:
        hd.ellipse(hx - 2, hy - head_r + 1, 1.5, 1.5, ramp_body, 2)
    hd.outline(ramp_override=INK)
    b.blit(hd)
    if extras:
        extras(b, cx + lunge, cy, hx, hy, anim, i)
    return b


def wolf(stage):
    k = [1.0, 1.15, 1.3][stage]
    fw, fh = int(40 * k), int(28 * k)

    def extras(b, cx, cy, hx, hy, anim, i):
        e = Buf(fw, fh)
        if stage >= 1:
            # the Dire Wolf's ridge of bristles
            for x in range(int(cx - 7 * k), int(cx + 6 * k), 2):
                e.px(x, cy - 6 * k, DARK, 2)
                e.px(x, cy - 6 * k - 1, DARK, 3)
        if stage >= 2:
            # the Alpha: a pale mane, and an old scar across the eye
            # a ragged ruff of pale fur behind the head
            for d in range(7):
                yy = hy - 3 + d
                xx = hx - 4 - (d % 3)
                e.px(xx, yy, LINEN, 4 if d < 3 else 3)
                e.px(xx + 1, yy, LINEN, 3)
            for d in range(3):
                e.px(hx + d, hy - 2 + d, RED, 3)
        e.outline(ramp_override=INK)
        b.blit(e)
    p = [{'SKIN': '#8f8a84', 'LEATHER': '#6a6058'}, {'SKIN': '#5e5a62', 'LEATHER': '#3e3a44'}, {'SKIN': '#c8c4bc', 'LEATHER': '#8a8478'}][stage]

    def frame(anim, i):
        return quad(anim, i, fw, fh, 9 * k, 5 * k, 6 * k, 2, 4 * k, 3 * k, SKIN, LEATHER, extras).image(pal(p))
    return frame, fw, fh, (fw // 2 - 3, fh - 3)


def bear(stage):
    k = [1.0, 1.15, 1.32][stage]
    fw, fh = int(48 * k), int(36 * k)

    def extras(b, cx, cy, hx, hy, anim, i):
        e = Buf(fw, fh)
        if stage >= 1:
            # the War Bear: leather straps and a plate on the shoulder
            e.line(cx - 4, cy - 8 * k, cx + 2, cy + 6 * k, LEATHER, 2)
            box(e, int(cx + 3), int(cy - 8 * k), int(cx + 9), int(cy - 3 * k), STEEL, 3)
        if stage >= 2:
            # the Ancient Bear: moss on its back and branching growths from the brow
            for x in range(int(cx - 10 * k), int(cx + 4 * k), 2):
                e.px(x, cy - 8 * k + (x % 3 == 0), GREEN, 3)
            limb(e, [(hx - 2, hy - 4), (hx - 4, hy - 9), (hx - 7, hy - 11)], 1, BONE)
            limb(e, [(hx, hy - 4), (hx + 1, hy - 9), (hx + 3, hy - 12)], 1, BONE)
        e.outline(ramp_override=INK)
        b.blit(e)
    p = [{'SKIN': '#7a5a3e', 'LEATHER': '#4e3a2a'}, {'SKIN': '#6a4a32', 'LEATHER': '#5a3d2b', 'STEEL': '#8f97a3'},
         {'SKIN': '#5e5a4a', 'LEATHER': '#3e3a2e', 'GREEN': '#5d8a3c', 'BONE': '#d8cfb4'}][stage]

    def frame(anim, i):
        return quad(anim, i, fw, fh, 13 * k, 8 * k, 6 * k, 4, 5 * k, 3 * k, SKIN, LEATHER, extras, ears='round', tail='stub').image(pal(p))
    return frame, fw, fh, (fw // 2 - 3, fh - 3)


# =============================================================== the squirrel

def squirrel(stage):
    k = [1.0, 1.1, 1.2][stage]
    fw, fh = int(24 * k), int(22 * k)
    p = [{'SKIN': '#b5642d', 'LINEN': '#e6dcc4'}, {'SKIN': '#c0743a', 'LINEN': '#f0e6cc', 'BLUE': '#9fd6e8'},
         {'SKIN': '#6a4a8a', 'LINEN': '#e6dcf4', 'PORTAL': '#6ff0dc'}][stage]

    def frame(anim, i):
        b = Buf(fw, fh)
        ground = fh - 3
        hop = {'walk': [0, 3, 4, 1]}.get(anim, [0] * 4)[i % 4] if anim == 'walk' else 0
        bob = [0, 1, 0, 1][i % 4] if anim == 'idle' else 0
        down = [1, 3, 4][i % 3] if anim == 'death' else 0
        cx, cy = fw // 2 - 2, ground - 4 * k - hop + bob + down
        # the tail: a plume standing up behind the back, its tip curling forward
        t = Buf(fw, fh)
        sway = [0, 1, 0, -1][i % 4]
        pts = [(cx - 4 * k, cy), (cx - 6 * k, cy - 4 * k), (cx - 6 * k + sway, cy - 8 * k), (cx - 4 * k + sway, cy - 11 * k), (cx - 1 * k + sway, cy - 11 * k)]
        for n, (x, y) in enumerate(pts):
            r = (1.6 + n * 0.45) * k
            t.ellipse(x, y, r, r, SKIN, 4 if n >= 3 else 3)
        for n in range(3):
            t.px(pts[n + 1][0] - 1, pts[n + 1][1], SKIN, 2)
        if stage == 1:
            for s in range(3):
                t.px(cx - 6 + s * 2, cy - 9 - s, BLUE, 5)
        if stage == 2:
            for s in range(4):
                t.px(cx - 6 + s * 2, cy - 8 - s * 2, PORTAL, 5)
        t.outline(ramp_override=INK)
        b.blit(t)
        bd = Buf(fw, fh)
        bd.ellipse(cx, cy, 5 * k, 4 * k, SKIN, 3)
        bd.ellipse(cx - 1, cy - 2, 3 * k, 1.6 * k, SKIN, 4)
        bd.ellipse(cx + 2, cy + 1, 2.2 * k, 2.2 * k, LINEN, 4)
        hx, hy = cx + 4 * k, cy - 3 * k + (2 if anim == 'attack' and i == 1 else 0)
        bd.ellipse(hx, hy, 2.6 * k, 2.4 * k, SKIN, 3)
        bd.px(hx - 1, hy - 3 * k, SKIN, 4)
        bd.px(hx + 1, hy, INK, 0)
        bd.px(hx + 3, hy + 1, INK, 1)
        bd.rect(cx - 2, ground - (0 if hop == 0 else 2), cx + 3, ground - (0 if hop == 0 else 2), SKIN, 2)
        if stage == 2:
            bd.px(hx + 1, hy, PORTAL, 5)
        bd.outline(ramp_override=INK)
        b.blit(bd)
        return b.image(pal(p))
    return frame, fw, fh, (fw // 2 - 2, fh - 3)


# =============================================================== the crow

def crow(stage):
    k = [1.0, 1.2, 1.35][stage]
    fw, fh = int(30 * k), int(26 * k)
    p = [{'DARK': '#2e2a3a', 'BONE': '#d8cfb4'}, {'DARK': '#22202e', 'BONE': '#e6dcc4'},
         {'DARK': '#283048', 'BONE': '#e6dcc4', 'BLUE': '#9fd6e8', 'STRAW': '#f2e45a'}][stage]

    def frame(anim, i):
        b = Buf(fw, fh)
        cx, cy = fw // 2 - 1, int(fh * 0.5)
        flap = {'idle': [0.7, -0.2, -0.7, 0.1], 'walk': [0.8, -0.3, -0.8, 0.2], 'attack': [-0.9, -0.9, -0.5], 'hit': [0.9], 'death': [0.5, 0.8, 1.0]}[anim][i]
        if anim == 'death':
            cy += [0, 3, 6][i]
        for dark in (1, 0):
            w = Buf(fw, fh)
            span = 11 * k
            tip = (cx - 2 - span * 0.7, cy - span * flap * 0.9 - 2)
            limb(w, [(cx - 1, cy - 1), (cx - 4 - span * 0.35, cy - span * flap * 0.45 - 3), tip], 2, DARK, dark=dark)
            for f in range(3):
                t = 0.45 + f * 0.2
                fx, fy = cx - 1 + (tip[0] - cx + 1) * t, cy - 1 + (tip[1] - cy + 1) * t
                w.line(fx, fy, fx - 1, fy + 3 * k, DARK, 2 if not dark else 1)
            if stage == 2 and not dark:
                w.px(tip[0], tip[1], STRAW, 5)
                w.px(tip[0] + 1, tip[1] + 1, BLUE, 5)
            w.outline(ramp_override=INK)
            b.blit(w)
            if dark:
                bd = Buf(fw, fh)
                bd.ellipse(cx, cy, 5 * k, 3.2 * k, DARK, 3)
                bd.ellipse(cx - 1, cy - 1, 3 * k, 1.8 * k, DARK, 4)
                hx, hy = cx + 4 * k, cy - 2 * k
                bd.ellipse(hx, hy, 2.4 * k, 2.2 * k, DARK, 3)
                bd.line(hx + 2, hy, hx + 5 * k, hy + 1, BONE, 4)
                bd.px(hx, hy - 1, STRAW if stage == 2 else BONE, 5)
                for t in range(int(4 * k)):
                    bd.px(cx - 5 * k - t, cy + t // 2, DARK, 2)
                bd.outline(ramp_override=INK)
                b.blit(bd)
        return b.image(pal(p))
    return frame, fw, fh, (fw // 2 - 1, fh - 3)


# =============================================================== the dragon

def dragon():
    fw, fh = 72, 56

    def frame(anim, i):
        b = Buf(fw, fh)
        cx, cy = 32, 30
        flap = {'idle': [0.6, 0.0, -0.6, 0.0], 'walk': [0.7, 0.0, -0.7, 0.0], 'attack': [0.3, 0.2, 0.3], 'hit': [0.7], 'death': [0.4, 0.8, 1.0]}[anim][i]
        breath = anim == 'attack'
        if anim == 'death':
            cy += [0, 4, 8][i]
        # far wing
        for far in (True, False):
            w = Buf(fw, fh)
            root = (cx - 2, cy - 4)
            tip = (cx - 26, cy - 22 * flap - 8)
            elbow = (cx - 12, cy - 16 * flap - 10)
            # the membrane: filled from the arm down to the flank, scalloped at its trailing edge
            back = (cx - 18, cy + 2)
            for (a, bb, c) in ((root, elbow, back), (elbow, tip, back)):
                xs = [a[0], bb[0], c[0]]
                ys = [a[1], bb[1], c[1]]
                for y in range(int(min(ys)), int(max(ys)) + 1):
                    for x in range(int(min(xs)), int(max(xs)) + 1):
                        d1 = (x - bb[0]) * (a[1] - bb[1]) - (a[0] - bb[0]) * (y - bb[1])
                        d2 = (x - c[0]) * (bb[1] - c[1]) - (bb[0] - c[0]) * (y - c[1])
                        d3 = (x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])
                        if (d1 <= 0 and d2 <= 0 and d3 <= 0) or (d1 >= 0 and d2 >= 0 and d3 >= 0):
                            w.px(x, y, RED, (2 if far else 3) - (1 if (x + y) % 6 == 0 else 0))
            # the finger bones over it
            for f in range(3):
                t = (f + 1) / 3.0
                fx = elbow[0] + (tip[0] - elbow[0]) * t
                fy = elbow[1] + (tip[1] - elbow[1]) * t
                w.line(fx, fy, back[0] + 4 - f * 2, back[1] - 1, DARK, 3 if not far else 2)
            limb(w, [root, elbow, tip], 2, DARK, dark=1 if far else 0)
            w.outline(ramp_override=INK)
            if far:
                b.blit(w)
            else:
                near = w
        # tail
        tl = Buf(fw, fh)
        limb(tl, [(cx - 10, cy + 2), (cx - 20, cy + 6), (cx - 28, cy + 2), (cx - 32, cy - 2)], 3, RED)
        tl.px(cx - 33, cy - 3, BONE, 4)
        tl.px(cx - 34, cy - 2, BONE, 4)
        tl.outline(ramp_override=INK)
        b.blit(tl)
        # body
        bd = Buf(fw, fh)
        bd.ellipse(cx, cy, 12, 7, RED, 3)
        for x in range(cx - 10, cx + 10):
            bd.px(x, cy + 4, BRASS, 3 if x % 2 else 4)
        for x in range(cx - 9, cx + 9, 3):
            bd.px(x, cy - 7, BONE, 4)
        # legs tucked
        limb(bd, [(cx + 4, cy + 5), (cx + 6, cy + 10), (cx + 9, cy + 11)], 2, RED)
        limb(bd, [(cx - 5, cy + 5), (cx - 4, cy + 10), (cx - 1, cy + 11)], 2, RED)
        # neck and head
        nx, ny = cx + 16, cy - 8
        limb(bd, [(cx + 8, cy - 2), (cx + 13, cy - 6), (nx, ny)], 4, RED)
        bd.ellipse(nx + 3, ny - 1, 5, 3.5, RED, 3)
        bd.rect(nx + 6, ny - 1, nx + 11, ny + 1 + (2 if breath else 0), RED, 3)
        bd.px(nx + 3, ny - 2, STRAW, 5)
        bd.px(nx + 4, ny - 2, EMBER, 5)
        limb(bd, [(nx + 1, ny - 4), (nx - 2, ny - 8), (nx - 5, ny - 9)], 1, BONE)
        limb(bd, [(nx + 3, ny - 4), (nx + 2, ny - 9), (nx, ny - 11)], 1, BONE)
        bd.outline(ramp_override=INK)
        b.blit(bd)
        b.blit(near)
        if breath:
            fl = Buf(fw, fh)
            for s in range(9 + i * 3):
                x = nx + 12 + s
                y = ny + 1 + int(math.sin(s * 0.9 + i) * 2)
                fl.px(x, y, EMBER, 5 if s < 4 else 4)
                if s > 3:
                    fl.px(x, y - 1, STRAW, 5)
                    fl.px(x, y + 1, EMBER, 3)
            b.blit(fl)
        return b.image(pal({'RED': '#a83a2a', 'DARK': '#5a2026', 'BRASS': '#d6a53a', 'BONE': '#e6dcc4', 'STRAW': '#f7d16d', 'EMBER': '#f08a2a'}))
    return frame, fw, fh, (32, 52)


# =============================================================== icons

L = dict(LEG)
L.update({'1': (PORTAL, 2), '2': (PORTAL, 3), '3': (PORTAL, 5), '5': (VOID, 2), '6': (VOID, 3), '7': (VOID, 5),
          '8': (BLUE, 3), '9': (BLUE, 5), '0': (INK, 0)})

ICONS = {
    'class_knight': ["................",
                     "...........tT...",
                     "..........tTs...",
                     ".........tTs....",
                     "........tTs.....",
                     ".......tTs......",
                     "..bB..tTs.......",
                     "..bgBtTs........",
                     "...bBTs.........",
                     "...LbBb.........",
                     "..LLl.bB........",
                     ".LLl............",
                     ".Ll.............",
                     "................",
                     "................",
                     "................"],
    'class_mage': ["................",
                   "......5566......",
                   ".....567765.....",
                   "....56777765....",
                   "....56677665....",
                   ".....556655.....",
                   ".......xW.......",
                   ".......xW.......",
                   ".......xW.......",
                   ".......xW.......",
                   ".......xW.......",
                   ".......xW.......",
                   "......xxWW......",
                   "................",
                   "................",
                   "................"],
    'class_summoner': ["................",
                       "..L.........L...",
                       "..LL.......LL...",
                       "..LmL.....LmL...",
                       "..LmmLLLLLmmL...",
                       "..LmmmmmmmmmL...",
                       "..Lm00mmm00mL...",
                       "..LmmmmmmmmmL...",
                       "...LmmmCCmmL....",
                       "....LmCkkCL.....",
                       ".....LmCCL......",
                       "......LLL.......",
                       "................",
                       "................",
                       "................",
                       "................"],
    'pw_knight_slash': ["................",
                        "...........FG...",
                        ".........FFG....",
                        ".......fFFG.....",
                        "......fFG.......",
                        ".....fFG........",
                        "....fFG....tT...",
                        "...fFG....tTs...",
                        "..fFG....tTs....",
                        "..fF....tTs.....",
                        "........Ts......",
                        "......bBb.......",
                        ".....LbB........",
                        "....LL..........",
                        "................",
                        "................"],
    'pw_space_slash': ["................",
                       "..7.........5...",
                       ".....5.......7..",
                       "...........666..",
                       ".........66657..",
                       ".......66657....",
                       ".....66657......",
                       "...66657......7.",
                       "..6657..........",
                       "..657......7....",
                       "...7............",
                       "........7.......",
                       ".7..............",
                       "................",
                       "................",
                       "................"],
    'pw_mage_bolt': ["................",
                     "................",
                     "..........FFG...",
                     ".........FGGGF..",
                     "........FGGGGF..",
                     "......ffFGGGF...",
                     "....ff.fFFF.....",
                     "..ff..ff........",
                     "....ff..........",
                     "..ff............",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................"],
    'pw_mana_blast': ["................",
                      "................",
                      "........8888....",
                      "......889998....",
                      "..8888899999888.",
                      ".88999999999998.",
                      ".89999999999999.",
                      ".88999999999998.",
                      "..8888899999888.",
                      "......889998....",
                      "........8888....",
                      "................",
                      "................",
                      "................",
                      "................",
                      "................"],
    'pw_summon_call': ["................",
                       "................",
                       "....LL...LL.....",
                       "...LmmL.LmmL....",
                       "...LmmmmmmmL....",
                       "....Lm0mm0L.....",
                       "....LmmmmmL.....",
                       ".....LmkmL......",
                       "......LLL.......",
                       "..N..........N..",
                       "...N..N..N..N...",
                       "....NNhNNhNN....",
                       "................",
                       "................",
                       "................",
                       "................"],
    'pw_dragon_call': ["................",
                       ".....c...c......",
                       "......c.c.......",
                       "..R...RRR.......",
                       "..RR.RRqRR......",
                       "...RRRRRRRRFG...",
                       "....RRRRRRRGG...",
                       "..RRRRRRRRR.....",
                       ".RR..RRRR.......",
                       "R.....RR........",
                       "......R.R.......",
                       ".....R...R......",
                       "................",
                       "................",
                       "................",
                       "................"],
    'pw_spellblade': ["................",
                      "...........tT...",
                      "..........tTs.9.",
                      ".........tTs.98.",
                      "........tTs.....",
                      ".......tTs..9...",
                      "..bB..tTs..98...",
                      "..bgBtTs........",
                      "...bBTs.........",
                      "...LbBb.........",
                      "..LLl.bB........",
                      ".LLl............",
                      "................",
                      "................",
                      "................",
                      "................"],
    'pw_beast_charge': ["................",
                        "................",
                        "..........LL....",
                        ".........LmmL...",
                        "..y.y...Lmm0L...",
                        "........LmmmmLL.",
                        ".y.y...LmmmmL...",
                        ".......LmmmL....",
                        "..y.y..LmmL.....",
                        "......LmL.L.....",
                        "......L...L.....",
                        "................",
                        "................",
                        "................",
                        "................",
                        "................"],
    'pw_arcane_familiars': ["................",
                            "................",
                            "......22........",
                            ".....2332.......",
                            "......22........",
                            "..22......22....",
                            ".2332....2332...",
                            "..22......22....",
                            "................",
                            ".......xW.......",
                            ".......xW.......",
                            "......xxWW......",
                            "................",
                            "................",
                            "................",
                            "................"],
}


# =============================================================== shrines

def shrine(kind):
    col = {'storm': ('#f2e45a', '#ffffff'), 'force': ('#b072e0', '#e6c8ff'), 'rift': ('#7d4fa0', '#f0e8ff'), 'wellspring': ('#3a8cff', '#b8e4ff')}[kind]
    p = build_palette({PORTAL: col[0], LINEN: col[1], STONE: '#9c9a92'})
    frames = []
    for f in range(4):
        b = Buf(30, 40)
        shadow(b, 15, 37, 12, 2)
        s = Buf(30, 40)
        box(s, 6, 30, 23, 36, STONE, 3)
        s.hline(6, 23, 30, STONE, 5)
        if kind == 'wellspring':
            s.ellipse(15, 28, 9, 3, STONE, 3)
            s.ellipse(15, 27, 7, 2, PORTAL, 3 + (f % 2))
            for k in range(3):
                y = 24 - ((f * 3 + k * 4) % 12)
                s.px(13 + k * 2, y, LINEN, 5)
        else:
            box(s, 10, 10, 19, 30, STONE, 3)
            s.vline(11, 11, 29, STONE, 4)
            # its mark, lit in turn
            glow = 5 if f % 2 == 0 else 4
            if kind == 'storm':
                for (x, y) in ((16, 13), (15, 15), (14, 17), (16, 17), (15, 19), (14, 21)):
                    s.px(x, y, PORTAL, glow)
            elif kind == 'force':
                s.ellipse(14.5, 19, 3, 3, PORTAL, glow)
                s.ellipse(14.5, 19, 1.4, 1.4, STONE, 3)
            else:
                s.line(12, 14, 17, 25, PORTAL, glow)
                s.px(13, 22, LINEN, 5)
                s.px(16, 15, LINEN, 5)
            box(s, 8, 6, 21, 10, STONE, 4)
            s.px(14 + (f % 3) - 1, 3 - (f % 2), PORTAL, 5)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b.image(p))
    return frames


# =============================================================== legendary relics

RELIC_ICONS = {
    # a gold pauldron with a red stone and an oath-strap
    'relic_oathkeeper_pauldron': ["................",
                                  "................",
                                  ".....bBBBBb.....",
                                  "...bBBggggBBb...",
                                  "..bBggBBBBggBb..",
                                  ".bBgBBBqqBBBgBb.",
                                  ".bBBBBqRRqBBBBb.",
                                  ".bBBBBBqqBBBBBb.",
                                  "..bBBBBBBBBBBb..",
                                  "..lLLLLLLLLLLl..",
                                  "...bBb.bBb.bBb..",
                                  "...bBb.bBb.bBb..",
                                  "....b...b...b...",
                                  "................",
                                  "................",
                                  "................"],
    # a sword-guard ring, seven notches, gone gold with age
    'relic_seventh_gate_brand': ["................",
                                 "......gBBg......",
                                 "....BBb..bBB....",
                                 "...Bb......bB...",
                                 "..Bb..tTTt..bB..",
                                 "..B..tT..Tt..B..",
                                 ".gB..T.GG.T..Bg.",
                                 ".gB..T.GG.T..Bg.",
                                 "..B..tT..Tt..B..",
                                 "..Bb..tTTt..bB..",
                                 "...Bb......bB...",
                                 "....BBb..bBB....",
                                 "......gBBg......",
                                 "................",
                                 "................",
                                 "................"],
    # a silver circlet holding one drop of the spring
    'relic_wellspring_circlet': ["................",
                                 "................",
                                 "................",
                                 ".......99.......",
                                 "......9889......",
                                 "......8888......",
                                 "...tTTt88tTTt...",
                                 "..tT..tTTt..Tt..",
                                 ".tT..........Tt.",
                                 ".T............T.",
                                 ".tT..........Tt.",
                                 "..tTTt....tTTt..",
                                 "......tTTt......",
                                 "................",
                                 "................",
                                 "................"],
    # stormglass: a clear orb with a bolt caught inside, on a brass foot
    'relic_stormglass_orb': ["................",
                             ".....uuuuuu.....",
                             "...uUvvvvvvUu...",
                             "..uUvv..z.vvUu..",
                             "..uvv...zz..vu..",
                             ".uUv...zz...vUu.",
                             ".uv....zzz...vu.",
                             ".uv.....zz...vu.",
                             ".uUv....z...vUu.",
                             "..uvv...z..vvu..",
                             "..uUvv....vvUu..",
                             "...uUvvvvvvUu...",
                             ".....bBBBBb.....",
                             "....bBggggBb....",
                             "....bbbbbbbb....",
                             "................"],
    # a mantle of moss-green weave with a fur collar and a leaf clasp
    'relic_wildheart_mantle': ["................",
                               "....cCCCCCCc....",
                               "...cCiCCCCiCc...",
                               "..nNcCCnhCCcNn..",
                               "..nNNNnhhnNNNn..",
                               ".nNNNNNhnNNNNNn.",
                               ".nNhNNNNNNNNhNn.",
                               ".nNNNNNNNNNNNNn.",
                               "nNNNNhNNNNhNNNNn",
                               "nNNNNNNNNNNNNNNn",
                               "nNhNNNNNNNNNNhNn",
                               "nNNNNNNhhNNNNNNn",
                               ".n.n.n.nn.n.n.n.",
                               "................",
                               "................",
                               "................"],
    # a curling horn bound in brass, with a leather sling
    'relic_beastcaller_horn': ["................",
                               "................",
                               "...........cc...",
                               "..........cCi...",
                               ".........cCC....",
                               "........bBb.....",
                               ".......cCC......",
                               "......cCCC......",
                               ".....bBBb.......",
                               "...cCCCC........",
                               "..cCCCCC....l...",
                               ".cCiCCC....l....",
                               ".cCCCbBb..l.....",
                               "..cCCCC.Ll......",
                               "....LLLL........",
                               "................"],
}

SANCTUM_COLORS = {'knight': ('#e8c46a', '#fff4c8'), 'mage': ('#6fa8f0', '#dff0ff'), 'summoner': ('#8cc06a', '#e8f8d0'), 'boon': ('#f4b14b', '#fff3c4')}


def sanctum_pal(cls):
    c = SANCTUM_COLORS[cls]
    return build_palette({PORTAL: c[0], LINEN: c[1]})


def sigil(b, cls, cx, cy, glow):
    """The class's mark: a sword, a drop of light, or a paw (a boon's: a star)."""
    if cls == 'boon':
        b.vline(cx, cy - 3, cy + 3, PORTAL, glow)
        b.hline(cx - 3, cx + 3, cy, PORTAL, glow)
        b.px(cx, cy, LINEN, 5)
    elif cls == 'knight':
        b.vline(cx, cy - 4, cy + 3, PORTAL, glow)
        b.hline(cx - 2, cx + 2, cy + 1, PORTAL, glow)
        b.px(cx, cy - 5, LINEN, 5)
    elif cls == 'mage':
        b.ellipse(cx, cy + 1, 2, 2, PORTAL, glow)
        b.px(cx, cy - 2, PORTAL, glow)
        b.px(cx, cy - 3, PORTAL, glow - 1)
        b.px(cx, cy + 1, LINEN, 5)
    else:
        b.ellipse(cx, cy + 1, 2, 1.5, PORTAL, glow)
        for dx in (-3, -1, 1, 3):
            b.px(cx + dx, cy - 2 + (0 if dx in (-1, 1) else 1), PORTAL, glow)


def sanctum_seal(cls):
    """A door set flush in the wall: an arch of dark stone, sealed with the
    class's glowing mark. 16x30, the same footing as a wall."""
    from props import wall
    frames = []
    for f in range(4):
        b = wall(STONE, STONE, 'brick', 1)
        # the arch, cut into the front face
        for y in range(15, 29):
            half = 5 if y > 17 else (4 if y > 15 else 3)
            for x in range(8 - half, 8 + half):
                b.px(x, y, DARK, 2 if x in (8 - half, 8 + half - 1) else 3)
        b.hline(2, 13, 14, STONE, 5)
        glow = 5 if f % 2 == 0 else 4
        sigil(b, cls, 7, 21, glow)
        # light leaking from the seams
        for y in (16 + f, 26 - f):
            b.px(3, y, PORTAL, 3)
            b.px(12, y, PORTAL, 3)
        b.outline(ramp_override=INK)
        frames.append(b)
    return frames


def sanctum_gate(cls):
    """The inner gate: heavy bars between two posts, the mark on its lintel."""
    b = Buf(16, 30)
    b.rect(0, 10, 15, 13, STONE, 4)
    b.hline(0, 15, 10, STONE, 5)
    b.rect(0, 14, 1, 29, STONE, 3)
    b.rect(14, 14, 15, 29, STONE, 3)
    for x in (3, 6, 9, 12):
        b.vline(x, 14, 29, STEEL, 3)
        b.px(x, 14, STEEL, 5)
    b.hline(2, 13, 20, STEEL, 2)
    b.hline(2, 13, 26, STEEL, 2)
    sigil(b, cls, 7, 6, 5)
    b.outline(ramp_override=INK)
    return [b]


def sanctum_reliquary(cls, open_):
    """A pedestal; while it is shut the relic floats over it in its light."""
    frames = []
    for f in range(1 if open_ else 4):
        b = Buf(24, 34)
        shadow(b, 12, 31, 9, 2)
        s = Buf(24, 34)
        box(s, 5, 24, 18, 31, STONE, 3)
        s.hline(5, 18, 24, STONE, 5)
        box(s, 7, 18, 16, 24, STONE, 4)
        s.hline(4, 19, 17, STONE, 5)
        s.hline(4, 19, 18, STONE, 3)
        sigil(s, cls, 11, 21, 4 if open_ else 5)
        if not open_:
            y = 9 + (1 if f in (1, 2) else 0)
            s.ellipse(11.5, y, 3.5, 3.5, PORTAL, 3)
            s.ellipse(11.5, y, 2, 2, LINEN, 5)
            for k in range(3):
                yy = 15 - ((f * 2 + k * 4) % 12)
                s.px(8 + k * 3, yy, PORTAL, 5)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


# =============================================================== the wraith (the Reaper's)

def wraith():
    fw, fh = 26, 32
    p = {'LINEN': '#b9c8be', 'DARK': '#2c3a34', 'PORTAL': '#9fffd0', 'STONE': '#6f7d76'}

    def frame(anim, i):
        b = Buf(fw, fh)
        cx = fw // 2
        bob = {'idle': [0, -1, -1, 0], 'walk': [0, -1, 0, 1], 'attack': [0, -1, -2], 'hit': [1], 'death': [0, 2, 4]}[anim][i]
        top = 5 + bob
        shrink = {'death': [0, 2, 4]}.get(anim, [0, 0, 0, 0])[i] if anim == 'death' else 0
        s = Buf(fw, fh)
        # the robe: a hood, shoulders, and a body that thins into a tail of smoke
        rows = 20 - shrink
        for r in range(rows):
            y = top + 5 + r
            half = 6 - abs(r - 4) * 0.25 if r < 10 else max(1, 6 - (r - 9) * 0.6)
            sway = int(round(1.5 * math.sin((r + i * 2) * 0.6))) if r > 9 else 0
            for x in range(int(cx - half) + sway, int(cx + half) + 1 + sway):
                edge = x <= cx - half + 1 + sway or x >= cx + half - 1 + sway
                s.px(x, y, LINEN, 2 if edge else (3 if (x + r) % 4 else 4))
        # the hood
        s.ellipse(cx, top + 4, 5, 5, DARK, 3)
        s.ellipse(cx, top + 5, 3.4, 3.2, DARK, 1)
        eye = 5 if anim != 'hit' else 3
        s.px(cx - 2, top + 5, PORTAL, eye)
        s.px(cx + 1, top + 5, PORTAL, eye)
        # arms reaching out when it strikes
        reach = {'attack': [2, 5, 3]}.get(anim, [0, 0, 0, 0])[i] if anim == 'attack' else 0
        for side in (-1, 1):
            ax = cx + side * (6 + reach)
            s.line(cx + side * 4, top + 10, ax, top + 12 - reach // 2, LINEN, 2)
            s.px(ax, top + 12 - reach // 2, STONE, 3)
        s.outline(ramp_override=INK)
        b.blit(s)
        # a faint trail of light under it
        for k in range(3):
            b.px(cx - 1 + k, top + 26 - shrink + (i + k) % 2, PORTAL, 2)
        return b.image(pal(p))
    return frame, fw, fh, (fw // 2, fh - 3)


HIDDEN_ICONS = {
    'class_paladin': ["................",
                      "......gBBg......",
                      ".....gBzzBg.....",
                      ".......zz.......",
                      "...bBBBzzBBBb...",
                      "...bggggggggb...",
                      "....bBBBBBBb....",
                      "....bBzzzzBb....",
                      "....bBzBBzBb....",
                      ".....bBzzBb.....",
                      ".....bBBBBb.....",
                      "......bBBb......",
                      ".......bb.......",
                      "................",
                      "................",
                      "................"],
    'class_chronomancer': ["................",
                           ".....666666.....",
                           "...66......66...",
                           "..6....a.....6..",
                           "..6....a.....6..",
                           ".6.....a......6.",
                           ".6.....aaaa...6.",
                           ".6............6.",
                           "..6..........6..",
                           "..6....77....6..",
                           "...66......66...",
                           ".....666666.....",
                           "......xWWx......",
                           ".......xW.......",
                           "......xxWW......",
                           "................"],
    'class_reaper': ["................",
                     "..ssTTTTTTs.....",
                     ".sT.......Tts...",
                     "s...........T...",
                     "............Ts..",
                     "...........xW...",
                     "..........xW....",
                     ".........xW.....",
                     "........xW......",
                     ".......xW.......",
                     "......xW........",
                     ".....xW.........",
                     "....xW..........",
                     "...xW...........",
                     "................",
                     "................"],
    'pw_judgement': ["................",
                     "...........zz...",
                     "..........zgz...",
                     ".........zgz....",
                     "........zgz.....",
                     ".......zgz..z...",
                     "..bB..zgz..zgz..",
                     "..bgBzgz....z...",
                     "...bBgz.........",
                     "...LbBb.........",
                     "..LLl.bB....z...",
                     ".LLl.......zgz..",
                     "............z...",
                     "................",
                     "................",
                     "................"],
    'pw_sanctuary': ["................",
                     ".....zzzzzz.....",
                     "...zz......zz...",
                     "..z..........z..",
                     ".z.....gg.....z.",
                     ".z....gBBg....z.",
                     "z.....gBBg.....z",
                     "z......gg......z",
                     "z.....bBBb.....z",
                     "z....bB..Bb....z",
                     "zzzzzzzzzzzzzzzz",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................"],
    'pw_time_bolt': ["................",
                     "................",
                     "..........666...",
                     ".........67776..",
                     "..6.6.6.6777a76.",
                     ".........677776.",
                     "..6.6.6...6776..",
                     "...........66...",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................"],
    'pw_stasis_field': ["................",
                        "....66666666....",
                        "..66........66..",
                        ".6......a.....6.",
                        "6.......a......6",
                        "6.......a......6",
                        "6.......aaa....6",
                        "6..............6",
                        ".6............6.",
                        "..66........66..",
                        "....66666666....",
                        "................",
                        "................",
                        "................",
                        "................",
                        "................"],
    'pw_reap': ["................",
                "....ssTTTTs.....",
                "..sT......Ts....",
                ".T..........T...",
                "T....aa.....Ts..",
                "....aIIa...xW...",
                "....aIIa..xW....",
                ".....aa..xW.....",
                "........xW......",
                ".......xW.......",
                "......xW........",
                ".....xW.........",
                "................",
                "................",
                "................",
                "................"],
    'pw_soul_legion': ["................",
                       "..aa.....aa.....",
                       ".aIIa...aIIa....",
                       ".aj.ja..aj.ja...",
                       ".aIIa...aIIa....",
                       ".aaaa...aaaa....",
                       "..aa..aa..aa....",
                       ".....aIIa.......",
                       ".....aj.ja......",
                       ".....aIIa.......",
                       ".....aaaa.......",
                       "......aa........",
                       "................",
                       "................",
                       "................",
                       "................"],
    'fu_firestorm': ["................",
                     "......fF........",
                     ".....fFGF.......",
                     "....fFGGFf......",
                     "...ff..fFGf.....",
                     "..f......fFf....",
                     "...fFf.....f....",
                     "....fFGFf.f.....",
                     ".....fFGFf......",
                     "......fFf.......",
                     ".......f........",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................"],
    'fu_chain_surge': ["................",
                       "..uu.......zz...",
                       ".uUUu.....z.....",
                       ".uvvu....zz.....",
                       "..uu....z.......",
                       ".......zzz......",
                       "......z...uu....",
                       ".....z...uUUu...",
                       "....z....uvvu...",
                       "..........uu....",
                       "................",
                       "................",
                       "................",
                       "................",
                       "................",
                       "................"],
    'fu_seismic_impact': ["................",
                          "................",
                          "......VQQV......",
                          ".....VQHHQV.....",
                          "......VQQV......",
                          "...6...xx...6...",
                          "..6....xx....6..",
                          ".6.....xx.....6.",
                          "..QQVHHQQHHVQQ..",
                          ".QHHQQVQQVQQHHQ.",
                          "................",
                          "................",
                          "................",
                          "................",
                          "................",
                          "................"],
    'fu_frozen_cyclone': ["................",
                          "....uUUUUu......",
                          "...u......U.....",
                          "..U...II...u....",
                          "..u..IAAI..U....",
                          "...U..II..u.....",
                          "....uUUUUu......",
                          ".....u...U......",
                          "......UuU.......",
                          ".......u........",
                          "................",
                          "................",
                          "................",
                          "................",
                          "................",
                          "................"],
    'fu_rift_strike': ["................",
                       ".......7........",
                       "......676.......",
                       ".....6..6...zz..",
                       "....6...6..z....",
                       "...6....6.zz....",
                       "..6.....6z......",
                       ".6.....z6.......",
                       "......zz6.......",
                       ".....z..6.......",
                       "........6.......",
                       ".......676......",
                       "........7.......",
                       "................",
                       "................",
                       "................"],
}


def build(pack):
    pack.ground = 'windbreak'
    for name, fn in (('wolf', wolf), ('bear', bear), ('squirrel', squirrel), ('crow', crow)):
        for st in range(3):
            frame, fw, fh, origin = fn(st)
            pack.enemy('sum_%s_%d' % (name, st), frame, FLY if name == 'crow' else ANIMS, fw, fh, origin)
    frame, fw, fh, origin = dragon()
    pack.enemy('sum_dragon', frame, FLY, fw, fh, origin)
    for n, rows in ICONS.items():
        pack.icon(n, tpl(rows, L, pad=0))
    for k in ('storm', 'force', 'rift', 'wellspring'):
        pack.prop('shrine_' + k, shrine(k), (15, 37))
    for n, rows in RELIC_ICONS.items():
        pack.icon(n, tpl(rows, L, pad=0))
    for cls in ('knight', 'mage', 'summoner'):
        p = sanctum_pal(cls)
        pack.prop('sanctum_seal_' + cls, [f.image(p) for f in sanctum_seal(cls)], (8, 22))
        pack.prop('sanctum_gate_' + cls, [f.image(p) for f in sanctum_gate(cls)], (8, 22))
        pack.prop('sanctum_reliquary_' + cls, [f.image(p) for f in sanctum_reliquary(cls, False)], (12, 31))
        pack.prop('sanctum_reliquary_' + cls + '_open', [f.image(p) for f in sanctum_reliquary(cls, True)], (12, 31))
    frame, fw, fh, origin = wraith()
    pack.enemy('sum_wraith', frame, FLY, fw, fh, origin)
    for n, rows in HIDDEN_ICONS.items():
        pack.icon(n, tpl(rows, L, pad=0))
    bp = sanctum_pal('boon')
    pack.prop('boon_altar', [f.image(bp) for f in sanctum_reliquary('boon', False)], (12, 31))
    pack.prop('boon_altar_spent', [f.image(bp) for f in sanctum_reliquary('boon', True)], (12, 31))
