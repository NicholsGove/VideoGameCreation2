// Draws a Frame on the GPU.
//
// The core hands over sorted lists of textured quads; this class turns each
// list into one mesh and draws it into a low-resolution render texture:
// the world, then its lights (added into their own buffer), the two
// multiplied together, and the interface on top. Nothing here knows what a
// player or a menu is.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Farrowgate.Platform
{
    public sealed class FrameRenderer : IDisposable
    {
        sealed class Sheet
        {
            public Texture2D tex;
            public int version = -1, w, h;
            public bool topFirst;       // raw pixel data has row 0 at the top; decoded images do not
        }

        struct Batch
        {
            public int sheet, start, count;
        }

        readonly ArtDb art;
        readonly IFiles files;
        readonly List<Sheet> sheets = new List<Sheet>();
        readonly Material spriteMat, lightMat, compositeMat;
        readonly Mesh mesh;
        readonly List<Vector3> verts = new List<Vector3>(8192);
        readonly List<Vector3> uv0 = new List<Vector3>(8192);
        readonly List<Vector3> uv1 = new List<Vector3>(8192);
        readonly List<Color> cols = new List<Color>(8192);
        readonly List<int> tris = new List<int>(12288);
        readonly List<Batch> batches = new List<Batch>(256);
        RenderTexture worldRT, lightRT, finalRT;
        Texture2D readback;
        static readonly int LightTexId = Shader.PropertyToID("_LightTex");

        public RenderTexture Output => finalRT;
        public int DrawCalls { get; private set; }

        public FrameRenderer(ArtDb art, IFiles files)
        {
            this.art = art;
            this.files = files;
            spriteMat = MakeMaterial("FgSprite");
            lightMat = MakeMaterial("FgLight");
            compositeMat = MakeMaterial("FgComposite");
            mesh = new Mesh { name = "Farrowgate frame", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
        }

        static Material MakeMaterial(string shaderName)
        {
            var shader = Resources.Load<Shader>(shaderName);
            if (shader == null) throw new InvalidOperationException("Shader not found in Resources: " + shaderName);
            return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        public void Dispose()
        {
            foreach (var s in sheets)
                if (s != null && s.tex != null) Kill(s.tex);
            sheets.Clear();
            Kill(worldRT);
            Kill(lightRT);
            Kill(finalRT);
            Kill(readback);
            Kill(spriteMat);
            Kill(lightMat);
            Kill(compositeMat);
            Kill(mesh);
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (o is RenderTexture rt) rt.Release();
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        // ------------------------------------------------------------ textures

        static Texture2D NewTexture(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }

        Sheet Get(int id)
        {
            while (sheets.Count <= id) sheets.Add(null);
            var s = sheets[id];
            if (art.IsGenerated(id))
            {
                // pixels the core makes itself: a plain white, a disc, baked characters
                int v = art.SheetVersion(id);
                if (s != null && s.version == v) return s;
                var px = art.GeneratedPixels(id, out int w, out int h);
                if (px == null) return null;
                if (s == null || s.w != w || s.h != h)
                {
                    if (s != null) Kill(s.tex);
                    s = new Sheet { tex = NewTexture(w, h), w = w, h = h, topFirst = true };
                    s.tex.name = art.SheetName(id);
                    sheets[id] = s;
                }
                s.tex.LoadRawTextureData(px);
                s.tex.Apply(false, false);
                s.version = v;
                return s;
            }
            if (s != null) return s;
            string path = "art/" + art.SheetName(id) + ".png";
            var t = NewTexture(2, 2);
            t.name = art.SheetName(id);
            if (!t.LoadImage(files.Bytes(path), true)) throw new InvalidOperationException("Could not decode " + path);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            s = new Sheet { tex = t, w = t.width, h = t.height, version = 0 };
            sheets[id] = s;
            return s;
        }

        // ------------------------------------------------------------ meshes

        void Fill(RenderList list, float ox, float oy, bool asLights)
        {
            verts.Clear();
            uv0.Clear();
            uv1.Clear();
            cols.Clear();
            tris.Clear();
            batches.Clear();
            int current = -1;
            var quads = list.quads;
            for (int i = 0; i < quads.Count; i++)
            {
                var q = quads[i];
                if (q.w <= 0f || q.h <= 0f) continue;
                var s = Get(q.sheet);
                if (s == null) continue;
                if (q.sheet != current)
                {
                    if (batches.Count > 0)
                    {
                        var last = batches[batches.Count - 1];
                        last.count = tris.Count - last.start;
                        batches[batches.Count - 1] = last;
                    }
                    batches.Add(new Batch { sheet = q.sheet, start = tris.Count });
                    current = q.sheet;
                }

                // corners around the pivot, then turned and moved into place
                float cx = q.x - ox, cy = q.y - oy;
                float x0 = -q.px, y0 = -q.py, x1 = q.w - q.px, y1 = q.h - q.py;
                int b = verts.Count;
                if (q.rot == 0f)
                {
                    verts.Add(new Vector3(cx + x0, cy + y0, 0f));
                    verts.Add(new Vector3(cx + x1, cy + y0, 0f));
                    verts.Add(new Vector3(cx + x1, cy + y1, 0f));
                    verts.Add(new Vector3(cx + x0, cy + y1, 0f));
                }
                else
                {
                    float cos = Mathf.Cos(q.rot), sin = Mathf.Sin(q.rot);
                    verts.Add(new Vector3(cx + x0 * cos - y0 * sin, cy + x0 * sin + y0 * cos, 0f));
                    verts.Add(new Vector3(cx + x1 * cos - y0 * sin, cy + x1 * sin + y0 * cos, 0f));
                    verts.Add(new Vector3(cx + x1 * cos - y1 * sin, cy + x1 * sin + y1 * cos, 0f));
                    verts.Add(new Vector3(cx + x0 * cos - y1 * sin, cy + x0 * sin + y1 * cos, 0f));
                }

                float u0 = q.sx / s.w, u1 = (q.sx + q.sw) / s.w;
                float vTop = q.sy / s.h, vBottom = (q.sy + q.sh) / s.h;
                if (q.flipX) { float t = u0; u0 = u1; u1 = t; }
                if (q.flipY) { float t = vTop; vTop = vBottom; vBottom = t; }
                if (!s.topFirst) { vTop = 1f - vTop; vBottom = 1f - vBottom; }
                float fa = asLights ? 0f : q.flash.a;
                uv0.Add(new Vector3(u0, vTop, fa));
                uv0.Add(new Vector3(u1, vTop, fa));
                uv0.Add(new Vector3(u1, vBottom, fa));
                uv0.Add(new Vector3(u0, vBottom, fa));
                var extra = asLights ? new Vector3(q.tint.r, q.tint.g, q.tint.b) : new Vector3(q.flash.r, q.flash.g, q.flash.b);
                uv1.Add(extra); uv1.Add(extra); uv1.Add(extra); uv1.Add(extra);
                var c = new Color(q.tint.r, q.tint.g, q.tint.b, q.tint.a);
                cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }
            if (batches.Count > 0)
            {
                var last = batches[batches.Count - 1];
                last.count = tris.Count - last.start;
                batches[batches.Count - 1] = last;
            }
        }

        void DrawFilled(Material mat)
        {
            mesh.Clear(false);
            if (batches.Count == 0) return;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetColors(cols);
            mesh.subMeshCount = batches.Count;
            for (int i = 0; i < batches.Count; i++) mesh.SetTriangles(tris, batches[i].start, batches[i].count, i, false);
            for (int i = 0; i < batches.Count; i++)
            {
                mat.mainTexture = sheets[batches[i].sheet].tex;
                mat.SetPass(0);
                Graphics.DrawMeshNow(mesh, Matrix4x4.identity, i);
                DrawCalls++;
            }
        }

        // ------------------------------------------------------------ frame

        static RenderTexture NewTarget(int w, int h, string name)
        {
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                antiAliasing = 1,
                hideFlags = HideFlags.HideAndDontSave,
            };
            rt.Create();
            return rt;
        }

        void Ensure(int w, int h)
        {
            if (finalRT != null && finalRT.width == w && finalRT.height == h && finalRT.IsCreated() && worldRT.IsCreated() && lightRT.IsCreated()) return;
            Kill(worldRT);
            Kill(lightRT);
            Kill(finalRT);
            worldRT = NewTarget(w, h, "Farrowgate world");
            lightRT = NewTarget(w, h, "Farrowgate light");
            finalRT = NewTarget(w, h, "Farrowgate picture");
        }

        /// Draw the frame into the low-resolution picture and return it.
        public RenderTexture Render(Frame f)
        {
            int w = f.viewW, h = f.viewH;
            Ensure(w, h);
            DrawCalls = 0;
            var previous = RenderTexture.active;
            GL.PushMatrix();

            // the world, in its own colours
            Fill(f.world, f.cam.x, f.cam.y, false);
            Graphics.SetRenderTarget(worldRT);
            GL.Clear(false, true, new Color(f.clear.r, f.clear.g, f.clear.b, 1f));
            GL.LoadPixelMatrix(0, w, h, 0);
            DrawFilled(spriteMat);

            // light: the time of day everywhere, plus lamps, fires and muzzle flashes
            Fill(f.lights, f.cam.x, f.cam.y, true);
            Graphics.SetRenderTarget(lightRT);
            GL.Clear(false, true, new Color(Mathf.Min(1f, f.ambient.r * 0.5f), Mathf.Min(1f, f.ambient.g * 0.5f), Mathf.Min(1f, f.ambient.b * 0.5f), 1f));
            GL.LoadPixelMatrix(0, w, h, 0);
            DrawFilled(lightMat);

            // world times light
            compositeMat.SetTexture(LightTexId, lightRT);
            Graphics.Blit(worldRT, finalRT, compositeMat);

            // the interface is never lit
            Fill(f.ui, 0f, 0f, false);
            Graphics.SetRenderTarget(finalRT);
            GL.LoadPixelMatrix(0, w, h, 0);
            DrawFilled(spriteMat);

            GL.PopMatrix();
            RenderTexture.active = previous;
            return finalRT;
        }

        /// The finished picture as PNG bytes (for screenshots and tests).
        public byte[] CapturePng()
        {
            if (finalRT == null) return null;
            if (readback == null || readback.width != finalRT.width || readback.height != finalRT.height)
            {
                Kill(readback);
                readback = new Texture2D(finalRT.width, finalRT.height, TextureFormat.RGB24, false, true) { hideFlags = HideFlags.HideAndDontSave };
            }
            var previous = RenderTexture.active;
            RenderTexture.active = finalRT;
            readback.ReadPixels(new Rect(0, 0, finalRT.width, finalRT.height), 0, 0, false);
            readback.Apply(false, false);
            RenderTexture.active = previous;
            return readback.EncodeToPNG();
        }
    }
}
