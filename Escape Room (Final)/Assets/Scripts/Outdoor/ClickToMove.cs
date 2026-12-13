using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Remy: left-click on the ground to walk there with the NavMeshAgent.
// Clicking an OutdoorInteractable walks to it and uses it on arrival.
[RequireComponent(typeof(NavMeshAgent))]
public class ClickToMove : MonoBehaviour
{
    public Camera cam;
    public Transform clickMarker;
    public LayerMask clickMask = ~0;

    NavMeshAgent agent;
    OutdoorInteractable pendingTarget;

    public bool InputEnabled { get; set; } = true;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    void Start()
    {
        if (clickMarker) clickMarker.gameObject.SetActive(false);
    }

    void Update()
    {
        GameHUD hud = GameHUD.Instance;
        Mouse mouse = Mouse.current;

        if (InputEnabled && mouse != null && mouse.leftButton.wasPressedThisFrame
            && (hud == null || !hud.ModalOpen)
            && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
        {
            HandleClick(mouse.position.ReadValue());
        }

        // Hover label
        if (hud != null && mouse != null && InputEnabled)
        {
            Ray r = cam.ScreenPointToRay(mouse.position.ReadValue());
            OutdoorInteractable hover = null;
            if (Physics.Raycast(r, out RaycastHit h, 500f, clickMask, QueryTriggerInteraction.Collide))
                hover = h.collider.GetComponentInParent<OutdoorInteractable>();
            string label = hover != null ? hover.Label : null;   // labels are fixed strings
            if (label != lastLabel)
            {
                lastLabel = label;
                hud.SetPrompt(label != null ? "Click: " + label : "");
            }
        }

        if (pendingTarget != null)
        {
            Vector3 d = pendingTarget.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude <= pendingTarget.interactRange)
            {
                agent.ResetPath();
                OutdoorInteractable t = pendingTarget;
                pendingTarget = null;
                transform.rotation = Quaternion.LookRotation(d.normalized);
                t.Interact();
            }
        }

        if (clickMarker && clickMarker.gameObject.activeSelf && !agent.pathPending && agent.remainingDistance < 0.3f)
            clickMarker.gameObject.SetActive(false);
    }

    string lastLabel;

    void HandleClick(Vector2 screenPos)
    {
        Ray ray = cam.ScreenPointToRay(screenPos);
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, clickMask, QueryTriggerInteraction.Collide))
            return;

        OutdoorInteractable target = hit.collider.GetComponentInParent<OutdoorInteractable>();
        Vector3 point = target != null ? target.transform.position : hit.point;
        pendingTarget = target;

        if (NavMesh.SamplePosition(point, out NavMeshHit navHit, target != null ? 4f : 2f, NavMesh.AllAreas))
        {
            agent.SetDestination(navHit.position);
            if (clickMarker)
            {
                clickMarker.position = navHit.position + Vector3.up * 0.05f;
                clickMarker.gameObject.SetActive(true);
            }
        }
        else if (target == null)
        {
            GameHUD.Instance?.Toast("Remy can't walk there.", 1.5f);
        }
    }

    public void Stop()
    {
        pendingTarget = null;
        if (agent.isOnNavMesh) agent.ResetPath();
        if (clickMarker) clickMarker.gameObject.SetActive(false);
    }

    public void WarpTo(Vector3 position)
    {
        Stop();
        agent.Warp(position);
    }
}
