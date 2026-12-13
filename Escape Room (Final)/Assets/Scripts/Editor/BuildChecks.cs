using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Developer checks: renders preview images of each scene and verifies
// NavMesh paths (run with -executeMethod BuildChecks.Run).
public static class BuildChecks
{
    static string outDir;

    public static void Run()
    {
        outDir = System.Environment.GetEnvironmentVariable("CHECK_OUT") ?? "Temp/Checks";
        Directory.CreateDirectory(outDir);

        // ---- Escape room ----
        EditorSceneManager.OpenScene("Assets/Scenes/EscapeRoom.unity");
        GameObject room = GameObject.Find("Room");
        RoomMap m = new RoomMap(room);
        foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>()) ps.Simulate(2f, true, true);
        Shot("room_overview", m.B(-7.5f, -8.5f, 5.5f), m.B(2f, 4f, 1.5f));
        Shot("room_fireplace", m.B(-5.3f, 4.5f, 2.2f), m.B(-5.3f, 9f, 0.8f));
        Shot("room_door", m.B(5.8f, 3.0f, 2.0f), m.B(5.8f, 7.1f, 1.6f));
        Shot("room_kitchen", m.B(3.5f, -5.5f, 2.4f), m.B(8.8f, -6.5f, 2.0f));
        Shot("room_balcony", m.B(6.0f, 2.0f, 6.0f), m.B(8.5f, 7.5f, 3.9f));
        Shot("room_wall_cipher", m.B(-6.0f, 4.8f, 2.6f), m.B(-9.6f, 4.8f, 3.0f), true);

        Vector3 start = GameObject.Find("PlayerStart").transform.position;
        Path("start -> balcony chest", start, m.B(8.3f, 6.3f, 3.81f));
        Path("start -> balcony bulb", start, m.B(8.1f, 8.9f, 3.81f));
        Path("start -> knob", start, m.B(8.0f, 2.3f, 3.81f));
        Path("start -> poker", start, m.B(-8.6f, 4.8f, 0.05f));
        Path("start -> exit closet", start, m.B(5.8f, 8.5f, 0.05f));
        Path("start -> key", start, m.B(7.6f, -8.85f, 0.05f));
        Headroom("start -> balcony chest", start, m.B(8.3f, 6.3f, 3.81f));
        Headroom("start -> balcony bulb", start, m.B(8.1f, 8.9f, 3.81f));
        Headroom("start -> knob", start, m.B(8.0f, 2.3f, 3.81f));

