"""Biomes: the open ground of every floor past the Windbreak.

Floors 1-4 are the Windbreak (env.py, props.py). The rest of the Cuttings
have their own ground, walls, landmarks, small debris and hazards, so that a
floor tells you how deep you are before anything attacks:

  orchard    5-8    the grafted orchards and fen: lush and wrong, fruit that
                    does not match its tree, standing water, reed beds
  yards      9-12   the rust yards: cinder ground, slab roads, sheet-metal
                    walls, drum stacks, oil, signal posts
  hollow     13-16  under the ground: dark stone, moss, glowcaps that light
                    the way, webs, still pools, rootglass in the walls
  threshold  17-19  the mason's country: paved courts, dressed stone, broken
                    columns, pages blowing about, rune-cut flagstones
  rootbed    20     where the copies come from: woven loam, root spires,
                    rootglass everywhere, the ground faintly breathing

Every name is prefixed b_<biome>_ so nothing collides with a boss pack.

  tiles   b_<biome>_g_0..5        open ground (0-2 plain, 3-5 with detail)
          b_<biome>_road_<mask>   the road, ragged-edged, 16 neighbour masks
          b_<biome>_roadfill_0..3 the road's middle
          b_<biome>_floor_0..2    inside a ruin
          b_<biome>_cave_0..2     inside a cave or a pit
          b_<biome>_arena_0..2    the keeper's field
  props   b_<biome>_tree_0..2, b_<biome>_tree_dead   the tall thing (a tree node)
          b_<biome>_rock_0..1                         the low thing (a rock node)
          b_<biome>_wall_0..1                         walls of ruins (16 x 30)
          b_<biome>_*                                 debris, landmarks, hazards
          node_rare_metal, node_rootglass, node_glowcap   the new gathering nodes
  icons   rare_metal, rootglass, glowcap, resin, chitin, sinew   their materials
"""
import math, random
from core import *
from env import grass, road, _edge_cut, hsh
from props import blob, shadow
from enemies import limb
from boss import box, weather, rivets, wheel
from items import LEG, tpl

T = 16

PALS = {
    'orchard': {GRASS: '#6f8a50', DIRT: '#6e5838', KHAKI: '#9c8a5e', WOOD: '#7a5a3e', GREEN: '#4c7a3a',
                STONE: '#8a8c80', BLUE: '#4d6f86', RED: '#b0483a', STRAW: '#c9a64e', OLIVE: '#6b7a3a',
                BRASS: '#c9963a', LINEN: '#d8cfb4'},
    'yards': {GRASS: '#6a645e', DIRT: '#574840', KHAKI: '#857b6e', WOOD: '#6b5846', GREEN: '#56603f',
              STONE: '#7c7e80', RUST: '#8f4a2c', STEEL: '#808893', DARK: '#34303a', BLUE: '#3f5a70',
              BRASS: '#c99a3a', EMBER: '#f08a2a', STRAW: '#b59a5a'},
    'hollow': {GRASS: '#4c5064', DIRT: '#3c3846', KHAKI: '#5e5a66', WOOD: '#5e4e48', GREEN: '#4f8a6e',
               STONE: '#5c6070', BLUE: '#3a5a86', BONE: '#c8c0b0', PORTAL: '#57d6c2', BRASS: '#c9a24a',
               LINEN: '#c0c8c8', EMBER: '#e0a040'},
    'threshold': {GRASS: '#8c897f', DIRT: '#6e675e', KHAKI: '#a39a84', WOOD: '#7a6a58', GREEN: '#62785a',
                  STONE: '#9c9a92', BRASS: '#d0a540', LINEN: '#e2dac4', VOID: '#7d5fa8', BLUE: '#5a7a96',
                  RED: '#a84a3a', STRAW: '#c8b07a'},
    'rootbed': {GRASS: '#4c3c52', DIRT: '#3e2e42', KHAKI: '#6a5670', WOOD: '#6e5248', GREEN: '#4a6e5a',
                STONE: '#5e5868', BONE: '#cfc2ac', PORTAL: '#4fc7b4', VOID: '#8a5aa8', EMBER: '#f08a2a',
                LINEN: '#d8d0c4'},
}
GROUND_PREVIEW = {'orchard': 'orchard', 'yards': 'yards', 'hollow': 'hollow', 'threshold': 'threshold', 'rootbed': 'rootbed'}


def P(biome):
    return build_palette(PALS[biome])


# =============================================================== ground

def _speck(b, rnd, n, ramp_, shades, x0=1, x1=14, y0=1, y1=14):
    for _ in range(n):
        x, y = rnd.randint(x0, x1), rnd.randint(y0, y1)
        b.px(x, y, ramp_, rnd.choice(shades))


def ground_orchard(i):
    """Long grass gone soft, with windfall: fallen leaves and the odd fruit
    in a colour the trees here do not grow."""
    b = grass(500 + i, wild=False, tufts=(0, 0, 1, 1, 2, 3)[i])
    rnd = random.Random(910 + i)
    if i >= 2:
        for _ in range(1 + i // 2):
            x, y = rnd.randint(2, 13), rnd.randint(2, 13)
            b.px(x, y, STRAW, 4)
            b.px(x + 1, y, STRAW, 3)
            b.px(x, y + 1, OLIVE, 3)
    if i == 4:
        x, y = rnd.randint(3, 11), rnd.randint(4, 11)
        b.px(x, y, RED, 4)
        b.px(x + 1, y, RED, 3)
        b.px(x, y + 1, RED, 3)
        b.px(x + 1, y + 1, RED, 2)
        b.px(x + 1, y - 1, WOOD, 2)
    if i == 5:
        # a twig off a grafted limb
        x, y = rnd.randint(3, 10), rnd.randint(5, 11)
        b.line(x, y, x + 4, y - 1, WOOD, 2)
        b.px(x + 2, y - 2, OLIVE, 3)
    return b


def ground_yards(i):
    """Cinder and gravel, packed hard by wheels. A bolt, a weed through it."""
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, GRASS, 3)
    rnd = random.Random(1200 + i)
    for y in range(T):
        for x in range(T):
            h = hsh(x, y, 70 + i)
            if h < 0.035:
                b.px(x, y, GRASS, 2)
            elif h > 0.975:
                b.px(x, y, GRASS, 4)
    if i >= 2:
        _speck(b, rnd, i - 1, KHAKI, (3, 4))
    if i == 3:
        x, y = rnd.randint(3, 11), rnd.randint(4, 11)
        b.px(x, y, STEEL, 4)
        b.px(x + 1, y, STEEL, 2)
        b.px(x, y + 1, STEEL, 2)
    if i == 4:
        x, y = rnd.randint(3, 11), rnd.randint(6, 12)
        b.px(x, y, GREEN, 3)
        b.px(x + 1, y - 1, GREEN, 4)
        b.px(x - 1, y - 1, GREEN, 4)
        b.px(x, y - 2, GREEN, 5)
    if i == 5:
        # a dark oil stain
        cx, cy = rnd.randint(5, 10), rnd.randint(5, 10)
        b.ellipse(cx, cy, 3, 2, DARK, 2)
        b.px(cx - 1, cy - 1, BLUE, 3)
        b.px(cx + 1, cy, DARK, 3)
    return b


