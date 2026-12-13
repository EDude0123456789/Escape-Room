using UnityEngine;

// A note, book or plaque the player can read.
public class ReadableNote : Interactable
{
    public string title = "Note";
    [TextArea(4, 12)] public string body;
    public string promptText = "Read note";

    public override string Prompt => promptText;

    public override void Interact()
    {
        GM.PlaySfx("click");
        HUD.ShowNote(title, body);
    }
}
