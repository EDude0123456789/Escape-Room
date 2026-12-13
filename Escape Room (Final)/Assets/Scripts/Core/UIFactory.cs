using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Small helpers for building uGUI from code.
public static class UIFactory
{
    static Font font;

    public static Font DefaultFont
    {
        get
        {
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    public static Canvas CreateCanvas(string name, int sortOrder)
    {
        EnsureEventSystem();
        GameObject go = new GameObject(name);
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = sortOrder;
        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return c;
    }

    public static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null)
            return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();
    }

    public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(string name, Transform parent)
    {
        RectTransform rt = Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        return rt;
    }

    public static Image Panel(string name, Transform parent, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = Rect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        return img;
    }

    public static Text Label(string name, Transform parent, string text, int size, TextAnchor align, Color color)
    {
        RectTransform rt = Stretch(name, parent);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = DefaultFont;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    public static Button Button(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, int fontSize = 32)
    {
        Image img = Panel(name, parent, new Color(0.16f, 0.12f, 0.10f, 0.92f), anchor, pos, size);
        Outline o = img.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.85f, 0.65f, 0.3f, 0.8f);
        o.effectDistance = new Vector2(2, -2);
        Button b = img.gameObject.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1.3f, 1.2f, 1.0f);
        cb.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        cb.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
        b.colors = cb;
        b.targetGraphic = img;
        Text t = Label("Label", img.transform, label, fontSize, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.8f));
        if (onClick != null)
        {
            b.onClick.AddListener(() => GameManager.Instance.PlaySfx("click", 0.6f));
            b.onClick.AddListener(onClick);
        }
        return b;
    }

    public static InputField Input(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize = 40)
    {
        Image bg = Panel(name, parent, new Color(0.95f, 0.92f, 0.85f, 1f), anchor, pos, size);
        Text text = Label("Text", bg.transform, "", fontSize, TextAnchor.MiddleCenter, Color.black);
        text.supportRichText = false;
        Text placeholder = Label("Placeholder", bg.transform, "...", fontSize, TextAnchor.MiddleCenter, new Color(0, 0, 0, 0.35f));
        InputField f = bg.gameObject.AddComponent<InputField>();
        f.textComponent = text;
        f.placeholder = placeholder;
        f.targetGraphic = bg;
        return f;
    }

    public static Slider Slider(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float min, float max, float value)
    {
        RectTransform root = Rect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size);
        Image bg = Panel("Background", root, new Color(0.08f, 0.06f, 0.05f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.x, 14));

        RectTransform fillArea = Rect("Fill Area", root, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, 14));
        RectTransform fill = Rect("Fill", fillArea, Vector2.zero, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 0));
        fill.gameObject.AddComponent<Image>().color = new Color(0.9f, 0.62f, 0.25f);

        RectTransform handleArea = Rect("Handle Slide Area", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, 0));
        RectTransform handle = Rect("Handle", handleArea, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 36));
        Image hImg = handle.gameObject.AddComponent<Image>();
        hImg.color = new Color(1f, 0.92f, 0.8f);

        Slider sl = root.gameObject.AddComponent<Slider>();
        sl.fillRect = fill;
        sl.handleRect = handle;
        sl.targetGraphic = hImg;
        sl.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        sl.minValue = min;
        sl.maxValue = max;
        sl.value = value;
        return sl;
    }
}
