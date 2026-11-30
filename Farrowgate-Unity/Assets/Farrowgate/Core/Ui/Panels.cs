// The in-game menus: pack, shop, conversation, workbench and storage.
// Each one rebuilds itself from the game state every frame, so there is
// nothing to keep in sync after an action.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Farrowgate
{
    static class UiText
    {
        public static string Cap(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);
        public static string F1(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);

        public static List<string> SortedKeys(Dictionary<string, int> d)
        {
            var k = new List<string>(d.Keys);
            k.Sort(string.CompareOrdinal);
            return k;
        }
    }

    /// The character as worn, standing in a small well.
    sealed class Doll
    {
        public readonly CharAnim anim;

        public Doll(Game g, Look look, Dictionary<string, string> armor, string play = "idle")
        {
            anim = new CharAnim(g.Art) { look = look, armor = armor };
            anim.Play(play);
        }

        public void Draw(Gui ui, RectF well, float dt)
        {
            ui.Well(well);
            anim.Step(dt);
            ui.r.SetClip(new RectF(well.x + 2, well.y + 2, well.w - 4, well.h - 4));
            anim.Draw(ui.r, new Vec2(well.x + 20, well.y + 46));
            ui.r.ClearClip();
        }
    }

    /// Words for a piece of gear: its rank, what it gives and what it would add to a set.
    static class GearText
    {
        public static string Tag(GearInst inst) => Ranks.Name(inst.rank);

        public static string RowName(Game g, GearInst inst) => Ranks.Name(inst.rank) + "  " + g.Data.NameOf(inst.id) + (inst.level > 0 ? " +" + inst.level : "");

        static string StatLines(Dictionary<string, float> stats, float scale)
        {
            var parts = new List<string>();
            foreach (var info in Stats.All)
                if (stats.TryGetValue(info.key, out var v) && v != 0f) parts.Add(Stats.Describe(info.key, v * scale));
            return string.Join(", ", parts);
        }

        public static string Armor(Game g, GearInst inst)
        {
            var P = g.P;
            var def = g.Data.Item(inst.id);
            int slot = Array.IndexOf(PlayerState.ArmorSlots, def.slot);
            string s = def.name + (inst.level > 0 ? " +" + inst.level : "") + "\nRank " + Ranks.Name(inst.rank) + "   " + (slot >= 0 ? PlayerState.SlotNames[slot] : def.slot);
            string own = StatLines(def.stats, Ranks.Power[(int)inst.rank] * (1f + 0.08f * inst.level));
            if (own != "") s += "\n" + own;
            foreach (var line in Gear.AffixLines(inst)) s += "\n" + line;
            if (!string.IsNullOrEmpty(def.set) && g.Data.sets.TryGetValue(def.set, out var sd))
            {
                int have = P.SetCount(def.set);
                // what wearing this piece would make of the set (if it is not already worn)
                var inSlot = P.Worn(def.slot);
                bool worn = inSlot == inst;
                int would = worn ? have : have + (inSlot != null && g.Data.Item(inSlot.id).set == def.set ? 0 : 1);
                s += "\n\n" + sd.name + " (" + have + " of " + sd.pieces.Count + " worn" + (!worn && would != have ? ", " + would + " with this" : "") + ")";
                foreach (var b in sd.bonuses)
                    s += "\n" + (have >= b.pieces ? "* " : would >= b.pieces ? "> " : "- ") + b.pieces + ": " + b.desc + (have < b.pieces && would >= b.pieces ? "  (wearing this)" : "");
            }
            else if (def.desc != "") s += "\n\n" + def.desc;
            return s;
        }

        public static string Gun(Game g, GunInst inst)
        {
            var P = g.P;
            var def = g.Data.weapons[inst.id];
            var mods = new List<string>();
            if (inst.barrel) mods.Add("long barrel");
            if (inst.magazine) mods.Add("extended magazine");
            string s = def.name + (inst.level > 0 ? " +" + inst.level : "") + "\nRank " + Ranks.Name(inst.rank) + "   " + UiText.Cap(def.cls)
                + "\nDamage " + (int)Math.Round(P.GunDamage(inst)) + (def.pellets > 1 ? " x" + def.pellets : "") + "   " + UiText.F1(def.fireRate) + "/s   Mag " + P.MagCap(inst) + "   Range " + (int)(P.GunRange(inst) / 16f);
            if (mods.Count > 0) s += "\nMods: " + string.Join(", ", mods);
            foreach (var line in Gear.AffixLines(inst)) s += "\n" + line;
            s += "\n\n" + def.desc;
            return s;
        }

        public static string Melee(Game g, GearInst inst)
        {
            var def = g.Data.weapons[inst.id];
            string s = def.name + (inst.level > 0 ? " +" + inst.level : "") + "\nRank " + Ranks.Name(inst.rank) + "   Melee"
                + "\nDamage " + (int)Math.Round(g.P.MeleeDamage(inst)) + "   Reach " + UiText.F1(def.reach / 16f);
            foreach (var line in Gear.AffixLines(inst)) s += "\n" + line;
            s += "\n\n" + def.desc;
            return s;
        }
    }

    // ================================================================ pack

    /// Inventory: weapons, armor, items and the satchel in one list, with the
    /// actions for the selected entry on the right and the character as worn.
    public sealed class InventoryPanel : Panel
    {
        struct Entry
        {
            public string kind, id, slot;
            public int idx;
            public GearInst gear;
        }

        readonly ListState list = new ListState();
        readonly List<Entry> entries = new List<Entry>();
        readonly List<ListRow> rows = new List<ListRow>();
        Doll doll;

        public InventoryPanel() { name = "inventory"; }

        void Add(Entry e, string text, string icon, Rgba color)
        {
            entries.Add(e);
            rows.Add(new ListRow(text, icon, color));
        }

        void Gather()
        {
            var P = g.P;
            entries.Clear();
            rows.Clear();
            for (int i = 0; i < P.weapons.Count; i++)
            {
                var inst = P.weapons[i];
                string tag = P.equipped[0] == i ? "  [slot 1]" : P.equipped[1] == i ? "  [slot 2]" : "";
                Add(new Entry { kind = "gun", idx = i, gear = inst }, GearText.RowName(g, inst) + tag, inst.id, Ranks.InkColor(inst.rank));
            }
            for (int i = 0; i < P.melees.Count; i++)
            {
                var inst = P.melees[i];
                Add(new Entry { kind = "melee", idx = i, gear = inst, id = inst.id }, GearText.RowName(g, inst) + (P.meleeSel == i ? "  [in hand]" : ""), inst.id, Ranks.InkColor(inst.rank));
            }
            foreach (var slot in PlayerState.ArmorSlots)
            {
                var inst = P.Worn(slot);
                if (inst != null) Add(new Entry { kind = "worn", slot = slot, id = inst.id, gear = inst }, GearText.RowName(g, inst) + "  [worn]", inst.id, Ranks.InkColor(inst.rank));
            }
            // carried armor: best first
            var bag = new List<GearInst>(P.bag);
            bag.Sort((a, b) => a.rank != b.rank ? b.rank.CompareTo(a.rank) : string.CompareOrdinal(a.id, b.id));
            foreach (var inst in bag)
                Add(new Entry { kind = "bag", id = inst.id, gear = inst }, GearText.RowName(g, inst), inst.id, Ranks.InkColor(inst.rank));
            foreach (var id in UiText.SortedKeys(P.inv))
                Add(new Entry { kind = "item", id = id }, g.Data.NameOf(id) + "  x" + P.Count(id), id, g.Data.Rarity(id) != "common" ? g.Data.RarityColor(id).Darkened(0.45f) : Ink.Text);
            foreach (var id in UiText.SortedKeys(g.Satchel))
                Add(new Entry { kind = "satchel", id = id }, "(satchel)  " + g.Data.NameOf(id) + "  x" + g.Satchel[id], id, Ink.Muted);
        }

        /// A cursed item is never put on without the player seeing its price
        /// first; once they have agreed it is not asked again for that item.
        Action Cursed(GearInst inst, Action equip)
        {
            var curse = Gear.Curse(inst.curse);
            if (curse == null || inst.curseSeen) return equip;
            return () =>
            {
                g.OpenPanelObject(new MenuPanel
                {
                    title = "Cursed: " + curse.name, width = 260,
                    text = g.Data.NameOf(inst.id) + " is cursed.\n\n" + curse.desc + "\n\nThe curse stays with it until it is cleansed at the farm (" + g.Powers.CostText(Gear.CleanseCost(inst)) + "). Nothing else you wear is changed.",
                    buttons = new List<MenuButton>
                    {
                        new MenuButton("Wear it anyway", () => { inst.curseSeen = true; equip(); g.OpenPanelObject(new InventoryPanel()); }),
                        new MenuButton("Leave it", () => g.OpenPanelObject(new InventoryPanel())),
                    },
                });
            };
        }

        void CleanseButton(Gui ui, GearInst inst, ref float ax, float ay, ref Action after)
        {
            ReforgeButton(ui, inst, ref ax, ay, ref after);
            if (inst == null || inst.curse == "" || !g.AtFarm) return;
            const string label = "Cleanse";
            if (ui.Button(new RectF(NextX(ui, label, ref ax), ay, ui.TextButtonWidth(label), Gui.ButtonH), label))
                after = () => { if (!g.P.Cleanse(inst, out var why)) g.Toast(why); };
        }

        /// At home with a forge: roll the extra properties again (after asking, with the price shown).
        void ReforgeButton(Gui ui, GearInst inst, ref float ax, float ay, ref Action after)
        {
            // at home with a forge, or at a counter that reforges (the Archmage's Tower)
            var counter = g.AtFarm ? null : Services.Def(g, g.Counter);
            bool here = g.AtFarm ? g.W.buildings.Exists(b => b.type == "forge") : counter != null && counter.reforge > 0;
            if (inst == null || g.InRegion || inst.affixes.Count == 0 || !here) return;
            const string label = "Reforge";
            if (!ui.Button(new RectF(NextX(ui, label, ref ax), ay, ui.TextButtonWidth(label), Gui.ButtonH), label)) return;
            after = () => g.OpenPanelObject(new MenuPanel
            {
                title = "Reforge " + g.Data.NameOf(inst.id) + "?", width = 250,
                text = "Its extra properties are rolled again; the new ones replace the old, for better or worse. Its rank, upgrades, trait, curse and enchantment stay.\n\nCost: " + g.CostText(Gear.ReforgeCost(inst)) + (counter != null ? ", and the house's " + counter.reforge + " tallies" : "") + ".",
                buttons = new List<MenuButton>
                {
                    new MenuButton("Reforge it", () => { if (!g.P.Reforge(inst, out var why)) g.Toast(why); g.OpenPanelObject(new InventoryPanel()); }),
                    new MenuButton("Leave it", () => g.OpenPanelObject(new InventoryPanel())),
                },
            });
        }

        /// The sets whose bonuses are active, in a few words.
        string ActiveSets()
        {
            var P = g.P;
            var parts = new List<string>();
            foreach (var sd in g.Data.sets.Values)
            {
                int n = P.SetCount(sd.id);
                int best = 0;
                foreach (var b in sd.bonuses)
                    if (n >= b.pieces) best = Math.Max(best, b.pieces);
                if (best > 0) parts.Add(sd.name + " (" + n + ")");
            }
            return parts.Count > 0 ? string.Join(", ", parts) : "none";
        }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            if (doll == null) doll = new Doll(g, P.appearance, P.armor);
            doll.anim.look = P.appearance;
            doll.anim.armor = P.armor;
            Gather();
            var c = Open(ui, w, h, 420, 50 + 4 + 138 + 4 + Gui.ButtonH, "Pack");
            doll.Draw(ui, new RectF(c.x, c.y, 40, 50), Delta());

            var st = P.St;
            string xp = P.IsMax ? (P.masteryEarned >= Mastery.TotalRanks ? "Mastery complete" : "Mastery " + P.masteryXp + "/" + P.XpNeeded()) : "XP " + P.xp + "/" + P.XpNeeded();
            string stats = P.name + "   " + P.LevelText() + "   " + xp + "   Tallies " + P.tallies
                + "\nHealth " + (int)Math.Ceiling(P.hp) + "/" + (int)P.MaxHp() + "   Armor " + P.Defense() + "   Crit " + MathF.Round(st.CritChance * 100f) + "%   Luck +" + MathF.Round(st[Stat.Luck] * 100f) + "%"
                + "\nSets: " + ActiveSets() + "   Carried armor " + P.bag.Count + "/" + PlayerState.BagLimit;
            ui.Para(stats, c.x + 46, c.y + 6, 352, Ink.Text);

            float y = c.y + 54;
            var lr = new RectF(c.x, y, 196, 138);
            ui.List(lr, list, rows.Count, i => rows[i]);
            var dw = new RectF(c.x + 202, y, 198, 114);
            ui.Well(dw);
            float ax = dw.x, ay = dw.Bottom + 4;
            string detail = "Nothing here yet.";
            Action after = null;

            if (entries.Count > 0)
            {
                var e = entries[Mth.Clamp(list.sel, 0, entries.Count - 1)];
                switch (e.kind)
                {
                    case "gun":
                    {
                        var inst = P.weapons[e.idx];
                        detail = GearText.Gun(g, inst);
                        int idx = e.idx;
                        if (ui.Button(new RectF(NextX(ui, "Equip slot 1", ref ax), ay, ui.TextButtonWidth("Equip slot 1"), Gui.ButtonH), "Equip slot 1")) after = Cursed(inst, () => P.EquipGun(idx, 0));
                        if (ui.Button(new RectF(NextX(ui, "Equip slot 2", ref ax), ay, ui.TextButtonWidth("Equip slot 2"), Gui.ButtonH), "Equip slot 2")) after = Cursed(inst, () => P.EquipGun(idx, 1));
                        CleanseButton(ui, inst, ref ax, ay, ref after);
                        break;
                    }
                    case "melee":
                    {
                        detail = GearText.Melee(g, e.gear);
                        int idx = e.idx;
                        if (P.meleeSel != idx && ui.Button(new RectF(NextX(ui, "Take in hand", ref ax), ay, ui.TextButtonWidth("Take in hand"), Gui.ButtonH), "Take in hand")) after = Cursed(e.gear, () => { P.meleeSel = idx; g.Changed(); g.RequestSave(); });
                        CleanseButton(ui, e.gear, ref ax, ay, ref after);
                        break;
                    }
                    case "worn":
                    {
                        detail = GearText.Armor(g, e.gear);
                        string slot = e.slot;
                        if (ui.Button(new RectF(NextX(ui, "Take off", ref ax), ay, ui.TextButtonWidth("Take off"), Gui.ButtonH), "Take off")) after = () => P.UnequipArmor(slot);
                        CleanseButton(ui, e.gear, ref ax, ay, ref after);
                        break;
                    }
                    case "bag":
                    {
                        detail = GearText.Armor(g, e.gear) + "\n\nSells for " + Gear.Value(g.Data, e.gear) + " tallies";
                        var inst = e.gear;
                        if (ui.Button(new RectF(NextX(ui, "Wear", ref ax), ay, ui.TextButtonWidth("Wear"), Gui.ButtonH), "Wear")) after = Cursed(inst, () => P.EquipGear(inst));
                        CleanseButton(ui, inst, ref ax, ay, ref after);
                        break;
                    }
                    case "item":
                    {
                        var def = g.Data.Item(e.id);
                        detail = (def.name == "" ? e.id : def.name) + "\n" + UiText.Cap(def.type) + "\n\n" + def.desc + "\n\nSells for " + def.value + " tallies";
                        string id = e.id;
                        if (def.HasHeal)
                        {
                            if (ui.Button(new RectF(ax, ay, ui.TextButtonWidth("Use"), Gui.ButtonH), "Use")) after = () => P.UseItem(id);
                        }
                        break;
                    }
                    case "satchel":
                        detail = g.Data.NameOf(e.id) + "\n\nIn your satchel, not yet banked. Beating the floor's keeper, placing an anchor or going home through the gate makes it safe. If you fall, half is lost.";
                        break;
                }
            }
            ui.r.SetClip(new RectF(dw.x + 3, dw.y + 3, dw.w - 6, dw.h - 6));
            ui.Para(detail, dw.x + 6, dw.y + 5, (int)dw.w - 12, Ink.Text);
            ui.r.ClearClip();

            // the bottom row: the other pages of the pack, then close
            float by = y + 142, bx = c.x;
            string abil = P.choices > 0 ? "Abilities (" + P.choices + " to choose)" : "Abilities";
            if (ui.Button(new RectF(NextX(ui, abil, ref bx), by, ui.TextButtonWidth(abil), Gui.ButtonH), abil))
            {
                g.OpenPanelObject(new AbilitiesPanel());
                return;
            }
            if (P.IsMax)
            {
                string mas = Mastery.Unspent(P) > 0 ? "Mastery (" + Mastery.Unspent(P) + ")" : "Mastery";
                if (ui.Button(new RectF(NextX(ui, mas, ref bx), by, ui.TextButtonWidth(mas), Gui.ButtonH), mas))
                {
                    g.OpenPanelObject(new MasteryPanel());
                    return;
                }
            }
            if (ui.Button(new RectF(c.Right - 70, by, 70, Gui.ButtonH), "Close"))
            {
                g.ClosePanel();
                return;
            }
            if (after != null) after();
        }
    }

    // ================================================================ shop

    /// A shop with three tabs: buy, sell and weapon upgrades. Stock, prices
    /// and upgrade costs come from data/shop.json. The shipping bin reuses
    /// the sell tab.
    public sealed class ShopPanel : Panel
    {
        sealed class Entry
        {
            public string weapon, item, sell, up;
            public GearInst gear;
            public int n, price, idx;
            public int left = -1;           // how many the keeper has (-1: never runs out)
            public ShopEntry src;           // the shelf entry it was bought from
            public UpgradeCost cost;
        }

        readonly string npc, mode;
        public string tab = "buy";
        public string Mode => mode;
        readonly ListState list = new ListState();
        readonly List<Entry> entries = new List<Entry>();
        readonly List<ListRow> rows = new List<ListRow>();

        readonly ShopDef stock;

        /// `npc` names the shop in data/shop.json (Dee's is also her trust);
        /// `stock`, when given, is a shop made up on the spot (the pedlar's).
        public ShopPanel(string npc, string mode, ShopDef stock = null)
        {
            this.npc = npc;
            this.mode = mode;
            this.stock = stock;
            name = "shop";
            if (mode != "shop") tab = "sell";
        }

        ShopDef Def => stock ?? g.Data.shop[npc];
        bool HasTrust => g.Data.npcs.ContainsKey(npc) && g.W.npc.ContainsKey(npc);

        float Discount() => Economy.Discount(g, npc, Def);

        /// The shop as the economy knows it: a day's stall is a shop of its own each day.
        string ShopKey => stock != null ? npc + "@" + g.W.day : npc;
        bool Bin => mode != "shop";

        bool Owns(string weapon)
        {
            if (g.P.OwnsWeapon(weapon)) return true;
            foreach (var m in g.P.melees) if (m.id == weapon) return true;
            return false;
        }

        /// What the shop pays for one of an item: its value, raised by what the shop pays over for its type, and by half again when the market wants it today.
        /// At a counter it follows the economy (Economy.UnitSellPrice); the shipping bin pays the value, as it always has.
        public int SellPrice(string id)
        {
            if (!Bin) return Economy.UnitSellPrice(g, ShopKey, Def, id);
            var def = g.Data.Item(id);
            float k = Def.sellMult.TryGetValue(def.type, out var m) ? m : 1f;
            if (Def.wanted && id == Services.WantedToday(g)) k *= 1.5f;
            return Math.Max(1, Mth.RoundToInt(def.value * k));
        }

        /// What selling n of a thing comes to (each one past the market's fill fetches a little less).
        public int SaleValue(string id, int n) => Bin ? SellPrice(id) * n : Economy.SaleTotal(g, ShopKey, Def, id, n);

        /// How many of an entry the keeper has left (-1 for no limit).
        public int Left(int i) { Gather(); return i >= 0 && i < entries.Count ? entries[i].left : -1; }

        void Add(Entry e, string text)
        {
            entries.Add(e);
            string id = e.weapon ?? e.item ?? e.sell ?? (e.gear != null ? e.gear.id : e.up != null ? g.P.weapons[e.idx].id : "");
            rows.Add(new ListRow(text, id, Ink.Text));
        }

        void Gather()
        {
            var P = g.P;
            var sdef = Def;
            entries.Clear();
            rows.Clear();
            switch (tab)
            {
                case "buy":
                    foreach (var e in sdef.buy)
                    {
                        if (!Economy.Offered(g, ShopKey, e)) continue;
                        int price = Economy.BuyPrice(g, ShopKey, sdef, e);
                        string star = Economy.Exclusive(e) ? " *" : "";
                        if (!string.IsNullOrEmpty(e.weapon))
                        {
                            if (Owns(e.weapon)) continue;
                            Add(new Entry { weapon = e.weapon, price = price, src = e }, g.Data.weapons[e.weapon].name + star + "   " + price);
                        }
                        else
                        {
                            int left = Economy.Limited(sdef, e) ? Economy.Left(g, ShopKey, e) : -1;
                            string label = g.Data.NameOf(e.item) + (e.n > 1 ? " x" + e.n : "") + star;
                            Add(new Entry { item = e.item, n = e.n, price = price, left = left, src = e }, label + "   " + (left == 0 ? "sold out" : price + (left > 0 ? "  (" + left + ")" : "")));
                        }
                    }
                    break;
                case "sell":
                    foreach (var id in UiText.SortedKeys(P.inv))
                    {
                        var idef = g.Data.Item(id);
                        if (idef.value <= 0 || !sdef.Buys(id, idef.type)) continue;
                        int v = SellPrice(id);
                        string note = sdef.wanted && id == Services.WantedToday(g) ? "  (wanted)" : !Bin && Economy.Glutted(g, ShopKey, id) ? "  (plenty)" : "";
                        Add(new Entry { sell = id, price = v }, g.Data.NameOf(id) + "  x" + P.Count(id) + "   " + v + " each" + note);
                    }
                    if (sdef.sellGear) foreach (var inst in P.bag)
                    {
                        int v = Gear.Value(g.Data, inst);
                        Add(new Entry { gear = inst, price = v }, GearText.RowName(g, inst) + "   " + v);
                    }
                    break;
                case "upgrade":
                    for (int i = 0; i < P.weapons.Count && sdef.HasGunUpgrades; i++)
                    {
                        var inst = P.weapons[i];
                        string wname = g.Data.weapons[inst.id].name;
                        if (inst.level < sdef.damage.Count)
                        {
                            var c = sdef.damage[inst.level];
                            Add(new Entry { up = "damage", idx = i, cost = c }, wname + ": damage tier " + (inst.level + 1) + "   " + c.tallies);
                        }
                        if (!inst.barrel && sdef.barrel != null) Add(new Entry { up = "barrel", idx = i, cost = sdef.barrel }, wname + ": long barrel   " + sdef.barrel.tallies);
                        if (!inst.magazine && sdef.magazine != null) Add(new Entry { up = "magazine", idx = i, cost = sdef.magazine }, wname + ": extended magazine   " + sdef.magazine.tallies);
                    }
                    // melee weapons and worn armor: five steps each
                    if (!sdef.gearUpgrades) break;
                    var gear = new List<GearInst>(P.melees);
                    foreach (var slot in PlayerState.ArmorSlots)
                        if (P.Worn(slot) != null && slot != "accessory") gear.Add(P.Worn(slot));
                    foreach (var inst in gear)
                    {
                        if (inst.level >= Gear.MaxUpgrade) continue;
                        var c = Gear.UpgradeCost(g.Data, inst);
                        Add(new Entry { up = "gear", gear = inst, cost = c }, GearText.RowName(g, inst) + ": step " + (inst.level + 1) + "   " + c.tallies);
                    }
                    break;
            }
        }

        // ---- the same actions the buttons take, for tests and scripted input

        public int EntryCount { get { Gather(); return entries.Count; } }
        /// The row of a thing on the current tab (-1 if it is not there), for tests and scripted input.
        public int IndexOf(string id, int n = 1)
        {
            Gather();
            for (int i = 0; i < entries.Count; i++)
                if ((entries[i].item == id && entries[i].n == n) || entries[i].sell == id || entries[i].weapon == id) return i;
            return -1;
        }
        public int PriceAt(int i) { Gather(); return i >= 0 && i < entries.Count ? entries[i].price : -1; }
        public bool IsWeapon(int i) { Gather(); return entries[i].weapon != null; }
        public GearInst EntryGear(int i) { Gather(); return i >= 0 && i < entries.Count ? entries[i].gear : null; }

        public void SetTab(string t)
        {
            tab = t;
            list.sel = 0;
            list.scroll = 0;
        }

        public void Trade(int index, int which)
        {
            Gather();
            if (index < 0 || index >= entries.Count) return;
            list.sel = index;
            Do(entries[index], which);
        }

        string CanUpgrade(Entry e)
        {
            var c = e.cost;
            if (c.trust > 0 && (!HasTrust || g.TrustLevel(npc) < c.trust)) return "Needs trust level " + c.trust + " with " + (g.Data.npcs.TryGetValue(npc, out var nd) ? nd.name : "the keeper") + ". Talk with them each day and help with their requests.";
            if (g.P.tallies < c.tallies) return "Not enough tallies.";
            if (!g.P.HasAll(c.materials)) return "Missing materials.";
            return "";
        }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            var sdef = Def;
            bool shop = mode == "shop";
            Gather();
            var c = Open(ui, w, h, 400, 16 + 4 + (shop ? Gui.ButtonH + 4 : 0) + 122 + 4 + Gui.ButtonH, shop ? sdef.title : "Shipping bin");
            float y = c.y;
            ui.r.Icon("tallies", c.x, y);
            int disc = (int)Math.Round(Discount() * 100f);
            ui.Label("Tallies: " + P.tallies + (disc > 0 && shop ? "     Trust discount: " + disc + "%" : ""), c.x + 19, y + 4, Ink.Accent);
            y += 20;
            string nextTab = null;
            if (shop)
            {
                float tx = c.x;
                var tabs = new List<string> { "buy" };
                if (sdef.sells) tabs.Add("sell");
                if (sdef.HasUpgrades) tabs.Add("upgrade");
                foreach (var t in tabs)
                {
                    if (ui.Button(new RectF(tx, y, 56, Gui.ButtonH), UiText.Cap(t), true, false, t == tab ? "button_hover" : "button_disabled")) nextTab = t;
                    tx += 58;
                }
                y += Gui.ButtonH + 4;
            }
            var lr = new RectF(c.x, y, 200, 122);
            bool activated = ui.List(lr, list, rows.Count, i => rows[i]);
            var dw = new RectF(c.x + 206, y, 174, 100);
            ui.Well(dw);

            string detail;
            bool can1 = false, can2 = false;
            Entry sel = null;
            if (entries.Count == 0) detail = "Nothing to " + tab + " right now.";
            else
            {
                sel = entries[Mth.Clamp(list.sel, 0, entries.Count - 1)];
                can1 = true;
                can2 = true;
                if (sel.weapon != null)
                {
                    var def = g.Data.weapons[sel.weapon];
                    if (Gear.Kind(g.Data, sel.weapon) == "melee")
                        detail = def.name + "\n" + UiText.Cap(def.rarity) + " melee weapon\n\n" + def.desc + "\n\nDamage " + (int)def.damage + "\n\nPrice: " + sel.price + " tallies";
                    else detail = def.name + "\n" + UiText.Cap(def.rarity) + " " + def.cls + "\n\n" + def.desc
                        + "\n\nDamage " + (int)def.damage + " x" + def.pellets + "   Fire rate " + UiText.F1(def.fireRate) + "/s"
                        + "\nMagazine " + def.magazine + "   Range " + (int)(def.range / 16f)
                        + "\nUses: " + (def.ammo != "" ? g.Data.NameOf(def.ammo) : "no ammunition")
                        + "\n\nPrice: " + sel.price + " tallies";
                    can1 = P.tallies >= sel.price;
                }
                else if (sel.item != null)
                {
                    var def = g.Data.Item(sel.item);
                    detail = def.name + "\n\n" + def.desc + "\n\nYou have " + P.Total(sel.item) + ".\n\nPrice: " + sel.price + " tallies"
                        + (sel.left == 0 ? "\nSold out. More comes in each morning." : sel.left > 0 ? "\n" + sel.left + " on the shelf." : "")
                        + (sel.src != null && Economy.Exclusive(sel.src) ? "\nKept back for you." : "");
                    can1 = P.tallies >= sel.price && sel.left != 0;
                }
                else if (sel.gear != null && sel.up == "gear")
                {
                    bool melee = Gear.Kind(g.Data, sel.gear.id) == "melee";
                    string why = CanUpgrade(sel);
                    detail = g.Data.NameOf(sel.gear.id) + "   rank " + Ranks.Name(sel.gear.rank) + "\nStep " + sel.gear.level + " of " + Gear.MaxUpgrade
                        + "\n\n" + (melee ? "Rehang and rebalance: +15% damage each step." : "Reline and reinforce: +8% to everything the piece gives, each step.")
                        + "\n\nCost: " + sel.cost.tallies + " tallies" + (sel.cost.materials.Count > 0 ? ", " + g.CostText(sel.cost.materials) : "") + "\n\n" + why;
                    can1 = why == "";
                }
                else if (sel.gear != null)
                {
                    detail = GearText.Armor(g, sel.gear) + "\n\nSells for " + sel.price + " tallies.";
                    can2 = false;
                }
                else if (sel.sell != null)
                {
                    var def = g.Data.Item(sel.sell);
                    int all = SaleValue(sel.sell, P.Count(sel.sell));
                    detail = def.name + "\n\n" + def.desc + "\n\nYou carry " + P.Count(sel.sell) + ".\nSells for " + sel.price + " tallies each (" + all + " for all)."
                        + (!Bin && all < sel.price * P.Count(sel.sell) ? "\nThe market has plenty: the more you sell, the less each fetches. It eases overnight." : "");
                }
                else
                {
                    var inst = P.weapons[sel.idx];
                    string what = sel.up == "damage" ? "Rework the action: +20% damage per tier."
                        : sel.up == "barrel" ? "Long barrel: +25% range and a much tighter spread."
                        : "Extended magazine: +50% capacity.";
                    string why = CanUpgrade(sel);
                    detail = g.Data.weapons[inst.id].name + "\n\n" + what + "\n\nCost: " + sel.cost.tallies + " tallies"
                        + (sel.cost.materials.Count > 0 ? ", " + g.CostText(sel.cost.materials) : "") + "\n\n" + why;
                    can1 = why == "";
                }
            }
            ui.r.SetClip(new RectF(dw.x + 3, dw.y + 3, dw.w - 6, dw.h - 6));
            ui.Para(detail, dw.x + 6, dw.y + 5, (int)dw.w - 12, Ink.Text);
            ui.r.ClearClip();

            string a1 = tab == "buy" ? "Buy" : tab == "sell" ? "Sell one" : "Upgrade";
            float ax = dw.x, ay = dw.Bottom + 4;
            int which = 0;
            if (ui.Button(new RectF(NextX(ui, a1, ref ax), ay, ui.TextButtonWidth(a1), Gui.ButtonH), a1, can1)) which = 1;
            if (tab == "sell" && ui.Button(new RectF(ax, ay, ui.TextButtonWidth("Sell all"), Gui.ButtonH), "Sell all", can2)) which = 2;
            if (activated && sel != null) which = 1;
            if (CloseButton(ui, c, lr.Bottom + 4)) return;
            if (nextTab != null) SetTab(nextTab);
            else if (which != 0 && sel != null) Do(sel, which);
        }

        void Do(Entry e, int which)
        {
            var P = g.P;
            if (e.weapon != null || e.item != null)
            {
                if (P.tallies < e.price || e.left == 0)
                {
                    g.Sfx("empty");
                    if (e.left == 0) g.Toast("Sold out. More comes in each morning.");
                    return;
                }
                P.tallies -= e.price;
                if (e.left > 0 && e.src != null) Economy.Bought(g, ShopKey, e.src);
                if (!Bin) Economy.Custom(g, npc, e.price);
                if (e.weapon != null)
                {
                    P.AddWeapon(e.weapon);
                    bool melee = Gear.Kind(g.Data, e.weapon) == "melee";
                    g.Toast(g.Data.weapons[e.weapon].name + " bought. " + (melee ? "Equip it from your inventory." : "It is in your second slot: press 2 or " + g.Label(Act.Swap) + "."));
                }
                else P.AddItem(e.item, e.n);
                if (npc == "dee") g.SetFlag("bought_from_dee");
                g.RequestSave();
                g.Sfx("coin");
            }
            else if (e.gear != null && e.up == "gear")
            {
                if (CanUpgrade(e) != "")
                {
                    g.Sfx("empty");
                    return;
                }
                P.tallies -= e.cost.tallies;
                P.Pay(e.cost.materials);
                Economy.Custom(g, npc, e.cost.tallies);
                e.gear.level++;
                if (npc == "dee") g.SetFlag("bought_from_dee");
                g.Sfx("clean");
                g.RequestSave();
            }
            else if (e.gear != null)
            {
                if (P.SellGear(e.gear) <= 0) return;
                g.Sfx("coin");
            }
            else if (e.sell != null)
            {
                int n = which == 1 ? 1 : P.Count(e.sell);
                int total = SaleValue(e.sell, n);
                if (n <= 0 || !P.RemoveItem(e.sell, n)) return;
                P.tallies += total;
                if (!Bin) Economy.Sold(g, ShopKey, e.sell, n);
                g.Sfx("coin");
            }
            else if (e.up != null)
            {
                if (CanUpgrade(e) != "")
                {
                    g.Sfx("empty");
                    return;
                }
                P.tallies -= e.cost.tallies;
                P.Pay(e.cost.materials);
                Economy.Custom(g, npc, e.cost.tallies);
                var inst = P.weapons[e.idx];
                if (e.up == "damage") inst.level++;
                else if (e.up == "barrel") inst.barrel = true;
                else inst.magazine = true;
                if (npc == "dee") g.SetFlag("bought_from_dee");
                g.RequestSave();
                g.Sfx("clean");
            }
            g.Changed();
        }
    }

    // ================================================================ talk

    /// Conversation with an NPC. Lines, the daily trust gain and the
    /// personal request all come from the NPC's entry in data/npcs.json.
    public sealed class DialoguePanel : Panel
    {
        readonly Npc npc;
        string line;
        Doll doll;
        /// What they have just said.
        public string Line => line ?? "";

        public DialoguePanel(Npc npc)
        {
            this.npc = npc;
            name = "dialogue";
        }

        void Say(string text) { line = "\"" + text + "\""; }

        void Begin()
        {
            var def = npc.def;
            if (def.where != "farm")
            {
                // townsfolk: their first words on meeting, then their off-duty talk or a greeting for the hour
                var mem = g.NpcMemory(npc.npcId);
                if (mem.points == 0 && mem.talkedDay == 0 && def.talk.TryGetValue(0, out var first) && first.Count > 0) Say(first[0]);
                else if (npc.activity != "work" && def.rest.Count > 0) Say(def.rest[g.W.day % def.rest.Count]);
                else Say(g.Hour() < 12f ? "Morning." : g.Hour() < 18f ? "Afternoon." : "Evening.");
                return;
            }
            if (def.bossDead != "" && g.Flag("boss_harrow_dead") && !g.Flag("dee_boss_line"))
            {
                g.SetFlag("dee_boss_line");
                Say(def.bossDead);
            }
            else if (npc.activity == "rest" && def.rest.Count > 0) Say(def.rest[g.W.day % def.rest.Count]);
            else Say("What'll it be?");
        }

        public override void Build(Gui ui, int w, int h)
        {
            var def = npc.def;
            var P = g.P;
            var state = g.NpcMemory(npc.npcId);
            if (line == null) Begin();
            if (doll == null) doll = new Doll(g, def.appearance, null);

            var options = new List<string> { "Talk" };
            bool farm = def.where == "farm";
            if (farm)
            {
                bool open = npc.ShopOpen();
                options.Add(open ? "Trade" : "Trade (the stall is open 8:00 to 18:00)");
            }
            else if (npc.KeepsCounter()) options.Add("See what's on offer");
            int need = 0;
            def.questNeed.TryGetValue("scrap", out need);
            bool asks = !string.IsNullOrEmpty(def.questOffer);
            if (asks && state.quest == 0) options.Add("Need a hand with anything?");
            else if (asks && state.quest == 1) options.Add("About that scrap (" + P.Total("scrap") + " of " + need + ")");
            else if (state.step < def.chain.Count)
            {
                var st = def.chain[state.step];
                if (!state.stepActive && g.TrustLevel(npc.npcId) >= st.trust && (st.after == "" || g.Flag(st.after))) options.Add(st.ask != "" ? st.ask : "Anything else I can do?");
                else if (state.stepActive) options.Add("About what you asked for" + StepProgress(st));
            }
            options.Add(Economy.GaveToday(g, npc.npcId) ? "Give a gift (given today)" : "Give a gift");
            options.Add("Goodbye");

            int textH = Math.Max(38, ui.ParaHeight(line, 228));
            int topH = Math.Max(50, textH + 3 + 9);
            var c = Open(ui, w, h, 300, topH + 4 + options.Count * (Gui.ButtonH + 2) - 2, def.name + ", " + def.role.ToLowerInvariant());
            doll.Draw(ui, new RectF(c.x, c.y, 40, 50), Delta());
            ui.Para(line, c.x + 46, c.y + 1, 228, Ink.Text);
            ui.Label("Trust " + g.TrustLevel(npc.npcId) + " of " + Math.Max(1, def.trustThresholds.Count - 1), c.x + 46, c.y + textH + 3, Ink.Muted);

            float y = c.y + topH + 4;
            string picked = null;
            foreach (var o in options)
            {
                if (ui.Button(new RectF(c.x, y, c.w, Gui.ButtonH), o, true, true)) picked = o;
                y += Gui.ButtonH + 2;
            }
            if (picked == null) return;
            if (picked == "Talk") Talk();
            else if (picked == "Trade") g.OpenShop(npc.npcId, "shop");
            else if (picked == "See what's on offer") { g.ClosePanel(); Services.Open(g, def.keeps, Services.TitleOf(def.keeps), npc); }
            else if (picked.StartsWith("Trade")) Say("Shop's shut. Come by the stall in the morning.");
            else if (picked.StartsWith("Need a hand")) QuestOffer();
            else if (picked.StartsWith("About that")) TurnIn();
            else if (picked.StartsWith("Anything else") || (state.step < def.chain.Count && picked == def.chain[state.step].ask)) StepOffer();
            else if (picked.StartsWith("About what you asked")) StepTurnIn();
            else if (picked.StartsWith("Give a gift")) g.OpenPanelObject(new GiftPanel(npc));
            else g.ClosePanel();
        }

        public void QuestOffer()
        {
            g.NpcMemory(npc.npcId).quest = 1;
            Say(npc.def.questOffer);
        }

        public void Talk()
        {
            string id = npc.npcId;
            var state = g.NpcMemory(id);
            int lvl = g.TrustLevel(id);
            if (!npc.def.talk.TryGetValue(lvl, out var lines) || lines.Count == 0)
            {
                Say("...");
                return;
            }
            string text = lines[(state.points + g.W.day) % lines.Count];
            if (state.talkedDay != g.W.day)
            {
                state.talkedDay = g.W.day;
                g.AddTrust(id, 1);
            }
            Say(text);
        }

        string StepProgress(NpcStep st)
        {
            var parts = new List<string>();
            foreach (var kv in st.need) parts.Add(g.Data.NameOf(kv.Key) + " " + Math.Min(g.P.Total(kv.Key), kv.Value) + "/" + kv.Value);
            if (st.needFlag != "") parts.Add(g.Flag(st.needFlag) ? "done the deed" : "a deed to do");
            foreach (var kv in st.needFlags) parts.Add(kv.Value + (g.Flag(kv.Key) ? ": done" : ": not yet"));
            return parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : "";
        }

        /// The next request of the chain: offered once, then remembered as accepted.
        public void StepOffer()
        {
            var state = g.NpcMemory(npc.npcId);
            if (state.step >= npc.def.chain.Count) return;
            var st = npc.def.chain[state.step];
            if (g.TrustLevel(npc.npcId) < st.trust) { Say("Not yet. Get to know me a little first."); return; }
            state.stepActive = true;
            if (st.offerFlag != "") g.SetFlag(st.offerFlag);
            Say(st.offer);
            g.RequestSave();
        }

        /// Hand in what the request needs. Nothing is taken unless all of it is there.
        public void StepTurnIn()
        {
            var state = g.NpcMemory(npc.npcId);
            if (!state.stepActive || state.step >= npc.def.chain.Count) return;
            var st = npc.def.chain[state.step];
            if (!st.DeedsDone(g) || !g.P.HasAll(st.need)) { Say(st.remind + StepProgress(st)); return; }
            g.P.Pay(st.need);
            state.stepActive = false;
            state.step++;
            g.P.tallies += st.rewardTallies;
            g.AddTrust(npc.npcId, st.rewardTrust);
            if (st.flag != "")
            {
                g.SetFlag(st.flag);
                foreach (var b in g.Data.buildables.Values)
                    if (b.flag == st.flag) g.Toast("You can build the " + b.name.ToLowerInvariant() + " now (build mode, " + g.Label(Act.Build) + ").");
            }
            g.Sfx("coin");
            g.Changed();
            g.RequestSave();
            Say(st.done);
        }

        public void TurnIn()
        {
            var def = npc.def;
            if (g.P.Pay(def.questNeed))
            {
                g.NpcMemory(npc.npcId).quest = 2;
                g.P.tallies += def.questRewardTallies;
                g.AddTrust(npc.npcId, def.questRewardTrust);
                g.P.AddXp(25);
                g.Sfx("coin");
                g.Changed();
                Say(def.questDone);
            }
            else Say(def.questRemind);
        }
    }

    // ================================================================ workbench

    /// The workbench. Recipes come from data/recipes.json and draw their
    /// inputs from the pack and from settlement storage.
    public sealed class CraftPanel : Panel
    {
        readonly ListState list = new ListState();
        List<RecipeDef> recipes;
        readonly string station, title;
        readonly int fee;           // tallies a craft, at a bench in town that is not your own

        public CraftPanel(string station = "workbench", int fee = 0)
        {
            this.station = station;
            this.fee = Math.Max(0, fee);
            title = station == "forge" ? "The Forge" : station == "alchemy" ? "The Alchemist's Bench" : "Workbench";
            name = station == "forge" ? "forge" : station == "alchemy" ? "alchemy" : "craft";
        }

        public bool CraftById(string id)
        {
            foreach (var r in g.Data.recipes)
                if (r.id == id && r.station == station)
                {
                    int before = g.Version;
                    Craft(r);
                    return g.Version != before;
                }
            return false;
        }

        string Blocked(RecipeDef r)
        {
            if (r.outId == "_tool_tier" && g.P.toolTier >= r.outN) return "You already have these.";
            if (r.outId == "_anchor" && g.P.anchors >= PlayerState.MaxAnchors) return "You can carry " + PlayerState.MaxAnchors + " anchor stakes.";
            if (r.needFlag != "" && !g.Flag(r.needFlag)) return "Not yet: the keeper whose material this needs is still standing.";
            if (fee > 0 && g.P.tallies < fee) return "The use of the bench is " + fee + " tallies.";
            return "";
        }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            if (recipes == null)
            {
                recipes = new List<RecipeDef>();
                foreach (var r in g.Data.recipes)
                    if (r.station == station && (r.needFlag == "" || g.Flag(r.needFlag))) recipes.Add(r);
            }
            var c = Open(ui, w, h, 390, 140 + 4 + Gui.ButtonH, title);
            var lr = new RectF(c.x, c.y, 196, 140);
            bool activated = ui.List(lr, list, recipes.Count, i =>
            {
                var r = recipes[i];
                string icon = r.outId == "_tool_tier" ? "tool_tier" : r.outId == "_anchor" ? "anchor" : r.outId;
                bool ok = P.HasAll(r.inputs) && Blocked(r) == "";
                return new ListRow(r.name, icon, ok ? Ink.Text : Ink.Muted);
            });
            var dw = new RectF(c.x + 202, c.y, 168, 118);
            ui.Well(dw);
            bool craft = false;
            RecipeDef sel = null;
            if (recipes.Count > 0)
            {
                sel = recipes[Mth.Clamp(list.sel, 0, recipes.Count - 1)];
                var lines = new List<string> { sel.name, "", "Needs:" };
                foreach (var kv in sel.inputs) lines.Add("   " + g.Data.NameOf(kv.Key) + "   " + P.Total(kv.Key) + " / " + kv.Value);
                string blocked = Blocked(sel);
                if (sel.outId == "_tool_tier") lines.Add("\nCopper heads for your tools. Trees, rocks and veins break in half the hits.");
                else if (sel.outId == "_anchor") lines.Add("\nOne anchor stake. You carry " + P.anchors + " of " + PlayerState.MaxAnchors + ".");
                else if (g.Data.weapons.TryGetValue(sel.outId, out var fw))
                {
                    lines.Add("\nForges " + fw.name + (sel.rank != "" ? " at rank " + sel.rank : "") + ". " + fw.desc);
                    if (fw.passive != "") lines.Add(fw.passive);
                }
                else
                {
                    lines.Add("\nMakes " + sel.outN + (sel.rank != "" ? ", rank " + sel.rank : "") + ". " + g.Data.Item(sel.outId).desc);
                    lines.Add("You have " + P.Total(sel.outId) + ".");
                }
                if (fee > 0) lines.Add("Use of the bench: " + fee + " tallies.");
                if (blocked != "") lines.Add("\n" + blocked);
                ui.r.SetClip(new RectF(dw.x + 3, dw.y + 3, dw.w - 6, dw.h - 6));
                ui.Para(string.Join("\n", lines), dw.x + 6, dw.y + 5, (int)dw.w - 12, Ink.Text);
                ui.r.ClearClip();
                bool can = P.HasAll(sel.inputs) && blocked == "";
                craft = ui.Button(new RectF(dw.x, dw.Bottom + 4, dw.w, Gui.ButtonH), "Craft", can) || (activated && can);
                if (activated && !can) g.Sfx("empty");
            }
            if (CloseButton(ui, c, lr.Bottom + 4)) return;
            if (craft && sel != null) Craft(sel);
        }

        void Craft(RecipeDef r)
        {
            var P = g.P;
            if (Blocked(r) != "" || !P.Pay(r.inputs))
            {
                g.Sfx("empty");
                return;
            }
            P.tallies -= fee;
            if (r.outId == "_tool_tier") P.toolTier = r.outN;
            else if (r.outId == "_anchor") P.anchors++;
            else if (r.rank != "" && Gear.Kind(g.Data, r.outId) != "")
            {
                // gear made to a rank: forged weapons, crafted armor
                for (int i = 0; i < r.outN; i++) P.AddGear(P.NewGear(r.outId, Ranks.Parse(r.rank, Rank.D)));
                g.Toast(r.name + ": rank " + r.rank + ". It is in your pack.");
                g.RequestSave();
            }
            else P.AddItem(r.outId, r.outN);
            P.AddXp(2);
            g.Sfx("build");
            g.Changed();
        }
    }

    // ================================================================ storage

    /// Settlement storage. Shared: every chest opens the same store, and
    /// the workbench and build mode draw from it too.
    public sealed class StoragePanel : Panel
    {
        readonly ListState pack = new ListState(), store = new ListState();

        public StoragePanel() { name = "storage"; }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            var W = g.W;
            var packIds = UiText.SortedKeys(P.inv);
            var storeIds = UiText.SortedKeys(W.storage);
            const string note = "Storage is shared between all chests. Crafting and building use what is stored here.";
            int nh = ui.ParaHeight(note, 370);
            var c = Open(ui, w, h, 394, nh + 4 + 11 + 122 + 4 + Gui.ButtonH + 4 + Gui.ButtonH, "Storage");
            float y = c.y;
            ui.Para(note, c.x, y, 370, Ink.Muted);
            y += nh + 4;
            ui.Label("Your pack", c.x, y);
            ui.Label("In storage", c.x + 190, y);
            y += 11;
            int act = 0;
            if (ui.List(new RectF(c.x, y, 184, 122), pack, packIds.Count, i => new ListRow(g.Data.NameOf(packIds[i]) + "  x" + P.Count(packIds[i]), packIds[i], Ink.Text))) act = 1;
            if (ui.List(new RectF(c.x + 190, y, 184, 122), store, storeIds.Count, i => new ListRow(g.Data.NameOf(storeIds[i]) + "  x" + W.Stored(storeIds[i]), storeIds[i], Ink.Text))) act = 2;
            y += 126;
            string[] labels = { "Store selected", "Take selected", "Store all materials and produce" };
            float total = -3;
            foreach (var l in labels) total += ui.TextButtonWidth(l) + 3;
            float x = MathF.Round(c.x + (c.w - total) * 0.5f);
            for (int i = 0; i < labels.Length; i++)
            {
                int bw = ui.TextButtonWidth(labels[i]);
                if (ui.Button(new RectF(x, y, bw, Gui.ButtonH), labels[i])) act = i + 1;
                x += bw + 3;
            }
            y += Gui.ButtonH + 4;
            if (CloseButton(ui, c, y)) return;

            if (act == 1 && packIds.Count > 0)
            {
                string id = packIds[Mth.Clamp(pack.sel, 0, packIds.Count - 1)];
                int n = P.Count(id);
                P.RemoveItem(id, n);
                W.storage[id] = W.Stored(id) + n;
                g.Sfx("build");
            }
            else if (act == 2 && storeIds.Count > 0)
            {
                string id = storeIds[Mth.Clamp(store.sel, 0, storeIds.Count - 1)];
                int n = W.Stored(id);
                W.storage.Remove(id);
                P.AddItem(id, n);
                g.Sfx("pickup");
            }
            else if (act == 3)
            {
                foreach (var id in packIds)
                {
                    string type = g.Data.Item(id).type;
                    if (type != "material" && type != "produce") continue;
                    int n = P.Count(id);
                    P.RemoveItem(id, n);
                    W.storage[id] = W.Stored(id) + n;
                }
                g.Sfx("build");
            }
            if (act != 0) g.Changed();
        }
    }
}
