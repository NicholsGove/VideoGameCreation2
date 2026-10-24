// Grafter Wyle, Who Made Two Trees One: an orchard keeper grafted onto his own
// three-legged picking ladder. Six great trees stand in his field, each made
// of two kinds on one stock, and he fights from their crowns.
//
// The idea the player learns: the trees are his, and the trees can be cut.
// While he sits in a crown the leaves take almost half of every shot, and the
// roots between the trees he has visited come up through the soil in marked
// lines. The player's melee fells a tree in five cuts. Fell the one he is
// sitting in and he comes down with it: FELLED, four seconds on his back.
// Fell the one he is leaping to and he lands on nothing. Every tree that
// goes is also a root line that will never pulse again, and one door fewer
// for his grafts to step out of.
//
// Phase 1 "Pruning":        the round he works in every tree: three knives thrown from
//                           the crown (fast marked lanes, each one taking a couple of
//                           clippings with it, thrown at where the player is running to),
//                           a sweep of the big knife that sends a swathe of clippings
//                           down the field, and a leap to another tree: a shadow crosses
//                           the field, he lands in a marked circle and the tree throws
//                           its fruit. A root runs between his last two trees and pulses.
// Phase 2 "Grafts" (60%):   he scores figures into the trunks and they step out (grafted
//                           husks, never more than three). The knives come in a fan. The
//                           roots tie his last three trees into a triangle.
// Phase 3 "On the ground"   the whole web of roots answers him at once, and he comes
//   (28%):                  down for good. After that the web pulses a third at a time
//                           and throws thorns where it breaks the surface; he fights
//                           with knife dashes along marked lanes (three, each ending in a
//                           ring of splinters, then he has to breathe), a pounce when
//                           the player keeps away, a fan of knives, and the odd graft.
//
// Anyone standing under his tree gets a bough sawn off over their head (a marked
// circle), so a tree is felled in two visits, or one by somebody willing to be hit.
// With no trees left he fights on the ground in every phase.
//
// Where the framework did not reach (all of it kept inside this file):
//   * An `Obstacle`'s health is in damage points, and "five cuts" has to mean five
//     cuts with any blade: the hit callback counts cuts and sets the health itself.
//   * An obstacle is one picture in one layer. A crown that thins out when someone
//     walks behind it is its own small entity here (`GraftCrown`); the obstacle is
//     only the trunk.
//   * Kit shots are points drawn as squares. Clippings, fruit and thorns need a
//     picture and a body the size of the picture, so they are his own (`Flier`),
//     the way the Tallyman's crows are. Trunks stop them: a trunk is cover.
//   * While he is perched his own body stands at the foot of the trunk (a little
//     wider than it, so that shots at the trunk reach him) and a `BossPart` hangs
//     where he is drawn, so that shots at what the player sees reach him too.
//   * Nothing steps a boss before the fight starts, so the picture of him at work
//     in his tree is animated from the game's clock inside Draw.
//
// Art: Tools/artgen/packs/grafter.py (sheets `grafter`, `grafter_scion`, props
// `grafter_*`). PerchH, PerchY and the eye table below come from that file.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class GrafterBoss : BossBase
    {
        const int TreeCount = 6;
        const int Chops = 5;                    // cuts to fell a tree
        const float PerchH = 46f;               // how far up a tree he sits (art: SEAT)
        const float PerchY = 30f;               // frames drawn "in the tree" sit this far above the sheet's ground point
        const float Leaves = 0.55f;             // what a hit is worth through the crown
        const int MaxHusks = 3;
        static readonly Rgba Teal = Rgba.Hex("4fc7b4");
        static readonly Rgba Tape = Rgba.Hex("e8dfc0");
        static readonly Rgba Grey = Rgba.Hex("b7a693");
        static readonly Rgba Thorn = Rgba.Hex("d9c9a0");
        static readonly HashSet<string> AirAnims = new HashSet<string>
        {
            "work", "notice", "perch", "perch_hit", "throw_wind", "throw", "cut_wind", "cut", "leap_wind", "leap", "land", "fall",
        };
        // the two kinds of each pairing: leaf colours, and the fruit it throws
        static readonly Rgba[][] LeafCol =
        {
            new[] { Rgba.Hex("5d9440"), Rgba.Hex("d992a8") }, new[] { Rgba.Hex("c0702c"), Rgba.Hex("3f7a5c") }, new[] { Rgba.Hex("a3ad3c"), Rgba.Hex("93a79a") },
        };
        static readonly Rgba[][] FruitCol =
        {
            new[] { Rgba.Hex("c8402f"), Rgba.Hex("f3d9df") }, new[] { Rgba.Hex("f0b04a"), Rgba.Hex("7a4a92") }, new[] { Rgba.Hex("e9c93a"), Rgba.Hex("dfe8dc") },
        };

        sealed class Tree
        {
            public Vec2 pos;
            public Obstacle ob;
            public GraftCrown crown;
            public int kind, chops, shade = -1;
            public bool flip, standing = true;
            public int mark;                    // the figure scored into the trunk: 0 none, 1 scored, 2 lit, 3 an empty doorway
            public float markT;
            public bool birth;                  // a husk is about to step out of it
        }

        sealed class Link
        {
            public int a, b, group;
            public float born, nextAt, eruptAt = -9f, dartsAt = -1f;
            public Zone z;
        }

        /// Something he or his trees throw: a clipping, a fruit, a thorn. These are his own
        /// rather than kit shots because a kit shot is a point drawn as a square, and these
        /// need a picture and a body the size of the picture. Trunks stop them.
        struct Flier
        {
            public Vec2 pos, vel;
            public float left, dmg, radius, age, turn, wave, phase, spin;
            public string prop;
            public int frame;
            public bool point;              // drawn pointing the way it flies (thorns)
        }
        readonly List<Flier> fliers = new List<Flier>();
        const int MaxFliers = 220;

        struct Mote { public Vec2 p0, v0; public float t0, life, grav; public string prop; public int frame, seed; }
        struct Knife { public Vec2 from, a, b; public float t0; }
        struct Stuck { public Vec2 pos; public float t0; public bool flip; }
        struct Bough { public Vec2 pos; public float t0, warn; public bool flip; }
        struct Fall { public int tree; public float t0, dir; }

        readonly Tree[] trees = new Tree[TreeCount];
        readonly List<int> visited = new List<int>();
        readonly List<Link> links = new List<Link>();
        readonly List<Enemy> husks = new List<Enemy>();
        readonly List<Mote> motes = new List<Mote>();
        readonly List<Knife> knives = new List<Knife>();
        readonly List<Stuck> stuck = new List<Stuck>();
        readonly List<Bough> boughs = new List<Bough>();
        readonly List<Fall> falls = new List<Fall>();
        readonly List<Zone> pending = new List<Zone>();         // the knife lanes of the throw being wound up
        Zone leapZone, dashZone;                                // the circle he will land in, the lane he will run
        const int MaxMotes = 150;

        BossPart nest;                          // where he is drawn while perched: shots at the crown land here
        int at = -1;                            // the tree he sits in; -1 on the ground or in the air
        int dest = -1;                          // the tree he is leaping to
        float height;                           // how far above his ground point he is
        // the fight
        int phaseEvent, throwsLeft, volleys, dashesLeft, sinceTired, hints, webTurn;
        bool dropOwed, hintOwed, toGround, fanNext, pounceLanding;
        float closeT, boughCd, graftCd, hintCd, hitT, flinchCd, webT, eyeFlare, brkHeld, restT;
        Vec2 lastPl, plVel;
        // a leap
        Vec2 leapFrom, leapTo;
        float leapT, leapLen, hFrom, hTo;
        // falling out of a tree
        Vec2 dropFrom;
        float dropT;
        // a dash
        Vec2 dashDir;
        float dashLeft;

        public GrafterBoss()
        {
            bodyY = 6f;
            bodyR = 13f;
        }

        protected override float TextHeight => (stunT > 0f && dropT <= 0f ? 52f : 94f) + height;
        bool Perched => at >= 0;
        /// On the ground (not in a tree, not in the air): the crowns thin out for him then.
        public bool OnFoot => at < 0 && state != "leap" && (active || dying);

        // ------------------------------------------------------------ the field

        /// Six grafted trees in a rough ring, the sward between the rows, and
        /// what an orchard keeper leaves lying about.
        public override void BuildArena()
        {
            var box = ArenaBox;
            Vec2 c = ArenaCenter + new Vec2(0, 6);
            Vec2[] ring = { new Vec2(-186, 12), new Vec2(-86, -62), new Vec2(92, -66), new Vec2(190, 6), new Vec2(98, 98), new Vec2(-92, 102) };
            int[] kinds = { 0, 1, 2, 1, 0, 2 };
            for (int i = 0; i < TreeCount; i++)
            {
                var t = new Tree { pos = (c + ring[i] + floor.Jitter(4f)).Round(), kind = kinds[i], flip = i >= 3 };
                trees[i] = t;
                t.shade = map.AddDecor("grafter_shade", t.pos + new Vec2(0, 1), false, true);
                int index = i;
                t.crown = map.AddNow(new GraftCrown(this, "grafter_crown_" + t.kind, t.flip) { pos = t.pos + new Vec2(0, 0.5f) });
                t.ob = map.AddNow(new Obstacle("grafter_trunk_" + t.kind)
                {
                    pos = t.pos, flip = t.flip, r = 8f, footY = -3f, hp = 1e9f, meleeOnly = true, chip = Rgba.Hex("d9bf86"),
                    onHit = (o, amount, info) => Chop(index, o),
                    onBreak = o => Fell(index),
                });
            }

            // the sward: mown strips between the rows, worn through to soil where people walked
            string[] turf = { "grafter_turf_c", "grafter_turf_a", "grafter_turf_b" };
            int n = 0;
            for (float y = box.y + 34; y < box.Bottom - 20; y += 44f)
                for (float x = box.x + 40; x < box.Right - 30; x += 74f)
                {
                    int h = Mth.CellHash((int)x, (int)y, 17);
                    n++;
                    if (h % 7 == 0) continue;
                    map.AddDecor(turf[h % 3], new Vec2(x + h % 23 - 11 + (n % 2) * 30, y + (h >> 5) % 13 - 6), (h >> 3) % 2 == 0, true);
                }
            for (int i = 0; i < TreeCount; i++)
            {
                Vec2 p = trees[i].pos;
                map.AddDecor(i % 2 == 0 ? "grafter_litter_a" : "grafter_litter_b", p + new Vec2(i % 2 == 0 ? -26 : 24, 9 + i % 3), i % 3 == 0, true);
                map.AddDecor(i % 2 == 0 ? "grafter_litter_b" : "grafter_litter_a", p + new Vec2(i % 2 == 0 ? 30 : -34, -6 - i % 4), i % 2 == 0, true);
                if (trees[i].kind != 1 || i % 2 == 1) map.AddDecor(i % 2 == 0 ? "grafter_windfall_a" : "grafter_windfall_b", p + new Vec2(i % 2 == 0 ? 22 : -24, 15), i % 3 == 1, true);
            }
            map.AddDecor("grafter_windfall_b", c + new Vec2(-30, 20), false, true);
            map.AddDecor("grafter_litter_a", c + new Vec2(34, -18), true, true);

            // where the grafting was done, along the top fence, and last season's whips in their row
            float top = box.y + 12f;
            AddFurniture("grafter_bench", new Vec2(c.x + 6, top + 8), 40f, 10f, -4f);
            map.AddDecor("grafter_spool", new Vec2(c.x - 26, top + 14), false, true);
            map.AddDecor("grafter_spool", new Vec2(c.x + 44, top + 20), true, true);
            for (float x = box.x + 22; x < box.Right - 14; x += 37f)
            {
                if (Math.Abs(x - c.x - 6) < 48f) continue;
                int h = Mth.CellHash((int)x, 3, 41);
                map.AddDecor(h % 4 == 0 ? "grafter_sapling_b" : "grafter_sapling_a", new Vec2(x + h % 5, top + 2 + (h >> 4) % 4), h % 2 == 0);
            }
            AddFurniture("grafter_crates", new Vec2(box.x + 22, box.Bottom - 18), 20f, 10f, -3f);
            AddFurniture("grafter_basket", trees[5].pos + new Vec2(-44, 20), 12f, 7f, -2f);
            AddFurniture("grafter_basket", trees[3].pos + new Vec2(46, 24), 12f, 7f, -2f);
            AddFurniture("grafter_ladder", new Vec2(box.Right - 26, box.y + 62), 16f, 6f, -2f);
            map.AddDecor("grafter_brush", new Vec2(box.Right - 30, box.Bottom - 16), false);
            map.AddDecor("grafter_brush", new Vec2(box.x + 34, box.y + 70), true);

            // he is at work in one of the far trees
            at = 1;
            height = PerchH;
            visited.Add(at);
            Teleport(trees[at].pos + new Vec2(0, 1));
            if (spr != null) spr.Play("work");
        }

        void AddFurniture(string prop, Vec2 where, float w, float h, float footY)
        {
            if (!g.Art.HasProp(prop)) return;
            map.AddNow(new Obstacle(prop) { pos = where.Round(), w = w, h = h, footY = footY, blocksShots = false, chip = Rgba.Hex("8a6c48") });
        }

        protected override void OnStart()
        {
            nest = new BossPart(this) { radius = 15f, height = 10f };
            nest.pos = pos;
            nest.hittable = false;
            map.Add(nest);
        }

        // ------------------------------------------------------------ the trees

        int Standing()
        {
            int n = 0;
            foreach (var t in trees)
                if (t != null && t.standing) n++;
            return n;
        }

        /// A blade bit into a trunk. Called from inside the hit: only numbers
        /// change here, the tree comes down through the obstacle's own break.
        bool Chop(int i, Obstacle o)
        {
            var t = trees[i];
            if (!t.standing) return false;
            t.chops++;
            o.frame = t.chops >= 3 ? 2 : 1;      // notched, then nearly through
            o.hp = t.chops >= Chops ? 0.001f : 1e9f;
            g.Sfx("chop", 0.9f + 0.08f * t.chops, -2f);
            if (active && !dying)
            {
                LeafFall(i, 4, 30f);
                if (t.chops < Chops)
                {
                    int left = Chops - t.chops;
                    map.bullets.Text(t.pos + new Vec2(0, -40), left == 1 ? "one more cut" : left + " more cuts", Tape);
                }
            }
            return true;
        }

        /// A tree is down. Runs after the step (the obstacle defers its break).
        void Fell(int i)
        {
            var t = trees[i];
            if (!t.standing) return;
            t.standing = false;
            t.mark = 0;
            t.birth = false;
            if (t.shade >= 0) map.RemoveDecor(t.shade);
            if (t.crown != null && !t.crown.removed) t.crown.Remove();
            var pl = map.player;
            float dir = pl != null && pl.pos.x > t.pos.x ? -1f : 1f;        // it goes away from whoever cut it
            map.AddNow(new Obstacle("grafter_stump_" + t.kind) { pos = t.pos, flip = t.flip, r = 7f, footY = -3f, blocksShots = false, chip = Rgba.Hex("d9bf86") });
            if (g.Data.items.ContainsKey("wood")) map.SpawnPickup("wood", 2, t.pos + new Vec2(dir * 12f, 8));
            visited.Remove(i);
            if (removed || dying || !active)
            {
                // nobody is left to watch it fall
                Landed(i, dir);
                return;
            }
            falls.Add(new Fall { tree = i, t0 = clock, dir = dir });
            g.Sfx("break", 0.6f, -2f);
            Shake(3f);
            RebuildLinks();
            if (at == i)
            {
                // the one he was sitting in
                at = -1;
                ComeDown(t.pos + new Vec2(dir * 30f, 26f));
                Stun(4f, "FELLED: he is down, hit him now!");
                g.Toast("His tree is down, and its roots with it. He has to find another.");
            }
            else map.bullets.Text(t.pos + new Vec2(0, -54), "One tree fewer for him", Tape);
        }

        /// The head of a felled tree has reached the ground.
        void Landed(int i, float dir)
        {
            var t = trees[i];
            Vec2 where = t.pos + new Vec2(dir * 62f, -4f);
            if (g.Art.HasProp("grafter_log_" + t.kind)) map.AddDecor("grafter_log_" + t.kind, where, dir < 0f, true);
            if (removed) return;
            for (int k = 0; k < 26; k++)
                Leaf(where + new Vec2(g.Rnd.Range(-34f, 34f), g.Rnd.Range(-26f, 4f)), t.kind, 46f, -30f);
            map.bullets.SparkAt(where, Rgba.Hex("b79f7a"), 14);
            g.Sfx("break", 0.8f, -4f);
            Shake(3.5f);
        }

        /// Out of a tree and onto the ground beside it.
        void ComeDown(Vec2 where)
        {
            dropFrom = pos + new Vec2(0, -height);
            where = ClampToArena(where, 30f);
            SetPresent(true);
            SetBody(false);
            Teleport(where);
            dropFrom -= pos;
            dropT = 0.45f;
            height = 0f;
            dest = -1;
            CallOff();
        }

        void SetBody(bool perched)
        {
            bodyY = perched ? 6f : 8f;
            body.r = perched ? 13f : 11f;
            Teleport(pos);
        }

        void LeafFall(int i, int n, float speed)
        {
            var t = trees[i];
            for (int k = 0; k < n; k++)
                Leaf(t.pos + new Vec2(g.Rnd.Range(-36f, 36f), -g.Rnd.Range(40f, 82f)), t.kind, speed, 0f);
        }

        // ------------------------------------------------------------ roots

        Vec2 RootEnd(int from, int to)
        {
            Vec2 a = trees[from].pos + new Vec2(0, -2), b = trees[to].pos + new Vec2(0, -2);
            return a + (b - a).Normalized() * 12f;
        }

        /// Which trees are tied together depends on the phase: his last two,
        /// his last three, or every tree left standing.
        void RebuildLinks()
        {
            var want = new List<int[]>();
            if (phase >= 3)
            {
                // every standing tree, in order round the field, and across it
                var order = new List<int>();
                for (int i = 0; i < TreeCount; i++)
                    if (trees[i].standing) order.Add(i);
                Vec2 mid = ArenaCenter;
                order.Sort((x, y) => (trees[x].pos - mid).Angle().CompareTo((trees[y].pos - mid).Angle()));
                int n = order.Count;
                if (n == 2) want.Add(new[] { order[0], order[1], 0 });
                else if (n >= 3)
                {
                    for (int k = 0; k < n; k++) want.Add(new[] { order[k], order[(k + 1) % n], k % 3 });
                    if (n == 6)
                        for (int k = 0; k < 3; k++) want.Add(new[] { order[k], order[k + 3], (k + 2) % 3 });
                    else if (n >= 4)
                        for (int k = 0; k < 2; k++) want.Add(new[] { order[k], order[k + 2], (k + 2) % 3 });
                }
            }
            else
            {
                int take = phase == 1 ? 2 : 3;
                var last = new List<int>();
                for (int k = visited.Count - 1; k >= 0 && last.Count < take; k--)
                    if (trees[visited[k]].standing) last.Add(visited[k]);
                for (int x = 0; x < last.Count; x++)
                    for (int y = x + 1; y < last.Count; y++)
                        want.Add(new[] { last[x], last[y], want.Count });
            }
            // keep the roots that are still wanted (and their clocks), pull up the rest
            for (int k = links.Count - 1; k >= 0; k--)
            {
                var l = links[k];
                bool keep = false;
                foreach (var w in want)
                    if ((w[0] == l.a && w[1] == l.b) || (w[0] == l.b && w[1] == l.a)) { keep = true; l.group = w[2]; }
                if (keep) continue;
                if (l.z != null && !l.z.fired) l.z.done = true;         // a lane that was still charging never goes off
                links.RemoveAt(k);
            }
            foreach (var w in want)
            {
                bool have = false;
                foreach (var l in links)
                    if ((w[0] == l.a && w[1] == l.b) || (w[0] == l.b && w[1] == l.a)) have = true;
                if (have) continue;
                links.Add(new Link { a = w[0], b = w[1], group = w[2], born = clock, nextAt = clock + 1.4f + 0.5f * w[2] });
                g.Sfx("gate", 1.6f, -10f);
            }
        }

        void StepRoots()
        {
            foreach (var l in links)
            {
                if (l.dartsAt < 0f || clock < l.dartsAt) continue;
                l.dartsAt = -1f;
                Thorns(RootEnd(l.a, l.b), RootEnd(l.b, l.a));
            }
            if (phase >= 3)
            {
                // the web: a third of it at a time
                if (clock < webT || links.Count == 0) return;
                webT = clock + Wait(1.9f);
                int groups = links.Count >= 3 ? 3 : links.Count;
                bool any = false;
                for (int tries = 0; tries < 3 && !any; tries++)
                {
                    foreach (var l in links)
                        if (l.group % groups == webTurn % groups) { Pulse(l, 1.0f); any = true; }
                    webTurn++;
                }
                return;
            }
            foreach (var l in links)
            {
                if (clock < l.nextAt) continue;
                l.nextAt = clock + Wait(phase == 1 ? 5.2f : 4.6f);
                Pulse(l, 1.0f);
            }
        }

        /// The sap runs along a root (a marked lane), then it comes up in thorns.
        void Pulse(Link l, float warn)
        {
            if (clock - l.born < 0.7f) return;
            if (l.z != null && !l.z.done) return;
            Vec2 a = RootEnd(l.a, l.b), b = RootEnd(l.b, l.a);
            var z = Lane(a, b, 16f, warn, 16f, Teal);
            l.z = z;
            z.onFire = _ =>
            {
                l.eruptAt = clock;
                Shake(1.5f);
                g.Sfx("break", 1.4f, -9f);
                if (phase >= 3) l.dartsAt = clock + 0.24f;      // the thorns come up first, then they are thrown
            };
        }

        /// In the last phase the roots throw what they are armed with: slow thorns, to either side.
        void Thorns(Vec2 a, Vec2 b)
        {
            Vec2 d = b - a;
            float len = d.Length();
            if (len < 40f) return;
            d /= len;
            Vec2 side = d.Orthogonal();
            for (float s = 24f; s < len - 14f; s += 36f)
            {
                Vec2 p = a + d * s;
                Dart(p + side * 9f, side, 70f, 120f);
                Dart(p - side * 9f, -side, 70f, 120f);
            }
        }

        // ------------------------------------------------------------ start, hits, phases

        public override void Activate()
        {
            base.Activate();
            if (spr != null) spr.Play("notice", true);
            if (at >= 0) LeafFall(at, 8, 26f);
            graftCd = 2f;
            boughCd = 2f;
            Go("wake", 1.0f);
        }

        protected override float DamageMult(HitInfo info)
        {
            if (!Perched) return 1f;
            if (!info.dot && hintCd <= 0f && hints < 4) hintOwed = true;
            return Leaves;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (hp <= 0f || !active || dying) return;
            float before = hp;
            base.TakeDamage(amount, info);
            if (hp >= before || info.dot) return;
            // only fields are touched here: the world is changed from Tick
            if (flinchCd <= 0f)
            {
                hitT = 0.12f;
                flinchCd = 0.7f;
            }
        }

        protected override void OnPhase(int p) { phaseEvent = p; }

        void AnnouncePhase(int p)
        {
            if (p == 2)
            {
                g.Toast("Wyle cuts figures into the trunks, and they step out. His last three trees are tied in a triangle now.");
                Say("GRAFTS");
                graftCd = 0f;
                fanNext = true;
                RebuildLinks();
            }
            else if (p == 3)
            {
                g.Toast("Wyle comes down. Every tree still standing is tied into one web of roots, and the roots throw thorns now. Fell trees to thin it.");
                Say("ON THE GROUND");
                Shake(4f);
                RebuildLinks();
                // the whole web answers him once, together; after that it pulses a third at a time
                foreach (var l in links)
                {
                    l.born = Math.Min(l.born, clock - 1f);
                    Pulse(l, 1.3f);
                }
                webT = clock + 3.2f;
                graftCd = 5f;
                brk = 0f;                   // he comes down fresh: whatever the player had built up toward a break is gone
                sinceTired = 0;
                if (Perched || state == "leap") toGround = true;
            }
        }

        protected override void OnStunned()
        {
            // called from inside a hit when the break meter fills: fields only
            CallOff();
            brkHeld = brk;          // the meter stands still while he is down (it has just been emptied if it was what felled him)
            if (Perched) dropOwed = true;
            if (spr != null) spr.Play(Perched || dropT > 0f ? "fall" : "stunned", true);
        }

        /// What he was winding up does not happen. Only marks zones as done: safe from inside a hit.
        void CallOff()
        {
            foreach (var z in pending)
                if (!z.fired) z.done = true;
            pending.Clear();
            if (leapZone != null && !leapZone.fired && state != "leap") leapZone.done = true;
            if (dashZone != null && !dashZone.fired) dashZone.done = true;
            leapZone = dashZone = null;
        }

        protected override void OnStunEnd()
        {
            if (spr != null) spr.Play("getup", true);
            Go("getup", 0.45f);
        }

        protected override void OnDying()
        {
            // called from inside the killing hit: lists of my own may change, the world may not
            pending.Clear();
            knives.Clear();
            boughs.Clear();
            fliers.Clear();
            foreach (var t in trees)
            {
                t.birth = false;
                if (t.mark == 1 || t.mark == 2) t.mark = 0;
            }
            bool wasUp = height > 1f || state == "leap";
            Vec2 from = pos + new Vec2(0, -height);
            int tree = at;
            at = -1;
            dest = -1;
            map.Defer(() =>
            {
                links.Clear();
                // he dies on open ground, clear of the fence, so that what is left of him lies in the field
                Vec2 where = pos;
                if (tree >= 0) where = trees[tree].pos + new Vec2(pos.x < ArenaCenter.x ? 44f : -44f, 10f);
                else if (wasUp)
                    foreach (var t in trees)
                        if (t.standing && t.pos.DistanceTo(where) < 30f) where = t.pos + new Vec2(pos.x < ArenaCenter.x ? 40f : -40f, 10f);
                where = ClampToArena(where, 56f);
                body.enabled = false;
                Teleport(where);
                if (!wasUp) return;
                // out of the tree, or out of the air
                dropFrom = from - pos;
                dropT = 0.4f;
                height = 0f;
                if (tree >= 0) LeafFall(tree, 14, 40f);
            });
        }

        /// What is left lies the way he fell.
        public override void OnDefeated()
        {
            if (g.Art.HasProp("grafter_remains")) map.AddDecor("grafter_remains", pos, spr != null && spr.flip);
        }

        protected override void DyingTick(float dt)
        {
            dropT = Math.Max(0f, dropT - dt);
            StepFalls();
            // the grafts begin to let go: every tree sheds
            if (g.Rnd.Chance(dt * 9f))
            {
                int i = g.Rnd.Int(TreeCount);
                if (trees[i].standing) LeafFall(i, 1, 18f);
            }
            if (g.Rnd.Chance(dt * 10f)) TapeScrap(pos + new Vec2(g.Rnd.Range(-10f, 10f), -g.Rnd.Range(10f, 60f)));
        }

        /// A man in a tree is a long way up the screen, and the top of the
        /// screen belongs to his own health bar. While he is up there the view
        /// rises until his hat clears the bar (but never so far that the
        /// player leaves the bottom of it).
        public override Vec2 CameraLean(Player pl)
        {
            Vec2 d = (pos + new Vec2(0, -(height + 24f)) - pl.pos) * 0.22f;
            float len = d.Length();
            if (len > 40f) d *= 40f / len;
            if (height > 8f)
            {
                float hat = pos.y - height - 54f;
                d.y = Mth.Clamp(hat + 80f - pl.pos.y, -82f, Math.Max(0f, d.y));
            }
            return d;
        }

        // ------------------------------------------------------------ every tick

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            // a stun does not buy the next one: the break meter stands still while he is down
            if (stunT > 0f) brk = Math.Min(brk, brkHeld);
            else brkHeld = brk;
            hitT = Math.Max(0f, hitT - dt);
            flinchCd = Math.Max(0f, flinchCd - dt);
            hintCd = Math.Max(0f, hintCd - dt);
            boughCd = Math.Max(0f, boughCd - dt);
            graftCd = Math.Max(0f, graftCd - dt);
            if (phaseEvent != 0)
            {
                AnnouncePhase(phaseEvent);
                phaseEvent = 0;
            }
            if (dropOwed)
            {
                // the break meter filled while he sat in a tree: he is shaken out of it
                dropOwed = false;
                if (Perched)
                {
                    int i = at;
                    at = -1;
                    Vec2 side = new Vec2(trees[i].pos.x < ArenaCenter.x ? 44f : -44f, 10f);
                    LeafFall(i, 12, 40f);
                    ComeDown(trees[i].pos + side);
                    map.bullets.Text(pos + new Vec2(0, -70), "Shaken out of his tree", Tape);
                }
            }
            if (hintOwed)
            {
                hintOwed = false;
                if (Perched && hintCd <= 0f)
                {
                    hints++;
                    hintCd = 6.5f;
                    map.bullets.Text(pos + new Vec2(0, -26f), "The leaves take half. Cut his tree down!", Tape);
                }
            }
            if (dropT > 0f)
            {
                dropT -= dt;
                if (dropT <= 0f)
                {
                    Shake(4f);
                    g.Sfx("break", 0.75f, -3f);
                    map.bullets.SparkAt(pos, Rgba.Hex("b79f7a"), 16);
                    if (stunT > 0f && spr != null) spr.Play("stunned", true);
                }
            }
            // in the last phase he is coming apart: the tape lets go of him a turn at a time
            if (phase >= 3 && state != "leap" && g.Rnd.Chance(dt * 5f)) TapeScrap(pos + new Vec2(g.Rnd.Range(-8f, 8f), -height - g.Rnd.Range(24f, 62f)));
            eyeFlare = Mth.Lerp(eyeFlare, state.EndsWith("_wind") && stunT <= 0f ? 1f : 0f, Math.Min(1f, 9f * dt));

            // the nest follows him
            bool nesting = Perched && stunT <= 0f;
            if (nest != null && !nest.removed)
            {
                nest.hittable = nesting;
                if (nest.body != null) nest.body.enabled = nesting;
                if (nesting) nest.MoveTo(trees[at].pos + new Vec2(0, -(PerchH + 1f)));
            }

            StepRoots();
            StepFalls();
            StepMarks(dt);
            StepFliers(dt);
            husks.RemoveAll(e => e.removed);
            knives.RemoveAll(k => clock - k.t0 > 0.2f);
            stuck.RemoveAll(s => clock - s.t0 > 3f);
            boughs.RemoveAll(b => clock - b.t0 > b.warn + 2.2f);
        }

        void StepFalls()
        {
            for (int k = falls.Count - 1; k >= 0; k--)
            {
                if (clock - falls[k].t0 < 0.72f) continue;
                Landed(falls[k].tree, falls[k].dir);
                falls.RemoveAt(k);
            }
        }

        /// The figures scored into the trunks: scored, lit, and then somebody steps out.
        void StepMarks(float dt)
        {
            for (int i = 0; i < TreeCount; i++)
            {
                var t = trees[i];
                if (!t.birth) continue;
                t.markT += dt;
                if (t.markT > 0.4f && t.mark == 1) t.mark = 2;
                if (t.markT < Wait(1.0f)) continue;
                t.birth = false;
                t.mark = 3;
                if (!t.standing || husks.Count >= HuskCap) continue;
                Vec2 where = t.pos + new Vec2(0, 11);
                husks.Add(Summon("graft_husk", where));
                map.bullets.SparkAt(where + new Vec2(0, -12), Teal, 14);
                map.bullets.SparkAt(where + new Vec2(0, -8), Rgba.Hex("d9bf86"), 8);
                map.bullets.Text(t.pos + new Vec2(0, -44), "A graft steps out", Grey);
                g.Sfx("gate", 1.9f, -6f);
            }
        }

        // ------------------------------------------------------------ the fight

        void Play(string anim, bool restart = false)
        {
            if (spr != null) spr.Play(anim, restart);
        }

        protected override void Fight(float dt, Player pl)
        {
            Vec2 to = ToPlayer(pl);
            float dist = to.Length();
            if (Perched) closeT = pl.pos.DistanceTo(trees[at].pos) < 62f ? closeT + dt : Math.Max(0f, closeT - dt);
            else closeT = 0f;
            Vec2 moved = (pl.pos - lastPl) / dt;
            lastPl = pl.pos;
            plVel = moved.Length() > 150f ? Vec2.Zero : plVel.Lerp(moved, 0.25f);
            stateT -= dt;
            if (dropT > 0f) return;

            switch (state)
            {
                case "wake":
                    if (stateT <= 0f)
                    {
                        Say("WHO CUT THAT?");
                        Go("perch", 0.3f);
                    }
                    break;

                case "idle":
                    // the base's own state after a start or a stun: back to mine
                    if (Perched) Go("perch", 0.3f);
                    else Go("ground", 0.3f);
                    break;

                case "getup":
                    if (stateT <= 0f)
                    {
                        if (!Perched) SetBody(false);
                        Go(Perched ? "perch" : "ground", 0.25f);
                    }
                    break;

                // ---- in a tree
                case "perch":
                    Face(to);
                    Play(hitT > 0f ? "perch_hit" : "perch");
                    if (toGround)
                    {
                        if (stateT <= 0.2f) BeginLeapDown(pl);
                    }
                    else if (UnderHim()) BeginBough(pl);
                    else if (stateT <= 0f) NextPerched(pl);
                    break;

                case "throw_wind":
                    Face(to);
                    if (stateT <= 0f) Release();
                    break;

                case "throw":
                    if (stateT <= 0f)
                    {
                        if (UnderHim() && !toGround)
                        {
                            // somebody is at the trunk: the rest of the knives can wait
                            throwsLeft = 0;
                            BeginBough(pl);
                        }
                        else if (throwsLeft > 0) BeginThrow(pl, 1);
                        else Rest(Perched ? (phase == 1 ? 0.8f : 0.6f) : 0.8f);
                    }
                    break;

                case "bough_wind":
                    if (stateT <= 0f)
                    {
                        Play("cut", true);
                        g.Sfx("chop", 0.7f, -2f);
                        if (Perched) LeafFall(at, 5, 30f);
                        Go("cut", 0.35f);
                        restT = 0.8f;
                    }
                    break;

                case "prune_wind":
                    Face(to);
                    if (stateT <= 0f)
                    {
                        Play("cut", true);
                        g.Sfx("swing", 0.8f, 0f);
                        Prune(pl);
                        Go("cut", 0.35f);
                        restT = phase == 1 ? 0.7f : 0.5f;
                    }
                    break;

                case "graft_wind":
                    if (stateT <= 0f)
                    {
                        Play(Perched ? "cut" : "skid", true);
                        g.Sfx("chop", 1.3f, -2f);
                        Graft(pl);
                        Go("cut", 0.35f);
                        restT = 1.0f;
                    }
                    break;

                case "cut":
                    if (stateT <= 0f) Rest(restT);
                    break;

                case "leap_wind":
                    if (stateT <= 0f) TakeOff();
                    break;

                case "leap":
                    Leap(dt, pl);
                    break;

                case "land":
                    if (stateT <= 0f) Go("perch", phase == 1 ? 0.5f : 0.35f);
                    break;

                // ---- on the ground
                case "ground":
                    Ground(dt, pl, to, dist);
                    break;

                case "dash_wind":
                    if (stateT <= 0f)
                    {
                        Play("dash", true);
                        g.Sfx("swing", 0.7f, 2f);
                        Go("dash", 0.5f);
                    }
                    break;

                case "dash":
                {
                    float step = Math.Min(dashLeft, 560f * dt);
                    var hit = Slide(dashDir * step);
                    dashLeft -= step;
                    if ((int)(dashLeft / 12f) != (int)((dashLeft + step) / 12f)) TapeScrap(pos + new Vec2(-dashDir.x * 8f, -30f));
                    if (dashLeft <= 0.5f || hit != null || stateT <= 0f)
                    {
                        Play("skid", true);
                        map.bullets.SparkAt(pos + dashDir * 8f, Rgba.Hex("b79f7a"), 8);
                        g.Sfx("swing", 1.2f, -4f);
                        Go("skid", 0.36f);
                    }
                    break;
                }

                case "skid":
                    if (stateT > 0f) break;
                    Splinters();
                    if (dashesLeft > 0) BeginDash(pl, 0.5f);
                    else
                    {
                        // out of breath: the one long opening on the ground
                        Play("tired", true);
                        Go("tired", phase == 3 ? 1.7f : 2.0f);
                    }
                    break;

                case "tired":
                    if (stateT <= 0f)
                    {
                        Play("idle");
                        Go("ground", 0.3f);
                    }
                    break;

                case "crouch":
                    Face(pounceLanding ? leapTo - pos : to);
                    if (stateT <= 0f) TakeOff();
                    break;

                case "gland":
                    if (stateT <= 0f)
                    {
                        Play("idle");
                        Go("ground", phase == 3 ? 0.2f : 0.5f);
                    }
                    break;

                default:
                    Go(Perched ? "perch" : "ground", 0.3f);
                    break;
            }
        }

        void Rest(float seconds)
        {
            if (Perched)
            {
                Play("perch");
                Go("perch", seconds);
            }
            else
            {
                Play("idle");
                Go("ground", seconds);
            }
        }

        // ---- choosing

        void NextPerched(Player pl)
        {
            int standing = Standing();
            if (phase >= 2 && graftCd <= 0f && husks.Count < HuskCap)
            {
                BeginGraft();
                return;
            }
            // the round he works through in every tree: knives, a sweep of the big knife through the crown, away
            if (volleys == 1)
            {
                volleys = 2;
                BeginPrune();
                return;
            }
            if (volleys >= 2)
            {
                volleys = 0;
                if (standing >= 2)
                {
                    BeginLeap(PickTree(pl));
                    return;
                }
            }
            volleys = 1;
            if (phase >= 2 && fanNext)
            {
                fanNext = false;
                throwsLeft = 2;
                BeginThrow(pl, 3);
            }
            else
            {
                fanNext = true;
                throwsLeft = 3;
                BeginThrow(pl, 1);
            }
        }

        /// The next tree: not this one, by preference neither on top of the player nor across the whole field.
        int PickTree(Player pl)
        {
            int best = -1;
            float bestScore = -1e9f;
            for (int i = 0; i < TreeCount; i++)
            {
                if (i == at || !trees[i].standing) continue;
                float d = trees[i].pos.DistanceTo(pl.pos);
                float score = g.Rnd.Range(0f, 60f) - Math.Abs(d - 150f) * 0.35f;
                if (visited.Count >= 2 && visited[visited.Count - 2] == i) score -= 40f;      // not straight back
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// Which way to throw something slow so that it meets the player. People under fire
        /// from a tree run round the tree, so the guess follows the curve they are on
        /// instead of the straight line they are on this instant. Standing still, or turning
        /// back, beats it: that is the point.
        Vec2 Lead(Player pl, Vec2 from, float speed)
        {
            Vec2 r = pl.Center() - from;
            float dist = r.Length();
            if (dist < 1f) return facing;
            Vec2 rn = r / dist;
            float t = Math.Min(1.7f, dist / speed);
            float around = plVel.Dot(rn.Orthogonal()), outward = plVel.Dot(rn);
            float turn = Mth.Clamp(around / dist * t, -1.2f, 1.2f);
            Vec2 guess = from + r.Rotated(-turn) * Math.Max(0.4f, 1f + outward * t / dist);
            return (guess - from).Normalized();
        }

        void Throw(Flier f)
        {
            if (fliers.Count >= MaxFliers) return;
            f.dmg = Dmg(f.dmg);
            if (f.radius <= 0f) f.radius = 5f;
            fliers.Add(f);
        }

        void Clipping(int kind, int which, Vec2 from, Vec2 dir, float speed, float range, float wave, float phase_)
        {
            Throw(new Flier { prop = "grafter_clip_" + kind, frame = which, pos = from, vel = dir * speed, dmg = 7f, left = range, radius = 5.5f, wave = wave, phase = phase_, spin = which == 0 ? 7f : -6f });
        }

        void Fruit(int kind, int which, Vec2 from, Vec2 dir, float speed, float range, float turn = 0f)
        {
            Throw(new Flier { prop = "grafter_fruit_" + kind, frame = which, pos = from, vel = dir * speed, dmg = 8f, left = range, radius = 4.5f, turn = turn, spin = 3f });
        }

        void Dart(Vec2 from, Vec2 dir, float speed, float range)
        {
            Throw(new Flier { prop = "grafter_dart", pos = from, vel = dir * speed, dmg = 7f, left = range, radius = 3.5f, point = true });
        }

        /// Move what is in the air; anything that meets the player hurts once and is gone.
        void StepFliers(float dt)
        {
            var pl = map.player;
            Vec2 body = pl != null ? pl.pos + new Vec2(0, -4) : Vec2.Zero;
            for (int i = fliers.Count - 1; i >= 0; i--)
            {
                var f = fliers[i];
                if (f.turn != 0f) f.vel = f.vel.Rotated(f.turn * dt);
                Vec2 step = f.vel * dt;
                float sp = f.vel.Length();
                if (f.wave != 0f && sp > 0.01f)
                {
                    Vec2 side = f.vel.Orthogonal() / sp;
                    step += side * ((MathF.Sin(f.phase + (f.age + dt) * 6f) - MathF.Sin(f.phase + f.age * 6f)) * f.wave);
                }
                f.age += dt;
                Vec2 to = f.pos + step;
                bool gone = false;
                if (map.physics.Ray(f.pos, to, Collider.World, out var point, out var hit))
                {
                    map.bullets.SparkAt(point, f.point ? Thorn : Rgba.Hex("9fb86a"), 4);
                    gone = true;
                }
                else
                {
                    f.pos = to;
                    f.left -= sp * dt;
                    if (f.left <= 0f) gone = true;
                    else if (pl != null && !pl.dead && pl.invuln <= 0f && f.pos.DistanceSqTo(body) <= (f.radius + 4.5f) * (f.radius + 4.5f))
                    {
                        pl.TakeDamage(f.dmg, new HitInfo { hasDir = true, dir = sp > 0.01f ? f.vel / sp : Vec2.Down });
                        map.bullets.SparkAt(f.pos, f.point ? Thorn : Rgba.Hex("9fb86a"), 6);
                        gone = true;
                    }
                }
                if (gone) fliers.RemoveAt(i);
                else fliers[i] = f;
            }
        }

        // ---- knives

        float RayToBox(Vec2 o, Vec2 d)
        {
            var b = ArenaBox;
            float t = 1e9f;
            if (d.x > 0.001f) t = Math.Min(t, (b.Right - o.x) / d.x);
            else if (d.x < -0.001f) t = Math.Min(t, (b.x - o.x) / d.x);
            if (d.y > 0.001f) t = Math.Min(t, (b.Bottom - o.y) / d.y);
            else if (d.y < -0.001f) t = Math.Min(t, (b.y - o.y) / d.y);
            return Math.Max(0f, t);
        }

        /// Wind up a throw: one knife, or a fan of them. Each is a thin marked lane.
        void BeginThrow(Player pl, int fan)
        {
            throwsLeft--;
            Play(Perched ? "throw_wind" : "gthrow_wind", true);
            float warn = phase == 1 ? 0.56f : 0.5f;
            Vec2 origin = pos + new Vec2(0, -4);
            Vec2 aim = pl.pos + new Vec2(0, -2) + plVel * 0.18f - origin;
            if (aim.LengthSq() < 1f) aim = Vec2.Down;
            aim = aim.Normalized();
            Face(aim);
            pending.Clear();
            float spread = Mth.DegToRad(fan >= 5 ? 15f : 19f);
            for (int k = 0; k < fan; k++)
            {
                Vec2 d = aim.Rotated((k - (fan - 1) * 0.5f) * spread);
                Vec2 a = origin + d * 18f;
                float len = Math.Min(300f, RayToBox(a, d) - 4f);
                if (len < 30f) continue;
                pending.Add(Lane(a, a + d * len, 9f, warn, 14f));
            }
            g.Sfx("swing", 0.6f, -6f);
            Go("throw_wind", Wait(warn));
        }

        void Release()
        {
            Play(Perched ? "throw" : "gthrow", true);
            Vec2 hand = pos + new Vec2(spr != null && spr.flip ? -12f : 12f, -(height + 36f));
            foreach (var z in pending)
            {
                if (z.done && !z.fired) continue;
                if (knives.Count < 12) knives.Add(new Knife { from = hand, a = z.pos, b = z.to, t0 = clock });
                if (stuck.Count >= 12) stuck.RemoveAt(0);
                stuck.Add(new Stuck { pos = z.to, t0 = clock + 0.16f, flip = z.to.x < z.pos.x });
            }
            if (Perched && pending.Count > 0 && map.player != null)
            {
                // a knife thrown out of a crown takes some of the crown with it: two clippings,
                // slower than the knife, thrown at where the player is running to
                var t = trees[at];
                Vec2 from = t.pos + new Vec2(0, -8);
                Vec2 lead = Lead(map.player, from, 90f);
                for (int k = -1; k <= 1; k += 2)
                    Clipping(t.kind, k < 0 ? 0 : 1, from + lead * 24f, lead.Rotated(k * 0.07f), 88f, 240f, 4f, k * 1.6f);
                LeafFall(at, 4, 30f);
            }
            pending.Clear();
            g.Sfx("swing", 1.5f, -2f);
            Go("throw", 0.24f);
        }

        // ---- the bough

        bool UnderHim() => Perched && closeT > 0.4f && boughCd <= 0f;

        /// Somebody is standing under his tree: he saws a bough off over their head.
        void BeginBough(Player pl)
        {
            closeT = 0f;
            boughCd = 3.2f;
            Play("cut_wind", true);
            float warn = 0.75f;
            Vec2 where = pl.pos + new Vec2(0, -2) + plVel * 0.15f;
            var z = Blast(where, 26f, warn, 18f);
            z.onFire = zz =>
            {
                Shake(2.5f);
                g.Sfx("break", 1.2f, -5f);
                if (at >= 0) for (int k = 0; k < 8; k++) Leaf(zz.pos + new Vec2(g.Rnd.Range(-18f, 18f), -g.Rnd.Range(4f, 20f)), trees[at].kind, 40f, -24f);
            };
            if (boughs.Count < 6) boughs.Add(new Bough { pos = where, t0 = clock, warn = Wait(warn), flip = g.Rnd.Chance(0.5f) });
            map.bullets.Text(pos + new Vec2(0, -TextHeight), "MIND YOUR HEAD", accent);
            g.Sfx("chop", 0.6f, -4f);
            Go("bough_wind", Wait(warn) - 0.2f);
        }

        // ---- pruning

        /// The big knife goes back over his shoulder: he is about to take a swathe out of the crown.
        void BeginPrune()
        {
            Play("cut_wind", true);
            if (Perched) LeafFall(at, 6, 20f);
            g.Sfx("swing", 0.5f, -5f);
            Go("prune_wind", Wait(0.6f));
        }

        /// What he cuts comes down the field at the player: slow, turning clippings of both kinds.
        void Prune(Player pl)
        {
            if (!Perched) return;
            var t = trees[at];
            Vec2 from = t.pos + new Vec2(0, -8);
            Vec2 aim = Lead(pl, from, 85f);
            int n = phase == 1 ? 5 : 6;
            for (int k = 0; k < n; k++)
            {
                Vec2 d = aim.Rotated((k - (n - 1) * 0.5f) * 0.16f);
                Clipping(t.kind, k % 2, from + d * 24f, d, k % 2 == 0 ? 90f : 78f, 260f, 6f, k * 1.3f);
            }
            LeafFall(at, 10, 46f);
        }

        // ---- grafts

        int HuskCap => phase >= 3 ? 2 : MaxHusks;

        void BeginGraft()
        {
            graftCd = phase >= 3 ? 9f : 11f;
            Play(Perched ? "cut_wind" : "crouch", true);
            Say("COME OUT");
            g.Sfx("roar", 1.6f, -8f);
            Go("graft_wind", 0.6f);
        }

        /// Score a figure into one or two trunks. They step out a second later.
        void Graft(Player pl)
        {
            int room = HuskCap - husks.Count;
            int n = Math.Min(room, husks.Count == 0 ? 2 : 1);
            // the trunks furthest from the player first, so nothing steps out on top of anyone
            var order = new List<int>();
            for (int i = 0; i < TreeCount; i++)
                if (trees[i].standing && !trees[i].birth) order.Add(i);
            order.Sort((x, y) => trees[y].pos.DistanceTo(pl.pos).CompareTo(trees[x].pos.DistanceTo(pl.pos)));
            for (int k = 0; k < order.Count && n > 0; k++)
            {
                var t = trees[order[k]];
                if (order.Count > 2 && k == 0) continue;            // not the very furthest: they should arrive
                t.birth = true;
                t.mark = 1;
                t.markT = 0f;
                n--;
            }
        }

        // ---- leaping

        void BeginLeap(int tree)
        {
            if (tree < 0)
            {
                Rest(0.6f);
                return;
            }
            dest = tree;
            leapTo = trees[tree].pos + new Vec2(0, 1);
            hTo = PerchH;
            pounceLanding = false;
            LeapWindup(0.45f, 44f, 20f);
        }

        /// Phase 3: down out of the tree for good, onto open ground near the player.
        void BeginLeapDown(Player pl)
        {
            toGround = false;
            dest = -1;
            leapTo = LandingNear(pl.pos + plVel * 0.4f);
            hTo = 0f;
            pounceLanding = true;
            LeapWindup(0.5f, 46f, 26f);
        }

        /// On the ground, at someone who keeps away.
        void BeginPounce(Player pl)
        {
            dest = -1;
            leapTo = LandingNear(pl.pos + plVel * 0.5f);
            hTo = 0f;
            pounceLanding = true;
            LeapWindup(0.55f, 40f, 24f);
        }

        /// A point to come down on: where asked, but clear of the fence and of every trunk.
        Vec2 LandingNear(Vec2 want)
        {
            want = ClampToArena(want, 34f);
            foreach (var t in trees)
            {
                Vec2 d = want - t.pos;
                if (d.Length() < 30f) want = t.pos + (d.LengthSq() < 1f ? Vec2.Down : d.Normalized()) * 30f;
            }
            return ClampToArena(want, 34f);
        }

        void LeapWindup(float wind, float radius, float damage)
        {
            leapFrom = pos;
            hFrom = Math.Max(height, 16f);
            if (hTo <= 0f) hTo = 14f;
            float d = leapFrom.DistanceTo(leapTo);
            float fly = Mth.Clamp(d / 250f, 0.75f, 1.1f);
            leapLen = Wait(fly);
            Face(leapTo - pos);
            Play(Perched ? "leap_wind" : "crouch", true);
            // the circle is marked from the moment he gathers himself
            var z = Blast(leapTo + new Vec2(0, -2), radius, wind + fly, damage);
            z.knock = 1f;
            leapZone = z;
            g.Sfx("roar", 1.5f, -9f);
            Go(Perched ? "leap_wind" : "crouch", Wait(wind));
        }

        void TakeOff()
        {
            if (Perched) LeafFall(at, 8, 36f);
            at = -1;
            leapT = 0f;
            SetPresent(false);
            Play("leap", true);
            g.Sfx("swing", 0.55f, -2f);
            Go("leap", 9f);
        }

        void Leap(float dt, Player pl)
        {
            leapT += dt;
            float u = Mth.Clamp(leapT / leapLen, 0f, 1f);
            float e = u * u * (3f - 2f * u);
            Teleport(leapFrom.Lerp(leapTo, e));
            Face(leapTo - leapFrom);
            float arc = 34f + leapFrom.DistanceTo(leapTo) * 0.12f;
            height = Mth.Lerp(hFrom, hTo, e) + MathF.Sin(u * Mth.Pi) * arc;
            if (u < 1f) return;
            SetPresent(true);
            Shake(3.5f);
            if (dest >= 0 && trees[dest].standing)
            {
                // into the crown
                height = PerchH;
                at = dest;
                dest = -1;
                SetBody(true);
                visited.Remove(at);
                visited.Add(at);
                RebuildLinks();
                Play("land", true);
                LeafFall(at, 14, 44f);
                Windfall(pl);
                g.Sfx("break", 1.1f, -5f);
                Go("land", 0.5f);
                return;
            }
            SetBody(false);
            height = 0f;
            map.bullets.SparkAt(pos, Rgba.Hex("b79f7a"), 16);
            g.Sfx("break", 0.8f, -3f);
            if (dest >= 0)
            {
                // the tree he jumped for was cut down under him
                dest = -1;
                Teleport(LandingNear(pos + new Vec2(pl.pos.x < pos.x ? -30f : 30f, 28f)));
                Stun(2.5f, "NOTHING TO LAND ON: hit him now!");
                return;
            }
            Play("gland", true);
            if (phase >= 3)
            {
                // he lands knife first, and the ground goes out from under it
                dashDir = facing;
                dashesLeft = 0;
                Splinters();
            }
            Go("gland", phase == 3 ? 0.4f : 0.55f);
        }

        /// The tree he lands in throws its fruit: a ring of each kind, and a few straight at the player.
        void Windfall(Player pl)
        {
            var t = trees[at];
            Vec2 from = t.pos + new Vec2(0, -6);
            int n = phase == 1 ? 8 : 9;
            float off = g.Rnd.Float() * Mth.Tau;
            for (int k = 0; k < n; k++)
            {
                Fruit(t.kind, 0, from + Vec2.FromAngle(off + Mth.Tau * k / n) * 20f, Vec2.FromAngle(off + Mth.Tau * k / n), 62f, 180f);
                Vec2 d2 = Vec2.FromAngle(off + Mth.Tau * (k + 0.5f) / n);
                Fruit(t.kind, 1, from + d2 * 14f, d2, 44f, 150f, 0.5f);
            }
            // and a few thrown where the player is walking to
            Vec2 aim = Lead(pl, from, 96f);
            for (int k = -1; k <= 1; k++)
                Fruit(t.kind, 0, from + aim.Rotated(k * 0.15f) * 22f, aim.Rotated(k * 0.15f), 96f - 8f * Math.Abs(k), 280f);
        }

        // ---- the ground

        void Ground(float dt, Player pl, Vec2 to, float dist)
        {
            // close the distance a little, the way a thing on a ladder walks
            bool walking = dist > 105f;
            if (walking) MoveToward(pl.pos, def.speed * (phase == 3 ? 0.75f : 0.62f), dt, 100f);
            Face(to);
            Play(hitT > 0f ? "hit" : walking ? "walk" : "idle");
            if (stateT > 0f) return;

            // a tree to go back to, while he still lives in them
            if (phase < 3 && Standing() > 0)
            {
                int tree = PickTree(pl);
                if (tree >= 0)
                {
                    volleys = 0;
                    BeginLeap(tree);
                    return;
                }
            }
            // the trunks go on opening while there are trunks
            if (phase >= 2 && graftCd <= 0f && husks.Count < HuskCap && Standing() > 0)
            {
                BeginGraft();
                return;
            }
            // no trees, or the last phase: knives, dashes, the pounce
            sinceTired++;
            if (dist > 180f && !pounceLanding)
            {
                BeginPounce(pl);
                return;
            }
            pounceLanding = false;
            if (sinceTired % 2 == 0)
            {
                throwsLeft = 1;
                BeginThrow(pl, phase == 3 ? 5 : 3);
                return;
            }
            dashesLeft = phase == 3 ? 3 : phase == 2 ? 2 : 1;
            BeginDash(pl, 0.72f);
        }

        /// He stops a dash by whipping the knife round through the ground (the skid is the
        /// warning): earth and splinters go out all round him, more of them when it is the last of a run.
        void Splinters()
        {
            int n = dashesLeft > 0 ? 10 : 14;
            Vec2 from = pos + new Vec2(0, -4);
            float off = dashDir.Angle() + (dashesLeft % 2) * Mth.Pi / n;
            for (int k = 0; k < n; k++)
            {
                Vec2 d = Vec2.FromAngle(off + Mth.Tau * k / n);
                Dart(from + d * 15f, d, 88f + 10f * (k % 2), 130f);
            }
            map.bullets.SparkAt(from, Rgba.Hex("b79f7a"), 10);
            g.Sfx("break", 1.6f, -8f);
        }

        /// A knife dash: a marked lane, and he follows it himself.
        void BeginDash(Player pl, float warn)
        {
            dashesLeft--;
            Vec2 o = pos + new Vec2(0, -4);
            Vec2 aim = pl.pos + new Vec2(0, -2) + plVel * 0.2f - o;
            float dist = aim.Length();
            dashDir = dist > 1f ? aim / dist : facing;
            Face(dashDir);
            float len = Mth.Clamp(dist + 64f, 110f, 230f);
            len = Math.Min(len, RayToBox(o, dashDir) - 20f);
            if (len < 40f)
            {
                dashesLeft = 0;
                Rest(0.5f);
                return;
            }
            dashLeft = len;
            Play("dash_wind", true);
            var z = Lane(o + dashDir * 10f, o + dashDir * (len + 16f), 20f, warn, def.damage);
            z.knock = 1f;
            dashZone = z;
            g.Sfx("roar", 1.7f, -8f);
            Go("dash_wind", Wait(warn));
        }

        // ------------------------------------------------------------ leaves, tape

        void Add(Mote m)
        {
            m.t0 = clock;
            m.seed = g.Rnd.Int(1000);
            if (motes.Count >= MaxMotes) motes.RemoveAt(0);
            motes.Add(m);
        }

        void Leaf(Vec2 where, int kind, float speed, float lift)
        {
            Add(new Mote
            {
                prop = "grafter_leaf_" + kind, frame = g.Rnd.Int(4), p0 = where,
                v0 = new Vec2(g.Rnd.Range(-speed, speed), lift + g.Rnd.Range(-speed * 0.3f, speed * 0.2f)), grav = 44f, life = g.Rnd.Range(0.9f, 1.6f),
            });
        }

        void TapeScrap(Vec2 where)
        {
            Add(new Mote { prop = "grafter_tape", frame = g.Rnd.Int(3), p0 = where, v0 = new Vec2(g.Rnd.Range(-30f, 30f), g.Rnd.Range(-34f, -6f)), grav = 40f, life = g.Rnd.Range(0.6f, 1.1f) });
        }

        // ------------------------------------------------------------ drawing

        // Where the eye is, from the ground point, in every frame of the sheet (facing right).
        static readonly Dictionary<string, int[]> Eyes = new Dictionary<string, int[]>
        {
            { "work", new[] { 14, -63, 14, -63, 14, -63, 14, -63 } },
            { "notice", new[] { 14, -64, 9, -67, 6, -69 } },
            { "perch", new[] { 7, -67, 7, -66, 7, -68, 7, -68 } },
            { "perch_hit", new[] { 0, -67 } },
            { "throw_wind", new[] { 2, -67, 0, -67 } },
            { "throw", new[] { 10, -67, 15, -65, 11, -67 } },
            { "cut_wind", new[] { 5, -69, 3, -71 } },
            { "cut", new[] { 10, -67, 15, -62, 13, -64 } },
            { "leap_wind", new[] { 10, -62, 12, -57 } },
            { "leap", new[] { 16, -69, 16, -69 } },
            { "land", new[] { 13, -55, 10, -61, 8, -66 } },
            { "fall", new[] { -6, -69, -12, -64 } },
            { "idle", new[] { 8, -69, 8, -69, 8, -67, 8, -68 } },
            { "walk", new[] { 11, -68, 12, -69, 12, -67, 11, -68, 12, -69, 12, -67 } },
            { "crouch", new[] { 10, -55, 12, -49 } },
            { "gland", new[] { 14, -40, 11, -53, 8, -65 } },
            { "dash_wind", new[] { 12, -57, 12, -52 } },
            { "dash", new[] { 25, -57, 25, -56 } },
            { "skid", new[] { 2, -62, 5, -65 } },
            { "gthrow_wind", new[] { 3, -68, 1, -68 } },
            { "gthrow", new[] { 11, -68, 16, -66, 12, -68 } },
            { "tired", new[] { 16, -56, 16, -54 } },
            { "hit", new[] { 0, -69 } },
            { "getup", new[] { 12, -39, 10, -52, 8, -63 } },
        };

        /// How far the sprite is moved from the ground point: up into the tree, or along the fall out of it.
        Vec2 SpriteOffset()
        {
            bool air = spr != null && AirAnims.Contains(spr.name);
            Vec2 o = new Vec2(0, (air ? PerchY : 0f) - height);
            if (dropT > 0f)
            {
                float k = dropT / 0.45f;
                o += new Vec2(dropFrom.x * k, dropFrom.y * k * k);
            }
            return o.Round();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            float key = r.key;
            if (!active && !dying && spr != null && spr.name == "work")
            {
                // not yet woken: nothing steps him, so the picture is taken from the game's clock
                spr.t = g.Clock * 5f % 4f;
            }
            DrawRoots(r);
            DrawTrees(f);
            DrawBoughs(r);

            // himself
            r.layer = Layers.Sorted;
            r.key = key;
            Vec2 p = pos.Round();
            Vec2 o = SpriteOffset();
            if (state == "leap" || (dropT > 0f && !dying))
            {
                // the shadow that crosses the field
                float s = Mth.Clamp(1f - height / 150f, 0.45f, 1f);
                DrawShadow(f, 18f * s);
            }
            else if (!Perched) DrawShadow(f, 20f);
            if (spr != null)
            {
                float jx = stunT > 0f && dropT <= 0f ? MathF.Round(MathF.Sin(clock * 50f)) : 0f;
                if (state == "leap" && height > 24f)
                {
                    // in the air he is in front of every crown he passes
                    r.layer = Layers.Fx;
                    r.key = 0;
                }
                spr.Draw(r, pos, o.x + jx, o.y);
                r.layer = Layers.Sorted;
                r.key = key;
                if (Perched && at >= 0 && g.Art.HasProp("grafter_tuft_" + trees[at].kind))
                {
                    // leaves over his feet: he sits in the tree, not on it
                    var t = trees[at];
                    float ty = p.y - PerchH + 4f;
                    r.Prop("grafter_tuft_" + t.kind, p.x - 25f, ty, t.flip ? 1 : 0, false);
                    r.Prop("grafter_tuft_" + t.kind, p.x + 26f, ty, t.flip ? 0 : 1, true);
                }
                DrawEye(f, p + o);
            }
            if (stunT > 0f && dropT <= 0f) DrawStun(f);

            DrawFliers(r);
            DrawKnives(r);
            DrawMotes(r);
            r.layer = Layers.Sorted;
            r.key = key;
        }

        void DrawEye(Frame f, Vec2 at_)
        {
            if (spr == null || dying || !Eyes.TryGetValue(spr.name, out var t)) return;
            int i = Math.Min(spr.Frame, t.Length / 2 - 1);
            Vec2 e = new Vec2(at_.x + (spr.flip ? -t[i * 2] : t[i * 2]), at_.y + t[i * 2 + 1]);
            float hot = Math.Max(eyeFlare, phase == 3 ? 0.4f : 0f);
            if (!active) hot = 0f;
            f.Light(e, Teal, 14f + 16f * hot, 0.3f + 0.5f * hot);
            if (hot > 0.3f)
            {
                var ray = Rgba.Hex("b8fff0").WithA(0.8f * hot);
                int len = 1 + (int)(hot * 2f) + ((int)(clock * 16f) % 2);
                f.world.Rect(e.x - len, e.y, len, 1, ray);
                f.world.Rect(e.x + 1, e.y, len, 1, ray);
                f.world.Rect(e.x, e.y - len, 1, len, ray);
                f.world.Rect(e.x, e.y + 1, 1, len, ray);
            }
            if (phase == 3 && active) f.Light(pos + new Vec2(0, -height - 40f), Teal, 44f, 0.35f + 0.1f * MathF.Sin(clock * 6f));
        }

        /// The roots between his trees: a ridge of humps in the soil. The sap
        /// runs along them while a pulse charges; then the thorns come up.
        void DrawRoots(RenderList r)
        {
            if (links.Count == 0 || !g.Art.HasProp("grafter_root")) return;
            foreach (var l in links)
            {
                Vec2 a = RootEnd(l.a, l.b), b = RootEnd(l.b, l.a);
                Vec2 d = b - a;
                float len = d.Length();
                if (len < 12f) continue;
                d /= len;
                Vec2 side = d.Orthogonal();
                int n = Math.Max(1, (int)(len / 11f));
                float grown = Mth.Clamp((clock - l.born) / 0.7f, 0f, 1f);
                float charge = l.z != null && !l.z.done && !l.z.fired ? l.z.WarnProgress : -1f;
                float since = clock - l.eruptAt;
                r.layer = Layers.Decal;
                r.key = 2;
                for (int i = 0; i <= n; i++)
                {
                    float u = i / (float)n;
                    if (u > grown) break;
                    int h = Mth.CellHash(i, l.a * 7 + l.b, 3);
                    Vec2 q = (a + d * (len * u) + side * ((h >> 2) % 5 - 2)).Round();
                    bool lit = (charge >= 0f && u <= charge + 0.03f) || (since >= 0f && since < 0.5f);
                    r.Prop("grafter_root", q.x, q.y, (lit ? 2 : 0) + (h & 1), (h & 2) != 0);
                }
                if (since >= 0f && since < 0.62f && g.Art.HasProp("grafter_thorn"))
                {
                    // up along the line like a zip, and down again
                    int m = Math.Max(1, (int)(len / 15f));
                    for (int i = 0; i <= m; i++)
                    {
                        float u = i / (float)m;
                        float tt = since - u * 0.1f;
                        if (tt < 0f || tt > 0.5f) continue;
                        int h = Mth.CellHash(i, l.a * 5 + l.b, 9);
                        Vec2 q = (a + d * (len * u) + side * (h % 7 - 3)).Round();
                        r.layer = Layers.Sorted;
                        r.key = q.y + 1f;
                        r.Prop("grafter_thorn", q.x, q.y + 2f, Math.Min(4, (int)(tt * 10f)), (h & 8) != 0);
                    }
                }
            }
        }

        /// What he has done to the trees, and the trees that are on their way down.
        void DrawTrees(Frame f)
        {
            var r = f.world;
            for (int i = 0; i < TreeCount; i++)
            {
                var t = trees[i];
                if (t == null || !t.standing || t.mark == 0 || !g.Art.HasProp("grafter_cutmark")) continue;
                r.layer = Layers.Sorted;
                r.key = t.pos.y + 0.2f;
                bool blink = t.mark == 2 && (int)(clock * 12f) % 2 == 0;
                r.Prop("grafter_cutmark", t.pos.x, t.pos.y - 3f, t.mark == 3 ? 2 : t.mark == 2 && !blink ? 1 : 0);
                if (t.mark == 2) f.Light(t.pos + new Vec2(0, -16), Teal, 24f, 0.5f);
            }
            foreach (var fl in falls)
            {
                var t = trees[fl.tree];
                float u = Mth.Clamp((clock - fl.t0) / 0.72f, 0f, 1f);
                float ang = fl.dir * (u * u) * 1.5f;
                r.layer = Layers.Sorted;
                r.key = t.pos.y + 0.5f;
                for (int part = 0; part < 2; part++)
                {
                    var art = g.Art.Prop((part == 0 ? "grafter_trunk_" : "grafter_crown_") + t.kind);
                    r.Add(new Quad
                    {
                        sheet = g.Art.Props, sx = art.x + (part == 0 ? art.w * 2 : 0), sy = art.y, sw = art.w, sh = art.h,
                        x = t.pos.x, y = t.pos.y - 9f, px = t.flip ? art.w - art.ox : art.ox, py = art.oy - 9f, w = art.w, h = art.h,
                        rot = ang, flipX = t.flip, tint = Rgba.White,
                    });
                }
            }
        }

        void DrawBoughs(RenderList r)
        {
            if (boughs.Count == 0 || !g.Art.HasProp("grafter_bough")) return;
            foreach (var b in boughs)
            {
                float t = clock - b.t0;
                Vec2 q = b.pos.Round();
                if (t < b.warn)
                {
                    // on its way down: only for the last moment
                    float left = b.warn - t;
                    if (left > 0.3f) continue;
                    r.layer = Layers.Fx;
                    r.key = 0;
                    r.Prop("grafter_bough", q.x, q.y - MathF.Round(left / 0.3f * 90f), 0, b.flip);
                }
                else
                {
                    float fade = Mth.Clamp((b.warn + 2.2f - t) * 2f, 0f, 1f);
                    r.layer = Layers.Sorted;
                    r.key = q.y - 2f;
                    r.Prop("grafter_bough", q.x, q.y + 4f, 1, b.flip, new Rgba(1, 1, 1, fade));
                }
            }
        }

        /// A small shadow on the ground and the thing itself above it, sorted among everything else that stands in the field.
        void DrawFliers(RenderList r)
        {
            foreach (var fl in fliers)
            {
                Vec2 q = fl.pos.Round();
                var art = g.Art.Prop(fl.prop);
                float fade = Mth.Clamp(fl.left / 14f, 0f, 1f) * Mth.Clamp(fl.age * 8f, 0.3f, 1f);
                r.layer = Layers.Sorted;
                r.key = q.y + 2f;
                r.Sprite(g.Art.Shadows, 0, 0, 12, 5, q.x, q.y + 1, 6, 2, false, new Rgba(1, 1, 1, 0.8f * fade));
                int fr = Math.Min(fl.frame, Math.Max(0, art.frames - 1));
                float rot = fl.point ? fl.vel.Angle() : MathF.Round(fl.age * fl.spin / 0.7854f) * 0.7854f;       // clippings turn over in eighths
                r.Add(new Quad
                {
                    sheet = g.Art.Props, sx = art.x + art.w * fr, sy = art.y, sw = art.w, sh = art.h,
                    x = q.x, y = q.y + Bullets.Height, px = art.ox, py = art.oy, w = art.w, h = art.h, rot = rot, tint = new Rgba(1, 1, 1, fade),
                });
            }
        }

        void DrawKnives(RenderList r)
        {
            foreach (var k in knives)
            {
                float u = Mth.Clamp((clock - k.t0) / 0.16f, 0f, 1f);
                // out of his hand, down onto the line, and along it
                Vec2 q = u < 0.25f ? k.from.Lerp(k.a + new Vec2(0, -8), u / 0.25f) : (k.a.Lerp(k.b, (u - 0.25f) / 0.75f) + new Vec2(0, -8));
                Vec2 d = (k.b - k.a).Normalized();
                r.layer = Layers.Fx;
                r.key = 0;
                if (u >= 0.25f)
                {
                    r.Line(q - d * 46f, q - d * 8f, 1f, Tape.WithA(0.35f));
                    r.Line(q - d * 22f, q, 1f, Rgba.Hex("fbf9f2").WithA(0.8f));
                }
                r.Prop("grafter_knife", MathF.Round(q.x), MathF.Round(q.y), (int)(clock * 40f) % 4, d.x < 0f);
            }
            foreach (var s in stuck)
            {
                float t = clock - s.t0;
                if (t < 0f) continue;
                Vec2 q = s.pos.Round();
                r.layer = Layers.Sorted;
                r.key = q.y;
                r.Prop("grafter_knife_stuck", q.x, q.y, 0, s.flip, new Rgba(1, 1, 1, Mth.Clamp((3f - t) * 2f, 0f, 1f)));
            }
        }

        void DrawMotes(RenderList r)
        {
            if (motes.Count == 0) return;
            r.layer = Layers.Fx;
            r.key = 0;
            foreach (var m in motes)
            {
                float t = clock - m.t0;
                if (t < 0f || t >= m.life) continue;
                Vec2 q = m.p0 + m.v0 * t / (1f + t * 1.4f) + new Vec2(0, 0.5f * m.grav * t * t);
                q.x += MathF.Sin(t * 6f + m.seed) * 4f;
                float fade = Mth.Clamp((m.life - t) * 4f, 0f, 1f);
                int frames = Math.Max(1, g.Art.Prop(m.prop).frames);
                int fr = m.prop == "grafter_tape" ? ((int)(t * 8f) + m.seed) % frames : (m.frame & 2) + ((int)(t * 7f) + m.seed) % 2;
                r.Prop(m.prop, MathF.Round(q.x), MathF.Round(q.y), fr, m.seed % 2 == 0, new Rgba(1, 1, 1, fade));
            }
        }
    }

    /// The head of one of his trees. The trunk is the obstacle; the crown is
    /// only a picture, drawn over it, and it thins out when the player (or
    /// Wyle, once he is on the ground) is standing behind it, so that nobody
    /// is ever fought through a wall of leaves.
    public sealed class GraftCrown : Entity
    {
        readonly GrafterBoss boss;
        readonly string prop;
        readonly bool flip;
        float alpha = 1f;

        public GraftCrown(GrafterBoss boss, string prop, bool flip)
        {
            this.boss = boss;
            this.prop = prop;
            this.flip = flip;
            steps = true;
        }

        public override float DrawExtent => 110f;

        bool Behind(Vec2 p) => Math.Abs(p.x - pos.x) < 46f && p.y < pos.y - 4f && p.y > pos.y - 82f;

        public override void Step(float dt)
        {
            var pl = map.player;
            bool hide = pl != null && !pl.dead && Behind(pl.pos);
            if (!hide && boss != null && !boss.removed && boss.OnFoot && Behind(boss.pos)) hide = true;
            alpha = Mth.Lerp(alpha, hide ? 0.38f : 1f, Math.Min(1f, 10f * dt));
        }

        public override void Draw(Frame f)
        {
            if (!g.Art.HasProp(prop)) return;
            f.world.Prop(prop, MathF.Round(pos.x), MathF.Round(pos.y - 0.5f), 0, flip, new Rgba(1, 1, 1, alpha));
        }
    }
}
