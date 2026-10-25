// Tests for player information and polish: settings (their own file,
// volumes, shake, damage numbers, sprint toggle, rebinding), the journal,
// and every new menu opening and drawing without an error.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class PolishTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("settings: kept in their own file, safe when missing or broken, and every one of them does something", SettingsWork);
            Add("settings: keys can be rebound, a taken key is swapped, movement and menu keys are never given away", Rebinding);
            Add("journal: every section reads the real state", Journal);
            Add("menus: every new menu and every tab opens and draws without an error", Menus);
            return t;
        }

        static void SettingsWork(IFiles files)
        {
            // missing or broken: the defaults, never a failure
            Rig.Check(Settings.FromJson(null).volume == 1f && Settings.FromJson("{not json").numbers == "all", "a missing or broken settings file is the defaults");
            var r = new Rig(files, 1);
            r.NewGame("Tuner");
            var g = r.g;
            var S = g.Settings;
            S.volume = 0.5f;
            S.shake = 0f;
            S.numbers = "off";
            S.sprintToggle = true;
            g.SaveSettings();
            Rig.Check(r.host.settings != null && r.host.settings.Contains("sprint_toggle") && !r.host.settings.Contains("\"p\""), "settings are written to their own file, not the save");
            g.SaveGame();
            Rig.Check(!r.host.save.Contains("sprint_toggle"), "and the save holds none of them");
            var r2 = new Rig(files, 2, r.host);
            Rig.Check(r2.g.Settings.volume == 0.5f && r2.g.Settings.numbers == "off" && r2.g.Settings.sprintToggle, "they come back on the next start");
            // volumes
            Rig.Check(S.Db("shot", 0f) is float d1 && Math.Abs(d1 - 20f * MathF.Log10(0.5f)) < 0.01f, "half volume is about six decibels down");
            S.volume = 0f;
            Rig.Check(S.Db("shot", 0f) == null, "no volume, no sound");
            S.volume = 1f;
            // damage numbers
            Rig.Check(!S.ShowText("120") && S.ShowText("PERFECT") && S.ShowText("immune"), "numbers off: no numbers, but words still show");
            S.numbers = "big";
            Rig.Check(S.ShowText("120!") && !S.ShowText("120"), "criticals only");
            S.numbers = "all";
            // shake and sprint on the real player
            g.Run = new RunState(1, 2);
            g.Run.BeginFloor(2);
            g.LoadMap("floor");
            r.Frames(3);
            var pl = ((Floor)g.Map).player;
            pl.invuln = 1e6f;
            pl.shake = 6f;
            r.Frames(1);
            Rig.Check(pl.camShake.x == 0f && pl.camShake.y == 0f, "screen shake off: the camera stays still");
            S.shake = 1f;
            // a toggled sprint: pressed once, held by nothing
            r.input.move = new Vec2(1, 0);
            Vec2 p0 = pl.pos;
            r.Frames(30);
            float walk = pl.pos.DistanceTo(p0);
            r.input.Press(Act.Sprint);
            r.Frames(1);
            r.input.Release(Act.Sprint);
            p0 = pl.pos;
            r.Frames(30);
            float run = pl.pos.DistanceTo(p0);
            r.input.move = Vec2.Zero;
            Rig.Check(run > walk * 1.25f, "sprint toggled on by one press (" + walk + " walking, " + run + " running)");
        }

        static void Rebinding(IFiles files)
        {
            var S = new Settings();
            var keys = new HashSet<string>();
            foreach (var a in Settings.Rebindable)
            {
                string k = Settings.DefaultKey(a);
                Rig.Check(k != "" && !Settings.Reserved.Contains(k), a + " has a default key that is not reserved (" + k + ")");
                Rig.Check(keys.Add(k), "no two actions start on the same key (" + k + ")");
            }
            Rig.Check(S.Bind(Act.Power, "K") && S.Key(Act.Power) == "K", "the power can be moved to K");
            Rig.Check(S.Bind(Act.Ultimate, "K") && S.Key(Act.Ultimate) == "K" && S.Key(Act.Power) == "G", "taking a used key swaps the two");
            Rig.Check(!S.Bind(Act.Power, "W") && !S.Bind(Act.Power, "Escape") && S.Key(Act.Power) == "G", "movement and menu keys are never given away");
            var back = Settings.FromJson(Json.Write(S.ToJson()));
            Rig.Check(back.Key(Act.Ultimate) == "K" && back.Key(Act.Power) == "G", "bindings are kept");
            S.ResetKeys();
            Rig.Check(S.Key(Act.Ultimate) == "G", "and can be reset");
            // prompts and the Controls screen follow the bindings
            var r = new Rig(files, 9);
            r.NewGame("Keys");
            r.g.Settings.Bind(Act.Power, "K");
            Rig.Check(r.g.Label(Act.Power, false) == "K" && r.g.Label(Act.Sprint, false) == "Shift", "prompts name the player's own keys");
            r.g.ShowControls();
            Rig.Check(((ControlsPanel)r.g.Panel).Text.Contains("Class power: K"), "and so does the Controls screen");
        }

        static void Journal(IFiles files)
        {
            var r = new Rig(files, 3) { awakening = true };
            r.NewGame("Writer");
            var g = r.g;
            foreach (var tab in JournalPanel.Tabs)
                Rig.Check(JournalPanel.Section(g, tab).Count > 0, "the " + tab + " section has something in it");
            Rig.Check(JournalPanel.Section(g, "Classes")[0].state == "Locked", "before the awakening, classes are locked");
            g.Powers.Awaken("knight", new Rng(1));
            foreach (var c in new List<string>(g.P.powers.pendingElement)) g.Powers.ChooseElement(c, "fire");
            r.ClosePanels();
            // once awakened every tab still opens, with each class's branch named
            foreach (var tab in JournalPanel.Tabs) JournalPanel.Section(g, tab);
            Rig.Check(JournalPanel.Section(g, "Classes").Exists(e => e.title.EndsWith(": a branch") && !e.title.Contains("_")), "the Knight's power branch is listed by its name");
            var ra = new Rig(files, 4) { awakening = true };
            ra.NewGame("Every");
            ra.g.Powers.Awaken("all", new Rng(2));
            foreach (var tab in JournalPanel.Tabs) Rig.Check(JournalPanel.Section(ra.g, tab).Count > 0, "All Class: the " + tab + " section opens");
            var hidden = JournalPanel.Section(g, "Hidden");
            Rig.Check(hidden.Exists(e => e.title == "The Oath of Light" && e.state == "Active"), "a Knight sees the Knight's hidden trial");
            Rig.Check(hidden.Exists(e => e.title == "A hidden trial" && e.state == "Locked"), "and only a rumour of the others");
            g.P.powers.quests.Add("oath_of_light");
            Rig.Check(JournalPanel.Section(g, "Hidden").Exists(e => e.title == "The Oath of Light" && e.state == "Done"), "a trial done is shown done");
            var st = g.W.npc["dee"];
            st.quest = 2;
            st.step = 1;
            var people = JournalPanel.Section(g, "People");
            Rig.Check(people.Exists(e => e.title == "Dee: dummy" && e.state == "Done"), "Dee's first request is done");
            g.SetFlag("bp_research_desk");
            Rig.Check(JournalPanel.Section(g, "Farm").Exists(e => e.title == "Research desk" && e.state == "Done"), "a blueprint learned is shown");
        }

        static void Menus(IFiles files)
        {
            var r = new Rig(files, 4) { awakening = true };
            r.NewGame("Clicker");
            var g = r.g;
            g.Powers.Awaken("all", new Rng(2));
            foreach (var c in new List<string>(g.P.powers.pendingElement)) g.Powers.ChooseElement(c, "fire");
            r.ClosePanels();
            int problems = g.ProblemCount;
            void Show(Panel p, string what)
            {
                g.OpenPanelObject(p);
                r.Frames(2);
                Rig.Check(g.ProblemCount == problems, what + " opens and draws (" + g.LastProblem + ")");
                g.ClosePanel();
                r.Frames(1);
            }
            var classTabs = new[] { "abilities", "evolve", "element", "fusion", "companions", "relics", "paths", "corrupt", "quests" };
            foreach (var tab in classTabs)
            {
                var cp = new ClassPanel();
                cp.SetTab(tab);
                Show(cp, "the class panel's " + tab + " tab");
            }
            // every hidden path too: the Paladin's arcane is not one of the four elements to choose
            foreach (var h in g.Data.powers.hidden.Values)
            {
                g.P.powers.quests.Add(h.unlock);
                Rig.Check(g.Powers.SetPath(h.baseClass, h.id, out var why), "the " + h.name + " path is taken (" + why + ")");
                g.P.powers.active = g.P.powers.classes.IndexOf(h.baseClass);
                foreach (var tab in classTabs)
                {
                    var cp = new ClassPanel();
                    cp.SetTab(tab);
                    Show(cp, h.name + ": the class panel's " + tab + " tab");
                }
                foreach (var tab in JournalPanel.Tabs) JournalPanel.Section(g, tab);
                g.Powers.SetPath(h.baseClass, "", out _);
            }
            g.P.powers.active = 0;
            for (int i = 0; i < JournalPanel.Tabs.Length; i++) Show(new JournalPanel(), "the journal");
            Show(new BestiaryPanel(), "the Bestiary");
            Show(new BestiaryPanel(true), "the research desk");
            Show(new TrophyPanel(), "the trophy case");
            Show(new EnchanterPanel(), "the enchanting table");
            Show(new BuildsPanel(), "saved builds");
            Show(new SettingsPanel(), "the settings");
            g.OpenPanel("pause");
            r.Frames(2);
            var pause = g.Panel as PausePanel;
            Rig.Check(pause != null && pause.buttons.Exists(b => b.label == "Journal") && pause.buttons.Exists(b => b.label == "Settings") && pause.buttons.Exists(b => b.label == "Bestiary"), "the pause menu reaches the journal, the Bestiary and the settings");
            g.ClosePanel();
            // a boon offer on a floor
            g.Run = new RunState(1, 3);
            g.Run.BeginFloor(3);
            g.LoadMap("floor");
            r.Frames(3);
            g.Run.boonChoices = 1;
            r.declineBoons = false;
            Show(new BoonPanel(), "a boon offer");
            Rig.Check(g.Run.boonChoices == 0, "and leaving it by Esc spends it (it does not come back)");
        }
    }
}
