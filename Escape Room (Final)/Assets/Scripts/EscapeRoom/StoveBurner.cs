using UnityEngine;

// One coloured knob on the front of the stove (stove sequence puzzle).
// Turning it lights the burner it controls.
public class StoveBurner : Interactable
{
    public string colorName = "Red";
    public GameObject flame;
    [HideInInspector] public StovePuzzle puzzle;

    public bool IsLit { get; private set; }

    public override string Prompt => IsLit ? colorName + " knob (burner lit)" : "Turn the " + colorName + " knob";

    void Start()
    {
        SetLit(false);
    }

    public void SetLit(bool lit)
    {
        IsLit = lit;
        if (flame) flame.SetActive(lit);
    }

    public override void Interact()
    {
        puzzle.BurnerPressed(this);
    }
}
