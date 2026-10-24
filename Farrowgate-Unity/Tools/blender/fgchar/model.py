"""The farmhand: skeleton, body and first outfit, built from measurements.

Everything is in sprite pixels. The character stands on z = 0 facing -Y with
its own left at +X, and is about 32 units tall with a large head, the same
proportions as the game's hand-made sprites.

Each wardrobe layer is its own mesh (body, top, pants, shoes, hair) skinned
to one shared skeleton, so any top fits any pants in any animation, exactly
like the 2D layers they replace."""
import math

import numpy as np

from .geom import Mesh, cut

# name: (ramp, options). Ramp names are the game's palette rows.
MATERIALS = {
    'skin': {'ramp': 'skin'},
    'skin_shade': {'ramp': 'skin', 'bias': -0.30},
    'linen': {'ramp': 'linen'},
    'top': {'ramp': 'top'},
    'top_dark': {'ramp': 'top', 'bias': -0.45},
    'top_light': {'ramp': 'top', 'bias': 0.30},
    'button': {'ramp': 'bone', 'shade': 4, 'weight': 6.0, 'edge': False},
    'pants': {'ramp': 'pants'},
    'pants_dark': {'ramp': 'pants', 'bias': -0.40},
    'leather': {'ramp': 'leather', 'bias': -0.10},
    'brass': {'ramp': 'brass', 'shade': 4, 'weight': 5.0, 'edge': False},
    'shoes': {'ramp': 'shoes'},
    'sole': {'ramp': 'dark', 'bias': -0.20},
    'hair': {'ramp': 'hair'},
    'hair_light': {'ramp': 'hair', 'bias': 0.22},
}

# ---- skeleton: name, head, tail, parent
SHOULDER_X, SHOULDER_Z = 4.7, 19.3
ELBOW = (5.5, 0.1, 15.6)
WRIST = (5.9, -0.2, 12.2)
HAND = (6.0, -0.35, 10.9)
HIP_X, HIP_Z = 2.2, 10.4
KNEE = (2.3, -0.25, 5.9)
ANKLE = (2.3, 0.15, 1.9)
TOE = (2.35, -3.3, 0.9)
HEAD_C = (0.0, -0.15, 26.1)
HEAD_R = (5.75, 5.2, 5.6)


def _m(p):
    return (-p[0], p[1], p[2])


def skeleton():
    b = [
        ('root', (0, 0, 0), (0, 0, 3), None),
        ('hips', (0, 0, 10.4), (0, 0, 13.0), 'root'),
        ('spine', (0, 0, 13.0), (0, 0, 16.4), 'hips'),
        ('chest', (0, 0, 16.4), (0, 0, 20.4), 'spine'),
        ('head', (0, 0, 20.4), (0, 0, 26.0), 'chest'),
    ]
    for s, f in (('L', lambda p: p), ('R', _m)):
        b += [
            ('upperarm.' + s, f((SHOULDER_X, 0, SHOULDER_Z)), f(ELBOW), 'chest'),
            ('forearm.' + s, f(ELBOW), f(WRIST), 'upperarm.' + s),
            ('hand.' + s, f(WRIST), f((HAND[0], HAND[1], HAND[2] - 1.2)), 'forearm.' + s),
            ('thigh.' + s, f((HIP_X, 0, HIP_Z)), f(KNEE), 'hips'),
            ('shin.' + s, f(KNEE), f(ANKLE), 'thigh.' + s),
            ('foot.' + s, f(ANKLE), f(TOE), 'shin.' + s),
        ]
    return b


# points the game needs: name, bone, position
def markers():
    return [
        ('grip.R', 'hand.R', _m(HAND)),
        ('grip.L', 'hand.L', HAND),
        ('face', 'head', (0.0, HEAD_C[1] - HEAD_R[1], HEAD_C[2] - 0.6)),
        ('crown', 'head', (0.0, HEAD_C[1], HEAD_C[2] + HEAD_R[2])),
    ]


# ---- shared shapes

TORSO = [
    # z, half width, half depth, weights
    (9.6, 3.2, 2.3, {'hips': 1.0}),
    (10.8, 3.7, 2.6, {'hips': 1.0}),
    (12.4, 3.5, 2.4, {'hips': 0.6, 'spine': 0.4}),
    (14.2, 3.5, 2.4, {'spine': 1.0}),
    (16.2, 3.9, 2.6, {'spine': 0.4, 'chest': 0.6}),
    (18.2, 4.3, 2.7, {'chest': 1.0}),
    (19.6, 4.2, 2.5, {'chest': 1.0}),
    (20.5, 2.8, 2.0, {'chest': 1.0}),
]


