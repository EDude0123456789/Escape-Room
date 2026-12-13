using System.Collections.Generic;
using UnityEngine;

// Puzzle 3: attach the missing Stove Knob, then light the four coloured
// burners (with the coloured knobs) in the order given by the recipe card's clues.
public class StovePuzzle : Interactable
{
    public StoveBurner[] burners;           // in any physical order
    public string[] correctOrder = { "Red", "Blue", "Orange", "White" };
    public GameObject knobVisual;

    bool knobAttached;
    bool solved;
    readonly List<string> entered = new List<string>();

    public bool KnobAttached => knobAttached;
    public bool Solved => solved;

    public override string Prompt => knobAttached ? "Stove (light the burners)" :
        GM.IsSelected(ItemDatabase.Knob) ? "Attach the Stove Knob" : "Stove (a knob is missing)";

    void Start()
    {
        if (knobVisual) knobVisual.SetActive(false);
        foreach (StoveBurner b in burners) b.puzzle = this;
    }

    public override void Interact()
    {
        if (knobAttached)
        {
            HUD.Toast("Turn the coloured knobs in the right order to light the burners.");
            return;
        }
        if (!GM.IsSelected(ItemDatabase.Knob))
        {
            HUD.Toast(GM.HasItem(ItemDatabase.Knob)
                ? "The gas valve has no knob. Select the Stove Knob to attach it."
                : "The stove's gas knob is missing. Without it, nothing will light.");
            return;
        }
        knobAttached = true;
        if (knobVisual) knobVisual.SetActive(true);
        GM.RemoveItem(ItemDatabase.Knob);
        GM.PlaySfx("click");
        HUD.Toast("The gas knob clicks into place. Now turn the coloured knobs... in the right order.");
    }

    public void BurnerPressed(StoveBurner b)
    {
        if (solved) return;
        if (!knobAttached)
        {
            HUD.Toast("Nothing happens. The stove's gas knob is missing.");
            return;
        }
        if (b.IsLit) return;

        b.SetLit(true);
        entered.Add(b.colorName);
        int i = entered.Count - 1;

        if (entered[i] != correctOrder[i])
        {
            GM.PlaySfx("wrong");
            HUD.Toast("Whoosh! The flames sputter out. Wrong order.");
            foreach (StoveBurner x in burners) x.SetLit(false);
            entered.Clear();
            return;
        }

        GM.PlaySfx("click");
        if (entered.Count == correctOrder.Length)
        {
            solved = true;
            EscapeRoomManager.Instance.SolvePuzzle("stove", "All four burners roar to life in Grandma's order.");
        }
    }
}
