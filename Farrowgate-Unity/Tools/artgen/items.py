"""Weapons, tools, effects and inventory icons. Small things are drawn from
hand-placed templates: at this size every pixel is a decision."""
import math, os, json
from core import *

LEG = {
    'k': (INK, 1), 'K': (INK, 2),
    's': (STEEL, 2), 'S': (STEEL, 3), 't': (STEEL, 4), 'T': (STEEL, 5),
    'd': (DARK, 2), 'D': (DARK, 3), 'e': (DARK, 4),
    'w': (WOOD, 2), 'W': (WOOD, 3), 'x': (WOOD, 4),
    'l': (LEATHER, 2), 'L': (LEATHER, 3), 'm': (LEATHER, 4),
    'b': (BRASS, 2), 'B': (BRASS, 3), 'g': (BRASS, 5),
    'r': (RED, 2), 'R': (RED, 3), 'q': (RED, 4),
    'n': (GREEN, 2), 'N': (GREEN, 3), 'h': (GREEN, 4),
    'u': (BLUE, 2), 'U': (BLUE, 3), 'v': (BLUE, 4),
    'y': (STRAW, 2), 'Y': (STRAW, 3), 'z': (STRAW, 5),
    'o': (RUST, 2), 'O': (RUST, 3), 'p': (RUST, 4),
    'c': (BONE, 2), 'C': (BONE, 3), 'i': (BONE, 5),
    'a': (LINEN, 2), 'A': (LINEN, 3), 'I': (LINEN, 5),
    'f': (EMBER, 2), 'F': (EMBER, 3), 'G': (EMBER, 5),
    'j': (PORTAL, 2), 'J': (PORTAL, 3), 'P': (PORTAL, 5),
    'E': (KHAKI, 3), 'M': (KHAKI, 4), 'X': (KHAKI, 2),
    'Q': (STONE, 3), 'H': (STONE, 4), 'V': (STONE, 2),
    '2': (BURLAP, 2), '3': (BURLAP, 3), '4': (BURLAP, 4),
}


def tpl(rows, legend=None, outline=True, pad=1):
    legend = legend or LEG
    w = max(len(r) for r in rows) + pad * 2
    h = len(rows) + pad * 2
    b = Buf(w, h)
    b.stamp(pad, pad, rows, legend)
    if outline:
        b.outline(ramp_override=INK, shade=0)
    return b


# =============================================================== guns
# Each gun is a base plus named moving parts, so firing, pumping and
# reloading are real mechanical frames and not just a nudge of the sprite.

def _gun(base, parts, frames, pivot):
    """frames: list of dicts {part_name: (dx, dy) or None to hide}"""
    out = []
    w = max(len(r) for r in base) + 2
    h = len(base) + 6
    for fr in frames:
        b = Buf(w, h)
        b.stamp(1, 1, base, LEG)
        for name, (px, py, rows) in parts.items():
            off = fr.get(name, (0, 0))
            if off is None:
                continue
            # erase where the part normally sits, then draw it moved
            b.stamp(1 + px + off[0], 1 + py + off[1], rows, LEG)
        b.outline(ramp_override=INK, shade=0)
        out.append(b)
    return out, (pivot[0] + 1, pivot[1] + 1)


