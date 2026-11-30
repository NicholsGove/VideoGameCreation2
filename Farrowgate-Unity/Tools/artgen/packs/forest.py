"""The Northern Forest, and the Golden Gates at its far end.

  tiles   marble_0..15 + marblefill_0..2        the grand road (pale marble flags, gold-seamed)
  props   pine, great_oak, birch, fern, mushroom_red, mushroom_glow, fallen_log, stump,
          berry_bush, mossy_rock, cave_mouth, forest_chest (closed, open),
          deer (2 frames), rabbit (2 frames), bird (2 frames)
          golden_gate (4 frames, shut to open), marble_wall, marble_tower, royal_statue,
          royal_banner, brazier (3 frames), royal_lamp (unlit, lit), hedge_box, topiary

The forest is deeper and cooler than the farm's valley: darker greens, tall
trunks, moss. The gates are the opposite: white marble, gold, royal blue, as
grand as the art can make them. The same light from the upper left and the
same ink outline as everything else.
"""
import random
from core import *
from props import shadow
from boss import box
from env import _edge_cut, hsh

T = 16
WOODS = build_palette({GREEN: '#3f7a3c', OLIVE: '#5a7a36', WOOD: '#7a5234', STONE: '#8f948f', BONE: '#efe9dc',
                       BRASS: '#e0b23e', BLUE: '#2f5fa8', DENIM: '#24477f', RED: '#b84a34', LINEN: '#f2ecdc',
                       KHAKI: '#d9cdb0', PORTAL: '#8fe0f0', DIRT: '#6e5236', GRASS: '#5f9a4c'})


# --------------------------------------------------------------- the grand road

def marble(mask, seed):
    b = Buf(T, T)
    rnd = random.Random(seed * 13 + mask)
    for (x0, y0, x1, y1) in ((0, 0, 7, 7), (8, 0, 15, 7), (0, 8, 7, 15), (8, 8, 15, 15)):
        b.rect(x0, y0, x1, y1, BONE, 4 + (rnd.random() < 0.3))
        b.px(x0 + 1, y0 + 1, BONE, 5)
        if rnd.random() < 0.5:
            b.line(x0 + 2, y0 + 5, x0 + 5, y0 + 3, STONE, 4)      # a vein in the stone
    b.hline(0, 15, 7, BRASS, 3)                                    # gold seams between the flags
    b.vline(7, 0, 15, BRASS, 3)
    b.hline(0, 15, 15, STONE, 3)
    b.vline(15, 0, 15, STONE, 3)
    return _edge_cut(b, mask, seed, 2, rim=(STONE, 3, 2))


# --------------------------------------------------------------- the forest

def piece(w, h, sh=None):
    b = Buf(w, h)
    if sh:
        shadow(b, sh[0], sh[1], sh[2], sh[3])
    return b, Buf(w, h)


def done(b, s):
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def pine():
    b, s = piece(38, 74, (19, 70, 12, 3))
    s.rect(17, 54, 21, 70, WOOD, 2)
    s.vline(17, 54, 70, WOOD, 3)
    for i, (y, half) in enumerate(((6, 5), (14, 9), (23, 12), (33, 15), (44, 17))):
        for yy in range(y, y + 13):
            k = (yy - y) / 12.0
            w = int(half * (0.35 + 0.65 * k))
            s.hline(19 - w, 19 + w, yy, GREEN, 2 if yy == y + 12 else 3)
        for x in range(19 - half, 19, 3):
            s.px(x, y + 10, GREEN, 4)                               # lit needles on the left
    s.vline(19, 1, 6, GREEN, 3)
    s.px(19, 0, GREEN, 4)
    return done(b, s)


def great_oak():
    b, s = piece(60, 80, (30, 76, 22, 4))
    s.rect(25, 46, 35, 76, WOOD, 2)
    s.vline(25, 46, 76, WOOD, 3)
    s.line(30, 56, 16, 44, WOOD, 2, 2)
    s.line(31, 54, 46, 42, WOOD, 2, 2)
    for x, y in ((22, 72), (38, 73)):                               # roots
        s.line(30, 68, x, y, WOOD, 2, 2)
    rnd = random.Random(33)
    for cx, cy, r in ((30, 24, 22), (13, 34, 13), (47, 33, 13), (20, 12, 13), (40, 13, 13), (30, 40, 14)):
        s.ellipse(cx, cy, r, r * 0.85, GREEN, 3)
    for _ in range(140):
        x, y = rnd.randint(3, 56), rnd.randint(2, 48)
        if s.filled(x, y) and s.get(x, y)[0] == GREEN:
            s.px(x, y, GREEN, 4 if x + y < 56 else 2)
    for _ in range(10):                                             # moss on the trunk
        s.px(rnd.randint(26, 33), rnd.randint(50, 74), OLIVE, 3)
    return done(b, s)


