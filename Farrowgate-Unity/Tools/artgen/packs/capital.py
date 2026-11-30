"""The Grand Capital beyond the Golden Gates.

  props   bld_<id> for every building in the capital (the town's building
          generator, in white marble, royal blue and gold), bld_palace (drawn
          on its own: domes, wings, columns), grand_fountain (4 frames),
          marble_bridge_w, marble_bridge_n, flower_bed, arena_post

Everything Farrowgate is, made grander: whiter stone, gold where Farrowgate
has brass, royal blue where it has slate. The light from the upper left and
the ink outline are the same.
"""
import math
import random
from core import *
from props import shadow
from boss import box
import town
from town import building, window, door

ROYAL = build_palette({BONE: '#f4efe4', BRASS: '#e2b43c', DENIM: '#2a4f96', BLUE: '#3f74c8', PORTAL: '#7fd0e8',
                       STONE: '#b9b3a6', RED: '#a8323a', GREEN: '#3f8a48', LINEN: '#f6f0e0', WOOD: '#8a5a34',
                       VOID: '#5a3f8f', KHAKI: '#e6d8b4'})

# the same sizes as World/Capital.cs Buildings (tiles: w = x1-x0+1, h = y1-y0+1)
BUILDINGS = [
    dict(name='chancery', w=9, h=6, walls='white', roof=DENIM, columns=True, arch=True, banners=BLUE, chimney=False, clock=True, wall=48, windows=2),
    dict(name='master_smith', w=10, h=5, walls='stone', roof=DENIM, sign='anvil', forge=True, door=0.3, windows=2, banners=BRASS),
    dict(name='legend_gunsmith', w=10, h=5, walls='white', roof=DARK, sign='gun', windows=3, banners=RED, arch=True),
    dict(name='grand_enchanter', w=10, h=6, walls='white', roof=VOID, sign='star', tower=True, arch=True, chimney=False, door=0.6, windows=2),
    dict(name='master_jeweller', w=10, h=6, walls='white', roof=BLUE, sign='gem', awning=BLUE, windows=3),
    dict(name='royal_tailor', w=10, h=5, walls='white', roof=RED, sign='needle', awning=RED, flowers=True, windows=3),
    dict(name='rare_materials', w=10, h=5, walls='stone', roof=DENIM, sign='scales', windows=2, door_w=16),
    dict(name='royal_guild', w=10, h=6, walls='white', roof=DENIM, sign='sword', banners=RED, wall=46, arch=True, door_w=16, windows=4),
    dict(name='high_academy', w=10, h=6, walls='white', roof=VOID, sign='book', tower=True, arch=True, chimney=False, windows=2, door=0.6),
    dict(name='elite_bounty', w=7, h=6, walls='stone', roof=RED, sign='scroll', windows=1, banners=BRASS),
    dict(name='emporium', w=10, h=5, walls='white', roof=GREEN, sign='coin', awning=BRASS, windows=3),
    dict(name='crown_bank', w=11, h=5, walls='white', roof=DENIM, sign='scales', columns=True, arch=True, door_w=16, chimney=False, wall=46, banners=BRASS),
    dict(name='auction', w=10, h=6, walls='white', roof=RED, sign='coin', columns=True, arch=True, chimney=False, banners=BLUE, windows=2),
    dict(name='curios', w=9, h=6, walls='brick', roof=VOID, sign='potion', windows=2, flowers=True),
    dict(name='armoury', w=10, h=5, walls='stone', roof=DARK, sign='shoe', banners=RED, windows=2, door_w=16),
    dict(name='manor_larkspur', w=9, h=5, walls='white', roof=BLUE, windows=3, flowers=True, arch=True),
    dict(name='mansion_valcourt', w=10, h=6, walls='white', roof=RED, windows=4, columns=True, flowers=True, arch=True, banners=RED, wall=48),
    dict(name='mansion_ashgrove', w=11, h=6, walls='white', roof=GREEN, windows=4, columns=True, flowers=True, arch=True, banners=GREEN, wall=48),
]


