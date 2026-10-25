"""Content packs: art added on top of the base sheets without editing them.

A pack is one Python file in packs/ with a function build(pack). It draws
with the same tools as the rest of the art (core.Buf, the colour ramps) and
hands its results to the Pack object:

    pack.enemy(name, frame_fn, anims, fw, fh, origin, pal=...)   an enemy sheet
    pack.boss(name, frame_fn, anims, fw, fh, origin, pal=...)    a boss sheet
    pack.prop(name, frames, origin, pal=...)                     scenery, effects, arena pieces
    pack.tile(name, buf, pal=...)                                a 16x16 ground tile
    pack.icon(name, buf, pal=...)                                a 16x16 item icon
    pack.gun(name, frames, pivot, muzzle, pal=...)               a held gun (up to 6 frames, 32 x 16 cells)
    pack.melee(name, buf, pivot, pal=...)                        a held melee weapon (one 32 x 16 cell)

Build one or more packs and merge everything into the game's art folder:

    python3 packs.py tallyman orchard        (or: python3 packs.py --all)

Every pack also writes preview images (enlarged, labelled) into
build/packs/<name>/ so the art can be looked at before it is in the game.
"""
import importlib, json, math, os, sys
try:
    import fcntl                       # Linux and macOS
except ImportError:                    # Windows: one build at a time is the rule there anyway
    fcntl = None
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from core import *

HERE = os.path.dirname(os.path.abspath(__file__))
BUILD = os.path.join(HERE, 'build')
PACKS_SRC = os.path.join(HERE, 'packs')
PACKS_OUT = os.path.join(BUILD, 'packs')
ROOT = os.path.join(HERE, '..', '..', 'Assets', 'StreamingAssets', 'fg')
FONT = ImageFont.truetype(os.path.join(HERE, 'fonts', 'Tiny5-Regular.ttf'), 8)

GROUND = {
    'windbreak': (93, 122, 104, 255), 'orchard': (112, 128, 82, 255), 'yards': (112, 100, 92, 255),
    'hollow': (62, 66, 84, 255), 'threshold': (126, 124, 118, 255), 'rootbed': (58, 46, 62, 255),
    'home': (125, 179, 86, 255), 'arena': (120, 106, 84, 255), 'dark': (40, 34, 46, 255),
}


def to_img(x, pal=None):
    """Accepts a Buf (coloured through the palette) or a ready RGBA image."""
    if isinstance(x, Buf):
        return x.image(pal)
    return x.convert('RGBA')


def glow(img, color, radius=2, alpha=0.5):
    """A soft halo behind a sprite, for things that give off light. Returns a
    new image of the same size. Used sparingly: one glowing part reads, a
    glowing everything does not."""
    a = np.array(img.split()[3], dtype=np.float32) / 255.0
    acc = np.zeros_like(a)
    for dy in range(-radius, radius + 1):
        for dx in range(-radius, radius + 1):
            d = math.hypot(dx, dy)
            if d > radius + 0.01:
                continue
            sh = np.roll(np.roll(a, dy, 0), dx, 1)
            acc = np.maximum(acc, sh * (1.0 - d / (radius + 1.0)))
    out = np.zeros((img.height, img.width, 4), np.uint8)
    out[..., 0], out[..., 1], out[..., 2] = color[0], color[1], color[2]
    out[..., 3] = np.clip(acc * alpha * 255, 0, 255).astype(np.uint8)
    res = Image.fromarray(out, 'RGBA')
    res.alpha_composite(img)
    return res


def tint_part(img, mask_color_fn):
    """Recolour pixels of an RGBA image through a function (r,g,b,a)->(r,g,b,a)."""
    px = img.load()
    for y in range(img.height):
        for x in range(img.width):
            px[x, y] = mask_color_fn(*px[x, y])
    return img


