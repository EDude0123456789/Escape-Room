using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// In-game HUD shared by both levels: inventory bar, prompts, messages,
// timer/objective text, pop-up panels (notes, code locks, puzzles) and pause menu.
public class GameHUD : MonoBehaviour
{
    public static GameHUD Instance { get; private set; }

    [Tooltip("First-person level: lock the cursor and show a crosshair.")]
    public bool firstPerson = true;

    // True while a note, code lock, puzzle or pause menu is open.
    public bool ModalOpen => modalRoot != null && modalRoot.gameObject.activeSelf || paused;

    // True when the mouse cursor should be free (UI mode).
    public bool CursorFree => ModalOpen || inventoryMode || !firstPerson;

    Canvas canvas;
    RectTransform inventoryBar;
    Text promptText;
    Text toastText;
    Text timerText;
    Text objectiveText;
    Text hintText;
    Image crosshair;
    RectTransform modalRoot;
    RectTransform modalContent;
    Text modalTitle;
    RectTransform pausePanel;

    bool inventoryMode;
    bool paused;
    Coroutine toastRoutine;
    Action onModalClosed;

    readonly List<GameObject> slotObjects = new List<GameObject>();

    void Awake()
    {
        Instance = this;
        Build();
    }

    void OnEnable()
    {
        GameManager.Instance.InventoryChanged += RefreshInventory;
        GameManager.Instance.SelectionChanged += RefreshInventory;
    }

    void OnDisable()
    {
        if (GameManager.Instance == null) return;
        GameManager.Instance.InventoryChanged -= RefreshInventory;
        GameManager.Instance.SelectionChanged -= RefreshInventory;
    }

    void Start()
    {
        RefreshInventory();
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame && Time.unscaledTime >= ignoreEscUntil)
            {
                if (modalRoot.gameObject.activeSelf) CloseModal();
                else SetPaused(!paused);
            }

            if (firstPerson && (kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame) && !ModalOpen)
                inventoryMode = !inventoryMode;

