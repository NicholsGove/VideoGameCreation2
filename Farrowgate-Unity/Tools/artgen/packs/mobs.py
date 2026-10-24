"""Mobs: the rank and file past the Windbreak, and the mini-bosses who lead them.

Every sheet faces right (the game mirrors it) and has the animations
Enemy.cs asks for: idle, walk, attack, hit, death, and for some windup and
charge. Each creature has a silhouette no other has; a mini-boss is the same
creature grown, armed and dressed for it (its own sheet, `<name>_mini`), never
a recolour.

  humanoids   wretch (graft wretch)        hunched, one arm a grafted branch of claws
              mender (hedgemender)         a robed husk under a cowl of hedge, a budding staff
              raider (yard scrapper)       welder's mask, plate on one shoulder, a cleaver
              gunner (yard gunner)         a hooded raider with a rifle at the hip
              brute (bale brute)           twice the width, bale-wire armour, a rail sledge
              watcher (longwatch)          a long coat, a wide hat, a scoped rifle
              warden (stone warden)        a construct of dressed stone behind a tower shield
              caster (gatecaller)          a hooded copy with rift light for hands
  creatures   rook (carrion rook)          a crow too big and too many-eyed
              bat (gloom bat)              membrane wings, teal eyes
              bloater (bloat husk)         a husk swollen tight with gas and glowing pustules
              turret (rivet turret)        a box of rivets on a tripod, a short barrel
              lurker (pale lurker)         long-limbed, low, eyeless; it is mostly not there
              flicker                      a figure of teal shards that never quite line up
              broodkeeper                  a spider with an egg sac on its back

  minis       rook_mini (The Rook King), bloater_mini (Grandmother Bloat), wretch_mini (The Pruner),
              mender_mini (Hedgemother), brute_mini (Foreman Kettle), watcher_mini (Deadeye Mag),
              broodkeeper_mini (The Broodkeeper Queen), lurker_mini (Nobody),
              warden_mini (The Last Warden), caster_mini (Gatecaller Prime)
"""
import math, random
from core import *
from enemies import ghost, limb, limb_px
from boss import box, weather, rivets, wheel

TAU = math.tau


def pal(**kw):
    m = {}
    names = dict(SKIN=SKIN, TOP=TOP, PANTS=PANTS, SHOES=SHOES, ACCENT=ACCENT, LEATHER=LEATHER, DARK=DARK, STEEL=STEEL,
                 BRASS=BRASS, STRAW=STRAW, RED=RED, GREEN=GREEN, BLUE=BLUE, KHAKI=KHAKI, OLIVE=OLIVE, BURLAP=BURLAP, RUST=RUST,
                 BONE=BONE, PORTAL=PORTAL, EMBER=EMBER, VOID=VOID, WOOD=WOOD, STONE=STONE, LINEN=LINEN, DENIM=DENIM, HAIR=HAIR)
    for k, v in kw.items():
        m[names[k]] = v
    return build_palette(m)


# =============================================================== a humanoid rig

class Pose:
    def __init__(self):
        self.lean = 3            # shoulders ahead of the hips
        self.step = 0            # stride
        self.lift_f = self.lift_b = 0
        self.bob = 0
        self.head_dy = 0
        self.arm_f = 0.0         # front arm swing: + forward/up, - back
        self.arm_b = 0.0
        self.fall = 0            # dying: how far the body has gone over
        self.crouch = 0          # knees bent (leaper wind-up)
        self.raise_ = 0.0        # weapon raised overhead (0..1)


def humanoid_pose(anim, i, kind=''):
    p = Pose()
    if anim == 'idle':
        p.bob = [0, 1, 1, 0][i % 4]
        p.head_dy = p.bob
        p.arm_f = [0, 0.1, 0.1, 0][i % 4]
    elif anim == 'walk':
        ph = i / 6.0 * TAU
        p.step = int(round(math.sin(ph) * 4))
        p.lift_f = max(0, int(round(math.cos(ph) * 2)))
        p.lift_b = max(0, int(round(-math.cos(ph) * 2)))
        p.bob = [0, 1, 0, 0, 1, 0][i % 6]
        p.head_dy = p.bob
        p.arm_f = math.sin(ph) * 0.5
        p.arm_b = -math.sin(ph) * 0.5
    elif anim == 'attack':
        p.lean = [2, 1, 6, 5][i]
        p.arm_f = [-0.8, -1.2, 1.2, 0.8][i]
        p.raise_ = [0.6, 1.0, 0.0, 0.0][i]
    elif anim == 'windup':
        p.lean = [1, 0][i]
        p.crouch = [2, 3][i]
        p.raise_ = [0.8, 1.0][i]
        p.arm_f = -1.0
    elif anim == 'charge':
        p.lean = 7
        p.step = [3, -3, 3, -3][i]
        p.crouch = 0 if kind != 'leap' else [1, -2, -3, -1][i]
        p.arm_f = 1.0
        p.arm_b = -0.8
    elif anim == 'hit':
        p.lean = 0
        p.head_dy = -1
        p.arm_f = -0.6
    elif anim == 'death':
        p.lean = [1, 6, 11, 13][i]
        p.fall = [0, 5, 12, 16][i]
        p.arm_f = [-0.5, 0.4, 0.9, 1.0][i]
        p.crouch = [0, 2, 4, 5][i]
    return p


def humanoid(fw, fh, anim, i, spec):
    """Draws a figure from parts. spec keys:
        ox          x of the ground point
        height      hip height above the ground (12 is a husk)
        torso       torso length (11), width (7)
        leg_w       3
        head(buf, hx, hy, p, anim, i)          the head, hx/hy its top left
        torso_fx(buf, hip, sh, p)               decoration over the torso
        weapon(buf, hand, p, anim, i)           in the front hand
        back(buf, hip, sh, p)                   behind everything (a pack, a boiler, a cape)
        offhand(buf, hand, p)                   the far hand's thing (a shield)
        legs: TOP-coloured robe if 'robe' True"""
    b = Buf(fw, fh)
    ground = fh - 4
    p = humanoid_pose(anim, i, spec.get('kind', ''))
    ox = spec['ox']
    height = spec.get('height', 12)
    tl, tw = spec.get('torso', (11, 7))
    hip = [ox - 1, ground - height + p.bob + p.crouch]
    sh = [hip[0] + p.lean, hip[1] - tl + p.fall]
    if sh[1] > ground - 3:
        sh[1] = ground - 3
    lw = spec.get('leg_w', 3)
    if 'back' in spec:
        spec['back'](b, hip, sh, p)
    # far leg and far arm, darker
    far = Buf(fw, fh)
    bf = [hip[0] - 3 - p.step, ground - p.lift_b]
    if not spec.get('robe'):
        limb(far, [(hip[0] - 1, hip[1]), (hip[0] - 1 - p.step * 0.4 + p.crouch * 0.5, (hip[1] + ground) / 2 + 1), bf], lw, PANTS, dark=1)
        far.rect(bf[0] - 1, bf[1], bf[0] + 2, bf[1] + 1, SHOES, 2)
    fa = (sh[0] - 1 - p.arm_b * 3, sh[1] + 9 - abs(p.arm_b) * 2)
    limb(far, [(sh[0] - 1, sh[1] + 1), (sh[0] - 1 - p.arm_b * 1.5, sh[1] + 5), fa], spec.get('arm_w', 2), spec.get('arm_ramp', TOP), dark=1)
    far.outline()
    b.blit(far)
    if 'offhand' in spec:
        spec['offhand'](b, (int(round(fa[0])), int(round(fa[1]))), p, anim, i)
    # near leg
    if not spec.get('robe'):
        leg = Buf(fw, fh)
        ff = [hip[0] + 2 + p.step, ground - p.lift_f]
        limb(leg, [(hip[0] + 1, hip[1]), (hip[0] + 3 + p.step * 0.5 + p.crouch * 0.6, (hip[1] + ground) / 2), ff], lw, PANTS)
        leg.rect(ff[0] - 1, ff[1], ff[0] + 3, ff[1] + 1, SHOES, 3)
        leg.px(ff[0] + 3, ff[1], SHOES, 4)
        leg.outline()
        b.blit(leg)
    # torso
    tor = Buf(fw, fh)
    pts = [(hip[0], hip[1]), ((hip[0] + sh[0]) / 2 - 1, (hip[1] + sh[1]) / 2), (sh[0], sh[1])]
    for (x, y, t, u) in limb_px(pts, tw):
        s = [4, 4, 3, 3, 3, 2, 2, 2, 2, 2][min(u, 9)]
        tor.px(x, y, TOP, s)
    if spec.get('robe'):
        # a robe to the ground, swaying with the stride
        for y in range(hip[1], ground + 1):
            t = (y - hip[1]) / max(1, ground - hip[1])
            half = int(tw / 2 + 1 + t * 3)
            sway = int(round(p.step * 0.5 * t))
            for x in range(hip[0] - half + sway, hip[0] + half + 1 + sway):
                s = 3 if x < hip[0] + sway else 2
                if x == hip[0] - half + sway:
                    s = 4
                if y == ground and (x % 2 == 0):
                    s = 1
                tor.px(x, y, TOP, s)
    if 'torso_fx' in spec:
        spec['torso_fx'](tor, hip, sh, p)
    tor.outline()
    b.blit(tor)
    # head
    hd = Buf(fw, fh)
    hx, hy = sh[0] - 4, sh[1] - spec.get('neck', 10) + p.head_dy
    spec['head'](hd, hx, hy, p, anim, i)
    hd.outline()
    b.blit(hd)
    # near arm and what it holds
    arm = Buf(fw, fh)
    reach = p.arm_f
    hand = (sh[0] + 3 + reach * 4, sh[1] + 9 - max(0.0, reach) * 5 - p.raise_ * 12)
    elbow = (sh[0] + 2 + reach * 2, sh[1] + 5 - p.raise_ * 6)
    limb(arm, [(sh[0] + 1, sh[1] + 1), elbow, hand], spec.get('arm_w', 2), spec.get('arm_ramp', TOP))
    hx2, hy2 = int(round(hand[0])), int(round(hand[1]))
    arm.rect(hx2, hy2, hx2 + 1, hy2 + 1, spec.get('hand_ramp', SKIN), 3)
    arm.outline()
    if 'weapon' in spec:
        wb = Buf(fw, fh)
        spec['weapon'](wb, (hx2, hy2), p, anim, i)
        wb.outline()
        if spec.get('weapon_behind'):
            b.blit(wb)
            b.blit(arm)
        else:
            b.blit(arm)
            b.blit(wb)
    else:
        b.blit(arm)
    if 'front' in spec:
        spec['front'](b, hip, sh, p, anim, i)
    return b, ground


