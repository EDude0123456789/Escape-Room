using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Starts the automated play-through (developer check).
[InitializeOnLoad]
public static class PlaytestLauncher
{
    const string Key = "EscapeRoom.RunPlaytest";

    static PlaytestLauncher()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                SessionState.SetBool(Key, false);
                string outDir = System.Environment.GetEnvironmentVariable("CHECK_OUT");
                if (!string.IsNullOrEmpty(outDir)) PlaytestDriver.OutDir = outDir;
                new GameObject("PlaytestDriver").AddComponent<PlaytestDriver>();
            }
        };
    }

    [MenuItem("Escape Room/Run Automated Playtest")]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }
}
