"""Cosmetics: trophy pieces won from the keepers and mini-bosses, or found
in treasure. They are character layers like armor, worn at the mirror in
one slot each (hat, mask or back) and taking that slot over.

Head pieces are pictures in the same frame as the armor helmets
(armor_helms.py: 25 columns, the head's left edge at column 6, its centre
line at 12, row 0 the crown of the skull, row 11 the chin), but drawn with a
few shape calls instead of typed out pixel by pixel, so each is a handful of
lines: a crown, a brim, a band and what makes it itself. Light comes from
the upper left as everywhere else. Masks are not seen from behind.

Back pieces (capes and banners) hang from the shoulders, behind the body
from the front, over it from behind, and swing with the walk.

    COSMETICS = [dict(id, name, kind, source), ...]
    draw(buf, sk, id)
"""
import math
from core import *
from character import *
from armor_lib import stamp_helm

W = 25


class Canvas:
    """Rows top..bottom (relative to the crown of the skull), 25 columns."""

    def __init__(self, top, bottom):
        self.top, self.bottom = top, bottom
        self.g = [['.'] * W for _ in range(bottom - top + 1)]

    def px(self, x, y, ch):
        x, y = int(round(x)), int(round(y))
        if 0 <= x < W and self.top <= y <= self.bottom:
            self.g[y - self.top][x] = ch

    def rect(self, x0, y0, x1, y1, ch):
        for y in range(int(y0), int(y1) + 1):
            for x in range(int(x0), int(x1) + 1):
                self.px(x, y, ch)

    def hline(self, x0, x1, y, ch):
        self.rect(min(x0, x1), y, max(x0, x1), y, ch)

    def lit(self, x0, y0, x1, y1, chars='Aab'):
        """A block lit from the upper left: lit top and left edge, dark bottom and right."""
        hi, mid, lo = chars
        for y in range(int(y0), int(y1) + 1):
            for x in range(int(x0), int(x1) + 1):
                ch = mid
                if y == y0 or x == x0:
                    ch = hi
                if y == y1 or x == x1:
                    ch = lo
                self.px(x, y, ch)

    def dome(self, cx, cy, rx, ry, chars='Aab', top_only=False):
        hi, mid, lo = chars
        for y in range(int(cy - ry) - 1, int(cy + ry) + 2):
            if top_only and y > cy:
                continue
            for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
                dx, dy = (x - cx) / max(0.01, rx), (y - cy) / max(0.01, ry)
                if dx * dx + dy * dy > 1.0:
                    continue
                lit = -dx * 0.6 - dy * 0.8
                self.px(x, y, hi if lit > 0.45 else lo if lit < -0.35 else mid)

    def line(self, x0, y0, x1, y1, ch):
        n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        for i in range(n + 1):
            t = i / max(1, n)
            self.px(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, ch)

    def H(self):
        return (-6, self.top, [''.join(r) for r in self.g])


def helm(legend, down, side, up=None, up_sub=None, **extra):
    """down(c, front=True) / side(c) draw into a Canvas each; returns a template."""
    T = dict(legend=legend)
    T['down'] = [down]
    T['side'] = [side]
    if up is not None:
        T['up'] = up
    if up_sub:
        T['up_sub'] = up_sub
    T.update(extra)
    return T


def C(top, bottom, fn):
    c = Canvas(top, bottom)
    fn(c)
    return c.H()


def three(ramp, base=3):
    return {'A': (ramp, base + 1), 'a': (ramp, base), 'b': (ramp, base - 1), 'c': (ramp, max(1, base - 2))}


def two(ramp, base=3, keys='Dde'):
    return {keys[0]: (ramp, base + 1), keys[1]: (ramp, base), keys[2]: (ramp, base - 1)}


def L(*parts, **single):
    d = {}
    for p in parts:
        d.update(p)
    for k, v in single.items():
        d[k] = v
    return d


T = {}

# =============================================================== the keepers' trophies

