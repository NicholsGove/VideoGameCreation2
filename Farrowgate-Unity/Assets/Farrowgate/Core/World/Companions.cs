// Things that fight beside the player: the Tin Wasp, the Straw Sentry and
// the Regrown Twin. They have no health and cannot be hit; they fire
// ordinary player shots, which go through Combat like the player's own, so
// their damage follows the player's gun and stats.
using System;

namespace Farrowgate
{
    public static class Companion
    {
        /// The nearest thing worth shooting within `range` of a point.
        public static Entity Target(MapBase map, Vec2 from, float range)
        {
            Entity best = null;
            float bestD = range * range;
            foreach (var e in map.entities)
            {
                if (e.removed || !e.hittable || !e.isEnemy || !(e is IFoe)) continue;
                if (e is Enemy en && en.lurking) continue;
                float d = e.pos.DistanceSqTo(from);
                if (d < bestD)
                {
                    bestD = d;
                    best = e;
                }
            }
            return best;
        }

        /// One shot from a companion: a fraction of the player's gun.
        public static void Fire(Entity self, Vec2 from, Entity target, float frac, Rgba color, float speed = 420f)
        {
            var g = self.g;
            var P = g.P;
            var gun = (g.Local != null ? g.Local.CurrentGun() : null) ?? P.Gun(0);
            float dmg = gun != null ? P.GunDamage(gun) * Math.Max(1, (int)MathF.Sqrt(g.Data.weapons[gun.id].pellets)) : 10f;
            Vec2 dir = (target.pos + new Vec2(0, -4) - from).Normalized();
            self.map.bullets.Fire(new Bullets.Shot
            {
                pos = from, vel = dir * speed, dmg = dmg * frac, left = 220f, fromPlayer = true, color = color,
                brk = 1f, knock = 10f, radius = 1.5f, gun = true, owner = self.id,
            });
        }
    }

    /// A clockwork wasp that circles the player and stings the nearest
    /// enemy once a second.
    public sealed class Wasp : Entity
    {
        float clock, fireT = 0.6f;
        bool flip;

        public Wasp() { steps = true; }

        public override float DrawExtent => 40f;

        public override void Step(float dt)
        {
            var pl = map.player;
            if (pl == null || pl.dead || g.P.AbilityLevel("tin_wasp") <= 0)
            {
                Remove();
                return;
            }
            clock += dt;
            // wide enough to circle the shoulders instead of crossing the chest
            Vec2 want = pl.pos + new Vec2(MathF.Cos(clock * 1.7f) * 27f, MathF.Sin(clock * 1.7f) * 9f);
            Vec2 was = pos;
            pos = pos.Lerp(want, Math.Min(1f, 7f * dt));
            if (Math.Abs(pos.x - was.x) > 0.05f) flip = pos.x < was.x;
            fireT -= dt;
            if (fireT > 0f) return;
            var t = Companion.Target(map, pos, 150f);
            if (t == null)
            {
                fireT = 0.2f;
                return;
            }
            int lv = g.P.AbilityLevel("tin_wasp");
            Companion.Fire(this, pos + new Vec2(0, 4), t, g.Data.abilities["tin_wasp"].A(lv), Rgba.Hex("f7d16d"));
            flip = t.pos.x < pos.x;
            fireT = 1f;
            g.Sfx("shot", 2f, -12f);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            float bob = MathF.Round(MathF.Sin(clock * 9f));
            r.Sprite(g.Art.Shadows, 0, 0, 12, 5, p.x, p.y, 6, 2);
            if (g.Art.HasProp("ab_wasp"))
            {
                int frames = Math.Max(1, g.Art.Prop("ab_wasp").frames);
                r.Prop("ab_wasp", p.x, p.y - 30 + bob, (int)(clock * 18f) % frames, flip);
            }
            else
            {
                // until its sprite is drawn: a brass body and two wing flickers
                float y = p.y - 24 + bob;
                r.Rect(p.x - 3, y, 6, 3, Rgba.Hex("d6a53a"));
                r.Rect(p.x - 3, y + 1, 6, 1, Rgba.Hex("17111b"));
                if ((int)(clock * 18f) % 2 == 0) r.Rect(p.x - 5, y - 2, 4, 2, Rgba.Hex("fbf9f2").WithA(0.7f));
                else r.Rect(p.x + 1, y - 2, 4, 2, Rgba.Hex("fbf9f2").WithA(0.7f));
            }
            f.Light(p + new Vec2(0, -22), Rgba.Hex("f7d16d"), 16f, 0.35f);
        }
    }

    /// A scarecrow planted where the player stood. It shoots what comes near
    /// until its time runs out.
    public sealed class Sentry : Entity
    {
        public float life = 12f, frac = 0.5f;
        float fireT = 0.4f, clock, recoil;
        bool flip;

