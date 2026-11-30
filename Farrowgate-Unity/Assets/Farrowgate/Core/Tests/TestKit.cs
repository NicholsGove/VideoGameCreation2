// A very small test harness for the game core. Each test builds its own
// game with an in-memory save, drives it with control snapshots at 60 ticks
// a second, and throws when something is wrong. The same tests run from the
// command line (Tools/SimHost) and inside Unity's Test Runner.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class TestFailed : Exception
    {
        public TestFailed(string what) : base(what) { }
    }

    /// Keeps the save in memory and remembers every write, so tests can
    /// check what was saved and when.
    public sealed class TestSaveHost : IHost
    {
        public string save;
        public readonly List<string> backups = new List<string>();     // newest first
        public readonly List<string> log = new List<string>();
        public int writes, sounds;
        public bool quit;
        public void PlaySfx(string name, float pitch, float volumeDb) { sounds++; }
        public bool HasSave() => save != null || backups.Count > 0;
        public string LoadSave() => save;
        public string LoadBackup(int n) => n >= 1 && n <= backups.Count ? backups[n - 1] : null;

        public void WriteSave(string text)
        {
            if (save != null)
            {
                backups.Insert(0, save);
                while (backups.Count > SaveFile.Backups) backups.RemoveAt(backups.Count - 1);
            }
            save = text;
            writes++;
        }

        public void Quit() { quit = true; }
        public void ToggleFullscreen() { }
        public void Log(string text) { log.Add(text); }
        public string settings;
        public string LoadSettings() => settings;
        public void WriteSettings(string text) { settings = text; }
        public int displays;                // display changes put into effect
        public int shownFullscreen = -1;    // the full screen setting last put into effect
        public void ApplyDisplay(Settings s) { displays++; shownFullscreen = s.fullscreen; }
        public bool IsFullscreen() => false;
    }

    /// One game being driven by a test.
    public sealed class Rig
    {
        public const int ViewW = 480, ViewH = 270;
        public readonly Game g;
        public readonly TestSaveHost host;
        public readonly IFiles files;
        public readonly InputState input = new InputState { usingGamepad = true };
        public readonly Frame frame;

        public Rig(IFiles files, long seed = 4242, TestSaveHost host = null)
        {
            this.host = host ?? new TestSaveHost();
            this.files = files;
            g = new Game(files, this.host);
            g.Rnd = new Rng(seed);
            g.SfxEnabled = false;
            frame = new Frame(g.Art);
        }

        public void Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                g.StepTick(input);
                input.ClearPressed();
                if (declineBoons && g.Panel is BoonPanel bp) bp.Decline();
                g.BuildFrame(frame, ViewW, ViewH);
            }
        }

        public void Press(Act a)
        {
            input.Press(a);
            Frames(2);
            input.Release(a);
            Frames(1);
        }

        /// Run until no fade or travel is in progress.
        public void WaitIdle(int max = 900)
        {
            for (int i = 0; i < max; i++)
            {
                Frames(1);
                if (!g.Busy) break;
            }
            Frames(3);
        }

        public void ClosePanels(int max = 8)
        {
            for (int i = 0; i < max && g.Panel != null; i++)
            {
                g.ClosePanel();
                Frames(2);
            }
        }

        /// Tests written before the superpowers keep a powerless hero: the
        /// awakening counts as done (with no class), so its reveal never opens
        /// and pauses them. Power tests turn this on to see the real awakening.
        public bool awakening;
        /// Tests written before boons leave every boon offer, so their hero is
        /// unchanged and no menu stays open. Boon tests turn this off.
        public bool declineBoons = true;

        public void NewGame(string name = "Tester")
        {
            g.NewGame(name, g.DefaultLook());
            if (!awakening) g.P.powers.awakened = true;
            g.LoadMap("home");
            Frames(3);
        }

        public T Find<T>(Func<T, bool> match = null) where T : Entity
        {
            foreach (var e in g.Map.entities)
                if (!e.removed && e is T t && (match == null || match(t))) return t;
            return null;
        }

        public int Count<T>(Func<T, bool> match = null) where T : Entity
        {
            int n = 0;
            foreach (var e in g.Map.entities)
                if (!e.removed && e is T t && (match == null || match(t))) n++;
            return n;
        }

        public static void Check(bool cond, string what)
        {
            if (!cond) throw new TestFailed(what);
        }
    }

    public sealed class TestCase
    {
        public string name;
        public Action<IFiles> run;
    }

    /// Every focused test in the project, in the order they run.
    public static class AllTests
    {
        public static List<TestCase> List()
        {
            var all = new List<TestCase>();
            all.AddRange(LoopTests.All());
            all.AddRange(ProgressTests.All());
            all.AddRange(BossTests.All());
            all.AddRange(ContentTests.All());
            all.AddRange(PowerTests.All());
            all.AddRange(RelicTests.All());
            all.AddRange(StabilityTests.All());
            all.AddRange(CombatTests.All());
            all.AddRange(RareTests.All());
            all.AddRange(DungeonTests.All());
            all.AddRange(EquipTests.All());
            all.AddRange(FarmTests.All());
            all.AddRange(PolishTests.All());
            all.AddRange(SaveSoakTests.All());
            all.AddRange(ControllerTests.All());
            all.AddRange(MenuAudioTests.All());
            all.AddRange(IntroTests.All());
            all.AddRange(WorldTests.All());
            all.AddRange(ServiceTests.All());
            all.AddRange(TownsfolkTests.All());
            all.AddRange(GateTests.All());
            all.AddRange(CapitalTests.All());
            all.AddRange(EconomyTests.All());
            all.AddRange(WorldSaveTests.All());
            return all;
        }
    }

    public static class TestRunner
    {
        /// Runs every test. Returns the number that failed.
        public static int RunAll(IFiles files, List<TestCase> tests, Action<string> log, string only = null)
        {
            int failed = 0, ran = 0;
            foreach (var t in tests)
            {
                if (only != null && t.name.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0) continue;
                ran++;
                try
                {
                    t.run(files);
                    log("  ok    " + t.name);
                }
                catch (TestFailed e)
                {
                    failed++;
                    log("  FAIL  " + t.name + ": " + e.Message);
                }
                catch (Exception e)
                {
                    failed++;
                    log("  CRASH " + t.name + ": " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                }
            }
            log(failed == 0 ? "== " + ran + " TESTS OK ==" : "== " + failed + " OF " + ran + " TESTS FAILED ==");
            return failed;
        }
    }
}
