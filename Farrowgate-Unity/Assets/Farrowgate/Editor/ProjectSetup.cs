// Keeps the project in the state the game expects, so it works from a fresh
// clone with nothing to click: a scene to build, and the few player
// settings that matter for pixel art.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Farrowgate.EditorTools
{
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode) Ensure();
            };
        }

        public static void Ensure()
        {
            // The game builds itself at run time, so the scene is empty. It
            // only has to exist for a build to have something to start in.
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length != 1 || scenes[0].path != ScenePath || !scenes[0].enabled)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            if (PlayerSettings.productName != "Farrowgate") PlayerSettings.productName = "Farrowgate";
            if (PlayerSettings.companyName != "Farrowgate") PlayerSettings.companyName = "Farrowgate";
            // colours are authored for the screen and blended as they are
            if (PlayerSettings.colorSpace != ColorSpace.Gamma) PlayerSettings.colorSpace = ColorSpace.Gamma;
            if (!PlayerSettings.runInBackground) PlayerSettings.runInBackground = true;
            if (!PlayerSettings.resizableWindow) PlayerSettings.resizableWindow = true;
            if (PlayerSettings.forceSingleInstance) PlayerSettings.forceSingleInstance = false;
        }

        [MenuItem("Farrowgate/Open Save Folder")]
        static void OpenSaveFolder()
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            EditorUtility.RevealInFinder(Application.persistentDataPath);
        }
    }
}