def birch():
    b, s = piece(28, 62, (14, 58, 8, 2))
    s.rect(12, 26, 15, 58, BONE, 4)
    rnd = random.Random(5)
    for y in range(28, 57, 4):
        s.hline(12 + rnd.randint(0, 1), 13 + rnd.randint(1, 2), y, INK, 2)
    for cx, cy, r in ((14, 14, 11), (7, 22, 7), (21, 21, 7), (14, 5, 7)):
        s.ellipse(cx, cy, r, r * 0.9, OLIVE, 4)
    for _ in range(40):
        x, y = rnd.randint(2, 25), rnd.randint(0, 28)
        if s.filled(x, y) and s.get(x, y)[0] == OLIVE:
            s.px(x, y, OLIVE, 5 if x < 13 else 3)
    return done(b, s)


def fern():
    b, s = piece(16, 12)
    for dx in (-6, -3, 0, 3, 6):
        s.line(8, 11, 8 + dx, 2 + abs(dx) // 2, GREEN, 3 + (dx < 0))
        s.px(8 + dx, 2 + abs(dx) // 2, GREEN, 4)
    return done(b, s)


def mushroom(glow):
    b, s = piece(12, 11)
    for cx, h, r in ((4, 6, 3), (8, 4, 2.4)):
        s.rect(cx - 1, 10 - h + 2, cx, 10, LINEN, 4)
        s.ellipse(cx - 0.5, 10 - h + 1, r, r * 0.7, PORTAL if glow else RED, 4 if glow else 3)
        s.px(cx - 1, 10 - h, PORTAL if glow else LINEN, 5)
    return done(b, s)


def fallen_log():
    b, s = piece(44, 18, (22, 15, 19, 2))
    box(s, 2, 5, 39, 13, WOOD, 3)
    s.ellipse(40, 9, 3, 4, WOOD, 4)
    s.ellipse(40, 9, 1.5, 2, WOOD, 2)
    rnd = random.Random(9)
    for _ in range(12):
        s.px(rnd.randint(4, 36), rnd.randint(5, 7), OLIVE, 3 + rnd.randint(0, 1))
    s.line(14, 5, 11, 1, WOOD, 3)
    return done(b, s)


def stump():
    b, s = piece(18, 16, (9, 13, 7, 2))
    box(s, 3, 5, 14, 13, WOOD, 3)
    s.ellipse(8.5, 5, 6, 2.5, WOOD, 4)
    s.ellipse(8.5, 5, 3, 1.2, WOOD, 3)
    return done(b, s)


def berry_bush():
    b, s = piece(22, 18, (11, 15, 9, 2))
    for cx, cy, r in ((11, 9, 8), (5, 11, 5), (17, 11, 5)):
        s.ellipse(cx, cy, r, r * 0.8, GREEN, 3)
    rnd = random.Random(4)
    for _ in range(9):
        s.px(rnd.randint(3, 18), rnd.randint(5, 13), BLUE, 4)
    return done(b, s)


def mossy_rock():
    b, s = piece(26, 20, (13, 17, 11, 2))
    s.ellipse(13, 11, 11, 7, STONE, 3)
    s.ellipse(10, 9, 6, 4, STONE, 4)
    s.ellipse(14, 6, 7, 2.5, OLIVE, 3)
    return done(b, s)


def cave_mouth():
    b, s = piece(52, 44)
    s.ellipse(26, 26, 25, 18, STONE, 3)
    s.ellipse(20, 20, 12, 8, STONE, 4)
    s.ellipse(26, 32, 12, 11, INK, 1)
    s.rect(14, 32, 38, 43, INK, 1)
    s.ellipse(26, 12, 15, 4, OLIVE, 3)                               # moss over the lip
    for x in (17, 22, 31, 35):
        s.vline(x, 14, 16 + x % 3, GREEN, 3)                        # hanging roots
    return done(b, s)


def forest_chest():
    frames = []
    for opened in (False, True):
        b, s = piece(20, 18, (10, 15, 8, 2))
        box(s, 2, 7, 17, 15, WOOD, 3)
        s.hline(2, 17, 11, BRASS, 3)
        if opened:
            box(s, 2, 1, 17, 6, WOOD, 2)
            s.rect(4, 7, 15, 8, BRASS, 5)                           # the glint inside
        else:
            box(s, 2, 3, 17, 7, WOOD, 4)
            s.rect(9, 7, 10, 9, BRASS, 5)
        frames.append(done(b, s))
    return frames


def deer():
    frames = []
    for f in range(2):
        b, s = piece(32, 30, (15, 27, 11, 2))
        box(s, 6, 11, 23, 18, LEATHER, 4)
        for x in (8, 11, 19, 22):
            s.vline(x, 19, 27, LEATHER, 2)
        hy = 3 if f == 0 else 8
        box(s, 22, hy, 28, hy + 5, LEATHER, 4)
        s.rect(21, hy + 3, 24, 12, LEATHER, 4)
        s.px(27, hy + 2, INK, 1)
        for dx in (0, 3):                                           # antlers
            s.line(23 + dx, hy, 21 + dx, hy - 3, WOOD, 3)
        for x in (10, 14, 18):
            s.px(x, 13, BONE, 4)                                     # spots
        s.px(5, 11, BONE, 5)
        frames.append(done(b, s))
    return frames


def rabbit():
    frames = []
    for f in range(2):
        b, s = piece(14, 12, (7, 10, 5, 1))
        s.ellipse(6, 8 - f, 4, 3, KHAKI, 3)
        s.ellipse(10, 6 - f, 2.5, 2, KHAKI, 3)
        s.vline(10, 1 - f, 4 - f, KHAKI, 4)
        s.vline(11, 1 - f, 4 - f, KHAKI, 3)
        s.px(2, 7 - f, BONE, 5)
        frames.append(done(b, s))
    return frames


def bird():
    frames = []
    for f in range(2):
        b = Buf(14, 9)
        b.ellipse(7, 5, 3, 1.6, DARK, 3)
        if f == 0:
            b.line(6, 4, 1, 0, DARK, 3)
            b.line(8, 4, 13, 0, DARK, 3)
        else:
            b.line(6, 5, 1, 8, DARK, 2)
            b.line(8, 5, 13, 8, DARK, 2)
        b.px(10, 4, BRASS, 4)
        frames.append(b)
    return frames


# --------------------------------------------------------------- the Golden Gates

def golden_gate():
    """The gatehouse arch, and its two gold leaves swinging in, from shut to open."""
    frames = []
    W, H = 120, 112
    for f in range(4):
        b = Buf(W, H)
        s = Buf(W, H)
        # the marble arch
        box(s, 0, 8, W - 1, H - 1, BONE, 4)
        for y in range(16, H, 8):
            s.hline(1, W - 2, y, BONE, 3)
        s.rect(0, 0, W - 1, 10, BONE, 5)
        for x in range(2, W - 2, 10):
            box(s, x, 0, x + 5, 6, BONE, 5)                           # crenels
        s.hline(0, W - 1, 11, BRASS, 4)
        s.hline(0, W - 1, 12, BRASS, 3)
        # the opening, and the white road and light beyond it
        ox0, ox1, oy0 = 28, W - 29, 34
        # pillars either side of the opening, with gold capitals
        for px0 in (ox0 - 12, ox1 + 3):
            box(s, px0, 20, px0 + 9, H - 1, BONE, 5)
            s.vline(px0 + 7, 22, H - 2, BONE, 3)
            box(s, px0 - 1, 18, px0 + 10, 22, BRASS, 4)
            box(s, px0 - 1, H - 6, px0 + 10, H - 1, BRASS, 3)
        for x in range(ox0 - 2, ox1 + 3):                         # the recess round the arch
            dx = (x - (W - 1) / 2.0) / ((ox1 - ox0 + 4) / 2.0)
            top = oy0 - 2 - int(15 * max(0.0, 1 - dx * dx) ** 0.5)
            s.vline(x, top, H - 1, STONE, 2)
        for x in range(ox0, ox1 + 1):
            dx = (x - (W - 1) / 2.0) / ((ox1 - ox0) / 2.0)
            top = oy0 - int(14 * max(0.0, 1 - dx * dx) ** 0.5)
            # beyond: bright sky over the capital, then its white road running on
            for y in range(top, H):
                if y < H - 40:
                    s.px(x, y, PORTAL, 5 if y < H - 56 else 4)
                elif y < H - 34:
                    s.px(x, y, BONE, 3 if (x // 5) % 2 else 4)          # far-off towers
                else:
                    s.px(x, y, BONE, 4 if (y - (H - 34)) % 7 else 3)
            if x == (W - 1) // 2:
                s.vline(x, H - 34, H - 1, BRASS, 3)
        s.hline(ox0, ox1, H - 34, BRASS, 3)
        # the crest over the arch: a gold crown on royal blue
        box(s, W // 2 - 10, 14, W // 2 + 9, 26, BLUE, 3)
        s.rect(W // 2 - 6, 17, W // 2 + 5, 22, BRASS, 4)
        for dx in (-6, -1, 4):
            s.px(W // 2 + dx, 16, BRASS, 5)
        # the leaves: full width when shut, swung in to thin edges when open
        k = f / 3.0
        half = (ox1 - ox0 + 1) // 2
        lw = max(3, int(half * (1 - 0.88 * k)))
        for side in (0, 1):
            x0 = ox0 if side == 0 else ox1 - lw + 1
            x1 = x0 + lw - 1
            for x in range(x0, x1 + 1):
                dx = (x - (W - 1) / 2.0) / ((ox1 - ox0) / 2.0)
                top = oy0 - int(14 * max(0.0, 1 - dx * dx) ** 0.5)
                s.vline(x, top, H - 2, BRASS, 3 if side == 1 else 4)
            for y in range(oy0 + 6, H - 4, 12):
                s.hline(x0 + 1, x1 - 1, y, BRASS, 5 if side == 0 else 4)
            for x in range(x0 + 3, x1 - 1, 6):
                s.vline(x, oy0 - 4, H - 4, BRASS, 2)                   # the bars' shadow lines
            s.vline(x1 if side == 0 else x0, oy0 - 10, H - 2, BRASS, 2)
            if lw > 10:
                cx = (x0 + x1) // 2
                s.ellipse(cx, oy0 + 30, 4, 4, BRASS, 5)                # a sunburst boss on each leaf
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def marble_wall():
    b, s = piece(32, 84)
    box(s, 0, 10, 31, 83, BONE, 4)
    for y in range(18, 84, 9):
        s.hline(1, 30, y, BONE, 3)
        off = 0 if (y // 9) % 2 == 0 else 8
        for x in range(off, 32, 16):
            s.vline(x, y, min(83, y + 8), BONE, 3)
    s.rect(0, 4, 31, 10, BONE, 5)
    for x in (1, 17):
        box(s, x, 0, x + 12, 5, BONE, 5)
    s.hline(0, 31, 11, BRASS, 4)
    s.hline(0, 31, 76, BRASS, 3)
    return done(b, s)


def marble_tower():
    b, s = piece(40, 132, (20, 129, 18, 3))
    box(s, 2, 22, 37, 129, BONE, 4)
    for y in range(30, 130, 10):
        s.hline(3, 36, y, BONE, 3)
    s.rect(0, 14, 39, 22, BONE, 5)
    s.hline(0, 39, 22, BRASS, 4)
    for x in (1, 14, 27):                                            # the gold cap
        box(s, x, 6, x + 10, 13, BRASS, 4)
    s.vline(20, 0, 6, BRASS, 5)
    box(s, 13, 40, 26, 74, BLUE, 3)                                  # a banner down the face
    s.rect(16, 50, 23, 56, BRASS, 4)
    for x in range(13, 27, 2):
        s.px(x, 75, BLUE, 3)
    box(s, 16, 96, 23, 108, INK, 1)                                  # an arrow slit
    return done(b, s)


def royal_statue():
    b, s = piece(32, 66, (16, 63, 13, 2))
    box(s, 3, 48, 28, 63, BONE, 3)                                   # the plinth
    s.hline(3, 28, 52, BRASS, 4)
    s.ellipse(16, 9, 4, 4, BONE, 5)                                  # a marble knight with a spear
    box(s, 10, 14, 21, 32, BONE, 4)
    s.rect(11, 33, 14, 47, BONE, 4)
    s.rect(17, 33, 20, 47, BONE, 3)
    s.vline(24, 0, 46, BRASS, 4)
    s.px(24, 0, BRASS, 5)
    s.line(23, 2, 25, 2, BRASS, 5)
    box(s, 5, 18, 10, 30, BONE, 3)                                   # the shield
    s.px(7, 22, BRASS, 5)
    return done(b, s)


def royal_banner():
    b, s = piece(18, 52, (9, 50, 4, 1))
    s.vline(8, 0, 50, BRASS, 3)
    s.hline(2, 15, 3, BRASS, 4)
    box(s, 3, 4, 14, 30, BLUE, 3)
    for x in range(3, 15, 3):
        s.px(x, 31, BLUE, 3)
    s.rect(6, 12, 11, 18, BRASS, 4)
    for dx in (0, 2, 4):
        s.px(6 + dx + (dx > 0), 11, BRASS, 5)
    return done(b, s)


def brazier():
    frames = []
    for f in range(3):
        b, s = piece(18, 34, (9, 32, 6, 1.5))
        s.rect(8, 16, 9, 31, BRASS, 3)
        s.rect(4, 30, 13, 31, BRASS, 3)
        s.ellipse(8.5, 14, 7, 3, BRASS, 4)
        rnd = random.Random(f * 7 + 2)
        s.ellipse(8.5, 9, 5, 4.5, EMBER, 3)
        for i in range(5):
            x = 4 + i * 2 + rnd.randint(0, 1)
            top = 1 + rnd.randint(0, 5)
            s.line(x, 11, 8 + (x - 8) // 2, top, EMBER, 4)
            s.px(8 + (x - 8) // 2, top, BRASS, 5)
        s.ellipse(8.5, 10, 2.5, 2, BRASS, 5)
        frames.append(done(b, s))
    return frames


def royal_lamp():
    frames = []
    for lit in (False, True):
        b, s = piece(14, 44, (7, 42, 3, 1))
        s.rect(6, 12, 7, 41, BRASS, 3)
        s.rect(3, 40, 10, 41, BRASS, 3)
        box(s, 2, 2, 11, 12, BRASS, 3)
        s.rect(3, 4, 10, 11, PORTAL if lit else LINEN, 5 if lit else 3)
        s.px(6, 0, BRASS, 5)
        frames.append(done(b, s))
    return frames


def hedge_box():
    b, s = piece(34, 22, (17, 19, 15, 2))
    box(s, 1, 12, 32, 19, BONE, 4)
    s.hline(1, 32, 12, BRASS, 3)
    s.ellipse(16.5, 9, 15, 6, GREEN, 3)
    rnd = random.Random(14)
    for _ in range(10):
        s.px(rnd.randint(4, 29), rnd.randint(5, 11), (RED, BRASS, LINEN, BLUE)[rnd.randint(0, 3)], 5)
    return done(b, s)


def topiary():
    b, s = piece(18, 34, (9, 31, 6, 1.5))
    box(s, 4, 24, 13, 31, BONE, 4)
    s.ellipse(8.5, 15, 6, 8, GREEN, 3)
    s.ellipse(8.5, 6, 4, 4, GREEN, 4)
    return done(b, s)


def build(pack):
    for i in range(3):
        pack.tile('marblefill_%d' % i, marble(15, 70 + i), WOODS)
    for m in range(16):
        pack.tile('marble_%d' % m, marble(m, 7), WOODS)

    def one(name, buf, origin):
        pack.prop(name, [buf.image(WOODS)], origin)

    def many(name, bufs, origin):
        pack.prop(name, [f.image(WOODS) for f in bufs], origin)

    one('pine', pine(), (19, 70))
    one('great_oak', great_oak(), (30, 76))
    one('birch', birch(), (14, 58))
    one('fern', fern(), (8, 11))
    one('mushroom_red', mushroom(False), (6, 10))
    one('mushroom_glow', mushroom(True), (6, 10))
    one('fallen_log', fallen_log(), (22, 15))
    one('stump', stump(), (9, 13))
    one('berry_bush', berry_bush(), (11, 15))
    one('mossy_rock', mossy_rock(), (13, 17))
    one('cave_mouth', cave_mouth(), (26, 43))
    many('forest_chest', forest_chest(), (10, 15))
    many('deer', deer(), (15, 27))
    many('rabbit', rabbit(), (7, 10))
    many('bird', bird(), (7, 5))
    many('golden_gate', golden_gate(), (60, 111))
    one('marble_wall', marble_wall(), (16, 83))
    one('marble_tower', marble_tower(), (20, 129))
    one('royal_statue', royal_statue(), (16, 63))
    one('royal_banner', royal_banner(), (9, 50))
    many('brazier', brazier(), (9, 32))
    many('royal_lamp', royal_lamp(), (7, 42))
    one('hedge_box', hedge_box(), (17, 19))
    one('topiary', topiary(), (9, 31))