# The Tallyman: a tall black stovepipe hat, the band notched with white tallies
T['tally_hat'] = helm(L(three(DARK, 3), X=(BONE, 5), x=(BONE, 3)),
    C(-9, 1, lambda c: (c.lit(8, -9, 16, -1, 'Aab'), c.hline(8, 16, -2, 'x'),
                        [c.px(x, -2, 'X') for x in (9, 11, 13, 15)], c.lit(4, 0, 20, 1, 'abc'))),
    C(-9, 1, lambda c: (c.lit(7, -9, 15, -1, 'Aab'), c.hline(7, 15, -2, 'x'),
                        [c.px(x, -2, 'X') for x in (8, 10, 12, 14)], c.lit(3, 0, 20, 1, 'abc'))))

# The Brood Sow: a hide mask with a snout and two pairs of tusks
T['tusk_mask'] = helm(L(three(LEATHER, 3), X=(BONE, 5), x=(BONE, 3), k=(INK, 0)),
    C(4, 11, lambda c: (c.lit(7, 4, 17, 9, 'Aab'), c.px(9, 6, 'k'), c.px(15, 6, 'k'), c.lit(10, 8, 14, 10, 'aab'),
                        c.px(11, 9, 'k'), c.px(13, 9, 'k'), c.px(8, 10, 'X'), c.px(8, 9, 'x'), c.px(16, 10, 'X'), c.px(16, 9, 'x'),
                        c.px(9, 11, 'X'), c.px(15, 11, 'X'))),
    C(4, 11, lambda c: (c.lit(11, 4, 17, 9, 'Aab'), c.px(15, 6, 'k'), c.lit(16, 7, 19, 9, 'aab'), c.px(19, 8, 'k'),
                        c.px(17, 10, 'X'), c.px(18, 11, 'X'), c.px(16, 10, 'x'))),
    up=[])

# The Weathervane: a copper crest, an arrow over the crown and the four letters
T['vane_crest'] = helm(L(three(RUST, 3), X=(BRASS, 5), x=(BRASS, 3)),
    C(-8, 1, lambda c: (c.dome(12, 0, 6, 2.5, 'Aab', True), c.line(12, -1, 12, -6, 'x'), c.line(7, -6, 17, -6, 'X'),
                        c.px(17, -7, 'X'), c.px(18, -6, 'X'), c.px(17, -5, 'X'), c.px(7, -7, 'x'), c.px(7, -5, 'x'))),
    C(-8, 1, lambda c: (c.dome(11, 0, 6, 2.5, 'Aab', True), c.line(11, -1, 11, -6, 'x'), c.line(6, -6, 17, -6, 'X'),
                        c.px(17, -7, 'X'), c.px(18, -6, 'X'), c.px(17, -5, 'X'))))

# The Grafter: a veil of bark strips hanging over the face, a leaf through it
T['grafters_veil'] = helm(L(three(WOOD, 3), G=(GREEN, 5), g=(GREEN, 3)),
    C(2, 12, lambda c: ([c.rect(x, 2 + (x % 3), x, 11 - (x % 2), 'a' if x % 2 else 'b') for x in range(6, 19, 2)],
                        c.hline(6, 18, 2, 'A'), c.px(10, 7, 'G'), c.px(11, 7, 'g'))),
    C(2, 12, lambda c: ([c.rect(x, 2 + (x % 3), x, 11 - (x % 2), 'a' if x % 2 else 'b') for x in range(11, 19, 2)],
                        c.hline(11, 18, 2, 'A'), c.px(16, 7, 'G'))),
    up=[])

# The Leech: a slick green hood, a ring of little teeth round the face
T['pond_hood'] = helm(L(three(GREEN, 3), X=(BONE, 5), k=(INK, 1)),
    C(-2, 11, lambda c: (c.dome(12, 4, 7.5, 7, 'Aab'), c.rect(9, 4, 15, 10, 'k'),
                         [c.px(x, 4, 'X') for x in range(9, 16, 2)], [c.px(9, y, 'X') for y in range(6, 10, 2)], [c.px(15, y, 'X') for y in range(6, 10, 2)])),
    C(-2, 11, lambda c: (c.dome(11, 4, 7.5, 7, 'Aab'), c.rect(14, 4, 18, 10, 'k'), [c.px(14, y, 'X') for y in range(4, 10, 2)])),
    up_sub={'k': 'a', 'X': 'b'})

