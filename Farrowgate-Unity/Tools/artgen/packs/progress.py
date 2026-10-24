"""Progress: the icons for abilities, armor slots, weapon classes and boss
materials, and the two companions the summon abilities put in the world.

  icons   ab_*            one per ability (50): an object or a sign from the farm,
                          the mill, the chapel, the yards or the gate. Rank is
                          drawn by the game, never here.
          armor_*         the six armor slots, for pieces without their own picture
          weapon_*        the twelve weapon classes, on the diagonal like the
                          weapon icons in items.py
          <item id>       the crafting materials the bosses drop
  props   ab_wasp         the Tin Wasp (16 x 14, 4 frames of wing beat)
          ab_sentry       the Straw Sentry (28 x 36: at rest, recoiling)

Everything is a hand-placed template through one legend, the same idiom as
items.py: at 16 pixels every pixel is a decision. Every icon keeps one clear
pixel all round so its outline closes inside the cell. Tags share a colour,
not a shape: movement carries sky-blue streaks, critical a red mark, survival
a red heart or blood, ranged brass and gunsteel, melee tool steel on wood,
fortune brass, the gate its teal, fire and blasting ember.
"""
from core import *
from items import LEG, tpl

L = dict(LEG)
L.update({
    '0': (INK, 0),
    '1': (PORTAL, 1), '+': (PORTAL, 4),
    '5': (VOID, 2), '6': (VOID, 3), '7': (VOID, 4), '8': (VOID, 5), '9': (VOID, 1),
    '*': (EMBER, 4),
    '$': (BRASS, 4),
    '!': (RED, 5), ';': (RED, 1),
    ':': (STEEL, 1),
    '%': (SKIN, 3), '&': (SKIN, 2), '^': (SKIN, 4),
    '~': (BLUE, 5),
    'Z': (STRAW, 4),
    '@': (EYEWHITE, 3),
    '=': (GREEN, 5),
    '(': (DIRT, 2), ')': (DIRT, 3), '/': (DIRT, 4),
    '<': (OLIVE, 2), '>': (OLIVE, 3), '|': (OLIVE, 4),
    '[': (DENIM, 2), ']': (DENIM, 3), '{': (DENIM, 4),
    ',': (LINEN, 4),
})


def icon(name, rows):
    if len(rows) != 16 or any(len(r) != 16 for r in rows):
        bad = [(i, len(r)) for i, r in enumerate(rows) if len(r) != 16]
        raise ValueError('icon %s is not 16 x 16: %d rows, bad rows %s' % (name, len(rows), bad))
    for r in rows:
        for ch in r:
            if ch != '.' and ch not in L:
                raise ValueError('icon %s uses unknown legend key %r' % (name, ch))
    return tpl(rows, L, pad=0)


def part(rows, outline=True):
    """A piece smaller than the cell, outlined by itself so that two of them
    can overlap and still be told apart."""
    return tpl(rows, L, outline=outline, pad=1)


def cell():
    return Buf(16, 16)


# =============================================================== abilities

AB = {}

# a bare arm flexed, sleeve rolled
AB['ab_farmhands_arm'] = [
    "................",
    ".........^^^^^..",
    "........^%%%%%&.",
    "........^%&%&%&.",
    "........^%%%%&&.",
    ".........^%%%&..",
    ".........^%%&...",
    "....^^^^.^%%&...",
    "...^%%%%^^%%%&..",
    "..^%%^%%%%%%%&..",
    ".I,%%%%%%%%%&&..",
    ".IA,%%%%%%&&&...",
    ".IAA,&&&&&&.....",
    "..aAAa..........",
    "...aaa..........",
    "................"]

# a pistol held level in a fist
AB['ab_steady_hands'] = [
    "................",
    "..t.........t...",
    ".tttttttttttttt.",
    ".SSSSSSSSSSSSSs.",
    ".sSSsssssssSSs..",
    "..^^^^DdddD.....",
    ".^%%%^^^D.d.....",
    ".^%%%&&&dd......",
    ".^%%%^^^........",
    ".^%%%&&&........",
    ".^%%%^^&........",
    "..^%%%&&........",
    ".I,AAAAa........",
    ".IAAAAaa........",
    "..aaaa..........",
    "................"]

# a heart sewn into a second skin of hide
AB['ab_thick_skin'] = [
    "................",
    "...mmm....mmm...",
    "..mLLLm..mLLLl..",
    ".mLIqqLmmLqqILl.",
    ".mLqRRLLLLRRrLl.",
    ".mIqR!qLLqRRrLl.",
    ".mLqR!RqqRRRrIl.",
    ".mLLrRRRRRRrLLl.",
    "..mILrRRRRrLLl..",
    "...mLLRRRRLIl...",
    "....mLrRRrLl....",
    ".....mLrrLl.....",
    "......LLLI......",
    "......mLLl......",
    ".......ll.......",
    "................"]

# a work boot with a wing at the heel
AB['ab_fleet_foot'] = [
    "................",
    "..I,............",
    ".I,,..mmmm......",
    "..I,,amLLl......",
    ".I,,,,mLLl......",
    "..aI,,mLLl......",
    "...a,,mLLl......",
    "....aamLLLm.....",
    "......mLLLLmm...",
    "..~~..mLLLLLLm..",
    "......mLLLLLLl..",
    ".~~~~.ddddddddd.",
    "......dd.dddddd.",
    "..~~............",
    "................",
    "................"]

# a rifle laid across a sandbag
AB['ab_bench_rest'] = [
    "................",
    "................",
    "................",
    ".............t..",
    ".xx..tttttttttt.",
    ".xWWxSSSSSSSSSs.",
    ".xWWWWxDdwww....",
    ".wWWw..d........",
    "..ww.44444444...",
    "....43333333334.",
    "...433323333332.",
    "...433333323332.",
    "...433333333332.",
    "....23333233322.",
    ".....222222222..",
    "................"]

# an open eye, the iris red, a glint beside it
AB['ab_keen_eye'] = [
    "................",
    ".............g..",
    "............gBg.",
    ".....000000..g..",
    "...00@@@@@@0....",
    "..0@@@qRRr@@0...",
    ".0@@@qRRRRr@@0..",
    ".@@@@R!00RR@@@0.",
    ".@@@@RR00RR@@a..",
    "..@@@rRRRRr@a...",
    "...@@@rRRr@a....",
    ".....@@aaaa.....",
    "................",
    "................",
    "................",
    "................"]

# a heart with a breeze curling round it and a leaf carried along
AB['ab_second_wind'] = [
    "................",
    "..........~~~...",
    ".........~...~..",
    "..qqq..qqq.~.~..",
    ".qR!RqqRRRr..~..",
    ".qR!RRRRRRr..~..",
    ".qRRRRRRRRr..~..",
    ".qRRRRRRRRr.~...",
    "..rRRRRRRr.~....",
    "...rRRRRr.~..h..",
    "....rRRr.~..hNn.",
    ".v...rr.~....n..",
    "..v~...~........",
    "....~~~...v~~~..",
    "................",
    "................"]

# a barrel rolling on its side
AB['ab_tumbler'] = [
    "................",
    "................",
    "................",
    "......xxxxxxx...",
    "....xxWWWtWWtw..",
    "...xWxxWWsWWsWw.",
    ".~.xWWwxxtxxtxw.",
    "...xWWwWWsWWsWw.",
    ".~~xWWwxxtxxtxw.",
    "...xWWwWWsWWsWw.",
    ".~.wWwwwwswwsw..",
    "....wwwwwwwww...",
    "................",
    "..~~~~..~~......",
    "................",
    "................"]

# a fist with three rounds ready between the knuckles
AB['ab_quick_hands'] = [
    "................",
    "...t...t...t....",
    "..tSs.tSs.tSs...",
    "..gBb.gBb.gBb...",
    "..gBb.gBb.gBb...",
    "..gBb.gBb.gBb...",
    "..^^^^^^^^^^^^..",
    ".^%%%^%%%^%%%^&.",
    ".^%%%&%%%&%%%&&.",
    ".^%%%&%%%&%%%&&.",
    ".^^%%%%%%%%%%%&.",
    ".^%%%%%%%%%%%&&.",
    "..^%%&&%%%%%&&..",
    "...&&&%%%%%&&...",
    "......&&&&&.....",
    "................"]