def _torso(mesh, mat, group, grow, z0=None, z1=None, mat_fn=None, n=14):
    secs = []
    for z, rx, ry, w in TORSO:
        if z0 is not None and z < z0 - 1e-6:
            continue
        if z1 is not None and z > z1 + 1e-6:
            continue
        secs.append({'z': z, 'rx': rx + grow, 'ry': ry + grow, 'e': 2.7, 'w': w})
    return mesh.loft(secs, mat, group, n=n, mat_fn=mat_fn)


def _arm(mesh, side, mat, grow, hand_mat=None, cuff_mat=None, to_wrist=1.0):
    f = (lambda p: p) if side == 'L' else _m
    g = 'arm.' + side
    sh = f((SHOULDER_X + 0.5, 0, SHOULDER_Z - 0.3))
    el, wr = f(ELBOW), f(WRIST)
    mesh.limb(sh, el, 1.3 + grow, 1.15 + grow, mat, g, 'upperarm.' + side, n=10)
    end = tuple(el[i] + (wr[i] - el[i]) * to_wrist for i in range(3))
    mesh.limb(el, end, 1.15 + grow, 1.0 + grow, mat, g, 'forearm.' + side, n=10)
    if cuff_mat:
        a = tuple(el[i] + (wr[i] - el[i]) * (to_wrist - 0.22) for i in range(3))
        mesh.limb(a, end, 1.12 + grow, 1.12 + grow, cuff_mat, g, 'forearm.' + side, n=10, round_start=False, round_end=False)
    if hand_mat:
        mesh.blob(f(HAND), (1.2, 1.25, 1.45), hand_mat, g, 'hand.' + side, n=10, rings=5, e=2.3)


def _leg(mesh, side, mat, grow, to_ankle=1.0, hem_mat=None):
    f = (lambda p: p) if side == 'L' else _m
    g = 'leg.' + side
    hip, kn, an = f((HIP_X, 0, HIP_Z + 0.2)), f(KNEE), f(ANKLE)
    mesh.limb(hip, kn, 1.85 + grow, 1.55 + grow, mat, g, 'thigh.' + side, n=10)
    end = tuple(kn[i] + (an[i] - kn[i]) * to_ankle for i in range(3))
    mesh.limb(kn, end, 1.55 + grow, 1.35 + grow, mat, g, 'shin.' + side, n=10, round_end=hem_mat is None)
    if hem_mat:
        a = tuple(kn[i] + (an[i] - kn[i]) * (to_ankle - 0.2) for i in range(3))
        mesh.limb(a, end, 1.45 + grow, 1.5 + grow, hem_mat, g, 'shin.' + side, n=10, round_start=False, round_end=False)


def _foot(mesh, side, mat, grow, sole_mat=None, shaft=None):
    f = (lambda p: p) if side == 'L' else _m
    g = 'leg.' + side
    x = f(ANKLE)[0]
    w = {'foot.' + side: 1.0}
    r = 1.5 + grow
    # heel to toe, a rounded box lying on the ground
    secs = []
    for y, rx, rz, cz in ((1.5, 0.9, 0.7, 1.0), (1.1, 1.35, 1.0, 1.05), (0.0, 1.5, 1.15, 1.2), (-1.6, 1.5, 1.05, 1.1), (-2.9, 1.35, 0.85, 0.9), (-3.5, 0.8, 0.5, 0.75)):
        secs.append({'z': -y, 'rx': rx / 1.5 * r, 'ry': rz + grow * 0.7, 'e': 2.8, 'ox': x, 'oy': cz + grow * 0.3, 'w': w})
    # loft axis runs toward the toe (-Y): local z = -Y, local y = +Z
    m = np.array([[1.0, 0, 0, 0], [0, 0, -1.0, 0], [0, 1.0, 0, 0], [0, 0, 0, 1.0]])

    def fn(si, i, ang):
        # the underside of the tube is the sole
        return sole_mat if sole_mat and math.sin(ang) < -0.55 else None

    mesh.loft(secs, mat, g, n=12, matrix=m, mat_fn=fn if sole_mat else None)
    if shaft:
        an = f(ANKLE)
        mesh.limb((an[0], an[1], shaft), (an[0], an[1] - 0.1, 1.2), 1.55 + grow, 1.6 + grow, mat, g, 'shin.' + side, n=10, round_start=False, round_end=False)


# ---- the layers

def body(variant='m1'):
    m = Mesh('body.base.' + variant)

    def split(si, i, ang):
        return 'linen' if si < 2 else None          # shorts

    _torso(m, 'skin', 'torso', 0.0, mat_fn=split)
    m.limb((0, 0, 19.6), (0, 0, 21.4), 1.7, 1.6, 'skin_shade', 'torso', 'head', n=10, round_start=False, round_end=False)
    m.blob(HEAD_C, HEAD_R, 'skin', 'head', 'head', n=18, rings=9, e=2.9, ez=2.6)
    for sx in (1, -1):
        m.blob((sx * (HEAD_R[0] + 0.15), 0.5, HEAD_C[2] - 0.9), (0.75, 0.9, 1.25), 'skin_shade', 'head', 'head', n=8, rings=4, e=2.2)
    for s in 'LR':
        _arm(m, s, 'skin', 0.0, hand_mat='skin')
        _leg(m, s, 'skin', 0.0)
        _foot(m, s, 'skin', 0.0)
    return m