def ground_hollow(i):
    """Cave floor: dark stone, a few pebbles, moss where water runs."""
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, GRASS, 3)
    rnd = random.Random(1300 + i)
    if i % 2 == 1:
        cx, cy = rnd.randint(4, 11), rnd.randint(4, 11)
        for dy in range(-2, 3):
            for dx in range(-3, 4):
                d = abs(dx) * 0.7 + abs(dy)
                if d < 1.6 or (d < 2.6 and (dx + dy) % 2 == 0):
                    b.px(cx + dx, cy + dy, GRASS, 2)
    for _ in range(i // 2):
        x, y = rnd.randint(2, 12), rnd.randint(2, 12)
        b.px(x, y, STONE, 4)
        b.px(x + 1, y, STONE, 3)
        b.px(x, y + 1, GRASS, 1)
    if i >= 3:
        cx, cy = rnd.randint(4, 11), rnd.randint(4, 11)
        for dy in range(-2, 3):
            for dx in range(-3, 4):
                if abs(dx) * 0.7 + abs(dy) < 2.2 and (dx + dy) % 2 == 0:
                    b.px(cx + dx, cy + dy, GREEN, 2)
        b.px(cx, cy - 1, GREEN, 4)
    if i == 5:
        x, y = rnd.randint(3, 12), rnd.randint(3, 12)
        b.px(x, y, PORTAL, 3)
    return b


def ground_threshold(i):
    """Paving: big worn slabs, joints full of grit, a weed in a crack."""
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, GRASS, 3)
    rnd = random.Random(1400 + i)
    # the joint along the bottom and right of each slab, worn in places
    for k in range(T):
        if hsh(k, 0, 40 + i) > 0.15:
            b.px(k, 15, GRASS, 2)
        if hsh(k, 1, 40 + i) > 0.15:
            b.px(15, k, GRASS, 2)
    # a lit lip along the top and left, broken up
    for k in range(1, 14):
        if hsh(k, 2, 40 + i) > 0.55:
            b.px(k, 0, GRASS, 4)
        if hsh(k, 3, 40 + i) > 0.7:
            b.px(0, k, GRASS, 4)
    if i in (1, 2):
        # an older slab, a little darker
        for y in range(1, 14):
            for x in range(1, 14):
                if hsh(x, y, 60 + i) < 0.06:
                    b.px(x, y, GRASS, 2)
    if i >= 3:
        # a crack running out of a joint
        x, y = rnd.randint(3, 12), 2
        for _ in range(rnd.randint(3, 5)):
            b.px(x, y, GRASS, 1)
            x += rnd.choice((-1, 0, 1))
            y += 1
    if i == 4:
        x = rnd.randint(2, 12)
        b.px(x, 15, GREEN, 3)
        b.px(x + 1, 14, GREEN, 4)
        b.px(x - 1, 14, GREEN, 4)
    if i == 5:
        x, y = rnd.randint(2, 12), rnd.randint(2, 5)
        b.px(x, y, LINEN, 4)
        b.px(x + 1, y, LINEN, 3)
    return b


