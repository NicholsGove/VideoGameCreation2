// Echo, It Learned You (floor 15, the Still Water).
//
// A flooded cave floor, so still it is a mirror, with eight glass pillars
// standing in it. The player's reflection slips out from under their feet,
// stands up beside them and takes their shape: it is drawn from the player's
// own character sheet (the same look, the same armor, the same gun in its
// hand), darkened to black glass, with a teal edge and bright eyes. While the
// fight lasts the player has no reflection of their own.
//
// The idea: a mirror, then a memory.
//   * Phase 1 "Mirror": Echo stands where the player stands, turned through
//     the middle of the floor, a moment late. It moves when the player moves
//     and answers every shot with a sliver of glass that flies back down the
//     same line (and every swing with a swing), so strafing hits little and
//     standing still is answered. Every few seconds it breaks step: it plants
//     its feet, takes aim (a sight line shows where) and fires the player's
//     own rhythm back at them. That is when it stands still to be shot.
//   * Phase 2 "Echoes" (62%): afterimages walk where the player walked three
//     seconds and a second and a half ago, along the rings their steps left
//     on the water, and cut to the touch. Turning back is what gets you hurt.
//   * Phase 3 "Broken" (30%): the mirror breaks (the still point cracks, the
//     water creases, the pillars the water invented are gone). Echo stops
//     copying and comes for the player with what it learned: it goes to
//     pieces and comes together again beside them, lunges, fires their gun
//     in their rhythm, fans slivers from its true shape, and bursts its own
//     pillars. Three afterimages follow. A mask shows through the copied face.
//
// The opening: the pillars do not stand in a mirrored pattern. For each one
// the water shows a pillar on the far side of the middle that is not there
// (a ring marks the spot). Stand where the water shows one and the reflection
// is standing in the real one: the pillar shatters and Echo is knocked out of
// the player's shape for three seconds (hits do double). In the last phase
// the same glass stops its lunge: the marked lane ends at the first pillar,
// and it staggers there. Each pillar works once.
//
// What is under the copy is Echo's own sheet: a figure of black glass with a
// cracked porcelain mask. It shows whenever the copy slips: rising, staggered,
// between two places, casting, dying.
//
// Things the kit does not have, written here:
//   * slivers are this boss's own shots (a list in this class), so that they
//     can be drawn as turning shards of glass instead of round pellets;
//   * the head position on each frame of the character sheet (for the eyes
//     and the mask) is a small table below, taken from the art generator;
//   * EchoWater, a helper that stays on the floor after the fight and draws
//     the player's reflection whenever Echo is not wearing it;
//   * an afterimage is not a zone (it is a figure that walks), so each one
//     keeps a quiet zone under its feet that never goes off: that is how
//     anything that asks the floor "is this ground marked?" learns of it.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class EchoBoss : BossBase
    {
        // ---- numbers
        const int Hist = 320;               // ticks of where the player has been (a little over five seconds)
        const float Lag = 0.22f;            // how late the mirror is
        const int MaxShards = 150, MaxFx = 40, MaxWake = 44, MaxReplies = 14;
        const float PillarR = 7f;
        const float StunFor = 3.2f;

        static readonly Rgba Teal = Rgba.Hex("4fc7b4"), Pale = Rgba.Hex("d8fff4");
        static readonly Rgba GlassTint = new Rgba(0.34f, 0.39f, 0.52f), GlassCore = new Rgba(0.09f, 0.13f, 0.23f);

        // where the pillars stand, from the middle of the floor. No two of them face each other across it.
        static readonly Vec2[] PillarAt =
        {
            new Vec2(-215, -95), new Vec2(-95, -120), new Vec2(56, -34), new Vec2(190, -125),
            new Vec2(245, 20), new Vec2(120, 62), new Vec2(-42, 140), new Vec2(-165, 55),
        };
        static readonly string[] PillarKind = { "a", "b", "c", "a", "b", "c", "a", "b" };
        static readonly float[][] TraceDelay = { new[] { 3.0f, 1.5f, 0f }, new[] { 3.0f, 2.0f, 1.0f } };

        // the head on each frame of the character sheet: rows down from rest (front view), then columns and rows (side view)
        static readonly Dictionary<string, sbyte[][]> Heads = new Dictionary<string, sbyte[][]>
        {
            { "idle", new[] { new sbyte[] { 0, 0, 1, 1 }, new sbyte[] { 0, 0, 0, 0 }, new sbyte[] { 0, 0, 1, 1 } } },
            { "walk", new[] { new sbyte[] { 1, 0, 0, 0, 1, 0, 0, 0 }, new sbyte[] { 0, 0, 0, 0, 0, 0, 0, 0 }, new sbyte[] { 1, 0, 0, 0, 1, 0, 0, 0 } } },
            { "run", new[] { new sbyte[] { 0, 1, -1, 0, 1, -1 }, new sbyte[] { 1, 1, 1, 1, 1, 1 }, new sbyte[] { 0, 1, -1, 0, 1, -1 } } },
            { "idle_gun", new[] { new sbyte[] { 0, 0, 1, 1 }, new sbyte[] { 0, 0, 0, 0 }, new sbyte[] { 0, 0, 1, 1 } } },
            { "walk_gun", new[] { new sbyte[] { 1, 0, 0, 0, 1, 0, 0, 0 }, new sbyte[] { 0, 0, 0, 0, 0, 0, 0, 0 }, new sbyte[] { 1, 0, 0, 0, 1, 0, 0, 0 } } },
            { "run_gun", new[] { new sbyte[] { 0, 1, -1, 0, 1, -1 }, new sbyte[] { 1, 1, 1, 1, 1, 1 }, new sbyte[] { 0, 1, -1, 0, 1, -1 } } },
            { "shoot", new[] { new sbyte[] { 1, 0, 0 }, new sbyte[] { -2, 0, 0 }, new sbyte[] { 0, 0, 0 } } },
            { "reload", new[] { new sbyte[] { 0, 1, 1, 0 }, new sbyte[] { 0, 0, 0, 0 }, new sbyte[] { 0, 1, 1, 0 } } },
            { "hit", new[] { new sbyte[] { 2, 0 }, new sbyte[] { -2, -2 }, new sbyte[] { 1, 0 } } },
            { "melee", new[] { new sbyte[] { 0, -1, 1, 0 }, new sbyte[] { -1, 0, 1, 1 }, new sbyte[] { 0, 0, 1, 0 } } },
            { "heavy", new[] { new sbyte[] { 0, -1, 1, 2, 1 }, new sbyte[] { -1, -1, 1, 2, 1 }, new sbyte[] { 0, -1, 1, 2, 1 } } },
            { "interact", new[] { new sbyte[] { 0, 1, 0 }, new sbyte[] { 0, 1, 0 }, new sbyte[] { 0, 0, 0 } } },
            { "water", new[] { new sbyte[] { 0, 1, 0 }, new sbyte[] { 1, 1, 1 }, new sbyte[] { 0, 1, 0 } } },
            { "use", new[] { new sbyte[] { 0, -1, 0 }, new sbyte[] { 0, 0, 0 }, new sbyte[] { 0, -1, 0 } } },
            { "celebrate", new[] { new sbyte[] { 0, -2, -3, -1 }, new sbyte[] { 0, 0, 0, 0 }, new sbyte[] { 0, -2, -3, -1 } } },
        };

        /// What the player looked like at one tick.
        public struct Snap
        {
            public Vec2 pos, aim;
            public string anim;
            public int frame, dir;
            public bool mirror, held, behind, valid;
            public float hsx, hsy, hpx, hpy, hang;
        }

        sealed class Pillar
        {
            public Obstacle ob;
            public Vec2 pos, ghost;         // where it stands; where the water shows it
            public string kind = "a";
            public bool gone;
            public float burstT = -1f;      // counting down to a burst Echo set off
            public float flare;
        }

        struct Shard
        {
            public Vec2 pos, vel;
            public float left, dmg, age;
            public bool big;
        }

        struct Reply
        {
            public float t;
            public Vec2 dir;
            public int pellets;
            public float spread, range;
        }

        struct Fx
        {
            public string prop;
            public Vec2 pos;
            public float t, fps, rot;
            public bool flat;
        }

        struct Wake { public Vec2 pos; public float t; }

        sealed class Trace
        {
            public float alpha, gone;
            public Vec2 pos;
            public Snap snap;
            public Zone mark;
        }

        readonly Snap[] hist = new Snap[Hist];
        int histHead = -1, histN;
        readonly List<Pillar> pillars = new List<Pillar>();
        readonly List<Shard> shards = new List<Shard>();
        readonly List<Reply> replies = new List<Reply>();
        readonly List<Fx> fx = new List<Fx>();
        readonly List<Wake> wake = new List<Wake>(), wakeOwn = new List<Wake>();
        readonly Trace[] traces = { new Trace(), new Trace(), new Trace() };
        readonly float[] rhythm = { 0.3f, 0.3f, 0.3f, 0.3f, 0.3f, 0.3f };
        int rhythmN, rhythmAt;
        EchoWater water;
        CharAnim self, puppet;              // Echo moving on its own; a figure posed from a snapshot

        // ---- the fight
        bool glass;                         // the copy has slipped: the sheet is showing
        bool own;                           // it is moving on its own, not copying
        bool synced;
        Snap shown;                         // what the copy is showing while it mirrors
        Vec2 aim = Vec2.Down;               // where it is pointing when it moves on its own
        float sinceShot = 9f, stepT = 6f, lastShotT = -9f, lastSwing, swingAt = -1f;
        Vec2 swingDir;
        GunInst watchGun;
        int watchMag;
        int burstLeft, burstN, cycle, wavesLeft, announce, crashes, touches;
        float burstT, waveT, hintA = 5f, hintB = 20f, breakT;
        bool hintMiss, toldTrace;
        Vec2 from, land, dashDir;
        float dashLeft, glide;
        Zone laneZone;
        Vec2 wakeLast, wakeOwnLast;
        float dieT;
        int stillDecor = -1;
        bool stirred;
        readonly Rng look = new Rng(1506);  // only for how things sound and look: never the game's dice

        public EchoBoss()
        {
            bodyY = 5f;
            bodyR = 6f;
        }

        protected override float TextHeight => 46f;
        protected override string BrokenText => "CRACKED: it is wide open!";
        public override float DrawExtent => 1000f;
        Vec2 Mid => ArenaCenter;
        Vec2 Mirror(Vec2 p) => Mid * 2f - p;
        bool Mirroring => state == "mirror";
        public bool Wearing => active || dying;     // the player's reflection is on its feet, not in the water

        // ------------------------------------------------------------ the still water

        protected override void OnStart()
        {
            self = new CharAnim(g.Art) { showShadow = false };
            puppet = new CharAnim(g.Art) { showShadow = false };
            if (spr != null) spr.Play("idle");
            SetPresent(false);
        }

        /// Water from fence to fence with a rim of wet rock, eight pillars
        /// of glass that do not stand in a mirrored pattern, the still point
        /// in the middle, and stalagmites in the shallows.
        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            Vec2 c = box.Center;
            if (g.Art.tiles.ContainsKey("echo_water_0"))
            {
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        bool w = x == a.x0, e = x == a.x1, n = y == a.y0, s = y == a.y1;
                        bool w1 = x == a.x0 + 1, e1 = x == a.x1 - 1, n1 = y == a.y0 + 1, s1 = y == a.y1 - 1;
                        int h = Mth.CellHash(x, y, 15);
                        string t;
                        if (w || e || n || s) t = "echo_floor_" + (h % 7 == 0 ? 2 : h % 2);
                        else if (n1 && w1) t = "echo_shore_nw";
                        else if (n1 && e1) t = "echo_shore_ne";
                        else if (s1 && w1) t = "echo_shore_sw";
                        else if (s1 && e1) t = "echo_shore_se";
                        else if (n1) t = "echo_shore_n";
                        else if (s1) t = "echo_shore_s";
                        else if (w1) t = "echo_shore_w";
                        else if (e1) t = "echo_shore_e";
                        else
                        {
                            int v = h % 23;
                            t = "echo_water_" + (v < 13 ? 0 : v < 16 ? 1 : v < 18 ? 2 : v < 20 ? 4 : v < 22 ? 3 : 5);
                        }
                        map.SetOver(x, y, t);
                    }
            }

            stillDecor = map.AddDecor("echo_still", c, false, true);
            // the cave roof, as the water shows it
            map.AddDecor("echo_gloom_a", new Vec2(c.x - 170, box.y + 12), false, true);
            map.AddDecor("echo_gloom_b", new Vec2(c.x + 40, box.y + 12), true, true);
            map.AddDecor("echo_gloom_c", new Vec2(c.x + 215, box.y + 12), false, true);
            map.AddDecor("echo_gloom_c", new Vec2(c.x - 60, box.y + 12), true, true);
            map.AddDecor("echo_gloom_b", new Vec2(c.x - 250, c.y + 30), false, true);
            map.AddDecor("echo_gloom_c", new Vec2(c.x + 262, c.y - 60), true, true);

            // stalagmites and rocks in the shallows, out of the way
            Vec2[] st =
            {
                new Vec2(-282, -168), new Vec2(-236, -176), new Vec2(-120, -180), new Vec2(64, -178), new Vec2(150, -182), new Vec2(276, -160),
                new Vec2(-288, 150), new Vec2(-228, 178), new Vec2(-110, 180), new Vec2(120, 180), new Vec2(232, 176), new Vec2(286, 128),
                new Vec2(-292, -20), new Vec2(292, 40),
            };
            string[] kinds = { "echo_stal_a", "echo_stal_c", "echo_rock_a", "echo_stal_b", "echo_rock_b", "echo_stal_c", "echo_stal_b" };
            for (int i = 0; i < st.Length; i++)
            {
                string k = kinds[i % kinds.Length];
                var o = new Obstacle(k) { w = k.Contains("rock") ? 18f : 14f, h = 7f, footY = -2f, flip = i % 2 == 1, chip = Rgba.Hex("8b919b"), pos = (c + st[i]).Round() };
                map.AddNow(o);
            }
            for (int i = 0; i < 10; i++)
            {
                Vec2 p = new Vec2(box.x + 30 + Mth.CellHash(i, 51) / 65535f * (box.w - 60), box.y + 30 + Mth.CellHash(i, 53) / 65535f * (box.h - 60));
                map.AddDecor(i % 2 == 0 ? "echo_litter_a" : "echo_litter_b", p, Mth.CellHash(i, 57) % 2 == 0, true);
            }

            for (int i = 0; i < PillarAt.Length; i++)
            {
                var p = new Pillar { pos = (c + PillarAt[i]).Round(), kind = PillarKind[i] };
                p.ghost = Mirror(p.pos);
                p.ob = new Obstacle("echo_pillar_" + p.kind)
                {
                    r = PillarR, footY = -3f, chip = Teal, pos = p.pos, flip = i % 3 == 1,
                    light = new Rgba(0.31f, 0.78f, 0.71f, 0.22f), lightRadius = 44f, lightY = -26f,
                };
                map.AddNow(p.ob);
                pillars.Add(p);
            }

            water = new EchoWater(this) { pos = c };
            map.AddNow(water);
        }

        public override void Activate()
        {
            base.Activate();
            var pl = map.player;
            histN = 0;
            histHead = -1;
            Record(pl);
            // the reflection slips out from under the player's feet and stands up beside them
            from = pl.pos;
            glide = 0f;
            float side = Mid.x >= pl.pos.x ? 1f : -1f;
            land = ClampToArena(pl.pos + new Vec2(side * 42f, 5f), 20f);
            if (PillarUnder(land, 24f) != null) land = ClampToArena(pl.pos + new Vec2(-side * 42f, 5f), 20f);
            if (PillarUnder(land, 24f) != null) land = ClampToArena(pl.pos + new Vec2(0f, 30f), 20f);
            Teleport(pl.pos);
            Go("intro_glide", 1.0f);
            glass = false;
            own = false;
            watchGun = pl.CurrentGun();
            watchMag = watchGun != null ? watchGun.mag : 0;
            wakeLast = pl.pos;
            g.Sfx("gate", 1.5f, -4f);
        }

        /// The view holds the two of them. While Echo mirrors, the other
        /// figure is the player's own place turned through the middle of the
        /// floor, so near the middle the view all but stands still. Both are
        /// kept under the boss's bar (and under a message, while there is
        /// room for that), and the player is never let off the view.
        public override Vec2 CameraLean(Player pl)
        {
            Vec2 q;
            if (state == "intro_glide" || state == "intro_rise") q = land;
            else if (Mirroring && synced && !dying) q = Mirror(pl.pos);
            else if (state == "gone" && !dying) q = land;
            else q = pos;
            Vec2 d = (q - pl.pos) * 0.5f;
            // with no lean the player's feet are 147 rows down the view (of 270). The bar ends at 62 and a message
            // at 90; a figure is 30 tall. So the middle of the two pairs of feet belongs at 178 while both fit under
            // a message, and at 164 when they are too far apart for that.
            float sep = Math.Abs(q.y - pl.pos.y);
            float mid = Mth.Lerp(178f, 164f, Mth.Clamp((sep - 108f) / 28f, 0f, 1f));
            return new Vec2(Mth.Clamp(d.x * 0.85f, -96f, 96f), Mth.Clamp(d.y + 147f - mid, -84f, 50f));
        }

        // ------------------------------------------------------------ memory

        void Record(Player pl)
        {
            var sp = pl.sprite;
            histHead = (histHead + 1) % Hist;
            hist[histHead] = new Snap
            {
                pos = pl.pos, aim = pl.aim, anim = sp.anim, frame = sp.frame, dir = sp.dir, mirror = sp.mirror, valid = true,
                held = sp.held && sp.heldSheet == g.Art.Weapons, behind = sp.heldBehind,
                hsx = sp.heldSx, hsy = sp.heldSy, hpx = sp.heldPx, hpy = sp.heldPy, hang = sp.heldAngle,
            };
            if (histN < Hist) histN++;
        }

        /// The player as they were `seconds` ago (or as far back as is remembered).
        Snap At(float seconds)
        {
            if (histN == 0) return default(Snap);
            int back = Math.Min(histN - 1, Mth.RoundToInt(seconds * 60f));
            return hist[((histHead - back) % Hist + Hist) % Hist];
        }

        bool Remembers(float seconds) => histN > seconds * 60f + 2;

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            var pl = map.player;
            Record(pl);
            sinceShot += dt;
            if (announce != 0)
            {
                int p = announce;
                announce = 0;
                BeginPhase(p, pl);
            }
            Listen(pl);
            StepWake(dt, pl);
            StepShards(dt, pl);
            StepTraces(dt, pl);
            StepPillars(dt);
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                var e = fx[i];
                e.t += dt * e.fps;
                if (e.t >= Math.Max(1, g.Art.Prop(e.prop).frames)) fx.RemoveAt(i);
                else fx[i] = e;
            }
            if (stunT > 0f) own = false;

            // what the fight has not taught by itself gets said, once
            if (phase == 1 && state != "intro_glide" && state != "intro_rise")
            {
                hintA -= dt;
                hintB -= dt;
                if (hintA <= 0f && !hintMiss)
                {
                    hintMiss = true;
                    g.Toast("It stands where you stand, a moment late, and fires when you fire. Stand still to hit it, then step out of what comes back.");
                }
                if (hintB <= 0f && crashes == 0)
                {
                    hintB = 1e9f;
                    g.Toast("The water shows pillars that are not there. Stand where it shows one, and your reflection is standing in the real one.");
                }
            }
        }

        /// Hears the player's gun and their swing: the mirror answers both, and remembers the rhythm.
        void Listen(Player pl)
        {
            var gun = pl.CurrentGun();
            if (gun != null && gun == watchGun && gun.mag < watchMag)
            {
                float gap = clock - lastShotT;
                if (gap > 0.05f && gap < 1.2f)
                {
                    rhythm[rhythmAt] = Mth.Clamp(gap, 0.16f, 0.55f);
                    rhythmAt = (rhythmAt + 1) % rhythm.Length;
                    rhythmN = Math.Min(rhythm.Length, rhythmN + 1);
                }
                lastShotT = clock;
                if (Mirroring && stunT <= 0f && replies.Count < MaxReplies)
                {
                    var def = g.Data.weapons[gun.id];
                    replies.Add(new Reply
                    {
                        t = Lag, dir = -pl.aim, pellets = Mth.Clamp(def.pellets, 1, 5),
                        spread = Math.Max(1.5f, pl.S.GunSpread(gun)), range = Mth.Clamp(pl.S.GunRange(gun), 120f, 330f),
                    });
                    AddFx("echo_glint", pos + new Vec2(0, -14) - pl.aim * 10f, 16f);
                }
            }
            watchGun = gun;
            watchMag = gun != null ? gun.mag : 0;

            if (pl.swingT > lastSwing + 0.05f && Mirroring && stunT <= 0f)
            {
                swingAt = Lag + 0.12f;
                swingDir = -pl.aim;
            }
            lastSwing = pl.swingT;
        }

        void StepWake(float dt, Player pl)
        {
            for (int i = wake.Count - 1; i >= 0; i--)
            {
                var w = wake[i];
                w.t += dt;
                if (w.t > 3.3f) wake.RemoveAt(i);
                else wake[i] = w;
            }
            for (int i = wakeOwn.Count - 1; i >= 0; i--)
            {
                var w = wakeOwn[i];
                w.t += dt;
                if (w.t > 1.6f) wakeOwn.RemoveAt(i);
                else wakeOwn[i] = w;
            }
            if (pl.pos.DistanceTo(wakeLast) > 17f && OnWater(pl.pos))
            {
                wakeLast = pl.pos;
                if (wake.Count >= MaxWake) wake.RemoveAt(0);
                wake.Add(new Wake { pos = pl.pos });
            }
            if (hittable && !glass && pos.DistanceTo(wakeOwnLast) > 17f)
            {
                wakeOwnLast = pos;
                if (wakeOwn.Count >= MaxWake) wakeOwn.RemoveAt(0);
                wakeOwn.Add(new Wake { pos = pos });
            }
        }

        public bool OnWater(Vec2 p)
        {
            var b = ArenaBox;
            return p.x > b.x + 6f && p.x < b.Right - 6f && p.y > b.y + 8f && p.y < b.Bottom - 2f;
        }

        // ------------------------------------------------------------ slivers

        void Sliver(Vec2 at, Vec2 dir, float speed, float damage, float range, bool big = false)
        {
            if (shards.Count >= MaxShards) return;
            shards.Add(new Shard { pos = at, vel = dir * speed, dmg = Dmg(damage), left = range, big = big });
        }

        void StepShards(float dt, Player pl)
        {
            for (int i = shards.Count - 1; i >= 0; i--)
            {
                var s = shards[i];
                s.age += dt;
                Vec2 to = s.pos + s.vel * dt;
                if (map.physics.Ray(s.pos, to, Collider.World, out var point, out _))
                {
                    map.bullets.SparkAt(point, Teal, 3);
                    shards.RemoveAt(i);
                    continue;
                }
                if (!pl.dead && pl.invuln <= 0f)
                {
                    // the nearest the sliver comes to the player on this step
                    Vec2 c = pl.Center(), d = to - s.pos;
                    float len2 = d.LengthSq();
                    float t = len2 < 0.0001f ? 0f : Mth.Clamp((c - s.pos).Dot(d) / len2, 0f, 1f);
                    if (c.DistanceTo(s.pos + d * t) < (s.big ? 6.5f : 5.5f))
                    {
                        pl.TakeDamage(s.dmg, new HitInfo { hasDir = true, dir = s.vel.Normalized(), bullet = true, team = "enemy" });
                        map.bullets.SparkAt(c, Pale, 5);
                        shards.RemoveAt(i);
                        continue;
                    }
                }
                s.left -= s.vel.Length() * dt;
                s.pos = to;
                if (s.left <= 0f)
                {
                    map.bullets.SparkAt(s.pos, Teal, 2);
                    shards.RemoveAt(i);
                    continue;
                }
                shards[i] = s;
            }
        }

        // ------------------------------------------------------------ afterimages

        void StepTraces(float dt, Player pl)
        {
            int want = dying || stunT > 0f || state == "breaking" ? 0 : phase == 2 ? 2 : phase >= 3 ? 3 : 0;
            float[] delays = TraceDelay[phase >= 3 ? 1 : 0];
            for (int i = 0; i < traces.Length; i++)
            {
                var t = traces[i];
                bool on = i < want && Remembers(delays[i]);
                if (on)
                {
                    t.snap = At(delays[i]);
                    t.pos = t.snap.pos;
                }
                bool harm = false;
                if (!on) t.alpha = Math.Max(0f, t.alpha - 3f * dt);
                else if (t.gone > 0f)
                {
                    t.gone -= dt;
                    t.alpha = 0f;
                }
                else if (t.alpha < 1f)
                {
                    // it only comes back where the player is not standing
                    if (t.alpha > 0f || pl.pos.DistanceTo(t.pos) > 36f) t.alpha = Math.Min(1f, t.alpha + dt / 0.7f);
                }
                else
                {
                    harm = true;
                    if (!pl.dead && pl.invuln <= 0f && pl.pos.DistanceTo(t.pos) < 8f)
                    {
                        Vec2 push = (pl.pos - t.pos).LengthSq() > 0.01f ? (pl.pos - t.pos).Normalized() : -pl.aim;
                        pl.TakeDamage(Dmg(phase >= 3 ? 9f : 10f), new HitInfo { hasDir = true, dir = push });
                        AddFx("echo_burst", t.pos + new Vec2(0, -12), 18f);
                        map.bullets.SparkAt(t.pos + new Vec2(0, -4), Teal, 10);
                        g.Sfx("hit", 1.9f, -6f);
                        if (!toldTrace)
                        {
                            toldTrace = true;
                            map.bullets.Text(pl.pos + new Vec2(0, -52), "your own footsteps", Teal);
                        }
                        t.gone = 2.5f;
                        t.alpha = 0f;
                        harm = false;
                    }
                }
                // marked ground, for whatever asks the floor where it is safe to stand
                if (t.mark == null || t.mark.done)
                {
                    if (!harm) continue;
                    t.mark = map.zones.Add(new Zone { shape = ZoneShape.Circle, radius = 8f, warn = 1e9f, damage = 1f, quiet = true, tag = "boss", color = Teal });
                }
                t.mark.pos = t.pos + new Vec2(0, -2);
                t.mark.hitsPlayer = harm;
            }
        }

        // ------------------------------------------------------------ pillars

        Pillar PillarUnder(Vec2 p, float pad)
        {
            foreach (var q in pillars)
                if (!q.gone && q.pos.DistanceTo(p) < PillarR + pad) return q;
            return null;
        }

        /// A pillar comes down. Never called from inside a hit.
        void Shatter(Pillar p, bool loud = true)
        {
            if (p.gone) return;
            p.gone = true;
            p.burstT = -1f;
            if (p.ob != null && !p.ob.removed) p.ob.Remove();
            map.AddDecor(p.kind == "b" ? "echo_rubble_b" : "echo_rubble_a", p.pos, p.ob != null && p.ob.flip, true);
            AddFx("echo_burst", p.pos + new Vec2(0, -30), 14f);
            AddFx("echo_burst", p.pos + new Vec2(0, -12), 16f);
            AddFx("echo_ring", p.pos, 9f, true);
            map.bullets.SparkAt(p.pos + new Vec2(0, -20), Teal, 26);
            map.bullets.SparkAt(p.pos + new Vec2(0, -30), Pale, 14);
            if (loud)
            {
                g.Sfx("break", 1.5f);
                Shake(5f);
            }
        }

        /// The opening: Echo is standing in glass.
        void Crash(Pillar p, string words)
        {
            Teleport(p.pos + new Vec2(0, 1));
            Shatter(p);
            crashes++;
            replies.Clear();
            swingAt = -1f;
            ClearLane();
            SetPresent(true);
            Stun(StunFor, words);
        }

        void StepPillars(float dt)
        {
            foreach (var p in pillars)
            {
                p.flare = Math.Max(0f, p.flare - dt);
                if (p.gone || p.burstT < 0f) continue;
                p.burstT -= dt;
                if (p.burstT > 0f) continue;
                // Echo set it off: it goes in every direction
                Vec2 at = p.pos + new Vec2(0, -3);
                float off = g.Rnd.Float() * Mth.Tau;
                for (int i = 0; i < 10; i++)
                {
                    Vec2 d = Vec2.FromAngle(off + Mth.Tau * i / 10f);
                    Sliver(at + d * 12f, d, 92f, 9f, 150f, true);
                }
                Shatter(p);
            }
        }

        void ClearLane()
        {
            if (laneZone != null) laneZone.done = true;
            laneZone = null;
        }

        // ------------------------------------------------------------ phases, stuns

        protected override void OnPhase(int p)
        {
            // a hit brought this on: only note it here, and act on the next tick
            announce = p;
        }

        void BeginPhase(int p, Player pl)
        {
            foreach (var t in traces)
            {
                t.alpha = 0f;
                t.gone = 0.6f;
            }
            if (p == 2)
            {
                g.Toast("Echo remembers where you walked. Your own footsteps follow a few seconds behind you. Keep moving, and do not turn back into them.");
                Say("IT REMEMBERS");
                AddFx("echo_ring", pl.pos, 8f, true);
                AddFx("echo_ring", pos, 8f, true);
                stepT = Math.Max(stepT, 3f);
            }
            else if (p >= 3)
            {
                g.Toast("The mirror breaks. Echo stops copying you and comes for you. Keep a pillar between you and its lunge.");
                if (stunT > 0f)
                {
                    breakT = 0.01f;         // it finishes its stagger first
                    return;
                }
                StartBreaking();
            }
        }

        /// The water stops being a mirror: creases in it, and the still point cracked across.
        void Stir()
        {
            if (stirred) return;
            stirred = true;
            if (g.Art.tiles.ContainsKey("echo_stir_0"))
            {
                var a = floor.Arena;
                for (int x = a.x0 + 2; x <= a.x1 - 2; x++)
                    for (int y = a.y0 + 2; y <= a.y1 - 2; y++)
                    {
                        int h = Mth.CellHash(x, y, 77) % 13;
                        if (h < 3) map.SetOver(x, y, "echo_stir_" + h);
                    }
            }
            if (stillDecor >= 0 && g.Art.HasProp("echo_still_broken"))
            {
                map.RemoveDecor(stillDecor);
                stillDecor = map.AddDecor("echo_still_broken", Mid, false, true);
            }
        }

        void StartBreaking()
        {
            Stir();
            AddFx("echo_ring", Mid, 6f, true);
            AddFx("echo_burst", Mid + new Vec2(0, -4), 12f);
            breakT = 0f;
            replies.Clear();
            swingAt = -1f;
            ClearLane();
            own = false;
            glass = true;
            SetPresent(true);
            if (spr != null) spr.Play("stagger", true);
            Go("breaking", 1.15f);
            Say("THE MIRROR BREAKS");
            Shake(6f);
            g.Sfx("break", 0.6f);
            AddFx("echo_burst", pos + new Vec2(0, -14), 12f);
            AddFx("echo_ring", pos, 8f, true);
            map.bullets.SparkAt(pos + new Vec2(0, -14), Pale, 30);
        }

        protected override void OnStunned()
        {
            glass = true;
            own = false;
            replies.Clear();
            swingAt = -1f;
            ClearLane();
            SetPresent(true);
            if (spr != null) spr.Play("stagger", true);
        }

        protected override void OnStunEnd()
        {
            stepT = Math.Min(stepT, 2.5f);
            if (breakT > 0f)
            {
                StartBreaking();
                return;
            }
            if (phase >= 3)
            {
                BecomeCopy();
                Go("recover", 0.5f);
            }
            else Go("refind_out", 0.01f);
        }

        void BecomeCopy()
        {
            glass = false;
            own = true;
            self.speedScale = 1f;
            self.Play("idle_gun", true);
            AddFx("echo_glint", pos + new Vec2(0, -22), 14f);
        }

        void BecomeGlass(string anim)
        {
            glass = true;
            if (spr != null)
            {
                spr.Play(anim, true);
                spr.flip = map.player.pos.x < pos.x;
            }
        }

        // ------------------------------------------------------------ the fight

        protected override void Fight(float dt, Player pl)
        {
            stateT -= dt;
            switch (state)
            {
                case "intro_glide":
                {
                    glide = Math.Min(1f, glide + dt / 0.6f);
                    float k = glide * glide * (3f - 2f * glide);
                    Teleport(from.Lerp(land, k));
                    if (glide >= 1f)
                    {
                        BecomeGlass("rise");
                        AddFx("echo_ring", pos, 7f, true);
                        g.Sfx("roar", 1.6f, -8f);
                        Go("intro_rise", spr != null ? spr.Length("rise") + 0.25f : 1f);
                    }
                    break;
                }
                case "intro_rise":
                    if (stateT <= 0f)
                    {
                        // it takes the player's shape
                        glass = false;
                        own = false;
                        synced = false;
                        SetPresent(true);
                        AddFx("echo_glint", pos + new Vec2(0, -20), 12f);
                        map.bullets.SparkAt(pos + new Vec2(0, -14), Pale, 16);
                        g.Sfx("clean", 0.7f, -4f);
                        stepT = 3.0f;
                        Go("mirror");
                    }
                    break;

                case "mirror":
                    MirrorStep(dt, pl);
                    break;

                case "plant":
                    // it has stopped copying: it aims, and the line shows where
                    TrackAim(pl, stateT > 0.25f ? 9f * dt : 0f);
                    OwnPose("idle_gun", dt);
                    if (stateT <= 0f)
                    {
                        burstN = 3;
                        burstLeft = burstN;
                        burstT = 0f;
                        Go("recite");
                    }
                    break;
                case "recite":
                    if (Recite(dt, pl, 1.4f, 0.5f)) Go("refind_out", 0.45f);
                    break;
                case "refind_out":
                    OwnPose("idle_gun", dt);
                    if (stateT <= 0f)
                    {
                        own = false;
                        BecomeGlass("shatter");
                        SetPresent(false);
                        g.Sfx("roll", 0.7f, -6f);
                        Go("refind_gone", spr != null ? spr.Length("shatter") : 0.3f);
                    }
                    break;
                case "refind_gone":
                    if (stateT <= 0f)
                    {
                        Teleport(Mirror(At(Lag).pos));
                        BecomeGlass("form");
                        AddFx("echo_ring", pos, 9f, true);
                        Go("refind_in", spr != null ? spr.Length("form") : 0.3f);
                    }
                    break;
                case "refind_in":
                    if (stateT <= 0f)
                    {
                        glass = false;
                        own = false;
                        synced = false;
                        SetPresent(true);
                        stepT = g.Rnd.Range(3.6f, 4.6f);
                        Go("mirror");
                    }
                    break;

                case "breaking":
                    // it gathers itself out of the pieces, and what stands up is no longer a reflection
                    if (stateT <= 0.32f && spr != null && spr.name == "stagger") spr.Play("form", true);
                    if (stateT <= 0f)
                    {
                        BecomeCopy();
                        cycle = 0;
                        Go("roam", 1.2f);
                    }
                    break;

                default:
                    Broken(dt, pl);
                    break;
            }
        }

        void MirrorStep(float dt, Player pl)
        {
            shown = At(Lag);
            Vec2 target = Mirror(shown.pos);
            if (!synced)
            {
                // catching up with where the reflection ought to be
                Vec2 to = target - pos;
                float d = to.Length(), step = 300f * dt;
                if (d <= step + 2f) synced = true;
                else target = pos + to / d * step;
            }
            Teleport(target);
            Face(-shown.aim);

            if (synced)
            {
                var p = PillarUnder(pos, 4.5f);
                if (p != null)
                {
                    Crash(p, "SHATTERED: you walked it into the glass!");
                    return;
                }
            }

            // every shot comes back down the line it went up
            for (int i = replies.Count - 1; i >= 0; i--)
            {
                var rp = replies[i];
                rp.t -= dt;
                if (rp.t > 0f)
                {
                    replies[i] = rp;
                    continue;
                }
                replies.RemoveAt(i);
                Vec2 at = BodyCenter() + rp.dir * 9f;
                float sp = Mth.DegToRad(rp.spread);
                for (int k = 0; k < rp.pellets; k++)
                {
                    float off = rp.pellets == 1 ? 0f : ((float)k / (rp.pellets - 1) - 0.5f) * 2f * sp;
                    Sliver(at, rp.dir.Rotated(off), 175f, rp.pellets > 1 ? 6f : 9f, rp.range);
                }
                g.Sfx("hit", 2.1f, -10f);
            }

            // and every swing
            if (swingAt >= 0f)
            {
                swingAt -= dt;
                if (swingAt < 0f)
                {
                    AddFx("echo_slash", BodyCenter() + new Vec2(0, -9) + swingDir * 12f, 22f, false, swingDir.Angle());
                    g.Sfx("swing", 1.4f, -4f);
                    Vec2 to = pl.Center() - BodyCenter();
                    float reach = 30f;
                    if (g.Data.weapons.TryGetValue(pl.S.melee ?? "", out var mw)) reach = mw.reach + 7f;      // as far as the player's own swing reaches it
                    if (pl.invuln <= 0f && to.Length() < reach && Math.Abs(swingDir.AngleTo(to)) < 1.15f)
                        pl.TakeDamage(Dmg(16f), new HitInfo { hasDir = true, dir = swingDir });
                }
            }

            // the glass cuts whoever walks into their own reflection
            if (synced && pl.rollT <= 0f && Touch(pl, 13.5f, 10f, ToPlayer(pl)))
            {
                AddFx("echo_glint", (pos + pl.pos) * 0.5f + new Vec2(0, -12), 16f);
                if (touches++ == 0) map.bullets.Text(pl.pos + new Vec2(0, -52), "the glass cuts", Teal);
            }

            stepT -= dt;
            if (stepT <= 0f && synced && replies.Count == 0)
            {
                // it breaks step
                own = true;
                aim = ToPlayer(pl).Normalized();
                self.Face(aim);
                self.Play("idle_gun", true);
                g.Sfx("reload", 0.6f, -4f);
                Go("plant", Wait(0.8f));
            }
        }

        /// Turn the aim toward the player (a little ahead of them), at most `max` radians.
        void TrackAim(Player pl, float max)
        {
            Vec2 to = pl.Center() - BodyCenter();
            float dist = to.Length();
            // where they are walking, taken over a quarter of a second so that a shove or a roll does not throw the aim
            Vec2 vel = (pl.pos - At(0.25f).pos) * 4f;
            float sp = vel.Length();
            if (sp > 125f) vel *= 125f / sp;
            Vec2 want = (to + vel * (dist / 190f) * 0.9f).Normalized();
            if (want.LengthSq() < 0.5f) return;
            float turn = aim.AngleTo(want);
            aim = aim.Rotated(Mth.Clamp(turn, -max, max)).Normalized();
            Face(aim);
        }

        /// Fires the player's own rhythm back at them. True when the burst is over.
        bool Recite(float dt, Player pl, float turn, float after)
        {
            OwnPose(sinceShot < 0.15f ? "shoot" : "idle_gun", dt);
            // the line keeps swinging after the player, slowly enough to be seen coming
            if (burstLeft > 0) TrackAim(pl, turn * dt);
            burstT -= dt;
            if (burstLeft > 0 && burstT <= 0f)
            {
                var gun = pl.CurrentGun();
                int pellets = 1;
                float spread = 2f, range = 300f;
                if (gun != null)
                {
                    var def = g.Data.weapons[gun.id];
                    pellets = Mth.Clamp(def.pellets, 1, 5);
                    spread = Math.Max(2f, pl.S.GunSpread(gun));
                    range = Mth.Clamp(pl.S.GunRange(gun) * 1.15f, 200f, 340f);
                }
                float sp = Mth.DegToRad(spread);
                Vec2 at = BodyCenter() + aim * 9f;
                for (int k = 0; k < pellets; k++)
                {
                    float off = pellets == 1 ? g.Rnd.Range(-sp, sp) * 0.5f : ((float)k / (pellets - 1) - 0.5f) * 2f * sp;
                    Sliver(at, aim.Rotated(off), 190f, (pellets > 1 ? 5.5f : 8.5f) * (phase == 1 ? 1.35f : phase == 2 ? 1.2f : 1f), range);
                }
                sinceShot = 0f;
                self.Play("shoot", true);
                g.Sfx("shot", 1.5f, -7f);
                AddFx("echo_glint", pos + new Vec2(0, -14) + aim * 12f, 18f);
                burstLeft--;
                int idx = rhythmN == 0 ? 0 : ((rhythmAt - 1 - (burstN - burstLeft)) % rhythmN + rhythmN * 4) % rhythmN;
                burstT = burstLeft > 0 ? (rhythmN == 0 ? 0.3f : rhythm[idx]) : after;
            }
            return burstLeft <= 0 && burstT <= 0f;
        }

        /// Pose the figure that moves on its own.
        void OwnPose(string anim, float dt)
        {
            self.Face(aim);
            if (anim == "shoot")
            {
                if (self.anim != "shoot") self.Play("shoot");
            }
            else self.Play(anim);
            self.Step(dt);
        }

        // ------------------------------------------------------------ phase 3: it comes for you

        void Broken(float dt, Player pl)
        {
            bool desperate = hp < maxHp * 0.13f;
            switch (state)
            {
                case "recover":
                    TrackAim(pl, 4f * dt);
                    OwnPose("idle_gun", dt);
                    if (stateT <= 0f) Go("roam", desperate ? 0.7f : g.Rnd.Range(1.0f, 1.5f));
                    break;

                case "roam":
                {
                    // it keeps a gun's length away and circles, the way the player did
                    own = true;
                    TrackAim(pl, 6f * dt);
                    Vec2 to = ToPlayer(pl);
                    float d = to.Length();
                    Vec2 dir = d > 0.01f ? to / d : Vec2.Down;
                    Vec2 want = dir.Orthogonal() * (cycle % 2 == 0 ? 1f : -1f);
                    if (d > 125f) want += dir;
                    else if (d < 85f) want -= dir;
                    Vec2 c = Mid - pos;
                    if (!ArenaBox.Grow(-34f).Contains(pos)) want += c.Normalized() * 1.5f;
                    Slide(want.Normalized() * def.speed * 0.62f * dt);
                    OwnPose("walk_gun", dt);
                    if (stateT <= 0f) NextAttack(pl, desperate);
                    break;
                }

                case "aim":
                    TrackAim(pl, stateT > 0.2f ? 9f * dt : 0f);
                    OwnPose("idle_gun", dt);
                    if (stateT <= 0f)
                    {
                        burstN = desperate ? 5 : 4;
                        burstLeft = burstN;
                        burstT = 0f;
                        Go("burst");
                    }
                    break;
                case "burst":
                    if (Recite(dt, pl, 1.6f, 0.3f)) Go("recover", 0.9f);
                    break;

                case "vanish":
                    if (stateT <= 0f)
                    {
                        // it comes together beside the player: the mark shows where
                        land = LandingNear(pl);
                        float warn = Wait(0.65f);
                        var z = Blast(land + new Vec2(0, -2), 20f, 0.65f, 18f);
                        z.knock = 60f;
                        AddFx("echo_ring", land, 9f, true);
                        Go("gone", warn - (spr != null ? spr.Length("form") : 0.3f));
                    }
                    break;
                case "gone":
                    if (stateT <= 0f)
                    {
                        Teleport(land);
                        BecomeGlass("form");
                        Go("appear", spr != null ? spr.Length("form") : 0.3f);
                    }
                    break;
                case "appear":
                    if (stateT <= 0f)
                    {
                        SetPresent(true);
                        glass = false;
                        own = true;
                        map.bullets.SparkAt(pos + new Vec2(0, -10), Teal, 14);
                        g.Sfx("break", 1.8f, -6f);
                        // and goes straight for them, unless glass is in the way
                        aim = ToPlayer(pl).Normalized();
                        if (aim.LengthSq() < 0.5f) aim = Vec2.Down;
                        self.Face(aim);
                        self.Play("heavy", true);
                        self.speedScale = 0f;
                        dashDir = aim;
                        float reach = 150f;
                        Vec2 a = pos + new Vec2(0, -3), b = a + dashDir * reach;
                        // the lane ends at the first pillar it meets
                        Pillar stop = null;
                        foreach (var q in pillars)
                        {
                            if (q.gone) continue;
                            Vec2 rel = q.pos + new Vec2(0, -3) - a;
                            float along = rel.Dot(dashDir);
                            if (along < 8f || along > reach) continue;
                            if (Math.Abs(rel.Dot(dashDir.Orthogonal())) > PillarR + 6f) continue;
                            if (stop == null || along < (stop.pos - a).Dot(dashDir)) stop = q;
                        }
                        if (stop != null)
                        {
                            reach = (stop.pos + new Vec2(0, -3) - a).Dot(dashDir);
                            b = a + dashDir * reach;
                            stop.flare = 1f;
                        }
                        dashLeft = reach;
                        // the marked ground stops at the near face of the glass: whoever stands behind it is safe
                        laneZone = Lane(a, stop != null ? a + dashDir * Math.Max(10f, reach - PillarR - 1f) : b, 17f, 0.65f, 26f);
                        Go("lunge_wind", Wait(0.65f));
                    }
                    break;
                case "lunge_wind":
                    if (stateT <= 0f)
                    {
                        laneZone = null;
                        self.speedScale = 1.6f;
                        g.Sfx("swing", 0.7f);
                        Go("lunge", 0.6f);
                    }
                    break;
                case "lunge":
                {
                    self.Step(dt);
                    float step = Math.Min(dashLeft + 6f, 620f * dt);
                    var hit = Slide(dashDir * step);
                    dashLeft -= step;
                    if ((int)(dashLeft / 16f) != (int)((dashLeft + step) / 16f)) AddFx("echo_ripple", pos, 12f, true);
                    var p = PillarUnder(pos, bodyR + 3.5f);
                    if (p != null || (hit != null && hit.owner is Obstacle ob && IsPillar(ob, out p)))
                    {
                        self.speedScale = 1f;
                        Crash(p, "SHATTERED: it ran into the glass!");
                        return;
                    }
                    if (dashLeft <= 0f || stateT <= 0f || hit != null)
                    {
                        self.speedScale = 1f;
                        Go("recover", desperate ? 0.9f : 1.25f);
                    }
                    break;
                }

                case "cast":
                    if (stateT <= 0f)
                    {
                        wavesLeft = desperate ? 4 : 3;
                        waveT = 0f;
                        Go("volley");
                    }
                    break;
                case "volley":
                    waveT -= dt;
                    if (wavesLeft > 0 && waveT <= 0f)
                    {
                        wavesLeft--;
                        waveT = 0.48f;
                        Vec2 d = ToPlayer(pl).Normalized();
                        int n = desperate ? 9 : 7;
                        float arc = Mth.DegToRad(desperate ? 150f : 112f);
                        float half = wavesLeft % 2 == 0 ? 0f : 0.5f;
                        for (int i = 0; i < n; i++)
                        {
                            float t = (i + half) / n - 0.5f + 0.5f / n;
                            Vec2 v = d.Rotated(t * arc);
                            Sliver(BodyCenter() + v * 14f, v, 104f, 7.5f, 330f, true);
                        }
                        g.Sfx("shotgun", 1.6f, -6f);
                        Shake(2f);
                        if (spr != null) spr.flash = 0.06f;
                    }
                    if (wavesLeft <= 0 && waveT <= 0f)
                    {
                        BecomeCopy();
                        Go("recover", desperate ? 0.8f : 1.2f);
                    }
                    break;

                case "point":
                    OwnPose("celebrate", dt);
                    if (stateT <= 0f) Go("recover", 0.8f);
                    break;

                default:
                    Go("roam", 1f);
                    break;
            }
        }

        bool IsPillar(Obstacle ob, out Pillar p)
        {
            foreach (var q in pillars)
                if (q.ob == ob && !q.gone)
                {
                    p = q;
                    return true;
                }
            p = null;
            return false;
        }

        void NextAttack(Player pl, bool desperate)
        {
            int pick = cycle++ % 5;
            Pillar near = null;
            if (pick == 4)
            {
                // a pillar near the player, if there is one to burst
                float best = 190f;
                foreach (var q in pillars)
                {
                    if (q.gone || q.burstT >= 0f) continue;
                    float d = q.pos.DistanceTo(pl.pos);
                    if (d < best) { best = d; near = q; }
                }
                if (near == null) pick = 1;
            }
            switch (pick)
            {
                case 0:
                case 3:
                    BecomeGlass("shatter");
                    own = false;
                    SetPresent(false);
                    g.Sfx("roll", 0.7f, -4f);
                    Go("vanish", spr != null ? spr.Length("shatter") : 0.3f);
                    break;
                case 1:
                    aim = ToPlayer(pl).Normalized();
                    g.Sfx("reload", 0.6f, -4f);
                    Go("aim", Wait(0.7f));
                    break;
                case 2:
                    own = false;
                    BecomeGlass("cast");
                    g.Sfx("roar", 1.7f, -6f);
                    Go("cast", Wait(spr != null ? spr.Length("cast") + 0.15f : 0.7f));
                    break;
                default:
                    near.burstT = Wait(0.95f);
                    if (near.ob != null) near.ob.frame = 1;
                    Blast(near.pos + new Vec2(0, -3), 44f, 0.95f, 22f);
                    aim = (near.pos - pos).Normalized();
                    self.Play("celebrate", true);
                    Say("it breaks its own glass");
                    g.Sfx("gate", 1.8f, -4f);
                    Go("point", Wait(0.95f));
                    break;
            }
        }

        Vec2 LandingNear(Player pl)
        {
            Vec2 best = ClampToArena(pl.pos + new Vec2(70f, 0f), 30f);
            for (int i = 0; i < 10; i++)
            {
                Vec2 p = ClampToArena(pl.pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(62f, 82f), 30f);
                if (p.DistanceTo(pl.pos) < 50f || PillarUnder(p, 12f) != null) continue;
                if (map.physics.Blocked(p + new Vec2(0, -bodyY), bodyR + 2f, Collider.Solid)) continue;
                best = p;
                break;
            }
            return best;
        }

        // ------------------------------------------------------------ the end

        protected override void OnDying()
        {
            glass = true;
            own = false;
            shards.Clear();
            replies.Clear();
            laneZone = null;
            dieT = 0f;
            if (spr != null) spr.flip = map.player != null && map.player.pos.x < pos.x;
        }

        protected override void DyingTick(float dt)
        {
            // every mirror on the floor goes with it, one after another
            float before = dieT;
            dieT += dt;
            if ((int)(before / 0.14f) != (int)(dieT / 0.14f))
                foreach (var p in pillars)
                    if (!p.gone)
                    {
                        Shatter(p, false);
                        g.Sfx("break", 1.3f + look.Float() * 0.6f, -8f);
                        break;
                    }
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                var e = fx[i];
                e.t += dt * e.fps;
                if (e.t >= Math.Max(1, g.Art.Prop(e.prop).frames)) fx.RemoveAt(i);
                else fx[i] = e;
            }
        }

        public override void OnDefeated()
        {
            foreach (var p in pillars) Shatter(p, false);
            foreach (var t in traces)
                if (t.mark != null) t.mark.done = true;
            Stir();
            base.OnDefeated();
        }

        // ------------------------------------------------------------ drawing

        void AddFx(string prop, Vec2 at, float fps, bool flat = false, float rot = 0f)
        {
            if (fx.Count >= MaxFx) fx.RemoveAt(0);
            fx.Add(new Fx { prop = prop, pos = at, fps = fps, flat = flat, rot = rot });
        }

        void PropQ(RenderList r, string name, Vec2 at, int frame, Rgba tint, float rot = 0f, bool flipX = false)
        {
            var p = g.Art.Prop(name);
            frame = Mth.Clamp(frame, 0, Math.Max(0, p.frames - 1));
            r.Add(new Quad
            {
                sheet = g.Art.Props, sx = p.x + p.w * frame, sy = p.y, sw = p.w, sh = p.h,
                x = MathF.Round(at.x), y = MathF.Round(at.y), px = flipX ? p.w - p.ox : p.ox, py = p.oy, w = p.w, h = p.h,
                rot = rot, flipX = flipX, tint = tint,
            });
        }

        /// Pose a figure from a snapshot. `turned` is the mirror's view of it: facing the other way.
        void Pose(CharAnim a, Snap s, bool turned)
        {
            var pl = map.player;
            a.look = pl.S.appearance;
            a.armor = pl.S.armor;
            a.anim = s.anim != null && g.Art.chars.anims.ContainsKey(s.anim) ? s.anim : "idle";
            a.frame = Mth.Clamp(s.frame, 0, g.Art.chars.anims[a.anim].count - 1);
            a.dir = turned ? (s.dir == 0 ? 2 : s.dir == 2 ? 0 : 1) : s.dir;
            a.mirror = s.dir == 1 && (turned ? !s.mirror : s.mirror);
            a.held = s.held;
            if (s.held)
            {
                a.heldSheet = g.Art.Weapons;
                a.heldSx = s.hsx;
                a.heldSy = s.hsy;
                a.heldSw = 32;
                a.heldSh = 16;
                a.heldPx = s.hpx;
                a.heldPy = s.hpy;
                a.heldAngle = turned ? s.hang + Mth.Pi : s.hang;
                a.heldBehind = a.dir == 2;
            }
        }

        /// A figure of dark glass in the player's shape: a teal edge, the body, the eyes.
        void DrawGlassFigure(RenderList r, CharAnim a, Vec2 at, float alpha, bool edge, bool eyes, bool mask)
        {
            at = at.Round();
            if (edge)
            {
                a.flash = 1f;
                a.flashColor = Teal;
                a.tint = Teal.Darkened(0.25f);
                a.alpha = alpha * 0.9f;
                a.Draw(r, at + new Vec2(-1, 0));
                a.Draw(r, at + new Vec2(1, 0));
                a.Draw(r, at + new Vec2(0, -1));
                a.Draw(r, at + new Vec2(0, 1));
            }
            // dark glass with what the player wears still showing in it
            bool struck = flash > 0f;
            a.flash = struck ? 0.85f : 0.42f;
            a.flashColor = struck ? Rgba.White : GlassCore;
            a.tint = GlassTint;
            a.alpha = alpha;
            a.Draw(r, at);
            a.flash = 0f;
            if (!eyes || a.dir == 2 || a.anim == "roll" || a.anim == "death") return;
            int dy = 0, dx = 0;
            if (Heads.TryGetValue(a.anim, out var h))
            {
                int fr = a.frame;
                if (a.dir == 0) dy = fr < h[0].Length ? h[0][fr] : 0;
                else
                {
                    dx = fr < h[1].Length ? h[1][fr] : 0;
                    dy = fr < h[2].Length ? h[2][fr] : 0;
                }
            }
            float ey = at.y - 24 + dy;
            var bright = Pale.WithA(alpha);
            var low = Teal.WithA(alpha);
            if (a.dir == 0)
            {
                r.Rect(at.x - 3, ey, 2, 1, bright);
                r.Rect(at.x - 3, ey + 1, 2, 1, low);
                r.Rect(at.x + 2, ey, 2, 1, bright);
                r.Rect(at.x + 2, ey + 1, 2, 1, low);
                if (mask) PropQ(r, "echo_mask", new Vec2(at.x - 3, ey + 1), 0, Rgba.White.WithA(alpha));
            }
            else
            {
                float ex = a.mirror ? at.x - 4 - dx : at.x + 2 + dx;
                r.Rect(ex, ey, 2, 1, bright);
                r.Rect(ex, ey + 1, 2, 1, low);
                if (mask) PropQ(r, "echo_mask", new Vec2(a.mirror ? at.x - 4 - dx : at.x + 4 + dx, ey + 1), 1, Rgba.White.WithA(alpha), 0f, a.mirror);
            }
        }

        void HoldOwnGun()
        {
            var pl = map.player;
            var inst = pl.CurrentGun() ?? pl.S.Gun(0);
            if (inst == null || self.anim == "celebrate" || self.anim == "heavy")
            {
                self.HoldNothing();
                return;
            }
            var gun = g.Art.GunFor(g.Data, inst.id);
            int fr = sinceShot < 0.05f ? 1 : sinceShot < 0.10f ? 2 : 0;
            float kick = sinceShot < 0.05f ? 2f : sinceShot < 0.09f ? 1f : 0f;
            self.HoldWeapon(gun.row, Math.Min(fr, Math.Max(0, gun.frames - 1)), gun.pivotX + kick, gun.pivotY, aim.Angle(), self.dir == 2);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            var pl = map.player;
            Vec2 p = pos.Round();
            bool fighting = active || dying;
            float pulse = 0.5f + 0.5f * MathF.Sin(g.Clock * 3f);

            // ---- on the water, under everything
            r.layer = Layers.Decal;
            r.key = 0;
            foreach (var q in pillars)
            {
                if (q.gone) continue;
                // what the water shows of each pillar; in the last phase the picture shakes
                float wob = phase >= 3 && fighting ? MathF.Round(MathF.Sin(g.Clock * 9f + q.pos.x)) : 0f;
                PropQ(r, "echo_refl_" + q.kind, q.pos + new Vec2(wob, 2), 0, Rgba.White, 0f, q.ob != null && q.ob.flip);
                if (phase < 3 && !dying)
                {
                    // and the pillar it shows where none stands
                    bool near = pl != null && pl.pos.DistanceTo(q.ghost) < 60f;
                    float a = fighting ? 0.72f + 0.28f * pulse : 0.6f;
                    PropQ(r, "echo_refl_" + q.kind, q.ghost + new Vec2(0, 2), 0, new Rgba(1f, 1f, 1f, a), 0f, !(q.ob != null && q.ob.flip));
                    if (fighting) PropQ(r, "echo_mark", q.ghost, (int)(g.Clock * (near ? 8f : 4f)) % 4, new Rgba(1f, 1f, 1f, near ? 1f : 0.75f));
                }
            }
            foreach (var w in wake)
            {
                int fr = Math.Min(4, (int)(w.t * 7f));
                float a = w.t < 0.7f ? 0.9f : Mth.Clamp(0.5f * (1f - (w.t - 0.7f) / 2.6f) + 0.1f, 0f, 0.6f);
                PropQ(r, "echo_ripple", w.pos, fr, new Rgba(1f, 1f, 1f, a));
            }
            foreach (var w in wakeOwn)
            {
                int fr = Math.Min(4, (int)(w.t * 7f));
                PropQ(r, "echo_ripple", w.pos, fr, new Rgba(1f, 1f, 1f, Mth.Clamp(0.9f - w.t * 0.55f, 0f, 1f)));
            }
            foreach (var e in fx)
                if (e.flat) PropQ(r, e.prop, e.pos, (int)e.t, Rgba.White);
            foreach (var t in traces)
            {
                if (t.alpha <= 0f) continue;
                Vec2 tp = t.pos.Round();
                r.Disc(tp.x, tp.y - 2, 9f, 9f, Teal.WithA(0.16f * t.alpha));
                PropQ(r, "echo_mark", tp + new Vec2(0, -2), (int)(g.Clock * 8f) % 4, new Rgba(1f, 1f, 1f, 0.8f * t.alpha));
            }
            if (state == "intro_glide")
                PropQ(r, "echo_shade", p, (int)(g.Clock * 8f) % 4, Rgba.White, 0f, land.x < from.x);
            if ((state == "vanish" || state == "gone") && active)
                PropQ(r, "echo_shade", state == "gone" ? land : p, (int)(g.Clock * 8f) % 4, new Rgba(1f, 1f, 1f, 0.8f));
            if ((state == "plant" || state == "aim" || state == "recite" || state == "burst") && active && (burstLeft > 0 || state == "plant" || state == "aim"))
            {
                // the sight line: where the burst will go. Dashes that run toward the player, then one bright line when it locks
                Vec2 a0 = BodyCenter() + aim * 14f;
                bool firing = state == "recite" || state == "burst";
                bool locked = firing || stateT <= 0.25f;
                float len = 300f;
                if (map.physics.Ray(a0, a0 + aim * len, Collider.World, out var end, out _)) len = a0.DistanceTo(end);
                if (locked)
                {
                    // while it fires the line stays, so each shot is seen coming
                    float k = firing ? (sinceShot < 0.12f ? 1f : 0.55f) : 1f;
                    r.Line(a0, a0 + aim * len, 3f, Teal.WithA(0.35f * k));
                    r.Line(a0, a0 + aim * len, 1f, Pale.WithA(0.95f * k));
                }
                else
                {
                    float run = (g.Clock * 90f) % 12f;
                    for (float d = run; d < len - 4f; d += 12f)
                        r.Line(a0 + aim * d, a0 + aim * Math.Min(len, d + 6f), 2f, Teal.WithA(0.8f));
                }
            }

            // ---- standing things
            foreach (var t in traces)
            {
                if (t.alpha <= 0f || !t.snap.valid) continue;
                r.layer = Layers.Sorted;
                r.key = t.pos.y;
                Pose(puppet, t.snap, false);
                puppet.held = false;
                // an afterimage: thin while it gathers, solid when it can cut
                bool solid = t.alpha >= 1f;
                DrawTrace(r, t.pos, solid ? 0.88f : 0.4f * t.alpha, solid);
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;

            if (glass)
            {
                if (spr != null && (hittable || state == "intro_rise" || state == "refind_gone" || state == "refind_in" || state == "vanish" || state == "gone" || state == "appear" || dying))
                {
                    if (!(state == "gone" && active)) DrawSprite(f);
                }
            }
            else if (fighting && state != "intro_glide" && pl != null)
            {
                bool mask = phase >= 3;
                if (own)
                {
                    self.look = pl.S.appearance;
                    self.armor = pl.S.armor;
                    HoldOwnGun();
                    float jx = 0f;
                    if (phase >= 3) jx = (int)(g.Clock * 11f) % 9 == 0 ? 1f : 0f;        // the copy does not hold steady any more
                    DrawGlassFigure(r, self, p + new Vec2(jx, 0), 1f, true, true, mask);
                }
                else
                {
                    Pose(puppet, shown.valid ? shown : At(Lag), true);
                    DrawGlassFigure(r, puppet, p, 1f, true, true, mask);
                }
            }

            if (dying && pl != null)
            {
                // for a moment every piece is the player
                float k = Mth.Clamp(dieT / 1.5f, 0f, 1f);
                if (k > 0.35f)
                {
                    Pose(puppet, At(0f), false);
                    puppet.held = false;
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * Mth.Tau / 6f + 0.4f;
                        Vec2 at = p + Vec2.FromAngle(ang) * new Vec2(1f, 0.6f) * ((k - 0.35f) * 70f);
                        puppet.dir = i % 3;
                        puppet.mirror = i % 2 == 0 && puppet.dir == 1;
                        r.key = at.y;
                        DrawTrace(r, at, 0.85f * (1f - k) + 0.1f, true);
                    }
                    r.key = pos.y;
                }
            }
            DrawStun(f);

            // ---- in the air
            r.layer = Layers.Fx;
            r.key = 0;
            foreach (var e in fx)
                if (!e.flat) PropQ(r, e.prop, e.pos, (int)e.t, Rgba.White, e.rot);
            r.layer = Layers.Bullets;
            foreach (var s in shards)
            {
                Vec2 at = s.pos + new Vec2(0, Bullets.Height);
                PropQ(r, s.big ? "echo_shard_big" : "echo_shard", at, (int)(s.age * 12f) % 2, Rgba.White, s.vel.Angle());
            }
            foreach (var rp in replies)
            {
                // the answer gathering at its hand
                Vec2 at = BodyCenter() + rp.dir * 10f + new Vec2(0, Bullets.Height);
                PropQ(r, "echo_glint", at, 1 + (int)(g.Clock * 20f) % 2, Rgba.White);
            }

            // ---- light
            if (fighting && (hittable || glass))
            {
                f.Light(p + new Vec2(0, -16), Teal, 34f, 0.38f + (stunT > 0f ? 0.3f : 0f));
            }
            foreach (var q in pillars)
                if (!q.gone && (q.flare > 0f || q.burstT >= 0f)) f.Light(q.pos + new Vec2(0, -24), Pale, 56f, 0.7f);
            foreach (var t in traces)
                if (t.alpha > 0.3f) f.Light(t.pos + new Vec2(0, -14), Teal, 22f, 0.22f * t.alpha);
            if (fighting && phase < 3 && !dying)
                foreach (var q in pillars)
                    if (!q.gone) f.Light(q.ghost + new Vec2(0, 4), Teal, 26f, 0.16f + 0.08f * pulse);

            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        void DrawTrace(RenderList r, Vec2 at, float alpha, bool solid)
        {
            at = at.Round();
            puppet.flash = 1f;
            puppet.flashColor = Teal;
            puppet.tint = Teal;
            puppet.alpha = alpha * 0.55f;
            puppet.Draw(r, at + new Vec2(-1, 0));
            puppet.Draw(r, at + new Vec2(1, 0));
            puppet.flash = 0.45f;
            puppet.flashColor = Teal;
            puppet.tint = new Rgba(0.42f, 0.62f, 0.66f);
            puppet.alpha = alpha;
            puppet.Draw(r, at);
            puppet.flash = 0f;
        }
    }

    /// The water itself. It stays when Echo is gone: it shows the player
    /// their reflection whenever Echo is not wearing it, and keeps the cave dim.
    public sealed class EchoWater : Entity
    {
        readonly EchoBoss owner;

        public EchoWater(EchoBoss owner)
        {
            this.owner = owner;
        }

        public override float DrawExtent => 2400f;

        public override void Draw(Frame f)
        {
            var pl = map.player;
            if (pl == null) return;
            var fl = (Floor)map;
            var box = fl.ArenaBox;
            // the cave closes in as the player comes near the water
            float dx = Math.Max(0f, Math.Max(box.x - pl.pos.x, pl.pos.x - box.Right));
            float dy = Math.Max(0f, Math.Max(box.y - pl.pos.y, pl.pos.y - box.Bottom));
            float near = 1f - Mth.Clamp(Math.Max(dx, dy) / 160f, 0f, 1f);
            if (near > 0f) map.weather = Rgba.White.Lerp(new Rgba(0.88f, 0.93f, 0.98f), near);

            bool wearing = !owner.removed && owner.Wearing;
            if (wearing || pl.dead || !owner.OnWater(pl.pos)) return;
            var r = f.world;
            var art = g.Art;
            var c = art.chars;
            var sp = pl.sprite;
            if (sp == null || !c.anims.ContainsKey(sp.anim)) return;
            r.layer = Layers.Decal;
            r.key = 0;
            Vec2 p = pl.pos.Round();
            int sheet = art.baker.SheetFor(pl.S.appearance, pl.S.armor);
            // only the water shows it, not the rock rim
            var a = fl.Arena;
            r.SetClip(new RectF((a.x0 + 1) * 16 + 7, (a.y0 + 1) * 16 + 7, (a.x1 - a.x0 - 1) * 16 - 14, (a.y1 - a.y0 - 1) * 16 - 14));
            r.Add(new Quad
            {
                sheet = sheet, sx = sp.SheetFrame() * c.frameW, sy = sp.dir * c.frameH, sw = c.frameW, sh = c.frameH,
                x = p.x, y = p.y + 1, px = sp.mirror ? c.frameW - c.originX : c.originX, py = c.frameH - c.originY, w = c.frameW, h = c.frameH,
                flipX = sp.mirror, flipY = true, tint = new Rgba(0.72f, 0.88f, 0.92f, 0.5f),
            });
            if (!owner.removed && sp.dir != 2 && sp.anim != "roll")
            {
                // before the fight, the eyes in the water are already wrong
                var eye = Rgba.Hex("d8fff4").WithA(0.9f);
                float ey = p.y + 1 + 23;
                if (sp.dir == 0)
                {
                    r.Rect(p.x - 3, ey, 2, 1, eye);
                    r.Rect(p.x + 2, ey, 2, 1, eye);
                }
                else r.Rect(sp.mirror ? p.x - 4 : p.x + 2, ey, 2, 1, eye);
            }
            r.ClearClip();
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }
}
