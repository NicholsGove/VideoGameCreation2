// What each biome adds to a floor beyond its ground and its roster: the
// features a player learns to read, and the hazards that make each one
// fight differently.
//
//   orchard    rows of grafted trees to fight through; bogs that drag at the feet
//   yards      lanes of stacked containers; oil that burns when something blows up on it
//   hollow     dark: only glowcaps, rootglass and your own lamp give light; rock
//              pillars, webs that hold you, vents that breathe poison
//   threshold  paved courts ringed with columns; rune-cut flagstones that go off
//              when stood on
//   rootbed    spires in groves; snares that open under whoever comes close
//
// Nothing here is saved: a floor is grown fresh for every run.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed partial class Floor
    {
        sealed class Hazard
        {
            public string kind;
            public Vec2 pos;
            public float cd, armed;
            public int decor = -1;
            public bool spent;
        }

        readonly List<Hazard> hazards = new List<Hazard>();
        readonly List<int> eyes = new List<int>();
        public int HazardCount => hazards.Count;
        public int HazardCountOf(string kind) => hazards.FindAll(h => h.kind == kind && !h.spent).Count;

        /// Scenery that gives off light of its own.
        static readonly Dictionary<string, Rgba> GlowDecor = new Dictionary<string, Rgba>
        {
            { "b_hollow_caps_0", Rgba.Hex("57d6c2") }, { "b_hollow_caps_1", Rgba.Hex("57d6c2") }, { "b_threshold_lamp", Rgba.Hex("f4c060") },
            { "b_rootbed_motes", Rgba.Hex("4fc7b4") }, { "b_yards_oilfire", Rgba.Hex("f08a2a") }, { "b_orchard_skep", Rgba.Hex("e8c060") },
        };

        // ------------------------------------------------------------ placing

        bool AreaFree(int x0, int y0, int w, int h, int pad)
        {
            for (int x = x0 - pad; x < x0 + w + pad; x++)
                for (int y = y0 - pad; y < y0 + h + pad; y++)
                    if (!Free(new Vec2i(x, y)) || Arena.Contains(new Vec2i(x, y), 2)) return false;
            return true;
        }

        /// The top-left tile of a free w x h area, away from the gate, or (-1,-1).
        Vec2i FindArea(int w, int h, int pad = 1, float minGateTiles = 12f)
        {
            for (int attempt = 0; attempt < 90; attempt++)
            {
                var o = new Vec2i(rng.RangeInt(4, W - 5 - w), rng.RangeInt(4, H - 6 - h));
                if (!AreaFree(o.x, o.y, w, h, pad)) continue;
                var c = new Vec2i(o.x + w / 2, o.y + h / 2);
                if (Math.Abs(c.x - GateTile.x) + Math.Abs(c.y - GateTile.y) < minGateTiles) continue;
                return o;
            }
            return new Vec2i(-1, -1);
        }

        Prop Landmark(string sprite, Vec2 at, float fw, float fh, float fy = 0f)
        {
            // nothing else may grow into its footprint
            var t0 = TileOf(at - new Vec2(fw * 0.5f, fh * 0.5f - fy));
            var t1 = TileOf(at + new Vec2(fw * 0.5f, fh * 0.5f + fy));
            Block(t0.x, t0.y, t1.x, t1.y);
            return AddPropAt("landmark", at, new PropData { skin = sprite, fw = fw, fh = fh, fy = fy });
        }

        /// A standing patch of something that slows whoever wades through it.
        void SlowPatch(Vec2 at, float radius, float slow)
        {
            zones.Add(new Zone { shape = ZoneShape.Circle, pos = at, radius = radius, warn = 0f, live = 1e9f, slow = slow, quiet = true, invisible = true, tag = "hazard" });
        }

        Hazard AddHazard(string kind, Vec2 at, int decorIndex)
        {
            var h = new Hazard { kind = kind, pos = at, decor = decorIndex, cd = rng.Range(0f, 4f) };
            hazards.Add(h);
            return h;
        }

        // ------------------------------------------------------------ the biomes

        void GenBiome()
        {
            switch (biome.id)
            {
                case "orchard": GenOrchard(); break;
                case "yards": GenYards(); break;
                case "hollow": GenHollow(); break;
                case "threshold": GenThreshold(); break;
                case "rootbed": GenRootbed(); break;
            }
        }

        void GenOrchard()
        {
            int groves = run.floor >= 7 ? 3 : 2;
            for (int k = 0; k < groves; k++)
            {
                var o = FindArea(13, 8, 1);
                if (o.x < 0) break;
                Block(o.x, o.y, o.x + 12, o.y + 7);
                // rows of grafted trees, a picker's lane between each
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        if (rng.Chance(0.12f)) continue;     // a gap where one came down
                        AddNode("fruit_tree", TileCenter(o.x + 1 + i * 3, o.y + 1 + j * 3) + Jitter(1.5f), rng.Chance(0.5f), biome.skin);
                    }
                for (int n = 0; n < 6; n++)
                {
                    string what = n % 3 == 0 ? "b_orchard_basket" : n % 3 == 1 ? "b_orchard_windfall" : "b_orchard_ladder";
                    AddDecor(what, TileCenter(o.x + 2 + rng.RangeInt(0, 3) * 3, o.y + 2 + rng.RangeInt(0, 1) * 3) + Jitter(4f), rng.Chance(0.5f), biome.IsFlat(what));
                }
                if (k == 0) Landmark("b_orchard_press", TileCenter(o.x + 12, o.y + 8), 32f, 10f, -4f);
                // pickers that never stopped picking
                for (int n = 0; n < 2; n++)
                    SpawnEnemy(Roster(biome.melee, "graft_husk"), TileCenter(o.x + 2 + 3 * rng.RangeInt(0, 3), o.y + 2 + 3 * rng.RangeInt(0, 1)), rng.Chance(Diff.eliteChance));
            }
            // bogs: walkable, but they drag at the feet
            for (int k = 0; k < 4 + run.floor % 2; k++)
            {
                var o = FindArea(6, 4, 0, 10f);
                if (o.x < 0) break;
                Vec2 c = TileCenter(o.x + 3, o.y + 2);
                AddHazard("bog", c, AddDecor("b_orchard_bog", c, rng.Chance(0.5f), true));
                SlowPatch(c, 24f, 0.55f);
                for (int n = 0; n < 4; n++)
                {
                    float a = rng.Float() * Mth.Tau;
                    Vec2 at = c + new Vec2(MathF.Cos(a) * 30f, MathF.Sin(a) * 16f);
                    AddDecor(n % 2 == 0 ? "b_orchard_reeds_" + rng.RangeInt(0, 1) : "b_orchard_lily", at, rng.Chance(0.5f), n % 2 == 1);
                }
                if (g.Data.enemies.ContainsKey("leechling") && run.floor >= 6 && rng.Chance(0.6f))
                    for (int n = 0; n < 2; n++) SpawnEnemy("leechling", c + Jitter(10f));
            }
        }

        void GenYards()
        {
            // container lanes: stacks you fight around, gunners on the far side
            int rows = 3 + (run.floor >= 11 ? 1 : 0);
            for (int k = 0; k < rows; k++)
            {
                bool vertical = rng.Chance(0.4f);
                int w = vertical ? 3 : 13, h = vertical ? 11 : 3;
                var o = FindArea(w, h, 1);
                if (o.x < 0) break;
                Block(o.x, o.y, o.x + w - 1, o.y + h - 1);
                int n = vertical ? 4 : 5;
                for (int i = 0; i < n; i++)
                {
                    if (rng.Chance(0.15f)) continue;
                    var t = vertical ? new Vec2i(o.x + 1, o.y + 1 + i * 3) : new Vec2i(o.x + 1 + i * 3, o.y + 1);
                    bool drums = rng.Chance(0.3f);
                    Landmark(drums ? "b_yards_drums" : "b_yards_container", TileCenter(t) + new Vec2(drums ? 0 : 8, 6), drums ? 22f : 30f, drums ? 10f : 12f, -4f);
                }
                AddDecor("b_yards_rails", TileCenter(o.x + w / 2, o.y + h) + new Vec2(0, 6), false, true);
            }
            var cr = FindArea(4, 3, 1);
            if (cr.x >= 0)
            {
                Block(cr.x, cr.y, cr.x + 3, cr.y + 2);
                Landmark("b_yards_crane", TileCenter(cr.x + 2, cr.y + 2), 28f, 8f, -2f);
            }
            // oil: it burns when something goes off on it
            for (int k = 0; k < 6; k++)
            {
                var o = FindArea(4, 3, 0, 9f);
                if (o.x < 0) break;
                Vec2 c = TileCenter(o.x + 2, o.y + 1);
                AddHazard("oil", c, AddDecor("b_yards_oil", c, rng.Chance(0.5f), true));
                SlowPatch(c, 20f, 0.85f);
            }
        }

        void GenHollow()
        {
            // rock pillars break the long sight lines of the open ground
            for (int k = 0; k < 12; k++)
            {
                int w = rng.RangeInt(1, 3), h = rng.RangeInt(1, 2);
                var o = FindArea(w, h, 1, 8f);
                if (o.x < 0) break;
                Block(o.x, o.y, o.x + w - 1, o.y + h - 1);
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                        AddProp("rockwall", new Vec2i(o.x + x, o.y + y), WallData());
                if (rng.Chance(0.5f)) AddNode("rootglass", TileCenter(o.x + w, o.y + h) + Jitter(2f));
            }
            for (int k = 0; k < 7; k++)
            {
                var o = FindArea(3, 2, 0, 9f);
                if (o.x < 0) break;
                Vec2 c = TileCenter(o.x + 1, o.y + 1);
                AddHazard("web", c, AddDecor("b_hollow_web", c, rng.Chance(0.5f), true));
                SlowPatch(c, 18f, 0.45f);
            }
            for (int k = 0; k < 5 + (run.floor >= 15 ? 2 : 0); k++)
            {
                var o = FindArea(2, 2, 1, 12f);
                if (o.x < 0) break;
                Vec2 c = TileCenter(o.x + 1, o.y + 1);
                AddHazard("vent", c, AddDecor("b_hollow_vent", c));
            }
            for (int k = 0; k < 4; k++)
            {
                var o = FindArea(4, 2, 0, 8f);
                if (o.x < 0) break;
                AddDecor("b_hollow_pool", TileCenter(o.x + 2, o.y + 1), rng.Chance(0.5f), true);
            }
        }

        void GenThreshold()
        {
            // courts: paved squares ringed by columns, a lamp at each corner
            for (int k = 0; k < 2 + (run.floor >= 19 ? 1 : 0); k++)
            {
                var o = FindArea(11, 9, 1);
                if (o.x < 0) break;
                for (int x = o.x; x < o.x + 11; x++)
                    for (int y = o.y; y < o.y + 9; y++)
                        floors[new Vec2i(x, y)] = "court";
                // only the ring is blocked: the court itself stays open ground to fight on
                for (int x = o.x; x < o.x + 11; x += 2)
                {
                    AddColumn(new Vec2i(x, o.y));
                    if (x < o.x + 4 || x > o.x + 6) AddColumn(new Vec2i(x, o.y + 8));     // the way in, at the south
                }
                for (int y = o.y + 2; y < o.y + 8; y += 2)
                {
                    AddColumn(new Vec2i(o.x, y));
                    AddColumn(new Vec2i(o.x + 10, y));
                }
                AddDecor("b_threshold_lamp", TileCenter(o.x + 1, o.y + 1));
                AddDecor("b_threshold_lamp", TileCenter(o.x + 9, o.y + 1));
                AddDecor("b_threshold_pages", TileCenter(o.x + 5, o.y + 4) + Jitter(8f));
                if (k == 0) Landmark("b_threshold_arch", TileCenter(o.x + 5, o.y + 3), 50f, 8f, -2f);
                // the rune flagstones are in the courts, where the fighting is
                for (int n = 0; n < 3; n++)
                {
                    Vec2 c = TileCenter(o.x + 2 + rng.RangeInt(0, 6), o.y + 2 + rng.RangeInt(0, 4));
                    AddHazard("rune", c, AddDecor("b_threshold_rune", c, false, true));
                }
            }
            for (int k = 0; k < 4; k++)
            {
                var o = FindArea(2, 2, 0, 10f);
                if (o.x < 0) break;
                Vec2 c = TileCenter(o.x + 1, o.y + 1);
                AddHazard("rune", c, AddDecor("b_threshold_rune", c, false, true));
            }
        }

        void AddColumn(Vec2i t)
        {
            if (blocked.Contains(t)) return;
            blocked.Add(t);
            AddNode("column", TileCenter(t), false, biome.skin);
        }

        void GenRootbed()
        {
            // groves of spires
            for (int k = 0; k < 4; k++)
            {
                var o = FindArea(7, 7, 1);
                if (o.x < 0) break;
                Vec2i c = new Vec2i(o.x + 3, o.y + 3);
                for (int i = 0; i < 7; i++)
                {
                    float a = i / 7f * Mth.Tau;
                    var t = new Vec2i(c.x + Mth.RoundToInt(MathF.Cos(a) * 3f), c.y + Mth.RoundToInt(MathF.Sin(a) * 3f));
                    if (blocked.Contains(t)) continue;
                    blocked.Add(t);
                    AddNode("spire", TileCenter(t), i % 2 == 0, biome.skin);
                }
                AddNode("rootglass", TileCenter(c));
                blocked.Add(c);
            }
            for (int k = 0; k < 10; k++)
            {
                var o = FindArea(2, 2, 0, 10f);
                if (o.x < 0) break;
                Vec2 c = TileCenter(o.x + 1, o.y + 1);
                AddHazard("snare", c, AddDecor("b_rootbed_loops_" + rng.RangeInt(0, 1), c + new Vec2(0, 3), rng.Chance(0.5f), true));
            }
            for (int k = 0; k < 14; k++)
            {
                var t = RandomFree();
                if (t.x >= 0) eyes.Add(AddDecor("b_rootbed_eye", TileCenter(t) + Jitter(5f), rng.Chance(0.5f), true));
            }
        }

        // ------------------------------------------------------------ hazards at work

        /// Something exploded here: oil nearby catches.
        public void OnBlast(Vec2 at, float radius)
        {
            foreach (var h in hazards)
            {
                if (h.spent || h.kind != "oil" || h.pos.DistanceTo(at) > radius + 22f) continue;
                Ignite(h);
            }
        }

        void Ignite(Hazard h)
        {
            h.spent = true;
            if (h.decor >= 0) RemoveDecor(h.decor);
            var z = zones.Add(new Zone
            {
                shape = ZoneShape.Circle, pos = h.pos, radius = 22f, warn = 0.25f, live = 7f, dps = 16f * Diff.enemyDamage,
                color = Rgba.Hex("f08a2a"), hitsPlayer = true, hitsEnemies = true, sprite = "b_yards_oilfire", tag = "hazard",
            });
            bullets.SparkAt(h.pos, Rgba.Hex("f7d16d"), 18);
            g.Sfx("break", 0.7f, -2f);
            // a burning slick sets its neighbours going a moment later
            Vec2 at = h.pos;
            z.onFire = _ => { foreach (var o in hazards) if (!o.spent && o.kind == "oil" && o.pos.DistanceTo(at) < 70f) { var oo = o; Defer(() => Ignite(oo)); } };
        }

        void StepBiome(float dt)
        {
            if (hazards.Count == 0 && eyes.Count == 0) return;
            Vec2 pp = player.pos;
            foreach (var h in hazards)
            {
                if (h.spent) continue;
                h.cd -= dt;
                float d = h.pos.DistanceTo(pp);
                switch (h.kind)
                {
                    case "vent":
                        // breathes out every few seconds while someone is near enough to matter
                        if (h.cd <= 0f && d < 260f)
                        {
                            h.cd = rng.Range(6f, 9f);
                            zones.Add(new Zone
                            {
                                shape = ZoneShape.Circle, pos = h.pos + new Vec2(0, -2), radius = 30f, warn = 1.1f, live = 2.6f, dps = 9f * Diff.enemyDamage,
                                slow = 0.85f, color = Rgba.Hex("8fc66b"), hitsPlayer = true, hitsEnemies = true, tag = "hazard",
                            });
                        }
                        break;
                    case "rune":
                        if (h.armed > 0f)
                        {
                            h.armed -= dt;
                            if (h.armed <= 0f)
                            {
                                if (h.decor >= 0) SetDecorName(h.decor, "b_threshold_rune");
                                h.cd = 6f;
                            }
                        }
                        else if (h.cd <= 0f && d < 20f)
                        {
                            h.armed = 0.8f;
                            if (h.decor >= 0) SetDecorName(h.decor, "b_threshold_rune_lit");
                            zones.Add(new Zone
                            {
                                shape = ZoneShape.Circle, pos = h.pos, radius = 26f, warn = 0.8f, live = 0.18f, damage = 26f * Diff.enemyDamage,
                                color = Rgba.Hex("b072e0"), hitsPlayer = true, hitsEnemies = true, knock = 60f, tag = "hazard",
                            });
                            g.Sfx("gate", 1.6f, -6f);
                        }
                        break;
                    case "snare":
                        if (h.cd <= 0f && d < 26f)
                        {
                            h.cd = 5.5f;
                            zones.Add(new Zone
                            {
                                shape = ZoneShape.Circle, pos = h.pos, radius = 22f, warn = 0.45f, live = 2.2f, dps = 7f * Diff.enemyDamage, slow = 0.35f,
                                color = Rgba.Hex("cfc2ac"), hitsPlayer = true, hitsEnemies = false, sprite = "b_rootbed_snare", tag = "hazard",
                            });
                        }
                        break;
                }
            }
            // the eyes in the loam open as you pass
            foreach (int i in eyes)
            {
                var dd = decor[i];
                bool near = dd.pos.DistanceSqTo(pp) < 70f * 70f;
                string want = near ? "b_rootbed_eye_open" : "b_rootbed_eye";
                if (dd.name != want) SetDecorName(i, want);
            }
        }

        void SetDecorName(int i, string name)
        {
            var d = decor[i];
            d.name = name;
            decor[i] = d;
        }

        // ------------------------------------------------------------ light

        void DrawBiome(Frame f)
        {
            float dim = mods.Dim;
            if (player != null && player.blackoutT > 0f) dim *= 1f - 0.45f * Mth.Clamp(player.blackoutT / 0.35f, 0f, 1f);
            if (dim < 1f) f.ambient = f.ambient * new Rgba(dim, dim, dim * 1.1f);
            if (!Wb)
            {
                var view = new RectF(camera.x - 80, camera.y - 80, f.viewW + 160, f.viewH + 160);
                for (int i = 0; i < decor.Count; i++)
                {
                    var d = decor[i];
                    if (d.removed || !view.Contains(d.pos) || !GlowDecor.TryGetValue(d.name, out var c)) continue;
                    f.Light(d.pos + new Vec2(0, -6), c, d.name == "b_threshold_lamp" ? 52f : 30f, 0.45f);
                }
            }
            float dark = Math.Max(biome.dark, dim < 1f ? 0.8f : 0f);
            if (dark > 0f && player != null && !player.dead)
            {
                // the player's own lamp, warm against the cold of the place
                float flick = 1f + 0.04f * MathF.Sin(g.Clock * 7f);
                f.Light(player.pos + new Vec2(0, -12), Rgba.Hex("f4d49a"), (84f + 30f * (1f - dark)) * flick, 0.85f);
            }
        }
    }
}
