using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Full-screen photo viewer and collection journal.</summary>
public sealed class JEIArchiveUI : MonoBehaviour
{
    const float PhotoFadeDuration = .24f;
    const float CaptionGradientHeight = .34f;
    JEIArchivePhoto[][] photos;
    JEIArchiveProgress progress;
    Action onClose;
    Canvas canvas;
    RectTransform viewer, journal;
    RawImage photograph, outgoingPhotograph, captionGradient;
    AspectRatioFitter imageFit, outgoingFit;
    CanvasGroup photoBlend;
    TMP_Text photoCategory, photoTitle, photoDescription, photoNumber, journalProgress, infoButtonText;
    RectTransform caption, journalItems;
    Button previousPhoto, nextPhoto;
    Texture2D gradientTexture;
    Sprite closeIcon, arrowIcon;
    float fadeStartedAt;
    int selectedGroup, selectedIndex;
    bool fromJournal, showDescription = true;

    public bool IsOpen => canvas && canvas.gameObject.activeSelf;
    public event Action<int> PhotographRecovered;

    public void Initialize(JEIArchivePhoto[][] catalog, JEIArchiveProgress state, Action closed)
    {
        if (canvas) throw new InvalidOperationException("The archive interface is already initialized.");
        photos = catalog ?? throw new ArgumentNullException(nameof(catalog));
        progress = state ?? throw new ArgumentNullException(nameof(state));
        onClose = closed;
        BuildInterface();
        canvas.gameObject.SetActive(false);
    }

    public void OpenSet(int group)
    {
        if (group < 0 || group >= photos.Length || photos[group].Length == 0 || !progress.IsAvailable(group)) return;
        selectedGroup = group;
        selectedIndex = Mathf.Clamp(progress.FirstUnseen(group), 0, photos[group].Length - 1);
        fromJournal = false;
        ShowViewer();
    }

    public void OpenJournal()
    {
        EnsureReady();
        ReleasePhotograph();
        canvas.gameObject.SetActive(true);
        viewer.gameObject.SetActive(false);
        journal.gameObject.SetActive(true);
        RebuildJournal();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void HandleInput()
    {
        if (!IsOpen || Keyboard.current == null) return;
        var keyboard = Keyboard.current;
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }
        if (!viewer.gameObject.activeSelf) return;
        if (keyboard.leftArrowKey.wasPressedThisFrame) Navigate(-1);
        else if (keyboard.rightArrowKey.wasPressedThisFrame) Navigate(1);
    }

    public void Close()
    {
        if (!IsOpen) return;
        JEIAudio.Play(JEISound.UIClick);
        if (viewer.gameObject.activeSelf && fromJournal)
        {
            fromJournal = false;
            OpenJournal();
            return;
        }
        ReleasePhotograph();
        canvas.gameObject.SetActive(false);
        onClose?.Invoke();
    }

