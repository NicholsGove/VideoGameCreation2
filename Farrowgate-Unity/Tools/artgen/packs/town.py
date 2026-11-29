"""Farrowgate, the town: its streets, walls, square and the road out to it.

  tiles   cobble_0..15 + cobblefill_0..2   street cobbles (ragged edges by neighbour mask)
          plaza_0..15 + plazafill_0..2     pale square stone
          water_0..15 + waterfill_0..2     a stream with banks
  props   town_wall_h, town_wall_v, town_tower, town_gate (open arch),
          fountain (4 frames), street_lamp (unlit, lit), bench, planter,
          sign_commerce, sign_crafting, sign_residential, sign_agri, sign_adventure,
          market_stall_red / _blue / _green / _gold, bridge, rock_s, rock_l,
          milestone, oak

Same light from the upper left as the farm, the same ink outline. The town's
stone is a warm grey so it sits with the farm's khaki paths rather than the
cold stone of the Cuttings.
"""
import math
import random
from core import *
from props import shadow
from boss import box
from env import _edge_cut, hsh

T = 16
TOWN = build_palette({GRASS: '#7db356', DIRT: '#8a6238', KHAKI: '#d9be8a', WOOD: '#a8743f', STONE: '#a39c90',
                      GREEN: '#4f8f45', LINEN: '#e8dcc0', BONE: '#ddd3b8', BLUE: '#4f8fc4', RED: '#b84a34',
                      BRASS: '#d9ab3e', DENIM: '#3f6f9f', OLIVE: '#6b8a3a', PORTAL: '#8fd0f0'})


# --------------------------------------------------------------- tiles

def cobble(mask, seed):
    """Small rounded setts in a loose grid, lit from the upper left: a street,
    not a wall."""
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, STONE, 2)                    # the joints
    rnd = random.Random(seed * 17 + mask)
    for gy in range(4):
        for gx in range(4):
            cx = gx * 4 + 1.5 + (gy % 2) * 1.5 + rnd.uniform(-0.4, 0.4)
            cy = gy * 4 + 1.5 + rnd.uniform(-0.3, 0.3)
            shade = rnd.choice((3, 4, 4, 3))
            for y in range(int(cy) - 1, int(cy) + 2):
                for x in range(int(cx) - 1, int(cx) + 3):
                    xx = x % T
                    if 0 <= y < T and ((x - cx - 0.5) / 1.9) ** 2 + ((y - cy) / 1.4) ** 2 <= 1.0:
                        b.px(xx, y, STONE, shade)
            b.px(int(cx) % T, max(0, int(cy) - 1), STONE, 5)  # the light catching each stone
    return _edge_cut(b, mask, seed, 2, rim=(STONE, 3, 2))


def plaza(mask, seed):
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, BONE, 3)
    for y in range(T):
        for x in range(T):
            if x % 8 == 0 or y % 8 == 0:
                b.px(x, y, BONE, 2)
            elif hsh(x, y, seed) < 0.06:
                b.px(x, y, BONE, 4)
    b.px(3, 3, BONE, 5)
    b.px(11, 12, BONE, 5)
    return _edge_cut(b, mask, seed, 1, rim=(STONE, 4, 2))


