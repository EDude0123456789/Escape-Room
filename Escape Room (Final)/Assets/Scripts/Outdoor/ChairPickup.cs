using UnityEngine;

// The balcony chair, dropped in the maze when The Boss catches Remy.
// Click it to carry it again.
public class ChairPickup : OutdoorInteractable
{
    public override string Label => "Pick up the chair";

    public override void Interact()
    {
        GameManager.Instance.AddItem(ItemDatabase.Chair);
        GameHUD.Instance.Toast("You picked the chair back up.");
        Destroy(gameObject);
    }
}
