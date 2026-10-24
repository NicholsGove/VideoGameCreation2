"""The 21 armor sets as character layers.

Each set has five pieces and each piece is one layer the game puts on the
character when it is worn:

    helmet -> layer `hat`    (one variant, shared by every body)
    chest  -> layer `chest`  (one per rig: m0 m1 m2 f0 f1 f2)
    gloves -> layer `gloves` (one per rig)
    legs   -> layer `legs`   (ma mb fa fb, like trousers, which it replaces)
    boots  -> layer `boots`  (one variant)

The ids are the `visual` ids in Content/data/items.d/armor.json. Fieldhand
(all but its trousers) and the Harrowhide coat are older and live in gear.py;
everything else is registered here in NEW[layer][id] = draw(buf, sk).

No piece is a recolour of another. Head and chest carry a set's silhouette
(helmets are pictures in armor_helms.py, chests are built row by row on the
torso so they fit all six bodies); gloves, legs and boots are described by
a few numbers and hooks (see armor_lib.py) and differ in height, bulk,
cuffs, wraps, skirts and toes."""
from core import *
from character import *
from armor_lib import *
from armor_helms import HELMS
import gear

NEW = {'hat': {}, 'chest': {}, 'gloves': {}, 'legs': {}, 'boots': {}}

SET_NAMES = [
    ('fieldhand', 'Fieldhand'), ('harrowhide', 'Harrowhide'), ('crowkeeper', 'Crowkeeper'),
    ('wallowhide', 'Wallowhide'), ('galvanic', 'Galvanic'), ('orchardist', 'Orchardist'),
    ('leechskin', 'Leechskin'), ('sexton', 'Sexton'), ('wickerbound', 'Wickerbound'),
    ('gantryman', 'Gantryman'), ('muster_captain', 'Muster Captain'), ('smelter', 'Smelter'),
    ('signalman', 'Signalman'), ('silkstep', 'Silkstep'), ('sporeskin', 'Sporeskin'),
    ('stillwater', 'Stillwater'), ('barkplate', 'Barkplate'), ('gatewright', 'Gatewright'),
    ('chronicler', 'Chronicler'), ('fallowfield', 'Fallowfield'), ('rootbound', 'Rootbound'),
]


def set_pieces(key):
    """{layer: id} for one set."""
    if key == 'fieldhand':
        return dict(hat='fieldhand_hat', chest='fieldhand_jacket', gloves='fieldhand_gloves',
                    legs='fieldhand_legs', boots='fieldhand_boots')
    p = dict(hat=key + '_helm', chest=key + '_chest', gloves=key + '_gloves', legs=key + '_legs', boots=key + '_boots')
    if key == 'harrowhide':
        p['chest'] = 'harrowhide_coat'
    return p


def drawer(layer, id):
    """draw(buf, sk) for any worn piece, old or new."""
    if id in NEW[layer]:
        return NEW[layer][id]
    if layer == 'hat':
        D = [h for h in gear.HATS if h['id'] == id][0]
        return lambda b, sk: gear.draw_hat(b, sk, D)
    if layer == 'chest':
        D = [h for h in gear.CHESTS if h['id'] == id][0]
        return lambda b, sk: gear.draw_chest(b, sk, D)
    if layer == 'gloves':
        D = [h for h in gear.GLOVES if h['id'] == id][0]
        return lambda b, sk: gear.draw_gloves(b, sk, D)
    if layer == 'boots':
        from wardrobe import draw_shoes
        D = [h for h in gear.BOOTS if h['id'] == id][0]
        return lambda b, sk: draw_shoes(b, sk, D)
    raise KeyError(id)


def _add(layer, id):
    def deco(fn):
        NEW[layer][id] = fn
        return fn
    return deco


def _gloves(id, **G):
    NEW['gloves'][id] = lambda b, sk: arm_cover(b, sk, G)


def _legs(id, **L):
    NEW['legs'][id] = lambda b, sk: leg_cover(b, sk, L)


def _boots(id, **B):
    NEW['boots'][id] = lambda b, sk: boot_cover(b, sk, B)


for _id, _T in HELMS.items():
    NEW['hat'][_id] = (lambda b, sk, T=_T: stamp_helm(b, sk, T))


def _speck(x, y, a=7, b=3, m=11, hit=(0, 1)):
    return (x * a + y * b) % m in hit


# ======================================================================= Fieldhand
# Straw hat, leather jacket, gloves and boots are in gear.py. The trousers:
# patched canvas with leather knees and a turned-up cuff.

def _fieldhand_leg(c):
    if c.d != 'up' and 0.36 <= c.t <= 0.64:
        return (LEATHER, c.s)                                   # knee patches
    if c.d != 'up' and (c.t < 0.36 and c.t > 0.30 or 0.64 < c.t < 0.70) and c.u == 1:
        return (LINEN, 5)                                       # their stitching
    if c.n == 'L' and 0.08 <= c.t <= 0.26 and not c.inner:
        return (BURLAP, c.s)                                    # a thigh patch
    if c.last:
        return (KHAKI, min(5, c.s + 1))                         # turn-up
    if c.u == 1 and c.row % 2 == 1:
        return (KHAKI, c.s - 1)                                 # canvas weave
    return None


def _fieldhand_seat(part, sk):
    if sk.d == 'up':
        y = sk.pelvis[1][0]
        part.rect(CX + 1, y, CX + 2, y + 1, BURLAP, 3)
        part.px(CX, y, LINEN, 5)


_legs('fieldhand_legs', ramp=KHAKI, fx=_fieldhand_leg, belt=(LEATHER, 2, BRASS), extra=_fieldhand_seat)


# ======================================================================= Harrowhide
# Brawler. Rust hide, bone fur, horn. The coat is in gear.py.

def _hide(c):
    if _speck(c.x, c.y):
        return (LEATHER, max(1, c.s - 1))
    return None


_gloves('harrowhide_gloves', ramp=RUST, start=0.66, cuff=(BONE, 1, 0.07), flare=1, bulk=(0.80, 1.0, 1), fx=_hide)


def _harrow_leg(c):
    if c.inner and c.d != 'side':
        return (DARK, c.s - 1)                                  # chaps: open down the inside of the leg
    if _speck(c.x, c.y):
        return (LEATHER, max(1, c.s - 1))
    if c.last:
        return (RUST, max(1, c.s - 1))
    return None


_legs('harrowhide_legs', ramp=RUST, fx=_harrow_leg, pelvis=DARK, pelvis_dim=1, belt=(LEATHER, 3, BONE),
      fringe=(BONE, 4, 0.05, 0.95), wide=[(0.0, 1.0, False)])


def _harrow_boot(c):
    if c.row == 1:
        return (LEATHER, c.s - 1)                               # binding strap
    return _hide(c)


_boots('harrowhide_boots', ramp=RUST, height=3, wide=True, cuff=(BONE, 1), turn=1, fx=_harrow_boot,
       sole=(DARK, 2), thick=True, toe=(LEATHER, 3))


# ======================================================================= Crowkeeper
# Hunter. A long narrow black coat scaled with pale ledger pages, a raised
# collar, and the widest hat in the valley.

@_add('chest', 'crowkeeper_chest')
def crowkeeper_chest(buf, sk):
    d = sk.d
    C = Chest(sk, DARK, hem=2)
    C.hang(6, grow=lambda i: 0 if i < 3 else 1)
    cx = C.cx
    C.each(lambda x, y, i, x0, x1, g: (DARK, 3 if x == x0 else (1 if x == x1 else 2)))
    waist = sk.pelvis[0][0]

    def pages(x, y, i, x0, x1, g):
        # pages three wide and two tall in staggered tiers, a dark seam between them
        if i < 2 or x <= x0 or x >= x1:
            return None
        tier, sub = (i - 2) // 3, (i - 2) % 3
        k = (x - cx + tier * 2 + 41) % 4
        if sub == 2 or k == 3:
            return None
        if d == 'down' and x == cx and y <= waist + 1:
            return None
        if sub == 0:
            return (BONE, 5 if k == 0 else 4)
        return (BONE, 3 if k < 2 else 2)
    C.each(pages)
    if d == 'down':
        for (y, x0, x1) in C.rows:
            if y > waist + 1:
                C.part.erase(cx, y)                              # the coat falls open over the legs
            elif y > C.rows[0][0]:
                C.part.px(cx, y, DARK, 1)
        for i in (2, 4, 6):
            C.part.px(cx + 1, C.row(i)[0], STEEL, 4)             # a row of pewter buttons
    elif d == 'up':
        for (y, x0, x1) in C.rows:
            if y > waist + 2:
                C.part.px(cx, y, DARK, 1)                        # back vent
    # the raised collar: two wings beside the jaw
    y0 = C.rows[0][0]
    P = C.part
    if d != 'side':
        P.hline(cx - 5, cx + 5, y0, DARK, 2)
        P.px(cx - 5, y0, DARK, 3)
        P.hline(cx - 6, cx - 4, y0 - 1, DARK, 3)
        P.hline(cx + 4, cx + 6, y0 - 1, DARK, 2)
        P.px(cx - 6, y0 - 2, DARK, 4)
        P.px(cx + 6, y0 - 2, DARK, 2)
        if d == 'down':
            P.px(cx - 4, y0 - 1, RED, 2)                         # wine lining
            P.px(cx + 4, y0 - 1, RED, 1)
            P.hline(cx - 1, cx + 1, y0, BONE, 4)                 # a page folded as a cravat
            P.px(cx, y0 + 1, BONE, 3)
        else:
            P.hline(cx - 3, cx + 3, y0 - 1, DARK, 2)
    else:
        P.hline(cx - 4, cx + 3, y0, DARK, 2)
        P.hline(cx - 5, cx - 3, y0 - 1, DARK, 3)
        P.px(cx - 6, y0 - 2, DARK, 4)
        P.px(cx - 5, y0 - 2, DARK, 3)
        P.px(cx + 4, y0 - 1, DARK, 2)
        P.px(cx + 3, y0 - 1, RED, 2)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=DARK, start=0, end=0.80, dim=1, end_cuff=(BONE, 1, 0.07)))


_gloves('crowkeeper_gloves', ramp=DARK, dim=1, start=0.66, end=0.90, cuff=(BONE, 1, 0.06))


def _crow_leg(c):
    if 0.20 <= c.t <= 0.30:
        return (BONE, c.s)                                      # a page tied as a garter
    return None


_legs('crowkeeper_legs', ramp=DARK, dim=1, fx=_crow_leg, belt=(DARK, 1, STEEL))


def _crow_boot(c):
    if c.seam and c.row % 2 == 1:
        return (STEEL, 4)                                       # buckles up the shaft
    return None


_boots('crowkeeper_boots', ramp=DARK, dim=1, height=5, shape='point', cuff=(DARK, 2), fx=_crow_boot, sole=(INK, 1))


# ======================================================================= Wallowhide
# Berserker. A sow's hide: pale pink, thick, caked with mud to the waist.

PINK_HI, PINK, PINK_LO = (BONE, 4), (RED, 5), (RED, 4)


