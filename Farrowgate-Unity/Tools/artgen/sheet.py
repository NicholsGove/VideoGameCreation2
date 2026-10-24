"""Contact sheets for reviewing the character art at a glance.

    python sheet.py [output folder]

Writes character_sheet.png (bases, animation, clothing, armor) and
armor_sheet.png / armor_silhouettes.png (the 21 armor sets), enlarged three
times. Nothing here is used by the game."""
import os, sys
from core import *
from character import *
from wardrobe import *
from hair import *
from gear import *
from anims import *
import armor_sets
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = ImageFont.truetype(os.path.join(HERE, 'fonts', 'Tiny5-Regular.ttf'), 8)
BG = (104, 142, 92, 255)
INKC = (36, 26, 40, 255)


def frame(rig, d, look, pal, anim='idle', i=0, flat=None):
    p, post = pose(anim, i, d)
    sk = Skel(rig, p, d)
    L = []

    def add(fn):
        b = Buf(FW, FH)
        fn(b, sk)
        if post.get('rot'):
            b = b.rot_region(post['rot'], 12 if anim == 'death' else 16)
        if 'shift' in post:
            b = b.shifted(*post['shift'])
        L.append(b)
    # worn armor, by its id in the game data: {'hat': .., 'chest': .., 'gloves': .., 'legs': .., 'boots': ..}
    worn = look.get('armor') or {}
    # the same layer order as CharBaker.LayersFor in the game
    if look.get('back') is not None:
        add(lambda b, sk: draw_back(b, sk, BACKS[look['back']]))
    add(lambda b, sk: draw_body(b, sk))
    if worn.get('boots'):
        add(armor_sets.drawer('boots', worn['boots']))
    elif look.get('boots'):
        add(lambda b, sk: draw_shoes(b, sk, BOOTS[0]))
    else:
        add(lambda b, sk: draw_shoes(b, sk, SHOE_DESIGNS[look.get('shoes', 0)]))
    if worn.get('legs'):
        add(armor_sets.drawer('legs', worn['legs']))
    else:
        add(lambda b, sk: draw_pants(b, sk, PANTS_DESIGNS[look.get('pants', 0)]))
    if look.get('outfit') is not None:
        add(lambda b, sk: draw_outfit(b, sk, OUTFITS[look['outfit']]))
    else:
        add(lambda b, sk: draw_top(b, sk, TOP_DESIGNS[look.get('top', 0)]))
        if worn.get('chest'):
            add(armor_sets.drawer('chest', worn['chest']))
        elif look.get('chest') is not None:
            add(lambda b, sk: draw_chest(b, sk, CHESTS[look['chest']]))
    if worn.get('gloves'):
        add(armor_sets.drawer('gloves', worn['gloves']))
    elif look.get('gloves') is not None:
        add(lambda b, sk: draw_gloves(b, sk, GLOVES[look['gloves']]))
    add(lambda b, sk: draw_face(b, sk, look.get('face', 0)))
    add(lambda b, sk: draw_hair(b, sk, HAIR_STYLES[look.get('hair', 0)]))
    if look.get('mask') is not None:
        add(lambda b, sk: draw_mask(b, sk, MASKS[look['mask']]))
    if worn.get('hat'):
        add(armor_sets.drawer('hat', worn['hat']))
    elif look.get('hat') is not None:
        add(lambda b, sk: draw_hat(b, sk, HATS[look['hat']]))
    if flat is not None:
        return silhouette(L, flat)
    return compose(L, FW, FH, pal)


def silhouette(layers, colour):
    """Every layer in one flat colour: what is left of a design when the
    colours are taken away."""
    import numpy as np
    a = np.zeros((FH, FW, 4), np.uint8)
    for b in layers:
        a[b.ramp != EMPTY] = colour
    return Image.fromarray(a, 'RGBA')


