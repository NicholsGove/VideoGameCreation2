// The Wickerwife, She Weaves What She Loves (floor 8, Wicker Fen).
//
// A tall woman woven from reeds, with an ember burning in the wicker cage of
// her ribs. The fight is weave and burn, and one rule runs through all of it:
// everything she makes is made of the same dry reed, and so is she.
//
//   * THE CAGE. She raises both arms and a ring of shoots breaks the ground
//     round the player and follows him. When it locks, hurdles come up all
//     round, leaving one gap (marked on the ground, and it closes). She takes
//     her place beside the cage and, once it is shut, lights it. Get out
//     through the gap (walking does it, a roll does it faster), or cut a
//     hurdle down with a melee weapon, or be inside when it goes up. A cage
//     that burns empty still throws a ring of sparks: get out, then get clear.
//   * BRANDS. She takes fire out of her own ribs and throws it. Where a brand
//     lands the ground burns for a few seconds, and a proper fire spits.
//   * SPARKS. Between attacks she flicks a fan of sparks off her fingers at
//     where the player is heading round her. They flutter as they fly. They
//     sting rather than wound, and standing still or circling one way without
//     ever turning is what gets a player hit by them.
//   * THE LASH. One arm runs out along the ground in a marked lane, and dry
//     reeds come up where it went. Reed stands also grow where she walks.
//     Fire spreads from stand to stand.
//   * THE WALK. She comes straight at the player, through whatever is in the
//     way, and closes her arms on the place she reaches.
//   * HER OWN FIRE (the opening). Whenever she goes through anything burning
//     (a brand patch, a burning stand, what is left of a cage, a doll going
//     up) she catches: ALIGHT, three seconds of panic, burning the whole time
//     and taking double from every hit. The walk is the easy time to do it.
//
// Phase 1 "Weaving":  cages, brands, sparks, the lash, the walk, reed stands.
// Phase 2 "Children": at 60% wicker dolls get up out of the stands of dry
//                     reed near the player (out of bare ground if there are
//                     none), never more than four. They shuffle at him, run
//                     the last stretch, and go up in flame where they reach
//                     him. Shoot them down, or walk them into her: a doll
//                     that bursts beside her lights her.
// Phase 3 "Alight":   at 30% she catches for good and the fen goes dim round
//                     her. Faster, trailing fire, shedding sparks, the ember
//                     bare (every hit does 1.5x) and her own health burning
//                     down. She no longer throws fire at a cage: she runs
//                     into it herself. If the player is not in it when she
//                     arrives she is TANGLED in her own weave.
//
// The fen has a few pools of standing water, and nothing burns in them; nor
// along the wet strip beside the fence.
//
// Built on BossBase like every other boss. Three small entities at the bottom
// of the file belong to her alone: the hurdles of the cage, the reed stands
// (and the half-made figures, which burn the same way) and the dolls.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class WickerwifeBoss : BossBase
    {
        public const float CageR = 52f;
        const int CageN = 15;
        const int MaxStands = 9, MaxDolls = 4, MaxFires = 36, MaxBrands = 12, MaxScorch = 26, MaxStubs = 34;
        const float EmberDmg = 6f, EmberWave = 8f, FireDps = 13f, ScorchLife = 11f, StubLife = 9f, LightFlight = 0.65f, SpitSpeed = 104f, RushSpeed = 245f;
        static readonly Rgba FireCol = Rgba.Hex("ee6a1c"), FireLight = Rgba.Hex("ff9a3a"), Straw = Rgba.Hex("d6b560"), Pale = Rgba.Hex("f3e3a8");
        static readonly Rgba Gold = Rgba.Hex("f7d16d"), Withy = Rgba.Hex("7d5a38"), Steam = Rgba.Hex("cfe0dc");

        sealed class Fire
        {
            public Vec2 pos;
            public float r, age;
            public Zone zone;
            public int seed;
            public bool big;
            public float spitT;
        }

        struct Brand { public Vec2 from, to; public float t, dur; public int spin; }
        struct Mark { public Vec2 pos; public float t; public int kind; public bool flip; }
        struct Spread { public Vec2 pos; public float t; }
        struct Water { public Vec2 pos; public float rx, ry; }
        struct Birth { public Vec2 at; public WickerStand from; }

        sealed class Cage
        {
            public Vec2 c, stand;
            public float gapAngle, age, upAt, shutAt, outT, side;
            public bool locked, shut, caged;
            public readonly List<WickerPost> posts = new List<WickerPost>();
            public Zone blast, lane;
        }

        readonly List<Fire> fires = new List<Fire>();
        readonly List<Brand> brands = new List<Brand>();
        readonly List<Mark> scorch = new List<Mark>();
        readonly List<Mark> stubs = new List<Mark>();
        readonly List<Spread> spreads = new List<Spread>();
        readonly List<Water> waters = new List<Water>();
        readonly List<WickerStand> stands = new List<WickerStand>();
        readonly List<WickerDoll> dolls = new List<WickerDoll>();
        readonly List<string> plan = new List<string>();
        readonly List<Vec2> aimAt = new List<Vec2>();
        readonly List<Zone> pending = new List<Zone>();
        readonly List<Birth> births = new List<Birth>();

        Cage cage;
        Vec2 glideTo, lashDir, lashFrom, rushDir, rushEnd;
        float lashLen, lashShow;
        float flickAt = -1f, flickHold, shedT, travelled, trailD, burnT, burnTick, singeT, steadyT, tangleT, tangleTick, flinchT, sinceHit = 9f, glow, selfTick, dusk;
        bool flicked, panic, pendingIgnite, ignited, swapped, rushHit, crashed, called, arrived;
        bool toldCage, toldAlight, toldCut, toldGap, toldTangle, toldDoll;
        int cagesWoven;
        /// What has happened in this fight, for tests and for the curious.
        public int Alights, Tangles, Caged, Cuts, Escapes, DollBursts;

        public WickerwifeBoss()
        {
            bodyY = 9f;
            bodyR = 13f;
        }

        protected override float TextHeight => 106f;
        float FaceSign => spr != null && spr.flip ? -1f : 1f;
        float GlideSpeed => def.speed * (phase == 1 ? 0.58f : phase == 2 ? 0.68f : 1.05f);
        public bool Burning => phase >= 3 && ignited;
        /// The cage that is up or coming up, if any: where it is, where its gap is, whether the gap has shut.
        public bool CageInfo(out Vec2 centre, out float gapAngle, out bool shut)
        {
            centre = cage != null ? cage.c : Vec2.Zero;
            gapAngle = cage != null ? cage.gapAngle : 0f;
            shut = cage != null && cage.shut;
            return cage != null && cage.locked;
        }

        // ------------------------------------------------------------ the fen

        public override void BuildArena()
        {
            var b = ArenaBox;
            Vec2 c = ArenaCenter;
            // She is at her work a little way in from the gate, where she can be seen from it.
            Teleport(new Vec2(c.x, c.y + 36f).Round());
            map.AddDecor("wickerwife_work", pos + new Vec2(30, 0), false, true);

            // reed beds all round the clearing, thick against the fence
            string[] beds = { "wickerwife_reedbed_a", "wickerwife_reedbed_b", "wickerwife_reedbed_c" };
            int n = 0;
            for (float x = b.x + 10f; x < b.Right - 6f; x += 34f, n++)
            {
                map.AddDecor(beds[n % 3], new Vec2(x + (n * 7) % 9, b.y + 6f + (n * 5) % 7), n % 2 == 0);
                // the way in is at the bottom, in the middle: leave it clear
                if (Math.Abs(x - c.x) > 50f) map.AddDecor(beds[(n + 1) % 3], new Vec2(x + (n * 5) % 11, b.Bottom + 6f - (n * 3) % 5), n % 2 == 1);
            }
            n = 0;
            for (float y = b.y + 40f; y < b.Bottom - 10f; y += 30f, n++)
            {
                map.AddDecor(beds[(n + 2) % 3], new Vec2(b.x + 4f + (n * 5) % 8, y), n % 2 == 0);
                map.AddDecor(beds[n % 3], new Vec2(b.Right - 4f - (n * 7) % 8, y + 9f), n % 2 == 1);
            }

            // standing water: nothing burns here
            Vec2[] pools = { new Vec2(-206, -92), new Vec2(188, -70), new Vec2(-150, 96), new Vec2(226, 104), new Vec2(20, 138), new Vec2(-40, -16) };
            for (int i = 0; i < pools.Length; i++)
            {
                bool big = i % 2 == 0;
                Vec2 at = (c + pools[i] + floor.Jitter(8f)).Round();
                map.AddDecor(big ? "wickerwife_pool_a" : "wickerwife_pool_b", at, i % 3 == 0, true);
                waters.Add(new Water { pos = at, rx = big ? 24f : 16f, ry = big ? 10f : 7f });
                map.AddDecor(i % 2 == 0 ? "wickerwife_tuft_a" : "wickerwife_tuft_b", at + new Vec2(big ? 30 : -22, 4));
                map.AddDecor(i % 2 == 0 ? "wickerwife_tuft_b" : "wickerwife_tuft_a", at + new Vec2(big ? -32 : 20, -6), true);
            }
            Vec2[] tufts = { new Vec2(-260, 10), new Vec2(-96, -130), new Vec2(110, -138), new Vec2(262, -6), new Vec2(-250, 150), new Vec2(120, 30), new Vec2(-120, 30), new Vec2(60, -60) };
            for (int i = 0; i < tufts.Length; i++)
                map.AddDecor(i % 2 == 0 ? "wickerwife_tuft_a" : "wickerwife_tuft_b", c + tufts[i] + floor.Jitter(10f), i % 3 == 0);

            // dry reed already standing, and three shapes she started and left
            Vec2[] dry = { new Vec2(-150, -40), new Vec2(140, -110), new Vec2(170, 20), new Vec2(-136, 130), new Vec2(96, 120), new Vec2(-236, 40) };
            for (int i = 0; i < dry.Length; i++)
                AddStand(c + dry[i] + floor.Jitter(8f), 0, i, true, false);
            Vec2[] made = { new Vec2(-104, -104), new Vec2(92, -40), new Vec2(-84, 78) };
            for (int i = 0; i < made.Length; i++)
                AddStand(c + made[i] + floor.Jitter(6f), 1, i, true, false);
        }

        bool InWater(Vec2 p, float pad = 0f)
        {
            foreach (var w in waters)
            {
                float dx = (p.x - w.pos.x) / (w.rx + pad), dy = (p.y - w.pos.y) / (w.ry + pad);
                if (dx * dx + dy * dy < 1f) return true;
            }
            return false;
        }

        WickerStand AddStand(Vec2 at, int kind, int variant, bool grown, bool mine)
        {
            var s = new WickerStand(this) { kind = kind, variant = variant, grown = grown };
            s.pos = at.Round();
            if (mine)
            {
                s.group = "boss_add";
                map.Add(s);
            }
            else map.AddNow(s);
            stands.Add(s);
            return s;
        }

        int Reeds()
        {
            int n = 0;
            foreach (var s in stands)
                if (!s.removed && s.kind == 0) n++;
            return n;
        }

        /// Dry reed comes up where she has been.
        bool TryPlant(Vec2 at)
        {
            if (Reeds() >= MaxStands) return false;
            var b = ArenaBox;
            if (at.x < b.x + 22f || at.x > b.Right - 22f || at.y < b.y + 30f || at.y > b.Bottom - 16f) return false;
            if (InWater(at, 6f)) return false;
            var pl = map.player;
            if (pl != null && pl.pos.DistanceTo(at) < 30f) return false;
            if (pos.DistanceTo(at) < 12f) return false;
            if (cage != null && Math.Abs(cage.c.DistanceTo(at) - CageR) < 16f) return false;
            foreach (var s in stands)
                if (!s.removed && s.pos.DistanceSqTo(at) < 26f * 26f) return false;
            foreach (var f in fires)
                if (f.pos.DistanceSqTo(at) < 24f * 24f) return false;
            AddStand(at, 0, g.Rnd.Int(4), false, true);
            return true;
        }

        // ------------------------------------------------------------ fire

        /// Something is burning here for a while. Everything she makes catches from it, and so does she.
        void AddFire(Vec2 at, float r, float seconds, float warn = 0.25f, bool big = false)
        {
            if (dying || !active) return;
            var box = ArenaBox;
            if (!box.Grow(8f).Contains(at)) return;
            // The wet edge of the fen does not burn: there is always a strip along the fence
            // to walk on, so nothing she lights can pin anyone against it.
            at = new Vec2(Mth.Clamp(at.x, box.x + r + 8f, box.Right - r - 8f), Mth.Clamp(at.y, box.y + r + 12f, box.Bottom - r - 2f));
            if (InWater(at))
            {
                // the fen puts it out
                map.bullets.SparkAt(at + new Vec2(0, -2), Steam, 8);
                return;
            }
            foreach (var f in fires)
            {
                if (f.zone.done || f.pos.DistanceSqTo(at) > 9f * 9f) continue;
                // already burning here: it burns on
                float left = f.zone.fired ? f.zone.live - (f.zone.age - f.zone.warn) : f.zone.live;
                if (seconds > left) f.zone.live += seconds - left;
                return;
            }
            if (fires.Count >= MaxFires)
            {
                fires[0].zone.done = true;
                fires.RemoveAt(0);
            }
            var z = Pool(at, r, seconds, FireDps, FireCol, 1f, warn);
            fires.Add(new Fire { pos = at, r = r, zone = z, seed = g.Rnd.Int(1000), big = big, spitT = g.Rnd.Range(0.6f, 1.3f) });
        }

        /// One spark. Sparks do not fly straight: they flutter from side to side as they go,
        /// which makes them harder to slip past than to outwalk.
        void Ember(Vec2 from, Vec2 dir, float speed, float range)
        {
            ShootEx(new Bullets.Shot
            {
                pos = from, vel = dir * speed, dmg = EmberDmg, left = range, color = FireLight, radius = 2f,
                wave = EmberWave, wavePhase = g.Rnd.Float() * Mth.Tau,
            });
        }

        /// A spread of them round a direction.
        void EmberFan(Vec2 dir, int n, float spreadDeg, float speed, float range, float fromRadius)
        {
            float spread = Mth.DegToRad(spreadDeg);
            for (int i = 0; i < n; i++)
            {
                Vec2 d = dir.Rotated((n == 1 ? 0f : (float)i / (n - 1) - 0.5f) * spread);
                Ember(BodyCenter() + d * fromRadius, d, speed, range);
            }
        }

        /// Whatever goes up throws sparks: slow, short-lived, and they sting.
        void Embers(Vec2 at, int n, float speed, float range)
        {
            float turn = g.Rnd.Float() * Mth.Tau;
            for (int i = 0; i < n; i++)
            {
                Vec2 d = Vec2.FromAngle(turn + i * Mth.Tau / n);
                Ember(at + d * 8f, d, speed * g.Rnd.Range(0.85f, 1.1f), range);
            }
        }

        void AddScorch(Vec2 at, bool flip)
        {
            if (scorch.Count >= MaxScorch) scorch.RemoveAt(0);
            scorch.Add(new Mark { pos = at.Round(), kind = flip ? 1 : 0, flip = (scorch.Count & 1) == 0 });
        }

        void AddStub(Vec2 at, int kind)
        {
            if (stubs.Count >= MaxStubs) stubs.RemoveAt(0);
            stubs.Add(new Mark { pos = at.Round(), kind = kind });
        }

        void TickFire(float dt)
        {
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                var f = fires[i];
                if (f.zone.done)
                {
                    AddScorch(f.pos, (f.seed & 1) == 0);
                    fires.RemoveAt(i);
                    continue;
                }
                if (!f.zone.fired) continue;
                f.age += dt;
                // a real fire spits: one slow ember now and then, at whoever is near
                if (f.r >= 13f)
                {
                    f.spitT -= dt;
                    var pl = map.player;
                    if (f.spitT <= 0f && pl != null)
                    {
                        f.spitT = g.Rnd.Range(1.7f, 2.4f);
                        Vec2 from = f.pos + new Vec2(0, -2);
                        float dist = pl.Center().DistanceTo(from);
                        if (dist > 26f && dist < 160f)
                        {
                            Vec2 aim = Lead(pl, from, SpitSpeed) - from;
                            Ember(from, aim.Normalized().Rotated(g.Rnd.Range(-0.1f, 0.1f)), SpitSpeed, 170f);
                            map.bullets.SparkAt(from + new Vec2(0, -6), FireLight, 3);
                        }
                    }
                }
                // dry reed catches from it
                foreach (var s in stands)
                    if (!s.removed && !s.lit && s.grown && s.pos.DistanceTo(f.pos) < f.r + 9f) Ignite(s);
                foreach (var d in dolls)
                    if (!d.removed && d.pos.DistanceTo(f.pos) < f.r + 3f) d.Catch();
                if (cage != null && cage.locked)
                    foreach (var p in cage.posts)
                        if (!p.removed && p.Up && p.pos.DistanceTo(f.pos) < f.r + 5f) p.Burn(0.5f);
                // and so does she
                if (pos.DistanceTo(f.pos) < f.r + 9f) CatchFire();
            }
            for (int i = spreads.Count - 1; i >= 0; i--)
            {
                var sp = spreads[i];
                sp.t -= dt;
                if (sp.t > 0f)
                {
                    spreads[i] = sp;
                    continue;
                }
                spreads.RemoveAt(i);
                foreach (var s in stands)
                    if (!s.removed && !s.lit && s.grown && s.pos.DistanceTo(sp.pos) < 50f)
                    {
                        // the fire jumps: sparks along the way
                        map.bullets.ArcBetween(sp.pos + new Vec2(0, -6), s.pos + new Vec2(0, -6), FireLight);
                        Ignite(s);
                    }
            }
            for (int i = scorch.Count - 1; i >= 0; i--)
            {
                var m = scorch[i];
                m.t += dt;
                if (m.t > ScorchLife) scorch.RemoveAt(i);
                else scorch[i] = m;
            }
            for (int i = stubs.Count - 1; i >= 0; i--)
            {
                var m = stubs[i];
                m.t += dt;
                if (m.t > StubLife) stubs.RemoveAt(i);
                else stubs[i] = m;
            }
            for (int i = stands.Count - 1; i >= 0; i--)
                if (stands[i].removed) stands.RemoveAt(i);
            for (int i = dolls.Count - 1; i >= 0; i--)
                if (dolls[i].removed) dolls.RemoveAt(i);
        }

        /// A stand of dry reed (or one of her half-made figures) goes up.
        public void Ignite(WickerStand s)
        {
            if (s.removed || s.lit || dying || !active) return;
            s.lit = true;
            bool big = s.kind == 1;
            AddFire(s.pos, big ? 18f : 15f, big ? 6f : 4.5f, 0.35f, big);
            if (spreads.Count < 24) spreads.Add(new Spread { pos = s.pos, t = 0.9f });
            map.bullets.SparkAt(s.pos + new Vec2(0, -12), FireLight, 8);
            g.Sfx("spit", 0.55f, -8f);
            s.Remove();
        }

        /// She has gone through her own fire.
        void CatchFire()
        {
            if (phase >= 3 || singeT > 0f || steadyT > 0f || stunT > 0f || dying || !active || !hittable) return;
            if (state == "notice" || state == "rise" || state == "ignite") return;
            panic = true;
            Alights++;
            burnT = 3.2f;
            burnTick = 0f;
            singeT = 3.2f + 7f;
            Stun(3.2f, "ALIGHT: she is burning!");
            map.bullets.SparkAt(BodyCenter() + new Vec2(0, -30), FireLight, 30);
            g.Sfx("roar", 1.7f, -4f);
            Shake(3f);
            if (!toldAlight)
            {
                toldAlight = true;
                g.Toast("The Wickerwife is made of reeds too. Lead her through her own fire and she burns.");
            }
        }

        // ------------------------------------------------------------ the fight

        public override void Activate()
        {
            base.Activate();
            // one more stitch before she looks up
            Go("notice", 0.55f);
        }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            flinchT = Math.Max(0f, flinchT - dt);
            singeT = Math.Max(0f, singeT - dt);
            steadyT = Math.Max(0f, steadyT - dt);
            lashShow = Math.Max(0f, lashShow - dt);
            sinceHit += dt;
            HoldTheFence();
            TickFire(dt);
            TickCage(dt);
            for (int i = brands.Count - 1; i >= 0; i--)
            {
                var b = brands[i];
                b.t += dt;
                if (b.t >= b.dur) brands.RemoveAt(i);
                else brands[i] = b;
            }
            // alight for a moment: it eats at her the whole time
            if (burnT > 0f)
            {
                burnT -= dt;
                burnTick += dt;
                if (burnTick >= 0.25f)
                {
                    burnTick -= 0.25f;
                    TakeDamage(maxHp * 0.011f * 0.25f / StunMult, new HitInfo { dot = true });
                    map.bullets.SparkAt(BodyCenter() + new Vec2(g.Rnd.Range(-10f, 10f), g.Rnd.Range(-60f, -10f)), FireLight, 3);
                }
                if (dying) return;          // that was the end of her: the death throes have the sprite now
            }
            // caught in her own burning weave she is wide open, and a bonfire: it throws sparks
            // every way while she thrashes in it, so the opening is best taken from a little way off
            if (tangleT > 0f && !dying)
            {
                tangleT -= dt;
                tangleTick -= dt;
                if (stunT <= 0f) tangleT = 0f;
                else if (tangleTick <= 0f)
                {
                    tangleTick = 0.55f;
                    Embers(BodyCenter() + new Vec2(0, -6), 6, 78f, 150f);
                    map.bullets.SparkAt(BodyCenter() + new Vec2(0, -20), FireLight, 6);
                }
            }
            // alight for good: she is burning down, to the last thread
            if (Burning && !dying && stunT <= 0f)
            {
                // and bits of her come off, burning, toward whoever is near
                shedT -= dt;
                var pl = map.player;
                if (shedT <= 0f && pl != null && state != "rush_wind")
                {
                    shedT = 1.25f;
                    Vec2 from = BodyCenter() + new Vec2(0, -8);
                    Vec2 d = LeadRound(pl, from, 108f) - from;
                    if (d.LengthSq() > 1f)
                    {
                        d = d.Normalized().Rotated(g.Rnd.Range(-0.06f, 0.06f));
                        for (int k = -1; k <= 1; k++) Ember(from, d.Rotated(k * 0.17f), 108f - Math.Abs(k) * 8f, 190f);
                        map.bullets.SparkAt(from, FireLight, 4);
                    }
                }
            }
            if (Burning && !dying && hp > 1f)
            {
                hp = Math.Max(1f, hp - maxHp * 0.005f * dt);
                selfTick += dt;
                if (selfTick > 0.4f)
                {
                    selfTick = 0f;
                    map.bullets.SparkAt(BodyCenter() + new Vec2(g.Rnd.Range(-12f, 12f), g.Rnd.Range(-70f, -6f)), FireLight, 2);
                }
            }
            float want = phase >= 3 ? 0.62f + 0.08f * MathF.Sin(clock * 9f) : 0.34f + 0.05f * MathF.Sin(clock * 5f);
            if (state == "brand_wind" || state == "light_wind" || panic) want = 0.7f;
            glow = Mth.Lerp(glow, want, Math.Min(1f, 6f * dt));
            // once she has caught for good the fen goes dim round her, and she is the light in it
            dusk = Mth.Lerp(dusk, swapped ? 1f : 0f, Math.Min(1f, 1.4f * dt));
            Animate();
        }

        void Animate()
        {
            if (spr == null) return;
            string a;
            switch (state)
            {
                case "notice": a = "wait"; break;
                case "rise": a = "rise"; break;
                case "glide": a = flickHold > 0f ? "brand_throw" : arrived ? (flinchT > 0f ? "hit" : "idle") : "glide"; break;
                case "weave_tell": a = "weave_wind"; break;
                case "weaving": a = "weave"; break;
                case "brand_wind":
                case "light_wind": a = spr.name == "brand_wind" && !spr.done ? "brand_wind" : "brand_hold"; break;
                case "brand_throw":
                case "light_throw": a = "brand_throw"; break;
                case "lash_wind": a = "lash_wind"; break;
                case "lash": a = "lash"; break;
                case "call": a = "call"; break;
                case "rush_wind":
                case "clasp_wind": a = "rush_wind"; break;
                case "stride": a = "stride"; break;
                case "clasp": a = "clasp"; break;
                case "rush": a = "rush"; break;
                case "shed_wind": a = "panic"; break;
                case "shed": a = "hit"; break;
                case "ignite": a = "ignite"; break;
                case "stunned": a = panic ? "panic" : "dazed"; break;
                default: a = flinchT > 0f ? "hit" : "idle"; break;
            }
            spr.Play(a);
        }

        protected override void Fight(float dt, Player pl)
        {
            stateT -= dt;
            Vec2 to = pl.pos - pos;
            if (pendingIgnite && state != "ignite")
            {
                pendingIgnite = false;
                CancelAttack();
                Go("ignite", 0.95f);
                if (spr != null) spr.Play("ignite", true);
                g.Sfx("roar", 0.8f);
                Shake(4f);
                return;
            }
            switch (state)
            {
                case "notice":
                    if (stateT <= 0f)
                    {
                        Go("rise", 0.95f);
                        Face(pl.pos - pos);
                        if (spr != null) spr.Play("rise", true);
                        Shake(2f);
                        g.Sfx("build", 0.7f, -4f);
                    }
                    break;
                case "rise":
                    if (stateT <= 0f) Rest(pl, 1.2f);
                    break;
                case "ignite":
                    if (!swapped && stateT <= 0.5f)
                    {
                        SwapSheet();
                        // she goes up all at once: sparks every way, and no blow staggers her for a while
                        brk = 0f;
                        float turn = g.Rnd.Float() * Mth.Tau;
                        for (int i = 0; i < 14; i++)
                        {
                            Vec2 d = Vec2.FromAngle(turn + i * Mth.Tau / 14f);
                            Ember(BodyCenter() + new Vec2(0, -10) + d * 14f, d, 92f, 200f);
                        }
                    }
                    if (stateT <= 0f)
                    {
                        ignited = true;
                        Rest(pl, 0.5f);
                    }
                    break;
                case "idle":
                    FaceX(to.x);
                    if (stateT <= 0f) Rest(pl, 0.4f);
                    break;
                case "glide":
                    Glide(dt, pl);
                    if (stateT <= 0f) NextAttack(pl);
                    break;
                case "weave_tell":
                    FaceX(to.x);
                    if (cage != null) cage.c = CageCentre(pl);
                    if (stateT <= 0f) LockCage(pl);
                    break;
                case "weaving":
                    Weaving(dt, pl);
                    break;
                case "light_wind":
                    if (stateT <= 0f)
                    {
                        if (cage != null) Throw(cage.c, LightFlight);
                        Go("light_throw", LightFlight + 0.05f);
                        if (spr != null) spr.Play("brand_throw", true);
                        g.Sfx("swing", 1.2f, -2f);
                    }
                    break;
                case "light_throw":
                    if (stateT <= 0f) Rest(pl, 1.1f);
                    break;
                case "brand_wind":
                    if (stateT <= 0f)
                    {
                        foreach (var at in aimAt) Throw(at, 0.6f);
                        aimAt.Clear();
                        pending.Clear();
                        // sparks come off the brand as she swings it: a slow fan, wide enough to stand between
                        Vec2 at0 = LeadRound(pl, BodyCenter() + new Vec2(0, -6), 108f) - (BodyCenter() + new Vec2(0, -6));
                        if (at0.LengthSq() > 1f) EmberFan(at0.Normalized(), phase == 1 ? 5 : 7, phase == 1 ? 50f : 74f, 108f, 210f, 18f);
                        Go("brand_throw", 0.45f);
                        if (spr != null) spr.Play("brand_throw", true);
                        g.Sfx("swing", 1.2f, -2f);
                    }
                    break;
                case "brand_throw":
                    if (stateT <= 0f) Rest(pl, 1.0f);
                    break;
                case "lash_wind":
                    if (stateT <= 0f)
                    {
                        Go("lash", 0.5f);
                        if (spr != null) spr.Play("lash", true);
                        pending.Clear();
                    }
                    break;
                case "lash":
                    if (stateT <= 0f) Rest(pl, 1.0f);
                    break;
                case "call":
                    StirBirths();
                    if (!called && stateT <= 0.4f)
                    {
                        called = true;
                        RaiseDolls();
                    }
                    if (stateT <= 0f) Rest(pl, 0.9f);
                    break;
                case "shed_wind":
                    if (stateT <= 0f)
                    {
                        foreach (var at in aimAt) Throw(at, 0.7f);
                        aimAt.Clear();
                        pending.Clear();
                        Go("shed", 0.4f);
                        g.Sfx("shotgun", 0.6f, -6f);
                    }
                    break;
                case "shed":
                    if (stateT <= 0f) Rest(pl, 1.1f);
                    break;
                case "stride":
                    Stride(dt, pl);
                    break;
                case "clasp_wind":
                    if (stateT <= 0f)
                    {
                        Go("clasp", 0.45f);
                        if (spr != null) spr.Play("clasp", true);
                        pending.Clear();
                        g.Sfx("swing", 0.8f);
                    }
                    break;
                case "clasp":
                    if (stateT <= 0f) Rest(pl, 1.1f);
                    break;
                case "rush_wind":
                    if (stateT <= 0f)
                    {
                        Go("rush", 3f);
                        rushHit = false;
                        crashed = false;
                        trailD = 0f;
                        g.Sfx("roar", 1.5f, -4f);
                    }
                    break;
                case "rush":
                    Rush(dt, pl);
                    break;
                default:
                    if (stateT <= 0f) Rest(pl, 0.5f);
                    break;
            }
        }

        /// Where the player will be when something thrown from here at this speed gets there, if he keeps walking as he is.
        static Vec2 Lead(Player pl, Vec2 from, float speed)
        {
            Vec2 at = pl.Center();
            float t = 0f;
            for (int i = 0; i < 3; i++)
            {
                t = Math.Min(1.4f, at.DistanceTo(from) / speed);
                at = pl.Center() + pl.velocity * t;
            }
            return at;
        }

        /// The same, for someone walking a circle round her: where the circle will have taken him.
        /// Anyone who keeps circling the same way walks into it; turning back is the answer.
        Vec2 LeadRound(Player pl, Vec2 from, float speed)
        {
            Vec2 r0 = pl.Center() - pos;
            float R = r0.Length();
            if (R < 24f) return Lead(pl, from, speed);
            Vec2 rad = r0 / R;
            Vec2 tan = new Vec2(-rad.y, rad.x);
            float w = pl.velocity.Dot(tan) / R, vr = pl.velocity.Dot(rad);
            Vec2 at = pl.Center();
            for (int i = 0; i < 3; i++)
            {
                float t = Math.Min(1.4f, at.DistanceTo(from) / speed);
                float rr = Math.Max(30f, R + vr * t * 0.5f);
                at = pos + r0.Rotated(w * t) * (rr / R);
            }
            return at;
        }

        void FaceX(float dx)
        {
            if (Math.Abs(dx) < 6f) return;
            Face(new Vec2(dx, 0f));
        }

        /// The gap after an attack: she drifts to a new place, and can be hit freely.
        void Rest(Player pl, float seconds)
        {
            Vec2 away = pos - pl.pos;
            if (away.LengthSq() < 4f) away = Vec2.Up;
            float turn = g.Rnd.Range(0.35f, 1.0f) * (g.Rnd.Chance(0.5f) ? 1f : -1f);
            // alight, she comes straight on and past; before that she keeps her distance and circles
            if (Burning) glideTo = Keep(pl.pos - away.Normalized() * 40f);
            else
            {
                // The view is wide and low, and the top of it is under the boss bar: she keeps
                // to one side of the player or the other, never far above, so she can be seen.
                Vec2 off = away.Normalized().Rotated(turn) * 112f;
                float side = off.x >= 0f ? 1f : -1f;
                if (Math.Abs(off.x) < 88f) off.x = side * 88f;
                off.y = Mth.Clamp(off.y * 0.5f, -12f, 40f);
                Vec2 want = pl.pos + off;
                Vec2 kept = Keep(want);
                if (Math.Abs(kept.x - want.x) > 30f)
                {
                    // no room on that side
                    off.x = -off.x;
                    kept = Keep(pl.pos + off);
                }
                glideTo = kept;
            }
            arrived = false;
            Go("glide", phase >= 3 ? seconds * 0.75f : seconds);
            flickAt = seconds >= 0.9f && active ? stateT * 0.55f : -1f;
            flicked = false;
        }

        Vec2 Keep(Vec2 p)
        {
            var b = ArenaBox;
            return new Vec2(Mth.Clamp(p.x, b.x + 30f, b.Right - 30f), Mth.Clamp(p.y, b.y + 62f, b.Bottom - 16f));
        }

        /// She walks through what she has woven: reeds and hurdles part for her. Only the fence stops her.
        void Drift(Vec2 motion)
        {
            Vec2 c = map.physics.Move(new Vec2(body.x, body.y), body.r, motion, Collider.World, body, out _);
            Vec2 p = Keep(c + new Vec2(0, bodyY));
            Teleport(p);
        }

        void Glide(float dt, Player pl)
        {
            // on the way she flicks sparks off her fingers: a small fan, thrown where the player is heading
            if (flickAt >= 0f && stateT <= flickAt + 0.36f)
            {
                if (flickHold <= 0f && !flicked && stateT > flickAt)
                {
                    flickHold = 0.62f;
                    FaceX(pl.pos.x - pos.x);
                    if (spr != null) spr.Play("brand_throw", true);
                    map.bullets.SparkAt(BodyCenter() + new Vec2(FaceSign * 10f, -40f), FireLight, 8);
                    g.Sfx("reload", 1.5f, -8f);
                }
                if (!flicked && stateT <= flickAt)
                {
                    flicked = true;
                    Vec2 from = BodyCenter() + new Vec2(0, -6);
                    Vec2 aim = LeadRound(pl, from, 108f) - from;
                    if (aim.LengthSq() > 1f) EmberFan(aim.Normalized(), phase == 1 ? 6 : phase == 2 ? 8 : 7, phase == 1 ? 45f : phase == 2 ? 64f : 66f, 108f, 210f, 18f);
                    g.Sfx("spit", 1.3f, -6f);
                }
            }
            if (flickHold > 0f)
            {
                flickHold -= dt;
                return;
            }
            Vec2 mv = glideTo - pos;
            float d = mv.Length();
            if (d < 3f || arrived)
            {
                FaceX(pl.pos.x - pos.x);
                arrived = true;
                return;
            }
            // a long way to go: she hurries, so she is never out of sight for long
            float step = Math.Min(d, GlideSpeed * (d > 80f && !Burning ? 2.1f : 1f) * dt);
            Vec2 dir = mv / d;
            Vec2 before = pos;
            Drift(dir * step);
            FaceX(dir.x);
            float moved = pos.DistanceTo(before);
            if (moved < step * 0.3f) arrived = true;         // against the fence: stop here
            travelled += moved;
            if (travelled > 56f)
            {
                travelled = 0f;
                if (!Burning) TryPlant(pos - dir * 16f + new Vec2(0, 2));
            }
            Trail(moved, 26f, 2.6f);
            if (Burning && pl.pos.DistanceTo(pos) < 19f) pl.TakeDamage(Dmg(14f) * dt, new HitInfo { dot = true });
        }

        /// She comes for you, in a straight line, through whatever is in the way. This is
        /// the walk to lead through fire. At the end of it her arms close on whoever is there.
        void Stride(float dt, Player pl)
        {
            Vec2 mv = pl.pos - pos;
            float d = mv.Length();
            if (d < 30f || stateT <= 0f)
            {
                float w = 0.6f;
                var z = Blast(pos + new Vec2(0, -4), 44f, w, 20f, Straw);
                z.follow = this;
                z.followOffset = new Vec2(0, -4);
                pending.Clear();
                pending.Add(z);
                Go("clasp_wind", Wait(w));
                g.Sfx("swing", 0.6f, -2f);
                return;
            }
            Vec2 dir = mv / d;
            Vec2 before = pos;
            Drift(dir * (def.speed * (phase == 1 ? 1.12f : 1.2f)) * dt);
            FaceX(dir.x);
            float moved = pos.DistanceTo(before);
            travelled += moved;
            if (travelled > 56f)
            {
                travelled = 0f;
                TryPlant(pos - dir * 16f + new Vec2(0, 2));
            }
        }

        /// Once she is alight she leaves fire where she goes.
        void Trail(float moved, float every, float seconds)
        {
            if (!Burning) return;
            trailD += moved;
            if (trailD < every) return;
            trailD = 0f;
            AddFire(pos + new Vec2(0, -2), 11f, seconds, 0.3f);
        }

        void NextAttack(Player pl)
        {
            if (plan.Count == 0)
            {
                if (phase == 1) plan.AddRange(new[] { "cage", "brand", "stride", "cage", "lash", "brand" });
                else if (phase == 2) plan.AddRange(new[] { "call", "cage", "brand", "call", "stride", "cage", "call", "lash", "brand" });
                else plan.AddRange(new[] { "cage", "shed", "lash", "call" });
            }
            string a = plan[0];
            plan.RemoveAt(0);
            FaceX(pl.pos.x - pos.x);
            switch (a)
            {
                case "cage": BeginCage(pl); break;
                case "brand": BeginBrand(pl); break;
                case "lash": BeginLash(pl); break;
                case "shed": BeginShed(pl); break;
                case "stride":
                    Go("stride", phase == 1 ? 2.3f : 2.6f);
                    travelled = 30f;
                    g.Sfx("roar", 1.25f, -8f);
                    break;
                case "call":
                    if (dolls.Count > MaxDolls - 2)
                    {
                        // her children are all still out: something else instead
                        BeginBrand(pl);
                        break;
                    }
                    called = false;
                    PickBirths(pl);
                    Go("call", 1.0f);
                    if (spr != null) spr.Play("call", true);
                    g.Sfx("roar", 1.9f, -8f);
                    break;
            }
        }

        /// Whatever she was in the middle of is over.
        void CancelAttack()
        {
            foreach (var z in pending)
                if (!z.fired) z.done = true;
            pending.Clear();
            aimAt.Clear();
            lashShow = 0f;
            flickHold = 0f;
            flickAt = -1f;
            foreach (var b in births)
                if (b.from != null) b.from.stirring = false;
            births.Clear();
            if (cage != null) Unravel();
        }

        // ---- the cage

        Vec2 CageCentre(Player pl)
        {
            var b = ArenaBox;
            float m = CageR - 16f;
            Vec2 p = pl.pos + new Vec2(0, -2);
            return new Vec2(Mth.Clamp(p.x, b.x + m, b.Right - m), Mth.Clamp(p.y, b.y + m, b.Bottom - m));
        }

        Vec2 PostAt(Cage c, int i) => c.c + Vec2.FromAngle(c.gapAngle + (i - 0.5f) * Mth.Tau / CageN) * CageR;

        bool PostFits(Vec2 p)
        {
            var b = ArenaBox;
            return p.x > b.x + 4f && p.x < b.Right - 4f && p.y > b.y + 8f && p.y < b.Bottom - 2f;
        }

        static float AwayFromLine(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 d = b - a;
            float len2 = d.LengthSq();
            float t = len2 <= 0.0001f ? 0f : Mth.Clamp((p - a).Dot(d) / len2, 0f, 1f);
            return p.DistanceTo(a + d * t);
        }

        bool GapOpen(Cage c)
        {
            Vec2 p0 = PostAt(c, 0), p1 = PostAt(c, 1);
            if (!PostFits(p0 + (p0 - c.c) * 0.5f) || !PostFits(p1 + (p1 - c.c) * 0.5f)) return false;
            Vec2 d = Vec2.FromAngle(c.gapAngle);
            foreach (var st in stands)
                if (!st.removed && st.kind == 1 && AwayFromLine(st.pos, c.c + d * (CageR - 20f), c.c + d * (CageR + 30f)) < 22f) return false;
            return true;
        }

        void BeginCage(Player pl)
        {
            if (cage != null) Unravel();              // never two at once
            cage = new Cage { c = CageCentre(pl) };
            Go("weave_tell", Wait(phase == 1 ? 0.6f : phase == 2 ? 0.5f : 0.42f));
            g.Sfx("swing", 0.6f, -2f);
        }

        void LockCage(Player pl)
        {
            var c = cage;
            c.c = CageCentre(pl);
            c.locked = true;
            cagesWoven++;
            // The gap is left more or less where the player was heading: generous the first
            // times, less so later. A player standing still gets it on the side away from her.
            Vec2 heading = pl.velocity.LengthSq() > 100f ? pl.velocity.Normalized() : (c.c - pos).Normalized();
            if (heading.LengthSq() < 0.5f) heading = Vec2.Down;
            float off = phase == 1 ? 0.7f : phase == 2 ? 1.2f : 1.7f;
            c.gapAngle = heading.Angle() + g.Rnd.Range(-off, off);
            // the gap has to be on open ground, not against the fence
            // (nor where one of her half-made figures stands in it)
            float step = Mth.Tau / CageN;
            for (int k = 0; k < CageN; k++)
            {
                if (GapOpen(c)) break;
                c.gapAngle += step;
            }
            // dry reed standing in the way out lies down
            Vec2 gd = Vec2.FromAngle(c.gapAngle);
            foreach (var st in stands)
            {
                if (st.removed || st.lit || st.kind != 0) continue;
                if (AwayFromLine(st.pos, c.c + gd * (CageR - 20f), c.c + gd * (CageR + 30f)) > 19f) continue;
                map.bullets.SparkAt(st.pos + new Vec2(0, -10), Straw, 10);
                AddStub(st.pos, 0);
                st.Remove();
            }
            float rise = phase == 1 ? 0.34f : 0.28f;
            float gap = phase == 1 ? 2.3f : phase == 2 ? 1.8f : 1.55f;
            c.upAt = rise + 0.16f;
            c.shutAt = c.upAt + gap;
            for (int i = 0; i < CageN; i++)
            {
                Vec2 at = PostAt(c, i);
                if (!PostFits(at)) continue;
                bool isGap = i <= 1;
                // the far side comes up first and the weave runs round both ways to the gap
                float ang = Math.Abs(Mth.AngleDiff(c.gapAngle, (at - c.c).Angle()));
                float k = 1f - Mth.Clamp((ang - step * 1.5f) / (Mth.Pi - step * 1.5f), 0f, 1f);
                var p = new WickerPost(this)
                {
                    index = i, gap = isGap,
                    startAt = isGap ? c.upAt : rise * k,
                    solidAt = isGap ? c.shutAt : rise * k + 0.16f,
                };
                Spawn(p, at.Round());
                c.posts.Add(p);
            }
            Go("weaving", c.shutAt + 0.05f);
            g.Sfx("build", 1.3f, -2f);
            Shake(2f);
            // the first times, say it where he is looking: the words along the top would cover the cage
            if (cagesWoven <= 2) map.bullets.Text(pl.pos + new Vec2(0, -42), "A CAGE: out through the gap!", Gold);
        }

        bool InCage(Vec2 feet) => cage != null && feet.DistanceTo(cage.c) < CageR - 6f;

        void Weaving(float dt, Player pl)
        {
            var c = cage;
            if (c == null)
            {
                Rest(pl, 0.6f);
                return;
            }
            FaceX(c.c.x - pos.x);
            // She will not stand next to something she is about to set alight: she takes her
            // place beside it, level with it, where she can be seen at her work. (Alight, she
            // goes further off, to take a run at it.)
            if (c.side == 0f)
            {
                c.side = pos.x >= c.c.x ? 1f : -1f;
                float far = CageR + (Burning ? 82f : 58f);
                var box = ArenaBox;
                float x = c.c.x + c.side * far;
                if (x < box.x + 30f || x > box.Right - 30f) c.side = -c.side;
                c.stand = Keep(c.c + new Vec2(c.side * far, 4f));
            }
            Vec2 mv = c.stand - pos;
            float left = mv.Length();
            if (left > 2f)
            {
                float sp = Burning ? 130f : GlideSpeed * (left > 50f ? 2.2f : 1.4f);
                Vec2 before = pos;
                Drift(mv / left * Math.Min(left, sp * dt));
                Trail(pos.DistanceTo(before), 30f, 2.4f);
            }
            Vec2 feet = pl.pos + new Vec2(0, -2);
            bool inside = InCage(feet);
            if (c.age > c.upAt && !inside)
            {
                // nobody in it: no sense waiting
                c.outT += dt;
                if (!toldGap && c.outT > 0.1f)
                {
                    toldGap = true;
                    map.bullets.Text(pl.pos + new Vec2(0, -40), "OUT IN TIME", Gold);
                }
                if (c.outT > 0.45f && c.age < c.shutAt - 0.25f)
                {
                    float cut = c.shutAt - 0.25f - c.age;
                    c.shutAt -= cut;
                    stateT -= cut;
                    foreach (var p in c.posts)
                        if (p.gap) p.solidAt = c.shutAt;
                }
            }
            else c.outT = 0f;
            if (stateT > 0f) return;
            // the gap is shut
            c.shut = true;
            c.caged = inside;
            if (inside) Caged++;
            else Escapes++;
            g.Sfx("gate", 1.4f, -4f);
            if (inside)
            {
                map.bullets.Text(c.c + new Vec2(0, -46), "CAGED: cut a wall!", Gold);
                if (!toldCage)
                {
                    toldCage = true;
                    g.Toast(Burning ? "Caged, and she is coming. Cut a wall down, or roll just as she strikes."
                                    : "She lights a cage once it has shut. Leave by the gap in time, or cut a wall down.");
                }
            }
            if (Burning) BeginRush(pl);
            else
            {
                float w = Wait(0.65f);
                c.blast = map.zones.Blast(c.c, CageR - 7f, w + LightFlight, Dmg(30f), FireCol, "boss");
                c.blast.onFire = _ => BurnCage(true);
                Go("light_wind", w);
                if (spr != null) spr.Play("brand_wind", true);
            }
        }

        void TickCage(float dt)
        {
            if (cage == null || !cage.locked) return;
            cage.age += dt;
            // whatever happens, a cage does not stand for long
            if (cage.age > 14f) Unravel();
        }

        /// The cage goes up: every hurdle burns, and some of them go on burning.
        void BurnCage(bool sound)
        {
            var c = cage;
            if (c == null) return;
            cage = null;
            int n = 0;
            foreach (var p in c.posts)
            {
                if (p.removed) continue;
                p.Burn(0.45f + 0.03f * (n % 5));
                if (n % 2 == 0) AddFire(p.pos + new Vec2(0, -2), 12f, 3.4f, 0f);
                n++;
            }
            if (c.lane != null) c.lane.done = true;
            if (c.blast != null && !c.blast.fired) c.blast.done = true;
            map.bullets.SparkAt(c.c + new Vec2(0, -8), FireLight, 40);
            for (int i = 0; i < 20; i++)
            {
                Vec2 d = Vec2.FromAngle(c.gapAngle + (i + 0.5f) * Mth.Tau / 20f);
                Ember(c.c + d * (CageR + 8f), d, 72f, 110f);
            }
            foreach (var s in stands)
                if (!s.removed && !s.lit && s.grown && s.pos.DistanceTo(c.c) < CageR + 4f) Ignite(s);
            if (sound)
            {
                g.Sfx("break", 0.8f, -2f);
                Shake(4f);
            }
        }

        /// She lost the thread: the cage comes apart without burning.
        void Unravel()
        {
            var c = cage;
            if (c == null) return;
            cage = null;
            if (c.blast != null && !c.blast.fired) c.blast.done = true;
            if (c.lane != null) c.lane.done = true;
            foreach (var p in c.posts)
                if (!p.removed) p.Wither();
        }

        /// A hurdle was cut down (called after the step in which the blow landed).
        public void PostCut(WickerPost p)
        {
            if (p.removed) return;
            map.bullets.SparkAt(p.pos + new Vec2(0, -10), Straw, 14);
            AddStub(p.pos, 0);
            Cuts++;
            g.Sfx("chop", 1.2f, -2f);
            if (!toldCut)
            {
                toldCut = true;
                map.bullets.Text(p.pos + new Vec2(0, -34), "CUT: out you go", Gold);
            }
            p.Remove();
        }

        public void PostGone(WickerPost p, bool burnt)
        {
            AddStub(p.pos, burnt ? 1 : 0);
            if (burnt) AddScorch(p.pos + new Vec2(0, 1), (p.index & 1) == 0);
        }

        // ---- brands

        /// Fire in the air, on its way to a place that is already marked.
        void Throw(Vec2 to, float flight)
        {
            if (brands.Count >= MaxBrands) brands.RemoveAt(0);
            Vec2 hand = pos + new Vec2(FaceSign * 14f, -6f);
            brands.Add(new Brand { from = hand, to = to, dur = flight, spin = g.Rnd.Int(4) });
        }

        /// Mark where a brand will land; the ground burns there afterwards.
        void MarkBrand(Vec2 at, float warn, float seconds, bool scrap = false)
        {
            at = ClampToArena(at, 12f);
            var z = map.zones.Blast(at, 19f, warn, Dmg(16f), FireCol, "boss");
            z.onFire = zz =>
            {
                // a brand makes a proper fire, one that spits; a scrap shed off her burns low
                AddFire(zz.pos, scrap ? 12.5f : 15f, seconds, 0f);
                Embers(zz.pos, scrap ? 3 : 6, 62f, 64f);
                map.bullets.SparkAt(zz.pos + new Vec2(0, -4), FireLight, 12);
                g.Sfx("spit", 0.7f, -6f);
            };
            pending.Add(z);
            aimAt.Add(at);
        }

        void BeginBrand(Player pl)
        {
            float w = Wait(phase == 1 ? 0.62f : 0.55f);
            pending.Clear();
            aimAt.Clear();
            Vec2 lead = pl.pos + pl.velocity * 0.85f;
            MarkBrand(pl.pos, w + 0.6f, 5f);
            if (lead.DistanceTo(pl.pos) < 30f) lead = pl.pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * 44f;
            MarkBrand(lead, w + 0.6f, 5f);
            if (phase >= 2)
            {
                // and one to cut off the way back
                Vec2 back = pl.pos - (lead - pl.pos).Normalized() * 46f;
                MarkBrand(back, w + 0.6f, 5f);
            }
            Go("brand_wind", w);
            if (spr != null) spr.Play("brand_wind", true);
            g.Sfx("reload", 0.6f, -6f);
        }

        /// Alight, she sheds burning reed in every direction.
        void BeginShed(Player pl)
        {
            float w = Wait(0.7f);
            pending.Clear();
            aimAt.Clear();
            float turn = g.Rnd.Float() * Mth.Tau;
            for (int i = 0; i < 6; i++)
            {
                Vec2 at = pl.pos + Vec2.FromAngle(turn + i * Mth.Tau / 6f) * (i % 2 == 0 ? 34f : 70f);
                MarkBrand(at, w + 0.7f, 4f, true);
            }
            Go("shed_wind", w);
            g.Sfx("roar", 1.6f, -6f);
        }

        // ---- the lash

        void BeginLash(Player pl)
        {
            Vec2 o = pos + new Vec2(0, -4);
            Vec2 to = pl.pos + new Vec2(0, -2) - o;
            lashDir = to.LengthSq() > 1f ? to.Normalized() : new Vec2(FaceSign, 0);
            Face(lashDir);
            lashFrom = o + lashDir * 16f;
            lashLen = Mth.Clamp(to.Length() + 60f, 130f, 190f);
            var z = Lane(lashFrom, lashFrom + lashDir * lashLen, 20f, 0.68f, 18f, Straw);
            z.onFire = _ => Lashed();
            pending.Clear();
            pending.Add(z);
            Go("lash_wind", Wait(0.68f));
            if (spr != null) spr.Play("lash_wind", true);
            g.Sfx("swing", 0.7f, -2f);
        }

        void Lashed()
        {
            lashShow = 0.5f;
            g.Sfx("swing", 1.5f);
            Shake(2f);
            map.bullets.SparkAt(lashFrom + lashDir * lashLen, Straw, 10);
            if (Burning)
            {
                // alight, it leaves a line of fire
                for (int i = 1; i <= 4; i++) AddFire(lashFrom + lashDir * (lashLen * i / 4.2f), 11f, 3f, 0.25f);
            }
            else
            {
                // dry reed comes up where it went
                TryPlant(lashFrom + lashDir * (lashLen * 0.5f) + lashDir.Orthogonal() * 4f);
                TryPlant(lashFrom + lashDir * (lashLen * 0.92f));
            }
        }

        // ---- her children

        /// Where her children will get up: out of stands of dry reed near the player if there
        /// are any, otherwise out of the ground, and on the far side of him from her.
        void PickBirths(Player pl)
        {
            births.Clear();
            int n = Math.Min(2, MaxDolls - dolls.Count);
            Vec2 away = pl.pos - pos;
            away = away.LengthSq() > 4f ? away.Normalized() : Vec2.Down;
            for (int i = 0; i < n; i++)
            {
                WickerStand from = null;
                float best = 1e9f;
                foreach (var st in stands)
                {
                    if (st.removed || st.lit || !st.grown || st.kind != 0 || st.stirring) continue;
                    float dp = st.pos.DistanceTo(pl.pos);
                    if (dp < 58f || dp > 150f || st.pos.DistanceTo(pos) < 64f) continue;
                    if (cage != null && st.pos.DistanceTo(cage.c) < CageR + 14f) continue;
                    float score = Math.Abs(dp - 96f) - (st.pos - pl.pos).Normalized().Dot(away) * 30f;
                    if (score < best) { best = score; from = st; }
                }
                Vec2 at;
                if (from != null)
                {
                    at = from.pos;
                    from.stirring = true;
                }
                else
                {
                    at = ClampToArena(pos + new Vec2((i == 0 ? -1f : 1f) * 38f, 10f + i * 6f), 20f);
                    float side = i == 0 ? -1f : 1f;
                    for (int k = 0; k < 10; k++)
                    {
                        Vec2 q = ClampToArena(pl.pos + away.Rotated(side * g.Rnd.Range(0.35f, 1.5f)) * g.Rnd.Range(84f, 112f), 22f);
                        if (q.DistanceTo(pl.pos) < 62f || q.DistanceTo(pos) < 60f || InWater(q, 5f)) continue;
                        if (births.Count > 0 && q.DistanceTo(births[0].at) < 40f) continue;
                        if (map.physics.Blocked(q + new Vec2(0, -4), 6f, Collider.Solid)) continue;
                        if (map.zones.Dangerous(q, 6f)) continue;
                        at = q;
                        break;
                    }
                }
                births.Add(new Birth { at = at, from = from });
            }
        }

        /// The ground (or the reeds) moves where they are about to get up.
        void StirBirths()
        {
            if (called) return;
            foreach (var b in births)
            {
                if (b.from != null && !b.from.removed) b.from.Stir();
                if (g.Rnd.Chance(0.3f)) map.bullets.SparkAt(b.at + new Vec2(g.Rnd.Range(-6f, 6f), -2f), Straw, 1);
            }
        }

        void RaiseDolls()
        {
            int n = 0;
            foreach (var b in births)
            {
                if (dolls.Count >= MaxDolls) break;
                if (b.from != null)
                {
                    if (b.from.removed || b.from.lit) continue;       // it burnt before they could get up
                    b.from.Remove();
                    AddStub(b.at, 0);
                }
                var d = Spawn(new WickerDoll(this), b.at);
                dolls.Add(d);
                map.bullets.SparkAt(b.at + new Vec2(0, -6), Straw, 10);
                n++;
            }
            foreach (var b in births)
                if (b.from != null && !b.from.removed) b.from.stirring = false;
            births.Clear();
            if (n > 0) g.Sfx("build", 1.6f, -4f);
            if (!toldDoll && n > 0)
            {
                toldDoll = true;
                Say("Up you get, my loves");
            }
        }

        /// A doll is about to go up: mark the ground it will take with it.
        public Zone DollMark(WickerDoll d, float warn)
        {
            var z = map.zones.Blast(d.pos + new Vec2(0, -2), 25f, warn, Dmg(18f), FireCol, "boss");
            z.follow = d;
            z.followOffset = new Vec2(0, -2);
            z.onFire = _ => DollBurst(d);
            return z;
        }

        void DollBurst(WickerDoll d)
        {
            if (d.removed || d.dead) return;
            Vec2 at = d.pos;
            DollBursts++;
            AddFire(at + new Vec2(0, -2), 15f, 4f, 0f);
            Embers(at + new Vec2(0, -2), 8, 70f, 84f);
            map.bullets.SparkAt(at + new Vec2(0, -8), FireLight, 22);
            g.Sfx("break", 1.5f, -4f);
            foreach (var s in stands)
                if (!s.removed && !s.lit && s.grown && s.pos.DistanceTo(at) < 30f) Ignite(s);
            if (cage != null && cage.locked)
                foreach (var p in cage.posts)
                    if (!p.removed && p.Up && p.pos.DistanceTo(at) < 30f) p.Burn(0.4f);
            // a child going up beside her lights her too
            if (pos.DistanceTo(at) < 36f) CatchFire();
            d.Remove();
        }

        // ---- alight: she runs at her own cage

        void BeginRush(Player pl)
        {
            var c = cage;
            Vec2 to = c.c - pos;
            rushDir = to.LengthSq() > 4f ? to.Normalized() : new Vec2(FaceSign, 0);
            Face(rushDir);
            rushEnd = Keep(c.c + rushDir * (CageR + 26f));
            float w = Wait(0.8f);
            Vec2 o = pos + new Vec2(0, -4);
            // The marks on the ground fill as she comes, and are nearly full when she strikes. The
            // blow itself is dealt in Rush, where she is; the marks are taken up the moment she lands.
            float mark = (w + to.Length() / RushSpeed) * 1.25f + 0.2f;
            c.lane = map.zones.Lane(o + rushDir * 14f, rushEnd + new Vec2(0, -4), 34f, mark, Dmg(20f), accent, "boss");
            c.blast = map.zones.Blast(c.c, CageR - 7f, mark, Dmg(26f), accent, "boss");
            Go("rush_wind", w);
            g.Sfx("roar", 1.3f, -4f);
        }

        void Rush(float dt, Player pl)
        {
            float speed = RushSpeed;
            Vec2 before = pos;
            Drift(rushDir * speed * dt);
            float moved = pos.DistanceTo(before);
            Trail(moved, 34f, 2.4f);
            var c = cage;
            if (c != null && c.lane != null) c.lane.pos = pos + new Vec2(0, -4) + rushDir * 14f;
            if (!rushHit && Touch(pl, 22f, 20f, rushDir)) rushHit = true;
            if (!crashed && c != null && (pos.DistanceTo(c.c) < 16f || (c.c - pos).Dot(rushDir) < 0f))
            {
                crashed = true;
                Vec2 feet = pl.pos + new Vec2(0, -2);
                bool inside = feet.DistanceTo(c.c) < CageR - 6f;
                int standing = 0;
                foreach (var p in c.posts)
                    if (!p.removed) standing++;
                BurnCage(true);
                if (inside)
                {
                    if (pl.invuln <= 0f) pl.TakeDamage(Dmg(26f), new HitInfo { hasDir = true, dir = (feet - pos).Normalized() });
                }
                else if (standing >= 5)
                {
                    // nobody home: she is caught in it herself
                    Tangles++;
                    Teleport(Keep(c.c + new Vec2(0, 4)));
                    Stun(2.8f, "TANGLED: she is caught in her own weave!");
                    tangleT = 2.8f;
                    tangleTick = 0.35f;
                    if (!toldTangle)
                    {
                        toldTangle = true;
                        g.Toast("She ran into her own empty cage. Get out of every cage and she will do it again.");
                    }
                    return;
                }
            }
            if (moved < speed * dt * 0.3f || pos.DistanceTo(rushEnd) < 8f || (rushEnd - pos).Dot(rushDir) < 0f || stateT <= 0f)
            {
                if (cage != null) BurnCage(false);
                Rest(pl, 1.4f);
            }
        }

        // ---- the fence

        /// Hurdles come up out of the ground beside the player, and a body pressed between
        /// two solid things can be squeezed through the thin fence round the field. A fight
        /// cannot end with the player locked outside it, so anyone squeezed out is set back in.
        void HoldTheFence()
        {
            var pl = map.player;
            if (pl == null || pl.dead) return;
            var b = ArenaBox;
            // (how far feet can go on each side, measured: the fence is not the same thickness all round)
            float x0 = b.x - 4.5f, x1 = b.Right + 4.5f, y0 = b.y + 0.5f, y1 = b.Bottom + 9.5f;
            Vec2 p = pl.pos;
            if (p.x >= x0 - 2f && p.x <= x1 + 2f && p.y >= y0 - 2f && p.y <= y1 + 2f) return;
            pl.Teleport(new Vec2(Mth.Clamp(p.x, x0 + 2f, x1 - 2f), Mth.Clamp(p.y, y0 + 2f, y1 - 2f)));
        }

        // ------------------------------------------------------------ taking hits

        protected override float DamageMult(HitInfo info)
        {
            if (!info.dot)
            {
                if ((state == "idle" || state == "glide") && sinceHit > 0.8f) flinchT = 0.16f;
                sinceHit = 0f;
            }
            return phase >= 3 ? 1.5f : 1f;           // the ember is bare
        }

        protected override void OnStunned()
        {
            CancelAttack();
            if (phase >= 3 && !ignited && !pendingIgnite)
            {
                // knocked flat in the middle of catching: she has caught all the same
                if (!swapped) SwapSheet();
                ignited = true;
            }
        }

        protected override void OnStunEnd()
        {
            panic = false;
            burnT = 0f;
            // One opening does not run straight into the next: getting up, she cannot be
            // staggered at once (the meter went on filling while she was down), nor catch at once.
            brk = Math.Min(brk, 70f);
            steadyT = 2.5f;
            base.OnStunEnd();
        }

        protected override void OnPhase(int p)
        {
            plan.Clear();
            if (p == 2)
            {
                g.Toast("Her children get up out of the reeds. Shoot them down, or walk them into her.");
            }
            else if (p == 3)
            {
                pendingIgnite = true;
                g.Toast("She has caught fire for good. Keep out of her cages now: she runs at them.");
            }
        }

        void SwapSheet()
        {
            swapped = true;
            if (spr == null || !g.Art.bosses.TryGetValue("wickerwife_alight", out var art)) return;
            bool flip = spr.flip;
            string name = spr.name;
            float t = spr.t;
            spr = new SpriteAnim(art, name) { flip = flip };
            spr.t = t;
            map.bullets.SparkAt(BodyCenter() + new Vec2(0, -40), FireLight, 50);
            Shake(5f);
            g.Sfx("break", 0.6f);
        }

        protected override void OnDying()
        {
            // the base class has started "death" on whichever sheet she was wearing
            if (!swapped && phase >= 3)
            {
                SwapSheet();
                if (spr != null) spr.Play("death", true);
            }
            cage = null;
            fires.Clear();
            brands.Clear();
            spreads.Clear();
            pending.Clear();
            aimAt.Clear();
            burnT = 0f;
            lashShow = 0f;
        }

        /// The ember goes out, and the day comes back.
        protected override void DyingTick(float dt)
        {
            dusk = Math.Max(0f, dusk - dt / 1.2f);
        }

        // ------------------------------------------------------------ drawing

        public override Vec2 CameraLean(Player pl)
        {
            Vec2 d = (pos + new Vec2(0, -40) - pl.pos) * 0.3f;
            float len = d.Length();
            if (len > 50f) d *= 50f / len;
            // She is tall, and the bars lie along the top of the view: when she is above the
            // player the view goes up far enough to keep her crown clear of them, if it can.
            float need = pos.y - pl.pos.y - 17f;
            if (need < d.y) d.y = Math.Max(need, -70f);
            // and when she is below him it hardly moves: what she weaves round him must stay in view
            if (d.y > 12f) d.y = 12f;
            return d;
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            if (!active && !dying)
            {
                // at her work, before she has noticed anyone
                DrawShadow(f, 22f);
                if (spr != null)
                {
                    spr.Play("wait");
                    spr.t = g.Clock * 3f;
                    spr.Draw(r, pos);
                }
                f.Light(p + new Vec2(4, -30), FireLight, 30f, 0.3f + 0.05f * MathF.Sin(g.Clock * 5f));
                return;
            }
            if (dusk > 0.01f) map.weather = Rgba.White.Lerp(new Rgba(0.70f, 0.62f, 0.66f), dusk);
            DrawGround(f);
            DrawFires(f);
            DrawShadow(f, 17f);
            DrawSprite(f);
            float s = FaceSign;
            float drop = state == "stunned" && !panic ? 12f : state == "notice" ? 22f : state == "rise" ? 22f * Mth.Clamp(stateT / 0.95f, 0f, 1f) : 0f;
            Vec2 ember = p + new Vec2(s * 2f, -54f + drop);
            if (!dying) f.Light(ember, FireLight, Burning ? 52f : 38f, glow);
            // flames on her: for a moment when she catches, for good once she is alight
            if (!dying && (burnT > 0f || swapped))
            {
                float c = clock * 10f;
                Flame(r, p + new Vec2(s * 3f, -86f + drop), c, true);
                Flame(r, p + new Vec2(-s * 8f, -62f + drop), c + 1.7f, false);
                Flame(r, p + new Vec2(s * 9f, -40f + drop * 0.5f), c + 3.1f, false);
                Flame(r, p + new Vec2(-s * 11f, -14f), c + 4.4f, true);
                if (swapped) Flame(r, p + new Vec2(s * 10f, -8f), c + 2.3f, false);
            }
            else if (dying && swapped && clock % 0.2f < 0.1f)
                Flame(r, p + new Vec2(-s * 6f, -10f), clock * 10f, false);
            else if (!dying && !swapped && singeT > 0f)
            {
                // Put out, and still smoking: for these few seconds she is too scorched to catch
                // again, and the smoke coming off her says so.
                float fade = Mth.Clamp(singeT / 1.5f, 0f, 1f);
                for (int i = 0; i < 4; i++)
                {
                    float t = (clock * 0.8f + i * 0.25f) % 1f;
                    float x = p.x + s * (-9f + i * 6f) + MathF.Round(MathF.Sin(clock * 3f + i * 1.9f) * 2f);
                    float y = p.y - 52f - (i % 2) * 22f + drop - MathF.Round(t * 20f);
                    var col = Rgba.Hex("b9b2ad").WithA((1f - t) * 0.6f * fade);
                    r.Rect(x, y, 2, 2, col);
                    r.Rect(x + 1, y - 2, 1, 1, col);
                }
            }
            DrawAir(f);
            DrawStun(f);
        }

        void Flame(RenderList r, Vec2 at, float c, bool big)
        {
            if (big) r.Prop("wickerwife_fire", at.x, at.y + 14, (int)c % 6);
            else r.Prop("wickerwife_flame", at.x, at.y + 8, (int)c % 4);
        }

        /// What lies flat: scorch marks, cut stubs, the marks of a cage being chosen, the lash, shadows of brands.
        void DrawGround(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Decal;
            r.key = 0.5f;
            foreach (var m in scorch) r.Prop("wickerwife_scorch", m.pos.x, m.pos.y, m.kind, m.flip, new Rgba(1, 1, 1, 0.8f * Mth.Clamp((ScorchLife - m.t) / 4f, 0f, 1f)));
            foreach (var m in stubs) r.Prop("wickerwife_stub", m.pos.x, m.pos.y, m.kind, false, new Rgba(1, 1, 1, Mth.Clamp((StubLife - m.t) / 2f, 0f, 1f)));
            r.key = 0.8f;
            var c = cage;
            if (c != null && !c.locked)
            {
                // the ring she is choosing: stitches in the ground that follow the player
                // (shoots breaking the ground all round him, taller as the moment comes)
                float k = 1f - Mth.Clamp(stateT / 0.6f, 0f, 1f);
                int n = 30;
                for (int i = 0; i < n; i++)
                {
                    float a = clock * 1.6f + i * Mth.Tau / n;
                    Vec2 at = (c.c + Vec2.FromAngle(a) * (CageR + 10f * (1f - k))).Round();
                    bool on = (i + (int)(clock * 10f)) % 2 == 0;
                    int tall = 2 + (int)(k * (i % 3 == 0 ? 6f : 4f));
                    r.Rect(at.x - 3, at.y, 7, 2, Rgba.Hex("241a28").WithA(0.55f + 0.3f * k));
                    r.Rect(at.x - 2, at.y - 1, 5, 2, Withy);
                    r.Rect(at.x - 1, at.y - tall, 2, tall, on ? Pale : Straw);
                    r.Rect(at.x + 1, at.y - tall + 2, 1, Math.Max(1, tall - 2), Withy);
                    if (i % 3 == 0) r.Rect(at.x - 1, at.y - tall - 1, 1, 1, Gold);
                }
            }
            else if (c != null && !c.shut)
            {
                // the way out: marks through the gap, fewer as it closes
                float left = Mth.Clamp((c.shutAt - c.age) / Math.Max(0.1f, c.shutAt - c.upAt), 0f, 1f);
                Vec2 d = Vec2.FromAngle(c.gapAngle);
                bool on = (int)(clock * 8f) % 2 == 0;
                for (int i = 0; i < 5; i++)
                {
                    if (i / 5f > left + 0.1f) break;
                    Vec2 at = c.c + d * (CageR - 16f + i * 9f + (clock * 14f) % 9f);
                    Vec2 side = d.Orthogonal();
                    var col = (on ? Pale : Gold).WithA(0.9f - i * 0.12f);
                    for (int j = -2; j <= 2; j++)
                    {
                        Vec2 q = (at + side * (j * 3f) - d * (Math.Abs(j) * 2.5f)).Round();
                        r.Rect(q.x - 1, q.y - 1, 2, 2, col);
                    }
                }
            }
            if (lashShow > 0f)
            {
                // the arm, run out along the ground
                float a = Mth.Clamp(lashShow / 0.25f, 0f, 1f);
                Vec2 from = lashFrom + lashDir * 26f, to = lashFrom + lashDir * lashLen;
                r.Line(from + new Vec2(0, 1), to + new Vec2(0, 1), 5f, Rgba.Hex("241a28").WithA(0.8f * a));
                r.Line(from, to, 3f, Rgba.Hex("b08a4a").WithA(a));
                r.Line(from + new Vec2(0, -1), to + new Vec2(0, -1), 1f, Pale.WithA(a));
                for (float d = 30f; d < lashLen; d += 7f)
                {
                    Vec2 q = (lashFrom + lashDir * d).Round();
                    r.Rect(q.x, q.y - 1, 1, 3, Withy.WithA(a));
                }
            }
            foreach (var b in brands)
            {
                Vec2 at = b.from.Lerp(b.to, b.t / b.dur).Round();
                r.Disc(at.x, at.y, 4f, 2f, new Rgba(0.09f, 0.07f, 0.11f, 0.35f));
            }
            r.layer = Layers.Sorted;
            r.key = pos.y;
        }

        void DrawFires(Frame f)
        {
            var r = f.world;
            foreach (var fr in fires)
            {
                if (!fr.zone.fired || fr.zone.done) continue;
                float left = fr.zone.live - (fr.zone.age - fr.zone.warn);
                Vec2 at = fr.pos.Round();
                float c = g.Clock * 11f + fr.seed;
                r.key = at.y + 3f;
                if (left < 0.45f) r.Prop("wickerwife_flame", at.x, at.y + 2, (int)c % 4);
                else
                {
                    r.Prop("wickerwife_fire", at.x, at.y + 3, (int)c % 6);
                    if (fr.r > 13f)
                    {
                        r.key = at.y - 2f;
                        r.Prop("wickerwife_flame", at.x - fr.r * 0.62f, at.y - 3, (int)(c + 2f) % 4);
                        r.key = at.y;
                        r.Prop("wickerwife_flame", at.x + fr.r * 0.66f, at.y + 1, (int)(c + 3f) % 4, true);
                    }
                    if (fr.big)
                    {
                        r.key = at.y - 4f;
                        r.Prop("wickerwife_fire", at.x + 3, at.y - 8, (int)(c + 3f) % 6, true);
                    }
                }
                f.Light(at + new Vec2(0, -8), FireLight, fr.r * 2.6f, Mth.Clamp(left, 0f, 1f) * (0.4f + 0.06f * MathF.Sin(c)));
            }
            r.key = pos.y;
        }

        /// Brands in the air.
        void DrawAir(Frame f)
        {
            var r = f.world;
            foreach (var b in brands)
            {
                float k = b.t / b.dur;
                Vec2 at = b.from.Lerp(b.to, k);
                float up = 52f * (1f - k) + MathF.Sin(k * Mth.Pi) * 44f;
                r.key = at.y + 2f;
                r.Prop("wickerwife_brand", MathF.Round(at.x), MathF.Round(at.y - up), ((int)(clock * 14f) + b.spin) % 4);
                f.Light(new Vec2(at.x, at.y - up), FireLight, 22f, 0.45f);
            }
            r.key = pos.y;
        }
    }

    /// One hurdle of the cage. It comes up out of the ground, is solid to
    /// feet (shots pass over it) and comes down to a blade or to fire.
    public sealed class WickerPost : Entity
    {
        readonly WickerwifeBoss boss;
        public int index;
        public bool gap;
        public float startAt, solidAt;
        float age, burnT = -1f, witherT = -1f, shake;
        bool solid, cut;

        public WickerPost(WickerwifeBoss boss)
        {
            this.boss = boss;
            steps = true;
            hitRadius = 11f;
        }

        public bool Up => solid && burnT < 0f && witherT < 0f;
        public override float DrawExtent => 60f;

        public override void Step(float dt)
        {
            if (boss == null || boss.removed || boss.dying)
            {
                Remove();
                return;
            }
            age += dt;
            shake = Math.Max(0f, shake - dt);
            if (!solid && burnT < 0f && witherT < 0f && age >= solidAt)
            {
                solid = true;
                hittable = true;
                body = Collider.Circle(pos.x, pos.y - 3f, 10.5f, Collider.Low, this);
                map.physics.AddStatic(body);
                map.bullets.SparkAt(pos + new Vec2(0, -4), Rgba.Hex("8a6a43"), 3);
            }
            if (burnT >= 0f)
            {
                burnT -= dt;
                if (burnT <= 0f)
                {
                    boss.PostGone(this, true);
                    Remove();
                }
            }
            else if (witherT >= 0f)
            {
                witherT -= dt;
                if (witherT <= 0f)
                {
                    boss.PostGone(this, false);
                    Remove();
                }
            }
        }

        /// It has caught: gone in a moment.
        public void Burn(float seconds)
        {
            if (removed || burnT >= 0f) return;
            burnT = seconds;
            hittable = false;
        }

        /// Nobody is holding it up any more.
        public void Wither()
        {
            if (removed || burnT >= 0f || witherT >= 0f) return;
            witherT = 0.3f + (index % 4) * 0.05f;
            hittable = false;
            if (body != null) body.enabled = false;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (removed || cut || !Up) return;
            if (!info.melee)
            {
                shake = 0.1f;
                return;
            }
            cut = true;
            hittable = false;
            // leaving the world waits for the end of the step
            map.Defer(() => boss.PostCut(this));
        }

        public override void Draw(Frame f)
        {
            if (age < startAt) return;
            var r = f.world;
            int fr;
            float jx = 0f;
            if (burnT >= 0f) fr = 5;
            else if (solid) fr = 3 + (index & 1);
            else
            {
                float k = Mth.Clamp((age - startAt) / Math.Max(0.05f, solidAt - startAt), 0f, 0.999f);
                fr = (int)(k * 3f);
                jx = MathF.Round(MathF.Sin(age * 60f + index));
            }
            if (shake > 0f) jx = MathF.Round(MathF.Sin(shake * 80f) * 1.5f);
            var tint = witherT >= 0f ? new Rgba(1, 1, 1, Mth.Clamp(witherT / 0.3f, 0f, 1f)) : Rgba.White;
            r.Prop("wickerwife_post", pos.x + jx, pos.y, fr, (index % 3) == 1, tint);
            if (burnT >= 0f)
            {
                r.Prop("wickerwife_fire", pos.x, pos.y - 2, (int)(g.Clock * 11f + index) % 6);
                f.Light(pos + new Vec2(0, -12), Rgba.Hex("ff9a3a"), 30f, 0.4f);
            }
        }
    }

    /// A stand of dry reed, or one of the figures she started and left.
    /// In the way of feet; a blade cuts it down; fire takes it and passes
    /// it on to the next one.
    public sealed class WickerStand : Entity
    {
        readonly WickerwifeBoss boss;
        public int kind, variant;
        public bool grown, lit, stirring;
        float age, shake;
        bool cut;

        public WickerStand(WickerwifeBoss boss)
        {
            this.boss = boss;
            hitRadius = 7f;
        }

        public override float DrawExtent => 64f;

        public override void Start()
        {
            hittable = true;
            steps = !grown;
            if (grown) MakeSolid();
        }

        void MakeSolid()
        {
            body = Collider.Circle(pos.x, pos.y - 2f, kind == 1 ? 6.5f : 5.5f, Collider.Low, this);
            map.physics.AddStatic(body);
        }

        public override void Step(float dt)
        {
            age += dt;
            shake = Math.Max(0f, shake - dt);
            if (!grown && age >= 0.8f)
            {
                grown = true;
                MakeSolid();
            }
            if (grown && shake <= 0f) steps = false;
        }

        /// Something in it is getting up.
        public void Stir()
        {
            shake = 0.15f;
            steps = true;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (removed || cut) return;
            shake = 0.15f;
            steps = true;
            if (!info.melee) return;
            cut = true;
            hittable = false;
            map.Defer(() =>
            {
                if (removed) return;
                map.bullets.SparkAt(pos + new Vec2(0, -10), Rgba.Hex("d6b560"), 14);
                g.Sfx("chop", 1.3f, -4f);
                Remove();
            });
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            float jx = shake > 0f ? MathF.Round(MathF.Sin(shake * 70f) * 1.5f) : 0f;
            if (kind == 1)
            {
                r.Prop("wickerwife_effigy", pos.x + jx, pos.y, variant % 2, variant == 2);
                return;
            }
            int fr;
            if (!grown) fr = age < 0.4f ? 0 : 1;
            else fr = 2 + (variant % 2) * 2 + ((int)(g.Clock * 1.4f + variant * 0.37f + pos.x * 0.05f) % 2);
            r.Prop("wickerwife_reeds", pos.x + jx, pos.y, fr, variant >= 2);
        }
    }

    /// One of her children: a corn dolly with a coal for a heart. It walks at
    /// the player and goes up in flame where it reaches him, or wherever it
    /// meets fire, or when it has been kept waiting too long.
    public sealed class WickerDoll : Entity
    {
        readonly WickerwifeBoss boss;
        SpriteAnim spr;
        float hp, maxHp, life, stuckT, flash, riseT = 0.45f, runT, runCd = 1.2f, crouchT;
        public bool dead;
        bool flaring;
        Zone mark;

        public WickerDoll(WickerwifeBoss boss)
        {
            this.boss = boss;
            steps = true;
            hittable = true;
            isEnemy = true;
            hitRadius = 7f;
        }

        public override void Start()
        {
            var fl = map as Floor;
            maxHp = 20f * (fl != null ? fl.Diff.enemyHp : 1f);
            hp = maxHp;
            if (g.Art.enemies.TryGetValue("wickerwife_doll", out var art)) spr = new SpriteAnim(art, "rise");
            body = Collider.Circle(pos.x, pos.y - 4f, 5f, Collider.Enemy, this);
            map.physics.AddDynamic(body);
        }

        /// Fire has touched it.
        public void Catch()
        {
            if (!flaring && riseT <= 0f) Flare(0.5f);
        }

        void Flare(float warn)
        {
            if (flaring || dead || removed) return;
            flaring = true;
            if (spr != null) spr.Play("flare", true);
            mark = boss.DollMark(this, warn);
            g.Sfx("roar", 2.3f, -12f);
        }

        public override void Step(float dt)
        {
            if (dead) return;
            if (boss == null || boss.removed || boss.dying)
            {
                Remove();
                return;
            }
            flash = Math.Max(0f, flash - dt);
            if (spr != null) spr.Step(dt);
            var pl = map.player;
            if (pl == null || pl.dead) return;
            if (riseT > 0f)
            {
                riseT -= dt;
                return;
            }
            if (flaring) return;
            life += dt;
            Vec2 to = pl.pos - pos;
            float d = to.Length();
            if (d < 17f || life > 13f)
            {
                Flare(0.7f);
                return;
            }
            // It shuffles. Close enough, it gathers itself and runs: quicker than a walk,
            // not as quick as a sprint, and it is out of breath afterwards.
            runCd -= dt;
            if (crouchT > 0f)
            {
                crouchT -= dt;
                if (spr != null) spr.Play("hit");
                if (crouchT <= 0f)
                {
                    runT = 1.15f;
                    g.Sfx("swing", 1.9f, -12f);
                }
                return;
            }
            if (runT <= 0f && runCd <= 0f && d < 78f && d > 26f)
            {
                crouchT = 0.28f;
                runCd = 3.4f;
                map.bullets.SparkAt(pos + new Vec2(0, -14), Rgba.Hex("ff9a3a"), 5);
                return;
            }
            bool running = runT > 0f;
            if (running)
            {
                runT -= dt;
                if (spr != null) spr.Step(dt * 0.8f);
                if (g.Rnd.Chance(0.25f)) map.bullets.SparkAt(pos + new Vec2(0, -2), Rgba.Hex("d6b560"), 1);
            }
            float sp = (running ? 100f : boss.Burning ? 62f : 56f) * map.SlowFactor(pos);
            Vec2 want = to / d * sp * dt;
            Vec2 c0 = new Vec2(body.x, body.y);
            Vec2 c = map.physics.Move(c0, body.r, want, Collider.Solid, body, out _);
            body.x = c.x;
            body.y = c.y;
            pos = c + new Vec2(0, 4);
            // kept from him by a hurdle or a stand of reeds: it burns its way through
            if (c.DistanceTo(c0) < want.Length() * 0.35f) stuckT += dt;
            else stuckT = Math.Max(0f, stuckT - dt * 2f);
            if (stuckT > 0.9f) Flare(0.7f);
            if (spr != null)
            {
                spr.Play("walk");
                if (Math.Abs(to.x) > 2f) spr.flip = to.x < 0f;
            }
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (dead || removed) return;
            hp -= amount;
            flash = 0.1f;
            if (spr != null) spr.flash = 0.1f;
            if (!info.dot) map.bullets.Text(pos + new Vec2(0, -26), Mth.RoundToInt(amount).ToString(), Rgba.Hex("fbf9f2"));
            if (!info.dot) g.Sfx("hit", 1.3f, -4f);
            if (hp > 0f) return;
            dead = true;
            hittable = false;
            body.enabled = false;
            g.Sfx("kill", 1.3f);
            // leaving the world waits for the end of the step
            map.Defer(() =>
            {
                if (removed) return;
                if (mark != null && !mark.fired) mark.done = true;
                if (spr != null && spr.art.anims.TryGetValue("death", out var da)) map.corpses.Add(new Corpse { art = spr.art, anim = da, pos = pos, flip = spr.flip });
                g.EnemiesKilled++;
                if (g.Run != null) g.Run.kills++;
                Remove();
            });
        }

        public override void Draw(Frame f)
        {
            if (spr == null || dead) return;
            var r = f.world;
            Vec2 p = pos.Round();
            r.Sprite(g.Art.Shadows, 14, 0, 18, 7, p.x, p.y, 9, 3);
            spr.Draw(r, pos);
            f.Light(p + new Vec2(0, -12), Rgba.Hex("ff9a3a"), flaring ? 30f : 14f, flaring ? 0.5f : 0.25f);
            if (hp < maxHp)
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                r.Bar(new RectF(p.x - 9, p.y - 30, 18, 4), hp / maxHp, "fill_hp", "bar_thin");
                r.layer = Layers.Sorted;
                r.key = pos.y;
            }
        }
    }
}