@_add('chest', 'wallowhide_chest')
def wallowhide_chest(buf, sk):
    d = sk.d
    C = Chest(sk, RED, hem=2, widen=1)
    C.hang(2, follow=False)
    cx = C.cx
    nrow = len(C.rows)

    def hide(x, y, i, x0, x1, g):
        mud_from = 5 + ((x * 5 + 1) % 3 == 0) - ((x * 3) % 5 == 0)
        if i >= mud_from:
            s = 3
            if x == x0:
                s = 4
            elif x >= x1 - 1:
                s = 2
            if (x + y * 2) % 5 == 0:
                s = max(1, s - 1)
            if i == mud_from and (x % 2 == 0):
                s = min(5, s + 1)                                # wet edge of the mud
            return (DIRT, s)
        if x == x0:
            return PINK_HI
        if x >= x1 - 1 or i == mud_from - 1:
            return PINK_LO
        if i == 0:
            return PINK_HI if x < cx else PINK
        return PINK
    C.each(hide)
    P = C.part
    # ragged, dripping hem
    hy_, hx0, hx1 = C.rows[-1]
    for x in range(hx0, hx1 + 1):
        if (x - cx) % 3 == 1:
            P.erase(x, hy_)
        elif (x - cx) % 3 == 0 and (x - cx) % 2 == 0:
            P.px(x, hy_ + 1, DIRT, 2)
    if d == 'down':
        for i in (1, 3):
            y = C.row(i)[0]
            P.px(cx - 2, y, BONE, 5)                             # tusk toggles, two rows like a sow's belly
            P.px(cx + 2, y, BONE, 4)
            P.px(cx - 1, y, RED, 3)
            P.px(cx + 1, y, RED, 3)
        for i in range(0, 5):
            P.px(cx, C.row(i)[0], RUST, 2)                       # the hide is laced shut
        y0, x0, x1 = C.rows[0]
        P.px(cx, y0, SKIN, 2)
    elif d == 'up':
        for i in range(0, 5):
            P.px(cx, C.row(i)[0], DIRT, 1 if i % 2 == 0 else 2)  # bristles down the spine
        y0, x0, x1 = C.rows[0]
        for x in range(x0 + 1, x1, 2):
            P.px(x, y0 - 1, DIRT, 1)
    else:
        y0, x0, x1 = C.rows[0]
        for i in range(0, 5, 2):
            P.px(C.row(i)[1] - 1, C.row(i)[0], DIRT, 1)          # bristle ridge
    C.done(buf)
    # rolled armholes: thick pink shoulders, bare arms below
    arm_cover(buf, sk, dict(ramp=RED, start=0, end=0.20, fx=lambda c: PINK if c.u > 0 else PINK_HI,
                            bulk=(0.0, 0.2, 1), end_cuff=(RED, -1, 0.05)))


_gloves('wallowhide_gloves', ramp=DIRT, start=0.58, bands=(DIRT, -1, 2), bulk=(0.80, 1.0, 1),
        fx=lambda c: (BURLAP, c.s) if c.t < 0.64 else None)


def _wallow_leg(c):
    if c.last:
        return (DIRT, 1)                                        # gathered below the knee
    if (c.x + c.y) % 4 == 0:
        return (DIRT, max(1, c.s - 1))
    return None


_legs('wallowhide_legs', ramp=DIRT, length=0.66, fx=_wallow_leg, wide=[(0.0, 0.56, True)],
      belt=(BURLAP, 4, BONE))


def _cloven(part, sk, n, fx, fy, far):
    if sk.d == 'down':
        part.px(fx, fy, DARK, 0)
        part.px(fx, fy - 1, DARK, 0)
    elif sk.d == 'side':
        part.px(fx + 3, fy - 1, DARK, 3 if not far else 2)
        part.px(fx + 2, fy, DARK, 0)


_boots('wallowhide_boots', ramp=RED, height=2, fx=lambda c: PINK if c.u == 0 else PINK_LO,
       foot=DARK, foot_dim=1, sole=(DARK, 1), shape='cloven', post=_cloven)


# ======================================================================= Galvanic
# Engineer. Storm coat piped with copper wire, a coil on the back.

COPPER, COPPER_HI, COPPER_LO = (EMBER, 2), (EMBER, 3), (RUST, 2)


@_add('chest', 'galvanic_chest')
def galvanic_chest(buf, sk):
    d = sk.d
    C = Chest(sk, STEEL, hem=2)
    C.hang(4, grow=lambda i: 1 if i < 3 else 2)
    cx = C.cx
    P = C.part
    C.each(lambda x, y, i, x0, x1, g: (STEEL, g[1] - 1))
    waist = sk.pelvis[0][0]
    ly, lx0, lx1 = C.rows[-1]
    for x in range(lx0, lx1 + 1):
        P.px(x, ly, EMBER, 3 if (x % 2 == 0) else 2)             # wire along the hem
    y0, x0, x1 = C.rows[0]
    if d == 'down':
        for i, (y, a, b) in enumerate(C.rows[:-1]):
            if y > waist + 1:
                P.erase(cx, y)
            else:
                P.px(cx, y, STEEL, 1)
            if i >= 1:
                P.px(cx - 1, y, EMBER, 3 if i % 2 else 2)        # piping down both edges of the front
                P.px(cx + 1, y, EMBER, 2)
        P.erase(cx, ly)
        # wires over the shoulders into a brass gauge
        P.px(x0 + 1, y0, EMBER, 3)
        P.px(x0 + 1, y0 + 1, EMBER, 2)
        P.px(x1 - 1, y0, EMBER, 2)
        gy = C.row(3)[0]
        P.rect(cx - 4, gy, cx - 3, gy + 1, BRASS, 3)
        P.px(cx - 4, gy, BRASS, 5)
        P.px(cx - 3, gy + 1, DARK, 2)
        by_ = C.row(6)[0]
        P.hline(C.row(6)[1], C.row(6)[2], by_, DARK, 2)
        P.px(cx, by_, EMBER, 4)
        P.px(cx, y0, SKIN, 2)
    elif d == 'up':
        # the coil: copper windings in an iron cradle
        for i in range(1, 7):
            y = C.row(i)[0]
            P.px(cx - 2, y, STEEL, 1)
            P.px(cx + 2, y, STEEL, 1)
            for x in range(cx - 1, cx + 2):
                P.px(x, y, EMBER if i % 2 else RUST, (4 if x < cx else 3) if i % 2 else 2)
        P.hline(cx - 2, cx + 2, C.row(7)[0], STEEL, 1)
        P.px(cx - 1, y0, BONE, 5)                                # porcelain terminals
        P.px(cx + 1, y0, BONE, 4)
        for x in range(x0 + 1, cx - 2):
            P.px(x, y0 + 1, EMBER, 3)
        for x in range(cx + 3, x1):
            P.px(x, y0 + 1, EMBER, 2)
        by_ = C.row(8)[0]
        P.hline(C.row(8)[1], C.row(8)[2], by_, DARK, 2)
    else:
        for i, (y, a, b) in enumerate(C.rows[:-1]):
            if i >= 1:
                P.px(b, y, EMBER, 3 if i % 2 else 2)
        by_ = C.row(6)[0]
        P.hline(C.row(6)[1], C.row(6)[2], by_, DARK, 2)
        # the coil rides behind the shoulders
        bx = C.row(1)[1]
        for i in range(0, 6):
            y = C.row(i)[0]
            for x in range(bx - 3, bx):
                P.px(x, y, EMBER if i % 2 else RUST, (4 if x == bx - 3 else 3) if i % 2 else 2)
        P.hline(bx - 3, bx - 1, C.row(6)[0], STEEL, 1)
        P.px(bx - 2, y0 - 1, BONE, 5)
        P.px(bx - 2, y0 - 2, STEEL, 3)
        P.px(bx - 1, y0 - 1, EMBER, 3)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=STEEL, start=0, end=0.80, dim=1, end_cuff=(EMBER, -1, 0.07)))


_gloves('galvanic_gloves', ramp=DARK, dim=1, start=0.44, gloss=4, cuff=(EMBER, -1, 0.05), flare=1, bulk=(0.78, 1.0, 1))

_legs('galvanic_legs', ramp=STEEL, dim=2, belt=(DARK, 2, EMBER),
      fx=lambda c: (EMBER, 3 if c.row % 2 == 0 else 2) if c.seam else None)

_boots('galvanic_boots', ramp=DARK, dim=1, height=3, wide=True, gloss=4, cuff=(EMBER, -1), sole=(DARK, 1), thick=True)


# ======================================================================= Orchardist
# Bleed. A grafter's vest wound with pale tape, the pruning knife across the chest.

@_add('chest', 'orchardist_chest')
def orchardist_chest(buf, sk):
    d = sk.d
    C = Chest(sk, OLIVE, hem=1)
    cx = C.cx
    P = C.part
    n = len(C.rows)

    def tape(x, y, i, x0, x1, g):
        # two windings of grafting tape, each climbing one pixel across the body
        k = i * 2 + (1 if x > cx else 0) + (1 if x > cx + 3 else 0)
        if d == 'side':
            k = i * 2 + (1 if x > x0 + 2 else 0)
        if k in (3, 4, 11, 12):
            return (LINEN, 4 if x <= cx else 3) if k in (3, 11) else (LINEN, 2)
        if i == 0:
            return (OLIVE, 4)
        return None
    C.each(tape)
    y0, x0, x1 = C.rows[0]
    if d == 'down':
        for i in range(1, n):
            P.px(cx, C.row(i)[0], OLIVE, 1) if C.part.get(cx, C.row(i)[0])[0] == OLIVE else None
        P.hline(cx - 1, cx + 1, y0, SKIN, 3)
        P.px(cx, y0 + 1, SKIN, 2)
        # the sheath: left shoulder to right hip, the handle standing proud of the shoulder
        pts = [(C.row(1)[1] + 1 + j, C.row(1)[0] + j) for j in range(0, 6)]
        for j, (x, y) in enumerate(pts):
            if x <= C.row(1 + j)[2]:
                P.px(x, y, LEATHER, 4 if j < 2 else 3)
                P.px(x + 1, y, LEATHER, 2)
        P.px(pts[0][0] - 1, pts[0][1] - 1, WOOD, 4)
        P.px(pts[0][0] - 2, pts[0][1] - 2, WOOD, 5)
        P.px(pts[0][0], pts[0][1] - 1, STEEL, 5)
        P.px(pts[3][0] + 1, pts[3][1], BRASS, 5)
    elif d == 'up':
        for j in range(0, 6):
            x, y = C.row(1)[2] - 1 - j, C.row(1)[0] + j
            if x >= C.row(1 + j)[1]:
                P.px(x, y, LEATHER, 3)                           # the sheath's strap
        P.px(C.row(1)[2], C.row(1)[0] - 1, WOOD, 4)
        P.px(C.row(1)[2] + 1, C.row(1)[0] - 2, WOOD, 5)
    else:
        for j in range(0, 5):
            y, a, b = C.row(1 + j)
            P.px(b - min(j, b - a), y, LEATHER, 3)
        P.px(C.row(1)[2] + 1, C.row(1)[0] - 1, WOOD, 4)
        P.px(C.row(1)[2] + 1, C.row(1)[0] - 2, WOOD, 5)
    # loose tape ends at the hip
    ly, lx0, lx1 = C.rows[-1]
    if d != 'side':
        P.px(lx0 - 1, ly, LINEN, 4)
        P.px(lx0 - 1, ly + 1, LINEN, 3)
        P.px(lx0 - 2, ly + 2, LINEN, 3)
        # seed pouch on the other hip
        P.rect(lx1, ly, lx1 + 2, ly + 2, LEATHER, 3)
        P.hline(lx1, lx1 + 2, ly, LEATHER, 4)
        P.px(lx1 + 1, ly + 1, BRASS, 5)
    else:
        P.px(lx0 - 1, ly, LINEN, 4)
        P.px(lx0 - 2, ly + 1, LINEN, 3)
        P.rect(lx1 - 2, ly, lx1, ly + 2, LEATHER, 3)
        P.hline(lx1 - 2, lx1, ly, LEATHER, 4)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=OLIVE, start=0, end=0.16, end_cuff=(LINEN, 0, 0.05)))


_gloves('orchardist_gloves', ramp=LINEN, start=0.60, cuff=(OLIVE, -1, 0.06), dim=0,
        fx=lambda c: (LINEN, 2) if 0.72 <= c.t <= 0.78 else None)


def _orchard_leg(c):
    if c.t > 0.66:
        return (LINEN, c.s - 1) if c.row % 2 == 0 else (LINEN, c.s - 2)   # ribbed stockings
    if c.t > 0.56:
        return (BURLAP, 1)                                        # buckled at the knee
    if not c.inner and c.d != 'side' or (c.d == 'side' and c.u >= 1):
        if c.row % 2 == 1:
            return (LINEN, 5) if c.seam else (LINEN, 3)           # ladder rungs stitched up the outside
        if c.seam:
            return (BURLAP, 2)
    return None


_legs('orchardist_legs', ramp=BURLAP, fx=_orchard_leg, belt=(LEATHER, 2, BRASS), wide=[(0.0, 0.5, False)])

