// The Millpond Leech, What the Wheel Brought Up: a barrel-thick leech with a
// ring mouth of rootglass and the broken paddles of the mill wheel lodged in
// its back, in a mill yard with three stone-kerbed ponds.
//
// The idea: it comes up where the rings are. It lives in the water and only
// comes onto land to feed. Rings spread on a pond, it stands up out of it,
// follows the player with its head, and throws itself along a marked lane
// (the lane turns red when it has stopped following). A lunge that connects
// latches on and drinks until the player rolls free. If it misses, it feeds
// another way: it opens its mouth and breathes in, everyone in front of it
// or beside it is dragged toward the mouth, and then it spits what it
// swallowed. Then it has to get back: it loops across the yard to the
// nearest water like any leech and goes in head first. Water slows whoever
// wades in it.
//
// Phase 1 "Feeding":    one lunge a sortie, then the breath and the spit.
// Phase 2 "Spawn":      at 62% leechlings wriggle out of the ponds (never
//                       more than five). It lunges twice, the second time
//                       from the ground, and a lunge leaves slime that slows.
// Phase 3 "High water": at 30% the ponds come over their kerbs, step by
//                       marked step, until the yard is mostly water, and it
//                       can come up from any of it. Three lunges a sortie: one
//                       that ends in the wet carries straight on under it and
//                       comes up again nearby. It breathes in harder.
//
// The opening: the mouth, wide open while it breathes in. Hits from the front
// do 1.8x, and enough of them in one breath make it choke: stunned and
// beached, belly up, for three seconds.
//
// Built on BossBase like every other boss. The ponds are a helper entity at
// the bottom of this file.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class LeechBoss : BossBase
    {
        /// How far the water of a pond reaches at each stage of the flood.
        public static readonly float[] WaterR = { 46f, 64f, 82f, 100f };
        public const string LingId = "leechling";
        public const float Wade = 0.62f;
        const int MaxLings = 5, MaxSlime = 18;
        const float LaneW = 38f;
        const float ChokeAt = 0.11f;       // how much of its health has to go down its throat in one breath
        const float SpitArc = 64f;          // degrees
        const float WashSpeed = 112f, WashReach = 176f;
        const float Reach = 58f;            // the mouth, ahead of the ground point, when it lies or lunges
        static readonly int[] Stride = { 14, 14, 12, 12, 12 };      // how far each frame of the looping walk carries it

        static readonly Rgba Teal = Rgba.Hex("4fc7b4"), Gold = Rgba.Hex("f7d16d"), Blood = Rgba.Hex("b23a48"), Hot = Rgba.Hex("e0553a");
        static readonly Rgba Pond = Rgba.Hex("72a09e"), Foam = Rgba.Hex("c9e4dc"), Slime = Rgba.Hex("7d8440");
        static readonly Rgba Bone = Rgba.Hex("d9d2b8"), Chaff = Rgba.Hex("b5a26a"), Murk = Rgba.Hex("4d7478");

        struct Splash { public Vec2 pos; public float t; }
        struct Smear { public Vec2 pos; public float t; public int kind; public bool flip; }
        struct Hatch { public LeechPond pond; public float t; public Vec2 at; }
        struct Wash { public Vec2 pos; public float r; public bool hit; }

        readonly List<LeechPond> ponds = new List<LeechPond>();
        readonly List<Splash> splashes = new List<Splash>();
        readonly List<Smear> slime = new List<Smear>();
        readonly List<Hatch> hatching = new List<Hatch>();
        readonly List<Wash> washes = new List<Wash>();
        BossPart headPart, tailPart;
        LeechPond home, lastPond;
        public bool shown;                  // above the water: solid and hittable
        Vec2 spot, dir = Vec2.Right, hold, spitDir = Vec2.Right, dieSlide;
        Zone laneZone, latchZone;
        bool aimWet, locked, caught, feed, fed, chokeNow, mouthTold, toldLatch, toldInhale, toldRise, toldChoke;
        int sortie, lungesLeft, spitLeft, lastFrame, floodStage;
        float lungeLen, lungeGone, trailD, aimLock, spitT, choke, floodT, flinchT, sinceHit = 9f, glow, drinkT, breathT, breathLeft, behindT;

        public LeechBoss()
        {
            bodyY = 12f;
            bodyR = 20f;
        }

        protected override float TextHeight => 84f;
        float FaceSign => spr != null && spr.flip ? -1f : 1f;
        bool MouthOpen => state == "gape" || state == "inhale";

        // ------------------------------------------------------------ the mill yard

        protected override void OnStart()
        {
            // it starts the fight under the water
            SetPresent(false);
        }

        public override void BuildArena()
        {
            Vec2 c = ArenaCenter;
            // three ponds: the wheel pond at the head of the yard, and two it feeds
            Vec2[] at = { new Vec2(0, -108), new Vec2(-192, 56), new Vec2(192, 48) };
            for (int i = 0; i < at.Length; i++)
            {
                var p = new LeechPond { pos = (c + at[i]).Round(), index = i, maxStage = i == 0 ? 2 : 3 };
                map.AddNow(p);
                ponds.Add(p);
                // The wading ground. A ring zone as wide as its own radius covers the whole
                // disc and draws nothing but a few dots in the water's own colour.
                p.zone = map.zones.Add(new Zone { shape = ZoneShape.Ring, pos = p.pos, warn = 0f, live = 1e9f, slow = Wade, tag = "pond" });
                p.SyncZone();
            }
            // it lies up in the pond nearest the way in, where its shadow can be seen from the gap in the fence
            home = lastPond = ponds[1];
            Teleport(home.pos);
            spot = home.pos;

            // the mill: one wall of it, across the head of the yard, and the wheel standing in the top pond
            Vec2 top = ponds[0].pos;
            var wall = new Obstacle("leech_wall") { w = 138f, h = 34f, footY = -17f, group = "mill", chip = Rgba.Hex("8a8c86") };
            wall.pos = new Vec2(top.x - 8f, top.y - 51f);
            map.AddNow(wall);
            var wheel = new Obstacle("leech_wheel") { r = 13f, footY = -3f, blocksShots = false, group = "mill", chip = Rgba.Hex("84705a") };
            wheel.pos = new Vec2(top.x + 18f, top.y - 24f);
            map.AddNow(wheel);

            // what a mill leaves lying about, kept to the edges of the yard
            Furniture("leech_stone_up", c + new Vec2(-274, -164), false, 22f, 8f, -4f, true);
            Furniture("leech_sacks", c + new Vec2(-242, -172), false, 30f, 9f, -5f, false);
            Furniture("leech_sacks", c + new Vec2(252, -172), true, 30f, 9f, -5f, false);
            Furniture("leech_stone_flat", c + new Vec2(272, 168), false, 30f, 12f, -7f, false);
            Furniture("leech_stone_flat", c + new Vec2(-128, -170), true, 30f, 12f, -7f, false);
            Furniture("leech_post", ponds[1].pos + new Vec2(-58, -26), false, 5f, 4f, -2f, false);
            Furniture("leech_post", ponds[2].pos + new Vec2(60, -20), true, 5f, 4f, -2f, false);
            map.AddDecor("leech_boards", ponds[1].pos + new Vec2(-74, 8), false, true);
            map.AddDecor("leech_boards", ponds[2].pos + new Vec2(76, 14), true, true);
            map.AddDecor("cart", c + new Vec2(272, -140), true);
            map.AddDecor("rbarrel", c + new Vec2(-286, 166));
            map.AddDecor("rbarrel", c + new Vec2(-272, 174));

            // reeds along the kerbs, puddles where the yard holds water
            Vec2[] reed = { new Vec2(46, -34), new Vec2(-40, 40), new Vec2(52, 22), new Vec2(-52, -18) };
            for (int i = 0; i < ponds.Count; i++)
                for (int k = 0; k < reed.Length; k++)
                {
                    if (i == 0 && reed[k].y < 0f) continue;       // the mill stands there
                    if ((i + k) % 4 == 3) continue;
                    map.AddDecor("leech_reeds_" + (i + k) % 2, ponds[i].pos + reed[k] + floor.Jitter(3f), (i + k) % 3 == 0);
                }
            Vec2[] wet = { new Vec2(-80, 150), new Vec2(40, 60), new Vec2(-30, -20), new Vec2(120, -110), new Vec2(-200, -80), new Vec2(232, 130), new Vec2(-10, 160), new Vec2(96, 170) };
            for (int i = 0; i < wet.Length; i++)
                map.AddDecor("puddle", c + wet[i] + floor.Jitter(8f), i % 2 == 0, true);
            map.AddDecor("planks", c + new Vec2(-190, -150), false, true);
            map.AddDecor("planks", c + new Vec2(150, 162), true, true);
            map.AddDecor("bones", c + new Vec2(-250, 90), false, true);
            map.AddDecor("bones", c + new Vec2(84, -40), true, true);
        }

        void Furniture(string prop, Vec2 at, bool flip, float w, float h, float footY, bool blocksShots)
        {
            var o = new Obstacle(prop) { flip = flip, w = w, h = h, footY = footY, blocksShots = blocksShots, group = "mill", chip = Rgba.Hex("8a8c86") };
            o.pos = at.Round();
            map.AddNow(o);
        }

        // ------------------------------------------------------------ water

        /// The pond whose water covers this point, if any.
        LeechPond WaterAt(Vec2 p, float margin = 0f)
        {
            foreach (var q in ponds)
                if (q.Holds(p, margin)) return q;
            return null;
        }

        LeechPond NearestPond(Vec2 p)
        {
            LeechPond best = ponds[0];
            float bestD = float.MaxValue;
            foreach (var q in ponds)
            {
                float d = p.DistanceTo(q.pos) - q.Radius;
                if (d < bestD)
                {
                    bestD = d;
                    best = q;
                }
            }
            return best;
        }

        void AddSplash(Vec2 at)
        {
            if (splashes.Count >= 12) splashes.RemoveAt(0);
            splashes.Add(new Splash { pos = at });
        }

        // ------------------------------------------------------------ small helpers

        void Play(string anim, bool restart = false) { if (spr != null) spr.Play(anim, restart); }

        void FaceX(float dx)
        {
            if (Math.Abs(dx) < 4f) return;
            Face(new Vec2(dx, 0f));
        }

        /// Where its ground point may be: clear of the fence by the length of its own front end,
        /// so the mouth never ends up through the rails.
        bool Kept(Vec2 p)
        {
            var b = ArenaBox;
            return p.x >= b.x + 62f && p.x <= b.Right - 62f && p.y >= b.y + 46f && p.y <= b.Bottom - 14f;
        }

        Vec2 Keep(Vec2 p)
        {
            var b = ArenaBox;
            return new Vec2(Mth.Clamp(p.x, b.x + 62f, b.Right - 62f), Mth.Clamp(p.y, b.y + 46f, b.Bottom - 14f));
        }

        /// Above the water (solid, hittable) or under it.
        void SetShown(bool on)
        {
            shown = on;
            SetPresent(on);
            SyncParts();
        }

        /// It is far longer than one circle: the head and the tail are hittable pieces
        /// that follow the body and pass their hits on. Where they sit depends on how it lies.
        void SyncParts()
        {
            float s = FaceSign;
            bool flying = state == "lunge" || state == "dive";
            bool standing = state == "surface" || (state == "aim" && aimWet);
            // while it is in the air nothing of it is in the way: it must not shove anyone along
            if (body != null) body.enabled = shown && !dying && !flying;
            float reach = state == "aim" ? 18f : state == "crawl" ? 30f : 38f;
            SyncPart(headPart, pos + new Vec2(s * (standing ? 16f : reach), 0f), shown && !flying);
            SyncPart(tailPart, pos + new Vec2(-s * (state == "crawl" ? 28f : 38f), 0f), shown && !flying && !standing);
        }

        void SyncPart(BossPart part, Vec2 at, bool on)
        {
            if (part == null || part.removed) return;
            part.MoveTo(at);
            part.hittable = on && !dying;
            // A piece that lands on the player would shove them (through a fence, in the worst
            // case), so one the player is standing in is not solid until they have stepped out.
            var pl = map.player;
            bool onPlayer = pl != null && pl.Center().DistanceTo(at + new Vec2(0, -part.height)) < part.radius + 7f;
            if (part.body != null) part.body.enabled = on && !dying && !onPlayer;
        }

        /// It is about to be solid, possibly where the player is standing. Two bodies in one
        /// place are pushed apart whichever way is shortest, so the player is stepped out to
        /// the nearest clear spot inside the yard first.
        void MakeRoom(Player pl)
        {
            Vec2 c = pos + new Vec2(0, -bodyY);
            float need = bodyR + 7f;
            Vec2 pc = pl.Center();
            if (pc.DistanceTo(c) >= need) return;
            var box = ArenaBox.Grow(-6f);
            Vec2 best = pc;
            float bestD = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                Vec2 at = c + Vec2.FromAngle(i * Mth.Tau / 16f) * need;
                if (!box.Contains(at) || map.physics.Blocked(at, 5f, Collider.Solid)) continue;
                float d = at.DistanceSqTo(pc);
                if (d < bestD)
                {
                    bestD = d;
                    best = at;
                }
            }
            if (bestD < float.MaxValue) pl.Teleport(best + new Vec2(0, 4));
        }

        /// While the fight lasts the fence holds: anyone squeezed through it by a body
        /// landing on them is set back just inside.
        void HoldTheFence()
        {
            var pl = map.player;
            if (pl == null || pl.dead) return;
            var b = ArenaBox;
            float x0 = b.x - 4.5f, x1 = b.Right - 3.5f, y0 = b.y + 0.5f, y1 = b.Bottom + 9.5f;
            Vec2 p = pl.pos;
            if (p.x >= x0 - 2f && p.x <= x1 + 2f && p.y >= y0 - 2f && p.y <= y1 + 2f) return;
            pl.Teleport(new Vec2(Mth.Clamp(p.x, x0 + 2f, x1 - 2f), Mth.Clamp(p.y, y0 + 2f, y1 - 2f)));
        }

        int Lings()
        {
            int n = hatching.Count;
            foreach (var e in map.entities)
                if (!e.removed && e is Enemy en && en.enemyId == LingId) n++;
            return n;
        }

        // ------------------------------------------------------------ the fight

        public override void Activate()
        {
            base.Activate();
            headPart = Spawn(new BossPart(this) { radius = 14f, height = 10f }, pos);
            tailPart = Spawn(new BossPart(this) { radius = 12f, height = 9f }, pos);
            headPart.hittable = tailPart.hittable = false;
            sortie = 0;
            NewSortie();
            // flat as slate, for as long as it takes to read its name
            Go("under", 2.2f);
        }

        protected override void Tick(float dt)
        {
            if (spr != null) spr.Step(dt, state == "crawl" && phase == 3 ? 1.25f : 1f);
            flinchT = Math.Max(0f, flinchT - dt);
            sinceHit += dt;
            HoldTheFence();
            Animate();
            SyncParts();
            float want = state == "aim" || state == "lunge" ? 0.22f : MouthOpen ? 0.30f : state == "latch" ? 0.18f : 0.08f;
            if (phase == 3) want += 0.05f;
            glow = Mth.Lerp(glow, shown ? want : 0f, Math.Min(1f, 6f * dt));
            for (int i = splashes.Count - 1; i >= 0; i--)
            {
                var s = splashes[i];
                s.t += dt;
                if (s.t >= 0.42f) splashes.RemoveAt(i);
                else splashes[i] = s;
            }
            for (int i = slime.Count - 1; i >= 0; i--)
            {
                var m = slime[i];
                m.t += dt;
                if (m.t >= 8f) slime.RemoveAt(i);
                else slime[i] = m;
            }
            // The wash it sends out when it comes up through high water: a ring that rolls
            // across the water and knocks whoever is wading in it. Dry ground is out of it.
            for (int i = washes.Count - 1; i >= 0; i--)
            {
                var w = washes[i];
                w.r += WashSpeed * dt;
                var pl = map.player;
                if (!w.hit && pl != null && pl.invuln <= 0f && pl.rollT <= 0f && Math.Abs(pl.pos.DistanceTo(w.pos) - w.r) < 7f && WaterAt(pl.pos, 3f) != null)
                {
                    w.hit = true;
                    pl.TakeDamage(Dmg(10f), new HitInfo { hasDir = true, dir = (pl.pos - w.pos).Normalized() });
                }
                if (w.r >= WashReach) washes.RemoveAt(i);
                else washes[i] = w;
            }
            // leechlings on their way out of the water
            for (int i = hatching.Count - 1; i >= 0; i--)
            {
                var h = hatching[i];
                h.t -= dt;
                if (h.t > 0f)
                {
                    hatching[i] = h;
                    continue;
                }
                hatching.RemoveAt(i);
                Summon(LingId, h.at);
                AddSplash(h.at);
                g.Sfx("spit", 1.5f, -8f);
            }
            // high water: the ponds come up one marked step at a time
            if (phase == 3 && floodStage < 3 && !dying)
            {
                floodT -= dt;
                if (floodT <= 0f)
                {
                    floodStage++;
                    floodT = 3.4f;
                    foreach (var q in ponds) q.RiseTo(Math.Min(floodStage, q.maxStage), Wait(1.4f));
                    g.Sfx("gate", 0.6f, -4f);
                    if (!toldRise)
                    {
                        toldRise = true;
                        var pl = map.player;
                        if (pl != null) map.bullets.Text(pl.pos + new Vec2(0, -52), "THE WATER IS RISING", Foam);
                    }
                }
            }
        }

        void Animate()
        {
            if (spr == null) return;
            string a = "idle";
            switch (state)
            {
                case "surface": a = "surface"; break;
                case "aim": a = aimWet ? "rear_w" : "rear"; break;
                case "lunge": a = "lunge"; break;
                case "latch": a = "latch"; break;
                case "reel": a = "hit"; break;
                case "gape": a = "gape"; break;
                case "inhale": a = "inhale"; break;
                case "swell": a = "swell"; break;
                case "spit": a = "spit"; break;
                case "crawl": a = "crawl"; break;
                case "dive": a = "dive"; break;
                case "stunned": a = "choke"; break;
                default: a = flinchT > 0f ? "hit" : "idle"; break;
            }
            spr.Play(a);
        }

        protected override void Fight(float dt, Player pl)
        {
            stateT -= dt;
            // it cannot be staggered while it is standing in the water or in the air
            breakable = shown && state != "surface" && state != "dive" && state != "lunge" && !(state == "aim" && aimWet);
            if (chokeNow)
            {
                chokeNow = false;
                if (MouthOpen)
                {
                    Choke();
                    return;
                }
            }
            switch (state)
            {
                case "under":
                    if (stateT <= 0f) BeginRipple(pl);
                    break;
                case "ripple":
                    if (stateT <= 0f) Surface(pl);
                    break;
                case "surface":
                    if (stateT <= 0f) BeginAim(pl, true);
                    break;
                case "aim":
                    // it follows the player with its head until it has made up its mind:
                    // then the lane stops moving and turns the colour of a thing about to happen
                    if (stateT > aimLock) Aim(pl);
                    else if (!locked)
                    {
                        locked = true;
                        if (laneZone != null) laneZone.color = Hot;
                        g.Sfx("swing", 1.5f, -5f);
                    }
                    if (stateT <= 0f) StartLunge();
                    break;
                case "lunge":
                    Lunge(dt, pl);
                    break;
                case "latch":
                    Drink(dt, pl);
                    break;
                case "reel":
                    if (stateT <= 0f) Go("rest", 0.3f);
                    break;
                case "rest":
                    if (lungesLeft <= 0 || stateT < 0.2f) FaceX(pl.pos.x - pos.x);
                    if (stateT <= 0f) AfterRest(pl);
                    break;
                case "gape":
                    if (stateT <= 0f)
                    {
                        Go("inhale", breathLeft);
                        breathT = 0f;
                        behindT = 0f;
                    }
                    break;
                case "inhale":
                    Inhale(dt, pl);
                    break;
                case "swell":
                    AimSpit(pl, 2.4f * dt);
                    if (stateT <= 0f) BeginSpit();
                    break;
                case "spit":
                    spitT -= dt;
                    AimSpit(pl, 1.5f * dt);
                    if (spitLeft > 0 && spitT <= 0f)
                    {
                        Volley();
                        spitLeft--;
                        spitT = 0.27f;
                    }
                    if (stateT <= 0f)
                    {
                        fed = true;
                        Go("rest", phase == 3 ? 0.8f : 1.1f);
                    }
                    break;
                case "crawl":
                    Crawl(pl);
                    break;
                case "dive":
                    if (stateT <= 0f)
                    {
                        NewSortie();
                        GoUnder(phase == 1 ? 1.3f : phase == 2 ? 1.0f : 0.7f);
                    }
                    break;
                default:
                    if (stateT <= 0f) Go("rest", 0.4f);
                    break;
            }
            // the picture follows the state in the same tick, not one behind it
            Animate();
            SyncParts();
        }

        /// What it means to do the next time it comes up.
        void NewSortie()
        {
            sortie++;
            fed = false;
            feed = true;
            lungesLeft = phase;
        }

        void AfterRest(Player pl)
        {
            if (lungesLeft > 0) BeginAim(pl, false);
            else if (feed && !fed) BeginGape(pl);
            else BeginCrawl();
        }

        // ---- under, and up

        void GoUnder(float seconds)
        {
            SetShown(false);
            Go("under", seconds);
        }

        /// Choose where to come up: the pond that gives the best run at the player
        /// (level with them, a lunge away, in sight), or in high water any wet ground near them.
        void PickSpot(Player pl)
        {
            if (phase >= 3 && WetSpot(pl)) return;
            LeechPond best = ponds[0];
            float bestScore = float.MaxValue;
            foreach (var q in ponds)
            {
                Vec2 to = pl.pos - q.pos;
                float d = to.Length();
                float steep = Math.Abs(to.y) / Math.Max(1f, Math.Abs(to.x));
                float score = Math.Max(0f, steep - 0.6f) * 150f + Math.Abs(d - 170f) * 0.5f + g.Rnd.Range(0f, 40f);
                if (q == lastPond) score += 50f;
                if (d < 56f) score += 120f;
                if (Math.Abs(to.x) > 230f || to.y > 126f || to.y < -140f) score += 160f;     // out of sight
                if (score < bestScore)
                {
                    bestScore = score;
                    best = q;
                }
            }
            home = lastPond = best;
            float sx = pl.pos.x >= home.pos.x ? 1f : -1f;
            spot = (home.pos + new Vec2(sx * 22f, Mth.Clamp((pl.pos.y - home.pos.y) * 0.3f, -14f, 14f))).Round();
            Teleport(spot);
        }

        bool WetSpot(Player pl)
        {
            for (int i = 0; i < 18; i++)
            {
                float side = g.Rnd.Chance(0.5f) ? 1f : -1f;
                Vec2 at = pl.pos + new Vec2(side * g.Rnd.Range(105f, 170f), g.Rnd.Range(-44f, 44f));
                var q = WaterAt(at, 22f);
                if (q == null || !Kept(at) || map.physics.Blocked(at + new Vec2(0, -bodyY), bodyR, Collider.Solid)) continue;
                home = lastPond = q;
                spot = at.Round();
                Teleport(spot);
                return true;
            }
            return false;
        }

        void BeginRipple(Player pl)
        {
            PickSpot(pl);
            float warn = phase == 1 ? 1.15f : phase == 2 ? 1.0f : 0.8f;
            home.Ripple(spot, Wait(warn) + 0.25f);
            Blast(spot + new Vec2(0, -2), 30f, warn, 16f, Pond);
            Go("ripple", Wait(warn));
            g.Sfx("roll", 0.45f, -6f);
        }

        void Surface(Player pl)
        {
            Teleport(spot);
            FaceX(pl.pos.x - pos.x);
            MakeRoom(pl);
            SetShown(true);
            Play("surface", true);
            Go("surface", spr != null ? spr.Length("surface") : 0.4f);
            AddSplash(pos + new Vec2(0, 2));
            map.bullets.SparkAt(pos + new Vec2(0, -10), Pond, 16);
            Shake(4f);
            g.Sfx("break", 0.6f, -2f);
            g.Sfx("roar", 1.3f, -5f);
            if (phase == 3 && washes.Count < 4) washes.Add(new Wash { pos = spot, r = 22f });
        }

        // ---- the lunge

        void BeginAim(Player pl, bool wet)
        {
            aimWet = wet;
            float warn = wet ? (phase == 1 ? 0.95f : phase == 2 ? 0.85f : 0.72f) : (phase == 3 ? 0.70f : 0.80f);
            Aim(pl);
            Vec2 o = pos + new Vec2(0, -6);
            laneZone = Lane(o + dir * 18f, o + dir * (lungeLen + Reach + 6f), LaneW, warn, def.damage);
            // the lane only warns: the mouth itself does the hurting
            laneZone.onFire = z => { z.damage = 0f; z.done = true; };
            Go("aim", Wait(warn));
            aimLock = Wait(0.42f);
            locked = false;
            g.Sfx("roar", 1.6f, -8f);
        }

        /// Point the lunge. It only ever throws itself along its own length, so the lane
        /// leans up or down no further than a body lying on its side can.
        void Aim(Player pl)
        {
            // it strikes at where its prey is going, not where it is
            Vec2 d = pl.pos + pl.velocity * 0.3f - pos;
            float sx = Math.Abs(d.x) > 8f ? Math.Sign(d.x) : FaceSign;
            float ax = Math.Max(Math.Abs(d.x), 40f);
            dir = new Vec2(sx * ax, Mth.Clamp(d.y, -0.62f * ax, 0.62f * ax)).Normalized();
            Face(dir);
            float len = Mth.Clamp(d.Length() + 46f, 150f, phase == 1 ? 250f : 270f);
            // not through the fence, and not through the mill
            for (int i = 0; i < 26 && len > 70f; i++)
            {
                if (Kept(pos + dir * len) && ClearRun(len)) break;
                len -= 10f;
            }
            lungeLen = len;
            if (laneZone != null && !laneZone.fired && !laneZone.done)
            {
                Vec2 o = pos + new Vec2(0, -6);
                laneZone.pos = o + dir * 18f;
                laneZone.to = o + dir * (lungeLen + Reach + 6f);
            }
        }

        /// Nothing solid along the lunge: it does not go through the mill or the millstones.
        bool ClearRun(float len)
        {
            for (float d = 40f; d <= len + 40f; d += 20f)
                if (map.physics.Blocked(pos + dir * d + new Vec2(0, -bodyY), 14f, Collider.Solid)) return false;
            return true;
        }

        void StartLunge()
        {
            Go("lunge", 2f);
            caught = false;
            trailD = 0f;
            // it throws its whole length forward: the tail leaves from where it stood
            float head = Math.Min(46f, lungeLen * 0.4f);
            Teleport(pos + dir * head);
            lungeGone = head;
            if (aimWet) AddSplash(pos - dir * 40f + new Vec2(0, 2));
            g.Sfx("swing", 0.55f, -2f);
            g.Sfx("roar", 1.5f, -8f);
        }

        void Lunge(float dt, Player pl)
        {
            float speed = phase == 1 ? 400f : phase == 2 ? 430f : 460f;
            float step = Math.Min(speed * dt, lungeLen - lungeGone);
            Teleport(pos + dir * step);
            lungeGone += step;
            // what it leaves on the ground, once it has spawned
            if (phase >= 2)
            {
                trailD += step;
                if (trailD >= 30f)
                {
                    trailD = 0f;
                    Vec2 at = pos - dir * 34f;
                    if (WaterAt(at) == null) LeaveSlime(at);
                }
            }
            // the mouth: anything it meets, it fastens on
            if (!caught && pl.invuln <= 0f && pl.rollT <= 0f)
            {
                Vec2 a = pos - dir * 24f, ab = dir * (24f + Reach);
                Vec2 f = pl.pos + new Vec2(0, -2);
                float t = Mth.Clamp((f - a).Dot(ab) / ab.LengthSq(), 0f, 1f);
                if (f.DistanceTo(a + ab * t) < 17f)
                {
                    caught = true;
                    Latch(pl, 12f);
                    return;
                }
            }
            if (lungeGone >= lungeLen) Land(pl);
        }

        void LeaveSlime(Vec2 at)
        {
            if (slime.Count >= MaxSlime) return;
            slime.Add(new Smear { pos = at.Round(), kind = slime.Count % 2, flip = dir.x < 0f });
            Pool(at, 15f, 7.6f, 0f, Slime, 0.55f, 0.01f);
        }

        void Land(Player pl)
        {
            lungesLeft--;
            Shake(2.5f);
            map.bullets.SparkAt(pos + dir * 40f + new Vec2(0, -4), Rgba.Hex("a99b7e"), 8);
            // A lunge that ends in a pond carries straight on under it; in high water so does
            // one that ends anywhere wet, while it still has another in it.
            bool deep = false;
            foreach (var q in ponds)
                if (q.pos.DistanceTo(pos + dir * 16f) < WaterR[0] + 14f) deep = true;
            if (deep || (phase == 3 && lungesLeft > 0 && WaterAt(pos, 10f) != null && WaterAt(pos + dir * 40f) != null))
            {
                AddSplash(pos + dir * 36f + new Vec2(0, 2));
                AddSplash(pos - dir * 20f + new Vec2(0, 2));
                g.Sfx("roll", 0.6f, -4f);
                if (lungesLeft <= 0) NewSortie();
                GoUnder(lungesLeft > 0 && phase == 3 ? 0.55f : 0.9f);
                return;
            }
            g.Sfx("hit", 0.5f, -6f);
            Go("rest", lungesLeft > 0 ? 0.55f : feed ? 0.5f : 1.0f);
        }

        // ---- fastened on

        void Latch(Player pl, float bite)
        {
            if (laneZone != null) laneZone.done = true;
            pl.TakeDamage(Dmg(bite), new HitInfo());
            float s = FaceSign;
            hold = pl.pos;
            // bring the mouth to them, wherever along its length they were caught
            Vec2 want = hold - new Vec2(s * Reach, 1f);
            var b = ArenaBox;
            Teleport(new Vec2(Mth.Clamp(want.x, b.x + 30f, b.Right - 30f), Mth.Clamp(want.y, b.y + 20f, b.Bottom - 6f)));
            lungesLeft = 0;
            fed = true;                 // this is the meal it came out for
            drinkT = 0f;
            Go("latch", 2.6f);
            // The drinking is a zone that goes where the player goes: a ring as wide as its own
            // radius, so it is a disc, drawn as dotted rings round their feet.
            latchZone = map.zones.Add(new Zone
            {
                shape = ZoneShape.Ring, pos = pl.pos + new Vec2(0, -2), radius = 13f, width = 26f, warn = 0f, live = 2.7f,
                dps = Dmg(9f), color = Blood, tag = "boss", follow = pl, followOffset = new Vec2(0, -2),
            });
            map.bullets.Text(pl.pos + new Vec2(0, -50), "LATCHED: roll free!", Gold);
            g.Sfx("spit", 0.6f);
            if (!toldLatch)
            {
                toldLatch = true;
                g.Toast("The Leech has latched on and is drinking. Roll to tear yourself free.");
            }
        }

        void Drink(float dt, Player pl)
        {
            if (pl.rollT > 0f)
            {
                Unlatch(pl, true);
                return;
            }
            if (pl.pos.DistanceTo(hold) > 0.75f) pl.Teleport(hold);
            // what it takes, it keeps
            if (hp < maxHp) hp = Math.Min(maxHp, hp + maxHp * 0.004f * dt);
            drinkT -= dt;
            if (drinkT <= 0f)
            {
                drinkT = 0.5f;
                map.bullets.SparkAt(pl.pos + new Vec2(0, -14), Blood, 4);
                g.Sfx("spit", 0.8f, -10f);
            }
            if (stateT <= 0f) Unlatch(pl, false);
        }

        void Unlatch(Player pl, bool torn)
        {
            if (latchZone != null) latchZone.done = true;
            latchZone = null;
            if (torn)
            {
                map.bullets.Text(pos + new Vec2(FaceSign * 30f, -TextHeight + 24f), "TORN FREE", Gold);
                map.bullets.SparkAt(pos + new Vec2(FaceSign * Reach, -14), Blood, 10);
                g.Sfx("hit", 1.3f, -4f);
                Go("reel", 1.0f);
            }
            else
            {
                // it has had its fill, and lets go
                pl.TakeDamage(Dmg(4f), new HitInfo { hasDir = true, dir = new Vec2(FaceSign, 0f) });
                Go("rest", 0.9f);
            }
        }

        // ---- feeding: the breath in, and what comes back out

        void BeginGape(Player pl)
        {
            FaceX(pl.pos.x - pos.x);
            Play("gape", true);
            Go("gape", Wait(0.45f));
            breathLeft = phase == 1 ? 2.5f : phase == 2 ? 2.7f : 2.9f;
            choke = 0f;
            mouthTold = false;
            g.Sfx("roar", 0.55f, -3f);
            if (!toldInhale)
            {
                toldInhale = true;
                Say("IT BREATHES IN");
            }
        }

        void Inhale(float dt, Player pl)
        {
            float s = FaceSign;
            Vec2 mouth = pos + new Vec2(s * 50f, -1f);
            Vec2 to = mouth - pl.pos;
            float d = to.Length();
            float ahead = (pl.pos.x - pos.x) * s;
            // The whole yard feels it: anyone in front of it or beside it is drawn toward the
            // mouth. Only behind its tail is the air still.
            if (ahead > -70f && d < 300f && d > 1f)
            {
                float pull = phase == 1 ? 96f : phase == 2 ? 104f : 112f;
                float k = Mth.Clamp((300f - d) / 70f, 0f, 1f) * Mth.Clamp((ahead + 70f) / 60f, 0f, 1f);
                pl.drift += to / d * (pull * k);
            }
            breathT -= dt;
            if (breathT <= 0f)
            {
                breathT = 0.62f;
                g.Sfx("swing", 0.36f, -7f);
            }
            if (d < 15f && pl.invuln <= 0f && pl.rollT <= 0f)
            {
                Latch(pl, 12f);
                return;
            }
            // nothing to breathe in behind it: it swings its head round after whoever gets there
            behindT = ahead < -26f ? behindT + dt : 0f;
            if (behindT > 0.45f && stateT > 0.7f)
            {
                breathLeft = stateT;
                FaceX(pl.pos.x - pos.x);
                Play("gape", true);
                Go("gape", 0.33f);
                return;
            }
            if (stateT <= 0f)
            {
                // it draws back before it spits, and turns its head after whoever it means to hit
                FaceX(pl.pos.x - pos.x);
                AimSpit(pl, 1f);
                Go("swell", Wait(0.5f));
                g.Sfx("roar", 0.8f, -6f);
            }
        }

        /// Point the spit at the player (a little ahead of anyone running across in front
        /// of it). It can throw up or down the yard as well as ahead, but not back along itself,
        /// and once it has started it can only swing its head so fast.
        void AimSpit(Player pl, float turn)
        {
            float s = FaceSign;
            Vec2 from = pos + new Vec2(s * Reach, -4f);
            Vec2 aim = pl.Center() + pl.velocity * Mth.Clamp(pl.Center().DistanceTo(from) / 135f, 0f, 1.4f) * 0.55f - from;
            if (aim.LengthSq() < 1f) aim = new Vec2(s, 0f);
            float lim = Mth.DegToRad(105f);
            Vec2 want = new Vec2(s, 0f).Rotated(Mth.Clamp(new Vec2(s, 0f).AngleTo(aim.Normalized()), -lim, lim));
            spitDir = turn >= 1f ? want : spitDir.Rotated(Mth.Clamp(spitDir.AngleTo(want), -turn, turn));
        }

        void BeginSpit()
        {
            Play("spit", true);
            spitLeft = phase == 1 ? 3 : 4;
            spitT = 0.10f;
            Go("spit", 0.10f + spitLeft * 0.27f + 0.25f);
        }

        void Volley()
        {
            float s = FaceSign;
            Vec2 from = pos + new Vec2(s * (Reach + 2f), -4f);
            int n = phase == 1 ? 7 : phase == 2 ? 8 : 9;
            float spread = Mth.DegToRad(SpitArc);
            float turn = spitLeft % 2 == 0 ? spread / (n * 2f) : 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / (n - 1) - 0.5f;
                Vec2 d = spitDir.Rotated(t * spread + turn);
                var col = i % 3 == 0 ? Bone : i % 3 == 1 ? Chaff : Murk;
                Shoot(from + d * 6f, d, 126f + 12f * (i % 2), 9f, 260f, col, 3f);
            }
            map.bullets.SparkAt(from, Pond, 8);
            g.Sfx("shotgun", 0.7f, -6f);
            Shake(1.5f);
        }

        void Choke()
        {
            if (laneZone != null) laneZone.done = true;
            map.bullets.SparkAt(pos + new Vec2(FaceSign * Reach, -20), Teal, 24);
            Shake(5f);
            fed = true;
            brk = 0f;                   // one opening at a time: it has coughed the other one up
            Stun(3.2f, "CHOKED: it is beached, hit it now!");
            if (!toldChoke)
            {
                toldChoke = true;
                g.Toast("The Leech choked on what you put down its throat. Hit its open mouth whenever it breathes in.");
            }
        }

        // ---- back to the water

        void BeginCrawl()
        {
            var q = NearestPond(pos);
            float s = pos.x >= q.pos.x ? -1f : 1f;
            Face(new Vec2(s, 0f));
            if (FrontWet())
            {
                BeginDive();
                return;
            }
            Play("crawl", true);
            lastFrame = 0;
            Go("crawl", 7f);
        }

        /// Is the place it would go in, a body's reach ahead, under water?
        bool FrontWet() => WaterAt(pos + new Vec2(FaceSign * 44f, 0f), 6f) != null;

        void Crawl(Player pl)
        {
            int fr = spr != null ? spr.Frame : 0;
            if (fr != lastFrame)
            {
                // It moves the way a leech does: in the pictures one end is always planted,
                // so it is carried forward a stride at a time as each picture changes.
                float adv = Stride[Mth.Clamp(lastFrame, 0, Stride.Length - 1)];
                lastFrame = fr;
                // make for the bank beside the nearest pond, level with it, so it goes in head first
                var q = NearestPond(pos);
                float side = pos.x >= q.pos.x ? 1f : -1f;
                Vec2 goal = Keep(new Vec2(q.pos.x + side * (q.Radius + 30f), q.pos.y + Mth.Clamp(pos.y - q.pos.y, -q.Radius * 0.35f, q.Radius * 0.35f)));
                Vec2 to = goal - pos;
                float d = to.Length();
                if (d > 1f) Slide(to / d * Math.Min(adv, d));
                bool there = d <= adv + 1f;
                FaceX(there || Math.Abs(to.x) < 8f ? -side : to.x);
                if (there || (FrontWet() && Math.Abs(pos.y - q.pos.y) < q.Radius * 0.5f))
                {
                    Face(new Vec2(-side, 0f));
                    BeginDive();
                    return;
                }
            }
            if (stateT <= 0f) BeginDive();
        }

        void BeginDive()
        {
            Play("dive", true);
            Go("dive", spr != null ? spr.Length("dive") : 0.5f);
            AddSplash(pos + new Vec2(FaceSign * 44f, 3f));
            g.Sfx("roll", 0.6f, -3f);
            if (phase >= 2) Hatching(phase == 2 ? 2 : 3);
        }

        /// Leechlings start out of the ponds while it is going under.
        void Hatching(int n)
        {
            n = Math.Min(n, MaxLings - Lings());
            if (n <= 0) return;
            var pl = map.player;
            int start = g.Rnd.Int(ponds.Count);
            for (int i = 0; i < n; i++)
            {
                var q = ponds[(start + i) % ponds.Count];
                Vec2 toward = pl != null ? (pl.pos - q.pos).Normalized() : Vec2.Down;
                Vec2 at = q.pos + toward.Rotated(g.Rnd.Range(-0.7f, 0.7f)) * (q.Radius - 10f);
                at = ClampToArena(at, 14f);
                q.Bubble(at, 0.9f);
                hatching.Add(new Hatch { pond = q, t = 0.9f + 0.15f * i, at = at });
            }
        }

        // ------------------------------------------------------------ taking hits

        /// A shot or a blow that came in at the mouth.
        bool FromTheFront(HitInfo info)
        {
            float s = FaceSign;
            if (info.hasDir) return info.dir.Normalized().x * s < -0.2f;
            var pl = map.player;
            return info.melee && pl != null && (pl.pos.x - pos.x) * s > 0f;
        }

        protected override float DamageMult(HitInfo info)
        {
            // it flinches at the first hit after a lull, not at every pellet of a burst
            if (state == "rest" && sinceHit > 0.8f) flinchT = 0.16f;
            sinceHit = 0f;
            if (MouthOpen && !info.dot && FromTheFront(info)) return 1.8f;
            return 1f;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            float before = hp;
            bool mouth = MouthOpen && stunT <= 0f && !info.dot && FromTheFront(info);
            base.TakeDamage(amount, info);
            if (!mouth || dying) return;
            // only fields change here: the choking itself happens on its next tick
            choke += before - hp;
            if (!mouthTold)
            {
                mouthTold = true;
                map.bullets.Text(pos + new Vec2(0, -TextHeight), "OPEN MOUTH: keep hitting!", Gold);
            }
            if (choke >= maxHp * ChokeAt) chokeNow = true;
        }

        protected override void OnStunned()
        {
            // whatever it was doing is over
            if (laneZone != null) laneZone.done = true;
            if (latchZone != null) latchZone.done = true;
            laneZone = latchZone = null;
            lungesLeft = 0;
            chokeNow = false;
            breakable = false;          // the meter does not fill while it is already down
            Play("choke", true);
        }

        protected override void OnStunEnd()
        {
            fed = true;
            Go("rest", 0.5f);
        }

        protected override void OnPhase(int p)
        {
            if (p == 2)
            {
                g.Toast("The ponds are spawning. Leechlings crawl out of the water, and the slime behind a lunge will slow you down.");
                Hatching(3);
            }
            else if (p == 3)
            {
                floodT = 0.6f;
                Hatching(2);
                g.Toast("High water. The ponds are coming over their kerbs, and the Leech can come up anywhere wet. Its wash rolls out across the water when it does. Keep to dry ground.");
            }
        }

        public override Vec2 CameraLean(Player pl)
        {
            if (dying || !(state == "ripple" || state == "surface" || state == "aim")) return base.CameraLean(pl);
            // While it is coming up the view shifts just far enough to hold the rings and
            // the player together, clear of the bars along the top of the screen.
            Vec2 d = (shown ? pos : spot) - (pl.pos + new Vec2(0, -12));
            float lx = d.x > 140f ? d.x - 140f : d.x < -140f ? d.x + 140f : 0f;
            float ly = d.y < -30f ? d.y + 30f : d.y > 90f ? d.y - 90f : 0f;
            return new Vec2(Mth.Clamp(lx, -60f, 60f), Mth.Clamp(ly, -96f, 50f));
        }

        protected override void OnDying()
        {
            hatching.Clear();
            washes.Clear();
            if (!shown)
            {
                // it comes up onto the bank to die
                shown = true;
                var q = NearestPond(pos);
                Teleport(Keep(q.pos + new Vec2((pos.x >= q.pos.x ? 1f : -1f) * (q.Radius + 40f), 8f)));
            }
            foreach (var q in ponds) q.Recede();
            // It does not die draped over a pond: its last throes carry it clear of the kerb,
            // whichever way is shortest.
            dieSlide = Vec2.Zero;
            foreach (var q in ponds)
            {
                Vec2 d = pos - q.pos;
                if (Math.Abs(d.x) >= 108f || d.y <= -60f || d.y >= 90f) continue;
                Vec2[] ways = { new Vec2(0, -60f - d.y), new Vec2(0, 90f - d.y), new Vec2((d.x >= 0f ? 108f : -108f) - d.x, 0) };
                float best = float.MaxValue;
                foreach (var w in ways)
                {
                    float len = w.Length();
                    if (len >= best || !Kept(pos + w)) continue;
                    best = len;
                    dieSlide = w;
                }
            }
        }

        protected override void DyingTick(float dt)
        {
            if (dieSlide.LengthSq() < 0.01f) return;
            Vec2 step = dieSlide.Normalized() * Math.Min(dieSlide.Length(), 110f * dt);
            Teleport(pos + step);
            dieSlide -= step;
        }

        public override void OnDefeated()
        {
            foreach (var q in ponds) q.Recede();
            if (!g.Art.HasProp("leech_remains")) return;
            var rest = new Obstacle("leech_remains") { solid = false, flip = FaceSign < 0f };
            rest.pos = pos;
            map.Add(rest);
        }

        // ------------------------------------------------------------ drawing

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            DrawGround(f);
            if (phase == 3 && active) map.weather = new Rgba(0.90f, 0.95f, 1.0f);
            if (!shown && !dying)
            {
                DrawSplashes(f);
                return;
            }
            bool wet = state == "surface" || state == "dive" || (state == "aim" && aimWet);
            if (!wet) DrawShadow(f, state == "lunge" ? 56f : 44f, -2f);
            DrawSprite(f);
            float s = FaceSign;
            f.Light(p + new Vec2(s * 40f, -24f), Teal, 46f, dying ? 0.05f : glow);
            if (state == "inhale" || state == "gape") DrawBreath(f);
            if (state == "swell" || (state == "spit" && spitLeft > 0)) DrawSpitMarks(f);
            DrawSplashes(f);
            r.layer = Layers.Sorted;
            r.key = pos.y;
            DrawStun(f);
        }

        /// What lies flat: its shadow under the surface, and the slime it has left.
        void DrawGround(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Decal;
            r.key = 1.5f;
            foreach (var m in slime)
                r.Prop("leech_slime_" + m.kind, m.pos.x, m.pos.y, 0, m.flip, new Rgba(1, 1, 1, Mth.Clamp((8f - m.t) / 1.2f, 0f, 1f)));
            if (!shown && !dying)
            {
                // the shape of it, down there
                Vec2 at;
                float a = 1f;
                if (!active)
                {
                    float t = g.Clock * 0.55f;
                    at = home.pos + new Vec2(MathF.Cos(t) * 12f, MathF.Sin(t) * 8f);
                }
                else
                {
                    // it arrives under the place it will come up (in the shallows there is no hiding it: only the rings)
                    Vec2 off = spot - home.pos;
                    float far = off.Length();
                    if (far > WaterR[0] - 30f) off = off * ((WaterR[0] - 30f) / far);
                    at = home.pos + off + new Vec2(MathF.Sin(clock * 9f) * 2f, 0f);
                    a = state == "ripple" && far < WaterR[0] ? Mth.Clamp(stateT * 5f, 0f, 1f) : 0f;
                }
                r.key = 0.7f;
                if (a > 0f) r.Prop("leech_shadow", MathF.Round(at.x), MathF.Round(at.y), (int)(g.Clock * 5f) % 4, FaceSign < 0f, new Rgba(1, 1, 1, a));
            }
            // the wash: a crest of foam with its trough behind it, drawn only where there is water to carry it
            r.key = 0.9f;
            foreach (var w in washes)
            {
                float fade = Mth.Clamp((WashReach - w.r) / 40f, 0f, 1f);
                int n = Math.Max(12, (int)(w.r * Mth.Tau / 5f));
                for (int i = 0; i < n; i++)
                {
                    float ang = Mth.Tau * i / n;
                    Vec2 d = Vec2.FromAngle(ang);
                    Vec2 at = w.pos + d * w.r;
                    if (WaterAt(at, 1f) == null) continue;
                    Vec2 q = (w.pos + d * (w.r - 3f)).Round();
                    r.Rect(q.x - 1, q.y - 1, 2, 2, Murk.Darkened(0.45f).WithA(0.8f * fade));
                    q = at.Round();
                    r.Rect(q.x - 1, q.y - 1, 3, 2, ((i + (int)(clock * 8f)) % 4 == 0 ? Rgba.White : Foam).WithA(0.95f * fade));
                }
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        void DrawSplashes(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Sorted;
            foreach (var s in splashes)
            {
                r.key = s.pos.y + 1f;
                r.Prop("leech_splash", MathF.Round(s.pos.x), MathF.Round(s.pos.y), (int)(s.t * 12f));
            }
            r.key = pos.y;
        }

        /// The air going in: streaks from all over the ground in front of it, into the mouth.
        void DrawBreath(Frame f)
        {
            var r = f.world;
            float s = FaceSign;
            Vec2 mouth = pos.Round() + new Vec2(s * 47f, -36f);
            float strength = state == "gape" ? 0.4f : 1f;
            r.layer = Layers.Fx;
            r.key = 0;
            for (int i = 0; i < 22; i++)
            {
                float ph = (clock * 1.5f + i * 0.271f) % 1f;
                float ang = ((i * 0.618f) % 1f - 0.5f) * 1.9f;
                Vec2 d = new Vec2(s * MathF.Cos(ang), MathF.Sin(ang) * 0.8f + 0.25f);
                float far = 26f + (1f - ph) * (1f - ph) * 190f;
                Vec2 a = mouth + d * far;
                Vec2 b = mouth + d * Math.Max(8f, far - 9f - 16f * ph);
                float al = MathF.Sin(ph * Mth.Pi) * 0.85f * strength;
                var col = i % 3 == 0 ? Chaff : Foam;
                r.Line(a.Round(), b.Round(), i % 4 == 0 ? 2f : 1f, col.WithA(al));
                if (i % 2 == 0) r.Rect(MathF.Round(a.x) - 1, MathF.Round(a.y) - 1, 2, 2, col.WithA(Math.Min(1f, al * 1.6f)));
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        /// The edges of the ground it is about to spit across.
        void DrawSpitMarks(Frame f)
        {
            var r = f.world;
            float s = FaceSign;
            Vec2 from = pos.Round() + new Vec2(s * (Reach + 2f), -4f);
            r.layer = Layers.Decal;
            r.key = 1.2f;
            bool on = (int)(clock * 12f) % 2 == 0;
            float half = Mth.DegToRad(SpitArc * 0.5f + 3f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vec2 d = spitDir.Rotated(side * half);
                for (int i = 0; i < 16; i++)
                {
                    Vec2 m = (from + d * (12f + i * 10f)).Round();
                    var col = (i + (on ? 0 : 1)) % 2 == 0 ? Rgba.Hex("f0a070") : Rgba.Hex("c02a2a");
                    r.Rect(m.x - 1, m.y - 1, 3, 3, col.WithA(0.95f - i * 0.04f));
                }
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }

    /// A millpond: still water in a stone kerb. Water slows whoever wades in
    /// it (the zone made beside it does that), the Leech comes up out of it
    /// where the rings are, and in the last phase it comes over its kerb in
    /// marked steps.
    public sealed class LeechPond : Entity
    {
        static readonly Vec2[] Lilies = { new Vec2(-24, 18), new Vec2(20, 26), new Vec2(30, -12), new Vec2(-30, -20), new Vec2(4, 34) };
        static readonly Rgba Deep = Rgba.Hex("203645"), Shallow = Rgba.Hex("36555f"), Foam = Rgba.Hex("c9e4dc");

        public int index, stage, maxStage = 3;
        public Zone zone;
        int pending = -1, from;
        float pendT, pendFor = 1f, fade = 1f, rippleT, bubbleT, sink;
        Vec2 rippleAt, bubbleAt;

        public LeechPond() { steps = true; }

        public float Radius => LeechBoss.WaterR[stage];
        public override float DrawExtent => 170f;

        public bool Holds(Vec2 p, float margin = 0f)
        {
            float r = Radius - margin;
            return r > 0f && p.DistanceSqTo(pos) <= r * r;
        }

        /// Rings from underneath: it is coming up here.
        public void Ripple(Vec2 at, float seconds)
        {
            rippleAt = at;
            rippleT = Math.Max(rippleT, seconds);
        }

        /// Something small is on its way out.
        public void Bubble(Vec2 at, float seconds)
        {
            bubbleAt = at;
            bubbleT = Math.Max(bubbleT, seconds);
        }

        /// Come over the kerb to a wider stage, after a warning.
        public void RiseTo(int s, float warn)
        {
            if (s <= stage || s == pending) return;
            pending = s;
            pendT = pendFor = warn;
        }

        /// Go back inside the kerb.
        public void Recede()
        {
            pending = -1;
            pendT = 0f;
            if (stage == 0) return;
            from = stage;
            stage = 0;
            sink = 1f;
            SyncZone();
        }

        /// Keep the wading ground the size of the water.
        public void SyncZone()
        {
            if (zone == null) return;
            float r = Radius - 3f;
            zone.pos = pos;
            zone.radius = r * 0.5f;
            zone.width = r;
            zone.color = (stage == 0 ? Deep : Shallow).WithA(0f);
        }

        public override void Step(float dt)
        {
            rippleT = Math.Max(0f, rippleT - dt);
            bubbleT = Math.Max(0f, bubbleT - dt);
            fade = Math.Min(1f, fade + dt / 0.7f);
            sink = Math.Max(0f, sink - dt / 2.2f);
            if (pending >= 0)
            {
                pendT -= dt;
                if (pendT <= 0f)
                {
                    from = stage;
                    stage = pending;
                    pending = -1;
                    fade = 0f;
                    SyncZone();
                }
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            float clock = g.Clock;
            // under the warning marks, over the plain ground
            r.layer = Layers.Decal;
            r.key = 0.4f;
            if (sink > 0f && from > 0) r.Prop("leech_flood_" + from, p.x, p.y, 0, false, new Rgba(1, 1, 1, sink));
            if (stage > 0)
            {
                if (fade < 1f && from > 0) r.Prop("leech_flood_" + from, p.x, p.y, (int)(clock * 1.5f) % 2);
                r.Prop("leech_flood_" + stage, p.x, p.y, (int)(clock * 1.5f + index) % 2, false, new Rgba(1, 1, 1, fade));
            }
            r.key = 0.5f;
            r.Prop("leech_pond", p.x, p.y, (int)(clock * 2.2f + index * 1.3f) % 4);
            for (int i = 0; i < 3; i++)
            {
                Vec2 l = p + Lilies[(i + index * 2) % Lilies.Length];
                r.Prop("leech_lily", l.x, l.y + ((int)(clock * 1.2f + i) % 4 == 0 ? 1 : 0), (i + index) % 3);
            }
            r.key = 0.8f;
            if (pending >= 0)
            {
                // where the water will be: a line of foam creeping out to it
                float want = LeechBoss.WaterR[pending];
                float k = 1f - Mth.Clamp(pendT / Math.Max(0.1f, pendFor), 0f, 1f);
                float rad = Mth.Lerp(Radius + 2f, want, k);
                bool on = (int)(clock * 10f) % 2 == 0;
                Dots(r, p, want, Foam.WithA(on ? 0.95f : 0.6f), clock * 0.3f, 2);
                Dots(r, p, rad, Shallow.Lightened(0.3f).WithA(0.8f), -clock * 0.5f, 2);
            }
            if (rippleT > 0f)
            {
                Vec2 at = rippleAt.Round();
                r.Prop("leech_ripple", at.x, at.y, (int)(clock * 9f) % 6, false, new Rgba(1, 1, 1, Mth.Clamp(rippleT / 0.25f, 0f, 1f)));
            }
            if (bubbleT > 0f)
            {
                Vec2 at = bubbleAt.Round();
                r.Prop("leech_ripple", at.x, at.y, (int)(clock * 12f) % 3, false, new Rgba(1, 1, 1, 0.8f));
            }
            // whoever is standing in it is in it, not on it
            r.layer = Layers.Sorted;
            var pl = map.player;
            if (pl != null && !pl.dead && Holds(pl.pos, 3f) && pl.rollT <= 0f) Wading(r, pl.pos, clock);
            foreach (var e in map.entities)
                if (!e.removed && e is Enemy en && en.enemyId == LeechBoss.LingId && Holds(e.pos, 3f)) Wading(r, e.pos, clock + e.id);
            r.key = pos.y;
        }

        static void Wading(RenderList r, Vec2 at, float clock)
        {
            r.key = at.y + 0.5f;
            r.Prop("leech_wade", MathF.Round(at.x), MathF.Round(at.y) - 1f, (int)(clock * 6f) % 3);
        }

        static void Dots(RenderList r, Vec2 c, float radius, Rgba col, float spin, int size)
        {
            int n = Math.Max(8, (int)(radius * Mth.Tau / 7f));
            for (int i = 0; i < n; i++)
            {
                float a = spin + Mth.Tau * i / n;
                float x = MathF.Round(c.x + MathF.Cos(a) * radius), y = MathF.Round(c.y + MathF.Sin(a) * radius);
                r.Rect(x - size / 2, y - size / 2, size, size, col);
            }
        }
    }
}
