"""Helmets of the armor sets, as ASCII pictures.

Every picture is 25 columns wide and is placed 6 columns left of the head,
so column 6 is the head's left edge and column 12 its centre line (seen from
the front or back the head fills columns 6..18; in profile, facing right,
columns 6..17). The first number of a stamp is the row offset from the top
of the head (row 0 = the crown of the skull, row 6..8 = the eyes, row 11 =
the chin, row 12 = the shoulders).

    ......33333......   row 0          .........333333..........
    ....334444333....   row 1          .......3444444433........
    ...34444444333...   row 2          ......34444444433........
    ..3444444433332..   row 3          ......34444444433........   profile
    ..3444444333332..                  ......33444444433........
    ..3444443333332..                  ......33344444433........
    .e3444433333322e.   row 6 (lids)   ......33344444333........
    .e3444333333322e.   row 7 (eyes)   ......333344443333.......
    ..3343333333322..                  ......233344433322.......
    ...33333333322...                  .......2333333332........
    ...33333333222...   row 10 (mouth) .......2233333322........
    .....3332222.....   row 11         .........2233322.........

A helmet is a silhouette first: brim, horns, crest, hood, mask. Hair is
drawn underneath and may show around it."""
from core import *

W = 25


def H(dy, *rows):
    for r in rows:
        assert len(r) == W, 'helmet row is %d wide, not %d: %r' % (len(r), W, r)
    return (-6, dy, list(rows))


HELMS = {}

# ---------------------------------------------------------------- Harrowhide: hide cap, two hog horns
HELMS['harrowhide_helm'] = dict(
    legend={'a': (RUST, 4), 'b': (RUST, 3), 'c': (RUST, 2), 'l': (LEATHER, 2),
            'f': (BONE, 4), 'g': (BONE, 3), 'G': (BONE, 2),
            'h': (BONE, 5), 'i': (BONE, 4), 'j': (BONE, 3), 'k': (BONE, 2)},
    up_sub={',': 'b', ';': 'g'},
    down=[H(-5,
            "...h.................j...",
            "..hi.................ik..",
            "..hi.....aaaaaaa.....ik..",
            "...hi..aabbbbbbbcc..ik...",
            "....ijabbbbbbbbbbccjk....",
            ".....abbbbbbbbbbbbcc.....",
            ".....abbllbbbbbbbbcc.....",
            ".....abbbbbbbbblbbcc.....",
            ".....fgfgffgfgfgfgfG.....",
            ".....ab,,,,,,,,,,,cc.....",
            ".....ab,,,,,,,,,,,cc.....",
            ".....ab,,,,,,,,,,,cc.....",
            ".....g;;;;;;;;;;;;;G.....")],
    side=[H(-5,
            "............h............",
            "...........hi..k.........",
            "........aahiaakc.........",
            "......aabbijbbbcc........",
            ".....abbbbjkbbbbcc.......",
            ".....abbbbbbbblbcc.......",
            ".....abbllbbbbbbcc.......",
            ".....abbbbbbbbbbcc.......",
            ".....fgfgffgfgfgfG.......",
            ".....abbbbc..............",
            ".....abbbbc..............",
            ".....abbbbc..............",
            ".....gfgfG...............")],
)

# ---------------------------------------------------------------- Crowkeeper: the widest brim in the valley, one crow feather
_CROW_BRIM = (".aAaaaaaaaaaaaaaaaaaaaab.",
              "abbbbbbbbbbbbbbbbbbbbbbbc",
              ".ccccccccccccccccccccccc.")
HELMS['crowkeeper_helm'] = dict(
    legend={'A': (DARK, 4), 'a': (DARK, 3), 'b': (DARK, 2), 'c': (DARK, 1),
            'n': (BONE, 4), 'm': (BONE, 3), 'M': (BONE, 2),
            'Q': (DENIM, 3), 'q': (DENIM, 2), 'r': (DENIM, 1)},
    down=[H(-6,
            "....................q....",
            "...................Qq....",
            "..................Qq.....",
            "........AaaaaaaabQq......",
            "........abbbbbbbQq.......",
            "........abbbbbbQc........",
            "........nnmnnmnnM........") , H(1, *_CROW_BRIM)],
    up=[H(-6,
          "....q....................",
          "....qQ...................",
          ".....qQ..................",
          "......qQAaaaaaaab........",
          ".......qQbbbbbbbc........",
          "........aqbbbbbbc........",
          "........nnmnnmnnM........"), H(1, *_CROW_BRIM)],
    side=[H(-6,
            ".....q...................",
            ".....qQ..................",
            "......qQ.................",
            ".......qQaaaaaab.........",
            ".......aqQbbbbbc.........",
            ".......abqbbbbbc.........",
            ".......nnmnnmnnM.........",
            ".aAaaaaaaaaaaaaaaaaaaab..",
            "abbbbbbbbbbbbbbbbbbbbbbc.",
            ".cccccccccccccccccccccc..")],
)

