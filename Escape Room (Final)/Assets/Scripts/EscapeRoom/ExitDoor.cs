using System.Collections;
using UnityEngine;

// The locked exit. Swings open on its hinge once the room is solved.
public class ExitDoor : Interactable
{
    public Transform hinge;          // the door rotates around this
    public float openAngle = -100f;
    public float openTime = 2.2f;
    public Collider blocker;         // solid collider removed when open

    public bool IsOpen { get; private set; }

    public override string Prompt => IsOpen ? "The door is open" : "Exit door (locked)";

    public override void Interact()
    {
        if (IsOpen) return;
        EscapeRoomManager m = EscapeRoomManager.Instance;
        GM.PlaySfx("wrong", 0.5f);
        HUD.Toast($"The exit is locked tight.\nItems found: {m.ItemCount}/4    Puzzles solved: {m.SolvedCount}/4\n<size=26>The lights on the door frame show your progress.</size>");
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        StartCoroutine(OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        GM.PlaySfx("door_open");
        Quaternion start = hinge.localRotation;
        Quaternion end = start * Quaternion.Euler(0f, openAngle, 0f);
        for (float t = 0; t < 1f; t += Time.deltaTime / openTime)
        {
            hinge.localRotation = Quaternion.Slerp(start, end, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        hinge.localRotation = end;
        if (blocker != null) blocker.enabled = false;
    }
}
