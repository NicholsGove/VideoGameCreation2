// A Summoner's companion: a beast with health, a lifetime and a mind of its
// own. It follows the player, picks a target, fights it, comes back when
// there is nothing left, and is never lost: if it falls too far behind or
// gets stuck it bounds back to the player's side.
//
// What it is (health, speed, reach, its trait) comes from its species and
// evolution stage in data/powers.json. Its hits go through Combat as a
// companion's, so the player's companion stats and the usual boss rules
// apply. It goes when its time is up, when it falls, or when the floor is
// left (the map is cleared), and it tells Powers so the cooldown can start.
using System;

namespace Farrowgate
{
    public sealed class Summon : Entity
    {
        public readonly Powers owner;
        public readonly string species;
        public readonly bool isDragon, isLesser;
        public SummonStage stage;
        public float life, maxLife, hp, maxHp, taunt;
        /// The player's order: "follow" (its own judgement), "attack" (one
        /// chosen foe until it falls), "guard" (hold a spot and fight only
        /// near it) or "return" (come back now, then follow).
        public string order = "follow";
        public Vec2 guardAt;
        public Entity Target => target;
        Entity target;
        float attackCd, retargetT, enrageT, stuckT, clock, hurtFlash, abilityT;
        Vec2 lastPos, rushTo;
        bool rushing, faceLeft, gone;
        EnemyArt art;
        string anim = "idle";
        float animT;

        public Summon(Powers owner, string species, float life, bool lesser = false)
        {
            this.owner = owner;
            this.species = species;
            isDragon = species == "dragon";
            isLesser = lesser;
            this.life = maxLife = life;
            steps = true;
        }

        public string Name => isLesser ? "Lesser " + stage.name : stage.name;
        public bool Flying => stage.flying;
        public override float DrawExtent => isDragon ? 120f : 60f;

        public override void Start()
        {
            stage = owner.StageOf(species);
            float boost = 1f + g.P.St[Stat.SummonDamage] * 0.5f;          // the Summoner's passive makes them hardier too
            maxHp = hp = stage.hp * (isLesser ? 0.5f : 1f) * boost * (1f + 0.05f * (g.P.level - 1) + 0.6f * g.P.tier) * (isDragon ? 1f : owner.B("summon_call", "hp", 1f));
            taunt = isLesser ? 0f : stage.taunt * (isDragon ? 1f : owner.B("summon_call", "taunt", 1f));
            hitRadius = isDragon ? 14f : 7f;
            art = g.Art.enemies.TryGetValue(stage.sheet, out var a) ? a : null;
            if (art == null) g.Report("art for companion '" + stage.sheet + "'", new System.Collections.Generic.KeyNotFoundException(stage.sheet));
            lastPos = pos;
            abilityT = 6f;
            map.bullets.SparkAt(pos + new Vec2(0, -6), Rgba.Hex("8fc66b"), isDragon ? 40 : 16);
        }

        float Damage => stage.damage * (isLesser ? 0.5f : 1f) * (enrageT > 0f ? 1.5f : 1f) * (1f + 0.05f * (g.P.level - 1) + 0.6f * g.P.tier) * (isDragon ? 1f : owner.B("summon_call", "damage", 1f));

        public void Heal(float frac) { hp = Math.Min(maxHp, hp + maxHp * frac); }
        public void Enrage(float t) { enrageT = Math.Max(enrageT, t); }
        public void Rush(Vec2 to) { rushTo = to; rushing = true; }

        /// Give an order. "attack" needs a foe; its special trait is used at once if it is ready.
        public void Order(string o, Entity foe = null)
        {
            order = o;
            rushing = false;
            switch (o)
            {
                case "attack":
                    target = foe;
                    if (abilityT <= 4.5f) abilityT = 0f;      // its special, if half its wait is over
                    break;
                case "guard":
                    guardAt = map.player != null ? map.player.pos : pos;
                    target = null;
                    break;
                case "return":
                    target = null;
                    break;
            }
            map.bullets.SparkAt(pos + new Vec2(0, -10), Rgba.Hex("f7d16d"), 6);
        }

        /// Gone: its time ran out, it fell, or it was dismissed.
        public void Despawn()
        {
            if (gone) return;
            gone = true;
            map.bullets.SparkAt(pos + new Vec2(0, -6), Rgba.Hex("8fc66b"), 14);
            owner.OnSummonGone(this);
            Remove();
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (gone || hp <= 0f) return;
            if (stage.dodge > 0f && !info.dot && g.Rnd.Chance(stage.dodge))
            {
                map.bullets.Text(pos + new Vec2(0, -24), "dodged", Rgba.Hex("9fd6e8"));
                return;
            }
            hp -= amount;
            hurtFlash = 0.1f;
            if (hp <= 0f)
            {
                g.Toast(Name + " has fallen.");
                Despawn();
            }
        }

