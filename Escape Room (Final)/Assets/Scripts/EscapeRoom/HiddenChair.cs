using UnityEngine;

// The chair in the balcony corner. A secret: no prompt, no glow and no aim
// assist, you have to look right at it and press E. It goes into the
// inventory and travels to the maze. (AJ hints at it once the exit is open.)
public class HiddenChair : Interactable
{
    public override string Prompt => "";          // nothing is shown
    public override bool AimAssist => false;      // only a direct look picks it up

    void Start()
    {
        if (GM.HasItem(ItemDatabase.Chair)) gameObject.SetActive(false);   // already carried
    }

    public override void Interact()
    {
        GM.AddItem(ItemDatabase.Chair);
        HUD.Toast("You picked up... the chair? Sure, why not.", 3f);
        gameObject.SetActive(false);
    }
}