# ---------------------------------------------------------------- Wallowhide: a sow's head worn as a hood, tusks forward
HELMS['wallowhide_helm'] = dict(
    legend={'w': (BONE, 4), 'P': (RED, 5), 'p': (RED, 4), 'd': (RUST, 3), 'e': (RUST, 2),
            'T': (BONE, 5), 't': (BONE, 3), 'b': (DIRT, 1)},
    down=[H(-4,
            ".....P.............P.....",
            "....PdP..wPPPPPp..PdP....",
            "....PPpPwPPPPPPPPpPPp....",
            ".....PwPPPPPPPPPPPpp.....",
            ".....PPPePPPPPPPePPp.....",
            ".....PPPPPPPPPPPPPpp.....",
            ".....PPpppwPPPppppPp.....",
            ".....PpdddPePepdddpp.....",
            ".....PpT..ppppp..Tpp.....",
            ".....PpTT.......TTpp.....",
            ".....Pp.T.......t.pp.....",
            ".....Pp.t.......t.pp.....",
            ".....p.............p.....")],
    up=[H(-4,
          ".....P.............P.....",
          "....PPP..wPPPPPp..PPp....",
          "....PPpPwPPPPPPPPpPPp....",
          ".....PwPPPPPbPPPPPpp.....",
          ".....PPPPPPPPPPPPPPp.....",
          ".....PPPPPPPbPPPPPpp.....",
          ".....PPPPPPPPPPPPPPp.....",
          ".....PPPPPPPbPPPPPpp.....",
          ".....PPPPPPPPPPPPPpp.....",
          ".....PPPPPPPbPPPPPpp.....",
          ".....PPPPPPPPPPPPppp.....",
          ".....PpPPpPPbPpPPppp.....",
          "......pp.pp.p.pp.pp......")],
    side=[H(-4,
            "........P................",
            ".......PdP..wPPp.........",
            "......PPdPPwPPPPPp.......",
            ".....PwPPPPPPPPPPPp......",
            ".....PPPPPPPPPPePPp......",
            ".....PPPPPPPPPPPPwPp.....",
            ".....PPPPPPPPPPPPPepT....",
            ".....PPPPPPpddddppppT....",
            ".....PPPPPp.......Tt.....",
            ".....PPPPPp.....Tt.......",
            ".....PPPPPp..............",
            ".....PPPPp...............",
            "......ppp................")],
)

# ---------------------------------------------------------------- Galvanic: iron cap, copper coil, weathervane arrow
HELMS['galvanic_helm'] = dict(
    legend={'H': (STEEL, 5), 'h': (STEEL, 4), 's': (STEEL, 3), 't': (STEEL, 2), 'T': (STEEL, 1),
            'N': (STEEL, 2), 'B': (BRASS, 4), 'b': (BRASS, 3), 'S': (STEEL, 2),
            'O': (EMBER, 4), 'o': (EMBER, 3), 'u': (EMBER, 2), 'U': (RUST, 2)},
    up_sub={'N': '.'},
    down=[H(-7,
            "..............B..........",
            ".........BbbbbbB.........",
            ".........b..S.B..........",
            "...........Oou...........",
            "...........ouU...........",
            "........hHhsssstt........",
            "......hHhsssssssstt......",
            ".....hhssssssssssstt.....",
            ".....hsssssssssssstt.....",
            ".....hsssssssssssstt.....",
            ".....tHttHttHttHttHT.....",
            ".....t......N......T.....",
            "............N............")],
    side=[H(-7,
            "........b.....B..........",
            "........BbbbbbbB.........",
            "........b..S..B..........",
            "..........Oou............",
            "..........ouU............",
            ".......hHhsssstt.........",
            "......hHhsssssstt........",
            ".....hhssssssssstt.......",
            ".....hsssssssssstt.......",
            ".....hsssssssssstt.......",
            ".....tHttHttHttHtT.......",
            ".....tt..........N.......",
            ".................N.......")],
)

# ---------------------------------------------------------------- Orchardist: round canvas hat, a beekeeper's veil gathered at the collar
def _veil(front):
    """Gauze hanging from the brim: cloth at the sides, an open mesh over the face."""
    rows = []
    for i in range(8):
        if front:
            mesh = ''.join('x' if (j + i * 2) % 4 == 0 else ',' for j in range(11))
            rows.append('.....vV' + mesh + 'Vu.....')
        else:
            mesh = ''.join('x' if (j + i * 2) % 4 == 0 else ',' for j in range(7))
            rows.append('....vvVVVV' + mesh + 'u.......')
    return rows


HELMS['orchardist_helm'] = dict(
    legend={'K': (KHAKI, 5), 'k': (KHAKI, 4), 'j': (KHAKI, 2), 'i': (KHAKI, 1), 'o': (OLIVE, 3), 'O': (OLIVE, 2),
            'v': (LINEN, 3), 'V': (LINEN, 2), 'u': (LINEN, 1), 'x': (LINEN, 1)},
    up_sub={'x': 'V', ',': 'v'}, after='x',
    open={'down': (0, 3, 12, 10), 'side': (4, 3, 11, 10)},
    down=[H(-4,
            ".........kKKkkkk.........",
            "........kKKkkkkkj........",
            "........kKkkkkkkj........",
            "........oooooooOO........",
            "....kKKkkkkkkkkkkkkkj....",
            "...kkkkkkkkkkkkkkkkkkj...",
            "....iiiiiiiiiiiiiiiii....",
            *_veil(True),
            "......vVuuuuuuuuuVu......",
            ".......uVVVVVVVVVu.......")],
    side=[H(-4,
            "........kKKkkkk..........",
            ".......kKKkkkkkj.........",
            ".......kKkkkkkkj.........",
            ".......oooooooOO.........",
            "...kKKkkkkkkkkkkkkkj.....",
            "..kkkkkkkkkkkkkkkkkkj....",
            "...iiiiiiiiiiiiiiiii.....",
            *_veil(False),
            ".....vVuuuuuuuuuu........",
            "......uVVVVVVVVu.........")],
)

