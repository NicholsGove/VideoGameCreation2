"""Inside Farrowgate's buildings: floors, walls and furniture.

  tiles   ifloor_<wood|stone|tile|straw>_0..2   floors
          iwall_<plaster|stone|timber|panel>_0..2 the back wall, top row to skirting
          iedge                                   the dark rim round a room
          imat                                    the door mat at the way out
  props   counter, bar, shelf_goods / _bottles / _cloth / _tools, bookshelf,
          table, table_round, chair, stool, bed, cot, wardrobe, chest,
          hearth (3 frames), forge (3 frames), anvil, workbench, barrel, crate, sack,
          cauldron (3 frames), display_case, mannequin, desk, vault_door, plant_pot,
          rug_red, rug_blue, hay_bale, horse (2 frames), stall_rail, seed_bench,
          iwindow (day, night), notice_board, painting, lectern, rune_table (2 frames),
          gun_rack, pigeonholes, candle_stand, net_wall, fish_tub

The view is the same three-quarter one as the town: the back wall stands up
the top three tile rows, furniture is drawn standing on its ground point. The
light comes from the upper left, the same ink outline closes every piece.
"""
import random
from core import *
from props import shadow
from boss import box

T = 16
HOUSE = build_palette({WOOD: '#a8743f', STONE: '#a39c90', LINEN: '#e8dcc0', BONE: '#ddd3b8', BRASS: '#d9ab3e',
                       RED: '#b84a34', BLUE: '#4f8fc4', GREEN: '#4f8f45', KHAKI: '#d9be8a', DIRT: '#8a6238'})


# --------------------------------------------------------------- floors and walls

def floor(kind, seed):
    b = Buf(T, T)
    rnd = random.Random(seed * 31 + len(kind))
    if kind == 'wood':
        for row in range(4):
            y0 = row * 4
            b.rect(0, y0, 15, y0 + 3, WOOD, 3 + (row + seed) % 2)
            b.hline(0, 15, y0 + 3, WOOD, 2)
            joint = (row * 7 + seed * 5) % 16
            b.vline(joint, y0, y0 + 2, WOOD, 2)
            for _ in range(2):
                b.px(rnd.randint(0, 15), y0 + rnd.randint(0, 2), WOOD, 4 + rnd.randint(0, 1))
    elif kind == 'stone':
        b.rect(0, 0, 15, 15, STONE, 3)
        for (x0, y0, x1, y1) in ((0, 0, 7, 7), (8, 0, 15, 5), (8, 6, 15, 15), (0, 8, 7, 15)):
            b.rect(x0, y0, x1, y1, STONE, 3 + rnd.randint(0, 1))
            b.hline(x0, x1, y1, STONE, 2)
            b.vline(x1, y0, y1, STONE, 2)
            b.px(x0, y0, STONE, 5)
    elif kind == 'marble':
        b.rect(0, 0, 15, 15, BONE, 5)
        for (x0, y0) in ((0, 0), (8, 8)):
            b.rect(x0, y0, x0 + 7, y0 + 7, BONE, 4)
        b.hline(0, 15, 7, BRASS, 3)
        b.vline(7, 0, 15, BRASS, 3)
        b.line(2 + seed, 10, 5 + seed, 13, STONE, 4)
    elif kind == 'tile':
        for ty in range(2):
            for tx in range(2):
                light = (tx + ty) % 2 == 0
                b.rect(tx * 8, ty * 8, tx * 8 + 7, ty * 8 + 7, BONE if light else STONE, 4 if light else 3)
                b.hline(tx * 8, tx * 8 + 7, ty * 8 + 7, STONE, 2)
    else:                                                       # straw over packed earth
        b.rect(0, 0, 15, 15, DIRT, 3)
        for _ in range(14):
            x, y = rnd.randint(0, 14), rnd.randint(0, 15)
            b.hline(x, x + rnd.randint(1, 3), y, STRAW, 3 + rnd.randint(0, 2))
        for _ in range(4):
            b.px(rnd.randint(0, 15), rnd.randint(0, 15), DIRT, 2)
    return b


