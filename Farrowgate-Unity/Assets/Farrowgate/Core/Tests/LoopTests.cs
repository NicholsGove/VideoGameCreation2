// Tests for the fight, loot, floor and save loop.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class LoopTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }

            Add("a boss killed by a real bullet, with enemy shots in the air, does not crash", BossKilledByBullet);
            Add("floor loop: enemies, boss, loot, experience, exit, next floor, home, fresh run", FloorLoop);
            Add("the exit is always single, reachable and outside the boss's field (many layouts)", ExitDoorPlacement);
            Add("a failing reward stage cannot stop the floor being completed or the exit opening", GuardedBossDeath);
            Add("dying mid-run ends the run and keeps everything permanent", DeathEndsRunOnly);
            Add("saves: checksum, backups, damaged files and old formats", SaveRobustness);
            Add("crash recovery: a lost session resumes at the farm from the last save", CrashRecovery);
            Add("an unexpected error in the simulation sends the player home instead of freezing", RuntimeErrorRecovery);
            return t;
        }

        // ------------------------------------------------------------ helpers

        public static Floor EnterFloor(Rig r, int floor = 1)
        {
            if (r.g.Run == null)
            {
                r.g.Run = new RunState(r.g.Rnd.Int(int.MaxValue), floor);
                r.g.Run.BeginFloor(floor);
            }
            r.g.LoadMap("floor");
            r.Frames(3);
            return (Floor)r.g.Map;
        }

        /// Walk into the field, wake the boss and finish it with a bullet.
        public static void KillBossWithBullet(Rig r, Floor fl)
        {
            var pl = fl.player;
            r.g.P.hp = 99999f;
            pl.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 6));
            r.Frames(10);
            Rig.Check(fl.arenaState == "fight", "the fight starts when the player walks into the field");
            var boss = fl.boss;
            r.Frames(20);
            for (int i = 0; i < 10; i++)
                fl.bullets.Fire(pl.pos + new Vec2(180 + i * 5, 100), new Vec2(0, 10), 1f, 400f, false, Rgba.White);
            boss.hp = 1f;
            // fire until it lands: the boss may be moving
            for (int tries = 0; tries < 200 && fl.arenaState == "fight"; tries++)
            {
                Vec2 from = boss.BodyCenter() + new Vec2(0, 30);
                fl.bullets.Fire(from, new Vec2(0, -500), 50f, 200f, true, Rgba.White);
                r.Frames(2);
            }
            r.Frames(5);
            Rig.Check(fl.arenaState == "done", "the boss dies");
        }

        static long LayoutHash(Floor fl)
        {
            long h = 17;
            foreach (var e in fl.entities)
                if (e is Enemy || e is ResNode) h = unchecked(h * 31 + (long)(e.pos.x * 7 + e.pos.y * 13));
            return h;
        }

        /// A path of clear tiles from a to b, by the same rule the door uses.
        static bool PathExists(Floor fl, Vec2i a, Vec2i b) => fl.Reachable(a).Contains(b);

        static void CheckDoor(Floor fl, string where)
        {
            Rig.Check(fl.exitDoor != null && !fl.exitDoor.removed, where + ": an exit exists");
            int doors = 0;
            foreach (var e in fl.entities)
                if (!e.removed && e is Prop p && p.kind == "exit_door") doors++;
            Rig.Check(doors == 1, where + ": exactly one exit (found " + doors + ")");
            var t = fl.TileOf(fl.exitDoor.pos);
            var pt = fl.TileOf(fl.player.pos);
            Rig.Check(t.x >= 4 && t.y >= 4 && t.x < Floor.W - 4 && t.y < Floor.H - 4, where + ": the exit is inside the playable area");
            Rig.Check(!fl.Arena.Contains(t, 2), where + ": the exit is outside the boss's field");
            Rig.Check(!fl.physics.Blocked(fl.exitDoor.pos, 6f), where + ": the exit is not inside anything solid");
            Rig.Check(Math.Abs(t.x - pt.x) + Math.Abs(t.y - pt.y) >= 3, where + ": the exit is not on top of the player");
            Rig.Check(PathExists(fl, pt, t), where + ": the player can walk to the exit");
            Rig.Check(fl.run.doorOpen && fl.run.doorTile.x == t.x && fl.run.doorTile.y == t.y, where + ": the run remembers where the exit is");
        }

        // ------------------------------------------------------------ tests

        /// The crash a player hit: the killing blow arrives as a bullet while
        /// the bullet list is being stepped, and the death sequence clears
        /// enemy shots out of that same list.
        static void BossKilledByBullet(IFiles files)
        {
            for (int round = 0; round < 6; round++)
            {
                var r = new Rig(files, 100 + round);
                r.NewGame();
                var fl = EnterFloor(r);
                var pl = fl.player;
                r.g.P.hp = 99999f;
                pl.Teleport(fl.TileCenter(55, 20));
                r.Frames(10);
                Rig.Check(fl.arenaState == "fight", "the fight starts");
                var boss = fl.boss;
                r.Frames(30);
                // plenty of enemy shots in the air, before and after the player's bullet in the list
                for (int i = 0; i < 12 + round * 3; i++)
                    fl.bullets.Fire(pl.pos + new Vec2(200 + i * 4, 120), new Vec2(0, 10), 1f, 400f, false, Rgba.White);
                boss.hp = 1f;
                Vec2 from = boss.BodyCenter() + new Vec2(0, 40);
                fl.bullets.Fire(from, new Vec2(0, -400), 50f, 300f, true, Rgba.White);
                for (int i = 0; i < 6; i++)
                    fl.bullets.Fire(pl.pos + new Vec2(-200 - i * 4, 120), new Vec2(0, 10), 1f, 400f, false, Rgba.White);
                r.Frames(30);
                Rig.Check(boss.dying, "the bullet killed the boss");
                Rig.Check(fl.bullets.EnemyShotCount == 0, "its death swept the enemy shots away, mid-pass, without a crash");
                for (int i = 0; i < 200 && fl.arenaState != "done"; i++) r.Frames(1);     // its death throes
                Rig.Check(r.g.Flag("boss_harrow_dead"), "the boss is recorded as defeated");
                Rig.Check(fl.arenaState == "done" && fl.boss == null, "the arena is finished");
                Rig.Check(r.g.Panel != null, "the victory message is shown");
                r.ClosePanels();
                r.Frames(120);
            }
        }

        static void FloorLoop(IFiles files)
        {
            var r = new Rig(files, 777);
            var g = r.g;
            r.NewGame("Climber");
            var home = (Home)g.Map;

            // 1. enter floor 1 through the Old Arch, as a player would
            home.player.Teleport(home.TileCenter(22, 4));
            r.Frames(3);
            r.Press(Act.Interact);
            r.WaitIdle();
            Rig.Check(g.Run != null && g.Run.floor == 1 && g.Map is Floor, "the arch leads to floor 1");
            var fl = (Floor)g.Map;
            long layout1 = LayoutHash(fl);
            int seed1 = g.Run.seed;

            // 2. kill a normal enemy with the gun
            var pl = fl.player;
            g.P.hp = 99999f;
            var target = r.Find<Enemy>(e => e.enemyId == "husk_shambler" && !e.elite);
            Rig.Check(target != null, "there are enemies on the floor");
            float floor1Hp = target.maxHp;
            int xp0 = g.P.xp + g.P.level * 100000;
            pl.Teleport(target.pos + new Vec2(0, 50));
            for (int i = 0; i < 600 && !target.removed; i++)
            {
                pl.aim = (target.pos + new Vec2(0, -4) - pl.Center()).Normalized();
                r.input.Press(Act.Fire);
                r.Frames(1);
                r.input.Release(Act.Fire);
                r.Frames(1);
                if (pl.reloading || g.P.Gun(0).mag == 0) r.Frames(80);
            }
            Rig.Check(target.removed, "a normal enemy dies to the gun");
            Rig.Check(g.P.xp + g.P.level * 100000 > xp0, "killing it gives experience");
            Rig.Check(g.Run.kills >= 1, "the run counts the kill");

            // an elite too
            var elite = r.Find<Enemy>(e => e.elite);
            if (elite != null)
            {
                elite.TakeDamage(elite.maxHp * 10f, new HitInfo());
                r.Frames(5);
                Rig.Check(elite.removed, "an elite dies cleanly");
            }
            g.P.Pickup("wood", 4);
            Rig.Check(g.SatchelCount() >= 4, "materials found on a floor ride in the satchel");

            // 3 to 8. the boss, its loot, the experience, the exit
            for (int floor = 1; floor <= 4; floor++)
            {
                fl = (Floor)g.Map;
                Rig.Check(g.Run.floor == floor, "this is floor " + floor);
                Rig.Check(fl.boss != null && fl.arenaState == "idle" && fl.exitDoor == null, "floor " + floor + " starts with its boss alive and no exit");
                if (floor > 1)
                {
                    var e2 = r.Find<Enemy>(e => e.enemyId == "husk_shambler" && !e.elite);
                    Rig.Check(e2 != null && e2.maxHp > floor1Hp, "enemies on floor " + floor + " are tougher than on floor 1");
                }
                int level0 = g.P.level, xpA = g.P.xp + g.P.level * 100000;
                int pickups0 = r.Count<Pickup>();
                int writes0 = r.host.writes;
                KillBossWithBullet(r, fl);
                Rig.Check(g.Panel != null, "floor " + floor + ": the victory message is shown");
                r.ClosePanels();
                Rig.Check(r.Count<Pickup>() > pickups0, "floor " + floor + ": the boss drops loot");
                Rig.Check(g.P.xp + g.P.level * 100000 > xpA, "floor " + floor + ": the boss gives experience");
                Rig.Check(g.Run.bossDefeated && g.P.highestFloor == floor, "floor " + floor + ": completion is recorded");
                Rig.Check(g.SatchelCount() == 0, "floor " + floor + ": completing a floor banks the satchel");
                Rig.Check(r.host.writes > writes0, "floor " + floor + ": the game saved after the boss");
                CheckDoor(fl, "floor " + floor);
                Rig.Check(!fl.SpawnExitDoor(), "a second exit is refused");
                CheckDoor(fl, "floor " + floor + " (after asking twice)");
                if (floor == 4) break;

                // 9 and 10. through the exit to the next floor
                fl.player.Teleport(fl.exitDoor.pos + new Vec2(0, 8));
                r.Frames(3);
                Rig.Check(fl.player.prompt.Contains("floor " + (floor + 1)), "the exit offers floor " + (floor + 1) + ": " + fl.player.prompt);
                r.Press(Act.Interact);
                r.WaitIdle();
                Rig.Check(g.Run != null && g.Run.floor == floor + 1 && g.Map != fl, "the exit leads to floor " + (floor + 1));
                Rig.Check(g.Run.seed == seed1, "it is still the same run");
            }

            // the exit cannot be used before the boss is down
            // (checked on a fresh floor below)

            // 12 to 14. home: the run resets, everything permanent stays
            int level = g.P.level, xp = g.P.xp, tallies = g.P.tallies, weapons = g.P.weapons.Count, wood = g.P.Count("wood");
            string melee = g.P.melee;
            fl = (Floor)g.Map;
            g.P.Pickup("stone", 3);
            int stone = g.P.Count("stone");
            g.ReturnHome();
            r.WaitIdle();
            Rig.Check(g.Map is Home && g.Run == null && !g.InRegion, "going home ends the run");
            Rig.Check(g.P.level == level && g.P.xp == xp && g.P.tallies >= tallies && g.P.weapons.Count == weapons && g.P.melee == melee, "level, experience, money and weapons are kept");
            Rig.Check(g.P.highestFloor == 4, "the highest floor reached is kept");
            Rig.Check(g.P.Count("stone") == stone + 3 && g.P.Count("wood") >= wood, "the satchel was banked on the way home");
            Rig.Check(g.SatchelCount() == 0, "no satchel at home");

            // 15 and 16. a fresh run
            r.ClosePanels();
            g.StartExpedition(1);
            r.WaitIdle();
            var again = (Floor)g.Map;
            Rig.Check(g.Run != null && g.Run.floor == 1 && g.Run.seed != seed1, "re-entering starts a new run on floor 1 with a new seed");
            Rig.Check(!g.Run.bossDefeated && again.boss != null && again.exitDoor == null && g.Run.kills == 0, "the new run has a living boss, no exit and no kills");
            Rig.Check(LayoutHash(again) != layout1, "the new floor 1 is laid out differently");
            // the exit refuses to work before the boss is down
            g.NextFloor();
            r.Frames(5);
            Rig.Check(g.Run.floor == 1 && !g.Busy, "there is no going down before the boss is beaten");

            // checkpoints are offered only once earned
            Rig.Check(g.StartFloors().Count == 1, "no checkpoint before floor 5 is cleared");
            g.P.highestFloor = 10;
            var starts = g.StartFloors();
            Rig.Check(starts.Count == 3 && starts[1] == 6 && starts[2] == 11, "clearing floors 5 and 10 opens floors 6 and 11 as starting points");
        }

        static void ExitDoorPlacement(IFiles files)
        {
            for (int i = 0; i < 24; i++)
            {
                var r = new Rig(files, 9000 + i * 37);
                r.NewGame();
                int floor = 1 + (i * 3) % 20;
                var fl = EnterFloor(r, floor);
                // the player might be anywhere when the boss falls
                if (i % 3 == 1) fl.player.Teleport(fl.TileCenter(Floor.GateTile.x, Floor.GateTile.y - 3));
                else fl.player.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.Center.y + 4));
                r.Frames(2);
                fl.boss.active = true;
                fl.OnBossDefeated(fl.boss);
                r.Frames(3);
                r.ClosePanels();
                CheckDoor(fl, "layout " + i + " (floor " + floor + ")");
                fl.OnBossDefeated(null);       // a second death event must be ignored
                CheckDoor(fl, "layout " + i + " after a duplicate death event");
            }
        }

        static void GuardedBossDeath(IFiles files)
        {
            var r = new Rig(files, 31);
            r.NewGame();
            var fl = EnterFloor(r);
            // a loot table that cannot be resolved makes the reward stage throw
            fl.boss.def = new BossDef { id = "broken", name = "Broken", xp = 10, tallies = 5, hp = 100, radius = 20, speed = 10, damage = 1 };
            fl.boss.def.loot.Add(new LootDef { id = null, chance = 1f, min = 1, max = 1 });
            fl.boss.def.phases.Add(0.5f);
            int problems = r.g.ProblemCount;
            KillBossWithBullet(r, fl);
            Rig.Check(r.g.ProblemCount > problems, "the failure was reported");
            Rig.Check(r.host.log.Count > 0, "the failure was written to the log");
            Rig.Check(r.g.Run.bossDefeated && r.g.P.highestFloor == 1, "the floor was still completed");
            CheckDoor(fl, "after a failed reward stage");
            Rig.Check(r.host.save != null, "the game still saved");
            r.ClosePanels();
            r.Frames(60);
        }

        static void DeathEndsRunOnly(IFiles files)
        {
            var r = new Rig(files, 55);
            var g = r.g;
            r.NewGame();
            g.P.tallies = 321;
            g.P.AddXp(100);
            int level = g.P.level, xp = g.P.xp;
            var fl = EnterFloor(r);
            g.P.Pickup("scrap", 8);
            int scrap = g.P.Count("scrap");
            fl.player.invuln = 0f;
            g.P.hp = 3f;
            fl.player.TakeDamage(999f, new HitInfo());
            Rig.Check(fl.player.dead, "the player dies");
            r.WaitIdle(1200);
            for (int i = 0; i < 600 && (g.Busy || g.Run != null); i++) r.Frames(1);
            Rig.Check(g.Map is Home && g.Run == null, "death returns the player to the farm and ends the run");
            Rig.Check(g.P.level == level && g.P.xp == xp && g.P.tallies == 321, "level, experience and money are untouched");
            Rig.Check(g.P.Count("scrap") == scrap + 4, "half the satchel came home, half was lost");
            Rig.Check(g.P.hp >= g.P.MaxHp() - 0.01f, "the player is whole again");
            r.Frames(5);
            Rig.Check(g.Panel != null, "the arch explains what happened");
        }

        static void SaveRobustness(IFiles files)
        {
            var host = new TestSaveHost();
            var r = new Rig(files, 12, host);
            var g = r.g;
            r.NewGame("Saver");
            g.P.tallies = 111;
            Rig.Check(g.SaveGame(), "first save");
            g.P.tallies = 222;
            Rig.Check(g.SaveGame(), "second save");
            g.P.tallies = 333;
            Rig.Check(g.SaveGame(), "third save");
            Rig.Check(host.backups.Count == 2, "older saves are kept as backups");
            string good = host.save;

            // the envelope catches damage
            Rig.Check(SaveFile.Unwrap(good, out _) != null, "an intact save unwraps");
            Rig.Check(SaveFile.Unwrap(good.Substring(0, good.Length / 2), out var why1) == null && why1 != null, "a save cut in half is refused");
            string altered = good.Replace("333", "999");
            Rig.Check(altered != good && SaveFile.Unwrap(altered, out var why2) == null, "a save changed by even one value fails its checksum");
            Rig.Check(SaveFile.Unwrap("", out _) == null && SaveFile.Unwrap("not a save", out _) == null && SaveFile.Unwrap("{\"a\":1}", out _) == null, "rubbish is refused");

            // a damaged newest save falls back to the backup before it
            host.save = good.Substring(0, good.Length - 40);
            var r2 = new Rig(files, 13, host);
            Rig.Check(r2.g.LoadGame(), "loading succeeds from a backup");
            Rig.Check(r2.g.LoadedFromBackup && r2.g.P.tallies == 222, "the newest intact backup was used");

            // both newest damaged: the oldest backup still loads
            host.backups[0] = "{{{{";
            var r3 = new Rig(files, 14, host);
            Rig.Check(r3.g.LoadGame() && r3.g.P.tallies == 111, "an older backup is used when newer ones are damaged");

            // everything damaged: no crash, just no load
            host.backups[1] = "";
            var r4 = new Rig(files, 15, host);
            Rig.Check(!r4.g.LoadGame() && r4.g.P == null, "with nothing intact, loading fails cleanly");

            // a save from before the envelope (version 2) still loads and is upgraded
            var legacy = new JObj { { "version", 2 }, { "p", g.P.ToJson() }, { "w", Save.WorldToJson(g.W) }, { "satchel", new JObj { { "wood", 5 } } } };
            legacy.Obj("w").Obj("flags")["boss_harrow_dead"] = true;
            var host2 = new TestSaveHost { save = Json.Write(legacy) };
            var r5 = new Rig(files, 16, host2);
            Rig.Check(r5.g.LoadGame() && r5.g.P.name == "Saver" && r5.g.P.highestFloor == 1, "an old save loads and counts floor 1 as cleared");

            // saving never includes the run in progress
            var fl = EnterFloor(r);
            g.P.Pickup("wood", 9);
            g.SaveGame();
            var written = SaveFile.Unwrap(host.save, out _);
            Rig.Check(written != null && written.Count == 3 && written.Has("version") && written.Has("p") && written.Has("w"), "a save holds the version, the player and the world, nothing else");
            Rig.Check(!host.save.Contains("satchel") && !host.save.Contains("door_tile") && !host.save.Contains("\"run\""), "the run in progress is not written to the save");
            var r6 = new Rig(files, 17, host);
            Rig.Check(r6.g.LoadGame() && r6.g.Run == null && r6.g.P.Count("wood") == g.P.Count("wood") && g.SatchelCount() >= 9, "what is still in the satchel is not in the save");

            // requests are coalesced, not written every tick
            int w0 = host.writes;
            for (int i = 0; i < 30; i++) g.RequestSave();
            r.Frames(200);
            Rig.Check(host.writes - w0 >= 1 && host.writes - w0 <= 2, "many save requests close together become one write (" + (host.writes - w0) + ")");
        }

        static void CrashRecovery(IFiles files)
        {
            var host = new TestSaveHost();
            var r = new Rig(files, 71, host);
            var g = r.g;
            r.NewGame("Crasher");
            g.SaveGame();
            var fl = EnterFloor(r);
            KillBossWithBullet(r, fl);          // floor 1 cleared: a safe point, saved
            r.ClosePanels();
            int level = g.P.level, xp = g.P.xp, highest = g.P.highestFloor;
            g.NextFloor();
            // the machine dies in the middle of the floor transition
            r.Frames(10);
            Rig.Check(g.Busy, "the transition is under way when the crash happens");

            var r2 = new Rig(files, 72, host);
            Rig.Check(host.HasSave(), "there is a save to come back to");
            r2.g.ContinueGame();
            r2.Frames(5);
            Rig.Check(r2.g.Map is Home && r2.g.Run == null, "the next session starts at the farm with no run");
            Rig.Check(r2.g.P.level == level && r2.g.P.xp == xp && r2.g.P.highestFloor == highest && highest == 1, "progress up to the last safe point is all there");
            Rig.Check(r2.g.P.melee == "melee_harrows_tooth", "the boss's reward was kept");

            // and a save torn in half by the crash falls back to the one before
            host.save = host.save.Substring(0, host.save.Length / 3);
            var r3 = new Rig(files, 73, host);
            r3.g.ContinueGame();
            r3.Frames(5);
            Rig.Check(r3.g.Map is Home && r3.g.P != null && r3.g.LoadedFromBackup, "a half-written save is replaced by its backup");
        }

        sealed class Saboteur : Entity
        {
            public Saboteur() { steps = true; }
            public override void Step(float dt) { throw new InvalidOperationException("sabotage"); }
        }

        static void RuntimeErrorRecovery(IFiles files)
        {
            var host = new TestSaveHost();
            var r = new Rig(files, 81, host);
            var g = r.g;
            r.NewGame("Unlucky");
            g.P.tallies = 444;
            g.SaveGame();
            var fl = EnterFloor(r);
            g.P.tallies = 445;      // not yet saved
            fl.Add(new Saboteur());
            // run through the public Update, the way the platform does
            for (int i = 0; i < 10; i++) g.Update(1f / 60f, r.input);
            Rig.Check(g.ProblemCount > 0, "the error was reported");
            Rig.Check(g.Map is Home && g.Run == null, "the player is back at the farm");
            Rig.Check(g.P.tallies == 444, "state is from the last save");
            Rig.Check(g.Panel != null, "the game says what happened");
            g.ClosePanel();
            // and the game carries on
            for (int i = 0; i < 120; i++) g.Update(1f / 60f, r.input);
            g.BuildFrame(r.frame, Rig.ViewW, Rig.ViewH);
            Rig.Check(g.Map is Home && g.Local != null, "the game keeps running after recovery");
        }
    }
}
