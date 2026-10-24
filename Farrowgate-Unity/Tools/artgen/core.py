"""Farrowgate art pipeline: palettes and the pixel canvas.

Every sprite in the game is drawn by this package onto a fixed pixel grid
(1 art pixel = 1 world unit, 16 px tiles) from a small set of hue-shifted
colour ramps. Nothing here is random at build time unless seeded, so the
output is reproducible.
"""
import colorsys
import numpy as np
from PIL import Image

# --------------------------------------------------------------- colour ramps

def hex2rgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def _shift(h, target, amount):
    d = ((target - h + 0.5) % 1.0) - 0.5
    if abs(d) <= amount:
        return target
    return (h + (amount if d > 0 else -amount)) % 1.0


def ramp(base, warm=False, contrast=1.0):
    """Six shades from one base colour. Index 3 is the base, 0 is the outline
    shade. Shadows drift toward violet (or toward red for skin) and gain
    saturation; highlights drift toward yellow and lose it."""
    r, g, b = hex2rgb(base)
    h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
    out = []
    for t in (-3.1, -2.0, -1.0, 0.0, 1.0, 2.0):
        if t < 0:
            a = -t * contrast
            hh = _shift(h, 0.96 if warm else 0.72, 0.028 * a)
            ss = min(1.0, s * (1 + 0.10 * a) + 0.035 * a)
            vv = v * max(0.0, 1 - 0.205 * a)
        else:
            a = t * contrast
            hh = _shift(h, 0.13, 0.025 * a)
            ss = s * max(0.0, 1 - 0.20 * a)
            vv = v + (1 - v) * 0.30 * a
        rr, gg, bb = colorsys.hsv_to_rgb(hh, max(0, min(1, ss)), max(0, min(1, vv)))
        c = (rr * 255, gg * 255, bb * 255)
        if t < -3.0:
            # The outline shade is pulled toward one shared ink colour so that
            # every outline in the game belongs to the same family.
            ink = (36, 26, 40)
            c = tuple(c[i] * 0.5 + ink[i] * 0.5 for i in range(3))
        out.append(tuple(int(round(v)) for v in c))
    return out


# Ramp ids. Rows 1..7 are "dynamic": the game swaps them per character
# (skin tone, hair colour, dyes). The rest are fixed materials.
INK, SKIN, HAIR, IRIS, TOP, PANTS, SHOES, ACCENT = range(8)
(LINEN, LEATHER, DARK, STEEL, BRASS, STRAW, RED, GREEN, BLUE, KHAKI, DENIM,
 OLIVE, BURLAP, RUST, BONE, PORTAL, EMBER, VOID, EYEWHITE, LIP, WOOD, STONE,
 GRASS, DIRT) = range(8, 32)

N_RAMPS = 32
RAMP_NAMES = ['ink', 'skin', 'hair', 'iris', 'top', 'pants', 'shoes', 'accent',
              'linen', 'leather', 'dark', 'steel', 'brass', 'straw', 'red', 'green',
              'blue', 'khaki', 'denim', 'olive', 'burlap', 'rust', 'bone', 'portal',
              'ember', 'void', 'eyewhite', 'lip', 'wood', 'stone', 'grass', 'dirt']

INK_RAMP = [hex2rgb(c) for c in ('#17111b', '#221927', '#2f2435', '#41344a', '#5b4b63', '#83728a')]

BASES = {
    SKIN: '#d19a6e', HAIR: '#4a2e1a', IRIS: '#4a7a3a', TOP: '#b5522d', PANTS: '#3b5b84',
    SHOES: '#5a3d2b', ACCENT: '#e9dcc0',
    LINEN: '#e6dcc4', LEATHER: '#8a5a34', DARK: '#3a3440', STEEL: '#8f97a3', BRASS: '#d6a53a',
    STRAW: '#d9b45a', RED: '#c0432f', GREEN: '#5d8a3c', BLUE: '#4f86b8', KHAKI: '#b59a6a',
    DENIM: '#3f5f8f', OLIVE: '#6b7340', BURLAP: '#a8875a', RUST: '#9a4a2a', BONE: '#d8cfb4',
    PORTAL: '#4fc7b4', EMBER: '#f08a2a', VOID: '#7d4fa0', EYEWHITE: '#f4efe6', LIP: '#b5584a',
    WOOD: '#9a6a3a', STONE: '#8b9198', GRASS: '#6fae5a', DIRT: '#8a6a43',
}

