"""Interface art: frames, buttons, bars, slots, cursors and small glyphs.

The interface is drawn on the same pixel grid and from the same ramps as the
world, so a menu looks like an object from Farrowgate: an almanac page in a
wooden frame with brass corners. Stretchable pieces are nine-slice boxes;
the manifest records each piece's rectangle and its fixed margins."""
import os, json
from core import *
from PIL import Image, ImageDraw, ImageFont

PIECES = {}     # name -> (Buf, margin or None, extra dict)


def reg(name, b, margin=None, **extra):
    PIECES[name] = (b, margin, extra)


def box(w, h, fill, border=(INK, 0)):
    b = Buf(w, h)
    b.rect(0, 0, w - 1, h - 1, fill[0], fill[1])
    for x in range(w):
        b.px(x, 0, *border)
        b.px(x, h - 1, *border)
    for y in range(h):
        b.px(0, y, *border)
        b.px(w - 1, y, *border)
    return b


def round_corners(b, n=1):
    w, h = b.w, b.h
    for (cx, cy, sx, sy) in ((0, 0, 1, 1), (w - 1, 0, -1, 1), (0, h - 1, 1, -1), (w - 1, h - 1, -1, -1)):
        for i in range(n):
            for j in range(n - i):
                b.erase(cx + sx * i, cy + sy * j)
        # re-ink the diagonal
        for i in range(n + 1):
            j = n - i
            b.px(cx + sx * i, cy + sy * j, INK, 0)


# ------------------------------------------------------------------ panels

def panel_paper():
    """An almanac page in a wooden frame with brass corner plates."""
    w = h = 32
    b = Buf(w, h)
    b.rect(0, 0, w - 1, h - 1, INK, 0)
    # wooden frame, lit from the upper left
    b.rect(1, 1, w - 2, h - 2, WOOD, 3)
    b.hline(1, w - 2, 1, WOOD, 5)
    b.vline(1, 1, h - 2, WOOD, 4)
    b.hline(1, w - 2, h - 2, WOOD, 1)
    b.vline(w - 2, 1, h - 2, WOOD, 2)
    b.hline(2, w - 3, 2, WOOD, 4)
    b.hline(2, w - 3, h - 3, WOOD, 2)
    # inner ink line and the page
    b.rect(4, 4, w - 5, h - 5, INK, 1)
    b.rect(5, 5, w - 6, h - 6, LINEN, 4)
    b.hline(5, w - 6, 5, LINEN, 2)          # shadow cast by the frame
    b.vline(5, 5, h - 6, LINEN, 3)
    b.hline(5, w - 6, 6, LINEN, 3)
    b.hline(6, w - 6, h - 6, LINEN, 5)
    # brass corner plates
    for (cx, cy, sx, sy) in ((1, 1, 1, 1), (w - 2, 1, -1, 1), (1, h - 2, 1, -1), (w - 2, h - 2, -1, -1)):
        for i in range(5):
            for j in range(5 - i):
                b.px(cx + sx * i, cy + sy * j, BRASS, 3)
        for i in range(5):
            b.px(cx + sx * i, cy + sy * (4 - i), BRASS, 1)
        b.px(cx, cy, BRASS, 5)
        b.px(cx + sx, cy, BRASS, 4)
        b.px(cx, cy + sy, BRASS, 4)
        b.px(cx + sx, cy + sy, BRASS, 5 if (sx, sy) == (1, 1) else 2)
    round_corners(b, 1)
    reg('panel', b, 8, pad=[10, 9, 10, 9])