def build_guns():
    guns = {}
    # ---- pistol: slide snaps back, magazine drops and returns
    base = ["............",
            "............",
            ".DDDDDDDDd..",
            "..WxD.dd....",
            "..WxD.......",
            ".wWx........",
            ".wW........."]
    parts = {
        'slide': (0, 0, [".tttttttttt.", ".SSSSSSSSSSs"]),
        'mag': (1, 6, [".D.", "dD."]),
    }
    frames = [
        {'mag': None},                                 # 0 idle
        {'slide': (-2, 0), 'mag': None},               # 1 fire: slide back
        {'slide': (-1, 0), 'mag': None},               # 2 slide returning
        {'slide': (-2, 0), 'mag': (0, 1)},             # 3 reload: magazine dropping
        {'slide': (-2, 0), 'mag': None},               # 4 empty, slide locked
        {'slide': (-2, 0), 'mag': (0, 0)},             # 5 new magazine seated
    ]
    guns['pistol'] = _gun(base, parts, frames, (3, 4))

    # ---- shotgun: the wooden fore-end pumps
    base = ["......tttttttttttttttttt",
            "..SSSSSSSSSSSSSSSSSSSSSs",
            "WWWSSSDDD......sssssss..",
            "WxxxWDd.................",
            "WxxW..d.................",
            "WxW....................."]
    parts = {
        'pump': (9, 2, ["wxxxxw", ".wwww."]),
        'shell': (7, 4, ["Rb"]),
    }
    frames = [
        {'shell': None},                               # 0 idle
        {'shell': None},                               # 1 fire
        {'pump': (-3, 0), 'shell': (0, -5)},           # 2 pump back, shell ejects
        {'pump': (-2, 0), 'shell': None},              # 3 pump returning
        {'pump': (-3, 0), 'shell': (0, 0)},            # 4 reload: shell going in
        {'pump': (-3, 0), 'shell': None},              # 5 action open
    ]
    guns['shotgun'] = _gun(base, parts, frames, (5, 3))

    # ---- carbine: bolt cycles, curved magazine swaps
    base = ["..........tt.............",
            "...SSSSSSSSSSSSSSSStttttt",
            "WWWSSSSDDDDSSSwxxxxw.....",
            "WxxxW.....dd.............",
            "WxxW.....................",
            "WxW......................"]
    parts = {
        'bolt': (9, 1, ["Tt"]),
        'mag': (6, 3, ["DdD", "DdD", "dDD", ".dD"]),
    }
    frames = [
        {},                                            # 0 idle
        {'bolt': (-2, 0)},                             # 1 fire: bolt back
        {'bolt': (-1, 0)},                             # 2 bolt returning
        {'bolt': (-2, 0), 'mag': (-1, 2)},             # 3 reload: magazine out
        {'bolt': (-2, 0), 'mag': None},                # 4 no magazine
        {'bolt': (-2, 0), 'mag': (0, 1)},              # 5 magazine going in
    ]
    guns['rifle'] = _gun(base, parts, frames, (8, 3))
    return guns


MELEE = {
    'melee_hatchet': ([".........sTTTTt",
                       ".........StttTt",
                       "..........SstT.",
                       "wxxxxxxxxxSsSs.",
                       "wWWWWWWWWWSsSs.",
                       "..........SSs.."], (1, 4)),
    'melee_harrows_tooth': (["................ooO..",
                             ".............oooOOpp.",
                             "lmLmooooooooOOOOppGF.",
                             "lLlLoooooooOOOppGFf..",
                             ".............ooOGFf..",
                             "...............Ff...."], (1, 3)),
    'hoe': (["...............SS",
             "wxxxxxxxxxxxxxxSt",
             "wWWWWWWWWWWWWWWSt",
             "...............St",
             "...............Ss"], (1, 2)),
    'can': (["....vvvvv....",
             "...vUUUUUv..U",
             "ttvUUUUUUUvU.",
             ".tvUUUUUUUU..",
             "..vUUUUUUUu..",
             "...uUUUUUu...",
             "....uuuuu...."], (2, 3)),
}


def build_flashes():
    """Muzzle flash: three frames, small and large."""
    out = {}
    for name, r in (('flash_s', 5), ('flash_l', 8)):
        frames = []
        for i in range(3):
            b = Buf(24, 24)
            cy = 12
            if i == 0:
                for a in range(0, 360, 45):
                    L = r * (1.6 if a % 90 == 0 else 1.0)
                    if a in (180,):
                        L = r * 0.5
                    for t in range(int(L)):
                        x = 6 + math.cos(math.radians(a)) * t
                        y = cy + math.sin(math.radians(a)) * t
                        b.px(x, y, EMBER, 5 if t < L * 0.5 else 4)
                b.ellipse(7, cy, r * 0.55, r * 0.45, LINEN, 5)
            elif i == 1:
                b.ellipse(8, cy, r * 0.8, r * 0.5, EMBER, 4)
                b.ellipse(7, cy, r * 0.45, r * 0.3, BRASS, 5)
            else:
                for (dx, dy, rr) in ((2, -1, 2.2), (5, 1, 1.8), (8, -2, 1.5)):
                    b.ellipse(6 + dx, cy + dy, rr, rr, STONE, 4)
            frames.append(b)
        out[name] = frames
    return out