# a sledge at the end of its swing
AB['ab_staggering_blow'] = [
    "................",
    ".....tt.........",
    "....tTSt........",
    "...tTSSSt....I..",
    "...sSSSSSt......",
    "....sSSSSSt.....",
    ".....sSSSSSt.II.",
    "......xsSSSSt...",
    ".....xWwsSSs....",
    "....xWw..ss..I..",
    "...xWw..........",
    "..xWw...........",
    ".xWw............",
    ".ww.............",
    "................",
    "................"]

# a tied purse of tallies, one rolled out
AB['ab_tally_sense'] = [
    "................",
    "....mm..mm......",
    "...mLLmmLLl.....",
    "....mLLLLl......",
    ".....yYYy.......",
    "....mLLLLl......",
    "...mLLLLLLl.....",
    "..mLLLLLLLLl....",
    ".mLLLLgBLLLLl...",
    ".mLLLgBBbLLLl...",
    ".mLLLgBBbLLLl...",
    ".mLLLLbbLLLlggg.",
    "..mLLLLLLLlgBBb.",
    "...llllllllgBBb.",
    "...........bbb..",
    "................"]

# a saw-backed knife, the edge red
AB['ab_cruel_edge'] = [
    "................",
    "............tT..",
    "...........tSSq.",
    "..........tSSqR.",
    ".........tSSSq..",
    "........tSSSqR..",
    ".......tSSSSq...",
    "......tSSSSqR...",
    ".....tSSSSq.....",
    "....bSSSSqR.....",
    "...mLbSSq...q...",
    "..mLLlb....qRr..",
    ".mLLl......rRr..",
    ".LLl........r...",
    ".ll.............",
    "................"]

# a tin with the lid peeled back
AB['ab_tin_opener'] = [
    "................",
    "..........tTt...",
    ".........tTSSs..",
    "........tTSSSs..",
    "........TSSSs...",
    "....tttttSSs....",
    "...tddddddsSt...",
    "...tSddddddSs...",
    "...tTSSSSSSSs...",
    "...RRRRRRRRRr...",
    "...qRRIIRRRRr...",
    "...qRRIIRRRRr...",
    "...RRRRRRRRRr...",
    "...tTSSSSSSSs...",
    "....sssssssss...",
    "................"]

# a jerkin bound across with briar
AB['ab_briar_coat'] = [
    "................",
    "...q.||..||.q...",
    "..qw>>||||>>wq..",
    "..|>>>>||>>>><..",
    "..|wW>><.>>>><..",
    "..|qwW><.>>q><..",
    "..|>>wWq.>wW><..",
    "..|>q>wW<wW>><..",
    "..|>>>>wWWq>><..",
    "..|>>>qwW>>>><..",
    "..|>>wWW>>>>><..",
    "..|>wW><.>>>><..",
    "...<<<<...<<<...",
    "................",
    "................",
    "................"]

# a forearm cut across and running
AB['ab_open_vein'] = [
    "................",
    "................",
    "...........^^^..",
    ".IA^^^^^^^^%%%&.",
    ".IA%%%;r%%%%%%&.",
    ".IA%%%%;R!%%%%&.",
    ".IA%%%%%;RRr%%&.",
    ".Ia%&&&&&R;rR&&.",
    ".aa&&&&&&R&&R&..",
    ".........R..R...",
    "........qRr.R...",
    "........rRr.r...",
    ".........r.qRr..",
    "...........rRr..",
    "............r...",
    "................"]

# a brass horseshoe, heels up
AB['ab_lucky_find'] = [
    "................",
    ".ggg.......ggg..",
    ".gBBb.....gBBb..",
    ".gdBb..I..gBdb..",
    ".gBBb.III.gBBb..",
    ".gBBb..I..gBBb..",
    ".gdBBb...gBBdb..",
    ".gBBBb...gBBBb..",
    "..gBBBb.gBBBb...",
    "..gBdBBgBBdBb...",
    "...gBBBBBBBb....",
    "...bBBdBdBBb....",
    "....bbbbbbb.....",
    "................",
    "................",
    "................"]

# a straw butt on its legs, struck dead centre
AB['ab_marksmans_patience'] = [
    "................",
    ".....,,,,,,.....",
    "...,,AAAAAA,a...",
    "..,AAqRRRRqAAa..",
    "..,AqRAAAARrAa..",
    ".,AqRAAqqAARrAa.",
    ".,ARAAqRRrAARAa.",
    ".,ARAAR00rAARAa.",
    ".,ARAArRRrAARAa.",
    ".,AqRAArrAARrAa.",
    "..,ArRAAAARrAa..",
    "..,AArRRRRrAAa..",
    "...aaAAAAAAaa...",
    "....wxaaaaWw....",
    "...wx......Ww...",
    "................"]

# a full magazine, the top round tipped red
AB['ab_opening_shot'] = [
    "................",
    "................",
    "..ggggggg!q.....",
    ".gBBBBBBBqRr....",
    ".tbbbbbbbrr.....",
    ".tSSSSSSSSs.....",
    ".tSsSSSSsSs.....",
    "..tSsSSSSsSs....",
    "..tSsSSSSsSs....",
    "...tSsSSSSsSs...",
    "...tSsSSSSsSs...",
    "....tSsSSSSsSs..",
    "....tSsSSSSsSs..",
    "....tttttttttt..",
    "....sssssssssss.",
    "................"]

# a plank shield banded in iron with a tally for a boss
AB['ab_hard_bargain'] = [
    "................",
    "..tttttttttttt..",
    ".tSxWWxWWxWWwSs.",
    ".tSxWWxWWxWWwSs.",
    ".tSSSSSSSSSSSSs.",
    ".tSxWWgggWWWwSs.",
    ".tSxWgBBBbWWwSs.",
    ".tSxWgBBBbWWwSs.",
    ".tSxWWbbbWWWwSs.",
    ".tSSSSSSSSSSSSs.",
    "..tSxWxWWxWwSs..",
    "..tSxWxWWxWwSs..",
    "...tSxxWWxwSs...",
    "....tSSSSSSs....",
    ".....ssssss.....",
    "................"]

# a bullet and the wake behind it
AB['ab_slipstream'] = [
    "................",
    "................",
    "................",
    "....vv~~~~......",
    "................",
    "........gggtt...",
    ".......gBBBSSt..",
    ".v~~~~.gB$BSSSt.",
    ".......gBBBSSs..",
    "........bbbss...",
    "................",
    "..vv~~~~~.......",
    "................",
    "................",
    "................",
    "................"]

# a cartridge with its bullet alight
AB['ab_ember_rounds'] = [
    "................",
    "......f.........",
    ".....fF..f......",
    "....fFF.fF......",
    "....F*FoOFf.....",
    "...fF*oOOpFf....",
    "...F*GoOOpG*F...",
    "...F*GoOOpG*F...",
    "...fF*oOOp*Ff...",
    "....fgBBBBbf....",
    ".....gBBBBb.....",
    ".....gB$BBb.....",
    ".....gBBBBb.....",
    ".....gBBBBb.....",
    ".....bbbbbb.....",
    "................"]

# a cartridge with a green bullet, dripping
AB['ab_venom_rounds'] = [
    "................",
    ".......hh.......",
    "......hNNn......",
    "......=NNn......",
    "......hNNn......",
    ".....hNNNNn.....",
    ".....gNBBNb.....",
    ".....gNBBbb..h..",
    ".....gBBBBb.hNn.",
    ".....gB$BBb.hNn.",
    ".....gBBBBb..n..",
    ".....gBBBBb.....",
    "..hh.bbbbbb.....",
    ".hNNNNNNNNNn....",
    "..nnnnnnnnn.....",
    "................"]