def top_work_shirt(variant='m1'):
    m = Mesh('top.work_shirt.' + variant)

    def placket(si, i, ang):
        # the strip down the middle of the front (-Y is at 270 degrees)
        return 'top_dark' if abs(math.cos(ang)) < 0.14 and math.sin(ang) < 0 else None

    _torso(m, 'top', 'torso', 0.5, z0=10.8, z1=19.6, mat_fn=None)
    # shoulders and collar
    m.loft([{'z': 19.6, 'rx': 4.7, 'ry': 3.0, 'e': 2.7, 'w': {'chest': 1.0}}, {'z': 20.6, 'rx': 3.1, 'ry': 2.4, 'e': 2.5, 'w': {'chest': 1.0}}], 'top', 'torso', n=14, cap_start=False)
    m.loft([{'z': 20.3, 'rx': 2.5, 'ry': 2.3, 'e': 2.3, 'w': {'chest': 1.0}}, {'z': 21.3, 'rx': 2.3, 'ry': 2.15, 'e': 2.3, 'oy': 0.25, 'w': {'chest': 1.0}}], 'top_light', 'torso', n=12)
    # buttons down the front
    for z in (12.6, 15.0, 17.4):
        y = -3.28
        m.quad([(-0.5, y, z - 0.5), (0.5, y, z - 0.5), (0.5, y, z + 0.5), (-0.5, y, z + 0.5)], 'button', 'torso', 'spine' if z < 16 else 'chest')
    for s in 'LR':
        _arm(m, s, 'top', 0.45, cuff_mat='top_dark', to_wrist=0.86)
    return m


def pants_work_trousers(variant='mb'):
    m = Mesh('pants.work_trousers.' + variant)
    secs = [
        {'z': 9.0, 'rx': 3.3, 'ry': 2.6, 'e': 2.8, 'w': {'hips': 1.0}},
        {'z': 10.0, 'rx': 4.0, 'ry': 3.0, 'e': 2.8, 'w': {'hips': 1.0}},
        {'z': 11.2, 'rx': 4.15, 'ry': 3.05, 'e': 2.8, 'w': {'hips': 1.0}},
        {'z': 12.1, 'rx': 4.0, 'ry': 2.9, 'e': 2.8, 'w': {'hips': 1.0}},
    ]

    def belt(si, i, ang):
        return 'leather' if si == 2 else None

    m.loft(secs, 'pants', 'torso', n=14, mat_fn=belt)
    y = -3.12
    m.quad([(-0.6, y, 11.1), (0.6, y, 11.1), (0.6, y, 12.1), (-0.6, y, 12.1)], 'brass', 'torso', 'hips')
    for s in 'LR':
        _leg(m, s, 'pants', 0.5, to_ankle=0.92, hem_mat='pants_dark')
    return m


def shoes_work_boots():
    m = Mesh('shoes.work_boots.any')
    for s in 'LR':
        _foot(m, s, 'shoes', 0.5, sole_mat='sole', shaft=3.4)
    return m


def hair_side_swept(variant='m'):
    """Short hair brushed across to the character's right, with volume on
    top and a fringe that drops lower on one side."""
    m = Mesh('hair.side_swept.' + variant)
    cx, cy, cz = HEAD_C
    rx, ry, rz = HEAD_R
    m.blob((cx + 0.2, cy + 0.45, cz + 0.9), (rx + 0.75, ry + 0.8, rz + 0.55), 'hair', 'hair', 'head', n=20, rings=11, e=2.8, ez=2.5)
    # a lifted sweep along the top
    m.blob((cx - 1.6, cy - 1.2, cz + rz + 0.1), (3.6, 3.4, 1.5), 'hair_light', 'hair', 'head', n=12, rings=5, e=2.2)
    m.blob((cx + 3.3, cy - 2.6, cz + 3.3), (2.3, 2.2, 1.6), 'hair', 'hair', 'head', n=10, rings=5, e=2.2)

    def keep(x, y, z):
        front = y < cy - 0.5
        if not front:
            # the back and sides come down to the nape, shorter around the ears
            low = cz - 2.6 if abs(x) > 4.2 else cz - 3.8
            return z > low
        # fringe: lower on the character's left (+X), swept up to the right
        line = cz + 2.1 - 0.22 * x
        if abs(x) > 4.6:
            line = cz + 0.3
        return z > line

    cut(m, keep)
    return m


def farmhand():
    """The default look, layer by layer in the order the game stacks them."""
    return [body(), shoes_work_boots(), pants_work_trousers(), top_work_shirt(), hair_side_swept()]
