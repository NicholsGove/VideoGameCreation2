// Enchantments, laid at the enchanting table at home (data/enchants.json).
//
// One enchantment to an item. A weapon's go on guns and melee weapons, an
// armor's on any piece but a charm, a charm's only on charms. Laying a new
// one replaces the old (the table asks first). There is no chance in it:
// the cost is shown, paid only when the enchantment is laid, and the
// enchantment does exactly what it says. Nothing is ever destroyed.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class EnchantDef
    {
        public string id, name, kind = "weapon", desc = "";
        public readonly Dictionary<string, float> stats = new Dictionary<string, float>();
        public Dictionary<string, int> cost = new Dictionary<string, int>();
    }

    public static class Enchants
    {
        public static Dictionary<string, EnchantDef> FromJson(JObj root, List<string> problems)
        {
            var d = new Dictionary<string, EnchantDef>();
            var e = root?.Obj("enchants");
            if (e == null) return d;
            foreach (var kv in e)
            {
                var o = (JObj)kv.Value;
                var x = new EnchantDef { id = kv.Key, name = o.Str("name", kv.Key), kind = o.Str("kind", "weapon"), desc = o.Str("desc"), cost = Data.Counts(o.Obj("cost")) };
                var st = o.Obj("stats");
                if (st != null) foreach (var s in st) x.stats[s.Key] = st.Float(s.Key);
                foreach (var s in x.stats.Keys)
                    if (!Stats.ByKey.ContainsKey(s)) problems.Add("enchants: " + x.id + " names an unknown stat '" + s + "'");
                if (x.kind != "weapon" && x.kind != "armor" && x.kind != "accessory") problems.Add("enchants: " + x.id + " has an unknown kind '" + x.kind + "'");
                d[kv.Key] = x;
            }
            return d;
        }

        public static EnchantDef Def(Game g, string id) => id != null && g.Data.enchants.TryGetValue(id, out var e) ? e : null;

        /// Whether `id` may be laid on `inst`, and if not, why.
        public static bool Fits(Game g, GearInst inst, string id, out string why)
        {
            why = "";
            var e = Def(g, id);
            if (e == null || inst == null) { why = "Nothing to lay."; return false; }
            string kind = Gear.Kind(g.Data, inst.id);
            bool charm = kind == "armor" && g.Data.Item(inst.id).slot == "accessory";
            bool ok = e.kind == "weapon" ? kind == "gun" || kind == "melee" : e.kind == "accessory" ? charm : kind == "armor" && !charm;
            if (!ok) { why = e.name + " goes on " + (e.kind == "weapon" ? "weapons" : e.kind == "accessory" ? "charms" : "armor (not charms)") + "."; return false; }
            if (inst.enchant == id) { why = "It already carries " + e.name + "."; return false; }
            return true;
        }

        /// Lay the enchantment (replacing any other). Only at the farm.
        public static bool Lay(Game g, GearInst inst, string id, out string why)
        {
            if (!Fits(g, inst, id, out why)) return false;
            // at home, or at an enchanter's counter (the Gilded Rune, the Archmage's Tower) for its fee
            var counter = g.AtFarm ? null : Services.Def(g, g.Counter);
            bool town = counter != null && counter.kind == "enchanter";
            if (!g.AtFarm && !town) { why = "Enchantments are laid at the table at home, or at the Gilded Rune in Farrowgate."; return false; }
            int fee = town ? counter.fee : 0;
            var e = Def(g, id);
            if (!g.P.HasAll(e.cost)) { why = e.name + " needs " + g.CostText(e.cost) + "."; return false; }
            if (g.P.tallies < fee) { why = Services.TitleOf(counter.id) + " charges " + fee + " tallies on top of the makings."; return false; }
            g.P.Pay(e.cost);
            g.P.tallies -= fee;
            inst.enchant = id;
            g.Toast(g.Data.NameOf(inst.id) + " now carries " + e.name + ".");
            g.Sfx("clean", 0.9f);
            g.Changed();
            g.RequestSave();
            return true;
        }
    }
}