def ground_rootbed(i):
    """Woven loam: the ground grown in strands, like a basket left in the
    rain, with teal running in the weave."""
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, GRASS, 3)
    for y in range(T):
        for x in range(T):
            u = (x + y) % 8
            v = (x - y + 32) % 8
            if (u == 0 and (y // 4) % 2 == 0) or (v == 0 and (y // 4) % 2 == 1):
                b.px(x, y, GRASS, 2)
            elif u == 1 and (y // 4) % 2 == 0 and hsh(x, y, i) > 0.5:
                b.px(x, y, GRASS, 4)
    rnd = random.Random(1500 + i)
    if i >= 2:
        x, y = rnd.randint(2, 12), rnd.randint(2, 12)
        for _ in range(4):
            b.px(x, y, PORTAL, 2)
            x += 1
            y += rnd.choice((0, 1))
    if i == 5:
        x, y = rnd.randint(3, 12), rnd.randint(3, 12)
        b.px(x, y, PORTAL, 5)
        b.px(x + 1, y, PORTAL, 3)
    return b


GROUNDS = {'orchard': ground_orchard, 'yards': ground_yards, 'hollow': ground_hollow,
           'threshold': ground_threshold, 'rootbed': ground_rootbed}


def biome_road(biome, mask, seed):
    """Every biome's road keeps the Windbreak's ragged edge but has its own
    surface: ruts, concrete, worn stone, dressed stone, a root runner."""
    if biome == 'orchard':
        return road(mask, seed)              # a cart track: the khaki here is packed earth
    b = Buf(T, T)
    rnd = random.Random(seed * 13 + mask)
    if biome == 'yards':
        b.rect(0, 0, T - 1, T - 1, STONE, 3)
        b.hline(0, 15, 7, STONE, 1)
        b.vline((seed * 5) % 16, 0, 6, STONE, 1)
        b.vline((seed * 5 + 8) % 16, 8, 15, STONE, 1)
        b.hline(0, 15, 8, STONE, 4)
        for _ in range(4):
            b.px(rnd.randint(1, 14), rnd.randint(1, 14), STONE, 2)
        if seed % 3 == 0:
            x, y = rnd.randint(3, 11), rnd.randint(2, 4)
            for _ in range(6):
                b.px(x, y, STONE, 1)
                x += rnd.choice((-1, 0, 1))
                y += 1
        return _edge_cut(b, mask, seed + 9, 2, rim=(STONE, 2, 4))
    if biome == 'hollow':
        b.rect(0, 0, T - 1, T - 1, KHAKI, 3)
        for _ in range(6):
            x, y = rnd.randint(1, 13), rnd.randint(1, 14)
            b.px(x, y, KHAKI, rnd.choice((2, 4)))
            b.px(x + 1, y, KHAKI, 2)
        return _edge_cut(b, mask, seed + 4, 3, rim=(KHAKI, 2, 4))
    if biome == 'threshold':
        b.rect(0, 0, T - 1, T - 1, KHAKI, 3)
        for row, y in enumerate((0, 8)):
            b.hline(0, 15, y + 7, KHAKI, 2)
            for x in range(16):
                if hsh(x, y, seed) > 0.4:
                    b.px(x, y, KHAKI, 4)
            for x in range((row * 4 + seed) % 8, 16, 8):
                b.vline(x, y, y + 6, KHAKI, 2)
        return _edge_cut(b, mask, seed + 2, 2, rim=(KHAKI, 1, 4))
    # rootbed: a runner of pale root laid flat
    b.rect(0, 0, T - 1, T - 1, BONE, 2)
    for y in range(0, T, 4):
        for x in range(T):
            if hsh(x, y, seed) > 0.3:
                b.px(x, y, BONE, 1)
            if hsh(x, y + 1, seed) > 0.8:
                b.px(x, y + 1, BONE, 3)
    if seed % 2 == 0:
        b.px(rnd.randint(3, 12), rnd.randint(3, 12), PORTAL, 4)
    return _edge_cut(b, mask, seed + 7, 3, rim=(BONE, 1, 3))


def floor_tile(biome, i):
    b = Buf(T, T)
    rnd = random.Random(1600 + i)
    if biome == 'orchard':
        # a packing shed: straw over boards
        for row in range(4):
            y0 = row * 4
            for x in range(T):
                b.px(x, y0, WOOD, 4)
                b.px(x, y0 + 1, WOOD, 3)
                b.px(x, y0 + 2, WOOD, 3)
                b.px(x, y0 + 3, WOOD, 2)
        for _ in range(10):
            x, y = rnd.randint(0, 14), rnd.randint(0, 15)
            b.px(x, y, STRAW, rnd.choice((3, 4)))
            b.px(x + 1, y, STRAW, 3)
    elif biome == 'yards':
        # tread plate
        b.rect(0, 0, T - 1, T - 1, DARK, 3)
        for y in range(1, T, 4):
            for x in range((y // 4) % 2 * 2, T, 4):
                b.px(x, y, DARK, 4)
                b.px(x + 1, y + 1, DARK, 2)
        weather(b, 0, 0, 15, 15, DARK, 40 + i, streaks=False)
        if i == 2:
            b.ellipse(10, 9, 3, 2, RUST, 2)
    elif biome == 'hollow':
        # an old working: timber boards over rock
        b.rect(0, 0, T - 1, T - 1, STONE, 2)
        for x0 in (1, 9):
            b.rect(x0, 0, x0 + 5, 15, WOOD, 2 if (x0 + i) % 2 else 3)
            b.vline(x0, 0, 15, WOOD, 4)
            b.vline(x0 + 5, 0, 15, WOOD, 1)
        b.px(3, 4 + i, STEEL, 4)
        b.px(11, 10 - i, STEEL, 4)
    elif biome == 'threshold':
        # mosaic: a border and a lozenge
        b.rect(0, 0, T - 1, T - 1, LINEN, 3)
        for k in range(T):
            b.px(k, 0, STONE, 2)
            b.px(0, k, STONE, 2)
        for k in range(8):
            for (x, y) in ((8 + k // 2, 1 + k), (8 - k // 2, 1 + k), (8 + k // 2, 15 - k), (8 - k // 2, 15 - k)):
                b.px(x, y, (BRASS, VOID, BLUE)[i], 3)
        b.px(8, 8, LINEN, 5)
    else:
        # a hollow inside a root: smooth and ribbed
        b.rect(0, 0, T - 1, T - 1, WOOD, 2)
        for y in range(0, T, 3):
            b.hline(0, 15, y, WOOD, 3)
        b.px(rnd.randint(2, 13), rnd.randint(2, 13), PORTAL, 3)
    return b


def cave_tile(biome, i):
    b = Buf(T, T)
    rnd = random.Random(1700 + i)
    base = {'orchard': DIRT, 'yards': DIRT, 'hollow': STONE, 'threshold': STONE, 'rootbed': DIRT}[biome]
    b.rect(0, 0, T - 1, T - 1, base, 1)
    for _ in range(14):
        b.px(rnd.randint(0, 15), rnd.randint(0, 15), base, 2)
    for _ in range(3):
        x, y = rnd.randint(1, 13), rnd.randint(1, 13)
        b.px(x, y, base, 2)
        b.px(x + 1, y, base, 2)
        b.px(x, y - 1, base, 3)
    if biome in ('hollow', 'rootbed') and i == 1:
        b.px(rnd.randint(2, 12), rnd.randint(2, 12), PORTAL, 3)
    return b


def arena_tile(biome, i):
    """The keeper's field: kept quiet so a fight reads on top of it."""
    b = Buf(T, T)
    base = {'orchard': DIRT, 'yards': STONE, 'hollow': KHAKI, 'threshold': KHAKI, 'rootbed': GRASS}[biome]
    for y in range(T):
        for x in range(T):
            s = 3
            h = hsh(x, y, 300 + i)
            if h < 0.12:
                s = 2
            elif h > 0.92:
                s = 4
            b.px(x, y, base, s)
    if biome == 'yards':
        b.hline(0, 15, 15, STONE, 2)
        b.vline(15, 0, 15, STONE, 2)
    elif biome == 'threshold':
        b.hline(0, 15, 0, KHAKI, 4)
        b.hline(0, 15, 15, KHAKI, 2)
    return b


# =============================================================== the tall things

def orchard_tree(seed, dead=False):
    """A grafted fruit tree: one trunk, two crowns that do not agree, the
    join bound in tape. Fruit of the wrong colour on the wrong side."""
    b = Buf(40, 56)
    rnd = random.Random(seed)
    shadow(b, 20, 51, 12, 3)
    tr = Buf(40, 56)
    limb(tr, [(20, 50), (20, 40), (19, 32)], 5, WOOD)
    tr.rect(16, 49, 24, 51, WOOD, 2)
    # the two grafted limbs
    limb(tr, [(19, 33), (14, 26), (10, 20)], 3, WOOD)
    limb(tr, [(20, 33), (26, 27), (30, 21)], 3, WOOD)
    # tape round the join
    for y in (33, 35):
        tr.hline(17, 22, y, LINEN, 4)
        tr.hline(17, 22, y + 1, LINEN, 2)
    tr.px(23, 34, LINEN, 3)
    tr.outline(ramp_override=INK)
    if dead:
        limb(tr, [(10, 20), (6, 13), (7, 7)], 2, WOOD)
        limb(tr, [(30, 21), (34, 14), (32, 8)], 2, WOOD)
        limb(tr, [(14, 26), (18, 17)], 1, WOOD)
        tr.outline(ramp_override=INK)
        b.blit(tr)
        return b
    b.blit(tr)
    # left crown in the tree's own green, right crown a borrowed olive
    for side, ramp_, blobs in ((-1, GREEN, [(11, 20, 9, 7), (8, 13, 7, 6), (15, 10, 7, 6), (13, 25, 7, 5)]),
                               (1, OLIVE, [(29, 21, 9, 7), (32, 14, 7, 6), (25, 11, 7, 6), (27, 26, 7, 5)])):
        for k, (cx, cy, rx, ry) in enumerate(blobs):
            cx += rnd.randint(-1, 1)
            cn = Buf(40, 56)
            blob(cn, cx, cy, rx, ry, ramp_, seed * 10 + k + side, 0.2)
            for _ in range(3):
                lx, ly = cx + rnd.randint(-int(rx) + 2, 0), cy + rnd.randint(-int(ry) + 1, 0)
                if cn.filled(lx, ly):
                    cn.px(lx, ly, ramp_, 5)
            cn.outline()
            b.blit(cn)
    # fruit: red on the green side, pale gold on the olive
    for (fx, fy, r_) in ((9, 18, RED), (14, 23, RED), (6, 12, RED), (30, 19, STRAW), (33, 13, STRAW), (26, 25, STRAW)):
        fx += rnd.randint(-1, 1)
        b.px(fx, fy, r_, 4)
        b.px(fx + 1, fy, r_, 3)
        b.px(fx, fy + 1, r_, 3)
        b.px(fx + 1, fy + 1, r_, 2)
    b.px(20 + rnd.randint(-2, 2), 15, PORTAL, 5)
    return b


def yards_post(seed, dead=False):
    """A signal post or a lamp standard, leaning: the yards grow these where
    a field would grow trees. A dead one has lost its head."""
    b = Buf(40, 56)
    rnd = random.Random(seed)
    shadow(b, 20, 51, 9, 2.5)
    p = Buf(40, 56)
    lean = rnd.choice((-1, 1))
    # concrete foot
    box(p, 15, 46, 25, 51, STONE, 3)
    # the pole: girder lattice
    top = 10 if not dead else 22
    for y in range(top, 47):
        x = 20 + int(lean * (46 - y) / 14)
        p.px(x - 2, y, STEEL, 2)
        p.px(x + 2, y, STEEL, 3)
        if (y + seed) % 4 == 0:
            p.line(x - 2, y, x + 2, y + 3, STEEL, 2)
        else:
            p.px(x - 1, y, INK, 1)
            p.px(x + 1, y, INK, 1)
            p.px(x, y, INK, 1)
    xt = 20 + int(lean * (46 - top) / 14)
    if dead:
        # snapped, wires hanging
        p.line(xt - 2, top, xt + 3, top - 3, STEEL, 3)
        p.line(xt + 3, top - 3, xt + 9, top + 6, DARK, 2)
        p.line(xt - 2, top, xt - 8, top + 9, DARK, 2)
    else:
        if seed % 2:
            # a signal arm and a lamp in a cage
            box(p, xt - 9, top - 1, xt + 9, top + 2, RUST, 3)
            box(p, xt + 6, top - 7, xt + 11, top - 1, DARK, 3)
            p.px(xt + 8, top - 5, EMBER, 5)
            p.px(xt + 9, top - 5, EMBER, 4)
            p.px(xt + 8, top - 4, BRASS, 4)
        else:
            # a lamp head
            box(p, xt - 6, top - 5, xt + 6, top, DARK, 3)
            p.hline(xt - 5, xt + 5, top + 1, BRASS, 4)
            p.px(xt - 1, top + 2, LINEN, 5)
            p.px(xt + 1, top + 2, LINEN, 4)
        # a wire away to somewhere
        for k in range(14):
            p.px(xt + 3 + k, top + 1 + (k * k) // 40, DARK, 2)
    weather(p, 15, 46, 25, 51, STONE, seed)
    p.outline(ramp_override=INK)
    b.blit(p)
    return b


def hollow_cap(seed, dead=False):
    """A glowcap as tall as a person: pale stem, wide domed cap, gills that
    give off a cold light. A dead one has slumped."""
    b = Buf(40, 56)
    rnd = random.Random(seed)
    shadow(b, 20, 51, 11, 3)
    s = Buf(40, 56)
    sway = rnd.choice((-2, -1, 1, 2))
    limb(s, [(20, 51), (20 + sway // 2, 40), (20 + sway, 28)], 5, BONE)
    for y in range(30, 50, 3):
        s.px(18 + sway // 2, y, BONE, 2)
    # a frill ring
    s.ellipse(20 + sway, 33, 5, 1.5, BONE, 4)
    s.outline(ramp_override=INK)
    b.blit(s)
    c = Buf(40, 56)
    cy = 22 if not dead else 30
    if dead:
        blob(c, 22 + sway, cy, 13, 5, GREEN, seed, 0.15)
        for x in range(10 + sway, 35 + sway, 3):
            c.px(x, cy + 4, GREEN, 1)
    else:
        blob(c, 20 + sway, cy, 15, 9, GREEN, seed, 0.12)
        # gills underneath, lit
        for x in range(8 + sway, 33 + sway):
            if c.filled(x, cy + 6):
                c.px(x, cy + 6, PORTAL, 3 if x % 2 else 4)
                c.px(x, cy + 7, PORTAL, 2)
        # spots
        for (dx, dy) in ((-7, -3), (2, -6), (8, -1), (-2, 1)):
            c.px(20 + sway + dx, cy + dy, LINEN, 5)
            c.px(21 + sway + dx, cy + dy, LINEN, 4)
    c.outline(ramp_override=INK)
    b.blit(c)
    if not dead:
        # a smaller cap at the foot
        m = Buf(40, 56)
        limb(m, [(29, 51), (29, 46)], 2, BONE)
        blob(m, 29, 44, 5, 3, GREEN, seed + 1, 0.1)
        m.hline(26, 32, 46, PORTAL, 4)
        m.outline(ramp_override=INK)
        b.blit(m)
    return b


def threshold_column(seed, dead=False):
    """A fluted column, standing or broken off. The dead one is a stump with
    its drum lying beside it."""
    b = Buf(40, 56)
    rnd = random.Random(seed)
    shadow(b, 20, 51, 11, 3)
    c = Buf(40, 56)
    box(c, 12, 46, 28, 51, STONE, 3)         # plinth
    c.hline(12, 28, 46, STONE, 5)
    top = 8 if not dead else 30
    for x in range(14, 27):
        for y in range(top + 4, 46):
            k = (x - 14) % 3
            c.px(x, y, STONE, (2, 4, 3)[k])
    c.vline(14, top + 4, 45, STONE, 2)
    c.vline(26, top + 4, 45, STONE, 1)
    if not dead:
        box(c, 11, top, 29, top + 4, STONE, 3)       # capital
        c.hline(11, 29, top, STONE, 5)
        c.px(12, top + 2, STONE, 1)
        c.px(28, top + 2, STONE, 1)
    else:
        # broken top, jagged
        for x in range(14, 27):
            d = rnd.randint(0, 3)
            for y in range(top + 4, top + 4 + d):
                c.erase(x, y)
        c.hline(14, 26, top + 7, STONE, 4)
    # ivy up one side
    x = 15 + rnd.randint(0, 2)
    for y in range(45, top + 12 + rnd.randint(0, 12), -1):
        c.px(x, y, GREEN, 3 if y % 2 else 4)
        if y % 3 == 0:
            c.px(x + 1, y, GREEN, 2)
        x = max(13, min(18, x + rnd.choice((-1, 0, 0, 1))))
    c.outline(ramp_override=INK)
    b.blit(c)
    if dead:
        d = Buf(40, 56)
        d.ellipse(31, 47, 7, 4, STONE, 3)
        d.ellipse(29, 46, 4, 2, STONE, 4)
        for x in range(25, 38, 3):
            d.px(x, 47, STONE, 2)
        d.outline(ramp_override=INK)
        b.blit(d)
    return b


def root_spire(seed, dead=False):
    """Roots braided upward into a point, a bead of rootglass where they
    meet. The copies come out of things like this."""
    b = Buf(40, 56)
    rnd = random.Random(seed)
    shadow(b, 20, 51, 11, 3)
    s = Buf(40, 56)
    top = 6 if not dead else 24
    for k, x0 in enumerate((13, 20, 27)):
        pts = [(x0 + (k - 1) * 3, 51), (x0, 40), (20 + (k - 1) * 4 + math.sin(seed + k) * 2, 26), (20, top)]
        limb(s, pts, 3 if k != 1 else 4, BONE if k != 1 else WOOD)
    limb(s, [(10, 51), (8, 47), (5, 46)], 2, BONE)
    limb(s, [(30, 51), (33, 48), (36, 48)], 2, BONE)
    s.outline(ramp_override=INK)
    b.blit(s)
    if not dead:
        g = Buf(40, 56)
        for (gx, gy, h) in ((20, top + 2, 5), (17, top + 10, 3), (23, top + 16, 3)):
            for t in range(h):
                g.px(gx, gy - t, PORTAL, 5 if t >= h - 2 else 3)
                g.px(gx + 1, gy - t + 1, PORTAL, 2)
        g.outline(ramp_override=INK)
        b.blit(g)
    else:
        b.px(20, top + 1, PORTAL, 2)
    return b


TALL = {'orchard': orchard_tree, 'yards': yards_post, 'hollow': hollow_cap, 'threshold': threshold_column, 'rootbed': root_spire}


# =============================================================== the low things

def low_rock(biome, i):
    w, h = ((20, 16), (24, 20))[i]
    b = Buf(w + 2, h + 4)
    shadow(b, w / 2 + 1, h + 1, w / 2 - 1, 2)
    r = Buf(w + 2, h + 4)
    if biome == 'yards':
        # a dumped block of concrete with rebar
        box(r, 2, 4, w - 2, h, STONE, 3)
        r.hline(2, w - 2, 4, STONE, 5)
        r.line(w - 6, 4, w - 3, 0, STEEL, 3)
        r.line(5, 4, 4, 1, STEEL, 2)
        weather(r, 2, 4, w - 2, h, STONE, 30 + i)
    elif biome == 'threshold':
        # a fallen dressed block, one face carved
        box(r, 2, 5, w - 2, h, STONE, 3)
        r.hline(2, w - 2, 5, STONE, 5)
        for x in range(5, w - 4, 4):
            r.px(x, 10, VOID, 3)
            r.px(x + 1, 11, VOID, 2)
        r.hline(3, w - 3, h - 3, STONE, 2)
    elif biome == 'hollow':
        # a stalagmite, wet on top, with a smaller one leaning on it
        for (cx, top, hw) in ((w // 2 + 1, 1, w / 2 - 2), (w // 2 - 4, h // 2 + 1, w / 4)):
            for y in range(top, h + 1):
                t = (y - top) / max(1, h - top)
                half = max(0.6, t * hw + (0.8 if (y // 3) % 2 else 0))
                for x in range(int(cx - half), int(cx + half) + 1):
                    rel = (x - cx) / max(1, half)
                    s = 4 if rel < -0.35 else 3 if rel < 0.4 else 2
                    if (y - top) % 5 == 4:
                        s = max(1, s - 1)
                    r.px(x, y + 1, STONE, s)
            r.px(cx, top + 1, BLUE, 5)
            r.px(cx, top + 2, STONE, 5)
    elif biome == 'rootbed':
        # a lump of rootglass grown through loam
        blob(r, w / 2, h / 2 + 3, w / 2 - 2, h / 2 - 2, STONE, i + 21, 0.1)
        for (dx, hh) in ((-3, 7), (1, 10), (4, 6)):
            for t in range(hh):
                r.px(w // 2 + dx, h // 2 + 1 - t, PORTAL, 5 if t > hh - 3 else 3)
                r.px(w // 2 + dx + 1, h // 2 + 2 - t, PORTAL, 2)
    else:
        # orchard: a mossy field stone
        blob(r, w / 2, h / 2 + 2, w / 2 - 1, h / 2 - 1, STONE, i + 13, 0.12)
        for x in range(3, w - 3):
            if hsh(x, 0, i) < 0.6:
                r.px(x, h // 2 - 2 + int(hsh(x, 1, i) * 3), GREEN, 3)
        r.px(4, h - 2, GREEN, 4)
    r.outline(ramp_override=INK)
    b.blit(r)
    return b, (w // 2 + 1, h + 1)


def biome_wall(biome, seed):
    """Walls of a ruin, the same 16 x 30 block as the Windbreak's."""
    b = Buf(16, 30)
    rnd = random.Random(seed + 50)
    if biome == 'yards':
        # corrugated sheet on a frame
        b.rect(0, 0, 15, 11, STEEL, 3)
        b.hline(0, 15, 0, STEEL, 4)
        b.hline(0, 15, 11, STEEL, 1)
        for x in (3, 9, 13):
            b.vline(x, 2, 9, RUST, 2)
        for x in range(16):
            s = (3, 4, 3, 2)[x % 4]
            b.vline(x, 12, 28, RUST if (x // 4 + seed) % 3 else STEEL, s)
        b.hline(0, 15, 29, RUST, 1)
        rivets(b, 1, 15, 14, 5)
        weather(b, 0, 12, 15, 28, RUST, seed)
        return b
    if biome == 'threshold':
        b.rect(0, 0, 15, 11, STONE, 4)
        b.hline(0, 15, 0, STONE, 5)
        b.hline(0, 15, 11, STONE, 2)
        b.rect(0, 12, 15, 29, STONE, 3)
        for row in range(3):
            y = 12 + row * 6
            b.hline(0, 15, y + 5, STONE, 1)
            off = 0 if row % 2 == 0 else 6
            for x in range(off, 16, 12):
                b.vline(x, y, y + 4, STONE, 1)
            b.hline(0, 15, y, STONE, 4)
        if seed % 2:
            b.rect(5, 19, 10, 22, VOID, 2)
            b.px(7, 20, VOID, 4)
        return b
    if biome == 'orchard':
        # drystone, mossed on top
        b.rect(0, 0, 15, 11, STONE, 4)
        for x in range(16):
            b.px(x, 0, GREEN, 3 if x % 3 else 4)
            b.px(x, 1, GREEN, 2 if x % 2 else 3)
        b.hline(0, 15, 11, STONE, 2)
        b.rect(0, 12, 15, 29, STONE, 2)
        for _ in range(9):
            cx, cy = rnd.randint(1, 14), rnd.randint(13, 27)
            blob(b, cx, cy, rnd.randint(2, 3), rnd.randint(1, 2), STONE)
        b.hline(0, 15, 29, STONE, 1)
        return b
    if biome == 'hollow':
        b.rect(0, 0, 15, 11, STONE, 3)
        for _ in range(3):
            blob(b, rnd.randint(2, 13), rnd.randint(2, 9), rnd.randint(2, 4), 2, STONE)
        b.rect(0, 12, 15, 29, STONE, 2)
        for _ in range(6):
            blob(b, rnd.randint(2, 13), rnd.randint(14, 26), rnd.randint(2, 4), rnd.randint(2, 3), STONE)
        b.hline(0, 15, 29, STONE, 1)
        if seed % 2:
            for t in range(4):
                b.px(11, 18 - t, PORTAL, 5 if t > 1 else 3)
        return b
    # rootbed: a wall of roots, packed
    b.rect(0, 0, 15, 11, BONE, 3)
    b.rect(0, 12, 15, 29, WOOD, 2)
    for k in range(5):
        x = 1 + k * 3
        limb(b, [(x, 29), (x + rnd.randint(-1, 1), 20), (x + rnd.randint(-1, 1), 12)], 2, BONE if k % 2 else WOOD)
    for x in range(16):
        b.px(x, 0, BONE, 4)
    b.px(rnd.randint(2, 13), rnd.randint(15, 25), PORTAL, 4)
    return b


# =============================================================== debris and landmarks

def orchard_bits(pack, pal):
    # windfall: a scatter of fruit
    b = Buf(18, 10)
    rnd = random.Random(3)
    for k in range(5):
        x, y = rnd.randint(2, 14), rnd.randint(2, 7)
        r_ = RED if k % 2 else STRAW
        b.px(x, y, r_, 4)
        b.px(x + 1, y, r_, 3)
        b.px(x, y + 1, r_, 3)
        b.px(x + 1, y + 1, r_, 2)
    b.outline(ramp_override=INK)
    pack.prop('b_orchard_windfall', b, (9, 6), pal)
    # a picking ladder, fallen
    b = Buf(26, 12)
    b.line(1, 9, 24, 3, WOOD, 3)
    b.line(2, 11, 25, 5, WOOD, 2)
    for t in range(3, 23, 4):
        b.line(t, 9 - t * 6 // 23, t + 1, 11 - t * 6 // 23, WOOD, 4)
    b.outline(ramp_override=INK)
    pack.prop('b_orchard_ladder', b, (13, 9), pal)
    # a picking basket
    b = Buf(16, 14)
    shadow(b, 8, 12, 6, 1.5)
    c = Buf(16, 14)
    box(c, 2, 4, 13, 11, STRAW, 3)
    for y in range(5, 11, 2):
        c.hline(3, 12, y, STRAW, 2)
    for x in (4, 7, 10):
        c.px(x, 3, RED, 4)
        c.px(x + 1, 3, RED, 3)
    c.px(6, 2, STRAW, 4)
    c.outline(ramp_override=INK)
    b.blit(c)
    pack.prop('b_orchard_basket', b, (8, 12), pal)
    # a straw beehive skep, humming
    frames = []
    for f in range(4):
        b = Buf(18, 22)
        shadow(b, 9, 20, 7, 1.5)
        s = Buf(18, 22)
        for k in range(5):
            y = 6 + k * 3
            hw = 3 + k
            s.rect(9 - hw, y, 9 + hw, y + 2, STRAW, 3)
            s.hline(9 - hw, 9 + hw, y, STRAW, 4)
            s.hline(9 - hw, 9 + hw, y + 2, STRAW, 2)
        s.rect(7, 16, 10, 19, INK, 1)
        s.outline(ramp_override=INK)
        b.blit(s)
        for k in range(3):
            a = f * 1.6 + k * 2.1
            b.px(9 + math.cos(a) * 7, 8 + math.sin(a) * 4, DARK, 3)
        frames.append(b)
    pack.prop('b_orchard_skep', frames, (9, 20), pal)
    # reeds
    for i in range(2):
        b = Buf(16, 22)
        rnd = random.Random(40 + i)
        for k in range(7):
            x = 2 + k * 2
            h = rnd.randint(10, 18)
            limb(b, [(x, 20), (x + rnd.randint(-1, 1), 20 - h // 2), (x + rnd.randint(-2, 2), 20 - h)], 1, GREEN if k % 2 else OLIVE)
            if k % 3 == 0:
                b.rect(x, 20 - h, x + 1, 20 - h + 3, WOOD, 3)
        b.outline(ramp_override=INK)
        pack.prop('b_orchard_reeds_%d' % i, b, (8, 20), pal)
    # a lily pad cluster on still water
    b = Buf(18, 10)
    for (cx, cy, r) in ((5, 5, 3.5), (12, 4, 3), (10, 7, 2.5)):
        b.ellipse(cx, cy, r, r * 0.6, GREEN, 3)
        b.px(int(cx), int(cy - r * 0.6) + 1, GREEN, 5)
        b.px(int(cx) + 1, int(cy), BLUE, 3)
    b.px(12, 3, LINEN, 5)
    b.outline(ramp_override=INK)
    pack.prop('b_orchard_lily', b, (9, 6), pal)
    # a cider press: the orchard's landmark
    b = Buf(40, 38)
    shadow(b, 20, 35, 17, 2.5)
    c = Buf(40, 38)
    box(c, 6, 20, 34, 34, WOOD, 3)
    for x in range(8, 34, 4):
        c.vline(x, 21, 33, WOOD, 2)
    box(c, 4, 8, 36, 12, WOOD, 4)
    c.rect(18, 0, 22, 20, STEEL, 3)
    c.vline(18, 0, 20, STEEL, 5)
    for y in range(1, 19, 3):
        c.hline(18, 22, y, STEEL, 2)
    c.ellipse(20, 24, 8, 3, RED, 2)
    c.px(14, 33, RED, 3)
    c.rect(28, 31, 32, 34, WOOD, 2)
    c.outline(ramp_override=INK)
    b.blit(c)
    pack.prop('b_orchard_press', b, (20, 35), pal)
    # bog: the hazard pool (flat, drawn under everything)
    b = Buf(48, 24)
    b.ellipse(24, 12, 23, 10, BLUE, 2)
    b.ellipse(22, 10, 15, 6, BLUE, 3)
    b.ellipse(27, 14, 8, 3, DIRT, 2)
    for (x, y) in ((10, 8), (35, 15), (20, 6)):
        b.px(x, y, LINEN, 5)
        b.px(x + 1, y, BLUE, 4)
    pack.prop('b_orchard_bog', b, (24, 12), pal)


def yards_bits(pack, pal):
    # a stack of oil drums
    b = Buf(28, 30)
    shadow(b, 14, 27, 12, 2)
    s = Buf(28, 30)
    for (x0, y0, r_) in ((2, 13, RUST), (14, 13, BLUE), (8, 1, RUST)):
        box(s, x0, y0, x0 + 11, y0 + 13, r_, 3)
        s.hline(x0, x0 + 11, y0 + 4, STEEL, 2)
        s.hline(x0, x0 + 11, y0 + 9, STEEL, 2)
        weather(s, x0, y0, x0 + 11, y0 + 13, r_, x0 + y0)
    s.px(18, 18, BRASS, 5)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_yards_drums', b, (14, 27), pal)
    # a shipping crate
    b = Buf(34, 26)
    shadow(b, 17, 23, 15, 2)
    s = Buf(34, 26)
    box(s, 2, 4, 31, 22, BLUE, 3)
    for x in range(4, 31, 3):
        s.vline(x, 5, 21, BLUE, 2)
    box(s, 2, 0, 31, 4, BLUE, 4)
    s.rect(12, 9, 21, 15, LINEN, 3)
    s.hline(13, 20, 11, INK, 2)
    s.hline(13, 18, 13, INK, 2)
    weather(s, 2, 4, 31, 22, BLUE, 7)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_yards_container', b, (17, 23), pal)
    # rails: a short length of track (flat)
    b = Buf(34, 12)
    for x in range(1, 33, 5):
        b.rect(x, 1, x + 2, 10, WOOD, 2)
        b.hline(x, x + 2, 1, WOOD, 4)
    b.hline(0, 33, 3, STEEL, 4)
    b.hline(0, 33, 4, STEEL, 2)
    b.hline(0, 33, 8, STEEL, 4)
    b.hline(0, 33, 9, STEEL, 2)
    pack.prop('b_yards_rails', b, (17, 6), pal)
    # a tyre stack
    b = Buf(18, 18)
    shadow(b, 9, 16, 8, 1.5)
    s = Buf(18, 18)
    for k in range(3):
        y = 12 - k * 4
        s.ellipse(9, y, 7, 2.5, DARK, 3)
        s.ellipse(9, y - 1, 3, 1, INK, 1)
        s.hline(3, 15, y + 1, DARK, 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_yards_tyres', b, (9, 16), pal)
    # chain and hook on the ground
    b = Buf(22, 8)
    for k in range(9):
        x = 1 + k * 2
        b.rect(x, 3 + (k % 2), x + 1, 4 + (k % 2), STEEL, 3 if k % 2 else 4)
    b.line(19, 2, 21, 6, STEEL, 4)
    b.outline(ramp_override=INK)
    pack.prop('b_yards_chain', b, (11, 5), pal)
    # the landmark: a crane hook hanging off a gantry leg
    b = Buf(40, 60)
    shadow(b, 18, 57, 14, 2.5)
    s = Buf(40, 60)
    for x0 in (8, 26):
        for y in range(10, 58):
            s.px(x0, y, RUST, 3)
            s.px(x0 + 1, y, RUST, 2)
            if y % 6 == 0:
                s.line(x0, y, x0 + 1, y + 5, RUST, 4)
    box(s, 4, 6, 34, 11, RUST, 3)
    rivets(s, 6, 34, 8, 4)
    for y in range(12, 32):
        s.px(20, y, STEEL, 2 if y % 2 else 4)
    s.ellipse(20, 35, 3, 3, STEEL, 3)
    s.ellipse(20, 35, 1.5, 1.5, INK, 1)
    s.line(20, 38, 23, 43, STEEL, 3, width=2)
    weather(s, 4, 6, 34, 11, RUST, 9)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_yards_crane', b, (18, 57), pal)
    # oil slick: the hazard (flat). It burns when something explodes on it.
    b = Buf(40, 20)
    b.ellipse(20, 10, 19, 8, DARK, 2)
    b.ellipse(17, 8, 10, 4, DARK, 3)
    for (x, y, r_) in ((12, 7, VOID), (24, 11, BLUE), (18, 6, PORTAL)):
        b.px(x, y, BLUE, 4)
        b.px(x + 1, y, r_, 3)
    pack.prop('b_yards_oil', b, (20, 10), pal)
    # oil on fire
    frames = []
    for f in range(4):
        b = Buf(40, 28)
        b.ellipse(20, 18, 19, 8, DARK, 1)
        rnd = random.Random(f + 1)
        for k in range(9):
            x = 4 + k * 4 + rnd.randint(-1, 1)
            h = 4 + (k * 7 + f * 3) % 7
            for t in range(h):
                b.px(x, 18 - t, EMBER, 5 if t < 2 else 4 if t < h - 2 else 3)
                if t < h - 3:
                    b.px(x + 1, 18 - t, EMBER, 3)
        frames.append(b)
    pack.prop('b_yards_oilfire', frames, (20, 18), pal)


def hollow_bits(pack, pal):
    # glowcaps at the foot of a wall (they give light; the game adds it)
    for i in range(2):
        b = Buf(18, 14)
        rnd = random.Random(60 + i)
        for k in range(3 + i):
            x = 3 + k * 4 + rnd.randint(-1, 1)
            h = rnd.randint(3, 6)
            limb(b, [(x, 13), (x, 13 - h)], 1, BONE)
            b.ellipse(x, 12 - h, 2.5, 1.5, GREEN, 3)
            b.px(x - 1, 13 - h, PORTAL, 5)
            b.px(x + 1, 13 - h, PORTAL, 4)
        b.outline(ramp_override=INK)
        pack.prop('b_hollow_caps_%d' % i, b, (9, 13), pal)
    # a web strung between rocks (flat): the hazard that slows
    b = Buf(40, 28)
    cx, cy = 20, 14
    for k in range(8):
        a = k / 8 * math.tau
        b.line(cx, cy, cx + math.cos(a) * 19, cy + math.sin(a) * 13, LINEN, 3)
    for r in (4, 8, 12, 16):
        pts = []
        for k in range(9):
            a = k / 8 * math.tau
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r * 0.68))
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            b.line(x0, y0, x1, y1, LINEN, 2 if r > 8 else 4)
    pack.prop('b_hollow_web', b, (20, 14), pal)
    # a still pool (flat)
    b = Buf(44, 22)
    b.ellipse(22, 11, 21, 9, BLUE, 2)
    b.ellipse(19, 9, 12, 5, BLUE, 3)
    b.px(14, 7, LINEN, 5)
    b.px(28, 13, PORTAL, 4)
    for x in range(3, 41, 5):
        b.px(x, 11 + int(math.sin(x) * 6), STONE, 3)
    pack.prop('b_hollow_pool', b, (22, 11), pal)
    # bones of something that crawled in
    b = Buf(22, 12)
    for k in range(4):
        b.line(4 + k * 4, 9, 6 + k * 4, 3, BONE, 3)
    b.line(2, 7, 20, 7, BONE, 4)
    b.ellipse(19, 5, 3, 2, BONE, 4)
    b.px(19, 5, INK, 0)
    b.outline(ramp_override=INK)
    pack.prop('b_hollow_ribs', b, (11, 8), pal)
    # a spore vent: a cracked mound that breathes out poison (the hazard)
    frames = []
    for f in range(4):
        b = Buf(24, 20)
        shadow(b, 12, 17, 10, 2)
        v = Buf(24, 20)
        blob(v, 12, 13, 10, 5, STONE, 4, 0.1)
        v.ellipse(12, 11, 3.5, 1.5, INK, 1)
        for k in range(3):
            v.px(9 + k * 3, 14 + (k % 2), GREEN, 4)
        v.outline(ramp_override=INK)
        b.blit(v)
        for k in range(f + 1):
            b.px(12 + (k % 2) * 2 - 1, 9 - k * 2, GREEN, 5 - (k % 2))
        frames.append(b)
    pack.prop('b_hollow_vent', frames, (12, 17), pal)
    # a minecart, on its side
    b = Buf(30, 22)
    shadow(b, 15, 19, 13, 2)
    s = Buf(30, 22)
    box(s, 3, 4, 25, 15, RUST, 3)
    s.hline(3, 25, 9, STEEL, 2)
    wheel(s, 8, 17, 3)
    wheel(s, 21, 17, 3)
    blob(s, 14, 4, 8, 3, STONE, 2, 0.2)
    weather(s, 3, 4, 25, 15, RUST, 3)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_hollow_cart', b, (15, 19), pal)


def threshold_bits(pack, pal):
    # rubble
    for i in range(2):
        b = Buf(22, 12)
        rnd = random.Random(80 + i)
        for k in range(5):
            x, y = rnd.randint(3, 17), rnd.randint(4, 8)
            box(b, x - 2, y - 1, x + 2, y + 2, STONE, rnd.choice((2, 3, 4)))
        b.outline(ramp_override=INK)
        pack.prop('b_threshold_rubble_%d' % i, b, (11, 9), pal)
    # pages, blowing
    frames = []
    for f in range(4):
        b = Buf(20, 12)
        for k in range(3):
            x = 3 + k * 6 + int(math.sin(f + k) * 2)
            y = 4 + (k * 3 + f) % 4
            b.rect(x, y, x + 3, y + 2, LINEN, 4)
            b.hline(x, x + 2, y + 1, INK, 3)
        b.outline(ramp_override=INK)
        frames.append(b)
    pack.prop('b_threshold_pages', frames, (10, 8), pal)
    # a fallen statue's head
    b = Buf(24, 20)
    shadow(b, 12, 18, 10, 2)
    s = Buf(24, 20)
    blob(s, 12, 10, 9, 8, STONE, 7, 0.08)
    s.rect(7, 8, 9, 9, INK, 1)
    s.rect(14, 8, 16, 9, INK, 1)
    s.hline(9, 14, 13, STONE, 1)
    s.px(12, 11, STONE, 2)
    s.line(5, 3, 9, 1, STONE, 4)
    s.px(18, 5, VOID, 3)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_threshold_head', b, (12, 18), pal)
    # a lantern post
    b = Buf(12, 30)
    shadow(b, 6, 28, 4, 1)
    s = Buf(12, 30)
    s.rect(5, 8, 6, 27, STEEL, 3)
    box(s, 2, 2, 9, 8, BRASS, 3)
    s.rect(4, 4, 7, 6, STRAW, 5)
    box(s, 3, 26, 8, 28, STONE, 3)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_threshold_lamp', b, (6, 28), pal)
    # the landmark: a half-built arch, the mason's own work
    b = Buf(56, 52)
    shadow(b, 28, 49, 24, 3)
    s = Buf(56, 52)
    for x0 in (6, 40):
        for k in range(8):
            y = 46 - k * 5
            box(s, x0, y, x0 + 9, y + 4, STONE, 3 if k % 2 else 4)
    for k in range(5):
        a = math.pi - k / 8 * math.pi
        x = 28 + math.cos(a) * 17 - 4
        y = 12 - math.sin(a) * 9
        box(s, int(x), int(y), int(x) + 8, int(y) + 5, STONE, 3)
    s.line(44, 4, 50, 0, WOOD, 3, width=2)
    s.line(50, 0, 50, 10, STEEL, 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_threshold_arch', b, (28, 49), pal)
    # a rune-cut flagstone (flat): the hazard. Lit, it is about to go off.
    for lit in (False, True):
        b = Buf(24, 16)
        b.rect(1, 1, 22, 14, KHAKI, 2 if not lit else 3)
        b.hline(1, 22, 1, KHAKI, 4)
        r_, s_ = (VOID, 3) if not lit else (VOID, 5)
        for (x0, y0, x1, y1) in ((6, 4, 12, 11), (12, 11, 18, 4), (6, 4, 18, 4), (9, 8, 15, 8)):
            b.line(x0, y0, x1, y1, r_, s_)
        b.outline(ramp_override=INK)
        pack.prop('b_threshold_rune' + ('_lit' if lit else ''), b, (12, 8), pal)


def rootbed_bits(pack, pal):
    # root loops breaking the surface
    for i in range(2):
        b = Buf(22, 12)
        rnd = random.Random(90 + i)
        for k in range(2):
            x0 = 3 + k * 9
            limb(b, [(x0, 10), (x0 + 2, 3 + rnd.randint(0, 2)), (x0 + 6, 3), (x0 + 7, 10)], 2, BONE)
        b.outline(ramp_override=INK)
        pack.prop('b_rootbed_loops_%d' % i, b, (11, 10), pal)
    # motes of rootglass, drifting (animated)
    frames = []
    for f in range(4):
        b = Buf(16, 20)
        for k in range(4):
            y = 17 - ((k * 5 + f * 2) % 16)
            x = 3 + k * 3 + int(math.sin(f * 0.8 + k) * 1.5)
            b.px(x, y, PORTAL, 5)
            b.px(x, y + 1, PORTAL, 3)
        frames.append(b)
    pack.prop('b_rootbed_motes', frames, (8, 18), pal)
    # an eye in the loam, half open
    for open_ in (False, True):
        b = Buf(14, 8)
        b.ellipse(7, 4, 6, 3 if open_ else 1.2, BONE, 4)
        if open_:
            b.ellipse(7, 4, 2, 2, PORTAL, 3)
            b.px(7, 4, INK, 0)
        b.outline(ramp_override=INK)
        pack.prop('b_rootbed_eye' + ('_open' if open_ else ''), b, (7, 5), pal)
    # a husk half taken back into the ground
    b = Buf(26, 16)
    shadow(b, 13, 14, 11, 1.5)
    s = Buf(26, 16)
    s.ellipse(12, 10, 9, 4, LINEN, 2)
    s.ellipse(19, 8, 3, 3, LINEN, 3)
    for k in range(5):
        limb(s, [(4 + k * 4, 14), (5 + k * 4, 8), (7 + k * 4, 6)], 1, BONE)
    s.px(19, 8, PORTAL, 4)
    s.outline(ramp_override=INK)
    b.blit(s)
    pack.prop('b_rootbed_taken', b, (13, 14), pal)
    # a root snare (flat), opening: the hazard
    frames = []
    for f in range(4):
        b = Buf(28, 18)
        b.ellipse(14, 9, 12, 6, DIRT, 1)
        for k in range(6):
            a = k / 6 * math.tau + f * 0.15
            r = 4 + f * 2
            limb(b, [(14, 9), (14 + math.cos(a) * r, 9 + math.sin(a) * r * 0.5)], 1, BONE)
        b.px(14, 9, PORTAL, 5)
        frames.append(b)
    pack.prop('b_rootbed_snare', frames, (14, 9), pal)


BITS = {'orchard': orchard_bits, 'yards': yards_bits, 'hollow': hollow_bits, 'threshold': threshold_bits, 'rootbed': rootbed_bits}


# =============================================================== gathering nodes and materials

def nodes(pack):
    # rare metal: a seam of bright ore in dark rock (yards, threshold)
    pal = P('yards')
    b = Buf(26, 24)
    shadow(b, 13, 21, 11, 2)
    r = Buf(26, 24)
    blob(r, 13, 13, 11, 8, DARK, 19, 0.12)
    blob(r, 9, 10, 5, 5, DARK, 20, 0.1)
    for (x, y) in ((6, 11), (14, 8), (17, 15), (10, 16), (19, 11)):
        r.rect(x, y, x + 2, y + 1, STEEL, 4)
        r.px(x, y, LINEN, 5)
        r.px(x + 2, y + 1, STEEL, 2)
    r.outline(ramp_override=INK)
    b.blit(r)
    pack.prop('node_rare_metal', b, (13, 21), pal)
    # rootglass: a cluster of teal crystal (hollow, threshold, rootbed)
    pal = P('hollow')
    b = Buf(24, 28)
    shadow(b, 12, 25, 10, 2)
    r = Buf(24, 28)
    blob(r, 12, 21, 9, 4, STONE, 4, 0.1)
    for (x, h, w) in ((7, 12, 2), (11, 18, 3), (16, 10, 2), (14, 7, 1)):
        for t in range(h):
            for dx in range(w):
                r.px(x + dx, 21 - t, PORTAL, 5 if dx == 0 and t > 2 else 3 if dx == 0 else 2)
        r.px(x, 21 - h, PORTAL, 5)
    r.outline(ramp_override=INK)
    b.blit(r)
    pack.prop('node_rootglass', b, (12, 25), pal)
    # glowcap: a clump of bright mushrooms (hollow)
    b = Buf(22, 18)
    shadow(b, 11, 16, 9, 1.5)
    r = Buf(22, 18)
    for (x, h, rad) in ((5, 6, 3), (11, 10, 4), (16, 5, 3)):
        limb(r, [(x, 16), (x, 16 - h)], 2, BONE)
        r.ellipse(x, 15 - h, rad, rad * 0.6, GREEN, 3)
        r.hline(x - rad + 1, x + rad - 1, 16 - h, PORTAL, 4)
        r.px(x - 1, 14 - h, LINEN, 5)
    r.outline(ramp_override=INK)
    b.blit(r)
    pack.prop('node_glowcap', b, (11, 16), pal)


ICON_LEG = dict(LEG)
ICON_LEG.update({'1': (PORTAL, 2), '2': (PORTAL, 3), '3': (PORTAL, 5), '5': (GREEN, 2), '6': (GREEN, 3), '7': (GREEN, 5)})

ICONS = {
    'rare_metal': ["................",
                   "................",
                   "................",
                   "......sstt......",
                   "....ssSSTTtt....",
                   "...sSSSSSSTTt...",
                   "..dsSSSSSSSSTt..",
                   "..dssSSSSSSSSt..",
                   "..ddsssSSSSSSs..",
                   "...ddssssSSSs...",
                   "....dddsssss....",
                   "......dddd......",
                   "................",
                   "................",
                   "................",
                   "................"],
    'rootglass': ["................",
                  "........3.......",
                  ".......32.......",
                  "......322.......",
                  "...3..3221......",
                  "...32.3221..3...",
                  "...3213221.32...",
                  "...3213221.321..",
                  "...3213221.321..",
                  "...2213221.221..",
                  "....11222111....",
                  "...QQQQQQQQQQ...",
                  "...VVQQQQQQVV...",
                  "................",
                  "................",
                  "................"],
    'glowcap': ["................",
                "................",
                ".....666666.....",
                "...6667777666...",
                "..667777777766..",
                "..666666666666..",
                "..5522222222255.",
                "......cCCc......",
                "......cCCc......",
                "......cCCc......",
                ".....ccCCcc.....",
                "................",
                "................",
                "................",
                "................",
                "................"],
    'resin': ["................",
              "................",
              "......FG........",
              ".....FFGG.......",
              "....fFFFGG......",
              "....fFFFFG......",
              "...ffFFFFFG.....",
              "...ffFFFFFF.....",
              "...fffFFFFF.....",
              "....fffFFF......",
              ".....ffff.......",
              "................",
              "................",
              "................",
              "................",
              "................"],
    'chitin': ["................",
               "................",
               "....dddddd......",
               "...dDDDDDDd.....",
               "..dDeeeeeeDd....",
               "..dDeDDDDeDd....",
               "..dDDDDDDDDd....",
               "..dDeeeeeeDd....",
               "...dDDDDDDDd....",
               "....dDeeeDd.....",
               ".....dDDDd......",
               "......ddd.......",
               "................",
               "................",
               "................",
               "................"],
    'sinew': ["................",
              "................",
              "..........aA....",
              "........aAA.....",
              "......aAAa......",
              ".....aAa........",
              "....aAa.........",
              "....aA..........",
              "....aAa.........",
              ".....aAAa.......",
              ".......aAAa.....",
              ".........aAA....",
              "...........a....",
              "................",
              "................",
              "................"],
}


def build(pack):
    pack.ground = 'orchard'
    for biome in ('orchard', 'yards', 'hollow', 'threshold', 'rootbed'):
        pal = P(biome)
        for i in range(6):
            pack.tile('b_%s_g_%d' % (biome, i), GROUNDS[biome](i), pal)
        for i in range(4):
            pack.tile('b_%s_roadfill_%d' % (biome, i), biome_road(biome, 15, 40 + i), pal)
        for m in range(16):
            pack.tile('b_%s_road_%d' % (biome, m), biome_road(biome, m, 11), pal)
        for i in range(3):
            pack.tile('b_%s_floor_%d' % (biome, i), floor_tile(biome, i), pal)
            pack.tile('b_%s_cave_%d' % (biome, i), cave_tile(biome, i), pal)
            pack.tile('b_%s_arena_%d' % (biome, i), arena_tile(biome, i), pal)
        for i in range(3):
            pack.prop('b_%s_tree_%d' % (biome, i), TALL[biome](i + 11), (20, 51), pal)
        pack.prop('b_%s_tree_dead' % biome, TALL[biome](19, dead=True), (20, 51), pal)
        for i in range(2):
            b, origin = low_rock(biome, i)
            pack.prop('b_%s_rock_%d' % (biome, i), b, origin, pal)
            w = biome_wall(biome, i + 1)
            w.outline(ramp_override=INK)
            pack.prop('b_%s_wall_%d' % (biome, i), w, (8, 22), pal)
        BITS[biome](pack, pal)
    nodes(pack)
    for name, rows in ICONS.items():
        pal = P('hollow') if name in ('rootglass', 'glowcap') else None
        pack.icon(name, tpl(rows, ICON_LEG, pad=0), pal)
