using UnityEngine.AI;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Level 1: the escape room built inside the Blender lodge.
public static partial class SceneBuilder
{
    static RoomMap M;

    // Box aligned with the room, centre and size in Blender coordinates.
    static GameObject BoxB(string name, Transform parent, float x, float y, float z, float sx, float sy, float sz, Material mat, bool collider = true)
    {
        GameObject g = BuildHelpers.Prim(PrimitiveType.Cube, name, parent, M.B(x, y, z), Vector3.one, mat, collider);
        g.transform.rotation = Quaternion.LookRotation(M.ey, Vector3.up);
        g.transform.localScale = new Vector3(sx, sz, sy) * M.scale;
        return g;
    }

    static BoxCollider TriggerB(string name, Transform parent, float x, float y, float z, float sx, float sy, float sz)
    {
        GameObject g = BuildHelpers.Empty(name, parent, M.B(x, y, z));
        g.transform.rotation = Quaternion.LookRotation(M.ey, Vector3.up);
        BoxCollider bc = g.AddComponent<BoxCollider>();
        bc.size = new Vector3(sx, sz, sy) * M.scale;
        bc.isTrigger = true;
        return bc;
    }

    static void BuildEscapeRoomScene()
    {
        Scene s = NewScene("EscapeRoom");

        // ---- Room ----
        GameObject room = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RoomPath));
        room.name = "Room";
        PrefabUtility.UnpackPrefabInstance(room, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        M = new RoomMap(room);
        AddCeiling(M);
        Debug.Log($"[SceneBuilder] Room scale {M.scale:F3} ex {M.ex} ey {M.ey} stairs {M.Center("Stairs")} door {M.Center("Door")}");

        // ---- Materials ----
        Material brass = BuildHelpers.Lit("Brass", new Color(0.8f, 0.6f, 0.25f), BuildHelpers.Tex("Brass"), smoothness: 0.7f, metallic: 0.8f);
        Material darkWood = BuildHelpers.Lit("DarkWood", new Color(0.35f, 0.22f, 0.12f), BuildHelpers.Tex("Bark"));
        Material paper = BuildHelpers.Lit("Paper", new Color(0.95f, 0.9f, 0.75f));
        Material metal = BuildHelpers.Lit("FuseMetal", new Color(0.35f, 0.38f, 0.4f), smoothness: 0.6f, metallic: 0.7f);
        Material orangeShade = BuildHelpers.Lit("LampShadeOrange", new Color(1f, 0.45f, 0.05f), emission: new Color(0.25f, 0.08f, 0f));
        Material whitePlate = BuildHelpers.Lit("PlateWhite", new Color(0.97f, 0.97f, 0.95f), smoothness: 0.8f);
        Material blueDoor = BuildHelpers.Lit("DoorBlue", new Color(0.08f, 0.2f, 0.75f), smoothness: 0.4f);
        Material bulbGlow = BuildHelpers.Lit("BulbGlow", new Color(1f, 0.95f, 0.7f), emission: new Color(4f, 3.6f, 2.2f));
        Material indicatorOff = BuildHelpers.Lit("IndicatorLight", new Color(0.25f, 0.05f, 0.05f), emission: Color.black);
        Material fontMat = BuildHelpers.FontMaterial("Font3D");
        Material fireMat = BuildHelpers.Particle("FireParticle", BuildHelpers.Tex("SoftParticle"), true);

        // Make the colour clues for the stove puzzle unmistakable.
        foreach (Renderer r in room.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i] != null ? mats[i].name : "";
                if (n.StartsWith("LampShade")) { mats[i] = orangeShade; changed = true; }
                else if (n.StartsWith("Door")) { mats[i] = blueDoor; changed = true; }
                else if (r.name.StartsWith("Plate")) { mats[i] = whitePlate; changed = true; }
            }
            if (r.name.StartsWith("Plate") && mats.Length == 0) { mats = new[] { whitePlate }; changed = true; }
            if (changed) r.sharedMaterials = mats;
        }

        // ---- Lighting ----
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.24f, 0.2f, 0.18f);
        Transform lights = new GameObject("Lights").transform;
        BuildHelpers.PointLight("Fill_Center", lights, M.B(0, 0, 5.6f), new Color(1f, 0.85f, 0.65f), 2.2f, 18f);
        BuildHelpers.PointLight("Fill_Kitchen", lights, M.B(5.5f, -5.5f, 5.6f), new Color(1f, 0.9f, 0.75f), 2.2f, 14f);
        BuildHelpers.PointLight("Fill_Balcony", lights, M.B(7.2f, 5.5f, 6.0f), new Color(1f, 0.85f, 0.65f), 1.8f, 10f);
        BuildHelpers.PointLight("Fill_West", lights, M.B(-6f, -5f, 5.6f), new Color(0.8f, 0.8f, 1f), 1.4f, 14f);
        BuildHelpers.PointLight("Fill_UnderBalcony", lights, M.B(6.5f, 4.5f, 3.2f), new Color(1f, 0.8f, 0.6f), 1.2f, 7f);

        // ---- Fireplace (Particle System + light + sound) ----
        Transform fireplace = new GameObject("Fireplace").transform;
        Vector3 logs = M.Center("Firelogs");
        ParticleSystem fire = BuildHelpers.Fire("FireplaceFire", fireplace, M.B(-5.33f, 8.84f, 0.55f), 1f * M.scale, fireMat);
        Light fl = BuildHelpers.PointLight("FireLight", fireplace, M.B(-5.33f, 7.6f, 1.3f), new Color(1f, 0.5f, 0.15f), 5f, 12f, true);
        FireFlicker ff = fl.gameObject.AddComponent<FireFlicker>();
        ff.baseIntensity = 5f;
        ff.flicker = 1.8f;
        AudioSource fa = fire.gameObject.AddComponent<AudioSource>();
        fa.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Audio/fire_loop.wav");
        fa.loop = true;
        fa.playOnAwake = true;
        fa.spatialBlend = 1f;
        fa.minDistance = 2f;
        fa.maxDistance = 16f;
        fa.volume = 0.8f;

        // ---- Solid puzzle props (baked into the NavMesh) ----
        Transform puzzles = new GameObject("Puzzles").transform;

        // Balcony chest with keypad (Puzzle 2 lock)
        GameObject chest = BuildHelpers.Empty("BalconyChest", puzzles, M.B(9.05f, 6.3f, 3.81f));
        BoxB("ChestBody", chest.transform, 9.05f, 6.3f, 3.81f + 0.3f, 0.9f, 1.4f, 0.6f, darkWood);
        GameObject lidPivot = BuildHelpers.Empty("LidHinge", chest.transform, M.B(9.5f, 6.3f, 4.41f));
        lidPivot.transform.rotation = Quaternion.LookRotation(M.ey, Vector3.up);
        BoxB("Lid", lidPivot.transform, 9.05f, 6.3f, 4.46f, 0.95f, 1.45f, 0.1f, brass, false);
        BoxB("Keypad", chest.transform, 8.58f, 6.3f, 4.15f, 0.04f, 0.35f, 0.3f, metal, false);
        BuildHelpers.Text3D("KeypadLabel", chest.transform, "4-DIGIT\nLOCK", M.B(8.55f, 6.3f, 4.15f), Quaternion.LookRotation(M.ex, Vector3.up), 0.025f * M.scale, Color.green, fontMat);

        // Fuse box beside the exit door (Puzzle 4)
        GameObject fuse = BuildHelpers.Empty("FuseBox", puzzles, M.B(8.3f, 6.92f, 1.9f));
        BoxB("FuseBody", fuse.transform, 8.3f, 6.92f, 1.9f, 0.8f, 0.25f, 1.0f, metal);
        GameObject fuseHinge = BuildHelpers.Empty("FuseDoorHinge", fuse.transform, M.B(7.9f, 6.78f, 1.9f));
        fuseHinge.transform.rotation = Quaternion.LookRotation(M.ey, Vector3.up);
        BoxB("FuseDoor", fuseHinge.transform, 8.3f, 6.78f, 1.9f, 0.8f, 0.04f, 1.0f, darkWood, false);
        BuildHelpers.Text3D("FuseLabel", fuse.transform, "FUSES\n(locked)", M.B(8.3f, 6.74f, 2.1f), Quaternion.LookRotation(M.ey, Vector3.up), 0.03f * M.scale, Color.yellow, fontMat);

        // Stove burners (Puzzle 3): plain metal burners on top, each turned on by
        // a coloured knob on the stove's front strip (the gas valve knob sits in the middle).
        (string name, Color col, float x, float y, float knobY)[] burnerDefs =
        {
            // x, y = centre of one of the stove model's own corner burners (top at z 2.243)
            ("Blue", new Color(0.1f, 0.3f, 1f), 8.482f, -7.502f, -7.15f),
            ("White", new Color(0.95f, 0.95f, 0.95f), 8.482f, -5.879f, -6.25f),
            ("Red", new Color(0.9f, 0.05f, 0.05f), 9.109f, -7.502f, -7.55f),
            ("Orange", new Color(1f, 0.5f, 0f), 9.109f, -5.879f, -5.85f),
        };
        StoveBurner[] burners = new StoveBurner[4];
        for (int i = 0; i < 4; i++)
        {
            var d = burnerDefs[i];
            GameObject b = BuildHelpers.Empty("Burner_" + d.name, puzzles, M.B(d.x, d.y, 2.25f));
            ParticleSystem f = BuildHelpers.Fire("Flame", b.transform, M.B(d.x, d.y, 2.25f), 0.22f * M.scale, fireMat);

            Material km = BuildHelpers.Lit("Knob_" + d.name, d.col, emission: d.col * 0.25f);
            GameObject k = BuildHelpers.Prim(PrimitiveType.Cylinder, "Knob_" + d.name, puzzles, M.B(8.095f, d.knobY, 2.12f), new Vector3(0.14f, 0.025f, 0.14f) * M.scale, km);
            k.transform.rotation = Quaternion.LookRotation(Vector3.up, M.ex);
            BuildHelpers.Prim(PrimitiveType.Cube, "Pointer_" + d.name, puzzles, M.B(8.065f, d.knobY, 2.15f), new Vector3(0.02f, 0.06f, 0.02f) * M.scale, metal, false);
            StoveBurner sb = k.AddComponent<StoveBurner>();
            sb.colorName = d.name;
            sb.flame = f.gameObject;
            burners[i] = sb;
        }
        GameObject knob = BuildHelpers.Prim(PrimitiveType.Cylinder, "AttachedKnob", puzzles, M.B(8.095f, -6.7f, 2.12f), new Vector3(0.15f, 0.025f, 0.15f) * M.scale, metal, false);
        knob.transform.rotation = Quaternion.LookRotation(Vector3.up, M.ex);

        // ---- NavMesh (room, stairs, balcony, props) ----
        Bake("NavMesh");

        // ---- Game systems ----
        GameObject hud = HUD(true);
        GameObject managerGo = new GameObject("EscapeRoomManager");
        EscapeRoomManager mgr = managerGo.AddComponent<EscapeRoomManager>();

        // ---- Player (first person) ----
        GameObject start = BuildHelpers.Empty("PlayerStart", null, M.B(-4.5f, -6.5f, 0.1f));
        start.transform.rotation = Quaternion.LookRotation(M.Dir(0.3f, 1f), Vector3.up);
        GameObject player = new GameObject("Player");
        player.tag = "Player";
        player.transform.SetPositionAndRotation(start.transform.position, start.transform.rotation);
        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 2.3f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0, 1.15f, 0);
        cc.stepOffset = 0.5f;
        cc.slopeLimit = 55f;
        GameObject pivot = BuildHelpers.Empty("CameraPivot", player.transform, player.transform.position + Vector3.up * 2.1f);
        pivot.transform.localRotation = Quaternion.identity;
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(pivot.transform, false);
        Camera cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 70f;
        camGo.AddComponent<AudioListener>();
        FirstPersonController fpc = player.AddComponent<FirstPersonController>();
        fpc.cameraPivot = pivot.transform;
        PlayerInteractor pi = player.AddComponent<PlayerInteractor>();
        pi.cam = cam;
        mgr.player = fpc;
        mgr.playerStart = start.transform;

        // ---- Exit door ----
        Transform door = M.Part("Door");
        Bounds db = M.Bounds("Door");
        GameObject hinge = BuildHelpers.Empty("DoorHinge", door.parent, M.B(5.02f, 7.11f, 0.05f));
        door.SetParent(hinge.transform, true);
        ExitDoor exit = door.gameObject.AddComponent<ExitDoor>();
        exit.hinge = hinge.transform;
        Vector3 rotated = Quaternion.Euler(0, 90, 0) * M.ex;
        exit.openAngle = Vector3.Dot(rotated, M.ey) > 0 ? 100f : -100f;
        mgr.exitDoor = exit;

        BoxCollider exitTrig = TriggerB("ExitTrigger", null, 5.8f, 8.5f, 1.2f, 1.6f, 1.2f, 2.4f);
        exitTrig.gameObject.AddComponent<ExitTrigger>();
        Rigidbody rb = exitTrig.gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        BuildHelpers.Text3D("ExitSign", null, "EXIT", M.B(5.8f, 7.0f, 3.3f), Quaternion.LookRotation(M.ey, Vector3.up), 0.04f * M.scale, new Color(1f, 0.2f, 0.1f), fontMat);

        // Progress lights beside the door: items on the left, puzzles on the right.
        BuildHelpers.Text3D("ItemsLabel", null, "ITEMS", M.B(4.55f, 7.0f, 2.95f), Quaternion.LookRotation(M.ey, Vector3.up), 0.02f * M.scale, Color.white, fontMat);
        BuildHelpers.Text3D("PuzzlesLabel", null, "PUZZLES", M.B(7.05f, 7.0f, 2.95f), Quaternion.LookRotation(M.ey, Vector3.up), 0.02f * M.scale, Color.white, fontMat);
        for (int i = 0; i < 4; i++)
        {
            float z = 2.6f - i * 0.4f;
            mgr.itemLights[i] = BuildHelpers.Prim(PrimitiveType.Sphere, "ItemLight" + i, null, M.B(4.55f, 7.0f, z), Vector3.one * 0.18f * M.scale, indicatorOff, false).GetComponent<Renderer>();
            mgr.puzzleLights[i] = BuildHelpers.Prim(PrimitiveType.Sphere, "PuzzleLight" + i, null, M.B(7.05f, 7.0f, z), Vector3.one * 0.18f * M.scale, indicatorOff, false).GetComponent<Renderer>();
        }

        // ---- Hidden items ----
        Transform items = new GameObject("HiddenItems").transform;
        MakePickup(items, ItemDatabase.Bulb, M.B(8.1f, 8.9f, 4.05f), bulbGlow, PrimitiveType.Sphere, new Vector3(0.22f, 0.28f, 0.22f));          // balcony, by the corner chair
        MakePickup(items, ItemDatabase.Poker, M.B(-8.75f, 4.8f, 0.45f), metal, PrimitiveType.Cylinder, new Vector3(0.06f, 0.55f, 0.06f));       // behind the armchair
        MakePickup(items, ItemDatabase.Knob, M.B(8.0f, 2.3f, 4.0f), metal, PrimitiveType.Cylinder, new Vector3(0.22f, 0.05f, 0.22f));          // balcony, by the broken railing
        MakePickup(items, ItemDatabase.Key, M.B(8.9f, -8.85f, 2.25f), brass, PrimitiveType.Cube, new Vector3(0.28f, 0.06f, 0.1f));             // kitchen corner counter

        // ---- Puzzle 1: lamp + cipher + word lock ----
        BoxCollider lampTrig = TriggerB("ReadingLampTrigger", puzzles, -5.29f, 5.42f, 1.5f, 0.7f, 0.7f, 0.7f);
        LampPuzzle lamp = lampTrig.gameObject.AddComponent<LampPuzzle>();
        lamp.lampLight = BuildHelpers.PointLight("LampLight", lampTrig.transform, M.B(-5.29f, 5.42f, 1.7f), new Color(1f, 0.6f, 0.3f), 4f, 9f, true);
        lamp.bulbRenderer = BuildHelpers.Prim(PrimitiveType.Sphere, "LampBulb", lampTrig.transform, M.B(-5.29f, 5.42f, 1.6f), Vector3.one * 0.12f * M.scale, bulbGlow, false).GetComponent<Renderer>();
        TextMesh cipher = BuildHelpers.Text3D("CipherOnWall", puzzles, "H P E H U V", M.B(-9.5f, 4.8f, 3.0f), Quaternion.LookRotation(-M.ex, Vector3.up), 0.09f * M.scale, new Color(0.4f, 1f, 0.9f), fontMat);
        lamp.hiddenMessage = cipher.gameObject;

        GameObject cipherNote = BoxB("CipherNote", puzzles, -5.6f, 4.95f, 1.23f, 0.32f, 0.24f, 0.02f, paper);
        ReadableNote cn = cipherNote.AddComponent<ReadableNote>();
        cn.title = "A note tucked under the lamp";
        cn.body = "\"My lamp sees what eyes cannot.\n\n" +
                  "Every letter it shows has stepped forward in the alphabet: " +
                  "one step for each armchair that faces my fire, and one step more for the lamp itself.\n\n" +
                  "Walk the letters back, and whisper the word to the kitchen drawer.\"\n\n- L.";

        GameObject drawerLock = BoxB("DrawerWordLock", puzzles, 7.9f, -4.0f, 1.78f, 0.12f, 0.35f, 0.3f, brass);
        CodeLock wl = drawerLock.AddComponent<CodeLock>();
        wl.puzzleId = "cipher";
        wl.lockName = "Kitchen Drawer Word Lock";
        wl.instructions = "A brass lock with six letter dials. What's the word?";
        wl.answer = "EMBERS";
        wl.solvedMessage = "The drawer clicks open. Scratched inside: \"Embers never lie, stir them.\"";

        // ---- Puzzle 2: hearth plaque + balcony chest keypad ----
        BoxCollider hearthTrig = TriggerB("HearthTrigger", puzzles, -5.33f, 8.5f, 0.8f, 1.6f, 1.3f, 1.3f);
        HearthPuzzle hp = hearthTrig.gameObject.AddComponent<HearthPuzzle>();
        GameObject plaque = BuildHelpers.Empty("HearthPlaque", puzzles, M.B(-5.33f, 7.75f, 0.45f));
        BoxB("PlaquePlate", plaque.transform, -5.33f, 7.75f, 0.45f, 0.9f, 0.05f, 0.5f, brass);
        BuildHelpers.Text3D("PlaqueText", plaque.transform, "COUNT\nTHEM", M.B(-5.33f, 7.72f, 0.45f), Quaternion.LookRotation(M.ey, Vector3.up), 0.025f * M.scale, Color.black, fontMat);
        ReadableNote pn = plaque.AddComponent<ReadableNote>();
        pn.title = "Brass plaque from the ashes";
        pn.promptText = "Read the brass plaque";
        pn.body = "\"Four numbers guard my treasure on the balcony. Count, in this order:\n\n" +
                  "   I.   Seats set for supper.\n" +
                  "   II.  Seats that face the fire.\n" +
                  "   III. Flames on Grandma's stove.\n" +
                  "   IV.  Lamps for reading.\"";
        hp.plaque = plaque;

        CodeLock keypad = chest.AddComponent<CodeLock>();
        keypad.puzzleId = "hearth";
        keypad.lockName = "Balcony Chest Keypad";
        keypad.instructions = "A heavy chest with a 4-digit keypad.";
        keypad.answer = "6241";
        keypad.digitsOnly = true;
        keypad.lid = lidPivot.transform;
        float lidSign = (Quaternion.AngleAxis(70f, lidPivot.transform.forward) * -M.ex).y > 0 ? 1f : -1f;
        keypad.lidOpenEuler = new Vector3(0f, 0f, 70f * lidSign);
        keypad.solvedMessage = "The chest pops open. Inside is a photo of the exit door with \"4 + 4\" written on the back.";

        // ---- Puzzle 3: stove sequence ----
        BoxCollider stoveTrig = TriggerB("StoveTrigger", puzzles, 8.0f, -6.7f, 1.05f, 0.4f, 2.5f, 1.9f);
        StovePuzzle sp = stoveTrig.gameObject.AddComponent<StovePuzzle>();
        sp.burners = burners;
        sp.knobVisual = knob;
        GameObject recipe = BoxB("RecipeCard", puzzles, 6.1f, 3.3f, 1.37f, 0.4f, 0.28f, 0.02f, paper);
        ReadableNote rn = recipe.AddComponent<ReadableNote>();
        rn.title = "Grandma's Stew (recipe card)";
        rn.body = "\"My old stove only lights in the proper order. Look around my lodge, dear:\n\n" +
                  "  1st: the colour you walk on up the stairs.\n" +
                  "  2nd: the colour of the door you hope to leave by.\n" +
                  "  3rd: the colour of the shade beside the reading chairs.\n" +
                  "  4th: the colour of the plates stacked high in the kitchen.\n\n" +
                  "Get it wrong and the flames go out!\"";

        // ---- Puzzle 4: fuse box ----
        FuseBoxPuzzle fb = fuse.AddComponent<FuseBoxPuzzle>();
        fb.doorHinge = fuseHinge.transform;
        float fuseSign = Vector3.Dot(Quaternion.AngleAxis(110f, Vector3.up) * M.ex, -M.ey) > 0 ? 1f : -1f;
        fb.doorOpenEuler = new Vector3(0f, 110f * fuseSign, 0f);

        // ---- Lola (enemy, replaces X Bot) ----
        GameObject lola = Character("Lola.fbx", "Lola", M.B(5.5f, -5.0f, 0.05f), 1.25f);
        NavMeshAgentSetup(lola, 1.6f);
        LolaEnemy le = lola.AddComponent<LolaEnemy>();
        le.player = player.transform;
        Transform patrol = new GameObject("LolaPatrol").transform;
        Vector3[] pts =
        {
            M.B(3f, -5.5f, 0.05f), M.B(-1f, 0f, 0.05f), M.B(-3f, 6f, 0.05f), M.B(1f, 3f, 0.05f),
            M.B(7.2f, 8.5f, 3.81f), M.B(7.2f, 3f, 3.81f), M.B(2f, -6.5f, 0.05f),
        };
        le.patrolPoints = new Transform[pts.Length];
        for (int i = 0; i < pts.Length; i++)
            le.patrolPoints[i] = BuildHelpers.Empty("P" + i, patrol, pts[i]).transform;

        // ---- AJ (helper: a hint or a 10 s stun on Lola, 60 s cooldown) ----
        GameObject aj = Character("AJ.fbx", "AJ", M.B(-2.0f, -8.4f, 0.05f), 1.25f);
        aj.transform.rotation = Quaternion.LookRotation(M.ey, Vector3.up);
        NavMeshAgentSetup(aj, 2.2f);
        aj.GetComponent<NavMeshAgent>().avoidancePriority = 60;
        CapsuleCollider ajCol = aj.AddComponent<CapsuleCollider>();
        ajCol.isTrigger = true;
        ajCol.center = new Vector3(0f, 0.85f, 0f);
        ajCol.height = 1.7f;
        ajCol.radius = 0.35f;
        AJHelper helper = aj.AddComponent<AJHelper>();
        helper.lola = le;
        // Cream pie AJ throws at Lola (crust tin, cream top, a cherry).
        GameObject pie = new GameObject("CreamPie");
        pie.transform.position = aj.transform.position + Vector3.up * 1.2f;
        Material crust = BuildHelpers.Lit("PieCrust", new Color(0.78f, 0.55f, 0.3f), smoothness: 0.3f);
        Material cream = BuildHelpers.Lit("PieCream", new Color(0.97f, 0.95f, 0.9f), smoothness: 0.6f);
        Material cherry = BuildHelpers.Lit("PieCherry", new Color(0.8f, 0.05f, 0.1f), smoothness: 0.8f);
        foreach ((string n, PrimitiveType t, Vector3 lp, Vector3 ls, Material m) in new[]
        {
            ("Tin", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.26f, 0.025f, 0.26f), crust),
            ("Cream", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(0.235f, 0.02f, 0.235f), cream),
            ("Dollop", PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), new Vector3(0.12f, 0.05f, 0.12f), cream),
            ("Cherry", PrimitiveType.Sphere, new Vector3(0f, 0.085f, 0f), new Vector3(0.04f, 0.04f, 0.04f), cherry),
        })
        {
            GameObject part = GameObject.CreatePrimitive(t);
            part.name = n;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(pie.transform, false);
            part.transform.localPosition = lp;
            part.transform.localScale = ls;
            part.GetComponent<Renderer>().sharedMaterial = m;
        }
        helper.pie = pie;

        // ---- Secret: the balcony corner chair can be picked up (no prompt) ----
        Transform balconyChair = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Chair.006");
        if (balconyChair != null)
        {
            if (balconyChair.GetComponent<Collider>() == null) balconyChair.gameObject.AddComponent<MeshCollider>();
            // The chair's own mesh has gaps between the slats and legs; a box
            // around the whole chair makes looking at any part of it count.
            Renderer chairRenderer = balconyChair.GetComponent<Renderer>();
            BoxCollider grab = balconyChair.gameObject.AddComponent<BoxCollider>();
            grab.isTrigger = true;
            if (chairRenderer != null)
            {
                Bounds wb = chairRenderer.bounds;
                grab.center = balconyChair.InverseTransformPoint(wb.center);
                Vector3 ls = balconyChair.lossyScale;
                grab.size = new Vector3(wb.size.x / Mathf.Abs(ls.x), wb.size.y / Mathf.Abs(ls.y), wb.size.z / Mathf.Abs(ls.z)) * 0.9f;
            }
            balconyChair.gameObject.AddComponent<HiddenChair>();
        }
        else Debug.LogWarning("[SceneBuilder] balcony chair Chair.006 not found");

        SaveScene(s, "EscapeRoom");
    }

    static void NavMeshAgentSetup(GameObject g, float speed)
    {
        AddAgent(g, speed, 0.35f, 2.3f);
    }

    static void MakePickup(Transform parent, string id, Vector3 pos, Material mat, PrimitiveType shape, Vector3 size)
    {
        GameObject g = BuildHelpers.Prim(shape, "Item_" + ItemDatabase.Get(id).displayName.Replace(" ", ""), parent, pos, size * M.scale, mat);
        Collider c = g.GetComponent<Collider>();
        c.isTrigger = true;
        // A bigger trigger so the small item is easy to aim at.
        SphereCollider sc = g.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.35f / Mathf.Max(0.01f, Mathf.Min(g.transform.lossyScale.x, Mathf.Min(g.transform.lossyScale.y, g.transform.lossyScale.z)));
        sc.radius = Mathf.Min(sc.radius, 6f);
        PickupItem p = g.AddComponent<PickupItem>();
        p.itemId = id;
        Light glow = BuildHelpers.PointLight("Glint", g.transform, pos + Vector3.up * 0.2f, new Color(1f, 0.85f, 0.5f), 0.8f, 1.8f);
    }
}
