// Tests for Phase 7: the economy behind the counters (stock and restocking,
// supply and demand, the larder), the keepers' trust (discounts, custom,
// gifts, what they keep back, the recipes their requests teach) and the
// village's development (the Town Hall's projects, each finished into the
// world, and the town's regard).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class EconomyTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("economy: shelves hold so many and sell out, restock each morning, rare things are few and slow; Dee's bench and the pedlar", Stock);
            Add("economy: selling floods a market and each more fetches less, easing overnight; the capital is a market of its own; the bin pays as ever", Demand);
            Add("economy: a poor harvest empties the larder; short of food, food costs more and produce fetches more; selling produce refills it", Larder);
            Add("keepers: trust lowers prices and raises what they pay; custom earns trust; a gift a day, loved ones most; what they keep back for friends", Keepers);
            Add("keepers: their requests teach recipes and open stock: Bram's smelting, Hob's bulk packs, Gwen's plans for the cottages", Requests);
            Add("village: projects take what is given a little at a time and finish into the world; the forest's beasts; reputation; all kept in the save", Village);
            return t;
        }

        static Rig Start(IFiles files, long seed, float hour = 12f)
        {
            var r = new Rig(files, seed);
            r.NewGame("Trader");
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

        static Town InTown(Rig r)
        {
            if (!(r.g.Map is Town)) Go(r, "town", "south_gate");
            return (Town)r.g.Map;
        }

        /// Walk into a building of Farrowgate and speak to the keeper at the counter.
        static Npc Counter(Rig r, string key)
        {
            var town = InTown(r);
            var b = town.buildings[key];
            town.player.pos = b.DoorAt + new Vec2(0, 8);
            b.Interact(town.player);
            r.WaitIdle();
            r.ClosePanels();
            var room = (Interior)r.g.Map;
            var k = room.Keeper();
            if (k == null) return null;
            room.player.pos = k.pos + new Vec2(0, 20);
            k.Interact(room.player);
            return k;
        }

        static void Out(Rig r)
        {
            if (r.g.Map is Interior room) { r.ClosePanels(); Go(r, room.settlement, "door:" + room.key); }
        }

        static MenuButton Button(Rig r, string startsWith)
        {
            if (!(r.g.Panel is MenuPanel m)) return null;
            foreach (var b in m.buttons) if (b.label.StartsWith(startsWith)) return b;
            return null;
        }

        /// A produce the market does not want today (so its price is the plain one).
        static string Plain(Game g)
        {
            foreach (var id in new[] { "potato", "sunwheat", "stitchleaf", "tallowbean" }) if (id != Services.WantedToday(g)) return id;
            return "potato";
        }

        // ------------------------------------------------------------ stock

        static void Stock(IFiles files)
        {
            var r = Start(files, 11);
            var g = r.g;
            var P = g.P;
            P.tallies = 5000;
            var shop = new ShopPanel("general", "shop") { g = g };
            int i = shop.IndexOf("seed_potato");
            int full = shop.Left(i), had = P.Count("seed_potato");
            Rig.Check(i >= 0 && full == Economy.DefaultStock(8), "a cheap thing is held a dozen deep (" + full + ")");
            for (int k = 0; k < full; k++) shop.Trade(shop.IndexOf("seed_potato"), 1);
            Rig.Check(P.Count("seed_potato") == had + full && shop.Left(shop.IndexOf("seed_potato")) == 0, "and can be bought until the shelf is bare");
            int money = P.tallies;
            shop.Trade(shop.IndexOf("seed_potato"), 1);
            Rig.Check(P.tallies == money && P.Count("seed_potato") == had + full, "sold out, nothing more is sold");
            g.AdvanceDay();
            Rig.Check(shop.Left(shop.IndexOf("seed_potato")) == full / 4, "a quarter of the shelf comes back each morning (" + shop.Left(shop.IndexOf("seed_potato")) + ")");
            for (int d = 0; d < 5; d++) g.AdvanceDay();
            Rig.Check(shop.Left(shop.IndexOf("seed_potato")) == full, "and no more than a full shelf");
            // a rare thing: one at a time, and slow to come back
            var rare = new ShopEntry { item = "rootglass", price = 900 };
            Rig.Check(Economy.Left(g, "test_shop", rare) == 1, "a rare thing is held one at a time");
            Economy.Bought(g, "test_shop", rare);
            Rig.Check(Economy.Left(g, "test_shop", rare) == 0, "bought, it is gone");
            g.AdvanceDay();
            Rig.Check(Economy.Left(g, "test_shop", rare) == 0, "and not back the next morning");
            g.AdvanceDay();
            Rig.Check(Economy.Left(g, "test_shop", rare) == 1, "but the one after");
            // what is kept back for trust or a deed is a shelf of its own
            var open = new ShopEntry { item = "glowcap", n = 2, price = 30 };
            var kept = new ShopEntry { item = "glowcap", n = 2, price = 26, trust = 1 };
            Rig.Check(Economy.Key("alchemist", open) != Economy.Key("alchemist", kept), "a trusted customer's shelf is kept apart from the open one");
            // Dee's bench never runs out
            var dee = new ShopPanel("dee", "shop") { g = g };
            int di = dee.IndexOf("seed_potato");
            had = P.Count("seed_potato");
            for (int k = 0; k < 20; k++) dee.Trade(di, 1);
            Rig.Check(dee.Left(di) == -1 && P.Count("seed_potato") == had + 20, "Dee's bench never runs out, as before");
            // the pedlar's stall: a few of each, for the day only
            while (!Services.MerchantHere(g)) g.AdvanceDay();
            var stall = new ShopPanel("merchant", "shop", Services.MerchantStock(g)) { g = g };
            int left0 = stall.EntryCount > 0 ? stall.Left(0) : -1;
            Rig.Check(stall.EntryCount > 0 && (left0 >= 1 || stall.IsWeapon(0)), "the pedlar holds only a few of each (" + left0 + ")");
            if (left0 >= 1)
            {
                stall.Trade(0, 1);
                Rig.Check(stall.Left(0) == left0 - 1, "and each sale takes one from the stall");
            }
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        // ------------------------------------------------------------ supply and demand

        static void Demand(IFiles files)
        {
            var r = Start(files, 12);
            var g = r.g;
            var P = g.P;
            string id = Plain(g);
            var def = g.Data.Item(id);
            var market = new ShopPanel("market", "shop") { g = g };
            market.SetTab("sell");
            var emporium = new ShopPanel("royal_emporium", "shop") { g = g };
            int p0 = market.SellPrice(id), cap = Economy.Absorbs(def.value), e0 = emporium.SellPrice(id);
            Rig.Check(market.SaleValue(id, cap) == p0 * cap, "the market takes " + cap + " " + def.name + " a day at its full price");
            int n = cap * 2 + 6;
            P.AddItem(id, n);
            int total = market.SaleValue(id, n);
            Rig.Check(total < p0 * n && total >= p0 * n / 2, "past that, each more fetches less (" + total + " for " + n + ", not " + p0 * n + ")");
            int money = P.tallies;
            market.Trade(market.IndexOf(id), 2);
            Rig.Check(P.tallies == money + total && P.Count(id) == 0, "selling the lot pays what it was said to");
            Rig.Check(Economy.Glut(g, "town", id) == n, "and the market remembers how much came in");
            g.W.town.larder = Economy.LarderStart;          // the larder filled too; hold it still to see the glut alone
            int glutted = market.SellPrice(id);
            Rig.Check(glutted < p0 && Economy.Glutted(g, "market", id), "the next one fetches less (" + glutted + " < " + p0 + ")");
            Rig.Check(emporium.SellPrice(id) == e0, "the capital is a market of its own: its price is untouched");
            g.AdvanceDay();
            g.W.town.larder = Economy.LarderStart;
            Rig.Check(Economy.Glut(g, "town", id) == n / 2 && market.SellPrice(id) >= glutted, "overnight the glut halves");
            for (int d = 0; d < 6; d++) g.AdvanceDay();
            g.W.town.larder = Economy.LarderStart;
            Rig.Check(market.SellPrice(id) == p0 || id == Services.WantedToday(g), "and after a few days it has passed");
            // the farm's shipping bin pays as it always has
            var bin = new ShopPanel("dee", "bin") { g = g };
            Rig.Check(bin.SellPrice(id) == def.value && bin.SaleValue(id, 100) == def.value * 100, "the shipping bin pays the value, however much goes in");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        // ------------------------------------------------------------ the larder

        static void Larder(IFiles files)
        {
            var r = Start(files, 13);
            var g = r.g;
            var P = g.P;
            var t = g.W.town;
            Rig.Check(Economy.Harvest(g) == "fair" && Economy.Larder(g) == "steady", "a new farm's first week: a fair harvest and a steady larder");
            var inn = Services.Def(g, "tavern");
            Rig.Check(Services.MealPrice(g, inn) == inn.meal, "a meal at its usual price");
            string id = Plain(g);
            var market = new ShopPanel("market", "shop") { g = g };
            int steady = market.SellPrice(id);
            // a poor week comes round now and then: the larder sinks toward a shortage
            int day = 8;
            while (day < 800) { g.W.day = day; if (Economy.Harvest(g) == "poor") break; day++; }
            Rig.Check(Economy.Harvest(g) == "poor", "some weeks the town's own harvest is poor (day " + day + ")");
            t.econDay = g.W.day;
            t.larder = 520;
            for (int d = 0; d < 6 && Economy.Harvest(g) == "poor"; d++) g.AdvanceDay();
            Rig.Check(t.larder < 450, "in a poor week the larder runs down (" + t.larder + ")");
            t.larder = 150;
            Rig.Check(Economy.Larder(g) == "shortage", "until there is a shortage");
            Rig.Check(Services.MealPrice(g, inn) == Mth.RoundToInt(inn.meal * 1.3f), "food costs more: a meal is " + Services.MealPrice(g, inn));
            int shortP = market.SellPrice(id);
            Rig.Check(shortP > steady || id == Services.WantedToday(g), "and produce fetches more (" + shortP + " > " + steady + ")");
            // the player's produce fills it
            P.AddItem(id, 30);
            market.SetTab("sell");
            int before = t.larder;
            market.Trade(market.IndexOf(id), 2);
            Rig.Check(t.larder == before + g.Data.Item(id).value * 30 / 2, "produce sold in Farrowgate goes into its larder (" + before + " -> " + t.larder + ")");
            // the capital's kitchens do not follow Farrowgate's larder
            t.larder = 100;
            int capMeal = 0;
            foreach (var kv in g.Data.services.services) if (kv.Value.kind == "inn" && Settlements.MapOf(kv.Key) == "capital") capMeal = Services.MealPrice(g, kv.Value) - kv.Value.meal;
            Rig.Check(capMeal == 0, "the capital's meals keep their price");
            // a full larder: food is cheap, produce fetches less
            t.larder = 900;
            Rig.Check(Economy.Larder(g) == "plenty" && Services.MealPrice(g, inn) < inn.meal, "with plenty, food is cheaper");
            Rig.Check(Economy.LarderWords(g).Contains("full") && Economy.HarvestLine(g) != "", "the market's keeper says how the larder stands");
            // widened fields keep it fuller
            int settles = Economy.Settles(g);
            t.projects.Add("fields");
            Rig.Check(Economy.Settles(g) == settles + 120, "the widened community fields keep the larder fuller");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        // ------------------------------------------------------------ keepers

        static void Keepers(IFiles files)
        {
            var r = Start(files, 14);
            var g = r.g;
            var P = g.P;
            P.tallies = 20000;
            P.highestFloor = 0;
            Rig.Check(Economy.KeeperOf(g, "blacksmith") == "bram" && Economy.KeeperOf(g, "royal_smith") != "" && Economy.KeeperOf(g, "merchant") == "", "every counter's shop knows its keeper");
            var smith = new ShopPanel("blacksmith", "shop") { g = g };
            int i = smith.IndexOf("copper_ore", 3);
            int p0 = smith.PriceAt(i);
            Rig.Check(smith.IndexOf("rare_metal") < 0, "what Bram keeps back is not on the open shelf");
            // custom: money spent at his counter earns trust, a little a day
            for (int k = 0; k < 12; k++) smith.Trade(smith.IndexOf("copper_ore", 3), 1);
            Rig.Check(g.NpcMemory("bram").points == Economy.CustomPerDay, "spending at his counter earned " + g.NpcMemory("bram").points + " trust today, and no more (bought " + P.Count("copper_ore") + ", spent " + (20000 - P.tallies) + ", carried " + g.NpcMemory("bram").spent + ")");
            g.AdvanceDay();
            smith.Trade(smith.IndexOf("copper_ore", 3), 1);
            Rig.Check(g.NpcMemory("bram").points == Economy.CustomPerDay, "custom carries over to the next day");
            // trust lowers his prices and raises what he pays, and opens what he keeps back
            g.NpcMemory("bram").points = g.Data.npcs["bram"].trustThresholds[2];
            smith = new ShopPanel("blacksmith", "shop") { g = g };
            Rig.Check(smith.PriceAt(smith.IndexOf("copper_ore", 3)) == (int)Math.Ceiling(p0 * 0.9f - 0.0001f), "trusted, his prices are 10% lower (" + smith.PriceAt(smith.IndexOf("copper_ore", 3)) + ")");
            Rig.Check(smith.IndexOf("rare_metal") >= 0, "and he sells rare metal to a friend before the floors would");
            smith.SetTab("sell");
            P.AddItem("rare_metal", 1);
            Rig.Check(smith.SellPrice("rare_metal") > g.Data.Item("rare_metal").value, "and pays more for what he buys");
            // gifts: one a day each, the loved worth most
            var st = g.NpcMemory("bram");
            int pts = st.points;
            P.AddItem("rare_metal", 2);
            bool gave = Economy.Gift(g, "bram", "rare_metal", out var line);
            Rig.Check(Economy.GiftWorth(g, "bram", "rare_metal") == 3 && gave && st.points == pts + 3, "a loved gift is worth three trust (" + line + ")");
            Rig.Check(!Economy.Gift(g, "bram", "rare_metal", out var again) && again.Contains("today"), "one gift a day");
            g.AdvanceDay();
            P.AddItem("scrap", 1);
            Rig.Check(Economy.Gift(g, "bram", "scrap", out _) && st.points == pts + 5, "a liked one, two");
            g.AdvanceDay();
            P.AddItem("potato", 1);
            Rig.Check(Economy.Gift(g, "bram", "potato", out _) && st.points == pts + 6, "anything else, one");
            Rig.Check(!Economy.Giftable(g, "tallies") && !Economy.Giftable(g, "fishing_rod"), "money and tools are not gifts");
            foreach (var kv in g.Data.npcs)
                foreach (var x in kv.Value.loves) Rig.Check(x.StartsWith("type:") || g.Data.items.ContainsKey(x), kv.Key + " loves something real: " + x);
            // every exclusive entry is for something real, at a shop with a keeper to trust
            foreach (var kv in g.Data.shop)
                foreach (var e in kv.Value.buy)
                    if (e.trust > 0) Rig.Check(Economy.KeeperOf(g, kv.Key) != "", kv.Key + " keeps " + (e.item ?? e.weapon) + " back for a trusted customer, and has a keeper to trust");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        // ------------------------------------------------------------ merchant requests

        static void Requests(IFiles files)
        {
            var r = Start(files, 15, 11f);
            var g = r.g;
            var P = g.P;
            P.inv.Clear();
            var forge = new CraftPanel("forge") { g = g };
            P.AddItem("copper_ore", 5); P.AddItem("scrap", 3); P.AddItem("wood", 4);
            Rig.Check(!forge.CraftById("smelt_rare_metal") && P.Count("rare_metal") == 0, "nobody can smelt rare metal before Bram teaches it");
            var bram = Counter(r, "blacksmith");
            r.ClosePanels();
            Rig.Check(bram != null && bram.npcId == "bram", "Bram is at his counter");
            g.NpcMemory("bram").points = g.Data.npcs["bram"].trustThresholds[1];
            g.OpenDialogue(bram);
            var talk = (DialoguePanel)g.Panel;
            talk.StepOffer();
            Rig.Check(g.NpcMemory("bram").stepActive, "trusted a little, he asks for fuel for the forge");
            P.AddItem("scrap", 12); P.AddItem("copper_ore", 8);
            talk.StepTurnIn();
            Rig.Check(g.Flag("recipe_smelt") && g.NpcMemory("bram").step == 1, "brought, he teaches the smelting");
            r.ClosePanels();
            int rm = P.Count("rare_metal");
            P.AddItem("copper_ore", 5); P.AddItem("scrap", 3); P.AddItem("wood", 4);
            forge = new CraftPanel("forge") { g = g };
            Rig.Check(forge.CraftById("smelt_rare_metal") && P.Count("rare_metal") == rm + 1, "and rare metal can be smelted at a forge");
            // Hob's bulk packs, once his shelves are stocked
            var general = new ShopPanel("general", "shop") { g = g };
            Rig.Check(general.IndexOf("medkit", 3) < 0, "Hob keeps his bulk packs for suppliers");
            g.SetFlag("hob_supplier");
            general = new ShopPanel("general", "shop") { g = g };
            Rig.Check(general.IndexOf("medkit", 3) >= 0, "and sells them once you are one");
            // Gwen's plans open the cottages project
            var cottages = Development.Def(g, "cottages");
            g.W.town.projects.Add("market"); g.W.town.projects.Add("glasshouse"); g.W.town.projects.Add("walls");
            Rig.Check(!Development.Open(g, cottages, out var why) && why.Contains("Gwen"), "the cottages wait for Gwen's plans (" + why + ")");
            g.SetFlag("gwen_timber");
            Rig.Check(Development.Open(g, cottages, out _), "and are open once she has drawn them");
            // every request a keeper makes is for real things, and what it teaches is a real recipe
            var flags = new HashSet<string>();
            foreach (var rc in g.Data.recipes) if (rc.needFlag != "") flags.Add(rc.needFlag);
            foreach (var id in new[] { "bram", "sorrel", "nessa", "bryony" })
            {
                var stp = g.Data.npcs[id].chain[g.Data.npcs[id].chain.Count - 1];
                foreach (var kv in stp.need) Rig.Check(g.Data.items.ContainsKey(kv.Key), id + " asks for something real: " + kv.Key);
                Rig.Check(flags.Contains(stp.flag), id + "'s request teaches a recipe (" + stp.flag + ")");
            }
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        // ------------------------------------------------------------ village development

        static void Village(IFiles files)
        {
            var r = Start(files, 16, 12f);
            var g = r.g;
            var P = g.P;
            var t = g.W.town;
            P.inv.Clear();
            P.tallies = 200000;
            var ps = new ProjectsPanel { g = g };
            Rig.Check(g.Data.services.projects.Count >= 7, "the Town Hall has its projects (" + g.Data.services.projects.Count + ")");
            Rig.Check(Development.Level(g) == 0 && Development.LevelName(g, 0) != "", "a newcomer to Farrowgate");
            var town = InTown(r);
            int stalls = r.Count<Prop>(p => p.kind == "landmark" && p.data.skin.StartsWith("market_stall_"));
            Rig.Check(!town.buildings.ContainsKey("bakery") && Services.Def(g, "greenhouse") == null, "before: no bakery, and the glasshouse does not trade");
            // the market, a little at a time
            var market = Development.Def(g, "market");
            P.AddItem("wood", 15);
            Rig.Check(ps.Contribute(market) && Development.Given(g, market, "wood") == 15 && Development.Still(g, market, "wood") == 25 && !Development.Done(g, "market"), "what is carried is given, and the rest is still wanted");
            Rig.Check(!ps.Contribute(market) && ps.Said.Contains("nothing"), "with nothing more to give, it says so");
            P.AddItem("wood", 30); P.AddItem("stone", 20);
            ps.Contribute(market);
            Rig.Check(Development.Done(g, "market") && g.Flag("town_market") && P.Count("wood") == 5, "given the rest, it is done (and only what was wanted was taken)");
            Go(r, "road", "west");
            town = InTown(r);
            Rig.Check(r.Count<Prop>(p => p.kind == "landmark" && p.data.skin.StartsWith("market_stall_")) == stalls + 4, "four new stalls stand by the square");
            Rig.Check(new ShopPanel("market", "shop") { g = g }.IndexOf("seed_potato", 5) >= 0, "and the Market Hall sells seed by the bundle");
            // the glasshouse opens as a trade
            P.AddItem("wood", 20); P.AddItem("fiber", 12); P.AddItem("stone", 10);
            ps.Contribute(Development.Def(g, "glasshouse"));
            Rig.Check(Development.Done(g, "glasshouse") && Services.Def(g, "greenhouse") != null, "the glasshouse is restored");
            g.W.time = 10f;
            Go(r, "road", "west");
            var mae = Counter(r, "greenhouse");
            Rig.Check(mae != null && mae.npcId == "mae" && Button(r, "Buy and sell") != null, "Mae trades from it in the day");
            r.ClosePanels();
            Out(r);
            Rig.Check(Development.Level(g) == 1, "Farrowgate knows you a little better (" + Development.Points(g) + " points)");
            // the walls: raids come less often
            P.AddItem("stone", 60); P.AddItem("copper_ore", 10); P.AddItem("scrap", 10);
            ps.Contribute(Development.Def(g, "walls"));
            Rig.Check(Development.Done(g, "walls"), "the walls are manned");
            Go(r, "town", "south_gate");
            Rig.Check(((Town)g.Map).watch.Count == 2, "the watch is out in Farrowgate");
            Go(r, "home", "farm_east");
            var home = (Home)g.Map;
            home.raid.Begin();
            Rig.Check(g.W.nextRaidDay - g.W.day >= g.Data.farmRaid.gapMin + FarmRaid.WatchDelay, "and the next raid on the farm is further off (" + (g.W.nextRaidDay - g.W.day) + " nights)");
            home.raid.End(false, "");
            // the forest: beasts by night until ten are slain
            var forest = Development.Def(g, "forest");
            Rig.Check(Development.BeastsAbroad(g), "with the town asking, beasts roam the forest");
            g.W.time = 21f;
            Go(r, "forest", "south");
            var f = (Forest)g.Map;
            int slain = 0;
            for (int k = 0; k < 12000 && slain < forest.beasts; k++)
            {
                r.Frames(1);
                P.hp = P.MaxHp();
                foreach (var e in new List<Entity>(f.Group(Forest.BeastGroup)))
                {
                    e.TakeDamage(999999f, new HitInfo());
                    slain++;
                }
            }
            r.Frames(2);
            Rig.Check(t.beasts == forest.beasts, "each beast slain counts (" + t.beasts + " of " + forest.beasts + ")");
            Rig.Check(!Development.Done(g, "forest"), "but the wardens still want paying");
            ps.Contribute(forest);
            Rig.Check(Development.Done(g, "forest") && !Development.BeastsAbroad(g), "paid, the forest is clear");
            r.Frames(200);
            Rig.Check(f.CountGroup(Forest.BeastGroup) == 0, "and no more beasts come");
            Go(r, "town", "north_gate");
            Go(r, "forest", "south");
            Rig.Check(r.Find<Traveller>(x => x.name == "Forest warden") != null, "a warden keeps the trail");
            g.W.time = 12f;
            // the traders
            P.AddItem("tallowbean", 10); P.AddItem("sunwheat", 10);
            ps.Contribute(Development.Def(g, "traders"));
            Rig.Check(Development.Done(g, "traders") && Services.MerchantEvery(g) == g.Data.services.merchantEvery - 1 && Services.MerchantCount(g) == g.Data.services.merchantCount + 2, "the pedlar comes more often, with more to sell");
            // the cottages: Gwen's plans, then the town's money and materials
            g.SetFlag("gwen_timber");
            P.AddItem("wood", 80); P.AddItem("stone", 60); P.AddItem("fiber", 20);
            ps.Contribute(Development.Def(g, "cottages"));
            Rig.Check(Development.Done(g, "cottages"), "the cottages are built");
            P.AddItem("stitchleaf", 12); P.AddItem("herb", 12); P.AddItem("glowcap", 6);
            ps.Contribute(Development.Def(g, "beautify"));
            P.AddItem("seed_potato", 10); P.AddItem("seed_sunwheat", 10); P.AddItem("wood", 20);
            ps.Contribute(Development.Def(g, "fields"));
            int done = 0;
            foreach (var p in g.Data.services.projects) if (Development.Done(g, p.id)) done++;
            Rig.Check(done == g.Data.services.projects.Count, "every project can be finished (" + done + ")");
            Rig.Check(Development.Level(g) == g.Data.services.repThresholds.Count - 1, "and Farrowgate holds you in the highest regard: " + Development.LevelName(g, Development.Level(g)));
            var seed = new ShopEntry { item = "seed_potato", price = 8 };
            Rig.Check(Economy.Stock(g, "general", seed) > Economy.DefaultStock(8), "its shops carry more as it grows (" + Economy.Stock(g, "general", seed) + ")");
            // the town, grown: new buildings with their people, every door reached, by day and by night
            g.W.time = 10f;
            Go(r, "road", "west");
            town = InTown(r);
            foreach (var key in Settlements.Needs.Keys)
            {
                Rig.Check(town.buildings.ContainsKey(key), key + " stands");
                var path = town.Paths.Find(Settlements.GatePoint("town"), town.DoorStep(key));
                Rig.Check(path != null && path.Count > 0, "and its door is reached from the gate");
                Rig.Check(!town.physics.Blocked(town.buildings[key].DoorAt + new Vec2(0, 6), 3f), key + "'s door has open ground in front");
            }
            foreach (var id in new[] { "bryony", "cal", "juniper", "ned" })
                Rig.Check(town.people.Exists(p => p.npcId == id), id + " has moved in");
            var bryony = Counter(r, "bakery");
            Rig.Check(bryony != null && bryony.npcId == "bryony" && Button(r, "Buy and sell") != null, "the baker keeps her counter");
            r.ClosePanels();
            t.larder = 100;
            var bakery = new ShopPanel("bakery", "shop") { g = g };
            int bread = bakery.PriceAt(bakery.IndexOf("bread"));
            t.larder = 600;
            Rig.Check(bread > bakery.PriceAt(bakery.IndexOf("bread")), "her bread costs more when the town is short of food");
            Out(r);
            foreach (float hour in new[] { 10f, 23f })
            {
                g.W.time = hour;
                Go(r, "road", "west");
                InTown(r);
                r.Frames(20);
                Rig.Check(g.ProblemCount == 0, "the grown town draws at " + hour + ":00 (" + g.LastProblem + ")");
            }
            // all of it is kept
            P.AddItem("potato", 1);
            Economy.Gift(g, "hob", "potato", out _);
            g.SaveGame();
            var r2 = new Rig(files, 17, r.host);
            Rig.Check(r2.g.LoadGame(), "the save loads");
            var t2 = r2.g.W.town;
            Rig.Check(t2.projects.Count == t.projects.Count && t2.beasts == t.beasts && t2.larder == t.larder && t2.given.Count == t.given.Count, "projects, what was given, the beasts and the larder are kept");
            Rig.Check(r2.g.NpcMemory("hob").giftDay == g.W.day && r2.g.Flag("town_cottages"), "and the day's gift and the town's flags");
            Rig.Check(r2.g.ProblemCount == 0 && g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }
    }
}
