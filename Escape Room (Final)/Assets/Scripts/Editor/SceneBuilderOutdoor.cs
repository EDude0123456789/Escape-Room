using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

// Level 2: mountain maze on Unity Terrain, ravine + bridge, factory goal,
// Cinemachine follow camera, minimap PIP, Timeline ending.
public static partial class SceneBuilder
{
    const int MazeN = 7;            // 7 x 7 cells
    const float Cell = 30f;          // metres per cell
    const float TerrainSize = 240f;
    const float RemyScale = 0.82f;   // smaller Remy so he fits the balcony chair
    const float TerrainHeight = 60f;
    const float BaseY = -12f;        // terrain object y; path level is world y = 0
    const float PathHalfWidth = 5.5f;
    const float RavineHalf = 5f;     // half-width of the water channel along the corridor

    static float MazeOffset => (TerrainSize - MazeN * Cell) * 0.5f;

    static Vector3 CellPos(int cx, int cz) => new Vector3(MazeOffset + (cx + 0.5f) * Cell, 0f, MazeOffset + (cz + 0.5f) * Cell);

    class Maze
    {
        public bool[,] eastOpen = new bool[MazeN, MazeN];   // wall between (x,z) and (x+1,z) open
        public bool[,] northOpen = new bool[MazeN, MazeN];  // between (x,z) and (x,z+1)
        public List<Vector2Int> solution = new List<Vector2Int>();
        public List<Vector2Int> deadEnds = new List<Vector2Int>();
        public List<(Vector2Int a, Vector2Int b)> edges = new List<(Vector2Int, Vector2Int)>();

        public IEnumerable<Vector2Int> Neighbours(Vector2Int c)
        {
            if (c.x < MazeN - 1 && eastOpen[c.x, c.y]) yield return new Vector2Int(c.x + 1, c.y);
            if (c.x > 0 && eastOpen[c.x - 1, c.y]) yield return new Vector2Int(c.x - 1, c.y);
            if (c.y < MazeN - 1 && northOpen[c.x, c.y]) yield return new Vector2Int(c.x, c.y + 1);
            if (c.y > 0 && northOpen[c.x, c.y - 1]) yield return new Vector2Int(c.x, c.y - 1);
        }
    }

