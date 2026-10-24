"""Rebuilds every piece of game art into ./build, then packs it for Unity.
Run: python build_all.py

Needs Python 3 with Pillow and numpy. Takes about a minute (most of it the character layers)."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ART = os.path.join(HERE, 'build')      # raw sheets; export_unity.py packs them for the game

import build_chars, items, enemies, boss, env, props, ui

if __name__ == '__main__':
    build_chars.build(os.path.join(ART, 'chars'))
    for mod, sub in ((items, 'items'), (enemies, 'enemies'), (boss, 'boss'), (env, 'world'), (props, 'world')):
        mod.write_all(os.path.join(ART, sub))
        print('built', mod.__name__)
    ui.write_all(os.path.join(ART, 'ui'), os.path.join(HERE, 'fonts'))
    print('built ui')
    import export_unity
    export_unity.export()
