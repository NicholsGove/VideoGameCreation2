// Data registry. Every weapon, enemy, crop, recipe, item and NPC is a
// definition in Resources/fg/data. Add content there; systems read it by id.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class ItemDef
    {
        public string id, name, type, desc, slot, set, crop, rarity;
        public int value, heal, defense, hp;
        public float speed;
        public bool food;                                   // eaten: its price follows the town's larder (Economy)
        public bool HasHeal => heal > 0;
        // armor
        public string visual = "";                          // the character layer it shows as (default: its id)
        public Dictionary<string, float> stats = new Dictionary<string, float>();   // everything it gives, by stat name
        public int floorMin = 1;                            // the first floor it can drop on
        public bool noDrop;                                 // only ever given, never rolled as loot
    }

    /// One step of a set bonus: wear `pieces` of the set to get it.
    public sealed class SetBonus
    {
        public int pieces;
        public string desc = "", effect = "";
        public Dictionary<string, float> stats = new Dictionary<string, float>();
    }

    public sealed class SetDef
    {
        public string id, name, lore, style, boss;
        public List<SetBonus> bonuses = new List<SetBonus>();
        public List<string> pieces = new List<string>();    // filled in from the items that name this set
    }

    /// An ability the player can learn. What it does is partly numbers
    /// (`stats`, added per level) and partly code (keyed by its id in
    /// Progression/Abilities.cs).
    public sealed class AbilityDef
    {
        public string id, name, desc, kind = "passive", icon = "";
        public Rank rank;
        public int maxLevel = 1;
        public float cooldown;
        public List<string> tags = new List<string>();
        public Dictionary<string, float> stats = new Dictionary<string, float>();   // per level
        public float[] a = new float[0], b = new float[0];   // two rows of per-level numbers, used by the text and the code
        public bool Active => kind == "active";
        public float A(int level) => a.Length == 0 ? 0f : a[Mth.Clamp(level - 1, 0, a.Length - 1)];
        public float B(int level) => b.Length == 0 ? 0f : b[Mth.Clamp(level - 1, 0, b.Length - 1)];
    }

    /// A synergy: own enough abilities with one tag and it wakes up.
    public sealed class SynergyDef
    {
        public string tag, name;
        public int need1 = 2, need2 = 4;
        public string desc1 = "", desc2 = "";
        public Dictionary<string, float> stats1 = new Dictionary<string, float>(), stats2 = new Dictionary<string, float>();
    }

    public sealed class WeaponDef
    {
        public string id, name, cls, rarity, ammo, sound, desc, unique;
        public int floorMin = 1;
        public bool noDrop;
        public float damage, fireRate, reloadTime, spread, projectileSpeed, range, brk, knock;
        public float reach, arc, swingTime;
        public float cleanFrom, cleanTo;
        public int magazine, pellets, price;
        public bool auto;
        public bool IsMelee => cls == "melee";
        // named weapons: a name, a story, a passive of their own (unique) and sometimes a Weapon Art
        public bool named;
        public string lore = "", art = "", artName = "", artDesc = "", passive = "";
        public float artCost = 400f;            // damage dealt to charge the art
        public int pierce;                      // enemies a shot passes through
        public bool HasArt => art != "";
    }

    public sealed class LootDef
    {
        public string id;
        public float chance;
        public int min, max;
    }

    public sealed class EnemyDef
    {
        public string id, name, family, behaviour, draw;
        public float hp, speed, damage, attackRange, attackCooldown, aggro, radius;
        public float range, preferred, projectileSpeed, chargeSpeed;
        public float armor;                     // fraction of each hit turned aside (plating); armor penetration cuts it
        public int xp;
        public List<LootDef> loot = new List<LootDef>();
        // the newer behaviours
        public string summon = "";              // what a summoner calls up
        public int burst = 1;                   // shots per volley (gunners, turrets)
        public float shield;                    // fraction of a frontal hit a shield-bearer turns aside
        public bool flying, fixedPos;           // flyers ignore the ground; turrets never move
        public string undead = "";              // "undead" for the husk-kind: some weapons are made for them
        // a mini-boss: an enemy with a name, a lair, a special move and a better hoard
        public bool mini;
        public string title = "", special = "", weapon = "", cosmetic = "";
        public int floorMin = 1;
    }

    public sealed class CropDef
    {
        public string id, name, seed, produce;
        public int days, yieldMin, yieldMax, xp;
    }

    public sealed class RecipeDef
    {
        public string id, name, station, outId;
        public int outN;
        public string rank = "";                // gear made at this rank (forged weapons, crafted armor)
        public string needFlag = "";            // only offered once this has happened (a keeper beaten)
        public Dictionary<string, int> inputs = new Dictionary<string, int>();
    }

    public sealed class BuildableDef
    {
        public string id, name, layer;
        public string flag = "", desc = "";     // a blueprint flag it needs before it can be built (from Dee)
        public bool solid;
        public Dictionary<string, int> cost = new Dictionary<string, int>();
    }

    public sealed class ShopEntry
    {
        public string item, weapon;
        public int n = 1, price;
        public int floor;           // stocked once the keeper of this floor is beaten (0: from the start)
        /// The economy (Game/Economy.cs): how many the keeper holds (0: worked out from the price),
        /// and what it takes before it is offered at all: the keeper's trust, the player's level, a flag.
        public int stock, trust, level;
        public string flag = "";
    }

    /// The cost of one upgrade: tallies, a trust level and materials.
    public sealed class UpgradeCost
    {
        public int tallies, trust;
        public Dictionary<string, int> materials = new Dictionary<string, int>();
    }

    public sealed class ShopDef
    {
        public string title;
        public List<ShopEntry> buy = new List<ShopEntry>();
        public List<UpgradeCost> damage = new List<UpgradeCost>();
        public UpgradeCost barrel, magazine;
        public List<float> trustDiscount = new List<float>();
        public bool gearUpgrades;               // melee weapons and armour, step by step
        public bool sells = true;               // false: the shop buys nothing from you
        public bool sellGear;                   // buys gear from your pack
        public bool wanted;                     // the market: one produce a day is wanted at a premium
        public bool stocked = true;             // false: what it sells never runs out (Dee's bench)
        public List<string> sellTypes = new List<string>(), sellIds = new List<string>();     // what it buys; both empty: everything
        public Dictionary<string, float> sellMult = new Dictionary<string, float>();         // item type -> what it pays over the value

        public bool HasUpgrades => damage.Count > 0 || barrel != null || magazine != null || gearUpgrades;
        public bool HasGunUpgrades => damage.Count > 0 || barrel != null || magazine != null;

        /// Whether this shop buys an item at all.
        public bool Buys(string id, string type)
        {
            if (!sells) return false;
            if (sellTypes.Count == 0 && sellIds.Count == 0) return true;
            return sellTypes.Contains(type) || sellIds.Contains(id);
        }
    }

    public sealed class ScheduleSlot
    {
        public float from, to;
        public string spot, activity;
    }

    public sealed class NpcDef
    {
        public string id, name, role, bossDead;
        /// Which map they live on ("farm" for Dee, "town" for Farrowgate's people), where their home is,
        /// and the trade they keep (a key of data/services.json; "" for none).
        public string where = "farm", home = "", keeps = "";
        /// A flag that must be set before they live here at all (people who move in as the town grows).
        public string needFlag = "";
        /// Gifts they love and like: item ids, or "type:<type>" for a whole kind.
        public readonly List<string> loves = new List<string>(), likes = new List<string>();
        public Look appearance;
        /// Armour worn over the look (slot -> item id), as the player's is shown.
        public Dictionary<string, string> armor = new Dictionary<string, string>();
        public List<ScheduleSlot> schedule = new List<ScheduleSlot>();
        public List<int> trustThresholds = new List<int>();
        public Dictionary<int, List<string>> talk = new Dictionary<int, List<string>>();
        public List<string> rest = new List<string>();
        public string questOffer, questRemind, questDone;
        public Dictionary<string, int> questNeed = new Dictionary<string, int>();
        public int questRewardTallies, questRewardTrust;
        /// Requests that follow the first, one after another, each with its own state.
        public readonly List<NpcStep> chain = new List<NpcStep>();
    }

    public sealed class NpcStep
    {
        public string id, offer, remind, done, needFlag = "", flag = "";
        public int trust, rewardTallies, rewardTrust;
        public Dictionary<string, int> need = new Dictionary<string, int>();
        /// More than one deed: each flag that must be set, with what it is called in the talk.
        public readonly List<KeyValuePair<string, string>> needFlags = new List<KeyValuePair<string, string>>();
        /// What the player asks to be given it ("" for the usual "Anything else I can do?"),
        /// a flag that must be set before it is offered at all, and one set when it is taken on.
        public string ask = "", after = "", offerFlag = "";

        /// Every deed the request asks for has been done.
        public bool DeedsDone(Game g)
        {
            if (needFlag != "" && !g.Flag(needFlag)) return false;
            foreach (var kv in needFlags) if (!g.Flag(kv.Key)) return false;
            return true;
        }
    }

    /// A floor boss: numbers, words and rewards. What it does in a fight is
    /// code (one class per boss); what it is worth and how it is introduced
    /// is data.
    public sealed class BossDef
    {
        public string id, name, title, intro, defeat, weapon, armorSet, cosmetic, material;
        public string color = "", art = "";                // accent colour (hex); sheet name if not the id
        public int floor, xp, tallies;
        public float hp, speed, damage, radius;
        public List<float> phases = new List<float>();     // health fractions at which the next phase begins
        public List<LootDef> loot = new List<LootDef>();
    }

    public sealed class FloorDef
    {
        public int n;
        public string name, biome, boss, blurb;
    }

    public sealed class Data
    {
        public readonly Dictionary<string, ItemDef> items = new Dictionary<string, ItemDef>();
        public readonly Dictionary<string, WeaponDef> weapons = new Dictionary<string, WeaponDef>();
        public readonly Dictionary<string, EnemyDef> enemies = new Dictionary<string, EnemyDef>();
        public readonly Dictionary<string, CropDef> crops = new Dictionary<string, CropDef>();
        public readonly List<RecipeDef> recipes = new List<RecipeDef>();
        public readonly Dictionary<string, BuildableDef> buildables = new Dictionary<string, BuildableDef>();
        public readonly List<string> buildOrder = new List<string>();
        public readonly Dictionary<string, ShopDef> shop = new Dictionary<string, ShopDef>();
        public readonly Dictionary<string, NpcDef> npcs = new Dictionary<string, NpcDef>();
        public readonly Dictionary<string, BossDef> bosses = new Dictionary<string, BossDef>();
        public readonly List<FloorDef> floors = new List<FloorDef>();
        public readonly Dictionary<string, BiomeDef> biomes = new Dictionary<string, BiomeDef>();
        public PowerData powers = new PowerData();
        public Elements elements = new Elements();
        public BoonData boons = new BoonData();
        public Dictionary<string, EnchantDef> enchants = new Dictionary<string, EnchantDef>();
        public ServiceData services = new ServiceData();
        public InteriorData interiors = new InteriorData();
        public FarmRaidDef farmRaid = new FarmRaidDef();
        public MusicDef music = MusicDef.Default();
        public readonly Dictionary<string, SetDef> sets = new Dictionary<string, SetDef>();
        public readonly Dictionary<string, AbilityDef> abilities = new Dictionary<string, AbilityDef>();
        public readonly List<AbilityDef> abilityList = new List<AbilityDef>();
        public readonly Dictionary<string, SynergyDef> synergies = new Dictionary<string, SynergyDef>();
        public readonly List<string> problems = new List<string>();     // mistakes found in the data while loading

        static readonly ItemDef NoItem = new ItemDef { id = "", name = "", type = "", desc = "" };

        public static readonly Dictionary<string, Rgba> RarityColors = new Dictionary<string, Rgba>
        {
            { "common", Rgba.Hex("d8d2c4") }, { "uncommon", Rgba.Hex("7fc66b") }, { "rare", Rgba.Hex("5aa0e6") },
            { "epic", Rgba.Hex("b072e0") }, { "legendary", Rgba.Hex("f0a030") }, { "mythic", Rgba.Hex("ff5a5a") },
        };

        public static Dictionary<string, int> Counts(JObj o)
        {
            var d = new Dictionary<string, int>();
            if (o != null)
                foreach (var kv in o) d[kv.Key] = o.Int(kv.Key);
            return d;
        }

        public Data(IFiles files)
        {
            var it = Json.ParseObj(files.Text("data/items.json"));
            foreach (var kv in it)
            {
                var o = (JObj)kv.Value;
                items[kv.Key] = new ItemDef
                {
                    id = kv.Key, name = o.Str("name", kv.Key), type = o.Str("type"), desc = o.Str("desc"),
                    slot = o.Str("slot"), set = o.Str("set"), crop = o.Str("crop"), rarity = o.Str("rarity", "common"),
                    value = o.Int("value"), heal = o.Int("heal"), defense = o.Int("defense"), hp = o.Int("hp"),
                    speed = o.Float("speed"), visual = o.Str("visual", kv.Key), floorMin = o.Int("floor_min", 1), noDrop = o.Bool("no_drop"),
                    food = o.Bool("food", o.Str("type") == "produce"),
                };
                var idef = items[kv.Key];
                ReadStats(o.Obj("stats"), idef.stats, "item " + kv.Key);
                // the three older fields are stats like any other
                if (idef.defense != 0) idef.stats["defense"] = idef.stats.TryGetValue("defense", out var d0) ? d0 + idef.defense : idef.defense;
                if (idef.hp != 0) idef.stats["max_hp"] = idef.stats.TryGetValue("max_hp", out var h0) ? h0 + idef.hp : idef.hp;
                if (idef.speed != 0) idef.stats["move_speed"] = idef.stats.TryGetValue("move_speed", out var s0) ? s0 + idef.speed : idef.speed;
            }
            var we = Json.ParseObj(files.Text("data/weapons.json"));
            foreach (var kv in we)
            {
                var o = (JObj)kv.Value;
                var w = new WeaponDef
                {
                    id = kv.Key, name = o.Str("name"), cls = o.Str("class", "pistol"), rarity = o.Str("rarity", "common"),
                    ammo = o.Str("ammo"), sound = o.Str("sound", "shot"), desc = o.Str("desc"), unique = o.Str("unique"),
                    damage = o.Float("damage"), fireRate = o.Float("fire_rate", 1), reloadTime = o.Float("reload_time", 1),
                    spread = o.Float("spread"), projectileSpeed = o.Float("projectile_speed"), range = o.Float("range"),
                    brk = o.Float("brk"), knock = o.Float("knock"), reach = o.Float("reach"), arc = o.Float("arc"),
                    swingTime = o.Float("swing_time", 0.28f), magazine = o.Int("magazine"), pellets = o.Int("pellets", 1),
                    price = o.Int("price"), auto = o.Bool("auto"), floorMin = o.Int("floor_min", 1), noDrop = o.Bool("no_drop"),
                    named = o.Bool("named"), lore = o.Str("lore"), art = o.Str("art"), artName = o.Str("art_name"), artDesc = o.Str("art_desc"),
                    passive = o.Str("passive"), artCost = o.Float("art_cost", 400f), pierce = o.Int("pierce"),
                };
                var cw = o.Arr("clean_window");
                if (cw != null && cw.Count == 2) { w.cleanFrom = cw.Float(0); w.cleanTo = cw.Float(1); }
                weapons[kv.Key] = w;
            }
            var en = Json.ParseObj(files.Text("data/enemies.json"));
            foreach (var kv in en)
            {
                var o = (JObj)kv.Value;
                var e = new EnemyDef
                {
                    id = kv.Key, name = o.Str("name"), family = o.Str("family"), behaviour = o.Str("behaviour"), draw = o.Str("draw"),
                    hp = o.Float("hp"), speed = o.Float("speed"), damage = o.Float("damage"), attackRange = o.Float("attack_range"),
                    attackCooldown = o.Float("attack_cooldown", 1), aggro = o.Float("aggro", 190), radius = o.Float("radius", 7),
                    range = o.Float("range"), preferred = o.Float("preferred"), projectileSpeed = o.Float("projectile_speed"),
                    chargeSpeed = o.Float("charge_speed"), xp = o.Int("xp"), armor = Mth.Clamp(o.Float("armor"), 0f, 0.8f),
                    summon = o.Str("summon"), burst = Math.Max(1, o.Int("burst", 1)), shield = Mth.Clamp(o.Float("shield"), 0f, 0.95f),
                    flying = o.Bool("flying"), fixedPos = o.Bool("fixed"), undead = o.Str("undead", o.Str("family") == "husk" ? "undead" : ""),
                    mini = o.Bool("mini"), title = o.Str("title"), special = o.Str("special"), weapon = o.Str("weapon"), cosmetic = o.Str("cosmetic"),
                    floorMin = o.Int("floor_min", 1),
                };
                ReadLoot(o.Arr("loot"), e.loot);
                enemies[kv.Key] = e;
            }
            var cr = Json.ParseObj(files.Text("data/crops.json"));
            foreach (var kv in cr)
            {
                var o = (JObj)kv.Value;
                var y = o.Arr("yield");
                crops[kv.Key] = new CropDef
                {
                    id = kv.Key, name = o.Str("name"), seed = o.Str("seed"), produce = o.Str("produce"), days = o.Int("days", 3),
                    yieldMin = y != null ? y.Int(0) : 1, yieldMax = y != null ? y.Int(1) : 1, xp = o.Int("xp"),
                };
            }
            var re = Json.ParseObj(files.Text("data/recipes.json")).Arr("recipes");
            if (re != null)
                foreach (var r in re)
                {
                    var o = (JObj)r;
                    var outp = o.Obj("output");
                    recipes.Add(new RecipeDef
                    {
                        id = o.Str("id"), name = o.Str("name"), station = o.Str("station"),
                        outId = outp.Str("id"), outN = outp.Int("n", 1), inputs = Counts(o.Obj("inputs")),
                        rank = outp.Str("rank"), needFlag = o.Str("need_flag"),
                    });
                }
            var bu = Json.ParseObj(files.Text("data/buildables.json"));
            var order = bu.Arr("order");
            if (order != null)
                foreach (var s in order) buildOrder.Add((string)s);
            foreach (var kv in bu)
            {
                if (kv.Key == "order") continue;
                var o = (JObj)kv.Value;
                buildables[kv.Key] = new BuildableDef
                {
                    id = kv.Key, name = o.Str("name"), layer = o.Str("layer", "object"), solid = o.Bool("solid"), cost = Counts(o.Obj("cost")),
                    flag = o.Str("flag"), desc = o.Str("desc"),
                };
            }
            var sh = Json.ParseObj(files.Text("data/shop.json"));
            foreach (var kv in sh)
            {
                var o = (JObj)kv.Value;
                var s = new ShopDef { title = o.Str("title") };
                foreach (var b in o.ArrOrNew("buy"))
                {
                    var bo = (JObj)b;
                    s.buy.Add(new ShopEntry
                    {
                        item = bo.Str("item"), weapon = bo.Str("weapon"), n = bo.Int("n", 1), price = bo.Int("price"), floor = bo.Int("floor"),
                        stock = bo.Int("stock"), trust = bo.Int("trust"), level = bo.Int("level"), flag = bo.Str("flag"),
                    });
                }
                var up = o.Obj("upgrades");
                if (up != null)
                {
                    foreach (var d in up.ArrOrNew("damage")) s.damage.Add(Cost((JObj)d));
                    if (up.Obj("barrel") != null) s.barrel = Cost(up.Obj("barrel"));
                    if (up.Obj("magazine") != null) s.magazine = Cost(up.Obj("magazine"));
                }
                foreach (var d in o.ArrOrNew("trust_discount")) s.trustDiscount.Add((float)(double)d);
                s.gearUpgrades = o.Bool("gear_upgrades");
                s.sells = o.Bool("sells", true);
                s.sellGear = o.Bool("sell_gear", !o.Has("sell_types") && !o.Has("sell_ids"));
                s.wanted = o.Bool("wanted");
                s.stocked = o.Bool("stocked", true);
                foreach (var t in o.ArrOrNew("sell_types")) s.sellTypes.Add((string)t);
                foreach (var t in o.ArrOrNew("sell_ids")) s.sellIds.Add((string)t);
                var sm = o.Obj("sell_mult");
                if (sm != null) foreach (var m in sm) s.sellMult[m.Key] = sm.Float(m.Key, 1f);
                shop[kv.Key] = s;
            }
            var np = Json.ParseObj(files.Text("data/npcs.json"));
            foreach (var kv in np)
            {
                var o = (JObj)kv.Value;
                var n = new NpcDef
                {
                    id = kv.Key, name = o.Str("name"), role = o.Str("role"), bossDead = o.Str("boss_dead"),
                    where = o.Str("where", "farm"), home = o.Str("home"), keeps = o.Str("keeps"), needFlag = o.Str("need_flag"),
                    appearance = Look.FromJson(o.Obj("appearance")),
                };
                foreach (var x in o.ArrOrNew("loves")) n.loves.Add((string)x);
                foreach (var x in o.ArrOrNew("likes")) n.likes.Add((string)x);
                var ar = o.Obj("armor");
                if (ar != null) foreach (var a in ar) n.armor[a.Key] = (string)a.Value;
                foreach (var s in o.Arr("schedule"))
                {
                    var so = (JObj)s;
                    n.schedule.Add(new ScheduleSlot { from = so.Float("from"), to = so.Float("to"), spot = so.Str("spot"), activity = so.Str("activity") });
                }
                var th = o.Arr("trust_thresholds");
                for (int i = 0; i < th.Count; i++) n.trustThresholds.Add(th.Int(i));
                var talk = o.Obj("talk");
                foreach (var tk in talk)
                {
                    var lines = new List<string>();
                    foreach (var l in (JArr)tk.Value) lines.Add((string)l);
                    n.talk[int.Parse(tk.Key)] = lines;
                }
                foreach (var l in o.ArrOrNew("rest")) n.rest.Add((string)l);
                var q = o.Obj("quest");
                if (q != null)
                {
                    n.questOffer = q.Str("offer");
                    n.questRemind = q.Str("remind");
                    n.questDone = q.Str("done");
                    n.questNeed = Counts(q.Obj("need"));
                    n.questRewardTallies = q.Int("reward_tallies");
                    n.questRewardTrust = q.Int("reward_trust");
                }
                var ch = o.Arr("chain");
                if (ch != null)
                    foreach (var x in ch)
                    {
                        var so = (JObj)x;
                        n.chain.Add(new NpcStep
                        {
                            id = so.Str("id"), offer = so.Str("offer"), remind = so.Str("remind"), done = so.Str("done"), needFlag = so.Str("need_flag"),
                            flag = so.Str("flag"), trust = so.Int("trust"), rewardTallies = so.Int("reward_tallies"), rewardTrust = so.Int("reward_trust"),
                            need = Counts(so.Obj("need")), ask = so.Str("ask"), after = so.Str("after"), offerFlag = so.Str("offer_flag"),
                        });
                        var nf = so.Obj("need_flags");
                        if (nf != null) foreach (var f in nf) n.chain[n.chain.Count - 1].needFlags.Add(new KeyValuePair<string, string>(f.Key, (string)f.Value));
                    }
                npcs[kv.Key] = n;
            }
            var bossData = Json.ParseObj(files.Text("data/bosses.json"));
            foreach (var kv in bossData)
            {
                var o = (JObj)kv.Value;
                var b = new BossDef
                {
                    id = kv.Key, name = o.Str("name"), title = o.Str("title"), intro = o.Str("intro"), defeat = o.Str("defeat"),
                    weapon = o.Str("weapon"), armorSet = o.Str("armor_set"), cosmetic = o.Str("cosmetic"), material = o.Str("material"),
                    color = o.Str("color"), art = o.Str("art"),
                    floor = o.Int("floor", 1), xp = o.Int("xp"), tallies = o.Int("tallies"),
                    hp = o.Float("hp", 1000), speed = o.Float("speed", 60), damage = o.Float("damage", 20), radius = o.Float("radius", 24),
                };
                var ph = o.Arr("phases");
                if (ph != null)
                    for (int i = 0; i < ph.Count; i++) b.phases.Add(ph.Float(i));
                ReadLoot(o.Arr("loot"), b.loot);
                bosses[kv.Key] = b;
            }
            var fl = Json.ParseObj(files.Text("data/floors.json")).Arr("floors");
            foreach (var f in fl)
            {
                var o = (JObj)f;
                floors.Add(new FloorDef { n = o.Int("n"), name = o.Str("name"), biome = o.Str("biome", "windbreak"), boss = o.Str("boss"), blurb = o.Str("blurb") });
            }
            floors.Sort((a, c) => a.n.CompareTo(c.n));
            if (files.Exists("data/biomes.json"))
                foreach (var kv in Json.ParseObj(files.Text("data/biomes.json")))
                {
                    var bd = BiomeDef.FromJson(kv.Key, (JObj)kv.Value);
                    bd.Validate(this, problems);
                    biomes[kv.Key] = bd;
                }
            if (!biomes.ContainsKey("windbreak")) biomes["windbreak"] = new BiomeDef { name = "The Windbreak" };
            foreach (var fd in floors)
                if (!biomes.ContainsKey(fd.biome)) problems.Add("floor " + fd.n + " names an unknown biome '" + fd.biome + "'");

            if (files.Exists("data/sets.json"))
            {
                foreach (var kv in Json.ParseObj(files.Text("data/sets.json")))
                {
                    var o = (JObj)kv.Value;
                    var sd = new SetDef { id = kv.Key, name = o.Str("name", kv.Key), lore = o.Str("lore"), style = o.Str("style"), boss = o.Str("boss") };
                    var bs = o.Arr("bonuses");
                    if (bs != null)
                        foreach (var b in bs)
                        {
                            var bo = (JObj)b;
                            var sb = new SetBonus { pieces = bo.Int("pieces", 2), desc = bo.Str("desc"), effect = bo.Str("effect") };
                            ReadStats(bo.Obj("stats"), sb.stats, "set " + kv.Key);
                            sd.bonuses.Add(sb);
                        }
                    sets[kv.Key] = sd;
                }
            }
            foreach (var idef in items.Values)
                if (idef.type == "armor" && !string.IsNullOrEmpty(idef.set) && sets.TryGetValue(idef.set, out var owner)) owner.pieces.Add(idef.id);

            if (files.Exists("data/abilities.json"))
            {
                var root = Json.ParseObj(files.Text("data/abilities.json"));
                var ab = root.Obj("abilities");
                if (ab != null)
                    foreach (var kv in ab)
                    {
                        var o = (JObj)kv.Value;
                        var ad = new AbilityDef
                        {
                            id = kv.Key, name = o.Str("name", kv.Key), desc = o.Str("desc"), kind = o.Str("kind", "passive"), icon = o.Str("icon", "ab_" + kv.Key),
                            rank = Ranks.Parse(o.Str("rank", "F"), Rank.F), maxLevel = Math.Max(1, o.Int("max", 1)), cooldown = o.Float("cooldown"),
                        };
                        var tg = o.Arr("tags");
                        if (tg != null)
                            foreach (var t in tg) ad.tags.Add((string)t);
                        ReadStats(o.Obj("stats"), ad.stats, "ability " + kv.Key);
                        ad.a = Floats(o.Arr("a"));
                        ad.b = Floats(o.Arr("b"));
                        abilities[kv.Key] = ad;
                        abilityList.Add(ad);
                    }
                var sy = root.Obj("synergies");
                if (sy != null)
                    foreach (var kv in sy)
                    {
                        var o = (JObj)kv.Value;
                        var sd = new SynergyDef { tag = kv.Key, name = o.Str("name", kv.Key), need1 = o.Int("need1", 2), need2 = o.Int("need2", 4), desc1 = o.Str("desc1"), desc2 = o.Str("desc2") };
                        ReadStats(o.Obj("stats1"), sd.stats1, "synergy " + kv.Key);
                        ReadStats(o.Obj("stats2"), sd.stats2, "synergy " + kv.Key);
                        synergies[kv.Key] = sd;
                    }
                abilityList.Sort((x, y) => x.rank != y.rank ? x.rank.CompareTo(y.rank) : string.CompareOrdinal(x.id, y.id));
            }
            if (files.Exists("data/powers.json")) powers = PowerData.FromJson(Json.ParseObj(files.Text("data/powers.json")), problems);
            if (files.Exists("data/elements.json")) elements = Elements.FromJson(Json.ParseObj(files.Text("data/elements.json")), problems);
            if (files.Exists("data/boons.json")) boons = BoonData.FromJson(Json.ParseObj(files.Text("data/boons.json")), problems);
            if (files.Exists("data/enchants.json")) enchants = Enchants.FromJson(Json.ParseObj(files.Text("data/enchants.json")), problems);
            if (files.Exists("data/farm_events.json")) farmRaid = FarmRaidDef.FromJson(Json.ParseObj(files.Text("data/farm_events.json")));
            if (files.Exists("data/services.json")) services = ServiceData.FromJson(Json.ParseObj(files.Text("data/services.json")), problems);
            if (files.Exists("data/interiors.json")) interiors = InteriorData.FromJson(Json.ParseObj(files.Text("data/interiors.json")), problems);
            if (files.Exists("data/music.json")) music = MusicDef.FromJson(Json.ParseObj(files.Text("data/music.json")));
        }

        static float[] Floats(JArr a)
        {
            if (a == null) return new float[0];
            var o = new float[a.Count];
            for (int i = 0; i < a.Count; i++) o[i] = a.Float(i);
            return o;
        }

        void ReadStats(JObj o, Dictionary<string, float> into, string where)
        {
            if (o == null) return;
            foreach (var kv in o)
            {
                if (!Stats.ByKey.ContainsKey(kv.Key))
                {
                    problems.Add(where + " names an unknown stat '" + kv.Key + "'");
                    continue;
                }
                into[kv.Key] = o.Float(kv.Key);
            }
        }

        static void ReadLoot(JArr loot, List<LootDef> into)
        {
            if (loot == null) return;
            foreach (var l in loot)
            {
                var lo = (JObj)l;
                into.Add(new LootDef { id = lo.Str("id"), chance = lo.Float("chance", 1f), min = lo.Int("min", 1), max = lo.Int("max", lo.Int("min", 1)) });
            }
        }

        /// The definition of a floor (1 based). Past the last floor is the
        /// Endless: the later floors' biomes and keepers come round again in
        /// a fixed rotation (every one of floors 6 to 20, then again).
        public FloorDef Floor(int n)
        {
            if (floors.Count == 0) return new FloorDef { n = 1, name = "The Windbreak", biome = "windbreak", boss = "old_harrow", blurb = "" };
            if (n <= floors.Count) return floors[Math.Max(1, n) - 1];
            int first = Math.Min(5, floors.Count - 1), span = floors.Count - first;
            int k = n - floors.Count;
            var t = floors[first + (int)(((long)(k - 1) * 7) % span)];
            return new FloorDef { n = n, name = "Endless " + k + ": " + t.name, biome = t.biome, boss = t.boss, blurb = "The Cuttings past the Rootbed, grown again from " + t.name + "." };
        }

        /// A floor of the Endless Challenge (past the last floor of the climb).
        public bool IsEndless(int n) => n > FloorCount;

        public int FloorCount => Math.Max(1, floors.Count);

        /// A biome by id; an unknown one is the Windbreak.
        public BiomeDef Biome(string id) => id != null && biomes.TryGetValue(id, out var b) ? b : biomes["windbreak"];

        static UpgradeCost Cost(JObj o)
        {
            var c = new UpgradeCost();
            foreach (var kv in o)
            {
                if (kv.Key == "tallies") c.tallies = o.Int("tallies");
                else if (kv.Key == "trust") c.trust = o.Int("trust");
                else c.materials[kv.Key] = o.Int(kv.Key);
            }
            return c;
        }

        public ItemDef Item(string id) => items.TryGetValue(id, out var d) ? d : NoItem;

        public string NameOf(string id)
        {
            if (items.TryGetValue(id, out var i)) return i.name;
            if (weapons.TryGetValue(id, out var w)) return w.name;
            if (id == "tallies") return "Tallies";
            return id;
        }

        public string Rarity(string id)
        {
            if (weapons.TryGetValue(id, out var w)) return w.rarity;
            if (items.TryGetValue(id, out var i)) return i.rarity;
            return "common";
        }

        public Rgba RarityColor(string id)
        {
            return RarityColors.TryGetValue(Rarity(id), out var c) ? c : Rgba.White;
        }
    }
}
