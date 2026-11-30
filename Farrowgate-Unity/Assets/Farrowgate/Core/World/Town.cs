// Farrowgate, the outer city. Walled, with its gatehouse on the south side
// where the Farrow Road comes in, two avenues crossing at the market square,
// and five districts round them:
//
//   Adventurers  north-west (toward the north wall and, one day, the forest)
//   Crafting     west          Commerce   the square and east of it
//   Agriculture  south-west    Residential east
//
// The town is laid out in tiles; each district keeps its building plots
// clear (Plots) for the buildings that stand on them.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Town : OpenMap, INpcHost
    {
        public const int W = 72, H = 58;
        public const int MidX = 35;                                  // the N-S avenue is columns 35 and 36
        public const int AvenueY = 27;                               // the E-W avenue is rows 27 and 28
        static readonly EdgeGap SouthGap = new EdgeGap('S', MidX, MidX + 1), NorthGap = new EdgeGap('N', MidX, MidX + 1);

        public sealed class Plot
        {
            public string district;
            public int x0, y0, x1, y1;          // tiles, inclusive
        }

        public static readonly string[] Districts = { "commerce", "crafting", "residential", "agri", "adventure" };
        public readonly List<Plot> plots = new List<Plot>();
        public Vec2 fountainAt, gateAt, northGateAt;

        public Town(Game g) : base(g)
        {
            BaseSetup(W, H, 2, SouthGap, NorthGap);
            ExitThrough(SouthGap, "road", "north", "The Farrow Road");
            ExitThrough(NorthGap, "forest", "south", "The Northern Forest");
            Layout();
            PaintSurfaces();
            Walls();
            Raise();
            Square();
            Streets();
            Gardens();
            Townsfolk();
            Pond();
            Pedlar();
            Residents();
            // in through the south gate, or out of a door onto its step
            var spawn = new Vec2((MidX + 1) * T, (H - 4) * T);
            if (g.ArriveAt.StartsWith("door:") && buildings.TryGetValue(g.ArriveAt.Substring(5), out var from)) spawn = from.DoorAt + new Vec2(0, 10);
            if (g.ArriveAt == "north_gate") spawn = new Vec2((MidX + 1) * T, 4 * T);
            SpawnPlayer(spawn);
        }

        // ------------------------------------------------------------ the people of the town

        /// Places out of doors that people's days take them to, in tiles. Each is
        /// moved to the nearest open ground when used, so scenery can't swallow one.
        public static readonly Dictionary<string, Vec2i[]> OutdoorSpots = new Dictionary<string, Vec2i[]>
        {
            { "square", new[] { new Vec2i(31, 26), new Vec2i(40, 26), new Vec2i(31, 31), new Vec2i(40, 31), new Vec2i(36, 25), new Vec2i(33, 29) } },
            { "market", new[] { new Vec2i(29, 24), new Vec2i(32, 24), new Vec2i(40, 24), new Vec2i(43, 24) } },
            { "fields", new[] { new Vec2i(6, 50), new Vec2i(9, 51), new Vec2i(17, 50), new Vec2i(20, 51) } },
            { "pond", new[] { new Vec2i(24, 49), new Vec2i(26, 47), new Vec2i(30, 47), new Vec2i(23, 51) } },
            { "yard", new[] { new Vec2i(18, 12), new Vec2i(22, 11), new Vec2i(14, 11) } },
            { "lanes", new[] { new Vec2i(57, 10), new Vec2i(57, 22), new Vec2i(50, 40), new Vec2i(62, 40), new Vec2i(50, 16), new Vec2i(65, 16), new Vec2i(57, 34) } },
        };

        public readonly List<Npc> people = new List<Npc>();
        readonly Dictionary<string, int> personIndex = new Dictionary<string, int>();
        PathGrid paths;
        public PathGrid Paths => paths ?? (paths = new PathGrid(this));

        /// Everyone who lives in Farrowgate, wherever their day has them now
        /// (indoors ones wait behind their door until it lets them out).
        void Residents()
        {
            var ids = new List<string>();
            foreach (var kv in g.Data.npcs) if (kv.Value.where == "town") ids.Add(kv.Key);
            ids.Sort(string.CompareOrdinal);
            for (int i = 0; i < ids.Count; i++) personIndex[ids[i]] = i;
            foreach (var id in ids) people.Add(AddNow(new Npc(id, this)));
        }

        /// The step in front of a building's door, where its people go in and come out.
        public Vec2 DoorStep(string key) => buildings.TryGetValue(key, out var b) ? b.DoorAt + new Vec2(0, 2) : gateAt + new Vec2(0, -40);

        public Vec2 SpotPoint(string spot, int i)
        {
            var pts = OutdoorSpots[spot];
            var t = Paths.Nearest(pts[((i % pts.Length) + pts.Length) % pts.Length]);
            return TileCenter(t);
        }

        /// The whole way between two spots is in the streets.
        public float Lead(string fromSpot, string toSpot) => 0f;

        /// Roughly where a spot is in town (a building's step, or the first point of a
        /// place out of doors), for working out walks from inside a room.
        public static Vec2 ApproxPoint(string spot)
        {
            foreach (var b in Buildings)
                if (b.id == spot)
                {
                    float w = (b.x1 - b.x0 + 1) * T;
                    return new Vec2((b.x0 + b.x1 + 1) * T * 0.5f + (b.door - 0.5f) * (w - 4f), (b.y1 + 1) * T + 6f);
                }
            if (OutdoorSpots.TryGetValue(spot, out var pts)) return new Vec2(pts[0].x * T + T / 2, pts[0].y * T + T / 2);
            return new Vec2((MidX + 1) * T, (H - 4) * T);
        }

        public NpcPlace Place(Npc n, string spot, string activity)
        {
            if (OutdoorSpots.ContainsKey(spot))
            {
                int i = personIndex.TryGetValue(n.npcId, out var k) ? k : 0;
                if (activity == "walk") i += n.wander;
                return new NpcPlace { here = true, at = SpotPoint(spot, i) };
            }
            return new NpcPlace { here = false, door = DoorStep(spot) };
        }

        /// The district a tile belongs to ("" for the avenues and the square).
        public static string DistrictAt(int x, int y)
        {
            if (y < 15 && x < 34) return "adventure";
            if (y >= 15 && y < 39 && x < 27) return "crafting";
            if (y >= 39 && x < 35) return "agri";
            if ((x >= 44 && x <= 56 && y >= 18 && y <= 37) || (x >= 28 && x <= 44 && y >= 12 && y <= 43)) return "commerce";
            if (x >= 44) return "residential";
            return "";
        }

        /// Every building in the outer city: where it stands, what its sign says.
        /// The art for each is drawn by Tools/artgen/packs/town.py (bld_<id>),
        /// sized to its plot.
        public static readonly (string district, string id, string title, string about, int x0, int y0, int x1, int y1, float door, bool chimney)[] Buildings =
        {
            ("adventure", "guild", "The Adventurers' Guild", "Contracts, ranks and work for anyone who can hold a weapon.", 3, 3, 13, 7, 0.5f, true),
            ("adventure", "bounty", "The Bounty Office", "Wanted: things with too many teeth. Rewards paid on proof.", 16, 3, 23, 7, 0.5f, true),
            ("adventure", "library", "The Hallam Library", "Histories, bestiaries and records of the Cuttings.", 26, 3, 33, 7, 0.5f, false),
            ("adventure", "academy", "The Academy of the Arts", "One lesson a day, for anyone who can pay.", 3, 10, 11, 13, 0.6f, false),
            ("adventure", "alchemist", "Mother Sorrel's Remedies", "Potions, poisons and elixirs. Monster parts bought.", 24, 10, 31, 13, 0.5f, true),
            ("crafting", "blacksmith", "The Anvil and Ember", "Blades, armour, upgrades, and the forge for hire.", 3, 15, 12, 19, 0.3f, true),
            ("crafting", "gunsmith", "Brannoch's Arms", "Firearms, ammunition and fittings.", 16, 15, 25, 19, 0.5f, true),
            ("crafting", "carpenter", "Oakhart and Daughters, Carpenters", "Timber, stone and fibre for building.", 3, 21, 12, 26, 0.35f, true),
            ("crafting", "tailor", "Thimble and Thread", "Work clothes, leathers and hide.", 16, 21, 25, 26, 0.5f, true),
            ("crafting", "enchanter", "The Gilded Rune", "Enchantments laid on weapons, armour and charms, for a fee.", 3, 30, 12, 36, 0.5f, true),
            ("crafting", "jeweller", "Corwen's Gems", "Charms and keepsakes, finer ones the deeper you have been.", 16, 30, 25, 36, 0.5f, true),
            ("commerce", "general_store", "Farrowgate General Store", "Seeds, bandages, ammunition and supplies.", 45, 19, 55, 24, 0.5f, true),
            ("commerce", "bank", "The Farrowgate Bank", "Savings kept safe behind three locks.", 45, 30, 55, 36, 0.5f, false),
            ("commerce", "market_hall", "The Farmers' Market Hall", "Seeds, and the best price for produce.", 37, 36, 43, 42, 0.5f, true),
            ("commerce", "town_hall", "Farrowgate Town Hall", "The notice board: every trade in town and its hours.", 37, 13, 43, 19, 0.5f, false),
            ("residential", "tavern", "The Gilded Furrow, Tavern and Inn", "Hot food, rooms by the night, rumours for free.", 45, 4, 55, 13, 0.5f, true),
            ("residential", "house_rose", "Rose House", "The Ashdown family.", 59, 4, 68, 10, 0.5f, true),
            ("residential", "clinic", "The Farrowgate Clinic", "Wounds dressed, ailments treated.", 59, 19, 68, 25, 0.5f, false),
            ("residential", "post_office", "The Post Office", "Parcels sent home to your farm on the evening cart.", 59, 30, 68, 37, 0.5f, true),
            ("residential", "house_oak", "Oak Cottage", "Old Pell lives here.", 45, 43, 50, 49, 0.6f, true),
            ("residential", "house_brook", "Brook House", "The guest house: rooms for travellers.", 51, 43, 55, 49, 0.4f, true),
            ("residential", "house_lark", "Lark Rooms", "Rooms above the lane, let by the week.", 59, 43, 63, 49, 0.5f, true),
            ("residential", "house_ivy", "Ivy Cottage", "The Penhale sisters.", 64, 43, 68, 49, 0.6f, true),
            ("agri", "stables", "Farrowgate Stables", "The town's own horses, kept, fed and shod. None are for hire.", 3, 40, 11, 44, 0.5f, false),
            ("agri", "greenhouse", "The Glasshouse", "Seedlings raised under glass for the town's fields.", 15, 40, 21, 44, 0.5f, false),
            ("agri", "barn", "The Community Barn", "The town's grain, hay and tools.", 22, 40, 29, 44, 0.5f, false),
            ("agri", "fishing_hut", "The Fishing Hut", "Rods, and a fair price for a fresh catch. Fish off the jetty.", 32, 48, 34, 51, 0.5f, false),
        };

        void Layout()
        {
            // the avenues and the market square
            Surface(MidX, 2, MidX + 1, H - 1, "cobble");
            Surface(2, AvenueY, W - 3, AvenueY + 1, "cobble");
            Surface(28, 21, 43, 33, "plaza");
            // each district's own streets
            Surface(3, 9, MidX - 1, 9, "cobble");                // adventurers: along the north wall
            Surface(3, 14, MidX - 1, 14, "cobble");              // and the lane in front of the Academy
            Surface(14, 15, 14, 39, "cobble");                   // crafting: the smiths' lane
            Surface(3, 20, 27, 20, "cobble");
            Surface(44, 16, W - 4, 16, "cobble");                // residential: three lanes
            Surface(57, 6, 57, 50, "cobble");
            Surface(44, 40, W - 4, 40, "cobble");
            Surface(3, 46, MidX - 1, 46, "path");                // agriculture: a dirt track to the fields
            // community fields, and the pond the fishing hut stands by
            Surface(4, 48, 11, 53, "soil");
            Surface(14, 48, 22, 53, "soil");
            Surface(25, 48, 31, 53, "water");
            foreach (var bd in Buildings) AddPlot(bd.district, bd.x0, bd.y0, bd.x1, bd.y1);
            AddPlot("adventure", 13, 10, 22, 13);                // the training grounds (a yard, not a building)
            SolidWater(t => t == Jetty);
        }

        void AddPlot(string district, int x0, int y0, int x1, int y1)
        {
            plots.Add(new Plot { district = district, x0 = x0, y0 = y0, x1 = x1, y1 = y1 });
            Keep(x0, y0, x1, y1);
        }

        /// The buildings on their plots, and the training grounds' yard.
        void Raise()
        {
            foreach (var bd in Buildings)
            {
                float w = (bd.x1 - bd.x0 + 1) * T, h = (bd.y1 - bd.y0 + 1) * T;
                var at = new Vec2((bd.x0 + bd.x1 + 1) * T * 0.5f, (bd.y1 + 1) * T - 2);
                var b = AddNow(new TownBuilding(bd.id, bd.title, bd.about, w, h, bd.chimney, bd.door) { pos = at });
                buildings[bd.id] = b;
            }
            // the training grounds: a fenced yard with targets and a weapon rack
            for (int x = 13; x <= 22; x++)
                if (x < 17 || x > 18) Solid("fence_h", TileCenter(x, 13) + new Vec2(0, 6), 16f, 4f, -2f);
            foreach (int x in new[] { 15, 18, 21 }) Solid("target", TileCenter(x, 11) + new Vec2(0, 6), 12f, 5f, -2f);
            Solid("weapon_rack", TileCenter(13, 12) + new Vec2(4, 6), 20f, 5f, -2f);
            Sign("signpost", TileCenter(17, 12) + new Vec2(-6, 6), "The Training Grounds. Practice dummies that count your damage, and room to swing.");
            foreach (int x in new[] { 16, 20 }) dummies.Add(AddNow(new TrainingDummy { pos = TileCenter(x, 12) + new Vec2(0, -2) }));
            // hay and a cart by the barn, barrels by the tavern
            Solid("cart", TileCenter(30, 45) + new Vec2(0, 4), 30f, 10f, -3f);
            foreach (var d in new[] { new Vec2i(44, 12), new Vec2i(44, 13) }) Solid("barrel", TileCenter(d) + new Vec2(-4, 4), 10f, 6f, -2f);
        }

        public readonly Dictionary<string, TownBuilding> buildings = new Dictionary<string, TownBuilding>();
        public readonly List<TrainingDummy> dummies = new List<TrainingDummy>();

        /// The jetty's end, over the pond: the one water tile you can stand on.
        public static readonly Vec2i Jetty = new Vec2i(28, 48);
        public FishingSpot fishing;
        public Traveller pedlar;

        /// A jetty out into the pond by the fishing hut, where a rod can be cast.
        void Pond()
        {
            AddDecor("jetty", TileCenter(Jetty) + new Vec2(0, 8), false, true);
            fishing = AddNow(new FishingSpot { pos = TileCenter(Jetty) });
        }

        /// The travelling pedlar keeps a stall in the square every few days.
        void Pedlar()
        {
            if (pedlar != null && !pedlar.removed) { if (!Services.MerchantHere(g)) pedlar.Remove(); return; }
            if (!Services.MerchantHere(g)) return;
            var look = new Look { gender = 1, build = 1, skin = 3, hair = 7, hairColor = 5, top = 3, topColor = 3, pants = 5, pantsColor = 2, hat = 1, back = 0 };
            string name = g.Data.services.merchantName;
            pedlar = AddNow(new Traveller(g, name, look, new List<Vec2> { TileCenter(33, 25) }, new[] { "" }, 0f)
            {
                prompt = "Browse " + name + "'s stall",
                onTalk = p => g.OpenShop("merchant", "shop", Services.MerchantStock(g)),
            });
        }

        public override void OnNewDay()
        {
            base.OnNewDay();
            Pedlar();
            foreach (var p in people) p.Snap();
        }

        /// The town wall: stone all round, towers at the corners and by the gate.
        void Walls()
        {
            float top = 2 * T - 2, bottom = H * T - 2;
            for (float x = 16; x < W * T - 8; x += 32)
            {
                if (Math.Abs(x - (MidX + 1) * T) > 56) AddDecor("town_wall_h", new Vec2(x, top));
                if (Math.Abs(x - (MidX + 1) * T) > 56) AddDecor("town_wall_h", new Vec2(x, bottom));
            }
            for (float y = 2 * T + 30; y < H * T - 8; y += 32)
            {
                AddDecor("town_wall_v", new Vec2(1.5f * T, y));
                AddDecor("town_wall_v", new Vec2((W - 1.5f) * T, y));
            }
            foreach (var at in new[] { new Vec2(1.5f * T, top + 22), new Vec2((W - 1.5f) * T, top + 22), new Vec2(1.5f * T, bottom), new Vec2((W - 1.5f) * T, bottom) })
                AddDecor("town_tower", at);
            // the gatehouse over the south gap; its towers stand on solid footing
            gateAt = new Vec2((MidX + 1) * T, H * T - 2);
            AddDecor("town_gate", gateAt);
            foreach (float side in new[] { -34f, 34f })
                physics.AddStatic(Collider.Rect(gateAt.x + side, gateAt.y - 20, 28f, 40f, Collider.World, null));
            Sign("signpost", new Vec2((MidX - 1) * T, (H - 4) * T), "Farrowgate. The market square is straight ahead; the districts lie round it.");
            // the north gate, out to the Northern Forest and the Golden Gates beyond it
            northGateAt = new Vec2((MidX + 1) * T, top);
            AddDecor("town_gate", northGateAt);
            foreach (float side in new[] { -34f, 34f })
                physics.AddStatic(Collider.Rect(northGateAt.x + side, northGateAt.y - 20, 28f, 40f, Collider.World, null));
            Sign("signpost", new Vec2((MidX + 3) * T, 4 * T), "North: the Northern Forest, and the Golden Gates of the Grand Capital beyond it.");
        }

        /// The market square: the fountain, benches, flowers and the first stalls.
        void Square()
        {
            fountainAt = new Vec2((MidX + 1) * T, (AvenueY + 1) * T + 10);
            Solid("fountain", fountainAt, 46f, 14f, -6f);
            foreach (var d in new[] { new Vec2(-48, -6), new Vec2(48, -6) })
                Solid("bench", fountainAt + d, 22f, 6f, -3f);
            foreach (var d in new[] { new Vec2(-30, -36), new Vec2(30, -36), new Vec2(-30, 30), new Vec2(30, 30) })
                Solid("planter", fountainAt + d, 18f, 6f, -3f);
            // the stalls stand in two rows either side of the square, the avenue left open between them
            string[] canopies = { "red", "blue", "green", "gold" };
            int[] cols = { 29, 32, 40, 43 };
            for (int i = 0; i < 4; i++)
            {
                Solid("market_stall_" + canopies[i], TileCenter(cols[i], 22) + new Vec2(0, 6), 34f, 10f, -4f);
                Solid("market_stall_" + canopies[(i + 2) % 4], TileCenter(cols[i], 32) + new Vec2(0, 6), 34f, 10f, -4f);
            }
            foreach (var c in new[] { new Vec2i(28, 21), new Vec2i(43, 21), new Vec2i(28, 33), new Vec2i(43, 33) })
                Lamp(TileCenter(c) + new Vec2(0, 6));
            Sign("sign_commerce", TileCenter(MidX - 1, 34) + new Vec2(0, 8), "The Commerce District: the market square, the shops east of it, the bank.");
        }

        /// Lamps along the avenues and a banner at the mouth of each district.
        void Streets()
        {
            // along the avenues, on the free side of each (never in front of a door or in the fishing hut)
            for (int y = 6; y < H - 4; y += 6)
                if ((y < 20 || y > 34) && (y < 47 || y > 52)) Lamp(TileCenter(MidX - 1, y) + new Vec2(4, 6));
            for (int x = 4; x < W - 4; x += 7)
                if (x < 27 || x > 44) Lamp(TileCenter(x, AvenueY + 2) + new Vec2(0, 4));
            Sign("sign_adventure", TileCenter(MidX - 1, 10) + new Vec2(4, 8), "The Adventurers' Quarter: the Guild, the bounty board, the training grounds, the library and the Academy.");
            Sign("sign_crafting", TileCenter(26, AvenueY - 1) + new Vec2(0, 6), "The Crafting District: smiths, the carpenter, the tailor, the enchanter and the jeweller.");
            Sign("sign_residential", TileCenter(44, AvenueY - 1) + new Vec2(0, 6), "The Residential District: homes, the inn and tavern, the clinic and the post office.");
            Sign("sign_agri", TileCenter(MidX - 1, 46) + new Vec2(4, 8), "The Agricultural District: the community fields, the barns, the fishing hut and the stables.");
        }

        /// Trees along the inside of the wall and flowers on the free ground.
        void Gardens()
        {
            Scatter(3, 3, W - 4, H - 4, (x, y, h) =>
            {
                bool byWall = x < 4 || x > W - 5 || y < 4 || y > H - 6;
                if (byWall && h < 220) return h % 2 == 0 ? "oak" : "htree_" + (h % 2);
                if (h < 25) return "htree_" + (h % 2);
                if (h < 60) return "bush";
                if (h < 140) return "flower_" + (h % 3);
                return null;
            });
        }

        /// The gate's guards. The town's people, each with a name, a home and a
        /// day of their own, come from data/npcs.json (Residents, above).
        void Townsfolk()
        {
            var guard = new Look { gender = 0, build = 2, skin = 3, hair = 1, hairColor = 0, top = 6, topColor = 7, pants = 4, pantsColor = 6, hat = 2, gloves = 1 };
            AddNow(new Traveller(g, "Gate guard", guard, new List<Vec2> { gateAt + new Vec2(-30, -56) }, new[] { "Welcome to Farrowgate. Keep your weapons sheathed in the square.", "The market's ahead. The Guild's on the north side, by the wall." }, 0f));
            var guard2 = guard.Clone();
            guard2.skin = 6;
            AddNow(new Traveller(g, "Gate guard", guard2, new List<Vec2> { gateAt + new Vec2(30, -56) }, new[] { "Road been quiet? Good.", "Night watch lights the lamps at dusk. Don't mind the smoke." }, 0f));
        }
    }
}