    static Maze GenerateMaze(int seed)
    {
        Maze m = new Maze();
        System.Random rng = new System.Random(seed);
        bool[,] visited = new bool[MazeN, MazeN];
        Stack<Vector2Int> stack = new Stack<Vector2Int>();
        stack.Push(Vector2Int.zero);
        visited[0, 0] = true;
        while (stack.Count > 0)
        {
            Vector2Int c = stack.Peek();
            List<Vector2Int> opts = new List<Vector2Int>();
            foreach (Vector2Int d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
            {
                Vector2Int n = c + d;
                if (n.x >= 0 && n.y >= 0 && n.x < MazeN && n.y < MazeN && !visited[n.x, n.y]) opts.Add(n);
            }
            if (opts.Count == 0) { stack.Pop(); continue; }
            Vector2Int nx = opts[rng.Next(opts.Count)];
            if (nx.x != c.x) m.eastOpen[Mathf.Min(nx.x, c.x), c.y] = true;
            else m.northOpen[c.x, Mathf.Min(nx.y, c.y)] = true;
            m.edges.Add((c, nx));
            visited[nx.x, nx.y] = true;
            stack.Push(nx);
        }

        // A couple of extra openings make loops so The Boss can be avoided.
        m.eastOpen[2, 4] = true; m.northOpen[4, 2] = true;

        // Solution path (BFS from entrance to the factory corner).
        Vector2Int goal = new Vector2Int(MazeN - 1, MazeN - 1);
        Dictionary<Vector2Int, Vector2Int> prev = new Dictionary<Vector2Int, Vector2Int>();
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        q.Enqueue(Vector2Int.zero);
        prev[Vector2Int.zero] = Vector2Int.zero;
        while (q.Count > 0)
        {
            Vector2Int c = q.Dequeue();
            if (c == goal) break;
            foreach (Vector2Int n in m.Neighbours(c))
                if (!prev.ContainsKey(n)) { prev[n] = c; q.Enqueue(n); }
        }
        for (Vector2Int c = goal; c != Vector2Int.zero; c = prev[c]) m.solution.Add(c);
        m.solution.Add(Vector2Int.zero);
        m.solution.Reverse();

        for (int x = 0; x < MazeN; x++)
            for (int z = 0; z < MazeN; z++)
            {
                Vector2Int c = new Vector2Int(x, z);
                if (m.Neighbours(c).Count() == 1 && c != Vector2Int.zero && c != goal) m.deadEnds.Add(c);
            }
        return m;
    }

    static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    static void BuildOutdoorScene()
    {
        Scene s = NewScene("Outdoor");
        Maze maze = GenerateMaze(204);

        // Corridor segments (world XZ) for every open connection.
        List<(Vector2 a, Vector2 b)> segs = new List<(Vector2, Vector2)>();
        for (int x = 0; x < MazeN; x++)
            for (int z = 0; z < MazeN; z++)
            {
                Vector3 c = CellPos(x, z);
                if (x < MazeN - 1 && maze.eastOpen[x, z]) segs.Add((new Vector2(c.x, c.z), new Vector2(c.x + Cell, c.z)));
                if (z < MazeN - 1 && maze.northOpen[x, z]) segs.Add((new Vector2(c.x, c.z), new Vector2(c.x, c.z + Cell)));
            }
        // Entrance tunnel south of cell (0,0) and goal clearing.
        Vector3 entrance = CellPos(0, 0);
        Vector3 goal = CellPos(MazeN - 1, MazeN - 1);

        // Ravine: a corridor on the solution path roughly in the middle.
        int mid = maze.solution.Count / 2;
        Vector3 ra = CellPos(maze.solution[mid].x, maze.solution[mid].y);
        Vector3 rb = CellPos(maze.solution[mid + 1].x, maze.solution[mid + 1].y);
        Vector2 ravineCenter = new Vector2((ra.x + rb.x) * 0.5f, (ra.z + rb.z) * 0.5f);
        Vector2 ravineDir = new Vector2(rb.x - ra.x, rb.z - ra.z).normalized;     // direction of travel

        // ---- Terrain heights ----
        int res = 513;
        TerrainData td = new TerrainData();
        // Save the asset first so the splat (texture) maps are stored with it.
        BuildHelpers.SaveAsset(td, "Assets/Scenes/Outdoor_TerrainData.asset");
        td.heightmapResolution = res;
        td.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
        float[,] h = new float[res, res];
        float[,] pathMask = new float[res, res];
        float[,] sandMask = new float[res, res];
        for (int iz = 0; iz < res; iz++)
            for (int ix = 0; ix < res; ix++)
            {
                float wx = ix / (float)(res - 1) * TerrainSize;
                float wz = iz / (float)(res - 1) * TerrainSize;
                Vector2 p = new Vector2(wx, wz);
                float d = float.MaxValue;
                foreach (var sg in segs) d = Mathf.Min(d, DistToSegment(p, sg.a, sg.b));
                d = Mathf.Min(d, Vector2.Distance(p, new Vector2(goal.x, goal.z)) - 9f);       // factory clearing
                d = Mathf.Min(d, Vector2.Distance(p, new Vector2(entrance.x, entrance.z)) - 3f);

                float noise = Mathf.PerlinNoise(wx * 0.035f, wz * 0.035f) * 0.6f + Mathf.PerlinNoise(wx * 0.11f + 30, wz * 0.11f) * 0.4f;
                float wall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathHalfWidth, PathHalfWidth + 7f, d));
                float mountain = 14f + noise * 22f + Mathf.Max(0, d - 14f) * 0.4f;
                float edge = Mathf.Min(Mathf.Min(wx, wz), Mathf.Min(TerrainSize - wx, TerrainSize - wz));
                if (edge < 12f) mountain += (12f - edge) * 2f;   // tall outer rim
                float height = wall * mountain + (1f - wall) * (Mathf.PerlinNoise(wx * 0.2f, wz * 0.2f) * 0.3f);

                // Ravine: water channel across the corridor
                Vector2 rel = p - ravineCenter;
                float along = Mathf.Abs(Vector2.Dot(rel, ravineDir));
                float across = Mathf.Abs(Vector2.Dot(rel, new Vector2(-ravineDir.y, ravineDir.x)));
                if (across < PathHalfWidth + 9f)
                {
                    float cut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RavineHalf - 1.5f, RavineHalf + 0.5f, along));
                    height = Mathf.Lerp(height, -8f, cut);
                    if (along < RavineHalf + 4f) sandMask[iz, ix] = 1f - Mathf.InverseLerp(RavineHalf, RavineHalf + 4f, along);
                }
                h[iz, ix] = Mathf.Clamp01((height - BaseY) / TerrainHeight);
                pathMask[iz, ix] = 1f - wall;
            }
        td.SetHeights(0, 0, h);

        // ---- Terrain textures: grass, rock (steep), dirt (paths), sand (ravine banks) ----
        TerrainLayer L(string tex, float tile)
        {
            TerrainLayer tl = new TerrainLayer { diffuseTexture = BuildHelpers.Tex(tex), tileSize = new Vector2(tile, tile) };
            return BuildHelpers.SaveAsset(tl, "Assets/Material/Terrain/" + tex + "Layer.terrainlayer");
        }
        td.terrainLayers = new[] { L("Grass", 8f), L("Rock", 10f), L("Dirt", 6f), L("Sand", 6f) };
        int ar = 256;
        td.alphamapResolution = ar;
        float[,,] alpha = new float[ar, ar, 4];
        for (int z = 0; z < ar; z++)
            for (int x = 0; x < ar; x++)
            {
                float nx = x / (float)(ar - 1), nz = z / (float)(ar - 1);
                float steep = td.GetSteepness(nx, nz);
                int hx = Mathf.RoundToInt(nx * (res - 1)), hz = Mathf.RoundToInt(nz * (res - 1));
                float path = pathMask[hz, hx];
                float sand = sandMask[hz, hx];
                float height01 = h[hz, hx];
                float rock = Mathf.Clamp01((steep - 28f) / 15f) + Mathf.Clamp01((height01 - 0.75f) * 6f);
                float w0 = Mathf.Clamp01(1f - rock) * (1f - path);
                float w1 = Mathf.Clamp01(rock) * (1f - path * 0.5f);
                float w2 = path * (1f - sand);
                float w3 = sand * 1.5f;
                float sum = w0 + w1 + w2 + w3 + 1e-4f;
                alpha[z, x, 0] = w0 / sum; alpha[z, x, 1] = w1 / sum; alpha[z, x, 2] = w2 / sum; alpha[z, x, 3] = w3 / sum;
            }
        td.SetAlphamaps(0, 0, alpha);
        EditorUtility.SetDirty(td);
        AssetDatabase.SaveAssets();
        GameObject terrainGo = Terrain.CreateTerrainGameObject(td);
        terrainGo.name = "Mountain Terrain";
        terrainGo.transform.position = new Vector3(0, BaseY, 0);
        Terrain terrain = terrainGo.GetComponent<Terrain>();
        terrain.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/TerrainLit.mat");
        float H(Vector3 p) => terrain.SampleHeight(p) + BaseY;

        // ---- Lighting / sky ----
        GameObject sun = new GameObject("Sun");
        Light sl = sun.AddComponent<Light>();
        sl.type = LightType.Directional;
        sl.intensity = 1.3f;
        sl.color = new Color(1f, 0.95f, 0.85f);
        sl.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
        RenderSettings.sun = sl;
        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.5f, 0.5f, 0.45f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.22f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.7f, 0.78f, 0.85f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 80f;
        RenderSettings.fogEndDistance = 320f;

        // ---- Water + bridge ----
        Material water = BuildHelpers.Transparent("Water", new Color(0.12f, 0.35f, 0.55f, 0.78f));
        water.SetTexture("_BaseMap", BuildHelpers.Tex("Water"));
        Vector3 rc = new Vector3(ravineCenter.x, -5f, ravineCenter.y);
        GameObject waterGo = BuildHelpers.Prim(PrimitiveType.Cube, "River", null, rc, new Vector3(PathHalfWidth * 2f + 24f, 0.2f, RavineHalf * 2f + 2f), water, false);
        waterGo.transform.rotation = Quaternion.LookRotation(new Vector3(ravineDir.x, 0, ravineDir.y), Vector3.up);
        waterGo.transform.localScale = new Vector3(PathHalfWidth * 2f + 26f, 0.2f, RavineHalf * 2f + 3f);

        GameObject bridge = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/Bridge.fbx"));
        bridge.name = "Bridge";
        bridge.transform.position = new Vector3(ravineCenter.x, 0.05f, ravineCenter.y);
        // Bridge model's deck runs along its local Z after import.
        bridge.transform.rotation = Quaternion.LookRotation(new Vector3(ravineDir.x, 0, ravineDir.y), Vector3.up);
        foreach (MeshFilter mf in bridge.GetComponentsInChildren<MeshFilter>())
            mf.gameObject.AddComponent<MeshCollider>();
        // Make the bridge long axis match the ravine whichever axis the FBX used.
        Bounds bb = BuildHelpers.RendererBounds(bridge);
        Vector3 dir3 = new Vector3(ravineDir.x, 0, ravineDir.y);
        float lenAlong = Mathf.Abs(Vector3.Dot(bb.size, new Vector3(Mathf.Abs(dir3.x), 0, Mathf.Abs(dir3.z))));
        if (lenAlong < 10f) bridge.transform.rotation *= Quaternion.Euler(0, 90, 0);
        bb = BuildHelpers.RendererBounds(bridge);
        bridge.transform.position += Vector3.up * (0.1f - bb.min.y);

        // Water is not walkable: the agent must use the bridge.
        GameObject noWalk = new GameObject("WaterNotWalkable");
        noWalk.transform.position = new Vector3(ravineCenter.x, -6f, ravineCenter.y);
        noWalk.transform.rotation = waterGo.transform.rotation;
        NavMeshModifierVolume vol = noWalk.AddComponent<NavMeshModifierVolume>();
        vol.size = new Vector3(PathHalfWidth * 2f + 26f, 8f, RavineHalf * 2f + 2f);
        vol.area = NavMesh.GetAreaFromName("Not Walkable");

        // ---- Factory + furnace at the goal ----
        Vector3 toEntrance = (entrance - goal); toEntrance.y = 0; toEntrance.Normalize();
        GameObject factory = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/Factory.fbx"));
        factory.name = "Factory";
        Vector3 fpos = goal - toEntrance * 6f;
        factory.transform.position = new Vector3(fpos.x, H(fpos) - 0.3f, fpos.z);
        factory.transform.rotation = Quaternion.LookRotation(toEntrance, Vector3.up);
        foreach (MeshFilter mf in factory.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>();
        Vector3 stackTop = HighestPoint(factory);

        Material gateMat = BuildHelpers.Lit("FactoryGate", new Color(0.3f, 0.3f, 0.33f), smoothness: 0.5f, metallic: 0.6f);
        Bounds fbnd = BuildHelpers.RendererBounds(factory);
        GameObject gateRig = new GameObject("FactoryGateRig");
        gateRig.transform.position = factory.transform.position;
        gateRig.transform.rotation = factory.transform.rotation;
        Animator gateAnimator = gateRig.AddComponent<Animator>();
        GameObject gate = BuildHelpers.Prim(PrimitiveType.Cube, "Gate", gateRig.transform, Vector3.zero, Vector3.one, gateMat);
        gate.transform.localPosition = new Vector3(0f, 1.8f, 4.35f);
        gate.transform.localRotation = Quaternion.identity;
        gate.transform.localScale = new Vector3(3.4f, 3.6f, 0.3f);

        Vector3 furnPos = goal + toEntrance * 4f + Vector3.Cross(Vector3.up, toEntrance) * 5f;
        GameObject furnace = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/Furnace.fbx"));
        furnace.name = "Furnace";
        furnace.transform.position = new Vector3(furnPos.x, H(furnPos), furnPos.z);
        furnace.transform.rotation = Quaternion.LookRotation(toEntrance, Vector3.up);
        foreach (MeshFilter mf in furnace.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>();
        BoxCollider furnClick = furnace.AddComponent<BoxCollider>();
        furnClick.isTrigger = true;
        furnClick.center = new Vector3(0, 1.8f, 0);
        furnClick.size = new Vector3(3f, 4f, 3f);
        FurnaceObjective fo = furnace.AddComponent<FurnaceObjective>();
        fo.interactRange = 3.6f;
        Material fireMat = BuildHelpers.Particle("FireParticle", BuildHelpers.Tex("SoftParticle"), true);
        Vector3 furnDoor = furnace.transform.position + furnace.transform.forward * 1.3f + Vector3.up * 0.7f;
        fo.fireInside = BuildHelpers.Fire("FurnaceFire", furnace.transform, furnDoor, 0.7f, fireMat);
        fo.glow = BuildHelpers.PointLight("FurnaceGlow", furnace.transform, furnDoor + furnace.transform.forward * 0.5f, new Color(1f, 0.5f, 0.15f), 4f, 9f);

        // Smokestack smoke (different effect from the fireplace fire)
        Material smokeMat = BuildHelpers.Particle("SmokeParticle", BuildHelpers.Tex("SmokePuff"), false);
        ParticleSystem smoke = BuildHelpers.Smoke("SmokestackSmoke", factory.transform, stackTop + Vector3.up * 0.3f, smokeMat);
        AudioSource smokeAudio = smoke.gameObject.AddComponent<AudioSource>();
        smokeAudio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Audio/machine_start.wav");
        smokeAudio.playOnAwake = false;
        smokeAudio.spatialBlend = 0.3f;

        // ---- Trees and rocks ----
        Transform scenery = new GameObject("Scenery").transform;
        GameObject[] treePrefabs =
        {
            AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/PineTree1.fbx"),
            AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/PineTree2.fbx"),
            AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/RoundTree.fbx"),
        };
        GameObject rockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/Rock.fbx");
        System.Random rr = new System.Random(7);
        int placed = 0;
        for (int i = 0; i < 4000 && placed < 260; i++)
        {
            float x = (float)rr.NextDouble() * (TerrainSize - 16f) + 8f;
            float z = (float)rr.NextDouble() * (TerrainSize - 16f) + 8f;
            Vector2 p2 = new Vector2(x, z);
            float d = float.MaxValue;
            foreach (var sg in segs) d = Mathf.Min(d, DistToSegment(p2, sg.a, sg.b));
            if (Vector2.Distance(p2, new Vector2(goal.x, goal.z)) < 20f) continue;
            if (Vector2.Distance(p2, ravineCenter) < 16f) continue;
            Vector3 p = new Vector3(x, 0, z);
            float steep = td.GetSteepness(x / TerrainSize, z / TerrainSize);
            bool edgeOfPath = d > PathHalfWidth + 0.5f && d < PathHalfWidth + 4f;
            bool onMountain = d > PathHalfWidth + 6f && steep < 35f;
            if (!edgeOfPath && !onMountain) continue;
            GameObject prefab = treePrefabs[rr.Next(treePrefabs.Length)];
            GameObject t = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            t.transform.SetParent(scenery);
            t.transform.position = new Vector3(x, H(p) - 0.2f, z);
            t.transform.rotation = Quaternion.Euler(0, (float)rr.NextDouble() * 360f, 0);
            t.transform.localScale = Vector3.one * (0.9f + (float)rr.NextDouble() * 0.6f);
            CapsuleCollider cap = t.AddComponent<CapsuleCollider>();
            cap.radius = 0.5f;
            cap.height = 6f;
            cap.center = new Vector3(0, 3f, 0);
            placed++;
        }
        for (int i = 0; i < 40; i++)
        {
            float x = (float)rr.NextDouble() * (TerrainSize - 20f) + 10f;
            float z = (float)rr.NextDouble() * (TerrainSize - 20f) + 10f;
            Vector2 p2 = new Vector2(x, z);
            float d = float.MaxValue;
            foreach (var sg in segs) d = Mathf.Min(d, DistToSegment(p2, sg.a, sg.b));
            if (d < PathHalfWidth + 1f || Vector2.Distance(p2, ravineCenter) < 14f) continue;
            GameObject r = (GameObject)PrefabUtility.InstantiatePrefab(rockPrefab);
            r.transform.SetParent(scenery);
            Vector3 p = new Vector3(x, 0, z);
            r.transform.position = new Vector3(x, H(p) - 0.3f, z);
            r.transform.localScale = Vector3.one * (1f + (float)rr.NextDouble() * 1.5f);
            r.transform.rotation = Quaternion.Euler(0, (float)rr.NextDouble() * 360f, 0);
            r.AddComponent<MeshCollider>();
        }

        // ---- NavMesh ----
        Bake("NavMesh", 0.3f);

        // ---- Systems ----
        HUD(false);
        GameObject mgrGo = new GameObject("OutdoorManager");
        OutdoorManager om = mgrGo.AddComponent<OutdoorManager>();
        om.smokestackSmoke = smoke;
        om.smokeAudio = smokeAudio;

        // Ambient wind
        AudioSource wind = mgrGo.AddComponent<AudioSource>();
        wind.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Audio/wind_loop.wav");
        wind.loop = true;
        wind.playOnAwake = true;
        wind.volume = 0.25f;

        // ---- Remy (player, click to move) ----
        Vector3 startPos = entrance + new Vector3(0, 0, -4f);
        GameObject respawn = BuildHelpers.Empty("RemyRespawn", null, new Vector3(startPos.x, H(startPos), startPos.z));
        GameObject remy = Character("Remy.fbx", "Remy", respawn.transform.position, RemyScale);
        remy.tag = "Player";
        remy.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        NavMeshAgent remyAgent = AddAgent(remy, 4.5f, 0.4f, 1.8f);
        ClickToMove ctm = remy.AddComponent<ClickToMove>();
        Material markerMat = BuildHelpers.Lit("ClickMarker", new Color(0.2f, 1f, 0.4f), emission: new Color(0.2f, 1f, 0.4f));
        GameObject marker = BuildHelpers.Prim(PrimitiveType.Cylinder, "ClickMarker", null, Vector3.zero, new Vector3(0.8f, 0.03f, 0.8f), markerMat, false);
        ctm.clickMarker = marker.transform;
        ctm.clickMask = ~(1 << MinimapLayer);

        // ---- The Boss (maze enemy) ----
        Vector2Int bossCell = maze.solution[Mathf.Min(maze.solution.Count - 3, mid + 3)];
        Vector3 bossPos = CellPos(bossCell.x, bossCell.y);
        GameObject boss = Character("The Boss.fbx", "The Boss", new Vector3(bossPos.x, H(bossPos), bossPos.z), 1.05f);
        foreach (Transform t in boss.GetComponentsInChildren<Transform>(true))
            if (t.name.Contains("Cigar")) t.gameObject.SetActive(false);   // keep it school-friendly
        boss.GetComponent<Animator>().runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/BossLocomotion.controller");
        AddAgent(boss, 2f, 0.4f, 1.9f);
        BossEnemy be = boss.AddComponent<BossEnemy>();
        be.player = remy.transform;
        be.playerRespawn = respawn.transform;
        Transform bossPatrol = new GameObject("BossPatrol").transform;
        List<Transform> bp = new List<Transform>();
        for (int i = mid + 1; i < maze.solution.Count - 1; i += 2)
        {
            Vector3 c = CellPos(maze.solution[i].x, maze.solution[i].y);
            bp.Add(BuildHelpers.Empty("BP" + i, bossPatrol, new Vector3(c.x, H(c), c.z)).transform);
        }
        foreach (Vector2Int de in maze.deadEnds.Take(2))
        {
            Vector3 c = CellPos(de.x, de.y);
            bp.Add(BuildHelpers.Empty("BPd" + de, bossPatrol, new Vector3(c.x, H(c), c.z)).transform);
        }
        be.patrolPoints = bp.ToArray();

        // ---- Firewood in dead ends (furthest from the solution path first) ----
        GameObject woodPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/Firewood.fbx");
        List<Vector2Int> ends = maze.deadEnds
            .OrderByDescending(c => maze.solution.Min(sc => Mathf.Abs(sc.x - c.x) + Mathf.Abs(sc.y - c.y)))
            .ThenBy(c => c.x + c.y).ToList();
        List<FirewoodPickup> woods = new List<FirewoodPickup>();
        Material iconYellow = BuildHelpers.Unlit("MapIconYellow", new Color(1f, 0.9f, 0.1f));
        for (int i = 0; i < 3 && i < ends.Count; i++)
        {
            Vector3 c = CellPos(ends[i].x, ends[i].y);
            GameObject w = (GameObject)PrefabUtility.InstantiatePrefab(woodPrefab);
            w.name = "Firewood" + (i + 1);
            w.transform.position = new Vector3(c.x, H(c) + 0.1f, c.z);
            w.transform.localScale = Vector3.one * 1.5f;
            BoxCollider bc = w.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(2f, 1.5f, 2f);
            bc.center = new Vector3(0, 0.5f, 0);
            FirewoodPickup fp = w.AddComponent<FirewoodPickup>();
            fp.interactRange = 2.5f;
            BuildHelpers.PointLight("Glow", w.transform, w.transform.position + Vector3.up * 1.2f, new Color(1f, 0.8f, 0.4f), 2f, 5f);
            woods.Add(fp);
            MapMarker(w.transform, iconYellow, 5f);
        }
        om.firewood = woods.ToArray();

        // ---- Balcony chair (secret item from the lodge) ----
        // Inactive template: copied where Remy drops it, and for the ending.
        // Seat height matches Remy's sitting pose; the seat is a little roomier than that.
        GameObject chair = ChairModel("ChairTemplate", 1f);
        chair.transform.localScale = new Vector3(1.05f, 0.88f, 1.05f);   // roomy seat about 0.59 m high, Remy's sitting height
        Bounds cb = BuildHelpers.RendererBounds(chair);
        BoxCollider chairCol = chair.AddComponent<BoxCollider>();
        chairCol.isTrigger = true;
        chairCol.center = chair.transform.InverseTransformPoint(cb.center);
        Vector3 cs = chair.transform.localScale;
        chairCol.size = new Vector3(cb.size.x / cs.x, cb.size.y / cs.y, cb.size.z / cs.z);
        chair.AddComponent<ChairPickup>().interactRange = 2.5f;
        chair.SetActive(false);
        om.chairTemplate = chair;

        // ---- Cameras: Cinemachine follow + minimap PIP ----
        GameObject mainCam = new GameObject("Main Camera");
        mainCam.tag = "MainCamera";
        Camera cam = mainCam.AddComponent<Camera>();
        cam.farClipPlane = 600f;
        cam.cullingMask = ~(1 << MinimapLayer);
        mainCam.AddComponent<AudioListener>();
        CinemachineBrain brain = mainCam.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 2f);
        ctm.cam = cam;

        GameObject followTarget = BuildHelpers.Empty("CameraTarget", remy.transform, remy.transform.position + Vector3.up * 1.4f);
        GameObject vcamGo = new GameObject("CM FollowCam");
        CinemachineCamera vcam = vcamGo.AddComponent<CinemachineCamera>();
        vcam.Target.TrackingTarget = followTarget.transform;
        vcam.Priority.Value = 10;
        vcam.Lens.FieldOfView = 55f;
        CinemachineFollow follow = vcamGo.AddComponent<CinemachineFollow>();
        follow.FollowOffset = new Vector3(0, 7, -9);
        follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
        follow.TrackerSettings.PositionDamping = new Vector3(0.6f, 0.6f, 0.6f);
        vcamGo.AddComponent<CinemachineRotationComposer>();
        CameraOrbitControl orbit = vcamGo.AddComponent<CameraOrbitControl>();
        orbit.follow = follow;
        vcamGo.transform.position = followTarget.transform.position + follow.FollowOffset;

        // Minimap
        RenderTexture rt = new RenderTexture(512, 512, 16) { name = "MinimapRT" };
        BuildHelpers.SaveAsset(rt, "Assets/Material/MinimapRT.renderTexture");
        GameObject mmGo = new GameObject("Minimap Camera");
        Camera mm = mmGo.AddComponent<Camera>();
        mm.orthographic = true;
        mm.orthographicSize = 45f;
        mm.targetTexture = rt;
        mm.clearFlags = CameraClearFlags.SolidColor;
        mm.backgroundColor = new Color(0.1f, 0.12f, 0.1f);
        mm.farClipPlane = 300f;
        MinimapCamera mmc = mmGo.AddComponent<MinimapCamera>();
        mmc.target = remy.transform;
        mmc.height = 120f;
        MapMarker(remy.transform, BuildHelpers.Unlit("MapIconBlue", new Color(0.2f, 0.6f, 1f)), 5f);
        MapMarker(boss.transform, BuildHelpers.Unlit("MapIconRed", new Color(1f, 0.15f, 0.1f)), 5f);
        MapMarker(factory.transform, BuildHelpers.Unlit("MapIconOrange", new Color(1f, 0.55f, 0.1f)), 14f);

        Canvas pip = UIFactory.CreateCanvas("MinimapCanvas", 5);
        Image frame = UIFactory.Panel("Frame", pip.transform, new Color(0.15f, 0.1f, 0.05f, 0.95f), new Vector2(1f, 1f), new Vector2(-200, -200), new Vector2(360, 360));
        RectTransform raw = UIFactory.Rect("Map", frame.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12, -12));
        RawImage ri = raw.gameObject.AddComponent<RawImage>();
        ri.texture = rt;
        ri.raycastTarget = false;
        Text mapLabel = UIFactory.Label("Label", frame.transform, "MAP", 22, TextAnchor.LowerCenter, Color.white);
        mapLabel.rectTransform.offsetMin = new Vector2(0, -32);
        mapLabel.rectTransform.offsetMax = new Vector2(0, -360);
        Object.DestroyImmediate(GameObject.Find("EventSystem"));   // created at runtime by the HUD

        // ---- Timeline ending ----
        BuildEnding(om, ctm, be, remy, furnace, factory, gateRig, stackTop);

        SaveScene(s, "Outdoor");
        Debug.Log($"[SceneBuilder] Outdoor: maze solution {maze.solution.Count} cells, dead ends {maze.deadEnds.Count}, trees {placed}, ravine at {ravineCenter}");
    }

    static void MapMarker(Transform follow, Material mat, float size)
    {
        GameObject g = BuildHelpers.Prim(PrimitiveType.Sphere, "MapIcon_" + follow.name, null, follow.position + Vector3.up * 60f, new Vector3(size, 0.5f, size), mat, false);
        g.layer = MinimapLayer;
        g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        MapIcon mi = g.AddComponent<MapIcon>();
        mi.follow = follow;
        mi.height = 60f;
    }

    static Vector3 HighestPoint(GameObject g)
    {
        Vector3 best = g.transform.position;
        float bestY = float.MinValue;
        List<Vector3> top = new List<Vector3>();
        foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
            foreach (Vector3 v in mf.sharedMesh.vertices)
            {
                Vector3 w = mf.transform.TransformPoint(v);
                if (w.y > bestY + 0.01f) { bestY = w.y; top.Clear(); }
                if (Mathf.Abs(w.y - bestY) < 0.6f) top.Add(w);
            }
        if (top.Count == 0) return best;
        Vector3 sum = Vector3.zero;
        foreach (Vector3 v in top) sum += v;
        return sum / top.Count;
    }

    static void BuildEnding(OutdoorManager om, ClickToMove ctm, BossEnemy boss, GameObject remy, GameObject furnace, GameObject factory, GameObject gateRig, Vector3 stackTop)
    {
        GameObject endingGo = new GameObject("Ending");
        PlayableDirector director = endingGo.AddComponent<PlayableDirector>();
        director.playOnAwake = false;
        director.extrapolationMode = DirectorWrapMode.None;
        EndingController ec = endingGo.AddComponent<EndingController>();
        ec.director = director;
        ec.playerMovement = ctm;
        ec.boss = boss;
        ec.outdoor = om;
        om.ending = ec;

        // Shot 1: close-up on Remy beside the roaring furnace.
        Vector3 fwd = factory.transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        GameObject camA = new GameObject("CM EndingShot_Remy");
        CinemachineCamera a = camA.AddComponent<CinemachineCamera>();
        a.Priority.Value = 30;
        a.Lens.FieldOfView = 40f;
        Vector3 clearing = furnace.transform.position - side * 5f - fwd * 4f;   // goal cell centre
        camA.transform.position = clearing + fwd * 9f - side * 2f + Vector3.up * 3f;
        a.Target.TrackingTarget = remy.transform;
        a.Target.CustomLookAtTarget = true;   // aim at his chest, not his feet
        GameObject remyLook = new GameObject("RemyLookAt");
        remyLook.transform.SetParent(remy.transform, false);
        remyLook.transform.localPosition = Vector3.up * 1.1f;
        a.Target.LookAtTarget = remyLook.transform;
        camA.AddComponent<CinemachineRotationComposer>();
        camA.SetActive(false);

        // Shot 2: crane shot rising from the ground to reveal the smoke.
        GameObject craneRig = new GameObject("CraneRig");
        craneRig.transform.position = clearing + fwd * 12f;
        craneRig.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
        Animator craneAnimator = craneRig.AddComponent<Animator>();
        GameObject dolly = new GameObject("Dolly");
        dolly.transform.SetParent(craneRig.transform, false);
        dolly.transform.localPosition = new Vector3(-4f, 2f, 0f);
        CinemachineCamera b = dolly.AddComponent<CinemachineCamera>();
        b.Priority.Value = 40;
        b.Lens.FieldOfView = 50f;
        GameObject smokeLook = BuildHelpers.Empty("SmokeLookAt", null, stackTop + Vector3.up * 6f);
        b.Target.LookAtTarget = smokeLook.transform;
        dolly.AddComponent<CinemachineRotationComposer>().Damping = new Vector2(0.4f, 0.4f);
        dolly.SetActive(false);

        AnimationClip crane = new AnimationClip { name = "CraneUp" };
        crane.SetCurve("Dolly", typeof(Transform), "m_LocalPosition.x", AnimationCurve.EaseInOut(0f, -4f, 8f, 4f));
        crane.SetCurve("Dolly", typeof(Transform), "m_LocalPosition.y", AnimationCurve.EaseInOut(0f, 2f, 8f, 34f));
        crane.SetCurve("Dolly", typeof(Transform), "m_LocalPosition.z", AnimationCurve.EaseInOut(0f, 0f, 8f, -8f));
        BuildHelpers.SaveAsset(crane, "Assets/PlayerAnimations/CraneUp.anim");

        // Factory gate rising (animated action).
        AnimationClip gateUp = new AnimationClip { name = "FactoryGateOpen" };
        gateUp.SetCurve("Gate", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Constant(0f, 4f, 0f));
        gateUp.SetCurve("Gate", typeof(Transform), "m_LocalPosition.y", AnimationCurve.EaseInOut(0f, 1.8f, 4f, 5.6f));
        gateUp.SetCurve("Gate", typeof(Transform), "m_LocalPosition.z", AnimationCurve.Constant(0f, 4f, 4.35f));
        BuildHelpers.SaveAsset(gateUp, "Assets/PlayerAnimations/FactoryGateOpen.anim");

        TimelineAsset tl = ScriptableObject.CreateInstance<TimelineAsset>();
        BuildHelpers.SaveAsset(tl, "Assets/Scenes/EndingTimeline.playable");
        director.playableAsset = tl;

        ActivationTrack actA = tl.CreateTrack<ActivationTrack>(null, "Shot: Remy");
        TimelineClip ca = actA.CreateDefaultClip(); ca.start = 0; ca.duration = 5;
        director.SetGenericBinding(actA, camA);

        ActivationTrack actB = tl.CreateTrack<ActivationTrack>(null, "Shot: Crane to smoke");
        TimelineClip cb = actB.CreateDefaultClip(); cb.start = 4.5; cb.duration = 9.5;
        director.SetGenericBinding(actB, dolly);

        AnimationTrack craneTrack = tl.CreateTrack<AnimationTrack>(null, "Crane move");
        TimelineClip cc = craneTrack.CreateClip(crane); cc.start = 4.5; cc.duration = 8;
        director.SetGenericBinding(craneTrack, craneAnimator);

        AnimationTrack remyTrack = tl.CreateTrack<AnimationTrack>(null, "Remy's victory dance");
        remyTrack.trackOffset = TrackOffset.ApplySceneOffsets;
        AnimationClip dance = BuildHelpers.FirstClip(AnimDir + "/Step Hip Hop Dance.fbx");
        TimelineClip r1 = remyTrack.CreateClip(dance); r1.start = 0.5; r1.duration = 14 - r1.start;
        director.SetGenericBinding(remyTrack, remy.GetComponent<Animator>());
        ec.remyAnimator = remy.GetComponent<Animator>();
        ec.remyShot = camA;
        ec.smokeShot = dolly;

        AnimationTrack gateTrack = tl.CreateTrack<AnimationTrack>(null, "Factory gate opens");
        TimelineClip g1 = gateTrack.CreateClip(gateUp); g1.start = 1.5; g1.duration = 4;
        director.SetGenericBinding(gateTrack, gateRig.GetComponent<Animator>());

        AudioTrack audio = tl.CreateTrack<AudioTrack>(null, "Ending sting");
        TimelineClip au = audio.CreateClip(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Audio/solved.wav"));
        au.start = 0.2;
        AudioSource src = endingGo.AddComponent<AudioSource>();
        src.playOnAwake = false;
        director.SetGenericBinding(audio, src);

        EditorUtility.SetDirty(tl);
        AssetDatabase.SaveAssets();
    }
}
