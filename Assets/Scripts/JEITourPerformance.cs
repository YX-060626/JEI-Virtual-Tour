using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Applies the selected rendering profile across walking and building overview.</summary>
[DisallowMultipleComponent]
public class JEITourPerformance : MonoBehaviour
{
    public RenderPipelineAsset tourPipeline;
    [SerializeField] RenderPipelineAsset clearPipeline;
    [SerializeField] bool startInSmoothMode = true;

    const int PixelBudget = 1920 * 1080;
    RenderPipelineAsset previousPipeline;
    UniversalRenderPipelineAsset sessionPipeline;
    int lastWidth, lastHeight;
    int previousVSync, previousTarget;
    bool settingsSaved, profileApplied;
    ProfilerRecorder drawCalls;
    float elapsed, worst;
    int frames;
    JEITourHUD menu;
    JEIRoomBatches furnishings;

    public bool StatsVisible { get; private set; }
    internal string StatsText { get; private set; }
    public bool IsSmoothMode { get; private set; }

    public void ConfigureProfiles(RenderPipelineAsset clear, RenderPipelineAsset smooth)
    {
        clearPipeline = clear;
        tourPipeline = smooth;
        startInSmoothMode = false;
    }

    void Awake()
    {
        // Build before JEIStructureView.Start caches the renderers used by floor isolation.
        if (Application.isPlaying && TryGetComponent(out JEIStructureView view))
            furnishings = new JEIRoomBatches(view.floors);
    }

    void OnDestroy() => furnishings?.Dispose();

    void OnEnable()
    {
        if (!Application.isPlaying || (!tourPipeline && !clearPipeline)) return;
        menu = GetComponent<JEITourHUD>();

        previousPipeline = QualitySettings.renderPipeline;
        previousVSync = QualitySettings.vSyncCount;
        previousTarget = Application.targetFrameRate;
        settingsSaved = true;
        // The two tour assets differ only in scale and MSAA. Keep the renderer alive
        // when the player presses P and never write changes to an imported project asset.
        if (tourPipeline is UniversalRenderPipelineAsset smooth && clearPipeline is UniversalRenderPipelineAsset)
            sessionPipeline = Instantiate(smooth);
        SetSmoothMode(startInSmoothMode || (sessionPipeline && Screen.width * Screen.height >= PixelBudget));
    }

    public void SetSmoothMode(bool smooth)
    {
        if (!settingsSaved || (profileApplied && IsSmoothMode == smooth)) return;

        var profile = smooth ? tourPipeline : clearPipeline;
        if (sessionPipeline)
        {
            var source = (UniversalRenderPipelineAsset)profile;
            sessionPipeline.msaaSampleCount = source.msaaSampleCount;
            sessionPipeline.upscalingFilter = smooth ? UpscalingFilterSelection.Linear : source.upscalingFilter;
            UpdateScale(smooth);
            if (!profileApplied) QualitySettings.renderPipeline = sessionPipeline;
        }
        else QualitySettings.renderPipeline = profile ? profile : previousPipeline;
        QualitySettings.vSyncCount = profile ? 0 : previousVSync;
        Application.targetFrameRate = profile ? 60 : previousTarget;
        profileApplied = true;
        IsSmoothMode = smooth;
        ResetStatsSample();
    }

    // Keep the overlay UI at native resolution, including in a 4K Game view.
    void UpdateScale(bool smooth)
    {
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        var source = (UniversalRenderPipelineAsset)(smooth ? tourPipeline : clearPipeline);
        sessionPipeline.renderScale = smooth
            ? SmoothScale(lastWidth, lastHeight, source.renderScale)
            : source.renderScale;
    }

    static float SmoothScale(int width, int height, float configuredScale)
    {
        float pixels = Mathf.Max(1f, (float)width * height);
        return Mathf.Min(configuredScale, Mathf.Sqrt(PixelBudget / pixels));
    }

    void Update()
    {
        if (!settingsSaved) return;
        if (sessionPipeline && IsSmoothMode && (lastWidth != Screen.width || lastHeight != Screen.height))
            UpdateScale(true);
        if (menu && menu.BlocksTourInput) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.pKey.wasPressedThisFrame)
        {
            SetSmoothMode(!IsSmoothMode);
            if (menu) menu.ShowDisplayNotice(IsSmoothMode ? "SMOOTH MODE" : "CLEAR MODE");
        }
        if (keyboard != null && keyboard.oKey.wasPressedThisFrame)
        {
            SetStatsVisible(!StatsVisible);
            if (menu) menu.ShowDisplayNotice(StatsVisible ? "FPS DISPLAY ON" : "FPS DISPLAY OFF");
        }
        if (!StatsVisible) return;

        float duration = Time.unscaledDeltaTime;
        elapsed += duration;
        worst = Mathf.Max(worst, duration);
        frames++;
        if (elapsed < 1f) return;

        string draws = drawCalls.Valid && drawCalls.Count > 0 && drawCalls.LastValue > 0 ? $"{drawCalls.LastValue} draws" : "";
        StatsText = $"<b><size=32>{frames / elapsed:F0} FPS</size></b>     {(IsSmoothMode ? "SMOOTH" : "CLEAR")}\n" +
            $"{elapsed / frames * 1000f:F1} ms avg   ·   {worst * 1000f:F1} ms peak\n" +
            (draws.Length > 0 ? draws + "   ·   " : "") + "<color=#EDC278>O</color>  Hide stats";
        elapsed = worst = 0f;
        frames = 0;
    }

    void SetStatsVisible(bool visible)
    {
        if (StatsVisible == visible) return;

        StatsVisible = visible;
        if (visible) drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
        else drawCalls.Dispose();
        ResetStatsSample();
    }

    void ResetStatsSample()
    {
        StatsText = "Measuring frame time…";
        elapsed = worst = 0f;
        frames = 0;
    }

    void OnDisable()
    {
        SetStatsVisible(false);
        if (settingsSaved)
        {
            QualitySettings.renderPipeline = previousPipeline;
            QualitySettings.vSyncCount = previousVSync;
            Application.targetFrameRate = previousTarget;
        }
        if (sessionPipeline)
        {
            Destroy(sessionPipeline);
            sessionPipeline = null;
        }
        profileApplied = false;
        settingsSaved = false;
    }
}