# ---------------------------------------------------------------- Leechskin: a slick tight hood, a ring of pale teeth on the crown
def _leech_tail(part, sk, hx, hy):
    """The hood ends in a tapering tail with a pale sucker, hanging to one side."""
    d = sk.d
    if d == 'down':
        pts = [(12, -3), (13, -3), (13, -2), (14, -2), (14, -1), (15, -1), (14, 0), (15, 0), (15, 1), (16, 1),
               (15, 2), (16, 2), (16, 3), (16, 4), (16, 5)]
        tip = (15, 6)
    elif d == 'up':
        pts = [(0, -3), (-1, -3), (-1, -2), (-2, -2), (-2, -1), (-3, -1), (-2, 0), (-3, 0), (-3, 1), (-4, 1),
               (-3, 2), (-4, 2), (-4, 3), (-4, 4), (-4, 5)]
        tip = (-3, 6)
    else:
        pts = [(0, -2), (-1, -2), (-1, -1), (-2, -1), (-2, 0), (-3, 0), (-2, 1), (-3, 1), (-3, 2), (-4, 2),
               (-3, 3), (-4, 3), (-4, 4), (-4, 5), (-4, 6)]
        tip = (-3, 7)
    for i, (x, y) in enumerate(pts):
        part.px(hx + x, hy + y, GREEN if i % 4 == 1 else GRASS, 1 if i % 4 == 1 else 0)
    part.px(hx + tip[0], hy + tip[1], BONE, 3)


HELMS['leechskin_helm'] = dict(
    legend={'H': (GREEN, 4), 'h': (GREEN, 2), 'G': (GREEN, 1), 'g': (GRASS, 0), 'd': (DARK, 1), 'D': (DARK, 1),
            'n': (BONE, 4), 'm': (BONE, 2)},
    up_sub={',': 'g', 'n': 'g', 'm': 'g', 'D': 'G'}, post=_leech_tail,
    down=[H(-4,
            ".........hGGgggg.........",
            ".......hHGGngngggd.......",
            "......hHGGngggnggdd......",
            ".....GHGGgggDgggggdd.....",
            ".....GhGggmgggmgggdd.....",
            ".....GGGgggmgmggggdd.....",
            ".....GGgggggggggggdd.....",
            ".....GGgggggggggggdd.....",
            ".....GGdddddddddddgd.....",
            ".....GG,,,,,,,,,,,gd.....",
            ".....GG,,,,,,,,,,,gd.....",
            ".....GG,,,,,,,,,,,gd.....",
            ".....GG,,,,,,,,,,,gd.....",
            ".....GG,,,,,,,,,,,gd.....",
            "......G,,,,,,,,,,,d......",
            "......Gggg,,,,,gggd......",
            ".....GGGgggggggggggd.....",
            ".....GgdggGdggGdggdd.....")],
    side=[H(-4,
            "........hGGggg...........",
            "......hHGGgggngngd.......",
            ".....hHGGgggngggnd.......",
            "....GHGGgggggDgggd.......",
            "....GhGgggggmgggmd.......",
            "....GGGggggggmgmdd.......",
            "....GGggggggggggdd.......",
            "....GGggggggggggdd.......",
            "....GGgggggdddddd........",
            "....GGggggg,,,,,,........",
            "....GGggggg,,,,,,........",
            "....GGggggg,,,,,,........",
            "....GGggggg,,,,,,........",
            "....GGggggg,,,,,,........",
            ".....Ggggggg,,,,,........",
            ".....Gggggggdddd.........",
            "....GGGggggggggd.........",
            "....GgdggGdggGdd.........")],
)

# ---------------------------------------------------------------- Sexton: a deep pointed cowl, a bronze bell at the throat
HELMS['sexton_helm'] = dict(
    legend={'C': (DIRT, 3), 'c': (DIRT, 2), 'e': (DIRT, 1), 'k': (INK, 1),
            'B': (BRASS, 5), 'b': (BRASS, 3), 'r': (BRASS, 2), 'x': (BRASS, 1)},
    up_sub={',': 'c', 'k': 'c', 'B': 'c', 'b': 'c', 'r': 'c', 'x': 'e'},
    down=[H(-5,
            "...........Cc............",
            "..........Cccc...........",
            ".........Cccccce.........",
            ".......CCcccccccee.......",
            ".....CCcccccccccccee.....",
            "....CCcccccccccccccee....",
            "....Cccccccccccccccee....",
            "....Ccckkkkkkkkkkkcee....",
            "....Ccck,,,,,,,,,kcee....",
            "....Ccck,,,,,,,,,kcee....",
            "....Ccck,,,,,,,,,kcee....",
            "....Ccck,,,,,,,,,kcee....",
            "....Ccck,,,,,,,,,kcee....",
            "....Ccck,,,,,,,,,kcee....",
            "....Ccck,,,,,,,,,kcee....",
            "....Ccck,,,,,,,,,kcee....",
            ".....Ccckkk,,,kkkcee.....",
            ".......eeecBbrceee.......",
            "...........bbx...........")],
    side=[H(-5,
            "......Cc.................",
            ".....Ccccc...............",
            ".....Cccccccc............",
            "....CCccccccccce.........",
            "....Cccccccccccccee......",
            "...CCcccccccccccccee.....",
            "...Cccccccccccccccee.....",
            "...Cccccccccckkkkkke.....",
            "...Ccccccccck,,,,,,......",
            "...Ccccccccck,,,,,,......",
            "...Ccccccccck,,,,,,......",
            "...Ccccccccck,,,,,,......",
            "...Ccccccccck,,,,,,......",
            "...Ccccccccck,,,,,,......",
            "...Ccccccccck,,,,,,......",
            "...Ccccccccck,,,,,,......",
            "...Cccccccckkk...........",
            ".....eeeeeeeceBb.........",
            "..............bx.........")],
)

