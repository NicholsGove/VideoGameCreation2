// A thing standing in the way that a fight or a floor put there: a pillar,
// a fallen bell, a cocoon, a lever, a wagon. It is drawn from a prop, may
// be solid, may take hits, and tells its owner what happens to it.
using System;

namespace Farrowgate
{
    public sealed class Obstacle : Entity
    {
        public string prop = "";
        public int frame;
        public float animFps;                 // > 0 to cycle the prop's frames
        public bool flip;
        public float hp;                      // 0 = cannot be broken
        public bool meleeOnly;                // only melee hurts it (like trees)
        public bool blocksShots = true;       // false: shots pass over it, the player still walks around it
        public float w = 14f, h = 10f, r;     // footprint: a rectangle, or a circle when r > 0
        public float footY;                   // footprint centre, relative to the ground point
        public bool solid = true;
        public string prompt = "";            // set to make it something the player can use
        public Rgba chip = Rgba.Hex("b8985c");
        public Rgba light;                    // a glow, when light.a > 0
        public float lightRadius = 40f, lightY = -12f;
        /// A hit landed. Return false to ignore it.
        public Func<Obstacle, float, HitInfo, bool> onHit;
        public Action<Obstacle> onBreak, onUse, onStep;
        float shake, clock, maxHp;
        public float HpFrac => maxHp <= 0f ? 1f : Mth.Clamp(hp / maxHp, 0f, 1f);
        public object data;

        public Obstacle(string prop)
        {
            this.prop = prop;
        }

        public override float DrawExtent => 96f;

        public override void Start()
        {
            maxHp = hp;
            hittable = hp > 0f || onHit != null;
            hitRadius = r > 0f ? r : Math.Max(w, h) * 0.5f;
            interactable = prompt != "";
            steps = animFps > 0f || onStep != null;
            if (solid)
            {
                body = r > 0f ? Collider.Circle(pos.x, pos.y + footY, r, Collider.World, this) : Collider.Rect(pos.x, pos.y + footY, w, h, Collider.World, this);
                if (!blocksShots) body.layer = Collider.Low;
                map.physics.AddStatic(body);
            }
        }

        public override string Prompt() => prompt;
        public override void Interact(Player p) { onUse?.Invoke(this); }

        public override void Step(float dt)
        {
            clock += dt;
            if (shake > 0f) shake = Math.Max(0f, shake - dt);
            onStep?.Invoke(this);
            if (animFps <= 0f && onStep == null && shake <= 0f) steps = false;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (removed) return;
            if (meleeOnly && !info.melee) return;
            if (onHit != null && !onHit(this, amount, info)) return;
            map.bullets.SparkAt(pos + new Vec2(0, -6), chip, 5);
            shake = 0.15f;
            steps = true;
            if (maxHp <= 0f) return;
            hp -= amount;
            if (hp <= 0f)
            {
                map.bullets.SparkAt(pos + new Vec2(0, -6), chip, 16);
                g.Sfx("break", 1.1f, -4f);
                var cb = onBreak;
                Remove();
                // what breaking it causes happens after the step (see MapBase.Defer)
                if (cb != null) map.Defer(() => cb(this));
            }
        }

        public override void Draw(Frame f)
        {
            var art = g.Art.Prop(prop);
            int fr = animFps > 0f ? (int)(clock * animFps) % Math.Max(1, art.frames) : Math.Min(frame, Math.Max(0, art.frames - 1));
            float jx = shake > 0f ? MathF.Round(MathF.Sin(shake * 70f) * 1.5f) : 0f;
            f.world.Prop(prop, pos.x + jx, pos.y, fr, flip);
            if (light.a > 0f) f.Light(pos + new Vec2(0, lightY), light, lightRadius, light.a);
        }
    }
}
