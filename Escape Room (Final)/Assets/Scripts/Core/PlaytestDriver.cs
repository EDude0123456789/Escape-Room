#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Developer-only automated play-through used to check the full game chain
// (started by the editor menu "Escape Room/Run Automated Playtest").
// Not included in builds.
public class PlaytestDriver : MonoBehaviour
{
    public static string OutDir = "Temp/Playtest";
    int failures;

    void Log(string s) => Debug.Log("[Playtest] " + s);
    void Check(bool ok, string what) { if (!ok) failures++; Debug.Log("[Playtest] " + (ok ? "PASS " : "FAIL ") + what); }

    // Mute before the first scene's music can start (the driver itself starts a frame later).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void MuteEarly()
    {
        if (UnityEditor.SessionState.GetBool("EscapeRoom.RunPlaytest", false)) AudioListener.volume = 0f;
    }

    IEnumerator Start()
    {
        DontDestroyOnLoad(gameObject);
        AudioListener.volume = 0f;   // keep automated runs silent
        Directory.CreateDirectory(OutDir);
        // The test wipes the save, so keep the player's real save and put it back at the end.
        string savePath = System.IO.Path.Combine(Application.persistentDataPath, "escape_save.dat");
        string backupPath = savePath + ".playtest_backup";
        bool hadSave = File.Exists(savePath);
        if (hadSave) File.Copy(savePath, backupPath, true);
        GameManager gm = GameManager.Instance;
        gm.ResetToFactoryDefaults();
        yield return new WaitForSeconds(1f);
        Snap("menu");
        File.Delete(Path.Combine(OutDir, "memory.txt"));
        yield return MemoryProbe.Sample("Main menu", OutDir);
        MainMenu mm = FindAnyObjectByType<MainMenu>();
        MethodInfo show = typeof(MainMenu).GetMethod("Show", BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (string panel in new[] { "settingsPanel", "controlsPanel" })
        {
            show.Invoke(mm, new object[] { typeof(MainMenu).GetField(panel, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(mm) });
            yield return null;
            Snap("menu_" + panel);
        }

        gm.LoadScene(GameManager.Level1Scene);
        yield return new WaitForSeconds(3f);
        Check(SceneManager.GetActiveScene().name == GameManager.Level1Scene, "escape room loaded");
        Check(gm.Data.inventory.Count == 0, "lodge starts with an empty inventory (no Fire Poker)");
        Snap("room_start");

        EscapeRoomManager erm = EscapeRoomManager.Instance;
        FirstPersonController player = FindAnyObjectByType<FirstPersonController>();
        LolaEnemy lola = FindAnyObjectByType<LolaEnemy>();
        Vector3 lolaStart = lola.transform.position;
        yield return new WaitForSeconds(2f);
        Check(Vector3.Distance(lolaStart, lola.transform.position) < 0.2f, "Lola naps at the start");
        yield return new WaitForSeconds(16f);
        Check(Vector3.Distance(lolaStart, lola.transform.position) > 0.5f, "Lola patrols (moved " + Vector3.Distance(lolaStart, lola.transform.position).ToString("F1") + "m)");
        // Enemies freeze while a note/menu is open
        GameHUD.Instance.ShowNote("Test", "Reading a clue...");
        yield return new WaitForSeconds(0.3f);
        Vector3 frozenAt = lola.transform.position;
        yield return new WaitForSeconds(2f);
        Check(Vector3.Distance(frozenAt, lola.transform.position) < 0.05f, "Lola holds still while a note is open");
        Snap("room_note_open");
        GameHUD.Instance.CloseModal();
        typeof(GameHUD).GetMethod("OpenSettings", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(GameHUD.Instance, null);
        yield return null;
        Snap("room_pause_settings");
        GameHUD.Instance.CloseModal();
        yield return new WaitForSeconds(2f);
        Check(Vector3.Distance(frozenAt, lola.transform.position) > 0.3f, "Lola moves again after the note closes");
        Check(Mathf.Abs(Camera.main.transform.position.y - player.transform.position.y - 2.6f) < 0.05f, "first-person eye height 2.6");
        Animator la = lola.GetComponent<Animator>();
        Log("Lola Speed param " + la.GetFloat("Speed").ToString("F2"));
        SnapFrom("room_lola", lola.transform.position + lola.transform.forward * 3f + Vector3.up * 1.8f, lola.transform.position + Vector3.up * 1.2f);

        // Lola needs line of sight
        {
            GameObject probe = new GameObject("SightProbe");
            probe.transform.position = lola.transform.position + lola.transform.forward * 3f;
            bool openSight = lola.CanSee(probe.transform);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = lola.transform.position + lola.transform.forward * 1.5f + Vector3.up * 2f;
            wall.transform.rotation = lola.transform.rotation;
            wall.transform.localScale = new Vector3(5f, 5f, 0.2f);
            Physics.SyncTransforms();
            Check(!lola.CanSee(probe.transform), "Lola can't see the player through a wall (open sight before wall: " + openSight + ")");
            Destroy(wall); Destroy(probe);
            yield return null;
        }
        {
            // Direct-path rule: straight ahead on the open floor is direct; the
            // balcony (reached only by turning onto the stairs) is not.
            Vector3 balcony = erm.transform.position;
            foreach (PickupItem pi in FindObjectsByType<PickupItem>(FindObjectsSortMode.None))
                if (pi.transform.position.y > lola.transform.position.y + 3f) { balcony = pi.transform.position; break; }
            Check(!lola.HasDirectPath(balcony), "no direct path from the ground floor to the balcony");
            Vector3 ahead = lola.transform.position + lola.transform.forward * 0.6f;
            Log("direct path 0.6 m ahead of Lola: " + lola.HasDirectPath(ahead));

            // She gives up a chase after ~3 s without a direct path.
            Vector3 savedPos = player.transform.position;
            player.Teleport(balcony, Quaternion.identity);
            typeof(LolaEnemy).GetField("chasing", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(lola, true);
            typeof(LolaEnemy).GetField("restTimer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(lola, 0f);
            yield return new WaitForSeconds(1.5f);
            Check(lola.Chasing, "Lola keeps chasing for a moment without a direct path");
            yield return new WaitForSeconds(2.5f);
            Check(!lola.Chasing, "Lola loses the player after ~3 s with no direct path");
            yield return new WaitForSeconds(1.5f);
            Check(!lola.Chasing, "Lola stays lost (doesn't re-spot the player straight away)");
            player.Teleport(savedPos, Quaternion.identity);
            yield return null;
        }
        Check(lola.chaseSpeed < 3.0f && lola.patrolSpeed < 1.5f, "Lola is slower (chase " + lola.chaseSpeed + ")");

        // Lola catches the player
        typeof(LolaEnemy).GetField("restTimer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(lola, 0f);
        float before = erm.TimeLeft;
        player.Teleport(lola.transform.position + lola.transform.forward * 0.8f, Quaternion.identity);
        yield return new WaitForSeconds(0.5f);
        Check(erm.TimeLeft < before - 20f, "Lola catch costs 30 s");
        Check(Vector3.Distance(player.transform.position, erm.playerStart.position) < 1f, "player sent back to start after catch");

        // ---- AJ the helper ----
        {
            AJHelper aj = FindAnyObjectByType<AJHelper>();
            Check(aj != null, "AJ is in the lodge");
            Animator ajAnim = aj.GetComponent<Animator>();
            aj.Interact();
            yield return new WaitForSeconds(0.6f);
            Check(GameHUD.Instance.ModalOpen, "talking to AJ opens his menu");
            Check(ajAnim.GetCurrentAnimatorStateInfo(0).IsName("Talking") || ajAnim.GetNextAnimatorStateInfo(0).IsName("Talking"), "AJ plays the Talking animation");
            Vector3 lolaAt = lola.transform.position;
            yield return new WaitForSeconds(1f);
            Check(Vector3.Distance(lolaAt, lola.transform.position) < 0.05f, "Lola holds still while talking to AJ");
            {
                Transform ajHead = aj.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
                SnapFrom("room_aj_face", ajHead.position + aj.transform.forward * 0.9f + Vector3.up * 0.05f, ajHead.position);
            }
            SnapFrom("room_aj_talking", aj.transform.position + aj.transform.forward * 2.6f + Vector3.up * 2.2f, aj.transform.position + Vector3.up * 1.6f);
            aj.ChooseHint();
            yield return null;
            Snap("room_aj_hint");
            Log("AJ hint: " + aj.NextHint());
            Check(aj.Cooldown > 55f, "hint starts AJ's 60 s cooldown");
            GameHUD.Instance.CloseModal();
            aj.Interact();
            yield return null;
            Check(GameHUD.Instance.ModalOpen, "AJ says to come back during the cooldown");
            {
                float cd0 = aj.Cooldown;
                yield return new WaitForSeconds(1f);
                Check(GameHUD.Instance.ModalOpen && aj.Cooldown < cd0 - 0.5f, "AJ's cooldown keeps counting down while talking to him (" + cd0.ToString("F1") + " -> " + aj.Cooldown.ToString("F1") + ")");
            }
            GameHUD.Instance.CloseModal();

            // Stun: skip the cooldown for the test.
            typeof(AJHelper).GetField("cooldown", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(aj, 0f);
            aj.Interact();
            yield return null;
            aj.ChooseStun();
            yield return new WaitForSeconds(0.5f);
            Check(lola.Held, "Lola freezes when AJ goes after her");
            float t0 = Time.time;
            bool snappedFlight = false;
            while (!lola.Stunned && Time.time - t0 < 30f)
            {
                if (!snappedFlight && aj.pie != null && aj.pie.transform.parent == null)
                {
                    snappedFlight = true;
                    Vector3 mid = (lola.transform.position + aj.transform.position) * 0.5f;
                    yield return new WaitForSeconds(0.12f);
                    Log("pie in flight at " + aj.pie.transform.position + " scale " + aj.pie.transform.lossyScale + " active " + aj.pie.activeInHierarchy);
                    SnapFrom("room_aj_throw", aj.pie.transform.position + Vector3.Cross(Vector3.up, aj.transform.position - lola.transform.position).normalized * 2.2f + Vector3.up * 0.3f, aj.pie.transform.position);
                }
                yield return null;
            }
            Check(snappedFlight, "AJ throws the pie (it leaves his hand)");
            yield return null;
            Check(aj.PieOnLola, "the pie sticks on Lola's face");
            Check(lola.Stunned, "AJ throws the pie and knocks Lola over (" + (Time.time - t0).ToString("F1") + " s)");
            SnapFrom("room_aj_hit", lola.transform.position + (aj.transform.position - lola.transform.position).normalized * 1.5f + Vector3.Cross(Vector3.up, aj.transform.position - lola.transform.position).normalized * 2.5f + Vector3.up * 1.8f, (lola.transform.position + aj.transform.position) * 0.5f + Vector3.up * 1.0f);
            yield return new WaitForSeconds(1.5f);
            Animator lolaAnim = lola.GetComponent<Animator>();
            Check(lolaAnim.GetCurrentAnimatorStateInfo(0).IsName("Laying"), "Lola lies on the floor");
            Log("Lola was floating " + lola.FloorGap.ToString("F2") + " m above the floor; lowered");
            Vector3 hips = lola.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips).position;
            SnapFrom("room_lola_down_side", hips + lola.transform.right * 3f + Vector3.up * 0.4f, hips);
            SnapFrom("room_lola_down", hips + lola.transform.forward * 2.5f + Vector3.up * 2.2f, hips);
            {
                Transform hd = lola.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
                SnapFrom("room_lola_pie_face", hd.position + Vector3.up * 1.3f + lola.transform.right * 0.6f, hd.position);
            }
            Vector3 down = lola.transform.position;
            float before2 = erm.TimeLeft;
            player.Teleport(lola.transform.position + lola.transform.forward * 0.8f, Quaternion.identity);
            yield return new WaitForSeconds(1f);
            Check(erm.TimeLeft > before2 - 5f, "a knocked-out Lola can't catch the player");
            player.Teleport(erm.playerStart.position, erm.playerStart.rotation);
            yield return new WaitForSeconds(8.5f);
            Check(!lola.Stunned, "Lola gets back up after ~10 s");
            yield return new WaitForSeconds(0.2f);
            Check(!aj.PieOnLola && !aj.pie.activeSelf, "pie is cleaned off when she gets up");
            Check(aj.Cooldown > 30f, "stun also starts AJ's cooldown");
            t0 = Time.time;
            while ((aj.Busy || !aj.AtHome) && Time.time - t0 < 35f) yield return new WaitForSeconds(0.2f);
            Check(aj.AtHome && !aj.Busy, "AJ walks back to his usual spot after the knockout (" + (Time.time - t0).ToString("F1") + " s more)");
        }

        // Walk test: hold nothing, just verify the controller is grounded on stairs by teleporting to the balcony
        // Collect items
        foreach (PickupItem p in FindObjectsByType<PickupItem>(FindObjectsSortMode.None)) p.Interact();
        yield return null;
        Check(erm.ItemCount == 4, "all 4 items collected (" + erm.ItemCount + ")");
        Snap("room_inventory");

        // Puzzle 1: lamp + word lock
        LampPuzzle lamp = FindAnyObjectByType<LampPuzzle>();
        gm.SelectItem(ItemDatabase.Bulb);
        lamp.Interact();
        Check(lamp.hiddenMessage.activeSelf, "lamp reveals cipher");
        Check(!gm.HasItem(ItemDatabase.Bulb), "used Light Bulb leaves the inventory");
        CodeLock[] locks = FindObjectsByType<CodeLock>(FindObjectsSortMode.None);
        CodeLock word = System.Array.Find(locks, l => l.puzzleId == "cipher");
        CodeLock keypad = System.Array.Find(locks, l => l.puzzleId == "hearth");
        MethodInfo check = typeof(CodeLock).GetMethod("Check", BindingFlags.NonPublic | BindingFlags.Instance);
        Check(!(bool)check.Invoke(word, new object[] { "HPEHUV" }), "word lock rejects cipher text");
        Check((bool)check.Invoke(word, new object[] { "EMBERS" }), "word lock accepts EMBERS");

        // Puzzle 2: hearth + keypad
        HearthPuzzle hearth = FindAnyObjectByType<HearthPuzzle>();
        gm.SelectItem(ItemDatabase.Poker);
        hearth.Interact();
        Check(hearth.plaque.activeSelf, "poker uncovers plaque");
        Check(gm.HasItem(ItemDatabase.Poker), "Fire Poker is kept after the hearth");
        Check((bool)check.Invoke(keypad, new object[] { "6241" }), "keypad accepts 6241");

        // Puzzle 3: stove
        StovePuzzle stove = FindAnyObjectByType<StovePuzzle>();
        gm.SelectItem(ItemDatabase.Knob);
        stove.Interact();
        Check(!gm.HasItem(ItemDatabase.Knob), "used Stove Knob leaves the inventory");
        StoveBurner B(string c) => System.Array.Find(stove.burners, b => b.colorName == c);
        stove.BurnerPressed(B("Blue"));
        Check(!B("Blue").IsLit, "wrong burner order resets");
        foreach (string c in new[] { "Red", "Blue", "Orange", "White" }) stove.BurnerPressed(B(c));
        Check(stove.Solved, "stove sequence solved");
        {
            Vector3 knobMid = Vector3.zero, flameMid = Vector3.zero;
            foreach (StoveBurner sb in stove.burners) { knobMid += sb.transform.position / 4f; flameMid += sb.flame.transform.position / 4f; }
            Vector3 outDir = knobMid - flameMid; outDir.y = 0; outDir.Normalize();
            yield return new WaitForSeconds(1f);
            SnapFrom("room_stove_knobs", knobMid + outDir * 1.6f + Vector3.up * 0.5f, (knobMid + flameMid) * 0.5f);
        }

        // Puzzle 4: fuse box
        FuseBoxPuzzle fuse = FindAnyObjectByType<FuseBoxPuzzle>();
        gm.SelectItem(ItemDatabase.Key);
        fuse.Interact();
        Check(!gm.HasItem(ItemDatabase.Key), "used Brass Key leaves the inventory");
        Check(erm.ItemCount == 4, "checklist still counts all 4 items found");
        // Simulate a lost inventory (e.g. restarting the game): the maze must still hand over the poker.
        gm.RemoveItem(ItemDatabase.Poker);
        yield return null;
        Snap("room_fusebox_ui");
        MethodInfo press = typeof(FuseBoxPuzzle).GetMethod("Press", BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (int i in new[] { 0, 4, 8 }) press.Invoke(fuse, new object[] { i });
        Check(erm.SolvedCount == 4, "all 4 puzzles solved (" + erm.SolvedCount + ")");

        yield return new WaitForSeconds(5f);
        Check(erm.exitDoor.IsOpen, "exit door opened");

        // ---- Secret chair ----
        {
            AJHelper aj = FindAnyObjectByType<AJHelper>();
            string hint = aj.NextHint();
            Check(hint.Contains("chair"), "AJ's hint mentions the chair once the door is open");
            HiddenChair hc = FindAnyObjectByType<HiddenChair>();
            Check(hc != null && hc.Prompt == "" && !hc.AimAssist, "balcony chair has no prompt or aim assist");
            // Really look at it: stand on the balcony, aim at a few parts of the chair, press E.
            {
                Bounds cbx = hc.GetComponent<Renderer>().bounds;
                PlayerInteractor pi = FindAnyObjectByType<PlayerInteractor>();
                MethodInfo find = typeof(PlayerInteractor).GetMethod("FindTarget", BindingFlags.NonPublic | BindingFlags.Instance);
                Vector3 toRoom = (erm.playerStart.position - cbx.center); toRoom.y = 0; toRoom.Normalize();
                NavMesh.SamplePosition(cbx.center + toRoom * 2.2f, out NavMeshHit stand, 3f, NavMesh.AllAreas);
                player.Teleport(stand.position + Vector3.up * 0.1f, Quaternion.LookRotation(-toRoom));
                yield return new WaitForSeconds(0.3f);
                int seen = 0;
                Vector3[] aims = { cbx.center, cbx.center + Vector3.up * cbx.extents.y * 0.6f, cbx.center - Vector3.up * cbx.extents.y * 0.5f, cbx.center + Vector3.Cross(Vector3.up, toRoom) * cbx.extents.x * 0.5f };
                foreach (Vector3 aim in aims)
                {
                    pi.cam.transform.LookAt(aim);
                    Interactable got = (Interactable)find.Invoke(pi, null);
                    if (got == hc) seen++;
                    RaycastHit[] hs = Physics.RaycastAll(pi.cam.transform.position, pi.cam.transform.forward, 6f, ~0, QueryTriggerInteraction.Collide);
                    System.Array.Sort(hs, (x, y) => x.distance.CompareTo(y.distance));
                    string list = ""; foreach (RaycastHit h in hs) list += h.collider.name + "(" + (h.collider.isTrigger ? "T" : "S") + " " + h.distance.ToString("F2") + ") ";
                    Log("chair aim -> target " + (got ? got.name : "none") + " | eye " + pi.cam.transform.position + " | hits: " + list);
                }
                Check(seen == aims.Length, "looking at the balcony chair targets it (" + seen + "/" + aims.Length + " aim points)");
                SnapFrom("room_balcony_chair", pi.cam.transform.position, cbx.center);
            }
            hc.Interact();
            Check(gm.HasItem(ItemDatabase.Chair) && !hc.gameObject.activeSelf, "chair picked up into the inventory");
            yield return null;
            Snap("room_inventory_chair");
        }
        Transform hinge = erm.exitDoor.hinge;
        SnapFrom("room_door_open", hinge.position + new Vector3(-1.5f, 1.8f, 4.5f), hinge.position + new Vector3(-0.8f, 1.2f, -1f));

        yield return MemoryProbe.Sample("Lodge (all puzzles done)", OutDir);
        ExitTrigger trig = FindAnyObjectByType<ExitTrigger>();
        player.Teleport(erm.exitDoor.hinge.position + (trig.transform.position - erm.exitDoor.hinge.position).normalized * 0.2f, Quaternion.identity);
        yield return null;
        player.Teleport(trig.transform.position - Vector3.up * 1.0f, Quaternion.identity);
        yield return new WaitForSeconds(3f);
        Check(SceneManager.GetActiveScene().name == GameManager.Level2Scene, "walking through the door loads Outdoor");
        Check(SaveSystem.Load().level2Unlocked, "save file: level 2 unlocked");
        Check(gm.HasItem(ItemDatabase.Poker) && SaveSystem.Load().inventory.Contains(ItemDatabase.Poker), "maze starts with the Fire Poker");
        Check(gm.HasItem(ItemDatabase.Chair), "the chair came along to the maze");
        {
            OutdoorManager omc = FindAnyObjectByType<OutdoorManager>();
            Check(!omc.testStartAtSmokestack && !omc.testChairAtStart && Vector3.Distance(FindAnyObjectByType<ClickToMove>().transform.position, FindAnyObjectByType<FurnaceObjective>().transform.position) > 20f,
                "demo settings: maze test shortcuts are off (Remy starts at the maze entrance)");
        }
        Check(GameObject.Find("TestChair (testChairAtStart)") == null, "no test chair when Remy already carries one");

        // ---- Outdoor ----
        yield return new WaitForSeconds(1.5f);
        Snap("out_start");
        yield return MemoryProbe.Sample("Outdoor maze", OutDir);
        ClickToMove remy = FindAnyObjectByType<ClickToMove>();
        NavMeshAgent agent = remy.GetComponent<NavMeshAgent>();
        Check(agent.isOnNavMesh, "Remy on NavMesh");
        FirewoodPickup wood1 = FindAnyObjectByType<FirewoodPickup>();
        agent.SetDestination(wood1.transform.position);
        yield return new WaitForSeconds(4f);
        Log("Remy walking speed " + agent.velocity.magnitude.ToString("F2") + ", anim Speed " + remy.GetComponent<Animator>().GetFloat("Speed").ToString("F2"));
        Snap("out_walking");

        BossEnemy boss = FindAnyObjectByType<BossEnemy>();
        SnapFrom("out_boss", boss.transform.position + boss.transform.forward * 4f + Vector3.up * 2f, boss.transform.position + Vector3.up * 1.2f);
        remy.WarpTo(boss.transform.position + boss.transform.forward * 1.0f);
        yield return new WaitForSeconds(0.5f);
        Check(Vector3.Distance(remy.transform.position, boss.playerRespawn.position) < 2f, "Boss catch sends Remy back to entrance");
        {
            ChairPickup dropped = FindAnyObjectByType<ChairPickup>();
            Check(!gm.HasItem(ItemDatabase.Chair) && dropped != null && Vector3.Distance(dropped.transform.position, boss.transform.position) < 4f, "caught by The Boss: chair dropped where Remy was caught");
            if (dropped != null)
            {
                SnapFrom("out_dropped_chair", dropped.transform.position + new Vector3(3f, 2.5f, 3f), dropped.transform.position + Vector3.up * 0.5f);
                dropped.Interact();
            }
            yield return null;
            Check(gm.HasItem(ItemDatabase.Chair), "dropped chair picked up again");
        }

        foreach (FirewoodPickup w in FindObjectsByType<FirewoodPickup>(FindObjectsSortMode.None)) w.Interact();
        yield return null;
        Check(gm.CountItem(ItemDatabase.Firewood) == 3, "3 firewood collected");

        FurnaceObjective furnace = FindAnyObjectByType<FurnaceObjective>();
        remy.WarpTo(furnace.transform.position + furnace.transform.forward * 3f);
        gm.SelectItem(null);
        furnace.Interact();
        Check(!furnace.Started, "furnace refuses without a tool selected");
        gm.SelectItem(ItemDatabase.Poker);
        furnace.Interact();
        Check(furnace.Started, "furnace started with the Fire Poker");
        yield return new WaitForSeconds(2f);
        Check(FindAnyObjectByType<OutdoorManager>().smokestackSmoke.isPlaying, "smoke playing");
        yield return new WaitForSeconds(3f);
        Snap("out_ending_1");
        yield return new WaitForSeconds(5f);
        Snap("out_ending_2");
        yield return new WaitForSeconds(4f);
        Snap("out_ending_3");
        EndingController ec = FindAnyObjectByType<EndingController>();
        float te = Time.time;
        while (!ec.SatInChair && Time.time - te < 15f) yield return new WaitForSeconds(0.2f);
        Check(ec.SatInChair, "with the chair: after the dance Remy places the chair");
        Log("largest hip drift from his spot during the dance: " + ec.MaxDanceDrift.ToString("F2") + " m (held to " + ec.danceSway + ")");
        yield return new WaitForSeconds(3f);
        Transform rt = remy.transform;
        SnapFrom("out_ending_chair_side", rt.position + rt.right * 2.8f + Vector3.up * 0.9f, rt.position + Vector3.up * 0.6f);
        SnapFrom("out_ending_chair", rt.position + rt.forward * 3.5f + rt.right * 1.5f + Vector3.up * 1.6f, rt.position + Vector3.up * 0.8f);
        Check(remy.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("SitIdle") || remy.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("StandToSit"), "Remy sits in the chair");
        te = Time.time;
        while (!SaveSystem.Load().gameComplete && Time.time - te < 12f) yield return new WaitForSeconds(0.3f);
        Check(SaveSystem.Load().gameComplete, "save file: game complete");
        Snap("out_victory");

        // Eli's quick-test path: arrive without the chair, start at the smokestack,
        // pick up the test chair and the 3 firewood laid out there, then finish.
        {
            gm.RemoveItem(ItemDatabase.Chair, gm.CountItem(ItemDatabase.Chair));
            gm.RemoveItem(ItemDatabase.Firewood, gm.CountItem(ItemDatabase.Firewood));
            OutdoorManager.ForceTestShortcuts = true;
            gm.LoadScene(GameManager.Level2Scene);
            yield return new WaitForSeconds(2.5f);
            OutdoorManager.ForceTestShortcuts = false;
            ClickToMove r2 = FindAnyObjectByType<ClickToMove>();
            FurnaceObjective f2 = FindAnyObjectByType<FurnaceObjective>();
            float df = Vector3.Distance(r2.transform.position, f2.transform.position);
            Check(df < 7f, "quick test: Remy starts beside the furnace (" + df.ToString("F1") + " m)");
            int near = 0;
            foreach (FirewoodPickup w in FindObjectsByType<FirewoodPickup>(FindObjectsSortMode.None))
                if (Vector3.Distance(w.transform.position, r2.transform.position) < 5f) near++;
            Check(near == 3, "quick test: all 3 firewood are right next to him (" + near + ")");
            ChairPickup tc = FindAnyObjectByType<ChairPickup>();
            Check(tc != null && Vector3.Distance(tc.transform.position, r2.transform.position) < 5f, "quick test: the test chair is right next to him");
            Log("quick test: The Boss is " + Vector3.Distance(FindAnyObjectByType<BossEnemy>().transform.position, r2.transform.position).ToString("F1") + " m away");
            Snap("out_quick_start");
            if (tc) tc.Interact();
            foreach (FirewoodPickup w in FindObjectsByType<FirewoodPickup>(FindObjectsSortMode.None)) w.Interact();
            yield return null;
            Check(gm.HasItem(ItemDatabase.Chair) && gm.CountItem(ItemDatabase.Firewood) == 3, "quick test: picked up the chair and 3 firewood");
            gm.SelectItem(ItemDatabase.Poker);
            f2.Interact();
            EndingController ec2 = FindAnyObjectByType<EndingController>();
            float tq = Time.time;
            while (!ec2.SatInChair && Time.time - tq < 30f) yield return new WaitForSeconds(0.2f);
            Check(ec2.SatInChair, "quick test: after the dance Remy places the chair");
            Log("quick test: Remy's root slid " + ec2.RootDrift.ToString("F2") + " m during the dance (put back)");
            yield return new WaitForSeconds(1f);
            {
                Transform hp = r2.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);
                GameObject rc = GameObject.Find("RestingChair");
                Log("quick test t+1s: hips in chair space " + rc.transform.InverseTransformPoint(hp.position).ToString("F2") + " state SitIdle=" + r2.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("SitIdle"));
                SnapFrom("out_quick_sit_side_1s", r2.transform.position + r2.transform.right * 2.8f + Vector3.up * 0.9f, r2.transform.position + Vector3.up * 0.6f);
                yield return new WaitForSeconds(2.5f);
                Log("quick test t+3.5s: hips in chair space " + rc.transform.InverseTransformPoint(hp.position).ToString("F2") + " state SitIdle=" + r2.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("SitIdle"));
            }
            Snap("out_quick_sit_gamecam");
            SnapFrom("out_quick_sit_side", r2.transform.position + r2.transform.right * 2.8f + Vector3.up * 0.9f, r2.transform.position + Vector3.up * 0.6f);
            Camera mc = Camera.main;
            Log("game camera at " + mc.transform.position + " fwd " + mc.transform.forward + " fov " + mc.fieldOfView + "; remyShot at " + ec2.remyShot.transform.position + " active " + ec2.remyShot.activeInHierarchy + "; Remy fwd " + r2.transform.forward + "; live cam " + (Unity.Cinemachine.CinemachineCore.GetVirtualCamera(0) as Component)?.name);
            Vector3 vp = mc.WorldToViewportPoint(r2.transform.position + Vector3.up * 0.8f);
            Check(vp.z > 0 && vp.x > 0.1f && vp.x < 0.9f && vp.y > 0.1f && vp.y < 0.9f && !System.Array.Exists(Physics.RaycastAll(mc.transform.position, (r2.transform.position + Vector3.up * 0.9f) - mc.transform.position, Vector3.Distance(mc.transform.position, r2.transform.position + Vector3.up * 0.9f), ~0, QueryTriggerInteraction.Ignore), h => !h.collider.transform.IsChildOf(r2.transform)),
                "quick test: the game camera actually shows Remy sitting");
        }

        // Settings persist
        gm.SetVolume("music", 0.3f); gm.SetSensitivity(1.7f); gm.SaveSettings();
        Check(Mathf.Approximately(SaveSystem.Load().musicVolume, 0.3f) && Mathf.Approximately(SaveSystem.Load().mouseSensitivity, 1.7f), "volume and sensitivity saved");

        // Reset behaviour
        gm.ResetToFactoryDefaults();
        SaveData d = SaveSystem.Load();
        Check(!d.level2Unlocked && d.inventory.Count == 0 && d.musicOn && d.musicVolume == 0.7f && d.mouseSensitivity == 1f, "factory reset clears save and settings");

        // Restarting an unfinished lodge keeps the saved inventory usable.
        {
            gm.AddItem(ItemDatabase.Bulb, false);
            gm.LoadScene(GameManager.Level1Scene);
            yield return new WaitForSeconds(2f);
            bool pickupGone = true;
            foreach (PickupItem p in FindObjectsByType<PickupItem>(FindObjectsSortMode.None)) if (p.itemId == ItemDatabase.Bulb) pickupGone = false;
            Check(gm.HasItem(ItemDatabase.Bulb) && pickupGone && EscapeRoomManager.Instance.Found(ItemDatabase.Bulb) && EscapeRoomManager.Instance.SolvedCount == 0,
                "restarted unfinished lodge: saved bulb still in the inventory and counted, puzzles reset");
            gm.ResetToFactoryDefaults();
        }

        Log("FINISHED with " + failures + " failure(s)");
        if (hadSave) { File.Copy(backupPath, savePath, true); File.Delete(backupPath); }
        else if (File.Exists(savePath)) File.Delete(savePath);
        Log("player's save file restored");
        UnityEditor.EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    void Snap(string name)
    {
        Camera c = Camera.main;
        if (c == null) { Log("no camera for " + name); return; }
        RenderTexture rt = new RenderTexture(1280, 720, 24);
        RenderTexture prev = c.targetTexture;
        // Draw the overlay UI into the capture too.
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (Canvas cv in canvases)
            if (cv.isRootCanvas && cv.renderMode == RenderMode.ScreenSpaceOverlay && cv.name != "FadeCanvas")
            { cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = c; cv.planeDistance = c.nearClipPlane + 0.05f; }
        c.targetTexture = rt;
        Canvas.ForceUpdateCanvases();
        c.Render();
        c.targetTexture = prev;
        foreach (Canvas cv in canvases)
            if (cv != null && cv.renderMode == RenderMode.ScreenSpaceCamera && cv.worldCamera == c)
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
        Save(rt, name, true);
    }

    void SnapFrom(string name, Vector3 from, Vector3 to)
    {
        GameObject g = new GameObject("SnapCam");
        Camera c = g.AddComponent<Camera>();
        c.cullingMask = ~(1 << 8);
        g.transform.position = from;
        g.transform.LookAt(to);
        RenderTexture rt = new RenderTexture(1280, 720, 24);
        c.targetTexture = rt;
        c.Render();
        Save(rt, name, false);
        Destroy(g);
    }

    // Composites screen-space UI on top by rendering overlay canvases is not possible
    // offscreen, so UI is captured separately via ScreenCapture when available.
    void Save(RenderTexture rt, string name, bool withUi)
    {
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
        // Free the capture buffers so the test doesn't skew the memory report.
        rt.Release();
        Destroy(rt);
        Destroy(tex);
        Log("snap " + name);
    }
}
#endif