# ---------------------------------------------------------------- Wickerbound: a woven band, a crown of upright reeds and cattails
HELMS['wickerbound_helm'] = dict(
    legend={'s': (STRAW, 3), 'S': (STRAW, 4), 'o': (OLIVE, 3), 'O': (OLIVE, 4), 'W': (WOOD, 2), 't': (WOOD, 3),
            'a': (STRAW, 4), 'b': (STRAW, 2)},
    down=[H(-7,
            "............t............",
            "........S...t...s........",
            "......t.S...W...s.t......",
            "......W.s.O.W.o.s.W......",
            "......W.s.o.s.o.s.W......",
            "......s.s.o.s.o.s.s......",
            "......s.S.o.S.o.s.s......",
            ".....aabbaabbaabbaab.....",
            ".....bbaabbaabbaabba.....",
            ".....aabbaabbaabbaab.....")],
    side=[H(-7,
            "...........t.............",
            ".......S...t...s.........",
            ".....t.S...W...s.t.......",
            ".....W.s.O.W.o.s.W.......",
            ".....W.s.o.s.o.s.W.......",
            ".....s.s.o.s.o.s.s.......",
            ".....s.S.o.S.o.s.s.......",
            ".....aabbaabbaabba.......",
            ".....bbaabbaabbaab.......",
            ".....aabbaabbaabba.......")],
)

# ---------------------------------------------------------------- Gantryman: yellow hard hat, a lamp on the front
HELMS['gantryman_helm'] = dict(
    legend={'Y': (BRASS, 5), 'y': (BRASS, 4), 'z': (BRASS, 3), 'x': (BRASS, 2),
            'L': (EYEWHITE, 5), 's': (STEEL, 2), 'S': (STEEL, 4)},
    up_sub={'s': 'y', 'S': 'y', 'L': 'y'},
    down=[H(-4,
            ".........yYyYyzz.........",
            ".......yYYyyYyyyzz.......",
            "......yYYyyyYyyyyzz......",
            ".....yYyyysSSsyyyyzz.....",
            ".....yyyyysLLsyyyyzz.....",
            ".....yyyyyssssyyyyzz.....",
            "....zyyyyyyyyyyyyzzzx....",
            ".....xxxxxxxxxxxxxxx.....")],
    side=[H(-4,
            "........yYYyyzz..........",
            "......yYYyyyyyyzz........",
            ".....yYYyyyyyyyyzz.......",
            ".....yYyyyyyyyyyzsS......",
            ".....yyyyyyyyyyyzsLL.....",
            ".....yyyyyyyyyyzzss......",
            "....zyyyyyyyyyyyyyzzx....",
            ".....xxxxxxxxxxxxxxx.....")],
)

# ---------------------------------------------------------------- Muster Captain: officer's hat, one side pinned up with a brass vane, a plume
HELMS['muster_captain_helm'] = dict(
    legend={'A': (DARK, 4), 'a': (DARK, 3), 'b': (DARK, 2), 'c': (DARK, 1),
            'w': (RED, 2), 'W': (RED, 1), 'B': (BRASS, 5), 'F': (EYEWHITE, 4), 'f': (EYEWHITE, 2)},
    down=[H(-7,
            "...................Ff....",
            "..................FFf....",
            ".........Aaaaaab.aFf.....",
            "........Aabbbbbbcabf.....",
            "........abbbbbbbcab......",
            "........abbbbbbbcBb......",
            "........abbbbbbbcBc......",
            "........wwwwwwwwWbc......",
            ".aAaaaaaaaaaaaaaabc......",
            "abbbbbbbbbbbbbbbbbc......",
            ".cccccccccccccccc........")],
    up=[H(-7,
          "....Ff...................",
          "....FFf..................",
          ".....Ffa.Aaaaaab.........",
          ".....Fabaabbbbbbc........",
          "......ababbbbbbbc........",
          "......ababbbbbbbc........",
          "......ababbbbbbbc........",
          "......abwwwwwwwwW........",
          "......abaaaaaaaaaaaaaaab.",
          "......abbbbbbbbbbbbbbbbbc",
          "........cccccccccccccccc.")],
    side=[H(-7,
            "......fF.................",
            ".......fFF...............",
            "........aAFFaab..........",
            ".......Aabbbbbbc.........",
            "......aaaaaaaaaaa........",
            "......abbbbBbbbbc........",
            "......abbbbBbbbbc........",
            "......abbbbbbbbbc........",
            ".aAaaaaaaaaaaaaaaaaaab...",
            "abbbbbbbbbbbbbbbbbbbbbc..",
            ".ccccccccccccccccccccc...")],
)

