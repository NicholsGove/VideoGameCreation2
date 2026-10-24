// Old Harrow: a combine harvester regrown together with a herd.
// Phase 1 "the Run":  straight charges that leave slowing furrows. Bait it
//                     into a hay wall to stun it and expose the engine.
// Phase 2 "the Herd": at 60% it releases Strays and sprays grain. Shooting a
//                     silo while it is close buries its wheels.
// Phase 3 "the Burn": at 25% it catches fire and exposes the drum at the
//                     front. Fire does not take hold in the furrows.
//
// Drawn from three views (side, front, back) of four frames each; the
// burning phase swaps to a scorched sheet and adds flames.
//
// The first floor's boss. Built on BossBase like every other boss.
using System;

namespace Farrowgate
{
    public sealed class HarrowBoss : BossBase
    {
        Vec2 chargeDir = Vec2.Down;
        public bool bogged;
        float spawnCd = 5f;
        int charges, sprayWaves;
        bool hitPlayer;
        float trailD, frameT, glow;
        readonly float[] flameT = { 0f, 1.3f, 2.6f };

        /// Four silos in the corners and hay walls to bait it into.
        public override void BuildArena()
        {
            var a = floor.Arena;
            foreach (var c in new[] { new Vec2i(a.x0 + 5, a.y0 + 5), new Vec2i(a.x1 - 5, a.y0 + 5), new Vec2i(a.x0 + 5, a.y1 - 5), new Vec2i(a.x1 - 5, a.y1 - 5) })
                map.AddNode("silo", map.TileCenter(c));
            int mx = (a.x0 + a.x1) / 2;
            foreach (var h in new[] { new Vec2i(mx - 10, a.y0 + 9), new Vec2i(mx + 10, a.y0 + 9), new Vec2i(mx - 13, a.y0 + 16), new Vec2i(mx + 13, a.y0 + 16), new Vec2i(mx - 5, a.y0 + 21), new Vec2i(mx + 5, a.y0 + 21), new Vec2i(mx, a.y0 + 3) })
                map.AddNode("hay", map.TileCenter(h) + floor.Jitter(5f));
        }

        protected override void Tick(float dt)
        {
            float rate = 3f;
            if (state == "charge") rate = 16f;
            else if (state == "telegraph") rate = 9f;
            else if (stunT > 0f) rate = 0f;
            frameT += dt * rate;
            glow = Mth.Lerp(glow, phase == 3 ? 0.9f : 0f, Math.Min(1f, 2f * dt));
            for (int i = 0; i < flameT.Length; i++) flameT[i] += dt * 10f;
        }

        protected override void OnStunEnd()
        {
            bogged = false;
            base.OnStunEnd();
        }

        protected override void OnStunned() { charges++; }

        protected override void Fight(float dt, Player pl)
        {
            var region = floor;
            Vec2 to = pl.Center() - BodyCenter();
            if (phase >= 2)
            {
                spawnCd -= dt;
                if (spawnCd <= 0f)
                {
                    spawnCd = 9f;
                    if (Adds() < 3)
                    {
                        for (int i = 0; i < 2; i++) Summon("burrow_hog", pos + new Vec2(-44 + 88 * i, 18));
                        map.bullets.Text(pos + new Vec2(0, -92), "The herd breaks loose", Rgba.Hex("f4b14b"));
                    }
                }
            }

            switch (state)
            {
                case "idle":
                    stateT -= dt;
                    facing = facing.Slerp(to.Normalized(), Math.Min(1f, 4f * dt)).Normalized();
                    if (stateT <= 0f)
                    {
                        if (phase >= 2 && charges >= 3)
                        {
                            charges = 0;
                            state = "spray";
                            sprayWaves = 3;
                            stateT = 0.5f;
                        }
                        else
                        {
                            state = "telegraph";
                            stateT = Wait(phase < 3 ? 0.9f : 0.6f);
                        }
                    }
                    break;
                case "telegraph":
                    stateT -= dt;
                    chargeDir = to.Normalized();
                    facing = chargeDir;
                    if (stateT <= 0f)
                    {
                        state = "charge";
                        stateT = 2.4f;
                        hitPlayer = false;
                        trailD = 0f;
                        g.Sfx("roar", 1.4f, -6f);
                    }
                    break;
                case "charge":
                {
                    float speed = def.speed * (phase == 3 ? 1.3f : 1f);
                    stateT -= dt;
                    Vec2 motion = chargeDir * speed * dt;
                    var hit = Slide(motion);
                    Vec2 c = new Vec2(body.x, body.y);
                    trailD += motion.Length();
                    if (trailD >= 12f)
                    {
                        trailD = 0f;
                        if (phase < 3) region.AddFurrow(pos);
                        else region.AddFire(pos);
                    }
                    if (!hitPlayer && to.Length() < 34f)
                    {
                        hitPlayer = true;
                        pl.TakeDamage(Dmg(def.damage), new HitInfo { hasDir = true, dir = chargeDir });
                    }
                    if (hit != null)
                    {
                        map.bullets.SparkAt(c + chargeDir * body.r, Rgba.Hex("f4b14b"), 12);
                        pl.shake = Math.Max(pl.shake, 4f);
                        if (hit.owner != null && hit.owner.group == "hay")
                        {
                            ((ResNode)hit.owner).Smash();
                            Stun(3.4f, "STUNNED: hit the engine at the back!");
                        }
                        else
                        {
                            g.Sfx("break", 0.7f);
                            charges++;
                            state = "idle";
                            stateT = phase < 3 ? 1f : 0.6f;
                        }
                    }
                    else if (stateT <= 0f)
                    {
                        charges++;
                        state = "idle";
                        stateT = 0.8f;
                    }
                    break;
                }
                case "spray":
                    stateT -= dt;
                    if (stateT <= 0f)
                    {
                        sprayWaves--;
                        int n = 16;
                        float off = g.Rnd.Float() * Mth.Tau;
                        Radial(n, 105f, 9f, 310f, Rgba.Hex("e4cd79"), off);
                        g.Sfx("shotgun", 0.6f, -4f);
                        stateT = 0.6f;
                        if (sprayWaves <= 0)
                        {
                            state = "idle";
                            stateT = 1f;
                        }
                    }
                    break;
            }
        }