_boots('orchardist_boots', ramp=LEATHER, height=3, cuff=(GREEN, -1), turn=1, sole=(DARK, 2),
       fx=lambda c: (GREEN, c.s - 1 + (c.x % 2)) if c.row == 0 else ((LINEN, 5) if c.seam and c.row == 2 else None))


# ======================================================================= Leechskin
# Blood. Slick, seamless, black-green, with the pale belly of the thing.

LEECH, LEECH_LIT, LEECH_DEEP = (GRASS, 0), (GREEN, 1), (DARK, 1)


def _slick(x, y, x0, x1, lit=True):
    if x == x0:
        return (GREEN, 2)
    if x == x0 + 1 and lit:
        return LEECH_LIT
    return LEECH


@_add('chest', 'leechskin_chest')
def leechskin_chest(buf, sk):
    d = sk.d
    C = Chest(sk, GREEN, hem=2)
    cx = C.cx
    P = C.part
    n = len(C.rows)

    def skin(x, y, i, x0, x1, g):
        if x == x1:
            return LEECH_DEEP
        if i % 3 == 2 and x > x0:
            return LEECH_DEEP                                    # body rings
        return _slick(x, y, x0, x1)
    C.each(skin)
    y0, x0, x1 = C.rows[0]
    if d == 'down':
        # the belly: a pale ribbed panel, widest at the chest
        for i in range(1, n):
            y, a, b = C.rows[i]
            hw = 2 if i < n - 2 else 1
            hw = min(hw, (b - a) // 2 - 1)
            for x in range(cx - hw, cx + hw + 1):
                s = 4 if x < cx else 3
                if i % 2 == 0:
                    s -= 1
                if x == cx + hw:
                    s -= 1
                P.px(x, y, BONE, max(1, s))
        P.px(x0 + 1, y0 + 1, GREEN, 5)                           # one wet highlight
        P.px(x0 + 1, y0 + 2, GREEN, 4)
    elif d == 'up':
        P.px(x0 + 1, y0 + 1, GREEN, 5)
        P.px(x0 + 2, y0 + 1, GREEN, 4)
        P.px(x0 + 1, y0 + 2, GREEN, 4)
    else:
        for i in range(1, n):
            y, a, b = C.rows[i]
            P.px(b, y, BONE, 3 if i % 2 else 2)
            P.px(b - 1, y, BONE, 4 if i % 2 else 3) if i < n - 2 else None
        P.px(x0, y0 + 1, GREEN, 5)
    # shoulders sloped smooth into the arms
    if d != 'side':
        P.px(x0 - 1, y0 + 1, GREEN, 2)
        P.px(x1 + 1, y0 + 1, DARK, 1)
    C.done(buf)
    # the tail: the coat tapers to a blunt end behind the knees
    T = Buf(FW, FH)
    ly, lx0, lx1 = C.rows[-1]
    if d == 'side':
        back = lx0
        shape = [(back - 1, back + 2), (back - 2, back + 1), (back - 2, back), (back - 3, back - 1), (back - 3, back - 2), (back - 3, back - 3)]
    else:
        shape = [(cx - 3, cx + 3), (cx - 3, cx + 3), (cx - 2, cx + 2), (cx - 2, cx + 2), (cx - 1, cx + 1), (cx - 1, cx + 1)]
    for i, (a, b) in enumerate(shape):
        y = ly + 1 + i
        if y > FEET_Y - 2:
            break
        for x in range(a, b + 1):
            if i % 2 == 1 and x > a:
                T.px(x, y, *LEECH_DEEP)
            else:
                T.px(x, y, *((GREEN, 2) if x == a else (LEECH_LIT if x == a + 1 else LEECH)))
    T.outline()
    if d == 'up':
        blit_over(buf, T, sk)
    else:
        buf.blit(T, band=0 if d == 'down' else 1)
    arm_cover(buf, sk, dict(ramp=GREEN, start=0, end=0.80, fx=_leech_limb))


def _leech_limb(c):
    if c.y % 3 == 0 and c.u > 0:
        return LEECH_DEEP
    if c.u == 0:
        return LEECH_LIT
    return LEECH


def _web(part, sk, n, sel, far):
    # a pale membrane between spread fingers
    tmax = max(p[2] for p in sel)
    for (x, y, t, u) in sel:
        if t >= tmax - 0.04 and u % 2 == 0:
            part.px(x, y, BONE, 3 if not far else 2)


_gloves('leechskin_gloves', ramp=GREEN, start=0.64, bulk=(0.86, 1.0, 1), post=_web, fx=_leech_limb)


def _leech_hips(part, sk):
    for (y, x0, x1) in sk.pelvis:
        for x in range(x0, x1 + 1):
            part.px(x, y, *(LEECH_LIT if x == x0 else LEECH))


_legs('leechskin_legs', ramp=GREEN, belt=None, fx=_leech_limb, extra=_leech_hips, no_fly=True)


def _wader(c):
    if c.top:
        return (BONE, 3 if c.u == 0 else 2)                      # pale lip, like the sucker
    if c.u == 0 and c.row in (1, 2, 4):
        return (OLIVE, 4)
    if c.row == 3:
        return (OLIVE, 1)
    return None


_boots('leechskin_boots', ramp=OLIVE, dim=1, height=6, wide=True, fx=_wader, sole=(DARK, 1), foot_dim=1)


# ======================================================================= Sexton
# Guardian. Bell bronze gone green, rope, and a bell on each shoulder.

VERD, VERD_LO = (GRASS, 4), (GREEN, 3)


def _bronze(x, y, x0, x1):
    s = 2
    if x == x0:
        s = 3
    elif x >= x1:
        s = 1
    if (x + y * 2) % 4 == 0 and x0 < x < x1:
        s = max(1, s - 1)                                        # hammer marks
    return (BRASS, s)


@_add('chest', 'sexton_chest')
def sexton_chest(buf, sk):
    d = sk.d
    C = Chest(sk, BRASS, hem=2)
    cx = C.cx
    P = C.part
    n = len(C.rows)
    lip = n - 3                                                  # the bell's lip sits at the waist

    def plate(x, y, i, x0, x1, g):
        if i > lip:
            return (DIRT, 2 if x > x0 else 3) if x < x1 else (DIRT, 1)   # cloth below the bronze
        r_, s = _bronze(x, y, x0, x1)
        if i == lip:
            s = min(5, s + 1)
        if i == 2 and x0 < x < x1:
            return (BRASS, 1) if (x - cx) % 2 == 0 else (BRASS, 3)        # the cast band of lettering
        # verdigris gathers under the band and along the lip
        if (i == 3 and (x - cx) in (-3, 2)) or (i == 4 and (x - cx) in (-3, 3)) or (i == lip - 1 and (x - cx) in (-1, 2, 3)):
            return VERD if x <= cx else VERD_LO
        return (r_, s)
    C.each(plate)
    y_l, a, b = C.rows[lip]
    P.px(a - 1, y_l, BRASS, 4)                                    # the lip flares
    P.px(b + 1, y_l, BRASS, 1)
    if d == 'down':
        for i in range(0, lip):
            g = P.get(cx, C.row(i)[0])
            if g and g[0] == BRASS and i != 2:
                P.px(cx, C.row(i)[0], BRASS, min(5, g[1] + 1))   # the bell's ridge
        P.px(cx, C.rows[lip + 1][0], BRASS, 2)                   # clapper
        P.px(cx, C.rows[lip + 1][0] + 1, BRASS, 4) if lip + 2 < n else None
    elif d == 'up':
        for i in range(0, lip, 2):
            P.px(cx, C.row(i)[0], BRASS, 1)
    C.done(buf)
    # cloth sleeves, then a bell on each shoulder
    arm_cover(buf, sk, dict(ramp=DIRT, start=0, end=0.72, dim=1))

    def bells(part, y0, x0, x1, cx, d):
        centres = [cx - 1] if d == 'side' else [x0 - 2, x1 + 2]
        for bx in centres:
            for (dy, a, b) in ((-1, -1, 1), (0, -2, 2), (1, -2, 2), (2, -2, 2), (3, -3, 3)):
                for x in range(bx + a, bx + b + 1):
                    r_, s = _bronze(x, y0 + dy, bx + a, bx + b)
                    if dy == 3:
                        s = min(5, s + 2)                        # the bright lip of the bell
                    part.px(x, y0 + dy, r_, s)
            part.px(bx - 1, y0, BRASS, 5)
            part.px(bx - 1, y0 + 1, BRASS, 4)
            part.px(bx + 1, y0 + 2, *VERD)
            part.px(bx + 2, y0 + 1, *VERD_LO)
            part.px(bx, y0 + 4, BRASS, 1)                        # clapper
            part.px(bx, y0 - 2, BRASS, 2)                        # the loop it hangs by
    shoulder_part(buf, sk, bells)


_gloves('sexton_gloves', ramp=BRASS, dim=1, start=0.52, bands=(STRAW, 2, 2), flare=1, cuff=(BRASS, 1, 0.06),
        fx=lambda c: (STRAW, 4 if c.u == 0 else 2) if c.y % 2 == 0 and 0.58 < c.t < 0.86 else None)


def _greave(c):
    if c.row == 0:
        return (DIRT, c.s - 1)
    if c.row == 1:
        return (BRASS, c.s)                                      # the knee cop, still bright
    if c.last:
        return (BRASS, 1)
    return VERD if c.u == 0 else (VERD_LO if (c.row + c.u) % 2 else (GRASS, 3))


_legs('sexton_legs', ramp=BRASS, fx=_greave, pelvis=DIRT, pelvis_dim=1, belt=(STRAW, 3, BRASS), wide=[(0.18, 1.0, True)])

_boots('sexton_boots', ramp=LEATHER, dim=1, height=2, wide=True, toe=(BRASS, 4), sole=(DARK, 1), thick=True,
       fx=lambda c: (BRASS, 2) if c.top else None)


# ======================================================================= Wickerbound
# Fire. A basket to wear: woven cane, reed, and something alight inside it.

def _weave(x, y):
    return (STRAW, 4) if ((x // 2 + y) % 2 == 0) else (STRAW, 2)


@_add('chest', 'wickerbound_chest')
def wickerbound_chest(buf, sk):
    d = sk.d
    C = Chest(sk, STRAW, hem=1, widen=0)
    cx = C.cx
    P = C.part
    n = len(C.rows)
    # belly out the middle rows like a basket
    rows = []
    for i, (y, x0, x1) in enumerate(C.rows):
        g = 1 if 1 <= i <= n - 2 else 0
        if d == 'side':
            g = 1 if 2 <= i <= n - 2 else 0
        rows.append((y, x0 - g, x1 + g))
    C.rows = rows
    P = C.part = Buf(FW, FH)
    fill_rows(P, rows, STRAW)
    gy = C.row(3)[0]

    def cane(x, y, i, x0, x1, g):
        if i == 0 or i == n - 1:
            return (WOOD, 4 if x == x0 else (2 if x >= x1 - 1 else 3))        # bound rims
        r_, s = _weave(x - cx, y)
        if x == x1:
            s = 1
        if d == 'down':
            dist = abs(x - cx) + abs(y - gy)
            if dist <= 2 and s == 2:
                return (EMBER, 4 if dist == 0 else (3 if dist == 1 else 2))   # embers seen through the weave
            if dist <= 1 and s == 4:
                return (STRAW, 5)
        elif d == 'up' and s == 2 and abs(x - cx) <= 1 and abs(y - gy) <= 1:
            return (EMBER, 2)
        elif d == 'side' and s <= 2 and x >= x1 - 1 and abs(y - gy) <= 1:
            return (EMBER, 3)
        return (r_, s)
    C.each(cane)
    C.done(buf)

    def sprays(part, y0, x0, x1, cx, d):
        # cut reed ends standing off each shoulder
        if d == 'side':
            pts = [(cx - 3, y0), (cx - 4, y0 - 1), (cx - 5, y0 - 2), (cx - 3, y0 - 1), (cx - 2, y0 - 1)]
            for j, (x, y) in enumerate(pts):
                part.px(x, y, STRAW if j != 3 else OLIVE, 4 if j < 3 else 3)
            return
        for sgn, bx in ((-1, x0), (1, x1)):
            part.px(bx, y0, WOOD, 3)
            part.px(bx + sgn, y0, STRAW, 4 if sgn < 0 else 3)
            part.px(bx + sgn * 2, y0 - 1, STRAW, 4 if sgn < 0 else 3)
            part.px(bx + sgn * 3, y0 - 2, STRAW, 5 if sgn < 0 else 3)
            part.px(bx + sgn * 2, y0 + 1, OLIVE, 4 if sgn < 0 else 3)
            part.px(bx + sgn * 3, y0, OLIVE, 3)
            part.px(bx + sgn, y0 + 1, WOOD, 2)
    shoulder_part(buf, sk, sprays)


_gloves('wickerbound_gloves', ramp=STRAW, start=0.42, end=0.80, bulk=(0.42, 0.80, 1),
        fx=lambda c: _weave(c.x, c.y) if 0.47 < c.t < 0.76 else (WOOD, 3))


def _rushes(x, y, i, x0, x1, last, d):
    k = (x * 7 + 3) % 5
    if last and k in (0, 3):
        return 'erase'                                           # uneven ends
    r_ = OLIVE if k in (1, 4) else STRAW
    s = 4 if k in (0, 1) else 3
    if x == x1:
        s = 2
    if i == 0:
        return (WOOD, 3 if x < x1 else 2)                        # the cord they hang from
    if last or (i >= 3 and k == 2):
        s -= 1
    return (r_, s)


_legs('wickerbound_legs', ramp=STRAW, length=-1.0, pelvis=WOOD, belt=None, no_fly=True,
      skirt=dict(n=5, ramp=STRAW, grow=lambda i: 0 if i < 3 else 1, fx=_rushes))


def _sandal(part, sk, n, fx, fy, far):
    dk = 1 if far else 0
    if sk.d == 'side':
        part.px(fx + 1, fy - 1, LEATHER, 3 - dk)
        part.px(fx, fy - 2, LEATHER, 4 - dk)
        part.px(fx - 1, fy - 1, LEATHER, 2)
        part.px(fx + 2, fy - 1, LEATHER, 2)
        part.hline(fx - 1, fx + 1, fy - 4, LEATHER, 3 - dk)      # tied round the ankle
    else:
        part.px(fx, fy - 2, LEATHER, 3)
        part.px(fx - 1, fy - 1, LEATHER, 4)
        part.px(fx + 1, fy - 1, LEATHER, 2)
        part.hline(fx - 1, fx + 1, fy - 4, LEATHER, 3)
        part.px(fx - 1, fy - 4, LEATHER, 4)


_boots('wickerbound_boots', ramp=LEATHER, height=0, shape='sandal', sole=(STRAW, 2), post=_sandal)


# ======================================================================= Gantryman
# Engineer. Hi-vis over dark overalls, a coil of line at the hip.

@_add('chest', 'gantryman_chest')
def gantryman_chest(buf, sk):
    d = sk.d
    C = Chest(sk, BRASS, hem=1)
    cx = C.cx
    P = C.part
    n = len(C.rows)

    def hazard(x, y, i, x0, x1, g):
        s = 4
        if x == x0:
            s = 5
        elif x == x1:
            s = 3
        if i == 0:
            return (BRASS, s)
        if d == 'side':
            k = (x - x0 + i) % 4
        else:
            k = (abs(x - cx) + i) % 4                            # chevrons pointing down
        if k == 0 and i < n - 1:
            return (DARK, 1)
        if i == n - 1:
            return (STEEL, 5 if (x % 2 == 0) else 3)             # reflective tape round the hem
        return (BRASS, s)
    C.each(hazard)
    y0, x0, x1 = C.rows[0]
    if d == 'down':
        for i in range(1, n):
            P.px(cx, C.row(i)[0], STEEL, 2 if i % 2 else 4)      # zip
        P.px(cx, y0, DENIM, 1)
        P.rect(cx + 2, C.row(2)[0], cx + 3, C.row(3)[0], DARK, 2)   # radio on the chest
        P.px(cx + 2, C.row(2)[0], RED, 4)
        P.px(cx + 3, C.row(1)[0], STEEL, 4)
    elif d == 'up':
        P.px(cx, C.row(2)[0], STEEL, 5)                          # harness ring
        P.px(cx, C.row(3)[0], STEEL, 2)
        for i in range(0, 3):
            P.px(cx - 2 + i - 1, C.row(i)[0], DARK, 2)
            P.px(cx + 2 - i + 1, C.row(i)[0], DARK, 2)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=DENIM, start=0, end=0.80, dim=2, fx=lambda c: (DENIM, 1) if 0.44 < c.t < 0.52 else None))

    def caps(part, y0, x0, x1, cx, d):
        # the vest's square shoulders, a strip of tape across each
        if d == 'side':
            part.rect(cx - 2, y0, cx + 1, y0 + 1, BRASS, 4)
            part.hline(cx - 2, cx + 1, y0, BRASS, 5)
            part.hline(cx - 2, cx + 1, y0 + 2, STEEL, 4)
            return
        part.rect(x0 - 2, y0, x0, y0 + 1, BRASS, 4)
        part.hline(x0 - 2, x0, y0, BRASS, 5)
        part.hline(x0 - 2, x0, y0 + 2, STEEL, 5)
        part.rect(x1, y0, x1 + 2, y0 + 1, BRASS, 3)
        part.hline(x1, x1 + 2, y0, BRASS, 4)
        part.hline(x1, x1 + 2, y0 + 2, STEEL, 3)
    shoulder_part(buf, sk, caps)
    # the coil of line
    R = Buf(FW, FH)
    ly, lx0, lx1 = C.rows[-1]
    if d == 'side':
        ox, oy = cx - 1, ly
    else:
        ox, oy = lx1, ly
        if d == 'up':
            ox = lx0 - 3
    for (dx, dy, s) in ((1, 0, 4), (2, 0, 4), (0, 1, 4), (3, 1, 2), (0, 2, 3), (3, 2, 2), (1, 3, 2), (2, 3, 2), (1, 1, 1), (2, 2, 1)):
        R.px(ox + dx, oy + dy, BURLAP if s > 1 else DARK, s)
    R.px(ox + 1, oy + 2, STEEL, 4)                               # the hook
    R.px(ox + 2, oy + 1, DARK, 1)
    R.outline()
    blit_over(buf, R, sk)


_gloves('gantryman_gloves', ramp=LEATHER, start=0.64, cuff=(BRASS, 1, 0.06), flare=1, bulk=(0.74, 1.0, 1),
        fx=lambda c: (LEATHER, 5) if 0.80 < c.t < 0.88 and c.outer else ((DARK, 2) if c.t > 0.95 and c.inner else None))


def _overall(c):
    if 0.80 <= c.t <= 0.90:
        return (BRASS, 4 if c.u == 0 else 3)                     # hi-vis band at the ankle
    if 0.40 <= c.t <= 0.56 and c.d != 'up':
        return (DENIM, max(1, c.s - 2))                          # double knees
    return None


def _tool_loop(part, sk):
    y, x0, x1 = sk.pelvis[1]
    if sk.d == 'side':
        x = CX + 1
        part.px(x, y, LEATHER, 4)
        part.vline(x, y + 1, y + 3, WOOD, 4)
        part.rect(x - 1, y + 4, x + 1, y + 4, STEEL, 4)
    else:
        x = x1 + 1 if sk.d == 'down' else x0 - 1
        part.px(x, y - 1, LEATHER, 3)
        part.px(x, y, LEATHER, 4)
        part.vline(x, y + 1, y + 3, WOOD, 4)
        part.hline(x - (0 if x > CX else 1), x + (1 if x > CX else 0), y + 4, STEEL, 4)


_legs('gantryman_legs', ramp=DENIM, dim=1, fx=_overall, wide=[(0.0, 0.75, True)], belt=(DARK, 2, STEEL), extra=_tool_loop)

_boots('gantryman_boots', ramp=LEATHER, dim=1, height=2, wide=True, toe=(STEEL, 4), sole=(DARK, 1), thick=True,
       fx=lambda c: (BRASS, 4) if c.seam and c.row == 1 else None)


# ======================================================================= Muster Captain
# Gunslinger. Parade dress: wine coat, brass, a white scarf.

@_add('chest', 'muster_captain_chest')
def muster_captain_chest(buf, sk):
    d = sk.d
    C = Chest(sk, RED, hem=2)
    C.hang(4, grow=lambda i: 1)
    cx = C.cx
    P = C.part
    waist = sk.pelvis[0][0]
    C.each(lambda x, y, i, x0, x1, g: (RED, g[1] - 1))
    y0, x0, x1 = C.rows[0]
    by_ = C.row(6)[0]
    if d == 'down':
        for i, (y, a, b) in enumerate(C.rows):
            if y > waist:
                k = min(4, y - waist)                            # the coat is cut away in front, showing the trousers
                for x in range(cx - k, cx + k + 1):
                    P.erase(x, y)
                P.px(cx - k - 1, y, BRASS, 3)                    # gold edging
                P.px(cx + k + 1, y, BRASS, 2)
            elif i >= 1:
                P.px(cx, y, RED, 1)
        for i in (2, 4):
            y = C.row(i)[0]
            P.px(cx - 2, y, BRASS, 5)                            # two rows of buttons
            P.px(cx + 2, y, BRASS, 4)
        P.hline(C.row(6)[1], C.row(6)[2], by_, DARK, 1)
        P.px(cx, by_, BRASS, 5)
        # the scarf
        P.hline(cx - 2, cx + 2, y0, EYEWHITE, 4)
        P.px(cx + 2, y0, EYEWHITE, 2)
        P.hline(cx - 1, cx + 1, y0 + 1, EYEWHITE, 3)
        P.px(cx, y0 + 2, EYEWHITE, 2)
        P.px(cx - 1, y0 + 1, EYEWHITE, 5)
    elif d == 'up':
        for (y, a, b) in C.rows:
            if y > waist + 1:
                P.px(cx, y, RED, 1)                              # tail vent
        P.hline(C.row(6)[1], C.row(6)[2], by_, DARK, 1)
        P.px(cx - 2, by_ + 1, BRASS, 5)
        P.px(cx + 2, by_ + 1, BRASS, 4)
        P.hline(cx - 2, cx + 2, y0, EYEWHITE, 4)
        P.px(cx + 3, y0 + 1, EYEWHITE, 3)                        # scarf end over one shoulder
        P.px(cx + 3, y0 + 2, EYEWHITE, 2)
    else:
        for i in (2, 4):
            P.px(C.row(i)[2], C.row(i)[0], BRASS, 5)
        P.hline(C.row(6)[1], C.row(6)[2], by_, DARK, 1)
        P.px(C.row(6)[2], by_, BRASS, 5)
        for (y, a, b) in C.rows:
            if y > waist:
                P.erase(b, y)
                P.px(b - 1, y, BRASS, 3)
        P.hline(x0, x1, y0, EYEWHITE, 4)
        P.px(x1, y0 + 1, EYEWHITE, 3)
        # scarf tail flying behind
        P.px(x0 - 1, y0, EYEWHITE, 4)
        P.px(x0 - 2, y0 + 1, EYEWHITE, 3)
        P.px(x0 - 3, y0 + 1, EYEWHITE, 2)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=RED, start=0, end=0.80, dim=1, end_cuff=(BRASS, 1, 0.08)))

    def epaulettes(part, y0, x0, x1, cx, d):
        if d == 'side':
            part.hline(cx - 2, cx + 1, y0, BRASS, 4)
            part.px(cx - 2, y0, BRASS, 5)
            for x in (cx - 2, cx, cx + 1):
                part.px(x, y0 + 1, BRASS, 2)
            return
        part.hline(x0 - 2, x0 + 1, y0, BRASS, 4)
        part.px(x0 - 2, y0, BRASS, 5)
        part.hline(x1 - 1, x1 + 2, y0, BRASS, 3)
        for x in (x0 - 2, x0):
            part.px(x, y0 + 1, BRASS, 3)                         # fringe
        for x in (x1, x1 + 2):
            part.px(x, y0 + 1, BRASS, 2)
    shoulder_part(buf, sk, epaulettes)


