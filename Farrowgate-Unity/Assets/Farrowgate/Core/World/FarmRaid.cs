// Farm defence: now and then, at night, raiders come over the hedges.
//
// When it comes is decided ahead (WorldState.nextRaidDay) and the night it
// starts is written down at once (lastRaidDay), so loading a save can never
// bring the same raid back, and there is never more than one a day. Never in
// the first days of a new farm. The raiders fight the player only: crops and
// buildings are never harmed, so nothing that matters can be lost. Leaving
// the farm, sleeping or dying ends a raid with no reward and no penalty.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class FarmRaidDef
    {
        public int firstDay = 4, gapMin = 5, gapMax = 8, trust = 1;
        public float fromHour = 19f, toHour = 23.5f;
        public readonly List<Dictionary<string, int>> waves = new List<Dictionary<string, int>>();
        public readonly List<int> elites = new List<int>();
        public Dictionary<string, int> reward = new Dictionary<string, int>();

        public static FarmRaidDef FromJson(JObj root)
        {
            var d = new FarmRaidDef();
            var o = root?.Obj("raid");
            if (o == null) return d;
            d.firstDay = o.Int("first_day", 4);
            d.gapMin = o.Int("gap_min", 5);
            d.gapMax = Math.Max(d.gapMin, o.Int("gap_max", 8));
            d.fromHour = o.Float("from_hour", 19f);
            d.toHour = o.Float("to_hour", 23.5f);
            d.trust = o.Int("trust", 1);
            d.reward = Data.Counts(o.Obj("reward"));
            var ws = o.Arr("waves");
            if (ws != null)
                foreach (var x in ws)
                {
                    var wo = (JObj)x;
                    d.waves.Add(Data.Counts(wo.Obj("enemies")));
                    d.elites.Add(wo.Int("elites"));
                }
            return d;
        }
    }

    public sealed class FarmRaid
    {
        readonly Home home;
        Game g => home.g;
        FarmRaidDef D => g.Data.farmRaid;
        public bool active;
        public int wave;
        public readonly List<Enemy> foes = new List<Enemy>();

        public FarmRaid(Home home) { this.home = home; }

        /// Nights added between raids once Farrowgate's walls are manned.
        public const int WatchDelay = 3;

        /// Whether tonight is a raid night that has not happened yet.
        public bool Due()
        {
            var W = g.W;
            if (D.waves.Count == 0 || W.day < D.firstDay || W.lastRaidDay == W.day) return false;
            if (W.nextRaidDay == 0) W.nextRaidDay = D.firstDay + g.Rnd.RangeInt(0, 2);
            float h = g.Hour();
            return W.day >= W.nextRaidDay && h >= D.fromHour && h < D.toHour;
        }

        public void Step(float dt)
        {
            var pl = home.player;
            if (pl == null) return;
            if (!active)
            {
                if (!pl.dead && g.Panel == null && !g.Busy && Due()) Begin();
                return;
            }
            if (pl.dead) { End(false, "The raiders scatter into the dark."); return; }
            foreach (var f in foes) if (!f.removed) return;
            foes.Clear();
            if (wave < D.waves.Count) { SpawnWave(); return; }
            End(true, "The farm holds. The raiders are gone.");
        }

        public void Begin()
        {
            var W = g.W;
            active = true;
            wave = 0;
            // written down now: a reload cannot bring tonight's raid back
            W.lastRaidDay = W.day;
            // with Farrowgate's walls manned (a town project), its watch sees raiders off the road sooner
            W.nextRaidDay = W.day + g.Rnd.RangeInt(D.gapMin, D.gapMax + 1) + (Development.Done(g, "walls") ? WatchDelay : 0);
            g.Toast("Raiders at the hedges! Defend the farm.");
            g.Sfx("roar", 1.2f);
            g.RequestSave();
            SpawnWave();
        }

        void SpawnWave()
        {
            var enemies = D.waves[wave];
            int elites = D.elites[wave];
            wave++;
            var pl = home.player;
            foreach (var kv in enemies)
            {
                if (!g.Data.enemies.ContainsKey(kv.Key)) continue;
                for (int i = 0; i < kv.Value; i++)
                {
                    Vec2 at = Edge(pl.pos);
                    foes.Add(home.SpawnEnemy(kv.Key, at, elites-- > 0, false, true));
                }
            }
            if (wave > 1) g.Toast("Another wave comes over the hedges.");
        }

        /// A clear spot near the edge of the farm, away from the player.
        Vec2 Edge(Vec2 from)
        {
            for (int k = 0; k < 40; k++)
            {
                int side = g.Rnd.Int(4);
                int x = side == 0 ? 2 : side == 1 ? Home.W - 3 : g.Rnd.RangeInt(2, Home.W - 3);
                int y = side == 2 ? 2 : side == 3 ? Home.H - 3 : g.Rnd.RangeInt(2, Home.H - 3);
                Vec2 p = home.TileCenter(x, y);
                if (!home.physics.Blocked(p, 7f, Collider.Solid) && p.DistanceTo(from) > 120f) return p;
            }
            return home.TileCenter(2, 2);
        }

        /// The raid is over: held (a reward) or broken off (nothing lost, nothing gained).
        public void End(bool held, string text)
        {
            if (!active) return;
            active = false;
            foreach (var f in foes) if (!f.removed) f.Remove();
            foes.Clear();
            g.Toast(text);
            if (held)
            {
                foreach (var kv in D.reward) g.P.AddItem(kv.Key, kv.Value);
                g.AddTrust("dee", D.trust);
                g.P.raidsHeld++;
                g.Sfx("levelup", 0.9f);
            }
            g.RequestSave();
        }

        public string HudLine()
        {
            if (!active) return "";
            int left = 0;
            foreach (var f in foes) if (!f.removed) left++;
            return "Farm defence: wave " + wave + " of " + D.waves.Count + ", " + left + " left";
        }
    }
}
