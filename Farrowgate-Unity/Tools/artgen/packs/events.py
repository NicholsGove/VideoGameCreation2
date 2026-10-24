"""Events on the floors and the new buildings at home.

  props   ev_altar, ev_altar_spent        the Blood Altar: a stone slab, a bowl, a bloodied knife
          ev_greed, ev_greed_open         the Greed Chest: iron-bound, too much gold showing
          ev_banner, ev_banner_down       the Elite Challenge: a tattered war banner on a pike
          ev_bell                         the Time Trial: a handbell on a post (4 frames, swinging)
          forge                           the forge at home: anvil, brick hearth, a fire (4 frames)
          rootglass_lamp                  a post lamp with a rootglass shard in its cage
  icons   tonic_vigor, resin_salve
"""
import math, random
from core import *
from props import blob, shadow
from enemies import limb
from boss import box, weather, rivets
from items import LEG, tpl

REGION = build_palette({GRASS: '#5d7a68', DIRT: '#6b5a4c', KHAKI: '#8f8a78', WOOD: '#7a7266', STONE: '#7f8388', GREEN: '#3f6a55'})
HOME = build_palette({GRASS: '#7db356', DIRT: '#8a6238', KHAKI: '#d9be8a', WOOD: '#b07e45', STONE: '#9a9d96', GREEN: '#4f8f45'})


def altar(spent):
    b = Buf(36, 30)
    shadow(b, 18, 27, 15, 2.5)
    s = Buf(36, 30)
    box(s, 4, 12, 31, 26, STONE, 3)
    s.hline(4, 31, 12, STONE, 5)
    for x in range(6, 30, 5):
        s.vline(x, 15, 25, STONE, 2)
    # the slab top, stained
    box(s, 2, 8, 33, 12, STONE, 4)
    for (x, y) in ((8, 9), (9, 10), (12, 9), (24, 10), (25, 9)):
        s.px(x, y, RED, 2 if spent else 3)
    # the bowl, full or drained
    s.ellipse(18, 7, 6, 2.5, BRASS, 3)
    s.hline(13, 23, 8, BRASS, 2)
    if not spent:
        s.ellipse(18, 6.5, 4.5, 1.4, RED, 4)
        s.px(16, 6, RED, 5)
    # a knife laid across
    s.line(5, 7, 12, 5, STEEL, 4)
    s.rect(3, 7, 5, 8, LEATHER, 3)
    # candles
    for x in (28, 31):
        s.rect(x, 3, x + 1, 8, LINEN, 4)
        if not spent:
            s.px(x, 2, EMBER, 5)
            s.px(x + 1, 1, STRAW, 5)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def greed(open_):
    frames = []
    for f in range(2 if not open_ else 1):
        b = Buf(30, 26)
        shadow(b, 15, 23, 13, 2)
        c = Buf(30, 26)
        box(c, 3, 11, 26, 22, WOOD, 3)
        for x in (3, 14, 26):
            c.vline(x, 11, 22, STEEL, 3)
        c.hline(3, 26, 16, STEEL, 2)
        rivets(c, 4, 26, 12, 4)
        if open_:
            # lid thrown back, empty but for a coin
            box(c, 3, 2, 26, 6, WOOD, 2)
            c.rect(5, 9, 24, 11, INK, 1)
            c.px(12, 10, BRASS, 5)
        else:
            box(c, 3, 6, 26, 11, WOOD, 4)
            c.hline(3, 26, 6, STEEL, 4)
            # gold spilling out from under the lid
            for x in range(5, 25, 2):
                c.px(x, 11 + (x % 3 == 0), BRASS, 5 if (x + f) % 4 == 0 else 3)
            c.rect(13, 12, 16, 15, BRASS, 3)
            c.px(14, 13, INK, 1)
            # teeth: it is not a chest that wants to be opened
            for x in range(6, 24, 3):
                c.px(x, 12, BONE, 5)
        c.outline(ramp_override=INK)
        b.blit(c)
        frames.append(b)
    return frames