        public override void Step(float dt)
        {
            var pl = map.player;
            if (gone) return;
            if (pl == null || pl.dead) { Despawn(); return; }
            clock += dt;
            life -= dt;
            enrageT = Math.Max(0f, enrageT - dt);
            hurtFlash = Math.Max(0f, hurtFlash - dt);
            attackCd -= dt * (enrageT > 0f ? 1.5f : 1f) * (isDragon ? 1f : owner.B("summon_call", "rate", 1f));
            if (life <= 0f) { Despawn(); return; }

            // never lost: too far from the player, it bounds back
            if (pos.DistanceTo(pl.pos) > owner.D.leash)
            {
                Blink(pl.pos + new Vec2(g.Rnd.Range(-20f, 20f), 10f));
                target = null;
            }
            // a dead or vanished target is let go at once (an attack order is done with it)
            if (target != null && (target.removed || !target.hittable || (target is IFoe tf && tf.Hp <= 0f)))
            {
                target = null;
                if (order == "attack") order = "follow";
            }
            if (order == "attack" && target == null) order = "follow";
            if (order == "return" && pos.DistanceTo(pl.pos) < 36f) order = "follow";
            retargetT -= dt;
            if ((target == null || retargetT <= 0f) && order != "attack" && order != "return")
            {
                retargetT = 0.5f;
                Vec2 from = order == "guard" ? guardAt : pos;
                var t = Companion.Target(map, from, order == "guard" ? 110f : isDragon ? 220f : stage.flying ? 200f : 170f);
                if (t != null && t.pos.DistanceTo(pl.pos) < owner.D.leash * 0.8f) target = t;
                else if (order == "guard") target = null;
            }

            Vec2 goal;
            float speed = stage.speed * (enrageT > 0f ? 1.3f : 1f) * (isDragon ? 1f : owner.B("summon_call", "speed", 1f));
            if (rushing)
            {
                goal = rushTo;
                speed *= 2.4f;
                if (pos.DistanceTo(rushTo) < 8f) rushing = false;
            }
            else if (target != null)
            {
                float want = stage.range * (stage.range > 60f ? 0.8f : 0.6f);
                Vec2 tp = target.pos;
                goal = pos.DistanceTo(tp) > want ? tp : pos;
                if (pos.DistanceTo(tp) <= stage.range + target.hitRadius + 4f && attackCd <= 0f) Attack(target);
            }
            else if (order == "guard")
            {
                // back to its post
                goal = pos.DistanceTo(guardAt) > 8f ? guardAt : pos;
            }
            else
            {
                // follow at heel, a little behind and to one side (at a run when called back)
                Vec2 side = pl.aim.Orthogonal() * (isLesser ? -20f : 20f);
                goal = pl.pos - pl.aim * 18f + side;
                if (order == "return") speed *= 1.8f;
                if (pos.DistanceTo(goal) < 10f) goal = pos;
            }
            Vec2 to = goal - pos;
            Vec2 vel = to.Length() > 2f ? to.Normalized() * speed : Vec2.Zero;
            Vec2 before = pos;
            if (stage.flying)
            {
                Vec2 n = pos + vel * dt;
                n.x = Mth.Clamp(n.x, 40f, map.width * MapBase.T - 40f);
                n.y = Mth.Clamp(n.y, 40f, map.height * MapBase.T - 40f);
                pos = n;
            }
            else pos = map.physics.Move(pos + new Vec2(0, -4), 4f, vel * dt, Collider.Solid, null, out _) + new Vec2(0, 4);
            // stuck against something with somewhere to go: after a moment, hop past it
            if (vel.Length() > 1f && before.DistanceTo(pos) < speed * dt * 0.2f) stuckT += dt;
            else stuckT = 0f;
            if (stuckT > 1.2f)
            {
                stuckT = 0f;
                Blink(target != null ? target.pos + new Vec2(14, 0) : pl.pos + new Vec2(0, 12));
            }
            if (Math.Abs(vel.x) > 2f) faceLeft = vel.x < 0f;
            else if (target != null) faceLeft = target.pos.x < pos.x;
            Traits(dt, pl);
            Animate(dt, vel.Length() > 4f);
        }

        void Blink(Vec2 to)
        {
            map.bullets.SparkAt(pos + new Vec2(0, -6), Rgba.Hex("8fc66b"), 6);
            pos = to;
            map.bullets.SparkAt(pos + new Vec2(0, -6), Rgba.Hex("8fc66b"), 6);
        }