def build_swooshes():
    """Melee arcs: four frames of a tapering crescent."""
    frames = []
    R = 26
    for i in range(4):
        b = Buf(64, 64)
        a0 = -70 + i * 10
        a1 = [0, 50, 70, 70][i]
        for a10 in range(int(a0 * 4), int(a1 * 4)):
            a = a10 / 4.0
            f = (a - a0) / max(1, (a1 - a0))
            thick = (3.5 if i < 3 else 1.5) * math.sin(f * math.pi) + 0.6
            for t10 in range(int(thick * 4)):
                rr = R - t10 / 4.0
                x = 32 + math.cos(math.radians(a)) * rr
                y = 32 + math.sin(math.radians(a)) * rr
                b.px(x, y, LINEN, 5 if t10 < thick * 2 else 4)
        if i == 3:
            # the last frame thins out
            for y in range(64):
                for x in range(64):
                    if b.filled(x, y) and (x + y) % 2 == 0:
                        b.erase(x, y)
        frames.append(b)
    return frames


# =============================================================== icons (16 x 16)

ICONS = {
    'wood': ["................",
             "................",
             "...........xx...",
             ".........xxWWw..",
             ".......xxWWWWw..",
             ".....xxWWWWWw...",
             "...xxWWWWWWw....",
             "..xWWWWWWWw.....",
             ".xmxWWWWWw..xx..",
             ".xmmxWWw..xxWWw.",
             ".wxmxw..xxWWWWw.",
             "..www.xxWWWWWw..",
             "....xmxWWWWw....",
             "....xmmxWw......",
             "....wxxw........",
             "................"],
    'stone': ["................",
              "................",
              "................",
              "......HHHH......",
              "....HHHHQQQH....",
              "...HHHQQQQQQV...",
              "..HHQQQQQQQQQV..",
              "..HQQQQQQVQQQV..",
              ".HHQQQQQVVQQQQV.",
              ".HQQQVQQQQQQQVV.",
              ".HQQVVQQQQQQVVV.",
              ".QQQQQQQQQVVVVV.",
              "..QQQQQVVVVVVV..",
              "...VVVVVVVVV....",
              "................",
              "................"],
    'copper_ore': ["................",
                   "................",
                   "......HHHH......",
                   "....HHQQQQQH....",
                   "...HQQpGQQQQV...",
                   "..HQQpOOpQQQQV..",
                   "..HQQQOoQQQQQV..",
                   ".HQQQQQQQQpGQQV.",
                   ".HQQpGQQQpOOpVV.",
                   ".HQpOOpQQQOoQVV.",
                   ".QQQOoQQQQQQVVV.",
                   "..QQQQQQQVVVVV..",
                   "...VVVVVVVVVV...",
                   "................",
                   "................",
                   "................"],
    'herb': ["................",
             "........hh......",
             ".......hNNh.....",
             "..hh...hNNn.....",
             ".hNNh...Nn..hh..",
             ".hNNNh..n..hNNh.",
             "..nNNNh.n.hNNNn.",
             "...nNNNnnhNNNn..",
             "....nnNNNNNnn...",
             "......nNNn......",
             ".......Nn...I...",
             ".......Nn..IAI..",
             "..I....Nn...I...",
             ".IAI...nn.......",
             "..I.............",
             "................"],
    'scrap': ["................",
              "......tt........",
              ".....tSSt..tt...",
              "..tt.tSSs.tSSt..",
              ".tSStSSSSsSSSs..",
              ".tSSSSSSSSSSs...",
              "..sSSSsddsSSSt..",
              ".ttSSsd..dsSSSt.",
              "tSSSSs....sSSSs.",
              "tSSSSsd..dsSSs..",
              ".ssSSSsddsSSSt..",
              "..tSSSSSSSSSSSt.",
              ".tSSsSSSSsSSSSs.",
              ".tSs.sSSs..sss..",
              "..s...ss........",
              "................"],
    'hide': ["................",
             "..mm........mm..",
             ".mLLm......mLLl.",
             ".mLLLmmmmmmLLLl.",
             "..lLLLLLLLLLLl..",
             "...mLLLlLLLLl...",
             "...mLLLLLLLLl...",
             "...mLLlLLLlLl...",
             "...mLLLLLLLLl...",
             "...mLLLLlLLLl...",
             "..mLLLLLLLLLLl..",
             ".mLLLlllllLLLLl.",
             ".mLLl.....lLLLl.",
             "..ll.......lll..",
             "................",
             "................"],
    'potato': ["................",
               "................",
               "................",
               ".....MMMM.......",
               "...MMEEEEMM.....",
               "..MEEEEEEEEE....",
               ".MEEXEEEEEEEX...",
               ".MEEEEEEEXEEX...",
               ".MEEEEEEEEEEEX..",
               ".EEEEXEEEEEEEX..",
               "..EEEEEEEEEXXX..",
               "...XEEEEEXXXX...",
               ".....XXXXXX.....",
               "................",
               "................",
               "................"],
    'sunwheat': ["................",
                 "....z.....z.....",
                 "...zYz...zYz....",
                 "...YYy.z.YYy....",
                 "...zYz.Yz.Yz....",
                 "...YYyzYy.Yy....",
                 "...zYz.Yy.Yz....",
                 "...YYy.Yz.Yy....",
                 "....y..Yy..y....",
                 "....n..y...n....",
                 "....nN.n..Nn....",
                 ".....nNn.Nn.....",
                 "....RRRRRRR.....",
                 "....rRRRRRr.....",
                 ".....n.n.n......",
                 "................"],
    'stitchleaf': ["................",
                   "..........hh....",
                   "........hhNNh...",
                   "......hhNNNNn...",
                   ".....hNNINNNn...",
                   "....hNNNNINn....",
                   "...hNNNINNNn....",
                   "...hNINNNNn.....",
                   "..hNNNNINn......",
                   "..hNNINNn.......",
                   "..nNNNNn........",
                   "..nNNnn.........",
                   ".wnnn...........",
                   "ww..............",
                   "................",
                   "................"],
    'tallowbean': ["................",
                   "................",
                   "..........nn....",
                   "........vvNn....",
                   "......vvUUv.....",
                   ".....vUUUUUv....",
                   "....vUUvUUUu....",
                   "...vUUUUUUUu....",
                   "..vUUvUUUUu.....",
                   "..vUUUUUUu......",
                   "..uUUUUUu.......",
                   "...uUUuu........",
                   "....uu..........",
                   "................",
                   "................",
                   "................"],
    'bandage': ["................",
                "................",
                "................",
                ".....IIIIII.....",
                "...IIAAAAAAII...",
                "..IAAAaaaaAAAa..",
                "..IAAa....aAAa..",
                "..IAAa.RR.aAAa..",
                "..IAAa.RR.aAAa..",
                "..IAAa....aAAa..",
                "..IAAAaaaaAAAaII",
                "...aaAAAAAAaaIAa",
                ".....aaaaaa..aa.",
                "................",
                "................",
                "................"],
    'medkit': ["................",
               "................",
               ".....dDDDDd.....",
               ".....D....D.....",
               "..IIIIIIIIIIII..",
               ".IAAAAAAAAAAAAa.",
               ".IAAAAARRAAAAAa.",
               ".IAAAAARRAAAAAa.",
               ".IAAARRRRRRAAAa.",
               ".IAAARRRRRRAAAa.",
               ".IAAAAARRAAAAAa.",
               ".IAAAAARRAAAAAa.",
               ".IAAAAAAAAAAAAa.",
               "..aaaaaaaaaaaa..",
               "................",
               "................"],
    'ammo_shell': ["................",
                   "................",
                   "................",
                   "..qq...qq...qq..",
                   ".qRRr.qRRr.qRRr.",
                   ".qRRr.qRRr.qRRr.",
                   ".qRRr.qRRr.qRRr.",
                   ".qRRr.qRRr.qRRr.",
                   ".qRRr.qRRr.qRRr.",
                   ".qRRr.qRRr.qRRr.",
                   ".gBBb.gBBb.gBBb.",
                   ".gBBb.gBBb.gBBb.",
                   ".bbbb.bbbb.bbbb.",
                   "................",
                   "................",
                   "................"],
    'ammo_rifle': ["................",
                   "................",
                   "..t....t....t...",
                   ".tSs..tSs..tSs..",
                   ".tSs..tSs..tSs..",
                   ".gBb..gBb..gBb..",
                   ".gBb..gBb..gBb..",
                   ".gBb..gBb..gBb..",
                   ".gBb..gBb..gBb..",
                   ".gBb..gBb..gBb..",
                   ".gBb..gBb..gBb..",
                   ".gBb..gBb..gBb..",
                   ".bbb..bbb..bbb..",
                   "................",
                   "................",
                   "................"],
    'fieldhand_hat': ["................",
                      "................",
                      "................",
                      "......zzzz......",
                      ".....zYYYYy.....",
                      "....zYYYYYYy....",
                      "....YYYYYYYy....",
                      "....LLLLgLLl....",
                      "..zzYYYYYYYYzz..",
                      ".zYYYYYYYYYYYYy.",
                      "zYYYYYYYYYYYYYYy",
                      ".yyYYYYYYYYYYyy.",
                      "...yyyyyyyyyy...",
                      "................",
                      "................",
                      "................"],
    'fieldhand_jacket': ["................",
                         "...mm......mm...",
                         "..mLLmm..mmLLl..",
                         ".mLLLLLmmLLLLLl.",
                         ".mLLLLIl.ILLLLl.",
                         ".mLLLLLl.LLLLLl.",
                         ".mLEELIl.ILLLLl.",
                         ".mLEELLl.LLLLLl.",
                         ".mLLLLIl.ILLLLl.",
                         ".mLLLLLl.LLLLLl.",
                         ".ddddddgdddddd..",
                         ".mLLLLLl.LLLLLl.",
                         ".mLLLLLl.LLLLLl.",
                         "..lllll...lllll.",
                         "................",
                         "................"],
    'fieldhand_gloves': ["................",
                         "................",
                         "..m.m.m....m.m.m",
                         ".mLmLmLm..mLmLmL",
                         ".mLmLmLm..mLmLmL",
                         ".mLLLLLLm.mLLLLL",
                         "mmLLLLLLl.mLLLLL",
                         "mLLLLLLLl.mLLLLL",
                         ".mLLLLLl...lLLLL",
                         "..mLLLLl....lLLL",
                         "..MMMMMM....MMMM",
                         "..EEEEEX....EEEE",
                         "..EEEEEX....EEEE",
                         "..XXXXXX....XXXX",
                         "................",
                         "................"],
    'fieldhand_boots': ["................",
                        "..MMMM....MMMM..",
                        "..EEEX....EEEX..",
                        "..mLLl....mLLl..",
                        "..mLLl....mLLl..",
                        "..mLgl....mLgl..",
                        "..mLLl....mLLl..",
                        "..mLLl....mLLl..",
                        "..mLLl....mLLl..",
                        "..mLLLm...mLLLm.",
                        "..mLLLLLm.mLLLLL",
                        "..mLLLLLl.mLLLLL",
                        "..dddddDd.dddddD",
                        "..ddddddd.dddddd",
                        "................",
                        "................"],
    'harrowhide_coat': ["................",
                        "..iiCCiiiiCCii..",
                        ".iCCCCCccCCCCCc.",
                        ".pOOOOOd.OOOOOo.",
                        "pOOOlOOi.iOOOOOo",
                        "pOOOOOOd.OOlOOOo",
                        "pOlOOOOi.iOOOOOo",
                        "pOOOOOOd.OOOOlOo",
                        ".ddddddgdddddddd",
                        "pOOOOlOd.OOOOOOo",
                        "pOOOOOOd.OlOOOOo",
                        "pOOlOOOd.OOOOOOo",
                        "pOOOOOO..OOOOlOo",
                        ".oOOOOo...oOOOo.",
                        "..oo.o.....o.oo.",
                        "................"],
    'heartwood_windbreak': ["................",
                            ".......GG.......",
                            "...xx.GFFG.xx...",
                            "..xWWxFFFFxWWw..",
                            ".xWWWWxFFxWWWWw.",
                            ".xWWxWWxxWWxWWw.",
                            ".xWWWxWWWWxWWWw.",
                            ".xWWWWxFFxWWWWw.",
                            "..wWWWFGGFWWWw..",
                            "...wWWFGGFWWw...",
                            "....wWWFFWWw....",
                            ".....wWWWWw.....",
                            "......wWWw......",
                            ".......ww.......",
                            "................",
                            "................"],
    'ledger_page_1': ["................",
                      "...IIIIIIIII....",
                      "...IAAAAAAAAa...",
                      "...IAdddddAAAa..",
                      "...IAAAAAAAAAa..",
                      "...IAddddddAAa..",
                      "...IAAAAAAAAAa..",
                      "...IAdddAdddAa..",
                      "...IAAAAAAAAAa..",
                      "...IAddddddAAa..",
                      "...IAAAAAAAAAa..",
                      "...IAddddAARRa..",
                      "...IAAAAAARRRa..",
                      "....aaaaaaaaa...",
                      "................",
                      "................"],
    'tallies': ["................",
                "................",
                "................",
                ".....gggggg.....",
                "...ggBBBBBBbb...",
                "..gBBBBggBBBBb..",
                "..gBBBgBBgBBBb..",
                "..gBBBgBBBBBBb..",
                "..gBBBBggBBBBb..",
                "..gBBBBBBgBBBb..",
                "..gBBBgBBgBBBb..",
                "..gBBBBggBBBBb..",
                "...bbBBBBBBbb...",
                ".....bbbbbb.....",
                "................",
                "................"],
    'anchor': ["................",
               ".......GG.......",
               "......GFFG......",
               "......GFFG......",
               ".......GG.......",
               ".......Ia.......",
               "......gIag......",
               ".......Ia.......",
               ".......Ia.......",
               ".......Ia.......",
               ".......Ia.......",
               ".......Ia.......",
               ".......Aa.......",
               ".......aa.......",
               "........a.......",
               "................"],
    'tool_tier': ["................",
                  "..........pGGp..",
                  ".........pOOOGp.",
                  "........xpOOOOp.",
                  ".......xWwpOOp..",
                  "......xWw..pp...",
                  ".....xWw........",
                  "....xWw.....pp..",
                  "...xWw.....pOOp.",
                  "..xWw.....xpOOG.",
                  ".xWw.....xWwpOG.",
                  ".ww.....xWw.pp..",
                  ".......xWw......",
                  "......xWw.......",
                  ".....ww.........",
                  "................"],
}

