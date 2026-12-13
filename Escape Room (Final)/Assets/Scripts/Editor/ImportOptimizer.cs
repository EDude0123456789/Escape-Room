using UnityEditor;
using UnityEngine;

// Memory-saving import rules, applied automatically whenever these assets are
// (re)imported. None of them change how the game looks or sounds:
//  - Models: no cameras (see below), no tangents (no material in the game uses a normal map, so
//    tangents were never read) and "Optimal" animation compression.
//  - Music streams from disk instead of being fully decoded into memory;
//    the long ambience loops stay compressed in memory.
// Run "Escape Room/Apply Memory Optimizations" once to reimport existing assets.
public class ImportOptimizer : AssetPostprocessor
{
    const int Version = 2;
    public override uint GetVersion() => Version;

    static bool IsGameModel(string path) =>
        path.StartsWith("Assets/Models/") || path.StartsWith("Assets/PlayerFBX_Keepsakes/");

    void OnPreprocessModel()
    {
        if (!IsGameModel(assetPath)) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        mi.importTangents = ModelImporterTangents.None;
        mi.animationCompression = ModelImporterAnimationCompression.Optimal;
        // Some models were exported with a camera inside (AJ.fbx has one).
        // An imported camera renders on top of the player's camera, so never
        // import them; the scenes make their own cameras.
        mi.importCameras = false;
    }

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        AudioImporter ai = (AudioImporter)assetImporter;
        AudioImporterSampleSettings s = ai.defaultSampleSettings;
        if (file.StartsWith("music_"))
            s.loadType = AudioClipLoadType.Streaming;
        else if (file.EndsWith("_loop"))
            s.loadType = AudioClipLoadType.CompressedInMemory;
        else
            return;   // short sound effects stay decoded for instant playback
        ai.defaultSampleSettings = s;
    }

    [MenuItem("Escape Room/Apply Memory Optimizations")]
    public static void ReimportAll()
    {
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model t:AudioClip", new[] { "Assets/Models", "Assets/PlayerFBX_Keepsakes", "Assets/Resources/Audio" }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets();
        Debug.Log("[ImportOptimizer] reimported models and audio with memory-saving settings");
    }
}
