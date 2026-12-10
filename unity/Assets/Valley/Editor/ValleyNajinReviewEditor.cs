using UnityEditor;
using UnityEditor.SceneManagement;
namespace ValleyCamcorder.Editor {
 public static class ValleyNajinReviewEditor {
  public static void Run(){EditorSceneManager.OpenScene("Assets/Valley/Scenes/HwayangValley.unity");EditorApplication.isPlaying=true;}
 }
}
