// Ground zones: the marked areas that fights are built from. A zone is a
// shape on the floor that warns for a moment and then does something:
// a slam that lands, a lane that is swept, a ring that rolls outward, a
// pool that lingers. Bosses, enemies, floor hazards and (later) the
// player's own abilities all use the same zones, so they read the same way
// everywhere: a dotted outline that fills is a warning, solid colour hurts.
//
// The drawn shape is the hit shape. Circles are true circles on the ground.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public enum ZoneShape { Circle, Line, Ring }

    public sealed class Zone
    {
        public ZoneShape shape;
        public Vec2 pos, to;                // centre; for lines the two ends
        public float radius, width;         // circle radius; ring radius and band width; line width
        public float warn, live;            // seconds of warning, then seconds it stays dangerous
        public float damage;                // dealt once to anything it catches
        public float dps;                   // dealt every second to anything standing in it
        public float slow = 1f;             // speed factor for a player inside while it is live
        public float grow;                  // rings and circles: radius gained per second while live
        public float gapAngle, gapWidth;    // rings: a safe opening (centre angle and width, radians)
        public Rgba color = new Rgba(0.85f, 0.2f, 0.16f);
        public bool hitsPlayer = true, hitsEnemies;
        public bool quiet;                  // no warning marks (for pools that are obvious on their own)
        public bool invisible;              // drawn by the scenery under it (a bog, a web): the zone itself draws nothing
        public string tag = "";             // "boss" zones are cleared when the boss dies
        public string sprite = "";          // optional prop drawn while live (a puddle, a flame)
        public Action<Zone> onFire, onEnd;  // when the warning ends; when the zone is gone
        public Entity follow;               // keep centred on this entity
        public Vec2 followOffset;
        public float knock;                 // push away from the centre on hit

        public float age;
        public bool fired, done;
        bool hitPlayerOnce;
        HashSet<int> hitIds;

        public bool Live => fired && !done;
        public float WarnProgress => warn <= 0f ? 1f : Mth.Clamp(age / warn, 0f, 1f);

        public bool Contains(Vec2 p, float pad = 0f)
        {
            switch (shape)
            {
                case ZoneShape.Circle:
                    return p.DistanceSqTo(pos) <= (radius + pad) * (radius + pad);
                case ZoneShape.Line:
                {
                    Vec2 d = to - pos;
                    float len2 = d.LengthSq();
                    float t = len2 <= 0.0001f ? 0f : Mth.Clamp((p - pos).Dot(d) / len2, 0f, 1f);
                    return p.DistanceSqTo(pos + d * t) <= (width * 0.5f + pad) * (width * 0.5f + pad);
                }
                default:
                {
                    Vec2 d = p - pos;
                    float dist = d.Length();
                    if (Math.Abs(dist - radius) > width * 0.5f + pad) return false;
                    if (gapWidth > 0f && Math.Abs(Mth.AngleDiff(gapAngle, d.Angle())) < gapWidth * 0.5f) return false;
                    return true;
                }
            }
        }

        internal bool TakeOnce(Entity e)
        {
            if (e is Player)
            {
                if (hitPlayerOnce) return false;
                hitPlayerOnce = true;
                return true;
            }
            if (hitIds == null) hitIds = new HashSet<int>();
            return hitIds.Add(e.id);
        }
    }

    public sealed class Zones
    {
        public const int Max = 240;
        readonly MapBase map;
        public readonly List<Zone> list = new List<Zone>();
        readonly List<Zone> adding = new List<Zone>();
        bool stepping;

        public Zones(MapBase map) { this.map = map; }

        public int Count => list.Count + adding.Count;

        public Zone Add(Zone z)
        {
            if (Count >= Max) return z;       // a runaway attack cannot flood the floor
            if (stepping) adding.Add(z);
            else list.Add(z);
            return z;
        }

        // ---- the usual shapes

        /// A blast: warns, then hits everything inside once.
        public Zone Blast(Vec2 pos, float radius, float warn, float damage, Rgba color, string tag = "")
        {
            return Add(new Zone { shape = ZoneShape.Circle, pos = pos, radius = radius, warn = warn, live = 0.18f, damage = damage, color = color, tag = tag });
        }

        /// A swept lane from a to b.
        public Zone Lane(Vec2 a, Vec2 b, float width, float warn, float damage, Rgba color, string tag = "")
        {
            return Add(new Zone { shape = ZoneShape.Line, pos = a, to = b, width = width, warn = warn, live = 0.18f, damage = damage, color = color, tag = tag });
        }

        /// A ring that rolls outward from a point. `gapWidth` radians of it
        /// (centred on `gapAngle`) are left open to step through.
        public Zone Wave(Vec2 pos, float startRadius, float speed, float seconds, float damage, Rgba color, float gapAngle = 0f, float gapWidth = 0f, string tag = "")
        {
            return Add(new Zone
            {
                shape = ZoneShape.Ring, pos = pos, radius = startRadius, width = 9f, warn = 0.35f, live = seconds, grow = speed,
                damage = damage, color = color, gapAngle = gapAngle, gapWidth = gapWidth, tag = tag,
            });
        }

        /// Something left on the ground that hurts or slows while stood in.
        public Zone Pool(Vec2 pos, float radius, float seconds, float dps, Rgba color, float slow = 1f, float warn = 0.5f, string tag = "")
        {
            return Add(new Zone { shape = ZoneShape.Circle, pos = pos, radius = radius, warn = warn, live = seconds, dps = dps, slow = slow, color = color, tag = tag });
        }

        public void Clear(string tag)
        {
            foreach (var z in list)
                if (z.tag == tag) z.done = true;
            adding.RemoveAll(z => z.tag == tag);
        }

        public void ClearAll()
        {
            list.Clear();
            adding.Clear();
        }

        public float SlowAt(Vec2 p)
        {
            float s = 1f;
            foreach (var z in list)
                if (z.Live && z.slow < s && z.Contains(p)) s = z.slow;
            return s;
        }

        public bool Dangerous(Vec2 p, float pad = 0f)
        {
            foreach (var z in list)
                if (!z.done && z.hitsPlayer && (z.damage > 0f || z.dps > 0f) && z.Contains(p, pad)) return true;
            return false;
        }

        public void Step(float realDt, float enemyTime = 1f)
        {
            stepping = true;
            var pl = map.player;
            for (int i = 0; i < list.Count; i++)
            {
                var z = list[i];
                if (z.done) continue;
                // what threatens the player slows with everything hostile; the player's own zones do not
                float dt = z.hitsPlayer ? realDt * enemyTime : realDt;
                z.age += dt;
                if (z.follow != null)
                {
                    if (z.follow.removed) { z.done = true; continue; }
                    Vec2 at = z.follow.pos + z.followOffset;
                    if (z.shape == ZoneShape.Line) z.to += at - z.pos;
                    z.pos = at;
                }
                if (!z.fired)
                {
                    if (z.age < z.warn) continue;
                    z.fired = true;
                    z.onFire?.Invoke(z);
                }
                float liveAge = z.age - z.warn;
                if (z.grow != 0f) z.radius += z.grow * dt;
                if (z.hitsPlayer && pl != null && !pl.dead)
                {
                    Vec2 feet = pl.pos + new Vec2(0, -2);
                    if (z.Contains(feet, 3f))
                    {
                        if (z.damage > 0f && pl.invuln <= 0f && z.TakeOnce(pl))
                        {
                            Vec2 away = (feet - z.pos).Normalized();
                            pl.TakeDamage(z.damage, new HitInfo { hasDir = z.knock > 0f || z.shape != ZoneShape.Line, dir = away });
                        }
                        if (z.dps > 0f) pl.TakeDamage(z.dps * dt, new HitInfo { dot = true });
                    }
                }
                if (z.hitsEnemies && (z.damage > 0f || z.dps > 0f))
                {
                    var es = map.entities;
                    for (int k = 0; k < es.Count; k++)
                    {
                        var e = es[k];
                        if (e.removed || !e.hittable || !e.isEnemy) continue;
                        if (!z.Contains(e.pos + new Vec2(0, -4), e.hitRadius)) continue;
                        if (z.damage > 0f && z.TakeOnce(e))
                            e.TakeDamage(z.damage, new HitInfo { hasDir = true, dir = (e.pos - z.pos).Normalized(), team = "player", hasKnock = true, knock = z.knock });
                        if (z.dps > 0f) e.TakeDamage(z.dps * dt, new HitInfo { dot = true, team = "player" });
                    }
                }
                if (liveAge >= z.live)
                {
                    z.done = true;
                    z.onEnd?.Invoke(z);
                }
            }
            stepping = false;
            list.RemoveAll(z => z.done);
            if (adding.Count > 0)
            {
                list.AddRange(adding);
                adding.Clear();
            }
        }

        // ------------------------------------------------------------ drawing

        static void Dots(RenderList r, Vec2 c, float radius, Rgba col, float spin, float gapAngle, float gapWidth, int size = 2)
        {
            int n = Math.Max(8, (int)(radius * Mth.Tau / 7f));
            for (int i = 0; i < n; i++)
            {
                float a = spin + Mth.Tau * i / n;
                if (gapWidth > 0f && Math.Abs(Mth.AngleDiff(gapAngle, a)) < gapWidth * 0.5f) continue;
                float x = MathF.Round(c.x + MathF.Cos(a) * radius), y = MathF.Round(c.y + MathF.Sin(a) * radius);
                r.Rect(x - size / 2, y - size / 2, size, size, col);
            }
        }

        public void Draw(Frame f, float clock)
        {
            var r = f.world;
            r.layer = Layers.Decal;
            r.key = 1;
            var cam = f.cam;
            foreach (var z in list)
            {
                if (z.done || z.invisible) continue;
                float reach = z.shape == ZoneShape.Line ? z.pos.DistanceTo(z.to) + z.width : z.radius + z.width;
                if (z.pos.x < cam.x - reach || z.pos.x > cam.x + f.viewW + reach || z.pos.y < cam.y - reach || z.pos.y > cam.y + f.viewH + reach) continue;
                var c = z.color;
                bool warn = !z.fired;
                if (warn && z.quiet) continue;
                float p = z.WarnProgress;
                float blink = (int)(clock * 10f) % 2 == 0 ? 1f : 0.72f;
                Vec2 at = z.pos.Round();
                switch (z.shape)
                {
                    case ZoneShape.Circle:
                        if (warn)
                        {
                            r.Disc(at.x, at.y, z.radius, z.radius, c.WithA(0.2f));
                            float inner = z.radius * p;
                            r.Disc(at.x, at.y, inner, inner, c.WithA(0.3f + 0.2f * p));
                            Dots(r, at, z.radius, c.Lightened(0.35f).WithA(0.95f * blink), clock * 0.6f, 0f, 0f);
                        }
                        else if (z.dps > 0f || z.live > 0.4f)
                        {
                            // a pool: steady, with a slow shimmer
                            float fade = Mth.Clamp((z.warn + z.live - z.age) / 0.6f, 0f, 1f);
                            r.Disc(at.x, at.y, z.radius, z.radius, c.Darkened(0.25f).WithA(0.50f * fade));
                            r.Disc(at.x - 1, at.y - 1, z.radius * 0.72f, z.radius * 0.72f, c.WithA(0.42f * fade));
                            Dots(r, at, z.radius - 1f, c.Lightened(0.3f).WithA(0.7f * fade), -clock * 0.4f, 0f, 0f, 1);
                        }
                        else
                        {
                            float k = 1f - Mth.Clamp((z.age - z.warn) / Math.Max(0.01f, z.live), 0f, 1f);
                            r.Disc(at.x, at.y, z.radius, z.radius, c.Lightened(0.55f).WithA(0.85f * k));
                            r.Disc(at.x, at.y, z.radius * 0.6f, z.radius * 0.6f, Rgba.White.WithA(0.7f * k));
                        }
                        break;
                    case ZoneShape.Line:
                    {
                        Vec2 a = z.pos, b = z.to;
                        if (warn)
                        {
                            r.Line(a, b, z.width, c.WithA(0.2f));
                            r.Line(a, b, Math.Max(1f, z.width * p), c.WithA(0.3f + 0.2f * p));
                            Vec2 d = (b - a).Normalized();
                            Vec2 side = d.Orthogonal() * (z.width * 0.5f);
                            float len = a.DistanceTo(b);
                            int n = Math.Max(2, (int)(len / 12f));
                            var edge = c.Lightened(0.35f).WithA(0.95f * blink);
                            for (int i = 0; i <= n; i++)
                            {
                                Vec2 m = a + d * (len * i / n);
                                Vec2 u = (m + side).Round(), v = (m - side).Round();
                                r.Rect(u.x - 1, u.y - 1, 2, 2, edge);
                                r.Rect(v.x - 1, v.y - 1, 2, 2, edge);
                            }
                        }
                        else
                        {
                            float k = z.dps > 0f ? 0.7f : 1f - Mth.Clamp((z.age - z.warn) / Math.Max(0.01f, z.live), 0f, 1f);
                            r.Line(a, b, z.width, c.Lightened(0.5f).WithA(0.8f * k));
                            r.Line(a, b, Math.Max(1f, z.width * 0.4f), Rgba.White.WithA(0.65f * k));
                        }
                        break;
                    }
                    default:
                    {
                        var bright = c.Lightened(0.45f);
                        if (warn)
                        {
                            Dots(r, at, z.radius, bright.WithA(0.9f * blink), clock, z.gapAngle, z.gapWidth);
                        }
                        else
                        {
                            float half = z.width * 0.5f;
                            Dots(r, at, z.radius - half, c.WithA(0.75f), 0f, z.gapAngle, z.gapWidth, 2);
                            Dots(r, at, z.radius, bright, 0.2f, z.gapAngle, z.gapWidth, 3);
                            Dots(r, at, z.radius + half, c.WithA(0.75f), 0.4f, z.gapAngle, z.gapWidth, 2);
                        }
                        break;
                    }
                }
                if (!warn && z.sprite != "")
                {
                    r.layer = Layers.Sorted;
                    r.key = at.y;
                    int frames = Math.Max(1, map.g.Art.Prop(z.sprite).frames);
                    r.Prop(z.sprite, at.x, at.y, (int)(clock * 8f) % frames);
                    r.layer = Layers.Decal;
                    r.key = 1;
                }
            }
        }
    }

    /// Plays the animations of a sprite sheet. Used by bosses and by the
    /// things they bring with them.
    public sealed class SpriteAnim
    {
        public readonly EnemyArt art;
        public string name = "";
        public float t;
        public bool flip, done;
        public float flash;
        public Rgba tint = Rgba.White;
        AnimDef cur;

        public SpriteAnim(EnemyArt art, string start = "idle")
        {
            this.art = art;
            Play(start);
        }

        public bool Has(string n) => art.anims.ContainsKey(n);

        /// Switch animation. Asking for the one already playing does nothing
        /// unless `restart` is set. An unknown name falls back to "idle".
        public void Play(string n, bool restart = false)
        {
            if (!art.anims.ContainsKey(n)) n = art.anims.ContainsKey("idle") ? "idle" : name;
            if (n == name && !restart) return;
            if (!art.anims.TryGetValue(n, out var a)) return;
            name = n;
            cur = a;
            t = 0f;
            done = false;
        }

        public void Step(float dt, float speed = 1f)
        {
            if (cur == null) return;
            flash = Math.Max(0f, flash - dt);
            t += dt * cur.fps * speed;
            if (!cur.loop && t >= cur.count)
            {
                t = cur.count - 0.001f;
                done = true;
            }
        }

        public int Frame => cur == null ? 0 : (cur.loop ? (int)t % cur.count : Math.Min((int)t, cur.count - 1));
        /// Seconds one pass of an animation takes.
        public float Length(string n) => art.anims.TryGetValue(n, out var a) ? a.count / a.fps : 0f;

        public void Draw(RenderList r, Vec2 p, float dx = 0f, float dy = 0f)
        {
            if (cur == null) return;
            art.Cell(cur.start + Frame, out float sx, out float sy);
            var q = new Quad
            {
                sheet = art.sheet, sx = sx, sy = sy, sw = art.frameW, sh = art.frameH,
                x = MathF.Round(p.x + dx), y = MathF.Round(p.y + dy),
                px = flip ? art.frameW - art.originX : art.originX, py = art.originY, w = art.frameW, h = art.frameH,
                flipX = flip, tint = tint,
            };
            if (flash > 0f) q.flash = new Rgba(1, 1, 1, 0.85f);
            r.Add(q);
        }
    }
}
