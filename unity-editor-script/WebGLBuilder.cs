// Put this file in your Unity project at: Assets/Editor/WebGLBuilder.cs
// Then use the menu:  Web > Build Game for Website
//
// It applies the WebGL settings that GitHub Pages needs and builds the game
// into the website's docs/game folder, replacing the old build.
#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WebGLBuilder
{
    const string PrefKey = "WebGLBuilder.OutputFolder";

    [MenuItem("Web/Build Game for Website")]
    public static void Build()
    {
        string outputFolder = FindOutputFolder();
        if (string.IsNullOrEmpty(outputFolder)) return;

        // Scenes: every scene ticked in File > Build Settings, in that order.
        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("No scenes",
                "Add your menu, lodge and maze scenes in File > Build Settings first (menu scene at the top).", "OK");
            return;
        }

        // ---- Settings GitHub Pages needs ----
        // GitHub Pages can't send "Content-Encoding" headers, so the game
        // must decompress its own files in the browser.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;          // faster second visit
        PlayerSettings.defaultWebScreenWidth = 1280;
        PlayerSettings.defaultWebScreenHeight = 720;
        PlayerSettings.runInBackground = true;

        // Remove the old build (only the files Unity makes) so nothing stale is left.
        DeleteIfExists(Path.Combine(outputFolder, "Build"));
        DeleteIfExists(Path.Combine(outputFolder, "TemplateData"));
        string oldIndex = Path.Combine(outputFolder, "index.html");
        if (File.Exists(oldIndex)) File.Delete(oldIndex);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputFolder,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            double mb = summary.totalSize / (1024.0 * 1024.0);
            Debug.Log($"WebGL build done: {outputFolder} ({mb:F1} MB)");
            EditorUtility.DisplayDialog("Build finished",
                $"The game was built into:\n{outputFolder}\n\nSize: {mb:F1} MB\n\n" +
                "Next: test it (see STEPS.md), then commit and push.", "OK");
            EditorUtility.RevealInFinder(Path.Combine(outputFolder, "index.html"));
        }
        else
        {
            EditorUtility.DisplayDialog("Build failed",
                $"Result: {summary.result}. Check the Console for the red errors.", "OK");
        }
    }

    [MenuItem("Web/Choose Website Folder...")]
    public static void ChooseFolder()
    {
        EditorPrefs.DeleteKey(PrefKey);
        FindOutputFolder();
    }

    // Looks for a docs/ folder next to or above the Unity project.
    static string FindOutputFolder()
    {
        string saved = EditorPrefs.GetString(PrefKey, "");
        if (!string.IsNullOrEmpty(saved) && Directory.Exists(saved)) return saved;

        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string[] guesses =
        {
            Path.Combine(projectRoot, "docs"),
            Path.Combine(Directory.GetParent(projectRoot).FullName, "docs"),
        };

        string docs = guesses.FirstOrDefault(Directory.Exists);
        string folder;
        if (docs != null)
        {
            folder = Path.Combine(docs, "game");
        }
        else
        {
            folder = EditorUtility.SaveFolderPanel(
                "Pick the website's docs/game folder", projectRoot, "game");
            if (string.IsNullOrEmpty(folder)) return null;
        }

        Directory.CreateDirectory(folder);
        EditorPrefs.SetString(PrefKey, folder);
        return folder;
    }

    static void DeleteIfExists(string dir)
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }
}
#endif
