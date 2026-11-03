// Player settings: sound, the screen, aiming, comfort, readability and the
// keyboard. They belong to the machine, not the character, so they live in
// their own file (IHost.LoadSettings / WriteSettings) and never in a save.
//
// Every field is optional when read: a missing or broken file is simply the
// defaults, a value out of range is pulled back into range, and a setting
// added later starts at its default without disturbing the others, so a bad
// settings file can never stop the game from starting.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Settings
    {
        // sound (0..1)
        public float volume = 1f, musicVolume = 0.8f, sfxVolume = 1f, uiVolume = 1f;
        // the screen
        public int fullscreen = -1;                                  // -1: as the game was launched, 0: a window, 1: full screen
        public int windowSize = 1;                                   // index into WindowSizes
        public bool vsync = true;
        public int fpsCap;                                           // 0: no limit, else one of FpsCaps
        public int pixelScale;                                       // 0: as large as fits, else that many screen pixels per art pixel (capped by the screen)
        // aiming with a controller
        public int aimAssist = 1;                                    // 0 off, 1 low, 2 medium
        public float aimSlowdown = 0.5f;                             // 0..1: how much the aim lingers on a target it passes
        public float stickDeadzone = 0.3f;                           // right stick: below this the aim follows the walk
        // comfort and readability
        public float shake = 1f;                                     // screen shake, 0..1
        public bool reduceFlashing;                                  // softer hit flashes and screen effects
        public string numbers = "all";                               // damage numbers: all, big (criticals and kills), off
        public bool sprintToggle;                                    // press Sprint once to run, again to walk
        public bool statusLabels;                                    // a letter on every status, not only its colour
        public bool vibration = true;                                // controller rumble
        public bool storySeen;                                       // the story has been told once on this computer
        /// Keyboard keys by action name (the platform's key names, e.g. "V"). Missing: the default.
        public readonly Dictionary<string, string> binds = new Dictionary<string, string>();
        public int Version;                                          // bumps on every change (the input layer watches it)

        public static readonly int[] WindowW = { 960, 1440, 1920, 2560 }, WindowH = { 540, 810, 1080, 1440 };
        public static readonly int[] FpsCaps = { 0, 30, 60, 120, 144, 240 };
        public static readonly string[] AimNames = { "Off", "Low", "Medium" };

        /// How far (degrees) and how strongly aim assist bends the aim toward a target, by level.
        public float AssistAngle => aimAssist == 1 ? 7f : aimAssist == 2 ? 11f : 0f;
        public float AssistPull => aimAssist == 1 ? 0.35f : aimAssist == 2 ? 0.6f : 0f;

        /// The actions a player may rebind on the keyboard.
        public static readonly Act[] Rebindable =
        {
            Act.Interact, Act.Reload, Act.Dodge, Act.Sprint, Act.Swap, Act.Heal, Act.Anchor, Act.Build, Act.Inventory,
            Act.Ability1, Act.Ability2, Act.Ability3, Act.Power, Act.Ultimate, Act.Hybrid, Act.ClassSwitch, Act.Command, Act.Fusion, Act.Form,
        };

        /// The keyboard key an action starts on.
        public static string DefaultKey(Act a)
        {
            switch (a)
            {
                case Act.Interact: return "E";
                case Act.Reload: return "R";
                case Act.Dodge: return "Space";
                case Act.Sprint: return "LeftShift";
                case Act.Swap: return "Q";
                case Act.Heal: return "H";
                case Act.Anchor: return "T";
                case Act.Build: return "B";
                case Act.Inventory: return "Tab";
                case Act.Ability1: return "Z";
                case Act.Ability2: return "X";
                case Act.Ability3: return "C";
                case Act.Power: return "V";
                case Act.Ultimate: return "G";
                case Act.Hybrid: return "Y";
                case Act.ClassSwitch: return "N";
                case Act.Command: return "J";
                case Act.Fusion: return "U";
                case Act.Form: return "O";
            }
            return "";
        }

        public string Key(Act a) => binds.TryGetValue(a.ToString(), out var k) && k != "" ? k : DefaultKey(a);

        /// Keys that are never given to an action: movement, menus, the slots, the mouse's stand-in.
        public static readonly HashSet<string> Reserved = new HashSet<string>
        {
            "W", "A", "S", "D", "F", "Escape", "Enter", "NumpadEnter", "Return", "KeypadEnter", "F11", "Backspace",
            "UpArrow", "DownArrow", "LeftArrow", "RightArrow",
            "Digit1", "Digit2", "Digit3", "Digit4", "Digit5", "Digit6", "Digit7", "Alpha1", "Alpha2", "Alpha3", "Alpha4", "Alpha5", "Alpha6", "Alpha7",
            "MouseLeft", "MouseRight",
        };

        /// The action other than `a` that is on `key` now, or null.
        public Act? UserOf(string key, Act except)
        {
            foreach (var other in Rebindable)
                if (other != except && Key(other) == key) return other;
            return null;
        }

        /// Put `a` on `key`. An action that already had that key gets `a`'s old one (a swap), so no key is ever lost.
        public bool Bind(Act a, string key)
        {
            if (string.IsNullOrEmpty(key) || Reserved.Contains(key) || Array.IndexOf(Rebindable, a) < 0) return false;
            string old = Key(a);
            foreach (var other in Rebindable)
                if (other != a && Key(other) == key) binds[other.ToString()] = old;
            binds[a.ToString()] = key;
            Version++;
            return true;
        }

        public void ResetKeys() { binds.Clear(); Version++; }

        /// Put one tab of the settings menu back to its defaults.
        public void ResetSection(string tab)
        {
            var d = new Settings();
            switch (tab)
            {
                case "Audio": volume = d.volume; musicVolume = d.musicVolume; sfxVolume = d.sfxVolume; uiVolume = d.uiVolume; break;
                case "Display": fullscreen = d.fullscreen; windowSize = d.windowSize; vsync = d.vsync; fpsCap = d.fpsCap; break;
                case "Gameplay": aimAssist = d.aimAssist; aimSlowdown = d.aimSlowdown; stickDeadzone = d.stickDeadzone; vibration = d.vibration; numbers = d.numbers; break;
                case "Access": shake = d.shake; reduceFlashing = d.reduceFlashing; statusLabels = d.statusLabels; sprintToggle = d.sprintToggle; pixelScale = d.pixelScale; break;
                case "Keys": ResetKeys(); break;
            }
            Version++;
        }

        /// A sound's loudness after the volume settings, in decibels (null: silent).
        public float? Db(string sound, float db)
        {
            float v = volume * (sound.StartsWith("ui") ? uiVolume : sfxVolume);
            if (v <= 0.001f) return null;
            return db + 20f * MathF.Log10(v);
        }

        /// Whether floating text is shown under the damage-number setting.
        public bool ShowText(string text)
        {
            if (numbers == "all" || text.Length == 0) return true;
            bool number = char.IsDigit(text[0]);
            if (!number) return true;                 // words ("PERFECT", "immune") are always shown
            if (numbers == "off") return false;
            return text.EndsWith("!");                // "big": criticals only
        }

        public JObj ToJson()
        {
            var b = new JObj();
            foreach (var kv in binds) b[kv.Key] = kv.Value;
            return new JObj
            {
                { "volume", (double)volume }, { "music", (double)musicVolume }, { "sfx", (double)sfxVolume }, { "ui", (double)uiVolume },
                { "fullscreen", fullscreen }, { "window_size", windowSize }, { "vsync", vsync }, { "fps_cap", fpsCap }, { "pixel_scale", pixelScale },
                { "aim_assist", aimAssist }, { "aim_slowdown", (double)aimSlowdown }, { "stick_deadzone", (double)stickDeadzone },
                { "shake", (double)shake }, { "reduce_flashing", reduceFlashing }, { "numbers", numbers }, { "sprint_toggle", sprintToggle },
                { "status_labels", statusLabels }, { "vibration", vibration }, { "story_seen", storySeen }, { "binds", b },
            };
        }

        public static Settings FromJson(string text)
        {
            var s = new Settings();
            if (string.IsNullOrEmpty(text)) return s;
            try
            {
                var o = Json.ParseObj(text);
                if (o == null) return s;
                float F(string k, float def, float lo, float hi)
                {
                    float v = o.Float(k, def);
                    return float.IsNaN(v) || float.IsInfinity(v) ? def : Mth.Clamp(v, lo, hi);
                }
                s.volume = F("volume", 1f, 0f, 1f);
                s.musicVolume = F("music", 0.8f, 0f, 1f);
                s.sfxVolume = F("sfx", 1f, 0f, 1f);
                s.uiVolume = F("ui", 1f, 0f, 1f);
                s.fullscreen = Mth.Clamp(o.Int("fullscreen", -1), -1, 1);
                s.windowSize = Mth.Clamp(o.Int("window_size", 1), 0, WindowW.Length - 1);
                s.vsync = !o.Has("vsync") || o.Bool("vsync");
                int cap = o.Int("fps_cap", 0);
                s.fpsCap = Array.IndexOf(FpsCaps, cap) >= 0 ? cap : 0;
                s.pixelScale = Mth.Clamp(o.Int("pixel_scale", 0), 0, 8);
                int aim = o.Int("aim_assist", 1);
                s.aimAssist = aim >= 0 && aim <= 2 ? aim : 1;
                s.aimSlowdown = F("aim_slowdown", 0.5f, 0f, 1f);
                s.stickDeadzone = F("stick_deadzone", 0.3f, 0.1f, 0.5f);
                s.shake = F("shake", 1f, 0f, 1f);
                s.reduceFlashing = o.Bool("reduce_flashing");
                string n = o.Str("numbers", "all");
                s.numbers = n == "big" || n == "off" ? n : "all";
                s.sprintToggle = o.Bool("sprint_toggle");
                s.statusLabels = o.Bool("status_labels");
                s.vibration = !o.Has("vibration") || o.Bool("vibration");
                s.storySeen = o.Bool("story_seen");
                var b = o.Obj("binds");
                if (b != null)
                    foreach (var kv in b)
                    {
                        string key = b.Str(kv.Key);
                        if (Enum.TryParse<Act>(kv.Key, out var a) && Array.IndexOf(Rebindable, a) >= 0 && key.Length > 0 && !Reserved.Contains(key)) s.binds[kv.Key] = key;
                    }
            }
            catch (Exception) { return new Settings(); }
            return s;
        }
    }

    /// Changing a key: waits for the key, refuses the reserved ones, and
    /// asks before taking a key another action uses (the two then swap, so
    /// no action is ever left without a key). Used by the settings menu and
    /// the Controls screen.
    public sealed class Rebinder
    {
        public Act? waiting;                // the action waiting for its new key
        public Act? clash;                  // the action already on the pressed key (asking before swapping)
        public string clashKey = "";
        public string note = "";
        bool focusModal, skip;
        Game g;

        public bool Active => waiting != null;

        public void Begin(Game game, Act a)
        {
            g = game;
            waiting = a;
            clash = null;
            note = "";
            focusModal = true;
            skip = true;
        }

        public void Cancel()
        {
            waiting = null;
            clash = null;
            note = "";
        }

        /// Read the key pressed this frame. Returns true when a binding changed.
        public bool Step(Game game)
        {
            g = game;
            if (waiting == null || clash != null) return false;
            if (skip) { skip = false; return false; }      // the key that chose the action is not its new key
            string k = g.LastKey;
            if (string.IsNullOrEmpty(k)) return false;
            if (k == "Escape") { Cancel(); return false; }
            if (Settings.Reserved.Contains(k))
            {
                note = Game.KeyWord(k) + " is kept for movement and menus. Try another key.";
                g.Sfx("ui_error");
                return false;
            }
            if (g.Settings.Key(waiting.Value) == k) { Cancel(); return false; }
            var other = g.Settings.UserOf(k, waiting.Value);
            if (other != null)
            {
                clash = other;
                clashKey = k;
                focusModal = true;
                return false;
            }
            return Apply(k);
        }

        bool Apply(string k)
        {
            bool ok = g.Settings.Bind(waiting.Value, k);
            if (ok) g.Toast(Game.ActionName(waiting.Value) + ": " + Game.KeyWord(k));
            Cancel();
            return ok;
        }

        /// The box over the menu. Returns true when a binding changed. Call it
        /// last in the panel's Build, with the rest of the panel muted.
        public bool Draw(Gui ui, int w, int h)
        {
            if (waiting == null) return false;
            var a = waiting.Value;
            bool changed = false;
            ui.r.Rect(0, 0, w, h, new Rgba(0.09f, 0.07f, 0.11f, 0.45f));
            var box = new RectF(MathF.Round(w * 0.5f - 120), MathF.Round(h * 0.5f - 34), 240, 68);
            ui.r.Box("panel", box);
            float x = box.x + 12, y = box.y + 10;
            if (focusModal) { ui.Focus(ui.NextIndex); focusModal = false; }
            ui.Trap(ui.NextIndex, clash != null ? 2 : 1);
            if (clash == null)
            {
                ui.Label("Press a key for " + Game.ActionName(a), x, y, Ink.Text);
                ui.Label("Now: " + Game.KeyWord(g.Settings.Key(a)) + "    Esc cancels", x, y + 11, Ink.Muted);
                if (note.Length > 0) ui.Label(note, x, y + 22, Ink.Red);
                if (ui.Button(new RectF(box.Right - 82, box.Bottom - Gui.ButtonH - 6, 70, Gui.ButtonH), "Cancel")) Cancel();
            }
            else
            {
                ui.Label(Game.KeyWord(clashKey) + " already does " + Game.ActionName(clash.Value) + ".", x, y, Ink.Red);
                ui.Label("Swap? " + Game.ActionName(clash.Value) + " would move to " + Game.KeyWord(g.Settings.Key(a)) + ".", x, y + 11, Ink.Text);
                if (ui.Button(new RectF(box.x + 12, box.Bottom - Gui.ButtonH - 6, 70, Gui.ButtonH), "Swap")) changed = Apply(clashKey);
                if (ui.Button(new RectF(box.Right - 82, box.Bottom - Gui.ButtonH - 6, 70, Gui.ButtonH), "Keep")) Cancel();
            }
            return changed;
        }
    }

    /// The settings menu: sound, the screen, aiming, comfort and the keyboard.
    public sealed class SettingsPanel : Panel
    {
        public static readonly string[] Tabs = { "Audio", "Display", "Gameplay", "Access", "Keys" };
        static readonly string[] TabNames = { "Audio", "Display", "Gameplay", "Accessibility", "Keys" };
        public string tab = "Audio";
        public readonly Rebinder rebind = new Rebinder();
        string confirmReset;            // the tab waiting for "reset to defaults?"
        bool resetFocus, wasModal;
        int modalReturn;                // the row that opened a box gets the focus back when it closes

        // a display change waits for the player to keep it; otherwise it goes back by itself
        public float displayT;
        int oldFullscreen, oldWindow;
        public const float DisplayConfirmSeconds = 12f;

        public SettingsPanel() { name = "settings"; }

        public bool ConfirmingDisplay => displayT > 0f;

        public override bool OnBack()
        {
            if (rebind.Active) { rebind.Cancel(); return true; }
            if (confirmReset != null) { confirmReset = null; return true; }
            if (displayT > 0f) { RevertDisplay(); return true; }
            return false;
        }

        public override void OnClosed()
        {
            if (displayT > 0f) RevertDisplay();
        }

        void ChangeDisplay(Action change)
        {
            if (displayT <= 0f) { oldFullscreen = g.Settings.fullscreen; oldWindow = g.Settings.windowSize; }
            change();
            g.ApplyDisplay();
            displayT = DisplayConfirmSeconds;
        }

        public void KeepDisplay() { displayT = 0f; g.SaveSettings(); }

        public void RevertDisplay()
        {
            displayT = 0f;
            g.Settings.fullscreen = oldFullscreen;
            g.Settings.windowSize = oldWindow;
            g.ApplyDisplay();
            g.SaveSettings();
            g.Toast("Display settings put back.");
        }

        int EffectiveFullscreen => g.Settings.fullscreen >= 0 ? g.Settings.fullscreen : (g.Host.IsFullscreen() ? 1 : 0);

        public override void Build(Gui ui, int w, int h)
        {
            var S = g.Settings;
            float dt = Delta();
            if (displayT > 0f)
            {
                displayT -= dt;
                if (displayT <= 0f) RevertDisplay();
            }
            int focusAtStart = ui.Focused;
            bool modal = rebind.Active || confirmReset != null || displayT > 0f;
            if (!modal && wasModal) { ui.Focus(modalReturn); focusAtStart = modalReturn; }
            if (modal) ui.Mute();
            int cw = 330;
            var c = Open(ui, w, h, cw + 20, 16 + 4 + 10 * 15 + 4 + 22 + 4 + Gui.ButtonH, "Settings");
            // the tabs (a controller's left shoulder steps through them too)
            float tx = c.x;
            for (int i = 0; i < Tabs.Length; i++)
            {
                float tw = (cw - 4 * 3) / Tabs.Length;
                var rc = new RectF(MathF.Round(tx), c.y, MathF.Round(tw), 15);
                ui.r.Box(tab == Tabs[i] ? "tab_active" : "tab", rc);
                if (ui.Item(rc, out bool lit, "The " + TabNames[i].ToLowerInvariant() + " settings.") && tab != Tabs[i]) { tab = Tabs[i]; rebind.Cancel(); }
                if (lit && tab != Tabs[i]) ui.r.Box("hover", new RectF(rc.x + 2, rc.y + 2, rc.w - 4, rc.h - 4));
                if (lit && ui.KeyNav) ui.r.Box("focus", rc);
                ui.r.Text(TabNames[i], MathF.Round(rc.x + (rc.w - ui.Small.Width(TabNames[i])) * 0.5f), rc.y + 4, tab == Tabs[i] ? Ink.Text : Ink.Muted, false);
                tx += tw + 3;
            }
            if (ui.UsingGamepad && ui.Pressed(Act.SlotNext) && !modal)
            {
                tab = Tabs[(Array.IndexOf(Tabs, tab) + 1) % Tabs.Length];
                g.Sfx("ui");
            }
            float y = c.y + 22;
            float x = c.x + 4, rw = cw - 8;
            bool changed = false;
            switch (tab)
            {
                case "Audio":
                {
                    if (ui.Slider(x, y, rw, "Master", ref S.volume, 0.05f, Pct(S.volume), "Everything the game plays.")) { changed = true; g.Sfx("pickup"); g.Music.Preview(); }
                    y += 15;
                    if (ui.Slider(x, y, rw, "Music", ref S.musicVolume, 0.05f, Pct(S.musicVolume), "The soundtrack. While you change it the music plays clearly, without the pause muffling it.")) { changed = true; g.Music.Preview(); }
                    y += 15;
                    if (ui.Slider(x, y, rw, "Effects", ref S.sfxVolume, 0.05f, Pct(S.sfxVolume), "Shots, hits, footsteps and the world.")) { changed = true; g.Sfx("hit"); }
                    y += 15;
                    if (ui.Slider(x, y, rw, "Menus", ref S.uiVolume, 0.05f, Pct(S.uiVolume), "The clicks and ticks of the menus.")) { changed = true; g.Sfx("ui"); }
                    y += 15;
                    ui.Label("Now playing: " + (g.Music.Track.Length > 0 ? MusicTitle(g.Music.Track) : "silence"), x, y + 4, Ink.Muted);
                    break;
                }
                case "Display":
                {
                    int fs = EffectiveFullscreen;
                    int d = ui.Choice(x, y, rw, "Screen", fs == 1 ? "Full screen" : "Window", "Full screen or a window. Also F11. You have " + (int)DisplayConfirmSeconds + " seconds to keep a change, or it goes back by itself.");
                    if (d != 0) ChangeDisplay(() => S.fullscreen = fs == 1 ? 0 : 1);
                    y += 15;
                    d = ui.Choice(x, y, rw, "Window size", Settings.WindowW[S.windowSize] + " x " + Settings.WindowH[S.windowSize] + (fs == 1 ? " (in a window)" : ""), "The size of the window when not in full screen.");
                    if (d != 0) ChangeDisplay(() => S.windowSize = (S.windowSize + d + Settings.WindowW.Length) % Settings.WindowW.Length);
                    y += 15;
                    if (ui.Toggle(x, y, rw, "VSync", ref S.vsync, "Waits for the screen before showing each frame: no tearing. Turn it off to use the frame limit.")) { changed = true; g.ApplyDisplay(); }
                    y += 15;
                    int fi = Math.Max(0, Array.IndexOf(Settings.FpsCaps, S.fpsCap));
                    d = ui.Choice(x, y, rw, "Frame limit", S.fpsCap == 0 ? "None" : S.fpsCap + " per second", S.vsync ? "Used when VSync is off (VSync already limits frames to the screen's rate)." : "The most frames a second the game draws. Lower saves power.");
                    if (d != 0) { S.fpsCap = Settings.FpsCaps[(fi + d + Settings.FpsCaps.Length) % Settings.FpsCaps.Length]; changed = true; g.ApplyDisplay(); }
                    y += 15;
                    ui.Label("The picture keeps its pixels square at every size.", x, y + 4, Ink.Muted);
                    break;
                }
                case "Gameplay":
                {
                    int d = ui.Choice(x, y, rw, "Aim assist", Settings.AimNames[S.aimAssist], "Controller only. When you already aim close to an enemy you can see, the aim bends toward it a little. It never aims or fires for you, never looks through walls, and the mouse is never touched.");
                    if (d != 0) { S.aimAssist = (S.aimAssist + d + 3) % 3; changed = true; }
                    y += 15;
                    if (ui.Slider(x, y, rw, "Aim slowdown", ref S.aimSlowdown, 0.1f, Pct(S.aimSlowdown), "Controller only. How much the aim lingers on a target as the stick sweeps past it (with aim assist on).")) changed = true;
                    y += 15;
                    if (ui.Slider(x, y, rw, "Stick dead zone", ref S.stickDeadzone, 0.05f, Pct(S.stickDeadzone), "How far the right stick must move before it aims. Raise it if the aim drifts by itself.", 0.1f, 0.5f)) changed = true;
                    y += 15;
                    bool vib = S.vibration;
                    if (ui.Toggle(x, y, rw, "Controller vibration", ref S.vibration, "Rumble when hurt, on a perfect dodge, a full charge and a keeper's fall.")) { changed = true; if (S.vibration && !vib) g.PreviewRumble(); }
                    y += 15;
                    string[] nums = { "all", "big", "off" };
                    int ni = Math.Max(0, Array.IndexOf(nums, S.numbers));
                    d = ui.Choice(x, y, rw, "Damage numbers", ni == 0 ? "All" : ni == 1 ? "Criticals only" : "Off", "Numbers over what you hit. Words such as PERFECT are always shown.");
                    if (d != 0) { S.numbers = nums[(ni + d + 3) % 3]; changed = true; }
                    y += 15;
                    break;
                }
                case "Access":
                {
                    if (ui.Slider(x, y, rw, "Screen shake", ref S.shake, 0.1f, Pct(S.shake), "How hard the screen shakes on big hits. 0% turns it off.")) changed = true;
                    y += 15;
                    if (ui.Toggle(x, y, rw, "Reduce flashing", ref S.reduceFlashing, "Softer hit flashes and fewer bright screen effects.")) changed = true;
                    y += 15;
                    if (ui.Toggle(x, y, rw, "Status letters", ref S.statusLabels, "Every status also shows a letter, so none is told apart by colour alone.")) changed = true;
                    y += 15;
                    int d = ui.Choice(x, y, rw, "Sprint", S.sprintToggle ? "Press to toggle" : "Hold", "Hold the sprint button, or press it once to run and again to walk.");
                    if (d != 0) { S.sprintToggle = !S.sprintToggle; changed = true; }
                    y += 15;
                    d = ui.Choice(x, y, rw, "Picture size", S.pixelScale == 0 ? "Largest that fits" : S.pixelScale + "x (if it fits)", "Bigger makes the whole picture and its text larger. Smaller shows more of the world. Pixels stay square.");
                    if (d != 0) { S.pixelScale = (S.pixelScale + d + 7) % 7; changed = true; }
                    y += 15;
                    if (ui.Button(new RectF(x, y + 2, 110, Gui.ButtonH), "Change keys")) tab = "Keys";
                    ui.Label("Every key can be moved.", x + 116, y + 7, Ink.Muted);
                    break;
                }
                default:
                {
                    if (!rebind.Active) changed |= false;
                    ui.Label("Choose an action, then press its new key. Mouse side buttons and the wheel click work too.", x, y, Ink.Muted);
                    y += 12;
                    int col = 0;
                    float y0 = y;
                    foreach (var a in Settings.Rebindable)
                    {
                        float kx = x + col * 164;
                        ui.r.Text(Game.ActionName(a), kx, y + 2, Ink.Text, false);
                        if (ui.Button(new RectF(kx + 92, y, 66, 12), rebind.waiting == a ? "..." : Game.KeyWord(S.Key(a)))) rebind.Begin(g, a);
                        y += 13;
                        if (col == 0 && y > y0 + 13 * 9.5f) { col = 1; y = y0; }
                    }
                    break;
                }
            }
            // the help line: what the thing under the pointer or the focus does
            float hy = c.Bottom - Gui.ButtonH - 26;
            ui.Divider(c.x, hy - 4, c.w);
            string help = ui.Tip.Length > 0 ? ui.Tip : (ui.UsingGamepad ? g.PadHelp("move", "change", "back") + "   " + Game.PadWords("LB", g.PadKind) + ": next tab" : "Click, drag or use the arrow keys. Esc goes back.");
            ui.Para(help, c.x, hy, (int)c.w, Ink.Muted);
            if (ui.Button(new RectF(c.x, c.Bottom - Gui.ButtonH, 110, Gui.ButtonH), "Reset " + TabNames[Array.IndexOf(Tabs, tab)].ToLowerInvariant())) { confirmReset = tab; resetFocus = true; }
            if (ui.Button(new RectF(c.Right - 70, c.Bottom - Gui.ButtonH, 70, Gui.ButtonH), "Done")) { rebind.Cancel(); g.ClosePanel(); }
            if (modal) ui.Unmute();

            // boxes over the menu
            if (rebind.Active)
            {
                if (rebind.Step(g)) changed = true;
                if (rebind.Draw(ui, w, h)) changed = true;
            }
            else if (confirmReset != null)
            {
                var box = Modal(ui, w, h, 64);
                if (resetFocus) { ui.Focus(ui.NextIndex); resetFocus = false; }
                ui.Trap(ui.NextIndex, 2);
                ui.Label("Put the " + TabNames[Array.IndexOf(Tabs, confirmReset)].ToLowerInvariant() + " settings back to their defaults?", box.x + 12, box.y + 12, Ink.Text);
                if (ui.Button(new RectF(box.x + 12, box.Bottom - Gui.ButtonH - 8, 70, Gui.ButtonH), "Reset"))
                {
                    bool display = confirmReset == "Display";
                    S.ResetSection(confirmReset);
                    if (display || confirmReset == "Access") g.ApplyDisplay();
                    confirmReset = null;
                    changed = true;
                    g.Toast("Settings reset.");
                }
                else if (ui.Button(new RectF(box.Right - 82, box.Bottom - Gui.ButtonH - 8, 70, Gui.ButtonH), "Cancel")) confirmReset = null;
            }
            else if (displayT > 0f)
            {
                var box = Modal(ui, w, h, 64);
                ui.Trap(ui.NextIndex, 2);
                ui.Label("Keep these display settings?", box.x + 12, box.y + 10, Ink.Text);
                ui.Label("Going back in " + (int)MathF.Ceiling(displayT) + " seconds.", box.x + 12, box.y + 21, Ink.Accent);
                if (ui.Button(new RectF(box.x + 12, box.Bottom - Gui.ButtonH - 8, 70, Gui.ButtonH), "Keep")) KeepDisplay();
                else if (ui.Button(new RectF(box.Right - 82, box.Bottom - Gui.ButtonH - 8, 70, Gui.ButtonH), "Go back")) RevertDisplay();
            }
            if (changed) g.SaveSettings();
            bool nowModal = rebind.Active || confirmReset != null || displayT > 0f;
            if (nowModal && !modal) modalReturn = focusAtStart;
            if (modal && !nowModal) ui.Focus(modalReturn);
            wasModal = nowModal;
        }

        static RectF Modal(Gui ui, int w, int h, int height)
        {
            ui.r.Rect(0, 0, w, h, new Rgba(0.09f, 0.07f, 0.11f, 0.45f));
            var box = new RectF(MathF.Round(w * 0.5f - 130), MathF.Round(h * 0.5f - height * 0.5f), 260, height);
            ui.r.Box("panel", box);
            return box;
        }

        static string Pct(float v) => Mth.RoundToInt(v * 100f) + "%";

        public static string MusicTitle(string track)
        {
            switch (track)
            {
                case "title": return "Farrowgate";
                case "farm_day": return "The Farm by Day";
                case "farm_night": return "The Farm at Night";
                case "explore_shallow": return "The Cuttings";
                case "explore_deep": return "Deeper Rows";
                case "explore_abyss": return "Below the Roots";
                case "combat_a": return "Skirmish";
                case "combat_b": return "Skirmish II";
                case "elite": return "A Worthy Foe";
                case "boss_a": return "The Keeper";
                case "boss_b": return "The Keeper II";
                case "boss_final": return "The First Arch";
                case "sanctum": return "The Sanctum";
            }
            return track;
        }
    }
}
