"""Minimal PNG writer (Blender's Python has no image library of its own)."""
import struct
import zlib

import numpy as np


def save(path, rgba):
    """rgba: uint8 array (h, w, 4) or (h, w, 3)."""
    a = np.ascontiguousarray(rgba, np.uint8)
    h, w, c = a.shape
    raw = np.zeros((h, w * c + 1), np.uint8)
    raw[:, 1:] = a.reshape(h, w * c)

    def chunk(tag, data):
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xffffffff)

    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n')
        f.write(chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6 if c == 4 else 2, 0, 0, 0)))
        f.write(chunk(b'IDAT', zlib.compress(raw.tobytes(), 9)))
        f.write(chunk(b'IEND', b''))


def upscale(rgba, k):
    return np.repeat(np.repeat(rgba, k, axis=0), k, axis=1)


def on_background(rgba, color=(125, 179, 86)):
    """Flatten onto a plain colour, for previews."""
    out = np.zeros((rgba.shape[0], rgba.shape[1], 3), np.uint8)
    a = rgba[..., 3:4].astype(float) / 255.0
    out[:] = (rgba[..., :3] * a + np.array(color) * (1 - a)).astype(np.uint8)
    return out