# one blade and the two places it has just been
AB['ab_flurry'] = [
    "................",
    "..I.............",
    ".I~I......II....",
    ".I~I.....I~~I...",
    ".I~I....I~~I....",
    ".I~I...I~~I.....",
    ".I~I..I~~I......",
    ".I~I.I~~I.......",
    ".I~II~~I........",
    ".I~I~~I..ttttt..",
    ".I~~~ItttSSSSSt.",
    ".xWwtttSSSSSSs..",
    ".WWxSSSSSssss...",
    ".Ww.ssss........",
    ".w..............",
    "................"]

# a forked hazel rod dipping toward something bright
AB['ab_dowser'] = [
    "................",
    ".xx.........xx..",
    ".xWw.......xWw..",
    "..xWw.....xWw...",
    "...xWw...xWw....",
    "....xWw.xWw.....",
    ".....xWxWw......",
    "......xWw.......",
    "......xWw.......",
    "......xWw.......",
    "......xWw.......",
    "...g..xww..g....",
    "....B..w..B.....",
    "..g..B.g.B..g...",
    ".......B........",
    "................"]

# a tusked skull with a knife left in the crown
AB['ab_giant_killer'] = [
    "................",
    ".......gb.......",
    ".......qr.......",
    "....iiibbiii....",
    "...iCCCSsCCCc...",
    "..iCCCCCsCCCCc..",
    "..iCCCCCCCCCCc..",
    "..iC00CCCC00Cc..",
    "..iC0R0CC0R0Cc..",
    "..iCC00CC00CCc..",
    "...cCCC00CCCc...",
    ".C..cCCCCCCc..C.",
    ".iC.cC0C0C0c.Cc.",
    "..iCcC0C0C0cCc..",
    "...cc.cccc.cc...",
    "................"]

# a shield of rootglass with one vein in it
AB['ab_rootglass_skin'] = [
    "................",
    ".PPPPPPPPPPPPPP.",
    ".P++++++JJJJJJj.",
    ".P+I++++JJJJJJj.",
    ".P++++++JJJJ1Jj.",
    ".P++++++JJJ1JJj.",
    ".P++++++JJ1JJjj.",
    "..P+++++J1JJjj..",
    "..P+++++JJ1Jjj..",
    "...P++++JJJjj...",
    "...P++++JJjj....",
    "....P+++Jjj.....",
    ".....P++jj......",
    "......P+j.......",
    ".......1........",
    "................"]

# a flask catching a drop
AB['ab_bloodletters_trick'] = [
    "................",
    ".......q........",
    "......qRr.......",
    "......qRr.......",
    ".......r........",
    "................",
    ".....IttttS.....",
    "......I~~s......",
    "......I~~s......",
    ".....I~~~~s.....",
    "....I~qqqq~s....",
    "...I~qRRRRr~s...",
    "...IqR!RRRRrs...",
    "....sqRRRRrs....",
    ".....ssssss.....",
    "................"]

BALE = ["..ZZZZZ..",
        ".ZYYYYYy.",
        "ZYywwwYYy",
        "ZYwYYYwYy",
        "ZYwYwYwYy",
        "ZYwYwwYYy",
        "ZYYwYYYYy",
        ".yYYwwwy.",
        "..yyyyy.."]


def double_roll():
    b = cell()
    b.blit(part(BALE), dx=0, dy=0)
    b.blit(part(BALE), dx=5, dy=5)
    b.stamp(1, 11, ["~~~", "...", ".~~"], L)
    return b


# an orchard apple, the bullet already out the far side
AB['ab_through_and_through'] = [
    "................",
    "................",
    "......hNw.......",
    "...qqq.wqq......",
    "..qRRRqwRRr.....",
    ".qR!RRRRRRr.q...",
    ".qR!RRRRRRr.gtt.",
    ".,,0RRRRR0,gBSS.",
    ".qRRRRRRRRr.bss.",
    ".qRRRRRRRRr.q...",
    "..rRRRRRRr......",
    "..rRRrrRRr......",
    "...rr..rr.......",
    "................",
    "................",
    "................"]

# a cartridge with a fork of lightning through it
AB['ab_storm_rounds'] = [
    "................",
    "..........~I....",
    ".........~I.....",
    "........~I......",
    ".......~III~....",
    ".........~I.....",
    "..ggggggg~Itt...",
    ".gBBBBBB~IBSSt..",
    ".gB$BBB~IBBSSSt.",
    ".gBBBB~IIIBSSs..",
    "..bbbbbb~Ibss...",
    ".......~I.......",
    "......~I........",
    ".....~I.........",
    "....~...........",
    "................"]

# a scythe, the blade wet, and a drop
AB['ab_reapers_due'] = [
    "................",
    "....ttttttt.....",
    "..ttSSSSSSSSt...",
    ".tSSqqqqqqSSSxw.",
    ".tSq......qSxWw.",
    ".sq........xWw..",
    ".s........xWw...",
    ".........xWw....",
    "........xWw.....",
    ".......xWw..q...",
    "......xWw..qRr..",
    ".....xWw..qRRRr.",
    "....xWw...rRRRr.",
    "...xWw.....rrr..",
    "...ww...........",
    "................"]

# a broad axe sunk in the block
AB['ab_executioner'] = [
    "................",
    "............xx..",
    "...........xWw..",
    "...tt.....xWw...",
    "..tTSt...xWw....",
    ".tTSSSt.xWw.....",
    ".tSSSSStWw......",
    ".qSSSSSSw.......",
    ".qRsSSSs........",
    ".qRsSSs.xxxx....",
    "..qRss.xWWWWxx..",
    ".xWWrWWWwwWWWWw.",
    ".xWwwWWWWWWwwWw.",
    ".xWWWWwwwwWWWWw.",
    ".wwwwwwwwwwwwww.",
    "................"]

# the stone arch, the gate lit, a heart kept inside
AB['ab_archs_favor'] = [
    "................",
    "....HHHHHHHH....",
    "...HQQQQQQQQV...",
    "..HQQV++++VQQV..",
    "..HQV++PP++VQV..",
    ".HQV+JqqJqqJVQV.",
    ".HQVJqRRqRRrVQV.",
    ".HQVJqRRRRRrVQV.",
    ".HQVJJrRRRrJVQV.",
    ".HQVJJJrRrJJVQV.",
    ".HQVjJJJrJJjVQV.",
    ".HQVjjJJJJjjVQV.",
    ".HQVjjjJJjjjVQV.",
    ".HQVjjjjjjjjVQV.",
    ".VVV11111111VVV.",
    "................"]

# a plunger box with a live spark at the terminal
AB['ab_blasting_caps'] = [
    "................",
    "..dDDDDDDDd.....",
    "..dddDDdddd.....",
    ".....sS.........",
    ".....sS.........",
    ".xxxxxxxxxxx....",
    ".xWWWWWWWWWw....",
    ".xWRRWWWWWWw.G..",
    ".xWRRWWWWWbkG*G.",
    ".xWWWWWWWWWw.G..",
    ".xWxxxxxxxWw....",
    ".xWWWWWWWWWw....",
    ".wwwwwwwwwww....",
    "................",
    "................",
    "................"]

# a maul coming down on ground that splits and glows
AB['ab_earthbreaker'] = [
    "................",
    ".......xW.......",
    ".......xW.......",
    "....ttttttt.....",
    "....tSSSSSs.....",
    "..H.sSSSSSs.Q...",
    ".HQV.G.*.G.HQV..",
    "..V.HH*G*HH.V...",
    "..HHQQfG*QQHH...",
    ".HQQQQVG*fQQQV..",
    ".HQVQQQf*GQQVQV.",
    ".QQQQQQV*GfQQQV.",
    ".QQVQQQQVfGQVVV.",
    "..VVVVVVVfVVVV..",
    "................",
    "................"]

GATE = [".+PP+.",
        "+J99J+",
        "PJ99Jj",
        "PJ99Jj",
        "PJ99Jj",
        "PJ99Jj",
        "+J99Jj",
        ".jJJj."]


def blink():
    b = cell()
    b.blit(part(GATE), dx=0, dy=6)
    b.blit(part(GATE), dx=8, dy=0)
    for x, y, s in ((4, 10, 4), (5, 9, 5), (7, 8, 5), (8, 7, 5), (10, 5, 5), (11, 4, 4)):
        b.px(x, y, BLUE, s)
    return b


