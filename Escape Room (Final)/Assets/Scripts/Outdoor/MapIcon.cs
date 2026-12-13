using UnityEngine;

// Keeps a flat coloured marker above an object so it shows on the minimap.
public class MapIcon : MonoBehaviour
{
    public Transform follow;
    public float height = 25f;

    void LateUpdate()
    {
        if (follow == null) { Destroy(gameObject); return; }
        transform.position = follow.position + Vector3.up * height;
    }
}