# ---------------------------------------------------------------- Smelter: a riveted iron bucket, ember eye slits, a grille, a chimney
HELMS['smelter_helm'] = dict(
    legend={'I': (STEEL, 3), 'i': (STEEL, 2), 'j': (STEEL, 1), 'k': (DARK, 1), 'r': (STEEL, 4), 'n': (INK, 1),
            'E': (EMBER, 4), 'e': (EMBER, 2), 'F': (EMBER, 4), 'f': (EMBER, 2)},
    up_sub={'E': 'i', 'e': 'i', 'n': 'j', 'k': 'i'},
    down=[H(-6,
            ".............IfFfj.......",
            "..............Iij........",
            "..............Iij........",
            "..............Iij........",
            ".....rIIIIIIIIiiiiir.....",
            ".....Iiiiiiiiiiiiijj.....",
            ".....Iiiiiiiiiiiiijj.....",
            ".....Iiiiiiiiiiiiijj.....",
            ".....jrjjrjjrjjrjjrj.....",
            ".....Iiiiiiiiiiiiijj.....",
            ".....Iiiiiiiiiiiiijj.....",
            ".....IIIIIIIIIIIIIIj.....",
            ".....IikEEekikEEekjj.....",
            ".....IiiiiiiIiiiiijj.....",
            ".....Iiijjjjjjjjjijj.....",
            ".....IiinInInInInijj.....",
            ".....IiinInInInInijj.....",
            "......ijjjjjjjjjjjj......")],
    side=[H(-6,
            "........IfFfj............",
            ".........Iij.............",
            ".........Iij.............",
            ".........Iij.............",
            ".....rIIIIIIiiiiir.......",
            ".....Iiiiiiiiiiijj.......",
            ".....Iiiiiiiiiiijj.......",
            ".....Iiiiiiiiiiijj.......",
            ".....jrjjrjjrjjrjj.......",
            ".....Iiiiiiiiiiijj.......",
            ".....Iiiiiiiiiiijj.......",
            ".....IIIIIIIIIIIIj.......",
            ".....IiiiiiikEEEej.......",
            ".....Iiiiiiiiiiijj.......",
            ".....Iiiiiiiijjjjjj......",
            ".....IiiiiiiinInInI......",
            ".....IiiiiiiinInInI......",
            "......ijjjjjjjjjjjj......")],
)

# ---------------------------------------------------------------- Signalman: a conductor's cap, flat and wide on top, brass plate, short peak
HELMS['signalman_helm'] = dict(
    legend={'D': (DENIM, 3), 'd': (DENIM, 2), 'e': (DENIM, 1), 'B': (BRASS, 5), 'b': (BRASS, 3),
            'r': (RED, 3), 'R': (RED, 2), 'V': (DARK, 4), 'v': (DARK, 2), 'u': (DARK, 1)},
    up_sub={'V': '.', 'v': '.', 'u': '.', 'B': 'd', 'b': 'd'},
    down=[H(-5,
            "......DDDDDDDDdddde......",
            ".....Dddddddddddddde.....",
            "......DddddBBbdddde......",
            "......DddddBbbdddde......",
            "......Dddddbbbdddde......",
            "......rrrrrrrrrrrRR......",
            "......Vvvvvvvvvvvvu......",
            ".......uuuuuuuuuuu.......")],
    side=[H(-5,
            ".....DDDDDDDDdddde.......",
            "....Dddddddddddddde......",
            ".....DdddddddddBbe.......",
            ".....DdddddddddBbe.......",
            ".....Dddddddddddde.......",
            ".....rrrrrrrrrrrRR.......",
            "..............Vvvvvvu....",
            "...............uuuuu.....")],
)

# ---------------------------------------------------------------- Silkstep: silk hood, porcelain half-mask with one red tear
def _silk_tails(part, sk, hx, hy):
    d = sk.d
    if d == 'down':
        pts = [(13, 1, 4), (14, 1, 3), (13, 2, 3), (14, 2, 2),
               (14, 3, 3), (15, 4, 3), (15, 5, 3), (15, 6, 2), (16, 7, 3), (16, 8, 2), (17, 9, 2),
               (14, 4, 2), (14, 5, 2), (14, 6, 3), (14, 7, 2)]
    elif d == 'up':
        pts = [(-1, 1, 4), (-2, 1, 3), (-1, 2, 3), (-2, 2, 2),
               (-2, 3, 3), (-3, 4, 4), (-3, 5, 3), (-3, 6, 3), (-4, 7, 3), (-4, 8, 2), (-5, 9, 2),
               (-2, 4, 2), (-2, 5, 3), (-2, 6, 2), (-2, 7, 2)]
    else:
        pts = [(-1, 2, 4), (-2, 2, 3), (-1, 3, 3), (-2, 3, 2),
               (-3, 4, 4), (-4, 5, 3), (-5, 5, 3), (-6, 6, 3), (-7, 6, 2), (-7, 7, 2),
               (-2, 4, 2), (-3, 5, 2), (-3, 6, 3), (-4, 7, 2), (-4, 8, 2)]
    for (x, y, s) in pts:
        part.px(hx + x, hy + y, RED, s)