# The Bellringer: a cowl shaped like a bell, its rim lit like bronze
T['ringers_cowl'] = helm(L(three(DARK, 3), X=(BRASS, 5), x=(BRASS, 3), k=(INK, 1)),
    C(-5, 11, lambda c: (c.dome(12, 1, 5, 5, 'Aab', True), c.lit(6, 1, 18, 9, 'aab'), c.hline(5, 19, 10, 'x'), c.hline(6, 18, 10, 'X'),
                         c.rect(9, 4, 15, 9, 'k'), c.px(12, -5, 'x'))),
    C(-5, 11, lambda c: (c.dome(11, 1, 5, 5, 'Aab', True), c.lit(5, 1, 17, 9, 'aab'), c.hline(4, 18, 10, 'x'), c.rect(14, 4, 18, 9, 'k'),
                         c.px(11, -5, 'x'))),
    up_sub={'k': 'a'})

# The Wickerwife: a crown of woven reeds, a few still smouldering
T['reed_crown'] = helm(L(three(STRAW, 3), E=(EMBER, 5), e=(EMBER, 3)),
    C(-5, 1, lambda c: (c.lit(6, -1, 18, 1, 'Aab'), [c.line(x, -1, x + (1 if x % 4 else -1), -5 + (x % 3), 'a') for x in range(6, 19, 2)],
                        c.px(9, -5, 'E'), c.px(15, -4, 'E'), c.px(12, -6, 'e'))),
    C(-5, 1, lambda c: (c.lit(5, -1, 17, 1, 'Aab'), [c.line(x, -1, x + 1, -5 + (x % 3), 'a') for x in range(5, 18, 2)], c.px(14, -5, 'E'))))

# The Gantry: a yellow hard hat with a lamp
T['hard_hat'] = helm(L(three(STRAW, 3), X=(LINEN, 5), x=(STEEL, 3)),
    C(-4, 2, lambda c: (c.dome(12, 0, 7, 4, 'Aab', True), c.hline(4, 20, 1, 'b'), c.hline(9, 15, -2, 'A'), c.lit(11, -2, 13, 0, 'xXx'))),
    C(-4, 2, lambda c: (c.dome(11, 0, 7, 4, 'Aab', True), c.hline(4, 21, 1, 'b'), c.lit(17, -2, 19, 0, 'xXx'))))

# The Captain: a peaked officer's cap, a brass vane badge
T['captains_hat'] = helm(L(three(DENIM, 3), X=(BRASS, 5), x=(BRASS, 3), k=(DARK, 2)),
    C(-4, 3, lambda c: (c.lit(6, -4, 18, 0, 'Aab'), c.hline(7, 17, 1, 'k'), c.hline(6, 18, 2, 'k'), c.hline(8, 16, 3, 'k'),
                        c.px(12, -2, 'X'), c.px(11, -2, 'x'), c.px(13, -2, 'x'))),
    C(-4, 3, lambda c: (c.lit(5, -4, 16, 0, 'Aab'), c.hline(5, 16, 1, 'k'), c.hline(14, 20, 2, 'k'), c.px(15, -2, 'X'))))

# The Furnace Choir: a soot-black mask, one round singing mouth, ember eyes
T['choir_mask'] = helm(L(three(DARK, 3), E=(EMBER, 5), k=(INK, 0)),
    C(3, 11, lambda c: (c.dome(12, 7, 6, 4.5, 'Aab'), c.px(9, 6, 'E'), c.px(15, 6, 'E'), c.dome(12, 9.5, 1.5, 1.5, 'kkk'))),
    C(3, 11, lambda c: (c.dome(15, 7, 3.5, 4.5, 'Aab'), c.px(16, 6, 'E'), c.dome(17.5, 9.5, 1, 1.2, 'kkk'))),
    up=[])

