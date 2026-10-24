// Boons: the temporary relics of one climb (data/boons.json).
//
// They live in RunState, so they are gone the moment the run is: home by
// the gate or an anchor, death, or quitting. Nothing about them is saved.
// Each has a rarity, says plainly what it costs, and stacks up to a limit.
// Stats are added per stack in PlayerState.Recalc; the rest are effects the
// code reads by name (Sum):
//
//   element_damage   class powers and fusions with an element hit harder
//   kill_haste       every kill: faster for 3 seconds
//   elite_heal       every elite killed gives back health
//   enemy_hp         enemies on floors grown after it have more health
//   cheat_death      once a floor, a killing blow leaves 1 health
//
// Boons come from keepers (a choice of three), mini-bosses and Elite
// Challenges (sometimes), and every few floors of the Endless.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class BoonDef
    {
        public string id, name, rarity = "common", desc = "";
        public int stacks = 1;
        public readonly Dictionary<string, float> stats = new Dictionary<string, float>();
        public readonly Dictionary<string, float> effects = new Dictionary<string, float>();
    }

    public sealed class BoonData
    {
        public readonly Dictionary<string, BoonDef> boons = new Dictionary<string, BoonDef>();
        public readonly Dictionary<string, float> weights = new Dictionary<string, float>();
        public readonly Dictionary<string, Rgba> colors = new Dictionary<string, Rgba>();
        public int bossChoice = 3, endlessEvery = 5;
        public float miniChance = 0.35f, bannerChance = 0.5f;

        public static readonly HashSet<string> Effects = new HashSet<string> { "element_damage", "kill_haste", "elite_heal", "enemy_hp", "cheat_death" };

        public static BoonData FromJson(JObj root, List<string> problems)
        {
            var d = new BoonData();
            if (root == null) return d;
            var w = root.Obj("rarity_weights");
            if (w != null) foreach (var kv in w) d.weights[kv.Key] = w.Float(kv.Key);
            var c = root.Obj("rarity_colors");
            if (c != null) foreach (var kv in c) d.colors[kv.Key] = Rgba.Hex(c.Str(kv.Key));
            var b = root.Obj("boons");
            if (b != null)
                foreach (var kv in b)
                {
                    var o = (JObj)kv.Value;
                    var x = new BoonDef { id = kv.Key, name = o.Str("name", kv.Key), rarity = o.Str("rarity", "common"), desc = o.Str("desc"), stacks = Math.Max(1, o.Int("stacks", 1)) };
                    var st = o.Obj("stats");
                    if (st != null) foreach (var s in st) x.stats[s.Key] = st.Float(s.Key);
                    var ef = o.Obj("effects");
                    if (ef != null) foreach (var s in ef) x.effects[s.Key] = ef.Float(s.Key);
                    d.boons[kv.Key] = x;
                    foreach (var s in x.stats.Keys)
                        if (!Stats.ByKey.ContainsKey(s)) problems.Add("boons: " + x.id + " names an unknown stat '" + s + "'");
                    foreach (var s in x.effects.Keys)
                        if (!Effects.Contains(s)) problems.Add("boons: " + x.id + " has an unknown effect '" + s + "'");
                    if (!d.weights.ContainsKey(x.rarity)) problems.Add("boons: " + x.id + " has an unknown rarity '" + x.rarity + "'");
                    if (x.desc == "") problems.Add("boons: " + x.id + " does not say what it does");
                }
            var dr = root.Obj("drops");
            if (dr != null)
            {
                d.bossChoice = dr.Int("boss_choice", 3);
                d.miniChance = dr.Float("mini_chance", 0.35f);
                d.bannerChance = dr.Float("banner_chance", 0.5f);
                d.endlessEvery = Math.Max(1, dr.Int("endless_every", 5));
            }
            return d;
        }

        public Rgba Color(string rarity) => colors.TryGetValue(rarity, out var c) ? c : Rgba.White;
    }

    public static class Boons
    {
        static BoonData B(Game g) => g.Data.boons;

        public static int Stacks(Game g, string id) => g.Run != null && g.Run.boons.TryGetValue(id, out var n) ? n : 0;

        /// The total of an effect over every boon held, stacks counted.
        public static float Sum(Game g, string effect)
        {
            if (g.Run == null) return 0f;
            float t = 0f;
            foreach (var kv in g.Run.boons)
                if (B(g).boons.TryGetValue(kv.Key, out var d) && d.effects.TryGetValue(effect, out var v)) t += v * kv.Value;
            return t;
        }

        public static bool CanTake(Game g, string id) => g.Run != null && B(g).boons.TryGetValue(id, out var d) && Stacks(g, id) < d.stacks;

        /// Up to `n` different boons that can still be taken, by rarity (deeper floors lean rarer).
        public static List<BoonDef> Offer(Game g, Rng rng, int n)
        {
            var o = new List<BoonDef>();
            var pool = new List<BoonDef>();
            foreach (var d in B(g).boons.Values) if (CanTake(g, d.id)) pool.Add(d);
            float depth = g.Run != null ? Math.Min(1f, g.Run.floor / 20f) : 0f;
            for (int k = 0; k < n && pool.Count > 0; k++)
            {
                float total = 0f;
                foreach (var d in pool) total += Weight(g, d, depth);
                float x = rng.Float() * total;
                BoonDef pick = pool[pool.Count - 1];
                foreach (var d in pool)
                {
                    float w = Weight(g, d, depth);
                    if (x < w) { pick = d; break; }
                    x -= w;
                }
                o.Add(pick);
                pool.Remove(pick);
            }
            return o;
        }

        static float Weight(Game g, BoonDef d, float depth)
        {
            float w = B(g).weights.TryGetValue(d.rarity, out var v) ? v : 1f;
            if (d.rarity == "rare") w *= 1f + depth;
            if (d.rarity == "legendary") w *= 1f + 2f * depth;
            return w;
        }

        public static bool Take(Game g, string id)
        {
            if (!CanTake(g, id)) return false;
            g.Run.boons[id] = Stacks(g, id) + 1;
            var d = B(g).boons[id];
            g.Toast("Boon: " + d.name + (Stacks(g, id) > 1 ? " (x" + Stacks(g, id) + ")" : "") + ". " + d.desc);
            g.Sfx("levelup", 1.5f, -4f);
            g.Changed();
            return true;
        }

        /// A boon found lying in the world: one at random, no choice.
        public static BoonDef GrantRandom(Game g, Rng rng)
        {
            var o = Offer(g, rng, 1);
            if (o.Count == 0) return null;
            Take(g, o[0].id);
            return o[0];
        }

        /// The line the HUD shows on a floor, or "".
        public static string HudLine(Game g)
        {
            if (g.Run == null || g.Run.boons.Count == 0) return "";
            var parts = new List<string>();
            foreach (var kv in g.Run.boons)
                if (B(g).boons.TryGetValue(kv.Key, out var d)) parts.Add(d.name + (kv.Value > 1 ? " x" + kv.Value : ""));
            return "Boons: " + string.Join(", ", parts);
        }
    }
}
