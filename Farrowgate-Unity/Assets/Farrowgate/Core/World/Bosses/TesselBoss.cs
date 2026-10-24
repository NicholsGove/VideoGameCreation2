// Queen Tessel, Every Thread Remembers: a spider that is also a loom, in a
// cave she has strung like one.
//
// The idea: the web is the arena. Crimson threads run across the floor from
// beam to beam. A thread snags whoever walks into it (half speed for a
// moment); a roll goes over it and a melee swing cuts it. She runs along her
// threads at twice the speed she crawls, and every attack she has either
// lays thread or uses what is already laid.
//
// Phase 1 "Warp":    she casts warp threads either side of you, top beam to
//                    bottom beam, and then sews down the corridor between
//                    them: three needles in a row out of the dark. Her
//                    tether is a line thrown at you that drags you in under
//                    her fangs until you roll or cut it.
// Phase 2 "Weft":    at 60% she climbs her own line out of sight. While she
//                    is up the weft comes down across the warp, row after
//                    row, each with one gap in it; then her shadow settles
//                    on you and she drops.
// Phase 3 "Unravel": at 28% she comes apart. She throws threads out from
//                    herself to every wall and hauls the whole web in: each
//                    thread in the cave snaps along its length in turn, a
//                    lane apiece, and then she is spent. Needles come in
//                    fives.
//
// The opening: a thread she has her weight on shines and hums. Cut it,
// anywhere along its length, and she goes down for three seconds: "THREAD
// CUT". Cutting her tether staggers her too. Her shuttle (the abdomen) takes
// half as much again from behind.
//
// Cocoons hang on distaffs round the edge. One ripens every so often and
// lets out a spiderling unless it is broken first; one in four has something
// worth having in it. They are spun again after a while.
//
// Framework notes (see the report): the kit's zones cannot slow without
// being drawn as a pool, so the snag is done through Player.drift; and the
// threads are cut through small proxy entities that sit at the nearest point
// of each thread to the player, since melee looks for entities, not lines.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class TesselBoss : BossBase
    {
        const int MaxStrands = 12;
        const int MaxWarp = 4;
        const float SnagTime = 0.65f;       // how long silk clings after a thread is touched
        const float SnagSlow = 0.45f;       // and how much of the walk it leaves
        const float SkyHigh = 300f;         // how far up "out of sight" is

        static readonly Rgba Crimson = Rgba.Hex("c4283c");
        static readonly Rgba Bright = Rgba.Hex("ff7088");
        static readonly Rgba Deep = Rgba.Hex("5a1626");
        static readonly Rgba Silk = Rgba.Hex("e8e4da");
        static readonly Rgba Gold = Rgba.Hex("f7d16d");
        static readonly Rgba Teal = Rgba.Hex("4fc7b4");
        static readonly Rgba Ink = Rgba.Hex("17111b");
        static readonly Rgba KnotPink = Rgba.Hex("f2a3ae");
        const float KnotSpeed = 22f, KnotReach = 52f;
        const float NeedleR = 22f, NeedleGap = 38f;
        const float EchoTime = 0.5f;

        static readonly string[] Script1 = { "cast", "travel", "stab", "run", "tether", "travel", "stab", "run" };
        static readonly string[] Script2 = { "climb", "stab", "run", "tether", "cast", "run", "stab", "travel" };
        static readonly string[] Script3 = { "home", "unravel", "flurry", "travel", "climb", "cast", "run", "stab" };

        /// One thread across the floor.
        public sealed class Strand
        {
            public Vec2 a, b;
            public int kind;                // 0 warp (beam to beam, down the field), 1 weft (across it), 2 thrown out from her
            public float age, life;
            public float grow = 1f;         // how much of it has been laid, a toward b
            public float goneT = -1f;       // counting up once it is cut, frayed through or pulled in
            public int goneHow;             // 0 frayed, 1 cut, 2 pulled in
            public Vec2 cutAt;
            public Zone lane;               // marked along it when it is about to snap
            public float snapIn = -1f;      // seconds until that mark is made
            public bool held;               // she has her weight on it
            public float hum;
            public float echoCd;            // it does not answer every footstep
            public TesselThread proxy;
            public bool Live => goneT < 0f && grow >= 1f;
        }

        /// A thread that was walked into remembers it: a bead gathers where it was touched and comes away as two knots.
        sealed class Echo { public Strand on; public Vec2 at; public float t; }

        struct Needle { public Vec2 pos; public float t; }
        struct Puff { public Vec2 pos; public float t; }

        readonly List<Strand> strands = new List<Strand>();
        readonly List<TesselCocoon> cocoons = new List<TesselCocoon>();
        readonly List<Enemy> brood = new List<Enemy>();
        readonly List<Needle> needles = new List<Needle>();
        readonly List<Puff> puffs = new List<Puff>();
        readonly List<Echo> echoes = new List<Echo>();
        readonly List<Zone> pending = new List<Zone>();        // marks of the attack in hand: taken back if she is knocked out of it

        string[] script = Script1;
        int scriptIdx;
        string after = "";                  // what follows a walk that was not in the script
        float topY, botY, leftX, rightX;    // where threads are tied off on the beams
        float air = SkyHigh;                // how far off the floor she is
        bool aloft = true;
        int announce;
        float hatchCd = 4.5f;

        // travelling
        readonly List<Vec2> path = new List<Vec2>();
        bool onThread;
        float travelT, runDust;

        // needles
        float windT;
        int stabsLeft, stabN;
        float stabGap;
        Vec2 rowAt, rowDir;
        bool struck;

        // the cast
        bool castDone;
        int casts;

        // the tether
        Vec2 aimDir = Vec2.Right, hook;
        float hookFlown;
        bool tethered;
        float tetherT;
        Zone fang;
        TesselThread tetherProxy;
        int tetherHints = 2;

        // the shuttle pass: a run down a thread with her whole weight behind it
        Strand runOn;
        Vec2 runFrom, runTo, runDir;
        Zone runMark;
        bool runHit;

        // climbing and dropping
        Vec2 shadow;
        float aloftT;
        int weftRows;
        float weftT, sewT;
        Zone dropZone;
        bool landNow;

        // unravelling
        bool radialsOut, snapsSet;
        float unravelT;

        // the snag
        float snagT;
        Vec2 lastDrift;
        int snagHints = 2;

        float fallT;                        // seconds into her death: the cave lightens as the web comes down

        // the opening
        float wary;                         // after a fall she keeps her feet for a while
        int cutHints = 3;
        float cutHintT = 4f;
        int stumbles;

        public TesselBoss()
        {
            bodyY = 12f;
            bodyR = 18f;
        }

        public override float DrawExtent => 1000f;
        protected override float TextHeight => 84f;
        protected override string BrokenText => "BROKEN: her legs give!";

        Vec2 Mouth => pos + new Vec2(spr != null && spr.flip ? -40f : 40f, -24f);
        bool Frayed => phase >= 3;

        // ------------------------------------------------------------ the cave

        protected override void OnStart()
        {
            SetPresent(false);
            Vec2 at = ArenaCenter + new Vec2(0, -44f);
            pos = at.Round();
            body.x = pos.x;
            body.y = pos.y - bodyY;
            if (spr != null) spr.Play("hang");
        }

        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            topY = box.y - 2f;
            botY = box.Bottom + 8f;
            leftX = box.x - 5f;
            rightX = box.Right + 5f;
            Vec2 c = box.Center.Round();

            if (g.Art.tiles.ContainsKey("tessel_floor_0"))
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        int h = Mth.CellHash(x, y, 13) % 16;
                        map.SetOver(x, y, "tessel_floor_" + (h < 9 ? 0 : h < 12 ? 1 : h < 14 ? 2 : 3));
                    }

            // the loom's frame, inside the fence: a beam along the top and the bottom, a post up each side
            if (g.Art.HasProp("tessel_beam_h0"))
            {
                int k = 0;
                for (float x = box.x - 12f; x < box.Right + 10f; x += 32f, k++)
                {
                    int kind = k % 5 == 2 ? 2 : k % 3 == 1 ? 1 : 0;
                    map.AddDecor("tessel_beam_h" + kind, new Vec2(x, box.y - 5f));
                    // the way in is left open
                    if (x + 32f < c.x - 26f || x > c.x + 40f) map.AddDecor("tessel_beam_h" + (kind == 2 ? 1 : kind == 1 ? 2 : 0), new Vec2(x, box.Bottom + 13f));
                }
                k = 0;
                for (float y = box.y + 26f; y < box.Bottom + 12f; y += 32f, k++)
                {
                    map.AddDecor("tessel_beam_v" + (k % 4 == 1 ? 1 : k % 4 == 3 ? 2 : 0), new Vec2(box.x - 12f, y));
                    map.AddDecor("tessel_beam_v" + (k % 4 == 2 ? 1 : k % 4 == 0 ? 2 : 0), new Vec2(box.Right + 12f, y));
                }
            }

            // cocoons on their distaffs, round the edge
            var at = new[]
            {
                new Vec2(-262f, -112f), new Vec2(-270f, 78f), new Vec2(262f, -104f), new Vec2(268f, 84f), new Vec2(-128f, -160f), new Vec2(136f, -158f),
            };
            for (int i = 0; i < at.Length; i++)
            {
                var co = new TesselCocoon(this) { index = i, pos = (c + at[i]).Round(), flip = at[i].x > 0f };
                map.AddNow(co);
                cocoons.Add(co);
            }

            // what the cave was before it was a loom, and what she has left about
            Decor("tessel_web_b", new Vec2(box.x - 2f, box.y + 2f), false, true);
            Decor("tessel_web_b", new Vec2(box.Right + 2f, box.y + 2f), true, true);
            Decor("tessel_web_a", c + new Vec2(-176f, 112f), false, true);
            Decor("tessel_web_a", c + new Vec2(204f, -34f), true, true);
            Decor("tessel_web_c", c + new Vec2(60f, 140f), false, true);
            Decor("tessel_web_c", c + new Vec2(-96f, -92f), true, true);
            Decor("tessel_web_c", c + new Vec2(-232f, -8f), false, true);
            Decor("tessel_stalag_2", new Vec2(box.x + 16f, box.Bottom - 2f), false, false);
            Decor("tessel_stalag_1", new Vec2(box.Right - 14f, box.Bottom + 2f), true, false);
            Decor("tessel_stalag_0", new Vec2(box.x + 44f, box.Bottom + 4f), false, false);
            Decor("tessel_stalag_1", new Vec2(box.x + 22f, box.y + 30f), false, false);
            Decor("tessel_stalag_0", new Vec2(box.Right - 40f, box.y + 20f), true, false);
            Decor("tessel_stalag_2", new Vec2(box.Right - 12f, box.y + 46f), true, false);
            Decor("tessel_bundle_0", c + new Vec2(-214f, 150f), false, false);
            Decor("tessel_bundle_1", c + new Vec2(238f, 150f), false, false);
            Decor("tessel_bundle_1", c + new Vec2(-40f, -166f), true, false);
            Decor("tessel_bundle_0", c + new Vec2(206f, -150f), true, false);
            Decor("tessel_spool", c + new Vec2(-150f, 38f), false, true);
            Decor("tessel_spool", c + new Vec2(118f, 96f), true, true);
            Decor("tessel_spool", c + new Vec2(34f, -122f), false, true);
            for (int i = 0; i < 5; i++)
                Decor("tessel_drape", new Vec2(box.x + 60f + i * 122f + (i % 2) * 14f, box.y - 12f), i % 2 == 1, false);

            // the loom is already strung when you walk in
            AddStrand(new Vec2(c.x - 118f, topY), new Vec2(c.x - 86f, botY), 0, 26f, true);
            AddStrand(new Vec2(c.x + 96f, topY), new Vec2(c.x + 132f, botY), 0, 30f, true);
        }

        void Decor(string name, Vec2 at, bool flip, bool flat)
        {
            if (g.Art.HasProp(name)) map.AddDecor(name, at, flip, flat);
        }

        public override void Activate()
        {
            base.Activate();
            // down she comes on her own line
            air = SkyHigh;
            aloft = true;
            if (spr != null) spr.Play("hang");
            Go("descend", 1.25f);
            g.Sfx("swing", 0.6f, -4f);
        }

        // ------------------------------------------------------------ threads

        static Vec2 Closest(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 d = b - a;
            float len2 = d.LengthSq();
            float t = len2 <= 0.0001f ? 0f : Mth.Clamp((p - a).Dot(d) / len2, 0f, 1f);
            return a + d * t;
        }

        int Count(int kind)
        {
            int n = 0;
            foreach (var s in strands)
                if (s.goneT < 0f && s.kind == kind) n++;
            return n;
        }

        int LiveStrands()
        {
            int n = 0;
            foreach (var s in strands)
                if (s.goneT < 0f) n++;
            return n;
        }

        Strand AddStrand(Vec2 a, Vec2 b, int kind, float life, bool building = false)
        {
            // never more than the loom will hold: the oldest thread she is not standing on goes first
            for (int guard = 0; guard < 4 && LiveStrands() >= MaxStrands; guard++)
            {
                Strand old = null;
                foreach (var s in strands)
                    if (s.goneT < 0f && !s.held && s.lane == null && (old == null || s.age > old.age)) old = s;
                if (old == null) break;
                EndStrand(old, 0, old.a);
            }
            var st = new Strand { a = a, b = b, kind = kind, life = life, grow = building ? 1f : 0f };
            st.proxy = new TesselThread(this) { a = a, b = b, live = building, group = "boss_add" };
            st.proxy.pos = a;
            if (building) map.AddNow(st.proxy);
            else map.Add(st.proxy);
            strands.Add(st);
            return st;
        }

        void EndStrand(Strand s, int how, Vec2 at)
        {
            if (s.goneT >= 0f) return;
            s.goneT = 0f;
            s.goneHow = how;
            s.cutAt = at;
            s.held = false;
            if (s.lane != null && !s.lane.fired) s.lane.done = true;
            s.lane = null;
            s.snapIn = -1f;
            if (s.proxy != null)
            {
                s.proxy.live = false;
                s.proxy.hittable = false;
                if (!s.proxy.removed) s.proxy.Remove();
            }
        }

        /// A blade went through a thread (or through the tether). Called after the step.
        public void ThreadCut(TesselThread t)
        {
            if (t == tetherProxy)
            {
                if (tethered) TetherCut();
                return;
            }
            Strand s = null;
            foreach (var x in strands)
                if (x.proxy == t) { s = x; break; }
            if (s == null || s.goneT >= 0f) return;
            bool under = s.held;
            Vec2 at = t.pos;
            EndStrand(s, 1, at);
            map.bullets.SparkAt(at, Bright, 10);
            map.bullets.SparkAt(at, Silk, 6);
            g.Sfx("chop", 1.7f, -5f);
            if (!active || dying || stunT > 0f || aloft) return;
            if (under && wary <= 0f)
            {
                stumbles++;
                wary = 3f + 8f;
                CancelAttack();
                Stun(3f, "THREAD CUT: she falls!");
                // she may be a long way up the thread from where it was cut
                if (at.DistanceTo(pos) > 110f) map.bullets.Text(at + new Vec2(0, -20f), "Cut! She falls", Gold);
                Shake(5f);
                map.bullets.SparkAt(pos + new Vec2(0, -8f), Silk, 24);
                AddPuff(pos);
            }
            else if (under) map.bullets.Text(at + new Vec2(0, -18f), "She keeps her feet", Silk);
        }

        /// The fence end of a ray from inside the field.
        Vec2 ToWall(Vec2 from, Vec2 dir)
        {
            float best = 1e9f;
            if (dir.x > 0.001f) best = Math.Min(best, (rightX - from.x) / dir.x);
            if (dir.x < -0.001f) best = Math.Min(best, (leftX - from.x) / dir.x);
            if (dir.y > 0.001f) best = Math.Min(best, (botY - from.y) / dir.y);
            if (dir.y < -0.001f) best = Math.Min(best, (topY - from.y) / dir.y);
            if (best > 9e8f) best = 0f;
            return from + dir * Math.Max(0f, best);
        }

        /// A thread struck hard sheds its knots: beads of thread that start slowly (time to see them and step
        /// between), gather a little speed, and are gone a few strides out.
        void Knot(Vec2 at, Vec2 side, float along)
        {
            Vec2 dir = (side + side.Orthogonal() * along).Normalized();
            ShootEx(new Bullets.Shot { pos = at + dir * 4f, vel = dir * KnotSpeed, dmg = 6f, left = KnotReach, color = KnotPink, radius = 2f, accel = 2.4f });
        }

        /// Knots off a length of thread, `gap` apart, to both sides or to alternate ones.
        void ShedKnots(Vec2 a, Vec2 b, float gap, bool both)
        {
            float len = a.DistanceTo(b);
            if (len < 8f) return;
            Vec2 d = (b - a) / len;
            Vec2 side = d.Orthogonal();
            int i = 0;
            for (float t = gap * 0.5f; t < len; t += gap, i++)
            {
                Vec2 p = a + d * t;
                float skew = g.Rnd.Range(-0.2f, 0.2f);
                if (both || i % 2 == 0) Knot(p, side, skew);
                if (both || i % 2 == 1) Knot(p, -side, skew);
            }
        }

        /// Mark a lane and string a thread along it when the mark goes off.
        void LayThread(Vec2 a, Vec2 b, int kind, float warn, float damage, float life, bool beaten = false)
        {
            var z = Lane(a, b, 9f, warn, damage, Crimson);
            z.onFire = _ =>
            {
                if (dying || removed) return;
                var s = AddStrand(a, b, kind, life);
                s.grow = 1f;
                s.proxy.live = true;
                s.hum = 0.3f;
                g.Sfx("swing", 1.8f, -9f);
                // weft is beaten down, and the knots jump out of it
                if (beaten) ShedKnots(a, b, 44f, false);
            };
        }

        void StepStrands(float dt)
        {
            bool present = !aloft && !dying;
            for (int i = strands.Count - 1; i >= 0; i--)
            {
                var s = strands[i];
                if (s.goneT >= 0f)
                {
                    s.goneT += dt;
                    if (s.goneT > 0.45f) strands.RemoveAt(i);
                    continue;
                }
                s.age += dt;
                s.hum = Math.Max(0f, s.hum - dt);
                s.echoCd = Math.Max(0f, s.echoCd - dt);
                if (s.grow < 1f)
                {
                    s.grow = Math.Min(1f, s.grow + dt * 5f);
                    if (s.grow >= 1f && s.proxy != null) s.proxy.live = true;
                }
                s.held = present && s.grow >= 1f && Closest(pos, s.a, s.b).DistanceSqTo(pos) < 11f * 11f;
                // a thread with a mark on it, or one she is on, does not fray out from under the fight
                if (s.age >= s.life && s.lane == null && s.snapIn < 0f && !s.held) EndStrand(s, 0, s.a);
            }
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            float k = 1f;
            if (state == "travel" && onThread) k = 1.8f;
            else if (state == "unravel") k = 1.3f;
            if (spr != null) spr.Step(dt, k);

            if (announce != 0)
            {
                int p = announce;
                announce = 0;
                if (p == 2)
                {
                    g.Toast("Queen Tessel climbs her own thread. Watch for her shadow, and keep off the lines while the weft comes down.");
                    Say("WEFT");
                    script = Script2;
                    scriptIdx = 0;
                    hatchCd = Math.Min(hatchCd, 2.5f);
                }
                else if (p == 3)
                {
                    g.Toast("Queen Tessel is coming unravelled. She hauls the whole web in, and every thread snaps along its length.");
                    Say("UNRAVEL");
                    script = Script3;
                    scriptIdx = 0;
                    hatchCd = Math.Min(hatchCd, 1.5f);
                    if (g.Art.bosses.TryGetValue("tessel_frayed", out var art))
                    {
                        bool flip = spr != null && spr.flip;
                        string playing = spr != null ? spr.name : "idle";
                        spr = new SpriteAnim(art, playing) { flip = flip };
                    }
                    map.bullets.SparkAt(BodyCenter(), Crimson, 40);
                }
                Shake(5f);
            }

            wary = Math.Max(0f, wary - dt);
            StepStrands(dt);
            var pl = map.player;
            if (pl != null && !pl.dead) StepSnag(dt, pl);
            for (int i = needles.Count - 1; i >= 0; i--)
            {
                var n = needles[i];
                n.t += dt;
                if (n.t > 0.62f) needles.RemoveAt(i);
                else needles[i] = n;
            }
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.t += dt;
                if (p.t > 0.4f) puffs.RemoveAt(i);
                else puffs[i] = p;
            }
            for (int i = echoes.Count - 1; i >= 0; i--)
            {
                var e = echoes[i];
                // a thread that is cut or gone forgets
                if (e.on.goneT >= 0f)
                {
                    echoes.RemoveAt(i);
                    continue;
                }
                e.t -= dt;
                if (e.t > 0f) continue;
                echoes.RemoveAt(i);
                Vec2 side = (e.on.b - e.on.a).Normalized().Orthogonal();
                Knot(e.at, side, 0f);
                Knot(e.at, -side, 0f);
                map.bullets.SparkAt(e.at, KnotPink, 4);
                e.on.hum = Math.Max(e.on.hum, 0.2f);
            }
            pending.RemoveAll(z => z.done || z.fired);
            brood.RemoveAll(e => e.removed);
            StepCocoons(dt);
            StepHints(dt, pl);
        }

        /// Silk clings: a thread walked into slows the player for a moment. A roll goes clean over.
        void StepSnag(float dt, Player pl)
        {
            Vec2 own = pl.velocity - lastDrift;          // what their own legs did last tick
            lastDrift = Vec2.Zero;
            bool rolling = pl.rollT > 0f;
            if (!rolling)
            {
                foreach (var s in strands)
                {
                    if (!s.Live) continue;
                    if (Closest(pl.pos, s.a, s.b).DistanceSqTo(pl.pos) > 4.5f * 4.5f) continue;
                    if (snagT <= 0f)
                    {
                        g.Sfx("jam", 1.5f, -12f);
                        if (snagHints > 0)
                        {
                            snagHints--;
                            map.bullets.Text(pl.pos + new Vec2(0, -46f), "Snagged! Roll over a thread, or cut it", Silk);
                        }
                    }
                    snagT = SnagTime;
                    s.hum = Math.Max(s.hum, 0.25f);
                    if (s.echoCd <= 0f && echoes.Count < 6 && active)
                    {
                        s.echoCd = 1.5f;
                        echoes.Add(new Echo { on = s, at = Closest(pl.pos, s.a, s.b), t = EchoTime });
                    }
                    break;
                }
            }
            if (snagT > 0f)
            {
                snagT -= dt;
                if (!rolling)
                {
                    float len = own.Length();
                    if (len > 130f) own = own * (130f / len);
                    Vec2 d = own * -(1f - SnagSlow);
                    pl.drift += d;
                    lastDrift += d;
                }
            }
            if (tethered && !rolling)
            {
                Vec2 to = pos - pl.pos;
                float dist = to.Length();
                if (dist > 44f)
                {
                    Vec2 d = to / dist * 64f;
                    pl.drift += d;
                    lastDrift += d;
                }
            }
        }

        void StepCocoons(float dt)
        {
            if (!active || dying) return;
            hatchCd -= dt;
            if (hatchCd > 0f) return;
            hatchCd = RipenOne() ? (phase == 1 ? 10f : phase == 2 ? 8f : 7f) : 2f;
        }

        /// Bring one hanging cocoon to term, if the brood has room for another. False if nothing could be done.
        bool RipenOne()
        {
            int cap = phase == 1 ? 2 : 3;
            int coming = 0;
            foreach (var c in cocoons)
                if (!c.removed && c.state == 1) coming++;
            if (brood.Count + coming >= cap) return false;
            TesselCocoon pick = null;
            int seen = 0;
            foreach (var c in cocoons)
            {
                if (c.removed || c.state != 0) continue;
                seen++;
                if (g.Rnd.Int(seen) == 0) pick = c;
            }
            if (pick == null) return false;
            pick.Ripen(2.2f);
            return true;
        }

        /// A cocoon has come to term.
        public void Hatch(TesselCocoon c)
        {
            if (!active || dying) return;
            Vec2 at = ClampToArena(c.pos + new Vec2(c.flip ? -14f : 14f, 6f), 14f);
            var e = Summon("spiderling", at);
            brood.Add(e);
            map.bullets.SparkAt(c.pos + new Vec2(c.flip ? -10f : 10f, -20f), Silk, 14);
            g.Sfx("spit", 1.5f, -6f);
        }

        /// A cocoon was broken before it hatched. One in four had something in it.
        public void CocoonBroken(TesselCocoon c)
        {
            Vec2 at = c.pos + new Vec2(c.flip ? -10f : 10f, -4f);
            map.bullets.SparkAt(at + new Vec2(0, -14f), Silk, 18);
            if (!g.Rnd.Chance(0.25f))
            {
                map.bullets.Text(at + new Vec2(0, -34f), "Nothing hatches", Silk);
                return;
            }
            string id = g.Data.items.ContainsKey("bandage") ? "bandage" : "tallies";
            map.SpawnPickup(id, 1, at);
            map.SpawnPickup("tallies", 6, at);
            map.bullets.Text(at + new Vec2(0, -34f), "Something was wrapped in it!", Gold);
        }

        /// Point out the thread she is standing on until the player has cut one.
        void StepHints(float dt, Player pl)
        {
            if (pl == null || stumbles > 0 || cutHints <= 0 || !active || aloft || stunT > 0f || wary > 0f) return;
            cutHintT -= dt;
            if (cutHintT > 0f) return;
            Strand best = null;
            float bestD = 150f * 150f;
            Vec2 at = Vec2.Zero;
            foreach (var s in strands)
            {
                if (!s.Live || !s.held) continue;
                Vec2 q = Closest(pl.pos, s.a, s.b);
                float d = q.DistanceSqTo(pl.pos);
                if (d < bestD) { bestD = d; best = s; at = q; }
            }
            if (best == null)
            {
                cutHintT = 0.5f;
                return;
            }
            cutHintT = 7f;
            cutHints--;
            map.bullets.Text(at + new Vec2(0, -14f), "She stands on this thread. Cut it!", Gold);
        }

        void AddPuff(Vec2 at)
        {
            if (puffs.Count < 8) puffs.Add(new Puff { pos = at });
        }

        // ------------------------------------------------------------ the fight

        protected override void OnPhase(int p)
        {
            // called from inside a hit: only a note here, the rest happens on the next tick
            announce = p;
        }

        protected override float DamageMult(HitInfo info)
        {
            if (!info.hasDir) return 1f;
            float fx = spr != null && spr.flip ? -1f : 1f;
            // the shuttle, from behind
            return info.dir.Normalized().x * fx > 0.35f ? 1.5f : 1f;
        }

        /// Knocked out of whatever she was doing: what was marked for it is taken back.
        void CancelAttack()
        {
            foreach (var z in pending)
                if (!z.fired) z.done = true;
            pending.Clear();
            foreach (var s in strands)
            {
                if (s.lane != null && !s.lane.fired) s.lane.done = true;
                s.lane = null;
                s.snapIn = -1f;
            }
            ReleaseTether();
            fang = null;
            runMark = null;
            runOn = null;
            radialsOut = snapsSet = false;
            stabsLeft = 0;
            path.Clear();
            after = "";
        }

        protected override void OnStunned()
        {
            CancelAttack();
            if (spr != null) spr.Play("dazed", true);
        }

        protected override void OnStunEnd()
        {
            base.OnStunEnd();
            if (spr != null) spr.Play("idle");
            stateT = 0.6f;
        }

        void Rest(float seconds)
        {
            Go("idle", seconds);
            if (spr != null) spr.Play("idle");
        }

        protected override void Fight(float dt, Player pl)
        {
            Vec2 to = pl.pos - pos;
            switch (state)
            {
                case "descend":
                {
                    stateT -= dt;
                    float k = Mth.Clamp(stateT / 1.25f, 0f, 1f);
                    air = SkyHigh * k * k;
                    if (stateT <= 0f) Land(false);
                    break;
                }
                case "idle":
                    stateT -= dt;
                    if (Math.Abs(to.x) > 6f) Face(to);
                    if (stateT <= 0f) Next(pl);
                    break;
                case "travel": StepTravel(dt, pl); break;
                case "cast": StepCast(dt, pl); break;
                case "stab": StepStab(dt, pl); break;
                case "aim": StepAim(dt, pl); break;
                case "throw": StepThrow(dt, pl); break;
                case "reel": StepReel(dt, pl); break;
                case "recoil":
                    stateT -= dt;
                    if (stateT <= 0f) Rest(0.3f);
                    break;
                case "poise": StepPoise(dt, pl); break;
                case "dash": StepDash(dt, pl); break;
                case "skid":
                    stateT -= dt;
                    if (stateT <= 0f) Rest(0.2f);
                    break;
                case "climb": StepClimb(dt, pl); break;
                case "aloft": StepAloft(dt, pl); break;
                case "drop": StepDrop(dt, pl); break;
                case "landed":
                    stateT -= dt;
                    if (stateT <= 0.5f && spr != null && spr.name == "land" && spr.done) spr.Play("idle");
                    if (stateT <= 0f) Rest(0.2f);
                    break;
                case "unravel": StepUnravel(dt, pl); break;
                case "spent":
                    stateT -= dt;
                    if (stateT <= 0f) Rest(0.3f);
                    break;
                default:
                    Rest(0.5f);
                    break;
            }
        }

        void Next(Player pl)
        {
            string what = after != "" ? after : script[scriptIdx++ % script.Length];
            after = "";
            switch (what)
            {
                case "cast": BeginCast(pl); break;
                case "stab": BeginStab(pl, 3); break;
                case "flurry": BeginStab(pl, 5); break;
                case "tether":
                    // out of reach she moves up instead, and throws next time
                    if (pl.pos.DistanceTo(pos) > 215f) BeginTravel(pl, false);
                    else BeginAim(pl);
                    break;
                case "climb": BeginClimb(); break;
                case "run": BeginRun(pl); break;
                case "dash": BeginPoise(pl); break;
                case "home": BeginTravel(pl, true); break;
                case "unravel": BeginUnravel(pl); break;
                default: BeginTravel(pl, false); break;
            }
        }

        // ---- moving about: a crawl over open floor, a run along a thread

        void BeginTravel(Player pl, bool home)
        {
            path.Clear();
            Vec2 want;
            if (home)
            {
                want = ArenaCenter + new Vec2(g.Rnd.Range(-30f, 30f), g.Rnd.Range(-10f, 24f));
                path.Add(want);
            }
            else PickSpot(pl);
            travelT = 3.2f;
            Go("travel");
            if (spr != null) spr.Play("walk");
        }

        /// Somewhere a good needle's throw from the player, on a thread for preference, and reached along one.
        void PickSpot(Player pl)
        {
            var box = ArenaBox;
            float bestScore = -1e9f;
            Vec2 best = pos, via = pos;
            bool useVia = false;
            // spots along the threads: crawl to the thread, then run along it
            foreach (var s in strands)
            {
                if (!s.Live || s.snapIn >= 0f || s.lane != null) continue;
                Vec2 q = Closest(pos, s.a, s.b);
                float crawl = q.DistanceTo(pos);
                float len = s.a.DistanceTo(s.b);
                if (len < 40f) continue;
                Vec2 d = (s.b - s.a) / len;
                for (float t = 24f; t < len - 24f; t += 28f)
                {
                    Vec2 p = s.a + d * t;
                    if (p.x < box.x + 40f || p.x > box.Right - 40f || p.y < box.y + 84f || p.y > box.Bottom - 22f) continue;
                    float dp = p.DistanceTo(pl.pos);
                    float run = p.DistanceTo(q);
                    if (crawl + run < 50f) continue;
                    float score = -Math.Abs(dp - 118f) - crawl * 0.9f - run * 0.2f + 40f + g.Rnd.Range(0f, 26f);
                    if (score > bestScore) { bestScore = score; best = p; via = q; useVia = crawl > 8f; }
                }
            }
            // or just open floor
            for (int i = 0; i < 5; i++)
            {
                Vec2 p = pl.pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(100f, 140f);
                p = new Vec2(Mth.Clamp(p.x, box.x + 44f, box.Right - 44f), Mth.Clamp(p.y, box.y + 84f, box.Bottom - 24f));
                float crawl = p.DistanceTo(pos);
                if (crawl < 50f) continue;
                float score = -Math.Abs(p.DistanceTo(pl.pos) - 118f) - crawl * 0.9f + g.Rnd.Range(0f, 26f);
                if (score > bestScore) { bestScore = score; best = p; useVia = false; }
            }
            if (useVia) path.Add(via);
            path.Add(best);
        }

        void StepTravel(float dt, Player pl)
        {
            travelT -= dt;
            if (path.Count == 0 || travelT <= 0f)
            {
                onThread = false;
                if (after == "dash")
                {
                    after = "";
                    BeginPoise(pl);
                }
                else Rest(0.25f);
                return;
            }
            Vec2 target = path[0];
            Vec2 d = target - pos;
            float dist = d.Length();
            if (dist < 4f)
            {
                path.RemoveAt(0);
                return;
            }
            Vec2 dir = d / dist;
            // on a thread and going its way: twice the speed
            onThread = false;
            foreach (var s in strands)
            {
                if (!s.Live) continue;
                if (Closest(pos, s.a, s.b).DistanceSqTo(pos) > 8f * 8f) continue;
                Vec2 sd = (s.b - s.a).Normalized();
                if (Math.Abs(sd.Dot(dir)) < 0.86f) continue;
                onThread = true;
                s.hum = Math.Max(s.hum, 0.2f);
                break;
            }
            float speed = def.speed * (onThread ? 2f : 1f) * (Frayed ? 1.12f : 1f);
            Slide(dir * Math.Min(dist, speed * dt));
            Face(dir);
            if (onThread)
            {
                runDust -= dt;
                if (runDust <= 0f)
                {
                    runDust = 0.06f;
                    map.bullets.SparkAt(pos + new Vec2(g.Rnd.Range(-20f, 20f), 4f), Bright, 1);
                }
            }
        }

        // ---- the shuttle pass: she takes a thread from one end and comes down it like a thrown shuttle

        /// Pick the thread nearest the player, go to the end of it that puts the player in the way, and run it.
        void BeginRun(Player pl)
        {
            var box = ArenaBox;
            Strand best = null;
            float bestD = 120f * 120f;
            foreach (var s in strands)
            {
                if (!s.Live || s.snapIn >= 0f || s.lane != null || s.age > s.life - 5f) continue;
                float d = Closest(pl.pos, s.a, s.b).DistanceSqTo(pl.pos);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best == null)
            {
                BeginTravel(pl, false);
                return;
            }
            // the part of it she can run: clear of the beams, and of the bars at the top of the screen
            Vec2 a = best.a, b = best.b;
            Vec2 d0 = (b - a).Normalized();
            float len = a.DistanceTo(b);
            float t0 = 0f, t1 = len;
            for (int i = 0; i < 40; i++)
            {
                Vec2 p0 = a + d0 * t0, p1 = a + d0 * t1;
                bool ok0 = p0.x > box.x + 44f && p0.x < box.Right - 44f && p0.y > box.y + 76f && p0.y < box.Bottom - 18f;
                bool ok1 = p1.x > box.x + 44f && p1.x < box.Right - 44f && p1.y > box.y + 76f && p1.y < box.Bottom - 18f;
                if (ok0 && ok1) break;
                if (!ok0) t0 += 8f;
                if (!ok1) t1 -= 8f;
            }
            if (t1 - t0 < 110f)
            {
                BeginTravel(pl, false);
                return;
            }
            Vec2 e0 = a + d0 * t0, e1 = a + d0 * t1;
            Vec2 q = Closest(pl.pos, e0, e1);
            // start from the end that is further from them, so the run goes through where they stand
            bool from0 = e0.DistanceSqTo(q) >= e1.DistanceSqTo(q);
            runOn = best;
            runFrom = from0 ? e0 : e1;
            runTo = from0 ? e1 : e0;
            path.Clear();
            Vec2 via = Closest(pos, e0, e1);
            if (via.DistanceTo(pos) > 8f) path.Add(via);
            path.Add(runFrom);
            travelT = 3.4f;
            after = "dash";
            Go("travel");
            if (spr != null) spr.Play("walk");
        }

        void BeginPoise(Player pl)
        {
            if (runOn == null || !runOn.Live || pos.DistanceTo(runFrom) > 14f)
            {
                runOn = null;
                Rest(0.3f);
                return;
            }
            runDir = (runTo - runFrom).Normalized();
            Go("poise", Wait(0.85f));
            Face(runDir);
            if (spr != null) spr.Play("poise", true);
            g.Sfx("reload", 0.9f, -4f);
            runOn.hum = 1.2f;
            // the mark is only a mark: she does the hurting herself as she comes through
            runMark = map.zones.Add(new Zone
            {
                shape = ZoneShape.Line, pos = runFrom + runDir * 18f, to = runTo + runDir * 30f, width = 30f, warn = stateT + 0.3f, live = 0.1f,
                damage = Dmg(24f), color = accent, tag = "boss",
            });
            pending.Add(runMark);
        }

        void StepPoise(float dt, Player pl)
        {
            stateT -= dt;
            if (runOn != null) runOn.hum = Math.Max(runOn.hum, 0.2f);
            if (runOn == null || !runOn.Live)
            {
                // the thread went out from under her before she could go
                if (runMark != null) runMark.done = true;
                runMark = null;
                Rest(0.5f);
                return;
            }
            if (stateT > 0f) return;
            if (runMark != null) runMark.done = true;
            runMark = null;
            runHit = false;
            Go("dash");
            if (spr != null) spr.Play("dash", true);
            g.Sfx("swing", 0.8f, -1f);
            g.Sfx("roar", 1.7f, -8f);
        }

        void StepDash(float dt, Player pl)
        {
            Vec2 to = runTo - pos;
            float dist = to.Length();
            float step = 500f * dt;
            if (runOn != null) runOn.hum = Math.Max(runOn.hum, 0.2f);
            if (dist <= step)
            {
                Teleport(runTo);
                runOn = null;
                Go("skid", 1.15f);
                if (spr != null) spr.Play("land", true);
                AddPuff(pos);
                Shake(2.5f);
                return;
            }
            Vec2 was = pos;
            Teleport(pos + to / dist * step);
            if (g.Rnd.Chance(0.6f)) map.bullets.SparkAt(pos + new Vec2(g.Rnd.Range(-14f, 14f), 2f), Bright, 2);
            // the thread sheds its knots behind her, to one side and the other
            float d0 = was.DistanceTo(runFrom), d1 = pos.DistanceTo(runFrom);
            const float every = 34f;
            if ((int)(d0 / every) != (int)(d1 / every))
            {
                int n = (int)(d1 / every);
                Vec2 at = runFrom + runDir * (n * every);
                Vec2 side = runDir.Orthogonal() * (n % 2 == 0 ? 1f : -1f);
                Knot(at, side, g.Rnd.Range(-0.15f, 0.15f));
            }
            // whoever is on the thread when she comes down it
            if (!runHit)
            {
                Vec2 rel = pl.pos - pos;
                float along = rel.Dot(runDir), across = rel.Dot(runDir.Orthogonal());
                if (Math.Abs(across) < 17f && along > -22f && along < 30f && pl.invuln <= 0f)
                {
                    runHit = true;
                    Vec2 side = runDir.Orthogonal() * (across >= 0f ? 1f : -1f);
                    pl.TakeDamage(Dmg(24f), new HitInfo { hasDir = true, dir = (side + runDir * 0.4f).Normalized() });
                }
            }
        }

        // ---- the cast: new threads

        void BeginCast(Player pl)
        {
            Go("cast", 0f);
            castDone = false;
            windT = 0.42f;
            if (Math.Abs(pl.pos.x - pos.x) > 6f) Face(pl.pos - pos);
            if (spr != null) spr.Play("cast", true);
            g.Sfx("reload", 0.7f, -6f);
        }

        void StepCast(float dt, Player pl)
        {
            windT -= dt;
            if (!castDone && windT <= 0f)
            {
                castDone = true;
                casts++;
                var box = ArenaBox;
                float px = Mth.Clamp(pl.pos.x, box.x + 30f, box.Right - 30f);
                float py = Mth.Clamp(pl.pos.y, box.y + 40f, box.Bottom - 30f);
                map.bullets.SparkAt(pos + new Vec2(spr != null && spr.flip ? 12f : -12f, -66f), Bright, 8);
                g.Sfx("swing", 1.4f, -4f);
                if (phase == 2 && casts % 2 == 0)
                {
                    // across instead of down: a row either side of where the player stands
                    Weft(py - g.Rnd.Range(30f, 40f), 0.9f);
                    Weft(py + g.Rnd.Range(30f, 40f), 0.9f);
                }
                else
                {
                    // the warp, either side of the player; in the last phase one more, right through them
                    float l = g.Rnd.Range(32f, 46f), r = g.Rnd.Range(32f, 46f);
                    Warp(px - l, 0.9f);
                    Warp(px + r, 0.9f);
                    if (Frayed) Warp(px, 1.05f);
                }
                windT = 0.75f;
            }
            else if (castDone && windT <= 0f) Rest(0.35f);
        }

        void Warp(float x, float warn)
        {
            var box = ArenaBox;
            float lean = g.Rnd.Range(-34f, 34f);
            float xt = Mth.Clamp(x - lean, box.x + 8f, box.Right - 8f), xb = Mth.Clamp(x + lean, box.x + 8f, box.Right - 8f);
            // not more warp than the loom carries: the oldest gives way
            if (Count(0) >= MaxWarp)
            {
                Strand old = null;
                foreach (var s in strands)
                    if (s.goneT < 0f && s.kind == 0 && !s.held && s.lane == null && (old == null || s.age > old.age)) old = s;
                if (old != null) EndStrand(old, 0, old.a);
            }
            LayThread(new Vec2(xt, topY), new Vec2(xb, botY), 0, warn, 9f, Frayed ? 30f : 22f);
        }

        /// A row of weft across the field, with one gap in it to go through.
        void Weft(float y, float warn)
        {
            var box = ArenaBox;
            y = Mth.Clamp(y, box.y + 26f, box.Bottom - 14f);
            float gap = g.Rnd.Range(box.x + 100f, box.Right - 100f);
            float lean = g.Rnd.Range(-10f, 10f);
            const float half = 40f;
            LayThread(new Vec2(leftX, y - lean), new Vec2(gap - half, y), 1, warn, 9f, 14f, true);
            LayThread(new Vec2(gap + half, y), new Vec2(rightX, y + lean), 1, warn, 9f, 14f, true);
        }

        // ---- needles: three in a row, or five that follow

        void BeginStab(Player pl, int n)
        {
            Go("stab", 0f);
            stabN = n;
            stabsLeft = n;
            struck = false;
            windT = Wait(0.5f);
            stabGap = 0f;
            if (Math.Abs(pl.pos.x - pos.x) > 6f) Face(pl.pos - pos);
            if (spr != null) spr.Play("stab_up", true);
            g.Sfx("reload", 1.3f, -6f);
            rowDir = Vec2.Zero;
        }

        /// One needle out of the dark: a marked circle, and the needle standing in it when it goes off.
        void NeedleAt(Vec2 at, float warn)
        {
            at = ClampToArena(at, 10f);
            var z = Blast(at, NeedleR, warn, 18f);
            z.onFire = zz =>
            {
                if (dying) return;
                if (needles.Count < 16) needles.Add(new Needle { pos = zz.pos });
                g.Sfx("hit", 0.55f, -3f);
                Shake(2.2f);
                map.bullets.SparkAt(zz.pos, Silk, 6);
                if (!struck)
                {
                    struck = true;
                    if (spr != null && state == "stab") spr.Play("stab", true);
                }
            };
            pending.Add(z);
        }

        void StepStab(float dt, Player pl)
        {
            windT -= dt;
            if (windT > 0f) return;
            if (stabsLeft <= 0)
            {
                Rest(stabN >= 5 ? 1.4f : 1.0f);
                return;
            }
            stabGap -= dt;
            if (stabGap > 0f) return;
            if (rowDir == Vec2.Zero)
            {
                Vec2 to = pl.pos - pos;
                float dist = to.Length();
                rowDir = dist > 1f ? to / dist : Vec2.Right;
                // the first lands short of the player, the second on them, the third beyond
                rowAt = pos + rowDir * Math.Max(46f, dist - NeedleGap + 4f);
            }
            Vec2 at;
            if (stabN >= 5)
            {
                // the five: each one where the player is going
                Vec2 lead = pl.velocity * 0.2f;
                float ll = lead.Length();
                if (ll > 26f) lead = lead * (26f / ll);
                at = pl.pos + lead;
            }
            else
            {
                at = rowAt;
                rowAt += rowDir * NeedleGap;
            }
            NeedleAt(at, 0.62f);
            stabsLeft--;
            stabGap = stabN >= 5 ? 0.26f : 0.19f;
            if (stabsLeft == 0) windT = Wait(0.62f) + 0.45f;      // until the last has landed, and a breath
        }

        // ---- the tether

        void BeginAim(Player pl)
        {
            Go("aim", Wait(0.8f));
            aimDir = (pl.Center() - Mouth).Normalized();
            Face(pl.pos - pos);
            if (spr != null) spr.Play("aim", true);
            g.Sfx("reload", 1.6f, -8f);
        }

        void StepAim(float dt, Player pl)
        {
            stateT -= dt;
            // the line follows until just before she lets go
            if (stateT > 0.24f)
            {
                Face(pl.pos - pos);
                // thrown at where a walk is taking them: stand still, turn back or roll and it goes by
                Vec2 own = pl.velocity;
                float sp = own.Length();
                if (sp > 90f) own = own * (90f / sp);
                Vec2 at = pl.Center() + own * (0.24f + pl.Center().DistanceTo(Mouth) / 460f);
                aimDir = (at - Mouth).Normalized();
            }
            if (stateT > 0f) return;
            Go("throw");
            hook = Mouth;
            hookFlown = 0f;
            if (spr != null) spr.Play("throw", true);
            g.Sfx("swing", 1.5f, -3f);
        }

        void StepThrow(float dt, Player pl)
        {
            float step = 460f * dt;
            hook += aimDir * step;
            hookFlown += step;
            if (pl.rollT <= 0f && hook.DistanceTo(pl.Center()) < 13f)
            {
                Attach(pl);
                return;
            }
            var box = ArenaBox;
            if (hookFlown > 250f || hook.x < box.x - 4f || hook.x > box.Right + 4f || hook.y < box.y - 4f || hook.y > box.Bottom + 10f)
            {
                // a miss: she is a moment gathering it in
                Go("recoil", 1.0f);
                if (spr != null) spr.Play("reel");
            }
        }

        void Attach(Player pl)
        {
            tethered = true;
            tetherT = 2.9f;
            Go("reel");
            if (spr != null) spr.Play("reel", true);
            g.Sfx("jam", 0.8f, -2f);
            map.bullets.Text(pl.pos + new Vec2(0, -46f), tetherHints > 0 ? "Tethered! Roll, or cut the line" : "Tethered!", Bright);
            if (tetherHints > 0) tetherHints--;
            tetherProxy = new TesselThread(this) { a = Mouth, b = pl.pos, live = true, group = "boss_add", follow = true };
            tetherProxy.pos = pl.pos;
            map.Add(tetherProxy);
            // what she is hauling them in to
            Vec2 dir = (pl.pos - pos).Normalized();
            fang = Blast(pos + dir * 30f, 34f, 1.5f, 28f);
            fang.onFire = _ =>
            {
                if (dying) return;
                Shake(3f);
                g.Sfx("hit", 0.5f, -2f);
                if (spr != null && state == "reel") spr.Play("stab", true);
            };
            pending.Add(fang);
        }

        void ReleaseTether()
        {
            tethered = false;
            if (tetherProxy != null)
            {
                tetherProxy.live = false;
                tetherProxy.hittable = false;
                if (!tetherProxy.removed) tetherProxy.Remove();
                tetherProxy = null;
            }
        }

        void StepReel(float dt, Player pl)
        {
            if (!tethered)
            {
                Rest(0.6f);
                return;
            }
            Face(pl.pos - pos);
            if (tetherProxy != null)
            {
                tetherProxy.a = Mouth;
                tetherProxy.b = pl.pos;
            }
            if (pl.rollT > 0f)
            {
                // rolled out of it
                map.bullets.Text(pl.pos + new Vec2(0, -46f), "Line broken", Silk);
                map.bullets.SparkAt((Mouth + pl.pos) * 0.5f, Bright, 10);
                g.Sfx("chop", 1.5f, -6f);
                ReleaseTether();
                if (fang != null && !fang.fired) fang.done = true;
                fang = null;
                Go("recoil", 0.9f);
                if (spr != null) spr.Play("hit", true);
                return;
            }
            tetherT -= dt;
            if (tetherT <= 0f || (fang != null && fang.fired && tetherT < 1.1f))
            {
                ReleaseTether();
                fang = null;
                Rest(0.9f);
            }
        }

        /// The player put a blade through the line she was hauling on.
        void TetherCut()
        {
            Vec2 mid = (Mouth + map.player.pos) * 0.5f;
            map.bullets.SparkAt(mid, Bright, 14);
            g.Sfx("chop", 1.7f, -4f);
            CancelAttack();
            Stun(1.6f, "LINE CUT: she reels back!");
        }

        // ---- up her own line, and down again

        void BeginClimb()
        {
            Go("climb", 0.36f);
            // while she is out of the way the brood comes on: something to break before it hatches
            RipenOne();
            if (spr != null) spr.Play("climb", true);
            g.Sfx("swing", 0.7f, -4f);
        }

        void StepClimb(float dt, Player pl)
        {
            stateT -= dt;
            if (stateT > 0f) return;
            if (!aloft)
            {
                aloft = true;
                SetPresent(false);
                if (spr != null) spr.Play("hang");
                shadow = pos;
            }
            air += 560f * dt;
            if (air < SkyHigh) return;
            air = SkyHigh;
            Go("aloft");
            aloftT = phase == 2 ? 3.3f : 1.8f;
            weftRows = phase == 2 ? 3 : 0;
            weftT = 0.35f;
            sewT = phase == 2 ? 2.0f : 0.35f;
        }

        void StepAloft(float dt, Player pl)
        {
            // her shadow comes after the player, a little quicker than a walk
            Vec2 d = pl.pos - shadow;
            float dist = d.Length();
            if (dist > 1f) shadow += d / dist * Math.Min(dist, (phase == 2 ? 104f : 118f) * dt);
            pos = shadow;
            body.x = pos.x;
            body.y = pos.y - bodyY;
            if (weftRows > 0)
            {
                weftT -= dt;
                if (weftT <= 0f)
                {
                    var box = ArenaBox;
                    // one through where the player is standing, then one above and one below
                    float y = pl.pos.y + (weftRows == 3 ? 0f : weftRows == 2 ? -g.Rnd.Range(52f, 66f) : g.Rnd.Range(52f, 66f));
                    if (y < box.y + 26f) y = pl.pos.y + 110f;
                    if (y > box.Bottom - 14f) y = pl.pos.y - 110f;
                    Weft(y, 0.9f);
                    weftRows--;
                    weftT = 0.55f;
                }
            }
            // and she sews from up there: one row of three, laid along the way the player is heading
            if (sewT > 0f)
            {
                sewT -= dt;
                if (sewT <= 0f)
                {
                    Vec2 heading = pl.velocity.Length() > 20f ? pl.velocity.Normalized() : (pl.pos - shadow).LengthSq() > 4f ? (pl.pos - shadow).Normalized() : Vec2.Right;
                    struck = true;
                    for (int i = 0; i < 3; i++) NeedleAt(pl.pos + heading * (NeedleGap * i - 26f), 0.66f + 0.19f * i);
                    g.Sfx("reload", 1.3f, -8f);
                }
            }
            aloftT -= dt;
            if (aloftT > 0f) return;
            // the shadow settles, and here she comes
            Vec2 at = ClampToArena(shadow, 44f);
            Teleport(at);
            shadow = at;
            dropZone = Blast(at, 42f, 1.0f, 32f);
            landNow = false;
            dropZone.onFire = _ => { landNow = true; };
            Go("drop");
            g.Sfx("swing", 0.5f, -3f);
        }

        void StepDrop(float dt, Player pl)
        {
            if (dropZone != null)
            {
                float p = dropZone.WarnProgress;
                air = SkyHigh * (1f - p * p);
            }
            if (!landNow && dropZone != null && !dropZone.done) return;
            Land(true);
        }

        void Land(bool hard)
        {
            air = 0f;
            aloft = false;
            landNow = false;
            dropZone = null;
            SetPresent(true);
            Teleport(pos);
            if (spr != null) spr.Play("land", true);
            Shake(hard ? 6f : 3.5f);
            g.Sfx("break", 0.6f, -2f);
            AddPuff(pos);
            map.bullets.SparkAt(pos, Silk, 14);
            if (hard)
            {
                // every thread she comes down on is struck like a string
                int struckN = 0;
                foreach (var s in strands)
                {
                    if (!s.Live || struckN >= 4) continue;
                    Vec2 q = Closest(pos, s.a, s.b);
                    if (q.DistanceSqTo(pos) > 46f * 46f) continue;
                    struckN++;
                    s.hum = 0.6f;
                    Vec2 d = (s.b - s.a).Normalized();
                    Vec2 a = Closest(q - d * 78f, s.a, s.b), b = Closest(q + d * 78f, s.a, s.b);
                    ShedKnots(a, b, 40f, true);
                }
            }
            Go("landed", hard ? 1.7f : 1.0f);
        }

        // ---- the unravelling: threads out to every wall, then the whole web hauled in

        void BeginUnravel(Player pl)
        {
            Go("unravel");
            unravelT = 0f;
            radialsOut = snapsSet = false;
            if (spr != null) spr.Play("cast", true);
            g.Sfx("roar", 1.5f, -4f);
        }

        void StepUnravel(float dt, Player pl)
        {
            unravelT += dt;
            if (!radialsOut && unravelT >= 0.4f)
            {
                radialsOut = true;
                // out from herself to every wall
                int n = 7;
                float off = g.Rnd.Float() * Mth.Tau;
                Vec2 from = pos + new Vec2(0, -2f);
                for (int i = 0; i < n; i++)
                {
                    Vec2 dir = Vec2.FromAngle(off + Mth.Tau * i / n + g.Rnd.Range(-0.12f, 0.12f));
                    LayThread(from, ToWall(from, dir), 2, 0.8f, 9f, 40f);
                }
                g.Sfx("swing", 1.2f, -2f);
                Say("She throws out her web");
            }
            if (radialsOut && !snapsSet && unravelT >= 0.4f + Wait(0.8f) + 0.55f)
            {
                snapsSet = true;
                if (spr != null) spr.Play("reel", true);
                // round the dial from where the player is not: every live thread, in turn
                var order = new List<Strand>();
                foreach (var s in strands)
                    if (s.Live) order.Add(s);
                float start = (pl.pos - pos).Angle() + Mth.Pi * 0.5f;
                Vec2 me = pos;
                order.Sort((x, y) =>
                {
                    float ax = Mth.Fmod(((Closest(me, x.a, x.b) * 0.4f + (x.a + x.b) * 0.3f) - me).Angle() - start + Mth.Tau * 4f, Mth.Tau);
                    float ay = Mth.Fmod(((Closest(me, y.a, y.b) * 0.4f + (y.a + y.b) * 0.3f) - me).Angle() - start + Mth.Tau * 4f, Mth.Tau);
                    return ax.CompareTo(ay);
                });
                for (int i = 0; i < order.Count; i++) order[i].snapIn = 0.05f + i * 0.27f;
                g.Sfx("roar", 1.8f, -6f);
                Say("She hauls it in!");
            }
            if (snapsSet)
            {
                bool any = false;
                foreach (var s in strands)
                {
                    if (s.goneT >= 0f) continue;
                    if (s.snapIn >= 0f)
                    {
                        any = true;
                        s.snapIn -= dt;
                        if (s.snapIn <= 0f)
                        {
                            s.snapIn = -1f;
                            var st = s;
                            st.lane = Lane(st.a, st.b, 13f, 0.72f, 22f, Bright);
                            st.lane.onFire = _ =>
                            {
                                if (dying || st.goneT >= 0f) return;
                                st.lane = null;
                                // it goes toward her
                                Vec2 near = Closest(pos, st.a, st.b);
                                ShedKnots(st.a, st.b, 64f, false);
                                EndStrand(st, 2, near);
                                g.Sfx("swing", 2f, -7f);
                                Shake(1.6f);
                            };
                        }
                    }
                    else if (s.lane != null) any = true;
                }
                if (!any)
                {
                    // nothing left to pull: she has nothing left either
                    Go("spent", 2.5f);
                    if (spr != null) spr.Play("spent", true);
                    map.bullets.Text(pos + new Vec2(0, -TextHeight), "Spent: hit her now!", Gold);
                }
            }
        }

        // ------------------------------------------------------------ the end

        protected override void OnDying()
        {
            ReleaseTether();
            pending.Clear();
            echoes.Clear();
            aloft = false;
            air = 0f;
            // every thread in the cave falls at once
            foreach (var s in strands)
                if (s.goneT < 0f)
                {
                    s.goneT = 0f;
                    s.goneHow = 3;
                    s.lane = null;
                }
            foreach (var c in cocoons)
                if (!c.removed) c.GoSlack();
        }

        protected override void DyingTick(float dt)
        {
            fallT += dt;
            for (int i = strands.Count - 1; i >= 0; i--)
            {
                strands[i].goneT += dt;
                if (strands[i].goneT > 1.3f) strands.RemoveAt(i);
            }
        }

        public override void OnDefeated()
        {
            string pid = spr != null && spr.flip && g.Art.HasProp("tessel_remains_l") ? "tessel_remains_l" : "tessel_remains";
            if (g.Art.HasProp(pid)) map.AddPropAt("remains", pos, new PropData { pid = pid });
            // thread lying where it fell
            var box = ArenaBox;
            for (int i = 0; i < 6; i++)
                Decor("tessel_spool", new Vec2(g.Rnd.Range(box.x + 30f, box.Right - 30f), g.Rnd.Range(box.y + 40f, box.Bottom - 20f)), i % 2 == 0, true);
        }

        // ------------------------------------------------------------ drawing

        public override Vec2 CameraLean(Player pl)
        {
            if (aloft) return Vec2.Zero;
            return base.CameraLean(pl);
        }

        void GroundShadow(Frame f, Vec2 p)
        {
            if (g.Art.HasProp("tessel_shadow")) f.world.Prop("tessel_shadow", p.x - (spr != null && spr.flip ? -6f : 6f), p.y - 3f);
            else DrawShadow(f, 40f, 2f);
        }

        void DrawStrand(RenderList r, Strand s)
        {
            Vec2 a = s.a, b = s.a + (s.b - s.a) * Mth.Clamp(s.grow, 0f, 1f);
            float alpha = 1f;
            float sag = 0f;
            if (s.goneT >= 0f)
            {
                if (s.goneHow == 3)
                {
                    // slack: it lies down and fades
                    alpha = Mth.Clamp(1f - s.goneT / 1.3f, 0f, 1f);
                    sag = Math.Min(1f, s.goneT * 3f);
                }
                else
                {
                    float k = Mth.Clamp(s.goneT / 0.45f, 0f, 1f);
                    if (s.goneHow == 0) alpha = 1f - k;
                    else
                    {
                        // cut or pulled: each part whips back to where it is still tied
                        float q = k * k;
                        Vec2 c = s.cutAt;
                        if (s.goneHow == 2)
                        {
                            // pulled in toward her
                            Vec2 pa = a + (c - a) * q, pb = b + (c - b) * q;
                            Line(r, pa, c, 1f, 0f, false);
                            Line(r, c, pb, 1f, 0f, false);
                        }
                        else
                        {
                            Line(r, a, c + (a - c) * q, 1f - k * 0.5f, 0f, false);
                            Line(r, b, c + (b - c) * q, 1f - k * 0.5f, 0f, false);
                        }
                        return;
                    }
                }
            }
            else if (s.age > s.life - 2.5f && s.lane == null)
            {
                // fraying: it flickers before it goes
                alpha = (int)(clock * 9f) % 2 == 0 ? 0.85f : 0.45f;
            }
            bool hot = s.held && wary <= 0f && stunT <= 0f && active;
            Line(r, a, b, alpha, sag, hot || s.hum > 0f, hot);
        }

        void Line(RenderList r, Vec2 a, Vec2 b, float alpha, float sag, bool humming, bool hot = false)
        {
            if (a.DistanceSqTo(b) < 1f) return;
            Vec2 d = (b - a).Normalized();
            Vec2 side = d.Orthogonal();
            if (sag > 0f)
            {
                // fallen: drawn in pieces that have dropped out of true
                float len = a.DistanceTo(b);
                int n = Math.Max(2, (int)(len / 26f));
                Vec2 last = a;
                for (int i = 1; i <= n; i++)
                {
                    Vec2 p = a + d * (len * i / n) + side * (MathF.Sin(i * 2.3f + a.x) * 4f * sag) + new Vec2(0, 2f * sag);
                    r.Line(last, p, 1f, Crimson.WithA(alpha));
                    last = p;
                }
                return;
            }
            Vec2 j = humming ? side * MathF.Round(MathF.Sin(clock * 46f)) : Vec2.Zero;
            a = a.Round() + j;
            b = b.Round() + j;
            r.Line(a + new Vec2(0, 2f), b + new Vec2(0, 2f), 2f, Ink.WithA(0.34f * alpha));
            r.Line(a, b, 2f, (hot ? Bright : Crimson).WithA(alpha));
            r.Line(a - side * 0.5f, b - side * 0.5f, 1f, (hot ? Rgba.Hex("ffd0d6") : Bright).WithA((hot ? 0.95f : 0.55f) * alpha));
            // knots along it
            float length = a.DistanceTo(b);
            for (float t = 14f; t < length - 6f; t += 28f)
            {
                Vec2 p = (a + d * t).Round();
                r.Rect(p.x - 1, p.y - 1, 3, 3, (hot ? Rgba.Hex("fff0f0") : Rgba.Hex("f2a3ae")).WithA(alpha));
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            // the cave is dim while her web hangs in it
            map.weather = new Rgba(0.84f, 0.86f, 0.98f).Lerp(Rgba.White, Mth.Clamp(fallT / 1.4f, 0f, 1f));

            // ---- on the floor: threads, her shadow, the line of a throw
            r.layer = Layers.Decal;
            r.key = 2;
            foreach (var s in strands) DrawStrand(r, s);
            foreach (var e in echoes)
            {
                // the bead gathering where the thread was touched
                float k = 1f - Mth.Clamp(e.t / EchoTime, 0f, 1f);
                Vec2 q = e.at.Round();
                float half = 1f + MathF.Round(2f * k);
                r.Rect(q.x - half - 1f, q.y - half - 1f, half * 2f + 3f, half * 2f + 3f, Ink.WithA(0.7f));
                r.Rect(q.x - half, q.y - half, half * 2f + 1f, half * 2f + 1f, (int)(clock * 14f) % 2 == 0 ? Rgba.Hex("fff0f0") : KnotPink);
            }
            if (active && aloft && air > 0f)
            {
                // the higher she is the smaller and fainter her shadow
                float k = 1f - Mth.Clamp(air / SkyHigh, 0f, 1f);
                float rad = Mth.Lerp(12f, 34f, k);
                if (state == "aloft") rad = 12f + 5f * Mth.Clamp(1f - aloftT / 3.3f, 0f, 1f);
                r.Disc(p.x, p.y, rad, rad * 0.5f, Ink.WithA(Mth.Lerp(0.30f, 0.55f, k)));
            }
            if (state == "aim")
            {
                Vec2 from = Mouth + new Vec2(0, 10f);
                bool locked = stateT <= 0.24f;
                // dashes while she is still choosing, one unbroken line once the throw is set
                for (int i = 0; i < 16; i++)
                {
                    Vec2 m = (from + aimDir * (10f + i * 15f)).Round();
                    Vec2 n = (from + aimDir * (10f + i * 15f + (locked ? 15f : 8f))).Round();
                    float fade = 1f - i * 0.04f;
                    r.Line(m + new Vec2(0, 1f), n + new Vec2(0, 1f), 2f, Ink.WithA(0.4f * fade));
                    r.Line(m, n, 2f, (locked ? Rgba.Hex("fff0f0") : Bright).WithA(0.95f * fade));
                }
            }
            foreach (var pf in puffs)
            {
                int fr = Math.Min(3, (int)(pf.t / 0.1f));
                r.Prop("tessel_dust", MathF.Round(pf.pos.x), MathF.Round(pf.pos.y), fr);
            }

            // ---- herself
            r.layer = Layers.Sorted;
            r.key = pos.y;
            bool seen = active || dying || state == "stunned";
            if (seen && air < SkyHigh - 4f)
            {
                if (!aloft) GroundShadow(f, p);
                if (air > 0f)
                {
                    // the line she hangs by
                    Vec2 top = p + new Vec2(spr != null && spr.flip ? -9f : 9f, -air - 60f);
                    r.Line(top, top + new Vec2(0, -360f), 1f, Crimson);
                }
                DrawSprite(f, 0f, -MathF.Round(air));
                // the light behind the face goes out with her
                if (!aloft && !dying) f.Light(p + new Vec2(spr != null && spr.flip ? -36f : 36f, -30f), Frayed ? Teal : Silk, Frayed ? 26f : 18f, Frayed ? 0.5f : 0.22f);
            }
            if (state == "cast" || (state == "unravel" && !snapsSet))
            {
                // thread going up off the shuttle
                Vec2 tip = p + new Vec2(spr != null && spr.flip ? 12f : -12f, -78f);
                r.Line(tip, tip + new Vec2(0, -300f), 1f, Bright.WithA(0.8f));
            }

            // ---- needles on their way down, and needles standing in the floor
            foreach (var z in pending)
            {
                if (z.fired || z.done || z == fang || z.shape != ZoneShape.Circle) continue;
                float left = z.warn - z.age;
                if (left > 0.13f) continue;
                Vec2 q = z.pos.Round();
                float up = 30f + left / 0.13f * 230f;
                r.key = q.y + 1f;
                r.Line(new Vec2(q.x, q.y - up - 62f), new Vec2(q.x, q.y - up), 3f, Silk);
                r.Line(new Vec2(q.x, q.y - up - 62f), new Vec2(q.x, q.y - up - 420f), 1f, Crimson);
            }
            foreach (var n in needles)
            {
                r.key = n.pos.y + 1f;
                int fr = n.t < 0.07f ? 0 : n.t < 0.36f ? 1 : n.t < 0.5f ? 2 : 3;
                Vec2 q = n.pos.Round();
                r.Prop("tessel_needle", q.x, q.y, fr);
                float topOff = fr <= 1 ? 59f : 62f;
                r.Line(new Vec2(q.x, q.y - topOff), new Vec2(q.x, q.y - topOff - 260f), 1f, Crimson);
            }

            // ---- the tether, and silk round the player's ankles
            var pl = map.player;
            if (pl != null && !pl.dead)
            {
                if (state == "throw")
                {
                    r.key = Math.Max(pos.y, hook.y) + 2f;
                    r.Line(Mouth, hook + new Vec2(0, -8f), 1f, Bright);
                    r.Rect(MathF.Round(hook.x) - 1, MathF.Round(hook.y) - 10, 3, 3, Silk);
                }
                else if (tethered)
                {
                    r.key = Math.Max(pos.y, pl.pos.y) + 2f;
                    Vec2 a = Mouth, b = pl.pos + new Vec2(0, -12f);
                    Vec2 jit = (b - a).Normalized().Orthogonal() * MathF.Round(MathF.Sin(clock * 40f));
                    r.Line(a + new Vec2(0, 1f), b + new Vec2(0, 1f), 2f, Deep.WithA(0.8f));
                    r.Line(a + jit * 0.5f, b, 1f, Bright);
                    // and the turns of it round them
                    r.Rect(MathF.Round(b.x) - 5, MathF.Round(b.y) - 1, 10, 1, Bright);
                    r.Rect(MathF.Round(b.x) - 4, MathF.Round(b.y) + 2, 9, 1, Crimson);
                }
                else if (state == "recoil" && spr != null && spr.name == "reel")
                {
                    // the miss coming back
                    float k = Mth.Clamp(stateT / 1.0f, 0f, 1f);
                    r.key = pos.y + 2f;
                    Vec2 end = Mouth + (hook - Mouth) * k + new Vec2(0, 8f * (1f - k));
                    r.Line(Mouth, end, 1f, Crimson);
                }
                if (snagT > 0f && pl.rollT <= 0f)
                {
                    r.key = pl.pos.y + 0.5f;
                    r.Prop("tessel_snag", MathF.Round(pl.pos.x), MathF.Round(pl.pos.y), (int)(clock * 8f) % 2);
                }
            }
            r.key = pos.y;
            if (!aloft) DrawStun(f);
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }

    /// The part of a thread a blade can find: it sits at the point of the
    /// thread nearest the player, takes nothing from shots (it has no body)
    /// and tells the queen when a melee swing goes through it.
    public sealed class TesselThread : Entity
    {
        readonly TesselBoss boss;
        public Vec2 a, b;
        public bool live, follow;
        bool cut;

        public TesselThread(TesselBoss boss)
        {
            this.boss = boss;
            steps = true;
            hitRadius = 3f;
        }

        public override void Start()
        {
            hittable = live;
        }

        public override void Step(float dt)
        {
            if (boss == null || boss.removed || boss.dying)
            {
                hittable = false;
                Remove();
                return;
            }
            var pl = map.player;
            if (pl == null) return;
            Vec2 d = b - a;
            float len2 = d.LengthSq();
            float t = len2 <= 0.0001f ? 0f : Mth.Clamp((pl.pos - a).Dot(d) / len2, 0f, 1f);
            // (melee measures from four pixels above each ground point, on both sides, so the ground points compare directly)
            pos = a + d * t;
            hittable = live && !cut;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (!info.melee || cut || !live || removed) return;
            cut = true;
            hittable = false;
            // what the cut does to the world waits for the end of the step
            map.Defer(() => { if (!boss.removed) boss.ThreadCut(this); });
        }
    }

    /// A cocoon on its distaff. It hangs until the queen has need of it,
    /// ripens where everyone can see, and lets out a spiderling unless it is
    /// broken first. It is spun again after a while. When she is dead it
    /// hangs slack.
    public sealed class TesselCocoon : Entity
    {
        readonly TesselBoss boss;
        public int index;
        public int state;               // 0 hanging, 1 ripe, 2 torn open, 3 slack
        public bool flip;
        float hp, maxHp, ripeT, respinT, shake, clock;

        public TesselCocoon(TesselBoss boss)
        {
            this.boss = boss;
            steps = true;
            hittable = true;
            isEnemy = true;
            hitRadius = 9f;
        }

        public override float DrawExtent => 72f;

        public override void Start()
        {
            var fl = map as Floor;
            maxHp = 16f * (fl != null ? fl.Diff.enemyHp : 1f);
            hp = maxHp;
            body = Collider.Circle(pos.x + (flip ? -10f : 10f), pos.y - 5f, 7f, Collider.Enemy, this);
            map.physics.AddStatic(body);
        }

        public void Ripen(float seconds)
        {
            if (state != 0) return;
            state = 1;
            ripeT = seconds;
            map.bullets.Text(pos + new Vec2(flip ? -10f : 10f, -52f), "Hatching!", Rgba.Hex("e8e4da"));
            g.Sfx("spit", 0.7f, -8f);
        }

        public void GoSlack()
        {
            state = 3;
            hittable = false;
            if (body != null) body.enabled = false;
        }

        void Tear()
        {
            state = 2;
            hittable = false;
            if (body != null) body.enabled = false;
            respinT = boss.phase >= 3 ? 12f : 17f;
        }

        public override void Step(float dt)
        {
            clock += dt;
            shake = Math.Max(0f, shake - dt);
            if (state == 3) return;
            if (boss == null || boss.removed || boss.dying)
            {
                GoSlack();
                return;
            }
            if (!boss.active) return;
            if (state == 1)
            {
                ripeT -= dt;
                if (ripeT <= 0f)
                {
                    Tear();
                    boss.Hatch(this);
                }
            }
            else if (state == 2)
            {
                respinT -= dt;
                if (respinT <= 0f)
                {
                    // spun again
                    state = 0;
                    hp = maxHp;
                    hittable = true;
                    if (body != null) body.enabled = true;
                    map.bullets.SparkAt(pos + new Vec2(flip ? -10f : 10f, -22f), Rgba.Hex("e8e4da"), 8);
                }
            }
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (state > 1 || removed) return;
            if (boss == null || boss.removed || boss.dying) return;
            hp -= amount;
            shake = 0.15f;
            if (!info.dot)
            {
                map.bullets.SparkAt(pos + new Vec2(flip ? -10f : 10f, -22f), Rgba.Hex("e8e4da"), 4);
                g.Sfx("hit", 1.4f, -8f);
            }
            if (hp > 0f) return;
            Tear();
            g.Sfx("break", 1.5f, -5f);
            // what was in it is settled after the step
            map.Defer(() => { if (!boss.removed && !boss.dying) boss.CocoonBroken(this); });
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            int fr;
            float jx = 0f;
            if (state == 0) fr = (int)(clock * 0.9f + index * 0.37f) % 2;
            else if (state == 1)
            {
                fr = 2 + (int)(clock * 7f) % 2;
                jx = MathF.Round(MathF.Sin(clock * 38f));
            }
            else fr = state == 2 ? 4 : 5;
            if (shake > 0f) jx = MathF.Round(MathF.Sin(shake * 80f) * 1.5f);
            r.Prop("tessel_cocoon", pos.x + jx, pos.y, fr, flip, Rgba.White);
            if (state == 1) f.Light(pos + new Vec2(flip ? -10f : 10f, -22f), Rgba.Hex("4fc7b4"), 26f, 0.45f);
            if (state <= 1 && hp < maxHp)
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                r.Bar(new RectF(pos.x + (flip ? -19f : 1f), pos.y - 52f, 18, 4), hp / maxHp, "fill_hp", "bar_thin");
                r.layer = Layers.Sorted;
                r.key = pos.y;
            }
        }
    }
}
