// Switchback, Running Late Forever: a ghost locomotive in a cut with no rails.
//
// The idea: get off the line, then throw the points. The train is only in
// the world while it crosses. Gates of rootglass open at the fence, track
// appears between them, a crossing bell rings, and it comes through. Nothing
// can hurt it then. Between runs it pulls into the halt in the middle to take
// on water and vent steam, and that is when it can be shot.
//
// Phase 1 "Timetable": one line at a time, then a stop.
// Phase 2 "Crossing":  two lines at once that cross where you stand, and the
//                      freight wagon sheds crates and barrels as it passes.
// Phase 3 "Express":   three quick lines, a switchback (across, back down the
//                      slope, across again), and a whistle that rolls out as a ring.
//
// The opening: pull one of the two switch levers while a line is marked. The
// points change, a buffer stop stands on the line, and the train runs into it:
// DERAILED, four seconds on its side taking double damage. Then it finds the
// rails again and runs what is left of its timetable. A lever needs ten
// seconds before it works again, and the points lock after a derailment until
// the train has made its stop: one a timetable.
//
// The train is drawn piece by piece: the engine is the boss sheet (side view),
// with props for the engine seen along the track and for the three wagons.
// A sloping line turns the side views; a line up or down the screen uses the
// end-on views, which are shorter on the ground.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class SwitchbackBoss : BossBase
    {
        const float LaneW = 38f;            // the marked width of a line
        const float HalfTrack = 14f;        // how far from the middle of the track a wagon reaches
        const float VScale = 0.58f;         // a train running up or down the screen is this much shorter on the ground
        const int Cars = 4;                 // engine, tender, freight wagon, guard's van
        const int MaxCrates = 5;

        static readonly float[] CarOff = { 0f, 91f, 172f, 253f };       // how far behind the engine each one rides
        static readonly float[] CarHalf = { 50f, 40f, 40f, 40f };
        static readonly string[] CarSide = { "", "switchback_tender", "switchback_wagon", "switchback_van" };
        static readonly string[] CarVert = { "", "switchback_tender_v", "switchback_wagon_v", "switchback_van_v" };

        static readonly Rgba Teal = Rgba.Hex("4fc7b4");
        static readonly Rgba Bone = Rgba.Hex("e9e2c8");
        static readonly Rgba Signal = Rgba.Hex("e0613a");
        static readonly Rgba Gold = Rgba.Hex("f7d16d");
        static readonly Rgba Wood = Rgba.Hex("8c6c4a");

        enum Mode { Asleep, Lines, Halt, Derailed, Rerail }

        /// One line across the cut: marked, then run.
        sealed class Rail
        {
            public Vec2 a, b, dir;
            public float len;
            public int kind;                // 0 a run from gate to gate, 1 pulling in to the halt, 2 pulling out of it
            public float wait;              // seconds until the train enters, counted once it is this line's turn
            public float lead;              // what is still ahead of this line's turn when it is marked (for the progress shown)
            public float shown, warn;
            public float speed;
            public bool switched;
            public float bufferS;
            public bool entered, done;
            public float gone;              // seconds since it was finished (the track fades)
            public int number;
            public Zone zone;
            public bool whistled;
        }

        sealed class Toss
        {
            public Vec2 from, to;
            public float t, dur;
            public bool barrel;
        }

        struct Puff { public Vec2 pos, vel; public float t, life; public bool teal; }
        struct Scrap { public Vec2 pos; public float t; public bool flip; }

        Mode mode = Mode.Asleep;
        readonly List<Rail> plan = new List<Rail>();
        int planIdx;
        Rail cur;                           // the line the train is on
        float s, v;                         // the engine along it, and its speed
        bool runHit;                        // one hit a run
        int shed;                           // what the freight wagon has thrown off this timetable
        float shedT, wakeT;
        bool faceLeft;                      // parked or wrecked: which way the engine points
        bool nextFromLeft = true;           // which gate it pulls in from next
        Vec2 halt;                          // the middle of the roadbed
        float haltT, attackT, haltScale = 1f;
        int attackIdx;
        string winding = "";                // the attack being wound up
        float windT, ventBurstT, ventAngle, ventLean, ventSide = 1f;
        bool ventFlip;
        int ventBursts;
        float steamT;                       // steam jets showing at the cylinders
        int announce;                       // a phase to announce on the next tick
        float fade = 1f;                    // how solid the train is
        float bellT, hintT, smokeT, signalT;
        bool bellHigh;
        int derails, hints = 3;
        bool pointsLocked;                  // one line a timetable: once thrown, the points lock until it has made its stop
        Vec2 wreck;                         // where it lies after the buffers
        readonly Vec2[] wreckCar = new Vec2[Cars];
        float[] wreckRot = new float[Cars];
        Vec2 wreckDir;
        int wreckView;
        bool taughtHalt;
        bool dead;

        readonly List<BossPart> parts = new List<BossPart>();
        readonly float[] partAlong = { 30f, -30f, -72f, -110f, -153f, -191f, -234f, -272f };
        readonly Obstacle[] levers = new Obstacle[2];
        readonly float[] leverCd = new float[2];
        readonly bool[] leverSide = new bool[2];
        readonly List<Obstacle> posts = new List<Obstacle>();
        Obstacle tower;
        readonly List<Obstacle> crates = new List<Obstacle>();
        readonly List<Toss> tossed = new List<Toss>();
        readonly List<Puff> puffs = new List<Puff>();
        readonly List<Scrap> marks = new List<Scrap>();

        public SwitchbackBoss()
        {
            bodyY = 10f;
            bodyR = 20f;
        }

        public override float DrawExtent => 1000f;
        protected override float TextHeight => 86f;

        // ------------------------------------------------------------ the cut

        protected override void OnStart()
        {
            halt = ArenaCenter.Round();
            Teleport(halt);
            SetPresent(false);
            if (spr != null) spr.Play("idle");
        }

        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            halt = box.Center.Round();
            if (g.Art.tiles.ContainsKey("switchback_cinder_0"))
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        int h = Mth.CellHash(x, y, 12) % 16;
                        map.SetOver(x, y, "switchback_cinder_" + (h < 10 ? 0 : h < 13 ? 1 : h < 15 ? 3 : 2));
                    }

            // the old roadbed through the middle, the water tower and the platform of the halt
            for (float x = box.x + 12f; x < box.Right; x += 32f)
                map.AddDecor("switchback_bed_h", new Vec2(x, halt.y), ((int)(x / 32f)) % 2 == 0, true);
            tower = new Obstacle("switchback_tower") { w = 34f, h = 8f, footY = -4f, blocksShots = false, chip = Wood };
            tower.pos = halt + new Vec2(0, -58f);
            map.AddNow(tower);
            map.AddDecor("switchback_platform", halt + new Vec2(-92f, 30f), false, true);
            map.AddDecor("switchback_platform", halt + new Vec2(96f, 30f), true, true);

            // four crossing signals, and the two levers
            foreach (var o in new[] { new Vec2(-250f, -22f), new Vec2(250f, 28f), new Vec2(-118f, -150f), new Vec2(130f, 152f) })
            {
                var p = new Obstacle("switchback_post") { r = 3f, footY = -2f, blocksShots = false, chip = Bone };
                p.pos = (halt + o).Round();
                map.AddNow(p);
                posts.Add(p);
            }
            var at = new[] { new Vec2(-170f, 78f), new Vec2(170f, -78f) };
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                var lv = new Obstacle("switchback_lever") { r = 5f, footY = -3f, blocksShots = false, prompt = "Throw the points", chip = Bone, lightRadius = 30f, lightY = -22f };
                lv.pos = (halt + at[i]).Round();
                lv.interactRadius = 26f;
                lv.onUse = _ => UseLever(k);
                map.AddNow(lv);
                levers[i] = lv;
            }

            // what lies about the cut
            map.AddDecor("switchback_scorch", halt + new Vec2(-214f, 118f), false, true);
            map.AddDecor("switchback_scorch", halt + new Vec2(196f, -120f), true, true);
            map.AddDecor("switchback_splinters", halt + new Vec2(232f, 96f), false, true);
            map.AddDecor("switchback_splinters", halt + new Vec2(-246f, -108f), true, true);
            if (g.Art.HasProp("rbarrel"))
            {
                map.AddDecor("rbarrel", new Vec2(box.x + 14f, box.y + 20f));
                map.AddDecor("rbarrel", new Vec2(box.Right - 16f, box.Bottom - 10f));
            }
            if (g.Art.HasProp("tire")) map.AddDecor("tire", halt + new Vec2(-268f, 150f), false, true);
            if (g.Art.HasProp("sign_bent")) map.AddDecor("sign_bent", new Vec2(box.Right - 24f, box.y + 26f), true);

            // the train's solid bodies while it stands at the halt: two for the engine's ends, two a wagon
            for (int i = 0; i < partAlong.Length; i++)
            {
                var part = new BossPart(this) { radius = 21f, height = 4f, mult = i < 2 ? 1f : 0.5f, pos = halt };
                map.AddNow(part);
                part.group = "boss_add";
                parts.Add(part);
            }
            SetParts(false);
        }

        void SetParts(bool on)
        {
            float dx = faceLeft ? -1f : 1f;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (p.removed) continue;
                p.hittable = on;
                if (p.body != null) p.body.enabled = on;
                if (on) p.MoveTo(pos + new Vec2(partAlong[i] * dx, 0));
            }
        }

        public override void Activate()
        {
            base.Activate();
            mode = Mode.Lines;
            g.Sfx("coin", 0.7f, -2f);
            PlanLines(map.player, false, 2.0f);
        }

        // ------------------------------------------------------------ lines

        static float Short(Vec2 dir) => MathF.Sqrt(dir.x * dir.x + dir.y * dir.y * VScale * VScale);

        /// 0 the side view (turned to the slope), 1 coming down the screen, 2 going up it.
        static int ViewOf(Vec2 dir) => Math.Abs(dir.x) >= Math.Abs(dir.y) * 0.8f ? 0 : dir.y > 0f ? 1 : 2;

        float TrainLen(Vec2 dir) => (CarOff[Cars - 1] + CarHalf[Cars - 1]) * Short(dir);

        Rail MakeRail(Vec2 a, Vec2 b, int kind, float speed)
        {
            var r = new Rail { a = a, b = b, kind = kind, speed = speed };
            r.len = a.DistanceTo(b);
            r.dir = (b - a) / Math.Max(1f, r.len);
            return r;
        }

        Rail Across(float y, bool fromLeft, float speed)
        {
            var box = ArenaBox;
            Vec2 l = new Vec2(box.x - 6f, y), r = new Vec2(box.Right + 6f, y);
            return fromLeft ? MakeRail(l, r, 0, speed) : MakeRail(r, l, 0, speed);
        }

        Rail Down(float x, bool fromTop, float speed)
        {
            var box = ArenaBox;
            Vec2 t = new Vec2(x, box.y - 4f), b = new Vec2(x, box.Bottom + 8f);
            return fromTop ? MakeRail(t, b, 0, speed) : MakeRail(b, t, 0, speed);
        }

        /// Lay out the next timetable: (pulling out of the halt,) the lines of this phase, and pulling in again.
        void PlanLines(Player pl, bool fromHalt, float firstWarn)
        {
            foreach (var r in plan) EndRail(r);
            plan.RemoveAll(r => r.gone > 1.2f);
            planIdx = plan.Count;
            var box = ArenaBox;
            float speed = def.speed * (phase >= 3 ? 1.22f : 1f);
            var fresh = new List<Rail>();
            if (fromHalt)
            {
                Vec2 gate = new Vec2(faceLeft ? box.x - 6f : box.Right + 6f, halt.y);
                var dep = MakeRail(pos, gate, 2, speed);
                dep.wait = 0.75f;
                fresh.Add(dep);
            }
            Vec2 p = pl != null ? pl.pos : halt;
            float px = Mth.Clamp(p.x, box.x + 34f, box.Right - 34f), py = Mth.Clamp(p.y - 2f, box.y + 40f, box.Bottom - 30f);
            if (phase <= 1)
            {
                var r = g.Rnd.Chance(0.5f) ? Across(py, g.Rnd.Chance(0.5f), speed) : Down(px, g.Rnd.Chance(0.5f), speed);
                r.wait = Wait(firstWarn);
                fresh.Add(r);
            }
            else if (phase == 2)
            {
                // a level crossing, with the player standing on it
                var h = Across(py, g.Rnd.Chance(0.5f), speed);
                var d = Down(px, g.Rnd.Chance(0.5f), speed);
                bool hFirst = g.Rnd.Chance(0.5f);
                var first = hFirst ? h : d;
                var second = hFirst ? d : h;
                first.wait = Wait(firstWarn);
                second.wait = 0.45f;
                fresh.Add(first);
                fresh.Add(second);
            }
            else
            {
                // the switchback: across, back along the slope, across again; the slope passes through the player
                bool fromLeft = g.Rnd.Chance(0.5f), topFirst = g.Rnd.Chance(0.5f);
                const float drop = 168f;
                float w = box.w + 12f;
                // the slope runs from the end of the first line to the start of the third
                float x0 = fromLeft ? box.Right + 6f : box.x - 6f;
                float t = Mth.Clamp(Math.Abs(px - x0) / w, 0f, 1f);
                float y1 = topFirst ? py - drop * t : py + drop * t;
                float lo = box.y + 44f, hi = box.Bottom - 30f;
                if (topFirst) y1 = Mth.Clamp(y1, lo, hi - drop);
                else y1 = Mth.Clamp(y1, lo + drop, hi);
                float y3 = topFirst ? y1 + drop : y1 - drop;
                var r1 = Across(y1, fromLeft, speed);
                var r3 = Across(y3, fromLeft, speed);
                var r2 = MakeRail(r1.b, r3.a, 0, speed);
                r1.wait = Wait(firstWarn);
                r2.wait = 0.3f;
                r3.wait = 0.3f;
                fresh.Add(r1);
                fresh.Add(r2);
                fresh.Add(r3);
            }
            fresh.Add(ArriveRail(speed));
            // mark them all now; each knows how long it will be until its turn
            float lead = 0f;
            int n = 0;
            foreach (var r in fresh)
            {
                r.lead = lead;
                r.warn = lead + r.wait;
                lead += r.wait + (r.len + TrainLen(r.dir)) / Math.Max(60f, r.speed) * (r.kind == 0 ? 1f : 1.5f);
                if (r.kind == 0) r.number = ++n;
                if (r.kind != 1) Mark(r);
                plan.Add(r);
            }
            if (n <= 1)
                foreach (var r in fresh) r.number = 0;
            shed = 0;
            shedT = 0f;
            cur = null;
        }

        Rail ArriveRail(float speed)
        {
            var box = ArenaBox;
            bool fromLeft = nextFromLeft;
            Vec2 gate = new Vec2(fromLeft ? box.x - 6f : box.Right + 6f, halt.y);
            Vec2 stop = halt + new Vec2(fromLeft ? 120f : -120f, 0);
            var r = MakeRail(gate, stop, 1, speed);
            r.wait = Wait(1.25f);
            return r;
        }

        /// Show a line: the bot and the player are both told it is not ground to stand on.
        void Mark(Rail r)
        {
            if (r.zone != null) return;
            if (r.shown > 0.05f)
            {
                // marked when its turn came, not with the rest: its warning starts now
                r.shown = 0f;
                r.warn = Math.Max(0.2f, r.wait);
            }
            Vec2 end = r.kind == 1 ? r.b + r.dir * 46f : r.b;
            r.zone = map.zones.Add(new Zone
            {
                shape = ZoneShape.Line, pos = r.a, to = end, width = LaneW, warn = 9999f, live = 0.1f,
                damage = 1f, quiet = true, color = Signal, tag = "boss",
            });
        }

        void EndRail(Rail r)
        {
            if (r.done) return;
            r.done = true;
            if (r.zone != null) r.zone.done = true;
            r.zone = null;
        }

        /// A line is drawn from the moment it is marked until its track has faded.
        static bool Shown(Rail r) => r.zone != null || r.entered;

        Rail Pending() => planIdx < plan.Count ? plan[planIdx] : null;

        bool AnyLineMarked()
        {
            foreach (var r in plan)
                if (!r.done && r.zone != null) return true;
            return false;
        }

        // ------------------------------------------------------------ the fight

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            if (announce != 0)
            {
                int p = announce;
                announce = 0;
                if (p == 2)
                {
                    g.Toast("Switchback doubles the timetable. Two lines cross where you stand, and the freight is coming loose.");
                    Say("CROSSING");
                }
                else if (p == 3)
                {
                    g.Toast("Switchback runs express: three lines, one after another, and the whistle carries. The levers still work.");
                    Say("EXPRESS");
                }
                Shake(5f);
            }
            for (int i = 0; i < 2; i++) leverCd[i] = Math.Max(0f, leverCd[i] - dt);
            foreach (var r in plan)
            {
                if (r.done) r.gone += dt;
                else r.shown += dt;
            }
            steamT = Math.Max(0f, steamT - dt);
            StepPuffs(dt);
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                m.t -= dt;
                if (m.t <= 0f) marks.RemoveAt(i);
                else marks[i] = m;
            }
            for (int i = tossed.Count - 1; i >= 0; i--)
            {
                tossed[i].t += dt;
                if (tossed[i].t >= tossed[i].dur) tossed.RemoveAt(i);
            }
            crates.RemoveAll(c => c.removed);
            UpdateFurniture(dt);
            if (mode == Mode.Halt || mode == Mode.Derailed) KeepClear(map.player);
        }

        /// Signals flash and the bell rings while a line is marked; levers show whether they will work.
        void UpdateFurniture(float dt)
        {
            bool marked = AnyLineMarked();
            signalT += dt;
            int fr = marked ? 1 + (int)(signalT * 3.6f) % 2 : 0;
            foreach (var p in posts)
                if (!p.removed) p.frame = fr;
            if (marked && cur == null)
            {
                bellT -= dt;
                if (bellT <= 0f)
                {
                    bellT = 0.28f;
                    bellHigh = !bellHigh;
                    g.Sfx("coin", bellHigh ? 1.5f : 1.25f, -10f);
                }
            }
            bool can = Switchable() != null;
            for (int i = 0; i < 2; i++)
            {
                var lv = levers[i];
                if (lv == null || lv.removed) continue;
                bool ready = leverCd[i] <= 0f;
                lv.frame = (leverSide[i] ? 1 : 0) + (ready ? 0 : 2);
                lv.light = ready && can ? Teal.WithA(0.55f + 0.25f * MathF.Sin(clock * 9f)) : Rgba.Clear;
            }
            if (can && hints > 0 && derails == 0)
            {
                hintT -= dt;
                if (hintT <= 0f)
                {
                    hintT = 2.4f;
                    hints--;
                    for (int i = 0; i < 2; i++)
                        if (leverCd[i] <= 0f) map.bullets.Text(levers[i].pos + new Vec2(0, -40f), "Throw the points!", Gold);
                }
            }
            if (tower != null && !tower.removed) tower.frame = mode == Mode.Halt ? 1 : 0;
        }

        protected override void Fight(float dt, Player pl)
        {
            switch (mode)
            {
                case Mode.Lines: StepLines(dt, pl); break;
                case Mode.Halt: StepHalt(dt, pl); break;
                case Mode.Rerail:
                    stateT -= dt;
                    fade = Mth.Clamp(stateT / 0.8f, 0f, 1f);
                    if (stateT <= 0f)
                    {
                        // back on the rails, and on with what is left of the timetable
                        SetPresent(false);
                        fade = 1f;
                        mode = Mode.Lines;
                        cur = null;
                        while (planIdx < plan.Count && plan[planIdx].done) planIdx++;
                        if (planIdx >= plan.Count)
                        {
                            var arr = ArriveRail(def.speed);
                            arr.warn = arr.wait;
                            plan.Add(arr);
                            Mark(arr);
                        }
                        else
                        {
                            var next = plan[planIdx];
                            next.wait = Math.Max(next.wait, Wait(1.1f));
                            if (next.zone != null)
                            {
                                next.shown = 0f;
                                next.warn = next.wait;
                            }
                        }
                    }
                    break;
            }
        }

        void StepLines(float dt, Player pl)
        {
            if (cur == null)
            {
                var r = Pending();
                if (r == null)
                {
                    PlanLines(pl, false, 1.6f);
                    return;
                }
                if (r.zone == null && !r.done) Mark(r);
                // it waits beyond the gate it will come through
                if (r.kind != 2)
                {
                    pos = r.a;
                    Face(r.dir);
                }
                else if (winding != "whistle")
                {
                    winding = "whistle";
                    if (spr != null) spr.Play("whistle", true);
                    g.Sfx("roar", 1.9f, -5f);
                    Puffs(StackTop(), 5, false);
                }
                r.wait -= dt;
                if (r.wait > 0f) return;
                Enter(r);
            }
            Run(dt, pl);
        }

        void Enter(Rail r)
        {
            cur = r;
            r.entered = true;
            runHit = false;
            shed = 0;
            shedT = 0.1f;
            winding = "";
            float k = Short(r.dir);
            if (r.kind == 2)
            {
                // pulling out: it stops being solid the moment it moves
                s = 0f;
                v = 30f;
                SetPresent(false);
                SetParts(false);
                g.Sfx("gate", 0.8f, -3f);
            }
            else
            {
                s = -CarHalf[0] * k - 6f;
                v = r.speed;
                g.Sfx("gate", 1.1f, -2f);
                g.Sfx("roar", 1.6f, -8f);
                Shake(3f);
            }
            if (spr != null) spr.Play("run", true);
        }

        void Run(float dt, Player pl)
        {
            var r = cur;
            float k = Short(r.dir);
            if (r.kind == 2) v = Math.Min(r.speed, v + 520f * dt);
            else if (r.kind == 1)
            {
                float left = r.len - s;
                v = Mth.Clamp(36f + left * 3.1f, 36f, r.speed);
                if (spr != null) spr.Play(left < 190f ? "brake" : "run");
                if (left < 190f && g.Rnd.Chance(0.5f)) map.bullets.SparkAt(pos + new Vec2(g.Rnd.Range(-34f, 34f), 5f), Gold, 1);
            }
            s += v * dt;
            pos = r.a + r.dir * s;
            Face(r.dir);

            // smoke, and the rumble
            smokeT -= dt;
            if (smokeT <= 0f && InCut(pos))
            {
                smokeT = 0.07f;
                Puffs(StackTop(), 1, phase >= 3);
            }
            if (InCut(pos)) Shake(1.6f);

            // whoever is on the line when it comes through
            if (v > 90f)
            {
                Vec2 feet = pl.pos + new Vec2(0, -2f);
                Vec2 side = r.dir.Orthogonal();
                for (int i = 0; i < Cars; i++)
                {
                    float si = s - CarOff[i] * k;
                    if (!OnLine(r, si, CarHalf[i] * k)) continue;
                    Vec2 c = r.a + r.dir * si;
                    Vec2 rel = feet - c;
                    float along = rel.Dot(r.dir), across = rel.Dot(side);
                    if (Math.Abs(along) < CarHalf[i] * k + 3f && Math.Abs(across) < HalfTrack + 2f)
                    {
                        Vec2 away = side * (across >= 0f ? 1f : -1f);
                        if (!runHit && pl.invuln <= 0f)
                        {
                            runHit = true;
                            pl.TakeDamage(Dmg(def.damage), new HitInfo { hasDir = true, dir = (away + r.dir * 0.5f).Normalized() });
                            map.bullets.SparkAt(feet, Bone, 14);
                            Shake(7f);
                        }
                        pl.drift += away * 230f;
                    }
                    // freight left on the line does not survive it
                    for (int ci = crates.Count - 1; ci >= 0; ci--)
                    {
                        var cr = crates[ci];
                        if (cr.removed) continue;
                        Vec2 cRel = cr.pos - c;
                        if (Math.Abs(cRel.Dot(r.dir)) < CarHalf[i] * k + 8f && Math.Abs(cRel.Dot(side)) < HalfTrack + 7f) Smash(cr);
                    }
                }
            }

            // steam off the cylinders: a wake to both sides of the line, slow enough to walk away from
            if (r.kind == 0 && s > 10f && s < r.len - 10f)
            {
                wakeT -= dt;
                if (wakeT <= 0f)
                {
                    wakeT = 0.12f;
                    Vec2 sd = r.dir.Orthogonal();
                    foreach (float sg in new[] { -1f, 1f })
                        Shoot(pos + sd * (sg * 15f), (sd * sg + r.dir * 0.3f).Normalized(), 76f, 7f, 110f, Bone, 2f);
                }
            }
            if (r.kind == 0 && phase >= 2) Shed(dt, r, k, pl);
            if (r.kind == 0 && phase >= 3 && !r.whistled && r.number == 2 && s > r.len * 0.5f)
            {
                r.whistled = true;
                WhistleRing(pos + new Vec2(0, -8f));
            }

            // the buffers
            if (r.switched && s >= r.bufferS - CarHalf[0] * k)
            {
                Derail(r);
                return;
            }
            if (r.kind == 1)
            {
                if (r.len - s <= 1.5f) Park(r);
                return;
            }
            float tail = s - (CarOff[Cars - 1] + CarHalf[Cars - 1]) * k;
            if (tail > r.len + 4f)
            {
                EndRail(r);
                cur = null;
                planIdx++;
            }
        }

        bool InCut(Vec2 p) => ArenaBox.Grow(10f).Contains(p);

        /// Is a wagon at `si` along the line inside the cut yet (or still)?
        static bool OnLine(Rail r, float si, float half)
        {
            if (r.kind != 2 && si < -half) return false;
            if (r.kind != 1 && si > r.len + half) return false;
            return true;
        }

        void Park(Rail r)
        {
            EndRail(r);
            cur = null;
            planIdx = plan.Count;
            faceLeft = r.dir.x < 0f;
            nextFromLeft = !nextFromLeft;
            pointsLocked = false;
            mode = Mode.Halt;
            v = 0f;
            Teleport(r.b);
            SetPresent(true);
            SetParts(true);
            if (spr != null)
            {
                spr.flip = faceLeft;
                spr.Play("idle", true);
            }
            facing = faceLeft ? Vec2.Left : Vec2.Right;
            haltT = (phase == 1 ? 7.6f : phase == 2 ? 7.0f : 6.4f) * haltScale;
            haltScale = 1f;
            attackIdx = 0;
            attackT = phase == 1 ? 0.7f : 0.8f;
            winding = "";
            steamT = 0.5f;
            g.Sfx("break", 1.3f, -8f);
            Puffs(pos + new Vec2(faceLeft ? -24f : 24f, -4f), 6, false);
            // whatever was left on the roadbed
            for (int i = crates.Count - 1; i >= 0; i--)
            {
                var c = crates[i];
                if (c.removed) continue;
                float dx = (c.pos.x - pos.x) * (faceLeft ? -1f : 1f);
                if (Math.Abs(c.pos.y - pos.y) < 22f && dx > -300f && dx < 60f) Smash(c);
            }
            if (!taughtHalt)
            {
                taughtHalt = true;
                Say("It stops for water. Shoot it now!");
                g.Toast("Switchback can only be hurt while it stands at the halt. While a line is marked, a lever throws the points.");
            }
        }

        static readonly string[][] HaltPlan =
        {
            new[] { "cough", "vent", "cough" },
            new[] { "cough", "vent", "cough" },
            new[] { "cough", "whistle", "vent", "whistle" },
        };

        void StepHalt(float dt, Player pl)
        {
            haltT -= dt;
            if (winding != "")
            {
                windT -= dt;
                if (windT <= 0f) Loose(pl);
            }
            else if (ventBursts > 0)
            {
                ventBurstT -= dt;
                if (ventBurstT <= 0f) VentBurst(pl);
            }
            else
            {
                attackT -= dt;
                var seq = HaltPlan[Mth.Clamp(phase, 1, 3) - 1];
                if (attackT <= 0f && attackIdx < seq.Length && haltT > 1.1f)
                {
                    winding = seq[attackIdx++];
                    windT = Wait(0.62f);
                    if (spr != null) spr.Play(winding, true);
                    if (winding == "whistle") g.Sfx("roar", 1.9f, -5f);
                    else if (winding == "vent") g.Sfx("reload", 0.6f, -4f);
                    else g.Sfx("spit", 0.6f, -3f);
                }
                else if (haltT <= 0f)
                {
                    PlanLines(pl, true, phase == 1 ? 1.7f : phase == 2 ? 1.8f : 1.5f);
                    mode = Mode.Lines;
                }
            }
            smokeT -= dt;
            if (smokeT <= 0f)
            {
                smokeT = 0.5f;
                Puffs(StackTop(), 1, phase >= 3);
            }
        }

        /// The wind-up is over: the attack goes off.
        void Loose(Player pl)
        {
            string what = winding;
            winding = "";
            attackT = phase == 1 ? 1.5f : phase == 2 ? 1.5f : 1.15f;
            if (what == "vent")
            {
                ventBursts = phase == 1 ? 10 : 14;
                ventBurstT = 0f;
                VentBurst(pl);
            }
            else if (what == "cough")
            {
                int n = 2 + phase;
                Vec2 lead = pl.pos;
                for (int i = 0; i < n; i++)
                {
                    Vec2 at = i == 0 ? lead : lead + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(34f, 78f);
                    at = ClampToArena(at, 14f);
                    var z = Blast(at, 24f, 0.95f + 0.12f * i, 20f, Teal);
                    z.onFire = zz =>
                    {
                        map.bullets.SparkAt(zz.pos, Teal, 12);
                        Shake(2f);
                    };
                }
                // and one or two live cinders that drift after whoever they were coughed at, gathering speed
                int embers = phase == 1 ? 1 : 2;
                for (int i = 0; i < embers; i++)
                {
                    Vec2 d = ToPlayer(pl).Normalized().Rotated((i == 0 ? 0.7f : -0.7f) * (g.Rnd.Chance(0.5f) ? 1f : -1f));
                    ShootEx(new Bullets.Shot { pos = BodyCenter() + new Vec2(0, -14f) + d * 24f, vel = d * 64f, dmg = 9f, left = 400f, color = Teal, radius = 3f, homing = 1.5f, accel = 0.22f });
                }
                g.Sfx("shotgun", 0.55f, -3f);
                map.bullets.SparkAt(StackTop(), Teal, 16);
                Puffs(StackTop(), 4, true);
                if (spr != null) spr.Play("idle");
            }
            else if (what == "whistle")
            {
                WhistleRing(BodyCenter());
                if (spr != null) spr.Play("idle");
            }
        }

        /// Steam from the cylinder cocks: a jet to each side of the track that sweeps along it.
        void VentBurst(Player pl)
        {
            int total = phase == 1 ? 10 : 14;
            int j = total - ventBursts;
            ventBursts--;
            ventBurstT = 0.13f;
            steamT = 0.3f;
            float dx = faceLeft ? -1f : 1f;
            Vec2 cyl = pos + new Vec2(22f * dx, -6f);
            float t = total <= 1 ? 0f : (float)j / (total - 1);
            float u = phase == 1 ? t : (t < 0.5f ? t * 2f : 2f - t * 2f);
            float sweep = Mth.Lerp(-0.72f, 0.72f, u) * (ventFlip ? -1f : 1f);
            ventAngle = sweep;
            if (j == 0)
            {
                // the jet on the player's side swings across where they stand; the other swings square to the track
                Vec2 to = pl.Center() - cyl;
                ventSide = to.y >= 0f ? 1f : -1f;
                ventLean = Mth.Clamp(new Vec2(0, ventSide).AngleTo(to.Normalized()), -1.1f, 1.1f);
            }
            foreach (float sy in new[] { -1f, 1f })
            {
                Vec2 dir = sy == ventSide ? new Vec2(0, sy).Rotated(ventLean + sweep * 1.2f) : new Vec2(0, sy).Rotated(sweep * sy * dx);
                for (int i = 0; i < 2; i++)
                {
                    Vec2 d = dir.Rotated((i - 0.5f) * 0.16f);
                    Shoot(cyl + new Vec2(0, 5f * sy) + d * 12f, d, 92f + 12f * i, 9f, 240f, Bone, 3f);
                }
            }
            if (j % 3 == 0) g.Sfx("spit", 1.5f, -6f);
            if (ventBursts <= 0)
            {
                ventFlip = !ventFlip;
                if (spr != null) spr.Play("idle");
            }
        }

        void WhistleRing(Vec2 at)
        {
            float gap = g.Rnd.Float() * Mth.Tau;
            Wave(at, 18f, 122f, 2.5f, 15f, Bone, gap, 1.15f);
            g.Sfx("roar", 2.1f, -3f);
            Shake(3f);
            Puffs(StackTop() + new Vec2(faceLeft ? 8f : -8f, 8f), 4, false);
        }

        /// Crates and barrels thrown clear of the freight wagon, toward the side the player is on.
        void Shed(float dt, Rail r, float k, Player pl)
        {
            if (shed >= 3) return;
            float si = s - CarOff[2] * k;
            if (si < 30f || si > r.len - 30f) return;
            shedT -= dt;
            if (shedT > 0f) return;
            shedT = 0.34f;
            Vec2 c = r.a + r.dir * si;
            Vec2 side = r.dir.Orthogonal();
            float where = (pl.pos - c).Dot(side);
            float sign = Math.Abs(where) < 6f ? (g.Rnd.Chance(0.5f) ? 1f : -1f) : (where > 0f ? 1f : -1f);
            if (shed % 3 == 2) sign = -sign;
            Vec2 to = c + r.dir * (v * 0.3f) + side * (sign * g.Rnd.Range(40f, 104f));
            // the crates are thrown at the player, if they are in reach; the barrel goes wide
            Vec2 want = pl.pos - c;
            if (shed != 1 && Math.Abs(want.Dot(side)) > 34f && want.Length() < 180f) to = pl.pos + new Vec2(g.Rnd.Range(-8f, 8f), g.Rnd.Range(-8f, 8f));
            to = ClampToArena(to, 16f);
            bool barrel = shed % 2 == 1;
            shed++;
            float fly = Wait(0.8f);
            tossed.Add(new Toss { from = c + new Vec2(0, -22f), to = to, dur = fly, barrel = barrel });
            var z = Blast(to, 19f, 0.8f, 16f, barrel ? Teal : Bone);
            z.onFire = zz => { Vec2 at = zz.pos; map.Defer(() => Land(at, barrel)); };
        }

        void Land(Vec2 at, bool barrel)
        {
            if (dead || dying) return;
            g.Sfx("break", 1.2f, -6f);
            if (barrel)
            {
                map.bullets.SparkAt(at, Teal, 14);
                Pool(at, 22f, 3.6f, 11f, Teal, 0.75f, 0.05f);
                return;
            }
            // a crate bursts its bands, then stands where it fell
            map.bullets.SparkAt(at, Wood, 10);
            float o = g.Rnd.Float() * Mth.Tau;
            for (int i = 0; i < 12; i++)
            {
                Vec2 d = Vec2.FromAngle(o + Mth.Tau * i / 12f);
                Shoot(at + d * 8f, d, 84f, 8f, 140f, Bone, 2f);
            }
            while (crates.Count >= MaxCrates)
            {
                var old = crates[0];
                crates.RemoveAt(0);
                if (!old.removed) old.Remove();
            }
            var ob = new Obstacle("switchback_crate") { w = 15f, h = 9f, footY = -5f, hp = 34f, chip = Wood, frame = g.Rnd.Chance(0.4f) ? 1 : 0 };
            ob.onBreak = b => AddMark(b.pos);
            crates.Add(Spawn(ob, at));
        }

        void Smash(Obstacle c)
        {
            map.bullets.SparkAt(c.pos + new Vec2(0, -6f), Wood, 14);
            AddMark(c.pos);
            crates.Remove(c);
            c.Remove();
            g.Sfx("break", 1.4f, -8f);
        }

        void AddMark(Vec2 at)
        {
            if (marks.Count >= 8) marks.RemoveAt(0);
            marks.Add(new Scrap { pos = at, t = 9f, flip = ((int)at.x & 1) == 0 });
        }

        // ------------------------------------------------------------ the points

        /// The line a lever would act on now: the next one due, or the one being run if the train still has room to stop being surprised.
        Rail Switchable()
        {
            if (mode != Mode.Lines && mode != Mode.Derailed && mode != Mode.Rerail) return null;
            if (pointsLocked) return null;
            for (int i = planIdx; i < plan.Count; i++)
            {
                var r = plan[i];
                // only a run can be switched: the road into the halt and out of it has no points
                if (r.done || r.kind != 0 || r.switched || !Shown(r)) continue;
                float at = BufferAt(r);
                if (r == cur && s > at - CarHalf[0] * Short(r.dir) - 90f) continue;
                return r;
            }
            return null;
        }

        static float BufferAt(Rail r) => r.len * 0.6f;

        void UseLever(int i)
        {
            var lv = levers[i];
            if (lv == null || lv.removed || !active || dying) return;
            Vec2 at = lv.pos + new Vec2(0, -40f);
            if (leverCd[i] > 0f)
            {
                map.bullets.Text(at, "The points are still settling.", Rgba.Hex("b7a693"));
                g.Sfx("empty", 1f, -4f);
                return;
            }
            var r = Switchable();
            if (r == null)
            {
                string why = pointsLocked ? "The points are set. They lock until it has made its stop."
                    : mode == Mode.Lines && cur != null && cur.kind == 0 ? "Too late. It is already past the points."
                    : "No line is marked that the points can change.";
                map.bullets.Text(at, why, Rgba.Hex("b7a693"));
                g.Sfx("empty", 1f, -4f);
                return;
            }
            leverCd[i] = 10f;
            leverSide[i] = !leverSide[i];
            r.switched = true;
            pointsLocked = true;
            r.bufferS = BufferAt(r);
            if (r.zone != null) r.zone.to = r.a + r.dir * (r.bufferS + 18f);
            g.Sfx("gate", 1.6f, 0f);
            g.Sfx("coin", 0.8f, -2f);
            map.bullets.Text(at, "POINTS THROWN", Gold);
            map.bullets.SparkAt(r.a + r.dir * r.bufferS, Gold, 16);
            hints = 0;
        }

        void Derail(Rail r)
        {
            PileUp(r);
            // this line is over. The rest of the timetable still stands: it is running late, not cancelled
            EndRail(r);
            float lead = 4f + 0.8f + Wait(1.1f);
            for (int i = planIdx + 1; i < plan.Count; i++)
            {
                var x = plan[i];
                if (x.done) continue;
                x.shown = 0f;
                x.warn = lead;
                lead += (x.len + TrainLen(x.dir)) / Math.Max(60f, x.speed) + 0.4f;
            }
            cur = null;
            v = 0f;
            derails++;
            mode = Mode.Derailed;
            // the engine leaves the rails and ends up on its side of the line, in the cut
            Vec2 at = r.a + r.dir * r.bufferS;
            Vec2 rest;
            if (wreckView == 0) rest = at + r.dir * 26f + new Vec2(0, 12f);
            else
            {
                // off a line that runs up the screen it goes over toward the middle of the cut
                float toMid = at.x > halt.x ? -1f : 1f;
                rest = at + new Vec2(toMid * 54f, r.dir.y * 10f + 8f);
            }
            rest = ClampToArena(rest, 46f);
            faceLeft = wreckView == 0 ? r.dir.x < 0f : rest.x < at.x;
            Teleport(rest);
            SetPresent(true);
            if (spr != null)
            {
                spr.flip = faceLeft;
                spr.Play("derail", true);
            }
            facing = faceLeft ? Vec2.Left : Vec2.Right;
            map.bullets.SparkAt(rest + new Vec2(0, -20f), Gold, 40);
            map.bullets.SparkAt(rest + new Vec2(0, -10f), Bone, 30);
            Puffs(rest + new Vec2(0, -30f), 8, false);
            Shake(9f);
            g.Sfx("kill", 0.7f);
            haltScale = 0.75f;
            wreck = r.a + r.dir * r.bufferS;
            Stun(4f, "DERAILED: it is off the rails!");
        }

        /// The wagons run up behind the engine and slew across the line.
        void PileUp(Rail r)
        {
            float k = Short(r.dir);
            wreckDir = r.dir;
            wreckView = ViewOf(r.dir);
            Vec2 side = r.dir.Orthogonal();
            for (int i = 1; i < Cars; i++)
            {
                float si = s - (CarOff[i] - 9f * i) * k;
                float sl = (i % 2 == 0 ? 1f : -1f) * (3f + 2f * i);
                wreckCar[i] = r.a + r.dir * si + side * sl;
                wreckRot[i] = wreckView == 0 ? sl * 0.012f : 0f;
                if (!OnLine(r, si, CarHalf[i] * k) || !ArenaBox.Contains(wreckCar[i])) wreckCar[i] = new Vec2(float.NaN, 0);
            }
        }

        protected override void OnStunEnd()
        {
            if (mode == Mode.Derailed)
            {
                mode = Mode.Rerail;
                stateT = 0.8f;
                state = "rerail";
                if (spr != null) spr.Play("idle", true);
                Say("It finds the line again");
                g.Sfx("roar", 1.5f, -6f);
                return;
            }
            state = "halt";
            if (spr != null && mode == Mode.Halt) spr.Play("idle", true);
            winding = "";
            attackT = Math.Max(attackT, 0.6f);
        }

        protected override void OnStunned()
        {
            // a wind-up that was broken off does not go off later
            winding = "";
            ventBursts = 0;
            if (mode == Mode.Halt && spr != null) spr.Play("hit", true);
        }

        protected override void OnPhase(int p)
        {
            announce = p;
            // it cuts the stop short and takes up the new timetable
            if (mode == Mode.Halt)
            {
                haltT = Mth.Clamp(haltT, 2.4f, 3.4f);
                attackIdx = 0;
                attackT = Math.Min(attackT, 0.35f);
            }
        }

        /// The halted train is solid: nobody stays standing inside it.
        void KeepClear(Player pl)
        {
            if (pl == null || pl.dead || mode != Mode.Halt) return;
            float dx = (pl.pos.x - pos.x) * (faceLeft ? -1f : 1f);
            float dy = pl.pos.y - (pos.y - 4f);
            if (dx > -296f && dx < 56f && Math.Abs(dy) < 13f) pl.drift += new Vec2(0, dy >= 0f ? 150f : -150f);
        }

        public override Vec2 CameraLean(Player pl)
        {
            Vec2 focus = BodyCenter();
            if (mode == Mode.Lines)
            {
                var r = cur ?? Pending();
                focus = r != null ? (cur != null ? (r.a + r.b) * 0.5f : r.a.Lerp(r.b, 0.25f)) : halt;
            }
            Vec2 d = (focus - pl.pos) * 0.2f;
            float len = d.Length();
            return len > 36f ? d * (36f / len) : d;
        }

        protected override void OnDying()
        {
            dead = true;
            derailedAtDeath = mode == Mode.Derailed || mode == Mode.Rerail;
            bool standing = mode == Mode.Lines && cur == null && Pending() != null && Pending().kind == 2;
            if (mode == Mode.Lines && !standing)
            {
                // something that was still burning in it finished it on the line: it comes off where it is
                derailedAtDeath = true;
                wreck = new Vec2(float.NaN, 0);
                if (cur != null)
                {
                    PileUp(cur);
                    faceLeft = cur.dir.x < 0f;
                }
                else
                    for (int i = 1; i < Cars; i++) wreckCar[i] = new Vec2(float.NaN, 0);
                pos = ClampToArena(pos, 56f);
            }
            foreach (var r in plan) EndRail(r);
            cur = null;
            tossed.Clear();
            for (int i = 0; i < 2; i++)
                if (levers[i] != null && !levers[i].removed)
                {
                    levers[i].interactable = false;
                    levers[i].light = Rgba.Clear;
                    levers[i].frame = (leverSide[i] ? 1 : 0) + 2;
                }
            foreach (var p in posts)
                if (!p.removed) p.frame = 0;
            if (tower != null && !tower.removed) tower.frame = 0;
            if (spr != null) spr.flip = faceLeft;
            Puffs(StackTop(), 8, true);
        }

        public override void OnDefeated()
        {
            string id = faceLeft && g.Art.HasProp("switchback_remains_l") ? "switchback_remains_l" : "switchback_remains";
            if (g.Art.HasProp(id)) map.AddPropAt("remains", pos, new PropData { pid = id });
        }

        protected override void DyingTick(float dt)
        {
            fade = Math.Max(0f, fade - dt / 1.3f);
            StepPuffs(dt);
            foreach (var r in plan) r.gone += dt;
            if (g.Rnd.Chance(0.3f)) Puffs(StackTop() + new Vec2(g.Rnd.Range(-30f, 30f), g.Rnd.Range(0f, 30f)), 1, g.Rnd.Chance(0.5f));
        }

        // ------------------------------------------------------------ smoke

        Vec2 StackTop()
        {
            int view = mode == Mode.Lines && cur != null ? ViewOf(cur.dir) : 0;
            if (view == 1) return pos + new Vec2(0, -62f);
            if (view == 2) return pos + new Vec2(0, -96f);
            bool left = mode == Mode.Lines && cur != null ? cur.dir.x < 0f : faceLeft;
            return pos + new Vec2(left ? -28f : 28f, -72f);
        }

        void Puffs(Vec2 at, int n, bool teal)
        {
            for (int i = 0; i < n && puffs.Count < 70; i++)
                puffs.Add(new Puff
                {
                    pos = at + new Vec2(g.Rnd.Range(-3f, 3f), g.Rnd.Range(-2f, 2f)),
                    vel = new Vec2(g.Rnd.Range(-9f, 9f), g.Rnd.Range(-26f, -12f)),
                    life = g.Rnd.Range(0.9f, 1.5f), teal = teal && g.Rnd.Chance(0.6f),
                });
        }

        void StepPuffs(float dt)
        {
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.t += dt;
                p.pos += p.vel * dt;
                p.vel *= 1f - 1.2f * dt;
                if (p.t >= p.life) puffs.RemoveAt(i);
                else puffs[i] = p;
            }
        }

        // ------------------------------------------------------------ drawing

        void PropEx(RenderList r, string name, Vec2 at, int frame, bool flip, float rot, Rgba tint)
        {
            var p = g.Art.Prop(name);
            frame = Mth.Clamp(frame, 0, Math.Max(0, p.frames - 1));
            r.Add(new Quad
            {
                sheet = g.Art.Props, sx = p.x + p.w * frame, sy = p.y, sw = p.w, sh = p.h,
                x = MathF.Round(at.x), y = MathF.Round(at.y), px = flip ? p.w - p.ox : p.ox, py = p.oy, w = p.w, h = p.h,
                flipX = flip, rot = rot, tint = tint,
            });
        }

        void EngineSide(RenderList r, Vec2 at, bool flip, float rot, Rgba tint)
        {
            if (spr == null) return;
            var art = spr.art;
            if (!art.anims.TryGetValue(spr.name, out var a)) return;
            art.Cell(a.start + spr.Frame, out float sx, out float sy);
            float jx = stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;
            var q = new Quad
            {
                sheet = art.sheet, sx = sx, sy = sy, sw = art.frameW, sh = art.frameH,
                x = MathF.Round(at.x) + jx, y = MathF.Round(at.y), px = flip ? art.frameW - art.originX : art.originX, py = art.originY,
                w = art.frameW, h = art.frameH, flipX = flip, rot = rot, tint = tint,
            };
            if (flash > 0f || spr.flash > 0f) q.flash = new Rgba(1, 1, 1, 0.85f);
            r.Add(q);
        }

        void Shadow(RenderList r, Vec2 c, float hw, float hh, float alpha)
        {
            r.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = MathF.Round(c.x - hw), y = MathF.Round(c.y - hh), w = hw * 2f, h = hh * 2f, tint = new Rgba(1, 1, 1, alpha) });
        }

        /// One vehicle of the train at a ground point.
        void DrawCar(Frame f, int i, Vec2 c, int view, bool left, float rot, float alpha, bool bare)
        {
            var r = f.world;
            r.layer = Layers.Sorted;
            r.key = c.y + (view == 0 ? 0.01f * (Cars - i) : 0f);
            var tint = new Rgba(1, 1, 1, alpha);
            int wob = (int)(clock * 9f) % 2;
            if (view == 0)
            {
                Shadow(r, c + new Vec2(0, 5f), CarHalf[i] + 2f, 8f, alpha);
                if (i == 0) EngineSide(r, c, left, rot, tint);
                else PropEx(r, i == 2 && bare ? "switchback_wagon_bare" : CarSide[i], c, v > 40f ? wob : 0, left, rot, tint);
            }
            else
            {
                Shadow(r, c + new Vec2(0, 2f), 19f, CarHalf[i] * VScale + 5f, alpha);
                if (i == 0) PropEx(r, view == 1 ? "switchback_engine_down" : "switchback_engine_up", c, wob, false, 0f, tint);
                else PropEx(r, i == 2 && bare ? "switchback_wagon_bare_v" : CarVert[i], c, wob, false, 0f, tint);
            }
        }

        static float SideRot(Vec2 dir) => dir.x >= 0f ? MathF.Atan2(dir.y, dir.x) : MathF.Atan2(-dir.y, -dir.x);

        void DrawTrack(Frame f, Rail rl)
        {
            var r = f.world;
            float k = rl.done ? Mth.Clamp(1f - rl.gone / 0.9f, 0f, 1f) : 1f;
            if (k <= 0f || !Shown(rl)) return;
            float p = rl.entered || rl.done ? 1f : Mth.Clamp(rl.shown / Math.Max(0.2f, rl.warn), 0f, 1f);
            float end = rl.switched ? rl.bufferS : (rl.kind == 1 ? rl.len + 46f : rl.len);
            float shownTo = end * (rl.kind == 2 ? 1f : Mth.Clamp(p * 1.25f, 0f, 1f));
            Vec2 side = rl.dir.Orthogonal();
            r.layer = Layers.Decal;
            r.key = 0;
            // the warning: a lane with dotted edges, filling as its turn comes
            if (!rl.done)
            {
                float from = rl.entered ? Mth.Clamp(s + CarHalf[0] * Short(rl.dir), 0f, end) : 0f;
                if (end - from > 4f)
                {
                    Vec2 a = rl.a + rl.dir * from, b = rl.a + rl.dir * end;
                    bool blinkOn = (int)(clock * 10f) % 2 == 0;
                    r.Line(a, b, LaneW, Signal.WithA(0.13f));
                    if (!rl.entered) r.Line(a, b, Math.Max(1f, LaneW * p), Signal.WithA(0.16f + 0.2f * p));
                    else r.Line(a, b, LaneW, Signal.WithA(0.2f));
                    var edge = Signal.Lightened(0.4f).WithA(blinkOn ? 0.95f : 0.65f);
                    int n = Math.Max(2, (int)((end - from) / 12f));
                    for (int i = 0; i <= n; i++)
                    {
                        Vec2 m = a + rl.dir * ((end - from) * i / n);
                        Vec2 u = (m + side * (LaneW * 0.5f)).Round(), w = (m - side * (LaneW * 0.5f)).Round();
                        r.Rect(u.x - 1, u.y - 1, 2, 2, edge);
                        r.Rect(w.x - 1, w.y - 1, 2, 2, edge);
                    }
                }
            }
            // the track itself: sleepers first, then two rails of wrong light, laid from the gate it will come through
            var sleeper = Bone.Darkened(0.35f).WithA(0.55f * k);
            for (float d = 6f; d < shownTo; d += 11f)
            {
                Vec2 m = rl.a + rl.dir * d;
                r.Line(m - side * 10f, m + side * 10f, 3f, sleeper);
            }
            if (shownTo > 2f)
            {
                foreach (float o in new[] { -6.5f, 6.5f })
                {
                    Vec2 a = rl.a + side * o, b = rl.a + rl.dir * shownTo + side * o;
                    r.Line(a, b, 3f, Teal.Darkened(0.45f).WithA(0.85f * k));
                    r.Line(a - side * 0.5f, b - side * 0.5f, 1f, Teal.Lightened(0.35f).WithA(0.95f * k));
                }
            }
            r.layer = Layers.Sorted;
        }

        void DrawGates(Frame f, Rail rl)
        {
            var r = f.world;
            float k = rl.done ? Mth.Clamp(1f - rl.gone / 0.7f, 0f, 1f) : 1f;
            if (k <= 0f || !Shown(rl)) return;
            int view = ViewOf(rl.dir);
            float open = rl.entered || rl.done ? 1f : Mth.Clamp(rl.shown / Math.Max(0.2f, Math.Min(rl.warn, 0.9f)), 0f, 1f);
            int fr = open < 0.34f ? 0 : open < 0.67f ? 1 : 2 + (int)(clock * 8f) % 2;
            if (rl.done) fr = k > 0.5f ? 1 : 0;
            var tint = new Rgba(1, 1, 1, Mth.Clamp(0.35f + open, 0f, 1f) * k);
            r.layer = Layers.Sorted;
            for (int e = 0; e < 2; e++)
            {
                if (e == 0 && rl.kind == 2) continue;
                if (e == 1 && (rl.kind == 1 || rl.switched)) continue;
                Vec2 at = e == 0 ? rl.a : rl.b;
                if (view == 0)
                {
                    r.key = at.y + 14f;
                    PropEx(r, "switchback_gate_h", at + new Vec2(0, 12f), fr, false, 0f, tint);
                    f.Light(at + new Vec2(0, -18f), Teal, 44f, 0.5f * open * k);
                }
                else
                {
                    r.key = at.y + 2f;
                    PropEx(r, "switchback_gate_v", at + new Vec2(0, e == 0 == (view == 1) ? 6f : 2f), fr, false, 0f, tint);
                    f.Light(at + new Vec2(0, -24f), Teal, 52f, 0.5f * open * k);
                }
                if (e == 0 && rl.number > 0 && !rl.entered && !rl.done)
                {
                    r.layer = Layers.EntityUi;
                    r.key = 0;
                    Vec2 np = ClampToArena(at + rl.dir * (view == 0 ? 22f : 30f) + new Vec2(view == 0 ? 0f : 26f, view == 0 ? -46f : -4f), 10f);
                    r.Text(rl.number.ToString(), MathF.Round(np.x) - 2, MathF.Round(np.y), Gold);
                    r.layer = Layers.Sorted;
                }
            }
            if (rl.switched && !rl.done)
            {
                Vec2 at = rl.a + rl.dir * rl.bufferS;
                r.key = at.y + 1f;
                if (view == 0) PropEx(r, "switchback_buffer_h", at + new Vec2(0, 6f), 0, rl.dir.x > 0f, 0f, Rgba.White);
                else PropEx(r, "switchback_buffer_v", at + new Vec2(0, 4f), 0, false, 0f, Rgba.White);
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            var box = ArenaBox;

            foreach (var rl in plan)
            {
                DrawTrack(f, rl);
                DrawGates(f, rl);
            }

            // broken freight on the ground
            r.layer = Layers.Decal;
            r.key = 2;
            foreach (var m in marks) PropEx(r, "switchback_splinters", m.pos, 0, m.flip, 0f, new Rgba(1, 1, 1, Mth.Clamp(m.t / 2f, 0f, 1f)));
            r.layer = Layers.Sorted;

            bool bare = shed >= 3;
            if (mode == Mode.Lines && cur != null)
            {
                // on a line: every vehicle follows the engine along it
                var rl = cur;
                float k = Short(rl.dir);
                int view = ViewOf(rl.dir);
                bool left = rl.dir.x < 0f;
                float rot = view == 0 ? SideRot(rl.dir) : 0f;
                bool turned = Math.Abs(rot) > 0.01f;
                if (view == 0) r.SetClip(new RectF(box.x - 8f, box.y - 400f, box.w + 16f, box.h + 800f));
                else r.SetClip(new RectF(box.x - 400f, box.y - 58f, box.w + 800f, box.h + 58f + 12f));
                for (int i = Cars - 1; i >= 0; i--)
                {
                    float si = s - CarOff[i] * k;
                    if (!OnLine(rl, si, CarHalf[i] * k)) continue;
                    Vec2 c = rl.a + rl.dir * si;
                    float a = 0.86f;
                    if (turned)
                    {
                        // a turned picture cannot be cut at the fence: it comes out of the veil as it thickens
                        float inA = rl.kind == 2 ? 1f : Mth.Clamp((si + 10f) / 46f, 0f, 1f), inB = rl.kind == 1 ? 1f : Mth.Clamp((rl.len - si + 10f) / 46f, 0f, 1f);
                        a *= Math.Min(inA, inB);
                        if (a <= 0.02f) continue;
                    }
                    // the afterimages of something not quite here
                    if (v > 200f)
                    {
                        DrawCarGhost(f, i, c - rl.dir * 18f, view, left, rot, 0.11f * a, bare);
                        DrawCarGhost(f, i, c - rl.dir * 9f, view, left, rot, 0.24f * a, bare);
                    }
                    DrawCar(f, i, c, view, left, rot, a, bare);
                }
                r.ClearClip();
                if (InCut(pos))
                {
                    Vec2 lamp = view == 0 ? pos + new Vec2(left ? -46f : 46f, -46f) + new Vec2(0, (left ? -1f : 1f) * rot * 46f) : pos + new Vec2(0, view == 1 ? -44f : -70f);
                    f.Light(lamp, Bone, 60f, 0.7f);
                    f.Light(pos + new Vec2(0, -20f), Teal, 70f, phase >= 3 ? 0.6f : 0.3f);
                }
            }
            else if (mode == Mode.Halt || (mode == Mode.Lines && cur == null && Pending() != null && Pending().kind == 2))
            {
                // standing at the halt
                float dx = faceLeft ? -1f : 1f;
                // (when it dies standing here, the wagons go the way ghosts go and the engine stays)
                for (int i = Cars - 1; i >= 0; i--)
                    DrawCar(f, i, pos + new Vec2(-CarOff[i] * dx, 0), 0, faceLeft, 0f, dying && i > 0 ? fade : 1f, false);
                DrawSteam(f, dx);
                f.Light(pos + new Vec2(46f * dx, -46f), Bone, 54f, 0.6f);
                f.Light(pos + new Vec2(-40f * dx, -14f), Teal, 46f, (phase >= 3 ? 0.65f : 0.4f) + 0.1f * MathF.Sin(clock * 6f));
            }
            else if (mode == Mode.Derailed || mode == Mode.Rerail || dying)
            {
                // off the rails: the engine on its side of the line, the wagons run up behind it
                bool wrecked = mode == Mode.Derailed || mode == Mode.Rerail || (dying && derailedAtDeath);
                if (wrecked)
                {
                    for (int i = Cars - 1; i >= 1; i--)
                    {
                        if (float.IsNaN(wreckCar[i].x)) continue;
                        DrawCar(f, i, wreckCar[i], wreckView, wreckDir.x < 0f, wreckView == 0 ? SideRot(wreckDir) + wreckRot[i] : 0f, fade, bare);
                    }
                    r.layer = Layers.Sorted;
                    r.key = wreck.y + 1f;
                    float ba = dying ? fade : 1f;
                    if (float.IsNaN(wreck.x)) { }
                    else if (wreckView == 0) PropEx(r, "switchback_buffer_h", wreck + new Vec2(0, 6f), 0, wreckDir.x > 0f, 0.12f * (wreckDir.x > 0f ? 1f : -1f), new Rgba(1, 1, 1, ba));
                    else PropEx(r, "switchback_buffer_v", wreck + new Vec2(0, 4f), 0, false, 0f, new Rgba(1, 1, 1, ba));
                }
                else if (dying)
                {
                    float dx = faceLeft ? -1f : 1f;
                    for (int i = Cars - 1; i >= 1; i--)
                        DrawCar(f, i, pos + new Vec2(-CarOff[i] * dx, 0), 0, faceLeft, 0f, fade, false);
                }
                DrawCar(f, 0, pos, 0, faceLeft, 0f, dying ? 1f : fade, false);
                f.Light(pos + new Vec2(0, -24f), Teal, 60f, 0.5f * (dying ? fade : 1f));
            }

            // freight in the air
            foreach (var t in tossed)
            {
                float u = Mth.Clamp(t.t / t.dur, 0f, 1f);
                Vec2 g0 = t.from + new Vec2(0, 22f);
                Vec2 ground = g0.Lerp(t.to, u);
                float up = 22f * (1f - u) + MathF.Sin(u * Mth.Pi) * 34f;
                r.layer = Layers.Sorted;
                r.key = ground.y + 1f;
                r.Sprite(g.Art.Shadows, 0, 0, 12, 5, MathF.Round(ground.x), MathF.Round(ground.y), 6, 2);
                PropEx(r, t.barrel ? "switchback_barrel" : "switchback_crate", ground + new Vec2(0, -up), 0, false, u * 5f * (t.barrel ? 1f : -1f), Rgba.White);
            }

            // the live cinders glow
            foreach (var b in map.bullets.list)
                if (!b.fromPlayer && b.homing > 0f && b.left > 0f) f.Light(b.pos + new Vec2(0, Bullets.Height), Teal, 18f, 0.7f);

            // smoke over everything that stands on the ground
            r.layer = Layers.Fx;
            r.key = 0;
            foreach (var p in puffs)
            {
                float u = p.t / p.life;
                int fr = Mth.Clamp((int)(u * 5.2f), 0, 4);
                float a = u < 0.6f ? 0.9f : 0.9f * (1f - (u - 0.6f) / 0.4f);
                PropEx(r, "switchback_smoke", p.pos, fr, false, 0f, p.teal ? new Rgba(0.55f, 1f, 0.92f, a) : new Rgba(1, 1, 1, a));
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
            if (mode == Mode.Halt || mode == Mode.Derailed) DrawStun(f);
        }

        bool derailedAtDeath;

        void DrawCarGhost(Frame f, int i, Vec2 c, int view, bool left, float rot, float alpha, bool bare)
        {
            var r = f.world;
            r.layer = Layers.Sorted;
            r.key = c.y - 0.5f;
            var tint = new Rgba(0.6f, 1f, 0.95f, alpha);
            int wob = (int)(clock * 9f) % 2;
            if (view == 0)
            {
                if (i == 0) EngineSide(r, c, left, rot, tint);
                else PropEx(r, i == 2 && bare ? "switchback_wagon_bare" : CarSide[i], c, wob, left, rot, tint);
            }
            else if (i == 0) PropEx(r, view == 1 ? "switchback_engine_down" : "switchback_engine_up", c, wob, false, 0f, tint);
            else PropEx(r, i == 2 && bare ? "switchback_wagon_bare_v" : CarVert[i], c, wob, false, 0f, tint);
        }

        void DrawSteam(Frame f, float dx)
        {
            if (steamT <= 0f) return;
            var r = f.world;
            int fr = ventBursts > 0 ? 2 + (int)(clock * 12f) % 2 : Mth.Clamp((int)((0.3f - steamT) / 0.3f * 4f), 0, 3);
            Vec2 cyl = pos + new Vec2(22f * dx, -6f);
            r.layer = Layers.Sorted;
            foreach (float sy in new[] { -1f, 1f })
            {
                Vec2 dir = sy == ventSide ? new Vec2(0, sy).Rotated(ventLean + ventAngle * 1.2f) : new Vec2(0, sy).Rotated(ventAngle * sy * dx);
                r.key = pos.y + sy;
                PropEx(r, "switchback_steam", cyl + new Vec2(0, sy < 0f ? -8f : 6f), fr, false, dir.Angle(), Rgba.White);
            }
        }
    }
}
