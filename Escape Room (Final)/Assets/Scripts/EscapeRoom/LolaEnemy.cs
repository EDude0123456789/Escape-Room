using UnityEngine;
using UnityEngine.AI;

// Lola, the lodge's caretaker, replaces the X Bot enemy from the
// Character Animation project. She uses the same rules as that EnemyAI:
//  - range is measured on the floor plane (XZ), but she must actually SEE the
//    player: walls, floors and furniture block her line of sight
//  - once she has spotted the player she chases along a NavMesh path (stairs
//    and balcony included, never off a ledge), and gives up only after 3 s in
//    a row with no direct path (no straight walk without turning around something)
//  - she stops at a stopping distance from the player
// Here a NavMeshAgent walks the path. When not chasing she patrols.
// If she catches the player, the player loses 30 seconds, goes back
// to the start and hears a taunt that doubles as a hint.
[RequireComponent(typeof(NavMeshAgent))]
public class LolaEnemy : MonoBehaviour
{
    public Transform player;
    public Transform[] patrolPoints;

    [Header("Detection")]
    public float chaseRange = 7f;
    public float catchDistance = 1.3f;
    public float catchHeight = 1.8f;
    [Tooltip("Height of Lola's eyes above her feet.")]
    public float eyeHeight = 1.9f;
    [Tooltip("Seconds in a row without a direct (straight, unobstructed walking) path before she loses the player.")]
    public float loseTime = 3f;
    [Tooltip("After losing the player, seconds during which merely seeing them is not enough to restart the chase; she needs a direct path.")]
    public float lostCooldown = 6f;

    [Header("Speeds")]
    public float patrolSpeed = 1.3f;
    public float chaseSpeed = 2.9f;
    public float repathInterval = 0.25f;

    [Header("Timing")]
    [Tooltip("Lola naps for this long when the level starts.")]
    public float startDelay = 15f;
    public float restTime = 6f;

    NavMeshAgent agent;
    Vector3 home;
    int patrolIndex;
    float repathTimer;
    float restTimer;
    int tauntIndex;
    bool chasing;
    float noDirectTimer;
    float cooldownTimer;

    public bool Chasing => chasing;

    bool held;
    float stunTimer;
    public bool Stunned => stunTimer > 0f;
    public bool Held => held;

