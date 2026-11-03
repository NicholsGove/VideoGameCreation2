// The one object in the scene. It owns the game, feeds it the controls
// every frame, and puts the finished picture on screen scaled by a whole
// number so every art pixel stays square.
using System;
using System.IO;
using UnityEngine;

namespace Farrowgate.Platform
{
    public sealed class GameRunner : MonoBehaviour
    {
        public const int BaseW = 480, BaseH = 270;

        public Game Game { get; private set; }
        public FrameRenderer Renderer { get; private set; }
        Frame frame;
        InputReader input;
        MusicPlayer music;
        IHost host;
        int scale = 1, viewW = BaseW, viewH = BaseH;

        public int Scale => scale;
        public int ViewW => viewW;
        public int ViewH => viewH;
        bool failed;
        string failure = "";

        void Awake()
        {
            try
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
                var cam = gameObject.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.cullingMask = 0;
                cam.orthographic = true;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.useOcclusionCulling = false;
                gameObject.AddComponent<AudioListener>();

                AutoRun.Parse();
                var files = DiskFiles.Default();
                var sfx = new SfxPlayer(gameObject);
                host = AutoRun.MemorySave ? (IHost)new MemoryHost(sfx) : new UnityHost(sfx);
                Game = new Game(files, host);
                UnityHost.ApplyScreen(Game.Settings);
                music = new MusicPlayer(gameObject);
                Renderer = new FrameRenderer(Game.Art, files);
                frame = new Frame(Game.Art);
                input = new InputReader();
                input.settings = Game.Settings;
                Cursor.visible = false;
                // the studio's logo on every launch; a checking run goes straight to the title
                if (AutoRun.MemorySave) Game.ShowTitle();
                else Game.ShowBoot();
                AutoRun.Start(this);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        void Fail(Exception e)
        {
            failed = true;
            failure = e.ToString();
            Cursor.visible = true;
            Debug.LogException(e);
            AutoRun.Abort(failure);
        }

        /// An error the game did not expect. The game puts the player back
        /// at the farm from the last good save; only if that fails too does
        /// the error screen come up.
        void Rescue(Exception e)
        {
            Debug.LogException(e);
            try
            {
                Game.Recover(e);
            }
            catch (Exception fatal)
            {
                Fail(fatal);
            }
        }

        void OnDestroy()
        {
            if (input != null) input.Dispose();
            if (music != null) music.Stop();
            if (Renderer != null) Renderer.Dispose();
            Cursor.visible = true;
        }

        /// The largest whole-number scale that fits, and the picture size
        /// that then fills the window (a little more of the world shows on
        /// screens that are not exactly 16:9).
        void Layout()
        {
            int sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            scale = Mathf.Max(1, Mathf.Min(sw / BaseW, sh / BaseH));
            // the player may ask for a smaller picture (more of the world shows); never larger than fits
            int want = Game != null && Game.Settings != null ? Game.Settings.pixelScale : 0;
            if (want > 0) scale = Mathf.Max(1, Mathf.Min(scale, want));
            viewW = Mathf.Max(320, Mathf.CeilToInt((float)sw / scale));
            viewH = Mathf.Max(200, Mathf.CeilToInt((float)sh / scale));
        }

        void Update()
        {
            if (failed || Game == null) return;
            try
            {
                Layout();
                input.Read(scale);
                if (AutoRun.Active) AutoRun.Step(this);
                else Game.Update(Time.unscaledDeltaTime, input.State);
                input.Rumble(Game.RumbleLow, Game.RumbleHigh);
                if (music != null) music.Update(Game.Music, Time.unscaledDeltaTime);
            }
            catch (Exception e)
            {
                Rescue(e);
            }
        }

        void LateUpdate()
        {
            if (failed || Game == null) return;
            try
            {
                Game.SafeBuildFrame(frame, viewW, viewH);
                Renderer.Render(frame);
            }
            catch (Exception e)
            {
                Rescue(e);
            }
        }

        void OnApplicationFocus(bool focus)
        {
            if (!failed) Cursor.visible = !focus;
            // never leave a controller rumbling in the background
            if (!focus && input != null) input.StopRumble();
        }

        void OnGUI()
        {
            if (failed)
            {
                GUI.Label(new Rect(20, 20, Screen.width - 40, Screen.height - 40), "Farrowgate stopped because of an error. The details are also in the log file.\n\n" + failure);
                return;
            }
            if (Event.current.type != EventType.Repaint || Renderer == null || Renderer.Output == null) return;
            GUI.DrawTexture(new Rect(0, 0, viewW * scale, viewH * scale), Renderer.Output, ScaleMode.StretchToFill, false);
        }

        /// Save one finished frame as a PNG, at one screen pixel per art pixel.
        public void SaveShot(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, Renderer.CapturePng());
        }
    }

    static class Boot
    {
        /// Start the game in whatever scene is open. Nothing in a scene
        /// refers to the game, so there is nothing to wire up by hand.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (UnityEngine.Object.FindFirstObjectByType<GameRunner>() != null) return;
            var go = new GameObject("Farrowgate");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<GameRunner>();
        }
    }
}