# The Switchback: a conductor's cap with a ticket punch on the band
T['conductors_cap'] = helm(L(three(RED, 3), X=(BRASS, 5), k=(DARK, 2)),
    C(-3, 2, lambda c: (c.lit(7, -3, 17, 0, 'Aab'), c.hline(7, 17, 0, 'X'), c.hline(9, 19, 1, 'k'), c.hline(11, 19, 2, 'k'))),
    C(-3, 2, lambda c: (c.lit(5, -3, 15, 0, 'Aab'), c.hline(5, 15, 0, 'X'), c.hline(13, 21, 1, 'k'))))

# Tessel: a white porcelain doll's face with one real eye
T['porcelain_mask'] = helm(L(three(LINEN, 4), r=(RED, 3), k=(INK, 1), P=(PORTAL, 5)),
    C(1, 11, lambda c: (c.dome(12, 6, 6, 5.5, 'Aab'), c.px(9, 6, 'k'), c.px(15, 6, 'P'), c.px(10, 8, 'r'), c.px(14, 8, 'r'), c.hline(11, 13, 9, 'r'),
                        c.line(14, 2, 12, 6, 'c'))),
    C(1, 11, lambda c: (c.dome(15, 6, 3.5, 5.5, 'Aab'), c.px(16, 6, 'P'), c.px(16, 8, 'r'))),
    up=[])

# The Sporefather: a red mushroom cap, white-flecked, a frill under the brim
T['spore_cap'] = helm(L(three(RED, 3), X=(LINEN, 5), x=(LINEN, 3)),
    C(-6, 2, lambda c: (c.dome(12, 0, 9, 5.5, 'Aab', True), c.hline(4, 20, 1, 'x'), [c.px(x, y, 'X') for (x, y) in ((8, -3), (13, -5), (16, -2), (10, -1))])),
    C(-6, 2, lambda c: (c.dome(11, 0, 9, 5.5, 'Aab', True), c.hline(3, 19, 1, 'x'), [c.px(x, y, 'X') for (x, y) in ((7, -3), (12, -5), (15, -2))])))

# The Echo: a mask of mirror glass, the room in it the wrong way round
T['mirror_mask'] = helm(L(three(STEEL, 4), P=(PORTAL, 5), p=(PORTAL, 3)),
    C(2, 10, lambda c: (c.lit(7, 2, 17, 10, 'Aab'), c.line(8, 9, 16, 3, 'P'), c.line(9, 9, 16, 4, 'p'))),
    C(2, 10, lambda c: (c.lit(13, 2, 18, 10, 'Aab'), c.line(14, 9, 18, 4, 'P'))),
    up=[])

# The Rootwyrm: a crest of root, two great horns curling back
T['wyrm_crest'] = helm(L(three(BONE, 3), P=(PORTAL, 5)),
    C(-7, 2, lambda c: (c.dome(12, 0, 6, 2, 'Aab', True), c.line(7, 0, 3, -6, 'a'), c.line(3, -6, 5, -7, 'A'), c.line(17, 0, 21, -6, 'b'),
                        c.line(21, -6, 19, -7, 'a'), c.px(12, -2, 'P'))),
    C(-7, 2, lambda c: (c.dome(11, 0, 6, 2, 'Aab', True), c.line(8, 0, 3, -5, 'a'), c.line(3, -5, 2, -7, 'A'), c.px(15, -1, 'P'))))

# The Gatewright: a stone-grey mason's hood, a chisel through the fold
T['masons_hood'] = helm(L(three(STONE, 3), X=(STEEL, 5), x=(WOOD, 3), k=(INK, 1)),
    C(-2, 11, lambda c: (c.dome(12, 4, 7.5, 7, 'Aab'), c.rect(9, 4, 15, 10, 'k'), c.line(15, -2, 19, 2, 'x'), c.px(15, -2, 'X'))),
    C(-2, 11, lambda c: (c.dome(11, 4, 7.5, 7, 'Aab'), c.rect(14, 4, 18, 10, 'k'), c.line(5, -2, 8, 2, 'x'))),
    up_sub={'k': 'a'})

