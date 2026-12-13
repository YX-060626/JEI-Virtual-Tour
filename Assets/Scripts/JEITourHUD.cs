using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(JEIStructureView))]
public class JEITourHUD : MonoBehaviour
{
    public enum TourMode { FreeExploration, StoryMode }
    enum Page { Main, About, MainControls, Tour, Pause, PauseControls, Settings, Audio }

    public const string GameTitle = "The Missing Archive";
    public const string Tagline = "Recover the past. Restore the light.";

    const float NoticeDuration = 1.4f;
    const float TransitionDuration = .22f;
    static readonly Color Ink = new(.035f, .049f, .075f, .96f);
    static readonly Color Ivory = new(.96f, .93f, .86f);
    static readonly Color Accent = new(.93f, .76f, .47f);
    static readonly Color Body = new(.81f, .84f, .88f);
    static string restartScene;

    JEIStructureView overview;
    JEITourController tour;
    JEIAfterHoursMenuCamera presentation;
    Canvas canvas;
    internal Transform Interface => canvas.transform;
    CanvasGroup main, about, pause, controls, settings, audioSettings, visiblePage;
    readonly (JEIAudioBus bus, Slider slider, TMP_Text value)[] volumeControls = new (JEIAudioBus, Slider, TMP_Text)[4];
    EventSystem eventSystem;
    Notice movementNotice;
    JEILiftController lift;
    JEIRoomInteraction rooms;
    RectTransform promptBar;
    TextMeshProUGUI promptLabel;
    TMP_FontAsset titleFont;
    internal TMP_FontAsset DisplayFont => titleFont;
    Texture2D vignette, roundedTexture;
    Sprite roundedSprite;
    Page page = Page.Main;
    Page settingsReturn = Page.Main;
    bool wasWalking, wasRunning, reloading;
    bool restartOpening;
    JEIStoryGame story;
    float? previousTimeScale;
    int lastMenuFrame = -1;

    public bool IsMenuOpen => isActiveAndEnabled && page != Page.Tour;
    public bool IsMainMenuVisible => isActiveAndEnabled && page == Page.Main;
    public bool Expanded => isActiveAndEnabled && (page == Page.MainControls || page == Page.PauseControls);
    public Camera MenuCamera => presentation?.Camera;
    public bool IsPaused => page == Page.Pause || page == Page.PauseControls || (IsSettingsPage && settingsReturn == Page.Pause);
    public TourMode Mode { get; private set; } = TourMode.FreeExploration;
    internal bool BlocksTourInput => IsMenuOpen || reloading || lastMenuFrame == Time.frameCount || (story && story.BlocksGameplay);
    bool IsSettingsPage => page == Page.Settings || page == Page.Audio;
    bool UsesMenuCamera => page == Page.Main || page == Page.About || page == Page.MainControls ||
        (IsSettingsPage && settingsReturn == Page.Main);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLaunchState() => restartScene = null;

    void Awake()
    {
        overview = GetComponent<JEIStructureView>();
        if (overview.walkPlayer && overview.walkPlayer.TryGetComponent(out tour))
        {
            tour.Menu = this;
            rooms = tour.GetComponent<JEIRoomInteraction>();
        }
        lift = FindFirstObjectByType<JEILiftController>();

        if (restartScene == gameObject.scene.path)
        {
            restartOpening = true;
            restartScene = null;
        }
        BuildCanvas();
    }

    internal void InitializeMenuCamera(Camera overviewCamera)
    {
        presentation = new JEIAfterHoursMenuCamera(overview, overviewCamera);
        SetPresentation(UsesMenuCamera && isActiveAndEnabled);
    }

    void OnEnable() => Show(page);

    System.Collections.IEnumerator Start()
    {
        if (!restartOpening) yield break;
        yield return null;
        BeginTour();
    }

    void OnDisable()
    {
        RestoreTimeScale();
        SetPresentation(false);
        if (canvas) canvas.gameObject.SetActive(false);
        if (!UsesMenuCamera) page = Page.Tour;
    }

    void OnDestroy()
    {
        presentation?.Destroy();
        if (titleFont)
        {
            if (titleFont.material) Destroy(titleFont.material);
            foreach (var atlas in titleFont.atlasTextures)
                if (atlas) Destroy(atlas);
            Destroy(titleFont);
        }
        if (roundedSprite) Destroy(roundedSprite);
        if (roundedTexture) Destroy(roundedTexture);
        if (vignette) Destroy(vignette);
    }

