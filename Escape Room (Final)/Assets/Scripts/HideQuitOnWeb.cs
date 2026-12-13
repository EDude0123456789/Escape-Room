// Hides the Quit button when the game runs in a web browser.
// In a browser, Application.Quit() does nothing, so players just close the tab.
//
// No setup needed: this runs by itself when the game starts and again in every
// scene that loads (a few checks in the first 2 seconds), so it keeps working after Escape Room > Build All Scenes
// regenerates the scenes. In the Unity Editor and desktop builds nothing changes.
//
// A button is treated as a Quit button if its GameObject is named "Quit",
// "QuitButton" or "Quit Button", or its label is "Quit" or "Quit Game".
// Buttons like "Quit to Menu" are left alone.
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HideQuitOnWeb : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        var runner = new GameObject("HideQuitOnWeb");
        runner.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(runner);
        runner.AddComponent<HideQuitOnWeb>();
    }

    // Menus are built in Awake/Start, so a few checks right after each scene
    // loads are enough. (Searching every second for the whole game could cause
    // a small hitch each time, so it stops once the scene has settled.)
    float scanUntil;
    float nextScan;

    void OnEnable()  { SceneManager.sceneLoaded += OnSceneLoaded; StartScans(); }
    void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => StartScans();

    void StartScans()
    {
        HideQuitButtons();
        scanUntil = Time.unscaledTime + 2f;
        nextScan = Time.unscaledTime + 0.5f;
    }

    void Update()
    {
        if (Time.unscaledTime > scanUntil || Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 0.5f;
        HideQuitButtons();
    }

    static void HideQuitButtons()
    {
        var buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var button in buttons)
        {
            if (button.gameObject.activeSelf && IsQuitButton(button))
                button.gameObject.SetActive(false);
        }
    }

    static bool IsQuitButton(Button button)
    {
        string name = Clean(button.gameObject.name);
        if (name == "quit" || name == "quitbutton" || name == "quit button") return true;

        string label = Clean(GetLabel(button));
        return label == "quit" || label == "quit game";
    }

    // Reads the button's text from a legacy Text or a TextMeshPro label.
    // TextMeshPro is read by reflection so this compiles without that package.
    static string GetLabel(Button button)
    {
        var text = button.GetComponentInChildren<Text>(true);
        if (text != null) return text.text;

        foreach (var c in button.GetComponentsInChildren<Component>(true))
        {
            if (c == null) continue;
            var type = c.GetType();
            if (type.Name == "TextMeshProUGUI" || type.Name == "TextMeshPro")
                return type.GetProperty("text")?.GetValue(c) as string;
        }
        return "";
    }

    static string Clean(string s) => (s ?? "").Trim().ToLowerInvariant();
#endif
}