        public Sentry() { steps = true; }

        public override void Step(float dt)
        {
            clock += dt;
            life -= dt;
            recoil = Math.Max(0f, recoil - dt);
            if (life <= 0f)
            {
                map.bullets.SparkAt(pos + new Vec2(0, -12), Rgba.Hex("d9b45a"), 14);
                Remove();
                return;
            }
            fireT -= dt;
            if (fireT > 0f) return;
            var t = Companion.Target(map, pos, 150f);
            if (t == null)
            {
                fireT = 0.15f;
                return;
            }
            flip = t.pos.x < pos.x;
            Companion.Fire(this, pos + new Vec2(flip ? -6 : 6, -6), t, frac, Rgba.Hex("f4b14b"));
            fireT = 0.5f;
            recoil = 0.08f;
            g.Sfx("shot", 1.3f, -9f);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            r.Sprite(g.Art.Shadows, 14, 0, 18, 7, p.x, p.y, 9, 3);
            bool fading = life < 2f && (int)(life * 8f) % 2 == 0;
            if (g.Art.HasProp("ab_sentry"))
            {
                int frames = Math.Max(1, g.Art.Prop("ab_sentry").frames);
                int fr = recoil > 0f && frames > 1 ? 1 : 0;
                r.Prop("ab_sentry", p.x, p.y, fr, flip, fading ? new Rgba(1, 1, 1, 0.5f) : Rgba.White);
            }
            else if (g.Art.HasProp("tallyman_post")) r.Prop("tallyman_post", p.x, p.y, 0, flip);
            else
            {
                var a = fading ? 0.5f : 1f;
                r.Rect(p.x - 1, p.y - 24, 2, 24, Rgba.Hex("7a5a3e").WithA(a));
                r.Rect(p.x - 8, p.y - 19, 16, 2, Rgba.Hex("7a5a3e").WithA(a));
                r.Rect(p.x - 4, p.y - 28, 8, 7, Rgba.Hex("d9b45a").WithA(a));
            }
        }
    }

    /// A second player, grown by the Rootbed. It keeps close, fires the
    /// player's gun at whatever is nearest, and cannot be harmed.
    public sealed class Twin : Entity
    {
        CharAnim sprite;
        float fireT = 0.5f, shotT = 9f;
        Vec2 aim = Vec2.Right;

        public Twin() { steps = true; }

        public override void Start()
        {
            sprite = new CharAnim(g.Art) { tint = new Rgba(0.55f, 0.95f, 0.9f), alpha = 0.9f };
        }

        public override void Step(float dt)
        {
            var pl = map.player;
            if (pl == null || pl.dead || g.P.AbilityLevel("regrown_twin") <= 0)
            {
                Remove();
                return;
            }
            // half a step behind and to one side
            Vec2 want = pl.pos + new Vec2(pl.aim.x >= 0f ? -17f : 17f, 7f);
            Vec2 to = want - pos;
            float d = to.Length();
            bool moving = d > 3f;
            if (d > 220f) pos = want;                           // left behind by a blink or a door
            else if (moving) pos += to / d * Math.Min(d, (d > 40f ? 150f : 90f) * dt);
            shotT += dt;
            fireT -= dt;
            var gun = pl.CurrentGun() ?? g.P.Gun(0);
            var t = Companion.Target(map, pos, 170f);
            if (t != null)
            {
                aim = (t.pos - pos).Normalized();
                if (fireT <= 0f && gun != null)
                {
                    var def = g.Data.weapons[gun.id];
                    int lv = g.P.AbilityLevel("regrown_twin");
                    Companion.Fire(this, pos + new Vec2(0, -4) + aim * 9f, t, g.Data.abilities["regrown_twin"].A(lv), Rgba.Hex("4fc7b4"), def.projectileSpeed);
                    fireT = Math.Max(0.18f, 1.25f / def.fireRate);
                    shotT = 0f;
                    g.Sfx(def.sound, 1.25f, -10f);
                }
            }
            else if (moving) aim = to.Normalized();
            sprite.look = g.P.appearance;
            sprite.armor = g.P.armor;
            sprite.Face(aim);
            sprite.speedScale = 1f;
            sprite.Play(moving ? "walk_gun" : shotT < 0.14f ? "shoot" : "idle_gun");
            sprite.Step(dt);
            if (gun != null)
            {
                var ga = g.Art.GunFor(g.Data, gun.id);
                sprite.HoldWeapon(ga.row, shotT < 0.05f ? 1 : 0, ga.pivotX, ga.pivotY, aim.Angle(), sprite.dir == 2);
            }
        }

        public override void Draw(Frame f)
        {
            if (sprite == null) return;
            sprite.Draw(f.world, pos);
            f.Light(pos + new Vec2(0, -14), Rgba.Hex("4fc7b4"), 30f, 0.35f);
        }
    }
}
