using UnityEngine;

// The factory furnace. Needs 3 Firewood loaded, then the Fire Poker
// (from the lodge) selected to stoke it. Starting it starts the smoke.
public class FurnaceObjective : OutdoorInteractable
{
    public ParticleSystem fireInside;
    public Light glow;

    public bool Started { get; private set; }

    public override string Label => Started ? "Furnace (roaring)" : "Old furnace";

    void Start()
    {
        if (fireInside) fireInside.Stop();
        if (glow) glow.enabled = false;
    }

    public override void Interact()
    {
        if (Started) return;
        GameManager gm = GameManager.Instance;
        int wood = gm.CountItem(ItemDatabase.Firewood);

        if (wood < OutdoorManager.FirewoodNeeded)
        {
            GameHUD.Instance.Toast("The furnace is cold and empty. It needs " + OutdoorManager.FirewoodNeeded +
                " bundles of firewood (you have " + wood + ").\nSearch the maze's dead ends.", 4.5f);
            return;
        }
        if (!gm.IsSelected(ItemDatabase.Poker))
        {
            GameHUD.Instance.Toast("The wood is stacked, but the embers need stoking.\nSelect a tool from your inventory that's good for stirring a fire.", 4.5f);
            return;
        }

        gm.RemoveItem(ItemDatabase.Firewood, OutdoorManager.FirewoodNeeded);
        gm.RemoveItem(ItemDatabase.Poker);
        Started = true;
        if (fireInside) fireInside.Play();
        if (glow) glow.enabled = true;
        gm.PlaySfx("machine_start");
        OutdoorManager.Instance.FurnaceStarted();
    }
}
