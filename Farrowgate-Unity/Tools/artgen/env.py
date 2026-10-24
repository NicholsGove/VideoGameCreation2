"""Ground tiles (16 x 16) for the settlement and the Windbreak.

Home is warm and soft; the Windbreak is the same world drained and cooled.
Paths, tilled soil and roads are overlays with ragged, transparent edges in
sixteen variants (one per combination of neighbours), so they blend into
the grass instead of sitting on it as squares."""
import math, os, json, random
from core import *
from PIL import Image

T = 16

HOME = {GRASS: '#7db356', DIRT: '#8a6238', KHAKI: '#d9be8a', WOOD: '#b07e45', STONE: '#9a9d96', GREEN: '#4f8f45'}
REGION = {GRASS: '#5d7a68', DIRT: '#6b5a4c', KHAKI: '#8f8a78', WOOD: '#7a7266', STONE: '#7f8388', GREEN: '#3f6a55'}


def hsh(x, y, s=0):
    n = (x * 374761393 + y * 668265263 + s * 2147483647) & 0xffffffff
    n = (n ^ (n >> 13)) * 1274126177 & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0


def grass(seed, wild=False, tufts=1):
    """Calm ground: a flat base with one soft darker patch and a few small
    'v' tufts. Most of the tile is left alone so a field reads as a surface
    rather than noise."""
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, GRASS, 3)
    rnd = random.Random(seed)
    # one soft patch of slightly darker turf, dithered at its edge
    if tufts > 0:
        cx, cy = rnd.randint(4, 11), rnd.randint(4, 11)
        for dy in range(-2, 3):
            for dx in range(-3, 4):
                d = abs(dx) * 0.7 + abs(dy)
                if d < 1.6 or (d < 2.6 and (dx + dy) % 2 == 0):
                    b.px(cx + dx, cy + dy, GRASS, 2)
    used = []
    for _ in range(tufts):
        for _try in range(8):
            x, y = rnd.randint(1, 12), rnd.randint(3, 13)
            if all(abs(x - ux) > 4 or abs(y - uy) > 3 for ux, uy in used):
                break
        used.append((x, y))
        tip = 4
        b.px(x, y - 1, GRASS, tip)
        b.px(x + 1, y, GRASS, tip)
        b.px(x + 2, y - 1, GRASS, tip)
        b.px(x + 1, y + 1, GRASS, 2)
        if rnd.random() < 0.4:
            b.px(x + 2, y - 2, GRASS, 5 if not wild else 4)
    if wild and tufts >= 2:
        x, y = rnd.randint(2, 11), rnd.randint(5, 13)
        b.px(x, y, KHAKI, 3)
        b.px(x, y - 1, KHAKI, 4)
        b.px(x + 1, y - 2, KHAKI, 4)
        b.px(x + 1, y, GRASS, 2)
    return b


def _edge_cut(b, mask, seed, depth=3, rim=None):
    """Erase a ragged margin on every side that has no neighbour of the same
    kind. mask bits: 1 north, 2 east, 4 south, 8 west (set = neighbour)."""
    cut = [[False] * T for _ in range(T)]
    for i in range(T):
        dn = 1 + int(hsh(i, 0, seed) * depth)
        ds = 1 + int(hsh(i, 1, seed) * depth)
        dw = 1 + int(hsh(i, 2, seed) * depth)
        de = 1 + int(hsh(i, 3, seed) * depth)
        if not mask & 1:
            for d in range(dn):
                cut[d][i] = True
        if not mask & 4:
            for d in range(ds):
                cut[T - 1 - d][i] = True
        if not mask & 8:
            for d in range(dw):
                cut[i][d] = True
        if not mask & 2:
            for d in range(de):
                cut[i][T - 1 - d] = True
    # round the outer corners
    for (cx, cy, m1, m2) in ((0, 0, 1, 8), (T - 1, 0, 1, 2), (0, T - 1, 4, 8), (T - 1, T - 1, 4, 2)):
        if not mask & m1 and not mask & m2:
            for dy in range(5):
                for dx in range(5):
                    if dx + dy < 6:
                        x = cx + (dx if cx == 0 else -dx)
                        y = cy + (dy if cy == 0 else -dy)
                        cut[y][x] = True
    for y in range(T):
        for x in range(T):
            if cut[y][x]:
                b.erase(x, y)
    if rim is not None:
        ramp_, top_shade, bot_shade = rim
        for y in range(T):
            for x in range(T):
                if not b.filled(x, y):
                    continue
                if not b.filled(x, y - 1) and y > 0 or (y == 0 and not mask & 1):
                    b.px(x, y, ramp_, top_shade)
                elif (not b.filled(x, y + 1) and y < T - 1) or (y == T - 1 and not mask & 4):
                    b.px(x, y, ramp_, bot_shade)
    return b