# a glass dome over a small figure, a shot dying on it
AB['ab_bulwark'] = [
    "................",
    "............G...",
    "......~~~~~G*G..",
    "....~~vvvvv~G...",
    "...~vvI~vvvvU...",
    "..~vvI~vvvvvUU..",
    "..~vI~vvvvvvvU..",
    ".~vv~vvv%%vvvUu.",
    ".~vvvvvv&%vvvUu.",
    ".~vvvvvRRRRvvUu.",
    ".~vvvvvRRRRvvUu.",
    ".~vvvvv[[[[vUUu.",
    ".~vvvvv[vv[vUUu.",
    ".QQQQQQdQQdQQQV.",
    "................",
    "................"]

AB['ab_hemorrhage'] = [
    "................",
    ".......q........",
    "......qRr.......",
    "......qRr.....q.",
    ".q...qRRRr...qRr",
    "qRr..qRRRr...rRr",
    "rRr.qR!RRRr...r.",
    ".r..qR!RRRr.....",
    "...qR!RRRRRr....",
    "...qRRRRRRRr..;.",
    "...qRRRRRRRr....",
    ".;..rRRRRRr.....",
    ".....rrrrr...q..",
    "..q.........qRr.",
    ".qRr.........r..",
    "..r............."]

# a bull, head on, eyes lit
AB['ab_berserk'] = [
    "................",
    "................",
    ".C............C.",
    ".iC..........Cc.",
    ".iCC.oooooo.CCc.",
    "..cCCOOOOOOCCc..",
    "..OoOOOOOOOOoO..",
    ".OOoOOOOOOOOoOO.",
    "...oG;OOOO;GO...",
    "...oOOOOOOOOo...",
    "...oOOOOOOOOo...",
    "....oOLLLLOo....",
    "....lL0LL0Ll....",
    "....lLgLLgLl....",
    ".....llggll.....",
    "................"]

# a sack face under a straw hat
AB['ab_straw_sentry'] = [
    "................",
    "......lLLl......",
    ".....lLLLLl.....",
    "...mmmbbbbmmm...",
    ".mLLLLLLLLLLLLl.",
    "..ll44444444ll..",
    "..z.43333332.z..",
    ".zY.43033032.Yz.",
    "..y.43333332.y..",
    "....43000032....",
    "....43333322....",
    ".....222222.....",
    "..zYyRRRRRRyYz..",
    ".zY.xWWWWWWw.Yz.",
    "......xWw.......",
    "................"]

# a brass wasp with a winding key in its back
AB['ab_tin_wasp'] = [
    "................",
    ".......tT..sS...",
    "......tTTtsSSs..",
    "......tTTSSSs...",
    ".g.g...tTSSs....",
    ".ggg....tSs..k..",
    "..b......s..k...",
    "..gdgd..gggk....",
    ".gBdBdggBBBBgg..",
    ".TBdBdBBB$BB0Bg.",
    "..bdBdb.bBBbBBb.",
    "...dbd...bbbb...",
    "....k.k..k......",
    "...k..k...k.....",
    "................",
    "................"]

# a rootglass hourglass with the sand hung in the neck
AB['ab_still_moment'] = [
    "................",
    "..xxxxxxxxxxxx..",
    "..wWWWWWWWWWWw..",
    "...P+zzzzzJj....",
    "....+zYYYyj.....",
    ".....+zYyj......",
    "......+Yj.......",
    ".......z........",
    "......+Jj.......",
    ".....+JzJj......",
    "....+JJJJJj.....",
    "...P+JzJyJJj....",
    "...P+YYYYYyj....",
    "..xxxxxxxxxxxx..",
    "..wWWWWWWWWWWw..",
    "................"]

# a gate opening overhead, fire coming down on the mark
AB['ab_gate_strike'] = [
    "................",
    "...+PPPP+.......",
    "..PJ9999JP......",
    ".+J995999Jj.....",
    "..jJ9999Jj......",
    "...jj*JJj.......",
    ".....f*f........",
    "......f*f.......",
    ".......f*Ff.....",
    "........FG*F....",
    "........*GG*f...",
    ".........F*Ff...",
    ".....R.....f..R.",
    "......rR.....Rr.",
    "........rRRRr...",
    "................"]

CYL = ["...tttt...",
       ".tSSgBSSs.",
       "tgBSBbSgBs",
       "tBbSSSSBbs",
       "tSSS:tSSSs",
       "tSSSs:SSSs",
       "tgBSSSSgBs",
       "tBbSgBSBbs",
       ".sSSBbSSs.",
       "...ssss..."]

CYL_ECHO = ["...PPPP...",
            ".P++11+++.",
            "P11+11+11J",
            "P11++++11J",
            "P++++++++J",
            "P++++++++J",
            "P11++++11J",
            "P11+11+11J",
            ".J++11+JJ.",
            "...JJJJ..."]


def echo_chamber():
    b = cell()
    b.blit(part(CYL_ECHO), dx=0, dy=0)
    b.blit(part(CYL), dx=4, dy=4)
    return b


DROP = ["...q...",
        "...q...",
        "..qRr..",
        "..qRr..",
        ".qRRRr.",
        ".q!RRr.",
        "qR!RRRr",
        "qRRRRRr",
        ".rRRRr.",
        "..rrr.."]

DROP_BACK = ["..r..",
             "..r..",
             ".rRr.",
             ".rRr.",
             "rRRRr",
             "rRRR;",
             "rRRR;",
             ".;;;."]


def hemorrhage():
    b = cell()
    b.blit(part(DROP_BACK), dx=0, dy=0)
    b.blit(part(DROP_BACK), dx=9, dy=1)
    b.blit(part(DROP), dx=3, dy=4)
    return b


RING_S = ["..tttt..",
          ".tSSSSs.",
          "tSs..sSs",
          "tS....Ss",
          "tS....Ss",
          "tSs..sSs",
          ".sSSSSs.",
          "..ssss.."]

RING_F = ["..GGGG..",
          ".G****F.",
          "G*F..F*F",
          "G*....*f",
          "G*....Ff",
          "*FF..fFf",
          ".FFFFff.",
          "..ffff.."]


def chain_reaction():
    b = cell()
    b.blit(part(RING_S), dx=0, dy=6)
    b.blit(part(RING_F), dx=6, dy=6)
    b.stamp(7, 1, [".f...f..",
                   ".Ff.fF..",
                   "fF*fF*f.",
                   "F*GF*GF.",
                   "F*G**G*f",
                   ".F*GG*Ff",
                   "..F**F.."], L)
    return b


AB['ab_chain_reaction'] = [
    "................",
    ".......f........",
    "......fF..f.....",
    "......F*f.F.....",
    ".....fF*FfFf....",
    ".....F*G*F*F....",
    ".....F*GG*GF....",
    ".tttt.F*GG*.tttt",
    "tSssStfFG*FtSssS",
    "tSF*GGGGGGGG*FSs",
    "tSttSsfFFFftSttS",
    ".ssss..ff...ssss",
    "......G....G....",
    "....G....*......",
    "................",
    "................"]

# a slab propped on a stick over the bait
AB['ab_deadfall'] = [
    "................",
    "..........HHHH..",
    "........HHQQQQV.",
    "......HHQQQQQQV.",
    "....HHQQQQQQQVV.",
    "...HQQQQQQQVVV..",
    "..HQQQQQQVVVx...",
    ".HQQQQQVVV.xw...",
    ".HQQQVVV...xw...",
    ".HQQVV....xw....",
    ".QVV..qR..xw....",
    ".VV...rr.xw.....",
    ".........xw.....",
    "./))))))))))))).",
    "................",
    "................"]

# a heart of the void with a rift opening in it
AB['ab_void_heart'] = [
    "................",
    "...77....77.....",
    "..766677.7665...",
    ".766666P6666659.",
    ".76666+0+666559.",
    ".7666+P0P+66559.",
    "..766+P0P+6559..",
    "..7666+0+6655...",
    "...7666P66659...",
    "....766666559...",
    ".....6666559....",
    ".....766555.....",
    "......76559.....",
    ".......759......",
    "........9.......",
    "................"]

