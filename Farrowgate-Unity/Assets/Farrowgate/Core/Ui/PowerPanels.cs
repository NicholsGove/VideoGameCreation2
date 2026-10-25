// The superpower menus: the awakening, the choice of element, and the class
// panel (classes, abilities and their cooldowns, mastery, companions and
// their evolution, quests). Same paper, ink and fonts as every other menu.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    static class PowerUi
    {
        public static void Outline(RenderList r, RectF rc, Rgba col)
        {
            r.Rect(rc.x, rc.y, rc.w, 1, col);
            r.Rect(rc.x, rc.Bottom - 1, rc.w, 1, col);
            r.Rect(rc.x, rc.y, 1, rc.h, col);
            r.Rect(rc.Right - 1, rc.y, 1, rc.h, col);
        }

        /// The class's mark: its icon if the art has one, else its initial on its colour.
        public static void ClassMark(Gui ui, Game g, PowerClassDef c, float x, float y, bool dim = false)
        {
            var r = ui.r;
            r.Box("slot_paper", new RectF(x, y, 22, 22));
            if (g.Art.HasIcon(c.icon)) r.Icon(c.icon, x + 3, y + 3, dim ? new Rgba(1, 1, 1, 0.4f) : Rgba.White);
            else r.TextCentered(c.name.Substring(0, 1), x + 11, y + 6, dim ? Ink.Muted : c.color.Darkened(0.4f), false, ui.Head);
        }

        /// A light sweeping across a band, for the rarest things.
        public static void Shine(RenderList r, RectF band, float clock, float speed = 0.7f)
        {
            float t = Mth.Fmod(clock * speed, 1.6f);
            float sx = band.x + t * (band.w + 20f) - 20f;
            r.SetClip(band);
            r.Rect(sx, band.y, 6, band.h, new Rgba(1f, 1f, 1f, 0.35f));
            r.Rect(sx + 9, band.y, 2, band.h, new Rgba(1f, 1f, 1f, 0.25f));
            r.ClearClip();
        }
    }

    /// The awakening. The roll is made the moment this opens, and saved, so
    /// closing the game here cannot change it; what follows is the reveal.
    /// Given the classes a reawakening added, it shows that instead.
    public sealed class AwakeningPanel : Panel
    {
        float t;
        string outcome;
        readonly List<string> gained;

        public AwakeningPanel(List<string> gained = null)
        {
            name = "awakening";
            closable = false;
            this.gained = gained;
        }

        bool Re => gained != null && gained.Count > 0;

        void Ensure()
        {
            if (outcome != null) return;
            var S = g.P.powers;
            outcome = S.outcome;
            g.Sfx("gate", 0.6f);
            g.Sfx("levelup", 0.8f);
        }

        /// For tests and scripted input.
        public void Accept()
        {
            Ensure();
            g.ClosePanel();
        }

        public override void Build(Gui ui, int w, int h)
        {
            Ensure();
            t += Delta();
            var S = g.P.powers;
            var D = g.Powers.D;
            bool rare = outcome == "dual" || outcome == "all" || outcome == "summoner";
            int n = S.classes.Count;
            int cardW = 110;
            int innerW = n * cardW + (n - 1) * 6;
            var c = Open(ui, w, h, Math.Max(280, innerW + 20), 40 + 120 + 4 + Gui.ButtonH, Re ? "Something wakes in you again" : "The gate wakes something in you");
            var r = ui.r;
            // the banner: the outcome's name, shining if it is rare
            var band = new RectF(c.x, c.y, c.w, 18);
            r.Rect(band, rare ? Rgba.Hex("6a3a8a") : Rgba.Hex("3a4a5e"));
            if (rare) PowerUi.Shine(r, band, ui.Clock, outcome == "all" ? 1.2f : 0.7f);
            string head = (Re ? "REAWAKENED: " : "") + g.Powers.OutcomeName(outcome).ToUpperInvariant();
            r.TextCentered(head, band.x + band.w * 0.5f, band.y + 1, Ink.Gold, true, ui.Head);
            double p;
            if (Re)
            {
                // the reveal names the chance of the roll that came up
                p = 0;
                foreach (var kv in D.reawakenRare)
                    if (kv.Key == outcome) p = kv.Value * 100.0;
            }
            else
            {
                var odds = D.Chances();
                p = odds.TryGetValue(outcome, out var pp) ? pp * 100.0 : 0;
            }
            string odd = p >= 1 ? p.ToString("0.###") + "%" : p.ToString("0.#######") + "%";
            string one = "One in " + (p > 0 ? Math.Round(100.0 / p).ToString("N0") : "?");
            r.TextCentered(Re ? one + " reawaken like this  (" + odd + ")" : one + " awaken like this  (" + odd + ")", band.x + band.w * 0.5f, c.y + 22, Ink.Muted, false);
            // a card per class, revealed one after another
            float x0 = MathF.Round(c.x + (c.w - innerW) * 0.5f);
            for (int i = 0; i < n; i++)
            {
                var cd = D.classes[S.classes[i]];
                var rc = new RectF(x0 + i * (cardW + 6), c.y + 36, cardW, 120);
                float k = Mth.Clamp((t - 0.35f * i) / 0.4f, 0f, 1f);
                r.Box("inset", rc);
                PowerUi.Outline(r, rc.Grow(-1), cd.color.WithA(k));
                if (k <= 0f) continue;
                float cx = rc.x + rc.w * 0.5f;
                PowerUi.ClassMark(ui, g, cd, MathF.Round(cx - 11), rc.y + 6);
                r.TextCentered(cd.name, cx, rc.y + 31, Ink.Text, false, ui.Head);
                r.TextCentered(cd.title, cx, rc.y + 46, Ink.Accent, false);
                if (Re && gained.Contains(cd.id))
                {
                    var tag = new RectF(rc.Right - 24, rc.y + 3, 21, 9);
                    r.Rect(tag, cd.color);
                    r.TextCentered("NEW", tag.x + tag.w * 0.5f, tag.y, Rgba.Hex("1a1420"), false);
                }
                ui.r.SetClip(new RectF(rc.x + 4, rc.y + 58, rc.w - 8, rc.h - 60));
                ui.Para(cd.desc, rc.x + 6, rc.y + 58, cardW - 12, Ink.Text);
                ui.r.ClearClip();
                // motes rising for the rare
                if (rare)
                    for (int m = 0; m < 5; m++)
                    {
                        float tt = Mth.Fmod(ui.Clock * 0.5f + m * 0.2f + i * 0.13f, 1f);
                        r.Rect(MathF.Round(rc.x + 8 + ((m * 37 + i * 11) % (cardW - 16))), MathF.Round(rc.Bottom - 4 - tt * (rc.h - 8)), 1, 1, cd.color.WithA(1f - tt));
                    }
            }
            float by = c.y + 36 + 120 + 4;
            string note = S.MultiClass ? "Switch class with " + g.Label(Act.ClassSwitch) + ". Each keeps its own cooldowns." : "Your class power is on " + g.Label(Act.Power) + ".";
            ui.Label(note, c.x, by + 5, Ink.Muted);
            if (t > 0.35f * n + 0.3f && ui.Button(new RectF(c.Right - 70, by, 70, Gui.ButtonH), "Continue")) g.ClosePanel();
        }
    }

    /// Choosing a Knight's or a Mage's element. The first of the four is set
    /// the moment this opens, so it can never be left without one.
    public sealed class ElementPanel : Panel
    {
        readonly string cls;

        public ElementPanel(string cls)
        {
            this.cls = cls;
            name = "element";
            closable = false;
        }

        List<ElementDef> Choices()
        {
            var o = new List<ElementDef>();
            foreach (var e in g.Powers.D.elements.Values)
                if (e.isBase || g.P.powers.attuned.Contains(e.id)) o.Add(e);
            return o;
        }

        /// For tests and scripted input.
        public bool Pick(string el)
        {
            g.Powers.ChooseElement(cls, el);
            if (g.P.powers.Element(cls) != el) return false;
            g.ClosePanel();
            return true;
        }

        public override void Build(Gui ui, int w, int h)
        {
            var S = g.P.powers;
            if (S.Element(cls) == "") g.Powers.ChooseElement(cls, "fire");
            var cd = g.Powers.D.classes[cls];
            var opts = Choices();
            int cardW = 84;
            int innerW = opts.Count * cardW + (opts.Count - 1) * 5;
            var c = Open(ui, w, h, Math.Max(260, innerW + 20), 112 + 4 + Gui.ButtonH, cd.name + ": choose your element");
            var r = ui.r;
            float x0 = MathF.Round(c.x + (c.w - innerW) * 0.5f);
            string chosen = null;
            for (int i = 0; i < opts.Count; i++)
            {
                var e = opts[i];
                var rc = new RectF(x0 + i * (cardW + 5), c.y, cardW, 112);
                bool cur = S.Element(cls) == e.id;
                r.Box("inset", rc);
                PowerUi.Outline(r, rc.Grow(-1), cur ? Ink.Accent : e.color.Darkened(0.2f));
                float cx = rc.x + rc.w * 0.5f;
                // the element itself: a small swirl of its colours
                for (int k = 0; k < 14; k++)
                {
                    float ang = ui.Clock * 2f + k * 0.45f;
                    float rr = 3f + k * 0.6f;
                    r.Rect(MathF.Round(cx + MathF.Cos(ang) * rr), MathF.Round(rc.y + 16 + MathF.Sin(ang) * rr * 0.7f), 1, 1, k % 3 == 0 ? e.light : e.color);
                }
                r.TextCentered(e.name, cx, rc.y + 30, Ink.Text, false, ui.Head);
                ui.r.SetClip(new RectF(rc.x + 3, rc.y + 46, rc.w - 6, 44));
                ui.Para(e.desc, rc.x + 5, rc.y + 46, cardW - 10, Ink.Text);
                ui.r.ClearClip();
                if (ui.Button(new RectF(rc.x + 6, rc.Bottom - Gui.ButtonH - 4, rc.w - 12, Gui.ButtonH), cur ? "Chosen" : "Choose")) chosen = e.id;
            }
            float by = c.y + 116;
            ui.Label("You can change it later in the class panel (" + g.Label(Act.ClassSwitch) + ").", c.x, by + 5, Ink.Muted);
            if (chosen != null) Pick(chosen);
        }
    }

    /// The class panel: everything about the player's powers in one page.
    public sealed class ClassPanel : Panel
    {
        string tab = "abilities";

        public ClassPanel() { name = "class"; }

        public void SetTab(string t) { tab = t; }

        public override void Build(Gui ui, int w, int h)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            const int bodyH = 188;
            var c = Open(ui, w, h, 400, 26 + 18 + bodyH + 4 + Gui.ButtonH, "Your powers");
            if (!S.awakened)
            {
                ui.Para("Nothing has woken in you yet. The gate wakes its climbers at level " + D.awakenLevel + ".", c.x, c.y, (int)c.w, Ink.Text);
                CloseButton(ui, c, c.Bottom - Gui.ButtonH);
                return;
            }
            // ---- the classes, the active one raised: this row is the class wheel
            float x = c.x;
            for (int i = 0; i < S.classes.Count; i++)
            {
                var cd = P.View(S.classes[i]);
                string ci = S.classes[i];
                bool act = i == S.active;
                var rc = new RectF(x, c.y + (act ? 0 : 2), 120, 24);
                r.Box(act ? "slot_sel" : "slot", rc);
                PowerUi.ClassMark(ui, g, cd, rc.x + 1, rc.y + 1, !act);
                r.Text(cd.name, rc.x + 26, rc.y + 3, act ? Ink.Gold : Ink.Dim, true);
                r.Text("Mastery " + S.Mastery(ci), rc.x + 26, rc.y + 13, act ? Ink.Cream : Ink.Dim, false);
                if (!act && S.MultiClass && ui.Button(new RectF(rc.Right - 30, rc.y + 5, 28, 14), "Use")) P.SetActive(ci);
                x += 126;
            }
            if (S.MultiClass) r.Text(g.Powers.OutcomeName(S.outcome), c.Right - 60, c.y + 8, Ink.Accent, false);
            // ---- tabs
            float ty = c.y + 28;
            float tx = c.x;
            foreach (var t in new[] { "abilities", "evolve", "element", "fusion", "companions", "relics", "paths", "corrupt", "quests" })
            {
                if (t == "element" && !D.classes[S.ActiveClass].elements) continue;
                if (t == "fusion" && !(S.Has("knight") || S.Has("mage"))) continue;
                if (t == "companions" && !S.Has("summoner")) continue;
                string label = char.ToUpperInvariant(t[0]) + t.Substring(1);
                if (ui.Button(new RectF(tx, ty, ui.TextButtonWidth(label), 14), label, tab != t)) tab = t;
                tx += ui.TextButtonWidth(label) + 3;
            }
            var body = new RectF(c.x, ty + 18, c.w, bodyH);
            ui.Well(body);
            r.SetClip(body.Grow(-3));
            float y = body.y + 5;
            switch (tab)
            {
                case "element": DrawElement(ui, body, ref y); break;
                case "companions": DrawCompanions(ui, body, ref y); break;
                case "quests": DrawQuests(ui, body, ref y); break;
                case "relics": DrawRelics(ui, body, ref y); break;
                case "evolve": DrawEvolve(ui, body, ref y); break;
                case "paths": DrawPaths(ui, body, ref y); break;
                case "corrupt": DrawCorruption(ui, body, ref y); break;
                case "fusion": DrawFusion(ui, body, ref y); break;
                default: DrawAbilities(ui, body, ref y); break;
            }
            r.ClearClip();
            CloseButton(ui, c, body.Bottom + 4);
        }

        void DrawAbilities(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            var cls = P.View(S.ActiveClass);
            string mc = S.ActiveClass;
            var baseDef = D.classes[mc];
            ui.Label(cls.passive, body.x + 6, y, Ink.Green);
            y += 10;
            if (baseDef.masteryStats.Count > 0 && S.Mastery(mc) > 1)
            {
                var parts = new List<string>();
                foreach (var kv in baseDef.masteryStats) parts.Add(Stats.Describe(kv.Key, kv.Value * (S.Mastery(mc) - 1)));
                ui.Label("Mastery: " + string.Join(", ", parts), body.x + 6, y, Ink.Green);
                y += 10;
            }
            y += 2;
            foreach (var slot in new[] { "power", "ultimate", "hybrid" })
            {
                string id = P.AbilityIn(slot);
                if (id == "") continue;
                var a = D.abilities[id];
                bool open = P.Unlocked(id, out var why);
                float cd = S.Cooldown(id);
                Act key = slot == "power" ? Act.Power : slot == "ultimate" ? Act.Ultimate : Act.Hybrid;
                string state = !open ? "Locked" : cd > 0f ? "Ready in " + Powers.Time(cd) : "Ready";
                r.Text("[" + g.Label(key) + "] " + a.name, body.x + 6, y, open ? Ink.Text : Ink.Muted, false);
                r.Text(state + "   (" + Powers.Time(P.CooldownFor(id)) + ")", body.x + 230, y, !open ? Ink.Red : cd > 0f ? Ink.Accent : Ink.Green, false);
                y += 10;
                y += ui.Para(open ? a.desc : a.desc + " " + why, body.x + 14, y, (int)body.w - 22, open ? Ink.Text : Ink.Muted) + 4;
            }
            // mastery and what the next levels bring
            int m = S.Mastery(mc);
            int have = S.masteryXp.TryGetValue(mc, out var hx) ? hx : 0;
            int need = D.XpForMastery(m);
            ui.Label(cls.name + " mastery " + m + " / " + D.masteryMax, body.x + 6, y, Ink.Text);
            r.Bar(new RectF(body.x + 150, y + 1, 120, 5), m >= D.masteryMax ? 1f : have / (float)need, "fill_xp", "bar_thin");
            y += 11;
            if (D.upgrades.TryGetValue(cls.power, out var ups))
                foreach (var u in ups)
                {
                    r.Text((u.m <= m ? "+ " : "  ") + "Mastery " + u.m + ": " + u.text, body.x + 10, y, u.m <= m ? Ink.Green : Ink.Muted, false);
                    y += 10;
                }
        }

        void DrawElement(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var D = g.Powers.D;
            var r = ui.r;
            string cls = S.ActiveClass;
            string el = g.Powers.ElementOf(cls);
            // a hidden path (the Paladin's arcane) sets an element that is not one of the four to choose
            string elName = D.elements.TryGetValue(el, out var cur) ? cur.name : char.ToUpperInvariant(el[0]) + el.Substring(1);
            var view = g.Powers.View(cls);
            bool fixedByPath = view != null && view.fixedElement != "";
            ui.Label("Element of your " + (fixedByPath ? view.name : D.classes[cls].name) + ": " + elName, body.x + 6, y, Ink.Text);
            y += 14;
            if (fixedByPath)
            {
                ui.Para("The " + view.name + " path always fights with " + elName + ". The element you chose (" + (S.Element(cls) == "" ? "none" : D.elements.TryGetValue(S.Element(cls), out var ch) ? ch.name : S.Element(cls)) + ") comes back if you leave the path.", body.x + 6, y, (int)body.w - 12, Ink.Muted);
                return;
            }
            bool home = !g.InRegion;
            foreach (var e in D.elements.Values)
            {
                bool have = e.isBase || S.attuned.Contains(e.id);
                r.Rect(body.x + 8, y + 2, 5, 5, e.color);
                r.Text(e.name, body.x + 18, y, have ? Ink.Text : Ink.Muted, false);
                string state = have ? e.desc : "Locked: mastery " + e.unlockMastery + " and the " + (D.shrines.TryGetValue(e.unlockShrine, out var sh) ? sh.name + " (floors " + sh.floorMin + " to " + sh.floorMax + ")" : "shrine") + ".";
                ui.Para(state, body.x + 80, y, (int)body.w - 140, have ? Ink.Text : Ink.Muted);
                if (have && g.Powers.ElementOf(cls) != e.id && home && ui.Button(new RectF(body.Right - 52, y - 2, 46, 13), "Choose"))
                    g.Powers.ChooseElement(cls, e.id);
                y += 22;
            }
            if (!home) ui.Label("Elements can be changed at the farm.", body.x + 6, y, Ink.Muted);
        }

        void DrawCompanions(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            foreach (var sp in D.species.Values)
            {
                if (sp.dragon || sp.spirit) continue;
                var st = P.StageOf(sp.id);
                var next = P.NextStage(sp.id);
                bool cur = S.species == sp.id;
                r.Text((cur ? "> " : "  ") + st.name, body.x + 6, y, cur ? Ink.Accent : Ink.Text, false);
                r.Text(sp.role, body.x + 96, y, Ink.Muted, false);
                y += 10;
                string evo = next == null ? "Fully evolved." : "Next: " + next.name + ". " + S.Kills(sp.id) + " / " + next.kills + " kills" + (next.material != "" ? ", and " + g.Data.NameOf(next.material) : "") + ".";
                r.Text(evo, body.x + 18, y, Ink.Text, false);
                if (!cur && ui.Button(new RectF(body.Right - 104, y - 11, 46, 13), "Call")) S.species = sp.id;
                if (P.CanEvolve(sp.id, out _) && ui.Button(new RectF(body.Right - 52, y - 11, 46, 13), "Evolve")) P.Evolve(sp.id);
                y += 13;
            }
            bool dragon = S.quests.Contains("ember_egg");
            r.Text(dragon ? "The Dragon answers " + g.Label(Act.Ultimate) + "." : "The Dragon: " + D.quests["ember_egg"].desc, body.x + 6, y, dragon ? Ink.Green : Ink.Muted, false);
        }

        /// The class's branching power and its awakened form.
        void DrawEvolve(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            string cls = S.ActiveClass;
            var cd = D.classes[cls];
            if (D.branches.TryGetValue(cd.power, out var b))
            {
                var a = D.abilities[cd.power];
                string chosen = S.Branch(cd.power);
                r.Text(a.name + ": branches at mastery " + b.mastery, body.x + 6, y, Ink.Text, true);
                if (chosen != "" && ui.Button(new RectF(body.Right - 96, y - 2, 90, 13), "Respec (" + b.respecCost + ")"))
                {
                    if (!P.Respec(cd.power, out var why)) g.Toast(why);
                }
                y += 13;
                bool can = P.CanBranch(cd.power, out var cwhy);
                foreach (var o in b.options)
                {
                    bool mine = chosen == o.id;
                    r.Text((mine ? "> " : "  ") + o.name, body.x + 8, y, mine ? Ink.Gold : chosen == "" ? Ink.Text : Ink.Muted, false);
                    if (can && ui.Button(new RectF(body.Right - 52, y - 2, 46, 13), "Choose")) P.ChooseBranch(cd.power, o.id);
                    y += 10;
                    y += ui.Para(o.desc, body.x + 18, y, (int)body.w - 80, mine ? Ink.Green : Ink.Muted) + 3;
                }
                if (!can && chosen == "") { ui.Label(cwhy, body.x + 8, y, Ink.Red); y += 11; }
                else if (chosen != "") { ui.Label("A respec costs " + b.respecCost + " tallies, at the farm.", body.x + 8, y, Ink.Muted); y += 11; }
                y += 4;
            }
            var f = P.FormFor(cls);
            if (f != null)
            {
                r.Text("Awakened form: " + f.name + " [" + g.Label(Act.Form) + "]", body.x + 6, y, Ink.Text, true);
                y += 11;
                y += ui.Para(f.desc, body.x + 14, y, (int)body.w - 22, Ink.Muted) + 2;
                string state = S.Mastery(cls) < f.mastery ? "Needs mastery " + f.mastery + "."
                    : P.FormActive(cls) ? "In effect: " + Mth.RoundToInt(P.formT) + "s left."
                    : S.Cooldown("form_" + cls) > 0f ? "Returns in " + Powers.Time(S.Cooldown("form_" + cls)) + "."
                    : "Meter: " + Mth.RoundToInt(100f * S.Meter(cls) / f.meter) + "% (fills as you fight).";
                ui.Label(state, body.x + 14, y, P.FormActive(cls) ? Ink.Green : Ink.Accent);
            }
        }

        /// Hidden paths for the class in use, and a trait from another class.
        void DrawPaths(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            string cls = S.ActiveClass;
            bool home = !g.InRegion;
            string cur = S.Path(cls);
            r.Text("Path of your " + D.classes[cls].name + ": " + (cur == "" ? D.classes[cls].name : D.hidden[cur].name), body.x + 6, y, Ink.Text, true);
            y += 13;
            if (cur != "" && home && ui.Button(new RectF(body.Right - 96, y - 15, 90, 13), "Back to " + D.classes[cls].name))
            {
                if (!P.SetPath(cls, "", out var why)) g.Toast(why);
            }
            var paths = P.PathsOf(cls);
            if (paths.Count == 0) { ui.Label("No hidden path is known for this class.", body.x + 8, y, Ink.Muted); y += 11; }
            foreach (var h in paths)
            {
                bool open = P.PathOpen(h.id, out var why);
                bool mine = cur == h.id;
                r.Text((mine ? "> " : "  ") + h.name + "  (" + h.title + ")", body.x + 8, y, mine ? Ink.Gold : open ? Ink.Text : Ink.Muted, false);
                if (open && !mine && home && ui.Button(new RectF(body.Right - 52, y - 2, 46, 13), "Take")) { if (!P.SetPath(cls, h.id, out var w2)) g.Toast(w2); }
                y += 10;
                y += ui.Para(open ? h.desc + " " + h.passive : why, body.x + 18, y, (int)body.w - 80, open ? Ink.Text : Ink.Muted) + 3;
            }
            if (!home) { ui.Label("Paths are chosen at the farm.", body.x + 8, y, Ink.Muted); y += 11; }
            y += 6;
            // ---- inheritance
            r.Text("A trait from another path", body.x + 6, y, Ink.Text, true);
            y += 13;
            var inh = P.Inherited;
            if (inh != null)
            {
                r.Text("> " + inh.name, body.x + 8, y, Ink.Gold, false);
                if (home && ui.Button(new RectF(body.Right - 96, y - 2, 90, 13), "Respec (" + D.inheritRespec + ")")) { if (!P.Uninherit(out var w3)) g.Toast(w3); }
                y += 10;
                ui.Para(inh.desc, body.x + 18, y, (int)body.w - 30, Ink.Green);
                return;
            }
            foreach (var t in D.inheritance.Values)
            {
                bool can = P.CanInherit(t.id, out var why);
                if (S.Has(t.from)) continue;
                r.Text(t.name, body.x + 8, y, can ? Ink.Text : Ink.Muted, false);
                if (can && ui.Button(new RectF(body.Right - 52, y - 2, 46, 13), "Learn")) P.Inherit(t.id);
                y += 10;
                y += ui.Para(can ? t.desc : t.desc + " " + why, body.x + 18, y, (int)body.w - 80, can ? Ink.Text : Ink.Muted) + 3;
            }
            if (S.classes.Count >= 3) ui.Label("Holding every class, there is no other path to learn from.", body.x + 8, y, Ink.Muted);
        }

        /// Power corruption: each one shown in full before it can be taken.
        void DrawCorruption(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            var cur = P.Corruption;
            if (cur != null)
            {
                r.Text("Corrupted: " + cur.name, body.x + 6, y, Ink.Red, true);
                y += 12;
                y += ui.Para(cur.desc, body.x + 14, y, (int)body.w - 22, Ink.Text) + 4;
                string cost = P.CostText(D.cleanseCost);
                if (ui.Button(new RectF(body.x + 14, y, 150, 14), "Cleanse (" + cost + ")")) { if (!P.Cleanse(out var why)) g.Toast(why); }
                y += 18;
                ui.Label("Cleansing is done at the farm. Nothing else is lost.", body.x + 14, y, Ink.Muted);
                return;
            }
            ui.Para("Power for a price. Only one corruption at a time; each can be cleansed at the farm for " + P.CostText(D.cleanseCost) + ".", body.x + 6, y, (int)body.w - 12, Ink.Muted);
            y += 20;
            foreach (var c in D.corruptions.Values)
            {
                bool can = P.CanCorrupt(c.id, out var why);
                r.Text(c.name, body.x + 8, y, can ? Ink.Text : Ink.Muted, false);
                if (can && ui.Button(new RectF(body.Right - 52, y - 2, 46, 13), "Take..."))
                {
                    var id = c.id;
                    g.OpenPanelObject(new MenuPanel
                    {
                        title = "Accept " + c.name + "?", width = 260,
                        text = c.desc + "\n\nIt stays until you cleanse it at the farm for " + P.CostText(D.cleanseCost) + ".",
                        buttons = new List<MenuButton>
                        {
                            new MenuButton("Accept", () => { P.Corrupt(id); var cp = new ClassPanel(); cp.SetTab("corrupt"); g.OpenPanelObject(cp); }),
                            new MenuButton("Back", () => { var cp = new ClassPanel(); cp.SetTab("corrupt"); g.OpenPanelObject(cp); }),
                        },
                    });
                    return;
                }
                y += 10;
                y += ui.Para(can ? c.desc : c.desc + " " + why, body.x + 18, y, (int)body.w - 80, can ? Ink.Text : Ink.Muted) + 3;
            }
        }

        /// Elemental fusions: which are open, which is on the Fusion key.
        void DrawFusion(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            ui.Label("The Fusion key (" + g.Label(Act.Fusion) + ") casts the fusion you set here. Each has its own cooldown.", body.x + 6, y, Ink.Muted);
            y += 12;
            foreach (var f in D.fusions.Values)
            {
                bool open = P.FusionOpen(f.id, out var why);
                bool set = S.fusion == f.id;
                for (int i = 0; i < f.elements.Count && i < 2; i++) r.Rect(body.x + 8 + i * 5, y + 2, 4, 5, PowerArt.Color(g, f.elements[i]).WithA(open ? 1f : 0.35f));
                r.Text((set ? "> " : "") + f.name + "   (" + Powers.Time(f.cooldown) + ")", body.x + 22, y, set ? Ink.Gold : open ? Ink.Text : Ink.Muted, false);
                if (open && !set && ui.Button(new RectF(body.Right - 46, y - 2, 40, 13), "Set")) P.SetFusion(f.id);
                y += 10;
                y += ui.Para(open ? f.desc : f.desc + " " + why, body.x + 22, y, (int)body.w - 74, open ? Ink.Text : Ink.Muted) + 3;
            }
        }

        /// Legendary class equipment: each class's relic slot, and every relic
        /// that class can win, with where its secret dungeon is.
        void DrawRelics(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            {
                string cls = S.ActiveClass;
                var cd = D.classes[cls];
                var worn = P.RelicOf(cls);
                r.Text(cd.name + "'s relic slot: " + (worn != null ? worn.name : "empty"), body.x + 6, y, worn != null ? Ink.Gold : Ink.Muted, true);
                if (worn != null && ui.Button(new RectF(body.Right - 58, y - 2, 52, 13), "Take off")) P.UnequipRelic(cls);
                y += 13;
                foreach (var rd in D.relics.Values)
                {
                    if (rd.cls != cls) continue;
                    bool have = S.relics.Contains(rd.id);
                    var slot = new RectF(body.x + 10, y, 20, 20);
                    r.Box(have ? "slot_paper" : "slot", slot);
                    if (g.Art.HasIcon(rd.icon)) r.Icon(rd.icon, slot.x + 2, slot.y + 2, have ? Rgba.White : new Rgba(0, 0, 0, 0.55f));
                    if (worn == rd) PowerUi.Shine(r, slot, g.Clock);
                    r.Text(rd.name, body.x + 36, y, have ? Ink.Text : Ink.Muted, false);
                    string where = "";
                    foreach (var dg in D.dungeons.Values)
                        if (dg.relics.Contains(rd.id)) where = dg.name + ", floors " + dg.floorMin + " to " + dg.floorMax;
                    string line = have ? rd.desc : "Hidden in " + where + (rd.mastery > 1 ? " (needs " + cd.name + " mastery " + rd.mastery + ")" : "") + ".";
                    y += 9;
                    y += ui.Para(line, body.x + 36, y, (int)body.w - 100, have ? Ink.Text : Ink.Muted);
                    if (have && worn != rd && ui.Button(new RectF(body.Right - 46, y - 18, 40, 13), "Wear")) P.EquipRelic(rd.id);
                    y = Math.Max(y, slot.Bottom) + 3;
                }
                y += 4;
            }
            // the other classes' slots, in a line each (switch class to change them)
            foreach (var other in S.classes)
            {
                if (other == S.ActiveClass) continue;
                var ow = P.RelicOf(other);
                r.Text(D.classes[other].name + "'s relic slot: " + (ow != null ? ow.name : "empty"), body.x + 6, y, ow != null ? Ink.Gold : Ink.Muted, false);
                y += 11;
            }
            ui.Para("A relic works while its class is in use. The secret dungeons only open for their own class, and their doors look like plain wall until you are close.", body.x + 6, y, (int)body.w - 12, Ink.Muted);
        }

        void DrawQuests(Gui ui, RectF body, ref float y)
        {
            var S = g.P.powers;
            var P = g.Powers;
            var D = P.D;
            var r = ui.r;
            foreach (var q in D.quests.Values)
            {
                bool done = S.quests.Contains(q.id);
                r.Text((done ? "Done: " : "") + q.name, body.x + 6, y, done ? Ink.Green : Ink.Text, false);
                y += 10;
                y += ui.Para(q.desc + " (" + q.where + ")", body.x + 14, y, (int)body.w - 80, Ink.Muted) + 3;
                if (!done && P.QuestReady(q.id, out _) && ui.Button(new RectF(body.Right - 58, y - 16, 52, 13), "Complete")) P.CompleteQuest(q.id);
            }
            ui.Label("Attuned: " + (S.attuned.Count == 0 ? "nothing yet" : string.Join(", ", S.attuned)), body.x + 6, y, Ink.Text);
        }
    }
}
