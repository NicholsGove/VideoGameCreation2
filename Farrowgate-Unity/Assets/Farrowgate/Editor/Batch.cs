// Things that can be run from the Farrowgate menu or from the command line:
//
//   Unity.exe -batchmode -projectPath . -executeMethod Farrowgate.EditorTools.Batch.Setup
//   Unity.exe -batchmode -projectPath . -executeMethod Farrowgate.EditorTools.Batch.BuildWindows
//   Unity.exe -batchmode -projectPath . -executeMethod Farrowgate.EditorTools.Batch.Smoke -fgLog <file>
//   Unity.exe -batchmode -projectPath . -executeMethod Farrowgate.EditorTools.Batch.Shots -fgShots <folder> -fgLog <file>
using System;
using System.IO;
using System.Text;
using Farrowgate.Platform;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Farrowgate.EditorTools
{
    public static class Batch
    {
        public const string WindowsBuild = "Builds/Windows/Farrowgate.exe";

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        static void Finish(int code)
        {
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static void Setup()
        {
            ProjectSetup.Ensure();
            AssetDatabase.SaveAssets();
            Debug.Log("Farrowgate: project set up.");
            Finish(0);
        }

        [MenuItem("Farrowgate/Build Windows Player")]
        public static void BuildWindows()
        {
            ProjectSetup.Ensure();
            AssetDatabase.SaveAssets();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = WindowsBuild,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log("Farrowgate build: " + s.result + ", " + (s.totalSize / (1024 * 1024)) + " MB, " + s.totalErrors + " errors, " + s.totalWarnings + " warnings, " + s.outputPath);
            if (s.result == BuildResult.Succeeded && !Application.isBatchMode) EditorUtility.RevealInFinder(WindowsBuild);
            Finish(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// The automated play-through, in the editor, with no window.
        public static bool RunSmoke(string shotDir, StringBuilder log)
        {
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
            bool ok;
            try
            {
                var test = new SmokeTest(g, s => log.AppendLine(s), shot);
                ok = test.Run();
                if (TestRunner.RunAll(files, AllTests.List(), s => log.AppendLine(s)) > 0) ok = false;
                if (!MusicPlayer.CheckClips(g.Data.music, s => log.AppendLine(s))) ok = false;
                log.AppendLine("unity " + Application.unityVersion + ", " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ")");
            }
            catch (Exception e)
            {
                log.AppendLine("EXCEPTION: " + e);
                ok = false;
            }
            if (painter != null) painter.Dispose();
            return ok;
        }

        static void RunAndReport(string shotDir)
        {
            var log = new StringBuilder();
            bool ok = RunSmoke(shotDir, log);
            string path = Arg("-fgLog");
            if (path != null) File.WriteAllText(path, log.ToString());
            Debug.Log(log.ToString());
            Finish(ok ? 0 : 1);
        }

        [MenuItem("Farrowgate/Run Play-through Test")]
        public static void Smoke() { RunAndReport(null); }

        public static void Shots() { RunAndReport(Arg("-fgShots") ?? "Shots"); }
    }
}
