using UnityEngine;
using UnityEngine.AI;

// Feeds the NavMeshAgent's speed into the Animator "Speed" parameter
// (blend tree: 0 = Idle, 1.5 = Walk, 4 = Run).
public class LocomotionAnimator : MonoBehaviour
{
    public NavMeshAgent agent;
    public Animator animator;
    public float damping = 0.15f;

    static readonly int SpeedHash = Animator.StringToHash("Speed");

    void Update()
    {
        if (agent == null || animator == null) return;
        float speed = agent.enabled ? agent.velocity.magnitude : 0f;
        animator.SetFloat(SpeedHash, speed, damping, Time.deltaTime);
    }
}
