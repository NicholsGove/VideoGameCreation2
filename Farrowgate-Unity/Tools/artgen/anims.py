"""Animation poses. An animation is a list of poses; a pose only says where
the skeleton is, so every layer animates without any extra drawing."""
from character import default_pose, FW, FH, CX

# name, frame count, frames per second, loops
ANIMS = [
    ('idle', 4, 4, True), ('walk', 8, 11, True), ('run', 6, 13, True),
    ('idle_gun', 4, 4, True), ('walk_gun', 8, 11, True), ('run_gun', 6, 13, True),
    ('shoot', 3, 20, False), ('reload', 4, 7, False), ('roll', 6, 20, False),
    ('hit', 2, 9, False), ('death', 5, 8, False), ('melee', 4, 18, False),
    ('heavy', 5, 14, False), ('interact', 3, 10, False), ('water', 3, 7, False),
    ('use', 3, 7, False), ('celebrate', 4, 8, True),
]
ANIM_INDEX = {}
_o = 0
for _n, _c, _f, _l in ANIMS:
    ANIM_INDEX[_n] = (_o, _c, _f, _l)
    _o += _c
FRAMES_PER_DIR = _o


def _gun_arms(p, d, kick=0):
    if d == 'side':
        p['armR'] = (4 - kick, -4, 1)
        p['armL'] = (5 - kick, -4, 0)
        p['armL_front_side'] = False
    elif d == 'down':
        p['armR'] = (-3, -3 - (1 if kick else 0), 1)
        p['armL'] = (3, -3 - (1 if kick else 0), 1)
    else:
        p['armR'] = (-2, -4, 0)
        p['armL'] = (2, -4, 0)
        p['armL_front'] = False
        p['armR_front'] = False


def _walk(p, i, d, armed):
    if d == 'side':
        rf = [4, 2, 0, -2, -4, -2, 0, 2][i]
        lf = -rf
        rl = [0, 0, 0, 0, 0, 1, 2, 1][i]
        ll = [0, 1, 2, 1, 0, 0, 0, 0][i]
        p['legR'] = (rf, rl, 1 if rl else 0)
        p['legL'] = (lf, ll, 1 if ll else 0)
        p['bob'] = [1, 0, 0, 0, 1, 0, 0, 0][i]
        if not armed:
            sw = [-3, -2, 0, 2, 3, 2, 0, -2][i]
            p['armR'] = (sw, -1 if abs(sw) == 3 else 0, 0)
            p['armL'] = (-sw, -1 if abs(sw) == 3 else 0, 0)
    else:
        ll = [0, 2, 3, 2, 0, 0, 0, 0][i]
        rl = [0, 0, 0, 0, 0, 2, 3, 2][i]
        p['legL'] = (0, ll, 0)
        p['legR'] = (0, rl, 0)
        p['bob'] = [1, 0, 0, 0, 1, 0, 0, 0][i]
        if not armed:
            a = [0, 0, -1, 0, 0, 1, 1, 1][i]
            p['armL'] = (0, -2 if rl else (1 if ll == 3 else 0), 0)
            p['armR'] = (0, -2 if ll else (1 if rl == 3 else 0), 0)


def _run(p, i, d, armed):
    if d == 'side':
        rf = [5, 1, -4, -4, 0, 4][i]
        lf = [-4, 0, 4, 5, 1, -4][i]
        rl = [0, 0, 1, 2, 3, 2][i]
        ll = [2, 3, 2, 0, 0, 1][i]
        p['legR'] = (rf, rl, 2 if rl >= 2 else 0)
        p['legL'] = (lf, ll, 2 if ll >= 2 else 0)
        p['bob'] = [0, 1, -1, 0, 1, -1][i]
        p['lean'] = 1
        if not armed:
            sw = [-4, -1, 3, 4, 1, -3][i]
            p['armR'] = (sw, -3, 2)
            p['armL'] = (-sw, -3, 2)
    else:
        ll = [3, 2, 0, 0, 0, 2][i]
        rl = [0, 0, 2, 3, 2, 0][i]
        p['legL'] = (0, ll, 0)
        p['legR'] = (0, rl, 0)
        p['bob'] = [0, 1, -1, 0, 1, -1][i]
        if not armed:
            p['armL'] = (-1, -3 if rl else -1, 1)
            p['armR'] = (1, -3 if ll else -1, 1)


