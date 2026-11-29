// Home: one continuous tile map the player owns. Farming, building and the
// settlement's residents live here. Warm palette, soft shapes, lamplight at
// night.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Home : MapBase
    {
        public const int W = 44, H = 32;
        public static readonly Vec2i GateTile = new Vec2i(22, 3);
        /// The farm track runs out through a gap in the east hedge to the Farrow Road.
        public const int RoadRow = 16;
        static readonly EdgeGap EastGap = new EdgeGap('E', RoadRow - 1, RoadRow + 1);

        readonly HashSet<Vec2i> reserved = new HashSet<Vec2i>();
        readonly HashSet<Vec2i> paths = new HashSet<Vec2i>();
        public readonly Dictionary<Vec2i, Building> bobj = new Dictionary<Vec2i, Building>();     // object layer
        readonly Dictionary<Vec2i, Building> bfloor = new Dictionary<Vec2i, Building>();          // floor layer
        public readonly Dictionary<Vec2i, Prop> bnodes = new Dictionary<Vec2i, Prop>();
        readonly Dictionary<Vec2i, int> flowers = new Dictionary<Vec2i, int>();                   // decor index, cleared when the tile is used
        readonly List<Vec2> lamps = new List<Vec2>();
        public Npc dee;
        public readonly FarmRaid raid;
        public readonly Dictionary<Vec2i, TrainingDummy> dummies = new Dictionary<Vec2i, TrainingDummy>();

        public Home(Game g) : base(g)
        {
            baseTint = new Rgba(1f, 0.98f, 0.94f);
            raid = new FarmRaid(this);
            BaseSetup(W, H, 1, EastGap);
            ExitThrough(EastGap, "road", "west", "The Farrow Road");
            Layout();
            foreach (var b in g.W.buildings) Register(b);
            PaintAll();
            Decorate();
            Vec2 spawn = TileCenter(10, 10);
            if (g.ArriveAt == "farm_east") spawn = TileCenter(W - 3, RoadRow) + new Vec2(0, 4);
            if (g.ArriveFromGate)
            {
                spawn = TileCenter(GateTile.x, GateTile.y + 2);
                g.ArriveFromGate = false;
            }
            SpawnPlayer(spawn);
        }

        void Reserve(int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    reserved.Add(new Vec2i(x, y));
        }

        void PathRect(int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    paths.Add(new Vec2i(x, y));
                    reserved.Add(new Vec2i(x, y));
                }
        }

        void Layout()
        {
            PathRect(22, 5, 22, 16);
            PathRect(21, 4, 23, 5);
            PathRect(10, 16, 36, 16);
            PathRect(10, 13, 10, 16);
            PathRect(32, 14, 32, 16);
            PathRect(35, 11, 35, 16);
            PathRect(34, 17, 35, 18);
            PathRect(36, RoadRow, W - 1, RoadRow);
            AddNow(new Signpost("signpost", "East: the Farrow Road, to the town of Farrowgate.") { pos = TileCenter(W - 4, RoadRow - 1) + new Vec2(0, 4) });
            reserved.Add(new Vec2i(W - 4, RoadRow - 1));
            Reserve(19, 1, 25, 5);
            Reserve(26, 1, 31, 5);
            Reserve(30, 11, 34, 14);
            Reserve(33, 5, 40, 11);
            Reserve(33, 17, 37, 20);
            AddProp("gate_home", GateTile);
            if (g.Flag("boss_harrow_dead")) AddProp("gate2", new Vec2i(28, 3));
            AddProp("mirror", new Vec2i(14, 8));
            reserved.Add(new Vec2i(14, 8));
            AddProp("well", new Vec2i(19, 14));
            reserved.Add(new Vec2i(19, 14));
            AddProp("bin", new Vec2i(20, 18));
            reserved.Add(new Vec2i(20, 18));
            AddProp("stall", new Vec2i(32, 13));
            AddProp("hut", new Vec2i(36, 8));
            AddProp("campfire", new Vec2i(35, 19));
            dee = AddNow(new Npc("dee", new Dictionary<string, Vec2>
            {
                { "stall", TileCenter(34, 13) + new Vec2(6, 2) },
                { "campfire", TileCenter(34, 19) + new Vec2(-8, 2) },
                { "hut", TileCenter(36, 9) + new Vec2(-2, 2) },
            }));
        }

        public override void OnFlag(string flag)
        {
            if (flag == "boss_harrow_dead") AddProp("gate2", new Vec2i(28, 3));
        }

        // ------------------------------------------------------------ tiles

        void PaintAll()
        {
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                {
                    bool gap = x == W - 1 && y >= EastGap.from && y <= EastGap.to;
                    if (!gap && (x == 0 || y == 0 || x == W - 1 || y == H - 1)) SetGround(x, y, "hedge_" + (Mth.CellHash(x, y) % 3));
                    else SetGround(x, y, GroundVariant("grass", x, y));
                    Paint(x, y);
                }
        }

        bool HasFarm(int x, int y) => g.W.farm.ContainsKey(x + "," + y);

        /// Work out what lies over the grass on one cell: floor, path or soil.
        void Paint(int x, int y)
        {
            var t = new Vec2i(x, y);
            if (bfloor.ContainsKey(t)) SetOver(x, y, "floor_" + (Mth.CellHash(x, y) % 2));
            else if (paths.Contains(t))
            {
                int m = MaskOf((a, b) => paths.Contains(new Vec2i(a, b)), x, y);
                SetOver(x, y, m == 15 ? "pathfill_" + (Mth.CellHash(x, y) % 3) : "path_" + m);
            }
            else if (g.W.farm.TryGetValue(t.Key(), out var ft))
            {
                int m = MaskOf(HasFarm, x, y);
                SetOver(x, y, (ft.w ? "soilwet_" : "soil_") + m);
            }
            else SetOver(x, y, "");
        }

        static readonly Vec2i[] Around = { new Vec2i(0, 0), new Vec2i(1, 0), new Vec2i(-1, 0), new Vec2i(0, 1), new Vec2i(0, -1) };

        /// Repaint a cell and its neighbours (their ragged edges depend on it).
        void Touch(Vec2i t)
        {
            if (flowers.TryGetValue(t, out var fi) && (g.W.farm.ContainsKey(t.Key()) || bobj.ContainsKey(t) || bfloor.ContainsKey(t)))
            {
                RemoveDecor(fi);
                flowers.Remove(t);
            }
            foreach (var o in Around)
            {
                var c = t + o;
                if (c.x >= 0 && c.y >= 0 && c.x < W && c.y < H) Paint(c.x, c.y);
            }
        }

        public override void Step(float dt)
        {
            base.Step(dt);
            raid.Step(dt);
        }

        public override List<Marker> Markers()
        {
            var m = base.Markers();
            foreach (var f in raid.foes) if (!f.removed) m.Add(new Marker { name = "Raider", pos = f.pos, color = Rgba.Hex("d37853") });
            return m;
        }

        public override void OnNewDay()
        {
            // a raid does not outlast the night (sleeping ends it: nothing gained, nothing lost)
            if (raid.active) raid.End(false, "Morning comes and the raiders melt away.");
            dee.Snap();
            foreach (var k in g.W.farm.Keys)
            {
                var t = Vec2i.FromKey(k);
                Paint(t.x, t.y);
            }
        }

        /// Things that make the farm feel lived in. Placed from a fixed hash,
        /// so the farm looks the same every visit.
        void Decorate()
        {
            // an orchard edge: apple trees standing in the hedge line
            for (int x = 1; x < W - 1; x += 3)
            {
                if (Math.Abs(x - GateTile.x) > 5 && !(x >= 26 && x <= 30))
                    AddDecor("htree_" + (Mth.CellHash(x, 0) % 2), TileCenter(x, 1) + new Vec2(Mth.CellHash(x, 1) % 5 - 2, -2), Mth.CellHash(x, 2) % 2 == 0);
                AddDecor("htree_" + (Mth.CellHash(x, 9) % 2), TileCenter(x, H - 1) + new Vec2(Mth.CellHash(x, 3) % 5 - 2, 4), Mth.CellHash(x, 4) % 2 == 0);
            }
            for (int y = 3; y < H - 2; y += 3)
            {
                AddDecor("htree_" + (Mth.CellHash(0, y) % 2), TileCenter(0, y) + new Vec2(4, Mth.CellHash(1, y) % 5), Mth.CellHash(2, y) % 2 == 0);
                if (Math.Abs(y - RoadRow) > 2)
                    AddDecor("htree_" + (Mth.CellHash(5, y) % 2), TileCenter(W - 1, y) + new Vec2(-4, Mth.CellHash(3, y) % 5), Mth.CellHash(4, y) % 2 == 0);
            }
            // bushes and flowers on free ground
            for (int x = 2; x < W - 2; x++)
                for (int y = 2; y < H - 2; y++)
                {
                    var t = new Vec2i(x, y);
                    if (reserved.Contains(t) || bobj.ContainsKey(t) || bfloor.ContainsKey(t) || g.W.farm.ContainsKey(t.Key())) continue;
                    int h = Mth.CellHash(x, y, 7) % 100;
                    bool nearEdge = x < 4 || y < 4 || x > W - 5 || y > H - 5;
                    if (nearEdge && h < 9)
                    {
                        AddDecor("bush", TileCenter(t) + new Vec2(h % 5 - 2, 2));
                        reserved.Add(t);
                    }
                    else if (h >= 92)
                        flowers[t] = AddDecor("flower_" + (h % 3), TileCenter(t) + new Vec2(h % 7 - 3, (h / 7) % 5), false, true);
                }
            // the yard around the shack
            AddYard("barrel", new Vec2i(16, 10), new Vec2(2, 0));
            AddYard("woodpile", new Vec2i(16, 12), new Vec2(4, 0));
            AddYard("scarecrow", new Vec2i(6, 15), Vec2.Zero);
            AddYard("signpost", new Vec2i(24, 6), new Vec2(-2, 0));
            // lamp posts along the lane
            foreach (var t in new[] { new Vec2i(21, 8), new Vec2i(23, 13), new Vec2i(15, 15), new Vec2i(28, 15), new Vec2i(33, 16), new Vec2i(21, 17) })
            {
                reserved.Add(t);
                Vec2 p = TileCenter(t) + new Vec2(0, 4);
                AddDecor("lantern", p);
                lamps.Add(p + new Vec2(2, -26));
            }
        }

        void AddYard(string name, Vec2i t, Vec2 off)
        {
            AddDecor(name, TileCenter(t) + off);
            reserved.Add(t);
        }

        // ------------------------------------------------------------ building

        bool IsFence(int x, int y) => bobj.TryGetValue(new Vec2i(x, y), out var b) && b.type == "fence";

        bool FenceVertical(int x, int y)
        {
            bool n = IsFence(x, y - 1) || IsFence(x, y + 1);
            bool e = IsFence(x - 1, y) || IsFence(x + 1, y);
            return n && !e;
        }

        void MakeNode(Building b)
        {
            var t = new Vec2i(b.x, b.y);
            if (bnodes.TryGetValue(t, out var old)) old.Remove();
            var d = new PropData();
            if (b.type == "fence") d.vertical = FenceVertical(b.x, b.y);
            bnodes[t] = AddProp(b.type, t, d);
            // a dummy is something to hit: its post is the prop, the dummy itself an entity on it
            if (b.type == "training_dummy" && !dummies.ContainsKey(t)) dummies[t] = AddNow(new TrainingDummy { pos = TileCenter(t) + new Vec2(0, -2) });
        }

        void Register(Building b)
        {
            var t = new Vec2i(b.x, b.y);
            var def = data.buildables[b.type];
            if (def.layer == "floor") bfloor[t] = b;
            else
            {
                bobj[t] = b;
                MakeNode(b);
                if (b.type == "fence")
                {
                    // neighbouring fences may need to turn to meet this one
                    foreach (var o in Around)
                    {
                        if (o.x == 0 && o.y == 0) continue;
                        if (bobj.TryGetValue(t + o, out var nb) && nb.type == "fence") MakeNode(nb);
                    }
                }
            }
        }

        public bool CanPlace(string type, Vec2i tile)
        {
            if (!InBounds(tile)) return false;
            if (reserved.Contains(tile) || g.W.farm.ContainsKey(tile.Key())) return false;
            var def = data.buildables[type];
            if (def.layer == "floor") return !bfloor.ContainsKey(tile);
            if (bobj.ContainsKey(tile)) return false;
            if (def.solid && player != null && TileOf(player.pos + new Vec2(0, -4)) == tile) return false;
            return true;
        }

        public override void PlaceBuilding(string type, Vec2i tile)
        {
            if (!CanPlace(type, tile))
            {
                g.Sfx("empty");
                return;
            }
            var def = data.buildables[type];
            if (def.flag != "" && !g.Flag(def.flag))
            {
                g.Toast(def.name + ": you do not know how to build it yet. Dee might.");
                g.Sfx("empty");
                return;
            }
            if (!player.S.Pay(def.cost))
            {
                g.Toast(def.name + " needs " + g.CostText(def.cost) + ".");
                g.Sfx("empty");
                return;
            }
            var b = new Building { type = type, x = tile.x, y = tile.y };
            g.W.buildings.Add(b);
            Register(b);
            g.SetFlag("built_something");
            g.Sfx("build");
            bullets.SparkAt(TileCenter(tile) + new Vec2(0, 6), Rgba.Hex("b8985c"), 6);
            Touch(tile);
        }

        public override void RemoveBuilding(Vec2i tile)
        {
            Building b = null;
            if (bobj.TryGetValue(tile, out b))
            {
                bobj.Remove(tile);
                if (dummies.TryGetValue(tile, out var dm)) { dm.Remove(); dummies.Remove(tile); }
                if (bnodes.TryGetValue(tile, out var n))
                {
                    n.Remove();
                    bnodes.Remove(tile);
                }
            }
            else if (bfloor.TryGetValue(tile, out b)) bfloor.Remove(tile);
            if (b == null) return;
            g.W.buildings.Remove(b);
            foreach (var kv in data.buildables[b.type].cost) player.S.AddItem(kv.Key, kv.Value);
            g.Sfx("chop");
            Touch(tile);
        }

        // ------------------------------------------------------------ farming

        public bool CanTill(Vec2i tile)
        {
            return InBounds(tile) && !reserved.Contains(tile) && !bobj.ContainsKey(tile) && !bfloor.ContainsKey(tile) && !g.W.farm.ContainsKey(tile.Key());
        }

        public override void UseTool(string tool, Vec2i tile)
        {
            string k = tile.Key();
            var farm = g.W.farm;
            switch (tool)
            {
                case "hoe":
                    if (CanTill(tile))
                    {
                        farm[k] = new FarmTile();
                        g.Sfx("till");
                        bullets.SparkAt(TileCenter(tile) + new Vec2(0, 8), Rgba.Hex("8a6a43"), 6);
                    }
                    else if (farm.TryGetValue(k, out var ft) && ft.crop == "")
                    {
                        farm.Remove(k);
                        g.Sfx("till", 0.8f);
                    }
                    else if (farm.TryGetValue(k, out ft) && g.CropReady(ft)) Harvest(k);
                    break;
                case "can":
                    if (farm.TryGetValue(k, out var wt) && !wt.w)
                    {
                        wt.w = true;
                        g.Sfx("water");
                        bullets.SparkAt(TileCenter(tile) + new Vec2(0, 8), Rgba.Hex("70afcd"), 8);
                    }
                    break;
                case "seed":
                {
                    if (!farm.TryGetValue(k, out var st) || st.crop != "") return;
                    var S = player.S;
                    string seedId = S.seedSel;
                    if (S.Count(seedId) <= 0)
                    {
                        var owned = player.OwnedSeeds();
                        if (owned.Count == 0)
                        {
                            if (player.input.Pressed(Act.Fire)) g.Toast("No seeds. Dee sells them at her stall.");
                            return;
                        }
                        seedId = owned[0];
                        S.seedSel = seedId;
                    }
                    S.RemoveItem(seedId, 1);
                    st.crop = data.Item(seedId).crop;
                    st.g = 0;
                    g.SetFlag("planted");
                    g.Sfx("plant");
                    break;
                }
            }
            Touch(tile);
        }

        public void Harvest(string k)
        {
            if (!g.W.farm.TryGetValue(k, out var t) || !g.CropReady(t)) return;
            var crop = data.crops[t.crop];
            int n = g.Rnd.RangeInt(crop.yieldMin, crop.yieldMax);
            player.S.AddItem(crop.produce, n);
            player.S.AddXp(crop.xp);
            var tile = Vec2i.FromKey(k);
            bullets.Text(TileCenter(tile) + new Vec2(0, -14), "+" + n + " " + crop.name, Rgba.Hex("f7f5ec"));
            t.crop = "";
            t.g = 0;
            g.Sfx("harvest");
            Touch(tile);
        }

        public override TileInteraction TileInteractionFor(Player pl)
        {
            if (pl.buildMode) return null;
            foreach (var t in new[] { TileOf(pl.pos + new Vec2(0, -2)), pl.TargetTile() })
            {
                string k = t.Key();
                if (g.W.farm.TryGetValue(k, out var ft) && g.CropReady(ft))
                    return new TileInteraction { prompt = "Harvest " + data.crops[ft.crop].name, action = () => Harvest(k) };
            }
            return null;
        }

        // ------------------------------------------------------------ drawing

        /// Corner brackets around the tile the player is pointing at.
        static void Brackets(RenderList r, RectF b, Rgba col)
        {
            var ink = Rgba.Hex("17111b");
            float[][] corners =
            {
                new[] { b.x, b.y, 1f, 1f }, new[] { b.x + b.w - 1, b.y, -1f, 1f },
                new[] { b.x, b.y + b.h - 1, 1f, -1f }, new[] { b.x + b.w - 1, b.y + b.h - 1, -1f, -1f },
            };
            foreach (var c in corners)
            {
                for (int i = 0; i < 4; i++)
                {
                    r.Rect(c[0] + c[2] * i, c[1], 1, 1, col);
                    r.Rect(c[0], c[1] + c[3] * i, 1, 1, col);
                }
                r.Rect(c[0] - c[2], c[1] - c[3], 1, 1, ink);
            }
        }

        protected override void DrawOverlay(Frame f)
        {
            if (player == null || player.dead) return;
            var r = f.world;
            var a = player.Active();
            var tile = player.TargetTile();
            var b = new RectF(tile.x * T, tile.y * T, T, T);
            if (player.buildMode)
            {
                string type = data.buildOrder[player.buildSel];
                bool ok = CanPlace(type, tile) && player.S.HasAll(data.buildables[type].cost);
                var col = ok ? Rgba.Hex("bdd08a") : Rgba.Hex("d37853");
                r.Rect(b, col.WithA(0.28f));
                Brackets(r, b, col);
            }
            else if (a.kind == "tool" || a.kind == "seed")
            {
                r.Rect(b, new Rgba(1, 1, 1, 0.10f));
                Brackets(r, b, Rgba.Hex("fbf9f2"));
            }
        }

        public override void Draw(Frame f)
        {
            base.Draw(f);
            var r = f.world;
            // crops stand in their soil and sort with everything else
            foreach (var kv in g.W.farm)
            {
                var ft = kv.Value;
                if (ft.crop == "") continue;
                var t = Vec2i.FromKey(kv.Key);
                Vec2 p = TileCenter(t) + new Vec2(0, 2);
                if (p.x < camera.x - 16 || p.x > camera.x + f.viewW + 16 || p.y < camera.y - 16 || p.y > camera.y + f.viewH + 32) continue;
                float prog = Mth.Clamp((float)ft.g / data.crops[ft.crop].days, 0f, 1f);
                int stage = prog >= 1f ? 3 : (int)MathF.Floor(prog * 3f);
                r.layer = Layers.Sorted;
                r.key = p.y;
                r.Prop("crop_" + ft.crop, p.x, p.y, stage);
            }
            float e = 0.6f * Darkness();
            foreach (var l in lamps) f.Light(l, Rgba.Hex("f4b14b"), 52f, e);
        }
    }
}
