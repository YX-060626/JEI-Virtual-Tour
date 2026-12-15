using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Lightweight uGUI faceplate. Shared trace masks are built on first use only.</summary>
internal sealed class JEICircuitPanel
{
    public static readonly Color Green = new Color32(114, 244, 175, 255);
    static readonly Color Red = new Color32(255, 107, 87, 255);
    static readonly Color Dim = new Color32(148, 164, 176, 255);
    static readonly Color Steel = new Color32(46, 59, 70, 255);
    static readonly Color Deck = new Color32(25, 34, 43, 255);
    static readonly Color Gold = JEICinematicUI.Accent;
    readonly Transform parent;
    readonly Action close, connected;
    readonly RawImage[] tracks = new RawImage[JEILiftCircuit.Count];
    readonly Texture2D[] masks = new Texture2D[4];
    readonly Button[] switches = new Button[JEILiftCircuit.Count];
    readonly float[] angle = new float[JEILiftCircuit.Count];
    readonly float[] pending = new float[JEILiftCircuit.Count];
    RectTransform screen;
    TMP_Text status, title, instructions, output, caption;
    Image outputLead, led;
    Button reset, exit;
    JEILiftCircuit circuit;
    bool done;

    public bool Visible => screen && screen.gameObject.activeSelf;

    public JEICircuitPanel(Transform canvas, Action onClose, Action onConnect)
    {
        parent = canvas;
        close = onClose;
        connected = onConnect;
    }

    public void Open(string line)
    {
        if (!screen) Build();
        screen.SetAsLastSibling();
        screen.gameObject.SetActive(true);
        caption.text = line;
        Refresh(true);
    }

    public void Hide() => screen.gameObject.SetActive(false);

