// Levels, prestige and mastery.
//
//   Level 1 .. Level 100          (tier 0)
//   Level 1+ .. Level 100+        (tier 1)
//   Level 1++ .. Level 100++      (tier 2)
//   MAX                           (tier 3): levels stop; experience earns
//                                 mastery points instead, up to a fixed total
//
// The level is always a number from 1 to 100 and the tier a number from 0 to
// 3, kept apart, so nothing ever has to encode "142" or "level 250".
// Every tenth level is an ability choice. Prestige keeps every ability and
// adds permanent bonuses (see PlayerState.Recalc and Difficulty.ForFloor).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class Levels
    {
        /// Experience to go from `level` to the next one.
        public static int XpFor(int level, int tier)
        {
            float l = Mth.Clamp(level, 1, PlayerState.MaxLevel);
            return (int)MathF.Round((30f + 12f * l + 0.6f * l * l) * (1f + 0.5f * Mth.Clamp(tier, 0, 2)));
        }

        /// Everything it takes to climb one whole tier, for the menus.
        public static int XpForTier(int tier)
        {
            int total = 0;
            for (int l = 1; l <= PlayerState.MaxLevel; l++) total += XpFor(l, tier);
            return total;
        }

        public static bool IsChoiceLevel(int level) => level % 10 == 0;

        /// Add experience, already scaled. Handles any number of level-ups,
        /// the step into the next tier, and mastery at MAX.
        public static void Give(PlayerState p, int n)
        {
            var g = p.g;
            int guard = 0;
            int levelBefore = p.level, tierBefore = p.tier, choicesBefore = p.choices;
            while (n > 0 && guard++ < 1000)
            {
                if (p.IsMax)
                {
                    GiveMastery(p, n);
                    break;
                }
                int need = XpFor(p.level, p.tier);
                int room = need - p.xp;
                if (n < room)
                {
                    p.xp += n;
                    break;
                }
                n -= room;
                p.xp = 0;
                if (p.level < PlayerState.MaxLevel) LevelUp(p);
                else Prestige(p);
            }
            // several levels at once are announced once
            if (p.level != levelBefore || p.tier != tierBefore)
            {
                g.Sfx("levelup");
                g.Toast(p.LevelText() + ". Health restored." + (p.choices > choicesBefore ? " Choose a new ability." : ""));
                g.RequestSave();
            }
            g.Changed();
        }

        static void LevelUp(PlayerState p)
        {
            var g = p.g;
            p.level++;
            g.Changed();
            p.hp = p.MaxHp();
            if (IsChoiceLevel(p.level)) p.choices++;
        }

        /// Level 100 is finished: on to 1+, 1++ or MAX. Everything learned
        /// is kept.
        static void Prestige(PlayerState p)
        {
            var g = p.g;
            p.tier = Math.Min(PlayerState.MaxTier, p.tier + 1);
            p.level = p.IsMax ? PlayerState.MaxLevel : 1;
            p.rerolls++;
            g.Changed();
            p.hp = p.MaxHp();
            g.Sfx("levelup", 0.7f);
            g.Sfx("gate", 1.2f, -4f);
            string head, body;
            if (p.IsMax)
            {
                head = "LEVEL MAX";
                body = "There are no more levels to climb. From here, experience earns mastery points, spent on tracks in the pack under Mastery. Every eighth point is another ability choice, and those choices are the most likely of all to turn up EX.";
            }
            else
            {
                head = p.tier == 1 ? "LEVEL 1+" : "LEVEL 1++";
                body = "You begin again from level 1" + (p.tier == 1 ? "+" : "++") + " and keep every ability you have chosen.\n\n"
                    + "For good: more health and damage, more luck with ranks, better ability offers" + (p.tier == 2 ? " and a fourth card to choose from" : "")
                    + ". The Cuttings answer in kind: everything down there is stronger now, and drops better.";
            }
            g.QueueMessage(head + "\n\n" + body + "\n\nOne ability reroll has been added.");
            g.RequestSave();
        }

        static void GiveMastery(PlayerState p, int n)
        {
            var g = p.g;
            if (p.masteryEarned >= Mastery.TotalRanks)
            {
                p.masteryXp = 0;
                return;
            }
            p.masteryXp += n;
            int guard = 0;
            while (p.masteryEarned < Mastery.TotalRanks && p.masteryXp >= Mastery.XpForPoint(p.masteryEarned) && guard++ < 1000)
            {
                p.masteryXp -= Mastery.XpForPoint(p.masteryEarned);
                p.masteryEarned++;
                g.Sfx("levelup", 1.2f, -3f);
                if (p.masteryEarned % Mastery.PointsPerChoice == 0)
                {
                    p.choices++;
                    g.Toast("Mastery point " + p.masteryEarned + ". Choose a new ability.");
                }
                else g.Toast("Mastery point " + p.masteryEarned + ". Spend it in the pack under Mastery.");
                g.RequestSave();
            }
            if (p.masteryEarned >= Mastery.TotalRanks) p.masteryXp = 0;
        }
    }

    public sealed class MasteryTrack
    {
        public string id, name, desc, stat;
        public float per;
        public int max;
    }

    /// The endgame after MAX: a fixed set of tracks, each with a fixed number
    /// of ranks. It ends: when every track is full there is nothing more to
    /// earn, so the numbers can never run away.
    public static class Mastery
    {
        public const int PointsPerChoice = 8;

        public static readonly List<MasteryTrack> Tracks = new List<MasteryTrack>
        {
            new MasteryTrack { id = "might", name = "Might", desc = "+1% to all damage", stat = "damage", per = 0.01f, max = 20 },
            new MasteryTrack { id = "vigor", name = "Vigor", desc = "+1.5% health", stat = "max_hp_pct", per = 0.015f, max = 20 },
            new MasteryTrack { id = "precision", name = "Precision", desc = "+0.5% critical chance", stat = "crit_chance", per = 0.005f, max = 20 },
            new MasteryTrack { id = "haste", name = "Haste", desc = "abilities return 1% sooner", stat = "cooldown", per = 0.01f, max = 20 },
            new MasteryTrack { id = "fortune", name = "Fortune", desc = "+2% luck with ranks", stat = "luck", per = 0.02f, max = 20 },
            new MasteryTrack { id = "thrift", name = "Thrift", desc = "+2% tallies found", stat = "money", per = 0.02f, max = 20 },
            new MasteryTrack { id = "harvest", name = "Harvest", desc = "+3% from gathering", stat = "gather", per = 0.03f, max = 20 },
            new MasteryTrack { id = "insight", name = "Insight", desc = "ability offers lean a little higher in rank", stat = "", per = 0.03f, max = 20 },
        };

        public static int TotalRanks
        {
            get
            {
                int n = 0;
                foreach (var t in Tracks) n += t.max;
                return n;
            }
        }

        public static MasteryTrack Track(string id)
        {
            foreach (var t in Tracks)
                if (t.id == id) return t;
            return null;
        }

        public static int XpForPoint(int earned) => 4000 + 150 * Mth.Clamp(earned, 0, 400);

        public static int Spent(PlayerState p)
        {
            int n = 0;
            foreach (var kv in p.mastery) n += kv.Value;
            return n;
        }

        public static int Unspent(PlayerState p) => Math.Max(0, p.masteryEarned - Spent(p));
        public static int Rank(PlayerState p, string id) => p.mastery.TryGetValue(id, out var r) ? r : 0;

        public static bool Spend(PlayerState p, string id)
        {
            var t = Track(id);
            if (t == null || Unspent(p) <= 0 || Rank(p, id) >= t.max) return false;
            p.mastery[id] = Rank(p, id) + 1;
            p.g.Changed();
            p.g.Sfx("build");
            p.g.RequestSave();
            return true;
        }
    }
}
