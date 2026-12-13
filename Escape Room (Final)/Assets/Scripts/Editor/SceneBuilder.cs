using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Builds the whole game: model import settings, animator controller,
// and the MainMenu, EscapeRoom and Outdoor scenes.
// Menu: Escape Room > Build All Scenes  (or run in batch mode with
// -executeMethod SceneBuilder.BuildAll)
public static partial class SceneBuilder
{
    const string CharDir = "Assets/Models/Characters";
    const string AnimDir = "Assets/PlayerFBX_Keepsakes";
    const string ControllerPath = "Assets/Locomotion.controller";
    const string RoomPath = "Assets/Models/Room/Room.fbx";
    const string PropDir = "Assets/Models/Props";
    const string SceneDir = "Assets/Scenes";

    public const int MinimapLayer = 8;

    [MenuItem("Escape Room/Build All Scenes")]
    public static void BuildAll()
    {
        ConfigureLayers();
        ConfigureModels();
        BuildController();
        BuildMenuScene();
        BuildEscapeRoomScene();
        BuildOutdoorScene();

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(SceneDir + "/MainMenu.unity", true),
            new EditorBuildSettingsScene(SceneDir + "/EscapeRoom.unity", true),
            new EditorBuildSettingsScene(SceneDir + "/Outdoor.unity", true),
        };
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(SceneDir + "/MainMenu.unity");
        Debug.Log("[SceneBuilder] All scenes built.");
    }

    [MenuItem("Escape Room/Rebuild Escape Room Only")]
    public static void BuildRoomOnly() { ConfigureLayers(); BuildEscapeRoomScene(); }

    [MenuItem("Escape Room/Rebuild Outdoor Only")]
    public static void BuildOutdoorOnly() { ConfigureLayers(); BuildOutdoorScene(); }

    // ---------------- Project setup ----------------

    static void ConfigureLayers()
    {
        SerializedObject tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tm.FindProperty("layers");
        SerializedProperty l = layers.GetArrayElementAtIndex(MinimapLayer);
        if (l.stringValue != "Minimap")
        {
            l.stringValue = "Minimap";
            tm.ApplyModifiedProperties();
        }
    }

    static void ConfigureModels()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { CharDir, AnimDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(path);
            bool changed = false;
            if (mi.animationType != ModelImporterAnimationType.Human)
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            if (changed) mi.SaveAndReimport();
            if (path.StartsWith(CharDir))
            {
                // Mixamo embeds its textures; pull them out so the materials find them.
                string texDir = CharDir + "/Textures/" + System.IO.Path.GetFileNameWithoutExtension(path);
                if (!AssetDatabase.IsValidFolder(texDir))
                {
                    BuildHelpers.EnsureFolder(texDir);
                    mi.ExtractTextures(texDir);
                    AssetDatabase.Refresh();
                    mi.SaveAndReimport();
                }
            }

            if (path.StartsWith(AnimDir))
            {
                bool loop = !path.Contains("Stand To Sit") && !path.Contains("Sit To Stand") && !path.Contains("Throw");
                ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
                foreach (ModelImporterClipAnimation c in clips)
                {
                    c.loopTime = loop;
                    c.lockRootRotation = true;
                    c.lockRootHeightY = true;
                    c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionY = true;
                    c.keepOriginalPositionXZ = true;
                }
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
            }
        }

        ModelImporter room = (ModelImporter)AssetImporter.GetAtPath(RoomPath);
        if (!room.addCollider)
        {
            room.addCollider = true;
            room.SaveAndReimport();
        }
    }

    static void BuildController()
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.CreateBlendTreeInController("Locomotion", out BlendTree tree);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(BuildHelpers.FirstClip(AnimDir + "/Idle.fbx"), 0f);
        tree.AddChild(BuildHelpers.FirstClip(AnimDir + "/Walking.fbx"), 1.6f);
        tree.AddChild(BuildHelpers.FirstClip(AnimDir + "/Running.fbx"), 4.2f);

        // One-off actions, entered from scripts with Animator.CrossFadeInFixedTime(name).
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        foreach ((string state, string file) in new[]
        {
            ("Talking", "Talking"), ("Throw", "Throw"), ("Laying", "Laying Shaking Head"),
            ("Dance", "Step Hip Hop Dance"), ("StandToSit", "Stand To Sit"), ("SitIdle", "SitIdle"),
        })
        {
            AnimatorState st = sm.AddState(state);
            st.motion = BuildHelpers.FirstClip(AnimDir + "/" + file + ".fbx");
        }
        AssetDatabase.SaveAssets();

        // The Boss uses Eli's own walking animation (TheBossWalking.fbx).
        string bossPath = "Assets/BossLocomotion.controller";
        if (AssetDatabase.LoadAssetAtPath<Object>(bossPath) != null)
            AssetDatabase.DeleteAsset(bossPath);
        AnimatorController boss = AnimatorController.CreateAnimatorControllerAtPath(bossPath);
        boss.AddParameter("Speed", AnimatorControllerParameterType.Float);
        boss.CreateBlendTreeInController("Locomotion", out BlendTree bt);
        bt.blendType = BlendTreeType.Simple1D;
        bt.blendParameter = "Speed";
        bt.useAutomaticThresholds = false;
        bt.AddChild(BuildHelpers.FirstClip(AnimDir + "/TheBossIdle.fbx"), 0f);
        bt.AddChild(BuildHelpers.FirstClip(AnimDir + "/TheBossWalking.fbx"), 1.8f);
        bt.AddChild(BuildHelpers.FirstClip(AnimDir + "/Running.fbx"), 4.2f);
        AssetDatabase.SaveAssets();
    }

    // ---------------- Shared scene pieces ----------------

    static Scene NewScene(string name)
    {
        Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        s.name = name;
        return s;
    }

    static void SaveScene(Scene s, string name)
    {
        BuildHelpers.EnsureFolder(SceneDir);
        EditorSceneManager.SaveScene(s, SceneDir + "/" + name + ".unity");
    }

    static GameObject Character(string fbxName, string name, Vector3 pos, float scale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharDir + "/" + fbxName);
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        g.name = name;
        g.transform.position = pos;
        g.transform.localScale = Vector3.one * scale;
        Animator a = g.GetComponent<Animator>() ?? g.AddComponent<Animator>();
        a.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        a.applyRootMotion = false;
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        ApplyCharacterMaterials(g, System.IO.Path.GetFileNameWithoutExtension(fbxName));
        return g;
    }

    // Builds URP materials from the extracted Mixamo textures.
    static void ApplyCharacterMaterials(GameObject g, string model)
    {
        string dir = CharDir + "/Textures/" + model;
        string[] texPaths = AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
        Texture2D Find(string key)
        {
            string p = texPaths.FirstOrDefault(t => t.ToLower().Contains(key.ToLower()) && t.ToLower().Contains("diffuse"));
            return p != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(p) : null;
        }
        Dictionary<string, Material> cache = new Dictionary<string, Material>();
        foreach (SkinnedMeshRenderer r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string n = r.name.ToLower();
            // AJ's eyes, brows and mouth are separate meshes mapped onto his
            // facial atlas, not the body texture.
            string matName = r.sharedMaterial != null ? r.sharedMaterial.name.ToLower() : "";
            if (model == "AJ" && (matName.Contains("brows") || matName.Contains("eyes") || matName.Contains("mouth")))
            {
                if (!cache.TryGetValue("Face", out Material face))
                {
                    string fp = texPaths.FirstOrDefault(t => t.ToLower().Contains("facialanimmap"));
                    face = BuildHelpers.Lit("AJ_Face", Color.white, fp != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(fp) : null, smoothness: 0.35f);
                    face.SetFloat("_AlphaClip", 1f);
                    face.SetFloat("_Cutoff", 0.3f);
                    face.EnableKeyword("_ALPHATEST_ON");
                    face.SetFloat("_Cull", 0f);
                    cache["Face"] = face;
                }
                Material[] fm = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < fm.Length; i++) fm[i] = face;
                r.sharedMaterials = fm;
                continue;
            }
            string key = model == "Remy"
                ? (n.Contains("top") ? "Top" : n.Contains("bottom") ? "Bottom" : n.Contains("shoe") ? "Shoes" : (n.Contains("hair") || n.Contains("lash")) ? "Hair" : "Body")
                : "";
            if (!cache.TryGetValue(key, out Material m))
            {
                Texture2D tex = Find(key);
                m = BuildHelpers.Lit(model + "_" + (key == "" ? "Skin" : key), Color.white, tex, smoothness: 0.25f);
                if (key == "Hair")
                {
                    m.SetFloat("_AlphaClip", 1f);
                    m.SetFloat("_Cutoff", 0.4f);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.SetFloat("_Cull", 0f);
                }
                cache[key] = m;
            }
            Material[] mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = m;
            r.sharedMaterials = mats;
        }
    }

    // The balcony chair, exported from the room (Models/Props/Chair.fbx) with
    // the room's own furniture material. Its seat faces local -Z.
    static GameObject ChairModel(string name, float scale)
    {
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PropDir + "/Chair.fbx"));
        g.name = name;
        g.transform.localScale = Vector3.one * scale;
        Material furniture = AssetDatabase.LoadAllAssetsAtPath(RoomPath).OfType<Material>().FirstOrDefault(m => m.name.Contains("Furniture"));
        if (furniture == null) furniture = BuildHelpers.Lit("ChairWood", new Color(0.22f, 0.2f, 0.19f), smoothness: 0.3f);
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial = furniture;
        return g;
    }

    static NavMeshAgent AddAgent(GameObject g, float speed, float radius, float height)
    {
        NavMeshAgent ag = g.AddComponent<NavMeshAgent>();
        ag.speed = speed;
        ag.angularSpeed = 540f;
        ag.acceleration = 14f;
        ag.radius = radius / g.transform.localScale.x;
        ag.height = height / g.transform.localScale.x;
        ag.autoBraking = true;
        LocomotionAnimator la = g.AddComponent<LocomotionAnimator>();
        la.agent = ag;
        la.animator = g.GetComponent<Animator>();
        return ag;
    }

    static NavMeshSurface Bake(string name, float voxel = 0f)
    {
        GameObject g = new GameObject(name);
        NavMeshSurface surf = g.AddComponent<NavMeshSurface>();
        surf.collectObjects = CollectObjects.All;
        surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        if (voxel > 0f)
        {
            surf.overrideVoxelSize = true;
            surf.voxelSize = voxel;
        }
        surf.BuildNavMesh();
        string scene = SceneManager.GetActiveScene().name;
        BuildHelpers.SaveAsset(surf.navMeshData, SceneDir + "/" + scene + "_NavMesh.asset");
        return surf;
    }

    static GameObject HUD(bool firstPerson)
    {
        GameObject g = new GameObject("GameHUD");
        GameHUD h = g.AddComponent<GameHUD>();
        h.firstPerson = firstPerson;
        return g;
    }

    // ---------------- Main menu ----------------

    static void BuildMenuScene()
    {
        Scene s = NewScene("MainMenu");

        GameObject room = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RoomPath));
        room.name = "Room";
        RoomMap map = new RoomMap(room);
        AddCeiling(map);

        Material fireMat = BuildHelpers.Particle("FireParticle", BuildHelpers.Tex("SoftParticle"), true);
        Vector3 logs = map.Center("Firelogs");
        BuildHelpers.Fire("Fire", null, logs + Vector3.up * -0.2f, 1f, fireMat);
        Light fl = BuildHelpers.PointLight("FireLight", null, logs + Vector3.up * 0.8f + map.Dir(0, -1) * 1.2f, new Color(1f, 0.55f, 0.2f), 6f, 14f, true);
        fl.gameObject.AddComponent<FireFlicker>().baseIntensity = 6f;
        BuildHelpers.PointLight("Fill", null, map.B(2, 0, 4), new Color(0.6f, 0.5f, 0.45f), 1.2f, 25f);

        GameObject cam = new GameObject("Main Camera");
        cam.tag = "MainCamera";
        Camera c = cam.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.05f, 0.04f, 0.04f);
        cam.AddComponent<AudioListener>();
        cam.transform.position = map.B(6.5f, -6f, 4.8f);
        cam.transform.LookAt(map.B(-4.5f, 7.5f, 1.2f));

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.13f, 0.12f);

        new GameObject("MainMenu").AddComponent<MainMenu>();
        SaveScene(s, "MainMenu");
    }

    static void AddCeiling(RoomMap map)
    {
        Material m = BuildHelpers.Lit("Ceiling", new Color(0.18f, 0.12f, 0.08f), BuildHelpers.Tex("Bark"), tiling: new Vector2(8, 8));
        GameObject ceil = BuildHelpers.Prim(PrimitiveType.Cube, "Ceiling", null, map.B(0, 0, 7.3f), new Vector3(22f, 0.2f, 22f) * map.scale, m);
        ceil.transform.rotation = Quaternion.LookRotation(map.Dir(0, 1), Vector3.up);
    }
}

