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
public partial class JEITourHUD : MonoBehaviour
{
    public enum TourMode { FreeExploration, StoryMode }
    enum Page { Main, Team, Credits, MainControls, Tour, Pause, PauseControls, Settings, Audio }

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
    CanvasGroup main, team, credits, pause, controls, settings, audioSettings, visiblePage;
    readonly (JEIAudioBus bus, Slider slider, TMP_Text value)[] volumeControls = new (JEIAudioBus, Slider, TMP_Text)[4];
    EventSystem eventSystem;
    Notice statusNotice;
    JEITourPerformance performance;
    RectTransform statsPanel;
    TextMeshProUGUI statsLabel;
    JEILiftController lift;
    internal JEILiftController Lift => lift;
    JEIRoomInteraction rooms;
    RectTransform promptBar;
    TextMeshProUGUI promptLabel;
    TMP_FontAsset titleFont;
    internal TMP_FontAsset DisplayFont => titleFont;
    Texture2D vignette, roundedTexture;
    Sprite roundedSprite;
    Page page = Page.Main;
    Page settingsReturn = Page.Main;
    bool wasWalking, wasRunning, wasThirdPerson, reloading;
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
    bool UsesMenuCamera => page == Page.Main || page == Page.Team || page == Page.Credits || page == Page.MainControls ||
        (IsSettingsPage && settingsReturn == Page.Main);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLaunchState() => restartScene = null;

