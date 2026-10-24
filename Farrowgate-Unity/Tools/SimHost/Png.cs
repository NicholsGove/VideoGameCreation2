// A small PNG reader and writer (8-bit RGB and RGBA, no interlacing), so the
// host needs no image library.
using System;
using System.IO;
using System.IO.Compression;

namespace Farrowgate.Host
{
    public sealed class Image
    {
        public int w, h;
        public byte[] rgba;      // 4 bytes a pixel, row 0 at the top
    }

    public static class Png
    {
        static readonly byte[] Sig = { 137, 80, 78, 71, 13, 10, 26, 10 };

        public static Image Decode(byte[] d)
        {
            for (int i = 0; i < 8; i++)
                if (d[i] != Sig[i]) throw new InvalidDataException("not a PNG");
            int pos = 8, w = 0, h = 0, depth = 0, type = 0;
            var idat = new MemoryStream();
            byte[] palette = null, trans = null;
            while (pos < d.Length)
            {
                int len = (d[pos] << 24) | (d[pos + 1] << 16) | (d[pos + 2] << 8) | d[pos + 3];
                string name = System.Text.Encoding.ASCII.GetString(d, pos + 4, 4);
                int at = pos + 8;
                if (name == "IHDR")
                {
                    w = (d[at] << 24) | (d[at + 1] << 16) | (d[at + 2] << 8) | d[at + 3];
                    h = (d[at + 4] << 24) | (d[at + 5] << 16) | (d[at + 6] << 8) | d[at + 7];
                    depth = d[at + 8];
                    type = d[at + 9];
                    if (d[at + 12] != 0) throw new InvalidDataException("interlaced PNG");
                }
                else if (name == "PLTE") { palette = new byte[len]; Array.Copy(d, at, palette, 0, len); }
                else if (name == "tRNS") { trans = new byte[len]; Array.Copy(d, at, trans, 0, len); }
                else if (name == "IDAT") idat.Write(d, at, len);
                else if (name == "IEND") break;
                pos = at + len + 4;
            }
            if (depth != 8) throw new InvalidDataException("only 8-bit PNG is supported");
            int ch = type == 6 ? 4 : type == 2 ? 3 : type == 4 ? 2 : 1;
            int stride = w * ch;
            var raw = new byte[(stride + 1) * h];
            idat.Position = 0;
            using (var z = new ZLibStream(idat, CompressionMode.Decompress))
            {
                int got = 0;
                while (got < raw.Length)
                {
                    int n = z.Read(raw, got, raw.Length - got);
                    if (n <= 0) break;
                    got += n;
                }
            }
            var px = new byte[stride * h];
            for (int y = 0; y < h; y++)
            {
                int f = raw[y * (stride + 1)];
                int src = y * (stride + 1) + 1, dst = y * stride;
                for (int x = 0; x < stride; x++)
                {
                    int a = x >= ch ? px[dst + x - ch] : 0;
                    int b = y > 0 ? px[dst + x - stride] : 0;
                    int c = x >= ch && y > 0 ? px[dst + x - stride - ch] : 0;
                    int v = raw[src + x];
                    switch (f)
                    {
                        case 1: v += a; break;
                        case 2: v += b; break;
                        case 3: v += (a + b) >> 1; break;
                        case 4:
                        {
                            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                            v += pa <= pb && pa <= pc ? a : (pb <= pc ? b : c);
                            break;
                        }
                    }
                    px[dst + x] = (byte)v;
                }
            }
            var img = new Image { w = w, h = h, rgba = new byte[w * h * 4] };
            for (int i = 0; i < w * h; i++)
            {
                byte r, g, bl, al = 255;
                if (type == 6) { r = px[i * 4]; g = px[i * 4 + 1]; bl = px[i * 4 + 2]; al = px[i * 4 + 3]; }
                else if (type == 2) { r = px[i * 3]; g = px[i * 3 + 1]; bl = px[i * 3 + 2]; }
                else if (type == 4) { r = g = bl = px[i * 2]; al = px[i * 2 + 1]; }
                else if (type == 3)
                {
                    int k = px[i];
                    r = palette[k * 3]; g = palette[k * 3 + 1]; bl = palette[k * 3 + 2];
                    if (trans != null && k < trans.Length) al = trans[k];
                }
                else r = g = bl = px[i];
                img.rgba[i * 4] = r; img.rgba[i * 4 + 1] = g; img.rgba[i * 4 + 2] = bl; img.rgba[i * 4 + 3] = al;
            }
            return img;
        }

        static readonly uint[] CrcTable = MakeCrc();

        static uint[] MakeCrc()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        static void Chunk(Stream s, string name, byte[] data)
        {
            var len = new[] { (byte)(data.Length >> 24), (byte)(data.Length >> 16), (byte)(data.Length >> 8), (byte)data.Length };
            s.Write(len, 0, 4);
            var nm = System.Text.Encoding.ASCII.GetBytes(name);
            s.Write(nm, 0, 4);
            s.Write(data, 0, data.Length);
            uint c = 0xFFFFFFFFu;
            foreach (var b in nm) c = CrcTable[(c ^ b) & 255] ^ (c >> 8);
            foreach (var b in data) c = CrcTable[(c ^ b) & 255] ^ (c >> 8);
            c ^= 0xFFFFFFFFu;
            s.Write(new[] { (byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c }, 0, 4);
        }

        /// Write RGB pixels, optionally scaled up by a whole factor.
        public static void Save(string path, byte[] rgb, int w, int h, int scale = 1)
        {
            int ow = w * scale, oh = h * scale;
            var raw = new byte[(ow * 3 + 1) * oh];
            for (int y = 0; y < oh; y++)
            {
                int row = y * (ow * 3 + 1) + 1;
                int sy = y / scale;
                for (int x = 0; x < ow; x++)
                {
                    int si = (sy * w + x / scale) * 3;
                    raw[row + x * 3] = rgb[si];
                    raw[row + x * 3 + 1] = rgb[si + 1];
                    raw[row + x * 3 + 2] = rgb[si + 2];
                }
            }
            var zs = new MemoryStream();
            using (var z = new ZLibStream(zs, CompressionLevel.Optimal, true)) z.Write(raw, 0, raw.Length);
            using (var f = File.Create(path))
            {
                f.Write(Sig, 0, 8);
                var hd = new byte[13];
                hd[0] = (byte)(ow >> 24); hd[1] = (byte)(ow >> 16); hd[2] = (byte)(ow >> 8); hd[3] = (byte)ow;
                hd[4] = (byte)(oh >> 24); hd[5] = (byte)(oh >> 16); hd[6] = (byte)(oh >> 8); hd[7] = (byte)oh;
                hd[8] = 8; hd[9] = 2;
                Chunk(f, "IHDR", hd);
                Chunk(f, "IDAT", zs.ToArray());
                Chunk(f, "IEND", new byte[0]);
            }
        }
    }
}