# you, and the one the Rootbed grew behind you
AB['ab_regrown_twin'] = [
    "................",
    "...++++.........",
    "..+JJJJj..ZZZ...",
    "..+JJJJj.ZYYYy..",
    "..+J1J1jZYYYYYy.",
    "..+JJJJj.^%%%&..",
    "...jJJj..^0%0&..",
    "..++jj++.^%%%&..",
    ".+JJJJJJj.&%%...",
    ".+JJJJJJ]{{&&{].",
    ".+JJ1JJ]{]]]]][.",
    ".+JJJ1J]{]]]]][.",
    ".+JJJJJ]{]]]]][.",
    "..jjjjj[[[[[[[..",
    "................",
    "................"]

# the Tallyman's counting frame, the last bead red
AB['ab_the_long_count'] = [
    "................",
    ".xxxxxxxxxxxxxx.",
    ".xWWWWWWWWWWWWw.",
    ".xWDDDDDDDDDDWw.",
    ".xWgBsgBgBssssw.",
    ".xWbbDbbbbDDDDw.",
    ".xWDDDDDDDDDDWw.",
    ".xWsssgBssgBgBw.",
    ".xWDDDbbDDbbbbw.",
    ".xWDDDDDDDDDDWw.",
    ".xWgBgBgBsssq!w.",
    ".xWbbbbbbDDDrRw.",
    ".xWDDDDDDDDDDWw.",
    ".xWWWWWWWWWWWWw.",
    ".wwwwwwwwwwwwww.",
    "................"]

# a ledger page going blank under the quill
AB['ab_unwritten'] = [
    "................",
    ".............v..",
    ".IIIIIIIIII.vUu.",
    ".IAAAAAAAAAvUUu.",
    ".IAdddddAAvUUu..",
    ".IAAAAAAAvUUu...",
    ".IAddAAAvUUua...",
    ".IAAAAAAIUuAa...",
    ".IAdAAAIkAAAa...",
    ".IAAAAkAAAAAa...",
    ".IAqAqAAAAAAa...",
    ".IAqRrAAAAAPa...",
    ".IAArAAAA+AP....",
    "..aaaaaaa.+..P..",
    "...........P....",
    "................"]

AB_CODE = {
    'ab_double_roll': double_roll,
    'ab_blink': blink,
    'ab_echo_chamber': echo_chamber,
    'ab_hemorrhage': hemorrhage,
    'ab_chain_reaction': chain_reaction,
}

AB_ORDER = [
    'ab_farmhands_arm', 'ab_steady_hands', 'ab_thick_skin', 'ab_fleet_foot', 'ab_bench_rest',
    'ab_keen_eye', 'ab_second_wind', 'ab_tumbler', 'ab_quick_hands', 'ab_staggering_blow',
    'ab_tally_sense', 'ab_cruel_edge', 'ab_tin_opener', 'ab_briar_coat', 'ab_open_vein',
    'ab_lucky_find', 'ab_marksmans_patience', 'ab_opening_shot', 'ab_hard_bargain', 'ab_slipstream',
    'ab_ember_rounds', 'ab_venom_rounds', 'ab_flurry', 'ab_dowser', 'ab_giant_killer',
    'ab_rootglass_skin', 'ab_bloodletters_trick', 'ab_double_roll', 'ab_through_and_through',
    'ab_storm_rounds', 'ab_reapers_due', 'ab_executioner', 'ab_archs_favor', 'ab_blasting_caps',
    'ab_earthbreaker', 'ab_blink', 'ab_bulwark', 'ab_hemorrhage', 'ab_berserk', 'ab_straw_sentry',
    'ab_tin_wasp', 'ab_still_moment', 'ab_gate_strike', 'ab_echo_chamber', 'ab_chain_reaction',
    'ab_deadfall', 'ab_void_heart', 'ab_regrown_twin', 'ab_the_long_count', 'ab_unwritten',
]

# =============================================================== armor slots
# Shown for any piece without a picture of its own, so they are plain on
# purpose: worn steel, hide and denim, nothing a real piece would be dyed.

ARMOR = {}

# a brimmed steel helmet with a chin strap
ARMOR['armor_helmet'] = [
    "................",
    "................",
    "......tttt......",
    "....ttTSSSSs....",
    "...tTTSSSSSSs...",
    "...tTSSSSSSSs...",
    "..tTSSSSSSSSSs..",
    "..tSSSSSSSSSSs..",
    "..ssssssssssss..",
    ".tTSSSSSSSSSSSs.",
    "..ssssssssssss..",
    "....l......l....",
    "....lL....Ll....",
    ".....lL..Ll.....",
    "......lbbl......",
    "................"]

# a plain cuirass on its shoulder straps
ARMOR['armor_chest'] = [
    "................",
    "...mL......Ll...",
    "...mL......Ll...",
    "..ttSt....tSss..",
    ".tTSSSttttSSSSs.",
    ".tTSSSSSSSSSSSs.",
    ".tTSSSSStSSSSSs.",
    "..tTSSSStSSSSs..",
    "..tTSSSStSSSSs..",
    "...tSSSStSSSs...",
    "...tSSSStSSSs...",
    "...tSSSSSSSSs...",
    "...LLLLgbLLLl...",
    "...tSSSSSSSSs...",
    "....ssssssss....",
    "................"]

# one work glove, cuff down
ARMOR['armor_gloves'] = [
    "................",
    "......m.m.m.....",
    ".....mLmLmLm.m..",
    ".....mLmLmLmmLl.",
    ".....mLmLmLmmLl.",
    ".....mLLLLLLmLl.",
    "..mm.mLLLLLLLLl.",
    ".mLLmmLLLLLLLLl.",
    ".mLLLLLLLLLLLLl.",
    "..mLLLLLLLLLLl..",
    "...mLLLLLLLLl...",
    "....lLLLLLLl....",
    "....MMMMMMMM....",
    "...MEEEEEEEEX...",
    "...XXXXXXXXXX...",
    "................"]

# patched denim trousers
ARMOR['armor_pants'] = [
    "................",
    "...dddddddddd...",
    "...dDDgbDDDDd...",
    "...{]]]]]]]]]...",
    "...{]]]]]]]][...",
    "...{]]]][]]][...",
    "...{]]]].]]][...",
    "...{]]][.{]][...",
    "...{]]][.{]][...",
    "...{EE][.{EE[...",
    "...{EE][.{EE[...",
    "...{]]][.{]][...",
    "...{]]][.{]][...",
    "...{]]][.{]][...",
    "...[[[[[.[[[[...",
    "................"]

# a pair of capped boots
ARMOR['armor_boots'] = [
    "................",
    "......mmmmm.....",
    "......mLLLl.....",
    ".mmmmmmLLLl.....",
    ".mLLLlmLgLl.....",
    ".mLLLlmLLLl.....",
    ".mLgLlmLLLlm....",
    ".mLLLlmLLLLLtt..",
    ".mLgLlmLLLLLSSs.",
    ".mLLLlddddddddd.",
    ".mLLLLLmtt......",
    ".mLLLLLLSSs.....",
    ".dddddddddd.....",
    ".ddd.dddddd.....",
    "................",
    "................"]

# a rootglass charm on a cord
ARMOR['armor_accessory'] = [
    "................",
    "....lllllll.....",
    "...l.......l....",
    "..l.........l...",
    "..l.........l...",
    "..l.........l...",
    "...l.......l....",
    "....l.....l.....",
    ".....l...l......",
    "......lgl.......",
    ".....gBBBb......",
    ".....gP+Jb......",
    ".....g+Jjb......",
    "......bJjb......",
    ".......bb.......",
    "................"]

# =============================================================== weapon classes
# On the diagonal, butt at the lower left, like the weapon icons in items.py.

WEAPON = {}

# a bow drawn on the diagonal with an arrow on the string
WEAPON['weapon_bow'] = [
    "................",
    ".xxxx........tT.",
    ".w..wWWx.....Ss.",
    ".......wWx..x...",
    ".........wWx....",
    "..........xWx...",
    ".........x..Wx..",
    "........x....Wx.",
    ".......x.....Wx.",
    "......x......wW.",
    ".....x........W.",
    "...qx.........W.",
    "..qxR.........W.",
    "..rr..........w.",
    "................",
    "................"]

