using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

// AJ, a friendly helper who is only in the lodge. Talk to him (E) and he
// either gives a hint for your next step or knocks Lola over for 10 seconds
// by throwing a cream pie in her face. Either way he needs 60 seconds before helping again.
// He plays the Talking animation while the conversation is open, and Lola
// holds still during it like she does for notes.
[RequireComponent(typeof(NavMeshAgent))]
public class AJHelper : Interactable
{
    public LolaEnemy lola;
    public GameObject pie;               // shown only while he goes after Lola
    public float cooldownSeconds = 60f;
    public float stunSeconds = 10f;
    public float runSpeed = 3.6f;
    [Tooltip("Fraction of the Throw animation at which the pie leaves his hand.")]
    public float releaseFraction = 0.42f;
    [Tooltip("He throws from about this far away (needs a clear line to Lola).")]
    public float throwRange = 4.5f;
    public float pieSpeed = 7f;

    NavMeshAgent agent;
    Animator animator;
    Vector3 home;
    Quaternion homeRotation;
    float cooldown;
    bool busy;
    bool talking;

    public float Cooldown => cooldown;
    public bool Busy => busy;

    public override string Prompt =>
        busy ? "AJ is busy" :
        cooldown > 0f ? "Talk to AJ (needs " + Mathf.CeilToInt(cooldown) + "s)" : "Talk to AJ";

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        home = transform.position;
        homeRotation = transform.rotation;
        AttachPie();
        if (pie) pie.SetActive(false);
    }

    Transform hand;
    Vector3 pieHandScale;

    void AttachPie()
    {
        if (pie == null || animator == null) return;
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (hand == null) return;
        Vector3 worldScale = pie.transform.lossyScale;
        pie.transform.SetParent(hand, false);
        pie.transform.localPosition = pieLocalPosition;
        pie.transform.localRotation = Quaternion.Euler(pieLocalEuler);
        Vector3 hs = hand.lossyScale;
        pieHandScale = new Vector3(worldScale.x / hs.x, worldScale.y / hs.y, worldScale.z / hs.z);
        pie.transform.localScale = pieHandScale;
    }

    [Header("Pie grip (relative to the right hand bone)")]
    public Vector3 pieLocalPosition = new Vector3(0f, 0.12f, 0.04f);
    public Vector3 pieLocalEuler = new Vector3(0f, 0f, 90f);

    void Update()
    {
        // Counts down like the lodge timer, also while a menu or note is open.
        if (cooldown > 0f) cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);

        // Face the player while talking.
        if (talking && Camera.main != null)
        {
            Vector3 to = Camera.main.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 8f * Time.unscaledDeltaTime);
        }
    }

    public override void Interact()
    {
        if (busy)
        {
            HUD.Toast("AJ is busy dealing with Lola!");
            return;
        }
        StartTalking();
        if (cooldown > 0f)
        {
            ShowLines("\"Whew... I need a minute to catch my breath. Come back in " + Mathf.CeilToInt(cooldown) + " seconds, okay?\"");
            return;
        }

        RectTransform c = HUD.OpenModal("AJ", new Vector2(900, 620), StopTalking);
        Text t = UIFactory.Label("Line", c,
            "\"Hey! Lola locked me in here too. I can help you out, but only once in a while.\nWhat do you need?\"",
            32, TextAnchor.UpperCenter, new Color(0.15f, 0.1f, 0.05f));
        t.rectTransform.offsetMin = new Vector2(40, 300);
        t.rectTransform.offsetMax = new Vector2(-40, -20);
        t.fontStyle = FontStyle.Italic;
        UIFactory.Button("Hint", c, "Give me a hint", new Vector2(0.5f, 0f), new Vector2(0, 250), new Vector2(460, 70), ChooseHint, 30);
        UIFactory.Button("Stun", c, "Knock Lola out (" + Mathf.RoundToInt(stunSeconds) + "s)", new Vector2(0.5f, 0f), new Vector2(0, 160), new Vector2(460, 70), ChooseStun, 30);
        UIFactory.Button("Leave", c, "Never mind", new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(300, 64), HUD.CloseModal, 28);
    }

    void ShowLines(string line)
    {
        RectTransform c = HUD.OpenModal("AJ", new Vector2(900, 520), StopTalking);
        Text t = UIFactory.Label("Line", c, line, 32, TextAnchor.UpperCenter, new Color(0.15f, 0.1f, 0.05f));
        t.rectTransform.offsetMin = new Vector2(40, 110);
        t.rectTransform.offsetMax = new Vector2(-40, -20);
        t.fontStyle = FontStyle.Italic;
        UIFactory.Button("Close", c, "Thanks, AJ", new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(260, 64), HUD.CloseModal);
    }

    void StartTalking()
    {
        talking = true;
        if (agent.isOnNavMesh) agent.ResetPath();
        animator.CrossFadeInFixedTime("Talking", 0.25f);
    }

    void StopTalking()
    {
        talking = false;
        if (!busy) animator.CrossFadeInFixedTime("Locomotion", 0.3f);
    }

    // ---------- Hint ----------

    public void ChooseHint()
    {
        cooldown = cooldownSeconds;
        ShowLines(NextHint());
    }

    public string NextHint()
    {
        EscapeRoomManager m = EscapeRoomManager.Instance;
        GameManager gm = GameManager.Instance;
        if (m == null) return "\"Keep looking around!\"";

        if (m.ExitUnlocked)
            return gm.HasItem(ItemDatabase.Chair)
                ? "\"The door's open, go! ...and I guess you're bringing that chair with you.\""
                : "\"The exit's open under the balcony! ...Hey, why is there a chair up there?\"";

        LampPuzzle lamp = FindAnyObjectByType<LampPuzzle>();
        HearthPuzzle hearth = FindAnyObjectByType<HearthPuzzle>();
        StovePuzzle stove = FindAnyObjectByType<StovePuzzle>();

        if (!m.IsSolved("cipher"))
        {
            if (!m.Found(ItemDatabase.Bulb)) return "\"The reading lamp by the fireplace has no bulb. I saw a spare one up on the balcony, in the far corner.\"";
            if (lamp != null && !lamp.Lit) return "\"Select the Light Bulb in your inventory, then use the reading lamp by the fireplace.\"";
            return "\"Those glowing letters were pushed forward in the alphabet. Count the armchairs facing the fire, add one for the lamp, walk each letter back that many, and try the word on the kitchen drawer.\"";
        }
        if (!m.IsSolved("hearth"))
        {
            if (!m.Found(ItemDatabase.Poker)) return "\"Lola's fire poker always ends up behind the armchairs by the fireplace.\"";
            if (hearth != null && !hearth.Uncovered) return "\"Something's buried in the ashes of the fireplace. Select the Fire Poker and stir them.\"";
            return "\"Do what the plaque says: count the dining chairs, the armchairs facing the fire, the burners on the stove and the reading lamps. That's the code for the chest on the balcony.\"";
        }
        if (!m.IsSolved("stove"))
        {
            if (!m.Found(ItemDatabase.Knob)) return "\"The stove is missing its gas knob. Look near the broken railing on the balcony.\"";
            if (stove != null && !stove.KnobAttached) return "\"Select the Stove Knob and put it on the stove.\"";
            return "\"Grandma's recipe card on the dining table tells you the order. Turn the coloured knobs to match.\"";
        }
        if (!m.Found(ItemDatabase.Key)) return "\"There's a little brass key somewhere in the kitchen. Check the counters.\"";
        return "\"The fuse box under the balcony takes the Brass Key. Every switch flips its neighbours too. Try the corners and the middle.\"";
    }

    // ---------- Stun ----------

    IEnumerator CleanPieWhenUp()
    {
        yield return new WaitForSeconds(0.5f);
        while (lola != null && lola.Stunned) yield return null;
        PieOnLola = false;
        if (pie) { pie.SetActive(false); AttachPie(); }
    }

    public bool AtHome => Flat(transform.position - home) <= 0.3f;
    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    public void ChooseStun()
    {
        cooldown = cooldownSeconds;
        HUD.CloseModal();
        if (lola != null) StartCoroutine(StunRoutine());
    }

    bool ClearShot()
    {
        Vector3 from = transform.position + Vector3.up * 1.4f;
        Vector3 to = lola.transform.position + Vector3.up * 1.2f;
        foreach (RaycastHit h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(transform) && !h.collider.transform.IsChildOf(lola.transform)) return false;
        return true;
    }

    public bool PieOnLola { get; private set; }

    IEnumerator StunRoutine()
    {
        busy = true;
        lola.Hold(true);   // she freezes where she is
        HUD.Toast("AJ grabs a cream pie and goes after Lola!", 3f);
        if (pie) { pie.SetActive(true); AttachPie(); }

        // Get within throwing range with a clear line to her.
        agent.speed = runSpeed;
        agent.stoppingDistance = 0.5f;
        float timeout = 25f;
        while (timeout > 0f)
        {
            Vector3 d = lola.transform.position - transform.position; d.y = 0f;
            if (d.magnitude <= throwRange && Mathf.Abs(lola.transform.position.y - transform.position.y) < 1.5f && ClearShot()) break;
            if (agent.isOnNavMesh && NavMesh.SamplePosition(lola.transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
            timeout -= 0.2f;
            yield return new WaitForSeconds(0.2f);
        }
        if (agent.isOnNavMesh) agent.ResetPath();
        agent.velocity = Vector3.zero;

        Vector3 face = lola.transform.position - transform.position; face.y = 0f;
        if (face.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(face);
        animator.CrossFadeInFixedTime("Throw", 0.15f);
        yield return null; yield return null;
        AnimatorStateInfo st = animator.GetNextAnimatorStateInfo(0).length > 0f ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        float clipLen = st.length > 0.1f ? st.length : 2f;
        yield return new WaitForSeconds(Mathf.Max(0.1f, clipLen * releaseFraction - 0.03f));

        // Let go: the pie flies in a little arc to her face.
        Transform head = lola.GetComponent<Animator>()?.GetBoneTransform(HumanBodyBones.Head);
        if (pie)
        {
            pie.transform.SetParent(null, true);
            Vector3 start = pie.transform.position;
            Quaternion spin = pie.transform.rotation;
            float flight = 0f;
            float dur = Mathf.Max(0.25f, Vector3.Distance(start, head ? head.position : lola.transform.position + Vector3.up * 1.6f) / pieSpeed);
            while (flight < dur)
            {
                flight += Time.deltaTime;
                float t = Mathf.Clamp01(flight / dur);
                Vector3 end = head ? head.position : lola.transform.position + Vector3.up * 1.6f;
                pie.transform.position = Vector3.Lerp(start, end, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.35f;
                pie.transform.rotation = spin * Quaternion.Euler(0f, 540f * t, 0f);
                yield return null;
            }
        }

        GameManager.Instance.PlaySfx("wrong", 0.8f);
        lola.Stun(stunSeconds);
        HUD.Toast("SPLAT! A pie to the face. Lola's down for " + Mathf.RoundToInt(stunSeconds) + " seconds!", 3.5f);
        if (pie && head)
        {
            // Stick it on her face until she gets up.
            pie.transform.SetParent(head, true);
            pie.transform.position = head.position + lola.transform.forward * 0.16f + Vector3.up * 0.06f;
            pie.transform.rotation = Quaternion.FromToRotation(Vector3.up, -lola.transform.forward);   // cream side on her face
            PieOnLola = true;
            StartCoroutine(CleanPieWhenUp());
        }
        else if (pie) pie.SetActive(false);

        yield return new WaitForSeconds(1.0f);
        animator.CrossFadeInFixedTime("Locomotion", 0.3f);

        // Walk back to his usual spot. Re-path now and then (Lola or the
        // player may be in the way); if he gets stuck, he is put back there.
        agent.speed = 2.4f;
        agent.stoppingDistance = 0.05f;
        float walkTime = 0f;
        while (Flat(transform.position - home) > 0.25f && walkTime < 30f)
        {
            if (agent.isOnNavMesh && (!agent.hasPath || walkTime % 2f < Time.deltaTime))
                agent.SetDestination(home);
            walkTime += Time.deltaTime;
            yield return null;
        }
        if (agent.isOnNavMesh) agent.ResetPath();
        if (Flat(transform.position - home) > 0.25f) { Debug.Log("[AJ] stuck on the way home, placed back at his spot"); agent.Warp(home); }
        agent.velocity = Vector3.zero;
        // Turn back to face the room like before.
        Quaternion from = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime * 3f)
        {
            transform.rotation = Quaternion.Slerp(from, homeRotation, t);
            yield return null;
        }
        transform.rotation = homeRotation;
        busy = false;
    }
}