def panel_dark():
    """A dark slate plate with a thin brass edge: HUD boxes and tooltips."""
    w = h = 24
    b = Buf(w, h)
    b.rect(0, 0, w - 1, h - 1, INK, 0)
    b.rect(1, 1, w - 2, h - 2, BRASS, 2)
    b.hline(1, w - 2, 1, BRASS, 4)
    b.vline(1, 1, h - 2, BRASS, 3)
    b.rect(2, 2, w - 3, h - 3, DARK, 2)
    b.hline(2, w - 3, 2, DARK, 1)
    b.vline(2, 2, h - 3, DARK, 1)
    b.hline(3, w - 3, h - 3, DARK, 3)
    round_corners(b, 1)
    reg('panel_dark', b, 5, pad=[6, 5, 6, 5])
    # translucent version is made at output time (see write_all)


def inset():
    """A recessed area on the page: lists and text wells."""
    w = h = 16
    b = Buf(w, h)
    b.rect(0, 0, w - 1, h - 1, LINEN, 1)
    b.rect(1, 1, w - 2, h - 2, LINEN, 5)
    b.hline(1, w - 2, 1, LINEN, 2)
    b.vline(1, 1, h - 2, LINEN, 3)
    b.hline(1, w - 2, 2, LINEN, 3)
    for (x, y) in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        b.erase(x, y)
    reg('inset', b, 4, pad=[4, 4, 4, 3])


def button(name, fill, top, bottom, rim, press=False, edge=(INK, 0)):
    """A stamped label: light face, wooden rim, a hard drop shadow."""
    w, h = 16, 16
    b = Buf(w, h)
    oy = 1 if press else 0
    hh = h - 2 + 0            # face height (the last row is the drop shadow)
    b.rect(0, oy, w - 1, hh + oy - (1 if press else 0), *edge)
    b.rect(1, 1 + oy, w - 2, hh - 1 + oy - (1 if press else 0), *rim)
    b.rect(2, 2 + oy, w - 3, hh - 2 + oy - (1 if press else 0), *fill)
    b.hline(2, w - 3, 2 + oy, *top)
    b.hline(2, w - 3, hh - 2 + oy - (1 if press else 0), *bottom)
    y1 = hh + oy - (1 if press else 0)
    for (x, y) in ((0, oy), (w - 1, oy), (0, y1), (w - 1, y1)):
        b.erase(x, y)
    if not press:
        b.hline(1, w - 2, h - 1, INK, 0)      # drop shadow
        b.erase(0, h - 1)
        b.erase(w - 1, h - 1)
        b.px(1, h - 2, *edge)
        b.px(w - 2, h - 2, *edge)
    reg(name, b, 5, pad=[7, 4, 7, 5] if not press else [7, 5, 7, 4])


def buttons():
    button('button', (STRAW, 4), (STRAW, 5), (STRAW, 3), (WOOD, 3))
    button('button_hover', (STRAW, 5), (LINEN, 5), (STRAW, 4), (BRASS, 3))
    button('button_pressed', (STRAW, 3), (STRAW, 2), (STRAW, 3), (WOOD, 2), press=True)
    button('button_focus', (STRAW, 5), (LINEN, 5), (STRAW, 4), (EMBER, 3), edge=(INK, 0))
    button('button_disabled', (LINEN, 2), (LINEN, 3), (LINEN, 2), (LINEN, 1))
    # tabs: a paper tab standing on the page
    for name, fill, top in (('tab', (LINEN, 2), (LINEN, 3)), ('tab_active', (LINEN, 4), (LINEN, 5))):
        b = Buf(16, 14)
        b.rect(0, 0, 15, 13, INK, 1)
        b.rect(1, 1, 14, 13, *fill)
        b.hline(1, 14, 1, *top)
        b.erase(0, 0)
        b.erase(15, 0)
        if name == 'tab':
            b.hline(0, 15, 13, INK, 1)
        reg(name, b, 4, pad=[6, 3, 6, 2])


