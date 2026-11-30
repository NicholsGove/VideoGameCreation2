// Tests for the way north: Farrowgate's north gate, the Northern Forest, and
// the Golden Gates with their guards and the gatekeeper's request, Prove Your
// Worth, through to the gates swinging open for good.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class GateTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("forest: Farrowgate's north gate and the forest join both ways; the farm, the road, the town and the forest are one walk", Connections);
            Add("forest: the trail is open from the town to the gates, the stream is crossed on the bridge, the glade and cave are reached on foot", Ways);
            Add("forest: it draws by day and night, the animals keep their distance, forage grows back daily and the chests are found once, all saved", Living);
            Add("gates: the gatekeeper stops the player, sets the request, refuses it until every deed is done, and the writ comes from the Deputy Mayor", ProveYourWorth);
            Add("gates: done, the gates swing open where they can be seen and stay open after a reload; the guards keep their posts", Opening);
            return t;
        }

        static Rig Start(IFiles files, long seed, float hour = 12f)
        {
            var r = new Rig(files, seed);
            r.NewGame("Pathfinder");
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

        /// Walk off a map through its exit to `kind`, as the player would.
        static void Through(Rig r, string kind)
        {
            MapExit x = null;
            foreach (var e in r.g.Map.exits) if (e.kind == kind) x = e;
            Rig.Check(x != null, r.g.MapKind + " has a way to " + kind);
            r.g.Map.player.pos = new Vec2(x.area.x + x.area.w * 0.5f, x.area.y + x.area.h * 0.5f);
            r.Frames(2);
            r.WaitIdle();
            r.ClosePanels();
        }

        static void Connections(IFiles files)
        {
            var r = Start(files, 1);
            var g = r.g;
            Rig.Check(g.MapKind == "home", "the day starts on the farm");
            Through(r, "road");
            Rig.Check(g.MapKind == "road", "out of the farm's east hedge onto the Farrow Road");
            Through(r, "town");
            Rig.Check(g.MapKind == "town", "up the road into Farrowgate by its south gate");
            Through(r, "forest");
            Rig.Check(g.Map is Forest, "out of the town's north gate into the Northern Forest");
            var f = (Forest)g.Map;
            Rig.Check(g.Map.player.pos.y > (Forest.H - 6) * MapBase.T, "arriving at the forest's south end");
            Through(r, "town");
            Rig.Check(g.Map is Town && g.Map.player.pos.y < 6 * MapBase.T, "and back into town at its north gate");
            Rig.Check(!g.Map.physics.Blocked(g.Map.player.pos, 6f), "standing on open ground inside the gate");
            Through(r, "road");
            Through(r, "home");
            Rig.Check(g.MapKind == "home", "and all the way home");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Ways(IFiles files)
        {
            var r = Start(files, 2);
            var g = r.g;
            Go(r, "forest", "south");
            var f = (Forest)g.Map;
            var start = g.Map.player.pos;
            var court = f.gateAt + new Vec2(0, 44);
            Rig.Check(f.Paths.Find(start, court) != null, "the trail leads from the south end to the court before the gates");
            Rig.Check(f.physics.Blocked(f.gateAt + new Vec2(0, -6), 6f), "the gates are shut");
            Rig.Check(f.physics.Blocked(new Vec2(4 * MapBase.T, (Forest.WallRow - 2) * MapBase.T), 4f), "the marble wall runs the width of the forest");
            // the stream: solid but for the bridge
            int open = 0, solid = 0;
            for (int x = 2; x < Forest.W - 2; x++)
            {
                var c = f.TileCenter(x, Forest.StreamY(x));
                if (f.physics.Blocked(c, 3f)) solid++; else open++;
            }
            Rig.Check(open >= 1 && open <= 3 && solid > 30, "the stream is crossed only at the bridge (" + open + " open, " + solid + " solid)");
            foreach (var ch in f.chests) Rig.Check(f.Paths.Find(start, ch.pos + new Vec2(0, 14)) != null, ch.key + " is reached on foot");
            foreach (var fs in f.forage) Rig.Check(f.Paths.Find(start, fs.pos + new Vec2(0, 12)) != null, fs.key + " is reached on foot");
            Rig.Check(r.Count<Enemy>() == 0 && !g.InRegion, "the forest is calm: nothing hostile");
            Rig.Check(!g.AtFarm, "it is not the farm (no building, no farm tools)");
        }

        static void Living(IFiles files)
        {
            var r = Start(files, 3);
            var g = r.g;
            foreach (float hour in new[] { 10f, 23f })
            {
                g.W.time = hour;
                Go(r, "forest", "south");
                r.Frames(20);
                Rig.Check(g.ProblemCount == 0, "the forest draws at " + hour + ":00 (" + g.LastProblem + ")");
            }
            var f = (Forest)g.Map;
            g.W.time = 11f;
            // a deer keeps its distance
            Critter deer = null;
            foreach (var c in f.critters) if (c.kind == "deer") { deer = c; break; }
            g.Map.player.pos = deer.pos + new Vec2(30, 0);
            float before = deer.pos.DistanceTo(g.Map.player.pos);
            r.Frames(40);
            Rig.Check(deer.pos.DistanceTo(g.Map.player.pos) > before + 10f, "a deer moves away from the player");
            Critter bird = null;
            foreach (var c in f.critters) if (c.kind == "bird") { bird = c; break; }
            float bx = bird.pos.x;
            r.Frames(30);
            Rig.Check(bird.pos.x > bx, "birds fly over");
            // forage: once a day
            var spot = f.forage[0];
            int had = g.P.Total(spot.item);
            g.Map.player.pos = spot.pos + new Vec2(0, 10);
            Rig.Check(spot.CanInteract(), "something to gather");
            spot.Interact(g.Map.player);
            Rig.Check(g.P.Total(spot.item) > had && spot.Picked && !spot.CanInteract(), "it is gathered, and not again today");
            g.AdvanceDay();
            Rig.Check(!spot.Picked, "it grows back by the next day");
            spot.Interact(g.Map.player);
            // chests: once
            var chest = f.chests[0];
            int money = g.P.tallies;
            chest.Interact(g.Map.player);
            Rig.Check(chest.Found && g.P.tallies > money && !chest.CanInteract(), "a hidden chest is found and emptied once");
            g.SaveGame();
            var r2 = new Rig(files, 4, r.host);
            Rig.Check(r2.g.LoadGame(), "the save loads");
            r2.g.W.time = 11f;
            Go(r2, "forest", "south");
            var f2 = (Forest)r2.g.Map;
            Rig.Check(f2.chests[0].Found, "the chest stays found after a reload");
            Rig.Check(f2.forage[0].Picked, "and today's gathering is remembered");
        }

        static Npc Keeper(Rig r) => ((Forest)r.g.Map).gatekeeper;

        static void ProveYourWorth(IFiles files)
        {
            var r = Start(files, 5);
            var g = r.g;
            Go(r, "forest", "south");
            var f = (Forest)g.Map;
            var gk = Keeper(r);
            Rig.Check(gk != null && gk.visible, "the gatekeeper stands before the gates");
            // walking up to the gates, the player is stopped
            g.Map.player.pos = f.gateAt + new Vec2(0, 80);
            r.Frames(3);
            Rig.Check(g.Panel is DialoguePanel dp && dp.Line.Contains("Halt"), "coming up to the gates, the gatekeeper stops the player");
            var d = (DialoguePanel)g.Panel;
            var step = g.Data.npcs["varric"].chain[0];
            Rig.Check(!g.Flag("gate_quest"), "the request is not set until it is asked for");
            d.StepOffer();
            Rig.Check(g.Flag("gate_quest") && g.NpcMemory("varric").stepActive, "asking what it takes sets the request");
            Rig.Check(d.Line.Contains("Copper") && d.Line.Contains("Grafter") && d.Line.Contains("writ"), "and names all three deeds");
            d.StepTurnIn();
            Rig.Check(!g.Flag(Forest.AccessFlag) && d.Line.Contains("not yet"), "with nothing done, it is refused, saying what is left");
            g.ClosePanel();
            Rig.Check(!(g.Panel is DialoguePanel), "it does not stop the player twice");
            r.Frames(3);
            Rig.Check(g.Panel == null, "walking about before the gates again is not interrupted");
            // the journal knows
            bool listed = false;
            foreach (var e in JournalPanel.Section(g, "Main")) if (e.title == step.id && e.state == "Active") listed = true;
            Rig.Check(listed, "the journal lists Prove Your Worth as active");
            // Copper rank at the Guild: three contracts done
            g.W.town.done["guild"] = 3;
            Contracts.RankFlags(g);
            Rig.Check(g.Flag("rank_guild_copper"), "Copper rank at the Guild is recorded");
            // Grafter Wyle
            g.SetFlag("boss_grafter_dead");
            // the writ: the Deputy Mayor, in Farrowgate
            g.W.time = 12f;
            Go(r, "town", "north_gate");
            var town = (Town)g.Map;
            var hall = town.buildings["town_hall"];
            g.Map.player.pos = hall.DoorAt + new Vec2(0, 8);
            hall.Interact(g.Map.player);
            r.WaitIdle();
            var room = (Interior)g.Map;
            var garrick = room.Keeper();
            Rig.Check(garrick != null && garrick.npcId == "garrick", "the Deputy Mayor is at the town hall");
            g.OpenDialogue(garrick);
            r.Frames(2);
            var gd = (DialoguePanel)g.Panel;
            gd.StepOffer();
            Rig.Check(g.NpcMemory("garrick").stepActive, "he takes on the writ once the gatekeeper has asked for it");
            gd.StepTurnIn();
            Rig.Check(!g.Flag("writ_of_farrowgate"), "not without the town's supplies");
            g.P.AddItem("sunwheat", 8);
            g.P.AddItem("potato", 8);
            gd.StepTurnIn();
            Rig.Check(g.Flag("writ_of_farrowgate") && g.P.Total("sunwheat") == 0, "with them, the writ is sealed");
            g.ClosePanel();
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Opening(IFiles files)
        {
            var r = Start(files, 6);
            var g = r.g;
            // a fresh game: the writ is not offered before the gatekeeper asks for it
            var garrick = g.Data.npcs["garrick"].chain[0];
            Rig.Check(garrick.after == "gate_quest" && !g.Flag("gate_quest"), "the Deputy Mayor's writ waits on the gatekeeper's request");
            Go(r, "forest", "south");
            var f = (Forest)g.Map;
            g.SetFlag("gate_hailed");
            g.SetFlag("gate_quest");
            g.NpcMemory("varric").stepActive = true;
            foreach (var fl in new[] { "rank_guild_copper", "boss_grafter_dead", "writ_of_farrowgate" }) g.SetFlag(fl);
            var gk = Keeper(r);
            g.Map.player.pos = gk.pos + new Vec2(0, 18);
            g.OpenDialogue(gk);
            r.Frames(2);
            int money = g.P.tallies;
            ((DialoguePanel)g.Panel).StepTurnIn();
            Rig.Check(g.Flag(Forest.AccessFlag) && g.P.tallies > money, "every deed done, the gatekeeper grants leave");
            Rig.Check(f.gate.Frame() == 0 || f.gate.Opening, "the gates have not jumped open behind the talk");
            g.ClosePanel();
            var seen = new HashSet<int>();
            for (int i = 0; i < 260; i++) { r.Frames(1); seen.Add(f.gate.Frame()); }
            Rig.Check(seen.Contains(1) && seen.Contains(2) && seen.Contains(3), "they swing open, every frame of it seen (" + string.Join(",", seen) + ")");
            Rig.Check(f.gate.IsOpen && f.gate.Frame() == 3, "and stand open");
            foreach (var gd in f.guards) Rig.Check(!gd.removed, "the guards are still at their posts");
            bool done = false;
            foreach (var e in JournalPanel.Section(g, "Main")) if (e.title == "Prove Your Worth" && e.state == "Done") done = true;
            Rig.Check(done, "the journal marks it done");
            g.SaveGame();
            var r2 = new Rig(files, 7, r.host);
            Rig.Check(r2.g.LoadGame(), "the save loads");
            Go(r2, "forest", "south");
            var f2 = (Forest)r2.g.Map;
            Rig.Check(f2.gate.IsOpen && f2.gate.Frame() == 3 && !f2.gate.Opening, "after a reload the gates are simply open");
            r2.g.Map.player.pos = f2.gateAt + new Vec2(0, 80);
            r2.Frames(3);
            Rig.Check(r2.g.Panel == null, "and nobody stops the player any more");
            Rig.Check(r2.g.ProblemCount == 0, "no errors (" + r2.g.LastProblem + ")");
        }
    }
}
