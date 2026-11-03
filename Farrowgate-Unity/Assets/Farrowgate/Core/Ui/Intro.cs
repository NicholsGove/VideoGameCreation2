// What comes before the title: the Aether Studios logo on every launch, and
// the story, told once on a new game (and again from the title's Story
// button). Everything is drawn from the game's own pixel art: the crystal
// and its stars from rectangles, the story's scenes from the same tiles,
// props and characters as the farm and the Cuttings.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// Small drawing helpers shared by the logo, the story and the title.
    public static class IntroArt
    {
        public static readonly Rgba Night = Rgba.Hex("0b0916");
        public static readonly Rgba AetherLight = Rgba.Hex("bff0ff");
        public static readonly Rgba AetherMid = Rgba.Hex("6fb6f2");
        public static readonly Rgba AetherDark = Rgba.Hex("4656b8");
        public static readonly Rgba AetherDeep = Rgba.Hex("241f5c");
        public static readonly Rgba AetherGlow = Rgba.Hex("8fd8ff");

        public static float Ease(float k)
        {
            k = Mth.Clamp(k, 0f, 1f);
            return 1f - (1f - k) * (1f - k) * (1f - k);
        }

        /// A fixed scatter of points, the same every time for one seed.
        public static Vec2[] Scatter(int n, int seed, float w, float h)
        {
            var o = new Vec2[n];
            uint s = (uint)seed * 2654435761u + 1u;
            float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xffffff) / 16777216f; }
            for (int i = 0; i < n; i++) o[i] = new Vec2(Next() * w, Next() * h);
            return o;
        }

        /// The Aether crystal: a tall shard, lit from the upper left, drawn row by
        /// row in whole pixels. `size` 1 is the logo's crystal; 0.5 a small one.
        public static void Crystal(RenderList r, float cx, float cy, float alpha, float size = 1f, float shine = -1f)
        {
            cx = MathF.Round(cx);
            cy = MathF.Round(cy);
            int top = (int)MathF.Round(-20 * size), waist = (int)MathF.Round(-6 * size), bottom = (int)MathF.Round(18 * size);
            float maxW = 10f * size;
            for (int y = top; y <= bottom; y++)
            {
                float k = y < waist ? (float)(y - top) / Math.Max(1, waist - top) : (float)(bottom - y) / Math.Max(1, bottom - waist);
                int hw = Math.Max(0, (int)MathF.Round(maxW * k));
                float py = cy + y;
                if (hw == 0) { r.Rect(cx - 1, py, 2, 1, AetherDeep.WithA(alpha)); continue; }
                // outline, the lit left face, the shaded right face
                r.Rect(cx - hw - 1, py, hw * 2 + 2, 1, AetherDeep.WithA(alpha));
                r.Rect(cx - hw, py, hw, 1, (y < waist ? AetherLight : AetherMid).WithA(alpha));
                r.Rect(cx, py, hw, 1, (y < waist ? AetherMid : AetherDark).WithA(alpha));
                // the facet that runs down the middle of the crown
                if (y < waist && hw > 3) r.Rect(cx - 1, py, 2, 1, Rgba.White.WithA(alpha * 0.85f));
                // a sweep of light across the face
                if (shine >= 0f)
                {
                    float sy = top + (bottom - top) * shine;
                    if (Math.Abs(y - sy) < 2f * size) r.Rect(cx - hw, py, hw * 2, 1, Rgba.White.WithA(alpha * 0.7f));
                }
            }
            // the waist edge and a glint on the upper left
            int ww = (int)MathF.Round(maxW);
            r.Rect(cx - ww, cy + waist, ww * 2, 1, AetherDeep.WithA(alpha * 0.8f));
            r.Rect(cx - (int)(4 * size) - 1, cy + top + (int)(7 * size), 1, Math.Max(1, (int)(3 * size)), Rgba.White.WithA(alpha));
        }

        /// A soft round glow made of a few stacked discs.
        public static void Glow(RenderList r, float cx, float cy, float radius, Rgba color, float strength)
        {
            for (int i = 0; i < 7; i++)
            {
                float rr = radius * (1f - i * 0.13f);
                r.Disc(cx, cy, rr, rr * 0.92f, color.WithA(Mth.Clamp(strength * (0.035f + i * 0.022f), 0f, 1f)));
            }
        }

        /// Ground tiles across a rectangle, scrolled by `ox`, `oy` (whole pixels).
        public static void Ground(RenderList r, ArtDb art, RectF rc, float ox, float oy, Func<int, int, string> pick)
        {
            int x0 = (int)Math.Floor(ox / 16f), y0 = (int)Math.Floor(oy / 16f);
            for (int ty = y0; ty <= y0 + (int)(rc.h / 16f) + 1; ty++)
                for (int tx = x0; tx <= x0 + (int)(rc.w / 16f) + 1; tx++)
                {
                    string name = pick(tx, ty);
                    if (name == null || !art.tiles.TryGetValue(name, out var c)) continue;
                    r.Tile(c, MathF.Round(rc.x + tx * 16 - ox), MathF.Round(rc.y + ty * 16 - oy));
                }
        }

        public static string Grass(int tx, int ty)
        {
            int[] pick = { 0, 0, 0, 1, 1, 2, 3, 4, 5, 2 };
            int i = ((tx * 7 + ty * 13 + Math.Abs(tx * ty) % 5) % 10 + 10) % 10;
            return "grass_" + pick[i];
        }

        /// Letters spaced out, centred on `cx`.
        public static void Spaced(RenderList r, string text, float cx, float y, Rgba color, PixelFont font, int gap, int shown = int.MaxValue)
        {
            float w = 0;
            foreach (char ch in text) w += font.Width(ch.ToString()) + gap;
            w -= gap;
            float x = MathF.Round(cx - w * 0.5f);
            int i = 0;
            foreach (char ch in text)
            {
                if (i++ >= shown) break;
                string s = ch.ToString();
                r.Text(s, x, y, color, true, font);
                x += font.Width(s) + gap;
            }
        }
    }

    /// The studio's logo: a crystal rises out of the stars and the name writes
    /// itself under it. Any key or click skips it; it never repeats a launch.
    public sealed class SplashPanel : Panel
    {
        public const string Studio = "AETHER STUDIOS";
        public const float Length = 3.8f;
        readonly Action done;
        readonly Vec2[] stars = IntroArt.Scatter(70, 7, 1f, 1f);
        readonly Vec2[] motes = IntroArt.Scatter(16, 11, 1f, 1f);
        public float t;
        bool chimed, finished;

        public SplashPanel(Action done)
        {
            this.done = done;
            name = "splash";
            closable = false;
        }

        public bool Finished => finished;

        public void Finish()
        {
            if (finished) return;
            finished = true;
            done?.Invoke();
        }

        public override void Build(Gui ui, int w, int h)
        {
            t += Delta();
            var r = ui.r;
            r.Rect(0, 0, w, h, IntroArt.Night);
            if (t > 0.35f && ui.AnyPressed()) { Finish(); return; }
            if (t >= Length) { Finish(); return; }

            // the stars come out and twinkle
            float starsIn = Mth.Clamp(t / 0.6f, 0f, 1f);
            for (int i = 0; i < stars.Length; i++)
            {
                float tw = 0.55f + 0.45f * MathF.Sin(g.UiClock * (1.3f + (i % 5) * 0.4f) + i);
                var c = (i % 7 == 0 ? IntroArt.AetherGlow : Ink.Cream).WithA(starsIn * tw * (i % 3 == 0 ? 0.9f : 0.45f));
                r.Rect(MathF.Round(stars[i].x * w), MathF.Round(stars[i].y * h), 1, 1, c);
            }

            float cx = w * 0.5f, cy = h * 0.5f - 18;
            float rise = IntroArt.Ease((t - 0.25f) / 1.1f);
            float alpha = Mth.Clamp((t - 0.25f) / 0.5f, 0f, 1f);
            float y = cy + (1f - rise) * 46f + MathF.Sin(g.UiClock * 2f) * 1.5f * rise;
            float pulse = 0.8f + 0.2f * MathF.Sin(g.UiClock * 3f);
            IntroArt.Glow(r, cx, y, 46f * rise + 8f, IntroArt.AetherGlow, alpha * pulse);

            // three small shards circle it
            for (int i = 0; i < 3; i++)
            {
                float a = g.UiClock * 1.4f + i * Mth.Pi * 2f / 3f;
                float ox = MathF.Cos(a) * 30f, oy = MathF.Sin(a) * 8f;
                if (oy < 0) IntroArt.Crystal(r, cx + ox, y + oy + 2, alpha * 0.8f, 0.3f);
            }
            float shine = t > 1.5f && t < 2.1f ? (t - 1.5f) / 0.6f : -1f;
            IntroArt.Crystal(r, cx, y, alpha, 1.4f, shine);
            for (int i = 0; i < 3; i++)
            {
                float a = g.UiClock * 1.4f + i * Mth.Pi * 2f / 3f;
                float ox = MathF.Cos(a) * 30f, oy = MathF.Sin(a) * 8f;
                if (oy >= 0) IntroArt.Crystal(r, cx + ox, y + oy + 2, alpha, 0.3f);
            }
            // motes drift up from it
            for (int i = 0; i < motes.Length; i++)
            {
                float k = Mth.Fmod(g.UiClock * 0.35f + motes[i].y, 1f);
                float mx = cx + (motes[i].x - 0.5f) * 50f + MathF.Sin(k * 6f + i) * 3f;
                r.Rect(MathF.Round(mx), MathF.Round(y + 16 - k * 60f), 1, 1, IntroArt.AetherLight.WithA(alpha * (1f - k) * 0.8f));
            }

            if (!chimed && t >= 1.0f)
            {
                chimed = true;
                g.Sfx("chime");
            }
            // the name, one letter at a time, then "presents"
            int shown = (int)Math.Floor((t - 1.25f) / 0.055f);
            if (shown > 0) IntroArt.Spaced(r, Studio, cx, cy + 40, Ink.Cream, ui.Head, 3, shown);
            float pres = Mth.Clamp((t - 2.25f) / 0.4f, 0f, 1f);
            if (pres > 0f) r.TextCentered("presents", cx, cy + 40 + ui.Head.line + 6, IntroArt.AetherGlow.WithA(pres), false);

            float fade = Mth.Clamp((t - (Length - 0.55f)) / 0.55f, 0f, 1f);
            if (fade > 0f) r.Rect(0, 0, w, h, IntroArt.Night.WithA(fade));
        }
    }

    /// The story, as a storybook of pixel scenes with a line of text each.
    /// Accept reveals the line, then turns the page; Esc or B skips it all.
    public sealed class StoryPanel : Panel
    {
        sealed class Slide
        {
            public string text;
            public Action<RenderList, RectF, float> draw;
        }

        readonly Action done;
        readonly List<Slide> slides = new List<Slide>();
        public int page;
        public float pageT;
        bool finished;
        CharAnim[] folk;
        CharAnim waker;
        readonly Vec2[] fireflies = IntroArt.Scatter(14, 3, 1f, 1f);

        public StoryPanel(Action done)
        {
            this.done = done;
            name = "story";
            closable = false;
            slides.Add(new Slide { text = "Farrowgate was a farm like any other: good soil, a deep well, and a quiet road to market.", draw = FarmDay });
            slides.Add(new Slide { text = "Then, on the longest night of the year, the Old Arch rose out of the field, humming with a light no one could name.", draw = ArchRises });
            slides.Add(new Slide { text = "Beneath it the Cuttings wound twenty floors down. On every floor, something waited: the keepers.", draw = Cuttings });
            slides.Add(new Slide { text = "The farmers who went through did not come back. The fields went to seed, and the arch kept waiting.", draw = Abandoned });
            slides.Add(new Slide { text = "Until the morning you woke beside it, with a name and nothing else.", draw = Waking });
        }

        public int Pages => slides.Count;
        public bool Finished => finished;
        int Chars => (int)(pageT * 42f);
        bool TextDone => Chars >= slides[page].text.Length;

        public void Finish()
        {
            if (finished) return;
            finished = true;
            done?.Invoke();
        }

        /// Accept: the whole line if it is still being written, else the next page.
        public void Next()
        {
            if (!TextDone) { pageT = slides[page].text.Length / 42f + 0.01f; return; }
            g.Sfx("ui", 1.1f);
            if (page + 1 >= slides.Count) { Finish(); return; }
            page++;
            pageT = 0f;
        }

        void People()
        {
            if (folk != null) return;
            var a = new Look { gender = 0, build = 2, skin = 5, hair = 11, hairColor = 0, top = 1, topColor = 10, pants = 2, pantsColor = 7, hat = -1, back = 0 };
            var b = new Look { gender = 1, build = 1, skin = 1, hair = 9, hairColor = 4, top = 9, topColor = 2, pants = 7, pantsColor = 9, shoes = 5, hat = 0 };
            folk = new[] { new CharAnim(g.Art) { look = g.Art.FixLook(a) }, new CharAnim(g.Art) { look = g.Art.FixLook(b) } };
            folk[0].Face(Vec2.Right);
            folk[1].Face(Vec2.Left);
            waker = new CharAnim(g.Art) { look = g.Art.FixLook(g.DefaultLook()) };
            waker.Face(Vec2.Up);
        }

        public override void Build(Gui ui, int w, int h)
        {
            float dt = Delta();
            pageT += dt;
            People();
            var r = ui.r;
            r.Rect(0, 0, w, h, IntroArt.Night);
            if (ui.Pressed(Act.UiCancel) || ui.Pressed(Act.Pause)) { Finish(); return; }
            if (pageT > 0.2f && (ui.Pressed(Act.UiAccept) || ui.Pressed(Act.Click) || ui.Pressed(Act.Interact))) Next();
            if (finished) return;

            int sw = Math.Min(w - 40, 336), sh = Math.Min(h - 96, 156);
            var scene = new RectF(MathF.Round((w - sw) * 0.5f), 18, sw, sh);
            // the scene, in a dark frame
            r.Rect(scene.x - 3, scene.y - 3, scene.w + 6, scene.h + 6, IntroArt.AetherDeep);
            r.Rect(scene.x - 2, scene.y - 2, scene.w + 4, scene.h + 4, Rgba.Hex("3a2e4a"));
            r.SetClip(scene);
            slides[page].draw(r, scene, pageT);
            float fadeIn = 1f - Mth.Clamp(pageT / 0.45f, 0f, 1f);
            if (fadeIn > 0f) r.Rect(scene, IntroArt.Night.WithA(fadeIn));
            r.ClearClip();

            // the line, written out, in a paper box
            var box = new RectF(scene.x, scene.Bottom + 8, scene.w, 40);
            r.Box("panel", box);
            string text = slides[page].text;
            string part = text.Substring(0, Math.Min(text.Length, Math.Max(0, Chars)));
            r.Paragraph(part, box.x + 10, box.y + 8, (int)box.w - 20, Ink.Text);

            // which page, and how to go on
            for (int i = 0; i < slides.Count; i++)
                r.Rect(MathF.Round(w * 0.5f - slides.Count * 4 + i * 8), box.Bottom + 7, 4, 4, i == page ? Ink.Gold : Ink.Muted);
            string next = g.Label(Act.UiAccept) + (TextDone ? (page + 1 < slides.Count ? ": next" : ": begin") : ": show all");
            r.Text(next, box.Right - ui.Small.Width(next), box.Bottom + 5, TextDone ? Ink.Cream : Ink.Dim, true);
            r.Text(g.Label(Act.UiCancel) + ": skip", box.x, box.Bottom + 5, Ink.Dim, true);
        }

        // ------------------------------------------------------------ the scenes

        void Prop(RenderList r, RectF rc, string name, float x, float y, float ox, int frame = 0, Rgba? tint = null)
        {
            if (!g.Art.HasProp(name)) return;
            r.Prop(name, MathF.Round(rc.x + x - ox), MathF.Round(rc.y + y), frame, false, tint ?? Rgba.White);
        }

        void Tint(RenderList r, RectF rc, Rgba c) { r.Rect(rc, c); }

        void FarmDay(RenderList r, RectF rc, float t)
        {
            float ox = MathF.Round(t * 5f);
            var art = g.Art;
            IntroArt.Ground(r, art, rc, ox, 0, (tx, ty) => ty == 6 || ty == 7 ? "path_10" : IntroArt.Grass(tx, ty));
            Prop(r, rc, "hut", 92, 74, ox);
            Prop(r, rc, "htree_0", 30, 46, ox);
            Prop(r, rc, "htree_1", 250, 52, ox);
            Prop(r, rc, "htree_0", 380, 40, ox);
            Prop(r, rc, "well", 196, 72, ox);
            for (int i = 0; i < 6; i++) Prop(r, rc, "crop_sunwheat", 220 + i * 14, 138, ox, 3);
            for (int i = 0; i < 6; i++) Prop(r, rc, "fence_h", 214 + i * 16, 150, ox);
            Prop(r, rc, "cart", 330, 112, ox);
            folk[0].Play("walk");
            folk[0].Step(1f / 60f);
            folk[0].Draw(r, new Vec2(MathF.Round(rc.x + 140 + t * 9f - ox), rc.y + 112));
            folk[1].Play("idle");
            folk[1].Step(1f / 60f);
            folk[1].Draw(r, new Vec2(MathF.Round(rc.x + 262 - ox), rc.y + 104));
            Tint(r, rc, new Rgba(1f, 0.86f, 0.55f, 0.08f));
        }

        void ArchRises(RenderList r, RectF rc, float t)
        {
            var art = g.Art;
            float rise = IntroArt.Ease(t / 2.5f);
            IntroArt.Ground(r, art, rc, 0, 0, IntroArt.Grass);
            Prop(r, rc, "htree_1", 40, 60, 0);
            Prop(r, rc, "htree_0", 300, 70, 0);
            Prop(r, rc, "bush", 90, 130, 0);
            Tint(r, rc, new Rgba(0.04f, 0.06f, 0.2f, 0.62f));
            float gx = rc.x + rc.w * 0.5f, gy = rc.y + 112 + (1f - rise) * 20f;
            float pulse = 0.75f + 0.25f * MathF.Sin(g.UiClock * 2.4f);
            IntroArt.Glow(r, gx, gy - 18, 64f * rise, IntroArt.AetherGlow, pulse * rise);
            r.SetClip(new RectF(rc.x, rc.y, rc.w, rc.y + 116 - rc.y));
            r.Prop("gate_home", MathF.Round(gx), MathF.Round(gy), (int)(g.UiClock * 8f) % Math.Max(1, art.Prop("gate_home").frames));
            r.SetClip(rc);
            // earth thrown up as it rises
            for (int i = 0; i < 10; i++)
            {
                float k = Mth.Fmod(t * 0.7f + i * 0.1f, 1f);
                r.Rect(MathF.Round(gx - 30 + i * 6 + MathF.Sin(i * 3f) * 4f), MathF.Round(rc.y + 114 - k * 30f * (1f - rise * 0.6f)), 2, 2, Rgba.Hex("6b4a33").WithA((1f - k) * (1f - rise * 0.8f)));
            }
            for (int i = 0; i < 18; i++)
            {
                float k = Mth.Fmod(g.UiClock * 0.3f + i * 0.057f, 1f);
                r.Rect(MathF.Round(gx - 26 + (i * 37 % 52)), MathF.Round(gy - 10 - k * 70f), 1, 1, IntroArt.AetherLight.WithA(rise * (1f - k)));
            }
        }

        void Cuttings(RenderList r, RectF rc, float t)
        {
            var art = g.Art;
            float oy = MathF.Round(t * 3f);
            string floorTile = art.tiles.ContainsKey("floor_0") ? "floor_0" : "cave_2";
            IntroArt.Ground(r, art, rc, 0, oy, (tx, ty) => tx < 2 || tx > rc.w / 16 - 3 ? "cave_2" : floorTile);
            Prop(r, rc, "echo_pillar_a", 60, 70 - oy, 0);
            Prop(r, rc, "echo_pillar_b", rc.w - 60, 80 - oy, 0);
            Prop(r, rc, "bones", 110, 130 - oy, 0);
            Prop(r, rc, "echo_stal_a", 230, 140 - oy, 0);
            Prop(r, rc, "chest", 280, 120 - oy, 0);
            Tint(r, rc, new Rgba(0.03f, 0.02f, 0.08f, 0.55f));
            // lamps along the walls
            foreach (var lx in new[] { 40f, rc.w - 40f })
            {
                float fl = 0.8f + 0.2f * MathF.Sin(g.UiClock * 9f + lx);
                IntroArt.Glow(r, rc.x + lx, rc.y + 60 - oy, 26f, Rgba.Hex("ffb35a"), fl * 0.9f);
                Prop(r, rc, "b_threshold_lamp", lx, 70 - oy, 0);
            }
            // the keeper: a shape too big for the room, and its eyes
            float cx = rc.x + rc.w * 0.5f, cy = rc.y + 56;
            float breathe = MathF.Sin(g.UiClock * 1.2f) * 2f;
            r.Disc(cx, cy + breathe, 70f, 40f, new Rgba(0.02f, 0.01f, 0.04f, 0.85f));
            r.Disc(cx - 40, cy + 18 + breathe, 26f, 22f, new Rgba(0.02f, 0.01f, 0.04f, 0.85f));
            r.Disc(cx + 40, cy + 18 + breathe, 26f, 22f, new Rgba(0.02f, 0.01f, 0.04f, 0.85f));
            float blink = Mth.Fmod(g.UiClock, 4f) < 0.12f ? 0f : 1f;
            float eyes = Mth.Clamp((t - 0.6f) / 0.8f, 0f, 1f) * blink;
            foreach (var ex in new[] { -12f, 12f })
            {
                IntroArt.Glow(r, cx + ex, cy + breathe, 8f, Rgba.Hex("ff4a3a"), eyes);
                r.Rect(MathF.Round(cx + ex - 2), MathF.Round(cy + breathe - 1), 4, 2, Rgba.Hex("ffd0a0").WithA(eyes));
            }
        }

        void Abandoned(RenderList r, RectF rc, float t)
        {
            var art = g.Art;
            float ox = MathF.Round(t * 4f);
            IntroArt.Ground(r, art, rc, ox, 0, IntroArt.Grass);
            Prop(r, rc, "hut", 100, 78, ox, 0, new Rgba(0.75f, 0.7f, 0.7f, 1f));
            Prop(r, rc, "b_orchard_tree_dead", 40, 70, ox);
            Prop(r, rc, "b_hollow_tree_dead", 236, 58, ox);
            Prop(r, rc, "deadbush", 160, 120, ox);
            Prop(r, rc, "deadbush", 250, 140, ox);
            Prop(r, rc, "deadbush", 120, 150, ox);
            Prop(r, rc, "deadbush", 330, 140, ox);
            Prop(r, rc, "fence_h", 200, 100, ox);
            Prop(r, rc, "fence_h", 232, 104, ox);
            Prop(r, rc, "bush", 60, 140, ox);
            Tint(r, rc, new Rgba(0.75f, 0.36f, 0.2f, 0.28f));
            // the arch, far off, still glowing
            float gx = rc.x + 300 - ox, gy = rc.y + 86;
            IntroArt.Glow(r, gx, gy - 16, 30f, IntroArt.AetherGlow, 0.6f + 0.2f * MathF.Sin(g.UiClock * 2f));
            Prop(r, rc, "gate_home", 300, 86, ox, (int)(g.UiClock * 8f) % Math.Max(1, art.Prop("gate_home").frames), new Rgba(0.8f, 0.8f, 0.9f, 1f));
            // leaves blowing past
            for (int i = 0; i < 8; i++)
            {
                float k = Mth.Fmod(g.UiClock * 0.12f + i * 0.13f, 1f);
                r.Rect(MathF.Round(rc.x + k * rc.w), MathF.Round(rc.y + 20 + i * 16 + MathF.Sin(k * 12f + i) * 6f), 2, 1, (i % 2 == 0 ? Rgba.Hex("c9763a") : Rgba.Hex("a8a040")).WithA(0.9f));
            }
        }

        void Waking(RenderList r, RectF rc, float t)
        {
            var art = g.Art;
            IntroArt.Ground(r, art, rc, 0, 0, (tx, ty) => tx == (int)(rc.w / 32) && ty > 6 ? "path_5" : IntroArt.Grass(tx, ty));
            float gx = rc.x + MathF.Round(rc.w / 32) * 16 + 8, gy = rc.y + 100;
            Prop(r, rc, "htree_0", 40, 60, 0);
            Prop(r, rc, "htree_1", rc.w - 50, 70, 0);
            Prop(r, rc, "bush", 70, 130, 0);
            Prop(r, rc, "lantern", gx - rc.x - 30, 104, 0);
            Prop(r, rc, "lantern", gx - rc.x + 30, 104, 0);
            IntroArt.Glow(r, gx, gy - 18, 40f, IntroArt.AetherGlow, 0.7f + 0.2f * MathF.Sin(g.UiClock * 2.4f));
            r.Prop("gate_home", gx, gy, (int)(g.UiClock * 8f) % Math.Max(1, art.Prop("gate_home").frames));
            // you, lying and then standing as the light comes up
            waker.Play("idle");
            waker.Step(1f / 60f);
            waker.alpha = Mth.Clamp((t - 0.3f) / 0.8f, 0f, 1f);
            waker.Draw(r, new Vec2(gx, gy + 36));
            float dawn = 1f - Mth.Clamp(t / 3f, 0f, 1f);
            Tint(r, rc, new Rgba(0.15f, 0.12f, 0.3f, 0.45f * dawn));
            Tint(r, rc, new Rgba(1f, 0.82f, 0.55f, 0.1f * (1f - dawn)));
            for (int i = 0; i < fireflies.Length && dawn > 0.05f; i++)
            {
                float fx = rc.x + fireflies[i].x * rc.w + MathF.Sin(g.UiClock * 0.7f + i) * 8f;
                float fy = rc.y + fireflies[i].y * rc.h + MathF.Cos(g.UiClock * 0.9f + i * 2f) * 5f;
                float on = 0.5f + 0.5f * MathF.Sin(g.UiClock * 3f + i * 1.7f);
                r.Rect(MathF.Round(fx), MathF.Round(fy), 1, 1, Rgba.Hex("e8f080").WithA(on * dawn));
            }
        }
    }

    /// Who made it.
    public sealed class CreditsPanel : Panel
    {
        float t;

        public CreditsPanel() { name = "credits"; }

        public static readonly string[][] Lines =
        {
            new[] { "A game by", "Aether Studios" },
            new[] { "Design, code, pixel art and music", "Aether Studios" },
            new[] { "Built with", "Unity" },
            new[] { "Every picture and every note", "made for this game, in code" },
            new[] { "Thank you for playing", "" },
        };

        public override void Build(Gui ui, int w, int h)
        {
            t += Delta();
            var c = Open(ui, w, h, 260, 30 + Lines.Length * 26 + 6 + Gui.ButtonH, "Credits");
            var r = ui.r;
            IntroArt.Glow(r, c.x + c.w * 0.5f, c.y + 14, 20f, IntroArt.AetherGlow, 0.6f);
            IntroArt.Crystal(r, c.x + c.w * 0.5f, c.y + 14 + MathF.Sin(g.UiClock * 2f), 1f, 0.55f);
            float y = c.y + 34;
            foreach (var l in Lines)
            {
                r.TextCentered(l[0], c.x + c.w * 0.5f, y, Ink.Muted, false);
                if (l[1] != "") r.TextCentered(l[1], c.x + c.w * 0.5f, y + 10, Ink.Text, false, ui.Head);
                y += 26;
            }
            if (ui.Button(new RectF(c.x + c.w * 0.5f - 40, y + 4, 80, Gui.ButtonH), "Back")) g.ClosePanel();
        }
    }
}
