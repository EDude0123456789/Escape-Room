using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Finds the Interactable the player is looking at and calls Interact() on E
// or left-click. Aiming is forgiving: a direct hit wins, otherwise the
// closest-to-centre Interactable inside a small cone (and not hidden behind
// a wall) is used, so small items don't need pixel-perfect aim.
public class PlayerInteractor : MonoBehaviour
{
    public Camera cam;
    public float range = 4.5f;
    [Tooltip("Half-angle in degrees of the aim-assist cone.")]
    public float assistAngle = 14f;

    static readonly Collider[] overlap = new Collider[64];
    static readonly HashSet<Interactable> checkedSet = new HashSet<Interactable>();

    // The prompt text is only rebuilt when the target changes, a few times a
    // second for live text (like AJ's cooldown), or right after an interaction.
    Interactable promptTarget;
    string promptRaw;
    float nextPromptRefresh;

    void Update()
    {
        GameHUD hud = GameHUD.Instance;
        if (hud == null) return;

        if (hud.CursorFree)
        {
            SetPrompt(null);
            return;
        }

        Interactable target = FindTarget();
        SetPrompt(target);

        bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                       || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        if (target != null && pressed)
        {
            target.Interact();
            promptTarget = null;   // its prompt may have changed
        }
    }

    void SetPrompt(Interactable target)
    {
        if (target == promptTarget && Time.unscaledTime < nextPromptRefresh) return;
        promptTarget = target;
        nextPromptRefresh = Time.unscaledTime + 0.2f;
        string raw = target != null ? target.Prompt : null;
        if (raw == promptRaw && target != null) return;
        promptRaw = raw;
        GameHUD.Instance.SetPrompt(!string.IsNullOrEmpty(raw) ? "[E] " + raw : "");
    }

    Interactable FindTarget()
    {
        Vector3 eye = cam.transform.position;
        Vector3 fwd = cam.transform.forward;

        // 1) Direct hit. The camera sits near the top of the player's own
        // capsule, so the player's colliders are skipped.
        if (FirstHit(eye, fwd, range, QueryTriggerInteraction.Collide, out RaycastHit hit))
        {
            Interactable direct = hit.collider.GetComponentInParent<Interactable>();
            if (direct != null && direct.CanInteract) return direct;
        }

        // 2) Aim assist: best Interactable inside the cone with a clear line of sight.
        int n = Physics.OverlapSphereNonAlloc(eye, range, overlap, ~0, QueryTriggerInteraction.Collide);
        Interactable best = null;
        float bestAngle = assistAngle;
        checkedSet.Clear();
        for (int i = 0; i < n; i++)
        {
            Collider c = overlap[i];
            Interactable it = c.GetComponentInParent<Interactable>();
            if (it == null || !it.CanInteract || !it.AimAssist || !checkedSet.Add(it)) continue;

            Vector3 point = c.bounds.center;
            Vector3 to = point - eye;
            float dist = to.magnitude;
            if (dist > range || dist < 0.01f) continue;
            float angle = Vector3.Angle(fwd, to);
            if (angle >= bestAngle) continue;
            if (!Visible(eye, to / dist, dist, it)) continue;
            best = it;
            bestAngle = angle;
        }
        return best;
    }

    static readonly RaycastHit[] hitBuffer = new RaycastHit[32];

    // Nearest hit along the ray that isn't the player.
    bool FirstHit(Vector3 origin, Vector3 dir, float dist, QueryTriggerInteraction triggers, out RaycastHit best)
    {
        best = default;
        int n = Physics.RaycastNonAlloc(origin, dir, hitBuffer, dist, ~0, triggers);
        float bestDist = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            if (hitBuffer[i].collider.transform.IsChildOf(transform.root)) continue;
            if (hitBuffer[i].distance < bestDist) { bestDist = hitBuffer[i].distance; best = hitBuffer[i]; }
        }
        return bestDist < float.MaxValue;
    }

    // True if nothing solid that isn't part of the target sits between the eye and it.
    bool Visible(Vector3 eye, Vector3 dir, float dist, Interactable target)
    {
        if (FirstHit(eye, dir, dist - 0.05f, QueryTriggerInteraction.Ignore, out RaycastHit hit))
        {
            Interactable owner = hit.collider.GetComponentInParent<Interactable>();
            if (owner == target) return true;
            if (hit.collider.GetComponentInParent<CharacterController>() != null) return true;
            return false;
        }
        return true;
    }
}
