using System.Collections;
using UnityEngine;

// Level 2 rules: objective text, firewood, furnace -> smoke -> Timeline ending.
public class OutdoorManager : MonoBehaviour
{
    public static OutdoorManager Instance { get; private set; }
    public const int FirewoodNeeded = 3;

    public ParticleSystem smokestackSmoke;
    public AudioSource smokeAudio;
    public EndingController ending;
    public FirewoodPickup[] firewood;

    bool furnaceStarted;

    [Tooltip("TESTING ONLY: puts a chair to pick up right next to Remy at the start of the maze (if he isn't carrying one). Untick to remove it.")]
    public bool testChairAtStart = false;

    [Tooltip("TESTING ONLY: starts Remy beside the furnace at the smokestack, with all 3 firewood (and the test chair) laid out next to him. Untick to remove it.")]
    public bool testStartAtSmokestack = false;

    // Set by the automated playtest to try the shortcuts without changing the scene.
    public static bool ForceTestShortcuts;

    [Tooltip("Inactive chair (with ChairPickup) copied when Remy drops the chair.")]
    public GameObject chairTemplate;

    // The Boss caught Remy: the chair (if carried) stays where he was caught.
    public void DropChair(Vector3 position, Quaternion rotation)
    {
        GameManager gm = GameManager.Instance;
        if (!gm.HasItem(ItemDatabase.Chair) || chairTemplate == null) return;
        gm.RemoveItem(ItemDatabase.Chair);
        GameObject c = Instantiate(chairTemplate, position, rotation);
        c.name = "DroppedChair";
        c.SetActive(true);
    }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (smokestackSmoke) smokestackSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // The maze always starts with the Fire Poker (also after restarting
        // the game and continuing at Level 2).
        if (!GameManager.Instance.HasItem(ItemDatabase.Poker))
            GameManager.Instance.AddItem(ItemDatabase.Poker, false);

        ClickToMove remy = FindAnyObjectByType<ClickToMove>();
        Vector3 chairSpot = remy != null ? remy.transform.position + remy.transform.forward * 3f : Vector3.zero;
        FurnaceObjective furnace = FindAnyObjectByType<FurnaceObjective>();
        if ((testStartAtSmokestack || ForceTestShortcuts) && remy != null && furnace != null)
        {
            Transform f = furnace.transform;
            Vector3 away = f.forward; away.y = 0f; away.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, away);
            Vector3 spot = OnGround(f.position + away * 3f);
            remy.WarpTo(spot);
            remy.transform.rotation = Quaternion.LookRotation(-away, Vector3.up);
            Vector3[] woodSpots = { spot + side * 2f, spot - side * 2f, spot + away * 2.5f };
            int carried = GameManager.Instance.CountItem(ItemDatabase.Firewood);
            for (int i = carried; i < firewood.Length && i - carried < woodSpots.Length; i++)
            {
                if (!firewood[i]) continue;
                Transform w = firewood[i].transform;
                float lift = w.position.y - OnGround(w.position).y;
                w.position = OnGround(woodSpots[i - carried]) + Vector3.up * lift;
            }
            chairSpot = OnGround(spot + away * 2.2f + side * 2.6f);
            Debug.Log("[Test] testStartAtSmokestack: Remy starts at the furnace");
        }

        if ((testChairAtStart || ForceTestShortcuts) && chairTemplate != null && remy != null && !GameManager.Instance.HasItem(ItemDatabase.Chair))
        {
            Vector3 face = remy.transform.position - chairSpot; face.y = 0f;
            GameObject test = Instantiate(chairTemplate, chairSpot, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward));
            test.name = "TestChair (testChairAtStart)";
            test.SetActive(true);
        }

        // Firewood already in the saved inventory isn't placed again.
        int have = GameManager.Instance.CountItem(ItemDatabase.Firewood);
        for (int i = 0; i < firewood.Length && i < have; i++)
            if (firewood[i]) Destroy(firewood[i].gameObject);

        GameHUD.Instance.SetTimer("", Color.white);
        GameHUD.Instance.Toast("You escaped into the mountains!\nFind 3 bundles of firewood, then fire up the furnace at the old factory\nso the smoke signal brings help. Avoid The Boss!", 7f);
    }

    void Update()
    {
        if (ending != null && ending.Played) return;   // keep the screen clear during the ending
        int wood = Mathf.Min(GameManager.Instance.CountItem(ItemDatabase.Firewood), FirewoodNeeded);
        int state = wood * 2 + (furnaceStarted ? 1 : 0);
        if (state == shownObjective) return;   // rebuild the text only when it changes
        shownObjective = state;
        string text = "<b>SEND A SMOKE SIGNAL</b>\n";
        text += Check(furnaceStarted || wood >= FirewoodNeeded) + "Collect firewood (" + (furnaceStarted ? FirewoodNeeded : wood) + "/" + FirewoodNeeded + ")\n";
        text += Check(furnaceStarted) + "Stoke the factory furnace with a tool\n";
        text += Check(furnaceStarted) + "Smoke from the smokestack\n";
        text += "\n<size=20>Follow the smokestack. The minimap (top right) shows the maze.\nYellow = firewood, red = The Boss, orange = factory.</size>";
        GameHUD.Instance.SetObjective(text);
    }

    int shownObjective = -1;

    static Vector3 OnGround(Vector3 p)
    {
        return UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 4f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : p;
    }

    static string Check(bool ok) => ok ? "<color=#7CFC7C>[x]</color> " : "[ ] ";

    public void FurnaceStarted()
    {
        if (furnaceStarted) return;
        furnaceStarted = true;
        StartCoroutine(SmokeThenEnding());
    }

    IEnumerator SmokeThenEnding()
    {
        GameHUD.Instance.Toast("The furnace roars to life! Smoke billows from the smokestack!", 3f);
        if (smokestackSmoke) smokestackSmoke.Play();
        if (smokeAudio) smokeAudio.Play();
        yield return new WaitForSeconds(2.5f);
        ending.Play();
    }
}
