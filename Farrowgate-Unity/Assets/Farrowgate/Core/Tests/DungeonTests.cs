// Tests for the climb: boons (temporary run relics), the hidden boon
// reliquary, and the Endless Challenge after floor 20.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class DungeonTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("boons: a keeper offers a choice once, a boon stacks to its limit, and every boon is gone when the climb ends", BoonsLife);
            Add("boons: each boon does what it says, costs included", BoonEffects);
            Add("boons: a hidden reliquary gives one choice, once", Reliquary);
            Add("endless: opens after floor 20, grows floors past it, scales on capped curves, and keeps its own record", Endless);
            return t;
        }

        static Rig New(IFiles files, long seed)
        {
            var r = new Rig(files, seed) { declineBoons = false };
            r.NewGame("Climber");
            return r;
        }

        static Floor OnFloor(Rig r, int n, int seed = 7)
        {
            r.g.Run = new RunState(seed, n);
            r.g.Run.BeginFloor(n);
            r.g.LoadMap("floor");
            r.Frames(3);
            var fl = (Floor)r.g.Map;
            fl.player.invuln = 1e6f;
            r.g.P.choices = 0;
            return fl;
        }

        static void KillKeeper(Rig r, Floor fl)
        {
            // anything waiting to be shown (an announcement) would pause the world: let it go first
            r.ClosePanels();
            fl.player.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 5));
            r.Frames(15);
            fl.boss.DebugKill();
            for (int i = 0; i < 300 && fl.arenaState != "done"; i++)
            {
                fl.player.invuln = 1e6f;
                if (r.g.Panel != null && !(r.g.Panel is BoonPanel)) r.g.ClosePanel();
                r.Frames(1);
            }
        }

        /// Close everything but a boon offer; returns it, or null.
        static BoonPanel WaitForBoons(Rig r)
        {
            for (int i = 0; i < 60; i++)
            {
                if (r.g.Panel is BoonPanel bp) return bp;
                if (r.g.Panel != null) r.g.ClosePanel();
                r.Frames(2);
            }
            return null;
        }

        static void BoonsLife(IFiles files)
        {
            var r = New(files, 1);
            var g = r.g;
            Rig.Check(g.Data.problems.Count == 0, "the data is clean: " + string.Join("; ", g.Data.problems));
            Rig.Check(g.Data.boons.boons.Count >= 8, "there are boons to find");
            foreach (var d in g.Data.boons.boons.Values) Rig.Check(d.desc != "" && g.Data.boons.weights.ContainsKey(d.rarity), d.id + " says what it does and has a rarity");
            var fl = OnFloor(r, 4);
            KillKeeper(r, fl);
            var bp = WaitForBoons(r);
            Rig.Check(bp != null && bp.Offered.Count == 3, "a keeper's death offers three boons");
            var ids = new HashSet<string>();
            foreach (var d in bp.Offered) ids.Add(d.id);
            Rig.Check(ids.Count == 3, "three different ones");
            // a second call of the keeper's death offers nothing more
            fl.OnBossDefeated(fl.boss ?? (BossBase)null);
            float hp0 = g.P.MaxHp();
            string took = bp.Offered[0].id;
            bp.Pick(0);
            r.Frames(5);
            Rig.Check(Boons.Stacks(g, took) == 1 && g.Run.boonChoices == 0, "one is taken, and the offer is spent");
            Rig.Check(WaitForBoons(r) == null, "and no second offer comes");
            // stacking to its limit, and no further
            g.Run.boons.Clear();
            var iron = g.Data.boons.boons["iron_heart"];
            for (int i = 0; i < iron.stacks; i++) Rig.Check(Boons.Take(g, "iron_heart"), "Iron Heart stack " + (i + 1));
            Rig.Check(!Boons.Take(g, "iron_heart") && Boons.Stacks(g, "iron_heart") == iron.stacks, "but not past its limit");
            foreach (var d in Boons.Offer(g, new Rng(3), 20)) Rig.Check(d.id != "iron_heart", "a full boon is not offered again");
            g.Changed();
            r.Frames(2);
            Rig.Check(g.P.MaxHp() > hp0 * 1.2f, "its stacks all count (" + hp0 + " -> " + g.P.MaxHp() + ")");
            // home: the climb is over and so are its boons
            g.ReturnHome();
            r.WaitIdle();
            r.ClosePanels();
            g.Changed();
            r.Frames(2);
            Rig.Check(g.Run == null && Math.Abs(g.P.MaxHp() - hp0) < 0.5f, "home again, the boons are gone and nothing of them is left");
            // and they are never saved
            g.SaveGame();
            Rig.Check(!r.host.save.Contains("iron_heart"), "a boon is never written to the save");
        }

        static void BoonEffects(IFiles files)
        {
            var r = New(files, 2);
            var g = r.g;
            var fl = OnFloor(r, 6);
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            r.Frames(1);
            // Ember Shard: elemental power hits
            var foe = fl.SpawnEnemy("scrap_brute", fl.player.pos + new Vec2(60, 0));
            r.Frames(2);
            foe.hp = foe.maxHp = 1e6f;
            foe.Wake();
            float before = foe.hp;
            g.Powers.Hit(fl, foe, 100f, Vec2.Right, 0f, 0f, false, "", "wind");
            float plain = before - foe.hp;
            Boons.Take(g, "ember_shard");
            before = foe.hp;
            g.Powers.Hit(fl, foe, 100f, Vec2.Right, 0f, 0f, false, "", "wind");
            float with = before - foe.hp;
            Rig.Check(with > plain * 1.1f, "Ember Shard: elemental hits land harder (" + plain + " -> " + with + ")");
            // Quickening Bone: faster after a kill
            Boons.Take(g, "quickening_bone");
            var weak = fl.SpawnEnemy("husk_shambler", fl.player.pos + new Vec2(-60, 0));
            r.Frames(2);
            weak.TakeDamage(1e7f, new HitInfo { team = "player" });
            r.Frames(2);
            Rig.Check(fl.player.boonHasteT > 0f, "Quickening Bone: a kill hastens you");
            // Leech Crown: an elite's death gives back health
            Boons.Take(g, "leech_crown");
            var elite = fl.SpawnEnemy("yard_raider", fl.player.pos + new Vec2(0, 60), true);
            r.Frames(2);
            g.P.hp = g.P.MaxHp() * 0.5f;
            float h0 = g.P.hp;
            elite.TakeDamage(1e8f, new HitInfo { team = "player" });
            r.Frames(2);
            Rig.Check(g.P.hp > h0, "Leech Crown: an elite's death heals");
            // Second Breath: once a floor
            Boons.Take(g, "second_breath");
            fl.player.invuln = 0f;
            fl.player.TakeDamage(1e6f, new HitInfo { team = "enemy" });
            Rig.Check(!fl.player.dead && g.P.hp >= 1f, "Second Breath: a killing blow leaves you standing");
            fl.player.invuln = 0f;
            fl.player.TakeDamage(1e6f, new HitInfo { team = "enemy" });
            Rig.Check(fl.player.dead, "but only once a floor");
            // Greed Sigil: richer, and the floors after it hold sturdier enemies
            var r2 = New(files, 3);
            var f2 = OnFloor(r2, 6);
            float hpMult = f2.Diff.enemyHp;
            Boons.Take(r2.g, "greed_sigil");
            r2.g.Run.BeginFloor(7);
            r2.g.LoadMap("floor");
            r2.Frames(3);
            var f3 = (Floor)r2.g.Map;
            float plainNext = Difficulty.ForFloor(7, 0, r2.g.P.level).enemyHp;
            Rig.Check(f3.Diff.enemyHp > plainNext * 1.1f, "Greed Sigil: the next floor's enemies are sturdier (" + plainNext + " -> " + f3.Diff.enemyHp + ")");
            Rig.Check(r2.g.P.St[Stat.Luck] > 0.2f, "and luck is up");
        }

        static void Reliquary(IFiles files)
        {
            var r = New(files, 4);
            var g = r.g;
            Floor fl = null;
            Prop altar = null;
            for (int seed = 1; seed < 80 && altar == null; seed++)
            {
                fl = OnFloor(r, 9, seed);
                foreach (var e in fl.entities) if (e is Prop p && p.kind == "boon_altar") altar = p;
            }
            Rig.Check(altar != null, "a vault sometimes keeps a reliquary");
            Rig.Check(altar.CanInteract(), "it can be used");
            int choices = g.Run.boonChoices;
            altar.Interact(fl.player);
            Rig.Check(g.Run.boonChoices == choices + 1, "it offers a boon");
            Rig.Check(!altar.CanInteract(), "once");
            altar.Interact(fl.player);
            Rig.Check(g.Run.boonChoices == choices + 1, "using it again gives nothing");
            Rig.Check(g.Art.HasProp("boon_altar") && g.Art.HasProp("boon_altar_spent"), "it has its art");
        }

        static void Endless(IFiles files)
        {
            var r = New(files, 5);
            var g = r.g;
            var D = g.Data;
            Rig.Check(!g.StartFloors().Contains(D.FloorCount + 1), "the Endless is closed at first");
            // the curves: harder with depth, and never past their cap
            var a = Difficulty.ForFloor(21, 0, 1);
            var b = Difficulty.ForFloor(40, 0, 1);
            var c = Difficulty.ForFloor(20 + Difficulty.EndlessCap, 0, 1);
            var z = Difficulty.ForFloor(20 + 10000, 0, 1);
            var top = Difficulty.ForFloor(20, 0, 1);
            Rig.Check(a.enemyHp > top.enemyHp && b.enemyHp > a.enemyHp && b.bossHp > a.bossHp, "each Endless floor is harder");
            Rig.Check(z.enemyHp == c.enemyHp && z.bossDamage == c.bossDamage && z.density == c.density, "and past its cap nothing grows any more");
            Rig.Check(c.enemyHp < 12f * top.enemyHp && c.density <= 2.2f && c.eliteChance <= 0.6f, "the caps are sane (" + c.enemyHp + " health, " + c.density + " density)");
            Rig.Check(!float.IsInfinity(z.enemyHp) && !float.IsNaN(z.bossHp), "no overflow, however deep");
            // floors past 20 are real floors from the rotation
            var seen = new HashSet<string>();
            for (int n = 21; n <= 35; n++)
            {
                var fd = D.Floor(n);
                Rig.Check(fd.n == n && fd.name.StartsWith("Endless " + (n - 20)) && D.biomes.ContainsKey(fd.biome) && D.bosses.ContainsKey(fd.boss), "Endless " + (n - 20) + " is a real floor (" + fd.name + ")");
                seen.Add(fd.boss);
            }
            Rig.Check(seen.Count == 15, "fifteen Endless floors bring fifteen different keepers (" + seen.Count + ")");
            Rig.Check(D.Floor(20).name == D.Floor(20).name && !D.IsEndless(20) && D.IsEndless(21), "floor 20 is still the last of the climb");
            // floor 20 beaten: the Endless opens
            g.P.highestFloor = 19;
            var fl = OnFloor(r, 20);
            KillKeeper(r, fl);
            Rig.Check(g.Flag("endless_unlocked"), "beating floor 20 opens the Endless");
            Rig.Check(g.StartFloors().Contains(21), "and the Old Arch offers it");
            for (int i = 0; i < 20; i++) { r.ClosePanels(); r.Frames(2); }
            g.NextFloor();
            r.Frames(2);
            var menu = g.Panel as MenuPanel;
            Rig.Check(menu != null && menu.buttons.Exists(x => x.label == "Into the Endless") && menu.buttons.Exists(x => x.label == "Climb out"), "the way out offers home or the Endless");
            menu.buttons.Find(x => x.label == "Into the Endless").act();
            r.WaitIdle();
            Rig.Check(g.Run != null && g.Run.floor == 21 && g.Map is Floor, "on into Endless 1");
            // a few Endless floors played through: keeper, exit, record, milestone
            int problems = g.ProblemCount;
            for (int n = 21; n <= 25; n++)
            {
                var ef = (Floor)g.Map;
                Rig.Check(ef.run.floor == n && ef.boss != null && ef.mods.active.Count >= 2, "Endless " + (n - 20) + ": a keeper and at least two modifiers");
                int money = g.P.Count("tallies");
                KillKeeper(r, ef);
                for (int i = 0; i < 20; i++) { r.ClosePanels(); r.Frames(2); }
                Rig.Check(ef.exitDoor != null && ef.Reachable(ef.TileOf(ef.player.pos)).Contains(ef.run.doorTile), "Endless " + (n - 20) + ": the exit is up and can be reached (door " + (ef.exitDoor != null) + ", tile " + ef.run.doorTile.x + "," + ef.run.doorTile.y + ", player " + ef.TileOf(ef.player.pos).x + "," + ef.TileOf(ef.player.pos).y + ", map " + (g.Map == ef) + ", " + ef.arenaState + ")");
                Rig.Check(g.P.endlessBest == n - 20 && g.P.highestFloor == 20, "the Endless keeps its own record (" + g.P.endlessBest + "), the climb's stays at 20");
                if ((n - 20) % D.boons.endlessEvery == 0) Rig.Check(g.P.Count("tallies") >= money + 200 * (n - 20), "a milestone pays out");
                if (n < 25)
                {
                    g.NextFloor();
                    r.WaitIdle();
                }
            }
            Rig.Check(g.ProblemCount == problems, "five Endless floors without an error (" + g.LastProblem + ")");
            g.SaveGame();
            var r2 = new Rig(files, 6, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.endlessBest == 5 && r2.g.Flag("endless_unlocked"), "the Endless record survives a save");
        }
    }
}