# The Almanacs: a brass circlet with a sundial's gnomon over the brow
T['sundial_circlet'] = helm(L(three(BRASS, 3), X=(LINEN, 5)),
    C(-5, 2, lambda c: (c.hline(6, 18, 1, 'a'), c.hline(6, 18, 2, 'b'), c.line(12, 1, 12, -5, 'A'), c.line(12, -5, 9, 0, 'b'),
                        c.px(12, 1, 'X'))),
    C(-5, 2, lambda c: (c.hline(5, 17, 1, 'a'), c.hline(5, 17, 2, 'b'), c.line(15, 1, 15, -5, 'A'), c.line(15, -5, 18, 0, 'b'))))

# The Unsown: a veil of dry husk, a face that is all straw
T['husk_veil'] = helm(L(three(STRAW, 3), k=(INK, 1)),
    C(-3, 12, lambda c: (c.dome(12, 3, 7, 6, 'Aab'), [c.line(x, 4, x + (x % 3) - 1, 12, 'a' if x % 2 else 'b') for x in range(6, 19, 2)],
                         c.px(10, 6, 'k'), c.px(14, 6, 'k'))),
    C(-3, 12, lambda c: (c.dome(11, 3, 7, 6, 'Aab'), [c.line(x, 4, x + 1, 12, 'a' if x % 2 else 'b') for x in range(11, 19, 2)], c.px(16, 6, 'k'))),
    up=[])

# ---------------------------------------------------------------- the mini-bosses' trophies

# The Rook King: a crown of bone tines, rootglass at the points
T['rook_crown'] = helm(L(three(BONE, 3), P=(PORTAL, 5)),
    C(-5, 1, lambda c: (c.lit(7, -1, 17, 1, 'Aab'), [c.rect(x, -4 + (x % 4 == 1), x, -1, 'a') for x in (7, 10, 13, 16)],
                        [c.px(x, -5 + (x % 4 == 1), 'P') for x in (7, 10, 13, 16)])),
    C(-5, 1, lambda c: (c.lit(6, -1, 16, 1, 'Aab'), [c.rect(x, -4, x, -1, 'a') for x in (7, 11, 15)], [c.px(x, -5, 'P') for x in (7, 11, 15)])))

# Grandmother Bloat: a lace bonnet, ribboned under the chin
T['bloat_bonnet'] = helm(L(three(LINEN, 4), r=(RED, 4)),
    C(-3, 11, lambda c: (c.dome(12, 2, 8, 5, 'Aab', True), c.lit(4, 2, 7, 8, 'aab'), c.lit(17, 2, 20, 8, 'aab'),
                         [c.px(x, 2, 'c') for x in range(5, 20, 2)], c.line(7, 9, 11, 11, 'r'), c.line(17, 9, 13, 11, 'r'))),
    C(-3, 11, lambda c: (c.dome(10, 2, 8, 5, 'Aab', True), c.lit(3, 2, 7, 8, 'aab'), c.line(8, 9, 14, 11, 'r'))))

# The Pruner: a stitched burlap mask, two eye holes
T['pruners_mask'] = helm(L(three(BURLAP, 3), k=(INK, 0), x=(LEATHER, 2)),
    C(0, 11, lambda c: (c.dome(12, 5.5, 6.5, 6, 'Aab'), c.rect(9, 5, 10, 6, 'k'), c.rect(14, 5, 15, 6, 'k'),
                        [c.px(12, y, 'x') for y in range(1, 11, 2)])),
    C(0, 11, lambda c: (c.dome(13, 5.5, 5, 6, 'Aab'), c.rect(15, 5, 16, 6, 'k'), [c.px(9, y, 'x') for y in range(1, 11, 2)])),
    up_sub={'k': 'a'})

# Hedgemother: a wreath of hawthorn and white blossom
T['hedge_wreath'] = helm(L(three(GREEN, 3), X=(LINEN, 5), r=(RED, 4)),
    C(-3, 2, lambda c: (c.lit(5, -2, 19, 1, 'Aab'), [c.px(x, -3 + (x % 2), 'X') for x in range(6, 19, 3)], [c.px(x, 0, 'r') for x in (8, 14, 17)])),
    C(-3, 2, lambda c: (c.lit(4, -2, 18, 1, 'Aab'), [c.px(x, -3 + (x % 2), 'X') for x in range(5, 18, 3)])))

