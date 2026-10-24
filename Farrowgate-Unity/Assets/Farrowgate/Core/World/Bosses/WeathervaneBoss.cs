// The Weathervane, It Points at You (floor 4, Vane Hill).
//
// It never moves. A stone plinth in the middle of a bare hilltop carries an
// iron mast with wind cups, a crown of lightning rods and a rooster vane.
// The fight is wind and lightning, and one rule runs through all of it:
// never stand where it points.
//
//   * The vane swings round to point at the player (chevrons all over the
//     ground show the same direction, a whistle rises), then a gust carries
//     the player that way.
//   * Lightning falls on marked ground: crosses of lanes, a checkerboard.
//   * Whenever a strike lands, sparks leap off the plinth at the player and
//     the wind carries them: fast downwind, falling short upwind.
//   * The tower is armoured (a hit does a third). After every volley it
//     HOLDS THE CHARGE for four seconds: nothing gets through at all, and
//     one of the four grounding rods crackles. Hit that rod and the charge
//     runs to earth through the tower: GROUNDED, stunned for three seconds
//     at full damage, and every spark and ball of lightning goes out.
//
// Phase 1 "Gusts":  one gust at a time, blowing where the vane locked. Two
//                   crosses through the player. The rod that charges is one
//                   near the player.
// Phase 2 "Squall": while it blows the gust comes slowly round after the
//                   player. Lightning falls as a checkerboard, then as its
//                   other half, then as the crosses.
// Phase 3 "Storm":  the wind never stops, only turns. Ball lightning keeps
//                   coming off the crown; it is drawn to the player but the
//                   wind carries it, so to windward it never arrives. The
//                   charge now runs to the rod furthest downwind: the way to
//                   the opening is through the weather.
//
// Everything that tells the player something is drawn here rather than baked
// into the sheet: the vane (17 drawn angles, mirrored for the other half),
// the chains that swing downwind, the chevrons, the streaks, the bolts and
// the rain. Three small classes at the bottom belong to this boss alone: the
// grounding rod and the ball of lightning.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class WeathervaneBoss : BossBase
    {
        // ---- where things are on the sheet, relative to the ground point
        const float VaneH = 88f, CrownH = 78f;
        const float Armour = 0.34f;                // what an ordinary hit is worth
        const float ChargeSeconds = 4f, GroundSeconds = 3f;
        const float Cell = 58f, CellR = 26f;       // the checkerboard
        const int MaxOrbs = 9, MaxBolts = 64, MaxScorch = 16, Streaks = 44;

        readonly List<VaneRod> rods = new List<VaneRod>();
        readonly List<VaneOrb> orbs = new List<VaneOrb>();
        VaneRod liveRod, lastRod;

        // the wind
        float windAng = Mth.Pi * 0.5f;             // where it blows (and where the vane will point)
        float gust, gustWant;                      // strength now, and where it is heading (0..1)
        float turn, turnWant;                      // phase 3's steady turn
        float vaneAng = Mth.Pi * 0.5f;             // what the vane shows
        float whistleT, howlT;

        // the fight
        float st;                                  // seconds in the current state
        int step, cycle, orbN;
        float orbT;
        float idleFor = 1f, liveT, volleyEnd;
        int pending;                               // marked strikes that have not landed yet
        float pendingUntil, strikeT, hitT;
        bool struck;                               // a charged rod was hit (set from its TakeDamage, used in Tick)
        int shift;                                 // a phase began (set in OnPhase, used in Fight)
        int groundings;
        /// How often the player has earthed it: the rods stop spelling it out after the second time.
        public int Groundings => groundings;
        bool toldRod;
        float shrugT, armourT;

        // things only the picture needs
        struct Bolt { public Vec2 a, b; public float t; public int seed; public bool sky; }
        struct Scorch { public Vec2 pos; public float t; public bool small; }
        readonly List<Bolt> bolts = new List<Bolt>();
        readonly List<Scorch> scorches = new List<Scorch>();
        readonly Vec2[] streakPos = new Vec2[Streaks];
        readonly float[] streakLen = new float[Streaks];
        readonly Rng look = new Rng(4104);         // never the game's own dice: this only decorates
        float gustVis, storm, skyFlash, crownGlow, spinFree;
        bool streaksPlaced;
        float dieClock;                            // nothing here is stepped while it dies, so the picture runs off this
        const int ChainN = 44;
        readonly float[] chainX = new float[ChainN + 1], chainY = new float[ChainN + 1];

        public WeathervaneBoss()
        {
            bodyY = 5f;
            bodyR = 17f;
        }

        protected override float TextHeight => 116f;
        public Vec2 WindDir => Vec2.FromAngle(windAng);
        float WindSpeed => phase == 1 ? 66f : phase == 2 ? 74f : 64f;
        /// What the wind is doing to anything light, in units a second.
        public Vec2 WindVelocity => WindDir * (WindSpeed * gust);
        public float OrbDamage => Dmg(14f);

        // ------------------------------------------------------------ the hill

        protected override void OnStart()
        {
            // it stands in the middle of its field: wind and rods are the same from every side
            Teleport(ArenaCenter + new Vec2(0, 26));
        }

        /// Four grounding rods toward the corners, boundary stones round the
        /// rim, and old burns: a bare hilltop that has been struck before.
        public override void BuildArena()
        {
            Vec2 mid = ArenaCenter;
            foreach (var o in new[] { new Vec2(-200, -112), new Vec2(200, -112), new Vec2(-200, 116), new Vec2(200, 116) })
            {
                var rod = new VaneRod(this) { pos = (mid + o).Round(), tower = pos };
                map.AddNow(rod);
                rods.Add(rod);
            }
            var box = ArenaBox;
            for (int i = 0; i < 12; i++)
            {
                float a = Mth.Tau * (i + 0.5f) / 12f + (Mth.CellHash(i, 3) / 65535f - 0.5f) * 0.2f;
                Vec2 p = mid + new Vec2(MathF.Cos(a) * 268f, MathF.Sin(a) * 162f);
                if (MathF.Abs(p.x - box.Center.x) < 46f && p.y > pos.y) continue;       // leave the way in clear
                bool nearRod = false;
                foreach (var rod in rods) nearRod |= rod.pos.DistanceTo(p) < 44f;
                if (nearRod) continue;
                map.AddDecor("weathervane_stone_" + (Mth.CellHash(i, 5) % 3), p, Mth.CellHash(i, 7) % 2 == 0);
            }
            for (int i = 0; i < 22; i++)
            {
                Vec2 p = new Vec2(box.x + 16 + Mth.CellHash(i, 11) / 65535f * (box.w - 32), box.y + 14 + Mth.CellHash(i, 13) / 65535f * (box.h - 28));
                if (p.DistanceTo(pos) < 40f) continue;
                map.AddDecor("weathervane_tuft_" + (i % 2), p, Mth.CellHash(i, 17) % 2 == 0);
            }
            foreach (var o in new[] { new Vec2(-74, 52), new Vec2(118, -66), new Vec2(40, 96), new Vec2(-150, -40), new Vec2(210, 30) })
                map.AddDecor(o.x > 0 ? "weathervane_scorch" : "weathervane_scorch_s", pos + o, false, true);
        }

        public override void Activate()
        {
            base.Activate();
            Enter("intro");
        }

        /// The tower is four times the player's height and the view follows
        /// the player's feet, so from the south its head would be off the
        /// top of the screen. South of the tower the view rises to keep its
        /// head in sight; far to the north it sinks to keep its foot.
        public override Vec2 CameraLean(Player pl)
        {
            float d = pos.y - pl.pos.y;
            return new Vec2(0, d < 17f ? Mth.Clamp(d - 17f, -46f, 0f) : Mth.Clamp(d - 84f, 0f, 36f));
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            if (struck)
            {
                struck = false;
                if (liveRod != null && !dying) Ground();
            }
            strikeT = Math.Max(0f, strikeT - dt);
            hitT = Math.Max(0f, hitT - dt);
            shrugT = Math.Max(0f, shrugT - dt);
            armourT = Math.Max(0f, armourT - dt);
            if (pending > 0 && clock > pendingUntil) pending = 0;      // a strike that never landed (cleared ground) is forgotten
            if (stunT > 0f)
            {
                // earthed: the air goes still and the vane swings loose
                gust = Mth.Lerp(gust, 0f, Math.Min(1f, 5f * dt));
                spinFree = Mth.Lerp(spinFree, 0.6f, Math.Min(1f, 1.5f * dt));
                vaneAng += spinFree * dt;
            }
            Animate();
            StepLook(dt);
        }

        void Animate()
        {
            if (spr == null) return;
            string a;
            if (stunT > 0f) a = "grounded";
            else if (strikeT > 0f) a = "strike";
            else if (pending > 0) a = "charge";
            else if (liveRod != null) a = "live";
            else if (state == "point" || state == "shift" || state == "intro") a = "windup";
            else if (phase >= 3) a = "storm";
            else if (gust > 0.4f) a = "gust";
            else if (hitT > 0f && spr.Has("hit")) a = "hit";
            else a = "idle";
            spr.Play(a);
        }

        /// The parts of the picture that have a memory: streaks, bolts, burns.
        void StepLook(float dt)
        {
            gustVis = Mth.Lerp(gustVis, gust, Math.Min(1f, 6f * dt));
            float want = !active ? 0f : phase == 1 ? 0.06f : phase == 2 ? 0.2f : 0.34f;
            storm = Mth.Lerp(storm, want, Math.Min(1f, 0.8f * dt));
            skyFlash = Math.Max(0f, skyFlash - dt * 5f);
            float glow = stunT > 0f ? 0f : (liveRod != null || pending > 0 ? 1f : phase >= 3 ? 0.5f : 0.15f);
            crownGlow = Mth.Lerp(crownGlow, glow, Math.Min(1f, 5f * dt));
            var box = ArenaBox;
            if (!streaksPlaced)
            {
                streaksPlaced = true;
                for (int i = 0; i < Streaks; i++)
                {
                    streakPos[i] = new Vec2(look.Range(box.x, box.Right), look.Range(box.y, box.Bottom));
                    streakLen[i] = look.Range(9f, 24f);
                }
            }
            if (gustVis > 0.02f)
            {
                Vec2 w = WindDir;
                for (int i = 0; i < Streaks; i++)
                {
                    streakPos[i] += w * ((150f + (i % 7) * 22f) * gustVis * dt);
                    var p = streakPos[i];
                    if (p.x < box.x || p.x > box.Right || p.y < box.y || p.y > box.Bottom)
                    {
                        // gone over the edge: come back in on the windward side
                        float along = look.Range(-0.5f, 0.5f);
                        Vec2 side = w.Orthogonal();
                        Vec2 q = box.Center - w * 330f + side * (along * 640f);
                        q += w * look.Range(0f, 120f);
                        for (int k = 0; k < 14 && !box.Contains(q); k++) q += w * 30f;
                        streakPos[i] = box.Contains(q) ? q : new Vec2(look.Range(box.x, box.Right), look.Range(box.y, box.Bottom));
                        streakLen[i] = look.Range(9f, 24f);
                    }
                }
            }
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                b.t -= dt;
                if (b.t <= 0f) bolts.RemoveAt(i);
                else bolts[i] = b;
            }
            for (int i = scorches.Count - 1; i >= 0; i--)
            {
                var s = scorches[i];
                s.t -= dt;
                if (s.t <= 0f) scorches.RemoveAt(i);
                else scorches[i] = s;
            }
            orbs.RemoveAll(o => o.removed);
        }

        void Enter(string s)
        {
            state = s;
            st = 0f;
            step = 0;
        }

        // ------------------------------------------------------------ the fight

        protected override void Fight(float dt, Player pl)
        {
            if (shift != 0)
            {
                shift = 0;
                DropCharge();
                spinFree = 9f;
                Enter("shift");
            }
            st += dt;
            float plAng = (pl.pos - pos).Angle();
            spinFree = Mth.Lerp(spinFree, 0f, Math.Min(1f, 2.2f * dt));

            // the wind itself
            if (phase >= 3 && state != "shift")
            {
                turn = Mth.Lerp(turn, turnWant, Math.Min(1f, 1.2f * dt));
                windAng += turn * dt;
                gustWant = 1f;
                // ball lightning keeps coming off the crown, one ball after another, until the tower is earthed
                orbT -= dt;
                if (orbT <= 0f)
                {
                    orbT = 0.9f;
                    LooseOrb(orbN++);
                }
            }
            gust = Mth.Lerp(gust, gustWant, Math.Min(1f, (gustWant > gust ? 3.2f : 2.2f) * dt));
            if (gust > 0.02f)
            {
                pl.drift += WindVelocity;
                howlT -= dt;
                if (howlT <= 0f)
                {
                    howlT = 0.55f;
                    g.Sfx("swing", 0.42f + 0.1f * gust, -12f);
                }
            }

            // the vane: it points at you until it has decided where to blow
            float vaneWant = windAng;
            float rate = 9f;
            if (phase < 3 && (state == "idle" || state == "intro"))
            {
                vaneWant = plAng;
                rate = state == "intro" ? 5f : 1.8f;
            }
            if (spinFree > 0.3f) vaneAng += spinFree * dt;
            else
            {
                float d = Mth.AngleDiff(vaneAng, vaneWant);
                vaneAng += Mth.Clamp(d, -rate * dt, rate * dt);
                if (liveRod != null) vaneAng += MathF.Sin(clock * 47f) * 0.9f * dt;     // it shivers while it holds the charge
            }

            switch (state)
            {
                case "intro":
                    if (st >= 1.5f) BeginGust(plAng);
                    break;

                case "shift":
                    // a new phase: the vane spins right round, then the weather turns
                    gustWant = 0f;
                    if (st >= 1.5f)
                    {
                        if (phase >= 3)
                        {
                            windAng = plAng;
                            turnWant = g.Rnd.Chance(0.5f) ? 0.55f : -0.55f;
                            turn = 0f;
                            idleFor = 0.9f;
                            orbT = 0.4f;
                            Enter("idle");
                        }
                        else BeginGust(plAng);
                    }
                    break;

                case "idle":
                    if (phase < 3) gustWant = 0f;
                    if (st >= idleFor)
                    {
                        if (phase >= 3) BeginStorm();
                        else BeginGust(plAng);
                    }
                    break;

                case "point":
                    // the direction is fixed now: the vane swings to it and the whistle climbs
                    whistleT -= dt;
                    if (whistleT <= 0f)
                    {
                        whistleT = 0.17f;
                        g.Sfx("swing", 0.8f + st * 1.0f, -9f);
                    }
                    if (st >= Wait(phase == 1 ? 1.05f : 0.9f))
                    {
                        gustWant = 1f;
                        g.Sfx("roar", 1.7f, -10f);
                        Enter("gust");
                    }
                    break;

                case "gust":
                    // phase 2: while it blows it comes slowly round after the player. It can be outrun, not ignored.
                    if (phase == 2 && st > 0.5f) windAng += Mth.Clamp(Mth.AngleDiff(windAng, plAng), -0.42f * dt, 0.42f * dt);
                    Volley(pl);
                    break;

                case "live":
                    if (phase < 3) gustWant = 0f;
                    liveT -= dt;
                    if (liveT <= 0f)
                    {
                        // nobody earthed it: the charge leaks away
                        if (liveRod != null) map.bullets.Text(liveRod.pos + new Vec2(0, -48), "fades", Rgba.Hex("b7a693"));
                        DropCharge();
                        idleFor = phase == 1 ? 1.0f : 0.7f;
                        Enter("idle");
                    }
                    break;

                default:
                    idleFor = 0.6f;
                    Enter("idle");
                    break;
            }
        }

        void BeginGust(float plAng)
        {
            cycle++;
            windAng = plAng;
            whistleT = 0f;
            Enter("point");
        }

        /// Phase 3 has no lull to point in: the next volley simply begins.
        void BeginStorm()
        {
            cycle++;
            if (cycle % 3 == 0) turnWant = -turnWant;      // now and then the storm backs round
            Enter("gust");
        }

        /// The lightning of one gust. Each phase has its own pattern; when the
        /// last strike has landed the tower is left holding the charge.
        void Volley(Player pl)
        {
            float w = phase == 1 ? 0.9f : 1.0f;
            if (phase == 1)
            {
                if (step == 0 && st >= 0.9f) { step = 1; Cross(pl.pos, windAng, w, 7); }
                if (step == 1 && st >= 1.5f) { step = 2; Cross(pl.pos + WindDir * 22f, windAng + Mth.Pi * 0.25f, w, 0); volleyEnd = st + Wait(w) + 0.15f; }
            }
            else if (phase == 2)
            {
                if (step == 0 && st >= 0.8f) { step = 1; Board(cycle % 2, w, 5); }
                if (step == 1 && st >= 1.5f) { step = 2; Board(1 - cycle % 2, w, 5); }
                if (step == 2 && st >= 2.9f) { step = 3; Cross(pl.pos, windAng, 0.95f, 7); }
                if (step == 3 && st >= 3.5f) { step = 4; Cross(pl.pos + WindDir * 22f, windAng + Mth.Pi * 0.25f, 0.95f, 0); volleyEnd = st + Wait(0.95f) + 0.15f; }
            }
            else
            {
                // the storm throws everything it has: three crosses that follow the player down the wind, then both halves of the board
                if (step < 3 && st >= 0.3f + step * 0.62f)
                {
                    Cross(pl.pos + WindDir * 16f, windAng + step * Mth.Pi * 0.25f, 0.95f, step == 1 ? 0 : 5);
                    step++;
                }
                if (step == 3 && st >= 2.7f) { step = 4; Board(cycle % 2, w, 5); }
                if (step == 4 && st >= 3.4f) { step = 5; Board(1 - cycle % 2, w, 0); volleyEnd = st + Wait(w) + 0.15f; }
            }
            bool last = phase == 1 ? step == 2 : phase == 2 ? step == 4 : step == 5;
            if (last && st >= volleyEnd) HoldCharge(pl);
        }

        // ------------------------------------------------------------ lightning

        /// A group of strikes has been marked on the ground: the charge starts to climb.
        void Marked(float warn)
        {
            if (pending == 0 && spr != null) spr.Play("charge", true);
            pending++;
            pendingUntil = Math.Max(pendingUntil, clock + Wait(warn) + 0.3f);
        }

        /// One group of strikes has landed (called once per group).
        void Landed(Zone z)
        {
            pending = Math.Max(0, pending - 1);
            strikeT = 0.26f;
            skyFlash = 1f;
            Shake(3.5f);
            g.Sfx("break", 1.5f, -3f);
            g.Sfx("shotgun", 0.5f, -5f);
            if (spr != null) spr.Play("strike", true);
        }

        void SkyBolt(Vec2 at, bool scorch, bool small = true)
        {
            if (bolts.Count < MaxBolts) bolts.Add(new Bolt { a = at + new Vec2(look.Range(-36f, 36f), -300f), b = at, t = 0.2f, seed = look.Int(9999), sky = true });
            if (scorch)
            {
                if (scorches.Count >= MaxScorch) scorches.RemoveAt(0);
                scorches.Add(new Scorch { pos = at.Round(), t = 7f, small = small });
            }
        }

        /// Two lanes crossing at a point, across the whole field.
        void Cross(Vec2 at, float ang, float warn, int sparks)
        {
            at = ClampToArena(at, 12f);
            bool first = true;
            for (int k = 0; k < 2; k++)
            {
                Vec2 d = Vec2.FromAngle(ang + k * Mth.Pi * 0.5f);
                Vec2 a = at - d * 760f, b = at + d * 760f;
                if (!ClipToField(ref a, ref b)) continue;
                var z = Lane(a, b, 26f, warn, def.damage);
                Vec2 la = a, lb = b, c = at;
                if (first)
                {
                    first = false;
                    Marked(warn);
                    z.onFire = zz => { Landed(zz); BoltsAlong(la, lb, c); Spray(sparks); };
                }
                else z.onFire = _ => BoltsAlong(la, lb, c);
            }
            g.Sfx("spit", 1.6f, -8f);
        }

        void BoltsAlong(Vec2 a, Vec2 b, Vec2 centre)
        {
            SkyBolt(centre, true, false);
            float len = a.DistanceTo(b);
            int n = Math.Max(1, (int)(len / 150f));
            for (int i = 0; i <= n; i++)
            {
                Vec2 p = a + (b - a) * ((i + 0.5f) / (n + 1));
                if (p.DistanceTo(centre) > 40f) SkyBolt(p, false);
            }
        }

        /// Half of a checkerboard of strikes over the whole hilltop. The other
        /// half is the safe ground, until it is the other half's turn.
        void Board(int parity, float warn, int sparks)
        {
            var box = ArenaBox;
            bool first = true;
            for (int j = -4; j <= 3; j++)
                for (int i = -6; i <= 5; i++)
                {
                    if (((i + j) & 1) != parity) continue;
                    Vec2 c = pos + new Vec2((i + 0.5f) * Cell, (j + 0.5f) * Cell + 6f);
                    if (c.x < box.x + 8 || c.x > box.Right - 8 || c.y < box.y + 8 || c.y > box.Bottom - 8) continue;
                    var z = Blast(c, CellR, warn, 18f);
                    bool burn = Mth.CellHash(i, j, cycle) % 6 == 0;
                    if (first)
                    {
                        first = false;
                        Marked(warn);
                        z.onFire = zz => { Landed(zz); SkyBolt(c, burn); Spray(sparks); };
                    }
                    else z.onFire = _ => SkyBolt(c, burn);
                }
            g.Sfx("spit", 1.3f, -8f);
        }

        /// When the tower is struck the charge runs down the chains and sparks
        /// leap off the plinth at the player. They are light: the wind carries
        /// them. Downwind of the tower they come fast; upwind they hang in the
        /// air and fall short. Never stand where it points.
        void Spray(int n)
        {
            var pl = map.player;
            if (n <= 0 || dying || stunT > 0f || pl == null || pl.dead) return;
            Vec2 aim = (pl.pos - pos).Normalized();
            if (aim.LengthSq() < 0.5f) aim = WindDir;
            Vec2 carry = WindVelocity;
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0f : (float)i / (n - 1) - 0.5f;
                Vec2 d = aim.Rotated(t * Mth.DegToRad(7.5f * (n - 1)));
                Vec2 v = d * 92f + carry;
                ShootEx(new Bullets.Shot { pos = pos + new Vec2(0, -bodyY) + d * 24f, vel = v, dmg = 10f, left = Math.Max(60f, v.Length() * 2.6f), color = Spark, radius = 2f });
            }
            map.bullets.SparkAt(pos + new Vec2(0, -12f), Spark, 14);
            g.Sfx("shot", 1.7f, -7f);
        }

        /// Cut a segment down to the fenced field. False when none of it is inside.
        bool ClipToField(ref Vec2 a, ref Vec2 b)
        {
            var box = ArenaBox.Grow(4f);
            Vec2 d = b - a;
            float t0 = 0f, t1 = 1f;
            float[] p = { -d.x, d.x, -d.y, d.y };
            float[] q = { a.x - box.x, box.Right - a.x, a.y - box.y, box.Bottom - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-5f)
                {
                    if (q[i] < 0f) return false;
                    continue;
                }
                float r = q[i] / p[i];
                if (p[i] < 0f) t0 = Math.Max(t0, r);
                else t1 = Math.Min(t1, r);
            }
            if (t0 >= t1) return false;
            Vec2 a0 = a;
            a = a0 + d * t0;
            b = a0 + d * t1;
            return true;
        }

        // ------------------------------------------------------------ ball lightning

        void LooseOrb(int k)
        {
            if (orbs.Count >= MaxOrbs) return;
            float a = k * 2.4f;                            // each one leaves a little further round: a spiral
            Vec2 d = Vec2.FromAngle(a);
            var orb = new VaneOrb(this) { own = d * 66f, life = 5.6f };
            Spawn(orb, pos + d * 18f);
            orbs.Add(orb);
            g.Sfx("spit", 1.9f, -7f);
            map.bullets.SparkAt(pos + new Vec2(0, -CrownH), accent, 8);
        }

        // ------------------------------------------------------------ the charge, and earthing it

        void HoldCharge(Player pl)
        {
            VaneRod best = null;
            float bestD = 1e9f;
            foreach (var r in rods)
            {
                if (r.removed) continue;
                // phases 1 and 2: a rod near the player, rarely the same one twice running.
                // phase 3: the charge runs with the wind, to the rod furthest to leeward.
                float d = phase >= 3 ? -(r.pos - pos).Dot(WindDir) : r.pos.DistanceTo(pl.pos) + (r == lastRod ? 120f : 0f);
                if (d < bestD) { bestD = d; best = r; }
            }
            liveT = ChargeSeconds;
            Enter("live");
            if (best == null) return;
            liveRod = lastRod = best;
            best.SetLive(true);
            hittable = false;                              // the bot and melee look elsewhere; shots are shrugged off in TakeDamage
            g.Sfx("clean", 0.7f, -3f);
            if (groundings >= 2) map.bullets.Text(best.pos + new Vec2(0, -50), "CHARGED", accent);
            if (!toldRod)
            {
                toldRod = true;
                g.Toast("The tower is holding the charge and nothing gets through. A grounding rod is crackling: shoot it!");
            }
        }

        void DropCharge()
        {
            if (liveRod != null)
            {
                liveRod.SetLive(false);
                liveRod = null;
            }
            if (!dying) hittable = true;
        }

        /// A charged rod was hit. Called from the rod's TakeDamage, so it only leaves a note.
        public void RodStruck(VaneRod rod)
        {
            if (rod == liveRod) struck = true;
        }

        void Ground()
        {
            var rod = liveRod;
            rod.spent = 2.5f;
            Vec2 top = rod.pos + new Vec2(0, -32);
            if (bolts.Count < MaxBolts - 2)
            {
                bolts.Add(new Bolt { a = pos + new Vec2(0, -CrownH), b = pos + new Vec2(0, -10), t = 0.45f, seed = look.Int(9999) });
                bolts.Add(new Bolt { a = pos + new Vec2(0, -6), b = rod.pos + new Vec2(0, -4), t = 0.45f, seed = look.Int(9999) });
                bolts.Add(new Bolt { a = top, b = rod.pos, t = 0.45f, seed = look.Int(9999) });
            }
            map.bullets.SparkAt(rod.pos + new Vec2(0, -6), accent, 24);
            map.bullets.SparkAt(pos + new Vec2(0, -10), Rgba.Hex("fbf9f2"), 24);
            DropCharge();
            foreach (var o in orbs)
                if (!o.removed) o.Pop();
            map.bullets.ClearEnemyShots();             // sparks in the air die with the charge
            groundings++;
            skyFlash = 0.7f;
            Shake(5f);
            g.Sfx("gate", 0.6f, -2f);
            Stun(GroundSeconds, "GROUNDED: full damage!");
        }

        protected override void OnStunned()
        {
            // earthed by a rod, or broken the slow way: either way it lets go of everything
            DropCharge();
            pending = 0;
            gustWant = 0f;
        }

        protected override void OnStunEnd()
        {
            idleFor = 0.7f;
            Enter("idle");
        }

        protected override float DamageMult(HitInfo info) => Armour;

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (hp <= 0f || !active || dying) return;
            if (liveRod != null && stunT <= 0f)
            {
                // holding the charge: the hit goes nowhere, and the player is told where to look
                if (!info.dot && shrugT <= 0f)
                {
                    shrugT = 0.7f;
                    map.bullets.SparkAt(BodyCenter() + new Vec2(g.Rnd.Range(-8f, 8f), -20f), accent, 6);
                    map.bullets.Text(BodyCenter() + new Vec2(0, -60f), "charged: shoot the rod", accent);
                    g.Sfx("jam", 1.3f, -8f);
                }
                return;
            }
            bool open = stunT > 0f;
            float before = brk;
            // earthed, the iron is only iron: a hit is worth exactly what it says (the kit doubles hits on a
            // stunned boss, which on top of three times the armoured rate would end the fight in two openings)
            base.TakeDamage(open ? amount * 0.5f : amount, info);
            // iron this thick blunts the break meter as much as the damage, earthed or not
            if (brk > before) brk = before + (brk - before) * Armour;
            hitT = 0.14f;
            if (open || dying) return;
            if (!info.dot && armourT <= 0f)
            {
                armourT = 3.5f;
                map.bullets.Text(BodyCenter() + new Vec2(0, -74f), "armoured", Rgba.Hex("b7a693"));
            }
        }

        protected override void OnPhase(int p)
        {
            // called from inside a hit: only words here, the weather changes on the next tick
            shift = p;
            if (p == 2)
            {
                Say("SQUALL");
                g.Toast("The Weathervane calls a squall. Now the wind comes round after you while it blows: stand in the gaps between the strikes.");
            }
            else if (p >= 3)
            {
                Say("STORM");
                g.Toast("The storm breaks and the wind will not stop. Ball lightning rides it, and the charge now runs to the rod downwind.");
            }
        }

        protected override void OnDying()
        {
            DropCharge();
            foreach (var r in rods)
                if (!r.removed) r.SetLive(false);
            gust = gustWant = gustVis = 0f;
            pending = 0;
            strikeT = 0f;
            bolts.Clear();
            dieClock = clock;
            map.bullets.Text(pos + new Vec2(0, -TextHeight), "The vane spins free", accent);
        }

        /// What is left: the plinth, the mast folded over, the vane in the earth.
        public override void OnDefeated()
        {
            if (!g.Art.HasProp("weathervane_remains")) return;
            var ruin = new Obstacle("weathervane_remains") { r = 17f, footY = -5f, chip = Rgba.Hex("8e8b88") };
            ruin.pos = pos;
            map.Add(ruin);
        }

        // ------------------------------------------------------------ the picture

        /// Which of the 17 drawn angles (straight up the screen to straight
        /// down, pointing right) is nearest, and whether to mirror it.
        static int DrawnAngle(float ang, out bool flip)
        {
            float a = Mth.AngleDiff(0f, ang);
            flip = MathF.Abs(a) > Mth.Pi * 0.5f;
            if (flip) a = a > 0f ? Mth.Pi - a : -Mth.Pi - a;
            return Mth.Clamp(Mth.RoundToInt((a + Mth.Pi * 0.5f) / (Mth.Pi / 16f)), 0, 16);
        }

        static void VaneSprite(float ang, out string prop, out int frame, out bool flip)
        {
            int idx = DrawnAngle(ang, out flip);
            prop = idx < 6 ? "weathervane_vane_a" : idx < 12 ? "weathervane_vane_b" : "weathervane_vane_c";
            frame = idx % 6;
        }

        static readonly Rgba Ink = Rgba.Hex("241a28"), Iron = Rgba.Hex("5d5b6c"), Worn = Rgba.Hex("8b95a3"), Spark = Rgba.Hex("c8ecf7"), White = Rgba.Hex("fbf9f2");

        /// A chain from the crown to its staple on the plinth, link by link.
        /// It bows out, swings downwind, and carries the charge when there is one.
        void DrawChain(RenderList r, Vec2 p, int side)
        {
            Vec2 a = p + new Vec2(side < 0 ? -13f : 12f, -63f), b = p + new Vec2(side < 0 ? -18f : 17f, -9f);
            Vec2 w = WindDir * gustVis;
            float flutter = gustVis > 0.05f ? MathF.Sin(clock * 13f + side) * 1.5f * gustVis : MathF.Sin(clock * 1.3f + side) * 0.6f;
            if (liveRod != null) flutter += MathF.Sin(clock * 41f + side * 2f);
            Vec2 c = (a + b) * 0.5f + new Vec2(side * 2.5f + w.x * 10f + flutter, 3f + w.y * 5f) * 1.7f;
            const int N = ChainN;
            Vec2 last = new Vec2(-9999, -9999);
            int n = 0;
            for (int i = 0; i <= N; i++)
            {
                float t = (float)i / N, u = 1f - t;
                Vec2 q = (a * (u * u) + c * (2f * u * t) + b * (t * t)).Round();
                if (q == last) continue;
                last = q;
                chainX[n] = q.x;
                chainY[n] = q.y;
                n++;
            }
            for (int i = 0; i < n; i++) r.Rect(chainX[i] - 1, chainY[i] - 1, 3, 3, Ink);
            int run = (int)(clock * 26f);
            for (int i = 0; i < n; i++)
            {
                Rgba col = i % 2 == 0 ? Iron : Worn;
                if (liveRod != null && (i + run) % 5 == 0) col = Spark;
                else if (stunT > 0f && (i - run / 2) % 9 == 0) col = Spark;
                r.Rect(chainX[i], chainY[i], 1, 1, col);
            }
        }

        void DrawBolt(RenderList r, Bolt b)
        {
            Vec2 d = b.b - b.a;
            float len = d.Length();
            if (len < 2f) return;
            Vec2 nrm = d.Orthogonal() / len;
            int segs = Math.Max(2, (int)(len / (b.sky ? 22f : 12f)));
            int flick = b.seed + (int)(clock * 22f);
            float k = Mth.Clamp(b.t / 0.12f, 0f, 1f);
            Vec2 prev = b.a;
            for (int i = 1; i <= segs; i++)
            {
                Vec2 q = b.a + d * ((float)i / segs);
                if (i < segs) q += nrm * ((Mth.CellHash(i, flick) / 65535f - 0.5f) * (b.sky ? 20f : 12f));
                q = q.Round();
                r.Line(prev, q, 3f, accent.WithA(0.55f * k));
                r.Line(prev, q, 1f, White.WithA(k));
                if (b.sky && i < segs && Mth.CellHash(i, flick, 2) % 5 == 0)
                {
                    Vec2 f = q + nrm * ((Mth.CellHash(i, flick, 3) % 2 == 0 ? 1f : -1f) * 12f) + d / len * 10f;
                    r.Line(q, f.Round(), 1f, Spark.WithA(0.8f * k));
                }
                prev = q;
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            var box = ArenaBox;
            Vec2 w = WindDir;

            // ---- on the ground, under everything
            r.layer = Layers.Decal;
            r.key = 0;
            foreach (var s in scorches)
            {
                float a = Mth.Clamp(s.t / 2.5f, 0f, 1f);
                r.Prop(s.small ? "weathervane_scorch_s" : "weathervane_scorch", s.pos.x, s.pos.y, 0, false, new Rgba(1, 1, 1, a));
            }
            // where the wind is about to blow, and is blowing: chevrons all over the hilltop
            float show = state == "point" ? Mth.Clamp(st / 0.25f, 0f, 1f) : gustVis * (phase >= 3 ? 0.42f : 0.55f);
            if (show > 0.03f && active)
            {
                Vec2 side = w.Orthogonal();
                float march = Mth.Fmod(clock * (state == "point" ? 46f : 90f), 56f);
                float fade = MathF.Sin(Mth.Pi * march / 56f);
                bool bright = state == "point" && (int)(clock * 10f) % 2 == 0;
                var col = new Rgba(1f, 1f, 1f, (bright ? 1f : 0.82f) * show * (0.25f + 0.75f * fade));
                int mark = DrawnAngle(windAng, out bool mflip);
                for (int j = -6; j <= 6; j++)
                    for (int i = -7; i <= 6; i++)
                    {
                        Vec2 q = p + w * (i * 56f + march + (j & 1) * 28f) + side * (j * 44f);
                        if (q.x < box.x + 10 || q.x > box.Right - 10 || q.y < box.y + 10 || q.y > box.Bottom - 10) continue;
                        if (q.DistanceSqTo(p) < 30f * 30f) continue;
                        r.Prop("weathervane_gust", MathF.Round(q.x), MathF.Round(q.y), mark, mflip, col);
                    }
            }

            // ---- the tower
            r.layer = Layers.Sorted;
            r.key = pos.y;
            DrawShadow(f, 30f, 2f);
            DrawSprite(f);
            bool whole = !dying || (spr != null && spr.Frame < 2);
            if (whole)
            {
                float jx = stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;
                // dying, it comes loose and spins faster and faster until the mast goes
                float since = dying ? clock - dieClock : 0f;
                VaneSprite(vaneAng + since * (8f + 26f * since), out string vp, out int vf, out bool flip);
                var tint = Rgba.White;
                if (strikeT > 0f || (dying && (int)(clock * 20f) % 2 == 0)) tint = new Rgba(1.5f, 1.8f, 2f);
                else if (liveRod != null) tint = (int)(clock * 14f) % 3 == 0 ? new Rgba(1.25f, 1.45f, 1.6f) : Rgba.White;
                else if (stunT > 0f) tint = new Rgba(0.82f, 0.8f, 0.84f);
                r.Prop(vp, p.x + jx, p.y - VaneH, vf, flip, tint);
                DrawChain(r, p + new Vec2(jx, 0), -1);
                DrawChain(r, p + new Vec2(jx, 0), 1);
            }
            DrawStun(f);
            r.layer = Layers.Sorted;
            r.key = pos.y;

            // ---- over the scene: the wind, the bolts, the rain
            r.layer = Layers.Fx;
            r.key = 0;
            if (gustVis > 0.03f)
            {
                for (int i = 0; i < Streaks; i++)
                {
                    Vec2 a = streakPos[i].Round();
                    float edge = Math.Min(Math.Min(a.x - box.x, box.Right - a.x), Math.Min(a.y - box.y, box.Bottom - a.y));
                    float al = (i % 3 == 0 ? 0.5f : 0.3f) * gustVis * Mth.Clamp(edge / 24f, 0f, 1f);
                    if (al < 0.02f) continue;
                    r.Line(a, a - w * streakLen[i], 1f, (i % 4 == 0 ? White : Spark).WithA(al));
                }
            }
            if (storm > 0.26f && !dying)
            {
                // rain, slanting with the wind (stateless: it needs no memory)
                float rain = Mth.Clamp((storm - 0.26f) / 0.08f, 0f, 1f);
                Vec2 slant = new Vec2(w.x * 0.5f * gustVis, 1f).Normalized();
                for (int i = 0; i < 54; i++)
                {
                    float h1 = Mth.CellHash(i, 71) / 65535f, h2 = Mth.CellHash(i, 73) / 65535f;
                    float ph = Mth.Fmod(h2 + clock * (1.5f + h1 * 0.7f), 1f);
                    Vec2 q = new Vec2(f.cam.x - 60 + h1 * (f.viewW + 120) + slant.x * ph * 260f, f.cam.y - 20 + ph * (f.viewH + 40));
                    r.Line(q.Round(), (q + slant * 7f).Round(), 1f, Spark.WithA(0.34f * rain));
                }
            }
            foreach (var b in bolts) DrawBolt(r, b);

            // ---- light: the crown, a darker sky as the storm builds, a white blink when it strikes
            float flick2 = 0.75f + 0.25f * MathF.Sin(clock * 31f);
            if (!dying) f.Light(p + new Vec2(0, -CrownH), accent, 46f + 30f * crownGlow, crownGlow * 0.55f * flick2 + (strikeT > 0f ? 0.6f : 0f));
            if (stunT > 0f) f.Light(p + new Vec2(0, -58f), Rgba.Hex("f08a2a"), 34f, 0.35f);
            // (while it dies the storm lifts: the sky is clear again by the time the mast is down)
            float lift = dying ? Mth.Clamp(1f - (clock - dieClock) / 1.2f, 0f, 1f) : 1f;
            float dark = storm * lift;
            f.ambient = f.ambient * new Rgba(1f - 0.92f * dark, 1f - 0.74f * dark, 1f - 0.4f * dark);
            float flashNow = dying ? Mth.Clamp(1f - (clock - dieClock) * 4f, 0f, 1f) : skyFlash;
            if (flashNow > 0f)
            {
                float k = flashNow * 0.42f;
                f.ambient = new Rgba(f.ambient.r + k, f.ambient.g + k * 1.05f, f.ambient.b + k * 1.15f);
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }
    }

    /// A grounding rod. Scenery until the tower is holding a charge; then it
    /// crackles, can be hit, and one hit sends the charge to earth.
    public sealed class VaneRod : Entity
    {
        readonly WeathervaneBoss owner;
        public bool live;
        public float spent;                // seconds it still glows after earthing a charge
        public Vec2 tower;                 // where its strap runs to
        float clock, sparkT;
        Collider halo;

        public VaneRod(WeathervaneBoss owner)
        {
            this.owner = owner;
            steps = true;
            hitRadius = 9f;
        }

        public override float DrawExtent => 64f;

        public override void Start()
        {
            // the foot stops feet but not shots; the crackling head is what shots strike, and only while it is live
            body = Collider.Circle(pos.x, pos.y - 2f, 4f, Collider.Low, this);
            map.physics.AddStatic(body);
            halo = Collider.Circle(pos.x, pos.y - 10f, 9f, Collider.Enemy, this);
            halo.enabled = false;
            map.physics.AddDynamic(halo);
        }

        public override void OnRemoved()
        {
            if (halo != null) map.physics.RemoveDynamic(halo);
        }

        public void SetLive(bool on)
        {
            live = on;
            hittable = on;
            isEnemy = on;
            if (halo != null) halo.enabled = on;
        }

        public override void Step(float dt)
        {
            clock += dt;
            spent = Math.Max(0f, spent - dt);
            if (!live) return;
            sparkT -= dt;
            if (sparkT <= 0f)
            {
                sparkT = 0.12f;
                map.bullets.SparkAt(pos + new Vec2(0, -30f + (int)(clock * 9f) % 4 * 8f), Rgba.Hex("c8ecf7"), 2);
            }
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (!live || info.dot) return;
            owner.RodStruck(this);         // only a note: the tower earths itself on its own tick
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            // the buried strap that ties it to the tower: a scar in the ground
            r.layer = Layers.Decal;
            r.key = 0;
            Vec2 dir = (pos - tower).Normalized();
            Vec2 a = (tower + dir * 26f + new Vec2(0, -3)).Round(), b = p + new Vec2(0, -1);
            float len = a.DistanceTo(b);
            Vec2 nrm = dir.Orthogonal();
            for (float d = 0f; d < len - 4f; d += 9f)
            {
                Vec2 q = a + dir * d;
                r.Line(q, q + dir * 6f, 2f, new Rgba(0.17f, 0.13f, 0.16f, 0.42f));
            }
            if (live)
            {
                // the charge running out along it, looking for earth
                int flick = (int)(clock * 24f);
                int segs = Math.Max(2, (int)(len / 11f));
                Vec2 prev = a;
                for (int i = 1; i <= segs; i++)
                {
                    Vec2 q = a + dir * (len * i / segs);
                    if (i < segs) q += nrm * ((Mth.CellHash(i, flick) / 65535f - 0.5f) * 9f);
                    r.Line(prev, q, 3f, new Rgba(0.62f, 0.84f, 0.91f, 0.35f));
                    r.Line(prev, q, 1f, new Rgba(0.98f, 0.98f, 0.95f, 0.9f));
                    prev = q;
                }
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
            r.Sprite(g.Art.Shadows, 14, 0, 18, 7, p.x, p.y + 1, 9, 3);
            if (live)
            {
                r.Prop("weathervane_rod_live", p.x, p.y, (int)(clock * 12f) % 4);
                float fl = 0.7f + 0.3f * MathF.Sin(clock * 37f);
                f.Light(p + new Vec2(0, -30f), Rgba.Hex("9fd6e8"), 54f, 0.75f * fl);
                if (owner.Groundings >= 2) return;
                // a mark over it, until the player has shown they know what it is for
                r.layer = Layers.EntityUi;
                r.key = 0;
                float bob = MathF.Round(MathF.Sin(clock * 7f) * 2f);
                var col = (int)(clock * 8f) % 2 == 0 ? Rgba.Hex("fbf9f2") : Rgba.Hex("9fd6e8");
                r.TextCentered("SHOOT", p.x, p.y - 58f + bob, col);
                r.Rect(p.x - 2, p.y - 48f + bob, 5, 1, col);
                r.Rect(p.x - 1, p.y - 47f + bob, 3, 1, col);
                r.Rect(p.x, p.y - 46f + bob, 1, 1, col);
                r.layer = Layers.Sorted;
                r.key = pos.y;
            }
            else
            {
                Rgba tint = Rgba.White;
                if (spent > 0f)
                {
                    float k = Mth.Clamp(spent / 2.5f, 0f, 1f);
                    tint = new Rgba(1f + 0.3f * k, 1f + 0.12f * k, 1f - 0.05f * k);
                    f.Light(p + new Vec2(0, -28f), Rgba.Hex("f08a2a"), 30f, 0.4f * k);
                }
                r.Prop("weathervane_rod", p.x, p.y, 0, false, tint);
            }
        }
    }

    /// Ball lightning: slow, bright, drawn toward the player, and carried by
    /// whatever wind is blowing. Upwind of the tower it cannot make headway
    /// and never arrives; downwind it comes on fast. It bursts on the player,
    /// on the fence, or when the tower is earthed.
    public sealed class VaneOrb : Entity
    {
        const float Drift = 36f, Steer = 1.7f;
        readonly WeathervaneBoss owner;
        public Vec2 own;                   // its own drift, before the wind
        public float life;
        float age;

        public VaneOrb(WeathervaneBoss owner)
        {
            this.owner = owner;
            steps = true;
        }

        public override void Step(float dt)
        {
            age += dt;
            var pl = map.player;
            // it leaves the crown with a push, slows to a crawl, and leans toward whoever is holding the iron
            float sp = Math.Max(Drift, own.Length() * (1f - 0.5f * dt));
            Vec2 dir = own.Normalized();
            if (pl != null && !pl.dead && age > 0.5f)
            {
                float want = dir.AngleTo(pl.pos + new Vec2(0, -4) - pos);
                dir = dir.Rotated(Mth.Clamp(want, -Steer * dt, Steer * dt));
            }
            own = dir * sp;
            pos += (own + owner.WindVelocity * 0.85f) * dt;
            if (age >= life || owner.removed || !owner.ArenaBox.Grow(-4f).Contains(pos))
            {
                Pop();
                return;
            }
            if (pl == null || pl.dead || age < 0.55f || pl.invuln > 0f) return;
            Vec2 to = pl.pos + new Vec2(0, -4) - pos;
            if (to.LengthSq() > 11f * 11f) return;
            pl.TakeDamage(owner.OrbDamage, new HitInfo { hasDir = true, dir = to.LengthSq() > 0.01f ? to.Normalized() : Vec2.Down });
            Pop();
        }

        public void Pop()
        {
            if (removed) return;
            map.bullets.SparkAt(pos + new Vec2(0, -6), Rgba.Hex("c8ecf7"), 10);
            Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            // it comes down out of the crown, then rides at knee height
            float drop = 1f - Mth.Clamp(age / 0.55f, 0f, 1f);
            float y = p.y - 9f - MathF.Round(drop * drop * 58f) + MathF.Round(MathF.Sin(age * 6f) * 1.5f);
            float fade = Mth.Clamp((life - age) / 0.5f, 0f, 1f);
            r.Prop("weathervane_orb", p.x, y, (int)(age * 12f) % 4, false, new Rgba(1, 1, 1, 0.35f + 0.65f * fade));
            f.Light(new Vec2(p.x, y), Rgba.Hex("9fd6e8"), 30f, 0.6f * fade);
        }
    }

}
