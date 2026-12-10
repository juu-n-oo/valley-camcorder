using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ValleyCamcorder.Editor
{
    public static class ValleyNajinReviewEditor
    {
        const string Scene = "Assets/Valley/Scenes/HwayangValley.unity";

        public static void Run()
        {
            EditorSceneManager.OpenScene(Scene);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Valley/Verify Najin and Bicycle")]
        static void VerifyInteractively()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var project = Path.GetDirectoryName(Application.dataPath);
            var workspace = Path.GetFullPath(Path.Combine(project, "..", ".."));
            var output = Path.Combine(workspace, "_work", "unity-integration24", "interactive");
            SessionState.SetString("Valley.NajinReview.Output", output);
            Run();
        }
    }
}