SEED_COLORS = {'seed_potato': KHAKI, 'seed_sunwheat': STRAW, 'seed_stitchleaf': GREEN, 'seed_tallowbean': BLUE}


def seed_packet(color):
    rows = ["................",
            "................",
            "...IIIIIIIIII...",
            "...Iaaaaaaaaa...",
            "...IAAAAAAAAa...",
            "...IA111111Aa...",
            "...IA122221Aa...",
            "...IA123321Aa...",
            "...IA123321Aa...",
            "...IA122221Aa...",
            "...IA111111Aa...",
            "...IAAAAAAAAa...",
            "...IAddddddAa...",
            "...IAAAAAAAAa...",
            "....aaaaaaaaa...",
            "................"]
    leg = dict(LEG)
    leg.update({'1': (color, 2), '2': (color, 3), '3': (color, 5)})
    return tpl(rows, leg, pad=0)


# Weapon and tool icons for menus and the hotbar: drawn on the diagonal so a
# long gun still fits a 16 pixel cell.
WEAPON_ICONS = {
    'rifle_carbine': ["................",
                      ".............tt.",
                      "............tSs.",
                      "...........tSs..",
                      "..........tSs...",
                      ".........tSs....",
                      "........SSsd....",
                      ".......SSsDd....",
                      "......WSsdDd....",
                      ".....WWxs.d.....",
                      "....WWxw........",
                      "...WWxw.........",
                      "..WWxw..........",
                      "..Wxw...........",
                      "..ww............",
                      "................"],
    'shotgun_pump': ["................",
                     ".............tt.",
                     "............tSs.",
                     "...........tSs..",
                     "..........tSs...",
                     ".........tSSs...",
                     "........tSxW....",
                     ".......tSsWw....",
                     "......SSsww.....",
                     ".....WSs........",
                     "....WWxs........",
                     "...WWxw.........",
                     "..WWxw..........",
                     "..Wxw...........",
                     "..ww............",
                     "................"],
    'pistol_sidearm': ["................",
                       "................",
                       "................",
                       "................",
                       "..tttttttttt....",
                       "..SSSSSSSSSSt...",
                       "..sSSsssSSSs....",
                       "...WxDdd........",
                       "...WxD..........",
                       "..WWxw..........",
                       "..Wxw...........",
                       "..Www...........",
                       "................",
                       "................",
                       "................",
                       "................"],
    'melee_hatchet': ["................",
                      "..........tTTt..",
                      ".........tTTTSs.",
                      "........sSSTSSs.",
                      ".........sSSSs..",
                      "........xWsSs...",
                      ".......xWw.s....",
                      "......xWw.......",
                      ".....xWw........",
                      "....xWw.........",
                      "...xWw..........",
                      "..xWw...........",
                      "..Ww............",
                      "................",
                      "................",
                      "................"],
    'melee_harrows_tooth': ["................",
                            "............GF..",
                            "...........GFf..",
                            "..........pOFf..",
                            ".........pOOf...",
                            "........pOOo....",
                            ".......pOOo.....",
                            "......pOOo......",
                            ".....pOOo.......",
                            "....mLOo........",
                            "...mLLo.........",
                            "..mLLl..........",
                            "..LLl...........",
                            "..ll............",
                            "................",
                            "................"],
    'hoe': ["................",
            "..........StTt..",
            "..........SstTt.",
            ".........xWs.St.",
            "........xWw..S..",
            ".......xWw......",
            "......xWw.......",
            ".....xWw........",
            "....xWw.........",
            "...xWw..........",
            "..xWw...........",
            "..Ww............",
            "................",
            "................",
            "................",
            "................"],
    'can': ["................",
            "................",
            "................",
            ".....vvvvv......",
            "....vUUUUUv...U.",
            ".ttvUUUUUUUvUU..",
            "..tvUUUUUUUUU...",
            "...vUUUUUUUu....",
            "...uUUUUUUUu....",
            "....uUUUUUu.....",
            ".....uuuuu......",
            "................",
            "................",
            "................",
            "................",
            "................"],
}
ICONS.update(WEAPON_ICONS)


