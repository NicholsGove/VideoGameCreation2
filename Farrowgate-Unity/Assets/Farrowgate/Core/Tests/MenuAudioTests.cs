// Tests for the pause menu, the Controls screen, the settings, the music
// director, achievements and controller aim assist.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class MenuAudioTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("pause: every entry opens something real; a page comes back to the menu with its entry in focus", PausePages);
            Add("pause: opened and closed fifty times it never sticks, and the world moves again", PauseRepeat);
            Add("pause: the way home by anchor stake (locked without stakes or in a keeper's fight)", PauseHome);
            Add("pause: Quit to title asks first, and B takes the question away", PauseQuit);
            Add("controls: the pictures show the real keys, a rebind moves the light, each pad in its own names", Controls);
            Add("settings: new settings are kept, broken values pulled back, old files still load, a tab resets", SettingsFile);
            Add("settings: the pad changes a setting and it is saved; Esc goes back", SettingsPanelPad);
            Add("settings: a display change goes back by itself unless it is kept", DisplayRevert);
            Add("settings: taking a key another action uses asks first, then swaps", RebindClash);
            Add("music: the farm by day and night, the floors by depth, a fight, an elite, a keeper, the last keeper", MusicStates);
            Add("music: pausing ducks and muffles without restarting; stings never pile up; a keeper's music is not interrupted", MusicPauseStings);
            Add("aim assist: controller only, gentle, never through walls, never onto the dead, never steals the aim", AimAssist);
            Add("achievements: an older save is recorded quietly; a new one is announced once", AchievementsTest);
            Add("art: no picture sheet is too big for the graphics card to load", SheetSizes);
            return t;
        }

        /// Unity refuses textures past 8192 pixels on a side; the editor
        /// checks never upload them, so only a built game would find out.
        static void SheetSizes(IFiles files)
        {
            const int Max = 8192;
            var sheets = new List<string> { "art/world/props.png", "art/world/tiles.png", "art/items/icons.png", "art/items/weapons.png", "art/ui/ui.png", "art/ui/devices.png" };
            foreach (var kv in Json.ParseObj(files.Text("art/enemies/enemies.json"))) sheets.Add("art/enemies/" + kv.Key + ".png");
            foreach (var kv in Json.ParseObj(files.Text("art/bosses/bosses.json"))) sheets.Add("art/bosses/" + kv.Key + ".png");
            foreach (var path in sheets)
            {
                if (!files.Exists(path)) continue;
                var b = files.Bytes(path);
                int w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19];
                int h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23];
                Rig.Check(w <= Max && h <= Max, path + " is " + w + "x" + h + ", over " + Max);
            }
        }

        static Floor OnFloor(Rig r, int n)
        {
            var g = r.g;
            g.Run = new RunState(1, n);
            g.Run.BeginFloor(n);
            g.LoadMap("floor");
            var fl = (Floor)g.Map;
            // a quiet floor: its enemies are taken away before they can notice anyone
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            r.Frames(3);
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            r.Frames(2);
            return fl;
        }

        static void Choose(Rig r, string label)
        {
            var p = r.g.Panel as PausePanel;
            Rig.Check(p != null, "the pause menu is open");
            int i = p.buttons.FindIndex(b => b.label == label);
            Rig.Check(i >= 0, "the pause menu has " + label);
            for (int k = r.g.Gui.Focused; k < i; k++) r.Press(Act.UiDown);
            Rig.Check(r.g.Gui.Focused == i, "the focus reaches " + label + " (" + r.g.Gui.Focused + " for " + i + ")");
            r.Press(Act.UiAccept);
        }

        // ------------------------------------------------------------ pause

        static void PausePages(IFiles files)
        {
            var r = new Rig(files, 1) { awakening = true };
            r.NewGame("Pauser");
            var g = r.g;
            g.Powers.Awaken("knight", new Rng(1));
            g.P.powers.pendingElement.Clear();
            r.Frames(3);
            r.ClosePanels();
            r.Press(Act.Pause);
            var p = g.Panel as PausePanel;
            Rig.Check(p != null, "the pause key opens the pause menu");
            foreach (var want in new[] { "Resume", "Pack & gear", "Abilities", "Class & powers", "Journal", "Bestiary", "Achievements", "Saved builds", "Controls", "Settings", "Save game", "Quit to title", "Quit game" })
                Rig.Check(p.buttons.Exists(b => b.label == want), "the menu has " + want);
            Rig.Check(!p.buttons.Exists(b => b.label == "Return to farm"), "at home there is no way home to offer");
            foreach (var e in p.entries) Rig.Check(e.locked.Length == 0, e.label + " can be used");
            var pages = new Dictionary<string, Type>
            {
                { "Pack & gear", typeof(InventoryPanel) }, { "Abilities", typeof(AbilitiesPanel) }, { "Class & powers", typeof(ClassPanel) },
                { "Journal", typeof(JournalPanel) }, { "Bestiary", typeof(BestiaryPanel) }, { "Achievements", typeof(TrophyPanel) },
                { "Saved builds", typeof(BuildsPanel) }, { "Controls", typeof(ControlsPanel) }, { "Settings", typeof(SettingsPanel) },
            };
            foreach (var kv in pages)
            {
                g.OpenPause(0);
                r.Frames(1);
                int i = ((PausePanel)g.Panel).buttons.FindIndex(b => b.label == kv.Key);
                Choose(r, kv.Key);
                Rig.Check(g.Panel != null && g.Panel.GetType() == kv.Value, kv.Key + " opens " + kv.Value.Name + " (got " + (g.Panel == null ? "nothing" : g.Panel.GetType().Name) + ")");
                r.Frames(2);
                r.Press(Act.UiCancel);
                Rig.Check(g.Panel is PausePanel, "B on " + kv.Key + " goes back to the pause menu");
                r.Frames(1);
                Rig.Check(g.Gui.Focused == i, "with " + kv.Key + " still in focus (" + g.Gui.Focused + ")");
            }
            // Save game saves and closes
            int writes = r.host.writes;
            Choose(r, "Save game");
            Rig.Check(g.Panel == null && r.host.writes > writes, "Save game saves");
            // Resume
            g.OpenPause(0);
            r.Frames(1);
            r.Press(Act.UiAccept);
            Rig.Check(g.Panel == null, "Resume closes the menu");
            // a page that cannot be used says so and stays shut
            g.P.powers.awakened = false;
            g.OpenPause(0);
            r.Frames(1);
            var cls = ((PausePanel)g.Panel).entries.Find(e => e.label == "Class & powers");
            Rig.Check(cls.locked.Length > 0, "before the awakening, the class page is locked and says why");
            Choose(r, "Class & powers");
            Rig.Check(g.Panel is PausePanel, "and choosing it opens nothing");
            g.ClosePanel();
        }

        static void PauseRepeat(IFiles files)
        {
            var r = new Rig(files, 2);
            r.NewGame("Toggler");
            var g = r.g;
            for (int i = 0; i < 50; i++)
            {
                r.Press(Act.Pause);
                Rig.Check(g.Panel is PausePanel, "open " + i);
                r.Press(Act.Pause);
                Rig.Check(g.Panel == null, "closed " + i);
            }
            Rig.Check(!g.ReturnToPause, "nothing is left waiting to reopen the menu");
            float clock = g.Clock;
            r.Frames(10);
            Rig.Check(g.Clock > clock, "the world moves again");
            r.Press(Act.Pause);
            clock = g.Clock;
            r.Frames(10);
            Rig.Check(g.Clock == clock, "and stands still while the menu is open");
            g.ClosePanel();
        }

        static void PauseHome(IFiles files)
        {
            var r = new Rig(files, 3);
            r.NewGame("Homebody");
            var g = r.g;
            var fl = OnFloor(r, 2);
            g.P.anchors = 0;
            g.OpenPause(0);
            r.Frames(1);
            var home = ((PausePanel)g.Panel).entries.Find(e => e.label == "Return to farm");
            Rig.Check(home != null && home.locked.Length > 0, "on a floor with no stakes the way home is offered but locked");
            g.ClosePanel();
            fl.arenaState = "fight";
            g.P.anchors = 2;
            Rig.Check(g.AnchorFromPauseBlock().Length > 0, "not in a keeper's fight");
            fl.arenaState = "idle";
            g.OpenPause(0);
            r.Frames(1);
            Choose(r, "Return to farm");
            Rig.Check(g.Panel is PausePanel, "it asks first");
            r.Press(Act.UiAccept);
            r.WaitIdle();
            Rig.Check(g.Map is Home && g.P.anchors == 1, "yes: one stake used, and home (" + g.P.anchors + ")");
            r.ClosePanels();
        }

        static void PauseQuit(IFiles files)
        {
            var r = new Rig(files, 4);
            r.NewGame("Leaver");
            var g = r.g;
            g.OpenPause(0);
            r.Frames(1);
            Choose(r, "Quit to title");
            Rig.Check(g.Panel is PausePanel && g.Map != null, "Quit to title asks first");
            r.Press(Act.UiCancel);
            Rig.Check(g.Panel is PausePanel && g.Map != null, "B takes the question away, the menu stays");
            r.Press(Act.UiAccept);
            Rig.Check(g.Panel is PausePanel, "the question again (" + (g.Panel == null ? "none" : g.Panel.name) + ")");
            r.Press(Act.UiAccept);
            Rig.Check(g.Panel is TitlePanel && g.Map == null, "yes: the title screen");
        }

        // ------------------------------------------------------------ controls

        static void Controls(IFiles files)
        {
            var r = new Rig(files, 5);
            r.NewGame("Pointer");
            var g = r.g;
            var art = ControlsPanel.Art(g);
            Rig.Check(art != null, "the device pictures load");
            foreach (var k in new[] { "W", "Space", "LeftShift", "Escape", "F11", "MouseLeft", "MouseRight", "MouseMiddle", "MouseBack", "Digit1", "UpArrow", "Enter" })
                Rig.Check(art.keys.ContainsKey(k), "the keyboard picture has " + k);
            foreach (var b in new[] { "l2", "r2", "l1", "r1", "cross", "circle", "square", "triangle", "create", "options", "touchpad", "ls", "rs", "dpad_up" })
                Rig.Check(art.ps.ContainsKey(b), "the DualSense picture has " + b);
            foreach (var b in new[] { "lt", "rt", "a", "b", "x", "y", "view", "menu", "ls", "rs", "dpad_down" })
                Rig.Check(art.xb.ContainsKey(b), "the Xbox picture has " + b);
            foreach (var e in ControlsPanel.KeyEntries(g))
                foreach (var k in e.keys) Rig.Check(art.keys.ContainsKey(k), e.label + "'s key " + k + " is on the picture");
            // the screen follows the device
            r.input.usingGamepad = true;
            r.input.padKind = "xbox";
            g.ShowControls();
            r.Frames(2);
            var cp = (ControlsPanel)g.Panel;
            Rig.Check(cp.page == "xbox", "with an Xbox pad it opens on the Xbox page (" + cp.page + ")");
            r.input.padKind = "ps5";
            r.Frames(2);
            Rig.Check(cp.page == "ps", "a DualSense takes it to the PlayStation page");
            r.input.usingGamepad = false;
            r.Frames(2);
            Rig.Check(cp.page == "kbm", "the keyboard takes it to the keyboard page");
            foreach (var page in ControlsPanel.Pages)
            {
                cp.page = page;
                cp.layer = !cp.layer;
                r.Frames(2);
            }
            Rig.Check(g.ProblemCount == 0, "every page draws without a problem (" + g.LastProblem + ")");
            // the pads in their own words
            ControlsPanel.PadCallouts("ps", out var left, out var right, out var below);
            Rig.Check(left.Exists(c => c.name == "L2") && right.Exists(c => c.name == "Cross" && c.label.StartsWith("Interact") && c.layerLabel == "Class power"), "PlayStation: L2, and Cross interacts (with L2: class power)");
            Rig.Check(right.Exists(c => c.name == "Options" && c.label == "Pause") && left.Exists(c => c.name == "Create" && c.label == "Pack") && below != null, "Options pauses, Create and the touchpad open the pack");
            Rig.Check(!right.Exists(c => c.name == "A") && !left.Exists(c => c.name == "LT"), "and no Xbox names on the PlayStation page");
            ControlsPanel.PadCallouts("xbox", out left, out right, out below);
            Rig.Check(right.Exists(c => c.name == "A") && left.Exists(c => c.name == "LT") && below == null, "Xbox: A and LT");
            // a rebind shows at once
            var reload = ControlsPanel.KeyEntries(g).Find(e => e.act == Act.Reload);
            Rig.Check(reload.chip == "R" && reload.keys[0] == "R", "Reload is on R");
            g.Settings.Bind(Act.Reload, "K");
            reload = ControlsPanel.KeyEntries(g).Find(e => e.act == Act.Reload);
            Rig.Check(reload.chip == "K" && reload.keys[0] == "K", "after a rebind the picture lights K for Reload");
            g.Settings.Bind(Act.Heal, "MouseBack");
            var heal = ControlsPanel.KeyEntries(g).Find(e => e.act == Act.Heal);
            Rig.Check(heal.keys[0] == "MouseBack" && heal.chip == "Mouse 4", "a mouse side button can carry an action, and shows on the mouse");
            Rig.Check(((ControlsPanel)g.Panel).Text.Contains("Reload: K"), "the list says so too");
            g.ClosePanel();
        }

        // ------------------------------------------------------------ settings

        static void SettingsFile(IFiles files)
        {
            var d = new Settings();
            Rig.Check(d.aimAssist == 1 && d.musicVolume > 0f && d.vsync && d.fullscreen == -1 && d.pixelScale == 0, "the defaults: aim assist low, music on, VSync on, the screen as launched");
            var s = new Settings { musicVolume = 0.3f, aimAssist = 2, aimSlowdown = 0.8f, stickDeadzone = 0.2f, fullscreen = 1, windowSize = 2, vsync = false, fpsCap = 144, pixelScale = 2, shake = 0.4f };
            s.Bind(Act.Heal, "MouseForward");
            var back = Settings.FromJson(Json.Write(s.ToJson()));
            Rig.Check(Math.Abs(back.musicVolume - 0.3f) < 1e-4f && back.aimAssist == 2 && Math.Abs(back.aimSlowdown - 0.8f) < 1e-4f && Math.Abs(back.stickDeadzone - 0.2f) < 1e-4f, "music and aiming are kept");
            Rig.Check(back.fullscreen == 1 && back.windowSize == 2 && !back.vsync && back.fpsCap == 144 && back.pixelScale == 2 && back.Key(Act.Heal) == "MouseForward", "the screen and the keys are kept");
            var bad = Settings.FromJson("{\"music\": 7, \"aim_assist\": 9, \"fps_cap\": 77, \"stick_deadzone\": -3, \"window_size\": 99, \"fullscreen\": 5, \"pixel_scale\": -2, \"volume\": -1, \"binds\": {\"Reload\": \"W\", \"Nonsense\": \"K\"}}");
            Rig.Check(bad.musicVolume == 1f && bad.aimAssist == 1 && bad.fpsCap == 0 && Math.Abs(bad.stickDeadzone - 0.1f) < 1e-4f && bad.windowSize == Settings.WindowW.Length - 1 && bad.fullscreen == 1 && bad.pixelScale == 0 && bad.volume == 0f,
                "out-of-range values are pulled back into range");
            Rig.Check(bad.Key(Act.Reload) == "R" && bad.binds.Count == 0, "a reserved key or an unknown action in the file is ignored");
            var old = Settings.FromJson("{\"volume\": 0.5, \"sfx\": 0.7, \"shake\": 0.2, \"vibration\": false, \"binds\": {\"Power\": \"K\"}}");
            Rig.Check(Math.Abs(old.volume - 0.5f) < 1e-4f && Math.Abs(old.shake - 0.2f) < 1e-4f && !old.vibration && old.Key(Act.Power) == "K", "a file from before keeps its values");
            Rig.Check(old.aimAssist == 1 && Math.Abs(old.musicVolume - 0.8f) < 1e-4f && old.vsync, "and the new settings start at their defaults");
            Rig.Check(Settings.FromJson("not json at all").aimAssist == 1 && Settings.FromJson(null).vsync, "nonsense is the defaults");
            s.ResetSection("Audio");
            Rig.Check(Math.Abs(s.musicVolume - 0.8f) < 1e-4f && s.aimAssist == 2, "resetting the audio tab leaves the rest alone");
            s.ResetSection("Gameplay");
            Rig.Check(s.aimAssist == 1 && s.Key(Act.Heal) == "MouseForward", "resetting gameplay leaves the keys alone");
            s.ResetSection("Keys");
            Rig.Check(s.Key(Act.Heal) == "H", "and the keys tab resets the keys");
            Rig.Check(s.Db("ui_move", 0f) != null && new Settings { uiVolume = 0f }.Db("ui_back", 0f) == null && new Settings { uiVolume = 0f }.Db("hit", 0f) != null, "every menu sound follows the menu volume");
        }

        static void SettingsPanelPad(IFiles files)
        {
            var r = new Rig(files, 6);
            r.NewGame("Tuner");
            var g = r.g;
            var p = new SettingsPanel { tab = "Gameplay" };
            g.OpenPanelObject(p);
            r.Frames(2);
            for (int i = 0; i < SettingsPanel.Tabs.Length; i++) r.Press(Act.UiDown);
            r.Press(Act.UiRight);
            Rig.Check(g.Settings.aimAssist == 2, "right on Aim assist raises it to Medium (" + g.Settings.aimAssist + ")");
            Rig.Check(r.host.settings != null && Settings.FromJson(r.host.settings).aimAssist == 2, "and it is saved at once");
            r.Press(Act.UiDown);
            float before = g.Settings.aimSlowdown;
            r.Press(Act.UiLeft);
            Rig.Check(g.Settings.aimSlowdown < before, "left on a slider lowers it");
            // every tab draws
            foreach (var tab in SettingsPanel.Tabs) { p.tab = tab; r.Frames(2); }
            Rig.Check(g.ProblemCount == 0, "every tab draws (" + g.LastProblem + ")");
            r.Press(Act.UiCancel);
            Rig.Check(g.Panel == null, "B closes the settings");
        }

        static void DisplayRevert(IFiles files)
        {
            var r = new Rig(files, 7);
            r.NewGame("Screen");
            var g = r.g;
            var p = new SettingsPanel { tab = "Display" };
            g.OpenPanelObject(p);
            r.Frames(2);
            for (int i = 0; i < SettingsPanel.Tabs.Length; i++) r.Press(Act.UiDown);
            int shown = r.host.displays;
            r.Press(Act.UiRight);
            Rig.Check(g.Settings.fullscreen == 1 && r.host.shownFullscreen == 1 && r.host.displays > shown, "full screen is put into effect at once");
            Rig.Check(p.ConfirmingDisplay, "and the menu asks to keep it");
            r.Frames((int)(SettingsPanel.DisplayConfirmSeconds * 60) + 30);
            Rig.Check(!p.ConfirmingDisplay && g.Settings.fullscreen == -1 && r.host.shownFullscreen == -1, "unanswered, it goes back by itself (" + g.Settings.fullscreen + ")");
            r.Press(Act.UiRight);
            Rig.Check(p.ConfirmingDisplay, "changed again");
            r.Press(Act.UiAccept);
            Rig.Check(!p.ConfirmingDisplay && g.Settings.fullscreen == 1, "Keep keeps it");
            Rig.Check(Settings.FromJson(r.host.settings).fullscreen == 1, "and saves it");
            r.Press(Act.UiRight);
            r.Press(Act.UiCancel);
            Rig.Check(g.Settings.fullscreen == 1 && g.Panel == p, "B while it asks goes back to what was kept, and the menu stays");
            g.ClosePanel();
        }

        static void RebindClash(IFiles files)
        {
            var r = new Rig(files, 8);
            r.NewGame("Binder");
            var g = r.g;
            var p = new SettingsPanel { tab = "Keys" };
            g.OpenPanelObject(p);
            r.Frames(2);
            p.rebind.Begin(g, Act.Reload);
            r.Frames(1);
            r.input.lastKey = "Q";
            r.Frames(1);
            r.input.lastKey = "";
            Rig.Check(p.rebind.clash == Act.Swap && g.Settings.Key(Act.Reload) == "R", "Q is Swap gun's: it asks before taking it");
            r.Press(Act.UiAccept);
            Rig.Check(!p.rebind.Active && g.Settings.Key(Act.Reload) == "Q" && g.Settings.Key(Act.Swap) == "R", "Swap: the two trade keys");
            p.rebind.Begin(g, Act.Heal);
            r.Frames(1);
            r.input.lastKey = "Q";
            r.Frames(1);
            r.input.lastKey = "";
            Rig.Check(p.rebind.clash == Act.Reload, "asked again");
            r.Frames(1);
            r.Press(Act.UiRight);
            r.Press(Act.UiAccept);
            Rig.Check(!p.rebind.Active && g.Settings.Key(Act.Heal) == "H" && g.Settings.Key(Act.Reload) == "Q", "Keep leaves both as they were");
            p.rebind.Begin(g, Act.Heal);
            r.Frames(1);
            r.input.lastKey = "W";
            r.Frames(1);
            r.input.lastKey = "";
            Rig.Check(p.rebind.Active && p.rebind.note.Length > 0 && g.Settings.Key(Act.Heal) == "H", "a movement key is refused, and it keeps waiting");
            r.Press(Act.UiCancel);
            Rig.Check(!p.rebind.Active && g.Panel == p, "B stops waiting, the menu stays");
            g.ClosePanel();
        }

        // ------------------------------------------------------------ music

        static void MusicStates(IFiles files)
        {
            var r = new Rig(files, 9);
            var g = r.g;
            var M = g.Music;
            g.ShowTitle();
            r.Frames(2);
            Rig.Check(M.Category == "title" && M.Track == "title", "the title has its theme");
            r.NewGame("Listener");
            r.ClosePanels();
            g.W.time = 9f;
            r.Frames(2);
            Rig.Check(M.Category == "farm_day" && M.Track == "farm_day", "the farm by day (" + M.Category + ")");
            g.W.time = 22f;
            r.Frames(2);
            Rig.Check(M.Category == "farm_night", "the farm at night");
            var fl = OnFloor(r, 2);
            Rig.Check(M.Category == "explore_shallow", "a quiet shallow floor (" + M.Category + ")");
            // a fight
            var rat = fl.SpawnEnemy(First(g), fl.player.pos + new Vec2(40, 0), false, false, true);
            r.Frames(3);
            Rig.Check(M.Category == "combat" && (M.Track == "combat_a" || M.Track == "combat_b"), "an enemy that has noticed you brings the fight music (" + M.Category + ")");
            Rig.Check(M.FadeSeconds <= g.Data.music.combatFade + 1e-4f, "quickly");
            rat.Remove();
            r.Frames(60);
            Rig.Check(M.Category == "combat", "it lingers a moment after the last enemy");
            r.Frames((int)(g.Data.music.combatLinger * 60) + 10);
            Rig.Check(M.Category == "explore_shallow", "then the floor's own music returns");
            var elite = fl.SpawnEnemy(First(g), fl.player.pos + new Vec2(40, 0), true, false, true);
            r.Frames(3);
            Rig.Check(M.Category == "elite" && M.Track == "elite", "an elite brings stronger music");
            elite.Remove();
            r.Frames((int)(g.Data.music.combatLinger * 60) + 10);
            // a keeper, with a rat as well: the keeper wins
            var boss = fl.boss;
            Rig.Check(boss != null, "the floor has a keeper");
            boss.active = true;
            g.BossStarted(boss);
            fl.SpawnEnemy(First(g), fl.player.pos + new Vec2(40, 0), false, false, true);
            r.Frames(3);
            Rig.Check(M.Category == "boss" && (M.Track == "boss_a" || M.Track == "boss_b") && M.Layer == M.Track + "_layer", "a keeper's music, with its intensity layer, over any minor enemy (" + M.Category + ")");
            int serial = M.Serial;
            r.Frames(60);
            Rig.Check(M.Serial == serial, "and the minor enemy never takes it over");
            float low = M.LayerLevel;
            boss.hp = boss.maxHp * 0.4f;
            r.Frames(150);
            Rig.Check(M.LayerLevel > 0.9f && low < 0.5f, "a hurt keeper brings in the layer, without a restart (" + low + " to " + M.LayerLevel + ")");
            Rig.Check(M.Serial == serial, "same track");
            boss.DebugKill();
            r.Frames(2);
            Rig.Check(M.StingId == "victory", "a keeper beaten plays the victory sting");
            Rig.Check(!M.Category.StartsWith("boss"), "and the keeper's music ends");
            // the depths
            OnFloor(r, 9);
            Rig.Check(M.Category == "explore_deep", "deeper floors have darker music (" + M.Category + ")");
            OnFloor(r, 16);
            Rig.Check(M.Category == "explore_abyss", "the deepest floors darker still");
            var last = OnFloor(r, g.Data.FloorCount);
            last.boss.active = true;
            g.BossStarted(last.boss);
            r.Frames(3);
            Rig.Check(M.Category == "boss_final" && M.Track == "boss_final", "the last keeper has its own music (" + M.Category + ")");
            // missing data is the defaults
            var d = MusicDef.FromJson(null);
            Rig.Check(d.categories["combat"].Count == 2 && d.stings.ContainsKey("achievement"), "without music.json the defaults are used");
            foreach (var kv in g.Data.music.categories) Rig.Check(kv.Value.Count > 0, kv.Key + " has a track");
        }

        static string First(Game g)
        {
            foreach (var kv in g.Data.enemies) if (kv.Value.behaviour == "rusher" || kv.Value.behaviour == "shooter") return kv.Key;
            foreach (var kv in g.Data.enemies) return kv.Key;
            return "";
        }

        static void MusicPauseStings(IFiles files)
        {
            var r = new Rig(files, 10);
            r.NewGame("Hush");
            r.ClosePanels();
            var g = r.g;
            var M = g.Music;
            r.Frames(120);
            float loud = M.Volume;
            int serial = M.Serial;
            string track = M.Track;
            g.OpenPanel("pause");
            r.Frames(60);
            Rig.Check(M.Muffled && M.Volume < loud * 0.8f, "the pause muffles and ducks the music (" + loud + " to " + M.Volume + ")");
            Rig.Check(M.Serial == serial && M.Track == track, "without changing or restarting the track");
            g.Music.Preview();
            r.Frames(2);
            Rig.Check(!M.Muffled, "changing the music volume lets it be heard clearly");
            g.ClosePanel();
            r.Frames(120);
            Rig.Check(!M.Muffled && Math.Abs(M.Volume - loud) < 0.02f && M.Serial == serial, "closing the menu brings it back, still the same track");
            g.Settings.musicVolume = 0f;
            r.Frames(2);
            Rig.Check(M.Volume == 0f, "the music volume setting silences it");
            g.Settings.musicVolume = 0.8f;
            // stings
            Rig.Check(M.Sting("achievement"), "an achievement sting plays");
            Rig.Check(!M.Sting("achievement"), "a second one straight after is dropped");
            Rig.Check(M.Sting("secret") && M.StingId == "secret", "a more important sting takes over");
            Rig.Check(!M.Sting("achievement"), "a lesser one does not interrupt it");
            Rig.Check(!M.Sting("nonsense"), "an unknown sting is ignored");
            r.Frames(60 * 10);
            Rig.Check(M.StingId == "", "a sting ends by itself");
            // over a keeper
            var fl = OnFloor(r, 2);
            fl.boss.active = true;
            g.BossStarted(fl.boss);
            r.Frames(120);
            float bossVol = M.Volume;
            Rig.Check(M.Sting("achievement"), "an achievement during a keeper's fight still plays");
            r.Frames(30);
            Rig.Check(Math.Abs(M.Volume - bossVol) < 0.02f, "but the keeper's music is not ducked under it");
            Rig.Check(M.StingVolume < bossVol * 0.9f, "and it is quieter (" + M.StingVolume + " under " + bossVol + ")");
            // defeat
            g.ActiveBoss = null;
            fl.boss.active = false;
            var pl = fl.player;
            pl.dead = true;
            g.OnPlayerDied(pl);
            r.Frames(2);
            Rig.Check(M.StingId == "defeat" && M.Track == "", "falling silences the music under the defeat sting");
        }

        // ------------------------------------------------------------ aim assist

        static void AimAssist(IFiles files)
        {
            var r = new Rig(files, 11);
            r.NewGame("Aimer");
            var g = r.g;
            var fl = OnFloor(r, 2);
            var pl = fl.player;
            g.Settings.aimAssist = 1;
            Vec2 origin = pl.Center() + new Vec2(0, -Player.ShotHeight);
            Enemy At(float degrees, float dist)
            {
                // placed so the middle of its body (4 above its feet) is where it is wanted
                var e = fl.AddNow(new Enemy(First(g), false, false, false) { pos = origin + Vec2.FromAngle(Mth.DegToRad(degrees)) * dist + new Vec2(0, 4) });
                e.aggro = false;
                return e;
            }
            float Deg(Vec2 v) => v.Angle() * 180f / Mth.Pi;
            Vec2 Run(int ticks)
            {
                Vec2 a = Vec2.Right;
                for (int i = 0; i < ticks; i++) a = pl.AssistAimForTests(Vec2.Right, Game.Tick);
                return a;
            }
            var a1 = At(5f, 70f);
            Vec2 first = pl.AssistAimForTests(Vec2.Right, Game.Tick);
            Vec2 settled = Run(40);
            float full = Deg(settled);
            Rig.Check(pl.assistTarget == a1, "an enemy 5 degrees off the aim is helped toward");
            Rig.Check(full > 0.2f && full < 5f, "the aim bends part of the way, never all of it (" + full + " degrees)");
            Rig.Check(Deg(first) < full * 0.35f, "and eases in, never snapping (" + Deg(first) + " then " + full + ")");
            g.Settings.aimAssist = 2;
            float medium = Deg(Run(40));
            Rig.Check(medium > full, "Medium helps more than Low (" + medium + ")");
            g.Settings.aimAssist = 1;
            // a wall between
            var wall = Collider.Rect(origin.x + 35f, origin.y + 3f, 4f, 30f, Collider.World, null);
            fl.physics.AddStatic(wall);
            float walled = Deg(Run(40));
            Rig.Check(pl.assistTarget == null && Math.Abs(walled) < 0.05f, "never through a wall (" + walled + ")");
            fl.physics.RemoveStatic(wall);
            Run(40);
            Rig.Check(pl.assistTarget == a1, "the wall gone, it helps again");
            // the dead
            a1.hp = 0f;
            float dead = Deg(Run(40));
            Rig.Check(pl.assistTarget == null && Math.Abs(dead) < 0.05f, "never onto a dead enemy (" + dead + ")");
            a1.Remove();
            // too far off the aim
            var wide = At(30f, 70f);
            Rig.Check(Math.Abs(Deg(Run(40))) < 0.05f && pl.assistTarget == null, "an enemy far off the aim is left alone");
            wide.Remove();
            // aiming at one enemy is never pulled to another
            var aside = At(5f, 60f);
            var ahead = At(0f, 80f);
            float kept = Deg(Run(40));
            Rig.Check(pl.assistTarget == ahead && Math.Abs(kept) < 0.2f, "aiming straight at one enemy, the aim stays on it (" + kept + ")");
            // off
            g.Settings.aimAssist = 0;
            Rig.Check(Math.Abs(Deg(Run(5))) < 1e-4f && pl.assistTarget == null, "turned off, the aim is exactly the stick");
            g.Settings.aimAssist = 1;
            ahead.Remove();
            aside.Remove();
            // in play: only with a controller
            var e2 = At(5f, 70f);
            e2.steps = false;               // held still, so the check is about the aim and not where it walked
            r.input.usingGamepad = true;
            r.input.aimStick = Vec2.Right;
            r.Frames(20);
            Rig.Check(pl.assistTarget != null && Deg(pl.aim) > 0.1f, "playing with a controller, the aim gets the help (" + Deg(pl.aim) + ")");
            r.input.usingGamepad = false;
            r.input.aimStick = Vec2.Zero;
            r.input.mouseUi = origin + new Vec2(100f, 0f) - fl.camera;
            r.Frames(3);
            Rig.Check(pl.assistTarget == null && Math.Abs(Deg(pl.aim)) < 0.5f, "with the mouse there is none (" + Deg(pl.aim) + ")");
            r.input.usingGamepad = true;
        }

        // ------------------------------------------------------------ achievements

        static void AchievementsTest(IFiles files)
        {
            var r = new Rig(files, 12);
            r.NewGame("Achiever");
            r.ClosePanels();
            var g = r.g;
            g.Achievements.Check();
            int start = g.Achievements.Announced;
            Rig.Check(start == 0, "a new game has nothing to announce");
            g.P.level = 25;
            g.Achievements.Check();
            Rig.Check(g.Achievements.Announced == 1 && g.Achievements.Last == "Seasoned" && g.Music.StingId == "achievement", "reaching level 25 is announced, with its sting");
            g.Achievements.Check();
            Rig.Check(g.Achievements.Announced == 1, "only once");
            var back = PlayerState.FromJson(Json.ParseObj(Json.Write(g.P.ToJson())));
            Rig.Check(back.trophiesSeen.Contains("Seasoned") && !back.trophiesLegacy, "what was announced is kept in the save");
            var oldSave = g.P.ToJson();
            oldSave.Remove("trophies_seen");
            var legacy = PlayerState.FromJson(Json.ParseObj(Json.Write(oldSave)));
            Rig.Check(legacy.trophiesLegacy && legacy.trophiesSeen.Count == 0, "a save from before achievements has none recorded");
            g.P.trophiesSeen.Clear();
            g.P.trophiesLegacy = true;
            g.P.level = 50;
            g.Achievements.Check();
            Rig.Check(g.Achievements.Announced == 1 && g.P.trophiesSeen.Contains("Veteran") && g.P.trophiesSeen.Contains("Seasoned"), "so what it had already done is recorded without a word");
            Rig.Check(TrophyPanel.All(g).Exists(t => t.name == "Veteran" && t.done), "and shows as done on the achievements page");
        }
    }
}
