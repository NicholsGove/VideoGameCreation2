// Phase 7's screens: a gift for someone (from the talk), and the Town Hall's
// projects, where Farrowgate is built up a contribution at a time.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// Choose something from the pack to give. One gift a day each.
    public sealed class GiftPanel : Panel
    {
        readonly Npc npc;
        readonly ListState list = new ListState();
        string said = "";

        public GiftPanel(Npc npc) { this.npc = npc; name = "gift"; }

        public List<string> Choices()
        {
            var ids = new List<string>();
            foreach (var id in UiText.SortedKeys(g.P.inv)) if (Economy.Giftable(g, id) && g.P.Count(id) > 0) ids.Add(id);
            return ids;
        }

        /// Give one of the choices (for tests and scripted input).
        public bool Give(string id)
        {
            bool ok = Economy.Gift(g, npc.npcId, id, out said);
            return ok;
        }

        public string Said => said;

        public override void Build(Gui ui, int w, int h)
        {
            var ids = Choices();
            bool gave = Economy.GaveToday(g, npc.npcId);
            var c = Open(ui, w, h, 300, 12 + 110 + 6 + 30 + Gui.ButtonH + 4 + Gui.ButtonH, "A gift for " + npc.def.name);
            ui.Label(gave ? "You have given them something today." : "One gift a day. Some things mean more to some people.", c.x, c.y, Ink.Muted);
            var lr = new RectF(c.x, c.y + 12, c.w, 110);
            ui.List(lr, list, ids.Count, i => new ListRow(g.Data.NameOf(ids[i]) + "  x" + g.P.Count(ids[i]), ids[i], Ink.Text));
            float y = lr.Bottom + 6;
            ui.r.SetClip(new RectF(c.x, y, c.w, 30));
            ui.Para(said != "" ? "\"" + said + "\"" : ids.Count == 0 ? "You have nothing to give." : "", c.x, y, (int)c.w, Ink.Text);
            ui.r.ClearClip();
            y += 34;
            string pick = ids.Count > 0 ? ids[Mth.Clamp(list.sel, 0, ids.Count - 1)] : null;
            if (pick != null && ui.Button(new RectF(c.x, y, ui.TextButtonWidth("Give one"), Gui.ButtonH), "Give one", !gave)) Give(pick);
            CloseButton(ui, c, y + Gui.ButtonH + 4);
        }
    }

    /// The Town Hall's projects: what each wants, what has been given, and the town's regard.
    public sealed class ProjectsPanel : Panel
    {
        readonly ListState list = new ListState();
        string said = "";

        public ProjectsPanel() { name = "projects"; }

        public string Said => said;

        string Status(ProjectDef p)
        {
            if (Development.Done(g, p.id)) return "done";
            return Development.Open(g, p, out _) ? "open" : "later";
        }

        /// What a project still wants, and what has been given toward it.
        public string Needs(ProjectDef p)
        {
            var parts = new List<string>();
            foreach (var kv in p.cost)
            {
                string name = kv.Key == "tallies" ? "Tallies" : g.Data.NameOf(kv.Key);
                int have = kv.Key == "tallies" ? g.P.tallies : g.P.Count(kv.Key);
                parts.Add(name + ": " + Development.Given(g, p, kv.Key) + " of " + kv.Value + (Development.Done(g, p.id) || Development.Still(g, p, kv.Key) == 0 ? "" : "  (you carry " + have + ")"));
            }
            if (p.beasts > 0) parts.Add("Forest beasts slain: " + Math.Min(p.beasts, g.W.town.beasts) + " of " + p.beasts + "  (they roam the Northern Forest by night)");
            return string.Join("\n", parts);
        }

        public bool Contribute(ProjectDef p)
        {
            bool ok = Development.Give(g, p, out said);
            return ok;
        }

        public override void Build(Gui ui, int w, int h)
        {
            var ps = g.Data.services.projects;
            int lvl = Development.Level(g), next = Development.ToNext(g);
            var c = Open(ui, w, h, 440, 14 + 150 + 4 + Gui.ButtonH + 4 + Gui.ButtonH, "Farrowgate's Projects");
            ui.Label("Reputation: " + Development.LevelName(g, lvl) + " (" + Development.Points(g) + ")" + (next > 0 ? "   " + next + " more for " + Development.LevelName(g, lvl + 1) : ""), c.x, c.y, Ink.Accent);
            var lr = new RectF(c.x, c.y + 14, 160, 150);
            ui.List(lr, list, ps.Count, i =>
            {
                string st = Status(ps[i]);
                return new ListRow(ps[i].title + (st == "done" ? "  (done)" : st == "later" ? "  (later)" : ""), "", st == "open" ? Ink.Text : Ink.Muted);
            });
            var dw = new RectF(c.x + 166, c.y + 14, c.w - 166, 150);
            ui.Well(dw);
            ProjectDef sel = ps.Count > 0 ? ps[Mth.Clamp(list.sel, 0, ps.Count - 1)] : null;
            bool open = false;
            if (sel != null)
            {
                open = Development.Open(g, sel, out var why);
                string text = sel.title + "\n\n" + (Development.Done(g, sel.id) ? sel.done : sel.desc) + "\n\n" + Needs(sel) + (!open && !Development.Done(g, sel.id) ? "\n\n" + why : "");
                ui.r.SetClip(new RectF(dw.x + 3, dw.y + 3, dw.w - 6, dw.h - 6));
                ui.Para(text, dw.x + 6, dw.y + 5, (int)dw.w - 12, Ink.Text);
                ui.r.ClearClip();
            }
            float y = lr.Bottom + 4;
            if (sel != null && ui.Button(new RectF(dw.x, y, ui.TextButtonWidth("Give what you can"), Gui.ButtonH), "Give what you can", open)) Contribute(sel);
            if (said != "") ui.Label(said.Length > 32 ? said.Substring(0, 31) + "..." : said, c.x, y + 4, Ink.Muted);
            CloseButton(ui, c, y + Gui.ButtonH + 4);
        }
    }
}
