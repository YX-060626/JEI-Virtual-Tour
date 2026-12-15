using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static JEICinematicUI;

// Lives inside the existing 1600 x 900 tour canvas. All geometry is generated once.
internal sealed class JEIDeanHUD
{
    readonly Image shade, ring, lungs, curtain;
    readonly TextMeshProUGUI subtitle, caughtCount, photoCount, checkpoint, instruction;
    readonly CanvasGroup retryGroup;
    float retryShownAt;
    readonly GameObject penalty, gauge;
    readonly Texture2D[] textures = new Texture2D[3];
    readonly Sprite[] sprites = new Sprite[3];
    public readonly Button Retry;
    public JEIDeanHUD(Transform parent, TMP_FontAsset displayFont, UnityEngine.Events.UnityAction onRetry)
    {
        shade = Graphic(parent, "Exhaustion", Vector2.zero, Vector2.zero);
        Paint(shade, 0);
        gauge = Rect(parent, "Endurance", new Vector2(-92,87), new Vector2(104,104), Vector2.right).gameObject;
        ring = Graphic(gauge.transform,"Remaining sprint",Vector2.zero,new Vector2(92,92));
        Paint(ring,RingMask);
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        lungs = Graphic(gauge.transform,"Breathing",Vector2.zero,new Vector2(68,68));
        Paint(lungs,LungMask);
        instruction = Label(parent, "", 21, 0, 205, Accent, new Vector2(.5f,0));
        curtain = Graphic(parent, "Fade",Vector2.zero, Vector2.zero);
        curtain.color = Color.clear;
        subtitle = Label(parent, "", 25, 0, 137, JEICinematicUI.Text, new Vector2(.5f,0));
        penalty = Rect(parent,"Resubmission",Vector2.zero,Vector2.zero).gameObject;
        retryGroup = penalty.AddComponent<CanvasGroup>();
        var backdrop = Rect(penalty.transform, "Moonlit corridor", Vector2.zero, Vector2.zero)
            .gameObject.AddComponent<RawImage>();
        backdrop.raycastTarget = false;
        var image = Resources.Load<Texture2D>("AfterHours/Resubmission");
        if (image)
        {
            backdrop.texture = image;
            var cover = backdrop.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio = (float)image.width / image.height;
        }
        else backdrop.color = Background;

        // Use the same safe area as the menu, even with the canvas expanded on ultrawide screens.
        var page = Rect(penalty.transform, "Academic record", Vector2.zero, new Vector2(1600,900));
        const float left = 128;
        Color signal = new Color32(235,128,109,255);
        Graphic(page, "Incident mark", new Vector2(left-800+28, 296),new Vector2(56,3)).color = signal;
        Copy(page, "JEI   /   ACADEMIC RECORDS", left+76, 137, 580, 34, 18, signal).characterSpacing = 11;
        var first = Copy(page, "RESUBMISSION", left-4, 189, 730, 108, 76, JEICinematicUI.Text);
        var second = Copy(page, "REQUIRED", left-4, 271, 730, 108, 76, JEICinematicUI.Text);
        if (displayFont) first.font = second.font = displayFont;
        Copy(page, "<i>“I’m afraid you’ll have to do it again.”</i>", left, 389, 700, 46, 28, Secondary);

        Graphic(page, "Record rule", new Vector2(left-800+290,-22), new Vector2(580,1.5f)).color = Divider;
        caughtCount = Copy(page,"", left, 501, 195, 64, 48, JEICinematicUI.Text);
        photoCount = Copy(page,"", left+258, 501, 340, 64, 48, JEICinematicUI.Text);
        Graphic(page, "Count separator", new Vector2(left-800+210,-102), new Vector2(1.5f,74)).color = Divider;
        Copy(page, "TIMES CAUGHT", left, 569, 210, 28, 17, Accent).characterSpacing = 8;
        Copy(page, "ARCHIVES RECOVERED", left+258, 569, 365, 28, 17, Accent).characterSpacing = 8;

        var action = Graphic(page, "Try again", new Vector2(left-800+127,-256), new Vector2(254,68));
        action.raycastTarget = true;
        Retry = action.gameObject.AddComponent<Button>();
        Retry.targetGraphic = action;
        var palette = Retry.colors;
        palette.normalColor = new Color32(227,202,162,255);
        palette.highlightedColor = palette.selectedColor = JEICinematicUI.Text;
        palette.pressedColor = new Color32(184,150,106,255);
        palette.fadeDuration = .14f;
        Retry.colors = palette;
        JEIAudioUI.Bind(Retry);
        Retry.onClick.AddListener(onRetry);
        Copy(action.transform, "<b>TRY AGAIN</b>", 29, 0, 165, 68, 22, Background).characterSpacing = 6;
        Copy(action.transform, "→", 195, -1, 50, 68, 30, Background);
        checkpoint = Copy(page, "", left+283, 671, 438, 70, 22, Secondary);
        Show(false);
        HidePenalty();
    }

