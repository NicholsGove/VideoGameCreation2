// The two full screens: the title, and the character creator (which is
// also the mirror at home).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// Title screen: the farm on a quiet morning, with the gate standing in
    /// the middle of it. Built from the same tiles, props and characters as
    /// the game.
    public sealed class TitlePanel : Panel
    {
        const int T = 16;
        static readonly int[] GrassPick = { 0, 0, 0, 1, 1, 2, 3, 4, 5, 2 };

        struct Item
        {
            public float y;
            public string prop;
            public Vec2 pos;
            public int frames;
            public float fps;
            public CharAnim who;
        }

        readonly List<Item> items = new List<Item>();
        readonly HashSet<long> paths = new HashSet<long>();
        int builtW = -1, builtH = -1;
        CharAnim[] people;

        public TitlePanel()
        {
            name = "title";
            closable = false;
        }

        static long Key(int x, int y) => ((long)x << 20) ^ (long)(y & 0xfffff);

        void BuildScene(int w, int h)
        {
            builtW = w;
            builtH = h;
            items.Clear();
            paths.Clear();
            int cx = w / T / 2, cy = h / T / 2 + 1;
            var mid = new Vec2(cx * T + 8, cy * T + 8);
            for (int y = cy + 1; y < h / T + 2; y++) paths.Add(Key(cx, y));
            for (int x = cx - 1; x < cx + 2; x++)
            {
                paths.Add(Key(x, cy + 1));
                paths.Add(Key(x, cy + 2));
            }
            items.Add(new Item { prop = "gate_home", pos = mid, frames = g.Art.Prop("gate_home").frames, fps = 8f });
            var placed = new (string, float, float)[]
            {
                ("hut", -150, 34), ("htree_0", -208, 10), ("htree_1", -96, -6), ("htree_1", 200, 30), ("htree_0", 118, -4),
                ("well", 96, 62), ("lantern", -30, 26), ("lantern", 30, 26), ("scarecrow", 160, 84), ("bush", -70, 70),
                ("bush", 64, 20), ("barrel", -108, 44), ("htree_0", -230, 110), ("htree_1", 236, 120), ("signpost", 26, 84),
            };
            foreach (var d in placed) items.Add(new Item { prop = d.Item1, pos = mid + new Vec2(d.Item2, d.Item3), frames = 1 });
            items.Add(new Item { prop = "campfire", pos = mid + new Vec2(-70, 100), frames = 4, fps = 8f });

            if (people == null)
            {
                // two farmhands: one of each body, to show the range
                var a = new Look { gender = 0, build = 2, skin = 5, hair = 11, hairColor = 0, top = 1, topColor = 10, pants = 2, pantsColor = 7, hat = -1, back = 0 };
                var b = new Look { gender = 1, build = 1, skin = 1, hair = 9, hairColor = 4, top = 9, topColor = 2, pants = 7, pantsColor = 9, shoes = 5, hat = 0 };
                people = new[] { new CharAnim(g.Art) { look = g.Art.FixLook(a) }, new CharAnim(g.Art) { look = g.Art.FixLook(b) } };
                people[0].Face(Vec2.Right);
                people[1].Face(Vec2.Left);
            }
            items.Add(new Item { who = people[0], pos = mid + new Vec2(-98, 98) });
            items.Add(new Item { who = people[1], pos = mid + new Vec2(70, 46) });
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                it.y = it.pos.y;
                items[i] = it;
            }
            items.Sort((p, q) => p.y.CompareTo(q.y));
        }

        public override void Build(Gui ui, int w, int h)
        {
            if (w != builtW || h != builtH) BuildScene(w, h);
            float dt = Delta();
            var r = ui.r;
            var art = g.Art;
            int cx = w / T / 2, cy = h / T / 2 + 1;
            var mid = new Vec2(cx * T + 8, cy * T + 8);

            for (int tx = 0; tx <= w / T; tx++)
                for (int ty = 0; ty <= h / T; ty++)
                {
                    int pick = GrassPick[(tx * 7 + ty * 13 + (tx * ty) % 5) % 10];
                    r.Tile("grass_" + pick, tx, ty);
                    if (!paths.Contains(Key(tx, ty))) continue;
                    int m = 0;
                    if (paths.Contains(Key(tx, ty - 1))) m |= 1;
                    if (paths.Contains(Key(tx + 1, ty))) m |= 2;
                    if (paths.Contains(Key(tx, ty + 1))) m |= 4;
                    if (paths.Contains(Key(tx - 1, ty))) m |= 8;
                    r.Tile("path_" + m, tx, ty);
                }
            var flowers = new[] { new Vec2(-50, 30), new Vec2(40, 60), new Vec2(-120, 90), new Vec2(130, 40), new Vec2(70, 100), new Vec2(-170, 70), new Vec2(180, 100), new Vec2(-20, 110) };
            foreach (var f in flowers) r.Prop("flower_" + ((int)Math.Abs(f.x) % 3), mid.x + f.x, mid.y + f.y);

            foreach (var it in items)
            {
                if (it.who != null)
                {
                    it.who.Play("idle");
                    it.who.Step(dt);
                    it.who.Draw(r, it.pos);
                }
                else
                {
                    int frame = it.frames > 1 ? (int)(g.UiClock * it.fps) % it.frames : 0;
                    r.Prop(it.prop, it.pos.x, it.pos.y, frame);
                }
            }
            // a soft darkening toward the top so the title reads
            for (int i = 0; i < 6; i++) r.Rect(0, i * 12, w, 12, new Rgba(0.09f, 0.07f, 0.11f, 0.30f - i * 0.05f));

            var logo = art.Piece("logo");
            r.Ui("logo", MathF.Round((w - logo.w) * 0.5f), 18);
            r.TextCentered("Tend your land. Step through the gate. Bring something home.", w * 0.5f, 18 + logo.h + 4, Ink.Cream);

            bool hasSave = g.Host.HasSave();
            int n = hasSave ? 3 : 2;
            int ph = 18 + n * Gui.ButtonH + (n - 1) * 3;
            float px = MathF.Round((w - 110) * 0.5f), py = MathF.Round(h - 54 - ph * 0.5f);
            r.Box("panel", new RectF(px, py, 110, ph));
            float y = py + 9;
            Action act = null;
            if (hasSave)
            {
                if (ui.Button(new RectF(px + 10, y, 90, Gui.ButtonH), "Continue")) act = g.ContinueGame;
                y += Gui.ButtonH + 3;
            }
            if (ui.Button(new RectF(px + 10, y, 90, Gui.ButtonH), "New game")) act = g.ShowCreator;
            y += Gui.ButtonH + 3;
            if (ui.Button(new RectF(px + 10, y, 90, Gui.ButtonH), "Quit")) act = g.Host.Quit;
            r.TextCentered("Vertical slice 0.3 (Unity)   Keyboard and mouse, or gamepad", w * 0.5f, h - 13, Ink.Cream);
            if (act != null) act();
        }
    }

    /// Character creation, presented as the Old Arch growing the character.
    /// The same screen is the mirror at home, so the first choice is never a
    /// trap. Every option changes the actual sprite: the preview is the
    /// in-game character seen from the front, the side and the back.
    public sealed class CreatorPanel : Panel
    {
        static readonly string[] Moves = { "walk", "idle", "run", "walk_gun", "celebrate" };
        static readonly int[] StageGrass = { 0, 0, 1, 2, 0, 3 };

        readonly bool edit;
        Look ap;
        string playerName = "Farmhand";
        CharAnim[] dolls;
        float clock;

        public CreatorPanel(bool edit)
        {
            this.edit = edit;
            closable = edit;
            name = "creator";
        }

        // ---- the names a field can take, in order

        List<string> Names(string key)
        {
            var c = g.Art.chars;
            var o = new List<string>();
            switch (key)
            {
                case "gender": o.Add("Male"); o.Add("Female"); return o;
                case "build": o.AddRange(c.builds); return o;
                case "skin":
                    for (int i = 0; i < c.skin.Length; i++) o.Add("Tone " + (i + 1));
                    return o;
                case "face": o.AddRange(ap.gender == 0 ? c.faceM : c.faceF); return o;
                case "iris": o.AddRange(c.irisNames); return o;
                case "hair_color": o.AddRange(c.hairNames); return o;
                case "top_color":
                case "pants_color":
                case "shoes_color": o.AddRange(c.dyeNames); return o;
                case "outfit": o.Add("Your own clothes"); o.Add("Sunday Scarecrow"); return o;
                case "cosmetic":
                    o.Add("None");
                    foreach (var e in Cosmetics.Owned(g)) o.Add(e.name);
                    return o;
                case "show_armor": o.Add("Shown"); o.Add("Hidden"); return o;
                case "hat":
                case "mask":
                case "back":
                case "gloves":
                    o.Add("None");
                    foreach (var e in c.options[key]) o.Add(e.name);
                    return o;
                case "pants":
                    foreach (var e in c.options["pants"]) o.Add(ap.gender == 0 && !string.IsNullOrEmpty(e.nameM) ? e.nameM : e.name);
                    return o;
            }
            foreach (var e in c.options[key]) o.Add(e.name);
            return o;
        }

        // ---- fields are stored in different shapes; this maps each to a plain index

        int Index(string key)
        {
            switch (key)
            {
                case "gender": return ap.gender;
                case "build": return ap.build;
                case "skin": return ap.skin;
                case "face": return ap.face;
                case "iris": return ap.iris;
                case "hair": return ap.hair;
                case "hair_color": return ap.hairColor;
                case "top": return ap.top;
                case "top_color": return ap.topColor;
                case "pants": return ap.pants;
                case "pants_color": return ap.pantsColor;
                case "shoes": return ap.shoes;
                case "shoes_color": return ap.shoesColor;
                case "hat": return ap.hat + 1;
                case "mask": return ap.mask + 1;
                case "back": return ap.back + 1;
                case "gloves": return ap.gloves + 1;
                case "outfit": return ap.outfit == "scarecrow" ? 1 : 0;
                case "show_armor": return ap.showArmor ? 0 : 1;
                case "cosmetic": return Cosmetics.Owned(g).FindIndex(e => e.id == ap.cosmetic) + 1;
            }
            return 0;
        }

        void SetIndex(string key, int i)
        {
            switch (key)
            {
                case "gender": ap.gender = i; break;
                case "build": ap.build = i; break;
                case "skin": ap.skin = i; break;
                case "face": ap.face = i; break;
                case "iris": ap.iris = i; break;
                case "hair": ap.hair = i; break;
                case "hair_color": ap.hairColor = i; break;
                case "top": ap.top = i; break;
                case "top_color": ap.topColor = i; break;
                case "pants": ap.pants = i; break;
                case "pants_color": ap.pantsColor = i; break;
                case "shoes": ap.shoes = i; break;
                case "shoes_color": ap.shoesColor = i; break;
                case "hat": ap.hat = i - 1; break;
                case "mask": ap.mask = i - 1; break;
                case "back": ap.back = i - 1; break;
                case "gloves": ap.gloves = i - 1; break;
                case "outfit": ap.outfit = i == 1 ? "scarecrow" : ""; break;
                case "show_armor": ap.showArmor = i == 0; break;
                case "cosmetic":
                {
                    var owned = Cosmetics.Owned(g);
                    ap.cosmetic = i <= 0 || i > owned.Count ? "" : owned[i - 1].id;
                    break;
                }
            }
        }

        Rgba Swatch(string key)
        {
            var c = g.Art.chars;
            var b = g.Art.baker;
            switch (key)
            {
                case "skin": return b.Swatch(c.skin[Mth.Clamp(ap.skin, 0, c.skin.Length - 1)]);
                case "iris": return b.Swatch(c.iris[Mth.Clamp(ap.iris, 0, c.iris.Length - 1)]);
                case "hair_color": return b.Swatch(c.hair[Mth.Clamp(ap.hairColor, 0, c.hair.Length - 1)]);
            }
            return b.Swatch(c.dye[Mth.Clamp(Index(key), 0, c.dye.Length - 1)]);
        }

        void Row(Gui ui, float x, ref float y, string label, string key, bool swatch = false)
        {
            var names = Names(key);
            int i = Mth.Clamp(Index(key), 0, names.Count - 1);
            int d = ui.Option(x, y, label, names[i], swatch, swatch ? Swatch(key) : Rgba.White);
            if (d != 0)
            {
                SetIndex(key, (i + d + names.Count) % names.Count);
                ap = g.Art.FixLook(ap);
            }
            y += 13;
        }

        void Randomize()
        {
            var c = g.Art.chars;
            var rnd = g.Rnd;
            ap.gender = rnd.Int(2);
            ap.build = rnd.Int(3);
            ap.skin = rnd.Int(c.skin.Length);
            ap.face = rnd.Int(4);
            ap.iris = rnd.Int(c.iris.Length);
            ap.hair = rnd.Int(c.Count("hair"));
            ap.hairColor = rnd.Int(c.hair.Length);
            ap.top = rnd.Int(c.Count("top"));
            ap.topColor = rnd.Int(c.dye.Length);
            ap.pants = rnd.Int(c.Count("pants"));
            ap.pantsColor = rnd.Int(c.dye.Length);
            ap.shoes = rnd.Int(c.Count("shoes"));
            ap.shoesColor = rnd.Int(c.dye.Length);
            ap.hat = rnd.Chance(0.4f) ? rnd.Int(c.Count("hat")) : -1;
            ap.mask = -1;
            ap.back = rnd.Chance(0.3f) ? rnd.Int(c.Count("back")) : -1;
            ap.gloves = rnd.Chance(0.3f) ? rnd.Int(c.Count("gloves")) : -1;
            ap = g.Art.FixLook(ap);
        }

        void Ensure()
        {
            if (ap != null) return;
            ap = edit ? g.Art.FixLook(g.P.appearance.Clone()) : g.Art.FixLook(g.DefaultLook());
            dolls = new CharAnim[3];
            var faces = new[] { Vec2.Down, Vec2.Right, Vec2.Up };
            for (int i = 0; i < 3; i++)
            {
                dolls[i] = new CharAnim(g.Art);
                dolls[i].Face(faces[i]);
            }
        }

        // ---- the same actions the buttons take, for tests and scripted input

        public Look Current { get { Ensure(); return ap; } }

        public void StepOption(string key, int d)
        {
            Ensure();
            int n = Names(key).Count;
            SetIndex(key, (Index(key) + d + n) % n);
            ap = g.Art.FixLook(ap);
        }

        public void RandomizeLook() { Ensure(); Randomize(); }
        public void SetName(string n) { playerName = n; }

        public void Finish()
        {
            Ensure();
            if (edit)
            {
                g.P.appearance = g.Art.FixLook(ap);
                g.Changed();
                g.ClosePanel();
                return;
            }
            string n = playerName.Trim();
            if (n == "") n = "Farmhand";
            g.StartNewGame(n, ap);
        }

        public override void Build(Gui ui, int w, int h)
        {
            Ensure();
            float dt = Delta();
            clock += dt;
            var r = ui.r;
            bool hasOutfit = edit && g.P.outfits.Contains("scarecrow");
            bool hasCosmetic = edit && Cosmetics.Owned(g).Count > 0;
            int rightRows = 10 + (hasOutfit ? 1 : 0) + (edit ? 1 : 0) + (hasCosmetic ? 1 : 0);
            int leftH = 60 + 3 + 7 * 13 + 2 + Gui.ButtonH;
            int colsH = Math.Max(leftH, rightRows * 13);
            var c = Open(ui, w, h, 392, colsH + 5 + Gui.ButtonH, edit ? "The mirror" : "The Old Arch grows you");

            // ---- the preview: front, side and back, showing off a move
            var well = new RectF(c.x, c.y, 182, 60);
            ui.Well(well);
            var stage = new RectF(well.x + 3, well.y + 3, well.w - 6, well.h - 6);
            r.SetClip(stage);
            for (int x = 0; x <= (int)stage.w / 16; x++)
                for (int y = 0; y <= (int)stage.h / 16; y++)
                {
                    if (g.Art.tiles.TryGetValue("grass_" + StageGrass[(x * 3 + y * 5) % 6], out var tc)) r.Tile(tc, stage.x + x * 16, stage.y + y * 16 + 6);
                }
            r.Rect(stage.x, stage.y, stage.w, 6, Rgba.Hex("7db356"));
            string move = Moves[(int)(clock / 3f) % Moves.Length];
            var armor = edit ? g.P.armor : null;
            for (int i = 0; i < 3; i++)
            {
                dolls[i].look = ap;
                dolls[i].armor = armor;
                dolls[i].Play(move);
                dolls[i].Step(dt);
                dolls[i].Draw(r, new Vec2(stage.x + 38 + i * 50, stage.y + 47));
            }
            r.ClearClip();

            // ---- body
            float lx = c.x, ly = c.y + 63;
            Row(ui, lx, ref ly, "Body", "gender");
            Row(ui, lx, ref ly, "Build", "build");
            Row(ui, lx, ref ly, "Skin", "skin", true);
            Row(ui, lx, ref ly, "Face", "face");
            Row(ui, lx, ref ly, "Eyes", "iris", true);
            Row(ui, lx, ref ly, "Hair", "hair");
            Row(ui, lx, ref ly, "Hair color", "hair_color", true);
            if (ui.Button(new RectF(lx, ly + 2, 182, Gui.ButtonH), "Surprise me")) Randomize();

            // ---- wardrobe
            float rx = c.x + 190, ry = c.y;
            Row(ui, rx, ref ry, "Top", "top");
            Row(ui, rx, ref ry, "Top dye", "top_color", true);
            Row(ui, rx, ref ry, "Bottoms", "pants");
            Row(ui, rx, ref ry, "Bottoms dye", "pants_color", true);
            Row(ui, rx, ref ry, "Shoes", "shoes");
            Row(ui, rx, ref ry, "Shoe dye", "shoes_color", true);
            Row(ui, rx, ref ry, "Headwear", "hat");
            Row(ui, rx, ref ry, "Mask", "mask");
            Row(ui, rx, ref ry, "Back", "back");
            Row(ui, rx, ref ry, "Gloves", "gloves");
            if (hasOutfit) Row(ui, rx, ref ry, "Outfit", "outfit");
            if (hasCosmetic)
            {
                Row(ui, rx, ref ry, "Trophy", "cosmetic");
                if (ap.cosmetic != "")
                {
                    string rar = Cosmetics.Rarity(g, ap.cosmetic);
                    ui.r.Text("  " + char.ToUpperInvariant(rar[0]) + rar.Substring(1) + " trophy", rx, ry - 2, Cosmetics.RarityColor(rar), false);
                    ry += 9;
                }
            }
            if (edit) Row(ui, rx, ref ry, "Armor", "show_armor");

            // ---- bottom bar
            float by = c.y + colsH + 5;
            if (edit)
            {
                if (ui.Button(new RectF(MathF.Round(c.x + (c.w - 70) * 0.5f), by, 70, Gui.ButtonH), "Done")) Finish();
                return;
            }
            const string go = "Step through the arch";
            int backW = ui.TextButtonWidth("Back"), goW = ui.TextButtonWidth(go), labelW = ui.Small.Width("Name");
            float total = backW + 8 + labelW + 4 + 110 + 6 + goW;
            float bx = MathF.Round(c.x + (c.w - total) * 0.5f);
            bool back = ui.Button(new RectF(bx, by, backW, Gui.ButtonH), "Back");
            bx += backW + 8;
            ui.Label("Name", bx, by + 4);
            bx += labelW + 4;
            ui.TextField(new RectF(bx, by, 110, Gui.ButtonH), ref playerName, 16);
            bx += 116;
            bool done = ui.Button(new RectF(bx, by, goW, Gui.ButtonH), go);
            if (back) g.ShowTitle();
            else if (done) Finish();
        }
    }
}
