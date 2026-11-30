"""What Farrowgate builds as it grows (Phase 7, village development).

  props   bld_bakery, bld_house_thistle, bld_house_heron   the new cottages and the bakery,
          from the town's own building generator, sized to their plots in World/Town.cs
          timber_pile, stone_pile                        a building site's materials
          crop_rows                                      a strip of grown crops (flat, laid on the fields)
          scarecrow                                      for the widened community fields
          town_banner                                    Farrowgate's green and gold, on a pole
  icons   bread, honey_cake, meat_pie                    the bakery's goods

The same light from the upper left and the same ink outline as the town.
"""
import random
from core import *
from props import shadow
from boss import box
from town import building, TOWN
from items import tpl

# the same sizes as World/Town.cs Buildings (tiles: w = x1-x0+1, h = y1-y0+1)
BUILDINGS = [
    dict(name='bakery', w=7, h=3, walls='brick', roof=RUST, sign='mug', awning=STRAW, windows=2, wall=34, door_w=12, board=LINEN),
    dict(name='house_thistle', w=5, h=3, walls='plaster', roof=VOID, windows=1, flowers=True, wall=32, door=0.4),
    dict(name='house_heron', w=5, h=3, walls='planks', roof=DENIM, windows=1, wall=32, door=0.6),
]


def timber_pile():
    b = Buf(30, 16)
    shadow(b, 15, 14, 13, 2)
    s = Buf(30, 16)
    for i, (y, x0, x1) in enumerate(((10, 2, 27), (7, 4, 25), (4, 7, 22))):
        s.rect(x0, y, x1, y + 3, WOOD, 3 + (i % 2))
        s.hline(x0, x1, y, WOOD, 5)
        for x in (x0, x1):
            s.rect(x, y, x, y + 3, KHAKI, 4)
            s.px(x, y + 1, WOOD, 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def stone_pile():
    b = Buf(26, 16)
    shadow(b, 13, 14, 11, 2)
    s = Buf(26, 16)
    rnd = random.Random(5)
    for (x, y) in ((3, 9), (10, 9), (17, 9), (6, 5), (13, 5), (9, 1)):
        s.rect(x, y, x + 6, y + 4, STONE, 3)
        s.hline(x, x + 6, y, STONE, 5)
        s.px(x + rnd.randint(1, 5), y + 2, STONE, 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def crop_rows():
    """Grown crops in a strip, laid flat on soil: wheat, beans and leaf in turn."""
    b = Buf(48, 14)
    rnd = random.Random(11)
    for i in range(12):
        x = 2 + i * 4
        kind = i % 3
        for y in (3, 9):
            if kind == 0:
                b.vline(x, y, y + 4, STRAW, 3)
                b.px(x, y - 1, STRAW, 5)
                b.px(x + 1, y, STRAW, 4)
            elif kind == 1:
                b.rect(x - 1, y + 1, x + 1, y + 3, GREEN, 3)
                b.px(x, y, GREEN, 5)
                b.px(x + 1, y + 2, RED, 4)
            else:
                b.rect(x - 1, y, x + 1, y + 3, GREEN, 4)
                b.px(x - 1 + rnd.randint(0, 2), y + 1, GREEN, 5)
    return b


def scarecrow():
    b = Buf(22, 34)
    shadow(b, 11, 32, 6, 1.5)
    s = Buf(22, 34)
    s.vline(11, 8, 31, WOOD, 3)
    s.hline(3, 19, 13, WOOD, 3)
    s.rect(7, 11, 15, 21, BURLAP, 3)
    s.vline(7, 11, 21, BURLAP, 2)
    s.rect(9, 3, 13, 8, KHAKI, 4)
    s.px(10, 5, INK, 1)
    s.px(12, 5, INK, 1)
    s.rect(6, 1, 16, 2, STRAW, 4)
    s.rect(8, 0, 14, 1, STRAW, 3)
    for x in (3, 4, 18, 19):
        s.px(x, 14, STRAW, 5)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def town_banner():
    b = Buf(14, 40)
    shadow(b, 7, 38, 4, 1.2)
    s = Buf(14, 40)
    s.vline(3, 2, 37, WOOD, 3)
    s.px(3, 1, BRASS, 5)
    s.rect(4, 4, 11, 22, GREEN, 3)
    s.vline(4, 4, 22, GREEN, 4)
    s.rect(6, 9, 9, 14, BRASS, 4)
    s.px(7, 11, BRASS, 5)
    for x in range(4, 12, 2):
        s.px(x, 23, GREEN, 3)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


ICONS = {
    'bread': ["................",
              "................",
              "................",
              "................",
              ".....oooooo.....",
              "...ooOOOOOOoo...",
              "..oOOyOOyOOyOo..",
              ".oOOOOOOOOOOOOo.",
              ".oOOOOOOOOOOOOo.",
              ".ooOOOOOOOOOOoo.",
              "..oooooooooooo..",
              "................",
              "................",
              "................",
              "................",
              "................"],
    'honey_cake': ["................",
                   "................",
                   "................",
                   ".......g........",
                   "......gBg.......",
                   "....aaaaaaaa....",
                   "...aIIIIIIIIa...",
                   "...bBBBBBBBBb...",
                   "...yYYYYYYYYy...",
                   "...yYYYYYYYYy...",
                   "...bBBBBBBBBb...",
                   "...yYYYYYYYYy...",
                   "....yyyyyyyy....",
                   "................",
                   "................",
                   "................"],
    'meat_pie': ["................",
                 "................",
                 "................",
                 "................",
                 ".....OOOOOO.....",
                 "...OOoOOOOoOO...",
                 "..OOOOOyOOOOOO..",
                 "..OoOOOOOOOOoO..",
                 "..OOOOOOyOOOOO..",
                 "..cCCCCCCCCCCc..",
                 "..cCCCCCCCCCCc..",
                 "...cccccccccc...",
                 "................",
                 "................",
                 "................",
                 "................"],
}


def build(pack):
    for spec in BUILDINGS:
        frames = [building(spec, False), building(spec, True)]
        W, H = spec['w'] * 16 - 4, spec['h'] * 16 + 16
        pack.prop('bld_' + spec['name'], [f.image(TOWN) for f in frames], (W // 2, H - 4))
    pack.prop('timber_pile', [timber_pile().image(TOWN)], (15, 14))
    pack.prop('stone_pile', [stone_pile().image(TOWN)], (13, 14))
    pack.prop('crop_rows', [crop_rows().image(TOWN)], (24, 7))
    pack.prop('scarecrow', [scarecrow().image(TOWN)], (11, 32))
    pack.prop('town_banner', [town_banner().image(TOWN)], (7, 38))
    for n, rows in ICONS.items():
        pack.icon(n, tpl(rows, pad=0))
