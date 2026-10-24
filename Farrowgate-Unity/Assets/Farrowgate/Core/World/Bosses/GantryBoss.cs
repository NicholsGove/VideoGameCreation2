// Gantry, The Yard Still Loads (floor 9, the Rust Yards).
//
// A rail crane. The cab rides a rail along the dock at the top of its yard
// and is plated: a hit on it does half. A boom reaches out over the yard
// and a claw as big as the player hangs from it. The claw is the fight.
//
//   * SLAM. The claw hangs over you, a circle is marked, it comes down. The
//     cracks round the mark show where the chips will fly. Then it is STUCK
//     in the concrete for two seconds, and a hit on it does 1.6x.
//   * CRATES. It fetches a crate from behind the dock and drops it where you
//     stand. The crate stays: it is in your way, it stops shots, and it is
//     the one thing in the yard the boom cannot get past.
//   * THE BOOM. The boom comes down and goes round the yard like a clock
//     hand. Roll through it, or outrun it to a crate: a crate JAMS it, and
//     the crane hangs helpless with the claw on the ground.
//
// Phase 1 "Loading":      slams, a sweep, crates.
// Phase 2 "Double shift": the claw is live. Stuck, it spits at whoever comes
//                         for it; then it tears itself out along a marked
//                         line and leaves the line sparking. Slams come in
//                         pairs. A crate that lands on a painted bay bursts:
//                         raiders or scrap. The crane makes deliveries to
//                         the bay nearest you.
// Phase 3 "Emergency":    the lamp turns red. The boom goes there and back
//                         without a pause, and a crate only holds it for a
//                         moment before it comes on. Between sweeps the claw
//                         batters the stacks on the dock so that crates rain
//                         into the yard in threes.
//
// The boom, the stays and the cable are drawn here as lines; the cab and the
// claw are sprites. Everything of the fight that only the picture needs
// (scars in the concrete, crates in the air, splinters) lives in small
// fixed lists in this class, so nothing piles up.
//
// Two things here make up for the yard's thin fence (see ThrowClear and
// KeepPlayerIn): nothing solid is ever set down on top of the player, and
// the player is held inside the yard for as long as the fight lasts.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class GantryBoss : BossBase
    {
        // ---- sizes
        const float BoomHigh = 82f;                // how high the boom tip rides over the yard
        const float BoomLow = 9f;                  // and how high it is when it sweeps
        const float HoistH = 34f;                  // the claw's height when it is hauled up
        const float ClawTall = 43f;                // from the tips to the shackle
        const float LaneW = 20f, MaxReach = 430f;
        const float SlamR = 30f, CrateR = 22f;
        const float StuckMult = 1.6f, CabMult = 0.5f;
        const float AngMin = 0.07f, AngMax = Mth.Pi - 0.07f;
        const int MaxCrates = 6, MaxHusks = 4, MaxMarks = 14, MaxScrap = 4, MaxBursts = 8, MaxFlights = 6, MaxFuses = 4;
        static readonly Vec2 PivotOff = new Vec2(24, -60), ApexOff = new Vec2(24, -97), LampOff = new Vec2(-16, -37);

        static readonly Rgba Ink = Rgba.Hex("241a28"), Paint = Rgba.Hex("dba42a"), PaintHi = Rgba.Hex("f2cf6b"), PaintLo = Rgba.Hex("a9721f"),
            Rusty = Rgba.Hex("8f4826"), Iron = Rgba.Hex("37343e"), Steel = Rgba.Hex("8b919b"), SteelHi = Rgba.Hex("c3c8cf"),
            Electric = Rgba.Hex("9fd6e8"), LiveGround = Rgba.Hex("3fa9e0"), White = Rgba.Hex("fbf9f2"), Alarm = Rgba.Hex("e2452f"), Dust = Rgba.Hex("b7aea0"), Wood = Rgba.Hex("b8985c");

        // ---- the yard
        float railY, yardTop, railMin, railMax;
        RectF yard;
        readonly List<RectF> bays = new List<RectF>();
        readonly List<Obstacle> crates = new List<Obstacle>();
        BossPart part;
        bool partDown;
        const float PlayerR = 4.5f;                // the player's body, which the game keeps to itself

        // ---- the crane
        Vec2 cab;                                  // where the cab is on its rail (pos, except for a moment inside a hit)
        Vec2 claw;                                 // the claw's ground point
        float clawH, clawOpen;              // height above the ground; 0 shut .. 1 open
        bool stuck, lying;                         // driven into the ground; dragged on its side
        int carried;                               // 0 nothing, 1 a crate
        int carryKind;
        float low;                                 // 0 boom up, 1 boom down for a sweep
        bool cabMoving;
        float cabWant, cabSpeed;

        // ---- the fight
        float st;                                  // seconds in the current state
        string[] pattern = P1;
        int patI;
        float idleFor = 1f;
        int shift;                                 // a phase began (set in OnPhase, used in Fight)
        bool viaClaw;                              // the hit being resolved came through the claw
        bool stunNote;                             // stunned from inside a hit: tidy up on the next tick
        float hitT, plateT;
        Vec2 plVel, plLast;
        // slam
        Zone slamZone;
        int slamsLeft, stuckSeen, chipN = 6;
        float chipOff;
        float stuckFor, spitT;
        bool landed;
        // rip
        Zone ripZone;
        Vec2 ripA, ripB;
        bool ripGo;
        float ripLaid;
        // crate
        Zone holdZone;
        bool deliver;
        RectF bayLit;
        float bayLitT;
        int bursts, scraps;
        // sweep
        Zone laneZone;
        float ang, omega;
        int sdir = 1, passes, sweepN, jams;
        bool toldSweep, toldJam, passHit, comeOn;
        readonly HashSet<int> swept = new HashSet<int>();
        float scrapeT, hornT;
        // rain
        int rainLeft;
        float rainT;
        Vec2 rainFrom, rainTo;

        // ---- things only the picture needs
        struct Mark { public Vec2 pos; public float t; public int kind; }
        struct Burst { public Vec2 pos; public float t; }
        struct Flight { public Vec2 from, to; public float t, time, h0; public int kind; }
        struct Fuse { public Vec2 pos; public float t; public int kind; }
        readonly List<Mark> marks = new List<Mark>();
        readonly List<Burst> breaks = new List<Burst>();
        readonly List<Flight> flights = new List<Flight>();
        readonly List<Fuse> fuses = new List<Fuse>();
        Vec2 look;                                 // where the lamp is looking
        float lampFlare, dieT, alarm;

        static readonly string[] P1 = { "slam", "slam", "sweep", "crate", "slam", "crate", "sweep" };
        static readonly string[] P2 = { "slam2", "deliver", "sweep", "slam", "crate", "sweep" };
        static readonly string[] P3 = { "slam", "sweep2", "rain", "slam", "sweep2", "rain" };

        public GantryBoss()
        {
            bodyY = 6f;
            bodyR = 22f;
        }

        protected override float TextHeight => 70f;
        protected override float StunMult => StuckMult;
        public override float DrawExtent => 900f;
        Vec2 Base => cab + new Vec2(24, 12);       // the foot of the boom, on the ground
        bool Red => phase >= 3;
        bool Live => phase >= 2 && !dying;
        float TipH => Mth.Lerp(BoomHigh, BoomLow, low);

        // ------------------------------------------------------------ the yard

        protected override void OnStart()
        {
            var box = ArenaBox;
            railY = box.y + 76f;
            yardTop = railY + 12f;
            yard = new RectF(box.x + 2f, yardTop, box.w - 4f, box.Bottom - yardTop - 2f);
            railMin = box.x + 60f;
            railMax = box.Right - 84f;
            cab = new Vec2(MathF.Round(box.Center.x - 24f), railY);
            Teleport(cab);
            claw = new Vec2(cab.x + 24f, yardTop + 96f);
            look = claw;
            if (spr != null) spr.Play("sleep");
        }

        /// A loading yard: concrete, a wall of containers along the dock with
        /// the rail in front of it, six painted bays, two crates left out.
        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            if (g.Art.tiles.ContainsKey("gantry_slab_00"))
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        int joint = (x % 2 == 0 ? 1 : 0) | (y % 2 == 0 ? 2 : 0);
                        int h = Mth.CellHash(x, y, 7) % 10;
                        map.SetOver(x, y, "gantry_slab_" + joint + (h < 7 ? 0 : h < 9 ? 2 : 1));
                    }

            // the dock: nothing walks or shoots through the containers, and feet stay off the track
            float top = a.y0 * MapBase.T;
            map.physics.AddStatic(Collider.Rect(box.Center.x, (top + railY - 18f) * 0.5f, box.w + 40f, railY - 18f - top, Collider.World, null));
            map.physics.AddStatic(Collider.Rect(box.Center.x, railY - 5f, box.w + 40f, 26f, Collider.Low, null));
            string kinds = "abacdbeacbda";
            for (int i = 0; i < 12; i++)
                map.AddDecor("gantry_box_" + kinds[i], new Vec2(box.x + 25f + i * 50f, railY - 16f), i % 5 == 3);
            for (float x = box.x + 12f; x < box.Right + 4f; x += 32f)
                map.AddDecor("gantry_rail", new Vec2(x, railY + 1f), false, true);
            map.AddDecor("gantry_buffer", new Vec2(box.x + 8f, railY + 3f));
            map.AddDecor("gantry_buffer", new Vec2(box.Right - 8f, railY + 3f), true);

            // six bays, set on the joints of the slabs
            int n = 1;
            foreach (float fy in new[] { 70f, 214f })
                foreach (float fx in new[] { 104f, 300f, 496f })
                {
                    float cx = MathF.Round((box.x + fx - 8f) / 16f) * 16f + 8f, cy = MathF.Round((yardTop + fy - 8f) / 16f) * 16f + 8f;
                    bays.Add(new RectF(cx - 40f, cy - 24f, 80f, 48f));
                    map.AddDecor("gantry_bay_" + n++, new Vec2(cx, cy), false, true);
                }

            // what the last shift left lying about
            Vec2 c = yard.Center;
            foreach (var o in new[] { new Vec2(-196, -44), new Vec2(204, 20) })
                AddCrate((c + o).Round(), o.x < 0 ? 0 : 1, true);
            map.AddDecor("gantry_oil_a", c + new Vec2(-70, -96), false, true);
            map.AddDecor("gantry_oil_b", c + new Vec2(150, -60), true, true);
            map.AddDecor("gantry_oil_a", c + new Vec2(226, 96), true, true);
            map.AddDecor("gantry_oil_b", c + new Vec2(-232, 62), false, true);
            map.AddDecor("gantry_oil_b", c + new Vec2(-20, 8), false, true);
            map.AddDecor("gantry_planks", c + new Vec2(-262, -112), false, true);
            map.AddDecor("gantry_planks", c + new Vec2(108, 124), true, true);
            map.AddDecor("tire", c + new Vec2(274, -120), false, true);
            map.AddDecor("rbarrel", new Vec2(box.x + 14f, box.Bottom - 12f));
            map.AddDecor("rbarrel", new Vec2(box.x + 28f, box.Bottom - 8f));
            map.AddDecor("sign_bent", new Vec2(box.Right - 22f, box.Bottom - 14f), true);

            // the claw, and the two ends of the cab (plated like the middle: shots that reach them count)
            part = new BossPart(this) { radius = 13f, height = 8f, pos = claw };
            part.onHit = (p, amount, info) => { viaClaw = true; return true; };
            map.AddNow(part);
            part.group = "boss_add";
            part.hittable = false;
            foreach (float dx in SideDx)
            {
                var side = new BossPart(this) { radius = 19f, height = 6f, pos = cab + new Vec2(dx, 0) };
                map.AddNow(side);
                side.hittable = false;             // nothing aims at them; a shot that lands still counts
                sides.Add(side);
            }
            SyncPart();
        }

        static readonly float[] SideDx = { -34f, 34f };
        readonly List<BossPart> sides = new List<BossPart>();

        Obstacle AddCrate(Vec2 at, int kind, bool now = false)
        {
            var ob = new Obstacle("gantry_crate") { frame = kind, w = 24f, h = 13f, footY = -6f, chip = Wood };
            ob.pos = at;
            ob.group = "boss_add";
            if (now) map.AddNow(ob);
            else map.Add(ob);
            crates.Add(ob);
            return ob;
        }

        public override void Activate()
        {
            base.Activate();
            Spawn(new GantryKerb { boss = this }, cab);
            Enter("intro");
            if (spr != null) spr.Play("wake", true);
            g.Sfx("gate", 0.7f, -2f);
            lampFlare = 1f;
        }

        /// The cab is at the top of the yard and the claw is where the
        /// fight is: the view leans to the claw, and in the upper yard it
        /// rises to keep the cab and its lamp in sight.
        public override Vec2 CameraLean(Player pl)
        {
            Vec2 d = (claw + new Vec2(0, -clawH * 0.5f) - pl.pos) * 0.28f;
            float len = d.Length();
            if (len > 30f) d *= 30f / len;
            float up = Mth.Clamp((railY + 190f - pl.pos.y) / 90f, 0f, 1f) * -30f;
            return new Vec2(d.x, Mth.Clamp(d.y + up, -52f, 26f));
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            if (stunNote)
            {
                stunNote = false;
                Abort(true);
            }
            hitT = Math.Max(0f, hitT - dt);
            plateT = Math.Max(0f, plateT - dt);
            bayLitT = Math.Max(0f, bayLitT - dt);
            lampFlare = Math.Max(0f, lampFlare - dt * 1.5f);
            alarm = Mth.Lerp(alarm, Red ? 1f : 0f, Math.Min(1f, 1.5f * dt));
            if (stunT > 0f)
            {
                // helpless: the claw comes down wherever it was and lies there
                // (over the dock it only hangs: nobody could reach it behind the containers)
                if (claw.y >= yardTop) clawH = Math.Max(0f, clawH - 260f * dt);
                clawOpen = Mth.Lerp(clawOpen, 1f, Math.Min(1f, 6f * dt));
            }
            StepPicture(dt);
            StepFuses(dt);
            SyncPart();
            Animate();
        }

        /// Keep the claw's body where the claw is, and decide what can be aimed at.
        void SyncPart()
        {
            if (part == null || part.removed) return;
            part.MoveTo(claw);
            // on the move at the end of the boom it is not a thing to stand against: only the boom's own sweep counts then
            bool sweeping = state == "sweep" || state == "sweepturn";
            bool down = active && !dying && clawH < 7f && !sweeping && (stuck || lying || stunT > 0f || state == "ripwarn");
            if (down && !partDown) ThrowClear(claw + new Vec2(0, -part.height), part.radius, part.radius);
            partDown = down;
            part.hittable = down;
            if (part.body != null) part.body.enabled = down;
            // while the claw can be hit it is the thing to aim at (the cab still takes its half from a shot)
            if (!dying) hittable = active && !down;
            for (int i = 0; i < sides.Count; i++)
                if (!sides[i].removed) sides[i].MoveTo(cab + new Vec2(SideDx[i], 0));
        }

        void Animate()
        {
            if (spr == null || dying) return;
            string a;
            if (!active) a = "sleep";
            else if (state == "intro") a = "wake";
            else if (stunT > 0f) a = "stun";
            else if (state == "sweepgo" || state == "sweepdown" || state == "sweep" || state == "sweepturn" || state == "shift") a = "sweep";
            else if (state == "lock" || state == "hold" || state == "ripwarn" || state == "rain" || state == "rainwalk") a = "slam";
            else if (state == "dip" || state == "free" || state == "recover" || state == "fetch") a = "winch";
            else if (hitT > 0f) a = "hit";
            else if (cabMoving) a = "move";
            else a = "idle";
            if (Red && a != "sleep" && a != "wake") a += "_r";
            spr.Play(a);
        }

        void StepPicture(float dt)
        {
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                m.t -= dt;
                if (m.t <= 0f) marks.RemoveAt(i);
                else marks[i] = m;
            }
            for (int i = breaks.Count - 1; i >= 0; i--)
            {
                var b = breaks[i];
                b.t += dt;
                if (b.t >= 0.5f)
                {
                    AddMark(b.pos, 1, 10f);
                    breaks.RemoveAt(i);
                }
                else breaks[i] = b;
            }
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var fl = flights[i];
                fl.t += dt;
                if (fl.t >= fl.time + 0.1f) flights.RemoveAt(i);
                else flights[i] = fl;
            }
            crates.RemoveAll(c => c.removed);
            var pl = map.player;
            Vec2 want = !active || pl == null ? claw : state == "idle" || state == "seek" || state == "carry" ? pl.pos : claw;
            look = look.Lerp(want, Math.Min(1f, 5f * dt));
        }

        /// Something solid is about to stand at `at` (half extents hw, hh).
        /// A player in the way is thrown clear of it, into the yard: never
        /// squeezed between it and the fence, which is how people end up
        /// on the wrong side of a fence.
        void ThrowClear(Vec2 at, float hw, float hh)
        {
            var pl = map.player;
            if (pl == null || pl.dead || !active) return;
            Vec2 c = pl.Center();
            float r = PlayerR + 1.5f;
            if (Math.Abs(c.x - at.x) > hw + r || Math.Abs(c.y - at.y) > hh + r) return;
            Vec2 feet = pl.pos - c;
            Vec2 away = c - at;
            away = away.LengthSq() < 0.01f ? Vec2.Down : away.Normalized();
            float need = MathF.Sqrt(hw * hw + hh * hh) + r + 2f;
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 8; i++)
                {
                    // the way they were already leaning first, then round the clock, then further out
                    int k = (i + 1) / 2;
                    Vec2 d = away.Rotated((i % 2 == 0 ? k : -k) * (Mth.Tau / 8f));
                    Vec2 q = at + d * (need + ring * 10f);
                    Vec2 f2 = q + feet;
                    if (f2.x < yard.x + 8f || f2.x > yard.Right - 8f || f2.y < yard.y + 8f || f2.y > yard.Bottom - 8f) continue;
                    if (map.physics.Blocked(q, PlayerR, Collider.Solid | Collider.Enemy)) continue;
                    pl.Teleport(f2);
                    return;
                }
        }

        /// The last word on it: during the fight the player belongs in the
        /// yard. The fence round it is thin, and a blow or a press of
        /// raiders can carry someone who is leaning on it into it and out
        /// the far side; so every tick, after the player has moved (see
        /// GantryKerb), they are held to where a person leaning on the
        /// fence can stand: 4.8 px past the box at the sides, 9.5 below it,
        /// 4.5 under the dock. The correction is a fraction of a pixel
        /// unless something has really thrown them.
        public void KeepPlayerIn()
        {
            var pl = map.player;
            if (pl == null || pl.dead || (!active && !dying)) return;
            var box = ArenaBox;
            float x = Mth.Clamp(pl.pos.x, box.x - 5.3f, box.Right + 5.3f);
            float y = Mth.Clamp(pl.pos.y, yard.y + 4f, box.Bottom + 10f);
            if (x == pl.pos.x && y == pl.pos.y) return;
            pl.Teleport(new Vec2(x, y));
        }

        /// A blow that throws the player must not throw them at a fence
        /// they are already standing against: it glances along it instead.
        Vec2 KnockInYard(Vec2 from, Vec2 dir)
        {
            if (from.x < yard.x + 26f && dir.x < 0f) dir.x = 0f;
            if (from.x > yard.Right - 26f && dir.x > 0f) dir.x = 0f;
            if (from.y < yard.y + 26f && dir.y < 0f) dir.y = 0f;
            if (from.y > yard.Bottom - 26f && dir.y > 0f) dir.y = 0f;
            if (dir.LengthSq() < 0.04f) dir = yard.Center - from;
            return dir.Normalized();
        }

        void AddMark(Vec2 at, int kind, float life)
        {
            if (marks.Count >= MaxMarks) marks.RemoveAt(0);
            marks.Add(new Mark { pos = at.Round(), t = life, kind = kind });
        }

        void Enter(string s)
        {
            state = s;
            st = 0f;
        }

        void Idle(float seconds)
        {
            idleFor = seconds;
            Enter("idle");
        }

        // ------------------------------------------------------------ the fight

        protected override void Fight(float dt, Player pl)
        {
            if (shift != 0)
            {
                shift = 0;
                Abort(false);
                pattern = phase == 2 ? P2 : P3;
                patI = 0;
                Enter("shift");
                g.Sfx("gate", phase == 2 ? 0.9f : 0.6f, -1f);
            }
            st += dt;
            if (dt > 0f)
            {
                plVel = plVel.Lerp((pl.pos - plLast) / dt, Math.Min(1f, 8f * dt));
                plLast = pl.pos;
            }
            cabWant = Mth.Clamp(claw.x - 24f, railMin, railMax);
            cabSpeed = def.speed;

            switch (state)
            {
                case "intro":
                    // the lamp comes on, the winch takes up the slack, the claw lifts off the yard
                    if (st > 0.7f) Hoist(dt, HoistH, 50f);
                    clawOpen = Mth.Lerp(clawOpen, 0.5f, Math.Min(1f, 3f * dt));
                    if (st >= 1.8f) Idle(0.4f);
                    break;

                case "shift":
                    // a new phase: horns and beacon, everything hauled back up
                    Hoist(dt, HoistH, 110f);
                    low = Math.Max(0f, low - 2.5f * dt);
                    hornT -= dt;
                    if (hornT <= 0f)
                    {
                        hornT = 0.4f;
                        g.Sfx("roar", 1.6f, -9f);
                    }
                    if (st >= 1.6f) Idle(0.2f);
                    break;

                case "recover":
                    // after a stun: the boom comes up again, the claw with it
                    low = Math.Max(0f, low - 2.2f * dt);
                    lying = false;
                    stuck = false;
                    if (low < 0.5f) Hoist(dt, HoistH, 110f);
                    clawOpen = Mth.Lerp(clawOpen, 0.5f, Math.Min(1f, 4f * dt));
                    if (st >= 0.9f) Idle(0.35f);
                    break;

                case "idle":
                    // it hangs over the yard and drifts after you
                    Hoist(dt, HoistH, 120f);
                    clawOpen = Mth.Lerp(clawOpen, 0.5f, Math.Min(1f, 4f * dt));
                    ClawTo(ClampYard(pl.pos + new Vec2(0, -30f), 20f), 60f, dt);
                    if (st >= idleFor) NextAction(pl);
                    break;

                // ---- the slam
                case "seek":
                {
                    Hoist(dt, HoistH, 120f);
                    clawOpen = Mth.Lerp(clawOpen, 1f, Math.Min(1f, 3f * dt));
                    float speed = phase == 1 ? 168f : phase == 2 ? 188f : 206f;
                    bool there = ClawTo(ClampYard(pl.pos, 14f), speed, dt, 7f);
                    if (there || st >= 2.2f) BeginLock();
                    break;
                }
                case "lock":
                {
                    // jaws wide, a shiver, then down in the last moment of the warning
                    clawOpen = 1f;
                    float p = slamZone != null ? slamZone.WarnProgress : 1f;
                    clawH = p < 0.8f ? Mth.Lerp(clawH, HoistH + 5f, Math.Min(1f, 6f * dt)) : Mth.Lerp(HoistH + 5f, 0f, (p - 0.8f) / 0.2f);
                    if (landed) SlamLands(pl);
                    else if (st > 2.5f) Idle(0.3f);                // the mark was wiped away: let it go
                    break;
                }
                case "stuck":
                    if (Live)
                    {
                        // caught, but live: it spits at whoever comes to hit it
                        spitT -= dt;
                        if (spitT <= 0f && st < stuckFor - 0.3f)
                        {
                            spitT = phase >= 3 ? 0.52f : 0.56f;
                            Vec2 from = claw + new Vec2(0, -6f);
                            Vec2 d = LeadAim(pl, from, 112f);
                            ShootEx(new Bullets.Shot { pos = from + d * 16f, vel = d * 112f, dmg = 9f, left = 230f, color = Electric, radius = 2f });
                            map.bullets.SparkAt(from + d * 14f, Electric, 5);
                            g.Sfx("spit", 2f, -8f);
                        }
                    }
                    if (st >= stuckFor)
                    {
                        if (Live && slamsLeft <= 0) BeginRip(pl);
                        else BeginFree();
                    }
                    break;
                case "ripwarn":
                    if (ripGo)
                    {
                        ripGo = false;
                        ripLaid = 0f;
                        stuck = false;
                        clawH = 3f;
                        clawOpen = 0.5f;
                        g.Sfx("spit", 1.8f, -3f);
                        g.Sfx("swing", 0.6f, -2f);
                        Shake(3f);
                        map.bullets.SparkAt(claw, Electric, 14);
                        Enter("rip");
                    }
                    else if (st > 1.6f) BeginFree();
                    break;
                case "rip":
                {
                    // it tears along the line it marked and leaves the line live
                    float len = ripA.DistanceTo(ripB);
                    float u = Mth.Clamp(st / 0.3f, 0f, 1f);
                    claw = ripA.Lerp(ripB, u);
                    Vec2 dir = (ripB - ripA).Normalized();
                    while (ripLaid + 22f <= len * u)
                    {
                        ripLaid += 22f;
                        Vec2 at = ripA + dir * ripLaid;
                        var z = Pool(at, 9f, 3.4f, 12f, LiveGround, 1f, 0f);
                        z.sprite = "gantry_spark";
                        AddMark(at, 2, 5f);
                    }
                    if (pl.invuln <= 0f && pl.pos.DistanceTo(claw) < 15f)
                        pl.TakeDamage(Dmg(18f), new HitInfo { hasDir = true, dir = KnockInYard(pl.pos, dir) });
                    if (u >= 1f)
                    {
                        if (slamsLeft > 0) Enter("seek");
                        else Idle(phase >= 3 ? 0.5f : 0.9f);
                    }
                    break;
                }
                case "free":
                    // it works itself loose and is hauled up
                    stuck = false;
                    Hoist(dt, HoistH, 130f);
                    clawOpen = Mth.Lerp(clawOpen, 0.5f, Math.Min(1f, 5f * dt));
                    if (st >= 0.4f)
                    {
                        if (slamsLeft > 0) Enter("seek");
                        else Idle(phase == 1 ? 0.7f : phase == 2 ? 0.6f : 0.45f);
                    }
                    break;

                // ---- crates
                case "fetch":
                {
                    Hoist(dt, HoistH, 120f);
                    clawOpen = Mth.Lerp(clawOpen, 1f, Math.Min(1f, 3f * dt));
                    cabWant = cab.x;                               // the cab waits while the claw goes over the wall
                    if (ClawTo(rainFrom, 270f, dt, 3f)) Enter("dip");
                    break;
                }
                case "dip":
                    // down behind the containers, a moment out of sight, up with a crate
                    cabWant = cab.x;
                    if (st < 0.3f) clawH = Mth.Lerp(HoistH, 2f, st / 0.3f);
                    else if (st < 0.6f)
                    {
                        if (carried == 0)
                        {
                            carried = 1;
                            carryKind = g.Rnd.Int(2);
                            g.Sfx("build", 0.7f, -4f);
                        }
                        clawOpen = 0.5f;
                    }
                    else clawH = Mth.Lerp(2f, HoistH, Mth.Clamp((st - 0.6f) / 0.45f, 0f, 1f));
                    if (st >= 1.05f) Enter("carry");
                    break;
                case "carry":
                {
                    Vec2 to = ClampYard(pl.pos, 18f);
                    if (deliver) to = NearestBay(pl.pos).Center;
                    bool there = ClawTo(to, phase == 1 ? 150f : 172f, dt, 5f);
                    if (there || st >= 3.2f) BeginHold();
                    break;
                }
                case "hold":
                    if (landed)
                    {
                        landed = false;
                        Idle(phase == 1 ? 0.9f : 0.6f);
                    }
                    else if (st > 2.5f)
                    {
                        carried = 0;
                        Idle(0.3f);
                    }
                    else if (holdZone != null && holdZone.WarnProgress > 0.85f) clawOpen = 1f;
                    break;

                // ---- the rain of crates
                case "rainwalk":
                    cabWant = cab.x;
                    Hoist(dt, HoistH, 120f);
                    clawOpen = Mth.Lerp(clawOpen, 0f, Math.Min(1f, 4f * dt));
                    Horn(dt);
                    if (ClawTo(rainFrom, 300f, dt, 3f)) Enter("rain");
                    break;
                case "rain":
                {
                    // the claw goes along the top of the stacks like a fist along a shelf
                    cabWant = cab.x;
                    Hoist(dt, HoistH, 120f);
                    clawOpen = 0f;
                    claw = rainFrom.Lerp(rainTo, Mth.Clamp(st / 0.75f, 0f, 1f));
                    rainT -= dt;
                    if (rainLeft > 0 && rainT <= 0f)
                    {
                        rainT = 0.24f;
                        Fling(pl, 3 - rainLeft);
                        rainLeft--;
                    }
                    if (st >= 1.1f) Idle(1.3f);
                    break;
                }

                // ---- the boom
                case "sweepgo":
                {
                    // the cab runs to the middle, the claw out to the end of the first line
                    cabWant = SweepCabX();
                    cabSpeed = 150f;
                    if (Math.Abs(cab.x - cabWant) > 2f) cabMoving = true;
                    Hoist(dt, HoistH, 120f);
                    clawOpen = Mth.Lerp(clawOpen, 0f, Math.Min(1f, 4f * dt));
                    Horn(dt);
                    bool there = ClawTo(LaneEnd(ang), 330f, dt, 4f);
                    UpdateLane();
                    if ((there && Math.Abs(cab.x - cabWant) < 3f && st >= 1.1f) || st > 3.5f) Enter("sweepdown");
                    break;
                }
                case "sweepdown":
                    cabWant = cab.x;
                    Horn(dt);
                    low = Math.Min(1f, low + dt / 0.75f);
                    clawH = Math.Max(0f, clawH - 80f * dt);
                    claw = LaneEnd(ang);
                    UpdateLane();
                    if (low >= 1f && st >= Wait(0.85f))
                    {
                        lying = true;
                        clawH = 0f;
                        omega = 0f;
                        swept.Clear();
                        passHit = false;
                        Enter("sweep");
                    }
                    break;
                case "sweep":
                    cabWant = cab.x;
                    Sweep(dt, pl);
                    break;
                case "sweepturn":
                    // the far side: a breath, and back the way it came
                    cabWant = cab.x;
                    UpdateLane();
                    if (st >= 0.45f)
                    {
                        sdir = -sdir;
                        omega = 0f;
                        swept.Clear();
                        passHit = false;
                        Enter("sweep");
                    }
                    break;
                case "sweepup":
                    cabWant = cab.x;
                    lying = false;
                    low = Math.Max(0f, low - dt / 0.5f);
                    if (low < 0.5f) Hoist(dt, HoistH, 110f);
                    if (low <= 0f) Idle(phase == 1 ? 1.1f : phase == 2 ? 0.8f : 0.5f);
                    break;

                default:
                    Idle(0.5f);
                    break;
            }
            DriveCab(dt);
        }

        void NextAction(Player pl)
        {
            string a = pattern[patI % pattern.Length];
            patI++;
            switch (a)
            {
                case "slam":
                    slamsLeft = 1;
                    Enter("seek");
                    break;
                case "slam2":
                    slamsLeft = 2;
                    Enter("seek");
                    break;
                case "crate":
                case "deliver":
                    deliver = a == "deliver";
                    carried = 0;
                    rainFrom = DockPoint(pl);
                    Enter("fetch");
                    break;
                case "rain":
                {
                    // along the top of the stacks, toward the middle of the dock
                    Vec2 from = DockPoint(pl);
                    float dir = from.x < yard.Center.x ? 1f : -1f;
                    from.x = Mth.Clamp(from.x, yard.x + (dir > 0f ? 40f : 140f), yard.Right - (dir > 0f ? 140f : 40f));
                    rainFrom = from;
                    rainTo = from + new Vec2(dir * 96f, 0);
                    rainLeft = 3;
                    rainT = 0.2f;
                    Enter("rainwalk");
                    break;
                }
                default:
                    BeginSweep(pl, a == "sweep2" ? 2 : 1);
                    break;
            }
        }

        // ------------------------------------------------------------ moving the crane

        void DriveCab(float dt)
        {
            float d = cabWant - cab.x;
            // it does not fuss: it rolls when the claw has got well away from it
            if (!cabMoving && Math.Abs(d) > 70f) cabMoving = true;
            if (cabMoving)
            {
                float step = Math.Min(Math.Abs(d), cabSpeed * dt);
                cab.x += Math.Sign(d) * step;
                if (Math.Abs(cabWant - cab.x) < 1.5f) cabMoving = false;
                Teleport(cab);
            }
        }

        bool ClawTo(Vec2 target, float speed, float dt, float arrive = 4f)
        {
            Vec2 to = target - claw;
            float d = to.Length();
            if (d <= arrive) return true;
            claw += to / d * Math.Min(d, speed * dt);
            return false;
        }

        void Hoist(float dt, float h, float rate)
        {
            if (clawH < h) clawH = Math.Min(h, clawH + rate * dt);
            else clawH = Math.Max(h, clawH - rate * dt);
        }

        Vec2 ClampYard(Vec2 p, float margin)
        {
            return new Vec2(Mth.Clamp(p.x, yard.x + margin, yard.Right - margin), Mth.Clamp(p.y, yard.y + margin, yard.Bottom - margin));
        }

        /// A place behind the containers to go down for a crate: near the player, clear of the cab.
        Vec2 DockPoint(Player pl)
        {
            float x = Mth.Clamp(pl.pos.x, yard.x + 40f, yard.Right - 40f);
            float mast = cab.x + 24f;
            if (Math.Abs(x - mast) < 70f) x = mast + (x >= mast ? 70f : -70f);
            if (x < yard.x + 40f) x = mast + 70f;
            if (x > yard.Right - 40f) x = mast - 70f;
            return new Vec2(x, railY - 34f);
        }

        RectF NearestBay(Vec2 p)
        {
            RectF best = bays.Count > 0 ? bays[0] : new RectF(yard.Center.x - 40, yard.Center.y - 24, 80, 48);
            float bd = 1e9f;
            foreach (var b in bays)
            {
                float d = b.Center.DistanceSqTo(p);
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }

        bool OnBay(Vec2 p)
        {
            foreach (var b in bays)
                if (b.Grow(2f).Contains(p)) return true;
            return false;
        }

        int Husks()
        {
            int n = 0;
            foreach (var e in map.entities)
                if (!e.removed && e is Enemy && e.group == "boss_add") n++;
            return n;
        }

        // ------------------------------------------------------------ the slam

        void BeginLock()
        {
            landed = false;
            float warn = phase == 1 ? 0.85f : phase == 2 ? 0.75f : 0.7f;
            slamZone = Blast(claw, SlamR, warn, def.damage);
            slamZone.onFire = _ => landed = true;
            // which way the chips will fly is settled now, and drawn on the ground as cracks round the mark
            chipN = phase == 1 ? 6 : phase == 2 ? 8 : 10;
            chipOff = g.Rnd.Float() * Mth.Tau;
            g.Sfx("reload", 0.6f, -5f);
            lampFlare = 1f;
            if (spr != null) spr.Play(Red ? "slam_r" : "slam", true);
            Enter("lock");
        }

        void SlamLands(Player pl)
        {
            landed = false;
            slamZone = null;
            slamsLeft--;
            clawH = 0f;
            clawOpen = 0.3f;
            stuck = true;
            stuckSeen++;
            Shake(5.5f);
            g.Sfx("break", 0.55f, 0f);
            g.Sfx("shotgun", 0.5f, -6f);
            map.bullets.SparkAt(claw, Dust, 26);
            map.bullets.SparkAt(claw, accent, 10);
            AddMark(claw, 0, 12f);
            Crush(claw, SlamR - 4f);
            // what it breaks, it throws: a ring of chips, and a handful kicked out after whoever stepped aside.
            // Once the claw is live the chips are sparks.
            {
                for (int i = 0; i < chipN; i++) Chip(Vec2.FromAngle(chipOff + Mth.Tau * i / chipN), Live ? 96f : 84f, Live ? 150f : 112f);
                // the handful that follows you is only thrown far enough to be seen coming
                if (pl.pos.DistanceTo(claw) >= 64f)
                {
                    Vec2 aim = LeadAim(pl, claw, 104f);
                    for (int i = -1; i <= 1; i++) Chip(aim.Rotated(i * 0.16f), 104f, 190f);
                }
                if (Live) g.Sfx("spit", 1.7f, -5f);
            }
            // the first of a pair is only caught for a moment
            stuckFor = slamsLeft > 0 ? 0.9f : phase >= 3 ? 1.7f : 2f;
            spitT = 0.45f;
            map.bullets.Text(claw + new Vec2(0, stuckSeen <= 3 ? -76f : -52f), stuckSeen <= 3 ? "STUCK: hit the claw!" : "STUCK", accent);
            Enter("stuck");
        }

        void Chip(Vec2 d, float speed, float range)
        {
            ShootEx(new Bullets.Shot { pos = claw + d * (SlamR - 6f), vel = d * speed, dmg = Live ? 9f : 8f, left = range, color = Live ? Electric : Dust, radius = 2f, accel = -0.25f });
        }

        /// The direction to throw something so that it meets a player who keeps walking the way they are walking.
        Vec2 LeadAim(Player pl, Vec2 from, float speed)
        {
            Vec2 to = pl.Center() - from;
            float t = Math.Min(1.1f, to.Length() / speed);
            to += plVel * t;
            return to.LengthSq() > 1f ? to.Normalized() : Vec2.Down;
        }

        /// Whatever is under something heavy when it lands: crates break, raiders are flattened.
        void Crush(Vec2 at, float radius)
        {
            foreach (var c in crates)
                if (!c.removed && c.pos.DistanceTo(at) < radius + 8f) BreakCrate(c);
            foreach (var e in map.entities)
                if (!e.removed && e is Enemy && e.group == "boss_add" && e.pos.DistanceTo(at) < radius)
                    e.TakeDamage(80f, new HitInfo { hasDir = true, dir = (e.pos - at).Normalized(), team = "player" });
        }

        void BeginFree()
        {
            map.bullets.SparkAt(claw, Dust, 12);
            g.Sfx("reload", 0.8f, -6f);
            Enter("free");
        }

        // ------------------------------------------------------------ the live claw

        void BeginRip(Player pl)
        {
            Vec2 dir = pl.pos - claw;
            if (dir.LengthSq() < 4f) dir = Vec2.Down;
            dir = dir.Normalized();
            ripA = claw;
            ripB = claw + dir * 210f;
            // stop at the fence
            for (int i = 0; i < 12 && !yard.Grow(-8f).Contains(ripB); i++) ripB -= dir * 16f;
            if (ripA.DistanceTo(ripB) < 50f)
            {
                BeginFree();
                return;
            }
            ripGo = false;
            ripZone = Lane(ripA, ripB, 20f, 0.62f, 18f, Electric);
            ripZone.onFire = _ => ripGo = true;
            g.Sfx("spit", 1.5f, -6f);
            map.bullets.SparkAt(claw + new Vec2(0, -10f), Electric, 10);
            Enter("ripwarn");
        }

        // ------------------------------------------------------------ crates

        void BeginHold()
        {
            landed = false;
            Vec2 at = claw;
            int kind = carryKind;
            bool onBay = phase >= 2 && OnBay(at);
            holdZone = Blast(at, CrateR, 0.85f, 22f);
            holdZone.onFire = _ =>
            {
                landed = true;
                carried = 0;
                CrateLands(at, kind);
            };
            if (onBay) LightBay(at, deliver ? "DELIVERY" : "ON THE PAINT");
            g.Sfx("reload", 0.9f, -6f);
            if (spr != null) spr.Play(Red ? "slam_r" : "slam", true);
            Enter("hold");
        }

        void LightBay(Vec2 at, string word)
        {
            foreach (var b in bays)
                if (b.Grow(2f).Contains(at))
                {
                    bayLit = b;
                    bayLitT = 2f;
                    if (word != "") map.bullets.Text(new Vec2(b.Center.x, b.y - 6f), word, accent);
                }
        }

        /// A crate has come down at `at`. In the open it stays. On the paint (from the second phase) it bursts.
        void CrateLands(Vec2 at, int kind)
        {
            if (dying) return;
            Shake(3f);
            g.Sfx("break", 0.9f, -3f);
            map.bullets.SparkAt(at, Dust, 14);
            Crush(at, CrateR - 6f);
            if (phase >= 2 && OnBay(at))
            {
                if (fuses.Count < MaxFuses)
                {
                    fuses.Add(new Fuse { pos = at, t = 0.75f, kind = kind });
                    LightBay(at, "");
                    return;
                }
                StartBreak(at);
                return;
            }
            while (crates.Count >= MaxCrates) BreakCrate(crates[0], true);
            // after the step, so that the blow is counted before anyone under it is thrown clear
            Vec2 spot = at.Round();
            map.Defer(() =>
            {
                if (dying || !active) return;
                ThrowClear(spot + new Vec2(0, -6f), 12f, 6.5f);
                AddCrate(spot, kind);
            });
        }

        void StartBreak(Vec2 at)
        {
            if (breaks.Count >= MaxBursts) breaks.RemoveAt(0);
            breaks.Add(new Burst { pos = at.Round(), t = 0f });
            map.bullets.SparkAt(at + new Vec2(0, -8f), Wood, 14);
            g.Sfx("chop", 0.8f, -3f);
        }

        void BreakCrate(Obstacle c, bool forget = false)
        {
            if (c.removed) return;
            StartBreak(c.pos);
            c.Remove();
            if (forget) crates.Remove(c);
        }

        /// Crates that landed on the paint rattle for a moment and then burst.
        void StepFuses(float dt)
        {
            for (int i = fuses.Count - 1; i >= 0; i--)
            {
                var fz = fuses[i];
                fz.t -= dt;
                fuses[i] = fz;
                if (fz.t > 0f) continue;
                fuses.RemoveAt(i);
                if (!dying && active) BurstOpen(fz.pos);
            }
        }

        void BurstOpen(Vec2 at)
        {
            StartBreak(at);
            bursts++;
            bool raiders = bursts % 2 == 1 && Husks() + 2 <= MaxHusks;
            if (raiders)
            {
                for (int i = 0; i < 2; i++) Summon("raider", ClampYard(at + new Vec2(i == 0 ? -11f : 11f, 3f), 10f));
                map.bullets.Text(at + new Vec2(0, -36f), "RAIDERS", accent);
                g.Sfx("roar", 1.5f, -8f);
                return;
            }
            // scrap: it flies, and now and then something worth picking up is left
            float off = g.Rnd.Float() * Mth.Tau;
            for (int i = 0; i < 10; i++)
            {
                Vec2 d = Vec2.FromAngle(off + Mth.Tau * i / 10f);
                Shoot(at + new Vec2(0, -4f) + d * 12f, d, 78f, 9f, 130f, Steel, 2f);
            }
            map.bullets.Text(at + new Vec2(0, -36f), "SCRAP", Steel);
            g.Sfx("shotgun", 0.9f, -6f);
            if (scraps < MaxScrap && g.Data.items.ContainsKey("scrap"))
            {
                scraps++;
                Vec2 drop = at;
                map.Defer(() => map.SpawnPickup("scrap", 1, drop));
            }
        }

        // ------------------------------------------------------------ the rain

        /// One crate knocked off the stacks, on its way to where the player is going.
        void Fling(Player pl, int k)
        {
            if (flights.Count >= MaxFlights) return;
            Vec2 to;
            if (k == 0) to = pl.pos;
            else if (k == 1) to = pl.pos + plVel * 0.8f + plVel.Orthogonal().Normalized() * 34f;
            else to = pl.pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * 74f;
            to = ClampYard(to, 20f);
            // keep them apart: three marks on one spot is one mark
            foreach (var fl in flights)
                if (fl.to.DistanceTo(to) < 50f) to = ClampYard(fl.to + (to - fl.to + new Vec2(0.1f, 1f)).Normalized() * 52f, 20f);
            float time = 1.05f + 0.22f * k;
            int kind = g.Rnd.Int(2);
            Vec2 at = to;
            var z = Blast(to, CrateR, time, 22f);
            z.onFire = _ => CrateLands(at, kind);
            flights.Add(new Flight { from = claw, to = to, t = 0f, time = Wait(time), h0 = HoistH + 10f, kind = kind });
            if (phase >= 2 && OnBay(to)) LightBay(to, "");
            g.Sfx("chop", 0.6f, -4f);
            g.Sfx("swing", 0.8f, -6f);
            map.bullets.SparkAt(claw + new Vec2(0, -HoistH), Wood, 8);
        }

        // ------------------------------------------------------------ the boom

        Vec2 LaneDir(float a) => Vec2.FromAngle(a);

        /// How far the boom reaches along an angle before it meets the fence.
        float Reach(float a, float fromX)
        {
            Vec2 b = new Vec2(fromX + 24f, railY + 12f);
            Vec2 d = LaneDir(a);
            float t = MaxReach;
            if (d.x > 0.001f) t = Math.Min(t, (yard.Right - 6f - b.x) / d.x);
            else if (d.x < -0.001f) t = Math.Min(t, (yard.x + 6f - b.x) / d.x);
            if (d.y > 0.001f) t = Math.Min(t, (yard.Bottom - 6f - b.y) / d.y);
            return Math.Max(40f, t);
        }

        float SweepCabX() => Mth.Clamp(MathF.Round(yard.Center.x - 24f), railMin, railMax);

        /// The far end of the boom's line, as it will be once the cab has parked.
        Vec2 LaneEnd(float a)
        {
            float x = state == "sweepgo" ? SweepCabX() : cab.x;
            Vec2 b = new Vec2(x + 24f, railY + 12f);
            return b + LaneDir(a) * Reach(a, x);
        }

        Vec2 LaneStart(float a)
        {
            float x = state == "sweepgo" ? SweepCabX() : cab.x;
            return new Vec2(x + 24f, railY + 12f) + LaneDir(a) * 16f;
        }

        void UpdateLane()
        {
            if (laneZone == null || laneZone.done) return;
            laneZone.pos = LaneStart(ang);
            laneZone.to = LaneEnd(ang);
        }

        static float DistToSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 d = b - a;
            float len2 = d.LengthSq();
            float t = len2 <= 0.0001f ? 0f : Mth.Clamp((p - a).Dot(d) / len2, 0f, 1f);
            return p.DistanceTo(a + d * t);
        }

        void BeginSweep(Player pl, int nPasses)
        {
            sweepN++;
            passes = nPasses;
            // which way round? The way that reaches the player before it reaches a crate, if there is one.
            Vec2 b = new Vec2(SweepCabX() + 24f, railY + 12f);
            float pa = Mth.Clamp((pl.pos - b).Angle(), AngMin, AngMax);
            bool blockedCw = false, blockedCcw = false;         // cw: from the right-hand fence round to the left
            foreach (var c in crates)
            {
                if (c.removed) continue;
                float ca = (c.pos + new Vec2(0, -6f) - b).Angle();
                if (ca < AngMin || ca > AngMax) continue;
                if (ca < pa - 0.08f) blockedCw = true;
                if (ca > pa + 0.08f) blockedCcw = true;
            }
            if (blockedCw != blockedCcw) sdir = blockedCw ? -1 : 1;
            else sdir = sweepN % 2 == 0 ? -1 : 1;
            ang = sdir > 0 ? AngMin : AngMax;
            hornT = 0f;
            laneZone = map.zones.Add(new Zone
            {
                shape = ZoneShape.Line, pos = b + LaneDir(ang) * 16f, to = b + LaneDir(ang) * Reach(ang, SweepCabX()), width = LaneW,
                warn = 100000f, live = 0.1f, damage = 1f, color = Red ? Alarm : accent, tag = "boss",
            });
            Enter("sweepgo");
            Say(nPasses > 1 ? "THERE AND BACK" : "BOOM COMING ROUND");
            map.bullets.Text(pl.pos + new Vec2(0, -52f), "the boom!", accent);
            if (!toldSweep)
            {
                toldSweep = true;
                g.Toast("The boom is coming round low. Roll through it, or get a crate between you and it.");
            }
        }

        void Horn(float dt)
        {
            hornT -= dt;
            if (hornT > 0f) return;
            hornT = 0.42f;
            g.Sfx("roar", 1.9f, -8f);
        }

        void Sweep(float dt, Player pl)
        {
            float top = (phase == 1 ? 0.56f : phase == 2 ? 0.7f : 0.88f) * Diff.bossHaste;
            omega = Math.Min(top, omega + top * dt / 0.5f);
            ang += sdir * omega * dt;
            bool done = sdir > 0 ? ang >= AngMax : ang <= AngMin;
            ang = Mth.Clamp(ang, AngMin, AngMax);
            Vec2 a = LaneStart(ang), b = LaneEnd(ang);
            claw = b;
            UpdateLane();
            Vec2 tangent = LaneDir(ang).Orthogonal() * -sdir;   // the way the boom is travelling

            // a crate in its way: the one thing it cannot push through
            foreach (var c in crates)
            {
                if (c.removed) continue;
                if (DistToSegment(c.pos + new Vec2(0, -6f), a, b) > LaneW * 0.5f + 9f) continue;
                Jam(c);
                return;
            }
            // anyone in its way
            Vec2 feet = pl.pos + new Vec2(0, -2f);
            if (!passHit && pl.invuln <= 0f && (DistToSegment(feet, a, b) < LaneW * 0.5f + 2f || feet.DistanceTo(b) < 15f))
            {
                // once a pass: it knocks you ahead of itself, and that must not be a second hit
                passHit = true;
                pl.TakeDamage(Dmg(22f), new HitInfo { hasDir = true, dir = KnockInYard(pl.pos, tangent) });
                Shake(3f);
            }
            foreach (var e in map.entities)
            {
                if (e.removed || !(e is Enemy) || e.group != "boss_add" || swept.Contains(e.id)) continue;
                if (DistToSegment(e.pos, a, b) > LaneW * 0.5f + 4f) continue;
                swept.Add(e.id);
                e.TakeDamage(70f, new HitInfo { hasDir = true, dir = tangent, team = "player", hasKnock = true, knock = 120f });
            }
            // the claw on its side at the end of the boom, scraping
            scrapeT -= dt;
            if (scrapeT <= 0f)
            {
                scrapeT = 0.09f;
                map.bullets.SparkAt(b + new Vec2(0, 2f), Live ? Electric : accent, 3);
                if ((int)(st * 3f) != (int)((st - dt) * 3f)) g.Sfx("swing", 0.45f, -9f);
            }
            if (!done) return;
            passes--;
            if (passes > 0) Enter("sweepturn");
            else EndSweep();
        }

        void EndSweep()
        {
            if (laneZone != null) laneZone.done = true;
            laneZone = null;
            Enter("sweepup");
        }

        void Jam(Obstacle c)
        {
            Vec2 at = c.pos;
            BreakCrate(c);
            jams++;
            if (laneZone != null) laneZone.done = true;
            laneZone = null;
            map.bullets.SparkAt(at + new Vec2(0, -8f), accent, 30);
            Shake(6f);
            g.Sfx("jam", 0.7f, 0f);
            // in the emergency it does not give up the pass: it tears itself loose and comes on
            comeOn = Red;
            Stun(Red ? 2f : 2.6f, "JAMMED: the boom is caught on a crate!");
            if (!toldJam)
            {
                toldJam = true;
                g.Toast("A crate stops the boom dead. While it is jammed the claw lies on the ground: hit it!");
            }
        }

        // ------------------------------------------------------------ being hit, stunned, changed

        /// Stop whatever the crane was doing. Marks it had put down are
        /// taken up again; a crate it was carrying comes apart in the air.
        void Abort(bool keepLow)
        {
            if (slamZone != null) slamZone.done = true;
            if (ripZone != null && !ripZone.fired) ripZone.done = true;
            if (holdZone != null && !holdZone.fired) holdZone.done = true;
            if (laneZone != null) laneZone.done = true;
            slamZone = ripZone = holdZone = laneZone = null;
            landed = ripGo = false;
            slamsLeft = 0;
            rainLeft = 0;
            if (carried != 0)
            {
                carried = 0;
                StartBreak(claw);
            }
            stuck = false;
            if (!keepLow) lying = false;
        }

        protected override void OnStunned()
        {
            // may be called from inside a hit: only notes here, the tidying is done on the next tick
            stunNote = true;
        }

        protected override void OnStunEnd()
        {
            if (comeOn && Red && lying && !dying)
            {
                // the same pass, from where it was caught, with the same warning as the first time
                comeOn = false;
                low = 1f;
                clawH = 0f;
                claw = LaneEnd(ang);
                laneZone = map.zones.Add(new Zone
                {
                    shape = ZoneShape.Line, pos = LaneStart(ang), to = LaneEnd(ang), width = LaneW,
                    warn = 100000f, live = 0.1f, damage = 1f, color = Alarm, tag = "boss",
                });
                hornT = 0f;
                Say("IT COMES ON");
                Enter("sweepdown");
                return;
            }
            comeOn = false;
            Enter("recover");
        }

        protected override float DamageMult(HitInfo info)
        {
            if (viaClaw) return stuck || state == "ripwarn" ? StuckMult : 1f;
            return CabMult;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            bool via = viaClaw;
            if (hp <= 0f || !active || dying)
            {
                viaClaw = false;
                return;
            }
            // the numbers belong where the hit landed: for a moment the boss "is" its claw
            if (via) pos = claw + new Vec2(0, bodyY - 12f);
            float before = brk;
            base.TakeDamage(amount, info);
            pos = cab;
            viaClaw = false;
            // plate blunts the break meter as much as the damage
            if (!via && brk > before) brk = before + (brk - before) * CabMult;
            if (spr != null) spr.flash = 0f;                     // the cab is big: a white-out every shot is too much (see Draw)
            if (info.dot) return;
            if (via) return;
            hitT = 0.14f;
            if (stunT <= 0f && plateT <= 0f && !dying)
            {
                plateT = 3.2f;
                map.bullets.Text(cab + new Vec2(0, -84f), stuckSeen < 2 ? "plated: the claw is the weak point" : "plated", Rgba.Hex("b7a693"));
            }
        }

        protected override void OnPhase(int p)
        {
            // called from inside a hit: words only; the crane changes on its next tick
            shift = p;
            if (p == 2)
            {
                Say("DOUBLE SHIFT");
                g.Toast("Double shift. The claw is live: it tears out along a marked line and leaves it sparking. Crates that land on the paint burst open.");
            }
            else if (p >= 3)
            {
                Say("EMERGENCY");
                g.Toast("The lamp goes red. The boom sweeps there and back and crates come down in threes. A crate still stops the boom, but only for a moment.");
            }
        }

        protected override void OnDying()
        {
            pos = cab;
            Abort(true);
            fuses.Clear();
            flights.Clear();
            dieT = 0f;
            stuck = false;
            map.bullets.Text(claw + new Vec2(0, -50f), "The boom comes down", accent);
        }

        protected override void DyingTick(float dt)
        {
            dieT += dt;
            StepPicture(dt);
            // the stays let go: the boom falls, the claw with it
            low = Math.Min(1f, low + dt / 0.9f);
            float outY = yardTop + 44f;
            if (claw.y < outY)
            {
                // it was over the dock: the boom swings out as it goes, so the claw falls in the yard
                claw.y = Math.Min(outY, claw.y + 330f * dt);
                claw.x = Mth.Clamp(claw.x, yard.x + 24f, yard.Right - 24f);
                return;
            }
            clawH = Math.Max(0f, clawH - 150f * dt);
            clawOpen = Mth.Lerp(clawOpen, 1f, Math.Min(1f, 5f * dt));
            if (clawH <= 0f && !lying)
            {
                lying = true;
                Shake(4f);
                g.Sfx("break", 0.6f, -2f);
                map.bullets.SparkAt(claw, Dust, 18);
            }
        }

        /// What is left: the cab dead on its rail, the boom across the yard, the claw where it fell.
        public override void OnDefeated()
        {
            var wreck = new GantryWreck { cab = cab, claw = claw, foot = Base, pos = cab };
            map.Add(wreck);
        }

        // ------------------------------------------------------------ the picture

        /// The boom as three joints on screen: the pin on the cab, the
        /// knuckle just in front of it, and the tip. Up, they are in line.
        void BoomPoints(Vec2 cabP, Vec2 cw, out Vec2 pivot, out Vec2 knee, out Vec2 tip)
        {
            pivot = cabP + PivotOff;
            tip = cw + new Vec2(0, -TipH);
            Vec2 foot = cabP + new Vec2(24, 12);
            Vec2 along = cw - foot;
            float len = Math.Max(1f, along.Length());
            Vec2 dir = along / len;
            float fk = Math.Min(0.5f, 18f / len);
            Vec2 straight = pivot + (tip - pivot) * fk;
            Vec2 down = foot + dir * 18f + new Vec2(0, -BoomLow - 2f);
            knee = straight.Lerp(down, low);
        }

        static void Girder(RenderList r, Vec2 a, Vec2 b, float w, bool inner, float fade)
        {
            Vec2 d = b - a;
            float len = d.Length();
            if (len < 1f) return;
            Vec2 dir = d / len;
            Vec2 nrm = dir.Orthogonal();
            if (nrm.y > 0f || (nrm.y == 0f && nrm.x > 0f)) nrm = -nrm;        // the side that faces up the screen is lit
            Rgba body = inner ? PaintLo : Paint;
            if (fade < 1f) body = body.Darkened(0.45f * (1f - fade));
            r.Line(a - dir, b + dir, w + 2f, Ink);
            r.Line(a, b, w, body);
            r.Line(a + nrm * (w * 0.5f - 0.5f), b + nrm * (w * 0.5f - 0.5f), 1f, fade < 1f ? Paint.Darkened(0.3f) : PaintHi);
            r.Line(a - nrm * (w * 0.5f - 0.5f), b - nrm * (w * 0.5f - 0.5f), 1f, Rusty);
            // the lattice: a dark slot down the middle with struts across it
            if (w >= 5f)
            {
                r.Line(a + dir * 3f, b - dir * 3f, w - 4f, Iron);
                for (float t = 5f; t < len - 5f; t += 7f)
                {
                    Vec2 p = a + dir * t;
                    float s = ((int)(t / 7f) % 2 == 0 ? 1f : -1f) * (w * 0.5f - 2f);
                    r.Line(p + nrm * s, p + dir * 7f - nrm * s, 1f, body);
                }
            }
        }

        void DrawBoom(RenderList r, Vec2 pivot, Vec2 knee, Vec2 tip, float fade)
        {
            Vec2 d = tip - knee;
            float len = d.Length();
            Vec2 dir = len > 0.5f ? d / len : Vec2.Down;
            Vec2 mid = knee + d * 0.56f;
            Girder(r, mid - dir * 4f, tip, 5f, true, fade);
            Girder(r, knee, mid, 7f, false, fade);
            Girder(r, pivot, knee + (knee - pivot).Normalized() * 2f, 7f, false, fade);
            // the collar where the inner boom slides out, and warning bands toward the tip
            Vec2 nrm = dir.Orthogonal();
            r.Line(mid - nrm * 5f, mid + nrm * 5f, 3f, Ink);
            r.Line(mid - nrm * 4f, mid + nrm * 4f, 1f, Steel);
            for (int i = 0; i < 3; i++)
            {
                Vec2 p = tip - dir * (9f + i * 7f);
                if (p.DistanceTo(tip) > len * 0.4f) break;
                r.Line(p - nrm * 2.5f, p + nrm * 2.5f, 3f, Iron);
            }
            // the knuckle pin
            Vec2 k = knee.Round();
            r.Rect(k.x - 3, k.y - 2, 6, 5, Ink);
            r.Rect(k.x - 2, k.y - 2, 4, 3, Steel);
            r.Rect(k.x - 2, k.y - 2, 2, 1, SteelHi);
        }

        static void Cable(RenderList r, Vec2 a, Vec2 b)
        {
            if (a.DistanceTo(b) < 1.5f) return;
            r.Line(a, b, 2f, Iron);
            r.Line(a + new Vec2(-1, 0), b + new Vec2(-1, 0), 1f, Steel);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 cabP = cab.Round();
            Vec2 cw = claw.Round();
            float jx = stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;
            BoomPoints(cabP + new Vec2(jx, 0), cw, out Vec2 pivot, out Vec2 knee, out Vec2 tip);
            Vec2 foot = cabP + new Vec2(24, 12);
            float tclock = g.Clock;

            // ---- on the concrete, under everything
            r.layer = Layers.Decal;
            r.key = 0;
            foreach (var m in marks)
            {
                float al = Mth.Clamp(m.t / 2.5f, 0f, 1f);
                r.Prop(m.kind == 0 ? "gantry_crack" : m.kind == 1 ? "gantry_planks" : "gantry_burn", m.pos.x, m.pos.y, 0, ((int)m.pos.x & 1) == 0, new Rgba(1, 1, 1, al));
            }
            if (bayLitT > 0f)
            {
                // the paint lights up: something is coming down on this bay and will not stay in one piece
                bool on = (int)(tclock * 9f) % 2 == 0;
                var col = accent.Lightened(0.4f).WithA((on ? 0.95f : 0.55f) * Mth.Clamp(bayLitT / 0.3f, 0f, 1f));
                r.Rect(bayLit.x - 2, bayLit.y - 2, bayLit.w + 4, 2, col);
                r.Rect(bayLit.x - 2, bayLit.Bottom, bayLit.w + 4, 2, col);
                r.Rect(bayLit.x - 2, bayLit.y, 2, bayLit.h, col);
                r.Rect(bayLit.Right, bayLit.y, 2, bayLit.h, col);
                r.Rect(bayLit.x, bayLit.y, bayLit.w, bayLit.h, accent.WithA(on ? 0.12f : 0.07f));
            }
            if (state == "sweepgo" || state == "sweepdown" || state == "sweep" || state == "sweepturn")
            {
                // chevrons across the yard ahead of the boom, running the way it will go
                var col = (Red ? Alarm : accent).Lightened(0.35f);
                float run = Mth.Fmod(tclock * 1.6f, 1f);
                for (float rad = 80f; rad <= MaxReach; rad += 70f)
                {
                    float stepA = 30f / rad;
                    for (int i = 0; i < 40; i++)
                    {
                        float ahead = (i + run) * stepA;
                        if (ahead < 0.06f) continue;
                        if (ahead > 1.0f) break;
                        float a2 = ang + ahead * sdir;
                        if (a2 < AngMin || a2 > AngMax) break;
                        Vec2 q = (foot + Vec2.FromAngle(a2) * rad).Round();
                        if (!yard.Contains(q)) continue;
                        Vec2 radial = Vec2.FromAngle(a2);
                        Vec2 tg = radial.Orthogonal() * -sdir;
                        var c2 = col.WithA(0.85f * (1f - ahead));
                        r.Line(q - radial * 4f - tg * 3f, q + tg * 2f, 2f, c2);
                        r.Line(q + radial * 4f - tg * 3f, q + tg * 2f, 2f, c2);
                    }
                }
                // the line itself, loud
                if (laneZone != null && !laneZone.done)
                {
                    bool on = (int)(tclock * 12f) % 2 == 0;
                    r.Line(laneZone.pos, laneZone.to, LaneW, (Red ? Alarm : accent).WithA(on ? 0.34f : 0.2f));
                }
            }
            if (state == "lock" && slamZone != null && !slamZone.done)
            {
                // cracks round the mark: where the chips will fly when it lands
                float p = slamZone.WarnProgress;
                var col = (Live ? Electric : accent.Lightened(0.35f)).WithA(0.35f + 0.5f * p);
                float reach = 10f + 26f * p;
                for (int i = 0; i < chipN; i++)
                {
                    Vec2 d = Vec2.FromAngle(chipOff + Mth.Tau * i / chipN);
                    Vec2 from = slamZone.pos + d * (SlamR + 3f);
                    for (float t = 0f; t < reach; t += 6f)
                        r.Line(from + d * t, from + d * Math.Min(reach, t + 3f), 2f, col);
                }
            }
            // shadows: the boom's, the claw's, whatever is in the air
            float sh = dying ? 0.2f : Mth.Lerp(0.16f, 0.3f, low);
            r.Line(foot, cw, Mth.Lerp(6f, 8f, low), new Rgba(0.09f, 0.07f, 0.11f, sh));
            if (!lying)
            {
                float k = 1f - Mth.Clamp(clawH / (HoistH + 10f), 0f, 1f) * 0.45f;
                r.Disc(cw.x, cw.y + 1, 15f * k, 6f * k, new Rgba(0.09f, 0.07f, 0.11f, 0.22f + 0.2f * k));
            }
            foreach (var fl in flights)
            {
                float u = Mth.Clamp(fl.t / fl.time, 0f, 1f);
                Vec2 q = fl.from.Lerp(fl.to, u).Round();
                r.Disc(q.x, q.y, 6f + 7f * u, 2.5f + 3f * u, new Rgba(0.09f, 0.07f, 0.11f, 0.2f + 0.2f * u));
            }

            // ---- the cab
            r.layer = Layers.Sorted;
            r.key = cab.y;
            r.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = cabP.x - 54, y = cabP.y - 6, w = 108, h = 14, tint = Rgba.White });
            if (spr != null)
            {
                spr.tint = hitT > 0.07f ? new Rgba(1.5f, 1.5f, 1.5f) : Rgba.White;
                spr.Draw(r, cabP, jx, 0f);
            }

            // ---- crates on the paint, about to burst; crates coming apart
            foreach (var fz in fuses)
            {
                r.key = fz.pos.y;
                float shx = MathF.Round(MathF.Sin(clock * 60f) * 1.5f);
                r.Prop("gantry_crate_break", fz.pos.x + shx, fz.pos.y, 0, false, (int)(clock * 12f) % 2 == 0 ? new Rgba(1.25f, 1.2f, 1.1f) : Rgba.White);
            }
            foreach (var b in breaks)
            {
                r.key = b.pos.y;
                r.Prop("gantry_crate_break", b.pos.x, b.pos.y, 1 + Math.Min(2, (int)(b.t / 0.17f)));
            }

            // ---- the claw
            r.key = claw.y;
            bool live = Live && (state == "ripwarn" || state == "rip" || state == "stuck" || state == "lock" || state == "sweep" || state == "sweepturn" || (int)(clock * 3f) % 3 == 0);
            if (stunT > 0f) live = false;
            Vec2 shackle;
            if (lying)
            {
                bool flip = cw.x > foot.x;                         // the shackle end points back along the boom
                r.Prop("gantry_claw_drag", cw.x, cw.y + 3f, live ? 1 : 0, flip);
                shackle = cw + new Vec2(flip ? -24f : 24f, -22f);
            }
            else
            {
                float cy = cw.y - MathF.Round(clawH);
                float wob = 0f;
                if (state == "lock") wob = MathF.Round(MathF.Sin(clock * 55f));
                else if (state == "stuck" && st > stuckFor - 0.45f) wob = MathF.Round(MathF.Sin(clock * 48f) * 1.5f);
                else if (state == "ripwarn") wob = MathF.Round(MathF.Sin(clock * 60f));
                if (carried != 0) r.Prop("gantry_crate", cw.x + wob, cy + 17f, carryKind);
                int frame = stuck || state == "ripwarn" ? 3 : clawOpen > 0.7f ? 0 : clawOpen > 0.3f ? 1 : 2;
                Rgba tint = part != null && part.flash > 0f ? new Rgba(1.7f, 1.7f, 1.7f) : Rgba.White;
                r.Prop("gantry_claw", cw.x + wob, cy, frame + (live ? 4 : 0), false, tint);
                shackle = new Vec2(cw.x + wob, cy - ClawTall + (frame == 3 ? 6f : 0f));
            }

            // ---- over the yard: crates in the air, then the boom, its stays and the cable
            r.key = 9000f;
            foreach (var fl in flights)
            {
                float u = Mth.Clamp(fl.t / fl.time, 0f, 1f);
                Vec2 q = fl.from.Lerp(fl.to, u);
                float h = fl.h0 * (1f - u) + MathF.Sin(u * Mth.Pi) * 46f;
                var art = g.Art.Prop("gantry_crate");
                int turn = (int)(fl.t / 0.16f) % 4;
                r.Add(new Quad
                {
                    sheet = g.Art.Props, sx = art.x + art.w * fl.kind, sy = art.y, sw = art.w, sh = art.h,
                    x = MathF.Round(q.x), y = MathF.Round(q.y - h - 13f), px = art.w * 0.5f, py = art.h * 0.5f, w = art.w, h = art.h,
                    rot = u < 0.95f ? turn * Mth.Pi * 0.5f : 0f, tint = Rgba.White,
                });
            }
            float fade = dying ? Mth.Clamp(1f - dieT / 1.2f, 0f, 1f) : stunT > 0f ? 0.6f : 1f;
            Vec2 apex = cabP + ApexOff + new Vec2(jx, 0);
            Vec2 hang = knee + (tip - knee) * 0.56f;
            if (!dying || dieT < 0.35f)
            {
                r.Line(apex, hang + new Vec2(-2, -3), 1f, Ink);
                r.Line(apex + new Vec2(1, 0), hang + new Vec2(2, -3), 1f, Iron);
            }
            else
            {
                // the stays have parted: they whip back toward the mast
                float whip = Mth.Clamp((dieT - 0.35f) / 0.4f, 0f, 1f);
                r.Line(apex, apex.Lerp(hang, 1f - whip) + new Vec2(0, 30f * whip), 1f, Ink);
            }
            DrawBoom(r, pivot, knee, tip, fade);
            Cable(r, tip + new Vec2(0, 4f), shackle);
            r.Prop("gantry_sheave", tip.x, tip.y);

            // ---- words and pointers
            r.layer = Layers.EntityUi;
            r.key = 0;
            if (stunT > 0f)
            {
                for (int i = 0; i < 4; i++)
                {
                    float a2 = clock * 5f + i * Mth.Tau / 4f;
                    r.Ui("pip_on", MathF.Round(cw.x + MathF.Cos(a2) * 20f - 2f), MathF.Round(cw.y - 44f + MathF.Sin(a2) * 5f - 2f));
                }
            }
            bool point = active && !dying && ((stuck && stuckSeen <= 3) || (stunT > 0f && jams <= 2 && clawH < 7f));
            if (point)
            {
                float bob = MathF.Round(MathF.Sin(clock * 7f) * 2f);
                var col = (int)(clock * 8f) % 2 == 0 ? White : accent;
                float py = cw.y - (lying ? 38f : stuck ? 44f : 52f) + bob;
                r.TextCentered("HIT", cw.x, py - 10f, col);
                r.Rect(cw.x - 2, py, 5, 1, col);
                r.Rect(cw.x - 1, py + 1, 3, 1, col);
                r.Rect(cw.x, py + 2, 1, 1, col);
            }

            // ---- light: the lamp, the pool it throws on the yard, the beacon; red when it is desperate
            if (active || dying)
            {
                Rgba lampCol = Rgba.Hex("fff1cf").Lerp(Alarm, alarm);
                float on = dying ? Mth.Clamp(1f - dieT * 3f, 0f, 1f) : stunT > 0f ? 0.25f + 0.2f * MathF.Sin(clock * 31f) : 1f;
                f.Light(cabP + LampOff, lampCol, 30f + 16f * lampFlare, (0.5f + 0.4f * lampFlare) * on);
                f.Light(look + new Vec2(0, -4f), lampCol, 58f, 0.26f * on);
                if (Live && !lying && clawH < HoistH + 8f) f.Light(new Vec2(cw.x, cw.y - clawH - 14f), Electric, 26f, 0.3f + 0.15f * MathF.Sin(clock * 23f));
                if (alarm > 0.02f && !dying)
                {
                    // the yard goes dim and red, and the beacon turns
                    float pulse = 0.5f + 0.5f * MathF.Sin(clock * 6f);
                    float dark = alarm * (0.16f + 0.05f * pulse);
                    f.ambient = f.ambient * new Rgba(1f - dark * 0.2f, 1f - dark, 1f - dark);
                    f.Light(cabP + new Vec2(-35, -82), Alarm, 40f, 0.5f * pulse * alarm);
                }
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }

    /// Nothing to see: it steps after the player (it joins the floor when
    /// the fight begins, so it is behind them in the order of things) and
    /// keeps them inside the yard's fence. It goes when the crane goes.
    public sealed class GantryKerb : Entity
    {
        public GantryBoss boss;

        public GantryKerb()
        {
            steps = true;
        }

        public override void Step(float dt)
        {
            if (boss == null || boss.removed) Remove();
            else boss.KeepPlayerIn();
        }
    }

    /// What is left of the crane when the fight is over: the cab dead on its
    /// rail, the boom fallen across the yard, the claw where it came down.
    public sealed class GantryWreck : Entity
    {
        public Vec2 cab, claw, foot;
        static readonly Rgba Ink = Rgba.Hex("241a28"), Paint = Rgba.Hex("8f6e2b"), Edge = Rgba.Hex("b08a3a"), Rust = Rgba.Hex("6e3a22"), Iron = Rgba.Hex("37343e");

        public override float DrawExtent => 900f;

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 c = cab.Round(), w = claw.Round(), b = foot.Round();
            // the boom, flat on the concrete
            r.layer = Layers.Decal;
            r.key = 2;
            Vec2 d = w - b;
            float len = d.Length();
            if (len > 24f)
            {
                Vec2 dir = d / len, nrm = dir.Orthogonal();
                if (nrm.y > 0f) nrm = -nrm;
                Vec2 a0 = b + dir * 14f, a1 = b + dir * (len * 0.56f), a2 = w - dir * 16f;
                r.Line(a0 + new Vec2(2, 3), a2 + new Vec2(2, 3), 8f, new Rgba(0.09f, 0.07f, 0.11f, 0.25f));
                r.Line(a0, a1, 9f, Ink);
                r.Line(a1, a2, 7f, Ink);
                r.Line(a0, a1, 7f, Paint);
                r.Line(a1, a2, 5f, Paint.Darkened(0.15f));
                r.Line(a0 + nrm * 3f, a1 + nrm * 3f, 1f, Edge);
                r.Line(a0 - nrm * 3f, a1 - nrm * 3f, 1f, Rust);
                r.Line(a0 + dir * 3f, a1 - dir * 3f, 3f, Iron);
                for (float t = 5f; t < a0.DistanceTo(a1) - 5f; t += 7f)
                {
                    Vec2 p = a0 + dir * t;
                    float s = ((int)(t / 7f) % 2 == 0 ? 1f : -1f) * 1.5f;
                    r.Line(p + nrm * s, p + dir * 7f - nrm * s, 1f, Paint);
                }
                r.Line(a1 - nrm * 5f, a1 + nrm * 5f, 3f, Ink);
            }
            r.layer = Layers.Sorted;
            r.key = claw.y;
            r.Prop("gantry_claw_dead", w.x, w.y + 3f, 0, w.x > b.x);
            r.key = cab.y;
            r.Prop("gantry_remains", c.x, c.y);
            r.key = pos.y;
        }
    }
}
