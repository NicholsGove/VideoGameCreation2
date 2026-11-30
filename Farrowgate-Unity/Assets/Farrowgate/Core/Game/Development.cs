// Village development (Phase 7 of the city plan): Farrowgate grows with what
// the player puts into it. The Town Hall keeps a list of projects
// (data/services.d/development.json); each wants tallies and materials, given
// a little at a time, and one wants the forest cleared of its beasts. A
// finished project sets a flag ("town_<id>") that the town, its shops and
// its people look for, so its effects are in the world, not just on a list:
// new stalls, a glasshouse that trades, guards on the walls, new cottages and
// the people who move into them.
//
// Reputation is earned by projects, by requests done for the town's people
// and by contracts done at its boards. It opens later projects and fills the
// shops' shelves (Economy.Stock).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class ProjectDef
    {
        public string id = "", title = "", desc = "", done = "", after = "", afterFlag = "", afterText = "";
        public int rep, points, beasts;
        public readonly Dictionary<string, int> cost = new Dictionary<string, int>();     // item id (or "tallies") -> how many

        public static ProjectDef FromJson(JObj o)
        {
            var p = new ProjectDef
            {
                id = o.Str("id"), title = o.Str("title"), desc = o.Str("desc"), done = o.Str("done"),
                after = o.Str("after"), afterFlag = o.Str("after_flag"), afterText = o.Str("after_text"),
                rep = o.Int("rep"), points = o.Int("points", 1), beasts = o.Int("beasts"),
            };
            foreach (var kv in Data.Counts(o.Obj("cost"))) if (kv.Value > 0) p.cost[kv.Key] = kv.Value;
            return p;
        }
    }

    public static class Development
    {
        public static string Flag(string id) => "town_" + id;

        public static bool Done(Game g, string id) => g.W.town.projects.Contains(id);

        public static ProjectDef Def(Game g, string id)
        {
            foreach (var p in g.Data.services.projects) if (p.id == id) return p;
            return null;
        }

        // ------------------------------------------------------------ reputation

        /// Requests finished for Farrowgate's own people.
        public static int RequestsDone(Game g)
        {
            int n = 0;
            foreach (var kv in g.Data.npcs)
                if (kv.Value.where == "town" && g.W.npc.TryGetValue(kv.Key, out var st)) n += st.step;
            return n;
        }

        public static int Points(Game g)
        {
            int n = 0;
            foreach (var p in g.Data.services.projects) if (Done(g, p.id)) n += p.points;
            n += RequestsDone(g);
            n += (g.W.town.Done("guild") + g.W.town.Done("bounty")) / 3;
            return n;
        }

        public static int Level(Game g)
        {
            var th = g.Data.services.repThresholds;
            int pts = Points(g), lvl = 0;
            for (int i = 0; i < th.Count; i++) if (pts >= th[i]) lvl = i;
            return lvl;
        }

        public static string LevelName(Game g, int lvl)
        {
            var names = g.Data.services.repNames;
            return names.Count == 0 ? "Level " + lvl : names[Mth.Clamp(lvl, 0, names.Count - 1)];
        }

        /// Points still to earn for the next level (0 at the top).
        public static int ToNext(Game g)
        {
            var th = g.Data.services.repThresholds;
            int lvl = Level(g);
            return lvl + 1 < th.Count ? th[lvl + 1] - Points(g) : 0;
        }

        // ------------------------------------------------------------ projects

        /// Whether a project can be worked on now; `why` says what it waits for.
        public static bool Open(Game g, ProjectDef p, out string why)
        {
            why = "";
            if (Done(g, p.id)) { why = "Finished."; return false; }
            if (p.after != "" && !Done(g, p.after)) { why = "After " + (Def(g, p.after)?.title ?? p.after) + "."; return false; }
            if (p.afterFlag != "" && !g.Flag(p.afterFlag)) { why = p.afterText != "" ? p.afterText : "Not yet."; return false; }
            if (Level(g) < p.rep) { why = "When the town knows you better: " + LevelName(g, p.rep) + "."; return false; }
            return true;
        }

        public static int Given(Game g, ProjectDef p, string item) => g.W.town.given.TryGetValue(p.id + "|" + item, out int n) ? n : 0;

        public static int Still(Game g, ProjectDef p, string item) => p.cost.TryGetValue(item, out int need) ? Math.Max(0, need - Given(g, p, item)) : 0;

        public static int BeastsLeft(Game g, ProjectDef p) => Math.Max(0, p.beasts - g.W.town.beasts);

        public static bool Complete(Game g, ProjectDef p)
        {
            foreach (var kv in p.cost) if (Still(g, p, kv.Key) > 0) return false;
            return BeastsLeft(g, p) == 0;
        }

        /// What the player has toward the rest of it: each thing still wanted, from the pack (and money from the purse).
        public static int CanGive(Game g, ProjectDef p, string item) =>
            Math.Min(Still(g, p, item), item == "tallies" ? g.P.tallies : g.P.Count(item));

        /// Give all that can be given now. Returns false (and why) when there was nothing to give.
        public static bool Give(Game g, ProjectDef p, out string what)
        {
            what = "";
            if (!Open(g, p, out var why)) { what = why; return false; }
            var parts = new List<string>();
            foreach (var kv in p.cost)
            {
                int n = CanGive(g, p, kv.Key);
                if (n <= 0) continue;
                if (kv.Key == "tallies") g.P.tallies -= n;
                else
                {
                    g.P.RemoveItem(kv.Key, n);
                    // produce given to the town goes into its larder
                    var it = g.Data.Item(kv.Key);
                    if (it.food && it.type == "produce") Economy.Feed(g, it.value * n / 2);
                }
                g.W.town.given[p.id + "|" + kv.Key] = Given(g, p, kv.Key) + n;
                parts.Add((kv.Key == "tallies" ? n + " tallies" : g.Data.NameOf(kv.Key) + " x" + n));
            }
            if (parts.Count == 0)
            {
                what = Complete(g, p) ? "" : BeastsLeft(g, p) > 0 ? "The forest's beasts are still to be dealt with." : "You have nothing it still needs.";
                if (what != "") return false;
            }
            else what = "Given: " + string.Join(", ", parts) + ".";
            g.Sfx("coin");
            TryFinish(g, p);
            g.Changed();
            g.RequestSave();
            return true;
        }

        /// Finish a project whose every need is met.
        public static bool TryFinish(Game g, ProjectDef p)
        {
            if (Done(g, p.id) || !Complete(g, p)) return false;
            int before = Level(g);
            g.W.town.projects.Add(p.id);
            g.SetFlag(Flag(p.id));
            g.Toast(p.title + ": done. " + p.done);
            g.Sfx("levelup", 1.0f, -4f);
            int after = Level(g);
            if (after > before) g.Toast("Farrowgate thinks well of you: " + LevelName(g, after) + ".");
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ the forest

        /// Beasts roam the Northern Forest by night while the town has asked for it to be cleared.
        public static bool BeastsAbroad(Game g)
        {
            var p = Def(g, "forest");
            return p != null && Open(g, p, out _) && BeastsLeft(g, p) > 0;
        }

        public static void BeastSlain(Game g)
        {
            var p = Def(g, "forest");
            if (p == null || !Open(g, p, out _) || BeastsLeft(g, p) <= 0) return;
            g.W.town.beasts++;
            int left = BeastsLeft(g, p);
            g.Toast(left > 0 ? "A forest beast is down. " + left + " more to clear the forest." : "The last of the forest's beasts is down. Tell the Town Hall.");
            TryFinish(g, p);
            g.RequestSave();
        }
    }
}