            // Number keys select inventory slots.
            for (int i = 0; i < 9; i++)
            {
                if (!kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame || modalRoot.gameObject.activeSelf) continue;
                List<string> ids = DistinctItems();
                if (i < ids.Count) GameManager.Instance.SelectItem(ids[i]);
            }
        }

        if (firstPerson)
        {
            Cursor.lockState = CursorFree ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = CursorFree;
            crosshair.enabled = !CursorFree;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        hintText.text = firstPerson
            ? (inventoryMode ? "Inventory mode: click an item to select it  |  TAB to go back to looking around" : "WASD/Arrows move  |  Mouse look  |  E interact  |  TAB inventory mode  |  1-9 select item  |  ESC pause")
            : "Left-click to move  |  Click an item to select it  |  Right-drag to orbit camera  |  ESC pause";
    }

    // ---------- Public API ----------

    float ignoreEscUntil;

    // Called by the website (docs/js/site.js) when the browser lets go of the
    // mouse by itself. In a browser, the first Esc press is used by the
    // browser to release the mouse (and leave full screen), so the game never
    // sees it. Opening the pause menu here means one Esc press is enough.
    public void BrowserReleasedMouse()
    {
        if (!firstPerson || ModalOpen || inventoryMode) return;
        SetPaused(true);
        // If the game does see that same Esc press, don't let it close the menu again.
        ignoreEscUntil = Time.unscaledTime + 0.3f;
    }

    // Called by the website when the browser leaves full screen by itself
    // (Esc), not from the site's Full screen button. Outdoors the mouse is
    // never locked, so this is the only sign the player pressed Esc. In the
    // lodge both this and BrowserReleasedMouse can arrive; the second one
    // sees the menu already open and does nothing.
    public void BrowserLeftFullscreen()
    {
        if (ModalOpen) return;
        SetPaused(true);
        ignoreEscUntil = Time.unscaledTime + 0.3f;
    }

    public void SetPrompt(string text)
    {
        promptText.text = text ?? "";
    }

    public void Toast(string text, float seconds = 3.5f)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(text, seconds));
    }

    public void SetTimer(string text, Color color)
    {
        timerText.text = text;
        timerText.color = color;
    }

    public void SetObjective(string text)
    {
        objectiveText.text = text;
    }

    // Opens the pop-up panel and returns the content area to fill.
    public RectTransform OpenModal(string title, Vector2 size, Action onClosed = null)
    {
        foreach (Transform child in modalContent)
            Destroy(child.gameObject);
        modalTitle.text = title;
        ((RectTransform)modalContent.parent).sizeDelta = size;
        modalRoot.gameObject.SetActive(true);
        onModalClosed = onClosed;
        return modalContent;
    }

    public void CloseModal()
    {
        if (!modalRoot.gameObject.activeSelf) return;
        modalRoot.gameObject.SetActive(false);
        Action a = onModalClosed;
        onModalClosed = null;
        a?.Invoke();
    }

    public void ShowNote(string title, string body)
    {
        RectTransform c = OpenModal(title, new Vector2(900, 620));
        Image paper = c.gameObject.GetComponent<Image>();
        Text t = UIFactory.Label("Body", c, body, 34, TextAnchor.UpperLeft, new Color(0.15f, 0.1f, 0.05f));
        t.rectTransform.offsetMin = new Vector2(40, 90);
        t.rectTransform.offsetMax = new Vector2(-40, -20);
        t.fontStyle = FontStyle.Italic;
        UIFactory.Button("Close", c, "Close", new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(220, 64), CloseModal);
    }

    // Text entry lock. onSubmit returns true when the answer is correct.
    public void ShowCodeEntry(string title, string instructions, int maxLength, bool digitsOnly, Func<string, bool> onSubmit)
    {
        RectTransform c = OpenModal(title, new Vector2(820, 520));
        Text t = UIFactory.Label("Instructions", c, instructions, 30, TextAnchor.UpperCenter, new Color(0.15f, 0.1f, 0.05f));
        t.rectTransform.offsetMin = new Vector2(30, 300);
        t.rectTransform.offsetMax = new Vector2(-30, -20);

        InputField field = UIFactory.Input("Answer", c, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(460, 90), 48);
        field.characterLimit = maxLength;
        field.contentType = digitsOnly ? InputField.ContentType.IntegerNumber : InputField.ContentType.Alphanumeric;
        Text feedback = UIFactory.Label("Feedback", c, "", 28, TextAnchor.MiddleCenter, new Color(0.6f, 0.05f, 0.05f));
        feedback.rectTransform.offsetMin = new Vector2(20, 120);
        feedback.rectTransform.offsetMax = new Vector2(-20, -330);

        void Submit()
        {
            string answer = field.text.Trim().ToUpperInvariant();
            if (onSubmit(answer))
            {
                CloseModal();
            }
            else
            {
                GameManager.Instance.PlaySfx("wrong");
                feedback.text = "Nothing happens. That isn't right.";
                field.text = "";
                field.ActivateInputField();
            }
        }

        UIFactory.Button("Submit", c, "Enter", new Vector2(0.5f, 0f), new Vector2(-130, 60), new Vector2(220, 70), Submit);
        UIFactory.Button("Cancel", c, "Cancel", new Vector2(0.5f, 0f), new Vector2(130, 60), new Vector2(220, 70), CloseModal);
        field.onSubmit.AddListener(_ => Submit());
        field.ActivateInputField();
    }

    // ---------- Inventory ----------

    List<string> DistinctItems()
    {
        List<string> ids = new List<string>();
        foreach (string s in GameManager.Instance.Data.inventory)
            if (!ids.Contains(s)) ids.Add(s);
        return ids;
    }

    void RefreshInventory()
    {
        if (inventoryBar == null) return;
        foreach (GameObject g in slotObjects) Destroy(g);
        slotObjects.Clear();

        List<string> ids = DistinctItems();
        inventoryBar.gameObject.SetActive(ids.Count > 0);
        const float slot = 110f, gap = 14f;
        inventoryBar.sizeDelta = new Vector2(Mathf.Max(1, ids.Count) * (slot + gap) + gap, slot + 2 * gap + 30);

        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            float x = gap + i * (slot + gap) + slot / 2 - inventoryBar.sizeDelta.x / 2;
            Image bg = UIFactory.Panel("Slot_" + id, inventoryBar, new Color(0.1f, 0.08f, 0.07f, 0.9f), new Vector2(0.5f, 0.5f), new Vector2(x, 12), new Vector2(slot, slot));
            Button b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => GameManager.Instance.SelectItem(id));

            Image icon = UIFactory.Panel("Icon", bg.transform, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(slot - 16, slot - 16));
            icon.sprite = ItemDatabase.Icon(id);
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            int count = GameManager.Instance.CountItem(id);
            if (count > 1)
            {
                Text ct = UIFactory.Label("Count", bg.transform, "x" + count, 26, TextAnchor.LowerRight, Color.white);
                ct.rectTransform.offsetMax = new Vector2(-6, 0);
            }

            Text key = UIFactory.Label("Key", bg.transform, (i + 1).ToString(), 22, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.7f));
            key.rectTransform.offsetMin = new Vector2(6, 0);

            Text name = UIFactory.Label("Name", bg.transform, ItemDatabase.Get(id).displayName, 20, TextAnchor.UpperCenter, new Color(1f, 0.9f, 0.7f));
            name.rectTransform.offsetMin = new Vector2(-10, -34);
            name.rectTransform.offsetMax = new Vector2(10, -slot);

            // Red, semi-transparent overlay marks the selected item.
            if (GameManager.Instance.IsSelected(id))
            {
                Image overlay = UIFactory.Panel("SelectedOverlay", bg.transform, new Color(1f, 0f, 0f, 0.4f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(slot, slot));
                overlay.raycastTarget = false;
            }

            slotObjects.Add(bg.gameObject);
        }
    }

    // ---------- Pause ----------

    void OpenSettings()
    {
        pausePanel.gameObject.SetActive(false);
        RectTransform c = OpenModal("Settings", new Vector2(1000, 560), () => pausePanel.gameObject.SetActive(paused));
        SettingsUI.BuildSliders(c, -50, new Color(0.15f, 0.1f, 0.05f));
        UIFactory.Button("Back", c, "Back", new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(220, 64), () => { GameManager.Instance.SaveSettings(); CloseModal(); });
    }

    void OpenControls()
    {
        pausePanel.gameObject.SetActive(false);
        RectTransform c = OpenModal("Controls", new Vector2(1150, 820), () => pausePanel.gameObject.SetActive(paused));
        SettingsUI.BuildControls(c, new Color(0.15f, 0.1f, 0.05f));
        UIFactory.Button("Back", c, "Back", new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(220, 64), CloseModal);
    }

    void SetPaused(bool p)
    {
        paused = p;
        pausePanel.gameObject.SetActive(p);
        Time.timeScale = p ? 0f : 1f;
    }

    // ---------- Build ----------

    void Build()
    {
        canvas = UIFactory.CreateCanvas("HUDCanvas", 10);
        canvas.transform.SetParent(transform, false);

        // Inventory bar
        inventoryBar = UIFactory.Panel("InventoryBar", canvas.transform, new Color(0, 0, 0, 0.45f), new Vector2(0.5f, 0f), new Vector2(0, 100), new Vector2(200, 160)).rectTransform;
        Text invTitle = UIFactory.Label("Title", inventoryBar, "INVENTORY", 20, TextAnchor.UpperCenter, new Color(1, 0.85f, 0.6f));
        invTitle.rectTransform.offsetMax = new Vector2(0, 26);

        promptText = UIFactory.Label("Prompt", canvas.transform, "", 34, TextAnchor.MiddleCenter, Color.white);
        promptText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        promptText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        promptText.rectTransform.sizeDelta = new Vector2(1400, 60);
        promptText.rectTransform.anchoredPosition = new Vector2(0, 230);
        promptText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);

        toastText = UIFactory.Label("Toast", canvas.transform, "", 36, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.75f));
        toastText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        toastText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        toastText.rectTransform.sizeDelta = new Vector2(1500, 140);
        toastText.rectTransform.anchoredPosition = new Vector2(0, -260);
        toastText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);

        timerText = UIFactory.Label("Timer", canvas.transform, "", 56, TextAnchor.MiddleCenter, Color.white);
        timerText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        timerText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        timerText.rectTransform.sizeDelta = new Vector2(400, 80);
        timerText.rectTransform.anchoredPosition = new Vector2(0, -60);
        timerText.fontStyle = FontStyle.Bold;
        timerText.gameObject.AddComponent<Outline>().effectColor = Color.black;

        objectiveText = UIFactory.Label("Objective", canvas.transform, "", 26, TextAnchor.UpperLeft, new Color(1f, 0.92f, 0.75f));
        objectiveText.rectTransform.anchorMin = new Vector2(0f, 1f);
        objectiveText.rectTransform.anchorMax = new Vector2(0f, 1f);
        objectiveText.rectTransform.pivot = new Vector2(0f, 1f);
        objectiveText.rectTransform.sizeDelta = new Vector2(620, 400);
        objectiveText.rectTransform.anchoredPosition = new Vector2(30, -30);
        objectiveText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);

        hintText = UIFactory.Label("Controls", canvas.transform, "", 20, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.7f));
        hintText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        hintText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        hintText.rectTransform.sizeDelta = new Vector2(1800, 30);
        hintText.rectTransform.anchoredPosition = new Vector2(0, 16);

        crosshair = UIFactory.Panel("Crosshair", canvas.transform, new Color(1, 1, 1, 0.8f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8));
        crosshair.raycastTarget = false;

        // Modal
        modalRoot = UIFactory.Stretch("Modal", canvas.transform);
        Image dim = modalRoot.gameObject.AddComponent<Image>();
        dim.color = new Color(0, 0, 0, 0.55f);
        Image paper = UIFactory.Panel("Paper", modalRoot, new Color(0.93f, 0.87f, 0.72f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 600));
        paper.gameObject.AddComponent<Outline>().effectColor = new Color(0.35f, 0.22f, 0.1f);
        modalTitle = UIFactory.Label("Title", paper.transform, "", 40, TextAnchor.UpperCenter, new Color(0.3f, 0.12f, 0.05f));
        modalTitle.fontStyle = FontStyle.Bold;
        modalTitle.rectTransform.offsetMax = new Vector2(0, -16);
        modalContent = UIFactory.Stretch("Content", paper.transform);
        modalContent.offsetMax = new Vector2(0, -70);
        modalRoot.gameObject.SetActive(false);

        // Pause
        pausePanel = UIFactory.Stretch("Pause", canvas.transform);
        pausePanel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);
        Text pt = UIFactory.Label("Title", pausePanel, "PAUSED", 80, TextAnchor.MiddleCenter, Color.white);
        pt.rectTransform.anchoredPosition = new Vector2(0, 200);
        UIFactory.Button("Resume", pausePanel, "Resume", new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(380, 80), () => SetPaused(false));
        UIFactory.Button("Settings", pausePanel, "Settings", new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(380, 80), OpenSettings);
        UIFactory.Button("Controls", pausePanel, "Controls", new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(380, 80), OpenControls);
        UIFactory.Button("Menu", pausePanel, "Main Menu", new Vector2(0.5f, 0.5f), new Vector2(0, -240), new Vector2(380, 80), () =>
        {
            SetPaused(false);
            GameManager.Instance.LoadScene(GameManager.MenuScene);
        });
        pausePanel.gameObject.SetActive(false);
    }

    IEnumerator ToastRoutine(string text, float seconds)
    {
        toastText.text = text;
        toastText.color = new Color(1f, 0.95f, 0.75f, 1f);
        yield return new WaitForSeconds(seconds);
        for (float a = 1f; a > 0; a -= Time.deltaTime * 2f)
        {
            toastText.color = new Color(1f, 0.95f, 0.75f, a);
            yield return null;
        }
        toastText.text = "";
    }
}
