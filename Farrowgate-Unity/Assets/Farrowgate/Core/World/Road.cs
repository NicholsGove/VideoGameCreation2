// The Farrow Road: out of the farm's east hedge, along the valley, over the
// mill stream and north to Farrowgate's south gate. A real stretch of
// country rather than a loading screen: meadow, oaks, rocks, a bridge,
// signposts, and people going the same way.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Road : OpenMap
    {
        public const int W = 84, H = 30;
        public const int TurnX = 70;                 // where the road turns north for the town
        static readonly EdgeGap WestGap = new EdgeGap('W', 13, 17), NorthGap = new EdgeGap('N', TurnX - 1, TurnX + 2);

        readonly HashSet<Vec2i> road = new HashSet<Vec2i>();
        public readonly List<Vec2> route = new List<Vec2>();
        public Vec2 bridgeAt;

        public Road(Game g) : base(g)
        {
            BaseSetup(W, H, 1, WestGap, NorthGap);
            ExitThrough(WestGap, "home", "farm_east", "Your farm");
            ExitThrough(NorthGap, "town", "south_gate", "Farrowgate");
            Layout();
            PaintSurfaces();
            Populate();
            Vec2 spawn = g.ArriveAt == "north" ? TileCenter(TurnX, 2) + new Vec2(8, 0) : TileCenter(2, RoadY(2)) + new Vec2(0, 8);
            SpawnPlayer(spawn);
        }

        /// The road's upper row at column x, on its stretch along the valley.
        public static int RoadY(int x) => 14 + (int)Math.Round(3.0 * Math.Sin(x / 11.0));

        static int StreamX(int y) => 40 + (int)Math.Round(1.5 * Math.Sin(y / 4.0));

        void Layout()
        {
            // the stream first, so the road can cross it on a bridge
            for (int y = 0; y < H; y++)
            {
                int sx = StreamX(y);
                Surface(sx, y, sx + 1, y, "water");
            }
            // along the valley, two tiles wide, joined where it climbs or dips
            int prev = RoadY(0);
            for (int x = 0; x <= TurnX + 1; x++)
            {
                int y = x <= TurnX ? RoadY(x) : RoadY(TurnX);
                for (int yy = Math.Min(y, prev); yy <= Math.Max(y, prev) + 1; yy++) MarkRoad(x, yy);
                prev = y;
            }
            // then north to the town
            for (int y = 0; y <= RoadY(TurnX) + 1; y++)
            {
                MarkRoad(TurnX, y);
                MarkRoad(TurnX + 1, y);
            }
            foreach (var t in road) if (!Is(t.x, t.y, "water")) Surface(t.x, t.y, t.x, t.y, "path");
            // the road's own margin stays clear
            foreach (var t in new List<Vec2i>(road))
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        kept.Add(new Vec2i(t.x + dx, t.y + dy));
            // the bridge sits where the road meets the water
            Vec2 sum = Vec2.Zero;
            int n = 0;
            foreach (var t in road)
                if (Is(t.x, t.y, "water")) { sum += TileCenter(t); n++; }
            bridgeAt = n > 0 ? sum / n : TileCenter(40, RoadY(40));
            SolidWater(t => road.Contains(t));
            // the gap in the hedge to the west and the way north are open ground
            for (int y = WestGap.from; y <= WestGap.to; y++) kept.Add(new Vec2i(0, y));
        }

        void MarkRoad(int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            road.Add(new Vec2i(x, y));
        }

        void Populate()
        {
            // the bridge over the stream, flat so the road runs across it
            AddDecor("bridge", bridgeAt, false, true);
            // signposts at each end and a milestone between
            int sy = RoadY(4);
            Sign("signpost", TileCenter(4, sy - 1) + new Vec2(0, -2), "East: Farrowgate.  West: your farm.");
            Sign("milestone", TileCenter(30, RoadY(30) + 2) + new Vec2(0, 6), "Farrowgate, half a mile. Mind the stream.");
            Sign("signpost", TileCenter(TurnX - 2, RoadY(TurnX) - 1) + new Vec2(0, -2), "North: Farrowgate's south gate.");
            // a resting cart and the carter's barrel
            Solid("cart", TileCenter(56, RoadY(56) + 3), 30f, 10f, -3f);
            Solid("barrel", TileCenter(58, RoadY(58) + 3), 10f, 6f, -2f);
            // a rail fence round a meadow north of the road
            for (int x = 12; x <= 24; x++)
            {
                Solid("fence_h", TileCenter(x, 4), 16f, 4f, -2f);
                Solid("fence_h", TileCenter(x, 9), 16f, 4f, -2f);
            }
            Keep(12, 4, 24, 9);
            AddDecor("scarecrow", TileCenter(18, 7));
            // the country itself: trees thick at the edges of the valley, open by the road
            Scatter(1, 1, W - 2, H - 2, (x, y, h) =>
            {
                bool edge = y < 4 || y > H - 5 || x > W - 6;
                if (edge && h < 300) return h % 3 == 0 ? "oak" : "htree_" + (h % 2);
                if (h < 32) return h % 2 == 0 ? "oak" : "htree_" + (h % 2);
                if (h < 48) return h % 4 == 0 ? "rock_l" : "rock_s";
                if (h < 75) return "bush";
                if (h < 140) return "flower_" + (h % 3);
                return null;
            });
            // the route travellers walk: along the road, then north
            for (int x = 1; x <= TurnX; x += 3) route.Add(TileCenter(x, RoadY(x)) + new Vec2(0, 8));
            for (int y = RoadY(TurnX); y >= 1; y -= 3) route.Add(TileCenter(TurnX, y) + new Vec2(8, 0));
            var walkers = new (string, Look, float, string[])[]
            {
                ("Ama", new Look { gender = 1, build = 1, skin = 3, hair = 4, hairColor = 1, top = 3, topColor = 5, pants = 2, pantsColor = 6, hat = 1, back = 0 }, 26f,
                    new[] { "Pots, pans, needles and gossip. Only the gossip's free.", "The market in Farrowgate fills up before noon. Go early.", "Mind the north road past the town. Nobody gets through those gold gates without a reason." }),
                ("Corwin", new Look { gender = 0, build = 2, skin = 6, hair = 2, hairColor = 3, top = 6, topColor = 7, pants = 4, pantsColor = 7 }, 20f,
                    new[] { "Cart's lost a wheel pin. Again.", "Grain to the mill, flour to the baker, coin to the taxman. Round it goes.", "That stream floods in spring. They built the bridge high for a reason." }),
                ("Tess", new Look { gender = 1, build = 0, skin = 1, hair = 7, hairColor = 5, top = 10, topColor = 3, pants = 1, pantsColor = 4, gloves = 1 }, 34f,
                    new[] { "Heading to the Guild for work. Something's always biting someone.", "You're from the farm by the Old Arch? Brave or daft. Maybe both.", "The Adventurers' quarter is on the north side of town, by the wall." }),
            };
            for (int i = 0; i < walkers.Length; i++)
            {
                var w = walkers[i];
                var t = AddNow(new Traveller(g, w.Item1, w.Item2, route, w.Item4, w.Item3));
                // spread out along the road
                t.pos = route[(i * route.Count / walkers.Length) % route.Count];
            }
        }
    }
}
