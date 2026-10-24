// A training dummy at the farm: something to hit while working out a build.
//
// It takes every hit the way an ordinary enemy would (through Combat, so
// crits and stats count) and shows the damage per second over the last few
// seconds. It is not an Enemy: it never dies, never drops anything, and
// gives no experience, no mastery, no form meter and no quest progress.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class TrainingDummy : Entity, IFoe
    {
        public const float Window = 5f;
        public float total;                 // everything ever dealt to it (tests read this)
        readonly List<KeyValuePair<float, float>> recent = new List<KeyValuePair<float, float>>();
        float clock, flash, wobble;

        public TrainingDummy() { steps = true; }

        public float Hp => 1e9f;
        public float MaxHp => 1e9f;
        public bool IsBoss => false;
        public bool IsElite => false;
        public float Armor => 0f;

        public override void Start()
        {
            hittable = true;
            isEnemy = true;
            hitRadius = 8f;
        }

        /// Damage per second over the last few seconds.
        public float Dps
        {
            get
            {
                float sum = 0f;
                foreach (var kv in recent) if (clock - kv.Key <= Window) sum += kv.Value;
                return sum / Window;
            }
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (amount <= 0f) return;
            total += amount;
            recent.Add(new KeyValuePair<float, float>(clock, amount));
            flash = 0.08f;
            wobble = 1f;
            map.bullets.Text(pos + new Vec2(0, -34), Mth.RoundToInt(amount) + (info.crit ? "!" : ""), info.crit ? Rgba.Hex("f2643a") : Rgba.Hex("fbf9f2"));
        }

        public override void Step(float dt)
        {
            clock += dt;
            flash = Math.Max(0f, flash - dt);
            wobble = Math.Max(0f, wobble - dt * 2.5f);
            while (recent.Count > 0 && clock - recent[0].Key > Window) recent.RemoveAt(0);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            string sprite = g.Art.HasProp("training_dummy") ? "training_dummy" : "crate";
            int frame = wobble > 0.5f ? 1 : 0;
            r.Prop(sprite, pos.x + MathF.Round(MathF.Sin(clock * 30f) * wobble), pos.y, Math.Min(frame, g.Art.Prop(sprite).frames - 1), false, flash > 0f ? new Rgba(1.4f, 1.4f, 1.4f, 1f) : Rgba.White);
            float dps = Dps;
            if (dps > 0f)
            {
                r.layer = Layers.Fx;
                r.key = 0;
                string t = "DPS " + Mth.RoundToInt(dps);
                r.Text(t, MathF.Round(pos.x - g.Art.small.Width(t) * 0.5f), pos.y - 48, Rgba.Hex("f7d16d"), true);
            }
        }
    }
}
