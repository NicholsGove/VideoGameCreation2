// The progression menus: the ability cards shown at every tenth level, the
// page listing what has been learned, and the mastery tracks after MAX.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    static class AbilityText
    {
        public static string Tags(AbilityDef def)
        {
            var parts = new List<string>();
            foreach (var t in def.tags) parts.Add(t);
            return string.Join("  ", parts);
        }

        /// "Melee 2/4": how many abilities with a tag the player would own.
        public static List<KeyValuePair<string, bool>> Synergies(Game g, AbilityDef def, bool afterTaking)
        {
            var o = new List<KeyValuePair<string, bool>>();
            var P = g.P;
            foreach (var t in def.tags)
            {
                if (!g.Data.synergies.TryGetValue(t, out var sy)) continue;
                int have = P.TagCount(t);
                int n = have + (afterTaking && !P.Has(def.id) ? 1 : 0);
                int goal = n <= sy.need1 ? sy.need1 : sy.need2;
                bool wakes = afterTaking && (n == sy.need1 || n == sy.need2) && n != have;
                o.Add(new KeyValuePair<string, bool>(sy.name + " " + Math.Min(n, goal) + "/" + goal, wakes));
            }
            return o;
        }

        public static string KeyFor(Game g, int slot) => g.Label(Act.Ability1 + slot);
    }

    /// The choice at every tenth level: several cards, pick one. The world
    /// is paused while it is open, and it cannot be dismissed: the choice
    /// is the player's to make, not to skip.
    public sealed class AbilityChoicePanel : Panel
    {
        const int CardH = 184;

        public AbilityChoicePanel()
        {
            name = "ability_choice";
            closable = false;
        }

        /// What the buttons do, for tests and scripted input.
        public bool Pick(int index)
        {
            var cards = g.Abilities.Offer();
            if (index < 0 || index >= cards.Count) return false;
            bool ok = g.Abilities.Choose(cards[index].id);
            if (ok) g.ClosePanel();
            return ok;
        }

        static void Outline(RenderList r, RectF rc, Rgba col)
        {
            r.Rect(rc.x, rc.y, rc.w, 1, col);
            r.Rect(rc.x, rc.Bottom - 1, rc.w, 1, col);
            r.Rect(rc.x, rc.y, 1, rc.h, col);
            r.Rect(rc.Right - 1, rc.y, 1, rc.h, col);
        }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            var cards = g.Abilities.Offer();
            int n = Math.Max(1, cards.Count);
            int cardW = n >= 4 ? 106 : 124;
            const int gap = 6;
            int outerW = n * cardW + (n - 1) * gap + 20;
            var c = Open(ui, w, h, Math.Max(outerW, 260), CardH + 4 + Gui.ButtonH, "Choose an ability");
            var r = ui.r;
            float x0 = MathF.Round(c.x + (c.w - (n * cardW + (n - 1) * gap)) * 0.5f);
            int chosen = -1;
            for (int i = 0; i < cards.Count; i++)
            {
                var def = cards[i];
                var rc = new RectF(x0 + i * (cardW + gap), c.y, cardW, CardH);
                var col = Ranks.Color(def.rank);
                int owned = P.AbilityLevel(def.id);
                r.Box("inset", rc);
                Outline(r, rc, col.Darkened(0.25f));
                Outline(r, rc.Grow(-1), col);

                // the rank, across the top
                var band = new RectF(rc.x + 2, rc.y + 2, rc.w - 4, 16);
                r.Rect(band, col.Darkened(def.rank >= Rank.S ? 0.45f : 0.55f));
                if (def.rank >= Rank.SSS)
                {
                    // the rarest cards catch the light
                    float t = Mth.Fmod(ui.Clock * 0.7f + i * 0.3f, 1.6f);
                    float sx = band.x + t * (band.w + 20f) - 20f;
                    r.SetClip(band);
                    r.Rect(sx, band.y, 6, band.h, new Rgba(1f, 1f, 1f, 0.35f));
                    r.Rect(sx + 9, band.y, 2, band.h, new Rgba(1f, 1f, 1f, 0.25f));
                    r.ClearClip();
                }
                r.TextCentered(Ranks.Name(def.rank), rc.x + rc.w * 0.5f, band.y, def.rank >= Rank.S ? Ink.Gold : Ink.Cream, true, ui.Head);

                float cx = rc.x + rc.w * 0.5f;
                float y = rc.y + 22;
                r.Box("slot_paper", new RectF(MathF.Round(cx - 11), y, 22, 22));
                if (g.Art.HasIcon(def.icon)) r.Icon(def.icon, MathF.Round(cx - 8), y + 3);
                else r.TextCentered(Ranks.Name(def.rank), cx, y + 7, Ranks.InkColor(def.rank), false);
                y += 25;
                r.TextCentered(def.name, cx, y, Ink.Text, false);
                y += 10;
                string kind = def.Active ? "Active" : "Passive";
                r.TextCentered(kind + "   " + (owned == 0 ? "New" : "Level " + owned + " > " + (owned + 1)), cx, y, owned == 0 ? Ink.Accent : Ink.Green, false);
                y += 10;
                r.TextCentered(AbilityText.Tags(def), cx, y, Ink.Muted, false);
                y += 12;
                r.Rect(rc.x + 8, y - 2, rc.w - 16, 1, Ink.PaperDark);
                float descBottom = rc.Bottom - Gui.ButtonH - 6 - 22;
                r.SetClip(new RectF(rc.x + 4, y, rc.w - 8, descBottom - y));
                ui.Para(Abilities.Describe(def, owned + 1), rc.x + 6, y + 1, cardW - 12, Ink.Text);
                r.ClearClip();

                // what it does for the build
                float sy = descBottom + 1;
                var syn = AbilityText.Synergies(g, def, true);
                for (int k = 0; k < syn.Count && k < 2; k++)
                {
                    r.TextCentered(syn[k].Key + (syn[k].Value ? "  wakes!" : ""), cx, sy, syn[k].Value ? Ink.Green : Ink.Muted, false);
                    sy += 10;
                }
                if (ui.Button(new RectF(rc.x + 6, rc.Bottom - Gui.ButtonH - 4, rc.w - 12, Gui.ButtonH), "Select")) chosen = i;
            }

            float by = c.y + CardH + 4;
            string info = P.LevelText() + (P.choices > 1 ? "   " + P.choices + " choices waiting" : "") + "   Best rank on offer now: " + Ranks.Name(g.Abilities.OfferCap());
            ui.Label(info, c.x, by + 5, Ink.Muted);
            string redraw = "Redraw (" + P.rerolls + ")";
            int rw = ui.TextButtonWidth(redraw);
            bool again = ui.Button(new RectF(c.Right - rw, by, rw, Gui.ButtonH), redraw, P.rerolls > 0);
            if (chosen >= 0) Pick(chosen);
            else if (again) g.Abilities.Redraw();
        }
    }

    /// Everything the player has learned, the synergies between them, and
    /// which active abilities sit on the three ability keys.
    public sealed class AbilitiesPanel : Panel
    {
        struct Entry
        {
            public AbilityDef def;
            public SynergyDef syn;
        }

        readonly ListState list = new ListState();
        readonly List<Entry> entries = new List<Entry>();
        readonly List<ListRow> rows = new List<ListRow>();

        public AbilitiesPanel() { name = "abilities"; }

        void Gather()
        {
            var P = g.P;
            entries.Clear();
            rows.Clear();
            var owned = new List<AbilityDef>();
            foreach (var a in g.Data.abilityList)
                if (P.Has(a.id)) owned.Add(a);
            owned.Sort((a, b) => a.rank != b.rank ? b.rank.CompareTo(a.rank) : string.CompareOrdinal(a.name, b.name));
            foreach (var a in owned)
            {
                int slot = Array.IndexOf(P.abilitySlots, a.id);
                string tag = a.Active ? (slot >= 0 ? "  [" + AbilityText.KeyFor(g, slot) + "]" : "  [no key]") : "";
                entries.Add(new Entry { def = a });
                rows.Add(new ListRow(Ranks.Name(a.rank) + "  " + a.name + "  " + P.AbilityLevel(a.id) + "/" + a.maxLevel + tag, g.Art.HasIcon(a.icon) ? a.icon : "", Ranks.InkColor(a.rank)));
            }
            foreach (var sy in g.Data.synergies.Values)
            {
                int n = P.TagCount(sy.tag);
                if (n == 0) continue;
                int tier = P.SynergyTier(sy.tag);
                int goal = tier >= 2 ? sy.need2 : tier == 1 ? sy.need2 : sy.need1;
                entries.Add(new Entry { syn = sy });
                rows.Add(new ListRow(sy.name + " synergy  " + Math.Min(n, goal) + "/" + goal + (tier > 0 ? "  (awake)" : ""), "", tier > 0 ? Ink.Green : Ink.Muted));
            }
        }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            Gather();
            var c = Open(ui, w, h, 420, 14 + 150 + 4 + Gui.ButtonH, "Abilities");
            string head = P.LevelText() + "   Abilities learned: " + P.abilities.Count + " of " + g.Data.abilityList.Count + "   Redraws: " + P.rerolls
                + (P.IsMax ? "" : "   Next choice at level " + Math.Min(100, (P.level / 10 + 1) * 10));
            ui.Label(head, c.x, c.y + 1, Ink.Accent);
            float y = c.y + 14;
            var lr = new RectF(c.x, y, 206, 150);
            ui.List(lr, list, rows.Count, i => rows[i]);
            var dw = new RectF(c.x + 212, y, 188, 126);
            ui.Well(dw);
            string detail = "Nothing learned yet.\n\nEvery tenth level you choose one ability from several cards. Abilities share tags, and enough of one tag wakes a synergy.";
            float ax = dw.x, ay = dw.Bottom + 4;
            Action after = null;
            if (entries.Count > 0)
            {
                var e = entries[Mth.Clamp(list.sel, 0, entries.Count - 1)];
                if (e.def != null)
                {
                    var a = e.def;
                    int lv = P.AbilityLevel(a.id);
                    detail = a.name + "\nRank " + Ranks.Name(a.rank) + "   Level " + lv + " of " + a.maxLevel + "   " + (a.Active ? "Active" : "Passive") + "\n" + AbilityText.Tags(a)
                        + "\n\n" + Abilities.Describe(a, lv);
                    if (lv < a.maxLevel) detail += "\n\nNext level: " + Abilities.Describe(a, lv + 1);
                    if (a.Active)
                    {
                        for (int s = 0; s < Abilities.Slots; s++)
                        {
                            int slot = s;
                            string label = "Key " + AbilityText.KeyFor(g, s);
                            bool here = P.abilitySlots[s] == a.id;
                            if (ui.Button(new RectF(NextX(ui, label, ref ax), ay, ui.TextButtonWidth(label), Gui.ButtonH), label, true, false, here ? "button_hover" : "button"))
                                after = () => g.Abilities.Assign(slot, here ? "" : a.id);
                        }
                    }
                }
                else
                {
                    var sy = e.syn;
                    int n = P.TagCount(sy.tag);
                    detail = sy.name + " synergy\nAbilities with this tag: " + n
                        + "\n\n" + (n >= sy.need1 ? "* " : "- ") + sy.need1 + ": " + sy.desc1
                        + "\n" + (n >= sy.need2 ? "* " : "- ") + sy.need2 + ": " + sy.desc2;
                }
            }
            ui.r.SetClip(new RectF(dw.x + 3, dw.y + 3, dw.w - 6, dw.h - 6));
            ui.Para(detail, dw.x + 6, dw.y + 5, (int)dw.w - 12, Ink.Text);
            ui.r.ClearClip();

            float by = y + 154, bx = c.x;
            if (P.choices > 0)
            {
                string pick = "Choose an ability (" + P.choices + ")";
                if (ui.Button(new RectF(NextX(ui, pick, ref bx), by, ui.TextButtonWidth(pick), Gui.ButtonH), pick))
                {
                    g.OpenPanelObject(new AbilityChoicePanel());
                    return;
                }
            }
            if (ui.Button(new RectF(c.Right - 70, by, 70, Gui.ButtonH), "Back"))
            {
                g.OpenPanel("inventory");
                return;
            }
            if (after != null) after();
        }
    }

    /// After MAX: experience earns points, and points buy ranks in a fixed
    /// set of tracks. When every track is full there is nothing left to buy.
    public sealed class MasteryPanel : Panel
    {
        readonly ListState list = new ListState();

        public MasteryPanel() { name = "mastery"; }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            var c = Open(ui, w, h, 380, 26 + 132 + 4 + Gui.ButtonH, "Mastery");
            int unspent = Mastery.Unspent(P);
            bool full = P.masteryEarned >= Mastery.TotalRanks;
            string head = "Points to spend: " + unspent + "   Earned: " + P.masteryEarned + " of " + Mastery.TotalRanks
                + "\n" + (full ? "Every point has been earned." : "Next point: " + P.masteryXp + "/" + P.XpNeeded() + " experience. Every " + Mastery.PointsPerChoice + "th point is also an ability choice.");
            ui.Para(head, c.x, c.y, (int)c.w, Ink.Accent);
            float y = c.y + 26;
            var tracks = Mastery.Tracks;
            var lr = new RectF(c.x, y, 170, 132);
            bool activated = ui.List(lr, list, tracks.Count, i =>
            {
                var t = tracks[i];
                int rk = Mastery.Rank(P, t.id);
                return new ListRow(t.name + "   " + rk + "/" + t.max, "", rk >= t.max ? Ink.Green : Ink.Text);
            });
            var dw = new RectF(c.x + 176, y, 184, 108);
            ui.Well(dw);
            var sel = tracks[Mth.Clamp(list.sel, 0, tracks.Count - 1)];
            int rank = Mastery.Rank(P, sel.id);
            string detail = sel.name + "\nRank " + rank + " of " + sel.max + "\n\nEach rank: " + sel.desc + ".";
            if (sel.stat != "") detail += "\n\nSo far: " + Stats.Describe(sel.stat, sel.per * rank);
            else detail += "\n\nSo far: +" + MathF.Round(sel.per * rank * 100f) + "% lean toward higher ranks.";
            ui.Para(detail, dw.x + 6, dw.y + 5, (int)dw.w - 12, Ink.Text);
            bool can = unspent > 0 && rank < sel.max;
            bool spend = ui.Button(new RectF(dw.x, dw.Bottom + 4, ui.TextButtonWidth("Spend a point"), Gui.ButtonH), "Spend a point", can);
            if (ui.Button(new RectF(c.Right - 70, y + 136, 70, Gui.ButtonH), "Back"))
            {
                g.OpenPanel("inventory");
                return;
            }
            if ((spend || activated) && can) Mastery.Spend(P, sel.id);
        }
    }
}