def pal_for(skin=2, hair=1, top=1, pants=7, shoes=9, iris=2, accent=LINEN):
    p = build_palette({SKIN: SKIN_TONES[skin], HAIR: HAIR_COLORS[hair], TOP: DYES[top], PANTS: DYES[pants],
                       SHOES: DYES[shoes], IRIS: IRIS_COLORS[iris]})
    p[ACCENT] = p[accent]
    return p


class Sheet:
    def __init__(self, w):
        self.w = w
        self.img = Image.new('RGBA', (w, 2400), BG)
        self.d = ImageDraw.Draw(self.img)
        self.d.fontmode = '1'
        self.y = 6

    def title(self, text):
        self.y += 4
        self.d.rectangle((0, self.y, self.w, self.y + 11), fill=(60, 88, 62, 255))
        self.d.text((6, self.y + 1), text.upper(), font=FONT, fill=(245, 240, 223, 255))
        self.y += 15

    def row(self, frames, labels=None, step=FW + 4):
        x = 6
        for i, f in enumerate(frames):
            self.img.alpha_composite(f, (x, self.y))
            if labels:
                self.d.text((x + 1, self.y + FH), labels[i], font=FONT, fill=INKC)
            x += step
        self.y += FH + (10 if labels else 0)

    def save(self, path):
        out = self.img.crop((0, 0, self.w, self.y + 6))
        upscale(out, 3).save(path)


