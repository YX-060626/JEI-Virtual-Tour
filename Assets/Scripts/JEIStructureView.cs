using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Perspective orbit overview with an optional existing first-person tour.</summary>
[RequireComponent(typeof(Camera), typeof(AudioListener))]
public class JEIStructureView : MonoBehaviour
{
    public Transform target;
    public GameObject walkPlayer;
    public Transform roof;
    public bool startInFirstPerson;
    public bool IsWalking { get { return walking; } }
    public bool CanToggleRoof => roof != null;
    [Tooltip("Optional floors for number key isolation; 0 restores all floors.")]
    public Transform[] floors = new Transform[0];
    public float distance = 48f;
    public float yaw = -35f;
    public float pitch = 45f;
    [Tooltip("Preserve the scene camera position by deriving the initial orbit from it.")]
    public bool useInitialCameraPose = true;
    public float orbitSensitivity = .2f;
    [Min(0f), Tooltip("Orbit distance per raw wheel unit. The default moves 3 m per notch.")]
    public float zoomSensitivity = .025f;

    const float MaxDistance = 100f;
    // The roof corners sit about 27 m from the full building's orbit centre.
    // Keep close inspection of a single floor independent of the exterior zoom.
    float MinDistance => selectedFloor == 0 ? 30f : 10f;
    float otherViewDistance = 46f;

    JEITourHUD menu;
    Camera overviewCamera;
    AudioListener overviewListener;
    Camera[] walkCameras;
    AudioListener[] walkListeners;
    bool walking;
    int selectedFloor;
    bool showRoof = true;
    readonly struct FloorRenderer
    {
        public readonly Renderer Renderer;
        public readonly bool OriginallyEnabled;

        public FloorRenderer(Renderer renderer)
        {
            Renderer = renderer;
            OriginallyEnabled = renderer.enabled;
        }
    }

    FloorRenderer[][] floorRenderers;

    Vector3 FocusPoint { get { return target != null ? target.position : Vector3.zero; } }

    // The same gallery exists in older saved scenes with oversized lettering.
    public const string GalleryLibrary = "06_Library__Collections_and_Reading";
    public const float CollectionLetterSize = .032f;
    public static bool FitCollectionLabel(Transform library)
    {
        if (!library) return false;
        var sign = library.Find("Collection wall sign");
        var label = library.Find("Text__LIBRARY COLLECTION");
        if (!sign || !label || !label.TryGetComponent(out TextMesh text) ||
            !label.TryGetComponent(out Renderer ink) || !sign.TryGetComponent(out Renderer plaque))
            return false;

        // These siblings have parallel faces. Measure in their common parent's units.
        var area = Vector3.Scale(plaque.localBounds.size, sign.localScale);
        var letters = Vector3.Scale(ink.localBounds.size, label.localScale);
        float size = CollectionLetterSize;
        if (letters.x > 0 && letters.y > 0 && text.characterSize > 0)
        {
            float scale = Mathf.Min(area.x * .88f / letters.x, area.y * .76f / letters.y);
            size = Mathf.Min(size, text.characterSize * scale);
        }
        if (Mathf.Approximately(text.characterSize, size)) return false;
        text.characterSize = size;
        return true;
    }