def path(mask, seed):
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, KHAKI, 3)
    rnd = random.Random(seed * 31 + mask)
    for _ in range(4):
        x, y = rnd.randint(1, 13), rnd.randint(1, 14)
        s = 4 if rnd.random() < 0.5 else 2
        b.px(x, y, KHAKI, s)
        b.px(x + 1, y, KHAKI, s)
    for _ in range(1 if seed % 2 else 2):    # pebbles
        x, y = rnd.randint(2, 12), rnd.randint(2, 12)
        b.px(x, y, STONE, 4)
        b.px(x + 1, y, STONE, 3)
        b.px(x, y + 1, STONE, 2)
    return _edge_cut(b, mask, seed, 3, rim=(KHAKI, 2, 4))


def soil(mask, wet, seed):
    b = Buf(T, T)
    base = 2 if wet else 3
    b.rect(0, 0, T - 1, T - 1, DIRT, base)
    # furrows: ridges catch the light, troughs fall into shadow
    for y in range(T):
        r = y % 4
        for x in range(T):
            s = base
            if r == 0:
                s = base + 1
            elif r == 2:
                s = base - 1
            if hsh(x, y, seed) < 0.12:
                s = max(1, s - 1)
            b.px(x, y, DIRT, max(1, s))
    if wet:
        rnd = random.Random(seed)
        for _ in range(4):
            x, y = rnd.randint(1, 14), rnd.randint(1, 14)
            b.px(x, y, BLUE, 2)
    return _edge_cut(b, mask, seed + 5, 2, rim=(DIRT, 1, base + 1))


def road(mask, seed, crack=None):
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, KHAKI, 3)
    rnd = random.Random(seed * 17 + mask)
    for _ in range(5):
        x, y = rnd.randint(1, 13), rnd.randint(1, 14)
        s = 2 if rnd.random() < 0.6 else 4
        b.px(x, y, KHAKI, s)
        b.px(x + 1, y, KHAKI, s)
    if crack is None:
        crack = False
    if crack:
        x, y = rnd.randint(4, 11), rnd.randint(1, 4)
        for _ in range(rnd.randint(6, 10)):
            b.px(x, y, KHAKI, 1)
            x += rnd.choice((-1, 0, 0, 1))
            y += 1
            if not (1 <= x < T - 1 and y < T - 1):
                break
    if rnd.random() < 0.3:
        gx, gy = rnd.randint(2, 12), rnd.randint(2, 12)
        b.px(gx, gy, GRASS, 3)
        b.px(gx, gy - 1, GRASS, 4)
    return _edge_cut(b, mask, seed + 9, 3, rim=(KHAKI, 2, 4))


def planks(seed, rotten=False):
    b = Buf(T, T)
    rnd = random.Random(seed)
    for row in range(4):
        y0 = row * 4
        off = (row * 5 + seed * 3) % T
        for x in range(T):
            s = 3
            b.px(x, y0, WOOD, 4)
            b.px(x, y0 + 1, WOOD, 3)
            b.px(x, y0 + 2, WOOD, 3)
            b.px(x, y0 + 3, WOOD, 2)
            if (x + off) % T == 0:
                for yy in range(y0, y0 + 4):
                    b.px(x, yy, WOOD, 1)
                b.px((x + 1) % T, y0 + 1, STEEL, 4)
        for _ in range(3):
            x = rnd.randint(0, 15)
            b.px(x, y0 + rnd.randint(1, 2), WOOD, 2)
        if rotten and rnd.random() < 0.5:
            x = rnd.randint(1, 12)
            b.rect(x, y0 + 1, x + rnd.randint(1, 3), y0 + 2, INK, 1)
            b.px(x, y0 + 1, GRASS, 2)
    return b


def cave(seed):
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, STONE, 1)
    rnd = random.Random(seed)
    for _ in range(14):
        x, y = rnd.randint(0, 15), rnd.randint(0, 15)
        b.px(x, y, STONE, 2)
    for _ in range(3):
        x, y = rnd.randint(1, 13), rnd.randint(1, 13)
        b.px(x, y, STONE, 2)
        b.px(x + 1, y, STONE, 2)
        b.px(x, y - 1, STONE, 3)
    if rnd.random() < 0.5:
        x, y = rnd.randint(2, 12), rnd.randint(2, 12)
        b.px(x, y, PORTAL, 2)
    return b


def arena(seed):
    """Old Harrow's field: ploughed rows, worn flat. Kept quiet so the fight
    reads clearly on top of it."""
    b = Buf(T, T)
    for y in range(T):
        r = y % 8
        for x in range(T):
            s = 3
            if r == 0:
                s = 4 if hsh(x, y, seed) > 0.25 else 3
            elif r == 4:
                s = 2 if hsh(x, y, seed + 3) > 0.35 else 3
            b.px(x, y, DIRT, s)
    rnd = random.Random(seed)
    if seed % 3 == 0:
        x, y = rnd.randint(2, 12), rnd.randint(2, 12)
        b.px(x, y, STRAW, 3)
        b.px(x + 1, y, STRAW, 4)
    return b