# stock, steel prod and string
WEAPON['weapon_crossbow'] = [
    "................",
    "..............t.",
    ".....tSS.....S..",
    "........SS..x...",
    "..........SS....",
    ".........xW.S...",
    "........xW..S...",
    ".......xW....S..",
    "......xW.....S..",
    ".....xW......S..",
    "....xWw......s..",
    "...xWw..........",
    "..xWw...........",
    ".xWw............",
    "..ww............",
    "................"]

# a long blade with a brass guard
WEAPON['weapon_melee'] = [
    "................",
    "...........tTt..",
    "..........tTSSs.",
    ".........tTSSs..",
    "........tTSSs...",
    ".......tTSSs....",
    "......tTSSs.....",
    ".....tTSSs......",
    "....gtSSs.......",
    "...bBgSs........",
    "...lLbB.........",
    "..lLLl.b........",
    ".lLLl...........",
    ".LLl............",
    ".ll.............",
    "................"]

# slab-sided automatic
WEAPON['weapon_pistol'] = [
    "................",
    "..........tt....",
    ".........tTSs...",
    "........tTSSs...",
    ".......tTSSs....",
    "......tTSSs.....",
    ".....tTSSsd.....",
    "....tTSSsDdd....",
    "...tTSSsDd.d....",
    "..tTSSDDDdd.....",
    "...sSDDWx.......",
    "....sdWWWx......",
    "......xWWWw.....",
    ".......xWWw.....",
    "........ww......",
    "................"]

# round cylinder, thin barrel, hammer spur
WEAPON['weapon_revolver'] = [
    "................",
    "...........tSs..",
    "..........tSs...",
    ".........tSs....",
    "........tSs.....",
    ".....ttTSSs.....",
    "....tSSDSSs.....",
    ".t.tSDSSDSs.....",
    ".ttSSSDSSsd.....",
    "..sSDSSDs.d.....",
    "...WssSsdd......",
    "..xWWx..........",
    "..xWWWx.........",
    "...wWWw.........",
    "....ww..........",
    "................"]

# stick magazine and a wire stock
WEAPON['weapon_smg'] = [
    "................",
    "...........tt...",
    "..........tSs...",
    ".........DDs....",
    "........DeDd....",
    ".......DeDDd....",
    "......DeDDdD....",
    ".....DeDDd.DD...",
    "....DeDDdD..DD..",
    "..ssDDDd.Dd..DD.",
    ".s..sDd..dd...D.",
    ".s...s..........",
    "..s..s..........",
    "...ss...........",
    "................",
    "................"]

# full-stocked bolt action
WEAPON['weapon_rifle'] = [
    "................",
    ".............tt.",
    "............tSs.",
    "...........tSx..",
    "..........tSxw..",
    ".........tSxw...",
    "........tSxw....",
    ".......tSxw.....",
    "......tSSwT.....",
    ".....WSSsd......",
    "....WWxs.d......",
    "...WWxw.........",
    "..WWxw..........",
    ".WWxw...........",
    ".ww.............",
    "................"]

# two barrels side by side over a wooden fore-end
WEAPON['weapon_shotgun'] = [
    "................",
    "..........tSdSs.",
    ".........tSdSs..",
    "........tSdSs...",
    ".......tSdxWw...",
    "......tSdxWw....",
    ".....tSdxWw.....",
    "....sSSSSw......",
    "...WSSSsd.......",
    "..WWxSs.d.......",
    ".WWWxw..........",
    ".WWxw...........",
    ".Wxw............",
    ".ww.............",
    "................",
    "................"]

# long barrel, glass on top, bipod
WEAPON['weapon_sniper'] = [
    "................",
    ".............tS.",
    ".........PP.tS..",
    "........eD.tS...",
    ".......eDdtS....",
    "......eD.tS.s...",
    ".....eDdtS..s...",
    "....DD.tSs.s....",
    "......tSSsd.....",
    ".....WSSs.d.....",
    "....WWxs........",
    "...WWxw.........",
    "..WWWw..........",
    ".WWxw...........",
    ".ww.............",
    "................"]

# shrouded barrel, drum underneath, bipod
WEAPON['weapon_mg'] = [
    "................",
    "............tt..",
    "...........tSs..",
    "..........tSdsS.",
    ".........tSdSss.",
    "........tSdSs.s.",
    ".......DDDSs....",
    "......DeDDDd....",
    ".....DeDDDDDd...",
    "....DeDDdDDDDd..",
    "...WDDDd.dDDDd..",
    "..WWxDd...ddd...",
    ".WWxw.d.........",
    ".Wxw............",
    ".ww.............",
    "................"]

# rootglass coils round the barrel, a cell under the breech
WEAPON['weapon_energy'] = [
    "................",
    ".............PP.",
    "............P+j.",
    "..........JtSs..",
    "..........tJs...",
    "........JtSsJ...",
    "........tJs.....",
    "......JtSsJ.....",
    "......tJs.......",
    ".....tSSJ.......",
    "....SSSSs.P.....",
    "...DSSSsP+j.....",
    "..DDds.jj.......",
    "..Ddd...........",
    "..dd............",
    "................"]

# a void bulb, brass pipework and a bell muzzle
WEAPON['weapon_experimental'] = [
    "................",
    "..........oo.t..",
    ".........o.tSSt.",
    "..........otSSs.",
    ".......66.bSSs..",
    "......6876Bs....",
    "......67$Bb.....",
    ".....o.gBb.o....",
    "....oOgBbOo.....",
    "...oOOBbO.......",
    "..WOOOo.........",
    ".WWxOo..........",
    ".Wxw............",
    ".ww.............",
    "................",
    "................"]

# Bowstrings are laid on after the outline: a one pixel string with an ink
# line down each side would be thicker than the limb it is tied to.
STRINGS = {
    'weapon_bow': [(i, i) for i in range(2, 14)],
    'weapon_crossbow': [(6 + i, 3 + i) for i in range(0, 7)],
}

WEAPON_ORDER = ['weapon_pistol', 'weapon_revolver', 'weapon_smg', 'weapon_rifle', 'weapon_shotgun',
                'weapon_sniper', 'weapon_mg', 'weapon_energy', 'weapon_experimental', 'weapon_bow',
                'weapon_crossbow', 'weapon_melee']

# =============================================================== materials

MAT = {}

# a hank of reed fibre tied round the middle
MAT['fiber'] = [
    "................",
    "..|.>|.|>.|>.<..",
    "..|>>|>|>>|><<..",
    "...|>|>|>>|><...",
    "...|>|>|>|>><...",
    "....|>|>|>><....",
    "....|>|>|><<....",
    "....EMEEMEEX....",
    "....MEEMEEXX....",
    "....|>|>|><<....",
    "....|>|>|>><....",
    "...|>|>|>|>><...",
    "...|>|>|>>|><...",
    "..|>>|>|>>|><<..",
    "..|.>|.|>.|>.<..",
    "................"]

# one bead on its cord, notched in brass
MAT['tally_bead'] = [
    "................",
    "..........22....",
    ".....ppppp2.2...",
    "...ppOOOO2Ooo3..",
    "..pOOOkkkkOOOo..",
    "..pOOOkkkkOOOo..",
    ".pOpOOOppOOOOOo.",
    ".pOpOOOOOOOOOOo.",
    ".pOOOOOOOOOOOOo.",
    ".pOOgOgOgOgOOOo.",
    ".oOOgOgOgOgOOoo.",
    "..oOOOOOOOOOOo..",
    "..oOOOOOOOOoo...",
    "...ooOOOOooo....",
    ".....oooooo.....",
    "................"]

# a hollow tusk, the marrow still warm in the open end
MAT['marrow_tusk'] = [
    "................",
    ".............ii.",
    "...........iiCc.",
    ".........iiCCc..",
    ".......iiCCCc...",
    "......iCCCCc....",
    ".....iCCCCc.....",
    "....iCCCCCc.....",
    "...iCCCCCc......",
    "..iCCCCCCc......",
    ".iiCCCCCc.......",
    ".iqRRrCCc.......",
    ".cRF*Rrc........",
    "..crRRc.........",
    "...ccc..........",
    "................"]

