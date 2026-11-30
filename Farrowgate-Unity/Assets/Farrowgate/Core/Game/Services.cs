// Farrowgate's trades: what each building's door opens (data/services.json).
//
// Every service is built on a system the game already has: shops are
// ShopPanel with their stock in shop.json, the smith's forge and the
// alchemist's bench are CraftPanel stations, the enchanter is the farm's
// enchanting table for a fee, the inn's room is the farm bed's Sleep. What
// is new is kept in WorldState.town (TownState): the bank, the contract
// boards, the library and the fish.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class ServiceDef
    {
        public string id = "", keeper = "", kind = "", shop = "", station = "", board = "", line = "";
        public float from, to = 24f;
        public int fee, stationFee, room, meal;
    }

    public sealed class BookDef { public string id = "", title = "", text = ""; public int xp; }

    public sealed class ContractOffer
    {
        public string kind = "kill", enemy = "", boss = "";
        public int nMin = 1, nMax = 1, pay, floor;
    }

    public sealed class BoardDef
    {
        public string id = "", title = "";
        public int perWeek = 3, maxActive = 2;
        public readonly List<KeyValuePair<int, string>> ranks = new List<KeyValuePair<int, string>>();
        public readonly List<ContractOffer> pool = new List<ContractOffer>();
    }

    public sealed class FishPick { public string id = ""; public float from, to; public int weight = 1; }

    public sealed class ServiceData
    {
        public readonly Dictionary<string, ServiceDef> services = new Dictionary<string, ServiceDef>();
        public readonly List<string> rumours = new List<string>();
        public readonly List<BookDef> books = new List<BookDef>();
        public readonly Dictionary<string, BoardDef> boards = new Dictionary<string, BoardDef>();
        public readonly List<FishPick> fish = new List<FishPick>();
        public string rod = "fishing_rod";
        public string merchantName = "The pedlar";
        public int merchantEvery = 3, merchantCount = 5;
        public float merchantMarkup = 1.4f;
        public readonly List<ShopEntry> merchantPool = new List<ShopEntry>();

        public static ServiceData FromJson(JObj o, List<string> problems)
        {
            var d = new ServiceData();
            var sv = o.Obj("services");
            if (sv != null)
                foreach (var kv in sv)
                {
                    if (!(kv.Value is JObj s)) continue;
                    var def = new ServiceDef
                    {
                        id = kv.Key, keeper = s.Str("keeper"), kind = s.Str("kind"), shop = s.Str("shop"), station = s.Str("station"),
                        board = s.Str("board"), line = s.Str("line"), fee = s.Int("fee"), stationFee = s.Int("station_fee"),
                        room = s.Int("room"), meal = s.Int("meal"),
                    };
                    var open = s.Arr("open");
                    if (open != null && open.Count == 2) { def.from = open.Float(0); def.to = open.Float(1); }
                    d.services[kv.Key] = def;
                }
            foreach (var r in o.ArrOrNew("rumours")) d.rumours.Add((string)r);
            foreach (var b in o.ArrOrNew("books"))
                if (b is JObj bo) d.books.Add(new BookDef { id = bo.Str("id"), title = bo.Str("title"), text = bo.Str("text"), xp = bo.Int("xp") });
            var co = o.Obj("contracts");
            if (co != null)
                foreach (var kv in co)
                {
                    if (!(kv.Value is JObj bo)) continue;
                    var bd = new BoardDef { id = kv.Key, title = bo.Str("title"), perWeek = bo.Int("per_week", 3), maxActive = bo.Int("max_active", 2) };
                    foreach (var r in bo.ArrOrNew("ranks"))
                        if (r is JArr ra && ra.Count == 2) bd.ranks.Add(new KeyValuePair<int, string>(ra.Int(0), (string)ra[1]));
                    foreach (var p in bo.ArrOrNew("pool"))
                    {
                        if (!(p is JObj po)) continue;
                        var off = new ContractOffer { kind = po.Str("kind", "kill"), enemy = po.Str("enemy"), boss = po.Str("boss"), pay = po.Int("pay"), floor = po.Int("floor") };
                        var n = po.Arr("n");
                        if (n != null && n.Count == 2) { off.nMin = n.Int(0); off.nMax = n.Int(1); }
                        bd.pool.Add(off);
                    }
                    d.boards[kv.Key] = bd;
                }
            var fi = o.Obj("fishing");
            if (fi != null)
            {
                d.rod = fi.Str("rod", d.rod);
                foreach (var f in fi.ArrOrNew("fish"))
                {
                    if (!(f is JObj fo)) continue;
                    var h = fo.Arr("hours");
                    d.fish.Add(new FishPick { id = fo.Str("id"), from = h != null ? h.Float(0) : 0f, to = h != null ? h.Float(1) : 24f, weight = Math.Max(1, fo.Int("weight", 1)) });
                }
            }
            var me = o.Obj("merchant");
            if (me != null)
            {
                d.merchantName = me.Str("name", d.merchantName);
                d.merchantEvery = Math.Max(1, me.Int("every", 3));
                d.merchantCount = Math.Max(1, me.Int("count", 5));
                d.merchantMarkup = me.Float("markup", 1.4f);
                foreach (var e in me.ArrOrNew("pool"))
                    if (e is JObj eo) d.merchantPool.Add(new ShopEntry { item = eo.Str("item"), weapon = eo.Str("weapon"), n = eo.Int("n", 1), price = eo.Int("price"), floor = eo.Int("floor") });
            }
            return d;
        }
    }

    public static class Services
    {
        public static ServiceDef Def(Game g, string key) => g.Data.services.services.TryGetValue(key, out var d) ? d : null;

        public static bool IsOpen(Game g, ServiceDef d)
        {
            if (d.to - d.from >= 24f) return true;
            float h = g.Hour();
            return h >= d.from && h < d.to;
        }

        static string Clock(float h) => ((int)h % 24).ToString("00") + ":" + ((int)((h - MathF.Floor(h)) * 60f)).ToString("00");

        public static string Hours(ServiceDef d) => d.to - d.from >= 24f ? "open day and night" : "open " + Clock(d.from) + " to " + Clock(d.to);

        /// The name on a building's sign ("" for a key with no building).
        public static string TitleOf(string key)
        {
            foreach (var b in Town.Buildings) if (b.id == key) return b.title;
            return "";
        }

        /// The keeper was spoken to at their counter (or, before there were rooms
        /// to walk into, the door was used). Opens the counter, or says why not.
        public static void Open(Game g, string key, string title, Npc keeper = null)
        {
            var d = Def(g, key);
            if (d == null || g.Busy) return;
            if (!IsOpen(g, d))
            {
                g.Toast(title + " is closed. It is " + Hours(d) + ".");
                return;
            }
            g.Counter = key;
            g.OpenPanelObject(Counter(g, d, title, keeper));
        }

        /// The counter: the keeper's word and what can be done here, and a word
        /// with the keeper themself (the same talk, and trust, as anywhere else).
        public static Panel Counter(Game g, ServiceDef d, string title, Npc keeper = null)
        {
            var b = new List<MenuButton>();
            if (keeper != null) b.Add(new MenuButton("Talk with " + keeper.FirstName, () => { g.ClosePanel(); g.OpenDialogue(keeper); }));
            string text = d.keeper + ": \"" + d.line + "\"";
            switch (d.kind)
            {
                case "counter":
                    if (d.shop != "") b.Add(new MenuButton("Buy and sell", () => g.OpenPanelObject(new ShopPanel(d.shop, "shop"))));
                    if (d.station != "")
                        b.Add(new MenuButton(d.station == "forge" ? "Use the forge" : "Use the bench", () => g.OpenPanelObject(new CraftPanel(d.station, d.stationFee))));
                    if (d.id == "market_hall")
                    {
                        string want = WantedToday(g);
                        if (want != "") text += "\n\nWanted today: " + g.Data.NameOf(want) + ", paid at half again its usual price.";
                    }
                    break;
                case "bank":
                    b.Add(new MenuButton("Your account", () => g.OpenPanelObject(new BankPanel())));
                    break;
                case "notices":
                    b.Add(new MenuButton("Read the notices", () => g.OpenPanelObject(NoticeBoard(g))));
                    break;
                case "contracts":
                    b.Add(new MenuButton(g.Data.services.boards.TryGetValue(d.board, out var bd) ? bd.title : "The board", () => g.OpenPanelObject(new ContractsPanel(d.board))));
                    break;
                case "library":
                    b.Add(new MenuButton("Read a book", () => g.OpenPanelObject(new LibraryPanel())));
                    b.Add(new MenuButton("The Bestiary", () => g.OpenPanelObject(new BestiaryPanel())));
                    break;
                case "academy":
                    {
                        int cost = LessonCost(g);
                        string why = LessonBlock(g);
                        text += "\n\nToday's lesson: " + cost + " tallies for " + LessonXp(g) + " experience." + (why != "" ? "\n" + why : "");
                        b.Add(new MenuButton("Take the lesson", () => { if (!TakeLesson(g, out var w)) g.Toast(w); g.ClosePanel(); }));
                    }
                    break;
                case "enchanter":
                    b.Add(new MenuButton("Lay an enchantment", () => g.OpenPanelObject(new EnchanterPanel())));
                    break;
                case "inn":
                    b.Add(new MenuButton("Rent a room (" + d.room + ")", () => RentRoom(g, d)));
                    b.Add(new MenuButton("Hot meal (" + d.meal + ")", () => { Meal(g, d); g.ClosePanel(); }));
                    b.Add(new MenuButton("Listen to the talk", () => { g.ClosePanel(); g.Toast(Rumour(g)); }));
                    break;
                case "clinic":
                    {
                        int fee = TreatmentFee(g);
                        b.Add(new MenuButton(fee > 0 ? "Treatment (" + fee + ")" : "Treatment", () => { Treat(g); g.ClosePanel(); }));
                        b.Add(new MenuButton("Lift a curse", () => g.OpenPanelObject(new CursePanel(d.fee))));
                        if (d.shop != "") b.Add(new MenuButton("Buy supplies", () => g.OpenPanelObject(new ShopPanel(d.shop, "shop"))));
                    }
                    break;
                case "post":
                    b.Add(new MenuButton("Send a parcel home", () => g.OpenPanelObject(new ParcelPanel(d.fee))));
                    break;
            }
            b.Add(new MenuButton("Leave", g.ClosePanel));
            return new MenuPanel { title = title, text = text, buttons = b, width = 260, buttonWidth = 140 };
        }

        // ------------------------------------------------------------ the notice board

        static Panel NoticeBoard(Game g)
        {
            var lines = new List<string>();
            foreach (var bd in Town.Buildings)
            {
                var d = Def(g, bd.id);
                if (d == null) continue;
                lines.Add(bd.title + ": " + Hours(d) + (IsOpen(g, d) ? "" : " (closed now)"));
            }
            if (MerchantHere(g)) lines.Add("\n" + g.Data.services.merchantName + " has a stall in the square today.");
            else lines.Add("\n" + g.Data.services.merchantName + " comes to the square every " + g.Data.services.merchantEvery + " days; next on day " + NextMerchantDay(g) + ".");
            return new MenuPanel
            {
                title = "Notices", text = string.Join("\n", lines), width = 340, buttonWidth = 90,
                buttons = new List<MenuButton> { new MenuButton("Close", g.ClosePanel) },
            };
        }

        // ------------------------------------------------------------ the market

        /// The produce the market wants today, the same all day and different from day to day.
        public static string WantedToday(Game g)
        {
            var ids = new List<string>();
            foreach (var kv in g.Data.items) if (kv.Value.type == "produce" && kv.Value.value > 0 && !kv.Key.StartsWith("fish_")) ids.Add(kv.Key);
            if (ids.Count == 0) return "";
            ids.Sort(string.CompareOrdinal);
            return ids[new Rng(g.W.day * 7919L + 17).Int(ids.Count)];
        }

        // ------------------------------------------------------------ the bank

        public const float InterestRate = 0.02f;
        public const int InterestCap = 40;

        public static int InterestFor(int balance) => Math.Min(InterestCap, (int)(balance * InterestRate));

        /// Called once a day, as the new day starts.
        public static void NewDay(Game g)
        {
            Contracts.RankFlags(g);
            var t = g.W.town;
            if (t.interestDay >= g.W.day) return;
            t.interestDay = g.W.day;
            t.lastInterest = InterestFor(t.bank);
            t.bank += t.lastInterest;
        }

        public static bool Deposit(Game g, int n)
        {
            n = Math.Min(n, g.P.tallies);
            if (n <= 0) return false;
            g.P.tallies -= n;
            g.W.town.bank += n;
            if (g.W.town.interestDay == 0) g.W.town.interestDay = g.W.day;    // interest starts tomorrow
            g.Changed();
            g.RequestSave();
            return true;
        }

        public static bool Withdraw(Game g, int n)
        {
            n = Math.Min(n, g.W.town.bank);
            if (n <= 0) return false;
            g.W.town.bank -= n;
            g.P.tallies += n;
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ the Academy

        public static int LessonCost(Game g) => 25 + 15 * g.P.level;
        public static int LessonXp(Game g) => Math.Max(10, g.P.XpNeeded() / 4);

        public static string LessonBlock(Game g)
        {
            if (g.W.town.lessonDay >= g.W.day) return "You have had today's lesson. Come back tomorrow.";
            if (g.P.tallies < LessonCost(g)) return "You cannot pay for it.";
            return "";
        }

        public static bool TakeLesson(Game g, out string why)
        {
            why = LessonBlock(g);
            if (why != "") return false;
            g.P.tallies -= LessonCost(g);
            int xp = LessonXp(g);
            g.W.town.lessonDay = g.W.day;
            g.P.AddXp(xp);
            g.Sfx("levelup", 0.6f, -6f);
            g.Toast("An hour with the Magister: " + xp + " experience.");
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ the inn and the clinic

        static void RentRoom(Game g, ServiceDef d)
        {
            if (g.P.tallies < d.room)
            {
                g.ClosePanel();
                g.Toast("A room is " + d.room + " tallies.");
                return;
            }
            g.P.tallies -= d.room;
            g.ClosePanel();
            g.Sleep();
        }

        public static bool Meal(Game g, ServiceDef d)
        {
            if (g.P.tallies < d.meal) { g.Toast("A meal is " + d.meal + " tallies."); return false; }
            g.P.tallies -= d.meal;
            g.P.hp = g.P.MaxHp();
            g.Sfx("pickup");
            g.Toast("Stew, bread and a pint. You feel whole again.");
            g.Changed();
            return true;
        }

        public static int TreatmentFee(Game g) => (int)MathF.Ceiling(Math.Max(0f, g.P.MaxHp() - g.P.hp) / 3f);

        public static bool Treat(Game g)
        {
            int fee = TreatmentFee(g);
            if (fee <= 0) { g.Toast("Dr. Moore finds nothing wrong with you."); return false; }
            if (g.P.tallies < fee) { g.Toast("Treatment would cost " + fee + " tallies."); return false; }
            g.P.tallies -= fee;
            g.P.hp = g.P.MaxHp();
            g.Sfx("clean");
            g.Toast("Stitched, salved and bandaged. Fully healed.");
            g.Changed();
            return true;
        }

        public static string Rumour(Game g)
        {
            var r = g.Data.services.rumours;
            return r.Count == 0 ? "Nobody has much to say tonight." : "Overheard: \"" + r[g.Rnd.Int(r.Count)] + "\"";
        }

        // ------------------------------------------------------------ the post

        /// Send one stack from the pack to the farm's storage. Returns false (and says why) when it cannot.
        public static bool SendParcel(Game g, string id, int fee, out string why)
        {
            why = "";
            int n = g.P.Count(id);
            if (n <= 0) { why = "You are not carrying any."; return false; }
            if (g.P.tallies < fee) { why = "A parcel costs " + fee + " tallies."; return false; }
            g.P.tallies -= fee;
            g.P.RemoveItem(id, n);
            g.W.storage[id] = g.W.Stored(id) + n;
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ the pedlar

        public static bool MerchantHere(Game g) => g.W.day % g.Data.services.merchantEvery == 0;

        public static int NextMerchantDay(Game g)
        {
            int e = g.Data.services.merchantEvery;
            return (g.W.day / e + 1) * e;
        }

        /// Today's stock: a few things from the pedlar's pool, picked by the day, for what the player has reached.
        public static ShopDef MerchantStock(Game g)
        {
            var sd = g.Data.services;
            var s = new ShopDef { title = sd.merchantName + "'s stall", sells = false };
            var pool = new List<ShopEntry>();
            foreach (var e in sd.merchantPool)
                if (e.floor <= g.P.highestFloor && (e.weapon == "" || g.Data.weapons.ContainsKey(e.weapon)) && (e.item == "" || g.Data.items.ContainsKey(e.item))) pool.Add(e);
            var rng = new Rng(g.W.day * 104729L + 3);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Int(i + 1);
                var t = pool[i]; pool[i] = pool[j]; pool[j] = t;
            }
            for (int i = 0; i < pool.Count && s.buy.Count < sd.merchantCount; i++)
            {
                var e = pool[i];
                int basis = e.price > 0 ? e.price : e.weapon != "" ? g.Data.weapons[e.weapon].price : g.Data.Item(e.item).value * 3;
                s.buy.Add(new ShopEntry { item = e.item == "" ? null : e.item, weapon = e.weapon == "" ? null : e.weapon, n = e.n, price = Math.Max(1, Mth.RoundToInt(basis * sd.merchantMarkup)) });
            }
            return s;
        }
    }
}
