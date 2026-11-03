// The two full screens: the title, and the character creator (which is
// also the mirror at home). The logo and the story are in Intro.cs.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// Title screen: the farm around the Old Arch, alive at the time of day it
    /// is for the player (morning light, drifting clouds and birds, a sunset,
    /// or a night of lanterns and fireflies), the arch glowing, and the
    /// player's own character standing by it when there is a save. Built from
    /// the same tiles, props and characters as the game.
    public sealed class TitlePanel : Panel
    {
        const int T = 16;
        static readonly int[] GrassPick = { 0, 0, 0, 1, 1, 2, 3, 4, 5, 2 };

        /// The clock the scene follows (tests and screenshots set their own).
        public static Func<DateTime> Now = () => DateTime.Now;

        public enum Phase { Morning, Day, Sunset, Night }

        public static Phase PhaseAt(DateTime t)
        {
            int h = t.Hour;
            if (h >= 5 && h < 8) return Phase.Morning;
            if (h >= 8 && h < 17) return Phase.Day;
            if (h >= 17 && h < 20) return Phase.Sunset;
            return Phase.Night;
        }

        struct Item
        {
            public float y;
            public string prop;
            public Vec2 pos;
            public int frames;
            public float fps;
            public CharAnim who;
        }

        /// What the title knows about the save, read without loading the game.
        public sealed class SaveCard
        {
            public string name = "", cls = "";
            public int level = 1, day = 1, floor;
            public Look look;
            public Dictionary<string, string> armor;
        }

        readonly List<Item> items = new List<Item>();
        readonly HashSet<long> paths = new HashSet<long>();
        readonly Vec2[] fireflies = IntroArt.Scatter(22, 5, 1f, 1f);
        readonly Vec2[] clouds = IntroArt.Scatter(5, 9, 1f, 1f);
        readonly Vec2[] leaves = IntroArt.Scatter(9, 13, 1f, 1f);
        readonly List<Vec2> lanterns = new List<Vec2>();
        int builtW = -1, builtH = -1;
        CharAnim[] people;
        CharAnim hero;
        Vec2 heroAt, gateAt, fireAt;
        public float t;                 // seconds since it opened (the logo and menu animate in)
        bool cardRead;
        public SaveCard card;

        public TitlePanel()
        {
            name = "title";
            closable = false;
        }

        static long Key(int x, int y) => ((long)x << 20) ^ (long)(y & 0xfffff);

        /// Name, level, class and looks from the save, or null (no save, or one
        /// that cannot be read: the title still works, just without the card).
        public static SaveCard ReadCard(Game g)
        {
            try
            {
                if (!g.Host.HasSave()) return null;
                // the newest good save, as Continue would find it
                JObj d = null;
                for (int slot = 0; slot <= SaveFile.Backups && d == null; slot++)
                {
                    string text = slot == 0 ? g.Host.LoadSave() : g.Host.LoadBackup(slot);
                    if (!string.IsNullOrEmpty(text)) d = SaveFile.Unwrap(text, out _);
                }
                if (d == null) return null;
                d = Save.Migrate(d);
                var p = PlayerState.FromJson(d.Obj("p"));
                var w = d.Obj("w");
                var c = new SaveCard { name = p.name, level = p.level, look = g.Art.FixLook(p.appearance), armor = p.armor, floor = p.highestFloor };
                if (w != null) c.day = Math.Max(1, w.Int("day", 1));
                var S = p.powers;
                if (S.awakened && S.classes.Count > 0)
                    c.cls = S.classes.Count > 1 ? (S.classes.Count >= 3 ? "All Class" : "Dual Class")
                        : g.Data.powers.classes.TryGetValue(S.classes[0], out var cd) ? cd.name : "";
                return c;
            }
            catch (Exception e)
            {
                g.Host.Log("title: the save could not be read for its card: " + e.Message);
                return null;
            }
        }

        void BuildScene(int w, int h)
        {
            builtW = w;
            builtH = h;
            items.Clear();
            paths.Clear();
            lanterns.Clear();
            int cx = w / T / 2, cy = h / T / 2 + 1;
            var mid = new Vec2(cx * T + 8, cy * T + 8);
            gateAt = mid;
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
            foreach (var d in placed)
            {
                items.Add(new Item { prop = d.Item1, pos = mid + new Vec2(d.Item2, d.Item3), frames = 1 });
                if (d.Item1 == "lantern") lanterns.Add(mid + new Vec2(d.Item2, d.Item3 - 12));
            }
            fireAt = mid + new Vec2(-70, 100);
            items.Add(new Item { prop = "campfire", pos = fireAt, frames = 4, fps = 8f });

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
            if (card != null)
            {
                // the player's own character, by the arch, ready to go down
                hero = new CharAnim(g.Art) { look = card.look, armor = card.armor };
                hero.Face(Vec2.Down);
                heroAt = mid + new Vec2(0, 34);
                items.Add(new Item { who = hero, pos = heroAt });
            }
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
            if (!cardRead)
            {
                cardRead = true;
                card = ReadCard(g);
                builtW = -1;
            }
            if (w != builtW || h != builtH) BuildScene(w, h);
            float dt = Delta();
            t += dt;
            var r = ui.r;
            var art = g.Art;
            var now = Now();
            var phase = PhaseAt(now);
            bool night = phase == Phase.Night;
            float clock = g.UiClock;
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

            // the light of the arch, under everything that stands
            float pulse = 0.75f + 0.25f * MathF.Sin(clock * 2.2f);
            IntroArt.Glow(r, gateAt.x, gateAt.y - 14, night ? 70f : 52f, IntroArt.AetherGlow, pulse * (night ? 1f : 0.65f));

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
                    int frame = it.frames > 1 ? (int)(clock * it.fps) % it.frames : 0;
                    r.Prop(it.prop, it.pos.x, it.pos.y, frame);
                }
            }

            // cloud shadows sliding over the fields by day
            if (!night)
                for (int i = 0; i < clouds.Length; i++)
                {
                    float x = Mth.Fmod(clouds[i].x * (w + 200) + clock * (6f + i * 1.5f), w + 200) - 100;
                    float cyy = 30 + clouds[i].y * (h - 60);
                    r.Disc(x, cyy, 60 + i * 9, 26 + i * 4, new Rgba(0.09f, 0.07f, 0.16f, 0.07f));
                    r.Disc(x + 34, cyy + 6, 40, 20, new Rgba(0.09f, 0.07f, 0.16f, 0.06f));
                }

            // the time of day over the whole scene
            switch (phase)
            {
                case Phase.Morning: r.Rect(0, 0, w, h, new Rgba(1f, 0.84f, 0.6f, 0.12f)); break;
                case Phase.Sunset: r.Rect(0, 0, w, h, new Rgba(0.92f, 0.42f, 0.22f, 0.24f)); break;
                case Phase.Night: r.Rect(0, 0, w, h, new Rgba(0.04f, 0.06f, 0.2f, 0.56f)); break;
            }
            if (night || phase == Phase.Sunset)
            {
                // lanterns, the campfire and the arch shine through the dark
                float k = night ? 1f : 0.5f;
                foreach (var l in lanterns) IntroArt.Glow(r, l.x, l.y, 26f, Rgba.Hex("ffc46a"), k * (0.85f + 0.15f * MathF.Sin(clock * 7f + l.x)));
                IntroArt.Glow(r, fireAt.x, fireAt.y - 6, 34f, Rgba.Hex("ff9a40"), k * (0.8f + 0.2f * MathF.Sin(clock * 11f)));
                IntroArt.Glow(r, gateAt.x, gateAt.y - 14, 40f, IntroArt.AetherGlow, k * pulse * 0.8f);
            }
            // sparks rising out of the arch
            for (int i = 0; i < 14; i++)
            {
                float k = Mth.Fmod(clock * 0.28f + i * 0.071f, 1f);
                float sx = gateAt.x - 14 + (i * 23 % 28) + MathF.Sin(k * 9f + i) * 2f;
                r.Rect(MathF.Round(sx), MathF.Round(gateAt.y - 8 - k * 60f), 1, 1, IntroArt.AetherLight.WithA((1f - k) * (night ? 1f : 0.8f)));
            }
            if (night)
                for (int i = 0; i < fireflies.Length; i++)
                {
                    float fx = fireflies[i].x * w + MathF.Sin(clock * 0.6f + i) * 10f;
                    float fy = 70 + fireflies[i].y * (h - 90) + MathF.Cos(clock * 0.8f + i * 2f) * 6f;
                    float on = Mth.Clamp(MathF.Sin(clock * 2.4f + i * 1.9f) * 1.5f, 0f, 1f);
                    if (on > 0.05f) r.Rect(MathF.Round(fx), MathF.Round(fy), 1, 1, Rgba.Hex("e8f080").WithA(on));
                }
            else
            {
                // birds crossing, wings up and down
                for (int i = 0; i < 3; i++)
                {
                    float bx = Mth.Fmod(clock * (22f + i * 5f) + i * 170f, w + 120) - 60;
                    float by = 74 + i * 11 + MathF.Sin(clock * 0.8f + i) * 4f;
                    bool up = ((int)(clock * 6f) + i) % 2 == 0;
                    var bc = new Rgba(0.18f, 0.14f, 0.2f, 0.9f);
                    r.Rect(MathF.Round(bx), MathF.Round(by), 1, 1, bc);
                    r.Rect(MathF.Round(bx - 2), MathF.Round(by + (up ? -1 : 1)), 2, 1, bc);
                    r.Rect(MathF.Round(bx + 1), MathF.Round(by + (up ? -1 : 1)), 2, 1, bc);
                }
                // leaves let go of the trees and drift down
                for (int i = 0; i < leaves.Length; i++)
                {
                    float k = Mth.Fmod(clock * 0.09f + leaves[i].y, 1f);
                    float lx = leaves[i].x * w + k * 40f + MathF.Sin(k * 14f + i) * 5f;
                    float ly = 40 + k * (h - 60);
                    var lc = phase == Phase.Sunset || i % 3 == 0 ? Rgba.Hex("c9763a") : Rgba.Hex("7aa040");
                    r.Rect(MathF.Round(lx), MathF.Round(ly), 2, 1, lc.WithA(Mth.Clamp((1f - k) * 3f, 0f, 1f)));
                }
            }

            // a soft darkening toward the top so the title reads
            for (int i = 0; i < 6; i++) r.Rect(0, i * 12, w, 12, new Rgba(0.09f, 0.07f, 0.11f, 0.30f - i * 0.05f));

            // the logo drops in and catches the light
            var logo = art.Piece("logo");
            float drop = IntroArt.Ease(t / 0.8f);
            float ly0 = MathF.Round(-logo.h + (18 + logo.h) * drop);
            float lx0 = MathF.Round((w - logo.w) * 0.5f);
            r.Ui("logo", lx0, ly0);
            float sweep = Mth.Fmod(t - 0.9f, 6f);
            if (t > 0.9f && sweep < 0.7f)
            {
                float sx = lx0 + sweep / 0.7f * (logo.w + 30) - 15;
                r.SetClip(new RectF(lx0, ly0, logo.w, logo.h));
                r.Rect(MathF.Round(sx), ly0, 4, logo.h, new Rgba(1f, 1f, 0.9f, 0.35f));
                r.Rect(MathF.Round(sx + 6), ly0, 2, logo.h, new Rgba(1f, 1f, 0.9f, 0.22f));
                r.ClearClip();
            }
            float tag = Mth.Clamp((t - 0.6f) / 0.6f, 0f, 1f);
            r.TextCentered("Tend your land. Step through the gate. Bring something home.", w * 0.5f, 18 + logo.h + 4, Ink.Cream.WithA(tag));

            // the player's card over their head
            if (card != null && hero != null)
            {
                string line = card.name + "   Lv " + card.level + (card.cls != "" ? "   " + card.cls : "");
                float cw = ui.Small.Width(line) + 10;
                var plate = new RectF(MathF.Round(heroAt.x - cw * 0.5f), MathF.Round(heroAt.y - 44), cw, 12);
                r.Rect(plate, new Rgba(0.09f, 0.07f, 0.11f, 0.7f));
                r.TextCentered(line, heroAt.x, plate.y + 2, Ink.Gold, false);
            }

            // the menu, sliding in from the left
            bool hasSave = card != null || g.Host.HasSave();
            var labels = new List<string>();
            if (hasSave) labels.Add("Continue");
            labels.AddRange(new[] { "New game", "Story", "Settings", "Controls", "Credits", "Quit" });
            int pw = 104, ph = 14 + labels.Count * Gui.ButtonH + (labels.Count - 1) * 2;
            float slide = IntroArt.Ease((t - 0.3f) / 0.6f);
            float px = MathF.Round(-pw + (14 + pw) * slide), py = MathF.Round(h - ph - 26);
            r.Box("panel", new RectF(px, py, pw, ph));
            float y = py + 7;
            Action act = null;
            foreach (var l in labels)
            {
                if (ui.Button(new RectF(px + 8, y, pw - 16, Gui.ButtonH), l)) act = Do(l);
                y += Gui.ButtonH + 2;
            }
            // what the save holds
            if (card != null)
            {
                var info = new RectF(w - 128, py, 114, 46);
                float k = IntroArt.Ease((t - 0.45f) / 0.6f);
                info.x = MathF.Round(w + 4 - (w + 4 - info.x) * k);
                r.Box("panel", info);
                r.Text(card.name, info.x + 8, info.y + 6, Ink.Text, false, ui.Head);
                r.Text("Level " + card.level + (card.cls != "" ? ", " + card.cls : ""), info.x + 8, info.y + 20, Ink.Text, false);
                r.Text("Day " + card.day + (card.floor > 0 ? ", deepest floor " + card.floor : ""), info.x + 8, info.y + 30, Ink.Muted, false);
            }
            r.Text("Vertical slice 0.4 (Unity)", 6, h - 12, Ink.Cream);
            string studio = "Aether Studios";
            r.Text(studio, w - 6 - ui.Small.Width(studio), h - 12, Ink.Cream);
            if (act != null) act();
        }

        Action Do(string label)
        {
            switch (label)
            {
                case "Continue": return g.ContinueGame;
                case "New game": return g.BeginNewGame;
                case "Story": return () => g.ShowStory(false);
                case "Settings": return () => g.OpenFromTitle(new SettingsPanel());
                case "Controls": return () => g.OpenFromTitle(new ControlsPanel());
                case "Credits": return () => g.OpenFromTitle(new CreditsPanel());
                case "Quit": return g.Host.Quit;
            }
            return null;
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
