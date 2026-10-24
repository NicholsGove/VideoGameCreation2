"""Props: everything that stands on the ground. Buildings, furniture, gates,
trees, rocks, crops, wrecks and the small debris that tells the story.
Each prop is drawn at its real pixel size and packed into one atlas."""
import math, os, json, random
from core import *
from boss import box, weather, rivets, wheel
from enemies import limb
from env import HOME, REGION, hsh
from PIL import Image
import numpy as np

PROPS = {}      # name -> dict(frames=[Buf], origin=(x, y), pal='home'|'region')


def reg(name, frames, origin, pal='home'):
    if isinstance(frames, Buf):
        frames = [frames]
    PROPS[name] = dict(frames=frames, origin=origin, pal=pal)


def blob(b, cx, cy, rx, ry, ramp, seed=0, speck=0.0):
    rnd = random.Random(seed)
    for y in range(int(cy - ry) - 1, int(cy + ry) + 2):
        for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
            dx, dy = (x - cx) / rx, (y - cy) / ry
            if dx * dx + dy * dy > 1.0:
                continue
            s = 3
            lit = -dx * 0.6 - dy * 0.8
            if lit > 0.45:
                s = 4
            if lit > 0.8:
                s = 5
            if lit < -0.25:
                s = 2
            if lit < -0.7:
                s = 1
            if speck and rnd.random() < speck:
                s = max(1, min(5, s + rnd.choice((-1, 1))))
            b.px(x, y, ramp, s)


def shadow(b, cx, cy, rx, ry):
    """A baked ground shadow, drawn in ink and made translucent on output
    (band 3 marks the pixels as shadow)."""
    for y in range(int(cy - ry - 1), int(cy + ry + 2)):
        for x in range(int(cx - rx - 1), int(cx + rx + 2)):
            if ((x - cx) / max(0.01, rx)) ** 2 + ((y - cy) / max(0.01, ry)) ** 2 <= 1.0 and b.inside(x, y):
                b.px(x, y, INK, 0)
                b.band[int(y), int(x)] = 3


# =============================================================== buildings and furniture

def wall(ramp_top, ramp_front, kind, seed):
    b = Buf(16, 30)
    rnd = random.Random(seed)
    # top face
    b.rect(0, 0, 15, 11, ramp_top, 4)
    b.hline(0, 15, 0, ramp_top, 5)
    b.hline(0, 15, 11, ramp_top, 2)
    # front face
    b.rect(0, 12, 15, 29, ramp_front, 3)
    b.hline(0, 15, 12, ramp_front, 2)
    b.hline(0, 15, 29, ramp_front, 1)
    b.hline(0, 15, 28, ramp_front, 2)
    if kind == 'wood':
        for x in (0, 5, 10):
            b.vline(x, 13, 28, ramp_front, 2)
            b.vline(x + 1, 13, 27, ramp_front, 4)
        for x in (3, 8, 13):
            b.px(x, 14, STEEL, 4)
            b.px(x, 26, STEEL, 4)
        b.hline(0, 15, 5, ramp_top, 3)
        for _ in range(4):
            b.px(rnd.randint(1, 14), rnd.randint(15, 26), ramp_front, 2)
    elif kind == 'brick':
        for row in range(4):
            y = 13 + row * 4
            b.hline(0, 15, y + 3, ramp_front, 1)
            off = 0 if row % 2 == 0 else 4
            for x in range(off, 16, 8):
                b.vline(x, y, y + 2, ramp_front, 1)
            for x in range(16):
                if hsh(x, y, seed) < 0.2:
                    b.px(x, y + 1, ramp_front, 2)
                if hsh(x, y, seed + 1) < 0.1:
                    b.px(x, y, ramp_front, 4)
        # plaster patch and a creeping vine
        if seed % 2 == 0:
            b.rect(2, 14, 8, 20, LINEN, 3)
            b.hline(2, 8, 14, LINEN, 4)
            b.px(8, 20, ramp_front, 3)
            b.px(2, 19, ramp_front, 3)
        else:
            x = 11
            for y in range(13, 28):
                b.px(x, y, GREEN, 3 if y % 2 else 2)
                if y % 3 == 0:
                    b.px(x + 1, y, GREEN, 4)
                x += rnd.choice((-1, 0, 0, 1))
                x = max(9, min(14, x))
        b.px(4, 3, ramp_top, 2)
        b.px(11, 7, ramp_top, 2)
    elif kind == 'rock':
        for _ in range(5):
            cx, cy = rnd.randint(2, 13), rnd.randint(14, 26)
            blob(b, cx, cy, rnd.randint(2, 4), rnd.randint(2, 3), ramp_front)
        for _ in range(3):
            cx, cy = rnd.randint(2, 13), rnd.randint(2, 9)
            blob(b, cx, cy, rnd.randint(2, 4), 2, ramp_top)
        b.hline(0, 15, 29, ramp_front, 1)
    return b


