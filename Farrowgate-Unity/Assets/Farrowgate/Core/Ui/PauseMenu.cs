// The pause menu: a column of pages on the left, the character and where
// they stand on the right, and a line of help for the entry in focus.
//
// Every entry opens something real. One that cannot be used just now
// (the class panel before the awakening, the way home with no anchors) is
// drawn faded with a lock and says why, and choosing it only plays the
// error sound. A page opened from here comes back here when it closes, with
// the focus on the entry that opened it (Game.OpenFromPause).
//
// The world does not move while any menu is open (Game.worldPaused), the
// music ducks and muffles without restarting, and a click that closes the
// menu is never also a shot (Game.holdFire).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class PausePanel : Panel
    {
        public sealed class Entry
        {
            public string label, icon, tip, locked;     // locked: why it cannot be used now ("" when it can)
            public Action act;
            public bool confirm;                         // asks first
        }

        /// The entries as plain buttons (tests and scripted input read these).
        public readonly List<MenuButton> buttons = new List<MenuButton>();
        public List<Entry> entries = new List<Entry>();
        readonly int startFocus;
        bool first = true;
        float openT;
        Entry asking;
        bool askFocus;
        int refocus = -1;               // the entry that asked a question gets the focus back

        public PausePanel(int focus = 0) { name = "pause"; startFocus = focus; }

        public override bool OnBack()
        {
            if (asking != null) { refocus = entries.FindIndex(e => e.label == asking.label); asking = null; return true; }
            return false;
        }

        List<Entry> Build()
        {
            var o = new List<Entry>();
            var P = g.P;
            int n = 0;
            void E(string label, string icon, string tip, Action<int> act, string locked = "", bool confirm = false)
            {
                int index = n++;
                o.Add(new Entry { label = label, icon = icon, tip = tip, locked = locked, confirm = confirm, act = () => act(index) });
            }
            void Page(string label, string icon, string tip, Func<Panel> make, string locked = "")
                => E(label, icon, tip, i => g.OpenFromPause(make(), i), locked);

            E("Resume", "arrow", "Back to the game.", i => g.ClosePanel());
            Page("Pack & gear", "bag", "Your pack, your equipment and your hotbar.", () => new InventoryPanel());
            Page("Abilities", "bolt", "Learned abilities, their levels and the three ability keys.", () => new AbilitiesPanel());
            Page("Class & powers", "star", "Your awakened class: powers, companions, relics and forms.", () => new ClassPanel(),
                P.powers.awakened ? "" : "Your class awakens at level " + g.Data.powers.awakenLevel + ".");
            Page("Journal", "check", "Quests and goals, with where each one stands.", () => new JournalPanel());
            Page("Bestiary", "skull", "Every enemy you have met, what it is weak to, and research.", () => new BestiaryPanel());
            Page("Achievements", "coin", "Everything you have done, and what is left to do.", () => new TrophyPanel());
            Page("Saved builds", "shield", "Save and swap whole sets of gear and abilities.", () => new BuildsPanel());
            Page("Controls", "pip_on", "Pictures of the keyboard, mouse and controllers with what every button does. Keys can be changed there.", () => new ControlsPanel());
            Page("Settings", "sun", "Sound, the screen, aim assist, accessibility and keys.", () => new SettingsPanel());
            E("Save game", "drop", g.InRegion ? "Saves your level, gear and money. The floor itself is not saved: loading starts at the farm." : "Saves the game now. It also saves by itself as you play.", i => g.SaveFromMenu());
            if (g.InRegion)
                E("Return to farm", "home", "Use an anchor stake to go home now (" + P.anchors + " left). Your satchel is banked first.", i => g.AnchorFromPause(),
                    g.AnchorFromPauseBlock(), true);
            E("Quit to title", "gate", "Saves, then goes back to the title screen.", i => g.QuitToTitle(), "", true);
            E("Quit game", "lock", "Saves, then closes the game.", i => { g.ClosePanel(); g.SaveGame(); g.Host.Quit(); }, "", true);
            return o;
        }

        public override void Build(Gui ui, int w, int h)
        {
            float dt = Delta();
            openT = Math.Min(1f, openT + dt / 0.16f);
            float ease = 1f - (1f - openT) * (1f - openT);
            entries = Build();
            buttons.Clear();
            foreach (var e in entries) buttons.Add(new MenuButton(e.label, e.act));
            if (first)
            {
                ui.Focus(Mth.Clamp(startFocus, 0, entries.Count - 1));
                first = false;
            }
            if (refocus >= 0) { ui.Focus(refocus); refocus = -1; }
            bool modal = asking != null;
            if (modal) ui.Mute();

            // the game behind, darkened, with a little more at the edges
            ui.r.Rect(0, 0, w, h, Ink.Shade.WithA(0.6f * ease));
            ui.r.Rect(0, 0, w, 18, new Rgba(0.05f, 0.04f, 0.07f, 0.35f * ease));
            ui.r.Rect(0, h - 18, w, 18, new Rgba(0.05f, 0.04f, 0.07f, 0.35f * ease));

            int rowH = h >= 262 ? 15 : 13;
            int leftW = 150, rightW = 196, gap = 6;
            int listH = entries.Count * rowH;
            int outerH = Math.Min(h - 8, 9 + 22 + listH + 6 + 9);
            float px = MathF.Round((w - leftW - gap - rightW) * 0.5f);
            float py = MathF.Round((h - outerH) * 0.5f);
            float slide = MathF.Round((1f - ease) * 14f);

            // the menu
            var L = new RectF(px - slide, py, leftW, outerH);
            ui.r.Box("panel", L);
            ui.Heading("Paused", L.x + L.w * 0.5f, L.y + 9, Ink.Text);
            ui.Divider(L.x + 10, L.y + 9 + ui.Head.line + 4, L.w - 20);
            float y = L.y + 31;
            string tip = "";
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var rc = new RectF(L.x + 8, y, L.w - 16, rowH - 1);
                ui.Buttons[e.label] = rc;
                bool on = e.locked.Length == 0;
                if (ui.Item(rc, out bool lit))
                {
                    if (!on) { g.Sfx("ui_error"); g.Toast(e.locked); }
                    else if (e.confirm) { asking = e; askFocus = true; }
                    else
                    {
                        e.act();
                        if (modal) ui.Unmute();
                        return;
                    }
                }
                if (lit)
                {
                    ui.r.Box("sel", rc);
                    float bob = MathF.Round(MathF.Sin(g.UiClock * 6f) * 1.2f);
                    ui.r.Ui("tri_r", rc.x - 6 + bob, rc.y + (rc.h - 7) * 0.5f);
                    tip = on ? e.tip : e.locked;
                }
                var tint = on ? Rgba.White : new Rgba(1, 1, 1, 0.4f);
                string icon = on ? e.icon : "lock";
                var ip = g.Art.Piece(icon);
                ui.r.Ui(icon, rc.x + 3 + MathF.Floor((9 - ip.w) * 0.5f), rc.y + MathF.Floor((rc.h - ip.h) * 0.5f), tint);
                ui.r.Text(e.label, rc.x + 16, rc.y + MathF.Floor((rc.h - ui.Small.line) * 0.5f) + 1, on ? (lit ? Ink.Accent : Ink.Text) : Ink.Muted, false);
                y += rowH;
            }

            // the character card
            var R = new RectF(L.Right + gap + slide * 2, py, rightW, outerH);
            ui.r.Box("panel", R);
            Card(ui, new RectF(R.x + 10, R.y + 9, R.w - 20, R.h - 18), tip);
            if (modal) ui.Unmute();

            if (asking != null) Ask(ui, w, h);
        }

        void Card(Gui ui, RectF c, string tip)
        {
            var P = g.P;
            var r = ui.r;
            r.Text(P.name, c.x, c.y, Ink.Text, false, ui.Head);
            string lv = "Level " + P.level + (P.tier >= 3 ? "  MAX" : P.tier > 0 ? "  " + new string('+', P.tier) : "");
            r.Text(lv, c.Right - ui.Small.Width(lv), c.y + 3, Ink.Accent, false);
            float y = c.y + ui.Head.line + 4;
            ui.Divider(c.x, y, c.w);
            y += 8;
            float maxHp = P.MaxHp();
            float hp = P.hp;
            r.Ui("heart", c.x, y - 1);
            r.Bar(new RectF(c.x + 12, y, c.w - 70, 7), maxHp > 0 ? hp / maxHp : 0f, "fill_hp");
            r.Text(Mth.RoundToInt(hp) + " / " + Mth.RoundToInt(maxHp), c.Right - 54, y - 1, Ink.Text, false);
            y += 11;
            int need = Levels.XpFor(P.level, P.tier);
            r.Ui("star", c.x, y - 1);
            r.Bar(new RectF(c.x + 12, y, c.w - 70, 7), P.level >= PlayerState.MaxLevel ? 1f : need > 0 ? P.xp / (float)need : 0f, "fill_xp");
            r.Text(P.level >= PlayerState.MaxLevel ? "MAX" : P.xp + " / " + need, c.Right - 54, y - 1, Ink.Text, false);
            y += 12;
            r.Ui("coin", c.x, y - 1);
            r.Text(P.tallies + " tallies", c.x + 12, y, Ink.Text, false);
            r.Ui("stake", c.x + 92, y - 1);
            r.Text(P.anchors + " anchors", c.x + 104, y, Ink.Text, false);
            y += 12;
            if (P.powers.awakened)
            {
                r.Text("Class: " + g.Powers.OutcomeName(P.powers.outcome), c.x, y, Ink.Text, false);
                y += 11;
            }
            string where = g.InRegion && g.Run != null
                ? "Floor " + g.Run.floor + ": " + g.Data.Floor(g.Run.floor).name + "   " + g.Run.kills + " beaten"
                : "The farm, day " + g.W.day + ", " + g.TimeText();
            y += ui.Para(where, c.x, y, (int)c.w, Ink.Text) + 4;
            r.Text("NEXT", c.x, y, Ink.Muted, false);
            y += 10;
            y += ui.Para(g.Objective(), c.x, y, (int)c.w, Ink.Muted) + 4;
            // the help for the entry in focus, then the buttons in the device's own words
            float foot = c.Bottom - 10;
            float tipY = foot - 6 - ui.ParaHeight(tip, (int)c.w);
            if (tip.Length > 0 && tipY > y)
            {
                ui.Divider(c.x, tipY - 8, c.w);
                ui.Para(tip, c.x, tipY, (int)c.w, Ink.Text);
            }
            string help = ui.UsingGamepad ? g.PadHelp("move", "select", "resume") : "Click or Enter: select   Esc: resume";
            r.Text(help, c.x, foot, Ink.Muted, false);
        }

        void Ask(Gui ui, int w, int h)
        {
            ui.r.Rect(0, 0, w, h, new Rgba(0.09f, 0.07f, 0.11f, 0.45f));
            var box = new RectF(MathF.Round(w * 0.5f - 120), MathF.Round(h * 0.5f - 32), 240, 64);
            ui.r.Box("panel", box);
            if (askFocus) { ui.Focus(ui.NextIndex); askFocus = false; }
            ui.Trap(ui.NextIndex, 2);
            string q = asking.label == "Return to farm" ? "Use an anchor and go home now?" : asking.label == "Quit game" ? "Save and close the game?" : "Save and go back to the title?";
            ui.Label(q, box.x + 12, box.y + 12, Ink.Text);
            if (ui.Button(new RectF(box.x + 12, box.Bottom - Gui.ButtonH - 8, 80, Gui.ButtonH), "Yes"))
            {
                var e = asking;
                asking = null;
                e.act();
                return;
            }
            if (ui.Button(new RectF(box.Right - 92, box.Bottom - Gui.ButtonH - 8, 80, Gui.ButtonH), "No"))
            {
                refocus = entries.FindIndex(e => e.label == asking.label);
                asking = null;
            }
        }
    }
}
