"""Device art for the Controls screen: a keyboard, a mouse, a PlayStation 5
DualSense and an Xbox controller, drawn as pixel art at the interface's own
scale (one art pixel is one interface pixel).

Everything is drawn here rather than taken from photographs: the art has to
sit on the almanac page beside the rest of the interface, and the screen
draws its own highlights and labels over it, so every key and button's
rectangle (or centre) goes into the manifest next to the sheet.

    python devices.py            writes art/ui/devices.png and devices.json

The labels are not baked in: the Controls screen reads the player's real
bindings and draws them, so a rebound key lights up where it really is."""
import json, os
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', 'StreamingAssets', 'fg', 'art', 'ui'))

INK = (23, 17, 27, 255)
INK2 = (47, 36, 53, 255)
INK3 = (65, 52, 74, 255)
INK4 = (91, 75, 99, 255)
CAP = (238, 231, 209, 255)
CAP_LIT = (250, 246, 232, 255)
CAP_SIDE = (183, 166, 147, 255)
CAP_DARK = (136, 115, 102, 255)
CASE = (66, 50, 44, 255)
CASE_LIT = (98, 74, 60, 255)
CASE_DARK = (44, 33, 30, 255)

# ------------------------------------------------------------------ a 3x5 font for keycap legends

GLYPHS = {
    'A': '010101111101101', 'B': '110101110101110', 'C': '011100100100011', 'D': '110101101101110',
    'E': '111100110100111', 'F': '111100110100100', 'G': '011100101101011', 'H': '101101111101101',
    'I': '111010010010111', 'J': '001001001101010', 'K': '101101110101101', 'L': '100100100100111',
    'M': '101111111101101', 'N': '110101101101101', 'O': '010101101101010', 'P': '110101110100100',
    'Q': '010101101110011', 'R': '110101110101101', 'S': '011100010001110', 'T': '111010010010010',
    'U': '101101101101111', 'V': '101101101101010', 'W': '101101111111101', 'X': '101101010101101',
    'Y': '101101010010010', 'Z': '111001010100111',
    '0': '010101101101010', '1': '010110010010111', '2': '110001010100111', '3': '110001010001110',
    '4': '101101111001001', '5': '111100110001110', '6': '011100110101010', '7': '111001010010010',
    '8': '010101010101010', '9': '010101011001110',
    '-': '000000111000000', '=': '000111000111000', '`': '100010000000000', '[': '110100100100110',
    ']': '011001001001011', '\\': '100100010001001', ';': '000010000010100', "'": '010010000000000',
    ',': '000000000010100', '.': '000000000000010', '/': '001001010100100',
    '^': '000010111000000', '<': '001011111011001', '>': '100110111110100', 'v': '000111010000000',
}


def text_w(s):
    return len(s) * 4 - 1 if s else 0


