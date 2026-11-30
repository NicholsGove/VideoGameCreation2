// PERMANENT state of one player: who they are, what they own, what they
// have learned. Saved, and never reset by a run ending. (The expedition in
// progress is RunState; the settlement is WorldState.)
//
// Numbers that come from more than one place (damage, health, luck) are
// added up in Stats: see Recalc below.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class PlayerState
    {
        public const int MaxAnchors = 3;
        public const int MaxLevel = 100;
        public const int MaxTier = 3;               // 0 plain, 1 "+", 2 "++", 3 MAX
        public const int BagLimit = 60;
        public static readonly string[] ArmorSlots = { "helmet", "chest", "gloves", "pants", "boots", "accessory" };
        public static readonly string[] SlotNames = { "Head", "Chest", "Hands", "Legs", "Feet", "Charm" };

        public Game g;
        public string name = "Farmhand";
        public Look appearance = new Look();
        public int level = 1, xp, skillPoints, tallies = 60;
        public float hp = 100f;
        public Dictionary<string, int> inv = new Dictionary<string, int>();
        public int anchors = 3, toolTier = 1;
        public List<string> outfits = new List<string>();
        public int active;
        public string seedSel = "seed_potato";

        // ---- equipment: every piece is an instance with its own rank
        public List<GunInst> weapons = new List<GunInst>();
        public int[] equipped = { 0, -1 };
        public List<GearInst> melees = new List<GearInst>();
        public int meleeSel;
        /// Armor and charms being worn, by slot. A slot with nothing has no entry.
        public Dictionary<string, GearInst> worn = new Dictionary<string, GearInst>();
        /// Armor and charms carried but not worn.
        public List<GearInst> bag = new List<GearInst>();
        /// What the character sprite shows in each slot (kept in step with `worn`).
        public Dictionary<string, string> armor = new Dictionary<string, string>();
        int nextUid = 1;

        // ---- the climb (permanent record; the run itself is RunState)
        public int tier;                    // prestige: 0 plain, 1 "+", 2 "++", 3 MAX
        public int highestFloor;            // deepest floor whose keeper has been beaten
        public Dictionary<string, int> bossKills = new Dictionary<string, int>();
        public int miniKills;               // mini-bosses beaten, ever
        public int endlessBest;             // the deepest floor of the Endless Challenge cleared (0: none)
        public readonly List<BuildPreset> builds = new List<BuildPreset>();      // saved builds (a slot may be null)
        public readonly Dictionary<string, int> kills = new Dictionary<string, int>();   // the Bestiary: enemy id -> how many beaten
        public readonly HashSet<string> researched = new HashSet<string>();             // enemies researched at the desk
        public int raidsHeld;                                                           // farm defences won
        public readonly HashSet<string> trophiesSeen = new HashSet<string>();           // achievements already announced
        public bool trophiesLegacy;                                                     // loaded from a save older than achievements
        public PowerState powers = new PowerState();     // class awakening, elements, mastery, companions
        /// Elemental weaknesses and resistances found by hitting things: "enemy:element"
        /// (for a keeper, "boss_id@phase:element"). The Bestiary shows only these.
        public readonly HashSet<string> affinities = new HashSet<string>();

        // ---- what has been learned
        public Dictionary<string, int> abilities = new Dictionary<string, int>();   // id -> level
        public string[] abilitySlots = { "", "", "" };     // the active abilities on the three ability keys
        public int choices;                 // ability choices earned and not yet made
        public int picks;                   // ability choices made so far (also seeds the next offer)
        public int rerolls;                 // tokens to redraw an offer
        public int offerSeed;               // fixed per save so reloading does not change an offer
        public int offerRedraws;            // how many times the current offer has been redrawn
        public int masteryXp, masteryEarned;    // MAX only
        public Dictionary<string, int> mastery = new Dictionary<string, int>();     // track -> ranks bought

        public PlayerState()
        {
            foreach (var s in ArmorSlots) armor[s] = "";
        }

        // ------------------------------------------------------------ inventory

        bool IsArmor(string id) => g != null && g.Data.Item(id).type == "armor";

        /// "tallies" is money (the `tallies` field), never a stack in the pack:
        /// every cost, price and reward that names it moves that field.
        public const string Money = "tallies";

        public int Count(string id)
        {
            if (id == Money) return tallies;
            if (inv.TryGetValue(id, out var n)) return n;
            if (IsArmor(id))
            {
                int c = 0;
                foreach (var b in bag)
                    if (b.id == id) c++;
                return c;
            }
            return 0;
        }

        /// Add items to the pack. Armor is never a stack: each piece
        /// becomes its own instance (plain rank unless something better is
        /// asked for through AddGear).
        public void AddItem(string id, int n = 1)
        {
            if (n <= 0) return;
            if (id == Money)
            {
                tallies += n;
                g.Changed();
                return;
            }
            if (IsArmor(id))
            {
                for (int i = 0; i < n; i++) AddGear(NewGear(id, Rank.E));
                return;
            }
            inv[id] = Count(id) + n;
            g.Changed();
        }

        public bool RemoveItem(string id, int n = 1)
        {
            if (Count(id) < n) return false;
            if (id == Money)
            {
                tallies -= n;
                g.Changed();
                return true;
            }
            if (IsArmor(id))
            {
                // the least valuable ones go first
                for (int k = 0; k < n; k++)
                {
                    int worst = -1;
                    for (int i = 0; i < bag.Count; i++)
                        if (bag[i].id == id && (worst < 0 || bag[i].rank < bag[worst].rank)) worst = i;
                    if (worst >= 0) bag.RemoveAt(worst);
                }
                g.Changed();
                return true;
            }
            int left = Count(id) - n;
            if (left <= 0) inv.Remove(id);
            else inv[id] = left;
            g.Changed();
            return true;
        }

        /// Inventory plus settlement storage. Crafting and building draw from both.
        public int Total(string id) => Count(id) + g.W.Stored(id);

        public bool HasAll(Dictionary<string, int> cost)
        {
            foreach (var kv in cost)
                if (Total(kv.Key) < kv.Value) return false;
            return true;
        }

        public bool Pay(Dictionary<string, int> cost)
        {
            if (!HasAll(cost)) return false;
            foreach (var kv in cost)
            {
                int need = kv.Value;
                int fromInv = Math.Min(need, Count(kv.Key));
                if (fromInv > 0) RemoveItem(kv.Key, fromInv);
                need -= fromInv;
                if (need > 0)
                {
                    int left = g.W.Stored(kv.Key) - need;
                    if (left <= 0) g.W.storage.Remove(kv.Key);
                    else g.W.storage[kv.Key] = left;
                }
            }
            g.Changed();
            return true;
        }

        /// Everything picked up in the world comes through here. Beyond the
        /// gate, materials ride in the run's satchel until they are banked.
        public void Pickup(string id, int n)
        {
            if (id == "tallies")
            {
                tallies += Mth.RoundToInt(n * St.MoneyMult);
                g.Changed();
                return;
            }
            string type = g.Data.Item(id).type;
            if (g.Run != null && (type == "material" || type == "produce" || type == "seed"))
            {
                g.Run.Stow(id, n);
                g.Changed();
            }
            else AddItem(id, n);
        }

        // ------------------------------------------------------------ gear

        public GearInst NewGear(string id, Rank rank) => Gear.Make(g.Data, id, rank, g.Rnd, nextUid++);

        /// Take ownership of a piece of gear. Guns and melee weapons go to
        /// their lists (a gun takes a free hand slot if there is one); armor
        /// goes into the bag. Returns false when the bag is full.
        public bool AddGear(GearInst inst)
        {
            if (inst.uid <= 0) inst.uid = nextUid++;
            switch (Gear.Kind(g.Data, inst.id))
            {
                case "gun":
                {
                    var gun = inst as GunInst ?? new GunInst { id = inst.id, uid = inst.uid, rank = inst.rank, level = inst.level, affixes = inst.affixes, trait = inst.trait };
                    if (gun.mag <= 0) gun.mag = g.Data.weapons[gun.id].magazine;
                    weapons.Add(gun);
                    int idx = weapons.Count - 1;
                    // into a free hand slot, unless it is already in one (the first gun is slot 1 from the start)
                    if (equipped[0] != idx && equipped[1] != idx)
                        for (int s = 0; s < 2; s++)
                            if (equipped[s] < 0) { equipped[s] = idx; break; }
                    break;
                }
                case "melee":
                    melees.Add(inst);
                    break;
                case "armor":
                    if (bag.Count >= BagLimit) return false;
                    bag.Add(inst);
                    break;
                default:
                    return false;
            }
            g.Changed();
            return true;
        }

        public bool BagFull => bag.Count >= BagLimit;

        public GearInst Worn(string slot) => worn.TryGetValue(slot, out var w) ? w : null;

        void SyncArmor()
        {
            foreach (var s in ArmorSlots)
            {
                var w = Worn(s);
                armor[s] = w == null ? "" : g.Data.Item(w.id).visual;
            }
        }

        /// Put on a piece from the bag. Whatever was in that slot goes back
        /// into the bag.
        public void EquipGear(GearInst inst)
        {
            var def = g.Data.Item(inst.id);
            if (def.type != "armor" || Array.IndexOf(ArmorSlots, def.slot) < 0) return;
            bag.Remove(inst);
            var old = Worn(def.slot);
            worn[def.slot] = inst;
            if (old != null) bag.Add(old);
            SyncArmor();
            g.Changed();
            hp = Math.Min(hp, MaxHp());
            g.Sfx("build");
            g.RequestSave();
        }

        /// Older call sites name the item rather than the instance: wear
        /// the best one of that kind in the bag.
        public void EquipArmor(string id)
        {
            GearInst best = null;
            foreach (var b in bag)
                if (b.id == id && (best == null || b.rank > best.rank)) best = b;
            if (best != null) EquipGear(best);
        }

        public void UnequipArmor(string slot)
        {
            var old = Worn(slot);
            if (old == null) return;
            worn.Remove(slot);
            bag.Add(old);
            SyncArmor();
            g.Changed();
            hp = Math.Min(hp, MaxHp());
            g.RequestSave();
        }

        public int SetCount(string setId)
        {
            int c = 0;
            foreach (var w in worn.Values)
                if (g.Data.Item(w.id).set == setId) c++;
            return c;
        }

        /// Sell or scrap a carried piece. Returns the tallies it fetched.
        public int SellGear(GearInst inst)
        {
            int v = Gear.Value(g.Data, inst);
            if (bag.Remove(inst))
            {
                tallies += v;
                g.Changed();
                return v;
            }
            int wi = weapons.IndexOf(inst as GunInst);
            if (wi >= 0 && weapons.Count > 1)
            {
                RemoveGun(wi);
                tallies += v;
                g.Changed();
                return v;
            }
            int mi = melees.IndexOf(inst);
            if (mi >= 0 && melees.Count > 1)
            {
                melees.RemoveAt(mi);
                if (meleeSel >= mi && meleeSel > 0) meleeSel--;
                tallies += v;
                g.Changed();
                return v;
            }
            return 0;
        }

        void RemoveGun(int index)
        {
            weapons.RemoveAt(index);
            for (int s = 0; s < 2; s++)
            {
                if (equipped[s] == index) equipped[s] = -1;
                else if (equipped[s] > index) equipped[s]--;
            }
            if (equipped[0] < 0)
            {
                equipped[0] = equipped[1] >= 0 ? equipped[1] : 0;
                if (equipped[1] == equipped[0]) equipped[1] = -1;
            }
            active = 0;
        }

        // ------------------------------------------------------------ melee

        public GearInst Melee => melees.Count == 0 ? null : melees[Mth.Clamp(meleeSel, 0, melees.Count - 1)];

        /// The id of the melee weapon in hand. Setting it takes one of that
        /// kind in hand, adding a plain one if none is owned.
        public string melee
        {
            get => Melee != null ? Melee.id : "melee_hatchet";
            set
            {
                int best = -1;
                for (int i = 0; i < melees.Count; i++)
                    if (melees[i].id == value && (best < 0 || melees[i].rank > melees[best].rank)) best = i;
                if (best < 0)
                {
                    melees.Add(new GearInst { id = value, uid = nextUid++ });
                    best = melees.Count - 1;
                }
                meleeSel = best;
                if (g != null) g.Changed();
            }
        }

        public bool OwnsMelee(string id)
        {
            foreach (var m in melees)
                if (m.id == id) return true;
            return false;
        }

        public float MeleeDamage(GearInst inst) => g.Data.weapons[inst.id].damage * Ranks.Power[(int)inst.rank] * (1f + 0.15f * inst.level);

        // ------------------------------------------------------------ guns

        public GunInst Gun(int slot)
        {
            int i = equipped[slot];
            if (i < 0 || i >= weapons.Count) return null;
            return weapons[i];
        }

        public int MagCap(GunInst inst)
        {
            float cap = g.Data.weapons[inst.id].magazine;
            if (inst.magazine) cap *= 1.5f;
            cap *= St.MagMult;
            return Math.Max(1, (int)Math.Ceiling(cap - 0.001f));
        }

        /// The gun's own damage per shot: its definition, its rank and its
        /// upgrades. What the player adds on top is applied when it hits.
        public float GunDamage(GunInst inst) => g.Data.weapons[inst.id].damage * Ranks.Power[(int)inst.rank] * (1f + 0.2f * inst.level);

        public float GunRange(GunInst inst)
        {
            float r = g.Data.weapons[inst.id].range;
            if (inst.barrel) r *= 1.25f;
            return r * St.RangeMult;
        }

        public float GunSpread(GunInst inst)
        {
            float s = g.Data.weapons[inst.id].spread;
            if (inst.barrel) s *= 0.65f;
            return s * St.SpreadMult;
        }

        public void AddWeapon(string id, Rank rank = Rank.E) { AddGear(NewGear(id, rank)); }

        public bool OwnsWeapon(string id)
        {
            foreach (var w in weapons)
                if (w.id == id) return true;
            return false;
        }

        public void EquipGun(int weaponIndex, int slot)
        {
            int other = 1 - slot;
            if (equipped[other] == weaponIndex) equipped[other] = equipped[slot];
            equipped[slot] = weaponIndex;
            g.Changed();
            g.RequestSave();
        }

        // ------------------------------------------------------------ stats

        Stats stats;
        int statsVersion = -1;

        /// The player's numbers, added up from everything that gives any.
        /// Recomputed only when something has changed.
        public Stats St
        {
            get
            {
                if (stats == null || g == null || statsVersion != g.Version)
                {
                    stats = Recalc();
                    statsVersion = g != null ? g.Version : -1;
                }
                return stats;
            }
        }

        Stats Recalc()
        {
            var s = new Stats();
            if (g == null) return s;
            var data = g.Data;
            // level and prestige
            s.Add(Stat.MaxHp, 3f * (level - 1) + 40f * tier);
            s.Add(Stat.Damage, 0.004f * (level - 1) + 0.10f * tier);
            s.Add(Stat.Luck, 0.10f * tier);
            // the awakened class in use brings its own passive
            var pc = powers.awakened && g.Powers != null ? g.Powers.View(powers.ActiveClass) : null;
            if (pc != null)
            {
                foreach (var kv in pc.stats) s.Add(kv.Key, kv.Value);
                int ml = powers.Mastery(powers.ActiveClass) - 1;
                foreach (var kv in pc.masteryStats) s.Add(kv.Key, kv.Value * ml);
            }
            // corruption, and an inherited trait
            var cor = g.Powers != null ? g.Powers.Corruption : null;
            if (cor != null) foreach (var kv in cor.stats) s.Add(kv.Key, kv.Value);
            var inh = g.Powers != null ? g.Powers.Inherited : null;
            if (inh != null) foreach (var kv in inh.stats) s.Add(kv.Key, kv.Value);
            // the boons of this climb (only while it lasts)
            if (g.Run != null)
                foreach (var kv in g.Run.boons)
                    if (data.boons.boons.TryGetValue(kv.Key, out var bd))
                        foreach (var st in bd.stats) s.Add(st.Key, st.Value * kv.Value);
            // an awakened form while it lasts
            var fs = g.Powers != null ? g.Powers.FormStats : null;
            if (fs != null) foreach (var kv in fs) s.Add(kv.Key, kv.Value);
            // and the relic in that class's slot
            if (powers.awakened && data.powers.relics.TryGetValue(powers.RelicOn(powers.ActiveClass), out var rel))
                foreach (var kv in rel.stats) s.Add(kv.Key, kv.Value);
            // mastery
            foreach (var kv in mastery)
            {
                var t = Mastery.Track(kv.Key);
                if (t != null && t.stat != "") s.Add(t.stat, t.per * kv.Value);
            }
            // armor: each piece, scaled by its rank and upgrades, then its own extras
            var setCount = new Dictionary<string, int>();
            foreach (var w in worn.Values)
            {
                var def = data.Item(w.id);
                s.AddAll(def.stats, Ranks.Power[(int)w.rank] * (1f + 0.08f * w.level));
                AddExtras(s, w);
                if (!string.IsNullOrEmpty(def.set)) setCount[def.set] = (setCount.TryGetValue(def.set, out var c) ? c : 0) + 1;
            }
            foreach (var kv in setCount)
                if (data.sets.TryGetValue(kv.Key, out var sd))
                    foreach (var b in sd.bonuses)
                        if (kv.Value >= b.pieces) s.AddAll(b.stats);
            // the gun in hand and the melee weapon
            var gun = active >= 0 && active < 2 ? Gun(active) : null;
            if (gun != null) AddExtras(s, gun);
            if (Melee != null) AddExtras(s, Melee);
            // abilities and the synergies between them
            foreach (var kv in abilities)
                if (data.abilities.TryGetValue(kv.Key, out var ad)) s.AddAll(ad.stats, kv.Value);
            foreach (var sy in data.synergies.Values)
            {
                int n = TagCount(sy.tag);
                if (n >= sy.need1) s.AddAll(sy.stats1);
                if (n >= sy.need2) s.AddAll(sy.stats2);
            }
            return s;
        }

        void AddExtras(Stats s, GearInst inst)
        {
            foreach (var a in inst.affixes) s.Add(a.stat, a.value);
            var t = Gear.Trait(inst.trait);
            if (t != null) s.AddAll(t.stats);
            var c = Gear.Curse(inst.curse);
            if (c != null) s.AddAll(c.stats);
            var e = Enchants.Def(g, inst.enchant);
            if (e != null) s.AddAll(e.stats);
        }

        JArr BuildsJson()
        {
            var a = new JArr();
            foreach (var b in builds) a.Add(b == null ? new JObj { { "empty", true } } : b.ToJson());
            return a;
        }

        /// The weapon in hand for a hit: the melee weapon, or the gun in use.
        public GearInst InHand(bool melee) => melee ? Melee : active >= 0 && active < 2 ? Gun(active) : null;

        /// The forge's reforging: at the farm, with a forge built, for its price.
        public bool Reforge(GearInst inst, out string why)
        {
            why = "";
            if (inst == null || inst.affixes.Count == 0 && Ranks.Affixes[(int)inst.rank] == 0) { why = "There is nothing on it to reforge."; return false; }
            // at home with a forge, or at a counter that reforges (the Archmage's Tower) for its fee on top
            var counter = g.AtFarm ? null : Services.Def(g, g.Counter);
            int fee = counter != null ? counter.reforge : 0;
            if (!g.AtFarm && fee <= 0) { why = "Reforging is done at the forge at home, or at the Archmage's Tower in the capital."; return false; }
            if (g.AtFarm && !g.W.buildings.Exists(b => b.type == "forge")) { why = "Build a forge first."; return false; }
            var cost = new Dictionary<string, int>(Gear.ReforgeCost(inst));
            if (fee > 0) cost["tallies"] = (cost.TryGetValue("tallies", out var tc) ? tc : 0) + fee;
            if (!HasAll(cost)) { why = "Reforging costs " + g.CostText(cost) + "."; return false; }
            Pay(cost);
            Gear.Reforge(g.Data, inst, g.Rnd);
            g.Toast(g.Data.NameOf(inst.id) + " is reforged.");
            g.Sfx("break", 1.4f, -4f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        /// Cleanse a curse, at the farm, for its price. The item stays; the curse and its power go.
        public bool Cleanse(GearInst inst, out string why)
        {
            why = "";
            if (inst == null || inst.curse == "") { why = "It is not cursed."; return false; }
            bool clinic = !g.AtFarm && g.Counter == "clinic";
            if (!g.AtFarm && !clinic) { why = "Curses are cleansed at the farm, or at the clinic in Farrowgate."; return false; }
            int fee = clinic ? Services.Def(g, "clinic")?.fee ?? 0 : 0;
            var cost = Gear.CleanseCost(inst);
            if (!HasAll(cost)) { why = "Cleansing it costs " + g.Powers.CostText(cost) + "."; return false; }
            if (tallies < fee) { why = "The clinic charges " + fee + " tallies on top of the usual price."; return false; }
            Pay(cost);
            tallies -= fee;
            inst.curse = "";
            g.Toast("The curse is lifted.");
            g.Changed();
            g.RequestSave();
            return true;
        }

        public float MaxHp() => MathF.Round((100f + St[Stat.MaxHp]) * (1f + St[Stat.MaxHpPct]));
        public int Defense() => Math.Max(0, Mth.RoundToInt(St[Stat.Defense]));
        public float SpeedBonus() => St.MoveMult - 1f;
        public float GatherPower() => toolTier * (1f + St[Stat.Gather]);
        /// Luck from the player alone (the floor adds its own).
        public float Luck => St[Stat.Luck];

        // ------------------------------------------------------------ abilities (the data; Abilities.cs has the behaviour)

        public int AbilityLevel(string id) => abilities.TryGetValue(id, out var l) ? l : 0;
        public bool Has(string id) => abilities.ContainsKey(id);

        /// How many learned abilities carry a tag.
        public int TagCount(string tag)
        {
            int n = 0;
            foreach (var kv in abilities)
                if (g.Data.abilities.TryGetValue(kv.Key, out var ad) && ad.tags.Contains(tag)) n++;
            return n;
        }

        /// 0 none, 1 the first step of a tag's synergy, 2 the second.
        public int SynergyTier(string tag)
        {
            if (!g.Data.synergies.TryGetValue(tag, out var sy)) return 0;
            int n = TagCount(tag);
            return n >= sy.need2 ? 2 : n >= sy.need1 ? 1 : 0;
        }

        // ------------------------------------------------------------ levels

        public bool IsMax => tier >= MaxTier;

        /// "Level 87", "Level 42+", "Level 76++" or "MAX".
        public string LevelText()
        {
            if (IsMax) return "MAX";
            return "Level " + level + (tier == 1 ? "+" : tier == 2 ? "++" : "");
        }

        /// The short form for the HUD: "Lv 87", "Lv 42+", "MAX".
        public string LevelShort()
        {
            if (IsMax) return "MAX";
            return "Lv " + level + (tier == 1 ? "+" : tier == 2 ? "++" : "");
        }

        /// Experience needed to finish the current level (or, at MAX, to
        /// earn the next mastery point).
        public int XpNeeded()
        {
            if (IsMax) return Mastery.XpForPoint(masteryEarned);
            return Levels.XpFor(level, tier);
        }

        public float XpFraction => Mth.Clamp((float)(IsMax ? masteryXp : xp) / Math.Max(1, XpNeeded()), 0f, 1f);

        public void AddXp(int n)
        {
            if (n <= 0) return;
            Levels.Give(this, Mth.RoundToInt(n * St.XpMult));
        }

        public void Heal(float amount)
        {
            hp = Math.Min(MaxHp(), hp + amount * St.HealMult * (g.Run != null && g.Map is Floor fl ? fl.Diff.healing : 1f));
            g.Changed();
        }

        public bool UseItem(string id)
        {
            var def = g.Data.Item(id);
            if (!def.HasHeal || Count(id) <= 0) return false;
            if (hp >= MaxHp())
            {
                g.Toast("Health is already full.");
                return false;
            }
            RemoveItem(id, 1);
            Heal(def.heal);
            if (g.Run != null) g.Run.healed = true;         // (the Oath of Light is kept only without this)
            g.Sfx("pickup", 0.8f);
            return true;
        }

        /// Best healing item carried, medkits only when badly hurt.
        public bool QuickHeal()
        {
            float missing = MaxHp() - hp;
            if (missing <= 0.5f)
            {
                g.Toast("Health is already full.");
                return false;
            }
            var order = missing > 45f ? new[] { "medkit", "bandage", "potato" } : new[] { "bandage", "medkit", "potato" };
            foreach (var id in order)
                if (Count(id) > 0) return UseItem(id);
            g.Toast("Nothing to heal with. Craft bandages from stitchleaf.");
            return false;
        }

        // ------------------------------------------------------------ json

        static JObj GunJson(GunInst inst)
        {
            var o = inst.ToJson();
            var mods = new JObj();
            if (inst.barrel) mods["barrel"] = true;
            if (inst.magazine) mods["magazine"] = true;
            o["mods"] = mods;
            o["mag"] = inst.mag;
            return o;
        }

        public JObj ToJson()
        {
            var w = new JArr();
            foreach (var inst in weapons) w.Add(GunJson(inst));
            var ml = new JArr();
            foreach (var inst in melees) ml.Add(inst.ToJson());
            var wr = new JObj();
            foreach (var kv in worn) wr[kv.Key] = kv.Value.ToJson();
            var bg = new JArr();
            foreach (var inst in bag) bg.Add(inst.ToJson());
            return new JObj
            {
                { "name", name }, { "appearance", appearance.ToJson() },
                { "level", level }, { "xp", xp }, { "skill_points", skillPoints },
                { "hp", (double)hp }, { "tallies", tallies },
                { "inv", Save.Counts(inv) }, { "weapons", w },
                { "equipped", new JArr { equipped[0], equipped[1] } },
                { "melees", ml }, { "melee_sel", meleeSel }, { "worn", wr }, { "bag", bg }, { "next_uid", nextUid },
                { "anchors", anchors }, { "tool_tier", toolTier }, { "outfits", Save.Strings(outfits) },
                { "active", active }, { "seed_sel", seedSel },
                { "tier", tier }, { "highest_floor", highestFloor }, { "boss_kills", Save.Counts(bossKills) },
                { "abilities", Save.Counts(abilities) }, { "ability_slots", Save.Strings(abilitySlots) },
                { "choices", choices }, { "picks", picks }, { "rerolls", rerolls }, { "offer_seed", offerSeed }, { "offer_redraws", offerRedraws },
                { "mastery_xp", masteryXp }, { "mastery_earned", masteryEarned }, { "mastery", Save.Counts(mastery) },
                { "mini_kills", miniKills }, { "endless_best", endlessBest }, { "builds", BuildsJson() },
                { "kills", Save.Counts(kills) }, { "researched", Save.Strings(new List<string>(researched)) }, { "raids_held", raidsHeld }, { "trophies_seen", Save.Strings(new List<string>(trophiesSeen)) }, { "powers", powers.ToJson() }, { "affinities", Save.Strings(new List<string>(affinities)) },
            };
        }

        /// Reads every version of the save. Things that were plain ids in
        /// older saves (melee weapons, worn armor) become instances of plain
        /// rank; armor that sat in the pack as a stack is turned into pieces
        /// by AfterLoad once the data is at hand.
        public static PlayerState FromJson(JObj o)
        {
            var p = new PlayerState();
            p.name = o.Str("name", "Farmhand");
            p.appearance = Look.FromJson(o.Obj("appearance"));
            p.tier = Mth.Clamp(o.Int("tier"), 0, MaxTier);
            p.level = Mth.Clamp(o.Int("level", 1), 1, MaxLevel);
            p.xp = Math.Max(0, o.Int("xp"));
            p.skillPoints = o.Int("skill_points");
            p.hp = o.Float("hp", 100);
            p.tallies = Math.Max(0, o.Int("tallies"));
            p.inv = Data.Counts(o.Obj("inv"));
            // money is never a stack: a save that holds one has it folded back in
            if (p.inv.TryGetValue(Money, out var stray)) { p.tallies += Math.Max(0, stray); p.inv.Remove(Money); }
            p.nextUid = Math.Max(1, o.Int("next_uid", 1));
            var w = o.Arr("weapons");
            if (w != null)
                foreach (var e in w)
                {
                    var wo = (JObj)e;
                    var mods = wo.Obj("mods");
                    var gi = new GunInst();
                    gi.ReadCommon(wo);
                    gi.mag = wo.Int("mag");
                    gi.barrel = mods != null && mods.Bool("barrel");
                    gi.magazine = mods != null && mods.Bool("magazine");
                    p.weapons.Add(gi);
                }
            var eq = o.Arr("equipped");
            if (eq != null && eq.Count == 2) p.equipped = new[] { eq.Int(0), eq.Int(1) };
            var ml = o.Arr("melees");
            if (ml != null)
                foreach (var e in ml)
                {
                    if (e is JObj mo) p.melees.Add(GearInst.FromJson(mo));
                    else p.melees.Add(new GearInst { id = (string)e });            // before ranks: a list of ids
                }
            if (p.melees.Count == 0) p.melees.Add(new GearInst { id = "melee_hatchet" });
            if (o.Has("melee_sel")) p.meleeSel = Mth.Clamp(o.Int("melee_sel"), 0, p.melees.Count - 1);
            else
            {
                string cur = o.Str("melee", "melee_hatchet");
                p.meleeSel = Math.Max(0, p.melees.FindIndex(m => m.id == cur));
            }
            var wr = o.Obj("worn");
            if (wr != null)
            {
                foreach (var kv in wr)
                    if (kv.Value is JObj io && Array.IndexOf(ArmorSlots, kv.Key) >= 0) p.worn[kv.Key] = GearInst.FromJson(io);
            }
            else
            {
                var ar = o.Obj("armor");                                           // before ranks: slot -> id
                if (ar != null)
                    foreach (var slot in ArmorSlots)
                    {
                        string id = ar.Str(slot);
                        if (id != "") p.worn[slot] = new GearInst { id = id };
                    }
            }
            var bg = o.Arr("bag");
            if (bg != null)
                foreach (var e in bg)
                    if (e is JObj bo) p.bag.Add(GearInst.FromJson(bo));
            p.anchors = o.Int("anchors", 3);
            p.toolTier = Math.Max(1, o.Int("tool_tier", 1));
            p.outfits = Save.StringList(o.Arr("outfits"));
            p.active = o.Int("active");
            p.seedSel = o.Str("seed_sel", "seed_potato");
            p.highestFloor = Math.Max(0, o.Int("highest_floor"));
            p.bossKills = Data.Counts(o.Obj("boss_kills"));
            p.miniKills = Math.Max(0, o.Int("mini_kills"));
            p.powers = PowerState.FromJson(o.Obj("powers"));
            p.endlessBest = Math.Max(0, o.Int("endless_best"));
            foreach (var kv in Data.Counts(o.Obj("kills"))) p.kills[kv.Key] = Math.Max(0, kv.Value);
            foreach (var x in Save.StringList(o.Arr("researched"))) p.researched.Add(x);
            p.raidsHeld = Math.Max(0, o.Int("raids_held"));
            foreach (var x in Save.StringList(o.Arr("trophies_seen"))) p.trophiesSeen.Add(x);
            p.trophiesLegacy = !o.Has("trophies_seen");
            var bl = o.Arr("builds");
            if (bl != null)
                foreach (var x in bl)
                {
                    var bo = x as JObj;
                    p.builds.Add(bo == null || bo.Bool("empty") ? null : BuildPreset.FromJson(bo));
                    if (p.builds.Count >= BuildPreset.Slots) break;
                }
            foreach (var a in Save.StringList(o.Arr("affinities"))) p.affinities.Add(a);
            p.abilities = Data.Counts(o.Obj("abilities"));
            var sl = Save.StringList(o.Arr("ability_slots"));
            for (int i = 0; i < p.abilitySlots.Length && i < sl.Count; i++) p.abilitySlots[i] = sl[i] ?? "";
            p.choices = Math.Max(0, o.Int("choices", -1) >= 0 ? o.Int("choices") : p.level / 10);   // a save from before abilities is owed its picks
            p.picks = Math.Max(0, o.Int("picks"));
            p.rerolls = Math.Max(0, o.Int("rerolls"));
            p.offerSeed = o.Int("offer_seed");
            p.offerRedraws = Math.Max(0, o.Int("offer_redraws"));
            p.masteryXp = Math.Max(0, o.Int("mastery_xp"));
            p.masteryEarned = Math.Max(0, o.Int("mastery_earned"));
            p.mastery = Data.Counts(o.Obj("mastery"));
            return p;
        }

        /// Finish loading once the game (and so the data) is attached:
        /// drop anything the data no longer knows, give every piece an id
        /// number, and turn stacked armor from old saves into pieces.
        public void AfterLoad()
        {
            var data = g.Data;
            powers.Sanitize(data.powers);
            weapons.RemoveAll(x => !data.weapons.ContainsKey(x.id) || data.weapons[x.id].IsMelee);
            if (weapons.Count == 0) weapons.Add(new GunInst { id = "pistol_sidearm", mag = 10 });
            melees.RemoveAll(x => !data.weapons.ContainsKey(x.id) || !data.weapons[x.id].IsMelee);
            if (melees.Count == 0) melees.Add(new GearInst { id = "melee_hatchet" });
            meleeSel = Mth.Clamp(meleeSel, 0, melees.Count - 1);
            for (int s = 0; s < 2; s++)
                if (equipped[s] >= weapons.Count) equipped[s] = s == 0 ? 0 : -1;
            if (equipped[0] < 0) equipped[0] = 0;
            foreach (var slot in new List<string>(worn.Keys))
            {
                var def = data.Item(worn[slot].id);
                if (def.type != "armor" || def.slot != slot) worn.Remove(slot);
            }
            bag.RemoveAll(x => data.Item(x.id).type != "armor");
            foreach (var id in new List<string>(inv.Keys))
            {
                if (data.Item(id).type != "armor") continue;
                int n = inv[id];
                inv.Remove(id);
                for (int i = 0; i < n && bag.Count < BagLimit; i++) bag.Add(new GearInst { id = id });
            }
            var seen = new HashSet<int>();
            Action<GearInst> number = x =>
            {
                if (x.uid <= 0 || !seen.Add(x.uid)) x.uid = 0;
            };
            foreach (var x in weapons) number(x);
            foreach (var x in melees) number(x);
            foreach (var x in worn.Values) number(x);
            foreach (var x in bag) number(x);
            foreach (var u in seen) nextUid = Math.Max(nextUid, u + 1);
            Action<GearInst> fill = x =>
            {
                if (x.uid <= 0) x.uid = nextUid++;
            };
            foreach (var x in weapons) fill(x);
            foreach (var x in melees) fill(x);
            foreach (var x in worn.Values) fill(x);
            foreach (var x in bag) fill(x);
            foreach (var id in new List<string>(abilities.Keys))
            {
                if (!data.abilities.TryGetValue(id, out var ad)) abilities.Remove(id);
                else abilities[id] = Mth.Clamp(abilities[id], 1, ad.maxLevel);
            }
            for (int i = 0; i < abilitySlots.Length; i++)
                if (abilitySlots[i] != "" && !(abilities.ContainsKey(abilitySlots[i]) && data.abilities[abilitySlots[i]].Active)) abilitySlots[i] = "";
            if (offerSeed == 0) offerSeed = g.Rnd.Int(int.MaxValue - 1) + 1;
            SyncArmor();
        }
    }
}