def furniture():
    # bed
    b = Buf(16, 28)
    box(b, 1, 2, 14, 7, WOOD, 3)                       # headboard
    b.rect(1, 8, 14, 24, LINEN, 4)
    b.rect(3, 9, 12, 13, LINEN, 5)                     # pillow
    b.hline(3, 12, 13, LINEN, 3)
    b.rect(1, 15, 14, 24, RED, 3)                      # quilt
    b.hline(1, 14, 15, RED, 4)
    for y in range(17, 24, 3):
        for x in range(2, 14, 3):
            b.px(x, y, RED, 5)
            b.px(x + 1, y + 1, RED, 2)
    b.vline(14, 15, 24, RED, 2)
    box(b, 1, 25, 14, 27, WOOD, 3)
    b.outline(ramp_override=INK)
    reg('bed', b, (8, 20))
    # chest
    b = Buf(16, 16)
    box(b, 1, 6, 14, 14, WOOD, 3)
    box(b, 1, 2, 14, 6, WOOD, 4)
    b.vline(4, 2, 14, STEEL, 3)
    b.vline(11, 2, 14, STEEL, 3)
    b.rect(7, 6, 8, 8, BRASS, 4)
    b.px(7, 6, BRASS, 5)
    b.hline(1, 14, 6, WOOD, 1)
    b.outline(ramp_override=INK)
    reg('chest', b, (8, 10))
    # workbench
    b = Buf(18, 20)
    box(b, 0, 7, 17, 10, WOOD, 4)
    b.rect(1, 11, 3, 18, WOOD, 2)
    b.rect(14, 11, 16, 18, WOOD, 2)
    b.hline(1, 16, 15, WOOD, 2)
    b.rect(2, 3, 5, 6, STEEL, 3)                       # vise
    b.px(2, 3, STEEL, 5)
    b.hline(1, 6, 6, STEEL, 2)
    b.rect(9, 5, 14, 6, STEEL, 4)                      # saw
    b.rect(13, 3, 15, 6, RED, 3)
    b.rect(8, 2, 9, 4, WOOD, 3)                        # hammer
    b.rect(7, 1, 10, 2, STEEL, 3)
    b.outline(ramp_override=INK)
    reg('workbench', b, (9, 14))
    # mirror
    b = Buf(12, 28)
    box(b, 1, 1, 10, 22, WOOD, 3)
    b.rect(3, 3, 8, 20, PORTAL, 5)
    b.rect(3, 12, 8, 20, PORTAL, 4)
    b.line(4, 5, 7, 11, LINEN, 5)
    b.px(7, 5, LINEN, 5)
    b.rect(0, 23, 2, 26, WOOD, 2)
    b.rect(9, 23, 11, 26, WOOD, 2)
    b.outline(ramp_override=INK)
    reg('mirror', b, (6, 22))
    # shipping bin
    b = Buf(18, 20)
    box(b, 1, 8, 16, 18, WOOD, 3)
    for x in (5, 9, 13):
        b.vline(x, 9, 17, WOOD, 2)
    box(b, 0, 3, 17, 7, GREEN, 3)
    b.rect(3, 10, 14, 15, LINEN, 4)
    for (x, y) in ((4, 11), (5, 11), (4, 12), (5, 13), (4, 14), (5, 14),      # a tally mark sign
                   (8, 11), (8, 12), (8, 13), (8, 14), (10, 11), (10, 12), (10, 13), (10, 14), (12, 11), (12, 12), (12, 13), (12, 14)):
        b.px(x, y, INK, 2)
    b.line(7, 14, 13, 11, RED, 3)
    b.outline(ramp_override=INK)
    reg('bin', b, (9, 14))
    # well
    b = Buf(26, 34)
    blob(b, 13, 25, 11, 6, STONE, 2, 0.15)
    b.ellipse(13, 24, 8, 3.5, BLUE, 2)
    b.ellipse(12, 23, 4, 1.5, BLUE, 4)
    b.rect(3, 6, 5, 24, WOOD, 3)
    b.rect(20, 6, 22, 24, WOOD, 2)
    for i in range(6):
        b.hline(1 + i, 24 - i, 5 - i if i < 5 else 0, RED, 3 if i % 2 else 4)
    b.hline(0, 25, 6, RED, 2)
    b.hline(6, 19, 9, WOOD, 2)
    b.vline(13, 9, 16, LINEN, 3)
    box(b, 11, 16, 15, 19, WOOD, 3)
    b.outline(ramp_override=INK)
    reg('well', b, (13, 27))


def stall():
    b = Buf(52, 50)
    # counter
    box(b, 2, 34, 49, 46, WOOD, 3)
    for x in range(6, 48, 6):
        b.vline(x, 35, 45, WOOD, 2)
    box(b, 1, 30, 50, 34, WOOD, 4)
    # posts
    b.rect(3, 10, 5, 30, WOOD, 2)
    b.rect(46, 10, 48, 30, WOOD, 2)
    b.vline(3, 10, 30, WOOD, 4)
    # striped awning with a scalloped edge
    for i in range(8):
        x0 = 1 + i * 6 + (1 if i == 7 else 0)
        c = RED if i % 2 == 0 else LINEN
        b.rect(1 + i * 6, 2, min(50, 6 + i * 6), 11, c, 3)
        b.hline(1 + i * 6, min(50, 6 + i * 6), 2, c, 5)
        b.hline(1 + i * 6, min(50, 6 + i * 6), 10, c, 2)
        b.rect(2 + i * 6, 12, min(49, 5 + i * 6), 13, c, 2)
    b.rect(49, 2, 50, 11, RED, 2)
    # goods: a rifle rack, seed sacks, a lantern
    b.hline(8, 20, 26, STEEL, 3)
    b.hline(8, 12, 27, WOOD, 3)
    b.hline(10, 22, 23, STEEL, 4)
    b.hline(10, 13, 24, WOOD, 2)
    blob(b, 30, 27, 4, 4, BURLAP, 3)
    blob(b, 38, 28, 3, 3, BURLAP, 4)
    b.px(30, 24, GREEN, 4)
    b.px(38, 26, STRAW, 5)
    b.rect(43, 22, 45, 29, STEEL, 2)
    b.rect(43, 24, 45, 27, EMBER, 5)
    b.outline(ramp_override=INK)
    reg('stall', b, (26, 42))


def hut(lit):
    b = Buf(68, 80)
    # walls
    box(b, 6, 38, 61, 74, WOOD, 3)
    for x in range(10, 60, 5):
        b.vline(x, 39, 73, WOOD, 2)
        b.vline(x + 1, 39, 72, WOOD, 4)
    b.hline(6, 61, 73, WOOD, 1)
    # door
    box(b, 28, 50, 39, 74, LEATHER, 3)
    b.vline(33, 51, 73, LEATHER, 2)
    b.px(37, 62, BRASS, 5)
    b.rect(26, 48, 41, 49, WOOD, 2)
    # window
    box(b, 44, 50, 56, 61, WOOD, 2)
    b.rect(45, 51, 55, 60, EMBER if lit else PORTAL, 5 if lit else 3)
    if lit:
        b.rect(45, 56, 55, 60, EMBER, 4)
    else:
        b.line(46, 52, 50, 58, PORTAL, 5)
    b.vline(50, 51, 60, WOOD, 2)
    b.hline(45, 55, 55, WOOD, 2)
    # a hanging sign with a pistol on it
    b.rect(11, 50, 22, 58, LINEN, 4)
    b.hline(11, 22, 50, LINEN, 5)
    b.hline(13, 19, 53, DARK, 2)
    b.rect(13, 54, 14, 56, DARK, 2)
    b.px(20, 53, DARK, 3)
    b.vline(13, 46, 49, STEEL, 3)
    b.vline(20, 46, 49, STEEL, 3)
    # roof: rows of shingles
    for i in range(13):
        y = 8 + i * 2.5
        inset = max(0, 12 - i * 1.2)
        x0, x1 = int(1 + inset), int(66 - inset)
        yy = int(y)
        for x in range(x0, x1 + 1):
            s = 3
            if (x + i * 3) % 6 == 0:
                s = 2
            if (x + i * 3) % 6 == 1:
                s = 4
            b.px(x, yy, RUST, s)
            b.px(x, yy + 1, RUST, s - 1 if s > 1 else 1)
            b.px(x, yy + 2, RUST, 2)
    b.hline(1, 66, 40, RUST, 1)
    b.hline(13, 54, 7, RUST, 5)
    # chimney
    box(b, 46, 0, 53, 12, STONE, 3)
    b.hline(45, 54, 0, STONE, 4)
    b.outline(ramp_override=INK)
    return b


