// The Bestiary: what the player has fought, from their own record.
//
// An enemy is in it once it has been killed (PlayerState.kills); a keeper
// once it has been beaten (bossKills). What is shown about each is only
// what has been learned: elemental weaknesses found by hitting it
// (PlayerState.affinities), or all of them at once by research at the desk
// at home, which also writes up how it fights. Nothing undiscovered is
// shown, and research never changes a fight.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class Bestiary
    {
        public const int ResearchKills = 5;

        public static int Kills(Game g, string id) => g.P.kills.TryGetValue(id, out var n) ? n : 0;

        /// A foe has died to the player (or their companions).
        public static void OnKilled(Game g, Enemy e)
        {
            if (g.P == null || e.def == null) return;
            g.P.kills[e.def.id] = Kills(g, e.def.id) + 1;
        }

        public static Dictionary<string, int> ResearchCost(Game g, EnemyDef d) => new Dictionary<string, int>
        {
            { "tallies", 40 + 20 * Math.Max(1, d.floorMin) }, { "scrap", 2 + d.floorMin / 5 },
        };

        public static bool CanResearch(Game g, string id, out string why)
        {
            why = "";
            if (!g.Data.enemies.TryGetValue(id, out var d)) { why = "Unknown."; return false; }
            if (g.P.researched.Contains(id)) { why = "Already researched."; return false; }
            if (Kills(g, id) < ResearchKills) { why = "Defeat " + ResearchKills + " to research it (" + Kills(g, id) + " so far)."; return false; }
            if (g.InRegion) { why = "Research is done at the desk at home."; return false; }
            if (!g.P.HasAll(ResearchCost(g, d))) { why = "Research costs " + g.CostText(ResearchCost(g, d)) + "."; return false; }
            return true;
        }

        /// Research an enemy: every element it fears or resists is written down, and how it fights.
        public static bool Research(Game g, string id, out string why)
        {
            if (!CanResearch(g, id, out why)) return false;
            var d = g.Data.enemies[id];
            g.P.Pay(ResearchCost(g, d));
            g.P.researched.Add(id);
            foreach (var el in g.Data.elements.names)
                if (g.Data.elements.ForEnemy(d, el) != 1f) g.P.affinities.Add(id + ":" + el);
            g.Toast("Researched: " + d.name + ".");
            g.Sfx("clean", 1.1f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        /// What is known of an enemy's elements: "WEAK to fire, resists earth".
        public static string KnownElements(Game g, string who, Func<string, float> mult)
        {
            var weak = new List<string>();
            var strong = new List<string>();
            foreach (var el in g.Data.elements.names)
            {
                if (!g.P.affinities.Contains(who + ":" + el)) continue;
                float m = mult(el);
                if (m > 1f) weak.Add(el);
                else if (m <= 0f) strong.Add(el + " (immune)");
                else if (m < 1f) strong.Add(el);
            }
            var parts = new List<string>();
            if (weak.Count > 0) parts.Add("Weak to " + string.Join(", ", weak));
            if (strong.Count > 0) parts.Add("resists " + string.Join(", ", strong));
            return parts.Count > 0 ? string.Join("; ", parts) + "." : "No weakness found yet.";
        }

        /// How an enemy fights, in a sentence (written up by research).
        public static string Notes(EnemyDef d)
        {
            string b;
            switch (d.behaviour)
            {
                case "rusher": b = "Charges straight in. Step aside and hit it as it passes."; break;
                case "brute": b = "Slow, heavy blows with a long wind-up: roll through the swing."; break;
                case "ranged": case "spitter": case "gunner": b = "Keeps its distance and shoots. Close the gap or use cover."; break;
                case "leaper": b = "Leaps across the ground at you. Roll as it lands."; break;
                case "shield": b = "Turns aside hits to its front: get behind it, or break its guard with a charged blow."; break;
                case "ambusher": case "stealth": b = "Waits hidden until you are close. A Crow, or a careful eye, finds it."; break;
                case "healer": b = "Mends the others. Kill it first."; break;
                case "summoner": b = "Calls more of its kind. Kill it before the room fills."; break;
                case "exploder": b = "Bursts when it dies or reaches you. Keep it at range."; break;
                case "turret": b = "Fixed in place, and fires in bursts. Approach between volleys."; break;
                default: b = "Fights in its own way. Watch it, and learn."; break;
            }
            if (d.flying) b += " It flies: the ground's hazards mean nothing to it.";
            if (d.armor > 0f) b += " Plated: armor-piercing hits work best.";
            return b;
        }

        /// Every entry the player has earned, enemies then keepers.
        public static List<string> Known(Game g)
        {
            var o = new List<string>();
            foreach (var d in g.Data.enemies.Values) if (Kills(g, d.id) > 0) o.Add(d.id);
            o.Sort((a, b) => g.Data.enemies[a].floorMin != g.Data.enemies[b].floorMin ? g.Data.enemies[a].floorMin.CompareTo(g.Data.enemies[b].floorMin) : string.CompareOrdinal(a, b));
            return o;
        }
    }
}
