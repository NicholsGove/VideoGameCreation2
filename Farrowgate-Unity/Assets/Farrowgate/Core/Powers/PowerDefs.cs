// Superpower definitions: classes, elements, class abilities, mastery
// upgrades, summon species and their evolutions, quests and shrines. All of
// it is data (data/powers.json); this file only reads it and checks it.
//
// Every ability, element, species and quest has a stable string id. Saves
// store ids, never indexes, so content can be added and reordered freely.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class PowerClassDef
    {
        public string id, name, title, desc, passive, icon, power, ultimate;
        public Rgba color = Rgba.White;
        public bool elements;
        public Dictionary<string, float> stats = new Dictionary<string, float>();
        /// Gained for every mastery level past the first, while the class is in use (the Mage's spell barrier).
        public Dictionary<string, float> masteryStats = new Dictionary<string, float>();
        // a hidden class: a path its base class can take (it keeps that class's mastery, slot and form)
        public string baseClass = "", unlock = "", fixedElement = "";
        public bool IsHidden => baseClass != "";
    }

    /// A high-risk upgrade: a real benefit at a real cost, chosen knowingly and cleansable.
    public sealed class CorruptionDef
    {
        public string id, name, desc;
        public int mastery = 6;
        public float powerDamage = 1f, drain, summonLife = 1f, spaceFreeze, spaceCooldown = 1f;
        public readonly Dictionary<string, float> stats = new Dictionary<string, float>();
    }

    /// A trait learned from a class the player does not have (one, ever).
    public sealed class InheritDef
    {
        public string id, from, name, desc;
        public readonly Dictionary<string, float> stats = new Dictionary<string, float>();
    }

    public sealed class ElementDef
    {
        public string id, name, desc;
        public Rgba color = Rgba.White, light = Rgba.White;
        public bool isBase;
        public int unlockMastery;
        public string unlockShrine = "";
    }

    public sealed class PowerAbilityDef
    {
        public string id, name, cls, slot, desc;
        public string path = "";                            // a hidden class's own power (cls is its base class)
        public string[] pair = new string[0];               // hybrids: the two classes it belongs to
        public float cooldown, damage, range, width, speed, windup, duration;
        public float freeze, eliteFreeze, bossStagger, bossCap, eliteFrac;
        // what it takes to unlock (0 / "" = nothing)
        public int unlockMastery, unlockMasteryBoth;
        public string unlockQuest = "", unlockFlag = "";
        public bool IsHybrid => cls == "hybrid";
    }

    public sealed class MasteryUpgrade
    {
        public int m;
        public string text;
    }

    public sealed class SummonStage
    {
        public string name, sheet, trait = "", material = "";
        public float hp, damage, speed, range, rate, taunt, dodge, reveal;
        public bool flying;
        public int kills;               // kills by this species to reach this stage
    }

    public sealed class SpeciesDef
    {
        public string id, role;
        public bool dragon;
        public bool spirit;             // raised by a power (the Reaper's wraiths): never called, never evolved
        public readonly List<SummonStage> stages = new List<SummonStage>();
    }

    public sealed class QuestDef
    {
        public string id, name, where, desc;
        public string category = "class";       // for the journal: class, hidden, summon, dungeon, ...
        public bool isEvent;                    // finished by a deed in the world, never by a button
        public Dictionary<string, int> needMastery = new Dictionary<string, int>();
        public int needCompanionKills, needFloor;
        public int needStage3;
        public string needFlag = "";
        public Dictionary<string, int> needItems = new Dictionary<string, int>();
    }

    public sealed class ShrineDef
    {
        public string id, name, desc, grants = "", trial = "";
        public int floorMin, floorMax;
        public float chance;
        public List<string> classes = new List<string>();
    }

    /// One way a power can grow at a mastery level: the player picks one
    /// option, and its numbers change how the power behaves (see Powers/Evolution.cs).
    public sealed class BranchOption
    {
        public string id, name, desc;
        public readonly Dictionary<string, float> num = new Dictionary<string, float>();
        public readonly Dictionary<string, string> text = new Dictionary<string, string>();
        public float N(string k, float d) => num.TryGetValue(k, out var v) ? v : d;
        public string T(string k) => text.TryGetValue(k, out var v) ? v : "";
    }

    public sealed class BranchDef
    {
        public string ability;
        public int mastery = 5, respecCost = 400;
        public readonly List<BranchOption> options = new List<BranchOption>();
        public BranchOption Option(string id) => options.Find(o => o.id == id);
    }

    /// Two elements together: a power of its own with its own cooldown.
    public sealed class FusionDef
    {
        public string id, name, desc;
        public readonly List<string> elements = new List<string>();
        public int mastery = 6;
        public float cooldown = 150f, damage = 40f;
    }

    /// A class's awakened form: a short transformation that changes how it fights.
    public sealed class FormDef
    {
        public string cls, id, name, desc;
        public int mastery = 4;
        public float duration = 15f, cooldown = 300f, meter = 100f;
        public readonly Dictionary<string, float> stats = new Dictionary<string, float>();
    }

    /// Legendary class equipment: worn in its class's relic slot, it brings
    /// stats and changes how one of that class's powers works.
    public sealed class RelicDef
    {
        public string id, name, cls, effect = "", icon = "", desc = "", lore = "";
        public int mastery = 1;                 // the class mastery its dungeon wants before it is offered
        public Dictionary<string, float> stats = new Dictionary<string, float>();
    }

    /// A secret class dungeon: a hidden sanctum on a floor, opened only by its
    /// class, holding that class's relics one clear at a time.
    public sealed class DungeonDef
    {
        public string id, name, cls, color = "ffffff", waves = "melee", guardian = "melee", seal = "", enter = "";
        public int floorMin = 1, floorMax = 20;
        public float chance = 0.35f;
        public List<string> relics = new List<string>();
    }

    public sealed class PowerData
    {
        public int awakenLevel = 5;
        /// The awakening outcomes and their weights, in the order the roll walks them.
        public readonly List<KeyValuePair<string, float>> weights = new List<KeyValuePair<string, float>>();
        /// "weights" (one pick among `weights`) or "ordered": each rare outcome
        /// in `rare` is tried in turn with its own chance, rarest first, and
        /// only if none comes up is a standard class picked by `standard`.
        public string awakenMode = "weights";
        public readonly List<KeyValuePair<string, double>> rare = new List<KeyValuePair<string, double>>();
        public readonly List<KeyValuePair<string, float>> standard = new List<KeyValuePair<string, float>>();
        /// An outcome that every roll gives (for testing a rare class); "" in play.
        public string forceOutcome = "";
        /// Reawakening: an awakened player with fewer than three classes rolls
        /// again at every `reawakenEvery`th level. Each outcome in
        /// `reawakenRare` is tried rarest first with its own chance; "dual"
        /// only applies to a single class, "all" to a single or dual class.
        public int reawakenEvery = 5;
        public readonly List<KeyValuePair<string, double>> reawakenRare = new List<KeyValuePair<string, double>>();
        public readonly Dictionary<string, PowerClassDef> classes = new Dictionary<string, PowerClassDef>();
        public readonly Dictionary<string, ElementDef> elements = new Dictionary<string, ElementDef>();
        public readonly Dictionary<string, PowerAbilityDef> abilities = new Dictionary<string, PowerAbilityDef>();
        public readonly Dictionary<string, List<MasteryUpgrade>> upgrades = new Dictionary<string, List<MasteryUpgrade>>();
        public readonly Dictionary<string, SpeciesDef> species = new Dictionary<string, SpeciesDef>();
        public readonly Dictionary<string, QuestDef> quests = new Dictionary<string, QuestDef>();
        public readonly Dictionary<string, ShrineDef> shrines = new Dictionary<string, ShrineDef>();
        public readonly Dictionary<string, RelicDef> relics = new Dictionary<string, RelicDef>();
        public readonly Dictionary<string, DungeonDef> dungeons = new Dictionary<string, DungeonDef>();
        public readonly Dictionary<string, BranchDef> branches = new Dictionary<string, BranchDef>();
        public readonly Dictionary<string, PowerClassDef> hidden = new Dictionary<string, PowerClassDef>();
        public readonly Dictionary<string, CorruptionDef> corruptions = new Dictionary<string, CorruptionDef>();
        public readonly Dictionary<string, int> cleanseCost = new Dictionary<string, int>();
        public readonly Dictionary<string, InheritDef> inheritance = new Dictionary<string, InheritDef>();
        public string inheritQuest = "";
        public int inheritRespec = 800;
        public readonly Dictionary<string, FusionDef> fusions = new Dictionary<string, FusionDef>();
        public readonly Dictionary<string, FormDef> forms = new Dictionary<string, FormDef>();      // by class
        public readonly Dictionary<string, float> formMeter = new Dictionary<string, float>();
        public int dungeonPity = 3;             // floors in a row without a dungeon before one is certain
        public int masteryMax = 10;
        public float masteryXpBase = 120f, masteryXpPower = 1.55f;
        public float summonDuration = 120f, dragonDuration = 60f, leash = 280f;
        public bool cooldownFromEnd = true, keepOnSwitch = true;
        public float eliteFreezeScale = 0.33f, bossStagger = 1.2f;

        public static readonly string[] StandardClasses = { "knight", "mage", "summoner" };

        /// The chance of each awakening outcome (they sum to 1).
        public Dictionary<string, double> Chances()
        {
            if (awakenMode == "ordered")
            {
                var c = new Dictionary<string, double>();
                double left = 1.0;
                foreach (var kv in rare)
                {
                    double p = Math.Max(0.0, Math.Min(1.0, kv.Value));
                    c[kv.Key] = left * p;
                    left *= 1.0 - p;
                }
                double sw = 0;
                foreach (var kv in standard) sw += Math.Max(0f, kv.Value);
                foreach (var kv in standard) c[kv.Key] = sw > 0 ? left * Math.Max(0f, kv.Value) / sw : 0;
                return c;
            }
            double total = 0;
            foreach (var kv in weights) total += Math.Max(0f, kv.Value);
            var o = new Dictionary<string, double>();
            foreach (var kv in weights) o[kv.Key] = total > 0 ? Math.Max(0f, kv.Value) / total : 0;
            return o;
        }

        public int XpForMastery(int m) => (int)Math.Round(masteryXpBase * Math.Pow(Math.Max(1, m), masteryXpPower));

        static Rgba Col(JObj o, string k, string def) => Rgba.Hex(o.Str(k, def));

        public static PowerData FromJson(JObj root, List<string> problems)
        {
            var d = new PowerData();
            var aw = root.Obj("awakening");
            if (aw != null)
            {
                d.awakenLevel = Math.Max(1, aw.Int("level", 5));
                var w = aw.Obj("weights");
                if (w != null)
                    foreach (var kv in w) d.weights.Add(new KeyValuePair<string, float>(kv.Key, w.Float(kv.Key)));
                d.awakenMode = aw.Str("mode", "weights");
                d.forceOutcome = aw.Str("force");
                var rr = aw.Arr("rare");
                if (rr != null)
                    foreach (var x in rr)
                    {
                        var pair = x as JArr;
                        if (pair != null && pair.Count == 2) d.rare.Add(new KeyValuePair<string, double>((string)pair[0], (double)pair[1]));
                    }
                var sd = aw.Obj("standard");
                if (sd != null)
                    foreach (var kv in sd) d.standard.Add(new KeyValuePair<string, float>(kv.Key, sd.Float(kv.Key)));
            }
            var ra = root.Obj("reawakening");
            if (ra != null)
            {
                d.reawakenEvery = Math.Max(0, ra.Int("every", 5));
                var rr = ra.Arr("rare");
                if (rr != null)
                    foreach (var x in rr)
                    {
                        var pair = x as JArr;
                        if (pair != null && pair.Count == 2) d.reawakenRare.Add(new KeyValuePair<string, double>((string)pair[0], (double)pair[1]));
                    }
            }
            var cl = root.Obj("classes");
            if (cl != null)
                foreach (var kv in cl)
                {
                    var o = (JObj)kv.Value;
                    var c = new PowerClassDef
                    {
                        id = kv.Key, name = o.Str("name", kv.Key), title = o.Str("title"), desc = o.Str("desc"), passive = o.Str("passive"),
                        icon = o.Str("icon"), power = o.Str("power"), ultimate = o.Str("ultimate"), color = Col(o, "color", "ffffff"), elements = o.Bool("elements"),
                    };
                    var st = o.Obj("stats");
                    if (st != null) foreach (var s in st) c.stats[s.Key] = st.Float(s.Key);
                    var mst = o.Obj("mastery_stats");
                    if (mst != null) foreach (var s in mst) c.masteryStats[s.Key] = mst.Float(s.Key);
                    d.classes[kv.Key] = c;
                }
            var el = root.Obj("elements");
            if (el != null)
                foreach (var kv in el)
                {
                    var o = (JObj)kv.Value;
                    var u = o.Obj("unlock");
                    d.elements[kv.Key] = new ElementDef
                    {
                        id = kv.Key, name = o.Str("name", kv.Key), desc = o.Str("desc"), color = Col(o, "color", "ffffff"), light = Col(o, "light", "ffffff"),
                        isBase = o.Bool("base"), unlockMastery = u != null ? u.Int("mastery") : 0, unlockShrine = u != null ? u.Str("shrine") : "",
                    };
                }
            var ab = root.Obj("abilities");
            if (ab != null)
                foreach (var kv in ab)
                {
                    var o = (JObj)kv.Value;
                    var u = o.Obj("unlock");
                    var a = new PowerAbilityDef
                    {
                        id = kv.Key, name = o.Str("name", kv.Key), cls = o.Str("class"), slot = o.Str("slot", "power"), desc = o.Str("desc"),
                        cooldown = o.Float("cooldown", 60f), damage = o.Float("damage"), range = o.Float("range"), width = o.Float("width"),
                        speed = o.Float("speed"), windup = o.Float("windup"), duration = o.Float("duration"),
                        freeze = o.Float("freeze"), eliteFreeze = o.Float("elite_freeze"), bossStagger = o.Float("boss_stagger"),
                        bossCap = o.Float("boss_cap", 0.08f), eliteFrac = o.Float("elite_frac", 0.4f),
                        unlockMastery = u != null ? u.Int("mastery") : 0, unlockMasteryBoth = u != null ? u.Int("mastery_both") : 0,
                        unlockQuest = u != null ? u.Str("quest") : "", unlockFlag = u != null ? u.Str("flag") : "",
                        path = o.Str("path"),
                    };
                    var pr = o.Arr("pair");
                    if (pr != null && pr.Count == 2) a.pair = new[] { pr.Str(0), pr.Str(1) };
                    d.abilities[kv.Key] = a;
                }
            var ms = root.Obj("mastery");
            if (ms != null)
            {
                d.masteryMax = ms.Int("max", 10);
                d.masteryXpBase = ms.Float("xp_base", 120f);
                d.masteryXpPower = ms.Float("xp_power", 1.55f);
                var up = ms.Obj("upgrades");
                if (up != null)
                    foreach (var kv in up)
                    {
                        var list = new List<MasteryUpgrade>();
                        foreach (var x in (JArr)kv.Value)
                        {
                            var xo = (JObj)x;
                            list.Add(new MasteryUpgrade { m = xo.Int("m"), text = xo.Str("text") });
                        }
                        d.upgrades[kv.Key] = list;
                    }
            }
            var su = root.Obj("summons");
            if (su != null)
            {
                d.summonDuration = su.Float("duration", 120f);
                d.dragonDuration = su.Float("dragon_duration", 60f);
                d.cooldownFromEnd = su.Bool("cooldown_from_end", true);
                d.keepOnSwitch = su.Bool("keep_on_switch", true);
                d.leash = su.Float("leash", 280f);
                var sp = su.Obj("species");
                if (sp != null)
                    foreach (var kv in sp)
                    {
                        var o = (JObj)kv.Value;
                        var s = new SpeciesDef { id = kv.Key, role = o.Str("role"), dragon = o.Bool("dragon"), spirit = o.Bool("spirit") };
                        foreach (var x in o.Arr("stages"))
                        {
                            var xo = (JObj)x;
                            s.stages.Add(new SummonStage
                            {
                                name = xo.Str("name"), sheet = xo.Str("sheet"), trait = xo.Str("trait"), material = xo.Str("material"),
                                hp = xo.Float("hp", 100f), damage = xo.Float("damage", 10f), speed = xo.Float("speed", 100f), range = xo.Float("range", 18f),
                                rate = xo.Float("rate", 1f), taunt = xo.Float("taunt"), dodge = xo.Float("dodge"), reveal = xo.Float("reveal"),
                                flying = xo.Bool("flying"), kills = xo.Int("kills"),
                            });
                        }
                        d.species[kv.Key] = s;
                    }
            }
            var qs = root.Obj("quests");
            if (qs != null)
                foreach (var kv in qs)
                {
                    var o = (JObj)kv.Value;
                    var q = new QuestDef { id = kv.Key, name = o.Str("name"), where = o.Str("where"), desc = o.Str("desc"), category = o.Str("category", "class"), isEvent = o.Bool("event") };
                    var nd = o.Obj("needs");
                    if (nd != null)
                    {
                        q.needStage3 = nd.Int("stage3");
                        q.needFlag = nd.Str("flag");
                        q.needItems = Data.Counts(nd.Obj("items"));
                        q.needMastery = Data.Counts(nd.Obj("mastery"));
                        q.needCompanionKills = nd.Int("companion_kills");
                        q.needFloor = nd.Int("floor");
                    }
                    d.quests[kv.Key] = q;
                }
            var sh = root.Obj("shrines");
            if (sh != null)
                foreach (var kv in sh)
                {
                    var o = (JObj)kv.Value;
                    var f = o.Arr("floors");
                    var s = new ShrineDef
                    {
                        id = kv.Key, name = o.Str("name"), desc = o.Str("desc"), grants = o.Str("grants"), trial = o.Str("trial"), chance = o.Float("chance", 0.4f),
                        floorMin = f != null && f.Count > 0 ? f.Int(0) : 1, floorMax = f != null && f.Count > 1 ? f.Int(1) : 20,
                    };
                    var c = o.Arr("classes");
                    if (c != null) foreach (var x in c) s.classes.Add((string)x);
                    d.shrines[kv.Key] = s;
                }
            var rl = root.Obj("relics");
            if (rl != null)
                foreach (var kv in rl)
                {
                    var o = (JObj)kv.Value;
                    var r = new RelicDef
                    {
                        id = kv.Key, name = o.Str("name", kv.Key), cls = o.Str("class"), effect = o.Str("effect"), icon = o.Str("icon", "relic_" + kv.Key),
                        desc = o.Str("desc"), lore = o.Str("lore"), mastery = Math.Max(1, o.Int("mastery", 1)),
                    };
                    var st = o.Obj("stats");
                    if (st != null) foreach (var s in st) r.stats[s.Key] = st.Float(s.Key);
                    d.relics[kv.Key] = r;
                }
            var dg = root.Obj("dungeons");
            if (dg != null)
                foreach (var kv in dg)
                {
                    var o = (JObj)kv.Value;
                    var f = o.Arr("floors");
                    var x = new DungeonDef
                    {
                        id = kv.Key, name = o.Str("name", kv.Key), cls = o.Str("class"), color = o.Str("color", "ffffff"), waves = o.Str("waves", "melee"),
                        guardian = o.Str("guardian", "melee"), seal = o.Str("seal"), enter = o.Str("enter"), chance = o.Float("chance", 0.35f),
                        floorMin = f != null && f.Count > 0 ? f.Int(0) : 1, floorMax = f != null && f.Count > 1 ? f.Int(1) : 20,
                    };
                    var rs = o.Arr("relics");
                    if (rs != null) foreach (var r in rs) x.relics.Add((string)r);
                    d.dungeons[kv.Key] = x;
                }
            d.dungeonPity = root.Int("dungeon_pity", 3);
            var br = root.Obj("branches");
            if (br != null)
                foreach (var kv in br)
                {
                    var o = (JObj)kv.Value;
                    var b = new BranchDef { ability = kv.Key, mastery = o.Int("mastery", 5), respecCost = o.Int("respec_cost", 400) };
                    var ops = o.Obj("options");
                    if (ops != null)
                        foreach (var ok in ops)
                        {
                            var oo = (JObj)ok.Value;
                            var op = new BranchOption { id = ok.Key, name = oo.Str("name", ok.Key), desc = oo.Str("desc") };
                            foreach (var f in oo)
                            {
                                if (f.Key == "name" || f.Key == "desc") continue;
                                if (f.Value is double dv) op.num[f.Key] = (float)dv;
                                else if (f.Value is bool bv) op.num[f.Key] = bv ? 1f : 0f;
                                else if (f.Value is string sv) op.text[f.Key] = sv;
                            }
                            b.options.Add(op);
                        }
                    d.branches[kv.Key] = b;
                }
            var fu = root.Obj("fusions");
            if (fu != null)
                foreach (var kv in fu)
                {
                    var o = (JObj)kv.Value;
                    var f = new FusionDef { id = kv.Key, name = o.Str("name", kv.Key), desc = o.Str("desc"), mastery = o.Int("mastery", 6), cooldown = o.Float("cooldown", 150f), damage = o.Float("damage", 40f) };
                    var fel = o.Arr("elements");
                    if (fel != null) foreach (var x in fel) f.elements.Add((string)x);
                    d.fusions[kv.Key] = f;
                }
            var fo = root.Obj("forms");
            if (fo != null)
                foreach (var kv in fo)
                {
                    var o = (JObj)kv.Value;
                    var f = new FormDef
                    {
                        cls = kv.Key, id = o.Str("id", kv.Key + "_form"), name = o.Str("name"), desc = o.Str("desc"), mastery = o.Int("mastery", 4),
                        duration = o.Float("duration", 15f), cooldown = o.Float("cooldown", 300f), meter = o.Float("meter", 100f),
                    };
                    var st = o.Obj("stats");
                    if (st != null) foreach (var s in st) f.stats[s.Key] = st.Float(s.Key);
                    d.forms[kv.Key] = f;
                }
            var hc = root.Obj("hidden_classes");
            if (hc != null)
                foreach (var kv in hc)
                {
                    var o = (JObj)kv.Value;
                    var c = new PowerClassDef
                    {
                        id = kv.Key, name = o.Str("name", kv.Key), title = o.Str("title"), desc = o.Str("desc"), passive = o.Str("passive"),
                        icon = o.Str("icon"), power = o.Str("power"), ultimate = o.Str("ultimate"), color = Col(o, "color", "ffffff"),
                        baseClass = o.Str("base"), unlock = o.Str("unlock"), fixedElement = o.Str("element"),
                    };
                    var st = o.Obj("stats");
                    if (st != null) foreach (var s in st) c.stats[s.Key] = st.Float(s.Key);
                    d.hidden[kv.Key] = c;
                }
            var co = root.Obj("corruptions");
            if (co != null)
                foreach (var kv in co)
                {
                    var o = (JObj)kv.Value;
                    var c = new CorruptionDef
                    {
                        id = kv.Key, name = o.Str("name", kv.Key), desc = o.Str("desc"), mastery = o.Int("mastery", 6), powerDamage = o.Float("power_damage", 1f),
                        drain = o.Float("drain"), summonLife = o.Float("summon_life", 1f), spaceFreeze = o.Float("space_freeze"), spaceCooldown = o.Float("space_cooldown", 1f),
                    };
                    var st = o.Obj("stats");
                    if (st != null) foreach (var s in st) c.stats[s.Key] = st.Float(s.Key);
                    d.corruptions[kv.Key] = c;
                }
            foreach (var kv in Data.Counts(root.Obj("cleanse_cost"))) d.cleanseCost[kv.Key] = kv.Value;
            var ih = root.Obj("inheritance");
            if (ih != null)
                foreach (var kv in ih)
                {
                    var o = (JObj)kv.Value;
                    var t = new InheritDef { id = kv.Key, from = o.Str("from"), name = o.Str("name", kv.Key), desc = o.Str("desc") };
                    var st = o.Obj("stats");
                    if (st != null) foreach (var s in st) t.stats[s.Key] = st.Float(s.Key);
                    d.inheritance[kv.Key] = t;
                }
            d.inheritQuest = root.Str("inherit_quest");
            d.inheritRespec = root.Int("inherit_respec", 800);
            var fm = root.Obj("form_meter");
            if (fm != null) foreach (var kv in fm) d.formMeter[kv.Key] = fm.Float(kv.Key);
            var ct = root.Obj("control");
            if (ct != null)
            {
                d.eliteFreezeScale = ct.Float("elite_freeze_scale", 0.33f);
                d.bossStagger = ct.Float("boss_stagger", 1.2f);
            }
            d.Validate(problems);
            return d;
        }

        /// Mistakes in the data are reported, not crashed on.
        public void Validate(List<string> problems)
        {
            double total = 0;
            foreach (var kv in weights)
            {
                if (kv.Value < 0f) problems.Add("powers: awakening weight for '" + kv.Key + "' is negative");
                if (kv.Key != "dual" && kv.Key != "all" && !classes.ContainsKey(kv.Key)) problems.Add("powers: awakening names an unknown class '" + kv.Key + "'");
                total += Math.Max(0f, kv.Value);
            }
            if (total <= 0 && awakenMode != "ordered") problems.Add("powers: the awakening weights add up to nothing");
            if (awakenMode != "weights" && awakenMode != "ordered") problems.Add("powers: unknown awakening mode '" + awakenMode + "'");
            if (awakenMode == "ordered")
            {
                double last = -1;
                foreach (var kv in rare)
                {
                    if (kv.Key != "dual" && kv.Key != "all") problems.Add("powers: rare awakening '" + kv.Key + "' is not dual or all");
                    if (kv.Value < 0 || kv.Value > 1) problems.Add("powers: rare awakening '" + kv.Key + "' has a chance outside 0..1");
                    if (last >= 0 && kv.Value < last) problems.Add("powers: rare awakenings must be listed rarest first ('" + kv.Key + "')");
                    last = kv.Value;
                }
                double sw = 0;
                foreach (var kv in standard)
                {
                    if (!classes.ContainsKey(kv.Key)) problems.Add("powers: standard awakening names an unknown class '" + kv.Key + "'");
                    sw += Math.Max(0f, kv.Value);
                }
                if (sw <= 0) problems.Add("powers: the standard awakening weights add up to nothing");
            }
            double lastRe = -1;
            foreach (var kv in reawakenRare)
            {
                if (kv.Key != "dual" && kv.Key != "all") problems.Add("powers: reawakening '" + kv.Key + "' is not dual or all");
                if (kv.Value < 0 || kv.Value > 1) problems.Add("powers: reawakening '" + kv.Key + "' has a chance outside 0..1");
                if (lastRe >= 0 && kv.Value < lastRe) problems.Add("powers: reawakenings must be listed rarest first ('" + kv.Key + "')");
                lastRe = kv.Value;
            }
            if (forceOutcome != "" && forceOutcome != "dual" && forceOutcome != "all" && !classes.ContainsKey(forceOutcome))
                problems.Add("powers: forced awakening '" + forceOutcome + "' is unknown");
            foreach (var c in classes.Values)
            {
                if (!abilities.ContainsKey(c.power)) problems.Add("powers: class " + c.id + " names an unknown power '" + c.power + "'");
                if (c.ultimate != "" && !abilities.ContainsKey(c.ultimate)) problems.Add("powers: class " + c.id + " names an unknown ultimate '" + c.ultimate + "'");
                foreach (var s in c.stats.Keys)
                    if (!Stats.ByKey.ContainsKey(s)) problems.Add("powers: class " + c.id + " names an unknown stat '" + s + "'");
                foreach (var s in c.masteryStats.Keys)
                    if (!Stats.ByKey.ContainsKey(s)) problems.Add("powers: class " + c.id + " names an unknown mastery stat '" + s + "'");
            }
            foreach (var a in abilities.Values)
            {
                if (a.cooldown <= 0f) problems.Add("powers: ability " + a.id + " has no cooldown");
                if (a.unlockQuest != "" && !quests.ContainsKey(a.unlockQuest)) problems.Add("powers: ability " + a.id + " needs an unknown quest '" + a.unlockQuest + "'");
            }
            foreach (var s in species.Values)
                if (s.stages.Count == 0) problems.Add("powers: species " + s.id + " has no stages");
            foreach (var sh in shrines.Values)
            {
                if (sh.grants != "" && !elements.ContainsKey(sh.grants)) problems.Add("powers: shrine " + sh.id + " grants an unknown element '" + sh.grants + "'");
                if (sh.trial != "" && !quests.ContainsKey(sh.trial)) problems.Add("powers: shrine " + sh.id + " runs an unknown trial '" + sh.trial + "'");
            }
            foreach (var h in hidden.Values)
            {
                if (!classes.ContainsKey(h.baseClass)) problems.Add("powers: hidden class " + h.id + " has an unknown base class '" + h.baseClass + "'");
                if (classes.ContainsKey(h.id)) problems.Add("powers: hidden class " + h.id + " shares an id with a class");
                if (!quests.ContainsKey(h.unlock)) problems.Add("powers: hidden class " + h.id + " opens with an unknown quest '" + h.unlock + "'");
                foreach (var a in new[] { h.power, h.ultimate })
                    if (!abilities.TryGetValue(a, out var ad)) problems.Add("powers: hidden class " + h.id + " names an unknown ability '" + a + "'");
                    else if (ad.path != h.id || ad.cls != h.baseClass) problems.Add("powers: ability " + a + " is not marked as the " + h.id + "'s own");
                foreach (var s in h.stats.Keys)
                    if (!Stats.ByKey.ContainsKey(s)) problems.Add("powers: hidden class " + h.id + " names an unknown stat '" + s + "'");
            }
            foreach (var c in corruptions.Values)
                foreach (var s in c.stats.Keys)
                    if (!Stats.ByKey.ContainsKey(s)) problems.Add("powers: corruption " + c.id + " names an unknown stat '" + s + "'");
            foreach (var t in inheritance.Values)
            {
                if (!classes.ContainsKey(t.from)) problems.Add("powers: inheritance " + t.id + " comes from an unknown class '" + t.from + "'");
                foreach (var s in t.stats.Keys)
                    if (!Stats.ByKey.ContainsKey(s)) problems.Add("powers: inheritance " + t.id + " names an unknown stat '" + s + "'");
            }
            if (inheritQuest != "" && !quests.ContainsKey(inheritQuest)) problems.Add("powers: inheritance opens with an unknown quest '" + inheritQuest + "'");
            foreach (var b in branches.Values)
            {
                if (!abilities.ContainsKey(b.ability)) problems.Add("powers: branches for an unknown ability '" + b.ability + "'");
                if (b.options.Count < 2) problems.Add("powers: " + b.ability + " has fewer than two branches to choose from");
            }
            foreach (var f in fusions.Values)
            {
                if (f.elements.Count != 2) problems.Add("powers: fusion " + f.id + " needs exactly two elements");
                foreach (var e in f.elements)
                    if (e != "space" && !elements.ContainsKey(e)) problems.Add("powers: fusion " + f.id + " names an unknown element '" + e + "'");
                if (!Powers.FusionKinds.Contains(f.id)) problems.Add("powers: fusion " + f.id + " has no behaviour in the code");
            }
            foreach (var f in forms.Values)
            {
                if (!classes.ContainsKey(f.cls)) problems.Add("powers: a form for an unknown class '" + f.cls + "'");
                if (f.duration <= 0f || f.meter <= 0f) problems.Add("powers: form " + f.id + " needs a duration and a meter");
                foreach (var s in f.stats.Keys)
                    if (!Stats.ByKey.ContainsKey(s)) problems.Add("powers: form " + f.id + " names an unknown stat '" + s + "'");
            }
            foreach (var r in relics.Values)
            {
                if (!classes.ContainsKey(r.cls)) problems.Add("powers: relic " + r.id + " names an unknown class '" + r.cls + "'");
                if (!Powers.RelicEffects.Contains(r.effect)) problems.Add("powers: relic " + r.id + " has an unknown effect '" + r.effect + "'");
                foreach (var s in r.stats.Keys)
                    if (!Stats.ByKey.ContainsKey(s)) problems.Add("powers: relic " + r.id + " names an unknown stat '" + s + "'");
            }
            foreach (var x in dungeons.Values)
            {
                if (!classes.ContainsKey(x.cls)) problems.Add("powers: dungeon " + x.id + " names an unknown class '" + x.cls + "'");
                if (x.relics.Count == 0) problems.Add("powers: dungeon " + x.id + " holds no relics");
                foreach (var r in x.relics)
                    if (!relics.TryGetValue(r, out var rd)) problems.Add("powers: dungeon " + x.id + " holds an unknown relic '" + r + "'");
                    else if (rd.cls != x.cls) problems.Add("powers: dungeon " + x.id + " holds relic " + r + " of another class");
            }
        }
    }
}