def wall(kind, row):
    """Row 0 is the top of the wall under the ceiling's shadow, row 2 ends in the skirting."""
    b = Buf(T, T)
    if kind == 'stone':
        b.rect(0, 0, 15, 15, STONE, 3)
        for r in range(3):
            y = r * 5 + (row * 16) % 5
            b.hline(0, 15, y % 16, STONE, 2)
            off = (r + row) % 2 * 4
            for x in range(off, 16, 8):
                b.vline(x, y % 16, min(15, y % 16 + 4), STONE, 2)
    elif kind == 'timber':
        b.rect(0, 0, 15, 15, LINEN, 4)
        b.vline(0, 0, 15, WOOD, 2)
        b.vline(1, 0, 15, WOOD, 3)
        if row == 1:
            b.hline(0, 15, 7, WOOD, 2)
            b.hline(0, 15, 8, WOOD, 3)
    elif kind == 'royal':
        b.rect(0, 0, 15, 15, DENIM, 3)
        b.vline(0, 0, 15, BRASS, 3)
        if row == 1:
            b.rect(6, 4, 9, 11, BRASS, 4)                          # a gold fleur on blue
            b.px(7, 3, BRASS, 5)
            b.px(8, 3, BRASS, 5)
    elif kind == 'panel':
        b.rect(0, 0, 15, 15, WOOD, 2)
        for x in (0, 8):
            b.vline(x, 0, 15, WOOD, 1)
            b.vline(x + 1, 0, 15, WOOD, 3)
    else:                                                       # plaster
        b.rect(0, 0, 15, 15, KHAKI, 4)
        if row == 1:
            b.px(5, 6, KHAKI, 3)
            b.px(11, 10, KHAKI, 3)
    if row == 0:
        b.rect(0, 0, 15, 2, INK, 2)                              # the shadow under the ceiling
        b.hline(0, 15, 3, INK, 3)
    if row == 2:
        b.rect(0, 11, 15, 14, WOOD, 2)                           # the skirting board
        b.hline(0, 15, 11, WOOD, 4)
        b.hline(0, 15, 15, INK, 2)
    return b


def edge():
    b = Buf(T, T)
    b.rect(0, 0, 15, 15, INK, 1)
    b.rect(2, 2, 13, 13, INK, 2)
    return b


def mat():
    b = floor('wood', 1)
    box(b, 2, 4, 13, 13, BURLAP, 3)
    for x in range(3, 13, 2):
        b.vline(x, 5, 12, BURLAP, 2)
    return b


# --------------------------------------------------------------- furniture

def piece(w, h, shadow_r=None):
    """A blank prop: the buffer it ends in, and the one the piece is drawn on."""
    b = Buf(w, h)
    if shadow_r:
        shadow(b, w / 2.0, h - 2, shadow_r[0], shadow_r[1])
    return b, Buf(w, h)


def done(b, s):
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def counter():
    b, s = piece(50, 28, (24, 2))
    box(s, 1, 4, 48, 9, WOOD, 4)                              # the worktop
    box(s, 1, 10, 48, 25, WOOD, 3)                            # the front
    for x in range(6, 46, 10):
        box(s, x, 13, x + 7, 22, WOOD, 2)
    s.rect(8, 1, 13, 4, BRASS, 4)                             # the bell and the ledger
    s.px(10, 0, BRASS, 5)
    box(s, 32, 2, 41, 4, LINEN, 4)
    return done(b, s)


def bar():
    b, s = piece(66, 30, (31, 2))
    box(s, 1, 6, 64, 11, WOOD, 4)
    box(s, 1, 12, 64, 27, WOOD, 2)
    for x in range(4, 62, 8):
        s.vline(x, 13, 26, WOOD, 3)
    for x in (10, 20, 30):                                    # the taps
        s.rect(x, 1, x + 1, 6, BRASS, 4)
        s.px(x, 0, BRASS, 5)
    for x in (44, 50, 56):                                    # tankards on the bar
        box(s, x, 2, x + 3, 6, STEEL, 3)
    return done(b, s)