    void Update()
    {
        if (visiblePage)
            visiblePage.alpha = Mathf.MoveTowards(visiblePage.alpha, 1f, Time.unscaledDeltaTime / TransitionDuration);
        presentation?.Tick(Time.unscaledDeltaTime);
        if (reloading) return;
        if (story && story.ConsumesMenuInput) return;

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (page == Page.Main && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            && (!eventSystem || !eventSystem.currentSelectedGameObject))
        {
            lastMenuFrame = Time.frameCount;
            BeginTour();
        }
        else if (keyboard.escapeKey.wasPressedThisFrame)
        {
            lastMenuFrame = Time.frameCount;
            switch (page)
            {
                case Page.Tour: OpenPause(Page.Pause); break;
                case Page.Pause: ResumeTour(); break;
                case Page.PauseControls: Show(Page.Pause); break;
                case Page.Settings: Show(settingsReturn); break;
                case Page.Audio: CloseAudioSettings(); break;
                case Page.About:
                case Page.MainControls: Show(Page.Main); break;
            }
        }
        else if (keyboard.f1Key.wasPressedThisFrame)
        {
            lastMenuFrame = Time.frameCount;
            ToggleHelp();
        }
    }

    void LateUpdate()
    {
        bool walking = overview.IsWalking && tour && !BlocksTourInput;
        if (!walking || !wasWalking) movementNotice.Hide();
        else if (tour.IsRunning != wasRunning) movementNotice.Show(tour.IsRunning ? "RUNNING" : "WALKING");
        if (tour) wasRunning = tour.IsRunning;
        wasWalking = walking;
        movementNotice.Tick();
        SetInteractionPrompt(walking ? CurrentPrompt() : null);
    }

    string CurrentPrompt()
    {
        // One prompt at a time. The archive being examined takes priority over nearby doors.
        if (story && !string.IsNullOrEmpty(story.InteractionPrompt)) return story.InteractionPrompt;
        string door = rooms && rooms.isActiveAndEnabled ? rooms.InteractionPrompt() : null;
        return door ?? (lift && lift.isActiveAndEnabled ? lift.InteractionPrompt() : null);
    }