def draw_text(px, s, x, y, color):
    for i, ch in enumerate(s):
        g = GLYPHS.get(ch)
        if g is None:
            continue
        for j, bit in enumerate(g):
            if bit == '1':
                px[x + i * 4 + j % 3, y + j // 3] = color


# ------------------------------------------------------------------ the keyboard

U = 12          # one key unit, in pixels (an 11 pixel cap and a 1 pixel gap)

# (Unity key name, legend, width in units); None is a gap of that width
ROWS = [
    [('Escape', 'ES', 1), None, ('F1', 'F1', 1), ('F2', 'F2', 1), ('F3', 'F3', 1), ('F4', 'F4', 1), (None, None, 0.5),
     ('F5', 'F5', 1), ('F6', 'F6', 1), ('F7', 'F7', 1), ('F8', 'F8', 1), (None, None, 0.5),
     ('F9', 'F9', 1), ('F10', '10', 1), ('F11', '11', 1), ('F12', '12', 1)],
    [('Backquote', '`', 1)] + [('Digit%d' % ((i + 1) % 10), str((i + 1) % 10), 1) for i in range(10)]
    + [('Minus', '-', 1), ('Equals', '=', 1), ('Backspace', 'BKSP', 2)],
    [('Tab', 'TAB', 1.5)] + [(c, c, 1) for c in 'QWERTYUIOP'] + [('LeftBracket', '[', 1), ('RightBracket', ']', 1), ('Backslash', '\\', 1.5)],
    [('CapsLock', 'CAPS', 1.75)] + [(c, c, 1) for c in 'ASDFGHJKL'] + [('Semicolon', ';', 1), ('Quote', "'", 1), ('Enter', 'ENTER', 2.25)],
    [('LeftShift', 'SHIFT', 2.25)] + [(c, c, 1) for c in 'ZXCVBNM'] + [('Comma', ',', 1), ('Period', '.', 1), ('Slash', '/', 1), ('RightShift', 'SHIFT', 2.75)],
    [('LeftCtrl', 'CTL', 1.25), ('LeftMeta', 'WIN', 1.25), ('LeftAlt', 'ALT', 1.25), ('Space', 'SPACE', 6.25),
     ('RightAlt', 'ALT', 1.25), ('RightMeta', 'WIN', 1.25), ('ContextMenu', 'MN', 1.25), ('RightCtrl', 'CTL', 1.25)],
]
ARROWS = [('UpArrow', '^', 1, 4), ('LeftArrow', '<', 0, 5), ('DownArrow', 'v', 1, 5), ('RightArrow', '>', 2, 5)]


def keycap(px, d, x, y, w, h, legend):
    d.rectangle([x, y, x + w - 1, y + h - 1], fill=INK)
    d.rectangle([x + 1, y + 1, x + w - 2, y + h - 2], fill=CAP_SIDE)
    d.rectangle([x + 1, y + 1, x + w - 2, y + h - 4], fill=CAP)
    d.line([x + 1, y + 1, x + w - 2, y + 1], fill=CAP_LIT)
    d.line([x + 1, y + h - 3, x + w - 2, y + h - 3], fill=CAP_DARK)
    if legend:
        tw = text_w(legend)
        draw_text(px, legend, x + (w - tw) // 2, y + 2 + (h - 4 - 5) // 2, INK2)


def keyboard(img, ox, oy, keys):
    px = img.load()
    d = ImageDraw.Draw(img)
    w = int(15 * U + 0.5 * U + 3 * U) + 7
    h = 6 * U + 3 + 7
    d.rectangle([ox, oy, ox + w - 1, oy + h - 1], fill=INK)
    d.rectangle([ox + 1, oy + 1, ox + w - 2, oy + h - 2], fill=CASE)
    d.line([ox + 1, oy + 1, ox + w - 2, oy + 1], fill=CASE_LIT)
    d.line([ox + 1, oy + 1, ox + 1, oy + h - 2], fill=CASE_LIT)
    d.line([ox + 1, oy + h - 2, ox + w - 2, oy + h - 2], fill=CASE_DARK)
    kx0, ky0 = ox + 4, oy + 4
    for r, row in enumerate(ROWS):
        x = 0.0
        y = r * U + (3 if r > 0 else 0)
        for k in row:
            if k is None:
                x += 1
                continue
            name, legend, units = k
            if name is None:
                x += units
                continue
            rx, ry, rw = kx0 + round(x * U), ky0 + y, round(units * U) - 1
            keycap(px, d, rx, ry, rw, U - 1, legend)
            keys[name] = [rx, ry, rw, U - 1]
            x += units
    ax = kx0 + round(15.5 * U)
    for name, legend, cx, row in ARROWS:
        rx, ry = ax + cx * U, ky0 + row * U + 3
        keycap(px, d, rx, ry, U - 1, U - 1, legend)
        keys[name] = [rx, ry, U - 1, U - 1]
    return w, h


def mouse(img, ox, oy, keys):
    """A mouse seen from above: two buttons, the wheel, and the two side buttons on the left."""
    d = ImageDraw.Draw(img)
    w, h = 34, 52
    body = [ox + 3, oy, ox + w - 1, oy + h - 1]
    d.rounded_rectangle(body, radius=13, fill=INK)
    d.rounded_rectangle([body[0] + 1, body[1] + 1, body[2] - 1, body[3] - 1], radius=12, fill=CAP_SIDE)
    d.rounded_rectangle([body[0] + 1, body[1] + 1, body[2] - 2, body[3] - 3], radius=12, fill=CAP)
    mid = ox + 3 + (w - 3) // 2
    split = oy + 22
    d.line([body[0] + 1, split, body[2] - 1, split], fill=INK)
    d.line([mid, oy + 1, mid, split], fill=INK)
    d.line([body[0] + 4, oy + 3, mid - 4, oy + 3], fill=CAP_LIT)
    # the wheel
    d.rectangle([mid - 2, oy + 6, mid + 2, oy + 16], fill=INK)
    d.rectangle([mid - 1, oy + 7, mid + 1, oy + 15], fill=INK4)
    for yy in range(oy + 8, oy + 15, 2):
        d.point([mid, yy], fill=INK2)
    # side buttons (thumb side)
    d.rectangle([ox, oy + 26, ox + 3, oy + 31], fill=INK)
    d.rectangle([ox + 1, oy + 27, ox + 3, oy + 30], fill=CAP_SIDE)
    d.rectangle([ox, oy + 33, ox + 3, oy + 38], fill=INK)
    d.rectangle([ox + 1, oy + 34, ox + 3, oy + 37], fill=CAP_SIDE)
    # a faint logo line
    d.line([mid - 3, oy + 40, mid + 3, oy + 40], fill=CAP_SIDE)
    keys['MouseLeft'] = [ox + 4, oy + 1, mid - ox - 4, split - oy - 1]
    keys['MouseRight'] = [mid + 1, oy + 1, ox + w - 2 - mid, split - oy - 1]
    keys['MouseMiddle'] = [mid - 2, oy + 6, 5, 11]
    keys['MouseForward'] = [ox, oy + 26, 4, 6]
    keys['MouseBack'] = [ox, oy + 33, 4, 6]
    return w, h


# ------------------------------------------------------------------ controllers

def disc(d, cx, cy, r, fill, outline=INK):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=outline)
    d.ellipse([cx - r + 1, cy - r + 1, cx + r - 1, cy + r - 1], fill=fill)


def stick(d, cx, cy, ring, cap, cap_lit):
    disc(d, cx, cy, 11, ring)
    disc(d, cx, cy, 8, cap)
    d.arc([cx - 6, cy - 6, cx + 6, cy + 6], 190, 260, fill=cap_lit)
    d.ellipse([cx - 4, cy - 4, cx + 4, cy + 4], outline=ring)


def dpad(d, cx, cy, fill, lit):
    a, l = 4, 11
    for (x0, y0, x1, y1) in ((cx - a, cy - l, cx + a, cy + l), (cx - l, cy - a, cx + l, cy + a)):
        d.rectangle([x0, y0, x1, y1], fill=INK)
    d.rectangle([cx - a + 1, cy - l + 1, cx + a - 1, cy + l - 1], fill=fill)
    d.rectangle([cx - l + 1, cy - a + 1, cx + l - 1, cy + a - 1], fill=fill)
    d.line([cx - a + 1, cy - l + 1, cx + a - 1, cy - l + 1], fill=lit)
    d.line([cx - l + 1, cy - a + 1, cx - l + 1, cy + a - 1], fill=lit)
    for (x, y) in ((cx, cy - 7), (cx, cy + 7), (cx - 7, cy), (cx + 7, cy)):
        d.point([x, y], fill=INK3)


def ps_symbol(d, kind, cx, cy, color):
    if kind == 'triangle':
        d.polygon([(cx, cy - 3), (cx - 3, cy + 2), (cx + 3, cy + 2)], outline=color)
    elif kind == 'circle':
        d.ellipse([cx - 3, cy - 3, cx + 3, cy + 3], outline=color)
    elif kind == 'cross':
        d.line([cx - 3, cy - 3, cx + 3, cy + 3], fill=color)
        d.line([cx - 3, cy + 3, cx + 3, cy - 3], fill=color)
    else:
        d.rectangle([cx - 3, cy - 3, cx + 3, cy + 3], outline=color)


def shoulder(d, x0, y0, x1, y1, fill, lit, round_left):
    d.rounded_rectangle([x0, y0, x1, y1], radius=3, fill=INK)
    d.rounded_rectangle([x0 + 1, y0 + 1, x1 - 1, y1 - 1], radius=2, fill=fill)
    d.line([x0 + 3, y0 + 1, x1 - 3, y0 + 1], fill=lit)


def dualsense(img, ox, oy, buttons):
    d = ImageDraw.Draw(img)
    W, H = 212, 132
    white, white_lit, white_side = (233, 230, 238, 255), (250, 249, 252, 255), (190, 186, 200, 255)
    black, black_lit = (43, 38, 51, 255), (72, 66, 82, 255)
    # triggers behind, bumpers in front of them
    shoulder(d, ox + 30, oy + 2, ox + 72, oy + 15, black, black_lit, True)
    shoulder(d, ox + W - 73, oy + 2, ox + W - 31, oy + 15, black, black_lit, False)
    shoulder(d, ox + 26, oy + 11, ox + 76, oy + 22, white, white_lit, True)
    shoulder(d, ox + W - 77, oy + 11, ox + W - 27, oy + 22, white, white_lit, False)

    def body(fill, inset):
        i = inset
        d.rounded_rectangle([ox + 16 + i, oy + 18 + i, ox + W - 17 - i, oy + 78 - i], radius=18, fill=fill)
        d.ellipse([ox + 6 + i, oy + 30 + i, ox + 70 - i, oy + 128 - i], fill=fill)
        d.ellipse([ox + W - 71 + i, oy + 30 + i, ox + W - 7 - i, oy + 128 - i], fill=fill)
    body(INK, 0)
    body(white_side, 1)
    body(white, 2)
    # the black middle
    d.rounded_rectangle([ox + 60, oy + 56, ox + W - 61, oy + 96], radius=10, fill=INK)
    d.rounded_rectangle([ox + 61, oy + 57, ox + W - 62, oy + 95], radius=9, fill=black)
    # touchpad
    tp = [ox + 70, oy + 19, ox + W - 71, oy + 54]
    d.rounded_rectangle(tp, radius=4, fill=INK)
    d.rounded_rectangle([tp[0] + 1, tp[1] + 1, tp[2] - 1, tp[3] - 1], radius=3, fill=black)
    d.line([tp[0] + 3, tp[1] + 2, tp[2] - 3, tp[1] + 2], fill=black_lit)
    # light bar edges
    d.line([tp[0] + 2, tp[3] + 1, tp[0] + 2, tp[3] - 12], fill=(108, 168, 232, 255))
    d.line([tp[2] - 2, tp[3] + 1, tp[2] - 2, tp[3] - 12], fill=(108, 168, 232, 255))
    # Create and Options
    for (cx, key) in ((ox + 61, 'create'), (ox + W - 62, 'options')):
        d.rounded_rectangle([cx - 2, oy + 24, cx + 2, oy + 33], radius=2, fill=INK)
        d.line([cx, oy + 26, cx, oy + 31], fill=INK4)
        buttons[key] = [cx, oy + 28, 5]
    # PlayStation button and the mute button
    cx = ox + W // 2
    disc(d, cx, oy + 76, 4, black_lit)
    d.point([cx, oy + 76], fill=white)
    d.rounded_rectangle([cx - 4, oy + 85, cx + 4, oy + 88], radius=1, fill=INK3)
    buttons['ps'] = [cx, oy + 76, 5]
    # D-pad
    dpx, dpy = ox + 42, oy + 50
    dpad(d, dpx, dpy, white_side, white_lit)
    buttons['dpad_up'] = [dpx, dpy - 7, 5]
    buttons['dpad_down'] = [dpx, dpy + 7, 5]
    buttons['dpad_left'] = [dpx - 7, dpy, 5]
    buttons['dpad_right'] = [dpx + 7, dpy, 5]
    # face buttons
    fx, fy = ox + W - 43, oy + 50
    face = {'triangle': (0, -12, (64, 190, 140, 255)), 'circle': (12, 0, (226, 72, 86, 255)),
            'cross': (0, 12, (84, 132, 226, 255)), 'square': (-12, 0, (216, 104, 186, 255))}
    for k, (dx, dy, color) in face.items():
        disc(d, fx + dx, fy + dy, 6, white_side)
        d.arc([fx + dx - 5, fy + dy - 5, fx + dx + 5, fy + dy + 5], 180, 270, fill=white_lit)
        ps_symbol(d, k, fx + dx, fy + dy, color)
        buttons[k] = [fx + dx, fy + dy, 7]
    # sticks
    ls, rs = (ox + 78, oy + 82), (ox + W - 79, oy + 82)
    stick(d, ls[0], ls[1], INK, black, black_lit)
    stick(d, rs[0], rs[1], INK, black, black_lit)
    buttons['ls'] = [ls[0], ls[1], 11]
    buttons['rs'] = [rs[0], rs[1], 11]
    buttons['l1'] = [ox + 51, oy + 16, 7]
    buttons['r1'] = [ox + W - 52, oy + 16, 7]
    buttons['l2'] = [ox + 51, oy + 6, 6]
    buttons['r2'] = [ox + W - 52, oy + 6, 6]
    buttons['touchpad'] = [ox + W // 2, oy + 36, 14]
    return W, H


def xbox(img, ox, oy, buttons):
    d = ImageDraw.Draw(img)
    W, H = 212, 132
    shell, shell_lit, shell_side = (86, 82, 94, 255), (118, 113, 127, 255), (62, 58, 70, 255)
    dark, dark_lit = (43, 38, 51, 255), (72, 66, 82, 255)
    shoulder(d, ox + 30, oy + 2, ox + 72, oy + 15, dark, dark_lit, True)
    shoulder(d, ox + W - 73, oy + 2, ox + W - 31, oy + 15, dark, dark_lit, False)
    shoulder(d, ox + 26, oy + 11, ox + 76, oy + 22, shell, shell_lit, True)
    shoulder(d, ox + W - 77, oy + 11, ox + W - 27, oy + 22, shell, shell_lit, False)

    def body(fill, inset):
        i = inset
        d.rounded_rectangle([ox + 14 + i, oy + 18 + i, ox + W - 15 - i, oy + 80 - i], radius=22, fill=fill)
        d.ellipse([ox + 6 + i, oy + 34 + i, ox + 74 - i, oy + 128 - i], fill=fill)
        d.ellipse([ox + W - 75 + i, oy + 34 + i, ox + W - 7 - i, oy + 128 - i], fill=fill)
        d.rectangle([ox + 60 + i, oy + 60, ox + W - 61 - i, oy + 92 - i], fill=fill)
    body(INK, 0)
    body(shell_side, 1)
    body(shell, 2)
    d.arc([ox + 20, oy + 20, ox + W - 21, oy + 70], 200, 340, fill=shell_lit)
    # guide button
    cx = ox + W // 2
    disc(d, cx, oy + 31, 6, (210, 214, 222, 255))
    disc(d, cx, oy + 31, 3, (120, 196, 110, 255))
    buttons['guide'] = [cx, oy + 31, 6]
    # View and Menu
    for (x, key) in ((cx - 15, 'view'), (cx + 15, 'menu')):
        disc(d, x, oy + 46, 4, dark)
        d.point([x, oy + 46], fill=shell_lit)
        buttons[key] = [x, oy + 46, 5]
    # left stick high, D-pad low, right stick low
    ls, rs = (ox + 52, oy + 48), (ox + W - 80, oy + 84)
    stick(d, ls[0], ls[1], INK, dark, dark_lit)
    stick(d, rs[0], rs[1], INK, dark, dark_lit)
    buttons['ls'] = [ls[0], ls[1], 11]
    buttons['rs'] = [rs[0], rs[1], 11]
    dpx, dpy = ox + 79, oy + 84
    disc(d, dpx, dpy, 13, dark)
    dpad(d, dpx, dpy, shell_side, shell_lit)
    buttons['dpad_up'] = [dpx, dpy - 7, 5]
    buttons['dpad_down'] = [dpx, dpy + 7, 5]
    buttons['dpad_left'] = [dpx - 7, dpy, 5]
    buttons['dpad_right'] = [dpx + 7, dpy, 5]
    fx, fy = ox + W - 46, oy + 48
    face = {'y': (0, -12, (240, 206, 92, 255)), 'b': (12, 0, (226, 90, 86, 255)),
            'a': (0, 12, (110, 196, 104, 255)), 'x': (-12, 0, (96, 150, 226, 255))}
    px = img.load()
    for k, (dx, dy, color) in face.items():
        disc(d, fx + dx, fy + dy, 6, dark)
        d.arc([fx + dx - 5, fy + dy - 5, fx + dx + 5, fy + dy + 5], 180, 270, fill=dark_lit)
        draw_text(px, k.upper(), fx + dx - 1, fy + dy - 2, color)
        buttons[k] = [fx + dx, fy + dy, 7]
    buttons['lb'] = [ox + 51, oy + 16, 7]
    buttons['rb'] = [ox + W - 52, oy + 16, 7]
    buttons['lt'] = [ox + 51, oy + 6, 6]
    buttons['rt'] = [ox + W - 52, oy + 6, 6]
    return W, H


def main():
    img = Image.new('RGBA', (512, 160), (0, 0, 0, 0))
    keys, ps, xb = {}, {}, {}
    kw, kh = keyboard(img, 0, 0, keys)
    mw, mh = mouse(img, kw + 4, 0, keys)
    # the controllers go below, side by side
    img2 = Image.new('RGBA', (512, 288), (0, 0, 0, 0))
    img2.paste(img, (0, 0))
    pw, ph = dualsense(img2, 0, 92, ps)
    xw, xh = xbox(img2, 224, 92, xb)
    os.makedirs(OUT, exist_ok=True)
    img2.save(os.path.join(OUT, 'devices.png'))
    manifest = {
        'keyboard': [0, 0, kw, kh],
        'mouse': [kw + 4, 0, mw, mh],
        'dualsense': [0, 92, pw, ph],
        'xbox': [224, 92, xw, xh],
        'keys': keys,
        'ps': ps,
        'xbox_buttons': xb,
    }
    with open(os.path.join(OUT, 'devices.json'), 'w') as f:
        json.dump(manifest, f, indent=1)
    print('devices.png', img2.size, len(keys), 'keys', len(ps), 'ps buttons', len(xb), 'xbox buttons')


if __name__ == '__main__':
    main()
