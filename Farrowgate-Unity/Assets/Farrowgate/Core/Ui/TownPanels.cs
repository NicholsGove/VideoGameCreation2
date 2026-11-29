// Farrowgate's counters that are not a shop: the bank, the contract boards,
// the library, the clinic's curse-lifting, the post office and the pond.
// The rules are in Game/Services.cs and Game/Contracts.cs; these only show them.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class BankPanel : Panel
    {
        public BankPanel() { name = "bank"; }

        public override void Build(Gui ui, int w, int h)
        {
            var t = g.W.town;
            var c = Open(ui, w, h, 300, 96 + 2 * (Gui.ButtonH + 4) + Gui.ButtonH, "The Farrowgate Bank");
            float y = c.y;
            ui.r.Icon("tallies", c.x, y);
            ui.Label("In your pocket: " + g.P.tallies, c.x + 19, y + 4, Ink.Text);
            y += 18;
            ui.r.Icon("tallies", c.x, y);
            ui.Label("In the bank: " + t.bank, c.x + 19, y + 4, Ink.Accent);
            y += 20;
            string info = "Interest is paid each morning: " + (int)(Services.InterestRate * 100) + " in the hundred, up to " + Services.InterestCap + " a day. "
                + (t.lastInterest > 0 ? "This morning's was " + t.lastInterest + "." : "Tomorrow's will be " + Services.InterestFor(t.bank) + ".");
            ui.Para(info, c.x, y, (int)c.w, Ink.Muted);
            y = c.y + 96;
            int act = 0;
            float x = c.x;
            foreach (var (label, code) in new[] { ("Deposit 10", 1), ("Deposit 100", 2), ("Deposit all", 3) })
            {
                if (ui.Button(new RectF(NextX(ui, label, ref x), y, ui.TextButtonWidth(label), Gui.ButtonH), label, g.P.tallies > 0)) act = code;
            }
            y += Gui.ButtonH + 4;
            x = c.x;
            foreach (var (label, code) in new[] { ("Withdraw 10", 4), ("Withdraw 100", 5), ("Withdraw all", 6) })
            {
                if (ui.Button(new RectF(NextX(ui, label, ref x), y, ui.TextButtonWidth(label), Gui.ButtonH), label, t.bank > 0)) act = code;
            }
            y += Gui.ButtonH + 4;
            if (CloseButton(ui, c, y)) return;
            bool ok = act switch
            {
                1 => Services.Deposit(g, 10),
                2 => Services.Deposit(g, 100),
                3 => Services.Deposit(g, g.P.tallies),
                4 => Services.Withdraw(g, 10),
                5 => Services.Withdraw(g, 100),
                6 => Services.Withdraw(g, t.bank),
                _ => false,
            };
            if (ok) g.Sfx("coin");
        }
    }

    public sealed class ContractsPanel : Panel
    {
        readonly string board;
        readonly ListState list = new ListState();
        readonly List<Contract> rows = new List<Contract>();
        readonly List<bool> held = new List<bool>();

        public ContractsPanel(string board) { this.board = board; name = "contracts"; }

        void Gather()
        {
            rows.Clear();
            held.Clear();
            foreach (var c in Contracts.Active(g, board)) { rows.Add(c); held.Add(true); }
            foreach (var c in Contracts.Offers(g, board))
                if (!g.W.town.taken.Contains(c.id)) { rows.Add(c); held.Add(false); }
        }

        public int RowCount { get { Gather(); return rows.Count; } }

        /// The button under the details, for tests: take an offer, or turn in (or abandon) a held contract.
        public string Act(int i, bool abandon = false)
        {
            Gather();
            if (i < 0 || i >= rows.Count) return "Nothing there.";
            if (!held[i]) return Contracts.Take(g, rows[i]);
            if (abandon) { Contracts.Abandon(g, rows[i]); return ""; }
            return Contracts.TurnIn(g, rows[i]);
        }

        public override void Build(Gui ui, int w, int h)
        {
            Gather();
            var bd = Contracts.Board(g, board);
            var c = Open(ui, w, h, 420, 14 + 130 + 4 + Gui.ButtonH, bd != null ? bd.title : "Contracts");
            float y = c.y;
            ui.Label(Contracts.RankText(g, board) + "     Week " + (Contracts.Week(g) + 1) + ", new work on day " + ((Contracts.Week(g) + 1) * 7 + 1), c.x, y, Ink.Accent);
            y += 14;
            var lr = new RectF(c.x, y, 200, 130);
            ui.List(lr, list, rows.Count, i =>
            {
                var k = rows[i];
                bool done = held[i] && Contracts.Complete(g, k);
                return new ListRow((held[i] ? (done ? "Done: " : "Held: ") : "") + Contracts.Describe(g, k), "", done ? Ink.Green : held[i] ? Ink.Accent : Ink.Text);
            });
            var dw = new RectF(c.x + 206, y, 194, 108);
            ui.Well(dw);
            string detail = rows.Count == 0 ? "Nothing posted that you are ready for. Go deeper and come back next week." : "";
            int sel = Mth.Clamp(list.sel, 0, Math.Max(0, rows.Count - 1));
            Contract k2 = rows.Count > 0 ? rows[sel] : null;
            if (k2 != null)
            {
                detail = Contracts.Describe(g, k2) + ".\n\nPays " + k2.pay + " tallies and " + k2.xp + " experience.";
                if (held[sel]) detail += "\n\nProgress: " + Contracts.Progress(g, k2) + " of " + k2.need + (Contracts.Complete(g, k2) ? ". Done: turn it in." : ".");
                else detail += "\n\nOnly what you beat after taking it counts.";
            }
            ui.r.SetClip(dw.Grow(-3));
            ui.Para(detail, dw.x + 5, dw.y + 4, (int)dw.w - 10, Ink.Text);
            ui.r.ClearClip();
            float ax = dw.x, ay = dw.Bottom + 4;
            string result = null;
            if (k2 != null && !held[sel] && ui.Button(new RectF(NextX(ui, "Take it", ref ax), ay, ui.TextButtonWidth("Take it"), Gui.ButtonH), "Take it")) result = Act(sel);
            if (k2 != null && held[sel])
            {
                bool done = Contracts.Complete(g, k2);
                if (ui.Button(new RectF(NextX(ui, "Turn in", ref ax), ay, ui.TextButtonWidth("Turn in"), Gui.ButtonH), "Turn in", done)) result = Act(sel);
                if (ui.Button(new RectF(NextX(ui, "Give up", ref ax), ay, ui.TextButtonWidth("Give up"), Gui.ButtonH), "Give up")) result = Act(sel, true);
            }
            if (CloseButton(ui, c, lr.Bottom + 4)) return;
            if (result != null && result != "") g.Toast(result);
        }
    }

    public sealed class LibraryPanel : Panel
    {
        readonly ListState list = new ListState();

        public LibraryPanel() { name = "library"; }

        public static bool Read(Game g, BookDef b)
        {
            if (g.W.town.read.Contains(b.id)) return false;
            g.W.town.read.Add(b.id);
            g.P.AddXp(b.xp);
            g.Toast("Read \"" + b.title + "\": " + b.xp + " experience.");
            g.Changed();
            g.RequestSave();
            return true;
        }

        public override void Build(Gui ui, int w, int h)
        {
            var books = g.Data.services.books;
            var read = g.W.town.read;
            var c = Open(ui, w, h, 420, 150 + 4 + Gui.ButtonH, "The Hallam Library");
            var lr = new RectF(c.x, c.y, 150, 150);
            ui.List(lr, list, books.Count, i => new ListRow(books[i].title, "", read.Contains(books[i].id) ? Ink.Muted : Ink.Text));
            var dw = new RectF(c.x + 156, c.y, 244, 128);
            ui.Well(dw);
            BookDef b = books.Count > 0 ? books[Mth.Clamp(list.sel, 0, books.Count - 1)] : null;
            string text = b == null ? "The shelves are empty." : read.Contains(b.id) ? b.title + "\n\n" + b.text : b.title + "\n\nYou have not read this yet. A first reading is worth " + b.xp + " experience.";
            ui.r.SetClip(dw.Grow(-3));
            ui.Para(text, dw.x + 5, dw.y + 4, (int)dw.w - 10, Ink.Text);
            ui.r.ClearClip();
            if (b != null && !read.Contains(b.id) && ui.Button(new RectF(dw.x, dw.Bottom + 4, ui.TextButtonWidth("Read it"), Gui.ButtonH), "Read it"))
                Read(g, b);
            CloseButton(ui, c, lr.Bottom + 4);
        }
    }

    /// The clinic: curses lifted from what you carry, for the usual price and the doctor's fee.
    public sealed class CursePanel : Panel
    {
        readonly int fee;
        readonly ListState list = new ListState();
        readonly List<GearInst> cursed = new List<GearInst>();

        public CursePanel(int fee) { this.fee = fee; name = "curse"; }

        void Gather()
        {
            var P = g.P;
            cursed.Clear();
            var all = new List<GearInst>(P.weapons);
            all.AddRange(P.melees);
            foreach (var s in PlayerState.ArmorSlots) if (P.Worn(s) != null) all.Add(P.Worn(s));
            all.AddRange(P.bag);
            foreach (var i in all) if (i.curse != "" && !cursed.Contains(i)) cursed.Add(i);
        }

        public override void Build(Gui ui, int w, int h)
        {
            Gather();
            var c = Open(ui, w, h, 360, 110 + 4 + Gui.ButtonH, "Lift a curse");
            var lr = new RectF(c.x, c.y, 160, 110);
            ui.List(lr, list, cursed.Count, i => new ListRow(GearText.RowName(g, cursed[i]), cursed[i].id, Ranks.InkColor(cursed[i].rank)));
            var dw = new RectF(c.x + 166, c.y, 174, 88);
            ui.Well(dw);
            GearInst sel = cursed.Count > 0 ? cursed[Mth.Clamp(list.sel, 0, cursed.Count - 1)] : null;
            string text = "Nothing you carry is cursed.";
            if (sel != null)
            {
                var cu = Gear.Curse(sel.curse);
                text = (cu != null ? cu.name + ": " + cu.desc : "Cursed.") + "\n\nLifting it costs " + g.Powers.CostText(Gear.CleanseCost(sel)) + ", and " + fee + " tallies for the doctor. The curse goes, and its power with it.";
            }
            ui.r.SetClip(dw.Grow(-3));
            ui.Para(text, dw.x + 5, dw.y + 4, (int)dw.w - 10, Ink.Text);
            ui.r.ClearClip();
            if (sel != null && ui.Button(new RectF(dw.x, dw.Bottom + 4, ui.TextButtonWidth("Lift it"), Gui.ButtonH), "Lift it"))
                if (!g.P.Cleanse(sel, out var why)) g.Toast(why);
            CloseButton(ui, c, lr.Bottom + 4);
        }
    }

    /// The post office: a stack from the pack sent home to the farm's storage.
    public sealed class ParcelPanel : Panel
    {
        readonly int fee;
        readonly ListState list = new ListState();

        public ParcelPanel(int fee) { this.fee = fee; name = "parcel"; }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            var ids = UiText.SortedKeys(P.inv);
            var c = Open(ui, w, h, 340, 12 + 120 + 4 + Gui.ButtonH, "Send a parcel home");
            ui.Label("Each parcel is " + fee + " tallies. It goes into your farm's storage.", c.x, c.y, Ink.Muted);
            var lr = new RectF(c.x, c.y + 12, 200, 120);
            ui.List(lr, list, ids.Count, i => new ListRow(g.Data.NameOf(ids[i]) + "  x" + P.Count(ids[i]), ids[i], Ink.Text));
            string id = ids.Count > 0 ? ids[Mth.Clamp(list.sel, 0, ids.Count - 1)] : null;
            float bx = c.x + 206;
            ui.r.Icon("tallies", bx, c.y + 12);
            ui.Label("" + P.tallies, bx + 19, c.y + 16, Ink.Text);
            if (id != null && ui.Button(new RectF(bx, c.y + 34, ui.TextButtonWidth("Send it"), Gui.ButtonH), "Send it", P.tallies >= fee))
            {
                int n = P.Count(id);
                string name = g.Data.NameOf(id);
                if (Services.SendParcel(g, id, fee, out var why)) { g.Sfx("build"); g.Toast(name + " x" + n + " sent home to storage."); }
                else g.Toast(why);
            }
            CloseButton(ui, c, lr.Bottom + 4);
        }
    }

    /// Fishing at the pond: wait for the float to dip, then strike while the marker is in the green.
    public sealed class FishingPanel : Panel
    {
        public string state = "wait";       // wait, bite, caught, lost
        public float t, waitFor, marker, dir = 1f;
        public string result = "", fish = "";
        const float ZoneLo = 0.4f, ZoneHi = 0.62f;

        public FishingPanel() { name = "fishing"; }

        void Cast()
        {
            state = "wait";
            t = 0f;
            waitFor = g.Rnd.Range(1.2f, 3.2f);
            marker = 0f;
            dir = 1f;
            result = "";
            g.TickTime(g.Rnd.Range(0.15f, 0.3f) * Game.HourSeconds);     // a cast takes a little of the day
        }

        public override void Build(Gui ui, int w, int h)
        {
            if (waitFor <= 0f) Cast();
            float dt = Delta();
            t += dt;
            if (state == "wait" && t >= waitFor) { state = "bite"; t = 0f; fish = Fishing.Pick(g); }
            if (state == "bite")
            {
                marker += dir * dt * 1.4f;
                if (marker > 1f) { marker = 1f; dir = -1f; }
                if (marker < 0f) { marker = 0f; dir = 1f; }
                if (t > 2.6f) { state = "lost"; result = "It slipped the hook."; }
            }
            var c = Open(ui, w, h, 260, 70 + 4 + Gui.ButtonH, "The pond");
            float y = c.y;
            string msg = state == "wait" ? "The float sits on the water..." : state == "bite" ? "A bite! Strike while the marker is in the green." : result;
            ui.Para(msg, c.x, y, (int)c.w, state == "bite" ? Ink.Accent : Ink.Text);
            var bar = new RectF(c.x + 10, y + 30, c.w - 20, 10);
            ui.Well(bar);
            ui.r.Rect(bar.x + bar.w * ZoneLo, bar.y + 2, bar.w * (ZoneHi - ZoneLo), bar.h - 4, Ink.Green);
            if (state == "bite") ui.r.Rect(MathF.Round(bar.x + bar.w * marker) - 1, bar.y - 2, 3, bar.h + 4, Ink.Red);
            else if (state == "wait") ui.r.Rect(MathF.Round(bar.x + bar.w * 0.5f) - 2, bar.y + 1 + MathF.Round(MathF.Sin(g.UiClock * 4f)), 4, 4, Ink.Accent);
            float by = c.y + 74;
            bool done = state == "caught" || state == "lost";
            string label = done ? "Cast again" : "Strike!";
            float bx = c.x;
            if (ui.Button(new RectF(NextX(ui, label, ref bx), by, ui.TextButtonWidth(label), Gui.ButtonH), label))
            {
                if (done) Cast();
                else Strike();
            }
            if (ui.Button(new RectF(NextX(ui, "Stop", ref bx), by, ui.TextButtonWidth("Stop"), Gui.ButtonH), "Stop")) g.ClosePanel();
        }

        /// The strike: in the green with a fish on, it is caught.
        public void Strike()
        {
            if (state == "wait") { state = "lost"; result = "Too early: the fish is spooked."; g.Sfx("empty"); return; }
            if (state != "bite") return;
            if (marker >= ZoneLo && marker <= ZoneHi)
            {
                state = "caught";
                Fishing.Land(g, fish);
                result = "Caught a " + g.Data.NameOf(fish).ToLowerInvariant() + "!";
                g.Sfx("pickup");
            }
            else { state = "lost"; result = "Struck " + (marker < ZoneLo ? "too soon" : "too late") + ". It got away."; g.Sfx("empty"); }
        }
    }

    public static class Fishing
    {
        public static bool HasRod(Game g) => g.P.Count(g.Data.services.rod) > 0;

        /// What bites at this hour, by weight.
        public static string Pick(Game g)
        {
            float h = g.Hour();
            var opts = new List<FishPick>();
            int total = 0;
            foreach (var f in g.Data.services.fish)
            {
                bool inHours = f.to > 24f ? h >= f.from || h < f.to - 24f : h >= f.from && h < f.to;
                if (inHours && g.Data.items.ContainsKey(f.id)) { opts.Add(f); total += f.weight; }
            }
            if (opts.Count == 0) return g.Data.items.ContainsKey("fish_perch") ? "fish_perch" : "";
            int r = g.Rnd.Int(total);
            foreach (var f in opts)
            {
                if (r < f.weight) return f.id;
                r -= f.weight;
            }
            return opts[0].id;
        }

        public static void Land(Game g, string id)
        {
            if (id == "") return;
            g.P.AddItem(id);
            g.W.town.fish[id] = (g.W.town.fish.TryGetValue(id, out var n) ? n : 0) + 1;
            g.P.AddXp(2);
            g.RequestSave();
        }
    }
}
