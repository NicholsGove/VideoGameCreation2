// The First Arch, Where Every Copy Began (floor 20, the Rootbed).
//
// The original gate: an arch of old stone grown through with living root,
// standing at the top of a round floor of woven root. A heart of teal light
// hangs in its span inside a cage of roots. It does not move.
//
// The idea: everything you have learned. Between memories it is itself:
//   * root arms come up out of the floor next to you, rear back and slam
//     (a marked circle where the hand lands), and stay caught a moment;
//   * a root sweeps the floor from the fence (a marked lane across it);
//   * spikes follow you: a chain of small marked circles laid where you are;
//   * every shot that hits it is caught in the span (beads circle the heart)
//     and, a moment later, sent back the way it came.
// Every so often the span shows a memory and the floor becomes that fight's
// rule for a few seconds:
//   * the harvester: a ghost of Old Harrow charges across the field in marked
//     lanes, and the furrows it leaves drag at your feet;
//   * the bell: tolls roll rings across the floor, each with one gap;
//   * the wind: a gust with a direction pushes you toward a bramble that
//     grows along the far fence, and turns once; spikes come in short runs;
//   * the doors: a pair of doors; walk into one to come out of the other.
//     Spikes chase you and lose your trail when you go through; the arm dives
//     into one door and lunges out of the other along a marked lane;
//   * yourself: a mirror stands on the floor beside you and a copy of you in
//     dark glass stands in it, moving when you move and firing when you fire
//     (mirrored, a moment later). It has also learned to aim: it flashes, then
//     fires a fan at you. Six hits break it; walk into it and it hurts. The
//     roots come for your feet in short runs meanwhile.
//
// Phases (by health): 1 the Arch, and the harvester. 2 (75%) the bell joins.
// 3 (50%) the wind and the doors. 4 (25%) it is breaking: stones fall from
// the ring, three arms at once, and it remembers you, then everything.
//
// The opening: surviving a memory leaves the heart bare for a while (hits do
// double): five seconds if the memory never touched you, three if it did.
// Otherwise the heart is behind its roots and every hit does half.
//
// Things the kit does not have, written here:
//   * the arch's footprint (it is a wall: feet stop at it, shots fly through
//     the span to the heart) is a set of bare Low colliders added and removed
//     here, like the Gatewright's piers;
//   * slowing the player in a furrow is done by pushing back against the
//     player's own last velocity through `pl.drift` (the map's SlowFactor
//     cannot be extended from a boss);
//   * "was the player hit during the memory" is read from the player's
//     invulnerability jumping up while not rolling (there is no hit event);
//   * a prop drawn turned along a lane (the lash, the lunge) goes through a
//     Quad of our own (RenderList.Prop cannot rotate).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class FirstArchBoss : BossBase
    {
        // ---- numbers
        const float HeartUp = 48f;                 // the heart, above the ground point, as drawn
        const int MaxMotes = 9, MaxArms = 4, MaxSpikes = 40, MaxFurrows = 150, MaxFx = 48, MaxStones = 6;
        const int CopyHits = 6;                    // hits the glass copy takes before it shatters (counted, so it does not depend on the gun)

        static readonly Rgba Teal = Rgba.Hex("5be3cb"), TealHot = Rgba.Hex("c8fff3"), Root = Rgba.Hex("d9cba4"), Bark = Rgba.Hex("7a5b45");
        static readonly Rgba Ink = Rgba.Hex("17111b"), Gold = Rgba.Hex("f7d16d"), StoneC = Rgba.Hex("a39c8c");
        static readonly Rgba Glass = new Rgba(0.16f, 0.22f, 0.26f), GlassCore = Rgba.Hex("0f2a2a");

        // memories, in the order the span learned them
        const int MHarrow = 0, MBell = 1, MWind = 2, MDoors = 3, MSelf = 4;
        static readonly string[] MemName = { "THE FIRST FURROW", "THE TOLL", "THE GUST", "THE DOORS", "YOURSELF" };
        static readonly string[] MemHint =
        {
            "The span remembers the harvester. It charges across the field along the marked lanes. Get out of them, and keep out of its furrows.",
            "The span remembers the bell. Each toll rolls a ring across the floor with one gap in it. Stand in the gap.",
            "The span remembers the wind. It pushes you toward the bramble on the far side while the spikes come for you. Lean into it, and watch for the turn.",
            "The span remembers the doors. Walk into one door to come out of the other. The spikes lose your trail when you go through.",
            "The arch is breaking, and the span remembers you. A mirror stands on the floor beside you. Your copy in it moves when you move and fires back when you fire. Six hits break it and end the memory. Do not walk into it, and keep moving.",
        };

        // ---- the arm
        sealed class RootArm : BossPart
        {
            public string st = "emerge";
            public float t, side = 1f;
            public bool slammed;
            public Vec2 target;
            public RootArm(BossBase owner) : base(owner)
            {
                radius = 7f;
                height = 14f;
                mult = 0.5f;
            }
            public override void Draw(Frame f)
            {
                var r = f.world;
                Vec2 p = pos.Round();
                if (st != "emerge" || t > 0.1f)
                    r.Add(new Quad { sheet = g.Art.Shadows, sx = 14, sy = 0, sw = 18, sh = 7, x = p.x - 11, y = p.y - 4, w = 22, h = 8, tint = Rgba.White });
                if (spr == null) return;
                spr.flip = side < 0f;
                spr.Draw(r, p);
            }
        }

        // ---- the glass copy of the player
        sealed class Copy : BossPart
        {
            public float hp = CopyHits, raise;
            public bool broken;
            public Copy(BossBase owner) : base(owner)
            {
                radius = 6f;
                height = 12f;
                mult = 0f;
            }
            public override void Draw(Frame f) { }      // the arch draws it (it needs the player's look)
        }

        struct Spike { public Vec2 pos; public float t; }
        struct Pending { public Zone z; public Vec2 pos; }
        struct Fx { public string prop; public Vec2 pos; public float t, fps; public bool flat; public Rgba tint; }
        struct Furrow { public Vec2 pos; public int v; public float age; }
        struct Lash { public Vec2 a, b; public float t, dur; }
        struct Stone { public Zone z; public Vec2 at; }
        struct Echo { public Vec2 dir; public float t, speed; public int fan; }

        sealed class Door { public Vec2 pos; public float rise, flare; public bool open; }

        readonly List<RootArm> arms = new List<RootArm>();
        readonly List<Spike> spikes = new List<Spike>();
        readonly List<Pending> pending = new List<Pending>();
        readonly List<Fx> fx = new List<Fx>();
        readonly List<Furrow> furrows = new List<Furrow>();
        readonly List<Lash> lashes = new List<Lash>();
        readonly List<Stone> stones = new List<Stone>();
        readonly List<Vec2> motes = new List<Vec2>();
        readonly List<Echo> echoes = new List<Echo>();
        readonly List<Collider> walls = new List<Collider>();
        readonly Door[] doors = new Door[2];
        Copy copy;
        CharAnim figure;

        // ---- the fight
        int seeds, sub, announce, lastPick = -1, memKind = -1, memDone, tolls, charges, sends, lunges;
        float memCd = 7f, memT, caughtT, sinceCaught = 9f, hitAnimT, spikeT, stoneT = 3f, stepT, furrowFade, doorCd, trailLost;
        float touchCd, mirrorX, windAng, windT, windTurn, windPush, seedT, ghostT, ghostDur, memAlpha, hintSendT = 26f, lastInv;
        bool memHurt, ghostOn, ghostLeft, toldSend, toldDoor, toldFurrow, toldBare, bareFromMemory;
        Vec2 ghostA, ghostB, lastPl, lungeFrom;
        readonly Queue<int> memQueue = new Queue<int>();
        readonly bool[] memToldHint = new bool[5];
        readonly List<int> memPool = new List<int> { MHarrow };
        int poolAt;
        readonly List<Zone> bramble = new List<Zone>();
        readonly Rng look = new Rng(2020);         // only for how things look

        public FirstArchBoss()
        {
            bodyY = 34f;
            bodyR = 16f;
        }

        protected override float TextHeight => 84f;
        protected override string BrokenText => "BROKEN: the roots let go of the heart!";
        public override float DrawExtent => 1400f;
        Vec2 HeartAt => pos + new Vec2(0, -HeartUp);
        /// Words over the heart, where they can be seen under the boss bar.
        void SayAt(string text) { map.bullets.Text(pos + new Vec2(0, -TextHeight - 8f), text, Teal.Lightened(0.3f)); }
        bool InMemory => state == "remember" || state == "memory";

        // ------------------------------------------------------------ the floor

        protected override void OnStart()
        {
            var box = ArenaBox;
            // it stands at the top of its floor, the heart well below the boss bar
            Teleport(new Vec2(MathF.Round(box.Center.x), MathF.Round(box.y + 140f)));
            if (spr != null) spr.Play("sleep");
            figure = new CharAnim(g.Art) { showShadow = false };
            // a wall where the arch stands: the base, and everything behind it
            AddWall(pos.x, pos.y - 7f, 172f, 14f);
            AddWall(pos.x, (box.y - 24f + pos.y - 12f) * 0.5f, 176f, pos.y - 12f - (box.y - 24f));
        }

        void AddWall(float cx, float cy, float w, float hgt)
        {
            var c = Collider.Rect(cx, cy, w, hgt, Collider.Low, null);
            map.physics.AddStatic(c);
            walls.Add(c);
        }

        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            Vec2 c = box.Center + new Vec2(0, -6);
            float rx = box.w * 0.5f + 10f, ry = box.h * 0.5f + 14f;
            if (g.Art.tiles.ContainsKey("first_arch_weave_0"))
            {
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        Vec2 t = map.TileCenter(x, y);
                        float dx = (t.x - c.x) / rx, dy = (t.y - c.y) / ry;
                        int hh = Mth.CellHash(x, y, 20);
                        if (dx * dx + dy * dy <= 1f)
                        {
                            int v = hh % 23;
                            map.SetOver(x, y, "first_arch_weave_" + (v < 15 ? 0 : v < 17 ? 1 : v < 19 ? 2 : v < 20 ? 3 : v < 21 ? 4 : 5));
                        }
                        else map.SetOver(x, y, "first_arch_loam_" + (hh % 7 < 4 ? 0 : hh % 7 < 6 ? 1 : 2));
                    }
                // the edge of the round floor frays into roots
                int n = 0;
                for (float ang = 0f; ang < Mth.Tau; ang += 0.12f, n++)
                {
                    Vec2 p = c + new Vec2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
                    if (p.x < box.x - 8 || p.x > box.Right + 8 || p.y < box.y - 4 || p.y > box.Bottom + 8) continue;
                    if (Math.Abs(p.x - pos.x) < 100f && p.y < pos.y + 10f) continue;
                    map.AddDecor(n % 2 == 0 ? "first_arch_rim_a" : "first_arch_rim_b", p, n % 3 == 0, true);
                }
            }
            // the arch's own foot, and old knots in the weave
            map.AddDecor("first_arch_foot", pos + new Vec2(0, 2), false, true);
            map.AddDecor("first_arch_knot_a", c + new Vec2(-170, 70), false, true);
            map.AddDecor("first_arch_knot_b", c + new Vec2(150, 110), true, true);
            map.AddDecor("first_arch_knot_a", c + new Vec2(40, 150), true, true);
            map.AddDecor("first_arch_knot_b", c + new Vec2(-60, 20), false, true);
            // young roots standing up in the corners, outside the round floor
            foreach (var p in new[] { new Vec2(box.x + 14, box.y + 30), new Vec2(box.x + 30, box.y + 14), new Vec2(box.Right - 16, box.y + 26),
                                      new Vec2(box.x + 16, box.Bottom - 20), new Vec2(box.x + 36, box.Bottom - 6), new Vec2(box.Right - 14, box.Bottom - 24),
                                      new Vec2(box.Right - 36, box.Bottom - 8), new Vec2(box.Right - 30, box.y + 12) })
                map.AddDecor(((int)p.x + (int)p.y) % 2 == 0 ? "first_arch_shoot_a" : "first_arch_shoot_b", p, ((int)p.x / 3) % 2 == 0);
        }

        public override Vec2 CameraLean(Player pl)
        {
            // enough to keep the heart out from under the boss bar while the player is still on screen
            return new Vec2(0, Mth.Clamp(pos.y - 20f - pl.pos.y, -76f, 0f));
        }

        public override void Activate()
        {
            base.Activate();
            Go("intro", 0f);
            sub = 0;
            lastPl = map.player.pos;
            memCd = 7.5f;
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            var pl = map.player;
            if (announce != 0)
            {
                int p = announce;
                announce = 0;
                BeginPhase(p);
            }
            hitAnimT -= dt;
            sinceCaught += dt;
            doorCd -= dt;
            trailLost -= dt;
            // the player being struck during a memory
            if (InMemory && pl.invuln > lastInv + 0.2f && pl.rollT <= 0f) memHurt = true;
            lastInv = pl.invuln;
            StepArms(dt, pl);
            StepSpikes(dt);
            StepFx(dt);
            StepFurrows(dt, pl);
            StepDoors(dt, pl);
            StepCopy(dt, pl);
            StepStones(dt);
            if (windPush > 0f && state == "memory" && memKind == MWind) pl.drift += Vec2.FromAngle(windAng) * windPush;
            memAlpha = Mth.Clamp(memAlpha + (InMemory ? dt * 3f : -dt * 2f), 0f, 1f);
            Animate();
            if (state != "intro" && sends == 0)
            {
                hintSendT -= dt;
                if (hintSendT <= 0f && motes.Count > 0 && !toldSend)
                {
                    toldSend = true;
                    g.Toast("Every shot that hits it is caught in the span: count the beads round the heart. It throws them all back at you at once, so be ready to move.");
                }
            }
            lastPl = pl.pos;
        }

        void Animate()
        {
            if (spr == null) return;
            string want;
            if (stunT > 0f) want = "bare";
            else if (state == "intro") want = sub == 0 ? "sleep" : "wake";
            else if (InMemory) want = "remember";
            else if (state == "slam" || state == "sweep") want = sub <= 1 ? "call" : "idle";
            else if (state == "spikes") want = "reach";
            else if (state == "send") want = "send";
            else if (hitAnimT > 0f) want = "hit";
            else want = "idle";
            spr.Play(want);
        }

        void BeginPhase(int p)
        {
            Shake(5f);
            g.Sfx("roar", 0.5f + 0.1f * p, -2f);
            if (p == 2)
            {
                memPool.Clear();
                memPool.AddRange(new[] { MBell, MHarrow });
                Interrupt(MBell);
            }
            else if (p == 3)
            {
                memPool.Clear();
                memPool.AddRange(new[] { MWind, MDoors });
                Interrupt(MWind, MDoors);
            }
            else if (p >= 4)
            {
                memPool.Clear();
                memPool.AddRange(new[] { MSelf, MHarrow, MBell, MWind, MDoors });
                Interrupt(MSelf);
                stoneT = 2f;
            }
            map.bullets.Text(pos + new Vec2(0, 22f), p == 2 ? "IT REMEMBERS MORE" : p == 3 ? "THE CUTTINGS SHAKE" : "IT IS BREAKING", Gold);
        }

        /// A new phase: whatever it is doing stops, and the next memory comes now.
        void Interrupt(params int[] next)
        {
            memQueue.Clear();
            foreach (var k in next) memQueue.Enqueue(k);
            if (InMemory) EndMemory(false);
            if (stunT > 0f) return;                // it will remember when the heart closes again
            ClearAttack();
            Go("remember", 0f);
            sub = 0;
        }

        void ClearAttack()
        {
            spikeT = 0f;
            sub = 0;
        }

        protected override void OnPhase(int p)
        {
            // a hit brought this on: note it, act on the next tick
            announce = p;
        }

        protected override void OnStunned()
        {
            if (InMemory && !bareFromMemory) EndMemory(false);
            bareFromMemory = false;
            foreach (var a in arms)
                if (!a.removed && a.st != "sink") Sink(a);
        }

        protected override void OnStunEnd()
        {
            base.OnStunEnd();
            stateT = Wait(0.7f);
        }

        // ------------------------------------------------------------ the fight

        protected override void Fight(float dt, Player pl)
        {
            switch (state)
            {
                case "intro": DoIntro(dt, pl); break;
                case "idle":
                    stateT -= dt;
                    memCd -= dt;
                    if (stateT <= 0f) Choose(pl);
                    break;
                case "slam": DoSlam(dt, pl); break;
                case "sweep": DoSweep(dt, pl); break;
                case "spikes": DoSpikes(dt, pl); break;
                case "send": DoSend(dt, pl); break;
                case "remember": DoRemember(dt, pl); break;
                case "memory": DoMemory(dt, pl); break;
                default: Go("idle", 0.5f); break;
            }
            if (phase >= 4 && (!InMemory || memKind == MSelf)) Desperate(dt, pl);
        }

        void DoIntro(float dt, Player pl)
        {
            stateT -= dt;
            if (sub == 0)
            {
                sub = 1;
                stateT = 1.1f;
                if (spr != null) spr.Play("wake", true);
                g.Sfx("gate", 0.45f, -2f);
                Shake(3f);
            }
            else if (sub == 1 && stateT <= 0f)
            {
                sub = 2;
                stateT = 1.2f;
                SayAt("IT REMEMBERS YOU");
                g.Sfx("roar", 0.45f, -4f);
                AddFx("first_arch_flare", HeartAt, 10f);
            }
            else if (sub == 2 && stateT <= 0f) Go("idle", 0.3f);
        }

        float Gap(float s) => Wait(phase == 1 ? s : phase == 2 ? s * 0.9f : phase == 3 ? s * 0.8f : s * 0.7f);

        static readonly string[] Moves = { "slam", "sweep", "spikes" };

        void Choose(Player pl)
        {
            sub = 0;
            if (memQueue.Count > 0 || memCd <= 0f)
            {
                if (memQueue.Count == 0)
                {
                    memQueue.Enqueue(memPool[poolAt % memPool.Count]);
                    poolAt++;
                }
                Go("remember", 0f);
                return;
            }
            if (motes.Count >= 4 && sinceCaught > 0.7f)
            {
                Go("send", 0f);
                return;
            }
            float[] w = { 3f, 2.2f, 2.4f };
            if (lastPick >= 0) w[lastPick] *= 0.3f;
            if (ArmsUp() >= 2) w[0] *= 0.3f;
            float sum = 0f;
            foreach (var x in w) sum += x;
            float r = g.Rnd.Float() * sum;
            int pick = 0;
            for (int i = 0; i < w.Length; i++)
            {
                if (r < w[i]) { pick = i; break; }
                r -= w[i];
            }
            lastPick = pick;
            Go(Moves[pick], 0f);
        }

        void Idle(float gap)
        {
            Go("idle", gap);
            sub = 0;
        }

        // ---- the arms come up and slam

        int ArmsUp()
        {
            int n = 0;
            foreach (var a in arms) if (!a.removed) n++;
            return n;
        }

        void DoSlam(float dt, Player pl)
        {
            stateT -= dt;
            memCd -= dt;
            if (sub == 0)
            {
                stateT = Wait(0.35f);
                sub = 1;
                g.Sfx("roar", 1.6f, -10f);
            }
            else if (sub == 1 && stateT <= 0f)
            {
                int n = phase == 1 ? 1 : phase < 4 ? 2 : 3;
                for (int i = 0; i < n; i++) RaiseArm(pl, i * Wait(0.45f), i);
                sub = 2;
                stateT = Wait(0.9f) + (n - 1) * Wait(0.45f);
            }
            else if (sub == 2 && stateT <= 0f) Idle(Gap(1.3f));
        }

        /// An arm comes up beside the player and rears back over where they stand.
        void RaiseArm(Player pl, float delay, int k)
        {
            if (ArmsUp() >= MaxArms) return;
            Vec2 at = Vec2.Zero;
            float side = 1f;
            bool ok = false;
            for (int tries = 0; tries < 10 && !ok; tries++)
            {
                side = g.Rnd.Chance(0.5f) ? 1f : -1f;
                Vec2 target = pl.pos + (k == 0 ? Vec2.Zero : new Vec2(g.Rnd.Range(-40f, 40f), g.Rnd.Range(-30f, 30f)));
                at = target - new Vec2(side * 30f, 0f);
                at = ClampToArena(at, 22f);
                if (at.y < pos.y + 26f && Math.Abs(at.x - pos.x) < 100f) continue;
                if (at.DistanceTo(pl.pos) < 18f) continue;
                bool clash = false;
                foreach (var a in arms)
                    if (!a.removed && a.pos.DistanceTo(at) < 30f) clash = true;
                if (!clash) ok = true;
            }
            if (!ok) return;
            var arm = new RootArm(this) { side = side, t = -delay };
            if (g.Art.bosses.TryGetValue("first_arch_arm", out var art)) arm.spr = new SpriteAnim(art, "emerge");
            arm.target = at + new Vec2(side * 30f, 0f);
            arm.st = "wait";
            Spawn(arm, at);
            arms.Add(arm);
            // the hole it comes out of, then where the hand comes down
            Blast(at, 12f, 0.42f + delay, 8f, Bark.Lightened(0.2f));
            var z = Blast(arm.target, 26f, 0.95f + delay, 22f);
            var aa = arm;
            z.onFire = _ =>
            {
                if (aa.removed) return;
                aa.slammed = true;
                AddFx("first_arch_dust", aa.target + new Vec2(0, 4), 10f);
                map.bullets.SparkAt(aa.target, Root, 10);
                g.Sfx("break", 0.6f, -3f);
                Shake(4f);
            };
        }

        void Sink(RootArm a)
        {
            a.st = "sink";
            a.t = 0f;
            if (a.spr != null) a.spr.Play("sink", true);
        }

        void StepArms(float dt, Player pl)
        {
            for (int i = arms.Count - 1; i >= 0; i--)
            {
                var a = arms[i];
                if (a.removed) { arms.RemoveAt(i); continue; }
                a.t += dt;
                switch (a.st)
                {
                    case "wait":
                        if (a.t >= 0f)
                        {
                            a.st = "emerge";
                            a.t = 0f;
                            a.spr?.Play("emerge", true);
                            AddFx("first_arch_dust", a.pos + new Vec2(0, 2), 12f);
                            g.Sfx("chop", 0.5f, -6f);
                        }
                        break;
                    case "emerge":
                        if (a.t >= 0.32f)
                        {
                            a.st = "raise";
                            a.t = 0f;
                            a.spr?.Play("raise", true);
                        }
                        break;
                    case "raise":
                        if (a.slammed)
                        {
                            a.st = "slam";
                            a.t = 0f;
                            a.spr?.Play("slam", true);
                        }
                        break;
                    case "slam":
                        if (a.t >= 0.24f)
                        {
                            a.st = "stuck";
                            a.t = 0f;
                            a.spr?.Play("stuck", true);
                        }
                        break;
                    case "stuck":
                        if (a.t >= 1.5f) Sink(a);
                        break;
                    case "sway":
                        if (a.t >= 1.2f) Sink(a);
                        break;
                    case "sink":
                        if (a.t >= 0.32f) a.Remove();
                        break;
                }
                if (a.flash > 0f && a.spr != null && a.st == "stuck") a.spr.flash = a.flash;
            }
        }

        // ---- a root sweeps the floor from the fence

        void DoSweep(float dt, Player pl)
        {
            stateT -= dt;
            memCd -= dt;
            if (sub == 0)
            {
                stateT = Wait(0.3f);
                sub = 1;
                g.Sfx("roar", 1.3f, -9f);
            }
            else if (sub == 1 && stateT <= 0f)
            {
                var box = ArenaBox;
                bool beside = pl.pos.y < pos.y + 30f && Math.Abs(pl.pos.x - pos.x) > 96f;
                float y0 = beside ? Mth.Clamp(pl.pos.y, box.y + 10f, pos.y + 30f) : Mth.Clamp(pl.pos.y, pos.y + 36f, box.Bottom - 10f);
                bool fromLeft = pl.pos.x > box.Center.x;
                var rows = new List<float> { y0 };
                if (phase >= 3 && !beside)
                {
                    // two lanes with the player between them, or beside them
                    float off = g.Rnd.Chance(0.5f) ? 46f : -46f;
                    float y1 = Mth.Clamp(y0 + off, pos.y + 36f, box.Bottom - 10f);
                    if (Math.Abs(y1 - y0) > 30f) rows.Add(y1);
                }
                for (int k = 0; k < rows.Count; k++)
                {
                    float yy = rows[k];
                    bool left = k == 0 ? fromLeft : !fromLeft;
                    Vec2 a = new Vec2(left ? box.x - 4f : box.Right + 4f, yy), b = new Vec2(left ? box.Right + 4f : box.x - 4f, yy);
                    if (beside)
                    {
                        // from the arch's side out to the fence
                        bool right = pl.pos.x > pos.x;
                        a = new Vec2(pos.x + (right ? 90f : -90f), yy);
                        b = new Vec2(right ? box.Right + 4f : box.x - 4f, yy);
                        left = right;           // "left" here means it travels toward +x
                    }
                    var z = Lane(a, b, 22f, 1.05f + k * 0.35f, 20f);
                    Vec2 aa = a, bb = b;
                    z.onFire = _ =>
                    {
                        AddLash(aa, bb, 0.55f);
                        AddFx("first_arch_dust", aa + new Vec2(left ? 8f : -8f, 4f), 10f);
                        g.Sfx("swing", 0.45f, -2f);
                        Shake(3f);
                    };
                    AddFx("first_arch_dust", a + new Vec2(left ? 10f : -10f, 6f), 6f);
                }
                sub = 2;
                stateT = Wait(1.2f) + (rows.Count - 1) * 0.35f;
            }
            else if (sub == 2 && stateT <= 0f) Idle(Gap(1.2f));
        }

        void AddLash(Vec2 a, Vec2 b, float dur)
        {
            if (lashes.Count >= 8) lashes.RemoveAt(0);
            lashes.Add(new Lash { a = a, b = b, dur = dur });
        }

        // ---- spikes that follow the player

        void DoSpikes(float dt, Player pl)
        {
            stateT -= dt;
            memCd -= dt;
            if (sub == 0)
            {
                stateT = Wait(0.5f);
                sub = 1;
                g.Sfx("chop", 0.4f, -4f);
                bursts = phase >= 3 ? 13 : 10;
            }
            else if (sub == 1 && stateT <= 0f)
            {
                SpikeAt(pl.pos + (pl.velocity * 0.12f));
                bursts--;
                stateT = Wait(0.2f);
                if (bursts <= 0)
                {
                    sub = 2;
                    stateT = Wait(0.6f);
                }
            }
            else if (sub == 2 && stateT <= 0f) Idle(Gap(1.1f));
        }

        int bursts;

        void SpikeAt(Vec2 p)
        {
            p = ClampToArena(p, 16f);
            if (p.y < pos.y + 16f && Math.Abs(p.x - pos.x) < 96f) return;
            if (pending.Count >= MaxSpikes) return;
            var z = Blast(p, 13f, 0.62f, 12f);
            Vec2 at = p;
            z.onFire = _ =>
            {
                if (spikes.Count >= MaxSpikes) spikes.RemoveAt(0);
                spikes.Add(new Spike { pos = at });
                map.bullets.SparkAt(at, Root, 4);
            };
            pending.Add(new Pending { z = z, pos = p });
            g.Sfx("chop", 0.7f + look.Float() * 0.3f, -12f);
        }

        void StepSpikes(float dt)
        {
            for (int i = spikes.Count - 1; i >= 0; i--)
            {
                var s = spikes[i];
                s.t += dt;
                if (s.t >= 0.75f) spikes.RemoveAt(i);
                else spikes[i] = s;
            }
            for (int i = pending.Count - 1; i >= 0; i--)
                if (pending[i].z.fired || pending[i].z.done) pending.RemoveAt(i);
        }

        // ---- what it caught, sent back

        protected override float DamageMult(HitInfo info)
        {
            if (info.bullet && info.team == "player" && !dying)
            {
                caughtT = 0f;
                sinceCaught = 0f;
                if (motes.Count < MaxMotes && info.hasDir) motes.Add(info.dir.Normalized());
            }
            return 0.5f;                // behind its roots
        }

        void DoSend(float dt, Player pl)
        {
            stateT -= dt;
            if (sub == 0)
            {
                stateT = Wait(0.6f);
                sub = 1;
                if (spr != null) spr.Play("send", true);
                g.Sfx("gate", 1.5f, -6f);
            }
            else if (sub == 1 && stateT <= 0f)
            {
                Vec2 from = BodyCenter();
                int n = motes.Count;
                Vec2 aim = (pl.Center() - from).Normalized();
                if (aim.y < 0.2f) aim = new Vec2(aim.x, 0.2f).Normalized();
                float spread = Mth.DegToRad(10f + 5f * n);
                for (int i = 0; i < n; i++)
                {
                    float t = n == 1 ? 0f : (float)i / (n - 1) - 0.5f;
                    Vec2 d = aim.Rotated(t * spread);
                    ShootEx(new Bullets.Shot { pos = from + d * 20f, vel = d * (118f + (i % 2) * 16f), dmg = 6f, left = 420f, color = Teal, radius = 2.5f });
                }
                motes.Clear();
                sends++;
                AddFx("first_arch_flare", HeartAt, 12f);
                g.Sfx("shotgun", 1.3f, -5f);
                sub = 2;
                stateT = Wait(0.7f);
                if (!toldSend && sends == 1)
                {
                    toldSend = true;
                    map.bullets.Text(HeartAt + new Vec2(0, -26), "your shots, sent back", Gold);
                }
            }
            else if (sub == 2 && stateT <= 0f) Idle(Gap(1.0f));
        }

        // ------------------------------------------------------------ memories

        void DoRemember(float dt, Player pl)
        {
            stateT -= dt;
            if (sub == 0)
            {
                memKind = memQueue.Count > 0 ? memQueue.Dequeue() : memPool[poolAt++ % memPool.Count];
                memHurt = false;
                breakable = false;
                stateT = Wait(1.1f);
                sub = 1;
                SayAt(MemName[memKind]);
                g.Sfx("gate", 0.55f, -1f);
                g.Sfx("clean", 0.4f, -6f);
                AddFx("first_arch_flare", HeartAt, 8f);
                if (!memToldHint[memKind])
                {
                    memToldHint[memKind] = true;
                    g.Toast(MemHint[memKind] + (memDone == 0 ? " Survive it and the heart is bare." : ""));
                }
                foreach (var a in arms)
                    if (!a.removed && a.st != "sink") Sink(a);
            }
            else if (sub == 1 && stateT <= 0f)
            {
                Go("memory", 0f);
                sub = 0;
                memT = 0f;
                StartMemory(pl);
            }
        }

        void StartMemory(Player pl)
        {
            switch (memKind)
            {
                case MHarrow:
                    charges = phase >= 4 ? 4 : 3;
                    stateT = 0.2f;
                    break;
                case MBell:
                    tolls = phase >= 4 ? 4 : 3;
                    stateT = Wait(0.5f);
                    break;
                case MWind:
                    windAng = pl.pos.x < ArenaCenter.x ? Mth.Pi : 0f;
                    // it blows toward the side the player is on, so there is room to lean into it
                    windT = 0f;
                    windTurn = phase >= 4 ? 3.2f : 3.8f;
                    windPush = 0f;
                    seedT = 0.6f;
                    spikeT = 2.2f;
                    bursts = 4;
                    stateT = 7.6f;
                    sub = 0;
                    break;
                case MDoors:
                    RaiseDoors(pl);
                    lunges = 3;
                    stateT = Wait(1.4f);
                    spikeT = 1.6f;
                    break;
                case MSelf:
                    SpawnCopy(pl);
                    stateT = phase >= 4 ? 8f : 9f;
                    spikeT = 1.4f;
                    bursts = 4;
                    break;
            }
        }

        void DoMemory(float dt, Player pl)
        {
            memT += dt;
            switch (memKind)
            {
                case MHarrow: MemHarrow(dt, pl); break;
                case MBell: MemBell(dt, pl); break;
                case MWind: MemWind(dt, pl); break;
                case MDoors: MemDoors(dt, pl); break;
                case MSelf: MemSelf(dt, pl); break;
            }
        }

        /// The memory is over: tidy away what it brought, and if it was
        /// survived, the heart is bare.
        void EndMemory(bool survived)
        {
            breakable = true;
            ghostOn = false;
            windPush = 0f;
            foreach (var z in bramble) z.done = true;
            bramble.Clear();
            furrowFade = 4f;
            for (int i = 0; i < 2; i++)
                if (doors[i] != null) doors[i].open = false;
            if (copy != null && !copy.removed)
            {
                AddFx("first_arch_shards", copy.pos, 10f);
                copy.Remove();
            }
            copy = null;
            echoes.Clear();
            int kind = memKind;
            memKind = -1;
            memCd = phase == 1 ? 12f : phase == 2 ? 10f : phase == 3 ? 8.5f : 6.5f;
            if (!survived)
            {
                if (state == "memory" || state == "remember") Idle(0.6f);
                return;
            }
            memDone++;
            bool clean = !memHurt;
            bareFromMemory = true;
            Stun(clean ? 5f : 3f, clean ? "UNTOUCHED: the heart is bare for five seconds!" : "SURVIVED: the heart is bare!");
            AddFx("first_arch_flare", HeartAt, 9f);
            g.Sfx("gate", 0.8f, -2f);
            if (!toldBare)
            {
                toldBare = true;
                g.Toast("The memory is over and the roots have let go of the heart. Hit it now: it takes double. Get through a memory without being hit and it stays bare longer.");
            }
        }

        // ---- the harvester

        void MemHarrow(float dt, Player pl)
        {
            stateT -= dt;
            if (ghostOn)
            {
                ghostT += dt;
                float k = Mth.Clamp(ghostT / ghostDur, 0f, 1f);
                Vec2 at = ghostA.Lerp(ghostB, k);
                // it ploughs as it goes
                var box = ArenaBox;
                if (k > 0f && k < 1f && at.x > box.x + 6 && at.x < box.Right - 6)
                {
                    if (furrows.Count == 0 || furrows[furrows.Count - 1].pos.DistanceTo(at) >= 13f)
                    {
                        if (furrows.Count >= MaxFurrows) furrows.RemoveAt(0);
                        furrows.Add(new Furrow { pos = (at + new Vec2(0, 4)).Round(), v = furrows.Count % 2 });
                    }
                }
                if (ghostT >= ghostDur + 0.25f) ghostOn = false;
            }
            if (sub == 0 && stateT <= 0f)
            {
                if (charges <= 0)
                {
                    sub = 1;
                    stateT = 0.6f;
                    return;
                }
                charges--;
                var box = ArenaBox;
                float y = Mth.Clamp(pl.pos.y + 2f, pos.y + 40f, box.Bottom - 12f);
                ghostLeft = !ghostLeft;
                ghostA = new Vec2(ghostLeft ? box.x - 70f : box.Right + 70f, y);
                ghostB = new Vec2(ghostLeft ? box.Right + 70f : box.x - 70f, y);
                float warn = phase >= 4 ? 0.9f : 1.05f;
                ghostDur = 0.62f;
                // the lane, swept in six pieces as the ghost passes over them
                int n = 6;
                for (int i = 0; i < n; i++)
                {
                    Vec2 a = ghostA.Lerp(ghostB, (float)i / n), b = ghostA.Lerp(ghostB, (float)(i + 1) / n);
                    var z = Lane(a, b, 40f, warn + ghostDur * (i + 0.5f) / n, 24f, Teal);
                    if (i == 0)
                        z.onFire = _ =>
                        {
                            g.Sfx("roar", 1.1f, -4f);
                            g.Sfx("shotgun", 0.5f, -8f);
                            Shake(4f);
                        };
                }
                ghostOn = true;
                ghostT = -Wait(warn);
                stateT = Wait(warn) + ghostDur + (phase >= 4 ? 0.35f : 0.55f);
                if (!toldFurrow && furrows.Count > 6)
                {
                    toldFurrow = true;
                    map.bullets.Text(pl.pos + new Vec2(0, -44), "the furrows drag at you", Gold);
                }
            }
            else if (sub == 1 && stateT <= 0f) EndMemory(true);
        }

        const float FurrowLife = 9f;

        void StepFurrows(float dt, Player pl)
        {
            // each furrow closes up on its own a while after it was ploughed
            for (int i = furrows.Count - 1; i >= 0; i--)
            {
                var f = furrows[i];
                f.age += dt * (furrowFade > 0f ? 3f : 1f);
                if (f.age >= FurrowLife) furrows.RemoveAt(i);
                else furrows[i] = f;
            }
            furrowFade = Math.Max(0f, furrowFade - dt);
            if (furrows.Count == 0 || pl.rollT > 0f) return;
            Vec2 feet = pl.pos;
            foreach (var f in furrows)
                if (f.age < FurrowLife - 0.8f && f.pos.DistanceSqTo(feet) < 10f * 10f)
                {
                    pl.drift -= pl.velocity * 0.45f;
                    break;
                }
        }

        // ---- the bell

        void MemBell(float dt, Player pl)
        {
            stateT -= dt;
            if (sub == 0 && stateT <= 0f)
            {
                if (tolls <= 0)
                {
                    sub = 1;
                    stateT = 2.2f;          // the last ring is still crossing the floor
                    return;
                }
                tolls--;
                int count = (phase >= 4 ? 4 : 3) - tolls;
                // the first gap opens toward the player; each one after it a little further round,
                // so the player walks along the ring from gap to gap
                float toward = (pl.pos - pos).Angle();
                float off = (count - 1) * 0.42f + g.Rnd.Range(0f, 0.22f);
                if (count > 1 && g.Rnd.Chance(0.5f)) off = -off;
                float gapAt = Mth.Clamp(toward + off, 0.3f, Mth.Pi - 0.3f);
                Wave(pos + new Vec2(0, -4), 34f, 100f, 4.4f, 10f, Teal, gapAt, 1.1f);
                map.bullets.Text(HeartAt + new Vec2(0, -30), count == 1 ? "ONE" : count == 2 ? "TWO" : count == 3 ? "THREE" : "FOUR", Teal);
                g.Sfx("gate", 0.5f + 0.06f * count, -1f);
                g.Sfx("clean", 0.4f + 0.05f * count, -7f);
                Shake(2f);
                AddFx("first_arch_flare", HeartAt, 10f);
                stateT = Wait(phase >= 4 ? 1.15f : 1.35f);
            }
            else if (sub == 1 && stateT <= 0f) EndMemory(true);
        }

        // ---- the wind

        void MemWind(float dt, Player pl)
        {
            stateT -= dt;
            windT += dt;
            var box = ArenaBox;
            // the first 1.2 s and the turn: the streaks show where it will blow before it does
            bool turning = windT >= windTurn && windT < windTurn + 1.2f;
            if (sub == 0 && windT >= 1.2f)
            {
                sub = 1;
                PlantBramble(windAng);
                g.Sfx("swing", 0.4f, -2f);
            }
            if (sub == 1 && windT >= windTurn)
            {
                sub = 2;
                windAng += Mth.Pi;
                foreach (var z in bramble) z.done = true;
                bramble.Clear();
                PlantBramble(windAng);
                map.bullets.Text(pl.pos + new Vec2(0, -46), "the wind turns", Gold);
                g.Sfx("swing", 0.55f, -3f);
            }
            float want = sub == 0 || turning ? 0f : (phase >= 4 ? 72f : 66f);
            windPush = Mth.Lerp(windPush, want, Math.Min(1f, 3f * dt));
            // seeds on the wind, from the side it blows from
            seedT -= dt;
            if (seedT <= 0f && sub >= 1 && !turning)
            {
                seedT = Wait(phase >= 4 ? 0.26f : 0.3f);
                Vec2 d = Vec2.FromAngle(windAng);
                // most come along the floor anywhere; every third one along the player's own row
                float y = (seeds++ % 2 == 1) ? Mth.Clamp(pl.pos.y + g.Rnd.Range(-8f, 8f), box.y + 12f, box.Bottom - 12f) : g.Rnd.Range(pos.y + 40f, box.Bottom - 12f);
                Vec2 from = new Vec2(d.x > 0 ? box.x + 4f : box.Right - 4f, y);
                // a row that runs behind the arch: the seed comes from the arch's far edge
                if (y < pos.y + 12f && (d.x > 0 ? pl.pos.x > pos.x : pl.pos.x < pos.x)) from = new Vec2(pos.x + (d.x > 0 ? 92f : -92f), y);
                ShootEx(new Bullets.Shot { pos = from, vel = d * 104f, dmg = 10f, left = box.w, color = Root, radius = 2.5f, wave = 6f, wavePhase = g.Rnd.Float() * 6f });
            }
            // and the spikes come for you while you lean into it
            if (sub >= 1 && stateT > 1.2f)
            {
                spikeT -= dt;
                if (spikeT <= 0f)
                {
                    SpikeAt(pl.pos + pl.velocity * 0.15f);
                    bursts--;
                    spikeT = Wait(0.24f);
                    if (bursts <= 0)
                    {
                        bursts = 6;
                        spikeT = Wait(1.1f);
                    }
                }
            }
            if (stateT <= 0f) EndMemory(true);
        }

        /// Root thorns along the fence the wind blows toward.
        void PlantBramble(float ang)
        {
            var box = ArenaBox;
            bool right = MathF.Cos(ang) > 0f;
            float x = right ? box.Right - 14f : box.x + 14f;
            for (float y = box.y + 18f; y <= box.Bottom; y += 46f)
            {
                var z = Pool(new Vec2(x, y), 24f, 99f, 16f, Bark.Lightened(0.15f), 0.7f, 1.0f);
                z.sprite = "first_arch_bramble";
                bramble.Add(z);
            }
        }

        // ---- the doors

        static readonly Vec2[] Sockets =
        {
            new Vec2(-232, -30), new Vec2(232, -30), new Vec2(-196, 120), new Vec2(196, 120),
            new Vec2(-70, 150), new Vec2(70, 150), new Vec2(-262, 60), new Vec2(262, 60),
        };

        void RaiseDoors(Player pl)
        {
            int ia = -1, ib = -1;
            float best = -1f;
            for (int tries = 0; tries < 24; tries++)
            {
                int i = g.Rnd.Int(Sockets.Length), j = g.Rnd.Int(Sockets.Length);
                if (i == j) continue;
                Vec2 p = ArenaCenter + Sockets[i], q = ArenaCenter + Sockets[j];
                float d = p.DistanceTo(q);
                if (d < 240f) continue;
                if (p.DistanceTo(pl.pos) < 50f || q.DistanceTo(pl.pos) < 50f) continue;
                float score = d + g.Rnd.Range(0f, 120f);
                if (score > best) { best = score; ia = i; ib = j; }
            }
            if (ia < 0) { ia = 2; ib = 3; }
            for (int k = 0; k < 2; k++)
            {
                var d = new Door { pos = (ArenaCenter + Sockets[k == 0 ? ia : ib]).Round() };
                doors[k] = d;
                var z = Blast(d.pos + new Vec2(0, -2), 24f, 0.8f, 10f, Teal);
                var dd = d;
                z.onFire = _ =>
                {
                    dd.open = true;
                    dd.rise = 0f;
                    AddFx("first_arch_dust", dd.pos + new Vec2(0, 2), 10f);
                    g.Sfx("gate", 0.9f, -4f);
                };
            }
        }

        bool DoorsOpen => doors[0] != null && doors[1] != null && doors[0].open && doors[1].open;

        void StepDoors(float dt, Player pl)
        {
            for (int i = 0; i < 2; i++)
            {
                var d = doors[i];
                if (d == null) continue;
                d.flare = Math.Max(0f, d.flare - dt);
                if (d.open) d.rise = Math.Min(1f, d.rise + dt / 0.5f);
                else if (d.rise > 0f || d.flare > 0f)
                {
                    d.rise -= dt / 0.4f;
                    if (d.rise <= 0f) doors[i] = null;
                }
                else if (memKind != MDoors) doors[i] = null;
            }
            if (!DoorsOpen || doorCd > 0f || pl.dead) return;
            for (int i = 0; i < 2; i++)
            {
                var d = doors[i];
                if (d.rise < 1f) continue;
                if (pl.pos.DistanceTo(d.pos + new Vec2(0, -2)) > 9f) continue;
                if (lastPl.DistanceTo(d.pos + new Vec2(0, -2)) <= 9f) continue;
                var o = doors[1 - i];
                Vec2 dir = (pl.pos - lastPl);
                Vec2 outAt = o.pos + new Vec2(0, dir.y < -0.1f ? -16f : 16f);
                if (outAt.y < pos.y + 20f && Math.Abs(outAt.x - pos.x) < 100f) outAt = o.pos + new Vec2(0, 16f);
                pl.Teleport(ClampToArena(outAt, 14f));
                lastPl = pl.pos;
                doorCd = 0.7f;
                d.flare = o.flare = 0.5f;
                AddFx("first_arch_flare", d.pos + new Vec2(0, -14), 14f);
                AddFx("first_arch_flare", o.pos + new Vec2(0, -14), 14f);
                g.Sfx("gate", 1.4f, -4f);
                // the spikes were following feet that are not there any more
                trailLost = 1.3f;
                foreach (var p in pending) p.z.done = true;
                pending.Clear();
                map.bullets.Text(pl.pos + new Vec2(0, -46), toldDoor ? "lost your trail" : "through the door: the spikes lost your trail", Gold);
                toldDoor = true;
                break;
            }
        }

        void MemDoors(float dt, Player pl)
        {
            stateT -= dt;
            // the spikes chase, all the time the doors are up
            if (DoorsOpen && trailLost <= 0f)
            {
                spikeT -= dt;
                if (spikeT <= 0f)
                {
                    spikeT = Wait(phase >= 4 ? 0.26f : 0.3f);
                    SpikeAt(pl.pos + pl.velocity * 0.1f);
                }
            }
            if (sub == 0 && stateT <= 0f)
            {
                if (!DoorsOpen) { stateT = 0.3f; return; }
                if (lunges <= 0)
                {
                    sub = 2;
                    stateT = 1.6f;
                    return;
                }
                lunges--;
                // into the door nearer to it, out of the other
                int into = doors[0].pos.DistanceTo(pos) < doors[1].pos.DistanceTo(pos) ? 0 : 1;
                if (lunges % 2 == 1) into = 1 - into;
                var a = doors[into];
                var b = doors[1 - into];
                a.flare = 0.6f;
                b.flare = 1.4f;
                Vec2 d = (pl.pos - b.pos).Normalized();
                if (d.LengthSq() < 0.5f) d = Vec2.Down;
                Vec2 from = b.pos + d * 14f + new Vec2(0, -2);
                Vec2 to = from + d * 300f;
                var box = ArenaBox;
                to = new Vec2(Mth.Clamp(to.x, box.x, box.Right), Mth.Clamp(to.y, box.y, box.Bottom));
                lungeFrom = a.pos;
                AddFx("first_arch_dust", a.pos + new Vec2(0, 2), 10f);
                var z = Lane(from, to, 22f, 0.95f, 20f, Teal);
                Vec2 ff = from, tt = to;
                z.onFire = _ =>
                {
                    AddLash(ff, tt, 0.6f);
                    g.Sfx("swing", 0.6f, -2f);
                    Shake(3f);
                };
                g.Sfx("gate", 0.7f, -4f);
                stateT = Wait(2.2f);
            }
            else if (sub == 2 && stateT <= 0f) EndMemory(true);
        }

        // ---- yourself

        void SpawnCopy(Player pl)
        {
            var c = new Copy(this);
            c.onHit = (bp, amount, info) =>
            {
                var cc = (Copy)bp;
                if (cc.broken) return false;
                cc.hp -= 1f;
                map.bullets.SparkAt(cc.pos + new Vec2(0, -14), TealHot, 4);
                if (cc.hp > 0f) map.bullets.Text(cc.pos + new Vec2(0, -36), ((int)cc.hp).ToString(), TealHot);
                return true;
            };
            var box = ArenaBox;
            // the mirror stands a little to one side of the player, on the side with more room
            mirrorX = pl.pos.x + (pl.pos.x < box.Center.x ? 90f : -90f);
            copy = Spawn(c, MirrorOf(pl.pos));
            AddFx("first_arch_flare", copy.pos + new Vec2(0, -16), 10f);
            g.Sfx("gate", 1.1f, -3f);
            echoes.Clear();
            copyAimT = 1.6f;
        }

        float copyAimT;

        Vec2 MirrorOf(Vec2 p)
        {
            Vec2 m = new Vec2(mirrorX * 2f - p.x, p.y);
            m = ClampToArena(m, 12f);
            // never inside the arch or its spreading feet
            if (m.y < pos.y + 26f && Math.Abs(m.x - pos.x) < 112f) m = new Vec2(m.x, pos.y + 26f);
            return m;
        }

        void StepCopy(float dt, Player pl)
        {
            if (copy == null || copy.removed) return;
            // the mirror drifts after the player, slowly, so the copy stays in sight
            float off = pl.pos.x - mirrorX;
            float want = Math.Abs(off) > 130f ? pl.pos.x - Math.Sign(off) * 130f : Math.Abs(off) < 50f && Math.Abs(off) > 6f ? pl.pos.x - Math.Sign(off) * 50f : mirrorX;
            mirrorX += Mth.Clamp(want - mirrorX, -24f * dt, 24f * dt);
            var bx = ArenaBox;
            mirrorX = Mth.Clamp(mirrorX, bx.x + 40f, bx.Right - 40f);
            copy.MoveTo(MirrorOf(pl.pos));
            copy.raise = Math.Max(0f, copy.raise - dt);
            // your shots: each one you fire, it fires back a moment later, mirrored
            var list = map.bullets.list;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (!b.fromPlayer || b.left <= 0f || !b.gun) continue;
                float sp = b.vel.Length();
                if (b.flown <= 0f || b.flown > sp * Game.Tick * 1.05f) continue;      // only shots fired this tick
                if (echoes.Count >= 6) break;
                if (echoes.Count > 0 && echoes[echoes.Count - 1].t > 0.3f - 0.12f) continue;
                echoes.Add(new Echo { dir = new Vec2(-b.vel.x, b.vel.y) / sp, t = 0.3f, speed = Math.Min(sp, 230f) * 0.75f });
                copy.raise = 0.3f;
            }
            // and it has learned to aim: every so often it lifts its gun at you (it flashes), then fires
            copyAimT -= dt;
            if (copyAimT <= 0f && echoes.Count < 6)
            {
                copyAimT = Wait(phase >= 4 ? 1.35f : 1.6f);
                Vec2 aim = (pl.pos - copy.pos).Normalized();
                if (aim.LengthSq() < 0.5f) aim = new Vec2(Math.Sign(pl.pos.x - copy.pos.x + 0.01f), 0f);
                echoes.Add(new Echo { dir = aim, t = 0.45f, speed = 135f, fan = 3 });
                copy.raise = 0.45f;
                g.Sfx("reload", 1.3f, -8f);
            }
            for (int i = echoes.Count - 1; i >= 0; i--)
            {
                var e = echoes[i];
                e.t -= dt;
                if (e.t <= 0f)
                {
                    int n = Math.Max(1, e.fan);
                    for (int k = 0; k < n; k++)
                    {
                        Vec2 dd = n == 1 ? e.dir : e.dir.Rotated(Mth.DegToRad(14f) * (k - (n - 1) * 0.5f));
                        Vec2 from = copy.pos + new Vec2(0, -4) + dd * 8f;
                        ShootEx(new Bullets.Shot { pos = from, vel = dd * Math.Max(120f, e.speed), dmg = n > 1 ? 9f : 7f, left = 380f, color = TealHot, radius = 2f });
                    }
                    g.Sfx("shot", 0.7f, -9f);
                    echoes.RemoveAt(i);
                }
                else echoes[i] = e;
            }
            // walking into your own reflection hurts, and the mirror steps back from you
            touchCd -= dt;
            if (touchCd <= 0f && pl.invuln <= 0f && copy.pos.DistanceTo(pl.pos) < 12f)
            {
                pl.TakeDamage(Dmg(12f), new HitInfo { hasDir = true, dir = new Vec2(Math.Sign(pl.pos.x - mirrorX + 0.01f), 0f) });
                touchCd = 1.2f;
                AddFx("first_arch_shards", copy.pos, 12f);
                mirrorX = Mth.Clamp(pl.pos.x + (pl.pos.x < ArenaCenter.x ? 90f : -90f), ArenaBox.x + 40f, ArenaBox.Right - 40f);
                copy.MoveTo(MirrorOf(pl.pos));
                AddFx("first_arch_flare", copy.pos + new Vec2(0, -14), 12f);
            }
            if (copy.hp <= 0f && !copy.broken)
            {
                copy.broken = true;
                map.bullets.Text(copy.pos + new Vec2(0, -40), "SHATTERED", TealHot);
            }
        }

        void MemSelf(float dt, Player pl)
        {
            stateT -= dt;
            // while you face yourself, the roots still come for your feet in short runs
            spikeT -= dt;
            if (spikeT <= 0f && memT > 1.2f)
            {
                SpikeAt(pl.pos + pl.velocity * 0.15f);
                bursts--;
                spikeT = Wait(0.24f);
                if (bursts <= 0)
                {
                    bursts = 4;
                    spikeT = Wait(1.3f);
                }
            }
            if ((copy != null && copy.broken) || stateT <= 0f) EndMemory(true);
        }

        // ------------------------------------------------------------ the last phase: it is breaking

        void Desperate(float dt, Player pl)
        {
            stoneT -= dt;
            if (stoneT > 0f) return;
            stoneT = Wait(InMemory ? 1.5f : 1.15f);
            int live = 0;
            foreach (var s in stones) if (!s.z.fired) live++;
            if (live >= MaxStones) return;
            Vec2 at = g.Rnd.Chance(0.75f) ? pl.pos + new Vec2(g.Rnd.Range(-45f, 45f), g.Rnd.Range(-30f, 30f)) : ArenaPoint(40f);
            at = ClampToArena(at, 18f);
            if (at.y < pos.y + 20f && Math.Abs(at.x - pos.x) < 96f) at = new Vec2(at.x, pos.y + 24f);
            var z = Blast(at, 18f, 1.0f, 14f, StoneC);
            Vec2 aa = at;
            z.onFire = _ =>
            {
                AddFx("first_arch_dust", aa + new Vec2(0, 3), 10f);
                map.bullets.SparkAt(aa, StoneC, 8);
                g.Sfx("break", 0.9f, -8f);
            };
            stones.Add(new Stone { z = z, at = at });
        }

        void StepStones(float dt)
        {
            for (int i = stones.Count - 1; i >= 0; i--)
                if (stones[i].z.fired || stones[i].z.done) stones.RemoveAt(i);
        }

        // ------------------------------------------------------------ effects

        void AddFx(string prop, Vec2 at, float fps, bool flat = false)
        {
            if (fx.Count >= MaxFx) fx.RemoveAt(0);
            fx.Add(new Fx { prop = prop, pos = at, fps = fps, flat = flat, tint = Rgba.White });
        }

        void StepFx(float dt)
        {
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                var e = fx[i];
                e.t += dt * e.fps;
                if (e.t >= Math.Max(1, g.Art.Prop(e.prop).frames)) fx.RemoveAt(i);
                else fx[i] = e;
            }
            for (int i = lashes.Count - 1; i >= 0; i--)
            {
                var l = lashes[i];
                l.t += dt;
                if (l.t >= l.dur) lashes.RemoveAt(i);
                else lashes[i] = l;
            }
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            base.TakeDamage(amount, info);
            hitAnimT = 0.12f;
        }

        // ------------------------------------------------------------ dying

        protected override void OnDying()
        {
            ghostOn = false;
            windPush = 0f;
            motes.Clear();
            echoes.Clear();
            pending.Clear();
            spikes.Clear();
            lashes.Clear();
            bramble.Clear();
            stones.Clear();
            furrowFade = 1.2f;
            for (int i = 0; i < 2; i++) if (doors[i] != null) doors[i].open = false;
            copy = null;
            map.bullets.Text(pos + new Vec2(0, 22f), "THE LIGHT GOES OUT", Teal.Lightened(0.3f));
        }

        protected override void DyingTick(float dt)
        {
            StepFx(dt);
            furrowFade = 1f;
            for (int i = furrows.Count - 1; i >= 0; i--)
            {
                var fu = furrows[i];
                fu.age += dt * 4f;
                if (fu.age >= FurrowLife) furrows.RemoveAt(i);
                else furrows[i] = fu;
            }
            for (int i = 0; i < 2; i++)
                if (doors[i] != null)
                {
                    doors[i].rise -= dt / 0.4f;
                    if (doors[i].rise <= 0f) doors[i] = null;
                }
            if (look.Chance(dt * 6f))
            {
                Vec2 at = pos + new Vec2(look.Range(-60f, 60f), look.Range(-150f, -40f));
                AddFx("first_arch_dust", at, 12f);
            }
        }

        public override void OnDefeated()
        {
            base.OnDefeated();
            foreach (var c in walls) map.physics.RemoveStatic(c);
            walls.Clear();
        }

        // ------------------------------------------------------------ drawing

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

        public override void Draw(Frame f)
        {
            var r = f.world;
            var pl = map.player;
            float clk = g.Clock;

            // ---- on the ground
            r.layer = Layers.Decal;
            r.key = 0;
            foreach (var fu in furrows)
                r.Prop(fu.v == 0 ? "first_arch_furrow_a" : "first_arch_furrow_b", fu.pos.x, fu.pos.y, 0, false, new Rgba(1, 1, 1, Mth.Clamp((FurrowLife - fu.age) / 0.8f, 0f, 1f)));
            // the spikes burrowing toward you: a crack in the weave from one mark to the next
            for (int i = 0; i < pending.Count; i++)
            {
                var pz = pending[i];
                if (pz.z.done) continue;
                r.Prop("first_arch_spike", pz.pos.x, pz.pos.y, 0);
                if (i > 0 && !pending[i - 1].z.done && pending[i - 1].pos.DistanceTo(pz.pos) < 90f)
                {
                    Vec2 a = pending[i - 1].pos, b = pz.pos;
                    float len = a.DistanceTo(b);
                    int n = Math.Max(1, (int)(len / 5f));
                    for (int k = 1; k < n; k++)
                    {
                        Vec2 m = a.Lerp(b, (float)k / n).Round();
                        r.Rect(m.x, m.y, 1, 1, (k % 2 == 0 ? Bark : Ink).WithA(0.85f));
                    }
                }
            }
            // the wind: streaks along the floor, and the arrow under the player
            if (state == "memory" && memKind == MWind && !dying)
            {
                Vec2 d = Vec2.FromAngle(windAng);
                bool warn = windT < 1.2f || (windT >= windTurn && windT < windTurn + 1.2f);
                Vec2 dd = d;
                var box = ArenaBox;
                if (warn)
                {
                    // where it is about to blow: rows of arrows creeping that way
                    Vec2 side = dd.Orthogonal();
                    float drift = Mth.Fmod(clk * 24f, 48f);
                    for (float gx = box.x + 24f; gx < box.Right; gx += 48f)
                        for (float gy = box.y + 28f; gy < box.Bottom; gy += 48f)
                        {
                            Vec2 c = new Vec2(gx + dd.x * drift - (dd.x > 0 ? 24f : -24f), gy + ((int)(gx / 48f) % 2) * 24f);
                            if (c.y < pos.y + 14f && Math.Abs(c.x - pos.x) < 100f) continue;
                            if (c.x < box.x + 4f || c.x > box.Right - 4f) continue;
                            c = c.Round();
                            var col = Gold.WithA(0.75f);
                            r.Line(c - dd * 4f + side * 4f, c, 1f, col);
                            r.Line(c - dd * 4f - side * 4f, c, 1f, col);
                        }
                }
                else
                    for (int i = 0; i < 44; i++)
                    {
                        float y = box.y + 20f + ((i * 37) % (box.h - 20f));
                        float x = box.x + Mth.Fmod(i * 97f + clk * 300f * dd.x + 4000f, box.w);
                        Vec2 a = new Vec2(x, y).Round();
                        if (a.y < pos.y + 10f && Math.Abs(a.x - pos.x) < 96f) continue;
                        float len = 16f + (i % 3) * 6f;
                        r.Line(a, a + dd * len, 1f, Root.WithA(0.6f));
                        if (i % 4 == 0) r.Prop("first_arch_fluff", a.x + dd.x * len, a.y, (int)(clk * 8f + i) % 4);
                    }
                if (pl != null)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        Vec2 c = pl.pos + new Vec2(0, 6) + dd * (10f + k * 7f + (clk * 20f) % 7f);
                        Vec2 side = dd.Orthogonal() * 3f;
                        var col = (warn ? Gold : Root).WithA(0.8f);
                        r.Line(c - dd * 3f + side, c, 1f, col);
                        r.Line(c - dd * 3f - side, c, 1f, col);
                    }
                }
            }
            foreach (var e in fx)
                if (e.flat) r.Prop(e.prop, e.pos.x, e.pos.y, (int)e.t);

            // ---- the arch, its heart, and what is in its span
            r.layer = Layers.Sorted;
            r.key = pos.y;
            // a shadow under each pillar; the span itself is open and casts none
            for (int s = -1; s <= 1; s += 2)
                r.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = MathF.Round(pos.x + s * 52f - 32f), y = pos.y - 7f, w = 64f, h = 14f, tint = Rgba.White });
            DrawSprite(f);
            if (phase >= 3 && !dying)
            {
                r.Prop("first_arch_cracks", pos.x, pos.y, 0, false, new Rgba(1f, 1f, 1f, phase >= 4 ? 1f : 0.6f));
            }
            if (memAlpha > 0f && !dying)
            {
                int mk = memKind >= 0 ? memKind : lastMem;
                if (mk >= 0)
                {
                    lastMem = mk;
                    float bob = MathF.Round(MathF.Sin(clk * 2.4f));
                    float sw = 0f;
                    if (mk == MBell && state == "memory") sw = MathF.Round(MathF.Sin(clk * 6f) * 2f);
                    r.Prop("first_arch_memory", pos.x + sw, pos.y - 96f + bob, mk, false, new Rgba(1f, 1f, 1f, 0.85f * memAlpha));
                }
            }
            // what it caught, circling the heart
            if (!dying)
            {
                int n = motes.Count;
                bool hot = state == "send" && sub == 1;
                for (int i = 0; i < n; i++)
                {
                    float ang = clk * (hot ? 7f : 2.2f) + i * Mth.Tau / Math.Max(1, n);
                    float rr = hot ? 12f + 3f * MathF.Sin(clk * 30f) : 18f;
                    Vec2 m = HeartAt + new Vec2(MathF.Cos(ang) * rr, MathF.Sin(ang) * rr * 0.8f);
                    r.Prop("first_arch_mote", m.x, m.y, (int)(clk * 6f + i) % 2);
                }
            }
            float glow = stunT > 0f ? 0.9f : InMemory ? 0.7f : 0.45f;
            if (dying) glow = 0.2f;
            f.Light(HeartAt, Teal, stunT > 0f ? 80f : 60f, glow);

            // ---- the doors
            for (int i = 0; i < 2; i++)
            {
                var d = doors[i];
                if (d == null) continue;
                r.layer = Layers.Sorted;
                r.key = d.pos.y;
                int fr = d.rise < 1f ? Math.Min(2, (int)(d.rise * 3f)) : 3 + (int)(clk * 8f + i * 2) % 4;
                float k = 1f + Math.Min(1f, d.flare * 2f) * 0.6f;
                r.Prop("first_arch_door", d.pos.x, d.pos.y, fr, i == 1, new Rgba(k, k, k, 1f));
                f.Light(d.pos + new Vec2(0, -20), Teal, 40f + 20f * d.flare, 0.35f + 0.4f * Math.Min(1f, d.flare));
            }

            // ---- the ghost of the harvester
            if (ghostOn)
            {
                float k = Mth.Clamp(ghostT / ghostDur, 0f, 1f);
                Vec2 at = ghostA.Lerp(ghostB, k);
                float a = ghostT < 0f ? 0.6f + 0.25f * MathF.Sin(clk * 12f) : 1f;
                if (ghostT < 0f) at = ghostA + (ghostB - ghostA).Normalized() * (96f + 6f * MathF.Sin(clk * 20f));
                r.layer = Layers.Sorted;
                r.key = at.y;
                r.Prop("first_arch_harrow", at.x, at.y + 6f, (int)(clk * (ghostT < 0f ? 6f : 18f)) % 4, !ghostLeft, new Rgba(1f, 1f, 1f, a));
                f.Light(at + new Vec2(0, -30), Teal, 60f, 0.4f);
            }

            // ---- spikes up
            foreach (var s in spikes)
            {
                r.layer = Layers.Sorted;
                r.key = s.pos.y;
                int fr = s.t < 0.06f ? 1 : s.t < 0.35f ? 2 : s.t < 0.55f ? 3 : 4;
                r.Prop("first_arch_spike", s.pos.x, s.pos.y, fr);
            }

            // ---- the lash: a root along a lane, out and back
            foreach (var l in lashes)
            {
                float u = l.t / l.dur;
                float reach = u < 0.4f ? u / 0.4f : 1f - (u - 0.4f) / 0.6f * 0.95f;
                Vec2 dir = (l.b - l.a).Normalized();
                float len = l.a.DistanceTo(l.b) * Mth.Clamp(reach, 0f, 1f);
                float rot = MathF.Atan2(dir.y, dir.x);
                r.layer = Layers.Sorted;
                for (float s = 0f; s < len - 12f; s += 16f)
                {
                    Vec2 p = l.a + dir * s + dir.Orthogonal() * MathF.Round(MathF.Sin(s * 0.08f + l.t * 18f) * 2f);
                    r.key = p.y;
                    PropQ(r, "first_arch_lash", p, ((int)(s / 16f) + (int)(l.t * 12f)) % 2, Rgba.White, rot);
                }
                Vec2 tip = l.a + dir * len;
                r.key = tip.y;
                PropQ(r, "first_arch_lash_tip", tip, (int)(l.t * 12f) % 2, Rgba.White, rot);
            }

            // ---- the copy of you
            if (copy != null && !copy.removed && pl != null)
                DrawCopy(f, pl);

            // ---- falling stones, over everything while they fall
            r.layer = Layers.Fx;
            r.key = 0;
            foreach (var s in stones)
            {
                if (s.z.fired || s.z.done) continue;
                float k = s.z.WarnProgress;
                float hgt = (1f - k * k) * 150f;
                r.Prop("first_arch_stone", s.at.x, s.at.y - hgt, (int)(clk * 10f) % 2);
            }
            foreach (var e in fx)
            {
                if (e.flat) continue;
                r.layer = Layers.Sorted;
                r.key = e.pos.y + 8f;
                r.Prop(e.prop, e.pos.x, e.pos.y, (int)e.t);
            }
        }

        int lastMem = -1;

        void DrawCopy(Frame f, Player pl)
        {
            var r = f.world;
            var sp = pl.sprite;
            var a = figure;
            a.look = pl.S.appearance;
            a.armor = pl.S.armor;
            a.anim = sp.anim;
            a.frame = sp.frame;
            // the mirror stands upright between you: left becomes right
            a.dir = sp.dir;
            a.mirror = sp.dir == 1 ? !sp.mirror : sp.mirror;
            a.held = sp.held;
            if (sp.held)
            {
                a.heldSheet = sp.heldSheet;
                a.heldSx = sp.heldSx;
                a.heldSy = sp.heldSy;
                a.heldSw = sp.heldSw;
                a.heldSh = sp.heldSh;
                a.heldPx = sp.heldPx;
                a.heldPy = sp.heldPy;
                a.heldAngle = Mth.Pi - sp.heldAngle;
                a.heldBehind = sp.heldBehind;
            }
            Vec2 at = copy.pos.Round();
            r.layer = Layers.Sorted;
            r.key = at.y;
            r.Add(new Quad { sheet = g.Art.Shadows, sx = 14, sy = 0, sw = 18, sh = 7, x = at.x - 9, y = at.y - 3, w = 18, h = 7, tint = Rgba.White });
            // a teal edge, then the dark glass
            a.flash = 1f;
            a.flashColor = Teal;
            a.tint = Teal.Darkened(0.25f);
            a.alpha = 0.9f;
            a.Draw(r, at + new Vec2(-1, 0));
            a.Draw(r, at + new Vec2(1, 0));
            a.Draw(r, at + new Vec2(0, -1));
            bool struck = copy.flash > 0f;
            a.flash = struck ? 0.85f : copy.raise > 0f ? 0.6f : 0.45f;
            a.flashColor = struck ? Rgba.White : copy.raise > 0f ? Teal.Darkened(0.4f) : GlassCore;
            a.tint = Glass;
            a.alpha = 1f;
            a.Draw(r, at);
            a.flash = 0f;
            if (a.dir != 2)
            {
                // bright eyes
                float ey = at.y - 24f;
                if (a.dir == 0)
                {
                    r.Rect(at.x - 3, ey, 2, 1, TealHot);
                    r.Rect(at.x + 2, ey, 2, 1, TealHot);
                }
                else r.Rect(a.mirror ? at.x - 4 : at.x + 2, ey, 2, 1, TealHot);
            }
            // the mirror itself: a shimmer standing on the floor between you
            r.layer = Layers.Decal;
            r.key = 0;
            var bx = ArenaBox;
            float mx = MathF.Round(mirrorX);
            for (float y = pos.y + 12f; y < bx.Bottom; y += 3f)
            {
                float k = 0.55f + 0.3f * MathF.Sin(y * 0.15f + g.Clock * 5f);
                r.Rect(mx, y, 1, 2, Teal.WithA(k));
                if (((int)y / 3) % 3 == 0) r.Rect(mx - 1, y, 3, 1, TealHot.WithA(k * 0.7f));
                if (((int)(y + g.Clock * 40f) / 3) % 9 == 0) r.Rect(mx - 2, y, 5, 1, TealHot.WithA(0.8f));
            }
            f.Light(at + new Vec2(0, -14), Teal, 30f, copy.raise > 0f ? 0.6f : 0.25f);
        }
    }
}
