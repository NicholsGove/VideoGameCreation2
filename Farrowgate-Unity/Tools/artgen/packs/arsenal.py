"""The arsenal: held sprites for every weapon class past the first three, the
new melee weapons, and the named weapons' own looks and icons.

Guns are built the way items.py builds them: a base and named moving parts,
six frames (idle, fire, returning, reload out, empty, reload in), so a
revolver's cylinder swings out and a belt gun's lid lifts. Classes:

  revolver      cylinder swings out to load
  smg           short and boxy, the bolt runs back on every shot
  sniper        long, scoped, a bolt worked by hand
  mg            box magazine, bipod, the feed lid opens to reload
  energy        a glass tube lit from inside, a cell that drops out
  experimental  a drum and a coil that should not work
  bow           a recurve with an arrow on the string
  crossbow      a stock and a steel prod

A named weapon is its class's frame in its own palette, so it can be told
from across a field; its icon is the class icon in the same palette. Melee
weapons are each their own picture (a spade is not a sword), and their
icons are the picture laid on the diagonal.
"""
import math
from core import *
from items import LEG, tpl, _gun, build_guns
import progress as PR

# ---------------------------------------------------------------- guns by class

def gun_classes():
    G = {}
    G['revolver'] = _gun(
        ["......ttttttttt.",
         "..DD.SSSSSSSSSSs",
         ".DDDDDSSsss.....",
         ".WxD............",
         ".WxW............",
         "WWx.............",
         "Ww.............."],
        {'cyl': (3, 1, ["BbbB", "bBBb"]), 'hammer': (1, 0, ["D"])},
        [{}, {'hammer': (0, 1)}, {}, {'cyl': (0, 2)}, {'cyl': (0, 3)}, {'cyl': (0, 1)}], (3, 4))
    G['smg'] = _gun(
        ["....tttttttttt..",
         ".DDDDDDDDDDDDDDs",
         ".DDDDDDDDd......",
         "....DD.dd.......",
         "...WxD..........",
         "...Wx..........."],
        {'bolt': (6, 0, ["TT"]), 'mag': (7, 3, ["Dd", "Dd", "Dd", "dd"])},
        [{}, {'bolt': (-2, 0)}, {'bolt': (-1, 0)}, {'mag': (0, 2)}, {'mag': None}, {'mag': (0, 1)}], (4, 4))
    G['sniper'] = _gun(
        [".......SSSSSs.............",
         ".......sDDDd..............",
         "...SSSSSSSSSSSSSSSSSSSSSSs",
         "WWWSSSDDDDsSSSss..........",
         "WxxxW...dd................",
         "WxxW......................",
         "WxW......................."],
        {'bolt': (14, 2, ["Tt"]), 'mag': (8, 4, ["Dd", "dD"])},
        [{}, {'bolt': (-2, 0)}, {'bolt': (-1, 0)}, {'bolt': (-2, 0), 'mag': (0, 1)}, {'bolt': (-2, 0), 'mag': None}, {'bolt': (-2, 0)}], (8, 4))
    G['mg'] = _gun(
        ["....ttttttttttttttttttt.",
         "..SSSSSSSSSSSSSSSSSSSSSs",
         "WWWSSSDDDDDDSSs.........",
         "WxxxW.DDDD.d....d.......",
         "WxxW..DDDD..d..d........",
         "WxW..............d.d...."],
        {'belt': (7, 5, ["bBbB"]), 'lid': (6, 0, ["DDDD"])},
        [{}, {'belt': (1, 0)}, {}, {'lid': (0, -2)}, {'lid': (0, -2), 'belt': None}, {'lid': (0, -1)}], (7, 4))
    G['energy'] = _gun(
        [".....tttttttttttttt...",
         "..SSSSjJJJJJJJjSSSSs..",
         "WWWSSSjPPPPPPPjSSs....",
         "WxxxWSSSSSSSSSSs......",
         "WxxW....dd............",
         "WxW..................."],
        {'core': (7, 2, ["JJJJJJJ"]), 'cell': (8, 4, ["Bb"])},
        [{'core': None}, {}, {'core': None}, {'cell': (0, 2), 'core': None}, {'cell': None}, {'cell': (0, 1)}], (8, 4))
    G['experimental'] = _gun(
        ["...bbbb.............",
         "..bBBBBb..tttttttt..",
         ".WWSSSSSSSSSSSSSSSs.",
         "WxxSSDDDDSSSs.......",
         "WxW.DDDD............",
         "Ww..dd.............."],
        {'drum': (3, 0, ["bBbB"]), 'coil': (11, 1, ["rRrRrR"])},
        [{}, {'drum': (1, 0), 'coil': (1, 0)}, {}, {'drum': (0, -1)}, {'drum': None}, {'drum': (0, -1)}], (4, 3))
    G['bow'] = _gun(
        ["...W.........",
         "....W........",
         ".....W.......",
         ".....Wx......",
         "......W......",
         ".....Wx......",
         ".....W.......",
         "....W........",
         "...W........."],
        {'arrow': (0, 4, ["aAAAAAAAAAt"]), 'string': (2, 1, ["a", "a", "a", ".", "a", "a", "a"])},
        [{}, {'arrow': None, 'string': (1, 0)}, {'arrow': None}, {'arrow': (-3, 0)}, {'arrow': None}, {'arrow': (-1, 0)}], (5, 4))
    G['crossbow'] = _gun(
        [".......S.........",
         "........S........",
         "..WWWWWWSWWWWWw..",
         ".WxxxxxxSxxxw....",
         ".Wx.....S........",
         "........S........"],
        {'bolt': (6, 1, ["TtttttT"])},
        [{}, {'bolt': None}, {'bolt': None}, {'bolt': (-3, 0)}, {'bolt': None}, {'bolt': (-1, 0)}], (3, 3))
    return G


