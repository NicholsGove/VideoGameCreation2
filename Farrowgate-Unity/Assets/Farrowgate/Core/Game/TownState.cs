// What Farrowgate remembers about the player: money in the bank, contracts
// taken, books read, lessons and fish. Saved with the world (WorldState.town);
// an old save without it starts with an empty account.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Contract
    {
        public string board = "", id = "", kind = "kill", target = "";
        public int need, start, pay, xp;
    }

    /// Something left with the auction house: sold to the night's best bidder.
    public sealed class Consignment
    {
        public string id = "";
        public int n, day;

        public static JArr ToJson(List<Consignment> list)
        {
            var a = new JArr();
            foreach (var c in list) a.Add(new JObj { { "id", c.id }, { "n", c.n }, { "day", c.day } });
            return a;
        }

        public static List<Consignment> FromJson(JArr a)
        {
            var o = new List<Consignment>();
            if (a == null) return o;
            foreach (var e in a)
                if (e is JObj c && c.Str("id") != "" && c.Int("n") > 0) o.Add(new Consignment { id = c.Str("id"), n = c.Int("n"), day = c.Int("day") });
            return o;
        }
    }

    public sealed class TownState
    {
        public int bank;                    // tallies kept at the bank
        public int interestDay;             // the last day interest was paid
        public int lastInterest;            // how much it was
        public int lessonDay;               // the last day a lesson was taken at the Academy
        public int contractWeek = -1;       // the week the boards' offers belong to
        public readonly List<Contract> active = new List<Contract>();
        public readonly HashSet<string> taken = new HashSet<string>();              // offers of this week already taken
        public readonly Dictionary<string, int> done = new Dictionary<string, int>(); // board -> contracts completed
        public readonly HashSet<string> read = new HashSet<string>();              // library books read
        public readonly Dictionary<string, int> fish = new Dictionary<string, int>(); // fish id -> how many caught
        public readonly Dictionary<string, int> forage = new Dictionary<string, int>(); // forage spot -> the day it was last picked
        // the Grand Capital
        public bool royalAccount;                                                      // the Crown Bank's better rate
        public bool manor;                                                             // Larkspur Manor is the player's
        public readonly Dictionary<string, int> lessons = new Dictionary<string, int>(); // academy -> the last day a lesson was taken (Farrowgate's is lessonDay)
        public int arenaDay, arenaBest;                                                // the day the arena's challenge was met, the best damage dealt
        public readonly List<Consignment> consigned = new List<Consignment>();         // at the auction house, waiting for tonight's bids
        public int proceeds;                                                           // sold at auction, waiting to be collected
        public readonly List<string> auctionLog = new List<string>();                  // what sold last night, and for how much
        public readonly HashSet<string> lotsBought = new HashSet<string>();            // "day:lot" bought at the auction
        // the economy (Game/Economy.cs)
        public int econDay;                                                            // the last morning the markets settled
        public readonly Dictionary<string, int> sold = new Dictionary<string, int>();    // "shop|entry" -> bought and not yet restocked
        public readonly Dictionary<string, int> soldDay = new Dictionary<string, int>(); // "shop|entry" -> the day of the last purchase
        public readonly Dictionary<string, int> glut = new Dictionary<string, int>();    // "settlement|item" -> sold there lately
        public int larder = Economy.LarderStart;                                       // Farrowgate's food in store, in tenths (0..1000)
        // village development (Game/Development.cs)
        public readonly HashSet<string> projects = new HashSet<string>();              // projects finished
        public readonly Dictionary<string, int> given = new Dictionary<string, int>();   // "project|item" -> given toward it so far
        public int beasts;                                                             // forest beasts slain while the forest was being cleared

        public int Done(string board) => done.TryGetValue(board, out var n) ? n : 0;

        public JObj ToJson()
        {
            var act = new JArr();
            foreach (var c in active)
                act.Add(new JObj { { "board", c.board }, { "id", c.id }, { "kind", c.kind }, { "target", c.target }, { "need", c.need }, { "start", c.start }, { "pay", c.pay }, { "xp", c.xp } });
            return new JObj
            {
                { "bank", bank }, { "interest_day", interestDay }, { "last_interest", lastInterest }, { "lesson_day", lessonDay },
                { "contract_week", contractWeek }, { "active", act }, { "taken", Save.Strings(taken) }, { "done", Save.Counts(done) },
                { "read", Save.Strings(read) }, { "fish", Save.Counts(fish) }, { "forage", Save.Counts(forage) },
                { "royal_account", royalAccount }, { "manor", manor }, { "lessons", Save.Counts(lessons) }, { "arena_day", arenaDay }, { "arena_best", arenaBest },
                { "consigned", Consignment.ToJson(consigned) }, { "proceeds", proceeds }, { "auction_log", Save.Strings(auctionLog) }, { "lots_bought", Save.Strings(lotsBought) },
                { "econ_day", econDay }, { "sold", Save.Counts(sold) }, { "sold_day", Save.Counts(soldDay) }, { "glut", Save.Counts(glut) }, { "larder", larder },
                { "projects", Save.Strings(projects) }, { "given", Save.Counts(given) }, { "beasts", beasts },
            };
        }

        public static TownState FromJson(JObj o)
        {
            var t = new TownState();
            if (o == null) return t;
            t.bank = Math.Max(0, o.Int("bank"));
            t.interestDay = Math.Max(0, o.Int("interest_day"));
            t.lastInterest = Math.Max(0, o.Int("last_interest"));
            t.lessonDay = Math.Max(0, o.Int("lesson_day"));
            t.contractWeek = o.Int("contract_week", -1);
            var act = o.Arr("active");
            if (act != null)
                foreach (var e in act)
                {
                    if (!(e is JObj c)) continue;
                    t.active.Add(new Contract
                    {
                        board = c.Str("board"), id = c.Str("id"), kind = c.Str("kind", "kill"), target = c.Str("target"),
                        need = Math.Max(1, c.Int("need", 1)), start = Math.Max(0, c.Int("start")), pay = Math.Max(0, c.Int("pay")), xp = Math.Max(0, c.Int("xp")),
                    });
                }
            foreach (var s in Save.StringList(o.Arr("taken"))) t.taken.Add(s);
            foreach (var kv in Data.Counts(o.Obj("done"))) t.done[kv.Key] = Math.Max(0, kv.Value);
            foreach (var s in Save.StringList(o.Arr("read"))) t.read.Add(s);
            foreach (var kv in Data.Counts(o.Obj("fish"))) t.fish[kv.Key] = Math.Max(0, kv.Value);
            foreach (var kv in Data.Counts(o.Obj("forage"))) t.forage[kv.Key] = Math.Max(0, kv.Value);
            t.royalAccount = o.Bool("royal_account");
            t.manor = o.Bool("manor");
            foreach (var kv in Data.Counts(o.Obj("lessons"))) t.lessons[kv.Key] = Math.Max(0, kv.Value);
            t.arenaDay = Math.Max(0, o.Int("arena_day"));
            t.arenaBest = Math.Max(0, o.Int("arena_best"));
            t.consigned.AddRange(Consignment.FromJson(o.Arr("consigned")));
            t.proceeds = Math.Max(0, o.Int("proceeds"));
            t.auctionLog.AddRange(Save.StringList(o.Arr("auction_log")));
            foreach (var s in Save.StringList(o.Arr("lots_bought"))) t.lotsBought.Add(s);
            t.econDay = Math.Max(0, o.Int("econ_day"));
            foreach (var kv in Data.Counts(o.Obj("sold"))) if (kv.Value > 0) t.sold[kv.Key] = kv.Value;
            foreach (var kv in Data.Counts(o.Obj("sold_day"))) t.soldDay[kv.Key] = Math.Max(0, kv.Value);
            foreach (var kv in Data.Counts(o.Obj("glut"))) if (kv.Value > 0) t.glut[kv.Key] = kv.Value;
            t.larder = Mth.Clamp(o.Int("larder", Economy.LarderStart), 0, Economy.LarderMax);
            foreach (var s in Save.StringList(o.Arr("projects"))) t.projects.Add(s);
            foreach (var kv in Data.Counts(o.Obj("given"))) if (kv.Value > 0) t.given[kv.Key] = kv.Value;
            t.beasts = Math.Max(0, o.Int("beasts"));
            return t;
        }
    }
}