        // ---- Outdoor ----
        EditorSceneManager.OpenScene("Assets/Scenes/Outdoor.unity");
        foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>()) ps.Simulate(8f, true, true);
        Vector3 remy = GameObject.Find("Remy").transform.position;
        Vector3 furnace = GameObject.Find("Furnace").transform.position;
        Vector3 bridge = GameObject.Find("Bridge").transform.position;
        Path("remy -> furnace", remy, furnace);
        for (int i = 1; i <= 3; i++)
        {
            GameObject w = GameObject.Find("Firewood" + i);
            if (w) Path("remy -> firewood" + i, remy, w.transform.position);
        }
        NavMeshPath p = new NavMeshPath();
        NavMesh.CalculatePath(Sample(remy), Sample(furnace), NavMesh.AllAreas, p);
        bool usesBridge = false;
        foreach (Vector3 c in p.corners) if (Vector3.Distance(new Vector3(c.x, 0, c.z), new Vector3(bridge.x, 0, bridge.z)) < 9f && c.y > -1f) usesBridge = true;
        Debug.Log("[Checks] path passes over bridge area: " + usesBridge);
        bool water = NavMesh.SamplePosition(bridge + Vector3.down * 5f, out NavMeshHit wh, 1.0f, NavMesh.AllAreas);
        Debug.Log("[Checks] navmesh on river surface: " + water + (water ? " at " + wh.position : ""));

        Shot("out_overview", new Vector3(120, 140, -40), new Vector3(120, 0, 120), false, 60f);
        Shot("out_top", new Vector3(120, 230, 120.1f), new Vector3(120, 0, 120), false, 60f);
        Shot("out_entrance", remy + new Vector3(0, 8, -10), remy + Vector3.up);
        Shot("out_bridge", bridge + new Vector3(-14, 7, -14), bridge);
        GameObject factory = GameObject.Find("Factory");
        Shot("out_factory", furnace + factory.transform.forward * 9f + Vector3.up * 4f, factory.transform.position + Vector3.up * 6f);
        GameObject rm = GameObject.Find("Remy"); rm.transform.position = furnace + factory.transform.forward * 3f;
        Shot("out_remy_close", rm.transform.position + factory.transform.forward * 4f + Vector3.up * 2f, rm.transform.position + Vector3.up * 1f);

        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        Camera mc = Camera.main;
        Shot("menu", mc.transform.position, mc.transform.position + mc.transform.forward);
        Debug.Log("[Checks] done");
    }

    static Vector3 Sample(Vector3 p)
    {
        return NavMesh.SamplePosition(p, out NavMeshHit h, 4f, NavMesh.AllAreas) ? h.position : p;
    }

    // Smallest gap above the walkable path (the player needs eyeHeight + 0.25 = 2.85 m).
    static void Headroom(string label, Vector3 a, Vector3 b)
    {
        Physics.SyncTransforms();
        NavMeshPath p = new NavMeshPath();
        NavMesh.SamplePosition(a, out NavMeshHit ha, 3f, NavMesh.AllAreas);
        NavMesh.SamplePosition(b, out NavMeshHit hb, 3f, NavMesh.AllAreas);
        NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, p);
        float min = 999f; Vector3 at = Vector3.zero; string what = "";
        for (int i = 1; i < p.corners.Length; i++)
            for (float t = 0; t <= 1f; t += 0.02f)
            {
                Vector3 q = Vector3.Lerp(p.corners[i - 1], p.corners[i], t) + Vector3.up * 1.2f;
                bool hitSomething = Physics.Raycast(q, Vector3.up, out RaycastHit h, 20f, ~0, QueryTriggerInteraction.Ignore);
                float d = hitSomething ? h.distance + 1.2f : 20f;
                if (d < min) { min = d; at = q; what = hitSomething ? h.collider.name : ""; }
            }
        Debug.Log($"[Checks] headroom {label}: min {min:F2} m at {at} under '{what}' ({(min >= 2.9f ? "OK" : "TOO LOW")})");
    }

    static void Path(string label, Vector3 a, Vector3 b)
    {
        NavMeshPath p = new NavMeshPath();
        bool okA = NavMesh.SamplePosition(a, out NavMeshHit ha, 3f, NavMesh.AllAreas);
        bool okB = NavMesh.SamplePosition(b, out NavMeshHit hb, 3f, NavMesh.AllAreas);
        if (!okA || !okB) { Debug.Log($"[Checks] {label}: NO NAVMESH near {(okA ? "end" : "start")} ({a} -> {b})"); return; }
        NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, p);
        Debug.Log($"[Checks] {label}: {p.status}, corners {p.corners.Length}, end {(p.corners.Length > 0 ? p.corners[^1] : Vector3.zero)} target {hb.position}");
    }

    static void Shot(string name, Vector3 from, Vector3 to, bool lit = false, float fov = 70f)
    {
        GameObject g = new GameObject("CheckCam");
        Camera c = g.AddComponent<Camera>();
        c.fieldOfView = fov;
        c.farClipPlane = 1000f;
        c.nearClipPlane = 0.05f;
        g.transform.position = from;
        g.transform.LookAt(to);
        RenderTexture rt = new RenderTexture(1280, 720, 24);
        c.targetTexture = rt;
        if (lit)
        {
            GameObject cipher = GameObject.Find("CipherOnWall");
            if (cipher) cipher.SetActive(true);
        }
        c.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(System.IO.Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(g);
    }
}