        void Attack(Entity t)
        {
            attackCd = stage.rate;
            anim = "attack";
            animT = 0f;
            Vec2 dir = (t.pos - pos).Normalized();
            if (isDragon)
            {
                // fire breath: a burning lane ahead
                var z = map.zones.Add(new Zone
                {
                    shape = ZoneShape.Line, pos = pos + new Vec2(0, -10), to = pos + new Vec2(0, -10) + dir * 90f, width = 20f, warn = 0.1f, live = 0.6f,
                    dps = Damage * 1.5f, color = Rgba.Hex("f08a2a"), hitsPlayer = false, hitsEnemies = true, tag = "player",
                });
                foreach (var e in PowerArt.FoesNear(map, pos + dir * 45f, 40f)) map.statuses.Apply(e, StatusKind.Burn, Damage);
                g.Sfx("break", 0.5f, -6f);
                return;
            }
            if (stage.range > 60f)
            {
                // the crow: a dive down onto it, from range
                Strike(t, Damage, dir);
                map.bullets.ArcBetween(pos + new Vec2(0, -12), t.pos + new Vec2(0, -6), Rgba.Hex("2e2a3a"));
                return;
            }
            Strike(t, Damage, dir);
        }

        void Strike(Entity t, float dmg, Vec2 dir)
        {
            var info = new HitInfo { hasDir = true, dir = dir, hasKnock = true, knock = species == "bear" ? 90f : 30f, hasBrk = true, brk = species == "bear" ? 14f : 5f, melee = true, team = "player", element = species == "dragon" ? "fire" : stage.trait == "storm" ? "lightning" : null };
            g.Combat.Strike(map, t, dmg, info, true, 0f, false, true);
            if (stage.trait == "storm" && g.Rnd.Chance(0.3f)) g.Combat.ArcFrom(map, t, dmg * 0.5f);
            if (stage.trait == "mark" && t is Enemy me && g.Rnd.Chance(0.25f)) me.Stun(0.5f);
            if (t.removed || (t is IFoe f && f.Hp <= 0f)) owner.OnSummonKill(isLesser ? "" : species);
        }

        void Traits(float dt, Player pl)
        {
            // the crow kind sees what hides
            if (stage.reveal > 0f)
                foreach (var e in map.entities)
                    if (e is Enemy en && !en.removed && en.pos.DistanceSqTo(pos) < stage.reveal * stage.reveal) en.Reveal();
            abilityT -= dt;
            if (abilityT > 0f || isLesser) return;
            abilityT = 9f;
            switch (stage.trait)
            {
                case "howl":
                    // the Alpha's howl: everything at the player's side fights harder for a while
                    Enrage(6f);
                    foreach (var o in owner.lesser) if (!o.removed) o.Enrage(6f);
                    map.bullets.Text(pos + new Vec2(0, -30), "HOWL", Rgba.Hex("e4cd79"));
                    break;
                case "quake":
                    // the Ancient Bear brings its paws down
                    var z = map.zones.Wave(pos, 6f, 110f, 0.6f, Damage * 0.8f, Rgba.Hex("a07a4a"));
                    z.hitsPlayer = false;
                    z.hitsEnemies = true;
                    z.tag = "player";
                    break;
            }
        }

        void Animate(float dt, bool moving)
        {
            if (art == null) return;
            string want = anim == "attack" && animT < art.anims["attack"].count / Math.Max(1f, art.anims["attack"].fps) ? "attack" : moving ? "walk" : "idle";
            if (want != anim) { anim = want; animT = 0f; }
            if (!art.anims.ContainsKey(anim)) anim = "idle";
            animT += dt;
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            float lift = stage.flying ? 14f + MathF.Round(MathF.Sin(clock * 3f) * 2f) : 0f;
            r.Sprite(g.Art.Shadows, 14, 0, 18, 7, p.x, p.y, 9, 3);
            if (art != null)
            {
                var a = art.anims[anim];
                int fr = (int)(animT * a.fps);
                fr = a.loop ? fr % a.count : Math.Min(fr, a.count - 1);
                art.Cell(a.start + fr, out float cx, out float cy);
                var q = new Quad
                {
                    sheet = art.sheet, sx = cx, sy = cy, sw = art.frameW, sh = art.frameH, x = p.x, y = p.y - lift,
                    px = faceLeft ? art.frameW - art.originX : art.originX, py = art.originY, w = art.frameW, h = art.frameH,
                    flipX = faceLeft, tint = isLesser ? new Rgba(0.8f, 0.9f, 0.8f, 0.85f) : Rgba.White,
                };
                if (hurtFlash > 0f) q.flash = new Rgba(1, 1, 1, 0.9f);
                r.Add(q);
            }
            // its health and its time, small, over its head, in the Summoner's green
            r.layer = Layers.EntityUi;
            r.key = 0;
            float top = p.y - lift - (art != null ? art.originY : 20f) - 4f;
            r.Bar(new RectF(p.x - 10, top, 20, 3), hp / maxHp, "fill_hp", "bar_thin");
            r.Rect(p.x - 10, top + 4, MathF.Round(20f * Mth.Clamp(life / maxLife, 0f, 1f)), 1, Rgba.Hex("8fc66b"));
            if (enrageT > 0f) r.Rect(p.x - 1, top - 4, 2, 2, Rgba.Hex("f2643a"));
            if (isDragon) f.Light(p + new Vec2(0, -lift - 10), Rgba.Hex("f08a2a"), 50f, 0.4f);
        }
    }
}