    static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(x, y);
        return r;
    }

    static Image Plate(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    internal static TMP_Text Label(Transform parent, string value, float x, float y, float w, float h,
        int size, bool left = false)
    {
        var label = Rect(parent, "Legend", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = JEICinematicUI.Font;
        label.fontSize = size;
        label.alignment = left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Midline;
        label.color = JEICinematicUI.Text;
        label.raycastTarget = false;
        label.text = value;
        return label;
    }

    static Button Switch(Transform parent, string name, float x, float y, float w, float h, Action callback)
    {
        var background = Plate(parent, name, x, y, w, h, Color.white);
        background.raycastTarget = true;
        var button = background.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = Deck;
        colors.highlightedColor = new Color32(49, 67, 80, 255);
        colors.pressedColor = new Color32(69, 86, 94, 255);
        colors.disabledColor = Deck;
        colors.fadeDuration = .08f;
        button.colors = colors;
        button.onClick.AddListener(() => callback());
        return button;
    }

    void Build()
    {
        circuit = new JEILiftCircuit(Guid.NewGuid().GetHashCode());
        var background = Plate(parent, "Lift circuit", 0, 0, 0, 0, new Color32(10, 15, 20, 255));
        background.raycastTarget = true;
        screen = background.rectTransform;
        screen.anchorMin = Vector2.zero;
        screen.anchorMax = Vector2.one;
        screen.offsetMin = screen.offsetMax = Vector2.zero;
        var frame = Rect(screen, "Panel", 0, 0, 1600, 900);
        Plate(frame, "Header rail", 0, 333, 1390, 2, Steel);
        Plate(frame, "Footer rail", 0, -343, 1390, 2, Steel);
        // Small amber signal mark.
        for (int i = 0; i < 5; i++)
            Plate(frame, "Signal", -691 + i * 8, 384, 4, 35 - Mathf.Abs(i - 2) * 12, Gold);
        var heading = Label(frame, "ELEVATOR CONTROL PANEL", -357, 384, 560, 50, 22, true);
        heading.characterSpacing = 9;
        exit = Switch(frame, "Close circuit", 612, 384, 166, 50, close);
        Label(exit.transform, "ESC   /   Close", 0, 0, 166, 42, 19).color = Dim;

        led = Plate(frame, "Status lamp", -687, 211, 12, 12, Red);
        status = Label(frame, "POWER OFFLINE", -465, 211, 394, 44, 20, true);
        status.characterSpacing = 10;
        status.color = Red;
        title = Label(frame, "RESTORE THE\nCIRCUIT", -430, 84, 540, 168, 66, true);
        title.fontStyle = FontStyles.Bold;
        title.lineSpacing = -8;
        instructions = Label(frame, "Rotate the tiles to restore\nthe power connection.", -456, -60, 470, 90, 28, true);
        instructions.color = JEICinematicUI.Secondary;
        reset = Switch(frame, "Reset circuit", -553, -208, 282, 66, Reset);
        Plate(reset.transform, "Edge", -139, 0, 4, 66, Gold);
        var resetText = Label(reset.transform, "RESET CIRCUIT", 0, 0, 282, 46, 20);
        resetText.color = Gold;
        resetText.characterSpacing = 6;
        caption = Label(frame, "", 0, -391, 1380, 68, 23);
        caption.color = JEICinematicUI.Secondary;

        var board = Rect(frame, "Distribution board", 245, -5, 600, 600);
        Plate(board, "Brushed trim", 0, 0, 614, 614, Steel);
        Plate(board, "Recess", 0, 0, 610, 610, JEICinematicUI.Background);
        for (int i = 0; i < 4; i++)
        {
            int x = (i % 2 == 0 ? -297 : 297), y = (i < 2 ? -297 : 297);
            Plate(board, "Seat", x, y, 7, 7, Dim);
            Plate(board, "Slot", x, y, 7, 2, Deck);
            masks[i] = Trace((i & 1) != 0, i >= 2);
        }
        Label(board, "INPUT", -370, 249, 135, 30, 18).color = Green;
        Plate(board, "Input feed", -344, 216, 110, 11, Green);
        Plate(board, "Terminal", -399, 216, 19, 19, Green);
        output = Label(board, "OUTPUT", 368, -183, 138, 30, 18);
        output.color = Dim;
        outputLead = Plate(board, "Output feed", 344, -216, 110, 11, Dim);
        Plate(outputLead.transform, "Terminal", 55, 0, 19, 19, Dim);
        for (int i = 0; i < switches.Length; i++)
        {
            int slot = i;
            var tile = Switch(board, "Conduit " + i, (i % 4 - 1.5f) * 144, (1.5f - i / 4) * 144,
                141, 141, () => Turn(slot));
            switches[i] = tile;
            var trace = Rect(tile.transform, "Trace", 0, 0, 144, 144).gameObject.AddComponent<RawImage>();
            trace.raycastTarget = false;
            tracks[i] = trace;
        }
    }

    // Signed distance to the centreline of a W-E bridge or a rounded N-E elbow.
    static Texture2D Trace(bool elbow, bool live)
    {
        const int size = 192;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = elbow ? "Elbow" : "Straight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        Color wire = live ? Green : new Color32(127, 143, 154, 255);
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = (i % size + .5f) * (2f / size) - 1;
            float y = (i / size + .5f) * (2f / size) - 1;
            float d = Mathf.Abs(y);
            if (elbow)
            {
                const float r = .44f;
                d = x >= r ? Mathf.Abs(y) : y >= r ? Mathf.Abs(x) :
                    Mathf.Abs(Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r)) - r);
            }
            float end = elbow ? Mathf.Max(x, y) : Mathf.Abs(x);
            float half = end > .84f && end < .95f ? .125f : .076f;
            Color c = Color.Lerp(wire, Color.white, live && d < .029f ? .57f : 0);
            float edge = Mathf.Clamp01((half - d) * 85 + .5f);
            float glow = Mathf.Clamp01(1 - Mathf.Max(0, d - half) * 3.7f);
            c.a = Mathf.Max(edge, live ? .34f * glow * glow : 0);
            pixels[i] = c;
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    static int Angle(int ports) => ports switch
    {
        3 or 10 => 0, 6 or 5 => -90, 12 => -180, 9 => -270,
        _ => throw new InvalidOperationException("Invalid connection mask")
    };

    void Refresh(bool snap)
    {
        for (int i = 0; i < tracks.Length; i++)
        {
            int ports = circuit.Ports(i);
            tracks[i].texture = masks[(ports is 5 or 10 ? 0 : 1) + (circuit.IsLive(i) ? 2 : 0)];
            if (!snap) continue;
            angle[i] = Angle(ports);
            pending[i] = 0;
            tracks[i].rectTransform.localRotation = Quaternion.Euler(0, 0, angle[i]);
        }
    }

    void Turn(int i)
    {
        if (!Visible || circuit.Connected) return;
        circuit.Rotate(i);
        pending[i] += 90;
        JEIAudio.Play(JEISound.RingClick);
        Refresh(false);
    }

    void Reset()
    {
        if (!Visible || circuit.Connected) return;
        circuit.Reset();
        Refresh(true);
        JEIAudio.Play(JEISound.UIClick);
    }

    public void Tick(float dt, string line)
    {
        caption.text = line;
        bool moving = false;
        for (int i = 0; i < tracks.Length; i++)
        {
            if (pending[i] <= 0) continue;
            float step = Mathf.Min(pending[i], 720 * dt);
            pending[i] -= step;
            angle[i] = Mathf.Repeat(angle[i] - step, 360);
            tracks[i].rectTransform.localRotation = Quaternion.Euler(0, 0, angle[i]);
            moving |= pending[i] > 0;
        }
        if (!moving && circuit.Connected && !done) connected();
    }

    public bool Solving => circuit != null && circuit.Connected;

    public void Success(string line)
    {
        done = true;
        caption.text = line;
        status.text = "POWER RESTORED";
        title.text = "CIRCUIT\nCOMPLETE";
        status.color = led.color = output.color = outputLead.color = Green;
        outputLead.transform.GetChild(0).GetComponent<Image>().color = Green;
        instructions.text = "Connection verified.\nResuming operation.";
        foreach (var tile in switches) tile.interactable = false;
        reset.gameObject.SetActive(false);
        exit.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        foreach (var texture in masks)
            if (texture) Object.Destroy(texture);
    }
}