# Foreman Kettle: a brass-plated helmet with a boiler gauge for a badge
T['foremans_helmet'] = helm(L(three(BRASS, 3), X=(LINEN, 5), k=(DARK, 2)),
    C(-4, 3, lambda c: (c.dome(12, 0, 7.5, 4, 'Aab', True), c.hline(3, 21, 1, 'b'), c.hline(4, 20, 2, 'k'),
                        c.dome(12, -1, 1.5, 1.5, 'XXk'))),
    C(-4, 3, lambda c: (c.dome(11, 0, 7.5, 4, 'Aab', True), c.hline(3, 22, 1, 'b'), c.dome(17, -1, 1.2, 1.2, 'XXk'))))

# Deadeye Mag: a tricorn, a long red feather
T['deadeye_hat'] = helm(L(three(DARK, 3), r=(RED, 4), R=(RED, 5)),
    C(-5, 2, lambda c: (c.lit(7, -3, 17, 0, 'Aab'), c.hline(3, 21, 1, 'b'), c.px(3, 0, 'a'), c.px(21, 0, 'a'), c.line(8, -3, 3, -6, 'r'),
                        c.px(2, -6, 'R'))),
    C(-5, 2, lambda c: (c.lit(5, -3, 16, 0, 'Aab'), c.hline(2, 20, 1, 'b'), c.line(6, -3, 1, -6, 'r'))))

# The Broodkeeper Queen: a veil of web, an egg-white bead at the brow
T['brood_veil'] = helm(L(three(LINEN, 3), X=(LINEN, 5)),
    C(0, 12, lambda c: ([c.line(12, 0, x, 12, 'b') for x in (6, 9, 12, 15, 18)], [c.hline(7 + k, 17 - k, 3 + k * 3, 'a') for k in range(3)],
                        c.px(12, 1, 'X'))),
    C(0, 12, lambda c: ([c.line(13, 0, x, 12, 'b') for x in (11, 14, 17)], [c.hline(12, 18, 3 + k * 3, 'a') for k in range(3)])),
    up=[], open=(1, 2, 11, 11), after='ab')

# Nobody: the smiling white face, cracked
T['nobodys_face'] = helm(L(three(LINEN, 4), k=(INK, 1)),
    C(1, 11, lambda c: (c.dome(12, 6, 6, 5.5, 'Aab'), c.rect(9, 5, 10, 5, 'k'), c.rect(14, 5, 15, 5, 'k'), c.line(9, 8, 12, 9, 'k'),
                        c.line(12, 9, 15, 8, 'k'), c.line(13, 1, 15, 4, 'c'))),
    C(1, 11, lambda c: (c.dome(15, 6, 3.5, 5.5, 'Aab'), c.rect(16, 5, 17, 5, 'k'), c.line(15, 8, 18, 8, 'k'))),
    up=[])

# The Last Warden: a stone visor with one slot of violet light
T['wardens_visor'] = helm(L(three(STONE, 3), V=(VOID, 5), k=(INK, 1)),
    C(-3, 9, lambda c: (c.lit(6, -3, 18, 8, 'Aab'), c.rect(8, 4, 16, 5, 'k'), c.px(14, 4, 'V'), c.px(13, 4, 'V'), c.hline(9, 15, -3, 'A'),
                        [c.px(x, -4, 'a') for x in (8, 12, 16)])),
    C(-3, 9, lambda c: (c.lit(5, -3, 17, 8, 'Aab'), c.rect(13, 4, 18, 5, 'k'), c.px(16, 4, 'V'))),
    up_sub={'k': 'a', 'V': 'b'})

