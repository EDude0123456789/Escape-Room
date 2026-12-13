using UnityEngine;
using UnityEngine.UI;

// Startup menu: Play, Settings (music, level select, factory reset), Credits, Quit.
public class MainMenu : MonoBehaviour
{
    RectTransform mainPanel, settingsPanel, creditsPanel, controlsPanel;
    Text musicLabel, statusText;
    Button level2Button;

    void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;
        GameManager gm = GameManager.Instance; // make sure it exists (starts music)

        Canvas canvas = UIFactory.CreateCanvas("MenuCanvas", 0);
        Image bg = UIFactory.Stretch("Background", canvas.transform).gameObject.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.04f, 0.05f, 0.55f);

        Text title = UIFactory.Label("Title", canvas.transform, "THE LOCKED LODGE", 110, TextAnchor.UpperCenter, new Color(1f, 0.78f, 0.4f));
        title.rectTransform.offsetMax = new Vector2(0, -80);
        title.fontStyle = FontStyle.Bold;
        title.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.1f, 0f);
        Text sub = UIFactory.Label("Subtitle", canvas.transform, "An Escape Room & Mountain Maze", 40, TextAnchor.UpperCenter, new Color(1f, 0.92f, 0.8f));
        sub.rectTransform.offsetMax = new Vector2(0, -210);

        statusText = UIFactory.Label("Status", canvas.transform, "", 26, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.75f));
        statusText.rectTransform.offsetMin = new Vector2(0, 30);

        // Main
        mainPanel = UIFactory.Stretch("Main", canvas.transform);
        UIFactory.Button("Play", mainPanel, "Play", new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(420, 90), Play, 40);
        UIFactory.Button("Settings", mainPanel, "Settings", new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(420, 90), () => Show(settingsPanel), 40);
        UIFactory.Button("Credits", mainPanel, "Credits", new Vector2(0.5f, 0.5f), new Vector2(0, -160), new Vector2(420, 90), () => Show(creditsPanel), 40);
        UIFactory.Button("Quit", mainPanel, "Quit", new Vector2(0.5f, 0.5f), new Vector2(0, -270), new Vector2(420, 90), Quit, 40);

        // Settings
        settingsPanel = UIFactory.Stretch("Settings", canvas.transform);
        Image sp = UIFactory.Panel("Box", settingsPanel, new Color(0.1f, 0.08f, 0.07f, 0.94f), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(1500, 760));
        Text st = UIFactory.Label("Header", sp.transform, "SETTINGS", 48, TextAnchor.UpperCenter, new Color(1f, 0.8f, 0.5f));
        st.rectTransform.offsetMax = new Vector2(0, -20);

        // Left column: audio + sensitivity
        RectTransform left = UIFactory.Rect("AudioColumn", sp.transform, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Button music = UIFactory.Button("Music", left, "", new Vector2(0.5f, 1f), new Vector2(0, -120), new Vector2(520, 70), ToggleMusic, 30);
        musicLabel = music.GetComponentInChildren<Text>();
        SettingsUI.BuildSliders(left, -210, new Color(1f, 0.92f, 0.8f));

        // Right column: levels, controls, reset
        RectTransform right = UIFactory.Rect("LevelColumn", sp.transform, new Vector2(0.55f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Text ls = UIFactory.Label("LevelHeader", right, "Level Select", 32, TextAnchor.UpperCenter, new Color(1f, 0.9f, 0.7f));
        ls.rectTransform.offsetMax = new Vector2(0, -100);
        UIFactory.Button("Level1", right, "Level 1: The Escape Room", new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(520, 70), () => GameManager.Instance.LoadScene(GameManager.Level1Scene), 28);
        level2Button = UIFactory.Button("Level2", right, "Level 2: The Mountain Maze", new Vector2(0.5f, 1f), new Vector2(0, -275), new Vector2(520, 70), () => GameManager.Instance.LoadScene(GameManager.Level2Scene), 28);
        UIFactory.Button("Controls", right, "View Controls", new Vector2(0.5f, 1f), new Vector2(0, -385), new Vector2(520, 70), () => Show(controlsPanel), 28);
        UIFactory.Button("Reset", right, "Reset to Factory Defaults", new Vector2(0.5f, 1f), new Vector2(0, -495), new Vector2(520, 70), ResetDefaults, 28)
            .GetComponent<Image>().color = new Color(0.45f, 0.08f, 0.06f, 0.95f);
        UIFactory.Button("Back", sp.transform, "Back", new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(260, 64), () => Show(mainPanel), 30);

        // Controls
        controlsPanel = UIFactory.Stretch("ControlsPanel", canvas.transform);
        Image kp = UIFactory.Panel("Box", controlsPanel, new Color(0.1f, 0.08f, 0.07f, 0.94f), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(1200, 760));
        Text kh = UIFactory.Label("Header", kp.transform, "CONTROLS", 44, TextAnchor.UpperCenter, new Color(1f, 0.8f, 0.5f));
        kh.rectTransform.offsetMax = new Vector2(0, -16);
        SettingsUI.BuildControls(kp.transform, new Color(1f, 0.92f, 0.8f), 90f);
        UIFactory.Button("Back", kp.transform, "Back", new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(260, 64), () => Show(settingsPanel), 30);

        // Credits
        creditsPanel = UIFactory.Stretch("Credits", canvas.transform);
        Image cp = UIFactory.Panel("Box", creditsPanel, new Color(0.1f, 0.08f, 0.07f, 0.92f), new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(1000, 640));
        Text ct = UIFactory.Label("Text", cp.transform,
            "CREDITS\n\n" +
            "Game design & development: Eli Martin\n" +
            "CSCI 204 Game Programming, Final Project 2026\n\n" +
            "Room, props & trees: modeled in Blender by Eli Martin\n" +
            "Characters & animations: Mixamo (Remy, Lola, The Boss)\n" +
            "Music & sound effects: procedurally generated for this project\n" +
            "Engine: Unity 6 (URP, Terrain, NavMesh, Cinemachine, Timeline)",
            32, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.8f));
        ct.rectTransform.offsetMin = new Vector2(30, 100);
        UIFactory.Button("Back", cp.transform, "Back", new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(260, 64), () => Show(mainPanel), 30);

        Show(justReset ? settingsPanel : mainPanel);
        if (justReset) statusText.text = "Factory defaults restored.   " + statusText.text;
        justReset = false;
    }

    static bool justReset;

    void Show(RectTransform panel)
    {
        mainPanel.gameObject.SetActive(panel == mainPanel);
        settingsPanel.gameObject.SetActive(panel == settingsPanel);
        creditsPanel.gameObject.SetActive(panel == creditsPanel);
        controlsPanel.gameObject.SetActive(panel == controlsPanel);
        Refresh();
    }

    void Refresh()
    {
        SaveData d = GameManager.Instance.Data;
        musicLabel.text = "Background Music: " + (d.musicOn ? "ON" : "OFF");
        level2Button.interactable = d.level2Unlocked;
        level2Button.GetComponentInChildren<Text>().text = d.level2Unlocked ? "Level 2: The Mountain Maze" : "Level 2: LOCKED";
        statusText.text = "Items: " + d.inventory.Count +
                          "   |   Level 2: " + (d.level2Unlocked ? "Unlocked" : "Locked") +
                          "   |   Game: " + (d.gameComplete ? "COMPLETED!" : "Not completed");
    }

    // Play continues from the furthest unlocked level.
    void Play()
    {
        SaveData d = GameManager.Instance.Data;
        GameManager.Instance.LoadScene(d.level2Unlocked && !d.gameComplete ? GameManager.Level2Scene : GameManager.Level1Scene);
    }

    void ToggleMusic()
    {
        GameManager.Instance.SetMusic(!GameManager.Instance.Data.musicOn);
        Refresh();
    }

    void ResetDefaults()
    {
        GameManager.Instance.ResetToFactoryDefaults();
        // Rebuild the settings page so the sliders show the default values.
        justReset = true;
        UnityEngine.SceneManagement.SceneManager.LoadScene(GameManager.MenuScene);

    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
