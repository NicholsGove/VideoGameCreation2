"""Builds every character layer sheet and the manifest the game reads."""
import json, os, sys, time
from core import *
from character import *
from wardrobe import *
from hair import *
from gear import *
from anims import *
import armor_sets
import cosmetics

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build', 'chars')
RIGS = [Rig(g, b) for g in 'mf' for b in range(3)]


def frames_for(rig, drawers):
    """drawers: list of (key, fn) where fn(buf, sk) draws one layer. Returns
    {key: Buf sheet} with rows = directions and columns = frames."""
    sheets = {k: Buf(FW * FRAMES_PER_DIR, FH * 3) for k, _ in drawers}
    for di, d in enumerate(DIRS):
        for name, count, fps, loop in ANIMS:
            start = ANIM_INDEX[name][0]
            for i in range(count):
                p, post = pose(name, i, d)
                sk = Skel(rig, p, d)
                for k, fn in drawers:
                    b = Buf(FW, FH)
                    fn(b, sk)
                    if 'rot' in post and post['rot']:
                        y0 = 12 if name == 'death' else 16
                        b = b.rot_region(post['rot'], y0)
                    if 'shift' in post:
                        b = b.shifted(post['shift'][0], post['shift'][1])
                    sh = sheets[k]
                    ox, oy = (start + i) * FW, di * FH
                    sh.ramp[oy:oy + FH, ox:ox + FW] = b.ramp
                    sh.shade[oy:oy + FH, ox:ox + FW] = b.shade
                    sh.band[oy:oy + FH, ox:ox + FW] = b.band
    return sheets


def stack(sheets, keys):
    out = Buf(FW * FRAMES_PER_DIR, FH * 3 * len(keys))
    for i, k in enumerate(keys):
        s = sheets[k]
        oy = i * FH * 3
        out.ramp[oy:oy + FH * 3] = s.ramp
        out.shade[oy:oy + FH * 3] = s.shade
        out.band[oy:oy + FH * 3] = s.band
    return out