def campfire():
    frames = []
    for f in range(5):
        b = Buf(18, 20)
        for k in range(8):
            a = k / 8.0 * math.tau
            x, y = 9 + math.cos(a) * 6.5, 14 + math.sin(a) * 3.2
            b.rect(x - 1, y - 1, x + 1, y, STONE, 3 if k < 5 else 2)
            b.px(x - 1, y - 1, STONE, 4)
        b.line(5, 14, 13, 12, WOOD, 2, width=2)
        b.line(5, 12, 13, 15, WOOD, 3, width=2)
        if f < 4:
            rnd = random.Random(f)
            for (cx, h) in ((7, 6), (9, 9), (11, 7)):
                hh = h + rnd.randint(-1, 1)
                for t in range(hh):
                    wv = int(round(math.sin((t + f * 1.7) * 0.9)))
                    wdt = 2 if t < hh * 0.4 else (1 if t < hh * 0.8 else 0)
                    for dx in range(-wdt, wdt + 1):
                        b.px(cx + dx + wv, 13 - t, EMBER, 5 if abs(dx) < wdt else (4 if t < hh * 0.6 else 3))
                b.px(cx, 13, BRASS, 5)
            b.px(6 + f, 2 + (f % 2), EMBER, 4)
        else:
            b.px(8, 12, EMBER, 2)
            b.px(10, 13, DARK, 2)
        b.outline(ramp_override=INK)
        frames.append(b)
    reg('campfire', frames, (9, 15))