HELMS['silkstep_helm'] = dict(
    legend={'S': (RED, 4), 's': (RED, 3), 't': (RED, 2), 'u': (RED, 1),
            'W': (EYEWHITE, 5), 'w': (EYEWHITE, 4), 'x': (EYEWHITE, 2), 'n': (INK, 1), 'T': (RED, 3)},
    up_sub={'W': 's', 'w': 's', 'x': 's', 'n': 's', 'T': 's', ',': 's', 'u': 's'},
    post=_silk_tails, open={'down': (2, 8, 10, 10), 'side': (6, 8, 11, 10)},
    down=[H(-3,
            ".........sSSsstt.........",
            ".......sSSsssssttt.......",
            "......sSSsssssssttt......",
            ".....sSssssssssssstt.....",
            ".....sSssssssssssstt.....",
            ".....sSssssssssssstt.....",
            ".....sSsuuuuuuuuustt.....",
            ".....sSWWWWWWWWWwxtt.....",
            ".....sSWWWWWWWWWwxtt.....",
            ".....sSWwnnWWWnnwxtt.....",
            ".....sSwWWWWwWTWxxtt.....",
            ".....sS,xxxx,xTxx,tt.....",
            ".....sS,,,,,,,T,,,tt.....",
            "......s,,,,,,,T,,,t......",
            ".......sssssssssst.......",
            "........ttttttttt........")],
    side=[H(-3,
            "........sSSsst...........",
            "......sSSsssssttt........",
            ".....sSSsssssssttt.......",
            ".....sSssssssssstt.......",
            ".....sSssssssssstt.......",
            ".....sSssssssssstt.......",
            ".....sSsssssuuuuuu.......",
            ".....sSsssssWWWWwx.......",
            ".....sSsssssWWWWwx.......",
            ".....sSsssssWWnnwx.......",
            ".....sSsssssWWWTWxx......",
            ".....sSsssss,xxTx,.......",
            ".....sSsssss,,,T,........",
            "......sssssss,,,,........",
            ".......ssssssstt.........",
            "........tttttt...........")],
)

# ---------------------------------------------------------------- Sporeskin: a wide drooping cap, lit gills underneath
HELMS['sporeskin_helm'] = dict(
    legend={'C': (BURLAP, 5), 'c': (BURLAP, 4), 'd': (BURLAP, 3), 'e': (BURLAP, 2), 'w': (BONE, 5),
            'G': (GRASS, 5), 'g': (GRASS, 3), 'h': (GREEN, 2)},
    after='G',
    down=[H(-6,
            ".........cCCcccd.........",
            "......ccCCCccccccdd......",
            "....ccCCwcccccccwccdd....",
            "..ccCCcccccwccccccccddd..",
            ".cCCccwccccccccccwccddde.",
            "cCccccccccccwcccccccdddee",
            "ccccwccccccccccccwccddeee",
            "deeGgGgGgGgGgGgGgGgGgGeee",
            "ee.hgGgGgGgGgGgGgGgGgh.ee",
            "e....hhhhhhhhhhhhhhh....e")],
    side=[H(-6,
            "........cCCcccd..........",
            ".....ccCCCccccccdd.......",
            "...ccCCwcccccccwccdd.....",
            ".ccCCcccccwccccccccddd...",
            "cCCccwccccccccccwccddde..",
            "cCcccccccccwcccccccdddee.",
            "cccwccccccccccccwccddeee.",
            "deGgGgGgGgGgGgGgGgGgGeee.",
            "e.hgGgGgGgGgGgGgGgGgh.ee.",
            "e...hhhhhhhhhhhhhhh....e.")],
)

# ---------------------------------------------------------------- Stillwater: a featureless disc of black glass, rimmed in teal
def _disc(side):
    """A circle 17 across. From the front it is all glass; in profile the back half is a plain dark cowl."""
    import math
    rows = []
    for dy in range(-8, 9):
        half = int(math.sqrt(8.45 * 8.45 - dy * dy))
        a, b = 12 - half, 12 + half
        row = ['.'] * W
        for x in range(a, b + 1):
            edge = x in (a, b) or abs(dy) == 8 or (abs(dy) == 7 and x in (a + 1, b - 1))
            upper_left = (x - 12) + dy < -3
            ch = 'k'
            if edge:
                ch = 'T' if upper_left else ('t' if (x - 12) + dy < 6 else 'u')
            elif (x - 12) + dy in (-8, -9) and -6 <= dy <= -1:
                ch = 'L'                                  # the one long reflection
            elif (x - 12) + dy < -5:
                ch = 'j'
            elif (x - 12, dy) in ((3, 3), (4, 3), (4, 2), (3, 4)):
                ch = 'K'
            if side:
                if x < 10 and not edge:
                    ch = 'h' if x > a + 1 else 'H'
                elif x < 10:
                    ch = 'h'
                elif x == 10:
                    ch = 'T' if dy < 0 else 't'
            row[x - (1 if side else 0)] = ch
        rows.append(''.join(row))
    return rows