ANIMS_HUMAN = [('idle', 4, 4, True), ('walk', 6, 9, True), ('attack', 4, 10, False), ('hit', 1, 6, False), ('death', 4, 8, False)]
ANIMS_HUMAN_W = [('idle', 4, 4, True), ('walk', 6, 9, True), ('windup', 2, 5, True), ('attack', 4, 10, False), ('charge', 4, 12, True),
                 ('hit', 1, 6, False), ('death', 4, 8, False)]


# ---------------------------------------------------------------- heads

def head_husk(b, hx, hy, p, anim, i, hood=None, eyes=PORTAL):
    b.ellipse(hx + 5, hy + 5, 4.5, 5, SKIN, 3)
    b.ellipse(hx + 4, hy + 3, 2.5, 2.5, SKIN, 4)
    b.rect(hx + 6, hy + 4, hx + 7, hy + 5, INK, 0)
    b.px(hx + 7, hy + 4, eyes, 5)
    b.rect(hx + 5, hy + 8, hx + 8, hy + 9, SKIN, 2)
    b.px(hx + 6, hy + 8, INK, 1)
    if anim == 'death' and i >= 2:
        b.px(hx + 7, hy + 4, INK, 0)


def head_hood(b, hx, hy, p, anim, i, ramp=TOP, face=None, glow=None):
    """A deep hood, peaked at the back, the face in shadow."""
    b.ellipse(hx + 5, hy + 5, 5.5, 5.5, ramp, 3)
    for k in range(4):
        b.px(hx - 1 - k // 2, hy + 1 + k, ramp, 3)       # the peak hangs back
    b.ellipse(hx + 4, hy + 2, 3, 2, ramp, 4)
    b.rect(hx + 5, hy + 4, hx + 9, hy + 9, INK, 1)       # the face opening
    b.px(hx + 9, hy + 4, ramp, 2)
    if face:
        face(b, hx, hy)
    if glow:
        b.px(hx + 7, hy + 6, glow, 5)
        b.px(hx + 8, hy + 6, glow, 4)


# =============================================================== the graft wretch

def wretch_frame(anim, i, mini=False):
    pw = PAL_WRETCH_MINI if mini else PAL_WRETCH

    def head(b, hx, hy, p, anim, i):
        if mini:
            # The Pruner: a burlap hood stitched shut, two holes, a cut-off branch for a crest
            b.ellipse(hx + 5, hy + 5, 5.5, 6, BURLAP, 3)
            b.ellipse(hx + 4, hy + 2, 3, 2, BURLAP, 4)
            for y in range(hy + 1, hy + 10, 2):
                b.px(hx + 2, y, LEATHER, 2)
            b.rect(hx + 6, hy + 4, hx + 7, hy + 5, INK, 0)
            b.px(hx + 7, hy + 4, EMBER, 5)
            limb(b, [(hx + 4, hy), (hx + 3, hy - 4), (hx + 5, hy - 7)], 2, WOOD)
            b.px(hx + 5, hy - 7, GREEN, 4)
        else:
            head_husk(b, hx, hy, p, anim, i)
            # bark has grown over one side of the skull
            for (x, y) in ((hx + 1, hy + 2), (hx + 1, hy + 3), (hx + 2, hy + 1), (hx + 1, hy + 4), (hx + 2, hy + 5)):
                b.px(x, y, WOOD, 3)
            b.px(hx + 2, hy + 2, GREEN, 4)

    def torso_fx(b, hip, sh, p):
        # ribs show through a split, bark creeping from the shoulder
        for k in range(3):
            b.px(sh[0] - 1 + k, sh[1] + 4 + k, BONE, 3)
        for k in range(5):
            b.px(sh[0] - 3, sh[1] + k, WOOD, 3 if k % 2 else 2)
        if mini:
            # a pruner's leather apron
            for y in range(sh[1] + 5, hip[1] + 5):
                for x in range(hip[0] - 2, hip[0] + 4):
                    b.px(x, y, LEATHER, 3 if x > hip[0] else 2)

    def weapon(b, hand, p, anim, i):
        x, y = hand
        if mini:
            # garden shears, open on the wind-up, shut on the strike
            open_ = 0.6 if anim in ('windup', 'idle', 'walk') else 0.1
            for side in (-1, 1):
                a = -0.4 + side * open_
                ex, ey = x + math.cos(a) * 12, y + math.sin(a) * 12
                b.line(x, y, ex, ey, STEEL, 4 if side < 0 else 3, width=2)
            b.rect(x - 2, y - 1, x, y + 1, WOOD, 3)
        else:
            # the grafted arm: three hooked twig claws
            for k, a in enumerate((-0.6, -0.1, 0.4)):
                ex, ey = x + math.cos(a) * 6, y + math.sin(a) * 6
                b.line(x, y, ex, ey, WOOD, 3)
                b.px(ex + 1, ey + 1, WOOD, 4)
            b.px(x + 2, y - 2, GREEN, 4)

    spec = dict(ox=17, height=11, torso=(10, 7), head=head, torso_fx=torso_fx, weapon=weapon, kind='leap',
                arm_ramp=SKIN, neck=9)
    fw, fh = (44, 46) if mini else (40, 42)
    if mini:
        spec.update(ox=19, height=13, torso=(12, 8))
    b, _ = humanoid(fw, fh, anim, i, spec)
    return ghost(b.image(pw), -2, -1, 0.26)


PAL_WRETCH = pal(SKIN='#a3ae8a', TOP='#6f5e48', PANTS='#4f4a42', SHOES='#3e3830', WOOD='#6e5236', GREEN='#6b8a3a', PORTAL='#4fc7b4')
PAL_WRETCH_MINI = pal(SKIN='#a3ae8a', TOP='#5e4a36', PANTS='#3e3a34', SHOES='#2e2a26', WOOD='#6e5236', BURLAP='#9a7f56',
                      LEATHER='#6a4428', STEEL='#a8b0b8', GREEN='#6b8a3a', EMBER='#f08a2a')


# =============================================================== the hedgemender

def mender_frame(anim, i, mini=False):
    pw = PAL_MENDER_MINI if mini else PAL_MENDER

    def head(b, hx, hy, p, anim, i):
        head_hood(b, hx, hy, p, anim, i, ramp=GREEN, glow=STRAW)
        # leaves stuck through the cowl
        for (dx, dy) in ((-1, 0), (2, -2), (6, -2), (9, 0), (-2, 4)):
            b.px(hx + dx, hy + dy, GREEN, 5)
            b.px(hx + dx + 1, hy + dy, GREEN, 4)
        if mini:
            # Hedgemother's wreath of white blossoms
            for k in range(7):
                a = math.pi + k / 6 * math.pi
                bx, by = hx + 5 + math.cos(a) * 7, hy + 4 + math.sin(a) * 5
                b.px(bx, by, LINEN, 5)
                b.px(bx + 1, by, RED, 4)

    def weapon(b, hand, p, anim, i):
        # a staff of living wood, a bud at the top that opens when it mends
        x, y = hand
        top = y - 16
        b.line(x, y + 8, x + 1, top, WOOD, 3, width=1)
        b.line(x + 1, y + 8, x + 2, top, WOOD, 2, width=1)
        open_ = anim == 'attack'
        r = 3 if open_ else 2
        b.ellipse(x + 1, top - 1, r, r, GREEN if not open_ else LINEN, 4)
        b.px(x + 1, top - 1, STRAW, 5)
        if mini:
            for k in range(3):
                b.px(x - 2 + k * 2, top - 4 - (k % 2), RED, 4)

    def torso_fx(b, hip, sh, p):
        # a belt of cuttings
        for x in range(hip[0] - 3, hip[0] + 4):
            b.px(x, hip[1] - 1, LEATHER, 3)
        b.px(hip[0] + 2, hip[1], GREEN, 4)
        b.px(hip[0] - 1, hip[1] + 1, GREEN, 3)

    spec = dict(ox=17, height=12, torso=(11, 8), head=head, weapon=weapon, torso_fx=torso_fx, robe=True,
                arm_ramp=TOP, weapon_behind=True)
    fw, fh = (44, 50) if mini else (40, 44)
    if mini:
        spec.update(ox=20, height=14, torso=(13, 9))
    b, _ = humanoid(fw, fh, anim, i, spec)
    if mini and anim != 'death':
        # vines trailing from the hem
        for k in range(4):
            x = 12 + k * 6
            b.px(x, fh - 4, GREEN, 3)
            b.px(x + 1, fh - 5, GREEN, 4)
    return ghost(b.image(pw), -2, -1, 0.26)


PAL_MENDER = pal(SKIN='#a3ae8a', TOP='#5e6e46', GREEN='#5d8a3c', WOOD='#7a5a3e', STRAW='#e8d070', LEATHER='#6a4c34', LINEN='#e6e0c8')
PAL_MENDER_MINI = pal(SKIN='#a3ae8a', TOP='#4c5e3c', GREEN='#5d8a3c', WOOD='#7a5a3e', STRAW='#f0d870', LEATHER='#6a4c34', LINEN='#f2ece0', RED='#d0607a')


# =============================================================== the yard raiders

def raider_head(b, hx, hy, p, anim, i):
    # a welder's mask, flipped down, a slot of dark glass
    b.ellipse(hx + 5, hy + 5, 4.5, 5, SKIN, 3)
    b.rect(hx + 3, hy + 1, hx + 10, hy + 9, STEEL, 3)
    b.hline(hx + 3, hx + 10, hy + 1, STEEL, 5)
    b.vline(hx + 10, hy + 2, hy + 9, STEEL, 2)
    b.rect(hx + 6, hy + 4, hx + 9, hy + 5, DARK, 1)
    b.px(hx + 8, hy + 4, EMBER, 4)
    rivets(b, hx + 4, hx + 10, hy + 7, 3)
    b.rect(hx + 1, hy + 3, hx + 2, hy + 6, HAIR, 2)


def raider_frame(anim, i):
    def torso_fx(b, hip, sh, p):
        # a shoulder plate cut from a car door, a bandolier
        box(b, sh[0] - 3, sh[1] - 1, sh[0] + 2, sh[1] + 3, RUST, 3)
        b.px(sh[0] - 2, sh[1], RUST, 5)
        for k in range(6):
            b.px(hip[0] - 2 + k, sh[1] + 2 + k, LEATHER, 2)
            if k % 2 == 0:
                b.px(hip[0] - 2 + k, sh[1] + 1 + k, BRASS, 4)

    def weapon(b, hand, p, anim, i):
        # a cleaver made from a leaf spring
        x, y = hand
        a = -1.2 + (0 if anim != 'attack' else [0.0, -0.4, 1.6, 1.2][i])
        tip = (x + math.cos(a) * 11, y + math.sin(a) * 11)
        b.line(x, y, tip[0], tip[1], STEEL, 3, width=2)
        b.line(x + 1, y, tip[0] + 1, tip[1], STEEL, 5)
        b.px(x, y + 1, LEATHER, 3)

    b, _ = humanoid(40, 42, anim, i, dict(ox=17, height=12, torso=(11, 7), head=raider_head, torso_fx=torso_fx, weapon=weapon))
    return b.image(PAL_RAIDER)


def gunner_frame(anim, i):
    def head(b, hx, hy, p, anim, i):
        head_hood(b, hx, hy, p, anim, i, ramp=OLIVE)
        b.rect(hx + 5, hy + 6, hx + 9, hy + 8, RED, 3)          # a bandana over the mouth
        b.px(hx + 7, hy + 4, STEEL, 5)
        b.px(hx + 8, hy + 4, STEEL, 4)

    def torso_fx(b, hip, sh, p):
        for k in range(3):
            box(b, hip[0] - 3 + k * 3, hip[1] - 4, hip[0] - 2 + k * 3, hip[1] - 2, KHAKI, 3)

    def weapon(b, hand, p, anim, i):
        # a stubby rifle held at the hip; the muzzle flashes on the attack
        x, y = hand
        y -= 2
        b.rect(x - 4, y, x + 9, y + 1, DARK, 3)
        b.hline(x - 4, x + 9, y, DARK, 4)
        b.rect(x + 1, y + 2, x + 2, y + 4, DARK, 2)
        b.rect(x - 6, y + 1, x - 4, y + 2, WOOD, 3)
        if anim == 'attack' and i in (1, 2):
            b.px(x + 10, y, EMBER, 5)
            b.px(x + 11, y, STRAW, 5)
            b.px(x + 11, y + 1, EMBER, 4)

    pose_arm = dict(ox=17, height=12, torso=(11, 7), head=head, torso_fx=torso_fx, weapon=weapon)
    b, _ = humanoid(40, 42, anim, i, pose_arm)
    return b.image(PAL_GUNNER)


PAL_RAIDER = pal(SKIN='#c58c5f', TOP='#5a5048', PANTS='#3e4652', SHOES='#2e2a26', STEEL='#8f97a3', RUST='#9a4a2a', LEATHER='#6a4428',
                 BRASS='#d6a53a', EMBER='#f08a2a', HAIR='#3d2a1e', DARK='#2f2a34')
PAL_GUNNER = pal(SKIN='#a86e48', TOP='#4a4a3a', PANTS='#3a3e46', SHOES='#2e2a26', OLIVE='#5e6440', RED='#a8443a', STEEL='#8f97a3',
                 KHAKI='#9c8a62', DARK='#2f2a34', WOOD='#7a5a3e', EMBER='#f08a2a', STRAW='#f0d070')


# =============================================================== the bale brute

def brute_frame(anim, i, mini=False):
    pw = PAL_BRUTE_MINI if mini else PAL_BRUTE

    def head(b, hx, hy, p, anim, i):
        b.ellipse(hx + 5, hy + 6, 5, 5, SKIN, 3)
        b.ellipse(hx + 4, hy + 4, 3, 2.5, SKIN, 4)
        b.rect(hx + 7, hy + 5, hx + 8, hy + 6, INK, 0)
        b.px(hx + 8, hy + 5, EMBER, 4)
        b.rect(hx + 5, hy + 9, hx + 9, hy + 10, SKIN, 2)
        if mini:
            # Foreman Kettle's hard hat, with a lamp
            b.rect(hx, hy, hx + 10, hy + 3, BRASS, 3)
            b.hline(hx, hx + 10, hy, BRASS, 5)
            b.hline(hx - 1, hx + 12, hy + 3, BRASS, 2)
            b.rect(hx + 9, hy + 1, hx + 11, hy + 2, LINEN, 5)
        else:
            # a sack hood, wire-tied
            b.ellipse(hx + 4, hy + 3, 4.5, 3.5, BURLAP, 3)
            b.hline(hx, hx + 8, hy + 5, STEEL, 2)

    def torso_fx(b, hip, sh, p):
        # baling wire round and round, hay sticking out, a plate over the gut
        for y in range(sh[1] + 2, hip[1], 3):
            for x in range(sh[0] - 5, sh[0] + 5):
                if b.filled(x, y):
                    b.px(x, y, STEEL, 2 if x % 2 else 3)
        box(b, hip[0] - 3, hip[1] - 7, hip[0] + 3, hip[1] - 2, RUST, 3)
        for k in range(4):
            b.px(sh[0] - 6 + k * 3, sh[1] + 1 - k % 2, STRAW, 4)

    def weapon(b, hand, p, anim, i):
        # a rail sledge: a length of rail on a post
        x, y = hand
        a = -1.6 + p.raise_ * -1.0 + (1.8 if anim == 'attack' and i >= 2 else 0)
        hx_, hy_ = x + math.cos(a) * 15, y + math.sin(a) * 15
        b.line(x, y + 3, hx_, hy_, WOOD, 3, width=2)
        perp = (-math.sin(a), math.cos(a))
        for k in (-4, -3, -2, 2, 3, 4):
            b.px(hx_ + perp[0] * k, hy_ + perp[1] * k, STEEL, 3 if k < 0 else 2)
            b.px(hx_ + perp[0] * k + math.cos(a), hy_ + perp[1] * k + math.sin(a), STEEL, 4)

    def back(b, hip, sh, p):
        if not mini:
            return
        # Kettle's boiler on his back, a safety valve and a puff of steam
        k = Buf(b.w, b.h)
        box(k, sh[0] - 12, sh[1] - 4, sh[0] - 3, sh[1] + 10, RUST, 3)
        k.hline(sh[0] - 12, sh[0] - 3, sh[1] + 2, BRASS, 4)
        k.rect(sh[0] - 9, sh[1] - 8, sh[0] - 7, sh[1] - 4, STEEL, 3)
        weather(k, sh[0] - 12, sh[1] - 4, sh[0] - 3, sh[1] + 10, RUST, 3)
        k.outline()
        b.blit(k)

    fw, fh = (60, 62) if mini else (56, 56)
    spec = dict(ox=27 if not mini else 29, height=17, torso=(15, 12), leg_w=5, arm_w=4, head=head, torso_fx=torso_fx, weapon=weapon,
                back=back, neck=12, arm_ramp=SKIN)
    if mini:
        spec.update(height=19, torso=(16, 13))
    b, _ = humanoid(fw, fh, anim, i, spec)
    img = b.image(pw)
    return img


PAL_BRUTE = pal(SKIN='#b58a6a', TOP='#7a6a4a', PANTS='#4a4038', SHOES='#2e2a26', BURLAP='#a8875a', STEEL='#9aa2ac', RUST='#9a4a2a',
                STRAW='#d9b45a', WOOD='#6b5846', EMBER='#f08a2a', LINEN='#fff0c0')
PAL_BRUTE_MINI = pal(SKIN='#b58a6a', TOP='#5a4a3a', PANTS='#3a3430', SHOES='#2e2a26', BURLAP='#a8875a', STEEL='#9aa2ac', RUST='#8a4026',
                     STRAW='#d9b45a', WOOD='#6b5846', EMBER='#f08a2a', BRASS='#e0b040', LINEN='#fff6d0')


# =============================================================== the longwatch

def watcher_frame(anim, i, mini=False):
    pw = PAL_WATCHER_MINI if mini else PAL_WATCHER

    def head(b, hx, hy, p, anim, i):
        b.ellipse(hx + 5, hy + 5, 4.5, 5, SKIN, 3)
        b.rect(hx + 6, hy + 4, hx + 7, hy + 5, INK, 0)
        b.px(hx + 7, hy + 4, LINEN, 4)
        if mini:
            # a tricorn with a long red feather, a patch over one eye
            b.rect(hx - 1, hy - 1, hx + 11, hy + 2, DARK, 3)
            b.hline(hx - 2, hx + 12, hy + 2, DARK, 2)
            b.px(hx - 2, hy + 1, DARK, 4)
            b.px(hx + 12, hy + 1, DARK, 4)
            limb(b, [(hx + 2, hy - 1), (hx - 2, hy - 5), (hx - 6, hy - 6)], 1, RED)
            b.hline(hx + 5, hx + 9, hy + 3, DARK, 1)
            b.rect(hx + 6, hy + 4, hx + 7, hy + 5, DARK, 2)
        else:
            # a wide-brimmed hat pulled low
            b.rect(hx + 1, hy - 1, hx + 9, hy + 2, KHAKI, 3)
            b.hline(hx + 1, hx + 9, hy - 1, KHAKI, 4)
            b.hline(hx - 2, hx + 13, hy + 2, KHAKI, 2)
            b.hline(hx + 2, hx + 9, hy + 1, LEATHER, 2)

    def torso_fx(b, hip, sh, p):
        # a long coat: the tails fall past the knees
        for y in range(hip[1], hip[1] + 8):
            for x in range(hip[0] - 4 - (y - hip[1]) // 3, hip[0] + 3):
                b.px(x, y, TOP, 2 if x < hip[0] - 2 else 3)
        b.vline(sh[0] + 1, sh[1] + 2, hip[1] + 6, BRASS, 4)
        if mini:
            for y in range(sh[1] + 1, sh[1] + 4):
                b.hline(sh[0] - 3, sh[0] + 3, y, RED, 3)

    def weapon(b, hand, p, anim, i):
        # the long rifle: held across on the walk, levelled on the aim
        x, y = hand
        aim = anim == 'attack'
        a = 0.0 if aim else -0.55
        length = 22
        ex, ey = x + math.cos(a) * length, y - 4 + math.sin(a) * length
        b.line(x - 6, y - 3, ex, ey, DARK, 3, width=1)
        b.line(x - 6, y - 2, ex, ey + 1, DARK, 2, width=1)
        b.rect(x - 9, y - 3, x - 5, y - 1, WOOD, 3)
        # the scope
        sx, sy = x + math.cos(a) * 6, y - 6 + math.sin(a) * 6
        b.rect(sx, sy, sx + 4, sy + 1, STEEL, 4)
        b.px(sx + 4, sy, PORTAL if not mini else RED, 5)
        if aim and i in (2,):
            b.px(ex + 1, ey, EMBER, 5)
            b.px(ex + 2, ey, STRAW, 5)

    fw, fh = (48, 46) if mini else (46, 44)
    b, _ = humanoid(fw, fh, anim, i, dict(ox=18, height=13, torso=(11, 7), head=head, torso_fx=torso_fx, weapon=weapon))
    return b.image(pw)


PAL_WATCHER = pal(SKIN='#c58c5f', TOP='#5e5242', PANTS='#3e3a34', SHOES='#2e2a26', KHAKI='#8f7a58', LEATHER='#5a3d2b', BRASS='#d6a53a',
                  DARK='#2f2a34', WOOD='#7a5a3e', STEEL='#8f97a3', PORTAL='#4fc7b4', EMBER='#f08a2a', STRAW='#f0d070', LINEN='#f4efe6')
PAL_WATCHER_MINI = pal(SKIN='#dba57c', TOP='#3a3440', PANTS='#2e2a34', SHOES='#2a2226', KHAKI='#8f7a58', LEATHER='#5a3d2b', BRASS='#e0b040',
                       DARK='#26222c', WOOD='#7a5a3e', STEEL='#a8b0b8', RED='#c0282f', EMBER='#f08a2a', STRAW='#f0d070', LINEN='#f4efe6')


# =============================================================== the stone warden

def warden_frame(anim, i, mini=False):
    pw = PAL_WARDEN_MINI if mini else PAL_WARDEN

    def head(b, hx, hy, p, anim, i):
        # a block of dressed stone for a head, one slot of light
        box(b, hx, hy, hx + 10, hy + 9, STONE, 3)
        b.hline(hx, hx + 10, hy, STONE, 5)
        b.rect(hx + 5, hy + 4, hx + 9, hy + 5, INK, 1)
        b.px(hx + 8, hy + 4, VOID if not mini else PORTAL, 5)
        b.px(hx + 7, hy + 4, VOID if not mini else PORTAL, 4)
        if mini:
            # the Last Warden's visor and crest: a broken arch on its head
            for k in range(5):
                a = math.pi - k / 4 * math.pi
                b.rect(hx + 5 + math.cos(a) * 6, hy - 1 - math.sin(a) * 4, hx + 6 + math.cos(a) * 6, hy - math.sin(a) * 4, STONE, 4)

    def torso_fx(b, hip, sh, p):
        # courses of stone with mortar lines, a rune in the chest
        for y in range(sh[1] + 2, hip[1], 3):
            for x in range(sh[0] - 6, sh[0] + 6):
                if b.filled(x, y):
                    b.px(x, y, STONE, 1)
        b.px(sh[0], sh[1] + 4, VOID, 4)
        b.px(sh[0] + 1, sh[1] + 5, VOID, 3)

    def weapon(b, hand, p, anim, i):
        # a short stone maul
        x, y = hand
        a = -1.3 + (1.6 if anim == 'attack' and i >= 2 else 0) - p.raise_
        ex, ey = x + math.cos(a) * 9, y + math.sin(a) * 9
        b.line(x, y, ex, ey, STONE, 2, width=1)
        box(b, int(ex) - 2, int(ey) - 2, int(ex) + 2, int(ey) + 2, STONE, 4)

    def front(b, hip, sh, p, anim, i):
        # the tower shield, carried before it, its face cut with a rune
        sx = sh[0] + 4 + (3 if anim == 'charge' else 0)
        top = sh[1] - 4
        hgt = 26 if not mini else 30
        s = Buf(b.w, b.h)
        box(s, sx, top, sx + 6, top + hgt, STONE, 3)
        s.vline(sx + 1, top + 1, top + hgt - 1, STONE, 4)
        for y in range(top + 3, top + hgt, 5):
            s.hline(sx, sx + 6, y, STONE, 2)
        cy = top + hgt // 2
        s.px(sx + 3, cy - 2, VOID if not mini else PORTAL, 5)
        s.px(sx + 3, cy, VOID if not mini else PORTAL, 4)
        s.px(sx + 2, cy + 1, VOID if not mini else PORTAL, 3)
        s.px(sx + 4, cy + 1, VOID if not mini else PORTAL, 3)
        if mini:
            box(s, sx - 1, top - 2, sx + 7, top, BRASS, 3)
            box(s, sx - 1, top + hgt, sx + 7, top + hgt + 2, BRASS, 3)
        s.outline()
        b.blit(s)

    fw, fh = (54, 56) if mini else (48, 48)
    spec = dict(ox=20, height=14, torso=(13, 11), leg_w=4, arm_w=3, head=head, torso_fx=torso_fx, weapon=weapon, front=front,
                neck=11, arm_ramp=STONE, hand_ramp=STONE, weapon_behind=True)
    if mini:
        spec.update(ox=23, height=16, torso=(14, 12))
    b, _ = humanoid(fw, fh, anim, i, spec)
    return b.image(pw)


PAL_WARDEN = pal(STONE='#9c9a92', TOP='#8a887e', PANTS='#7a786e', SHOES='#5e5c54', SKIN='#9c9a92', VOID='#b072e0', BRASS='#c9a24a')
PAL_WARDEN_MINI = pal(STONE='#aaa8a0', TOP='#8a887e', PANTS='#76746a', SHOES='#5a5850', SKIN='#aaa8a0', VOID='#b072e0', PORTAL='#57d6c2', BRASS='#d6ae4a')


# =============================================================== the gatecaller

def caster_frame(anim, i, mini=False):
    pw = PAL_CASTER_MINI if mini else PAL_CASTER

    def head(b, hx, hy, p, anim, i):
        head_hood(b, hx, hy, p, anim, i, ramp=VOID, glow=PORTAL)
        if mini:
            # a halo of rootglass shards, turning
            for k in range(8):
                a = k / 8 * TAU + i * 0.3
                x, y = hx + 5 + math.cos(a) * 8, hy + 3 + math.sin(a) * 3
                b.px(x, y, PORTAL, 5 if k % 2 else 3)
                b.px(x, y - 1, PORTAL, 4)

    def weapon(b, hand, p, anim, i):
        # no weapon: a hand of rift light that opens on the cast
        x, y = hand
        r = 2 if anim != 'attack' else 3 + (i % 2)
        b.ellipse(x + 1, y, r, r, PORTAL, 3)
        b.px(x + 1, y, LINEN, 5)
        if anim == 'attack':
            for k in range(4):
                a = k / 4 * TAU + i
                b.px(x + 1 + math.cos(a) * (r + 2), y + math.sin(a) * (r + 2), PORTAL, 5)

    def offhand(b, hand, p, anim, i):
        x, y = hand
        b.px(x, y, PORTAL, 4)
        b.px(x - 1, y + 1, PORTAL, 3)

    def torso_fx(b, hip, sh, p):
        # seams of light where the copy did not quite close
        for k in range(5):
            b.px(sh[0] - 1 + (k % 2), sh[1] + 2 + k * 2, PORTAL, 4)

    fw, fh = (44, 50) if mini else (40, 46)
    spec = dict(ox=17, height=13, torso=(12, 7), head=head, weapon=weapon, offhand=offhand, torso_fx=torso_fx, robe=True, arm_ramp=VOID,
                hand_ramp=PORTAL)
    if mini:
        spec.update(ox=19, height=15, torso=(14, 8))
    b, _ = humanoid(fw, fh, anim, i, spec)
    return ghost(b.image(pw), -2, -1, 0.3)


PAL_CASTER = pal(TOP='#4a3a5e', VOID='#5e4a78', PORTAL='#57d6c2', LINEN='#e6fff8', SKIN='#57d6c2')
PAL_CASTER_MINI = pal(TOP='#3a2e52', VOID='#4e3e6e', PORTAL='#6ff0dc', LINEN='#f0fffa', SKIN='#6ff0dc')


# =============================================================== the carrion rook (and its king)

def rook_frame(anim, i, mini=False):
    k = 1.45 if mini else 1.0
    fw, fh = (52, 44) if mini else (34, 30)
    b = Buf(fw, fh)
    cx, cy = fw // 2 - 1, int(fh * 0.52)
    flap = {'idle': [0.6, -0.3, -0.7, 0.1], 'walk': [0.8, -0.4, -0.8, 0.2], 'attack': [-0.9, -0.9, -0.9, -0.9],
            'charge': [-0.95, -0.95, -0.9, -0.95], 'hit': [0.9], 'death': [0.5, 0.8, 1.0, 1.0]}[anim][i % (4 if anim not in ('hit',) else 1)]
    if anim == 'death':
        cy += [0, 3, 7, 9][i]
    tilt = 0.25 if anim in ('attack', 'charge') else 0.0
    # far wing
    def wing(buf, side_dark, sweep):
        root = (cx - 1, cy - 1)
        span = 13 * k
        tip = (cx - 3 - span * 0.7, cy - span * sweep * 0.9 - 2)
        mid = (cx - 4 - span * 0.35, cy - span * sweep * 0.45 - 3)
        limb(buf, [root, mid, tip], max(2, int(3 * k)), DARK, dark=side_dark)
        for f in range(4):
            t = 0.4 + f * 0.18
            fx = root[0] + (tip[0] - root[0]) * t
            fy = root[1] + (tip[1] - root[1]) * t
            buf.line(fx, fy, fx - 2 * k, fy + 4 * k, DARK, 2 - side_dark if 2 - side_dark > 0 else 1)
    fwb = Buf(fw, fh)
    wing(fwb, 1, flap * 0.8)
    fwb.outline()
    b.blit(fwb)
    body = Buf(fw, fh)
    body.ellipse(cx, cy, 6 * k, 4 * k, DARK, 3)
    body.ellipse(cx - 1, cy - 1, 4 * k, 2.5 * k, DARK, 4)
    # tail
    for t in range(int(5 * k)):
        body.px(cx - 6 * k - t, cy + 1 + t // 2, DARK, 2)
        body.px(cx - 6 * k - t, cy + t // 2, DARK, 3)
    # head and beak, many eyes
    hx, hy = cx + 5 * k, cy - 3 * k + tilt * 4
    body.ellipse(hx, hy, 3 * k, 2.6 * k, DARK, 3)
    body.line(hx + 2 * k, hy, hx + 6 * k, hy + 1 + tilt * 3, BONE, 4, width=1)
    body.px(hx + 6 * k, hy + 1 + tilt * 3, BONE, 2)
    for (dx, dy) in ((0, -1), (1, 0), (-1, 0)):
        body.px(hx + dx * k, hy + dy * k, EMBER if anim != 'death' else INK, 5)
    # legs tucked or dangling
    body.px(cx, cy + 4 * k, BONE, 3)
    body.px(cx + 2, cy + 4 * k, BONE, 3)
    if mini:
        # the Rook King: a crown of bone and rootglass, a ragged cloak of black feathers
        for t in range(5):
            body.px(hx - 2 + t, hy - 3 * k - (t % 2) * 2, BONE if t % 2 else PORTAL, 5)
        for t in range(6):
            body.px(cx - 5 + t * 2, cy + 4 * k + (t % 2), DARK, 2)
    body.outline()
    b.blit(body)
    nwb = Buf(fw, fh)
    wing(nwb, 0, flap)
    nwb.outline()
    b.blit(nwb)
    return ghost(b.image(PAL_ROOK_MINI if mini else PAL_ROOK), -2, -1, 0.22)


PAL_ROOK = pal(DARK='#2e2a3a', BONE='#d8cfb4', EMBER='#f2643a', PORTAL='#4fc7b4')
PAL_ROOK_MINI = pal(DARK='#26222e', BONE='#e8dfc4', EMBER='#ff6a3a', PORTAL='#57d6c2')
ANIMS_FLY = [('idle', 4, 10, True), ('walk', 4, 12, True), ('attack', 2, 8, True), ('charge', 2, 10, True), ('hit', 1, 6, False), ('death', 4, 8, False)]


# =============================================================== the gloom bat

def bat_frame(anim, i):
    fw, fh = 32, 26
    b = Buf(fw, fh)
    cx, cy = 15, 12
    flap = {'idle': [0.7, 0.0, -0.7, 0.0], 'walk': [0.8, 0.1, -0.8, 0.1], 'attack': [-0.6, -0.6], 'charge': [-0.9, -0.9],
            'hit': [0.5], 'death': [0.2, 0.6, 0.9, 1.0]}[anim][i]
    if anim == 'death':
        cy += [0, 3, 6, 8][i]
    for side, dark in ((-1, 1), (1, 0)):
        wbuf = Buf(fw, fh)
        tip = (cx + side * 12, cy - flap * 7 - 1)
        mid = (cx + side * 6, cy - flap * 4 - 3)
        pts = [(cx, cy - 1), mid, tip]
        for t in range(12):
            u = t / 11
            x = cx + (tip[0] - cx) * u
            ytop = cy - 1 + (tip[1] - cy) * u - math.sin(u * math.pi) * 2
            ybot = ytop + (1 - u) * 5 + 1
            for y in range(int(ytop), int(ybot) + 1):
                wbuf.px(x, y, VOID, 2 - dark if y > ytop + 1 else 3 - dark)
        limb(wbuf, pts, 1, DARK, dark=dark)
        wbuf.outline()
        b.blit(wbuf)
    body = Buf(fw, fh)
    body.ellipse(cx, cy + 1, 3, 4, DARK, 3)
    body.px(cx - 2, cy - 3, DARK, 4)
    body.px(cx + 2, cy - 3, DARK, 4)
    body.px(cx - 1, cy, PORTAL, 5)
    body.px(cx + 1, cy, PORTAL, 5)
    body.px(cx, cy + 3, BONE, 4)
    body.outline()
    b.blit(body)
    return b.image(PAL_BAT)


PAL_BAT = pal(DARK='#3a3448', VOID='#5e4e74', PORTAL='#57d6c2', BONE='#e6dcc4')


# =============================================================== the bloat husk (and Grandmother Bloat)

def bloater_frame(anim, i, mini=False):
    fw, fh = (60, 60) if mini else (40, 44)
    b = Buf(fw, fh)
    ground = fh - 4
    k = 1.5 if mini else 1.0
    cx = fw // 2 - 2
    swell = {'idle': [0, 0.5, 1, 0.5], 'walk': [0, 0.5, 0, 0.5, 0, 0.5], 'attack': [1.5, 2.5, 3.5, 4.5],
             'hit': [-1], 'death': [5, 7, 2, 0]}[anim][i]
    step = {'walk': [2, 1, 0, -1, -2, 0]}.get(anim, [0] * 6)[i % 6] if anim == 'walk' else 0
    burst = anim == 'death' and i >= 2
    rx, ry = (8 + swell * 0.8) * k, (9 + swell * 0.6) * k
    cy = ground - 6 * k - ry + 2
    # stubby legs
    if not burst:
        lg = Buf(fw, fh)
        for n, lx in enumerate((cx - 4 * k + step, cx + 2 * k - step)):
            lg.rect(lx, ground - 5 * k, lx + 2 * k, ground - 1, PANTS, 2 if n == 0 else 3)
            lg.rect(lx - 1, ground, lx + 3 * k, ground + 1, SKIN, 2)
        lg.outline()
        b.blit(lg)
    if burst:
        p = Buf(fw, fh)
        p.ellipse(cx, ground, (10 + (i - 2) * 4) * k, 2.5 * k, GREEN, 3)
        p.ellipse(cx - 2, ground - 1, 6 * k, 1.2 * k, GREEN, 5)
        for t in range(int(8 * k)):
            a = t * 0.8
            p.px(cx + math.cos(a) * 12 * k, ground - 6 - math.sin(a) * 6 * k, SKIN, 3)
        p.outline()
        b.blit(p)
        return b.image(PAL_BLOAT_MINI if mini else PAL_BLOAT)
    # the swollen body: stretched skin, a rag of shirt, glowing pustules
    bd = Buf(fw, fh)
    bd.ellipse(cx, cy, rx, ry, SKIN, 3)
    for y in range(fh):
        for x in range(fw):
            if not bd.filled(x, y):
                continue
            dx, dy = (x - cx) / rx, (y - cy) / ry
            d2 = (dx + 0.35) ** 2 + (dy + 0.4) ** 2
            s = 5 if d2 < 0.1 else 4 if d2 < 0.4 else 3
            if dx > 0.5 or dy > 0.6:
                s = 2
            bd.px(x, y, SKIN, s)
            # a rag of shirt stretched over the belly, torn at the edges
            edge = 0.1 + 0.08 * math.sin(x * 1.7) < dy < 0.5 + 0.1 * math.sin(x * 2.3)
            if edge and -0.7 < dx < 0.3 and (x * 3 + y) % 7 != 0:
                bd.px(x, y, TOP, max(1, s - 1))
    glow = 5 if anim == 'attack' and i % 2 == 1 else 4
    for (dx, dy) in ((0.3, -0.5), (0.6, 0.1), (-0.3, -0.2), (0.1, 0.5), (-0.6, 0.2), (0.45, -0.15)):
        x, y = cx + dx * rx, cy + dy * ry
        bd.px(x, y, GREEN, glow)
        bd.px(x + 1, y, GREEN, 3)
        bd.px(x, y + 1, GREEN, 2)
    bd.outline()
    b.blit(bd)
    # a small head sunk into the top, a slack mouth
    hd = Buf(fw, fh)
    hx, hy = cx + 2 * k, cy - ry - 2 * k
    hd.ellipse(hx, hy + 2, 3.5 * k, 3.5 * k, SKIN, 3)
    hd.px(hx + 1, hy + 1, INK, 0)
    hd.px(hx + 2, hy + 1, PORTAL, 5)
    hd.rect(hx, hy + 4, hx + 2, hy + 4, INK, 1)
    if mini:
        # Grandmother's bonnet and shawl
        hd.ellipse(hx - 1, hy, 5 * k, 3.5 * k, LINEN, 3)
        hd.hline(int(hx - 6 * k), int(hx + 4 * k), int(hy + 2), LINEN, 2)
        hd.px(hx + 4, hy + 3, RED, 4)
        for t in range(10):
            hd.px(cx - rx * 0.7 + t * 2, cy - ry * 0.55 + (t % 2), BURLAP, 3)
    hd.outline()
    b.blit(hd)
    # stubby arm
    arm = Buf(fw, fh)
    limb(arm, [(cx + rx * 0.6, cy - ry * 0.2), (cx + rx * 0.9, cy + 2), (cx + rx * 0.95, cy + 5)], 2, SKIN)
    arm.outline()
    b.blit(arm)
    return b.image(PAL_BLOAT_MINI if mini else PAL_BLOAT)


PAL_BLOAT = pal(SKIN='#b0b88e', TOP='#7a6a4a', PANTS='#5c5a52', GREEN='#c6e04a', PORTAL='#4fc7b4')
PAL_BLOAT_MINI = pal(SKIN='#b8b090', TOP='#6a5a44', PANTS='#4c4a44', GREEN='#d6f05a', PORTAL='#4fc7b4', LINEN='#e8dcc8', RED='#c0432f', BURLAP='#8a6a4a')
ANIMS_BLOAT = [('idle', 4, 4, True), ('walk', 6, 7, True), ('attack', 4, 6, False), ('hit', 1, 6, False), ('death', 4, 10, False)]


# =============================================================== the rivet turret

def turret_frame(anim, i):
    fw, fh = 34, 34
    b = Buf(fw, fh)
    ground = fh - 4
    # tripod legs
    lg = Buf(fw, fh)
    for (x0, x1) in ((16, 8), (16, 24), (16, 16)):
        lg.line(x0, ground - 10, x1, ground, STEEL, 2 if x1 == 16 else 3)
    lg.outline()
    b.blit(lg)
    recoil = 2 if anim == 'attack' and i % 2 == 1 else 0
    drop = {'death': [0, 2, 5, 7]}.get(anim, [0] * 4)[i % 4] if anim == 'death' else 0
    tilt = 1 if anim == 'hit' else 0
    bd = Buf(fw, fh)
    by = ground - 20 + drop
    box(bd, 9, by, 23, by + 9, RUST, 3)
    weather(bd, 9, by, 23, by + 9, RUST, 4)
    rivets(bd, 10, 23, by + 1, 3)
    rivets(bd, 10, 23, by + 8, 3)
    # the barrel, recoiling on each round
    if drop < 5:
        bd.rect(23 - recoil, by + 3 + tilt, 30 - recoil, by + 5 + tilt, DARK, 3)
        bd.hline(23 - recoil, 30 - recoil, by + 3 + tilt, DARK, 4)
        bd.rect(30 - recoil, by + 2 + tilt, 31 - recoil, by + 6 + tilt, DARK, 2)
    # a sensor eye
    bd.px(13, by + 4, EMBER if anim != 'death' else INK, 5)
    bd.px(14, by + 4, EMBER if anim != 'death' else INK, 4)
    # ammo box
    box(bd, 6, by + 4, 9, by + 9, KHAKI, 3)
    bd.outline()
    b.blit(bd)
    if anim == 'attack' and i % 2 == 1:
        b.px(32, by + 4, STRAW, 5)
        b.px(33, by + 4, EMBER, 5)
        b.px(32, by + 3, EMBER, 4)
        b.px(32, by + 5, EMBER, 4)
    if anim == 'death' and i >= 2:
        for k in range(5):
            b.px(10 + k * 3, by - 2 - (k % 2) * 2, DARK, 2)
    return b.image(PAL_TURRET)


PAL_TURRET = pal(RUST='#8f4a2c', STEEL='#808893', DARK='#34303a', EMBER='#f2643a', KHAKI='#857b6e', STRAW='#f7d16d')
ANIMS_TURRET = [('idle', 2, 2, True), ('walk', 2, 2, True), ('attack', 4, 16, False), ('hit', 1, 6, False), ('death', 4, 8, False)]


# =============================================================== the pale lurker (and Nobody)

def lurker_frame(anim, i, mini=False):
    fw, fh = (50, 46) if mini else (44, 36)
    b = Buf(fw, fh)
    ground = fh - 4
    k = 1.25 if mini else 1.0
    cx = fw // 2 - 3
    lunge = {'attack': [0, -2, 6, 4], 'charge': [5, 6, 5, 6]}.get(anim, [0, 0, 0, 0, 0, 0])[i % 4] if anim in ('attack', 'charge') else 0
    ph = i / 6.0 * TAU if anim == 'walk' else 0
    sway = int(round(math.sin(ph) * 3)) if anim == 'walk' else 0
    low = {'death': [0, 3, 6, 8]}.get(anim, [0] * 4)[i % 4] if anim == 'death' else 0
    by = ground - 10 * k + low
    # four long limbs, the far pair darker
    for far in (True, False):
        lb = Buf(fw, fh)
        for n, (sx, fx) in enumerate(((cx - 6, cx - 11), (cx + 6, cx + 12))):
            st = sway if (n == 0) != far else -sway
            knee = (sx + (fx - sx) * 0.5 + (2 if n else -2), by - 8 * k - low)
            foot = (fx + st + (lunge if n else 0), ground)
            limb(lb, [(sx + (1 if far else 0), by), knee, foot], 2, SKIN, dark=1 if far else 0)
            lb.px(foot[0] + 1, ground, BONE, 4)
            lb.px(foot[0] + 2, ground, BONE, 3)
        lb.outline()
        b.blit(lb)
        if far:
            torso = Buf(fw, fh)
            torso.ellipse(cx + lunge * 0.5, by, 8 * k, 3.5 * k, SKIN, 3)
            torso.ellipse(cx - 1 + lunge * 0.5, by - 1, 6 * k, 2 * k, SKIN, 4)
            for t in range(5):
                torso.px(cx - 4 + t * 2 + lunge * 0.5, by + 1, SKIN, 2)       # the spine shows
            torso.outline()
            b.blit(torso)
    # the head: long, eyeless, the jaw hanging
    hd = Buf(fw, fh)
    hx, hy = cx + 9 * k + lunge, by - 4 * k
    hd.ellipse(hx, hy, 4 * k, 3 * k, SKIN, 3)
    hd.ellipse(hx - 1, hy - 1, 2.5 * k, 1.5 * k, SKIN, 4)
    jaw = 3 if anim in ('attack', 'charge') else 1
    hd.rect(hx, hy + 2, hx + 4 * k, hy + 2 + jaw, SKIN, 2)
    hd.rect(hx + 1, hy + 2, hx + 3 * k, hy + 1 + jaw, INK, 0)
    for t in range(3):
        hd.px(hx + 1 + t, hy + 2, BONE, 5)
    if mini:
        # Nobody wears a white porcelain face, smiling, and a tatter of robe
        hd.ellipse(hx + 1, hy - 1, 3.5 * k, 3 * k, LINEN, 4)
        hd.px(hx, hy - 2, INK, 1)
        hd.px(hx + 3, hy - 2, INK, 1)
        hd.hline(int(hx), int(hx + 3), int(hy + 1), INK, 2)
        for t in range(8):
            hd.px(cx - 8 + t * 2, by + 3 + (t % 2) * 2, DARK, 2)
    hd.outline()
    b.blit(hd)
    return ghost(b.image(PAL_LURKER_MINI if mini else PAL_LURKER), -2, -1, 0.3)


PAL_LURKER = pal(SKIN='#c8c6c0', BONE='#f0e8d8')
PAL_LURKER_MINI = pal(SKIN='#b8b6c0', BONE='#f0e8d8', LINEN='#f6f2ea', DARK='#3a3444')
ANIMS_LURK = [('idle', 4, 4, True), ('walk', 6, 10, True), ('attack', 4, 10, False), ('charge', 4, 14, True), ('hit', 1, 6, False), ('death', 4, 8, False)]


# =============================================================== the flicker

def flicker_frame(anim, i):
    fw, fh = 36, 42
    b = Buf(fw, fh)
    ground = fh - 4
    rnd = random.Random(i * 7 + len(anim))
    cx = 16
    lean = {'attack': [1, 0, 5, 4]}.get(anim, [0] * 6)[i % 4] if anim == 'attack' else 0
    gone = anim == 'death'
    # the figure: shards arranged like a person, each a little off
    parts = [(cx, ground - 30, 3, 4), (cx - 1 + lean, ground - 24, 4, 5), (cx + lean, ground - 18, 3, 5),
             (cx - 2, ground - 12, 2, 6), (cx + 3, ground - 12, 2, 6), (cx + 4 + lean * 2, ground - 22, 2, 5), (cx - 4, ground - 22, 2, 5)]
    for n, (x, y, w, h) in enumerate(parts):
        if gone and n >= 7 - (i + 1) * 2:
            continue
        jx = rnd.randint(-1, 1)
        jy = rnd.randint(-1, 1)
        s = Buf(fw, fh)
        for yy in range(h):
            for xx in range(w):
                s.px(x + xx + jx + (yy * (1 if n % 2 else -1)) // 4, y + yy + jy, PORTAL, 5 if xx == 0 and yy < 2 else 3 if xx < w - 1 else 2)
        s.outline()
        b.blit(s)
    if anim == 'attack' and i == 2:
        for t in range(10):
            b.px(cx + 6 + t, ground - 22 + t // 3, LINEN, 5)
    b.px(cx + 1, ground - 29, LINEN, 5)
    return ghost(b.image(PAL_FLICKER), -3, -1, 0.35)


PAL_FLICKER = pal(PORTAL='#57d6c2', LINEN='#f0fffa')


# =============================================================== the broodkeeper (and its queen)

def brood_frame(anim, i, mini=False):
    fw, fh = (66, 54) if mini else (50, 40)
    b = Buf(fw, fh)
    ground = fh - 4
    k = 1.35 if mini else 1.0
    cx = fw // 2 - 2
    bob = {'idle': [0, 1, 0, 1], 'walk': [0, 1, 0, 1, 0, 1]}.get(anim, [0] * 6)[i % 4] if anim in ('idle', 'walk') else 0
    low = {'death': [0, 2, 5, 7]}.get(anim, [0] * 4)[i % 4] if anim == 'death' else 0
    by = ground - 9 * k + bob + low
    ph = i / 6.0 * TAU if anim == 'walk' else 0
    # eight legs, four a side, far side darker
    for far in (True, False):
        lb = Buf(fw, fh)
        for n in range(4):
            sx = cx - 3 * k + n * 2 * k
            reach = (-15 + n * 10) * k
            st = int(round(math.sin(ph + n + (math.pi if far else 0)) * 2))
            knee = (sx + reach * 0.7, by - 5 * k - (low * 0.5) + (2 if far else 0))
            foot = (sx + reach * 1.15 + st + (1 if far else 0), ground - (0 if anim != 'death' else 2))
            limb(lb, [(sx, by), knee, foot], 2, DARK, dark=1 if far else 0)
        lb.outline()
        if not far:
            near_legs = lb
            continue
        b.blit(lb)
        if far:
            # the egg sac on its back: pale, veined, something moving inside
            sac = Buf(fw, fh)
            sx, sy = cx - 8 * k, by - 6 * k
            sac.ellipse(sx, sy, 9 * k, 7 * k, LINEN, 3)
            sac.ellipse(sx - 2, sy - 2, 5 * k, 3.5 * k, LINEN, 4)
            for t in range(6):
                a = t * 1.1 + i * 0.4
                sac.px(sx + math.cos(a) * 4 * k, sy + math.sin(a) * 3 * k, PORTAL if t % 3 == 0 else LINEN, 2 if t % 3 else 4)
            sac.outline()
            b.blit(sac)
    b.blit(near_legs)
    if True:
        if True:
            body = Buf(fw, fh)
            body.ellipse(cx + 1, by, 7 * k, 4.5 * k, DARK, 3)
            body.ellipse(cx, by - 1, 5 * k, 2.5 * k, DARK, 4)
            hx = cx + 7 * k
            body.ellipse(hx, by - 1, 3.5 * k, 3 * k, DARK, 3)
            for (dx, dy) in ((1, -1), (2, 0), (0, 0), (2, -2)):
                body.px(hx + dx, by - 1 + dy, EMBER, 5)
            fang = 2 if anim == 'attack' else 1
            body.px(hx + 3 * k, by + 1, BONE, 4)
            body.px(hx + 3 * k, by + 1 + fang, BONE, 3)
            if mini:
                for t in range(5):
                    body.px(hx - 2 + t, by - 4 * k - (t % 2), PORTAL if t % 2 == 0 else BONE, 5)
            body.outline()
            b.blit(body)
    return ghost(b.image(PAL_BROOD_MINI if mini else PAL_BROOD), -2, -1, 0.24)


PAL_BROOD = pal(DARK='#3a3036', LINEN='#e0d6c0', PORTAL='#57d6c2', EMBER='#f2643a', BONE='#efe6d0')
PAL_BROOD_MINI = pal(DARK='#2e2430', LINEN='#ece2cc', PORTAL='#6ff0dc', EMBER='#ff4a6a', BONE='#f6eedc')
ANIMS_BEAST = [('idle', 4, 4, True), ('walk', 6, 10, True), ('attack', 4, 9, False), ('hit', 1, 6, False), ('death', 4, 8, False)]


# =============================================================== sheets

def _img(fn, **kw):
    def frame(anim, i):
        r = fn(anim, i, **kw)
        return r
    return frame


def _human(fn, mini=False):
    return lambda anim, i: fn(anim, i, mini) if mini else fn(anim, i)


def build(pack):
    pack.ground = 'yards'
    # humanoids
    pack.enemy('wretch', lambda a, i: wretch_frame(a, i), ANIMS_HUMAN_W, 40, 42, (17, 38))
    pack.enemy('wretch_mini', lambda a, i: wretch_frame(a, i, True), ANIMS_HUMAN_W, 44, 46, (19, 42))
    pack.enemy('mender', lambda a, i: mender_frame(a, i), ANIMS_HUMAN, 40, 44, (17, 40))
    pack.enemy('mender_mini', lambda a, i: mender_frame(a, i, True), ANIMS_HUMAN, 44, 50, (20, 46))
    pack.enemy('raider', raider_frame, ANIMS_HUMAN, 40, 42, (17, 38))
    pack.enemy('gunner', gunner_frame, ANIMS_HUMAN, 40, 42, (17, 38))
    pack.enemy('brute', lambda a, i: brute_frame(a, i), ANIMS_HUMAN_W, 56, 56, (27, 52))
    pack.enemy('brute_mini', lambda a, i: brute_frame(a, i, True), ANIMS_HUMAN_W, 60, 62, (29, 58))
    pack.enemy('watcher', lambda a, i: watcher_frame(a, i), ANIMS_HUMAN, 46, 44, (18, 40))
    pack.enemy('watcher_mini', lambda a, i: watcher_frame(a, i, True), ANIMS_HUMAN, 48, 46, (18, 42))
    pack.enemy('warden', lambda a, i: warden_frame(a, i), ANIMS_HUMAN_W, 48, 48, (20, 44))
    pack.enemy('warden_mini', lambda a, i: warden_frame(a, i, True), ANIMS_HUMAN_W, 54, 56, (23, 52))
    pack.enemy('caster', lambda a, i: caster_frame(a, i), ANIMS_HUMAN, 40, 46, (17, 42))
    pack.enemy('caster_mini', lambda a, i: caster_frame(a, i, True), ANIMS_HUMAN, 44, 50, (19, 46))
    # creatures
    pack.enemy('rook', lambda a, i: rook_frame(a, i), ANIMS_FLY, 34, 30, (16, 26))
    pack.enemy('rook_mini', lambda a, i: rook_frame(a, i, True), ANIMS_FLY, 52, 44, (25, 40))
    pack.enemy('bat', bat_frame, ANIMS_FLY, 32, 26, (15, 22))
    pack.enemy('bloater', lambda a, i: bloater_frame(a, i), ANIMS_BLOAT, 40, 44, (18, 40))
    pack.enemy('bloater_mini', lambda a, i: bloater_frame(a, i, True), ANIMS_BLOAT, 60, 60, (28, 56))
    pack.enemy('turret', turret_frame, ANIMS_TURRET, 34, 34, (16, 30))
    pack.enemy('lurker', lambda a, i: lurker_frame(a, i), ANIMS_LURK, 44, 36, (19, 32))
    pack.enemy('lurker_mini', lambda a, i: lurker_frame(a, i, True), ANIMS_LURK, 50, 46, (22, 42))
    pack.enemy('flicker', flicker_frame, ANIMS_HUMAN, 36, 42, (16, 38))
    pack.enemy('broodkeeper', lambda a, i: brood_frame(a, i), ANIMS_BEAST, 50, 40, (23, 36))
    pack.enemy('broodkeeper_mini', lambda a, i: brood_frame(a, i, True), ANIMS_BEAST, 66, 54, (31, 50))