def slots():
    """Inventory and hotbar slots: a recess cut into dark wood."""
    for name, rim, hi in (('slot', (WOOD, 2), (WOOD, 4)), ('slot_sel', (BRASS, 3), (BRASS, 5))):
        s = 22
        b = Buf(s, s)
        b.rect(0, 0, s - 1, s - 1, INK, 0)
        b.rect(1, 1, s - 2, s - 2, *rim)
        b.hline(1, s - 2, 1, *hi)
        b.vline(1, 1, s - 2, *hi)
        b.rect(2, 2, s - 3, s - 3, INK, 1)
        b.rect(3, 3, s - 3, s - 3, DARK, 2)
        b.hline(3, s - 3, 3, DARK, 1)
        b.vline(3, 3, s - 3, DARK, 1)
        round_corners(b, 1)
        if name == 'slot_sel':
            for (cx, cy, sx, sy) in ((1, 1, 1, 1), (s - 2, 1, -1, 1), (1, s - 2, 1, -1), (s - 2, s - 2, -1, -1)):
                b.px(cx, cy, LINEN, 5)
                b.px(cx + sx, cy, BRASS, 5)
                b.px(cx, cy + sy, BRASS, 5)
        reg(name, b, 5)
    # a light slot for the paper menus
    s = 20
    b = Buf(s, s)
    b.rect(0, 0, s - 1, s - 1, LINEN, 1)
    b.rect(1, 1, s - 2, s - 2, LINEN, 3)
    b.hline(1, s - 2, 1, LINEN, 2)
    b.vline(1, 1, s - 2, LINEN, 2)
    for (x, y) in ((0, 0), (s - 1, 0), (0, s - 1), (s - 1, s - 1)):
        b.erase(x, y)
    reg('slot_paper', b, 4)


def bars():
    # frame: ink outline around a dark well
    b = Buf(12, 8)
    b.rect(0, 0, 11, 7, INK, 0)
    b.rect(1, 1, 10, 6, DARK, 1)
    b.hline(1, 10, 1, INK, 1)
    for (x, y) in ((0, 0), (11, 0), (0, 7), (11, 7)):
        b.erase(x, y)
    reg('bar', b, 3)
    b = Buf(12, 6)
    b.rect(0, 0, 11, 5, INK, 0)
    b.rect(1, 1, 10, 4, DARK, 1)
    for (x, y) in ((0, 0), (11, 0), (0, 5), (11, 5)):
        b.erase(x, y)
    reg('bar_thin', b, 2)
    # fills: highlight row, two body rows, shade row (stretched sideways)
    for name, r in (('fill_hp', RED), ('fill_stam', GREEN), ('fill_xp', BRASS), ('fill_boss', EMBER),
                    ('fill_blue', PORTAL), ('fill_grey', STONE)):
        f = Buf(4, 4)
        f.hline(0, 3, 0, r, 5)
        f.hline(0, 3, 1, r, 3)
        f.hline(0, 3, 2, r, 3)
        f.hline(0, 3, 3, r, 2)
        reg(name, f)


