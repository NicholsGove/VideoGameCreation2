// Captain Sorrel Vane, Last Muster of the Windbreak (floor 10, Vane's Muster).
//
// A person, the player's size, and the first keeper who fights the way the
// player does. The idea is a duel, and the rule the player learns is to
// count: she has six shots (the six chambers shown over her hat), and when
// the sixth is gone she must stand and reload.
//
// Phase 1 "Six shots":  a thin aiming line that follows, locks, and then a
//                       shot; three or four in a row, a roll away, the rest,
//                       then the reload (hits do 1.5x while she loads). The
//                       last shot of a string is laid ahead of a moving
//                       player, and the line shows it. Up close she cuts.
// Phase 2 "Steel":      at 62% she adds the sabre. Dash-cuts along a marked
//                       lane (a miss leaves her off balance for a second:
//                       1.5x). Shoot her too freely and the sabre comes up in
//                       guard: bullets go straight back where they came from.
//                       Wait it out and dodge the riposte, or step in and
//                       break the guard with a melee hit. Her whistle brings
//                       two raiders out of the tents.
// Phase 3 "Muster":     at 30% the flag goes up and the Rootbed's echoes of
//                       her riflemen answer. "Volley!": a rank at one fence
//                       fires lanes across the ground with holes where men
//                       are missing; then the second rank, from the other
//                       fence, fires through exactly those holes. Smoke pots
//                       hide her (and her six chambers: keep counting). Her
//                       dash-cuts come in pairs, and she is cracked with
//                       rootglass like the echoes she commands.
//
// Everything of hers that is not an ordinary enemy is drawn and stepped here
// (the rank, the smoke, the pots): none of it can be hit, all of it is capped.
// The flag is its own entity because it outlives her.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class CaptainBoss : BossBase
    {
        const int Chambers = 6;
        const float ShotSpeed = 320f;
        const float ReflectRadius = 15f;
        const int Rows = 16;                    // files in a rank, fence to fence
        const int MaxClouds = 2, Puffs = 9, MaxRaiders = 2;
        const float CloudRadius = 44f, CloudLife = 7.5f;

        static readonly Rgba Brass = Rgba.Hex("e0b040"), Steel = Rgba.Hex("c9d3de"), Teal = Rgba.Hex("4fc7b4");
        static readonly Rgba Paper = Rgba.Hex("fbf9f2"), Gold = Rgba.Hex("f7d16d"), Ink = Rgba.Hex("17111b"), Spent = Rgba.Hex("5b4b63");
        static readonly string[] P1 = { "burst" };
        static readonly string[] P2 = { "burst", "dash", "burst", "dash" };
        static readonly string[] P3 = { "volley", "burst", "dash2", "smoke", "burst", "dash2" };

        // ---- the duel
        int ammo = Chambers, burstLeft, turn, phaseEvent, chainLeft;
        float strafe = 1f, strafeFlipT, rollCd = 3f, slashCd, guardCd = 4f, whistleCd, smokeCd, pressure, hitT;
        float aimT, trackLen, lockLen, flashT, parryT, emptyT, lead;
        int burstSize;
        Vec2 plVel;
        bool locked, dashHit, riposte, guardBroken, brokenNow, turned, pairCut, taughtReload, taughtGuard, taughtMiss, taughtTurn, thrown, spoke;
        string afterThrow = "", aimSuffix = "";
        Vec2 aimDir = Vec2.Right, rollDir, dashDir, dashFrom, dashTo;
        float rollT, dashLen, dashGone, reloadLen;
        Zone curZone;                           // the lane or circle she is winding up behind
        readonly List<Enemy> raiders = new List<Enemy>();
        readonly Vec2[] ghostAt = new Vec2[4];
        readonly float[] ghostT = new float[4];
        readonly int[] ghostFrame = new int[4];
        int ghostI;
        float ghostD;

        // ---- the ground
        readonly List<Vec2> tents = new List<Vec2>();
        CaptainFlag flag;

        // ---- the rank
        struct Rifle { public Vec2 pos; public bool right, live; public float t, fireAt; }
        readonly Rifle[] rank = new Rifle[Rows * 2];
        readonly bool[] hole = new bool[Rows];
        float volleyT, secondAt, volleyEnd;
        bool secondCalled, rankRight;

        // ---- smoke
        sealed class Cloud
        {
            public Vec2 pos;
            public float t;
            public readonly Vec2[] off = new Vec2[Puffs];
            public readonly float[] phase = new float[Puffs];
        }
        readonly List<Cloud> clouds = new List<Cloud>();
        bool potFlying;
        Vec2 potFrom, potTo;
        float potT;

        public CaptainBoss()
        {
            bodyY = 8f;
            bodyR = 7f;
            breakable = false;          // she keeps the break meter herself (see DamageMult), to word it for a person
        }

        protected override float TextHeight => 54f;
        public override float DrawExtent => 760f;       // the rank and the smoke are hers to draw, wherever she is

        /// She is small: the view leans further toward her than it does for the big keepers.
        public override Vec2 CameraLean(Player pl)
        {
            Vec2 d = (BodyCenter() - pl.pos) * 0.32f;
            float len = d.Length();
            return len > 58f ? d * (58f / len) : d;
        }

        // ------------------------------------------------------------ the parade ground

        public override void BuildArena()
        {
            var box = ArenaBox;
            Vec2 c = ArenaCenter;

            // the square, limed on the ground, and the marks where the files stood
            for (int i = -3; i <= 3; i++)
            {
                map.AddDecor("captain_chalk_h", new Vec2(c.x + i * 48, c.y - 96), i % 2 == 0, true);
                map.AddDecor("captain_chalk_h", new Vec2(c.x + i * 48, c.y + 110), i % 2 != 0, true);
            }
            for (int i = -2; i <= 1; i++)
            {
                map.AddDecor("captain_chalk_v", new Vec2(c.x - 168, c.y + 31 + i * 48), false, true);
                map.AddDecor("captain_chalk_v", new Vec2(c.x + 168, c.y + 31 + i * 48), true, true);
            }
            for (int row = 0; row < 2; row++)
                for (int i = -5; i <= 5; i++)
                {
                    if (i == 0 || (row == 1 && (i == -3 || i == 4))) continue;      // gaps in the files, even here
                    map.AddDecor("captain_chalk_x", new Vec2(c.x + i * 26, c.y - 62 + row * 18), (i + row) % 2 == 0, true);
                }
            // the ring where a captain stands to be seen
            Vec2 ring = c + new Vec2(0, 40);
            map.AddDecor("captain_chalk_ring", ring, false, true);
            map.AddDecor("captain_chalk_ring", ring, true, true);
            // (the lower half of the ring is the same quarter, turned over by hand below)
            map.AddNow(new CaptainRing { pos = ring });

            // the flag, at half mast until the muster is called
            flag = map.AddNow(new CaptainFlag { pos = new Vec2(c.x, box.y + 54f) });

            // sandbag lines: low, shots pass over them, bodies go round
            Sandbags(c + new Vec2(-146, 22), 0);
            Sandbags(c + new Vec2(146, 22), 1);
            Sandbags(c + new Vec2(-78, -112), 2);
            Sandbags(c + new Vec2(78, -112), 2);
            SandbagEnd(c + new Vec2(-232, 118), 0);
            SandbagEnd(c + new Vec2(232, 118), 1);
            SandbagEnd(c + new Vec2(-190, 30), 1);
            SandbagEnd(c + new Vec2(190, 30), 0);

            // the raiders' tents along the top, where the muster used to sleep
            foreach (float sx in new[] { -1f, 1f })
            {
                Vec2 t = new Vec2(c.x + sx * 214f, box.y + 36f);
                tents.Add(t + new Vec2(0, 8f));
                map.AddNow(new Obstacle("captain_tent") { frame = sx < 0 ? 0 : 1, flip = sx > 0, w = 50f, h = 12f, footY = -6f, chip = Rgba.Hex("a89878"), pos = t.Round() });
                Small("captain_rifles", t + new Vec2(sx * -44f, 6f), 4f);
                Small("captain_ammo", t + new Vec2(sx * 46f, 10f), 6f);
            }
            Small("captain_drum", new Vec2(c.x + 22f, box.y + 60f), 5f);
            Small("captain_ammo", c + new Vec2(-146, 6), 6f);
            Small("captain_rifles", c + new Vec2(170, 8), 4f);
            // the butts, down by the gate
            Small("captain_target", new Vec2(box.x + 34f, box.Bottom - 16f), 4f);
            Small("captain_target", new Vec2(box.x + 70f, box.Bottom - 10f), 4f, true);
            Small("captain_target", new Vec2(box.Right - 40f, box.Bottom - 14f), 4f, true);
            map.AddDecor("rbarrel", new Vec2(box.Right - 76f, box.Bottom - 8f));
            map.AddDecor("planks", new Vec2(box.x + 120f, box.Bottom - 22f), false, true);
            map.AddDecor("planks", c + new Vec2(206, -128), true, true);
            map.AddDecor("bones", c + new Vec2(-250, 70), false, true);
        }

        void Sandbags(Vec2 at, int frame)
        {
            map.AddNow(new Obstacle("captain_sandbags") { frame = frame, w = 42f, h = 7f, footY = -4f, blocksShots = false, chip = Rgba.Hex("b39a6c"), pos = at.Round() });
        }

        void SandbagEnd(Vec2 at, int frame)
        {
            map.AddNow(new Obstacle("captain_sandbags_end") { frame = frame, w = 20f, h = 6f, footY = -3f, blocksShots = false, chip = Rgba.Hex("b39a6c"), pos = at.Round() });
        }

        void Small(string prop, Vec2 at, float r, bool flip = false)
        {
            map.AddNow(new Obstacle(prop) { r = r, footY = -2f, blocksShots = false, flip = flip, chip = Rgba.Hex("8d6840"), pos = at.Round() });
        }

        protected override void OnStart()
        {
            if (spr != null) spr.Play("wait");
        }

        public override void Activate()
        {
            base.Activate();
            if (spr != null) spr.Play("draw", true);
            stateT = 1.5f;
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            flashT = Math.Max(0f, flashT - dt);
            parryT = Math.Max(0f, parryT - dt);
            hitT = Math.Max(0f, hitT - dt);
            emptyT = Math.Max(0f, emptyT - dt);
            for (int i = 0; i < ghostT.Length; i++) ghostT[i] = Math.Max(0f, ghostT[i] - dt);

            if (state == "guard") TurnShots(dt);
            if (guardBroken)
            {
                guardBroken = false;
                brokenNow = false;
                if (stunT <= 0f) Stun(2.6f, "GUARD BROKEN: she is wide open!");
            }
            if (brokenNow)
            {
                brokenNow = false;
                if (stunT <= 0f) Stun(3f, "BROKEN: she is wide open!");
            }

            StepRank(dt);
            StepSmoke(dt);
            raiders.RemoveAll(e => e.removed);

            // a dash or a roll never leaves her outside the fence
            var box = ArenaBox;
            if (pos.x < box.x + 4f || pos.x > box.Right - 4f || pos.y < box.y + 4f || pos.y > box.Bottom + 4f) Teleport(ClampToArena(pos, 8f));
        }

        /// While the sabre is up, a shot of the player's that reaches her goes
        /// straight back the way it came. The list is edited in place, before
        /// the bullet pass of this tick.
        void TurnShots(float dt)
        {
            var list = map.bullets.list;
            Vec2 c = BodyCenter();
            bool any = false;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (!b.fromPlayer || b.left <= 0f) continue;
                Vec2 step = b.vel * dt;
                float len2 = step.LengthSq();
                float t = len2 <= 0.0001f ? 0f : Mth.Clamp((c - b.pos).Dot(step) / len2, 0f, 1f);
                if ((b.pos + step * t).DistanceSqTo(c) > ReflectRadius * ReflectRadius) continue;
                float sp = b.vel.Length();
                if (sp < 1f) continue;
                Vec2 back = -(b.vel / sp);
                b.fromPlayer = false;
                b.gun = false;
                b.crit = false;
                b.melee = false;
                b.pierce = 0;
                b.owner = 0;
                b.mult = 0f;
                b.homing = 0f;
                b.turn = 0f;
                b.wave = 0f;
                b.accel = 0f;
                b.pellet = true;
                b.radius = 2f;
                b.vel = back * Math.Min(sp, 300f);
                b.dmg = Dmg(9f);
                b.left = 340f;
                b.flown = 0f;
                b.knock = 30f;
                b.color = Steel;
                list[i] = b;
                any = true;
                map.bullets.SparkAt(b.pos, Paper, 5);
            }
            if (!any) return;
            turned = true;
            if (parryT <= 0f)
            {
                g.Sfx("hit", 1.9f, -3f);
                if (spr != null) spr.Play("parry", true);
            }
            parryT = 0.16f;
            if (!taughtTurn)
            {
                taughtTurn = true;
                map.bullets.Text(pos + new Vec2(0, -TextHeight - 10f), "Your shots come back: hold fire!", Gold);
            }
        }

        // ------------------------------------------------------------ the fight

        float StalkTime() => phase == 1 ? 0.9f : phase == 2 ? 0.7f : 0.6f;
        int Raiders() => raiders.Count;

        protected override void Fight(float dt, Player pl)
        {
            Vec2 to = pl.pos - pos;
            float dist = to.Length();
            Vec2 dir = dist > 0.01f ? to / dist : facing;
            rollCd -= dt;
            slashCd -= dt;
            guardCd -= dt;
            whistleCd -= dt;
            smokeCd -= dt;
            strafeFlipT -= dt;
            pressure = Math.Max(0f, pressure - 1.1f * dt);
            // how the player is moving, steadied: some of her shots are laid ahead of them
            Vec2 pv = pl.velocity;
            float pvl = pv.Length();
            if (pvl > 120f) pv = pv * (120f / pvl);
            plVel = plVel.Lerp(pv, Math.Min(1f, 7f * dt));

            if (phaseEvent != 0 && Interruptible())
            {
                StartPhaseEvent();
                return;
            }

            switch (state)
            {
                case "idle":
                    stateT -= dt;
                    Face(dir);
                    if (spr != null && (spr.name != "draw" || spr.done)) spr.Play("idle");
                    if (stateT <= 0f) Go("stalk", StalkTime());
                    break;

                case "stalk":
                    Stalk(dt, pl, dir, dist);
                    break;

                case "aim":
                    Aim(dt, pl, dir, dist);
                    break;

                case "fire":
                    stateT -= dt;
                    if (stateT <= 0f)
                    {
                        if (burstLeft > 0 && ammo > 0) BeginAim(false, pl);
                        else if (ammo <= 0)
                        {
                            // the hammer falls on nothing: that is the sound to listen for
                            g.Sfx("empty", 0.9f, -2f);
                            emptyT = 0.5f;
                            Go("stalk", 0.4f);
                        }
                        else BeginRoll(pl, dir, StalkTime());
                    }
                    break;

                case "roll":
                    Roll(dt);
                    break;

                case "reload":
                    Reload(dt);
                    break;

                case "slashWind":
                    stateT -= dt;
                    if (stateT <= 0f)
                    {
                        if (spr != null) spr.Play("slash", true);
                        var sw = map.AddFx("swoosh", BodyCenter() + new Vec2(0, -6f) + facing * 6f, facing.Angle(), 14f);
                        sw.scale = 1.2f;
                        g.Sfx("swing", 0.9f);
                        curZone = null;
                        Go("slash", 0.4f);
                    }
                    break;

                case "slash":
                    stateT -= dt;
                    if (stateT <= 0f) Go("stalk", 0.45f);
                    break;

                case "dashWind":
                    DashWind(dt, pl);
                    break;

                case "dash":
                    Dash(dt, pl);
                    break;

                case "dashEnd":
                    stateT -= dt;
                    if (stateT <= 0f) Go("stalk", StalkTime());
                    break;

                case "overreach":
                    stateT -= dt;
                    if (stateT <= 0f) Go("stalk", 0.3f);
                    break;

                case "guard":
                    Guard(dt, pl, dir, dist);
                    break;

                case "whistle":
                    Whistle(dt);
                    break;

                case "steel":
                    stateT -= dt;
                    Face(dir);
                    if (spr != null && spr.name == "hit" && stateT < 0.75f) spr.Play("draw", true);
                    if (stateT <= 0f) BeginWhistle();
                    break;

                case "muster":
                    stateT -= dt;
                    Face(dir);
                    if (spr != null && spr.name == "hit" && stateT < 1.3f) spr.Play("command", true);
                    if (stateT <= 0f)
                    {
                        turn = 1;               // the plan's first entry is the volley, and this is it
                        BeginVolley(pl);
                    }
                    break;

                case "command":
                    Command(dt, pl);
                    break;

                case "throw":
                    Throw(dt, pl, dir);
                    break;

                default:
                    Go("stalk", 0.4f);
                    break;
            }
        }

        bool Interruptible()
        {
            switch (state)
            {
                case "dash": case "dashWind": case "roll": case "command": case "throw": case "slashWind": case "steel": case "muster": return false;
                default: return true;
            }
        }

        void StartPhaseEvent()
        {
            int p = phaseEvent;
            phaseEvent = 0;
            CancelWindUp();
            SetPresent(true);
            ammo = Chambers;
            turn = 0;
            pressure = 0f;
            if (p == 2)
            {
                if (spr != null) spr.Play("hit", true);
                Say("Steel, then.");
                g.Sfx("swing", 0.7f);
                guardCd = 5f;
                whistleCd = 0f;
                Go("steel", 1.0f);
            }
            else
            {
                // what answers the muster shows what she is: the same captain, cracked with rootglass and doubled
                if (g.Art.bosses.TryGetValue("captain_muster", out var torn))
                {
                    bool left = spr != null && spr.flip;
                    spr = new SpriteAnim(torn, "idle") { flip = left };
                }
                map.bullets.SparkAt(BodyCenter() + new Vec2(0, -8f), Teal, 26);
                if (spr != null) spr.Play("hit", true);
                Say("MUSTER!");
                g.Sfx("roar", 1.5f, -2f);
                Shake(3f);
                if (flag != null && !flag.removed) flag.want = 1f;
                smokeCd = 3f;
                Go("muster", 1.5f);
            }
        }

        void CancelWindUp()
        {
            if (curZone != null && !curZone.fired) curZone.done = true;
            curZone = null;
            locked = false;
        }

        // ---- walking the ring

        void Stalk(float dt, Player pl, Vec2 dir, float dist)
        {
            // in the muster she keeps to her smoke while there is some
            Cloud home = phase >= 3 ? NearestCloud(pos, 220f) : null;
            float near = phase == 1 ? 96f : 78f, far = phase == 1 ? 150f : 128f;
            Vec2 want = dir.Orthogonal() * strafe;
            if (dist > far) want += dir * 0.9f;
            else if (dist < near) want -= dir * 0.9f;
            if (home != null)
            {
                Vec2 th = home.pos - pos;
                float hd = th.Length();
                want = hd > 14f ? th / hd : Vec2.Zero;
            }
            else
            {
                var box = ArenaBox;
                Vec2 c = box.Center;
                if (pos.x < box.x + 40f || pos.x > box.Right - 40f || pos.y < box.y + 44f || pos.y > box.Bottom - 30f) want += (c - pos).Normalized() * 1.3f;
            }
            bool moving = want.LengthSq() > 0.01f;
            if (moving)
            {
                float speed = def.speed * (phase == 1 ? 0.62f : 0.72f);
                Vec2 before = pos;
                var bump = Slide(want.Normalized() * speed * dt);
                if ((bump != null || pos.DistanceTo(before) < speed * dt * 0.4f) && strafeFlipT <= 0f)
                {
                    strafe = -strafe;
                    strafeFlipT = 0.6f;
                }
            }
            Face(dir);
            if (spr != null) spr.Play(moving ? "walk" : "idle");

            // answers to what the player is doing
            if (dist < 36f && slashCd <= 0f)
            {
                BeginSlash(dir);
                return;
            }
            if (phase >= 2 && pressure >= 6f && guardCd <= 0f && ammo > 0)
            {
                BeginGuard();
                return;
            }
            if (rollCd <= 0f && ShotIncoming())
            {
                Vec2 side = dir.Orthogonal() * (g.Rnd.Chance(0.5f) ? 1f : -1f);
                BeginRoll(pl, dir, Math.Max(0.25f, stateT), side);
                return;
            }
            stateT -= dt;
            if (stateT <= 0f) NextMove(pl, dir, dist);
        }

        /// Is one of the player's shots about to land? She has a roll for that, as the player has.
        bool ShotIncoming()
        {
            var list = map.bullets.list;
            Vec2 c = BodyCenter();
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (!b.fromPlayer || b.left <= 0f) continue;
                Vec2 rel = c - b.pos;
                float d2 = rel.LengthSq();
                if (d2 > 46f * 46f) continue;
                float sp = b.vel.Length();
                if (sp < 1f) continue;
                Vec2 v = b.vel / sp;
                float along = rel.Dot(v);
                if (along <= 0f) continue;
                if ((rel - v * along).LengthSq() < 9f * 9f) return true;
            }
            return false;
        }

        void NextMove(Player pl, Vec2 dir, float dist)
        {
            if (ammo <= 0)
            {
                if (phase >= 3 && smokeCd <= 0f && !potFlying)
                {
                    afterThrow = "reload";
                    BeginThrow(pos + dir * -10f);
                }
                else BeginReload();
                return;
            }
            if (phase >= 2 && whistleCd <= 0f && Raiders() == 0)
            {
                BeginWhistle();
                return;
            }
            string[] plan = phase == 1 ? P1 : phase == 2 ? P2 : P3;
            string m = plan[turn % plan.Length];
            turn++;
            switch (m)
            {
                case "dash":
                    BeginDash(pl, 1, false);
                    break;
                case "dash2":
                    BeginDash(pl, 2, false);
                    break;
                case "volley":
                    BeginVolley(pl);
                    break;
                case "guard":
                    BeginGuard();
                    break;
                case "smoke":
                    if (smokeCd <= 0f && !potFlying)
                    {
                        afterThrow = "";
                        // off to one side, so she has to be followed into it
                        Vec2 side = dir.Orthogonal() * strafe;
                        BeginThrow(ClampToArena(pos + side * 46f - dir * 14f, 50f));
                    }
                    else BeginBurst(pl);
                    break;
                default:
                    BeginBurst(pl);
                    break;
            }
        }

        // ---- the revolver

        void BeginBurst(Player pl)
        {
            int n = phase == 1 ? (g.Rnd.Chance(0.5f) ? 3 : 4) : 3;
            if (ammo - n == 1) n++;                 // never leave a single round for a burst of its own
            burstLeft = Math.Min(ammo, n);
            burstSize = burstLeft;
            BeginAim(true, pl);
        }

        void BeginAim(bool first, Player pl)
        {
            trackLen = Wait(first ? (phase == 3 ? 0.36f : 0.48f) : (phase == 3 ? 0.2f : 0.27f));
            lockLen = Wait(phase == 3 ? 0.27f : 0.3f);
            aimT = 0f;
            locked = false;
            // the last shot of a string is laid where the player is going, not where they are;
            // in the muster only the first is not. The line shows it: do not walk into it.
            int k = burstSize - burstLeft;
            lead = phase >= 3 ? (k == 0 ? 0f : k == 1 ? 0.4f : 1f) : (burstLeft == 1 && burstSize > 1 ? 1f : burstLeft == 2 && burstSize > 3 ? 0.5f : 0f);
            if (first) aimDir = (pl.Center() - MuzzleGround()).Normalized();
            PoseAim();
            Go("aim");
        }

        /// The three aiming poses: level, raised, lowered.
        void PoseAim()
        {
            Face(aimDir);
            float lift = MathF.Atan2(aimDir.y, Math.Abs(aimDir.x));
            aimSuffix = lift < -0.33f ? "_up" : lift > 0.38f ? "_dn" : "";
            if (spr != null) spr.Play("aim" + aimSuffix);
        }

        /// Where the muzzle is drawn, for the pose she is in.
        Vec2 MuzzleScreen()
        {
            Vec2 m = aimSuffix == "_up" ? new Vec2(16, -28) : aimSuffix == "_dn" ? new Vec2(19, -6) : new Vec2(20, -18);
            bool left = spr != null ? spr.flip : facing.x < 0f;
            return pos + new Vec2(left ? -m.x : m.x, m.y);
        }

        /// The same point on the ground plane, where shots travel (they are drawn Height higher).
        Vec2 MuzzleGround() => MuzzleScreen() - new Vec2(0, Bullets.Height);

        void Aim(float dt, Player pl, Vec2 dir, float dist)
        {
            aimT += dt;
            if (!locked)
            {
                Vec2 from = MuzzleGround();
                float ahead = Math.Max(0f, trackLen + lockLen - aimT) + from.DistanceTo(pl.Center()) / ShotSpeed;
                Vec2 want = (pl.Center() + plVel * (ahead * lead) - from).Normalized();
                aimDir = aimDir.Slerp(want, Math.Min(1f, 9f * dt)).Normalized();
                PoseAim();
                if (dist < 34f && slashCd <= 0f)
                {
                    BeginSlash(dir);
                    return;
                }
                if (phase >= 2 && pressure >= 6f && guardCd <= 0f)
                {
                    BeginGuard();
                    return;
                }
                if (aimT >= trackLen)
                {
                    locked = true;
                    g.Sfx("ui", 1.7f, -8f);       // the hammer comes back
                }
                return;
            }
            if (aimT >= trackLen + lockLen) FireShot();
        }

        void FireShot()
        {
            Vec2 from = MuzzleGround();
            ShootEx(new Bullets.Shot { pos = from, vel = aimDir * ShotSpeed, dmg = 15f, left = 470f, color = Rgba.Hex("f4d58a"), radius = 2.5f, knock = 50f });
            ammo--;
            burstLeft--;
            locked = false;
            flashT = 0.1f;
            if (spr != null) spr.Play("fire" + aimSuffix, true);
            g.Sfx("shot", 0.82f, -1f);
            map.bullets.SparkAt(from + aimDir * 3f, Rgba.Hex("f4b14b"), 4);
            Go("fire", 0.2f);
        }

        void BeginReload()
        {
            CancelWindUp();
            reloadLen = phase == 1 ? 3.0f : phase == 2 ? 2.7f : 2.4f;
            if (spr != null) spr.Play("reload_open", true);
            g.Sfx("reload", 0.8f);
            map.bullets.SparkAt(pos + new Vec2(facing.x < 0f ? -7f : 7f, -4f), Brass, 6);      // six spent cases
            if (!taughtReload)
            {
                taughtReload = true;
                map.bullets.Text(pos + new Vec2(0, -TextHeight), "SIX SHOTS SPENT: hit her while she reloads!", Gold);
            }
            else Say("Reloading");
            Go("reload", reloadLen);
        }

        void Reload(float dt)
        {
            stateT -= dt;
            float done = 1f - stateT / reloadLen;
            // rounds go in one at a time, and can be counted
            int want = Mth.Clamp((int)((done - 0.12f) / 0.76f * Chambers), 0, Chambers);
            if (want > ammo)
            {
                ammo = want;
                g.Sfx("ui", 1.3f, -10f);
            }
            if (spr != null)
            {
                if (stateT <= 0.24f) spr.Play("reload_close");
                else if (spr.name != "reload_open" || spr.done) spr.Play("reload_load");
            }
            if (stateT <= 0f)
            {
                ammo = Chambers;
                g.Sfx("reload", 1.25f, -2f);
                Go("stalk", 0.35f);
            }
        }

        // ---- the roll

        void BeginRoll(Player pl, Vec2 dir, float then, Vec2? prefer = null)
        {
            // sideways or away, whichever leaves her the most room
            var box = ArenaBox;
            Vec2 best = -dir;
            float bestScore = -1e9f;
            Cloud home = phase >= 3 ? NearestCloud(pos, 200f) : null;
            foreach (var d in new[] { dir.Orthogonal(), -dir.Orthogonal(), (-dir + dir.Orthogonal()).Normalized(), (-dir - dir.Orthogonal()).Normalized(), -dir })
            {
                Vec2 at = pos + d * 78f;
                float room = Math.Min(Math.Min(at.x - box.x, box.Right - at.x), Math.Min(at.y - box.y, box.Bottom - at.y));
                float score = Math.Min(room, 70f);
                if (map.physics.Blocked(at + new Vec2(0, -bodyY), bodyR + 2f, Collider.Solid)) score -= 60f;
                if (home != null) score -= at.DistanceTo(home.pos) * 0.5f;
                if (prefer.HasValue) score += d.Dot(prefer.Value) * 20f;
                score += g.Rnd.Range(0f, 12f);
                if (score > bestScore) { bestScore = score; best = d; }
            }
            rollDir = best;
            rollT = 0f;
            rollCd = phase == 1 ? 6f : phase == 2 ? 5f : 4f;
            stateT = then;
            CancelWindUp();
            if (spr != null)
            {
                spr.Play("roll", true);
                if (Math.Abs(rollDir.x) > 0.2f) spr.flip = rollDir.x < 0f;
            }
            g.Sfx("roll", 0.9f, -2f);
            state = "roll";
        }

        void Roll(float dt)
        {
            rollT += dt;
            // 80 px in a third of a second, untouchable for the middle of it, like the player's own
            if (rollT > 0.04f && rollT < 0.36f) Slide(rollDir * (250f * dt));
            SetPresent(!(rollT > 0.05f && rollT < 0.31f));
            if (rollT >= 0.42f)
            {
                SetPresent(true);
                Go("stalk", stateT);
            }
        }

        // ---- the sabre

        void BeginSlash(Vec2 dir)
        {
            CancelWindUp();
            Face(dir);
            slashCd = 2.4f;
            if (spr != null) spr.Play("slash_wind", true);
            curZone = Blast(pos + new Vec2(0, -3f) + dir * 17f, 25f, 0.46f, 18f);
            g.Sfx("swing", 1.5f, -6f);
            Go("slashWind", Wait(0.46f));
        }

        void BeginDash(Player pl, int chain, bool asRiposte)
        {
            CancelWindUp();
            chainLeft = chain - 1;
            pairCut = chain > 1;
            riposte = asRiposte;
            dashHit = false;
            WindDash(pl, asRiposte ? 0.6f : 0.68f);
        }

        void WindDash(Player pl, float warn, float follow = 0.45f)
        {
            AimDash(pl);
            // one cut is her full hit; the two quick cuts of the muster are lighter each
            curZone = Lane(dashFrom, dashTo, 22f, warn, pairCut ? 16f : def.damage);
            curZone.onFire = z =>
            {
                if (state != "dashWind" || curZone != z) return;
                dashGone = 0f;
                ghostD = 99f;
                if (spr != null) spr.Play("dash", true);
                g.Sfx("swing", 0.6f, 2f);
                state = "dash";
            };
            aimT = 0f;
            trackLen = Wait(warn) * follow;       // the lane follows the player this long, then it is set
            if (spr != null) spr.Play("dash_wind", true);
            g.Sfx("swing", 1.8f, -8f);
            Go("dashWind", Wait(warn) + 0.3f);
        }

        /// Where a dash from here would carry her: through the player and a little past, stopping at anything solid.
        void AimDash(Player pl)
        {
            Vec2 to = pl.pos - pos;
            float d = to.Length();
            dashDir = d > 0.01f ? to / d : facing;
            float len = Mth.Clamp(d + 62f, 110f, 236f);
            Vec2 c = new Vec2(body.x, body.y);
            if (map.physics.Ray(c + dashDir * (bodyR + 1f), c + dashDir * len, Collider.Solid, out var point, out _)) len = Math.Max(24f, c.DistanceTo(point) - bodyR - 1f);
            Vec2 end = ClampToArena(pos + dashDir * len, 12f);
            dashLen = pos.DistanceTo(end);
            dashFrom = pos + new Vec2(0, -2f);
            dashTo = end + new Vec2(0, -2f);
            Face(dashDir);
        }

        void DashWind(float dt, Player pl)
        {
            aimT += dt;
            stateT -= dt;
            if (aimT < trackLen && curZone != null && !curZone.fired)
            {
                AimDash(pl);
                curZone.pos = dashFrom;
                curZone.to = dashTo;
            }
            // the lane should have sent her by now; if it was swept away, do not stand here for ever
            if (stateT <= 0f)
            {
                CancelWindUp();
                Go("stalk", 0.4f);
            }
        }

        void Dash(float dt, Player pl)
        {
            const float speed = 540f;
            float step = Math.Min(speed * dt, dashLen - dashGone);
            Vec2 before = pos;
            var bump = step > 0f ? Slide(dashDir * step) : null;
            float moved = pos.DistanceTo(before);
            dashGone += step;
            ghostD += moved;
            if (ghostD >= 16f)
            {
                ghostD = 0f;
                ghostAt[ghostI] = before;
                ghostT[ghostI] = 0.22f;
                ghostFrame[ghostI] = 1;
                ghostI = (ghostI + 1) % ghostAt.Length;
            }
            // the lane is the cut: if it caught the player they were hurt this instant or the last
            if (pl.invuln > 0.36f && curZone != null && curZone.Contains(pl.pos + new Vec2(0, -2f), 5f)) dashHit = true;
            if (dashGone >= dashLen - 0.01f || (bump != null && moved < step * 0.5f))
            {
                curZone = null;
                if (chainLeft > 0)
                {
                    chainLeft--;
                    WindDash(pl, 0.58f, 0.12f);
                    return;
                }
                if (dashHit)
                {
                    if (spr != null) spr.Play("dash_end", true);
                    Go("dashEnd", 0.35f);
                }
                else
                {
                    if (spr != null) spr.Play("overreach", true);
                    if (!taughtMiss)
                    {
                        taughtMiss = true;
                        map.bullets.Text(pos + new Vec2(0, -TextHeight), "MISSED: she is off balance!", Gold);
                    }
                    else Say("Off balance");
                    Go("overreach", riposte ? 1.0f : 1.2f);
                }
            }
        }

        // ---- the guard

        void BeginGuard()
        {
            CancelWindUp();
            pressure = 0f;
            turned = false;
            guardCd = phase == 2 ? 10f : 8.5f;
            if (spr != null) spr.Play("guard", true);
            g.Sfx("swing", 2.1f, -4f);
            if (!taughtGuard)
            {
                taughtGuard = true;
                map.bullets.Text(pos + new Vec2(0, -TextHeight), "SABRE UP: shots come straight back!", Gold);
            }
            else Say("Sabre up");
            Go("guard", 2.3f);
        }

        void Guard(float dt, Player pl, Vec2 dir, float dist)
        {
            stateT -= dt;
            Face(dir);
            if (spr != null && (spr.name != "parry" || spr.done)) spr.Play("guard");
            if (dist > 46f) Slide(dir * (34f * dt));      // she comes on behind the blade; up close she holds it, and can be struck
            // one of the player's own shots has come back and found them: she does not wait for a second, she follows it in
            if (turned && pl.invuln > 0.43f) stateT = Math.Min(stateT, 0.2f);
            if (stateT <= 0f)
            {
                if (dist < 250f)
                {
                    Say("Riposte!");
                    BeginDash(pl, 1, true);
                }
                else Go("stalk", 0.3f);
            }
        }

        // ---- the whistle

        void BeginWhistle()
        {
            CancelWindUp();
            whistleCd = 26f;
            spoke = false;
            if (spr != null) spr.Play("whistle", true);
            Go("whistle", 0.95f);
        }

        void Whistle(float dt)
        {
            stateT -= dt;
            if (!spoke && stateT <= 0.6f)
            {
                spoke = true;
                g.Sfx("roar", 2.6f, -7f);
                Say("To me!");
                int n = 0;
                for (int i = 0; i < tents.Count && Raiders() < MaxRaiders && n < 2; i++, n++)
                {
                    Vec2 at = tents[i] + new Vec2(g.Rnd.Range(-4f, 4f), 6f);
                    raiders.Add(Summon("raider", at));
                    map.bullets.SparkAt(at + new Vec2(0, -8f), Rgba.Hex("a89878"), 10);
                }
            }
            if (stateT <= 0f) Go("stalk", 0.4f);
        }

        // ---- the volley

        void BeginVolley(Player pl)
        {
            CancelWindUp();
            // holes in the line, where men are missing: three of them, two files wide, spread down the rank
            for (int i = 0; i < Rows; i++) hole[i] = false;
            // (never more than four files shoulder to shoulder: a walk of fifty pixels reaches a hole from anywhere)
            int a = g.Rnd.RangeInt(1, 2), b = g.Rnd.RangeInt(6, 7), c = g.Rnd.RangeInt(11, 12);
            foreach (int h in new[] { a, b, c })
            {
                hole[h] = true;
                hole[h + 1] = true;
            }
            rankRight = !rankRight;
            for (int i = 0; i < rank.Length; i++) rank[i].live = false;
            float warn = Muster(rankRight, false, 1.3f, 0);
            volleyT = 0f;
            secondAt = warn + 0.3f;
            volleyEnd = secondAt + Wait(0.95f) + 0.55f;
            secondCalled = false;
            Face(pl.pos - pos);
            if (spr != null) spr.Play("command_wind", true);
            Say("First rank! Present!");
            g.Sfx("roar", 1.9f, -6f);
            Go("command", volleyEnd);
        }

        /// Stand a rank up along one fence and mark what it will fire on.
        float Muster(bool right, bool intoHoles, float warn, int slot)
        {
            float real = Wait(warn);
            var box = ArenaBox;
            float rowH = box.h / Rows;
            float x = right ? box.Right - 7f : box.x + 7f;
            bool first = true;
            for (int i = 0; i < Rows; i++)
            {
                if (hole[i] != intoHoles) continue;
                float y = box.y + (i + 0.5f) * rowH;
                rank[slot + i] = new Rifle { pos = new Vec2(x, y + 6f), right = right, live = true, t = 0f, fireAt = warn };
                Vec2 from = new Vec2(right ? box.Right - 18f : box.x + 18f, y), to = new Vec2(right ? box.x - 4f : box.Right + 4f, y);
                var z = Lane(from, to, rowH, warn, 18f, Teal);
                // Lane() shortens the warning for the floor: keep the rank in step with it
                real = z.warn;
                rank[slot + i].fireAt = real;
                if (first)
                {
                    first = false;
                    z.onFire = _ =>
                    {
                        g.Sfx("shotgun", 0.72f, 1f);
                        g.Sfx("shot", 0.6f, -2f);
                        Shake(2.5f);
                    };
                }
            }
            return real;
        }

        void Command(float dt, Player pl)
        {
            volleyT += dt;
            stateT -= dt;
            Face(pl.pos - pos);
            float fire1 = secondAt - 0.3f, fire2 = volleyEnd - 0.55f;
            if (spr != null)
            {
                bool cut = (volleyT >= fire1 && volleyT < fire1 + 0.28f) || volleyT >= fire2;
                if (cut) spr.Play("command_fire");
                else if (spr.name != "command_wind" || spr.done) spr.Play("command");
            }
            if (!secondCalled && volleyT >= secondAt)
            {
                secondCalled = true;
                Muster(!rankRight, true, 0.95f, Rows);
                Say("Second rank!");
                g.Sfx("roar", 2.1f, -7f);
            }
            if (stateT <= 0f) Go("stalk", 0.35f);
        }

        void StepRank(float dt)
        {
            for (int i = 0; i < rank.Length; i++)
            {
                if (!rank[i].live) continue;
                rank[i].t += dt;
                if (rank[i].t > rank[i].fireAt + 0.9f) rank[i].live = false;
            }
        }

        // ---- smoke

        void BeginThrow(Vec2 at)
        {
            CancelWindUp();
            potTo = at;
            thrown = false;
            smokeCd = 11f;
            Face(at - pos);
            if (spr != null) spr.Play("throw", true);
            Go("throw", 0.5f);
        }

        void Throw(float dt, Player pl, Vec2 dir)
        {
            stateT -= dt;
            if (!thrown && stateT <= 0.3f)
            {
                thrown = true;
                potFlying = true;
                potFrom = pos + new Vec2(facing.x < 0f ? -6f : 6f, 0f);
                potT = 0f;
                g.Sfx("swing", 1.3f, -6f);
            }
            if (stateT <= 0f)
            {
                if (afterThrow == "reload") BeginReload();
                else Go("stalk", 0.5f);
                afterThrow = "";
            }
        }

        void StepSmoke(float dt)
        {
            if (potFlying)
            {
                potT += dt;
                if (potT >= 0.45f)
                {
                    potFlying = false;
                    if (clouds.Count >= MaxClouds) clouds.RemoveAt(0);
                    var cl = new Cloud { pos = potTo };
                    for (int j = 0; j < Puffs; j++)
                    {
                        float a = Mth.Tau * j / (Puffs - 1f) + g.Rnd.Range(-0.3f, 0.3f);
                        float rr = j == 0 ? 0f : g.Rnd.Range(20f, 32f);
                        cl.off[j] = new Vec2(MathF.Cos(a) * rr, MathF.Sin(a) * rr * 0.62f).Round();
                        cl.phase[j] = g.Rnd.Float() * Mth.Tau;
                    }
                    clouds.Add(cl);
                    g.Sfx("spit", 0.6f, -3f);
                    map.bullets.SparkAt(potTo, Rgba.Hex("c2beb6"), 14);
                }
            }
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                clouds[i].t += dt;
                if (clouds[i].t >= CloudLife) clouds.RemoveAt(i);
            }
        }

        Cloud NearestCloud(Vec2 p, float within)
        {
            Cloud best = null;
            float bd = within;
            foreach (var c in clouds)
            {
                if (c.t > CloudLife - 1.6f) continue;       // not one that is about to blow away
                float d = c.pos.DistanceTo(p);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        bool InSmoke(Vec2 p)
        {
            foreach (var c in clouds)
            {
                if (c.t < 0.35f || c.t > CloudLife - 0.9f) continue;
                Vec2 d = p - c.pos;
                if (d.x * d.x + d.y * d.y / (0.66f * 0.66f) < (CloudRadius - 10f) * (CloudRadius - 10f)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ being hit

        protected override float DamageMult(HitInfo info)
        {
            float m = Opening(info);
            // the break meter, as BossBase fills it, but hers to announce
            if (m > 0f && !info.dot)
            {
                brk += (info.hasBrk ? info.brk : 2f) * 0.9f;
                if (brk >= 100f)
                {
                    brk = 0f;
                    brokenNow = true;       // acted on in Tick
                }
            }
            return m;
        }

        float Opening(HitInfo info)
        {
            if (state == "guard")
            {
                if (info.melee)
                {
                    guardBroken = true;             // acted on in Tick, not here
                    return 1.5f;
                }
                if (info.bullet) return 0f;
                return 1f;
            }
            if (info.bullet) pressure += 1f;
            if (state == "reload" || state == "overreach") return 1.5f;
            return 1f;
        }

        protected override void OnStunned()
        {
            CancelWindUp();
            SetPresent(true);
            chainLeft = 0;
            burstLeft = 0;
            if (spr != null) spr.Play("stunned", true);
        }

        protected override void OnStunEnd()
        {
            base.OnStunEnd();
            if (spr != null) spr.Play("idle", true);
            guardCd = Math.Max(guardCd, 3f);
        }

        protected override void OnPhase(int p)
        {
            phaseEvent = p;
            if (p == 2) g.Toast("Captain Vane draws steel. While her sabre is up your shots come straight back: wait, or get close and strike.");
            else if (p == 3) g.Toast("Vane calls the muster. Stand where no rifle points, then move when the second rank is called. Smoke hides her, so count her shots.");
        }

        protected override void OnDying()
        {
            for (int i = 0; i < rank.Length; i++) rank[i].live = false;
            if (spr != null) spr.tint = Rgba.White;
            potFlying = false;
            foreach (var c in clouds) c.t = Math.Max(c.t, CloudLife - 1.2f);
            if (flag != null && !flag.removed) flag.want = 0.5f;
        }

        protected override void DyingTick(float dt)
        {
            StepSmoke(dt);
        }

        // ------------------------------------------------------------ drawing

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            bool fighting = active && !dying;

            if (fighting && state == "aim") DrawAimLine(r);

            // the rank at the fence
            for (int i = 0; i < rank.Length; i++)
            {
                if (!rank[i].live) continue;
                var rf = rank[i];
                float left = rf.fireAt - rf.t;
                int fr = left > rf.fireAt * 0.62f ? 0 : left > rf.fireAt * 0.3f ? 1 : left > 0f ? 2 : left > -0.14f ? 3 : 4;
                float a = Mth.Clamp(rf.t / 0.3f, 0f, 1f) * Mth.Clamp((rf.fireAt + 0.9f - rf.t) / 0.45f, 0f, 1f);
                r.layer = Layers.Sorted;
                r.key = rf.pos.y;
                r.Prop("captain_rifleman", rf.pos.x, rf.pos.y, fr, rf.right, new Rgba(1f, 1f, 1f, 0.92f * a));
                if (fr == 3) f.Light(rf.pos + new Vec2(rf.right ? -30f : 30f, -20f), Rgba.Hex("f4b14b"), 34f, 0.8f);
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;

            // the pot in the air
            if (potFlying)
            {
                float t = Mth.Clamp(potT / 0.45f, 0f, 1f);
                Vec2 at = potFrom.Lerp(potTo, t);
                float up = MathF.Sin(t * Mth.Pi) * 30f + 14f * (1f - t);
                r.key = at.y;
                r.Sprite(g.Art.Shadows, 0, 0, 12, 5, MathF.Round(at.x), MathF.Round(at.y), 6, 2);
                r.Prop("captain_pot", MathF.Round(at.x), MathF.Round(at.y - up), (int)(potT * 16f) % 2);
                r.key = pos.y;
            }
            // the pots that have landed
            foreach (var c in clouds)
            {
                r.key = c.pos.y;
                r.Prop("captain_pot", c.pos.x, c.pos.y, 2 + (int)(clock * 6f) % 2);
            }
            r.key = pos.y;

            if (!dying) DrawShadow(f, 9f);
            // where she was a moment ago, in a dash
            if (spr != null)
            {
                for (int i = 0; i < ghostAt.Length; i++)
                {
                    if (ghostT[i] <= 0f) continue;
                    var keep = spr.tint;
                    spr.tint = new Rgba(1f, 0.82f, 0.82f, 0.5f * ghostT[i] / 0.22f);
                    spr.Draw(r, ghostAt[i]);
                    spr.tint = keep;
                }
            }
            // she is small and is hit often: the full white flash the big keepers get would leave her a ghost
            if (spr != null && !dying)
            {
                if (spr.flash > 0f)
                {
                    hitT = 0.07f;
                    spr.flash = 0f;
                }
                spr.tint = hitT > 0f ? new Rgba(1.75f, 1.6f, 1.6f) : Rgba.White;
            }
            DrawSprite(f);
            if (flashT > 0f) f.Light(MuzzleScreen(), Rgba.Hex("f4b14b"), 46f, flashT * 9f);

            // the blade's reach while it is up
            if (fighting && state == "guard" && stunT <= 0f)
            {
                float fa = facing.Angle();
                for (int k = -5; k <= 5; k++)
                {
                    float a = fa + k * 0.2f + MathF.Sin(clock * 9f + k) * 0.04f;
                    float x = MathF.Round(p.x + MathF.Cos(a) * (ReflectRadius + 4f)), y = MathF.Round(p.y - 12f + MathF.Sin(a) * (ReflectRadius + 4f) * 0.8f);
                    bool hot = parryT > 0f || (int)(clock * 14f + k * 2) % 4 == 0;
                    r.Rect(x - 1f, y - 1f, 2, 2, hot ? Paper : Steel.WithA(0.9f));
                    if (hot) r.Rect(x - 2f, y, 4, 1, Paper.WithA(0.6f));
                }
                if (parryT > 0f) f.Light(p + new Vec2(0, -14f) + facing * 12f, Steel, 30f, parryT * 7f);
            }

            DrawStun(f);

            // six chambers over her hat (not when the smoke has her)
            if (fighting && !InSmoke(pos))
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                float x0 = p.x - 9f, y = p.y - 45f;
                r.Rect(x0 - 1f, y - 1f, Chambers * 3f + 1f, 6f, Ink.WithA(0.78f));
                bool loading = state == "reload";
                for (int i = 0; i < Chambers; i++)
                {
                    bool full = i < ammo;
                    var col = full ? Brass : Spent;
                    if (!full && emptyT > 0f && (int)(clock * 16f) % 2 == 0) col = accent;
                    if (loading && i == ammo && (int)(clock * 10f) % 2 == 0) col = Gold;
                    r.Rect(x0 + i * 3f, y, 2f, 4f, col);
                    if (full) r.Rect(x0 + i * 3f, y, 1f, 1f, Paper);
                }
            }

            // smoke, over everything that stands in it
            if (clouds.Count > 0)
            {
                r.layer = Layers.Fx;
                foreach (var c in clouds)
                {
                    float fade = Mth.Clamp((CloudLife - c.t) / 1.2f, 0f, 1f);
                    for (int j = 0; j < Puffs; j++)
                    {
                        float born = 0.05f * j;
                        if (c.t < born) continue;
                        float grow = Mth.Clamp((c.t - born) / 0.35f, 0f, 1f);
                        Vec2 at = c.pos + c.off[j] * grow + new Vec2(MathF.Sin(clock * 0.8f + c.phase[j]) * 3f, MathF.Cos(clock * 0.6f + c.phase[j] * 2f) * 2f - c.t * 0.9f);
                        r.key = at.y;
                        r.Prop("captain_smoke", MathF.Round(at.x), MathF.Round(at.y + 6f), j % 4, j % 2 == 1, new Rgba(1f, 1f, 1f, fade * (0.55f + 0.4f * grow)));
                    }
                }
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        /// The line of the shot: dotted while it follows, solid and bright once the hammer is back.
        void DrawAimLine(RenderList r)
        {
            Vec2 a = MuzzleScreen();
            // as far as the fence
            var box = ArenaBox.Grow(10f);
            float len = 460f;
            Vec2 g0 = MuzzleGround();
            if (aimDir.x > 0.001f) len = Math.Min(len, (box.Right - g0.x) / aimDir.x);
            else if (aimDir.x < -0.001f) len = Math.Min(len, (box.x - g0.x) / aimDir.x);
            if (aimDir.y > 0.001f) len = Math.Min(len, (box.Bottom - g0.y) / aimDir.y);
            else if (aimDir.y < -0.001f) len = Math.Min(len, (box.y - g0.y) / aimDir.y);
            len = Math.Max(len, 20f);
            r.layer = Layers.Decal;
            r.key = 2;
            if (!locked)
            {
                var col = accent.Lightened(0.25f).WithA(0.6f);
                float off = Mth.Fmod(clock * 40f, 9f);
                for (float d = off; d < len; d += 9f)
                    r.Line(a + aimDir * d, a + aimDir * Math.Min(len, d + 4f), 1f, col);
            }
            else
            {
                bool on = (int)(clock * 20f) % 2 == 0;
                r.Line(a, a + aimDir * len, 3f, accent.WithA(on ? 0.34f : 0.2f));
                r.Line(a, a + aimDir * len, 1f, on ? Paper : accent.Lightened(0.4f));
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }

    /// The muster's flag on its pole. It flies at half mast until she calls
    /// the muster, goes to the top for it, and comes back down when she falls.
    /// It stays after her.
    public sealed class CaptainFlag : Entity
    {
        public float hoist = 0.5f, want = 0.5f;
        float clock;

        public CaptainFlag()
        {
            steps = true;
        }

        public override float DrawExtent => 120f;

        public override void Start()
        {
            body = Collider.Circle(pos.x, pos.y - 2f, 3f, Collider.World, this);
            body.layer = Collider.Low;
            map.physics.AddStatic(body);
        }

        public override void Step(float dt)
        {
            clock += dt;
            float d = want - hoist;
            float step = 0.55f * dt;
            hoist += Mth.Clamp(d, -step, step);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            r.Prop("captain_flagpole", p.x, p.y);
            float top = p.y - 82f, low = p.y - 30f;
            r.Prop("captain_flag", p.x + 2f, MathF.Round(Mth.Lerp(low, top, hoist)), (int)(clock * 6f) % 4);
        }
    }

    /// The lower half of the chalk ring: the same quarter as the upper half,
    /// turned over. Drawn flat on the ground.
    public sealed class CaptainRing : Entity
    {
        public override float DrawExtent => 90f;

        public override void Draw(Frame f)
        {
            var r = f.world;
            var art = g.Art.Prop("captain_chalk_ring");
            Vec2 p = pos.Round();
            r.layer = Layers.Decal;
            r.key = 0;
            for (int i = 0; i < 2; i++)
                r.Add(new Quad
                {
                    sheet = g.Art.Props, sx = art.x, sy = art.y, sw = art.w, sh = art.h, x = i == 0 ? p.x - art.w : p.x, y = p.y, w = art.w, h = art.h,
                    flipX = i == 1, flipY = true, tint = Rgba.White,
                });
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }
}
