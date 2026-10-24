// Characters are assembled from sprite layers: body, face, hair, top,
// bottoms, shoes, gloves, headwear, mask, back item, armor, outfit.
//
// Each layer file stores an index per pixel instead of a colour: a ramp id
// (skin, hair, top dye, steel...) and a shade, plus a depth band (behind the
// body, legs and torso, arms, head). Baking walks the layers once, keeps the
// front-most pixel, and looks its colour up in the character's own palette.
// That is how one set of sheets serves every skin tone, hair colour and dye,
// and how a far arm passes behind the torso while the near arm passes in front.
//
// The result is one ordinary RGBA sheet per look, kept in a small pool of
// slots that are reused, so the renderer only ever draws plain sprites.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Farrowgate
{
    public sealed class CharBaker
    {
        const int Slots = 32;

        sealed class Slot
        {
            public string key = "";
            public int version, lastUsed, sheet;
            public byte[] pixels;
        }

        readonly ArtDb art;
        readonly Slot[] slots = new Slot[Slots];
        readonly Dictionary<string, byte[]> layerCache = new Dictionary<string, byte[]>();
        readonly List<string> layerOrder = new List<string>();
        int clock;
        static readonly Dictionary<string, string> NoArmor = new Dictionary<string, string>();

        public CharBaker(ArtDb art)
        {
            this.art = art;
            for (int i = 0; i < Slots; i++) slots[i] = new Slot { sheet = art.Sheet("gen:char" + i) };
        }

        public int SlotVersion(int i) => slots[i].version;

        public byte[] SlotPixels(int i, out int w, out int h)
        {
            w = art.chars.SheetW;
            h = art.chars.SheetH;
            return slots[i].pixels;
        }

        /// The sheet holding this look, baking it if no slot has it yet.
        public int SheetFor(Look look, Dictionary<string, string> armor = null)
        {
            armor = armor ?? NoArmor;
            look = art.FixLook(look);
            string key = look.Key() + "|" + Get(armor, "helmet") + "|" + Get(armor, "chest") + "|" + Get(armor, "gloves") + "|" + Get(armor, "boots") + "|" + Get(armor, "pants");
            clock++;
            Slot oldest = slots[0];
            foreach (var s in slots)
            {
                if (s.key == key)
                {
                    s.lastUsed = clock;
                    return s.sheet;
                }
                if (s.lastUsed < oldest.lastUsed) oldest = s;
            }
            oldest.key = key;
            oldest.lastUsed = clock;
            oldest.version++;
            oldest.pixels = Bake(look, armor);
            return oldest.sheet;
        }

        static string Get(Dictionary<string, string> d, string k) => d.TryGetValue(k, out var v) ? v : "";

        /// The ordered layer files that make up one character.
        public List<string> LayersFor(Look look, Dictionary<string, string> armor)
        {
            var c = art.chars;
            var L = c.layers;
            string g = look.gender == 0 ? "m" : "f";
            string rig = g + look.build;
            string hip = g + (look.build == 0 ? "a" : "b");
            bool show = look.showArmor;
            var o = new List<string>();
            // a cosmetic is worn in one slot and takes that slot over
            string cos = look.cosmetic != null && look.cosmetic != "" && L.TryGetValue("cosmetic", out var cl) && cl.ContainsKey(look.cosmetic) ? look.cosmetic : "";
            string cosKind = cos != "" ? Cosmetics.KindOf(c, cos) : "";

            if (cosKind == "back") o.Add(L["cosmetic"][cos]["any"]);
            else if (look.back >= 0) o.Add(L["back"][c.options["back"][look.back].id]["any"]);
            o.Add(L["body"]["base"][rig]);
            string boots = show ? Get(armor, "boots") : "";
            if (boots != "" && L.ContainsKey("boots") && L["boots"].ContainsKey(boots)) o.Add(L["boots"][boots]["any"]);
            else o.Add(L["shoes"][c.options["shoes"][look.shoes].id]["any"]);
            // armor for the legs replaces the trousers underneath
            string legs = show ? Get(armor, "pants") : "";
            if (legs != "" && L.TryGetValue("legs", out var legLayers) && legLayers.TryGetValue(legs, out var legVariants) && legVariants.ContainsKey(hip)) o.Add(legVariants[hip]);
            else o.Add(L["pants"][c.options["pants"][look.pants].id][hip]);
            if (look.outfit != "") o.Add(L["outfit"][look.outfit][rig]);
            else
            {
                o.Add(L["top"][c.options["top"][look.top].id][rig]);
                string chest = show ? Get(armor, "chest") : "";
                if (chest != "" && L["chest"].ContainsKey(chest)) o.Add(L["chest"][chest][rig]);
            }
            string gl = show ? Get(armor, "gloves") : "";
            if (gl != "" && L["gloves"].ContainsKey(gl)) o.Add(L["gloves"][gl][rig]);
            else if (look.gloves >= 0) o.Add(L["gloves"][c.options["gloves"][look.gloves].id][rig]);
            o.Add(L["face"][look.face.ToString()][g]);
            o.Add(L["hair"][c.options["hair"][look.hair].id][g]);
            if (cosKind == "mask") o.Add(L["cosmetic"][cos]["any"]);
            else if (look.mask >= 0) o.Add(L["mask"][c.options["mask"][look.mask].id]["any"]);
            string helm = show ? Get(armor, "helmet") : "";
            if (cosKind == "hat") o.Add(L["cosmetic"][cos]["any"]);
            else if (helm != "" && L["hat"].ContainsKey(helm)) o.Add(L["hat"][helm]["any"]);
            else if (look.hat >= 0) o.Add(L["hat"][c.options["hat"][look.hat].id]["any"]);
            return o;
        }

        /// The colour table for one character: [ramp][shade] as 0xAABBGGRR.
        public uint[][] PaletteFor(Look look)
        {
            var c = art.chars;
            var rows = (uint[][])c.master.Clone();
            rows[c.RampIndex("skin")] = c.skin[look.skin];
            rows[c.RampIndex("lip")] = c.lip[look.skin];
            rows[c.RampIndex("hair")] = c.hair[look.hairColor];
            rows[c.RampIndex("iris")] = c.iris[look.iris];
            rows[c.RampIndex("top")] = c.dye[look.topColor];
            rows[c.RampIndex("pants")] = c.dye[look.pantsColor];
            rows[c.RampIndex("shoes")] = c.dye[look.shoesColor];
            int accent = c.RampIndex(c.options["top"][look.top].accent);
            rows[c.RampIndex("accent")] = c.master[Math.Max(0, accent)];
            return rows;
        }

        /// The base colour of a ramp for a look, for swatches in the creator.
        public Rgba Swatch(uint[] ramp)
        {
            uint v = ramp[3];
            return new Rgba((v & 255) / 255f, ((v >> 8) & 255) / 255f, ((v >> 16) & 255) / 255f, 1f);
        }

        byte[] Layer(string file)
        {
            if (layerCache.TryGetValue(file, out var cached))
            {
                layerOrder.Remove(file);
                layerOrder.Add(file);
                return cached;
            }
            var raw = art.files.Bytes("art/chars/" + file);
            if (raw == null || raw.Length < 12 || raw[0] != 'F' || raw[1] != 'G' || raw[2] != 'I' || raw[3] != 'X')
                throw new InvalidDataException("Bad character layer: " + file);
            int w = raw[4] | (raw[5] << 8), h = raw[6] | (raw[7] << 8);
            var data = new byte[w * h * 2];
            // 8 bytes of our header, then a zlib stream: 2 header bytes, deflate data, checksum
            using (var ms = new MemoryStream(raw, 10, raw.Length - 10))
            using (var z = new DeflateStream(ms, CompressionMode.Decompress))
            {
                int got = 0;
                while (got < data.Length)
                {
                    int n = z.Read(data, got, data.Length - got);
                    if (n <= 0) break;
                    got += n;
                }
            }
            layerCache[file] = data;
            layerOrder.Add(file);
            while (layerOrder.Count > 48)
            {
                layerCache.Remove(layerOrder[0]);
                layerOrder.RemoveAt(0);
            }
            return data;
        }

        byte[] Bake(Look look, Dictionary<string, string> armor)
        {
            int w = art.chars.SheetW, h = art.chars.SheetH;
            int n = w * h;
            var outp = new byte[n * 4];
            var rank = new byte[n];          // 1 + band * 32 + layer index of the pixel kept so far
            var pal = PaletteFor(look);
            var files = LayersFor(look, armor);
            for (int li = 0; li < files.Count; li++)
            {
                var d = Layer(files[li]);
                for (int i = 0, j = 0; i < n; i++, j += 2)
                {
                    int ramp = d[j];
                    if (ramp == 255) continue;
                    int a = d[j + 1] - 128;
                    int band = a >> 3;
                    int r = 1 + band * 32 + li;
                    if (r < rank[i]) continue;
                    rank[i] = (byte)r;
                    uint c = pal[ramp][a & 7];
                    int k = i * 4;
                    outp[k] = (byte)(c & 255);
                    outp[k + 1] = (byte)((c >> 8) & 255);
                    outp[k + 2] = (byte)((c >> 16) & 255);
                    outp[k + 3] = 255;
                }
            }
            return outp;
        }
    }
}