_gloves('muster_captain_gloves', ramp=EYEWHITE, start=0.56, flare=1, cuff=(EYEWHITE, -1, 0.10), dim=1,
        fx=lambda c: (BRASS, 4) if 0.60 < c.t < 0.66 and c.outer else None)

_legs('muster_captain_legs', ramp=LINEN, belt=(DARK, 1, BRASS),
      fx=lambda c: (RED, 3 if c.row % 3 else 2) if c.seam else None)


def _spur(part, sk, n, fx, fy, far):
    if sk.d == 'side':
        part.px(fx - 2, fy - 1, BRASS, 4 if not far else 2)
    elif sk.d == 'up':
        part.px(fx, fy - 1, BRASS, 4)


_boots('muster_captain_boots', ramp=DARK, dim=1, height=4, gloss=4, turn=1, sole=(INK, 1), post=_spur,
       fx=lambda c: (LEATHER, 4 if c.u == 0 else 3) if c.top else None)


# ======================================================================= Smelter
# Explosive. A foundryman's apron burnt black, the leather cracked and still glowing.

def _scorch(x, y, x0, x1):
    s = 2
    if x == x0:
        s = 3
    elif x >= x1:
        s = 1
    return (DARK, s)


def _crack(x, y, cx):
    """Ember showing through the leather: two forked cracks."""
    a, b = x - cx, y
    if a == -2 + (b % 2) and b % 7 in (1, 2, 3):
        return (EMBER, 4 if b % 7 == 2 else 2)
    if a == 2 - ((b + 1) % 2) and b % 7 in (4, 5, 6):
        return (EMBER, 3 if b % 7 == 5 else 2)
    if a == -3 and b % 7 == 3:
        return (EMBER, 2)
    return None