def banner(down):
    frames = []
    for f in range(4 if not down else 1):
        b = Buf(28, 48)
        shadow(b, 14, 45, 8, 2)
        s = Buf(28, 48)
        if down:
            # the pike broken, the banner on the ground
            s.line(4, 44, 22, 36, WOOD, 3, width=2)
            s.ellipse(14, 43, 9, 2.5, VOID, 2)
            s.px(12, 42, BRASS, 4)
        else:
            s.rect(8, 6, 9, 45, WOOD, 3)
            s.vline(8, 6, 45, WOOD, 4)
            s.line(8, 6, 8, 1, STEEL, 4)
            s.px(8, 0, STEEL, 5)
            # the cloth, ragged at the foot, a white skull painted on
            for y in range(8, 30):
                wave = int(round(math.sin(y * 0.35 + f * 1.4) * 1.5))
                x1 = 24 + wave - (2 if y > 26 and y % 2 else 0)
                for x in range(10, x1):
                    s.px(x, y, VOID, 3 if (x + y) % 5 else 2)
                s.px(10, y, VOID, 4)
            s.ellipse(17, 16, 3, 3, BONE, 4)
            s.px(16, 16, INK, 0)
            s.px(18, 16, INK, 0)
            s.hline(15, 19, 20, BONE, 3)
            s.hline(10, 24, 8, BRASS, 4)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def bell():
    frames = []
    for f in range(4):
        b = Buf(24, 36)
        shadow(b, 12, 33, 6, 1.5)
        s = Buf(24, 36)
        s.rect(5, 6, 6, 33, WOOD, 3)
        s.rect(5, 6, 17, 7, WOOD, 4)
        a = math.sin(f / 4 * math.tau) * 0.35
        cx, cy = 14 + math.sin(a) * 3, 9
        for k in range(7):
            w = 1 + k // 2
            y = cy + k
            x = cx + math.sin(a) * k
            s.rect(x - w, y, x + w, y, BRASS, 4 if k < 3 else 3)
        s.px(cx + math.sin(a) * 7, cy + 8, BRASS, 2)
        s.px(cx + math.sin(a) * 7 + 1, cy + 8, BRASS, 5)
        s.rect(3, 31, 8, 33, STONE, 3)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def forge():
    frames = []
    for f in range(4):
        b = Buf(40, 36)
        shadow(b, 20, 33, 18, 2.5)
        s = Buf(40, 36)
        # brick hearth
        box(s, 2, 10, 22, 31, RED, 3)
        for row in range(5):
            y = 12 + row * 4
            s.hline(2, 22, y + 3, RED, 1)
            for x in range(2 + (row % 2) * 3, 22, 6):
                s.vline(x, y, y + 2, RED, 1)
        s.rect(6, 16, 18, 24, INK, 1)
        # the fire inside
        rnd = random.Random(f)
        for k in range(8):
            x = 7 + k + rnd.randint(-1, 1) % 2
            h = 2 + (k * 5 + f * 3) % 5
            for t in range(h):
                s.px(x + (1 if k > 3 else 0), 23 - t, EMBER, 5 if t < 2 else 4)
        # chimney
        box(s, 8, 0, 15, 10, RED, 2)
        # anvil
        box(s, 25, 20, 37, 23, STEEL, 3)
        s.hline(25, 37, 20, STEEL, 5)
        s.rect(28, 24, 34, 31, STEEL, 2)
        s.rect(26, 30, 36, 31, STEEL, 3)
        s.px(37, 21, STEEL, 4)
        # a hammer on it
        s.line(28, 19, 33, 16, WOOD, 3)
        s.rect(33, 15, 35, 17, DARK, 3)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def lamp():
    b = Buf(14, 36)
    shadow(b, 7, 34, 4, 1)
    s = Buf(14, 36)
    s.rect(6, 10, 7, 33, WOOD, 3)
    box(s, 3, 2, 10, 10, STEEL, 2)
    s.rect(5, 4, 8, 8, INK, 1)
    for t in range(4):
        s.px(6, 8 - t, PORTAL, 5 if t > 1 else 3)
        s.px(7, 7 - t, PORTAL, 4)
    s.hline(2, 11, 2, STEEL, 4)
    box(s, 4, 32, 9, 34, STONE, 3)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


ICONS = {
    'tonic_vigor': ["................",
                    "......kkkk......",
                    "......wWWw......",
                    ".......aa.......",
                    "......aJJa......",
                    ".....aJPPJa.....",
                    "....aJPPPPJa....",
                    "....aJJPPPJa....",
                    "....aJJJJJJa....",
                    "....aJJJJJja....",
                    ".....ajjjjja....",
                    "......aaaaa.....",
                    "................",
                    "................",
                    "................",
                    "................"],
    'resin_salve': ["................",
                    "................",
                    "................",
                    "....bBBBBBBb....",
                    "...bBggggggBb...",
                    "...BFFFGGFFFB...",
                    "...bFFFFFFFFb...",
                    "...BfFFFFFFfB...",
                    "...bbBBBBBBbb...",
                    "....bbbbbbbb....",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................"],
}


def build(pack):
    pack.ground = 'windbreak'
    pack.prop('ev_altar', altar(False), (18, 27), REGION)
    pack.prop('ev_altar_spent', altar(True), (18, 27), REGION)
    CHEST = build_palette({WOOD: '#8a5a34', STEEL: '#6f7782'})
    pack.prop('ev_greed', greed(False), (15, 23), CHEST)
    pack.prop('ev_greed_open', greed(True), (15, 23), CHEST)
    pack.prop('ev_banner', banner(False), (9, 45), REGION)
    pack.prop('ev_banner_down', banner(True), (9, 45), REGION)
    pack.prop('ev_bell', bell(), (6, 33), REGION)
    pack.prop('forge', forge(), (20, 31), HOME)
    pack.prop('rootglass_lamp', lamp(), (7, 34), HOME)
    for n, rows in ICONS.items():
        pack.icon(n, tpl(rows, LEG, pad=0))
