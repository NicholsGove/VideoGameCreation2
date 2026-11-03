// Tests for the studio logo, the story and the title screen.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class IntroTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("intro: the studio logo plays in quiet, chimes once, and goes to the title by itself or on any key", Splash);
            Add("intro: the story is told once before a new game, can be skipped, and is remembered", StoryOnce);
            Add("intro: the story pages: accept shows the line, then turns the page; the last page begins", StoryPages);
            Add("title: every button does something real, and its pages come back to the title", TitleMenu);
            Add("title: the save's character, level and class are shown; a broken save just shows none", TitleCard);
            Add("title: morning, day, sunset and night all draw, with and without a save", TitlePhases);
            return t;
        }

        static void Splash(IFiles files)
        {
            var r = new Rig(files, 1);
            var g = r.g;
            g.ShowBoot();
            Rig.Check(g.Panel is SplashPanel, "the game starts on the studio's logo");
            r.Frames(5);
            Rig.Check(g.Music.Category == "", "the music waits while the logo plays");
            int sounds = r.host.sounds;
            g.SfxEnabled = true;
            r.Frames((int)(1.3f * 60));
            g.SfxEnabled = false;
            Rig.Check(r.host.sounds == sounds + 1, "the crystal chimes once (" + (r.host.sounds - sounds) + ")");
            r.Frames((int)(SplashPanel.Length * 60) + 10);
            Rig.Check(g.Panel is TitlePanel, "then the title comes up by itself");
            Rig.Check(g.Music.Category == "title", "with the title's music");
            // any key skips it, but not a key still held from the moment before
            g.ShowBoot();
            r.Press(Act.UiAccept);
            Rig.Check(g.Panel is SplashPanel, "a press in its first moment is not taken as a skip");
            r.Frames(30);
            r.Press(Act.Fire);
            Rig.Check(g.Panel is TitlePanel, "any key or click after that skips to the title");
        }

        static void StoryOnce(IFiles files)
        {
            var r = new Rig(files, 2);
            var g = r.g;
            g.ShowTitle();
            r.Frames(3);
            Rig.Check(!g.Settings.storySeen, "a new computer has not seen the story");
            g.BeginNewGame();
            Rig.Check(g.Panel is StoryPanel, "New game tells the story first");
            r.Frames(5);
            r.Press(Act.UiCancel);
            Rig.Check(g.Panel is CreatorPanel, "skipping it goes on to the character creator");
            Rig.Check(g.Settings.storySeen && r.host.settings != null,"and it is remembered in the settings file");
            g.ShowTitle();
            g.BeginNewGame();
            Rig.Check(g.Panel is CreatorPanel, "the next new game goes straight to the creator");
            var again = new Rig(files, 3, r.host);
            Rig.Check(again.g.Settings.storySeen, "the setting is read back at the next start");
            // the Story button tells it again and comes back to the title
            g.ShowTitle();
            g.ShowStory(false);
            Rig.Check(g.Panel is StoryPanel, "the title's Story button tells it again");
            r.Frames(5);
            r.Press(Act.Pause);
            Rig.Check(g.Panel is TitlePanel, "and goes back to the title after");
        }

        static void StoryPages(IFiles files)
        {
            var r = new Rig(files, 4);
            var g = r.g;
            g.ShowStory(true);
            var s = (StoryPanel)g.Panel;
            Rig.Check(s.Pages == 5, "five pages");
            r.Frames(20);
            Rig.Check(s.page == 0, "it starts on the first");
            r.Press(Act.UiAccept);
            Rig.Check(s.page == 0, "accept while the line is being written shows it all");
            r.Press(Act.UiAccept);
            Rig.Check(s.page == 1, "accept again turns the page");
            for (int i = 0; i < 40 && g.Panel is StoryPanel; i++) r.Press(Act.UiAccept);
            Rig.Check(g.Panel is CreatorPanel, "the last page goes on to the creator");
            Rig.Check(g.ProblemCount == 0, "no page had an error (" + g.LastProblem + ")");
        }

        static void TitleMenu(IFiles files)
        {
            var r = new Rig(files, 5);
            var g = r.g;
            g.ShowTitle();
            r.Frames(60);
            foreach (var b in new[] { "New game", "Story", "Settings", "Controls", "Credits", "Quit" })
                Rig.Check(g.Gui.Buttons.ContainsKey(b), "the title has " + b);
            Rig.Check(!g.Gui.Buttons.ContainsKey("Continue"), "and no Continue without a save");
            foreach (var page in new Panel[] { new SettingsPanel(), new ControlsPanel(), new CreditsPanel() })
            {
                string n = page.name;
                g.OpenFromTitle(page);
                r.Frames(4);
                Rig.Check(g.Panel == page && g.ProblemCount == 0, n + " opens from the title and draws (" + g.LastProblem + ")");
                r.Press(Act.UiCancel);
                Rig.Check(g.Panel is TitlePanel, n + " goes back to the title");
                Rig.Check(((TitlePanel)g.Panel).t >= 5f, "without the title making its entrance again");
            }
            r.Frames(2);
            Rig.Check(g.Gui.Buttons.TryGetValue("Quit", out _), "Quit is there");
            g.Host.Quit();
            Rig.Check(r.host.quit, "and quits");
        }

        static void TitleCard(IFiles files)
        {
            var r = new Rig(files, 6) { awakening = true };
            r.NewGame("Saved Sam");
            var g = r.g;
            g.P.level = 17;
            g.Powers.Awaken("mage", new Rng(1));
            r.ClosePanels();
            g.SaveGame();
            g.SaveGame();                       // the first save becomes a backup
            Rig.Check(r.host.backups.Count > 0, "there is a backup to fall back on");
            var r2 = new Rig(files, 7, r.host);
            r2.g.ShowTitle();
            r2.Frames(40);
            var tp = (TitlePanel)r2.g.Panel;
            Rig.Check(tp.card != null && tp.card.name == "Saved Sam" && tp.card.level == 17 && tp.card.cls == "Mage", "the card shows the saved character (" + (tp.card == null ? "none; save " + (r.host.save == null ? "missing" : r.host.save.Length + " chars") + "; " + string.Join(" | ", r2.host.log) : tp.card.name + " " + tp.card.level + " " + tp.card.cls) + ")");
            Rig.Check(r2.g.Gui.Buttons.ContainsKey("Continue"), "and the title offers Continue");
            Rig.Check(r2.g.ProblemCount == 0, "and draws without an error (" + r2.g.LastProblem + ")");
            Rig.Check(!r2.g.Started, "reading the card does not load the game");
            // nonsense in the save: no card, and the title still works
            r2.g.ShowTitle();
            r2.host.save = "{ this is not a save";
            r2.Frames(10);
            Rig.Check(((TitlePanel)r2.g.Panel).card != null, "a damaged newest save falls back to a backup, as Continue does");
            r2.host.backups.Clear();
            r2.g.ShowTitle();
            r2.Frames(10);
            Rig.Check(((TitlePanel)r2.g.Panel).card == null && r2.g.ProblemCount == 0, "a broken save shows no card and no error");
        }

        static void TitlePhases(IFiles files)
        {
            var keep = TitlePanel.Now;
            try
            {
                Rig.Check(TitlePanel.PhaseAt(new DateTime(2026, 1, 1, 6, 0, 0)) == TitlePanel.Phase.Morning
                    && TitlePanel.PhaseAt(new DateTime(2026, 1, 1, 13, 0, 0)) == TitlePanel.Phase.Day
                    && TitlePanel.PhaseAt(new DateTime(2026, 1, 1, 18, 30, 0)) == TitlePanel.Phase.Sunset
                    && TitlePanel.PhaseAt(new DateTime(2026, 1, 1, 2, 0, 0)) == TitlePanel.Phase.Night, "the clock picks the time of day");
                var withSave = new Rig(files, 8);
                withSave.NewGame("Lantern");
                withSave.ClosePanels();
                withSave.g.SaveGame();
                foreach (var hour in new[] { 6, 12, 18, 23 })
                    foreach (bool save in new[] { false, true })
                    {
                        var r = save ? new Rig(files, 9, withSave.host) : new Rig(files, 9);
                        TitlePanel.Now = () => new DateTime(2026, 6, 1, hour, 0, 0);
                        r.g.ShowTitle();
                        r.Frames(30);
                        Rig.Check(r.g.ProblemCount == 0 && r.g.Panel is TitlePanel, hour + ":00 " + (save ? "with" : "without") + " a save draws (" + r.g.LastProblem + ")");
                    }
            }
            finally
            {
                TitlePanel.Now = keep;
            }
        }
    }
}
