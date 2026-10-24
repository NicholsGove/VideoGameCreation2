// Afflictions on enemies: bleeding, burning, poisoned, shocked. One list
// for the whole map, so no enemy class needs to know about them: anything
// that can be hit can carry one.
//
//   bleed   damage over 4 seconds; stacks when the player has learned how
//   burn    damage over 3 seconds
//   poison  damage over 5 seconds, and the victim hits a fifth weaker
//   shock   a brief mark (the arc itself is dealt at once by Combat)
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public enum StatusKind { Bleed, Burn, Poison, Shock }

    /// Anything that fights the player and can be asked how it is doing.
    public interface IFoe
    {
        float Hp { get; }
        float MaxHp { get; }
        bool IsBoss { get; }
        bool IsElite { get; }
        /// The fraction of a hit its plating turns aside (0 = none).
        float Armor { get; }
    }

    public sealed class Statuses
    {
        sealed class Entry
        {
            public Entity target;
            public StatusKind kind;
            public float dps, left;
            public int stacks = 1;
        }

        const int Max = 400;
        readonly MapBase map;
        readonly List<Entry> list = new List<Entry>();
        float clock;

        public Statuses(MapBase map) { this.map = map; }

        public int Count => list.Count;

        Entry Find(Entity e, StatusKind k)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].target == e && list[i].kind == k) return list[i];
            return null;
        }

        public bool Has(Entity e, StatusKind k) => Find(e, k) != null;

        public bool Any(Entity e)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].target == e) return true;
            return false;
        }

        public static float Seconds(StatusKind k) => k == StatusKind.Bleed ? 4f : k == StatusKind.Burn ? 3f : k == StatusKind.Poison ? 5f : 1.2f;

        /// Afflict `target`. `total` is the damage it will deal over its
        /// whole length. A second application refreshes it, keeps the
        /// stronger of the two, and adds a stack up to `maxStacks`.
        public void Apply(Entity target, StatusKind kind, float total, int maxStacks = 1)
        {
            if (target == null || target.removed || !target.hittable) return;
            float seconds = Seconds(kind);
            float dps = total / seconds;
            var e = Find(target, kind);
            if (e == null)
            {
                if (list.Count >= Max) return;
                list.Add(new Entry { target = target, kind = kind, dps = dps, left = seconds });
                return;
            }
            e.left = seconds;
            if (e.stacks < maxStacks)
            {
                e.stacks++;
                e.dps += dps;
            }
            else e.dps = Math.Max(e.dps, dps * e.stacks);
        }

        /// What `e` is carrying, as (kind, damage still to come).
        public List<KeyValuePair<StatusKind, float>> On(Entity e)
        {
            var o = new List<KeyValuePair<StatusKind, float>>();
            foreach (var x in list)
                if (x.target == e && x.kind != StatusKind.Shock) o.Add(new KeyValuePair<StatusKind, float>(x.kind, x.dps * x.left));
            return o;
        }

        public void Clear() { list.Clear(); }

        public void Step(float dt)
        {
            clock += dt;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var e = list[i];
                if (e.target.removed || !e.target.hittable && !(e.target is BossBase))
                {
                    list.RemoveAt(i);
                    continue;
                }
                e.left -= dt;
                if (e.dps > 0f && e.target.hittable) e.target.TakeDamage(e.dps * dt, new HitInfo { dot = true, team = "player" });
                if (e.left <= 0f) list.RemoveAt(i);
            }
        }

        static readonly Rgba Blood = Rgba.Hex("c0282f"), Fire = Rgba.Hex("f08a2a"), Venom = Rgba.Hex("8fd04a"), Spark = Rgba.Hex("9fd6e8");

        public void Draw(Frame f)
        {
            if (list.Count == 0) return;
            var r = f.world;
            r.layer = Layers.EntityUi;
            r.key = 0;
            var cam = f.cam;
            foreach (var e in list)
            {
                Vec2 p = e.target.pos;
                if (p.x < cam.x - 40 || p.x > cam.x + f.viewW + 40 || p.y < cam.y - 40 || p.y > cam.y + f.viewH + 60) continue;
                float rad = Math.Max(5f, e.target.hitRadius);
                // in the settings: a letter for every status, so none is told by colour alone
                if (map.g.Settings.statusLabels)
                {
                    string L = e.kind == StatusKind.Bleed ? "B" : e.kind == StatusKind.Burn ? "F" : e.kind == StatusKind.Poison ? "P" : "S";
                    r.Text(L, MathF.Round(p.x - 6 + (int)e.kind * 4), MathF.Round(p.y - rad - 22), Rgba.Hex("fbf9f2"), true);
                }
                int seed = e.target.id * 7 + (int)e.kind * 13;
                switch (e.kind)
                {
                    case StatusKind.Bleed:
                        // drops falling from the wound, one per stack
                        for (int k = 0; k < Math.Min(5, e.stacks + 1); k++)
                        {
                            float t = Mth.Fmod(clock * 1.6f + k * 0.37f + seed * 0.1f, 1f);
                            float x = MathF.Round(p.x + ((seed + k * 5) % 9 - 4) * rad / 6f);
                            r.Rect(x, MathF.Round(p.y - rad - 8 + t * 12f), 1, 2, Blood.WithA(1f - t * 0.6f));
                        }
                        break;
                    case StatusKind.Burn:
                        for (int k = 0; k < 4; k++)
                        {
                            float t = Mth.Fmod(clock * 2.2f + k * 0.25f + seed * 0.07f, 1f);
                            float x = MathF.Round(p.x + ((seed + k * 7) % 11 - 5) * rad / 7f);
                            r.Rect(x, MathF.Round(p.y - 4 - t * (rad + 10f)), t < 0.5f ? 2 : 1, 2, (t < 0.4f ? Rgba.Hex("fff0b0") : Fire).WithA(1f - t));
                        }
                        f.Light(p + new Vec2(0, -8), Fire, 22f, 0.35f);
                        break;
                    case StatusKind.Poison:
                        for (int k = 0; k < 3; k++)
                        {
                            float t = Mth.Fmod(clock * 0.9f + k * 0.33f + seed * 0.05f, 1f);
                            float x = MathF.Round(p.x + MathF.Sin(t * 6f + k) * 3f + ((seed + k * 3) % 7 - 3));
                            r.Rect(x, MathF.Round(p.y - rad - 4 - t * 12f), 2, 2, Venom.WithA(0.9f - t * 0.7f));
                        }
                        break;
                    default:
                        if ((int)(clock * 20f + seed) % 3 == 0)
                        {
                            float a = (seed + (int)(clock * 20f)) * 1.7f;
                            Vec2 o = p + new Vec2(0, -8) + Vec2.FromAngle(a) * (rad * 0.8f);
                            r.Line(o, o + Vec2.FromAngle(a + 1.3f) * 4f, 1f, Spark);
                        }
                        break;
                }
            }
        }
    }
}
