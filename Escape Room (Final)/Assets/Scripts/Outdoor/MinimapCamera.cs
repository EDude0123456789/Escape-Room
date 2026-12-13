using UnityEngine;

// Picture-in-picture camera: looks straight down at Remy from above
// so the player can see the maze paths, The Boss, and the goal.
public class MinimapCamera : MonoBehaviour
{
    public Transform target;
    public float height = 60f;

    void LateUpdate()
    {
        if (target == null) return;
        transform.position = new Vector3(target.position.x, target.position.y + height, target.position.z);
        transform.rotation = Quaternion.Euler(90f, 0f, 0f);
    }
}
