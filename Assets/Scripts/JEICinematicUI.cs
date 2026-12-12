using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class JEICinematicUI
{
    public static readonly Color Background = new Color32(12, 16, 20, 255);
    public static readonly Color Text = new Color32(244, 242, 237, 255);
    public static readonly Color Secondary = new Color32(182, 190, 197, 255);
    public static readonly Color Accent = new Color32(214, 188, 149, 255);
    public static readonly Color Divider = new Color32(65, 73, 80, 255);
    public static readonly Vector2 ReferenceResolution = new(1920, 1080);
    public static TMP_FontAsset Font => TMP_Settings.defaultFontAsset;

    public static void ConfigureScaler(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
    }
}
