// The Rootwyrm, The Floor Is Its Back: a serpent of root and bark in a wide
// tunnel held up by a few stone columns.
//
// The idea: a moving wall. The head hunts and the body follows exactly where
// the head has been, link by link. Every link is solid: it stops feet, rolls
// and bullets alike, so the body is cover, a fence and a trap depending on
// where it lies. Most of it is plated (hits do a third). Three links have
// split open and glow with sap: those are soft (1.5x). The head takes hits
// as they come.
//
// The opening: it bites whatever is in front of it. Its lunge runs along a
// marked lane, and if a stone column stands in that lane the lane stops at the
// column and the bite goes into the stone: its teeth stick, and it is stuck
// for three seconds (hits on it count double). A column takes two bites before
// it comes down, so the trick runs out if it is spent carelessly.
//
// Phase 1 "Hunting":  it winds through the tunnel, turning only so fast, and
//                     bites. Now and then its soft links swell and burst (a
//                     marked ring round each).
// Phase 2 "Coil":     at 62% it circles the player and tightens. The way out is
//                     the gap where the tail has not come round yet; when the
//                     ring is closed it squeezes (the marked ground inside).
//                     It also dives: the links go under one after another, the
//                     ground heaves along after the player, and it bursts up
//                     under a marked circle, throwing stones.
// Phase 3 "Shedding": at 30% it lets go of its last links. They crawl after
//                     the player on their own root hairs and burst (shoot
//                     them first). Shorter, it is faster, its sap leaks and
//                     burns where it has been, and its bites come in pairs.
//
// Everything the body does comes from one recorded path: the head lays it
// down, each link stands at a fixed distance back along it, and a stretch of
// the path that ran underground keeps whatever is on it hidden.
//
// Built on BossBase like every other boss. The links and the shed pieces are
// helper classes at the bottom of this file.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class RootwyrmBoss : BossBase
    {
        const int Links = 12;                   // body links; the last one is the bulb
        const float Neck = 23f, Gap = 17.5f;    // the path distance from the head to the first link, and between links
        const float HeadR = 14f, LinkR = 11.5f;
        const float BiteLen = 150f, LaneW = 30f, BiteR = 20f;
        const float CoilStart = 96f, CoilEnd = 45f;
        const float ColR = 11f;
        const int MaxMines = 6, MaxSap = 18, MaxHoles = 4;
        static readonly int[] SoftAt = { 2, 5, 8 };

        static readonly Rgba Teal = Rgba.Hex("4fc7b4"), Gold = Rgba.Hex("f7d16d"), Hot = Rgba.Hex("e0553a"), Fire = Rgba.Hex("f08a2a");
        static readonly Rgba Stone = Rgba.Hex("9a9cab"), Earth = Rgba.Hex("6e6274"), Bark = Rgba.Hex("a8784a"), Pale = Rgba.Hex("e3d6b2");

        sealed class Column
        {
            public Obstacle ob;
            public Vec2 pos;
            public int bites;
            public bool down;
        }

        struct Under { public float s0, s1; }
        struct Hole { public Vec2 pos; public float t; public bool open; }

        // ---- the path the body follows
        readonly List<Vec2> trail = new List<Vec2>();
        readonly List<float> trailS = new List<float>();
        float run;                              // how far the head has travelled
        readonly List<Under> unders = new List<Under>();
        readonly List<Hole> holes = new List<Hole>();

        readonly List<WyrmLink> links = new List<WyrmLink>();
        readonly List<Column> cols = new List<Column>();
        readonly List<Zone> sap = new List<Zone>();
        readonly List<Zone> vents = new List<Zone>();
        float heading = MathF.PI;               // radians, screen space (y down)
        public WyrmLink via;                    // the link a hit came through, while it is being dealt
        bool under;                             // the head is below the floor

        // ---- the fight
        Zone lane;
        Column biteCol, stuckCol;
        Vec2 biteDir, biteFrom, coilC, eruptAt;
        float biteLen, biteGone, biteCd = 2.5f, ventCd = 7f, specialT = 4f, coilR, coilT, sapRun, budT = 6f, flinchT, sinceHit = 9f, riseT, shedT;
        bool bitHit, locked, orbiting, venting, toldColumn, toldSoft, toldPlate, toldCoil, toldDive, toldStuck, toldMines, missed;
        int bitesLeft, divesLeft, special, shedLeft, plateTold;
        int pendingPhase;
        float rakeCd, headSpeed;
        Vec2 lastHead;

        public RootwyrmBoss()
        {
            bodyY = 0f;
            bodyR = HeadR;
        }

        protected override float TextHeight => 56f;
        protected override string BrokenText => "BROKEN: it sprawls, open!";
        /// While stunned every hit counts double, but the plates still turn some of it aside.
        protected override float StunMult => via == null ? 2f : via.soft ? 2.6f : 0.9f;
        float Speed => def.speed * (phase == 1 ? 0.74f : phase == 2 ? 0.84f : 1.06f);
        float Turn => phase == 3 ? 2.6f : 2.0f;

        // ------------------------------------------------------------ the path

        /// Where the path was `s` units along (s = run is the head).
        Vec2 PathAt(float s)
        {
            int n = trail.Count;
            if (n == 0) return pos;
            if (s >= trailS[n - 1])
            {
                float span = run - trailS[n - 1];
                if (span <= 0.001f) return pos;
                return trail[n - 1].Lerp(pos, Mth.Clamp((s - trailS[n - 1]) / span, 0f, 1f));
            }
            if (s <= trailS[0]) return trail[0];
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (trailS[mid] <= s) lo = mid;
                else hi = mid;
            }
            float k = (s - trailS[lo]) / Math.Max(0.001f, trailS[hi] - trailS[lo]);
            return trail[lo].Lerp(trail[hi], k);
        }

        float BodyLength => Neck + (Links - 1) * Gap + 60f;

        void Record()
        {
            int n = trail.Count;
            if (n > 0 && trail[n - 1].DistanceTo(pos) < 2f) return;
            trail.Add(pos);
            trailS.Add(run);
            // forget what is behind the tail
            if (trail.Count > 400)
            {
                int drop = 0;
                while (drop < trail.Count - 2 && trailS[drop + 1] < run - BodyLength - 40f) drop++;
                if (drop > 0)
                {
                    trail.RemoveRange(0, drop);
                    trailS.RemoveRange(0, drop);
                }
            }
            for (int i = unders.Count - 1; i >= 0; i--)
                if (unders[i].s1 < run - BodyLength - 40f) unders.RemoveAt(i);
        }

        /// Move the head to a new place: it lays down path as it goes.
        void MoveHead(Vec2 p, bool aboveGround = true)
        {
            if (aboveGround)
            {
                foreach (var c in cols)
                {
                    if (c.down) continue;
                    Vec2 d = p - c.pos;
                    float need = ColR + HeadR;
                    if (d.LengthSq() < need * need)
                        p = c.pos + (d.LengthSq() > 0.01f ? d.Normalized() : Vec2.Right) * need;
                }
            }
            p = ClampToArena(p, 16f);
            float moved = p.DistanceTo(pos);
            Teleport(p);
            run += moved;
            Record();
        }

        bool Hidden(float s)
        {
            foreach (var u in unders)
                if (s > u.s0 && s < u.s1) return true;
            return false;
        }

        /// How far below the floor something at path distance s is drawn (0 up, 1 gone).
        float SinkAt(float s)
        {
            float k = 0f;
            foreach (var u in unders)
            {
                if (s > u.s0 && s < u.s1) return 1f;
                if (s <= u.s0 && u.s0 - s < 12f) k = Math.Max(k, 1f - (u.s0 - s) / 12f);
                if (s >= u.s1 && s - u.s1 < 12f) k = Math.Max(k, 1f - (s - u.s1) / 12f);
            }
            return k;
        }

        float LinkOffset(int i) => Neck + i * Gap;

        /// Put every link where the path says it is.
        void PlaceLinks()
        {
            for (int i = 0; i < links.Count; i++)
            {
                var l = links[i];
                if (l.removed) continue;
                // a link that has just lost the one behind it closes up smoothly
                l.offset = Mth.Lerp(l.offset, LinkOffset(i), 0.08f);
                float s = run - l.offset;
                Vec2 p = PathAt(s);
                Vec2 ahead = PathAt(s + 5f) - PathAt(s - 5f);
                if (ahead.LengthSq() > 0.01f) l.yaw = ahead.Angle();
                l.MoveTo(p);
                l.sink = state == "sleep" ? 0.55f : SinkAt(s);
                if (l.rise > 0f) l.sink = Math.Max(l.sink, l.rise);
                bool up = l.sink < 0.5f && !dying && active;
                l.hittable = up;
                if (l.body != null) l.body.enabled = up;
            }
        }

        // ------------------------------------------------------------ the tunnel

        protected override void OnStart()
        {
            // it lies across the middle of the tunnel under a skin of loam, in a lazy S
            Vec2 c = ArenaCenter;
            Vec2 tail = c + new Vec2(-150f, 4f);
            float len = Neck + (Links - 1) * Gap + 30f;
            trail.Clear();
            trailS.Clear();
            Vec2 last = tail;
            float s = 0f;
            for (int k = 0; k <= 60; k++)
            {
                float t = k / 60f;
                Vec2 p = tail + new Vec2(t * 236f, -MathF.Sin(t * 5.2f) * 26f - t * 34f);
                s += p.DistanceTo(last);
                last = p;
                trail.Add(p);
                trailS.Add(s);
            }
            pos = last;
            run = s;
            Vec2 d = trail[trail.Count - 1] - trail[trail.Count - 4];
            heading = d.Angle();
            facing = Vec2.FromAngle(heading);
            Teleport(pos);
            Go("sleep", 0f);
            _ = len;
        }

        /// A wide tunnel: polished loam, six stone columns, roots breaking the floor along the walls,
        /// and the grooves and cast-off plates of something that goes round and round in here.
        public override void BuildArena()
        {
            var a = floor.Arena;
            Vec2 c = ArenaCenter;
            if (g.Art.tiles.ContainsKey("rootwyrm_floor_0"))
            {
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        int v = Mth.CellHash(x, y, 16) % 40;
                        map.SetOver(x, y, "rootwyrm_floor_" + (v < 15 ? 0 : v < 27 ? 1 : v < 33 ? 2 : v < 36 ? 3 : v < 39 ? 4 : 5));
                    }
            }
            Vec2[] at = { new Vec2(-205, -98), new Vec2(-4, -128), new Vec2(206, -96), new Vec2(-196, 108), new Vec2(76, 98), new Vec2(232, 122) };
            foreach (var o in at)
            {
                var col = new Column { pos = (c + o).Round() };
                col.ob = new Obstacle("rootwyrm_column") { r = ColR, footY = 0f, chip = Stone, group = "wyrm_column" };
                col.ob.pos = col.pos;
                map.AddNow(col.ob);
                cols.Add(col);
                map.AddDecor("rootwyrm_rubble", col.pos + new Vec2(14, 10) + floor.Jitter(3f), (int)o.x % 2 == 0);
            }
            // roots breaking up through the floor, kept to the walls
            Decor("rootwyrm_roots_a", c + new Vec2(-262, -164), false);
            Decor("rootwyrm_roots_a", c + new Vec2(250, -168), true);
            Decor("rootwyrm_roots_b", c + new Vec2(-110, -172), false);
            Decor("rootwyrm_roots_b", c + new Vec2(118, -170), true);
            Decor("rootwyrm_roots_a", c + new Vec2(-270, 168), true);
            Decor("rootwyrm_roots_b", c + new Vec2(272, 40), false);
            Decor("rootwyrm_roots_b", c + new Vec2(-282, -30), true);
            // grooves worn smooth, a flake or two of rootglass, plates it has grown out of
            Flat("rootwyrm_scrape", c + new Vec2(-60, 54), false);
            Flat("rootwyrm_scrape", c + new Vec2(120, -40), true);
            Flat("rootwyrm_scrape", c + new Vec2(-160, -36), true);
            Flat("rootwyrm_scrape", c + new Vec2(150, 160), false);
            Decor("rootwyrm_glass", c + new Vec2(-120, 150), false);
            Decor("rootwyrm_glass", c + new Vec2(262, -60), true);
            Decor("rootwyrm_glass", c + new Vec2(40, -164), false);
            Decor("rootwyrm_shed", c + new Vec2(-250, 40), false);
            Decor("rootwyrm_shed", c + new Vec2(140, 168), true);
            Decor("rootwyrm_shed", c + new Vec2(100, -158), false);
        }

        void Decor(string prop, Vec2 at, bool flip) { if (g.Art.HasProp(prop)) map.AddDecor(prop, at.Round(), flip); }
        void Flat(string prop, Vec2 at, bool flip) { if (g.Art.HasProp(prop)) map.AddDecor(prop, at.Round(), flip, true); }

        // ------------------------------------------------------------ helpers

        void PlayHead(string anim, bool restart = false)
        {
            if (spr == null) return;
            int v = ((int)MathF.Round(heading / (Mth.Tau / 8f)) % 8 + 8) % 8;
            string n = anim + "_" + v;
            if (spr.name == n && !restart) return;
            bool same = spr.name.StartsWith(anim + "_");
            float t = spr.t;
            spr.Play(n, restart);
            if (same && !restart) spr.t = t;
            spr.flip = false;
        }

        void SetHeading(float a)
        {
            heading = a;
            facing = Vec2.FromAngle(a);
        }

        void TurnToward(float want, float rate, float dt)
        {
            float d = Mth.AngleDiff(heading, want);
            float max = rate * dt;
            SetHeading(heading + Mth.Clamp(d, -max, max));
        }

        bool Blocked(Vec2 p, bool selfToo)
        {
            var b = ArenaBox;
            if (p.x < b.x + 20f || p.x > b.Right - 20f || p.y < b.y + 20f || p.y > b.Bottom - 20f) return true;
            foreach (var c in cols)
                if (!c.down && p.DistanceSqTo(c.pos) < (ColR + HeadR + 6f) * (ColR + HeadR + 6f)) return true;
            if (selfToo)
                for (int i = 3; i < links.Count; i++)
                {
                    var l = links[i];
                    if (!l.removed && l.sink < 0.5f && p.DistanceSqTo(l.pos) < 22f * 22f) return true;
                }
            return false;
        }

        /// Turn toward a wanted heading by the nearest one that does not run into a column,
        /// the wall or its own body, and go.
        void Steer(Vec2 want, float speed, float turn, float dt, bool selfToo = true)
        {
            float w = want.Angle();
            float pick = w;
            float[] offs = { 0f, 0.45f, -0.45f, 0.9f, -0.9f, 1.4f, -1.4f, 2.0f, -2.0f };
            foreach (float o in offs)
            {
                float a = w + o;
                bool clear = true;
                for (int k = 1; k <= 4 && clear; k++)
                    if (Blocked(pos + Vec2.FromAngle(a) * (k * 12f), selfToo)) clear = false;
                if (clear)
                {
                    pick = a;
                    break;
                }
            }
            TurnToward(pick, turn, dt);
            MoveHead(pos + facing * speed * dt);
        }

        int Mines()
        {
            int n = 0;
            foreach (var e in map.entities)
                if (!e.removed && e is WyrmMine) n++;
            return n;
        }

        WyrmLink Bulb => links.Count > 0 ? links[links.Count - 1] : null;

        // ------------------------------------------------------------ the fight

        public override void Activate()
        {
            base.Activate();
            for (int i = 0; i < Links; i++)
            {
                bool soft = Array.IndexOf(SoftAt, i) >= 0;
                var l = new WyrmLink(this) { index = i, soft = soft, bulb = i == Links - 1, radius = LinkR, height = 0f, offset = LinkOffset(i) };
                l.scale = l.bulb ? 0 : i >= Links - 2 ? 2 : i >= Links - 3 ? 1 : 0;
                l.rise = 1f;
                Spawn(l, PathAt(run - l.offset));
                l.group = "wyrm";
                links.Add(l);
            }
            SetPresent(false);
            Go("rise", 2.2f);
            riseT = 0f;
            PlayHead("erupt", true);
            Shake(4f);
        }

        protected override void Tick(float dt)
        {
            if (spr != null) spr.Step(dt, state == "hunt" ? 1.3f : 1f);
            flinchT = Math.Max(0f, flinchT - dt);
            sinceHit += dt;
            for (int i = holes.Count - 1; i >= 0; i--)
            {
                var h = holes[i];
                h.t += dt;
                if (h.t > 7f) holes.RemoveAt(i);
                else holes[i] = h;
            }
            sap.RemoveAll(z => z.done);
            vents.RemoveAll(z => z.done);
            if (venting && vents.Count == 0) venting = false;
            foreach (var l in links) l.swell = venting ? Math.Min(1f, l.swell + dt * 3f) : Math.Max(0f, l.swell - dt * 4f);
            PlaceLinks();
        }

        protected override void Fight(float dt, Player pl)
        {
            stateT -= dt;
            biteCd -= dt;
            ventCd -= dt;
            specialT -= dt;
            breakable = !under && state != "rise";
            Vec2 to = pl.pos - pos;
            float dist = to.Length();

            switch (state)
            {
                case "rise":
                    Rise(dt);
                    break;
                case "roar":
                    PlayHead("roar");
                    Shake(1.5f);
                    if (stateT <= 0f) Go("hunt", 0f);
                    break;
                case "shed":
                    Shed(dt, pl);
                    break;
                case "hunt":
                    Hunt(dt, pl, to, dist);
                    break;
                case "aim":
                    Aim(dt, pl);
                    break;
                case "lunge":
                    Lunge(dt, pl);
                    break;
                case "snap":
                    PlayHead("snap");
                    if (stateT <= 0f)
                    {
                        if (bitesLeft > 0) BeginAim(pl);
                        else Go("hunt", 0f);
                    }
                    break;
                case "coil":
                    Coil(dt, pl);
                    break;
                case "squeeze":
                    PlayHead("roar");
                    if (stateT <= 0f) Go("spent", Wait(phase == 3 ? 1.7f : 2.2f));
                    break;
                case "spent":
                    PlayHead("idle");
                    if (stateT <= 0f) Go("hunt", 0f);
                    break;
                case "divewind":
                    PlayHead("roar");
                    if (stateT <= 0f)
                    {
                        Go("diving", 0.45f);
                        PlayHead("dive", true);
                        g.Sfx("swing", 0.5f, -2f);
                    }
                    break;
                case "diving":
                    PlayHead("dive");
                    if (stateT <= 0f) GoUnder();
                    break;
                case "under":
                    Burrow(dt, pl);
                    break;
                case "surface":
                    break;
                case "erupt":
                    PlayHead("erupt");
                    if (stateT <= 0f)
                    {
                        if (divesLeft > 0) BeginDive();
                        else Go("hunt", 0f);
                    }
                    break;
                default:
                    Go("hunt", 0f);
                    break;
            }
            Sap(dt);
            Bud(dt);
            Rake(dt, pl);
        }

        /// The body is thorned: whatever it shoves aside as it goes gets raked. Only while
        /// it is moving; lying still it is just a wall.
        void Rake(float dt, Player pl)
        {
            headSpeed = dt > 0f ? pos.DistanceTo(lastHead) / dt : 0f;
            lastHead = pos;
            rakeCd -= dt;
            if (rakeCd > 0f || pl.invuln > 0f || state == "lunge" || under || headSpeed < 30f || headSpeed > 400f) return;
            Vec2 c = pl.Center();
            if (hittable && c.DistanceTo(pos) < HeadR + 8f)
            {
                pl.TakeDamage(Dmg(10f), new HitInfo { hasDir = true, dir = (c - pos).Normalized() });
                rakeCd = phase == 1 ? 1.4f : 1.0f;
                return;
            }
            foreach (var l in links)
            {
                if (l.removed || l.sink > 0.4f) continue;
                if (c.DistanceTo(l.pos) < LinkR + 7f)
                {
                    pl.TakeDamage(Dmg(8f), new HitInfo { hasDir = true, dir = (c - l.pos).Normalized() });
                    map.bullets.SparkAt(c + new Vec2(0, -6), Pale, 4);
                    rakeCd = phase == 1 ? 1.4f : 1.0f;
                    return;
                }
            }
        }

        // ---- waking

        void Rise(float dt)
        {
            riseT += dt;
            PlayHead("erupt");
            for (int i = 0; i < links.Count; i++)
            {
                float start = 0.35f + i * 0.09f;
                float k = Mth.Clamp((riseT - start) / 0.45f, 0f, 1f);
                float was = links[i].rise;
                links[i].rise = 1f - k;
                if (was > 0.5f && links[i].rise <= 0.5f)
                {
                    map.bullets.SparkAt(links[i].pos + new Vec2(0, -6), Earth, 6);
                    if (i % 3 == 0) g.Sfx("chop", 0.5f + i * 0.03f, -10f);
                }
            }
            if (riseT > 0.3f && !hittable)
            {
                SetPresent(true);
                map.bullets.SparkAt(pos, Earth, 18);
            }
            if (stateT <= 0f)
            {
                foreach (var l in links) l.rise = 0f;
                SetPresent(true);
                Go("hunt", 0f);
                biteCd = 1.5f;
            }
        }

        // ---- hunting

        void Hunt(float dt, Player pl, Vec2 to, float dist)
        {
            PlayHead(flinchT > 0f ? "hit" : "idle");
            if (pendingPhase > 0)
            {
                int p = pendingPhase;
                pendingPhase = 0;
                StartPhase(p);
                return;
            }
            // a special move when it is due (from phase 2)
            if (phase >= 2 && specialT <= 0f && !venting)
            {
                if (TrySpecial(pl)) return;
                specialT = 1.5f;
            }
            float speed = Speed * (venting ? 0.45f : 1f);
            float weave = MathF.Sin(clock * 2.1f) * 0.5f;
            Vec2 want = to.LengthSq() > 1f ? to.Normalized().Rotated(weave) : facing;
            Steer(want, speed, Turn, dt);
            // its soft links swell and burst
            if (ventCd <= 0f && !venting && dist < 220f) Vent();
            // a bite when the player is near enough and roughly in front
            if (biteCd <= 0f && !venting && dist < BiteLen - 10f && Math.Abs(Mth.AngleDiff(heading, to.Angle())) < 1.0f)
            {
                bitesLeft = phase == 3 ? 2 : 1;
                BeginAim(pl);
            }
        }

        bool TrySpecial(Player pl)
        {
            int kind = phase == 2 ? special % 2 : (special % 3 == 2 ? 0 : 1);       // 0 coil, 1 dive
            var inner = ArenaBox.Grow(-92f);
            bool roomy = inner.Contains(pl.pos);
            foreach (var c in cols)
                if (!c.down && c.pos.DistanceTo(pl.pos) < 62f) roomy = false;
            if (kind == 0 && !roomy) kind = 1;
            special++;
            specialT = phase == 2 ? Wait(7.5f) : Wait(6f);
            if (kind == 0) BeginCoil(pl);
            else
            {
                divesLeft = phase == 3 ? 2 : 1;
                BeginDive();
            }
            return true;
        }

        // ---- the bite

        void BeginAim(Player pl)
        {
            bitesLeft--;
            locked = false;
            Go("aim", Wait(bitesLeft > 0 || phase == 3 ? 0.8f : phase == 1 ? 1.05f : 0.95f));
            PlayHead("windup", true);
            g.Sfx("swing", 0.6f, -6f);
            AimAt(pl);
            if (lane != null) lane.done = true;
            lane = Lane(biteFrom, biteFrom + biteDir * biteLen, LaneW, stateT + 0.12f, def.damage);
            lane.warn = stateT + 0.12f;      // it never goes off by itself: the head does the hurting
            lane.color = accent;
        }

        /// Point the bite at the player and find where it would end: the length of a lunge,
        /// the wall, or the first column in the way.
        void AimAt(Player pl)
        {
            // it leads a moving target a little
            Vec2 lead = pl.velocity * 0.28f;
            if (lead.Length() > 48f) lead = lead.Normalized() * 48f;
            Vec2 to = pl.pos + lead - pos;
            float want = to.Angle();
            TurnToward(want, 3.2f, Game.Tick);
            biteDir = facing;
            biteFrom = pos;
            biteLen = BiteLen;
            biteCol = null;
            // the wall
            var b = ArenaBox.Grow(-16f);
            for (float t = 10f; t <= BiteLen; t += 5f)
            {
                Vec2 p = pos + biteDir * t;
                if (!b.Contains(p)) { biteLen = t - 5f; break; }
            }
            // a column in the way: the lane ends where the teeth meet stone
            foreach (var c in cols)
            {
                if (c.down) continue;
                Vec2 rel = c.pos - pos;
                float along = rel.Dot(biteDir);
                if (along <= 0f || along > biteLen + ColR + HeadR) continue;
                float side = Math.Abs(rel.Dot(biteDir.Orthogonal()));
                if (side > ColR + 10f) continue;
                float stop = Math.Max(8f, along - (ColR + HeadR) * 0.8f);
                if (stop < biteLen + 1f || biteCol == null)
                {
                    if (stop <= biteLen + 6f)
                    {
                        biteLen = stop;
                        biteCol = c;
                    }
                }
            }
        }

        void Aim(float dt, Player pl)
        {
            PlayHead("windup");
            float lockAt = Wait(0.42f);
            if (stateT > lockAt) AimAt(pl);
            else if (!locked)
            {
                locked = true;
                if (lane != null) lane.color = Hot;
                g.Sfx("swing", 1.4f, -5f);
            }
            if (lane != null && !lane.done)
            {
                lane.pos = biteFrom;
                lane.to = biteFrom + biteDir * biteLen;
            }
            if (stateT <= 0f)
            {
                if (lane != null) lane.done = true;
                lane = null;
                Go("lunge", 1.2f);
                biteGone = 0f;
                bitHit = false;
                PlayHead("lunge", true);
                g.Sfx("roar", 1.6f, -4f);
            }
        }

        void Lunge(float dt, Player pl)
        {
            float speed = phase == 3 ? 540f : 470f;
            float step = Math.Min(speed * dt, biteLen - biteGone);
            biteGone += step;
            Vec2 p = biteFrom + biteDir * biteGone;
            // straight through: no steering, but the column stops it
            float moved = p.DistanceTo(pos);
            Teleport(ClampToArena(p, 14f));
            run += moved;
            Record();
            if (!bitHit && Touch(pl, BiteR + 3f, def.damage, biteDir))
            {
                bitHit = true;
                Shake(3f);
            }
            if (biteGone >= biteLen - 0.01f || stateT <= 0f)
            {
                if (biteCol != null && !biteCol.down)
                {
                    Stuck(biteCol);
                    return;
                }
                if (!bitHit && !missed)
                {
                    missed = true;
                    if (!toldColumn)
                    {
                        toldColumn = true;
                        g.Toast("It bites whatever is in front of it. Keep a stone column between you and its head.");
                    }
                }
                g.Sfx("swing", 0.7f, -4f);
                biteCd = phase == 1 ? Wait(3.8f) : phase == 2 ? Wait(3.4f) : Wait(3.0f);
                Go("snap", bitesLeft > 0 ? Wait(0.4f) : Wait(phase == 3 ? 0.8f : 1.0f));
                PlayHead("snap", true);
            }
        }

        void Stuck(Column c)
        {
            stuckCol = c;
            c.bites++;
            map.bullets.SparkAt(pos + biteDir * 12f + new Vec2(0, -12), Stone, 20);
            map.bullets.SparkAt(pos + biteDir * 12f + new Vec2(0, -12), Teal, 8);
            Shake(5f);
            g.Sfx("break", 0.6f, -2f);
            bitesLeft = 0;
            biteCd = Wait(4.5f);
            Stun(3f, "STUCK IN THE STONE: hit it now!");
            if (!toldStuck)
            {
                toldStuck = true;
                if (c.bites < 2) g.Toast("Its teeth are stuck in the column. A column holds two bites before it comes down.");
            }
        }

        protected override void OnStunned()
        {
            if (lane != null) lane.done = true;
            lane = null;
            PlayHead(stuckCol != null ? "stuck" : "hit", true);
        }

        protected override void OnStunEnd()
        {
            if (stuckCol != null)
            {
                var c = stuckCol;
                stuckCol = null;
                // it wrenches its teeth out, and the stone pays for it
                if (c.bites >= 2 && !c.down)
                {
                    c.down = true;
                    map.bullets.SparkAt(c.pos + new Vec2(0, -30), Stone, 30);
                    Shake(6f);
                    g.Sfx("break", 0.45f, 0f);
                    var ob = c.ob;
                    map.Defer(() =>
                    {
                        if (!ob.removed) ob.Remove();
                        var stump = new Obstacle("rootwyrm_column") { frame = 2, solid = false, chip = Stone };
                        stump.pos = c.pos;
                        map.Add(stump);
                        c.ob = stump;
                    });
                    map.bullets.Text(c.pos + new Vec2(0, -70), "the column comes down", Stone);
                }
                else if (!c.down)
                {
                    c.ob.frame = 1;
                    map.bullets.SparkAt(c.pos + new Vec2(0, -26), Stone, 12);
                    g.Sfx("break", 0.8f, -6f);
                }
                Go("snap", 0.5f);
                PlayHead("snap", true);
                return;
            }
            Go("hunt", 0f);
        }

        // ---- the vents

        void Vent()
        {
            venting = true;
            ventCd = Wait(phase == 1 ? 9f : 10.5f);
            g.Sfx("spit", 0.6f, -4f);
            foreach (var l in links)
            {
                if (!l.soft || l.removed || l.sink > 0.3f) continue;
                var z = Blast(l.pos, 27f, 0.95f, 12f, Teal);
                z.follow = l;
                z.onFire = zz =>
                {
                    map.bullets.SparkAt(zz.pos + new Vec2(0, -10), Teal, 14);
                    g.Sfx("spit", 0.9f, -6f);
                };
                vents.Add(z);
            }
            if (vents.Count == 0) venting = false;
        }

        // ---- the coil

        void BeginCoil(Player pl)
        {
            coilC = ClampToArena(pl.pos, 92f);
            coilR = CoilStart;
            coilT = 0f;
            orbiting = false;
            Go("coil", 8f);
            g.Sfx("roar", 0.8f, -4f);
            if (!toldCoil)
            {
                toldCoil = true;
                Say("IT COILS");
                g.Toast("It is coiling round you. Get out through the gap before its tail comes round.");
            }
        }

        void Coil(float dt, Player pl)
        {
            PlayHead("idle");
            // the ring drifts after the player, slower than a walk
            Vec2 want = ClampToArena(pl.pos, 92f);
            coilC = coilC + (want - coilC).Normalized() * Math.Min(want.DistanceTo(coilC), 24f * dt);
            Vec2 rel = pos - coilC;
            float r = Math.Max(1f, rel.Length());
            Vec2 u = rel / r;
            float sign = Mth.AngleDiff(heading, (u.Orthogonal()).Angle()) < Mth.Pi * 0.5f && Mth.AngleDiff(heading, (u.Orthogonal()).Angle()) > -Mth.Pi * 0.5f ? 1f : -1f;
            Vec2 tangent = u.Orthogonal() * sign;
            if (!orbiting && Math.Abs(r - coilR) < 18f) orbiting = true;
            if (orbiting)
            {
                coilT += dt;
                coilR = Mth.Lerp(CoilStart, CoilEnd, Mth.Clamp(coilT / Wait(phase == 3 ? 3.0f : 3.6f), 0f, 1f));
            }
            Vec2 steer = tangent - u * Mth.Clamp((r - coilR) / 22f, -1f, 1f);
            float speed = phase == 3 ? 160f : 138f;
            TurnToward(steer.Angle(), 4.6f, dt);
            MoveHead(pos + facing * speed * dt);
            bool closed = orbiting && coilT >= Wait(phase == 3 ? 3.0f : 3.6f) + 0.3f;
            if (closed || stateT <= 0f) Squeeze(pl);
        }

        void Squeeze(Player pl)
        {
            bool inside = pl.pos.DistanceTo(coilC) < coilR + 6f;
            var z = Blast(coilC, Math.Max(20f, coilR - 13f), 0.85f, 30f, Hot);
            z.onFire = _ =>
            {
                Shake(5f);
                g.Sfx("break", 0.5f, -2f);
                map.bullets.SparkAt(coilC, Bark, 16);
            };
            Go("squeeze", Wait(0.85f) + 0.15f);
            g.Sfx("roar", 0.7f, -2f);
            if (!inside)
            {
                Say("It squeezes nothing");
                stateT += 0.4f;
            }
        }

        // ---- the dive

        void BeginDive()
        {
            divesLeft--;
            Go("divewind", Wait(0.6f));
            g.Sfx("roar", 0.9f, -4f);
            if (!toldDive)
            {
                toldDive = true;
                Say("IT DIVES");
            }
        }

        void GoUnder()
        {
            under = true;
            SetPresent(false);
            unders.Add(new Under { s0 = run, s1 = float.MaxValue });
            AddHole(pos + facing * 6f);
            map.bullets.SparkAt(pos, Earth, 20);
            Shake(3f);
            g.Sfx("chop", 0.5f, -2f);
            Go("under", 0f);
            coilT = 0f;
        }

        void Burrow(float dt, Player pl)
        {
            coilT += dt;
            Vec2 to = pl.pos - pos;
            float d = to.Length();
            if (d > 1f) TurnToward(to.Angle(), 6f, dt);
            float speed = phase == 3 ? 185f : 165f;
            if (d > 6f) MoveHead(pos + facing * Math.Min(speed * dt, d), false);
            float minT = Wait(phase == 3 ? 0.8f : 1.1f);
            if (coilT >= minT && (d < 14f || coilT > 2.6f))
            {
                // it comes up here: never inside a column
                Vec2 p = pos;
                foreach (var c in cols)
                    if (!c.down && p.DistanceTo(c.pos) < 32f) p = c.pos + (p - c.pos).Normalized() * 32f;
                eruptAt = ClampToArena(p, 30f);
                var z = Blast(eruptAt, 38f, 0.85f, 26f, accent);
                z.onFire = _ => Erupt();
                Go("surface", 9f);
            }
        }

        void Erupt()
        {
            if (dying) return;
            MoveHead(eruptAt, false);
            under = false;
            for (int i = 0; i < unders.Count; i++)
                if (unders[i].s1 == float.MaxValue)
                {
                    var u = unders[i];
                    u.s1 = run;
                    unders[i] = u;
                }
            AddHole(pos);
            SetPresent(true);
            PlayHead("erupt", true);
            Shake(6f);
            g.Sfx("break", 0.55f, 0f);
            g.Sfx("roar", 1.1f, -3f);
            map.bullets.SparkAt(pos, Earth, 30);
            Radial(phase == 3 ? 10 : 8, 115f, 9f, 170f, Stone, g.Rnd.Float() * Mth.Tau, 18f);
            var pl = map.player;
            if (pl != null) SetHeading((pl.pos - pos).Angle() + Mth.Pi);
            Go("erupt", Wait(0.75f));
            biteCd = Math.Max(biteCd, 1.2f);
        }

        void AddHole(Vec2 at)
        {
            if (holes.Count >= MaxHoles) holes.RemoveAt(0);
            holes.Add(new Hole { pos = at.Round(), t = 0f });
        }

        // ---- the phases

        protected override void OnPhase(int p)
        {
            // what happens is decided on the next tick of the hunt, not in the middle of a hit
            pendingPhase = p;
            if (p == 2) g.Toast("The Rootwyrm coils and dives now. Watch where the ground heaves.");
            else if (p == 3) g.Toast("The Rootwyrm sheds its tail. The pieces crawl after you, and its sap is burning.");
        }

        void StartPhase(int p)
        {
            if (p == 2)
            {
                Go("roar", 1.3f);
                PlayHead("roar", true);
                specialT = 1.5f;
            }
            else if (p == 3)
            {
                shedLeft = 5;
                shedT = 0.5f;
                Go("shed", 3f);
                PlayHead("roar", true);
                specialT = 3.5f;
            }
        }

        void Shed(float dt, Player pl)
        {
            PlayHead("roar");
            Shake(1.2f);
            shedT -= dt;
            if (shedT <= 0f && shedLeft > 0)
            {
                shedT = 0.36f;
                // the link in front of the bulb lets go
                int k = links.Count - 2;
                if (k >= 3)
                {
                    var l = links[k];
                    links.RemoveAt(k);
                    Vec2 at = l.pos;
                    map.bullets.SparkAt(at + new Vec2(0, -8), Teal, 12);
                    map.bullets.SparkAt(at + new Vec2(0, -8), Bark, 8);
                    g.Sfx("chop", 0.7f, -4f);
                    l.Remove();
                    if (Mines() < MaxMines) Spawn(new WyrmMine(this), at);
                    for (int i = 0; i < links.Count; i++) links[i].index = i;
                    shedLeft--;
                }
                else shedLeft = 0;
            }
            if (shedLeft <= 0 && stateT <= 1.4f)
            {
                if (!toldMines)
                {
                    toldMines = true;
                    Say("SHOOT THE CRAWLING PIECES");
                }
                Go("hunt", 0f);
            }
        }

        void Sap(float dt)
        {
            if (phase < 3 || dying) return;
            var bulb = Bulb;
            if (bulb == null || bulb.removed || bulb.sink > 0.3f || state == "shed") return;
            float s = run - bulb.offset;
            if (s - sapRun < 26f) return;
            sapRun = s;
            if (sap.Count >= MaxSap) return;
            var z = Pool(bulb.pos, 12f, 4.6f, 12f, Fire, 1f, 0.45f);
            z.sprite = "rootwyrm_sap";
            sap.Add(z);
        }

        void Bud(float dt)
        {
            if (phase < 3 || dying || state != "hunt") return;
            budT -= dt;
            if (budT > 0f) return;
            budT = Wait(8f);
            var bulb = Bulb;
            if (bulb == null || bulb.sink > 0.3f || Mines() >= 4) return;
            map.bullets.SparkAt(bulb.pos + new Vec2(0, -8), Teal, 10);
            g.Sfx("spit", 0.7f, -6f);
            Spawn(new WyrmMine(this), bulb.pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * 4f);
        }

        /// A shed piece has reached the player: it bursts after a marked moment.
        public Zone MineBlast(WyrmMine m)
        {
            var z = Blast(m.pos, 32f, 0.9f, 18f, Fire);
            z.follow = m;
            z.onFire = zz =>
            {
                map.bullets.SparkAt(zz.pos + new Vec2(0, -6), Teal, 18);
                map.bullets.SparkAt(zz.pos + new Vec2(0, -6), Fire, 10);
                g.Sfx("break", 1.2f, -4f);
                m.Pop(false);
            };
            return z;
        }

        // ------------------------------------------------------------ being hit

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (via == null)
            {
                if (active && !dying && hittable && stunT <= 0f) { flinchT = 0.18f; sinceHit = 0f; }
                base.TakeDamage(amount, info);
                return;
            }
            // a hit through a link: the numbers float up over the link, not over the head
            Vec2 keep = pos;
            float fl = spr != null ? spr.flash : 0f;
            pos = via.pos + new Vec2(0, 2);
            try { base.TakeDamage(amount, info); }
            finally
            {
                pos = keep;
                if (spr != null) spr.flash = fl;
            }
        }

        protected override float DamageMult(HitInfo info)
        {
            if (via == null) return 1f;
            if (via.soft)
            {
                if (!toldSoft && !info.dot)
                {
                    toldSoft = true;
                    map.bullets.Text(via.pos + new Vec2(0, -46), "SOFT: hits here hurt more", Teal);
                }
                return 1.5f;
            }
            if (!toldPlate && !info.dot && plateTold++ >= 6)
            {
                toldPlate = true;
                map.bullets.Text(via.pos + new Vec2(0, -46), "plated: aim for the glow", Pale);
            }
            return 0.34f;
        }

        // ------------------------------------------------------------ dying

        protected override void OnDying()
        {
            if (lane != null) lane.done = true;
            lane = null;
            under = false;
            foreach (var l in links)
            {
                l.hittable = false;
                if (l.body != null) l.body.enabled = false;
            }
            // whatever was under the floor heaves up into the open to die
            if (under || unders.Count > 0)
            {
                if (under) AddHole(pos);
                foreach (var l in links)
                    if (l.sink > 0.4f) l.rise = 1f;
                unders.Clear();
                under = false;
                SetPresent(false);
                hittable = false;
            }
            PlayHead("death", true);
            riseT = 0f;
        }

        protected override void DyingTick(float dt)
        {
            riseT += dt;
            PlaceLinks();
            foreach (var l in links) l.rise = Math.Max(0f, l.rise - dt * 2.5f);
            // the light goes out of it from the tail to the head
            for (int i = 0; i < links.Count; i++)
            {
                var l = links[links.Count - 1 - i];
                if (!l.dead && riseT > 0.1f + i * 0.11f)
                {
                    l.dead = true;
                    if (l.sink < 0.5f) map.bullets.SparkAt(l.pos + new Vec2(0, -8), l.soft ? Teal : Bark, 5);
                }
            }
        }

        public override void OnDefeated()
        {
            // it lies where it fell, the length of the run, and the roots are already on it
            int v = ((int)MathF.Round(heading / (Mth.Tau / 8f)) % 8 + 8) % 8;
            if (g.Art.HasProp("rootwyrm_remains"))
            {
                var head = new Obstacle("rootwyrm_remains") { frame = v, solid = false };
                head.pos = pos.Round();
                map.Add(head);
            }
            foreach (var l in links)
            {
                if (l.removed) continue;
                if (l.sink < 0.5f)
                {
                    var (name, frame) = l.Sprite(true);
                    if (g.Art.HasProp(name))
                    {
                        var ob = new Obstacle(name) { frame = frame, solid = false };
                        ob.pos = l.pos.Round();
                        map.Add(ob);
                    }
                }
                l.Remove();
            }
        }

        // ------------------------------------------------------------ drawing

        public override void Draw(Frame f)
        {
            var r = f.world;
            var art = g.Art;
            float savedKey = r.key;

            // on the floor: holes, shadows, the mark where the bite will meet stone
            r.layer = Layers.Decal;
            r.key = 0;
            foreach (var h in holes)
            {
                int fr = h.t < 2.5f || LinksNear(h.pos) ? 0 : h.t < 5f ? 1 : 2;
                r.Prop("rootwyrm_hole", h.pos.x, h.pos.y, fr);
            }
            if (state == "sleep" || state == "rise") DrawRidge(f);
            foreach (var l in links)
                if (!l.removed && l.sink < 0.6f) Shadow(r, l.pos, l.bulb ? 13f : 12f - l.scale);
            if (hittable && !under) Shadow(r, pos, 15f);
            if (state == "aim" && biteCol != null)
            {
                // where the teeth will go in
                bool on = (int)(clock * 10f) % 2 == 0;
                Vec2 m = biteFrom + biteDir * (biteLen + HeadR * 0.8f);
                r.Disc(m.x, m.y, 9f, 9f, (on ? Gold : Hot).WithA(0.55f));
            }
            if (under && state != "surface")
            {
                r.layer = Layers.Sorted;
                r.key = pos.y;
                int fr = (int)(clock * 9f) % 3;
                r.Prop("rootwyrm_mound", MathF.Round(pos.x), MathF.Round(pos.y), fr);
            }

            // the body, from the tail forward, each link sorted at its own place
            for (int i = links.Count - 1; i >= 0; i--)
            {
                var l = links[i];
                if (l.removed || l.sink >= 0.98f) continue;
                DrawLink(f, l);
            }

            // the head
            if (!under && spr != null && state != "sleep")
            {
                r.layer = Layers.Sorted;
                r.key = pos.y + 0.5f;
                Vec2 back = Vec2.Zero;
                if (state == "aim") back = -facing * 4f;
                float jx = stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;
                if (state == "roar" || state == "shed") jx += MathF.Round(MathF.Sin(clock * 37f));
                spr.Draw(r, pos, back.x + jx, back.y);
                f.Light(pos + new Vec2(0, -18), Rgba.Hex("f2a53c"), 26f, 0.18f);
            }
            if (state == "sleep")
            {
                r.layer = Layers.Sorted;
                r.key = pos.y;
                r.Prop("rootwyrm_mound", MathF.Round(pos.x), MathF.Round(pos.y), 0);
            }
            // sap light
            foreach (var l in links)
                if (!l.removed && l.soft && l.sink < 0.5f && !l.dead)
                    f.Light(l.pos + new Vec2(0, -14), Teal, 34f + 10f * l.swell, 0.30f + 0.08f * MathF.Sin(clock * 3f + l.index) + 0.3f * l.swell);
            r.layer = Layers.Sorted;
            r.key = savedKey;
            if (stunT > 0f && !under) DrawStun(f);
        }

        bool LinksNear(Vec2 p)
        {
            foreach (var l in links)
                if (!l.removed && l.sink > 0.02f && l.sink < 0.99f && l.pos.DistanceSqTo(p) < 30f * 30f) return true;
            return under;
        }

        void Shadow(RenderList r, Vec2 p, float half)
        {
            float h = MathF.Round(half * 0.4f);
            r.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = MathF.Round(p.x - half), y = MathF.Round(p.y - h + 1), w = half * 2, h = h * 2, tint = Rgba.White });
        }

        void DrawRidge(Frame f)
        {
            // asleep, only the ridge of its back shows: furrowed loam along where it lies
            var r = f.world;
            foreach (var l in links)
            {
                if (l.removed || l.rise <= 0.01f && state == "rise") continue;
                r.Prop("rootwyrm_rim", MathF.Round(l.pos.x), MathF.Round(l.pos.y) + 4, l.index % 2);
            }
        }

        void DrawLink(Frame f, WyrmLink l)
        {
            var r = f.world;
            var (name, frame) = l.Sprite(false);
            Vec2 p = l.pos.Round();
            r.layer = Layers.Sorted;
            r.key = p.y;
            float sink = l.sink;
            float dy = MathF.Round(sink * 18f);
            // a link that is not moving still breathes: a slow wave runs down the body
            if (sink <= 0f && state != "sleep") dy += MathF.Round(MathF.Sin(clock * 3.2f - l.index * 0.7f) * 0.6f);
            if (sink > 0.01f) r.SetClip(new RectF(p.x - 40f, p.y - 90f, 80f, 90f + 3f));
            var art = g.Art.Prop(name);
            fr(r, name, p.x, p.y + dy, frame, l.flash > 0f);
            if (sink > 0.01f) r.ClearClip();
            if (sink > 0.05f && sink < 0.98f)
            {
                r.key = p.y + 1f;
                r.Prop("rootwyrm_rim", p.x, p.y + 4f, l.index % 2);
            }
        }

        void fr(RenderList r, string name, float x, float y, int frame, bool flash)
        {
            var p = g.Art.Prop(name);
            frame = Mth.Clamp(frame, 0, p.frames - 1);
            var q = new Quad { sheet = g.Art.Props, sx = p.x + p.w * frame, sy = p.y, sw = p.w, sh = p.h, x = x, y = y, px = p.ox, py = p.oy, w = p.w, h = p.h, tint = Rgba.White };
            if (flash) q.flash = new Rgba(1, 1, 1, 0.8f);
            r.Add(q);
        }

        public override Vec2 CameraLean(Player pl)
        {
            Vec2 at = under ? pos : BodyCenter();
            Vec2 d = (at - pl.pos) * 0.2f;
            float len = d.Length();
            return len > 36f ? d * (36f / len) : d;
        }
    }

    /// One link of the Rootwyrm's body. It stands where the path puts it, is solid to
    /// feet, rolls and bullets alike (a wall), and passes hits on to the wyrm.
    public sealed class WyrmLink : BossPart
    {
        public int index, scale;
        public bool soft, bulb, dead;
        public float offset, yaw, sink, rise, swell;

        public WyrmLink(RootwyrmBoss owner) : base(owner)
        {
            solid = true;
        }

        public override float DrawExtent => 60f;

        public override void Start()
        {
            hitRadius = radius;
            // solid like the world (rolls do not pass) and hittable like an enemy
            body = Collider.Circle(pos.x, pos.y - height, radius, Collider.World | Collider.Enemy, this);
            map.physics.AddDynamic(body);
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            var w = owner as RootwyrmBoss;
            if (w == null || sink >= 0.5f) return;
            w.via = this;
            try { base.TakeDamage(amount, info); }
            finally { w.via = null; }
        }

        /// The prop and frame for this link at its heading.
        public (string, int) Sprite(bool asDead)
        {
            float deg = yaw * 180f / MathF.PI;
            int k = ((int)MathF.Round(deg / 22.5f) % 16 + 16) % 16;
            string baseName;
            if (asDead || dead) baseName = bulb ? "rootwyrm_dead_bulb" : soft ? "rootwyrm_dead_soft" : scale == 2 ? "rootwyrm_dead_c" : scale == 1 ? "rootwyrm_dead_b" : "rootwyrm_dead_a";
            else if (bulb) baseName = "rootwyrm_bulb";
            else if (soft)
            {
                var o = owner;
                float pulse = MathF.Sin((o != null ? (float)o.g.Clock : 0f) * 3f + index);
                baseName = swell > 0.3f ? "rootwyrm_soft_c" : pulse > 0.2f ? "rootwyrm_soft_b" : "rootwyrm_soft_a";
            }
            else baseName = scale == 2 ? "rootwyrm_seg_c" : scale == 1 ? "rootwyrm_seg_b" : "rootwyrm_seg_a";
            return (baseName + "_" + (k / 8), k % 8);
        }

        public override void Draw(Frame f) { }      // the wyrm draws its body itself, in order
    }

    /// A link the Rootwyrm has let go of. It walks after the player on its root hairs and,
    /// once close, bursts after a marked moment. Shot first, it only falls apart.
    public sealed class WyrmMine : Entity, IFoe
    {
        public float Hp => hp;
        public float MaxHp => maxHp;
        public bool IsBoss => false;
        public bool IsElite => false;
        public float Armor => 0f;

        readonly RootwyrmBoss owner;
        float hp, maxHp, age, flash;
        Zone blast;
        bool popped;

        public WyrmMine(RootwyrmBoss owner)
        {
            this.owner = owner;
            hittable = true;
            isEnemy = true;
            steps = true;
            hitRadius = 9f;
        }

        public override float DrawExtent => 40f;

        public override void Start()
        {
            maxHp = hp = 46f * owner.floor.Diff.enemyHp;
            body = Collider.Circle(pos.x, pos.y - 4f, 7f, Collider.Enemy, this);
            map.physics.AddDynamic(body);
        }

        public override void Step(float dt)
        {
            age += dt;
            flash = Math.Max(0f, flash - dt);
            if (popped || owner.removed || owner.dying) return;
            var pl = map.player;
            if (pl == null || pl.dead) return;
            if (blast != null)
            {
                if (blast.done && !popped) Pop(false);
                return;
            }
            Vec2 to = pl.pos - pos;
            float d = to.Length();
            if (age > 0.6f && d < 30f)
            {
                blast = owner.MineBlast(this);
                return;
            }
            if (age < 0.6f || d < 1f) return;
            Vec2 c = map.physics.Move(new Vec2(body.x, body.y), body.r, to / d * 30f * dt, Collider.Solid, body, out _);
            body.x = c.x;
            body.y = c.y;
            pos = c + new Vec2(0, 4f);
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (popped || removed) return;
            hp -= amount;
            flash = 0.08f;
            map.bullets.Text(pos + new Vec2(0, -26), Mth.RoundToInt(Math.Max(1f, amount)).ToString(), Rgba.Hex("fbf9f2"));
            if (hp <= 0f) map.Defer(() => Pop(true));
        }

        /// It comes apart: shot (no harm done) or after bursting.
        public void Pop(bool shot)
        {
            if (popped || removed) return;
            popped = true;
            if (blast != null && !blast.fired) blast.done = true;
            map.bullets.SparkAt(pos + new Vec2(0, -6), Rgba.Hex("a8784a"), 10);
            if (shot)
            {
                map.bullets.SparkAt(pos + new Vec2(0, -6), Rgba.Hex("4fc7b4"), 6);
                g.Sfx("hit", 1.3f, -6f);
                g.EnemiesKilled++;
                if (g.Run != null) g.Run.kills++;
            }
            Remove();
        }

        public override void Draw(Frame f)
        {
            int fr = blast != null ? 4 + (int)(age * 10f) % 2 : (int)(age * 8f) % 4;
            var p = g.Art.Prop("rootwyrm_mine");
            var q = new Quad { sheet = g.Art.Props, sx = p.x + p.w * fr, sy = p.y, sw = p.w, sh = p.h, x = MathF.Round(pos.x), y = MathF.Round(pos.y), px = p.ox, py = p.oy, w = p.w, h = p.h, tint = Rgba.White };
            if (flash > 0f) q.flash = new Rgba(1, 1, 1, 0.8f);
            f.world.Add(q);
            if (blast != null) f.Light(pos + new Vec2(0, -8), Rgba.Hex("4fc7b4"), 26f, 0.4f);
        }
    }
}
