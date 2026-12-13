// EDITOR ONLY. When the project is opened for the first time, offers to build the scene automatically,
// and afterwards opens the Meow & Dough scene if Unity started with an empty one.

using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MeowAndDough.EditorTools
{
    [InitializeOnLoad]
    public static class FirstOpenPrompt
    {
        private const string AskedKey = "MeowAndDough.AskedToBuild";
        private static bool done;
        private static readonly double startTime;

        static FirstOpenPrompt()
        {
            startTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (done) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;

            string scenePath = PlaceholderSceneBuilder.ScenePathPublic;
            if (File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath), scenePath)))
            {
                done = true;
                // Fresh Unity sessions start with an empty "Untitled" scene: open ours instead.
                var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(active.path) && !active.isDirty)
                    EditorSceneManager.OpenScene(scenePath);
                return;
            }

            // Wait for TextMeshPro's essential resources (Unity shows its own import window for that).
            if (TMP_Settings.defaultFontAsset == null)
            {
                if (EditorApplication.timeSinceStartup - startTime > 300) done = true;
                return;
            }

            done = true;
            if (SessionState.GetBool(AskedKey, false)) return;
            SessionState.SetBool(AskedKey, true);

            if (EditorUtility.DisplayDialog("Meow & Dough",
                    "Welcome! Build the game scene from your art now?\n\n" +
                    "(You can always do it later from the menu: Meow & Dough > Build Scene (your art).)",
                    "Build it", "Not now"))
                PlaceholderSceneBuilder.Run(false);
        }
    }
}
