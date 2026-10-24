// The Tallyman, Keeper of the Count: a scarecrow on stilts who hides among
// scarecrows that look exactly like him. Six posts stand in his field. He
// dresses decoys onto them, and every few attacks every figure bursts into
// crows at once and he comes back standing where one of them stood.
//
// The idea the player learns: only the real one's eye is lit (it drips
// embers, and it flares before he acts). After a swap every figure counts
// "1, 2, 3" aloud. Hit the real one before "3" and he has MISCOUNTED: three
// seconds stunned, and every decoy falls. Shoot a decoy instead and it
// bursts into a small flock of slow crows that come after you.
//
// Phase 1 "the Count":       the count (three marked circles that walk to the player,
//                            numbered in tally strokes) runs straight into the crow
//                            volley; then a swap, and the count again.
// Phase 2 "Stilts" (60%):    he strides from post to post, and every stilt he plants
//                            rolls a ring across the field with one gap in it, never
//                            where the player stands. Decoys throw a crow when he does.
// Phase 3 "the Final Tally"  opens with everything at once (gone, back on the far side,
//   (25%):                   every post dressed). Then strike, hop, strike, hop, strike:
//                            each hop lands with a ring, the count runs to five with the
//                            decoys marking ground of their own, and every figure brings
//                            its pole down together. After three he has to catch his breath.
//
// The pole is also his answer to a player who stands under him: a marked sweep.
// Crows are his own (struct Bird) rather than kit shots, because a bullet is a point
// and a bird needs a body; they come on slowly, turning, and gather speed into a dive.
//
// Art: Tools/artgen/packs/tallyman.py (sheets `tallyman`, `tallyman_decoy`,
// props `tallyman_*`). The eye table below is printed by that file.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class TallymanBoss : BossBase
    {
        const int Posts = 6;
        const float Chest = 46f;                                    // how far up the coat the crows come out
        static readonly Rgba Ember = Rgba.Hex("f08a2a");
        static readonly Rgba Paper = Rgba.Hex("e8dfc0");
        static readonly Rgba Grey = Rgba.Hex("b7a693");
        static readonly string[] P1 = { "count", "volley" };
        static readonly string[] P2 = { "stride", "volley", "count" };
        static readonly string[] P3 = { "volley", "count", "slam" };

        // ---- the field
        readonly Vec2[] post = new Vec2[Posts];
        readonly Obstacle[] postProp = new Obstacle[Posts];
        readonly TallyDecoy[] decoy = new TallyDecoy[Posts];        // who is dressed on each post
        readonly List<TallyCrow> crows = new List<TallyCrow>();
        int at;                                                     // the post he stands on; -1 while he is walking

        // ---- the fight
        int turn, sinceSwap, run3, phaseEvent;
        bool hopped, hidden, quick, taught, miscount, acted, settled, reversed, chain, opener, noCount;
        float closeT, sweepCd, plantCd, hitT, eyeFlare, emberT, animSpeed = 1f, stateLen;
        int pagesOwed, said;
        // the count
        int countN, countI;
        float countT;
        Vec2 countAt, lastPl, plVel, fan2Aim;
        float fan2T, brkHeld, flinchCd;
        // the stride
        Vec2 strideFrom, strideTo;
        int strideDest, strideN, strideI;
        float stepLen, stepT, gapSide = 1f;

        // ---- things drawn by hand
        struct Mark { public Zone z; public int n; }
        struct Burst { public Vec2 pos; public float t0; public bool reverse; }
        struct Mote { public Vec2 p0, v0; public float t0, life, grav; public int kind, seed; }
        struct Bird { public Vec2 pos, vel; public float life, age, homing, accel, dmg; public int seed; }
        readonly List<Bird> birds = new List<Bird>();
        const int MaxBirds = 28;
        const float BirdRadius = 8f;
        readonly List<Mark> marks = new List<Mark>();
        readonly List<Burst> bursts = new List<Burst>();
        readonly List<Mote> motes = new List<Mote>();
        const int MaxMotes = 110;

        public TallymanBoss()
        {
            bodyY = 9f;
            bodyR = 10f;
        }

        protected override float TextHeight => 104f;
        int Cap => phase == 1 ? 2 : phase == 2 ? 3 : 4;

        // ------------------------------------------------------------ the field

        /// Six scarecrow posts in a ring, two of them already dressed, last
        /// year's corn round the edges and crows along the fence.
        public override void BuildArena()
        {
            var a = floor.Arena;
            Vec2 c = ArenaCenter + new Vec2(0, 4);
            Vec2[] ring = { new Vec2(-165, -4), new Vec2(-70, -56), new Vec2(70, -56), new Vec2(165, -4), new Vec2(95, 52), new Vec2(-95, 52) };
            for (int i = 0; i < Posts; i++)
            {
                post[i] = (c + ring[i] + floor.Jitter(3f)).Round();
                // a thin stake: in the way of feet, but shots pass
                postProp[i] = map.AddNow(new Obstacle("tallyman_post") { r = 3f, blocksShots = false, chip = Rgba.Hex("8b6f4c"), pos = post[i] + new Vec2(0, -1) });
            }
            at = 1;
            Teleport(post[at]);
            if (spr != null) spr.Play("sleep");
            Dress(3, true);
            Dress(5, true);
            RefreshPosts();

            // the field: stubble in rows, pages trodden in, stooks and standing corn at the edges
            var box = ArenaBox;
            for (int ty = a.y0 + 2; ty < a.y1 - 1; ty += 2)
                for (int tx = a.x0 + 2; tx < a.x1 - 1; tx++)
                {
                    int h = Mth.CellHash(tx, ty, 71);
                    if (h % 5 != 0) continue;
                    map.AddDecor(h % 2 == 0 ? "tallyman_stubble_a" : "tallyman_stubble_b", map.TileCenter(tx, ty) + new Vec2(h % 7 - 3, 5), h % 3 == 0, true);
                }
            for (int i = 0; i < Posts; i++)
                map.AddDecor(i % 2 == 0 ? "tallyman_pages_a" : "tallyman_pages_b", post[i] + new Vec2(i % 2 == 0 ? 17 : -19, 7 + i % 3), i % 3 == 0, true);
            map.AddDecor("tallyman_pages_a", c + new Vec2(-22, 14), false, true);
            map.AddDecor("tallyman_pages_b", c + new Vec2(31, -24), true, true);
            for (float y = box.y + 22; y < box.Bottom - 30; y += 21f)
                for (int side = 0; side < 2; side++)
                    for (int k = 0; k < 2; k++)
                    {
                        int h = Mth.CellHash((int)y, side * 2 + k, 13);
                        if (h % 4 == 0) continue;
                        float x = side == 0 ? box.x + 10 + k * 17 : box.Right - 10 - k * 17;
                        map.AddDecor(h % 2 == 0 ? "tallyman_stalks_a" : "tallyman_stalks_b", new Vec2(x + h % 5 - 2, y + (h >> 3) % 7 + k * 9), h % 3 == 0);
                    }
            for (float x = box.x + 60; x < box.Right - 50; x += 26f)
            {
                int h = Mth.CellHash((int)x, 5, 29);
                if (h % 3 == 0) continue;
                map.AddDecor(h % 2 == 0 ? "tallyman_stalks_a" : "tallyman_stalks_b", new Vec2(x + h % 9, box.y + 16 + (h >> 4) % 9), h % 5 < 2);
            }
            Vec2[] stooks = { new Vec2(box.x + 62, box.y + 58), new Vec2(box.Right - 66, box.y + 52), new Vec2(box.x + 70, box.Bottom - 46), new Vec2(box.Right - 60, box.Bottom - 52) };
            foreach (var s in stooks) map.AddDecor("tallyman_stook", s + floor.Jitter(5f));

            // crows along the fence, and one on each of two stooks
            float fy = map.TileCenter(a.x0, a.y0).y + 1f;
            float[] xs = { 0.08f, 0.2f, 0.27f, 0.41f, 0.58f, 0.66f, 0.83f, 0.93f };
            for (int i = 0; i < xs.Length; i++)
                AddCrow(new Vec2(box.x + box.w * xs[i], fy), 11f, i % 3 == 1);
            AddCrow(stooks[0] + new Vec2(1, 1), 27f, false);
            AddCrow(stooks[3] + new Vec2(-1, 1), 27f, true);
        }

        void AddCrow(Vec2 where, float lift, bool flip)
        {
            var cr = new TallyCrow { lift = lift, flip = flip };
            cr.pos = where.Round();
            cr.home = cr.pos;
            crows.Add(map.AddNow(cr));
        }

        /// Stand a decoy on a post. `asleep`: hung there before the fight.
        void Dress(int i, bool asleep)
        {
            var d = new TallyDecoy(this, i) { asleep = asleep, riseT = asleep ? 0f : 0.45f };
            decoy[i] = Spawn(d, post[i]);
        }

        void RefreshPosts()
        {
            for (int i = 0; i < Posts; i++)
                if (postProp[i] != null && !postProp[i].removed) postProp[i].frame = (at == i || decoy[i] != null) ? 1 : 0;
        }

        int DecoyCount()
        {
            int n = 0;
            for (int i = 0; i < Posts; i++)
            {
                if (decoy[i] != null && decoy[i].removed) decoy[i] = null;
                if (decoy[i] != null) n++;
            }
            return n;
        }

        /// Every decoy plays what he plays, so the pose gives nothing away.
        void Mimic(string anim)
        {
            foreach (var d in decoy)
                if (d != null && !d.removed && d.riseT <= 0f) d.Play(anim);
        }

        // ------------------------------------------------------------ start, hits, phases

        public override void Activate()
        {
            base.Activate();
            if (spr != null) spr.Play("wake", true);
            foreach (var d in decoy)
                if (d != null) { d.asleep = false; d.Play("wake"); }
            foreach (var cr in crows) cr.Startle(g.Rnd.Range(0f, 0.5f));
            plantCd = 6f;
            Go("wake", 1.3f);
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (hp <= 0f || !active || dying) return;
            bool counting = state == "counting" && stunT <= 0f;
            float before = hp;
            base.TakeDamage(amount, info);
            if (hp >= before) return;
            // only fields are touched here: the world is changed from Tick
            if (!info.dot)
            {
                pagesOwed = Math.Min(4, pagesOwed + 1);
                if (flinchCd <= 0f)
                {
                    // he flinches now and then, not at every pellet
                    hitT = 0.12f;
                    flinchCd = 0.7f;
                }
            }
            if (counting && !dying) miscount = true;
        }

        protected override void OnPhase(int p) { phaseEvent = p; }

        void AnnouncePhase(int p)
        {
            if (p == 2)
            {
                g.Toast("The Tallyman pulls up his stilts and walks. Every step rolls a ring across the field: stand in the gap.");
                Say("STILTS");
                opener = true;
                turn = 0;
                plantCd = 0f;
            }
            else if (p == 3)
            {
                g.Toast("The Final Tally. He will not stand still now, and every scarecrow strikes when he does.");
                Say("THE FINAL TALLY");
                opener = true;
                turn = 0;
                run3 = 0;
                hopped = false;
                plantCd = 0f;
                Shake(4f);
                for (int i = 0; i < 14; i++) Page(pos + new Vec2(g.Rnd.Range(-10f, 10f), -g.Rnd.Range(30f, 70f)), 70f);
            }
        }

        protected override void OnStunned()
        {
            animSpeed = 1f;
            chain = false;
            fan2T = 0f;
            if (spr != null) spr.Play("stunned", true);
            Mimic("idle");
        }

        protected override void OnStunEnd()
        {
            base.OnStunEnd();
            run3 = 0;
            hopped = false;
            if (spr != null) spr.Play("idle");
            if (at < 0) BeginWalkBack();
        }

        /// He was hit before he reached three.
        void Miscount()
        {
            Stun(3f, "MISCOUNTED: hit him now!");
            sinceSwap = 0;
            for (int i = 0; i < Posts; i++)
            {
                var d = decoy[i];
                if (d == null || d.removed) continue;
                d.Collapse();
                d.Remove();
                decoy[i] = null;
            }
            RefreshPosts();
            plantCd = 0f;
            Shake(3f);
        }

        /// A decoy was shot. Called by the decoy, after the step.
        public void DecoyBurst(TallyDecoy d)
        {
            if (d.removed) return;
            if (decoy[d.post] == d) decoy[d.post] = null;
            RefreshPosts();
            if (!dying && active)
            {
                bursts.Add(new Burst { pos = d.pos, t0 = clock });
                for (int i = 0; i < 5; i++) Feather(d.pos + new Vec2(g.Rnd.Range(-8f, 8f), -g.Rnd.Range(20f, 70f)));
                map.bullets.Text(d.pos + new Vec2(0, -96), "A decoy!", Grey);
                g.Sfx("kill", 1.5f, -6f);
                var pl = map.player;
                if (pl != null && !pl.dead)
                {
                    Vec2 aim = (pl.Center() - d.pos).Normalized();
                    for (int k = -1; k <= 1; k++) Crow(d.pos, aim.Rotated(k * 0.95f), 44f, 8f, 3.2f, 1.0f, 0.27f);
                }
            }
            d.Remove();
        }

        protected override void OnDying()
        {
            hidden = false;
            animSpeed = 1f;
            marks.Clear();
            foreach (var b in birds) Feather(b.pos + new Vec2(0, Bullets.Height));
            birds.Clear();
            var fallen = new List<TallyDecoy>();
            foreach (var d in decoy)
                if (d != null && !d.removed) fallen.Add(d);
            for (int i = 0; i < Posts; i++) decoy[i] = null;
            RefreshPosts();                                 // his own post stays as it is, under what is left of him
            foreach (var cr in crows)
                if (!cr.removed) cr.Leave(g.Rnd.Range(0f, 0.6f));
            for (int i = 0; i < 18; i++) Page(pos + new Vec2(g.Rnd.Range(-12f, 12f), -g.Rnd.Range(20f, 80f)), 80f);
            // the decoys go down with him (they are removed by the base; this is what is seen)
            map.Defer(() => { foreach (var d in fallen) d.Collapse(); });
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            if (spr != null) spr.Step(dt, animSpeed);
            // a stun does not buy the next one: the break meter stands still while he is down
            if (stunT > 0f) brk = Math.Min(brk, brkHeld);
            else brkHeld = brk;
            hitT = Math.Max(0f, hitT - dt);
            sweepCd = Math.Max(0f, sweepCd - dt);
            plantCd = Math.Max(0f, plantCd - dt);
            if (phaseEvent != 0)
            {
                AnnouncePhase(phaseEvent);
                phaseEvent = 0;
            }
            if (miscount)
            {
                miscount = false;
                if (!dying) Miscount();
            }
            for (; pagesOwed > 0; pagesOwed--) Page(pos + new Vec2(g.Rnd.Range(-9f, 9f), -g.Rnd.Range(28f, 66f)), 55f);

            // the eye: it flares before he acts, and it drips
            bool winding = state.EndsWith("_wind") || state == "count_run" || state == "counting";
            eyeFlare = Mth.Lerp(eyeFlare, winding && stunT <= 0f ? 1f : 0f, Math.Min(1f, 9f * dt));
            emberT -= dt;
            if (emberT <= 0f && !hidden && EyeLit())
            {
                emberT = phase == 3 ? 0.12f : 0.2f;
                Add(new Mote { kind = 2, p0 = EyeAt() + new Vec2(g.Rnd.Range(-1f, 1f), 1f), v0 = new Vec2(g.Rnd.Range(-5f, 5f), g.Rnd.Range(0f, 10f)), grav = 150f, life = 0.98f });
            }
            marks.RemoveAll(m => m.z.fired || m.z.done);
            bursts.RemoveAll(b => clock - b.t0 > 0.7f);
            StepBirds(dt);
            if (fan2T > 0f)
            {
                fan2T -= dt;
                if (fan2T <= 0f && stunT <= 0f && !hidden && !dying) CrowFan(fan2Aim, 4);
            }
        }

        // ------------------------------------------------------------ the fight

        protected override void Fight(float dt, Player pl)
        {
            Vec2 to = ToPlayer(pl);
            float dist = to.Length();
            Vec2 moved = (pl.pos - lastPl) / dt;
            lastPl = pl.pos;
            plVel = moved.Length() > 140f ? Vec2.Zero : plVel.Lerp(moved, 0.25f);
            stateT -= dt;
            if (state == "idle" || state == "recover" || state == "rest" || state == "plant")
                closeT = dist < 46f ? closeT + dt : Math.Max(0f, closeT - 2f * dt);

            switch (state)
            {
                case "wake":
                    if (stateT <= 0f)
                    {
                        Idle();
                        Go("idle", 0.5f);
                    }
                    break;

                case "idle":
                    Face(to);
                    if (spr != null) spr.Play(hitT > 0f ? "hit" : "idle");
                    if (hitT <= 0f) flinchCd = Math.Max(0f, flinchCd - dt);
                    if (stateT <= 0f) Next(pl);
                    break;

                case "recover":
                    if (!settled && stateT <= stateLen - 0.65f)
                    {
                        settled = true;
                        Idle();
                    }
                    if (stateT <= 0f)
                    {
                        if (chain)
                        {
                            chain = false;
                            Attack(pl);
                        }
                        else Go("idle", phase == 1 ? 0.45f : phase == 2 ? 0.4f : 0.15f);
                    }
                    break;

                case "rest":
                    if (stateT <= 0f)
                    {
                        Idle();
                        Go("idle", 0.3f);
                    }
                    break;

                case "plant":
                    if (!acted && stateT <= stateLen - 0.22f)
                    {
                        acted = true;
                        Raise(pl);
                    }
                    if (stateT <= 0f)
                    {
                        Idle();
                        Go("idle", 0.3f);
                    }
                    break;

                case "swap_wind":
                    if (stateT <= 0f) Vanish();
                    break;

                case "swap_gone":
                    if (!reversed && stateT <= 0.3f)
                    {
                        // the crows come back together, on every post at once
                        reversed = true;
                        bursts.Add(new Burst { pos = pos, t0 = clock, reverse = true });
                        foreach (var d in decoy)
                            if (d != null && !d.removed) bursts.Add(new Burst { pos = d.pos, t0 = clock, reverse = true });
                    }
                    if (stateT <= 0f) Reappear(pl);
                    break;

                case "counting":
                {
                    Face(to);
                    if (spr != null && spr.name == "appear" && spr.done)
                    {
                        spr.Play("tally");
                        Mimic("tally");
                    }
                    float done = 1f - stateT / stateLen;
                    if (said < 3 && done >= said / 3f)
                    {
                        said++;
                        string n = said.ToString();
                        map.bullets.Text(pos + new Vec2(0, -TextHeight), n, accent);
                        foreach (var d in decoy)
                            if (d != null && !d.removed) map.bullets.Text(d.pos + new Vec2(0, -TextHeight), n, accent);
                        g.Sfx("ui", 0.8f + 0.2f * said, -3f);
                    }
                    if (stateT <= 0f)
                    {
                        // he reached three: straight into an attack
                        if (phase < 3) Attack(pl);
                        else Next(pl);
                    }
                    break;
                }

                case "landed":
                    Face(to);
                    if (stateT <= 0f) Next(pl);
                    break;

                case "count_wind":
                    Face(to);
                    if (stateT <= 0f)
                    {
                        if (spr != null) spr.Play("count", true);
                        Mimic("count");
                        countI = 0;
                        countT = 0f;
                        countAt = pos + to.Normalized() * 30f;
                        Go("count_run", 99f);
                    }
                    break;

                case "count_run":
                    Face(to);
                    countT -= dt;
                    if (countT <= 0f) CountOne(pl);
                    break;

                case "caw_wind":
                    Face(to);
                    if (stateT <= 0f)
                    {
                        Volley(pl);
                        chain = phase == 2;                         // on his stilts it is the other way round
                        Recover(phase == 1 ? 1.4f : phase == 2 ? 0.9f : 1.2f);
                    }
                    break;

                case "stride":
                    Stride(dt, pl);
                    break;

                case "walkback":
                {
                    Vec2 d = strideTo - pos;
                    float len = d.Length();
                    if (len <= def.speed * dt)
                    {
                        Arrive();
                        Idle();
                        Go("idle", 0.4f);
                    }
                    else
                    {
                        Teleport(pos + d / len * def.speed * dt);
                        Face(d);
                    }
                    break;
                }

                case "slam_wind":
                    if (stateT <= 0f)
                    {
                        if (spr != null) spr.Play("slam", true);
                        Mimic("slam");
                        Recover(1.5f);
                    }
                    break;

                case "sweep_wind":
                    if (stateT <= 0f)
                    {
                        if (spr != null) spr.Play("sweep", true);
                        g.Sfx("swing", 0.6f);
                        closeT = 0f;
                        sweepCd = 3.5f;
                        Recover(1.2f);
                    }
                    break;
            }
        }

        void Idle()
        {
            animSpeed = 1f;
            if (spr != null) spr.Play("idle");
            Mimic("idle");
        }

        void Recover(float seconds)
        {
            settled = false;
            stateLen = seconds;
            Go("recover", seconds);
        }

        /// What he does next.
        void Next(Player pl)
        {
            int have = DecoyCount();
            if (opener && phase == 3 && at >= 0)
            {
                // the final tally opens with everything at once: gone, back on the far side, every post dressed
                opener = false;
                hopped = true;
                run3 = 0;
                noCount = true;
                BeginSwap(true);
                return;
            }
            if (closeT > 1.2f && sweepCd <= 0f)
            {
                BeginSweep();
                return;
            }
            if (opener && phase == 2)
            {
                // the first thing he does on his stilts is walk
                opener = false;
                Attack(pl);
                return;
            }
            if (have < Cap && (have == 0 || plantCd <= 0f) && FreePost(pl, 30f) >= 0)
            {
                BeginPlant();
                return;
            }
            if (phase < 3)
            {
                if (sinceSwap >= (phase == 1 ? 2 : 3) && have > 0)
                {
                    BeginSwap(false);
                    return;
                }
                Attack(pl);
                return;
            }
            // the final tally: strike, hop, strike, hop, strike, and then he is spent
            if (run3 >= 3)
            {
                run3 = 0;
                hopped = false;
                if (spr != null) spr.Play("stunned");
                Mimic("idle");
                Go("rest", 2.2f);
                return;
            }
            if (run3 > 0 && !hopped && have > 0)
            {
                hopped = true;
                BeginSwap(true);
                return;
            }
            hopped = false;
            run3++;
            Attack(pl);
        }

        void Attack(Player pl)
        {
            sinceSwap++;
            string[] rot = phase == 1 ? P1 : phase == 2 ? P2 : P3;
            string what = rot[turn++ % rot.Length];
            if (what == "stride" && !BeginStride(pl)) what = "volley";
            if (what == "count")
            {
                countN = phase == 3 ? 5 : 3;
                if (spr != null) spr.Play("point", true);
                Mimic("point");
                g.Sfx("roar", 1.6f, -10f);
                Go("count_wind", Wait(0.6f));
            }
            else if (what == "volley")
            {
                if (spr != null) spr.Play("caw", true);
                Mimic("caw");
                g.Sfx("roar", 1.9f, -9f);
                Go("caw_wind", Wait(0.75f));
            }
            else if (what == "slam") BeginSlam(pl);
        }

        // ---- the count: circles that walk to the player, one, two, three

        void CountOne(Player pl)
        {
            bool last = countI == countN - 1;
            Vec2 target = pl.pos + new Vec2(0, -2);
            if (countI == 0)
            {
                // the first step covers most of the ground between them
                Vec2 d = target - countAt;
                float len = d.Length();
                countAt = len > 90f ? countAt + d / len * 90f : target;
            }
            else if (countI % 2 == 1)
            {
                // the next lands where the player is going, the one after where the player is
                Vec2 lead = plVel * 0.42f;
                if (lead.Length() > 36f) lead = lead.Normalized() * 36f;
                countAt = target + lead;
            }
            else countAt = target;
            countAt = ClampToArena(countAt, 14f);
            var z = Blast(countAt, 26f, 0.85f, last ? def.damage + 2f : 15f);
            z.onFire = _ => { g.Sfx("hit", 0.55f, -5f); Shake(1.5f); };
            marks.Add(new Mark { z = z, n = countI + 1 });
            map.bullets.Text(countAt + new Vec2(0, -22), (countI + 1).ToString(), accent);
            g.Sfx("ui", 0.8f + 0.15f * countI, -2f);
            if (phase == 3 && countI == countN - 2)
            {
                // the others count too: each marks the ground on its own side of the player
                foreach (var d in decoy)
                {
                    if (d == null || d.removed || d.riseT > 0f) continue;
                    Vec2 side = (d.pos - target).Normalized();
                    var dz = Blast(ClampToArena(target + side * 48f, 14f), 19f, 1.05f, 12f, Paper);
                    marks.Add(new Mark { z = dz, n = countN });
                }
            }
            countI++;
            countT = phase == 3 ? 0.36f : phase == 2 ? 0.45f : 0.5f;
            if (countI >= countN)
            {
                chain = phase == 1;                         // at first the crows follow the count without a breath
                Recover(chain ? 0.55f : 1.3f);
            }
        }

        // ---- the volley: crows out of the coat

        /// A crow: it drops out of the coat, comes on slowly turning after the
        /// player, and gathers speed into a dive. Crows are his own (see Bird):
        /// a bullet is a point, and a bird has a body.
        void Crow(Vec2 from, Vec2 dir, float speed, float damage, float seconds, float homing, float accel = 0.3f)
        {
            if (birds.Count >= MaxBirds) return;
            birds.Add(new Bird { pos = from + dir * 6f, vel = dir * speed, dmg = Dmg(damage), life = seconds, homing = homing, accel = accel, seed = g.Rnd.Int(100) });
        }

        void StepBirds(float dt)
        {
            var pl = map.player;
            bool target = pl != null && !pl.dead;
            for (int i = birds.Count - 1; i >= 0; i--)
            {
                var b = birds[i];
                b.age += dt;
                b.life -= dt;
                if (target)
                {
                    float max = b.homing * dt;
                    b.vel = b.vel.Rotated(Mth.Clamp(b.vel.AngleTo(pl.Center() - b.pos), -max, max));
                }
                b.vel *= 1f + b.accel * dt;
                b.pos += b.vel * dt;
                // it has to come down out of the coat before it can strike; a roll goes clean through it
                bool hit = target && b.age > 0.4f && pl.invuln <= 0f && b.pos.DistanceTo(pl.Center()) < BirdRadius;
                if (hit)
                {
                    pl.TakeDamage(b.dmg, new HitInfo { hasDir = true, dir = b.vel.Normalized() });
                    for (int k = 0; k < 3; k++) Feather(b.pos + new Vec2(0, Bullets.Height));
                }
                if (hit || b.life <= 0f) birds.RemoveAt(i);
                else birds[i] = b;
            }
        }

        void CrowFan(Vec2 aim, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / (n - 1) - 0.5f;
                Crow(pos, aim.Rotated(t * Mth.DegToRad(n == 5 ? 84f : 63f)), 50f, 11f, 3.5f, 1.25f);
            }
            for (int i = 0; i < 6; i++) Feather(pos + new Vec2(g.Rnd.Range(-8f, 8f), -Chest + g.Rnd.Range(-10f, 14f)));
            g.Sfx("spit", n == 5 ? 0.7f : 0.85f, -2f);
        }

        void Volley(Player pl)
        {
            Vec2 aim = (pl.Center() - pos).Normalized();
            CrowFan(aim, 5);
            fan2T = 0.45f;                                   // and the rest of them, between the first
            fan2Aim = aim;
            if (phase >= 2)
                foreach (var d in decoy)
                {
                    if (d == null || d.removed || d.riseT > 0f) continue;
                    Crow(d.pos, (pl.Center() - d.pos).Normalized(), 46f, 8f, 3.3f, 1.0f);
                }
        }

        // ---- the swap: every figure bursts into crows, and he comes back as another one

        void BeginSwap(bool hop)
        {
            quick = hop;
            if (spr != null) spr.Play("burst", true);
            Mimic("burst");
            g.Sfx("roar", 1.7f, -8f);
            Go("swap_wind", Wait(hop ? 0.32f : 0.45f));
        }

        void Vanish()
        {
            var live = new List<int>();
            for (int i = 0; i < Posts; i++)
                if (decoy[i] != null && !decoy[i].removed && decoy[i].riseT <= 0f) live.Add(i);
            var pl = map.player;
            int j = -1;
            if (live.Count > 0) j = live[g.Rnd.Int(live.Count)];
            if (quick && pl != null)
            {
                // at the end he does not just hide, he runs: the far side of the field from the player
                foreach (int i in live)
                    if (post[i].DistanceTo(pl.pos) > post[j].DistanceTo(pl.pos)) j = i;
                if (j < 0)
                    for (int i = 0; i < Posts; i++)
                        if (i != at && (j < 0 || post[i].DistanceTo(pl.pos) > post[j].DistanceTo(pl.pos))) j = i;
            }
            if (j < 0 || at < 0)
            {
                Idle();
                Go("idle", 0.3f);
                return;
            }
            SetPresent(false);
            hidden = true;
            reversed = false;
            bursts.Add(new Burst { pos = pos, t0 = clock });
            foreach (var d in decoy)
            {
                if (d == null || d.removed) continue;
                d.hidden = true;
                bursts.Add(new Burst { pos = d.pos, t0 = clock });
            }
            // not all of the crows go with him: one from every figure comes looking for the player
            if (pl != null && !pl.dead)
            {
                Crow(pos, (pl.Center() - pos).Normalized().Rotated(g.Rnd.Range(-0.5f, 0.5f)), 40f, 9f, 3.3f, 1.1f);
                foreach (var d in decoy)
                    if (d != null && !d.removed) Crow(d.pos, (pl.Center() - d.pos).Normalized().Rotated(g.Rnd.Range(-0.5f, 0.5f)), 40f, 9f, 3.3f, 1.1f);
            }
            foreach (var cr in crows) cr.Startle(g.Rnd.Range(0f, 0.3f));
            g.Sfx("swing", 0.55f);
            g.Sfx("kill", 1.7f, -8f);
            Shake(1.5f);
            // trade places with one of them (or, with nobody left to trade with, just go)
            var swap = decoy[j];
            int old = at;
            if (swap != null)
            {
                decoy[old] = swap;
                decoy[j] = null;
                swap.post = old;
                swap.MoveTo(post[old]);
            }
            else noCount = true;
            at = j;
            Teleport(post[j]);
            RefreshPosts();
            Go("swap_gone", quick ? 0.5f : 0.7f);
        }

        void Reappear(Player pl)
        {
            SetPresent(true);
            hidden = false;
            Face(ToPlayer(pl));
            if (spr != null) spr.Play("appear", true);
            foreach (var d in decoy)
            {
                if (d == null || d.removed) continue;
                d.hidden = false;
                d.Play("appear");
            }
            sinceSwap = 0;
            said = 0;
            if (phase == 3) Stomp(pl);
            if (noCount)
            {
                // nobody to hide among, or no patience left: he lands, dresses the posts and strikes
                noCount = false;
                if (phase == 3 && DecoyCount() < Cap) Raise(pl);
                Go("landed", 0.4f);
                return;
            }
            stateLen = Wait(quick ? 0.95f : 1.5f);
            Go("counting", stateLen);
            if (!taught)
            {
                taught = true;
                g.Toast("Which one is counting? Only the real one has a lit eye. Hit him before he counts to three.");
            }
        }

        // ---- decoys

        /// A post nobody is on, at least `clear` from the player. -1 if there is none.
        int FreePost(Player pl, float clear)
        {
            int best = -1, seen = 0;
            for (int i = 0; i < Posts; i++)
            {
                if (i == at || decoy[i] != null) continue;
                if (pl != null && post[i].DistanceTo(pl.pos) < clear) continue;
                seen++;
                if (g.Rnd.Int(seen) == 0) best = i;
            }
            return best;
        }

        void BeginPlant()
        {
            acted = false;
            if (spr != null) spr.Play("plant", true);
            Mimic("plant");
            stateLen = 0.75f;
            Go("plant", stateLen);
        }

        void Raise(Player pl)
        {
            // one at a time at first, then in pairs; at the end he dresses every post he can
            int n = phase == 1 ? 1 : phase == 2 ? 2 : Cap;
            for (int k = 0; k < n && DecoyCount() < Cap; k++)
            {
                int i = FreePost(pl, 30f);
                if (i < 0) break;
                Dress(i, false);
                for (int m = 0; m < 6; m++) Page(post[i] + new Vec2(g.Rnd.Range(-8f, 8f), -g.Rnd.Range(4f, 30f)), 40f, -60f);
                map.bullets.SparkAt(post[i] + new Vec2(0, 6), Rgba.Hex("c8a552"), 8);
            }
            RefreshPosts();
            plantCd = 6f;
            g.Sfx("build", 0.8f, -4f);
            Shake(1f);
        }

        // ---- stilts: a walk between two posts, a ring from every step

        bool BeginStride(Player pl)
        {
            if (at < 0) return false;
            int dest = -1;
            float best = 0f;
            for (int i = 0; i < Posts; i++)
            {
                if (i == at || decoy[i] != null) continue;
                float d = post[i].DistanceTo(pos);
                if (d < 80f) continue;
                // walk past the player rather than away
                float score = -Math.Abs(d - 190f) - post[i].DistanceTo(pl.pos) * 0.4f + g.Rnd.Range(0f, 40f);
                if (dest < 0 || score > best) { dest = i; best = score; }
            }
            if (dest < 0) return false;
            strideFrom = pos;
            strideTo = post[dest];
            strideDest = dest;
            strideN = Mth.Clamp(Mth.RoundToInt(strideFrom.DistanceTo(strideTo) / 46f), 2, 5);
            strideI = 0;
            stepLen = Wait(0.62f);
            stepT = stepLen;
            at = -1;
            RefreshPosts();
            animSpeed = 4f / (stepLen * 7f);                 // four frames of the walk to a step
            if (spr != null) spr.Play("walk", true);
            Mimic("idle");
            Face(strideTo - strideFrom);
            g.Sfx("roar", 1.3f, -8f);
            Go("stride", 99f);
            return true;
        }

        void Stride(float dt, Player pl)
        {
            stepT -= dt;
            float k = 1f - Mth.Clamp(stepT / stepLen, 0f, 1f);
            k = k * k * (3f - 2f * k);
            Vec2 dir = (strideTo - strideFrom).Normalized();
            Teleport(strideFrom.Lerp(strideTo, (strideI + k) / strideN));
            Touch(pl, 15f, 12f, dir);
            if (stepT > 0f) return;
            strideI++;
            stepT = stepLen;
            Stomp(pl);
            if (strideI < strideN) return;
            Arrive();
            Recover(1.2f);
        }

        void Arrive()
        {
            at = strideDest;
            Teleport(post[at]);
            RefreshPosts();
            animSpeed = 1f;
        }

        /// A stilt comes down: a ring rolls out, with a gap somewhere near the player.
        void Stomp(Player pl)
        {
            Vec2 from = pos + new Vec2(0, -2);
            // the gap is never where the player stands: to one side, then the other
            gapSide = -gapSide;
            float gap = (pl.pos - from).Angle() + gapSide * g.Rnd.Range(0.6f, 0.95f);
            Wave(from, 10f, 118f, 2.3f, 13f, null, gap, 0.9f);
            map.bullets.SparkAt(pos + new Vec2(0, 6), Rgba.Hex("b79f7a"), 10);
            g.Sfx("break", 1.5f, -8f);
            Shake(2.5f);
        }

        void BeginWalkBack()
        {
            int dest = -1;
            float best = 1e9f;
            for (int i = 0; i < Posts; i++)
            {
                if (decoy[i] != null) continue;
                float d = post[i].DistanceTo(pos);
                if (d < best) { best = d; dest = i; }
            }
            if (dest < 0) dest = 0;
            strideDest = dest;
            strideTo = post[dest];
            animSpeed = 1f;
            if (spr != null) spr.Play("walk", true);
            Go("walkback", 99f);
        }

        // ---- the pole

        void BeginSweep()
        {
            if (spr != null) spr.Play("sweep_wind", true);
            float warn = 0.7f;
            var z = Blast(pos + new Vec2(0, -4), 54f, warn, def.damage);
            z.follow = this;
            z.followOffset = new Vec2(0, -4);
            z.knock = 1f;
            z.onFire = _ => Shake(3f);
            g.Sfx("roar", 1.5f, -8f);
            Go("sweep_wind", Wait(warn));
        }

        /// Every figure in the field brings its pole down toward the player.
        void BeginSlam(Player pl)
        {
            if (spr != null) spr.Play("slam_wind", true);
            Mimic("slam_wind");
            float warn = 0.9f;
            Vec2 target = pl.pos + new Vec2(0, -2);
            SlamLane(pos, target, warn, def.damage + 2f, true);
            foreach (var d in decoy)
                if (d != null && !d.removed && d.riseT <= 0f) SlamLane(d.pos, target, warn, 14f, false);
            Say("ALL TOGETHER");
            g.Sfx("roar", 1.2f, -6f);
            Go("slam_wind", Wait(warn));
        }

        void SlamLane(Vec2 from, Vec2 target, float warn, float damage, bool mine)
        {
            Vec2 d = target - from;
            float len = d.Length();
            if (len < 1f) return;
            d /= len;
            var z = Lane(from + new Vec2(0, -3) + d * 12f, from + d * Math.Min(300f, len + 56f), 16f, warn, damage, mine ? accent : Paper);
            if (mine) z.onFire = _ => { Shake(3.5f); g.Sfx("break", 0.9f, -4f); };
        }

        // ------------------------------------------------------------ motes: pages, feathers, embers

        void Add(Mote m)
        {
            m.t0 = clock;
            m.seed = g.Rnd.Int(1000);
            if (motes.Count >= MaxMotes) motes.RemoveAt(0);
            motes.Add(m);
        }

        void Page(Vec2 at, float speed, float lift = -20f)
        {
            Add(new Mote { kind = 0, p0 = at, v0 = new Vec2(g.Rnd.Range(-speed, speed), lift - g.Rnd.Range(0f, speed * 0.6f)), grav = 46f, life = g.Rnd.Range(0.9f, 1.5f) });
        }

        void Feather(Vec2 at)
        {
            Add(new Mote { kind = 1, p0 = at, v0 = new Vec2(g.Rnd.Range(-34f, 34f), g.Rnd.Range(-40f, -6f)), grav = 40f, life = g.Rnd.Range(0.7f, 1.2f) });
        }

        // ------------------------------------------------------------ drawing

        // Where the eye is, from the ground point, in every frame of the sheet (facing right).
        static readonly Dictionary<string, int[]> Eyes = new Dictionary<string, int[]>
        {
            { "sleep", new[] { 4, -70 } },
            { "wake", new[] { 4, -70, 4, -72, 2, -75, 2, -76 } },
            { "idle", new[] { 2, -75, 2, -75, 3, -74, 2, -74 } },
            { "walk", new[] { 6, -73, 7, -75, 7, -76, 6, -75, 6, -73, 5, -75, 5, -76, 6, -75 } },
            { "point", new[] { 1, -76, 3, -75, 6, -75 } },
            { "count", new[] { 6, -75, 7, -73 } },
            { "tally", new[] { 2, -73, 2, -73, 2, -73, 2, -73 } },
            { "caw", new[] { 1, -71, 0, -70, -2, -78, -1, -76 } },
            { "burst", new[] { 2, -70, 3, -62, 4, -56 } },
            { "appear", new[] { 4, -56, 3, -62, 2, -70 } },
            { "sweep_wind", new[] { 1, -75, -3, -75 } },
            { "sweep", new[] { 2, -75, 5, -75, 4, -75 } },
            { "slam_wind", new[] { 0, -75, -3, -77 } },
            { "slam", new[] { 3, -75, 7, -68, 7, -69 } },
            { "plant", new[] { 2, -76, 2, -74, 2, -75 } },
            { "hit", new[] { -3, -76 } },
            { "stunned", new[] { 8, -66, 8, -66 } },
            { "death", new[] { -3, -77, 1, -69, 6, -56, 8, -40 } },
        };

        bool EyeLit()
        {
            if (spr == null || !active || dying) return false;
            return spr.name != "sleep" && spr.name != "stunned" && !(spr.name == "appear" && spr.Frame == 0);
        }

        /// The middle of the eye, in the world.
        Vec2 EyeAt()
        {
            int x = 2, y = -75;
            if (spr != null && Eyes.TryGetValue(spr.name, out var t))
            {
                int i = Math.Min(spr.Frame, t.Length / 2 - 1);
                x = t[i * 2];
                y = t[i * 2 + 1];
            }
            Vec2 p = pos.Round();
            return new Vec2(p.x + (spr != null && spr.flip ? -x : x), p.y + y);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            float key = r.key;
            DrawMarks(r);
            r.layer = Layers.Sorted;
            r.key = key;
            if (!hidden)
            {
                DrawShadow(f, 14f);
                DrawSprite(f);
                if (EyeLit()) DrawEye(f);
                DrawStun(f);
            }
            DrawBursts(r);
            DrawMotes(r, key);
            DrawCrows(r);
            r.layer = Layers.Sorted;
            r.key = key;
        }

        void DrawEye(Frame f)
        {
            var r = f.world;
            Vec2 e = EyeAt();
            float pulse = 0.5f + 0.5f * MathF.Sin(clock * 7f);
            float hot = Math.Max(eyeFlare, phase == 3 ? 0.45f : 0f);
            // a small hard halo round the ember, and rays when it flares
            r.Rect(e.x - 2, e.y - 1, 4, 2, Ember.WithA(0.45f + 0.25f * pulse));
            r.Rect(e.x - 1, e.y - 2, 2, 4, Ember.WithA(0.45f + 0.25f * pulse));
            if (hot > 0.2f)
            {
                int len = 2 + (int)(hot * 3f) + ((int)(clock * 16f) % 2);
                var ray = Rgba.Hex("ffd27a").WithA(0.85f * hot);
                r.Rect(e.x - 2 - len, e.y - 1, len, 1, ray);
                r.Rect(e.x + 2, e.y, len, 1, ray);
                r.Rect(e.x, e.y - 2 - len, 1, len, ray);
                r.Rect(e.x - 1, e.y + 2, 1, len, ray);
                r.Rect(e.x - 1, e.y - 1, 2, 2, Rgba.Hex("fff3c4"));
            }
            f.Light(e, Ember, 26f + 30f * hot + 3f * pulse, 0.5f + 0.5f * hot);
        }

        /// Tally strokes in the marked circles: one, two, three, four, and the fifth across.
        void DrawMarks(RenderList r)
        {
            if (marks.Count == 0) return;
            r.layer = Layers.Decal;
            r.key = 2;
            bool on = (int)(clock * 10f) % 2 == 0;
            var ink = Paper.WithA(on ? 0.95f : 0.75f);
            foreach (var m in marks)
            {
                if (m.z.done || m.z.fired) continue;
                Vec2 c = m.z.pos.Round();
                int bars = Math.Min(m.n, 4);
                float x0 = c.x - (bars * 5 - 3) * 0.5f;
                for (int i = 0; i < bars; i++) r.Rect(MathF.Round(x0 + i * 5), c.y - 6, 2, 12, ink);
                if (m.n >= 5) r.Line(new Vec2(x0 - 4, c.y + 4), new Vec2(x0 + 21, c.y - 4), 2f, ink);
            }
        }

        void DrawBursts(RenderList r)
        {
            if (bursts.Count == 0 || !g.Art.HasProp("tallyman_burst")) return;
            foreach (var b in bursts)
            {
                float t = clock - b.t0;
                int fr = b.reverse ? 5 - (int)(t * 14f) : (int)(t * 13f);
                if (fr < (b.reverse ? 1 : 0) || fr > 5) continue;
                r.layer = Layers.Sorted;
                r.key = b.pos.y + 0.5f;
                r.Prop("tallyman_burst", MathF.Round(b.pos.x), MathF.Round(b.pos.y), fr);
            }
        }

        void DrawMotes(RenderList r, float key)
        {
            if (motes.Count == 0) return;
            foreach (var m in motes)
            {
                float t = clock - m.t0;
                if (t < 0f || t >= m.life) continue;
                Vec2 p = m.p0 + m.v0 * t * (m.kind == 2 ? 1f : 1f / (1f + t * 1.4f)) + new Vec2(0, 0.5f * m.grav * t * t);
                float fade = Mth.Clamp((m.life - t) * 4f, 0f, 1f);
                if (m.kind == 2)
                {
                    // an ember falling from the eye
                    r.layer = Layers.Sorted;
                    r.key = key + 0.1f;
                    var c = t < m.life * 0.5f ? Rgba.Hex("ffc45a") : t < m.life * 0.8f ? Ember : Rgba.Hex("a8432a");
                    r.Rect(MathF.Round(p.x), MathF.Round(p.y), 1, t < 0.3f ? 2 : 1, c.WithA(fade));
                    continue;
                }
                p.x += MathF.Sin(t * 7f + m.seed) * 4f;
                r.layer = Layers.Fx;
                r.key = 0;
                string name = m.kind == 0 ? "tallyman_page" : "tallyman_feather";
                int frames = m.kind == 0 ? 4 : 3;
                r.Prop(name, MathF.Round(p.x), MathF.Round(p.y), ((int)(t * 9f) + m.seed) % frames, m.seed % 2 == 0, new Rgba(1, 1, 1, fade));
            }
        }

        /// The crows in the air: a shadow on the ground and the bird above it,
        /// sorted among the figures like anything else that stands in the field.
        void DrawCrows(RenderList r)
        {
            for (int i = 0; i < birds.Count; i++)
            {
                var b = birds[i];
                Vec2 p = b.pos.Round();
                float fade = Mth.Clamp(b.life * 4f, 0f, 1f);
                // out of the coat and down to striking height
                float high = MathF.Round(-Bullets.Height + (Chest + Bullets.Height) * Mth.Clamp(1f - b.age / 0.45f, 0f, 1f));
                r.layer = Layers.Sorted;
                r.key = p.y + 2f;
                r.Sprite(g.Art.Shadows, 0, 0, 12, 5, p.x, p.y + 2, 6, 2, false, new Rgba(1, 1, 1, fade));
                bool diving = b.vel.Length() > 96f;
                int fr = diving ? 1 : (int)(b.age * 11f + b.seed) % 4;
                r.Prop("tallyman_crow", p.x, p.y - high, fr, b.vel.x < 0f, new Rgba(1, 1, 1, fade));
            }
        }
    }

    /// A scarecrow dressed to look like him. The same drawing with the eye
    /// out. One hit and it bursts into crows.
    public sealed class TallyDecoy : BossPart
    {
        readonly TallymanBoss boss;
        public int post;
        public float riseT;
        public bool asleep, hidden;
        bool burst;

        public TallyDecoy(TallymanBoss boss, int post) : base(boss)
        {
            this.boss = boss;
            this.post = post;
            radius = 10f;
            height = 9f;
            mult = 0f;
            onHit = (part, amount, info) =>
            {
                // nothing in the world changes inside a hit: the burst happens after the step
                if (!burst && riseT <= 0f && !hidden)
                {
                    burst = true;
                    map.Defer(() => boss.DecoyBurst(this));
                }
                return true;
            };
        }

        public override float DrawExtent => 200f;

        public override void Start()
        {
            base.Start();
            if (g.Art.bosses.TryGetValue("tallyman_decoy", out var art)) spr = new SpriteAnim(art, asleep ? "sleep" : "appear");
            else prop = "scarecrow";
        }

        public void Play(string anim)
        {
            if (spr != null) spr.Play(anim, true);
        }

        public override void Step(float dt)
        {
            base.Step(dt);
            if (riseT > 0f)
            {
                riseT -= dt;
                if (riseT <= 0f && spr != null) spr.Play("idle");
            }
            bool present = !hidden && riseT <= 0f;
            hittable = present;
            if (body != null) body.enabled = !hidden;
            var pl = map.player;
            if (pl != null && !asleep && spr != null && Math.Abs(pl.pos.x - pos.x) > 3f) flip = pl.pos.x < pos.x;
        }

        /// Fall in a heap (he miscounted, or he is dead). The heap is only a picture.
        public void Collapse()
        {
            if (spr == null || !spr.art.anims.TryGetValue("fall", out var a)) return;
            map.corpses.Add(new Corpse { art = spr.art, anim = a, pos = pos, flip = flip });
        }

        public override void Draw(Frame f)
        {
            if (hidden) return;
            Vec2 p = pos.Round();
            f.world.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = p.x - 14, y = p.y - 5, w = 28, h = 10, tint = Rgba.White });
            base.Draw(f);
        }
    }

    /// A crow on the fence. It flaps up when the scarecrows burst, and
    /// leaves for good when the count stops.
    public sealed class TallyCrow : Entity
    {
        public Vec2 home;
        public float lift;
        public bool flip;
        int mode;                   // 0 perched, 1 up and back, 2 leaving
        float t, wait, lookT;
        int look;
        Vec2 vel;

        public TallyCrow() { steps = true; }

        public override float DrawExtent => 120f;

        public void Startle(float after)
        {
            if (mode != 0) return;
            mode = 1;
            wait = after;
            t = 0f;
        }

        public void Leave(float after)
        {
            if (mode == 2) return;
            mode = 2;
            wait = after;
            t = 0f;
            vel = new Vec2(flip ? -50f : 50f, -70f);
        }

        public override void Step(float dt)
        {
            if (mode == 0)
            {
                lookT -= dt;
                if (lookT <= 0f)
                {
                    lookT = g.Rnd.Range(0.8f, 3.2f);
                    look = g.Rnd.Int(3);
                }
                return;
            }
            if (wait > 0f) { wait -= dt; return; }
            t += dt;
            if (mode == 1 && t >= 1.5f)
            {
                mode = 0;
                pos = home;
            }
            else if (mode == 2)
            {
                vel += new Vec2(vel.x * 0.6f, -50f) * dt;
                pos += vel * dt;
                if (t > 3.5f) Remove();
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            if (mode == 0 || wait > 0f)
            {
                r.Prop("tallyman_crow_perch", p.x, p.y - lift, look == 1 ? 1 : look == 2 ? 2 : 0, flip);
                return;
            }
            float up = mode == 1 ? MathF.Sin(Mth.Pi * t / 1.5f) * 22f : 0f;
            float sway = mode == 1 ? MathF.Sin(t * 5f) * 7f : 0f;
            r.Prop("tallyman_crow", p.x + MathF.Round(sway), p.y - lift - 4 - MathF.Round(up), (int)(t * 12f) % 4, flip);
        }
    }
}
