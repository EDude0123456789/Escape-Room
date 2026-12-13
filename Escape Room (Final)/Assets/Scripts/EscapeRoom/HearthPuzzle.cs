using UnityEngine;

// Puzzle 2, part 1: stir the fireplace ashes with the Fire Poker to
// uncover a riddle plaque (the riddle gives the code for the balcony chest).
public class HearthPuzzle : Interactable
{
    public GameObject plaque;
    public ParticleSystem sparks;

    bool uncovered;
    public bool Uncovered => uncovered;

    public override string Prompt => uncovered ? "Read the plaque in the hearth" :
        GM.IsSelected(ItemDatabase.Poker) ? "Stir the ashes with the Fire Poker" : "Fireplace";

    void Start()
    {
        plaque.SetActive(false);
    }

    public override void Interact()
    {
        if (uncovered)
        {
            plaque.GetComponent<ReadableNote>()?.Interact();
            return;
        }
        if (!GM.IsSelected(ItemDatabase.Poker))
        {
            HUD.Toast(GM.HasItem(ItemDatabase.Poker)
                ? "Something glints under the ashes. Select the Fire Poker to reach it."
                : "Something glints under the ashes, but it's too hot to reach by hand.");
            return;
        }
        uncovered = true;
        plaque.SetActive(true);
        if (sparks) sparks.Play();
        GM.PlaySfx("click");
        HUD.Toast("You rake the ashes aside and uncover a brass plaque!\n<size=26><i>A gut feeling tells you that you will need this tool again.</i></size>", 5f);
    }
}
