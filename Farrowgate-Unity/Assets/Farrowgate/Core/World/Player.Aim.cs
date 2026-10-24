// Aim assist for controllers: a small help, never an aimbot.
//
// Only with a controller, only when the setting is on (Low by default), and
// only when the stick already points close to an enemy:
//
//   correction  the aim bends part of the way toward the nearest valid target
//               inside a narrow cone (7 degrees on Low, 11 on Medium), eased in
//               over a fraction of a second, never snapping. A target the aim
//               already crosses gets no bend at all.
//   slowdown    while the aim is on or near a target, it follows the stick a
//               little more slowly, so a sweep lingers on the target.
//
// A target is valid when it is alive, can be hit, is not cloaked, is within
// the weapon's range and can be seen: a wall between the two rules it out.
// The current target is kept while it stays valid, unless the stick points
// clearly better at another one, so the aim is never dragged from one enemy
// to the next. It looks for targets ten times a second, not every frame.
// Nothing is fired, the mouse is never touched, and movement and menus never
// see any of it.
using System;

namespace Farrowgate
{
    public sealed partial class Player
    {
        public Entity assistTarget;             // the enemy aim assist is helping toward (null: none)
        public float assistBend;                // the angle it adds now (radians)
        float assistQueryT, slowAngle = float.NaN;

        public const float AssistQueryEvery = 0.1f, AssistEase = 12f;

        /// Aim assist on its own, for tests: the aim for a stick pointing along `raw`.
        public Vec2 AssistAimForTests(Vec2 raw, float dt) => AssistedAim(raw, dt);

        /// The stick's aim after aim assist.
        Vec2 AssistedAim(Vec2 raw, float dt)
        {
            var S = g.Settings;
            float rawA = raw.Angle();
            if (S == null || S.aimAssist <= 0 || buildMode || dead || map == null)
            {
                assistTarget = null;
                assistBend = 0f;
                slowAngle = float.NaN;
                return raw;
            }
            Vec2 origin = Center() + new Vec2(0, -ShotHeight);
            float range = AssistRange();
            float cone = Mth.DegToRad(S.AssistAngle);

            assistQueryT -= dt;
            if (assistTarget != null && !Valid(assistTarget, origin, range)) assistTarget = null;
            if (assistQueryT <= 0f || assistTarget == null)
            {
                assistQueryT = AssistQueryEvery;
                var best = Choose(origin, rawA, range, cone, out float bestScore);
                float cur = assistTarget != null ? Score(assistTarget, origin, rawA, range, cone) : float.MaxValue;
                // keep the one being helped toward unless another is clearly better
                if (assistTarget == null || best != null && bestScore < cur * 0.7f) assistTarget = best;
            }

            float want = 0f;
            if (assistTarget != null)
            {
                float need = Need(assistTarget, origin, rawA, cone * 1.4f, out bool inCone);
                if (!inCone) assistTarget = null;
                else want = Mth.Clamp(need * S.AssistPull, -cone, cone);
            }
            assistBend += (want - assistBend) * (1f - MathF.Exp(-AssistEase * dt));

            // slowdown: near a target the aim follows the stick a little behind
            if (assistTarget != null && S.aimSlowdown > 0f && !float.IsNaN(slowAngle))
            {
                float rate = Mth.Lerp(40f, 9f, S.aimSlowdown);
                slowAngle += Mth.AngleDiff(slowAngle, rawA) * (1f - MathF.Exp(-rate * dt));
            }
            else slowAngle = rawA;
            return Vec2.FromAngle(slowAngle + assistBend);
        }

        float AssistRange()
        {
            if (S.active >= 0 && S.active < 2)
            {
                var gun = S.Gun(S.active);
                if (gun != null && g.Data.weapons.ContainsKey(gun.id)) return Math.Min(S.GunRange(gun), 320f);
            }
            return 90f;                         // a melee weapon or a tool: only what is close
        }

        static Vec2 TargetPoint(Entity e)
        {
            if (e.body != null) return new Vec2(e.body.x, e.body.y);
            return e.pos + new Vec2(0, -4);
        }

        static float TargetRadius(Entity e) => e.body != null && e.body.circle ? e.body.r : e.hitRadius;

        /// Alive, hittable, visible, in range and in sight.
        bool Valid(Entity e, Vec2 origin, float range)
        {
            if (e == null || e.removed || !e.hittable) return false;
            if (e is Enemy en) { if (en.hp <= 0f || en.Cloaked || en.lurking) return false; }
            else if (e is BossBase b) { if (!b.active || b.dying || b.hp <= 0f) return false; }
            else return false;
            Vec2 tp = TargetPoint(e);
            if (tp.DistanceSqTo(origin) > range * range) return false;
            // a wall between: no help
            if (map.physics.Ray(origin, tp, Collider.World, out _, out var hit) && hit != null && hit.owner != e) return false;
            return true;
        }

        /// The signed angle the aim must turn to cross the target (0 when it already does).
        float Need(Entity e, Vec2 origin, float rawA, float maxDiff, out bool inside)
        {
            Vec2 d = TargetPoint(e) - origin;
            float dist = Math.Max(1f, d.Length());
            float diff = Mth.AngleDiff(rawA, d.Angle());
            inside = Math.Abs(diff) <= maxDiff + MathF.Atan2(TargetRadius(e), dist);
            float size = MathF.Atan2(TargetRadius(e) * 0.6f, dist);
            return Math.Sign(diff) * Math.Max(0f, Math.Abs(diff) - size);
        }

        float Score(Entity e, Vec2 origin, float rawA, float range, float cone)
        {
            float need = Need(e, origin, rawA, cone, out bool inside);
            if (!inside) return float.MaxValue;
            return Math.Abs(need) / Math.Max(0.001f, cone) + 0.15f * TargetPoint(e).DistanceTo(origin) / range;
        }

        Entity Choose(Vec2 origin, float rawA, float range, float cone, out float bestScore)
        {
            Entity best = null;
            bestScore = float.MaxValue;
            foreach (var e in map.entities)
            {
                if (!(e is Enemy) && !(e is BossBase)) continue;
                if (!Valid(e, origin, range)) continue;
                float s = Score(e, origin, rawA, range, cone);
                if (s < bestScore) { bestScore = s; best = e; }
            }
            return best;
        }
    }
}