SKIN_TONES = ['#f6d7bd', '#ecbe9a', '#dba57c', '#c58c5f', '#a86e48', '#875436', '#663f2a', '#4a2d20']
HAIR_COLORS = ['#1f1a20', '#3d2a1e', '#6b4226', '#8f4a22', '#c25e24', '#d9a94e', '#efdca0', '#8d8d96',
               '#e8e4dc', '#3f6fb5', '#c0577a', '#3f8a6b']
HAIR_COLOR_NAMES = ['Black', 'Dark brown', 'Chestnut', 'Auburn', 'Ginger', 'Blonde', 'Platinum', 'Grey',
                    'White', 'Gate blue', 'Rose', 'Moss']
IRIS_COLORS = ['#5a3a22', '#8a6a2b', '#4a7a3a', '#3f6fb5', '#7d8790', '#c98a1a', '#7a4fa0', '#2f8f86']
IRIS_NAMES = ['Brown', 'Hazel', 'Green', 'Blue', 'Grey', 'Amber', 'Violet', 'Teal']
DYES = ['#e6dcc4', '#b5522d', '#5d8a3c', '#4f86b8', '#d2a12f', '#7d4a78', '#4a4650', '#3f5f8f',
        '#6b7340', '#a8875a', '#8f2f3a', '#2f8f86']
DYE_NAMES = ['Cream', 'Rust', 'Leaf', 'Sky', 'Mustard', 'Plum', 'Charcoal', 'Denim',
             'Olive', 'Burlap', 'Wine', 'Teal']


def lip_from_skin(skin_hex):
    r, g, b = hex2rgb(skin_hex)
    return '#%02x%02x%02x' % (min(255, int(r * 0.86 + 20)), int(g * 0.58), int(b * 0.56))


def build_palette(overrides=None):
    """Returns an array [N_RAMPS][6] of RGB tuples."""
    bases = dict(BASES)
    if overrides:
        bases.update(overrides)
    if overrides and SKIN in overrides and LIP not in overrides:
        bases[LIP] = lip_from_skin(bases[SKIN])
    pal = []
    for i in range(N_RAMPS):
        if i == INK:
            pal.append(list(INK_RAMP))
        elif i in (SKIN, LIP):
            pal.append(ramp(bases[i], warm=True, contrast=0.85))
        elif i in (PORTAL, EMBER):
            pal.append(ramp(bases[i], contrast=0.8))
        else:
            pal.append(ramp(bases[i]))
    return pal


MASTER = build_palette()


def col(ramp_id, shade):
    return MASTER[ramp_id][shade]


# --------------------------------------------------------------- pixel buffers

EMPTY = 255


