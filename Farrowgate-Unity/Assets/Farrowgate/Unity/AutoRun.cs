// Command line switches for checking a build without touching it:
//
//   Farrowgate.exe --smoke [--log <file>]           run the automated play-through, then quit
//   Farrowgate.exe --shots <folder> [--log <file>]  the same, saving a screenshot at each stage
//   Farrowgate.exe --tour <folder> [--log <file>]   play the real game for a few seconds through
//                                                   the real keyboard and mouse path, saving what
//                                                   is on screen, then quit
//
// The exit code is 0 when every check passes. None of these touch a real save.
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && FG_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace Farrowgate.Platform
{
    static class AutoRun
    {
        public static bool Active;          // the play-through replaces the normal update
        public static bool MemorySave;      // keep saves in memory for this run
        static string logPath, shotDir, tourDir;
        static int warmup;
        static readonly StringBuilder log = new StringBuilder();

        static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        /// Read the command line. Called before the game is created.
        public static void Parse()
        {
            var args = Environment.GetCommandLineArgs();
            bool smoke = Array.IndexOf(args, "--smoke") >= 0;
            shotDir = Arg(args, "--shots");
            tourDir = Arg(args, "--tour");
            logPath = Arg(args, "--log");
            Active = smoke || shotDir != null;
            MemorySave = Active || tourDir != null;
            warmup = 3;
        }

        public static void Start(GameRunner runner)
        {
            if (tourDir != null) runner.StartCoroutine(Tour(runner));
        }

        static void Line(string s)
        {
            log.AppendLine(s);
            Debug.Log(s);
        }

        /// The game hit an error it could not recover from. A checking run
        /// reports it and quits, rather than waiting on the error screen.
        public static void Abort(string why)
        {
            if (!MemorySave) return;
            Line("FATAL: " + why);
            Finish(3);
        }

        static void Finish(int code)
        {
            if (logPath != null)
            {
                try { File.WriteAllText(logPath, log.ToString()); }
                catch (Exception e) { Debug.LogError(e.Message); }
            }
            Application.Quit(code);
        }

        /// Runs once the window has drawn a few frames, so the graphics
        /// device is fully up before screenshots are taken.
        public static void Step(GameRunner runner)
        {
            if (warmup-- > 0) return;
            Active = false;
            int code = 2;
            try
            {
                // a private game, so nothing the player has is touched
                var files = DiskFiles.Default();
                var g = new Game(files, new MemoryHost());
                g.Rnd = new Rng(20260);
                Action<string, Frame> shot = null;
                FrameRenderer painter = null;
                if (shotDir != null)
                {
                    Directory.CreateDirectory(shotDir);
                    painter = new FrameRenderer(g.Art, files);
                    shot = (name, frame) =>
                    {
                        painter.Render(frame);
                        File.WriteAllBytes(Path.Combine(shotDir, name + ".png"), painter.CapturePng());
                    };
                }
                var test = new SmokeTest(g, Line, shot);
                code = test.Run() ? 0 : 1;
                if (TestRunner.RunAll(files, AllTests.List(), Line) > 0) code = 1;
                if (!MusicPlayer.CheckClips(g.Data.music, Line)) code = 1;
                if (painter != null) painter.Dispose();
                Line("unity " + Application.unityVersion + ", " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ")");
            }
            catch (Exception e)
            {
                Line("EXCEPTION: " + e);
            }
            Finish(code);
        }

        // ------------------------------------------------------------ the tour

#if ENABLE_INPUT_SYSTEM && FG_INPUT_SYSTEM
        static bool tourFailed;

        static void Check(bool ok, string what)
        {
            if (!ok) tourFailed = true;
            Line((ok ? "  ok    " : "  FAIL  ") + what);
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(tourDir, name + ".png"));
            yield return null;
            yield return null;
        }

        static IEnumerator Tap(Key key, int frames = 3)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            yield return Frames(frames);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return Frames(3);
        }

        static Vector2 ScreenPoint(GameRunner r, Vec2 picture)
        {
            return new Vector2(picture.x * r.Scale, Screen.height - picture.y * r.Scale);
        }

        static IEnumerator Click(GameRunner r, string label)
        {
            if (!r.Game.Gui.Buttons.TryGetValue(label, out var rc))
            {
                Check(false, "button on screen: " + label);
                yield break;
            }
            Vector2 p = ScreenPoint(r, rc.Center);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p });
            yield return Frames(3);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p }.WithButton(MouseButton.Left, true));
            yield return Frames(3);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p });
            yield return Frames(3);
        }

        static IEnumerator Tour(GameRunner r)
        {
            Directory.CreateDirectory(tourDir);
            // keep reading the devices even if another window takes the focus mid-run
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            yield return Frames(40);
            if (Keyboard.current == null || Mouse.current == null)
            {
                Line("no keyboard or mouse device was found");
                Finish(3);
                yield break;
            }
            var g = r.Game;
            Line("== Farrowgate tour: " + Screen.width + "x" + Screen.height + ", scale " + r.Scale + ", picture " + r.ViewW + "x" + r.ViewH + " ==");
            Check(g.Panel is TitlePanel, "the title screen is up");
            yield return Shot("1_title");

            yield return Click(r, "New game");
            Check(g.Panel is CreatorPanel, "a real mouse click on New game opens the creator");
            foreach (char c in " Zed") InputSystem.QueueTextEvent(Keyboard.current, c);
            yield return Frames(4);
            yield return Shot("2_creator");
            yield return Click(r, "Step through the arch");
            yield return Frames(20);
            Check(g.Started && g.P != null && g.P.name.EndsWith("Zed"), "typing reaches the name field: " + (g.P != null ? g.P.name : ""));
            Check(g.Panel != null, "the opening message is shown");
            yield return Shot("3_arrival");
            yield return Tap(UnityEngine.InputSystem.Key.Enter);
            Check(g.Panel == null, "Enter closes the message");

            var pl = g.Local;
            float x0 = pl.pos.x;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(UnityEngine.InputSystem.Key.D));
            yield return Frames(50);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return Frames(3);
            Check(pl.pos.x > x0 + 20f, "holding D walks right: " + (pl.pos.x - x0).ToString("0") + " px");

            // aim down and to the right with the mouse, then fire
            Vector2 aimAt = ScreenPoint(r, new Vec2(r.ViewW * 0.5f + 80f, r.ViewH * 0.5f + 50f));
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimAt });
            yield return Frames(4);
            Check(pl.aim.x > 0.5f && pl.aim.y > 0.2f, "the mouse aims the player");
            int mag0 = g.P.Gun(0).mag;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimAt }.WithButton(MouseButton.Left, true));
            yield return Frames(8);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimAt });
            yield return Frames(3);
            Check(g.P.Gun(0).mag < mag0, "left click fires the gun");
            yield return Shot("4_play");

            yield return Tap(UnityEngine.InputSystem.Key.Tab);
            Check(g.Panel is InventoryPanel, "Tab opens the pack");
            yield return Shot("5_pack");
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            Check(g.Panel == null, "Esc closes it");
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            Check(g.Panel != null && g.Panel.name == "pause", "Esc opens the pause menu");

            // how fast is it?
            float t0 = Time.realtimeSinceStartup;
            int f0 = Time.frameCount;
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            yield return Frames(120);
            float ms = (Time.realtimeSinceStartup - t0) * 1000f / Mathf.Max(1, Time.frameCount - f0);
            Line("frame time " + ms.ToString("0.00") + " ms with vsync, " + r.Renderer.DrawCalls + " draw calls, " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ")");
            Line(tourFailed ? "== TOUR FAILED ==" : "== TOUR OK ==");
            Finish(tourFailed ? 1 : 0);
        }
#else
        static IEnumerator Tour(GameRunner r)
        {
            Line("the tour needs the Input System package");
            Finish(3);
            yield break;
        }
#endif
    }

    /// Keeps the save in memory: for tests.
    public sealed class MemoryHost : IHost
    {
        readonly SfxPlayer sfx;
        string save;

        public MemoryHost(SfxPlayer sfx = null) { this.sfx = sfx; }

        public void PlaySfx(string name, float pitch, float volumeDb)
        {
            if (sfx != null) sfx.Play(name, pitch, volumeDb);
        }

        public bool HasSave() => save != null;
        public string LoadSave() => save;
        public string LoadBackup(int n) => null;
        public void WriteSave(string text) { save = text; }
        public void Quit() { }
        public void ToggleFullscreen() { }
        public void Log(string text) { Debug.LogWarning(text); }
    }
}
