// One owned piece of equipment: a gun, a melee weapon, a piece of armor or
// an accessory. What it *is* comes from data (weapons.json, items.json);
// what makes this one different from the next is here: its rank, its
// upgrade level and the extra properties it rolled.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Affix
    {
        public string stat = "";
        public float value;
    }

    public class GearInst
    {
        public int uid;                 // unique for this save
        public string id = "";          // the definition
        public Rank rank = Rank.E;
        public int level;               // upgrade tier
        public List<Affix> affixes = new List<Affix>();
        public string trait = "";       // an EX item's own trait
        public string curse = "";       // a cursed item's curse: power with a price (see Gear.Curses)
        public string enchant = "";     // the one enchantment laid on it at the table (see Loot/Enchants.cs)
        public bool curseSeen;          // the player has been told what the curse costs
        // guns only
        public int mag;
        public bool barrel, magazine;
        public bool seen = true;        // false until the player has looked at it in the pack

        public JObj ToJson()
        {
            var o = new JObj { { "id", id }, { "uid", uid }, { "rank", Ranks.Name(rank) }, { "level", level } };
            if (affixes.Count > 0)
            {
                var a = new JArr();
                foreach (var x in affixes) a.Add(new JObj { { "s", x.stat }, { "v", (double)x.value } });
                o["affixes"] = a;
            }
            if (trait != "") o["trait"] = trait;
            if (curse != "") { o["curse"] = curse; o["curse_seen"] = curseSeen; }
            if (enchant != "") o["enchant"] = enchant;
            return o;
        }

        public void ReadCommon(JObj o)
        {
            id = o.Str("id");
            uid = o.Int("uid");
            rank = Ranks.Parse(o.Str("rank", "E"));
            level = o.Int("level");
            trait = o.Str("trait");
            curse = o.Str("curse");
            if (Gear.Curse(curse) == null) curse = "";
            curseSeen = o.Bool("curse_seen");
            enchant = o.Str("enchant");
            var a = o.Arr("affixes");
            if (a != null)
                foreach (var x in a)
                {
                    var xo = (JObj)x;
                    affixes.Add(new Affix { stat = xo.Str("s"), value = xo.Float("v") });
                }
        }

        public static GearInst FromJson(JObj o)
        {
            var g = new GearInst();
            g.ReadCommon(o);
            return g;
        }
    }

    public sealed class GunInst : GearInst { }

    /// The traits only EX items carry. One per item, chosen when it drops.
    public sealed class ExTrait
    {
        public string id, name, desc, kind;         // kind: "weapon" or "armor"
        public Dictionary<string, float> stats = new Dictionary<string, float>();
    }

    public static class Gear
    {
        sealed class Pool
        {
            public string stat;
            public float lo, hi;
            public Pool(string stat, float lo, float hi) { this.stat = stat; this.lo = lo; this.hi = hi; }
        }

        // What an item may roll. Values are for a rank D item; higher ranks roll more.
        static readonly Pool[] GunPool =
        {
            new Pool("crit_chance", 0.03f, 0.06f), new Pool("crit_damage", 0.10f, 0.20f), new Pool("reload_speed", 0.08f, 0.15f),
            new Pool("mag_size", 0.10f, 0.20f), new Pool("range", 0.08f, 0.15f), new Pool("fire_rate", 0.04f, 0.08f),
            new Pool("accuracy", 0.10f, 0.20f), new Pool("boss_damage", 0.06f, 0.12f), new Pool("elite_damage", 0.08f, 0.15f),
            new Pool("armor_pen", 0.08f, 0.15f), new Pool("burn", 0.05f, 0.10f), new Pool("shock", 0.04f, 0.08f),
            new Pool("poison", 0.05f, 0.10f), new Pool("lifesteal", 0.004f, 0.008f), new Pool("luck", 0.04f, 0.08f),
            new Pool("deadeye", 0.06f, 0.12f),
        };
        static readonly Pool[] MeleePool =
        {
            new Pool("crit_chance", 0.03f, 0.06f), new Pool("crit_damage", 0.10f, 0.20f), new Pool("melee_speed", 0.05f, 0.10f),
            new Pool("stagger", 0.12f, 0.25f), new Pool("bleed", 0.10f, 0.20f), new Pool("melee_lifesteal", 0.01f, 0.02f),
            new Pool("boss_damage", 0.06f, 0.12f), new Pool("elite_damage", 0.08f, 0.15f), new Pool("armor_pen", 0.08f, 0.15f),
            new Pool("heavy_damage", 0.12f, 0.25f), new Pool("combo_damage", 0.03f, 0.06f), new Pool("gather", 0.10f, 0.25f),
        };
        static readonly Pool[] ArmorPool =
        {
            new Pool("max_hp", 5f, 10f), new Pool("defense", 1f, 2f), new Pool("move_speed", 0.02f, 0.04f),
            new Pool("regen", 0.15f, 0.3f), new Pool("roll_recovery", 0.05f, 0.10f), new Pool("xp", 0.03f, 0.06f),
            new Pool("money", 0.05f, 0.10f), new Pool("luck", 0.03f, 0.06f), new Pool("resist", 0.01f, 0.02f),
            new Pool("thorns", 3f, 6f), new Pool("cooldown", 0.02f, 0.04f), new Pool("heal_power", 0.05f, 0.10f),
            new Pool("shield", 4f, 8f), new Pool("dodge", 0.01f, 0.02f),
        };

        public static readonly List<ExTrait> ExTraits = new List<ExTrait>
        {
            new ExTrait { id = "echoing", kind = "weapon", name = "Echoing", desc = "One shot in six fires twice.", stats = { { "echo", 0.16f } } },
            new ExTrait { id = "sundering", kind = "weapon", name = "Sundering", desc = "Ignores half of all armor and staggers much harder.", stats = { { "armor_pen", 0.5f }, { "stagger", 0.6f } } },
            new ExTrait { id = "hungering", kind = "weapon", name = "Hungering", desc = "Drinks life from every wound it makes.", stats = { { "lifesteal", 0.025f }, { "melee_lifesteal", 0.06f } } },
            new ExTrait { id = "kingslaying", kind = "weapon", name = "Kingslaying", desc = "A third more damage to bosses and elites.", stats = { { "boss_damage", 0.33f }, { "elite_damage", 0.33f } } },
            new ExTrait { id = "undying", kind = "armor", name = "Undying", desc = "Far more health, and it grows back.", stats = { { "max_hp_pct", 0.2f }, { "regen", 1.2f } } },
            new ExTrait { id = "warded", kind = "armor", name = "Warded", desc = "A barrier of rootglass, and a tenth of all harm turned aside.", stats = { { "shield", 30f }, { "resist", 0.10f } } },
            new ExTrait { id = "quickened", kind = "armor", name = "Quickened", desc = "Faster on foot, and abilities return sooner.", stats = { { "move_speed", 0.10f }, { "cooldown", 0.15f }, { "roll_recovery", 0.25f } } },
            new ExTrait { id = "fated", kind = "armor", name = "Fated", desc = "Fortune leans your way in everything.", stats = { { "luck", 0.30f }, { "money", 0.25f }, { "xp", 0.15f } } },
            // traits that change how a weapon plays (their effects are in Combat and Player)
            new ExTrait { id = "riftbane", kind = "weapon", name = "Riftbane", desc = "Half again as hard against anything frozen in place." },
            new ExTrait { id = "echo_edge", kind = "weapon", name = "Echoing Edge", desc = "A melee weapon: every fifth blow that lands sends a slash flying on ahead." },
            new ExTrait { id = "momentum", kind = "weapon", name = "Momentum", desc = "A melee weapon: a charged blow gathers half as much again." },
        };

        /// Curses: power with a price, said plainly before the item is worn,
        /// and cleansed at the farm (the curse goes, and so does its power).
        public static readonly List<ExTrait> Curses = new List<ExTrait>
        {
            new ExTrait { id = "bloodthirst", kind = "weapon", name = "Bloodthirst", desc = "A third more damage, but a fifth less health.", stats = { { "damage", 0.33f }, { "max_hp_pct", -0.2f } } },
            new ExTrait { id = "covetous", kind = "armor", name = "Covetous", desc = "40% more luck and money, but 4 less defense and a tenth less health.", stats = { { "luck", 0.4f }, { "money", 0.4f }, { "defense", -4f }, { "max_hp_pct", -0.1f } } },
            new ExTrait { id = "hollowing", kind = "weapon", name = "Hollowing", desc = "Critical hits land 60% harder, but every heal is a third weaker.", stats = { { "crit_damage", 0.6f }, { "heal_power", -0.33f } } },
            new ExTrait { id = "leaden", kind = "armor", name = "Leaden", desc = "12 more defense and a quarter more health, but 12% slower on foot.", stats = { { "defense", 12f }, { "max_hp_pct", 0.25f }, { "move_speed", -0.12f } } },
        };

        public const float CurseChance = 0.04f;

        public static ExTrait Curse(string id)
        {
            foreach (var t in Curses)
                if (t.id == id) return t;
            return null;
        }

        /// What reforging costs: scrap and metal at the forge, more for better items.
        public static Dictionary<string, int> ReforgeCost(GearInst g) => new Dictionary<string, int> { { "scrap", 6 }, { "rare_metal", 1 }, { "tallies", 80 + 60 * (int)g.rank } };

        /// Reforge: roll the item's extra properties again. Its rank, upgrades,
        /// EX trait, curse and enchantment are kept; nothing is destroyed.
        public static void Reforge(Data data, GearInst g, Rng rng)
        {
            string trait = g.trait, curse = g.curse;
            RollAffixes(g, Kind(data, g.id), rng);
            g.trait = trait;
            g.curse = curse;
        }

        /// What cleansing a curse costs: rootglass and tallies, more for better items.
        public static Dictionary<string, int> CleanseCost(GearInst g) => new Dictionary<string, int> { { "rootglass", 1 }, { "tallies", 150 + 75 * (int)g.rank } };

        public static ExTrait Trait(string id)
        {
            foreach (var t in ExTraits)
                if (t.id == id) return t;
            return null;
        }

        /// "gun", "melee", "armor" or "" for something that is not gear.
        public static string Kind(Data data, string id)
        {
            if (data.weapons.TryGetValue(id, out var w)) return w.IsMelee ? "melee" : "gun";
            if (data.items.TryGetValue(id, out var it) && it.type == "armor") return "armor";
            return "";
        }

        /// A new instance of `id` at `rank`, with the extra properties that
        /// rank brings. `uid` comes from the owner's counter.
        public static GearInst Make(Data data, string id, Rank rank, Rng rng, int uid)
        {
            string kind = Kind(data, id);
            GearInst g = kind == "gun" ? new GunInst() : new GearInst();
            g.id = id;
            g.uid = uid;
            g.rank = rank;
            if (kind == "gun") g.mag = data.weapons[id].magazine;
            RollAffixes(g, kind, rng);
            return g;
        }

        static void RollAffixes(GearInst g, string kind, Rng rng)
        {
            g.affixes.Clear();
            g.trait = "";
            var pool = kind == "gun" ? GunPool : kind == "melee" ? MeleePool : ArmorPool;
            int n = Ranks.Affixes[(int)g.rank];
            // how much stronger than a rank D roll: nothing at D, rising to double at EX
            float scale = 1f + 0.16f * Math.Max(0, (int)g.rank - (int)Rank.D);
            var used = new HashSet<int>();
            for (int k = 0; k < n && used.Count < pool.Length; k++)
            {
                int i = rng.Int(pool.Length);
                for (int tries = 0; tries < 20 && used.Contains(i); tries++) i = rng.Int(pool.Length);
                if (used.Contains(i)) continue;
                used.Add(i);
                var p = pool[i];
                float v = rng.Range(p.lo, p.hi) * scale;
                // whole-number stats stay whole
                if (p.lo >= 1f) v = MathF.Round(v);
                g.affixes.Add(new Affix { stat = p.stat, value = v });
            }
            string want = kind == "armor" ? "armor" : "weapon";
            if (g.rank == Rank.EX)
            {
                var opts = ExTraits.FindAll(t => t.kind == want && (kind == "melee" || (t.id != "echo_edge" && t.id != "momentum")));
                g.trait = opts[rng.Int(opts.Count)].id;
            }
            // a good find is now and then cursed
            g.curse = "";
            if ((int)g.rank >= (int)Rank.B && rng.Chance(CurseChance))
            {
                var cs = Curses.FindAll(t => t.kind == want);
                if (cs.Count > 0) g.curse = cs[rng.Int(cs.Count)].id;
            }
        }

        public static string BaseName(Data data, GearInst g) => data.NameOf(g.id);

        /// What it would sell for.
        public static int Value(Data data, GearInst g)
        {
            int basis = data.weapons.TryGetValue(g.id, out var w) ? Math.Max(20, w.price / 3) : Math.Max(8, data.Item(g.id).value / 2);
            return Mth.RoundToInt(basis * Ranks.Worth[(int)g.rank] * (1f + 0.25f * g.level));
        }

        public const int MaxUpgrade = 5;

        /// What the next upgrade of a melee weapon or a piece of armor costs.
        /// Each step is +15% damage (melee) or +8% to everything the piece gives
        /// (armor). The last step of a boss's set needs that boss's own material.
        public static UpgradeCost UpgradeCost(Data data, GearInst g)
        {
            var c = new UpgradeCost();
            int n = g.level + 1;
            c.tallies = Mth.RoundToInt(80f * n * (1f + 0.3f * (int)g.rank));
            if (Kind(data, g.id) == "melee")
            {
                c.materials["scrap"] = 3 + 2 * g.level;
                if (g.level >= 1) c.materials["copper_ore"] = 2 * g.level;
                // the top steps want metal from the deep yards
                if (g.level >= 3 && data.items.ContainsKey("rare_metal")) c.materials["rare_metal"] = g.level - 2;
                // and a named weapon's last step wants the gate's own glass
                if (g.level >= 4 && data.weapons.TryGetValue(g.id, out var nw) && nw.named && data.items.ContainsKey("rootglass")) c.materials["rootglass"] = 1;
            }
            else
            {
                c.materials["hide"] = 2 + g.level;
                if (g.level >= 2) c.materials["scrap"] = 2 * g.level;
                var def = data.Item(g.id);
                // armor from the deeper floors is laced and plated with what lives there
                if (def.floorMin >= 9 && g.level >= 2 && data.items.ContainsKey("sinew")) c.materials["sinew"] = g.level - 1;
                if (def.floorMin >= 13 && g.level >= 3 && data.items.ContainsKey("chitin")) c.materials["chitin"] = g.level - 2;
                if (g.level >= 4 && !string.IsNullOrEmpty(def.set) && data.sets.TryGetValue(def.set, out var sd) && !string.IsNullOrEmpty(sd.boss)
                    && data.bosses.TryGetValue(sd.boss, out var bd) && data.items.ContainsKey(bd.material))
                    c.materials[bd.material] = 1;
            }
            return c;
        }

        /// The lines describing what this instance adds beyond its definition.
        public static List<string> AffixLines(GearInst g)
        {
            var o = new List<string>();
            foreach (var a in g.affixes) o.Add(Stats.Describe(a.stat, a.value));
            var t = Trait(g.trait);
            if (t != null) o.Add(t.name + ": " + t.desc);
            var c = Curse(g.curse);
            if (c != null) o.Add("CURSED, " + c.name + ": " + c.desc);
            return o;
        }
    }
}
