"""Packs the generated art and the game data for the Unity project.

Everything the game loads lives under Assets/StreamingAssets/fg as ordinary
files that Unity copies into a build untouched, so no sprite is ever
re-encoded, filtered or compressed by an import setting:

  *.png            ordinary RGBA sheets, decoded at start-up
  chars/ix/*.fgix  character layers as index data (ramp, shade, depth band),
                   coloured in the game from each character's palette
  fonts/*.png      bitmap fonts with a JSON table of glyphs
  *.json           manifests and content

Run after build_all.py (which calls this for you)."""
import json, os, shutil, struct, zlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
BUILD = os.path.join(HERE, 'build')
ROOT = os.path.join(HERE, '..', '..', 'Assets', 'StreamingAssets', 'fg')
DATA_SRC = os.path.join(HERE, '..', '..', 'Content', 'data')


def _write(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    mode = 'wb' if isinstance(data, (bytes, bytearray)) else 'w'
    with open(path, mode) as f:
        f.write(data)


def export_sheets():
    for sub in ('world', 'items', 'enemies', 'boss', 'ui'):
        src = os.path.join(BUILD, sub)
        for name in sorted(os.listdir(src)):
            p = os.path.join(src, name)
            if name.endswith('.png'):
                # re-save as plain 8-bit RGBA so every decoder agrees on it
                im = Image.open(p).convert('RGBA')
                tmp = os.path.join(BUILD, '_tmp.png')
                im.save(tmp)
                _write(os.path.join(ROOT, 'art', sub, name), open(tmp, 'rb').read())
                os.remove(tmp)
            elif name.endswith('.json'):
                _write(os.path.join(ROOT, 'art', sub, name), open(p).read())


def export_chars():
    """Split the big layer atlases into one small index file per layer option
    and variant, so the game only loads the handful it needs."""
    src = os.path.join(BUILD, 'chars')
    man = json.load(open(os.path.join(src, 'chars.json')))
    fw, fh = man['frame']
    block_h = fh * len(man['dirs'])
    block_w = fw * man['frames_per_dir']
    atlases = {}
    out_dir = os.path.join(ROOT, 'art', 'chars', 'ix')
    if os.path.isdir(out_dir):
        shutil.rmtree(out_dir)
    n = 0
    for layer, options in man['layers'].items():
        for opt, variants in options.items():
            for var, (atlas, row) in list(variants.items()):
                if atlas not in atlases:
                    atlases[atlas] = np.array(Image.open(os.path.join(src, atlas)).convert('LA'))
                a = atlases[atlas][row * block_h:(row + 1) * block_h, :block_w]
                raw = np.ascontiguousarray(a).tobytes()          # ramp, packed shade and band
                name = '%s.%s.%s' % (layer, opt, var)
                blob = b'FGIX' + struct.pack('<HH', block_w, block_h) + zlib.compress(raw, 9)
                _write(os.path.join(out_dir, name + '.fgix'), blob)
                variants[var] = 'ix/' + name + '.fgix'
                n += 1
    _write(os.path.join(ROOT, 'art', 'chars', 'chars.json'), json.dumps(man, indent=1))
    return n


def export_font(ttf, size, name, chars=None):
    """Render a pixel font to a glyph sheet with no smoothing."""
    font = ImageFont.truetype(os.path.join(HERE, 'fonts', ttf), size)
    ascent, descent = font.getmetrics()
    chars = chars or [chr(c) for c in range(32, 127)]
    glyphs = {}
    cells = []
    for ch in chars:
        tmp = Image.new('L', (size * 3, size * 3), 0)
        d = ImageDraw.Draw(tmp)
        d.fontmode = '1'
        d.text((size, size), ch, font=font, fill=255)
        bb = tmp.getbbox()
        adv = int(round(font.getlength(ch)))
        if bb is None:
            glyphs[str(ord(ch))] = [0, 0, 0, 0, 0, 0, adv]
            continue
        g = tmp.crop(bb)
        cells.append((ch, g, bb[0] - size, bb[1] - size, adv))
    W = 128
    x = y = rowh = 0
    place = []
    for ch, g, ox, oy, adv in cells:
        if x + g.width + 1 > W:
            x = 0
            y += rowh + 1
            rowh = 0
        place.append((ch, g, x, y, ox, oy, adv))
        x += g.width + 1
        rowh = max(rowh, g.height)
    H = y + rowh + 1
    sheet = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for ch, g, gx, gy, ox, oy, adv in place:
        a = np.array(g) > 127
        rgba = np.zeros((g.height, g.width, 4), np.uint8)
        rgba[a] = (255, 255, 255, 255)
        sheet.alpha_composite(Image.fromarray(rgba, 'RGBA'), (gx, gy))
        glyphs[str(ord(ch))] = [gx, gy, g.width, g.height, ox, oy, adv]
    tmp = os.path.join(BUILD, '_font.png')
    sheet.save(tmp)
    _write(os.path.join(ROOT, 'art', 'fonts', name + '.png'), open(tmp, 'rb').read())
    os.remove(tmp)
    _write(os.path.join(ROOT, 'art', 'fonts', name + '.json'),
           json.dumps({'size': size, 'ascent': ascent, 'descent': descent, 'line': ascent + descent, 'glyphs': glyphs}))


def _merge(base, extra):
    for k, v in extra.items():
        if k in base and isinstance(base[k], list) and isinstance(v, list):
            base[k] = base[k] + v
        elif k in base and isinstance(base[k], dict) and isinstance(v, dict):
            base[k].update(v)
        else:
            base[k] = v
    return base


def export_data():
    """Content/data/<name>.json is copied as it is. A folder
    Content/data/<name>.d/ holds fragments (one small file per boss, per
    enemy pack, per weapon pack) that are merged into <name>.json, so new
    content never has to edit a shared file."""
    names = set()
    for name in sorted(os.listdir(DATA_SRC)):
        if name.endswith('.json'):
            names.add(name[:-5])
        elif name.endswith('.d') and os.path.isdir(os.path.join(DATA_SRC, name)):
            names.add(name[:-2])
    for name in sorted(names):
        p = os.path.join(DATA_SRC, name + '.json')
        data = json.load(open(p, encoding='utf-8')) if os.path.exists(p) else {}
        d = os.path.join(DATA_SRC, name + '.d')
        if os.path.isdir(d):
            for frag in sorted(os.listdir(d)):
                if frag.endswith('.json'):
                    try:
                        _merge(data, json.load(open(os.path.join(d, frag), encoding='utf-8')))
                    except Exception as e:
                        raise SystemExit('bad data fragment %s/%s: %s' % (name + '.d', frag, e))
        _write(os.path.join(ROOT, 'data', name + '.json'), json.dumps(data, indent=1, ensure_ascii=False))


def export():
    n = export_chars()
    export_sheets()
    export_font('Tiny5-Regular.ttf', 8, 'small')
    export_font('Jersey10-Regular.ttf', 16, 'head')
    shutil.copy(os.path.join(HERE, 'fonts', 'OFL-Jersey.txt'), os.path.join(ROOT, 'art', 'fonts', 'OFL.txt'))
    export_data()
    import packlib
    merged = packlib.export_packs()
    print('exported for Unity: %d character layers, %d content packs' % (n, len(merged)))


if __name__ == '__main__':
    export()