def build(out_dir):
    S = Sheet(476)
    m, f = Rig('m', 1), Rig('f', 1)

    S.title('Bases: male and female, three builds each (front, side, back)')
    fr, lb = [], []
    for g in 'mf':
        for b in range(3):
            rig = Rig(g, b)
            look = dict(top=11 if g == 'm' else 6, pants=6, hair=0 if g == 'm' else 9, face=0)
            pal = pal_for(skin=2 if g == 'm' else 3, hair=1 if g == 'm' else 3)
            for d in DIRS:
                if d != 'up' or b == 1:
                    fr.append(frame(rig, d, look, pal))
    S.row(fr, step=FW + 2)

    S.title('Faces (4 each) and skin tones (8)')
    fr = []
    for g, rig in (('m', m), ('f', f)):
        for face in range(4):
            fr.append(frame(rig, 'down', dict(face=face, hair=2 if g == 'm' else 8), pal_for(skin=face * 2 + (g == 'f'), hair=face * 3)))
    S.row(fr)
    S.row([frame(m if i % 2 == 0 else f, 'down', dict(hair=(i * 5) % 12, face=i % 4), pal_for(skin=i, hair=(i * 7 + 1) % 12, iris=i)) for i in range(8)])

    S.title('Hair: 12 styles (front and back)')
    S.row([frame(f if i % 2 else m, 'down', dict(hair=i), pal_for(hair=(i * 5 + 1) % 12, skin=(i * 3) % 8)) for i in range(12)], step=FW + 7)
    S.row([frame(f if i % 2 else m, 'up', dict(hair=i), pal_for(hair=(i * 5 + 1) % 12, skin=(i * 3) % 8)) for i in range(12)], step=FW + 7)

    for g, rig in (('male', m), ('female', f)):
        S.title('Tops: 12 designs, %s' % g)
        S.row([frame(rig, 'down', dict(top=i, hair=1 if g == 'male' else 7),
                     pal_for(top=(i * 7 + 1) % 12, accent=TOP_DESIGNS[i].get('accent', LINEN), skin=3)) for i in range(12)],
              [str(i + 1) for i in range(12)], step=FW + 7)
    for g, rig in (('male', m), ('female', f)):
        S.title('Bottoms and shoes: 12 of each, %s' % g)
        S.row([frame(rig, 'down' if i % 3 else 'side', dict(pants=i, shoes=i, top=6, hair=1 if g == 'male' else 7),
                     pal_for(pants=(i * 5 + 7) % 12, shoes=(i * 3 + 9) % 12, top=0, skin=4)) for i in range(12)],
              [str(i + 1) for i in range(12)], step=FW + 7)

    S.title('Headwear, masks, back items, gloves')
    acc = [dict(hat=0), dict(hat=1), dict(hat=2), dict(hat=3), dict(mask=0), dict(mask=1), dict(back=0), dict(back=1), dict(gloves=0), dict(gloves=1)]
    fr = []
    for i, a in enumerate(acc):
        look = dict(hair=(i * 5) % 12, top=i % 12)
        look.update(a)
        fr.append(frame(m if i % 2 else f, 'side' if 'back' in a else 'down', look, pal_for(skin=(i * 3) % 8, hair=(i * 2) % 12, top=(i + 2) % 12)))
    S.row(fr, step=FW + 12)

    S.title('Armor changes the silhouette: Fieldhand set, Harrowhide coat, boss outfit')
    fr = []
    for rig in (m, f):
        base = dict(hair=1 if rig.g == 'm' else 9, top=0)
        fr.append(frame(rig, 'down', base, pal_for()))
        fr.append(frame(rig, 'down', dict(base, hat=0, chest=0, gloves=0, boots=True), pal_for()))
        fr.append(frame(rig, 'side', dict(base, hat=0, chest=0, gloves=0, boots=True), pal_for()))
        fr.append(frame(rig, 'down', dict(base, chest=1), pal_for()))
        fr.append(frame(rig, 'side', dict(base, chest=1), pal_for()))
        fr.append(frame(rig, 'down', dict(base, outfit=0), pal_for()))
    S.row(fr, step=FW + 6)

    look = dict(hair=1, top=1)
    lookf = dict(hair=9, top=9, pants=7)
    for name in ('walk', 'run', 'walk_gun', 'roll', 'melee', 'heavy', 'death'):
        n = ANIM_INDEX[name][1]
        S.title('Animation: %s (%d frames, side and front)' % (name.replace('_', ' with '), n))
        fr = [frame(m, 'side', look, pal_for(), name, i) for i in range(n)]
        fr += [frame(f, 'down', lookf, pal_for(skin=4, hair=4, top=2, pants=9), name, i) for i in range(min(n, 12 - n))]
        S.row(fr, step=FW + 1)
    S.title('Animation: shoot, reload, hit, interact, water, use, celebrate')
    fr = []
    for name in ('shoot', 'reload', 'hit'):
        fr += [frame(m, 'side', look, pal_for(), name, i) for i in range(ANIM_INDEX[name][1])]
    S.row(fr, step=FW + 1)
    fr = []
    for name in ('interact', 'water', 'use', 'celebrate'):
        fr += [frame(f, 'side' if name != 'celebrate' else 'down', lookf, pal_for(skin=4, hair=4, top=2, pants=9), name, i) for i in range(ANIM_INDEX[name][1])]
    S.row(fr, step=FW + 1)
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, 'character_sheet.png')
    S.save(path)
    return path


