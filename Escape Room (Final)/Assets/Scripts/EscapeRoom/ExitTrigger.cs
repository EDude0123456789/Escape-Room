using UnityEngine;

// Behind the exit door. Walking through it loads the outdoor level.
public class ExitTrigger : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<FirstPersonController>() == null) return;
        EscapeRoomManager m = EscapeRoomManager.Instance;
        if (m != null && m.ExitUnlocked && m.exitDoor.IsOpen)
            m.Escape();
    }
}
