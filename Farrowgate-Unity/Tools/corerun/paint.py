"""Paint the frames Shots.cs wrote out into PNGs, the way the game's renderer
does: the world's sprites drawn in order with alpha, then multiplied by the
light (ambient plus every lamp, stored at half strength), then the interface
on top, unlit.

    python paint.py <content root> <folder of frame .json files>
"""
import json, math, os, sys
import numpy as np
from PIL import Image

root, folder = sys.argv[1], sys.argv[2]
cache = {}


def sheet(src):
    if src in cache:
        return cache[src]
    if src.startswith('raw:'):
        _, name, w, h = src.split(':')
        a = np.frombuffer(open(os.path.join(folder, name), 'rb').read(), dtype=np.uint8).reshape(int(h), int(w), 4)
    else:
        a = np.asarray(Image.open(os.path.join(root, src)).convert('RGBA'))
    cache[src] = a.astype(np.float32) / 255.0
    return cache[src]


def piece(sheets, q):
    """The quad's pixels, sized, flipped, tinted and flashed; and where its top-left goes."""
    sid, sx, sy, sw, sh, x, y, w, h, px, py, rot, fx, fy, tr, tg, tb, ta, fr, fg, fb, fa = q
    src = sheet(sheets[str(int(sid))])
    sx, sy, sw, sh = int(round(sx)), int(round(sy)), max(1, int(round(sw))), max(1, int(round(sh)))
    img = src[sy:sy + sh, sx:sx + sw]
    if img.size == 0:
        return None
    w, h = max(1, int(round(w))), max(1, int(round(h)))
    if (w, h) != (img.shape[1], img.shape[0]):
        img = np.asarray(Image.fromarray((img * 255).astype(np.uint8)).resize((w, h), Image.NEAREST)).astype(np.float32) / 255.0
    if fx:
        img = img[:, ::-1]
    if fy:
        img = img[::-1, :]
    img = img * np.array([tr, tg, tb, ta], dtype=np.float32)
    if fa > 0:
        img[..., :3] = img[..., :3] * (1 - fa) + np.array([fr, fg, fb], dtype=np.float32) * fa
    if abs(rot) > 1e-4:
        # turn about the pivot: put the pivot in the middle of a square, turn the square
        d = int(math.ceil(2 * math.hypot(max(px, w - px), max(py, h - py)))) + 2
        c = d / 2.0
        big = np.zeros((d, d, 4), dtype=np.float32)
        ox, oy = int(round(c - px)), int(round(c - py))
        big[oy:oy + h, ox:ox + w] = img[:max(0, d - oy), :max(0, d - ox)]
        im = Image.fromarray((np.clip(big, 0, 1) * 255).astype(np.uint8)).rotate(-math.degrees(rot), resample=Image.NEAREST, center=(c, c))
        return np.asarray(im).astype(np.float32) / 255.0, x - c, y - c
    return img, x - px, y - py


def blit(canvas, img, x, y, mode):
    H, W = canvas.shape[:2]
    x, y = int(round(x)), int(round(y))
    h, w = img.shape[:2]
    x0, y0, x1, y1 = max(0, x), max(0, y), min(W, x + w), min(H, y + h)
    if x0 >= x1 or y0 >= y1:
        return
    part = img[y0 - y:y1 - y, x0 - x:x1 - x]
    dst = canvas[y0:y1, x0:x1]
    if mode == 'add':
        # a light: its colour times its alpha, at half strength (the buffer holds half)
        dst[..., :3] += part[..., :3] * part[..., 3:4] * 0.5
    else:
        a = part[..., 3:4]
        dst[..., :3] = part[..., :3] * a + dst[..., :3] * (1 - a)


def paint(path):
    f = json.load(open(path))
    sheets = f['sheets']
    cx, cy = f['cam']
    W, H = 480, 270
    world = np.zeros((H, W, 4), dtype=np.float32)
    world[..., :3] = f['clear']
    for q in f['world']:
        p = piece(sheets, q)
        if p:
            blit(world, p[0], p[1] - cx, p[2] - cy, 'over')
    light = np.zeros((H, W, 4), dtype=np.float32)
    light[..., :3] = np.minimum(1.0, np.array(f['ambient']) * 0.5)
    for q in f['lights']:
        p = piece(sheets, q)
        if p:
            blit(light, p[0], p[1] - cx, p[2] - cy, 'add')
    out = np.clip(world[..., :3] * np.clip(light[..., :3], 0, 1) * 2.0, 0, 1)
    final = np.zeros((H, W, 4), dtype=np.float32)
    final[..., :3] = out
    for q in f['ui']:
        p = piece(sheets, q)
        if p:
            blit(final, p[0], p[1], p[2], 'over')
    Image.fromarray((final[..., :3] * 255).astype(np.uint8)).save(path[:-5] + '.png')


for name in sorted(os.listdir(folder)):
    if name.endswith('.json'):
        paint(os.path.join(folder, name))
        print('painted', name[:-5])