def water(mask, seed):
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, BLUE, 2)
    rnd = random.Random(seed * 7 + mask)
    for _ in range(3):
        x, y = rnd.randint(1, 11), rnd.randint(2, 13)
        b.hline(x, x + 3, y, BLUE, 4)
        b.px(x + 1, y - 1, BLUE, 3)
    b = _edge_cut(b, mask, seed, 3)
    # a muddy bank where the water meets the grass
    for y in range(T):
        for x in range(T):
            if not b.filled(x, y):
                continue
            edge = any(0 <= x + dx < T and 0 <= y + dy < T and not b.filled(x + dx, y + dy)
                       for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            if edge:
                b.px(x, y, DIRT, 2)
    return b


# --------------------------------------------------------------- walls and gates

def stones(b, x0, y0, x1, y1, base=3, seed=1):
    """Coursed stone blocks over a rectangle."""
    b.rect(x0, y0, x1, y1, STONE, base - 1)
    rnd = random.Random(seed)
    for row, y in enumerate(range(y0, y1 + 1, 5)):
        off = 0 if row % 2 == 0 else 4
        for x in range(x0 - off, x1 + 1, 8):
            sx0, sx1 = max(x0, x), min(x1, x + 6)
            sy1 = min(y1, y + 3)
            if sx1 <= sx0:
                continue
            s = base + rnd.choice((0, 0, 1, -1))
            b.rect(sx0, y, sx1, sy1, STONE, max(1, s))
            b.hline(sx0, sx1, y, STONE, min(5, s + 1))


def wall_h():
    b = Buf(32, 44)
    stones(b, 0, 12, 31, 41, 3, 4)
    b.hline(0, 31, 41, STONE, 1)
    # the walkway on top, and its battlements
    b.rect(0, 6, 31, 11, STONE, 4)
    for x in range(0, 32, 8):
        box(b, x, 0, x + 4, 7, STONE, 4)
    b.hline(0, 31, 11, STONE, 2)
    b.outline(ramp_override=INK)
    return b


def wall_v():
    b = Buf(16, 44)
    stones(b, 2, 4, 13, 41, 3, 9)
    b.rect(2, 0, 13, 5, STONE, 4)
    for y in (0, 10, 20, 30):
        b.rect(2, y, 4, y + 4, STONE, 5)
    b.vline(13, 0, 41, STONE, 1)
    b.outline(ramp_override=INK)
    return b


def tower():
    b = Buf(36, 70)
    shadow(b, 18, 66, 15, 3)
    s = Buf(36, 70)
    for y in range(20, 67):
        for x in range(3, 33):
            if ((x - 18) / 15.0) ** 2 <= 1.0:
                k = (x - 3) / 30.0
                shade = 4 if k < 0.35 else 3 if k < 0.7 else 2
                if (y // 5 + (x // 7)) % 2 == 0 and y % 5 == 0:
                    shade -= 1
                s.px(x, y, STONE, max(1, shade))
    s.ellipse(18, 20, 15, 5, STONE, 4)
    for i in range(6):                                      # battlements round the top
        a = i / 6.0 * math.pi + 0.15
        cx = 18 - math.cos(a) * 13
        box(s, int(cx) - 2, 10, int(cx) + 2, 18, STONE, 4)
    # a slit window and a red pennant
    s.rect(17, 34, 18, 41, DARK, 1)
    s.vline(18, 0, 12, WOOD, 2)
    s.rect(19, 1, 25, 5, RED, 4)
    s.rect(19, 4, 23, 6, RED, 3)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def gate():
    """The town gatehouse: two towers and an open arch between them. The arch
    is drawn as scenery; the game puts solid footing under the two towers."""
    b = Buf(96, 80)
    shadow(b, 48, 76, 44, 3)
    s = Buf(96, 80)
    for cx in (14, 82):
        stones(s, cx - 13, 18, cx + 13, 76, 3, cx)
        s.rect(cx - 13, 12, cx + 13, 18, STONE, 4)
        for x in range(cx - 13, cx + 13, 7):
            box(s, x, 4, x + 4, 13, STONE, 4)
        s.rect(cx - 1, 34, cx, 42, DARK, 1)
    stones(s, 26, 26, 69, 50, 3, 33)
    s.rect(26, 20, 69, 26, STONE, 4)
    for x in range(26, 70, 8):
        box(s, x, 14, x + 4, 22, STONE, 4)
    # the arch, open, with the portcullis raised into it
    for y in range(36, 77):
        for x in range(33, 63):
            dx = (x - 47.5) / 14.5
            if y > 50 or dx * dx + ((y - 50) / 14.0) ** 2 <= 1.0:
                s.erase(x, y)
    for x in range(33, 63, 4):
        s.vline(x, 36, 41, STEEL, 2)
    s.hline(33, 62, 41, STEEL, 3)
    # a banner each side and a brass crest over the arch
    for bx in (30, 64):
        s.rect(bx - 2, 28, bx + 2, 44, RED, 4)
        s.rect(bx - 2, 42, bx + 2, 46, RED, 3)
        s.px(bx, 33, BRASS, 5)
    s.ellipse(47.5, 30, 4, 3, BRASS, 4)
    s.px(47, 29, BRASS, 5)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


# --------------------------------------------------------------- the square

def fountain():
    frames = []
    for f in range(4):
        b = Buf(52, 44)
        shadow(b, 26, 38, 24, 4)
        s = Buf(52, 44)
        s.ellipse(26, 30, 24, 9, STONE, 3)                  # the basin rim
        s.ellipse(26, 30, 21, 7, BLUE, 2)                   # the water
        for i in range(5):
            a = (i / 5.0 + f / 20.0) * math.pi * 2
            x, y = 26 + math.cos(a) * 14, 31 + math.sin(a) * 4
            s.px(int(x), int(y), BLUE, 4)
        s.rect(22, 12, 29, 30, STONE, 3)                    # the column
        s.vline(22, 12, 30, STONE, 4)
        s.ellipse(25.5, 12, 8, 3, STONE, 4)                 # the top bowl
        s.ellipse(25.5, 12, 6, 2, BLUE, 3)
        # water falling from the bowl, moving with the frame
        for side in (-1, 1):
            for k in range(10):
                yy = 13 + k
                xx = 25.5 + side * (6 + k * 0.4)
                if (k + f) % 3 != 0:
                    s.px(int(xx), yy, BLUE, 4 if k % 2 else 5)
        s.px(25, 8 - f % 2, BLUE, 5)
        s.px(26, 9, BLUE, 4)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def street_lamp():
    frames = []
    for lit in (False, True):
        b = Buf(12, 38)
        shadow(b, 6, 36, 3, 1)
        s = Buf(12, 38)
        s.rect(5, 10, 6, 35, DARK, 2)
        s.rect(3, 34, 8, 35, DARK, 2)
        box(s, 2, 2, 9, 10, DARK, 2)
        s.rect(3, 4, 8, 9, EMBER if lit else LINEN, 5 if lit else 2)
        if lit:
            s.rect(4, 5, 7, 8, BRASS, 5)
        s.hline(1, 10, 2, DARK, 3)
        s.px(5, 0, DARK, 3)
        s.px(6, 1, DARK, 3)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def bench():
    b = Buf(26, 18)
    shadow(b, 13, 16, 11, 1.5)
    s = Buf(26, 18)
    box(s, 1, 2, 24, 6, WOOD, 3)                            # the back
    box(s, 1, 8, 24, 11, WOOD, 4)                           # the seat
    for x in (2, 22):
        s.rect(x, 11, x + 1, 16, DARK, 2)
        s.rect(x, 6, x + 1, 8, DARK, 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def planter():
    b = Buf(22, 18)
    shadow(b, 11, 16, 10, 1.5)
    s = Buf(22, 18)
    box(s, 1, 9, 20, 15, WOOD, 3)
    s.rect(2, 7, 19, 9, DIRT, 2)
    rnd = random.Random(5)
    for i in range(9):
        x = 2 + i * 2
        y = rnd.randint(2, 6)
        s.vline(x, y + 1, 8, GREEN, 3)
        col_ = (RED, BRASS, LINEN, PORTAL)[i % 4]
        s.px(x, y, col_, 5)
        s.px(x - 1, y + 1, col_, 4)
        s.px(x + 1, y + 1, col_, 4)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def sign(banner, mark):
    """A post with a hanging banner in the district's colour and its mark."""
    b = Buf(20, 38)
    shadow(b, 10, 36, 5, 1.2)
    s = Buf(20, 38)
    s.rect(9, 6, 10, 35, WOOD, 2)
    s.hline(3, 16, 6, WOOD, 3)
    box(s, 4, 8, 15, 24, banner, 4)
    s.hline(4, 15, 24, banner, 2)
    s.px(4, 25, banner, 3)
    s.px(15, 25, banner, 3)
    s.px(9, 26, banner, 3)
    s.px(10, 26, banner, 3)
    mark(s)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def mark_coin(s):
    s.ellipse(9.5, 15.5, 3, 3, BRASS, 4)
    s.vline(9, 14, 17, BRASS, 2)


def mark_hammer(s):
    s.rect(7, 12, 12, 14, STEEL, 4)
    s.vline(9, 15, 20, WOOD, 4)


def mark_house(s):
    for i in range(4):
        s.hline(9 - i, 10 + i, 12 + i, RED, 4)
    s.rect(7, 16, 12, 20, LINEN, 4)
    s.rect(9, 18, 10, 20, WOOD, 2)


def mark_wheat(s):
    s.vline(9, 12, 21, STRAW, 4)
    for y in (12, 14, 16):
        s.px(8, y, STRAW, 5)
        s.px(10, y + 1, STRAW, 5)


def mark_sword(s):
    s.line(6, 20, 13, 11, STEEL, 4)
    s.hline(6, 9, 17, BRASS, 4)
    s.px(13, 11, STEEL, 5)


def market_stall(canopy):
    b = Buf(42, 42)
    shadow(b, 21, 39, 19, 2.5)
    s = Buf(42, 42)
    # the counter with goods on it
    box(s, 3, 22, 38, 34, WOOD, 3)
    s.hline(3, 38, 22, WOOD, 5)
    rnd = random.Random(canopy)
    for i in range(7):
        x = 5 + i * 5
        kind = rnd.choice((RED, GREEN, BRASS, STRAW, LINEN))
        s.ellipse(x + 1.5, 20, 2, 1.6, kind, 4)
        s.px(x + 1, 19, kind, 5)
    for x in (4, 37):
        s.rect(x, 6, x + 1, 38, WOOD, 2)
    # a striped canopy
    for y in range(2, 12):
        for x in range(1, 41):
            stripe = (x // 5) % 2 == 0
            s.px(x, y, canopy if stripe else LINEN, 4 if y < 9 else 3)
    for x in range(1, 41, 5):
        s.px(x + 2, 12, canopy, 3)
    s.hline(1, 40, 2, canopy, 5)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


# --------------------------------------------------------------- the road

def bridge():
    b = Buf(40, 34)
    s = Buf(40, 34)
    for x in range(2, 38, 4):                               # planks across
        box(s, x, 6, x + 3, 27, WOOD, 3 + (x // 4) % 2)
    for y in (4, 27):                                       # the rails
        s.rect(0, y, 39, y + 2, WOOD, 2)
        for x in (0, 13, 26, 37):
            s.rect(x, y - 4, x + 2, y + 2, WOOD, 3)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def rock(big):
    w, h = (26, 20) if big else (14, 11)
    b = Buf(w, h)
    shadow(b, w / 2, h - 2, w / 2 - 1, 1.5)
    s = Buf(w, h)
    s.ellipse(w / 2, h / 2 + 1, w / 2 - 2, h / 2 - 2, STONE, 3)
    s.ellipse(w / 2 - 2, h / 2 - 1, w / 3 - 1, h / 3 - 1, STONE, 4)
    if big:
        s.line(8, 6, 13, 12, STONE, 2)
        s.px(17, 5, GREEN, 3)
        s.px(18, 5, GREEN, 4)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def milestone():
    b = Buf(14, 22)
    shadow(b, 7, 20, 6, 1.2)
    s = Buf(14, 22)
    box(s, 2, 4, 11, 19, STONE, 3)
    s.ellipse(6.5, 4, 4.5, 3, STONE, 4)
    s.hline(4, 9, 9, DARK, 2)
    s.hline(4, 8, 12, DARK, 2)
    s.hline(4, 9, 15, DARK, 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def oak():
    b = Buf(48, 58)
    shadow(b, 24, 54, 18, 4)
    s = Buf(48, 58)
    s.rect(21, 34, 27, 54, WOOD, 2)
    s.vline(21, 34, 54, WOOD, 3)
    s.line(24, 40, 16, 30, WOOD, 2, 2)
    rnd = random.Random(12)
    for cx, cy, r in ((24, 20, 17), (12, 28, 11), (36, 27, 11), (18, 12, 10), (31, 12, 10)):
        s.ellipse(cx, cy, r, r * 0.85, GREEN, 3)
    for _ in range(70):
        x, y = rnd.randint(6, 42), rnd.randint(4, 36)
        if s.filled(x, y):
            s.px(x, y, GREEN, 4 if x + y < 44 else 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def build(pack):
    for i in range(3):
        pack.tile('cobblefill_%d' % i, cobble(15, 30 + i), TOWN)
        pack.tile('plazafill_%d' % i, plaza(15, 40 + i), TOWN)
        pack.tile('waterfill_%d' % i, water(15, 50 + i), TOWN)
    for m in range(16):
        pack.tile('cobble_%d' % m, cobble(m, 3), TOWN)
        pack.tile('plaza_%d' % m, plaza(m, 4), TOWN)
        pack.tile('water_%d' % m, water(m, 5), TOWN)
    pack.prop('town_wall_h', [wall_h().image(TOWN)], (16, 41))
    pack.prop('town_wall_v', [wall_v().image(TOWN)], (8, 41))
    pack.prop('town_tower', [tower().image(TOWN)], (18, 66))
    pack.prop('town_gate', [gate().image(TOWN)], (48, 76))
    pack.prop('fountain', [f.image(TOWN) for f in fountain()], (26, 38))
    pack.prop('street_lamp', [f.image(TOWN) for f in street_lamp()], (6, 36))
    pack.prop('bench', [bench().image(TOWN)], (13, 15))
    pack.prop('planter', [planter().image(TOWN)], (11, 15))
    for name, banner, mark in (('commerce', BRASS, mark_coin), ('crafting', STEEL, mark_hammer),
                               ('residential', RED, mark_house), ('agri', GREEN, mark_wheat),
                               ('adventure', DENIM, mark_sword)):
        pack.prop('sign_' + name, [sign(banner, mark).image(TOWN)], (10, 36))
    for name, c in (('red', RED), ('blue', BLUE), ('green', GREEN), ('gold', BRASS)):
        pack.prop('market_stall_' + name, [market_stall(c).image(TOWN)], (21, 38))
    pack.prop('bridge', [bridge().image(TOWN)], (20, 17))
    pack.prop('rock_s', [rock(False).image(TOWN)], (7, 9))
    pack.prop('rock_l', [rock(True).image(TOWN)], (13, 18))
    pack.prop('milestone', [milestone().image(TOWN)], (7, 20))
    pack.prop('oak', [oak().image(TOWN)], (24, 54))


# --------------------------------------------------------------- buildings
#
# One generator, many buildings: walls, roof, door, windows, chimney, a sign
# with its trade's mark, and a few extras. Two frames each: by day, and at
# night with the windows lit. The ground point is the middle of the front wall.

ICONS = {}


def icon(name):
    def reg(f):
        ICONS[name] = f
        return f
    return reg


@icon('coin')
def _(s, x, y):
    s.ellipse(x + 4, y + 3, 3, 3, BRASS, 4)
    s.vline(x + 4, y + 1, y + 5, BRASS, 2)


@icon('anvil')
def _(s, x, y):
    s.rect(x + 1, y + 1, x + 7, y + 2, DARK, 3)
    s.rect(x + 3, y + 3, x + 5, y + 5, DARK, 3)
    s.hline(x + 2, x + 6, y + 6, DARK, 3)


@icon('gun')
def _(s, x, y):
    s.hline(x, x + 7, y + 2, DARK, 3)
    s.rect(x + 1, y + 3, x + 2, y + 5, LEATHER, 3)
    s.px(x + 7, y + 1, DARK, 3)


@icon('saw')
def _(s, x, y):
    s.rect(x + 1, y + 2, x + 6, y + 4, STEEL, 4)
    for i in range(3):
        s.px(x + 2 + i * 2, y + 5, STEEL, 3)
    s.rect(x + 7, y + 1, x + 8, y + 4, WOOD, 3)


@icon('needle')
def _(s, x, y):
    s.line(x + 1, y + 6, x + 7, y, STEEL, 4)
    s.line(x + 2, y + 2, x + 6, y + 6, RED, 4)


@icon('star')
def _(s, x, y):
    s.vline(x + 4, y, y + 6, PORTAL, 5)
    s.hline(x + 1, x + 7, y + 3, PORTAL, 5)
    s.px(x + 2, y + 1, PORTAL, 4)
    s.px(x + 6, y + 5, PORTAL, 4)


@icon('gem')
def _(s, x, y):
    s.hline(x + 2, x + 6, y + 1, PORTAL, 5)
    s.hline(x + 1, x + 7, y + 2, PORTAL, 4)
    s.hline(x + 2, x + 6, y + 3, PORTAL, 3)
    s.hline(x + 3, x + 5, y + 4, PORTAL, 3)
    s.px(x + 4, y + 5, PORTAL, 2)


@icon('mug')
def _(s, x, y):
    s.rect(x + 2, y + 1, x + 5, y + 6, BRASS, 4)
    s.hline(x + 2, x + 5, y + 1, LINEN, 5)
    s.vline(x + 6, y + 2, y + 4, BRASS, 3)


@icon('cross')
def _(s, x, y):
    s.rect(x + 3, y, x + 5, y + 6, GREEN, 4)
    s.rect(x + 1, y + 2, x + 7, y + 4, GREEN, 4)


@icon('letter')
def _(s, x, y):
    s.rect(x + 1, y + 1, x + 7, y + 5, LINEN, 5)
    s.line(x + 1, y + 1, x + 4, y + 3, DARK, 3)
    s.line(x + 7, y + 1, x + 4, y + 3, DARK, 3)


@icon('bread')
def _(s, x, y):
    s.ellipse(x + 4, y + 3, 3.5, 2.2, STRAW, 3)
    for i in range(3):
        s.px(x + 2 + i * 2, y + 2, STRAW, 5)


@icon('potion')
def _(s, x, y):
    s.ellipse(x + 4, y + 4, 2.6, 2.4, GREEN, 4)
    s.rect(x + 3, y, x + 5, y + 2, LINEN, 4)


@icon('book')
def _(s, x, y):
    s.rect(x + 1, y + 1, x + 7, y + 6, RED, 3)
    s.vline(x + 4, y + 1, y + 6, LINEN, 4)


@icon('sword')
def _(s, x, y):
    s.line(x + 1, y + 6, x + 7, y, STEEL, 5)
    s.line(x + 1, y + 3, x + 4, y + 6, BRASS, 4)


@icon('target')
def _(s, x, y):
    s.ellipse(x + 4, y + 3, 3.4, 3.4, RED, 4)
    s.ellipse(x + 4, y + 3, 2, 2, LINEN, 5)
    s.px(x + 4, y + 3, RED, 4)


@icon('fish')
def _(s, x, y):
    s.ellipse(x + 3.5, y + 3, 3, 1.8, BLUE, 4)
    s.px(x + 7, y + 2, BLUE, 4)
    s.px(x + 7, y + 4, BLUE, 4)


@icon('shoe')
def _(s, x, y):
    for a in range(9):
        t = math.pi * (0.1 + a / 8 * 0.8)
        s.px(int(x + 4 + math.cos(t) * 3), int(y + 4 - math.sin(t) * 3), STEEL, 4)


@icon('wheat')
def _(s, x, y):
    s.vline(x + 4, y, y + 6, STRAW, 4)
    for yy in (0, 2, 4):
        s.px(x + 3, y + yy, STRAW, 5)
        s.px(x + 5, y + yy + 1, STRAW, 5)


@icon('scroll')
def _(s, x, y):
    s.rect(x + 1, y + 1, x + 7, y + 5, LINEN, 4)
    s.hline(x + 2, x + 6, y + 3, DARK, 2)
    s.vline(x + 1, y, y + 6, WOOD, 3)


@icon('scales')
def _(s, x, y):
    s.vline(x + 4, y, y + 6, BRASS, 4)
    s.hline(x + 1, x + 7, y + 1, BRASS, 4)
    s.px(x + 1, y + 3, BRASS, 5)
    s.px(x + 7, y + 3, BRASS, 5)
    s.hline(x + 2, x + 6, y + 6, BRASS, 3)


@icon('house')
def _(s, x, y):
    for i in range(4):
        s.hline(x + 4 - i, x + 4 + i, y + i, RED, 4)
    s.rect(x + 2, y + 4, x + 6, y + 6, LINEN, 4)


def walls(b, x0, y0, x1, y1, kind, seed):
    if kind == 'stone':
        stones(b, x0, y0, x1, y1, 3, seed)
    elif kind == 'planks':
        b.rect(x0, y0, x1, y1, WOOD, 3)
        for x in range(x0, x1 + 1, 4):
            b.vline(x, y0, y1, WOOD, 2)
            b.vline(x + 1, y0, y1, WOOD, 4)
    elif kind == 'brick':
        b.rect(x0, y0, x1, y1, RUST, 3)
        for row, y in enumerate(range(y0, y1 + 1, 3)):
            b.hline(x0, x1, y, RUST, 2)
            for x in range(x0 + (row % 2) * 3, x1 + 1, 6):
                b.vline(x, y, min(y1, y + 2), RUST, 2)
    elif kind == 'white':
        b.rect(x0, y0, x1, y1, BONE, 4)
        b.hline(x0, x1, y1 - 3, STONE, 3)
        b.rect(x0, y1 - 2, x1, y1, STONE, 3)
    else:                                                    # plaster and timber
        b.rect(x0, y0, x1, y1, LINEN, 4)
        for x in range(x0, x1 + 1, 18):
            b.vline(x, y0, y1, WOOD, 2)
            b.vline(x + 1, y0, y1, WOOD, 3)
        b.hline(x0, x1, y0, WOOD, 2)
        b.hline(x0, x1, y0 + 1, WOOD, 3)
        b.hline(x0, x1, (y0 + y1) // 2, WOOD, 2)
    b.hline(x0, x1, y1, INK, 2)


def roof_rows(b, x0, x1, y0, y1, ramp, slope, seed):
    """Shingle rows from the ridge down to the eaves; the top narrows by `slope`."""
    rnd = random.Random(seed)
    rows = max(1, (y1 - y0) // 3)
    for i in range(rows + 1):
        y = y0 + i * 3
        k = 1.0 - i / float(rows)
        inset = int(slope * k)
        for yy in range(y, min(y1, y + 3)):
            for x in range(x0 + inset, x1 - inset + 1):
                shade = 3
                if (x + i * 3) % 6 == 0:
                    shade = 2
                elif (x + i * 3) % 6 == 1:
                    shade = 4
                if yy == y:
                    shade += 1
                if rnd.random() < 0.04:
                    shade -= 1
                b.px(x, yy, ramp, max(1, min(5, shade)))
    # the light comes from the upper left: the right-hand pitch is a shade darker
    mid = (x0 + x1) // 2
    for y in range(y0, y1):
        for x in range(mid + 1, x1 + 1):
            if b.filled(x, y) and b.get(x, y)[0] == ramp:
                b.px(x, y, ramp, max(1, b.get(x, y)[1] - 1))
    b.vline(mid, y0, y1 - 2, ramp, 5)                               # the hip line down the middle
    b.hline(x0 + slope, x1 - slope, y0, ramp, 5)                   # the ridge
    b.hline(x0, x1, y1 - 1, ramp, 1)                               # the eave's shadow line


def window(b, x, y, lit, w=8, h=9, flowers=False):
    box(b, x, y, x + w, y + h, WOOD, 2)
    b.rect(x + 1, y + 1, x + w - 1, y + h - 1, EMBER if lit else PORTAL, 5 if lit else 2)
    if lit:
        b.rect(x + 1, y + h // 2, x + w - 1, y + h - 1, EMBER, 4)
    else:
        b.px(x + 2, y + 2, PORTAL, 5)
        b.px(x + 3, y + 2, PORTAL, 4)
    b.vline(x + w // 2, y + 1, y + h - 1, WOOD, 2)
    b.hline(x + 1, x + w - 1, y + h // 2, WOOD, 2)
    if flowers:
        b.rect(x - 1, y + h + 1, x + w + 1, y + h + 2, WOOD, 3)
        for i in range(0, w + 2, 2):
            b.px(x + i, y + h, (RED, BRASS, LINEN)[i % 3], 5)


def door(b, cx, y1, h=18, w=12, kind=LEATHER, arch=False):
    x0, x1 = cx - w // 2, cx + w // 2 - 1
    y0 = y1 - h
    box(b, x0 - 1, y0 - 1, x1 + 1, y1, WOOD, 2)
    b.rect(x0, y0, x1, y1, kind, 3)
    b.vline(cx - 1, y0, y1, kind, 2)
    if arch:
        for x in range(x0, x1 + 1):
            dx = (x - (cx - 0.5)) / (w / 2.0)
            top = y0 - int(3 * math.sqrt(max(0, 1 - dx * dx)))
            b.vline(x, top, y0, kind, 3)
    b.px(x1 - 2, (y0 + y1) // 2, BRASS, 5)
    b.rect(x0 - 2, y1 + 1, x1 + 2, y1 + 2, STONE, 4)               # the step


def hanging_sign(b, x, y, mark, board=LINEN):
    b.hline(x - 2, x + 12, y - 3, DARK, 3)
    b.vline(x - 2, y - 3, y + 2, DARK, 3)
    b.vline(x + 1, y - 2, y, DARK, 2)
    b.vline(x + 9, y - 2, y, DARK, 2)
    box(b, x, y, x + 10, y + 9, board, 4)
    ICONS[mark](b, x + 1, y + 1)


def awning(b, x0, x1, y, color):
    for yy in range(y, y + 5):
        for x in range(x0, x1 + 1):
            b.px(x, yy, color if (x // 4) % 2 == 0 else LINEN, 4 if yy < y + 4 else 3)
    for x in range(x0, x1 + 1, 4):
        b.px(x + 1, y + 5, color, 3)


def building(spec, lit):
    W = spec['w'] * 16 - 4
    H = spec['h'] * 16 + 16
    b = Buf(W, H)
    shadow(b, W / 2, H - 3, W / 2 - 2, 3)
    s = Buf(W, H)
    seed = sum(ord(c) for c in spec['name'])
    # bigger buildings stand taller: two storeys once there is room for them
    wall_h = max(spec.get('wall', 40), int(H * 0.44))
    wy0, wy1 = H - wall_h - 2, H - 4
    x0, x1 = 3, W - 4
    roof = spec.get('roof', RED)
    walls(s, x0, wy0, x1, wy1, spec.get('walls', 'plaster'), seed)
    # windows along the front, the door where the spec puts it
    dx = int(W * spec.get('door', 0.5))
    nwin = spec.get('windows', 2)
    slots = [x for x in range(x0 + 8, x1 - 14, max(14, (x1 - x0 - 16) // max(1, nwin)))]
    rnd = random.Random(seed)
    two = wall_h >= 54
    for x in slots[:nwin + 1]:
        if two:
            # the upper storey has a window over every bay, the door included
            window(s, x, wy0 + 6, lit and rnd.random() < 0.6, flowers=spec.get('flowers', False))
        if abs(x + 4 - dx) < 14:
            continue
        window(s, x, wy1 - 20 if two else wy0 + 8, lit and rnd.random() < 0.85, flowers=spec.get('flowers', False) and not two)
    if spec.get('awning'):
        awning(s, x0 + 2, x1 - 2, wy0 + 2, spec['awning'])
    if spec.get('columns'):
        for x in range(x0 + 6, x1 - 4, (x1 - x0 - 8) // 4):
            if abs(x - dx) < 10:
                continue
            s.rect(x, wy0 + 2, x + 3, wy1, BONE, 5)
            s.vline(x + 3, wy0 + 2, wy1, BONE, 3)
    door(s, dx, wy1, h=min(22, wall_h - 8), w=spec.get('door_w', 12), kind=spec.get('door_color', LEATHER), arch=spec.get('arch', False))
    if spec.get('sign'):
        sx = dx + 10 if dx + 24 < x1 else dx - 22
        hanging_sign(s, sx, wy0 + 6, spec['sign'], spec.get('board', LINEN))
    # the roof over all of it
    slope = spec.get('slope', 10)
    roof_rows(s, 0, W - 1, 8, wy0 + 2, roof, slope, seed)
    if spec.get('chimney', True):
        cx = int(W * 0.72)
        box(s, cx, 2, cx + 6, 12, STONE, 3)
        s.hline(cx - 1, cx + 7, 2, STONE, 4)
    if spec.get('clock'):
        cx = W // 2
        box(s, cx - 10, 0, cx + 9, 18, STONE, 4)
        s.ellipse(cx - 0.5, 9, 6, 6, LINEN, 5)
        s.line(cx, 9, cx, 5, DARK, 2)
        s.line(cx, 9, cx + 3, 9, DARK, 2)
    if spec.get('banners'):
        for bx in (x0 + 4, x1 - 9):
            s.rect(bx, wy0 + 4, bx + 5, wy0 + 20, spec['banners'], 4)
            s.px(bx + 2, wy0 + 21, spec['banners'], 3)
            s.px(bx + 2, wy0 + 9, BRASS, 5)
    if spec.get('tower'):
        # a round tower with a pointed cap rising out of the roof (the academy)
        tx = int(W * 0.25)
        for y in range(2, wy1 + 1):
            for x in range(tx - 9, tx + 10):
                if y > 22 or abs(x - tx) <= (y - 2) * 9 // 20:
                    shade = 4 if x < tx - 3 else 3 if x < tx + 4 else 2
                    s.px(x, y, (DENIM if y <= 22 else STONE), shade)
        window(s, tx - 3, wy0 - 6, lit, w=6, h=8)
        s.px(tx, 1, BRASS, 5)
    if spec.get('forge'):
        # an open forge at the side: the fire shows by day and night
        fx = x1 - 22
        box(s, fx, wy1 - 14, fx + 16, wy1, STONE, 2)
        s.rect(fx + 3, wy1 - 10, fx + 13, wy1 - 3, EMBER, 4)
        s.rect(fx + 5, wy1 - 8, fx + 11, wy1 - 4, BRASS, 5)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


BUILDINGS = [
    # the Adventurers' Quarter
    dict(name='guild', w=11, h=5, walls='stone', roof=DENIM, sign='sword', banners=RED, wall=46, arch=True, door_w=16, windows=4),
    dict(name='bounty', w=8, h=5, walls='planks', roof=RUST, sign='scroll', windows=2),
    dict(name='library', w=8, h=5, walls='stone', roof=GREEN, sign='book', columns=True, chimney=False, arch=True),
    dict(name='academy', w=9, h=4, walls='white', roof=VOID, sign='star', tower=True, arch=True, chimney=False, door=0.6),
    dict(name='alchemist', w=8, h=4, walls='plaster', roof=OLIVE, sign='potion', flowers=True, board=BONE),
    # the Crafting District
    dict(name='blacksmith', w=10, h=5, walls='stone', roof=DARK, sign='anvil', forge=True, door=0.3, windows=1),
    dict(name='gunsmith', w=10, h=5, walls='brick', roof=DARK, sign='gun', windows=3),
    dict(name='carpenter', w=10, h=6, walls='planks', roof=RUST, sign='saw', windows=2, door=0.35),
    dict(name='tailor', w=10, h=6, walls='plaster', roof=VOID, sign='needle', awning=VOID, flowers=True),
    dict(name='enchanter', w=10, h=7, walls='stone', roof=VOID, sign='star', arch=True, windows=3, board=DENIM),
    dict(name='jeweller', w=10, h=7, walls='white', roof=DENIM, sign='gem', awning=DENIM, windows=3),
    # Commerce
    dict(name='general_store', w=11, h=6, walls='plaster', roof=RED, sign='coin', awning=GREEN, windows=3),
    dict(name='bank', w=11, h=7, walls='white', roof=DENIM, sign='scales', columns=True, arch=True, door_w=16, chimney=False, wall=48),
    dict(name='market_hall', w=7, h=7, walls='planks', roof=STRAW, sign='wheat', awning=RED, windows=1),
    dict(name='town_hall', w=7, h=7, walls='stone', roof=RED, clock=True, banners=BRASS, arch=True, chimney=False, wall=48, windows=1),
    # Residential
    dict(name='tavern', w=11, h=10, walls='plaster', roof=RED, sign='mug', windows=4, flowers=True, wall=52, door_w=14),
    dict(name='clinic', w=10, h=7, walls='white', roof=GREEN, sign='cross', windows=3, chimney=False),
    dict(name='post_office', w=10, h=8, walls='brick', roof=DENIM, sign='letter', windows=3),
    dict(name='house_rose', w=10, h=7, walls='plaster', roof=RUST, windows=3, flowers=True),
    dict(name='house_oak', w=6, h=7, walls='planks', roof=GREEN, windows=1, door=0.6),
    dict(name='house_brook', w=5, h=7, walls='plaster', roof=DENIM, windows=1, door=0.4, flowers=True),
    dict(name='house_lark', w=5, h=7, walls='brick', roof=RED, windows=1),
    dict(name='house_ivy', w=5, h=7, walls='stone', roof=OLIVE, windows=1, door=0.6),
    # Agriculture
    dict(name='stables', w=9, h=5, walls='planks', roof=RUST, sign='shoe', door_w=18, windows=2, chimney=False),
    dict(name='greenhouse', w=7, h=5, walls='white', roof=PORTAL, windows=3, chimney=False, slope=4),
    dict(name='barn', w=8, h=5, walls='planks', roof=RED, door_w=20, windows=1, chimney=False),
    dict(name='fishing_hut', w=3, h=4, walls='planks', roof=STRAW, sign='fish', windows=0, chimney=False, wall=30, door_w=10),
]


def build_buildings(pack):
    for spec in BUILDINGS:
        frames = [building(spec, False), building(spec, True)]
        W, H = spec['w'] * 16 - 4, spec['h'] * 16 + 16
        pack.prop('bld_' + spec['name'], [f.image(TOWN) for f in frames], (W // 2, H - 4))


def target():
    b = Buf(18, 26)
    shadow(b, 9, 24, 6, 1.2)
    s = Buf(18, 26)
    s.vline(5, 10, 24, WOOD, 2)
    s.vline(12, 10, 24, WOOD, 2)
    s.ellipse(8.5, 9, 7, 7, STRAW, 4)
    s.ellipse(8.5, 9, 5, 5, RED, 4)
    s.ellipse(8.5, 9, 3, 3, LINEN, 5)
    s.ellipse(8.5, 9, 1.2, 1.2, RED, 4)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


def weapon_rack():
    b = Buf(24, 24)
    shadow(b, 12, 22, 10, 1.2)
    s = Buf(24, 24)
    s.rect(2, 8, 21, 9, WOOD, 3)
    s.rect(2, 18, 21, 19, WOOD, 3)
    s.vline(2, 6, 22, WOOD, 2)
    s.vline(21, 6, 22, WOOD, 2)
    for i, x in enumerate((6, 10, 14, 18)):
        s.vline(x, 2, 20, STEEL if i % 2 == 0 else WOOD, 4)
        s.px(x, 1, STEEL, 5)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


_build_streets = build



def jetty():
    """Planks out over the pond, on four posts: the end of it is where a rod is cast."""
    b = Buf(18, 26)
    s = Buf(18, 26)
    for x in (1, 14):                                       # posts, standing in the water
        s.rect(x, 3, x + 2, 25, WOOD, 2)
        s.rect(x, 22, x + 2, 25, WOOD, 1)
    for y in range(2, 22, 3):                               # planks across the walkway
        s.rect(1, y, 16, y + 1, WOOD, 3 + (y // 3) % 2)
        s.px(2 + (y * 5) % 12, y, WOOD, 2)
    s.outline(ramp_override=INK)
    b.blit(s)
    return b


FISH_ICONS = {
    'fishing_rod': ["...............k",
                    "..............ka",
                    ".............w.a",
                    "............w..a",
                    "...........w...a",
                    "..........w....a",
                    ".........W.....a",
                    "........W......a",
                    ".......W.......a",
                    "......W........a",
                    ".....xW........r",
                    "....xbx........R",
                    "...xbbx.........",
                    "..xxx...........",
                    ".xx.............",
                    "xx..............",
                    ],
    'fish_perch': ["................",
                   "................",
                   "................",
                   "......nN........",
                   "....NNnNNN......",
                   "..NNYNyNYNNN..nN",
                   ".NcNYnYnYnYNNnNn",
                   ".NNnYnYnYnYnNNNn",
                   "..yyyyyyyyyyy.nN",
                   "....yyyyyyy.....",
                   ".......yy.......",
                   "................",
                   "................",
                   "................",
                   "................",
                   "................"],
    'fish_reedfin': ["................",
                     "................",
                     "................",
                     "................",
                     "................",
                     "........vv......",
                     "...UUUUUUUUUU.vU",
                     ".UcUuuuuuuuuUUUv",
                     ".UUuuuuuuuuuuUUv",
                     "...aaaaaaaaaa.vU",
                     ".......vv.......",
                     "................",
                     "................",
                     "................",
                     "................",
                     "................"],
    'fish_carp': ["................",
                  "................",
                  "................",
                  ".......bb.......",
                  ".....BBBBBB.....",
                  "...BBgBgBgBBB...",
                  "..BcBgBgBgBgBB.b",
                  ".BBBBgBgBgBgBBBB",
                  ".BBBBBgBgBgBBBBB",
                  "..BBzzzzzzzzBB.b",
                  "...zzzzzzzzzz...",
                  ".....zzzzzz.....",
                  ".......bb.......",
                  "................",
                  "................",
                  "................"],
    'fish_eel': ["................",
                 "................",
                 "................",
                 "................",
                 "...........ddd..",
                 "..........dDDDd.",
                 ".ddd.....dDd.dD.",
                 "dcDDd...dDd...d.",
                 "dDDDDd.dDd......",
                 ".dDDDDDDd.......",
                 "..ddDDDd........",
                 "....ddd.........",
                 "................",
                 "................",
                 "................",
                 "................"],
}

def build(pack):
    _build_streets(pack)
    build_buildings(pack)
    pack.prop('target', [target().image(TOWN)], (9, 24))
    pack.prop('jetty', [jetty().image(TOWN)], (9, 25))
    from items import tpl
    for n, rows in FISH_ICONS.items():
        pack.icon(n, tpl(rows, pad=0))
    pack.prop('weapon_rack', [weapon_rack().image(TOWN)], (12, 22))
