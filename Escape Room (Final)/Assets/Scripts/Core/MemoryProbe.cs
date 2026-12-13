#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

// Developer-only memory report used by the automated play-through.
// Samples Unity's memory counters and the per-frame garbage allocations
// in each scene and appends them to <OutDir>/memory.txt. Not in builds.
public static class MemoryProbe
{
    static readonly string[] Counters =
    {
        "Total Used Memory", "Total Reserved Memory", "GC Used Memory", "GC Reserved Memory",
        "Gfx Used Memory", "Audio Used Memory",
        "Texture Memory", "Texture Count", "Mesh Memory", "Mesh Count",
        "AnimationClip Memory", "AnimationClip Count", "AudioClip Memory", "AudioClip Count",
        "Render Textures Bytes", "Render Textures Count",
    };

    public static IEnumerator Sample(string label, string outDir, int frames = 240)
    {
        // Let loading settle, then measure garbage made per frame.
        yield return null;
        var gcFrame = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", frames);
        var gcCount = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count", frames);
        for (int i = 0; i < frames; i++) yield return null;

        var sb = new StringBuilder();
        sb.AppendLine("== " + label + " ==");
        foreach (string name in Counters)
        {
            using var r = ProfilerRecorder.StartNew(ProfilerCategory.Memory, name);
            yield return null;   // a counter needs one frame to fill in
            if (!r.Valid) continue;
            long v = r.LastValue;
            bool bytes = name.Contains("Memory") || name.Contains("Bytes");
            sb.AppendLine("  " + name + ": " + (bytes ? Mb(v) : v.ToString()));
        }
        sb.AppendLine("  Mono heap (Profiler): " + Mb(Profiler.GetMonoUsedSizeLong()) + " used / " + Mb(Profiler.GetMonoHeapSizeLong()));
        sb.AppendLine("  GC allocated per frame (avg over " + gcFrame.Count + "): " + Avg(gcFrame).ToString("F0") + " B, allocations/frame " + Avg(gcCount).ToString("F1"));
        gcFrame.Dispose(); gcCount.Dispose();

        // Biggest loaded game assets (things from Assets/ or made by the scene).
        sb.AppendLine("  Largest loaded textures/meshes/clips:");
        var list = new System.Collections.Generic.List<(long, string)>();
        foreach (Object o in Resources.FindObjectsOfTypeAll<Object>())
        {
            if (!(o is Texture || o is Mesh || o is AudioClip || o is AnimationClip)) continue;
            string path = UnityEditor.AssetDatabase.GetAssetPath(o);
            if (!string.IsNullOrEmpty(path) && !path.StartsWith("Assets/")) continue;
            if (string.IsNullOrEmpty(path) && (o.hideFlags & HideFlags.HideAndDontSave) != 0) continue;
            list.Add((Profiler.GetRuntimeMemorySizeLong(o), o.GetType().Name + " " + o.name + (string.IsNullOrEmpty(path) ? " (runtime)" : " (" + path + ")")));
        }
        list.Sort((a, b) => b.Item1.CompareTo(a.Item1));
        long total = 0; foreach (var e in list) total += e.Item1;
        sb.AppendLine("    total of " + list.Count + " game assets: " + Mb(total));
        for (int i = 0; i < Mathf.Min(15, list.Count); i++) sb.AppendLine("    " + Mb(list[i].Item1) + "  " + list[i].Item2);

        string text = sb.ToString();
        Debug.Log("[Playtest] memory\n" + text);
        File.AppendAllText(Path.Combine(outDir, "memory.txt"), text);
    }

    static double Avg(ProfilerRecorder r)
    {
        int n = r.Capacity < r.Count ? r.Capacity : r.Count;
        if (n == 0) return 0;
        var samples = new System.Collections.Generic.List<ProfilerRecorderSample>(n);
        r.CopyTo(samples);
        double s = 0; foreach (var x in samples) s += x.Value;
        return s / samples.Count;
    }

    static string Mb(long b) => (b / (1024.0 * 1024.0)).ToString("F1") + " MB";
}
#endif
