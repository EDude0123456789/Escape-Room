using UnityEngine;
using UnityEngine.UI;

// Puzzle 4: unlock the fuse box with the Brass Key, then solve the
// "lights out" switch grid: each switch flips itself and its neighbours.
// All nine fuses must be lit.
public class FuseBoxPuzzle : Interactable
{
    public Transform doorHinge;
    public Light roomLight;   // optional light that comes on when solved
    public Vector3 doorOpenEuler = new Vector3(0f, -110f, 0f);

    bool unlocked;
    bool solved;
    readonly bool[] lights = new bool[9];
    Image[] cells;

    public override string Prompt => solved ? "Fuse box (all fuses on)" :
        unlocked ? "Open the fuse box" :
        GM.IsSelected(ItemDatabase.Key) ? "Unlock the fuse box with the Brass Key" : "Fuse box (locked)";

    void Start()
    {
        ResetGrid();
        if (roomLight) roomLight.enabled = false;
    }

    // Start from all-on and press three switches, so it is always solvable
    // (the solution is pressing those same three switches).
    void ResetGrid()
    {
        for (int i = 0; i < 9; i++) lights[i] = true;
        Toggle(0); Toggle(4); Toggle(8);
    }

    void Toggle(int i)
    {
        int r = i / 3, c = i % 3;
        Flip(r, c); Flip(r - 1, c); Flip(r + 1, c); Flip(r, c - 1); Flip(r, c + 1);
    }

    void Flip(int r, int c)
    {
        if (r < 0 || r > 2 || c < 0 || c > 2) return;
        lights[r * 3 + c] = !lights[r * 3 + c];
    }

    public override void Interact()
    {
        if (solved)
        {
            HUD.Toast("Every fuse is glowing. The power is back on.");
            return;
        }
        if (!unlocked)
        {
            if (!GM.IsSelected(ItemDatabase.Key))
            {
                HUD.Toast(GM.HasItem(ItemDatabase.Key)
                    ? "A small lock with a lightning bolt on it. Select the Brass Key."
                    : "The fuse box is locked. The keyhole is stamped with a lightning bolt.");
                return;
            }
            unlocked = true;
            if (doorHinge) doorHinge.localRotation *= Quaternion.Euler(doorOpenEuler);
            GM.RemoveItem(ItemDatabase.Key);
            GM.PlaySfx("click");
        }
        OpenPanel();
    }

    void OpenPanel()
    {
        RectTransform c = HUD.OpenModal("Fuse Box", new Vector2(820, 900));
        Text t = UIFactory.Label("Info", c, "A label inside the door reads:\n\"Each switch is wired to the switches beside it, above it and below it.\nRestore power to ALL NINE fuses.\"", 26, TextAnchor.UpperCenter, new Color(0.15f, 0.1f, 0.05f));
        t.rectTransform.offsetMin = new Vector2(30, 0);
        t.rectTransform.offsetMax = new Vector2(-30, -10);

        cells = new Image[9];
        for (int i = 0; i < 9; i++)
        {
            int idx = i;
            // Grid hangs from the top of the panel, under the label, so it never
            // reaches the Reset / Close buttons at the bottom.
            Vector2 pos = new Vector2((i % 3 - 1) * 150, -235 - (i / 3) * 150);
            Button b = UIFactory.Button("Fuse" + i, c, "", new Vector2(0.5f, 1f), pos, new Vector2(130, 130), () => Press(idx));
            cells[i] = b.GetComponent<Image>();
        }
        UIFactory.Button("Reset", c, "Reset", new Vector2(0.5f, 0f), new Vector2(-130, 50), new Vector2(220, 64), () => { ResetGrid(); Redraw(); });
        UIFactory.Button("Close", c, "Close", new Vector2(0.5f, 0f), new Vector2(130, 50), new Vector2(220, 64), HUD.CloseModal);
        Redraw();
    }

    void Press(int i)
    {
        if (solved) return;
        Toggle(i);
        Redraw();
        bool all = true;
        foreach (bool l in lights) all &= l;
        if (all)
        {
            solved = true;
            if (roomLight) roomLight.enabled = true;
            HUD.CloseModal();
            EscapeRoomManager.Instance.SolvePuzzle("fuse", "Power restored! The lights on the exit door frame hum to life.");
        }
    }

    void Redraw()
    {
        for (int i = 0; i < 9; i++)
            cells[i].color = lights[i] ? new Color(1f, 0.85f, 0.25f) : new Color(0.12f, 0.1f, 0.1f);
    }
}
