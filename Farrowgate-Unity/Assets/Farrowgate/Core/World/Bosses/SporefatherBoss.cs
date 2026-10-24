// The Sporefather, Breathe Deep: a mushroom the size of a barn that has
// learned to walk a little, in a dim cavern where puffballs grow and three
// patches of lantern moss creep about the floor.
//
// The idea: the air. What he sheds hangs over the ground as clouds that
// poison, drift on the draught and thicken. Puffballs burst into a cloud when
// they are shot or stepped near, so they can be set off early, small, and from
// a distance; left to ripen they burst big, and later they hatch. Lantern moss
// is clean air: a cloud that drifts into its light thins to nothing, and
// nothing he drops lands on it. The moss moves, so the safe ground moves.
//
// His rhythm: a few attacks, then he lumbers toward you with his gills
// pulsing, plants himself and breathes deep. Every cloud in the cavern goes
// into him, and comes back out as a bloom: the cap blown inside out and a rain
// of spore clumps (marked circles), the more the more he breathed in. After a
// bloom he is spent, cap hanging open, gills bare: hits do 1.6x.
//
// The opening: clean air is the one thing he cannot breathe. If lit lantern
// moss is within reach of him when he breathes in, he chokes on it: stunned,
// no bloom. So stand on the moss when he comes to breathe. It costs you the
// patch, which goes dark for a while, and it makes him wary: the breath after
// a choke he takes where he stands instead of coming over.
//
// Phase 1 "Shedding": drifting clouds, puffballs thrown out to grow, a slam
//                     with a bracket arm, small blooms.
// Phase 2 "Fruiting": at 62% ripe puffballs hatch sporelings (never more than
//                     five; each bursts into a cloud when it dies), and the
//                     mycelium between the puffballs carries his pulse: every
//                     thread is a marked lane. Fewer puffballs, fewer lanes.
// Phase 3 "Bloom":    at 30% the cap splits and never quite closes. It
//                     drizzles all the time, the blooms are heavy, and between
//                     breaths the whole floor fills with haze that hurts
//                     everywhere but on lit moss.
//
// Built on BossBase like every other boss. The lantern moss is a helper
// entity at the bottom of this file: it outlives him.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class SporefatherBoss : BossBase
    {
        public const string LingId = "sporeling";
        public const float MossR = 36f;                 // how far a patch of moss keeps the air clean
        const int MaxClouds = 14, MaxLings = 5, MaxDents = 5, MaxHusks = 8, MaxFx = 28, MaxRain = 40;
        const float SlamR = 44f, SlamReach = 104f, RainR = 17f;
        const float BreathReach = 98f;                  // how near you have to be for it to be your air he is breathing
        const float HazeBites = 0.45f;                  // how thick the haze has to be before it hurts

        static readonly Rgba Spore = Rgba.Hex("9fe06a"), Haze = Rgba.Hex("86b65c"), Lantern = Rgba.Hex("f2c860"), Gold = Rgba.Hex("f7d16d");
        static readonly Rgba Pale = Rgba.Hex("d6c9aa"), Teal = Rgba.Hex("4fc7b4"), Thread = Rgba.Hex("cfc7a4");
        static readonly Rgba Cavern = new Rgba(0.80f, 0.83f, 0.94f), Thick = new Rgba(0.72f, 0.94f, 0.68f);

        sealed class Puff
        {
            public Obstacle ob;
            public float age, swell = -1f, hatch = -1f;
            public int stage;
            public bool gone;
        }

        sealed class Cloud
        {
            public Zone z;
            public Vec2 vel;
            public float maxR, seed;
            public bool drifts;
        }

        struct Pod { public Vec2 from, to; public float t, dur; }
        struct Fx { public Vec2 pos; public float t; }
        struct Mark { public Vec2 pos; public float t; public bool flip; }
        struct Edge { public Vec2 a, b; }

        readonly List<Puff> puffs = new List<Puff>();
        readonly List<Cloud> clouds = new List<Cloud>();
        readonly List<Pod> pods = new List<Pod>();
        readonly List<Fx> fxs = new List<Fx>();
        readonly List<Mark> dents = new List<Mark>(), husks = new List<Mark>(), sprouts = new List<Mark>();
        readonly List<Enemy> lings = new List<Enemy>();
        readonly List<Zone> rain = new List<Zone>(), lanes = new List<Zone>();
        readonly List<Edge> web = new List<Edge>();
        public readonly List<SporeMoss> moss = new List<SporeMoss>();
        Zone slamZone, ring;
        Vec2 slamAt, home;
        int breaths, turn, roundsLeft = 3, inhaled, rainLeft, rainN, shedLeft, pulsesLeft, sowLeft, hatching, shedN;
        float shedAng, rainT, shedT, sowT, hatchCd = 3f, webT, drizzleT, haze, hazeTextT, flinchT, sinceHit = 9f, glow, breathAge, pulseT, dim, wakeT;
        bool toldBreath, explainChoke, toldChoke, toldHaze, toldHatch, toldMoss, threw, swung, roared, fruitDue, wary;
        float eruptT = 9f, spitT;

        public SporefatherBoss()
        {
            bodyY = 12f;
            bodyR = 20f;
        }

        protected override float TextHeight => 112f;
        protected override string BrokenText => "BROKEN: he sags, wide open!";
        bool GillsBare => state == "open" || state == "bloom" || state == "spent";
        int PuffCap => phase == 1 ? 4 : phase == 2 ? 6 : 7;
        int RoundsPerBloom => 3;
        float WalkSpeed => def.speed * (phase == 3 ? 1.2f : 1f);

        // ------------------------------------------------------------ the cavern

        protected override void OnStart()
        {
            // he sleeps a little way up the cavern from the way in, with room all round him
            var box = ArenaBox;
            Teleport(new Vec2(MathF.Round(box.Center.x), MathF.Round(box.y + 176f)));
            home = pos;
            if (spr != null) spr.Play("sleep");
        }

        /// A dim cavern: a floor of damp loam, dripstone and stands of ordinary
        /// mushrooms round the edges, a ring of small caps about the place where
        /// he sleeps, a few puffballs, and three patches of lantern moss.
        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            Vec2 c = box.Center;
            if (g.Art.tiles.ContainsKey("sporefather_floor_0"))
            {
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        int v = Mth.CellHash(x, y, 14) % 40;
                        map.SetOver(x, y, "sporefather_floor_" + (v < 14 ? 0 : v < 26 ? 1 : v < 33 ? 2 : v < 36 ? 3 : v < 39 ? 4 : 5));
                    }
            }

            // dripstone in the corners and along the back, where nobody needs to walk
            Stone(new Vec2(box.x + 22, box.y + 26), 0);
            Stone(new Vec2(box.x + 50, box.y + 18), 2);
            Stone(new Vec2(box.Right - 24, box.y + 30), 0);
            Stone(new Vec2(box.Right - 58, box.y + 16), 1);
            Stone(new Vec2(box.x + 20, box.Bottom - 22), 1);
            Stone(new Vec2(box.Right - 22, box.Bottom - 30), 2);
            Stone(new Vec2(c.x - 150, box.y + 14), 1);
            Stone(new Vec2(c.x + 168, box.y + 20), 0);

            // a boulder and a rotten log to either side: something to put between you and a sporeling
            Solid("sporefather_boulder", c + new Vec2(-236, 34), 24f, 10f, -4f, true);
            Solid("sporefather_log", c + new Vec2(232, 96), 42f, 8f, -5f, false);

            // ordinary cavern mushrooms, standing well back
            Vec2[] stands = { new Vec2(box.x + 86, box.y + 22), new Vec2(box.Right - 104, box.y + 26), new Vec2(box.x + 14, c.y - 40), new Vec2(box.Right - 14, c.y + 20),
                              new Vec2(c.x - 60, box.y + 12), new Vec2(c.x + 84, box.y + 14), new Vec2(box.x + 60, box.Bottom - 8), new Vec2(box.Right - 90, box.Bottom - 6) };
            for (int i = 0; i < stands.Length; i++)
                map.AddDecor(i % 3 == 1 ? "sporefather_shrooms_b" : "sporefather_shrooms_a", stands[i], i % 2 == 1);
            Vec2[] small = { new Vec2(-260, -120), new Vec2(250, -128), new Vec2(-276, 150), new Vec2(140, 172), new Vec2(-120, 174), new Vec2(276, -30), new Vec2(-282, -30), new Vec2(30, -168) };
            for (int i = 0; i < small.Length; i++)
                map.AddDecor("sporefather_shrooms_c", c + small[i], i % 2 == 0);

            // the ring he grew in
            for (int i = 0; i < 16; i++)
            {
                if (i == 3 || i == 4) continue;                 // it is open toward the way in
                float ang = Mth.Tau * i / 16f + 0.2f;
                map.AddDecor("sporefather_buttons", home + new Vec2(MathF.Cos(ang) * 78f, MathF.Sin(ang) * 48f + 4f) + floor.Jitter(3f), i % 2 == 0, true);
            }

            // mycelium showing through the loam
            Vec2[] mats = { new Vec2(-170, -60), new Vec2(120, 70), new Vec2(-40, 120), new Vec2(210, -90), new Vec2(-230, 110), new Vec2(40, -40), new Vec2(-110, 30), new Vec2(180, 150) };
            for (int i = 0; i < mats.Length; i++)
                map.AddDecor(i % 2 == 0 ? "sporefather_veins_a" : "sporefather_veins_b", c + mats[i], i % 3 == 0, true);
            map.AddDecor("bones", c + new Vec2(-196, 150), false, true);
            map.AddDecor("skull", c + new Vec2(214, -146), false, true);

            // lantern moss: one patch where anyone coming in will see it first
            Vec2[] at = { new Vec2(-36, 112), new Vec2(-176, -24), new Vec2(170, 10) };
            for (int i = 0; i < at.Length; i++)
            {
                var m = new SporeMoss { boss = this, index = i, pos = (c + at[i]).Round() };
                map.AddNow(m);
                moss.Add(m);
            }

            // puffballs that were here before anyone came
            foreach (var o in new[] { new Vec2(-128, 70), new Vec2(118, -76), new Vec2(84, 126) })
                AddPuff((c + o).Round(), 11f, true);
        }

        void Stone(Vec2 at, int kind)
        {
            var o = new Obstacle("sporefather_stalagmite") { frame = kind, r = kind == 1 ? 8f : 7f, footY = -2f, blocksShots = kind != 1, chip = Rgba.Hex("6c7186"), pos = at.Round() };
            map.AddNow(o);
        }

        void Solid(string prop, Vec2 at, float w, float h, float footY, bool blocksShots)
        {
            var o = new Obstacle(prop) { w = w, h = h, footY = footY, blocksShots = blocksShots, chip = Rgba.Hex("6c7186"), pos = at.Round() };
            map.AddNow(o);
        }

        // ------------------------------------------------------------ clean air

        /// Is this spot inside the light of a patch of moss that is lit?
        public bool Clean(Vec2 p, float margin = 3f)
        {
            foreach (var m in moss)
                if (m.Lit && p.DistanceSqTo(m.pos) <= (MossR - margin) * (MossR - margin)) return true;
            return false;
        }

        SporeMoss LitMossWithin(Vec2 p, float reach)
        {
            SporeMoss best = null;
            float bestD = reach;
            foreach (var m in moss)
            {
                if (!m.Lit) continue;
                float d = m.pos.DistanceTo(p);
                if (d <= bestD) { bestD = d; best = m; }
            }
            return best;
        }

        // ------------------------------------------------------------ puffballs

        static int StageAt(float age) => age < 2.5f ? 0 : age < 6f ? 1 : age < 10f ? 2 : 3;

        Puff AddPuff(Vec2 at, float age, bool now = false)
        {
            var p = new Puff { age = age, stage = StageAt(age) };
            var ob = new Obstacle("sporefather_puffball") { frame = p.stage, r = 5f, footY = -2f, hp = 1f, chip = Rgba.Hex("ebe2c6"), pos = at, group = "boss_add" };
            ob.onHit = (o, amount, info) => info.team != "enemy";       // his own spores do not set them off
            ob.onBreak = _ => Burst(p, true);
            p.ob = ob;
            if (now) map.AddNow(ob);
            else Spawn(ob, at);
            puffs.Add(p);
            return p;
        }

        /// A puffball goes off: a cloud the size of what was in it.
        void Burst(Puff p, bool shot)
        {
            if (p.gone) return;
            p.gone = true;
            if (p.ob != null && !p.ob.removed) p.ob.Remove();
            puffs.Remove(p);
            if (p.hatch >= 0f) hatching = Math.Max(0, hatching - 1);
            if (dying || removed) return;
            float r = p.stage == 0 ? 15f : p.stage == 1 ? 20f : p.stage == 2 ? 27f : 36f;
            float life = p.stage == 0 ? 2.5f : p.stage == 1 ? 3.5f : p.stage == 2 ? 5.5f : 7.5f;
            AddCloud(p.ob.pos, r * 0.7f, r, life, Vec2.Zero, 0.4f, true);
            AddFx(p.ob.pos + new Vec2(0, -4));
            AddHusk(p.ob.pos);
            g.Sfx("spit", 0.75f, -3f);
        }

        void AddHusk(Vec2 at)
        {
            if (husks.Count >= MaxHusks) husks.RemoveAt(0);
            husks.Add(new Mark { pos = at.Round() });
        }

        void AddFx(Vec2 at)
        {
            if (fxs.Count >= MaxFx) fxs.RemoveAt(0);
            fxs.Add(new Fx { pos = at.Round() });
        }

        void StepPuffs(float dt, Player pl)
        {
            float grow = phase == 3 ? 1.5f : 1f;
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                if (p.ob == null || p.ob.removed)
                {
                    // shot this very tick: its own callback will make the cloud
                    if (p.gone) puffs.RemoveAt(i);
                    continue;
                }
                p.age += dt * grow;
                p.stage = StageAt(p.age);
                // anything coming near sets it off: you, or him
                if (p.swell < 0f && pl != null && !pl.dead && pl.pos.DistanceTo(p.ob.pos) < 19f) p.swell = 0.35f;
                if (state == "rest" || state == "lumber")
                {
                    if (pos.DistanceTo(p.ob.pos) < bodyR + 12f) { Burst(p, false); continue; }
                }
                if (p.swell >= 0f)
                {
                    p.swell -= dt;
                    if (p.swell <= 0f) { Burst(p, false); continue; }
                }
                if (p.hatch >= 0f)
                {
                    p.hatch += dt;
                    if (p.hatch >= 1.5f)
                    {
                        // something walks out of it
                        hatching = Math.Max(0, hatching - 1);
                        p.gone = true;
                        Vec2 at = p.ob.pos;
                        p.ob.Remove();
                        puffs.RemoveAt(i);
                        lings.Add(Summon(LingId, at));
                        AddHusk(at);
                        AddFx(at + new Vec2(0, -4));
                        g.Sfx("spit", 1.3f, -5f);
                        continue;
                    }
                }
                int fr = p.stage;
                if (p.hatch >= 0f) fr = p.hatch < 0.8f ? 4 : 5;
                else if (p.swell >= 0f && p.stage >= 3) fr = 4;
                else if (p.stage >= 3 && (int)(clock * 2f + p.ob.id) % 4 == 0) fr = 4;
                p.ob.frame = fr;
            }
            // the ripe ones hatch, one at a time
            if (phase >= 2)
            {
                hatchCd -= dt;
                if (hatchCd <= 0f)
                {
                    hatchCd = phase == 3 ? 5.2f : 4.6f;        // the last phase has its own weather: they do not come faster as well
                    if (lings.Count + hatching < MaxLings)
                    {
                        Puff oldest = null;
                        foreach (var p in puffs)
                            if (p.stage >= 3 && p.hatch < 0f && p.swell < 0f && (oldest == null || p.age > oldest.age)) oldest = p;
                        if (oldest != null)
                        {
                            oldest.hatch = 0f;
                            hatching++;
                            if (!toldHatch)
                            {
                                toldHatch = true;
                                map.bullets.Text(oldest.ob.pos + new Vec2(0, -26), "HATCHING: burst it first!", Gold);
                            }
                        }
                    }
                }
            }
        }

        /// Sporelings are ordinary enemies. One that has been killed goes up in its own dust.
        void StepLings()
        {
            for (int i = lings.Count - 1; i >= 0; i--)
            {
                var e = lings[i];
                if (e == null) { lings.RemoveAt(i); continue; }
                if (!e.removed) continue;
                lings.RemoveAt(i);
                if (e.hp <= 0f && !dying)
                {
                    AddCloud(e.pos, 14f, 21f, 4.2f, Vec2.Zero, 0.35f, false);
                    AddFx(e.pos + new Vec2(0, -6));
                }
            }
        }

        // ------------------------------------------------------------ clouds

        Cloud AddCloud(Vec2 at, float r0, float maxR, float life, Vec2 vel, float warn, bool drifts)
        {
            // never more than a cavern can hold: the oldest thins out to make room
            if (clouds.Count >= MaxClouds)
            {
                clouds[0].z.done = true;
                clouds.RemoveAt(0);
            }
            var z = Pool(at, r0, life, 8f, Haze, 1f, warn);
            z.grow = (maxR - r0) / Math.Max(1f, life * 0.5f);
            var c = new Cloud { z = z, vel = vel, maxR = maxR, seed = g.Rnd.Float() * 40f, drifts = drifts };
            clouds.Add(c);
            return c;
        }

        void StepClouds(float dt)
        {
            var box = ArenaBox;
            bool breathing = state == "breath" && stunT <= 0f;
            Vec2 draught = Vec2.FromAngle(clock * 0.13f + 1.1f) * 8f;
            Vec2 mouth = pos + new Vec2(0, -6);
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                var c = clouds[i];
                var z = c.z;
                if (z.done) { clouds.RemoveAt(i); continue; }
                if (z.radius > c.maxR) { z.radius = c.maxR; z.grow = 0f; }
                if (breathing)
                {
                    // everything in the air goes into him
                    Vec2 to = mouth - z.pos;
                    float d = to.Length();
                    z.grow = 0f;
                    z.pos += to / Math.Max(1f, d) * Math.Min(d, (70f + breathAge * 150f) * dt);
                    z.radius = Math.Max(4f, z.radius - 9f * dt);
                    if (d < 26f)
                    {
                        z.done = true;
                        clouds.RemoveAt(i);
                        inhaled++;
                        continue;
                    }
                }
                else if (z.fired)
                {
                    Vec2 v = c.vel + (c.drifts ? draught : Vec2.Zero);
                    z.pos += v * dt;
                    c.vel *= 1f - 0.08f * dt;
                }
                // clean air: a cloud cannot stand in the light of the moss
                foreach (var m in moss)
                {
                    if (!m.Lit) continue;
                    float d = z.pos.DistanceTo(m.pos);
                    float allowed = d - (MossR - 5f);
                    if (z.radius > allowed)
                    {
                        z.radius = Math.Max(allowed, z.radius - 40f * dt);
                        z.grow = 0f;
                    }
                }
                if (z.radius < 7f || !box.Grow(14f).Contains(z.pos))
                {
                    z.done = true;
                    clouds.RemoveAt(i);
                }
            }
        }

        // ------------------------------------------------------------ the web

        /// The threads between him and his puffballs: the shortest net that joins them all.
        void BuildWeb()
        {
            web.Clear();
            var nodes = new List<Vec2> { pos };
            foreach (var p in puffs)
                if (p.ob != null && !p.ob.removed && p.stage >= 1) nodes.Add(p.ob.pos);
            int n = nodes.Count;
            if (n < 2) return;
            var inTree = new bool[n];
            var best = new float[n];
            var from = new int[n];
            for (int i = 0; i < n; i++) { best[i] = float.MaxValue; from[i] = -1; }
            best[0] = 0f;
            for (int k = 0; k < n; k++)
            {
                int u = -1;
                for (int i = 0; i < n; i++)
                    if (!inTree[i] && (u < 0 || best[i] < best[u])) u = i;
                if (u < 0) break;
                inTree[u] = true;
                if (from[u] >= 0) web.Add(new Edge { a = nodes[from[u]], b = nodes[u] });
                for (int v = 0; v < n; v++)
                {
                    if (inTree[v]) continue;
                    float d = nodes[u].DistanceTo(nodes[v]);
                    if (d < best[v]) { best[v] = d; from[v] = u; }
                }
            }
        }

        // ------------------------------------------------------------ the fight

        void Play(string anim, bool restart = false)
        {
            if (spr == null) return;
            if (phase == 3 && spr.Has(anim + "_b")) anim += "_b";
            spr.Play(anim, restart);
        }

        public override void Activate()
        {
            base.Activate();
            Play("wake", true);
            Go("wake", 2.5f);
            wakeT = 0f;
            roundsLeft = 1;                 // he shows what he is early: one shake of the cap, then the first breath
            turn = 2;
            Shake(3f);
            map.bullets.SparkAt(pos + new Vec2(0, -6), Pale, 24);
            g.Sfx("gate", 0.5f, -3f);
        }

        protected override void Tick(float dt)
        {
            // he wakes slowly: a shudder, then the cap comes up
            wakeT += dt;
            float rate = state == "wake" ? (wakeT < 0.4f ? 0f : 0.74f) : 1f;
            if (spr != null) spr.Step(dt, rate);
            var pl = map.player;
            flinchT = Math.Max(0f, flinchT - dt);
            sinceHit += dt;
            Animate();
            StepPuffs(dt, pl);
            StepLings();
            StepClouds(dt);
            for (int i = pods.Count - 1; i >= 0; i--)
            {
                var p = pods[i];
                p.t += dt;
                if (p.t >= p.dur)
                {
                    pods.RemoveAt(i);
                    Land(p.to);
                }
                else pods[i] = p;
            }
            for (int i = fxs.Count - 1; i >= 0; i--)
            {
                var e = fxs[i];
                e.t += dt;
                if (e.t >= 0.5f) fxs.RemoveAt(i);
                else fxs[i] = e;
            }
            for (int i = dents.Count - 1; i >= 0; i--)
            {
                var m = dents[i];
                m.t += dt;
                if (m.t >= 14f) dents.RemoveAt(i);
                else dents[i] = m;
            }
            for (int i = husks.Count - 1; i >= 0; i--)
            {
                var m = husks[i];
                m.t += dt;
                if (m.t >= 6f) husks.RemoveAt(i);
                else husks[i] = m;
            }
            for (int i = sprouts.Count - 1; i >= 0; i--)
            {
                var m = sprouts[i];
                m.t += dt;
                if (m.t >= 0.9f / Diff.bossHaste)
                {
                    sprouts.RemoveAt(i);
                    if (!dying && puffs.Count < PuffCap + 1 && !map.physics.Blocked(m.pos + new Vec2(0, -2), 6f, Collider.Solid))
                    {
                        AddPuff(m.pos, 6.5f);
                        AddFx(m.pos + new Vec2(0, -2));
                        map.bullets.SparkAt(m.pos, Pale, 6);
                    }
                }
                else sprouts[i] = m;
            }
            rain.RemoveAll(z => z.done || z.fired);
            lanes.RemoveAll(z => z.done);
            webT -= dt;
            if (webT <= 0f && phase >= 2)
            {
                webT = 0.3f;
                if (state != "pulse") BuildWeb();
            }
            pulseT = Math.Max(0f, pulseT - dt);
            eruptT += dt;
            if (!toldMoss && pl != null && !pl.dead && Clean(pl.pos, 8f))
            {
                toldMoss = true;
                map.bullets.Text(pl.pos + new Vec2(0, -50), "CLEAN AIR: nothing of his settles here", Lantern);
            }
            StepRing(pl);
            StepHaze(dt, pl);
            float want = GillsBare ? 0.55f : state == "lumber" ? 0.38f + 0.14f * MathF.Sin(clock * 14f) : state == "breath" ? 0.05f : state == "pulse" || state == "root" ? 0.45f : 0.20f;
            if (phase == 3) want += 0.10f;
            if (stunT > 0f) want = 0.04f;
            glow = Mth.Lerp(glow, want, Math.Min(1f, 6f * dt));
        }

        /// The ring a bloom sends out along the floor is his breath like the rest
        /// of it: it breaks on the light of the moss, and nobody standing in
        /// clean air is touched by it.
        void StepRing(Player pl)
        {
            if (ring == null) return;
            if (ring.done || dying) { ring = null; return; }
            ring.hitsPlayer = pl == null || !Clean(pl.pos);
            if (!ring.fired) return;
            foreach (var m in moss)
            {
                if (!m.Lit) continue;
                Vec2 d = m.pos - ring.pos;
                float dist = d.Length();
                if (dist < 1f || Math.Abs(dist - ring.radius) > MossR) continue;
                // where the ring is crossing the patch just now, it goes out in sparks
                Vec2 along = (d / dist).Orthogonal();
                float half = MathF.Sqrt(Math.Max(0f, MossR * MossR - (dist - ring.radius) * (dist - ring.radius)));
                if ((int)(clock * 30f) % 2 == 0)
                    map.bullets.SparkAt(ring.pos + d / dist * ring.radius + along * g.Rnd.Range(-half, half), Lantern, 1);
            }
        }

        /// The last phase: between breaths the whole cavern fills. It hurts
        /// everywhere but in the light of the moss.
        void StepHaze(float dt, Player pl)
        {
            if (phase < 3 || dying)
            {
                haze = Math.Max(0f, haze - dt);
                return;
            }
            if (state == "breath" && stunT <= 0f) haze = Math.Max(0f, haze - 0.75f * dt);
            else if (stunT > 0f) haze = Math.Max(0.2f, haze - 0.05f * dt);
            else haze = Math.Min(1f, haze + (state == "bloom" ? 0.13f : state == "spent" ? 0.04f : 0.075f) * dt);
            hazeTextT -= dt;
            if (pl == null || pl.dead || haze <= HazeBites || Clean(pl.pos)) return;
            pl.TakeDamage(Dmg(1.6f) * (haze - HazeBites) / (1f - HazeBites) * dt, new HitInfo { dot = true });
            if (hazeTextT <= 0f)
            {
                hazeTextT = toldHaze ? 9f : 5f;
                map.bullets.Text(pl.pos + new Vec2(0, -50), "THE AIR IS THICK: get to the lantern moss", Spore);
                toldHaze = true;
            }
        }

        void Animate()
        {
            if (spr == null || dying) return;
            string a;
            switch (state)
            {
                case "sleep": a = "sleep"; break;
                case "wake": a = "wake"; break;
                case "lumber": a = "lumber"; break;
                case "sow": a = "sow"; break;
                case "shed": a = "shed"; break;
                case "raise": a = swung ? "slam" : "raise"; break;
                case "slam": a = "slam"; break;
                case "root": case "pulse": case "fruit": a = "root"; break;
                case "breath": a = "breath"; break;
                case "open": a = "open"; break;
                case "bloom": a = "bloom"; break;
                case "spent": a = "spent"; break;
                case "close": a = "close"; break;
                case "stunned": a = "choke"; break;
                default: a = flinchT > 0f ? "hit" : walking ? "walk" : "idle"; break;
            }
            Play(a);
        }

        bool walking;

        protected override void Fight(float dt, Player pl)
        {
            stateT -= dt;
            Vec2 to = pl.pos - pos;
            float dist = to.Length();
            walking = false;
            // once he has started to fill, nothing staggers him until he has emptied
            breakable = !(state == "breath" || state == "open" || state == "bloom" || state == "wake");
            switch (state)
            {
                case "wake":
                    if (wakeT < 0.4f && (int)(wakeT * 20f) != (int)((wakeT - dt) * 20f)) map.bullets.SparkAt(pos + new Vec2(g.Rnd.Range(-44f, 44f), -4f), Pale, 2);
                    if (stateT <= 0.45f && !roared)
                    {
                        // up, and looking at you
                        roared = true;
                        g.Sfx("roar", 0.62f);
                        Shake(4f);
                        map.bullets.SparkAt(pos + new Vec2(0, -52), Spore, 26);
                    }
                    if (stateT <= 0f) Rest(0.2f);
                    break;
                case "rest":
                    Face(to);
                    // he walks a little: after whoever is here, never fast
                    if (dist > 100f && stateT > 0.15f)
                    {
                        walking = true;
                        Shuffle(to / dist * WalkSpeed * dt);
                    }
                    if (stateT <= 0f) Pick(pl, dist);
                    break;
                case "lumber":
                    // gills pulsing, coming to breathe: this is the walk to watch
                    Face(to);
                    if (dist > 62f) Shuffle(to / dist * WalkSpeed * 1.55f * dt);
                    if (stateT <= 0f || dist <= 62f) BeginBreath();
                    break;
                case "sow":
                    Sow(dt, pl);
                    break;
                case "shed":
                    Shed(dt, pl);
                    break;
                case "raise":
                    if (slamZone == null || slamZone.fired || slamZone.done) Slam(pl);
                    else if (!swung && slamZone.age >= slamZone.warn - 0.16f)
                    {
                        // the arm comes down beside him just before the floor answers under you
                        swung = true;
                        Play("slam", true);
                        g.Sfx("swing", 0.6f, -3f);
                    }
                    break;
                case "slam":
                    if (stateT <= 0f) Rest(1.1f);
                    break;
                case "root":
                    if (stateT <= 0f) Pulse();
                    break;
                case "fruit":
                    if (stateT <= 0f) Rest(0.3f);
                    break;
                case "pulse":
                    if (spitT > 0f)
                    {
                        spitT -= dt;
                        if (spitT <= 0f) Spit();
                    }
                    if (stateT <= 0f)
                    {
                        if (pulsesLeft > 0) Pulse();
                        else Rest(1.0f);
                    }
                    break;
                case "breath":
                    Breathe(dt, pl);
                    break;
                case "open":
                    if (stateT <= 0f) BeginBloom();
                    break;
                case "bloom":
                    Bloom(dt, pl);
                    break;
                case "spent":
                    if (stateT <= 0f)
                    {
                        Play("close", true);
                        Go("close", spr != null ? spr.Length("close") : 0.4f);
                    }
                    break;
                case "close":
                    if (stateT <= 0f) Rest(0.7f);
                    break;
                default:
                    if (stateT <= 0f) Rest(0.5f);
                    break;
            }
            if (phase == 3 && (state == "rest" || state == "lumber" || state == "sow" || state == "shed" || state == "raise" || state == "slam")) Drizzle(dt, pl);
            Animate();
        }

        /// One step of his walk, kept clear of the dripstone at the edges.
        void Shuffle(Vec2 motion)
        {
            Slide(motion);
            var b = ArenaBox;
            Vec2 kept = new Vec2(Mth.Clamp(pos.x, b.x + 58f, b.Right - 58f), Mth.Clamp(pos.y, b.y + 124f, b.Bottom - 30f));
            if (kept != pos) Teleport(kept);
        }

        void Rest(float seconds)
        {
            Go("rest", seconds + (phase == 3 ? 0.35f : 0.6f));
        }

        void Pick(Player pl, float dist)
        {
            if (fruitDue)
            {
                BeginFruit(pl);
                return;
            }
            if (roundsLeft <= 0)
            {
                // once he has choked he is wary: the next breath he takes where he stands, not over you
                if (wary)
                {
                    wary = false;
                    BeginBreath();
                    return;
                }
                Go("lumber", 1.7f);
                g.Sfx("roar", 0.7f, -6f);
                return;
            }
            roundsLeft--;
            int k = turn++ % 3;
            bool canSow = puffs.Count + pods.Count < PuffCap;
            bool canSlam = dist <= 172f;
            bool canPulse = phase >= 2 && web.Count >= 1;
            if (k == 0)
            {
                if (canSow) BeginSow(pl);
                else if (canSlam) BeginRaise(pl);
                else BeginShed(pl);
            }
            else if (k == 1)
            {
                if (canSlam) BeginRaise(pl);
                else if (canPulse) BeginRoot();
                else BeginShed(pl);
            }
            else
            {
                // the pulse and the shaking of the cap take turns
                if (canPulse && (turn / 3) % 2 == 1) BeginRoot();
                else BeginShed(pl);
            }
        }

        // ---- planting

        void BeginSow(Player pl)
        {
            Face(pl.pos - pos);
            Play("sow", true);
            sowLeft = Math.Min(phase == 1 ? 2 : 3, PuffCap - puffs.Count - pods.Count);
            sowT = Wait(0.42f);                 // the flick is on the fourth picture
            threw = false;
            Go("sow", Wait(0.42f) + 0.75f);
            g.Sfx("swing", 0.7f, -6f);
        }

        void Sow(float dt, Player pl)
        {
            sowT -= dt;
            if (!threw && sowT <= 0f)
            {
                threw = true;
                for (int i = 0; i < sowLeft; i++)
                {
                    if (!SowSpot(pl, out Vec2 at)) continue;
                    float dur = 0.85f + 0.12f * i;
                    pods.Add(new Pod { from = pos + new Vec2((spr != null && spr.flip ? -1f : 1f) * 18f, -84f), to = at, dur = dur });
                    // where it will come down
                    var z = map.zones.Blast(at, 11f, dur, Dmg(8f), Pale, "boss");
                }
                g.Sfx("spit", 0.6f, -2f);
            }
            if (stateT <= 0f) Rest(0.6f);
        }

        /// Somewhere to grow a puffball: open floor, not on the moss, not on top of another.
        bool SowSpot(Player pl, out Vec2 at)
        {
            at = pos;
            for (int i = 0; i < 12; i++)
            {
                Vec2 c = i % 2 == 0 ? pl.pos : pos;
                Vec2 p = ClampToArena(c + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(54f, 128f), 34f);
                if (p.DistanceTo(pos) < 56f || p.DistanceTo(pl.pos) < 40f) continue;
                if (LitMossWithin(p, MossR + 14f) != null) continue;
                if (map.physics.Blocked(p + new Vec2(0, -2), 9f, Collider.Solid)) continue;
                bool crowded = false;
                foreach (var q in puffs)
                    if (q.ob != null && q.ob.pos.DistanceTo(p) < 44f) crowded = true;
                foreach (var q in pods)
                    if (q.to.DistanceTo(p) < 44f) crowded = true;
                if (crowded) continue;
                at = p.Round();
                return true;
            }
            return false;
        }

        void Land(Vec2 at)
        {
            if (dying) return;
            AddFx(at + new Vec2(0, -2));
            if (puffs.Count >= PuffCap + 1 || map.physics.Blocked(at + new Vec2(0, -2), 6f, Collider.Solid)) return;
            var pl = map.player;
            if (pl != null && pl.pos.DistanceTo(at) < 9f) return;        // it came down on someone
            AddPuff(at, 0f);
        }

        /// The start of the second phase: he drives both hands into the floor and
        /// the cavern fruits. Puffballs come up all over it, already half grown.
        void BeginFruit(Player pl)
        {
            fruitDue = false;
            Play("root", true);
            Go("fruit", 1.5f);
            Shake(3f);
            g.Sfx("roar", 0.8f, -4f);
            Say("THE CAVERN FRUITS");
            var box = ArenaBox;
            int want = Math.Min(5, PuffCap - puffs.Count);
            // spread round him like the hours on a clock, wherever there is clear floor
            float a0 = g.Rnd.Float() * Mth.Tau;
            int made = 0;
            for (int i = 0; i < 12 && made < want; i++)
            {
                float ang = a0 + Mth.Tau * i / 6f + (i >= 6 ? 0.5f : 0f);
                Vec2 p = pos + new Vec2(MathF.Cos(ang) * 150f, MathF.Sin(ang) * 104f) * g.Rnd.Range(0.7f, 1.1f);
                p = ClampToArena(p, 36f).Round();
                if (p.DistanceTo(pos) < 60f || p.DistanceTo(pl.pos) < 46f) continue;
                if (LitMossWithin(p, MossR + 14f) != null || map.physics.Blocked(p + new Vec2(0, -2), 9f, Collider.Solid)) continue;
                bool crowded = false;
                foreach (var q in puffs)
                    if (q.ob != null && q.ob.pos.DistanceTo(p) < 50f) crowded = true;
                foreach (var q in sprouts)
                    if (q.pos.DistanceTo(p) < 50f) crowded = true;
                if (crowded) continue;
                sprouts.Add(new Mark { pos = p, t = -0.25f * made });
                // where the floor is about to split
                map.zones.Blast(p, 11f, 0.9f + 0.25f * made, Dmg(8f), Pale, "boss");
                made++;
            }
            roundsLeft = 1;
            turn = 2;                       // and then his pulse goes down the new threads
        }

        // ---- shedding

        void BeginShed(Player pl)
        {
            Face(pl.pos - pos);
            Play("shed", true);
            shedLeft = shedN = phase == 1 ? 3 : phase == 2 ? 4 : 5;
            shedT = Wait(0.45f);
            shedAng = g.Rnd.Float() * Mth.Tau;
            Go("shed", Wait(0.45f) + shedLeft * 0.16f + 0.9f);
            g.Sfx("roll", 0.5f, -5f);
        }

        /// He shakes the cap and it comes down round you in clumps: one where
        /// you are going, the rest about it. Where each lands a cloud is left,
        /// and the draught takes it from there.
        void Shed(float dt, Player pl)
        {
            shedT -= dt;
            if (shedLeft > 0 && shedT <= 0f)
            {
                int k = shedN - shedLeft;
                shedLeft--;
                shedT = 0.16f;
                Vec2 at = pl.pos + pl.velocity * (k == 0 ? 0.55f : 0.3f);
                if (k > 0) at += Vec2.FromAngle(shedAng + k * 2.4f) * g.Rnd.Range(30f, 46f);
                at = ClampToArena(at, 10f);
                if (LitMossWithin(at, MossR + 24f) == null && rain.Count < MaxRain)
                {
                    var z = Blast(at, 20f, 0.85f + 0.11f * k, 16f, Spore);
                    Vec2 spot = at;
                    z.onFire = _ =>
                    {
                        AddFx(spot + new Vec2(0, -2));
                        if (!dying) AddCloud(spot, 15f, 30f, 11f, Vec2.Zero, 0.01f, true);
                    };
                    rain.Add(z);
                }
                float side = k % 2 == 0 ? 1f : -1f;
                map.bullets.SparkAt(pos + new Vec2(side * 40f, -50f), Spore, 6);
                // and with the first shake a breath of loose spores comes off the brim: slow, weaving on the draught
                if (k == 0) Motes(pl);
                g.Sfx("spit", 0.5f, -8f);
            }
            if (stateT <= 0f) Rest(0.5f);
        }

        /// Loose spores on the air: a few slow motes drifting toward you, slower than a walk.
        void Motes(Player pl)
        {
            Vec2 to = pl.pos - pos;
            Vec2 dir = to.LengthSq() > 1f ? to.Normalized() : facing;
            int n = phase == 1 ? 5 : phase == 2 ? 6 : 7;
            float spread = Mth.DegToRad(phase == 1 ? 64f : 80f);
            for (int i = 0; i < n; i++)
            {
                Vec2 d = dir.Rotated(((float)i / (n - 1) - 0.5f) * spread);
                ShootEx(new Bullets.Shot
                {
                    pos = BodyCenter() + d * 30f, vel = d * (i % 2 == 0 ? 64f : 56f), dmg = 7f, left = 230f, color = Spore, radius = 2f,
                    wave = 5f, wavePhase = i * 1.7f,
                });
            }
        }

        // ---- the slam

        void BeginRaise(Player pl)
        {
            Vec2 to = pl.pos + pl.velocity * 0.25f - pos;
            float d = to.Length();
            Face(to);
            Vec2 dir = d > 0.01f ? to / d : facing;
            // he strikes the floor where he stands, and it comes up somewhere else: under you, if he can reach
            slamAt = ClampToArena(pos + dir * Math.Min(Math.Max(d, 48f), SlamReach), 12f);
            swung = false;
            Play("raise", true);
            slamZone = Blast(slamAt, SlamR, 1.0f, 34f);
            slamZone.knock = 60f;
            Go("raise", 3f);
            g.Sfx("roar", 1.3f, -7f);
        }

        void Slam(Player pl)
        {
            bool landed = slamZone != null && slamZone.fired;
            slamZone = null;
            if (!landed)
            {
                Rest(0.4f);
                return;
            }
            if (!swung) Play("slam", true);
            swung = false;
            eruptT = 0f;
            Go("slam", 0.75f);
            Shake(5f);
            g.Sfx("break", 0.55f);
            g.Sfx("hit", 0.5f, -2f);
            map.bullets.SparkAt(slamAt + new Vec2(0, -4), Pale, 18);
            if (dents.Count >= MaxDents) dents.RemoveAt(0);
            dents.Add(new Mark { pos = slamAt.Round(), flip = g.Rnd.Chance(0.5f) });
            // what the floor was holding comes up
            AddCloud(slamAt, 16f, 25f, 4.5f, Vec2.Zero, 0.3f, true);
            // and the brackets shake their spores loose: a slow ring of them, slower than a walk
            float off = g.Rnd.Float() * Mth.Tau;
            int n = phase == 1 ? 8 : 10;
            for (int i = 0; i < n; i++)
            {
                Vec2 d = Vec2.FromAngle(off + Mth.Tau * i / n);
                Shoot(slamAt + new Vec2(0, -2) + d * 24f, d, 68f, 7f, 96f, Spore, 2f);
            }
            for (int i = puffs.Count - 1; i >= 0; i--)
                if (i < puffs.Count && puffs[i].ob != null && puffs[i].ob.pos.DistanceTo(slamAt) < SlamR + 8f) Burst(puffs[i], false);
        }

        // ---- the pulse along the threads

        void BeginRoot()
        {
            Play("root", true);
            pulsesLeft = phase == 3 ? 2 : 1;
            Go("root", Wait(0.5f));
            g.Sfx("roar", 0.5f, -8f);
        }

        void Pulse()
        {
            if (pulsesLeft == (phase == 3 ? 2 : 1)) BuildWeb();
            pulsesLeft--;
            float warn = pulsesLeft > 0 || phase < 3 ? 1.0f : 0.8f;
            foreach (var e in web)
            {
                if (lanes.Count >= 12) break;
                lanes.Add(Lane(e.a + new Vec2(0, -2), e.b + new Vec2(0, -2), 13f, warn, 20f));
            }
            pulseT = Wait(warn) + 0.3f;
            spitT = Wait(warn);
            Go("pulse", Wait(warn) + (pulsesLeft > 0 ? 0.45f : 0.35f));
            g.Sfx("swing", 0.45f, -4f);
            if (web.Count == 0) pulsesLeft = 0;
        }

        /// When the pulse arrives, every puffball on the web coughs: a ring of spores from each.
        void Spit()
        {
            int n = 0;
            foreach (var p in puffs)
            {
                if (p.ob == null || p.ob.removed || p.stage < 1 || n >= 7) continue;
                n++;
                Vec2 c = p.ob.pos + new Vec2(0, -2);
                float off = g.Rnd.Float() * Mth.Tau;
                for (int i = 0; i < 10; i++)
                {
                    Vec2 d = Vec2.FromAngle(off + Mth.Tau * i / 10f);
                    Shoot(c + d * 9f, d, 84f, 7f, 150f, Spore, 2f);
                }
                AddFx(c + new Vec2(0, -4));
            }
            if (n > 0) g.Sfx("spit", 0.9f, -3f);
        }

        // ---- the breath, the bloom, and after

        void BeginBreath()
        {
            Play("breath", true);
            Go("breath", Wait(1.9f));
            breathAge = 0f;
            inhaled = 0;
            roundsLeft = RoundsPerBloom;
            g.Sfx("swing", 0.32f, -2f);
            breaths++;
            if (!toldBreath)
            {
                // said now, so that it is out of the way again by the time he is spent
                toldBreath = true;
                Say("HE BREATHES DEEP");
                g.Toast("The Sporefather breathes deep. Every cloud in the cavern goes into him and comes back down as rain. When it stops he is spent, and his gills are bare.");
            }
            else if (breaths == 3 && !toldChoke)
            {
                // nobody has shown him clean air yet: say what it is for
                g.Toast("Clean air is the one thing he cannot breathe. Stand in the light of the lantern moss when he comes to breathe you in.");
            }
        }

        void Breathe(float dt, Player pl)
        {
            float before = breathAge;
            breathAge += dt;
            if ((int)(before / 0.5f) != (int)(breathAge / 0.5f)) g.Sfx("swing", 0.34f + 0.05f * (int)(breathAge / 0.5f), -6f);
            // clean air is the one thing he cannot take in
            if (breathAge > 0.4f)
            {
                var m = CleanBreath(pl);
                if (m != null)
                {
                    Choke(m);
                    return;
                }
            }
            if (stateT <= 0f)
            {
                Play("open", true);
                Go("open", spr != null ? spr.Length("open") : 0.34f);
                g.Sfx("roar", 1.2f, -3f);
                Shake(3f);
            }
        }

        /// The moss whose air he is taking in, if any: the patch you are standing
        /// on when he has come to breathe over you, or one he is standing on himself.
        SporeMoss CleanBreath(Player pl)
        {
            if (pl != null && !pl.dead && pl.pos.DistanceTo(pos) <= BreathReach)
            {
                var m = LitMossWithin(pl.pos, MossR);
                if (m != null) return m;
            }
            return LitMossWithin(pos, 42f);
        }

        void Choke(SporeMoss m)
        {
            m.Snuff(18f);
            wary = true;
            map.bullets.SparkAt(pos + new Vec2(0, -40), Lantern, 26);
            map.bullets.SparkAt(m.pos, Lantern, 12);
            map.bullets.ArcBetween(m.pos + new Vec2(0, 6), pos + new Vec2(0, -30), Lantern);
            Shake(4f);
            brk = 0f;                       // one opening at a time
            haze = Math.Min(haze, 0.25f);
            Stun(3.4f, "CLEAN AIR: he is choking, hit him now!");
            if (!toldChoke)
            {
                toldChoke = true;
                explainChoke = true;        // once he is up again: for now the words over his head are enough
            }
        }

        void BeginBloom()
        {
            Play("bloom", true);
            int n = phase == 1 ? 9 + 2 * inhaled : phase == 2 ? 12 + 2 * inhaled : 18 + 3 * inhaled;
            rainN = Math.Min(n, phase == 1 ? 15 : phase == 2 ? 20 : 34);
            rainLeft = rainN;
            rainT = 0.1f;
            float d = phase == 1 ? 2.6f : phase == 2 ? 3.3f : 4.4f;
            Go("bloom", d);
            map.bullets.SparkAt(pos + new Vec2(0, -96), Spore, 30);
            // the cap blows inside out, and the breath he took goes out along the floor in one ring
            ring = Wave(pos + new Vec2(0, -4), 26f, 118f, 1.4f, 13f, Spore);
        }

        void Bloom(float dt, Player pl)
        {
            rainT -= dt;
            float every = Math.Max(0.07f, (stateT > 0f ? (stateT - 0.5f) : 0f) / Math.Max(1, rainLeft));
            int guard = 0;
            while (rainLeft > 0 && rainT <= 0f && guard++ < 4)
            {
                rainLeft--;
                rainT += every;
                Rain(pl, rainLeft % 2 == 0, rainLeft % 3 == 0 && phase < 3);
            }
            if ((int)(clock * 6f) != (int)((clock - dt) * 6f)) map.bullets.SparkAt(pos + new Vec2(g.Rnd.Range(-30f, 30f), -100f), Spore, 3);
            if (stateT <= 0f)
            {
                Play("spent", true);
                Go("spent", phase == 1 ? 3.2f : phase == 2 ? 3.6f : 4f);
                brk = Math.Min(brk, 40f);        // one opening at a time
                map.bullets.Text(pos + new Vec2(0, -TextHeight), "SPENT: the gills are bare, hit him now!", Gold);
                g.Sfx("roar", 0.55f, -6f);
            }
        }

        /// One clump out of the cap: a marked circle, never on lit moss.
        void Rain(Player pl, bool atPlayer, bool leavesCloud)
        {
            if (rain.Count >= MaxRain) return;
            for (int i = 0; i < 6; i++)
            {
                Vec2 at;
                if (atPlayer) at = pl.pos + pl.velocity * 0.45f + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(0f, 52f);
                else at = pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(44f, 210f);
                at = ClampToArena(at, 10f);
                if (LitMossWithin(at, MossR + RainR + 4f) != null) continue;
                var z = Blast(at, RainR, 0.95f, 16f, Spore);
                Vec2 spot = at;
                z.onFire = _ =>
                {
                    AddFx(spot + new Vec2(0, -2));
                    if (leavesCloud && !dying) AddCloud(spot, 12f, 17f, 3.2f, Vec2.Zero, 0.01f, false);
                };
                rain.Add(z);
                return;
            }
        }

        /// The last phase: it never quite stops coming down.
        void Drizzle(float dt, Player pl)
        {
            drizzleT -= dt;
            if (drizzleT > 0f) return;
            drizzleT = 0.85f;
            Rain(pl, g.Rnd.Chance(0.6f), false);
        }

        // ------------------------------------------------------------ taking hits

        protected override float DamageMult(HitInfo info)
        {
            if (state == "rest" && sinceHit > 0.8f) flinchT = 0.14f;
            sinceHit = 0f;
            return GillsBare && !info.dot ? 1.6f : 1f;
        }

        protected override void OnStunned()
        {
            // whatever he was doing is over
            if (slamZone != null && !slamZone.fired) slamZone.done = true;
            slamZone = null;
            swung = false;
            foreach (var z in lanes)
                if (!z.fired) z.done = true;
            lanes.Clear();
            rainLeft = 0;
            spitT = 0f;
            pulsesLeft = 0;
            shedLeft = 0;
            Play("choke", true);
        }

        protected override void OnStunEnd()
        {
            Rest(0.4f);
            if (explainChoke)
            {
                explainChoke = false;
                g.Toast("He came to breathe you in and got clean air instead. Stand on lit lantern moss when he comes to breathe. The patch goes dark for a while afterwards.");
            }
        }

        protected override void OnPhase(int p)
        {
            if (p == 2)
            {
                hatchCd = 1.5f;
                fruitDue = true;
                webT = 0f;
                g.Toast("The puffballs are fruiting. Sporelings walk out of the ripe ones, and the threads between them carry his pulse. Burst them early and from a distance.");
            }
            else if (p == 3)
            {
                roundsLeft = 0;
                hatchCd = 2f;
                if (stunT <= 0f && !GillsBare && state != "breath") Play("idle", true);
                map.bullets.SparkAt(pos + new Vec2(0, -70), Spore, 40);
                Shake(5f);
                g.Sfx("roar", 0.5f, -2f);
                g.Sfx("break", 0.7f, -4f);
                if (stunT <= 0f) Say("THE CAP SPLITS");
                g.Toast("The cap has split. It will not stop raining now, and the whole floor is filling with haze. The lit lantern moss is the only clean air.");
            }
        }

        protected override void OnDying()
        {
            pods.Clear();
            sprouts.Clear();
            rain.Clear();
            lanes.Clear();
            web.Clear();
            clouds.Clear();
            foreach (var m in moss) m.Snuff(0f);
            if (spr != null && phase == 3 && spr.Has("death_b")) spr.Play("death_b", true);
        }

        protected override void DyingTick(float dt)
        {
            // what rises from it now is only dust
            if ((int)(clock * 14f) != (int)((clock - dt) * 14f))
                map.bullets.SparkAt(pos + new Vec2(g.Rnd.Range(-46f, 46f), g.Rnd.Range(-70f, -8f)), Pale, 3);
            haze = Math.Max(0f, haze - dt);
            dim = Math.Max(0f, dim - dt / 1.5f);
        }

        /// He is tall: the view leans further toward him than toward most, so the cap stays in it.
        public override Vec2 CameraLean(Player pl)
        {
            float lx = Mth.Clamp((pos.x - pl.pos.x) * 0.30f, -44f, 44f);
            // when he stands above the player, lift the view until the top of the cap clears the bars
            float top = pos.y - (GillsBare || state == "open" ? 120f : 104f);
            float up = top + 71f - (pl.pos.y - 12f);
            float ly = up < 0f ? Math.Max(up, state == "wake" ? -100f : -86f) : Mth.Clamp((pos.y - 50f - pl.pos.y) * 0.3f, 0f, 30f);
            return new Vec2(lx, ly);
        }

        // ------------------------------------------------------------ drawing

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            // a cavern is dim: the nearer the player is to his field, the dimmer
            var pl = map.player;
            if (!dying)
            {
                float want = 0f;
                if (pl != null)
                {
                    var box = ArenaBox;
                    float dx = Math.Max(Math.Max(box.x - pl.pos.x, pl.pos.x - box.Right), 0f), dy = Math.Max(Math.Max(box.y - pl.pos.y, pl.pos.y - box.Bottom), 0f);
                    want = Mth.Clamp(1f - Math.Max(dx, dy) / 90f, 0f, 1f);
                }
                dim = want;
            }
            if (dim > 0.01f) map.weather = Rgba.White.Lerp(Cavern.Lerp(Thick, Mth.Clamp(haze, 0f, 1f) * 0.8f), dim);

            if (!active && !dying && spr != null) spr.t = g.Clock * 1.5f;
            DrawGround(f);
            DrawShadow(f, state == "sleep" || !active && !dying ? 44f : 30f, -1f);
            DrawSprite(f);
            float lightY = GillsBare ? -84f : -52f;
            f.Light(p + new Vec2(0, lightY), Spore, GillsBare ? 96f : 78f, dying ? 0.06f : active ? glow : 0.10f + 0.03f * MathF.Sin(g.Clock * 1.3f));
            if (state == "breath" && stunT <= 0f) DrawBreath(f);
            DrawAir(f);
            r.layer = Layers.Sorted;
            r.key = pos.y;
            DrawStun(f);
        }

        /// What lies flat on the floor: the threads, dents, split skins, and the haze.
        void DrawGround(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Decal;
            r.key = 0.3f;
            foreach (var m in dents)
                r.Prop("sporefather_dent", m.pos.x, m.pos.y, 0, m.flip, new Rgba(1, 1, 1, Mth.Clamp((14f - m.t) / 2f, 0f, 1f)));
            foreach (var m in husks)
                r.Prop("sporefather_puffball", m.pos.x, m.pos.y, 6, false, new Rgba(1, 1, 1, Mth.Clamp((6f - m.t) / 1.5f, 0f, 1f)));

            // the threads between him and what he has planted
            if (phase >= 2 && active)
            {
                r.key = 0.4f;
                bool lit = pulseT > 0f;
                foreach (var e in web)
                {
                    Vec2 d = e.b - e.a;
                    float len = d.Length();
                    if (len < 4f) continue;
                    Vec2 side = (d / len).Orthogonal();
                    int n = Math.Max(2, (int)(len / 22f));
                    Vec2 last = e.a;
                    for (int i = 1; i <= n; i++)
                    {
                        float t = (float)i / n;
                        Vec2 next = i == n ? e.b : e.a + d * t + side * (MathF.Sin(t * 9f + e.a.x * 0.1f) * 3f);
                        r.Line(last.Round(), next.Round(), 1f, lit ? Spore.WithA(0.9f) : Thread.WithA(0.34f));
                        last = next;
                    }
                    // his pulse, running out along it
                    float ph = (clock * (lit ? 2.2f : 0.5f) + e.b.x * 0.013f) % 1f;
                    Vec2 q = (e.a + d * ph).Round();
                    r.Rect(q.x - 1, q.y - 1, lit ? 3 : 2, lit ? 3 : 2, (lit ? Rgba.White : Spore).WithA(lit ? 0.95f : 0.6f));
                }
            }

            // haze over the poisoned ground: billows riding on each cloud
            r.key = 1.2f;
            foreach (var c in clouds)
            {
                var z = c.z;
                if (z.done) continue;
                float fade = z.fired ? Mth.Clamp((z.warn + z.live - z.age) / 0.8f, 0f, 1f) : 0.35f + 0.4f * z.WarnProgress;
                int n = z.radius > 28f ? 5 : z.radius > 18f ? 4 : 3;
                for (int i = 0; i < n; i++)
                {
                    float ang = c.seed + i * 2.4f + clock * (i % 2 == 0 ? 0.35f : -0.28f);
                    float rr = z.radius * (i == 0 ? 0.08f : 0.52f);
                    Vec2 at = z.pos + new Vec2(MathF.Cos(ang) * rr, MathF.Sin(ang) * rr * 0.8f);
                    string prop = z.radius > 26f && i < 2 ? "sporefather_cloud_a" : i % 2 == 0 ? "sporefather_cloud_b" : "sporefather_cloud_c";
                    r.Prop(prop, MathF.Round(at.x), MathF.Round(at.y), 0, i % 2 == 1, new Rgba(1, 1, 1, 0.85f * fade));
                }
            }

            // the last phase: all of it, everywhere, but for the light of the moss
            if (haze > 0.02f)
            {
                var box = ArenaBox;
                r.key = 1.1f;
                Vec2 mouth = pos + new Vec2(0, -6);
                bool breathing = state == "breath" && stunT <= 0f;
                float thick = Mth.Clamp(haze * 1.2f, 0f, 1f);
                int row = 0;
                for (float y = box.y + 6f; y < box.Bottom + 10f; y += 27f, row++)
                    for (float x = box.x + (row % 2) * 24f; x < box.Right + 20f; x += 48f)
                    {
                        int hsh = Mth.CellHash((int)x, (int)y, 5);
                        Vec2 at = new Vec2(x + (hsh % 23) - 11 + MathF.Sin(clock * 0.31f + hsh) * 8f, y + ((hsh >> 5) % 13) - 6 + MathF.Cos(clock * 0.23f + hsh * 1.7f) * 4f);
                        if (breathing) at = at.Lerp(mouth, Mth.Clamp(breathAge * 0.4f, 0f, 0.7f));
                        float clear = 1f;
                        foreach (var m in moss)
                            if (m.Lit) clear = Math.Min(clear, Mth.Clamp((at.DistanceTo(m.pos) - MossR - 14f) / 26f, 0f, 1f));
                        // it comes in from the edges of a sheet first, so it thickens rather than switching on
                        float al = Mth.Clamp(thick * 1.6f - ((hsh >> 9) % 10) * 0.06f, 0f, 1f) * 0.85f * clear;
                        if (al <= 0.02f) continue;
                        r.Prop((hsh & 1) == 0 ? "sporefather_haze_a" : "sporefather_haze_b", MathF.Round(at.x), MathF.Round(at.y), 0, (hsh & 2) == 0, new Rgba(1, 1, 1, al));
                    }
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        /// What is in the air: pods on their way out, clumps on their way down, dust going up.
        void DrawAir(Frame f)
        {
            var r = f.world;
            // the brackets his slam sends up, standing in the floor for a moment
            if (eruptT < 0.85f)
            {
                r.layer = Layers.Sorted;
                r.key = slamAt.y + 6f;
                int fr = eruptT < 0.05f ? 0 : eruptT < 0.34f ? 1 : eruptT < 0.56f ? 2 : 3;
                r.Prop("sporefather_shelves", MathF.Round(slamAt.x), MathF.Round(slamAt.y), fr, false, new Rgba(1, 1, 1, Mth.Clamp((0.85f - eruptT) / 0.15f, 0f, 1f)));
            }
            r.layer = Layers.Fx;
            r.key = 0;
            foreach (var p in pods)
            {
                float t = p.t / p.dur;
                Vec2 at = p.from.Lerp(p.to + new Vec2(0, -3), t);
                at.y -= MathF.Sin(t * Mth.Pi) * 46f;
                r.Prop("sporefather_pod", MathF.Round(at.x), MathF.Round(at.y), (int)(p.t * 14f) % 4);
            }
            foreach (var z in rain)
            {
                if (z.done || z.fired) continue;
                float t = z.WarnProgress;
                float h = (1f - t) * (1f - t) * 150f + (1f - t) * 30f;
                r.Prop("sporefather_clump", MathF.Round(z.pos.x), MathF.Round(z.pos.y - h), (int)(clock * 10f) % 2);
            }
            foreach (var e in fxs)
                r.Prop("sporefather_puff", e.pos.x, e.pos.y, Math.Min(4, (int)(e.t * 10f)));
            // spores sifting off the brim: more of them when it is shedding or split
            if (active && stunT <= 0f && !GillsBare && state != "breath")
            {
                int n = state == "shed" ? 14 : phase == 3 ? 9 : 4;
                for (int i = 0; i < n; i++)
                {
                    float ph = (clock * (0.5f + (i % 3) * 0.13f) + i * 0.37f) % 1f;
                    float x = pos.x + ((i * 53) % 96) - 48f + MathF.Sin(clock * 1.7f + i) * 2f;
                    float y = pos.y - 46f + ph * 40f;
                    r.Rect(MathF.Round(x), MathF.Round(y), 1, 1, Spore.WithA(0.85f * (1f - ph)));
                }
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        /// The breath in: the air of the whole cavern, in streaks, into the hollow.
        void DrawBreath(Frame f)
        {
            var r = f.world;
            Vec2 mouth = pos.Round() + new Vec2((spr != null && spr.flip ? -5f : 5f), -30f);
            r.layer = Layers.Fx;
            r.key = 0;
            var near = CleanBreath(map.player);
            for (int i = 0; i < 26; i++)
            {
                float ph = (clock * 1.4f + i * 0.271f) % 1f;
                float ang = (i * 0.618f % 1f) * Mth.Tau;
                Vec2 d = new Vec2(MathF.Cos(ang), MathF.Sin(ang) * 0.7f);
                float far = 22f + (1f - ph) * (1f - ph) * 170f;
                Vec2 a = mouth + d * far, b = mouth + d * Math.Max(8f, far - 8f - 14f * ph);
                float al = MathF.Sin(ph * Mth.Pi) * 0.8f;
                r.Line(a.Round(), b.Round(), 1f, (i % 3 == 0 ? Pale : Spore).WithA(al));
            }
            if (near != null)
            {
                // the light of the moss going in with it
                for (int i = 0; i < 10; i++)
                {
                    float ph = (clock * 1.9f + i * 0.1f) % 1f;
                    Vec2 at = near.pos.Lerp(mouth, ph) + new Vec2(MathF.Sin(i * 2.1f + clock * 5f) * 5f, -MathF.Sin(ph * Mth.Pi) * 14f);
                    r.Rect(MathF.Round(at.x) - 1, MathF.Round(at.y) - 1, 2, 2, (i % 2 == 0 ? Lantern : Rgba.White).WithA(0.95f));
                }
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }

    /// A patch of lantern moss: clean air. It creeps about the cavern floor a
    /// tuft at a time (new growth ahead of it, the old going out behind), and
    /// it goes dark for a while when the Sporefather has breathed its light in.
    /// It belongs to the cavern, not to him: it is still there when he is not.
    public sealed class SporeMoss : Entity
    {
        static readonly Rgba Lantern = Rgba.Hex("f2c860");
        public SporefatherBoss boss;
        public int index;
        public float dark;                  // seconds until it lights again
        Vec2 target;
        float wait = 2f, clock, shine = 1f;
        bool started;

        public SporeMoss() { steps = true; }

        public bool Lit => dark <= 0f;
        public override float DrawExtent => 90f;

        public void Snuff(float seconds) { dark = seconds; }

        public override void Step(float dt)
        {
            clock += dt;
            if (!started)
            {
                started = true;
                target = pos;
                wait = 3f + index * 2.5f;
            }
            dark = Math.Max(0f, dark - dt);
            shine = Mth.Lerp(shine, Lit ? 1f : 0f, Math.Min(1f, 3f * dt));
            bool fight = boss != null && !boss.removed && boss.active;
            if (!fight) return;
            // it goes where it likes, slowly
            float speed = boss.phase == 3 ? 12.5f : 9f;
            Vec2 to = target - pos;
            float d = to.Length();
            if (d > 1f) pos += to / d * Math.Min(d, speed * dt);
            else
            {
                wait -= dt;
                if (wait <= 0f)
                {
                    wait = g.Rnd.Range(2f, 4.5f);
                    var box = ((Floor)map).ArenaBox;
                    for (int i = 0; i < 10; i++)
                    {
                        Vec2 p = new Vec2(g.Rnd.Range(box.x + 56f, box.Right - 56f), g.Rnd.Range(box.y + 60f, box.Bottom - 46f));
                        if (p.DistanceTo(pos) < 70f || p.DistanceTo(pos) > 230f) continue;
                        bool near = false;
                        foreach (var m in boss.moss)
                            if (m != this && (m.target.DistanceTo(p) < 130f || m.pos.DistanceTo(p) < 100f)) near = true;
                        if (near) continue;
                        target = p;
                        break;
                    }
                }
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            float R = SporefatherBoss.MossR;
            r.layer = Layers.Decal;
            r.key = 0.6f;
            // the edge of the clean air, faintly
            if (shine > 0.05f)
            {
                r.Disc(MathF.Round(pos.x), MathF.Round(pos.y), R, R, Lantern.WithA(0.07f * shine));
                int n = 22;
                for (int i = 0; i < n; i++)
                {
                    float a = clock * 0.25f + Mth.Tau * i / n;
                    r.Rect(MathF.Round(pos.x + MathF.Cos(a) * R), MathF.Round(pos.y + MathF.Sin(a) * R), 1, 1, Lantern.WithA(0.55f * shine));
                }
            }
            // tufts stand where they grew: the patch is whichever of them are inside it
            const int gx = 9, gy = 7;
            int i0 = Mth.FloorToInt((pos.x - R) / gx), i1 = Mth.FloorToInt((pos.x + R) / gx);
            int j0 = Mth.FloorToInt((pos.y - R) / gy), j1 = Mth.FloorToInt((pos.y + R) / gy);
            string prop = Lit ? "sporefather_moss" : "sporefather_moss_dark";
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int h = Mth.CellHash(i, j, 77);
                    Vec2 at = new Vec2(i * gx + (j % 2 == 0 ? 0 : 4) + h % 5 - 2, j * gy + (h >> 3) % 3 - 1);
                    float d = at.DistanceTo(pos);
                    if (d > R - 2f) continue;
                    int fr = d > R - 7f ? 0 : d > R - 14f ? 1 : (h >> 5) % 5 < 2 ? 2 + (h >> 8) % 2 : 1;
                    r.Prop(prop, at.x, at.y, fr, (h & 1) == 0);
                }
            float pulse = 0.5f + 0.06f * MathF.Sin(clock * 2.1f + index * 1.9f);
            f.Light(pos + new Vec2(0, -4), Lantern, R * 2.1f, pulse * shine);
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }
}
