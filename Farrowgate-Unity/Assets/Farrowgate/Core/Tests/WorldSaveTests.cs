// Tests for Phase 8: a save resumes where it was taken (the farm, the road,
// Farrowgate and its rooms, the forest, the capital; a floor at the farm, as
// ever), with the world as it was; each place's music; what a tick and a
// frame of each place cost, and what a save weighs; and a long walk through
// the whole world, saving as it goes.
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Farrowgate
{
    public static class WorldSaveTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("resume: a save taken on the road, in town, in a room, in the forest or the capital resumes there, on the spot; a floor's at the farm", Places);
            Add("resume: a place gone or closed resumes at the farm, a blocked spot at the map's way in, an old save at the farm; walking saves", Guards);
            Add("resume: the day, the shelves, the projects, the people and the requests are as they were", State);
            Add("music: Farrowgate, the forest and the capital have their own; a room plays its settlement's; the road and the farm keep theirs", Music);
            Add("perf: a tick and a frame of each place at its busiest stay within budget; saves stay small and quick; caches stay bounded", Perf);
            Add("soak: a walk through the whole world by day and night, in and out of doors, saving all the way, without an error", Soak);
            return t;
        }

        static Rig Start(IFiles files, long seed, float hour = 12f)
        {
            var r = new Rig(files, seed);
            r.NewGame("Wayfarer");
            r.ClosePanels();
            r.Frames(3);
            r.g.W.time = hour;
            return r;
        }

        static void Go(Rig r, string kind, string arrive)
        {
            r.g.WalkTo(kind, arrive);
            r.WaitIdle();
            r.ClosePanels();
        }

        /// Save, then start the game again from that save as a player would ("Continue").
        static Rig Again(Rig r, long seed)
        {
            r.g.SaveGame();
            var r2 = new Rig(r.files, seed, r.host);
            r2.g.ContinueGame();
            r2.Frames(2);
            r2.ClosePanels();
            return r2;
        }

        /// A clear spot near the middle of the map, away from where the map lets the player in.
        static Vec2 Spot(MapBase m, Vec2 near)
        {
            var paths = new PathGrid(m);
            return m.TileCenter(paths.Nearest(m.TileOf(near)));
        }

        static void Places(IFiles files)
        {
            var r = Start(files, 21);
            var g = r.g;
            g.SetFlag(Forest.AccessFlag);
            var places = new List<(string kind, string arrive, Func<MapBase, Vec2> at)>
            {
                ("home", "farm_east", m => m.TileCenter(20, 14)),
                ("road", "west", m => m.TileCenter(30, 12)),
                ("town", "south_gate", m => m.TileCenter(57, 30)),
                ("interior:tavern", "door", m => m.TileCenter(9, 7)),
                ("forest", "south", m => m.TileCenter(Forest.PathX(40) + 1, 40)),
                ("capital", "gate", m => m.TileCenter(Capital.MidX, 40)),
            };
            long seed = 22;
            foreach (var (kind, arrive, at) in places)
            {
                g.W.time = 12f;
                if (kind.StartsWith("interior:"))
                {
                    Go(r, "town", "south_gate");
                    var b = ((Town)g.Map).buildings[kind.Substring(9)];
                    g.Map.player.pos = b.DoorAt + new Vec2(0, 8);
                    b.Interact(g.Map.player);
                    r.WaitIdle();
                    r.ClosePanels();
                }
                else Go(r, kind, arrive);
                Rig.Check(g.MapKind == kind, "walked to " + kind + " (" + g.MapKind + ")");
                var spot = Spot(g.Map, at(g.Map));
                g.Map.player.pos = spot;
                var r2 = Again(r, seed++);
                Rig.Check(r2.g.MapKind == kind, "a save taken in " + kind + " resumes there (" + r2.g.MapKind + ")");
                Rig.Check(r2.g.Map.player.pos.DistanceTo(spot) < 1f, "on the same spot (" + r2.g.Map.player.pos + " for " + spot + ")");
                Rig.Check(r2.g.ProblemCount == 0, "without an error (" + r2.g.LastProblem + ")");
            }
            // a floor of the Cuttings: the run is not saved, so the save resumes at the farm
            g.Run = new RunState(1, 2);
            g.Run.BeginFloor(2);
            g.LoadMap("floor");
            r.Frames(2);
            var r3 = Again(r, 40);
            Rig.Check(r3.g.MapKind == "home" && r3.g.Run == null, "a save taken on a floor resumes at the farm, as it always has");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Guards(IFiles files)
        {
            var r = Start(files, 23);
            var g = r.g;
            // walking saves: a quit straight after arriving resumes where you arrived
            int before = r.g.SavesWritten;
            Go(r, "town", "south_gate");
            r.Frames(120);
            Rig.Check(r.g.SavesWritten > before, "walking into town saves the game");
            var raw = Save.WorldFromJson(SaveFile.Unwrap(r.host.save, out _).Obj("w"));
            Rig.Check(raw.place == "town", "and the save knows it was in town (" + raw.place + ")");
            // a spot something now stands on: the map's own way in
            Go(r, "town", "south_gate");
            var town = (Town)g.Map;
            g.SaveGame();
            var b = town.buildings["general_store"];
            var inWall = b.pos + new Vec2(0, -20);
            var rb = new Rig(files, 24, r.host);
            rb.g.LoadGame();
            rb.g.W.place = "town";
            rb.g.W.px = inWall.x;
            rb.g.W.py = inWall.y;
            rb.g.SaveGame();
            var r2 = new Rig(files, 25, r.host);
            r2.g.ContinueGame();
            r2.Frames(2);
            Rig.Check(r2.g.MapKind == "town" && r2.g.Map.player.pos.DistanceTo(inWall) > 8f && !r2.g.Map.physics.Blocked(r2.g.Map.player.pos, 4f), "a spot inside a wall resumes at the town's way in instead");
            // places that are gone or shut
            void Resumes(string place, string expect, string what)
            {
                var rx = new Rig(files, 26, r.host);
                rx.g.LoadGame();
                rx.g.W.place = place;
                Rig.Check(rx.g.ResumeKind() == expect, what + " (" + rx.g.ResumeKind() + ")");
            }
            Resumes("interior:nowhere", "home", "a room that is not there resumes at the farm");
            Resumes("interior:bakery", "home", "the bakery before it is built resumes at the farm");
            Resumes("capital", "home", "the capital without leave to enter resumes at the farm");
            Resumes("interior:palace", "home", "the palace while it is shut resumes at the farm");
            Resumes("floor", "home", "anything else resumes at the farm");
            Resumes("", "home", "and so does a save from before saves knew where they were");
            // an old save with no place at all
            var old = SaveFile.Unwrap(r.host.save, out _);
            var ow = old.Obj("w");
            ow.Remove("place"); ow.Remove("px"); ow.Remove("py");
            r.host.save = SaveFile.Wrap(old);
            var r4 = new Rig(files, 27, r.host);
            r4.g.ContinueGame();
            r4.Frames(2);
            Rig.Check(r4.g.MapKind == "home" && r4.g.ProblemCount == 0, "an older save loads at the farm, as before");
            Rig.Check(g.ProblemCount == 0 && r2.g.ProblemCount == 0, "no errors (" + g.LastProblem + r2.g.LastProblem + ")");
        }

        static void State(IFiles files)
        {
            var r = Start(files, 31, 15.5f);
            var g = r.g;
            var P = g.P;
            P.tallies = 5000;
            var shop = new ShopPanel("general", "shop") { g = g };
            for (int k = 0; k < 5; k++) shop.Trade(shop.IndexOf("seed_potato"), 1);
            int left = shop.Left(shop.IndexOf("seed_potato"));
            P.AddItem("wood", 10);
            Development.Give(g, Development.Def(g, "market"), out _);
            g.NpcMemory("hob").points = 5;
            g.NpcMemory("bram").stepActive = true;
            Go(r, "town", "south_gate");
            g.W.time = 15.5f;
            r.Frames(5);
            var r2 = Again(r, 32);
            var g2 = r2.g;
            Rig.Check(Math.Abs(g2.W.time - g.W.time) < 0.05f && g2.W.day == g.W.day, "the day and the hour are as they were (" + g2.W.time.ToString("0.00") + ")");
            Rig.Check(new ShopPanel("general", "shop") { g = g2 }.Left(new ShopPanel("general", "shop") { g = g2 }.IndexOf("seed_potato")) == left, "the shelves are as they were");
            Rig.Check(Development.Given(g2, Development.Def(g2, "market"), "wood") == Development.Given(g, Development.Def(g, "market"), "wood"), "what was given to the town is kept");
            Rig.Check(g2.NpcMemory("hob").points == 5 && g2.NpcMemory("bram").stepActive, "trust and requests are kept");
            // the townsfolk are where the hour has them, as if the player had never left
            var t2 = (Town)g2.Map;
            int placed = 0, out_ = 0;
            foreach (var p in t2.people)
            {
                if (p.removed) continue;
                placed++;
                if (!p.inside && t2.physics.Blocked(p.pos, 3f)) out_++;
            }
            Rig.Check(placed > 20 && out_ == 0, "the townsfolk are about their day, none caught in a wall (" + placed + ")");
            Rig.Check(r2.g.ProblemCount == 0, "no errors (" + r2.g.LastProblem + ")");
        }

        static void Music(IFiles files)
        {
            var r = Start(files, 41);
            var g = r.g;
            var M = g.Music;
            g.SetFlag(Forest.AccessFlag);
            void At(string kind, string arrive, float hour, string want, string what)
            {
                g.W.time = hour;
                Go(r, kind, arrive);
                g.W.time = hour;
                r.Frames(3);
                Rig.Check(M.Category == want && M.Track != "", what + " (" + M.Category + ", " + M.Track + ")");
            }
            At("home", "farm_east", 10f, "farm_day", "the farm by day keeps its music");
            At("road", "west", 10f, "farm_day", "and so does the road");
            At("town", "south_gate", 10f, "town_day", "Farrowgate by day has its market tune");
            At("town", "south_gate", 22f, "town_night", "and its own at night");
            At("forest", "south", 10f, "forest_day", "the forest by day has birdsong");
            At("forest", "south", 22f, "farm_night", "and the crickets at night");
            At("capital", "gate", 10f, "capital_day", "the capital has its fanfare");
            At("capital", "gate", 22f, "town_night", "and is quiet at night");
            g.W.time = 20.5f;
            Go(r, "town", "south_gate");
            var b = ((Town)g.Map).buildings["tavern"];
            g.Map.player.pos = b.DoorAt + new Vec2(0, 8);
            b.Interact(g.Map.player);
            r.WaitIdle();
            r.ClosePanels();
            g.W.time = 21f;
            r.Frames(3);
            Rig.Check(g.Map is Interior && M.Category == "town_night", "the tavern plays Farrowgate's evening (" + M.Category + ")");
            foreach (var c in new[] { "town_day", "town_night", "forest_day", "capital_day" })
                Rig.Check(g.Data.music.categories.ContainsKey(c), "the music data names " + c);
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static double TickMs(Rig r, int n)
        {
            var input = new InputState();
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) r.g.StepTick(input);
            return sw.Elapsed.TotalMilliseconds / n;
        }

        static double FrameMs(Rig r, int n)
        {
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) r.g.BuildFrame(r.frame, Rig.ViewW, Rig.ViewH);
            return sw.Elapsed.TotalMilliseconds / n;
        }

        static void Perf(IFiles files)
        {
            var r = Start(files, 51);
            var g = r.g;
            g.SetFlag(Forest.AccessFlag);
            // everything built, so the town is at its fullest
            foreach (var p in g.Data.services.projects) { g.W.town.projects.Add(p.id); g.SetFlag(Development.Flag(p.id)); }
            g.W.town.projects.Remove("forest");          // and the forest's beasts abroad
            g.W.town.beasts = 0;
            var cases = new List<(string kind, string arrive, float hour)>
            {
                ("town", "south_gate", 17.95f), ("capital", "gate", 17.95f), ("forest", "south", 21.5f), ("road", "west", 12f), ("home", "farm_east", 12f),
            };
            var report = new List<string>();
            foreach (var (kind, arrive, hour) in cases)
            {
                g.W.time = hour;
                Go(r, kind, arrive);
                g.W.time = hour;
                r.Frames(30);
                TickMs(r, 30);
                double tick = TickMs(r, 300), frame = FrameMs(r, 120);
                g.P.hp = g.P.MaxHp();
                report.Add(kind + " tick " + tick.ToString("0.000") + " ms, frame " + frame.ToString("0.000") + " ms");
                Rig.Check(tick < 2.0, kind + " at " + hour + ":00: a tick costs " + tick.ToString("0.00") + " ms");
                Rig.Check(frame < 4.0, kind + " at " + hour + ":00: building a frame costs " + frame.ToString("0.00") + " ms");
            }
            // building each map (behind the walk's fade): quick enough not to be felt
            foreach (var kind in new[] { "town", "capital", "forest", "road", "home", "interior:tavern" })
            {
                g.LoadMap(kind);
                var bw = Stopwatch.StartNew();
                for (int i = 0; i < 5; i++) g.LoadMap(kind);
                double ms = bw.Elapsed.TotalMilliseconds / 5;
                report.Add(kind + " built in " + ms.ToString("0.0") + " ms");
                Rig.Check(ms < 150.0, kind + " is built in " + ms.ToString("0.0") + " ms");
            }
            // a room at its busiest (the tavern of an evening)
            g.W.time = 20f;
            Go(r, "town", "south_gate");
            var b = ((Town)g.Map).buildings["tavern"];
            g.Map.player.pos = b.DoorAt + new Vec2(0, 8);
            b.Interact(g.Map.player);
            r.WaitIdle();
            r.ClosePanels();
            r.Frames(30);
            double rt = TickMs(r, 300), rf = FrameMs(r, 120);
            report.Add("tavern tick " + rt.ToString("0.000") + " ms, frame " + rf.ToString("0.000") + " ms");
            Rig.Check(rt < 2.0 && rf < 4.0, "the tavern of an evening: tick " + rt.ToString("0.00") + " ms, frame " + rf.ToString("0.00") + " ms");
            // the save: a busy one is small, and quick to write and to read
            g.P.tallies = 999999;
            for (int d = 0; d < 40; d++)
            {
                foreach (var kv in g.Data.shop)
                    foreach (var e in kv.Value.buy)
                        if (Economy.Limited(kv.Value, e)) Economy.Bought(g, kv.Key, e);
                Economy.Sold(g, "market", "potato", 50);
                g.AdvanceDay();
            }
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) g.SaveGame();
            double saveMs = sw.Elapsed.TotalMilliseconds / 10;
            int bytes = r.host.save.Length;
            sw.Restart();
            var r2 = new Rig(files, 52, r.host);
            r2.g.LoadGame();
            double loadMs = sw.Elapsed.TotalMilliseconds;
            report.Add("save " + bytes + " bytes, written in " + saveMs.ToString("0.0") + " ms, read in " + loadMs.ToString("0.0") + " ms");
            Rig.Check(bytes < 400000, "forty busy days later the save is " + (bytes / 1024) + " KB");
            Rig.Check(saveMs < 60.0 && loadMs < 400.0, "written in " + saveMs.ToString("0.0") + " ms and read in " + loadMs.ToString("0.0") + " ms");
            Rig.Check(g.W.town.sold.Count < 400 && g.W.town.glut.Count < 50, "the stock book and the gluts stay small (" + g.W.town.sold.Count + ", " + g.W.town.glut.Count + ")");
            // the path-finder's memory is bounded however long the player stays
            var town = new Town(g);
            for (int i = 0; i < PathGrid.CacheLimit + 50; i++)
                town.Paths.Tiles(town.Paths.Nearest(new Vec2i(3 + i % 60, 10)), town.Paths.Nearest(new Vec2i(3 + (i * 7) % 60, 30 + i % 20)));
            Rig.Check(town.Paths.CacheCount <= PathGrid.CacheLimit, "the path cache stays within " + PathGrid.CacheLimit + " routes (" + town.Paths.CacheCount + ")");
            foreach (var line in report) r.host.Log("perf: " + line);
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Soak(IFiles files)
        {
            var r = Start(files, 61, 6f);
            var g = r.g;
            g.SetFlag(Forest.AccessFlag);
            var route = new[]
            {
                ("road", "west"), ("town", "south_gate"), ("interior:general_store", ""), ("town", "door:general_store"), ("forest", "south"),
                ("capital", "gate"), ("interior:auction", ""), ("capital", "door:auction"), ("forest", "capital"), ("town", "north_gate"),
                ("interior:tavern", ""), ("town", "door:tavern"), ("road", "north"), ("home", "farm_east"),
            };
            int saves = g.SavesWritten;
            for (int lap = 0; lap < 3; lap++)
            {
                foreach (var (kind, arrive) in route)
                {
                    g.W.time = Mth.Fmod(6f + lap * 7.5f + Array.IndexOf(route, (kind, arrive)) * 0.6f, 24f);
                    if (kind.StartsWith("interior:"))
                    {
                        string key = kind.Substring(9);
                        var m = (SettlementMap)g.Map;
                        if (!Interior.CanEnter(g, key, out _)) continue;
                        g.Map.player.pos = m.buildings[key].DoorAt + new Vec2(0, 8);
                        m.buildings[key].Interact(g.Map.player);
                        r.WaitIdle();
                        r.ClosePanels();
                    }
                    else if (g.MapKind.StartsWith("interior:") && !arrive.StartsWith("door:")) continue;
                    else Go(r, kind, arrive);
                    g.P.hp = g.P.MaxHp();
                    r.Frames(90);
                    Rig.Check(g.ProblemCount == 0, "lap " + lap + ": " + g.MapKind + " at " + g.W.time.ToString("0.0") + " without an error (" + g.LastProblem + ")");
                }
                g.AdvanceDay();
            }
            Rig.Check(g.SavesWritten > saves + 20, "the walk was saved along the way (" + (g.SavesWritten - saves) + " saves)");
            var r2 = Again(r, 62);
            Rig.Check(r2.g.MapKind == g.MapKind && r2.g.ProblemCount == 0, "and resumes where it ended (" + r2.g.MapKind + ")");
        }
    }
}