    // AJ is coming for her: freeze in place (she stays standing).
    public void Hold(bool on)
    {
        held = on;
        if (on && agent != null && agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
    }

    // Knocked out by AJ: lies on the floor for the given time.
    public void Stun(float seconds)
    {
        held = false;
        stunTimer = seconds;
        chasing = false;
        CancelInvoke(nameof(WakeUp));
        restTimer = 0f;
        if (agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
        GetComponent<Animator>().CrossFadeInFixedTime("Laying", 0.2f);
        StartCoroutine(SettleOnFloor());
    }

    // The lying-down animation keeps her root at standing height, so she
    // floats. Once she is down, lower her until her body rests on the floor.
    float baseOffsetBefore;
    public float FloorGap { get; private set; }

    System.Collections.IEnumerator SettleOnFloor()
    {
        baseOffsetBefore = agent.baseOffset;
        yield return new WaitForSeconds(0.6f);       // cross-fade into the lying pose
        Animator a = GetComponent<Animator>();
        float lowest = float.MaxValue;
        foreach (HumanBodyBones b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg })
        {
            Transform t = a.GetBoneTransform(b);
            if (t != null) lowest = Mathf.Min(lowest, t.position.y);
        }
        if (lowest == float.MaxValue || stunTimer <= 0f) yield break;
        float floor = agent.nextPosition.y - agent.baseOffset * transform.lossyScale.y;
        RaycastHit hit = default;
        if (Physics.Raycast(new Vector3(transform.position.x, lowest + 0.5f, transform.position.z), Vector3.down, out hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            floor = hit.point.y;
        float bodyHalfThickness = 0.13f * transform.lossyScale.y;   // hips/chest sit this far above the floor
        FloorGap = lowest - (floor + bodyHalfThickness);
        if (FloorGap > 0.02f)
            agent.baseOffset = baseOffsetBefore - FloorGap / transform.lossyScale.y;
    }

    void Recover()
    {
        stunTimer = 0f;
        agent.baseOffset = baseOffsetBefore;
        GetComponent<Animator>().CrossFadeInFixedTime("Locomotion", 0.4f);
        if (agent.isOnNavMesh) agent.isStopped = false;
        restTimer = 1.5f;
        GameHUD.Instance?.Toast("Lola staggers back to her feet...", 2.5f);
        GoToNextPatrolPoint();
    }

    static readonly string[] Taunts =
    {
        "Light makes everything clearer, dearie. My reading lamp hasn't had a bulb in years.",
        "I always sit by the fire to count my blessings... and my chairs.",
        "Grandma's stew? She lit the burners by looking around the room, not at the stove.",
        "Each fuse shares its spark with its neighbours. Flip the corners and the middle, I always say.",
        "Three steps back. Always three steps back, like the letters on my wall.",
        "Things fall behind broken railings and get kicked under the stairs. I never clean up.",
    };

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        home = transform.position;
        agent.speed = patrolSpeed;
        restTimer = startDelay;
        Invoke(nameof(WakeUp), startDelay);
    }

    void WakeUp()
    {
        GameHUD.Instance?.Toast("Footsteps creak across the floorboards... Lola is awake!", 3f);
        GoToNextPatrolPoint();
    }

    void Update()
    {
        if (player == null || !agent.isOnNavMesh) return;

        // Held by AJ (he is running at her) or knocked out by his bat.
        if (held || stunTimer > 0f)
        {
            if (!agent.isStopped) { agent.isStopped = true; agent.velocity = Vector3.zero; }
            bool paused = GameHUD.Instance != null && GameHUD.Instance.ModalOpen;
            if (stunTimer > 0f && !paused)
            {
                stunTimer -= Time.deltaTime;
                if (stunTimer <= 0f) Recover();
            }
            return;
        }

        // Hold still while a menu, note or puzzle panel is open.
        bool menuOpen = GameHUD.Instance != null && GameHUD.Instance.ModalOpen;
        if (agent.isOnNavMesh && agent.isStopped != menuOpen)
        {
            agent.isStopped = menuOpen;
            if (menuOpen) agent.velocity = Vector3.zero;
        }
        if (menuOpen) return;


        if (restTimer > 0f)
        {
            restTimer -= Time.deltaTime;
            return;
        }

        Vector3 toPlayer = player.position - transform.position;
        float height = Mathf.Abs(toPlayer.y);
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;

        bool sees = distance <= chaseRange && CanSee(player);
        bool direct = HasDirectPath(player.position);

        if ((sees || direct) && distance <= catchDistance && height <= catchHeight)
        {
            Catch();
            return;
        }

        // Spotting the player starts a chase. During a chase she keeps
        // following the player; she only gives up after loseTime seconds in a
        // row without a direct path (one she could walk in a straight line,
        // without going around a corner, table, chair or railing).
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
        // Right after losing the player, seeing them over a table is not enough:
        // she only picks the chase back up if she can walk straight at them.
        bool spotted = sees && (cooldownTimer <= 0f || direct);
        if (!chasing && spotted)
        {
            chasing = true;
            noDirectTimer = 0f;
        }
        if (chasing)
        {
            noDirectTimer = direct ? 0f : noDirectTimer + Time.deltaTime;
            if (noDirectTimer >= loseTime)
            {
                chasing = false;
                cooldownTimer = lostCooldown;
                GameHUD.Instance?.Toast("Lola lost track of you.", 2f);
                GoToNextPatrolPoint();
            }
        }

        if (chasing)
        {
            agent.speed = chaseSpeed;
            agent.stoppingDistance = catchDistance * 0.6f;
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                if (NavMesh.SamplePosition(player.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    agent.SetDestination(hit.position);
            }
        }
        else
        {
            agent.speed = patrolSpeed;
            agent.stoppingDistance = 0.2f;
            if (!agent.pathPending && agent.remainingDistance < 0.5f)
                GoToNextPatrolPoint();
        }
    }

    // True if a straight line from Lola's eyes reaches the player's chest or
    // head without passing through a wall, floor or piece of furniture.
    public bool CanSee(Transform target)
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        return Clear(eye, target, target.position + Vector3.up * 1.3f)
            || Clear(eye, target, target.position + Vector3.up * 2.4f);
    }

    // True if Lola could walk to the target in a straight line on the NavMesh,
    // i.e. without turning around any corner or obstacle. Stairs count when
    // she is lined up with them.
    public bool HasDirectPath(Vector3 target)
    {
        if (!NavMesh.SamplePosition(target, out NavMeshHit to, 1.5f, NavMesh.AllAreas)) return false;
        Vector3 from = agent.nextPosition;
        if (NavMesh.Raycast(from, to.position, out NavMeshHit hit, NavMesh.AllAreas)) return false;
        // The ray runs along the floor it starts on; make sure it really
        // arrived at the target's floor (not the floor below the balcony).
        return Mathf.Abs(hit.position.y - to.position.y) < 0.6f;
    }

    // Reused every frame so the sight check makes no garbage (garbage
    // collection pauses showed up as lag spikes in the web build).
    static readonly RaycastHit[] sightHits = new RaycastHit[32];

    bool Clear(Vector3 from, Transform target, Vector3 to)
    {
        int n = Physics.RaycastNonAlloc(from, to - from, sightHits, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = sightHits[i].collider.transform;
            if (t.IsChildOf(target) || t.IsChildOf(transform)) continue;
            return false;
        }
        return true;
    }

    void GoToNextPatrolPoint()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            agent.SetDestination(home);
            return;
        }
        agent.SetDestination(patrolPoints[patrolIndex].position);
        patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
    }

    void Catch()
    {
        string taunt = Taunts[tauntIndex % Taunts.Length];
        tauntIndex++;
        EscapeRoomManager.Instance?.PlayerCaught(taunt);
        agent.Warp(home);
        restTimer = restTime;
        chasing = false;
        GoToNextPatrolPoint();
    }

    // Lola reacts when the player solves puzzles: she gets faster and angrier.
    public void ReactToProgress(int solvedCount)
    {
        chaseSpeed += 0.2f;
        chaseRange += 0.5f;
        string[] lines =
        {
            "Lola shrieks from somewhere in the lodge: \"Who's touching my things?!\"",
            "Lola: \"Two puzzles?! You won't leave so easily!\"",
            "Lola: \"Stay away from my exit door!\"",
            "Lola wails: \"Fine! Go! But mind The Boss out in the mountains...\"",
        };
        pendingLine = lines[Mathf.Clamp(solvedCount - 1, 0, 3)];
        Invoke(nameof(SayPendingLine), 5.5f);
    }

    string pendingLine;

    void SayPendingLine()
    {
        GameHUD.Instance?.Toast(pendingLine, 4f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        const int seg = 48;
        Vector3 c = transform.position;
        Vector3 prev = c + new Vector3(chaseRange, 0, 0);
        for (int i = 1; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            Vector3 next = c + new Vector3(Mathf.Cos(a) * chaseRange, 0, Mathf.Sin(a) * chaseRange);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
