// The Controls screen: pictures of the devices with what every key and
// button does.
//
//   Keyboard & mouse  the keyboard and mouse, every bound key tinted by what
//                     it is for (moving, fighting, skills, the world, menus),
//                     with a legend under it. Pointing at an action lights its
//                     keys; pointing at a key lights its actions. Choosing a
//                     rebindable action changes its key right here.
//   PlayStation       a DualSense with a label and a leader line on every
//   Xbox              button, in that pad's own names; "Show L2 layer" swaps
//                     the labels for what the buttons do with L2 (LT) held.
//   List              every control as text.
//
// The page opens on the device in use, and follows a change of device
// until the player picks a page themselves. The pictures are
// art/ui/devices.png, drawn by Tools/artgen/devices.py; their key and
// button positions are in devices.json. Without them only the list shows.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class ControlsPanel : Panel
    {
        public static readonly string[] Pages = { "kbm", "ps", "xbox", "list" };
        static readonly string[] PageNames = { "Keyboard & mouse", "PlayStation", "Xbox", "List" };
        public string page;
        bool picked;                    // the player chose a page: it no longer follows the device
        string device = "";
        public bool layer;              // the pad pages show what the buttons do with L2 / LT held
        public readonly Rebinder rebind = new Rebinder();
        bool wasModal;
        int modalReturn;

        public ControlsPanel() { name = "controls"; }

        /// Every control as text (the List page, and what tests read).
        public string Text => g.ControlsText();

        public override bool OnBack()
        {
            if (rebind.Active) { rebind.Cancel(); return true; }
            return false;
        }

        // ------------------------------------------------------------ the pictures

        public sealed class DeviceArt
        {
            public int sheet;
            public RectF keyboard, mouse, dualsense, xbox;
            public readonly Dictionary<string, RectF> keys = new Dictionary<string, RectF>();
            public readonly Dictionary<string, Vec2> ps = new Dictionary<string, Vec2>(), xb = new Dictionary<string, Vec2>();
            public readonly Dictionary<string, float> psR = new Dictionary<string, float>(), xbR = new Dictionary<string, float>();
        }

        static DeviceArt art;
        static ArtDb artFor;

        /// The device pictures and where every key is on them, or null when the files are missing.
        public static DeviceArt Art(Game g)
        {
            if (artFor == g.Art) return art;
            artFor = g.Art;
            art = null;
            try
            {
                if (!g.Art.files.Exists("art/ui/devices.json") || !g.Art.files.Exists("art/ui/devices.png")) return null;
                var o = Json.ParseObj(g.Art.files.Text("art/ui/devices.json"));
                RectF R(JArr a) => new RectF(a.Float(0), a.Float(1), a.Float(2), a.Float(3));
                var d = new DeviceArt
                {
                    sheet = g.Art.Sheet("ui/devices"),
                    keyboard = R(o.Arr("keyboard")), mouse = R(o.Arr("mouse")), dualsense = R(o.Arr("dualsense")), xbox = R(o.Arr("xbox")),
                };
                foreach (var kv in o.Obj("keys")) d.keys[kv.Key] = R((JArr)kv.Value);
                foreach (var kv in o.Obj("ps")) { var a = (JArr)kv.Value; d.ps[kv.Key] = new Vec2(a.Float(0), a.Float(1)); d.psR[kv.Key] = a.Float(2); }
                foreach (var kv in o.Obj("xbox_buttons")) { var a = (JArr)kv.Value; d.xb[kv.Key] = new Vec2(a.Float(0), a.Float(1)); d.xbR[kv.Key] = a.Float(2); }
                art = d;
            }
            catch (Exception e)
            {
                g.Report("reading the device pictures", e);
                art = null;
            }
            return art;
        }

        void Picture(Gui ui, DeviceArt d, RectF src, float x, float y)
        {
            ui.r.Add(new Quad { sheet = d.sheet, sx = src.x, sy = src.y, sw = src.w, sh = src.h, x = x, y = y, w = src.w, h = src.h, tint = Rgba.White });
        }

        // ------------------------------------------------------------ the keyboard's legend

        public struct KeyEntry
        {
            public string label, chip, cat;
            public string[] keys;
            public Act? act;            // set when the key can be changed
        }

        public static readonly Dictionary<string, Rgba> CatColor = new Dictionary<string, Rgba>
        {
            { "move", Rgba.Hex("4f86b8") }, { "fight", Rgba.Hex("c9452d") }, { "skill", Rgba.Hex("8a55a8") },
            { "world", Rgba.Hex("4f8a3a") }, { "menu", Rgba.Hex("c99a26") },
        };

        /// The keyboard and mouse controls, with the player's own keys.
        public static List<KeyEntry> KeyEntries(Game g)
        {
            var S = g.Settings;
            var o = new List<KeyEntry>();
            void Fixed(string label, string chip, string cat, params string[] keys) => o.Add(new KeyEntry { label = label, chip = chip, cat = cat, keys = keys });
            void Bound(Act a, string cat)
            {
                string k = S.Key(a);
                o.Add(new KeyEntry { label = Game.ActionName(a), chip = Game.KeyWord(k), cat = cat, keys = new[] { k }, act = a });
            }
            Fixed("Move", "WASD", "move", "W", "A", "S", "D");
            Bound(Act.Sprint, "move");
            Bound(Act.Dodge, "move");
            Fixed("Fire / use tool", "Left", "fight", "MouseLeft");
            Fixed("Melee / gather", "Right, F", "fight", "MouseRight", "F");
            Bound(Act.Reload, "fight");
            Bound(Act.Swap, "fight");
            Fixed("Hotbar slots", "1-5, wheel", "fight", "Digit1", "Digit2", "Digit3", "Digit4", "Digit5", "MouseMiddle");
            Bound(Act.Ability1, "skill");
            Bound(Act.Ability2, "skill");
            Bound(Act.Ability3, "skill");
            Bound(Act.Power, "skill");
            Bound(Act.Ultimate, "skill");
            Bound(Act.Hybrid, "skill");
            Bound(Act.ClassSwitch, "skill");
            Bound(Act.Command, "skill");
            Bound(Act.Fusion, "skill");
            Bound(Act.Form, "skill");
            Bound(Act.Interact, "world");
            Bound(Act.Heal, "world");
            Bound(Act.Anchor, "world");
            Bound(Act.Build, "world");
            Bound(Act.Inventory, "menu");
            Fixed("Pause", "Esc", "menu", "Escape");
            Fixed("Full screen", "F11", "menu", "F11");
            Fixed("Menus", "Arrows, Enter", "menu", "UpArrow", "DownArrow", "LeftArrow", "RightArrow", "Enter");
            return o;
        }

        // ------------------------------------------------------------ the controllers' labels

        public struct Callout
        {
            public string button, name, label, layerLabel;
        }

        /// What every button does on one kind of pad ("ps" or "xbox"), left side first.
        public static void PadCallouts(string kind, out List<Callout> left, out List<Callout> right, out Callout? below)
        {
            bool ps = kind == "ps";
            var lo = new List<Callout>();
            var ro = new List<Callout>();
            left = lo;
            right = ro;
            void L(string b, string n, string label, string layer) => lo.Add(new Callout { button = b, name = n, label = label, layerLabel = layer });
            void R(string b, string n, string label, string layer) => ro.Add(new Callout { button = b, name = n, label = label, layerLabel = layer });
            L(ps ? "l2" : "lt", ps ? "L2" : "LT", "Hold: power layer", "(held)");
            L(ps ? "l1" : "lb", ps ? "L1" : "LB", "Next hotbar slot", "");
            L(ps ? "create" : "view", ps ? "Create" : "View", "Pack", "");
            if (!ps) L("ls", "L stick", "Move, click: sprint", "");
            L("dpad_up", "Up", "Heal", "Fusion");
            L("dpad_left", "Left", "Switch class", "Awakened form");
            L("dpad_right", "Right", "Build mode", "Hybrid power");
            L("dpad_down", "Down", "Anchor", "Companion order");
            if (ps) L("ls", "L stick", "Move, click: sprint", "");
            R(ps ? "r2" : "rt", ps ? "R2" : "RT", "Fire / use tool", "");
            R(ps ? "r1" : "rb", ps ? "R1" : "RB", "Melee, hold: charge", "Ultimate");
            R(ps ? "options" : "menu", ps ? "Options" : "Menu", "Pause", "");
            R(ps ? "triangle" : "y", ps ? "Triangle" : "Y", "Swap gun", "Ability 2");
            R(ps ? "square" : "x", ps ? "Square" : "X", "Reload", "Ability 1");
            R(ps ? "circle" : "b", ps ? "Circle" : "B", "Roll / back", "Ability 3");
            R(ps ? "cross" : "a", ps ? "Cross" : "A", "Interact / select", "Class power");
            R("rs", "R stick", "Aim", "");
            below = ps ? new Callout { button = "touchpad", name = "Touchpad", label = "Pack (press)", layerLabel = "" } : (Callout?)null;
        }

        // ------------------------------------------------------------ the page

        string DevicePage()
        {
            if (!g.Gui.UsingGamepad) return "kbm";
            return g.PadKind == "ps4" || g.PadKind == "ps5" ? "ps" : "xbox";
        }

        public override void Build(Gui ui, int w, int h)
        {
            var d = Art(g);
            string dev = DevicePage() + g.PadKind;
            if (page == null || (!picked && dev != device))
            {
                page = d == null ? "list" : DevicePage();
                layer = false;
            }
            device = dev;
            int focusAtStart = ui.Focused;
            bool modal = rebind.Active;
            if (!modal && wasModal) { ui.Focus(modalReturn); focusAtStart = modalReturn; }
            if (modal) ui.Mute();

            int cw = Math.Min(w - 28, 452);
            int bodyH = page == "kbm" ? 82 + 8 + 7 * 12 : page == "list" ? 172 : 12 + 132 + 24;
            var c = Open(ui, w, h, cw + 20, 16 + 4 + bodyH + 4 + 22 + Gui.ButtonH, "");
            // the pages
            float tx = c.x;
            float tabW = (c.w - 9) / 4f;
            for (int i = 0; i < Pages.Length; i++)
            {
                var rc = new RectF(MathF.Round(tx), c.y, MathF.Round(tabW), 15);
                bool on = page == Pages[i];
                bool usable = d != null || Pages[i] == "list";
                ui.r.Box(on ? "tab_active" : "tab", rc);
                if (ui.Item(rc, out bool lit, usable ? "Show " + PageNames[i] + "." : "The device pictures are missing; the list still has everything.") && usable && !on)
                {
                    page = Pages[i];
                    picked = true;
                    layer = false;
                    rebind.Cancel();
                }
                if (lit && ui.KeyNav) ui.r.Box("focus", rc);
                string name = PageNames[i] + (Pages[i] == DevicePage() ? " *" : "");
                ui.r.Text(name, MathF.Round(rc.x + (rc.w - ui.Small.Width(name)) * 0.5f), rc.y + 4, on ? Ink.Text : Ink.Muted, false);
                tx += tabW + 3;
            }
            if (ui.UsingGamepad && ui.Pressed(Act.SlotNext) && !modal)
            {
                page = Pages[(Array.IndexOf(Pages, page) + 1) % Pages.Length];
                if (d == null) page = "list";
                picked = true;
                g.Sfx("ui");
            }
            var body = new RectF(c.x, c.y + 20, c.w, bodyH);
            if (page == "kbm" && d != null) Keyboard(ui, d, body);
            else if ((page == "ps" || page == "xbox") && d != null) Pad(ui, d, body, page);
            else ui.Para(Text, body.x, body.y, (int)body.w, Ink.Text);

            float hy = c.Bottom - Gui.ButtonH - 24;
            ui.Divider(c.x, hy - 4, c.w);
            string help = ui.Tip.Length > 0 ? ui.Tip
                : ui.UsingGamepad ? g.PadHelp("move", "select", "back") + "   " + Game.PadWords("LB", g.PadKind) + ": next page"
                : page == "kbm" ? "Point at an action or a key to light it up. Click an action to give it another key." : "Point at a label to find its button. * is the device you are using.";
            ui.Para(help, c.x, hy, (int)c.w, Ink.Muted);
            if (page == "kbm" && ui.Button(new RectF(c.x, c.Bottom - Gui.ButtonH, 90, Gui.ButtonH), "Reset keys"))
            {
                g.Settings.ResetKeys();
                g.SaveSettings();
                g.Toast("Every key is back on its default.");
            }
            if (ui.Button(new RectF(c.Right - 70, c.Bottom - Gui.ButtonH, 70, Gui.ButtonH), "Back")) { rebind.Cancel(); g.ClosePanel(); }
            if (modal) ui.Unmute();
            if (rebind.Active)
            {
                bool changed = rebind.Step(g);
                changed |= rebind.Draw(ui, w, h);
                if (changed) g.SaveSettings();
            }
            if (rebind.Active && !modal) modalReturn = focusAtStart;
            if (modal && !rebind.Active) ui.Focus(modalReturn);
            wasModal = rebind.Active;
        }

        void Keyboard(Gui ui, DeviceArt d, RectF body)
        {
            var entries = KeyEntries(g);
            float picW = d.keyboard.w + 6 + d.mouse.w;
            float kx = MathF.Round(body.x + (body.w - picW) * 0.5f), ky = body.y;
            float mx = kx + d.keyboard.w + 6, my = ky + MathF.Round((d.keyboard.h - d.mouse.h) * 0.5f);
            Picture(ui, d, d.keyboard, kx, ky);
            Picture(ui, d, d.mouse, mx, my);
            RectF Where(string key)
            {
                if (!d.keys.TryGetValue(key, out var k)) return new RectF(0, 0, 0, 0);
                bool onMouse = key.StartsWith("Mouse");
                float ox = onMouse ? mx - d.mouse.x : kx - d.keyboard.x, oy = onMouse ? my - d.mouse.y : ky - d.keyboard.y;
                return new RectF(k.x + ox, k.y + oy, k.w, k.h);
            }
            // which key the pointer is over
            string overKey = null;
            if (!ui.UsingGamepad)
                foreach (var e in entries)
                    foreach (var k in e.keys)
                        if (Where(k).w > 0 && Where(k).Contains(ui.Mouse)) overKey = k;

            // the legend
            int cols = body.w >= 440 ? 4 : 3;
            int rows = (entries.Count + cols - 1) / cols;
            float colW = MathF.Floor(body.w / cols);
            float ly = ky + d.keyboard.h + 8;
            int litEntry = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                int col = i / rows, row = i % rows;
                var rc = new RectF(body.x + col * colW, ly + row * 12, colW - 4, 11);
                string tip = e.label + ": " + KeysSaid(e) + (e.act != null ? ". Click to change it." : ". This one stays where it is.");
                if (ui.Item(rc, out bool lit, tip))
                {
                    if (e.act != null) rebind.Begin(g, e.act.Value);
                    else g.Sfx("ui_error");
                }
                bool fromKey = overKey != null && Array.IndexOf(e.keys, overKey) >= 0;
                if (fromKey && ui.Tip.Length == 0) ui.Tip = tip;
                if (lit) litEntry = i;
                var col_ = CatColor[e.cat];
                if (lit || fromKey) ui.r.Box("hover", new RectF(rc.x - 2, rc.y - 1, rc.w + 2, rc.h + 1));
                if (lit && ui.KeyNav) ui.r.Box("focus", new RectF(rc.x - 2, rc.y - 1, rc.w + 2, rc.h + 1));
                ui.r.Rect(rc.x, rc.y + 2, 6, 6, Ink.Text);
                ui.r.Rect(rc.x + 1, rc.y + 3, 4, 4, col_);
                int chipW = ui.Small.Width(e.chip) + 6;
                ui.r.Text(e.label, rc.x + 9, rc.y + 2, lit || fromKey ? Ink.Accent : Ink.Text, false);
                var chip = new RectF(rc.Right - chipW, rc.y, chipW, 11);
                ui.r.Box("keycap", chip);
                ui.r.Text(e.chip, chip.x + 3, chip.y + 2, Ink.Text, false);
            }
            // the tints over the keys: every bound key in its colour, the lit ones bright
            float pulse = 0.55f + 0.35f * MathF.Sin(g.UiClock * 7f);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                bool lit = i == litEntry || (overKey != null && Array.IndexOf(e.keys, overKey) >= 0);
                var col_ = CatColor[e.cat];
                foreach (var k in e.keys)
                {
                    var rc = Where(k);
                    if (rc.w <= 0) continue;
                    bool dim = litEntry >= 0 && !lit;
                    ui.r.Rect(rc.x + 1, rc.y + 1, rc.w - 2, rc.h - 3, col_.WithA(lit ? 0.25f + 0.35f * pulse : dim ? 0.18f : 0.42f));
                    if (lit)
                    {
                        ui.r.Rect(rc.x - 1, rc.y - 1, rc.w + 2, 1, Ink.Gold);
                        ui.r.Rect(rc.x - 1, rc.Bottom, rc.w + 2, 1, Ink.Gold);
                        ui.r.Rect(rc.x - 1, rc.y, 1, rc.h, Ink.Gold);
                        ui.r.Rect(rc.Right, rc.y, 1, rc.h, Ink.Gold);
                    }
                }
            }
        }

        static string KeysSaid(KeyEntry e)
        {
            if (e.label == "Move") return "W, A, S and D";
            if (e.label == "Menus") return "the arrow keys and Enter (or the mouse)";
            if (e.label == "Hotbar slots") return "1 to 5, or the mouse wheel";
            if (e.label == "Fire / use tool") return "left mouse button";
            if (e.label == "Melee / gather") return "right mouse button or F (hold to charge)";
            return Game.KeyWord(e.keys[0]);
        }

        void Pad(Gui ui, DeviceArt d, RectF body, string kind)
        {
            bool ps = kind == "ps";
            var src = ps ? d.dualsense : d.xbox;
            var pts = ps ? d.ps : d.xb;
            var rad = ps ? d.psR : d.xbR;
            // the picture sits below a line for the touchpad's label
            float ix = MathF.Round(body.x + (body.w - src.w) * 0.5f), iy = body.y + 12;
            Picture(ui, d, src, ix, iy);
            Vec2 At(string b) => pts.TryGetValue(b, out var p) ? new Vec2(p.x - src.x + ix, p.y - src.y + iy) : new Vec2(ix + src.w * 0.5f, iy);
            PadCallouts(kind, out var left, out var right, out var below);
            // PS4 calls Create "Share"
            if (ps && g.PadKind == "ps4")
                for (int i = 0; i < left.Count; i++) if (left[i].button == "create") { var cc = left[i]; cc.name = "Share"; left[i] = cc; }
            float pulse = 0.5f + 0.5f * MathF.Sin(g.UiClock * 7f);

            void Side(List<Callout> list, bool isLeft)
            {
                int n = list.Count;
                float step = (src.h - 6) / Math.Max(1, n - 1);
                for (int i = 0; i < n; i++)
                {
                    var co = list[i];
                    string text = layer && co.button != (ps ? "l2" : "lt") ? co.layerLabel : co.label;
                    bool none = text.Length == 0;
                    if (none) text = "-";
                    float ly = MathF.Round(iy + 1 + i * step);
                    float tw = ui.Small.Width(co.name) + 5 + ui.Small.Width(text);
                    float lx = isLeft ? ix - 8 - tw : ix + src.w + 8;
                    var rc = new RectF(lx - 2, ly - 1, tw + 4, 11);
                    string tip = co.name + ": " + (none ? "nothing" + (layer ? " with " + (ps ? "L2" : "LT") + " held" : "") : text) + ".";
                    ui.Item(rc, out bool lit, tip);
                    var to = At(co.button);
                    var from = new Vec2(isLeft ? ix - 5 : ix + src.w + 5, ly + 4);
                    ui.r.Line(from, to, 1f, lit ? Ink.Accent : new Rgba(0.53f, 0.45f, 0.4f, none ? 0.25f : 0.6f));
                    ui.r.Rect(to.x - 1, to.y - 1, 2, 2, lit ? Ink.Accent : Ink.Muted);
                    if (lit)
                    {
                        float r = (rad.TryGetValue(co.button, out var rr) ? rr : 6f) + 2f;
                        ui.r.Disc(to.x, to.y, r, r, Ink.Gold.WithA(0.25f + 0.3f * pulse));
                        ui.r.Box("hover", rc);
                    }
                    if (lit && ui.KeyNav) ui.r.Box("focus", rc);
                    ui.r.Text(co.name, lx, ly + 1, lit ? Ink.Accent : Ink.Red, false);
                    ui.r.Text(text, lx + ui.Small.Width(co.name) + 5, ly + 1, none ? Ink.Muted : Ink.Text, false);
                }
            }
            Side(left, true);
            Side(right, false);
            float by = body.y;
            if (below != null)
            {
                var co = below.Value;
                string text = layer ? "-" : co.label;
                float tw = ui.Small.Width(co.name) + 5 + ui.Small.Width(text);
                float lx = MathF.Round(ix + (src.w - tw) * 0.5f);
                var rc = new RectF(lx - 2, by - 1, tw + 4, 11);
                ui.Item(rc, out bool lit, co.name + ": " + text + ".");
                if (lit)
                {
                    var to = At(co.button);
                    ui.r.Line(new Vec2(lx + tw * 0.5f, by + 10), to, 1f, Ink.Accent);
                    ui.r.Disc(to.x, to.y, 16, 12, Ink.Gold.WithA(0.25f + 0.3f * pulse));
                    ui.r.Box("hover", rc);
                }
                ui.r.Text(co.name, lx, by + 1, lit ? Ink.Accent : Ink.Red, false);
                ui.r.Text(text, lx + ui.Small.Width(co.name) + 5, by + 1, Ink.Text, false);
            }
            // the second layer
            string hold = ps ? "L2" : "LT";
            var lr = new RectF(body.x, body.Bottom - 14, 150, 12);
            bool lay = layer;
            if (ui.Toggle(lr.x, lr.y, lr.w, "Show " + hold + " layer", ref lay, "With " + hold + " held, the face buttons, " + (ps ? "R1" : "RB") + " and the D-pad do your abilities and class powers. Turn this on to see them."))
                layer = lay;
            ui.r.Text("Menus: D-pad or left stick, " + Game.PadWords("A", ps ? "ps5" : "xbox") + " selects, " + Game.PadWords("B", ps ? "ps5" : "xbox") + " goes back",
                body.x + 160, body.Bottom - 12, Ink.Muted, false);
        }
    }
}