    void Start()
    {
        if (floors.Length >= 4 && floors[3])
            FitCollectionLabel(floors[3].Find(GalleryLibrary));
        menu = GetComponent<JEITourHUD>();
        overviewCamera = GetComponent<Camera>();
        overviewListener = GetComponent<AudioListener>();
        overviewCamera.orthographic = false;
        floorRenderers = new FloorRenderer[floors.Length][];
        for (int i = 0; i < floors.Length; i++)
        {
            if (!floors[i]) continue;
            var renderers = floors[i].GetComponentsInChildren<Renderer>(true);
            floorRenderers[i] = System.Array.ConvertAll(renderers, renderer => new FloorRenderer(renderer));
        }

        // Keep this component active in both modes so Tab can always return to overview.
        if (walkPlayer != null && (walkPlayer == gameObject || transform.IsChildOf(walkPlayer.transform)))
        {
            Debug.LogWarning("JEIStructureView: walkPlayer must not contain the overview camera.", this);
            walkPlayer = null;
        }
        walkCameras = walkPlayer != null ? walkPlayer.GetComponentsInChildren<Camera>(true) : new Camera[0];
        walkListeners = walkPlayer != null ? walkPlayer.GetComponentsInChildren<AudioListener>(true) : new AudioListener[0];
        if (walkPlayer != null) walkPlayer.SetActive(false);

        // The generated scene can contain inactive cameras from the original prototype.
        foreach (Camera other in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (other != overviewCamera) other.enabled = false;
        foreach (AudioListener other in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (other != overviewListener) other.enabled = false;

        if (useInitialCameraPose)
        {
            Vector3 offset = transform.position - FocusPoint;
            if (offset.sqrMagnitude > .01f)
            {
                distance = offset.magnitude;
                pitch = Mathf.Asin(Mathf.Clamp(offset.y / distance, -1f, 1f)) * Mathf.Rad2Deg;
                yaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
            }
        }
        pitch = Mathf.Clamp(pitch, 20f, 80f);
        distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
        overviewCamera.enabled = true;
        overviewListener.enabled = true;
        ReleaseCursor();
        ApplyOrbit();
        if (menu) menu.InitializeMenuCamera(overviewCamera);
        if (startInFirstPerson && (!menu || !menu.IsMenuOpen)) SetWalking(true);
    }

    internal void SetMenuCameraActive(bool value)
    {
        if (overviewCamera) overviewCamera.enabled = !value && !walking;
        if (overviewListener) overviewListener.enabled = !value && !walking;
    }

    void Update()
    {
        if (menu && menu.BlocksTourInput) return;

        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            SetWalking(!walking);

        if (walking) return;
        var keyboard = Keyboard.current;
        if (CanToggleRoof && keyboard != null && keyboard.rKey.wasPressedThisFrame) SetRoofVisible(!showRoof);
        if (keyboard != null && floors.Length > 0)
        {
            if (keyboard.digit0Key.wasPressedThisFrame) SetFloor(0);
            if (keyboard.digit1Key.wasPressedThisFrame) SetFloor(1);
            if (keyboard.digit2Key.wasPressedThisFrame) SetFloor(2);
            if (keyboard.digit3Key.wasPressedThisFrame) SetFloor(3);
            if (keyboard.digit4Key.wasPressedThisFrame) SetFloor(4);
            if (keyboard.digit5Key.wasPressedThisFrame) SetFloor(5);
            if (keyboard.digit6Key.wasPressedThisFrame) SetFloor(6);
        }
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        if (mouse.leftButton.isPressed || mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * orbitSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * orbitSensitivity, 20f, 80f);
        }
        Zoom(mouse.scroll.ReadValue().y);
    }

    // Keep the sensitivity already saved in the scene (0.025 per raw wheel unit).
    // The Input System normally reports one unit per notch, including on Windows.
    void Zoom(float delta)
    {
        if (delta == 0f) return;
        const float unitsPerNotch = 120f;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange)
            delta /= unitsPerNotch;
#endif
        // Preserve small trackpad deltas but cap a burst of accumulated wheel events.
        float step = Mathf.Clamp(delta, -4f, 4f) * unitsPerNotch * zoomSensitivity;
        distance = Mathf.Clamp(distance - step, MinDistance, MaxDistance);
    }

    void LateUpdate()
    {
        if (!walking) ApplyOrbit();
    }