@_add('chest', 'smelter_chest')
def smelter_chest(buf, sk):
    d = sk.d
    cx = cx_of(sk)
    y0, x0, x1 = sk.torso[0]
    if d == 'up':
        # from behind: only the straps, the knot and the apron's edges wrapping round
        P = Buf(FW, FH)
        rows = list(sk.torso)
        n = len(rows)
        for i, (y, a, b) in enumerate(rows):
            k = min(i, 4)
            P.px(a + 1 + k, y, LEATHER, 3)
            P.px(b - 1 - k, y, LEATHER, 2)
            if i >= 3:
                P.px(a, y, DARK, 3)
                P.px(b, y, DARK, 1)
        wy, wa, wb = rows[n - 2]
        P.hline(wa, wb, wy, LEATHER, 2)
        P.px(cx - 1, wy, LEATHER, 4)
        P.px(cx + 1, wy, LEATHER, 4)
        P.px(cx - 1, wy + 1, LEATHER, 3)
        P.px(cx + 1, wy + 2, LEATHER, 2)
        tail = drape_rows(sk, rows[-1][0], rows[-1][1], rows[-1][2], 7, grow=1, follow=False)
        for (y, a, b) in tail:
            P.px(a, y, DARK, 3)
            P.px(a + 1, y, DARK, 2)
            P.px(b, y, DARK, 1)
            P.px(b - 1, y, DARK, 2)
        P.outline()
        blit_over(buf, P, sk, y0=rows[-1][0] + 2)
    else:
        C = Chest(sk, DARK, hem=2)
        n = len(C.rows)
        C.hang(5, grow=lambda i: 1 if i < 5 else 0)
        P = C.part

        def bib(x, y, i, a, b, g):
            if d == 'side':
                if x < b - 1 and i < n:
                    return 'erase'
                if x < b - 2:
                    return 'erase'
            elif i == 0:
                return (LEATHER, 3) if x in (cx - 3, cx + 3) else 'erase'       # neck strap
            elif i <= 2 and abs(x - cx) > 3:
                return 'erase'
            r_, s = _scorch(x, y, a, b)
            cr = _crack(x, y, cx) if d == 'down' else None
            if cr and a + 1 < x < b - 1:
                return cr
            if i == 1 or (i == 3 and abs(x - cx) > 3):
                return (LEATHER, 3 if x <= cx else 2)                         # the top edge is less burnt
            if d == 'down' and (x == a or x == b) and i >= 3:
                return (LEATHER, 3 if x == a else 1)                          # raw leather at the apron's edge
            if d == 'down' and i == len(C.rows) - 1:
                return (LEATHER, 2)
            return (r_, s)
        C.each(bib)
        if d == 'down':
            wy, wa, wb = C.row(n - 3)
            P.hline(wa, wb, wy, LEATHER, 2)
            P.px(cx, wy, STEEL, 4)
            P.rect(cx - 1, C.row(n)[0], cx + 1, C.row(n)[0] + 1, DARK, 1)     # tool pocket
            P.px(cx, C.row(n)[0] - 1, STEEL, 3)
        else:
            for i in range(1, len(C.rows)):
                y, a_, b_ = C.rows[i]
                P.px(b_ + 1, y, DARK, 2) if i >= 3 else None
            P.px(C.row(4)[2] + 1, C.row(4)[0], EMBER, 3)
            P.px(C.row(8)[2] + 1, C.row(8)[0], EMBER, 2)
        C.done(buf)

    def guard(part, y0, x0, x1, cx, d):
        # one big splash guard on the working arm
        bx = cx - 2 if d == 'side' else (x0 - 3 if d == 'down' else x1 - 1)
        for dy in range(0, 4):
            w = 4 if dy < 3 else 3
            for x in range(bx, bx + w + 1):
                r_, s = _scorch(x, y0 + dy, bx, bx + w)
                part.px(x, y0 + dy, r_, s)
        part.hline(bx, bx + 4, y0 - 1, DARK, 3)
        part.hline(bx, bx + 4, y0, LEATHER, 2)
        part.px(bx, y0, LEATHER, 3)
        part.px(bx + 1, y0 + 1, STEEL, 4)
        part.px(bx + 3, y0 + 1, STEEL, 3)
        part.px(bx + 2, y0 + 2, EMBER, 3)
    shoulder_part(buf, sk, guard)


_gloves('smelter_gloves', ramp=LEATHER, dim=1, start=0.48, bulk=(0.48, 1.0, 1), flare=1, cuff=(LEATHER, 1, 0.06),
        tip=(DARK, 2), fx=lambda c: (EMBER, 3) if c.outer and 0.70 < c.t < 0.76 else None)


def _soot(c):
    k = (c.x * 5 + c.y * 3) % 17
    if k == 0:
        return (STEEL, 3)                                         # slag, cooled grey
    if k == 7 and c.row >= 3:
        return (EMBER, 2)
    return None


_legs('smelter_legs', ramp=DARK, dim=1, fx=_soot, belt=(LEATHER, 2, STEEL), wide=[(0.0, 1.0, False)])


def _clinker(part, sk, n, fx, fy, far):
    s = 2 if not far else 1
    if sk.d == 'side':
        part.hline(fx - 2, fx + 4, fy, STONE, s)
        part.hline(fx - 2, fx + 4, fy - 1, STONE, s + 1)
        part.px(fx + 1, fy, EMBER, 2)
        part.px(fx - 2, fy - 1, STONE, s + 2)
    else:
        a, b = (fx - 2, fx + 1) if n == 'L' else (fx - 1, fx + 2)
        part.hline(a - (1 if n == 'L' else 0), b + (1 if n == 'R' else 0), fy, STONE, s)
        part.hline(a - (1 if n == 'L' else 0), b + (1 if n == 'R' else 0), fy - 1, STONE, s + 1)
        part.px(fx, fy, EMBER, 2)


_boots('smelter_boots', ramp=DARK, dim=1, height=3, wide=True, sole=(STONE, 2), thick=True, post=_clinker,
       fx=lambda c: (STEEL, 2) if c.row == 1 and c.seam else None)


# ======================================================================= Signalman
# Vanguard. Railway blue, brass in two rows, a lit lamp at the collar.

def _left_hand(c):
    """True for the character's own left hand, whichever way they face."""
    if c.d == 'side':
        return c.n == 'L'
    return (c.n == 'R') != (c.d == 'up')


@_add('chest', 'signalman_chest')
def signalman_chest(buf, sk):
    d = sk.d
    C = Chest(sk, DENIM, hem=2)
    C.hang(6, grow=lambda i: 0 if i < 2 else 1)
    cx = C.cx
    P = C.part
    waist = sk.pelvis[0][0]
    C.each(lambda x, y, i, x0, x1, g: (DENIM, g[1] - 1))
    y0, x0, x1 = C.rows[0]
    ly = C.rows[-1][0]
    if d == 'down':
        for i, (y, a, b) in enumerate(C.rows):
            if i >= 1:
                P.px(cx, y, DENIM, 1)
            if i in (2, 4, 6, 8, 10):
                P.px(cx - 2, y, BRASS, 5)
                P.px(cx + 2, y, BRASS, 4)
    elif d == 'up':
        for (y, a, b) in C.rows:
            if y > waist + 2:
                P.px(cx, y, DENIM, 1)
        wy = C.row(6)[0]
        P.hline(cx - 2, cx + 2, wy, DENIM, 1)                    # half belt
        P.px(cx - 2, wy, BRASS, 5)
        P.px(cx + 2, wy, BRASS, 4)
    else:
        for i in (2, 4, 6, 8, 10):
            y, a, b = C.row(i)
            P.px(b - 1, y, BRASS, 5)
    for (y, a, b) in C.rows[-1:]:
        for x in range(a, b + 1):
            if P.get(x, y):
                P.px(x, y, RED, 2)                               # red piping at the hem
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=DENIM, start=0, end=0.80, dim=1, end_cuff=(RED, -1, 0.06)))

    def cape(part, y0, x0, x1, cx, d):
        # a short shoulder cape over the coat
        if d == 'side':
            ext = [(cx - 3, cx + 2), (cx - 3, cx + 3), (cx - 4, cx + 3), (cx - 4, cx + 3)]
        else:
            ext = [(x0 - 1, x1 + 1), (x0 - 3, x1 + 3), (x0 - 4, x1 + 4), (x0 - 4, x1 + 4)]
        for i, (a, b) in enumerate(ext):
            for x in range(a, b + 1):
                s = 2
                if x <= a + 1:
                    s = 3
                elif x >= b:
                    s = 1
                part.px(x, y0 + i, DENIM, s)
        a, b = ext[-1]
        for x in range(a, b + 1):
            part.px(x, y0 + 3, RED, 3 if x < cx else 2)
        if d == 'down':
            for x in range(cx - 2, cx + 3):
                for i in range(0, 4):
                    part.erase(x, y0 + i) if abs(x - cx) <= (1 if i < 2 else 2) else None
            # the lamp: an iron cage with a lit wick
            # (the neck and its outline hide the two rows under the chin, so it hangs below them)
            part.rect(cx - 1, y0 + 2, cx + 1, y0 + 4, STEEL, 2)
            part.px(cx - 1, y0 + 2, STEEL, 4)
            part.px(cx, y0 + 3, EMBER, 5)
            part.px(cx - 1, y0 + 3, EMBER, 4)
            part.px(cx + 1, y0 + 3, EMBER, 3)
            part.px(cx, y0 + 2, EMBER, 3)
            part.px(cx, y0 + 4, EMBER, 2)
            part.px(cx, y0 + 5, STEEL, 1)
        elif d == 'side':
            part.rect(cx + 4, y0 + 1, cx + 5, y0 + 3, STEEL, 2)
            part.px(cx + 4, y0 + 2, EMBER, 5)
            part.px(cx + 5, y0 + 2, EMBER, 3)
            part.px(cx + 4, y0, STEEL, 3)
        else:
            part.px(cx, y0 + 1, DENIM, 1)
            part.px(cx, y0 + 2, DENIM, 1)
    shoulder_part(buf, sk, cape)


_gloves('signalman_gloves', ramp=RED, start=0.60, flare=1,
        fx=lambda c: (RED if _left_hand(c) else GREEN, c.s if c.t > 0.67 else min(5, c.s + 1)))

_legs('signalman_legs', ramp=DENIM, dim=1, belt=(DARK, 1, BRASS),
      fx=lambda c: (LINEN, 4 if c.row % 2 == 0 else 3) if c.seam else None)


