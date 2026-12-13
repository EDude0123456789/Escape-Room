using UnityEngine;

// Puzzle 1, part 1: put the Light Bulb in the reading lamp.
// The light reveals a coded word painted on the wall.
public class LampPuzzle : Interactable
{
    public Light lampLight;
    public GameObject hiddenMessage;
    public Renderer bulbRenderer;

    bool lit;
    public bool Lit => lit;

    public override string Prompt => lit ? "Reading lamp (on)" :
        GM.IsSelected(ItemDatabase.Bulb) ? "Screw in the Light Bulb" : "Reading lamp (no bulb)";

    void Start()
    {
        lampLight.enabled = false;
        hiddenMessage.SetActive(false);
        if (bulbRenderer) bulbRenderer.enabled = false;
    }

    public override void Interact()
    {
        if (lit)
        {
            HUD.Toast("The lamp casts strange letters on the wall behind the armchairs.");
            return;
        }
        if (!GM.IsSelected(ItemDatabase.Bulb))
        {
            HUD.Toast(GM.HasItem(ItemDatabase.Bulb)
                ? "The socket is empty. Select the Light Bulb in your inventory first (TAB or number keys)."
                : "The lamp has no bulb. Maybe there's a spare somewhere...");
            return;
        }
        lit = true;
        lampLight.enabled = true;
        if (bulbRenderer) bulbRenderer.enabled = true;
        hiddenMessage.SetActive(true);
        GM.RemoveItem(ItemDatabase.Bulb);
        GM.PlaySfx("click");
        HUD.Toast("The lamp flickers on... letters glow on the wall behind the armchairs!");
    }
}
