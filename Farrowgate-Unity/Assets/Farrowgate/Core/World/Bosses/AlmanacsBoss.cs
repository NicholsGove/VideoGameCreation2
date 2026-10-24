// The Twin Almanacs, Dusk and Dawn Never Agree (floor 18, the Almanac Hall).
//
// Two readers float round an orrery dial in a round hall whose floor is
// painted half day and half night. DAWN (a sun-disc head, a wide cream robe,
// her book held open) and DUSK (a crescent head, a narrow indigo robe that
// runs out into a tail, her book held shut) share one health bar.
//
// The idea: only one of them is real at a time.
//   * The hall is either in DAY or in NIGHT. The one whose hour it is stands
//     upright with her book open, gives off light, attacks, and cannot be
//     hurt: shots strike her and do nothing. The other is out of her hour:
//     book shut, head bowed, dimmed. She is the one to shoot.
//   * The hour turns by itself every twelve seconds (the twelve sockets
//     round the dial fill one a second). A shot or a blow on the dial turns
//     it at once; then it has to settle for a few seconds before it turns
//     again.
//   * Each hour builds to one big reading. Dawn calls NOON: light grows out
//     of the dial and burns the whole ring (get out past the painted track).
//     Dusk calls MIDNIGHT: the dark closes in from the walls (get inside the
//     track). Turn the dial while either is being read and it fizzles:
//     CONTRADICTED, the reader is stunned for three seconds, and since the
//     turn has also put her out of her hour, she is open to double damage.
//
// Phase 1 "Disagreement": Dawn throws turning beams out of the dial (three
//          spokes that step round) and flares (a marked circle that bursts
//          into splinters). Dusk throws crescents that curve (their paths
//          are shown on the floor) and opens wells that pull.
// Phase 2 "Argument" (60%): the one in her hour attacks twice as often and
//          also throws pages (slow homing leaves); the one out of it throws
//          pages too.
// Phase 3 "Eclipse" (30%): the hall goes dark and both are real at once,
//          both attack in turn, they circle closer and faster, and every
//          hour (eight seconds now) the floor burns one half: day light
//          floods the day half, night floods the night half, from the wall
//          to the brass line. Striking the dial while a half is being called
//          contradicts the caller.
//
// Everything the fight makes is bounded: at most two wells, forty shots of
// its own, a fixed number of marker bands per reading.
//
// Framework notes: the twins are BossParts, drawn by this class (so their
// death can still be shown after the parts are swept away). The boss's own
// position follows the twin that can be hurt (the nearest one in the
// eclipse), so that anything aiming "at the boss" aims at something real.
// The large readings are drawn here and marked for the ground-avoidance of
// players and bots with "marker" zones that never go off; the real strike
// is one zone made at the moment it lands.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class AlmanacsBoss : BossBase
    {
        public const int Dawn = 0, Dusk = 1;

        // ---- numbers (damage for floor 1, see Dmg)
        const float OrbitR = 110f, EclipseR = 76f;
        const float NoonR = 116f, MidnightR = 104f;
        const float BeamDmg = 16f, FlareDmg = 16f, SplinterDmg = 8f, BigDmg = 28f, HalfDmg = 26f;
        const float CrescentDmg = 10f, PageDmg = 7f, WellDps = 12f, WellBurst = 14f;
        const float StunSeconds = 3f;
        const int MaxShots = 40, MaxWells = 2;

        static readonly Rgba Gold = Rgba.Hex("f6d77a"), Sun = Rgba.Hex("f4b14b"), Silver = Rgba.Hex("c9d2ee"), Indigo = Rgba.Hex("6d5fc8"),
            Teal = Rgba.Hex("4fc7b4"), Ash = Rgba.Hex("b7a693"), Ink = Rgba.Hex("241a28"), Paper = Rgba.Hex("fbf9f2");

        readonly AlmanacTwin[] twins = new AlmanacTwin[2];
        Obstacle dial;
        Vec2 C;                                   // the middle of the hall: the dial
        bool built;

        // ---- the hour
        bool day = true;
        float hourT, hourLen = 12f;
        float dialCd;                             // the dial is still settling
        bool dialStruck;                          // set from inside a hit; handled on the next tick
        float dialNoteT, offNoteT;
        float dialAnim;                           // 0..4: the sun and moon swinging round
        int dialFrom;
        bool eclipse;
        int bigOwner = -1;                        // whose big reading is being read
        bool bigDoneThisHour;
        int turns;

        // ---- the orbit
        float orbitAng = Mth.Pi;                  // Dawn's angle round the dial; Dusk is opposite
        float orbitR = OrbitR, orbitDir = 1f, orbitSpeed = 0.16f, orbitSlow = 1f;

        // ---- the readings (one at a time)
        string bigKind = "";                      // noon, midnight, half
        float bigT, bigLen, bigHold;
        int bigSide;                              // half: -1 the day half, +1 the night half
        readonly List<Zone> markers = new List<Zone>();
        float bigFlashT;
        string flashKind = "";
        int flashSide;

        // ---- things of its own
        readonly List<AlmanacShot> shots = new List<AlmanacShot>();
        sealed class Well { public Vec2 pos; public float t, life; public Zone core; public bool burst; }
        readonly List<Well> wells = new List<Well>();
        readonly Vec2[] pathDots = new Vec2[60];
        int pathCount;
        float pathT;
        float weatherK, eclipseK;
        int eclipseToken;                         // which twin acts next in the eclipse
        bool told1;
        int bigHints;                             // how often the dial has been pointed out during a reading
        Vec2 meet;                                // where they meet when they fall
        float dyingT;

        public AlmanacsBoss()
        {
            bodyY = 8f;
            bodyR = 12f;
        }

        protected override float TextHeight => 84f;
        public override float DrawExtent => 900f;
        protected override string BrokenText => "BROKEN: both books fall shut!";
        // what a hit does while the whole boss is staggered (the break meter)
        protected override float StunMult => 2f;
        float hitMult = 1f;                       // set by a twin just before it passes a hit on
        protected override float DamageMult(HitInfo info) => hitMult;

        public bool Day => day;
        public bool Eclipse => eclipse;
        public AlmanacTwin TwinOf(int k) => twins[k];
        int Bright => day ? Dawn : Dusk;

        // ------------------------------------------------------------ the hall

        protected override void OnStart()
        {
            C = ArenaCenter;
            meet = C + new Vec2(0, 44);
            Teleport(C + new Vec2(-OrbitR, 0));
            // the boss's own body stands in for whichever reader can be hurt (see Aim)
            spr = null;                           // each reader has her own sheet (see AlmanacTwin)
        }

        /// A round hall: a painted floor, day to the west and night to the
        /// east with a brass line between, the track they keep to and the
        /// dial in the middle. Shelves along the north wall, a window that
        /// is morning on one side and night on the other, and the corners
        /// filled with books, a lectern, a globe and candles.
        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            C = box.Center;
            meet = C + new Vec2(0, 44);
            int midX = map.TileOf(C).x;           // the first night column
            if (g.Art.tiles.ContainsKey("almanacs_day_00"))
            {
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        Vec2 tc = map.TileCenter(x, y);
                        float ex = (tc.x - C.x) / 296f, ey = (tc.y - C.y) / 186f;
                        int q = (x & 1) + 2 * (y & 1);
                        int v = Mth.CellHash(x, y, 18) % 7 == 0 ? 1 : 0;
                        string t;
                        bool edge = x == a.x0 || x == a.x1 || y == a.y0 || y == a.y1;
                        if (edge || ex * ex * ex * ex + ey * ey * ey * ey > 0.75f) t = "almanacs_dark_" + q;   // a hall with rounded corners
                        else if (x == midX - 1) t = "almanacs_mer_d" + (y & 1);
                        else if (x == midX) t = "almanacs_mer_n" + (y & 1);
                        else t = (x < midX ? "almanacs_day_" : "almanacs_night_") + q + v;
                        map.SetOver(x, y, t);
                    }
            }
            // the painted floor
            map.AddDecor("almanacs_ring_dn", C, false, true);
            map.AddDecor("almanacs_ring_ds", C, false, true);
            map.AddDecor("almanacs_ring_nn", C, false, true);
            map.AddDecor("almanacs_ring_ns", C, false, true);
            map.AddDecor("almanacs_sun", C + new Vec2(-214, 2), false, true);
            map.AddDecor("almanacs_moon", C + new Vec2(214, 2), false, true);
            map.AddDecor("almanacs_dais", C, false, true);

            // the north wall: shelves, and the window in the middle
            float wallY = box.y + 6f;
            for (int k = 0; k < 5; k++)
            {
                map.AddDecor("almanacs_shelf_" + "abcab"[k], new Vec2(box.x + 22 + k * 48, wallY), k == 3);
                map.AddDecor("almanacs_shelf_" + "bacba"[k], new Vec2(box.Right - 22 - k * 48, wallY), k == 1);
            }
            map.AddDecor("almanacs_window", new Vec2(C.x, wallY - 2));
            map.physics.AddStatic(Collider.Rect(C.x, wallY - 6f, box.w + 40f, 24f, Collider.World, null));

            // the corners are not painted: furniture stands in them
            Furnish("almanacs_globe", new Vec2(box.x + 16, box.y + 30), 18f, 8f, false);
            Furnish("almanacs_lectern", new Vec2(box.Right - 18, box.y + 32), 14f, 7f, true);
            Furnish("almanacs_books_b", new Vec2(box.x + 18, box.Bottom - 10), 26f, 8f, false);
            Furnish("almanacs_books_a", new Vec2(box.Right - 18, box.Bottom - 10), 24f, 8f, true);
            foreach (var at in new[] { new Vec2(box.x + 8, C.y - 70), new Vec2(box.x + 8, C.y + 70), new Vec2(box.Right - 8, C.y - 70), new Vec2(box.Right - 8, C.y + 70) })
            {
                var cnd = new Obstacle("almanacs_candle")
                {
                    r = 4f, footY = -2f, animFps = 5f + (at.y > C.y ? 1f : 0f), chip = Gold, pos = at.Round(),
                    light = new Rgba(0.96f, 0.72f, 0.36f, 0.5f), lightRadius = 46f, lightY = -36f,
                };
                map.AddNow(cnd);
            }
            // pages that have come loose
            for (int i = 0; i < 12; i++)
            {
                Vec2 p = new Vec2(box.x + 40 + Mth.CellHash(i, 181) / 65535f * (box.w - 80), box.y + 40 + Mth.CellHash(i, 183) / 65535f * (box.h - 70));
                if (p.DistanceTo(C) < 40f) continue;
                map.AddDecor(i % 2 == 0 ? "almanacs_leaf_a" : "almanacs_leaf_b", p, Mth.CellHash(i, 187) % 2 == 0, true);
            }

            // the dial: strike it and the hour turns
            dial = new Obstacle("almanacs_dial")
            {
                r = 10f, footY = -4f, chip = Gold, pos = C.Round(),
                light = new Rgba(0.98f, 0.82f, 0.45f, 0.45f), lightRadius = 50f, lightY = -30f,
            };
            dial.onHit = (o, amount, info) =>
            {
                if (!active || dying) return false;
                if (info.dot) return false;
                dialStruck = true;                // the turn itself happens on the next tick
                return true;
            };
            map.AddNow(dial);

            // the two readers
            for (int k = 0; k < 2; k++)
            {
                var tw = new AlmanacTwin(this, k) { radius = 11f, height = 8f };
                tw.pos = OrbitPos(k);
                map.AddNow(tw);
                twins[k] = tw;
            }
            pos = twins[Dusk].pos;
            built = true;
        }

        void Furnish(string prop, Vec2 at, float w, float h, bool flip)
        {
            var o = new Obstacle(prop) { w = w, h = h, footY = -3f, flip = flip, chip = Rgba.Hex("a67a4a"), pos = at.Round() };
            map.AddNow(o);
        }

        Vec2 OrbitPos(int k)
        {
            float ang = orbitAng + (k == Dusk ? Mth.Pi : 0f);
            return C + new Vec2(MathF.Cos(ang), MathF.Sin(ang)) * orbitR;
        }

        public override void Activate()
        {
            base.Activate();
            g.Sfx("roar", 1.3f, -4f);
            g.Sfx("roar", 0.7f, -6f);
            day = true;
            hourT = -1.8f;                        // they look up first
            hourLen = 12f;
            dialCd = 2.5f;
            foreach (var tw in twins)
            {
                tw.Play("wake", true);
                tw.rest = 2.0f;
                tw.pageCd = 4f + tw.kind * 2f;
            }
            Go("intro", 1.8f);
        }

        /// The view leans toward the dial and the reader that can be hurt, so
        /// the two of them stay on the screen in a hall taller than the view.
        public override Vec2 CameraLean(Player pl)
        {
            Vec2 focus = aimTwin != null && !dying ? (C + aimTwin.pos + new Vec2(0, -40)) * 0.5f : C;
            Vec2 d = (focus - pl.pos) * 0.3f;
            float len = d.Length();
            return len > 52f ? d * (52f / len) : d;
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            if (!built) return;
            var pl = map.player;
            dialNoteT = Math.Max(0f, dialNoteT - dt);
            offNoteT = Math.Max(0f, offNoteT - dt);
            bigFlashT = Math.Max(0f, bigFlashT - dt);
            foreach (var tw in twins)
            {
                tw.hitT = Math.Max(0f, tw.hitT - dt);
                tw.flash = Math.Max(0f, tw.flash - dt);
                if (tw.spr != null) tw.spr.Step(dt);
            }

            // the dial
            if (dialAnim > 0f)
            {
                dialAnim = Math.Max(0f, dialAnim - dt * 9f);
                int to = dialFrom + 4;
                dial.frame = (to - (int)MathF.Ceiling(dialAnim)) % 8;
            }
            else dial.frame = day ? 0 : 4;
            dialCd = Math.Max(0f, dialCd - dt);
            if (dialStruck)
            {
                dialStruck = false;
                StrikeDial();
            }

            // a twin contradicted is out for a while (the other is not)
            foreach (var tw in twins)
                if (tw.stunT > 0f)
                {
                    tw.stunT -= dt;
                    if (tw.stunT <= 0f)
                    {
                        tw.rest = 0.8f;
                        tw.act = "wait";
                    }
                }
            breakable = twins[0].stunT <= 0f && twins[1].stunT <= 0f;

            // the hour runs while the hall is awake (not while the whole boss is staggered)
            if (state != "intro" && stunT <= 0f)
            {
                hourT += dt;
                if (hourT >= hourLen && bigKind == "") TurnHour(false);
            }

            // while the whole boss is staggered (BROKEN), keep the readings from landing
            if (stunT > 0f && bigKind != "") CancelBig();
            StepOrbit(dt);
            StepBig(dt, pl);
            StepWells(dt, pl);
            StepShots();
            Aim(pl);
            Animate();
            Weather(dt);
        }

        void Weather(float dt)
        {
            weatherK = Mth.Lerp(weatherK, day ? 0f : 1f, Math.Min(1f, 2.2f * dt));
            eclipseK = Mth.Lerp(eclipseK, eclipse ? 1f : 0f, Math.Min(1f, 1.2f * dt));
        }

        void StepOrbit(float dt)
        {
            float want = eclipse ? EclipseR : OrbitR;
            orbitR = Mth.Lerp(orbitR, want, Math.Min(1f, 1.2f * dt));
            float sp = orbitSpeed * orbitDir * orbitSlow;
            if (state == "intro" || !active) sp = 0f;
            orbitAng += sp * dt;
            foreach (var tw in twins)
            {
                // a small sway on top of the orbit, so they never look pinned to it
                float sway = MathF.Sin(clock * 1.3f + tw.kind * 2.1f) * 3f;
                Vec2 at = OrbitPos(tw.kind) + new Vec2(0, sway * 0.4f);
                tw.MoveTo(at);
            }
        }

        /// The boss "is" the reader that can be hurt (the nearer one in the eclipse).
        void Aim(Player pl)
        {
            if (dying) return;
            AlmanacTwin best = twins[1 - Bright];
            if (eclipse && pl != null)
                best = twins[0].pos.DistanceSqTo(pl.pos) < twins[1].pos.DistanceSqTo(pl.pos) ? twins[0] : twins[1];
            aimTwin = best;
            pos = best.pos;
            body.x = pos.x;
            body.y = pos.y - bodyY;
            // the one the boss stands in for has no body of her own just now; the other glances shots off
            foreach (var tw in twins)
            {
                bool standIn = tw == best;
                if (tw.body != null) tw.body.enabled = !standIn;
                tw.hittable = !standIn && Real(tw);
            }
        }

        AlmanacTwin aimTwin;
        bool routing;

        /// A hit on the boss's own body is a hit on the reader it stands in for.
        public override void TakeDamage(float amount, HitInfo info)
        {
            if (routing || aimTwin == null)
            {
                base.TakeDamage(amount, info);
                return;
            }
            TwinHit(aimTwin, amount, info);
        }

        // ------------------------------------------------------------ the dial and the hour

        void StrikeDial()
        {
            if (!active || dying) return;
            if (state == "intro") return;
            if (dialCd > 0f)
            {
                if (dialNoteT <= 0f)
                {
                    dialNoteT = 1.2f;
                    map.bullets.Text(C + new Vec2(0, -62), "the dial is still turning", Ash);
                    g.Sfx("jam", 1.3f, -10f);
                }
                return;
            }
            map.bullets.SparkAt(C + new Vec2(0, -30), Gold, 14);
            g.Sfx("swing", 0.7f, -2f);
            TurnHour(true);
        }

        /// Day becomes night or night day: by itself at the end of the hour,
        /// or at once when the dial is struck.
        void TurnHour(bool struck)
        {
            bool contradicted = struck && bigKind != "" && bigT < bigLen;
            int caller = bigOwner;
            if (bigKind != "") CancelBig();
            day = !day;
            turns++;
            hourT = 0f;
            bigDoneThisHour = false;
            dialFrom = day ? 4 : 0;
            dialAnim = 4f;
            dialCd = phase >= 2 ? 4.5f : 4f;
            orbitDir = -orbitDir;                 // the other one turns the other way
            g.Sfx("gate", day ? 1.25f : 0.8f, -4f);
            map.bullets.Text(C + new Vec2(0, -70), day ? "DAY BREAKS" : "NIGHT FALLS", day ? Gold : Silver);
            if (struck && !contradicted && !told1)
            {
                told1 = true;
                map.bullets.Text(C + new Vec2(0, -58), "you turned the dial", Paper);
            }
            foreach (var tw in twins)
            {
                bool brightNow = eclipse || tw.kind == Bright;
                if (tw.act != "wait") EndAct(tw, false);
                tw.Play(brightNow ? "turn_on" : "turn_off", true);
                tw.turnT = 0.3f;
                tw.rest = brightNow ? (eclipse ? 0.9f : 1.2f) : 1.2f;
            }
            if (contradicted && caller >= 0)
            {
                var tw = twins[caller];
                tw.stunT = StunSeconds;
                tw.act = "stunned";
                tw.Play("stun", true);
                map.bullets.Text(tw.pos + new Vec2(0, -88), "CONTRADICTED", Rgba.Hex("f7d16d"));
                map.bullets.Text(tw.pos + new Vec2(0, -78), "hit her now!", Paper);
                g.Sfx("break", 0.9f);
                g.Sfx("roar", caller == Dawn ? 1.5f : 0.75f, -5f);
                map.bullets.SparkAt(tw.pos + new Vec2(0, -40), caller == Dawn ? Gold : Silver, 30);
                Shake(4f);
                if (eclipse) twins[1 - caller].rest = 2.4f;     // the other gathers herself before her own half
            }
        }

        // ------------------------------------------------------------ the fight

        protected override void Fight(float dt, Player pl)
        {
            if (state == "intro")
            {
                stateT -= dt;
                if (stateT <= 0f)
                {
                    Go("fight");
                    hourT = 0f;
                    twins[Dawn].Play("turn_on", true);
                    twins[Dawn].turnT = 0.3f;
                    twins[Dusk].Play("turn_off", true);
                    twins[Dusk].turnT = 0.3f;
                    map.bullets.Text(C + new Vec2(0, -70), "DAY", Gold);
                    g.Toast("It is Dawn's hour: shoot Dusk, whose book is shut. Strike the dial to turn the hour.");
                }
                return;
            }
            foreach (var tw in twins)
            {
                if (tw.stunT > 0f) continue;
                Brain(tw, dt, pl);
            }
        }

        bool Real(AlmanacTwin tw) => eclipse || tw.kind != Bright;
        bool InHour(AlmanacTwin tw) => eclipse || tw.kind == Bright;

        void Brain(AlmanacTwin tw, float dt, Player pl)
        {
            tw.t += dt;
            tw.turnT = Math.Max(0f, tw.turnT - dt);
            if (tw.act == "wait")
            {
                tw.rest -= dt;
                if (tw.rest > 0f) return;
                Choose(tw, pl);
                return;
            }
            switch (tw.act)
            {
                case "beams": Beams(tw, pl); break;
                case "flare": Flare(tw, pl); break;
                case "crescents": Crescents(tw, pl); break;
                case "well": WellAct(tw, pl); break;
                case "pages": Pages(tw, pl); break;
                case "big": BigAct(tw, pl); break;
                case "loose":
                    if (tw.t >= 0.3f) EndAct(tw, true);
                    break;
                default:
                    EndAct(tw, true);
                    break;
            }
        }

        void Begin(AlmanacTwin tw, string act, string anim)
        {
            tw.act = act;
            tw.t = 0f;
            tw.n = 0;
            if (anim != "") tw.Play(anim, true);
        }

        void EndAct(AlmanacTwin tw, bool rest)
        {
            if (tw.act == "big" && bigKind != "" && bigOwner == tw.kind) CancelBig();
            tw.act = "wait";
            tw.t = 0f;
            if (rest)
            {
                float r = phase >= 2 ? 0.55f : 1.0f;
                if (eclipse) r = 0.6f;
                tw.rest = Math.Max(tw.rest, r);
            }
            if (tw.kind == Dusk) pathCount = 0;
        }

        void Choose(AlmanacTwin tw, Player pl)
        {
            if (pl == null || pl.dead) return;
            if (eclipse)
            {
                // the hour's owner calls her half first
                if (tw.kind == Bright && !bigDoneThisHour && bigKind == "" && hourT < hourLen - 3.2f)
                {
                    StartBig(tw, "half");
                    return;
                }
                if (bigKind != "" && bigOwner == tw.kind) return;
                // otherwise they take turns
                if (eclipseToken != tw.kind && twins[eclipseToken].stunT <= 0f && twins[eclipseToken].act != "wait") return;
                if (eclipseToken != tw.kind && twins[eclipseToken].stunT <= 0f && twins[eclipseToken].rest < 0.3f) return;
                eclipseToken = 1 - tw.kind;
                Small(tw, pl, true);
                return;
            }
            if (!InHour(tw))
            {
                // out of her hour: nothing in the first phase; pages after that
                if (phase >= 2)
                {
                    tw.pageCd -= 0f;
                    if (tw.pageCd <= 0f && ShotRoom(3))
                    {
                        tw.pageCd = 5.5f;
                        Begin(tw, "pages", "page");
                        return;
                    }
                }
                tw.rest = 0.25f;
                return;
            }
            float left = hourLen - hourT;
            float bigAt = phase >= 2 ? 4.5f : 5.5f;
            if (!bigDoneThisHour && hourT >= bigAt && left > 3.6f)
            {
                StartBig(tw, tw.kind == Dawn ? "noon" : "midnight");
                return;
            }
            if (left < 2.6f)
            {
                tw.rest = 0.25f;
                return;
            }
            Small(tw, pl, false);
        }

        void Small(AlmanacTwin tw, Player pl, bool eclipseTurn)
        {
            tw.cycle++;
            bool pagesToo = phase >= 2 && !eclipseTurn;
            int pick = pagesToo ? tw.cycle % 3 : tw.cycle % 2;
            if (pick == 2 && ShotRoom(3))
            {
                Begin(tw, "pages", "page");
                return;
            }
            if (tw.kind == Dawn)
            {
                if (pick == 0) Begin(tw, "beams", "cast");
                else Begin(tw, "flare", "call");
            }
            else
            {
                if (pick == 0 || wells.Count >= MaxWells) Begin(tw, "crescents", "cast");
                else Begin(tw, "well", "call");
            }
        }

        // ---- Dawn: turning beams out of the dial
        float beamAng;
        int beamSpokes;

        void Beams(AlmanacTwin tw, Player pl)
        {
            int steps = eclipse ? 2 : phase >= 2 ? 4 : 3;
            float first = 0.55f, gap = phase >= 2 ? 0.45f : 0.55f;
            if (tw.n == 0 && tw.t >= Wait(first))
            {
                beamSpokes = eclipse ? 2 : phase >= 2 ? 4 : 3;
                beamAng = (pl.pos - C).Angle();
                tw.n = 1;
                tw.t = 0f;
                SpokeSet(0.95f);
                g.Sfx("shot", 1.6f, -8f);
            }
            else if (tw.n >= 1 && tw.n < steps && tw.t >= Wait(gap))
            {
                beamAng += orbitDir * Mth.DegToRad(beamSpokes >= 4 ? 22f : 30f);
                tw.n++;
                tw.t = 0f;
                SpokeSet(0.7f);
            }
            else if (tw.n >= steps && tw.t >= Wait(0.8f))
            {
                tw.Play("loose", true);
                tw.act = "loose";
                tw.t = 0f;
            }
        }

        void SpokeSet(float warn)
        {
            float step = Mth.Tau / beamSpokes;
            for (int i = 0; i < beamSpokes; i++)
            {
                Vec2 d = Vec2.FromAngle(beamAng + step * i);
                var z = Lane(C + d * 20f, C + d * 360f, 18f, warn, BeamDmg, Sun);
                z.onFire = _ => g.Sfx("shot", 1.9f, -12f);
            }
        }

        // ---- Dawn: a flare where the player stands, bursting into splinters
        // (the way each splinter will fly is ticked on the rim while it warns)
        struct FlareMark { public Zone z; public float off; }
        readonly List<FlareMark> flares = new List<FlareMark>();
        const int Splinters = 8;

        void Flare(AlmanacTwin tw, Player pl)
        {
            int n = eclipse ? 2 : 3;
            float gap = phase >= 2 ? 0.45f : 0.6f;
            if (tw.n < n && tw.t >= Wait(tw.n == 0 ? 0.5f : gap))
            {
                Vec2 at = ClampToArena(pl.pos, 30f);
                var z = Blast(at, 30f, 0.9f, FlareDmg, Sun);
                float off = g.Rnd.Float() * Mth.Tau;
                z.onFire = zz =>
                {
                    g.Sfx("break", 1.6f, -8f);
                    map.bullets.SparkAt(zz.pos, Gold, 10);
                    for (int i = 0; i < Splinters; i++)
                    {
                        Vec2 d = Vec2.FromAngle(off + Mth.Tau * i / Splinters);
                        Fire(AlmanacShot.Ray, zz.pos + d * 8f, d * 120f, SplinterDmg, 1.45f, 0f, 0f, 3f);
                    }
                };
                flares.RemoveAll(fm => fm.z.done || fm.z.fired);
                if (flares.Count < 8) flares.Add(new FlareMark { z = z, off = off });
                tw.n++;
                tw.t = 0f;
                g.Sfx("shot", 1.3f, -9f);
            }
            else if (tw.n >= n && tw.t >= Wait(0.9f))
            {
                tw.Play("loose", true);
                tw.act = "loose";
                tw.t = 0f;
            }
        }

        // ---- Dusk: crescents that curve, their paths shown on the floor first
        void Crescents(AlmanacTwin tw, Player pl)
        {
            int volleys = eclipse ? 1 : 2;
            int n = 5;
            float turn = (tw.n % 2 == 0 ? 1f : -1f) * 0.55f;
            if (tw.t < 0.05f && tw.n < volleys) PlanCrescents(tw, pl, n, turn);
            if (tw.n < volleys && tw.t >= Wait(tw.n == 0 ? 0.75f : 0.6f))
            {
                Vec2 from = tw.pos + new Vec2(0, -2);
                Vec2 aim = CrescentAim(from, pl, turn);
                for (int i = 0; i < n; i++)
                {
                    float tt = (float)i / (n - 1) - 0.5f;
                    Vec2 d = aim.Rotated(tt * Mth.DegToRad(56f));
                    Fire(AlmanacShot.Crescent, from + d * 10f, d * CrescentSpeed, CrescentDmg, 3.6f, turn, 0f, 4f);
                }
                g.Sfx("swing", 1.4f, -4f);
                g.Sfx("shot", 0.7f, -10f);
                tw.n++;
                tw.t = 0f;
                tw.Play("cast", true);
                pathCount = 0;
            }
            else if (tw.n >= volleys && tw.t >= Wait(0.4f))
            {
                tw.Play("loose", true);
                tw.act = "loose";
                tw.t = 0f;
                pathCount = 0;
            }
        }

        const float CrescentSpeed = 92f;

        /// Thrown off to one side so that the curve brings the middle one round onto where the player stands.
        Vec2 CrescentAim(Vec2 from, Player pl, float turn)
        {
            Vec2 to = pl.pos - from;
            float time = Math.Min(3f, to.Length() / CrescentSpeed);
            return to.Normalized().Rotated(-turn * time * 0.5f);
        }

        /// Where the next volley will fly, dotted on the floor while she winds up.
        void PlanCrescents(AlmanacTwin tw, Player pl, int n, float turn)
        {
            pathCount = 0;
            pathT = 0f;
            Vec2 from = tw.pos + new Vec2(0, -2);
            Vec2 aim = CrescentAim(from, pl, turn);
            for (int i = 0; i < n && pathCount < pathDots.Length; i++)
            {
                float tt = (float)i / (n - 1) - 0.5f;
                Vec2 d = aim.Rotated(tt * Mth.DegToRad(56f));
                Vec2 p = from + d * 10f;
                Vec2 v = d * CrescentSpeed;
                for (int s = 0; s < 22 && pathCount < pathDots.Length; s++)
                {
                    for (int k = 0; k < 6; k++)
                    {
                        v = v.Rotated(turn * (1f / 60f));
                        p += v * (1f / 60f);
                    }
                    if (s % 2 == 1 && s > 2) pathDots[pathCount++] = p;
                }
            }
        }

        // ---- Dusk: a well that pulls, then gives way
        void WellAct(AlmanacTwin tw, Player pl)
        {
            if (tw.n == 0 && tw.t >= Wait(0.6f))
            {
                tw.n = 1;
                if (wells.Count < MaxWells)
                {
                    Vec2 at = ClampToArena(pl.pos + (pl.pos - tw.pos).Normalized() * 12f, 40f);
                    var w = new Well { pos = at, life = 3.4f };
                    w.core = Pool(at, 15f, w.life, WellDps, Indigo, 0.7f, 0.5f);
                    wells.Add(w);
                    g.Sfx("spit", 0.5f, -3f);
                }
                tw.t = 0f;
            }
            else if (tw.n >= 1 && tw.t >= Wait(0.6f))
            {
                tw.Play("loose", true);
                tw.act = "loose";
                tw.t = 0f;
            }
        }

        void StepWells(float dt, Player pl)
        {
            for (int i = wells.Count - 1; i >= 0; i--)
            {
                var w = wells[i];
                w.t += dt;
                if (pl != null && !pl.dead && !dying && stunT <= 0f && w.t > 0.5f && w.t < w.life - 0.2f)
                {
                    Vec2 to = w.pos - pl.pos;
                    float d = to.Length();
                    if (d < 90f && d > 4f) pl.drift += to / d * (40f * (1f - d / 100f));
                }
                if (!w.burst && w.t >= w.life - 0.85f)
                {
                    w.burst = true;
                    var z = Blast(w.pos, 34f, 0.8f, WellBurst, Indigo);
                    z.onFire = _ => g.Sfx("break", 0.6f, -8f);
                }
                if (w.t >= w.life || dying) wells.RemoveAt(i);
            }
        }

        // ---- both, from the second phase: pages
        void Pages(AlmanacTwin tw, Player pl)
        {
            if (tw.n == 0 && tw.t >= Wait(0.45f))
            {
                tw.n = 1;
                int k = eclipse ? 2 : 3;
                Vec2 from = tw.pos + new Vec2(tw.spr != null && tw.spr.flip ? -10f : 10f, -2f);
                Vec2 aim = (pl.pos - from).Normalized();
                for (int i = 0; i < k && ShotRoom(1); i++)
                {
                    Vec2 d = aim.Rotated((i - (k - 1) * 0.5f) * 0.6f);
                    var s = Fire(tw.kind == Dawn ? AlmanacShot.PageDay : AlmanacShot.PageNight, from, d * 70f, PageDmg, 3.4f, 0f, 1.5f, 5f);
                    if (s != null) s.z = 38f;
                }
                g.Sfx("pickup", 0.6f + 0.2f * tw.kind, -6f);
                tw.t = 0f;
            }
            else if (tw.n >= 1 && tw.t >= 0.4f)
            {
                EndAct(tw, true);
                if (!InHour(tw)) tw.rest = 0.6f;
            }
        }

        // ------------------------------------------------------------ the big readings

        void StartBig(AlmanacTwin tw, string kind)
        {
            Begin(tw, "big", "big");
            bigKind = kind;
            bigOwner = tw.kind;
            bigT = 0f;
            bigDoneThisHour = true;
            orbitSlow = 0.3f;
            ClearMarkers();
            if (bigHints < 2 && dialCd <= 0.5f)
            {
                bigHints++;
                map.bullets.Text(C + new Vec2(0, -58), "strike the dial now to cut her short", Paper);
            }
            if (kind == "noon")
            {
                bigLen = Wait(2.0f);
                bigHold = 0.35f;
                Say(tw, "NOON", Gold);
                g.Sfx("roar", 1.6f, -6f);
            }
            else if (kind == "midnight")
            {
                bigLen = Wait(2.3f);
                bigHold = 0.35f;
                Say(tw, "MIDNIGHT", Silver);
                g.Sfx("roar", 0.6f, -6f);
            }
            else
            {
                bigSide = tw.kind == Dawn ? -1 : 1;
                bigLen = Wait(2.4f);
                bigHold = 0.35f;
                Say(tw, tw.kind == Dawn ? "THE DAY SIDE BURNS" : "THE NIGHT SIDE DROWNS", tw.kind == Dawn ? Gold : Silver);
                g.Sfx("roar", tw.kind == Dawn ? 1.4f : 0.7f, -6f);
            }
        }

        void Say(AlmanacTwin tw, string text, Rgba col) { map.bullets.Text(tw.pos + new Vec2(0, -84), text, col); }

        void ClearMarkers()
        {
            foreach (var z in markers) z.done = true;
            markers.Clear();
        }

        void CancelBig()
        {
            ClearMarkers();
            if (bigOwner >= 0)
            {
                var tw = twins[bigOwner];
                if (tw.act == "big")
                {
                    tw.act = "wait";
                    tw.rest = Math.Max(tw.rest, 0.8f);
                }
            }
            bigKind = "";
            bigOwner = -1;
            orbitSlow = 1f;
        }

        Zone Marker(ZoneShape shape, Vec2 at, Vec2 to, float radius, float width)
        {
            var z = new Zone { shape = shape, pos = at, to = to, radius = radius, width = width, warn = 999f, live = 0.1f, damage = 0.01f, quiet = true, tag = "boss", color = accent };
            map.zones.Add(z);
            markers.Add(z);
            return z;
        }

        /// How far the reading has spread, 0..1 (it then holds for a moment and lands).
        float BigProgress => bigLen <= 0f ? 1f : Mth.Clamp(bigT / bigLen, 0f, 1f);

        // band edges of the readings, for the markers and the picture
        float NoonEdge => NoonR * BigProgress;
        float MidnightEdge => Mth.Lerp(250f, MidnightR, BigProgress);
        float HalfEdge => Mth.Lerp(150f, 4f, BigProgress);        // distance of the flood's front from the brass line

        void BigAct(AlmanacTwin tw, Player pl)
        {
            if (bigKind == "") EndAct(tw, true);
        }

        void StepBig(float dt, Player pl)
        {
            if (bigKind == "" || dying) return;
            if (stunT > 0f) return;
            var owner = twins[bigOwner];
            if (owner.stunT > 0f || owner.act != "big")
            {
                CancelBig();
                return;
            }
            float before = bigT;
            bigT += dt;
            // the bands: each one is marked as the reading reaches it (for players and the bot alike)
            const int Bands = 8;
            int want = Mth.Clamp((int)(BigProgress * Bands) + 1, 1, Bands);
            while (markers.Count < want)
            {
                int i = markers.Count;
                if (bigKind == "noon")
                {
                    float r0 = NoonR * i / Bands, r1 = NoonR * (i + 1) / Bands;
                    Marker(ZoneShape.Ring, C, C, (r0 + r1) * 0.5f, r1 - r0 + 1f);
                }
                else if (bigKind == "midnight")
                {
                    float r1 = i == 0 ? 520f : Mth.Lerp(250f, MidnightR, (float)i / Bands);
                    float r0 = Mth.Lerp(250f, MidnightR, (float)(i + 1) / Bands);
                    Marker(ZoneShape.Ring, C, C, (r0 + r1) * 0.5f, r1 - r0 + 1f);
                }
                else
                {
                    var box = ArenaBox;
                    float far = i == 0 ? 320f : Mth.Lerp(150f, 4f, (float)i / Bands);
                    float near = Mth.Lerp(150f, 4f, (float)(i + 1) / Bands);
                    float xa = C.x + bigSide * near, xb = C.x + bigSide * far;
                    float xm = (xa + xb) * 0.5f;
                    Marker(ZoneShape.Line, new Vec2(xm, box.y - 60f), new Vec2(xm, box.Bottom + 60f), 0f, Math.Abs(xb - xa) + 1f);
                }
            }
            if (bigT >= bigLen + bigHold) LandBig();
        }

        void LandBig()
        {
            ClearMarkers();
            string kind = bigKind;
            var tw = twins[bigOwner];
            var box = ArenaBox;
            Zone z;
            if (kind == "noon")
            {
                z = map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = C, radius = NoonR, warn = 0f, live = 0.2f, damage = Dmg(BigDmg), color = Gold, tag = "boss" });
                map.bullets.SparkAt(C + new Vec2(0, -20), Gold, 40);
                g.Sfx("break", 1.2f);
                g.Sfx("roar", 1.7f, -4f);
            }
            else if (kind == "midnight")
            {
                z = map.zones.Add(new Zone { shape = ZoneShape.Ring, pos = C, radius = (MidnightR + 520f) * 0.5f, width = 520f - MidnightR, warn = 0f, live = 0.2f, damage = Dmg(BigDmg), color = Indigo, tag = "boss" });
                g.Sfx("break", 0.55f);
                g.Sfx("roar", 0.55f, -4f);
            }
            else
            {
                float xm = C.x + bigSide * 154f;
                z = map.zones.Add(new Zone { shape = ZoneShape.Line, pos = new Vec2(xm, box.y - 60f), to = new Vec2(xm, box.Bottom + 60f), width = 300f, warn = 0f, live = 0.2f, damage = Dmg(HalfDmg), color = bigSide < 0 ? Gold : Indigo, tag = "boss", quiet = true });
                g.Sfx("break", bigSide < 0 ? 1.1f : 0.6f);
            }
            Shake(5f);
            flashKind = kind;
            flashSide = bigSide;
            bigFlashT = 0.45f;
            bigKind = "";
            bigOwner = -1;
            orbitSlow = 1f;
            tw.act = "wait";
            tw.Play("loose", true);
            tw.turnT = 0.3f;
            tw.rest = eclipse ? 1.0f : 1.6f;           // breathing room after the big one
        }

        // ------------------------------------------------------------ shots of its own

        bool ShotRoom(int n)
        {
            shots.RemoveAll(s => s.removed);
            return shots.Count + n <= MaxShots;
        }

        AlmanacShot Fire(int kind, Vec2 from, Vec2 vel, float damage, float life, float turn, float homing, float radius)
        {
            if (!ShotRoom(1)) return null;
            var s = new AlmanacShot(this, kind) { vel = vel, dmg = Dmg(damage), life = life, turn = turn, homing = homing, radius = radius };
            Spawn(s, from);
            shots.Add(s);
            return s;
        }

        void StepShots()
        {
            if (shots.Count > 0 && (int)(clock * 4f) % 4 == 0) shots.RemoveAll(s => s.removed);
        }

        // ------------------------------------------------------------ hits

        /// A hit has reached one of the readers. Called from inside the hit:
        /// fields, words and sparks only.
        internal void TwinHit(AlmanacTwin tw, float amount, HitInfo info)
        {
            if (!active || dying) return;
            if (!Real(tw))
            {
                if (info.dot) return;
                tw.flash = 0.05f;
                map.bullets.SparkAt(tw.pos + new Vec2(0, -30), tw.kind == Dawn ? Gold : Silver, 3);
                if (offNoteT <= 0f)
                {
                    offNoteT = 0.7f;
                    map.bullets.Text(tw.pos + new Vec2(g.Rnd.Range(-8f, 8f), -70), "no effect", Ash);
                    if (turns < 6 || g.Rnd.Chance(0.15f))
                        map.bullets.Text(tw.pos + new Vec2(0, -80), tw.kind == Dawn ? "it is her hour: hit Dusk" : "it is her hour: hit Dawn", tw.kind == Dawn ? Gold : Silver);
                }
                return;
            }
            tw.hitT = 0.15f;
            tw.flash = 0.08f;
            if (tw.spr != null) tw.spr.flash = 0.08f;
            hitMult = tw.stunT > 0f ? 2f : 1f;
            routing = true;
            TakeDamage(amount, info);
            routing = false;
            hitMult = 1f;
        }

        // ------------------------------------------------------------ phases

        protected override void OnPhase(int p)
        {
            foreach (var tw in twins)
                if (tw.act != "wait" && tw.stunT <= 0f) EndAct(tw, true);
            if (bigKind != "") CancelBig();
            if (p == 2)
            {
                g.Toast("The Almanacs argue. The one out of her hour throws pages now, and the other reads twice as fast.");
                map.bullets.Text(C + new Vec2(0, -74), "ARGUMENT", Gold);
                foreach (var tw in twins) tw.pageCd = 2f + tw.kind * 1.5f;
            }
            else if (p == 3)
            {
                eclipse = true;
                hourLen = 8f;
                hourT = 0f;
                bigDoneThisHour = false;
                orbitSpeed = 0.3f;
                g.Toast("ECLIPSE: both of them are real now. Each hour one half of the floor burns. Stand on the other half.");
                map.bullets.Text(C + new Vec2(0, -74), "ECLIPSE", Teal);
                g.Sfx("roar", 0.5f);
                Shake(5f);
                foreach (var tw in twins)
                {
                    tw.Play("turn_on", true);
                    tw.turnT = 0.3f;
                    tw.rest = 1.6f;
                }
            }
        }

        // ------------------------------------------------------------ the end

        protected override void OnDying()
        {
            ClearMarkers();
            bigKind = "";
            wells.Clear();
            pathCount = 0;
            flares.Clear();
            dyingT = 0f;
            pos = meet;
            foreach (var tw in twins)
            {
                tw.Play("stun", true);
                tw.dieFrom = tw.pos;
                tw.stunT = 0f;
            }
            if (dial != null) dial.light = new Rgba(0.98f, 0.82f, 0.45f, 0.2f);
        }

        protected override void DyingTick(float dt)
        {
            dyingT += dt;
            float k = Mth.Clamp(dyingT / 0.75f, 0f, 1f);
            k = k * k * (3f - 2f * k);
            foreach (var tw in twins)
            {
                tw.flash = Math.Max(0f, tw.flash - dt);
                // they drift together in front of the dial and come down on the same spot
                Vec2 to = meet + new Vec2(tw.kind == Dawn ? -10f : 10f, 0f);
                tw.pos = tw.dieFrom.Lerp(to, k);
                if (tw.spr != null)
                {
                    tw.spr.Step(dt);
                    if (dyingT >= 0.7f && tw.spr.name != "death") tw.spr.Play("death", true);
                    tw.spr.flip = tw.kind == Dusk;
                }
            }
            if (dial != null) dial.frame = 2;     // sun and moon side by side: for once they agree
            weatherK = Mth.Lerp(weatherK, 0.5f, Math.Min(1f, 2f * dt));
            eclipseK = Mth.Lerp(eclipseK, 0f, Math.Min(1f, 2f * dt));
        }

        public override void OnDefeated()
        {
            if (g.Art.HasProp("almanacs_remains")) map.AddPropAt("remains", meet, new PropData { pid = "almanacs_remains" });
            if (dial != null && !dial.removed)
            {
                dial.onHit = null;
                dial.frame = 2;
                dial.light = new Rgba(0.98f, 0.82f, 0.45f, 0.25f);
            }
        }

        // ------------------------------------------------------------ the picture

        void Animate()
        {
            if (dying) return;
            foreach (var tw in twins)
            {
                if (tw.spr == null) continue;
                tw.spr.flip = map.player != null && map.player.pos.x < tw.pos.x;
                string a;
                if (!active) a = "sleep";
                else if (state == "intro") a = "wake";
                else if (tw.stunT > 0f || stunT > 0f) a = "stun";
                else if (tw.turnT > 0f && (tw.spr.name == "turn_on" || tw.spr.name == "turn_off") && !tw.spr.done) a = tw.spr.name;
                else if (tw.act == "big") a = "big";
                else if (tw.act == "beams" || tw.act == "crescents") a = "cast";
                else if (tw.act == "flare" || tw.act == "well") a = "call";
                else if (tw.act == "pages") a = "page";
                else if (tw.act == "loose" || (tw.spr.name == "loose" && !tw.spr.done)) a = "loose";
                else if (tw.hitT > 0f && Real(tw) && !InHour(tw)) a = "hit";
                else a = InHour(tw) ? "idle" : "dim";
                if (a == "wake" && tw.spr.name == "wake") continue;
                if ((a == "cast" || a == "call" || a == "page") && tw.spr.name == a) continue;
                tw.spr.Play(a);
            }
        }

        public override void Draw(Frame f)
        {
            if (!built) return;
            var r = f.world;
            // the hall's light
            float night = weatherK, ecl = eclipseK;
            Rgba w = new Rgba(1f, 0.97f, 0.9f).Lerp(new Rgba(0.66f, 0.7f, 0.96f), night);
            if (ecl > 0.01f)
            {
                float pulse = 0.04f * MathF.Sin(clock * 2.2f);
                w = w.Lerp(new Rgba(0.56f + pulse, 0.5f + pulse, 0.64f + pulse), ecl * 0.85f);
            }
            if (active || dying) map.weather = w;

            r.layer = Layers.Decal;
            r.key = 2;
            DrawFloorThings(f, r);
            r.layer = Layers.Sorted;

            for (int k = 0; k < 2; k++) DrawTwin(f, twins[k]);
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        void DrawFloorThings(Frame f, RenderList r)
        {
            // the twelve sockets of the dial fill as the hour runs
            if (active && !dying)
            {
                int lit = Mth.Clamp((int)(hourT / hourLen * 12f), 0, 12);
                for (int k = 0; k < 12; k++)
                {
                    float a = -Mth.Pi * 0.5f + k * Mth.Tau / 12f;
                    Vec2 p = (C + new Vec2(MathF.Cos(a), MathF.Sin(a)) * 24.5f).Round();
                    if (k < lit)
                    {
                        Rgba c = day ? Gold : Silver;
                        if (eclipse) c = Teal;
                        r.Rect(p.x - 1, p.y - 1, 3, 3, c);
                        r.Rect(p.x - 1, p.y - 1, 1, 1, Paper);
                    }
                }
                if (dialCd <= 0f && (int)(clock * 3f) % 2 == 0)
                {
                    // ready: a faint ring round the dais
                    int n = 24;
                    for (int k = 0; k < n; k++)
                    {
                        float a = clock * 0.4f + k * Mth.Tau / n;
                        Vec2 p = (C + new Vec2(MathF.Cos(a), MathF.Sin(a)) * 31f).Round();
                        r.Rect(p.x, p.y, 1, 1, (day ? Gold : Silver).WithA(0.6f));
                    }
                }
            }

            // a crescent volley's paths, while she winds up
            if (pathCount > 0)
            {
                bool on = (int)(clock * 10f) % 2 == 0;
                for (int i = 0; i < pathCount; i++)
                {
                    Vec2 p = pathDots[i].Round();
                    r.Rect(p.x - 1, p.y - 1, 2, 2, Silver.WithA(on ? 0.75f : 0.5f));
                }
            }

            // where a flare's splinters will fly
            foreach (var fm in flares)
            {
                if (fm.z.done || fm.z.fired) continue;
                float pr = fm.z.WarnProgress;
                for (int i = 0; i < Splinters; i++)
                {
                    Vec2 d = Vec2.FromAngle(fm.off + Mth.Tau * i / Splinters);
                    Vec2 a = fm.z.pos + d * (fm.z.radius + 2f), b = fm.z.pos + d * (fm.z.radius + 6f + 8f * pr);
                    r.Line(a.Round(), b.Round(), 1f, Gold.Lightened(0.3f).WithA(0.85f));
                }
            }

            // wells
            foreach (var wl in wells)
            {
                float grow = Mth.Clamp(wl.t / 0.5f, 0f, 1f);
                int fr = (int)(wl.t * 8f) % 4;
                var art = g.Art.Prop("almanacs_well");
                float sc = 0.4f + 0.6f * grow;
                float fade = Mth.Clamp((wl.life - wl.t) / 0.3f, 0f, 1f);
                r.Add(new Quad
                {
                    sheet = g.Art.Props, sx = art.x + art.w * fr, sy = art.y, sw = art.w, sh = art.h,
                    x = wl.pos.x, y = wl.pos.y, px = art.ox * sc, py = art.oy * sc, w = art.w * sc, h = art.h * sc,
                    tint = new Rgba(1f, 1f, 1f, 0.9f * fade),
                });
                // the reach of the pull, as a slow ring of dots turning inward
                int n = 30;
                for (int k = 0; k < n; k++)
                {
                    float a = -clock * 1.5f + k * Mth.Tau / n;
                    float rr = 88f - ((clock * 30f + k * 3f) % 20f);
                    Vec2 p = (wl.pos + new Vec2(MathF.Cos(a), MathF.Sin(a)) * rr).Round();
                    r.Rect(p.x, p.y, 1, 1, Indigo.Lightened(0.3f).WithA(0.55f * grow * fade));
                }
                f.Light(wl.pos, Rgba.Hex("6d5fc8"), 40f, 0.25f * fade);
            }

            // the big readings
            if (bigKind != "") DrawBig(f, r);
            if (bigFlashT > 0f) DrawFlash(r);

            // a beam of light from the reader to the dial while she reads the hours or calls the big one
            foreach (var tw in twins)
            {
                if (tw.act != "beams" && tw.act != "big") continue;
                if (tw.act == "big" && bigKind == "half") continue;
                Vec2 a = tw.pos + new Vec2(0, -40), b = C + new Vec2(0, -34);
                Rgba c = tw.kind == Dawn ? Gold : Silver;
                bool on = (int)(clock * 12f) % 2 == 0;
                r.layer = Layers.Fx;
                r.Line(a, b, 1f, c.WithA(on ? 0.7f : 0.45f));
                r.layer = Layers.Decal;
            }
        }

        void Spans(RenderList r, float cx, float cy, float rad, bool inside, Rgba c)
        {
            var box = ArenaBox;
            for (float y = box.y - 4; y < box.Bottom + 8; y += 4f)
            {
                float dy = y + 2f - cy;
                float half = rad * rad - dy * dy > 0f ? MathF.Sqrt(rad * rad - dy * dy) : -1f;
                if (inside)
                {
                    if (half <= 0f) continue;
                    float x0 = MathF.Round(cx - half), x1 = MathF.Round(cx + half);
                    r.Rect(x0, y, x1 - x0, 4f, c);
                }
                else
                {
                    if (half <= 0f)
                    {
                        r.Rect(box.x - 4, y, box.w + 8, 4f, c);
                        continue;
                    }
                    float x0 = MathF.Round(cx - half), x1 = MathF.Round(cx + half);
                    if (x0 > box.x - 4) r.Rect(box.x - 4, y, x0 - box.x + 4, 4f, c);
                    if (x1 < box.Right + 4) r.Rect(x1, y, box.Right + 4 - x1, 4f, c);
                }
            }
        }

        void Ring(RenderList r, Vec2 c, float rad, Rgba col, int size, float spin)
        {
            int n = Math.Max(12, (int)(rad * Mth.Tau / 6f));
            for (int k = 0; k < n; k++)
            {
                float a = spin + k * Mth.Tau / n;
                Vec2 p = (c + new Vec2(MathF.Cos(a), MathF.Sin(a)) * rad).Round();
                r.Rect(p.x - size / 2, p.y - size / 2, size, size, col);
            }
        }

        void DrawBig(Frame f, RenderList r)
        {
            bool on = (int)(clock * 10f) % 2 == 0;
            float hold = bigT >= bigLen ? 1f : 0f;
            var box = ArenaBox;
            if (bigKind == "noon")
            {
                float e = NoonEdge;
                Spans(r, C.x, C.y, NoonR, true, Gold.WithA(0.12f + 0.08f * hold));
                Spans(r, C.x, C.y, e, true, Sun.WithA(on ? 0.30f : 0.24f));
                Ring(r, C, NoonR, Gold.Lightened(0.3f).WithA(on ? 0.95f : 0.7f), 2, clock * 0.6f);
                Ring(r, C, e, Paper.WithA(0.8f), 2, -clock);
                f.Light(C, Rgba.Hex("ffd27a"), 40f + e, 0.25f + 0.35f * BigProgress);
            }
            else if (bigKind == "midnight")
            {
                float e = MidnightEdge;
                Spans(r, C.x, C.y, MidnightR, false, Indigo.Darkened(0.4f).WithA(0.14f + 0.08f * hold));
                Spans(r, C.x, C.y, e, false, Rgba.Hex("2a2450").WithA(on ? 0.42f : 0.34f));
                Ring(r, C, MidnightR, Silver.WithA(on ? 0.95f : 0.7f), 2, clock * 0.6f);
                Ring(r, C, e, Indigo.Lightened(0.4f).WithA(0.85f), 2, -clock);
            }
            else if (bigKind == "half")
            {
                float e = HalfEdge;
                Rgba c = bigSide < 0 ? Sun : Rgba.Hex("2a2450");
                float x0 = bigSide < 0 ? box.x - 4 : C.x + 4, x1 = bigSide < 0 ? C.x - 4 : box.Right + 4;
                r.Rect(x0, box.y - 4, x1 - x0, box.h + 12, c.WithA(0.12f + 0.08f * hold));
                float fx = C.x + bigSide * e;
                float a0 = bigSide < 0 ? box.x - 4 : fx, a1 = bigSide < 0 ? fx : box.Right + 4;
                r.Rect(a0, box.y - 4, a1 - a0, box.h + 12, c.WithA(on ? (bigSide < 0 ? 0.42f : 0.5f) : (bigSide < 0 ? 0.34f : 0.42f)));
                // the front of the flood, and the brass line that is the end of it
                Rgba edge = bigSide < 0 ? Paper : Indigo.Lightened(0.5f);
                for (float y = box.y; y < box.Bottom; y += 6f)
                {
                    r.Rect(MathF.Round(fx) - 1, y, 2, 3, edge.WithA(0.85f));
                    r.Rect(C.x - 1, y + 3, 2, 2, (bigSide < 0 ? Gold : Silver).WithA(on ? 0.95f : 0.6f));
                }
            }
        }

        void DrawFlash(RenderList r)
        {
            float k = bigFlashT / 0.45f;
            var box = ArenaBox;
            if (flashKind == "noon") Spans(r, C.x, C.y, NoonR, true, Paper.WithA(0.55f * k));
            else if (flashKind == "midnight") Spans(r, C.x, C.y, MidnightR, false, Rgba.Hex("120e24").WithA(0.6f * k));
            else
            {
                float x0 = flashSide < 0 ? box.x - 4 : C.x, x1 = flashSide < 0 ? C.x : box.Right + 4;
                r.Rect(x0, box.y - 4, x1 - x0, box.h + 12, (flashSide < 0 ? Paper : Rgba.Hex("120e24")).WithA(0.55f * k));
            }
        }

        void DrawTwin(Frame f, AlmanacTwin tw)
        {
            var r = f.world;
            Vec2 p = tw.pos.Round();
            r.layer = Layers.Sorted;
            r.key = p.y;
            bool lit = active && !dying && InHour(tw) && tw.stunT <= 0f;
            // a soft shadow: they float a hand above the floor
            float bob = MathF.Sin(clock * 2.2f + tw.kind * 1.7f);
            float hw = tw.kind == Dawn ? 15f : 11f;
            if (!dying || dyingT < 1.0f)
                r.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = p.x - hw + MathF.Round(bob * 0.5f), y = p.y - 3, w = hw * 2, h = 6, tint = new Rgba(1, 1, 1, 0.85f) });
            if (tw.spr == null) return;
            // out of her hour she is dimmed; contradicted she shudders
            Rgba tint = Rgba.White;
            if (active && !dying && !InHour(tw)) tint = tw.kind == Dawn ? new Rgba(0.74f, 0.74f, 0.82f) : new Rgba(0.8f, 0.8f, 0.9f);
            if (tw.stunT > 0f) tint = new Rgba(0.85f, 0.85f, 0.9f);
            tw.spr.tint = tint;
            float jx = tw.stunT > 0f || stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;
            float lift = dying ? 0f : MathF.Round(bob * 1.2f);
            if (tw.flash > 0f) tw.spr.flash = Math.Max(tw.spr.flash, tw.flash);
            tw.spr.Draw(r, p, jx, lift);
            if (lit && !eclipse)
            {
                // in her hour she is wrapped in her own light: shots only glance off it
                Rgba c = tw.kind == Dawn ? Gold : Silver;
                int n = 14;
                r.layer = Layers.Sorted;
                for (int i = 0; i < n; i++)
                {
                    float a = clock * (tw.kind == Dawn ? 1.4f : -1.1f) + i * Mth.Tau / n;
                    float rx = 21f, ry = 30f;
                    Vec2 q = (p + new Vec2(MathF.Cos(a) * rx, -38f + lift + MathF.Sin(a) * ry)).Round();
                    bool front = MathF.Sin(a) > 0f;
                    r.key = front ? p.y + 0.5f : p.y - 0.5f;
                    r.Rect(q.x, q.y, i % 3 == 0 ? 2 : 1, i % 3 == 0 ? 2 : 1, c.WithA(front ? 0.9f : 0.45f));
                }
                r.key = p.y;
            }
            if (lit) f.Light(p + new Vec2(0, -46), tw.kind == Dawn ? Rgba.Hex("ffd27a") : Rgba.Hex("a9b4ff"), 58f, tw.kind == Dawn ? 0.55f : 0.45f);
            else if (!dying) f.Light(p + new Vec2(0, -46), tw.kind == Dawn ? Rgba.Hex("ffd27a") : Rgba.Hex("a9b4ff"), 30f, 0.15f);
            if (tw.stunT > 0f || (stunT > 0f && !dying))
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                for (int i = 0; i < 4; i++)
                {
                    float ang = clock * 5f + i * Mth.Tau / 4f;
                    r.Ui("pip_on", MathF.Round(p.x + MathF.Cos(ang) * 16f - 2f), MathF.Round(p.y - 82f + MathF.Sin(ang) * 4f - 2f));
                }
                r.layer = Layers.Sorted;
            }
        }
    }

    /// One of the two readers: a part of the boss that can be hit, drawn by the boss.
    public sealed class AlmanacTwin : BossPart
    {
        readonly AlmanacsBoss boss;
        public readonly int kind;
        public string act = "wait";
        public float t, rest, pageCd, stunT, hitT, turnT;
        public int n, cycle;
        public Vec2 dieFrom;

        public AlmanacTwin(AlmanacsBoss boss, int kind) : base(boss)
        {
            this.boss = boss;
            this.kind = kind;
            mult = 1f;
        }

        public override void Start()
        {
            base.Start();
            string sheet = kind == AlmanacsBoss.Dawn ? "almanacs" : "almanacs_dusk";
            if (g.Art.bosses.TryGetValue(sheet, out var art)) spr = new SpriteAnim(art, "sleep");
            if (spr != null) spr.flip = kind == AlmanacsBoss.Dusk;
            steps = false;                         // the boss steps and draws them
        }

        public void Play(string anim, bool restart = false)
        {
            if (spr != null) spr.Play(anim, restart);
        }

        public override void Step(float dt) { }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (owner == null || owner.removed || owner.dying || !owner.active) return;
            boss.TwinHit(this, amount, info);
        }

        public override void Draw(Frame f) { }
    }

    /// Something a reader throws: a splinter of daylight, a crescent, a page.
    /// It flies on the ground plane (drawn above it), may curve or home,
    /// and is gone when it strikes the player or runs out.
    public sealed class AlmanacShot : Entity
    {
        public const int Ray = 0, Crescent = 1, PageDay = 2, PageNight = 3;
        readonly AlmanacsBoss boss;
        readonly int kind;
        public Vec2 vel;
        public float dmg, life, turn, homing, radius = 4f, z = 9f, age;

        public AlmanacShot(AlmanacsBoss boss, int kind)
        {
            this.boss = boss;
            this.kind = kind;
            steps = true;
            isEnemy = true;                        // slowed with everything hostile
        }

        public override float DrawExtent => 32f;

        public override void Step(float dt)
        {
            age += dt;
            if (age >= life || boss == null || boss.removed || boss.dying)
            {
                Remove();
                return;
            }
            var pl = map.player;
            if (turn != 0f) vel = vel.Rotated(turn * dt);
            if (homing > 0f && pl != null && !pl.dead && age > 0.35f)
            {
                float want = vel.AngleTo(pl.Center() - pos);
                float max = homing * dt;
                vel = vel.Rotated(Mth.Clamp(want, -max, max));
            }
            pos += vel * dt;
            z = Mth.Lerp(z, 9f, Math.Min(1f, 3f * dt));
            var box = boss.ArenaBox;
            if (pos.x < box.x - 30 || pos.x > box.Right + 30 || pos.y < box.y - 30 || pos.y > box.Bottom + 30)
            {
                Remove();
                return;
            }
            if (pl != null && !pl.dead && pl.invuln <= 0f && pl.Center().DistanceTo(pos) < radius + 5f)
            {
                pl.TakeDamage(dmg, new HitInfo { hasDir = true, dir = vel.Normalized() });
                map.bullets.SparkAt(pos, kind == Ray ? Rgba.Hex("f6d77a") : Rgba.Hex("c9d2ee"), 6);
                Remove();
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            string prop = kind == Ray ? "almanacs_ray" : kind == Crescent ? "almanacs_crescent" : kind == PageDay ? "almanacs_page" : "almanacs_page_n";
            var art = g.Art.Prop(prop);
            int fr = kind >= PageDay ? (int)(age * 10f) % art.frames : (int)(age * 8f) % art.frames;
            Vec2 p = pos.Round();
            float fade = Mth.Clamp((life - age) / 0.25f, 0f, 1f);
            // a small shadow on the floor under it
            r.Rect(p.x - 2, p.y - 1, 4, 1, new Rgba(0.1f, 0.08f, 0.14f, 0.35f * fade));
            float rot = kind == Ray || kind == Crescent ? vel.Angle() : 0f;
            r.Add(new Quad
            {
                sheet = g.Art.Props, sx = art.x + art.w * fr, sy = art.y, sw = art.w, sh = art.h,
                x = p.x, y = MathF.Round(p.y - z), px = art.ox, py = art.oy, w = art.w, h = art.h, rot = rot,
                tint = new Rgba(1f, 1f, 1f, fade),
            });
            if (kind == Ray) f.Light(p + new Vec2(0, -z), Rgba.Hex("ffd27a"), 14f, 0.4f);
        }
    }
}
