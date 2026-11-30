// Tests for Farrowgate's rooms and the people who live in the town: every
// building has a room that can be walked round, every person has a home and
// a day that is real, they walk it on foot through the streets and their own
// doors, the keepers keep their counters' hours, and what the player builds
// with them (trust, talk) is kept.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class TownsfolkTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("townsfolk: each has a home, a whole day in real places, and the keepers are at work through their trade's hours", Days);
            Add("rooms: every building has one; its furniture and floor exist, every spot inside is reached from the door, it draws by day and night", Rooms);
            Add("townsfolk: every door and every place out of doors can be reached on foot from the gate", Streets);
            Add("townsfolk: through the day they come out of their doors, walk the streets, and go in where they are going", Walking);
            Add("townsfolk: arriving while someone is on their way finds them part-way there, and a room fills as they reach it", MidWalk);
            Add("rooms: a keeper serves at the counter in hours, and walks out when the trade shuts; a home opens only to someone awake", Keepers);
            Add("townsfolk: the first words are an introduction, talk raises trust once a day, and it is kept in the save; Dee is as she was", Talking);
            return t;
        }

        static Rig InTown(IFiles files, long seed, float hour)
        {
            var r = new Rig(files, seed);
            r.NewGame("Neighbour");
            r.ClosePanels();
            r.Frames(3);
            r.g.W.time = hour;
            r.g.WalkTo("town", "south_gate");
            r.WaitIdle();
            Rig.Check(r.g.Map is Town, "in Farrowgate");
            return r;
        }

        static IEnumerable<NpcDef> Folk(Game g)
        {
            foreach (var n in g.Data.npcs.Values) if (n.where == "town" || n.where == "capital") yield return n;
        }

        static ScheduleSlot SlotAt(NpcDef n, float h)
        {
            foreach (var s in n.schedule) if (h >= s.from && h < s.to) return s;
            return null;
        }

        static void Days(IFiles files)
        {
            var r = new Rig(files, 1);
            var g = r.g;
            int n = 0;
            var keepers = new HashSet<string>();
            foreach (var d in Folk(g))
            {
                n++;
                Rig.Check(Interior.Exists(g, d.home), d.id + " lives somewhere real (" + d.home + ")");
                float t = 0f;
                foreach (var s in d.schedule)
                {
                    Rig.Check(Math.Abs(s.from - t) < 0.01f && s.to > s.from, d.id + "'s day runs on without gaps at " + s.from);
                    t = s.to;
                    Rig.Check(Interior.Exists(g, s.spot) || Settlements.SpotsOf(d.where).ContainsKey(s.spot), d.id + " goes somewhere real: " + s.spot);
                    Rig.Check(s.activity == "sleep" ? s.spot == d.home : true, d.id + " sleeps at home");
                }
                Rig.Check(Math.Abs(t - 24f) < 0.01f, d.id + "'s day ends at midnight");
                for (int lvl = 0; lvl < d.trustThresholds.Count; lvl++)
                    Rig.Check(d.talk.TryGetValue(lvl, out var lines) && lines.Count > 0, d.id + " has something to say at trust " + lvl);
                Rig.Check(d.rest.Count > 0, d.id + " has words off duty");
                if (d.keeps == "") continue;
                keepers.Add(d.keeps);
                // the data's own trade (some wait for a town project before they open: see Settlements.Needs)
                g.Data.services.services.TryGetValue(d.keeps, out var sv);
                Rig.Check(sv != null && sv.keeper.Contains(Npc.FirstOf(d.name)), d.id + " is the keeper named at " + d.keeps + " (" + (sv != null ? sv.keeper : "none") + ")");
                Rig.Check(g.Data.interiors.rooms[d.keeps].hasKeeper, d.keeps + "'s room has a place behind the counter");
                // whenever the trade is open, its keeper is at work there
                for (float h = 0f; h < 24f; h += 0.25f)
                {
                    bool open = sv.to - sv.from >= 24f || (h >= sv.from && h < sv.to);
                    if (!open) continue;
                    var s = SlotAt(d, h);
                    Rig.Check(s != null && s.spot == d.keeps && s.activity == "work", d.id + " is at the counter at " + h + ":00 while " + d.keeps + " is open");
                }
            }
            Rig.Check(n >= 20, "the town has its people (" + n + ")");
            foreach (var kv in g.Data.services.services) Rig.Check(keepers.Contains(kv.Key), kv.Key + " has a keeper who lives there");
            foreach (var m in Settlements.Maps) foreach (var bd in Settlements.BuildingsOf(m))
            {
                bool used = false;
                foreach (var d in Folk(g)) foreach (var s in d.schedule) if (s.spot == bd.id) used = true;
                Rig.Check(used, bd.id + " is somebody's home or work");
            }
            Rig.Check(g.ProblemCount == 0, "the data loads without a problem (" + g.LastProblem + ")");
        }

        static void Rooms(IFiles files)
        {
            var r = InTown(files, 2, 12f);
            var g = r.g;
            foreach (var kv in g.Data.interiors.furniture)
                Rig.Check(g.Art.HasProp(kv.Key), "furniture has its art: " + kv.Key);
            foreach (var bd in Town.Buildings)
            {
                Rig.Check(Interior.Exists(g, bd.id), bd.id + " has a room");
                var def = g.Data.interiors.rooms[bd.id];
                foreach (var tile in new[] { "ifloor_" + def.floor + "_0", "iwall_" + def.wall + "_1", "iedge", "imat" })
                    Rig.Check(g.Art.tiles.ContainsKey(tile), bd.id + "'s " + tile + " has its art");
                foreach (float hour in new[] { 12f, 23f })
                {
                    g.W.time = hour;
                    g.LoadMap("interior:" + bd.id);
                    r.Frames(4);
                    var room = (Interior)g.Map;
                    Rig.Check(g.ProblemCount == 0, bd.id + " draws at " + hour + ":00 (" + g.LastProblem + ")");
                    Rig.Check(!room.physics.Blocked(room.doorAt, 6f), bd.id + ": the way in is clear");
                    var spots = new List<Vec2>(def.work);
                    spots.AddRange(def.seats);
                    if (def.hasKeeper) spots.Add(def.keeper);
                    foreach (var sp in spots)
                    {
                        var at = new Vec2(sp.x * MapBase.T, sp.y * MapBase.T);
                        Rig.Check(!room.physics.Blocked(at, PathGrid.WalkerRadius - 1f), bd.id + ": nothing stands on the spot at " + sp.x + "," + sp.y);
                        Rig.Check(room.Paths.Find(room.doorAt, at) != null, bd.id + ": the spot at " + sp.x + "," + sp.y + " is reached from the door");
                    }
                    if (hour > 20f) continue;
                    // the player can walk out the way they came in
                    room.player.pos = room.doorAt + new Vec2(0, 20);
                    r.Frames(2);
                    r.WaitIdle();
                    Rig.Check(g.Map is Town, bd.id + ": out of the door is the street");
                }
            }
        }

        static void Streets(IFiles files)
        {
            var r = InTown(files, 3, 12f);
            var town = (Town)r.g.Map;
            var gate = town.gateAt + new Vec2(0, -48);
            foreach (var bd in Town.Buildings)
                Rig.Check(town.Paths.Find(gate, town.DoorStep(bd.id)) != null, "the door of " + bd.id + " is reached from the gate");
            foreach (var kv in Town.OutdoorSpots)
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    var at = town.SpotPoint(kv.Key, i);
                    Rig.Check(!town.physics.Blocked(at, PathGrid.WalkerRadius), kv.Key + " #" + i + " is open ground");
                    Rig.Check(town.Paths.Find(gate, at) != null, kv.Key + " #" + i + " is reached from the gate");
                }
            // the busiest hour of the street (everyone heading out or home) costs little to run
            r.g.W.time = 17.95f;
            r.Frames(10);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 600; i++) r.g.StepTick(new InputState());
            double ms = sw.Elapsed.TotalMilliseconds / 600.0;
            Rig.Check(ms < 2.0, "a tick of the town at six in the evening takes " + ms.ToString("0.00") + " ms");
            r.host.Log("town tick at 18:00: " + ms.ToString("0.000") + " ms");
        }

        static Npc Person(MapBase m, string id)
        {
            foreach (var e in m.entities) if (e is Npc n && n.npcId == id) return n;
            return null;
        }

        static void Walking(IFiles files)
        {
            // Ada lodges at Lark Rooms and keeps the Market Hall from five
            var r = InTown(files, 4, 4.5f);
            var g = r.g;
            var town = (Town)g.Map;
            var ada = Person(town, "ada");
            Rig.Check(ada != null && ada.inside && !ada.visible, "before dawn Ada is indoors, out of sight");
            g.W.time = 5.01f;
            r.Frames(2);
            Rig.Check(ada.visible && !ada.inside && ada.pos.DistanceTo(town.DoorStep("house_lark")) < 24f, "at five she comes out of her own door");
            var start = ada.pos;
            bool walked = false;
            for (int i = 0; i < 3000 && !ada.inside; i++)
            {
                r.Frames(1);
                if (ada.pos.DistanceTo(start) > 40f) walked = true;
                Rig.Check(!town.physics.Blocked(ada.pos, 2f) || ada.pos.DistanceTo(town.DoorStep("market_hall")) < 12f, "she never walks through walls (" + ada.pos + ")");
            }
            Rig.Check(walked && ada.inside && ada.pos.DistanceTo(town.DoorStep("market_hall")) < 4f, "and walks across town and in at the Market Hall's door");
            // someone strolling moves on from point to point
            g.W.time = 13f;
            g.WalkTo("town", "south_gate");
            r.WaitIdle();
            town = (Town)g.Map;
            var bea = Person(town, "bea");
            Rig.Check(bea != null && bea.visible && bea.Spot == "lanes", "after noon Bea strolls the east lanes");
            var first = bea.pos;
            for (int i = 0; i < 2400; i++) r.Frames(1);
            Rig.Check(bea.pos.DistanceTo(first) > 16f, "and does not stand in one place all afternoon");
            // a night's sleep puts everyone where the morning has them
            g.W.time = 22f;
            r.Frames(2);
            g.AdvanceDay();
            r.Frames(2);
            var wren = Person(town, "wren");
            Rig.Check(wren.Spot == "market" && wren.visible && !wren.inside, "after a night slept through, Wren is at her stall (" + wren.Spot + ")");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void MidWalk(IFiles files)
        {
            // Ada leaves Lark Rooms at five for the Market Hall; the player comes into town a few minutes later
            var r = InTown(files, 9, 5.08f);
            var g = r.g;
            var town = (Town)g.Map;
            var ada = Person(town, "ada");
            float fromHome = ada.pos.DistanceTo(town.DoorStep("house_lark")), toHall = ada.pos.DistanceTo(town.DoorStep("market_hall"));
            Rig.Check(ada.visible && !ada.inside && fromHome > 60f && toHall > 30f, "Ada is out in the street, part-way to the Market Hall (" + fromHome + " from home, " + toHall + " to go)");
            Rig.Check(!town.physics.Blocked(ada.pos, 2f), "and on open ground");
            for (int i = 0; i < 2000 && !ada.inside; i++) r.Frames(1);
            Rig.Check(ada.inside && ada.pos.DistanceTo(town.DoorStep("market_hall")) < 4f, "she carries on and goes in");
            // the hall itself, just after five: she is still in the streets, then comes in at the door
            g.W.time = 5.02f;
            g.LoadMap("interior:market_hall");
            var hall = (Interior)g.Map;
            hall.player.pos = new Vec2(-400, -400);
            var ada2 = Person(hall, "ada");
            Rig.Check(ada2.inside && !ada2.visible, "a moment after five Ada has not reached the hall yet");
            int waited = 0;
            while (!ada2.visible && waited < 1500) { r.Frames(1); waited++; }
            Rig.Check(ada2.visible && ada2.pos.DistanceTo(hall.doorAt) < 24f && waited > 60, "she comes in at the door when the walk would bring her (" + waited + " frames)");
            for (int i = 0; i < 900 && !ada2.AtSpot(); i++) r.Frames(1);
            Rig.Check(ada2.AtSpot(), "and goes behind her counter");
            // someone whose hour turned long ago is simply where they were going
            g.W.time = 9f;
            g.WalkTo("town", "south_gate");
            r.WaitIdle();
            Rig.Check(Person((Town)g.Map, "ada").inside, "by nine she is long since in the hall");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Keepers(IFiles files)
        {
            var r = InTown(files, 5, 19.8f);
            var g = r.g;
            var store = ((Town)g.Map).buildings["general_store"];
            g.Map.player.pos = store.DoorAt + new Vec2(0, 8);
            Rig.Check(store.Prompt() == "Go in", "the store is open just before eight");
            store.Interact(g.Map.player);
            r.WaitIdle();
            var room = (Interior)g.Map;
            Rig.Check(room.key == "general_store", "inside the store");
            var hob = room.Keeper();
            Rig.Check(hob != null && hob.npcId == "hob" && hob.visible && hob.AtSpot(), "Hob is behind his counter");
            room.player.pos = hob.pos + new Vec2(0, 20);
            r.Frames(1);
            Rig.Check(hob.Prompt() == "Talk to Hob", "he can be spoken to");
            hob.Interact(room.player);
            Rig.Check(g.Panel is MenuPanel m && g.Counter == "general_store" && m.buttons[0].label == "Talk with Hob", "speaking to him opens the counter, with a word for him first");
            g.ClosePanel();
            room.player.pos = new Vec2(-400, -400);                   // well out of his way
            g.W.time = 20.01f;
            for (int i = 0; i < 1200 && !hob.inside; i++) r.Frames(1);
            Rig.Check(hob.inside && !hob.visible, "at eight the store shuts and Hob walks out (to the tavern)");
            Rig.Check(!hob.KeepsCounter(), "and nobody serves at the counter");
            // the tavern has him for the evening
            g.WalkTo("town", "door:general_store");
            r.WaitIdle();
            var tavern = ((Town)g.Map).buildings["tavern"];
            g.Map.player.pos = tavern.DoorAt + new Vec2(0, 8);
            tavern.Interact(g.Map.player);
            r.WaitIdle();
            var inn = (Interior)g.Map;
            var hob2 = Person(inn, "hob");
            var stand = inn.player.pos;
            inn.player.pos = new Vec2(-400, -400);                    // out of the doorway while he comes in
            for (int i = 0; i < 2000 && !(hob2.visible && hob2.AtSpot()); i++) r.Frames(1);
            inn.player.pos = stand;
            Rig.Check(hob2 != null && hob2.visible && hob2.Spot == "tavern", "Hob walks over to the tavern for the evening");
            inn.player.pos = hob2.pos + new Vec2(0, 18);
            hob2.Interact(inn.player);
            Rig.Check(g.Panel is DialoguePanel, "off duty he just talks");
            g.ClosePanel();
            var mags = inn.Keeper();
            Rig.Check(mags != null && mags.KeepsCounter(), "Mags keeps the bar day and night");
            // homes: shut while everyone sleeps, open when someone's up
            g.WalkTo("town", "door:tavern");
            r.WaitIdle();
            var ivy = ((Town)g.Map).buildings["house_ivy"];
            g.W.time = 2f;
            Rig.Check(!Interior.CanEnter(g, "house_ivy", out var why) && why.Contains("asleep") && ivy.Prompt() == "Knock", "at two in the morning the Penhales are asleep (" + why + ")");
            g.W.time = 9f;
            Rig.Check(Interior.CanEnter(g, "house_ivy", out _), "at nine Bea is up and opens the door");
            g.W.time = 14f;
            Rig.Check(!Interior.CanEnter(g, "house_ivy", out why) && why.Contains("no one"), "at two in the afternoon nobody is home (" + why + ")");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Talking(IFiles files)
        {
            var r = InTown(files, 6, 13f);
            var g = r.g;
            var town = (Town)g.Map;
            var wren = Person(town, "wren");
            Rig.Check(wren != null && wren.visible, "Wren is out in the square after noon");
            town.player.pos = wren.pos + new Vec2(0, 18);
            r.Frames(1);
            wren.Interact(town.player);
            Rig.Check(g.Panel is DialoguePanel, "talking to her opens the talk");
            var dp = (DialoguePanel)g.Panel;
            r.Frames(2);
            Rig.Check(dp.Line.Contains(g.Data.npcs["wren"].talk[0][0]), "her first words introduce her (" + dp.Line + ")");
            Rig.Check(g.NpcMemory("wren").points == 0, "meeting someone gives no trust on its own");
            dp.Talk();
            Rig.Check(g.NpcMemory("wren").points == 1, "talking with her raises trust");
            dp.Talk();
            Rig.Check(g.NpcMemory("wren").points == 1, "but only once a day");
            g.ClosePanel();
            g.AdvanceDay();
            g.W.time = 13f;
            r.Frames(2);
            wren.Interact(town.player);
            ((DialoguePanel)g.Panel).Talk();
            Rig.Check(g.NpcMemory("wren").points == 2, "and again the next day");
            g.ClosePanel();
            g.SaveGame();
            var r2 = new Rig(files, 7, r.host);
            Rig.Check(r2.g.LoadGame(), "the save loads");
            Rig.Check(r2.g.W.npc.ContainsKey("wren") && r2.g.NpcMemory("wren").points == 2 && r2.g.TrustLevel("wren") == 0, "Wren's trust is kept in the save");
            Rig.Check(r2.g.NpcMemory("dee").step == 0 && r2.g.Data.npcs["dee"].where == "farm", "Dee is still the farm's own");
            // at the farm Dee still keeps her stall and her trade, and nobody from town is there
            var r3 = new Rig(files, 8);
            r3.NewGame("Farmer");
            r3.ClosePanels();
            r3.g.W.time = 12f;
            r3.Frames(3);
            int folk = 0;
            foreach (var e in r3.g.Map.entities) if (e is Npc n && n.npcId != "dee") folk++;
            Rig.Check(folk == 0, "no townsfolk on the farm");
            Rig.Check(r3.g.Map is Home h && h.dee != null, "Dee is at the farm");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }
    }
}
