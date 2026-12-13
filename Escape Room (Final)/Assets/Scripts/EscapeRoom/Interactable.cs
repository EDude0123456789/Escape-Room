using UnityEngine;

// Anything the player can look at and press E (or left-click) on.
public abstract class Interactable : MonoBehaviour
{
    // Text shown at the bottom of the screen while looking at this.
    public abstract string Prompt { get; }

    public virtual bool CanInteract => true;

    // False for secrets: only a direct look finds them, never the aim assist.
    public virtual bool AimAssist => true;

    public abstract void Interact();

    protected static GameManager GM => GameManager.Instance;
    protected static GameHUD HUD => GameHUD.Instance;
}