def _platform(part, sk, n, fx, fy, far):
    s = 1
    if sk.d == 'side':
        part.hline(fx - 2, fx + 4, fy, DARK, s)
        part.hline(fx - 2, fx + 4, fy - 1, DARK, s + 1)
        part.px(fx - 2, fy - 1, STEEL, 3 if not far else 2)
        part.px(fx + 4, fy - 1, STEEL, 2)
    else:
        a, b = (fx - 3, fx + 1) if n == 'L' else (fx - 1, fx + 3)
        part.hline(a, b, fy, DARK, s)
        part.hline(a, b, fy - 1, DARK, s + 1)
        part.px(a if n == 'L' else b, fy - 1, STEEL, 3)


_boots('signalman_boots', ramp=DARK, dim=1, height=2, sole=(DARK, 1), thick=True, post=_platform,
       fx=lambda c: (BRASS, 4) if c.seam and c.row == 0 else None)


# ======================================================================= Silkstep
# Shadow. Wound silk, crimson and bone, loose threads following a step behind.

@_add('chest', 'silkstep_chest')
def silkstep_chest(buf, sk):
    d = sk.d
    C = Chest(sk, RED, hem=1)
    cx = C.cx
    P = C.part
    n = len(C.rows)

    def wrap(x, y, i, x0, x1, g):
        k = (x - cx + i * 2 + 40) % 6 if d != 'up' else (cx - x + i * 2 + 40) % 6
        if i == n - 3:
            return (BONE, 5 if x == x0 else (2 if x == x1 else 4))            # the sash
        if k == 0 and i < n - 3:
            return (BONE, 4 if x <= cx else 3)                                # the bone edge of each winding
        s = 3 if x == x0 else (1 if x == x1 else 2)
        if k == 1:
            s = max(1, s - 1)
        if k == 5 and x0 < x < x1:
            s = 3
        return (RED, s)
    C.each(wrap)
    y0, x0, x1 = C.rows[0]
    if d == 'down':
        P.hline(cx - 1, cx + 1, y0, SKIN, 3)
        P.px(cx, y0 + 1, SKIN, 2)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=RED, start=0, end=0.46, dim=1, end_cuff=(BONE, 2, 0.06)))
    # the knot and its threads
    T = Buf(FW, FH)
    sy, sa, sb = C.rows[n - 3]
    if d == 'side':
        pts = [(sa - 1, 0, BONE, 4), (sa - 2, 1, BONE, 3), (sa - 3, 2, RED, 3), (sa - 3, 3, RED, 2), (sa - 4, 4, RED, 3),
               (sa - 2, 2, BONE, 4), (sa - 2, 3, BONE, 3), (sa - 3, 5, BONE, 3), (sa - 5, 5, RED, 2), (sa - 4, 6, BONE, 2)]
    else:
        e = sb + 1 if d == 'down' else sa - 1
        g = 1 if d == 'down' else -1
        pts = [(e, 0, BONE, 5), (e, 1, BONE, 4), (e + g, 1, BONE, 3), (e + g, 2, RED, 3), (e + g, 3, RED, 3), (e + g * 2, 4, RED, 2),
               (e + g * 2, 5, RED, 3), (e, 2, BONE, 4), (e, 3, BONE, 3), (e, 4, BONE, 4), (e + g, 5, BONE, 3), (e + g, 6, BONE, 2),
               (e + g * 3, 6, RED, 2)]
    for (x, dy, r_, s) in pts:
        if sy + dy <= FEET_Y - 4:
            T.px(x, sy + dy, r_, s)
    T.outline()
    blit_over(buf, T, sk)


_gloves('silkstep_gloves', ramp=RED, dim=1, start=0.68, claws=(STEEL, 5, 2, 'outer'), cuff=(BONE, 1, 0.05))

_legs('silkstep_legs', ramp=DARK, dim=1, belt=(BONE, 3, None),
      fx=lambda c: (RED, 2) if (c.row * 2 + c.u) % 6 == 0 else None)


def _tabi(part, sk, n, fx, fy, far):
    if sk.d == 'down':
        part.px(fx + (1 if n == 'L' else -1), fy - 1, INK, 1)
        part.px(fx + (1 if n == 'L' else -1), fy, INK, 1)
    elif sk.d == 'side':
        part.px(fx + 2, fy - 1, INK, 1)
        part.hline(fx - 1, fx + 1, fy - 3, RED, 3 if not far else 2)          # tied at the ankle
    if sk.d != 'side':
        part.hline(fx - 1, fx + 1, fy - 3, RED, 3)


_boots('silkstep_boots', ramp=DARK, dim=1, height=1, sole=(BONE, 3), post=_tabi)


# ======================================================================= Sporeskin
# Experimental. A coat of pale fibre; shelves of bracket fungus grow from the shoulders.

@_add('chest', 'sporeskin_chest')
def sporeskin_chest(buf, sk):
    d = sk.d
    C = Chest(sk, BONE, hem=2)
    C.hang(4, grow=lambda i: 0 if i < 2 else 1)
    cx = C.cx
    P = C.part
    last = len(C.rows) - 1

    def fibre(x, y, i, x0, x1, g):
        k = (x * 5 + 2) % 7
        if i == last and k in (0, 3, 5):
            return 'erase'                                       # shaggy hem
        s = 4
        if x == x0:
            s = 5
        elif x >= x1:
            s = 2
        if k in (1, 4) and x0 < x < x1:
            s = 3 if (y + k) % 3 else 2                          # hanging fibres
        if i >= last - 1:
            s = max(1, s - 1)
        if (x * 7 + y * 11) % 23 == 0:
            return (GRASS, 5)                                    # a spore taking
        return (BONE, s)
    C.each(fibre)
    y0, x0, x1 = C.rows[0]
    if d == 'down':
        for i in range(1, last - 3):
            P.px(cx, C.row(i)[0], BONE, 1 if i % 2 else 2)
        P.px(cx, y0, SKIN, 2)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=BONE, start=0, end=0.80, fx=lambda c: (BONE, c.s - 1) if c.y % 3 == 0 else None,
                            end_cuff=(BONE, -2, 0.05)))

    def shelf(part, x, y, w, sgn):
        """One bracket: banded on top, pale underneath, growing sideways."""
        for k in range(w):
            xx = x + sgn * k
            part.px(xx, y, RUST if k % 2 == 0 else BURLAP, 3 if k % 2 == 0 else 4)
            if k < w - 1:
                part.px(xx, y + 1, BONE, 5 if sgn < 0 else 3)
        part.px(x + sgn * (w - 1), y, BONE, 5)

    def brackets(part, y0, x0, x1, cx, d):
        if d == 'side':
            shelf(part, cx - 2, y0 - 1, 4, -1)
            shelf(part, cx - 2, y0 + 2, 3, -1)
            shelf(part, cx + 2, y0 + 1, 3, 1)
            return
        flip = d == 'up'
        l, r = (x0, x1) if not flip else (x1, x0)
        g = -1 if not flip else 1
        shelf(part, l, y0 - 1, 6, g)
        shelf(part, l + g, y0 + 2, 4, g)
        shelf(part, r, y0, 5, -g)
        shelf(part, r - g, y0 + 3, 3, -g)
    shoulder_part(buf, sk, brackets)


_gloves('sporeskin_gloves', ramp=BONE, start=0.60, frill=(GRASS, 4), flare=1,
        fx=lambda c: (BONE, c.s - 2) if c.y % 2 == 0 else None)


def _rot(c):
    k = (c.x * 7 + c.y * 5) % 11
    if k == 0:
        return (GRASS, 5)
    if k == 4:
        return (BONE, 4)
    return None


_legs('sporeskin_legs', ramp=DIRT, dim=1, fx=_rot, belt=(BONE, 3, None))


def _rootwrap(part, sk, n, fx, fy, far):
    s = 4 if not far else 3
    if sk.d == 'side':
        part.px(fx + 4, fy, KHAKI, s)
        part.px(fx - 2, fy - 1, KHAKI, s - 1)
        part.px(fx + 1, fy - 1, KHAKI, s)
        part.px(fx + 2, fy - 2, KHAKI, s - 1)
    else:
        e = -1 if n == 'L' else 1
        part.px(fx + e * 3, fy, KHAKI, s)
        part.px(fx - e, fy - 1, KHAKI, s)
        part.px(fx, fy - 2, KHAKI, s - 1)


_boots('sporeskin_boots', ramp=DIRT, dim=1, height=3, sole=(DIRT, 1), post=_rootwrap,
       fx=lambda c: (KHAKI, 4 if c.u == 0 else 3) if (c.row + c.u) % 2 == 0 else None)


# ======================================================================= Stillwater
# Mirror. Plates of black glass, every edge catching teal.

def _glass(x, y, x0, x1):
    if x == x0:
        return (DARK, 3)
    if x >= x1:
        return (DARK, 1)
    return (DARK, 2) if (x + y) % 5 == 0 else (DARK, 1)


@_add('chest', 'stillwater_chest')
def stillwater_chest(buf, sk):
    d = sk.d
    C = Chest(sk, DARK, hem=2)
    C.hang(4, grow=lambda i: 1)
    cx = C.cx
    P = C.part
    nrow = len(C.rows)

    def plates(x, y, i, x0, x1, g):
        z = [0, 1, 2, 1][(x - cx + 40) % 4]
        # the hem is cut into points
        if i >= nrow - 2 and (i - (nrow - 3)) > 2 - z:
            return 'erase'
        if i >= 2 and (i + z) % 4 == 0:
            return (PORTAL, 4 if x <= cx else 3)                 # the lit lower edge of a row of plates
        if i >= 2 and (i + z) % 4 == 1 and (x - cx) % 4 == 2:
            return (DARK, 4)                                     # a glint on the plate below
        return _glass(x, y, x0, x1)
    C.each(plates)
    y0, x0, x1 = C.rows[0]
    if d == 'down':
        P.px(cx, y0, PORTAL, 5)
        P.px(cx - 1, y0, PORTAL, 3)
        P.px(cx + 1, y0, PORTAL, 2)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=DARK, start=0, end=0.80, dim=2,
                            fx=lambda c: (PORTAL, 3) if 0.40 < c.t < 0.47 else ((DARK, 4) if c.u == 0 and 0.15 < c.t < 0.22 else None)))

    def shards(part, y0, x0, x1, cx, d):
        # a blade of glass standing off each shoulder
        sides = [(cx - 2, -1)] if d == 'side' else [(x0, -1), (x1, 1)]
        for bx, g in sides:
            for (k, dy0, dy1) in ((0, 0, 2), (1, 0, 2), (2, -1, 2), (3, -1, 1), (4, -2, 0), (5, -3, -1), (6, -4, -3)):
                for yy in range(y0 + dy0, y0 + dy1 + 1):
                    part.px(bx + g * k, yy, DARK, 1 if g > 0 else 2)
                part.px(bx + g * k, y0 + dy0, PORTAL, 5 if g < 0 else 3)
            part.px(bx + g * 2, y0 + 1, DARK, 4)
    shoulder_part(buf, sk, shards)


_gloves('stillwater_gloves', ramp=DARK, dim=1, start=0.60, tip=(PORTAL, 4), gloss=4)

_legs('stillwater_legs', ramp=DARK, dim=1, belt=(DARK, 1, PORTAL),
      fx=lambda c: (DARK, 4) if (c.row + (1 if c.u == 1 else 0)) % 3 == 0 else None)

_boots('stillwater_boots', ramp=DARK, dim=1, height=3, gloss=4, sole=(PORTAL, 3), cuff=(DARK, 1))


# ======================================================================= Barkplate
# Thorns. Slabs of bark lapped like plate, a ringed boss, shoulders as wide as a trunk.

def _bark(x, y, x0, x1, top=False):
    s = 2
    if x == x0:
        s = 3
    elif x >= x1:
        s = 1
    if top:
        s = min(5, s + 1)
    if (x * 3 + y) % 4 == 0 and x0 < x < x1 and not top:
        return (DIRT, 1)                                         # furrows in the bark
    return (WOOD, s)


