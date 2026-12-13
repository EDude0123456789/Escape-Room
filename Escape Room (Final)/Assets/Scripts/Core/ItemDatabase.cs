using System.Collections.Generic;
using UnityEngine;

// Every collectible item in the game, by id.
public static class ItemDatabase
{
    public class ItemInfo
    {
        public string id;
        public string displayName;
        public string description;
        public string iconName;
    }

    public const string Bulb = "bulb";
    public const string Poker = "poker";
    public const string Knob = "knob";
    public const string Key = "key";
    public const string Firewood = "firewood";
    public const string Chair = "chair";

    static readonly Dictionary<string, ItemInfo> items = new Dictionary<string, ItemInfo>
    {
        { Bulb, new ItemInfo { id = Bulb, displayName = "Light Bulb", description = "A spare bulb. Some lamp must be missing one.", iconName = "bulb" } },
        { Poker, new ItemInfo { id = Poker, displayName = "Fire Poker", description = "Good for stirring up ashes.", iconName = "poker" } },
        { Knob, new ItemInfo { id = Knob, displayName = "Stove Knob", description = "A knob that fell off the stove.", iconName = "knob" } },
        { Key, new ItemInfo { id = Key, displayName = "Brass Key", description = "A small brass key stamped with a lightning bolt.", iconName = "key" } },
        { Chair, new ItemInfo { id = Chair, displayName = "Chair", description = "A sturdy old chair from the balcony. Why carry this around?", iconName = "chair" } },
        { Firewood, new ItemInfo { id = Firewood, displayName = "Firewood", description = "Fuel for the old furnace.", iconName = "firewood" } },
    };

    static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();

    public static ItemInfo Get(string id)
    {
        return items.TryGetValue(id, out ItemInfo info) ? info : new ItemInfo { id = id, displayName = id, description = "", iconName = id };
    }

    public static Sprite Icon(string id)
    {
        if (iconCache.TryGetValue(id, out Sprite cached) && cached != null)
            return cached;

        Texture2D tex = Resources.Load<Texture2D>("Icons/" + Get(id).iconName);
        Sprite s = tex != null
            ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f))
            : null;
        iconCache[id] = s;
        return s;
    }
}
