// Brood Sow Marrow, Mother of the Wallow: an enormous pale sow with a ridge of
// rootglass through her back, in a churned sty with four wallows.
//
// The idea: she goes under. A mound follows you, and where it stops she comes
// up. Her litter does the chasing while she is down. The fight opens with it:
// she leaves her bed as a mound and comes up beside the player.
//
// Phase 1 "Trample":   short marked charges. She only ever runs along her own
//                      length, so the answer is to step off her line; mud
//                      carries on ahead of her when she digs in to stop.
//                      Litters of three piglets climb out of the wallows.
// Phase 2 "Under":     at 65% she burrows, tracks, and erupts in a marked
//                      circle, then rears for a second and a half. She also
//                      flings an arc of clods that land as slowing mud.
// Phase 3 "Farrowing": at 30% she calls the litter home, and the call rolls
//                      out in rings. Every piglet that reaches her heals her,
//                      so they have to be stopped first. Then double charges,
//                      faster, with mud coming off both flanks.
//
// Openings: her belly whenever she rears (hits from the front do 1.6x), and
// the wallows: a charge that runs into one leaves her stuck for two seconds,
// stunned, and the wallow churned dry for a while afterwards.
//
// Built on BossBase like every other boss. Two helper entities live at the
// bottom of this file: the wallows, and the piglets on their way home.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class BroodSowBoss : BossBase
    {
        public const float WallowR = 40f;
        public const string PigletId = "sow_piglet";
        const int MaxPiglets = 6;
        const float LaneW = 46f;
        static readonly Rgba Mud = Rgba.Hex("6a5038"), MudDark = Rgba.Hex("3f1c17"), MudLight = Rgba.Hex("97825e");
        static readonly Rgba Teal = Rgba.Hex("4fc7b4"), Wood = Rgba.Hex("8c7458"), Gold = Rgba.Hex("f7d16d");
        /// Flying mud is drawn paler than the mud it came from, so it shows against the field.
        static readonly Rgba Clay = Rgba.Hex("d9b98a");

        struct Clod { public Vec2 from, to; public float t, dur; public int spin; }
        struct Splash { public Vec2 pos; public float t; }
        struct Mark { public Vec2 pos; public float t; public bool flip; }
        struct Runner { public Vec2 pos, dir; public float phase; }

        readonly List<SowWallow> wallows = new List<SowWallow>();
        readonly List<string> plan = new List<string>();
        readonly List<SowWallow> litterFrom = new List<SowWallow>();
        readonly List<Vec2> sprayAt = new List<Vec2>();
        readonly List<Clod> clods = new List<Clod>();
        readonly List<Splash> splashes = new List<Splash>();
        readonly List<Mark> trail = new List<Mark>();
        readonly List<Runner> scatter = new List<Runner>();
        BossPart headPart, rumpPart;
        public bool shown;                      // above ground: solid and hittable
        bool belly, bellyTold, stuck, toldStuck, toldLitter, callSpawned, intro;
        SowWallow stuckIn;
        Vec2 chargeDir = Vec2.Right;
        float chargeLen, chargeGone, underAge, callDelay, ringT, flinchT, sinceHit = 9f, trailD, dustD, flankD, dieClock, glow, introSide = 1f;
        int chargesLeft;
        bool chargeHit;
        Zone pawZone, runZone;

        public BroodSowBoss()
        {
            bodyY = 14f;
            bodyR = 24f;
        }

        protected override float TextHeight => 88f;
        float FaceSign => spr != null && spr.flip ? -1f : 1f;
        float WalkSpeed => def.speed * (phase == 1 ? 0.40f : phase == 2 ? 0.46f : 0.55f);

        // ------------------------------------------------------------ the sty

        protected override void OnStart()
        {
            // she starts the fight under the mud
            SetPresent(false);
        }

        public override void BuildArena()
        {
            Vec2 c = ArenaCenter;
            // Her bed is just inside the way in, so the heap and the spines poking out of it
            // can be seen breathing from the gap in the fence before the fight starts.
            Teleport(new Vec2(c.x + 4f, ArenaBox.Bottom - 84f).Round());
            map.AddDecor("brood_sow_mud_b", pos + new Vec2(-22, 2), false, true);
            map.AddDecor("brood_sow_mud_b", pos + new Vec2(26, -4), true, true);
            map.AddDecor("brood_sow_mud_a", pos + new Vec2(4, 12), false, true);

            // four wallows, one toward each corner
            Vec2[] at = { new Vec2(-196, -74), new Vec2(160, -92), new Vec2(-176, 66), new Vec2(190, 52) };
            for (int i = 0; i < at.Length; i++)
            {
                var w = new SowWallow { pos = (c + at[i] + floor.Jitter(8f)).Round(), offset = i * 0.37f };
                map.AddNow(w);
                wallows.Add(w);
                // The slowing ground. A ring zone as wide as its own radius covers the whole
                // disc and draws nothing but dots in the pool's own colour (see the report).
                map.zones.Add(new Zone
                {
                    shape = ZoneShape.Ring, pos = w.pos, radius = WallowR * 0.5f, width = WallowR, warn = 0f, live = 1e9f,
                    slow = 0.55f, color = MudDark.WithA(0f), tag = "wallow",
                });
                map.AddDecor("brood_sow_mud_c", w.pos + new Vec2(i % 2 == 0 ? 40 : -42, 14), i % 2 == 1, true);
            }

            // what is left of the sty: a pen around her bed, broken open, and strays further out
            Sty(pos + new Vec2(-84, -30), 0, false);
            Sty(pos + new Vec2(-40, -56), 1, false);
            Sty(pos + new Vec2(40, -58), 0, true);
            Sty(pos + new Vec2(88, -26), 1, true);
            Sty(pos + new Vec2(-96, 34), 1, true);
            Sty(pos + new Vec2(92, 38), 0, false);
            Sty(c + new Vec2(-250, -6), 0, false);
            Sty(c + new Vec2(262, -20), 1, true);
            Sty(c + new Vec2(-40, -128), 0, true);
            Sty(c + new Vec2(48, -70), 1, false);
            Trough(c + new Vec2(-110, -40), false);
            Trough(c + new Vec2(244, 132), true);

            // churned ground, and what the litter left
            Vec2[] mud = { new Vec2(-250, -130), new Vec2(-90, -150), new Vec2(70, -150), new Vec2(262, -130), new Vec2(-270, 140), new Vec2(-60, 20), new Vec2(100, 0), new Vec2(270, 120), new Vec2(-110, 60), new Vec2(20, -40), new Vec2(-150, 150), new Vec2(130, 150) };
            string[] kinds = { "brood_sow_mud_a", "brood_sow_mud_c", "brood_sow_mud_b" };
            for (int i = 0; i < mud.Length; i++)
                map.AddDecor(kinds[i % 3], c + mud[i] + floor.Jitter(10f), i % 2 == 0, true);
            map.AddDecor("bones", c + new Vec2(-226, -96), false, true);
            map.AddDecor("bones", c + new Vec2(204, 132), true, true);
            map.AddDecor("skull", c + new Vec2(-96, -30), false, true);
        }

        void Sty(Vec2 at, int frame, bool flip)
        {
            var o = new Obstacle("brood_sow_fence") { frame = frame, flip = flip, w = 32f, h = 6f, footY = -3f, blocksShots = false, group = "sty", chip = Wood };
            o.pos = at.Round();
            map.AddNow(o);
        }

        void Trough(Vec2 at, bool flip)
        {
            var o = new Obstacle("brood_sow_trough") { flip = flip, w = 34f, h = 9f, footY = -5f, blocksShots = false, group = "sty", chip = Wood };
            o.pos = at.Round();
            map.AddNow(o);
        }

        SowWallow WallowAt(Vec2 p, float within)
        {
            foreach (var w in wallows)
                if (!w.removed && w.pos.DistanceSqTo(p) < within * within) return w;
            return null;
        }

        float MudSlow(Vec2 p) => WallowAt(p, WallowR) != null ? 0.55f : 1f;

        // ------------------------------------------------------------ small helpers

        /// Catch her breath: the gap in which she can be hit freely. Shorter when she is desperate.
        void Rest(float seconds) { Go("idle", phase == 3 ? seconds * 0.7f : seconds); }

        void Play(string anim, bool restart = false) { if (spr != null) spr.Play(anim, restart); }

        void FaceX(float dx)
        {
            if (Math.Abs(dx) < 6f) return;
            Face(new Vec2(dx, 0f));
        }

        /// Where her ground point may be: far enough off the fence that there is always
        /// room for a person between it and her body, so nobody is squeezed through it.
        Vec2 Keep(Vec2 p)
        {
            var b = ArenaBox;
            return new Vec2(Mth.Clamp(p.x, b.x + 46f, b.Right - 46f), Mth.Clamp(p.y, b.y + 54f, b.Bottom - 28f));
        }

        bool Kept(Vec2 p)
        {
            var b = ArenaBox;
            return p.x >= b.x + 46f && p.x <= b.Right - 46f && p.y >= b.y + 54f && p.y <= b.Bottom - 28f;
        }

        /// Above ground (solid, hittable) or under it.
        void SetShown(bool on)
        {
            shown = on;
            SetPresent(on);
            SyncParts();
        }

        /// The sow is far wider than one circle: her head and her rump are
        /// hittable pieces that follow the body and pass their hits on.
        void SyncParts()
        {
            float s = FaceSign;
            SyncPart(headPart, pos + new Vec2(s * 42f, 0f));
            SyncPart(rumpPart, pos + new Vec2(-s * 34f, 0f));
        }

        void SyncPart(BossPart part, Vec2 at)
        {
            if (part == null || part.removed) return;
            part.MoveTo(at);
            part.hittable = shown && !dying;
            // These pieces jump when she turns and trail her when she runs. They must never
            // land on the player and shove them (through a fence, in the worst case), so a
            // piece the player is standing in stops being solid until they have stepped out.
            var pl = map.player;
            bool onPlayer = pl != null && pl.Center().DistanceTo(at + new Vec2(0, -part.height)) < part.radius + 7f;
            if (part.body != null) part.body.enabled = shown && !dying && !onPlayer;
        }

        void AddSplash(Vec2 at)
        {
            if (splashes.Count >= 24) splashes.RemoveAt(0);
            splashes.Add(new Splash { pos = at });
        }

        int Piglets()
        {
            int n = 0;
            foreach (var e in map.entities)
            {
                if (e.removed) continue;
                if (e is HomePiglet || (e is Enemy en && en.enemyId == PigletId)) n++;
            }
            return n;
        }

        int HomeCount()
        {
            int n = 0;
            foreach (var e in map.entities)
                if (!e.removed && e is HomePiglet) n++;
            return n;
        }

        /// Pick which wallows the next litter climbs out of, and set them bubbling.
        void CallLitter(int n, float after)
        {
            litterFrom.Clear();
            if (n <= 0 || wallows.Count == 0) return;
            int start = g.Rnd.Int(wallows.Count);
            for (int i = 0; i < n; i++)
            {
                var w = wallows[(start + i) % wallows.Count];
                litterFrom.Add(w);
                w.Bubble(after + 0.25f);
            }
        }

        Vec2 LitterSpot(SowWallow w, int i) => w.pos + Vec2.FromAngle(i * 2.4f + w.offset * 9f) * 14f;

        // ------------------------------------------------------------ the fight

        public override void Activate()
        {
            base.Activate();
            headPart = Spawn(new BossPart(this) { radius = 17f, height = 12f }, pos);
            rumpPart = Spawn(new BossPart(this) { radius = 17f, height = 12f }, pos);
            headPart.hittable = rumpPart.hittable = false;
            Go("wake", 0.8f);
            Shake(3f);
        }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            flinchT = Math.Max(0f, flinchT - dt);
            sinceHit += dt;
            HoldTheFence();
            Animate();
            if (stuck && stuckIn != null) Teleport(pos.Lerp(stuckIn.pos + new Vec2(-FaceSign * 4f, 10f), Math.Min(1f, 7f * dt)));
            SyncParts();
            float want = phase == 3 ? 0.20f + 0.06f * MathF.Sin(clock * 7f) : 0.10f;
            if (state == "rear" || state == "call" || state == "squeal") want = 0.32f;
            glow = Mth.Lerp(glow, want, Math.Min(1f, 5f * dt));
            for (int i = clods.Count - 1; i >= 0; i--)
            {
                var c = clods[i];
                c.t += dt;
                if (c.t >= c.dur) clods.RemoveAt(i);
                else clods[i] = c;
            }
            for (int i = splashes.Count - 1; i >= 0; i--)
            {
                var s = splashes[i];
                s.t += dt;
                if (s.t >= 0.4f) splashes.RemoveAt(i);
                else splashes[i] = s;
            }
            for (int i = trail.Count - 1; i >= 0; i--)
            {
                var m = trail[i];
                m.t += dt;
                if (m.t >= 5f) trail.RemoveAt(i);
                else trail[i] = m;
            }
        }

        void Animate()
        {
            if (spr == null) return;
            string a = "idle";
            switch (state)
            {
                case "stalk": a = "walk"; break;
                case "paw": a = "paw"; break;
                case "charge": a = "charge"; break;
                case "squeal":
                case "call": a = "call"; break;
                case "dive": a = "dive"; break;
                case "rear": a = spr.name == "erupt" && !spr.done ? "erupt" : "rear"; break;
                case "drop": a = "drop"; break;
                case "scoop": a = "scoop"; break;
                case "fling": a = "fling"; break;
                case "stunned": a = stuck ? "stuck" : "dazed"; break;
                default: a = flinchT > 0f ? "hit" : "idle"; break;
            }
            spr.Play(a);
            spr.tint = phase == 3 ? new Rgba(1f, 0.90f, 0.88f) : Rgba.White;
        }

        protected override void Fight(float dt, Player pl)
        {
            stateT -= dt;
            Vec2 to = pl.pos - pos;
            switch (state)
            {
                case "wake":
                    if (stateT <= 0f)
                    {
                        // the heap collapses: she is on her way, under the ground
                        Burst(20);
                        intro = true;
                        introSide = pl.pos.x < ArenaCenter.x ? 1f : -1f;
                        underAge = 0f;
                        trailD = 0f;
                        Go("under", 3.2f);
                    }
                    break;
                case "idle":
                    FaceX(to.x);
                    if (stateT <= 0f) NextAttack(pl);
                    break;
                case "stalk":
                    Stalk(dt, pl);
                    break;
                case "paw":
                    if (stateT <= 0f) StartCharge();
                    break;
                case "charge":
                    Charge(dt, pl);
                    break;
                case "squeal":
                    if (stateT <= 0f)
                    {
                        DropLitter();
                        Rest(0.8f);
                    }
                    break;
                case "dive":
                    if (stateT <= 0f) GoUnder();
                    break;
                case "under":
                    Under(dt, pl);
                    break;
                case "surfacing":
                    if (stateT <= 0f) Erupt(pl);
                    break;
                case "rear":
                    if (stateT <= 0f)
                    {
                        belly = false;
                        Go("drop", 0.4f);
                        Shake(3f);
                        g.Sfx("swing", 0.6f, -4f);
                    }
                    break;
                case "drop":
                    if (stateT <= 0f) Rest(0.7f);
                    break;
                case "scoop":
                    if (stateT <= 0f) Fling();
                    break;
                case "fling":
                    if (stateT <= 0f) Rest(0.9f);
                    break;
                case "call":
                    Call(dt);
                    break;
                default:
                    if (stateT <= 0f) Rest(0.5f);
                    break;
            }
        }

        void NextAttack(Player pl)
        {
            if (plan.Count == 0)
            {
                if (phase == 1) plan.AddRange(new[] { "charge", "charge", "litter" });
                else if (phase == 2) plan.AddRange(new[] { "burrow", "charge", "spray", "charge" });
                else plan.AddRange(new[] { "call", "charge2", "burrow", "spray" });
            }
            string a = plan[0];
            plan.RemoveAt(0);
            switch (a)
            {
                case "charge":
                    chargesLeft = 1;
                    Go("stalk", 1.5f);
                    break;
                case "charge2":
                    chargesLeft = 2;
                    Go("stalk", 0.9f);
                    break;
                case "litter":
                {
                    int n = Math.Min(3, MaxPiglets - Piglets());
                    if (n < 2)
                    {
                        Rest(0.1f);
                        break;
                    }
                    CallLitter(n, Wait(0.9f));
                    Go("squeal", Wait(0.9f));
                    g.Sfx("roar", 1.8f, -6f);
                    if (!toldLitter)
                    {
                        toldLitter = true;
                        Say("The wallows are stirring");
                    }
                    break;
                }
                case "burrow":
                    // the litter does the chasing while she is down
                    CallLitter(Piglets() <= 4 ? Math.Min(3, MaxPiglets - Piglets()) : 0, 0.55f);
                    Go("dive", 0.55f);
                    Play("dive", true);
                    g.Sfx("swing", 0.5f);
                    break;
                case "spray":
                    BeginScoop(pl);
                    break;
                case "call":
                    BeginCall();
                    break;
            }
        }

        // ---- trample

        void Stalk(float dt, Player pl)
        {
            // get level with the player, a charge's length away
            Vec2 to = pl.pos - pos;
            float side = to.x >= 0f ? -1f : 1f;
            float gap = Mth.Clamp(Math.Abs(to.x), 84f, 200f);
            Vec2 target = Keep(new Vec2(pl.pos.x + side * gap, pl.pos.y));
            Vec2 mv = target - pos;
            float left = mv.Length();
            bool there = left <= 5f;
            if (!there) Slide(mv / left * Math.Min(left, WalkSpeed * MudSlow(pos) * dt));
            FaceX(to.x);
            bool level = Math.Abs(to.y) < 18f && Math.Abs(to.x) > 70f;
            if (stateT <= 0f || there || (level && stateT < 1.0f)) BeginPaw(pl, false);
        }

        void BeginPaw(Player pl, bool quick)
        {
            Vec2 d = pl.pos - pos;
            float sx = Math.Abs(d.x) > 8f ? Math.Sign(d.x) : FaceSign;
            float ax = Math.Max(Math.Abs(d.x), 40f);
            chargeDir = new Vec2(sx * ax, Mth.Clamp(d.y, -0.7f * ax, 0.7f * ax)).Normalized();
            Face(chargeDir);
            Vec2 o = pos + new Vec2(0, -6);
            float len = Mth.Clamp(d.Length() + 80f, 150f, phase == 1 ? 250f : 290f);
            for (int i = 0; i < 28 && len > 40f && !Kept(pos + chargeDir * len); i++) len -= 10f;
            chargeLen = len;
            float warn = quick ? 0.55f : phase == 1 ? 0.85f : phase == 2 ? 0.75f : 0.62f;
            pawZone = Lane(o + chargeDir * 30f, o + chargeDir * (30f + len), LaneW, warn, def.damage);
            // the lane only warns: the charge itself does the hurting
            pawZone.onFire = z => { z.damage = 0f; z.done = true; };
            Go("paw", Wait(warn));
            g.Sfx("roar", 1.5f, -8f);
        }

        void StartCharge()
        {
            Go("charge", 3f);
            chargeHit = false;
            chargeGone = 0f;
            Vec2 o = pos + new Vec2(0, -6);
            // the lane ahead of her stays marked while she runs it; it never goes off by itself
            runZone = Lane(o + chargeDir * 30f, o + chargeDir * (30f + chargeLen), LaneW, 60f, def.damage);
            g.Sfx("roar", 1.4f, -6f);
        }

        void Charge(float dt, Player pl)
        {
            float speed = def.speed * (phase == 3 ? 1.6f : 1.35f);
            var hit = Slide(chargeDir * speed * dt);
            chargeGone += speed * dt;
            Vec2 o = pos + new Vec2(0, -6);
            if (runZone != null) runZone.pos = o + chargeDir * Math.Min(30f, Math.Max(0f, chargeLen - chargeGone));
            dustD += speed * dt;
            if (dustD > 22f)
            {
                dustD = 0f;
                map.bullets.SparkAt(pos - chargeDir * 30f, MudLight, 3);
            }
            // in a frenzy the mud comes off her flanks as she runs
            if (phase == 3)
            {
                flankD += speed * dt;
                if (flankD > 32f)
                {
                    flankD = 0f;
                    Vec2 side = chargeDir.Orthogonal();
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vec2 d = (side * k - chargeDir * 0.35f).Normalized();
                        Shoot(o + d * 22f, d, 64f, 9f, 105f, Clay, 3f);
                    }
                }
            }
            // trampled: anywhere along her length
            if (!chargeHit && pl.invuln <= 0f)
            {
                Vec2 a = o - chargeDir * 28f, ab = chargeDir * 64f;
                Vec2 f = pl.pos + new Vec2(0, -2);
                float t = Mth.Clamp((f - a).Dot(ab) / ab.LengthSq(), 0f, 1f);
                if (f.DistanceTo(a + ab * t) < 21f)
                {
                    chargeHit = true;
                    pl.TakeDamage(Dmg(def.damage), new HitInfo { hasDir = true, dir = chargeDir });
                }
            }
            // into a wallow at speed: stuck
            if (chargeGone > 34f)
            {
                var w = WallowAt(pos + new Vec2(0, -4), 27f);
                if (w != null && !w.Drained)
                {
                    Bog(w);
                    return;
                }
            }
            if (hit != null && hit.owner is Obstacle ob && ob.group == "sty") Smash(ob);
            else if (hit != null)
            {
                EndCharge(pl, true);
                return;
            }
            else if (!Kept(pos + chargeDir * 3f))
            {
                EndCharge(pl, false);
                return;
            }
            if (chargeGone >= chargeLen) EndCharge(pl, false);
        }

        void EndCharge(Player pl, bool bumped)
        {
            if (runZone != null) runZone.done = true;
            runZone = null;
            chargesLeft--;
            // she digs in to stop, and what she ploughs up carries on ahead of her
            if (!bumped)
            {
                int half = phase == 3 ? 3 : 2;
                for (int i = -half; i <= half; i++)
                {
                    Vec2 d = chargeDir.Rotated(i * 0.24f);
                    Shoot(pos + new Vec2(0, -6) + d * 46f, d, 84f + 6f * Math.Abs(i), 9f, 120f, Clay, 3f);
                }
                map.bullets.SparkAt(pos + new Vec2(0, -6) + chargeDir * 44f, MudLight, 10);
                g.Sfx("spit", 0.7f, -6f);
            }
            if (bumped)
            {
                map.bullets.SparkAt(pos + new Vec2(0, -10) + chargeDir * 40f, Wood, 12);
                Shake(4f);
                g.Sfx("break", 0.7f, -4f);
            }
            if (chargesLeft > 0 && pl != null && !bumped) BeginPaw(pl, true);
            else
            {
                chargesLeft = 0;
                Rest(bumped ? 1.4f : phase == 3 ? 1.1f : 0.9f);
            }
        }

        void Bog(SowWallow w)
        {
            if (runZone != null) runZone.done = true;
            runZone = null;
            chargesLeft = 0;
            stuck = true;
            stuckIn = w;
            w.Bubble(2.4f);
            for (int i = 0; i < 5; i++) AddSplash(w.pos + Vec2.FromAngle(i * 1.3f + 0.4f) * new Vec2(40f, 24f));
            map.bullets.SparkAt(w.pos + new Vec2(0, -8), Mud, 26);
            Shake(5f);
            Stun(2.2f, "STUCK IN THE WALLOW: hit her now!");
            if (!toldStuck)
            {
                toldStuck = true;
                g.Toast("Marrow ran into a wallow and is stuck fast. Make her charge through them.");
            }
        }

        void Smash(Obstacle ob)
        {
            if (ob.removed) return;
            map.AddDecor("brood_sow_fence_bits", ob.pos + new Vec2(0, -2), ob.flip, true);
            map.bullets.SparkAt(ob.pos + new Vec2(0, -8), Wood, 18);
            ob.Remove();
            g.Sfx("break", 1.2f, -4f);
            Shake(2.5f);
        }

        // ---- the litter

        void DropLitter()
        {
            for (int i = 0; i < litterFrom.Count; i++)
            {
                if (Piglets() + i >= MaxPiglets) break;
                Vec2 at = LitterSpot(litterFrom[i], i);
                Summon(PigletId, at);
                AddSplash(at);
            }
            if (litterFrom.Count > 0) g.Sfx("spit", 1.4f, -4f);
            litterFrom.Clear();
        }

        // ---- under

        void GoUnder()
        {
            AddSplash(pos + new Vec2(FaceSign * 30f, 0));
            AddSplash(pos + new Vec2(-FaceSign * 20f, 2));
            SetShown(false);
            DropLitter();
            underAge = 0f;
            trailD = 0f;
            Go("under", phase == 3 ? 2.6f : 3.2f);
            Shake(2f);
        }

        void Under(float dt, Player pl)
        {
            underAge += dt;
            // the first time she comes up beside the player, in plain sight: a greeting, and a lesson
            Vec2 goal = intro ? Keep(pl.pos + new Vec2(introSide * 120f, -4f)) : pl.pos;
            Vec2 to = goal - pos;
            float d = to.Length();
            float sp = intro ? 210f : (phase == 3 ? 112f : 96f) * MudSlow(pos);
            if (d > 3f)
            {
                float step = Math.Min(d, sp * dt);
                Teleport(Keep(pos + to / d * step));
                trailD += step;
                if (trailD > 15f)
                {
                    trailD = 0f;
                    if (trail.Count >= 18) trail.RemoveAt(0);
                    trail.Add(new Mark { pos = pos, flip = g.Rnd.Chance(0.5f) });
                    if (g.Rnd.Chance(0.3f)) g.Sfx("roll", 0.5f, -14f);
                }
            }
            if (stateT <= 0f || (intro ? d < 6f : d < 10f && underAge > 1.1f))
            {
                // the first time, the litter comes up with her
                if (intro) CallLitter(3, 0.9f);
                float warn = phase == 3 ? 0.75f : 0.9f;
                Blast(pos + new Vec2(0, -4), 50f, warn, 34f);
                Go("surfacing", Wait(warn));
                g.Sfx("roar", 0.7f, -5f);
            }
        }

        /// The fence round the field is thin, and a body that several others are pressing on
        /// at once (six piglets will do it) can be pushed clean through it by the collision
        /// world. A fight cannot be allowed to end with the player locked outside, so while
        /// it lasts the fence holds: anyone squeezed out is set back just inside.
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

        /// She is about to be solid again, possibly right where the player is standing
        /// (they rolled through the blast, or it could not reach them). Two bodies in one
        /// place get pushed apart by the collision world in whatever direction is shortest,
        /// and next to a fence that can be straight through it. So the player is stepped
        /// out to the nearest clear spot inside the field first.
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

        void Erupt(Player pl)
        {
            MakeRoom(pl);
            SetShown(true);
            FaceX(pl.pos.x - pos.x);
            // whatever of the sty stood here does not stand any more
            var under = new List<Obstacle>();
            foreach (var e in map.entities)
                if (!e.removed && e is Obstacle ob && ob.group == "sty" && Math.Abs(ob.pos.x - pos.x) < 74f && Math.Abs(ob.pos.y - pos.y) < 22f) under.Add(ob);
            foreach (var ob in under) Smash(ob);
            belly = true;
            bellyTold = false;
            Play("erupt", true);
            Go("rear", intro ? 1.3f : 1.85f);
            if (intro) DropLitter();
            intro = false;
            Burst(40);
            Shake(6f);
            g.Sfx("break", 0.6f);
            // and the ground she came through goes with her: slow clods, outward
            if (phase >= 2)
            {
                int n = phase == 3 ? 16 : 12;
                float turn = g.Rnd.Float() * Mth.Tau;
                for (int i = 0; i < n; i++)
                {
                    Vec2 d = Vec2.FromAngle(turn + Mth.Tau * i / n);
                    Shoot(pos + new Vec2(0, -8) + d * 36f, d, 96f, 9f, 190f, Clay, 3f);
                }
            }
        }

        void Burst(int n)
        {
            map.bullets.SparkAt(pos + new Vec2(0, -14), Mud, n);
            map.bullets.SparkAt(pos + new Vec2(0, -14), MudLight, n / 3);
            for (int i = 0; i < 5; i++) AddSplash(pos + Vec2.FromAngle(i * Mth.Tau / 5f + 0.5f) * new Vec2(44f, 14f));
        }

        // ---- mud

        void BeginScoop(Player pl)
        {
            Vec2 to = pl.pos - pos;
            FaceX(to.x);
            sprayAt.Clear();
            int n = phase == 3 ? 7 : 5;
            Vec2 fwd = to.LengthSq() > 1f ? to.Normalized() : new Vec2(FaceSign, 0);
            Vec2 across = fwd.Orthogonal();
            Vec2 mid = pl.pos + pl.velocity * 0.35f;
            for (int i = 0; i < n; i++)
            {
                float k = i - (n - 1) * 0.5f;
                Vec2 at = mid + across * (k * 34f) + fwd * ((i % 2 == 0 ? 9f : -9f) - Math.Abs(k) * 7f) + new Vec2(g.Rnd.Range(-5f, 5f), g.Rnd.Range(-5f, 5f));
                at = ClampToArena(at, 14f);
                sprayAt.Add(at);
                var z = Blast(at, 16f, 0.8f + 0.55f, 12f);
                z.onFire = zz =>
                {
                    // what lands stays: a patch of mud that slows
                    Pool(zz.pos, 18f, 7f, 0f, Mud, 0.55f, 0.01f);
                    AddSplash(zz.pos);
                };
            }
            Go("scoop", Wait(0.8f));
            g.Sfx("swing", 0.7f, -2f);
        }

        void Fling()
        {
            Play("fling", true);
            Go("fling", 0.5f);
            Vec2 from = pos + new Vec2(FaceSign * 60f, 0f);
            for (int i = 0; i < sprayAt.Count; i++)
                clods.Add(new Clod { from = from, to = sprayAt[i], dur = Wait(0.55f), spin = i });
            sprayAt.Clear();
            g.Sfx("shotgun", 0.6f, -6f);
        }

        // ---- farrowing

        void BeginCall()
        {
            Go("call", 5.6f);
            callSpawned = false;
            callDelay = Wait(0.9f);
            ringT = Wait(0.9f);
            g.Sfx("roar", 1.9f);
            Say("COME HOME");
            // the ones already out turn for home
            var turn = new List<Enemy>();
            foreach (var e in map.entities)
                if (!e.removed && e is Enemy en && en.enemyId == PigletId) turn.Add(en);
            foreach (var en in turn)
            {
                Spawn(new HomePiglet(this) { hpFrac = Mth.Clamp(en.hp / Math.Max(1f, en.maxHp), 0.1f, 1f) }, en.pos);
                en.Remove();
            }
            CallLitter(Math.Max(0, 5 - turn.Count - HomeCount()), callDelay);
        }

        void Call(float dt)
        {
            callDelay -= dt;
            if (!callSpawned && callDelay <= 0f)
            {
                callSpawned = true;
                for (int i = 0; i < litterFrom.Count; i++)
                {
                    Vec2 at = LitterSpot(litterFrom[i], i);
                    Spawn(new HomePiglet(this), at);
                    AddSplash(at);
                }
                if (litterFrom.Count > 0) g.Sfx("spit", 1.4f, -4f);
                litterFrom.Clear();
            }
            // the call itself rolls out across the field: step through the gap
            ringT -= dt;
            if (ringT <= 0f && stateT > 1.2f)
            {
                ringT = 1.4f;
                Wave(pos + new Vec2(0, -6), 40f, 104f, 2.3f, 12f, null, g.Rnd.Float() * Mth.Tau, 1.4f);
                g.Sfx("roar", 2.1f, -8f);
            }
            if (stateT <= 0f || (callSpawned && callDelay < -0.5f && HomeCount() == 0)) Rest(0.5f);
        }

        /// A piglet made it back.
        public void Suckle(HomePiglet p)
        {
            if (dying || hp <= 0f) return;
            float heal = Math.Min(maxHp - hp, maxHp * 0.015f);
            hp += heal;
            map.bullets.SparkAt(p.pos + new Vec2(0, -6), Teal, 10);
            if (heal >= 1f) map.bullets.Text(BodyCenter() + new Vec2(g.Rnd.Range(-20f, 20f), -40f), "+" + Mth.RoundToInt(heal), Teal);
            g.Sfx("pickup", 0.7f, -6f);
            glow = 0.6f;
        }

        // ------------------------------------------------------------ taking hits

        protected override float DamageMult(HitInfo info)
        {
            // she flinches at the first hit after a lull, not at every pellet of a burst
            if (state == "idle" && sinceHit > 0.8f) flinchT = 0.16f;
            sinceHit = 0f;
            if (belly && state == "rear" && info.hasDir && info.dir.Normalized().x * FaceSign < 0.25f)
            {
                if (!bellyTold)
                {
                    bellyTold = true;
                    map.bullets.Text(pos + new Vec2(0, -TextHeight), "SOFT BELLY: keep hitting!", Gold);
                }
                return 1.6f;
            }
            return 1f;
        }

        protected override void OnStunned()
        {
            // whatever she was doing is over
            if (pawZone != null && !pawZone.fired) pawZone.done = true;
            if (runZone != null) runZone.done = true;
            pawZone = runZone = null;
            chargesLeft = 0;
            belly = false;
            litterFrom.Clear();
            sprayAt.Clear();
            if (!shown)
            {
                if (map.player != null) MakeRoom(map.player);
                SetShown(true);
            }
        }

        protected override void OnStunEnd()
        {
            // she drags herself out, and leaves the wallow churned dry for a while
            if (stuckIn != null && !stuckIn.removed) stuckIn.Drain(12f);
            stuck = false;
            stuckIn = null;
            base.OnStunEnd();
        }

        protected override void OnPhase(int p)
        {
            plan.Clear();
            if (p == 2) g.Toast("Marrow goes under the mud. Watch the mound, and leave the circle before she comes up. Her belly is open while she rears.");
            else if (p == 3) g.Toast("Marrow calls her litter home. Every piglet that reaches her heals her. Stop them first!");
        }

        protected override void OnDying()
        {
            dieClock = clock;
            shown = true;
            belly = false;
            clods.Clear();
            // the litter scatters
            scatter.Clear();
            foreach (var e in map.entities)
            {
                if (e.removed || scatter.Count >= MaxPiglets) continue;
                if (e is HomePiglet || (e is Enemy en && en.enemyId == PigletId))
                {
                    Vec2 away = e.pos - pos;
                    scatter.Add(new Runner { pos = e.pos, dir = away.LengthSq() > 1f ? away.Normalized() : Vec2.FromAngle(scatter.Count * 1.3f), phase = scatter.Count * 0.3f });
                }
            }
        }

        public override void OnDefeated()
        {
            map.AddDecor("brood_sow_mud_b", pos + new Vec2(-30, 2), false, true);
            map.AddDecor("brood_sow_mud_b", pos + new Vec2(30, 0), true, true);
            base.OnDefeated();
        }

        // ------------------------------------------------------------ drawing

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            if (!active && !dying)
            {
                // asleep under her bed: only the spines show, and the heap breathes
                r.Prop("brood_sow_sleep", p.x, p.y + 4, (int)(g.Clock * 1.6f) % 4);
                f.Light(p + new Vec2(0, -16), Teal, 40f, 0.14f);
                return;
            }
            DrawGround(f);
            if (state == "wake")
            {
                float jx = MathF.Round(MathF.Sin(clock * 60f) * 1.5f);
                r.Prop("brood_sow_sleep", p.x + jx, p.y + 4, (int)(clock * 12f) % 4);
                DrawAir(f);
                return;
            }
            if (!shown && !dying)
            {
                // the mound: still while it hunts, shuddering when she is about to come up
                float jx = state == "surfacing" ? MathF.Round(MathF.Sin(clock * 70f) * 1.5f) : 0f;
                r.Prop("brood_sow_mound", p.x + jx, p.y + 2, (int)(clock * (state == "surfacing" ? 14f : 8f)) % 4);
                f.Light(p + new Vec2(0, -8), Teal, 30f, 0.2f);
                DrawAir(f);
                return;
            }
            if (!(stuck && stunT > 0f)) DrawShadow(f, 46f, -3f);
            DrawSprite(f);
            f.Light(p + new Vec2(FaceSign * 2f, -12), Teal, 50f, dying ? 0.06f : glow);
            DrawAir(f);
            if (dying) DrawScatter(f);
            DrawStun(f);
        }

        /// What lies flat: the trail the mound leaves, and the shadows of clods in the air.
        void DrawGround(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Decal;
            r.key = 0.6f;
            foreach (var m in trail)
                r.Prop("brood_sow_track", m.pos.x, m.pos.y, 0, m.flip, new Rgba(1, 1, 1, Mth.Clamp((5f - m.t) / 1.5f, 0f, 1f)));
            foreach (var c in clods)
            {
                Vec2 at = c.from.Lerp(c.to, c.t / c.dur).Round();
                r.Disc(at.x, at.y, 4f, 2f, new Rgba(0.09f, 0.07f, 0.11f, 0.35f));
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        /// Mud in the air and where it lands.
        void DrawAir(Frame f)
        {
            var r = f.world;
            foreach (var c in clods)
            {
                float k = c.t / c.dur;
                Vec2 at = c.from.Lerp(c.to, k);
                float up = 34f * (1f - k) + MathF.Sin(k * Mth.Pi) * 46f;
                r.key = at.y + 2f;
                r.Prop("brood_sow_clod", MathF.Round(at.x), MathF.Round(at.y - up), ((int)(clock * 12f) + c.spin) % 4);
            }
            foreach (var s in splashes)
            {
                r.key = s.pos.y + 1f;
                r.Prop("brood_sow_splash", MathF.Round(s.pos.x), MathF.Round(s.pos.y), (int)(s.t * 10f));
            }
            r.key = pos.y;
        }

        /// The litter running for the fences while she settles.
        void DrawScatter(Frame f)
        {
            if (!g.Art.enemies.TryGetValue(PigletId, out var art) || !art.anims.TryGetValue("walk", out var walk)) return;
            var r = f.world;
            float t = clock - dieClock;
            float a = Mth.Clamp((1.5f - t) / 0.4f, 0f, 1f);
            foreach (var s in scatter)
            {
                Vec2 at = (s.pos + s.dir * (120f * t)).Round();
                if (!ArenaBox.Contains(at)) continue;
                int fr = (int)((t + s.phase) * walk.fps) % walk.count;
                art.Cell(walk.start + fr, out float sx, out float sy);
                r.key = at.y;
                r.Sprite(art.sheet, sx, sy, art.frameW, art.frameH, at.x, at.y, art.originX, art.originY, s.dir.x < 0f, new Rgba(1, 1, 1, a));
            }
            r.key = pos.y;
        }
    }

    /// A wallow: a round pool of liquid mud. It slows whoever stands in it
    /// (the zone made beside it does that for the player; Marrow asks for
    /// herself), the litter climbs out of it, and a charge that ends in it
    /// leaves Marrow stuck. After that it is churned out for a while.
    public sealed class SowWallow : Entity
    {
        public float offset;
        float drained, bubbling;

        public SowWallow() { steps = true; }

        public bool Drained => drained > 0f;
        public override float DrawExtent => 90f;

        public void Drain(float seconds) { drained = seconds; }
        public void Bubble(float seconds) { bubbling = Math.Max(bubbling, seconds); }

        public override void Step(float dt)
        {
            drained = Math.Max(0f, drained - dt);
            bubbling = Math.Max(0f, bubbling - dt);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            // under the warning marks, over the plain ground
            r.layer = Layers.Decal;
            r.key = 0.5f;
            r.Prop("brood_sow_wallow", p.x, p.y, Drained ? 3 : (int)(g.Clock * 2.5f + offset * 8f) % 3);
            r.layer = Layers.Sorted;
            r.key = pos.y;
            if (bubbling > 0f)
            {
                // something is coming up
                float c = g.Clock * 9f;
                r.Prop("brood_sow_splash", p.x - 14, p.y + 6, (int)c % 2);
                r.Prop("brood_sow_splash", p.x + 13, p.y - 8, (int)(c + 1f) % 2);
                f.Light(p, Rgba.Hex("4fc7b4"), 34f, 0.3f);
            }
        }
    }

    /// A piglet answering the call in the last phase. It looks like the rest
    /// of the litter, but it runs for its mother instead of the player, and
    /// heals her when it gets there.
    public sealed class HomePiglet : Entity
    {
        readonly BroodSowBoss sow;
        public float hpFrac = 1f;
        float hp, maxHp, flash, clock, squealT;
        bool faceLeft, dead;
        EnemyArt art;

        public HomePiglet(BroodSowBoss sow)
        {
            this.sow = sow;
            steps = true;
            hittable = true;
            isEnemy = true;
        }

        public override void Start()
        {
            var fl = map as Floor;
            float baseHp = g.Data.enemies.TryGetValue(BroodSowBoss.PigletId, out var d) ? d.hp : 16f;
            maxHp = baseHp * (fl != null ? fl.Diff.enemyHp : 1f);
            hp = maxHp * hpFrac;
            hitRadius = 6f;
            g.Art.enemies.TryGetValue(BroodSowBoss.PigletId, out art);
            body = Collider.Circle(pos.x, pos.y - 4, 4.8f, Collider.Enemy, this);
            map.physics.AddDynamic(body);
            squealT = g.Rnd.Range(0.3f, 1.2f);
        }

        public override void Step(float dt)
        {
            if (dead) return;
            if (sow == null || sow.removed || sow.dying)
            {
                Remove();
                return;
            }
            clock += dt;
            flash = Math.Max(0f, flash - dt);
            Vec2 to = sow.pos - pos;
            float d = to.Length();
            if (sow.shown && d < 30f)
            {
                sow.Suckle(this);
                Remove();
                return;
            }
            if (d > 1f)
            {
                // slower than the litter hunts: there is time to stop them
                float sp = sow.shown ? 58f : 30f;
                Vec2 c = map.physics.Move(new Vec2(body.x, body.y), body.r, to / d * sp * dt, Collider.Solid, body, out _);
                body.x = c.x;
                body.y = c.y;
                pos = c + new Vec2(0, 4);
                if (Math.Abs(to.x) > 2f) faceLeft = to.x < 0f;
            }
            squealT -= dt;
            if (squealT <= 0f)
            {
                squealT = g.Rnd.Range(1.4f, 2.4f);
                map.bullets.SparkAt(pos + new Vec2(0, -10), Rgba.Hex("4fc7b4"), 2);
            }
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (dead || removed) return;
            hp -= amount;
            flash = 0.1f;
            map.bullets.Text(pos + new Vec2(0, -24), Mth.RoundToInt(amount).ToString(), Rgba.Hex("fbf9f2"));
            g.Sfx("hit", 1.2f, -4f);
            if (hp > 0f) return;
            dead = true;
            hittable = false;
            body.enabled = false;
            g.Sfx("kill", 1.2f);
            // leaving the world waits for the end of the step
            map.Defer(() =>
            {
                if (removed) return;
                if (art != null && art.anims.TryGetValue("death", out var da)) map.corpses.Add(new Corpse { art = art, anim = da, pos = pos, flip = faceLeft });
                g.EnemiesKilled++;
                if (g.Run != null) g.Run.kills++;
                Remove();
            });
        }

        public override void Draw(Frame f)
        {
            if (art == null || dead) return;
            var r = f.world;
            Vec2 p = pos.Round();
            var a = art.anims.TryGetValue("walk", out var w) ? w : art.anims["idle"];
            int fr = (int)(clock * a.fps) % a.count;
            r.Sprite(g.Art.Shadows, 14, 0, 18, 7, p.x, p.y, 9, 3);
            art.Cell(a.start + fr, out float cx, out float cy);
            var q = new Quad
            {
                sheet = art.sheet, sx = cx, sy = cy, sw = art.frameW, sh = art.frameH,
                x = p.x, y = p.y, px = faceLeft ? art.frameW - art.originX : art.originX, py = art.originY, w = art.frameW, h = art.frameH,
                flipX = faceLeft, tint = Rgba.White,
            };
            if (flash > 0f) q.flash = new Rgba(1, 1, 1, 0.9f);
            r.Add(q);
            // the call it is answering: a teal thread of light
            f.Light(p + new Vec2(0, -5), Rgba.Hex("4fc7b4"), 18f, 0.22f);
            if (hp < maxHp)
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                r.Bar(new RectF(p.x - 9, p.y - art.originY - 2, 18, 4), hp / maxHp, "fill_hp", "bar_thin");
                r.layer = Layers.Sorted;
                r.key = pos.y;
            }
        }
    }
}