# ---------------------------------------------------------------- melee pictures

MELEE = {
    'melee_machete': ([".........ssTTTTTt..",
                       ".........SSSSSSSStt",
                       "wxxxxxxxxSsssss....",
                       "wWWWWWWW..........."], (1, 2)),
    'melee_spade': (["..............sSSSs",
                     "..............STTTSs",
                     "wxxxxxxxxxxxxSSTTTSs",
                     "wWWWWWWWWWWWWSSSSSs.",
                     "..............sSSs.."], (1, 2)),
    'melee_pitchfork': (["....................t.",
                         "..................tTs.",
                         "wxxxxxxxxxxxxxxxSSSTt.",
                         "wWWWWWWWWWWWWWWWSSSTt.",
                         "..................tTs.",
                         "....................t."], (1, 2)),
    'melee_sickle': ([".............ttt..",
                      "...........tT...t.",
                      "..........tT.....s",
                      "wxxxxxxxxSs......s",
                      "wWWWWWWWWS......s."], (1, 3)),
    'melee_sledge': (["................SSSS",
                      "................STTS",
                      "wxxxxxxxxxxxxxxxSTTS",
                      "wWWWWWWWWWWWWWWWSTTS",
                      "................SSSS",
                      "................ssss"], (1, 2)),
    'melee_sword': (["......b.................",
                     ".....bBbsSSSSSSSSSSSTTt.",
                     "lLmLmLBbSTTTTTTTTTTTTTTt",
                     ".....bBbsssssssssssssst.",
                     "......b................."], (2, 2)),
    'melee_long_count': (["..............................",
                          "wxkxxkxxkxxkxxkxxkxxkxxkxxbBb.",
                          "wWkWWkWWkWWkWWkWWkWWkWWkWWBgB.",
                          "...........................b.."], (1, 1)),
    'melee_second_opinion': (["...........sTTTt....",
                              "..........sTTTt.....",
                              "wxxxxxxxxNhNSs......",
                              "wWWWWWWWWNhNSs......",
                              "..........sTTTt.....",
                              "...........sTTTt...."], (1, 2)),
    'melee_vespers': (["................bBBb..",
                       "...............bBggBb.",
                       "wxxxxxxxxxxxxxbBBBBBBb",
                       "wWWWWWWWWWWWWWbBBBBBBb",
                       "...............bbbbbb.",
                       ".................bb..."], (1, 2)),
    'melee_heartroot_lash': ([".........................cC.",
                              "................cCcCcCcCc..C",
                              "lLlLlcCcCcCcCcCc...........P",
                              "lLlLl........................"], (1, 2)),
    'melee_thirteen_inch': ([".......b...................",
                             "......bBbSSSSSSSSSSSSSSSTTt.",
                             "lLlLlLBgBSTTTTTTTTTTTTTTTTTt",
                             "......bBbSSSSSSSSSSSSSSSTTt.",
                             ".......b..................."], (2, 2)),
    'melee_executioners_edge': ([".................ssSSs",
                                 "................sSTTTSs",
                                 "wxxxxxxxxxxxxxxxSSTTTTS",
                                 "wWWWWWWWWWWWWWWWSSTTTTS",
                                 "................sSTTTSs",
                                 ".................ssSSs."], (1, 2)),
    'melee_void_fang': (["..........999.....",
                         "........9675559...",
                         "lLlbB.96777765559.",
                         "lLlbB96666666665..",
                         "........9..........."], (1, 2)),
    'melee_rust_reaper': (["...................oOOp.",
                           ".................oOp...p",
                           "wxxxxxxxxxxxxxxoOp....p.",
                           "wWWWWWWWWWWWWWWo.......p",
                           "........................"], (1, 2)),
    'melee_shepherds_crook': (["...................xWWx.",
                               "..................x....W",
                               "wxxxxxxxxxxxxxxxxx.....W",
                               "wWWWWWWWWWWWWWWWW....Wx.",
                               "......................."], (1, 2)),
}