# one wind cup on its arm, a spark at the rim
MAT['storm_cup'] = [
    "................",
    "................",
    "...........~....",
    "...ttttt..~I~...",
    "..tdddddtSs~....",
    ".tdddddddSSSs...",
    ".tddddddDSSSSs..",
    ".tdddddDDSSSSsD.",
    ".tddddDDSSSSSsd.",
    "..tdDDDSSSSSs...",
    "...sSSSSSSss....",
    ".....sssss......",
    "................",
    "................",
    "................",
    "................"]

# a twig bound with the tape, already in leaf
MAT['graft_tape'] = [
    "................",
    "...........hh...",
    "..........hNNn..",
    ".........xnNn...",
    "........xWw.....",
    ".......IAa......",
    "......IAAAa.,I..",
    ".....IAhAAaI,...",
    "....IAAAhAa.....",
    "....aAAAAa......",
    "...xWaaaa.......",
    "..xWWw..........",
    ".xWWw...........",
    ".xWw............",
    "..w.............",
    "................"]

# a hooked tooth of clear rootglass
MAT['leech_tooth'] = [
    "................",
    "..PPPPP.........",
    ".P+++++PP.......",
    ".P+IJJJJ+P......",
    ".+JIJJJJJ+P.....",
    "..jJIJJJJJ+P....",
    "...jJIJJJJJ+....",
    "....jjJIJJJJ+...",
    "......jJIJJJj...",
    ".......jJIJJj...",
    "........jJIJj...",
    ".........jJJj...",
    "..........jJj...",
    "...........jj...",
    "............j...",
    "................"]

# half a bell, broken down the crack
MAT['bell_bronze'] = [
    "................",
    ".......gbb......",
    ".......g.b......",
    "......g$BBb.....",
    ".....g$BBBBk....",
    "....gbbbbbbk....",
    "....g$BBBBk.....",
    "....g$BBhBBk....",
    "...g$BBBBBBBk...",
    "...g$BBBBBBk....",
    "...gbbbbbbbbk...",
    "..g$$BhBBBBBBk..",
    ".gg$$$$$BBBBk...",
    ".gBBBBBBBBBk....",
    "..bbbbbbbbb.....",
    "................"]

# a coal bound in wicker, still lit in the cracks
MAT['ember_heart'] = [
    "................",
    "................",
    ".....eDDDe......",
    "...eeDDDDDDe....",
    "..eDDD*DDDDDd...",
    ".eDDDfG*DDDDDd..",
    ".eDDDDfGfDDfDd..",
    ".YyDDDD*FDf*DyY.",
    ".eYYyyDDfD*GfYy.",
    ".eDDDYYYyyyYYDd.",
    ".eDDfDDDDDDDDDd.",
    "..dDf*DDDDDfDd..",
    "...dDfDDDDf*d...",
    "....dddDDddd....",
    "................",
    "................"]

# a caged yard lamp, on
MAT['gantry_lamp'] = [
    "................",
    "......dDd.......",
    ".....d...d......",
    "......dDd.......",
    "....ttttttt.....",
    "....sSSSSSs.....",
    "...dzzzZZZYd....",
    "..dzzIzdZZYYd...",
    "..dzIIzdZZYYd...",
    "..ddddddddddd...",
    "..dzzzzdZZYYd...",
    "..dzzzzdZZYyd...",
    "...dzzZdZYyd....",
    "....dZZdYyd.....",
    ".....ddddd......",
    "................"]

# a brass medal on a green and white ribbon (the Windbreak's colours are not
# written down anywhere; these are a guess from its ground)
MAT['vane_medal'] = [
    "................",
    "....hNNIINNn....",
    "....hNNIINNn....",
    "....hNNIINNn....",
    "....hNNIINNn....",
    ".....nNIINn.....",
    "......nIIn......",
    "......gBBb......",
    "....gggBBbbb....",
    "...gBBBBBBBBb...",
    "...gBBgBBgBBb...",
    "...gBBBggBBBb...",
    "...gBBgBBgBBb...",
    "....bBBBBBBb....",
    ".....bbbbbb.....",
    "................"]

# a lump of glassy slag with three holes in it
MAT['choir_slag'] = [
    "................",
    "................",
    "......eee.......",
    "....eeeeeD......",
    "...eee7eeDD.ee..",
    "..eee77eeDDDeDd.",
    "..ee7eee00DDDDd.",
    ".eee00ee00DD00d.",
    ".eeD00DDDDDD00d.",
    ".eDDDDD6DDDDDdd.",
    "..DDD66DDD6Ddd..",
    "..dDDDDDDDddd...",
    "...ddDDDdddd....",
    ".....dddd.......",
    "................",
    "................"]

# a guard's brass whistle on its cord
MAT['switch_whistle'] = [
    "................",
    "................",
    "................",
    "..........22....",
    ".........2..2...",
    "..gggggggg..2...",
    ".gBBBBBBBBgg2...",
    ".gBBkkBB$$BBg...",
    ".bbbbBB$BBBBBg..",
    ".....bBBBkBBBb..",
    "......bBBBBBBb..",
    ".......bBBBBb...",
    "........bbbb....",
    "................",
    "................",
    "................"]

# a wooden spool of pale thread, one end loose
MAT['tessel_silk'] = [
    "................",
    "...xxxxxxxxx....",
    "...wWWWWWWWw....",
    "....88888887....",
    "....I8777776....",
    "....88888887....",
    "....I8777776....",
    "....88888887....",
    "....I8777776....",
    "....88888887..8.",
    "....I8777776.8..",
    "...xxxxxxxxx8...",
    "...wWWWWWWWw....",
    "....wwwwwww.....",
    "................",
    "................"]

# a spore the size of a plum, pitted, already rooting
MAT['father_spore'] = [
    "................",
    "................",
    ".....777777.....",
    "...7766666655...",
    "..76866c666655..",
    "..766666666655..",
    ".766c66666c6559.",
    ".76666666666559.",
    ".7666666c666559.",
    ".766c6666666559.",
    "..666666666c55..",
    "..5666c6665559..",
    "...55666655599..",
    "....a5555a9.....",
    "...a..a..a.a....",
    "................"]

# a splinter of flat water
MAT['still_shard'] = [
    "................",
    "..........~~....",
    "........~~vU....",
    "......~~vvvU....",
    "....~~vvIvvUu...",
    "..~~vvvIvvvUu...",
    ".~vvvvIvvvUUu...",
    "..uvvvvvvUUUUu..",
    "...uvvvIUUUUUu..",
    "....uvIvUUUUUUu.",
    ".....uvUUUUUUuu.",
    "......uUUUUuu...",
    ".......uUuu.....",
    "........u.......",
    "................",
    "................"]

# a plate of bark ringed like a cut trunk, glass at the heart
MAT['wyrm_scale'] = [
    "................",
    ".....xxxxxx.....",
    "...xxWWWWWWww...",
    "..xWWwwwwwwWWw..",
    ".xWWwWWWWWWwWWw.",
    ".xWwWWwwwwWWwWw.",
    ".xWwWwWWWWwWwWw.",
    ".xWwWwW+JWwWwWw.",
    ".xWwWwWWWWwWwWw.",
    ".xWwWWwwwwWWwWw.",
    "..xWwWWWWWWwWw..",
    "..xWWwwwwwwWWw..",
    "...xWWWWWWWWw...",
    "....wwWWWWww....",
    "......wwww......",
    "................"]

# the wedge stone with the arch cut into its face
MAT['keystone'] = [
    "................",
    "..HHHHHHHHHHHH..",
    ".HHQQQQQQQQQQVV.",
    ".HQQQQQQQQQQQQV.",
    "..HQQQQ++QQQQV..",
    "..HQQQ+JJ+QQQV..",
    "..HQQQJ11JQQQV..",
    "...HQQJ11JQQV...",
    "...HQQ+JJ+QQV...",
    "...HQQQjjQVQV...",
    "....HQQQQQQV....",
    "....HQQQQQQV....",
    "....HQQQQQVV....",
    ".....VVVVVV.....",
    "................",
    "................"]

