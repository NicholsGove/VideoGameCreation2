"""Build content packs and merge them into the game's art.

    python3 packs.py tallyman orchard     build these packs, then merge all built packs
    python3 packs.py --all                build every pack in packs/
    python3 packs.py --merge              only merge what is already built

See packlib.py for what a pack is."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import packlib

if __name__ == '__main__':
    args = sys.argv[1:]
    names = packlib.all_pack_names() if '--all' in args else [a for a in args if not a.startswith('--')]
    for n in names:
        p = packlib.build_pack(n)
        print('built pack %s: %d enemies, %d bosses, %d props, %d tiles, %d icons -> %s' % (
            n, len(p.enemies), len(p.bosses), len(p.props), len(p.tiles), len(p.icons), p.dir))
    merged = packlib.export_packs()
    print('merged %d packs into the game art: %s' % (len(merged), ', '.join(merged)))