HELMS['stillwater_helm'] = dict(
    legend={'T': (PORTAL, 5), 't': (PORTAL, 3), 'u': (PORTAL, 2), 'k': (DARK, 1), 'j': (DARK, 2),
            'K': (DARK, 3), 'L': (DARK, 5), 'h': (DARK, 2), 'H': (DARK, 3)},
    up_sub={'L': 'k', 'K': 'k', 'j': 'k'},
    down=[H(-5, *_disc(False))],
    side=[H(-5, *_disc(True))],
)

# ---------------------------------------------------------------- Barkplate: a split log worn as a helm, a crest of root
HELMS['barkplate_helm'] = dict(
    legend={'B': (WOOD, 3), 'b': (WOOD, 2), 'd': (WOOD, 1), 'g': (DIRT, 1), 'W': (WOOD, 5), 'w': (WOOD, 4),
            'R': (KHAKI, 4), 'r': (KHAKI, 3), 'q': (KHAKI, 2), 'n': (INK, 1), 'M': (GRASS, 3)},
    up_sub={',': 'b', 'n': 'g'}, open={'down': (2, 5, 10, 11), 'side': (6, 5, 11, 11)},
    down=[H(-7,
            ".........R....r..........",
            "..........R..r..r........",
            "..........RRrr.r.........",
            "...........RRrq..........",
            "......wWWWWRRrwwwww......",
            ".....wWwwbwwwwbwwwwb..M..",
            ".....Bbgbbbbnbbbgbdd.bw..",
            ".....Bbgbbbbnbbbgbddbb...",
            ".....Bbbgbbbnbbgbbdd.....",
            ".....Bbbgbbbnbbgbbdd.....",
            ".....Bbgbbbnnnbbgbdd.....",
            ".....Bbgbbn,,,nbgbdd.....",
            ".....Bbgnnn,,,nnnbdd.....",
            ".....Bbn,,,,,,,,,ndd.....",
            ".....Bbn,,,,,,,,,ndd.....",
            ".....Bbgnnn,,,nnnbdd.....",
            ".....Bbgbbn,,,nbgbdd.....",
            ".....Bbbgbn,,,nbbgdd.....",
            "......ddddd,,,ddddd......")],
    side=[H(-7,
            "......R...r..............",
            ".......R..r..R...........",
            ".......RRrr.rR...........",
            "........RRRRRrq..........",
            "......wWWWWWWwwwww.......",
            ".....wWwwbwwwbwwwb.......",
            ".....Bbgbbbbgbbbdd.......",
            ".....Bbgbbbbgbbbdd.......",
            ".....Bbbgbbbbgbbdd.......",
            ".....Bbbgbbbbgbbdd.......",
            ".....Bbgbbbbgbbbnn.......",
            ".....Bbgbbbbgbn,,,.......",
            ".....Bbgbbbbnnn,,,.......",
            ".....Bbgbbbn,,,,,,.......",
            ".....Bbgbbbn,,,,,,.......",
            ".....Bbgbbbbnnn,,,.......",
            ".....Bbbgbbbbgn,,,.......",
            ".....Bbbgbbbbgn,,........",
            "......dddddddd...........")],
)

# ---------------------------------------------------------------- Gatewright: a mason's hood built as an arch, keystone proud of the crown, imposts at its foot
HELMS['gatewright_helm'] = dict(
    legend={'S': (STONE, 3), 's': (STONE, 2), 't': (STONE, 1), 'K': (BONE, 5), 'k': (BONE, 4), 'j': (BONE, 2),
            'v': (VOID, 4), 'n': (INK, 1)},
    up_sub={',': 's', 'n': 's'},
    down=[H(-6,
            "..........KKKKk..........",
            ".......SSSKKKKksss.......",
            ".....SSsssvKKkvssstt.....",
            "....SssssssKKkssssstt....",
            "....SssssssKkjssssstt....",
            "....Ssssssskkjssssstt....",
            "....Sssssnnkkjnnssstt....",
            "....Ssssn,,,j,,,nsstt....",
            "....Sssn,,,,v,,,,nstt....",
            "....Sssn,,,,,,,,,nstt....",
            "....Sssn,,,,,,,,,nstt....",
            "....Sssn,,,,,,,,,nstt....",
            "....Sssn,,,,,,,,,nstt....",
            "....Sssn,,,,,,,,,nstt....",
            "....Sssn,,,,,,,,,nstt....",
            "....Sssn,,,,,,,,,nstt....",
            "..SSSssn,,,,,,,,,nsttt...",
            "..Sssssnnnn,,,nnnnstttt..")],
    up=[H(-6,
          "..........KKKKk..........",
          ".......SSSKKKKksss.......",
          ".....SSsssvKKkvssstt.....",
          "....SssssssKKkssssstt....",
          "....SssssssKkjssssstt....",
          "....Ssssssskkjssssstt....",
          "....Sssssssskjssssstt....",
          "....Sssssssssvssssstt....",
          "....Ssssssssssssssstt....",
          "....Sssssssssvssssstt....",
          "....Ssssssssssssssstt....",
          "....Sssssssssvssssstt....",
          "....Ssssssssssssssstt....",
          "....Sssssssssvssssstt....",
          "....Ssssssssssssssstt....",
          "....Ssssssssssssssstt....",
          "..SSSsssssssssssssstttt..",
          "..Ssstttttttttttttttttt..")],
    side=[H(-6,
            "...............KKk.......",
            "......SSSSSSSSsKKk.......",
            "....SSsssssssssKKkt......",
            "....SsssssssssvKkjt......",
            "....SssssssssssKkjt......",
            "....Ssssssssssskkjt......",
            "....Sssssssssnnkkj.......",
            "....Sssssssn,,,,,j.......",
            "....Sssssssn,,,,,,.......",
            "....Sssssssn,,,,,,.......",
            "....Sssssssn,,,,,,.......",
            "....Sssssssn,,,,,,.......",
            "....Sssssssn,,,,,,.......",
            "....Sssssssn,,,,,,.......",
            "....Sssssssn,,,,,,.......",
            "....Sssssssn,,,,,,.......",
            "..SSSssssssn,,,,,,.......",
            "..Sssssssssssnnn.........")],
)

