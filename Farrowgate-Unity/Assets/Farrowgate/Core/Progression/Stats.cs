// Everything about the player that is a number and comes from more than one
// place. Level, prestige, mastery, armor, set bonuses, the weapon in hand and
// abilities all add into one Stats object; combat, movement and the menus
// read from it and never ask where a number came from.
//
// Each stat is a bonus on top of a base. Percent stats are stored as
// fractions (0.25 = +25%) and simply add up, so two +10% sources are +20%.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public enum Stat
    {
        GunDamage, MeleeDamage, Damage, BossDamage, EliteDamage,
        CritChance, CritDamage, Deadeye, DeadeyeDamage, ArmorPen, Execute,
        FireRate, ReloadSpeed, MagSize, Accuracy, Range, Pierce, Explosive, Echo,
        Bleed, Burn, Shock, Poison, StatusDamage,
        MeleeSpeed, Stagger, ComboDamage, HeavyDamage,
        Lifesteal, MeleeLifesteal,
        MaxHp, MaxHpPct, Defense, Resist, Regen, Shield, Dodge, Thorns, HealPower,
        MoveSpeed, RollRecovery, RollCost, RollCharges,
        Luck, Money, Xp, Gather, Cooldown,
        SummonDamage, PortalDamage, BlastRadius,
        Count
    }

    public sealed class StatInfo
    {
        public Stat stat;
        public string key, label;
        public bool percent;        // shown as a percentage
        public bool whole;          // shown as a whole number
    }

    public sealed class Stats
    {
        public readonly float[] v = new float[(int)Stat.Count];

        public float this[Stat s]
        {
            get => v[(int)s];
            set => v[(int)s] = value;
        }

        public void Add(Stat s, float amount) { v[(int)s] += amount; }

        /// Add by the name used in data files. Unknown names are ignored
        /// (and reported once by Data when it loads).
        public bool Add(string key, float amount)
        {
            if (!ByKey.TryGetValue(key, out var info)) return false;
            v[(int)info.stat] += amount;
            return true;
        }

        public void AddAll(Dictionary<string, float> src, float scale = 1f)
        {
            if (src == null) return;
            foreach (var kv in src) Add(kv.Key, kv.Value * scale);
        }

        // ---- the numbers the game asks for, with their bases applied
        public float GunMult => (1f + this[Stat.GunDamage]) * (1f + this[Stat.Damage]);
        public float MeleeMult => (1f + this[Stat.MeleeDamage]) * (1f + this[Stat.Damage]);
        public float CritChance => Mth.Clamp(0.05f + this[Stat.CritChance], 0f, 0.9f);
        public float CritMult => 1.5f + this[Stat.CritDamage];
        public float ArmorPen => Mth.Clamp(this[Stat.ArmorPen], 0f, 0.9f);
        public float FireRateMult => 1f + this[Stat.FireRate];
        public float ReloadTimeMult => 1f / (1f + Math.Max(-0.5f, this[Stat.ReloadSpeed]));
        public float MagMult => 1f + this[Stat.MagSize];
        public float SpreadMult => Mth.Clamp(1f - this[Stat.Accuracy], 0.25f, 2f);
        public float RangeMult => 1f + this[Stat.Range];
        public int Pierce => Math.Max(0, (int)MathF.Round(this[Stat.Pierce]));
        public float SwingTimeMult => 1f / (1f + Math.Max(-0.5f, this[Stat.MeleeSpeed]));
        public float DamageTakenMult => Mth.Clamp(1f - this[Stat.Resist], 0.3f, 2f);
        public float Dodge => Mth.Clamp(this[Stat.Dodge], 0f, 0.5f);
        public float MoveMult => Mth.Clamp(1f + this[Stat.MoveSpeed], 0.5f, 1.8f);
        public float RollCooldownMult => 1f / (1f + Math.Max(-0.5f, this[Stat.RollRecovery]));
        public float RollCostMult => Mth.Clamp(1f - this[Stat.RollCost], 0.3f, 1f);
        public int RollCharges => 1 + Math.Max(0, (int)MathF.Round(this[Stat.RollCharges]));
        public float CooldownMult => Mth.Clamp(1f - this[Stat.Cooldown], 0.4f, 1f);
        public float HealMult => Math.Max(0.1f, 1f + this[Stat.HealPower]);
        public float MoneyMult => 1f + this[Stat.Money];
        public float XpMult => 1f + this[Stat.Xp];

        // ------------------------------------------------------------ names

        public static readonly List<StatInfo> All = new List<StatInfo>();
        public static readonly Dictionary<string, StatInfo> ByKey = new Dictionary<string, StatInfo>();

        static void Def(Stat s, string key, string label, bool percent = true, bool whole = false)
        {
            var i = new StatInfo { stat = s, key = key, label = label, percent = percent, whole = whole };
            All.Add(i);
            ByKey[key] = i;
        }

        static Stats()
        {
            Def(Stat.GunDamage, "gun_damage", "gun damage");
            Def(Stat.MeleeDamage, "melee_damage", "melee damage");
            Def(Stat.Damage, "damage", "all damage");
            Def(Stat.BossDamage, "boss_damage", "damage to bosses");
            Def(Stat.EliteDamage, "elite_damage", "damage to elites");
            Def(Stat.CritChance, "crit_chance", "critical chance");
            Def(Stat.CritDamage, "crit_damage", "critical damage");
            Def(Stat.Deadeye, "deadeye", "critical chance on long shots");
            Def(Stat.DeadeyeDamage, "deadeye_damage", "damage on long shots");
            Def(Stat.ArmorPen, "armor_pen", "armor penetration");
            Def(Stat.Execute, "execute", "damage to badly hurt enemies");
            Def(Stat.FireRate, "fire_rate", "fire rate");
            Def(Stat.ReloadSpeed, "reload_speed", "reload speed");
            Def(Stat.MagSize, "mag_size", "magazine size");
            Def(Stat.Accuracy, "accuracy", "accuracy");
            Def(Stat.Range, "range", "range");
            Def(Stat.Pierce, "pierce", "enemies pierced", false, true);
            Def(Stat.Explosive, "explosive", "explosive round chance");
            Def(Stat.Echo, "echo", "chance to fire twice");
            Def(Stat.Bleed, "bleed", "bleed on melee hits");
            Def(Stat.Burn, "burn", "chance to burn");
            Def(Stat.Shock, "shock", "chance to shock");
            Def(Stat.Poison, "poison", "chance to poison");
            Def(Stat.StatusDamage, "status_damage", "bleed, burn and poison damage");
            Def(Stat.MeleeSpeed, "melee_speed", "swing speed");
            Def(Stat.Stagger, "stagger", "stagger");
            Def(Stat.ComboDamage, "combo_damage", "damage per combo hit");
            Def(Stat.HeavyDamage, "heavy_damage", "heavy attack damage");
            Def(Stat.Lifesteal, "lifesteal", "life from gun damage");
            Def(Stat.MeleeLifesteal, "melee_lifesteal", "life from melee damage");
            Def(Stat.MaxHp, "max_hp", "health", false, true);
            Def(Stat.MaxHpPct, "max_hp_pct", "health");
            Def(Stat.Defense, "defense", "armor", false, true);
            Def(Stat.Resist, "resist", "damage resisted");
            Def(Stat.Regen, "regen", "health per second", false);
            Def(Stat.Shield, "shield", "barrier", false, true);
            Def(Stat.Dodge, "dodge", "chance to avoid a hit");
            Def(Stat.Thorns, "thorns", "damage returned", false, true);
            Def(Stat.HealPower, "heal_power", "healing received");
            Def(Stat.MoveSpeed, "move_speed", "movement speed");
            Def(Stat.RollRecovery, "roll_recovery", "roll recovery");
            Def(Stat.RollCost, "roll_cost", "less stamina per roll");
            Def(Stat.RollCharges, "roll_charges", "extra rolls", false, true);
            Def(Stat.Luck, "luck", "luck");
            Def(Stat.Money, "money", "tallies found");
            Def(Stat.Xp, "xp", "experience");
            Def(Stat.Gather, "gather", "gathering");
            Def(Stat.Cooldown, "cooldown", "ability recovery");
            Def(Stat.SummonDamage, "summon_damage", "companion damage");
            Def(Stat.PortalDamage, "portal_damage", "gate ability damage");
            Def(Stat.BlastRadius, "blast_radius", "blast size");
        }

        /// "+12% gun damage", "+3 armor", "+0.6 health per second".
        public static string Describe(string key, float amount)
        {
            if (!ByKey.TryGetValue(key, out var i)) return key;
            string sign = amount >= 0 ? "+" : "-";
            float a = Math.Abs(amount);
            string num = i.percent ? MathF.Round(a * 100f).ToString("0") + "%" : i.whole ? MathF.Round(a).ToString("0") : a.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return sign + num + " " + i.label;
        }
    }
}