def highlights():
    b = Buf(8, 8)
    b.rect(0, 0, 7, 7, STRAW, 4)
    b.hline(0, 7, 0, STRAW, 5)
    b.hline(0, 7, 7, STRAW, 3)
    for (x, y) in ((0, 0), (7, 0), (0, 7), (7, 7)):
        b.erase(x, y)
    reg('sel', b, 3)
    b = Buf(8, 8)
    b.rect(0, 0, 7, 7, LINEN, 3)
    for (x, y) in ((0, 0), (7, 0), (0, 7), (7, 7)):
        b.erase(x, y)
    reg('hover', b, 3)
    b = Buf(8, 8)
    for i in range(8):
        for (x, y) in ((i, 0), (i, 7), (0, i), (7, i)):
            b.px(x, y, EMBER, 3)
    for (x, y) in ((0, 0), (7, 0), (0, 7), (7, 7)):
        b.erase(x, y)
    reg('focus', b, 3)
    # key cap for input prompts
    b = Buf(11, 12)
    b.rect(0, 0, 10, 11, INK, 0)
    b.rect(1, 1, 9, 8, LINEN, 4)
    b.hline(1, 9, 1, LINEN, 5)
    b.rect(1, 9, 9, 10, LINEN, 2)
    for (x, y) in ((0, 0), (10, 0), (0, 11), (10, 11)):
        b.erase(x, y)
    reg('keycap', b, 4, pad=[4, 1, 4, 3])
    # scrollbar grabber
    b = Buf(5, 9)
    b.rect(0, 0, 4, 8, WOOD, 1)
    b.rect(1, 1, 3, 7, WOOD, 3)
    b.vline(1, 1, 7, WOOD, 4)
    reg('grab', b, 2)
    # toast plate
    b = Buf(16, 14)
    b.rect(0, 0, 15, 13, INK, 0)
    b.rect(1, 1, 14, 12, LINEN, 4)
    b.hline(1, 14, 1, LINEN, 5)
    b.hline(1, 14, 12, LINEN, 2)
    b.vline(1, 2, 11, EMBER, 3)
    b.vline(2, 2, 11, EMBER, 2)
    for (x, y) in ((0, 0), (15, 0), (0, 13), (15, 13)):
        b.erase(x, y)
    reg('toast', b, 4, pad=[7, 3, 5, 3])
    # banner: a ribbon for region and boss names
    b = Buf(48, 16)
    for x in range(48):
        notch = 0
        if x < 4:
            notch = 3 - x
        if x > 43:
            notch = x - 44
        for y in range(1 + 0, 14):
            if abs(y - 7) >= 7 - notch + 3 and (x < 4 or x > 43):
                continue
            b.px(x, y, RED, 3 if 4 <= x <= 43 else 2)
        if 4 <= x <= 43:
            b.px(x, 1, RED, 4)
            b.px(x, 13, RED, 2)
            b.px(x, 3, BRASS, 4)
            b.px(x, 11, BRASS, 3)
    b.outline(ramp_override=INK)
    reg('banner', b, 8, pad=[10, 4, 10, 4])


# ------------------------------------------------------------------ glyphs

GL = {
    '.': None,
    'k': (INK, 0), 'K': (INK, 2),
    'r': (RED, 2), 'R': (RED, 3), 'q': (RED, 5),
    'g': (GREEN, 2), 'G': (GREEN, 3), 'h': (GREEN, 5),
    'y': (BRASS, 2), 'Y': (BRASS, 3), 'z': (BRASS, 5),
    'e': (EMBER, 2), 'E': (EMBER, 3), 'f': (EMBER, 5),
    'w': (LINEN, 3), 'W': (LINEN, 5), 'x': (LINEN, 2),
    's': (STEEL, 2), 'S': (STEEL, 3), 't': (STEEL, 5),
    'b': (BLUE, 2), 'B': (BLUE, 3), 'c': (BLUE, 5),
    'p': (PORTAL, 2), 'P': (PORTAL, 3), 'o': (PORTAL, 5),
    'd': (WOOD, 2), 'D': (WOOD, 3), 'n': (WOOD, 5),
    'T': (STEEL, 4),
    'v': (VOID, 3), 'V': (VOID, 5),
    'l': (LEATHER, 2), 'L': (LEATHER, 3), 'm': (LEATHER, 4),
}

