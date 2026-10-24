// Elemental weaknesses and resistances (data/elements.json).
//
// A hit carries its element in HitInfo.element ("" for plain weapons, which
// no table touches). The order every hit is worked out in is fixed:
//
//   1. Combat.Strike: the base damage times the player's stats, the target's
//      kind (boss, elite), execute and berserk, then a critical hit.
//   2. The target's element multiplier (this file).
//   3. Armour, less armour penetration; a shield-bearer's shield.
//   4. Stun and broken bonuses; a barrier soaks what is left.
//
// Statuses (burning, bleeding) are damage over time and are not multiplied
// again. Keepers are never below `boss_min`, so no boss is immune to any
// element and a player of one element can always win.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Elements
    {
        public readonly List<string> names = new List<string>();
        public float bossMin = 0.25f, max = 2f;
        readonly Dictionary<string, Dictionary<string, float>> families = new Dictionary<string, Dictionary<string, float>>();
        readonly Dictionary<string, Dictionary<string, float>> enemies = new Dictionary<string, Dictionary<string, float>>();
        readonly Dictionary<string, List<Dictionary<string, float>>> bosses = new Dictionary<string, List<Dictionary<string, float>>>();
        Dictionary<string, float> flying = new Dictionary<string, float>();

        static Dictionary<string, float> Table(JObj o)
        {
            var t = new Dictionary<string, float>();
            if (o != null) foreach (var kv in o) t[kv.Key] = o.Float(kv.Key);
            return t;
        }

        public static Elements FromJson(JObj root, List<string> problems)
        {
            var e = new Elements();
            if (root == null) return e;
            var n = root.Arr("elements");
            if (n != null) foreach (var x in n) e.names.Add((string)x);
            e.bossMin = root.Float("boss_min", 0.25f);
            e.max = root.Float("max", 2f);
            var f = root.Obj("families");
            if (f != null) foreach (var kv in f) e.families[kv.Key] = Table(kv.Value as JObj);
            e.flying = Table(root.Obj("flying"));
            var en = root.Obj("enemies");
            if (en != null) foreach (var kv in en) e.enemies[kv.Key] = Table(kv.Value as JObj);
            var b = root.Obj("bosses");
            if (b != null)
                foreach (var kv in b)
                {
                    var list = new List<Dictionary<string, float>>();
                    if (kv.Value is JArr arr) foreach (var x in arr) list.Add(Table(x as JObj));
                    else list.Add(Table(kv.Value as JObj));
                    e.bosses[kv.Key] = list;
                }
            e.Check(problems);
            return e;
        }

        void Check(List<string> problems)
        {
            void Each(string where, Dictionary<string, float> t)
            {
                foreach (var kv in t)
                {
                    if (!names.Contains(kv.Key)) problems.Add("elements: " + where + " names an unknown element '" + kv.Key + "'");
                    if (kv.Value < 0f || kv.Value > max) problems.Add("elements: " + where + " has " + kv.Key + " " + kv.Value + " outside 0.." + max);
                }
            }
            foreach (var kv in families) Each("family " + kv.Key, kv.Value);
            foreach (var kv in enemies) Each("enemy " + kv.Key, kv.Value);
            Each("flying", flying);
            foreach (var kv in bosses)
                foreach (var t in kv.Value) Each("boss " + kv.Key, t);
        }

        /// How hard `element` lands on an ordinary enemy (1 when nothing says otherwise).
        public float ForEnemy(EnemyDef d, string element)
        {
            if (string.IsNullOrEmpty(element) || d == null) return 1f;
            if (enemies.TryGetValue(d.id, out var t) && t.TryGetValue(element, out var v)) return Mth.Clamp(v, 0f, max);
            if (d.flying && flying.TryGetValue(element, out var fv)) return Mth.Clamp(fv, 0f, max);
            if (d.family != null && families.TryGetValue(d.family, out var ft) && ft.TryGetValue(element, out var fm)) return Mth.Clamp(fm, 0f, max);
            return 1f;
        }

        /// How hard `element` lands on a keeper in `phase` (1 based). Never below boss_min.
        public float ForBoss(string bossId, int phase, string element)
        {
            if (string.IsNullOrEmpty(element) || !bosses.TryGetValue(bossId, out var list) || list.Count == 0) return 1f;
            var t = list[Mth.Clamp(phase - 1, 0, list.Count - 1)];
            return t.TryGetValue(element, out var v) ? Mth.Clamp(v, bossMin, max) : 1f;
        }

        /// The elements a keeper is weak to and resists in a phase (for the Bestiary).
        public Dictionary<string, float> BossTable(string bossId, int phase)
        {
            if (!bosses.TryGetValue(bossId, out var list) || list.Count == 0) return new Dictionary<string, float>();
            return list[Mth.Clamp(phase - 1, 0, list.Count - 1)];
        }

        public int BossPhases(string bossId) => bosses.TryGetValue(bossId, out var l) ? l.Count : 0;

        /// Shown over the target the first time a player finds out.
        public static string Word(float m) => m <= 0f ? "IMMUNE" : m < 1f ? "resists" : "WEAK";
    }
}
