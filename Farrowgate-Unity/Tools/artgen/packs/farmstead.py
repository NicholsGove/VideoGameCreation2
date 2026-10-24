"""The farm's new workrooms, built from Dee's blueprints.

  props   training_dummy (2 frames: still, struck), research_desk,
          enchanter (4 frames: its runes breathing), sanctuary, trophy_case

Same wood, stone and brass as the workbench and the forge, lit the same way.
"""
import math
from core import *
from props import shadow
from boss import box

HOME = build_palette({GRASS: '#7db356', DIRT: '#8a6238', KHAKI: '#d9be8a', WOOD: '#b07e45', STONE: '#9a9d96', GREEN: '#4f8f45',
                      PORTAL: '#6fa8f0', LINEN: '#e6dcc4'})


def dummy():
    frames = []
    for f in range(2):
        b = Buf(18, 32)
        shadow(b, 9, 30, 6, 1.5)
        s = Buf(18, 32)
        lean = 1 if f == 1 else 0
        s.rect(8, 16, 9, 29, WOOD, 2)                          # the post
        s.rect(5, 28, 12, 29, WOOD, 3)                         # its foot
        # a sack body bound with rope, a cross-bar for arms
        box(s, 5 + lean, 11, 12 + lean, 21, BURLAP, 3)
        s.hline(2 + lean, 15 + lean, 13, WOOD, 3)
        s.hline(5 + lean, 12 + lean, 17, LEATHER, 2)
        s.ellipse(8.5 + lean, 7, 3.2, 3.2, BURLAP, 4)          # the head
        s.px(7 + lean, 6, INK, 1)
        s.px(10 + lean, 6, INK, 1)
        for k in range(3):                                     # straw poking out
            s.px(4 + lean + k * 4, 22, STRAW, 4)
        s.px(5 + lean, 4, STRAW, 5)
        s.px(12 + lean, 5, STRAW, 5)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def desk():
    b = Buf(26, 28)
    shadow(b, 13, 25, 11, 2)
    s = Buf(26, 28)
    box(s, 2, 12, 23, 16, WOOD, 3)                             # the top
    s.hline(2, 23, 12, WOOD, 5)
    s.rect(3, 17, 4, 25, WOOD, 2)
    s.rect(21, 17, 22, 25, WOOD, 2)
    box(s, 15, 17, 22, 22, WOOD, 2)                            # a drawer
    s.px(18, 19, BRASS, 5)
    # an open book, a jar with something in it, and a candle
    box(s, 4, 9, 12, 11, LINEN, 4)
    s.vline(8, 9, 11, LINEN, 2)
    for x in (5, 6, 10, 11):
        s.px(x, 10, INK, 2)
    box(s, 15, 4, 19, 11, BLUE, 2)
    s.ellipse(17, 8, 1.4, 1.4, GREEN, 4)
    s.hline(15, 19, 4, STEEL, 3)
    s.rect(21, 7, 21, 11, LINEN, 5)
    s.px(21, 6, EMBER, 5)
    s.outline(ramp_override=INK)
    b.blit(s)
    return [b]


def enchanter():
    frames = []
    for f in range(4):
        b = Buf(26, 28)
        shadow(b, 13, 25, 11, 2)
        s = Buf(26, 28)
        box(s, 3, 13, 22, 17, STONE, 3)                        # a stone slab on two legs
        s.hline(3, 22, 13, STONE, 5)
        box(s, 5, 18, 8, 25, STONE, 2)
        box(s, 17, 18, 20, 25, STONE, 2)
        glow = 5 if f % 2 == 0 else 4
        # a rune circle cut into it, lit in turn
        for k in range(8):
            a = k / 8 * math.tau + f * 0.4
            s.px(12.5 + math.cos(a) * 5, 15 + math.sin(a) * 1.4, PORTAL, glow if k % 2 == f % 2 else 3)
        # a floating crystal above it
        y = 6 + (1 if f in (1, 2) else 0)
        s.px(12, y - 2, PORTAL, 5)
        s.hline(11, 13, y - 1, PORTAL, 4)
        s.hline(10, 14, y, PORTAL, 3)
        s.hline(11, 13, y + 1, PORTAL, 4)
        s.px(12, y + 2, PORTAL, 5)
        s.px(12, y, LINEN, 5)
        s.outline(ramp_override=INK)
        b.blit(s)
        frames.append(b)
    return frames


def sanctuary():
    b = Buf(32, 40)
    shadow(b, 16, 37, 14, 2.5)
    s = Buf(32, 40)
    # a little roofed shelter of wood, with a carved beast on the lintel
    s.rect(4, 14, 5, 35, WOOD, 2)
    s.rect(26, 14, 27, 35, WOOD, 2)
    box(s, 6, 20, 25, 35, WOOD, 1)
    for y in (24, 29, 34):
        s.hline(6, 25, y, WOOD, 3)
    for k in range(8):                                         # the roof
        s.hline(2 + k, 29 - k, 13 - k, GREEN if k % 2 else WOOD, 3 if k % 2 else 2)
    s.hline(1, 30, 14, WOOD, 4)
    s.ellipse(16, 18, 4, 2.2, STRAW, 3)                        # the carved head
    s.px(14, 17, INK, 1)
    s.px(18, 17, INK, 1)
    s.px(12, 16, STRAW, 4)
    s.px(20, 16, STRAW, 4)
    # straw bedding, and a paw print
    s.hline(8, 23, 33, STRAW, 4)
    s.hline(9, 22, 32, STRAW, 3)
    s.ellipse(16, 27, 1.6, 1.2, BURLAP, 4)
    for dx in (-2, 0, 2):
        s.px(16 + dx, 25, BURLAP, 4)
    s.outline(ramp_override=INK)
    b.blit(s)
    return [b]


def trophy_case():
    b = Buf(24, 34)
    shadow(b, 12, 31, 10, 2)
    s = Buf(24, 34)
    box(s, 2, 2, 21, 30, WOOD, 2)                              # the cabinet
    s.hline(2, 21, 2, WOOD, 4)
    box(s, 4, 4, 19, 28, BLUE, 1)                              # glass
    s.hline(4, 19, 15, WOOD, 3)                                # a shelf
    s.hline(4, 19, 23, WOOD, 3)
    # a cup, a skull, a little banner, a blade
    box(s, 6, 10, 9, 14, BRASS, 4)
    s.hline(5, 10, 9, BRASS, 5)
    s.ellipse(15, 12, 2, 2, BONE, 4)
    s.px(14, 12, INK, 1)
    s.px(16, 12, INK, 1)
    s.rect(7, 17, 7, 22, WOOD, 3)
    box(s, 8, 17, 11, 20, RED, 3)
    s.line(14, 22, 18, 17, STEEL, 4)
    for y in (6, 18, 26):
        s.px(18, y, LINEN, 5)                                  # glints on the glass
    s.outline(ramp_override=INK)
    b.blit(s)
    return [b]


def build(pack):
    pack.ground = 'home'
    pack.prop('training_dummy', [f.image(HOME) for f in dummy()], (9, 29))
    pack.prop('research_desk', [f.image(HOME) for f in desk()], (13, 24))
    pack.prop('enchanter', [f.image(HOME) for f in enchanter()], (13, 24))
    pack.prop('sanctuary', [f.image(HOME) for f in sanctuary()], (16, 36))
    pack.prop('trophy_case', [f.image(HOME) for f in trophy_case()], (12, 30))
