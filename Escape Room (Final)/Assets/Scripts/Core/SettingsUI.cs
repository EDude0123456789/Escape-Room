using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Builds the volume / sensitivity sliders and the controls screen.
// Used by the main menu Settings page and the in-game pause menu.
public static class SettingsUI
{
    static readonly Color Text = new Color(1f, 0.92f, 0.8f);

    // Adds labelled sliders starting at 'top' (y offset from the parent's top).
    public static void BuildSliders(Transform parent, float top, Color labelColor)
    {
        GameManager gm = GameManager.Instance;
        SaveData d = gm.Data;
        Row(parent, top, "Master Volume", 0f, 1f, d.masterVolume, v => gm.SetVolume("master", v), true, labelColor);
        Row(parent, top - 70, "Music Volume", 0f, 1f, d.musicVolume, v => gm.SetVolume("music", v), true, labelColor);
        Row(parent, top - 140, "Sound Effects", 0f, 1f, d.sfxVolume, v => gm.SetVolume("sfx", v), true, labelColor);
        Row(parent, top - 210, "Ambience (fire, wind)", 0f, 1f, d.ambientVolume, v => gm.SetVolume("ambient", v), true, labelColor);
        Row(parent, top - 280, "Mouse Sensitivity", 0.2f, 3f, d.mouseSensitivity, v => gm.SetSensitivity(v), false, labelColor);
    }

    static void Row(Transform parent, float y, string label, float min, float max, float value, System.Action<float> onChange, bool percent, Color labelColor)
    {
        Text l = UIFactory.Label(label + "Label", parent, label, 28, TextAnchor.MiddleLeft, labelColor);
        l.rectTransform.anchorMin = l.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        l.rectTransform.sizeDelta = new Vector2(320, 50);
        l.rectTransform.anchoredPosition = new Vector2(-250, y);

        Slider s = UIFactory.Slider(label + "Slider", parent, new Vector2(0.5f, 1f), new Vector2(110, y), new Vector2(340, 40), min, max, value);
        Text v = UIFactory.Label(label + "Value", parent, "", 26, TextAnchor.MiddleLeft, labelColor);
        v.rectTransform.anchorMin = v.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        v.rectTransform.sizeDelta = new Vector2(110, 50);
        v.rectTransform.anchoredPosition = new Vector2(355, y);

        void Show(float x) => v.text = percent ? Mathf.RoundToInt(x * 100f) + "%" : x.ToString("0.0") + "x";
        Show(value);
        s.onValueChanged.AddListener(x => { onChange(x); Show(x); });

        // Save once when the slider is released.
        EventTrigger et = s.gameObject.AddComponent<EventTrigger>();
        EventTrigger.Entry up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        up.callback.AddListener(_ => GameManager.Instance.SaveSettings());
        et.triggers.Add(up);
    }

    public const string ControlsText =
        "<b>THE ESCAPE ROOM (first person)</b>\n" +
        "Move ............................ W A S D  or  Arrow keys\n" +
        "Sprint .......................... Left Shift\n" +
        "Look around .................. Mouse\n" +
        "Interact / pick up ........... E  or  Left-click\n" +
        "Inventory mode .............. TAB  (frees the mouse to click items)\n" +
        "Select an item ............... 1 - 9  or click it in inventory mode\n" +
        "Close a note / pause ....... ESC\n\n" +
        "<b>THE MOUNTAIN MAZE (third person)</b>\n" +
        "Walk ............................ Left-click the ground\n" +
        "Use / pick up ................. Left-click the object\n" +
        "Select an item ............... Click it in the inventory  or  1 - 9\n" +
        "Orbit camera ................. Hold right mouse button and drag\n" +
        "Zoom ............................ Mouse wheel\n" +
        "Pause ............................ ESC\n\n" +
        "A selected item is highlighted in red. Select the right item, then use it on a puzzle.";

    public static void BuildControls(Transform parent, Color color, float topPad = 20f)
    {
        Text t = UIFactory.Label("Controls", parent, ControlsText, 26, TextAnchor.UpperLeft, color);
        t.supportRichText = true;
        t.rectTransform.offsetMin = new Vector2(60, 90);
        t.rectTransform.offsetMax = new Vector2(-40, -topPad);
    }
}