    void ApplyOrbit()
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(FocusPoint + rotation * Vector3.back * distance, rotation);
    }

    public void SetWalking(bool value)
    {
        // Do not leave the user without a view if the optional player has not been assigned.
        if (value && (walkPlayer == null || walkCameras.Length == 0)) return;
        walking = value;
        if (walking)
        {
            // Isolation is visual only. Walking always restores the complete building.
            SetFloor(0);
            SetRoofVisible(true);
            overviewCamera.enabled = false;
            overviewListener.enabled = false;
            for (int i = 0; i < walkCameras.Length; i++) walkCameras[i].enabled = i == 0;
            for (int i = 0; i < walkListeners.Length; i++) walkListeners[i].enabled = i == 0;
            walkPlayer.SetActive(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            walkPlayer.SetActive(false);
            for (int i = 0; i < walkCameras.Length; i++) walkCameras[i].enabled = false;
            for (int i = 0; i < walkListeners.Length; i++) walkListeners[i].enabled = false;
            overviewCamera.enabled = true;
            overviewListener.enabled = true;
            ReleaseCursor();
            ApplyOrbit();
        }
    }

    static void ReleaseCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void SetFloor(int number)
    {
        if (number < 0 || number > floors.Length || floors.Length == 0) return;
        int previous = selectedFloor;
        if ((previous == 0) != (number == 0))
            (distance, otherViewDistance) = (otherViewDistance, distance);
        selectedFloor = number;
        distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
        UpdateRoofVisibility();

        if (floorRenderers != null && number != previous)
        {
            if (number == 0 || previous == 0)
            {
                for (int i = 0; i < floorRenderers.Length; i++)
                    SetFloorRenderers(i, number == 0 || i == number - 1);
            }
            else
            {
                SetFloorRenderers(previous - 1, false);
                SetFloorRenderers(number - 1, true);
            }
        }
        if (target != null)
            target.position = number == 0
                ? (floors[0].position + floors[floors.Length - 1].position) / 2 + Vector3.up * .7f
                : floors[number - 1].position + Vector3.up;
        ApplyOrbit();
    }

    void SetFloorRenderers(int index, bool visible)
    {
        var renderers = floorRenderers[index];
        if (renderers == null) return;
        foreach (var item in renderers)
        {
            bool enabled = visible && item.OriginallyEnabled;
            if (item.Renderer && item.Renderer.enabled != enabled) item.Renderer.enabled = enabled;
        }
    }

#if UNITY_EDITOR
    // A newly visible floor can otherwise be drawn in the editor's cyan
    // placeholder shader. Only wait for variants used by this camera.
    bool restoreAsyncCompilation;

    void OnEnable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += BeginOverviewRender;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += EndOverviewRender;
    }

    void BeginOverviewRender(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
    {
        if (camera != overviewCamera || walking || !UnityEditor.ShaderUtil.allowAsyncCompilation) return;
        UnityEditor.ShaderUtil.allowAsyncCompilation = false;
        restoreAsyncCompilation = true;
    }

    void EndOverviewRender(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
    {
        if (camera == overviewCamera) RestoreEditorCompilation();
    }

    void RestoreEditorCompilation()
    {
        if (!restoreAsyncCompilation) return;
        UnityEditor.ShaderUtil.allowAsyncCompilation = true;
        restoreAsyncCompilation = false;
    }
#endif

    void OnDisable()
    {
#if UNITY_EDITOR
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeginOverviewRender;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= EndOverviewRender;
        RestoreEditorCompilation();
#endif
        if (floorRenderers != null)
            for (int i = 0; i < floorRenderers.Length; i++) SetFloorRenderers(i, true);
        if (selectedFloor != 0) (distance, otherViewDistance) = (otherViewDistance, distance);
        selectedFloor = 0;
        if (roof != null) foreach (var renderer in roof.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
    }

    public void SetRoofVisible(bool visible)
    {
        showRoof = visible;
        UpdateRoofVisibility();
    }

    void UpdateRoofVisibility()
    {
        if (roof != null)
            foreach (var renderer in roof.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = walking || (selectedFloor == 0 && showRoof);
    }

    public int SelectedFloor { get { return selectedFloor; } }
    public bool RoofVisible { get { return showRoof; } }
}
