// A software renderer for frames. It follows the same rules the Unity layer
// uses on the GPU (nearest sampling at pixel centres, straight alpha, lights
// added into a separate buffer that multiplies the world), so a screenshot
// from here shows what the game draws.
using System;
using System.Collections.Generic;

namespace Farrowgate.Host
{
    public sealed class Raster
    {
        readonly ArtDb art;
        readonly IFiles files;
        readonly Dictionary<int, Image> textures = new Dictionary<int, Image>();
        readonly Dictionary<int, int> versions = new Dictionary<int, int>();
        float[] col, light;
        int w, h;
        public int QuadsDrawn;

        public Raster(ArtDb art, IFiles files)
        {
            this.art = art;
            this.files = files;
        }

        Image Texture(int id)
        {
            if (art.IsGenerated(id))
            {
                int v = art.SheetVersion(id);
                if (textures.TryGetValue(id, out var have) && versions[id] == v) return have;
                var px = art.GeneratedPixels(id, out int gw, out int gh);
                if (px == null) return null;
                var img = new Image { w = gw, h = gh, rgba = px };
                textures[id] = img;
                versions[id] = v;
                return img;
            }
            if (textures.TryGetValue(id, out var t)) return t;
            t = Png.Decode(files.Bytes("art/" + art.SheetName(id) + ".png"));
            textures[id] = t;
            return t;
        }

        /// Draw a list. mode 0 = alpha blend into colour, 1 = add into light.
        void Draw(RenderList list, float ox, float oy, int mode)
        {
            float[] dst = mode == 0 ? col : light;
            foreach (var q in list.quads)
            {
                var tex = Texture(q.sheet);
                if (tex == null || q.w <= 0 || q.h <= 0) continue;
                QuadsDrawn++;
                float cx = q.x - ox, cy = q.y - oy;
                float cos = MathF.Cos(q.rot), sin = MathF.Sin(q.rot);
                // corners relative to the pivot, rotated, for the bounds
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int k = 0; k < 4; k++)
                {
                    float lx = ((k & 1) == 0 ? 0 : q.w) - q.px, ly = ((k & 2) == 0 ? 0 : q.h) - q.py;
                    float rx = cx + lx * cos - ly * sin, ry = cy + lx * sin + ly * cos;
                    minX = Math.Min(minX, rx); maxX = Math.Max(maxX, rx);
                    minY = Math.Min(minY, ry); maxY = Math.Max(maxY, ry);
                }
                int x0 = Math.Max(0, (int)MathF.Floor(minX)), x1 = Math.Min(w - 1, (int)MathF.Ceiling(maxX));
                int y0 = Math.Max(0, (int)MathF.Floor(minY)), y1 = Math.Min(h - 1, (int)MathF.Ceiling(maxY));
                float kx = q.sw / q.w, ky = q.sh / q.h;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                        float lx = dx * cos + dy * sin + q.px, ly = -dx * sin + dy * cos + q.py;
                        if (lx < 0 || ly < 0 || lx >= q.w || ly >= q.h) continue;
                        float u = lx * kx, v = ly * ky;
                        if (q.flipX) u = q.sw - u;
                        if (q.flipY) v = q.sh - v;
                        int tx = (int)MathF.Floor(q.sx + u), ty = (int)MathF.Floor(q.sy + v);
                        if (q.flipX && tx >= q.sx + q.sw) tx--;
                        if (q.flipY && ty >= q.sy + q.sh) ty--;
                        if (tx < 0 || ty < 0 || tx >= tex.w || ty >= tex.h) continue;
                        int ti = (ty * tex.w + tx) * 4;
                        float a = tex.rgba[ti + 3] / 255f * q.tint.a;
                        if (a <= 0f) continue;
                        float r = tex.rgba[ti] / 255f * q.tint.r, g = tex.rgba[ti + 1] / 255f * q.tint.g, b = tex.rgba[ti + 2] / 255f * q.tint.b;
                        if (q.flash.a > 0f)
                        {
                            r += (q.flash.r - r) * q.flash.a;
                            g += (q.flash.g - g) * q.flash.a;
                            b += (q.flash.b - b) * q.flash.a;
                        }
                        int di = (y * w + x) * 3;
                        if (mode == 0)
                        {
                            dst[di] += (r - dst[di]) * a;
                            dst[di + 1] += (g - dst[di + 1]) * a;
                            dst[di + 2] += (b - dst[di + 2]) * a;
                        }
                        else
                        {
                            dst[di] += r * a;
                            dst[di + 1] += g * a;
                            dst[di + 2] += b * a;
                        }
                    }
            }
        }

        public byte[] Render(Frame f)
        {
            w = f.viewW;
            h = f.viewH;
            if (col == null || col.Length != w * h * 3)
            {
                col = new float[w * h * 3];
                light = new float[w * h * 3];
            }
            for (int i = 0; i < w * h; i++)
            {
                col[i * 3] = f.clear.r; col[i * 3 + 1] = f.clear.g; col[i * 3 + 2] = f.clear.b;
                light[i * 3] = f.ambient.r; light[i * 3 + 1] = f.ambient.g; light[i * 3 + 2] = f.ambient.b;
            }
            Draw(f.world, f.cam.x, f.cam.y, 0);
            Draw(f.lights, f.cam.x, f.cam.y, 1);
            for (int i = 0; i < col.Length; i++) col[i] = Math.Min(1f, col[i] * Math.Min(2f, light[i]));
            Draw(f.ui, 0, 0, 0);
            var o = new byte[w * h * 3];
            for (int i = 0; i < o.Length; i++) o[i] = (byte)Math.Round(Math.Clamp(col[i], 0f, 1f) * 255f);
            return o;
        }
    }
}