    void ShowViewer()
    {
        EnsureReady();
        canvas.gameObject.SetActive(true);
        journal.gameObject.SetActive(false);
        viewer.gameObject.SetActive(true);
        showDescription = true;
        SetDescriptionVisible();
        DisplayPhoto();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void DisplayPhoto(bool turningPage = false)
    {
        var photo = photos[selectedGroup][selectedIndex];
        var texture = photo.texture;
        var previous = photograph.texture;
        var older = outgoingPhotograph.texture;
        outgoingPhotograph.texture = previous != texture ? previous : null;
        outgoingPhotograph.enabled = outgoingPhotograph.texture;
        outgoingFit.aspectRatio = previous ? (float)previous.width / previous.height : 1f;
        photograph.texture = texture;
        photograph.enabled = texture;
        if (older && older != previous && older != texture) Resources.UnloadAsset(older);
        imageFit.aspectRatio = texture ? (float)texture.width / texture.height : 1f;
        fadeStartedAt = Time.unscaledTime;
        photoBlend.alpha = 0f;
        string category = JEIArchiveCatalog.CategoryNames[photo.category].ToUpperInvariant();
        photoCategory.text = photo.year > 0 ? $"{category}  /  {photo.year}" : category;
        photoTitle.text = photo.title;
        photoDescription.text = texture ? photo.description : "This photograph could not be loaded.";
        photoNumber.text = $"{selectedIndex + 1} / {photos[selectedGroup].Length}";
        previousPhoto.interactable = CanNavigateTo(selectedIndex - 1);
        nextPhoto.interactable = CanNavigateTo(selectedIndex + 1);
        bool recovered = texture && progress.MarkViewed(selectedGroup, selectedIndex);
        if (turningPage) JEIAudio.Play(JEISound.PageTurn);
        if (!recovered) return;

        // One soft turn per navigation. Reserve the chime for opening a new
        // record and the distinct completion cue for the end of a set.
        if (progress.IsComplete(selectedGroup)) JEIAudio.Play(JEISound.ArchiveComplete);
        else if (!turningPage) JEIAudio.Play(JEISound.Confirm);
        PhotographRecovered?.Invoke(selectedGroup);
    }

    void Update()
    {
        if (!IsOpen || !viewer.gameObject.activeSelf || photoBlend.alpha >= 1f) return;
        float progress = Mathf.Clamp01((Time.unscaledTime - fadeStartedAt) / PhotoFadeDuration);
        photoBlend.alpha = Mathf.SmoothStep(0f, 1f, progress);
        if (photoBlend.alpha >= 1f) ReleaseOutgoingPhotograph();
    }

    void ReleasePhotograph()
    {
        if (!photograph) return;
        ReleaseOutgoingPhotograph();
        var previous = photograph.texture;
        photograph.texture = null;
        photograph.enabled = false;
        photoBlend.alpha = 1f;
        if (previous) Resources.UnloadAsset(previous);
    }

    void ReleaseOutgoingPhotograph()
    {
        if (!outgoingPhotograph) return;
        var previous = outgoingPhotograph.texture;
        outgoingPhotograph.texture = null;
        outgoingPhotograph.enabled = false;
        if (previous && previous != photograph.texture) Resources.UnloadAsset(previous);
    }

    bool CanNavigateTo(int index) =>
        index >= 0 && index < photos[selectedGroup].Length && (!fromJournal || progress.IsViewed(selectedGroup, index));

    void Navigate(int direction)
    {
        int next = selectedIndex + direction;
        if (!CanNavigateTo(next)) return;
        selectedIndex = next;
        DisplayPhoto(turningPage: true);
    }

    void SetDescriptionVisible()
    {
        caption.gameObject.SetActive(showDescription);
        captionGradient.rectTransform.anchorMax = new Vector2(1f, showDescription ? CaptionGradientHeight : .12f);
        captionGradient.color = showDescription ? Color.white : new Color(1f, 1f, 1f, .78f);
        infoButtonText.text = showDescription ? "Hide description" : "Show description";
    }

    void RebuildJournal()
    {
        foreach (Transform child in journalItems) Destroy(child.gameObject);
        journalProgress.text = $"Photographs Recovered: {progress.Collected} / {progress.Total}";
        for (int group = 0; group < photos.Length; group++)
        {
            int groupIndex = group;
            float y = 90 + group * 110;
            Label(journalItems, JEIArchiveCatalog.CategoryNames[group], 20, y, 340, 30, 22, TextAlignmentOptions.Left);
            Label(journalItems, $"{progress.Count(group)} / {photos[group].Length}", 20, y + 35, 250, 26, 19, TextAlignmentOptions.Left);
            for (int index = 0; index < photos[group].Length; index++)
            {
                int photoIndex = index;
                var rect = Rect(journalItems, "Archive thumbnail", 370 + index * 124, y, 112, 74);
                bool collected = progress.IsViewed(group, index);
                var background = rect.gameObject.AddComponent<Image>();
                background.color = new Color(.15f, .17f, .20f, 1f);
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.interactable = collected;
                if (collected)
                {
                    JEIAudioUI.Bind(button);
                    var imageRect = Stretch(rect, "Photograph thumbnail");
                    var image = imageRect.gameObject.AddComponent<RawImage>();
                    image.texture = photos[group][index].thumbnail;
                    image.raycastTarget = false;
                    var fit = imageRect.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    fit.aspectRatio = image.texture ? (float)image.texture.width / image.texture.height : 1f;
                    button.onClick.AddListener(() =>
                    {
                        selectedGroup = groupIndex;
                        selectedIndex = photoIndex;
                        fromJournal = true;
                        ShowViewer();
                    });
                }
                else Label(rect, "LOCKED", 0, 0, 112, 74, 13, TextAlignmentOptions.Center);
            }
        }
    }

    void EnsureReady()
    {
        if (!canvas) throw new InvalidOperationException("Initialize the archive interface first.");
    }

    void BuildInterface()
    {
        var root = new GameObject("Archive interface", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        JEICinematicUI.ConfigureScaler(root.GetComponent<CanvasScaler>());

        viewer = Stretch(canvas.transform, "Photo viewer");
        Fill(viewer, JEICinematicUI.Background);
        outgoingPhotograph = PhotoLayer(viewer, "Outgoing photograph", out outgoingFit);
        var incoming = Stretch(viewer, "Incoming photograph layer");
        photoBlend = incoming.gameObject.AddComponent<CanvasGroup>();
        photoBlend.blocksRaycasts = false;
        Fill(incoming, JEICinematicUI.Background);
        photograph = PhotoLayer(incoming, "Photograph", out imageFit);

        gradientTexture = CreateGradient();
        var gradient = Stretch(viewer, "Caption scrim");
        gradient.anchorMax = new Vector2(1f, CaptionGradientHeight);
        captionGradient = gradient.gameObject.AddComponent<RawImage>();
        captionGradient.texture = gradientTexture;
        captionGradient.raycastTarget = false;

        caption = Stretch(viewer, "Caption");
        caption.anchorMin = Vector2.zero;
        caption.anchorMax = new Vector2(.68f, 0f);
        caption.offsetMin = new Vector2(76f, 101f);
        caption.offsetMax = new Vector2(-24f, 306f);
        photoCategory = CaptionLabel(caption, "Category and year", 0f, 30f, 18f, JEICinematicUI.Accent);
        photoCategory.characterSpacing = 7f;
        photoTitle = CaptionLabel(caption, "Photograph title", 37f, 62f, 47f, JEICinematicUI.Text);
        photoTitle.fontWeight = FontWeight.Medium;
        photoDescription = CaptionLabel(caption, "Photograph introduction", 112f, 100f, 27f, JEICinematicUI.Text);
        photoDescription.lineSpacing = 7f;

        closeIcon = CreateIcon("Close icon", close: true);
        arrowIcon = CreateIcon("Photo arrow", close: false);
        var close = Anchor(viewer, "Close viewer", Vector2.one, Vector2.one, new Vector2(64f, 64f), new Vector2(-35f, -32f));
        IconButton(close, closeIcon, Close, shadow: true);
        var info = Anchor(viewer, "Toggle description", Vector2.right, Vector2.right, new Vector2(206f, 56f), new Vector2(-76f, 35f));
        infoButtonText = Label(info, "Hide description", 0f, 0f, 206f, 56f, 22f, TextAlignmentOptions.Right);
        infoButtonText.color = JEICinematicUI.Secondary;
        JEIAudioUI.Bind(BareButton(info, infoButtonText, () => { showDescription = !showDescription; SetDescriptionVisible(); }), true);
        var navigation = Anchor(viewer, "Photo navigation", new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(242f, 56f), new Vector2(0f, 35f));
        previousPhoto = IconButton(Rect(navigation, "Previous photo", 0f, 0f, 56f, 56f), arrowIcon, () => Navigate(-1));
        photoNumber = Label(navigation, " ", 59f, 0f, 124f, 56f, 25f, TextAlignmentOptions.Center);
        photoNumber.characterSpacing = 4f;
        nextPhoto = IconButton(Rect(navigation, "Next photo", 186f, 0f, 56f, 56f), arrowIcon, () => Navigate(1), flip: true);

        journal = Stretch(canvas.transform, "Archive journal");
        Fill(journal, JEICinematicUI.Background);
        var journalRows = Anchor(journal, "Journal content", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(1420, 800), Vector2.zero);
        journalRows.localScale = Vector3.one * 1.2f;
        Label(journalRows, "ARCHIVE JOURNAL", 20, 10, 700, 50, 38, TextAlignmentOptions.Left);
        journalProgress = Label(journalRows, "", 870, 15, 510, 40, 23, TextAlignmentOptions.Right);
        journalItems = Stretch(journalRows, "Archive categories");
        var journalClose = Anchor(journal, "Close journal", Vector2.one, Vector2.one, new Vector2(64f, 64f), new Vector2(-35f, -32f));
        IconButton(journalClose, closeIcon, Close);
    }

    static RawImage PhotoLayer(Transform parent, string name, out AspectRatioFitter fit)
    {
        var rect = Stretch(parent, name);
        var graphic = rect.gameObject.AddComponent<RawImage>();
        graphic.raycastTarget = false;
        graphic.enabled = false;
        fit = rect.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        return graphic;
    }

    static TMP_Text CaptionLabel(Transform parent, string name, float top, float height, float size, Color color)
    {
        var rect = Stretch(parent, name);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(0f, -top - height);
        rect.offsetMax = new Vector2(0f, -top);
        return MakeText(rect, "", size, TextAlignmentOptions.TopLeft, color);
    }

    static RectTransform Stretch(Transform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    static RectTransform Anchor(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 position)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height) =>
        Anchor(parent, name, Vector2.up, Vector2.up, new Vector2(width, height), new Vector2(x, -y));

    static void Fill(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
    }

    static Texture2D CreateGradient()
    {
        const int height = 128;
        var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            name = "Archive caption gradient",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[height];
        for (int y = 0; y < height; y++)
        {
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Pow(y / (height - 1f), 2.9f));
            pixels[y] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt((1f - fade) * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    static Sprite CreateIcon(string name, bool close)
    {
        const int size = 40;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 point = new(x + .5f, y + .5f);
            float distance = close
                ? Mathf.Min(LineDistance(point, new Vector2(9f, 9f), new Vector2(31f, 31f)),
                    LineDistance(point, new Vector2(9f, 31f), new Vector2(31f, 9f)))
                : Mathf.Min(LineDistance(point, new Vector2(5f, 20f), new Vector2(34f, 20f)),
                    Mathf.Min(LineDistance(point, new Vector2(5f, 20f), new Vector2(18f, 33f)),
                        LineDistance(point, new Vector2(5f, 20f), new Vector2(18f, 7f))));
            byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(1.9f - distance) * 255f);
            pixels[y * size + x] = new Color32(255, 255, 255, alpha);
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new UnityEngine.Rect(0f, 0f, size, size), new Vector2(.5f, .5f),
            100f, 0u, SpriteMeshType.FullRect);
    }

    static float LineDistance(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 line = end - start;
        float along = Mathf.Clamp01(Vector2.Dot(point - start, line) / line.sqrMagnitude);
        return Vector2.Distance(point, start + line * along);
    }

    void OnDestroy()
    {
        ReleasePhotograph();
        if (gradientTexture) Destroy(gradientTexture);
        if (closeIcon)
        {
            Destroy(closeIcon.texture);
            Destroy(closeIcon);
        }
        if (arrowIcon)
        {
            Destroy(arrowIcon.texture);
            Destroy(arrowIcon);
        }
    }

    static TMP_Text Label(Transform parent, string value, float x, float y, float width, float height, float size, TextAlignmentOptions alignment)
    {
        var rect = Rect(parent, value, x, y, width, height);
        return MakeText(rect, value, size, alignment, JEICinematicUI.Text);
    }

    static TMP_Text MakeText(RectTransform rect, string value, float size, TextAlignmentOptions alignment, Color color)
    {
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = JEICinematicUI.Font;
        text.text = value;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    static Button IconButton(RectTransform rect, Sprite sprite, UnityEngine.Events.UnityAction action, bool flip = false, bool shadow = false)
    {
        float size = shadow ? 32f : 36f;
        var iconRect = Anchor(rect, "Icon", Vector2.one * .5f, Vector2.one * .5f, Vector2.one * size, Vector2.zero);
        if (flip) iconRect.localScale = new Vector3(-1f, 1f, 1f);
        var image = iconRect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        if (shadow)
        {
            var outline = iconRect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, .8f);
            outline.effectDistance = new Vector2(1.25f, -1.25f);
        }
        var button = BareButton(rect, image, action);
        JEIAudioUI.Bind(button, false);
        return button;
    }

    static Button BareButton(RectTransform rect, Graphic graphic, UnityEngine.Events.UnityAction action)
    {
        var target = rect.gameObject.AddComponent<Image>();
        target.color = Color.clear;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = JEICinematicUI.Accent;
        colors.pressedColor = new Color(.74f, .64f, .50f);
        colors.disabledColor = new Color(1f, 1f, 1f, .33f);
        colors.fadeDuration = .12f;
        button.colors = colors;
        button.onClick.AddListener(action);
        return button;
    }
}
