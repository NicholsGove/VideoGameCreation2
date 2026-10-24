"""The game's colour ramps, read from the character manifest so sprites made
here are coloured exactly as the game will colour them."""
import json
import os

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
MANIFEST = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Assets', 'StreamingAssets', 'fg', 'art', 'chars', 'chars.json'))


def _rgb(h):
    h = h.lstrip('#')
    return [int(h[i:i + 2], 16) for i in (0, 2, 4)]


class Palette:
    def __init__(self, path=MANIFEST):
        with open(path) as f:
            self.manifest = json.load(f)
        p = self.manifest['palette']
        self.names = p['ramp_names']
        self.raw = p

    def ramp_id(self, name):
        return self.names.index(name)

    def table(self, skin=2, hair=1, iris=2, top=1, pants=7, shoes=9):
        """[ramp][shade] RGB for one look (the same choices the creator offers)."""
        p = self.raw
        rows = [[_rgb(c) for c in r] for r in p['master']]
        rows[self.ramp_id('skin')] = [_rgb(c) for c in p['skin'][skin]]
        rows[self.ramp_id('lip')] = [_rgb(c) for c in p['lip'][skin]]
        rows[self.ramp_id('hair')] = [_rgb(c) for c in p['hair'][hair]]
        rows[self.ramp_id('iris')] = [_rgb(c) for c in p['iris'][iris]]
        rows[self.ramp_id('top')] = [_rgb(c) for c in p['dye'][top]]
        rows[self.ramp_id('pants')] = [_rgb(c) for c in p['dye'][pants]]
        rows[self.ramp_id('shoes')] = [_rgb(c) for c in p['dye'][shoes]]
        return np.array(rows, np.uint8)
