// Biomes: what the open ground of a floor is made of and who lives there.
//
// Every floor names a biome in data/floors.json; data/biomes.json says, for
// each biome, which tiles to lay, which skin its walls, trees and rocks
// wear, what litters the road and the yards, which hazard it grows and
// which enemies turn up (with the first floor each one appears on). The
// skeleton of a floor (gate south, road north, the keeper's field at the
// top) is the same everywhere; the biome decides everything put on it, and
// Floor.Biomes.cs adds each biome's own features.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// One weighted choice: an id, how likely, and the first floor it may appear on.
    public struct BiomePick
    {
        public string id;
        public float weight;
        public int floorMin;
    }

    public sealed class BiomeDef
    {
        public string id = "windbreak", name = "";
        public string ground = "rgrass", road = "road", roadFill = "roadfill", house = "rfloor", cave = "cave", arena = "arena";
        public string skin = "";                // prefix of the biome's own props (b_orchard); "" for the Windbreak's
        public string tall = "tree";            // the resource node the forest is made of
        public string ore = "copper";           // the ore that turns up in caves and among the rocks
        public string hazard = "";
        public Rgba tint = new Rgba(0.86f, 0.91f, 0.97f), fogColor = Rgba.White;
        public int fog = 8;
        public float dark;                      // 0 open sky .. 1 underground: the floor is lit by what is on it
        public readonly List<string> litter = new List<string>(), yard = new List<string>(), flat = new List<string>(), minibosses = new List<string>();
        public readonly List<BiomePick> undergrowth = new List<BiomePick>(), melee = new List<BiomePick>(), ranged = new List<BiomePick>(),
            lurker = new List<BiomePick>(), special = new List<BiomePick>();

        public bool IsWindbreak => id == "windbreak";
        public bool IsFlat(string decor) => flat.Contains(decor);

        /// The biome's prop called `part` (wall_0, tree_dead), or "" when the biome has no skin.
        public string Skin(string part) => skin == "" ? "" : skin + "_" + part;

        static void Picks(JArr a, List<BiomePick> into)
        {
            if (a == null) return;
            foreach (var x in a)
            {
                var e = (JArr)x;
                into.Add(new BiomePick { id = e.Str(0), weight = e.Count > 1 ? e.Float(1) : 1f, floorMin = e.Count > 2 ? e.Int(2) : 1 });
            }
        }

        static void Strings(JArr a, List<string> into)
        {
            if (a == null) return;
            foreach (var x in a) into.Add((string)x);
        }

        public static BiomeDef FromJson(string id, JObj o)
        {
            var b = new BiomeDef
            {
                id = id, name = o.Str("name", id), ground = o.Str("ground", "rgrass"), road = o.Str("road", "road"), roadFill = o.Str("roadfill", "roadfill"),
                house = o.Str("house", "rfloor"), cave = o.Str("cave", "cave"), arena = o.Str("arena", "arena"), skin = o.Str("skin"),
                tall = o.Str("tall", "tree"), ore = o.Str("ore", "copper"), hazard = o.Str("hazard"), fog = o.Int("fog", 6), dark = o.Float("dark"),
            };
            if (o.Has("tint")) b.tint = Rgba.Hex(o.Str("tint"));
            if (o.Has("fog_color")) b.fogColor = Rgba.Hex(o.Str("fog_color"));
            Strings(o.Arr("litter"), b.litter);
            Strings(o.Arr("yard"), b.yard);
            Strings(o.Arr("flat"), b.flat);
            Strings(o.Arr("minibosses"), b.minibosses);
            Picks(o.Arr("undergrowth"), b.undergrowth);
            Picks(o.Arr("melee"), b.melee);
            Picks(o.Arr("ranged"), b.ranged);
            Picks(o.Arr("lurker"), b.lurker);
            Picks(o.Arr("special"), b.special);
            return b;
        }

        /// Drop every enemy the data does not define (and report it), so a
        /// biome can name enemies before their art exists without breaking.
        public void Validate(Data data, List<string> problems)
        {
            foreach (var list in new[] { melee, ranged, lurker, special })
                for (int i = list.Count - 1; i >= 0; i--)
                    if (!data.enemies.ContainsKey(list[i].id))
                    {
                        problems.Add("biome " + id + " names an unknown enemy '" + list[i].id + "'");
                        list.RemoveAt(i);
                    }
        }

        /// A weighted pick from `list` among what is allowed on `floor`. With a
        /// single choice no random number is used, so a one-enemy roster lays
        /// out exactly as it always has. Returns "" when nothing fits.
        public static string Pick(List<BiomePick> list, int floor, Rng rng)
        {
            float total = 0f;
            int only = -1, n = 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].floorMin <= floor)
                {
                    total += list[i].weight;
                    only = i;
                    n++;
                }
            if (n == 0) return "";
            if (n == 1) return list[only].id;
            float x = rng.Float() * total;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].floorMin > floor) continue;
                if (x < list[i].weight) return list[i].id;
                x -= list[i].weight;
            }
            return list[only].id;
        }
    }
}
