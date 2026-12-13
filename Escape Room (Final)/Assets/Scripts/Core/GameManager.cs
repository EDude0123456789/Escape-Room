using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Lives for the whole game (DontDestroyOnLoad). Owns the save data,
// inventory, selected item, music and sound effects, and scene changes.
public class GameManager : MonoBehaviour
{
    public const string MenuScene = "MainMenu";
    public const string Level1Scene = "EscapeRoom";
    public const string Level2Scene = "Outdoor";

    static GameManager instance;

    public static GameManager Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("GameManager");
                instance = go.AddComponent<GameManager>();
                DontDestroyOnLoad(go);
            }
            return instance;
        }
    }

    public SaveData Data { get; private set; }

    // Item the player clicked in the inventory bar (null if none).
    public string SelectedItem { get; private set; }

    public event Action InventoryChanged;
    public event Action SelectionChanged;

    AudioSource musicSource;
    AudioSource sfxSource;
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    string currentMusic;

    CanvasGroup fader;
    bool loading;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        Data = SaveSystem.Load();

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.volume = 0.5f;
        musicSource.playOnAwake = false;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;

        BuildFader();
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Base volumes of the scene's own audio sources (fire, wind, smoke...)
    readonly Dictionary<AudioSource, float> sceneSources = new Dictionary<AudioSource, float>();

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        sceneSources.Clear();
        foreach (AudioSource a in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.gameObject != gameObject) sceneSources[a] = a.volume;
        ApplyVolumes();
        SelectedItem = null;
        SelectionChanged?.Invoke();

        switch (scene.name)
        {
            case MenuScene: PlayMusic("music_menu"); break;
            case Level1Scene: PlayMusic("music_room"); break;
            case Level2Scene: PlayMusic("music_outdoor"); break;
        }
    }

    // ---------- Audio ----------

    public AudioClip Clip(string name)
    {
        if (!clips.TryGetValue(name, out AudioClip c))
        {
            c = Resources.Load<AudioClip>("Audio/" + name);
            clips[name] = c;
        }
        return c;
    }

    public void PlaySfx(string name, float volume = 1f)
    {
        AudioClip c = Clip(name);
        if (c != null)
            sfxSource.PlayOneShot(c, volume * Data.sfxVolume);
    }

    public void PlayMusic(string name)
    {
        currentMusic = name;
        AudioClip c = Clip(name);
        if (musicSource.clip != c)
        {
            musicSource.clip = c;
            if (Data.musicOn && c != null)
                musicSource.Play();
        }
        ApplyMusicSetting();
    }

    // ---------- Volume settings ----------

    // Master -> AudioListener, Music -> menu/level music, Effects -> one-shot
    // sounds, Ambience -> looping sounds placed in the scene (fire, wind).
    public void ApplyVolumes()
    {
        AudioListener.volume = Data.masterVolume;
        musicSource.volume = 0.5f * Data.musicVolume;
        foreach (KeyValuePair<AudioSource, float> kv in sceneSources)
        {
            if (kv.Key == null) continue;
            kv.Key.volume = kv.Value * (kv.Key.loop ? Data.ambientVolume : Data.sfxVolume);
        }
    }

    public void SetVolume(string category, float value)
    {
        switch (category)
        {
            case "master": Data.masterVolume = value; break;
            case "music": Data.musicVolume = value; break;
            case "sfx": Data.sfxVolume = value; break;
            case "ambient": Data.ambientVolume = value; break;
        }
        ApplyVolumes();
    }

    public void SetSensitivity(float value)
    {
        Data.mouseSensitivity = value;
    }

    // Sliders call Set* continuously; this writes the save once they let go.
    public void SaveSettings()
    {
        SaveSystem.Save(Data);
    }

    public void SetMusic(bool on)
    {
        Data.musicOn = on;
        SaveSystem.Save(Data);
        ApplyMusicSetting();
    }

    void ApplyMusicSetting()
    {
        if (Data.musicOn)
        {
            if (!musicSource.isPlaying && musicSource.clip != null)
                musicSource.Play();
        }
        else
        {
            musicSource.Stop();
        }
    }

    // ---------- Inventory ----------

    public bool HasItem(string id) => Data.inventory.Contains(id);

    public int CountItem(string id)
    {
        int n = 0;
        foreach (string s in Data.inventory)
            if (s == id) n++;
        return n;
    }

    public void AddItem(string id, bool playSound = true)
    {
        Data.inventory.Add(id);
        SaveSystem.Save(Data);
        if (playSound) PlaySfx("pickup");
        InventoryChanged?.Invoke();
    }

    public void RemoveItem(string id, int count = 1)
    {
        for (int i = 0; i < count; i++)
            Data.inventory.Remove(id);
        if (SelectedItem == id && !HasItem(id))
            SelectItem(null);
        SaveSystem.Save(Data);
        InventoryChanged?.Invoke();
    }

    // A fresh run of the lodge starts with empty pockets.
    public void ClearInventory()
    {
        Data.inventory.Clear();
        SelectedItem = null;
        SaveSystem.Save(Data);
        InventoryChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    public void SelectItem(string id)
    {
        SelectedItem = (SelectedItem == id) ? null : id;
        PlaySfx("click", 0.6f);
        SelectionChanged?.Invoke();
    }

    public bool IsSelected(string id) => SelectedItem == id;

    // ---------- Progress ----------

    public void UnlockLevel2()
    {
        Data.level1Complete = true;
        Data.level2Unlocked = true;
        SaveSystem.Save(Data);
    }

    public void CompleteGame()
    {
        Data.level2Complete = true;
        Data.gameComplete = true;
        SaveSystem.Save(Data);
    }

    // Clears progress and inventory, locks Level 2, restores default settings.
    public void ResetToFactoryDefaults()
    {
        SaveSystem.Delete();
        Data = new SaveData();
        SaveSystem.Save(Data);
        SelectedItem = null;
        ApplyMusicSetting();
        ApplyVolumes();
        InventoryChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    // ---------- Scenes ----------

    public void LoadScene(string sceneName)
    {
        if (!loading)
            StartCoroutine(LoadRoutine(sceneName));
    }

    IEnumerator LoadRoutine(string sceneName)
    {
        loading = true;
        Time.timeScale = 1f;
        PlaySfx("transition", 0.8f);

        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
        {
            fader.alpha = t;
            yield return null;
        }
        fader.alpha = 1f;

        yield return SceneManager.LoadSceneAsync(sceneName);

        for (float t = 1f; t > 0; t -= Time.unscaledDeltaTime / 0.5f)
        {
            fader.alpha = t;
            yield return null;
        }
        fader.alpha = 0f;
        loading = false;
    }

    void BuildFader()
    {
        GameObject canvasGo = new GameObject("FadeCanvas");
        canvasGo.transform.SetParent(transform);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        fader = canvasGo.AddComponent<CanvasGroup>();
        fader.alpha = 0f;
        fader.blocksRaycasts = false;
        fader.interactable = false;

        GameObject img = new GameObject("Black");
        img.transform.SetParent(canvasGo.transform, false);
        Image i = img.AddComponent<Image>();
        i.color = Color.black;
        i.raycastTarget = false;
        RectTransform rt = img.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
