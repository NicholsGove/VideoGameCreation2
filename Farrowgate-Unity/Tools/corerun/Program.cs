// Runs the game's own checks without the Unity editor: the core is plain C#,
// so it is compiled with the C# compiler and .NET runtime that ship inside
// Unity, and run against the content in StreamingAssets/fg. Used when the
// editor cannot start (for example while its licence is being renewed).
// Build and run with Tools\corerun\run.ps1. No screenshots: those need Unity.
using System;
using System.IO;
using System.Text;
using Farrowgate;

static class CoreRun
{
    sealed class Files : IFiles
    {
        readonly string root;
        public Files(string root) { this.root = root; }
        string P(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        public string Text(string path) => File.ReadAllText(P(path));
        public byte[] Bytes(string path) => File.ReadAllBytes(P(path));
        public bool Exists(string path) => File.Exists(P(path));
    }

    sealed class Host : IHost
    {
        string save;
        public void PlaySfx(string name, float pitch, float volumeDb) { }
        public bool HasSave() => save != null;
        public string LoadSave() => save;
        public string LoadBackup(int n) => null;
        public void WriteSave(string text) { save = text; }
        public void Quit() { }
        public void ToggleFullscreen() { }
        public void Log(string text) { Console.Error.WriteLine("log: " + text); }
    }

    static int Main(string[] args)
    {
        string root = args.Length > 0 ? args[0] : "Assets/StreamingAssets/fg";
        string only = args.Length > 1 ? args[1] : "";
        var files = new Files(root);
        var log = new StringBuilder();
        void Line(string s) { log.AppendLine(s); Console.WriteLine(s); }
        bool ok = true;
        if (only == "shots") return Shots.Run(files, new Host(), args[2]);
        try
        {
            if (only == "" || only == "smoke")
            {
                var g = new Game(files, new Host());
                g.Rnd = new Rng(20260);
                ok = new SmokeTest(g, Line, null).Run();
            }
            if (only != "smoke")
            {
                var list = AllTests.List();
                if (only != "") list.RemoveAll(t => !t.name.StartsWith(only));
                if (TestRunner.RunAll(files, list, Line) > 0) ok = false;
            }
        }
        catch (Exception e)
        {
            Line("EXCEPTION: " + e);
            ok = false;
        }
        return ok ? 0 : 1;
    }
}
