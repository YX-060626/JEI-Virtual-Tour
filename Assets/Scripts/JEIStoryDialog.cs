using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The credits-free ending and the control for skipping its cinematic.</summary>
public sealed class JEIStoryDialog : MonoBehaviour
{
    Canvas canvas;
    CanvasGroup heading, statistics, actions;
    TMP_Text photos, sets, completion;
    GameObject finale, skip;
    Texture2D gradient;
    Action onPrimary, onSecondary;
    Action onSkip;
    float revealedAt;

    public void Show(int recovered, int photoTotal, int completed, int setTotal,
        Action primaryAction, Action secondaryAction)
    {
        if (!canvas) Build();
        photos.text = $"{recovered} / {photoTotal}";
        sets.text = $"{completed} / {setTotal}";
        completion.text = (photoTotal > 0 ? 100f * recovered / photoTotal : 0f).ToString("0") + "%";
        onPrimary = primaryAction;
        onSecondary = secondaryAction;
        skip.SetActive(false);
        finale.SetActive(true);
        canvas.gameObject.SetActive(true);
        revealedAt = Time.unscaledTime;
        Update();
    }

    public void ShowSkip(Action action)
    {
        if (!canvas) Build();
        onSkip = action;
        skip.SetActive(true);
        finale.SetActive(false);
        canvas.gameObject.SetActive(true);
    }

    public void Hide()
    {
        if (canvas) canvas.gameObject.SetActive(false);
        onPrimary = onSecondary = onSkip = null;
    }

    void Update()
    {
        if (!finale || !finale.activeInHierarchy) return;
        float time = Time.unscaledTime - revealedAt;
        heading.alpha = Reveal(time);
        statistics.alpha = Reveal(time - .25f);
        actions.alpha = Reveal(time - .55f);
        actions.blocksRaycasts = actions.interactable = actions.alpha > .65f;
    }

    static float Reveal(float time) => Mathf.SmoothStep(0f, 1f, time / .68f);

    void OnDestroy()
    {
        if (gradient) Destroy(gradient);
    }

    void Build()
    {
        var root = new GameObject("Archive finale interface", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 210;
        JEICinematicUI.ConfigureScaler(root.GetComponent<CanvasScaler>());

        var backdrop = new GameObject("Ending over the campus camera", typeof(RectTransform), typeof(RawImage));
        backdrop.transform.SetParent(root.transform, false);
        var area = (RectTransform)backdrop.transform;
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = area.offsetMax = Vector2.zero;
        backdrop.GetComponent<RawImage>().texture = CreateGradient();
        backdrop.GetComponent<RawImage>().raycastTarget = false;
        finale = backdrop;

        heading = Place(area, "Ending titles", 94, 148, 1100, 320).gameObject.AddComponent<CanvasGroup>();
        var brand = Label(heading.transform, "THE MISSING ARCHIVE", 0, 0, 610, 32, 22, JEICinematicUI.Accent);
        brand.characterSpacing = 6;
        Label(heading.transform, "ARCHIVE RESTORED", 0, 116, 820, 112, 66, JEICinematicUI.Text);
        Label(heading.transform, "The memories remain. The lights return.", 2, 236, 920, 53, 33, JEICinematicUI.Secondary);

        statistics = Place(area, "Completion statistics", 96, 544, 710, 128).gameObject.AddComponent<CanvasGroup>();
        Place(statistics.transform, "Statistics divider", 0, 0, 625, 1).gameObject.AddComponent<Image>().color = JEICinematicUI.Divider;
        photos = Stat("Photographs", 0);
        sets = Stat("Archive Sets", 223);
        completion = Stat("Completion", 451);

        actions = Place(area, "Ending actions", 96, 839, 750, 146).gameObject.AddComponent<CanvasGroup>();
        ActionButton(actions.transform, "Continue Exploring →", 0, 0, 331, true, () => onPrimary?.Invoke());
        ActionButton(actions.transform, "Return to Main Menu", 350, 0, 275, false, () => onSecondary?.Invoke());

        var skipControl = ActionButton(root.transform, "Skip cinematic  ·  Esc", 0, 0, 290, false, () => onSkip?.Invoke());
        var skipRect = (RectTransform)skipControl.transform;
        skipRect.anchorMin = skipRect.anchorMax = Vector2.right;
        skipRect.pivot = Vector2.right;
        skipRect.anchoredPosition = new Vector2(-36, 28);
        skip = skipControl.gameObject;
        skip.SetActive(false);
        finale.SetActive(false);
    }

    TMP_Text Stat(string name, int x)
    {
        var value = Label(statistics.transform, "", x, 19, 205, 58, 45, JEICinematicUI.Accent);
        Label(statistics.transform, name, x, 82, 205, 32, 22, JEICinematicUI.Secondary);
        return value;
    }

    Texture2D CreateGradient()
    {
        const int width = 96, height = 64;
        gradient = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Campus end title gradient", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        var colors = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float across = x / (width - 1f);
            float up = y / (height - 1f);
            float side = Mathf.SmoothStep(.93f, .035f, (across - .16f) / .71f);
            float baseShade = Mathf.SmoothStep(.43f, 0f, up / .44f);
            colors[y * width + x] = new Color(.016f, .025f, .037f, 1f - (1f - side) * (1f - baseShade));
        }
        gradient.SetPixels32(colors);
        gradient.Apply(false, true);
        return gradient;
    }

    static Button ActionButton(Transform parent, string title, float x, float y, float width, bool primary, UnityEngine.Events.UnityAction click)
    {
        var rect = Place(parent, title, x, y, width, 66);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = primary ? Color.white : Color.clear;
        image.canvasRenderer.cullTransparentMesh = false;
        var button = rect.gameObject.AddComponent<Button>();
        var label = Label(rect, title, 3, 0, width - 6, 66, 25, primary ? JEICinematicUI.Background : Color.white);
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        button.targetGraphic = primary ? image : label;
        var colors = button.colors;
        colors.normalColor = primary ? JEICinematicUI.Accent : JEICinematicUI.Secondary;
        colors.highlightedColor = primary ? new Color32(239, 213, 173, 255) : JEICinematicUI.Text;
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = primary ? new Color32(195, 162, 120, 255) : JEICinematicUI.Accent;
        colors.fadeDuration = .14f;
        button.colors = colors;
        JEIAudioUI.Bind(button);
        button.onClick.AddListener(click);
        return button;
    }

    static TMP_Text Label(Transform parent, string text, float x, float y, float width, float height, int size, Color color)
    {
        var label = Place(parent, "Story text", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = JEICinematicUI.Font;
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
    {
        var item = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        item.SetParent(parent, false);
        item.anchorMin = item.anchorMax = item.pivot = Vector2.up;
        item.sizeDelta = new Vector2(width, height);
        item.anchoredPosition = new Vector2(x, -y);
        return item;
    }
}