MLEG = dict(LEG)
MLEG.update({'k': (INK, 2), '5': (VOID, 2), '6': (VOID, 3), '7': (VOID, 4), '9': (VOID, 1),
             'N': (GREEN, 3), 'h': (GREEN, 4), 'P': (PORTAL, 5), 'C': (BONE, 4), 'c': (BONE, 3)})


def melee_buf(rows, outline=True):
    return tpl(rows, MLEG, outline=outline)


def diagonal_icon(rows):
    """A melee picture laid on the diagonal, handle low left, head top right,
    to fit a 16 pixel cell like the other weapon icons."""
    src = melee_buf(rows, outline=False)
    out = Buf(16, 16)
    n = max(src.w, src.h)
    # fit the long axis into the cell's diagonal
    k = min(1.0, 18.0 / n)
    c, s = math.cos(-math.pi / 4), math.sin(-math.pi / 4)
    cx, cy = src.w / 2, src.h / 2
    for y in range(16):
        for x in range(16):
            # target to source: undo the rotation and the scale
            dx, dy = (x - 7.5) / k, (y - 7.5) / k
            sx = dx * c + dy * s + cx
            sy = -dx * s + dy * c + cy
            v = src.get(int(round(sx)), int(round(sy)))
            if v:
                out.px(x, y, v[0], v[1])
    out.outline(ramp_override=INK, shade=0)
    return out


# ---------------------------------------------------------------- named looks

def P(**kw):
    names = dict(STEEL=STEEL, DARK=DARK, WOOD=WOOD, BRASS=BRASS, PORTAL=PORTAL, RED=RED, LEATHER=LEATHER, LINEN=LINEN, BONE=BONE,
                 VOID=VOID, GREEN=GREEN, EMBER=EMBER, RUST=RUST, STONE=STONE, BLUE=BLUE)
    return build_palette({names[k]: v for k, v in kw.items()})


