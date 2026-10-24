// What class powers put in the world: crescents, bolts, shockwaves,
// whirlwinds, the spatial cut, the Mana Blast, the charge and the wisps.
//
// Each is an entity with a short life. They decide what they touch; Powers
// (and through it Combat) decides what a touch does. They are drawn in the
// element's two colours, in whole pixels, the same way zones and bullets are,
// so nothing is blurred and nothing needs a texture.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// Shared helpers for the power effects.
    public static class PowerArt
    {
        public static Rgba Color(Game g, string el) => el != null && g.Data.powers.elements.TryGetValue(el, out var e) ? e.color : Rgba.White;
        public static Rgba Light(Game g, string el) => el != null && g.Data.powers.elements.TryGetValue(el, out var e) ? e.light : Rgba.White;

        /// Every living foe within `r` of a point (enemies, keepers and their parts).
        public static List<Entity> FoesNear(MapBase map, Vec2 at, float r)
        {
            var o = new List<Entity>();
            foreach (var e in map.entities)
            {
                if (e.removed || !e.hittable || !(e is IFoe)) continue;
                if (e is Enemy en && en.lurking) continue;
                float rr = r + e.hitRadius;
                if ((e.pos + new Vec2(0, -4)).DistanceSqTo(at) <= rr * rr) o.Add(e);
            }
            return o;
        }

        /// Nothing solid between two points (walls, rocks, trees).
        public static bool Clear(MapBase map, Vec2 a, Vec2 b)
        {
            return !map.physics.Ray(a, b, Collider.World, out _, out var hit) || hit == null || hit.owner is IFoe;
        }

        /// A crescent of pixels around `c`, facing `dir`.
        public static void Crescent(RenderList r, Vec2 c, Vec2 dir, float radius, float thick, float spread, Rgba col, Rgba light, float alpha)
        {
            float a0 = dir.Angle();
            int n = Math.Max(10, (int)(radius * spread * 1.6f));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float a = a0 + (t - 0.5f) * spread;
                float th = thick * MathF.Sin(t * Mth.Pi) + 0.6f;
                for (int k = 0; k < (int)MathF.Ceiling(th); k++)
                {
                    float rr = radius - k;
                    float x = MathF.Round(c.x + MathF.Cos(a) * rr), y = MathF.Round(c.y + MathF.Sin(a) * rr);
                    r.Rect(x, y, 1, 1, (k == 0 ? light : col).WithA(alpha));
                }
            }
        }
    }

    /// A travelling crescent: the Knight's slash.
    public sealed class SlashWave : Entity
    {
        public Powers owner;
        public string element = "fire";
        public float damage, range, width, speed, strength = 1f;
        public Vec2 dir;
        public bool gold;
        public string source = "";              // the ability it came from (for relics)
        public string trail = "";               // "fire": the path keeps burning (Inferno Arc)
        public Action<SlashWave> onEnd;
        float travelled, age, trailAt;
        readonly HashSet<int> hit = new HashSet<int>();

        public SlashWave() { steps = true; }
        public override float DrawExtent => 80f;

        public override void Step(float dt)
        {
            age += dt;
            Vec2 step = dir * speed * dt;
            pos += step;
            travelled += step.Length();
            if (map.physics.Blocked(pos, 3f, Collider.World) || travelled >= range)
            {
                End();
                return;
            }
            foreach (var e in PowerArt.FoesNear(map, pos, width * 0.5f))
            {
                if (!hit.Add(e.id)) continue;
                float dealt = owner.Hit(map, e, damage, dir, element == "wind" ? 140f : 60f, element == "earth" ? 40f : 16f, true, source, element);
                owner.ApplyElement(map, e, element, dealt, dir, strength);
            }
            if ((int)(age * 30f) % 2 == 0) map.bullets.SparkAt(pos, PowerArt.Color(g, element), 1);
            if (trail == "fire" && travelled - trailAt >= 14f)
            {
                trailAt = travelled;
                map.zones.Add(new Zone
                {
                    shape = ZoneShape.Circle, pos = pos, radius = width * 0.3f, warn = 0f, live = 3f, dps = damage * 0.2f,
                    hitsPlayer = false, hitsEnemies = true, quiet = true, color = PowerArt.Color(g, "fire"), tag = "player",
                });
            }
        }

        void End()
        {
            onEnd?.Invoke(this);
            map.bullets.SparkAt(pos, PowerArt.Light(g, element), 10);
            Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            float fade = Mth.Clamp(1f - travelled / Math.Max(1f, range), 0.35f, 1f);
            var col = PowerArt.Color(g, element);
            var light = gold ? Rgba.Hex("fff0b0") : PowerArt.Light(g, element);
            Vec2 c = pos - dir * width * 0.55f + new Vec2(0, -8);
            PowerArt.Crescent(r, c, dir, width * 0.6f, 3.5f, 2.2f, col, light, fade);
            PowerArt.Crescent(r, c - dir * 5f, dir, width * 0.5f, 2f, 1.9f, col.Darkened(0.2f), col, fade * 0.6f);
            f.Light(pos + new Vec2(0, -8), col, 40f, 0.45f);
        }
    }

    /// The Mage's bolt: its element decides how it flies and what it does when it lands.
    public sealed class ElementBolt : Entity
    {
        public Powers owner;
        public string element = "fire";
        public float damage, life, radius = 3f, strength = 1f;
        public Vec2 vel;
        public bool homing, gold;
        public int pierce;
        public string source = "";              // the ability it came from (for relics)
        public int split;                       // Splitting Bolt: this many smaller bolts where it lands
        public float splitDamage = 0.4f;
        public bool noSplash;                   // Arcane Lance: the element's splash is lost
        float age;
        readonly HashSet<int> hit = new HashSet<int>();
        readonly List<Vec2> trail = new List<Vec2>();

        public ElementBolt() { steps = true; }
        public override float DrawExtent => 60f;

        public override void Step(float dt)
        {
            age += dt;
            if (homing)
            {
                var t = Companion.Target(map, pos, 140f);
                if (t != null)
                {
                    float want = vel.AngleTo(t.pos + new Vec2(0, -4) - pos);
                    vel = vel.Rotated(Mth.Clamp(want, -4f * dt, 4f * dt));
                }
            }
            trail.Add(pos);
            if (trail.Count > 6) trail.RemoveAt(0);
            pos += vel * dt;
            if (age >= life || map.physics.Blocked(pos, 2f, Collider.World))
            {
                Land(null);
                return;
            }
            foreach (var e in PowerArt.FoesNear(map, pos, radius))
            {
                if (hit.Contains(e.id)) continue;
                hit.Add(e.id);
                Land(e);
                if (pierce-- <= 0) return;
            }
        }

        void Land(Entity first)
        {
            Vec2 dir = vel.Normalized();
            switch (element)
            {
                case "water" when !noSplash:
                    // a burst that soaks everything round it
                    foreach (var e in PowerArt.FoesNear(map, pos, 26f))
                    {
                        float d = owner.Hit(map, e, damage * (e == first ? 1f : 0.7f), dir, 40f, 10f, false, source, element);
                        owner.ApplyElement(map, e, "water", d, dir, strength);
                    }
                    break;
                case "fire" when !noSplash:
                    if (first != null) owner.ApplyElement(map, first, "fire", owner.Hit(map, first, damage, dir, 40f, 10f, false, source, element), dir, strength);
                    foreach (var e in PowerArt.FoesNear(map, pos, 18f))
                        if (e != first) owner.Hit(map, e, damage * 0.4f, dir, 30f, 6f, false, "", element);
                    break;
                default:
                    if (first != null)
                    {
                        float d = owner.Hit(map, first, damage, dir, element == "wind" ? 120f : 40f, element == "earth" ? 45f : 10f, false, source, element);
                        owner.ApplyElement(map, first, element, d, dir, strength);
                    }
                    break;
            }
            map.bullets.SparkAt(pos, PowerArt.Light(g, element), element == "earth" ? 14 : 8);
            if (split > 0 && (pierce <= 0 || first == null))
            {
                for (int i = 0; i < split; i++)
                {
                    Vec2 d = dir.Rotated((i - (split - 1) * 0.5f) * 0.9f);
                    map.Add(new ElementBolt { owner = owner, element = element, damage = damage * splitDamage, pos = pos - dir * 4f + d * 4f, vel = d * 260f, life = 0.35f, radius = 2.5f, strength = strength * 0.5f, source = "" });
                }
                split = 0;
            }
            if (pierce <= 0 || first == null) Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            var col = PowerArt.Color(g, element);
            var light = gold ? Rgba.Hex("fff0b0") : PowerArt.Light(g, element);
            Vec2 lift = new Vec2(0, -9);
            for (int i = 0; i < trail.Count; i++)
            {
                Vec2 p = (trail[i] + lift).Round();
                float a = (i + 1f) / (trail.Count + 1f) * 0.6f;
                r.Rect(p.x, p.y, 1, 1, col.WithA(a));
            }
            Vec2 c = (pos + lift).Round();
            float rad = radius + (element == "earth" ? 1f : 0f);
            r.Disc(c.x, c.y, rad + 1, rad + 1, col.WithA(0.85f));
            r.Disc(c.x - 0.5f, c.y - 0.5f, Math.Max(1f, rad - 1), Math.Max(1f, rad - 1), light);
            f.Light(c, col, 26f + rad * 3f, 0.5f);
        }
    }

    /// Force, for the Knight: a ring that throws everything back.
    public sealed class Shockwave : Entity
    {
        public Powers owner;
        public string element = "force";
        public float damage, maxRadius = 110f;
        public string source = "";              // the ability it came from (for relics)
        float age;
        const float Time = 0.35f;
        readonly HashSet<int> hit = new HashSet<int>();

        public Shockwave() { steps = true; }
        public override float DrawExtent => 160f;

        public override void Step(float dt)
        {
            age += dt;
            float rad = maxRadius * Math.Min(1f, age / Time);
            foreach (var e in PowerArt.FoesNear(map, pos, rad))
            {
                if (!hit.Add(e.id)) continue;
                Vec2 dir = (e.pos - pos).Normalized();
                owner.Hit(map, e, damage, dir, 0f, 30f, true, source, element);
                // keepers do not move for it; everything else does
                if (e is Enemy en) en.Shove(dir * 260f);
            }
            if (age >= Time + 0.25f) Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            float t = Math.Min(1f, age / Time);
            float rad = maxRadius * t;
            float a = 1f - Mth.Clamp((age - Time) / 0.25f, 0f, 1f);
            var col = PowerArt.Color(g, element);
            int n = Math.Max(16, (int)(rad * 0.8f));
            for (int i = 0; i < n; i++)
            {
                float ang = i * Mth.Tau / n;
                r.Rect(MathF.Round(pos.x + MathF.Cos(ang) * rad), MathF.Round(pos.y - 4 + MathF.Sin(ang) * rad * 0.6f), 2, 1, col.WithA(a));
                r.Rect(MathF.Round(pos.x + MathF.Cos(ang) * (rad - 3)), MathF.Round(pos.y - 4 + MathF.Sin(ang) * (rad - 3) * 0.6f), 1, 1, PowerArt.Light(g, element).WithA(a * 0.7f));
            }
        }
    }

    /// Force, for the Mage: a whirlwind that drags everything into it.
    public sealed class Whirlwind : Entity
    {
        public Powers owner;
        public float damage, radius = 52f, life = 4f;
        public string element = "force";
        public Vec2 vel;                        // a whirlwind that drifts (Firestorm)
        public Action<Whirlwind> onEnd;         // when it has run its course (Frozen Cyclone's burst)
        float age, tickT;

        public Whirlwind() { steps = true; }
        public override float DrawExtent => 100f;

        public override void Step(float dt)
        {
            age += dt;
            tickT -= dt;
            bool tick = tickT <= 0f;
            if (tick) tickT = 0.5f;
            if (vel.x != 0f || vel.y != 0f)
            {
                Vec2 next = pos + vel * dt;
                if (map.physics.Blocked(next, 4f, Collider.World)) vel = Vec2.Zero;
                else pos = next;
            }
            foreach (var e in PowerArt.FoesNear(map, pos, radius))
            {
                Vec2 to = pos - e.pos;
                if (e is Enemy en)
                {
                    en.Shove(to.Normalized() * Math.Min(110f, to.Length() * 3f));
                    if (element == "water") en.Slow(0.6f);
                }
                if (tick)
                {
                    float d = owner.Hit(map, e, damage * 0.5f, -to.Normalized(), 0f, 8f, false, "", element);
                    if (element == "fire") owner.ApplyElement(map, e, "fire", d, -to.Normalized());
                }
            }
            if (age >= life)
            {
                onEnd?.Invoke(this);
                Remove();
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            var col = PowerArt.Color(g, element);
            var light = PowerArt.Light(g, element);
            float a = Mth.Clamp(life - age, 0f, 1f);
            for (int arm = 0; arm < 3; arm++)
                for (int i = 0; i < 24; i++)
                {
                    float t = i / 24f;
                    float ang = age * 6f + arm * Mth.Tau / 3f + t * 5f;
                    float rr = radius * (1f - t);
                    r.Rect(MathF.Round(pos.x + MathF.Cos(ang) * rr), MathF.Round(pos.y - 6 + MathF.Sin(ang) * rr * 0.55f - t * 10f), 1, 1, (i % 3 == 0 ? light : col).WithA(a * (0.4f + 0.6f * t)));
                }
            f.Light(pos + new Vec2(0, -10), col, radius, 0.4f * a);
        }
    }

    /// The Knight's ultimate: space cut along a line. Everything ordinary in
    /// it is frozen in place; elites for less; a keeper is only staggered.
    public sealed class SpaceRift : Entity
    {
        public Powers owner;
        public PowerAbilityDef def;
        public float damage;
        public Vec2 from, dir;
        public float extraFreeze;               // Rift Hunger: held longer
        float age;
        bool cut;
        const float Gather = 0.3f, Show = 1.4f;

        public SpaceRift() { steps = true; }
        public override float DrawExtent => 400f;

        Vec2 End => from + dir * def.range;

        public override void Step(float dt)
        {
            age += dt;
            if (!cut && age >= Gather)
            {
                cut = true;
                var a = from;
                var b = End;
                foreach (var e in map.entities)
                {
                    if (e.removed || !e.hittable || !(e is IFoe)) continue;
                    Vec2 p = e.pos + new Vec2(0, -4);
                    Vec2 d = b - a;
                    float t = Mth.Clamp((p - a).Dot(d) / Math.Max(1f, d.LengthSq()), 0f, 1f);
                    if (p.DistanceTo(a + d * t) > def.width * 0.5f + e.hitRadius) continue;
                    if (!PowerArt.Clear(map, a, p)) continue;
                    owner.Hit(map, e, damage, dir, 0f, 30f, true, "", "space");
                    if (e.removed) continue;
                    if (e is Enemy en) en.Freeze(en.IsMiniBoss ? def.bossStagger * 2f : en.IsElite ? def.eliteFreeze + extraFreeze * 0.33f : def.freeze + extraFreeze);
                    else if (e is BossBase bb) bb.Stagger(def.bossStagger);
                }
                g.Sfx("gate", 0.4f);
                g.Sfx("break", 0.5f);
                if (map.player != null) map.player.shake = Math.Max(map.player.shake, 4f);
            }
            if (age >= Gather + Show) Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            var voidc = Rgba.Hex("2a1840");
            var edge = Rgba.Hex("b072e0");
            var star = Rgba.Hex("f0e8ff");
            Vec2 a = from + new Vec2(0, -4), b = End + new Vec2(0, -4);
            if (!cut)
            {
                // the line it will cut, drawing itself
                float t = age / Gather;
                Vec2 m = a + (b - a) * t;
                r.Line(a, m, 1f, edge.WithA(0.8f));
                return;
            }
            float k = 1f - Mth.Clamp((age - Gather) / Show, 0f, 1f);
            float w = def.width * 0.5f * (0.4f + 0.6f * k);
            r.Line(a, b, w + 2f, edge.WithA(0.7f * k));
            r.Line(a, b, w, voidc.WithA(0.95f * k));
            float len = a.DistanceTo(b);
            Vec2 n = (b - a) / Math.Max(1f, len);
            for (int i = 0; i < 18; i++)
            {
                float s = (Mth.CellHash(i, 3) % 1000) / 1000f;
                float o = ((Mth.CellHash(i, 7) % 100) / 100f - 0.5f) * w;
                Vec2 p = (a + n * len * s + n.Orthogonal() * o).Round();
                if ((int)(age * 12f + i) % 3 != 0) r.Rect(p.x, p.y, 1, 1, star.WithA(k));
            }
            f.Light((a + b) * 0.5f, edge, len * 0.5f, 0.5f * k);
        }
    }

    /// The Mage's ultimate: gather, then a blast of raw mana. Ordinary enemies
    /// in its reach are gone, elites and keepers take a heavy blow, and it
    /// never passes through a wall.
    public sealed class ManaBlastFx : Entity
    {
        public Powers owner;
        public PowerAbilityDef def;
        public float damage;
        float age;
        bool fired;
        Vec2 origin, dir;
        static readonly Rgba Blue = Rgba.Hex("3a8cff"), Pale = Rgba.Hex("b8e4ff"), Core = Rgba.Hex("f4fbff");

        public ManaBlastFx() { steps = true; }
        public override float DrawExtent => 260f;

        public override void Step(float dt)
        {
            var pl = map.player;
            age += dt;
            if (!fired)
            {
                if (pl == null || pl.dead) { Remove(); return; }
                // the wind-up: the player plants their feet and the mana gathers
                pos = pl.pos;
                origin = pl.Center() + new Vec2(0, -6);
                dir = pl.aim;
                pl.rootT = Math.Max(pl.rootT, 0.05f);
                if ((int)(age * 40f) % 2 == 0)
                    map.bullets.SparkAt(origin + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * 24f, Pale, 1);
                if (age >= def.windup) Fire();
                return;
            }
            if (age >= def.windup + 0.6f) Remove();
        }

        void Fire()
        {
            fired = true;
            Vec2 a = origin, b = origin + dir * def.range;
            foreach (var e in new List<Entity>(map.entities))
            {
                if (e.removed || !e.hittable || !(e is IFoe foe)) continue;
                Vec2 p = e.pos + new Vec2(0, -4);
                Vec2 d = b - a;
                float t = Mth.Clamp((p - a).Dot(d) / Math.Max(1f, d.LengthSq()), 0f, 1f);
                if (p.DistanceTo(a + d * t) > def.width * 0.5f + e.hitRadius) continue;
                if (!PowerArt.Clear(map, a, p)) continue;
                var info = new HitInfo { hasDir = true, dir = dir, team = "player", hasKnock = true, knock = 120f, hasBrk = true, brk = 40f };
                if (e is Enemy en && !en.IsElite)
                {
                    // gone: through its own death, so loot, experience and kill credit all happen
                    en.TakeDamage((en.MaxHp + en.Hp) * 10f + 1e5f, info);
                    map.bullets.Text(en.pos + new Vec2(0, -30), "MANA", Pale);
                }
                else if (e is Enemy el)
                    owner.Hit(map, el, el.MaxHp * def.eliteFrac + damage, dir, 120f, 40f, false, "", "arcane");
                else
                {
                    // a keeper: a heavy blow, capped, by its own rules (it may still shrug it off)
                    float cap = foe.MaxHp * def.bossCap;
                    e.TakeDamage(Math.Min(damage * 2f, cap), info);
                }
            }
            map.bullets.SparkAt(b, Pale, 30);
            g.Sfx("break", 0.4f);
            g.Sfx("gate", 0.3f, 2f);
            if (map.player != null) map.player.shake = Math.Max(map.player.shake, 5f);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            if (!fired)
            {
                // the gathering: a ring closing on the hands, and the line it will take
                float t = Mth.Clamp(age / def.windup, 0f, 1f);
                float rad = 22f * (1f - t) + 4f;
                for (int i = 0; i < 16; i++)
                {
                    float ang = i * Mth.Tau / 16f + age * 5f;
                    r.Rect(MathF.Round(origin.x + MathF.Cos(ang) * rad), MathF.Round(origin.y + MathF.Sin(ang) * rad), 1, 1, Pale);
                }
                r.Disc(origin.x, origin.y, 2f + 3f * t, 2f + 3f * t, Blue);
                Vec2 end = origin + dir * def.range;
                if ((int)(age * 10f) % 2 == 0) r.Line(origin, end, 1f, Blue.WithA(0.35f + 0.4f * t));
                f.Light(origin, Blue, 30f + 30f * t, 0.6f);
                return;
            }
            float k = 1f - Mth.Clamp((age - def.windup) / 0.6f, 0f, 1f);
            Vec2 b = origin + dir * def.range;
            r.Line(origin, b, def.width * k + 2f, Blue.WithA(0.55f * k));
            r.Line(origin, b, def.width * 0.6f * k + 1f, Pale.WithA(0.8f * k));
            r.Line(origin, b, Math.Max(1f, def.width * 0.2f * k), Core.WithA(k));
            r.Disc(b.x, b.y, 14f * k + 2f, 10f * k + 2f, Pale.WithA(0.7f * k));
            f.Light((origin + b) * 0.5f, Blue, def.range * 0.7f, 0.9f * k);
        }
    }

    /// Beast Charge: whatever the charging player passes through is struck once.
    public sealed class ChargeTrail : Entity
    {
        public Powers owner;
        public Player follow;
        public float damage, life = 0.45f;
        readonly HashSet<int> hit = new HashSet<int>();

        public ChargeTrail() { steps = true; }

        public override void Step(float dt)
        {
            life -= dt;
            if (follow == null || follow.removed || life <= 0f) { Remove(); return; }
            pos = follow.pos;
            foreach (var e in PowerArt.FoesNear(map, follow.Center(), 18f))
                if (hit.Add(e.id))
                {
                    Vec2 d = (e.pos - pos).Normalized();
                    owner.Hit(map, e, damage, d, 160f, 30f, true);
                    if (e is Enemy en) en.Shove(d * 200f);
                }
            map.bullets.SparkAt(pos + new Vec2(0, -6), Rgba.Hex("8fc66b"), 2);
        }

        public override void Draw(Frame f) { }
    }

    /// Arcane Familiars: a wisp of the Mage's element that circles the player and casts.
    public sealed class Wisp : Entity
    {
        public Powers owner;
        public string element = "fire";
        public float damage, angle, life = 20f;
        float castT = 0.8f, age;

        public Wisp() { steps = true; }
        public override float DrawExtent => 40f;

        public override void Step(float dt)
        {
            var pl = map.player;
            life -= dt;
            age += dt;
            if (pl == null || pl.dead || life <= 0f) { map.bullets.SparkAt(pos, PowerArt.Light(g, element), 6); Remove(); return; }
            angle += dt * 2.2f;
            pos = pl.pos + new Vec2(MathF.Cos(angle) * 22f, MathF.Sin(angle) * 12f - 14f);
            castT -= dt;
            if (castT <= 0f)
            {
                var t = Companion.Target(map, pos, 150f);
                castT = t != null ? 1.1f : 0.3f;
                if (t != null)
                {
                    Vec2 d = (t.pos + new Vec2(0, -4) - pos).Normalized();
                    map.Add(new ElementBolt { owner = owner, element = element, damage = damage, pos = pos, vel = d * 340f, life = 0.6f, radius = 2f });
                }
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            var col = PowerArt.Color(g, element);
            Vec2 p = pos.Round();
            float bob = MathF.Round(MathF.Sin(age * 6f));
            r.Disc(p.x, p.y + bob, 2.5f, 2.5f, col);
            r.Rect(p.x - 1, p.y + bob - 1, 1, 1, PowerArt.Light(g, element));
            r.Rect(p.x, p.y + bob + 3, 1, 1, col.WithA(0.5f));
            f.Light(p, col, 20f, 0.45f);
        }
    }
}