def gild(b, spec):
    """Gold along the eaves and the ridge: the capital's mark on every roof
    (the rows are the ones the town's building generator puts them on)."""
    W, H = spec['w'] * 16 - 4, spec['h'] * 16 + 16
    wall_h = max(spec.get('wall', 40), int(H * 0.44))
    wy0 = H - wall_h - 2
    slope = spec.get('slope', 10)
    for x in range(0, W):
        for y in (wy0, wy0 + 1):
            if b.filled(x, y):
                b.px(x, y, BRASS, 4 if y == wy0 else 3)
    for x in range(slope + 1, W - slope - 1):
        if b.filled(x, 8):
            b.px(x, 8, BRASS, 5)
    return b


def palace(lit):
    W, H = 16 * 16 - 4, 9 * 16 + 16
    b = Buf(W, H)
    shadow(b, W / 2, H - 3, W / 2 - 2, 3)
    s = Buf(W, H)
    base = H - 4
    # the two wings, then the high central block
    for x0, x1, top in ((4, 74, 70), (W - 75, W - 5, 70)):
        box(s, x0, top, x1, base, BONE, 4)
        s.rect(x0 - 2, top - 4, x1 + 2, top, BONE, 5)
        s.hline(x0 - 2, x1 + 2, top + 1, BRASS, 4)
        for x in range(x0 + 6, x1 - 8, 14):
            window(s, x, top + 10, lit)
            window(s, x, top + 34, lit)
        for x in range(x0, x1 + 1, 8):
            box(s, x, top - 9, x + 4, top - 4, BONE, 5)            # crenels
    cx0, cx1, ctop = 70, W - 71, 44
    box(s, cx0, ctop, cx1, base, BONE, 4)
    s.hline(cx0, cx1, ctop + 1, BRASS, 4)
    for x in range(cx0 + 6, cx1 - 4, 12):                          # the colonnade
        s.rect(x, ctop + 20, x + 4, base, BONE, 5)
        s.vline(x + 4, ctop + 20, base, BONE, 3)
        box(s, x - 1, ctop + 17, x + 5, ctop + 20, BRASS, 4)
    s.rect(cx0, ctop + 14, cx1, ctop + 17, BONE, 5)
    # the domes: a great one over the centre, two small over the wings
    for dcx, dy, r in ((W // 2, ctop, 30), (40, 70, 16), (W - 41, 70, 16)):
        for y in range(dy - r, dy + 1):
            k = (dy - y) / float(r)
            half = int(r * math.sqrt(max(0.0, 1 - k * k)))
            for x in range(dcx - half, dcx + half + 1):
                shade = 4 if x < dcx - half // 3 else 3 if x < dcx + half // 3 else 2
                s.px(x, y, DENIM, shade)
        for i in range(-2, 3):
            s.line(dcx + i * r // 3, dy, dcx + i * r // 6, dy - r + 2, BRASS, 3)
        s.vline(dcx, dy - r - 8, dy - r, BRASS, 4)
        s.ellipse(dcx, dy - r - 9, 2, 2, BRASS, 5)
        s.hline(dcx - r, dcx + r, dy, BRASS, 4)
    # the great door and the royal crest over it
    door(s, W // 2, base, h=30, w=22, kind=BRASS, arch=True)
    box(s, W // 2 - 12, ctop + 3, W // 2 + 11, ctop + 13, DENIM, 3)
    s.rect(W // 2 - 6, ctop + 5, W // 2 + 5, ctop + 10, BRASS, 4)
    for dx in (-6, -1, 4):
        s.px(W // 2 + dx, ctop + 4, BRASS, 5)
    # banners down the central block
    for bx in (cx0 + 2, cx1 - 8):
        box(s, bx, ctop + 22, bx + 6, ctop + 52, RED, 3)
        s.rect(bx + 2, ctop + 30, bx + 4, ctop + 34, BRASS, 4)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def grand_fountain():
    frames = []
    for f in range(4):
        b = Buf(92, 64)
        shadow(b, 46, 57, 44, 5)
        s = Buf(92, 64)
        s.ellipse(46, 46, 44, 14, BONE, 4)                          # the outer basin
        s.ellipse(46, 46, 40, 11, BLUE, 3)
        s.ellipse(46, 46, 40, 11, BLUE, 3)
        for i in range(9):
            a = (i / 9.0 + f / 36.0) * math.pi * 2
            s.px(int(46 + math.cos(a) * 30), int(47 + math.sin(a) * 7), PORTAL, 5)
        s.ellipse(46, 30, 16, 5, BONE, 4)                           # the middle bowl
        s.ellipse(46, 30, 13, 3.5, BLUE, 4)
        s.rect(42, 30, 50, 46, BONE, 4)
        s.vline(42, 30, 46, BONE, 5)
        s.rect(43, 10, 49, 30, BONE, 5)                              # the statue: a figure with a raised torch
        s.ellipse(46, 8, 3, 3, BONE, 5)
        s.line(48, 14, 53, 4, BONE, 4)
        s.ellipse(53, 3, 2, 2, BRASS, 5)
        for side in (-1, 1):                                         # water falling from the bowl
            for k in range(14):
                yy = 31 + k
                xx = 46 + side * (13 + k * 0.6)
                if (k + f) % 3 != 0:
                    s.px(int(xx), yy, PORTAL, 5 if k % 2 else 4)
        s.hline(4, 88, 52, BRASS, 3)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def marble_bridge(w):
    b = Buf(w, 46)
    b.rect(0, 6, w - 1, 39, BONE, 4)
    for y in range(10, 38, 6):
        b.hline(2, w - 3, y, BONE, 3)
    b.vline(w // 2, 6, 39, BRASS, 3)
    for x0 in (0, w - 5):                                            # the balustrades
        box(b, x0, 2, x0 + 4, 43, BONE, 5)
        for y in range(6, 42, 5):
            b.px(x0 + 2, y, STONE, 3)
        box(b, x0 - 0, 0, x0 + 4, 3, BRASS, 4)
        box(b, x0 - 0, 42, x0 + 4, 45, BRASS, 4)
    b.outline(ramp_override=INK)
    return b


def flower_bed():
    b = Buf(32, 16)
    box(b, 0, 4, 31, 15, BONE, 4)
    b.rect(2, 6, 29, 13, DIRT, 3)
    rnd = random.Random(31)
    for i in range(14):
        x = 3 + i * 2
        y = rnd.randint(2, 9)
        b.vline(x, y + 1, 12, GREEN, 3)
        c = (RED, BRASS, LINEN, BLUE, VOID)[i % 5]
        b.px(x, y, c, 5)
        b.px(x - 1, y + 1, c, 4)
        b.px(x + 1, y + 1, c, 4)
    b.outline(ramp_override=INK)
    return b


def arena_post():
    b = Buf(22, 40)
    shadow(b, 11, 38, 7, 1.5)
    s = Buf(22, 40)
    s.rect(10, 12, 11, 37, WOOD, 2)
    box(s, 2, 2, 19, 14, DENIM, 3)                                   # the challenge board
    s.rect(5, 5, 16, 6, BRASS, 4)
    s.rect(5, 9, 13, 10, LINEN, 4)
    s.ellipse(11, 22, 4, 4, BRASS, 4)                                # the bell
    s.px(11, 25, BRASS, 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def build(pack):
    for spec in BUILDINGS:
        frames = [gild(building(spec, False), spec), gild(building(spec, True), spec)]
        W, H = spec['w'] * 16 - 4, spec['h'] * 16 + 16
        pack.prop('bld_' + spec['name'], [f.image(ROYAL) for f in frames], (W // 2, H - 4))
    W, H = 16 * 16 - 4, 9 * 16 + 16
    pack.prop('bld_palace', [palace(False).image(ROYAL), palace(True).image(ROYAL)], (W // 2, H - 4))
    pack.prop('grand_fountain', [f.image(ROYAL) for f in grand_fountain()], (46, 57))
    pack.prop('marble_bridge_w', [marble_bridge(72).image(ROYAL)], (36, 40))
    pack.prop('marble_bridge_n', [marble_bridge(40).image(ROYAL)], (20, 40))
    pack.prop('flower_bed', [flower_bed().image(ROYAL)], (16, 15))
    pack.prop('arena_post', [arena_post().image(ROYAL)], (11, 38))
