// Tests for the Grand Capital: through the open Golden Gates, its streets,
// canal and bridges, every building's room and keeper, the palace shut
// until the story allows, its people's requests, and the trades that are
// the capital's own.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class CapitalTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("capital: the open Golden Gates lead in and back out; every door and place is reached on foot; the canal is crossed on its bridges", Ways);
            Add("capital: every building has its art and a room that draws; every keeper is at the counter in hours; out of a door is the capital's street", Rooms);
            Add("capital: the palace is shut until the keeper of floor 10 is beaten, then the Queen sets the Crown's commission; the nobles have requests", Palace);
            Add("capital: its shops sell what Farrowgate does not, by depth; reforging and respec at their counters for a fee; the royal account; the manor", Trades);
            Add("capital: the auction sells overnight and its lots once; curios and the royal merchant change by the day; the arena's challenge; all saved", Daily);
            return t;
        }

        static Rig Start(IFiles files, long seed, float hour = 12f)
        {
            var r = new Rig(files, seed);
            r.NewGame("Courtier");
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

        static Capital C(Rig r) => (Capital)r.g.Map;

        static void Enter(Rig r, string key)
        {
            if (!(r.g.Map is Capital)) Go(r, "capital", "gate");
            var b = C(r).buildings[key];
            r.g.Map.player.pos = b.DoorAt + new Vec2(0, 8);
            b.Interact(r.g.Map.player);
            r.WaitIdle();
            r.ClosePanels();
        }

        static void Counter(Rig r, string key)
        {
            Enter(r, key);
            var room = (Interior)r.g.Map;
            var k = room.Keeper();
            room.player.pos = k.pos + new Vec2(0, 20);
            k.Interact(room.player);
        }

        static void Leave(Rig r)
        {
            if (r.g.Map is Interior room) { r.ClosePanels(); Go(r, room.settlement, "door:" + room.key); }
        }

        static MenuButton Button(Rig r, string startsWith)
        {
            if (!(r.g.Panel is MenuPanel m)) return null;
            foreach (var b in m.buttons) if (b.label.StartsWith(startsWith)) return b;
            return null;
        }

        static void Ways(IFiles files)
        {
            var r = Start(files, 1);
            var g = r.g;
            Go(r, "forest", "south");
            var f = (Forest)g.Map;
            bool noWay = true;
            foreach (var x in f.exits) if (x.kind == "capital") noWay = false;
            Rig.Check(noWay, "with the gates shut there is no way through");
            g.SetFlag(Forest.AccessFlag);
            Go(r, "forest", "south");
            f = (Forest)g.Map;
            MapExit way = null;
            foreach (var x in f.exits) if (x.kind == "capital") way = x;
            Rig.Check(way != null && !f.physics.Blocked(f.gateAt + new Vec2(0, -20), 5f), "open, the arch can be walked into");
            Rig.Check(f.Paths.Find(g.Map.player.pos, f.gateAt + new Vec2(0, -24)) != null, "and reached on foot from the forest's south end");
            g.Map.player.pos = new Vec2(way.area.x + way.area.w * 0.5f, way.area.y + way.area.h * 0.5f);
            r.Frames(2);
            r.WaitIdle();
            Rig.Check(g.Map is Capital, "walking through the gates is walking into the Grand Capital");
            var cap = C(r);
            Rig.Check(g.Map.player.pos.y > (Capital.H - 8) * MapBase.T && !cap.physics.Blocked(g.Map.player.pos, 6f), "arriving just inside them, on open ground");
            var start = g.Map.player.pos;
            foreach (var bd in Capital.Buildings)
                Rig.Check(cap.Paths.Find(start, cap.DoorStep(bd.id)) != null, "the door of " + bd.id + " is reached from the gate");
            foreach (var kv in Capital.OutdoorSpots)
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    var at = cap.SpotPoint(kv.Key, i);
                    Rig.Check(!cap.physics.Blocked(at, PathGrid.WalkerRadius) && cap.Paths.Find(start, at) != null, kv.Key + " #" + i + " is open and reached");
                }
            int open = 0;
            for (int x = 2; x < Capital.W - 2; x++) if (!cap.physics.Blocked(cap.TileCenter(x, Capital.CanalY), 3f)) open++;
            Rig.Check(open == 8, "the canal is crossed only on its three bridges (" + open + " open tiles)");
            Rig.Check(r.Count<Enemy>() == 0, "the capital is calm");
            // back out the way they came
            foreach (var x in cap.exits) if (x.kind == "forest") g.Map.player.pos = new Vec2(x.area.x + x.area.w * 0.5f, x.area.y + x.area.h * 0.5f);
            r.Frames(2);
            r.WaitIdle();
            Rig.Check(g.Map is Forest && g.Map.player.pos.DistanceTo(((Forest)g.Map).gateAt) < 60f, "and back out to the forest, before the gates");
            foreach (float hour in new[] { 11f, 22f })
            {
                g.W.time = hour;
                Go(r, "capital", "gate");
                r.Frames(10);
                Rig.Check(g.ProblemCount == 0, "the capital draws at " + hour + ":00 (" + g.LastProblem + ")");
            }
        }

        static void Rooms(IFiles files)
        {
            var r = Start(files, 2);
            var g = r.g;
            g.P.highestFloor = 12;
            foreach (var bd in Capital.Buildings)
            {
                Rig.Check(g.Art.HasProp("bld_" + bd.id), bd.id + " has its art");
                Rig.Check(Interior.Exists(g, bd.id) && Settlements.MapOf(bd.id) == "capital", bd.id + " has a room in the capital");
                var sv = Services.Def(g, bd.id);
                g.W.time = sv != null ? (sv.to - sv.from >= 24f ? 12f : (sv.from + sv.to) * 0.5f) : 12f;
                if (sv != null)
                {
                    Counter(r, bd.id);
                    Rig.Check(g.Panel is MenuPanel && g.Counter == bd.id, bd.id + "'s keeper serves at the counter in its hours");
                    var m = (MenuPanel)g.Panel;
                    for (int i = 0; i < m.buttons.Count - 1; i++)
                    {
                        Counter(r, bd.id);
                        var mb = ((MenuPanel)g.Panel).buttons[i];
                        if (mb.label.StartsWith("Sleep") || mb.label.StartsWith("Buy the manor") || mb.label.StartsWith("Open a royal")) continue;
                        mb.act();
                        r.Frames(2);
                        r.ClosePanels();
                    }
                }
                else Enter(r, bd.id);
                Rig.Check(g.Map is Interior room && room.key == bd.id, "inside " + bd.id);
                r.Frames(3);
                Rig.Check(g.ProblemCount == 0, bd.id + ": no errors (" + g.LastProblem + ")");
                Leave(r);
                Rig.Check(g.Map is Capital && g.Map.player.pos.DistanceTo(C(r).buildings[bd.id].DoorAt) < 20f, bd.id + ": out of the door onto its step in the capital");
            }
        }

        static void Palace(IFiles files)
        {
            var r = Start(files, 3);
            var g = r.g;
            Go(r, "capital", "gate");
            var palace = C(r).buildings["palace"];
            g.Map.player.pos = palace.DoorAt + new Vec2(0, 8);
            g.P.highestFloor = 9;
            bool shut = !Interior.CanEnter(g, "palace", out var why);
            Rig.Check(palace.Prompt() == "Knock" && shut && why.Contains("10"), "before the keeper of floor 10 the palace is shut (" + why + ")");
            palace.Interact(g.Map.player);
            r.WaitIdle();
            Rig.Check(g.Map is Capital, "and the guards keep the player out");
            g.P.highestFloor = 10;
            Rig.Check(palace.Prompt() == "Go in", "after it, the player is summoned");
            g.W.time = 22f;
            Rig.Check(!Interior.CanEnter(g, "palace", out _), "though not when the court has gone to bed");
            g.W.time = 12f;
            Enter(r, "palace");
            var room = (Interior)g.Map;
            Npc queen = null;
            foreach (var p in room.people) if (p.npcId == "aurelia") queen = p;
            Rig.Check(room.key == "palace" && queen != null && queen.visible, "the Queen holds court in the throne room");
            g.OpenDialogue(queen);
            r.Frames(2);
            var d = (DialoguePanel)g.Panel;
            d.StepOffer();
            Rig.Check(g.Flag("crown_commission") && d.Line.Contains("Gatewright"), "she sets the Crown's commission");
            d.StepTurnIn();
            Rig.Check(!g.Flag("royal_champion"), "not done until the Gatewright is beaten");
            g.SetFlag("boss_gatewright_dead");
            int money = g.P.tallies;
            d.StepTurnIn();
            Rig.Check(g.Flag("royal_champion") && g.P.tallies == money + 3000, "then the player is the Champion of the Realm");
            g.ClosePanel();
            bool listed = false;
            foreach (var e in JournalPanel.Section(g, "People")) if (e.title.Contains("Crown's Commission") && e.state == "Done") listed = true;
            Rig.Check(listed, "the journal keeps it");
            // the nobles' requests
            Leave(r);
            g.W.time = 16f;
            Enter(r, "mansion_valcourt");
            Npc lady = null;
            foreach (var p in ((Interior)g.Map).people) if (p.npcId == "seraphine") lady = p;
            Rig.Check(lady != null && lady.visible, "Lady Seraphine is at home in the afternoon");
            g.OpenDialogue(lady);
            r.Frames(2);
            var ld = (DialoguePanel)g.Panel;
            ld.StepOffer();
            ld.StepTurnIn();
            Rig.Check(!g.Flag("valcourt_supper"), "her supper wants fish first");
            g.P.AddItem("fish_eel", 2);
            g.P.AddItem("fish_carp", 2);
            ld.StepTurnIn();
            Rig.Check(g.Flag("valcourt_supper") && g.P.Count("fish_eel") == 0, "Farrowgate's pond feeds House Valcourt");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Trades(IFiles files)
        {
            var r = Start(files, 4);
            var g = r.g;
            var P = g.P;
            var D = g.Data;
            // the capital's shops have what Farrowgate's do not
            var outer = new HashSet<string>();
            foreach (var key in new[] { "general", "market", "gunsmith", "blacksmith", "carpenter", "tailor", "jeweller", "alchemist", "clinic", "fishing", "dee" })
                foreach (var e in D.shop[key].buy) outer.Add(string.IsNullOrEmpty(e.weapon) ? e.item : e.weapon);
            int unique = 0;
            foreach (var key in new[] { "royal_smith", "royal_guns", "royal_jewels", "royal_tailor", "royal_armoury", "royal_materials" })
                foreach (var e in D.shop[key].buy) if (!outer.Contains(string.IsNullOrEmpty(e.weapon) ? e.item : e.weapon)) unique++;
            Rig.Check(unique >= 20, "the capital's shops sell things Farrowgate's do not (" + unique + ")");
            Rig.Check(D.shop["royal_guns"].damage.Count == 6 && D.shop["gunsmith"].damage.Count == 4, "the legendary gunsmith refits to tier 6, Brannoch to 4");
            Rig.Check(D.shop["general"].buy.Count > 0 && D.shop["blacksmith"].buy.Count > 0, "Farrowgate's shops still sell");
            P.highestFloor = 2;
            int shown = D.shop["royal_armoury"].buy.FindAll(e => e.floor <= P.highestFloor).Count;
            Rig.Check(shown < D.shop["royal_armoury"].buy.Count / 3, "deep pieces wait until the player has been deep (" + shown + " shown on floor 2)");
            // reforging at the Archmage's Tower, for the house's fee
            var inst = P.weapons[0];
            inst.rank = Rank.D;
            P.tallies = 5000;
            P.AddItem("scrap", 6);
            P.AddItem("rare_metal", 1);
            Go(r, "capital", "gate");
            Rig.Check(!P.Reforge(inst, out var why) && why.Contains("Archmage"), "not in the street (" + why + ")");
            g.W.time = 14f;
            Counter(r, "grand_enchanter");
            int before = P.tallies, fee = Services.Def(g, "grand_enchanter").reforge;
            int price = Gear.ReforgeCost(inst)["tallies"];
            Rig.Check(P.Reforge(inst, out why), "the Archmage reforges (" + why + ")");
            Rig.Check(P.tallies == before - price - fee, "for the usual cost and the house's fee");
            g.ClosePanel();
            // respec at the High Academy
            Leave(r);
            P.powers.branch["knight_slash"] = "phoenix_edge";
            Rig.Check(!g.Powers.Respec("knight_slash", out why), "no respec in the street");
            Counter(r, "high_academy");
            Rig.Check(g.Powers.Respec("knight_slash", out why) && P.powers.Branch("knight_slash") == "", "the High Academy unlearns a branch (" + why + ")");
            // a lesson here is worth more than Farrowgate's, and is its own once a day
            var hd = Services.Def(g, "high_academy");
            Rig.Check(Services.LessonXp(g, hd) > Services.LessonXp(g) && Services.TakeLesson(g, hd, out _), "the High Academy's lesson is the bigger one");
            Rig.Check(Services.TakeLesson(g, out _), "and Farrowgate's can still be taken the same day");
            g.ClosePanel();
            // the royal account
            Leave(r);
            g.W.town.bank = 10000;
            Rig.Check(Services.InterestFor(g, 10000) == Services.InterestCap, "an ordinary account earns up to " + Services.InterestCap);
            Counter(r, "crown_bank");
            Button(r, "Open a royal account").act();
            Rig.Check(g.W.town.royalAccount && Services.InterestFor(g, 10000) == Services.RoyalInterestCap, "a royal account earns up to " + Services.RoyalInterestCap);
            int bank = g.W.town.bank;
            g.AdvanceDay();
            Rig.Check(g.W.town.bank == bank + Services.RoyalInterestCap, "and is paid each morning");
            // Larkspur Manor
            Leave(r);
            g.W.time = 12f;
            P.tallies = 7000;
            Counter(r, "manor_larkspur");
            Button(r, "Buy the manor").act();
            Rig.Check(g.W.town.manor && P.tallies == 1000, "the manor is bought for 6000");
            Counter(r, "manor_larkspur");
            Rig.Check(Button(r, "Sleep") != null && Button(r, "Open the strongroom") != null, "and offers its bed and the strongroom");
            Button(r, "Open the strongroom").act();
            Rig.Check(g.Panel is StoragePanel, "the strongroom is the farm's own storage");
            r.ClosePanels();
            Counter(r, "manor_larkspur");
            int day = g.W.day;
            Button(r, "Sleep").act();
            r.WaitIdle();
            Rig.Check(g.W.day == day + 1 && g.Map is Interior room && room.key == "manor_larkspur", "and sleeping there wakes the player in the capital");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Daily(IFiles files)
        {
            var r = Start(files, 5);
            var g = r.g;
            var P = g.P;
            // the auction: consign tonight, sold by morning
            P.AddItem("rootglass", 4);
            int value = g.Data.Item("rootglass").value * 4;
            Rig.Check(Services.Consign(g, "rootglass", out _) && P.Count("rootglass") == 0 && g.W.town.consigned.Count == 1, "a stack is consigned");
            g.AdvanceDay();
            var a = g.Data.services.auction;
            int got = g.W.town.proceeds;
            Rig.Check(got >= (int)(value * a.min * (1 - a.fee)) - 1 && got <= (int)(value * a.max) + 1 && g.W.town.consigned.Count == 0, "it sold overnight within the bidding's range (" + got + ")");
            Rig.Check(g.W.town.auctionLog.Count == 1, "and the auctioneer says what it went for");
            int money = P.tallies;
            Rig.Check(Services.CollectProceeds(g) == got && P.tallies == money + got && g.W.town.proceeds == 0, "the proceeds are collected");
            var lots = Services.Lots(g);
            Rig.Check(lots.Count == a.lots && Services.Lots(g)[0].id == lots[0].id, "today's lots are the same all day");
            P.tallies = 99999;
            Rig.Check(Services.BuyLot(g, lots[0], out _) && P.Count(lots[0].id) >= 1, "a lot is bought");
            Rig.Check(!Services.BuyLot(g, lots[0], out var why) && why.Contains("sold"), "once");
            // the curios shelf and the royal merchant change by the day
            P.highestFloor = 20;
            var s1 = Services.CuriosStock(g);
            Rig.Check(s1.buy.Count > 0 && Services.CuriosStock(g).buy[0].item == s1.buy[0].item, "the curios shelf is the same all day");
            bool changed = false;
            for (int i = 0; i < 6 && !changed; i++) { g.AdvanceDay(); if (Services.CuriosStock(g).buy[0].item != s1.buy[0].item) changed = true; }
            Rig.Check(changed, "and different on other days");
            while (!Services.RoyalMerchantHere(g)) g.AdvanceDay();
            g.W.time = 12f;
            Go(r, "capital", "gate");
            Rig.Check(C(r).merchant != null && Services.RoyalMerchantStock(g).buy.Count > 0, "the royal merchant keeps her stall in the plaza on her days");
            // the arena's challenge
            var post = C(r).arena;
            g.Map.player.pos = post.pos + new Vec2(0, 14);
            post.Interact(g.Map.player);
            Rig.Check(post.Running, "the bell starts the challenge");
            foreach (var d in C(r).dummies) d.TakeDamage(ArenaPost.Target(g), new HitInfo());
            money = P.tallies;
            for (int i = 0; i < 60 * (g.Data.services.arena.seconds + 1); i++) r.Frames(1);
            Rig.Check(!post.Running && post.DoneToday && P.tallies == money + g.Data.services.arena.reward, "met, it pays its purse");
            post.Interact(g.Map.player);
            Rig.Check(!post.Running, "and is done for the day");
            // all of it kept
            P.AddItem("chitin", 3);
            Services.Consign(g, "chitin", out _);
            g.W.town.royalAccount = true;
            g.W.town.manor = true;
            g.SaveGame();
            var r2 = new Rig(files, 6, r.host);
            Rig.Check(r2.g.LoadGame(), "the save loads");
            var t = r2.g.W.town;
            Rig.Check(t.royalAccount && t.manor && t.arenaDay == g.W.day && t.consigned.Count == 1 && t.lotsBought.Count == 1, "the capital's accounts are kept in the save");
            Rig.Check(r2.g.ProblemCount == 0 && g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }
    }
}
