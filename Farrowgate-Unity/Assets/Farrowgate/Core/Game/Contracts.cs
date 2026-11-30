// The contract boards of the Adventurers' Guild and the Bounty Office.
//
// Each week (seven days from day 1) a board posts a few offers, picked from
// its pool in data/services.json for how deep the player has gone. A taken
// contract remembers the count it started from (the Bestiary's kills, the
// mini-bosses beaten, a keeper's kills), so only what is beaten after taking
// it counts. Finished contracts are turned in at the board for tallies and
// experience, and raise the player's rank there.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class Contracts
    {
        public static int Week(Game g) => (g.W.day - 1) / 7;

        public static BoardDef Board(Game g, string id) => g.Data.services.boards.TryGetValue(id, out var b) ? b : null;

        /// A new week clears the list of offers taken (contracts in hand stay).
        public static void Refresh(Game g)
        {
            var t = g.W.town;
            int w = Week(g);
            if (t.contractWeek == w) return;
            t.contractWeek = w;
            t.taken.Clear();
        }

        static bool Eligible(Game g, ContractOffer o)
        {
            if (o.floor > g.P.highestFloor) return false;
            if (o.kind == "kill") return g.Data.enemies.ContainsKey(o.enemy);
            if (o.kind == "boss") return g.Data.bosses.ContainsKey(o.boss);
            return o.kind == "mini";
        }

        /// This week's offers on a board, the same every time they are asked for (taken ones included).
        public static List<Contract> Offers(Game g, string board)
        {
            Refresh(g);
            var list = new List<Contract>();
            var bd = Board(g, board);
            if (bd == null) return list;
            var pool = new List<ContractOffer>();
            foreach (var o in bd.pool) if (Eligible(g, o)) pool.Add(o);
            int week = Week(g);
            var rng = new Rng(week * 7919L + board.Length * 104729L + 11);
            // the deepest offers first, so the board keeps up with the player
            pool.Sort((a, b) => b.floor.CompareTo(a.floor));
            var pick = new List<ContractOffer>();
            int window = Math.Min(pool.Count, bd.perWeek * 2);
            var near = pool.GetRange(0, window);
            while (pick.Count < bd.perWeek && near.Count > 0)
            {
                int i = rng.Int(near.Count);
                pick.Add(near[i]);
                near.RemoveAt(i);
            }
            for (int i = 0; i < pick.Count; i++)
            {
                var o = pick[i];
                int need = o.kind == "boss" ? 1 : rng.RangeInt(o.nMin, Math.Max(o.nMin, o.nMax));
                int pay = o.kind == "boss" ? o.pay : o.pay * need;
                list.Add(new Contract
                {
                    board = board, id = board + ":" + week + ":" + i, kind = o.kind, target = o.kind == "kill" ? o.enemy : o.boss,
                    need = need, pay = pay, xp = Math.Max(10, pay / 2),
                });
            }
            return list;
        }

        /// The counter the contract is measured against, now.
        public static int Tally(Game g, Contract c)
        {
            var P = g.P;
            switch (c.kind)
            {
                case "kill": return P.kills.TryGetValue(c.target, out var k) ? k : 0;
                case "boss": return P.bossKills.TryGetValue(c.target, out var b) ? b : 0;
                case "mini": return P.miniKills;
            }
            return 0;
        }

        public static int Progress(Game g, Contract c) => Mth.Clamp(Tally(g, c) - c.start, 0, c.need);
        public static bool Complete(Game g, Contract c) => Progress(g, c) >= c.need;

        public static List<Contract> Active(Game g, string board) => g.W.town.active.FindAll(c => c.board == board);

        public static string Take(Game g, Contract offer)
        {
            Refresh(g);
            var t = g.W.town;
            var bd = Board(g, offer.board);
            if (bd == null) return "There is no such board.";
            if (t.taken.Contains(offer.id)) return "That one is already taken.";
            if (Active(g, offer.board).Count >= bd.maxActive) return "You can hold " + bd.maxActive + " " + bd.title.ToLowerInvariant() + " at a time.";
            var c = new Contract { board = offer.board, id = offer.id, kind = offer.kind, target = offer.target, need = offer.need, pay = offer.pay, xp = offer.xp };
            c.start = Tally(g, c);
            t.active.Add(c);
            t.taken.Add(offer.id);
            g.Changed();
            g.RequestSave();
            return "";
        }

        public static string TurnIn(Game g, Contract c)
        {
            if (!g.W.town.active.Contains(c)) return "You do not hold that contract.";
            if (!Complete(g, c)) return "Not finished yet: " + Progress(g, c) + " of " + c.need + ".";
            g.W.town.active.Remove(c);
            g.W.town.done[c.board] = g.W.town.Done(c.board) + 1;
            RankFlags(g);
            g.P.tallies += c.pay;
            g.P.AddXp(c.xp);
            g.Sfx("coin");
            g.Toast("Paid " + c.pay + " tallies and " + c.xp + " experience. " + RankText(g, c.board) + ".");
            g.Changed();
            g.RequestSave();
            return "";
        }

        public static void Abandon(Game g, Contract c)
        {
            g.W.town.active.Remove(c);
            g.Changed();
            g.RequestSave();
        }

        /// A flag for every rank reached on every board ("rank_guild_copper"), so other
        /// requests (the Golden Gates) can ask for one. Set again each morning for older saves.
        public static void RankFlags(Game g)
        {
            foreach (var bd in g.Data.services.boards.Values)
            {
                int n = g.W.town.Done(bd.id);
                foreach (var kv in bd.ranks)
                    if (kv.Key > 0 && n >= kv.Key) g.SetFlag("rank_" + bd.id + "_" + kv.Value.ToLowerInvariant());
            }
        }

        public static string Rank(Game g, string board)
        {
            var bd = Board(g, board);
            if (bd == null || bd.ranks.Count == 0) return "";
            int n = g.W.town.Done(board);
            string r = bd.ranks[0].Value;
            foreach (var kv in bd.ranks) if (n >= kv.Key) r = kv.Value;
            return r;
        }

        /// How many more contracts to the next rank (0 at the top).
        public static int ToNextRank(Game g, string board)
        {
            var bd = Board(g, board);
            if (bd == null) return 0;
            int n = g.W.town.Done(board);
            foreach (var kv in bd.ranks) if (kv.Key > n) return kv.Key - n;
            return 0;
        }

        public static string RankText(Game g, string board)
        {
            int next = ToNextRank(g, board);
            return "Rank: " + Rank(g, board) + (next > 0 ? " (" + next + " more to the next)" : "");
        }

        public static string Describe(Game g, Contract c)
        {
            switch (c.kind)
            {
                case "kill":
                    {
                        string n = g.Data.enemies.TryGetValue(c.target, out var e) ? e.name : c.target;
                        return "Beat " + c.need + " " + (c.need > 1 && !n.EndsWith("s") ? n + "s" : n);
                    }
                case "boss":
                    {
                        var b = g.Data.bosses.TryGetValue(c.target, out var bd) ? bd : null;
                        return "Beat " + (b != null ? b.name + ", keeper of floor " + b.floor : c.target);
                    }
                case "mini": return "Beat " + c.need + (c.need == 1 ? " hall guardian (a mini-boss)" : " hall guardians (mini-bosses)");
            }
            return c.kind;
        }
    }
}
