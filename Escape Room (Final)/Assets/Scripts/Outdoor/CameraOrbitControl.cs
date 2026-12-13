using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// Right-drag to orbit the Cinemachine follow camera around Remy,
// mouse wheel to zoom.
public class CameraOrbitControl : MonoBehaviour
{
    public CinemachineFollow follow;
    public float yaw = 0f;
    public float distance = 9f;
    public float height = 7f;
    public float minDistance = 4f, maxDistance = 18f;
    public float sensitivity = 0.25f;

    void LateUpdate()
    {
        Mouse m = Mouse.current;
        if (m != null)
        {
            if (m.rightButton.isPressed)
                yaw += m.delta.ReadValue().x * sensitivity * GameManager.Instance.Data.mouseSensitivity;
            float scroll = m.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 1f, minDistance, maxDistance);
        }
        Vector3 offset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -distance);
        offset.y = height * distance / 9f;
        follow.FollowOffset = offset;
    }
}
