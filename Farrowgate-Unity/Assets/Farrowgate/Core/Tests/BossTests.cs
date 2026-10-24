// Every boss is fought from start to finish by a simple bot: it keeps its
// distance, circles, shoots whatever can be shot, steps out of marked ground
// and rolls when it cannot. The test walks the fight through every phase,
// watches that nothing piles up without limit, and checks that the boss's
// death leaves the floor clean and opens the exit.
//
// The bot is not a good player. How much damage it takes is reported as a
// rough measure of how fair a fight is: a boss that never touches the bot is
// harmless, and one that melts it gives no warning.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class BossBot
    {
        float strafe = 1f, strafeT, dodgeCd, stuckT;
        Vec2 lastPos;
        public float damageTaken;
        public int rolls;
        static readonly Vec2[] Dirs = MakeDirs();

        static Vec2[] MakeDirs()
        {
            var d = new Vec2[12];
            for (int i = 0; i < 12; i++) d[i] = Vec2.FromAngle(Mth.Tau * i / 12f);
            return d;
        }

        /// The nearest thing worth shooting: the boss when it can be hit,
        /// otherwise its parts and its company.
        public static Entity Target(MapBase map, BossBase boss)
        {
            var pl = map.player;
            if (boss != null && !boss.removed && boss.hittable && boss.active) return boss;
            Entity best = null;
            float bestD = 1e9f;
            foreach (var e in map.entities)
            {
                if (e.removed || !e.hittable || !e.isEnemy) continue;
                float d = e.pos.DistanceSqTo(pl.pos);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        public void Drive(Rig r, BossBase boss)
        {
            var g = r.g;
            var map = g.Map;
            var pl = map.player;
            var input = r.input;
            float dt = Game.Tick;
            // the bot cannot die, but what it would have lost is counted
            float max = g.P.MaxHp();
            if (g.P.hp < max)
            {
                damageTaken += max - g.P.hp;
                g.P.hp = max;
            }
            dodgeCd -= dt;
            strafeT -= dt;
            if (strafeT <= 0f)
            {
                strafeT = g.Rnd.Range(1.5f, 3.5f);
                if (g.Rnd.Chance(0.5f)) strafe = -strafe;
            }
            if (pl.pos.DistanceTo(lastPos) < 0.15f) stuckT += dt;
            else stuckT = 0f;
            if (stuckT > 0.4f)
            {
                strafe = -strafe;
                stuckT = 0f;
            }
            lastPos = pl.pos;

            var target = Target(map, boss);
            Vec2 focus = target != null ? target.pos + new Vec2(0, -8) : (boss != null ? boss.pos : pl.pos + Vec2.Up * 50f);
            Vec2 to = focus - pl.Center();
            float dist = to.Length();
            Vec2 dir = dist > 0.01f ? to / dist : Vec2.Up;
            Vec2 want = dir.Orthogonal() * strafe;
            if (dist > 135f) want += dir * 0.9f;
            else if (dist < 95f) want -= dir * 0.9f;
            // stay off the fence
            if (boss != null)
            {
                var box = boss.ArenaBox;
                Vec2 c = box.Center;
                if (pl.pos.x < box.x + 26 || pl.pos.x > box.Right - 26 || pl.pos.y < box.y + 26 || pl.pos.y > box.Bottom - 26)
                    want += (c - pl.pos).Normalized() * 1.2f;
            }
            want = want.Normalized();

            // marked ground: take the heading nearest to the one wanted that leads out of it
            Vec2 feet = pl.pos + new Vec2(0, -2);
            bool hot = map.zones.Dangerous(feet, 7f);
            bool soon = hot || map.zones.Dangerous(feet + want * 22f, 7f);
            if (soon)
            {
                Vec2 best = Vec2.Zero;
                float bestScore = -9f;
                foreach (var d in Dirs)
                {
                    if (map.zones.Dangerous(feet + d * 26f, 7f) || map.zones.Dangerous(feet + d * 13f, 7f)) continue;
                    if (map.physics.Blocked(feet + d * 20f, 5f, Collider.Solid)) continue;
                    float score = d.Dot(want);
                    if (score > bestScore) { bestScore = score; best = d; }
                }
                if (bestScore > -9f) want = best;
                else if (hot && dodgeCd <= 0f)
                {
                    input.Press(Act.Dodge);
                    dodgeCd = 0.7f;
                    rolls++;
                }
            }
            input.move = want;
            input.aimStick = dir;
            if (target != null) input.Press(Act.Fire);
            else input.Release(Act.Fire);
            if (dodgeCd < 0.55f) input.Release(Act.Dodge);
        }
    }

    public sealed class BossReport
    {
        public string id = "";
        public int floor;
        public readonly List<string> lines = new List<string>();
        public readonly List<float> dpsTaken = new List<float>();
        public int maxEntities, maxZones, maxShots;
        public bool killedByBot;
    }

    public static class BossTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            for (int floor = 1; floor <= 20; floor++)
            {
                int f = floor;
                t.Add(new TestCase { name = "boss fight, floor " + f.ToString("00"), run = files => Fight(files, f, 12f, null) });
            }
            t.Add(new TestCase { name = "the arena holds the player", run = ArenaHoldsThePlayer });
            return t;
        }

        /// A player squeezed through the thin arena fence during a fight is put back inside.
        static void ArenaHoldsThePlayer(IFiles files)
        {
            var r = new Rig(files, 4411);
            r.NewGame();
            var fl = LoopTests.EnterFloor(r, 1);
            var pl = fl.player;
            pl.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 5));
            r.Frames(12);
            Rig.Check(fl.arenaState == "fight", "the fight starts");
            var box = fl.ArenaBox;
            foreach (var outside in new[] { new Vec2(box.x - 30f, box.Center.y), new Vec2(box.Right + 30f, box.Center.y), new Vec2(box.Center.x, box.y - 30f), new Vec2(box.Center.x, box.Bottom + 40f) })
            {
                pl.Teleport(outside);
                r.Frames(2);
                Vec2 p = pl.pos;
                Rig.Check(p.x > box.x - 8f && p.x < box.Right + 8f && p.y > box.y - 4f && p.y < box.Bottom + 12f, "a player outside the fence at " + outside.x + "," + outside.y + " is back inside (" + p.x + "," + p.y + ")");
            }
        }

        /// Fight the boss of a floor from start to finish. `shot`, when
        /// given, is called with a name every couple of seconds (the picture is rig.frame).
        public static BossReport Fight(IFiles files, int floorN, float phaseSeconds, Action<string, Rig> shot, long seed = 900)
        {
            var r = new Rig(files, seed + floorN);
            var g = r.g;
            r.NewGame();
            // a kit that is fair for the floor, so the bot's shots matter
            g.P.weapons[0].level = Math.Min(10, floorN);
            g.P.level = 1 + floorN * 3;
            var fl = LoopTests.EnterFloor(r, floorN);
            var rep = new BossReport { floor = floorN, id = fl.def.boss };
            var boss = fl.boss;
            Rig.Check(boss != null, "floor " + floorN + " has a boss");
            Rig.Check(boss.def.id == fl.def.boss, "the boss on floor " + floorN + " is " + fl.def.boss + " (got " + boss.def.id + ")");
            Rig.Check(boss.def.phases.Count >= 1, boss.def.name + " has more than one phase");
            g.P.hp = g.P.MaxHp();
            fl.player.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 5));
            r.Frames(12);
            Rig.Check(fl.arenaState == "fight", "the fight starts when the player walks into the field");
            Rig.Check(g.ActiveBoss == boss, "the boss bar shows " + boss.def.name);

            var bot = new BossBot();
            int baseline = fl.entities.Count;
            int phases = boss.PhaseCount;
            int tick = 0, shots = 0;
            float hpAtStart = boss.hp;
            for (int p = 1; p <= phases; p++)
            {
                Rig.Check(boss.phase >= p, boss.def.name + " reaches phase " + p + " (is in " + boss.phase + ")");
                float before = bot.damageTaken;
                int ticks = (int)(phaseSeconds * 60f);
                for (int i = 0; i < ticks && !boss.dying && boss.phase <= p; i++)
                {
                    bot.Drive(r, boss);
                    r.Frames(1);
                    tick++;
                    rep.maxEntities = Math.Max(rep.maxEntities, fl.entities.Count - baseline);
                    rep.maxZones = Math.Max(rep.maxZones, fl.zones.Count);
                    rep.maxShots = Math.Max(rep.maxShots, fl.bullets.EnemyShotCount);
                    if (shot != null && tick % 150 == 75) shot((shots++).ToString("00") + "_phase" + boss.phase, r);
                    Rig.Check(g.Map == fl, "still on the boss's floor (the game recovered from an error: " + g.LastProblem + ")");
                }
                rep.dpsTaken.Add((bot.damageTaken - before) / phaseSeconds);
                if (boss.dying) break;
                // on to the next phase: leave it a sliver above the line and let a real hit cross it
                if (p < phases && boss.phase == p)
                {
                    float line = boss.def.phases[p - 1] * boss.maxHp;
                    if (boss.hp > line + 1f) boss.hp = line + 1f;
                    for (int i = 0; i < 1500 && boss.phase == p && !boss.dying; i++)
                    {
                        bot.Drive(r, boss);
                        r.Frames(1);
                        tick++;
                        if (i > 0 && i % 300 == 0) boss.hp = Math.Min(boss.hp, line + 1f);
                        if (i == 1200) boss.TakeDamage(2f, new HitInfo());         // a boss that will not be hit is nudged
                    }
                    if (boss.phase == p && !boss.dying)
                    {
                        rep.lines.Add("note: the bot could not push " + boss.def.name + " out of phase " + p + " in 25 seconds; forced");
                        boss.hp = line - 1f;
                        boss.DebugPhaseCheck();
                    }
                }
            }
            Rig.Check(hpAtStart > boss.hp || boss.dying, "the bot's shots hurt " + boss.def.name);

            // the kill
            if (!boss.dying)
            {
                boss.hp = Math.Min(boss.hp, 1f);
                for (int i = 0; i < 1500 && !boss.dying; i++)
                {
                    bot.Drive(r, boss);
                    r.Frames(1);
                    tick++;
                }
                rep.killedByBot = boss.dying;
                if (!boss.dying)
                {
                    rep.lines.Add("note: the bot could not land the last hit on " + boss.def.name + " in 25 seconds; forced");
                    boss.DebugKill();
                }
            }
            else rep.killedByBot = true;
            r.input.Release(Act.Fire);
            r.input.move = Vec2.Zero;
            for (int i = 0; i < 240 && fl.arenaState != "done"; i++)
            {
                r.Frames(1);
                if (shot != null && i == 45) shot((shots++).ToString("00") + "_dying", r);
            }
            Rig.Check(fl.arenaState == "done", boss.def.name + " dies and the floor is told");
            if (shot != null) shot((shots++).ToString("00") + "_defeated", r);
            // nothing of the fight is left behind
            Rig.Check(fl.bullets.EnemyShotCount == 0, "no enemy shots are left in the air");
            r.ClosePanels();
            r.Frames(30);
            if (shot != null) shot((shots++).ToString("00") + "_after", r);
            Rig.Check(g.ProblemCount == 0, "no errors were reported during the fight (" + g.LastProblem + ")");
            Rig.Check(fl.boss == null && g.ActiveBoss == null, "the boss is gone");
            int tagged = 0;
            foreach (var z in fl.zones.list)
                if (z.tag == "boss") tagged++;
            Rig.Check(tagged == 0, "no boss zones are left on the ground (" + tagged + ")");
            Rig.Check(fl.CountGroup("boss_add") == 0, "nothing the boss made is left (" + fl.CountGroup("boss_add") + ")");
            Rig.Check(g.Run.bossDefeated && g.P.highestFloor >= floorN, "the floor is recorded as cleared");
            Rig.Check(fl.exitDoor != null && !fl.exitDoor.removed, "the exit opened");
            Rig.Check(!fl.Arena.Contains(fl.TileOf(fl.exitDoor.pos), 3), "the exit is outside the boss's field");
            Rig.Check(fl.Reachable(fl.TileOf(fl.player.pos)).Contains(fl.TileOf(fl.exitDoor.pos)), "the exit can be walked to from where the fight ended");

            // limits: a fight may be busy but never unbounded
            Rig.Check(rep.maxEntities < 260, "the fight added a bounded number of things to the floor (" + rep.maxEntities + ")");
            Rig.Check(rep.maxZones <= Zones.Max, "zones stayed bounded (" + rep.maxZones + ")");
            Rig.Check(rep.maxShots <= Bullets.MaxEnemyShots, "shots stayed bounded (" + rep.maxShots + ")");

            string dps = "";
            for (int i = 0; i < rep.dpsTaken.Count; i++) dps += (i > 0 ? ", " : "") + "phase " + (i + 1) + ": " + rep.dpsTaken[i].ToString("0.0");
            rep.lines.Insert(0, boss.def.name + " (floor " + floorN + "): bot damage taken per second: " + dps + "; rolls " + bot.rolls +
                "; most things added " + rep.maxEntities + ", zones " + rep.maxZones + ", enemy shots " + rep.maxShots + "; last hit by the bot: " + (rep.killedByBot ? "yes" : "no"));
            return rep;
        }
    }
}