# ---------------------------------------------------------------- Chronicler: a gold circlet, a dial half day and half night, the gnomon standing on it
HELMS['chronicler_helm'] = dict(
    legend={'Y': (BRASS, 5), 'y': (BRASS, 4), 'c': (BRASS, 3), 'x': (BRASS, 2), 'k': (BRASS, 1),
            'i': (BLUE, 1), 'W': (EYEWHITE, 5)},
    down=[H(-5,
            "............Y............",
            "............Yx...........",
            "............Yx...........",
            "..........yyYxii.........",
            ".........yyyYxkii........",
            "........yycyyiikWi.......",
            ".....Yyykyykyykyykyx.....",
            ".....cxxxxxxxxxxxxxk.....")],
    up=[H(1,
          ".....Yyykyykyykyykyx.....",
          ".....cxxxxxxxxxxxxxk.....")],
    side=[H(-5,
            "...............Y.........",
            "...............Yx........",
            "...............Yx........",
            "..............yYxi.......",
            ".............yyYxii......",
            ".............ycyiiW......",
            ".....Yyykyykyykyyx.......",
            ".....cxxxxxxxxxxxk.......")],
)

# ---------------------------------------------------------------- Fallowfield: a veil of husk tied in a tuft, two dark hollows for eyes
_HUSK = ".....hHhjhhhjhhhjhjj....."
_HUSK_S = ".....hHhjhhhjhhhjj......."
HELMS['fallowfield_helm'] = dict(
    legend={'H': (STRAW, 5), 'h': (STRAW, 4), 'j': (KHAKI, 3), 'K': (BURLAP, 3), 'k': (BURLAP, 2), 'n': (INK, 1)},
    up_sub={'n': 'h'},
    down=[H(-7,
            ".........h..h..h.........",
            "..........h.H.h..........",
            "...........hHh...........",
            "...........kKk...........",
            ".........hHHhhhj.........",
            ".......hHHhhjhhhhjj......",
            "......hHhhjhhhjhhhjj.....",
            _HUSK, _HUSK, _HUSK, _HUSK, _HUSK, _HUSK,
            ".....hHhjnnhjhnnjhjj.....",
            ".....hHhjnnhjhnnjhjj.....",
            _HUSK, _HUSK, _HUSK,
            ".....hH.jh.hjh.hj.jj.....",
            "......h..h..j..h...j.....",
            ".........h..j..h.........")],
    side=[H(-7,
            "........h..h..h..........",
            ".........h.H.h...........",
            "..........hHh............",
            "..........kKk............",
            "........hHHhhhj..........",
            "......hHHhjhhhhjj........",
            ".....hHhhjhhhjhhjj.......",
            _HUSK_S, _HUSK_S, _HUSK_S, _HUSK_S, _HUSK_S, _HUSK_S,
            ".....hHhjhhhjhnnjj.......",
            ".....hHhjhhhjhnnjj.......",
            _HUSK_S, _HUSK_S, _HUSK_S,
            ".....hH.jh.hjh.hj........",
            "......h..h..j..h.........",
            ".........h..j............")],
)

# ---------------------------------------------------------------- Rootbound: a crown of living root, antlered, a teal light at the brow
HELMS['rootbound_helm'] = dict(
    legend={'R': (BONE, 4), 'r': (BONE, 3), 'q': (BONE, 2), 'T': (PORTAL, 5), 't': (PORTAL, 3)},
    up_sub={'T': 'r', 't': 'q'},
    down=[H(-7,
            "....R...............r....",
            "....R.R...........r.r....",
            "...Rr.R.....R.....r.rq...",
            "...R.Rr.R...R...r.rr.q...",
            "....RR..R..RRq..r..rq....",
            "....RRr.Rr.RTq.rr.rrq....",
            ".....RRrRRrRTTqrrqrq.....",
            ".....RrRrrRrTtrrqrqq.....",
            ".....rqrrqrrqrrqrrqq.....")],
    side=[H(-7,
            "...........R.............",
            "..........R....r.........",
            ".....r....Rr...r.........",
            "......r....R..r..q.......",
            "......rr...RRr...q.......",
            ".......rr..RRr..rq.......",
            ".....RRrRRrRRrqrrT.......",
            ".....RrRrrRrrqrrqT.......",
            ".....rqrrqrrqrrqqt.......")],
)