def build_armor(out_dir, only=None, scale=3):
    """armor_sheet.png: every set worn whole on a man and a woman (front,
    side, back), walking and running, on a broad and a slim body, striking,
    and two mixed outfits (its helmet and boots with another set's chest
    over ordinary clothes; its legs and gloves alone). armor_silhouettes.png:
    all sets side by side in one flat colour (front, side, back, and the
    helmet alone), to check that no two share an outline."""
    names = [(k, t) for k, t in armor_sets.SET_NAMES if only is None or k in only]
    keys = [k for k, _ in armor_sets.SET_NAMES]
    done = [k for k, _ in names if all(_has(l, i) for l, i in armor_sets.set_pieces(k).items())]
    m, f, mb, fs = Rig('m', 1), Rig('f', 1), Rig('m', 2), Rig('f', 0)
    S = Sheet(14 * (FW + 4) + 12)
    S.img = Image.new('RGBA', (S.w, 60 + 80 * len(names)), BG)
    S.d = ImageDraw.Draw(S.img)
    S.d.fontmode = '1'
    S.title('Armor sets: man and woman (front, side, back), walk, run, broad and slim bodies, melee, two mixed outfits')
    for n, (k, title) in enumerate(names):
        if k not in done:
            continue
        worn = armor_sets.set_pieces(k)
        lm = dict(hair=1, top=0, pants=0, armor=worn)
        lf = dict(hair=9, top=6, pants=3, armor=worn)
        pm, pf = pal_for(skin=2 + n % 4, hair=(n * 5 + 1) % 12), pal_for(skin=(n * 3 + 1) % 8, hair=(n * 7 + 3) % 12, top=2, pants=9)
        fr = [frame(m, d, lm, pm) for d in DIRS] + [frame(f, d, lf, pf) for d in DIRS]
        fr += [frame(m, 'side', lm, pm, 'walk', 1), frame(f, 'down', lf, pf, 'walk', 6), frame(f, 'side', lf, pf, 'run', 2)]
        fr += [frame(mb, 'down', lm, pm), frame(fs, 'up', lf, pf, 'walk', 2), frame(m, 'side', lm, pm, 'melee', 2)]
        # mixed: this set's helmet and boots, the next set's chest, ordinary trousers, no gloves
        nxt = armor_sets.set_pieces(keys[(keys.index(k) + 5) % len(keys)])
        mix = dict(hat=worn['hat'], boots=worn['boots'])
        if _has('chest', nxt['chest']):
            mix['chest'] = nxt['chest']
        mix2 = dict(legs=worn['legs'], gloves=worn['gloves'])
        fr.append(frame(f if n % 2 else m, 'down', dict(hair=(n * 5) % 12, top=(n * 7) % 12, pants=(n * 5) % 12, armor=mix),
                        pal_for(skin=(n * 5) % 8, hair=(n * 3) % 12, top=(n * 5 + 2) % 12, pants=(n * 7 + 3) % 12)))
        fr.append(frame(m if n % 2 else f, 'side', dict(hair=(n * 7 + 2) % 12, top=(n * 3 + 1) % 12, shoes=(n * 5) % 12, armor=mix2),
                        pal_for(skin=(n * 3 + 2) % 8, hair=(n * 5 + 4) % 12, top=(n * 3 + 5) % 12, shoes=(n * 5 + 1) % 12)))
        S.d.text((6, S.y), title.upper(), font=FONT, fill=INKC)
        S.y += 8
        S.row(fr, step=FW + 4)
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, 'armor_sheet.png')
    out = S.img.crop((0, 0, S.w, S.y + 6))
    upscale(out, scale).save(path)

    # flat silhouettes, front and side, all sets in one strip
    T = Sheet(len(done) * (FW + 2) + 12)
    T.img = Image.new('RGBA', (T.w, 240), (226, 220, 200, 255))
    T.d = ImageDraw.Draw(T.img)
    T.d.fontmode = '1'
    ink = (36, 26, 40, 255)
    bare = dict(hair=2, top=11, pants=6)
    for rig, d in ((m, 'down'), (m, 'side'), (f, 'up')):
        T.row([frame(rig, d, dict(bare, armor=armor_sets.set_pieces(k)), None, flat=ink) for k in done], step=FW + 2)
    T.row([frame(m, 'down', dict(bare, armor=dict(hat=armor_sets.set_pieces(k)['hat'])), None, flat=ink) for k in done], step=FW + 2)
    spath = os.path.join(out_dir, 'armor_silhouettes.png')
    upscale(T.img.crop((0, 0, T.w, T.y + 6)), scale).save(spath)
    return path, spath


def _has(layer, id):
    try:
        armor_sets.drawer(layer, id)
        return True
    except (KeyError, IndexError):
        return False


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else '.'
    print(build(out))
    print(*build_armor(out))