// Converts Blender coordinates of the room (metres, Z up) into Unity world
// positions, measured from the imported walls so it works whatever axis
// conversion the FBX importer applied.
public class RoomMap
{
    public readonly GameObject root;
    public readonly Vector3 ex, ey;     // Unity directions of Blender +X / +Y
    public readonly float scale;
    readonly Vector3 origin;
    readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();

    public RoomMap(GameObject room)
    {
        root = room;
        foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
            if (!parts.ContainsKey(t.name)) parts[t.name] = t;

        // Blender wall centres: Wall (0, 10.11), Wall.002 (0, -10.01),
        // Wall.001 (10.05, -0.0), Wall.003 (-10.01, 0.25)
        Vector3 n = Center("Wall"), s = Center("Wall.002"), e = Center("Wall.001"), w = Center("Wall.003");
        Vector3 dy = n - s; dy.y = 0;
        Vector3 dx = e - w; dx.y = 0;
        scale = dy.magnitude / 20.12f;
        ey = dy.normalized;
        ex = dx.normalized;
        float floorY = Bounds("Plank_Full").max.y;
        Vector3 cy = (n + s) * 0.5f;           // Blender y = 0.05
        Vector3 cx = (e + w) * 0.5f;           // Blender x = 0.02
        Vector3 mid = ex * Vector3.Dot(ex, cx) + ey * Vector3.Dot(ey, cy);
        origin = mid - (ex * 0.02f + ey * 0.05f) * scale;
        origin.y = floorY;
    }

    // Blender (x, y, z above floor) -> Unity world position.
    public Vector3 B(float x, float y, float z)
    {
        return origin + (ex * x + ey * y) * scale + Vector3.up * (z - 0.05f) * scale;
    }

    public Vector3 Dir(float x, float y)
    {
        return (ex * x + ey * y).normalized;
    }

    public Transform Part(string name) => parts.TryGetValue(name, out Transform t) ? t : null;

    public Bounds Bounds(string name)
    {
        Transform t = Part(name);
        Renderer r = t.GetComponent<Renderer>();
        return r.bounds;
    }

    public Vector3 Center(string name) => Bounds(name).center;
    public Vector3 Top(string name) { Bounds b = Bounds(name); return new Vector3(b.center.x, b.max.y, b.center.z); }
}