    static TextMeshProUGUI Copy(Transform parent, string value, float x, float top, float width, float height,
        float size, Color tint)
    {
        var rect = Rect(parent,"Record text", new Vector2(x+width/2, -top-height/2),
            new Vector2(width,height), Vector2.up);
        var t = rect.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = JEICinematicUI.Font;
        t.text = value;
        t.fontSize = size;
        t.color = tint;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size, Vector2? anchor = null)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent,false);
        r.anchorMin = r.anchorMax = anchor ?? new Vector2(.5f,.5f);
        if (size == Vector2.zero) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; }
        r.sizeDelta = size;
        r.anchoredPosition = position;
        return r;
    }
    static Image Graphic(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var graphic = Rect(parent,name,pos,size).gameObject.AddComponent<Image>();
        graphic.raycastTarget = false;
        return graphic;
    }
    static TextMeshProUGUI Label(Transform parent, string text, float size, float x, float y, Color color, Vector2? anchor = null)
    {
        var t = Rect(parent,"Dean text",new Vector2(x,y),new Vector2(1010,90),anchor).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = JEICinematicUI.Font; t.text = text; t.color = color; t.fontSize = size;
        t.raycastTarget = false;
        t.alignment = TextAlignmentOptions.Center;
        if (color != Background)
        {
            t.outlineColor = new Color32(5,8,13,220);
            t.outlineWidth = .15f;
        }
        return t;
    }
    internal const int RingMask = 1, LungMask = 2;
    void Paint(Image image, int index)
    {
        var tex = textures[index] = CreateMask(index);
        image.sprite = sprites[index] = Sprite.Create(tex,new UnityEngine.Rect(0,0,tex.width,tex.height),
            Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
    }

    // The guide and live HUD use the same geometry. Each owns its texture for its own lifetime.
    internal static Texture2D CreateMask(int index)
    {
        const int n = 192;
        var tex = new Texture2D(n,n,TextureFormat.RGBA32,false);
        var pixels = new Color32[n*n];
        for (int j=0;j<pixels.Length;j++)
        {
            float x = Mathf.Abs((j % n + .5f) / (n/2f) - 1);
            float y = (j / n + .5f) / (n/2f) - 1;
            float r = Mathf.Sqrt(x*x+y*y);
            float a;
            if (index == 0) a = Mathf.Pow(Mathf.Clamp01((r-.57f)*1.44f),2);
            else if (index == RingMask) a = Mathf.Clamp01((.041f-Mathf.Abs(r-.92f))*95);
            else
            {
                float v = Mathf.Clamp01((y+.77f)/1.34f);
                float width = .355f-.215f*v;
                float edge = Mathf.Abs((x-.115f)/width-1);
                bool lobe = edge < 1 && y > -.82f+.16f*edge*edge+.1f*(.7f-x) && y < .59f-.26f*edge*edge;
                bool stem = (x < .054f && y > .28f && y < .87f) || (x < .42f && Mathf.Abs(y-.31f+x*1.18f)<.085f);
                bool notch = x > .11f && x < .46f && Mathf.Abs(y-.13f+x*1.18f)<.052f;
                a = (lobe && !notch) || stem ? 1 : 0;
            }
            pixels[j] = new Color(1,1,1,a);
        }
        tex.SetPixels32(pixels); tex.wrapMode=TextureWrapMode.Clamp; tex.Apply(false,true);
        return tex;
    }
    public void Show(bool visible)
    {
        if (!visible) shade.enabled = false;
        gauge.SetActive(visible);
        instruction.enabled = visible;
        subtitle.enabled = visible;
    }
    public void Caption(string text)
    {
        subtitle.enabled = true;
        subtitle.text = text ?? "";
    }
    public void Tick(JEIEndurance e, string line, string hint)
    {
        float f=e.Ratio;
        var amber = new Color(1,.79f,.31f);
        Color c = f >= .7f ? new Color(.84f,.94f,1) : f > .3f ?
            Color.Lerp(amber,new Color(.84f,.94f,1),(f-.3f)/.4f) : Color.Lerp(new Color(1,.12f,.09f),new Color(1,.52f,.2f),f/.3f);
        if (f <= 0) c.a = .72f + .28f * e.Rhythm;
        lungs.color = ring.color = c;
        lungs.rectTransform.localScale = Vector3.one * (1 + e.Rhythm * Mathf.Lerp(.11f,.045f,f));
        ring.fillAmount = f;
        shade.enabled = e.Fatigue > 0;
        shade.color = new Color(.66f,.025f,.01f,e.Fatigue*.35f);
        subtitle.text = line ?? "";
        instruction.text = hint ?? "";
    }
    public void Capture(float alpha, string line, bool ready, int count, JEIArchiveProgress progress, int floor)
    {
        Show(false);
        curtain.enabled = true;
        curtain.color = new Color(.026f,.035f,.048f,alpha);
        subtitle.enabled = !ready;
        subtitle.text = line ?? "";
        if (!ready) return;
        if (penalty.activeSelf)
        {
            retryGroup.alpha = Mathf.SmoothStep(0, 1, (Time.unscaledTime - retryShownAt) / .38f);
            return;
        }
        caughtCount.text = count.ToString("00");
        photoCount.text = $"{progress.Collected:00} <size=70%><color=#B6BEC5>/ {progress.Total}</color></size>";
        checkpoint.text = $"Return to the Floor {floor} checkpoint.";
        retryShownAt = Time.unscaledTime;
        retryGroup.alpha = 0;
        penalty.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
    public void HidePenalty() { curtain.enabled = false; penalty.SetActive(false); }
    public void Dispose()
    {
        foreach (var item in sprites) Object.Destroy(item);
        foreach (var item in textures) Object.Destroy(item);
    }
}
