// Bell-Ringer Osk, He Still Keeps the Hours (floor 7, the Sunken Chapel).
//
// A huge hunched sexton who wears the chapel's cracked bell on his back like
// a shell and swings a hand-bell the size of a barrel on a length of rope.
// The floor of his nave is a clock: an hour dial inlaid in the flagstones.
// The fight is the toll, and one rule runs through all of it: keep to the
// light.
//
//   * He goes to the dial and rings the hour. Every toll sends a ring across
//     the whole floor with one gap in it. The hand of the dial points at the
//     gap of the next ring before he strikes, and each ring carries its gap
//     outward as a patch of light on the stones.
//   * The number of tolls is the hour, and the hour goes up.
//   * Between hours he comes after you and swings the hand-bell round on its
//     rope: a wide marked arc at the rope's end. Close in against him, or
//     behind his back, the swing cannot reach.
//   * After the last toll of every hour he is SPENT for three seconds.
//   * The bell on his back is the weak point: a hit from behind does half as
//     much again, and enough of them in a row ring it through his skull:
//     DEAFENED, stunned and wide open.
//
// Phase 1 "Matins":   one toll, two, three. The hand steps two hours
//                     clockwise for every toll.
// Phase 2 "The peal": three bells fall from the dark and stay where they
//                     land. Every toll makes each of them answer with a small
//                     ring of its own. Shoot a fallen bell until it cracks
//                     and it is silent for good. The hand now jumps either
//                     way, and the hours run on to seven.
// Phase 3 "Midnight": the light goes out. Twelve tolls, quick, the hand
//                     ticking round one hour at a time, and then he charges
//                     three times. The crack in his bell has opened: a hit
//                     from behind nearly doubles. A charge that ends on a
//                     fallen bell breaks it.
//
// Everything that tells the player something is drawn here, not baked into
// the sheet: the hand, the light in the gaps, the arc of the swing, the
// hand-bell out on its rope, the bells coming down. A small entity at the
// bottom lays the flagstones (see NaveFloor for why it has to).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class BellringerBoss : BossBase
    {
        // ---- the toll
        const float Reach = 44f;                          // how far in front of his boots the hand-bell meets the floor
        const float RingStart = 14f, RingSpeed = 100f, RingLife = 3.5f;
        const float SpentSeconds = 3f;
        // ---- the swing
        const float SweepIn = 52f, SweepOut = 140f, SweepSpan = 3.84f, SweepTime = 0.36f;
        const int SweepParts = 4;
        const float Leash = 150f;                         // how far from the dial he will follow
        // ---- the fallen bells
        const int MaxBells = 3, MaxHusks = 4, MaxRings = 40;
        const float BellRing = 68f;                       // how far a fallen bell's answer carries
        // ---- the charge
        const float ChargeSpeed = 252f, ChargeLock = 0.22f, ChargeReach = 56f;   // how fast, and how far in front of his boots the hand-bell is held

        static readonly string[] Tolls = { "", "ONE TOLL", "TWO TOLLS", "THREE TOLLS", "FOUR TOLLS", "FIVE TOLLS", "SIX TOLLS", "SEVEN TOLLS", "EIGHT TOLLS", "NINE TOLLS", "TEN TOLLS", "ELEVEN TOLLS", "MIDNIGHT: TWELVE TOLLS" };
        static readonly Rgba Brass = Rgba.Hex("c9a55a"), Pale = Rgba.Hex("f6e7b4"), Teal = Rgba.Hex("4fc7b4"), Dust = Rgba.Hex("b9bcc0"),
            RopeDark = Rgba.Hex("4d3d2a"), RopeLight = Rgba.Hex("bca672"), Ink = Rgba.Hex("241a28"), Candle = Rgba.Hex("f6b458");

        Vec2 dial;                                        // the middle of the hour dial: every toll starts here
        int side = 1;                                     // which way he faces: +1 right, -1 left
        float turnT, st, animSpeed = 1f;
        bool floorLaid, woke;

        // the hours
        int hour = 1, tolls, tollsDone, pealStep, handHour, handStep = 2, peals, tollSide = 1;
        float raiseFor, strikeFor, handAng, handShow, strikeGlow;
        bool toldHand, toldBack, toldBell;
        int spents;

        // the swing
        readonly Zone[] sweepZ = new Zone[SweepParts];
        readonly float[] sweepMid = new float[SweepParts];
        Vec2 sweepAt;
        float sweepAim, windFor, sweepCd, stalkLeft, recoverFor;
        int sweepDir = 1;
        bool swingBroke;

        // the fallen bells
        sealed class BellInfo { public float glow; }
        struct Drop { public Zone z; public Vec2 at; }
        struct Answer { public Obstacle bell; public float t; }
        readonly List<Obstacle> bells = new List<Obstacle>();
        readonly List<Obstacle> husks = new List<Obstacle>();
        readonly List<Drop> drops = new List<Drop>();
        readonly List<Answer> answers = new List<Answer>();
        bool needCall, called;
        int lastCallPeal, callFrame = -1;

        // the charge
        Vec2 chargeDir = Vec2.Right;
        float crouchFor, chargeGone, chargeMax, dustD;
        int chargesLeft;
        bool chargeHit;

        // the bell on his back
        float reson, resonHold, deafCd, clangCd, flinchT;
        bool backHit, deafen;

        // a new phase began (set inside a hit, acted on in Fight)
        int shift;

        // what the picture remembers
        struct Ring { public Vec2 c; public float t, warn, r0, speed, life, gap, gapW; public bool small; }
        readonly List<Ring> rings = new List<Ring>();
        readonly List<Obstacle> pews = new List<Obstacle>();
        readonly List<Obstacle> candles = new List<Obstacle>();
        readonly List<Vec2> piers = new List<Vec2>();
        float dark, dieClock;
        // the standing water, and what crosses it
        struct Puddle { public Vec2 c; public float rx, ry; }
        struct Ripple { public Vec2 at; public float t; }
        const int MaxRipples = 30;
        readonly List<Puddle> pools = new List<Puddle>();
        readonly List<Ripple> ripples = new List<Ripple>();
        float wadeT, wadeT2;
        Vec2 lastPlayer;
        int crumbs;

        public BellringerBoss()
        {
            bodyY = 12f;
            bodyR = 21f;
        }

        protected override float TextHeight => 96f;
        float GapWidth => phase == 1 ? 1.0f : phase == 2 ? 0.95f : 0.9f;
        float BackMult => phase >= 3 ? 1.8f : 1.5f;
        static float HourAngle(int h) => -Mth.Pi * 0.5f + h * Mth.Tau / 12f;
        static int HourAt(float ang) => Wrap(Mth.RoundToInt((ang + Mth.Pi * 0.5f) / (Mth.Tau / 12f)));
        static int Wrap(int h) => ((h % 12) + 12) % 12;
        int LiveBells()
        {
            int n = drops.Count;
            foreach (var b in bells)
                if (!b.removed) n++;
            return n;
        }

        // ------------------------------------------------------------ the nave

        protected override void OnStart()
        {
            // he sleeps under his bell on the boss of the dial
            dial = ArenaCenter.Round();
            Teleport(dial + new Vec2(4, 10));
            handHour = 0;
            handAng = HourAngle(0);
            if (spr != null) spr.Play("sleep");
        }

        /// A flooded nave: the hour dial in the floor, the altar at the head,
        /// two arcades of broken piers, what is left of the pews, candles,
        /// standing water.
        public override void BuildArena()
        {
            Vec2 c = dial;
            map.AddNow(new NaveFloor(this));

            // on the floor, drawn in this order: the dial, cracks, then the water over them
            map.AddDecor("bellringer_dial", c, false, true);
            map.AddDecor("bellringer_crack_a", c + new Vec2(96, -52), false, true);
            map.AddDecor("bellringer_crack_b", c + new Vec2(-118, 58), true, true);
            map.AddDecor("bellringer_crack_b", c + new Vec2(232, 118), false, true);
            map.AddDecor("bellringer_crack_a", c + new Vec2(-236, -128), true, true);
            map.AddDecor("bellringer_crack_b", c + new Vec2(20, -138), false, true);
            Water('a', c + new Vec2(206, 46), false);
            Water('b', c + new Vec2(-214, -62), false);
            Water('c', c + new Vec2(-104, -132), true);
            Water('b', c + new Vec2(120, -146), true);
            Water('c', c + new Vec2(262, -92), false);
            Water('a', c + new Vec2(-232, 146), true);
            Water('c', c + new Vec2(34, 162), false);

            // the altar, and its candles
            Solid("bellringer_altar", c + new Vec2(0, -164), 54f, 12f, -6f, true, false);
            foreach (var o in new[] { new Vec2(-48, -160), new Vec2(48, -160), new Vec2(-276, -30), new Vec2(276, -30), new Vec2(-276, 104), new Vec2(276, 104), new Vec2(-52, 176), new Vec2(52, 176) })
            {
                var cs = new Obstacle("bellringer_candles") { r = 3f, footY = -2f, blocksShots = false, animFps = 7f, chip = Rgba.Hex("3a3944"), pos = (c + o).Round() };
                map.AddNow(cs);
                candles.Add(cs);
            }

            // the arcades: three piers a side, some of them down
            int k = 0;
            foreach (int sx in new[] { -1, 1 })
                foreach (int row in new[] { -1, 0, 1 })
                {
                    Vec2 p = c + new Vec2(sx * 204, row * 122 - 4);
                    bool stump = (row == 0) == (sx < 0) && row != 1 || (row == 1 && sx > 0);
                    var col = new Obstacle("bellringer_column") { frame = stump ? 1 : 0, flip = sx > 0, r = 10f, footY = -4f, blocksShots = !stump, chip = Rgba.Hex("868d94"), pos = p.Round() };
                    map.AddNow(col);
                    piers.Add(col.pos);
                    if (stump)
                    {
                        // the rest of it lies where it fell
                        Vec2 d = p + new Vec2(sx * 30, 16);
                        map.AddNow(new Obstacle("bellringer_drum") { flip = sx < 0, w = 22f, h = 10f, footY = -6f, blocksShots = false, chip = Rgba.Hex("868d94"), pos = d.Round() });
                        piers.Add(d);
                        map.AddDecor("bellringer_rubble_a", p + new Vec2(sx * -16, 12), sx > 0, true);
                    }
                    else map.AddDecor(k % 2 == 0 ? "bellringer_rubble_b" : "bellringer_rubble_a", p + new Vec2(sx * 18, 9), k % 2 == 1, true);
                    k++;
                }

            // the pews: two blocks either side of the aisle, facing the altar, not all of them whole
            int n = 0;
            foreach (int row in new[] { 0, 1 })
                foreach (float px in new[] { -122f, -70f, 70f, 122f })
                {
                    Vec2 p = c + new Vec2(px, 124 + row * 30);
                    int h = Mth.CellHash((int)px, row, 77);
                    n++;
                    if (n == 3 || n == 6)
                    {
                        map.AddDecor("bellringer_pew_bits", p + new Vec2(0, -4), n == 6, true);
                        continue;
                    }
                    int fr = n == 2 ? 1 : n == 7 ? 2 : n == 5 ? 1 : 0;
                    var pew = new Obstacle("bellringer_pew") { frame = fr, flip = fr > 0 && px > 0, w = fr == 2 ? 26f : 44f, h = 6f, footY = -3f, blocksShots = false, group = "pew", chip = Rgba.Hex("80634a"), pos = (p + new Vec2(h % 5 - 2, 0)).Round() };
                    if (fr == 2) pew.pos += new Vec2(pew.flip ? 9 : -9, 0);
                    map.AddNow(pew);
                    pews.Add(pew);
                }
            map.AddDecor("bellringer_rubble_b", c + new Vec2(-262, 168), false, true);
            map.AddDecor("bellringer_rubble_a", c + new Vec2(248, -160), true, true);
            map.AddDecor("bellringer_rubble_b", c + new Vec2(-150, -168), true, true);
        }

        /// A sheet of standing water on the flags. It is only a picture, but it knows where it is, so that
        /// tolls and feet can trouble it.
        void Water(char kind, Vec2 at, bool flip)
        {
            map.AddDecor("bellringer_pool_" + kind, at, flip, true);
            pools.Add(new Puddle { c = at.Round(), rx = kind == 'a' ? 48f : kind == 'b' ? 31f : 19f, ry = kind == 'a' ? 22f : kind == 'b' ? 15f : 9f });
        }

        bool InWater(Vec2 p)
        {
            foreach (var w in pools)
            {
                float dx = (p.x - w.c.x) / w.rx, dy = (p.y - w.c.y) / w.ry;
                if (dx * dx + dy * dy <= 1f) return true;
            }
            return false;
        }

        void Splash(Vec2 at)
        {
            if (ripples.Count >= MaxRipples) ripples.RemoveAt(0);
            ripples.Add(new Ripple { at = at.Round() });
        }

        Obstacle Solid(string prop, Vec2 at, float w, float h, float footY, bool blocksShots, bool flip)
        {
            var o = new Obstacle(prop) { w = w, h = h, footY = footY, blocksShots = blocksShots, flip = flip, chip = Rgba.Hex("868d94"), pos = at.Round() };
            map.AddNow(o);
            piers.Add(o.pos + new Vec2(0, footY));
            return o;
        }

        /// The flagstones. The floor paints its ground after the arena is
        /// furnished, so this cannot run from BuildArena: NaveFloor calls it
        /// on the first tick of the map.
        public void LayFloor()
        {
            if (floorLaid) return;
            floorLaid = true;
            var a = floor.Arena;
            for (int x = a.x0; x <= a.x1; x++)
                for (int y = a.y0; y <= a.y1; y++)
                {
                    bool edge = x == a.x0 || x == a.x1 || y == a.y0 || y == a.y1;
                    int h = Mth.CellHash(x, y, 7);
                    if (edge)
                    {
                        map.SetGround(x, y, "bellringer_foot_" + h % 3);
                        continue;
                    }
                    // calm stone, with the odd cracked or damp flag
                    int v = h % 97;
                    int pick = v < 52 ? 0 : v < 78 ? 5 : v < 85 ? 2 : v < 91 ? 3 : v < 96 ? 4 : 1;
                    map.SetGround(x, y, "bellringer_flag_" + pick);
                }
        }

        public override void Activate()
        {
            base.Activate();
            LayFloor();
            Enter("wake");
            woke = false;
            TollSound(0.5f);
            strikeGlow = 1f;
        }

        /// He is tall and the view follows the player's feet: lean a little
        /// further than usual so a raised bell is never off the top.
        public override Vec2 CameraLean(Player pl)
        {
            // while he rings, what matters is the dial and its hand
            bool atDial = state == "peal" || state == "return" || state == "wake" || state == "midnight";
            Vec2 d = (atDial ? dial + new Vec2(0, 6) : pos) - pl.pos;
            // from the south it would all be under the health bars, from the north off the bottom of the view
            float y = d.y < 0f ? Mth.Clamp((d.y - 20f) * 0.6f, -74f, 0f) : Mth.Clamp(d.y * 0.42f, 0f, 56f);
            return new Vec2(Mth.Clamp(d.x * 0.3f, -46f, 46f), y);
        }

        // ------------------------------------------------------------ every tick

        void Enter(string s)
        {
            state = s;
            st = 0f;
        }

        void Play(string a, bool restart = false, float speed = 1f)
        {
            animSpeed = speed;
            if (spr != null) spr.Play(a, restart);
        }

        protected override void Tick(float dt)
        {
            if (spr != null)
            {
                spr.flip = side < 0;
                spr.Step(dt, animSpeed);
            }
            if (deafen)
            {
                deafen = false;
                if (stunT <= 0f && !dying)
                {
                    reson = 0f;
                    deafCd = 12f;
                    map.bullets.SparkAt(BackBell(), Teal, 26);
                    TollSound(1.3f);
                    Stun(2.8f, "DEAFENED: his own bell rang through him!");
                }
            }
            deafCd = Math.Max(0f, deafCd - dt);
            clangCd = Math.Max(0f, clangCd - dt);
            flinchT = Math.Max(0f, flinchT - dt);
            strikeGlow = Math.Max(0f, strikeGlow - dt * 3f);
            if (resonHold > 0f) resonHold -= dt;
            else reson = Math.Max(0f, reson - 0.4f * dt);
            dark = Mth.Lerp(dark, phase >= 3 ? 1f : 0f, Math.Min(1f, 1.6f * dt));
            bool showHand = state == "peal" && stunT <= 0f;
            handShow = Mth.Lerp(handShow, showHand ? 1f : 0f, Math.Min(1f, (showHand ? 9f : 3f) * dt));
            handAng += Mth.Clamp(Mth.AngleDiff(handAng, HourAngle(handHour)), -16f * dt, 16f * dt);

            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var rg = rings[i];
                float was = rg.r0 + rg.speed * Math.Max(0f, rg.t - rg.warn);
                rg.t += dt;
                float now = rg.r0 + rg.speed * Math.Max(0f, rg.t - rg.warn);
                // a toll troubles every sheet of water it crosses
                foreach (var w in pools)
                    for (int k = -1; k <= 1; k++)
                    {
                        if (k != 0 && w.rx < 30f) continue;
                        Vec2 q = w.c + new Vec2(k * w.rx * 0.5f, k * 2f);
                        float d = q.DistanceTo(rg.c);
                        if (d > was && d <= now) Splash(q);
                    }
                if (rg.t >= rg.warn + rg.life) rings.RemoveAt(i);
                else rings[i] = rg;
            }
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var rp = ripples[i];
                rp.t += dt;
                if (rp.t >= 0.55f) ripples.RemoveAt(i);
                else ripples[i] = rp;
            }
            // and so does anybody who walks through it
            wadeT -= dt;
            wadeT2 -= dt;
            bool moving = state == "stalk" || state == "return" || state == "charge";
            if (moving && wadeT <= 0f && stunT <= 0f && InWater(pos))
            {
                wadeT = state == "charge" ? 0.09f : 0.24f;
                Splash(pos + new Vec2(-side * 6, 1));
            }
            var wader = map.player;
            if (wader != null)
            {
                if (wadeT2 <= 0f && wader.pos.DistanceSqTo(lastPlayer) > 0.2f && InWater(wader.pos))
                {
                    wadeT2 = 0.26f;
                    Splash(wader.pos + new Vec2(0, 1));
                }
                lastPlayer = wader.pos;
            }
            for (int i = answers.Count - 1; i >= 0; i--)
            {
                var a = answers[i];
                a.t -= dt;
                if (a.t > 0f)
                {
                    answers[i] = a;
                    continue;
                }
                answers.RemoveAt(i);
                if (!a.bell.removed) BellAnswers(a.bell);
            }
            foreach (var b in bells)
                if (b.data is BellInfo info) info.glow = Math.Max(0f, info.glow - dt * 2.2f);
            for (int i = drops.Count - 1; i >= 0; i--)
                if (drops[i].z.fired || drops[i].z.done) drops.RemoveAt(i);
            bells.RemoveAll(b => b.removed);
        }

        // ------------------------------------------------------------ the fight

        protected override void Fight(float dt, Player pl)
        {
            if (shift != 0)
            {
                int p = shift;
                shift = 0;
                BeginPhase(p);
            }
            st += dt;
            stalkLeft -= dt;                               // the next hour is coming whatever he is doing
            breakable = state != "peal";                   // nothing staggers him out of the hour, short of his own bell
            Vec2 to = pl.pos - pos;
            float dist = to.Length();

            switch (state)
            {
                case "wake":
                    // one toll from nowhere; then he stands up under the bell, looks at who has come in,
                    // and the first thing he does is ring the hour (by then the name card is off the screen)
                    if (!woke && st >= 0.9f)
                    {
                        woke = true;
                        Play("wake", true);
                        g.Sfx("roar", 0.7f, -3f);
                        map.bullets.SparkAt(pos + new Vec2(0, 2), Dust, 14);
                    }
                    if (woke && spr != null && spr.done)
                    {
                        if (MathF.Abs(to.x) > 8f) side = to.x < 0f ? -1 : 1;
                        Play("idle");
                    }
                    if (st >= 3.0f) GoToDial();
                    break;

                case "stalk":
                {
                    Turn(to, dt);
                    sweepCd -= dt;
                    bool onLeash = pos.DistanceTo(dial) < Leash || (dial - pos).Dot(to) > 0f;
                    if (dist > 74f && onLeash)
                    {
                        Walk(to / dist, def.speed * 0.9f, dt);
                        Play(flinchT > 0f ? "hit" : "walk");
                    }
                    else Play(flinchT > 0f ? "hit" : "idle");
                    if (sweepCd <= 0f && dist < SweepOut - 12f) BeginSweep(pl);
                    else if (stalkLeft <= 0f) GoToDial();
                    break;
                }

                case "wind":
                    if (st >= windFor)
                    {
                        Enter("swing");
                        Play("swing", true);
                        swingBroke = false;
                        g.Sfx("swing", 0.5f, 0f);
                        g.Sfx("roar", 1.6f, -10f);
                    }
                    break;

                case "swing":
                    // the hand-bell is out on its rope: it breaks whatever wood it meets
                    if (!swingBroke && st >= SweepTime * 0.5f)
                    {
                        swingBroke = true;
                        SweepPews();
                        Shake(2f);
                    }
                    if (st >= SweepTime + 0.1f)
                    {
                        Enter("recover");
                        recoverFor = phase >= 2 ? 0.6f : 0.85f;
                        Play("idle");
                    }
                    break;

                case "recover":
                    if (st >= recoverFor)
                    {
                        sweepCd = phase >= 2 ? 1.9f : 2.6f;
                        if (stalkLeft <= 0f) GoToDial();
                        else
                        {
                            Enter("stalk");
                            Play("idle");
                        }
                    }
                    break;

                case "return":
                {
                    // back to the dial: he stands beside its boss, so the hand-bell comes down on the middle
                    Vec2 spot = dial + new Vec2(-tollSide * Reach, 2f);
                    Vec2 d = spot - pos;
                    float len = d.Length();
                    if (len > 3f && st < 6f)
                    {
                        if (MathF.Abs(d.x) > 5f) side = d.x < 0f ? -1 : 1;
                        Play("walk", false, 1.4f);
                        Walk(d / len, Math.Min(def.speed * 1.4f, len / dt), dt);
                    }
                    else
                    {
                        // something would not let him by: the hour is rung from the dial all the same
                        if (len > 12f)
                        {
                            map.bullets.SparkAt(pos + new Vec2(0, -4), Dust, 12);
                            Teleport(spot);
                            map.bullets.SparkAt(pos + new Vec2(0, -4), Dust, 12);
                        }
                        side = tollSide;
                        BeginPeal(pl);
                    }
                    break;
                }

                case "peal":
                    if (pealStep == 0)
                    {
                        if (st >= raiseFor)
                        {
                            Strike();
                            pealStep = 1;
                            st = 0f;
                            Play("strike", true, phase >= 3 ? 1.3f : 1f);
                        }
                    }
                    else if (st >= strikeFor)
                    {
                        if (tollsDone >= tolls) EndPeal(pl);
                        else
                        {
                            pealStep = 0;
                            st = 0f;
                            raiseFor = Wait(phase == 1 ? 0.86f : phase == 2 ? 0.7f : 0.34f);
                            Play("raise", true, phase >= 3 ? 1.7f : 1f);
                        }
                    }
                    break;

                case "spent":
                    if (st >= SpentSeconds)
                    {
                        if (phase < 3) hour = Math.Min(hour + 1, phase == 1 ? 3 : 7);
                        BeginStalk();
                    }
                    break;

                case "call":
                    // he beats the hand-bell on the great bell, and the dark answers
                    Clang();
                    if (!called && st >= 0.4f)
                    {
                        called = true;
                        needCall = false;
                        lastCallPeal = peals;
                        DropBells(pl);
                    }
                    if (st >= 2.1f) GoToDial();
                    break;

                case "midnight":
                    Clang();
                    if (st >= 1.8f) GoToDial();
                    break;

                case "crouch":
                    // he looks along the lane until just before he goes
                    if (st < crouchFor - ChargeLock && dist > 8f)
                    {
                        chargeDir = to / dist;
                        if (MathF.Abs(chargeDir.x) > 0.12f) side = chargeDir.x < 0f ? -1 : 1;
                        chargeMax = LaneLength(chargeDir);
                    }
                    if (st >= crouchFor)
                    {
                        Enter("charge");
                        Play("charge", true);
                        chargeHit = false;
                        chargeGone = 0f;
                        g.Sfx("roar", 1.5f, -6f);
                    }
                    break;

                case "charge":
                {
                    Vec2 m = chargeDir * (ChargeSpeed * dt);
                    Vec2 from = pos;
                    var hit = Slide(m);
                    // a glancing touch does not stop him: only something square in the way
                    bool stopped = hit != null && pos.DistanceTo(from) < m.Length() * 0.55f;
                    chargeGone += m.Length();
                    dustD += m.Length();
                    if (dustD >= 12f)
                    {
                        dustD = 0f;
                        map.bullets.SparkAt(pos - chargeDir * 14f + new Vec2(0, 6), Dust, 3);
                    }
                    if (!chargeHit)
                    {
                        // the hand-bell goes in front of him, and it is as much the weapon as he is
                        Vec2 bell = BodyCenter() + chargeDir * 34f;
                        if (Touch(pl, 27f, 30f, chargeDir)) chargeHit = true;
                        else if (pl.invuln <= 0f && pl.Center().DistanceTo(bell) < 22f)
                        {
                            pl.TakeDamage(Dmg(30f), new HitInfo { hasDir = true, dir = chargeDir });
                            chargeHit = true;
                        }
                    }
                    if (hit != null && hit.owner is Obstacle pew && pew.group == "pew") SmashPew(pew);
                    else if (stopped) EndCharge(hit);
                    else if (chargeGone >= chargeMax || st > 1.7f) EndCharge(null);
                    break;
                }

                case "skid":
                    if (st >= 0.2f) Play("idle");
                    if (st >= recoverFor)
                    {
                        if (chargesLeft > 0) BeginCrouch(pl);
                        else Spent();
                    }
                    break;

                default:
                    BeginStalk();
                    break;
            }
        }

        /// He is slow to come about: stand behind him for half a second and he turns.
        void Turn(Vec2 to, float dt)
        {
            if (to.x * side < -10f)
            {
                turnT += dt;
                if (turnT > 0.55f)
                {
                    side = -side;
                    turnT = 0f;
                }
            }
            else turnT = 0f;
        }

        /// Walk, and go through a pew as if it were not there.
        void Walk(Vec2 dir, float speed, float dt)
        {
            var hit = Slide(dir * (speed * dt));
            if (hit != null && hit.owner is Obstacle o && o.group == "pew") SmashPew(o);
        }

        void BeginStalk()
        {
            if (phase >= 2 && (needCall || (LiveBells() <= 1 && peals - lastCallPeal >= 2)))
            {
                BeginCall();
                return;
            }
            if (phase >= 3)
            {
                // at midnight there is no time between the hours
                GoToDial();
                return;
            }
            Enter("stalk");
            stalkLeft = phase == 1 ? 3.0f : 3.2f;
            sweepCd = 0.8f;
            turnT = 0f;
            Play("idle");
        }

        void GoToDial()
        {
            tollSide = pos.x <= dial.x ? 1 : -1;
            Enter("return");
        }

        // ------------------------------------------------------------ the hour

        void BeginPeal(Player pl)
        {
            tolls = phase >= 3 ? 12 : hour;
            tollsDone = 0;
            peals++;
            // the hand starts near the player, never on him
            int near = HourAt((pl.pos - dial).Angle());
            if (phase >= 3)
            {
                handStep = 1;
                handHour = Wrap(near + 1);
            }
            else
            {
                handStep = 2;
                handHour = Wrap(near + (g.Rnd.Chance(0.5f) ? 2 : -2));
            }
            pealStep = 0;
            raiseFor = Wait(phase >= 3 ? 1.25f : 1.05f);      // the first one is slow: time to see where the hand points
            strikeFor = phase == 1 ? 0.34f : phase == 2 ? 0.3f : 0.24f;
            Enter("peal");
            Play("raise", true, 0.8f);
            Say(Tolls[Mth.Clamp(tolls, 1, 12)]);
            g.Sfx("roar", 1.25f, -8f);
            if (!toldHand)
            {
                toldHand = true;
                map.bullets.Text(dial + new Vec2(0, -84), "the hand points at the gap: stand in the light", Pale);
            }
        }

        static float RingDamage(int n) => n <= 1 ? 20f : n == 2 ? 15f : n == 3 ? 12f : n <= 5 ? 10f : n <= 8 ? 8.5f : 5f;

        /// The hand-bell meets the boss of the dial: one ring, with its gap where the hand points.
        void Strike()
        {
            tollsDone++;
            float gap = HourAngle(handHour), width = GapWidth;
            var z = Wave(dial, RingStart, RingSpeed, RingLife, RingDamage(tolls), null, gap, width);
            z.warn = 0.05f;
            AddRing(new Ring { c = dial, warn = 0.05f, r0 = RingStart, speed = RingSpeed, life = RingLife, gap = gap, gapW = width });
            TollSound(tolls >= 12 ? 0.62f + 0.02f * tollsDone : 0.55f);
            Shake(tolls >= 12 ? 1.6f : 2.6f);
            strikeGlow = 1f;
            map.bullets.SparkAt(dial + new Vec2(0, 4), Pale, 10);
            map.bullets.SparkAt(dial + new Vec2(0, 4), Brass, 8);
            // every fallen bell answers
            foreach (var b in bells)
                if (!b.removed) answers.Add(new Answer { bell = b, t = 0.22f });
            // and the hand moves on
            if (tollsDone < tolls)
            {
                if (phase == 2) handStep = g.Rnd.Chance(0.5f) ? 2 : -2;
                handHour = Wrap(handHour + handStep);
            }
        }

        void AddRing(Ring rg)
        {
            if (rings.Count >= MaxRings) rings.RemoveAt(0);
            rings.Add(rg);
        }

        void TollSound(float pitch)
        {
            g.Sfx("gate", pitch, -1f);
            g.Sfx("clean", pitch * 0.8f, -7f);
        }

        void EndPeal(Player pl)
        {
            if (phase >= 3)
            {
                chargesLeft = 3;
                BeginCrouch(pl);
            }
            else Spent();
        }

        /// The hour is rung and there is nothing left in him.
        void Spent()
        {
            Enter("spent");
            Play("spent", true);
            // the first few times it says what to do about it
            Say(spents < 2 ? "SPENT: hit the bell on his back!" : "SPENT");
            spents++;
            g.Sfx("hurt", 0.5f, -6f);
        }

        // ------------------------------------------------------------ the swing

        void BeginSweep(Player pl)
        {
            Vec2 to = pl.pos - pos;
            if (MathF.Abs(to.x) > 6f) side = to.x < 0f ? -1 : 1;       // he turns into it
            turnT = 0f;
            // the arc lies in front of him, leaning toward the player; his back is always clear
            float front = side > 0 ? 0f : Mth.Pi;
            sweepAim = front + Mth.Clamp(Mth.AngleDiff(front, to.Angle()), -0.7f, 0.7f);
            sweepDir = g.Rnd.Chance(0.5f) ? 1 : -1;
            sweepAt = pos;
            windFor = Wait(0.92f);
            for (int i = 0; i < SweepParts; i++)
            {
                // the arc is marked whole and swept a quarter at a time, as the bell comes round
                float mid = sweepAim + sweepDir * (-SweepSpan * 0.5f + SweepSpan * (i + 0.5f) / SweepParts);
                sweepMid[i] = mid;
                sweepZ[i] = map.zones.Add(new Zone
                {
                    shape = ZoneShape.Ring, pos = pos, radius = (SweepIn + SweepOut) * 0.5f, width = SweepOut - SweepIn,
                    warn = windFor + SweepTime * (i + 0.5f) / SweepParts, live = 0.06f, damage = Dmg(22f), color = accent,
                    gapAngle = mid + Mth.Pi, gapWidth = Mth.Tau - SweepSpan / SweepParts - 0.04f, quiet = true, tag = "boss",
                });
            }
            Enter("wind");
            Play("wind", true);
            g.Sfx("swing", 0.4f, -3f);
        }

        void CancelSweep()
        {
            for (int i = 0; i < SweepParts; i++)
            {
                if (sweepZ[i] != null && !sweepZ[i].fired) sweepZ[i].done = true;
                sweepZ[i] = null;
            }
        }

        bool InSweep(Vec2 p)
        {
            Vec2 d = p - sweepAt;
            float r = d.Length();
            return r >= SweepIn - 8f && r <= SweepOut + 6f && MathF.Abs(Mth.AngleDiff(sweepAim, d.Angle())) <= SweepSpan * 0.5f;
        }

        void SweepPews()
        {
            foreach (var p in pews)
                if (!p.removed && InSweep(p.pos)) SmashPew(p);
            pews.RemoveAll(p => p.removed);
        }

        void SmashPew(Obstacle p)
        {
            if (p.removed) return;
            map.bullets.SparkAt(p.pos + new Vec2(0, -8), p.chip, 18);
            map.AddDecor("bellringer_pew_bits", p.pos + new Vec2(0, -4), (p.id & 1) == 0, true);
            g.Sfx("chop", 0.7f, -2f);
            p.Remove();
        }

        // ------------------------------------------------------------ the bells that fall

        void BeginCall()
        {
            Enter("call");
            called = false;
            callFrame = -1;
            Play("call", true);
            Say("THE PEAL");
        }

        void BeginMidnight()
        {
            Enter("midnight");
            callFrame = -1;
            Play("call", true);
        }

        /// Every time the hand-bell lands on the great bell.
        void Clang()
        {
            if (spr == null || spr.name != "call") return;
            int fr = spr.Frame;
            if (fr == callFrame) return;
            callFrame = fr;
            if (fr % 2 == 0) return;
            map.bullets.SparkAt(BackBell() + new Vec2(side * 6, -18), Pale, 8);
            TollSound(0.9f);
            Shake(1.5f);
        }

        /// Where the great bell is, for sparks and its glow.
        Vec2 BackBell() => pos + new Vec2(-side * 22, -50);

        bool DropSpotOk(Vec2 p)
        {
            var box = ArenaBox;
            if (p.x < box.x + 30 || p.x > box.Right - 30 || p.y < box.y + 34 || p.y > box.Bottom - 26) return false;
            if (p.DistanceTo(dial) < 100f || p.DistanceTo(pos) < 56f) return false;
            foreach (var q in piers)
                if (q.DistanceTo(p) < 34f) return false;
            foreach (var b in bells)
                if (!b.removed && b.pos.DistanceTo(p) < 84f) return false;
            foreach (var b in husks)
                if (!b.removed && b.pos.DistanceTo(p) < 40f) return false;
            foreach (var d in drops)
                if (d.at.DistanceTo(p) < 84f) return false;
            foreach (var pw in pews)
                if (!pw.removed && MathF.Abs(pw.pos.x - p.x) < 36f && MathF.Abs(pw.pos.y - 3f - p.y) < 16f) return false;
            return true;
        }

        void DropBells(Player pl)
        {
            int want = MaxBells - LiveBells();
            for (int i = 0; i < want; i++)
            {
                Vec2 at = Vec2.Zero;
                bool found = false;
                if (i == 0)
                {
                    // the first one comes down on the player
                    Vec2 d = pl.pos - dial;
                    at = d.Length() < 104f ? dial + (d.LengthSq() > 1f ? d.Normalized() : Vec2.Down) * 104f : pl.pos;
                    found = DropSpotOk(at);
                }
                for (int tries = 0; tries < 24 && !found; tries++)
                {
                    at = dial + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(108f, 168f);
                    found = DropSpotOk(at);
                }
                if (!found) continue;
                at = at.Round();
                Vec2 where = at;
                var z = Blast(at, 24f, 1.45f, 30f);
                z.onFire = _ => LandBell(where);
                drops.Add(new Drop { z = z, at = at });
            }
            g.Sfx("spit", 0.6f, -6f);
        }

        void LandBell(Vec2 at)
        {
            if (dying || removed) return;
            float max = maxHp * 0.028f;
            var b = new Obstacle("bellringer_bell") { r = 11f, footY = -5f, hp = max, chip = Brass, data = new BellInfo { glow = 1f }, pos = at };
            // it shows how far gone it is (only its own picture changes here)
            b.onHit = (o, amount, info) =>
            {
                float left = (o.hp - amount) / max;
                o.frame = left < 0.34f ? 2 : left < 0.67f ? 1 : 0;
                return true;
            };
            b.onBreak = o => Silence(o, true);
            map.Add(b);
            bells.Add(b);
            Shake(4f);
            map.bullets.SparkAt(at + new Vec2(0, 2), Dust, 22);
            map.bullets.SparkAt(at + new Vec2(0, -12), Brass, 8);
            g.Sfx("break", 0.6f, -2f);
            TollSound(1.1f);
            if (!toldBell)
            {
                toldBell = true;
                map.bullets.Text(at + new Vec2(0, -44), "it answers every toll", Pale);
            }
        }

        /// A fallen bell rings in sympathy: a small ring of its own.
        void BellAnswers(Obstacle b)
        {
            if (dying) return;
            Vec2 at = b.pos + new Vec2(0, -3);
            float speed = 78f, life = (BellRing - 12f) / speed;
            var z = Wave(at, 12f, speed, life, 7f);
            z.warn = 0.35f;
            AddRing(new Ring { c = at, warn = 0.35f, r0 = 12f, speed = speed, life = life, small = true });
            if (b.data is BellInfo info) info.glow = 1f;
            map.bullets.SparkAt(b.pos + new Vec2(0, -16), Pale, 4);
            g.Sfx("clean", 1.1f, -10f);
        }

        /// A fallen bell has cracked through: it stays where it is and never rings again.
        void Silence(Obstacle b, bool say)
        {
            bells.Remove(b);
            answers.RemoveAll(a => a.bell == b);
            var husk = new Obstacle("bellringer_bell") { frame = 3, r = 9f, footY = -5f, blocksShots = false, chip = Brass, pos = b.pos };
            map.Add(husk);
            husks.Add(husk);
            // the oldest wreck goes to pieces
            while (husks.Count > MaxHusks) Scatter(husks[0]);
            if (!say) return;
            map.bullets.Text(b.pos + new Vec2(0, -42), "SILENCED", Teal);
            g.Sfx("clean", 0.5f, -4f);
        }

        /// A silent bell breaks up for good: a little rubble is all that stays.
        void Scatter(Obstacle husk)
        {
            husks.Remove(husk);
            if (husk.removed) return;
            map.bullets.SparkAt(husk.pos + new Vec2(0, -8), Brass, 14);
            if (crumbs++ < 6) map.AddDecor("bellringer_rubble_b", husk.pos, false, true);
            husk.Remove();
        }

        // ------------------------------------------------------------ the charge

        void BeginCrouch(Player pl)
        {
            chargesLeft--;
            Vec2 to = pl.pos - pos;
            chargeDir = to.LengthSq() > 1f ? to.Normalized() : new Vec2(side, 0);
            if (MathF.Abs(chargeDir.x) > 0.12f) side = chargeDir.x < 0f ? -1 : 1;
            chargeMax = LaneLength(chargeDir);
            crouchFor = Wait(chargesLeft == 2 ? 1.0f : 0.82f);
            Enter("crouch");
            Play("crouch", true);
            g.Sfx("roar", 0.8f, -6f);
        }

        /// How far he can run along a direction before the wall of the nave.
        float LaneLength(Vec2 dir)
        {
            var box = ArenaBox;
            float t = 420f;
            // he runs with the hand-bell held out a long way in front: it must not go through the wall
            if (dir.x > 0.001f) t = Math.Min(t, (box.Right - 56f - pos.x) / dir.x);
            else if (dir.x < -0.001f) t = Math.Min(t, (box.x + 56f - pos.x) / dir.x);
            if (dir.y > 0.001f) t = Math.Min(t, (box.Bottom - 12f - pos.y) / dir.y);
            else if (dir.y < -0.001f) t = Math.Min(t, (box.y + 30f - pos.y) / dir.y);
            return Math.Max(30f, t);
        }

        void EndCharge(Collider hit)
        {
            Shake(hit != null ? 4f : 1.5f);
            map.bullets.SparkAt(pos + chargeDir * 20f + new Vec2(0, -8), Dust, hit != null ? 16 : 6);
            if (hit != null)
            {
                g.Sfx("break", 0.8f, -3f);
                // a fallen bell in his way does not survive it
                if (hit.owner is Obstacle o && bells.Contains(o) && !o.removed) o.TakeDamage(1e6f, new HitInfo());
                // and a wreck goes to pieces
                else if (hit.owner is Obstacle w && husks.Contains(w) && !w.removed) Scatter(w);
            }
            Enter("skid");
            recoverFor = hit != null ? 0.75f : 0.5f;
            Play("hit", true);
        }

        // ------------------------------------------------------------ phases, openings, the end

        protected override void OnPhase(int p)
        {
            // called from inside a hit: only words here, he acts on it on his next tick
            shift = p;
            if (p == 2) g.Toast("The peal. Bells fall from the dark and answer every toll with a ring of their own. Shoot a fallen bell until it cracks and it goes silent.");
            else if (p >= 3) g.Toast("Midnight. Twelve tolls, and then he charges. Walk round with the hand of the dial and keep to the light. The crack in his bell is wide open.");
        }

        void BeginPhase(int p)
        {
            CancelSweep();
            // the announcement is not to be cut short by his own bell
            reson = 0f;
            deafen = false;
            deafCd = Math.Max(deafCd, 3f);
            if (p == 2)
            {
                needCall = true;
                hour = Math.Max(hour, 3);
                BeginCall();
            }
            else
            {
                hour = 12;
                // the light goes out, and for a moment so does everything else: whatever was still ringing stops
                map.zones.Clear("boss");
                rings.Clear();
                answers.Clear();
                Say("MIDNIGHT");
                foreach (var c in candles)
                    if (!c.removed) map.bullets.SparkAt(c.pos + new Vec2(0, -30), Candle, 6);
                BeginMidnight();
            }
        }

        protected override void OnStunned()
        {
            CancelSweep();
            Play("stunned", true);
        }

        protected override void OnStunEnd()
        {
            // whatever he was in the middle of is lost
            BeginStalk();
            if (state == "stalk") stalkLeft = 1.8f;
        }

        protected override float DamageMult(HitInfo info)
        {
            // still getting up from under it: nothing to teach yet
            if (!info.hasDir || info.dot || state == "wake") return 1f;
            float len = info.dir.Length();
            if (len < 0.001f || info.dir.x * side < 0.34f * len) return 1f;
            backHit = true;                                // it came from behind: into the bell
            return BackMult;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (hp <= 0f || !active || dying) return;
            float before = hp;
            backHit = false;
            base.TakeDamage(amount, info);
            if (!backHit || dying) return;
            // the bell on his back rings with every hit, and he hears all of it
            if (clangCd <= 0f)
            {
                clangCd = 0.35f;
                flinchT = 0.12f;
                map.bullets.SparkAt(BackBell(), Brass, 5);
                g.Sfx("clean", 0.7f + reson * 0.5f, -9f);
            }
            if (!toldBack)
            {
                toldBack = true;
                map.bullets.Text(pos + new Vec2(0, -TextHeight + 10f), "THE BELL RINGS: keep hitting his back!", Teal);
            }
            if (deafCd > 0f) return;
            reson += (before - hp) / (maxHp * 0.09f);
            resonHold = 1.5f;
            if (reson >= 1f && stunT <= 0f) deafen = true;
        }

        protected override void OnDying()
        {
            CancelSweep();
            Enter("dead");
            rings.Clear();
            answers.Clear();
            drops.Clear();
            dieClock = clock;
            // he comes down along the floor, a good way in front of his boots: never through the wall of the nave
            var box = ArenaBox;
            float ahead = pos.x + side * 82f;
            if ((ahead < box.x || ahead > box.Right) && pos.x - side * 82f > box.x && pos.x - side * 82f < box.Right) side = -side;
            if (spr != null) spr.flip = side < 0;
            map.bullets.Text(pos + new Vec2(0, -TextHeight), "The last toll", accent);
            TollSound(0.4f);
            // the bells he called die with him: they stay, cracked
            var live = bells.ToArray();
            map.Defer(() =>
            {
                foreach (var b in live)
                {
                    if (b.removed) continue;
                    map.bullets.SparkAt(b.pos + new Vec2(0, -10), Brass, 10);
                    b.Remove();
                    Silence(b, false);
                }
            });
        }

        protected override void DyingTick(float dt)
        {
            // the last toll puts the candles out as it passes them
            float reach = 16f + (clock - dieClock) * 210f;
            foreach (var c in candles)
                if (!c.removed && c.animFps > 0f && c.pos.DistanceTo(pos) <= reach) Snuff(c);
            dark = Mth.Lerp(dark, 0f, Math.Min(1f, 2.2f * dt));
            handShow = Mth.Lerp(handShow, 0f, Math.Min(1f, 4f * dt));
        }

        void Snuff(Obstacle c)
        {
            c.prop = "bellringer_candles_out";
            c.animFps = 0f;
            c.frame = 0;
            map.bullets.SparkAt(c.pos + new Vec2(0, -32), Dust, 4);
        }

        /// What the last toll left: the great bell on its side, split, and an empty cassock.
        public override void OnDefeated()
        {
            foreach (var c in candles)
                if (!c.removed && c.animFps > 0f) Snuff(c);
            if (!g.Art.HasProp("bellringer_remains")) return;
            var rest = new Obstacle("bellringer_remains") { solid = false, flip = side < 0, pos = pos };
            map.Add(rest);
        }

        // ------------------------------------------------------------ the picture

        /// The part of a flat ring (r0 to r1 about c) inside a wedge of
        /// half-angle `half` (under a quarter turn) about `mid`, as rows.
        static void FillWedge(RenderList r, Vec2 c, float r0, float r1, float mid, float half, Rgba col, RectF clip, int rowH = 2)
        {
            Vec2 e1 = Vec2.FromAngle(mid - half), e2 = Vec2.FromAngle(mid + half);
            int top = (int)MathF.Floor(Math.Max(c.y - r1, clip.y)), bottom = (int)MathF.Ceiling(Math.Min(c.y + r1, clip.Bottom));
            top -= ((top % rowH) + rowH) % rowH;
            for (int y = top; y < bottom; y += rowH)
            {
                float dy = y + rowH * 0.5f - c.y;
                float d2 = r1 * r1 - dy * dy;
                if (d2 <= 0f) continue;
                float x1 = MathF.Sqrt(d2);
                float x0 = MathF.Abs(dy) < r0 ? MathF.Sqrt(r0 * r0 - dy * dy) : 0f;
                // the wedge on this row: two half-planes through the centre
                float lo = -1e9f, hi = 1e9f;
                if (MathF.Abs(e1.y) < 1e-4f) { if (e1.x * dy < 0f) continue; }
                else if (e1.y > 0f) hi = Math.Min(hi, e1.x * dy / e1.y);
                else lo = Math.Max(lo, e1.x * dy / e1.y);
                if (MathF.Abs(e2.y) < 1e-4f) { if (dy * e2.x > 0f) continue; }
                else if (e2.y > 0f) lo = Math.Max(lo, dy * e2.x / e2.y);
                else hi = Math.Min(hi, dy * e2.x / e2.y);
                if (lo >= hi) continue;
                if (x0 > 0f)
                {
                    Span(r, c.x + Math.Max(lo, -x1), c.x + Math.Min(hi, -x0), y, rowH, col, clip);
                    Span(r, c.x + Math.Max(lo, x0), c.x + Math.Min(hi, x1), y, rowH, col, clip);
                }
                else Span(r, c.x + Math.Max(lo, -x1), c.x + Math.Min(hi, x1), y, rowH, col, clip);
            }
        }

        static void Span(RenderList r, float xa, float xb, int y, int h, Rgba col, RectF clip)
        {
            xa = MathF.Round(Math.Max(xa, clip.x));
            xb = MathF.Round(Math.Min(xb, clip.Right));
            if (xb - xa < 1f) return;
            r.Rect(xa, y, xb - xa, h, col);
        }

        static void ArcDots(RenderList r, Vec2 c, float radius, float a0, float a1, Rgba col, int size = 2, float spin = 0f)
        {
            float span = a1 - a0;
            int n = Math.Max(2, (int)(MathF.Abs(span) * radius / 7f));
            for (int i = 0; i <= n; i++)
            {
                float a = a0 + span * ((i + spin) / n);
                if (i == n && spin > 0f) break;
                float x = MathF.Round(c.x + MathF.Cos(a) * radius), y = MathF.Round(c.y + MathF.Sin(a) * radius);
                r.Rect(x - size / 2, y - size / 2, size, size, col);
            }
        }

        /// A band along part of a circle, as short straight pieces.
        static void ArcBand(RenderList r, Vec2 c, float radius, float mid, float span, float width, Rgba col, RectF clip)
        {
            int n = Math.Max(2, (int)(span * radius / 16f));
            for (int i = 0; i < n; i++)
            {
                float a0 = mid - span * 0.5f + span * i / n, a1 = mid - span * 0.5f + span * (i + 1) / n;
                Vec2 a = c + Vec2.FromAngle(a0) * radius, b = c + Vec2.FromAngle(a1) * radius;
                if (!clip.Contains((a + b) * 0.5f)) continue;
                r.Line(a, b, width, col);
            }
        }

        void DrawHand(Frame f)
        {
            if (handShow < 0.03f) return;
            var r = f.world;
            var box = ArenaBox;
            float k = handShow, half = GapWidth * 0.5f;
            Vec2 d = Vec2.FromAngle(handAng);
            float pulse = 0.82f + 0.18f * MathF.Sin(clock * 9f);
            // the light it throws across the dial: this is where the next ring will be open
            FillWedge(f.lights, dial, 12f, 73f, handAng, half, new Rgba(0.95f, 0.82f, 0.5f, 0.5f * k * pulse), box);
            FillWedge(r, dial, 12f, 73f, handAng, half, Pale.WithA(0.13f * k), box);
            ArcDots(r, dial, 73f, handAng - half, handAng + half, Pale.WithA(0.9f * k), 2);
            for (int s = -1; s <= 1; s += 2)
            {
                Vec2 e = Vec2.FromAngle(handAng + s * half);
                for (float q = 16f; q < 72f; q += 7f)
                {
                    Vec2 m = (dial + e * q).Round();
                    r.Rect(m.x - 1, m.y - 1, 2, 2, Pale.WithA(0.8f * k));
                }
            }
            if (phase >= 3 && tollsDone < tolls)
            {
                // midnight: where it will stand after this one, so the round can be walked
                Vec2 nx = Vec2.FromAngle(HourAngle(Wrap(handHour + 1)));
                r.Line(dial + nx * 16f, dial + nx * 50f, 1f, Pale.WithA(0.45f * k));
            }
            // the hand itself
            Vec2 a = dial + d * 5f, b = dial + d * 52f;
            r.Line(dial - d * 9f, dial + d * 55f, 5f, Ink.WithA(0.85f * k));
            r.Line(dial - d * 8f, b, 3f, Brass.WithA(k));
            r.Line(a, dial + d * 54f, 1f, Pale.WithA(k));
            r.Rect(dial.x - 2, dial.y - 2, 4, 4, Ink.WithA(k));
            r.Rect(dial.x - 1, dial.y - 1, 2, 2, Pale.WithA(k));
            f.Light(dial + d * 62f, Pale, 26f, 0.55f * k);
        }

        void DrawRings(Frame f)
        {
            var r = f.world;
            var box = ArenaBox.Grow(2f);
            foreach (var rg in rings)
            {
                float age = rg.t - rg.warn;
                if (age < 0f) continue;
                float radius = rg.r0 + rg.speed * age;
                float fade = Mth.Clamp((rg.life - age) / 0.35f, 0f, 1f);
                if (rg.small)
                {
                    if (dark > 0.05f) ArcBand(f.lights, rg.c, radius, 0f, Mth.Tau, 5f, new Rgba(0.8f, 0.62f, 0.3f, 0.5f * dark * fade), box);
                    continue;
                }
                // the gap is a patch of light that rides out with the ring
                float inner = Math.Max(2f, radius - 13f);
                FillWedge(f.lights, rg.c, inner, radius + 13f, rg.gap, rg.gapW * 0.5f, new Rgba(0.95f, 0.82f, 0.5f, 0.42f * fade), box);
                FillWedge(r, rg.c, inner, radius + 13f, rg.gap, rg.gapW * 0.5f, Pale.WithA(0.10f * fade), box);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vec2 e = Vec2.FromAngle(rg.gap + s * rg.gapW * 0.5f);
                    Vec2 m = rg.c + e * radius;
                    if (box.Contains(m)) r.Line(rg.c + e * (radius - 11f), rg.c + e * (radius + 11f), 2f, Pale.WithA(0.85f * fade));
                }
                // in the dark the ring itself has to carry its own light
                if (dark > 0.05f) ArcBand(f.lights, rg.c, radius, rg.gap + Mth.Pi, Mth.Tau - rg.gapW, 7f, new Rgba(0.85f, 0.6f, 0.28f, 0.55f * dark * fade), box);
            }
        }

        void DrawSweep(Frame f)
        {
            if (state != "wind" && state != "swing") return;
            var r = f.world;
            var box = ArenaBox;
            bool any = false;
            float half = SweepSpan / SweepParts * 0.5f;
            bool blink = (int)(clock * 10f) % 2 == 0;
            for (int i = 0; i < SweepParts; i++)
            {
                var z = sweepZ[i];
                if (z == null) continue;
                if (!z.fired && !z.done)
                {
                    any = true;
                    float p = Mth.Clamp(z.age / Math.Max(0.01f, windFor), 0f, 1f);       // the whole arc fills together
                    FillWedge(r, sweepAt, SweepIn, SweepOut, sweepMid[i], half + 0.005f, accent.WithA(0.24f), box);
                    FillWedge(r, sweepAt, SweepIn, SweepIn + (SweepOut - SweepIn) * p, sweepMid[i], half + 0.005f, accent.WithA(0.18f + 0.2f * p), box);
                }
                else
                {
                    // just swept: a white flash that dies quickly
                    float since = z.age - z.warn;
                    float k = 1f - Mth.Clamp(since / 0.2f, 0f, 1f);
                    if (k > 0f) FillWedge(r, sweepAt, SweepIn, SweepOut, sweepMid[i], half + 0.005f, accent.Lightened(0.6f).WithA(0.75f * k), box);
                }
            }
            if (!any) return;
            var edge = accent.Lightened(0.35f).WithA(blink ? 0.95f : 0.7f);
            float a0 = sweepAim - SweepSpan * 0.5f, a1 = sweepAim + SweepSpan * 0.5f;
            ArcDots(r, sweepAt, SweepOut, a0, a1, edge);
            ArcDots(r, sweepAt, SweepIn, a0, a1, edge);
            foreach (float a in new[] { a0, a1 })
            {
                Vec2 e = Vec2.FromAngle(a);
                for (float q = SweepIn; q <= SweepOut; q += 8f)
                {
                    Vec2 m = (sweepAt + e * q).Round();
                    r.Rect(m.x - 1, m.y - 1, 2, 2, edge);
                }
            }
        }

        void DrawLane(Frame f)
        {
            if (state != "crouch") return;
            var r = f.world;
            bool locked = st >= crouchFor - ChargeLock;
            bool on = (int)(clock * (locked ? 20f : 10f)) % 2 == 0;
            Vec2 o = pos.Round() + new Vec2(0, -6);
            Vec2 end = o + chargeDir * (chargeMax + ChargeReach);
            Vec2 sd = chargeDir.Orthogonal() * 22f;
            float p = Mth.Clamp(st / Math.Max(0.01f, crouchFor), 0f, 1f);
            r.Line(o, end, 44f, accent.WithA(0.2f));
            r.Line(o, o + chargeDir * ((chargeMax + ChargeReach) * p), 44f, accent.WithA(locked ? 0.34f : 0.2f));
            var edge = (locked ? Pale : accent.Lightened(0.35f)).WithA(on ? 0.95f : 0.7f);
            for (float q = 14f; q <= chargeMax + ChargeReach; q += 12f)
            {
                Vec2 a = (o + chargeDir * q + sd).Round(), b = (o + chargeDir * q - sd).Round();
                r.Rect(a.x - 1, a.y - 1, 2, 2, edge);
                r.Rect(b.x - 1, b.y - 1, 2, 2, edge);
            }
            if (dark > 0.05f) f.lights.Line(o, end, 44f, new Rgba(0.8f, 0.5f, 0.25f, 0.4f * dark));
        }

        static readonly Vec2[] SwingFist = { new Vec2(-8, -58), new Vec2(40, -56), new Vec2(47, -34), new Vec2(40, -18) };

        void HandBell(RenderList r, Vec2 at, float ang, Rgba tint)
        {
            int k = Wrap16(Mth.RoundToInt(ang / Mth.Tau * 16f));
            r.Prop(k < 8 ? "bellringer_handbell" : "bellringer_handbell_b", MathF.Round(at.x), MathF.Round(at.y), k % 8, false, tint);
        }

        static int Wrap16(int k) => ((k % 16) + 16) % 16;

        /// The hand-bell out on the end of its rope, coming round.
        void DrawSwing(Frame f)
        {
            if (state != "swing" || spr == null) return;
            var r = f.world;
            float u = Mth.Clamp(st / SweepTime, 0f, 1f);
            float reach = SweepOut - 16f;
            Vec2 p = pos.Round();
            for (int g2 = 2; g2 >= 0; g2--)
            {
                float uu = u - g2 * 0.09f;
                if (uu < 0f) continue;
                float a = sweepAim + sweepDir * (uu - 0.5f) * SweepSpan;
                Vec2 ground = sweepAt + Vec2.FromAngle(a) * reach;
                Vec2 at = ground + new Vec2(0, -12);
                r.layer = Layers.Sorted;
                r.key = ground.y;
                if (g2 == 0)
                {
                    Vec2 fist = p + new Vec2(side * SwingFist[Math.Min(3, spr.Frame)].x, SwingFist[Math.Min(3, spr.Frame)].y);
                    Vec2 crown = at - Vec2.FromAngle(a) * 13f;
                    r.key = Math.Max(ground.y, pos.y + 0.5f);
                    r.Line(fist, crown, 3f, RopeDark);
                    r.Line(fist, crown, 1f, RopeLight);
                    r.key = ground.y;
                    r.Sprite(g.Art.Shadows, 14, 0, 18, 7, MathF.Round(ground.x), MathF.Round(ground.y), 9, 3);
                }
                HandBell(r, at, a, g2 == 0 ? Rgba.White : new Rgba(1f, 1f, 1f, g2 == 1 ? 0.4f : 0.2f));
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        /// The bells on their way down: a shadow that grows, then the bell.
        void DrawDrops(Frame f)
        {
            var r = f.world;
            foreach (var d in drops)
            {
                float left = d.z.warn - d.z.age;
                float p = d.z.WarnProgress;
                r.layer = Layers.Decal;
                r.key = 2;
                r.Disc(d.at.x, d.at.y, 6f + 12f * p, (6f + 12f * p) * 0.6f, Ink.WithA(0.25f + 0.3f * p));
                if (left > 0.4f) continue;
                float q = 1f - left / 0.4f;
                float h = 330f * (1f - q) * (1f - q);
                r.layer = Layers.Sorted;
                r.key = d.at.y;
                r.Prop("bellringer_bell", d.at.x, d.at.y - MathF.Round(h), 0);
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        void DrawCount(Frame f)
        {
            if (state != "peal" || stunT > 0f || dying) return;
            var r = f.world;
            r.layer = Layers.EntityUi;
            r.key = 0;
            Vec2 p = pos.Round();
            float x0 = p.x - tolls * 3f + 1f, y = p.y - TextHeight + 14f;
            for (int i = 0; i < tolls; i++) r.Ui(i < tollsDone ? "pip_on" : "pip", MathF.Round(x0 + i * 6f), y);
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        public override void Draw(Frame f)
        {
            if (!floorLaid) LayFloor();
            var r = f.world;
            Vec2 p = pos.Round();
            var pl = map.player;
            if (!active && !dying && spr != null)
            {
                // asleep under the bell: nothing steps him yet, so the breathing runs off the world's clock
                spr.Play("sleep");
                spr.t = g.Clock * 1.2f;
                spr.flip = false;
            }

            // ---- midnight: the light goes, and what is left is candles, the dial and the crack in his bell
            float dk = dark;
            if (dk > 0.01f)
            {
                var a = f.ambient;
                var night = new Rgba(Math.Min(a.r, 0.36f), Math.Min(a.g, 0.40f), Math.Min(a.b, 0.58f));
                f.ambient = a.Lerp(night, dk);
                if (pl != null) f.Light(pl.pos + new Vec2(0, -12), Rgba.Hex("b9c8e6"), 62f, 0.42f * dk);
                f.Light(p + new Vec2(0, -34), Rgba.Hex("d6b98a"), 74f, 0.5f * dk);
            }
            foreach (var c in candles)
            {
                if (c.removed || c.animFps <= 0f) continue;
                float fl = 0.85f + 0.15f * MathF.Sin(g.Clock * 11f + c.pos.x);
                f.Light(c.pos + new Vec2(0, -30), Candle, 30f + 44f * dk, (0.2f + 0.75f * dk) * fl);
            }
            foreach (var b in bells)
            {
                if (b.removed) continue;
                float gl = b.data is BellInfo info ? info.glow : 0f;
                f.Light(b.pos + new Vec2(0, -14), Brass, 34f, 0.25f * dk + 0.7f * gl);
            }

            // ---- on the floor
            r.layer = Layers.Decal;
            r.key = 2;
            foreach (var rp in ripples)
                r.Prop("bellringer_ripple", rp.at.x, rp.at.y, (int)(rp.t * 9f), false, new Rgba(1f, 1f, 1f, 0.9f));
            DrawRings(f);
            DrawHand(f);
            DrawSweep(f);
            DrawLane(f);
            if (strikeGlow > 0f) f.Light(dial, Pale, 90f, 0.6f * strikeGlow);
            DrawDrops(f);

            // ---- himself
            r.layer = Layers.Sorted;
            r.key = pos.y;
            if (active || dying) DrawShadow(f, 30f);
            else DrawShadow(f, 34f, 1f);
            DrawSprite(f);
            DrawSwing(f);
            // the crack in the great bell: brighter the more it has been rung
            if (!dying && active)
            {
                float crack = 0.18f + 0.3f * dk + 0.75f * reson + (stunT > 0f ? 0.3f : 0f);
                f.Light(BackBell(), Teal, 22f + 22f * reson, crack);
                if (reson > 0.05f && stunT <= 0f)
                {
                    // it hums: a few short arcs off the lip
                    int n = 1 + (int)(reson * 3f);
                    Vec2 c = BackBell() + new Vec2(-side * 6, 4);
                    for (int i = 0; i < n; i++)
                    {
                        float rad = 16f + i * 6f + Mth.Fmod(clock * 22f, 6f);
                        float mid = side > 0 ? Mth.Pi : 0f;
                        ArcDots(r, c, rad, mid - 0.7f, mid + 0.7f, Teal.WithA(0.85f - 0.2f * i), 1);
                    }
                }
            }
            if (dying)
            {
                // the last toll: a ring that hurts nobody, going out over the whole floor
                float age = clock - dieClock, radius = 16f + age * 210f;
                float k = Mth.Clamp(1f - age / 1.5f, 0f, 1f);
                var box = ArenaBox.Grow(2f);
                r.layer = Layers.Decal;
                r.key = 2;
                ArcBand(f.lights, pos, radius, 0f, Mth.Tau, 12f, new Rgba(0.95f, 0.85f, 0.6f, 0.7f * k), box);
                ArcBand(r, pos, radius, 0f, Mth.Tau, 3f, Pale.WithA(0.8f * k), box);
                r.layer = Layers.Sorted;
                r.key = pos.y;
            }
            DrawStun(f);
            DrawCount(f);
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }

    /// Lays the flagstones of the nave. A floor paints its ground after it
    /// has furnished the boss's field, so anything BuildArena did to the
    /// tiles would be painted over: this waits for the first tick of the map
    /// instead, does it then, and is gone.
    public sealed class NaveFloor : Entity
    {
        readonly BellringerBoss owner;

        public NaveFloor(BellringerBoss owner)
        {
            this.owner = owner;
            steps = true;
        }

        public override void Step(float dt)
        {
            if (!owner.removed) owner.LayFloor();
            Remove();
        }
    }
}