# Gatecaller Prime: a halo of rootglass shards that never quite touch
T['gatecallers_halo'] = helm(L(two(PORTAL, 4, 'Ppq')),
    C(-6, 0, lambda c: [c.px(12 + math.cos(k / 8 * math.tau) * 8, -3 + math.sin(k / 8 * math.tau) * 2.5, 'P' if k % 2 else 'p') for k in range(8)]),
    C(-6, 0, lambda c: [c.px(11 + math.cos(k / 8 * math.tau) * 4, -3 + math.sin(k / 8 * math.tau) * 2.5, 'P' if k % 2 else 'p') for k in range(8)]))


# =============================================================== backs: capes and banners

CAPES = {
    # id: (ramp, trim ramp, emblem)
    'cape_ember': (EMBER, BRASS, 'flame'),
    'cape_gate': (PORTAL, LINEN, 'arch'),
    'cape_crow': (DARK, BONE, 'feathers'),
    'cape_harvest': (STRAW, RED, 'wheat'),
    'cape_root': (BONE, PORTAL, 'roots'),
    'cape_night': (DENIM, LINEN, 'stars'),
    'archborn': (PORTAL, VOID, 'arch'),
}
BANNERS = {'banner_accord': (BLUE, BRASS), 'banner_farrow': (GREEN, STRAW)}


def draw_cape(buf, sk, id):
    ramp, trim, emblem = CAPES[id]
    d = sk.d
    rows = sk.torso
    if not rows:
        return
    sway = int(sk.pose.get('lean', 0)) if d == 'side' else 0
    y0 = rows[0][0]
    bottom = FEET_Y - 6
    part = Buf(FW, FH)
    if d == 'up':
        # seen from behind: the whole cape, over the body
        x0, x1 = rows[0][1] - 1, rows[0][2] + 1
        for y in range(y0, bottom + 1):
            t = (y - y0) / max(1, bottom - y0)
            a, b = int(x0 - t * 2), int(x1 + t * 2)
            for x in range(a, b + 1):
                s = 4 if x == a else 2 if x == b else 3
                if (x + y) % 7 == 0:
                    s -= 1
                part.px(x, y, ramp, s)
            if y == bottom:
                for x in range(a, b + 1, 2):
                    part.px(x, y, trim, 3)
        cx = (x0 + x1) // 2
        my = y0 + (bottom - y0) // 2
        if emblem == 'arch':
            for k in range(5):
                a = math.pi - k / 4 * math.pi
                part.px(cx + math.cos(a) * 3, my - math.sin(a) * 3, trim, 5)
        elif emblem == 'flame':
            for k in range(4):
                part.px(cx, my - k, trim, 5 - k % 2)
                part.px(cx - 1 + k % 2, my - k + 1, trim, 4)
        elif emblem == 'feathers':
            for k in range(3):
                part.line(cx - 2 + k * 2, my + 3, cx - 2 + k * 2 + 1, my - 2, trim, 4)
        elif emblem == 'wheat':
            part.vline(cx, my - 3, my + 3, trim, 4)
            for k in range(3):
                part.px(cx - 1, my - 2 + k, trim, 5)
                part.px(cx + 1, my - 2 + k, trim, 5)
        elif emblem == 'roots':
            part.line(cx, my - 3, cx - 3, my + 3, trim, 5)
            part.line(cx, my - 3, cx + 3, my + 3, trim, 5)
        elif emblem == 'stars':
            for (dx, dy) in ((-2, -2), (2, -1), (0, 2), (-3, 3)):
                part.px(cx + dx, my + dy, trim, 5)
        part.outline()
        buf.blit(part, band=2)
    else:
        # from the front or the side: the edges show behind the body
        for y in range(y0 + 1, bottom + 1):
            t = (y - y0) / max(1, bottom - y0)
            yy, x0, x1 = rows[min(len(rows) - 1, y - y0)] if y - y0 < len(rows) else (y, rows[-1][1], rows[-1][2])
            if d == 'down':
                part.px(rows[0][1] - 1 - int(t * 2), y, ramp, 2)
                part.px(rows[0][2] + 1 + int(t * 2), y, ramp, 2)
            else:
                for k in range(2 + int(t * 3)):
                    part.px(rows[0][1] - 1 - k - sway, y, ramp, 3 if k == 0 else 2)
        part.outline()
        buf.blit(part, band=0)