def pose(anim, i, d):
    """Returns (pose, post) where post may hold 'rot' (quarter turns) and
    'shift' (dx, dy) applied to the finished frame."""
    p = default_pose()
    post = {}
    if anim == 'idle':
        p['bob'] = [0, 0, 1, 1][i]
        p['blink'] = i == 3
        if d != 'side':
            p['armL'] = (0, [0, 0, 0, 0][i], 0)
    elif anim == 'walk':
        _walk(p, i, d, False)
    elif anim == 'run':
        _run(p, i, d, False)
    elif anim == 'idle_gun':
        p['bob'] = [0, 0, 1, 1][i]
        p['blink'] = i == 3
        _gun_arms(p, d)
    elif anim == 'walk_gun':
        _walk(p, i, d, True)
        _gun_arms(p, d)
    elif anim == 'run_gun':
        _run(p, i, d, True)
        _gun_arms(p, d)
    elif anim == 'shoot':
        k = [2, 1, 0][i]
        _gun_arms(p, d, kick=k)
        if d == 'side':
            p['lean'] = -1 if i == 0 else 0
            p['head_dx'] = -1 if i == 0 else 0
        else:
            p['bob'] = 1 if i == 0 else 0
    elif anim == 'reload':
        _gun_arms(p, d)
        if d == 'side':
            p['armR'] = (4, [-3, -2, -2, -4][i], 1)
            p['armL'] = ([3, 0, 2, 5][i], [-2, 1, -2, -4][i], 0)
            p['head_dy'] = [0, 1, 1, 0][i]
        elif d == 'down':
            p['armR'] = (-3, [-2, -2, -2, -3][i], 1)
            p['armL'] = ([2, 0, 2, 3][i], [-1, 1, -2, -3][i], 1)
            p['head_dy'] = [0, 1, 1, 0][i]
        else:
            p['head_dy'] = [0, 1, 1, 0][i]
    elif anim == 'roll':
        if i == 0:
            p['squash'] = 3
            p['head_dy'] = 1
            p['legL'] = (0, 0, 1)
            p['legR'] = (2 if d == 'side' else 0, 0, 2)
            p['armL'] = (0, -2, 1)
            p['armR'] = (1, -2, 1)
        elif i == 5:
            p['squash'] = 2
            p['armL'] = (0, -1, 1)
            p['armR'] = (0, -1, 1)
        else:
            p['squash'] = 6
            p['head_dy'] = 3
            p['head_dx'] = 1 if d == 'side' else 0
            p['legL'] = (1 if d == 'side' else 0, 3, 2)
            p['legR'] = (2 if d == 'side' else 0, 4, 3)
            p['armL'] = (2 if d == 'side' else 1, -4, 2)
            p['armR'] = (2 if d == 'side' else -1, -4, 2)
            post['rot'] = [0, 3, 2, 1][i - 1]
    elif anim == 'hit':
        p['head_dx'] = -1 if d == 'side' else 0
        p['lean'] = -1
        p['bob'] = 1 if i == 0 else 0
        p['armL'] = (-1, -2 if i == 0 else -1, 1)
        p['armR'] = (-1 if d == 'side' else 1, -2 if i == 0 else -1, 1)
        if d != 'side' and i == 0:
            p['head_dy'] = 1
    elif anim == 'death':
        if i == 0:
            p['head_dx'] = -1 if d == 'side' else 0
            p['lean'] = -1
            p['armL'] = (-2, -3, 1)
            p['armR'] = (-2 if d == 'side' else 2, -3, 1)
        elif i == 1:
            p['squash'] = 4
            p['head_dy'] = 2
            p['legL'] = (0, 0, 2)
            p['legR'] = (1 if d == 'side' else 0, 0, 2)
            p['armL'] = (0, 1, 0)
            p['armR'] = (0, 1, 0)
        else:
            p['armL'] = (-1, -1 if i == 2 else 0, 0)
            p['armR'] = (1, -2 if i == 2 else 0, 0)
            p['blink'] = True
            post['rot'] = 1
            post['shift'] = (0, [0, 0, 7, 9, 9][i])
            if i == 4:
                p['legR'] = (1 if d == 'side' else 0, 0, 0)
    elif anim == 'melee':
        if d == 'side':
            p['armR'] = [(-3, -14, 2), (3, -15, 1), (6, -6, 0), (4, -1, 0)][i]
            p['armL'] = [(2, -2, 0), (-1, -1, 0), (-3, 0, 0), (-1, 0, 0)][i]
            p['lean'] = [-1, 0, 1, 1][i]
            p['legR'] = [(0, 0, 0), (1, 0, 0), (3, 0, 1), (2, 0, 0)][i]
            p['legL'] = [(0, 0, 0), (-1, 0, 0), (-2, 0, 0), (-1, 0, 0)][i]
            p['bob'] = [0, 0, 1, 0][i]
        else:
            p['armR'] = [(2, -15, 2), (0, -16, 1), (-5, -5, 0), (-3, 0, 0)][i]
            p['armL'] = [(0, -1, 0), (0, -1, 0), (0, 0, 0), (0, 0, 0)][i]
            p['bob'] = [0, -1, 1, 0][i]
            p['legR'] = [(0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0)][i]
    elif anim == 'heavy':
        if d == 'side':
            p['armR'] = [(-2, -16, 1), (-3, -18, 1), (5, -10, 0), (6, -2, 0), (3, 0, 0)][i]
            p['armL'] = [(-1, -16, 1), (-2, -18, 1), (6, -9, 0), (7, -2, 0), (3, 0, 0)][i]
            p['armL_front_side'] = True
            p['lean'] = [-1, -1, 1, 2, 1][i]
            p['squash'] = [0, 0, 1, 2, 1][i]
            p['bob'] = [0, -1, 0, 0, 0][i]
            p['legR'] = [(0, 0, 0), (0, 0, 0), (3, 0, 1), (3, 0, 1), (1, 0, 0)][i]
            p['legL'] = [(0, 0, 0), (0, 0, 0), (-2, 0, 0), (-2, 0, 0), (-1, 0, 0)][i]
        else:
            p['armR'] = [(-1, -17, 1), (-2, -19, 1), (-3, -8, 0), (-3, -2, 0), (-1, 0, 0)][i]
            p['armL'] = [(1, -17, 1), (2, -19, 1), (3, -8, 0), (3, -2, 0), (1, 0, 0)][i]
            p['squash'] = [0, 0, 1, 2, 1][i]
            p['bob'] = [0, -1, 0, 0, 0][i]
    elif anim == 'interact':
        k = [1, 2, 1][i]
        if d == 'side':
            p['armR'] = (2 + 2 * k, -3 - 2 * k, 0)
            p['lean'] = 1 if k == 2 else 0
        else:
            p['armR'] = (-1 * k, -3 - 2 * k, 1)
            p['bob'] = 1 if k == 2 else 0
    elif anim == 'water':
        k = [0, 1, 0][i]
        if d == 'side':
            p['armR'] = (4, -3 + k, 0)
            p['armL'] = (5, -3 + k, 0)
            p['lean'] = 1
            p['squash'] = k
        else:
            p['armR'] = (-3, -3 + k, 1)
            p['armL'] = (3, -3 + k, 1)
            p['squash'] = k
    elif anim == 'use':
        k = [1, 2, 1][i]
        if d == 'side':
            p['armR'] = (2 + k, -8 - 2 * k, 2)
        else:
            p['armR'] = (-2 - k, -8 - 2 * k, 2)
        p['head_dy'] = -1 if k == 2 else 0
        p['blink'] = k == 2
    elif anim == 'celebrate':
        k = [0, 1, 2, 1][i]
        p['armL'] = (-1 - (k > 0), -17 - k, 0)
        p['armR'] = (1 + (k > 0), -17 - k, 0)
        lift = [0, 2, 3, 1][i]
        post['shift'] = (0, -lift)
        if d == 'side':
            p['armL'] = (-2, -17 - k, 0)
            p['armR'] = (2, -17 - k, 0)
            p['armL_front_side'] = True
        p['blink'] = i == 2
    return p, post


def hand_anchor(anim, i, d):
    """Where a held weapon's grip sits for this frame, in frame pixels."""
    p, post = pose(anim, i, d)
    by = int(p['bob']) + int(p['squash'])
    if d == 'side':
        hx, hy, _ = p['armR']
        return (CX + int(p['lean']) + hx, 26 + by + 8 + hy)
    if d == 'down':
        return (CX, 32 + by)
    return (CX, 29 + by)