# a calendar leaf with two days marked
MAT['almanac_leaf'] = [
    "................",
    "..I.I.I.I.I.I...",
    "..IIIIIIIIIIII..",
    "..qRRRRRRRRRRr..",
    "..IAAAAAAAAAAa..",
    "..IAdAdAdAdAAa..",
    "..IAAAAAAAAAAa..",
    "..IARRdAdARRAa..",
    "..IArRAAAArRAa..",
    "..IAdAdAdAdAAa..",
    "..IAAAAAAAAAa...",
    "..IAdAdAdAAa....",
    "..IAAAAAAAa.....",
    "...aaaaaaa......",
    "................",
    "................"]

# a seed husk split open on nothing
MAT['unsown_seed'] = [
    "................",
    "................",
    ".......MM.......",
    "......MEEM......",
    ".....MEEEEX.....",
    "....MEEE0EEX....",
    "....MEE090EX....",
    "...MEEE0990EX...",
    "...MEE09590EX...",
    "...MEEE0990EX...",
    "...MEEEE090EX...",
    "....EEEEE0EX....",
    "....XEEEEEXX....",
    ".....XXXXXX.....",
    "................",
    "................"]

# a forked root cutting, the cut end rootglass
MAT['first_root'] = [
    "................",
    "..........+P+...",
    ".........+J1Jx..",
    "........xWJJWw..",
    ".......xWWWWw...",
    "......xWWWww....",
    ".....xWWWw......",
    "....xWWWWx......",
    "...xWWwWWWx.....",
    "..xWww.wWWWx....",
    ".xWw.x..wwWWx...",
    ".ww.xw....wWWx..",
    "....w...h..wWw..",
    ".......hNn..ww..",
    "........n.......",
    "................"]


# =============================================================== props

# ---- the Tin Wasp: 16 x 14, facing right, drawn to hang in the air. The
# body never moves inside the frame (the game bobs it); only the wings and
# the winding key on its back change.

WASP_BODY = ["................",
             "................",
             "................",
             "................",
             "................",
             "................",
             "...dgd..ggg.k...",
             "..gdBdggBBBggg..",
             ".TBdBdBB$BBB0g..",
             "..bdBdb.bBbBBb..",
             "...dbd...b..bb..",
             "....k..k.k......",
             "...k...k..k.....",
             "................"]

WASP_KEY = [["g.g", "ggg", ".b."], [".g.", ".g.", ".b."]]

WASP_WINGS = [
    # up
    ([".......tT.......",
      "......tTTt.sS...",
      "......tTTStSSs..",
      ".......tTSSSs...",
      "........tSSs...."], 1, False),
    # level
    (["....ttttt.......",
      "...tTTTTTTt.....",
      "....ssSSTTSs...."], 3, False),
    # down, across the near side of the body
    ([".........tTs....",
      ".......tTTs.....",
      ".....tTTSs......",
      "....tTSs........",
      "....ss.........."], 6, True),
]


def wasp_frames():
    out = []
    for f in range(4):
        rows, y, front = WASP_WINGS[(0, 1, 2, 1)[f]]
        wings = Buf(16, 14)
        wings.stamp(0, y, rows, L)
        wings.outline(ramp_override=INK, shade=0)
        body = Buf(16, 14)
        body.stamp(0, 0, WASP_BODY, L)
        body.outline(ramp_override=INK, shade=0)
        key = Buf(16, 14)
        key.stamp(2, 3, WASP_KEY[f % 2], L)
        key.outline(ramp_override=INK, shade=0)
        b = Buf(16, 14)
        for layer in ((body, wings, key) if front else (wings, body, key)):
            b.blit(layer)
        out.append(b)
    return out


# ---- the Straw Sentry: 28 x 36, facing right, the foot of the post on the
# ground point. Two frames: at rest, and the old gun kicking back against
# its lashings while the head and hat rock with it.

SENTRY_COAT = [".....OOOOOOOOOO.....",
               "pOOOOOOOOOOOOOOOOOOo",
               "pOOOOOOOOOOOOOOOOOOo",
               "oOoooOOOOOOOOOOooOoo",
               ".o...pOOOOOOOOOo..o.",
               ".....pOOO2OOOOOo....",
               ".....pOO232OOOOo....",
               ".....pOOO2OOOOOo....",
               ".....pOOOOOOOOOo....",
               ".....pOOOOOOOOOo....",
               ".....pOOoOOOOoOo....",
               ".....oOo.oOOo.oo....",
               "......o...oo........"]

SENTRY_HEAD = [".444444.",
               "43333332",
               "43333332",
               "433k3k32",
               "43333332",
               "4333kkk2",
               "43333322",
               ".222222.",
               "..YYYY.."]

SENTRY_HAT = ["....zYYYy.....",
              "...zYYYYYy....",
              "...LLLLLLl....",
              "zZYYYYYYYYYYy.",
              ".yyYYYYYYYyyyy"]

SENTRY_GUN = ["............tT",
              ".........tttSs",
              "......tttSSs..",
              "..xxSSSSss....",
              "xxWWSSsd......",
              "xWWww.d.......",
              ".ww..........."]


def sentry_frame(kick):
    b = Buf(28, 36)
    # the post, its crossbar and the earth heaped round its foot
    post = Buf(28, 36)
    post.rect(13, 10, 13, 33, WOOD, 4)
    post.rect(14, 10, 14, 33, WOOD, 3)
    for y in (19, 24, 29):
        post.px(14, y, WOOD, 2)
    post.rect(4, 15, 23, 15, WOOD, 4)
    post.rect(4, 16, 23, 16, WOOD, 2)
    post.stamp(10, 32, ["../))/..", "/))))))(", ".((((((."], L)
    post.outline(ramp_override=INK, shade=0)
    b.blit(post)
    # straw at the cuffs
    tufts = Buf(28, 36)
    k = 1 if kick else 0
    tufts.stamp(1, 13 - k, ["z...", ".Yz.", "zYYy", ".YYy", "zYy.", "..y."], L)
    tufts.stamp(23, 14 + k, ["..z.", ".zYz", "yYY.", "yYYz", ".yY.", ".y.."], L)
    tufts.outline(ramp_override=INK, shade=0)
    b.blit(tufts)
    coat = part(SENTRY_COAT)
    b.blit(coat, dx=3, dy=12)
    head = part(SENTRY_HEAD)
    b.blit(head, dx=9 - k, dy=3)
    hat = part(SENTRY_HAT)
    b.blit(hat, dx=6 - k, dy=0)
    gun = part(SENTRY_GUN)
    gx, gy = (10, 8) if kick else (12, 9)
    b.blit(gun, dx=gx, dy=gy)
    # the lashings that hold the gun to the arm
    for x, y in ((17, 12), (21, 11)):
        b.rect(x, y, x + 1, 16, STRAW, 3)
        b.rect(x, y, x, 16, STRAW, 5)
        b.px(x + 1, 16, STRAW, 2)
    return b


def sentry_frames():
    return [sentry_frame(False), sentry_frame(True)]


# =============================================================== build

def all_icons():
    out = []
    for n in AB_ORDER:
        out.append((n, AB_CODE[n]() if n in AB_CODE else icon(n, AB[n])))
    for n, rows in ARMOR.items():
        out.append((n, icon(n, rows)))
    for n in WEAPON_ORDER:
        b = icon(n, WEAPON[n])
        for (x, y) in STRINGS.get(n, ()):
            if not b.filled(x, y) or b.get(x, y) == (INK, 0):
                b.px(x, y, LINEN, 2)
        out.append((n, b))
    for n, rows in MAT.items():
        out.append((n, icon(n, rows)))
    return out


def build(pack):
    pack.ground = 'windbreak'
    for n, b in all_icons():
        pack.icon(n, b)
    wf = wasp_frames()
    if wf:
        pack.prop('ab_wasp', wf, (8, 13))
    sf = sentry_frames()
    if sf:
        pack.prop('ab_sentry', sf, (13, 33))