class Pack:
    def __init__(self, name):
        self.name = name
        self.dir = os.path.join(PACKS_OUT, name)
        self.enemies = {}
        self.bosses = {}
        self.props = []
        self.tiles = []
        self.icons = []
        self.guns = []
        self.melees = []
        self.ground = 'windbreak'      # preview background

    # ---- animated sheets
    def _sheet(self, store, name, frame_fn, anims, fw, fh, origin, pal, cols):
        frames, meta = [], {}
        for (an, n, fps, loop) in anims:
            meta[an] = {'start': len(frames), 'count': n, 'fps': fps, 'loop': bool(loop)}
            for i in range(n):
                im = to_img(frame_fn(an, i), pal)
                if im.size != (fw, fh):
                    raise ValueError('%s %s frame %d is %s, expected %s' % (name, an, i, im.size, (fw, fh)))
                frames.append(im)
        cols = cols or max(1, min(len(frames), 2048 // fw))
        rows = (len(frames) + cols - 1) // cols
        sheet = Image.new('RGBA', (cols * fw, rows * fh), (0, 0, 0, 0))
        for i, im in enumerate(frames):
            sheet.paste(im, ((i % cols) * fw, (i // cols) * fh))
        store[name] = (sheet, {'frame': [fw, fh], 'origin': list(origin), 'cols': cols, 'anims': meta}, frames, anims)

    def enemy(self, name, frame_fn, anims, fw, fh, origin, pal=None, cols=None):
        """anims: [(name, frame count, fps, loop)]. frame_fn(anim, i) returns
        a Buf or an RGBA image fw x fh, facing right. origin is the ground
        point (the feet) inside the frame."""
        self._sheet(self.enemies, name, frame_fn, anims, fw, fh, origin, pal, cols)

    def boss(self, name, frame_fn, anims, fw, fh, origin, pal=None, cols=None):
        self._sheet(self.bosses, name, frame_fn, anims, fw, fh, origin, pal, cols)

    # ---- single pieces
    def prop(self, name, frames, origin, pal=None):
        """frames: one Buf/image or a list of equally sized ones. origin is
        the ground point: the pixel that sits on the prop's position."""
        if not isinstance(frames, (list, tuple)):
            frames = [frames]
        ims = [to_img(f, pal) for f in frames]
        self.props.append((name, ims, origin))

    def tile(self, name, buf, pal=None):
        im = to_img(buf, pal)
        if im.size != (16, 16):
            raise ValueError('tile %s must be 16x16' % name)
        self.tiles.append((name, im))

    def gun(self, name, frames, pivot, muzzle, pal=None):
        ims = [to_img(f, pal) for f in frames]
        for im in ims:
            if im.size[0] > 32 or im.size[1] > 16:
                raise ValueError('gun %s frame is %s, bigger than 32 x 16' % (name, im.size))
        self.guns.append((name, ims, pivot, muzzle))

    def melee(self, name, buf, pivot, pal=None):
        im = to_img(buf, pal)
        if im.size[0] > 32 or im.size[1] > 16:
            raise ValueError('melee %s is %s, bigger than 32 x 16' % (name, im.size))
        self.melees.append((name, im, pivot))

    def icon(self, name, buf, pal=None):
        im = to_img(buf, pal)
        if im.size != (16, 16):
            raise ValueError('icon %s must be 16x16' % name)
        self.icons.append((name, im))

    # ---- output
    def save(self):
        os.makedirs(self.dir, exist_ok=True)
        for f in os.listdir(self.dir):
            p = os.path.join(self.dir, f)
            if os.path.isfile(p):
                os.remove(p)
        man = {'enemies': {}, 'bosses': {}, 'props': {}, 'tiles': {}, 'icons': {}, 'guns': {}, 'melee': {}}
        if self.guns or self.melees:
            rows = len(self.guns) + len(self.melees)
            sheet = Image.new('RGBA', (32 * 6, 16 * rows), (0, 0, 0, 0))
            r = 0
            for name, ims, pivot, muzzle in self.guns:
                for k, im in enumerate(ims):
                    sheet.paste(im, (k * 32, r * 16))
                man['guns'][name] = {'row': r, 'frames': len(ims), 'pivot': list(pivot), 'cell': [32, 16], 'muzzle': list(muzzle)}
                r += 1
            for name, im, pivot in self.melees:
                sheet.paste(im, (0, r * 16))
                man['melee'][name] = {'row': r, 'pivot': list(pivot), 'size': list(im.size), 'cell': [32, 16]}
                r += 1
            sheet.save(os.path.join(self.dir, 'weapons.png'))
        for kind, store in (('enemies', self.enemies), ('bosses', self.bosses)):
            for name, (sheet, meta, frames, anims) in store.items():
                sheet.save(os.path.join(self.dir, '%s.%s.png' % (kind, name)))
                man[kind][name] = meta
                self._preview_anim(kind, name, meta, frames, anims)
        if self.props:
            W = 512
            x = y = rowh = 0
            place = []
            for name, ims, origin in self.props:
                w, h = ims[0].size
                tw = w * len(ims)
                if tw > W:
                    raise ValueError('prop %s is too wide for the sheet (%d px)' % (name, tw))
                if x + tw > W:
                    x, y, rowh = 0, y + rowh + 1, 0
                place.append((name, ims, origin, x, y))
                x += tw + 1
                rowh = max(rowh, h)
            sheet = Image.new('RGBA', (W, y + rowh), (0, 0, 0, 0))
            for name, ims, origin, px, py in place:
                w, h = ims[0].size
                for i, im in enumerate(ims):
                    sheet.paste(im, (px + i * w, py))
                man['props'][name] = {'x': px, 'y': py, 'w': w, 'h': h, 'frames': len(ims), 'ox': origin[0], 'oy': origin[1]}
            sheet.save(os.path.join(self.dir, 'props.png'))
            self._preview_props()
        for kind, items, cols in (('tiles', self.tiles, 16), ('icons', self.icons, 8)):
            if not items:
                continue
            rows = (len(items) + cols - 1) // cols
            sheet = Image.new('RGBA', (cols * 16, rows * 16), (0, 0, 0, 0))
            for i, (name, im) in enumerate(items):
                sheet.paste(im, ((i % cols) * 16, (i // cols) * 16))
                man[kind][name] = [i % cols, i // cols]
            sheet.save(os.path.join(self.dir, kind + '.png'))
            self._preview_grid(kind, items)
        json.dump(man, open(os.path.join(self.dir, 'pack.json'), 'w'), indent=1)

    def _bg(self):
        return GROUND.get(self.ground, GROUND['windbreak'])

    def _preview_anim(self, kind, name, meta, frames, anims):
        fw, fh = meta['frame']
        maxn = max(n for (_, n, _, _) in anims)
        K = 3 if fw <= 72 else 2
        W = 44 + maxn * (fw + 2)
        H = len(anims) * (fh + 3) + 4
        img = Image.new('RGBA', (W, H), self._bg())
        d = ImageDraw.Draw(img)
        d.fontmode = '1'
        y = 2
        i = 0
        ox, oy = meta['origin']
        for (an, n, fps, loop) in anims:
            d.text((2, y + fh // 2 - 4), an, font=FONT, fill=(245, 240, 223, 255))
            for k in range(n):
                x = 44 + k * (fw + 2)
                # the ground point, so feet can be checked against it
                d.line((x + ox - 3, y + oy, x + ox + 3, y + oy), fill=(255, 255, 255, 70))
                img.alpha_composite(frames[i], (x, y))
                i += 1
            y += fh + 3
        upscale(img, K).save(os.path.join(self.dir, 'preview.%s.%s.png' % (kind, name)))

    def _preview_props(self):
        items = self.props
        W = 480
        x = y = rowh = 4
        rowh = 0
        place = []
        for name, ims, origin in items:
            w, h = ims[0].size
            tw = max(w * min(len(ims), 4) + 4, FONT.getlength(name) + 6)
            if x + tw > W:
                x, y, rowh = 4, y + rowh + 14, 0
            place.append((name, ims, x, y))
            x += int(tw) + 4
            rowh = max(rowh, h)
        img = Image.new('RGBA', (W, y + rowh + 16), self._bg())
        d = ImageDraw.Draw(img)
        d.fontmode = '1'
        for name, ims, px, py in place:
            w, h = ims[0].size
            for i, im in enumerate(ims[:4]):
                img.alpha_composite(im, (px + i * w, py))
            d.text((px, py + h + 1), name, font=FONT, fill=(245, 240, 223, 255))
        upscale(img, 2).save(os.path.join(self.dir, 'preview.props.png'))

    def _preview_grid(self, kind, items):
        cols = 12
        rows = (len(items) + cols - 1) // cols
        if kind == 'tiles':
            # tiles are shown tiled 3x3 so seams are visible
            img = Image.new('RGBA', (len(items) * 52 + 4, 64), (30, 26, 34, 255))
            d = ImageDraw.Draw(img)
            d.fontmode = '1'
            for i, (name, im) in enumerate(items):
                for a in range(3):
                    for b in range(3):
                        img.paste(im, (4 + i * 52 + a * 16, 2 + b * 16))
                d.text((4 + i * 52, 52), name[-9:], font=FONT, fill=(245, 240, 223, 255))
        else:
            img = Image.new('RGBA', (cols * 40 + 4, rows * 30 + 4), (201, 176, 124, 255))
            d = ImageDraw.Draw(img)
            d.fontmode = '1'
            for i, (name, im) in enumerate(items):
                x, y = 4 + (i % cols) * 40, 4 + (i // cols) * 30
                img.alpha_composite(im, (x + 10, y))
                d.text((x, y + 17), name[:9], font=FONT, fill=(36, 26, 40, 255))
        upscale(img, 3).save(os.path.join(self.dir, 'preview.%s.png' % kind))


# --------------------------------------------------------------- merge

def _resave(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    Image.open(src).convert('RGBA').save(dst)


def _stack(base, extra):
    """Put `extra` under `base`; returns the new image and the y offset."""
    w = max(base.width, extra.width)
    out = Image.new('RGBA', (w, base.height + extra.height), (0, 0, 0, 0))
    out.paste(base, (0, 0))
    out.paste(extra, (0, base.height))
    return out, base.height


MAX_SHEET = 8192    # the tallest texture Unity (and most graphics cards) will load


def _fold(img, entries, limit=MAX_SHEET):
    """Cut a sheet that has grown taller than `limit` into bands and lay the
    bands side by side, moving each entry with its band. Cuts only fall
    between entries, so no picture is ever split. Entries are dicts with
    x, y, w, h and frames (laid out across); they are changed in place."""
    if img.height <= limit:
        return img
    spans = sorted((e['y'], e['y'] + e['h']) for e in entries)
    bands, top, reach, safe = [], 0, 0, 0
    for y0, y1 in spans:
        if y0 >= reach:
            safe = y0          # nothing above crosses this line
        if y1 - top > limit:
            if safe <= top:
                raise ValueError('no clean place to cut the sheet under %d px' % limit)
            bands.append((top, safe))
            top = safe
        reach = max(reach, y1)
    bands.append((top, img.height))
    out = Image.new('RGBA', (img.width * len(bands), max(b - a for a, b in bands)), (0, 0, 0, 0))
    for i, (a, b) in enumerate(bands):
        out.paste(img.crop((0, a, img.width, b)), (i * img.width, 0))
    for e in entries:
        i = next(k for k, (a, b) in enumerate(bands) if a <= e['y'] < b)
        e['x'] += i * img.width
        e['y'] -= bands[i][0]
    return out


def export_packs():
    """Merge every built pack into the game's art folder. The base sheets
    in build/ are never changed: packs are appended below them in the
    exported copies, and their entries are added to the manifests."""
    os.makedirs(PACKS_OUT, exist_ok=True)
    lock = open(os.path.join(BUILD, '.packlock'), 'w')
    if fcntl:
        fcntl.flock(lock, fcntl.LOCK_EX)
    try:
        names = sorted(n for n in os.listdir(PACKS_OUT) if os.path.isfile(os.path.join(PACKS_OUT, n, 'pack.json')))
        art = os.path.join(ROOT, 'art')
        enemies = json.load(open(os.path.join(BUILD, 'enemies', 'enemies.json')))
        bosses = {}
        props = json.load(open(os.path.join(BUILD, 'world', 'props.json')))
        props_img = Image.open(os.path.join(BUILD, 'world', 'props.png')).convert('RGBA')
        tiles = json.load(open(os.path.join(BUILD, 'world', 'tiles.json')))
        tiles_img = Image.open(os.path.join(BUILD, 'world', 'tiles.png')).convert('RGBA')
        items = json.load(open(os.path.join(BUILD, 'items', 'items.json')))
        icons_img = Image.open(os.path.join(BUILD, 'items', 'icons.png')).convert('RGBA')
        weapons_img = Image.open(os.path.join(BUILD, 'items', 'weapons.png')).convert('RGBA')
        for n in names:
            d = os.path.join(PACKS_OUT, n)
            man = json.load(open(os.path.join(d, 'pack.json')))
            for name, meta in man['enemies'].items():
                _resave(os.path.join(d, 'enemies.%s.png' % name), os.path.join(art, 'enemies', name + '.png'))
                enemies[name] = meta
            for name, meta in man['bosses'].items():
                _resave(os.path.join(d, 'bosses.%s.png' % name), os.path.join(art, 'bosses', name + '.png'))
                bosses[name] = meta
            if man['props']:
                props_img, off = _stack(props_img, Image.open(os.path.join(d, 'props.png')).convert('RGBA'))
                for name, p in man['props'].items():
                    q = dict(p)
                    q['y'] += off
                    props[name] = q
            if man['tiles']:
                tiles_img, off = _stack(tiles_img, Image.open(os.path.join(d, 'tiles.png')).convert('RGBA'))
                for name, c in man['tiles'].items():
                    tiles['tiles'][name] = [c[0], c[1] + off // 16]
            if man.get('guns') or man.get('melee'):
                weapons_img, off = _stack(weapons_img, Image.open(os.path.join(d, 'weapons.png')).convert('RGBA'))
                for name, gm in man.get('guns', {}).items():
                    q = dict(gm)
                    q['row'] += off // 16
                    items['guns'][name] = q
                for name, mm in man.get('melee', {}).items():
                    q = dict(mm)
                    q['row'] += off // 16
                    items['melee'][name] = q
            if man['icons']:
                icons_img, off = _stack(icons_img, Image.open(os.path.join(d, 'icons.png')).convert('RGBA'))
                for name, c in man['icons'].items():
                    items['icons'][name] = [c[0] * 16, c[1] * 16 + off]
        os.makedirs(os.path.join(art, 'bosses'), exist_ok=True)
        json.dump(enemies, open(os.path.join(art, 'enemies', 'enemies.json'), 'w'))
        json.dump(bosses, open(os.path.join(art, 'bosses', 'bosses.json'), 'w'))
        props_img = _fold(props_img, list(props.values()))
        props_img.save(os.path.join(art, 'world', 'props.png'))
        json.dump(props, open(os.path.join(art, 'world', 'props.json'), 'w'))
        tiles_img.save(os.path.join(art, 'world', 'tiles.png'))
        json.dump(tiles, open(os.path.join(art, 'world', 'tiles.json'), 'w'))
        icons_img.save(os.path.join(art, 'items', 'icons.png'))
        weapons_img.save(os.path.join(art, 'items', 'weapons.png'))
        json.dump(items, open(os.path.join(art, 'items', 'items.json'), 'w'))
        return names
    finally:
        if fcntl:
            fcntl.flock(lock, fcntl.LOCK_UN)
        lock.close()


def build_pack(name):
    sys.path.insert(0, PACKS_SRC)
    mod = importlib.import_module(name)
    p = Pack(name)
    mod.build(p)
    p.save()
    return p


def all_pack_names():
    return sorted(f[:-3] for f in os.listdir(PACKS_SRC) if f.endswith('.py') and not f.startswith('_'))
