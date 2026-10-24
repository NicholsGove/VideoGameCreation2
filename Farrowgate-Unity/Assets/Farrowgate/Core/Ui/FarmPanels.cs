// The farm's workrooms: the enchanting table, the Bestiary (read anywhere,
// researched at the desk) and the trophy case. Every number shown is read
// from the player's own record; none of these keep counts of their own.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// Laying an enchantment: pick a piece, pick an enchantment that fits it.
    public sealed class EnchanterPanel : Panel
    {
        readonly ListState items = new ListState(), runes = new ListState();
        readonly List<GearInst> gear = new List<GearInst>();
        readonly List<EnchantDef> fits = new List<EnchantDef>();

        public EnchanterPanel() { name = "enchanter"; }

        void Gather()
        {
            var P = g.P;
            gear.Clear();
            gear.AddRange(P.weapons);
            gear.AddRange(P.melees);
            foreach (var s in PlayerState.ArmorSlots) if (P.Worn(s) != null) gear.Add(P.Worn(s));
            gear.AddRange(P.bag);
        }

        public override void Build(Gui ui, int w, int h)
        {
            Gather();
            var c = Open(ui, w, h, 420, 150 + 4 + Gui.ButtonH, "Enchanting table");
            var lr = new RectF(c.x, c.y, 150, 150);
            ui.List(lr, items, gear.Count, i => new ListRow(GearText.RowName(g, gear[i]) + (gear[i].enchant != "" ? " *" : ""), gear[i].id, Ranks.InkColor(gear[i].rank)));
            var inst = gear.Count > 0 ? gear[Mth.Clamp(items.sel, 0, gear.Count - 1)] : null;
            fits.Clear();
            if (inst != null)
                foreach (var e in g.Data.enchants.Values)
                    if (Enchants.Fits(g, inst, e.id, out _) || inst.enchant == e.id) fits.Add(e);
            var rr = new RectF(c.x + 156, c.y, 110, 150);
            ui.List(rr, runes, fits.Count, i => new ListRow(fits[i].name, "", inst != null && inst.enchant == fits[i].id ? Ink.Gold : Ink.Text));
            var dw = new RectF(c.x + 272, c.y, 128, 150);
            ui.Well(dw);
            string detail = "Nothing to enchant.";
            EnchantDef pick = fits.Count > 0 ? fits[Mth.Clamp(runes.sel, 0, fits.Count - 1)] : null;
            if (inst != null)
            {
                var cur = Enchants.Def(g, inst.enchant);
                detail = g.Data.NameOf(inst.id) + "\nNow: " + (cur != null ? cur.name : "no enchantment");
                if (pick != null) detail += "\n\n" + pick.name + "\n" + pick.desc + "\n\nCost: " + g.CostText(pick.cost) + (cur != null && cur != pick ? "\n\nIt replaces " + cur.name + "." : "");
            }
            ui.r.SetClip(dw.Grow(-3));
            ui.Para(detail, dw.x + 5, dw.y + 4, (int)dw.w - 10, Ink.Text);
            ui.r.ClearClip();
            float by = c.y + 154;
            if (inst != null && pick != null && inst.enchant != pick.id && ui.Button(new RectF(c.x, by, 90, Gui.ButtonH), "Lay it"))
            {
                var it = inst;
                var p = pick;
                var cur = Enchants.Def(g, it.enchant);
                if (cur == null)
                {
                    if (!Enchants.Lay(g, it, p.id, out var why)) g.Toast(why);
                }
                else
                {
                    g.OpenPanelObject(new MenuPanel
                    {
                        title = "Replace " + cur.name + "?", width = 240,
                        text = g.Data.NameOf(it.id) + " carries " + cur.name + ". Laying " + p.name + " takes its place (" + g.CostText(p.cost) + "). The old one is gone.",
                        buttons = new List<MenuButton>
                        {
                            new MenuButton("Replace it", () => { if (!Enchants.Lay(g, it, p.id, out var why)) g.Toast(why); g.OpenPanelObject(new EnchanterPanel()); }),
                            new MenuButton("Keep " + cur.name, () => g.OpenPanelObject(new EnchanterPanel())),
                        },
                    });
                    return;
                }
            }
            CloseButton(ui, c, by);
        }
    }

    /// The Bestiary: what you have beaten and what you know of it. At the
    /// research desk it can also research what you have beaten often enough.
    public sealed class BestiaryPanel : Panel
    {
        readonly bool desk;
        readonly ListState list = new ListState();
        readonly List<string> ids = new List<string>();      // enemy ids, then "boss:" + keeper ids
        bool keepers;

        public BestiaryPanel(bool atDesk = false) { desk = atDesk; name = "bestiary"; }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            ids.Clear();
            if (!keepers) ids.AddRange(Bestiary.Known(g));
            else foreach (var b in g.Data.bosses.Values) if (P.bossKills.TryGetValue(b.id, out var k) && k > 0) ids.Add("boss:" + b.id);
            var c = Open(ui, w, h, 420, 14 + 4 + 150 + 4 + Gui.ButtonH, desk ? "Research desk" : "Bestiary");
            float tx = c.x;
            if (ui.Button(new RectF(tx, c.y, 60, 14), "Enemies", keepers)) { keepers = false; list.sel = 0; }
            if (ui.Button(new RectF(tx + 64, c.y, 60, 14), "Keepers", !keepers)) { keepers = true; list.sel = 0; }
            ui.Label((keepers ? ids.Count + " of " + g.Data.bosses.Count + " keepers beaten" : ids.Count + " of " + g.Data.enemies.Count + " kinds beaten"), c.x + 132, c.y + 3, Ink.Muted);
            var lr = new RectF(c.x, c.y + 18, 150, 150);
            ui.List(lr, list, ids.Count, i => new ListRow(Title(ids[i]), "", P.researched.Contains(ids[i]) ? Ink.Gold : Ink.Text));
            var dw = new RectF(c.x + 156, c.y + 18, c.w - 156, 150);
            ui.Well(dw);
            string detail = ids.Count == 0 ? "Nothing yet. Everything you beat is written here." : Detail(ids[Mth.Clamp(list.sel, 0, ids.Count - 1)]);
            ui.r.SetClip(dw.Grow(-3));
            ui.Para(detail, dw.x + 5, dw.y + 4, (int)dw.w - 10, Ink.Text);
            ui.r.ClearClip();
            float by = c.y + 18 + 154;
            if (desk && !keepers && ids.Count > 0)
            {
                string id = ids[Mth.Clamp(list.sel, 0, ids.Count - 1)];
                bool can = Bestiary.CanResearch(g, id, out var why);
                if (!P.researched.Contains(id))
                {
                    if (can && ui.Button(new RectF(c.x, by, 120, Gui.ButtonH), "Research (" + g.CostText(Bestiary.ResearchCost(g, g.Data.enemies[id])) + ")"))
                    {
                        if (!Bestiary.Research(g, id, out var w2)) g.Toast(w2);
                    }
                    else if (!can) ui.Label(why, c.x, by + 4, Ink.Muted);
                }
            }
            if (ui.Button(new RectF(c.Right - 70, by, 70, Gui.ButtonH), "Close")) g.ClosePanel();
        }

        string Title(string id)
        {
            if (id.StartsWith("boss:")) return g.Data.bosses[id.Substring(5)].name;
            return g.Data.enemies[id].mini ? g.Data.enemies[id].title : g.Data.enemies[id].name;
        }

        string Detail(string id)
        {
            var P = g.P;
            if (id.StartsWith("boss:"))
            {
                var b = g.Data.bosses[id.Substring(5)];
                var s = b.name + "\n" + b.title + "\nFloor " + b.floor + "   Beaten " + P.bossKills[b.id] + " times\nPhases: " + (b.phases.Count + 1);
                for (int p = 1; p <= Math.Max(1, g.Data.elements.BossPhases(b.id)); p++)
                {
                    int ph = p;
                    s += "\nPhase " + p + ": " + Bestiary.KnownElements(g, b.id + "@" + p, el => g.Data.elements.ForBoss(b.id, ph, el));
                }
                if (!string.IsNullOrEmpty(b.material)) s += "\n\nDrops: " + g.Data.NameOf(b.material) + (string.IsNullOrEmpty(b.weapon) ? "" : ", " + g.Data.NameOf(b.weapon));
                return s;
            }
            var d = g.Data.enemies[id];
            string t = (d.mini ? d.title + " (" + d.name + ")" : d.name) + "\nFloors " + d.floorMin + "+   Beaten " + Bestiary.Kills(g, id) + "\n" + Bestiary.KnownElements(g, id, el => g.Data.elements.ForEnemy(d, el));
            if (P.researched.Contains(id)) t += "\n\n" + Bestiary.Notes(d);
            else t += "\n\nNot researched." + (Bestiary.Kills(g, id) < Bestiary.ResearchKills ? " Beat " + Bestiary.ResearchKills + " to research it at the desk." : " It can be researched at the desk.");
            var drops = new List<string>();
            foreach (var l in d.loot) if (l.id != "tallies") drops.Add(g.Data.NameOf(l.id));
            if (drops.Count > 0) t += "\nDrops: " + string.Join(", ", drops);
            return t;
        }
    }

    /// What the player has done, read straight from their record.
    public sealed class TrophyPanel : Panel
    {
        public TrophyPanel() { name = "trophies"; }

        public struct Trophy
        {
            public string name, progress;
            public bool done;
        }

        /// Every trophy and how far along it is (tests read this too).
        public static List<Trophy> All(Game g)
        {
            var P = g.P;
            var S = P.powers;
            var D = g.Data;
            var o = new List<Trophy>();
            void T(string name, bool done, string progress) => o.Add(new Trophy { name = name, done = done, progress = progress });
            int keepers = 0;
            foreach (var kv in P.bossKills) if (kv.Value > 0 && D.bosses.ContainsKey(kv.Key)) keepers++;
            T("First keeper", keepers > 0, keepers > 0 ? "Done" : "Beat a floor's keeper");
            T("Every keeper", keepers >= D.bosses.Count, keepers + " of " + D.bosses.Count);
            T("The whole climb", P.highestFloor >= D.FloorCount, "Deepest floor " + P.highestFloor + " of " + D.FloorCount);
            T("Endless", P.endlessBest >= 10, "Deepest Endless floor: " + P.endlessBest + " (10 for the trophy)");
            bool rare = S.outcome == "dual" || S.outcome == "all" || S.outcome == "summoner";
            T("A rare awakening", rare, S.awakened ? g.Powers.OutcomeName(S.outcome) : "Not awakened yet");
            T("The Dragon", S.quests.Contains("ember_egg"), S.quests.Contains("ember_egg") ? "Hatched" : "Not yet");
            int paths = 0;
            foreach (var h in D.powers.hidden.Values) if (S.quests.Contains(h.unlock)) paths++;
            T("Hidden paths", paths >= D.powers.hidden.Count, paths + " of " + D.powers.hidden.Count + " opened");
            T("Legendary relics", S.relics.Count >= D.powers.relics.Count, S.relics.Count + " of " + D.powers.relics.Count);
            var named = new HashSet<string>();
            foreach (var x in P.weapons) if (D.weapons.TryGetValue(x.id, out var wd) && wd.named) named.Add(x.id);
            foreach (var x in P.melees) if (D.weapons.TryGetValue(x.id, out var wd) && wd.named) named.Add(x.id);
            T("Named weapons", named.Count >= 10, named.Count + " owned (10 for the trophy)");
            T("Mini-bosses", P.miniKills >= 25, P.miniKills + " beaten (25 for the trophy)");
            T("Farm defender", P.raidsHeld >= 5, P.raidsHeld + " raids held (5 for the trophy)");
            T("Scholar", P.researched.Count >= 15, P.researched.Count + " researched (15 for the trophy)");
            T("Collector", P.outfits.Count >= 20, P.outfits.Count + " cosmetics (20 for the trophy)");
            bool woke = S.awakened && !string.IsNullOrEmpty(S.outcome);
            T("Awakened", woke, woke ? "Done" : "Something wakes at level " + D.powers.awakenLevel);
            T("Seasoned", P.level >= 25, "Level " + Math.Min(P.level, 25) + " of 25");
            T("Veteran", P.level >= 50, "Level " + Math.Min(P.level, 50) + " of 50");
            T("Halfway down", P.highestFloor >= 10, "Deepest floor " + Math.Min(P.highestFloor, 10) + " of 10");
            T("First relic", S.relics.Count > 0, S.relics.Count > 0 ? "Done" : "Found in the secret sanctums");
            return o;
        }

        readonly ListState list = new ListState();

        public override void Build(Gui ui, int w, int h)
        {
            var all = All(g);
            int done = 0;
            foreach (var t in all) if (t.done) done++;
            int rows = Math.Min(all.Count, Math.Max(6, (h - 120) / Gui.RowH));
            var c = Open(ui, w, h, 340, 12 + rows * Gui.RowH + 7 + 6 + Gui.ButtonH, "Achievements");
            // a bar of how many are done
            ui.r.Bar(new RectF(c.x, c.y, c.w - 80, 8), all.Count > 0 ? done / (float)all.Count : 0f, "fill_xp");
            ui.Label(done + " of " + all.Count, c.Right - 72, c.y, Ink.Accent);
            ui.List(new RectF(c.x, c.y + 12, c.w, rows * Gui.RowH + 7), list, all.Count, i =>
            {
                var t = all[i];
                return new ListRow((t.done ? "* " : "  ") + t.name + "   " + t.progress, null, t.done ? Ink.Green : Ink.Text);
            });
            if (ui.Button(new RectF(c.Right - 70, c.Bottom - Gui.ButtonH, 70, Gui.ButtonH), "Close")) g.ClosePanel();
        }
    }
}
