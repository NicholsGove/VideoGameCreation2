// The Furnace Choir, Three Mouths, One Fire (floor 11, the Smelt).
//
// A brick kiln as wide as a house squats on the ledge at the top of a
// foundry yard and never moves. Three iron chimney-heads stand on it: the
// BASS on the left stove (a bucket jaw that lobs slag), the TENOR on the brow
// of the dome (a long mask that breathes a turning lane of flame) and the
// TREBLE on the right stove (a crest of whistles that sprays embers).
//
// The idea: three heads that relight each other.
//   * The kiln itself cannot be hurt while its door is shut. Each head burns
//     with its own fire: the bass's shows in the left grate, the treble's in
//     the right grate, the tenor's through the slots of the door. A hit on a
//     head (or on its grate, or on the shut door for the tenor) wears that
//     fire down, and a share of every such hit reaches the one fire inside.
//     A head's fire does not come back while it burns: wear all three down,
//     then put them out together.
//   * A head whose fire is out goes DARK. It stops singing, and a number
//     counts down on its stove (on the door for the tenor) while a spark
//     crawls to it over the brick: the others are singing it alight again
//     (eight seconds; five in the last phase), and they sing harder for it.
//   * Put all three out before any count runs down and the door falls open
//     on the core for six seconds: the kiln is helpless and a hit does 1.5x.
//   * Fewer lit heads means fewer kinds of attack, and a dark head leaves
//     its third of every ring open, so each head put out is worth something
//     even when the count is lost.
//   * The break meter (it fills half as fast through a mouth) makes the
//     choir CHOKE for three seconds: the counts stop and the heads burn down
//     twice as fast.
//
// Phase 1 "Solo":    the heads take turns.
// Phase 2 "Harmony": two sing at once, and the casting channels cut in the
//                    floor run with slag in turn (they glow first).
// Phase 3 "Bellows": the brick splits. The kiln breathes IN (it draws the
//                    player to its mouth, where the draught burns) and OUT:
//                    rings of fire, each lit head singing one third of the
//                    ring. The tenor's breath comes back the way it went.
// A new phase is a second wind: an open door slams and every head relights.
//
// The kiln is one sheet; the heads are three more, drawn from here so they
// stand in front of it. The grates, the slots of the door, the cracks and
// the slag in the channels are laid over the picture by this class. Lists
// that only the picture needs are small and fixed in size.
//
// One thing here stands in for something the kit does not have: the boss's
// own position is moved to the foot of the lit head nearest the player (see
// `kiln` and Aim), so that anything that aims "at the boss" aims at what can
// be hurt. The kiln's place is kept in `kiln`.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class FurnaceChoirBoss : BossBase
    {
        // ---- numbers
        const float HeadShare = 0.3f;              // how much of a hit on a head reaches the one fire
        const float HeadFire = 167f;               // a head's own fire, at floor 1
        const float CoreSeconds = 6f;
        const float StoveX = 80f;
        const float BreathW = 20f;
        const int MaxFlights = 10, MaxMarks = 12, MaxPuffs = 20, Streaks = 44, MaxRings = 12;
        const int Bass = 0, Tenor = 1, Treble = 2;

        static readonly Rgba Ink = Rgba.Hex("241a28"), Ember = Rgba.Hex("f08a2a"), Gold = Rgba.Hex("ffc64a"), Hot = Rgba.Hex("fff1cc"),
            Deep = Rgba.Hex("b5341f"), Teal = Rgba.Hex("4fc7b4"), Ash = Rgba.Hex("b7a693"), Slag = Rgba.Hex("ff9a3a");

        static readonly float[] Pitch = { 0.55f, 0.85f, 1.5f };
        static readonly int[][] Pairs = { new[] { Bass, Treble }, new[] { Tenor, Bass }, new[] { Treble, Tenor } };
        // the third of a ring each head sings (degrees, clockwise from east on screen)
        static readonly float[] ArcFrom = { 125f, 69f, -14f }, ArcTo = { 194f, 111f, 55f };

        readonly ChoirHead[] heads = new ChoirHead[3];
        float relightFor = 8f;

        // ---- the fight
        float st;                                  // seconds in the current state
        float restFor = 1f;
        int beat, solo, duet;
        int shift;                                 // a phase began (set in OnPhase, used in Fight)
        bool viaHead;                              // the hit being resolved came through a head
        int wentOut;                               // heads put out by a hit (bits; handled on the next tick)
        bool coreOpen, relighting;
        float relightClock;
        float hitT, shutT;
        bool toldOut, toldOpen;
        Vec2 plVel, plLast;
        bool plSeen;
        // the tenor's breath
        Zone breath;
        float breathAng, breathEnd, breathDir, breathLen;
        float hissT;
        // the bellows
        Zone draught;
        int pulses;
        float pulseT;
        float pullVis;
        // the channels
        sealed class Chan
        {
            public int col, row0;
            public float x, y0, y1;
            public int stage;                      // 0 cold, 1 about to run, 2 running
            public float delay = -1f, t;
            public Zone z;
            public string shown = "";
        }
        readonly Chan[] chans = new Chan[5];
        bool pouring, tilesOk;
        float pourT = 4f, pourClock, hotFor = 2.3f;
        int pourN;
        string headerShown = "";

        // ---- things only the picture needs
        struct Flight { public Vec2 from, to; public float t, time; }
        struct Mark { public Vec2 pos; public float t; public int kind; }       // 0 scorch, 1 slag gone cold
        struct Puff { public Vec2 pos, vel; public float t; public bool steam; }
        readonly List<Flight> flights = new List<Flight>();
        readonly List<Mark> marks = new List<Mark>();
        readonly List<Puff> puffs = new List<Puff>();
        readonly List<Zone> rings = new List<Zone>();
        readonly Rng look = new Rng(1107);         // never the game's own dice: this only decorates
        float gloom, coreGlow, crackGlow, dieT;

        public FurnaceChoirBoss()
        {
            bodyY = 15f;
            bodyR = 14f;
            breakable = false;                     // it keeps its own (see TakeDamage)
        }

        // the kiln stands right under the boss's own health bar: its words and numbers are shown low, over the door and the stoves
        protected override float TextHeight => 34f;
        protected override float StunMult => 1.5f;
        public override float DrawExtent => 900f;
        /// Where the kiln stands. The boss's own position is not this: while the door is shut it is the foot of
        /// the lit head nearest the player, so that whatever aims "at the boss" (a companion, the test bot)
        /// aims at something that can be hurt. Everything here is placed and drawn from `kiln`.
        Vec2 kiln;
        Vec2 Mouth => kiln + new Vec2(0, 8);        // the foot of the door: where breath and draught meet the floor
        public Vec2 Foot => kiln;
        bool Cracked => phase >= 3;
        int LitCount()
        {
            int n = 0;
            foreach (var h in heads)
                if (h != null && h.lit) n++;
            return n;
        }

        // ------------------------------------------------------------ the smelt

        protected override void OnStart()
        {
            var box = ArenaBox;
            // it squats on the ledge at the top of its yard, its foot on a row of tiles
            Teleport(new Vec2(MathF.Floor(box.Center.x / 16f) * 16f + 8f, MathF.Round((box.y + 108f) / 16f) * 16f));
            kiln = pos;
            body.enabled = false;                  // the door is shut: the heads are what there is to hit
            if (spr != null) spr.Play("sleep");
        }

        /// A foundry yard. The back wall and a paved ledge along the top with
        /// the kiln in the middle of it; five casting channels running down
        /// the floor to their moulds; pig iron and a ladle to stand behind.
        public override void BuildArena()
        {
            var a = floor.Arena;
            var box = ArenaBox;
            int gx = map.TileOf(kiln).x, gy = map.TileOf(kiln + new Vec2(0, 2)).y;       // the tile under the spout
            int kerbRow = gy - 1, headerRow = gy - 2;        // the ledge ends level with the kiln's foot: there is no corner to hide in beside it
            tilesOk = g.Art.tiles.ContainsKey("furnace_choir_floor_0");
            if (tilesOk)
            {
                for (int x = a.x0; x <= a.x1; x++)
                    for (int y = a.y0; y <= a.y1; y++)
                    {
                        int h = Mth.CellHash(x, y, 7) % 10;
                        string t = y < kerbRow ? "furnace_choir_floor_4" : y == kerbRow ? "furnace_choir_floor_5" : "furnace_choir_floor_" + (h < 6 ? 0 : h < 8 ? 1 : 2);
                        map.SetOver(x, y, t);
                    }
                // an apron of iron plates before the door
                for (int x = gx - 2; x <= gx + 2; x++)
                    for (int y = gy; y <= gy + 1; y++)
                        map.SetOver(x, y, "furnace_choir_floor_3");
            }

            // the channels: one from the spout, four from the header that runs along the ledge
            int lastRow = a.y1 - 3;
            for (int i = 0; i < 5; i++)
            {
                int col = gx + (i - 2) * 7;
                int row0 = i == 2 ? gy : kerbRow;
                chans[i] = new Chan
                {
                    col = col, row0 = row0, x = col * 16 + 8,
                    y0 = i == 2 ? kiln.y + 4f : kerbRow * 16 + 13f, y1 = (lastRow + 1) * 16 + 8f,
                };
            }
            headerCols0 = gx - 14;
            headerCols1 = gx + 14;
            headerY = headerRow;
            lastChanRow = lastRow;
            SyncTiles(true);

            // nothing walks on the ledge or through the kiln; shots fly over both and stop at the back wall
            float top = a.y0 * MapBase.T, wallY = box.y + 30f, kerbY = kerbRow * 16 + 14f;
            map.physics.AddStatic(Collider.Rect(box.Center.x, (top + wallY) * 0.5f, box.w + 40f, wallY - top, Collider.World, null));
            map.physics.AddStatic(Collider.Rect(box.Center.x, (wallY + kerbY) * 0.5f, box.w + 40f, kerbY - wallY, Collider.Low, null));
            map.physics.AddStatic(Collider.Rect(kiln.x, kiln.y - 9f, 206f, 22f, Collider.Low, null));

            // the back wall, in lengths
            int[] kinds = { 0, 1, 2, 0, 3, 0, 1, 0, 2, 3 };
            for (int i = 0; i < 10; i++)
                map.AddDecor("furnace_choir_wall_" + kinds[i], new Vec2(a.x0 * 16f + i * 64f, box.y + 40f));

            // what stands on the ledge
            map.AddDecor("furnace_choir_coal", kiln + new Vec2(-176, -30));
            map.AddDecor("furnace_choir_coal", kiln + new Vec2(-268, -34), true);
            map.AddDecor("furnace_choir_barrow", kiln + new Vec2(-142, -24));
            map.AddDecor("furnace_choir_sand", kiln + new Vec2(182, -30));
            map.AddDecor("furnace_choir_pigs", kiln + new Vec2(262, -32));
            map.AddDecor("furnace_choir_pigs", kiln + new Vec2(280, -24), true);
            map.AddDecor("furnace_choir_ladle", kiln + new Vec2(140, -26));

            // cover in the yard, between the channels
            Cover("furnace_choir_pigs", kiln + new Vec2(-168, 104), 26f, 10f, -5f, false);
            Cover("furnace_choir_ladle", kiln + new Vec2(58, 150), 22f, 9f, -4f, false);
            Cover("furnace_choir_pigs", kiln + new Vec2(170, 204), 26f, 10f, -5f, true);
            Cover("furnace_choir_ladle", kiln + new Vec2(-58, 228), 22f, 9f, -4f, true);

            // old burns and trodden clinker
            Vec2 c = kiln + new Vec2(0, 150);
            map.AddDecor("furnace_choir_scorch", kiln + new Vec2(-34, 46), false, true);
            map.AddDecor("furnace_choir_scorch_s", kiln + new Vec2(52, 30), true, true);
            map.AddDecor("furnace_choir_scorch", c + new Vec2(-196, 40), true, true);
            map.AddDecor("furnace_choir_scorch_s", c + new Vec2(150, -44), false, true);
            map.AddDecor("furnace_choir_scorch", c + new Vec2(232, 96), false, true);
            map.AddDecor("furnace_choir_scorch_s", c + new Vec2(-84, 104), false, true);
            for (int i = 0; i < 12; i++)
            {
                Vec2 p = new Vec2(box.x + 30 + Mth.CellHash(i, 11) / 65535f * (box.w - 60), kiln.y + 30 + Mth.CellHash(i, 13) / 65535f * (box.Bottom - kiln.y - 50));
                map.AddDecor(i % 2 == 0 ? "furnace_choir_clinker_a" : "furnace_choir_clinker_b", p, Mth.CellHash(i, 17) % 2 == 0, true);
            }

            // the three heads
            for (int k = 0; k < 3; k++)
            {
                var h = new ChoirHead(this, k);
                if (k == Tenor)
                {
                    h.root = new Vec2(0, -40);
                    h.face = new Vec2(0, -64);
                    h.faceR = 13f;
                    h.mouth = new Vec2(0, -54);
                    h.radius = 14f;
                    h.height = 15f;
                    h.pos = kiln;
                }
                else
                {
                    float sx = k == Bass ? -StoveX : StoveX;
                    h.root = new Vec2(sx, -27);
                    h.face = new Vec2(sx, k == Bass ? -48 : -44);
                    h.faceR = k == Bass ? 16f : 12f;
                    h.mouth = new Vec2(sx, k == Bass ? -38 : -39);
                    h.radius = 9f;
                    h.height = 8f;
                    h.pos = kiln + new Vec2(sx, 0);
                }
                h.maxFire = HeadFire * Diff.bossHp * (1f + 0.6f * (g.PartySize - 1));
                map.AddNow(h);
                h.SetLit(false);
                heads[k] = h;
            }
        }

        int headerCols0, headerCols1, headerY, lastChanRow;

        void Cover(string prop, Vec2 at, float w, float h, float footY, bool flip)
        {
            var o = new Obstacle(prop) { w = w, h = h, footY = footY, flip = flip, chip = Rgba.Hex("8b919b"), pos = at.Round() };
            map.AddNow(o);
        }

        public override void Activate()
        {
            base.Activate();
            Enter("intro");
            beat = 0;
            relighting = true;
            relightClock = 0f;
        }

        /// The kiln stands at the top of its yard and the view follows the
        /// player's feet, so from further down the heads would be off the
        /// top of the screen. The view rises to keep them in sight.
        public override Vec2 CameraLean(Player pl)
        {
            // enough to bring the three faces out from under the boss's own health bar,
            // for as long as that still leaves the player on the screen
            float d = pl.pos.y - kiln.y;
            return new Vec2(0, Mth.Clamp(13f - d, -86f, 30f));
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            hitT = Math.Max(0f, hitT - dt);
            Aim();

            // heads that a hit has just put out
            if (wentOut != 0)
            {
                int bits = wentOut;
                wentOut = 0;
                for (int k = 0; k < 3; k++)
                    if ((bits & (1 << k)) != 0) PutOut(heads[k]);
            }
            if (relighting)
            {
                // the fire runs out to the heads, one after another (at the start, and when the door has shut again)
                relightClock += dt;
                bool all = true;
                for (int k = 0; k < 3; k++)
                {
                    if (heads[k].lit) continue;
                    if (relightClock >= 0.5f + (state == "intro" ? 0.45f : 0.3f) * k) Relight(heads[k], false);
                    else all = false;
                }
                if (all) relighting = false;
            }
            else if (!coreOpen && !dying && shift == 0 && LitCount() == 0) OpenCore();      // (a phase that is just beginning relights them instead)

            // the lit ones sing the dark ones alight again (not while the choir is choking)
            if (!coreOpen && stunT <= 0f)
                foreach (var h in heads)
                {
                    if (h.lit || h.darkT <= 0f) continue;
                    h.darkT -= dt;
                    if (h.darkT <= 0f) Relight(h, true);
                }
            foreach (var h in heads)
            {
                h.hitT = Math.Max(0f, h.hitT - dt);
                h.noteT = Math.Max(0f, h.noteT - dt);
                h.outT = Math.Max(0f, h.outT - dt);
                h.flareT = Math.Max(0f, h.flareT - dt);
            }
            if (stunT > 0f && !coreOpen)
            {
                // choking: nothing runs in the floor either
                if (pouring) EndPour();
            }
            SyncTiles(false);
            Animate();
            StepLook(dt);
        }

        /// While the door is shut the boss "is" the lit head nearest the player (see `kiln`).
        void Aim()
        {
            if (dying) return;
            Vec2 at = kiln;
            var pl = map.player;
            if (!coreOpen && pl != null)
            {
                float best = 1e9f;
                foreach (var h in heads)
                {
                    if (!h.lit) continue;
                    float d = h.pos.DistanceSqTo(pl.pos);
                    if (d < best) { best = d; at = h.pos; }
                }
            }
            pos = at;
        }

        void Animate()
        {
            if (dying) return;
            foreach (var h in heads)
            {
                if (h.spr == null) continue;
                string a;
                if (!h.lit) a = h.outT > 0f ? "out" : "dark";
                else if (h.flareT > 0f) a = "relight";
                else if (stunT > 0f) a = "hit";
                else if (h.song == 1) a = "sing";
                else if (h.song == 2) a = "loose";
                else if (h.hitT > 0f) a = "hit";
                else a = "idle";
                h.spr.Play(a);
            }
            if (spr == null) return;
            string k;
            if (!active) k = "sleep";
            else if (coreOpen) k = spr.name == "open" && !spr.done ? "open" : "core";
            else if (state == "shut" && shutT > 0f) k = "shut";
            else if (stunT > 0f) k = "stun";
            else if (state == "inhale") k = "inhale";
            else if (state == "exhale") k = spr.name == "exhale" && !spr.done ? "exhale" : "idle";
            else if (chans[2] != null && chans[2].stage != 0) k = "pour";
            else if (hitT > 0f) k = "hit";
            else k = "idle";
            if (k == "open" || k == "exhale") return;      // already playing: let it finish
            spr.Play(k);
        }

        void StepLook(float dt)
        {
            gloom = Mth.Lerp(gloom, active ? 1f : 0f, Math.Min(1f, 0.9f * dt));
            coreGlow = Mth.Lerp(coreGlow, coreOpen ? 1f : 0f, Math.Min(1f, 5f * dt));
            crackGlow = Mth.Lerp(crackGlow, Cracked ? 1f : 0f, Math.Min(1f, 2f * dt));
            pullVis = Mth.Lerp(pullVis, state == "inhale" && stunT <= 0f ? 1f : 0f, Math.Min(1f, 5f * dt));
            rings.RemoveAll(z => z.done);
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var f = flights[i];
                f.t += dt;
                if (f.t >= f.time) flights.RemoveAt(i);
                else flights[i] = f;
            }
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                m.t -= dt;
                if (m.t <= 0f) marks.RemoveAt(i);
                else marks[i] = m;
            }
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.t += dt;
                p.pos += p.vel * dt;
                if (p.t >= 0.6f) puffs.RemoveAt(i);
                else puffs[i] = p;
            }
        }

        void PuffAt(Vec2 at, int n, bool steam = false)
        {
            for (int i = 0; i < n; i++)
            {
                if (puffs.Count >= MaxPuffs) puffs.RemoveAt(0);
                puffs.Add(new Puff { pos = at + new Vec2(look.Range(-5f, 5f), look.Range(-3f, 3f)), vel = new Vec2(look.Range(-9f, 9f), look.Range(-26f, -12f)), t = look.Range(0f, 0.12f), steam = steam });
            }
        }

        void MarkAt(Vec2 at, int kind, float seconds)
        {
            if (marks.Count >= MaxMarks) marks.RemoveAt(0);
            marks.Add(new Mark { pos = at.Round(), kind = kind, t = seconds });
        }

        void Enter(string s)
        {
            state = s;
            st = 0f;
        }

        void Rest(float seconds)
        {
            restFor = seconds;
            Enter("rest");
        }

        // ------------------------------------------------------------ the heads: out, alight, open

        Vec2 FacePos(ChoirHead h) => kiln + h.face;
        /// Where a head's words are shown: on the floor before its stove (before the door for the tenor).
        Vec2 WordPos(ChoirHead h) => kiln + new Vec2(h.root.x, h.kind == Tenor ? 22f : 12f);

        /// A hit landed on a head (its mask, its grate, or the shut door for
        /// the tenor). Called from inside the hit: fields, words and sparks only.
        internal void HeadHit(ChoirHead h, float amount, HitInfo info)
        {
            if (!active || dying) return;
            if (!h.lit || coreOpen)
            {
                if (!info.dot && h.noteT <= 0f)
                {
                    h.noteT = 0.9f;
                    map.bullets.Text(WordPos(h), coreOpen ? "dark: hit the core" : "dark", Ash);
                    g.Sfx("jam", 1.2f, -10f);
                }
                return;
            }
            // a choking choir (its break meter filled) burns down twice as fast
            h.fire -= amount * (stunT > 0f ? 2f : 1f);
            h.hitT = 0.12f;
            h.flash = 0.08f;
            if (h.spr != null) h.spr.flash = 0.08f;
            viaHead = true;
            TakeDamage(amount * HeadShare, info);
            viaHead = false;
            if (h.fire <= 0f && h.lit && !dying)
            {
                h.SetLit(false);                   // at once, so the next shot in this same tick finds it dark
                wentOut |= 1 << h.kind;
            }
        }

        void PutOut(ChoirHead h)
        {
            if (dying) return;
            h.fire = 0f;
            h.SetLit(false);
            h.darkFor = relightFor;
            h.darkT = relightFor;
            h.outT = 0.45f;
            if (h.spr != null) h.spr.Play("out", true);
            EndSong(h);
            Vec2 at = FacePos(h);
            map.bullets.SparkAt(at + new Vec2(0, 9), Ash, 14);
            PuffAt(at + new Vec2(0, -6), 3);
            g.Sfx("break", 1.3f - 0.25f * h.kind, -3f);
            g.Sfx("clean", 0.6f, -6f);
            Shake(2f);
            int lit = LitCount();
            if (lit > 0) map.bullets.Text(WordPos(h), lit == 2 ? "OUT: two still sing" : "OUT: one still sings", Hot);
            // the others answer at once
            if (lit > 0 && state == "rest") restFor = Math.Min(restFor, st + 0.3f);
            if (!toldOut && lit > 0)
            {
                toldOut = true;
                g.Toast("One mouth is dark, and the others will sing it alight again. Put out all three first!");
            }
        }

        void Relight(ChoirHead h, bool say)
        {
            h.fire = h.maxFire;
            h.darkT = 0f;
            h.SetLit(true);
            h.flareT = 0.35f;
            if (h.spr != null) h.spr.Play("relight", true);
            Vec2 at = FacePos(h);
            map.bullets.SparkAt(at + new Vec2(0, 9), Gold, 12);
            g.Sfx("roar", Pitch[h.kind], -6f);
            if (say)
            {
                map.bullets.Text(WordPos(h), "RELIT", Ember);
            }
        }

        /// All three are dark at once: the door falls open on the core.
        void OpenCore()
        {
            coreOpen = true;
            brk = 0f;                              // the stagger it was building is spent in the fall of the door
            AbortAll();
            map.zones.Clear("boss");
            map.bullets.ClearEnemyShots();
            flights.Clear();                       // slag still in the air goes out with the rest
            rings.Clear();
            foreach (var h in heads) h.darkT = 0f;
            pos = kiln;
            body.enabled = true;
            if (spr != null) spr.Play("open", true);
            Shake(5f);
            g.Sfx("gate", 0.6f, 0f);
            PuffAt(kiln + new Vec2(0, -4), 6);
            map.bullets.SparkAt(kiln + new Vec2(0, 2), Gold, 30);
            Stun(CoreSeconds, "ALL THREE OUT: hit the core!");
            if (!toldOpen)
            {
                toldOpen = true;
                g.Toast("The furnace door has fallen open. Hit the core while the choir is silent!");
            }
        }

        void CloseCore()
        {
            coreOpen = false;
            if (dying) return;
            body.enabled = false;
            if (spr != null) spr.Play("shut", true);
            shutT = 0.4f;
            relighting = true;
            relightClock = 0f;
            g.Sfx("gate", 0.9f, -2f);
            // the door comes up and the fire jumps out round it: do not stand at the mouth
            var z = Blast(Mouth + new Vec2(0, 10), 42f, 0.85f, 22f);
            z.knock = 1f;
            z.onFire = zz => { Shake(3f); g.Sfx("shotgun", 0.6f, -4f); PuffAt(kiln + new Vec2(0, -2), 4); };
            Enter("shut");
        }

        protected override void OnStunned()
        {
            if (coreOpen) return;
            // its break meter filled: the choir chokes, and the heads burn down twice as fast
            AbortAll();
            foreach (var h in heads)
                if (h.lit) PuffAt(FacePos(h), 2);
        }

        protected override void OnStunEnd()
        {
            if (coreOpen) CloseCore();
            else Rest(0.8f);
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (hp <= 0f || !active || dying) return;
            // shut, the kiln is only brick: what reaches the fire comes through a head
            if (!viaHead && !coreOpen) return;
            base.TakeDamage(amount, info);
            // its own break meter (the kit's would call it "wide open", and its door is shut): a hit that only reached
            // the fire through a mouth fills it half as fast, and when it is full the choir chokes
            if (!dying && !info.dot && stunT <= 0f)
            {
                brk += (info.hasBrk ? info.brk : 2f) * 0.9f * (viaHead ? 0.5f : 1f);
                if (brk >= 100f)
                {
                    brk = 0f;
                    pos = kiln;
                    Stun(3f, "CHOKED: the heads burn down twice as fast!");
                }
            }
            // a kiln the size of a house does not blink white: the head that was hit does, and the core throws sparks
            flash = 0f;
            if (spr != null) spr.flash = 0f;
            if (coreOpen && !info.dot) map.bullets.SparkAt(kiln + new Vec2(g.Rnd.Range(-8f, 8f), g.Rnd.Range(-4f, 6f)), g.Rnd.Chance(0.3f) ? Teal : Gold, 3);
            hitT = 0.12f;
        }

        protected override void OnPhase(int p)
        {
            // called from inside a hit: only words and numbers here, the song changes on the next tick
            shift = p;
            // it finds a second wind: an open door slams at once, so one opening never carries through a whole phase
            if (coreOpen && stunT > 0.4f) stunT = 0.4f;
            if (p == 2)
            {
                map.bullets.Text(kiln + new Vec2(0, 34), "HARMONY", accent);
                g.Toast("Harmony: two mouths sing at once, and the channels in the floor run with slag.");
            }
            else if (p >= 3)
            {
                relightFor = 5f;
                map.bullets.Text(kiln + new Vec2(0, 34), "BELLOWS", accent);
                g.Toast("Bellows: it draws you in, then blows rings. A dark head leaves its third open.");
            }
        }

        // ------------------------------------------------------------ the fight

        protected override void Fight(float dt, Player pl)
        {
            st += dt;
            shutT = Math.Max(0f, shutT - dt);
            if (!plSeen) { plSeen = true; plLast = pl.pos; }
            plVel = plVel.Lerp((pl.pos - plLast) / Math.Max(dt, 0.001f), Math.Min(1f, 8f * dt));
            plLast = pl.pos;

            if (shift != 0)
            {
                shift = 0;
                AbortAll();
                // a second wind: every mouth alight again, and louder
                foreach (var h in heads)
                {
                    if (!h.lit) Relight(h, false);
                    else { h.flareT = 0.35f; if (h.spr != null) h.spr.Play("relight", true); }
                }
                relighting = false;
                Shake(4f);
                PuffAt(kiln + new Vec2(0, -66), 6);
                pourT = 0.9f;                      // the new phase shows itself at once: slag in the channels, or a breath
                beat = 0;
                Enter("shift");
            }

            foreach (var h in heads) StepSong(h, dt, pl);
            StepPour(dt);

            switch (state)
            {
                case "intro":
                    // one after another, they begin to sing (see Tick)
                    if (st >= 1.9f && !relighting) Rest(0.2f);
                    break;

                case "shift":
                    if (st >= 1.3f) Rest(0.5f);
                    break;

                case "shut":
                    // the door is up: the fire runs back out to the heads (see Tick)
                    if (st >= 1.3f && !relighting) Rest(0.3f);
                    break;

                case "rest":
                    if (st >= restFor) NextBeat(pl);
                    break;

                case "song":
                    if (!AnySinging())
                    {
                        // the fewer still alight, the harder they sing to bring the others back
                        int lit = LitCount();
                        Rest((phase == 1 ? 0.8f : 0.7f) * (lit >= 3 ? 1f : lit == 2 ? 0.65f : 0.35f));
                    }
                    else if (st > 12f) { AbortSongs(); Rest(1f); }
                    break;

                case "inhale":
                    Inhale(dt, pl);
                    break;

                case "exhale":
                    Exhale(dt);
                    break;

                default:
                    Rest(0.6f);
                    break;
            }
        }

        bool AnySinging()
        {
            foreach (var h in heads)
                if (h.song != 0) return true;
            return false;
        }

        void NextBeat(Player pl)
        {
            beat++;
            if (phase >= 3 && beat % 2 == 1)
            {
                // never while slag is running: the draught would drag the player across a live channel
                if (!pouring)
                {
                    pourT = Math.Max(pourT, 4.6f);
                    BeginInhale();
                    return;
                }
                beat--;
            }
            if (phase == 1)
            {
                for (int i = 0; i < 3; i++)
                {
                    var h = heads[solo++ % 3];
                    if (!h.lit) continue;
                    StartSong(h, 0f);
                    break;
                }
            }
            else
            {
                var pair = Pairs[duet++ % 3];
                int n = 0;
                foreach (int k in pair)
                    if (heads[k].lit) StartSong(heads[k], 0.45f * n++);
                if (n == 0)
                    foreach (var h in heads)
                        if (h.lit) { StartSong(h, 0f); break; }
            }
            Enter("song");
        }

        void StartSong(ChoirHead h, float delay)
        {
            h.song = 1;
            h.songT = -delay;
            h.step = 0;
            h.t2 = 0f;
            h.sung = false;
        }

        void EndSong(ChoirHead h)
        {
            if (h.kind == Tenor && breath != null)
            {
                breath.done = true;
                breath = null;
            }
            h.song = 0;
        }

        void AbortSongs()
        {
            foreach (var h in heads)
                if (h != null) EndSong(h);
        }

        /// Everything it was doing stops: songs, the pour, the breath.
        void AbortAll()
        {
            AbortSongs();
            EndPour();
            if (draught != null) { draught.done = true; draught = null; }
            pulses = 0;
            if (state == "inhale" || state == "exhale" || state == "song") Rest(0.8f);
        }

        void StepSong(ChoirHead h, float dt, Player pl)
        {
            if (h.song == 0) return;
            if (!h.lit) { EndSong(h); return; }
            h.songT += dt;
            if (h.songT < 0f) return;
            if (!h.sung)
            {
                h.sung = true;
                if (h.spr != null) h.spr.Play("sing", true);
                g.Sfx("roar", Pitch[h.kind] * 1.1f, -5f);
            }
            if (h.kind == Bass) SongBass(h, dt, pl);
            else if (h.kind == Tenor) SongTenor(h, dt, pl);
            else SongTreble(h, dt, pl);
        }

        RectF Yard()
        {
            var box = ArenaBox;
            float top = kiln.y + 38f;                 // slag never lands hard against the kerb, where there is no room to step out of it
            return new RectF(box.x + 14f, top, box.w - 28f, box.Bottom - 12f - top);
        }

        Vec2 InYard(Vec2 p)
        {
            var y = Yard();
            return new Vec2(Mth.Clamp(p.x, y.x, y.Right), Mth.Clamp(p.y, y.y, y.Bottom));
        }

        // ---- the bass: slag, lobbed

        void SongBass(ChoirHead h, float dt, Player pl)
        {
            if (h.song == 1)
            {
                if (h.songT < Wait(0.8f)) return;
                h.song = 2;
                h.step = 0;
                h.t2 = 0f;
            }
            if (h.song == 2)
            {
                int n = phase == 1 ? 3 : 4;
                h.t2 -= dt;
                if (h.step < n && h.t2 <= 0f)
                {
                    h.t2 = 0.3f;
                    Vec2 at;
                    if (h.step == 0) at = pl.pos;
                    else if (h.step == 1) at = pl.pos + plVel * 0.95f;
                    else at = pl.pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(44f, 80f);
                    Lob(h, InYard(at));
                    h.step++;
                    if (h.spr != null) h.spr.Play("loose", true);
                    if (h.step == n) { h.song = 3; h.t2 = 0.7f; }
                }
                return;
            }
            h.t2 -= dt;
            if (h.t2 <= 0f) h.song = 0;
        }

        void Lob(ChoirHead h, Vec2 at)
        {
            float pool = phase == 1 ? 3.5f : 4f;
            var z = Blast(at, 22f, 1.1f, 22f, Slag);
            z.onFire = zz =>
            {
                var fire = Pool(zz.pos, 17f, pool, 7f, Slag, 1f, 0.02f);
                fire.sprite = "furnace_choir_slagfire";
                fire.onEnd = e => MarkAt(e.pos, 1, 9f);
                MarkAt(zz.pos, 0, pool + 9f);
                Shake(1.5f);
                g.Sfx("spit", 0.7f, -6f);
            };
            if (flights.Count < MaxFlights) flights.Add(new Flight { from = kiln + h.mouth + new Vec2(0, 4), to = at, time = z.warn });
            g.Sfx("swing", 0.6f, -6f);
            map.bullets.SparkAt(kiln + h.mouth + new Vec2(0, 12), Gold, 5);
        }

        // ---- the tenor: a breath of flame that turns

        void SongTenor(ChoirHead h, float dt, Player pl)
        {
            if (h.song == 1)
            {
                if (h.step == 0)
                {
                    // it starts on the side away from the player and comes round through them
                    h.step = 1;
                    bool left = pl.pos.x < kiln.x;
                    float a0 = Mth.DegToRad(left ? 3f : 177f), a1 = Mth.DegToRad(left ? 177f : 3f);
                    breathAng = a0;
                    breathEnd = a1;
                    breathDir = a1 > a0 ? 1f : -1f;
                    breathLen = phase == 1 ? 250f : 275f;
                    breath = Lane(Mouth, Mouth + Vec2.FromAngle(a0) * breathLen, BreathW, 1.0f, 18f);
                    breath.dps = Dmg(10f);
                    breath.live = 30f;                 // it ends when the sweep does
                    breath.knock = 1f;
                }
                if (breath == null || breath.done) { EndSong(h); return; }
                if (!breath.fired) return;
                h.song = 2;
                hissT = 0f;
                g.Sfx("roar", 1.2f, -4f);
                if (h.spr != null) h.spr.Play("loose", true);
            }
            if (h.song == 2)
            {
                if (breath == null || breath.done) { breath = null; h.song = 3; h.t2 = 0.6f; return; }
                float w = (phase == 1 ? 0.78f : phase == 2 ? 0.92f : 1.0f) * Diff.bossHaste;
                breathAng += breathDir * w * dt;
                breath.to = Mouth + Vec2.FromAngle(breathAng) * breathLen;
                hissT -= dt;
                if (hissT <= 0f)
                {
                    hissT = 0.22f;
                    g.Sfx("spit", 0.5f, -11f);
                }
                if ((breathEnd - breathAng) * breathDir <= 0f && phase >= 3 && h.step == 1)
                {
                    // at the last it does not stop at the wall: it comes back the way it went
                    h.step = 2;
                    breathEnd = Mth.Pi - breathEnd;
                    breathDir = -breathDir;
                }
                else if ((breathEnd - breathAng) * breathDir <= 0f)
                {
                    breath.done = true;
                    breath = null;
                    h.song = 3;
                    h.t2 = 0.8f;
                }
                return;
            }
            h.t2 -= dt;
            if (h.t2 <= 0f) h.song = 0;
        }

        // ---- the treble: embers, sprayed

        void SongTreble(ChoirHead h, float dt, Player pl)
        {
            if (h.song == 1)
            {
                if (h.songT < Wait(0.65f)) return;
                h.song = 2;
                h.step = 0;
                h.t2 = 0f;
                if (h.spr != null) h.spr.Play("loose", true);
            }
            if (h.song == 2)
            {
                int bursts = phase == 1 ? 5 : 6;
                h.t2 -= dt;
                if (h.step < bursts && h.t2 <= 0f)
                {
                    h.t2 = 0.44f;
                    Vec2 from = kiln + h.mouth + new Vec2(0, 9);
                    Vec2 aim = (pl.Center() - from).Normalized();
                    int n = phase < 3 ? 6 : 7;
                    float step = Mth.DegToRad(phase < 3 ? 11f : 10f);
                    float off = (h.step % 2 == 0 ? 0f : 0.5f) - (n - 1) * 0.5f;
                    for (int i = 0; i < n; i++)
                    {
                        Vec2 d = aim.Rotated((i + off) * step);
                        ShootEx(new Bullets.Shot { pos = from + d * 6f, vel = d * (phase == 1 ? 92f : 106f), dmg = 9f, left = 380f, color = i % 2 == 0 ? Ember : Gold, radius = 2f });
                    }
                    PuffAt(kiln + h.face + new Vec2(0, -22), 1, true);
                    g.Sfx("shot", 1.6f, -7f);
                    h.step++;
                    if (h.step == bursts) { h.song = 3; h.t2 = 0.7f; }
                }
                return;
            }
            h.t2 -= dt;
            if (h.t2 <= 0f) h.song = 0;
        }

        // ---- the channels in the floor

        void StepPour(float dt)
        {
            if (phase < 2) return;
            if (!pouring)
            {
                if (state == "shut" || state == "shift" || state == "inhale" || state == "exhale" || state == "intro") return;
                pourT -= dt;
                if (pourT <= 0f) BeginPour();
                return;
            }
            pourClock += dt;
            bool any = false;
            foreach (var c in chans)
            {
                if (c.stage == 0 && c.delay >= 0f)
                {
                    any = true;
                    if (pourClock >= c.delay)
                    {
                        c.stage = 1;
                        c.t = 0f;
                        c.z = Lane(new Vec2(c.x, c.y0), new Vec2(c.x, c.y1), 12f, 1.05f, 18f, Slag);
                        c.z.dps = Dmg(12f);
                        c.z.live = hotFor;
                        g.Sfx("spit", 0.45f, -8f);
                    }
                }
                else if (c.stage == 1)
                {
                    any = true;
                    c.t += dt;
                    if (c.z == null || c.z.done) { c.stage = 0; c.delay = -1f; }
                    else if (c.z.fired) { c.stage = 2; c.t = 0f; g.Sfx("roar", 1.9f, -12f); }
                }
                else if (c.stage == 2)
                {
                    any = true;
                    c.t += dt;
                    if (c.z == null || c.z.done || c.t > hotFor + 0.4f) { c.stage = 0; c.delay = -1f; c.z = null; }
                }
            }
            if (!any)
            {
                pouring = false;
                pourT = phase == 2 ? 4f : 6f;
            }
        }

        void BeginPour()
        {
            pouring = true;
            pourClock = 0f;
            hotFor = phase == 2 ? 2.3f : 2.6f;
            int k = pourN++ % 4;
            float gap = 0.62f;
            for (int i = 0; i < 5; i++)
            {
                float d;
                if (k == 0) d = i * gap;                                   // left to right
                else if (k == 1) d = Math.Abs(i - 2) == 2 ? 0f : Math.Abs(i - 2) == 1 ? 1.3f : 2.6f;      // from the walls inward
                else if (k == 2) d = (4 - i) * gap;                        // right to left
                else d = i % 2 == 0 ? 0f : 2.1f;                           // every other one, then the rest
                chans[i].delay = d;
                chans[i].stage = 0;
            }
            g.Sfx("gate", 1.4f, -6f);
            map.bullets.Text(kiln + new Vec2(0, 30), "the channels run", Slag);
        }

        void EndPour()
        {
            if (!pouring) return;
            pouring = false;
            pourT = phase == 2 ? 4f : 6f;
            foreach (var c in chans)
            {
                if (c.z != null) c.z.done = true;
                c.z = null;
                c.stage = 0;
                c.delay = -1f;
            }
        }

        /// Show each channel as it is: cold, glowing from the top down, or running.
        void SyncTiles(bool force)
        {
            if (!tilesOk) return;
            int frame = (int)(clock * 9f) % 4;
            bool header = false;
            for (int i = 0; i < 5; i++)
            {
                var c = chans[i];
                if (c == null) continue;
                bool running = c.stage == 2 && !dying;
                bool warming = c.stage == 1 && !dying;
                if (i != 2 && (running || warming)) header = true;
                int rows = lastChanRow - c.row0 + 2;
                int front = warming && c.z != null ? (int)(c.z.WarnProgress * 1.5f * rows) + 1 : 0;
                string want = running ? "h" + frame : warming ? "w" + front : "c";
                if (want == c.shown && !force) continue;
                c.shown = want;
                for (int y = c.row0; y <= lastChanRow + 1; y++)
                {
                    string shape = y == lastChanRow + 1 ? "end" : (i != 2 && y == c.row0) ? "kv" : "v";
                    string s = running ? "h" + frame : (warming && y - c.row0 < front) ? "w" : "c";
                    map.SetOver(c.col, y, "furnace_choir_ch_" + shape + "_" + s);
                }
            }
            string hw = header ? "h" + frame : "c";
            if (hw != headerShown || force)
            {
                headerShown = hw;
                for (int x = headerCols0; x <= headerCols1; x++)
                {
                    string shape = x == headerCols0 ? "pcl" : x == headerCols1 ? "pcr" : (x == headerCols0 + 7 || x == headerCols1 - 7) ? "pt" : "ph";
                    // either side of the kiln the slag runs outward
                    string s = header ? "h" + (x < (headerCols0 + headerCols1) / 2 ? 3 - frame : frame) : "c";
                    map.SetOver(x, headerY, "furnace_choir_ch_" + shape + "_" + s);
                }
            }
        }

        // ---- the bellows

        void BeginInhale()
        {
            Enter("inhale");
            if (spr != null) spr.Play("inhale", true);
            g.Sfx("swing", 0.35f, -2f);
            g.Sfx("roar", 0.45f, -8f);
            map.bullets.Text(kiln + new Vec2(0, 30), "it breathes in", Hot);
            draught = Pool(Mouth + new Vec2(0, 14), 38f, 1.6f, 16f, Ember, 1f, 0.75f);
        }

        void Inhale(float dt, Player pl)
        {
            float k = Mth.Clamp(st / 0.5f, 0f, 1f) * Mth.Clamp((2.5f - st) / 0.3f, 0f, 1f);
            Vec2 to = Mouth + new Vec2(0, 10) - pl.pos;
            float d = to.Length();
            if (d > 24f) pl.drift += to / d * (56f * k);
            hissT -= dt;
            if (hissT <= 0f)
            {
                hissT = 0.3f;
                g.Sfx("swing", 0.4f + st * 0.12f, -10f);
            }
            if (st >= 2.5f)
            {
                draught = null;
                pulses = hp < maxHp * 0.15f ? 3 : 2;      // near the end it finds a third breath
                pulseT = 0.5f;
                Enter("exhale");
                map.bullets.Text(kiln + new Vec2(0, 30), "and out", Hot);
            }
        }

        void Exhale(float dt)
        {
            pulseT -= dt;
            if (pulseT > 0f) return;
            if (pulses > 0)
            {
                pulses--;
                pulseT = pulses > 0 ? 0.9f : 1.0f;
                Blow();
                return;
            }
            // spent: the bellows lie flat for a moment
            Rest(1.7f);
        }

        /// One stroke of the bellows: a ring, each lit head singing its third of it.
        void Blow()
        {
            if (spr != null) spr.Play("exhale", true);
            Vec2 c = Mouth;
            foreach (var h in heads)
            {
                if (!h.lit) continue;
                float a0 = Mth.DegToRad(ArcFrom[h.kind]), a1 = Mth.DegToRad(ArcTo[h.kind]);
                float mid = (a0 + a1) * 0.5f, width = a1 - a0;
                var ring = Wave(c, 32f, 150f, 2.35f, 13f, h.kind == Tenor ? Gold : Ember, mid + Mth.Pi, Mth.Tau - width);
                if (rings.Count < MaxRings) rings.Add(ring);
                h.flareT = 0.2f;
            }
            Shake(3f);
            g.Sfx("shotgun", 0.5f, -3f);
            g.Sfx("roar", 0.7f, -9f);
            PuffAt(kiln + new Vec2(-40, -62), 3);
            PuffAt(kiln + new Vec2(40, -62), 3);
        }

        // ------------------------------------------------------------ the end

        protected override void OnDying()
        {
            coreOpen = false;
            pos = kiln;
            AbortSongs();
            pouring = false;
            foreach (var c in chans)
            {
                c.stage = 0;
                c.delay = -1f;
                c.z = null;
            }
            SyncTiles(true);
            flights.Clear();
            rings.Clear();
            body.enabled = false;
            foreach (var h in heads)
            {
                h.SetLit(false);
                h.darkT = 0f;
                if (h.spr != null)
                {
                    h.spr.flash = 0f;
                    h.spr.Play("out", true);
                }
            }
            dieT = clock;
            map.bullets.Text(kiln + new Vec2(0, 30), "The last note gutters", accent);
        }

        protected override void DyingTick(float dt)
        {
            StepLook(dt);                          // smoke already in the air still drifts and thins
            // the heads were swept from the floor with everything else the boss made: their pictures are stepped here
            foreach (var h in heads)
                if (h.spr != null) h.spr.Step(dt);
            // what it leaves is found before the door, where feet can reach
            if (clock - dieT > 1.4f) pos = kiln + new Vec2(0, 18);
        }

        public override void OnDefeated()
        {
            if (g.Art.HasProp("furnace_choir_remains")) map.AddPropAt("remains", kiln, new PropData { pid = "furnace_choir_remains" });
        }

        // ------------------------------------------------------------ the picture

        void DrawHead(Frame f, ChoirHead h, Vec2 p, float jx)
        {
            if (h.spr == null) return;
            float dx = jx, dy = 0f;
            if (dying)
            {
                // they come down with the kiln, to where the ruin shows them lying
                float k = Mth.Clamp((clock - dieT) / 0.86f, 0f, 1f);
                k *= k;
                dy = MathF.Round((h.kind == Tenor ? 47f : 10f) * k);
                dx += MathF.Round((h.kind == Tenor ? 24f : h.kind == Bass ? 3f : -4f) * k) + (k < 1f ? MathF.Round(MathF.Sin(clock * 40f + h.kind * 2f)) : 0f);
            }
            else if (h.kind == Tenor && h.song == 2 && breath != null) dx += MathF.Round(MathF.Cos(breathAng) * 3f);
            h.spr.flip = false;
            h.spr.Draw(f.world, p + h.root, dx, dy);
        }

        void DrawHeadUi(RenderList r, ChoirHead h, Vec2 p)
        {
            // shown where that head's fire shows: on its stove, or on the door for the tenor
            // (over the masks it would sit under the boss's own health bar)
            float x = p.x + h.root.x;
            if (h.lit)
            {
                if (h.fire >= h.maxFire - 0.5f || coreOpen) return;
                // its own fire, burning down
                float y = h.kind == Tenor ? p.y - 37f : p.y - 22f;
                float k = Mth.Clamp(h.fire / h.maxFire, 0f, 1f);
                r.Rect(x - 12, y, 24, 5, Ink);
                r.Rect(x - 11, y + 1, 22, 3, Rgba.Hex("5a3026"));
                r.Rect(x - 11, y + 1, MathF.Ceiling(22f * k), 3, k > 0.5f ? Gold : Ember);
                r.Rect(x - 11, y + 1, MathF.Ceiling(22f * k), 1, k > 0.5f ? Hot : Gold);
            }
            else if (h.darkT > 0f && !coreOpen)
            {
                // the count: how long until the others have sung it alight
                float y = h.kind == Tenor ? p.y - 28f : p.y - 21f;
                int n = (int)MathF.Ceiling(h.darkT);
                bool urgent = h.darkT < 2.5f;
                var col = urgent && (int)(clock * 8f) % 2 == 0 ? Hot : Gold;
                r.Rect(x - 6, y - 1, 12, 11, Ink.WithA(0.8f));
                r.TextCentered(n.ToString(), x + 1, y, col);
                float k = Mth.Clamp(h.darkT / Math.Max(0.1f, h.darkFor), 0f, 1f);
                r.Rect(x - 9, y + 11, 18, 3, Ink);
                r.Rect(x - 8, y + 12, MathF.Ceiling(16f * (1f - k)), 1, col);
            }
        }

        /// A spark of fire crawling over the brick from a lit head to a dark one.
        void DrawPilot(RenderList r, ChoirHead from, ChoirHead to, Vec2 p)
        {
            float k = 1f - Mth.Clamp(to.darkT / Math.Max(0.1f, to.darkFor), 0f, 1f);
            Vec2 a = p + from.mouth, b = p + to.mouth;
            Vec2 c = (a + b) * 0.5f + new Vec2(0, -9f);
            for (int i = 0; i < 5; i++)
            {
                float t = k - i * 0.035f;
                if (t <= 0f) break;
                float u = 1f - t;
                Vec2 q = (a * (u * u) + c * (2f * u * t) + b * (t * t)).Round();
                if (i == 0)
                {
                    r.Rect(q.x - 2, q.y - 1, 5, 3, Ink);
                    r.Rect(q.x - 1, q.y - 2, 3, 5, Ink);
                    r.Rect(q.x - 1, q.y - 1, 3, 3, (int)(clock * 14f) % 2 == 0 ? Hot : Gold);
                }
                else r.Rect(q.x, q.y, i < 3 ? 2 : 1, i < 3 ? 2 : 1, (i < 3 ? Gold : Ember).WithA(1f - i * 0.18f));
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = kiln.Round();
            float jx = stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;
            bool whole = !dying || (spr != null && spr.Frame < 4);

            // ---- on the floor, under everything
            r.layer = Layers.Decal;
            r.key = 0;
            foreach (var m in marks)
            {
                float a = Mth.Clamp(m.t / 2f, 0f, 1f);
                if (m.kind == 0) r.Prop("furnace_choir_scorch", m.pos.x, m.pos.y, 0, false, new Rgba(1, 1, 1, a));
                else r.Prop("furnace_choir_splat", m.pos.x, m.pos.y, m.t > 7.6f ? 0 : 1, false, new Rgba(1, 1, 1, a));
            }
            foreach (var fl in flights)
            {
                // the shadow of slag in the air
                float u = fl.t / fl.time;
                Vec2 g0 = new Vec2(fl.from.x, kiln.y + 6f);
                Vec2 q = g0.Lerp(fl.to, u).Round();
                r.Disc(q.x, q.y, 4f + 3f * u, 2f + 1.5f * u, new Rgba(0.09f, 0.07f, 0.11f, 0.2f + 0.3f * u));
            }
            var treble = heads[Treble];
            if (treble != null && treble.song == 1 && treble.songT > 0f && !dying)
            {
                // where the embers will go: a fan of dotted lines from the treble toward the player
                var pl = map.player;
                if (pl != null)
                {
                    Vec2 from = kiln + treble.mouth + new Vec2(0, 9);
                    Vec2 aim = (pl.Center() - from).Normalized();
                    float grow = Mth.Clamp(treble.songT / 0.5f, 0f, 1f);
                    for (int k = -1; k <= 1; k++)
                    {
                        Vec2 d = aim.Rotated(k * Mth.DegToRad(27f));
                        float off = Mth.Fmod(clock * 40f, 9f);
                        float reach = 70f + 180f * grow;
                        if (k != 0) r.Line((from + d * 30f).Round(), (from + d * reach).Round(), 1f, Ember.WithA(0.4f));
                        for (float t = 30f + off; t < reach; t += 9f)
                        {
                            Vec2 q = (from + d * t).Round();
                            float al = (k == 0 ? 0.55f : 0.95f) * (1f - 0.6f * t / reach);
                            r.Rect(q.x - 1, q.y - 1, 3, 3, Ink.WithA(al * 0.5f));
                            r.Rect(q.x - 1, q.y - 1, 2, 2, (k == 0 ? Ember : Gold).WithA(al));
                        }
                    }
                }
            }
            if (breath != null && !breath.done && !breath.fired)
            {
                // which way the breath will turn: marks running ahead of the lane
                float prog = breath.WarnProgress;
                for (int k = 1; k <= 7; k++)
                {
                    float a = breathAng + breathDir * k * 0.085f;
                    float al = (1f - k / 8f) * (0.35f + 0.65f * prog) * ((int)(clock * 10f + k) % 2 == 0 ? 1f : 0.6f);
                    for (float d = 70f; d <= breathLen - 10f; d += 62f)
                    {
                        Vec2 q = (Mouth + Vec2.FromAngle(a) * d).Round();
                        r.Rect(q.x - 1, q.y - 1, 2, 2, Gold.WithA(al));
                    }
                }
            }

            // ---- the kiln and its heads
            r.layer = Layers.Sorted;
            r.key = kiln.y;
            r.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = p.x - 112, y = p.y - 8, w = 224, h = 18, tint = Rgba.White });
            if (spr != null) spr.Draw(r, kiln, jx, 0f);
            if (whole)
            {
                if (!dying && crackGlow > 0.05f) r.Prop("furnace_choir_cracks", p.x + jx, p.y, (int)(clock * 5f) % 3, false, new Rgba(1, 1, 1, crackGlow));
                int ff = (int)(clock * 8f) % 4;
                if (!dying)
                {
                    if (heads[Bass] != null && heads[Bass].lit) r.Prop("furnace_choir_grate", p.x - StoveX + jx, p.y, ff);
                    if (heads[Treble] != null && heads[Treble].lit) r.Prop("furnace_choir_grate", p.x + StoveX + jx, p.y, (ff + 2) % 4);
                    if (heads[Tenor] != null && heads[Tenor].lit && !coreOpen && shutT <= 0f && !(spr != null && spr.name == "shut" && !spr.done)) r.Prop("furnace_choir_slots", p.x + jx, p.y, ff);
                    if (chans[2] != null && chans[2].stage == 2) r.Prop("furnace_choir_run", p.x, p.y + 1, (int)(clock * 9f) % 2);
                }
                foreach (var h in heads)
                    if (h != null) DrawHead(f, h, p, jx);
                if (!dying && active)
                    foreach (var h in heads)
                    {
                        if (h.lit || h.darkT <= 0f || coreOpen) continue;
                        ChoirHead src = null;
                        foreach (var o in heads)
                            if (o.lit && (src == null || Math.Abs(o.kind - h.kind) < Math.Abs(src.kind - h.kind))) src = o;
                        if (src != null) DrawPilot(r, src, h, p);
                    }
            }

            // flame along the tenor's breath, standing among whoever is in it
            if (breath != null && !breath.done && breath.fired)
            {
                Vec2 d = Vec2.FromAngle(breathAng);
                int n = (int)(breathLen / 15f);
                for (int i = 1; i <= n; i++)
                {
                    Vec2 q = (Mouth + d * (i * 15f - 4f)).Round();
                    r.key = q.y + 4f;
                    r.Prop("furnace_choir_flame", q.x, q.y + 4f, (int)(clock * 11f + i * 1.7f) % 4, i % 2 == 0);
                }
                r.key = kiln.y;
                // and out of its mouth, down to the floor
                for (int i = 0; i < 3; i++)
                {
                    Vec2 q = (p + heads[Tenor].mouth + new Vec2(0, 12)).Lerp(Mouth, i / 3f).Round();
                    r.Prop("furnace_choir_flame", q.x, q.y + 6f, (int)(clock * 11f + i) % 4, i % 2 == 1);
                }
            }
            // each stroke of the bellows: a ring of small flames, open where a head is dark
            var yard = ArenaBox;
            foreach (var z in rings)
            {
                if (z.done) continue;
                float gapHalf = z.gapWidth * 0.5f;
                float a0 = z.gapAngle + gapHalf, span = Mth.Tau - z.gapWidth;
                int n = Math.Max(2, (int)(z.radius * span / 13f));
                for (int i = 0; i <= n; i++)
                {
                    float a = a0 + span * i / n;
                    Vec2 q = (z.pos + Vec2.FromAngle(a) * z.radius).Round();
                    if (q.x < yard.x || q.x > yard.Right || q.y < kiln.y - 14f || q.y > yard.Bottom + 6f) continue;
                    if (MathF.Abs(q.x - kiln.x) < 104f && q.y < kiln.y + 3f) continue;         // not on the kiln itself
                    r.key = q.y + 2f;
                    r.Prop("furnace_choir_lick", q.x, q.y + 2f, (int)(clock * 12f + i * 1.3f) % 4, i % 2 == 0, z.fired ? Rgba.White : new Rgba(1, 1, 1, 0.45f));
                }
            }
            r.layer = Layers.Sorted;
            r.key = kiln.y;

            // ---- over the scene
            r.layer = Layers.Fx;
            r.key = 0;
            foreach (var fl in flights)
            {
                float u = fl.t / fl.time;
                Vec2 q = fl.from.Lerp(fl.to + new Vec2(0, -4), u) + new Vec2(0, -MathF.Sin(Mth.Pi * u) * 74f);
                q = q.Round();
                r.Prop("furnace_choir_slag", q.x, q.y, (int)(clock * 12f) % 4);
                f.Light(q, Ember, 22f, 0.5f);
            }
            foreach (var pf in puffs)
            {
                Vec2 q = pf.pos.Round();
                if (pf.t < 0f) continue;
                r.Prop(pf.steam ? "furnace_choir_steam" : "furnace_choir_puff", q.x, q.y, Math.Min(3, (int)(pf.t / 0.15f)), false, new Rgba(1, 1, 1, (pf.steam ? 0.6f : 0.8f) - pf.t));
            }
            if (pullVis > 0.03f)
            {
                // the draught: streaks of ash running in to the mouth
                Vec2 m = Mouth + new Vec2(0, 6);
                for (int i = 0; i < Streaks; i++)
                {
                    float h1 = Mth.CellHash(i, 51) / 65535f, h2 = Mth.CellHash(i, 53) / 65535f;
                    float ang = Mth.DegToRad(8f + h1 * 164f);
                    float ph = Mth.Fmod(h2 + clock * (0.75f + (i % 5) * 0.09f), 1f);
                    float dist = 300f * (1f - ph) * (1f - ph) + 26f;
                    Vec2 dir = Vec2.FromAngle(ang);
                    Vec2 a = m + dir * dist, b = m + dir * (dist + 8f + 14f * (1f - ph));
                    if (!ArenaBox.Contains(a)) continue;
                    r.Line(a.Round(), b.Round(), i % 4 == 0 ? 2f : 1f, (i % 3 == 0 ? Gold : Hot).WithA(pullVis * (0.35f + 0.6f * ph)));
                }
            }
            if (whole && !dying && active)
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                foreach (var h in heads) DrawHeadUi(r, h, p);
            }
            DrawStun(f);

            // ---- light: the smelt is dark, and every fire in it shows
            float dark = gloom * (dying ? Mth.Clamp(1f - (clock - dieT) / 1.3f, 0f, 1f) : 1f);
            f.ambient = f.ambient * new Rgba(1f - 0.2f * dark, 1f - 0.25f * dark, 1f - 0.14f * dark);
            float fl2 = 0.8f + 0.2f * MathF.Sin(clock * 23f);
            if (!dying)
            {
                foreach (var h in heads)
                {
                    if (h == null || !h.lit) continue;
                    float e = (h.song == 2 ? 0.75f : h.song == 1 ? 0.6f : 0.4f) * fl2;
                    f.Light(p + h.mouth, h.kind == Treble ? Gold : Ember, h.song != 0 ? 58f : 44f, e);
                    if (h.kind != Tenor) f.Light(p + new Vec2(h.root.x, -8), Ember, 26f, 0.4f * fl2);
                    else if (!coreOpen) f.Light(p + new Vec2(0, -14), Ember, 34f, 0.4f * fl2);
                }
                if (coreGlow > 0.02f)
                {
                    f.Light(p + new Vec2(0, -12), Gold, 120f, 0.8f * coreGlow * fl2);
                    f.Light(p + new Vec2(0, -14), Teal, 40f, 0.5f * coreGlow);
                }
                if (crackGlow > 0.05f) f.Light(p + new Vec2(0, -34), Deep, 96f, 0.35f * crackGlow * fl2);
                if (breath != null && !breath.done && breath.fired)
                {
                    Vec2 d = Vec2.FromAngle(breathAng);
                    for (float s = 40f; s < breathLen; s += 70f) f.Light(Mouth + d * s, Ember, 52f, 0.5f * fl2);
                }
                foreach (var c in chans)
                {
                    if (c == null || c.stage != 2) continue;
                    for (float y = c.y0 + 20f; y < c.y1; y += 64f) f.Light(new Vec2(c.x, y), Slag, 40f, 0.42f * fl2);
                }
                foreach (var m in marks)
                    if (m.kind == 0 && m.t > 9f) f.Light(m.pos + new Vec2(0, -6), Ember, 34f, 0.4f * fl2);
            }
            else
            {
                float k = Mth.Clamp(1f - (clock - dieT) / 1.2f, 0f, 1f);
                f.Light(p + new Vec2(0, -34), Hot, 110f, 0.9f * k);
            }
            r.layer = Layers.Sorted;
            r.key = kiln.y;
        }
    }

    /// One of the choir's three heads. It has a fire of its own, which the
    /// boss keeps count of; a hit on its mask, or on the grate (or door) its
    /// fire shows in, wears that fire down. The boss draws it.
    public sealed class ChoirHead : BossPart
    {
        readonly FurnaceChoirBoss choir;
        public readonly int kind;                  // 0 bass, 1 tenor, 2 treble
        public Vec2 root, face, mouth;             // the collar, the middle of the mask and the mouth, from the kiln's foot
        public float faceR = 13f;
        public bool lit;
        public float fire, maxFire, darkT, darkFor = 8f;
        public float hitT, noteT, outT, flareT;
        public int song, step;                     // 0 silent, 1 drawing breath, 2 singing, 3 spent
        public float songT, t2;
        public bool sung;
        Collider mask;

        public ChoirHead(FurnaceChoirBoss choir, int kind) : base(choir)
        {
            this.choir = choir;
            this.kind = kind;
            mult = 0f;                             // the boss takes its share itself (see HeadHit)
        }

        public override void Start()
        {
            base.Start();
            string name = "furnace_choir_" + (kind == 0 ? "bass" : kind == 1 ? "tenor" : "treble");
            if (g.Art.bosses.TryGetValue(name, out var art)) spr = new SpriteAnim(art, "dark");
            mask = Collider.Circle(choir.Foot.x + face.x, choir.Foot.y + face.y, faceR, Collider.Enemy, this);
            map.physics.AddDynamic(mask);
        }

        public override void OnRemoved()
        {
            if (mask != null) map.physics.RemoveDynamic(mask);
        }

        /// Alight, it is a thing to aim at. Dark, it is only iron: shots
        /// still strike it (and are told so), but nothing aims at it.
        public void SetLit(bool on)
        {
            lit = on;
            hittable = on;
            // dark, its grate (or the door) lets shots by to whatever is behind; the mask itself is still iron
            if (body != null) body.enabled = on;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (owner == null || owner.removed || owner.dying || !owner.active) return;
            choir.HeadHit(this, amount, info);
        }

        public override void Draw(Frame f) { }
    }
}
