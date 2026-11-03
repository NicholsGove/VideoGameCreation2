// The menu kit: an almanac page in a wooden frame, brown ink and ember
// accents. Widgets are drawn straight into the interface render list each
// frame and read the latched controls, so the menus need nothing from the
// engine: no canvas, no prefabs, no event system.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class Ink
    {
        public static readonly Rgba Paper = Rgba.Hex("eee7d1");
        public static readonly Rgba PaperDark = Rgba.Hex("b7a693");
        public static readonly Rgba Text = Rgba.Hex("2f2435");
        public static readonly Rgba Accent = Rgba.Hex("c95110");
        public static readonly Rgba Green = Rgba.Hex("386e26");
        public static readonly Rgba Red = Rgba.Hex("991418");
        public static readonly Rgba Muted = Rgba.Hex("887366");
        public static readonly Rgba Cream = Rgba.Hex("f5f0df");
        public static readonly Rgba Dim = Rgba.Hex("b7a693");
        public static readonly Rgba Gold = Rgba.Hex("efd886");
        public static readonly Rgba Shade = new Rgba(0.09f, 0.07f, 0.11f, 0.6f);
    }

    public sealed class ListState
    {
        public int sel;
        public float scroll;
        public int lastClick = -1;
        public float lastClickAt = -10f;
    }

    public struct ListRow
    {
        public string text, icon;
        public Rgba color;
        public bool faded;

        public ListRow(string text, string icon, Rgba color, bool faded = false)
        {
            this.text = text;
            this.icon = icon;
            this.color = color;
            this.faded = faded;
        }
    }

    public sealed class Gui
    {
        public const int ButtonH = 18, RowH = 19;

        readonly Game g;
        public RenderList r;
        InputState inp;
        public int viewW, viewH;
        int focus, index, lastCount;
        bool keyNav;
        Vec2 lastMouse = new Vec2(-1000, -1000);
        bool up, down, left, right, accept, click;

        /// Where each button was drawn last frame, by label. Lets tests and
        /// scripted input click a button without knowing the layout.
        public readonly Dictionary<string, RectF> Buttons = new Dictionary<string, RectF>();

        /// What the widget under the pointer or the focus does, for the panel's help line ("" when nothing says).
        public string Tip = "";
        int dragId = -1;

        public Gui(Game g) { this.g = g; }

        /// The widget with the focus (the index it was drawn at), for restoring it later.
        public int Focused => focus;
        /// Whether the focus is being moved with keys or a pad (rather than the mouse).
        public bool KeyNav => keyNav;
        public bool UsingGamepad => inp != null && inp.usingGamepad;
        public Vec2 Mouse => inp != null ? inp.mouseUi : new Vec2(-1000, -1000);

        public PixelFont Small => g.Art.small;
        public PixelFont Head => g.Art.head;
        public float Clock => g.UiClock;

        /// Called when a new panel opens: focus starts on its first widget.
        public void Reset() { focus = 0; }

        public void Focus(int widget) { focus = widget; }

        // ------------------------------------------------------------ the on-screen keyboard
        // With a controller, accept on a text field opens a grid of letters
        // over the menu: the D-pad or stick moves, accept types, B or Done
        // closes it. While it is open nothing else in the menu reacts.

        static readonly string[] KeyRows = { "ABCDEFGHIJ", "KLMNOPQRST", "UVWXYZ-'.!" };
        static readonly string[] KeySpecial = { "Aa", "Space", "Del", "Done" };
        int kbField = -1, kbX, kbY;
        bool kbLower;
        readonly System.Text.StringBuilder kbTyped = new System.Text.StringBuilder();
        int kbDeletes;
        bool kbClose;

        public bool KeyboardOpen => kbField >= 0;
        public void CloseKeyboard() { kbField = -1; kbTyped.Length = 0; kbDeletes = 0; }

        void KeyboardInput()
        {
            int rows = KeyRows.Length + 1;
            if (up) kbY = (kbY - 1 + rows) % rows;
            if (down) kbY = (kbY + 1) % rows;
            int cols = kbY < KeyRows.Length ? KeyRows[kbY].Length : KeySpecial.Length;
            if (kbX >= cols) kbX = cols - 1;
            if (left) kbX = (kbX - 1 + cols) % cols;
            if (right) kbX = (kbX + 1) % cols;
            if (up || down || left || right) g.Sfx("ui", 1.3f, -12f);
            if (accept)
            {
                g.Sfx("ui");
                if (kbY < KeyRows.Length)
                {
                    char ch = KeyRows[kbY][kbX];
                    kbTyped.Append(kbLower ? char.ToLowerInvariant(ch) : ch);
                }
                else
                    switch (KeySpecial[kbX])
                    {
                        case "Aa": kbLower = !kbLower; break;
                        case "Space": kbTyped.Append(' '); break;
                        case "Del": if (kbTyped.Length > 0) kbTyped.Length--; else kbDeletes++; break;
                        case "Done": kbClose = true; break;
                    }
            }
            // the menu underneath does not see any of it
            up = down = left = right = accept = false;
        }

        void DrawKeyboard()
        {
            const int kw = 20, kh = 15;
            int width = 10 * (kw + 2) + 16;
            var box = new RectF(MathF.Round((viewW - width) * 0.5f), viewH - 4 * (kh + 2) - 30, width, 4 * (kh + 2) + 24);
            r.Box("panel", box);
            r.Text("A: type   B: done", box.x + 8, box.y + 5, Ink.Muted, false);
            for (int y = 0; y < KeyRows.Length + 1; y++)
            {
                bool special = y == KeyRows.Length;
                int n = special ? KeySpecial.Length : KeyRows[y].Length;
                float w = special ? (10 * (kw + 2) - 2 - (n - 1) * 2) / (float)n : kw;
                for (int x = 0; x < n; x++)
                {
                    var rc = new RectF(MathF.Round(box.x + 8 + x * (w + 2)), box.y + 16 + y * (kh + 2), MathF.Round(w), kh);
                    bool sel = x == kbX && y == kbY;
                    r.Box(sel ? "button_pressed" : "button", rc);
                    if (sel) r.Box("button_focus", rc);
                    string t = special ? KeySpecial[x] : (kbLower ? char.ToLowerInvariant(KeyRows[y][x]) : KeyRows[y][x]).ToString();
                    r.Text(t, MathF.Round(rc.x + (rc.w - Small.Width(t)) * 0.5f), rc.y + 4, Ink.Text, false);
                }
            }
        }

        public void Begin(RenderList list, InputState input, int w, int h)
        {
            r = list;
            inp = input;
            viewW = w;
            viewH = h;
            index = 0;
            Tip = "";
            muted = false;
            trapFirst = -1;
            Buttons.Clear();
            up = inp.Pressed(Act.UiUp);
            down = inp.Pressed(Act.UiDown);
            left = inp.Pressed(Act.UiLeft);
            right = inp.Pressed(Act.UiRight);
            accept = inp.Pressed(Act.UiAccept);
            click = inp.Pressed(Act.Click);
            if (KeyboardOpen) KeyboardInput();
            if (up || down || left || right || accept || inp.usingGamepad) keyNav = true;
            if (!inp.usingGamepad && ((inp.mouseUi - lastMouse).Length() > 0.5f || click)) keyNav = false;
            lastMouse = inp.mouseUi;
        }

        public void End()
        {
            // a keyboard whose field is gone (the menu changed) closes with it
            if (KeyboardOpen && kbField >= index) CloseKeyboard();
            if (KeyboardOpen) DrawKeyboard();
            lastCount = index;
            if (lastCount > 0)
            {
                int was = focus;
                if (trapFirst >= 0 && trapFirst < lastCount)
                {
                    int n = Math.Min(trapCount, lastCount - trapFirst);
                    if (down || right) focus = trapFirst + (focus - trapFirst + 1 + n) % n;
                    else if (up || left) focus = trapFirst + (focus - trapFirst - 1 + n) % n;
                }
                else if (down || right) focus = (focus + 1) % lastCount;
                else if (up || left) focus = (focus - 1 + lastCount) % lastCount;
                if (focus != was) g.Sfx("ui_move");
                if (focus >= lastCount) focus = lastCount - 1;
                if (focus < 0) focus = 0;
            }
            r.ClearClip();
        }

        bool Hot(RectF rc) => !muted && !inp.usingGamepad && rc.Contains(inp.mouseUi);

        // ------------------------------------------------------------ boxes over a menu
        // A panel that shows a box (a question, a key to press) draws the
        // menu muted, so nothing in it reacts, then the box with the input,
        // trapping the focus in the box's own widgets.

        bool muted, sUp, sDown, sLeft, sRight, sAccept, sClick;
        int trapFirst = -1, trapCount;

        public int NextIndex => index;

        public void Mute()
        {
            if (muted) return;
            muted = true;
            sUp = up; sDown = down; sLeft = left; sRight = right; sAccept = accept; sClick = click;
            up = down = left = right = accept = click = false;
        }

        public void Unmute()
        {
            if (!muted) return;
            muted = false;
            up = sUp; down = sDown; left = sLeft; right = sRight; accept = sAccept; click = sClick;
        }

        /// Keep the focus among `count` widgets starting at `first` (this frame).
        public void Trap(int first, int count)
        {
            trapFirst = first;
            trapCount = Math.Max(1, count);
            if (focus < first || focus >= first + trapCount) focus = first;
        }

        /// Whether an action was pressed this frame (for menus with their own shortcuts).
        public bool Pressed(Act a) => !muted && inp != null && inp.Pressed(a);

        /// Any key, button or click this frame (for screens that any press skips).
        public bool AnyPressed()
        {
            if (muted || inp == null) return false;
            if (inp.lastKey != "") return true;
            for (int i = 0; i < inp.pressed.Length; i++) if (inp.pressed[i]) return true;
            return false;
        }

        // ------------------------------------------------------------ text

        public void Label(string text, float x, float y) { r.Text(text, x, y, Ink.Text, false); }
        public void Label(string text, float x, float y, Rgba color) { r.Text(text, x, y, color, false); }

        public void Heading(string text, float cx, float y, Rgba color)
        {
            r.TextCentered(text, cx, y, color, false, Head);
        }

        /// Wrapped body text. Returns the height used.
        public int Para(string text, float x, float y, int width, Rgba color)
        {
            return r.Paragraph(text, x, y, width, color);
        }

        public int ParaHeight(string text, int width)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return Small.Wrap(text, width).Count * (Small.line + 2) - 2;
        }

        /// The ruled line with a small ember diamond at its centre.
        public void Divider(float x, float y, float w)
        {
            var p = g.Art.Piece("divider");
            r.Rect(x, y + 2, w, 1, Ink.Muted);
            float mid = MathF.Floor(x + w * 0.5f);
            r.Add(new Quad { sheet = g.Art.Ui, sx = p.x + 12, sy = p.y, sw = 9, sh = 5, x = mid - 4, y = y, w = 9, h = 5, tint = Rgba.White });
        }

        /// A recessed well on the page.
        public void Well(RectF rc) { r.Box("inset", rc); }

        // ------------------------------------------------------------ buttons

        public int TextButtonWidth(string text) => Small.Width(text) + 14;

        public bool Button(RectF rc, string text, bool enabled = true, bool leftAlign = false, string restBox = "button")
        {
            int id = index++;
            Buttons[text] = rc;
            bool hot = Hot(rc);
            bool pressed = false;
            if (hot && click)
            {
                focus = id;
                click = false;
                pressed = enabled;
                if (!enabled) g.Sfx("ui_error");
            }
            else if (id == focus && accept)
            {
                accept = false;
                pressed = enabled;
                if (!enabled) g.Sfx("ui_error");
            }
            bool heldDown = hot && inp.Held(Act.Click);
            string box = !enabled ? "button_disabled" : (pressed || heldDown) ? "button_pressed" : hot ? "button_hover" : restBox;
            r.Box(box, rc);
            if (keyNav && id == focus) r.Box("button_focus", rc);
            float ty = rc.y + MathF.Floor((rc.h - Small.line) * 0.5f) + (box == "button_pressed" ? 1 : 0);
            float tx = leftAlign ? rc.x + 7 : MathF.Round(rc.x + (rc.w - Small.Width(text)) * 0.5f);
            r.Text(text, tx, ty, enabled ? Ink.Text : Ink.Muted, false);
            if (pressed) g.Sfx("ui");
            return pressed;
        }

        /// A small square button for stepping through options. Mouse only:
        /// the row it sits in handles left and right.
        bool Arrow(RectF rc, bool isLeft)
        {
            bool hot = Hot(rc);
            bool pressed = hot && click;
            if (pressed) click = false;
            r.Box(pressed || (hot && inp.Held(Act.Click)) ? "button_pressed" : hot ? "button_hover" : "button", rc);
            var p = g.Art.Piece(isLeft ? "tri_l" : "tri_r");
            r.Ui(isLeft ? "tri_l" : "tri_r", MathF.Round(rc.x + (rc.w - p.w) * 0.5f), MathF.Round(rc.y + (rc.h - p.h) * 0.5f) - 1);
            return pressed;
        }

        /// A labelled option with a previous and a next arrow. Returns -1,
        /// 0 or +1. Row is 182 wide and 12 tall.
        public int Option(float x, float y, string label, string value, bool swatch, Rgba swatchColor)
        {
            int id = index++;
            int d = 0;
            var row = new RectF(x, y, 182, 12);
            if (Hot(row) && click) focus = id;
            if (id == focus)
            {
                if (left) { d = -1; left = false; }
                else if (right || accept) { d = 1; right = false; accept = false; }
            }
            r.Text(label, x, y + 1, Ink.Muted, false);
            if (Arrow(new RectF(x + 48, y, 15, 12), true)) d = -1;
            if (Arrow(new RectF(x + 167, y, 15, 12), false)) d = 1;
            int tw = Small.Width(value) + (swatch ? 11 : 0);
            float tx = MathF.Round(x + 65 + (100 - tw) * 0.5f);
            if (swatch)
            {
                r.Rect(tx - 1, y + 1, 10, 10, Ink.Text);
                r.Rect(tx, y + 2, 8, 8, swatchColor);
                tx += 11;
            }
            r.Text(value, tx, y + 1, Ink.Text, false);
            if (keyNav && id == focus) r.Box("focus", new RectF(x + 64, y - 1, 102, 14));
            if (d != 0) g.Sfx("ui");
            return d;
        }

        // ------------------------------------------------------------ rows for settings and diagrams

        bool Lit(int id, RectF rc) => Hot(rc) || (keyNav && id == focus);

        /// A focusable area the panel draws itself (a key on a diagram, a
        /// callout). `lit` is true while the pointer is over it or it has the
        /// focus. Returns true when it is clicked or accepted.
        public bool Item(RectF rc, out bool lit, string tip = null)
        {
            int id = index++;
            bool pressed = false;
            if (Hot(rc) && click) { focus = id; click = false; pressed = true; }
            else if (id == focus && accept) { accept = false; pressed = true; }
            lit = Lit(id, rc);
            if (lit && tip != null) Tip = tip;
            if (pressed) g.Sfx("ui");
            return pressed;
        }

        void RowBack(int id, RectF row)
        {
            var back = new RectF(row.x - 3, row.y - 2, row.w + 6, row.h + 3);
            if (Lit(id, row)) r.Box("hover", back);
            if (keyNav && id == focus) r.Box("focus", back);
        }

        /// A slider: drag the bar or click on it, or press left and right.
        /// Shows `valueText` at the right. Returns true when the value changed.
        public bool Slider(float x, float y, float w, string label, ref float v, float step, string valueText, string tip = null, float lo = 0f, float hi = 1f)
        {
            int id = index++;
            var row = new RectF(x, y, w, 12);
            float bx = x + 96, bw = w - 96 - 34;
            float before = v;
            if (Lit(id, row) && tip != null) Tip = tip;
            if (Hot(row) && click)
            {
                focus = id;
                click = false;
                if (new RectF(bx - 3, y, bw + 6, 12).Contains(inp.mouseUi)) dragId = id;
            }
            if (dragId == id)
            {
                if (inp.Held(Act.Click)) v = lo + Mth.Clamp((inp.mouseUi.x - bx) / bw, 0f, 1f) * (hi - lo);
                else dragId = -1;
            }
            if (id == focus)
            {
                if (left) { v -= step; left = false; }
                else if (right) { v += step; right = false; }
            }
            // snapped to the step so the numbers stay tidy
            v = Mth.Clamp(lo + MathF.Round((Mth.Clamp(v, lo, hi) - lo) / step) * step, lo, hi);
            RowBack(id, row);
            r.Text(label, x, y + 2, Ink.Text, false);
            float frac = hi > lo ? (v - lo) / (hi - lo) : 0f;
            r.Rect(bx, y + 4, bw, 4, Ink.PaperDark);
            r.Rect(bx, y + 4, MathF.Round(bw * frac), 4, Ink.Accent);
            r.Rect(bx, y + 4, bw, 1, new Rgba(0.18f, 0.14f, 0.21f, 0.35f));
            float kx = MathF.Round(bx + bw * frac) - 2;
            r.Rect(kx - 1, y + 1, 6, 10, Ink.Text);
            r.Rect(kx, y + 2, 4, 8, dragId == id ? Ink.Gold : Ink.Cream);
            r.Text(valueText, x + w - Small.Width(valueText), y + 2, Ink.Text, false);
            bool changed = MathF.Abs(v - before) > 1e-5f;
            if (changed && dragId != id) g.Sfx("ui_move");
            return changed;
        }

        /// An on/off switch. Click or accept flips it; left is off, right is on.
        public bool Toggle(float x, float y, float w, string label, ref bool v, string tip = null)
        {
            int id = index++;
            var row = new RectF(x, y, w, 12);
            bool before = v;
            if (Lit(id, row) && tip != null) Tip = tip;
            if (Hot(row) && click) { focus = id; click = false; v = !v; }
            else if (id == focus)
            {
                if (accept) { accept = false; v = !v; }
                else if (left) { left = false; v = false; }
                else if (right) { right = false; v = true; }
            }
            RowBack(id, row);
            r.Text(label, x, y + 2, Ink.Text, false);
            float sx = x + w - 52, sy = y + 1;
            r.Rect(sx - 1, sy - 1, 24, 12, Ink.Text);
            r.Rect(sx, sy, 22, 10, v ? Ink.Green : Ink.PaperDark);
            r.Rect(v ? sx + 12 : sx + 1, sy + 1, 9, 8, Ink.Cream);
            r.Text(v ? "On" : "Off", sx + 28, y + 2, v ? Ink.Green : Ink.Muted, false);
            if (v != before) g.Sfx("ui");
            return v != before;
        }

        /// A choice among a few values with arrows: returns -1, 0 or +1.
        public int Choice(float x, float y, float w, string label, string value, string tip = null)
        {
            int id = index++;
            int d = 0;
            var row = new RectF(x, y, w, 12);
            if (Lit(id, row) && tip != null) Tip = tip;
            float ax = x + 96, aw = w - 96;
            var la = new RectF(ax, y, 15, 12);
            var ra = new RectF(ax + aw - 15, y, 15, 12);
            if (Hot(row) && click && !la.Contains(inp.mouseUi) && !ra.Contains(inp.mouseUi)) { focus = id; click = false; d = 1; }
            if (id == focus)
            {
                if (left) { d = -1; left = false; }
                else if (right || accept) { d = 1; right = false; accept = false; }
            }
            RowBack(id, row);
            r.Text(label, x, y + 2, Ink.Text, false);
            if (Arrow(la, true)) { d = -1; focus = id; }
            if (Arrow(ra, false)) { d = 1; focus = id; }
            r.Text(value, MathF.Round(ax + (aw - Small.Width(value)) * 0.5f), y + 2, Ink.Text, false);
            if (d != 0) g.Sfx("ui");
            return d;
        }

        // ------------------------------------------------------------ lists

        /// A scrolling list with icons. Returns true when a row is activated
        /// (double click, or accept with the list focused).
        public bool List(RectF rc, ListState st, int count, Func<int, ListRow> row)
        {
            int id = index++;
            bool activated = false;
            var inner = new RectF(rc.x + 4, rc.y + 4, rc.w - 8, rc.h - 7);
            float total = count * RowH;
            bool bar = total > inner.h;
            if (bar) inner.w -= 7;
            bool hot = Hot(rc);
            if (st.sel >= count) st.sel = count - 1;
            if (st.sel < 0) st.sel = 0;

            bool moved = false;
            if (id == focus && count > 0)
            {
                // up and down move through the rows; past the first or the last they move on to the next widget
                bool outUp = up && st.sel == 0, outDown = down && st.sel == count - 1;
                if (up && !outUp) { st.sel--; moved = true; }
                if (down && !outDown) { st.sel++; moved = true; }
                if (moved) g.Sfx("ui", 1.2f, -10f);
                if (!outUp) up = false;
                if (!outDown) down = false;
                if (accept)
                {
                    accept = false;
                    activated = true;
                }
            }
            if (hot && inp.wheel != 0) st.scroll += inp.wheel * RowH * 2;
            if (moved)
            {
                float top = st.sel * RowH;
                if (top < st.scroll) st.scroll = top;
                if (top + RowH > st.scroll + inner.h) st.scroll = top + RowH - inner.h;
            }
            st.scroll = Mth.Clamp(st.scroll, 0, Math.Max(0, total - inner.h));
            st.scroll = MathF.Round(st.scroll);

            r.Box("inset", rc);
            int hover = -1;
            if (hot && inner.Contains(inp.mouseUi))
            {
                hover = (int)((inp.mouseUi.y - inner.y + st.scroll) / RowH);
                if (hover >= count) hover = -1;
            }
            if (hot && click)
            {
                focus = id;
                click = false;
                if (hover >= 0)
                {
                    if (st.lastClick == hover && Clock - st.lastClickAt < 0.4f) activated = true;
                    st.sel = hover;
                    st.lastClick = hover;
                    st.lastClickAt = Clock;
                    g.Sfx("ui", 1.2f, -10f);
                }
            }

            r.SetClip(inner);
            int first = Math.Max(0, (int)(st.scroll / RowH));
            for (int i = first; i < count; i++)
            {
                float y = inner.y + i * RowH - st.scroll;
                if (y >= inner.Bottom) break;
                var rr = new RectF(inner.x, y, inner.w, RowH - 1);
                if (i == st.sel) r.Box("sel", rr);
                else if (i == hover) r.Box("hover", rr);
                var e = row(i);
                float tx = rr.x + 3;
                if (!string.IsNullOrEmpty(e.icon))
                {
                    r.Icon(e.icon, rr.x + 1, y + 1, e.faded ? new Rgba(1, 1, 1, 0.45f) : Rgba.White);
                    tx = rr.x + 20;
                }
                r.Text(e.text, tx, y + 5, e.color, false);
            }
            r.ClearClip();
            if (bar)
            {
                float track = rc.h - 7;
                float gh = Math.Max(9, MathF.Round(track * inner.h / total));
                float gy = rc.y + 4 + MathF.Round((track - gh) * st.scroll / Math.Max(1, total - inner.h));
                r.Rect(rc.Right - 9, rc.y + 4, 5, track, new Rgba(0.18f, 0.14f, 0.21f, 0.18f));
                r.Box("grab", new RectF(rc.Right - 9, gy, 5, gh));
            }
            if (keyNav && id == focus) r.Box("focus", rc);
            return activated;
        }

        // ------------------------------------------------------------ typing

        /// A single line of text. Typing always goes here while it is on
        /// screen, so the mouse never has to find it first.
        public void TextField(RectF rc, ref string value, int max)
        {
            int id = index++;
            foreach (char c in inp.text)
                if (c >= 32 && c < 127 && value.Length < max) value += c;
            if (inp.Pressed(Act.Backspace) && value.Length > 0) value = value.Substring(0, value.Length - 1);
            // with a controller: accept on the field opens the on-screen keyboard
            if (id == focus && accept && inp.usingGamepad && !KeyboardOpen)
            {
                accept = false;
                kbField = id;
                kbX = kbY = 0;
            }
            if (kbField == id)
            {
                foreach (char c in kbTyped.ToString()) if (value.Length < max) value += c;
                kbTyped.Length = 0;
                for (; kbDeletes > 0; kbDeletes--) if (value.Length > 0) value = value.Substring(0, value.Length - 1);
                if (kbClose) { kbClose = false; CloseKeyboard(); }
            }
            r.Box("inset", rc);
            if (keyNav && id == focus) r.Box("focus", rc);
            float ty = rc.y + MathF.Floor((rc.h - Small.line) * 0.5f);
            r.Text(value, rc.x + 5, ty, Ink.Text, false);
            if (Mth.Fmod(Clock, 1f) < 0.55f) r.Rect(rc.x + 5 + Small.Width(value) + 1, ty, 1, 8, Ink.Accent);
        }
    }

    /// Base for every menu panel: dims the game and centres a framed page.
    public abstract class Panel
    {
        public Game g;
        public string name = "";
        public bool closable = true;
        float lastClock = -1f;

        public abstract void Build(Gui ui, int w, int h);

        /// The panel is being closed, by its own button or by Esc.
        public virtual void OnClosed() { }

        /// Esc or B was pressed. Return true when the panel dealt with it
        /// itself (closing a box inside it, cancelling a wait); false closes it.
        public virtual bool OnBack() => false;

        /// Seconds since this panel last drew, for the little animations.
        protected float Delta()
        {
            float d = lastClock < 0 ? 0f : g.UiClock - lastClock;
            lastClock = g.UiClock;
            return Mth.Clamp(d, 0f, 0.1f);
        }

        /// Draw the frame. `contentH` is the height of what goes inside;
        /// the returned rectangle is where that content starts.
        protected RectF Open(Gui ui, int w, int h, int outerW, int contentH, string title)
        {
            int head = string.IsNullOrEmpty(title) ? 0 : ui.Head.line + 4 + 5 + 4;
            int outerH = 9 + head + contentH + 9;
            float px = MathF.Round((w - outerW) * 0.5f), py = MathF.Round((h - outerH) * 0.5f);
            ui.r.Rect(0, 0, w, h, Ink.Shade);
            ui.r.Box("panel", new RectF(px, py, outerW, outerH));
            float y = py + 9;
            if (head > 0)
            {
                ui.Heading(title, px + outerW * 0.5f, y, Ink.Text);
                ui.Divider(px + 10, y + ui.Head.line + 4, outerW - 20);
                y += head;
            }
            return new RectF(px + 10, y, outerW - 20, contentH);
        }

        protected bool CloseButton(Gui ui, RectF content, float y, string text = "Close")
        {
            if (ui.Button(new RectF(MathF.Round(content.x + (content.w - 70) * 0.5f), y, 70, Gui.ButtonH), text))
            {
                g.ClosePanel();
                return true;
            }
            return false;
        }

        /// A row of buttons sized to their text, starting at x.
        protected static float NextX(Gui ui, string text, ref float x)
        {
            float at = x;
            x += ui.TextButtonWidth(text) + 3;
            return at;
        }
    }

    public sealed class MenuButton
    {
        public string label;
        public Action act;
        public MenuButton(string label, Action act) { this.label = label; this.act = act; }
    }

    /// A simple message or menu: a title, some text and a column of buttons.
    public sealed class MenuPanel : Panel
    {
        public string title = "", text = "";
        public List<MenuButton> buttons = new List<MenuButton>();
        public int width = 220, buttonWidth = 110;

        public override void Build(Gui ui, int w, int h)
        {
            int tw = width - 20;
            int th = ui.ParaHeight(text, tw);
            int ch = (th > 0 ? th + 10 : 0) + buttons.Count * (Gui.ButtonH + 4) - 4;
            var c = Open(ui, w, h, width, ch, title);
            float y = c.y;
            if (th > 0)
            {
                ui.Para(text, c.x, y, tw, Ink.Text);
                y += th + 10;
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                if (ui.Button(new RectF(MathF.Round(c.x + (c.w - buttonWidth) * 0.5f), y, buttonWidth, Gui.ButtonH), b.label))
                {
                    b.act();
                    return;
                }
                y += Gui.ButtonH + 4;
            }
        }
    }
}