GLYPHS = {
    'heart': [".kk.kk.",
              "kqRkRRk",
              "kRRRRRk",
              "kRRRRrk",
              ".kRRrk.",
              "..krk..",
              "...k..."],
    'bolt': ["...kkk.",
             "..kzYk.",
             ".kzYk..",
             "kzYYYk.",
             ".kkYyk.",
             "..kyk..",
             "..kk..."],
    'star': ["...k...",
             "..kzk..",
             "kkkzkkk",
             "kzYYYyk",
             ".kYYyk.",
             "kYykyyk",
             "kkk.kkk"],
    'sun': ["..k.k.k..",
            "k..kkk..k",
            "..kzzYk..",
            "kkzzYYYkk",
            "..kYYYyk.",
            "k..kkk..k",
            "..k.k.k.."],
    'moon': ["..kkk..",
             ".kWWk..",
             "kWWk...",
             "kWwk...",
             "kWwwkk.",
             ".kwwwxk",
             "..kkkk."],
    'bag': ["..kkk..",
            ".kdddk.",
            "kkkkkkk",
            "kLmmmlk",
            "kLmzmlk",
            "kLLLllk",
            ".kkkkk."],
    'skull': [".kkkkk.",
              "kWWWWwk",
              "kWkWkwk",
              "kWWWWwk",
              ".kWkwk.",
              ".kwkwk.",
              "..kkk.."],
    'arrow': ["...k...",
              "..kek..",
              ".kfEek.",
              "kfEEEek",
              "kkkEkkk",
              "..kEk..",
              "..kkk.."],
    'check': [".......",
              ".....kk",
              "....kGk",
              "kk.kGk.",
              "kGkGk..",
              ".kGk...",
              "..k...."],
    'lock': ["..kkk..",
             ".kskSk.",
             ".ks.Sk.",
             "kkkkkkk",
             "kYYzYyk",
             "kYYkYyk",
             "kkkkkkk"],
    'drop': ["...k...",
             "..kck..",
             "..kBk..",
             ".kcBBk.",
             ".kBBbk.",
             ".kBbbk.",
             "..kkk.."],
    'gate': [".kkkkk.",
             "kSSSSsk",
             "kSkpksk",
             "kSkPksk",
             "kSkPksk",
             "kSkoksk",
             "kkkkkkk"],
    'home': ["...k...",
             "..kRk..",
             ".kRRrk.",
             "kRRRRrk",
             "kWWkWwk",
             "kWWkWwk",
             "kkkkkkk"],
    'coin': [".kkkkk.",
             "kzYYYyk",
             "kYzkYyk",
             "kYkYkyk",
             "kYYkyyk",
             "kyyyyyk",
             ".kkkkk."],
    'shield': ["kkkkkkk",
               "ktSSSsk",
               "ktSSSsk",
               "kSSSssk",
               ".kSssk.",
               "..ksk..",
               "...k..."],
    'stake': ["..kkk..",
              ".kzYyk.",
              "..kYk..",
              "..kxk..",
              "..kWk..",
              "..kwk..",
              "...k..."],
    'ammo': [".kk.kk.",
             "kzykzyk",
             "kYykYyk",
             "kYykYyk",
             "kDdkDdk",
             "kDdkDdk",
             ".kk.kk."],
    'pip': [".kk.",
            "kWwk",
            "kwxk",
            ".kk."],
    'pip_on': [".kk.",
               "kfEk",
               "kEek",
               ".kk."],
    'tri_r': ["k...",
              "kk..",
              "kWk.",
              "kWWk",
              "kWk.",
              "kk..",
              "k..."],
    'tri_l': ["...k",
              "..kk",
              ".kWk",
              "kWWk",
              ".kWk",
              "..kk",
              "...k"],
    'cross': ["......k......",
              ".....kWk.....",
              ".....kWk.....",
              ".....kWk.....",
              "......k......",
              ".kkk.....kkk.",
              "kWWWk.k.kWWWk",
              ".kkk.....kkk.",
              "......k......",
              ".....kWk.....",
              ".....kWk.....",
              ".....kWk.....",
              "......k......"],
    'pointer': ["k.......",
                "kk......",
                "kWk.....",
                "kWWk....",
                "kWWWk...",
                "kWWWWk..",
                "kWWWWWk.",
                "kWWWWWWk",
                "kWWWkkkk",
                "kWkWWk..",
                "kk.kWWk.",
                "k...kkk."],
}


