// The Grand Capital's trades (data/services.d/capital.json), on the same
// counters as Farrowgate's: the Crown Bank's royal account, the auction
// house, the curios shelf, the royal merchant, Larkspur Manor and the
// Chancery's notices. What they remember is in TownState with the rest.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static partial class Services
    {
        // ------------------------------------------------------------ the Crown Bank

        public const int RoyalInterestPercent = 3;
        public const int RoyalInterestCap = 150;

        /// The morning's interest: Farrowgate's rate, or the royal account's.
        public static int InterestFor(Game g, int balance) =>
            g.W.town.royalAccount ? Math.Min(RoyalInterestCap, (int)((long)balance * RoyalInterestPercent / 100)) : InterestFor(balance);

        public static bool OpenRoyalAccount(Game g, ServiceDef d, out string why)
        {
            why = "";
            if (g.W.town.royalAccount) { why = "Your account is a royal one already."; return false; }
            if (g.P.tallies < d.royalAccount) { why = "A royal account costs " + d.royalAccount + " tallies to open."; return false; }
            g.P.tallies -= d.royalAccount;
            g.W.town.royalAccount = true;
            g.Sfx("coin");
            g.Toast("A royal account: three in the hundred each morning, up to " + RoyalInterestCap + " a day.");
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ Larkspur Manor

        public static bool BuyProperty(Game g, ServiceDef d, out string why)
        {
            why = "";
            if (g.W.town.manor) { why = "It is yours already."; return false; }
            if (g.P.tallies < d.price) { why = "The manor is " + d.price + " tallies."; return false; }
            g.P.tallies -= d.price;
            g.W.town.manor = true;
            g.Sfx("levelup", 1.1f, -4f);
            g.Toast("Larkspur Manor is yours: a bed in the capital, and a strongroom that opens onto your farm's stores.");
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ the royal merchant and the curios

        public static bool RoyalMerchantHere(Game g)
        {
            var m = g.Data.services.royalMerchant;
            return m.pool.Count > 0 && g.W.day % m.every == m.offset % m.every;
        }

        public static int NextRoyalMerchantDay(Game g)
        {
            var m = g.Data.services.royalMerchant;
            for (int d = g.W.day + 1; d < g.W.day + 1 + m.every; d++)
                if (d % m.every == m.offset % m.every) return d;
            return g.W.day + m.every;
        }

        /// A few things from a pool, picked by the day (the same all day), for what the player has reached.
        static ShopDef DailyStock(Game g, MerchantDef m, string title, long salt)
        {
            var s = new ShopDef { title = title, sells = false };
            var pool = new List<ShopEntry>();
            foreach (var e in m.pool)
                if (e.floor <= g.P.highestFloor && (e.weapon == "" || g.Data.weapons.ContainsKey(e.weapon)) && (e.item == "" || g.Data.items.ContainsKey(e.item))) pool.Add(e);
            var rng = new Rng(g.W.day * 104729L + salt);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Int(i + 1);
                var t = pool[i]; pool[i] = pool[j]; pool[j] = t;
            }
            for (int i = 0; i < pool.Count && s.buy.Count < m.count; i++)
            {
                var e = pool[i];
                int basis = e.price > 0 ? e.price : e.weapon != "" ? g.Data.weapons[e.weapon].price : g.Data.Item(e.item).value * e.n;
                s.buy.Add(new ShopEntry { item = e.item == "" ? null : e.item, weapon = e.weapon == "" ? null : e.weapon, n = e.n, price = Math.Max(1, Mth.RoundToInt(basis * m.markup)) });
            }
            return s;
        }

        public static ShopDef RoyalMerchantStock(Game g) => DailyStock(g, g.Data.services.royalMerchant, g.Data.services.royalMerchant.name + "'s stall", 41);
        public static ShopDef CuriosStock(Game g) => DailyStock(g, g.Data.services.curios, "Curios of the Realm", 97);

        // ------------------------------------------------------------ the Chancery

        static Panel CapitalNotices(Game g)
        {
            var lines = new List<string>();
            foreach (var bd in Capital.Buildings)
            {
                var d = Def(g, bd.id);
                if (d == null) continue;
                lines.Add(bd.title + ": " + Hours(d) + (IsOpen(g, d) ? "" : " (closed now)"));
            }
            lines.Add("");
            lines.Add(Interior.PalaceOpen(g) ? "The palace: Her Majesty holds court from nine to nine. You are summoned."
                                             : "The palace receives those the Crown has summoned: climbers who have beaten the keeper of the " + Interior.PalaceFloor + "th floor.");
            lines.Add(RoyalMerchantHere(g) ? g.Data.services.royalMerchant.name + " has a stall in the plaza today."
                                           : g.Data.services.royalMerchant.name + " keeps a stall in the plaza every " + g.Data.services.royalMerchant.every + " days; next on day " + NextRoyalMerchantDay(g) + ".");
            return new MenuPanel
            {
                title = "The Crown's notices", text = string.Join("\n", lines), width = 360, buttonWidth = 90,
                buttons = new List<MenuButton> { new MenuButton("Close", g.ClosePanel) },
            };
        }

        // ------------------------------------------------------------ the auction house

        /// What can be left with the auctioneer: anything in the pack with a price, but money.
        public static bool Consignable(Game g, string id) => id != "tallies" && g.Data.items.TryGetValue(id, out var it) && it.value > 0 && it.type != "key" && it.type != "tool";

        /// Leave a whole stack to be sold to tonight's best bidder.
        public static bool Consign(Game g, string id, out string why)
        {
            why = "";
            int n = g.P.Count(id);
            if (n <= 0 || !Consignable(g, id)) { why = "That cannot go to auction."; return false; }
            if (g.W.town.consigned.Count >= 6) { why = "The auctioneer takes six lots at a time."; return false; }
            g.P.RemoveItem(id, n);
            g.W.town.consigned.Add(new Consignment { id = id, n = n, day = g.W.day });
            g.Changed();
            g.RequestSave();
            return true;
        }

        /// The night's bidding (each new morning): everything consigned sells, for
        /// between min and max of its value, less the house's fee.
        public static void NightSales(Game g)
        {
            var t = g.W.town;
            if (t.consigned.Count == 0) return;
            var a = g.Data.services.auction;
            t.auctionLog.Clear();
            for (int i = 0; i < t.consigned.Count; i++)
            {
                var c = t.consigned[i];
                if (c.day >= g.W.day) continue;
                long h = 0;
                foreach (char ch in c.id) h = h * 31 + ch;
                var rng = new Rng(g.W.day * 7919L + h + i);
                float k = a.min + (a.max - a.min) * rng.Float();
                int gross = Math.Max(1, Mth.RoundToInt(g.Data.Item(c.id).value * c.n * k));
                int net = Math.Max(1, gross - Mth.RoundToInt(gross * a.fee));
                t.proceeds += net;
                t.auctionLog.Add(g.Data.NameOf(c.id) + " x" + c.n + " for " + net);
            }
            t.consigned.RemoveAll(c => c.day < g.W.day);
        }

        public static int CollectProceeds(Game g)
        {
            int n = g.W.town.proceeds;
            if (n <= 0) return 0;
            g.P.tallies += n;
            g.W.town.proceeds = 0;
            g.Sfx("coin");
            g.Changed();
            g.RequestSave();
            return n;
        }

        public sealed class Lot { public string id; public int price; public string key; }

        /// Today's lots: the same all day, a few rare things at what the room will bear.
        public static List<Lot> Lots(Game g)
        {
            var a = g.Data.services.auction;
            var pool = new List<string>();
            foreach (var id in a.lotPool) if (g.Data.items.ContainsKey(id)) pool.Add(id);
            var rng = new Rng(g.W.day * 15485863L + 7);
            var o = new List<Lot>();
            for (int i = 0; i < a.lots && pool.Count > 0; i++)
            {
                int j = rng.Int(pool.Count);
                string id = pool[j];
                pool.RemoveAt(j);
                int price = Math.Max(1, Mth.RoundToInt(g.Data.Item(id).value * a.lotMarkup * (0.85f + 0.45f * rng.Float())));
                o.Add(new Lot { id = id, price = price, key = g.W.day + ":" + i });
            }
            return o;
        }

        public static bool BuyLot(Game g, Lot lot, out string why)
        {
            why = "";
            if (g.W.town.lotsBought.Contains(lot.key)) { why = "That lot is sold."; return false; }
            if (g.P.tallies < lot.price) { why = "The lot is " + lot.price + " tallies."; return false; }
            g.P.tallies -= lot.price;
            g.P.AddItem(lot.id, 1);
            g.W.town.lotsBought.Add(lot.key);
            g.Sfx("coin");
            g.Changed();
            g.RequestSave();
            return true;
        }
    }
}
