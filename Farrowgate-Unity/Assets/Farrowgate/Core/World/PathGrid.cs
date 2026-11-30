// Finding a way on foot across a settled map (the town, a room) for the
// people who live there. The map is seen as tiles, open where a walker's
// circle would touch nothing solid; a path is the shortest run of tiles from
// one point to another (A*, eight directions, never cutting a corner), then
// pulled straight wherever nothing stands in the way.
//
// Built the first time someone asks, after the map is finished; the answers
// are kept, since the same people walk the same ways every day.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class PathGrid
    {
        public const float WalkerRadius = 5f;
        readonly MapBase map;
        readonly bool[] open;
        readonly int w, h;
        readonly Dictionary<long, List<Vec2i>> cache = new Dictionary<long, List<Vec2i>>();
        public const int CacheLimit = 512;
        public int CacheCount => cache.Count;

        public PathGrid(MapBase map)
        {
            this.map = map;
            w = map.width;
            h = map.height;
            open = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    open[y * w + x] = !map.physics.Blocked(map.TileCenter(x, y), WalkerRadius);
        }

        public bool Open(Vec2i t) => t.x >= 0 && t.y >= 0 && t.x < w && t.y < h && open[t.y * w + t.x];

        /// The open tile nearest this one (itself if it is open); the tile itself when none is near.
        public Vec2i Nearest(Vec2i t)
        {
            if (Open(t)) return t;
            for (int r = 1; r <= 6; r++)
            {
                Vec2i best = t;
                float bd = float.MaxValue;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var c = new Vec2i(t.x + dx, t.y + dy);
                        float d = dx * dx + dy * dy;
                        if (Open(c) && d < bd) { bd = d; best = c; }
                    }
                if (bd < float.MaxValue) return best;
            }
            return t;
        }

        /// Whether a walker can go from one point to the other in a straight line.
        public bool Clear(Vec2 a, Vec2 b)
        {
            float d = a.DistanceTo(b);
            int n = Math.Max(1, (int)(d / 4f));
            for (int i = 0; i <= n; i++)
            {
                var p = a.Lerp(b, i / (float)n);
                if (map.physics.Blocked(p, WalkerRadius - 1f)) return false;
            }
            return true;
        }

        /// The way from one point to another as points to walk through, ending at `to`;
        /// null when there is none.
        public List<Vec2> Find(Vec2 from, Vec2 to)
        {
            var a = Nearest(map.TileOf(from));
            var b = Nearest(map.TileOf(to));
            var tiles = Tiles(a, b);
            if (tiles == null) return null;
            var pts = new List<Vec2>();
            foreach (var t in tiles) pts.Add(map.TileCenter(t));
            pts.Add(to);
            // pull it straight: skip every point the walker can see past
            var o = new List<Vec2>();
            var at = from;
            int i = 0;
            while (i < pts.Count)
            {
                int far = i;
                for (int j = pts.Count - 1; j > i; j--)
                    if (Clear(at, pts[j])) { far = j; break; }
                o.Add(pts[far]);
                at = pts[far];
                i = far + 1;
            }
            return o;
        }

        static readonly Vec2i[] Steps =
        {
            new Vec2i(1, 0), new Vec2i(-1, 0), new Vec2i(0, 1), new Vec2i(0, -1),
            new Vec2i(1, 1), new Vec2i(1, -1), new Vec2i(-1, 1), new Vec2i(-1, -1),
        };

        /// The tiles from a to b (both included), or null.
        public List<Vec2i> Tiles(Vec2i a, Vec2i b)
        {
            long key = ((long)(a.y * w + a.x) << 32) | (uint)(b.y * w + b.x);
            if (cache.TryGetValue(key, out var hit)) return hit;
            List<Vec2i> result = null;
            if (Open(a) && Open(b))
            {
                int n = w * h;
                var g = new float[n];
                var from = new int[n];
                var closed = new bool[n];
                for (int i = 0; i < n; i++) { g[i] = float.MaxValue; from[i] = -1; }
                int start = a.y * w + a.x, goal = b.y * w + b.x;
                g[start] = 0f;
                var heap = new MinHeap();
                heap.Push(start, Est(a, b));
                while (heap.Count > 0)
                {
                    int cur = heap.Pop();
                    if (closed[cur]) continue;
                    if (cur == goal) break;
                    closed[cur] = true;
                    int cx = cur % w, cy = cur / w;
                    foreach (var s in Steps)
                    {
                        var t = new Vec2i(cx + s.x, cy + s.y);
                        if (!Open(t)) continue;
                        // a diagonal step needs both sides open, so nobody squeezes past a corner
                        if (s.x != 0 && s.y != 0 && (!Open(new Vec2i(cx + s.x, cy)) || !Open(new Vec2i(cx, cy + s.y)))) continue;
                        int ti = t.y * w + t.x;
                        float ng = g[cur] + (s.x != 0 && s.y != 0 ? 1.4142f : 1f);
                        if (ng < g[ti])
                        {
                            g[ti] = ng;
                            from[ti] = cur;
                            heap.Push(ti, ng + Est(t, b));
                        }
                    }
                }
                if (start == goal) result = new List<Vec2i> { a };
                else if (from[goal] >= 0)
                {
                    result = new List<Vec2i>();
                    for (int c = goal; c != -1; c = from[c]) result.Add(new Vec2i(c % w, c / w));
                    result.Reverse();
                }
            }
            // a long stay on one map must not grow the cache without end
            if (cache.Count >= CacheLimit) cache.Clear();
            cache[key] = result;
            return result;
        }

        static float Est(Vec2i a, Vec2i b)
        {
            int dx = Math.Abs(a.x - b.x), dy = Math.Abs(a.y - b.y);
            return Math.Max(dx, dy) + 0.4142f * Math.Min(dx, dy);
        }

        sealed class MinHeap
        {
            readonly List<int> items = new List<int>();
            readonly List<float> keys = new List<float>();
            public int Count => items.Count;

            public void Push(int item, float key)
            {
                items.Add(item);
                keys.Add(key);
                int i = items.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (keys[p] <= keys[i]) break;
                    Swap(i, p);
                    i = p;
                }
            }

            public int Pop()
            {
                int top = items[0];
                int last = items.Count - 1;
                Swap(0, last);
                items.RemoveAt(last);
                keys.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < items.Count && keys[l] < keys[m]) m = l;
                    if (r < items.Count && keys[r] < keys[m]) m = r;
                    if (m == i) break;
                    Swap(i, m);
                    i = m;
                }
                return top;
            }

            void Swap(int a, int b)
            {
                (items[a], items[b]) = (items[b], items[a]);
                (keys[a], keys[b]) = (keys[b], keys[a]);
            }
        }
    }
}
