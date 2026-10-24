// The Gatewright, Every Door Is His (floor 17, the Mason's Stair).
//
// A mason built of his own work: courses of pale stone under a slate robe,
// a keystone for a head, a maul and a pair of dividers, two little arches
// floating behind his shoulders. He fights on a landing of the great stair,
// a paved floor with a balustrade along the top, half-built arches, a hoist
// and stacks of dressed stone, and eight sockets let into the paving where
// his doors stand.
//
// The idea: doors. He sets pairs of arches, and whatever goes into one comes
// out of the other, going the same way:
//   * the player's shots (so a wall he has raised can be shot round), the
//     player (walking into a threshold carries you to its twin), and him (he
//     steps in, the far door flares, and he comes out of it with his maul);
//   * his own stones: a stone of his that strays into a door comes out of the
//     twin turned, pale, and goes back for him. It counts double.
// He raises walls out of the paving (a marked lane first, then solid stone
// for a while) to cut the player off, so the doors are the way round.
//
// Phases:
//   1. Setting out: one pair of doors. Walls, a maul slam that sends a ring
//      with a gap in it, a fan of chips from the dividers, stepping through.
//   2. (62%) Two doors: a second (teal) pair. He drives a block into a door
//      with his maul, the far door flares and a lane is marked from it, and
//      the block comes out of it along the lane. Walls come in pairs.
//   3. (30%) The stair turns: doors open in the floor under the player (a
//      marked ring; if it opens with the player on it, they are carried to
//      a ring elsewhere where his next blow is already marked). The two little
//      arches come off his shoulders, circle him and fire. Through both
//      pairs at once.
//
// The opening: every door has a keystone at the top of its arch. Shoot it
// out (from the side: shots at the threshold go through the door instead)
// and the pair falls in, with a backlash that stuns him for three seconds.
// And his own stones turned by a door hurt him double.
//
// Things the kit does not have, written here:
//   * shots are moved through doors by editing map.bullets.list in place from
//     Tick (before the bullet pass). A moved shot is put just outside the far
//     threshold, moving away from it, so it is never moved twice. His stray
//     stones are turned into the player's team (fromPlayer) with a mark in
//     `brk`, steered back at him here, and recognised in DamageMult.
//   * door piers are bare colliders on the Low layer (they stop feet, not
//     shots), added to and removed from the physics here.
//   * a keystone is a BossPart that passes no damage on: it keeps its own
//     health, and what its loss sets off is done from Tick, never in the hit.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class GatewrightBoss : BossBase
    {
        // ---- numbers
        const float GateR = 12f;            // the threshold, on the ground
        const float KeyUp = 31f;            // the keystone's collider, above the threshold
        const float PierX = 18.5f;
        const int MaxWallBlocks = 26, MaxFx = 48, MaxFliers = 16, MaxRubble = 6;
        const float TurnedBrk = 13.25f;     // marks a stone of his that a door turned
        const float StunFor = 3f;

        static readonly Rgba Violet = Rgba.Hex("b89cf0"), VioletHot = Rgba.Hex("e2d4ff"), Teal = Rgba.Hex("4fc7b4"), TealHot = Rgba.Hex("b8f5e8");
        static readonly Rgba Chip = Rgba.Hex("d9d0b8"), Turned = Rgba.Hex("f1e6ff"), Stone = Rgba.Hex("c6beaa"), Ink = Rgba.Hex("17111b");

        // where doors can stand, from the middle of the landing
        static readonly Vec2[] Sockets =
        {
            new Vec2(-226, -118), new Vec2(-84, -130), new Vec2(84, -130), new Vec2(226, -118),
            new Vec2(-238, 34), new Vec2(238, 34), new Vec2(-150, 132), new Vec2(150, 132),
        };

        sealed class Gate
        {
            public Vec2 pos;
            public int pair, socket;
            public Gate twin;
            public bool rising, falling, gone;
            public float rise, fallT, flare, keyHp, keyMax, age;
            public int wear;
            public BossPart key;
            public Collider pierL, pierR;
            public bool Open => rise >= 1f && !falling && !gone;
        }

        sealed class Wall
        {
            public readonly List<Obstacle> blocks = new List<Obstacle>();
            public float age, life, sinkT = -1f;
        }

        sealed class Trap
        {
            public Vec2 at, exit;
            public Zone zone;
            public float after;     // the ring stays drawn a moment after it opens
        }

        struct Fx
        {
            public string prop;
            public Vec2 pos;
            public float t, fps;
            public bool flat;
        }

        struct Flier { public Vec2 a, b; public float t, dur, lift; }

        struct Rubble { public Vec2 pos; public int frame; }

        readonly List<Gate> gates = new List<Gate>();
        readonly List<Wall> walls = new List<Wall>();
        readonly List<Trap> traps = new List<Trap>();
        readonly List<Fx> fx = new List<Fx>();
        readonly List<Flier> fliers = new List<Flier>();
        readonly List<Rubble> rubble = new List<Rubble>();
        readonly List<Obstacle> furniture = new List<Obstacle>();

        int sub, bursts, announce, lastPick = -1, turnedHits, keysOut, sends;
        float setCd, wingT, wingClock, hintKey = 16f, hintTurn = 34f, toldTurnT, gateSfxT, dyT;
        bool hidden, toldPlayerShot, toldPlayerWalk, toldTurn, toldTrap, wingsLoose;
        Gate useGate, exitGate, sendFrom;
        Vec2 aimDir = Vec2.Down, impact, arrive, lastPl;
        float playerGateCd;
        readonly float[] wingFlare = new float[2];
        int wingNext;
        readonly Rng look = new Rng(1717);        // only for how things look: never the game's dice

        public GatewrightBoss()
        {
            bodyY = 28f;
            bodyR = 19f;
        }

        protected override float TextHeight => 100f;
        protected override string BrokenText => "CRACKED: he is wide open!";
        public override float DrawExtent => 1200f;
        Vec2 Mid => ArenaCenter;
        int WantPairs => phase >= 2 ? 2 : 1;

        // ------------------------------------------------------------ the landing

        protected override void OnStart()
        {
            if (spr != null) spr.Play("idle");
        }

        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            Vec2 c = box.Center;
            if (g.Art.tiles.ContainsKey("gatewright_pave_0"))
            {
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        // square flags of two tiles, every other row of them set over by one tile
                        int fy = (y - a.y0) / 2, off = fy % 2;
                        int fx = (x - a.x0 + off) / 2;
                        int corner = ((x - a.x0 + off) % 2) + 2 * ((y - a.y0) % 2);
                        int hh = Mth.CellHash(fx, fy, 17) % 11;
                        int v = (hh < 4 ? 4 : 0) + corner;
                        if (hh == 7 && corner == 0) v = 8;
                        if (hh == 9 && corner == 3) v = 9;
                        map.SetOver(x, y, "gatewright_pave_" + v);
                    }
                // the stair goes on up past the balustrade, and down to where the road comes in
                for (int x = a.x0 - 3; x <= a.x1 + 3; x++)
                {
                    for (int y = Math.Max(0, a.y0 - 3); y < a.y0; y++)
                        map.SetOver(x, y, "gatewright_tread_" + (x == a.x0 - 3 || x == a.x1 + 3 ? 1 : 0));
                    for (int y = a.y1 + 1; y <= Math.Min(map.height - 1, a.y1 + 2); y++)
                        if (x < 52 || x > 58) map.SetOver(x, y, "gatewright_tread_0");
                }
            }

            // sockets, and his setting-out in chalk
            foreach (var s in Sockets) map.AddDecor("gatewright_socket", (c + s).Round(), false, true);
            map.AddDecor("gatewright_chalk_a", c + new Vec2(-40, 30), false, true);
            map.AddDecor("gatewright_chalk_b", c + new Vec2(120, -40), false, true);
            map.AddDecor("gatewright_chalk_a", c + new Vec2(-170, -40), true, true);
            map.AddDecor("gatewright_chips_a", c + new Vec2(14, -150), false, true);
            map.AddDecor("gatewright_chips_b", c + new Vec2(-262, 110), false, true);
            map.AddDecor("gatewright_chips_a", c + new Vec2(250, 160), true, true);
            map.AddDecor("gatewright_chips_b", c + new Vec2(60, 80), true, true);

            // the balustrade along the top of the landing
            float yb = box.y - 2f;
            int n = 0;
            for (float x = box.x + 8f; x < box.Right - 8f; x += 34f, n++)
            {
                if (n % 5 == 0) map.AddDecor("gatewright_newel", new Vec2(x - 9f, yb + 1f));
                map.AddDecor("gatewright_baluster", new Vec2(x + 8f, yb));
            }
            map.AddDecor("gatewright_newel", new Vec2(box.Right - 6f, yb + 1f));

            // the work in hand
            Furnish("gatewright_halfarch_a", c + new Vec2(-276, -40), 46f, 8f, -4f, false);
            Furnish("gatewright_halfarch_b", c + new Vec2(272, -44), 46f, 8f, -4f, true);
            Furnish("gatewright_hoist", c + new Vec2(-268, 156), 28f, 8f, -4f, false);
            Furnish("gatewright_stack", c + new Vec2(268, 150), 30f, 10f, -5f, false);
            Furnish("gatewright_banker", c + new Vec2(-2, -168), 30f, 10f, -5f, false);
            Furnish("gatewright_tub", c + new Vec2(34, -160), 14f, 6f, -3f, false);
            Furnish("gatewright_stack", c + new Vec2(-30, 170), 30f, 10f, -5f, true);
        }

        void Furnish(string prop, Vec2 at, float w, float hgt, float footY, bool flip)
        {
            var o = new Obstacle(prop) { w = w, h = hgt, footY = footY, flip = flip, chip = Stone, pos = at.Round() };
            map.AddNow(o);
            furniture.Add(o);
        }

        public override void Activate()
        {
            base.Activate();
            Go("intro", 0f);
            sub = 0;
            lastPl = map.player.pos;
            wingT = 2f;
        }

        // ------------------------------------------------------------ doors

        bool SocketFree(int i)
        {
            foreach (var gt in gates)
                if (!gt.gone && gt.socket == i) return false;
            return true;
        }

        /// Two sockets far apart, clear of the player and of him.
        bool PickSockets(out int a, out int b)
        {
            a = b = -1;
            var pl = map.player;
            float best = -1f;
            for (int tries = 0; tries < 24; tries++)
            {
                int i = g.Rnd.Int(Sockets.Length), j = g.Rnd.Int(Sockets.Length);
                if (i == j || !SocketFree(i) || !SocketFree(j)) continue;
                Vec2 p = Mid + Sockets[i], q = Mid + Sockets[j];
                float d = p.DistanceTo(q);
                if (d < 250f) continue;
                if (pl != null && (p.DistanceTo(pl.pos) < 48f || q.DistanceTo(pl.pos) < 48f)) continue;
                if (p.DistanceTo(pos) < 40f || q.DistanceTo(pos) < 40f) continue;
                float score = d + g.Rnd.Range(0f, 120f);
                if (score > best) { best = score; a = i; b = j; }
            }
            return a >= 0;
        }

        int PairsUp(int pair = -1)
        {
            int n = 0;
            foreach (var gt in gates)
                if (!gt.gone && !gt.falling && (pair < 0 || gt.pair == pair) && gt.pair >= 0) n++;
            return n / 2;
        }

        bool PairUp(int pair)
        {
            foreach (var gt in gates)
                if (!gt.gone && !gt.falling && gt.pair == pair) return true;
            return false;
        }

        /// Mark two sockets; the doors come up when the marks go off.
        void RaisePair(int pair)
        {
            if (PairUp(pair) || gates.Count >= 8) return;
            if (!PickSockets(out int i, out int j)) return;
            var ga = new Gate { pos = (Mid + Sockets[i]).Round(), socket = i, pair = pair };
            var gb = new Gate { pos = (Mid + Sockets[j]).Round(), socket = j, pair = pair };
            ga.twin = gb;
            gb.twin = ga;
            gates.Add(ga);
            gates.Add(gb);
            foreach (var gt in new[] { ga, gb })
            {
                var gg = gt;
                var z = Blast(gt.pos + new Vec2(0, -2), 26f, 0.75f, 12f, pair == 0 ? Violet : Teal);
                z.onFire = _ =>
                {
                    gg.rising = true;
                    AddFx("gatewright_dust", gg.pos + new Vec2(0, 2), 10f);
                    map.bullets.SparkAt(gg.pos, Stone, 10);
                    g.Sfx("build", 0.7f, -3f);
                };
            }
            g.Sfx("gate", 0.8f, -2f);
        }

        void OpenGate(Gate gt)
        {
            gt.rise = 1f;
            gt.rising = false;
            gt.keyMax = gt.keyHp = KeyHealth();
            gt.wear = 0;
            gt.pierL = Collider.Rect(gt.pos.x - PierX, gt.pos.y - 3f, 10f, 6f, Collider.Low, null);
            gt.pierR = Collider.Rect(gt.pos.x + PierX, gt.pos.y - 3f, 10f, 6f, Collider.Low, null);
            map.physics.AddStatic(gt.pierL);
            map.physics.AddStatic(gt.pierR);
            var gg = gt;
            var part = new BossPart(this) { radius = 6.5f, height = 8f, mult = 0f };
            part.onHit = (bp, amount, info) =>
            {
                if (!gg.Open) return false;
                gg.keyHp -= amount;
                gg.flare = Math.Max(gg.flare, 0.15f);
                map.bullets.SparkAt(gg.pos + new Vec2(0, -KeyUp - 9f), Stone, 3);
                return true;
            };
            gt.key = Spawn(part, gt.pos + new Vec2(0, -KeyUp + 8f));
            g.Sfx("gate", 1.2f, -6f);
        }

        /// The more doors he has lost, the better he sets the next keystone.
        float KeyHealth() => maxHp * (0.014f + 0.003f * Math.Min(4, keysOut));

        void DropPiers(Gate gt)
        {
            if (gt.pierL != null) map.physics.RemoveStatic(gt.pierL);
            if (gt.pierR != null) map.physics.RemoveStatic(gt.pierR);
            gt.pierL = gt.pierR = null;
            if (gt.key != null && !gt.key.removed) gt.key.Remove();
            gt.key = null;
        }

        void Fell(Gate gt)
        {
            if (gt.falling || gt.gone) return;
            gt.falling = true;
            gt.fallT = 0f;
            DropPiers(gt);
            AddFx("gatewright_dust", gt.pos + new Vec2(-10, 0), 9f);
            AddFx("gatewright_dust", gt.pos + new Vec2(10, -2), 8f);
            map.bullets.SparkAt(gt.pos + new Vec2(0, -30), gt.pair == 0 ? Violet : Teal, 18);
        }

        void StepGates(float dt)
        {
            for (int i = gates.Count - 1; i >= 0; i--)
            {
                var gt = gates[i];
                gt.age += dt;
                gt.flare = Math.Max(0f, gt.flare - dt);
                if (gt.rising)
                {
                    gt.rise += dt / 0.7f;
                    if (gt.rise >= 1f) OpenGate(gt);
                }
                if (gt.Open && gt.keyMax > 0f)
                {
                    float f = gt.keyHp / gt.keyMax;
                    gt.wear = f > 0.66f ? 0 : f > 0.33f ? 1 : 2;
                }
                if (gt.falling)
                {
                    gt.fallT += dt;
                    if (gt.fallT >= 0.42f)
                    {
                        gt.gone = true;
                        if (rubble.Count >= MaxRubble) rubble.RemoveAt(0);
                        rubble.Add(new Rubble { pos = gt.pos, frame = gt.socket % 2 });
                    }
                }
                if (gt.gone) gates.RemoveAt(i);
            }
            // a keystone shot out: the pair comes down on him
            if (dying) return;
            foreach (var gt in gates)
                if (gt.Open && gt.keyHp <= 0f)
                {
                    KeystoneOut(gt);
                    break;
                }
        }

        void KeystoneOut(Gate gt)
        {
            var tw = gt.twin;
            map.bullets.Text(gt.pos + new Vec2(0, -72), "KEYSTONE OUT", VioletHot);
            AddFx("gatewright_flare_" + (gt.pair == 0 ? "a" : "b"), gt.pos + new Vec2(0, -KeyUp - 8f), 12f);
            Fell(gt);
            if (tw != null) Fell(tw);
            keysOut++;
            g.Sfx("break", 0.8f);
            g.Sfx("gate", 0.5f, -2f);
            Shake(6f);
            setCd = Math.Max(setCd, 5f);
            if (hidden)
            {
                // he was between the two: thrown out at the nearer one
                Vec2 at = exitGate != null ? exitGate.pos : gt.pos;
                Surface(at + new Vec2(0, 22));
            }
            ClearSends();
            Stun(StunFor, "KEYSTONE OUT: his doors fall in on him!");
        }

        Gate NearestOpen(Vec2 p, Func<Gate, bool> ok = null)
        {
            Gate best = null;
            float bd = 1e9f;
            foreach (var gt in gates)
            {
                if (!gt.Open || gt.twin == null || !gt.twin.Open) continue;
                if (ok != null && !ok(gt)) continue;
                float d = gt.pos.DistanceTo(p);
                if (d < bd) { bd = d; best = gt; }
            }
            return best;
        }

        // ------------------------------------------------------------ what goes through

        /// Where something that went into `from` at `p`, moving along `dir`,
        /// comes out of `to`: the same way, just clear of the far threshold.
        static Vec2 ExitPoint(Gate from, Gate to, Vec2 p, Vec2 dir, float clear)
        {
            Vec2 side = dir.Orthogonal();
            float lat = Mth.Clamp((p - from.pos).Dot(side), -GateR * 0.7f, GateR * 0.7f);
            float fwd = MathF.Sqrt(Math.Max(0f, GateR * GateR - lat * lat)) + clear;
            return to.pos + side * lat + dir * fwd;
        }

        /// Shots that cross a threshold come out of its twin. Runs from Tick,
        /// never during the bullet pass.
        void PassShots(Player pl)
        {
            var list = map.bullets.list;
            int turnedNow = 0;
            Gate turnedAt = null;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (b.left <= 0f) continue;
                // his turned stones home on him
                if (b.fromPlayer && b.brk == TurnedBrk && hittable && !dying)
                {
                    Vec2 to = BodyCenter() - b.pos;
                    float want = b.vel.AngleTo(to);
                    float max = 3.4f * Game.Tick;
                    b.vel = b.vel.Rotated(Mth.Clamp(want, -max, max));
                    list[i] = b;
                }
                if (b.flown < 0.5f) continue;              // fired this tick: it has not moved yet
                float sdt = Game.Tick * (b.fromPlayer ? 1f : map.enemyTime);
                Vec2 prev = b.pos - b.vel * sdt;
                foreach (var gt in gates)
                {
                    if (!gt.Open || gt.twin == null || !gt.twin.Open) continue;
                    if (prev.DistanceSqTo(gt.pos) <= GateR * GateR) continue;
                    if (!SegmentNear(prev, b.pos, gt.pos, GateR)) continue;
                    Vec2 dir = b.vel.Normalized();
                    if (dir.LengthSq() < 0.5f) break;
                    b.pos = ExitPoint(gt, gt.twin, b.pos, dir, 2f);
                    b.left = Math.Max(b.left, 200f);
                    gt.flare = Math.Max(gt.flare, 0.25f);
                    gt.twin.flare = Math.Max(gt.twin.flare, 0.35f);
                    if (fx.Count < MaxFx - 8)
                    {
                        string fl = "gatewright_flare_" + (gt.pair == 0 ? "a" : "b");
                        AddFx(fl, gt.twin.pos + new Vec2(0, -9), 20f);
                    }
                    if (!b.fromPlayer)
                    {
                        // a stone of his that went astray: it comes out of the other door turned, and goes back for him
                        b.fromPlayer = true;
                        b.gun = false;
                        b.pellet = true;
                        b.brk = TurnedBrk;
                        b.dmg = TurnedDamage(b.radius);
                        b.color = Turned;
                        b.homing = 0f;
                        b.radius = Math.Max(b.radius, 2.5f);
                        b.left = 420f;
                        b.vel = b.vel.Normalized() * Math.Max(150f, b.vel.Length());
                        turnedNow++;
                        turnedAt = gt.twin;
                    }
                    else if (b.brk != TurnedBrk && !toldPlayerShot)
                    {
                        toldPlayerShot = true;
                        map.bullets.Text(gt.twin.pos + new Vec2(0, -70), "your shot goes through", Rgba.Hex("f7d16d"));
                    }
                    if (gateSfxT <= 0f)
                    {
                        g.Sfx("gate", 1.7f, -12f);
                        gateSfxT = 0.25f;
                    }
                    list[i] = b;
                    break;
                }
            }
            if (turnedNow > 0)
            {
                if (toldTurnT <= 0f)
                {
                    map.bullets.Text(turnedAt.pos + new Vec2(0, -72), "TURNED: back at him", VioletHot);
                    toldTurnT = 5f;
                }
                if (!toldTurn)
                {
                    toldTurn = true;
                    g.Toast("A stone of his flew into a door and came out turned. Turned stones go back for him and hit him twice as hard. Stand with a door behind you.");
                }
            }
        }

        static bool SegmentNear(Vec2 a, Vec2 b, Vec2 c, float r)
        {
            Vec2 d = b - a;
            float len2 = d.LengthSq();
            float t = len2 < 0.0001f ? 0f : Mth.Clamp((c - a).Dot(d) / len2, 0f, 1f);
            return (a + d * t).DistanceSqTo(c) <= r * r;
        }

        /// A turned chip hits him for double what it would have done to you,
        /// against his health rather than yours.
        float TurnedDamage(float radius) => maxHp * (radius >= 3.5f ? 0.02f : 0.011f);

        /// The player walking into a threshold comes out of its twin.
        void PassPlayer(Player pl, float dt)
        {
            playerGateCd = Math.Max(0f, playerGateCd - dt);
            Vec2 now = pl.pos, was = lastPl;
            lastPl = now;
            if (playerGateCd > 0f || pl.dead) return;
            Vec2 feet = now + new Vec2(0, -2);
            foreach (var gt in gates)
            {
                if (!gt.Open || gt.twin == null || !gt.twin.Open) continue;
                if (feet.DistanceTo(gt.pos) > GateR - 3f) continue;
                if ((was + new Vec2(0, -2)).DistanceTo(gt.pos) <= GateR - 3f) continue;
                Vec2 dir = (now - was).Normalized();
                if (dir.LengthSq() < 0.5f) dir = (gt.pos - was).Normalized();
                if (dir.LengthSq() < 0.5f) dir = Vec2.Down;
                Vec2 outAt = ExitPoint(gt, gt.twin, feet, dir, 8f) + new Vec2(0, 2);
                // never into the twin's own stones
                Vec2[] tryDirs = { dir, Vec2.Down, Vec2.Up, -dir };
                bool placed = false;
                foreach (var td in tryDirs)
                {
                    Vec2 p = ExitPoint(gt, gt.twin, feet, td, 8f) + new Vec2(0, 2);
                    if (!map.physics.Blocked(p + new Vec2(0, -4), 6f, Collider.Solid))
                    {
                        outAt = p;
                        placed = true;
                        break;
                    }
                }
                if (!placed) outAt = gt.twin.pos + new Vec2(0, 22);
                pl.Teleport(ClampToArena(outAt, 14f));
                lastPl = pl.pos;
                playerGateCd = 0.6f;
                gt.flare = gt.twin.flare = 0.4f;
                AddFx("gatewright_flare_" + (gt.pair == 0 ? "a" : "b"), gt.pos + new Vec2(0, -12), 16f);
                AddFx("gatewright_flare_" + (gt.pair == 0 ? "a" : "b"), gt.twin.pos + new Vec2(0, -12), 14f);
                g.Sfx("gate", 1.4f, -4f);
                if (!toldPlayerWalk)
                {
                    toldPlayerWalk = true;
                    map.bullets.Text(pl.pos + new Vec2(0, -46), "through the door", Rgba.Hex("f7d16d"));
                }
                break;
            }
        }

        // ------------------------------------------------------------ walls

        /// A run of blocks along a line: marked, then stone for a while.
        void RaiseWall(Vec2 c, bool vertical, int n, float life)
        {
            int have = 0;
            foreach (var w in walls) have += w.blocks.Count;
            // the oldest wall goes down to make room
            while (have + n > MaxWallBlocks && walls.Count > 0)
            {
                var old = walls[0];
                have -= old.blocks.Count;
                foreach (var o in old.blocks)
                    if (!o.removed) o.Remove();
                walls.RemoveAt(0);
            }
            var spots = new List<Vec2>();
            float pitch = vertical ? 8f : 16f;
            for (int k = 0; k < n; k++)
            {
                float off = (k - (n - 1) * 0.5f) * pitch;
                Vec2 p = (c + (vertical ? new Vec2(0, off) : new Vec2(off, 0))).Round();
                var box = ArenaBox;
                if (p.x < box.x + 14 || p.x > box.Right - 14 || p.y < box.y + 18 || p.y > box.Bottom - 6) continue;
                if (p.DistanceTo(pos) < 30f) continue;
                bool bad = false;
                foreach (var gt in gates)
                    if (!gt.gone && (p.DistanceTo(gt.pos) < 34f || p.DistanceTo(gt.pos + new Vec2(0, 20)) < 22f)) bad = true;
                foreach (var t in traps)
                    if (p.DistanceTo(t.exit) < 30f) bad = true;
                if (bad || map.physics.Blocked(p + new Vec2(0, -4), 5f, Collider.World)) continue;
                spots.Add(p);
            }
            if (spots.Count < 2) return;
            var wall = new Wall { life = life };
            walls.Add(wall);
            Vec2 a = spots[0], b = spots[spots.Count - 1];
            Vec2 along = (b - a).Normalized();
            if (along.LengthSq() < 0.5f) along = vertical ? Vec2.Down : Vec2.Right;
            var z = Lane(a - along * 9f + new Vec2(0, -4), b + along * 9f + new Vec2(0, -4), 16f, 0.85f, 16f);
            var sp = spots;
            bool vert = vertical;
            z.onFire = _ =>
            {
                for (int k = 0; k < sp.Count; k++)
                {
                    int kind = vert ? 4 : sp.Count == 1 ? 4 : k == 0 ? 0 : k == sp.Count - 1 ? 3 : 1 + (k % 2);
                    var o = new Obstacle("gatewright_wall") { w = 16f, h = 8f, footY = -4f, chip = Stone, frame = kind * 3 };
                    Spawn(o, sp[k]);
                    o.data = kind;
                    wall.blocks.Add(o);
                }
                AddFx("gatewright_dust", (sp[0] + sp[sp.Count - 1]) * 0.5f, 10f);
                g.Sfx("build", 0.55f, -2f);
                Shake(2f);
            };
        }

        void StepWalls(float dt)
        {
            for (int i = walls.Count - 1; i >= 0; i--)
            {
                var w = walls[i];
                if (w.blocks.Count == 0)
                {
                    // still marked: it has not come up yet
                    w.age += dt;
                    if (w.age > 3f) walls.RemoveAt(i);
                    continue;
                }
                w.age += dt;
                float since = w.age;
                foreach (var o in w.blocks)
                {
                    if (o.removed || !(o.data is int kind)) continue;
                    int stage = w.sinkT >= 0f ? Math.Max(0, 2 - (int)(w.sinkT / 0.12f)) : Math.Min(2, (int)(since / 0.06f));
                    o.frame = kind * 3 + stage;
                }
                if (w.sinkT < 0f && w.age >= w.life) w.sinkT = 0f;
                if (w.sinkT >= 0f)
                {
                    w.sinkT += dt;
                    if (w.sinkT >= 0.36f)
                    {
                        foreach (var o in w.blocks)
                            if (!o.removed) o.Remove();
                        walls.RemoveAt(i);
                    }
                }
            }
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            var pl = map.player;
            gateSfxT -= dt;
            toldTurnT -= dt;
            setCd -= dt;
            if (announce != 0)
            {
                int p = announce;
                announce = 0;
                BeginPhase(p);
            }
            StepGates(dt);
            StepWalls(dt);
            PassShots(pl);
            PassPlayer(pl, dt);
            StepFx(dt);
            StepTraps(dt);
            StepWings(dt, pl);
            if (phase == 1 && state != "intro")
            {
                hintKey -= dt;
                if (hintKey <= 0f && keysOut == 0)
                {
                    hintKey = 1e9f;
                    g.Toast("Every door he sets has a keystone at the top of its arch. Shoot it out from the side: shots at the threshold go through the door instead.");
                }
            }
            if (state != "intro")
            {
                hintTurn -= dt;
                if (hintTurn <= 0f && !toldTurn && PairsUp() > 0)
                {
                    hintTurn = 1e9f;
                    g.Toast("Whatever goes into one door comes out of the other. Stand with a door behind you, and the stones that miss you come back for him.");
                }
            }
        }

        void BeginPhase(int p)
        {
            if (p == 2)
            {
                g.Toast("The Gatewright sets a second pair of doors. When a far door flares, he is about to drive a block out of it at you.");
                Say("TWO DOORS");
            }
            else if (p >= 3)
            {
                g.Toast("The stair turns. Rings open in the floor under you: step off before they open. His little arches come loose and fire.");
                Say("THE STAIR TURNS");
                wingsLoose = true;
                wingT = 1.4f;
            }
            Shake(4f);
            setCd = 0f;
            if (stunT <= 0f && !hidden && state != "intro") { ClearSends(); Go("set", 0f); sub = 0; }
        }

        void AddFx(string prop, Vec2 at, float fps, bool flat = false)
        {
            if (fx.Count >= MaxFx) fx.RemoveAt(0);
            fx.Add(new Fx { prop = prop, pos = at, fps = fps, flat = flat });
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
            for (int i = fliers.Count - 1; i >= 0; i--)
            {
                var e = fliers[i];
                e.t += dt;
                if (e.t >= e.dur) fliers.RemoveAt(i);
                else fliers[i] = e;
            }
        }

        void Fly(Vec2 a, Vec2 b, float dur, float lift = 10f)
        {
            if (fliers.Count >= MaxFliers) fliers.RemoveAt(0);
            fliers.Add(new Flier { a = a, b = b, dur = dur, lift = lift });
        }

        // ------------------------------------------------------------ the doors in the floor

        void OpenTrap(Player pl)
        {
            if (traps.Count >= 2) return;
            Vec2 at = pl.pos;
            Vec2 exit = at;
            float best = -1f;
            for (int k = 0; k < 14; k++)
            {
                Vec2 p = ArenaPoint(56f);
                float d = p.DistanceTo(at);
                if (d < 190f) continue;
                if (map.physics.Blocked(p + new Vec2(0, -4), 14f, Collider.Solid)) continue;
                bool bad = false;
                foreach (var gt in gates)
                    if (!gt.gone && p.DistanceTo(gt.pos) < 50f) bad = true;
                if (p.DistanceTo(pos) < 60f) bad = true;
                if (bad) continue;
                float score = d + g.Rnd.Range(0f, 80f);
                if (score > best) { best = score; exit = p; }
            }
            if (best < 0f) return;
            var t = new Trap { at = at, exit = exit };
            t.zone = Blast(at, 20f, 1.0f, 6f, Violet);
            var tt = t;
            t.zone.onFire = _ =>
            {
                var p2 = map.player;
                tt.after = 0.35f;
                AddFx("gatewright_flare_a", tt.at + new Vec2(0, -2), 14f);
                if (p2 == null || p2.dead || (p2.pos + new Vec2(0, -2)).DistanceTo(tt.at) > 23f) return;
                // carried across the landing, into the next blow
                p2.Teleport(tt.exit);
                lastPl = p2.pos;
                playerGateCd = 0.6f;
                AddFx("gatewright_flare_a", tt.exit + new Vec2(0, -2), 14f);
                g.Sfx("gate", 0.9f, -2f);
                Shake(3f);
                Blast(tt.exit, 34f, 0.8f, 22f);
                if (!toldTrap)
                {
                    toldTrap = true;
                    map.bullets.Text(tt.exit + new Vec2(0, -48), "carried: get off the mark!", Rgba.Hex("f7d16d"));
                }
            };
            traps.Add(t);
            g.Sfx("gate", 0.65f, -4f);
        }

        void StepTraps(float dt)
        {
            for (int i = traps.Count - 1; i >= 0; i--)
            {
                var t = traps[i];
                if (t.zone.fired || t.zone.done)
                {
                    t.after -= dt;
                    if (t.after <= 0f) traps.RemoveAt(i);
                }
            }
        }

        // ------------------------------------------------------------ the little arches

        Vec2 WingAt(int i)
        {
            float a = wingClock * 0.9f + i * Mth.Pi;
            return pos + new Vec2(MathF.Cos(a) * 66f, MathF.Sin(a) * 40f - 4f);
        }

        void StepWings(float dt, Player pl)
        {
            for (int i = 0; i < 2; i++) wingFlare[i] = Math.Max(0f, wingFlare[i] - dt);
            if (!wingsLoose || dying) return;
            if (stunT > 0f || hidden) return;
            wingClock += dt;
            wingT -= dt;
            if (wingT <= 0f && state != "intro")
            {
                int w = wingNext;
                if (wingFlare[w] <= 0f)
                {
                    wingFlare[w] = Wait(0.5f);
                    wingT = Wait(1.25f);
                    wingNext = 1 - wingNext;
                }
            }
            for (int i = 0; i < 2; i++)
            {
                if (wingFlare[i] > 0f && wingFlare[i] <= dt + 0.0001f)
                {
                    Vec2 from = WingAt(i) + new Vec2(0, -30f);
                    Vec2 d = (pl.Center() - from).Normalized();
                    for (int k = -1; k <= 1; k += 2)
                        Shoot(from + d * 8f, d.Rotated(k * 0.1f), 150f, 6f, 340f, Chip, 2f);
                    g.Sfx("shot", 1.5f, -8f);
                }
            }
        }

        // ------------------------------------------------------------ the fight

        protected override void OnPhase(int p)
        {
            // a hit brought this on: only note it here, and act on the next tick
            announce = p;
        }

        protected override void OnStunned()
        {
            if (spr != null) spr.Play("stunned", true);
            if (hidden) Surface(arrive);
            ClearSends();
        }

        protected override void OnStunEnd()
        {
            base.OnStunEnd();
            stateT = Wait(0.6f);
            if (spr != null) spr.Play("idle");
        }

        void Surface(Vec2 at)
        {
            hidden = false;
            Teleport(ClampToArena(at, 22f));
            SetPresent(true);
            if (spr != null) spr.Play("step_out", true);
        }

        void ClearSends()
        {
            sendFrom = null;
        }

        void Idle(float dt, Player pl, float gap)
        {
            Go("idle", gap);
            sub = 0;
        }

        protected override void Fight(float dt, Player pl)
        {
            Vec2 to = pl.pos - pos;
            switch (state)
            {
                case "intro":
                    if (sub == 0)
                    {
                        if (spr != null) spr.Play("set", true);
                        Face(to);
                        stateT = 0.6f;
                        sub = 1;
                    }
                    stateT -= dt;
                    if (sub == 1 && stateT <= 0f)
                    {
                        RaisePair(0);
                        sub = 2;
                        stateT = 1.3f;
                    }
                    if (sub == 2 && stateT <= 0f) Idle(dt, pl, 0.8f);
                    break;

                case "idle":
                    stateT -= dt;
                    Face(to);
                    {
                        // keep a working distance: he likes the player at the end of a lane
                        float d = to.Length();
                        Vec2 want = pos;
                        if (d < 110f) want = pos - to.Normalized() * 40f;
                        else if (d > 190f) want = pos + to.Normalized() * 40f;
                        want = ClampToArena(want, 40f);
                        if (want.DistanceTo(pos) > 6f)
                        {
                            MoveToward(want, def.speed * 0.55f, dt);
                            Face(to);
                            if (spr != null) spr.Play("walk");
                        }
                        else if (spr != null) spr.Play("idle");
                    }
                    if (stateT <= 0f) Choose(pl);
                    break;

                case "set": DoSet(dt, pl); break;
                case "wall": DoWall(dt, pl); break;
                case "slam": DoSlam(dt, pl); break;
                case "volley": DoVolley(dt, pl); break;
                case "step": DoStep(dt, pl); break;
                case "drive": DoDrive(dt, pl); break;
                case "trap": DoTrap(dt, pl); break;
                default:
                    Idle(dt, pl, 0.5f);
                    break;
            }
        }

        float Gap(float baseGap) => Wait(phase == 1 ? baseGap : phase == 2 ? baseGap * 0.85f : baseGap * 0.7f);

        static readonly string[] Moves = { "wall", "slam", "volley", "step", "drive", "trap" };

        void Choose(Player pl)
        {
            if (PairsUp() < WantPairs && setCd <= 0f)
            {
                Go("set", 0f);
                sub = 0;
                return;
            }
            float d = DistTo(pl);
            bool pair = PairsUp() > 0 && NearestOpen(pos) != null;
            float[] w = new float[Moves.Length];
            int wallBlocks = 0;
            foreach (var wl in walls) wallBlocks += wl.blocks.Count;
            w[0] = wallBlocks < 12 ? 2.6f : 0.8f;
            w[1] = d < 160f ? 3.4f : 1.6f;
            w[2] = 3f;
            w[3] = pair ? (d > 180f ? 2.6f : 1.4f) : 0f;
            w[4] = phase >= 2 && pair && DriveGate(pl) != null ? 3.4f : 0f;
            w[5] = phase >= 3 && traps.Count == 0 ? 3.2f : 0f;
            if (lastPick >= 0) w[lastPick] *= 0.25f;
            float sum = 0f;
            foreach (var x in w) sum += x;
            float r = g.Rnd.Float() * sum;
            int pick = 2;
            for (int i = 0; i < w.Length; i++)
            {
                if (r < w[i]) { pick = i; break; }
                r -= w[i];
            }
            lastPick = pick;
            Go(Moves[pick], 0f);
            sub = 0;
        }

        // ---- raising doors
        void DoSet(float dt, Player pl)
        {
            if (sub == 0)
            {
                if (spr != null) spr.Play("set", true);
                Face(pl.pos - pos);
                stateT = Wait(0.5f);
                sub = 1;
            }
            stateT -= dt;
            if (sub == 1 && stateT <= 0f)
            {
                for (int p = 0; p < WantPairs; p++) RaisePair(p);
                setCd = 3f;
                sub = 2;
                stateT = Wait(0.9f);
            }
            else if (sub == 2 && stateT <= 0f) Idle(dt, pl, Gap(1.0f));
        }

        // ---- walls out of the paving
        void DoWall(float dt, Player pl)
        {
            if (sub == 0)
            {
                if (spr != null) spr.Play("scribe", true);
                Face(pl.pos - pos);
                stateT = Wait(0.45f);
                sub = 1;
            }
            stateT -= dt;
            if (sub == 1 && stateT <= 0f)
            {
                Vec2 d = (pl.pos - pos).Normalized();
                if (d.LengthSq() < 0.5f) d = Vec2.Down;
                bool vertical = Math.Abs(d.x) > Math.Abs(d.y);
                float life = phase >= 3 ? 5.5f : 7f;
                // between him and the player
                RaiseWall(pl.pos - d * 34f, vertical, vertical ? 9 : 5, life);
                if (phase >= 2)
                {
                    // and behind the player: a corridor to get out of sideways
                    RaiseWall(pl.pos + d * 46f, vertical, vertical ? 7 : 4, life);
                }
                if (phase >= 3)
                {
                    Vec2 side = d.Orthogonal() * (g.Rnd.Chance(0.5f) ? 1f : -1f);
                    RaiseWall(pl.pos + side * 46f, !vertical, vertical ? 3 : 6, life);
                }
                g.Sfx("swing", 0.6f, -6f);
                sub = 2;
                stateT = Wait(0.6f);
            }
            else if (sub == 2 && stateT <= 0f) Idle(dt, pl, Gap(1.3f));
        }

        // ---- the maul comes down: a ring with a gap in it
        void DoSlam(float dt, Player pl)
        {
            if (sub == 0)
            {
                if (spr != null) spr.Play("slam_wind", true);
                Face(pl.pos - pos);
                float side = spr != null && spr.flip ? -1f : 1f;
                impact = pos + new Vec2(side * 22f, 2f);
                Blast(impact, 30f, 0.8f, 26f);
                stateT = Wait(0.8f);
                sub = 1;
            }
            stateT -= dt;
            if (sub == 1 && stateT <= 0f)
            {
                if (spr != null) spr.Play("slam", true);
                float toward = (pl.pos - pos).Angle();
                float gapAt = toward + g.Rnd.Range(-0.8f, 0.8f);
                Wave(pos, 22f, 108f, 2.9f, 13f, null, gapAt, 1.3f);
                AddFx("gatewright_dust", impact, 11f);
                map.bullets.SparkAt(impact + new Vec2(0, -2), Stone, 12);
                g.Sfx("break", 0.55f);
                Shake(5f);
                if (phase >= 3)
                {
                    // the doors answer him
                    foreach (var gt in gates)
                        if (gt.Open) Blast(gt.pos + new Vec2(0, 14), 28f, 0.6f, 16f);
                }
                sub = 2;
                stateT = Wait(0.75f);
                bursts = phase >= 2 ? 1 : 0;
            }
            else if (sub == 2 && stateT <= 0f)
            {
                if (bursts > 0)
                {
                    bursts--;
                    if (spr != null) spr.Play("slam", true);
                    float toward = (pl.pos - pos).Angle();
                    Wave(pos, 22f, 96f, 2.9f, 13f, null, toward + 0.6f * (g.Rnd.Chance(0.5f) ? 1f : -1f), 1.3f);
                    g.Sfx("break", 0.5f, -3f);
                    Shake(3f);
                    stateT = Wait(0.5f);
                }
                else Idle(dt, pl, Gap(1.4f));
            }
        }

        // ---- chips from the dividers
        void DoVolley(float dt, Player pl)
        {
            if (sub == 0)
            {
                if (spr != null) spr.Play("cast", true);
                Face(pl.pos - pos);
                stateT = Wait(0.6f);
                bursts = phase >= 2 ? 3 : 2;
                sub = 1;
            }
            stateT -= dt;
            aimDir = (pl.Center() - BodyCenter()).Normalized();
            if (sub == 0 || sub == 1) Face(pl.pos - pos);
            if (sub == 1 && stateT <= 0f)
            {
                if (spr != null) spr.Play("fire", true);
                int n = phase >= 3 ? 6 : 5;
                float off = (bursts % 2 == 0 ? 1f : -1f) * 0.08f;
                Fan(aimDir.Rotated(off), n, 44f, 128f, 7f, 380f, Chip, 30f);
                g.Sfx("shot", 1.25f, -5f);
                bursts--;
                stateT = 0.32f;
                if (bursts <= 0)
                {
                    sub = 2;
                    stateT = Wait(0.5f);
                }
            }
            else if (sub == 2 && stateT <= 0f) Idle(dt, pl, Gap(1.2f));
        }

        // ---- through a door himself
        void DoStep(float dt, Player pl)
        {
            if (sub == 0)
            {
                useGate = NearestOpen(pos);
                if (useGate == null) { Idle(dt, pl, 0.3f); return; }
                stateT = 2.6f;
                sub = 1;
            }
            if (useGate == null || !useGate.Open || useGate.twin == null || !useGate.twin.Open)
            {
                if (hidden) Surface(arrive);
                Idle(dt, pl, Gap(0.8f));
                return;
            }
            stateT -= dt;
            if (sub == 1)
            {
                Vec2 door = useGate.pos + new Vec2(0, 16);
                if (spr != null) spr.Play("walk");
                bool there = MoveToward(door, def.speed * 0.75f, dt, 6f);
                if (there || stateT <= 0f)
                {
                    if (!there && pos.DistanceTo(door) > 40f) { Idle(dt, pl, Gap(0.6f)); return; }
                    if (spr != null) spr.Play("step_in", true);
                    useGate.flare = 0.6f;
                    stateT = 0.34f;
                    sub = 2;
                }
            }
            else if (sub == 2 && stateT <= 0f)
            {
                hidden = true;
                SetPresent(false);
                exitGate = useGate.twin;
                exitGate.flare = 1.2f;
                arrive = exitGate.pos + new Vec2(0, 20);
                AddFx("gatewright_flare_" + (useGate.pair == 0 ? "a" : "b"), useGate.pos + new Vec2(0, -24), 14f);
                Blast(arrive, 38f, 0.8f, 24f, useGate.pair == 0 ? Violet : Teal);
                g.Sfx("gate", 0.7f, -2f);
                stateT = Wait(0.8f);
                sub = 3;
            }
            else if (sub == 3)
            {
                if (exitGate != null) exitGate.flare = Math.Max(exitGate.flare, 0.2f);
                if (stateT <= 0f)
                {
                    Surface(arrive);
                    Face(pl.pos - pos);
                    AddFx("gatewright_dust", arrive, 10f);
                    Shake(4f);
                    g.Sfx("break", 0.65f, -2f);
                    sub = 4;
                    stateT = 0.34f;
                }
            }
            else if (sub == 4 && stateT <= 0f)
            {
                if (phase >= 3 && g.Rnd.Chance(0.5f)) { Go("slam", 0f); sub = 0; }
                else Idle(dt, pl, Gap(1.1f));
            }
        }

        // ---- a block driven through one door and out of the other
        Gate DriveGate(Player pl)
        {
            return NearestOpen(pos, gt => gt.pos.DistanceTo(pos) < 300f && gt.twin.pos.DistanceTo(pl.pos) > 70f);
        }

        void DoDrive(float dt, Player pl)
        {
            if (sub == 0)
            {
                sendFrom = DriveGate(pl);
                if (sendFrom == null) { Idle(dt, pl, 0.3f); return; }
                if (spr != null) spr.Play("drive_wind", true);
                Face(sendFrom.pos - pos);
                stateT = Wait(0.5f);
                sub = 1;
            }
            stateT -= dt;
            if (sendFrom == null || !sendFrom.Open || sendFrom.twin == null || !sendFrom.twin.Open)
            {
                Idle(dt, pl, Gap(0.8f));
                return;
            }
            if (sub == 1 && stateT <= 0f)
            {
                if (spr != null) spr.Play("drive", true);
                float side = spr != null && spr.flip ? -1f : 1f;
                Vec2 from = pos + new Vec2(side * 30f, -2f);
                float travel = Math.Min(0.4f, sendFrom.pos.DistanceTo(from) / 520f);
                Fly(from, sendFrom.pos, travel, 26f);
                // in the last phase, the other pair as well
                if (phase >= 3)
                    foreach (var gt in gates)
                        if (gt.Open && gt.pair != sendFrom.pair && gt.twin != null && gt.twin.Open && gt.twin.pos.DistanceTo(pl.pos) > 70f)
                        {
                            Fly(from, gt.pos, Math.Min(0.4f, gt.pos.DistanceTo(from) / 520f), 30f);
                            Send(gt, pl, travel);
                            break;
                        }
                Send(sendFrom, pl, travel);
                g.Sfx("swing", 0.7f);
                sub = 2;
                stateT = Wait(0.9f) + travel;
            }
            else if (sub == 2 && stateT <= 0f) Idle(dt, pl, Gap(1.2f));
        }

        /// The far door flares and a lane is marked from it toward the player:
        /// what he drove in comes out along it.
        void Send(Gate into, Player pl, float travel)
        {
            var outOf = into.twin;
            Vec2 d = (pl.pos - outOf.pos).Normalized();
            if (d.LengthSq() < 0.5f) d = Vec2.Down;
            Vec2 a = outOf.pos + d * (GateR + 2f) + new Vec2(0, -2);
            Vec2 b = a + d * 300f;
            if (map.physics.Ray(a, b, Collider.World, out var hitAt, out _)) b = hitAt;
            var box = ArenaBox;
            b = new Vec2(Mth.Clamp(b.x, box.x, box.Right), Mth.Clamp(b.y, box.y, box.Bottom));
            outOf.flare = Math.Max(outOf.flare, 1.1f + travel);
            into.flare = Math.Max(into.flare, 0.4f + travel);
            var z = Lane(a, b, 18f, 0.75f + travel, 20f, into.pair == 0 ? Violet : Teal);
            var o = outOf;
            Vec2 aa = a, bb = b;
            z.onFire = _ =>
            {
                float len = aa.DistanceTo(bb);
                for (int k = 0; k < 3; k++) Fly(aa, bb, len / 520f + k * 0.06f, 0f);
                AddFx("gatewright_flare_" + (o.pair == 0 ? "a" : "b"), o.pos + new Vec2(0, -12), 16f);
                map.bullets.SparkAt(aa, o.pair == 0 ? Violet : Teal, 10);
                g.Sfx("shotgun", 0.6f, -4f);
                sends++;
            };
        }

        // ---- a door in the floor
        void DoTrap(float dt, Player pl)
        {
            if (sub == 0)
            {
                if (spr != null) spr.Play("twist", true);
                Face(pl.pos - pos);
                stateT = Wait(0.35f);
                sub = 1;
            }
            stateT -= dt;
            if (sub == 1 && stateT <= 0f)
            {
                OpenTrap(pl);
                sub = 2;
                stateT = Wait(1.0f);
            }
            else if (sub == 2 && stateT <= 0f)
            {
                if (spr != null) spr.Play("idle");
                Idle(dt, pl, Gap(0.9f));
            }
        }

        // ------------------------------------------------------------ damage

        protected override float DamageMult(HitInfo info)
        {
            if (info.bullet && info.hasBrk && info.brk == TurnedBrk)
            {
                turnedHits++;
                map.bullets.Text(BodyCenter() + new Vec2(g.Rnd.Range(-10f, 10f), -TextHeight * 0.75f), "his own stone x2", VioletHot);
                return 1f;              // already double: see TurnedDamage
            }
            return 1f;
        }

        // ------------------------------------------------------------ dying

        protected override void OnDying()
        {
            hidden = false;
            foreach (var gt in gates) Fell(gt);
            foreach (var w in walls) w.sinkT = 0f;
            traps.Clear();
            wingsLoose = false;
        }

        protected override void DyingTick(float dt)
        {
            dyT += dt;
            StepGates(dt);
            StepFx(dt);
        }

        public override void OnDefeated()
        {
            base.OnDefeated();
            foreach (var gt in gates) DropPiers(gt);
            foreach (var rb in rubble) map.AddDecor("gatewright_rubble", rb.pos, rb.frame == 1, false);
        }

        // ------------------------------------------------------------ drawing

        public override void Draw(Frame f)
        {
            var r = f.world;

            // the thresholds, on the ground
            r.layer = Layers.Decal;
            r.key = 0;
            foreach (var gt in gates)
            {
                if (!gt.Open) continue;
                string ab = gt.pair == 0 ? "a" : "b";
                var c = gt.pair == 0 ? Violet : Teal;
                r.Disc(gt.pos.x, gt.pos.y, GateR, GateR, c.WithA(0.14f + 0.12f * Math.Min(1f, gt.flare * 2f)));
                r.Prop("gatewright_sill_" + ab, gt.pos.x, gt.pos.y, (int)(g.Clock * 6f) % 4);
            }
            foreach (var t in traps)
            {
                float a = t.zone.fired ? Mth.Clamp(t.after / 0.35f, 0f, 1f) : Mth.Clamp(t.zone.age / 0.3f, 0f, 1f);
                int fr = (int)(g.Clock * 8f) % 4;
                r.Prop("gatewright_trap", t.at.x, t.at.y, fr, false, new Rgba(1, 1, 1, a));
                r.Prop("gatewright_trap", t.exit.x, t.exit.y, (fr + 2) % 4, true, new Rgba(1, 1, 1, a * 0.55f));
            }
            foreach (var e in fx)
            {
                if (!e.flat) continue;
                r.Prop(e.prop, e.pos.x, e.pos.y, (int)e.t);
            }
            // the volley's aim, while he winds up
            if (state == "volley" && sub == 1 && stunT <= 0f)
            {
                Vec2 o = BodyCenter();
                bool on = (int)(g.Clock * 12f) % 2 == 0;
                for (int i = 0; i < 12; i++)
                {
                    Vec2 p = (o + aimDir * (36f + i * 12f) + new Vec2(0, 9f)).Round();
                    r.Rect(p.x - 1, p.y - 1, 2, 2, (on ^ (i % 2 == 0) ? VioletHot : Violet).WithA(0.85f));
                }
            }
            // the little arches' aim
            if (wingsLoose && !dying)
                for (int i = 0; i < 2; i++)
                    if (wingFlare[i] > 0f && map.player != null)
                    {
                        Vec2 o = WingAt(i);
                        Vec2 d = (map.player.Center() - (o + new Vec2(0, -30f))).Normalized();
                        for (int k = 0; k < 6; k++)
                        {
                            Vec2 p = (o + d * (14f + k * 10f) + new Vec2(0, -21f)).Round();
                            r.Rect(p.x - 1, p.y - 1, 2, 2, VioletHot.WithA(0.8f));
                        }
                    }

            // the doors, each at its own depth
            foreach (var gt in gates) DrawGate(f, gt);
            foreach (var rb in rubble)
            {
                r.layer = Layers.Sorted;
                r.key = rb.pos.y - 4f;
                r.Prop("gatewright_rubble", rb.pos.x, rb.pos.y, rb.frame);
            }

            // him
            r.layer = Layers.Sorted;
            r.key = pos.y;
            if (!hidden)
            {
                bool flip = spr != null && spr.flip;
                if (!wingsLoose && !(dying && dyT > 0.3f)) DrawWings(f, flip);
                DrawShadow(f, 26f);
                DrawSprite(f);
                DrawStun(f);
                f.Light(pos + new Vec2(0, -66), Violet, 54f, stunT > 0f ? 0.18f : 0.38f);
            }
            if (wingsLoose && !dying)
            {
                for (int i = 0; i < 2; i++)
                {
                    Vec2 w = WingAt(i).Round();
                    r.layer = Layers.Sorted;
                    r.key = w.y;
                    float bob = MathF.Round(MathF.Sin(clock * 3f + i) * 2f);
                    r.Add(new Quad { sheet = g.Art.Shadows, sx = 14, sy = 0, sw = 18, sh = 7, x = w.x - 9, y = w.y - 3, w = 18, h = 7, tint = Rgba.White });
                    int fr = wingFlare[i] > 0f ? 2 : stunT > 0f ? 0 : 1;
                    r.Prop("gatewright_wing", w.x, w.y - 26f + bob, fr, i == 1);
                    f.Light(w + new Vec2(0, -36), Violet, 30f, wingFlare[i] > 0f ? 0.6f : 0.25f);
                }
            }
            // what he drove through the doors
            foreach (var e in fliers)
            {
                float t = Mth.Clamp(e.t / Math.Max(0.01f, e.dur), 0f, 1f);
                Vec2 p = e.a.Lerp(e.b, t);
                float lift = e.lift * MathF.Sin(t * Mth.Pi) + 10f;
                r.layer = Layers.Sorted;
                r.key = p.y + 1f;
                int fr = (int)(e.t * 20f) % 4;
                r.Prop("gatewright_block", p.x, p.y - lift, fr);
            }
            foreach (var e in fx)
            {
                if (e.flat) continue;
                r.layer = Layers.Sorted;
                r.key = e.pos.y + 6f;
                r.Prop(e.prop, e.pos.x, e.pos.y, (int)e.t);
            }
            // his turned stones leave a trail
            r.layer = Layers.Fx;
            r.key = 0;
            foreach (var b in map.bullets.list)
            {
                if (b.left <= 0f || b.brk != TurnedBrk) continue;
                Vec2 p = b.pos + new Vec2(0, Bullets.Height);
                Vec2 d = b.vel.Normalized();
                r.Line(p - d * 9f, p - d * 2f, 2f, Violet.WithA(0.55f));
            }
        }

        void DrawWings(Frame f, bool flip)
        {
            var r = f.world;
            float s = flip ? -1f : 1f;
            float bob = MathF.Round(MathF.Sin(clock * 2.2f) * 1.5f);
            bool raised = spr != null && (spr.name == "set" || spr.name == "twist");
            float up = raised ? -6f : stunT > 0f ? 5f : 0f;
            int fr = raised ? 2 : stunT > 0f || (spr != null && spr.name == "hit") ? 0 : 1;
            if (dying) fr = 0;
            Vec2 p = pos.Round();
            // the far one first, a little higher
            r.Prop("gatewright_wing", p.x + s * 22f, p.y - 70f + up - bob, fr, !flip);
            r.Prop("gatewright_wing", p.x - s * 25f, p.y - 66f + up + bob, fr, flip);
        }

        void DrawGate(Frame f, Gate gt)
        {
            var r = f.world;
            r.layer = Layers.Sorted;
            r.key = gt.pos.y;
            string ab = gt.pair == 0 ? "a" : "b";
            Vec2 p = gt.pos;
            if (gt.falling)
            {
                int fr = Math.Min(2, (int)(gt.fallT / 0.14f));
                r.Prop("gatewright_gate_fall", p.x, p.y, fr);
                return;
            }
            if (!gt.rising && gt.rise <= 0f) return;
            if (!gt.Open)
            {
                int fr = Math.Min(2, (int)(gt.rise * 3f));
                r.Prop("gatewright_gate_" + ab, p.x, p.y, fr);
                return;
            }
            float glowK = Math.Min(1f, gt.flare * 2.5f);
            r.Prop("gatewright_veil_" + ab, p.x, p.y, (int)(g.Clock * 7f + gt.socket) % 4, false, new Rgba(1f + glowK * 0.5f, 1f + glowK * 0.5f, 1f + glowK * 0.5f, 1f));
            r.Prop("gatewright_gate_" + ab, p.x, p.y, 3);
            bool hot = gt.key != null && gt.key.flash > 0f;
            r.Prop("gatewright_key_" + ab, p.x, p.y, gt.wear, false, hot ? new Rgba(1.7f, 1.7f, 1.7f) : Rgba.White);
            f.Light(p + new Vec2(0, -22), gt.pair == 0 ? Violet : Teal, 46f + 20f * glowK, 0.3f + 0.4f * glowK);
        }
    }
}