    void Awake()
    {
        overview = GetComponent<JEIStructureView>();
        performance = GetComponent<JEITourPerformance>();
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
        if (guideRing) Destroy(guideRing);
        if (guideLungs) Destroy(guideLungs);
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
                case Page.Credits: Show(Page.Team); break;
                case Page.Team:
                case Page.MainControls: Show(Page.Main); break;
            }
        }
        else if (page == Page.Team)
        {
            if (keyboard.leftArrowKey.wasPressedThisFrame) TurnTeamPage(-1);
            else if (keyboard.rightArrowKey.wasPressedThisFrame) TurnTeamPage(1);
        }
        else if (keyboard.f1Key.wasPressedThisFrame)
        {
            lastMenuFrame = Time.frameCount;
            ToggleHelp();
        }
    }

    void LateUpdate()
    {
        bool blocked = BlocksTourInput;
        bool walking = overview.IsWalking && tour && !blocked;
        if (blocked) statusNotice.Hide();
        else if (walking && wasWalking)
        {
            if (tour.IsThirdPerson != wasThirdPerson)
                statusNotice.Show(tour.IsThirdPerson ? "THIRD PERSON" : "FIRST PERSON");
            else if (tour.IsRunning != wasRunning)
                statusNotice.Show(tour.IsRunning ? "RUNNING" : "WALKING");
        }
        if (tour)
        {
            wasRunning = tour.IsRunning;
            wasThirdPerson = tour.IsThirdPerson;
        }
        wasWalking = walking;
        statusNotice.Tick();
        UpdateStatsPanel(!blocked && performance && performance.StatsVisible);
        SetInteractionPrompt(walking ? CurrentPrompt() : null);
    }

    internal void ShowDisplayNotice(string text) => statusNotice.Show(text, 2.8f);

    void UpdateStatsPanel(bool visible)
    {
        if (visible && !statsPanel)
        {
            statsPanel = Anchor(canvas.transform, "Performance stats", Vector2.one, Vector2.one,
                new Vector2(410, 130), new Vector2(-24, -18));
            Fill(statsPanel, Ink, sprite: roundedSprite);
            statsLabel = Label(statsPanel, "Frame rate", 18, 0, 374, 130, 23, Ivory, TextAlignmentOptions.MidlineLeft);
            statsLabel.textWrappingMode = TextWrappingModes.NoWrap;
        }
        if (!statsPanel) return;
        if (statsPanel.gameObject.activeSelf != visible) statsPanel.gameObject.SetActive(visible);
        if (visible && statsLabel.text != performance.StatsText) statsLabel.text = performance.StatsText;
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
        if (page == Page.Team)
        {
            if (!team) team = BuildTeam();
            SetTeamPage(0);
        }
        if (team) team.gameObject.SetActive(page == Page.Team);
        if (page == Page.Credits && !credits) credits = BuildCredits();
        if (credits) credits.gameObject.SetActive(page == Page.Credits);
        pause.gameObject.SetActive(page == Page.Pause);
        if (Expanded)
        {
            if (!controls) controls = BuildControls();
            // Keep bright world-space displays and the flashlight out of the paused guide.
            guideBackdrop.color = page == Page.PauseControls
                ? new Color32(10, 17, 28, 255)
                : new Color32(7, 14, 24, 241);
        }
        if (controls) controls.gameObject.SetActive(Expanded);
        settings.gameObject.SetActive(page == Page.Settings);
        audioSettings.gameObject.SetActive(page == Page.Audio);
        JEIAudio.SetPaused(IsPaused);
        if (page == Page.Main && !restartOpening) JEIAudio.SetScene(JEIAudioScene.MainMenu);
        if (page == Page.Audio) SyncAudioSettings();

        visiblePage = page switch
        {
            Page.Main => main,
            Page.Team => team,
            Page.Credits => credits,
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
            statusNotice.Hide();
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
        pause = BuildPause();
        settings = BuildSettings();
        audioSettings = BuildAudioSettings();
        statusNotice = new Notice(canvas.transform, "Status notice", roundedSprite);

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
        AddButton(actions, "Development Team", 0, 84, 390, () => Show(Page.Team));
        AddButton(actions, "How to Play", 0, 168, 390, () => Show(Page.MainControls));
        AddButton(actions, "Settings", 0, 252, 390, () => OpenSettings(Page.Main));
        return screen;
    }

    CanvasGroup BuildCredits()
    {
        var screen = CreatePage("Project credits");
        var panel = Panel(screen, 790, 564);
        Title(panel, "Project Credits", 42, 40, 706, 60, 42);
        Rule(panel, 42, 116, 84);
        Label(panel,
            "Explore the six floors of the Manchester Metropolitan Joint Institute at Hubei University after dark and recover its photographic archive.",
            42, 143, 706, 114, 24, Ivory);
        Label(panel,
            "The photographs are real. The power outage, missing records and encounters with the dean are fictional.",
            42, 268, 706, 70, 20, Body);
        Label(panel, "Music by Kevin MacLeod (incompetech.com)\nCome Play with Me (USUAN1400042, edited for level and looping)\nUnseen Horrors, Chase Pulse Faster, Bathed in the Light\nCC BY 4.0   https://creativecommons.org/licenses/by/4.0/", 42, 346, 710, 110, 17, Body);
        AddButton(panel, "Back", 42, 475, 170, () => Show(Page.Team));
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

    Texture2D guideRing, guideLungs;
    Image guideBackdrop;

    CanvasGroup BuildControls()
    {
        var screen = CreatePage("Controls screen");
        var canvasRect = (RectTransform)screen.transform;
        guideBackdrop = Fill(canvasRect, Color.white);
        var shade = Place(canvasRect, "Guide vignette", 0, 0, 0, 0);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.offsetMin = shade.offsetMax = Vector2.zero;
        var veil = shade.gameObject.AddComponent<RawImage>();
        veil.texture = vignette;
        veil.raycastTarget = false;

        // Expand fits this entire spread, including the outer margins, at any aspect ratio.
        var pageRect = Anchor(canvasRect, "Guide", Vector2.one * .5f, Vector2.one * .5f,
            new Vector2(1600, 900), Vector2.zero);
        var art = pageRect.gameObject.AddComponent<JEIGuideArt>();
        art.SetAllDirty();
        var gold = new Color32(232, 199, 145, 255);
        var red = new Color32(255, 134, 120, 255);
        var text = new Color32(218, 224, 232, 255);
        void Heading(string value, float x, float y, Color color, int size = 23)
        {
            var heading = Label(pageRect, value, x, y, 465, 36, size, color,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            heading.characterSpacing = 5;
        }
        void Paragraph(string value, float x, float y, float width, float height)
        {
            var body = Label(pageRect, value, x, y, width, height, 22, text);
            body.lineSpacing = 6;
        }
        var series = Label(pageRect, GameTitle.ToUpperInvariant(), 140, 30, 460, 30, 16, gold,
            TextAlignmentOptions.MidlineLeft);
        series.characterSpacing = 15;
        Title(pageRect, "How to Play", 74, 52, 698, 81, 59, TextAlignmentOptions.MidlineLeft);

        Heading("YOUR MISSION", 156, 170, gold);
        Paragraph("Explore the JEI building and recover all <color=#F4D39A>29 photographs</color>.\nRestore the digital archive on <color=#F4D39A>Floor 6</color>.",
            156, 211, 615, 66);
        Heading("EXPLORE & SOLVE", 156, 294, gold);
        Paragraph("Find glowing papers and view every photo in each set.\nSearch notes and objects for clues to solve puzzles.",
            156, 335, 615, 67);

        // Captured from the same serious prefab and emissive eyes used in the tour.
        var image = Place(pageRect, "Dean Gao portrait", 95, 422, 136, 170).gameObject.AddComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>("AfterHours/DeanGuide");
        image.raycastTarget = false;
        Heading("BEWARE OF THE DEAN", 256, 422, red);
        Paragraph("<color=#FF9B89>Red eyes mean danger.</color> Dean Gao can see you\nand hear your footsteps. Walk quietly and use\nwalls or corners to break her line of sight.\nChange floors to escape a chase.",
            256, 464, 510, 136);

        guideRing = JEIDeanHUD.CreateMask(JEIDeanHUD.RingMask);
        guideLungs = JEIDeanHUD.CreateMask(JEIDeanHUD.LungMask);
        void Gauge(string name, Texture2D mask, float size)
        {
            var part = Place(pageRect, name, 109 - size * .5f, 661 - size * .5f, size, size)
                .gameObject.AddComponent<RawImage>();
            part.texture = mask;
            part.color = new Color32(209, 235, 248, 255);
            part.raycastTarget = false;
        }
        Gauge("Stamina ring", guideRing, 66);
        Gauge("Lungs", guideLungs, 48);
        Heading("MANAGE YOUR STAMINA", 156, 623, gold);
        Paragraph("Running drains stamina. Walk or rest to recover.\nAt zero, you can’t run again until you reach 30%.\nGetting caught sends you back to a checkpoint.\nYou keep every completed set of photographs.",
            156, 662, 615, 122);

        Heading("CONTROLS", 925, 170, gold);
        void Key(string key, string action, float x, float y, float gap = 104, float width = 216)
        {
            float w = key.Length switch { 1 => 42, 2 => 52, 3 => 64, _ => 88 };
            var cap = Place(pageRect, "Key " + key, x, y, w, 36);
            Fill(cap, new Color32(92, 108, 126, 255), sprite: roundedSprite);
            Fill(Place(cap, "Key face", 1, 1, w - 2, 32), new Color32(26, 39, 55, 255), sprite: roundedSprite);
            var legend = Label(cap, key, 0, 0, w, 33, 17, Ivory, TextAlignmentOptions.Center, FontStyles.Bold);
            legend.characterSpacing = 3;
            Label(pageRect, action, x + gap, y - 2, width, 38, 21, text, TextAlignmentOptions.MidlineLeft);
        }

        const float left = 866, right = 1215;
        Key("WASD", "Move", left, 225);
        Key("MOUSE", "Look around", left, 274);
        Key("SHIFT", "Toggle walk / run", left, 323);
        Key("SPACE", "Jump", left, 372);
        Key("V", "1st / 3rd person", left, 421);
        Key("T", "Toggle flashlight", left, 470);
        Key("F", "Open / close door", left, 519);

        Key("E", "Use item / call lift", right, 225, 82);
        if (lift) Key($"1–{lift.FloorCount}", "Select lift floor", right, 274, 82);
        Key("G", "Archive / terminal", right, 323, 82);
        Key("J", "Archive journal", right, 372, 82);
        Key("M", "Full map", right, 421, 82);
        Key("TAB", "Building overview", right, 470, 82);
        Key("ESC", "Pause / close", right, 519, 82);

        Fill(Place(pageRect, "Overview divider", 866, 582, 658, 1), new Color32(144,165,187,78));
        Heading("IN BUILDING OVERVIEW", left, 598, gold, 17);
        Key("DRAG", "Orbit", left, 645);
        Key("WHEEL", "Zoom", left, 700);
        Key($"1–{overview.floors.Length}", "Isolate floor", right, 645, 82);
        Key("0", "All floors", right, 700, 56, 100);
        if (overview.CanToggleRoof) Key("R", "Roof", 1390, 700, 55, 80);

        AddButton(pageRect, "Back", 76, 808, 180,
            () => Show(page == Page.PauseControls ? Page.Pause : Page.Main));
        Key("F1", "How to Play", 866, 822, 66, 144);
        Key("P", "Switch quality", 1100, 822, 56, 156);
        Key("O", "Toggle FPS", 1320, 822, 56, 148);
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

    Button AddButton(RectTransform parent, string text, float x, float y, float width,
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
        return button;
    }

    TextMeshProUGUI Title(RectTransform parent, string text, float x, float y, float width, float height, int size,
        TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
    {
        var label = Label(parent, text, x, y, width, height, size, Ivory, alignment);
        if (titleFont) label.font = titleFont;
        label.characterSpacing = 1.4f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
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
        const float Width = 394;
        const float Height = 62;
        readonly RectTransform rect;
        readonly CanvasGroup group;
        readonly TextMeshProUGUI label;
        float hideAt;

        public Notice(Transform parent, string name, Sprite sprite)
        {
            rect = Anchor(parent, name, new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                new Vector2(Width, Height), new Vector2(0f, -16f));
            Fill(rect, Ink, sprite: sprite);
            group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            label = Label(rect, "", 0, 0, Width, Height, 32, Ivory, TextAlignmentOptions.Center, FontStyles.Bold);
            label.characterSpacing = 2f;
            Hide();
        }

        public void Show(string message, float duration = NoticeDuration)
        {
            label.text = message;
            hideAt = Time.unscaledTime + duration;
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
