// A floor of the Cuttings: one generated map with a gate to go home by, a
// boss in its field at the top, and, once the boss is dead, an exit
// somewhere out in the floor.
//
// The skeleton is fixed (gate in the south, road north, the boss's field at
// the top) and everything else is placed from the floor's seed: abandoned
// farms, a cave, forest, rocks, herbs and enemies. A new run has a new seed,
// so the same floor number never lays out the same way twice.
//
// Nothing here is saved. A floor belongs to the run (RunState) and is gone
// when the player goes home.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public struct RectI
    {
        public int x0, y0, x1, y1;
        public RectI(int x0, int y0, int x1, int y1) { this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; }
        public bool Contains(Vec2i t, int margin = 0) => t.x >= x0 - margin && t.x <= x1 + margin && t.y >= y0 - margin && t.y <= y1 + margin;
        public Vec2i Center => new Vec2i((x0 + x1) / 2, (y0 + y1) / 2);
    }

    public sealed partial class Floor : MapBase
    {
        public const int W = 110, H = 84;
        public static readonly Vec2i GateTile = new Vec2i(55, 79);

        public readonly FloorDef def;
        public readonly BiomeDef biome;
        public readonly RunState run;
        public readonly Difficulty Diff;
        public readonly FloorMods mods;
        public readonly FloorEvents events;
        bool Wb => biome.IsWindbreak;
        /// The boss's field, in tiles. The exit never appears inside it.
        public RectI Arena = new RectI(35, 3, 74, 28);

        sealed class FogBank
        {
            public Vec2 pos, vel;
            public float r;
            public Vec2[] puffs;
            public bool[] flips;
        }

        sealed class Flame
        {
            public Vec2 pos;
            public float t, phase;
        }

        readonly Rng rng;
        readonly HashSet<Vec2i> blocked = new HashSet<Vec2i>();
        readonly HashSet<Vec2i> road = new HashSet<Vec2i>();
        readonly Dictionary<Vec2i, string> floors = new Dictionary<Vec2i, string>();
        int AX0 => Arena.x0;
        int AY0 => Arena.y0;
        int AX1 => Arena.x1;
        int AY1 => Arena.y1;
        public string arenaState = "idle";       // idle, fight, done
        public BossBase boss;
        Vec2 bossPos;
        public readonly List<Vec2> furrows = new List<Vec2>();
        readonly List<int> furrowDecor = new List<int>();
        readonly List<Flame> fires = new List<Flame>();
        readonly List<FogBank> fog = new List<FogBank>();
        readonly List<Prop> entranceProps = new List<Prop>();
        readonly List<Prop> anchors = new List<Prop>();
        public Prop exitDoor;

        public int FireCount => fires.Count;
        public int FurrowCount => furrows.Count;

        public Floor(Game g, RunState run) : base(g)
        {
            this.run = run;
            def = g.Data.Floor(run.floor);
            biome = g.Data.Biome(def.biome);
            Diff = Difficulty.ForFloor(run.floor, g.P != null ? g.P.tier : 0, g.P != null ? g.P.level : 1);
            // the floor's modifiers are rolled from their own stream, so they never move the layout
            mods = new FloorMods(this);
            mods.Roll(new Rng(run.FloorSeed ^ 0x2f6b5d1));
            mods.Apply(Diff);
            // boons that grow the enemies of floors grown after them
            Diff.enemyHp *= 1f + Boons.Sum(g, "enemy_hp");
            events = new FloorEvents(this);
            isRegion = true;
            baseTint = Wb ? new Rgba(0.86f, 0.91f, 0.97f) : biome.tint;     // cool and drained, the opposite of home
            BaseSetup(W, H, 0);
            rng = new Rng(run.FloorSeed);
            GenRoad();
            GenArena();
            GenFarms();
            GenCave();
            GenSanctum();       // after the fixed buildings, before anything that looks for free ground
            GenBiome();
            Scatter();
            GenExtras();
            PaintTiles();
            AddProp("gate_region", GateTile);
            SpawnPlayer(TileCenter(GateTile.x, GateTile.y + 1) + new Vec2(0, 4));
            g.SetFlag("visited_region");
            Flush();
            sanctum?.Purge();
        }

        /// Walls of a ruin wear the biome's skin.
        PropData WallData() => Wb ? null : new PropData { skin = biome.skin };

        /// One enemy from a list of the biome's roster, or `fallback` when none fit this floor.
        string Roster(List<BiomePick> list, string fallback) { var id = BiomeDef.Pick(list, run.floor, rng); return id != "" ? id : fallback; }

        void Block(int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    blocked.Add(new Vec2i(x, y));
        }

        bool Free(Vec2i t) => t.x >= 2 && t.y >= 2 && t.x < W - 2 && t.y < H - 2 && !blocked.Contains(t);

        Vec2i RandomFree(int margin = 0)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                var t = new Vec2i(rng.RangeInt(3, W - 4), rng.RangeInt(3, H - 4));
                bool ok = true;
                for (int dx = -margin; dx <= margin && ok; dx++)
                    for (int dy = -margin; dy <= margin; dy++)
                        if (blocked.Contains(new Vec2i(t.x + dx, t.y + dy))) { ok = false; break; }
                if (ok) return t;
            }
            return new Vec2i(-1, -1);
        }

        public Vec2 Jitter(float amount = 3f) => new Vec2(rng.Range(-amount, amount), rng.Range(-amount, amount)).Round();

        // ------------------------------------------------------------ skeleton

        void GenRoad()
        {
            float phase = rng.Float() * Mth.Tau;
            var litter = biome.litter.Count > 0 ? biome.litter : new List<string> { "sign_bent", "rbarrel", "tire", "planks", "bones", "cart", "deadbush" };
            for (int y = 29; y < 80; y++)
            {
                float f = (y - 29) / 50f;
                int x = 55 + Mth.RoundToInt(MathF.Sin(y * 0.17f + phase) * 6f * MathF.Sin(Mth.Pi * f));
                for (int dx = -1; dx <= 1; dx++)
                {
                    road.Add(new Vec2i(x + dx, y));
                    blocked.Add(new Vec2i(x + dx, y));
                }
                // what people dropped on the way out
                if (y > 34 && y < 74 && rng.Chance(0.16f))
                {
                    int side = rng.Chance(0.5f) ? -3 : 3;
                    string what = litter[rng.RangeInt(0, litter.Count - 1)];
                    Vec2 at = TileCenter(x + side, y) + Jitter(4f);
                    bool flip = rng.Chance(0.5f);
                    AddDecor(what, at, flip, Wb ? what == "planks" || what == "bones" || what == "tire" : biome.IsFlat(what));
                }
            }
            Block(49, 73, 61, 82);
        }

        void GenArena()
        {
            for (int x = AX0; x <= AX1; x++)
                for (int y = AY0; y <= AY1; y++)
                {
                    floors[new Vec2i(x, y)] = "arena";
                    bool edge = x == AX0 || x == AX1 || y == AY0 || y == AY1;
                    if (edge && !(y == AY1 && x >= 54 && x <= 56))
                    {
                        bool side = (x == AX0 || x == AX1) && y != AY0 && y != AY1;
                        AddProp("regionfence", new Vec2i(x, y), new PropData { vertical = side });
                    }
                }
            Block(AX0 - 3, AY0 - 2, AX1 + 3, AY1 + 3);
            bossPos = TileCenter(55, 11);
            boss = Bosses.Create(def.boss);
            boss.def = g.Data.bosses.TryGetValue(def.boss, out var bd) ? bd : g.Data.bosses["old_harrow"];
            boss.pos = bossPos;
            AddNow(boss);
            boss.BuildArena();
        }

        void GenFarms()
        {
            var slots = new List<Vec2i> { new Vec2i(16, 54), new Vec2i(86, 56), new Vec2i(16, 34), new Vec2i(86, 34), new Vec2i(30, 68) };
            for (int i = slots.Count - 1; i > 0; i--)
            {
                int j = rng.RangeInt(0, i);
                var tmp = slots[i];
                slots[i] = slots[j];
                slots[j] = tmp;
            }
            int secret = rng.RangeInt(0, 2);
            for (int i = 0; i < 3; i++) Farm(slots[i], i, i == secret);
        }

        static readonly string[][] LootIds = { new[] { "scrap", "ammo_shell", "tallies" }, new[] { "bandage", "ammo_rifle", "tallies" }, new[] { "copper_ore", "scrap", "tallies" } };
        static readonly int[][] LootN = { new[] { 3, 6, 14 }, new[] { 1, 12, 10 }, new[] { 2, 2, 18 } };

        static PropData Crate(string pid, int set)
        {
            var d = new PropData { pid = pid };
            for (int i = 0; i < 3; i++) d.Loot(LootIds[set][i], LootN[set][i]);
            return d;
        }

        void Farm(Vec2i o, int idx, bool secret)
        {
            int w = 8, h = 6;
            Block(o.x - 4, o.y - 3, o.x + w + 6, o.y + h + 5);
            for (int x = o.x; x < o.x + w; x++)
                for (int y = o.y; y < o.y + h; y++)
                {
                    bool edge = x == o.x || x == o.x + w - 1 || y == o.y || y == o.y + h - 1;
                    // Two front doors: a copy that did not quite line up.
                    bool door = y == o.y + h - 1 && (x == o.x + 2 || x == o.x + 5);
                    bool crack = secret && x == o.x + w - 1 && y == o.y + 2;
                    floors[new Vec2i(x, y)] = "house";
                    if (crack) AddNode("cracked", TileCenter(x, y));
                    else if (edge && !door) AddProp("regionwall", new Vec2i(x, y), WallData());
                }
            AddProp("crate", new Vec2i(o.x + 2, o.y + 2), Crate("farm" + idx + "_a", idx % 3));
            AddProp("crate", new Vec2i(o.x + 5, o.y + 1), Crate("farm" + idx + "_b", (idx + 1) % 3));
            if (secret)
            {
                // A walled-off annex behind a cracked wall.
                for (int x = o.x + w; x < o.x + w + 3; x++)
                    for (int y = o.y + 1; y < o.y + 5; y++)
                    {
                        floors[new Vec2i(x, y)] = "house";
                        bool wall = x == o.x + w + 2 || y == o.y + 1 || y == o.y + 4;
                        if (wall) AddProp("regionwall", new Vec2i(x, y), WallData());
                    }
                AddProp("crate", new Vec2i(o.x + w + 1, o.y + 2), TreasureCache("secret_" + idx));
                if (!g.Flag("ledger_1")) AddProp("ledger", new Vec2i(o.x + w, o.y + 3));
                AddDecor("skull", TileCenter(o.x + w + 1, o.y + 3) + new Vec2(3, 2), false, true);
            }
            string pile = Wb || biome.id == "yards" || biome.id == "orchard" ? "scrap" : biome.ore;
            AddNode(pile, TileCenter(o.x - 2, o.y + 3));
            AddNode(pile, TileCenter(o.x + w + 4, o.y + 5), true);
            for (int i = 0; i < 5; i++) AddProp("regionfence", new Vec2i(o.x - 3 + i, o.y + h + 2));
            if (biome.id == "hollow")
            {
                AddNode("glowcap", TileCenter(o.x + 1, o.y + h + 3));
                AddNode("glowcap", TileCenter(o.x + 6, o.y + h + 3));
            }
            else
            {
                AddPropAt("herb", TileCenter(o.x + 1, o.y + h + 3));
                AddPropAt("herb", TileCenter(o.x + 6, o.y + h + 3));
            }
            // a yard somebody left in a hurry
            var y7 = biome.yard.Count >= 7 ? biome.yard : new List<string> { "rbarrel", "planks", "cart", "bones", "puddle", "tree_dead", "deadbush" };
            AddDecor(y7[0], TileCenter(o.x - 1, o.y + h - 1) + Jitter(), false, !Wb && biome.IsFlat(y7[0]));
            AddDecor(y7[1], TileCenter(o.x + 3, o.y + h + 1) + Jitter(), false, Wb || biome.IsFlat(y7[1]));
            AddDecor(y7[2], TileCenter(o.x + w + 1, o.y + h + 2) + Jitter(), idx % 2 == 0, !Wb && biome.IsFlat(y7[2]));
            AddDecor(y7[3], TileCenter(o.x + 6, o.y + h + 1) + Jitter(), false, Wb || biome.IsFlat(y7[3]));
            AddDecor(y7[4], TileCenter(o.x - 2, o.y + h + 1) + Jitter(), false, Wb || biome.IsFlat(y7[4]));
            AddDecor(y7[5], TileCenter(o.x + w + 2, o.y - 1));
            AddDecor(y7[6], TileCenter(o.x - 2, o.y) + Jitter());
            Vec2 front = TileCenter(o.x + 4, o.y + h + 1);
            for (int i = 0; i < 3; i++)
                SpawnEnemy(Wb ? "husk_shambler" : Roster(biome.melee, "husk_shambler"), front + new Vec2(-25 + 25 * i, rng.Range(0f, 20f)), (idx == 2 && i == 1) || rng.Chance(Diff.eliteChance * 0.5f));
            SpawnEnemy(Wb ? "husk_spitter" : Roster(biome.ranged, "husk_spitter"), TileCenter(o.x + 4, o.y + 3));
        }

        void GenCave()
        {
            bool left = rng.Chance(0.5f);
            var o = left ? new Vec2i(6, 42) : new Vec2i(91, 42);
            int w = 13, h = 10;
            Block(o.x - 2, o.y - 2, o.x + w + 2, o.y + h + 2);
            int entX = left ? o.x + w - 1 : o.x;
            for (int x = o.x; x < o.x + w; x++)
                for (int y = o.y; y < o.y + h; y++)
                {
                    floors[new Vec2i(x, y)] = "cave";
                    bool edge = x == o.x || x == o.x + w - 1 || y == o.y || y == o.y + h - 1;
                    bool entrance = x == entX && (y == o.y + 4 || y == o.y + 5);
                    if (edge && !entrance) AddProp("rockwall", new Vec2i(x, y), WallData());
                }
            var used = new HashSet<Vec2i>();
            for (int i = 0; i < 7; i++)
            {
                var t = new Vec2i(rng.RangeInt(o.x + 1, o.x + w - 2), rng.RangeInt(o.y + 1, o.y + h - 2));
                if (used.Contains(t) || (t.y >= o.y + 3 && t.y <= o.y + 6 && Math.Abs(t.x - entX) < 4)) continue;
                used.Add(t);
                // the deeper caves also hold the deeper ore
                string node = i < 6 ? (i % 2 == 1 && !Wb ? biome.ore : "copper") : "rock";
                AddNode(node, TileCenter(t), false, node == "rock" ? biome.skin : "");
            }
            var cache = new PropData { pid = "cave" }.Loot("copper_ore", 4).Loot("tallies", Wb ? 24 : Coins(24)).Loot("bandage", 1);
            if (!Wb) cache.Loot(biome.ore == "copper" ? "scrap" : biome.ore, 2);
            AddProp("crate", new Vec2i(o.x + w / 2, o.y + 1), cache);
            AddDecor("bones", TileCenter(o.x + w / 2 + 2, o.y + 2), false, true);
            Vec2 mid = TileCenter(o.x + w / 2, o.y + h / 2);
            SpawnEnemy(Wb ? "burrow_hog" : Roster(biome.lurker, "burrow_hog"), mid + new Vec2(-30, -20));
            SpawnEnemy(Wb ? "burrow_hog" : Roster(biome.lurker, "burrow_hog"), mid + new Vec2(30, 25));
            SpawnEnemy(Wb ? "husk_shambler" : Roster(biome.melee, "husk_shambler"), mid, true);
        }

        // ------------------------------------------------------------ scatter

        void Scatter()
        {
            var noise = new Noise(run.FloorSeed) { Frequency = 0.07f };
            int placed = 0;
            for (int attempt = 0; attempt < 900 && placed < 300; attempt++)
            {
                var t = new Vec2i(rng.RangeInt(2, W - 3), rng.RangeInt(2, H - 3));
                if (!Free(t) || noise.Get(t.x, t.y) < -0.05f) continue;
                blocked.Add(t);
                AddNode(biome.tall, TileCenter(t) + Jitter(), false, biome.skin);
                placed++;
                // Mirror-image twins: the Rootbed copies what it has already grown.
                var twin = new Vec2i(t.x + 2, t.y);
                if (rng.Chance(0.22f) && Free(twin))
                {
                    blocked.Add(twin);
                    AddNode(biome.tall, TileCenter(twin) + Jitter(1f), true, biome.skin);
                    placed++;
                }
            }
            for (int i = 0; i < 46; i++)
            {
                var t = RandomFree();
                if (t.x >= 0)
                {
                    blocked.Add(t);
                    AddNode("rock", TileCenter(t) + Jitter(), false, biome.skin);
                }
            }
            for (int i = 0; i < 9; i++)
            {
                var t = RandomFree();
                if (t.x >= 0)
                {
                    blocked.Add(t);
                    // past the Windbreak a third of the veins are the biome's own ore
                    AddNode(!Wb && i % 3 == 0 ? biome.ore : "copper", TileCenter(t));
                }
            }
            bool scrapHere = Wb || biome.id == "yards" || biome.id == "orchard";
            for (int i = 0; i < 14; i++)
            {
                var t = RandomFree(1);
                if (t.x >= 0)
                {
                    blocked.Add(t);
                    if (scrapHere || i % 2 == 0) AddNode("scrap", TileCenter(t), rng.Chance(0.5f));
                    else AddNode("rock", TileCenter(t), rng.Chance(0.5f), biome.skin);
                }
            }
            for (int i = 0; i < 44; i++)
            {
                var t = RandomFree();
                if (t.x < 0) continue;
                // nothing green grows in the dark: glowcaps instead
                if (biome.id == "hollow" && i % 2 == 0) AddNode("glowcap", TileCenter(t) + Jitter());
                else AddPropAt("herb", TileCenter(t) + Jitter());
            }
            string[] extraId = { "scrap", "ammo_shell", "ammo_rifle", "bandage", "herb" };
            int[] extraN = { 2, 4, 8, 1, 3 };
            for (int i = 0; i < 6; i++)
            {
                var t = RandomFree(1);
                if (t.x >= 0)
                {
                    blocked.Add(t);
                    var d = new PropData { pid = "c" + i }.Loot("tallies", Coins(rng.RangeInt(8, 20)));
                    int e = rng.RangeInt(0, 4);
                    d.Loot(extraId[e], extraN[e]);
                    AddProp("crate", t, d);
                }
            }
            Vec2 gate = TileCenter(GateTile);
            int packs = Mth.RoundToInt(12 * Diff.density);
            for (int i = 0; i < packs; i++)
            {
                var t = RandomFree(1);
                if (t.x < 0 || TileCenter(t).DistanceTo(gate) < 14 * T) continue;
                Vec2 c = TileCenter(t);
                int n = rng.RangeInt(2, 3);
                int eliteI = rng.Chance(Diff.eliteChance * 2.5f) ? 0 : -1;
                for (int j = 0; j < n; j++)
                    SpawnEnemy(Wb ? "husk_shambler" : Roster(biome.melee, "husk_shambler"), c + new Vec2(rng.Range(-25f, 25f), rng.Range(-20f, 20f)), j == eliteI);
                if (rng.Chance(0.55f))
                    SpawnEnemy(Wb ? "husk_spitter" : Roster(biome.ranged, "husk_spitter"), c + new Vec2(rng.Range(-35f, 35f), rng.Range(-35f, 35f)));
            }
            int hogs = Mth.RoundToInt(10 * Diff.density);
            for (int i = 0; i < hogs; i++)
            {
                var t = RandomFree(1);
                if (t.x < 0 || TileCenter(t).DistanceTo(gate) < 9 * T) continue;
                SpawnEnemy(Wb ? "burrow_hog" : Roster(biome.lurker, "burrow_hog"), TileCenter(t));
                // hogs lie up in long grass, so long grass is worth a second look
                for (int j = 0; j < 5; j++)
                    AddDecor(Wb || biome.undergrowth.Count < 2 ? "tallgrass_" + (j % 2) : biome.undergrowth[j % 2].id, TileCenter(t) + new Vec2(rng.Range(-20f, 20f), rng.Range(-12f, 14f)), rng.Chance(0.5f));
            }
            // undergrowth and litter
            for (int i = 0; i < 260; i++)
            {
                var t = new Vec2i(rng.RangeInt(2, W - 3), rng.RangeInt(2, H - 3));
                if (floors.ContainsKey(t) || road.Contains(t)) continue;
                float roll = rng.Float();
                Vec2 pos = TileCenter(t) + Jitter(5f);
                bool flip = rng.Chance(0.5f);
                if (!Wb)
                {
                    string what = BiomeDef.Pick(biome.undergrowth, run.floor, rng);
                    if (what != "") AddDecor(what, pos, flip && !biome.IsFlat(what), biome.IsFlat(what));
                    continue;
                }
                if (roll < 0.62f) AddDecor("tallgrass_" + rng.RangeInt(0, 1), pos, flip);
                else if (roll < 0.76f) AddDecor("deadbush", pos, flip);
                else if (roll < 0.86f) AddDecor("puddle", pos, false, true);
                else if (roll < 0.93f) AddDecor("bones", pos, flip, true);
                else if (roll < 0.97f) AddDecor("planks", pos, flip, true);
                else AddDecor("tire", pos, false, true);
            }
            // fog banks: clusters of the same soft sprite
            for (int i = 0; i < (Wb ? 8 : biome.fog); i++)
            {
                var b = new FogBank
                {
                    pos = new Vec2(rng.Range(100f, W * T - 100f), rng.Range(300f, H * T - 250f)),
                    r = rng.Range(65f, 110f),
                    vel = new Vec2(rng.Range(-6f, 6f), rng.Range(-4f, 4f)),
                    puffs = new Vec2[7],
                    flips = new bool[7],
                };
                for (int j = 0; j < 7; j++)
                {
                    b.puffs[j] = (Vec2.FromAngle(rng.Float() * Mth.Tau) * rng.Range(0f, b.r * 0.75f) * new Vec2(1f, 0.6f)).Round();
                    b.flips[j] = rng.Chance(0.5f);
                }
                fog.Add(b);
            }
        }

        /// Lay the ground once everything that shapes it is known.
        void PaintTiles()
        {
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                {
                    var t = new Vec2i(x, y);
                    int h = Mth.CellHash(x, y);
                    floors.TryGetValue(t, out var fl);
                    switch (fl)
                    {
                        case "house": SetGround(x, y, biome.house + "_" + (h % 3)); break;
                        case "cave": SetGround(x, y, biome.cave + "_" + (h % 3)); break;
                        case "arena": SetGround(x, y, biome.arena + "_" + (h % 3)); break;
                        case "court": SetGround(x, y, biome.house + "_" + (h % 3)); break;
                        default: SetGround(x, y, GroundVariant(biome.ground, x, y)); break;
                    }
                    if (road.Contains(t))
                    {
                        int m = MaskOf((a, b) => road.Contains(new Vec2i(a, b)), x, y);
                        SetOver(x, y, m == 15 ? biome.roadFill + "_" + (Mth.CellHash(x, y, 3) % 4) : biome.road + "_" + m);
                    }
                }
        }

        int Coins(int n) => Mth.RoundToInt(n * Diff.money);

        // ------------------------------------------------------------ runtime

        public override void Step(float dt)
        {
            base.Step(dt);
            if (player == null) return;
            if (run != null) run.time += dt;
            if (boss != null && !boss.removed && (boss.active || boss.dying) && !player.dead) cameraLeanWant = boss.CameraLean(player);
            if (arenaState == "fight" && !player.dead) KeepInArena();
            StepBiome(dt);
            mods.Step(dt);
            events.Step(dt);
            sanctum?.Step(dt);
            if (arenaState == "idle" && boss != null && !player.dead)
            {
                var t = TileOf(player.pos);
                if (t.x > AX0 + 1 && t.x < AX1 - 1 && t.y > AY0 + 1 && t.y < AY1 - 2) StartBoss();
            }
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                var f = fires[i];
                f.t -= dt;
                if (f.t <= 0f) fires.RemoveAt(i);
                else if (!player.dead && f.pos.DistanceTo(player.pos) < 12f)
                    player.TakeDamage(16f * dt, new HitInfo { dot = true });
            }
            foreach (var f in fog)
            {
                f.pos += f.vel * dt;
                if (f.pos.x < 50 || f.pos.x > W * T - 50) f.vel.x = -f.vel.x;
                if (f.pos.y < 250 || f.pos.y > H * T - 150) f.vel.y = -f.vel.y;
            }
        }

        /// The fenced field in world units, a little inside the fence.
        public RectF ArenaBox => new RectF((Arena.x0 + 1) * T + 4, (Arena.y0 + 1) * T + 4, (Arena.x1 - Arena.x0 - 1) * T - 8, (Arena.y1 - Arena.y0 - 1) * T - 8);

        /// The fence is thin. Something solid arriving on top of the player,
        /// a hard shove or a press of bodies can squeeze them through it,
        /// and then the fight cannot be finished. This runs after everything
        /// has moved and puts a player who is outside back just inside.
        void KeepInArena()
        {
            var b = ArenaBox;
            // how far feet can legitimately go on each side (the fence is not the same thickness all round)
            float x0 = b.x - 4.5f, x1 = b.Right + 4.5f, y0 = b.y + 0.5f, y1 = b.Bottom + 9.5f;
            Vec2 p = player.pos;
            if (p.x >= x0 - 2f && p.x <= x1 + 2f && p.y >= y0 - 2f && p.y <= y1 + 2f) return;
            player.Teleport(new Vec2(Mth.Clamp(p.x, x0 + 2f, x1 - 2f), Mth.Clamp(p.y, y0 + 2f, y1 - 2f)));
        }

        void StartBoss()
        {
            arenaState = "fight";
            for (int x = 54; x <= 56; x++) entranceProps.Add(AddProp("regionfence", new Vec2i(x, AY1)));
            boss.Activate();
            g.BossStarted(boss);
            g.Hud.BossIntro(boss.def);
            if (!string.IsNullOrEmpty(boss.def.intro)) g.Toast(boss.def.intro);
        }

        public void OnSiloBroken(Vec2 pos)
        {
            bullets.SparkAt(pos, Rgba.Hex("e4cd79"), 40);
            if (boss is HarrowBoss harrow && !boss.removed && boss.active && boss.pos.DistanceTo(pos) < 110f) harrow.Bog(5f);
            else if (boss is HarrowBoss) g.Toast("Grain spills everywhere, but Old Harrow was too far away.");
        }

        public void AddFurrow(Vec2 pos)
        {
            furrows.Add(pos);
            furrowDecor.Add(AddDecor("furrow", pos, (int)pos.x % 2 == 0, true));
            if (furrows.Count > 400)
            {
                furrows.RemoveAt(0);
                RemoveDecor(furrowDecor[0]);
                furrowDecor.RemoveAt(0);
            }
        }

        public void AddFire(Vec2 pos)
        {
            foreach (var f in furrows)
                if (f.DistanceSqTo(pos) < 14f * 14f) return;
            fires.Add(new Flame { pos = pos.Round(), t = 6f, phase = g.Rnd.Float() * 4f });
        }

        // ------------------------------------------------------------ the boss falls

        /// Everything that follows a boss's death, in order. This runs once,
        /// after the step in which the killing blow landed (MapBase.Defer),
        /// so nothing here can disturb the loop that delivered that blow.
        /// Each stage is guarded: if one of them fails it is reported and
        /// the stages after it still run, so a problem with (say) a loot
        /// table can never leave the floor uncompleted or the exit unbuilt.
        public void OnBossDefeated(BossBase b)
        {
            if (arenaState == "done") return;          // a boss dies once
            arenaState = "done";
            Vec2 at = b.pos;
            var summary = new List<string>();

            g.Guard("clear the arena", () =>
            {
                foreach (var p in entranceProps)
                    if (!p.removed) p.Remove();
                entranceProps.Clear();
                foreach (var e in entities)
                    if (!e.removed && e.group == "boss_add") e.Remove();
                fires.Clear();
                bullets.ClearEnemyShots();
                zones.Clear("boss");
            });
            g.Guard("the boss's remains", () =>
            {
                b.OnDefeated();
                b.Remove();
            });
            boss = null;
            g.BossEnded();

            g.Guard("boss rewards", () => g.Rewards.BossDefeated(this, b, at, summary));
            g.Guard("record the floor", () => g.FloorCompleted(this, b));
            g.Guard("the exit", () =>
            {
                if (SpawnExitDoor()) summary.Add(run.floor >= g.Data.FloorCount ? "The way home has opened somewhere on this floor." : "The way on has opened somewhere on this floor. Follow the Exit marker.");
            });
            g.Guard("celebrate", () =>
            {
                if (player != null && !player.dead) player.DoAct("celebrate", 1.5f);
            });
            g.Guard("save", () => g.SaveGame());
            g.Guard("tell the player", () =>
            {
                string text = b.def.name.ToUpperInvariant() + " IS DOWN";
                if (!string.IsNullOrEmpty(b.def.defeat)) text += "\n\n" + b.def.defeat;
                if (summary.Count > 0) text += "\n\n" + string.Join("\n", summary);
                g.Message(text);
            });
        }

        // ------------------------------------------------------------ the exit

        /// Which tiles a person can stand on: inside the playable area and
        /// clear of everything solid.
        public bool Standable(Vec2i t)
        {
            if (t.x < 2 || t.y < 2 || t.x >= W - 2 || t.y >= H - 2) return false;
            return !physics.Blocked(TileCenter(t), 6.5f, Collider.Solid);
        }

        /// Every tile that can be walked to from `from`, by flood fill.
        public HashSet<Vec2i> Reachable(Vec2i from)
        {
            var seen = new HashSet<Vec2i>();
            if (!Standable(from))
            {
                // the player may be squeezed against something: start from the nearest clear tile
                bool found = false;
                for (int r = 1; r <= 3 && !found; r++)
                    for (int dx = -r; dx <= r && !found; dx++)
                        for (int dy = -r; dy <= r && !found; dy++)
                        {
                            var t = new Vec2i(from.x + dx, from.y + dy);
                            if (Standable(t)) { from = t; found = true; }
                        }
                if (!found) return seen;
            }
            var queue = new Queue<Vec2i>();
            queue.Enqueue(from);
            seen.Add(from);
            while (queue.Count > 0)
            {
                var t = queue.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    var n = new Vec2i(t.x + (k == 0 ? 1 : k == 1 ? -1 : 0), t.y + (k == 2 ? 1 : k == 3 ? -1 : 0));
                    if (seen.Contains(n) || !Standable(n)) continue;
                    seen.Add(n);
                    queue.Enqueue(n);
                }
            }
            return seen;
        }

        /// True when a door could stand on this tile: reachable, with room
        /// around it, outside the boss's field, away from the gate and not
        /// on top of the player.
        public bool ValidDoorTile(Vec2i t, HashSet<Vec2i> reachable, Vec2i playerTile, int minFromPlayer)
        {
            if (!reachable.Contains(t)) return false;
            if (Arena.Contains(t, 3)) return false;
            if (t.x < 4 || t.y < 4 || t.x >= W - 4 || t.y >= H - 4) return false;
            if (Math.Abs(t.x - playerTile.x) + Math.Abs(t.y - playerTile.y) < minFromPlayer) return false;
            if (Math.Abs(t.x - GateTile.x) + Math.Abs(t.y - GateTile.y) < 8) return false;
            // open ground all round, so it is never wedged between trees
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (!reachable.Contains(new Vec2i(t.x + dx, t.y + dy))) return false;
            return true;
        }

        /// Put the exit somewhere random that the player can walk to. There
        /// is only ever one: calling this again does nothing.
        public bool SpawnExitDoor()
        {
            if (exitDoor != null && !exitDoor.removed) return false;
            var from = player != null ? TileOf(player.pos) : GateTile;
            var reach = Reachable(from);
            var pick = new Vec2i(-1, -1);
            // prefer a good walk away; settle for nearer if the floor is cramped
            foreach (int minDist in new[] { 26, 16, 8, 3 })
            {
                var options = new List<Vec2i>();
                foreach (var t in reach)
                    if (ValidDoorTile(t, reach, from, minDist)) options.Add(t);
                if (options.Count == 0) continue;
                // sets have no fixed order, so sort before choosing: the same seed gives the same door
                options.Sort((a, c) => a.y != c.y ? a.y.CompareTo(c.y) : a.x.CompareTo(c.x));
                pick = options[rng.Int(options.Count)];
                break;
            }
            if (pick.x < 0)
            {
                // nowhere qualifies (it should not happen): the road by the gate is always clear
                pick = new Vec2i(GateTile.x, GateTile.y - 6);
            }
            exitDoor = AddPropAt("exit_door", TileCenter(pick));
            run.doorOpen = true;
            run.doorTile = pick;
            g.Sfx("gate", 1.3f);
            return true;
        }

        public override void PlaceAnchor(Player pl)
        {
            if (arenaState == "fight")
            {
                g.Toast("The anchor will not hold while " + (boss != null ? boss.def.name : "the boss") + " is awake.");
                return;
            }
            if (pl.S.anchors <= 0)
            {
                g.Toast("No anchor stakes left. Craft more at the workbench.");
                return;
            }
            pl.S.anchors--;
            Vec2 pos = (pl.pos + new Vec2(0, 3)).Round();
            anchors.Add(AddPropAt("anchor", pos));
            run.anchors.Add(new Vec2i((int)pos.x, (int)pos.y));
            int n = g.BankSatchel();
            g.Sfx("gate");
            g.Toast("Anchor placed. Satchel banked (" + n + " items). Use it to return home.");
            g.RequestSave();
        }

        public override float SlowFactor(Vec2 pos)
        {
            float s = Math.Min(base.SlowFactor(pos), mods.SlowFactor);
            foreach (var f in furrows)
                if (f.DistanceSqTo(pos) < 11f * 11f) return Math.Min(s, 0.6f);
            return s;
        }

        public override bool InFog(Vec2 pos)
        {
            foreach (var f in fog)
                if (f.pos.DistanceSqTo(pos) < f.r * f.r) return true;
            return false;
        }

        public override List<Marker> Markers()
        {
            var m = new List<Marker> { new Marker { name = "Gate", pos = TileCenter(GateTile), color = Rgba.Hex("69d4b6") } };
            if (arenaState == "idle" && boss != null) m.Add(new Marker { name = boss.def.name, pos = boss.pos, color = Rgba.Hex("d37853") });
            if (exitDoor != null && !exitDoor.removed) m.Add(new Marker { name = "Exit", pos = exitDoor.pos, color = Rgba.Hex("f4b14b") });
            events.AddMarkers(m);
            sanctum?.AddMarkers(m);
            foreach (var e in entities)
                if (e is Enemy mb && mb.IsMiniBoss && !mb.removed) m.Add(new Marker { name = mb.Title, pos = mb.pos, color = Rgba.Hex("f2643a") });
            foreach (var a in anchors)
                if (!a.removed) m.Add(new Marker { name = "Anchor", pos = a.pos, color = Rgba.Hex("f7d16d") });
            return m;
        }

        public override void Draw(Frame f)
        {
            base.Draw(f);
            var r = f.world;
            foreach (var fl in fires)
            {
                r.layer = Layers.Sorted;
                r.key = fl.pos.y;
                int fr = (int)(g.Clock * 10f + fl.phase) % 4;
                r.Sprite(art.Fire, fr * 32, 0, 32, 32, fl.pos.x, fl.pos.y, 16, 28);
            }
            r.layer = Layers.Fog;
            r.key = 0;
            foreach (var b in fog)
            {
                Vec2 p = b.pos.Round();
                if (p.x < camera.x - 200 || p.x > camera.x + f.viewW + 200 || p.y < camera.y - 160 || p.y > camera.y + f.viewH + 160) continue;
                for (int j = 0; j < b.puffs.Length; j++)
                {
                    if (Wb) r.Sprite(art.Fog, 0, 0, 96, 64, p.x + b.puffs[j].x, p.y + b.puffs[j].y, 48, 32, b.flips[j]);
                    else r.Sprite(art.Fog, 0, 0, 96, 64, p.x + b.puffs[j].x, p.y + b.puffs[j].y, 48, 32, b.flips[j], biome.fogColor);
                }
            }
            DrawBiome(f);
        }
    }
}
