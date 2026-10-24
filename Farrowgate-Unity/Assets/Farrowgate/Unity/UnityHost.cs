// What the core needs from the machine: files, sound, a place for the save.
using System;
using System.IO;
using UnityEngine;

namespace Farrowgate.Platform
{
    /// Game content, read straight from StreamingAssets/fg (ordinary files
    /// that Unity copies into a build untouched).
    public sealed class DiskFiles : IFiles
    {
        readonly string root;

        public DiskFiles(string root) { this.root = root; }

        public static DiskFiles Default() => new DiskFiles(Path.Combine(Application.streamingAssetsPath, "fg"));

        string P(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        public string Text(string path) => File.ReadAllText(P(path));
        public byte[] Bytes(string path) => File.ReadAllBytes(P(path));
        public bool Exists(string path) => File.Exists(P(path));
    }

    public sealed class UnityHost : IHost
    {
        public const string SaveName = "farrowgate_save.json";
        readonly SfxPlayer sfx;
        readonly string savePath;
        public bool QuitRequested;

        public UnityHost(SfxPlayer sfx)
        {
            this.sfx = sfx;
            savePath = Path.Combine(Application.persistentDataPath, SaveName);
        }

        public string SavePath => savePath;

        /// The save written by the earlier Godot version of the game, if
        /// there is one. It uses the same format, so it carries straight over.
        static string OldSavePath()
        {
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrEmpty(appData)) return null;
                string p = Path.Combine(appData, "Godot", "app_userdata", "Farrowgate", SaveName);
                return File.Exists(p) ? p : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        string SettingsPath => Path.Combine(Application.persistentDataPath, "settings.json");

        public string LoadSettings()
        {
            try { return File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : null; }
            catch (Exception) { return null; }
        }

        /// Written to a temporary file first and swapped in, like the save.
        public void WriteSettings(string text)
        {
            string tmp = SettingsPath + ".tmp";
            File.WriteAllText(tmp, text);
            if (File.Exists(SettingsPath)) File.Delete(SettingsPath);
            File.Move(tmp, SettingsPath);
        }

        public void PlaySfx(string name, float pitch, float volumeDb)
        {
            if (sfx != null) sfx.Play(name, pitch, volumeDb);
        }

        string BackupPath(int n) => savePath + ".bak" + n;

        public bool HasSave()
        {
            if (File.Exists(savePath) || OldSavePath() != null) return true;
            for (int n = 1; n <= SaveFile.Backups; n++)
                if (File.Exists(BackupPath(n))) return true;
            return false;
        }

        public string LoadSave()
        {
            if (File.Exists(savePath)) return File.ReadAllText(savePath);
            string old = OldSavePath();
            return old != null ? File.ReadAllText(old) : null;
        }

        public string LoadBackup(int n)
        {
            string p = BackupPath(n);
            return File.Exists(p) ? File.ReadAllText(p) : null;
        }

        /// Never leaves a half-written save. The new text goes to a
        /// temporary file and is flushed to disk first; only then are the
        /// older saves shuffled down one place and the new one moved in. If
        /// the machine dies at any moment in that sequence there is still a
        /// complete save or a complete backup to load.
        public void WriteSave(string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(savePath));
                string tmp = savePath + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(text);
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(savePath))
                {
                    for (int n = SaveFile.Backups; n >= 2; n--)
                    {
                        string from = BackupPath(n - 1), to = BackupPath(n);
                        if (!File.Exists(from)) continue;
                        if (File.Exists(to)) File.Delete(to);
                        File.Move(from, to);
                    }
                    string first = BackupPath(1);
                    if (File.Exists(first)) File.Delete(first);
                    File.Move(savePath, first);
                }
                File.Move(tmp, savePath);
            }
            catch (Exception e)
            {
                Debug.LogError("Could not write the save: " + e.Message);
                throw;
            }
        }

        public void Log(string text)
        {
            Debug.LogWarning(text);
            try
            {
                File.AppendAllText(Path.Combine(Application.persistentDataPath, "problems.log"), DateTime.Now.ToString("s") + "  " + text + Environment.NewLine + Environment.NewLine);
            }
            catch (Exception) { }
        }

        public void Quit()
        {
            QuitRequested = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ToggleFullscreen()
        {
            if (Screen.fullScreen) Screen.SetResolution(1440, 810, FullScreenMode.Windowed);
            else Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }

        public bool IsFullscreen() => Screen.fullScreen;

        public void ApplyDisplay(Settings s) => ApplyScreen(s);

        /// Full screen or a window of the chosen size, VSync and the frame limit.
        public static void ApplyScreen(Settings s)
        {
            if (s == null) return;
            QualitySettings.vSyncCount = s.vsync ? 1 : 0;
            Application.targetFrameRate = s.vsync || s.fpsCap <= 0 ? -1 : s.fpsCap;
            if (Application.isBatchMode) return;
            int i = Mathf.Clamp(s.windowSize, 0, Settings.WindowW.Length - 1);
            if (s.fullscreen == 1 && !Screen.fullScreen)
                Screen.SetResolution(UnityEngine.Display.main.systemWidth, UnityEngine.Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else if (s.fullscreen == 0)
            {
                int w = Mathf.Min(Settings.WindowW[i], UnityEngine.Display.main.systemWidth), h = Mathf.Min(Settings.WindowH[i], UnityEngine.Display.main.systemHeight);
                if (Screen.fullScreen || Screen.width != w || Screen.height != h) Screen.SetResolution(w, h, FullScreenMode.Windowed);
            }
        }
    }
}
