// The economy behind every counter (Phase 7 of the city plan):
//
//   Stock      a keeper holds so many of each thing and restocks a little
//              each morning; rare things are few and slow to come back.
//   Demand     what is sold in a settlement piles up there: past what its
//              market takes in a day, each more fetches less, and the glut
//              eases overnight. Farrowgate and the capital are two markets.
//   The larder Farrowgate's food: it settles each day toward what the town's
//              own fields give that week (a poor harvest now and then), and
//              produce sold there fills it. When it runs low, food costs more
//              and produce fetches more; when it is full, the other way about.
//   Keepers    a keeper's trust lowers their prices and raises what they pay,
//              and custom (money spent at their counter) earns trust slowly.
//
// What it remembers is in TownState (sold, soldDay, glut, larder, econDay).
// Dee's bench and the farm's shipping bin keep their own fixed prices.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class Economy
    {
        public const int LarderStart = 500, LarderMax = 1000;      // tenths of a point: 50.0 of 100
        public const int CustomEvery = 120, CustomPerDay = 2;       // tallies spent for a point of trust, and at most this many points a day
        static readonly float[] KeeperDiscount = { 0f, 0.05f, 0.10f, 0.12f };
        static readonly float[] KeeperBonus = { 0f, 0.03f, 0.06f, 0.08f };

        // ------------------------------------------------------------ whose shop, and where

        /// The trade whose counter sells from this shop (null for the stalls and Dee).
        public static ServiceDef ServiceOfShop(Game g, string shop)
        {
            foreach (var d in g.Data.services.services.Values)
                if (d.shop == shop) return d;
            return null;
        }

        /// The market a shop trades in: "town", "capital" or "farm" (Dee's), "" if unknown.
        public static string PlaceOf(Game g, string shop)
        {
            if (shop == null) return "";
            int at = shop.IndexOf('@');
            if (at >= 0) shop = shop.Substring(0, at);
            switch (shop)
            {
                case "dee": return "farm";
                case "merchant": return "town";
                case "royal_merchant": case "curios": return "capital";
            }
            var d = ServiceOfShop(g, shop);
            return d != null ? Settlements.MapOf(d.id) : "";
        }

        /// The person who keeps this shop's counter ("" for none).
        public static string KeeperOf(Game g, string shop)
        {
            if (shop == "dee") return "dee";
            var d = ServiceOfShop(g, shop);
            if (d == null) return "";
            foreach (var kv in g.Data.npcs)
                if (kv.Value.keeps == d.id) return kv.Key;
            return "";
        }

        static int KeeperLevel(Game g, string keeper) => keeper != "" && g.Data.npcs.ContainsKey(keeper) ? g.TrustLevel(keeper) : 0;

        // ------------------------------------------------------------ the keeper's trust

        /// Off the buying price: Dee's own table, or any other keeper's trust.
        public static float Discount(Game g, string shop, ShopDef def)
        {
            if (def.trustDiscount.Count > 0)
            {
                if (!g.Data.npcs.ContainsKey(shop) || !g.W.npc.ContainsKey(shop)) return 0f;
                return def.trustDiscount[Math.Min(g.TrustLevel(shop), def.trustDiscount.Count - 1)];
            }
            string k = KeeperOf(g, shop);
            if (k == "" || k == "dee") return 0f;
            return KeeperDiscount[Math.Min(KeeperLevel(g, k), KeeperDiscount.Length - 1)];
        }

        /// On top of the selling price, from the keeper's trust (none at Dee's: her prices are fixed).
        public static float SellBonus(Game g, string shop)
        {
            string k = KeeperOf(g, shop);
            if (k == "" || k == "dee") return 0f;
            return KeeperBonus[Math.Min(KeeperLevel(g, k), KeeperBonus.Length - 1)];
        }

        /// Money spent at a keeper's counter: every CustomEvery tallies is a point of their trust, CustomPerDay a day at most.
        public static void Custom(Game g, string shop, int spent)
        {
            string k = KeeperOf(g, shop);
            if (k == "" || k == "dee" || spent <= 0) return;
            var st = g.NpcMemory(k);
            if (st.customDay != g.W.day) { st.customDay = g.W.day; st.customToday = 0; }
            st.spent += spent;
            while (st.spent >= CustomEvery && st.customToday < CustomPerDay)
            {
                st.spent -= CustomEvery;
                st.customToday++;
                g.AddTrust(k, 1);
            }
            if (st.customToday >= CustomPerDay) st.spent = Math.Min(st.spent, CustomEvery - 1);
        }

        // ------------------------------------------------------------ what is offered

        /// Whether an entry is on the shelf at all: past its floor, its flag, the keeper's trust and the player's level.
        public static bool Offered(Game g, string shop, ShopEntry e)
        {
            if (e.floor > g.P.highestFloor) return false;
            if (!string.IsNullOrEmpty(e.flag) && !g.Flag(e.flag)) return false;
            if (e.level > g.P.level) return false;
            if (e.trust > 0 && KeeperLevel(g, KeeperOf(g, shop)) < e.trust) return false;
            return true;
        }

        /// Why something is held back for a trusted customer ("" when it is not).
        public static bool Exclusive(ShopEntry e) => e.trust > 0 || !string.IsNullOrEmpty(e.flag);

        // ------------------------------------------------------------ stock and restocking

        /// How many a keeper holds when the shelf is full, from what one costs (rare things are few).
        public static int DefaultStock(int price) => price <= 25 ? 12 : price <= 60 ? 8 : price <= 150 ? 5 : price <= 500 ? 3 : 1;

        public static int Stock(Game g, string shop, ShopEntry e)
        {
            int s = e.stock > 0 ? e.stock : DefaultStock(e.price);
            // Farrowgate's shops carry more as the town grows
            if (PlaceOf(g, shop) == "town") s += s * Development.Level(g) / 4;
            return Math.Max(1, s);
        }

        /// Whether this entry runs out (things, not weapons; never at Dee's).
        public static bool Limited(ShopDef def, ShopEntry e) => def.stocked && string.IsNullOrEmpty(e.weapon) && !string.IsNullOrEmpty(e.item);

        /// A shelf entry's own name in the stock book (a trusted customer's entry is kept apart from the open shelf's).
        public static string Key(string shop, ShopEntry e) =>
            shop + "|" + (string.IsNullOrEmpty(e.item) ? e.weapon : e.item) + (e.n > 1 ? "x" + e.n : "")
            + (e.trust > 0 ? "#t" + e.trust : "") + (!string.IsNullOrEmpty(e.flag) ? "#" + e.flag : "");

        static int PerDay(int stock) => Math.Max(1, stock / 4);

        /// Bought and not yet replaced: a quarter of the shelf comes back each morning, a lone rare thing every other one.
        static int Outstanding(Game g, string key, int stock)
        {
            var t = g.W.town;
            if (!t.sold.TryGetValue(key, out int n) || n <= 0) return 0;
            int days = Math.Max(0, g.W.day - (t.soldDay.TryGetValue(key, out int d) ? d : g.W.day));
            int back = stock == 1 ? days / 2 : days * PerDay(stock);
            return Math.Max(0, n - back);
        }

        public static int Left(Game g, string shop, ShopEntry e)
        {
            int stock = Stock(g, shop, e);
            return Math.Max(0, stock - Outstanding(g, Key(shop, e), stock));
        }

        public static void Bought(Game g, string shop, ShopEntry e)
        {
            string key = Key(shop, e);
            int stock = Stock(g, shop, e);
            g.W.town.sold[key] = Outstanding(g, key, stock) + 1;
            g.W.town.soldDay[key] = g.W.day;
        }

        // ------------------------------------------------------------ the larder

        public static string Larder(Game g)
        {
            int l = g.W.town.larder;
            return l < 250 ? "shortage" : l < 450 ? "lean" : l <= 750 ? "steady" : "plenty";
        }

        public static float FoodBuyMult(Game g)
        {
            switch (Larder(g)) { case "shortage": return 1.3f; case "lean": return 1.12f; case "plenty": return 0.85f; default: return 1f; }
        }

        public static float ProduceSellMult(Game g)
        {
            switch (Larder(g)) { case "shortage": return 1.25f; case "lean": return 1.1f; case "plenty": return 0.85f; default: return 1f; }
        }

        /// This week's harvest in Farrowgate's own fields: mostly fair, now and then poor or good
        /// (the first week is always fair). The same all week, and different from week to week.
        public static string Harvest(Game g)
        {
            int week = (g.W.day - 1) / 7;
            if (week <= 0) return "fair";
            int r = new Rng(week * 7349L + 91).Int(8);
            return r == 0 ? "poor" : r == 7 ? "good" : "fair";
        }

        /// Where the larder settles with nobody's help: what the town grows, more once its fields are widened.
        public static int Settles(Game g)
        {
            string h = Harvest(g);
            return (h == "poor" ? 230 : h == "good" ? 700 : 520) + (Development.Done(g, "fields") ? 120 : 0);
        }

        public static void Feed(Game g, int tenths) => g.W.town.larder = Mth.Clamp(g.W.town.larder + tenths, 0, LarderMax);

        /// The larder, in words, for the market's keeper and the notice board.
        public static string LarderWords(Game g) => LarderLine(g) + " " + HarvestLine(g);

        public static string HarvestLine(Game g)
        {
            switch (Harvest(g))
            {
                case "poor": return "The town's own harvest is poor this week.";
                case "good": return "The town's own harvest is good this week.";
                default: return "The town's own harvest is fair this week.";
            }
        }

        static string LarderLine(Game g)
        {
            int pct = g.W.town.larder / 10;
            switch (Larder(g))
            {
                case "shortage": return "Farrowgate is short of food (" + pct + " in the hundred): food costs 30% more, and produce fetches a quarter more.";
                case "lean": return "Farrowgate's larder is lean (" + pct + " in the hundred): food costs 12% more, and produce fetches 10% more.";
                case "plenty": return "Farrowgate's larder is full (" + pct + " in the hundred): food is 15% cheaper, and produce fetches 15% less.";
                default: return "Farrowgate's larder is steady (" + pct + " in the hundred): food and produce at their usual prices.";
            }
        }

        // ------------------------------------------------------------ prices

        /// What a shelf entry costs today: food follows Farrowgate's larder, and the keeper's trust takes some off.
        public static int BuyPrice(Game g, string shop, ShopDef def, ShopEntry e)
        {
            float k = 1f - Discount(g, shop, def);
            if (!string.IsNullOrEmpty(e.item) && PlaceOf(g, shop) == "town" && g.Data.items.TryGetValue(e.item, out var it) && it.food) k *= FoodBuyMult(g);
            return Math.Max(1, (int)Math.Ceiling(e.price * k - 0.0001f));
        }

        /// How many of a thing a settlement's market takes in a day before its price starts to fall.
        public static int Absorbs(int value) => Mth.Clamp(240 / Math.Max(1, value), 4, 40);

        public static float GlutFactor(int glut, int value)
        {
            int cap = Absorbs(value);
            if (glut <= cap) return 1f;
            return Math.Max(0.5f, 1f - 0.5f * (glut - cap) / cap);
        }

        static string GlutKey(string place, string id) => place + "|" + id;

        public static int Glut(Game g, string place, string id) => g.W.town.glut.TryGetValue(GlutKey(place, id), out int n) ? n : 0;

        /// What a shop pays for one more of a thing, `already` sold in this same sale: its value, what the
        /// shop pays over for its kind, the market's want, the larder, the keeper's trust and the glut.
        public static int UnitSellPrice(Game g, string shop, ShopDef def, string id, int already = 0)
        {
            var it = g.Data.Item(id);
            float k = def.sellMult.TryGetValue(it.type, out var m) ? m : 1f;
            if (def.wanted && id == Services.WantedToday(g)) k *= 1.5f;
            string place = PlaceOf(g, shop);
            if (place == "town" && it.type == "produce") k *= ProduceSellMult(g);
            k *= 1f + SellBonus(g, shop);
            if (place == "town" || place == "capital") k *= GlutFactor(Glut(g, place, id) + already, it.value);
            return Math.Max(1, Mth.RoundToInt(it.value * k));
        }

        public static int SaleTotal(Game g, string shop, ShopDef def, string id, int n)
        {
            int sum = 0;
            for (int i = 0; i < n; i++) sum += UnitSellPrice(g, shop, def, id, i);
            return sum;
        }

        /// Whether selling more of this here is already fetching less.
        public static bool Glutted(Game g, string shop, string id)
        {
            string place = PlaceOf(g, shop);
            return (place == "town" || place == "capital") && GlutFactor(Glut(g, place, id) + 1, g.Data.Item(id).value) < 1f;
        }

        /// A sale went through: the market fills, and Farrowgate's larder with any food sold there.
        public static void Sold(Game g, string shop, string id, int n)
        {
            string place = PlaceOf(g, shop);
            if (n <= 0 || (place != "town" && place != "capital")) return;
            var t = g.W.town;
            string key = GlutKey(place, id);
            t.glut[key] = Glut(g, place, id) + n;
            var it = g.Data.Item(id);
            if (place == "town" && it.food && it.type == "produce") Feed(g, it.value * n / 2);
        }

        // ------------------------------------------------------------ each morning

        /// The markets settle overnight: gluts halve, the town eats from its larder, and old stall
        /// purchases (from days gone) are forgotten. Once a day, however many days have passed.
        public static void NewDay(Game g)
        {
            var t = g.W.town;
            if (t.econDay >= g.W.day) return;
            int days = t.econDay == 0 ? 1 : Math.Min(14, g.W.day - t.econDay);
            t.econDay = g.W.day;
            var keys = new List<string>(t.glut.Keys);
            foreach (var k in keys)
            {
                int n = t.glut[k];
                for (int i = 0; i < days && n > 0; i++) n /= 2;
                if (n > 0) t.glut[k] = n; else t.glut.Remove(k);
            }
            // the town eats and grows: a quarter of the way back toward what its own fields keep it at, each day
            for (int i = 0; i < days; i++)
            {
                int to = Settles(g), step = (to - t.larder) / 4;
                if (step == 0 && to != t.larder) step = Math.Sign(to - t.larder);
                t.larder = Mth.Clamp(t.larder + step, 0, LarderMax);
            }
            // the auction's lots bought long ago ("day:lot") need not be remembered
            t.lotsBought.RemoveWhere(k => { int c = k.IndexOf(':'); return c > 0 && int.TryParse(k.Substring(0, c), out int d) && g.W.day - d > 30; });
            // what was bought at a day's stall, or long enough ago to be back on the shelf
            keys = new List<string>(t.sold.Keys);
            foreach (var k in keys)
            {
                int day = t.soldDay.TryGetValue(k, out int d) ? d : 0;
                bool stall = k.IndexOf('@') >= 0;
                if ((stall && day < g.W.day) || g.W.day - day > 30)
                {
                    t.sold.Remove(k);
                    t.soldDay.Remove(k);
                }
            }
        }
            // ------------------------------------------------------------ gifts

        /// Whether something is worth giving (anything with a value but money, keys and tools).
        public static bool Giftable(Game g, string id) =>
            id != "tallies" && g.Data.items.TryGetValue(id, out var it) && it.value > 0 && it.type != "key" && it.type != "tool" && it.type != "lore";

        static bool Matches(List<string> list, ItemDef it)
        {
            foreach (var x in list)
                if (x == it.id || (x.StartsWith("type:") && x.Substring(5) == it.type)) return true;
            return false;
        }

        /// Points of trust a gift is worth to someone: 3 for what they love, 2 for what they like, 1 for anything else.
        public static int GiftWorth(Game g, string npc, string id)
        {
            var it = g.Data.Item(id);
            var d = g.Data.npcs[npc];
            return Matches(d.loves, it) ? 3 : Matches(d.likes, it) ? 2 : 1;
        }

        public static bool GaveToday(Game g, string npc) => g.NpcMemory(npc).giftDay == g.W.day;

        /// One gift a day each: it leaves the pack and raises their trust. `line` is what they say.
        public static bool Gift(Game g, string npc, string id, out string line)
        {
            line = "";
            if (!g.Data.npcs.ContainsKey(npc) || !Giftable(g, id) || g.P.Count(id) <= 0) { line = "You have nothing like that to give."; return false; }
            if (GaveToday(g, npc)) { line = "You've given me something today already. Keep the rest for another day."; return false; }
            int worth = GiftWorth(g, npc, id);
            g.P.RemoveItem(id, 1);
            g.NpcMemory(npc).giftDay = g.W.day;
            g.AddTrust(npc, worth);
            line = worth >= 3 ? "Oh! " + g.Data.NameOf(id) + "? That's exactly what I'd have wished for. Thank you."
                 : worth == 2 ? "That's kind of you. I'll put it to good use."
                 : "Thank you. That's thoughtful of you.";
            g.Sfx("pickup");
            g.Changed();
            g.RequestSave();
            return true;
        }
    }
}
