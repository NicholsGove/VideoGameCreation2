// Tests for the world beyond the farm: the Farrow Road and Farrowgate, and the
// way they join the farm and each other.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class WorldTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("world: the farm's east track, the road and the town gate join up both ways, arriving at the matching edge", Connections);
            Add("world: the road is open from the farm to the town, the stream is crossed on the bridge and is solid elsewhere", RoadOpen);
            Add("world: the town's avenues are open from the gate to the square and every district's banner", TownOpen);
            Add("world: building, the farm tools and the workrooms stay at the farm; the road and town are safe and calm", FarmOnly);
            Add("world: travellers walk the road and talk; the gate guards keep their posts; signposts can be read", People);
            Add("world: the road and the town draw by day and by night without an error", Drawing);
            Add("town: every building has its art, stands on its own plot, keeps off the streets, and its door can be reached", Buildings);
            Add("town: every district has its buildings, each sign names the place, and windows light up after dark", Districts);
            return t;
        }

        static Rig Started(IFiles files, long seed)
        {
            var r = new Rig(files, seed);
            r.NewGame("Walker");
            r.ClosePanels();
            r.Frames(3);
            return r;
        }

        /// Put the player in a map's exit and let the walk to the next map finish.
        static void TakeExit(Rig r, string to)
        {
            var map = r.g.Map;
            MapExit exit = null;
            foreach (var x in map.exits) if (x.kind == to) exit = x;
            Rig.Check(exit != null, map.GetType().Name + " has a way to " + to);
            if (exit == null) return;
            map.player.pos = exit.area.Center;
            r.Frames(2);
            r.WaitIdle();
        }

        static void Connections(IFiles files)
        {
            var r = Started(files, 1);
            var g = r.g;
            Rig.Check(g.MapKind == "home" && g.AtFarm, "the game starts at the farm");
            TakeExit(r, "road");
            Rig.Check(g.MapKind == "road" && g.Map is Road && !g.AtFarm, "the east track leads onto the Farrow Road");
            Rig.Check(g.Map.player.pos.x < 4 * MapBase.T, "arriving at the road's west end");
            TakeExit(r, "town");
            Rig.Check(g.MapKind == "town" && g.Map is Town, "the road's north end leads to Farrowgate");
            var town = (Town)g.Map;
            Rig.Check(town.player.pos.y > (Town.H - 6) * MapBase.T && Math.Abs(town.player.pos.x - town.gateAt.x) < 24, "arriving just inside the south gate");
            TakeExit(r, "road");
            Rig.Check(g.MapKind == "road" && g.Map.player.pos.y < 4 * MapBase.T, "and back out of the gate onto the road's north end");
            TakeExit(r, "home");
            Rig.Check(g.MapKind == "home" && g.Map.player.pos.x > (Home.W - 5) * MapBase.T, "and back to the farm by its east hedge");
            Rig.Check(!g.InRegion && g.Run == null, "none of it is a dungeon run");
            Rig.Check(g.ProblemCount == 0, "no errors on the way (" + g.LastProblem + ")");
        }

        /// Whether a walk between points passes no wall.
        static bool Clear(MapBase map, Vec2 a, Vec2 b) => !map.physics.Ray(a, b, Collider.World, out _, out _);

        static void RoadOpen(IFiles files)
        {
            var r = Started(files, 2);
            r.g.WalkTo("road", "west");
            r.WaitIdle();
            var road = (Road)r.g.Map;
            int blocked = 0;
            for (int i = 1; i < road.route.Count; i++)
                if (!Clear(road, road.route[i - 1], road.route[i])) blocked++;
            Rig.Check(blocked == 0, "every stretch of the road is open (" + blocked + " blocked)");
            Rig.Check(!road.physics.Blocked(road.bridgeAt, 4f), "the bridge can be walked over");
            var off = road.bridgeAt + new Vec2(0, -4 * MapBase.T);
            int wet = 0;
            for (int y = 0; y < Road.H; y++)
                for (int x = 30; x < 50; x++)
                {
                    var c = road.TileCenter(x, y);
                    if (Math.Abs(c.y - road.bridgeAt.y) > 2 * MapBase.T && road.over[y * Road.W + x].x >= 0 && road.physics.Blocked(c, 2f)) wet++;
                }
            Rig.Check(wet > 10, "the stream is solid away from the bridge (" + wet + " cells)");
        }

        static void TownOpen(IFiles files)
        {
            var r = Started(files, 3);
            r.g.WalkTo("town", "south_gate");
            r.WaitIdle();
            var town = (Town)r.g.Map;
            var start = town.player.pos;
            var square = new Vec2((Town.MidX + 1) * MapBase.T, (Town.AvenueY + 4) * MapBase.T + 30);
            Rig.Check(Clear(town, start, square), "the main avenue is open from the gate to the square");
            Rig.Check(Clear(town, town.TileCenter(Town.MidX, Town.AvenueY), town.TileCenter(4, Town.AvenueY)), "the avenue west is open");
            Rig.Check(Clear(town, town.TileCenter(44, Town.AvenueY + 1), town.TileCenter(Town.W - 5, Town.AvenueY + 1)), "the avenue east of the square is open");
            Rig.Check(Clear(town, town.TileCenter(Town.MidX, 20), town.TileCenter(Town.MidX, 10)), "the avenue north to the Adventurers' Quarter is open");
            foreach (var d in Town.Districts)
            {
                int n = 0;
                foreach (var p in town.plots) if (p.district == d) n++;
                Rig.Check(n >= 2, d + " has its building plots (" + n + ")");
            }
            int signs = 0;
            foreach (var e in town.entities) if (e is Signpost) signs++;
            Rig.Check(signs >= 6, "the gate and every district have a sign to read (" + signs + ")");
        }

        static void FarmOnly(IFiles files)
        {
            var r = Started(files, 4);
            var g = r.g;
            Rig.Check(g.Map.player.Hotbar().Count == 5, "at the farm the hoe, can and seeds are on the bar");
            g.WalkTo("town", "south_gate");
            r.WaitIdle();
            Rig.Check(g.Map.player.Hotbar().Count == 2, "in town only the guns are");
            r.Press(Act.Build);
            Rig.Check(!g.Map.player.buildMode, "build mode does not open in town");
            Rig.Check(!g.Powers.SetPath("knight", "", out var why) && why.Contains("farm"), "farm-only work stays at the farm (" + why + ")");
            int foes = 0;
            r.Frames(120);
            foreach (var e in g.Map.entities) if (e is Enemy) foes++;
            Rig.Check(foes == 0, "nothing hostile walks the town");
            Rig.Check(g.Music.Category.StartsWith("farm") || g.Music.Category.StartsWith("town"), "the calm music plays, the town's own since Phase 8 (" + g.Music.Category + ")");
            g.SaveGame();
            var r2 = new Rig(files, 5, r.host);
            Rig.Check(r2.g.LoadGame(), "a save made in town loads");
        }

        static void People(IFiles files)
        {
            var r = Started(files, 6);
            var g = r.g;
            g.WalkTo("road", "west");
            r.WaitIdle();
            var walkers = new List<Traveller>();
            foreach (var e in g.Map.entities) if (e is Traveller t) walkers.Add(t);
            Rig.Check(walkers.Count >= 3, "there are people on the road (" + walkers.Count + ")");
            var before = new List<Vec2>();
            foreach (var w in walkers) before.Add(w.pos);
            g.Map.player.pos = new Vec2(-500, -500);           // out of everyone's way
            r.Frames(240);
            int moved = 0;
            for (int i = 0; i < walkers.Count; i++) if (walkers[i].pos.DistanceTo(before[i]) > 20f) moved++;
            Rig.Check(moved >= 2, "they walk the road (" + moved + " moved)");
            g.Map.player.pos = walkers[0].pos + new Vec2(10, 0);
            walkers[0].Interact(g.Map.player);
            Rig.Check(g.Hud.LastToast.StartsWith(walkers[0].name + ":"), "and talk when spoken to (" + g.Hud.LastToast + ")");
            Signpost sign = null;
            foreach (var e in g.Map.entities) if (e is Signpost s) { sign = s; break; }
            sign.Interact(g.Map.player);
            Rig.Check(g.Hud.LastToast == sign.Text, "a signpost reads out where things are");
            g.WalkTo("town", "south_gate");
            r.WaitIdle();
            var guards = new List<Traveller>();
            foreach (var e in g.Map.entities) if (e is Traveller t && t.name == "Gate guard") guards.Add(t);
            Rig.Check(guards.Count == 2, "two guards at the gate");
            var at = guards[0].pos;
            r.Frames(200);
            Rig.Check(guards[0].pos.DistanceTo(at) < 0.5f, "and they keep their post");
        }

        static Town InTown(Rig r)
        {
            r.g.WalkTo("town", "south_gate");
            r.WaitIdle();
            return (Town)r.g.Map;
        }

        static void Buildings(IFiles files)
        {
            var r = Started(files, 8);
            var town = InTown(r);
            // the new cottages and the bakery stand only once the town has built them (Phase 7: see EconomyTests)
            Rig.Check(town.buildings.Count == Town.Buildings.Length - Settlements.Needs.Count && Town.Buildings.Length >= 25, "all " + (Town.Buildings.Length - Settlements.Needs.Count) + " buildings stand, and the plot for the new ones is a building site");
            foreach (var key in Settlements.Needs.Keys) Rig.Check(!town.buildings.ContainsKey(key), key + " waits for the town to build it");
            foreach (var bd in Town.Buildings)
            {
                Rig.Check(r.g.Art.HasProp("bld_" + bd.id), bd.id + " has its art");
                var art = r.g.Art.Prop("bld_" + bd.id);
                Rig.Check(art.w == (bd.x1 - bd.x0 + 1) * 16 - 4, bd.id + "'s art is the width of its plot");
            }
            // no two plots overlap, and none sits on a street
            var plots = town.plots;
            int clash = 0, onStreet = 0;
            for (int i = 0; i < plots.Count; i++)
            {
                for (int j = i + 1; j < plots.Count; j++)
                    if (plots[i].x0 <= plots[j].x1 && plots[j].x0 <= plots[i].x1 && plots[i].y0 <= plots[j].y1 && plots[j].y0 <= plots[i].y1) clash++;
                for (int x = plots[i].x0; x <= plots[i].x1; x++)
                    for (int y = plots[i].y0; y <= plots[i].y1; y++)
                        if (town.over[y * Town.W + x].x >= 0) onStreet++;
            }
            Rig.Check(clash == 0, "no two plots overlap (" + clash + ")");
            Rig.Check(onStreet == 0, "no building stands on a street, square or field (" + onStreet + " cells)");
            // each door: open ground in front of it, and a way from there to the street
            int shut = 0;
            var names = new List<string>();
            foreach (var b in town.buildings.Values)
            {
                var front = b.DoorAt + new Vec2(0, 6);
                if (town.physics.Blocked(front, 3f)) { shut++; names.Add(b.key); }
            }
            Rig.Check(shut == 0, "every door has open ground in front (" + string.Join(", ", names) + ")");
            Rig.Check(r.g.ProblemCount == 0, "no errors (" + r.g.LastProblem + ")");
        }

        static void Districts(IFiles files)
        {
            var r = Started(files, 9);
            var g = r.g;
            var town = InTown(r);
            foreach (var d in Town.Districts)
            {
                int n = 0;
                foreach (var bd in Town.Buildings) if (bd.district == d) n++;
                Rig.Check(n >= 4, d + " has its buildings (" + n + ")");
            }
            foreach (var want in new[] { "guild", "blacksmith", "gunsmith", "tavern", "clinic", "post_office", "bank", "general_store", "market_hall", "town_hall", "stables", "fishing_hut", "library", "academy", "alchemist", "bounty", "carpenter", "tailor", "enchanter", "jeweller" })
                Rig.Check(town.buildings.ContainsKey(want), "the " + want + " is in town");
            // a house's door is answered while someone there is awake (Phase 4); a trade's while it is open
            var house = town.buildings["house_rose"];
            g.Map.player.pos = house.DoorAt + new Vec2(0, 8);
            g.W.time = 13f;
            r.Frames(2);
            Rig.Check(house.CanInteract() && house.Prompt() == "Knock", "standing at a house's door while its people are out, it can be knocked on");
            house.Interact(g.Map.player);
            Rig.Check(g.Map == town && g.Hud.LastToast.Contains("Rose House"), "nobody answers, and it names the place (" + g.Hud.LastToast + ")");
            g.W.time = 18f;
            r.Frames(2);
            Rig.Check(house.Prompt() == "Go in", "with the Ashdowns home, it opens");
            var smith = town.buildings["blacksmith"];
            g.Map.player.pos = smith.DoorAt + new Vec2(0, 8);
            g.W.time = 12f;
            r.Frames(2);
            Rig.Check(smith.CanInteract() && smith.Prompt() == "Go in", "standing at the smithy's door");
            smith.Interact(g.Map.player);
            r.WaitIdle();
            Rig.Check(g.Map is Interior room && room.key == "blacksmith", "it leads inside");
            var keeper = ((Interior)g.Map).Keeper();
            Rig.Check(keeper != null && keeper.visible, "the smith is at work");
            g.Map.player.pos = keeper.pos + new Vec2(0, 20);
            keeper.Interact(g.Map.player);
            Rig.Check(g.Panel is MenuPanel mp && mp.title == "The Anvil and Ember", "and the counter opens under its name");
            g.ClosePanel();
            g.WalkTo("town", "door:blacksmith");
            r.WaitIdle();
            town = (Town)g.Map;
            smith = town.buildings["blacksmith"];
            Rig.Check(g.Map.player.pos.DistanceTo(smith.DoorAt) < 20f, "walking out comes back to the smithy's step");
            g.Map.player.pos = smith.DoorAt + new Vec2(70, 4);
            r.Frames(2);
            Rig.Check(!smith.CanInteract(), "but not from further down the lane");
            g.W.time = 23f;
            r.Frames(3);
            Rig.Check(town.Darkness() > 0.35f, "at night the windows are lit (the lit frame is drawn)");
        }

        static void Drawing(IFiles files)
        {
            var r = Started(files, 7);
            var g = r.g;
            foreach (var kind in new[] { "road", "town" })
                foreach (float hour in new[] { 10f, 23f })
                {
                    g.W.time = hour;
                    g.WalkTo(kind, kind == "road" ? "west" : "south_gate");
                    r.WaitIdle();
                    r.Frames(10);
                    Rig.Check(g.ProblemCount == 0 && g.MapKind == kind, kind + " at " + hour + ":00 draws (" + g.LastProblem + ")");
                }
        }
    }
}