SHELF_GOODS = {
    'goods': ((BURLAP, 3), (BRASS, 4), (RED, 3), (GREEN, 3), (LINEN, 4)),
    'bottles': ((GREEN, 4), (PORTAL, 4), (RED, 4), (VOID, 4), (EMBER, 4)),
    'cloth': ((RED, 3), (BLUE, 3), (LINEN, 4), (GREEN, 3), (BRASS, 3)),
    'tools': ((STEEL, 3), (WOOD, 3), (STEEL, 4), (DARK, 3), (BRASS, 4)),
}


def shelf(kind):
    b, s = piece(34, 40, (15, 1.5))
    box(s, 1, 1, 32, 37, WOOD, 2)
    s.rect(3, 3, 30, 35, WOOD, 1)
    rnd = random.Random(len(kind) * 13)
    for row, y in enumerate((11, 22, 33)):
        s.hline(2, 31, y, WOOD, 4)
        s.hline(2, 31, y + 1, WOOD, 3)
        x = 4
        while x < 29:
            c, sh = SHELF_GOODS[kind][rnd.randint(0, 4)]
            if kind == 'bottles':
                s.rect(x, y - 6, x + 2, y - 1, c, sh)
                s.px(x + 1, y - 7, DARK, 3)
                x += 4
            elif kind == 'cloth':
                s.rect(x, y - 5, x + 5, y - 1, c, sh)
                s.hline(x, x + 5, y - 5, c, sh + 1)
                x += 7
            elif kind == 'tools':
                s.vline(x + 1, y - 8, y - 1, c, sh)
                s.rect(x, y - 8, x + 2, y - 7, STEEL, 4)
                x += 4
            else:
                box(s, x, y - 6, x + 4, y - 1, c, sh)
                x += 6
    return done(b, s)


def bookshelf():
    b, s = piece(34, 42, (15, 1.5))
    box(s, 1, 1, 32, 39, WOOD, 2)
    s.rect(3, 3, 30, 37, WOOD, 1)
    rnd = random.Random(7)
    for y in (12, 25, 38):
        s.hline(2, 31, y, WOOD, 4)
        x = 4
        while x < 30:
            c = (RED, BLUE, GREEN, BRASS, VOID, LEATHER)[rnd.randint(0, 5)]
            hgt = rnd.randint(6, 9)
            wd = rnd.randint(1, 2)
            s.rect(x, y - hgt, x + wd, y - 1, c, 3)
            s.vline(x, y - hgt, y - 1, c, 4)
            x += wd + 1
    return done(b, s)


def table(round_):
    if round_:
        b, s = piece(26, 22, (11, 2))
        s.ellipse(12.5, 6, 11, 5, WOOD, 4)
        s.ellipse(12.5, 5, 9, 3.5, WOOD, 5)
        s.rect(11, 10, 14, 19, WOOD, 2)
        s.rect(7, 19, 18, 20, WOOD, 2)
        s.rect(9, 2, 12, 4, LINEN, 5)                         # a jug
        return done(b, s)
    b, s = piece(34, 22, (15, 2))
    box(s, 1, 2, 32, 10, WOOD, 4)
    s.hline(1, 32, 11, WOOD, 2)
    for x in (2, 30):
        s.rect(x, 11, x + 1, 19, WOOD, 2)
    s.rect(6, 4, 9, 7, LINEN, 5)
    s.rect(22, 3, 25, 8, BRASS, 3)
    return done(b, s)


def chair():
    b, s = piece(12, 20, (5, 1.2))
    box(s, 2, 1, 9, 9, WOOD, 3)
    box(s, 1, 10, 10, 13, WOOD, 4)
    for x in (1, 9):
        s.rect(x, 14, x + 1, 18, WOOD, 2)
    return done(b, s)


def stool():
    b, s = piece(12, 14, (5, 1.2))
    s.ellipse(5.5, 4, 5, 2.5, WOOD, 4)
    for x in (2, 8):
        s.rect(x, 6, x + 1, 12, WOOD, 2)
    return done(b, s)