@_add('chest', 'barkplate_chest')
def barkplate_chest(buf, sk):
    d = sk.d
    C = Chest(sk, WOOD, hem=2, widen=1)
    cx = C.cx
    P = C.part
    n = len(C.rows)

    def slabs(x, y, i, x0, x1, g):
        top = i % 3 == 0                                         # each slab laps the one below
        if i % 3 == 2 and x0 < x < x1:
            return (WOOD, 1)
        return _bark(x, y, x0, x1, top)
    C.each(slabs)
    y0, x0, x1 = C.rows[0]
    if d == 'down':
        # the boss: a round of heartwood, ringed
        by_ = C.row(3)[0]
        for (dx, dy, r_, s) in ((-1, -1, WOOD, 5), (0, -1, WOOD, 5), (1, -1, WOOD, 4),
                                (-2, 0, WOOD, 5), (-1, 0, RUST, 3), (0, 0, WOOD, 4), (1, 0, RUST, 3), (2, 0, WOOD, 3),
                                (-2, 1, WOOD, 4), (-1, 1, WOOD, 4), (0, 1, RUST, 2), (1, 1, WOOD, 4), (2, 1, WOOD, 3),
                                (-1, 2, WOOD, 3), (0, 2, WOOD, 3), (1, 2, WOOD, 2)):
            P.px(cx + dx, by_ + dy, r_, s)
        P.px(C.row(6)[1] + 1, C.row(6)[0], GRASS, 3)             # moss in a crack
        P.px(C.row(7)[1] + 1, C.row(7)[0], GRASS, 2)
    elif d == 'up':
        for i in range(1, n - 1):
            P.px(cx, C.row(i)[0], DIRT, 1)
        P.px(cx + 2, C.row(4)[0], GRASS, 3)
        P.px(cx + 3, C.row(4)[0], GRASS, 4)
        P.px(cx - 3, C.row(1)[0], KHAKI, 4)                      # a root across the back
        P.px(cx - 2, C.row(2)[0], KHAKI, 4)
        P.px(cx - 1, C.row(3)[0], KHAKI, 3)
    C.done(buf)

    def logs(part, y0, x0, x1, cx, d):
        # each shoulder is a short length of log lying across it, end grain outward
        if d == 'side':
            for dy in range(-1, 3):
                for x in range(cx - 3, cx + 3):
                    r_, s = _bark(x, y0 + dy, cx - 3, cx + 2, dy == -1)
                    part.px(x, y0 + dy, r_, s)
            for (dx, dy, s) in ((-1, 0, 5), (0, 0, 4), (-1, 1, 4), (0, 1, 3)):
                part.px(cx + dx, y0 + dy, WOOD, s)
            part.px(cx - 1, y0 + 1, RUST, 3)
            part.px(cx - 2, y0 - 2, GRASS, 3)
            part.px(cx - 1, y0 - 2, GRASS, 4)
            return
        for g, bx in ((-1, x0 + 1), (1, x1 - 1)):
            for dy in range(-1, 3):
                for k in range(0, 6):
                    x = bx + g * k
                    a, b = (bx - 5, bx) if g < 0 else (bx, bx + 5)
                    r_, s = _bark(x, y0 + dy, a, b, dy == -1)
                    part.px(x, y0 + dy, r_, s)
            ex = bx + g * 5
            part.px(ex, y0, WOOD, 5 if g < 0 else 4)             # the cut end
            part.px(ex, y0 + 1, WOOD, 4 if g < 0 else 3)
            part.px(ex - g, y0, RUST, 3)
            part.px(bx + g * 2, y0 - 2, GRASS, 4 if g < 0 else 3)
            part.px(bx + g * 3, y0 - 2, GRASS, 3)
    shoulder_part(buf, sk, logs)


_gloves('barkplate_gloves', ramp=WOOD, dim=1, start=0.46, bulk=(0.46, 0.86, 1), flare=1,
        fx=lambda c: (DIRT, 1) if c.y % 3 == 0 and c.t < 0.86 else ((DIRT, 2) if c.t >= 0.86 else None))


def _root_greave(c):
    if c.row == 0:
        return (DIRT, c.s - 1)
    if (c.row + c.u) % 3 == 0:
        return (KHAKI, 4 if c.u == 0 else 3)                     # root wound round the bark
    return None


_legs('barkplate_legs', ramp=WOOD, dim=1, fx=_root_greave, pelvis=DIRT, pelvis_dim=1, belt=(KHAKI, 3, None),
      wide=[(0.18, 1.0, True)])


def _stump(part, sk, n, fx, fy, far):
    s = 0 if not far else 1
    if sk.d == 'side':
        a, b = fx - 2, fx + 3
        for y in (fy - 2, fy - 1, fy):
            for x in range(a, b + 1):
                r_, sh = _bark(x, y, a, b)
                part.px(x, y, r_, max(1, sh - s))
        part.px(a - 1, fy, KHAKI, 3 - s)
        part.px(b + 1, fy, KHAKI, 4 - s)
        part.px(b + 2, fy, KHAKI, 3 - s)
    else:
        a, b = (fx - 3, fx + 1) if n == 'L' else (fx - 1, fx + 3)
        for y in (fy - 2, fy - 1, fy):
            for x in range(a, b + 1):
                r_, sh = _bark(x, y, a, b)
                part.px(x, y, r_, sh)
        e = a - 1 if n == 'L' else b + 1
        part.px(e, fy, KHAKI, 4 if n == 'L' else 3)
        part.px(fx, fy, KHAKI, 3)


_boots('barkplate_boots', ramp=WOOD, dim=1, height=2, wide=True, sole=(WOOD, 1), post=_stump,
       fx=lambda c: (DIRT, 1) if (c.x + c.y) % 3 == 0 else None)


# ======================================================================= Gatewright
# Void. A mason's mantle of dressed slate, a keystone at the throat, violet in the joints.

def _masonry(x, y, i, x0, x1, cx):
    """Courses two rows deep with staggered joints."""
    course, sub = i // 2, i % 2
    s = 3 if sub == 0 else 2
    if x == x0:
        s = min(5, s + 1)
    elif x >= x1:
        s = 1
    if sub == 1 and (x - cx + course * 2 + 40) % 4 == 0:
        return (VOID, 4) if (x + course) % 3 == 0 else (STONE, 1)
    return (STONE, s)


@_add('chest', 'gatewright_chest')
def gatewright_chest(buf, sk):
    d = sk.d
    C = Chest(sk, STONE, hem=1)
    cx = C.cx
    C.each(lambda x, y, i, x0, x1, g: (STONE, max(1, g[1] - 2)))
    wy = C.row(len(C.rows) - 2)[0]
    C.part.hline(C.row(len(C.rows) - 2)[1], C.row(len(C.rows) - 2)[2], wy, LEATHER, 2)
    if d == 'down':
        C.part.px(cx, wy, VOID, 5)
    C.done(buf)
    arm_cover(buf, sk, dict(ramp=STONE, start=0, end=0.80, dim=2))

    def mantle(part, y0, x0, x1, cx, d):
        ext = [1, 2, 3, 3, 3, 3, 2]
        if d == 'side':
            ext = [0, 1, 1, 2, 2, 2, 1]
            x0, x1 = cx - 3, cx + 2
        rows = [(y0 + i, x0 - e, x1 + e) for i, e in enumerate(ext)]
        for i, (y, a, b) in enumerate(rows):
            for x in range(a, b + 1):
                r_, s = _masonry(x, y, i, a, b, cx)
                part.px(x, y, r_, s)
        ly, la, lb = rows[-1]
        for x in range(la, lb + 1):
            part.px(x, ly, STONE, 1)                             # the heavy lower edge
        if d == 'down':
            # the keystone, wide at the top
            for (dy, hw) in ((1, 2), (2, 2), (3, 1), (4, 1)):
                for x in range(cx - hw, cx + hw + 1):
                    s = 5 if x < cx else 4
                    if x == cx + hw or dy == 4:
                        s = 3
                    part.px(x, y0 + dy, BONE, s)
            part.px(cx - 3, y0 + 1, VOID, 5)
            part.px(cx + 3, y0 + 1, VOID, 4)
            part.px(cx - 3, y0 + 2, VOID, 4)
            part.px(cx + 3, y0 + 2, VOID, 3)
            part.px(cx - 2, y0 + 3, VOID, 4)
            part.px(cx + 2, y0 + 3, VOID, 3)
            part.px(cx, y0 + 5, VOID, 5)
        elif d == 'up':
            for i in range(1, 6):
                part.px(cx, y0 + i, VOID, 4 if i % 2 else 3)     # light down the back joint
        else:
            part.rect(cx + 2, y0 + 1, cx + 3, y0 + 3, BONE, 4)
            part.px(cx + 3, y0 + 3, BONE, 3)
            part.px(cx + 1, y0 + 2, VOID, 4)
    shoulder_part(buf, sk, mantle)


_gloves('gatewright_gloves', ramp=STONE, dim=1, start=0.62, flare=1, cuff=(BONE, 0, 0.05),
        claws=(BRASS, 5, 2, 'outer'), fx=lambda c: (BRASS, 3) if 0.80 < c.t < 0.86 else None)


def _robe(x, y, i, x0, x1, last, d):
    if d == 'down' and x == CX and i >= 2:
        return 'erase'                                           # split for walking
    if d == 'side' and x == x1 and i >= 3:
        return 'erase'
    if last:
        return (VOID, 4) if (x % 3 == 0) else (STONE, 1)
    s = 2
    if x == x0:
        s = 3
    elif x >= x1:
        s = 1
    if (x - CX) % 3 == 0 and i > 0:
        s = max(1, s - 1)                                        # deep folds
    return (STONE, s)


_legs('gatewright_legs', ramp=STONE, dim=2, pelvis_dim=1, belt=(LEATHER, 2, VOID),
      skirt=dict(n=7, ramp=STONE, grow=lambda i: 0 if i < 3 else 1, fx=_robe, max_y=FEET_Y - 2))

_boots('gatewright_boots', ramp=LEATHER, dim=1, height=2, toe=(STONE, 4), sole=(STONE, 1), thick=True, wide=True)


# ======================================================================= Chronicler
# Fortune. One robe: the day half gold on cream, the night half indigo and starred.

def _day_side(x, cx, d):
    return (x < cx) if d != 'up' else (x > cx)


def _night_px(x, y, lit):
    if (x * 7 + y * 13) % 19 == 0:
        return (EYEWHITE, 5)                                     # a star
    if (x * 5 + y * 3) % 23 == 0:
        return (BLUE, 4)
    return (BLUE, 2 if lit else 1)


@_add('chest', 'chronicler_chest')
def chronicler_chest(buf, sk):
    d = sk.d
    C = Chest(sk, LINEN, hem=2)
    C.hang(5, grow=lambda i: 0 if i < 2 else 1)
    cx = C.cx
    P = C.part
    n = len(C.rows)
    sash = 7

    def robe(x, y, i, x0, x1, g):
        day = _day_side(x, cx, d)
        if d == 'side':
            day = x < x1 - 1
        if x == cx and d != 'side':
            return (BRASS, 4 if i % 2 == 0 else 3)               # the seam between them, in gold
        if i == sash:
            return (BLUE, 2) if day else (BRASS, 4)              # the sash changes sides
        if i == n - 1:
            return (BRASS, 3) if day else (EYEWHITE, 3)
        if day:
            s = 4 if x == x0 else 3
            if x == x1:
                s = 2
            if (x - cx + i) % 4 == 0 and i > 0:
                return (BRASS, 4)                                # rays of the sun, stitched
            return (LINEN, s)
        return _night_px(x, y, x == x0)
    C.each(robe)
    y0, x0, x1 = C.rows[0]
    if d != 'side':
        # a standing collar: half a sun
        P.hline(cx - 4, cx + 4, y0, BRASS, 4)
        P.hline(cx - 5, cx - 4, y0 - 1, BRASS, 5)
        P.hline(cx + 4, cx + 5, y0 - 1, BRASS, 3)
    else:
        P.hline(x0 - 1, x1 + 1, y0, BRASS, 4)
        P.px(x0 - 2, y0 - 1, BRASS, 5)
        P.px(x1 + 2, y0 - 1, BRASS, 3)
    C.done(buf)

    def sleeve(c):
        day = (c.n == 'L') != (c.d == 'up') if c.d != 'side' else True
        if c.t > 0.70:
            return (BRASS, 4 if c.u == 0 else 3)                 # gold cuff on both
        if day:
            return (LINEN, c.s)
        return _night_px(c.x, c.y, c.u == 0)
    # wide hanging sleeves
    arm_cover(buf, sk, dict(ramp=LINEN, start=0, end=0.78, fx=sleeve, bulk=(0.40, 0.78, 1)))


