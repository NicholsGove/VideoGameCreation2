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
            return t;
        }
    }
}
