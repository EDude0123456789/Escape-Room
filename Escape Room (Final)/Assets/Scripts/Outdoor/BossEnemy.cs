using UnityEngine;
using UnityEngine.AI;

// The Boss guards the mountain maze. Same detection rules as Lola / EnemyAI:
// horizontal (XZ) range only, NavMesh pathing, stopping distance.
// He patrols his waypoints and chases Remy when he gets close.
// If he catches Remy, Remy is sent back to the maze entrance.
[RequireComponent(typeof(NavMeshAgent))]
public class BossEnemy : MonoBehaviour
{
    public Transform player;
    public Transform playerRespawn;
    public Transform[] patrolPoints;

    public float chaseRange = 12f;
    public float loseRange = 18f;
    public float catchDistance = 1.5f;
    public float patrolSpeed = 2f;
    public float chaseSpeed = 3.2f;
    public float restTime = 4f;

    NavMeshAgent agent;
    int patrolIndex;
    bool chasing;
    float restTimer;
    float repath;

    public bool Active { get; set; } = true;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        NextPatrol();
    }

    void Update()
    {
        if (!Active || player == null || !agent.isOnNavMesh) return;

        // Hold still while a menu, note or puzzle panel is open.
        bool menuOpen = GameHUD.Instance != null && GameHUD.Instance.ModalOpen;
        if (agent.isOnNavMesh && agent.isStopped != menuOpen)
        {
            agent.isStopped = menuOpen;
            if (menuOpen) agent.velocity = Vector3.zero;
        }
        if (menuOpen) return;

        if (restTimer > 0f) { restTimer -= Time.deltaTime; return; }

        Vector3 to = player.position - transform.position;
        to.y = 0f;
        float dist = to.magnitude;

        if (dist <= catchDistance)
        {
            Catch();
            return;
        }

        if (!chasing && dist <= chaseRange)
        {
            chasing = true;
            GameHUD.Instance?.Toast("The Boss spotted Remy! Run!", 2f);
        }
        else if (chasing && dist > loseRange)
        {
            chasing = false;
            NextPatrol();
        }

        if (chasing)
        {
            agent.speed = chaseSpeed;
            repath -= Time.deltaTime;
            if (repath <= 0f)
            {
                repath = 0.25f;
                agent.SetDestination(player.position);
            }
        }
        else
        {
            agent.speed = patrolSpeed;
            if (!agent.pathPending && agent.remainingDistance < 0.6f)
                NextPatrol();
        }
    }

    void NextPatrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        agent.SetDestination(patrolPoints[patrolIndex].position);
        patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
    }

    void Catch()
    {
        chasing = false;
        restTimer = restTime;
        agent.ResetPath();
        GameManager.Instance.PlaySfx("wrong");
        GameHUD.Instance?.Toast("The Boss caught Remy and marched him back to the maze entrance!", 3.5f);
        OutdoorManager.Instance?.DropChair(player.position, player.rotation);
        ClickToMove ctm = player.GetComponent<ClickToMove>();
        if (ctm != null && playerRespawn != null)
            ctm.WarpTo(playerRespawn.position);
        NextPatrol();
    }

    public void Freeze()
    {
        Active = false;
        if (agent.isOnNavMesh) agent.ResetPath();
    }
}