        /// Called by the arena when a silo bursts close by.
        public void Bog(float t)
        {
            bogged = true;
            Stun(t, "BOGGED IN GRAIN: hit it now!");
        }

        protected override float DamageMult(HitInfo info)
        {
            if (!info.hasDir) return 1f;
            float d = info.dir.Normalized().Dot(facing);
            if (phase < 3 && d > 0.45f) return 1.6f;           // the engine, from behind
            if (phase == 3 && d < -0.45f) return 1.6f;         // the drum, from the front
            return 1f;
        }

        protected override void OnPhase(int p)
        {
            if (p == 2)
            {
                spawnCd = 0.5f;
                g.Toast("Old Harrow splits open. The herd is loose. Shoot a silo when it is close!");
            }
            else if (p == 3) g.Toast("Old Harrow is burning. Stand in the furrows, and hit the drum at the front!");
        }

        public override void OnDefeated()
        {
            map.AddPropAt("wreck", pos);
        }

        static readonly Vec2[] FlameAt = { new Vec2(-22, -58), new Vec2(6, -70), new Vec2(26, -48) };

        public override void Draw(Frame f)
        {
            var r = f.world;
            var art = g.Art;
            Vec2 p = pos.Round();

            // under the machine: the charge lane while it winds up, and the grain it is bogged in
            if (state == "telegraph")
            {
                bool on = (int)(clock * 12f) % 2 == 0;
                Vec2 o = p + new Vec2(0, -12);
                Vec2 side = chargeDir.Orthogonal() * 20f;
                r.Line(o, o + chargeDir * 300f, 40f, new Rgba(0.75f, 0.08f, 0.09f, on ? 0.30f : 0.18f));
                for (int i = 0; i < 18; i++)
                {
                    float d = 28f + i * 16f;
                    var edge = (i + (int)(clock * 12f)) % 2 == 0 ? Rgba.Hex("d37853") : Rgba.Hex("991418");
                    Vec2 a = (o + chargeDir * d + side).Round(), b = (o + chargeDir * d - side).Round();
                    r.Rect(a.x - 1, a.y - 1, 2, 2, edge);
                    r.Rect(b.x - 1, b.y - 1, 2, 2, edge);
                }
            }
            if (bogged)
            {
                r.Disc(p.x, p.y - 2, 54f, 54f * 0.42f, Rgba.Hex("ad7737"));
                r.Disc(p.x - 2, p.y - 2 - 3 * 0.42f, 50f, 50f * 0.42f, Rgba.Hex("d9b45a"));
                r.Disc(p.x - 8, p.y - 2 - 10 * 0.42f, 36f, 36f * 0.42f, Rgba.Hex("e4cd79"));
            }
            // shadow
            r.Add(new Quad { sheet = art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = p.x - 56, y = p.y - 2 - 15, w = 112, h = 30, tint = Rgba.White });

            // pick the view for the current facing and step the wheels and drum
            int row;
            bool flip = false;
            if (Math.Abs(facing.x) >= Math.Abs(facing.y))
            {
                row = 0;
                flip = facing.x < 0f;
            }
            else row = facing.y > 0f ? 1 : 2;
            int fr = (int)frameT % art.bossFrames;
            float jx = stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;     // a stunned machine shudders
            var q = new Quad
            {
                sheet = phase == 3 ? art.BossBurning : art.Boss,
                sx = fr * art.bossFrameW, sy = row * art.bossFrameH, sw = art.bossFrameW, sh = art.bossFrameH,
                x = p.x + jx, y = p.y, px = art.bossOriginX, py = art.bossOriginY, w = art.bossFrameW, h = art.bossFrameH,
                flipX = flip, tint = Rgba.White,
            };
            if (flash > 0f) q.flash = new Rgba(1, 1, 1, 0.85f);
            r.Add(q);
            if (phase == 3)
            {
                for (int i = 0; i < 3; i++)
                {
                    int ff = (int)flameT[i] % 4;
                    r.Sprite(art.Fire, ff * 32, 0, 32, 32, p.x + FlameAt[i].x, p.y + FlameAt[i].y, 16, 16);
                }
            }
            f.Light(p + new Vec2(0, -30), Rgba.Hex("f08a2a"), 70f, glow);

            if (stunT > 0f)
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                for (int i = 0; i < 4; i++)
                {
                    float ang = clock * 5f + i * Mth.Tau / 4f;
                    r.Ui("pip_on", MathF.Round(p.x + MathF.Cos(ang) * 22f - 2f), MathF.Round(p.y - 92f + MathF.Sin(ang) * 5f - 2f));
                }
            }
        }
    }
}