def bed(cot_):
    w = 20 if cot_ else 26
    b, s = piece(w, 36, (w // 2 - 1, 2))
    box(s, 1, 1, w - 2, 8, WOOD, 3)                          # the headboard
    box(s, 1, 8, w - 2, 33, LINEN if cot_ else WOOD, 4 if cot_ else 3)
    box(s, 3, 9, w - 4, 13, LINEN, 5)                         # the pillow
    box(s, 2, 15, w - 3, 31, BLUE if cot_ else RED, 3)        # the cover
    s.hline(2, w - 3, 15, BLUE if cot_ else RED, 5)
    return done(b, s)


def wardrobe():
    b, s = piece(26, 40, (12, 1.5))
    box(s, 1, 1, 24, 37, WOOD, 3)
    s.vline(12, 3, 36, WOOD, 1)
    for x in (10, 14):
        s.px(x, 20, BRASS, 5)
    s.hline(0, 25, 2, WOOD, 5)
    return done(b, s)


def chest():
    b, s = piece(18, 16, (8, 1.5))
    box(s, 1, 2, 16, 13, WOOD, 3)
    s.hline(1, 16, 6, STEEL, 3)
    s.rect(8, 6, 9, 8, BRASS, 5)
    return done(b, s)


def hearth():
    frames = []
    for f in range(3):
        b, s = piece(36, 44)
        box(s, 1, 1, 34, 41, STONE, 3)
        box(s, 0, 0, 35, 5, STONE, 4)                         # the mantel
        s.rect(7, 16, 28, 40, INK, 1)                         # the fire box
        box(s, 8, 34, 27, 38, WOOD, 2)                        # the logs
        rnd = random.Random(f * 17 + 3)
        for i in range(7):
            x = 10 + i * 2 + rnd.randint(0, 1)
            top = 22 + rnd.randint(0, 7)
            s.vline(x, top, 34, EMBER, 4)
            s.px(x, top, BRASS, 5)
        s.rect(12, 30, 23, 34, EMBER, 5)
        frames.append(done(b, s))
    return frames


def forge():
    frames = []
    for f in range(3):
        b, s = piece(38, 36, (17, 2))
        box(s, 1, 8, 36, 33, STONE, 2)
        s.rect(5, 11, 32, 18, INK, 1)
        rnd = random.Random(f * 23 + 9)
        for i in range(12):
            s.px(6 + i * 2 + rnd.randint(0, 1), 12 + rnd.randint(0, 5), EMBER, 4 + rnd.randint(0, 1))
        s.rect(9, 15, 28, 18, EMBER, 5)
        box(s, 13, 0, 24, 8, STONE, 3)                        # the hood
        s.rect(4, 20, 33, 21, STONE, 4)
        return_frames = done(b, s)
        frames.append(return_frames)
    return frames


def anvil():
    b, s = piece(22, 18, (10, 1.5))
    box(s, 1, 2, 20, 6, STEEL, 3)
    s.rect(0, 2, 3, 4, STEEL, 4)
    box(s, 7, 7, 14, 10, STEEL, 2)
    box(s, 4, 11, 17, 15, WOOD, 2)
    return done(b, s)


def workbench():
    b, s = piece(38, 24, (17, 2))
    box(s, 1, 3, 36, 9, WOOD, 4)
    for x in (2, 33):
        s.rect(x, 10, x + 2, 21, WOOD, 2)
    s.hline(3, 34, 16, WOOD, 3)
    s.rect(6, 0, 7, 3, STEEL, 4)                              # a saw and a mallet
    s.line(6, 0, 15, 2, STEEL, 3)
    box(s, 24, 0, 29, 3, WOOD, 3)
    return done(b, s)


def barrel():
    b, s = piece(14, 18, (6, 1.2))
    s.ellipse(6.5, 9, 6, 8, WOOD, 3)
    s.ellipse(6.5, 2.5, 5, 2, WOOD, 4)
    for y in (5, 12):
        s.hline(1, 12, y, STEEL, 2)
    return done(b, s)


def crate():
    b, s = piece(16, 16, (7, 1.2))
    box(s, 1, 1, 14, 13, WOOD, 3)
    s.line(2, 2, 13, 12, WOOD, 2)
    s.hline(1, 14, 7, WOOD, 4)
    return done(b, s)


def sack():
    b, s = piece(14, 14, (6, 1.2))
    s.ellipse(6.5, 8, 6, 5, BURLAP, 3)
    s.rect(5, 1, 8, 4, BURLAP, 4)
    s.hline(4, 9, 4, LEATHER, 2)
    return done(b, s)


def cauldron():
    frames = []
    for f in range(3):
        b, s = piece(22, 22, (10, 1.5))
        s.ellipse(10.5, 13, 9, 7, DARK, 3)
        s.ellipse(10.5, 8, 8, 3, GREEN, 4)
        rnd = random.Random(f * 5 + 1)
        for i in range(3):
            s.px(5 + i * 5 + rnd.randint(0, 1), 7 + rnd.randint(-1, 1), GREEN, 5)
        s.px(8 + f, 2 + f, GREEN, 4)
        s.rect(2, 19, 4, 20, DARK, 2)
        s.rect(16, 19, 18, 20, DARK, 2)
        frames.append(done(b, s))
    return frames


def display_case():
    b, s = piece(34, 24, (15, 2))
    box(s, 1, 10, 32, 21, WOOD, 3)
    box(s, 1, 2, 32, 10, PORTAL, 2)
    s.rect(2, 3, 31, 9, PORTAL, 1)
    rnd = random.Random(4)
    for x in range(4, 30, 5):
        c = (RED, BLUE, GREEN, BRASS, VOID)[rnd.randint(0, 4)]
        s.px(x, 7, c, 5)
        s.px(x + 1, 7, c, 4)
        s.px(x, 6, LINEN, 5)
    s.hline(2, 31, 3, PORTAL, 5)
    return done(b, s)


def mannequin():
    b, s = piece(16, 32, (6, 1.2))
    s.ellipse(7.5, 4, 3, 3, LINEN, 3)
    box(s, 3, 7, 12, 19, RED, 3)
    s.rect(7, 20, 8, 28, WOOD, 2)
    s.rect(3, 28, 12, 29, WOOD, 2)
    return done(b, s)


def desk():
    b, s = piece(34, 24, (15, 2))
    box(s, 1, 4, 32, 10, WOOD, 3)
    box(s, 1, 11, 10, 21, WOOD, 2)
    box(s, 23, 11, 32, 21, WOOD, 2)
    s.rect(14, 1, 21, 5, LINEN, 5)                            # papers and an inkwell
    s.px(26, 2, DARK, 3)
    s.px(26, 1, LINEN, 5)
    return done(b, s)


def vault_door():
    b, s = piece(38, 44)
    box(s, 1, 1, 36, 41, STONE, 3)
    s.ellipse(18.5, 21, 14, 14, STEEL, 2)
    s.ellipse(18.5, 21, 12, 12, STEEL, 3)
    s.ellipse(18.5, 21, 4, 4, BRASS, 4)
    for dx, dy in ((0, -8), (0, 8), (-8, 0), (8, 0)):
        s.px(18 + dx, 21 + dy, BRASS, 5)
    return done(b, s)


def plant_pot():
    b, s = piece(14, 22, (5, 1.2))
    box(s, 3, 14, 10, 20, RUST, 3)
    rnd = random.Random(2)
    for i in range(6):
        x = 3 + i * 1.5
        s.line(int(6.5), 14, int(x), rnd.randint(2, 7), GREEN, 3 + i % 2)
    return done(b, s)


def rug(c):
    b = Buf(50, 34)
    box(b, 1, 1, 48, 32, c, 3)
    b.rect(4, 4, 45, 29, c, 2)
    box(b, 8, 8, 41, 25, BRASS, 3)
    b.rect(10, 10, 39, 23, c, 3)
    for x in range(1, 49, 3):
        b.px(x, 0, LINEN, 4)
        b.px(x, 33, LINEN, 4)
    return b


def hay_bale():
    b, s = piece(22, 16, (10, 1.5))
    box(s, 1, 2, 20, 13, STRAW, 3)
    for x in (6, 15):
        s.vline(x, 2, 13, BURLAP, 2)
    return done(b, s)


def horse():
    frames = []
    for f in range(2):
        b, s = piece(36, 30, (15, 2))
        box(s, 6, 8, 27, 17, LEATHER, 3)                      # the body
        for x in (8, 12, 22, 25):
            s.rect(x, 18, x + 1, 27, LEATHER, 2)
            s.px(x, 27, DARK, 2)
        head = 1 if f == 0 else 2
        box(s, 25, head, 33, head + 7, LEATHER, 3)            # the head, dipping to the hay
        s.rect(24, head + 4, 27, 10, LEATHER, 3)
        s.vline(24, head, 9, DARK, 3)                          # the mane
        s.vline(3, 9, 18, DARK, 3)                             # the tail
        s.vline(4, 8, 14, DARK, 2)
        s.px(30, head + 2, INK, 1)
        frames.append(done(b, s))
    return frames


def stall_rail():
    b, s = piece(8, 34)
    box(s, 1, 1, 6, 31, WOOD, 3)
    s.hline(1, 6, 12, WOOD, 4)
    return done(b, s)


def seed_bench():
    b, s = piece(38, 22, (17, 2))
    box(s, 1, 6, 36, 11, WOOD, 3)
    for x in (2, 33):
        s.rect(x, 12, x + 2, 20, WOOD, 2)
    for x in range(3, 34, 6):
        box(s, x, 3, x + 4, 6, RUST, 3)
        s.vline(x + 2, 0, 3, GREEN, 4)
        s.px(x + 1, 1, GREEN, 3)
        s.px(x + 3, 0, GREEN, 5)
    return done(b, s)


def iwindow():
    frames = []
    for night in (False, True):
        b = Buf(18, 20)
        box(b, 0, 0, 17, 17, WOOD, 2)
        b.rect(2, 2, 15, 15, DENIM if night else PORTAL, 2 if night else 4)
        if not night:
            b.line(3, 12, 8, 3, PORTAL, 5)
        else:
            b.px(5, 5, LINEN, 5)
        b.vline(8, 2, 15, WOOD, 2)
        b.hline(2, 15, 8, WOOD, 2)
        b.rect(0, 18, 17, 19, WOOD, 4)
        b.outline(ramp_override=INK)
        frames.append(b)
    return frames


def notice_board():
    b = Buf(34, 26)
    box(b, 1, 1, 32, 23, WOOD, 3)
    b.rect(3, 3, 30, 21, LEATHER, 3)
    rnd = random.Random(8)
    for x, y in ((5, 5), (13, 4), (21, 6), (6, 13), (16, 12), (24, 14)):
        b.rect(x, y, x + 5 + rnd.randint(0, 1), y + 6, LINEN, 4 + rnd.randint(0, 1))
        b.px(x + 2, y, RED, 4)
    b.outline(ramp_override=INK)
    return b


def painting():
    b = Buf(20, 16)
    box(b, 0, 0, 19, 15, BRASS, 3)
    b.rect(2, 2, 17, 13, BLUE, 4)
    b.rect(2, 9, 17, 13, GREEN, 3)
    b.ellipse(13, 5, 2, 2, LINEN, 5)
    b.outline(ramp_override=INK)
    return b


def lectern():
    b, s = piece(16, 24, (6, 1.2))
    box(s, 1, 2, 14, 8, WOOD, 3)
    s.rect(3, 1, 12, 4, LINEN, 5)
    s.vline(7, 1, 4, LINEN, 3)
    s.rect(6, 9, 9, 21, WOOD, 2)
    s.rect(3, 21, 12, 22, WOOD, 2)
    return done(b, s)


def rune_table():
    frames = []
    for f in range(2):
        b, s = piece(34, 24, (15, 2))
        box(s, 1, 6, 32, 12, VOID, 2)
        for x in (3, 29):
            s.rect(x, 13, x + 1, 21, WOOD, 2)
        s.ellipse(16.5, 4, 4, 4, PORTAL, 4 + f)               # the focusing stone
        s.px(16, 2, LINEN, 5)
        for x in (6, 10, 23, 27):
            s.px(x, 9, PORTAL if f == 0 else VOID, 5)
        frames.append(done(b, s))
    return frames


def gun_rack():
    b = Buf(34, 30)
    box(b, 1, 1, 32, 27, WOOD, 2)
    for i, y in enumerate((6, 13, 20)):
        b.hline(4, 29, y, DARK, 3)
        b.rect(4, y - 1, 10 + i * 2, y + 1, WOOD, 4)
        b.rect(24, y + 1, 26, y + 3, DARK, 3)
    b.outline(ramp_override=INK)
    return b


def pigeonholes():
    b = Buf(34, 30)
    box(b, 1, 1, 32, 27, WOOD, 3)
    rnd = random.Random(12)
    for ty in range(3):
        for tx in range(4):
            x, y = 3 + tx * 7, 3 + ty * 8
            b.rect(x, y, x + 5, y + 6, WOOD, 1)
            if rnd.random() < 0.7:
                b.rect(x + 1, y + 3, x + 4, y + 6, LINEN, 4 + rnd.randint(0, 1))
    b.outline(ramp_override=INK)
    return b


def candle_stand():
    b, s = piece(10, 24, (4, 1))
    s.rect(4, 6, 5, 21, BRASS, 3)
    s.rect(2, 21, 7, 22, BRASS, 3)
    s.rect(3, 3, 6, 6, LINEN, 5)
    s.px(4, 1, EMBER, 5)
    s.px(4, 2, BRASS, 5)
    return done(b, s)


def net_wall():
    b = Buf(34, 22)
    for x in range(1, 33, 4):
        b.line(x, 1, x + 4, 20, BURLAP, 3)
        b.line(x + 4, 1, x, 20, BURLAP, 2)
    b.hline(0, 33, 1, WOOD, 3)
    b.ellipse(24, 12, 3, 2, BRASS, 4)                         # a float caught in it
    b.outline(ramp_override=INK)
    return b


def fish_tub():
    b, s = piece(26, 18, (12, 1.5))
    s.ellipse(12.5, 9, 11, 6, WOOD, 3)
    s.ellipse(12.5, 6, 9, 3, BLUE, 3)
    s.px(9, 6, STEEL, 5)
    s.px(15, 5, STEEL, 5)
    s.hline(2, 23, 11, STEEL, 2)
    return done(b, s)


def throne():
    b, s = piece(44, 52, (21, 1.5))
    box(s, 8, 2, 35, 36, BRASS, 4)                               # the high back
    s.rect(12, 6, 31, 34, RED, 3)
    s.rect(19, 10, 24, 16, BRASS, 5)
    for x in (8, 14, 20, 26, 32):
        s.px(x + 1, 0, BRASS, 5)
        s.vline(x + 1, 0, 2, BRASS, 4)
    box(s, 4, 32, 39, 40, BRASS, 3)                              # the seat and arms
    s.rect(10, 34, 33, 38, RED, 4)
    box(s, 2, 40, 41, 49, BONE, 4)                               # the dais
    s.hline(2, 41, 44, BRASS, 3)
    return done(b, s)


def pillar():
    b, s = piece(18, 60, (8, 1.5))
    box(s, 2, 52, 15, 58, BONE, 4)
    s.rect(4, 6, 13, 52, BONE, 5)
    s.vline(13, 6, 52, BONE, 3)
    for x in (6, 9, 11):
        s.vline(x, 8, 50, BONE, 4)
    box(s, 1, 0, 16, 6, BRASS, 4)
    return done(b, s)


def podium():
    b, s = piece(28, 30, (13, 1.5))
    box(s, 3, 8, 24, 27, WOOD, 3)
    s.rect(5, 12, 22, 14, BRASS, 4)
    box(s, 0, 4, 27, 8, WOOD, 4)
    s.rect(18, 0, 21, 4, WOOD, 2)                                # the gavel
    s.rect(16, 0, 23, 1, WOOD, 3)
    return done(b, s)


def grand_bed():
    b, s = piece(38, 40, (18, 2))
    box(s, 1, 1, 36, 10, WOOD, 3)
    for x in (1, 33):
        s.rect(x, 0, x + 3, 37, WOOD, 2)
        s.px(x + 1, 0, BRASS, 5)
    box(s, 3, 9, 34, 37, LINEN, 4)
    box(s, 5, 10, 16, 14, LINEN, 5)
    box(s, 21, 10, 32, 14, LINEN, 5)
    box(s, 3, 16, 34, 35, DENIM, 3)
    s.hline(3, 34, 16, BRASS, 4)
    return done(b, s)


def build(pack):
    for kind in ('wood', 'stone', 'tile', 'straw', 'marble'):
        for i in range(3):
            pack.tile('ifloor_%s_%d' % (kind, i), floor(kind, i), HOUSE)
    for kind in ('plaster', 'stone', 'timber', 'panel', 'royal'):
        for row in range(3):
            pack.tile('iwall_%s_%d' % (kind, row), wall(kind, row), HOUSE)
    pack.tile('iedge', edge(), HOUSE)
    pack.tile('imat', mat(), HOUSE)

    def one(name, buf, origin):
        pack.prop(name, [buf.image(HOUSE)], origin)

    def many(name, bufs, origin):
        pack.prop(name, [f.image(HOUSE) for f in bufs], origin)

    one('counter', counter(), (25, 26))
    one('bar', bar(), (33, 28))
    for k in SHELF_GOODS:
        one('shelf_' + k, shelf(k), (17, 38))
    one('bookshelf', bookshelf(), (17, 40))
    one('table', table(False), (17, 20))
    one('table_round', table(True), (13, 20))
    one('chair', chair(), (6, 18))
    one('stool', stool(), (6, 12))
    one('bed', bed(False), (13, 34))
    one('cot', bed(True), (10, 34))
    one('wardrobe', wardrobe(), (13, 38))
    one('chest', chest(), (9, 14))
    many('hearth', hearth(), (18, 42))
    many('forge', forge(), (19, 34))
    one('anvil', anvil(), (11, 16))
    one('workbench', workbench(), (19, 22))
    one('barrel', barrel(), (7, 16))
    one('crate', crate(), (8, 14))
    one('sack', sack(), (7, 13))
    many('cauldron', cauldron(), (11, 20))
    one('display_case', display_case(), (17, 22))
    one('mannequin', mannequin(), (8, 30))
    one('desk', desk(), (17, 22))
    one('vault_door', vault_door(), (19, 42))
    one('plant_pot', plant_pot(), (7, 20))
    one('rug_red', rug(RED), (25, 17))
    one('rug_blue', rug(BLUE), (25, 17))
    one('hay_bale', hay_bale(), (11, 14))
    many('horse', horse(), (18, 28))
    one('stall_rail', stall_rail(), (4, 32))
    one('seed_bench', seed_bench(), (19, 20))
    many('iwindow', iwindow(), (9, 19))
    one('notice_board', notice_board(), (17, 25))
    one('painting', painting(), (10, 15))
    one('lectern', lectern(), (8, 22))
    many('rune_table', rune_table(), (17, 22))
    one('gun_rack', gun_rack(), (17, 29))
    one('pigeonholes', pigeonholes(), (17, 29))
    one('candle_stand', candle_stand(), (5, 22))
    one('net_wall', net_wall(), (17, 21))
    one('fish_tub', fish_tub(), (13, 16))
    one('throne', throne(), (22, 50))
    one('pillar', pillar(), (9, 58))
    one('podium', podium(), (14, 28))
    one('grand_bed', grand_bed(), (19, 38))
