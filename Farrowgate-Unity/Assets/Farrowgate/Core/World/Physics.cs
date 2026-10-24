// A small collision world, enough for a top-down game: circles that slide
// along walls and each other, and rays for bullets. It lives in the core so
// the simulation behaves identically on every machine and can run without
// an engine (in tests, or on a co-op host).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Collider
    {
        public const int World = 1, PlayerLayer = 2, Enemy = 4;
        /// Low things: in the way of feet, but shots pass over them.
        public const int Low = 8;
        /// Everything that stops walking.
        public const int Solid = World | Low;

        public bool circle;
        public float x, y;          // centre
        public float r;             // radius (circles)
        public float hw, hh;        // half extents (rectangles)
        public int layer = World;
        public bool enabled = true;
        public Entity owner;
        internal bool isStatic;

        public static Collider Circle(float x, float y, float r, int layer, Entity owner)
        {
            return new Collider { circle = true, x = x, y = y, r = r, layer = layer, owner = owner };
        }

        public static Collider Rect(float cx, float cy, float w, float h, int layer, Entity owner)
        {
            return new Collider { circle = false, x = cx, y = cy, hw = w * 0.5f, hh = h * 0.5f, layer = layer, owner = owner };
        }

        public float MinX => circle ? x - r : x - hw;
        public float MaxX => circle ? x + r : x + hw;
        public float MinY => circle ? y - r : y - hh;
        public float MaxY => circle ? y + r : y + hh;
    }

    public sealed class Physics
    {
        const int Cell = 32;
        readonly Dictionary<long, List<Collider>> grid = new Dictionary<long, List<Collider>>();
        readonly List<Collider> dynamics = new List<Collider>();
        readonly List<Collider> scratch = new List<Collider>();
        int stamp;
        readonly Dictionary<Collider, int> seen = new Dictionary<Collider, int>();

        static long KeyOf(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;

        public void AddStatic(Collider c)
        {
            c.isStatic = true;
            int x0 = Mth.FloorToInt(c.MinX / Cell), x1 = Mth.FloorToInt(c.MaxX / Cell);
            int y0 = Mth.FloorToInt(c.MinY / Cell), y1 = Mth.FloorToInt(c.MaxY / Cell);
            for (int cx = x0; cx <= x1; cx++)
                for (int cy = y0; cy <= y1; cy++)
                {
                    long k = KeyOf(cx, cy);
                    if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<Collider>();
                    l.Add(c);
                }
        }

        public void RemoveStatic(Collider c)
        {
            int x0 = Mth.FloorToInt(c.MinX / Cell), x1 = Mth.FloorToInt(c.MaxX / Cell);
            int y0 = Mth.FloorToInt(c.MinY / Cell), y1 = Mth.FloorToInt(c.MaxY / Cell);
            for (int cx = x0; cx <= x1; cx++)
                for (int cy = y0; cy <= y1; cy++)
                    if (grid.TryGetValue(KeyOf(cx, cy), out var l)) l.Remove(c);
        }

        public void AddDynamic(Collider c) { dynamics.Add(c); }
        public void RemoveDynamic(Collider c) { dynamics.Remove(c); }

        /// Everything that could touch the box, each collider once.
        void Query(float minX, float minY, float maxX, float maxY, int mask, Collider self)
        {
            scratch.Clear();
            stamp++;
            if ((mask & Collider.World) != 0)
            {
                int x0 = Mth.FloorToInt(minX / Cell), x1 = Mth.FloorToInt(maxX / Cell);
                int y0 = Mth.FloorToInt(minY / Cell), y1 = Mth.FloorToInt(maxY / Cell);
                for (int cx = x0; cx <= x1; cx++)
                    for (int cy = y0; cy <= y1; cy++)
                    {
                        if (!grid.TryGetValue(KeyOf(cx, cy), out var l)) continue;
                        for (int i = 0; i < l.Count; i++)
                        {
                            var c = l[i];
                            if (!c.enabled || (c.layer & mask) == 0) continue;
                            if (seen.TryGetValue(c, out var s) && s == stamp) continue;
                            seen[c] = stamp;
                            scratch.Add(c);
                        }
                    }
            }
            for (int i = 0; i < dynamics.Count; i++)
            {
                var c = dynamics[i];
                if (c == self || !c.enabled || (c.layer & mask) == 0) continue;
                if (c.MaxX < minX || c.MinX > maxX || c.MaxY < minY || c.MinY > maxY) continue;
                scratch.Add(c);
            }
        }

        /// How far a circle at (px, py) must move to stop overlapping c.
        static bool Penetration(float px, float py, float r, Collider c, out Vec2 push)
        {
            push = Vec2.Zero;
            if (c.circle)
            {
                float dx = px - c.x, dy = py - c.y;
                float rr = r + c.r;
                float d2 = dx * dx + dy * dy;
                if (d2 >= rr * rr) return false;
                float d = MathF.Sqrt(d2);
                if (d < 1e-4f) { push = new Vec2(rr, 0); return true; }
                float pen = rr - d;
                push = new Vec2(dx / d * pen, dy / d * pen);
                return true;
            }
            float nx = Mth.Clamp(px, c.x - c.hw, c.x + c.hw);
            float ny = Mth.Clamp(py, c.y - c.hh, c.y + c.hh);
            float ex = px - nx, ey = py - ny;
            float e2 = ex * ex + ey * ey;
            if (e2 > 1e-8f)
            {
                if (e2 >= r * r) return false;
                float e = MathF.Sqrt(e2);
                float pen = r - e;
                push = new Vec2(ex / e * pen, ey / e * pen);
                return true;
            }
            // the centre is inside the rectangle: leave by the nearest side
            float left = px - (c.x - c.hw), right = (c.x + c.hw) - px;
            float top = py - (c.y - c.hh), bottom = (c.y + c.hh) - py;
            float m = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
            if (m == left) push = new Vec2(-(left + r), 0);
            else if (m == right) push = new Vec2(right + r, 0);
            else if (m == top) push = new Vec2(0, -(top + r));
            else push = new Vec2(0, bottom + r);
            return true;
        }

        /// True when a circle here would overlap something solid.
        public bool Blocked(Vec2 p, float r, int mask = Collider.World)
        {
            Query(p.x - r, p.y - r, p.x + r, p.y + r, mask, null);
            for (int i = 0; i < scratch.Count; i++)
                if (Penetration(p.x, p.y, r, scratch[i], out _)) return true;
            return false;
        }

        /// Move a circle and slide along whatever it meets. `hit` is the
        /// first solid thing touched (walls and scenery before other bodies).
        public Vec2 Move(Vec2 pos, float r, Vec2 delta, int mask, Collider self, out Collider hit)
        {
            hit = null;
            float len = delta.Length();
            int steps = Math.Max(1, Mth.CeilToInt(len / Math.Max(1f, r * 0.75f)));
            Vec2 step = delta / steps;
            Vec2 p = pos;
            for (int s = 0; s < steps; s++)
            {
                p += step;
                for (int iter = 0; iter < 4; iter++)
                {
                    Query(p.x - r, p.y - r, p.x + r, p.y + r, mask, self);
                    bool any = false;
                    for (int i = 0; i < scratch.Count; i++)
                    {
                        var c = scratch[i];
                        if (Penetration(p.x, p.y, r, c, out var push))
                        {
                            p += push;
                            any = true;
                            if (hit == null || (hit.layer != Collider.World && c.layer == Collider.World)) hit = c;
                        }
                    }
                    if (!any) break;
                }
            }
            return p;
        }

        /// The first thing a segment hits.
        public bool Ray(Vec2 from, Vec2 to, int mask, out Vec2 point, out Collider hit)
        {
            point = to;
            hit = null;
            float best = 2f;
            Query(Math.Min(from.x, to.x), Math.Min(from.y, to.y), Math.Max(from.x, to.x), Math.Max(from.y, to.y), mask, null);
            Vec2 d = to - from;
            for (int i = 0; i < scratch.Count; i++)
            {
                var c = scratch[i];
                float t;
                if (c.circle ? SegCircle(from, d, c, out t) : SegRect(from, d, c, out t))
                {
                    if (t < best) { best = t; hit = c; }
                }
            }
            if (hit == null) return false;
            point = from + d * best;
            return true;
        }

        static bool SegCircle(Vec2 o, Vec2 d, Collider c, out float t)
        {
            t = 0;
            Vec2 m = o - new Vec2(c.x, c.y);
            float cc = m.Dot(m) - c.r * c.r;
            if (cc <= 0) return true;                 // starts inside
            float a = d.Dot(d);
            if (a < 1e-8f) return false;
            float b = m.Dot(d);
            float disc = b * b - a * cc;
            if (disc < 0) return false;
            t = (-b - MathF.Sqrt(disc)) / a;
            return t >= 0 && t <= 1;
        }

        static bool SegRect(Vec2 o, Vec2 d, Collider c, out float t)
        {
            t = 0;
            float tmin = 0, tmax = 1;
            float minX = c.x - c.hw, maxX = c.x + c.hw, minY = c.y - c.hh, maxY = c.y + c.hh;
            if (Math.Abs(d.x) < 1e-8f)
            {
                if (o.x < minX || o.x > maxX) return false;
            }
            else
            {
                float t1 = (minX - o.x) / d.x, t2 = (maxX - o.x) / d.x;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                tmin = Math.Max(tmin, t1);
                tmax = Math.Min(tmax, t2);
                if (tmin > tmax) return false;
            }
            if (Math.Abs(d.y) < 1e-8f)
            {
                if (o.y < minY || o.y > maxY) return false;
            }
            else
            {
                float t1 = (minY - o.y) / d.y, t2 = (maxY - o.y) / d.y;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                tmin = Math.Max(tmin, t1);
                tmax = Math.Min(tmax, t2);
                if (tmin > tmax) return false;
            }
            t = tmin;
            return true;
        }
    }
}
