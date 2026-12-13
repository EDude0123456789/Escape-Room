using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Renders a straight-down picture of the Outdoor maze and writes where the
// key objects are (in image pixels) so a labelled overview map can be drawn.
// Batch: -executeMethod MazeMap.Render (env MAP_OUT = output folder).
public static class MazeMap
{
    const int Px = 2048;
    const float Size = 240f;

    public static void Render()
    {
        string outDir = System.Environment.GetEnvironmentVariable("MAP_OUT") ?? "Temp/Map";
        Directory.CreateDirectory(outDir);
        EditorSceneManager.OpenScene("Assets/Scenes/Outdoor.unity");
        // Hide trees/rocks and the minimap icons so the corridors read clearly.
        GameObject scenery = GameObject.Find("Scenery");
        if (scenery) scenery.SetActive(false);
        foreach (MapIcon icon in Object.FindObjectsByType<MapIcon>(FindObjectsSortMode.None)) icon.gameObject.SetActive(false);

        GameObject g = new GameObject("MapCam");
        Camera c = g.AddComponent<Camera>();
        c.orthographic = true;
        c.orthographicSize = Size * 0.5f;
        c.aspect = 1f;
        c.nearClipPlane = 1f;
        c.farClipPlane = 500f;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = Color.black;
        g.transform.position = new Vector3(Size * 0.5f, 200f, Size * 0.5f);
        g.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // up = +Z (north)
        RenderTexture rt = new RenderTexture(Px, Px, 24);
        c.targetTexture = rt;
        c.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(Px, Px, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Px, Px), 0, 0);
        File.WriteAllBytes(Path.Combine(outDir, "maze_top.png"), tex.EncodeToPNG());
        RenderTexture.active = null;

        using (StreamWriter w = new StreamWriter(Path.Combine(outDir, "maze_points.txt")))
        {
            foreach (string n in new[] { "Remy", "Firewood1", "Firewood2", "Firewood3", "Furnace", "Factory", "Bridge", "The Boss", "Boss" })
            {
                GameObject o = GameObject.Find(n);
                if (o) w.WriteLine($"P|{n}|{Pix(c, o.transform.position)}");
            }
            GameObject remy = GameObject.Find("Remy"), furnace = GameObject.Find("Furnace");
            if (remy && furnace)
            {
                NavMeshPath p = new NavMeshPath();
                NavMesh.SamplePosition(remy.transform.position, out NavMeshHit a, 5f, NavMesh.AllAreas);
                NavMesh.SamplePosition(furnace.transform.position, out NavMeshHit b, 8f, NavMesh.AllAreas);
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, p);
                foreach (Vector3 v in p.corners) w.WriteLine($"C|{Pix(c, v)}");
            }
        }
        Debug.Log("[MazeMap] written to " + outDir);
    }

    static string Pix(Camera c, Vector3 world)
    {
        Vector3 v = c.WorldToViewportPoint(world);
        return $"{v.x * Px:F0}|{(1f - v.y) * Px:F0}";
    }
}