def hedge(seed):
    b = Buf(T, T)
    b.rect(0, 0, T - 1, T - 1, GREEN, 2)
    rnd = random.Random(seed)
    for _ in range(9):
        cx, cy = rnd.randint(0, 15), rnd.randint(0, 15)
        for dy in range(-2, 2):
            for dx in range(-2, 2):
                if dx * dx + dy * dy <= 3:
                    x, y = (cx + dx) % T, (cy + dy) % T
                    b.px(x, y, GREEN, 4 if dx + dy < -1 else 3)
    for _ in range(3):
        b.px(rnd.randint(0, 15), rnd.randint(0, 15), GREEN, 5)
    return b


def write_all(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    cells = []      # (name, Buf, palette)
    hp, rp = build_palette(HOME), build_palette(REGION)
    TUFTS = (0, 0, 1, 1, 2, 3)
    for i in range(6):
        cells.append(('grass_%d' % i, grass(100 + i, tufts=TUFTS[i]), hp))
    for i in range(3):
        cells.append(('pathfill_%d' % i, path(15, 20 + i), hp))
    for m in range(16):
        cells.append(('path_%d' % m, path(m, 3), hp))
    for m in range(16):
        cells.append(('soil_%d' % m, soil(m, False, 7), hp))
    for m in range(16):
        cells.append(('soilwet_%d' % m, soil(m, True, 7), hp))
    for i in range(2):
        cells.append(('floor_%d' % i, planks(i), hp))
    for i in range(3):
        cells.append(('hedge_%d' % i, hedge(i), hp))
    for i in range(6):
        cells.append(('rgrass_%d' % i, grass(200 + i, wild=True, tufts=TUFTS[i]), rp))
    for i in range(4):
        cells.append(('roadfill_%d' % i, road(15, 40 + i, crack=(i == 3)), rp))
    for m in range(16):
        cells.append(('road_%d' % m, road(m, 11), rp))
    for i in range(3):
        cells.append(('rfloor_%d' % i, planks(10 + i, rotten=True), rp))
    for i in range(3):
        cells.append(('cave_%d' % i, cave(i), rp))
    for i in range(3):
        cells.append(('arena_%d' % i, arena(i), rp))
    cols = 16
    rows = (len(cells) + cols - 1) // cols
    img = Image.new('RGBA', (cols * T, rows * T), (0, 0, 0, 0))
    meta = {'size': T, 'cols': cols, 'tiles': {}}
    for i, (name, b, pal) in enumerate(cells):
        cx, cy = i % cols, i // cols
        img.alpha_composite(b.image(pal), (cx * T, cy * T))
        meta['tiles'][name] = [cx, cy]
    img.save(os.path.join(out_dir, 'tiles.png'), optimize=True)
    with open(os.path.join(out_dir, 'tiles.json'), 'w') as f:
        json.dump(meta, f, indent=1)
    return img, meta


if __name__ == '__main__':
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build', 'world')
    img, meta = write_all(out)
    # a mock field to judge the blending
    tl = meta['tiles']
    W, H = 20, 12
    mock = Image.new('RGBA', (W * T * 2, H * T), (0, 0, 0, 255))

    def cell(name):
        cx, cy = tl[name]
        return img.crop((cx * T, cy * T, cx * T + T, cy * T + T))
    pth = set((x, 5) for x in range(2, 18)) | set((9, y) for y in range(0, 12)) | set((10, y) for y in range(5, 9))
    sl = set((x, y) for x in range(3, 8) for y in range(7, 11))
    for half, (g, p, s) in enumerate((('grass', 'path', 'soil'), ('rgrass', 'road', None))):
        for y in range(H):
            for x in range(W):
                ox = half * W * T
                mock.alpha_composite(cell('%s_%d' % (g, (0, 0, 0, 1, 1, 2, 3, 4, 5, 2)[int(hsh(x, y) * 10) % 10])), (ox + x * T, y * T))
                for group, nm in ((pth, p), (sl, s)):
                    if nm and (x, y) in group:
                        m = (1 if (x, y - 1) in group else 0) | (2 if (x + 1, y) in group else 0) | (4 if (x, y + 1) in group else 0) | (8 if (x - 1, y) in group else 0)
                        nm2 = nm if not (nm == 'soil' and x > 5) else 'soilwet'
                        mock.alpha_composite(cell('%s_%d' % (nm2, m)), (ox + x * T, y * T))
    upscale(mock, 2).save('/tmp/tiles.png')
