// The art database: every manifest the generator writes, parsed once.
//
// The core never touches a GPU texture. It refers to a sheet by a small
// integer id and to a sprite by a pixel rectangle inside that sheet; the
// platform layer (Unity, or the software renderer used in tests) turns the
// ids into real textures.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class AnimDef
    {
        public int start, count;
        public float fps;
        public bool loop;
    }

    public sealed class PropArt { public int x, y, w, h, frames, ox, oy; }
    public sealed class GunArt { public int row, frames, pivotX, pivotY, muzzleX, muzzleY; }
    public sealed class MeleeArt { public int row, pivotX, pivotY; }
    public sealed class FxArt { public int x, y, w, h, frames, pivotX, pivotY; }
    public sealed class UiPiece { public int x, y, w, h, m; public int[] pad; }

    /// An animated sprite sheet: frames of one size laid out in a grid,
    /// with named animations as runs of frames. Enemies, bosses and their
    /// minions all use this.
    public sealed class EnemyArt
    {
        public int sheet, frameW, frameH, originX, originY, cols = 100000;
        public Dictionary<string, AnimDef> anims = new Dictionary<string, AnimDef>();

        /// The top-left pixel of a frame in the sheet.
        public void Cell(int index, out float sx, out float sy)
        {
            sx = (index % cols) * frameW;
            sy = (index / cols) * frameH;
        }
    }

    public sealed class WardrobeOption
    {
        public string id, name, nameM, accent;
        public string kind = "";            // cosmetics: the slot it is worn in (hat, mask, back)
    }

    /// The character manifest: frame layout, animations, layer files, names
    /// for the creator, colour ramps and the hand position on every frame.
    public sealed class CharArt
    {
        public int frameW, frameH, originX, originY, framesPerDir;
        public string[] dirs;
        public Dictionary<string, AnimDef> anims = new Dictionary<string, AnimDef>();
        /// layer -> option -> variant -> index file
        public Dictionary<string, Dictionary<string, Dictionary<string, string>>> layers = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>();
        public Dictionary<string, List<WardrobeOption>> options = new Dictionary<string, List<WardrobeOption>>();
        public string[] faceM, faceF, builds;
        public string[] rampNames, hairNames, irisNames, dyeNames;
        public uint[][] master, skin, lip, hair, iris, dye;      // [index][shade] as 0xAABBGGRR
        public Vec2i[][] hands;                                  // [dir][frame]

        public int RampIndex(string name) => Array.IndexOf(rampNames, name);
        public int Count(string optionList) => options.TryGetValue(optionList, out var l) ? l.Count : 0;
        public int SheetW => frameW * framesPerDir;
        public int SheetH => frameH * dirs.Length;
    }

    public sealed class ArtDb
    {
        public readonly IFiles files;
        readonly List<string> sheetNames = new List<string>();
        readonly Dictionary<string, int> sheetIds = new Dictionary<string, int>();

        public readonly Dictionary<string, PropArt> props = new Dictionary<string, PropArt>();
        public readonly Dictionary<string, Vec2i> tiles = new Dictionary<string, Vec2i>();
        public readonly Dictionary<string, GunArt> guns = new Dictionary<string, GunArt>();
        public readonly Dictionary<string, MeleeArt> melee = new Dictionary<string, MeleeArt>();
        public readonly Dictionary<string, FxArt> fx = new Dictionary<string, FxArt>();
        public readonly Dictionary<string, Vec2i> icons = new Dictionary<string, Vec2i>();
        /// Items that share another's picture (a piece of armor without its own icon shows its slot's).
        public readonly Dictionary<string, string> iconAlias = new Dictionary<string, string>();
        public readonly Dictionary<string, EnemyArt> enemies = new Dictionary<string, EnemyArt>();
        public readonly Dictionary<string, EnemyArt> bosses = new Dictionary<string, EnemyArt>();
        public readonly Dictionary<string, UiPiece> ui = new Dictionary<string, UiPiece>();
        public readonly CharArt chars = new CharArt();
        public PixelFont small, head;
        public int bossFrameW, bossFrameH, bossOriginX, bossOriginY, bossFrames;

        // sheets every screen uses
        public readonly int Props, Tiles, Icons, Weapons, Fx, Ui, Shadows, Fog, Light, White, Disc;
        public readonly int Boss, BossBurning, BossWreck, Fire;

        public readonly CharBaker baker;

        public ArtDb(IFiles files)
        {
            this.files = files;
            White = Sheet("gen:white");
            Disc = Sheet("gen:disc");
            Props = Sheet("world/props");
            Tiles = Sheet("world/tiles");
            Shadows = Sheet("world/shadows");
            Fog = Sheet("world/fog");
            Light = Sheet("world/light");
            Icons = Sheet("items/icons");
            Weapons = Sheet("items/weapons");
            Fx = Sheet("items/fx");
            Ui = Sheet("ui/ui");
            Boss = Sheet("boss/harrow");
            BossBurning = Sheet("boss/harrow_burning");
            BossWreck = Sheet("boss/harrow_wreck");
            Fire = Sheet("boss/fire");

            var pr = Json.ParseObj(files.Text("art/world/props.json"));
            foreach (var kv in pr)
            {
                var o = (JObj)kv.Value;
                props[kv.Key] = new PropArt { x = o.Int("x"), y = o.Int("y"), w = o.Int("w"), h = o.Int("h"), frames = o.Int("frames", 1), ox = o.Int("ox"), oy = o.Int("oy") };
            }
            var ti = Json.ParseObj(files.Text("art/world/tiles.json")).Obj("tiles");
            foreach (var kv in ti)
            {
                var a = (JArr)kv.Value;
                tiles[kv.Key] = new Vec2i(a.Int(0), a.Int(1));
            }
            var it = Json.ParseObj(files.Text("art/items/items.json"));
            foreach (var kv in it.Obj("guns"))
            {
                var o = (JObj)kv.Value;
                guns[kv.Key] = new GunArt
                {
                    row = o.Int("row"), frames = o.Int("frames", 1),
                    pivotX = o.Arr("pivot").Int(0), pivotY = o.Arr("pivot").Int(1),
                    muzzleX = o.Arr("muzzle").Int(0), muzzleY = o.Arr("muzzle").Int(1),
                };
            }
            foreach (var kv in it.Obj("melee"))
            {
                var o = (JObj)kv.Value;
                melee[kv.Key] = new MeleeArt { row = o.Int("row"), pivotX = o.Arr("pivot").Int(0), pivotY = o.Arr("pivot").Int(1) };
            }
            foreach (var kv in it.Obj("fx"))
            {
                var o = (JObj)kv.Value;
                fx[kv.Key] = new FxArt
                {
                    x = o.Int("x"), y = o.Int("y"), w = o.Int("w"), h = o.Int("h"), frames = o.Int("frames", 1),
                    pivotX = o.Arr("pivot").Int(0), pivotY = o.Arr("pivot").Int(1),
                };
            }
            foreach (var kv in it.Obj("icons"))
            {
                var a = (JArr)kv.Value;
                icons[kv.Key] = new Vec2i(a.Int(0), a.Int(1));
            }
            ReadSheets("art/enemies/enemies.json", "enemies/", enemies);
            if (files.Exists("art/bosses/bosses.json")) ReadSheets("art/bosses/bosses.json", "bosses/", bosses);
            var bo = Json.ParseObj(files.Text("art/boss/boss.json"));
            bossFrameW = bo.Arr("frame").Int(0);
            bossFrameH = bo.Arr("frame").Int(1);
            bossOriginX = bo.Arr("origin").Int(0);
            bossOriginY = bo.Arr("origin").Int(1);
            bossFrames = bo.Int("frames", 4);
            var u = Json.ParseObj(files.Text("art/ui/ui.json"));
            foreach (var kv in u)
            {
                var o = (JObj)kv.Value;
                var p = new UiPiece { x = o.Int("x"), y = o.Int("y"), w = o.Int("w"), h = o.Int("h"), m = o.Int("m", 0) };
                var pad = o.Arr("pad");
                p.pad = pad != null ? new[] { pad.Int(0), pad.Int(1), pad.Int(2), pad.Int(3) } : new[] { p.m, p.m, p.m, p.m };
                ui[kv.Key] = p;
            }
            small = new PixelFont(Sheet("fonts/small"), Json.ParseObj(files.Text("art/fonts/small.json")));
            head = new PixelFont(Sheet("fonts/head"), Json.ParseObj(files.Text("art/fonts/head.json")));
            ReadChars(Json.ParseObj(files.Text("art/chars/chars.json")));
            baker = new CharBaker(this);
        }

        void ReadSheets(string manifest, string folder, Dictionary<string, EnemyArt> into)
        {
            var en = Json.ParseObj(files.Text(manifest));
            foreach (var kv in en)
            {
                var o = (JObj)kv.Value;
                var e = new EnemyArt
                {
                    sheet = Sheet(folder + kv.Key),
                    frameW = o.Arr("frame").Int(0), frameH = o.Arr("frame").Int(1),
                    originX = o.Arr("origin").Int(0), originY = o.Arr("origin").Int(1),
                    cols = o.Int("cols", 100000),
                };
                ReadAnims(o.Obj("anims"), e.anims);
                into[kv.Key] = e;
            }
        }

        static void ReadAnims(JObj src, Dictionary<string, AnimDef> dst)
        {
            foreach (var kv in src)
            {
                var o = (JObj)kv.Value;
                dst[kv.Key] = new AnimDef { start = o.Int("start"), count = o.Int("count", 1), fps = o.Float("fps", 8), loop = o.Bool("loop") };
            }
        }

        static uint Abgr(string hex)
        {
            if (hex.StartsWith("#")) hex = hex.Substring(1);
            uint v = Convert.ToUInt32(hex, 16);
            uint r = (v >> 16) & 255, g = (v >> 8) & 255, b = v & 255;
            return 0xFF000000u | (b << 16) | (g << 8) | r;
        }

        static uint[][] Ramps(JArr a)
        {
            var o = new uint[a.Count][];
            for (int i = 0; i < a.Count; i++)
            {
                var r = a.Arr(i);
                o[i] = new uint[r.Count];
                for (int j = 0; j < r.Count; j++) o[i][j] = Abgr(r.Str(j));
            }
            return o;
        }

        static string[] Strings(JArr a)
        {
            var o = new string[a.Count];
            for (int i = 0; i < a.Count; i++) o[i] = a.Str(i);
            return o;
        }

        void ReadChars(JObj m)
        {
            var c = chars;
            c.frameW = m.Arr("frame").Int(0);
            c.frameH = m.Arr("frame").Int(1);
            c.originX = m.Arr("origin").Int(0);
            c.originY = m.Arr("origin").Int(1);
            c.framesPerDir = m.Int("frames_per_dir");
            c.dirs = Strings(m.Arr("dirs"));
            ReadAnims(m.Obj("anims"), c.anims);
            foreach (var lk in m.Obj("layers"))
            {
                var opts = new Dictionary<string, Dictionary<string, string>>();
                foreach (var ok in (JObj)lk.Value)
                {
                    var vars = new Dictionary<string, string>();
                    foreach (var vk in (JObj)ok.Value) vars[vk.Key] = (string)vk.Value;
                    opts[ok.Key] = vars;
                }
                c.layers[lk.Key] = opts;
            }
            var O = m.Obj("options");
            foreach (var kv in O)
            {
                if (kv.Key == "face")
                {
                    c.faceM = Strings(((JObj)kv.Value).Arr("m"));
                    c.faceF = Strings(((JObj)kv.Value).Arr("f"));
                }
                else if (kv.Key == "build") c.builds = Strings((JArr)kv.Value);
                else
                {
                    var list = new List<WardrobeOption>();
                    foreach (var e in (JArr)kv.Value)
                    {
                        var eo = (JObj)e;
                        list.Add(new WardrobeOption { id = eo.Str("id"), name = eo.Str("name"), nameM = eo.Str("name_m", eo.Str("name")), accent = eo.Str("accent", "linen"), kind = eo.Str("kind") });
                    }
                    c.options[kv.Key] = list;
                }
            }
            var P = m.Obj("palette");
            c.rampNames = Strings(P.Arr("ramp_names"));
            c.master = Ramps(P.Arr("master"));
            c.skin = Ramps(P.Arr("skin"));
            c.lip = Ramps(P.Arr("lip"));
            c.hair = Ramps(P.Arr("hair"));
            c.iris = Ramps(P.Arr("iris"));
            c.dye = Ramps(P.Arr("dye"));
            c.hairNames = Strings(P.Arr("hair_names"));
            c.irisNames = Strings(P.Arr("iris_names"));
            c.dyeNames = Strings(P.Arr("dye_names"));
            var H = m.Obj("hands");
            c.hands = new Vec2i[c.dirs.Length][];
            for (int d = 0; d < c.dirs.Length; d++)
            {
                var a = H.Arr(c.dirs[d]);
                c.hands[d] = new Vec2i[a.Count];
                for (int i = 0; i < a.Count; i++) c.hands[d][i] = new Vec2i(a.Arr(i).Int(0), a.Arr(i).Int(1));
            }
        }

        // ------------------------------------------------------------ sheets

        /// The id for a sheet name, registering it on first use. Names are
        /// paths under art/ without the extension ("world/props"), or
        /// "gen:..." for sheets whose pixels the core makes itself.
        public int Sheet(string name)
        {
            if (sheetIds.TryGetValue(name, out var id)) return id;
            id = sheetNames.Count;
            sheetNames.Add(name);
            sheetIds[name] = id;
            return id;
        }

        public int SheetCount => sheetNames.Count;
        public string SheetName(int id) => sheetNames[id];
        public bool IsGenerated(int id) => sheetNames[id].StartsWith("gen:");

        /// Changes when a generated sheet's pixels change (a character slot
        /// that has been re-baked). The platform re-uploads on a new value.
        public int SheetVersion(int id)
        {
            string n = sheetNames[id];
            return n.StartsWith("gen:char") ? baker.SlotVersion(int.Parse(n.Substring(8))) : 0;
        }

        /// RGBA pixels (row 0 at the top) for a generated sheet.
        public byte[] GeneratedPixels(int id, out int w, out int h)
        {
            string n = sheetNames[id];
            if (n == "gen:white")
            {
                w = h = 4;
                var p = new byte[64];
                for (int i = 0; i < 64; i++) p[i] = 255;
                return p;
            }
            if (n == "gen:disc")
            {
                w = h = 64;
                var p = new byte[64 * 64 * 4];
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float dx = x - 31.5f, dy = y - 31.5f;
                        if (dx * dx + dy * dy <= 32f * 32f)
                        {
                            int i = (y * 64 + x) * 4;
                            p[i] = p[i + 1] = p[i + 2] = p[i + 3] = 255;
                        }
                    }
                return p;
            }
            if (n.StartsWith("gen:char")) return baker.SlotPixels(int.Parse(n.Substring(8)), out w, out h);
            w = h = 0;
            return null;
        }

        // ------------------------------------------------------------ lookups

        public PropArt Prop(string name) => props.TryGetValue(name, out var p) ? p : props["crate"];
        public bool HasProp(string name) => props.ContainsKey(name);
        public UiPiece Piece(string name) => ui.TryGetValue(name, out var p) ? p : ui["pip"];

        /// Weapon art for a weapon id (by class for guns).
        public GunArt GunFor(Data data, string weaponId)
        {
            // a named weapon may have a look of its own; otherwise its class's
            if (guns.TryGetValue(weaponId, out var own)) return own;
            string cls = data.weapons.TryGetValue(weaponId, out var w) ? w.cls : weaponId;
            return guns.TryGetValue(cls, out var g) ? g : guns["pistol"];
        }

        public bool HasIcon(string id) => id != null && (icons.ContainsKey(id) || (iconAlias.TryGetValue(id, out var a) && icons.ContainsKey(a)));

        public bool TryIcon(string id, out Vec2i cell)
        {
            cell = default;
            if (id == null) return false;
            if (icons.TryGetValue(id, out cell)) return true;
            return iconAlias.TryGetValue(id, out var a) && icons.TryGetValue(a, out cell);
        }

        /// Fills in anything missing and clamps every index, so old saves and
        /// hand-written NPC data are always safe to draw.
        public Look FixLook(Look a)
        {
            var o = a.Clone();
            var c = chars;
            o.gender = Mth.Clamp(o.gender, 0, 1);
            o.build = Mth.Clamp(o.build, 0, 2);
            o.skin = Mth.Clamp(o.skin, 0, c.skin.Length - 1);
            o.face = Mth.Clamp(o.face, 0, 3);
            o.iris = Mth.Clamp(o.iris, 0, c.iris.Length - 1);
            o.hair = Mth.Clamp(o.hair, 0, c.Count("hair") - 1);
            o.hairColor = Mth.Clamp(o.hairColor, 0, c.hair.Length - 1);
            o.top = Mth.Clamp(o.top, 0, c.Count("top") - 1);
            o.pants = Mth.Clamp(o.pants, 0, c.Count("pants") - 1);
            o.shoes = Mth.Clamp(o.shoes, 0, c.Count("shoes") - 1);
            o.topColor = Mth.Clamp(o.topColor, 0, c.dye.Length - 1);
            o.pantsColor = Mth.Clamp(o.pantsColor, 0, c.dye.Length - 1);
            o.shoesColor = Mth.Clamp(o.shoesColor, 0, c.dye.Length - 1);
            o.hat = Mth.Clamp(o.hat, -1, c.Count("hat") - 1);
            o.mask = Mth.Clamp(o.mask, -1, c.Count("mask") - 1);
            o.back = Mth.Clamp(o.back, -1, c.Count("back") - 1);
            o.gloves = Mth.Clamp(o.gloves, -1, c.Count("gloves") - 1);
            if (o.outfit == null) o.outfit = "";
            if (o.cosmetic == null || (o.cosmetic != "" && !(c.layers.ContainsKey("cosmetic") && c.layers["cosmetic"].ContainsKey(o.cosmetic)))) o.cosmetic = "";
            if (o.outfit != "" && !(c.layers.ContainsKey("outfit") && c.layers["outfit"].ContainsKey(o.outfit))) o.outfit = "";
            return o;
        }
    }

    /// A bitmap font: one glyph sheet and a table of where each glyph is.
    public sealed class PixelFont
    {
        public struct Glyph { public short x, y, w, h, ox, oy, adv; }
        public readonly int sheet, size, ascent, line;
        readonly Glyph[] glyphs = new Glyph[128];
        readonly bool[] has = new bool[128];

        public PixelFont(int sheet, JObj m)
        {
            this.sheet = sheet;
            size = m.Int("size");
            ascent = m.Int("ascent");
            line = m.Int("line");
            foreach (var kv in m.Obj("glyphs"))
            {
                int code = int.Parse(kv.Key);
                if (code < 0 || code >= 128) continue;
                var a = (JArr)kv.Value;
                glyphs[code] = new Glyph { x = (short)a.Int(0), y = (short)a.Int(1), w = (short)a.Int(2), h = (short)a.Int(3), ox = (short)a.Int(4), oy = (short)a.Int(5), adv = (short)a.Int(6) };
                has[code] = true;
            }
        }

        public bool TryGlyph(char c, out Glyph g)
        {
            int code = c;
            if (code == 0x2019 || code == 0x2018) code = '\'';
            if (code >= 128 || !has[code]) code = '?';
            g = glyphs[code];
            return has[code];
        }

        public int Width(string text)
        {
            int w = 0;
            for (int i = 0; i < text.Length; i++)
                if (TryGlyph(text[i], out var g)) w += g.adv;
            return w;
        }

        /// Break text into lines no wider than `width` (words stay whole).
        /// Explicit line breaks are kept.
        public List<string> Wrap(string text, int width)
        {
            var lines = new List<string>();
            foreach (var para in text.Split('\n'))
            {
                if (width <= 0 || Width(para) <= width)
                {
                    lines.Add(para);
                    continue;
                }
                var words = para.Split(' ');
                string cur = "";
                foreach (var word in words)
                {
                    string trial = cur.Length == 0 ? word : cur + " " + word;
                    if (cur.Length > 0 && Width(trial) > width)
                    {
                        lines.Add(cur);
                        cur = word;
                    }
                    else cur = trial;
                }
                lines.Add(cur);
            }
            return lines;
        }
    }
}