NAMED = {
    # keepers' weapons
    'melee_long_count': P(WOOD='#6b4a2e', BRASS='#e0b040'),
    'shotgun_sowbelly': P(STEEL='#8a6a5a', WOOD='#8a5a3e', DARK='#4a3430'),
    'energy_stormglass': P(PORTAL='#9fd6e8', STEEL='#7a8aa0', DARK='#2e3a4a'),
    'melee_second_opinion': P(STEEL='#b8c0a8', WOOD='#6e5236', GREEN='#6b8a3a'),
    'smg_bloodletter': P(DARK='#4a1e24', STEEL='#a8545a'),
    'melee_vespers': P(BRASS='#c8a050', WOOD='#5a4232'),
    'crossbow_kindling': P(WOOD='#c9a64e', STEEL='#f08a2a'),
    'mg_yardmaster': P(STEEL='#c99a3a', DARK='#5a4030', RUST='#9a4a2a'),
    'revolver_vanes_word': P(STEEL='#d6dde4', BRASS='#f0c040', DARK='#3a2e3a', WOOD='#5a2e2a'),
    'exp_chorister': P(BRASS='#f08a2a', STEEL='#8a5a3e', RED='#f7d16d'),
    'shotgun_cowcatcher': P(STEEL='#c0432f', DARK='#3a2a26', WOOD='#5a4a3a'),
    'sniper_red_widow': P(STEEL='#c0282f', DARK='#1e1a22', WOOD='#2e2026'),
    'exp_mycelia': P(BRASS='#c9b88a', STEEL='#8a7a5a', RED='#a6c23a'),
    'pistol_afterimage': P(STEEL='#9fd6e8', DARK='#3a4a5e'),
    'melee_heartroot_lash': P(BONE='#cfc2ac', LEATHER='#6e5248', PORTAL='#4fc7b4'),
    'energy_keystone': P(STEEL='#c0beb4', PORTAL='#b072e0', DARK='#6e6a62'),
    'revolver_last_dawn': P(PORTAL='#fff0b0', STEEL='#e0c070', DARK='#6a4a2a'),
    'exp_fallow': P(BRASS='#d9b45a', STEEL='#7a6a4a', RED='#8fc66b'),
    'energy_first_light': P(PORTAL='#f4fff8', STEEL='#4fc7b4', DARK='#2e4a48'),
    # found
    'pistol_blackout': P(STEEL='#3a3440', DARK='#17111b', WOOD='#2a2230'),
    'shotgun_gravekeeper': P(STEEL='#a8b0b8', WOOD='#3a3440', DARK='#5a5e66'),
    'melee_thirteen_inch': P(STEEL='#d6dde4', BRASS='#c0432f', LEATHER='#3a2430'),
    'melee_executioners_edge': P(STEEL='#7a7f88', WOOD='#3a2a26'),
    'melee_void_fang': P(VOID='#7d4fa0', LEATHER='#2e2236'),
    'melee_rust_reaper': P(RUST='#9a4a2a', WOOD='#5a4636'),
    'rifle_tallow_saint': P(STEEL='#d8cfb4', WOOD='#c9a64e', DARK='#8a7a5a'),
    'sniper_quietus': P(STEEL='#5e6470', DARK='#26222c', WOOD='#3a3034'),
    'bow_wren': P(WOOD='#5a3d2b', LINEN='#e6e0c8', STEEL='#c0432f'),
    'mg_old_thunder': P(STEEL='#6b7340', DARK='#3e3a2a', BRASS='#d6a53a'),
    'smg_hornet': P(DARK='#c9a020', STEEL='#2e2a26'),
    'exp_harrowgun': P(BRASS='#b072e0', STEEL='#4fc7b4', RED='#f2643a'),
    'melee_shepherds_crook': P(WOOD='#8a6a43'),
}

CLASS_OF = {}       # filled from the weapons data: weapon id -> class


def _classes_from_data():
    import json, os
    here = os.path.dirname(os.path.abspath(__file__))
    out = {}
    for f in (os.path.join(here, '..', '..', '..', 'Content', 'data', 'weapons.json'),
              os.path.join(here, '..', '..', '..', 'Content', 'data', 'weapons.d', 'arsenal.json')):
        if os.path.exists(f):
            for k, v in json.load(open(f, encoding='utf-8')).items():
                out[k] = v.get('class', 'pistol')
    return out


def class_icon(cls):
    b = PR.icon('weapon_' + cls, PR.WEAPON['weapon_' + cls])
    for (x, y) in PR.STRINGS.get('weapon_' + cls, ()):
        if not b.filled(x, y) or b.get(x, y) == (INK, 0):
            b.px(x, y, LINEN, 2)
    return b


def build(pack):
    pack.ground = 'windbreak'
    classes = _classes_from_data()
    G = gun_classes()
    base = build_guns()
    allg = dict(base)
    allg.update(G)
    # the classes themselves
    for cls, (frames, pivot) in G.items():
        pack.gun(cls, frames, pivot, (frames[0].w - 1, pivot[1] - 2))
    # named guns: their class's frames in their own colours
    for wid, pal in NAMED.items():
        cls = classes.get(wid)
        if cls is None:
            continue
        if cls == 'melee':
            rows, pivot = MELEE[wid]
            pack.melee(wid, melee_buf(rows), (pivot[0] + 1, pivot[1] + 1), pal)
            pack.icon(wid, diagonal_icon(rows), pal)
            continue
        frames, pivot = allg[cls]
        pack.gun(wid, frames, pivot, (frames[0].w - 1, pivot[1] - 2), pal)
        pack.icon(wid, class_icon(cls), pal)
    # the new plain melee weapons
    for wid, (rows, pivot) in MELEE.items():
        if wid in NAMED:
            continue
        pack.melee(wid, melee_buf(rows), (pivot[0] + 1, pivot[1] + 1))
        pack.icon(wid, diagonal_icon(rows))
