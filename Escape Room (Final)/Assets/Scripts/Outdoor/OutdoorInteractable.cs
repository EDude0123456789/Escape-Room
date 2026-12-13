using UnityEngine;

// Something in the outdoor level the player clicks on. Remy walks over,
// and Interact() runs once he is within range.
public abstract class OutdoorInteractable : MonoBehaviour
{
    public float interactRange = 3f;
    public abstract string Label { get; }
    public abstract void Interact();
}