def _chron_glove(c):
    day = (c.n == 'L') != (c.d == 'up') if c.d != 'side' else (c.n == 'R')
    if c.t < 0.74:
        return (BRASS, 4 if c.u == 0 else 3)
    return (LINEN, c.s) if day else (BLUE, max(1, c.s - 2))


_gloves('chronicler_gloves', ramp=LINEN, start=0.66, fx=_chron_glove, flare=1)

_legs('chronicler_legs', ramp=BLUE, dim=2, belt=(BRASS, 4, None),
      fx=lambda c: (EYEWHITE, 5) if (c.x * 7 + c.y * 13) % 19 == 0 else ((BRASS, 4) if c.last else None))


def _slipper(part, sk, n, fx, fy, far):
    s = 4 if not far else 3
    if sk.d == 'side':
        part.erase(fx - 1, fy - 2)
        part.erase(fx, fy - 2)
        part.px(fx + 4, fy - 2, LINEN, s)                        # the toe curls up
        part.px(fx + 3, fy - 1, LINEN, s)
        part.px(fx + 1, fy - 2, BRASS, s)
    elif sk.d == 'down':
        part.px(fx, fy - 2, BRASS, 4)
        part.px(fx, fy - 3, LINEN, 4)


_boots('chronicler_boots', ramp=LINEN, height=0, sole=(BRASS, 3), post=_slipper)


# ======================================================================= Fallowfield
# Survivor. Pressed chaff in thatched tiers, like a rain cape made of the field itself.

def _chaff(x, y, tip=False):
    k = (x * 5 + 1) % 7
    r_, s = STRAW, 4
    if k in (0, 4):
        r_, s = KHAKI, 4
    elif k == 2:
        s = 5
    elif k == 5:
        s = 3
    if tip:
        s -= 1
    return (r_, s)


@_add('chest', 'fallowfield_chest')
def fallowfield_chest(buf, sk):
    d = sk.d
    C = Chest(sk, STRAW, hem=2, widen=1)
    C.hang(5, grow=lambda i: 1 if i < 3 else 2)
    cx = C.cx
    P = C.part
    n = len(C.rows)
    tier_end = (6, n - 1)

    def thatch(x, y, i, x0, x1, g):
        if i in tier_end:
            if (x * 3 + i) % 4 == 0:
                return 'erase'                                   # ragged ends of each tier
            return _chaff(x, y, True)
        if i - 1 in tier_end:
            return (BURLAP, 2 if x > x0 else 3)                  # shadow under the tier above
        r_, s = _chaff(x, y)
        if x >= x1:
            s = max(1, s - 2)
        return (r_, s)
    C.each(thatch)
    ly, lx0, lx1 = C.rows[-1]
    for x in range(lx0, lx1 + 1):
        if (x * 5 + 2) % 4 == 0:
            P.px(x, ly + 1, STRAW, 3)                            # long straws below the hem
    C.done(buf)

    def cape(part, y0, x0, x1, cx, d):
        ext = [1, 2, 3, 4] if d != 'side' else [0, 1, 2, 2]
        if d == 'side':
            x0, x1 = cx - 3, cx + 2
        for i, e in enumerate(ext):
            a, b = x0 - e, x1 + e
            for x in range(a, b + 1):
                r_, s = _chaff(x, y0 + i, i == 3)
                if x == a:
                    s = min(5, s + 1)
                elif x == b:
                    s = max(1, s - 2)
                if i == 3 and (x * 3) % 4 == 1:
                    continue
                part.px(x, y0 + i, r_, s)
        a, b = x0 - ext[-1], x1 + ext[-1]
        for x in range(a, b + 1):
            if (x * 3) % 4 == 2:
                part.px(x, y0 + 4, STRAW, 3)
        part.hline(cx - 2, cx + 2, y0, BURLAP, 2)                # the cord at the neck
    shoulder_part(buf, sk, cape)


_gloves('fallowfield_gloves', ramp=KHAKI, start=0.60, flare=1, cuff=(STRAW, 1, 0.05),
        fx=lambda c: (WOOD, 2) if (c.x + c.y) % 2 == 0 and c.t > 0.68 else None)

_legs('fallowfield_legs', ramp=BURLAP, belt=(STRAW, 3, None),
      fx=lambda c: (DIRT, 2) if c.u == 1 else ((STRAW, 4) if c.u == 0 and c.row % 2 == 0 else None))

_boots('fallowfield_boots', ramp=BONE, dim=1, height=2, sole=(KHAKI, 2), cuff=(STRAW, 0), turn=1,
       fx=lambda c: (BONE, 2) if c.row == 1 and c.u > 0 else None)


# ======================================================================= Rootbound
# The First Arch. Old stone held together by pale root, teal in every seam.

def _old_stone(x, y, x0, x1):
    s = 3
    if x == x0:
        s = 4
    elif x >= x1:
        s = 1
    elif x == x1 - 1:
        s = 2
    if (x * 7 + y * 5) % 13 == 0:
        s = max(1, s - 1)
    return (STONE, s)


@_add('chest', 'rootbound_chest')
def rootbound_chest(buf, sk):
    d = sk.d
    C = Chest(sk, STONE, hem=2, widen=1)
    cx = C.cx
    P = C.part
    n = len(C.rows)
    C.each(lambda x, y, i, x0, x1, g: _old_stone(x, y, x0, x1))
    y0, x0, x1 = C.rows[0]
    if d != 'side':
        g = 1 if d == 'down' else -1
        # the seam: a crack of teal light forking down the plate
        seam = [(0, 1), (0, 2), (-1, 3), (-1, 4), (0, 5), (1, 6), (1, 7), (2, 4), (3, 3), (-2, 6), (-3, 7)]
        for k, (dx, i) in enumerate(seam):
            if i < n:
                P.px(cx + dx * g, C.row(i)[0], PORTAL, 5 if k in (2, 3) else (4 if k < 7 else 3))
        # roots lashed across it
        for i in range(1, n - 1):
            y, a, b = C.rows[i]
            x = a + (i - 1) * 2 if g > 0 else b - (i - 1) * 2
            for xx in (x, x + g):
                if a <= xx <= b and P.get(xx, y) and P.get(xx, y)[0] != PORTAL:
                    P.px(xx, y, BONE, 4 if xx == x else 2)
        wy, wa, wb = C.rows[n - 3]
        for x in range(wa, wb + 1):
            if P.get(x, wy)[0] != PORTAL:
                P.px(x, wy, BONE, 4 if (x % 3) else 2)            # a girdle of root
    else:
        for i in range(1, n - 1):
            y, a, b = C.rows[i]
            P.px(b, y, PORTAL, 4 if i % 2 else 3) if i in (2, 3, 5) else None
            P.px(a + (i % 3), y, BONE, 4)
        wy, wa, wb = C.rows[n - 3]
        P.hline(wa, wb, wy, BONE, 3)
    C.done(buf)
    # the tabard: a narrow fall of stone-grey cloth, front and back
    T = Buf(FW, FH)
    ly = C.rows[-1][0]
    a, b = (cx - 2, cx + 2) if d != 'side' else (cx + 1, cx + 2)
    rows = drape_rows(sk, ly, a, b, 5, grow=0, follow=False)
    for i, (y, ta, tb) in enumerate(rows):
        for x in range(ta, tb + 1):
            T.px(x, y, STONE, 2 if x == ta else 1)
        if d != 'side':
            T.px(cx, y, PORTAL, 4 if i % 2 == 0 else 2)
    if rows and d != 'side':
        y = rows[-1][0]
        T.px(cx - 2, y + 1, BONE, 4)
        T.px(cx, y + 1, BONE, 3)
        T.px(cx + 2, y + 1, BONE, 3)
    if d == 'side':
        back = drape_rows(sk, ly, cx - 3, cx - 2, 5, grow=0, follow=False)
        for (y, ta, tb) in back:
            T.px(ta, y, STONE, 2)
            T.px(tb, y, STONE, 1)
    T.outline()
    blit_over(buf, T, sk)
    arm_cover(buf, sk, dict(ramp=STONE, start=0, end=0.44, dim=1,
                            fx=lambda c: (BONE, 4) if 0.30 < c.t < 0.38 else None))

    def pauldrons(part, y0, x0, x1, cx, d):
        # slabs of stone on the shoulders, roots climbing out of them like antlers
        if d == 'side':
            for dy in range(-2, 3):
                for x in range(cx - 3, cx + 3):
                    r_, s = _old_stone(x, y0 + dy, cx - 3, cx + 2)
                    part.px(x, y0 + dy, r_, min(5, s + (1 if dy == -2 else 0)))
            part.hline(cx - 3, cx + 2, y0 + 2, STONE, 1)
            part.px(cx - 1, y0, PORTAL, 5)
            part.px(cx, y0 + 1, PORTAL, 3)
            for (dx, dy, s) in ((-2, -3, 4), (-3, -4, 4), (-3, -5, 3), (-4, -6, 4), (0, -3, 3), (0, -4, 4), (1, -5, 3)):
                part.px(cx + dx, y0 + dy, BONE, s)
            return
        for g, bx in ((-1, x0 + 1), (1, x1 - 1)):
            # the outer edge is set from the centre line, so the slabs are as wide on a slight body
            ex = cx + g * 9
            a, b = (ex, bx) if g < 0 else (bx, ex)
            for dy in range(-2, 3):
                for x in range(a + (1 if dy == -2 and g < 0 else 0), b + 1 - (1 if dy == -2 and g > 0 else 0)):
                    r_, s = _old_stone(x, y0 + dy, a, b)
                    part.px(x, y0 + dy, r_, min(5, s + (1 if dy == -2 else 0)))
            part.hline(a, b, y0 + 2, STONE, 1)
            part.px(ex - g * 3, y0 - 1, PORTAL, 5)               # teal in the joint
            part.px(ex - g * 2, y0, PORTAL, 4)
            part.px(ex - g * 2, y0 + 1, PORTAL, 3)
            # roots climb out of the stone: one long, curling in at the tip, and a short one
            for (k, dy, s) in ((0, -3, 4), (-1, -4, 4), (-1, -5, 3), (-1, -6, 4), (-1, -7, 4), (0, -8, 3),
                               (1, -3, 3), (1, -4, 4), (2, -3, 2), (0, -5, 3)):
                part.px(ex - g * k, y0 + dy, BONE, s if g < 0 else max(2, s - 1))
            part.px(ex, y0 + 1, BONE, 4)
            part.px(ex - g, y0 + 2, BONE, 3)
            part.px(ex - g * 4, y0 - 2, BONE, 4)
    shoulder_part(buf, sk, pauldrons)


def _rootglass(c):
    k = (c.x + c.y) % 3
    return (PORTAL, 5 if k == 0 and c.u == 0 else (4 if k == 0 else (2 if k == 2 else 3)))


_gloves('rootbound_gloves', ramp=PORTAL, start=0.48, fx=_rootglass, bulk=(0.48, 0.70, 1), flare=1,
        claws=(PORTAL, 5, 1, True))


def _heartwood(c):
    if c.row == 0:
        return (STONE, c.s - 2)
    if c.row in (1, 4):
        return (BONE, 4 if c.u == 0 else 3)                      # bound at knee and ankle
    if c.u == 1:
        return (RUST, 4)                                         # the pale heart of the grain
    return (RUST, c.s - 1)


_legs('rootbound_legs', ramp=RUST, fx=_heartwood, pelvis=STONE, pelvis_dim=2, belt=(BONE, 3, PORTAL),
      wide=[(0.18, 1.0, True)])

_boots('rootbound_boots', ramp=STONE, dim=1, height=2, wide=True, sole=(STONE, 1), thick=True,
       fx=lambda c: (BONE, 4 if c.u == 0 else 3) if (c.row + c.u) % 2 == 0 else None,
       post=lambda part, sk, n, fx, fy, far: part.px(fx + (1 if sk.d == 'side' else 0), fy - 2, BONE, 4 if not far else 3))