class Buf:
    """A pixel buffer that stores (ramp, shade, band) per pixel instead of a
    colour, so the game can recolour it with a palette lookup."""

    def __init__(self, w, h):
        self.w, self.h = w, h
        self.ramp = np.full((h, w), EMPTY, np.uint8)
        self.shade = np.zeros((h, w), np.uint8)
        self.band = np.zeros((h, w), np.uint8)

    def inside(self, x, y):
        return 0 <= x < self.w and 0 <= y < self.h

    def px(self, x, y, r, s):
        x, y = int(round(x)), int(round(y))
        if self.inside(x, y):
            self.ramp[y, x] = r
            self.shade[y, x] = max(0, min(5, s))

    def get(self, x, y):
        if self.inside(x, y) and self.ramp[y, x] != EMPTY:
            return int(self.ramp[y, x]), int(self.shade[y, x])
        return None

    def filled(self, x, y):
        return self.inside(x, y) and self.ramp[y, x] != EMPTY

    def erase(self, x, y):
        if self.inside(x, y):
            self.ramp[y, x] = EMPTY

    def rect(self, x0, y0, x1, y1, r, s):
        for y in range(int(y0), int(y1) + 1):
            for x in range(int(x0), int(x1) + 1):
                self.px(x, y, r, s)

    def hline(self, x0, x1, y, r, s):
        self.rect(min(x0, x1), y, max(x0, x1), y, r, s)

    def vline(self, x, y0, y1, r, s):
        self.rect(x, min(y0, y1), x, max(y0, y1), r, s)

    def line(self, x0, y0, x1, y1, r, s, width=1):
        n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        for i in range(n + 1):
            t = i / max(1, n)
            x = x0 + (x1 - x0) * t
            y = y0 + (y1 - y0) * t
            if width == 1:
                self.px(x, y, r, s)
            else:
                a = -(width // 2)
                for dx in range(a, a + width):
                    self.px(x + dx, y, r, s)

    def ellipse(self, cx, cy, rx, ry, r, s):
        for y in range(int(cy - ry - 1), int(cy + ry + 2)):
            for x in range(int(cx - rx - 1), int(cx + rx + 2)):
                if ((x - cx) / max(0.01, rx)) ** 2 + ((y - cy) / max(0.01, ry)) ** 2 <= 1.0:
                    self.px(x, y, r, s)

    def stamp(self, x, y, rows, legend, flip=False):
        """Stamp an ASCII template. legend maps a character to (ramp, shade)."""
        for j, row in enumerate(rows):
            if flip:
                row = row[::-1]
            for i, ch in enumerate(row):
                if ch in legend:
                    v = legend[ch]
                    if v is None:
                        self.erase(x + i, y + j)
                    else:
                        self.px(x + i, y + j, v[0], v[1])

    def recolor(self, src_ramp, dst_ramp):
        self.ramp[self.ramp == src_ramp] = dst_ramp

    def shade_dir(self, ramps=None, strength=1):
        """Directional auto-shading, light from the upper left: pixels on a
        lit edge go one shade lighter, pixels on a dark edge one darker."""
        f = self.ramp != EMPTY
        out = self.shade.copy()
        for y in range(self.h):
            for x in range(self.w):
                if not f[y, x]:
                    continue
                if ramps is not None and self.ramp[y, x] not in ramps:
                    continue
                def emp(xx, yy):
                    return not (0 <= xx < self.w and 0 <= yy < self.h and f[yy, xx])
                lit = emp(x - 1, y) or emp(x, y - 1)
                dark = emp(x + 1, y) or emp(x, y + 1)
                if lit and not dark:
                    out[y, x] = min(5, self.shade[y, x] + strength)
                elif dark and not lit:
                    out[y, x] = max(1, self.shade[y, x] - strength)
        self.shade = out

    def outline(self, shade=0, only_ramp=None, skip_mask=None, ramp_override=None):
        """Adds a one pixel outline in the darkest shade of the neighbouring
        material (selective outlining), outside the filled area."""
        f = self.ramp != EMPTY
        best = np.full((self.h, self.w), EMPTY, np.uint8)
        # later directions win, but a neighbour that is itself an outline
        # pixel never overrides a real material
        for dx, dy in ((0, -1), (-1, 0), (1, 0), (0, 1)):
            nf = np.zeros_like(f)
            nr = np.full_like(self.ramp, EMPTY)
            ns = np.zeros_like(self.shade)
            ys = slice(max(0, -dy), self.h - max(0, dy))
            yd = slice(max(0, dy), self.h - max(0, -dy))
            xs = slice(max(0, -dx), self.w - max(0, dx))
            xd = slice(max(0, dx), self.w - max(0, -dx))
            nf[ys, xs] = f[yd, xd]
            nr[ys, xs] = self.ramp[yd, xd]
            ns[ys, xs] = self.shade[yd, xd]
            take = nf & ((ns > 0) | (best == EMPTY))
            best[take] = nr[take]
        target = (~f) & (best != EMPTY)
        if skip_mask is not None:
            target &= ~skip_mask
        if only_ramp is not None:
            target &= np.isin(best, list(only_ramp))
        self.ramp[target] = best[target] if ramp_override is None else ramp_override
        self.shade[target] = shade

    def blit(self, other, band=None, dx=0, dy=0):
        """Draw `other` over this buffer."""
        ys0, xs0 = max(0, -dy), max(0, -dx)
        ys1, xs1 = min(other.h, self.h - dy), min(other.w, self.w - dx)
        if ys1 <= ys0 or xs1 <= xs0:
            return
        src = (slice(ys0, ys1), slice(xs0, xs1))
        dst = (slice(ys0 + dy, ys1 + dy), slice(xs0 + dx, xs1 + dx))
        m = other.ramp[src] != EMPTY
        self.ramp[dst][m] = other.ramp[src][m]
        self.shade[dst][m] = other.shade[src][m]
        if band is None:
            self.band[dst][m] = other.band[src][m]
        else:
            self.band[dst][m] = band

    def shifted(self, dx, dy):
        b = Buf(self.w, self.h)
        b.blit(self, dx=dx, dy=dy)
        return b

    def rot_region(self, k, y0, size=32):
        """Rotate a square region (rows y0..y0+size) by k quarter turns."""
        b = Buf(self.w, self.h)
        sl = (slice(y0, y0 + size), slice(0, size))
        b.ramp[sl] = np.rot90(self.ramp[sl], k)
        b.shade[sl] = np.rot90(self.shade[sl], k)
        b.band[sl] = np.rot90(self.band[sl], k)
        return b

    def copy(self):
        b = Buf(self.w, self.h)
        b.ramp = self.ramp.copy()
        b.shade = self.shade.copy()
        b.band = self.band.copy()
        return b

    def rot90(self, k):
        b = Buf(self.w, self.h)
        if self.w != self.h:
            raise ValueError('rot90 needs a square buffer')
        b.ramp = np.rot90(self.ramp, k).copy()
        b.shade = np.rot90(self.shade, k).copy()
        b.band = np.rot90(self.band, k).copy()
        return b

    def flipped(self):
        b = Buf(self.w, self.h)
        b.ramp = self.ramp[:, ::-1].copy()
        b.shade = self.shade[:, ::-1].copy()
        b.band = self.band[:, ::-1].copy()
        return b

    def any(self):
        return bool((self.ramp != EMPTY).any())

    # ---- output
    def to_index_rgba(self):
        """R = ramp, G = shade, B = band, A = 255 where filled."""
        a = np.zeros((self.h, self.w, 4), np.uint8)
        f = self.ramp != EMPTY
        a[..., 0] = np.where(f, self.ramp, 0)
        a[..., 1] = np.where(f, self.shade, 0)
        a[..., 2] = np.where(f, self.band, 0)
        a[..., 3] = np.where(f, 255, 0)
        return a

    def to_rgba(self, pal=None):
        pal = pal or MASTER
        lut = np.zeros((N_RAMPS, 6, 3), np.uint8)
        for i in range(N_RAMPS):
            for j in range(6):
                lut[i, j] = pal[i][j]
        a = np.zeros((self.h, self.w, 4), np.uint8)
        f = self.ramp != EMPTY
        rr = np.where(f, self.ramp, 0)
        a[..., :3] = lut[rr, np.minimum(self.shade, 5)]
        a[..., 3] = np.where(f, 255, 0)
        a[~f] = 0
        return a

    def image(self, pal=None):
        return Image.fromarray(self.to_rgba(pal), 'RGBA')


def compose(layers, w, h, pal=None):
    """Composite index buffers band-major, layer-minor (the same order the
    game uses) and return an RGBA image."""
    out = Buf(w, h)
    for band in range(4):
        for layer in layers:
            if layer is None:
                continue
            m = (layer.ramp != EMPTY) & (layer.band == band)
            out.ramp[m] = layer.ramp[m]
            out.shade[m] = layer.shade[m]
    return out.image(pal)


def sheet(frames, cols, fw, fh):
    """Pack Buf frames into one Buf atlas."""
    rows = (len(frames) + cols - 1) // cols
    out = Buf(cols * fw, rows * fh)
    for i, f in enumerate(frames):
        ox, oy = (i % cols) * fw, (i // cols) * fh
        out.ramp[oy:oy + fh, ox:ox + fw] = f.ramp
        out.shade[oy:oy + fh, ox:ox + fw] = f.shade
        out.band[oy:oy + fh, ox:ox + fw] = f.band
    return out


def save_index(buf, path):
    """Index sheets are two-channel PNGs to keep them small in memory:
    L = ramp id (255 = empty), A = 128 + shade + band * 8."""
    f = buf.ramp != EMPTY
    a = np.zeros((buf.h, buf.w, 2), np.uint8)
    a[..., 0] = np.where(f, buf.ramp, 255)
    a[..., 1] = np.where(f, 128 + buf.shade + buf.band * 8, 255)
    Image.fromarray(a, 'LA').save(path, optimize=True)


def save_rgba(buf, path, pal=None):
    buf.image(pal).save(path, optimize=True)


def upscale(img, k):
    return img.resize((img.width * k, img.height * k), Image.NEAREST)