def build(out=OUT, verbose=True):
    os.makedirs(out, exist_ok=True)
    t0 = time.time()
    manifest = {
        'frame': [FW, FH], 'origin': [CX, FEET_Y + 1], 'dirs': DIRS, 'frames_per_dir': FRAMES_PER_DIR,
        'anims': {n: {'start': ANIM_INDEX[n][0], 'count': c, 'fps': f, 'loop': l} for n, c, f, l in ANIMS},
        'layers': {}, 'options': {}, 'palette': {}, 'hands': {},
    }
    L = manifest['layers']

    def reg(layer, opt, variant, atlas, row):
        L.setdefault(layer, {}).setdefault(opt, {})[variant] = [atlas, row]

    # ---- per rig: body, tops, gloves, chest armor, outfits
    for rig in RIGS:
        drawers = [('body', lambda b, sk: draw_body(b, sk))]
        for D in TOP_DESIGNS:
            drawers.append(('top:' + D['id'], lambda b, sk, D=D: draw_top(b, sk, D)))
        for D in GLOVES:
            drawers.append(('gloves:' + D['id'], lambda b, sk, D=D: draw_gloves(b, sk, D)))
        for D in CHESTS:
            drawers.append(('chest:' + D['id'], lambda b, sk, D=D: draw_chest(b, sk, D)))
        for D in OUTFITS:
            drawers.append(('outfit:' + D['id'], lambda b, sk, D=D: draw_outfit(b, sk, D)))
        sheets = frames_for(rig, drawers)
        keys = [k for k, _ in drawers]
        atlas = 'rig_%s.png' % rig.key
        save_index(stack(sheets, keys), os.path.join(out, atlas))
        for i, k in enumerate(keys):
            if ':' in k:
                layer, opt = k.split(':')
            else:
                layer, opt = k, 'base'
            reg(layer, opt, rig.key, atlas, i)
        if verbose:
            print('rig', rig.key, round(time.time() - t0, 1))

    # ---- per gender: faces and hair
    for g in 'mf':
        rig = Rig(g, 1)
        drawers = []
        for f in range(4):
            drawers.append(('face:%d' % f, lambda b, sk, f=f: draw_face(b, sk, f)))
        for st in HAIR_STYLES:
            drawers.append(('hair:' + st, lambda b, sk, st=st: draw_hair(b, sk, st)))
        sheets = frames_for(rig, drawers)
        keys = [k for k, _ in drawers]
        atlas = 'head_%s.png' % g
        save_index(stack(sheets, keys), os.path.join(out, atlas))
        for i, k in enumerate(keys):
            layer, opt = k.split(':')
            reg(layer, opt, g, atlas, i)
        if verbose:
            print('head', g, round(time.time() - t0, 1))

    # ---- per gender and hip width: pants
    for g in 'mf':
        for hip_key, build_i in (('a', 0), ('b', 1)):
            rig = Rig(g, build_i)
            drawers = [('pants:' + D['id'], (lambda b, sk, D=D: draw_pants(b, sk, D))) for D in PANTS_DESIGNS]
            sheets = frames_for(rig, drawers)
            keys = [k for k, _ in drawers]
            atlas = 'pants_%s%s.png' % (g, hip_key)
            save_index(stack(sheets, keys), os.path.join(out, atlas))
            for i, k in enumerate(keys):
                layer, opt = k.split(':')
                reg(layer, opt, g + hip_key, atlas, i)
        if verbose:
            print('pants', g, round(time.time() - t0, 1))

    # ---- shared by everyone: shoes, boots, hats, masks, back items
    rig = Rig('m', 1)
    drawers = []
    for D in SHOE_DESIGNS:
        drawers.append(('shoes:' + D['id'], lambda b, sk, D=D: draw_shoes(b, sk, D)))
    for D in BOOTS:
        drawers.append(('boots:' + D['id'], lambda b, sk, D=D: draw_shoes(b, sk, D)))
    for D in HATS:
        drawers.append(('hat:' + D['id'], lambda b, sk, D=D: draw_hat(b, sk, D)))
    for D in MASKS:
        drawers.append(('mask:' + D['id'], lambda b, sk, D=D: draw_mask(b, sk, D)))
    for D in BACKS:
        drawers.append(('back:' + D['id'], lambda b, sk, D=D: draw_back(b, sk, D)))
    # trophies (cosmetics.py): worn in a slot each, found by id
    for D in cosmetics.COSMETICS:
        drawers.append(('cosmetic:' + D['id'], lambda b, sk, D=D: cosmetics.draw(b, sk, D['id'])))
    sheets = frames_for(rig, drawers)
    keys = [k for k, _ in drawers]
    save_index(stack(sheets, keys), os.path.join(out, 'common.png'))
    for i, k in enumerate(keys):
        layer, opt = k.split(':')
        reg(layer, opt, 'any', 'common.png', i)

    # ---- worn armor (armor_sets.py). These layers are found by the id of the
    # piece worn (the `visual` of an armor item), never through the wardrobe,
    # so they are registered as layers but not listed in the options below.
    A = armor_sets.NEW
    for rig in RIGS:
        drawers = [('chest:' + k, fn) for k, fn in A['chest'].items()]
        drawers += [('gloves:' + k, fn) for k, fn in A['gloves'].items()]
        sheets = frames_for(rig, drawers)
        keys = [k for k, _ in drawers]
        atlas = 'armor_%s.png' % rig.key
        save_index(stack(sheets, keys), os.path.join(out, atlas))
        for i, k in enumerate(keys):
            layer, opt = k.split(':')
            reg(layer, opt, rig.key, atlas, i)
        if verbose:
            print('armor', rig.key, round(time.time() - t0, 1))
    # leg armor replaces the trousers, so it comes in the trousers' four variants
    for g in 'mf':
        for hip_key, build_i in (('a', 0), ('b', 1)):
            rig = Rig(g, build_i)
            drawers = [('legs:' + k, fn) for k, fn in A['legs'].items()]
            sheets = frames_for(rig, drawers)
            keys = [k for k, _ in drawers]
            atlas = 'legs_%s%s.png' % (g, hip_key)
            save_index(stack(sheets, keys), os.path.join(out, atlas))
            for i, k in enumerate(keys):
                layer, opt = k.split(':')
                reg(layer, opt, g + hip_key, atlas, i)
    # helmets and boots fit every body
    rig = Rig('m', 1)
    drawers = [('hat:' + k, fn) for k, fn in A['hat'].items()] + [('boots:' + k, fn) for k, fn in A['boots'].items()]
    sheets = frames_for(rig, drawers)
    keys = [k for k, _ in drawers]
    save_index(stack(sheets, keys), os.path.join(out, 'armor_common.png'))
    for i, k in enumerate(keys):
        layer, opt = k.split(':')
        reg(layer, opt, 'any', 'armor_common.png', i)
    if verbose:
        print('armor legs, helmets, boots', round(time.time() - t0, 1))

    # ---- option lists and names for the wardrobe
    O = manifest['options']
    O['top'] = [{'id': D['id'], 'name': D['name'], 'accent': RAMP_NAMES[D.get('accent', LINEN)]} for D in TOP_DESIGNS]
    O['pants'] = [{'id': D['id'], 'name': D['name'], 'name_m': D.get('name_m', D['name'])} for D in PANTS_DESIGNS]
    O['shoes'] = [{'id': D['id'], 'name': D['name']} for D in SHOE_DESIGNS]
    O['hair'] = [{'id': s, 'name': n} for s, n in zip(HAIR_STYLES, HAIR_NAMES)]
    O['face'] = {'m': FACE_NAMES['m'], 'f': FACE_NAMES['f']}
    O['hat'] = [{'id': D['id'], 'name': D['name']} for D in HATS]
    O['mask'] = [{'id': D['id'], 'name': D['name']} for D in MASKS]
    O['back'] = [{'id': D['id'], 'name': D['name']} for D in BACKS]
    O['gloves'] = [{'id': D['id'], 'name': D['name']} for D in GLOVES]
    O['chest'] = [{'id': D['id'], 'name': D['name']} for D in CHESTS]
    O['outfit'] = [{'id': D['id'], 'name': D['name']} for D in OUTFITS]
    O['cosmetic'] = [{'id': D['id'], 'name': D['name'], 'kind': D['kind'], 'source': D['source']} for D in cosmetics.COSMETICS]
    O['build'] = ['Slim', 'Average', 'Broad']

    P = manifest['palette']
    P['ramp_names'] = RAMP_NAMES
    P['master'] = [['#%02x%02x%02x' % c for c in MASTER[i]] for i in range(N_RAMPS)]
    P['skin'] = [['#%02x%02x%02x' % c for c in ramp(h, warm=True, contrast=0.85)] for h in SKIN_TONES]
    P['lip'] = [['#%02x%02x%02x' % c for c in ramp(lip_from_skin(h), warm=True, contrast=0.85)] for h in SKIN_TONES]
    P['hair'] = [['#%02x%02x%02x' % c for c in ramp(h)] for h in HAIR_COLORS]
    P['hair_names'] = HAIR_COLOR_NAMES
    P['iris'] = [['#%02x%02x%02x' % c for c in ramp(h)] for h in IRIS_COLORS]
    P['iris_names'] = IRIS_NAMES
    P['dye'] = [['#%02x%02x%02x' % c for c in ramp(h)] for h in DYES]
    P['dye_names'] = DYE_NAMES

    H = manifest['hands']
    for d in DIRS:
        H[d] = []
        for name, count, fps, loop in ANIMS:
            for i in range(count):
                H[d].append(list(hand_anchor(name, i, d)))

    with open(os.path.join(out, 'chars.json'), 'w') as f:
        json.dump(manifest, f, indent=1)
    if verbose:
        print('done', round(time.time() - t0, 1), 's')
    return manifest


if __name__ == '__main__':
    build()