    void SetInteractionPrompt(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            if (promptBar.gameObject.activeSelf) promptBar.gameObject.SetActive(false);
            return;
        }
        if (!promptBar.gameObject.activeSelf) promptBar.gameObject.SetActive(true);
        if (promptLabel.text == message) return;
        promptLabel.text = message;
        promptBar.sizeDelta = new Vector2(Mathf.Ceil(promptLabel.preferredWidth) + 48f, 58f);
    }

    public void BeginTour() => TryBeginTour(TourMode.FreeExploration);

    // A future mode selector can use the same entry point when Story Mode is available.
    public bool TryBeginTour(TourMode mode)
    {
        if (mode != TourMode.FreeExploration || page != Page.Main || reloading) return false;
        Mode = mode;
        Show(Page.Tour);
        overview.SetWalking(true);
        story = GetComponent<JEIStoryGame>();
        if (!story) story = gameObject.AddComponent<JEIStoryGame>();
        story.BeginStory(overview, this);
        return true;
    }

    public void ToggleHelp()
    {
        if (reloading) return;
        switch (page)
        {
            case Page.Main: Show(Page.MainControls); break;
            case Page.MainControls: Show(Page.Main); break;
            case Page.Tour: OpenPause(Page.PauseControls); break;
            case Page.Pause: Show(Page.PauseControls); break;
            case Page.PauseControls: ResumeTour(); break;
        }
    }

    void OpenPause(Page destination)
    {
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        Show(destination);
    }

    void ResumeTour()
    {
        RestoreTimeScale();
        Show(Page.Tour);
        if (overview.IsWalking)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void ReloadTour(bool restart)
    {
        if (reloading) return;
        string scenePath = gameObject.scene.path;
        var reload = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
        if (reload == null) return;

        reloading = true;
        restartScene = restart ? scenePath : null;
        pause.interactable = false;
    }

    public void ReturnToMainMenu() => ReloadTour(false);

    void RestoreTimeScale()
    {
        if (!previousTimeScale.HasValue) return;
        Time.timeScale = previousTimeScale.Value;
        previousTimeScale = null;
    }

    void Show(Page destination)
    {
        page = destination;
        canvas.gameObject.SetActive(true);
        main.gameObject.SetActive(page == Page.Main);
        about.gameObject.SetActive(page == Page.About);
        pause.gameObject.SetActive(page == Page.Pause);
        controls.gameObject.SetActive(Expanded);
        settings.gameObject.SetActive(page == Page.Settings);
        audioSettings.gameObject.SetActive(page == Page.Audio);
        JEIAudio.SetPaused(IsPaused);
        if (page == Page.Main && !restartOpening) JEIAudio.SetScene(JEIAudioScene.MainMenu);
        if (page == Page.Audio) SyncAudioSettings();

        visiblePage = page switch
        {
            Page.Main => main,
            Page.About => about,
            Page.Pause => pause,
            Page.MainControls or Page.PauseControls => controls,
            Page.Settings => settings,
            Page.Audio => audioSettings,
            _ => null
        };
        if (visiblePage)
        {
            visiblePage.alpha = .35f;
            if (eventSystem)
            {
                var firstButton = visiblePage.GetComponentInChildren<Button>();
                eventSystem.SetSelectedGameObject(firstButton ? firstButton.gameObject : null);
            }
        }
        else if (eventSystem)
        {
            eventSystem.SetSelectedGameObject(null);
        }

        SetPresentation(UsesMenuCamera && isActiveAndEnabled);
        if (IsMenuOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            wasWalking = false;
            movementNotice.Hide();
        }
    }

    void SetPresentation(bool visible)
    {
        if (presentation == null || presentation.IsActive == visible) return;
        if (visible)
        {
            overview.SetMenuCameraActive(true);
            presentation.SetActive(true);
        }
        else
        {
            presentation.SetActive(false);
            overview.SetMenuCameraActive(false);
        }
    }

    void BuildCanvas()
    {
        var root = new GameObject("Tour interface", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        eventSystem = FindFirstObjectByType<EventSystem>();
        if (!eventSystem)
        {
            var events = new GameObject("Tour input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
            eventSystem = events.GetComponent<EventSystem>();
        }

        var font = Resources.Load<Font>("AfterHours/Cinzel");
        if (font) titleFont = TMP_FontAsset.CreateFontAsset(font);
        vignette = MakeVignette();
        roundedTexture = MakeRoundedTexture();
        roundedSprite = Sprite.Create(roundedTexture, new Rect(0, 0, roundedTexture.width, roundedTexture.height),
            new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12, 12, 12, 12));

        main = BuildMain();
        about = BuildAbout();
        pause = BuildPause();
        controls = BuildControls();
        settings = BuildSettings();
        audioSettings = BuildAudioSettings();
        movementNotice = new Notice(canvas.transform, "Movement notice", roundedSprite);

        // The tour canvas scales from 1600 x 900. 30 units give 36 px at 1080p and 72 px at 4K.
        promptBar = Anchor(canvas.transform, "Interaction prompt", new Vector2(.5f, 0f),
            new Vector2(.5f, 0f), new Vector2(0f, 58f), new Vector2(0f, 56f));
        Fill(promptBar, new Color32(12, 16, 20, 222), sprite: roundedSprite);
        promptLabel = Label(promptBar, "Interaction text", 0, 0, 0, 0, 30, JEICinematicUI.Text,
            TextAlignmentOptions.Center, FontStyles.Bold);
        promptLabel.text = string.Empty;
        promptLabel.textWrappingMode = TextWrappingModes.NoWrap;
        promptLabel.rectTransform.anchorMin = Vector2.zero;
        promptLabel.rectTransform.anchorMax = Vector2.one;
        promptBar.gameObject.SetActive(false);
    }

    CanvasGroup BuildMain()
    {
        var screen = CreatePage("Main menu");
        var backing = screen.gameObject.AddComponent<RawImage>();
        backing.texture = vignette;
        backing.raycastTarget = false;

        var header = Anchor(screen.transform, "Game title and tagline", new Vector2(.5f, 1f),
            new Vector2(.5f, 1f), new Vector2(1250, 190), new Vector2(0, -45));
        Title(header, GameTitle, 0, 0, 1250, 116, 80, TextAlignmentOptions.Center);
        Label(header, "Manchester Metropolitan Joint Institute, Hubei University", 0, 105, 1250, 30, 18, Body, TextAlignmentOptions.Center);
        Label(header, Tagline, 0, 137, 1250, 32, 23, Ivory, TextAlignmentOptions.Center, FontStyles.Italic);
        Rule(header, 575, 169, 100);

        var actions = Anchor(screen.transform, "Main actions", new Vector2(.5f, .47f),
            new Vector2(.5f, .5f), new Vector2(390, 326), Vector2.zero);
        AddButton(actions, "Start Game", 0, 0, 390, BeginTour, true);
        AddButton(actions, "About the Game", 0, 84, 390, () => Show(Page.About));
        AddButton(actions, "How to Play", 0, 168, 390, () => Show(Page.MainControls));
        AddButton(actions, "Settings", 0, 252, 390, () => OpenSettings(Page.Main));
        return screen;
    }

    CanvasGroup BuildAbout()
    {
        var screen = CreatePage("About screen");
        var panel = Panel(screen, 790, 564);
        Title(panel, "About the Game", 42, 40, 666, 60, 42);
        Rule(panel, 42, 116, 84);
        Label(panel,
            "Explore the Manchester Metropolitan Joint Institute at Hubei University after closing time. Walk through six floors of classrooms, offices and shared spaces, then climb to the archive beneath the roof.",
            42, 147, 666, 100, 24, Ivory);
        Label(panel,
            "The outage, missing records and encounters with the dean are fictional. The archive contains real photographs supplied for this project.",
            42, 266, 706, 76, 20, Body);
        Label(panel, "Music by Kevin MacLeod (incompetech.com)\nCome Play with Me (USUAN1400042, edited for level and looping)\nUnseen Horrors, Chase Pulse Faster, Bathed in the Light\nCC BY 4.0   https://creativecommons.org/licenses/by/4.0/", 42, 346, 710, 110, 17, Body);
        AddButton(panel, "Back", 42, 475, 170, () => Show(Page.Main));
        return screen;
    }

    CanvasGroup BuildPause()
    {
        var screen = CreatePage("Pause screen");
        var panel = Panel(screen, 490, 566);
        Title(panel, "Game Paused", 38, 31, 414, 61, 44, TextAlignmentOptions.Center);
        Rule(panel, 209, 103, 72);
        AddButton(panel, "Resume Game", 42, 135, 406, ResumeTour, true);
        AddButton(panel, "Restart Game", 42, 215, 406, () => ReloadTour(true));
        AddButton(panel, "How to Play", 42, 295, 406, () => Show(Page.PauseControls));
        AddButton(panel, "Settings", 42, 375, 406, () => OpenSettings(Page.Pause));
        AddButton(panel, "Quit Game", 42, 455, 406, () => ReloadTour(false));
        return screen;
    }

    void OpenSettings(Page returnTo)
    {
        settingsReturn = returnTo;
        Show(Page.Settings);
    }

    void CloseAudioSettings()
    {
        JEIAudio.Save();
        Show(Page.Settings);
    }

    CanvasGroup BuildSettings()
    {
        var screen = CreatePage("Settings screen");
        var panel = Panel(screen, 570, 320);
        Title(panel, "Settings", 42, 37, 480, 65, 42);
        Rule(panel, 42, 115, 68);
        AddButton(panel, "Audio", 42, 141, 486, () => Show(Page.Audio), true);
        AddButton(panel, "Back", 42, 228, 170, () => Show(settingsReturn));
        return screen;
    }

    CanvasGroup BuildAudioSettings()
    {
        var screen = CreatePage("Audio settings");
        var panel = Panel(screen, 764, 513);
        Title(panel, "Audio", 42, 36, 680, 64, 42);
        Rule(panel, 42, 112, 76);
        var rows = new (JEIAudioBus bus, string label)[]
        {
            (JEIAudioBus.Master, "Master Volume"),
            (JEIAudioBus.SFX, "Sound Effects"),
            (JEIAudioBus.Ambience, "Ambient Volume"),
            (JEIAudioBus.UI, "UI Volume")
        };
        for (int i = 0; i < rows.Length; i++)
        {
            (JEIAudioBus bus, string display) = rows[i];
            float y = 145 + i * 60;
            Label(panel, display, 43, y, 252, 42, 25, Ivory, TextAlignmentOptions.MidlineLeft);
            var value = Label(panel, "", 630, y, 90, 42, 24, Accent, TextAlignmentOptions.MidlineRight);
            var slider = BuildVolumeSlider(panel, display + " Slider", y + 4);
            volumeControls[i] = (bus, slider, value);
            slider.onValueChanged.AddListener(level =>
            {
                JEIAudio.SetVolume(bus, level / 100f);
                value.text = level.ToString("0") + "%";
            });
        }
        AddButton(panel, "Back", 42, 394, 166, CloseAudioSettings);
        AddButton(panel, "Restore Defaults", 477, 394, 245, () =>
        {
            JEIAudio.RestoreDefaults();
            SyncAudioSettings();
        });
        return screen;
    }

    static Slider BuildVolumeSlider(RectTransform panel, string name, float y)
    {
        var track = Place(panel, name, 320, y, 286, 34);
        Fill(track, Color.clear, true).canvasRenderer.cullTransparentMesh = false;
        var rail = Anchor(track, "Volume rail", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(286, 4), Vector2.zero);
        Fill(rail, JEICinematicUI.Divider);
        var fill = NewRect(rail, "Current volume");
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        Fill(fill, JEICinematicUI.Accent);
        var handle = Anchor(track, "Volume knob", new Vector2(0, .5f), new Vector2(.5f, .5f),
            new Vector2(15, 21), Vector2.zero);
        var handleImage = Fill(handle, JEICinematicUI.Text);
        var slider = track.gameObject.AddComponent<Slider>();
        slider.maxValue = 100;
        slider.wholeNumbers = true;
        slider.targetGraphic = handleImage;
        slider.fillRect = fill;
        slider.handleRect = handle;
        JEIAudioUI.Bind(slider);
        return slider;
    }

    void SyncAudioSettings()
    {
        foreach (var (bus, slider, value) in volumeControls)
        {
            int percent = Mathf.RoundToInt(JEIAudio.GetVolume(bus) * 100);
            slider.SetValueWithoutNotify(percent);
            value.text = percent + "%";
        }
    }

    CanvasGroup BuildControls()
    {
        var screen = CreatePage("Controls screen");
        var panel = Panel(screen, 820, 830);
        Title(panel, "How to Play", 40, 34, 740, 60, 42);
        Rule(panel, 42, 104, 80);

        int floors = overview.floors.Length;
        var rows = new (string key, string action)[]
        {
            ("WASD / MOUSE", "Move and look around"),
            ("SHIFT / SPACE", "Toggle walk or run / jump"),
            ("STAMINA", "Recover by walking. Save your sprint for an escape."),
            ("DEAN GAO", "Break sight on 2F–3F. Leave the floor on 4F–5F."),
            ("V", "Switch between first-person and third-person views"),
            ("F", "Open or close a nearby room door"),
            ($"E / 1–{(lift ? lift.FloorCount : floors)}", "Call the lift / choose a floor inside"),
            ("G / T", "Interact with archives / toggle flashlight"),
            ("J / M", "Open archive journal / full map"),
            ("TAB", "Switch between walking and building overview"),
            ("DRAG / SCROLL", "Orbit and zoom in the overview"),
            ($"1–{floors} / 0", "Show one floor / show all floors in the overview"),
            ("R", "Show or hide the roof in the overview"),
            ("ESC / F1", "Open the pause menu / open controls"),
            ("F2 / F3", "Switch render quality / show performance")
        };
        float y = 133;
        foreach (var row in rows)
        {
            if (row.key == "R" && !overview.CanToggleRoof) continue;
            Label(panel, row.key, 42, y, 176, 29, 18, Accent, style: FontStyles.Bold);
            Label(panel, row.action, 234, y, 544, 29, 20, Ivory);
            y += 37;
        }
        AddButton(panel, "Back", 42, y + 19, 170,
            () => Show(page == Page.PauseControls ? Page.Pause : Page.Main));
        return screen;
    }

    CanvasGroup CreatePage(string name)
    {
        var rect = NewRect(canvas.transform, name);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect.gameObject.AddComponent<CanvasGroup>();
    }

    RectTransform Panel(CanvasGroup screen, float width, float height)
    {
        Fill((RectTransform)screen.transform, new Color(.012f, .02f, .039f, .67f));
        var panel = Anchor(screen.transform, "Panel", Vector2.one * .5f,
            Vector2.one * .5f, new Vector2(width, height), Vector2.zero);
        Fill(panel, Ink, sprite: roundedSprite);
        return panel;
    }

    void AddButton(RectTransform parent, string text, float x, float y, float width,
        UnityAction action, bool primary = false)
    {
        const float height = 64f;
        var rect = Place(parent, text, x, y, width, height);
        var image = Fill(rect, Color.white, true, roundedSprite);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
        var colors = button.colors;
        colors.normalColor = primary ? new Color(.36f, .27f, .15f, .98f) : new Color(.045f, .072f, .12f, .92f);
        colors.highlightedColor = primary ? new Color(.51f, .39f, .23f) : new Color(.156f, .211f, .293f);
        colors.selectedColor = primary ? new Color(.41f, .31f, .18f) : new Color(.111f, .156f, .227f);
        colors.pressedColor = primary ? new Color(.27f, .17f, .09f) : new Color(.11f, .115f, .15f);
        colors.disabledColor = new Color(.15f, .16f, .21f, .65f);
        colors.fadeDuration = .15f;
        button.colors = colors;
        JEIAudioUI.Bind(button);
        button.onClick.AddListener(action);
        Label(rect, text, 0, 0, width, height, 24, Ivory, TextAlignmentOptions.Center, FontStyles.Bold);
        Rule(rect, (width - 38f) * .5f, height - 5, 38);
    }

    void Title(RectTransform parent, string text, float x, float y, float width, float height, int size,
        TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
    {
        var label = Label(parent, text, x, y, width, height, size, Ivory, alignment);
        if (titleFont) label.font = titleFont;
        label.characterSpacing = 1.4f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    static void Rule(RectTransform parent, float x, float y, float width) =>
        Fill(Place(parent, "Gold rule", x, y, width, 1.5f), Accent);

    static TextMeshProUGUI Label(RectTransform parent, string text, float x, float y, float width,
        float height, int size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft,
        FontStyles style = FontStyles.Normal)
    {
        var label = Place(parent, text, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = TMP_Settings.defaultFontAsset;
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    static Image Fill(RectTransform rect, Color color, bool interactive = false, Sprite sprite = null)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = interactive;
        if (sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
        }
        return image;
    }

    static RectTransform NewRect(Transform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    static RectTransform Anchor(Transform parent, string name, Vector2 anchor, Vector2 pivot,
        Vector2 size, Vector2 position)
    {
        var rect = NewRect(parent, name);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    static RectTransform Place(RectTransform parent, string name, float x, float y, float width, float height) =>
        Anchor(parent, name, Vector2.up, Vector2.up, new Vector2(width, height), new Vector2(x, -y));

    static Texture2D MakeVignette()
    {
        const int size = 96;
        var image = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (size - 1f);
            float vertical = Mathf.Max(Mathf.Pow(v, 5) * .78f, Mathf.Pow(1 - v, 4) * .72f);
            for (int x = 0; x < size; x++)
            {
                float edge = Mathf.Pow(Mathf.Abs(x / (size - 1f) - .5f) * 2f, 3) * .45f;
                pixels[y * size + x] = new Color(.013f, .021f, .047f, Mathf.Clamp01(.07f + vertical + edge));
            }
        }
        image.SetPixels32(pixels);
        image.Apply(false, true);
        return image;
    }

    static Texture2D MakeRoundedTexture()
    {
        const int size = 40;
        const float radius = 10f;
        var image = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x + .5f - size * .5f) - size * .5f + radius + 1);
            float dy = Mathf.Max(0f, Mathf.Abs(y + .5f - size * .5f) - size * .5f + radius + 1);
            float edge = radius - Mathf.Sqrt(dx * dx + dy * dy);
            float shade = Mathf.Lerp(.88f, 1f, y / (size - 1f));
            pixels[y * size + x] = new Color(shade, shade, shade, Mathf.Clamp01(edge + .5f));
        }
        image.SetPixels32(pixels);
        image.Apply(false, true);
        return image;
    }

    sealed class Notice
    {
        const float Width = 258;
        const float Height = 44;
        readonly RectTransform rect;
        readonly CanvasGroup group;
        readonly TextMeshProUGUI label;
        float hideAt;

        public Notice(Transform parent, string name, Sprite sprite)
        {
            rect = Anchor(parent, name, new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                new Vector2(Width, Height), new Vector2(0f, -26f));
            Fill(rect, Ink, sprite: sprite);
            group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            label = Label(rect, "", 0, 0, Width, Height, 20, Ivory, TextAlignmentOptions.Center, FontStyles.Bold);
            label.characterSpacing = 2f;
            Hide();
        }

        public void Show(string message)
        {
            label.text = message;
            hideAt = Time.unscaledTime + NoticeDuration;
            rect.gameObject.SetActive(true);
        }

        public void Hide() => rect.gameObject.SetActive(false);

        public void Tick()
        {
            if (!rect.gameObject.activeSelf) return;
            float remaining = hideAt - Time.unscaledTime;
            if (remaining <= 0f)
            {
                Hide();
                return;
            }
            group.alpha = Mathf.Clamp01(remaining / .25f);
        }
    }
}
