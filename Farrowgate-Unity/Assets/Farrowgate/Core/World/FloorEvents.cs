// Risk and reward on a floor: optional things a player can choose to take on.
//
//   Blood Altar      give a third of your health; it gives back a find of high rank
//   Greed Chest      opening it calls two waves; survive them and it pays out twice
//   Elite Challenge  pull the banner and a champion answers; beat it for a sure good drop
//   Time Trial       ring the bell and a ring of enemies comes; clear them before it stops
//
// Only one fight-event runs at a time. Everything here belongs to the floor
// and is gone when the floor is left.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class FloorEvents
    {
        sealed class Ev
        {
            public string kind, state = "ready";      // ready, running, done, failed
            public Prop prop;
            public Vec2 pos;
            public int wave;
            public float t, limit;
            public readonly List<Enemy> foes = new List<Enemy>();
            public Enemy champion;
            public ShrineDef shrine;                  // a class shrine or trial
        }

        readonly Floor floor;
        readonly List<Ev> list = new List<Ev>();
        Game g => floor.g;

        public FloorEvents(Floor floor) { this.floor = floor; }

        public static bool IsEvent(string kind) => kind == "altar" || kind == "greed_chest" || kind == "elite_banner" || kind == "trial_bell" || kind == "shrine";

        public static Rgba Color(string kind)
        {
            switch (kind)
            {
                case "altar": return Rgba.Hex("c0282f");
                case "greed_chest": return Rgba.Hex("f7d16d");
                case "shrine": return Rgba.Hex("6fa8f0");
                case "elite_banner": return Rgba.Hex("b072e0");
                default: return Rgba.Hex("9fd6e8");
            }
        }

        public static string Title(string kind)
        {
            switch (kind)
            {
                case "altar": return "Blood Altar";
                case "greed_chest": return "Greed Chest";
                case "shrine": return "Shrine";
                case "elite_banner": return "Elite Challenge";
                default: return "Time Trial";
            }
        }

        public int Count => list.Count;
        public int CountOf(string kind) => list.FindAll(e => e.kind == kind).Count;
        public string StateOf(string kind) { var e = list.Find(x => x.kind == kind); return e != null ? e.state : ""; }
        public bool AnyRunning => list.Exists(e => e.state == "running");
        /// The state of the event that owns this prop.
        public string StateOf(Prop p) { var e = list.Find(x => x.prop == p); return e != null ? e.state : ""; }

        public Prop Place(string kind, Vec2 at)
        {
            var p = floor.AddPropAt(kind, at);
            list.Add(new Ev { kind = kind, prop = p, pos = at });
            return p;
        }

        /// A class shrine (an attunement, or a trial) for an awakened player.
        public Prop PlaceShrine(ShrineDef sh, Vec2 at)
        {
            var p = floor.AddPropAt("shrine", at, new PropData { skin = sh.id });
            list.Add(new Ev { kind = "shrine", prop = p, pos = at, shrine = sh });
            return p;
        }

        public string ShrineName(Prop p) { var e = Of(p); return e != null && e.shrine != null ? e.shrine.name + ": " + e.shrine.desc : "Shrine"; }

        Ev Of(Prop p) => list.Find(e => e.prop == p);

        public bool CanStart(Prop p)
        {
            var e = Of(p);
            return e != null && e.state == "ready" && floor.arenaState != "fight" && (e.kind == "altar" || !AnyRunning);
        }

        // ------------------------------------------------------------ starting

        public void Start(Prop p, Player pl)
        {
            var e = Of(p);
            if (e == null || !CanStart(p)) return;
            switch (e.kind)
            {
                case "shrine":
                    if (e.shrine.trial != "")
                    {
                        e.state = "running";
                        e.wave = 1;
                        SpawnWave(e, 6 + floor.run.floor / 3, 0.3f, 96f);
                        g.Sfx("gate", 0.5f);
                        g.Toast(e.shrine.name + ": the trial begins. Hold out against two waves.");
                    }
                    else
                    {
                        bool ok = g.Powers.Attune(e.shrine, out var text);
                        g.Toast(text);
                        if (ok)
                        {
                            e.state = "done";
                            p.MarkUsed();
                            floor.bullets.SparkAt(e.pos + new Vec2(0, -12), Color("shrine"), 30);
                            g.Sfx("levelup", 0.7f);
                        }
                    }
                    break;
                case "altar": Altar(e, pl); break;
                case "greed_chest":
                    e.state = "running";
                    e.wave = 1;
                    SpawnWave(e, 4 + floor.run.floor / 3, 0.15f, 92f);
                    g.Sfx("gate", 0.7f);
                    g.Toast("The chest snaps open and something answers. Hold out: two waves.");
                    break;
                case "elite_banner":
                    e.state = "running";
                    e.champion = floor.SpawnEnemy(Pick("melee"), e.pos + new Vec2(0, -40), true, false, true);
                    e.champion.MakeChampion();
                    for (int i = 0; i < 2; i++) e.foes.Add(floor.SpawnEnemy(Pick("ranged"), e.pos + Vec2.FromAngle(i * Mth.Pi) * 60f, false, false, true));
                    p.MarkUsed();
                    g.Sfx("levelup", 0.6f, -4f);
                    g.Toast("The banner comes down. Its champion comes for you.");
                    break;
                case "trial_bell":
                    e.state = "running";
                    e.limit = 28f + floor.run.floor * 0.8f;
                    e.t = e.limit;
                    SpawnWave(e, 7 + floor.run.floor / 2, 0.08f, 120f);
                    g.Sfx("gate", 1.6f);
                    g.Toast("The bell rings. Clear them before it stops: " + Mth.RoundToInt(e.limit) + " seconds.");
                    break;
            }
        }

        string Pick(string list)
        {
            var b = floor.biome;
            var l = list == "melee" ? b.melee : b.ranged;
            string id = BiomeDef.Pick(l, floor.run.floor, g.Rnd);
            return id != "" ? id : list == "melee" ? "husk_shambler" : "husk_spitter";
        }

        void SpawnWave(Ev e, int n, float eliteChance, float radius)
        {
            for (int i = 0; i < n; i++)
            {
                Vec2 at = e.pos + Vec2.FromAngle(Mth.Tau * i / n + g.Rnd.Range(-0.2f, 0.2f)) * radius * g.Rnd.Range(0.8f, 1.1f);
                // never inside a wall: fall back towards the middle until the spot is clear
                for (int k = 0; k < 4 && floor.physics.Blocked(at, 7f, Collider.Solid); k++) at = at.Lerp(e.pos, 0.3f);
                bool elite = g.Rnd.Chance(eliteChance + floor.Diff.eliteChance);
                e.foes.Add(floor.SpawnEnemy(Pick(i % 3 == 2 ? "ranged" : "melee"), at, elite, false, true));
            }
        }

        void Altar(Ev e, Player pl)
        {
            var P = g.P;
            float cost = P.MaxHp() * 0.33f;
            if (P.hp <= cost + 1f)
            {
                g.Toast("The altar wants more blood than you have to give.");
                return;
            }
            P.hp -= cost;
            floor.bullets.SparkAt(e.pos + new Vec2(0, -8), Rgba.Hex("c0282f"), 24);
            floor.bullets.Text(pl.pos + new Vec2(0, -44), "-" + Mth.RoundToInt(cost), Rgba.Hex("c0282f"));
            g.Sfx("hit", 0.6f);
            int fn = floor.run.floor;
            var least = Ranks.Clamp((int)Rank.C + (fn - 1) / 6);
            var gear = g.Drops.Random(fn, DropSource.Treasure, 0.8f, "", least);
            if (gear != null) g.Drops.Spawn(floor, gear, e.pos + new Vec2(0, 12));
            if (g.Rnd.Chance(0.3f))
            {
                var more = g.Drops.Random(fn, DropSource.Treasure, 0.4f);
                if (more != null) g.Drops.Spawn(floor, more, e.pos + new Vec2(10, 14));
            }
            e.state = "done";
            e.prop.MarkUsed();
            g.Toast("The altar drinks. Something rises out of the stone.");
            g.RequestSave();
        }

        // ------------------------------------------------------------ running

        static bool AllDown(List<Enemy> foes)
        {
            foreach (var f in foes)
                if (!f.removed) return false;
            return true;
        }

        public void Step(float dt)
        {
            foreach (var e in list)
            {
                if (e.state != "running") continue;
                switch (e.kind)
                {
                    case "greed_chest":
                        if (!AllDown(e.foes)) break;
                        e.foes.Clear();
                        if (e.wave == 1)
                        {
                            e.wave = 2;
                            SpawnWave(e, 5 + floor.run.floor / 2, 0.3f, 96f);
                            g.Toast("The second wave. This one has teeth.");
                        }
                        else Payout(e, 2, 0.5f, "The chest is yours. It was worth it.");
                        break;
                    case "shrine":
                        if (!AllDown(e.foes)) break;
                        e.foes.Clear();
                        if (e.wave == 1)
                        {
                            e.wave = 2;
                            SpawnWave(e, 7 + floor.run.floor / 2, 0.45f, 100f);
                            g.Toast("The second wave comes through the shrine.");
                        }
                        else
                        {
                            g.Powers.CompleteQuest(e.shrine.trial);
                            Payout(e, 1, 0.6f, e.shrine.name + ": the trial is passed.");
                        }
                        break;
                    case "elite_banner":
                        if (e.champion == null || !e.champion.removed) break;
                        Payout(e, 1, 0.9f, "The champion falls. Its banner's prize is yours.", Ranks.Clamp((int)Rank.B + (floor.run.floor - 1) / 7));
                        if (g.Rnd.Chance(g.Data.boons.bannerChance)) Boons.GrantRandom(g, g.Rnd);
                        break;
                    case "trial_bell":
                        e.t -= dt;
                        if (AllDown(e.foes))
                        {
                            Payout(e, 1, 0.6f + Math.Max(0f, e.t / e.limit), "Cleared with " + Mth.RoundToInt(Math.Max(0f, e.t)) + " seconds to spare.");
                            g.Powers.OnTimeTrialCleared(Math.Max(0f, e.t / e.limit));
                        }
                        else if (e.t <= 0f)
                        {
                            e.state = "failed";
                            e.prop.MarkUsed();
                            g.Sfx("jam");
                            g.Toast("The bell falls silent. Too slow this time.");
                        }
                        break;
                }
            }
        }

        void Payout(Ev e, int pieces, float luck, string text, Rank least = Rank.F)
        {
            e.state = "done";
            e.prop.MarkUsed();
            int fn = floor.run.floor;
            for (int i = 0; i < pieces; i++)
            {
                var gear = g.Drops.Random(fn, DropSource.Treasure, luck, "", i == 0 ? least : Rank.F);
                if (gear != null) g.Drops.Spawn(floor, gear, e.pos + new Vec2(-10 + 20 * i, 14));
            }
            floor.SpawnPickup("tallies", Mth.RoundToInt((60 + 20 * fn) * floor.Diff.money), e.pos + new Vec2(0, 18));
            if (g.P != null) g.P.AddXp(Mth.RoundToInt((30 + 12 * fn) * floor.Diff.xp));
            floor.bullets.SparkAt(e.pos + new Vec2(0, -6), Color(e.kind), 30);
            g.Sfx("levelup", 1.1f, -3f);
            g.Toast(text);
            g.RequestSave();
        }

        // ------------------------------------------------------------ showing

        public void AddMarkers(List<Marker> m)
        {
            foreach (var e in list)
                if (e.state == "ready") m.Add(new Marker { name = e.shrine != null ? e.shrine.name : Title(e.kind), pos = e.pos, color = Color(e.kind) });
        }

        /// A line for the HUD while an event is running, or "".
        public string HudLine()
        {
            foreach (var e in list)
            {
                if (e.state != "running") continue;
                int left = 0;
                foreach (var f in e.foes) if (!f.removed) left++;
                switch (e.kind)
                {
                    case "greed_chest": return "Greed Chest: wave " + e.wave + " of 2, " + left + " left";
                    case "shrine": return e.shrine.name + ": wave " + e.wave + " of 2, " + left + " left";
                    case "elite_banner": return "Elite Challenge: defeat the champion";
                    case "trial_bell": return "Time Trial: " + Mth.RoundToInt(Math.Max(0f, e.t)) + "s, " + left + " left";
                }
            }
            return "";
        }
    }
}