def draw_banner(buf, sk, id):
    ramp, trim = BANNERS[id]
    d = sk.d
    rows = sk.torso
    if not rows:
        return
    y0 = rows[0][0]
    part = Buf(FW, FH)
    # a pole across the back, the flag standing up behind the head
    # the pole stands up past the shoulder, the flag flies out to the side
    px = rows[0][1] - 2
    top = max(0, y0 - 20)
    part.vline(px, top, y0 + 8, WOOD, 3)
    part.px(px, top, BRASS, 5)
    for y in range(top + 1, top + 9):
        w = 6 if y < top + 7 else 4
        for x in range(px - w, px):
            part.px(x, y, ramp, 4 if y == top + 1 else 3 if (x + y) % 5 else 2)
    part.hline(px - 6, px - 1, top + 4, trim, 4)
    part.px(px - 3, top + 6, trim, 5)
    part.outline()
    buf.blit(part, band=0 if d != 'up' else 2)


# =============================================================== the list

COSMETICS = []
_NAMES = {
    'tally_hat': 'Tallyman\'s Stovepipe', 'tusk_mask': 'Sow-Tusk Mask', 'vane_crest': 'Weathervane Crest', 'grafters_veil': 'Grafter\'s Veil',
    'pond_hood': 'Pond Hood', 'ringers_cowl': 'Ringer\'s Cowl', 'reed_crown': 'Reed Crown', 'hard_hat': 'Gantry Hard Hat',
    'captains_hat': 'Captain\'s Cap', 'choir_mask': 'Choir Mask', 'conductors_cap': 'Conductor\'s Cap', 'porcelain_mask': 'Porcelain Face',
    'spore_cap': 'Spore Cap', 'mirror_mask': 'Mirror Mask', 'wyrm_crest': 'Wyrm Crest', 'masons_hood': 'Mason\'s Hood',
    'sundial_circlet': 'Sundial Circlet', 'husk_veil': 'Husk Veil', 'archborn': 'Archborn Mantle',
    'rook_crown': 'Rook King\'s Crown', 'bloat_bonnet': 'Grandmother\'s Bonnet', 'pruners_mask': 'Pruner\'s Hood', 'hedge_wreath': 'Hedge Wreath',
    'foremans_helmet': 'Foreman\'s Helmet', 'deadeye_hat': 'Deadeye\'s Tricorn', 'brood_veil': 'Brood Veil', 'nobodys_face': 'Nobody\'s Face',
    'wardens_visor': 'Warden\'s Visor', 'gatecallers_halo': 'Gatecaller\'s Halo',
    'cape_ember': 'Ember Cape', 'cape_gate': 'Gatelight Cape', 'cape_crow': 'Crowfeather Cape', 'cape_harvest': 'Harvest Cape',
    'cape_root': 'Rootweave Cape', 'cape_night': 'Night-Sky Cape', 'banner_accord': 'Accord Banner', 'banner_farrow': 'Farrow Banner',
}
_MASKS = {'tusk_mask', 'grafters_veil', 'choir_mask', 'porcelain_mask', 'mirror_mask', 'husk_veil', 'pruners_mask', 'brood_veil', 'nobodys_face'}
_MINI = {'rook_crown', 'bloat_bonnet', 'pruners_mask', 'hedge_wreath', 'foremans_helmet', 'deadeye_hat', 'brood_veil', 'nobodys_face', 'wardens_visor', 'gatecallers_halo'}
for _id in list(T.keys()) + list(CAPES.keys()) + list(BANNERS.keys()):
    kind = 'mask' if _id in _MASKS else 'hat' if _id in T else 'back'
    src = 'mini' if _id in _MINI else 'boss' if _id in T or _id == 'archborn' else 'treasure'
    COSMETICS.append(dict(id=_id, name=_NAMES[_id], kind=kind, source=src))


def draw(buf, sk, id):
    if id in T:
        stamp_helm(buf, sk, T[id])
    elif id in CAPES:
        draw_cape(buf, sk, id)
    else:
        draw_banner(buf, sk, id)