def gate(glow, n=6, rooted=False):
    """The stone arch. glow is the ramp of the field inside it."""
    frames = []
    for f in range(n):
        b = Buf(44, 64)
        # pillars
        for x0 in (3, 31):
            box(b, x0, 14, x0 + 9, 58, STONE, 3)
            for y in range(18, 58, 7):
                b.hline(x0, x0 + 9, y, STONE, 2)
                b.px(x0 + 3 + (y % 3), y + 3, STONE, 2)
            b.rect(x0 - 1, 56, x0 + 10, 60, STONE, 2)
            b.hline(x0 - 1, x0 + 10, 56, STONE, 4)
            # carved runes that carry the glow
            for y in (24, 32, 40):
                b.px(x0 + 4, y, glow, 5 if (y // 8 + f) % 3 == 0 else 3)
                b.px(x0 + 5, y + 1, glow, 4)
                b.px(x0 + 4, y + 2, glow, 3)
        # lintel and keystone
        box(b, 1, 4, 42, 14, STONE, 3)
        b.hline(1, 42, 4, STONE, 5)
        for x in range(6, 40, 8):
            b.vline(x, 5, 13, STONE, 2)
        box(b, 18, 1, 25, 15, STONE, 4)
        b.rect(20, 5, 23, 10, glow, 4)
        b.px(21, 6, glow, 5)
        # moss
        for (x, y) in ((4, 15), (5, 16), (36, 15), (38, 16), (2, 5), (40, 6), (33, 57), (9, 57)):
            b.px(x, y, GREEN, 3)
            b.px(x + 1, y, GREEN, 4)
        if not rooted:
            # the field: slow vertical bands with bright motes rising
            for y in range(15, 58):
                for x in range(13, 31):
                    v = math.sin((x * 0.9) + (y * 0.25) - f * 1.05) + math.sin(y * 0.5 + f * 1.05)
                    s = 3
                    if v > 1.0:
                        s = 5
                    elif v > 0.2:
                        s = 4
                    elif v < -1.0:
                        s = 2
                    b.px(x, y, glow, s)
            rnd = random.Random(9)
            for k in range(9):
                x = rnd.randint(14, 29)
                y = 56 - ((rnd.randint(0, 40) + f * 7) % 41)
                b.px(x, y, LINEN, 5)
                b.px(x, y + 1, glow, 5)
        else:
            # pale roots closing the arch, a seed of light behind them
            b.rect(13, 15, 30, 57, INK, 1)
            b.ellipse(21.5, 38, 3 + (f % 2), 5 + (f % 2), EMBER, 3)
            b.ellipse(21.5, 38, 1.5, 3, EMBER, 5)
            rnd = random.Random(4)
            for k in range(9):
                x = 13 + k * 2 + rnd.randint(0, 1)
                pts = [(x, 58)]
                y = 58
                while y > 16 + rnd.randint(0, 14):
                    y -= rnd.randint(4, 8)
                    x += rnd.randint(-3, 3)
                    x = max(13, min(30, x))
                    pts.append((x, y))
                limb(b, pts, 2 if k % 3 == 0 else 1, BONE)
        b.outline(ramp_override=INK)
        frames.append(b)
    return frames


def exit_door(n=6):
    """The way onward: a doorway the Rootbed grows where a keeper falls. Two
    root trunks twist up and knot over an opening full of warm light, a
    worn doorstep at its foot. Nothing else in the Cuttings is this colour,
    so it reads from across a floor."""
    frames = []
    for f in range(n):
        b = Buf(36, 56)
        # the light in the doorway: bright core, warm edges, motes rising
        for y in range(12, 49):
            for x in range(11, 25):
                edge = min(x - 11, 24 - x)
                v = math.sin(y * 0.55 - f * 1.05) + math.sin(x * 0.8 + f * 0.5) * 0.5
                s = 5 if edge >= 4 else (4 if edge >= 2 else 3)
                if v > 1.0 and s < 5:
                    s += 1
                b.px(x, y, BRASS if edge < 2 else STRAW, s)
        # rounded top of the opening
        for (x, y) in ((11, 12), (12, 12), (11, 13), (24, 12), (23, 12), (24, 13), (11, 14), (24, 14)):
            b.erase(x, y)
        rnd = random.Random(21)
        for k in range(7):
            x = rnd.randint(12, 23)
            y = 47 - ((rnd.randint(0, 33) + f * 6) % 34)
            b.px(x, y, LINEN, 5)
            b.px(x, y + 1, LINEN, 4)
        lightmask = b.ramp != EMPTY
        # two trunks of twisted root, thicker at the foot
        frame = Buf(36, 56)
        for side, x0 in ((-1, 9), (1, 26)):
            pts = [(x0 + side * 2, 51), (x0 + side, 40), (x0, 28), (x0 + side * 0.5, 18), (x0 - side * 3, 10), (x0 - side * 7, 6)]
            limb(frame, pts, 4, BONE)
            # a second strand wound round the first
            pts2 = [(x0 - side, 51), (x0 + side * 2, 43), (x0 - side, 34), (x0 + side * 2, 25), (x0 - side * 1, 15), (x0 - side * 5, 8)]
            limb(frame, pts2, 2, WOOD)
            # roots gripping the ground
            limb(frame, [(x0 + side * 2, 50), (x0 + side * 5, 52), (x0 + side * 7, 53)], 2, BONE)
            limb(frame, [(x0, 51), (x0 + side * 1, 54)], 1, BONE)
        # the knot over the door
        frame.ellipse(17.5, 6, 6, 3.5, BONE, 3)
        frame.ellipse(17.5, 5, 4, 2, BONE, 4)
        frame.ellipse(17.5, 6.5, 2, 1.5, WOOD, 2)
        frame.px(17, 6, EMBER, 5)
        frame.px(18, 6, EMBER, 4)
        # buds of light along the trunks, lit in turn
        for i, (x, y) in enumerate(((8, 38), (27, 32), (9, 24), (26, 17))):
            on = (i + f) % 3 == 0
            frame.px(x, y, EMBER, 5 if on else 3)
            if on:
                frame.px(x, y - 1, STRAW, 5)
        frame.outline(ramp_override=INK)
        # doorstep
        step = Buf(36, 56)
        step.rect(8, 49, 27, 51, STONE, 3)
        step.hline(8, 27, 49, STONE, 5)
        step.hline(9, 26, 51, STONE, 2)
        for x in (12, 18, 23):
            step.px(x, 50, STONE, 2)
        step.outline(ramp_override=INK)
        b.blit(step)
        b.blit(frame)
        # keep the glow unoutlined where it meets the frame: light has no edge
        frames.append(b)
    return frames


def anchor():
    frames = []
    for f in range(4):
        b = Buf(16, 34)
        b.rect(7, 10, 8, 30, LINEN, 4)
        b.vline(8, 10, 30, LINEN, 2)
        b.px(7, 31, LINEN, 3)
        b.rect(6, 14, 9, 15, BRASS, 4)
        b.rect(6, 22, 9, 22, BRASS, 3)
        r = [2.5, 3.0, 3.5, 3.0][f]
        b.ellipse(7.5, 6, r, r, BRASS, 5)
        b.ellipse(7.5, 6, r - 1.2, r - 1.2, LINEN, 5)
        b.px(7, 6 - int(r) - 2, BRASS, 4) if f % 2 else None
        b.outline(ramp_override=INK)
        frames.append(b)
    reg('anchor', frames, (8, 31))


def small_things():
    # crates
    for name, ramp_, treasure in (('crate', WOOD, False), ('crate_treasure', VOID, True)):
        b = Buf(18, 20)
        box(b, 1, 4, 16, 18, ramp_, 3)
        box(b, 1, 4, 16, 7, ramp_, 4)
        b.line(2, 8, 15, 17, ramp_, 2)
        b.line(15, 8, 2, 17, ramp_, 2)
        b.vline(1, 4, 18, ramp_, 4)
        if treasure:
            b.rect(7, 9, 10, 13, BRASS, 4)
            b.px(8, 10, BRASS, 5)
            b.hline(1, 16, 5, BRASS, 3)
            b.hline(1, 16, 17, BRASS, 2)
        else:
            b.px(3, 5, STEEL, 4)
            b.px(14, 5, STEEL, 4)
        b.outline(ramp_override=INK)
        reg(name, b, (9, 14), 'region')
    b = Buf(18, 20)
    box(b, 1, 10, 16, 18, WOOD, 2)
    b.rect(3, 11, 14, 16, INK, 1)
    b.line(0, 9, 5, 5, WOOD, 3, width=2)
    b.line(12, 6, 17, 9, WOOD, 3, width=2)
    b.px(6, 14, STRAW, 3)
    b.outline(ramp_override=INK)
    reg('crate_open', b, (9, 14), 'region')
    # death cache: your own satchel
    b = Buf(16, 16)
    blob(b, 8, 10, 6, 5, LEATHER, 1)
    b.rect(5, 4, 10, 6, LEATHER, 2)
    b.hline(4, 11, 7, BRASS, 4)
    b.px(8, 9, BRASS, 5)
    b.outline(ramp_override=INK)
    reg('cache', b, (8, 13), 'region')
    # ledger page
    b = Buf(12, 12)
    b.rect(2, 1, 9, 10, LINEN, 4)
    b.px(9, 1, LINEN, 2)
    for y in (3, 5, 7):
        b.hline(3, 8 if y != 7 else 6, y, INK, 3)
    b.px(8, 9, RED, 3)
    b.outline(ramp_override=INK)
    reg('ledger', b, (6, 10), 'region')
    # herbs
    for i in range(2):
        b = Buf(14, 14)
        rnd = random.Random(i)
        for k in range(4):
            x, y = 3 + k * 2 + rnd.randint(0, 1), 11
            limb(b, [(x, y), (x + rnd.randint(-2, 2), y - 4), (x + rnd.randint(-3, 3), y - 7 - rnd.randint(0, 2))], 1, GREEN)
            b.px(x + rnd.randint(-1, 1), y - 8, LINEN, 5)
        blob(b, 5, 9, 3, 2, GREEN, i)
        blob(b, 9, 8, 3, 2, GREEN, i + 3)
        b.px(4, 5, LINEN, 5)
        b.px(10, 4, LINEN, 4)
        b.outline(ramp_override=INK)
        reg('herb_%d' % i, b, (7, 12), 'region')
    # hay bale
    b = Buf(30, 22)
    box(b, 1, 3, 28, 20, STRAW, 3)
    for y in range(4, 20):
        for x in range(2, 28):
            if hsh(x, y, 3) < 0.25:
                b.px(x, y, STRAW, 2 if hsh(x, y, 4) < 0.6 else 5)
    b.vline(9, 3, 20, LEATHER, 2)
    b.vline(20, 3, 20, LEATHER, 2)
    b.rect(1, 3, 28, 6, STRAW, 4)
    b.hline(1, 28, 3, STRAW, 5)
    for x in (4, 13, 24):
        b.px(x, 2, STRAW, 4)
        b.px(x + 1, 1, STRAW, 3)
    b.outline(ramp_override=INK)
    reg('hay', b, (15, 17), 'region')
    # silo
    b = Buf(30, 66)
    box(b, 3, 14, 26, 62, STEEL, 3)
    b.rect(3, 14, 9, 62, STEEL, 4)
    b.rect(21, 14, 26, 62, STEEL, 2)
    for y in range(22, 60, 9):
        b.hline(3, 26, y, STEEL, 2)
        rivets(b, 5, 26, y - 2, 5)
    for i in range(8):
        b.hline(5 + i, 24 - i, 12 - i, RUST, 3 if i % 2 else 4)
    b.hline(3, 26, 13, RUST, 2)
    b.rect(13, 1, 16, 4, STEEL, 3)
    weather(b, 3, 14, 26, 62, STEEL, 8)
    b.rect(11, 40, 18, 50, DARK, 2)                    # hatch
    b.px(17, 45, BRASS, 5)
    b.vline(23, 16, 60, DARK, 3)                       # ladder
    for y in range(18, 60, 4):
        b.hline(22, 24, y, DARK, 4)
    b.outline(ramp_override=INK)
    reg('silo', b, (15, 60), 'region')
    # fences
    for name, pal in (('fence', 'home'), ('rfence', 'region')):
        b = Buf(16, 18)
        b.rect(0, 6, 15, 7, WOOD, 4)
        b.rect(0, 11, 15, 12, WOOD, 3)
        for x in (2, 12):
            b.rect(x, 2, x + 1, 16, WOOD, 3)
            b.px(x, 2, WOOD, 5)
            b.px(x + 1, 16, WOOD, 2)
        if pal == 'region':
            b.erase(7, 6)
            b.erase(8, 6)
            b.px(6, 7, WOOD, 2)
        b.outline(ramp_override=INK)
        reg(name + '_h', b, (8, 14), pal)
        b = Buf(16, 20)
        b.rect(7, 0, 8, 18, WOOD, 3)
        b.vline(7, 0, 18, WOOD, 4)
        b.rect(5, 2, 10, 3, WOOD, 4)
        b.rect(5, 12, 10, 13, WOOD, 4)
        b.rect(6, 6, 9, 7, WOOD, 2)
        b.outline(ramp_override=INK)
        reg(name + '_v', b, (8, 14), pal)
    # door frame
    b = Buf(16, 30)
    b.rect(0, 0, 3, 29, WOOD, 3)
    b.rect(12, 0, 15, 29, WOOD, 2)
    b.vline(0, 0, 29, WOOD, 4)
    b.rect(0, 0, 15, 5, WOOD, 4)
    b.hline(0, 15, 0, WOOD, 5)
    b.hline(0, 15, 5, WOOD, 2)
    b.px(11, 16, BRASS, 5)
    b.outline(ramp_override=INK)
    reg('door', b, (8, 22))


def crops():
    def stage(kind, s):
        b = Buf(16, 24)
        base = 21
        if kind == 'potato':
            if s == 0:
                b.px(8, base - 1, GREEN, 3)
                b.px(7, base - 2, GREEN, 4)
                b.px(9, base - 2, GREEN, 4)
            else:
                r = [0, 3, 5, 6][s]
                blob(b, 8, base - r, r, r * 0.8, GREEN, 1, 0.2)
                if s >= 2:
                    blob(b, 5, base - 2, 3, 2, GREEN, 2)
                    blob(b, 11, base - 2, 3, 2, GREEN, 3)
                if s == 3:
                    for (x, y) in ((6, base - 9), (10, base - 8), (8, base - 11)):
                        b.px(x, y, LINEN, 5)
                    b.rect(3, base, 5, base + 1, KHAKI, 3)
                    b.px(3, base, KHAKI, 4)
                    b.rect(10, base, 12, base + 1, KHAKI, 3)
        elif kind == 'sunwheat':
            n = [2, 4, 5, 6][s]
            hgt = [4, 9, 14, 16][s]
            for k in range(n):
                x = 3 + k * 2 + (k % 2)
                h = hgt - (k % 3)
                col, sh = (GREEN, 3) if s < 3 else (STRAW, 3)
                b.vline(x, base - h, base, col, sh)
                b.px(x, base - h, col, 4)
                if s >= 2:
                    hc = GREEN if s == 2 else STRAW
                    b.rect(x - 1, base - h - 3, x, base - h - 1, hc, 4 if s == 2 else 5)
                    b.px(x - 1, base - h - 4, hc, 5)
                    b.px(x, base - h - 2, hc, 3)
        elif kind == 'stitchleaf':
            if s == 0:
                b.px(8, base - 1, GREEN, 3)
                b.px(8, base - 2, GREEN, 4)
            else:
                n = [0, 2, 4, 6][s]
                for k in range(n):
                    a = -math.pi / 2 + (k - (n - 1) / 2.0) * 0.55
                    L = [0, 6, 9, 12][s]
                    ex, ey = 8 + math.cos(a) * L * 0.8, base + math.sin(a) * L
                    limb(b, [(8, base), ((8 + ex) / 2, (base + ey) / 2 - 1), (ex, ey)], 3 if s >= 2 else 2, GREEN)
                    if s == 3:
                        b.px((8 + ex) / 2, (base + ey) / 2 - 1, LINEN, 5)
                        b.px(ex, ey + 1, LINEN, 4)
        elif kind == 'tallowbean':
            b.vline(8, base - [3, 12, 16, 18][s], base, WOOD, 3)          # pole
            if s == 0:
                b.px(7, base - 1, GREEN, 4)
            else:
                h = [0, 8, 13, 16][s]
                for t in range(h):
                    x = 8 + int(round(math.sin(t * 0.9) * 2))
                    b.px(x, base - t, GREEN, 3)
                    if t % 3 == 0:
                        b.px(x + (1 if t % 2 else -1), base - t, GREEN, 4)
                        b.px(x + (2 if t % 2 else -2), base - t - 1, GREEN, 4)
                if s == 3:
                    for (x, y) in ((5, base - 6), (11, base - 9), (6, base - 13)):
                        b.rect(x, y, x + 1, y + 3, BLUE, 3)
                        b.px(x, y, BLUE, 5)
        b.outline(ramp_override=INK)
        return b
    for kind in ('potato', 'sunwheat', 'stitchleaf', 'tallowbean'):
        reg('crop_' + kind, [stage(kind, s) for s in range(4)], (8, 16))


def home_decor():
    for i, c in enumerate((LINEN, STRAW, RED)):
        b = Buf(10, 10)
        b.vline(4, 5, 8, GREEN, 3)
        b.px(3, 7, GREEN, 4)
        b.px(5, 6, GREEN, 4)
        for (dx, dy) in ((0, -1), (-1, 0), (1, 0), (0, 1)):
            b.px(4 + dx, 3 + dy, c, 5 if dy <= 0 and dx <= 0 else 3)
        b.px(4, 3, BRASS, 5)
        if i == 2:
            b.px(7, 6, RED, 4)
            b.px(7, 7, GREEN, 3)
        reg('flower_%d' % i, b, (5, 9))
    b = Buf(20, 18)
    shadow(b, 10, 15, 8, 2)
    blob(b, 7, 9, 5, 5, GREEN, 5, 0.2)
    blob(b, 13, 8, 5, 5, GREEN, 6, 0.2)
    blob(b, 10, 11, 6, 4, GREEN, 7, 0.2)
    for (x, y) in ((6, 6), (12, 5), (9, 9), (14, 9)):
        b.px(x, y, RED, 4)
    b.outline(ramp_override=INK)
    reg('bush', b, (10, 15))
    b = Buf(14, 18)
    box(b, 2, 3, 11, 15, WOOD, 3)
    b.rect(2, 3, 4, 15, WOOD, 4)
    b.hline(1, 12, 5, STEEL, 3)
    b.hline(1, 12, 12, STEEL, 3)
    b.ellipse(6.5, 3, 4.5, 1.5, WOOD, 2)
    b.outline(ramp_override=INK)
    reg('barrel', b, (7, 15))
    b = Buf(24, 16)
    for row in range(3):
        for k in range(4 - row):
            cx = 4 + k * 5 + row * 2.5
            cy = 12 - row * 4
            b.ellipse(cx, cy, 2.4, 2.2, WOOD, 3)
            b.px(cx, cy, WOOD, 5)
            b.px(cx + 1, cy + 1, WOOD, 2)
    b.outline(ramp_override=INK)
    reg('woodpile', b, (12, 13))
    # the farm's own scarecrow: friendly here, not like the one beyond the gate
    b = Buf(24, 40)
    b.rect(11, 8, 12, 36, WOOD, 3)
    b.rect(3, 14, 20, 15, WOOD, 3)
    blob(b, 11.5, 8, 4, 4, BURLAP, 1)
    b.px(10, 7, INK, 1)
    b.px(13, 7, INK, 1)
    b.hline(10, 13, 10, INK, 2)
    b.rect(6, 2, 17, 3, STRAW, 3)
    b.rect(9, 0, 14, 2, STRAW, 4)
    b.rect(7, 14, 16, 26, RED, 3)
    b.vline(7, 14, 26, RED, 4)
    b.vline(16, 14, 26, RED, 2)
    for (x, y) in ((2, 13), (2, 16), (21, 13), (21, 16), (8, 27), (11, 28), (15, 27)):
        b.px(x, y, STRAW, 5)
    b.rect(9, 18, 11, 20, GREEN, 3)
    b.outline(ramp_override=INK)
    reg('scarecrow', b, (12, 36))
    # lantern post
    b = Buf(12, 34)
    b.rect(5, 8, 6, 31, WOOD, 3)
    b.vline(5, 8, 31, WOOD, 4)
    b.hline(5, 9, 8, WOOD, 3)
    b.rect(8, 9, 10, 14, STEEL, 2)
    b.rect(8, 10, 10, 13, EMBER, 5)
    b.px(9, 8, STEEL, 4)
    b.outline(ramp_override=INK)
    reg('lantern', b, (6, 31))
    # signpost
    b = Buf(18, 24)
    b.rect(8, 8, 9, 22, WOOD, 3)
    box(b, 1, 2, 16, 9, WOOD, 4)
    b.hline(3, 9, 4, INK, 2)
    b.hline(3, 13, 6, INK, 2)
    b.px(14, 4, RED, 3)
    b.outline(ramp_override=INK)
    reg('signpost', b, (9, 22))


def tree(seed, dead=False, odd=True):
    b = Buf(40, 56)
    rnd = random.Random(seed)
    shadow(b, 20, 51, 12, 3)
    # trunk with flared roots
    tr = Buf(40, 56)
    lean = rnd.choice((-1, 0, 1))
    limb(tr, [(20, 50), (20 + lean, 40), (20 + lean * 2, 28)], 5, WOOD)
    tr.rect(16, 49, 24, 51, WOOD, 2)
    tr.px(15, 51, WOOD, 2)
    tr.px(25, 51, WOOD, 1)
    for y in range(32, 49, 4):
        tr.px(19 + lean, y, WOOD, 1)
        tr.px(21 + lean, y + 2, WOOD, 4)
    if dead:
        for (pts, w) in (([(20, 30), (12, 20), (8, 10)], 3), ([(20, 28), (27, 16), (33, 9)], 3),
                         ([(12, 20), (6, 18), (3, 13)], 2), ([(27, 16), (25, 8), (27, 3)], 2),
                         ([(20, 30), (20, 16), (17, 6)], 3), ([(27, 16), (33, 17), (36, 14)], 2)):
            limb(tr, pts, w, WOOD)
        tr.outline(ramp_override=INK)
        b.blit(tr)
        return b
    tr.outline(ramp_override=INK)
    b.blit(tr)
    blobs = [(20, 30, 10, 7), (11, 24, 8, 7), (29, 24, 8, 7), (20, 20, 11, 9), (13, 13, 8, 7), (26, 12, 8, 7), (20, 8, 8, 6)]
    for i, (cx, cy, rx, ry) in enumerate(blobs):
        cx += rnd.randint(-2, 2)
        cy += rnd.randint(-1, 1)
        cn = Buf(40, 56)
        blob(cn, cx, cy, rx, ry, GREEN, seed * 10 + i, 0.22)
        # leaf clusters catching the light
        for _ in range(4):
            lx, ly = cx + rnd.randint(-int(rx) + 2, 1), cy + rnd.randint(-int(ry) + 1, 0)
            if cn.filled(lx, ly):
                cn.px(lx, ly, GREEN, 5)
                cn.px(lx + 1, ly, GREEN, 4)
        cn.outline()
        b.blit(cn)
    # something small that should not be on a tree
    if odd:
        b.px(24 + rnd.randint(-3, 3), 18 + rnd.randint(-2, 3), PORTAL, 5)
        b.px(14 + rnd.randint(-2, 2), 22 + rnd.randint(-2, 2), PORTAL, 4)
    else:
        # home trees carry a few apples instead
        for (ax, ay) in ((24, 19), (13, 23), (27, 27), (17, 12)):
            ax += rnd.randint(-2, 2)
            ay += rnd.randint(-1, 2)
            b.px(ax, ay, RED, 4)
            b.px(ax + 1, ay, RED, 3)
            b.px(ax, ay + 1, RED, 3)
            b.px(ax + 1, ay + 1, RED, 2)
    return b


def rocks():
    for i, (w, h) in enumerate(((20, 16), (24, 20))):
        b = Buf(w + 2, h + 4)
        shadow(b, w / 2 + 1, h + 1, w / 2 - 1, 2)
        r = Buf(w + 2, h + 4)
        blob(r, w / 2, h / 2 + 2, w / 2 - 1, h / 2 - 1, STONE, i + 3, 0.12)
        blob(r, w / 2 - 3, h / 2, w / 4, h / 3, STONE, i + 5, 0.1)
        r.line(w / 2 + 1, 4, w / 2 + 3, h - 3, STONE, 1)
        r.px(4, h - 2, GREEN, 3)
        r.px(5, h - 3, GREEN, 4)
        r.outline(ramp_override=INK)
        b.blit(r)
        reg('rock_%d' % i, b, (w // 2 + 1, h + 1), 'region')
    b = Buf(26, 24)
    shadow(b, 13, 21, 11, 2)
    r = Buf(26, 24)
    blob(r, 13, 13, 11, 8, STONE, 9, 0.12)
    blob(r, 9, 10, 5, 5, STONE, 10, 0.1)
    for (x, y) in ((7, 10), (15, 8), (17, 15), (10, 16)):
        r.rect(x, y, x + 2, y + 1, EMBER, 3)
        r.px(x, y, BRASS, 5)
        r.px(x + 2, y + 1, RUST, 2)
    r.outline(ramp_override=INK)
    b.blit(r)
    reg('copper', b, (13, 21), 'region')


def tractor():
    """A wrecked tractor: the Windbreak's scrap pile."""
    b = Buf(44, 34)
    shadow(b, 22, 30, 19, 3)
    t = Buf(44, 34)
    wheel(t, 11, 22, 8)
    box(t, 14, 10, 34, 22, RUST, 3)
    weather(t, 14, 10, 34, 22, RUST, 5)
    box(t, 16, 2, 26, 11, RUST, 4)
    t.rect(18, 4, 24, 9, INK, 1)
    t.line(18, 9, 24, 4, PORTAL, 3)
    box(t, 32, 14, 40, 22, DARK, 3)
    t.hline(34, 38, 17, STEEL, 3)
    t.hline(34, 38, 19, STEEL, 2)
    t.rect(29, 4, 30, 11, STEEL, 3)
    # the front wheel has come off and lies flat
    t.ellipse(36, 27, 6, 3, DARK, 3)
    t.ellipse(36, 27, 3, 1.5, STEEL, 2)
    # grass has taken the seat
    for (x, y) in ((19, 9), (21, 8), (23, 9), (15, 22), (30, 23), (26, 22)):
        t.px(x, y, GREEN, 3)
        t.px(x, y - 1, GREEN, 4)
    t.outline(ramp_override=INK)
    b.blit(t)
    reg('scrap', b, (22, 30), 'region')


def cracked():
    b = wall(STONE, STONE, 'brick', 4)
    b.line(6, 13, 9, 19, INK, 1)
    b.line(9, 19, 6, 24, INK, 1)
    b.line(9, 19, 12, 23, INK, 1)
    b.line(6, 24, 8, 29, INK, 1)
    b.px(7, 15, INK, 3)
    b.px(10, 21, PORTAL, 3)
    b.outline(ramp_override=INK)
    reg('cracked', b, (8, 22), 'region')


def decals():
    def d(name, b, origin, pal='region'):
        reg(name, b, origin, pal)
    b = Buf(16, 10)
    b.line(2, 6, 12, 3, BONE, 4)
    b.px(1, 5, BONE, 5)
    b.px(1, 7, BONE, 3)
    b.px(13, 2, BONE, 5)
    b.px(13, 4, BONE, 3)
    b.line(5, 8, 10, 7, BONE, 3)
    b.outline(ramp_override=INK)
    d('bones', b, (8, 8))
    b = Buf(10, 10)
    blob(b, 5, 4, 4, 3.5, BONE, 2)
    b.px(3, 4, INK, 0)
    b.px(6, 4, INK, 0)
    b.rect(3, 7, 6, 8, BONE, 2)
    b.px(4, 8, INK, 1)
    b.outline(ramp_override=INK)
    d('skull', b, (5, 9))
    b = Buf(20, 12)
    b.line(1, 8, 14, 3, WOOD, 3, width=2)
    b.line(5, 10, 18, 7, WOOD, 2, width=2)
    b.px(3, 7, STEEL, 4)
    b.px(12, 4, STEEL, 4)
    b.outline(ramp_override=INK)
    d('planks', b, (10, 10))
    b = Buf(14, 10)
    b.ellipse(7, 5, 6, 3.5, DARK, 3)
    b.ellipse(7, 5, 3, 1.5, INK, 1)
    b.px(3, 3, DARK, 4)
    b.px(8, 8, GREEN, 3)
    b.outline(ramp_override=INK)
    d('tire', b, (7, 8))
    b = Buf(16, 28)
    limb(b, [(8, 26), (9, 14), (11, 4)], 2, STEEL)
    box(b, 3, 2, 14, 10, LINEN, 3)
    b.hline(5, 12, 4, INK, 3)
    b.hline(5, 10, 6, INK, 3)
    b.hline(5, 11, 8, RUST, 3)
    b.px(13, 9, RUST, 2)
    b.outline(ramp_override=INK)
    d('sign_bent', b, (8, 26))
    b = Buf(14, 18)
    box(b, 2, 3, 11, 15, RUST, 3)
    weather(b, 2, 3, 11, 15, RUST, 2)
    b.hline(1, 12, 6, STEEL, 2)
    b.hline(1, 12, 12, STEEL, 2)
    b.ellipse(6.5, 3, 4.5, 1.5, INK, 1)
    b.px(9, 9, PORTAL, 4)
    b.outline(ramp_override=INK)
    d('rbarrel', b, (7, 15))
    b = Buf(16, 14)
    rnd = random.Random(5)
    for k in range(7):
        a = -math.pi / 2 + (k - 3) * 0.4
        limb(b, [(8, 12), (8 + math.cos(a) * 4, 12 + math.sin(a) * 5), (8 + math.cos(a) * 7 + rnd.randint(-1, 1), 12 + math.sin(a) * 9)], 1, WOOD)
    b.outline(ramp_override=INK)
    d('deadbush', b, (8, 12))
    b = Buf(18, 10)
    b.ellipse(9, 5, 8, 3.5, BLUE, 2)
    b.ellipse(7, 4, 4, 1.5, BLUE, 3)
    b.px(5, 3, LINEN, 5)
    b.px(11, 6, PORTAL, 4)
    d('puddle', b, (9, 6))
    for i in range(2):
        b = Buf(14, 16)
        rnd = random.Random(20 + i)
        for k in range(6):
            x = 2 + k * 2
            h = rnd.randint(6, 12)
            limb(b, [(x, 14), (x + rnd.randint(-1, 1), 14 - h // 2), (x + rnd.randint(-2, 2), 14 - h)], 1, GRASS if k % 3 else KHAKI)
            b.px(x + rnd.randint(-1, 1), 14 - h, GRASS, 5)
        b.outline(ramp_override=INK)
        d('tallgrass_%d' % i, b, (7, 14))
    b = Buf(34, 24)
    shadow(b, 17, 21, 14, 2)
    c = Buf(34, 24)
    box(c, 4, 8, 26, 16, WOOD, 3)
    for x in range(8, 26, 5):
        c.vline(x, 9, 15, WOOD, 2)
    wheel(c, 9, 17, 5)
    c.line(26, 12, 32, 20, WOOD, 3, width=2)
    c.ellipse(24, 20, 5, 2, DARK, 3)
    blob(c, 14, 6, 6, 3, STRAW, 3, 0.3)
    c.outline(ramp_override=INK)
    b.blit(c)
    d('cart', b, (17, 21))
    # furrow left by Old Harrow
    b = Buf(18, 12)
    b.ellipse(9, 6, 8, 4.5, DIRT, 1)
    b.ellipse(9, 5, 5, 2.5, INK, 2)
    b.px(3, 4, DIRT, 3)
    b.px(13, 8, DIRT, 3)
    d('furrow', b, (9, 6))


def soft_sprites(out_dir):
    """Translucent helpers: shadows and fog. These keep real alpha."""
    def ellipse_alpha(w, h, alpha, dither):
        img = Image.new('RGBA', (w, h), (0, 0, 0, 0))
        px = img.load()
        for y in range(h):
            for x in range(w):
                dx, dy = (x - w / 2 + 0.5) / (w / 2), (y - h / 2 + 0.5) / (h / 2)
                d = dx * dx + dy * dy
                if d <= 1.0:
                    if dither and d > 0.6 and (x + y) % 2 == 0:
                        continue
                    px[x, y] = (23, 17, 27, alpha)
        return img
    sh = Image.new('RGBA', (64, 16), (0, 0, 0, 0))
    sh.alpha_composite(ellipse_alpha(12, 5, 90, False), (0, 0))
    sh.alpha_composite(ellipse_alpha(18, 7, 90, False), (14, 0))
    sh.alpha_composite(ellipse_alpha(28, 10, 90, False), (34, 0))
    sh.save(os.path.join(out_dir, 'shadows.png'))
    fog = Image.new('RGBA', (96, 64), (0, 0, 0, 0))
    px = fog.load()
    for y in range(64):
        for x in range(96):
            v = 0.0
            for (cx, cy, r) in ((30, 34, 26), (56, 28, 30), (70, 40, 22), (44, 44, 22)):
                d = math.hypot((x - cx) / r, (y - cy) / (r * 0.6))
                v = max(v, 1 - d)
            if v > 0.5 or (v > 0.25 and (x + y) % 2 == 0) or (v > 0.08 and (x % 2 == 0 and y % 2 == 0)):
                px[x, y] = (214, 228, 232, 70)
    fog.save(os.path.join(out_dir, 'fog.png'))
    # a round light used by every lamp, fire and muzzle flash
    L = Image.new('RGBA', (128, 128), (0, 0, 0, 0))
    px = L.load()
    for y in range(128):
        for x in range(128):
            d = math.hypot(x - 63.5, y - 63.5) / 64.0
            if d < 1.0:
                v = (1 - d) ** 1.6
                q = int(v * 6) / 6.0                 # stepped falloff, so the light is banded like the art
                px[x, y] = (255, 255, 255, int(255 * q))
    L.save(os.path.join(out_dir, 'light.png'))


def build_all():
    PROPS.clear()
    for name, kind, top, front, seeds, pal in (
            ('wall', 'wood', WOOD, WOOD, (1,), 'home'),
            ('rwall', 'brick', STONE, STONE, (1, 2), 'region'),
            ('rockwall', 'rock', STONE, STONE, (1, 2), 'region')):
        for i, s in enumerate(seeds):
            b = wall(top, front, kind, s)
            b.outline(ramp_override=INK)
            reg('%s_%d' % (name, i), b, (8, 22), pal)
    furniture()
    stall()
    reg('hut', [hut(False), hut(True)], (34, 72))
    campfire()
    reg('gate_home', gate(BRASS), (22, 58))
    reg('gate_region', gate(PORTAL), (22, 58), 'region')
    reg('gate2', gate(EMBER, 4, rooted=True), (22, 58))
    reg('exit_door', exit_door(), (18, 52), 'region')
    anchor()
    small_things()
    crops()
    home_decor()
    for i in range(3):
        reg('tree_%d' % i, tree(i + 1), (20, 51), 'region')
    reg('tree_dead', tree(9, dead=True), (20, 51), 'region')
    for i in range(2):
        reg('htree_%d' % i, tree(i + 5, odd=False), (20, 51), 'home')
    rocks()
    tractor()
    cracked()
    decals()


def write_all(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    build_all()
    hp = build_palette(HOME)
    rp_over = dict(REGION)
    rp_over[GREEN] = '#3f6a58'
    rp = build_palette(rp_over)
    # shelf packing
    items = []
    for name, p in PROPS.items():
        fw, fh = p['frames'][0].w, p['frames'][0].h
        items.append((fh, name, fw * len(p['frames']), fh))
    items.sort(reverse=True)
    W = 512
    x = y = shelf = 0
    place = {}
    for fh, name, w, h in items:
        if x + w > W:
            x = 0
            y += shelf + 1
            shelf = 0
        place[name] = (x, y)
        x += w + 1
        shelf = max(shelf, h)
    H = y + shelf + 1
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    meta = {}
    for name, p in PROPS.items():
        px, py = place[name]
        pal = hp if p['pal'] == 'home' else rp
        fw, fh = p['frames'][0].w, p['frames'][0].h
        for i, f in enumerate(p['frames']):
            arr = f.to_rgba(pal)
            # baked shadows are ink shade 0 with no real material beside
            # them (or marked band 3): make them translucent
            filled = f.ramp != EMPTY
            ink0 = filled & (f.ramp == INK) & (f.shade == 0)
            mat = filled & ~ink0
            near = np.zeros_like(mat)
            near[1:, :] |= mat[:-1, :]
            near[:-1, :] |= mat[1:, :]
            near[:, 1:] |= mat[:, :-1]
            near[:, :-1] |= mat[:, 1:]
            sh = ink0 & ((f.band == 3) | ~near)
            arr[sh] = (23, 17, 27, 90)
            im = Image.fromarray(arr, 'RGBA')
            img.alpha_composite(im, (px + i * fw, py))
        meta[name] = {'x': px, 'y': py, 'w': fw, 'h': fh, 'frames': len(p['frames']), 'ox': p['origin'][0], 'oy': p['origin'][1]}
    img.save(os.path.join(out_dir, 'props.png'), optimize=True)
    with open(os.path.join(out_dir, 'props.json'), 'w') as f:
        json.dump(meta, f, indent=1)
    soft_sprites(out_dir)
    return img, meta


if __name__ == '__main__':
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build', 'world')
    img, meta = write_all(out)
    print(img.size, len(meta))
    bg = Image.new('RGBA', img.size, (110, 140, 100, 255))
    bg.alpha_composite(img)
    upscale(bg, 2).save('/tmp/props.png')
