using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Level 1 rules: countdown, item/puzzle tracking, door indicators,
// unlocking the exit and the time-out reset.
public class EscapeRoomManager : MonoBehaviour
{
    public static EscapeRoomManager Instance { get; private set; }

    public static readonly string[] RequiredItems = { ItemDatabase.Bulb, ItemDatabase.Poker, ItemDatabase.Knob, ItemDatabase.Key };
    public static readonly string[] PuzzleIds = { "cipher", "hearth", "stove", "fuse" };
    static readonly string[] PuzzleNames = { "Lamp cipher", "Hearth code", "Stove sequence", "Fuse box" };

    public float timeLimitSeconds = 900f;
    public ExitDoor exitDoor;
    public FirstPersonController player;
    public Transform playerStart;

    // One indicator light per puzzle and per item, shown on the door frame.
    public Renderer[] puzzleLights = new Renderer[4];
    public Renderer[] itemLights = new Renderer[4];

    readonly HashSet<string> solved = new HashSet<string>();
    float timeLeft;
    bool finished;
    float lastTick;

    public float TimeLeft => timeLeft;
    public bool IsSolved(string id) => solved.Contains(id);
    public int SolvedCount => solved.Count;

    // Items found this run. Used items leave the inventory, so the checklist
    // tracks what was found rather than what is still being carried.
    readonly HashSet<string> found = new HashSet<string>();
    public bool Found(string id) => found.Contains(id);
    public int ItemCount => found.Count;

    void Awake()
    {
        Instance = this;
        timeLeft = timeLimitSeconds;
        // Restarting an unfinished lodge keeps the saved inventory usable
        // (assignment rule): items still carried count as found and their
        // pickups stay hidden; used items left the inventory, so they appear
        // again for the reset puzzles. Replaying the lodge after escaping it
        // starts empty (done in Awake so the pickups, which check the
        // inventory in Start, all appear).
        GameManager gm = GameManager.Instance;
        if (gm.Data.level2Unlocked)
            gm.ClearInventory();
        else
            foreach (string id in RequiredItems)
                if (gm.HasItem(id)) found.Add(id);
    }

    void Start()
    {
        RefreshIndicators();
        GameHUD.Instance.Toast("You're locked inside the lodge!\nFind 4 items and solve 4 puzzles before time runs out.\nWatch out for Lola...", 6f);
    }

    void Update()
    {
        if (finished) return;

        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f)
        {
            timeLeft = 0f;
            StartCoroutine(TimeUp());
            return;
        }

        int shown = Mathf.FloorToInt(timeLeft);
        if (shown != shownSeconds)
        {
            shownSeconds = shown;
            Color c = timeLeft < 60f ? new Color(1f, 0.25f, 0.2f) : Color.white;
            GameHUD.Instance.SetTimer($"{shown / 60:00}:{shown % 60:00}", c);
        }

        if (timeLeft < 30f && Mathf.Floor(timeLeft) != lastTick)
        {
            lastTick = Mathf.Floor(timeLeft);
            GameManager.Instance.PlaySfx("tick", 0.7f);
        }

        UpdateObjective();
    }

    int shownSeconds = -1;
    int shownObjective = -1;

    void UpdateObjective()
    {
        // Rebuild the checklist text only when something on it changed.
        int state = ExitUnlocked ? 1 : 0;
        for (int i = 0; i < RequiredItems.Length; i++) state = state * 2 + (found.Contains(RequiredItems[i]) ? 1 : 0);
        for (int i = 0; i < PuzzleIds.Length; i++) state = state * 2 + (solved.Contains(PuzzleIds[i]) ? 1 : 0);
        if (state == shownObjective) return;
        shownObjective = state;

        string text = "<b>ESCAPE THE LODGE</b>\n";
        for (int i = 0; i < RequiredItems.Length; i++)
        {
            bool has = found.Contains(RequiredItems[i]);
            text += (has ? "<color=#7CFC7C>[x]</color> " : "[ ] ") + (has ? ItemDatabase.Get(RequiredItems[i]).displayName : "Hidden item") + "\n";
        }
        for (int i = 0; i < PuzzleIds.Length; i++)
        {
            bool ok = solved.Contains(PuzzleIds[i]);
            text += (ok ? "<color=#7CFC7C>[x]</color> " : "[ ] ") + "Puzzle: " + PuzzleNames[i] + "\n";
        }
        if (ExitUnlocked) text += "\n<color=#FFD24A>The exit door is open!</color>";
        GameHUD.Instance.SetObjective(text);
    }

    public bool ExitUnlocked => ItemCount == 4 && solved.Count == 4;

    public void OnItemCollected(string id)
    {
        found.Add(id);
        RefreshIndicators();
        CheckExit();
    }

    public void SolvePuzzle(string id, string message)
    {
        if (!solved.Add(id)) return;
        GameManager.Instance.PlaySfx("solved");
        GameHUD.Instance.Toast("Puzzle solved! (" + solved.Count + "/4)\n<size=28>" + message + "</size>", 5f);
        RefreshIndicators();
        FindAnyObjectByType<LolaEnemy>()?.ReactToProgress(solved.Count);
        CheckExit();
    }

    void CheckExit()
    {
        if (ExitUnlocked && exitDoor != null && !exitDoor.IsOpen)
            StartCoroutine(OpenExitSoon());
    }

    IEnumerator OpenExitSoon()
    {
        yield return new WaitForSeconds(1.5f);
        GameHUD.Instance.Toast("You hear the exit door creak open under the balcony!", 5f);
        exitDoor.Open();
    }

    void RefreshIndicators()
    {
        for (int i = 0; i < 4; i++)
        {
            SetLight(puzzleLights[i], solved.Contains(PuzzleIds[i]), new Color(0.2f, 1f, 0.3f));
            SetLight(itemLights[i], found.Contains(RequiredItems[i]), new Color(1f, 0.8f, 0.2f));
        }
    }

    static void SetLight(Renderer r, bool on, Color onColor)
    {
        if (r == null) return;
        Color c = on ? onColor : new Color(0.25f, 0.05f, 0.05f);
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", c);
        mpb.SetColor("_EmissionColor", on ? onColor * 3f : Color.black);
        r.SetPropertyBlock(mpb);
    }

    // Called by the trigger behind the open exit door.
    public void Escape()
    {
        if (finished) return;
        finished = true;
        GameManager.Instance.UnlockLevel2();
        GameHUD.Instance.Toast("You escaped the lodge!", 3f);
        GameManager.Instance.LoadScene(GameManager.Level2Scene);
    }

    // Lola caught the player: lose time and go back to the start.
    public void PlayerCaught(string taunt)
    {
        if (finished) return;
        timeLeft = Mathf.Max(1f, timeLeft - 30f);
        GameManager.Instance.PlaySfx("wrong");
        GameHUD.Instance.Toast("Lola caught you! -30 seconds\n<size=28><i>\"" + taunt + "\"</i></size>", 6f);
        if (player != null && playerStart != null)
            player.Teleport(playerStart.position, playerStart.rotation);
    }

    IEnumerator TimeUp()
    {
        finished = true;
        GameHUD.Instance.SetTimer("00:00", Color.red);
        GameHUD.Instance.Toast("TIME'S UP!\nAll progress has been reset to factory defaults.", 4f);
        GameManager.Instance.PlaySfx("wrong");
        if (player != null) player.Frozen = true;
        GameManager.Instance.ResetToFactoryDefaults();
        yield return new WaitForSeconds(3.5f);
        GameManager.Instance.LoadScene(GameManager.MenuScene);
    }
}
