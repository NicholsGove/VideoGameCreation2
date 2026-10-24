// Saved builds: a named snapshot of a loadout that can be put back on.
//
// A build remembers items by their uid (stable for the life of the save),
// never by position, and classes, elements, relics and the fusion by their
// ids. Applying one checks everything first: an item that is gone, a class
// the player does not hold, an element not yet attuned. Whatever is missing
// is named and skipped; the rest of the build is still put on, and nothing
// the player owns is ever removed or replaced by something else.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class BuildPreset
    {
        public const int Slots = 4;

        public string name = "Build";
        public int melee = -1;
        public int[] guns = { -1, -1 };
        public readonly Dictionary<string, int> worn = new Dictionary<string, int>();       // armor slot -> uid
        public string[] abilities = { "", "", "" };
        public string activeClass = "";
        public readonly Dictionary<string, string> elements = new Dictionary<string, string>();
        public readonly Dictionary<string, string> relics = new Dictionary<string, string>();
        public string fusion = "";

        /// What the player has on now.
        public static BuildPreset Capture(Game g, string name)
        {
            var P = g.P;
            var b = new BuildPreset { name = name };
            if (P.Melee != null) b.melee = P.Melee.uid;
            for (int s = 0; s < 2; s++)
            {
                var gun = P.Gun(s);
                b.guns[s] = gun != null ? gun.uid : -1;
            }
            foreach (var slot in PlayerState.ArmorSlots)
            {
                var w = P.Worn(slot);
                if (w != null) b.worn[slot] = w.uid;
            }
            for (int i = 0; i < b.abilities.Length && i < P.abilitySlots.Length; i++) b.abilities[i] = P.abilitySlots[i];
            var S = P.powers;
            b.activeClass = S.ActiveClass;
            foreach (var kv in S.element) b.elements[kv.Key] = kv.Value;
            foreach (var kv in S.relicOn) b.relics[kv.Key] = kv.Value;
            b.fusion = S.fusion;
            return b;
        }

        /// Put the build on. Returns what could not be (empty when all of it was).
        public List<string> Apply(Game g)
        {
            var P = g.P;
            var S = P.powers;
            var missing = new List<string>();
            // weapons
            if (melee >= 0)
            {
                int i = P.melees.FindIndex(m => m.uid == melee);
                if (i >= 0) P.meleeSel = i;
                else missing.Add("its melee weapon is no longer in the pack");
            }
            for (int s = 0; s < 2; s++)
            {
                if (guns[s] < 0) continue;
                int i = P.weapons.FindIndex(w => w.uid == guns[s]);
                if (i >= 0) P.EquipGun(i, s);
                else missing.Add("its gun for slot " + (s + 1) + " is gone");
            }
            // armor: only what can be found is put on; a missing piece leaves that slot as it is
            foreach (var kv in worn)
            {
                if (P.Worn(kv.Key) != null && P.Worn(kv.Key).uid == kv.Value) continue;
                var inst = P.bag.Find(x => x.uid == kv.Value);
                if (inst != null) P.EquipGear(inst);
                else missing.Add("its " + kv.Key + " piece is gone");
            }
            // abilities on their keys, if still learned
            for (int i = 0; i < abilities.Length && i < P.abilitySlots.Length; i++)
            {
                string a = abilities[i];
                if (a == "" || P.Has(a)) P.abilitySlots[i] = a;
                else missing.Add("the ability " + (g.Data.abilities.TryGetValue(a, out var ad) ? ad.name : a) + " is not learned");
            }
            // class, elements, relics, fusion
            if (activeClass != "" && S.awakened)
            {
                if (S.Has(activeClass)) g.Powers.SetActive(activeClass);
                else missing.Add("the " + activeClass + " class is not yours");
            }
            foreach (var kv in elements)
            {
                if (!S.Has(kv.Key)) continue;
                if (kv.Value == S.Element(kv.Key)) continue;
                var ed = g.Data.powers.elements.TryGetValue(kv.Value, out var e) ? e : null;
                if (ed != null && (ed.isBase || S.attuned.Contains(kv.Value)) && !g.InRegion) S.element[kv.Key] = kv.Value;
                else if (g.InRegion) missing.Add("elements are changed at the farm");
                else missing.Add("the element " + kv.Value + " is not attuned");
            }
            foreach (var kv in relics)
            {
                if (S.RelicOn(kv.Key) == kv.Value) continue;
                if (!g.Powers.EquipRelic(kv.Value)) missing.Add("the relic " + (g.Data.powers.relics.TryGetValue(kv.Value, out var rd) ? rd.name : kv.Value) + " cannot be worn");
            }
            if (fusion != "" && S.fusion != fusion && !g.Powers.SetFusion(fusion)) missing.Add("its fusion is not open");
            g.Changed();
            g.RequestSave();
            return missing;
        }

        public JObj ToJson()
        {
            var w = new JObj();
            foreach (var kv in worn) w[kv.Key] = kv.Value;
            var e = new JObj();
            foreach (var kv in elements) e[kv.Key] = kv.Value;
            var r = new JObj();
            foreach (var kv in relics) r[kv.Key] = kv.Value;
            return new JObj
            {
                { "name", name }, { "melee", melee }, { "guns", new JArr { guns[0], guns[1] } }, { "worn", w },
                { "abilities", Save.Strings(new List<string>(abilities)) }, { "class", activeClass }, { "elements", e }, { "relics", r }, { "fusion", fusion },
            };
        }

        public static BuildPreset FromJson(JObj o)
        {
            var b = new BuildPreset();
            if (o == null) return b;
            b.name = o.Str("name", "Build");
            b.melee = o.Int("melee", -1);
            var gs = o.Arr("guns");
            if (gs != null && gs.Count == 2) { b.guns[0] = gs.Int(0); b.guns[1] = gs.Int(1); }
            var w = o.Obj("worn");
            if (w != null) foreach (var kv in w) b.worn[kv.Key] = w.Int(kv.Key);
            var ab = Save.StringList(o.Arr("abilities"));
            for (int i = 0; i < ab.Count && i < b.abilities.Length; i++) b.abilities[i] = ab[i];
            b.activeClass = o.Str("class");
            var e = o.Obj("elements");
            if (e != null) foreach (var kv in e) b.elements[kv.Key] = e.Str(kv.Key);
            var r = o.Obj("relics");
            if (r != null) foreach (var kv in r) b.relics[kv.Key] = r.Str(kv.Key);
            b.fusion = o.Str("fusion");
            return b;
        }
    }

    /// Saving and putting on builds: four slots, each named.
    public sealed class BuildsPanel : Panel
    {
        string note = "";
        int renaming = -1;
        string draft = "";

        public BuildsPanel() { name = "builds"; }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            var r = ui.r;
            var c = Open(ui, w, h, 320, BuildPreset.Slots * 34 + 30 + Gui.ButtonH, "Saved builds");
            float y = c.y;
            for (int i = 0; i < BuildPreset.Slots; i++)
            {
                var b = i < P.builds.Count ? P.builds[i] : null;
                var row = new RectF(c.x, y, c.w, 30);
                ui.Well(row);
                if (renaming == i)
                {
                    ui.TextField(new RectF(row.x + 4, row.y + 8, 150, 14), ref draft, 20);
                    if (ui.Button(new RectF(row.Right - 50, row.y + 8, 46, 14), "Done"))
                    {
                        if (b != null && draft.Trim() != "") b.name = draft.Trim();
                        renaming = -1;
                        g.RequestSave();
                    }
                }
                else
                {
                    r.Text(b != null ? b.name : "Empty slot " + (i + 1), row.x + 6, row.y + 4, b != null ? Ink.Text : Ink.Muted, true);
                    if (b != null) r.Text(Summary(b), row.x + 6, row.y + 16, Ink.Muted, false);
                    float bx = row.Right - 4;
                    if (ui.Button(new RectF(bx -= 40, row.y + 8, 38, 14), "Save"))
                    {
                        var nb = BuildPreset.Capture(g, b != null ? b.name : "Build " + (i + 1));
                        while (P.builds.Count <= i) P.builds.Add(null);
                        P.builds[i] = nb;
                        note = "Saved: " + nb.name + ".";
                        g.RequestSave();
                    }
                    if (b != null)
                    {
                        if (ui.Button(new RectF(bx -= 42, row.y + 8, 40, 14), "Wear"))
                        {
                            var missing = b.Apply(g);
                            note = missing.Count == 0 ? b.name + " is on." : b.name + " is on, except: " + string.Join("; ", missing) + ".";
                        }
                        if (ui.Button(new RectF(bx -= 42, row.y + 8, 40, 14), "Name")) { renaming = i; draft = b.name; }
                        if (ui.Button(new RectF(bx -= 42, row.y + 8, 40, 14), "Clear")) { P.builds[i] = null; g.RequestSave(); }
                    }
                }
                y += 34;
            }
            ui.Para(note != "" ? note : "A build keeps your weapons, armor, ability keys, class, elements, relics and fusion. Anything missing is named and skipped, never replaced.", c.x, y, (int)c.w, Ink.Muted);
            CloseButton(ui, c, c.Bottom - Gui.ButtonH);
        }

        string Summary(BuildPreset b)
        {
            var parts = new List<string>();
            if (b.activeClass != "" && g.Data.powers.classes.TryGetValue(b.activeClass, out var cd)) parts.Add(cd.name);
            if (b.melee >= 0)
            {
                var m = g.P.melees.Find(x => x.uid == b.melee);
                if (m != null) parts.Add(g.Data.NameOf(m.id));
            }
            parts.Add(b.worn.Count + " armor");
            return string.Join(", ", parts);
        }
    }
}