def build_icons():
    out = {}
    for k, rows in ICONS.items():
        out[k] = tpl(rows, pad=0)
    for k, c in SEED_COLORS.items():
        out[k] = seed_packet(c)
    return out


def write_all(out_dir):
    """Writes weapons.png, fx.png, icons.png plus items.json."""
    os.makedirs(out_dir, exist_ok=True)
    meta = {'guns': {}, 'melee': {}, 'fx': {}, 'icons': {}}

    guns = build_guns()
    cell_w, cell_h = 32, 16
    sheet_ = Buf(cell_w * 6, cell_h * (len(guns) + len(MELEE)))
    row = 0
    for name, (frames, pivot) in guns.items():
        for i, f in enumerate(frames):
            sheet_.blit(f, dx=i * cell_w, dy=row * cell_h)
        meta['guns'][name] = {'row': row, 'frames': len(frames), 'pivot': list(pivot), 'cell': [cell_w, cell_h],
                              'muzzle': [frames[0].w - 1, pivot[1] - 2]}
        row += 1
    for name, (rows, pivot) in MELEE.items():
        b = tpl(rows)
        sheet_.blit(b, dx=0, dy=row * cell_h)
        meta['melee'][name] = {'row': row, 'pivot': [pivot[0] + 1, pivot[1] + 1], 'size': [b.w, b.h], 'cell': [cell_w, cell_h]}
        row += 1
    save_rgba(sheet_, os.path.join(out_dir, 'weapons.png'))

    fl = build_flashes()
    sw = build_swooshes()
    fx = Buf(64 * 4, 24 * 2 + 64)
    for r_i, (name, frames) in enumerate(fl.items()):
        for i, f in enumerate(frames):
            fx.blit(f, dx=i * 24, dy=r_i * 24)
        meta['fx'][name] = {'x': 0, 'y': r_i * 24, 'w': 24, 'h': 24, 'frames': 3, 'pivot': [6, 12]}
    for i, f in enumerate(sw):
        fx.blit(f, dx=i * 64, dy=48)
    meta['fx']['swoosh'] = {'x': 0, 'y': 48, 'w': 64, 'h': 64, 'frames': 4, 'pivot': [32, 32]}
    save_rgba(fx, os.path.join(out_dir, 'fx.png'))

    icons = build_icons()
    # weapon icons come straight from the weapon sprites
    names = sorted(icons.keys())
    cols = 8
    ic = Buf(16 * cols, 16 * ((len(names) + 12) // cols + 1))
    idx = 0
    for n in names:
        ic.blit(icons[n], dx=(idx % cols) * 16, dy=(idx // cols) * 16)
        meta['icons'][n] = [(idx % cols) * 16, (idx // cols) * 16]
        idx += 1
    save_rgba(ic, os.path.join(out_dir, 'icons.png'))
    with open(os.path.join(out_dir, 'items.json'), 'w') as f:
        json.dump(meta, f, indent=1)
    return meta


if __name__ == '__main__':
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build', 'items')
    write_all(out)
    from PIL import Image
    for n in ('weapons', 'fx', 'icons'):
        im = Image.open(os.path.join(out, n + '.png')).convert('RGBA')
        bg = Image.new('RGBA', im.size, (110, 150, 90, 255))
        bg.alpha_composite(im)
        upscale(bg, 4).save('/tmp/%s.png' % n)
