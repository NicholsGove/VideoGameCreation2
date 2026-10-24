// What every floor boss shares: health, phases, the break meter, dying
// exactly once, and a kit to build fights from (movement inside the arena,
// shots, ground zones, summoned things, a sprite that plays animations).
// What makes a boss itself (how it moves, what it throws, what its arena
// does) lives in its own class, one file per boss.
//
// The rules a boss class must keep (see Docs/BOSS_GUIDE.md):
//   * every attack is announced: a wind-up animation, a ground zone, a
//     line, a sound. Nothing hurts without warning.
//   * damage numbers are written for floor 1 and passed through Dmg().
//   * anything the boss creates is tagged so it is cleaned up when it dies
//     (zones made with the helpers here are; entities go through Spawn()).
//   * never change the world from inside TakeDamage: use map.Defer.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public abstract class BossBase : Entity, IFoe
    {
        public float Hp => hp;
        public float MaxHp => maxHp;
        public bool IsBoss => true;
        public bool IsElite => false;
        public float Armor => 0f;

        public BossDef def;
        public float hp = 1f, maxHp = 1f;
        public int phase = 1;
        public bool active, dying;
        public float brk, stunT;
        public Vec2 facing = Vec2.Down;
        public string state = "sleep";
        protected float stateT, flash, clock;
        protected float bodyY = 12f, bodyR = 22f;      // the solid body: height above the ground point, radius
        public float BodyRadius => bodyR;
        protected bool breakable = true;               // fills a break meter and can be staggered
        protected SpriteAnim spr;                      // the boss's own sheet, when it has one
        protected Rgba accent = Rgba.Hex("f4b14b");    // the boss's colour: text, sparks, the banner
        float dyingT;

        protected BossBase()
        {
            steps = true;
            hittable = true;
            isEnemy = true;
        }

        public Floor floor => (Floor)map;
        public Difficulty Diff => floor.Diff;
        public int PhaseCount => def.phases.Count + 1;
        public override float DrawExtent => 340f;
        public Vec2 BodyCenter() => pos + new Vec2(0, -bodyY);

        /// Damage numbers in boss code are written for floor 1; this scales
        /// them for the floor the boss is actually on.
        protected float Dmg(float baseDamage) => baseDamage * Diff.bossDamage;
        /// Shorten a wait as the floor's bosses get quicker.
        protected float Wait(float seconds) => seconds / Diff.bossHaste;

        public override void Start()
        {
            maxHp = def.hp * Diff.bossHp * (1f + 0.6f * (g.PartySize - 1));
            hp = maxHp;
            hitRadius = def.radius;
            if (!string.IsNullOrEmpty(def.color)) accent = Rgba.Hex(def.color);
            if (g.Art.bosses.TryGetValue(string.IsNullOrEmpty(def.art) ? def.id : def.art, out var art)) spr = new SpriteAnim(art, "idle");
            body = Collider.Circle(pos.x, pos.y - bodyY, bodyR, Collider.Enemy, this);
            map.physics.AddDynamic(body);
            OnStart();
        }

        protected virtual void OnStart() { }

        /// Furnish the arena before the fight (cover, hazards, machinery).
        /// Called once while the floor is being built.
        public virtual void BuildArena() { }

        /// The fight begins.
        public virtual void Activate()
        {
            active = true;
            state = "idle";
            stateT = 1.6f;
            g.Sfx("roar");
        }

        public void Teleport(Vec2 p)
        {
            pos = p;
            body.x = p.x;
            body.y = p.y - bodyY;
        }

        public sealed override void Step(float dt)
        {
            if (dying)
            {
                DyingStep(dt);
                return;
            }
            if (!active) return;
            var pl = map.player;
            if (pl == null || pl.dead) return;
            clock += dt;
            flash = Math.Max(0f, flash - dt);
            Tick(dt);
            if (stunT > 0f)
            {
                stunT -= dt;
                if (stunT <= 0f) OnStunEnd();
                return;
            }
            Fight(dt, pl);
        }

        /// Runs every tick of the fight, stunned or not (animation clocks).
        protected virtual void Tick(float dt)
        {
            if (spr != null) spr.Step(dt);
        }

        /// One tick of the fight.
        protected abstract void Fight(float dt, Player pl);

        protected virtual void OnStunEnd()
        {
            state = "idle";
            stateT = 0.5f;
        }

        /// A multiplier for a hit, for weak points and armoured sides.
        /// Return 0 to shrug the hit off entirely.
        protected virtual float DamageMult(HitInfo info) => 1f;
        /// A new phase has begun (2, 3, ...).
        protected virtual void OnPhase(int p) { }
        /// The boss is dead. Runs once, after its death throes: leave the
        /// remains. The default leaves the prop "<id>_remains" if the art has one.
        public virtual void OnDefeated()
        {
            if (g.Art.HasProp(def.id + "_remains")) map.AddPropAt("remains", pos, new PropData { pid = def.id + "_remains" });
        }

        public void Stun(float t, string msg)
        {
            stunT = t;
            state = "stunned";
            g.Sfx("break");
            if (!string.IsNullOrEmpty(msg)) map.bullets.Text(pos + new Vec2(0, -TextHeight), msg, Rgba.Hex("f7d16d"));
            OnStunned();
        }

        protected virtual void OnStunned() { }

        float staggerCd;

        /// A short stagger from a class power. A keeper is never disabled for
        /// long: never while dying or already stunned, only if it can be broken
        /// at all, and at most once every eight seconds.
        public bool Stagger(float seconds)
        {
            if (!active || dying || hp <= 0f || stunT > 0f || !breakable || clock < staggerCd) return false;
            staggerCd = clock + 8f;
            Stun(Math.Min(seconds, 2f), "STAGGERED");
            return true;
        }
        protected virtual float TextHeight => 100f;
        /// What a hit is multiplied by while the boss is stunned.
        protected virtual float StunMult => 2f;
        /// What floats up when the break meter fills.
        protected virtual string BrokenText => "BROKEN: it is wide open!";
        /// How far the view leans from the player toward the boss during
        /// the fight, so a tall or distant boss stays on screen.
        public virtual Vec2 CameraLean(Player pl)
        {
            Vec2 d = (BodyCenter() - pl.pos) * 0.22f;
            float len = d.Length();
            return len > 40f ? d * (40f / len) : d;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (hp <= 0f || !active || dying) return;
            float mult = stunT > 0f ? StunMult : DamageMult(info);
            // its element in this phase (never below the boss floor, so never immune)
            float em = g.Data.elements.ForBoss(def.id, phase, info.element);
            if (em != 1f && mult > 0f)
            {
                mult *= em;
                g.Discover(def.id + "@" + phase, info.element, em, BodyCenter() + new Vec2(0, -TextHeight * 0.9f));
            }
            if (mult <= 0f)
            {
                map.bullets.Text(BodyCenter() + new Vec2(g.Rnd.Range(-12f, 12f), -TextHeight * 0.6f), "no effect", Rgba.Hex("b7a693"));
                return;
            }
            // armor penetration wears down an armoured side (a multiplier below 1), never a weak point
            if (mult > 0f && mult < 1f && info.pen > 0f) mult = Mth.Lerp(mult, 1f, Mth.Clamp(info.pen, 0f, 1f));
            float a = amount * mult;
            hp -= a;
            flash = 0.08f;
            if (spr != null) spr.flash = 0.08f;
            // a stunned boss is already open: the meter only fills while it is fighting
            if (breakable && !info.dot && stunT <= 0f)
            {
                brk += (info.hasBrk ? info.brk : 2f) * 0.9f;
                if (brk >= 100f)
                {
                    brk = 0f;
                    Stun(3f, BrokenText);
                }
            }
            if (!info.dot || g.Rnd.Chance(0.1f))
                map.bullets.Text(BodyCenter() + new Vec2(g.Rnd.Range(-16f, 16f), -TextHeight * 0.6f), Mth.RoundToInt(Math.Max(1f, a)) + (mult > 1f || info.crit ? "!" : ""), info.crit ? Rgba.Hex("f2643a") : mult <= 1f ? Rgba.Hex("fbf9f2") : Rgba.Hex("f4b14b"));
            if (!info.dot) g.Sfx("hit", 0.8f, -4f);
            CheckPhases();
            if (hp <= 0f) Die();
        }

        void CheckPhases()
        {
            float frac = hp / maxHp;
            while (phase <= def.phases.Count && frac <= def.phases[phase - 1] && hp > 0f)
            {
                phase++;
                g.Sfx("roar", 0.9f + 0.15f * phase);
                OnPhase(phase);
            }
        }

        /// For tests: move to the phase the current health calls for.
        public void DebugPhaseCheck() { if (active && !dying) CheckPhases(); }
        /// For tests: die now, the same way a killing blow would.
        public void DebugKill() { if (!dying) Die(); }

        /// Dying happens once. The boss stops, everything it made is swept
        /// away, it comes apart for a moment, and only then (after the step,
        /// see MapBase.Defer) does the floor hand out rewards and open the
        /// exit. Bosses with their own idea of when they are dead (twins,
        /// swarms) call this themselves.
        protected void Die()
        {
            if (dying) return;
            hp = 0f;
            dying = true;
            active = false;
            hittable = false;
            dyingT = 1.5f;
            stunT = 0f;
            g.Sfx("kill", 0.5f);
            g.Sfx("roar", 0.6f);
            g.Rumble(0.8f, 0.8f, 0.7f);
            g.Music.Sting("victory");
            map.bullets.ClearEnemyShots();
            map.zones.Clear("boss");
            var pl = map.player;
            if (pl != null) pl.invuln = Math.Max(pl.invuln, dyingT + 0.6f);
            if (spr != null && spr.Has("death")) spr.Play("death", true);
            map.Defer(() =>
            {
                foreach (var e in map.entities)
                    if (!e.removed && e.group == "boss_add") e.Remove();
            });
            OnDying();
        }

        /// The death throes have begun (1.5 seconds before OnDefeated).
        protected virtual void OnDying() { }
        /// Every tick of the death throes.
        protected virtual void DyingTick(float dt) { }

        void DyingStep(float dt)
        {
            if (dyingT <= 0f) return;
            clock += dt;
            if (spr != null) spr.Step(dt);
            DyingTick(dt);
            float before = dyingT;
            dyingT -= dt;
            // it comes apart: bursts that quicken, and a shudder
            float rate = Mth.Lerp(18f, 5f, Mth.Clamp(dyingT / 1.5f, 0f, 1f));
            if ((int)(before * rate) != (int)(dyingT * rate))
            {
                Vec2 at = BodyCenter() + new Vec2(g.Rnd.Range(-bodyR, bodyR), g.Rnd.Range(-bodyR * 1.4f, bodyR * 0.6f));
                map.bullets.SparkAt(at, g.Rnd.Chance(0.5f) ? accent : Rgba.Hex("fbf9f2"), 10);
                flash = 0.06f;
                if (spr != null) spr.flash = 0.06f;
                g.Sfx("hit", 0.6f + g.Rnd.Float() * 0.5f, -8f);
                Shake(2f);
            }
            if (dyingT <= 0f)
            {
                map.bullets.SparkAt(BodyCenter(), accent, 60);
                map.bullets.SparkAt(BodyCenter(), Rgba.Hex("fbf9f2"), 30);
                Shake(6f);
                g.Sfx("break", 0.7f);
                var fl = floor;
                map.Defer(() => fl.OnBossDefeated(this));
            }
        }

        // ------------------------------------------------------------ the kit: space

        /// The fenced field, in world units, a little inside the fence.
        public RectF ArenaBox => floor.ArenaBox;

        public Vec2 ArenaCenter => ArenaBox.Center;

        /// A random point in the arena, `margin` away from the fence.
        protected Vec2 ArenaPoint(float margin = 40f)
        {
            var b = ArenaBox;
            return new Vec2(g.Rnd.Range(b.x + margin, b.Right - margin), g.Rnd.Range(b.y + margin, b.Bottom - margin));
        }

        /// A random arena point at least `minFromPlayer` from the player.
        protected Vec2 ArenaPointAwayFrom(Vec2 p, float minDist, float margin = 40f)
        {
            Vec2 best = ArenaPoint(margin);
            for (int i = 0; i < 12; i++)
            {
                if (best.DistanceTo(p) >= minDist) break;
                best = ArenaPoint(margin);
            }
            return best;
        }

        protected Vec2 ClampToArena(Vec2 p, float margin = 24f)
        {
            var b = ArenaBox;
            return new Vec2(Mth.Clamp(p.x, b.x + margin, b.Right - margin), Mth.Clamp(p.y, b.y + margin, b.Bottom - margin));
        }

        protected Vec2 ToPlayer(Player pl) => pl.Center() - BodyCenter();
        protected float DistTo(Player pl) => ToPlayer(pl).Length();

        /// Walk, pushed back by walls. Returns what was bumped into, if anything.
        protected Collider Slide(Vec2 motion)
        {
            Vec2 c = map.physics.Move(new Vec2(body.x, body.y), body.r, motion, Collider.Solid, body, out var hit);
            body.x = c.x;
            body.y = c.y;
            pos = c + new Vec2(0, bodyY);
            return hit;
        }

        /// Walk toward a point. Returns true when it has arrived.
        protected bool MoveToward(Vec2 target, float speed, float dt, float arrive = 4f)
        {
            speed *= Diff.bossSpeed;          // keepers grow quicker with the floor and the player
            Vec2 to = target - pos;
            float d = to.Length();
            if (d <= arrive) return true;
            Vec2 dir = to / d;
            Slide(dir * Math.Min(d, speed * dt));
            Face(dir);
            return false;
        }

        /// Turn to face a direction (the sprite is drawn facing right and mirrored).
        protected void Face(Vec2 dir)
        {
            if (dir.LengthSq() < 0.0001f) return;
            facing = dir.Normalized();
            if (spr != null && Math.Abs(dir.x) > 0.05f) spr.flip = dir.x < 0f;
        }

        protected void Go(string newState, float time = 0f)
        {
            state = newState;
            stateT = time;
        }

        /// Solid and hittable, or neither (burrowed, leaping, out of the world).
        protected void SetPresent(bool present)
        {
            hittable = present;
            body.enabled = present;
        }

        protected void Shake(float amount)
        {
            if (map.player != null) map.player.shake = Math.Max(map.player.shake, amount);
        }

        /// Hurt the player for standing against the boss. Call every tick
        /// while the body itself is dangerous (a charge, a spin).
        protected bool Touch(Player pl, float radius, float damage, Vec2 pushDir)
        {
            if (pl.invuln > 0f || DistTo(pl) > radius) return false;
            pl.TakeDamage(Dmg(damage), new HitInfo { hasDir = true, dir = pushDir.LengthSq() > 0.001f ? pushDir.Normalized() : ToPlayer(pl).Normalized() });
            return true;
        }

        // ------------------------------------------------------------ the kit: shots

        protected void Shoot(Vec2 from, Vec2 dir, float speed, float damage, float range, Rgba color, float radius = 2f)
        {
            map.bullets.Fire(from, dir * speed, Dmg(damage), range, false, color, 2f, 30f, radius, true);
        }

        /// A shot with every option (curve, speed-up, homing, weave). The
        /// damage in `s.dmg` is written for floor 1 and scaled here.
        protected void ShootEx(Bullets.Shot s)
        {
            s.dmg = Dmg(s.dmg);
            s.fromPlayer = false;
            s.pellet = true;
            if (s.radius <= 0f) s.radius = 2f;
            if (s.left <= 0f) s.left = 300f;
            map.bullets.Fire(s);
        }

        /// A ring of shots in every direction.
        protected void Radial(int n, float speed, float damage, float range, Rgba color, float offset = 0f, float fromRadius = 26f)
        {
            for (int i = 0; i < n; i++)
            {
                Vec2 d = Vec2.FromAngle(offset + Mth.Tau * i / n);
                Shoot(BodyCenter() + d * fromRadius, d, speed, damage, range, color);
            }
        }

        /// A spread of shots around a direction.
        protected void Fan(Vec2 dir, int n, float spreadDeg, float speed, float damage, float range, Rgba color, float fromRadius = 26f)
        {
            float spread = Mth.DegToRad(spreadDeg);
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0f : (float)i / (n - 1) - 0.5f;
                Vec2 d = dir.Rotated(t * spread);
                Shoot(BodyCenter() + d * fromRadius, d, speed, damage, range, color);
            }
        }

        // ------------------------------------------------------------ the kit: ground zones

        /// A marked circle that goes off after `warn` seconds.
        protected Zone Blast(Vec2 at, float radius, float warn, float damage, Rgba? color = null)
        {
            return map.zones.Blast(at, radius, Wait(warn), Dmg(damage), color ?? accent, "boss");
        }

        /// A marked lane from a to b that is swept after `warn` seconds.
        protected Zone Lane(Vec2 a, Vec2 b, float width, float warn, float damage, Rgba? color = null)
        {
            return map.zones.Lane(a, b, width, Wait(warn), Dmg(damage), color ?? accent, "boss");
        }

        /// A ring rolling outward. Leave a gap to step through, or make the
        /// player roll through it.
        protected Zone Wave(Vec2 at, float startRadius, float speed, float seconds, float damage, Rgba? color = null, float gapAngle = 0f, float gapWidth = 0f)
        {
            return map.zones.Wave(at, startRadius, speed, seconds, Dmg(damage), color ?? accent, gapAngle, gapWidth, "boss");
        }

        /// Something left on the ground: hurts each second, and may slow.
        protected Zone Pool(Vec2 at, float radius, float seconds, float dps, Rgba? color = null, float slow = 1f, float warn = 0.6f)
        {
            return map.zones.Pool(at, radius, seconds, Dmg(dps), color ?? accent, slow, warn, "boss");
        }

        // ------------------------------------------------------------ the kit: company

        protected Enemy Summon(string enemyId, Vec2 at, bool elite = false)
        {
            if (!g.Data.enemies.ContainsKey(enemyId)) enemyId = "husk_shambler";
            var e = map.SpawnEnemy(enemyId, at, elite, false, true);
            e.group = "boss_add";
            return e;
        }

        /// Add something of the boss's own (a decoy, a pillar, a part). It
        /// is removed with the boss.
        protected T Spawn<T>(T e, Vec2 at) where T : Entity
        {
            e.pos = at;
            e.group = "boss_add";
            return map.Add(e);
        }

        protected int Adds() => map.CountGroup("boss_add");

        protected void Say(string text) { map.bullets.Text(pos + new Vec2(0, -TextHeight), text, accent); }

        // ------------------------------------------------------------ drawing

        /// The default picture: a shadow, the sprite, and stars when stunned.
        /// Bosses with more to show override this and call the pieces.
        public override void Draw(Frame f)
        {
            DrawShadow(f, bodyR * 1.25f);
            DrawSprite(f);
            DrawStun(f);
        }

        protected void DrawShadow(Frame f, float halfWidth, float dy = 0f)
        {
            Vec2 p = pos.Round();
            float h = MathF.Round(halfWidth * 0.36f);
            f.world.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = p.x - halfWidth, y = p.y + dy - h, w = halfWidth * 2, h = h * 2, tint = Rgba.White });
        }

        protected void DrawSprite(Frame f, float dx = 0f, float dy = 0f)
        {
            if (spr == null) return;
            float jx = stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;     // a stunned boss shudders
            spr.Draw(f.world, pos, dx + jx, dy);
        }

        protected void DrawStun(Frame f)
        {
            if (stunT <= 0f) return;
            var r = f.world;
            r.layer = Layers.EntityUi;
            r.key = 0;
            Vec2 p = pos.Round();
            for (int i = 0; i < 4; i++)
            {
                float ang = clock * 5f + i * Mth.Tau / 4f;
                r.Ui("pip_on", MathF.Round(p.x + MathF.Cos(ang) * 22f - 2f), MathF.Round(p.y - TextHeight + 8f + MathF.Sin(ang) * 5f - 2f));
            }
        }
    }

    /// A piece of a boss that can be hit on its own: a head, a segment, a
    /// twin, a pillar it hides behind. By default a hit on a part is a hit
    /// on the boss, scaled by `mult`; set `onHit` to decide otherwise.
    public class BossPart : Entity, IFoe
    {
        public float Hp => owner != null ? owner.hp : 0f;
        public float MaxHp => owner != null ? owner.maxHp : 1f;
        public bool IsBoss => true;
        public bool IsElite => false;
        public float Armor => 0f;

        public BossBase owner;
        public float radius = 14f, height = 10f, mult = 1f;
        public bool solid = true;
        public SpriteAnim spr;
        public string prop = "";          // a prop to draw instead of a sprite
        public int propFrame;
        public bool flip;
        public float flash;
        /// Return false to swallow the hit (shown as "no effect").
        public Func<BossPart, float, HitInfo, bool> onHit;

        public BossPart(BossBase owner)
        {
            this.owner = owner;
            hittable = true;
            isEnemy = true;
            steps = true;
            group = "boss_add";
        }

        public override float DrawExtent => 160f;

        public override void Start()
        {
            hitRadius = radius;
            if (solid)
            {
                body = Collider.Circle(pos.x, pos.y - height, radius, Collider.Enemy, this);
                map.physics.AddDynamic(body);
            }
        }

        public void MoveTo(Vec2 p)
        {
            pos = p;
            if (body != null)
            {
                body.x = p.x;
                body.y = p.y - height;
            }
        }

        public override void Step(float dt)
        {
            flash = Math.Max(0f, flash - dt);
            if (spr != null) spr.Step(dt);
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (owner == null || owner.removed || owner.dying || !owner.active) return;
            if (onHit != null && !onHit(this, amount, info))
            {
                if (!info.dot) map.bullets.Text(pos + new Vec2(0, -height - radius - 8), "no effect", Rgba.Hex("b7a693"));
                return;
            }
            flash = 0.08f;
            if (spr != null) spr.flash = 0.08f;
            if (mult > 0f) owner.TakeDamage(amount * mult, info);
        }

        public override void Draw(Frame f)
        {
            if (spr != null)
            {
                spr.flip = flip;
                spr.Draw(f.world, pos);
            }
            else if (prop != "") f.world.Prop(prop, pos.x, pos.y, propFrame, flip, flash > 0f ? new Rgba(1.6f, 1.6f, 1.6f) : Rgba.White);
        }
    }
}
