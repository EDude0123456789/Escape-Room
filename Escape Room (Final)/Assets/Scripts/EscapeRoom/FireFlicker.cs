using UnityEngine;

// Makes a light flicker like a real fire.
public class FireFlicker : MonoBehaviour
{
    public float baseIntensity = 3f;
    public float flicker = 1.2f;
    public float speed = 6f;

    Light l;
    float seed;

    void Start()
    {
        l = GetComponent<Light>();
        seed = Random.value * 100f;
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(seed, Time.time * speed);
        l.intensity = baseIntensity + (n - 0.5f) * 2f * flicker;
    }
}