def glyphs():
    for name, rows in GLYPHS.items():
        b = Buf(max(len(r) for r in rows), len(rows))
        b.stamp(0, 0, rows, GL)
        reg(name, b)
    # divider: a ruled line with a small diamond
    b = Buf(33, 5)
    b.hline(0, 32, 2, LINEN, 1)
    for i in range(3):
        b.hline(16 - i, 16 + i, 2 - (2 - i), LINEN, 1)
        b.hline(16 - i, 16 + i, 2 + (2 - i), LINEN, 1)
    b.px(16, 2, EMBER, 3)
    reg('divider', b, None, slice3=[12, 12])


# ------------------------------------------------------------------ logo

def logo(font_path):
    """The title lettering: chunky letters with a wheat-to-rust gradient, a
    dark outline and a hard drop shadow, set over a small gate arch."""
    size = 40
    f = ImageFont.truetype(font_path, size)
    text = 'FARROWGATE'
    tmp = Image.new('L', (400, 80), 0)
    d = ImageDraw.Draw(tmp)
    d.fontmode = '1'
    d.text((4, 4), text, font=f, fill=255)
    bb = tmp.getbbox()
    glyph = np.array(tmp.crop(bb)) > 127
    gh, gw = glyph.shape
    b = Buf(gw + 6, gh + 8)
    ys = np.where(glyph.any(axis=1))[0]
    for y in range(gh):
        t = y / max(1, gh - 1)
        if t < 0.18:
            col = (LINEN, 5)
        elif t < 0.45:
            col = (STRAW, 5)
        elif t < 0.7:
            col = (STRAW, 4)
        elif t < 0.86:
            col = (BRASS, 3)
        else:
            col = (BRASS, 2)
        for x in range(gw):
            if glyph[y, x]:
                b.px(x + 2, y + 2, *col)
    # drop shadow, then outline
    sh = Buf(b.w, b.h)
    for y in range(gh):
        for x in range(gw):
            if glyph[y, x]:
                for k in (1, 2):
                    if not b.filled(x + 2, y + 2 + k):
                        sh.px(x + 2, y + 2 + k, RUST, 1)
    sh.blit(b)
    sh.outline(ramp_override=INK)
    reg('logo', sh)


def write_all(out_dir, font_dir):
    os.makedirs(out_dir, exist_ok=True)
    PIECES.clear()
    panel_paper()
    panel_dark()
    inset()
    buttons()
    slots()
    bars()
    highlights()
    glyphs()
    logo(os.path.join(font_dir, 'Jersey20-Regular.ttf'))
    items = sorted(PIECES.items(), key=lambda kv: -kv[1][0].h)
    W = 256
    x = y = shelf = 0
    place = {}
    for name, (b, m, extra) in items:
        if x + b.w > W:
            x = 0
            y += shelf + 1
            shelf = 0
        place[name] = (x, y)
        x += b.w + 1
        shelf = max(shelf, b.h)
    H = y + shelf + 1
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    meta = {}
    for name, (b, m, extra) in PIECES.items():
        px, py = place[name]
        arr = b.to_rgba()
        if name == 'panel_dark':
            # the dark plate lets a little of the world show through
            inner = (b.ramp == DARK)
            arr[inner, 3] = 225
        img.alpha_composite(Image.fromarray(arr, 'RGBA'), (px, py))
        e = {'x': px, 'y': py, 'w': b.w, 'h': b.h}
        if m is not None:
            e['m'] = m
        e.update(extra)
        meta[name] = e
    img.save(os.path.join(out_dir, 'ui.png'), optimize=True)
    with open(os.path.join(out_dir, 'ui.json'), 'w') as f:
        json.dump(meta, f, indent=1)
    return img, meta


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    img, meta = write_all(os.path.join(here, 'build', 'ui'), os.path.join(here, 'fonts'))
    print(img.size, len(meta))
    bg = Image.new('RGBA', img.size, (96, 128, 96, 255))
    bg.alpha_composite(img)
    upscale(bg, 4).save('/tmp/ui.png')
