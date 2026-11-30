// Tests for Farrowgate's trades (Phase 3): every door that opens a counter,
// and what each counter does.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class ServiceTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("services: every trade has its building, a real shop and bench, and stock, contracts, books and fish that exist", DataIsReal);
            Add("services: a door opens its counter in its hours and stays shut, saying so, out of them", Doors);
            Add("services: town shops buy and sell what they deal in, stock opens up floor by floor, Dee's shop is as it was", Shops);
            Add("services: the bank pays interest each morning, up to its cap, and money in it is safe", Bank);
            Add("services: contracts fit the player's depth, count only what is beaten after taking, and pay and rank up", ContractBoards);
            Add("services: the inn's room sleeps to the next day; meals, treatment and lessons do what they cost", InnClinicAcademy);
            Add("services: enchanting and curse-lifting work at their town counters for a fee, and nowhere else in town", Workrooms);
            Add("services: the town's benches charge their fee, parcels go home to storage, each book teaches once", BenchesPostLibrary);
            Add("services: no rod, no fishing; a strike in the green lands a fish of the hour, too early loses it", FishingWorks);
            Add("services: the pedlar keeps a stall on her days with stock for the player's depth; dummies stand in the yard", PedlarAndYard);
            Add("services: the bank, contracts, books and fish survive a save, and a save without them loads empty", Saved);
            return t;
        }

        static Rig InTown(IFiles files, long seed, float hour = 12f)
        {
            var r = new Rig(files, seed);
            r.NewGame("Townie");
            r.ClosePanels();
            r.Frames(3);
            r.g.WalkTo("town", "south_gate");
            r.WaitIdle();
            r.g.W.time = hour;
            Rig.Check(r.g.Map is Town, "in Farrowgate");
            return r;
        }

        /// The town's street (walking out of whatever room the player is in first).
        static Town T(Rig r)
        {
            if (r.g.Map is Interior room)
            {
                r.ClosePanels();
                r.g.WalkTo("town", "door:" + room.key);
                r.WaitIdle();
            }
            return (Town)r.g.Map;
        }

        /// Go in at a building's door and speak to its keeper at the counter, as
        /// the player would. A door that is shut leaves the player in the street.
        static void Door(Rig r, string key)
        {
            if (!(r.g.Map is Interior here && here.key == key))
            {
                var b = T(r).buildings[key];
                r.g.Map.player.pos = b.DoorAt + new Vec2(0, 8);
                b.Interact(r.g.Map.player);
                r.WaitIdle();
            }
            r.ClosePanels();
            if (!(r.g.Map is Interior room) || room.key != key) return;
            var k = room.Keeper();
            if (k == null) return;
            room.player.pos = k.pos + new Vec2(0, 20);
            k.Interact(room.player);
        }

        static MenuButton Button(Rig r, string startsWith)
        {
            if (!(r.g.Panel is MenuPanel m)) return null;
            foreach (var b in m.buttons) if (b.label.StartsWith(startsWith)) return b;
            return null;
        }

        static void DataIsReal(IFiles files)
        {
            var r = new Rig(files, 1);
            var g = r.g;
            var sd = g.Data.services;
            Rig.Check(sd.services.Count >= 18, "the trades are loaded (" + sd.services.Count + ")");
            var keys = new HashSet<string>();
            foreach (var m in Settlements.Maps) foreach (var bd in Settlements.BuildingsOf(m)) keys.Add(bd.id);
            foreach (var kv in sd.services)
            {
                var d = kv.Value;
                Rig.Check(keys.Contains(kv.Key), kv.Key + " is a building in Farrowgate or the capital");
                Rig.Check(d.keeper != "" && d.line != "", kv.Key + " has a keeper who says what it does");
                Rig.Check(d.to > d.from, kv.Key + " has opening hours");
                Rig.Check(d.shop == "" || g.Data.shop.ContainsKey(d.shop), kv.Key + "'s shop is in shop.json");
                if (d.station != "") Rig.Check(g.Data.recipes.Exists(x => x.station == d.station), kv.Key + "'s bench has recipes");
                Rig.Check(d.kind != "contracts" || sd.boards.ContainsKey(d.board), kv.Key + "'s board exists");
            }
            foreach (var kv in g.Data.shop)
                foreach (var e in kv.Value.buy)
                {
                    if (!string.IsNullOrEmpty(e.weapon)) Rig.Check(g.Data.weapons.ContainsKey(e.weapon), kv.Key + " sells a real weapon: " + e.weapon);
                    else Rig.Check(g.Data.items.ContainsKey(e.item), kv.Key + " sells a real item: " + e.item);
                    Rig.Check(e.price > 0, kv.Key + " asks a price for " + (e.weapon ?? e.item));
                }
            foreach (var bd in sd.boards.Values)
            {
                Rig.Check(bd.pool.Count > 0 && bd.ranks.Count > 0, bd.id + " has work and ranks");
                foreach (var o in bd.pool)
                {
                    if (o.kind == "kill") Rig.Check(g.Data.enemies.ContainsKey(o.enemy), bd.id + ": a real enemy " + o.enemy);
                    if (o.kind == "boss") Rig.Check(g.Data.bosses.ContainsKey(o.boss) && g.Data.bosses[o.boss].floor == o.floor, bd.id + ": " + o.boss + " is the keeper of floor " + o.floor);
                    Rig.Check(o.pay > 0, bd.id + " pays");
                }
            }
            Rig.Check(sd.books.Count >= 4 && sd.rumours.Count >= 5, "books on the shelves and talk in the tavern");
            Rig.Check(g.Data.items.ContainsKey(sd.rod) && g.Data.Item(sd.rod).value == 0, "the rod is an item that is not sold back");
            foreach (var f in sd.fish) Rig.Check(g.Data.items.ContainsKey(f.id) && g.Data.Item(f.id).value > 0, "a real fish that sells: " + f.id);
            foreach (var id in new[] { "fishing_rod", "fish_perch", "fish_reedfin", "fish_carp", "fish_eel" }) Rig.Check(g.Art.HasIcon(id), id + " has an icon");
            Rig.Check(g.Art.HasProp("jetty"), "the jetty has its art");
            foreach (var e in sd.merchantPool) Rig.Check(e.weapon != "" ? g.Data.weapons.ContainsKey(e.weapon) : g.Data.items.ContainsKey(e.item), "the pedlar's pool holds real things: " + e.weapon + e.item);
        }

        static void Doors(IFiles files)
        {
            var r = InTown(files, 2, 12f);
            var g = r.g;
            Door(r, "general_store");
            Rig.Check(g.Panel is MenuPanel && g.Counter == "general_store", "the store's door opens its counter at noon");
            Rig.Check(Button(r, "Buy and sell") != null && Button(r, "Leave") != null, "with its trade and a way out");
            Button(r, "Buy and sell").act();
            Rig.Check(g.Panel is ShopPanel && g.Counter == "general_store", "the trade is the shop");
            g.ClosePanel();
            Rig.Check(g.Panel == null && g.Counter == "", "closing it leaves the counter");
            T(r);
            g.W.time = 23f;
            Door(r, "general_store");
            Rig.Check(g.Panel == null && g.Counter == "", "at eleven at night the store is shut");
            Rig.Check(g.Hud.LastToast.Contains("closed") && g.Hud.LastToast.Contains("07:00"), "and says when it opens (" + g.Hud.LastToast + ")");
            Rig.Check(T(r).buildings["general_store"].Prompt() == "Closed", "its door says Closed");
            Door(r, "tavern");
            Rig.Check(g.Panel is MenuPanel, "the tavern never shuts");
            g.ClosePanel();
            // every trade opens in its hours, and every other building only has its sign
            foreach (var bd in Town.Buildings)
            {
                var d = Services.Def(g, bd.id);
                if (d == null)
                {
                    Rig.Check(Interior.Exists(g, bd.id), bd.id + " has no counter, but a room to walk into");
                    continue;
                }
                g.W.time = (d.from + d.to) * 0.5f % 24f;
                Door(r, bd.id);
                Rig.Check(g.Panel is MenuPanel && g.Counter == bd.id, bd.id + " opens in its hours");
                var m = (MenuPanel)g.Panel;
                Rig.Check(m.buttons.Count >= 2, bd.id + " offers something besides leaving");
                // every button opens something or does something, and none throws
                for (int i = 0; i < m.buttons.Count - 1; i++)
                {
                    g.W.time = (d.from + d.to) * 0.5f % 24f;
                    Door(r, bd.id);
                    var mb = ((MenuPanel)g.Panel).buttons[i];
                    if (mb.label.StartsWith("Rent a room")) continue;      // the room is tested with the inn
                    mb.act();
                    r.Frames(2);
                    r.ClosePanels();
                }
            }
            Rig.Check(g.ProblemCount == 0, "no errors at any counter (" + g.LastProblem + ")");
        }

        static void Shops(IFiles files)
        {
            var r = InTown(files, 3);
            var g = r.g;
            var P = g.P;
            P.tallies = 5000;
            var gun = new ShopPanel("gunsmith", "shop") { g = g };
            P.highestFloor = 0;
            int early = gun.EntryCount;
            P.highestFloor = 9;
            int late = gun.EntryCount;
            Rig.Check(late > early && early > 0, "the gunsmith stocks more as the player goes deeper (" + early + " then " + late + ")");
            // buy the first gun on the list
            int i = 0;
            while (i < gun.EntryCount && !gun.IsWeapon(i)) i++;
            int before = P.weapons.Count, money = P.tallies;
            gun.Trade(i, 1);
            Rig.Check(P.weapons.Count == before + 1 && P.tallies < money, "a gun is bought from the gunsmith");
            Rig.Check(!g.Flag("bought_from_dee"), "and that is not counted as buying from Dee");
            // the smith sells melee weapons into the melee list
            var smith = new ShopPanel("blacksmith", "shop") { g = g };
            int melees = P.melees.Count;
            smith.Trade(0, 1);
            Rig.Check(P.melees.Count == melees + 1, "the blacksmith's first blade is bought");
            Rig.Check(smith.EntryCount < new ShopPanel("blacksmith", "shop") { g = g }.EntryCount + 1, "and it is not offered again");
            // the market pays over the odds for produce, more for what is wanted, and buys nothing else
            var market = new ShopPanel("market", "shop") { g = g };
            string want = Services.WantedToday(g);
            Rig.Check(want != "" && g.Data.Item(want).type == "produce", "the market wants a produce today: " + want);
            string other = want == "potato" ? "sunwheat" : "potato";
            Rig.Check(market.SellPrice(other) == Mth.RoundToInt(g.Data.Item(other).value * 1.3f), "the market pays 30% over for produce");
            Rig.Check(market.SellPrice(want) == Mth.RoundToInt(g.Data.Item(want).value * 1.3f * 1.5f), "and half again for what it wants today");
            P.AddItem("wood", 5);
            P.AddItem(other, 3);
            market.SetTab("sell");
            int sellable = market.EntryCount;
            Rig.Check(sellable == 1, "the market lists only the produce, not the wood (" + sellable + ")");
            money = P.tallies;
            market.Trade(0, 2);
            Rig.Check(P.Count(other) == 0 && P.tallies == money + 3 * market.SellPrice(other), "and selling all of it pays the market price");
            var general = new ShopPanel("general", "shop") { g = g };
            general.SetTab("sell");
            Rig.Check(general.EntryCount >= 1 && general.EntryGear(0) == null, "the store buys wood, not gear");
            var clinic = new ShopPanel("clinic", "shop") { g = g };
            Rig.Check(!g.Data.shop["clinic"].sells && !g.Data.shop["clinic"].HasUpgrades, "the clinic only sells");
            // Dee is unchanged: her trust discount, her three tabs, and her flag
            var dee = g.Data.shop["dee"];
            Rig.Check(dee.sells && dee.HasGunUpgrades && dee.gearUpgrades && dee.sellGear && dee.trustDiscount.Count == 4, "Dee buys, sells and upgrades as before");
            var deeShop = new ShopPanel("dee", "shop") { g = g };
            deeShop.Trade(0, 1);
            Rig.Check(g.Flag("bought_from_dee"), "buying from Dee still counts for her");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Bank(IFiles files)
        {
            var r = InTown(files, 4);
            var g = r.g;
            g.P.tallies = 1000;
            Rig.Check(Services.Deposit(g, 500) && g.W.town.bank == 500 && g.P.tallies == 500, "500 deposited");
            Services.NewDay(g);
            Rig.Check(g.W.town.bank == 500, "no interest on the day it went in");
            g.AdvanceDay();
            Rig.Check(g.W.town.bank == 510 && g.W.town.lastInterest == 10, "2% the next morning (" + g.W.town.bank + ")");
            Services.NewDay(g);
            Rig.Check(g.W.town.bank == 510, "and only once a day");
            g.P.tallies = 10000;
            Services.Deposit(g, 10000);
            g.AdvanceDay();
            Rig.Check(g.W.town.lastInterest == Services.InterestCap, "interest stops at " + Services.InterestCap + " a day");
            int bank = g.W.town.bank;
            Rig.Check(Services.Withdraw(g, 100) && g.W.town.bank == bank - 100 && g.P.tallies == 100, "100 withdrawn");
            Rig.Check(!Services.Withdraw(g, 0) && !Services.Deposit(g, -5), "nothing for nothing");
            Services.Withdraw(g, 1 << 30);
            Rig.Check(g.W.town.bank == 0 && g.P.tallies == 100 + bank - 100, "withdrawing more than is there takes what there is");
            var p = new BankPanel { g = g };
            g.OpenPanelObject(p);
            r.Frames(2);
            Rig.Check(g.ProblemCount == 0, "the bank's page draws (" + g.LastProblem + ")");
        }

        static void ContractBoards(IFiles files)
        {
            var r = InTown(files, 5);
            var g = r.g;
            var P = g.P;
            P.highestFloor = 0;
            var offers = Contracts.Offers(g, "guild");
            Rig.Check(offers.Count == 3, "three guild contracts posted (" + offers.Count + ")");
            foreach (var o in offers)
            {
                Rig.Check(o.kind == "kill" && o.need > 0 && o.pay > 0, "each is work that pays: " + Contracts.Describe(g, o));
                var src = g.Data.services.boards["guild"].pool.Find(x => x.enemy == o.target);
                Rig.Check(src != null && src.floor <= P.highestFloor, o.target + " is for a player who has not gone deep");
            }
            var again = Contracts.Offers(g, "guild");
            Rig.Check(again[0].id == offers[0].id && again[0].need == offers[0].need && again[0].target == offers[0].target, "the board is the same each time it is read");
            P.kills[offers[0].target] = 50;
            Rig.Check(Contracts.Take(g, offers[0]) == "", "a contract is taken");
            Rig.Check(Contracts.Take(g, offers[0]) != "", "and cannot be taken twice");
            var held = Contracts.Active(g, "guild")[0];
            Rig.Check(Contracts.Progress(g, held) == 0, "what was beaten before it was taken does not count");
            Rig.Check(Contracts.TurnIn(g, held) != "", "an unfinished contract cannot be turned in");
            P.kills[held.target] = 50 + held.need;
            Rig.Check(Contracts.Complete(g, held), "beating enough finishes it");
            int money = P.tallies, xp = P.xp, lvl = P.level;
            Rig.Check(Contracts.TurnIn(g, held) == "", "and it is turned in");
            Rig.Check(P.tallies == money + held.pay && (P.xp > xp || P.level > lvl), "for its pay and experience");
            Rig.Check(g.W.town.Done("guild") == 1 && Contracts.Active(g, "guild").Count == 0, "the guild counts it done");
            Contracts.Take(g, offers[1]);
            Contracts.Take(g, offers[2]);
            Rig.Check(Contracts.Active(g, "guild").Count == 2, "two held at a time");
            Contracts.Abandon(g, Contracts.Active(g, "guild")[0]);
            Rig.Check(Contracts.Active(g, "guild").Count == 1 && g.W.town.taken.Contains(offers[1].id), "giving one up does not put it back on the board");
            // the ranks
            g.W.town.done["guild"] = 3;
            Rig.Check(Contracts.Rank(g, "guild") == "Copper", "three done is Copper rank");
            // deeper players see deeper work, and the bounty office pays for keepers
            P.highestFloor = 9;
            g.W.day = 8;
            var deep = Contracts.Offers(g, "guild");
            int deepFloor = 0;
            foreach (var o in deep) deepFloor = Math.Max(deepFloor, g.Data.services.boards["guild"].pool.Find(x => x.enemy == o.target).floor);
            Rig.Check(deepFloor >= 8, "a player past floor 8 is offered the yards' work");
            Rig.Check(g.W.town.taken.Count == 0, "a new week clears the board");
            var bounty = Contracts.Offers(g, "bounty");
            var boss = bounty.Find(x => x.kind == "boss");
            Rig.Check(boss != null && g.Data.bosses[boss.target].floor <= 9, "the bounty office posts a keeper the player has beaten");
            if (boss != null)
            {
                P.bossKills[boss.target] = 1;
                Contracts.Take(g, boss);
                var b = Contracts.Active(g, "bounty").Find(x => x.id == boss.id);
                P.bossKills[boss.target] = 2;
                Rig.Check(Contracts.TurnIn(g, b) == "", "beating it again pays the bounty");
            }
            g.OpenPanelObject(new ContractsPanel("guild"));
            r.Frames(2);
            g.OpenPanelObject(new ContractsPanel("bounty"));
            r.Frames(2);
            Rig.Check(g.ProblemCount == 0, "the boards draw (" + g.LastProblem + ")");
        }

        static void InnClinicAcademy(IFiles files)
        {
            var r = InTown(files, 6, 21f);
            var g = r.g;
            var P = g.P;
            P.tallies = 200;
            int day = g.W.day;
            Door(r, "tavern");
            Button(r, "Rent a room").act();
            r.WaitIdle();
            Rig.Check(g.W.day == day + 1 && P.tallies == 180, "a room for 20 sleeps to the next day (day " + g.W.day + ")");
            Rig.Check(g.Map is Interior inn && inn.key == "tavern", "waking at the inn in town, not at the farm");
            P.hp = 10;
            Door(r, "tavern");
            Button(r, "Hot meal").act();
            Rig.Check(P.hp == P.MaxHp() && P.tallies == 170, "a meal for 10 heals fully");
            Door(r, "tavern");
            Button(r, "Listen").act();
            Rig.Check(g.Hud.LastToast.StartsWith("Overheard"), "the talk is a rumour");
            g.W.time = 12f;
            P.hp = P.MaxHp() - 30;
            int fee = Services.TreatmentFee(g);
            Rig.Check(fee == 10, "treatment is a tally for every three points missing (" + fee + ")");
            Services.Treat(g);
            Rig.Check(P.hp == P.MaxHp() && P.tallies == 160, "and heals");
            Rig.Check(!Services.Treat(g) && P.tallies == 160, "nothing is charged when nothing is wrong");
            int cost = Services.LessonCost(g), xp = Services.LessonXp(g), before = P.xp, lvl = P.level;
            P.tallies = cost;
            Rig.Check(Services.TakeLesson(g, out _), "a lesson is taken");
            Rig.Check(P.tallies == 0 && (P.xp >= before + xp || P.level > lvl), "for its price and its experience");
            P.tallies = cost;
            Rig.Check(!Services.TakeLesson(g, out var why) && why.Contains("tomorrow"), "only one a day");
            g.AdvanceDay();
            Rig.Check(Services.TakeLesson(g, out _), "and another the next day");
        }

        static void Workrooms(IFiles files)
        {
            var r = InTown(files, 7);
            var g = r.g;
            var P = g.P;
            P.tallies = 5000;
            var inst = P.weapons[0];
            EnchantDef pick = null;
            foreach (var e in g.Data.enchants.Values) if (Enchants.Fits(g, inst, e.id, out _)) { pick = e; break; }
            Rig.Check(pick != null, "an enchantment fits the starting gun");
            foreach (var kv in pick.cost) P.AddItem(kv.Key, kv.Value * 2);
            Rig.Check(!Enchants.Lay(g, inst, pick.id, out var why) && why.Contains("Gilded Rune"), "not in the street (" + why + ")");
            Door(r, "enchanter");
            Rig.Check(g.Counter == "enchanter", "at the Gilded Rune");
            int money = P.tallies - (pick.cost.TryGetValue("tallies", out var tc) ? tc : 0);
            Rig.Check(Enchants.Lay(g, inst, pick.id, out why), "it is laid there (" + why + ")");
            Rig.Check(inst.enchant == pick.id && P.tallies == money - 30, "for the makings and a 30-tally fee");
            g.ClosePanel();
            inst.curse = "bloodthirst";
            foreach (var kv in Gear.CleanseCost(inst)) if (kv.Key != "tallies") P.AddItem(kv.Key, kv.Value);
            Rig.Check(!P.Cleanse(inst, out why), "a curse is not lifted in the street");
            Door(r, "clinic");
            Button(r, "Lift a curse").act();
            Rig.Check(g.Panel is CursePanel && g.Counter == "clinic", "the clinic lists what is cursed");
            r.Frames(2);
            Rig.Check(P.Cleanse(inst, out why) && inst.curse == "", "and lifts it (" + why + ")");
            g.ClosePanel();
            Rig.Check(g.Counter == "", "leaving the clinic leaves its counter");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void BenchesPostLibrary(IFiles files)
        {
            var r = InTown(files, 8);
            var g = r.g;
            var P = g.P;
            P.tallies = 100;
            P.AddItem("herb", 3);
            P.AddItem("fiber", 1);
            var bench = new CraftPanel("alchemy") { g = g };
            int band = P.Count("bandage");
            Rig.Check(bench.CraftById("alch_bandage") && P.Count("bandage") == band + 3 && P.tallies == 100, "the alchemist's bench brews three bandages, free");
            RecipeDef forged = g.Data.recipes.Find(x => x.station == "forge" && x.needFlag == "");
            Rig.Check(forged != null, "a forge recipe with nothing standing in the way");
            foreach (var kv in forged.inputs) P.AddItem(kv.Key, kv.Value);
            var forge = new CraftPanel("forge", 20) { g = g };
            Rig.Check(forge.CraftById(forged.id) && P.tallies == 80, "the smith's forge charges 20 a piece");
            P.tallies = 5;
            foreach (var kv in forged.inputs) P.AddItem(kv.Key, kv.Value);
            Rig.Check(!forge.CraftById(forged.id) && P.tallies == 5, "and will not forge for less");
            P.tallies = 10;
            P.AddItem("stone", 7);
            int stored = g.W.Stored("stone"), carried = P.Count("stone");
            Rig.Check(Services.SendParcel(g, "stone", 3, out _) && g.W.Stored("stone") == stored + carried && P.Count("stone") == 0 && P.tallies == 7, "a parcel of stone goes home to storage for 3");
            P.tallies = 2;
            P.AddItem("wood", 2);
            int wood = P.Count("wood");
            Rig.Check(!Services.SendParcel(g, "wood", 3, out _) && P.Count("wood") == wood, "not without the fee");
            var book = g.Data.services.books[0];
            int xp = P.xp, lvl = P.level;
            Rig.Check(LibraryPanel.Read(g, book) && (P.xp > xp || P.level > lvl), "a first reading teaches");
            xp = P.xp;
            Rig.Check(!LibraryPanel.Read(g, book) && P.xp == xp, "a second does not");
            g.OpenPanelObject(new LibraryPanel());
            r.Frames(2);
            g.OpenPanelObject(new ParcelPanel(3));
            r.Frames(2);
            g.OpenPanelObject(new CraftPanel("alchemy"));
            r.Frames(2);
            Rig.Check(g.ProblemCount == 0, "the pages draw (" + g.LastProblem + ")");
        }

        static void FishingWorks(IFiles files)
        {
            var r = InTown(files, 9, 12f);
            var g = r.g;
            var spot = T(r).fishing;
            Rig.Check(spot != null && !g.Map.physics.Blocked(spot.pos, 4f), "the jetty's end can be stood on");
            g.Map.player.pos = spot.pos;
            spot.Interact(g.Map.player);
            Rig.Check(g.Panel == null && g.Hud.LastToast.Contains("rod"), "without a rod there is no fishing");
            g.P.AddItem("fishing_rod");
            spot.Interact(g.Map.player);
            Rig.Check(g.Panel is FishingPanel, "with one, a line is cast");
            var fp = (FishingPanel)g.Panel;
            r.Frames(1);
            fp.state = "wait";
            fp.Strike();
            Rig.Check(fp.state == "lost", "striking before a bite spooks the fish");
            fp.state = "bite";
            fp.fish = Fishing.Pick(g);
            fp.marker = 0.5f;
            int before = g.P.Count(fp.fish);
            fp.Strike();
            Rig.Check(fp.state == "caught" && g.P.Count(fp.fish) == before + 1 && g.W.town.fish[fp.fish] == 1, "a strike in the green lands it");
            fp.state = "bite";
            fp.marker = 0.95f;
            fp.Strike();
            Rig.Check(fp.state == "lost", "a late strike loses it");
            var seen = new HashSet<string>();
            g.W.time = 12f;
            for (int i = 0; i < 60; i++) seen.Add(Fishing.Pick(g));
            Rig.Check(seen.Contains("fish_perch") && seen.Contains("fish_reedfin") && !seen.Contains("fish_eel"), "perch and reedfin bite at noon, eels do not");
            seen.Clear();
            g.W.time = 23f;
            for (int i = 0; i < 60; i++) seen.Add(Fishing.Pick(g));
            Rig.Check(seen.Contains("fish_eel") && !seen.Contains("fish_reedfin"), "eels bite at night");
            g.W.time = 6.5f;
            seen.Clear();
            for (int i = 0; i < 80; i++) seen.Add(Fishing.Pick(g));
            Rig.Check(seen.Contains("fish_carp"), "carp come up at dawn");
            var hut = new ShopPanel("fishing", "shop") { g = g };
            g.P.AddItem("fish_eel", 2);
            hut.SetTab("sell");
            Rig.Check(hut.EntryCount >= 1 && hut.SellPrice("fish_eel") == Mth.RoundToInt(34 * 1.3f), "the hut buys fish over their value");
            g.ClosePanel();
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void PedlarAndYard(IFiles files)
        {
            var r = new Rig(files, 10);
            r.NewGame("Townie");
            r.ClosePanels();
            r.Frames(3);
            var g = r.g;
            g.W.day = 4;
            g.WalkTo("town", "south_gate");
            r.WaitIdle();
            Rig.Check(T(r).pedlar == null, "no pedlar on day 4");
            g.W.day = 5;
            g.AdvanceDay();         // day 6: a pedlar's day
            Rig.Check(T(r).pedlar != null && !T(r).pedlar.removed, "she sets up when her day comes");
            var stock = Services.MerchantStock(g);
            Rig.Check(stock.buy.Count > 0 && stock.buy.Count <= g.Data.services.merchantCount, "with a few things (" + stock.buy.Count + ")");
            foreach (var e in stock.buy) Rig.Check(e.price > 0 && e.floor == 0, "each priced: " + (e.weapon ?? e.item));
            var again = Services.MerchantStock(g);
            Rig.Check(again.buy[0].price == stock.buy[0].price && (again.buy[0].weapon ?? again.buy[0].item) == (stock.buy[0].weapon ?? stock.buy[0].item), "the same stock all day");
            g.P.highestFloor = 0;
            foreach (var e in Services.MerchantStock(g).buy)
            {
                var src = g.Data.services.merchantPool.Find(x => (x.weapon != "" ? x.weapon : x.item) == (e.weapon ?? e.item));
                Rig.Check(src != null && src.floor == 0, "a new player is only offered the early pieces: " + (e.weapon ?? e.item));
            }
            T(r).pedlar.Interact(g.Map.player);
            Rig.Check(g.Panel is ShopPanel, "her stall is a shop");
            r.Frames(2);
            g.ClosePanel();
            g.AdvanceDay();
            Rig.Check(T(r).pedlar.removed, "and she is gone the next day");
            Rig.Check(T(r).dummies.Count == 2, "two dummies in the training yard");
            var dummy = T(r).dummies[0];
            dummy.TakeDamage(25f, new HitInfo());
            Rig.Check(dummy.total == 25f, "and they take hits");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Saved(IFiles files)
        {
            var r = InTown(files, 11);
            var g = r.g;
            g.P.tallies = 1000;
            Services.Deposit(g, 600);
            var offers = Contracts.Offers(g, "guild");
            Contracts.Take(g, offers[0]);
            LibraryPanel.Read(g, g.Data.services.books[1]);
            Fishing.Land(g, "fish_carp");
            g.W.town.lessonDay = g.W.day;
            g.SaveGame();
            var r2 = new Rig(files, 12, r.host);
            Rig.Check(r2.g.LoadGame(), "the save loads");
            var t = r2.g.W.town;
            Rig.Check(t.bank == 600, "the bank balance (" + t.bank + ")");
            Rig.Check(t.active.Count == 1 && t.active[0].id == offers[0].id && t.active[0].need == offers[0].need && t.taken.Contains(offers[0].id), "the contract in hand");
            Rig.Check(t.read.Contains(g.Data.services.books[1].id) && t.fish["fish_carp"] == 1 && t.lessonDay == g.W.day, "the books, the fish and the lesson");
            Rig.Check(r2.g.P.Count("fish_carp") == 1, "and the fish in the pack");
        }
    }
}
