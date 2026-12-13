using UnityEngine;

// A bundle of firewood hidden in a maze dead end. Click it to collect.
public class FirewoodPickup : OutdoorInteractable
{
    public override string Label => "Pick up Firewood";

    public override void Interact()
    {
        GameManager.Instance.AddItem(ItemDatabase.Firewood);
        int n = GameManager.Instance.CountItem(ItemDatabase.Firewood);
        GameHUD.Instance.Toast("Firewood collected (" + Mathf.Min(n, OutdoorManager.FirewoodNeeded) + "/" + OutdoorManager.FirewoodNeeded + ")");
        Destroy(gameObject);
    }

    void Update()
    {
        transform.Rotate(0f, 30f * Time.deltaTime, 0f);
    }
}
