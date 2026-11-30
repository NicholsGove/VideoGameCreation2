// The Northern Forest: out of Farrowgate's north gate, a short walk on a
// winding trail under tall pines, oaks and birches, over a stream, to the
// Golden Gates of the Grand Capital at its far end.
//
// It is a real stretch of country, not a corridor: deer and rabbits that
// keep their distance, birds overhead, ferns and mushrooms, light through
// the canopy by day and fireflies by night, things to forage each day, a
// glade off the trail that the trail does not show you, and a small cave.
//
// It is calm until Farrowgate asks for it to be cleared (the Town Hall's
// "Clear the Northern Forest" project, Game/Development.cs): from then until
// ten are slain, hogs and rooks come down the trail after dusk. Cleared, a
// warden keeps the trail and two more forage spots grow by it.
//
// The gates stand in a wall of white marble that runs the width of the
// forest. They stay shut until the gatekeeper's request, Prove Your Worth,
// is done; then they swing open where the player can see them, and stay
// open for good (the flag "capital_access").
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Forest : OpenMap, INpcHost
    {
        public const int W = 48, H = 64;
        public const int WallRow = 13;                 // the marble wall stands on this row's top edge
        public const string AccessFlag = "capital_access";
        public static readonly int GapX = PathX(H - 1);
        static readonly EdgeGap SouthGap = new EdgeGap('S', GapX, GapX + 1);

        /// The trail's left column on a row (it is two tiles wide).
        public static int PathX(int y) => 23 + (int)Math.Round(3.0 * Math.Sin(y / 6.5));
        /// The stream's row in a column.
        public static int StreamY(int x) => 42 + (int)Math.Round(1.6 * Math.Sin(x / 5.0));

        public Vec2 gateAt;
        public GoldenGate gate;
        public Npc gatekeeper;
        public readonly List<Traveller> guards = new List<Traveller>();
        public readonly List<ForestChest> chests = new List<ForestChest>();
        public readonly List<ForageSpot> forage = new List<ForageSpot>();
        public readonly List<Critter> critters = new List<Critter>();
        readonly HashSet<Vec2i> crossing = new HashSet<Vec2i>();
        readonly List<Vec2> glows = new List<Vec2>(), fires = new List<Vec2>(), royalLamps = new List<Vec2>(), shafts = new List<Vec2>();
        PathGrid paths;
        public PathGrid Paths => paths ?? (paths = new PathGrid(this));

        public Forest(Game g) : base(g)
        {
            baseTint = new Rgba(0.86f, 0.95f, 0.86f);
            BaseSetup(W, H, 1, SouthGap);
            ExitThrough(SouthGap, "town", "north_gate", "Farrowgate");
            gateAt = new Vec2(24 * T, WallRow * T);
            Layout();
            PaintSurfaces();
            SolidWater(t => crossing.Contains(t));
            Gates();
            Grounds();
            Trees();
            Secrets();
            Life();
            SpawnPlayer(g.ArriveAt == "capital" ? gateAt + new Vec2(0, 34) : TileCenter(GapX, H - 3) + new Vec2(8, 0));
        }

        // ------------------------------------------------------------ the land

        void Layout()
        {
            // the stream first, so the trail can cross it on a bridge
            for (int x = 1; x < W - 1; x++) Surface(x, StreamY(x), x, StreamY(x), "water");
            int prev = PathX(H - 1);
            for (int y = H - 1; y >= WallRow + 9; y--)
            {
                int px = PathX(y);
                for (int x = Math.Min(px, prev); x <= Math.Max(px, prev) + 1; x++)
                {
                    if (Is(x, y, "water")) { crossing.Add(new Vec2i(x, y)); continue; }
                    Surface(x, y, x, y, "path");
                }
                prev = px;
            }
            // the grand road and the court before the gates, in white marble
            Surface(22, WallRow + 6, 25, WallRow + 9, "marble");
            Surface(14, WallRow, 33, WallRow + 6, "marble");
            Keep(12, WallRow, 35, WallRow + 9);
            // beyond the wall, the first of the capital: white stone as far as can be seen
            Surface(1, 1, W - 2, WallRow - 1, "marble");
            // the trail's margins stay clear of trees
            for (int y = WallRow + 9; y < H; y++) Keep(PathX(y) - 2, y, PathX(y) + 3, y);
            foreach (var c in crossing) Keep(c.x - 1, c.y - 1, c.x + 1, c.y + 1);
        }

        void Gates()
        {
            float wallY = WallRow * T;
            // the marble wall the width of the forest, a tower either side of the gate and at each end
            for (float x = 16; x < W * T; x += 32)
                if (Math.Abs(x - gateAt.x) > 84) AddDecor("marble_wall", new Vec2(x, wallY));
            foreach (float x in new[] { gateAt.x - 82, gateAt.x + 82, 2.5f * T, (W - 2.5f) * T })
                AddDecor("marble_tower", new Vec2(x, wallY + 1));
            physics.AddStatic(Collider.Rect((gateAt.x - 42) * 0.5f, wallY * 0.5f - 8, gateAt.x - 42, wallY + 16, Collider.World, null));
            float rx = gateAt.x + 42;
            physics.AddStatic(Collider.Rect((rx + W * T) * 0.5f, wallY * 0.5f - 8, W * T - rx, wallY + 16, Collider.World, null));
            gate = AddNow(new GoldenGate { pos = gateAt, onOpened = OpenTheWay });
            if (g.Flag(AccessFlag)) OpenTheWay();
            // the capital's own towers rising behind the wall, and its banners
            foreach (float x in new[] { 6f, 13f, 35f, 42f })
                AddDecor("marble_tower", new Vec2(x * T, (WallRow - 3) * T));
            foreach (float x in new[] { 9.5f, 17f, 31f, 38.5f })
                AddDecor("royal_banner", new Vec2(x * T, (WallRow - 4) * T));
            // statues, braziers and banners either side of the gate, a garden court in front
            foreach (float s in new[] { -1f, 1f })
            {
                Solid("royal_statue", gateAt + new Vec2(s * 112, 26), 24f, 8f, -2f);
                Solid("brazier", gateAt + new Vec2(s * 50, 20), 10f, 5f, -1f);
                fires.Add(gateAt + new Vec2(s * 50, 4));
                AddDecor("royal_banner", gateAt + new Vec2(s * 150, 6));
                Solid("topiary", gateAt + new Vec2(s * 80, 20), 12f, 6f, -2f);
                foreach (float y in new[] { 4.6f, 6.6f })
                    Solid("hedge_box", new Vec2(gateAt.x + s * 120, (WallRow + y) * T), 30f, 8f, -2f);
            }
            foreach (float y in new[] { 7.5f, 9.5f })
                foreach (float x in new[] { 21.3f, 26.7f })
                {
                    var at = new Vec2(x * T, (WallRow + y) * T);
                    AddNow(new StreetLamp { pos = at, sprite = "royal_lamp" });
                    royalLamps.Add(at + new Vec2(0, -36));
                }
            Sign("signpost", new Vec2(27.5f * T, (WallRow + 9.6f) * T), "The Golden Gates of the Grand Capital. Entry by leave of the Crown.");
        }

        void Grounds()
        {
            Sign("signpost", TileCenter(GapX + 3, H - 4), "The Northern Forest. The trail runs north to the Golden Gates. Farrowgate is behind you.");
            // the bridge over the stream where the trail crosses
            if (crossing.Count > 0)
            {
                float sx = 0, sy = 0;
                foreach (var c in crossing) { sx += c.x; sy += c.y; }
                var mid = TileCenter((int)Math.Round(sx / crossing.Count), (int)Math.Round(sy / crossing.Count));
                AddDecor("bridge", mid + new Vec2(0, 8), false, true);
            }
        }

        static readonly string[] TreeKinds = { "pine", "pine", "pine", "great_oak", "great_oak", "birch", "birch", "htree_0", "htree_1" };

        void Trees()
        {
            for (int x = 1; x < W - 1; x++)
                for (int y = 1; y < H - 1; y++)
                {
                    var t = new Vec2i(x, y);
                    if (kept.Contains(t) || surface.ContainsKey(t)) continue;
                    if (y <= WallRow + 1 && (x < 3 || x > W - 4 || y < WallRow)) continue;     // behind the wall: nothing
                    int h = Mth.CellHash(x, y, 21) % 1000;
                    var at = TileCenter(t) + new Vec2(Mth.CellHash(x, y, 3) % 9 - 4, Mth.CellHash(x, y, 5) % 7 - 3);
                    bool roomForTree = !SurfaceAbove(x, y, 3);
                    if (h < 150 && roomForTree)
                    {
                        string s = TreeKinds[Mth.CellHash(x, y, 7) % TreeKinds.Length];
                        AddPropAt("landmark", at, new PropData { skin = s, fw = s == "great_oak" ? 14f : 9f, fh = 6f, fy = -2f });
                    }
                    else if (h < 230) AddDecor("fern", at, h % 2 == 0);
                    else if (h < 250) AddDecor("mushroom_red", at, h % 2 == 0);
                    else if (h < 258) { AddDecor("mushroom_glow", at); glows.Add(at + new Vec2(0, -4)); }
                    else if (h < 290) AddDecor("flower_" + (h % 3), at, false, true);
                    else if (h < 302) Solid("berry_bush", at, 16f, 6f, -2f);
                    else if (h < 309) Solid("stump", at, 12f, 6f, -2f);
                    else if (h < 315) Solid("mossy_rock", at, 20f, 8f, -2f);
                    else if (h < 319) Solid("fallen_log", at, 38f, 8f, -3f);
                    else continue;
                    kept.Add(t);
                }
            // pools of light where the canopy opens
            foreach (var t in new[] { new Vec2i(PathX(56) + 1, 56), new Vec2i(PathX(48) + 1, 48), new Vec2i(PathX(34) + 1, 34), new Vec2i(PathX(26) + 1, 26), new Vec2i(6, 32) })
                shafts.Add(TileCenter(t));
        }

        /// A glade the trail does not show (west, through a gap in the trees), and a small cave (east).
        void Secrets()
        {
            // the hidden glade, reached between the trees at row 34
            for (int x = 3; x < PathX(34); x++) Keep(x, 34, x, 35);
            Keep(3, 29, 9, 36);
            chests.Add(AddNow(new ForestChest("forest_glade", new Dictionary<string, int> { { "tallies", 120 }, { "glowcap", 3 }, { "rootglass", 1 } }) { pos = TileCenter(5, 31) }));
            forage.Add(AddNow(new ForageSpot("glade_glowcaps", "mushroom_glow", "glowcap", 2) { pos = TileCenter(8, 30) }));
            AddDecor("mossy_rock", TileCenter(3, 30));
            // the cave, east of the trail below the stream
            for (int x = PathX(52) + 2; x <= 40; x++) Keep(x, 52, x, 53);
            Keep(37, 48, 45, 54);
            Solid("cave_mouth", TileCenter(41, 51) + new Vec2(0, 6), 44f, 10f, -4f);
            chests.Add(AddNow(new ForestChest("forest_cave", new Dictionary<string, int> { { "tallies", 80 }, { "rare_metal", 2 }, { "resin", 3 } }) { pos = TileCenter(41, 52) + new Vec2(0, 6) }));
            AddDecor("mushroom_glow", TileCenter(38, 50));
            glows.Add(TileCenter(38, 50));
            // things to forage along the way, each picked once a day
            forage.Add(AddNow(new ForageSpot("trail_herbs_south", "berry_bush", "herb", 2) { pos = TileCenter(PathX(58) + 3, 58) }));
            forage.Add(AddNow(new ForageSpot("trail_herbs_north", "berry_bush", "herb", 2) { pos = TileCenter(PathX(30) - 2, 30) }));
            forage.Add(AddNow(new ForageSpot("stream_glowcaps", "mushroom_glow", "glowcap", 1) { pos = TileCenter(PathX(StreamY(PathX(44))) + 4, StreamY(PathX(44)) + 2) }));
            forage.Add(AddNow(new ForageSpot("old_stump_resin", "stump", "resin", 2) { pos = TileCenter(PathX(38) + 4, 38) }));
            if (Development.Done(g, "forest"))
            {
                // with the beasts gone, the wardens keep a herb patch and a glowcap ring by the trail
                forage.Add(AddNow(new ForageSpot("warden_herbs", "berry_bush", "herb", 3) { pos = TileCenter(PathX(50) - 3, 50) }));
                forage.Add(AddNow(new ForageSpot("warden_glowcaps", "mushroom_glow", "glowcap", 2) { pos = TileCenter(PathX(24) + 4, 24) }));
            }
            foreach (var f in forage) Keep(TileOf(f.pos).x, TileOf(f.pos).y, TileOf(f.pos).x, TileOf(f.pos).y);
        }

        // ------------------------------------------------------------ who is here

        void Life()
        {
            // the gate guard: two posted before the gates in the Crown's plate, one walking the wall
            var plate = new Dictionary<string, string> { { "helmet", "muster_captain_helm" }, { "chest", "muster_captain_chest" }, { "gloves", "muster_captain_gloves" }, { "pants", "muster_captain_legs" }, { "boots", "muster_captain_boots" } };
            var guardLook = new Look { gender = 0, build = 2, skin = 2, hair = 1, hairColor = 1, top = 6, topColor = 7, pants = 4, pantsColor = 6 };
            string[][] lines =
            {
                new[] { "Stand back from the gates, please.", "The gatekeeper speaks for the Crown. Speak to him." },
                new[] { "No entry without leave.", "Fine morning for it. Still no entry." },
                new[] { "Wall's sound. Wall's always sound.", "Twelve hundred paces end to end. I've counted." },
            };
            for (int i = 0; i < 2; i++)
            {
                var look = guardLook.Clone();
                look.skin = i == 0 ? 2 : 5;
                var gd = AddNow(new Traveller(g, "Gate guard", look, new List<Vec2> { gateAt + new Vec2(i == 0 ? -26 : 26, 30) }, lines[i], 0f));
                gd.Armor = plate;
                guards.Add(gd);
            }
            var patrol = AddNow(new Traveller(g, "Wall guard", guardLook, new List<Vec2> { TileCenter(4, WallRow + 2), TileCenter(13, WallRow + 2), TileCenter(34, WallRow + 2), TileCenter(W - 5, WallRow + 2) }, lines[2], 22f));
            patrol.Armor = plate;
            guards.Add(patrol);
            // the gatekeeper is one of the world's people, with his own request
            if (g.Data.npcs.ContainsKey("varric")) gatekeeper = AddNow(new Npc("varric", this));
            // people on the trail
            var trail = new List<Vec2>();
            for (int y = H - 3; y >= WallRow + 10; y -= 4) trail.Add(TileCenter(PathX(y), y) + new Vec2(8, 0));
            AddNow(new Traveller(g, "Pilgrim", new Look { gender = 1, build = 1, skin = 1, hair = 4, hairColor = 7, top = 3, topColor = 0, pants = 2, pantsColor = 9, hat = 1 }, trail,
                new[] { "I walk to the gates every spring. They've never opened for me. I like the walk anyway.", "Listen. Hear the woodpecker? Third tree on the left." }, 18f));
            var back = new List<Vec2>(trail);
            back.Reverse();
            AddNow(new Traveller(g, "Courier", new Look { gender = 0, build = 0, skin = 6, hair = 3, hairColor = 0, top = 2, topColor = 3, pants = 1, pantsColor = 7, back = 0 }, back,
                new[] { "Letters for the capital. They let couriers through the side door. Not you, sorry.", "Mind the stream. The bridge is the only dry way across." }, 30f));
            // the wildlife
            foreach (var (kind, t) in new[] { ("deer", new Vec2i(10, 50)), ("deer", new Vec2i(36, 30)), ("deer", new Vec2i(40, 58)),
                                               ("rabbit", new Vec2i(PathX(54) - 4, 54)), ("rabbit", new Vec2i(PathX(46) + 6, 46)), ("rabbit", new Vec2i(15, 27)), ("rabbit", new Vec2i(33, 38)) })
                critters.Add(AddNow(new Critter(kind) { pos = TileCenter(Paths.Nearest(t)), home = TileCenter(Paths.Nearest(t)) }));
            for (int i = 0; i < 3; i++) critters.Add(AddNow(new Critter("bird") { pos = new Vec2(-40 - i * 300, (20 + i * 14) * T), home = new Vec2(0, (20 + i * 14) * T) }));
            // once the town has had the forest cleared, a warden keeps the trail
            if (Development.Done(g, "forest"))
            {
                var warden = new Look { gender = 1, build = 1, skin = 4, hair = 2, hairColor = 3, top = 4, topColor = 3, pants = 4, pantsColor = 2, hat = 1, back = 0 };
                AddNow(new Traveller(g, "Forest warden", warden, new List<Vec2> { TileCenter(PathX(56) + 3, 56), TileCenter(PathX(36) - 3, 36) },
                    new[] { "Not a hog or a rook left between here and the gates. Farrowgate paid for that, and you did the work.", "We keep the herbs by the trail now. Help yourself; the town says you've earned it." }, 16f));
                Sign("signpost", TileCenter(PathX(58) - 2, 58), "The Wardens' Way. Kept clear of beasts by Farrowgate's wardens.");
            }
        }

        // ------------------------------------------------------------ the beasts (while the town wants the forest cleared)

        public const string BeastGroup = "forest_beast";
        public const int BeastsAtOnce = 3;
        static readonly string[] BeastKinds = { "burrow_hog", "crow_flock", "burrow_hog", "husk_shambler" };
        float beastWait = 2f;
        int beastCount;

        /// Night in the forest: from dusk until a little before dawn.
        public bool BeastHours => g.Hour() >= 19f || g.Hour() < 5f;

        void Beasts(float dt)
        {
            bool abroad = Development.BeastsAbroad(g) && BeastHours;
            if (!abroad)
            {
                // by day (or once the forest is cleared) they slink off into the trees
                foreach (var e in Group(BeastGroup)) e.Remove();
                return;
            }
            if (player == null || player.dead || g.Busy || g.Panel != null) return;
            beastWait -= dt;
            if (beastWait > 0f || CountGroup(BeastGroup) >= BeastsAtOnce) return;
            beastWait = 10f;
            // somewhere among the trees south of the wall, well away from the player
            for (int k = 0; k < 30; k++)
            {
                var t = Paths.Nearest(new Vec2i(g.Rnd.RangeInt(3, W - 3), g.Rnd.RangeInt(WallRow + 12, H - 4)));
                var at = TileCenter(t);
                if (at.DistanceTo(player.pos) < 150f || physics.Blocked(at, 7f, Collider.Solid)) continue;
                var e = SpawnEnemy(BeastKinds[beastCount++ % BeastKinds.Length], at, false, false, false);
                e.group = BeastGroup;
                return;
            }
        }

        /// Through the open gates: walking into the arch is walking into the Grand Capital.
        void OpenTheWay()
        {
            foreach (var x in exits) if (x.kind == "capital") return;
            exits.Add(new MapExit { area = new RectF(gateAt.x - 28, gateAt.y - 44, 56, 30), kind = "capital", arrive = "gate", label = "The Grand Capital" });
        }

        public NpcPlace Place(Npc n, string spot, string activity) =>
            new NpcPlace { here = true, at = gateAt + new Vec2(62, 34) };

        public float Lead(string fromSpot, string toSpot) => 0f;

        // ------------------------------------------------------------ the gates

        public override void Step(float dt)
        {
            base.Step(dt);
            Beasts(dt);
            // the first time the player comes up to the gates, the gatekeeper stops them
            if (player != null && gatekeeper != null && player.pos.y < (WallRow + 6) * T && !g.Flag("gate_hailed") && !g.Busy && g.Panel == null)
            {
                g.SetFlag("gate_hailed");
                g.OpenDialogue(gatekeeper);
            }
            if (gate != null && gate.Opening) cameraLeanWant = (gateAt + new Vec2(0, -30) - player.pos) * 0.5f;
            else if (player != null && player.pos.y < (WallRow + 12) * T)
            {
                // coming up to the gates, the view lifts to take them in
                float k = Mth.Clamp(((WallRow + 12) * T - player.pos.y) / (6f * T), 0f, 1f);
                cameraLeanWant = new Vec2(0, -64f * k);
            }
        }

        public override void OnFlag(string flag)
        {
            base.OnFlag(flag);
            if (flag == AccessFlag && gate != null) gate.BeginOpen();
        }

        public override void OnNewDay()
        {
            base.OnNewDay();
            if (gatekeeper != null) gatekeeper.Snap();
        }

        public override void Draw(Frame f)
        {
            base.Draw(f);
            float dark = Darkness();
            foreach (var s in shafts) f.Light(s, Rgba.Hex("fff1c2"), 46f, 0.32f * (1f - dark));
            foreach (var p in glows) f.Light(p, Rgba.Hex("8fe0f0"), 22f, 0.55f * dark);
            foreach (var p in fires) f.Light(p, Rgba.Hex("f4a24b"), 64f, 0.45f + 0.5f * dark + 0.05f * MathF.Sin(g.Clock * 11f + p.x));
            foreach (var p in royalLamps) f.Light(p, Rgba.Hex("a8e6ff"), 54f, 0.8f * dark);
            if (dark > 0.2f)
            {
                // fireflies drifting over the trail
                for (int i = 0; i < 26; i++)
                {
                    float ph = i * 1.7f;
                    var c = TileCenter(PathX(WallRow + 10 + i * 2) + (i % 2 == 0 ? -3 : 4), WallRow + 10 + i * 2);
                    var p = c + new Vec2(MathF.Sin(g.Clock * 0.6f + ph) * 22f, MathF.Cos(g.Clock * 0.45f + ph * 1.3f) * 14f);
                    float blink = 0.5f + 0.5f * MathF.Sin(g.Clock * 2.3f + ph * 3f);
                    f.Light(p, Rgba.Hex("e8ff8a"), 10f, dark * blink * 0.9f);
                }
            }
        }
    }

    /// The Golden Gates: shut, swinging open (the player sees it happen), or open,
    /// and then the way into the Grand Capital. The capital's side of them always stands open.
    public sealed class GoldenGate : Entity
    {
        float t = -1f;
        public bool solid = true, alwaysOpen;
        public bool Opening => t >= 0f && t < OpenTime;
        public bool IsOpen => (alwaysOpen || g.Flag(Forest.AccessFlag)) && !Opening;
        public Action onOpened;
        public const float OpenTime = 3f;

        public GoldenGate() { steps = true; }
        public override float DrawExtent => 140f;

        public override void Start()
        {
            // shut, the leaves fill the arch
            if (!solid || IsOpen) return;
            body = Collider.Rect(pos.x, pos.y - 8f, 84f, 16f, Collider.World, this);
            map.physics.AddStatic(body);
        }

        void Unbar()
        {
            if (body != null) { map.physics.RemoveStatic(body); body = null; }
            onOpened?.Invoke();
        }

        public void BeginOpen()
        {
            if (t >= 0f) return;
            t = 0f;
            g.Sfx("gate");
            g.Toast("The Golden Gates swing open.");
        }

        public override void Step(float dt)
        {
            if (t >= 0f && t < OpenTime)
            {
                t += dt;
                if (t >= OpenTime) { g.Sfx("levelup", 0.8f, -6f); Unbar(); }
            }
        }

        public int Frame()
        {
            if (t >= 0f) return Math.Min(3, (int)(t / OpenTime * 4f));
            return alwaysOpen || g.Flag(Forest.AccessFlag) ? 3 : 0;
        }

        public override void Draw(Frame f) { f.world.Prop("golden_gate", pos.x, pos.y, Frame()); }
    }

    /// A chest left in the woods: found once, its contents taken, then it stays open.
    public sealed class ForestChest : Entity
    {
        public readonly string key;
        readonly Dictionary<string, int> loot;

        public ForestChest(string key, Dictionary<string, int> loot)
        {
            this.key = key;
            this.loot = loot;
            interactable = true;
            interactRadius = 22f;
        }

        string Flag => "found_" + key;
        public bool Found => g.Flag(Flag);

        public override void Start()
        {
            body = Collider.Rect(pos.x, pos.y - 3, 16f, 6f, Collider.World, this);
            map.physics.AddStatic(body);
        }

        public override bool CanInteract() => !Found;
        public override string Prompt() => "Open the chest";

        public override void Interact(Player p)
        {
            if (Found) return;
            g.SetFlag(Flag);
            var got = new List<string>();
            foreach (var kv in loot)
            {
                g.P.AddItem(kv.Key, kv.Value);
                got.Add(kv.Value + " " + (kv.Key == "tallies" ? "tallies" : g.Data.NameOf(kv.Key)));
            }
            g.Sfx("coin");
            g.Toast("Hidden in the woods: " + string.Join(", ", got) + ".");
            g.RequestSave();
        }

        public override void Draw(Frame f) { f.world.Prop("forest_chest", pos.x, pos.y, Found ? 1 : 0); }
    }

    /// Something worth picking (herbs, glowcaps, resin): once a day, remembered in the save.
    public sealed class ForageSpot : Entity
    {
        public readonly string key, sprite, item;
        readonly int count;

        public ForageSpot(string key, string sprite, string item, int count)
        {
            this.key = key;
            this.sprite = sprite;
            this.item = item;
            this.count = count;
            interactable = true;
            interactRadius = 20f;
        }

        public bool Picked => g.W.town.forage.TryGetValue(key, out int d) && d == g.W.day;

        public override bool CanInteract() => !Picked;
        public override string Prompt() => "Gather " + g.Data.NameOf(item).ToLowerInvariant();

        public override void Interact(Player p)
        {
            if (Picked) return;
            g.W.town.forage[key] = g.W.day;
            g.P.AddItem(item, count);
            g.Sfx("pickup");
            g.Toast("Gathered " + count + " " + g.Data.NameOf(item).ToLowerInvariant() + ". More will grow by tomorrow.");
            g.RequestSave();
        }

        public override void Draw(Frame f)
        {
            // picked: what is left is drawn faded
            if (Picked) f.world.Prop(sprite, pos.x, pos.y, 0, false, new Rgba(0.6f, 0.6f, 0.6f, 0.7f));
            else f.world.Prop(sprite, pos.x, pos.y);
        }
    }

    /// The forest's animals. Deer and rabbits graze near their own spot and keep
    /// their distance from the player; birds cross the sky now and then.
    public sealed class Critter : Entity
    {
        public readonly string kind;
        public Vec2 home;
        Vec2 target;
        float wait, anim;
        bool flip;

        public Critter(string kind)
        {
            this.kind = kind;
            steps = true;
        }

        public override void Start() { target = pos; wait = (id % 7) * 0.6f; }

        public override void Step(float dt)
        {
            anim += dt;
            if (kind == "bird")
            {
                pos.x += 70f * dt;
                pos.y += MathF.Sin(anim * 1.3f + id) * 6f * dt;
                if (pos.x > map.width * MapBase.T + 60f) pos = new Vec2(-200f - (id % 5) * 160f, home.y + (id % 3) * 40f);
                return;
            }
            var pl = map.player;
            float speed = kind == "deer" ? 22f : 30f;
            if (pl != null && pl.pos.DistanceTo(pos) < 56f)
            {
                // too close: away, quickly
                var away = (pos - pl.pos).Normalized();
                target = pos + away * 40f;
                speed *= 3.2f;
                wait = 0f;
            }
            else if (pos.DistanceTo(target) < 2f)
            {
                wait -= dt;
                if (wait <= 0f)
                {
                    float a = (anim * 7.31f + id * 2.1f) % 6.283f;
                    target = home + new Vec2(MathF.Cos(a), MathF.Sin(a)) * (kind == "deer" ? 40f : 24f);
                    wait = 3f + (id % 4);
                }
                return;
            }
            var to = target - pos;
            float d = to.Length();
            var step = to / d * Math.Min(d, speed * dt);
            if (map.physics.Blocked(pos + step, 4f)) { target = pos; return; }
            pos += step;
            flip = to.x < 0f;
        }

        public override void Draw(Frame f)
        {
            if (kind == "bird")
            {
                f.world.layer = Layers.Fx;
                f.world.key = 0;
                f.world.Prop("bird", pos.x, pos.y, (int)(anim * 6f) % 2);
                return;
            }
            bool moving = map.player != null && pos.DistanceTo(target) >= 2f;
            int fr = kind == "deer" ? (moving ? 0 : (int)(anim * 0.5f) % 2) : (moving ? (int)(anim * 8f) % 2 : 0);
            f.world.Prop(kind, pos.x, pos.y, fr, flip);
        }
    }
}
