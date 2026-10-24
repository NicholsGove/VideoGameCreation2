// The Unsown, What Was Never Planted (floor 19, the Unsown Field).
//
// A standing heap of pale seed husks with blank faces pressing out of it.
// Damage splits it, and its pieces try to come back together.
//
// The boss object itself is an invisible controller that owns the health
// bar. The fight is fought by its PIECES (UnsownPiece, below), each of them
// one of three drawings of the same creature: the great heap, the middle
// halves and the small chaff. Every piece carries its own share of the
// health; the bar is always the sum of the shares, and the boss is dead
// when every piece is.
//
// Phase 1 "Whole": the great heap walks at you. It rears up and SLAMS (a
//          marked circle in front of it, then a ring rolling out with a gap
//          in it), and it shakes husks into the air that come down as SEED
//          RAIN (marked circles round the player).
// Phase 2 "Halves" (66%): it tears in two. The halves throw husks, and
//          every so often they go to opposite sides of you and CHARGE at
//          each other: two marked lanes and a marked meeting point. Where
//          they meet is the danger. Then they cling together, and if they
//          are left for two seconds they knit back into the great heap and
//          heal (never above where the phase began). Hurt them enough while
//          they cling and they are TORN APART, both stunned.
// Phase 3 "Chaff" (33%): four small ones. They scuttle round you, hop on
//          you (marked landing), and plant seeds that come up as husk spikes
//          a few seconds later. Pairs of them call to each other and walk
//          together to join into a half (and heal). If a third piece is
//          CAUGHT BETWEEN a pair that is joining, it is crushed: stunned for
//          three seconds and open to double damage, and the pair is thrown
//          apart. Hits knock small pieces back, so they can be shoved into
//          place, and a piece that chases you into the gap gets caught.
//
// Everything is bounded: at most four pieces, eight sown seeds, twenty-four
// thrown husks, one seed rain at a time.
//
// Framework notes: BossPart passes hits straight on to the boss, which
// applies its own stun multiplier and damage text at the boss; the pieces
// here need their own share of health, their own stun and their own text,
// so UnsownPiece routes hits to UnsownBoss.PieceHit, which works out the
// damage for that piece and passes exactly that amount through the base
// class (so the bar, the break meter and the phases still work). I wished
// for a `BossBase.ApplyDamage(amount, at, textHeight)` that does the
// bookkeeping without the multiplier logic.
// Pieces move themselves (Move/Walk below) because BossBase.Slide and
// ClampToArena only know the boss's own body: ClampPiece keeps a piece's
// body circle (which sits `height` above its ground point) off the fence,
// Walk steps round furniture and squeezes through when wedged, and
// Separate eases pieces apart because Enemy colliders do not block each
// other. A `BossPart.Slide(motion)` with the same clamp would have done.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class UnsownBoss : BossBase
    {
        public const int Great = 0, Half = 1, Small = 2;

        // ---- numbers (damage for floor 1, see Dmg)
        const float SlamDmg = 30f, SlamWaveDmg = 12f, RainDmg = 12f;
        const float ChargeDmg = 20f, MeetDmg = 28f, HuskDmg = 10f;
        const float HopDmg = 12f, SpikeDmg = 16f;
        const float KnitSeconds = 2f, CrushSeconds = 3f, TornSeconds = 2.5f;
        const int MaxPieces = 4, MaxSown = 8, MaxHusks = 24;

        static readonly Rgba Chaff = Rgba.Hex("e6dec8"), Ochre = Rgba.Hex("c99b4f"), Ash = Rgba.Hex("b7a693"),
            Soil = Rgba.Hex("6b5236"), Warn = Rgba.Hex("d9a441"), Paper = Rgba.Hex("fbf9f2"), Gold = Rgba.Hex("f7d16d"),
            RainMark = Rgba.Hex("f0e6c8"), SpikeMark = Rgba.Hex("ef8a3c");

        public readonly List<UnsownPiece> pieces = new List<UnsownPiece>();
        Vec2 home;

        // ---- what the arena holds
        sealed class Sown { public Vec2 pos; public float t, warn; public bool up; public float upT; }
        readonly List<Sown> sown = new List<Sown>();
        sealed class Fall { public Vec2 at; public float t, len; public int seed; }
        readonly List<Fall> falls = new List<Fall>();
        readonly List<UnsownHusk> husks = new List<UnsownHusk>();

        // ---- the fight's own clocks
        float transformT;            // > 0 while pieces are tearing apart for a new phase
        int transformTo;             // the phase the tear leads to
        float chargeCd = 3f, joinCd = 4f;
        UnsownPiece joinA, joinB;    // a pair trying to come back together
        float joinT;                 // how long they have been at it
        float tornDamage;            // damage taken by a clinging pair (phase 2)
        bool toldJoin, toldCrush, toldTear;
        bool routing;
        float hitMult = 1f, textH = 100f;
        float hintT;

        public UnsownBoss()
        {
            bodyY = 30f;
            bodyR = 30f;
        }

        protected override float TextHeight => textH;
        public override float DrawExtent => 900f;
        protected override string BrokenText => "BROKEN: every piece falls still!";
        protected override float StunMult => routing ? hitMult : 2f;
        protected override float DamageMult(HitInfo info) => routing ? hitMult : 1f;

        float PhaseLine(int p) => p <= 1 ? maxHp : def.phases[Math.Min(def.phases.Count, p - 1) - 1] * maxHp;

        // ------------------------------------------------------------ the field

        protected override void OnStart()
        {
            spr = null;                            // the pieces have the sheets; the boss itself is not seen
            SetPresent(false);
        }

        /// A bare ploughed field. Nothing grows in it. Round its edges: a seed
        /// drill left where it stopped, emptied sacks, a scarecrow cross with
        /// nothing on it, heaps of husks and chaff blown into drifts.
        public override void BuildArena()
        {
            var box = ArenaBox;
            home = pos;
            Furnish("unsown_drill", new Vec2(box.x + 44, box.y + 40), 52f, 12f, -8f, false);
            Furnish("unsown_sacks", new Vec2(box.Right - 30, box.y + 30), 30f, 10f, -4f, true);
            Furnish("unsown_sacks", new Vec2(box.x + 26, box.Bottom - 22), 30f, 10f, -4f, false);
            var cross = new Obstacle("unsown_cross") { r = 4f, footY = -2f, chip = Rgba.Hex("7d6146"), pos = new Vec2(box.Right - 34, box.Bottom - 30).Round() };
            map.AddNow(cross);
            var cross2 = new Obstacle("unsown_cross") { r = 4f, footY = -2f, chip = Rgba.Hex("7d6146"), flip = true, pos = new Vec2(box.x + 120, box.y + 18).Round() };
            map.AddNow(cross2);
            map.AddDecor("unsown_heap", new Vec2(box.Right - 70, box.y + 22), false);
            map.AddDecor("unsown_heap", new Vec2(box.x + 14, box.Center.y + 30), true);
            map.AddDecor("unsown_heap", new Vec2(box.Right - 14, box.Center.y + 50), false);
            map.AddDecor("unsown_heap", new Vec2(box.Center.x + 150, box.Bottom - 10), true);
            for (int i = 0; i < 16; i++)
            {
                Vec2 p = new Vec2(box.x + 30 + Mth.CellHash(i, 1901) / 65535f * (box.w - 60), box.y + 30 + Mth.CellHash(i, 1903) / 65535f * (box.h - 50));
                map.AddDecor(i % 2 == 0 ? "unsown_chaff_a" : "unsown_chaff_b", p.Round(), Mth.CellHash(i, 1907) % 2 == 0, true);
            }
            // the great heap waits as a mound in the furrows
            var gp = MakePiece(Great, home, maxHpSafe());
            gp.act = "sleep";
            map.AddNow(gp);
            pieces.Add(gp);
        }

        float maxHpSafe() => maxHp > 1f ? maxHp : 1f;

        void Furnish(string prop, Vec2 at, float w, float h, float footY, bool flip)
        {
            var o = new Obstacle(prop) { w = w, h = h, footY = footY, flip = flip, chip = Rgba.Hex("a68a60"), pos = at.Round() };
            map.AddNow(o);
        }

        UnsownPiece MakePiece(int size, Vec2 at, float share)
        {
            var pc = new UnsownPiece(this, size) { share = share };
            pc.radius = size == Great ? 32f : size == Half ? 20f : 10f;
            pc.height = size == Great ? 36f : size == Half ? 20f : 13f;
            pc.pos = ClampPiece(pc, at);
            pc.group = "boss_add";
            return pc;
        }

        public override void Activate()
        {
            base.Activate();
            foreach (var pc in pieces)
            {
                pc.share = hp;
                pc.act = "rise";
                pc.t = 1.6f;
                pc.Play("rise", true);
            }
            g.Sfx("roar", 0.55f, -3f);
            Shake(4f);
            Go("intro", 1.6f);
        }

        /// The view leans toward the middle of the pieces.
        public override Vec2 CameraLean(Player pl)
        {
            Vec2 d = (pos + new Vec2(0, -24) - pl.pos) * 0.3f;
            float len = d.Length();
            return len > 56f ? d * (56f / len) : d;
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            pieces.RemoveAll(p => p.removed);
            Reconcile();
            foreach (var pc in pieces)
            {
                pc.hitT = Math.Max(0f, pc.hitT - dt);
                pc.flash = Math.Max(0f, pc.flash - dt);
                if (pc.spr != null) pc.spr.Step(dt, pc.stunT > 0f || stunT > 0f ? 0.5f : 1f);
                Animate(pc);
            }
            // the middle of the pieces stands for the boss (camera, text)
            if (pieces.Count > 0)
            {
                Vec2 c = Vec2.Zero;
                float wsum = 0f;
                foreach (var pc in pieces)
                {
                    float w = pc.size == Great ? 4f : pc.size == Half ? 2f : 1f;
                    c += pc.pos * w;
                    wsum += w;
                }
                pos = c / wsum;
            }
            for (int i = falls.Count - 1; i >= 0; i--)
            {
                falls[i].t += dt;
                if (falls[i].t >= falls[i].len) falls.RemoveAt(i);
            }
            for (int i = sown.Count - 1; i >= 0; i--)
            {
                var s = sown[i];
                s.t += dt;
                if (s.up)
                {
                    s.upT += dt;
                    if (s.upT > 1.1f) sown.RemoveAt(i);
                }
            }
            husks.RemoveAll(h => h.removed);
            hintT = Math.Max(0f, hintT - dt);
        }

        /// The bar is the sum of the pieces. If something outside the fight
        /// set the bar (a test), the pieces follow it.
        void Reconcile()
        {
            if (dying || !active) return;
            float sum = 0f;
            foreach (var pc in pieces) sum += Math.Max(0f, pc.share);
            if (sum <= 0f || Math.Abs(sum - hp) < 0.05f) return;
            float k = hp / sum;
            foreach (var pc in pieces) pc.share *= k;
        }

        protected override void OnStunned()
        {
            foreach (var pc in pieces) pc.Play("stun");
        }

        protected override void OnStunEnd()
        {
            base.OnStunEnd();
            state = "fight";
        }

        // ------------------------------------------------------------ hits

        /// A hit on one piece: its own stun doubles it, the break meter's
        /// stagger doubles it, and it can take no more than the piece holds
        /// (unless it is the last piece).
        public void PieceHit(UnsownPiece pc, float amount, HitInfo info)
        {
            if (!active || dying || pc.removed || pc.share <= 0f) return;
            float mult = stunT > 0f ? 2f : pc.stunT > 0f ? 2f : 1f;
            float dealt = amount * mult;
            int live = 0;
            foreach (var p in pieces)
                if (!p.removed && p.share > 0f) live++;
            if (live > 1) dealt = Math.Min(dealt, pc.share);
            else
            {
                lastSize = pc.size;
                lastFlip = pc.Flip;
            }
            if (amount <= 0f) return;
            hitMult = dealt / amount;
            // the text and sparks go up from the piece that was hit
            Vec2 keep = pos;
            float keepY = bodyY;
            pos = pc.pos;
            bodyY = pc.height;
            textH = pc.size == Great ? 96f : pc.size == Half ? 60f : 34f;
            routing = true;
            float before = hp;
            base.TakeDamage(amount, info);
            routing = false;
            pos = keep;
            bodyY = keepY;
            float took = Math.Max(0f, before - Math.Max(0f, hp));
            if (dying) return;
            pc.share -= took;
            pc.hitT = 0.12f;
            pc.flash = 0.08f;
            if (pc.spr != null) pc.spr.flash = 0.08f;
            if (info.hasDir && !info.dot)
            {
                float k = pc.size == Small ? 70f : pc.size == Half ? 22f : 0f;
                pc.push += info.dir.Normalized() * k;
            }
            if (pc.act == "cling" && !info.dot) tornDamage += took;
            if (pc.share <= 0.01f)
            {
                var dead = pc;
                map.Defer(() => KillPiece(dead));
            }
            else if (pc.splitAt > 0f && pc.share <= pc.splitAt && pc.act != "split" && transformT <= 0f)
            {
                pc.splitAt = 0f;
                pc.act = "split";
                pc.t = 0.6f;
                pc.Play("split", true);
                g.Sfx("chop", 0.6f, -4f);
            }
        }

        /// A piece with nothing left falls apart into husks.
        void KillPiece(UnsownPiece pc)
        {
            if (pc.removed || dying) return;
            pc.share = 0f;
            if (pc.spr != null && pc.spr.art.anims.TryGetValue("death", out var an))
                map.corpses.Add(new Corpse { art = pc.spr.art, anim = an, pos = pc.pos, flip = pc.spr.flip });
            map.bullets.SparkAt(pc.pos + new Vec2(0, -pc.height), Chaff, 18);
            map.bullets.SparkAt(pc.pos + new Vec2(0, -pc.height), Ochre, 10);
            g.Sfx("kill", pc.size == Small ? 1.4f : 1.0f, -3f);
            if (joinA == pc || joinB == pc) EndJoin(false);
            pieces.Remove(pc);
            pc.Remove();
            g.EnemiesKilled++;
            if (g.Run != null) g.Run.kills++;
            int live = 0;
            foreach (var p in pieces)
                if (!p.removed && p.share > 0f) live++;
            if (live == 0)
            {
                lastSize = pc.size;
                lastFlip = pc.spr != null && pc.spr.flip;
                pos = pc.pos;
                Die();
            }
            else if (pieces.Count == 1 && hintT <= 0f)
            {
                hintT = 4f;
                map.bullets.Text(pieces[0].pos + new Vec2(0, -50), "the last of it", Ash);
            }
        }

        int lastSize = Small;
        bool lastFlip;

        // ------------------------------------------------------------ phases

        protected override void OnPhase(int p)
        {
            // the world changes after the step (this runs inside a hit)
            transformTo = p;
            transformT = 0.8f;
            EndJoinQuiet();
            foreach (var pc in pieces)
            {
                pc.act = "split";
                pc.t = 0.8f;
                pc.Play("split", true);
                pc.stunT = 0f;
            }
            ClearLanes();
            if (p == 2)
            {
                g.Toast("The Unsown tears in two. Keep the halves apart: if they cling together for two seconds, they heal.");
                map.bullets.Text(pos + new Vec2(0, -110), "HALVES", Gold);
                g.Sfx("roar", 0.7f, -2f);
            }
            else if (p == 3)
            {
                g.Toast("It falls into chaff. When two small ones join, it heals. Get a third one caught between them to crush it.");
                map.bullets.Text(pos + new Vec2(0, -80), "CHAFF", Gold);
                g.Sfx("roar", 1.4f, -2f);
            }
            Shake(5f);
        }

        void ClearLanes()
        {
            foreach (var pc in pieces)
            {
                if (pc.lane != null) pc.lane.done = true;
                pc.lane = null;
            }
        }

        /// All pieces have finished tearing: replace them with the next size.
        void DoTransform()
        {
            if (dying) return;
            float total = 0f;
            var olds = new List<UnsownPiece>();
            foreach (var pc in pieces)
                if (!pc.removed && pc.share > 0f)
                {
                    total += pc.share;
                    olds.Add(pc);
                }
            if (olds.Count == 0) return;
            int size = transformTo >= 3 ? Small : Half;
            int n = size == Small ? 4 : 2;
            var spots = new List<Vec2>();
            for (int i = 0; i < n; i++)
            {
                var from = olds[i % olds.Count];
                float side = (i % 2 == 0 ? -1f : 1f);
                float spread = size == Small ? (olds.Count == 1 ? 18f + 14f * (i / 2) : 16f) : 30f;
                spots.Add(from.pos + new Vec2(side * spread, (size == Small && olds.Count == 1 ? (i < 2 ? -10f : 10f) : 0f)));
            }
            foreach (var pc in olds)
            {
                pieces.Remove(pc);
                pc.Remove();
            }
            for (int i = 0; i < n; i++)
            {
                var np = MakePiece(size, spots[i], total / n);
                float side = (i % 2 == 0 ? -1f : 1f);
                np.push = new Vec2(side * (size == Small ? 90f : 110f), (size == Small ? (i < 2 ? -30f : 30f) : 0f));
                np.act = "land";
                np.t = 0.7f;
                np.Play("idle", true);
                np.cd = 1.2f + i * 0.5f;
                np.slot = i;
                map.AddNow(np);
                pieces.Add(np);
            }
            map.bullets.SparkAt(pos + new Vec2(0, -30), Chaff, 30);
            g.Sfx("harvest", 0.6f, -2f);
            chargeCd = 3.5f;
            joinCd = 5f;
        }

        /// One piece splits in two (a merged piece that has taken enough).
        void SplitOne(UnsownPiece pc)
        {
            if (pc.removed || dying || pc.size >= Small) return;
            int size = pc.size + 1;
            float share = pc.share / 2f;
            pieces.Remove(pc);
            pc.Remove();
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var np = MakePiece(size, pc.pos + new Vec2(side * (size == Half ? 28f : 14f), 0f), share);
                np.push = new Vec2(side * 100f, 0f);
                np.act = "land";
                np.t = 0.6f;
                np.cd = 1.5f + i * 0.6f;
                np.slot = pc.slot * 2 + i;
                map.AddNow(np);
                pieces.Add(np);
            }
            map.bullets.SparkAt(pc.pos + new Vec2(0, -pc.height), Chaff, 20);
            g.Sfx("harvest", 0.8f, -4f);
        }

        /// Two pieces of one size become one of the next size up, and heal.
        void Merge(UnsownPiece a, UnsownPiece b)
        {
            if (a.removed || b.removed || dying) return;
            int size = a.size - 1;
            float total = 0f;
            foreach (var pc in pieces) total += pc.share;
            float cap = PhaseLine(phase);
            float heal = Math.Max(0f, Math.Min(maxHp * (size == Great ? 0.06f : 0.04f), cap - total));
            Vec2 at = (a.pos + b.pos) * 0.5f;
            float share = a.share + b.share + heal;
            pieces.Remove(a);
            pieces.Remove(b);
            a.Remove();
            b.Remove();
            var np = MakePiece(size, at, share);
            np.act = "form";
            np.t = 0.7f;
            np.Play("form", true);
            // it comes apart again after a smaller blow than the first time
            np.splitAt = Math.Max(1f, share - maxHp * (size == Great ? 0.08f : 0.05f));
            np.cd = 1.4f;
            np.slot = Math.Min(a.slot, b.slot);
            map.AddNow(np);
            pieces.Add(np);
            hp = Math.Min(maxHp, hp + heal);
            map.bullets.SparkAt(at + new Vec2(0, -np.height), Chaff, 24);
            map.bullets.Text(at + new Vec2(0, size == Great ? -104 : -66), heal > 0.5f ? "IT KNITS BACK TOGETHER (+" + Mth.RoundToInt(heal) + ")" : "IT KNITS BACK TOGETHER", Ash);
            g.Sfx("build", 0.6f, -2f);
            if (!toldJoin)
            {
                toldJoin = true;
                g.Toast(size == Great ? "The halves joined and healed. Hit them hard while they cling and they tear apart." : "Two pieces joined and healed. Stand so that another piece walks in between them.");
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
                    state = "fight";
                    foreach (var pc in pieces)
                    {
                        pc.act = "idle";
                        pc.t = 0.8f;
                    }
                }
                return;
            }
            if (transformT > 0f)
            {
                transformT -= dt;
                if (transformT <= 0f) map.Defer(DoTransform);
                return;
            }
            var list = new List<UnsownPiece>(pieces);
            foreach (var pc in list)
            {
                if (pc.removed) continue;
                Push(pc, dt);
                if (pc.stunT > 0f)
                {
                    pc.stunT -= dt;
                    if (pc.stunT <= 0f)
                    {
                        pc.act = "idle";
                        pc.t = 0.6f;
                    }
                    continue;
                }
                switch (pc.size)
                {
                    case Great: ThinkGreat(pc, dt, pl); break;
                    case Half: ThinkHalf(pc, dt, pl); break;
                    default: ThinkSmall(pc, dt, pl); break;
                }
            }
            Separate(dt);
            if (phase == 2) ChargeCoordinator(dt, pl);
            if (phase >= 3) JoinCoordinator(dt, pl);
            if (joinA != null) JoinStep(dt);
        }

        /// Pieces do not collide with each other, so the swarm would pile up
        /// into one heap: ease overlapping pieces apart, except a pair that
        /// is meant to touch (joining, clinging, charging into each other)
        /// and a piece that is caught or in the air.
        void Separate(float dt)
        {
            for (int i = 0; i < pieces.Count; i++)
                for (int j = i + 1; j < pieces.Count; j++)
                {
                    var a = pieces[i];
                    var b = pieces[j];
                    if (a.removed || b.removed || a.partner == b || b.partner == a) continue;
                    if (Fixed(a) && Fixed(b)) continue;
                    // the sprites are taller than they are wide: measure up and down as nearer
                    Vec2 d = b.pos - a.pos;
                    float want = (a.radius + b.radius) * 1.0f;
                    float len = new Vec2(d.x, d.y * 0.55f).Length();
                    if (len >= want) continue;
                    float real = d.Length();
                    Vec2 n = real > 0.01f ? d / real : Vec2.Right;
                    float k = Math.Min(want - len, 60f * dt);
                    if (!Fixed(a)) Move(a, n * -k * (Fixed(b) ? 1f : 0.5f));
                    if (!Fixed(b)) Move(b, n * k * (Fixed(a) ? 1f : 0.5f));
                }
        }

        static bool Fixed(UnsownPiece pc) => pc.act == "hop" || pc.act == "charge" || pc.act == "cling" || pc.act == "split" || pc.act == "gone" || pc.stunT > 0f;

        void Push(UnsownPiece pc, float dt)
        {
            if (pc.push.LengthSq() < 1f) { pc.push = Vec2.Zero; return; }
            Move(pc, pc.push * dt);
            pc.push *= Math.Max(0f, 1f - 5f * dt);
        }

        /// Keep a piece's ground point where its whole body (a circle
        /// `height` above the ground point) stays clear of the fence.
        Vec2 ClampPiece(UnsownPiece pc, Vec2 p)
        {
            var b = ArenaBox;
            float side = pc.radius + 6f, top = pc.height + pc.radius + 4f, bottom = 8f;
            return new Vec2(Mth.Clamp(p.x, b.x + side, b.Right - side), Mth.Clamp(p.y, b.y + top, b.Bottom - bottom));
        }

        Collider Move(UnsownPiece pc, Vec2 motion)
        {
            if (pc.body == null) { pc.MoveTo(ClampPiece(pc, pc.pos + motion)); return null; }
            Vec2 c = map.physics.Move(new Vec2(pc.body.x, pc.body.y), pc.body.r, motion, Collider.Solid, pc.body, out var hit);
            Vec2 p = ClampPiece(pc, c + new Vec2(0, pc.height));
            pc.MoveTo(p);
            return hit;
        }

        bool Walk(UnsownPiece pc, Vec2 target, float speed, float dt, float arrive = 4f)
        {
            target = ClampPiece(pc, target);
            Vec2 to = target - pc.pos;
            float d = to.Length();
            if (d <= arrive) return true;
            Vec2 dir = to / d;
            float step = Math.Min(d, speed * dt);
            Vec2 before = pc.pos;
            if (pc.stuckT > 0.5f)
            {
                // wedged against furniture for a while: loose chaff squeezes through
                pc.MoveTo(ClampPiece(pc, pc.pos + dir * step));
                pc.stuckT = Math.Max(0f, pc.stuckT - dt * 0.5f);
            }
            else
            {
                var hit = Move(pc, dir * step);
                // blocked by furniture or another piece: step round it (keep to one side)
                if (hit != null && pc.pos.DistanceTo(before) < step * 0.5f)
                {
                    if (pc.sideT <= 0f) { pc.side = g.Rnd.Chance(0.5f) ? 1f : -1f; pc.sideT = 0.6f; }
                    Move(pc, dir.Rotated(pc.side * 1.3f) * step);
                }
                pc.stuckT = pc.pos.DistanceTo(before) < step * 0.35f ? pc.stuckT + dt : 0f;
            }
            pc.sideT = Math.Max(0f, pc.sideT - dt);
            pc.Face(dir);
            pc.walking = true;
            return false;
        }

        // ---- the great heap

        void ThinkGreat(UnsownPiece pc, float dt, Player pl)
        {
            pc.walking = false;
            Vec2 to = pl.pos - pc.pos;
            switch (pc.act)
            {
                case "rise":
                case "form":
                case "land":
                    pc.t -= dt;
                    if (pc.t <= 0f) { pc.act = "idle"; pc.t = 0.6f; }
                    break;
                case "split":
                    pc.t -= dt;
                    if (pc.t <= 0f && transformT <= 0f)
                    {
                        var one = pc;
                        pc.act = "gone";
                        map.Defer(() => SplitOne(one));
                    }
                    break;
                case "idle":
                    pc.t -= dt;
                    pc.Face(to);
                    if (to.Length() > 70f) Walk(pc, pl.pos, def.speed * 0.6f, dt, 60f);
                    if (pc.t <= 0f)
                    {
                        pc.cycle++;
                        bool rain = pc.cycle % 3 == 2 || (to.Length() > 150f && pc.cycle % 2 == 1);
                        if (rain && falls.Count == 0)
                        {
                            pc.act = "rain_wind";
                            pc.t = Wait(0.9f);
                            pc.Play("rain_windup", true);
                            g.Sfx("harvest", 0.5f, -4f);
                        }
                        else
                        {
                            pc.act = "slam_wind";
                            pc.t = Wait(0.95f);
                            pc.Face(to);
                            pc.aim = pc.pos + to.Normalized() * 46f + new Vec2(0, 4f);
                            pc.aim = ClampToArena(pc.aim, 20f);
                            pc.zone = Blast(pc.aim, 42f, 0.95f, SlamDmg, Warn);
                            pc.Play("slam_windup", true);
                            g.Sfx("roar", 0.8f, -6f);
                        }
                    }
                    break;
                case "slam_wind":
                    pc.t -= dt;
                    if (pc.t <= 0f)
                    {
                        pc.act = "slam";
                        pc.t = 1.2f;
                        pc.Play("slam", true);
                        Shake(6f);
                        g.Sfx("break", 0.5f);
                        g.Sfx("chop", 0.5f, -2f);
                        map.bullets.SparkAt(pc.aim, Soil, 16);
                        map.bullets.SparkAt(pc.aim, Chaff, 10);
                        float gap = (pl.pos - pc.aim).Angle() + g.Rnd.Range(-0.9f, 0.9f);
                        Wave(pc.aim, 40f, 96f, 2.8f, SlamWaveDmg, Ochre, gap, phase >= 2 ? 0.9f : 1.1f);
                    }
                    break;
                case "slam":
                case "rain_rec":
                    pc.t -= dt;
                    if (pc.t <= 0f)
                    {
                        pc.act = "idle";
                        pc.t = Wait(phase >= 2 ? 1.1f : 1.5f);      // it can be hit freely here
                    }
                    break;
                case "rain_wind":
                    pc.t -= dt;
                    if (pc.t <= 0f)
                    {
                        pc.act = "rain_rec";
                        pc.t = 1.3f;
                        pc.Play("rain", true);
                        g.Sfx("shotgun", 0.5f, -6f);
                        SeedRain(pl, phase >= 2 ? 11 : 9);
                    }
                    break;
            }
        }

        /// Husks thrown up come down round the player: one where they stand,
        /// the rest spread about, each marked before it lands.
        void SeedRain(Player pl, int n)
        {
            var box = ArenaBox;
            for (int i = 0; i < n; i++)
            {
                Vec2 at;
                if (i == 0) at = pl.pos;
                else
                {
                    float a = g.Rnd.Float() * Mth.Tau;
                    float r = 26f + g.Rnd.Float() * 110f;
                    at = pl.pos + new Vec2(MathF.Cos(a) * r, MathF.Sin(a) * r * 0.8f);
                }
                at = ClampToArena(at, 14f);
                float warn = 1.1f + i * 0.06f;
                Blast(at, 16f, warn, RainDmg, RainMark);
                falls.Add(new Fall { at = at, len = Wait(warn), seed = i });
            }
        }

        // ---- the halves

        void ThinkHalf(UnsownPiece pc, float dt, Player pl)
        {
            pc.walking = false;
            Vec2 to = pl.pos - pc.pos;
            switch (pc.act)
            {
                case "form":
                case "land":
                    pc.t -= dt;
                    if (pc.t <= 0f) { pc.act = "idle"; pc.t = 0.4f; }
                    break;
                case "split":
                    pc.t -= dt;
                    if (pc.t <= 0f && transformT <= 0f)
                    {
                        var one = pc;
                        pc.act = "gone";
                        map.Defer(() => SplitOne(one));
                    }
                    break;
                case "idle":
                {
                    // keep a distance, each half on its own side of the player
                    pc.cd -= dt;
                    float side = pc.slot % 2 == 0 ? 1f : -1f;
                    Vec2 spot = pl.pos + new Vec2(side * 110f, -20f + 30f * MathF.Sin(clock * 0.7f + pc.slot));
                    Walk(pc, ClampToArena(spot, 30f), def.speed * 0.9f, dt, 10f);
                    pc.Face(to);
                    if (pc.cd <= 0f && phase >= 3 && pc.cycle % 2 == 1)
                    {
                        pc.cycle++;
                        StartCharge(pc, pl);
                    }
                    else if (pc.cd <= 0f && husks.Count < MaxHusks - 5 && to.Length() < 240f)
                    {
                        pc.cycle++;
                        pc.act = "throw_wind";
                        pc.t = Wait(0.6f);
                        pc.Play("throw_windup", true);
                        pc.Face(to);
                    }

                    break;
                }
                case "throw_wind":
                    pc.t -= dt;
                    pc.Face(to);
                    if (pc.t <= 0f)
                    {
                        pc.act = "throw";
                        pc.t = 0.7f;
                        pc.Play("throw", true);
                        ThrowHusks(pc, pl, 5);
                        pc.cd = g.Rnd.Range(2.2f, 3.0f);
                    }
                    break;
                case "throw":
                    pc.t -= dt;
                    if (pc.t <= 0f) { pc.act = "idle"; pc.t = 0.5f; }
                    break;
                case "flank":
                {
                    // go round to its side of the player
                    pc.t -= dt;
                    bool there = Walk(pc, pc.aim, 150f, dt, 8f);
                    if (there || pc.t <= 0f) pc.ready = true;
                    break;
                }
                case "charge_wind":
                    pc.t -= dt;
                    pc.Face(pc.dest - pc.pos);
                    if (pc.t <= 0f)
                    {
                        pc.act = "charge";
                        pc.from = pc.pos;
                        pc.t = pc.travel;
                        pc.Play("charge", true);
                        g.Sfx("roar", 1.2f, -8f);
                    }
                    break;
                case "charge":
                {
                    pc.t -= dt;
                    float k = 1f - Mth.Clamp(pc.t / pc.travel, 0f, 1f);
                    Vec2 want = pc.from.Lerp(pc.dest, k);
                    Move(pc, want - pc.pos);
                    pc.Face(pc.dest - pc.from);
                    if (g.Rnd.Chance(0.5f)) map.bullets.SparkAt(pc.pos + new Vec2(0, -2), Soil, 1);
                    if (pc.t <= 0f)
                    {
                        if (pc.lane != null) pc.lane = null;
                        if (pc.partner != null && !pc.partner.removed && pc.partner.act == "charge_done")
                            Clash(pc, pc.partner);
                        else if (pc.partner != null && !pc.partner.removed && pc.partner.act == "charge")
                            pc.act = "charge_done";
                        else
                        {
                            pc.act = "idle";
                            pc.cd = 2f;
                            Shake(3f);
                        }
                    }
                    break;
                }
                case "charge_done":
                    break;
                case "cling":
                    pc.Face(pc.partner != null ? pc.partner.pos - pc.pos : to);
                    break;
                case "recoil":
                    pc.t -= dt;
                    if (pc.t <= 0f) { pc.act = "idle"; pc.cd = 1.5f; }
                    break;
            }
        }

        /// Phase 3: a half on its own runs straight through the player.
        void StartCharge(UnsownPiece pc, Player pl)
        {
            Vec2 dir = (pl.pos - pc.pos).Normalized();
            if (dir.LengthSq() < 0.01f) dir = Vec2.Right;
            Vec2 dest = ClampToArena(pl.pos + dir * 40f, 26f);
            float wind = 0.8f;
            pc.dest = dest;
            pc.travel = Math.Max(0.3f, pc.pos.DistanceTo(dest) / 260f);
            pc.act = "charge_wind";
            pc.t = Wait(wind);
            pc.partner = null;
            pc.Play("charge_windup", true);
            pc.Face(dir);
            var z = Lane(pc.pos + new Vec2(0, -4), dest + new Vec2(0, -4), 26f, wind, ChargeDmg, Warn);
            z.live = pc.travel;
            pc.lane = z;
            pc.cd = g.Rnd.Range(2.5f, 3.5f);
            g.Sfx("roar", 1.2f, -8f);
        }

        void ThrowHusks(UnsownPiece pc, Player pl, int n)
        {
            Vec2 from = pc.pos + new Vec2(pc.Flip ? -14f : 14f, -26f);
            Vec2 dir = (pl.Center() - from).Normalized();
            float spread = Mth.DegToRad(n >= 5 ? 44f : 34f);
            for (int i = 0; i < n && husks.Count < MaxHusks; i++)
            {
                float t = n == 1 ? 0f : (float)i / (n - 1) - 0.5f;
                Vec2 d = dir.Rotated(t * spread);
                var hk = new UnsownHusk(this) { vel = d * 118f, dmg = Dmg(HuskDmg), life = 3f };
                Spawn(hk, from);
                husks.Add(hk);
            }
            g.Sfx("spit", 0.8f, -4f);
        }

        /// Phase 2: both halves go to opposite sides of the player and run at
        /// each other. The lanes and the meeting point are marked first.
        void ChargeCoordinator(float dt, Player pl)
        {
            var halves = new List<UnsownPiece>();
            foreach (var pc in pieces)
                if (pc.size == Half && !pc.removed) halves.Add(pc);
            if (halves.Count != 2) return;
            var a = halves[0];
            var b = halves[1];
            if (a.act == "flank" && b.act == "flank")
            {
                if (a.ready && b.ready) BeginRun(a, b, pl);
                return;
            }
            if (a.act == "flank" || b.act == "flank")
            {
                foreach (var pc in halves)
                    if (pc.act == "flank") { pc.act = "idle"; pc.partner = null; }
                return;
            }
            if (a.act != "idle" || b.act != "idle") return;
            chargeCd -= dt;
            if (chargeCd > 0f) return;
            chargeCd = g.Rnd.Range(4.2f, 5.4f);
            // the line through the player, across the field the long way
            float ang = g.Rnd.Chance(0.6f) ? g.Rnd.Range(-0.35f, 0.35f) : Mth.Pi * 0.5f + g.Rnd.Range(-0.3f, 0.3f);
            Vec2 axis = Vec2.FromAngle(ang);
            Vec2 c = ClampToArena(pl.pos, 70f);
            float reach = Math.Abs(axis.x) > 0.7f ? 140f : 105f;
            Vec2 pa = ClampToArena(c - axis * reach, 30f), pb = ClampToArena(c + axis * reach, 30f);
            // the nearer half takes the nearer side
            if (a.pos.DistanceTo(pa) + b.pos.DistanceTo(pb) > a.pos.DistanceTo(pb) + b.pos.DistanceTo(pa))
            {
                var tmp = pa;
                pa = pb;
                pb = tmp;
            }
            foreach (var (pc, at) in new[] { (a, pa), (b, pb) })
            {
                pc.act = "flank";
                pc.aim = at;
                pc.t = 1.8f;
                pc.ready = false;
            }
            a.partner = b;
            b.partner = a;
        }

        void BeginRun(UnsownPiece a, UnsownPiece b, Player pl)
        {
            // they meet where the player is now, or between them if the player is far off the line
            Vec2 meet = (a.pos + b.pos) * 0.5f;
            Vec2 ab = b.pos - a.pos;
            float len = ab.Length();
            if (len > 1f)
            {
                Vec2 d = ab / len;
                float t = Mth.Clamp((pl.pos - a.pos).Dot(d), len * 0.3f, len * 0.7f);
                meet = a.pos + d * t;
            }
            float wind = 0.95f;
            float travel = 0.6f;
            foreach (var pc in new[] { a, b })
            {
                Vec2 dir = (meet - pc.pos).Normalized();
                pc.dest = meet - dir * (pc.radius - 2f);
                pc.travel = travel;
                pc.act = "charge_wind";
                pc.t = Wait(wind);
                pc.Play("charge_windup", true);
                pc.Face(dir);
                var z = Lane(pc.pos + new Vec2(0, -4), meet + new Vec2(0, -4), 26f, wind, ChargeDmg, Warn);
                z.live = travel;
                pc.lane = z;
            }
            var mz = Blast(meet, 34f, wind + travel, MeetDmg, Rgba.Hex("e0703a"));
            mz.onFire = _ =>
            {
                Shake(5f);
                map.bullets.SparkAt(meet + new Vec2(0, -10), Chaff, 20);
                g.Sfx("break", 0.6f);
            };
            g.Sfx("roar", 1.1f, -6f);
        }

        /// The halves have met: they cling and start to knit.
        void Clash(UnsownPiece a, UnsownPiece b)
        {
            foreach (var pc in new[] { a, b })
            {
                pc.act = "cling";
                pc.Play("cling", true);
            }
            joinA = a;
            joinB = b;
            joinT = 0f;
            tornDamage = 0f;
            if (!toldTear)
            {
                toldTear = true;
                map.bullets.Text((a.pos + b.pos) * 0.5f + new Vec2(0, -70), "they are knitting together: hit them!", Paper);
            }
        }

        // ---- the small ones

        void ThinkSmall(UnsownPiece pc, float dt, Player pl)
        {
            pc.walking = false;
            Vec2 to = pl.pos - pc.pos;
            switch (pc.act)
            {
                case "form":
                case "land":
                    pc.t -= dt;
                    if (pc.t <= 0f) { pc.act = "idle"; pc.t = 0.3f; }
                    break;
                case "idle":
                {
                    pc.cd -= dt;
                    // circle the player, each at its own angle
                    // while a pair is joining, the others close in on the player
                    float ring = joinA != null && joinA.act == "seek" ? 30f : 58f;
                    float ang = pc.slot * 1.57f + clock * 0.45f;
                    Vec2 spot = pl.pos + Vec2.FromAngle(ang) * ring;
                    Walk(pc, ClampToArena(spot, 16f), 78f, dt, 6f);
                    pc.spitCd -= dt;
                    if (pc.spitCd <= 0f && pc.cd > 0.4f && to.Length() < 170f)
                    {
                        pc.spitCd = g.Rnd.Range(2.6f, 3.8f);
                        pc.act = "spit_wind";
                        pc.t = Wait(0.4f);
                        pc.Play("call", true);
                        pc.Face(to);
                    }
                    else if (pc.cd <= 0f)
                    {
                        int mine = 0;
                        foreach (var s in sown) if (!s.up) mine++;
                        bool plant = pc.cycle % 2 == 1 && mine < MaxSown;
                        pc.cycle++;
                        if (plant)
                        {
                            pc.act = "plant_go";
                            pc.aim = ClampToArena(pl.pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(20f, 60f), 16f);
                            pc.t = 1.6f;
                        }
                        else if (to.Length() < 120f)
                        {
                            pc.act = "hop_wind";
                            pc.t = Wait(0.55f);
                            pc.aim = ClampToArena(pl.pos, 12f);
                            pc.zone = Blast(pc.aim, 18f, 0.55f + 0.35f, HopDmg, Warn);
                            pc.Play("hop_windup", true);
                            pc.Face(pc.aim - pc.pos);
                        }
                        else pc.cd = 0.5f;
                    }
                    break;
                }
                case "hop_wind":
                    pc.t -= dt;
                    if (pc.t <= 0f)
                    {
                        pc.act = "hop";
                        pc.from = pc.pos;
                        pc.t = 0.35f;
                        pc.Play("hop", true);
                        g.Sfx("roll", 1.5f, -8f);
                    }
                    break;
                case "hop":
                {
                    pc.t -= dt;
                    float k = 1f - Mth.Clamp(pc.t / 0.35f, 0f, 1f);
                    Move(pc, pc.from.Lerp(pc.aim, k) - pc.pos);
                    pc.z = MathF.Sin(k * Mth.Pi) * 16f;
                    if (pc.t <= 0f)
                    {
                        pc.z = 0f;
                        pc.act = "spit_wind";
                        pc.t = Wait(0.35f);
                        pc.Play("call", true);
                        map.bullets.SparkAt(pc.pos, Soil, 6);
                    }
                    break;
                }
                case "spit_wind":
                    pc.t -= dt;
                    pc.Face(to);
                    if (pc.t <= 0f)
                    {
                        // it spits a husk after it lands
                        if (husks.Count < MaxHusks)
                        {
                            Vec2 from = pc.pos + new Vec2(pc.Flip ? -6f : 6f, -14f);
                            Vec2 d = (pl.Center() - from).Normalized();
                            var hk = new UnsownHusk(this) { vel = d * 125f, dmg = Dmg(HuskDmg), life = 2.5f };
                            Spawn(hk, from);
                            husks.Add(hk);
                            g.Sfx("spit", 1.4f, -8f);
                        }
                        pc.act = "rest";
                        pc.t = Wait(0.7f);
                    }
                    break;
                case "rest":
                    pc.t -= dt;
                    if (pc.t <= 0f) { pc.act = "idle"; pc.cd = g.Rnd.Range(0.8f, 1.6f); }
                    break;
                case "plant_go":
                    pc.t -= dt;
                    if (Walk(pc, pc.aim, 90f, dt, 6f) || pc.t <= 0f)
                    {
                        pc.act = "plant";
                        pc.t = 0.55f;
                        pc.Play("plant", true);
                        pc.Face(Vec2.Right * (pc.Flip ? -1f : 1f));
                    }
                    break;
                case "plant":
                    pc.t -= dt;
                    if (pc.t <= 0f)
                    {
                        Plant(pc.pos + new Vec2(pc.Flip ? -9f : 9f, 1f));
                        pc.act = "rest";
                        pc.t = 0.5f;
                    }
                    break;
                case "call":
                    pc.t -= dt;
                    break;
                case "seek":
                    if (pc.partner != null && !pc.partner.removed)
                    {
                        Vec2 meet = (pc.pos + pc.partner.pos) * 0.5f;
                        Walk(pc, meet, 54f, dt, 1f);
                    }
                    break;
                case "cling":
                    if (pc.partner != null) pc.Face(pc.partner.pos - pc.pos);
                    break;
                case "recoil":
                    pc.t -= dt;
                    if (pc.t <= 0f) { pc.act = "idle"; pc.cd = 1.2f; }
                    break;
                case "split":
                    pc.t -= dt;
                    break;
            }
        }

        /// A seed pushed into the ground: it swells and comes up as a stand
        /// of husk spikes. The circle is marked from the moment it is sown.
        void Plant(Vec2 at)
        {
            int live = 0;
            foreach (var s in sown) if (!s.up) live++;
            if (live >= MaxSown) return;
            at = ClampToArena(at, 12f);
            var sd = new Sown { pos = at.Round(), warn = Wait(2.6f) };
            sown.Add(sd);
            var z = Blast(at, 20f, 2.6f, SpikeDmg, SpikeMark);
            z.onFire = _ =>
            {
                sd.up = true;
                sd.upT = 0f;
                map.bullets.SparkAt(sd.pos + new Vec2(0, -6), Chaff, 8);
                g.Sfx("chop", 1.3f, -6f);
            };
            g.Sfx("harvest", 1.4f, -8f);
        }

        // ---- coming back together (phase 3)

        void JoinCoordinator(float dt, Player pl)
        {
            if (joinA != null) return;
            joinCd -= dt;
            if (joinCd > 0f) return;
            // the two free small ones whose line passes closest to the player
            UnsownPiece bestA = null, bestB = null;
            float best = 1e9f;
            for (int i = 0; i < pieces.Count; i++)
                for (int j = i + 1; j < pieces.Count; j++)
                {
                    var a = pieces[i];
                    var b = pieces[j];
                    if (a.size != Small || b.size != Small || a.act != "idle" || b.act != "idle") continue;
                    float d = SegDist(pl.pos, a.pos, b.pos) + (a.pos.DistanceTo(b.pos) < 50f ? 200f : 0f);
                    if (d < best) { best = d; bestA = a; bestB = b; }
                }
            if (bestA == null) { joinCd = 0.5f; return; }
            joinA = bestA;
            joinB = bestB;
            joinT = 0f;
            foreach (var (pc, other) in new[] { (bestA, bestB), (bestB, bestA) })
            {
                pc.act = "call";
                pc.t = 0.8f;
                pc.partner = other;
                pc.Play("call", true);
                pc.Face(other.pos - pc.pos);
            }
            g.Sfx("roar", 1.8f, -10f);
            if (!toldCrush)
            {
                toldCrush = true;
                map.bullets.Text((bestA.pos + bestB.pos) * 0.5f + new Vec2(0, -40), "two of them are trying to join", Paper);
            }
        }

        static float SegDist(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 d = b - a;
            float l2 = d.LengthSq();
            float t = l2 < 0.01f ? 0f : Mth.Clamp((p - a).Dot(d) / l2, 0f, 1f);
            return p.DistanceTo(a + d * t);
        }

        /// A pair is coming back together: calling, walking, clinging. Check
        /// for anything caught between them.
        void JoinStep(float dt)
        {
            var a = joinA;
            var b = joinB;
            if (a == null || b == null || a.removed || b.removed || a.stunT > 0f || b.stunT > 0f)
            {
                EndJoin(false);
                return;
            }
            joinT += dt;
            if (a.act == "call" && b.act == "call")
            {
                if (a.t <= 0f && b.t <= 0f)
                {
                    a.act = b.act = "seek";
                }
                return;
            }
            if (a.act == "seek" || b.act == "seek")
            {
                // caught between them?
                foreach (var c in pieces)
                {
                    if (c == a || c == b || c.removed || c.stunT > 0f || c.act == "split") continue;
                    if (SegDist(c.pos, a.pos, b.pos) > c.radius + 8f) continue;
                    if (a.pos.DistanceTo(c.pos) < a.radius + c.radius + 12f && b.pos.DistanceTo(c.pos) < b.radius + c.radius + 12f)
                    {
                        Crush(c, a, b);
                        return;
                    }
                }
                if (a.pos.DistanceTo(b.pos) <= a.radius + b.radius + 8f)
                {
                    a.act = b.act = "cling";
                    a.Play("cling", true);
                    b.Play("cling", true);
                    joinT = 0f;
                    tornDamage = 0f;
                    g.Sfx("build", 1.4f, -6f);
                }
                else if (joinT > 7f) EndJoin(false);
                return;
            }
            if (a.act == "cling" && b.act == "cling")
            {
                // phase 2: hurt the pair enough while they cling and they tear apart
                if (a.size == Half && tornDamage >= maxHp * 0.016f)
                {
                    Torn(a, b);
                    return;
                }
                if (joinT >= KnitSeconds)
                {
                    var x = a;
                    var y = b;
                    joinA = joinB = null;
                    x.act = y.act = "gone";
                    map.Defer(() => Merge(x, y));
                }
            }
        }

        void Crush(UnsownPiece c, UnsownPiece a, UnsownPiece b)
        {
            c.stunT = CrushSeconds;
            c.act = "stunned";
            c.Play("stun", true);
            if (c.lane != null) { c.lane.done = true; c.lane = null; }
            if (c.zone != null) { c.zone.done = true; c.zone = null; }
            map.bullets.Text(c.pos + new Vec2(0, -c.height - 30), "CAUGHT BETWEEN", Gold);
            map.bullets.Text(c.pos + new Vec2(0, -c.height - 20), "hit it now: double damage", Paper);
            map.bullets.SparkAt(c.pos + new Vec2(0, -c.height), Chaff, 24);
            g.Sfx("break", 1.1f);
            Shake(4f);
            foreach (var pc in new[] { a, b })
            {
                Vec2 away = (pc.pos - c.pos).Normalized();
                pc.push = away * 160f;
                pc.act = "recoil";
                pc.t = 1.2f;
                pc.Play("hit", true);
                pc.partner = null;
            }
            joinA = joinB = null;
            joinCd = 5.5f;
        }

        void Torn(UnsownPiece a, UnsownPiece b)
        {
            Vec2 mid = (a.pos + b.pos) * 0.5f;
            foreach (var pc in new[] { a, b })
            {
                Vec2 away = (pc.pos - mid).Normalized();
                pc.push = away * 170f;
                pc.stunT = TornSeconds;
                pc.act = "stunned";
                pc.Play("stun", true);
                pc.partner = null;
            }
            map.bullets.Text(mid + new Vec2(0, -78), "TORN APART", Gold);
            map.bullets.Text(mid + new Vec2(0, -68), "both are stunned: double damage", Paper);
            map.bullets.SparkAt(mid + new Vec2(0, -20), Chaff, 30);
            g.Sfx("break", 0.8f);
            Shake(5f);
            joinA = joinB = null;
            chargeCd = 6f;
        }

        void EndJoin(bool quiet)
        {
            foreach (var pc in new[] { joinA, joinB })
            {
                if (pc == null || pc.removed) continue;
                pc.partner = null;
                if (pc.act == "call" || pc.act == "seek" || pc.act == "cling")
                {
                    pc.act = "idle";
                    pc.cd = 1f;
                }
            }
            joinA = joinB = null;
            joinCd = 3f;
        }

        void EndJoinQuiet() => EndJoin(true);

        // ------------------------------------------------------------ the end

        protected override void OnDying()
        {
            falls.Clear();
            sown.Clear();
            joinA = joinB = null;
            string sheet = lastSize == Great ? "unsown" : lastSize == Half ? "unsown_half" : "unsown_small";
            if (g.Art.bosses.TryGetValue(sheet, out var art))
            {
                spr = new SpriteAnim(art, "death") { flip = lastFlip };
                spr.Play("death", true);
            }
            bodyY = lastSize == Great ? 36f : lastSize == Half ? 20f : 12f;
            bodyR = lastSize == Great ? 30f : lastSize == Half ? 18f : 10f;
            textH = 40f;
        }

        public override void OnDefeated()
        {
            if (g.Art.HasProp("unsown_remains")) map.AddPropAt("remains", pos, new PropData { pid = "unsown_remains" });
        }

        // ------------------------------------------------------------ the picture

        void Animate(UnsownPiece pc)
        {
            if (pc.spr == null) return;
            string a;
            string act = pc.act;
            if (act == "sleep") a = "sleep";
            else if (act == "rise") a = pc.spr.Has("rise") ? "rise" : "idle";
            else if (pc.stunT > 0f || stunT > 0f) a = "stun";
            else if (act == "split" || act == "gone") a = pc.spr.Has("split") ? "split" : "hit";
            else if (act == "form") a = pc.spr.Has("form") ? "form" : "idle";
            else if (act == "slam_wind") a = "slam_windup";
            else if (act == "slam") a = pc.spr.name == "slam" && pc.spr.done ? "idle" : "slam";
            else if (act == "rain_wind") a = "rain_windup";
            else if (act == "rain_rec") a = pc.spr.name == "rain" && pc.spr.done ? "idle" : "rain";
            else if (act == "throw_wind") a = "throw_windup";
            else if (act == "throw") a = pc.spr.name == "throw" && pc.spr.done ? "idle" : "throw";
            else if (act == "charge_wind") a = "charge_windup";
            else if (act == "charge" || act == "flank") a = act == "charge" ? "charge" : "walk";
            else if (act == "cling" || act == "charge_done") a = "cling";
            else if (act == "hop_wind") a = "hop_windup";
            else if (act == "hop") a = "hop";
            else if (act == "plant") a = "plant";
            else if (act == "call" || act == "spit_wind") a = "call";
            else if (act == "seek") a = "walk";
            else if (act == "recoil") a = "hit";
            else if (pc.hitT > 0f) a = "hit";
            else a = pc.walking ? "walk" : "idle";
            if (!pc.spr.Has(a)) a = "idle";
            pc.spr.Play(a);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            // ---- on the ground: sown seeds, the threads between a joining pair
            r.layer = Layers.Decal;
            r.key = 2;
            if (joinA != null && joinB != null && !joinA.removed && !joinB.removed)
            {
                Vec2 a = joinA.pos, b = joinB.pos;
                float len = a.DistanceTo(b);
                int n = Math.Max(2, (int)(len / 6f));
                bool blink = (int)(clock * 8f) % 2 == 0;
                for (int i = 0; i <= n; i++)
                {
                    Vec2 m = a.Lerp(b, (float)i / n).Round();
                    if (i % 2 == ((int)(clock * 6f) % 2)) r.Rect(m.x - 1, m.y - 1, 2, 2, Chaff.WithA(blink ? 0.85f : 0.6f));
                }
            }
            r.layer = Layers.Sorted;
            foreach (var s in sown)
            {
                r.key = s.pos.y;
                if (!s.up)
                {
                    int fr = s.t < s.warn * 0.45f ? 0 : s.t < s.warn * 0.8f ? 1 : 2;
                    float jx = fr == 2 ? MathF.Round(MathF.Sin(clock * 40f) * 0.6f) : 0f;
                    r.Prop("unsown_sown", s.pos.x + jx, s.pos.y, fr);
                }
                else
                {
                    int fr = s.upT < 0.08f ? 0 : s.upT < 0.6f ? 1 : s.upT < 0.85f ? 2 : 3;
                    float a = Mth.Clamp((1.1f - s.upT) / 0.25f, 0f, 1f);
                    r.Prop("unsown_spike", s.pos.x, s.pos.y, fr, ((int)s.pos.x & 1) == 0, new Rgba(1, 1, 1, a));
                }
            }
            // ---- husks coming down
            foreach (var fl in falls)
            {
                float k = Mth.Clamp(fl.t / fl.len, 0f, 1f);
                float z = (1f - k) * (1f - k) * 150f;
                Vec2 p = fl.at.Round();
                r.layer = Layers.Sorted;
                r.key = p.y;
                r.Rect(p.x - 2, p.y - 1, 4, 2, new Rgba(0.1f, 0.08f, 0.1f, 0.25f + 0.35f * k));
                if (k > 0.05f) r.Prop("unsown_seed", p.x, MathF.Round(p.y - 6f - z), (int)(fl.t * 12f + fl.seed) % 4);
            }
            // ---- the knot where a pair is knitting, with how long is left
            if (joinA != null && joinB != null && joinA.act == "cling" && joinB.act == "cling")
            {
                Vec2 m = ((joinA.pos + joinB.pos) * 0.5f).Round();
                float hgt = Math.Max(joinA.height, joinB.height);
                r.layer = Layers.EntityUi;
                r.key = 0;
                r.Prop("unsown_knot", m.x, m.y - hgt - 6f, (int)(clock * 8f) % 3);
                float k = Mth.Clamp(joinT / KnitSeconds, 0f, 1f);
                int dots = 12;
                for (int i = 0; i < dots; i++)
                {
                    float ang = -Mth.Pi * 0.5f + Mth.Tau * i / dots;
                    bool on = (float)i / dots < k;
                    Vec2 d = new Vec2(MathF.Cos(ang) * 11f, MathF.Sin(ang) * 11f);
                    r.Rect(MathF.Round(m.x + d.x) - 1, MathF.Round(m.y - hgt - 6f + d.y) - 1, 2, 2, on ? Rgba.Hex("e0703a") : Chaff.WithA(0.5f));
                }
            }
            // ---- the last piece coming apart
            if (dying && spr != null)
            {
                r.layer = Layers.Sorted;
                r.key = pos.y;
                DrawShadow(f, bodyR * 1.2f);
                DrawSprite(f);
            }
        }

        // the pieces draw themselves; these are for them
        public void DrawPiece(Frame f, UnsownPiece pc)
        {
            var r = f.world;
            Vec2 p = pc.pos.Round();
            float half = pc.size == Great ? 46f : pc.size == Half ? 28f : 12f;
            float hh = MathF.Round(half * 0.34f);
            float sk = pc.z > 0f ? Mth.Clamp(1f - pc.z / 40f, 0.5f, 1f) : 1f;
            r.Add(new Quad { sheet = g.Art.Shadows, sx = 34, sy = 0, sw = 28, sh = 10, x = p.x - half * sk, y = p.y - hh * sk, w = half * 2 * sk, h = hh * 2 * sk, tint = Rgba.White });
            if (pc.spr != null)
            {
                float jx = pc.stunT > 0f || stunT > 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;
                pc.spr.Draw(r, p, jx, -MathF.Round(pc.z));
            }
            if (pc.stunT > 0f)
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                float top = pc.height * 2f + 8f;
                for (int i = 0; i < 4; i++)
                {
                    float ang = clock * 5f + i * Mth.Tau / 4f;
                    r.Ui("pip_on", MathF.Round(p.x + MathF.Cos(ang) * (half * 0.5f + 4f) - 2f), MathF.Round(p.y - top + MathF.Sin(ang) * 4f - 2f));
                }
                r.layer = Layers.Sorted;
                r.key = p.y;
            }
        }

        public void DrawHusk(Frame f, UnsownHusk h)
        {
            var r = f.world;
            Vec2 p = h.pos.Round();
            r.Rect(p.x - 2, p.y + 6, 4, 1, new Rgba(0.1f, 0.08f, 0.12f, 0.35f));
            r.Prop("unsown_seed", p.x, p.y, (int)(h.age * 14f) % 4);
        }
    }

    /// One piece of the Unsown: the great heap, a half or a small one. It
    /// takes hits for its own share of the health and is moved and drawn
    /// by the boss.
    public sealed class UnsownPiece : BossPart
    {
        readonly UnsownBoss boss;
        public readonly int size;
        public float share, splitAt;
        public string act = "idle";
        public float t, cd, stunT, hitT, z, travel, sideT, stuckT, side = 1f;
        public int cycle, slot;
        public float spitCd = 2f;
        public bool walking, ready;
        public Vec2 push, aim, dest, from;
        public UnsownPiece partner;
        public Zone zone, lane;

        public UnsownPiece(UnsownBoss boss, int size) : base(boss)
        {
            this.boss = boss;
            this.size = size;
            mult = 1f;
        }

        public bool Flip => spr != null && spr.flip;
        public override float DrawExtent => size == UnsownBoss.Great ? 140f : 80f;

        public override void Start()
        {
            base.Start();
            steps = false;                         // the boss moves it and steps its sprite
            string sheet = size == UnsownBoss.Great ? "unsown" : size == UnsownBoss.Half ? "unsown_half" : "unsown_small";
            if (g.Art.bosses.TryGetValue(sheet, out var art)) spr = new SpriteAnim(art, act == "sleep" ? "sleep" : "idle");
        }

        public void Play(string anim, bool restart = false)
        {
            if (spr != null) spr.Play(anim, restart);
        }

        public void Face(Vec2 dir)
        {
            if (spr != null && Math.Abs(dir.x) > 0.05f) spr.flip = dir.x < 0f;
        }

        public override void Step(float dt) { }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (owner == null || owner.removed || owner.dying || !owner.active) return;
            boss.PieceHit(this, amount, info);
        }

        public override void Draw(Frame f) { boss.DrawPiece(f, this); }
    }

    /// A husk thrown by a half: it flies straight, spinning, and is gone when
    /// it strikes the player or runs out.
    public sealed class UnsownHusk : Entity
    {
        readonly UnsownBoss boss;
        public Vec2 vel;
        public float dmg, life, age;

        public UnsownHusk(UnsownBoss boss)
        {
            this.boss = boss;
            steps = true;
            isEnemy = true;
        }

        public override float DrawExtent => 24f;

        public override void Step(float dt)
        {
            age += dt;
            if (age >= life || boss == null || boss.removed || boss.dying)
            {
                Remove();
                return;
            }
            pos += vel * dt;
            var pl = map.player;
            var box = boss.ArenaBox;
            if (pos.x < box.x - 20 || pos.x > box.Right + 20 || pos.y < box.y - 30 || pos.y > box.Bottom + 20)
            {
                Remove();
                return;
            }
            if (pl != null && !pl.dead && pl.invuln <= 0f && pl.Center().DistanceTo(pos) < 8f)
            {
                pl.TakeDamage(dmg, new HitInfo { hasDir = true, dir = vel.Normalized() });
                map.bullets.SparkAt(pos, Rgba.Hex("e6dec8"), 6);
                Remove();
            }
        }

        public override void Draw(Frame f) { boss.DrawHusk(f, this); }
    }
}
