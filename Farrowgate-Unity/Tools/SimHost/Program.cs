// Command line host for the game core.
//
//   dotnet run --project Tools/SimHost -- smoke          run the play-through
//   dotnet run --project Tools/SimHost -- shots <dir> [scale]   same, saving screenshots
//   dotnet run --project Tools/SimHost -- bench          time the simulation
//   dotnet run --project Tools/SimHost -- tests [name]   run the focused tests (optionally only those whose name contains the text)
//   dotnet run --project Tools/SimHost -- boss <floor or id> [dir] [seconds per phase]
//                                                        fight one boss with the test bot; with a dir, save a screenshot every 2.5 s
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Farrowgate.Host
{
    /// The same files the Unity build reads from StreamingAssets.
    sealed class DiskFiles : IFiles
    {
        readonly string root;
        public DiskFiles(string root) { this.root = root; }
        string P(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        public string Text(string path) => File.ReadAllText(P(path));
        public byte[] Bytes(string path) => File.ReadAllBytes(P(path));
        public bool Exists(string path) => File.Exists(P(path));
    }


    static class Program
    {
        static string FindRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string p = Path.Combine(dir.FullName, "Assets", "StreamingAssets", "fg");
                if (Directory.Exists(p)) return p;
                dir = dir.Parent;
            }
            string cwd = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "StreamingAssets", "fg");
            if (Directory.Exists(cwd)) return cwd;
            throw new DirectoryNotFoundException("Could not find Assets/StreamingAssets/fg");
        }

        static int Main(string[] args)
        {
            string mode = args.Length > 0 ? args[0] : "smoke";
            var files = new DiskFiles(FindRoot());
            var host = new TestSaveHost();
            var sw = Stopwatch.StartNew();
            var g = new Game(files, host);
            g.Rnd = new Rng(20260);
            Console.WriteLine("loaded data and art in " + sw.ElapsedMilliseconds + " ms");

            if (mode == "bench") return Bench(g, files);
            if (mode == "tests")
            {
                int bad = TestRunner.RunAll(files, AllTests.List(), Console.WriteLine, args.Length > 1 ? args[1] : null);
                Console.WriteLine("ran in " + sw.ElapsedMilliseconds + " ms");
                return bad == 0 ? 0 : 1;
            }

            if (mode == "boss") return Boss(g, files, args);
            if (mode == "bossseeds") return BossSeeds(g, files, args);
            if (mode == "ui") return UiShots(files, args.Length > 1 ? args[1] : "ui_shots");

            Action<string, Frame> shot = null;
            if (mode == "shots")
            {
                string dir = args.Length > 1 ? args[1] : "shots";
                int scale = args.Length > 2 ? int.Parse(args[2]) : 3;
                Directory.CreateDirectory(dir);
                var raster = new Raster(g.Art, files);
                shot = (name, frame) => Png.Save(Path.Combine(dir, name + ".png"), raster.Render(frame), frame.viewW, frame.viewH, scale);
            }
            var test = new SmokeTest(g, Console.WriteLine, shot);
            bool ok;
            try
            {
                ok = test.Run();
            }
            catch (Exception e)
            {
                Console.WriteLine("EXCEPTION after " + test.Checks + " checks:\n" + e);
                return 2;
            }
            Console.WriteLine("ran in " + sw.ElapsedMilliseconds + " ms");
            return ok ? 0 : 1;
        }

        /// Pictures of the progression menus and the HUD, for looking at.
        static int UiShots(IFiles files, string dir)
        {
            Directory.CreateDirectory(dir);
            var r = new Rig(files, 1234);
            var g = r.g;
            var raster = new Raster(g.Art, files);
            Action<string> shot = name => Png.Save(Path.Combine(dir, name + ".png"), raster.Render(r.frame), r.frame.viewW, r.frame.viewH, 2);
            r.NewGame("Nichols");
            var P = g.P;
            P.AddGear(g.Drops.Make("shotgun_pump", 12, DropSource.Boss));
            int k = 0;
            foreach (var id in g.Data.sets["muster_captain"].pieces)
            {
                var inst = P.NewGear(id, (Rank)(3 + k++));
                P.AddGear(inst);
                P.EquipGear(inst);
            }
            P.AddGear(P.NewGear("charm_horseshoe", Rank.B));
            P.AddGear(P.NewGear("sexton_chest", Rank.SSS));
            P.AddGear(P.NewGear("silkstep_helm", Rank.EX));
            P.AddGear(P.NewGear("crowkeeper_legs", Rank.F));
            while (P.level < 30) P.AddXp(Levels.XpFor(P.level, 0) - P.xp);
            P.choices = 1;
            g.OpenPanel("inventory");
            r.Frames(3);
            shot("01_pack");
            for (int i = 0; i < 9; i++) { r.input.Press(Act.UiDown); r.Frames(1); r.input.Release(Act.UiDown); r.Frames(1); }
            shot("02_pack_armor");
            g.ClosePanel();
            g.OpenPanelObject(new AbilityChoicePanel());
            r.Frames(3);
            shot("03_cards_level30");
            ((AbilityChoicePanel)g.Panel).Pick(0);
            // far along: four cards and the high ranks
            P.tier = 2;
            P.level = 76;
            P.rerolls = 2;
            foreach (var id in new[] { "open_vein", "reapers_due", "farmhands_arm", "blink", "berserk", "keen_eye", "tin_wasp", "rootglass_skin" }) P.abilities[id] = 1;
            P.abilitySlots[0] = "blink";
            P.abilitySlots[1] = "berserk";
            g.Changed();
            for (int tries = 0; tries < 300; tries++)
            {
                P.choices = 1;
                P.offerRedraws = tries;
                bool high = false;
                foreach (var a in g.Abilities.Offer()) if (a.rank >= Rank.SSS) high = true;
                if (high) break;
            }
            g.OpenPanelObject(new AbilityChoicePanel());
            r.Frames(20);
            shot("04_cards_prestige");
            g.ClosePanel();
            P.choices = 0;
            g.OpenPanelObject(new AbilitiesPanel());
            r.Frames(3);
            shot("05_abilities");
            g.ClosePanel();
            P.tier = 3;
            P.masteryEarned = 14;
            P.mastery["might"] = 5;
            P.mastery["fortune"] = 3;
            g.OpenPanelObject(new MasteryPanel());
            r.Frames(3);
            shot("06_mastery");
            g.ClosePanel();
            P.tier = 1;
            P.level = 42;
            var fl = LoopTests.EnterFloor(r, 2);
            var pl = fl.player;
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            fl.Flush();
            pl.Teleport(fl.TileCenter(55, 60));
            for (int i = 0; i < 6; i++) g.Drops.Spawn(fl, P.NewGear(i % 2 == 0 ? "sexton_chest" : "shotgun_pump", (Rank)(i * 2 > 9 ? 9 : i * 2)), pl.pos + new Vec2(-90 + i * 34, -40));
            var foe = fl.SpawnEnemy("husk_shambler", pl.pos + new Vec2(60, 10), false, false, true);
            fl.Flush();
            fl.statuses.Apply(foe, StatusKind.Bleed, 30f, 3);
            fl.statuses.Apply(foe, StatusKind.Burn, 30f);
            g.Abilities.bulwarkT = 5f;
            g.Abilities.berserkT = 5f;
            g.Abilities.cd[0] = 4f;
            g.Abilities.cdTotal[0] = 9f;
            r.Frames(50);
            shot("07_hud_floor");
            Console.WriteLine("saved 7 pictures to " + dir + "; problems: " + g.ProblemCount + " " + g.LastProblem);
            return 0;
        }

        static int Boss(Game g, IFiles files, string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("usage: boss <floor or id> [dir or -] [seconds per phase] [seed]");
                return 2;
            }
            int floor;
            if (!int.TryParse(args[1], out floor))
            {
                floor = 0;
                foreach (var fd in g.Data.floors)
                    if (fd.boss == args[1]) floor = fd.n;
                if (floor == 0)
                {
                    Console.WriteLine("no floor has the boss '" + args[1] + "'");
                    return 2;
                }
            }
            string dir = args.Length > 2 && args[2] != "-" ? args[2] : null;
            long seed = args.Length > 4 ? long.Parse(args[4]) : 900;
            float seconds = args.Length > 3 ? float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 12f;
            Action<string, Rig> shot = null;
            if (dir != null)
            {
                Directory.CreateDirectory(dir);
                Raster raster = null;
                shot = (name, rig) =>
                {
                    // the fight runs in its own game, with its own art (and its own baked character sheets)
                    if (raster == null) raster = new Raster(rig.g.Art, files);
                    Png.Save(Path.Combine(dir, name + ".png"), raster.Render(rig.frame), rig.frame.viewW, rig.frame.viewH, 2);
                };
            }
            try
            {
                var rep = BossTests.Fight(files, floor, seconds, shot, seed);
                foreach (var l in rep.lines) Console.WriteLine(l);
                Console.WriteLine("== BOSS OK ==");
                return 0;
            }
            catch (TestFailed e)
            {
                Console.WriteLine("FAIL: " + e.Message);
                return 1;
            }
            catch (Exception e)
            {
                Console.WriteLine("CRASH: " + e);
                return 2;
            }
        }

        /// The same fight over many seeds: mean and worst damage per second in each phase.
        static int BossSeeds(Game g, IFiles files, string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("usage: bossseeds <floor or id> [how many] [seconds per phase]");
                return 2;
            }
            int floor;
            if (!int.TryParse(args[1], out floor))
            {
                floor = 0;
                foreach (var fd in g.Data.floors)
                    if (fd.boss == args[1]) floor = fd.n;
                if (floor == 0)
                {
                    Console.WriteLine("no floor has the boss '" + args[1] + "'");
                    return 2;
                }
            }
            int n = args.Length > 2 ? int.Parse(args[2]) : 12;
            float seconds = args.Length > 3 ? float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 14f;
            var sum = new List<float>();
            var worst = new List<float>();
            int failed = 0, notByBot = 0;
            for (int i = 0; i < n; i++)
            {
                try
                {
                    var rep = BossTests.Fight(files, floor, seconds, null, 900 + i * 37);
                    for (int k = 0; k < rep.dpsTaken.Count; k++)
                    {
                        if (sum.Count <= k) { sum.Add(0f); worst.Add(0f); }
                        sum[k] += rep.dpsTaken[k];
                        worst[k] = Math.Max(worst[k], rep.dpsTaken[k]);
                    }
                    if (!rep.killedByBot) notByBot++;
                }
                catch (TestFailed e)
                {
                    failed++;
                    Console.WriteLine("seed " + (900 + i * 37) + " FAIL: " + e.Message);
                }
            }
            var parts = new List<string>();
            for (int k = 0; k < sum.Count; k++)
                parts.Add("phase " + (k + 1) + ": mean " + (sum[k] / Math.Max(1, n - failed)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " worst " + worst[k].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            Console.WriteLine(n + " seeds, " + failed + " failed, " + notByBot + " not finished by the bot; " + string.Join("; ", parts));
            return failed == 0 ? 0 : 1;
        }

        /// How long a tick and a frame take, in the busiest place (the Windbreak).
        static int Bench(Game g, IFiles files)
        {
            g.SfxEnabled = false;
            g.NewGame("Bench", g.DefaultLook());
            g.LoadMap("region");
            var frame = new Frame(g.Art);
            var input = new InputState { usingGamepad = true };
            g.P.hp = 1e9f;
            for (int i = 0; i < 120; i++) { g.StepTick(input); g.BuildFrame(frame, 480, 270); }
            var sw = Stopwatch.StartNew();
            const int n = 1200;
            long quads = 0;
            for (int i = 0; i < n; i++)
            {
                input.move = new Vec2(MathF.Cos(i * 0.01f), -0.6f);
                g.StepTick(input);
                g.BuildFrame(frame, 480, 270);
                quads += frame.world.quads.Count + frame.lights.quads.Count + frame.ui.quads.Count;
            }
            double ms = sw.Elapsed.TotalMilliseconds / n;
            Console.WriteLine("tick + frame: " + ms.ToString("0.000") + " ms, " + (quads / n) + " quads a frame, " + g.Map.entities.Count + " entities");
            return 0;
        }
    }
}
