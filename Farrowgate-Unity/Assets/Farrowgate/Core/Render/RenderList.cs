// What the game wants on screen, as plain data.
//
// Every frame the core fills a Frame: sorted lists of textured quads for the
// world, the lights and the interface. The platform layer only has to draw
// quads, so the same frame can be rendered by Unity on the GPU or by the
// small software renderer the tests use, pixel for pixel.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public struct Quad
    {
        public int sheet;
        public float sx, sy, sw, sh;     // source rectangle in the sheet, pixels
        public float x, y;               // where the pivot lands
        public float px, py;             // pivot inside the drawn rectangle, from its top-left
        public float w, h;               // drawn size (differs from the source when stretched)
        public float rot;                // radians, clockwise on screen
        public bool flipX, flipY;
        public Rgba tint;                // multiplied with the texture
        public Rgba flash;               // rgb to blend toward, a = how far (0..1)
        public int layer;
        public float key;                // order inside the layer (the ground-point y for sorted things)
        public int seq;
    }

    public static class Layers
    {
        public const int Ground = 0, Over = 1, Decal = 2, Overlay = 3, Sorted = 10, PlayerFx = 40, EntityUi = 45, Fx = 50, Fog = 55, Bullets = 60;
    }

    public sealed class RenderList
    {
        public readonly List<Quad> quads = new List<Quad>(2048);
        readonly ArtDb art;
        int seq;
        bool clipOn;
        RectF clip;
        public int layer;
        public float key;

        public RenderList(ArtDb art) { this.art = art; }

        public void Clear()
        {
            quads.Clear();
            seq = 0;
            clipOn = false;
            layer = 0;
            key = 0;
        }

        /// Sort by layer, then key, keeping insertion order for ties.
        public void Sort()
        {
            quads.Sort((a, b) =>
            {
                if (a.layer != b.layer) return a.layer.CompareTo(b.layer);
                if (a.key != b.key) return a.key.CompareTo(b.key);
                return a.seq.CompareTo(b.seq);
            });
        }

        public void SetClip(RectF r) { clipOn = true; clip = r; }
        public void ClearClip() { clipOn = false; }

        public void Add(Quad q)
        {
            q.layer = layer;
            q.key = key;
            q.seq = seq++;
            if (q.tint.a == 0 && q.tint.r == 0 && q.tint.g == 0 && q.tint.b == 0) q.tint = Rgba.White;
            if (clipOn && q.rot == 0)
            {
                // trim an unrotated quad to the clip rectangle
                float x0 = q.x - q.px, y0 = q.y - q.py, x1 = x0 + q.w, y1 = y0 + q.h;
                float cx0 = Math.Max(x0, clip.x), cy0 = Math.Max(y0, clip.y), cx1 = Math.Min(x1, clip.Right), cy1 = Math.Min(y1, clip.Bottom);
                if (cx1 <= cx0 || cy1 <= cy0) return;
                if (cx0 != x0 || cy0 != y0 || cx1 != x1 || cy1 != y1)
                {
                    float kx = q.sw / q.w, ky = q.sh / q.h;
                    float l = (cx0 - x0) * kx, r = (x1 - cx1) * kx, t = (cy0 - y0) * ky, b = (y1 - cy1) * ky;
                    if (q.flipX) { float tmp = l; l = r; r = tmp; }
                    if (q.flipY) { float tmp = t; t = b; b = tmp; }
                    q.sx += l; q.sw -= l + r;
                    q.sy += t; q.sh -= t + b;
                    q.x = cx0; q.y = cy0; q.px = 0; q.py = 0;
                    q.w = cx1 - cx0; q.h = cy1 - cy0;
                }
            }
            quads.Add(q);
        }

        /// A sprite cut from a sheet, with its origin point placed at (x, y).
        public void Sprite(int sheet, float sx, float sy, float sw, float sh, float x, float y, float originX, float originY, bool flipX = false)
        {
            Add(new Quad { sheet = sheet, sx = sx, sy = sy, sw = sw, sh = sh, x = x, y = y, px = flipX ? sw - originX : originX, py = originY, w = sw, h = sh, flipX = flipX, tint = Rgba.White });
        }

        public void Sprite(int sheet, float sx, float sy, float sw, float sh, float x, float y, float originX, float originY, bool flipX, Rgba tint)
        {
            Add(new Quad { sheet = sheet, sx = sx, sy = sy, sw = sw, sh = sh, x = x, y = y, px = flipX ? sw - originX : originX, py = originY, w = sw, h = sh, flipX = flipX, tint = tint });
        }

        /// One frame of a named prop, ground point at (x, y).
        public void Prop(string name, float x, float y, int frame = 0, bool flip = false)
        {
            Prop(name, x, y, frame, flip, Rgba.White);
        }

        public void Prop(string name, float x, float y, int frame, bool flip, Rgba tint)
        {
            var p = art.Prop(name);
            if (frame < 0) frame = 0;
            if (frame >= p.frames) frame = p.frames - 1;
            Sprite(art.Props, p.x + p.w * frame, p.y, p.w, p.h, x, y, p.ox, p.oy, flip, tint);
        }

        public void Tile(string name, int tx, int ty)
        {
            if (!art.tiles.TryGetValue(name, out var c)) return;
            Add(new Quad { sheet = art.Tiles, sx = c.x * 16, sy = c.y * 16, sw = 16, sh = 16, x = tx * 16, y = ty * 16, w = 16, h = 16, tint = Rgba.White });
        }

        public void Tile(Vec2i c, float x, float y)
        {
            Add(new Quad { sheet = art.Tiles, sx = c.x * 16, sy = c.y * 16, sw = 16, sh = 16, x = x, y = y, w = 16, h = 16, tint = Rgba.White });
        }

        public void Rect(float x, float y, float w, float h, Rgba color)
        {
            Add(new Quad { sheet = art.White, sx = 1, sy = 1, sw = 1, sh = 1, x = x, y = y, w = w, h = h, tint = color });
        }

        public void Rect(RectF r, Rgba color) { Rect(r.x, r.y, r.w, r.h, color); }

        /// A straight line as a thin rotated rectangle.
        public void Line(Vec2 a, Vec2 b, float width, Rgba color)
        {
            Vec2 d = b - a;
            float len = d.Length();
            if (len <= 0.001f) return;
            Add(new Quad { sheet = art.White, sx = 1, sy = 1, sw = 1, sh = 1, x = a.x, y = a.y, px = 0, py = width * 0.5f, w = len, h = width, rot = d.Angle(), tint = color });
        }

        public void Disc(float cx, float cy, float rx, float ry, Rgba color)
        {
            Add(new Quad { sheet = art.Disc, sx = 0, sy = 0, sw = 64, sh = 64, x = cx - rx, y = cy - ry, w = rx * 2, h = ry * 2, tint = color });
        }

        /// A piece of the interface sheet at its natural size.
        public void Ui(string name, float x, float y)
        {
            Ui(name, x, y, Rgba.White);
        }

        public void Ui(string name, float x, float y, Rgba tint)
        {
            var p = art.Piece(name);
            Add(new Quad { sheet = art.Ui, sx = p.x, sy = p.y, sw = p.w, sh = p.h, x = x, y = y, w = p.w, h = p.h, tint = tint });
        }

        public void UiRotated(string name, float cx, float cy, float rot, Rgba tint)
        {
            var p = art.Piece(name);
            Add(new Quad { sheet = art.Ui, sx = p.x, sy = p.y, sw = p.w, sh = p.h, x = cx, y = cy, px = p.w * 0.5f, py = p.h * 0.5f, w = p.w, h = p.h, rot = rot, tint = tint });
        }

        /// A stretchable box: corners keep their size, edges and centre stretch.
        public void Box(string name, RectF r)
        {
            Box(name, r, Rgba.White);
        }

        public void Box(string name, RectF r, Rgba tint)
        {
            var p = art.Piece(name);
            float m = p.m;
            if (m <= 0)
            {
                Add(new Quad { sheet = art.Ui, sx = p.x, sy = p.y, sw = p.w, sh = p.h, x = r.x, y = r.y, w = r.w, h = r.h, tint = tint });
                return;
            }
            float[] sxs = { p.x, p.x + m, p.x + p.w - m }, sws = { m, p.w - 2 * m, m };
            float[] sys = { p.y, p.y + m, p.y + p.h - m }, shs = { m, p.h - 2 * m, m };
            float[] dxs = { r.x, r.x + m, r.x + r.w - m }, dws = { m, r.w - 2 * m, m };
            float[] dys = { r.y, r.y + m, r.y + r.h - m }, dhs = { m, r.h - 2 * m, m };
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    if (dws[i] <= 0 || dhs[j] <= 0) continue;
                    Add(new Quad { sheet = art.Ui, sx = sxs[i], sy = sys[j], sw = sws[i], sh = shs[j], x = dxs[i], y = dys[j], w = dws[i], h = dhs[j], tint = tint });
                }
        }

        /// A bar: a frame, then a fill clipped to `frac`.
        public void Bar(RectF r, float frac, string fill, string frame = "bar")
        {
            Box(frame, r);
            float inset = frame == "bar" ? 2f : 1f;
            float w = (float)Math.Floor((r.w - inset * 2f) * Mth.Clamp(frac, 0f, 1f));
            if (w >= 1f)
            {
                var p = art.Piece(fill);
                Add(new Quad { sheet = art.Ui, sx = p.x, sy = p.y, sw = p.w, sh = p.h, x = r.x + inset, y = r.y + inset, w = w, h = r.h - inset * 2f, tint = Rgba.White });
            }
        }

        public void Icon(string id, float x, float y)
        {
            Icon(id, x, y, Rgba.White);
        }

        public void Icon(string id, float x, float y, Rgba tint)
        {
            if (!art.TryIcon(id, out var c))
            {
                if (!art.icons.TryGetValue("scrap", out c)) return;
            }
            Add(new Quad { sheet = art.Icons, sx = c.x, sy = c.y, sw = 16, sh = 16, x = x, y = y, w = 16, h = 16, tint = tint });
        }

        void Glyphs(PixelFont f, string text, float x, float y, Rgba color)
        {
            float cx = (float)Math.Round(x);
            float top = (float)Math.Round(y);
            for (int i = 0; i < text.Length; i++)
            {
                if (!f.TryGlyph(text[i], out var g)) continue;
                if (g.w > 0)
                    Add(new Quad { sheet = f.sheet, sx = g.x, sy = g.y, sw = g.w, sh = g.h, x = cx + g.ox, y = top + g.oy, w = g.w, h = g.h, tint = color });
                cx += g.adv;
            }
        }

        /// Text with its top-left at (x, y). The shadow is a one pixel dark
        /// edge below and to the right, for anything drawn over the world.
        public void Text(string text, float x, float y, Rgba color, bool shadow = true, PixelFont font = null)
        {
            var f = font ?? art.small;
            if (shadow)
            {
                var sc = new Rgba(0.09f, 0.07f, 0.11f, color.a);
                Glyphs(f, text, x + 1, y + 1, sc);
                Glyphs(f, text, x, y + 1, sc);
                Glyphs(f, text, x + 1, y, sc);
            }
            Glyphs(f, text, x, y, color);
        }

        public void TextCentered(string text, float cx, float y, Rgba color, bool shadow = true, PixelFont font = null)
        {
            var f = font ?? art.small;
            Text(text, (float)Math.Round(cx - f.Width(text) * 0.5f), y, color, shadow, f);
        }

        /// Wrapped lines inside a width. Returns the height used.
        public int Paragraph(string text, float x, float y, int width, Rgba color, bool shadow = false, bool centered = false, PixelFont font = null, int lineGap = 2)
        {
            var f = font ?? art.small;
            var lines = f.Wrap(text, width);
            int step = f.line + lineGap;
            for (int i = 0; i < lines.Count; i++)
            {
                float lx = centered ? (float)Math.Round(x + (width - f.Width(lines[i])) * 0.5f) : x;
                Text(lines[i], lx, y + i * step, color, shadow, f);
            }
            return lines.Count * step - lineGap;
        }
    }

    /// One complete picture: the world, its lights and the interface.
    public sealed class Frame
    {
        public int viewW = 480, viewH = 270;
        public Vec2 cam;                       // world position of the view's top-left pixel
        public Rgba ambient = Rgba.White;      // multiplies the world (day, night, region tint)
        public Rgba clear = new Rgba(0.09f, 0.07f, 0.11f, 1f);
        public readonly RenderList world, lights, ui;

        public Frame(ArtDb art)
        {
            world = new RenderList(art);
            lights = new RenderList(art);
            ui = new RenderList(art);
        }

        public void Begin(int w, int h)
        {
            viewW = w;
            viewH = h;
            world.Clear();
            lights.Clear();
            ui.Clear();
            ambient = Rgba.White;
        }

        /// A round light. The light sprite is 128 pixels across.
        public void Light(Vec2 pos, Rgba color, float radius, float energy)
        {
            if (energy <= 0.005f) return;
            var art = lightSheet;
            float d = radius * 2f;
            lights.Add(new Quad
            {
                sheet = art, sx = 0, sy = 0, sw = 128, sh = 128,
                x = (float)Math.Round(pos.x - radius), y = (float)Math.Round(pos.y - radius), w = d, h = d,
                tint = new Rgba(color.r * energy, color.g * energy, color.b * energy, 1f),
            });
        }

        public int lightSheet;
    }
}
