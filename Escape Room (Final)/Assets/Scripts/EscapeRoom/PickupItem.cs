using UnityEngine;

// A hidden collectible. Spins slowly and glows; adds itself to the inventory.
// If the item is already in the saved inventory (restarted room), it is removed.
public class PickupItem : Interactable
{
    public string itemId;
    public float spinSpeed = 40f;

    Vector3 startPos;

    public override string Prompt => "Pick up " + ItemDatabase.Get(itemId).displayName;

    void Start()
    {
        if (GM.HasItem(itemId))
        {
            Destroy(gameObject);
            return;
        }
        startPos = transform.position;
    }

    void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        transform.position = startPos + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.05f;
    }

    public override void Interact()
    {
        GM.AddItem(itemId);
        ItemDatabase.ItemInfo info = ItemDatabase.Get(itemId);
        HUD.Toast("Found: " + info.displayName + "\n<size=26>" + info.description + "</size>");
        EscapeRoomManager.Instance?.OnItemCollected(itemId);
        Destroy(gameObject);
    }
}
