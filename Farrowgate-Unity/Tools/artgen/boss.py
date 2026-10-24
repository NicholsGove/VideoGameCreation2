"""Old Harrow: a combine harvester regrown together with the herd it once
fed. Three views (side, front, back), four animation frames each, in a
normal and a burning palette. Much larger and busier than anything else in
the Windbreak, on purpose."""
import math, os, json, random
from core import *
from enemies import limb
from PIL import Image

BW, BH = 120, 96
GROUND = 88


def box(b, x0, y0, x1, y1, ramp, base=3):
    b.rect(x0, y0, x1, y1, ramp, base)
    b.hline(x0, x1, y0, ramp, base + 1)
    b.vline(x0, y0, y1, ramp, base + 1)
    b.hline(x0, x1, y1, ramp, base - 1)
    b.vline(x1, y0, y1, ramp, base - 1)
    b.px(x0, y0, ramp, base + 2)


def weather(b, x0, y0, x1, y1, ramp, seed, streaks=True):
    """Rust blooms, drips and dents on a metal panel."""
    rnd = random.Random(seed)
    for _ in range((x1 - x0) * (y1 - y0) // 14):
        x, y = rnd.randint(x0 + 1, x1 - 1), rnd.randint(y0 + 1, y1 - 1)
        g = b.get(x, y)
        if g and g[0] == ramp:
            b.px(x, y, ramp, max(1, g[1] - 1))
            if rnd.random() < 0.4:
                b.px(x + 1, y, ramp, max(1, g[1] - 1))
    if streaks:
        for _ in range((x1 - x0) // 7):
            x = rnd.randint(x0 + 1, x1 - 1)
            L = rnd.randint(3, 8)
            y = rnd.randint(y0 + 1, max(y0 + 1, y1 - L - 1))
            for t in range(L):
                g = b.get(x, y + t)
                if g and g[0] == ramp:
                    b.px(x, y + t, LEATHER, 2 if t < L - 1 else 3)


def rivets(b, x0, x1, y, step=6):
    for x in range(x0, x1, step):
        b.px(x, y, STEEL, 5)
        b.px(x, y + 1, INK, 2)


def wheel(b, cx, cy, r, turn=0):
    b.ellipse(cx, cy, r, r, DARK, 2)
    b.ellipse(cx, cy, r - 2, r - 2, DARK, 3)
    b.ellipse(cx - 1, cy - 1, r - 4, r - 4, DARK, 2)
    b.ellipse(cx, cy, r * 0.42, r * 0.42, STEEL, 3)
    b.ellipse(cx - 1, cy - 1, r * 0.2, r * 0.2, STEEL, 5)
    # tread lugs
    n = max(8, int(r * 1.4))
    for k in range(n):
        a = (k + turn * 0.5) / n * math.tau
        b.px(cx + math.cos(a) * r, cy + math.sin(a) * r, DARK, 4)
        b.px(cx + math.cos(a) * (r - 1), cy + math.sin(a) * (r - 1), DARK, 4)
    # mud
    for k in range(5):
        a = math.pi * 0.2 + k * 0.5
        b.px(cx + math.cos(a) * (r - 1), cy + math.sin(a) * (r - 1), DIRT, 3)


def fur_hump(b, cx, cy, rx, ry, seed):
    b.ellipse(cx, cy, rx, ry, LEATHER, 3)
    rnd = random.Random(seed)
    for y in range(int(cy - ry) - 1, int(cy + ry) + 2):
        for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
            g = b.get(x, y)
            if not g or g[0] != LEATHER:
                continue
            dx, dy = (x - cx) / rx, (y - cy) / ry
            s = 3
            if dy < -0.3 and dx < 0.3:
                s = 4
            if dy > 0.4 or dx > 0.6:
                s = 2
            if rnd.random() < 0.18:
                s = max(1, s - 1)
            b.px(x, y, LEATHER, s)
    for x in range(int(cx - rx) + 1, int(cx + rx), 2):
        t = math.sqrt(max(0, 1 - ((x - cx) / rx) ** 2))
        b.px(x, cy - ry * t - 1, DARK, 2)


def hog_head(b, x, y, flip=False, seed=0):
    s = -1 if flip else 1
    b.ellipse(x, y, 5, 4, LEATHER, 3)
    b.ellipse(x - s, y - 1, 3, 2, LEATHER, 4)
    b.rect(min(x + s * 3, x + s * 7), y, max(x + s * 3, x + s * 7), y + 2, LEATHER, 3)
    b.px(x + s * 7, y, LIP, 3)
    b.px(x + s * 7, y + 2, LIP, 2)
    b.px(x + s * 5, y + 3, BONE, 4)
    b.px(x + s * 5, y + 2, BONE, 5)
    b.px(x + s * 1, y - 1, EMBER, 5)
    b.px(x + s * 2, y - 1, EMBER, 3)
    b.px(x - s * 2, y - 4, LEATHER, 2)
    b.px(x - s * 3, y - 5, LEATHER, 2)


def horns(b, x, y, span, up=10):
    for sgn in (-1, 1):
        pts = [(x + sgn * 2, y), (x + sgn * (span * 0.6), y - 1), (x + sgn * span, y - up * 0.5), (x + sgn * (span - 2), y - up)]
        limb(b, pts, 3, BONE)
        b.px(x + sgn * (span - 2), y - up - 1, BONE, 5)


def reel(b, x0, y0, x1, y1, turn, horizontal):
    """The rotating bat reel in front of the cutter bar."""
    b.rect(x0, y0, x1, y1, DARK, 2)
    if horizontal:
        n = 4
        for k in range(n):
            ph = ((k + turn * 0.25) % n) / n
            y = y0 + int(ph * (y1 - y0))
            sh = 5 if ph < 0.3 else (4 if ph < 0.6 else 2)
            b.hline(x0, x1, y, STRAW, sh)
            for x in range(x0 + 2, x1, 6):
                b.px(x, y + 1, STEEL, 4)
        b.vline(x0, y0, y1, STEEL, 4)
        b.vline(x1, y0, y1, STEEL, 2)
        b.vline((x0 + x1) // 2, y0, y1, STEEL, 3)
    else:
        n = 4
        for k in range(n):
            ph = ((k + turn * 0.25) % n) / n
            y = y0 + int(ph * (y1 - y0))
            sh = 5 if ph < 0.3 else (4 if ph < 0.6 else 2)
            b.hline(x0, x1, y, STRAW, sh)
            b.px(x1, y + 1, STEEL, 4)
        b.vline(x0 + 1, y0, y1, STEEL, 3)


def exhaust(b, x, y_top, y_bot, frame):
    b.rect(x, y_top, x + 3, y_bot, STEEL, 3)
    b.vline(x, y_top, y_bot, STEEL, 4)
    b.vline(x + 3, y_top, y_bot, STEEL, 2)
    b.rect(x - 1, y_top, x + 4, y_top + 1, DARK, 3)
    for k in range(3):
        yy = y_top - 4 - k * 5 - frame
        r = 2 + k
        if yy - r > 0:
            b.ellipse(x + 2 - k * 2 + (frame % 2), yy, r, r - 0.5, STONE, 2 + k if k < 2 else 4)


def side(frame, burning=False):
    b = Buf(BW, BH)
    shake = [0, 1, 0, 1][frame]
    oy = shake
    # far-side wheels peek below the body
    wheel(b, 30, GROUND - 8, 8, frame)
    wheel(b, 74, GROUND - 11, 11, frame)
    # header: cutter platform reaching out in front
    box(b, 86, 62 + oy, 116, 80 + oy, STRAW, 3)
    weather(b, 86, 62 + oy, 116, 80 + oy, STRAW, 5, streaks=False)
    reel(b, 92, 50 + oy, 112, 72 + oy, frame, False)
    for x in range(88, 117, 3):                      # cutter teeth
        b.px(x, 81 + oy, STEEL, 5)
        b.px(x, 82 + oy, STEEL, 3)
        b.px(x + 1, 81 + oy, STEEL, 3)
    box(b, 76, 52 + oy, 90, 70 + oy, DARK, 3)        # feeder throat
    # grain tank
    box(b, 18, 30 + oy, 74, 62 + oy, RUST, 3)
    weather(b, 18, 30 + oy, 74, 62 + oy, RUST, 11)
    for x in (32, 46, 60):
        b.vline(x, 31 + oy, 61 + oy, RUST, 2)
        b.vline(x + 1, 31 + oy, 61 + oy, RUST, 4)
    rivets(b, 20, 74, 32 + oy)
    rivets(b, 20, 74, 59 + oy)
    # faded Granary Office mark
    for a in range(0, 360, 20):
        b.px(39 + math.cos(math.radians(a)) * 6, 46 + oy + math.sin(math.radians(a)) * 6, BONE, 3)
    b.vline(39, 42 + oy, 50 + oy, BONE, 3)
    b.px(38, 43 + oy, BONE, 4)
    b.px(40, 44 + oy, BONE, 4)
    b.px(38, 45 + oy, BONE, 4)
    # engine at the rear: the weak point glows
    box(b, 6, 38 + oy, 20, 60 + oy, DARK, 3)
    for y in range(42, 58, 3):
        b.hline(8, 16, y + oy, EMBER, 4 if (y + frame) % 2 == 0 else 3)
        b.px(8, y + oy, EMBER, 5)
    b.rect(3, 44 + oy, 6, 48 + oy, STEEL, 3)
    b.rect(3, 52 + oy, 6, 55 + oy, STEEL, 2)
    exhaust(b, 22, 12 + oy, 30 + oy, frame)
    # cab
    box(b, 62, 20 + oy, 86, 52 + oy, RUST, 4)
    weather(b, 62, 20 + oy, 86, 52 + oy, RUST, 3)
    b.rect(66, 24 + oy, 82, 40 + oy, PORTAL, 2)
    b.rect(66, 24 + oy, 82, 26 + oy, PORTAL, 3)
    b.line(68, 26 + oy, 74, 38 + oy, PORTAL, 5)
    b.line(74, 38 + oy, 78, 32 + oy, PORTAL, 4)
    b.rect(65, 23 + oy, 83, 23 + oy, DARK, 2)
    b.rect(65, 41 + oy, 83, 41 + oy, DARK, 2)
    # something sits where the driver sat
    b.ellipse(75, 34 + oy, 5, 5, INK, 1)
    b.px(73, 33 + oy, EMBER, 5)
    b.px(77, 33 + oy, EMBER, 5)
    b.px(73, 34 + oy, EMBER, 3)
    b.px(77, 34 + oy, EMBER, 3)
    # the herd, grown into the chassis
    fur_hump(b, 34, 27 + oy, 14, 7, 1)
    fur_hump(b, 54, 24 + oy, 10, 6, 2)
    for k, x in enumerate((26, 36, 46)):            # ribs arching over the tank
        limb(b, [(x, 34 + oy), (x + 3, 24 + oy), (x + 9, 22 + oy)], 2, BONE)
    horns(b, 76, 20 + oy, 12, 10)
    hog_head(b, 50, 50 + oy, False)
    hog_head(b, 28, 54 + oy, True)
    # hooved legs hanging from the belly, pawing
    for k, x in enumerate((36, 44, 58)):
        sw = [0, 1, 2, 1][(frame + k) % 4]
        limb(b, [(x, 62 + oy), (x + sw, 68 + oy), (x + sw * 2 - 1, 74 + oy)], 2, LEATHER)
        b.rect(x + sw * 2 - 2, 75 + oy, x + sw * 2, 76 + oy, DARK, 2)
    # tail
    limb(b, [(6, 40 + oy), (2, 36 + oy), (3, 30 + oy), (1, 26 + oy)], 2, LEATHER)
    b.px(1, 25 + oy, DARK, 2)
    b.px(2, 24 + oy, DARK, 2)
    # near wheels
    wheel(b, 24, GROUND - 9, 9, frame)
    wheel(b, 68, GROUND - 13, 13, frame)
    b.outline(ramp_override=INK)
    return b


def front(frame, burning=False):
    b = Buf(BW, BH)
    cx = BW // 2
    oy = [0, 1, 0, 1][frame]
    # tank behind
    box(b, cx - 30, 20 + oy, cx + 30, 52 + oy, RUST, 3)
    weather(b, cx - 30, 20 + oy, cx + 30, 52 + oy, RUST, 21)
    rivets(b, cx - 28, cx + 30, 22 + oy)
    exhaust(b, cx + 22, 4 + oy, 20 + oy, frame)
    fur_hump(b, cx - 20, 19 + oy, 11, 6, 3)
    fur_hump(b, cx + 12, 18 + oy, 9, 5, 4)
    for sgn in (-1, 1):
        limb(b, [(cx + sgn * 30, 30 + oy), (cx + sgn * 34, 22 + oy), (cx + sgn * 28, 16 + oy)], 2, BONE)
    # wheels
    for sgn in (-1, 1):
        x = cx + sgn * 34
        b.rect(x - 5, 46, x + 5, GROUND - 4, DARK, 2)
        b.rect(x - 4, 47, x + 3, GROUND - 5, DARK, 3)
        for y in range(48 + (frame % 3), GROUND - 4, 3):
            b.hline(x - 5, x + 5, y, DARK, 4)
        b.px(x - 3, GROUND - 5, DIRT, 3)
        b.px(x + 2, GROUND - 6, DIRT, 3)
    # cab: the windows read as eyes
    box(b, cx - 16, 24 + oy, cx + 16, 58 + oy, RUST, 4)
    weather(b, cx - 16, 24 + oy, cx + 16, 58 + oy, RUST, 7)
    b.rect(cx - 13, 28 + oy, cx - 2, 42 + oy, PORTAL, 2)
    b.rect(cx + 2, 28 + oy, cx + 13, 42 + oy, PORTAL, 2)
    b.hline(cx - 13, cx - 2, 28 + oy, PORTAL, 4)
    b.hline(cx + 2, cx + 13, 28 + oy, PORTAL, 4)
    b.line(cx - 11, 30 + oy, cx - 6, 40 + oy, PORTAL, 5)
    b.line(cx + 5, 40 + oy, cx + 11, 31 + oy, PORTAL, 5)
    b.ellipse(cx - 7, 36 + oy, 3, 3, INK, 1)
    b.ellipse(cx + 8, 36 + oy, 3, 3, INK, 1)
    for ex in (cx - 7, cx + 8):
        b.px(ex, 36 + oy, EMBER, 5)
        b.px(ex - 1, 36 + oy, EMBER, 4)
        b.px(ex, 37 + oy, EMBER, 3)
    for y in range(47, 56, 2):                       # grille like bared teeth
        b.hline(cx - 10, cx + 10, y + oy, DARK, 2)
        for x in range(cx - 9, cx + 10, 3):
            b.px(x, y + oy, BONE, 4)
    horns(b, cx, 25 + oy, 22, 14)
    hog_head(b, cx - 26, 44 + oy, True)
    hog_head(b, cx + 26, 46 + oy, False)
    # header: the full width of the mouth
    box(b, cx - 52, 62 + oy, cx + 52, 80 + oy, STRAW, 3)
    weather(b, cx - 52, 62 + oy, cx + 52, 80 + oy, STRAW, 9, streaks=False)
    reel(b, cx - 48, 56 + oy, cx + 48, 72 + oy, frame, True)
    for x in range(cx - 51, cx + 52, 3):
        b.px(x, 81 + oy, STEEL, 5)
        b.px(x, 82 + oy, STEEL, 4)
        b.px(x, 83 + oy, STEEL, 2)
        b.px(x + 1, 81 + oy, STEEL, 3)
    b.outline(ramp_override=INK)
    return b


def back(frame, burning=False):
    b = Buf(BW, BH)
    cx = BW // 2
    oy = [0, 1, 0, 1][frame]
    # the header is far away at the top
    box(b, cx - 50, 22 + oy, cx + 50, 32 + oy, STRAW, 2)
    for x in range(cx - 48, cx + 50, 6):
        b.px(x, 21 + oy, STEEL, 4)
    # cab roof and horns
    box(b, cx - 15, 14 + oy, cx + 15, 34 + oy, RUST, 4)
    horns(b, cx, 16 + oy, 20, 12)
    # wheels
    for sgn in (-1, 1):
        x = cx + sgn * 34
        b.rect(x - 6, 50, x + 6, GROUND - 2, DARK, 2)
        b.rect(x - 5, 51, x + 4, GROUND - 3, DARK, 3)
        for y in range(52 + (2 - frame % 3), GROUND - 2, 3):
            b.hline(x - 6, x + 6, y, DARK, 4)
        b.px(x - 3, GROUND - 3, DIRT, 3)
    # tank
    box(b, cx - 32, 28 + oy, cx + 32, 70 + oy, RUST, 3)
    weather(b, cx - 32, 28 + oy, cx + 32, 70 + oy, RUST, 31)
    for x in (cx - 16, cx, cx + 16):
        b.vline(x, 29 + oy, 69 + oy, RUST, 2)
        b.vline(x + 1, 29 + oy, 69 + oy, RUST, 4)
    rivets(b, cx - 30, cx + 32, 30 + oy)
    fur_hump(b, cx - 14, 28 + oy, 14, 7, 5)
    fur_hump(b, cx + 16, 27 + oy, 11, 6, 6)
    for sgn in (-1, 1):
        limb(b, [(cx + sgn * 32, 44 + oy), (cx + sgn * 37, 36 + oy), (cx + sgn * 31, 30 + oy)], 2, BONE)
    exhaust(b, cx - 26, 8 + oy, 28 + oy, frame)
    # the engine: wide open, glowing. Hit this.
    box(b, cx - 16, 46 + oy, cx + 16, 76 + oy, DARK, 3)
    for y in range(50, 74, 3):
        b.hline(cx - 13, cx + 13, y + oy, EMBER, 4 if (y + frame) % 2 == 0 else 3)
        b.hline(cx - 13, cx - 8, y + oy, EMBER, 5)
    b.rect(cx - 20, 52 + oy, cx - 17, 58 + oy, STEEL, 3)
    b.rect(cx + 17, 60 + oy, cx + 20, 66 + oy, STEEL, 2)
    b.px(cx - 20, 52 + oy, STEEL, 5)
    # tails
    limb(b, [(cx - 6, 76 + oy), (cx - 9, 82 + oy), (cx - 7, 86)], 2, LEATHER)
    limb(b, [(cx + 8, 76 + oy), (cx + 12, 81 + oy), (cx + 10, 85)], 2, LEATHER)
    hog_head(b, cx - 30, 60 + oy, True)
    b.outline(ramp_override=INK)
    return b


def wreck():
    """What is left after the fight."""
    b = side(0)
    w = Buf(BW, BH)
    # tipped and sunk: shift down and crop
    w.blit(b, dy=10)
    for y in range(BH):
        for x in range(BW):
            g = w.get(x, y)
            if not g:
                continue
            if g[0] in (EMBER, PORTAL):
                w.px(x, y, DARK, 2)
            elif g[0] == RUST:
                w.px(x, y, RUST, max(1, g[1] - 1))
            if y > GROUND - 2:
                w.erase(x, y)
    for x in range(10, 110, 4):
        w.px(x, GROUND - 2, GRASS, 3)
        w.px(x + 1, GROUND - 3, GRASS, 4)
    return w


def fire_frames():
    out = []
    for f in range(4):
        b = Buf(32, 32)
        rnd = random.Random(40 + f)
        for k in range(5):
            x = 6 + k * 5 + rnd.randint(-1, 1)
            h = rnd.randint(8, 18)
            for t in range(h):
                wv = int(round(math.sin((t + f * 2) * 0.7) * 1.5))
                wdt = max(1, int((1 - t / h) * 3.5))
                for dx in range(-wdt, wdt + 1):
                    s = 5 if abs(dx) < wdt * 0.4 and t < h * 0.5 else (4 if t < h * 0.7 else 3)
                    b.px(x + dx + wv, 30 - t, EMBER if s > 3 or abs(dx) < wdt else RED, s if s <= 5 else 5)
        out.append(b)
    return out


NORMAL = {}
BURN = {RUST: '#5a3026', STRAW: '#8a6a3a', LEATHER: '#4a342a', PORTAL: '#f08a2a', BONE: '#b8a888'}


def write_all(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    meta = {'frame': [BW, BH], 'origin': [BW // 2, GROUND], 'frames': 4, 'views': ['side', 'down', 'up']}
    for name, over in (('harrow', NORMAL), ('harrow_burning', BURN)):
        pal = build_palette(over)
        img = Image.new('RGBA', (BW * 4, BH * 3), (0, 0, 0, 0))
        for vi, fn in enumerate((side, front, back)):
            for f in range(4):
                img.alpha_composite(fn(f).image(pal), (f * BW, vi * BH))
        img.save(os.path.join(out_dir, name + '.png'), optimize=True)
    wreck().image().save(os.path.join(out_dir, 'harrow_wreck.png'), optimize=True)
    fire = Image.new('RGBA', (32 * 4, 32), (0, 0, 0, 0))
    for i, f in enumerate(fire_frames()):
        fire.alpha_composite(f.image(), (i * 32, 0))
    fire.save(os.path.join(out_dir, 'fire.png'), optimize=True)
    with open(os.path.join(out_dir, 'boss.json'), 'w') as f:
        json.dump(meta, f, indent=1)


if __name__ == '__main__':
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build', 'boss')
    write_all(out)
    im = Image.open(os.path.join(out, 'harrow.png'))
    bg = Image.new('RGBA', (BW * 2, BH * 3), (122, 106, 85, 255))
    bg.alpha_composite(im.crop((0, 0, BW * 2, BH * 3)))
    upscale(bg, 4).save('/tmp/boss.png')
