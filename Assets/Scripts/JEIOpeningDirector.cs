using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>Uses the walking camera for the terminal, pickup, and restoration sequences.</summary>
public sealed class JEIOpeningDirector : MonoBehaviour
{
    static readonly Vector2 TerminalSize = new(960f, 540f);
    static readonly Vector3 FirstPersonBeamOffset = new(.18f, 1.53f, .10f);
    static readonly Vector3 ThirdPersonBeamOffset = new(.19f, 1.48f, .21f);
    const float TerminalFront = -.049f;
    static readonly string[] RestorationStages =
    {
        "Exterior Architecture", "Learning Spaces", "Campus Memories", "Archive Verification", "Lighting System"
    };

    [Header("Flashlight")]
    [SerializeField] float flashlightIntensity = 8f;
    [SerializeField] float flashlightRange = 16f;
    [SerializeField, Range(10f, 90f)] float flashlightAngle = 52f;
    [SerializeField, Range(0f, 1f)] float flashlightInnerRatio = .62f;

    JEIStructureView building;
    JEITourController player;
    Transform cameraTransform, deskFlashlight, heldFlashlight;
    Camera walkCamera;
    Light beam;
    internal Light Beam => beam;
    internal bool Captured { get; set; }
    internal void FlashCircuit(int floor, float level) => interiorLighting?.SetFloor(floor - 1, level);
    Action openingFinished, returnFromTerminal, endingFinished;
    Func<bool> gameplayAvailable;
    Canvas terminal;
    TextMeshProUGUI terminalStatus, titleText, bodyText, buttonText;
    Material monitorHousing, monitorGlass;
    Button terminalButton;
    JEIBriefingArt briefingArt;
    TextMeshProUGUI pageNumber;
    Image fade;
    Coroutine typing;
    Action pageAction;
    bool accepted, ended, initialized, terminalReady;
    JEIRestoredLighting interiorLighting;
    GraphicRaycaster archiveRaycaster;
    TextMeshProUGUI archiveHeading, archiveCount, archivePercent, archiveBody, archiveCaption;
    RawImage archivePhoto;
    RectTransform archiveLock;
    TextMeshProUGUI[] stageLabels;
    GameObject[] stageChecks;
    RectTransform archiveProgress, archiveTrack;
    Button archiveBack, archiveRestore;
    Func<bool> acceptRestoration;
    Coroutine endingRoutine;
    Vector3 savedCameraPosition, terminalCameraPosition, terminalWaypoint;
    Quaternion savedCameraRotation, terminalCameraRotation;
    float savedFov, savedNearClip;
    bool usingWaypoint, savedBeam, hidingHeldFlashlight, returningCamera, cinematicLighting;
    readonly List<Material> runtimeMaterials = new();
    readonly List<(Camera camera, CameraClearFlags clearFlags, Color background)> cameraSettings = new();
    AmbientMode originalAmbientMode;
    Color originalAmbient, originalSunColor;
    float originalReflection, originalSunIntensity;
    Quaternion originalSunRotation;
    bool lightingStored;

    public bool BlocksGameplay { get; private set; }
    public bool HasFlashlight { get; private set; }
    public bool IsEnding { get; private set; }
    public bool ArchiveTerminalVisible { get; private set; }
    public bool EndingExteriorActive { get; private set; }
    public bool ArchiveRoomLightsRestored => interiorLighting?.ArchiveRoomRestored == true;
    public int RestoredFloorCount => interiorLighting?.RestoredFloorCount ?? 0;
    public bool FlashlightOn => beam && beam.enabled;
    public Transform ArchiveTerminalTarget { get; private set; }

    public void Initialize(JEIStructureView view, Action onOpeningFinished)
    {
        if (initialized) return;
        initialized = true;
        building = view;
        openingFinished = onOpeningFinished;
        player = view.walkPlayer.GetComponent<JEITourController>();
        cameraTransform = player.view;
        walkCamera = cameraTransform.GetComponent<Camera>();
        BuildOpeningDesk();
        BuildArchiveTerminal();
        BuildFade();
    }

    public void SetInputAvailability(Func<bool> allowed) => gameplayAvailable = allowed;

    public void BeginOpening()
    {
        if (!initialized || accepted || BlocksGameplay) return;
        BlocksGameplay = true;
        StartCoroutine(Opening());
    }

    public bool OpenArchiveTerminal(int collected, int total, Action back, Func<bool> canRestore, Action complete)
    {
        if (!initialized || BlocksGameplay || !HasFlashlight || !ArchiveTerminalTarget || !TryFrameArchiveScreen())
            return false;
        savedCameraPosition = cameraTransform.position;
        savedCameraRotation = cameraTransform.rotation;
        savedFov = walkCamera.fieldOfView;
        savedNearClip = walkCamera.nearClipPlane;
        savedBeam = beam.enabled;
        beam.enabled = false;
        hidingHeldFlashlight = true;
        heldFlashlight.gameObject.SetActive(false);
        player.enabled = false;
        BlocksGameplay = true;
        returnFromTerminal = back;
        endingFinished = complete;
        acceptRestoration = collected == total && total > 0 && !ended ? canRestore : null;
        DisplayArchiveSummary(collected, total);
        StartCoroutine(ApproachArchiveScreen());
        return true;
    }

    public void CloseArchiveTerminal()
    {
        if (!ArchiveTerminalVisible || IsEnding || returningCamera) return;
        HideArchiveControls();
        acceptRestoration = null;
        ShowArchiveStatus(ended ? "ARCHIVE RESTORED" : "AWAITING RECORDS");
        StartCoroutine(ReturnCamera(false, returnFromTerminal));
    }

    public void ResumeAfterEnding(Action after)
    {
        if (!EndingExteriorActive || IsEnding || returningCamera) return;
        JEIAudio.SetScene(JEIAudioScene.Exploring);
        StartCoroutine(ReturnCamera(true, after));
    }

    public void SkipEnding()
    {
        if (!IsEnding || endingRoutine == null) return;
        StopCoroutine(endingRoutine);
        endingRoutine = null;
        StartCoroutine(SkipToEnding());
    }

    void Update()
    {
        if (HasFlashlight && !BlocksGameplay && building.IsWalking &&
            (gameplayAvailable == null || gameplayAvailable()) && Keyboard.current != null &&
            Keyboard.current.tKey.wasPressedThisFrame)
        {
            beam.enabled = !beam.enabled;
            JEIAudio.Play(beam.enabled ? JEISound.FlashlightOn : JEISound.FlashlightOff);
        }
    }

    void LateUpdate()
    {
        if (!HasFlashlight || !player) return;
        bool walking = building.IsWalking && player.gameObject.activeInHierarchy;
        beam.gameObject.SetActive(walking);
        bool thirdPerson = player.IsThirdPerson;
        heldFlashlight.gameObject.SetActive(walking && !Captured && !hidingHeldFlashlight && !thirdPerson);
        if (!walking) return;

        // The chase camera can move around obstacles independently of the player's aim.
        Vector3 offset = thirdPerson ? ThirdPersonBeamOffset : FirstPersonBeamOffset;
        Quaternion aim = BlocksGameplay ? cameraTransform.rotation : player.AimRotation;
        beam.transform.SetPositionAndRotation(player.transform.TransformPoint(offset), aim);
    }

    IEnumerator Opening()
    {
        player.enabled = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        var character = player.GetComponent<CharacterController>();
        character.enabled = false;
        Transform ground = building.floors[0];
        player.transform.SetPositionAndRotation(ground.TransformPoint(new Vector3(.35f, .04f, -10.9f)), ground.rotation);
        character.enabled = true;
        cameraTransform.SetPositionAndRotation(player.EyePosition, ground.rotation);
        JEIAudio.SetScene(JEIAudioScene.Opening);
        ApplyNightLighting();
        fade.gameObject.SetActive(true);
        fade.color = Color.black;
        yield return new WaitForSecondsRealtime(.35f);
        yield return Fade(1f, 0f, 1.5f);
        fade.gameObject.SetActive(false);

        // Frame the actual display and keep the bezel in shot, including at narrower aspects.
        Transform monitor = terminal.transform;
        float fitHeight = Mathf.Max(TerminalSize.y * monitor.lossyScale.y,
            TerminalSize.x * monitor.lossyScale.x / walkCamera.aspect);
        float distance = fitHeight / (1.54f * Mathf.Tan(walkCamera.fieldOfView * Mathf.Deg2Rad * .5f));
        yield return MoveCamera(monitor.position - monitor.forward * distance, monitor.rotation, 2.4f);
        terminal.worldCamera = walkCamera;
        terminal.gameObject.SetActive(true);
        JEIAudio.Play(JEISound.TerminalBoot);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowPage(1, "SYSTEM OFFLINE", "The archive is missing.",
            "When the lights went out, every photo\nin the institute’s archive disappeared.\n\nTake the flashlight. Search Floors 1–5.\nBring the photos to the archive room\non Floor 6 to restore power.",
            "CONTINUE →", () => ShowPage(2, "SECURITY WARNING", "Avoid Dean Gao.",
            "She patrols Floors 2 and 3. Walk quietly.\nKeep your flashlight pointed away from her.\nIf caught, you’ll return to a checkpoint.\n\nOn Floors 4 and 5, the last photo starts\na chase. Leave the floor by stairs or lift.",
            "ACCEPT MISSION →", AcceptMission));
    }

    void AcceptMission()
    {
        if (accepted) return;
        accepted = true;
        terminalButton.interactable = false;
        terminalReady = false;
        briefingArt.SetPage(0);
        pageNumber.text = "";
        terminalStatus.color = JEICinematicUI.Accent;
        terminalStatus.text = "RECOVERY PROTOCOL";
        titleText.text = "MISSION ACCEPTED";
        bodyText.text = "";
        buttonText.text = "";
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        StartCoroutine(Pickup());
    }

    IEnumerator Pickup()
    {
        yield return new WaitForSecondsRealtime(.65f);
        terminal.gameObject.SetActive(false);
        Transform ground = building.floors[0];
        Vector3 target = ground.TransformPoint(new Vector3(.35f, 1.58f, -10.13f));
        yield return MoveCamera(target, Quaternion.LookRotation(deskFlashlight.position - target, ground.up), .9f);
        Vector3 from = deskFlashlight.position;
        Quaternion startRotation = deskFlashlight.rotation;
        JEIAudio.Play(JEISound.FlashlightPickup);
        for (float elapsed = 0; elapsed < .65f; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / .65f);
            deskFlashlight.position = Vector3.Lerp(from, cameraTransform.TransformPoint(new Vector3(.18f, -.18f, .30f)), t);
            deskFlashlight.rotation = Quaternion.Slerp(startRotation, cameraTransform.rotation, t);
            yield return null;
        }
        deskFlashlight.gameObject.SetActive(false);
        HasFlashlight = true;
        heldFlashlight.gameObject.SetActive(true);
        beam.enabled = true;
        JEIAudio.Play(JEISound.FlashlightOn);
        yield return MoveCamera(player.EyePosition, player.transform.rotation, 1f);
        player.enabled = true;
        BlocksGameplay = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        JEIAudio.SetScene(JEIAudioScene.Night);
        openingFinished?.Invoke();
    }

    bool TryFrameArchiveScreen()
    {
        var screen = ArchiveTerminalTarget;
        var eye = player.EyePosition;
        if (screen.InverseTransformPoint(eye).z > -.14f) return false;
        terminalCameraRotation = Quaternion.LookRotation(screen.forward, screen.up);
        foreach (float distance in new[] { .68f, .77f, .91f, 1.05f })
        {
            terminalCameraPosition = screen.TransformPoint(new Vector3(0f, .42f, TerminalFront - distance));
            usingWaypoint = false;
            if (ClearCameraPath(cameraTransform.position, terminalCameraPosition)) return true;
            if (!ClearCameraPath(cameraTransform.position, eye) || !ClearCameraPath(eye, terminalCameraPosition)) continue;
            terminalWaypoint = eye;
            usingWaypoint = true;
            return true;
        }
        return false;
    }

    bool ClearCameraPath(Vector3 start, Vector3 end) => Vector3.Distance(start, end) - SafeCameraDistance(start, end) < .015f;

    float SafeCameraDistance(Vector3 start, Vector3 end)
    {
        Vector3 delta = end - start;
        float length = delta.magnitude;
        if (length <= .01f) return length;
        float distance = length;
        foreach (var hit in Physics.SphereCastAll(start, .095f, delta / length, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(player.transform) || hit.transform.IsChildOf(ArchiveTerminalTarget)) continue;
            distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - .035f));
        }
        return distance;
    }

    IEnumerator ApproachArchiveScreen()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        walkCamera.nearClipPlane = Mathf.Min(savedNearClip, .09f);
        // Frame the actual display even if the camera needs a more distant clear position.
        var panel = archiveRaycaster.transform;
        float distance = Vector3.Distance(terminalCameraPosition, panel.position);
        float height = Mathf.Max(TerminalSize.y * panel.lossyScale.y,
            TerminalSize.x * panel.lossyScale.x / walkCamera.aspect);
        float fov = 2f * Mathf.Atan(height / (2f * .78f * distance)) * Mathf.Rad2Deg;
        if (usingWaypoint) yield return MoveCamera(terminalWaypoint, terminalCameraRotation, .36f);
        yield return MoveCamera(terminalCameraPosition, terminalCameraRotation, usingWaypoint ? .85f : 1.21f, fov);
        ArchiveTerminalVisible = true;
        archiveRaycaster.enabled = true;
        archiveBack.gameObject.SetActive(true);
        archiveRestore.gameObject.SetActive(acceptRestoration != null);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        JEIAudio.Play(JEISound.TerminalBoot);
    }

    void HideArchiveControls()
    {
        ArchiveTerminalVisible = false;
        archiveRaycaster.enabled = false;
        archiveBack.gameObject.SetActive(false);
        archiveRestore.gameObject.SetActive(false);
    }

    void StartRestoration()
    {
        if (!ArchiveTerminalVisible || ended || acceptRestoration == null || !acceptRestoration()) return;
        ended = true;
        IsEnding = true;
        HideArchiveControls();
        JEIAudio.SetScene(JEIAudioScene.Restoration);
        endingRoutine = StartCoroutine(Ending());
    }

    IEnumerator Ending()
    {
        ShowArchiveStatus("Restoring the archive...", showStages: true);
        const float uploadDuration = 5.1f;
        int completed = 0;
        for (float elapsed = 0f; elapsed < uploadDuration; elapsed += Time.unscaledDeltaTime)
        {
            float amount = elapsed / uploadDuration;
            SetArchiveProgress(amount);
            if (completed < RestorationStages.Length && amount >= (completed + 1) / (float)RestorationStages.Length)
                VerifyStage(completed++);
            yield return null;
        }
        while (completed < RestorationStages.Length) VerifyStage(completed++);
        SetArchiveProgress(1f);
        yield return new WaitForSecondsRealtime(.52f);
        ShowArchiveStatus("ARCHIVE RESTORED", "All records successfully recovered.", 1f);
        yield return RaiseArchiveRoom();
        yield return PullBackFromArchive();
        yield return CutToExterior();
        yield return RevealExteriorLights();
        FinishEnding();
    }

    void VerifyStage(int index)
    {
        stageLabels[index].color = JEICinematicUI.Text;
        stageChecks[index].SetActive(true);
        JEIAudio.Play(JEISound.Confirm);
    }

    IEnumerator RaiseArchiveRoom()
    {
        JEIAudio.Play(JEISound.Power);
        const float duration = .55f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            interiorLighting.SetArchiveRoom(Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        interiorLighting.SetArchiveRoom(1f);
    }

    IEnumerator PullBackFromArchive()
    {
        var screen = ArchiveTerminalTarget;
        Vector3 start = cameraTransform.position;
        Vector3 wanted = screen.TransformPoint(new Vector3(-.9f, 1.4f, -3.15f));
        Vector3 destination = start + (wanted - start).normalized * SafeCameraDistance(start, wanted);
        Vector3 focus = screen.TransformPoint(new Vector3(4.25f, .80f, 3.2f));
        yield return MoveCamera(destination, Quaternion.LookRotation(focus - destination, screen.up), 1.5f, 58f);
        yield return new WaitForSecondsRealtime(.35f);
    }

    IEnumerator CutToExterior()
    {
        fade.gameObject.SetActive(true);
        yield return Fade(0f, 1f, .34f);
        SetCinematicLight(true);
        SetExteriorCamera(0f);
        JEIAudio.SetListenerContext(cameraTransform.position, true, false);
        EndingExteriorActive = true;
        yield return Fade(1f, 0f, .46f);
        fade.gameObject.SetActive(false);
    }

    IEnumerator RevealExteriorLights()
    {
        const float duration = 5.15f;
        const float interval = .50f;
        const float fadeTime = .38f;
        float[] amounts = new float[building.floors.Length];
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            SetExteriorCamera(Mathf.SmoothStep(0f, 1f, elapsed / duration));
            for (int i = 0; i < amounts.Length; i++)
            {
                int floor = amounts.Length - 1 - i;
                float amount = Mathf.Clamp01((elapsed - interval * i) / fadeTime);
                if (amount <= amounts[floor]) continue;
                if (amounts[floor] <= 0f) JEIAudio.Play(JEISound.Power);
                amounts[floor] = amount;
                interiorLighting.SetFloor(floor, Mathf.SmoothStep(0f, 1f, amount));
            }
            yield return null;
        }
        SetExteriorCamera(1f);
    }

    IEnumerator SkipToEnding()
    {
        fade.gameObject.SetActive(true);
        yield return Fade(fade.color.a, 1f, .20f);
        interiorLighting.SetAll();
        ShowArchiveStatus("ARCHIVE RESTORED", "All records successfully recovered.", 1f);
        SetCinematicLight(true);
        SetExteriorCamera(1f);
        JEIAudio.SetListenerContext(cameraTransform.position, true, false);
        EndingExteriorActive = true;
        yield return Fade(1f, 0f, .28f);
        fade.gameObject.SetActive(false);
        FinishEnding();
    }

    void FinishEnding()
    {
        interiorLighting.SetAll();
        endingRoutine = null;
        IsEnding = false;
        JEIAudio.SetScene(JEIAudioScene.Complete);
        var complete = endingFinished;
        endingFinished = null;
        complete?.Invoke();
    }

    void SetExteriorCamera(float amount)
    {
        Transform ground = building.floors[0];
        Vector3 position = ground.TransformPoint(Vector3.Lerp(new Vector3(-39f, 17f, -61f),
            new Vector3(-46f, 26f, -64f), amount));
        Vector3 focus = ground.TransformPoint(new Vector3(Mathf.Lerp(-11.5f, -14f, amount), 11.5f, 0f));
        cameraTransform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position, ground.up));
        walkCamera.fieldOfView = 39f;
    }

    void SetCinematicLight(bool active)
    {
        cinematicLighting = active;
        RenderSettings.ambientLight = active ? new Color(.24f, .28f, .37f) : new Color(.15f, .165f, .195f);
        if (RenderSettings.sun) RenderSettings.sun.intensity = active ? .52f : .16f;
        walkCamera.backgroundColor = active ? new Color(.038f, .061f, .116f) : new Color(.018f, .032f, .078f);
    }

    IEnumerator ReturnCamera(bool exterior, Action after)
    {
        returningCamera = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (exterior)
        {
            fade.gameObject.SetActive(true);
            yield return Fade(0f, 1f, .24f);
            cameraTransform.SetPositionAndRotation(savedCameraPosition, savedCameraRotation);
            walkCamera.fieldOfView = savedFov;
            walkCamera.nearClipPlane = savedNearClip;
            if (cinematicLighting) SetCinematicLight(false);
            JEIAudio.SetListenerContext(savedCameraPosition, false, false);
            EndingExteriorActive = false;
            yield return Fade(1f, 0f, .32f);
            fade.gameObject.SetActive(false);
        }
        else
        {
            if (usingWaypoint) yield return MoveCamera(terminalWaypoint, savedCameraRotation, .39f);
            yield return MoveCamera(savedCameraPosition, savedCameraRotation, .67f, savedFov);
            walkCamera.nearClipPlane = savedNearClip;
        }
        beam.enabled = savedBeam;
        hidingHeldFlashlight = false;
        player.enabled = true;
        BlocksGameplay = false;
        returningCamera = false;
        after?.Invoke();
    }

    IEnumerator MoveCamera(Vector3 position, Quaternion rotation, float seconds, float fov = 0f)
    {
        Vector3 start = cameraTransform.position;
        Quaternion facing = cameraTransform.rotation;
        float originalFov = walkCamera.fieldOfView;
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / seconds);
            cameraTransform.SetPositionAndRotation(Vector3.Lerp(start, position, t), Quaternion.Slerp(facing, rotation, t));
            if (fov > 0f) walkCamera.fieldOfView = Mathf.Lerp(originalFov, fov, t);
            yield return null;
        }
        cameraTransform.SetPositionAndRotation(position, rotation);
        if (fov > 0f) walkCamera.fieldOfView = fov;
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            fade.color = new Color(0, 0, 0, Mathf.Lerp(from, to, elapsed / seconds));
            yield return null;
        }
        fade.color = new Color(0, 0, 0, to);
    }

    void ShowPage(int page, string status, string heading, string text, string action, Action callback)
    {
        briefingArt.SetPage(page);
        pageNumber.text = page == 1 ? "01   /   02" : "02   /   02";
        terminalStatus.color = page == 1 ? JEICinematicUI.Accent : new Color32(255, 158, 136, 255);
        terminalStatus.text = status;
        titleText.text = heading;
        bodyText.text = text;
        pageAction = callback;
        buttonText.text = action;
        terminalButton.interactable = true;
        terminalReady = true;
        if (typing != null) StopCoroutine(typing);
        JEIAudio.Play(JEISound.UIHover);
        typing = StartCoroutine(TypeText(text.Length));
    }

    IEnumerator TypeText(int length)
    {
        bodyText.maxVisibleCharacters = 0;
        const float charactersPerSecond = 118f;
        for (float elapsed = 0; elapsed * charactersPerSecond < length; elapsed += Time.unscaledDeltaTime)
        {
            bodyText.maxVisibleCharacters = Mathf.FloorToInt(elapsed * charactersPerSecond);
            yield return null;
        }
        bodyText.maxVisibleCharacters = int.MaxValue;
        typing = null;
    }

    void RevealText()
    {
        if (typing == null) return;
        StopCoroutine(typing);
        typing = null;
        bodyText.maxVisibleCharacters = int.MaxValue;
    }

    void TerminalButtonPressed()
    {
        if (!terminalReady) return;
        if (typing != null) { RevealText(); return; }
        pageAction?.Invoke();
    }

    void ApplyNightLighting()
    {
        if (lightingStored) return;
        lightingStored = true;
        originalAmbientMode = RenderSettings.ambientMode;
        originalAmbient = RenderSettings.ambientLight;
        originalReflection = RenderSettings.reflectionIntensity;
        foreach (var camera in new[] { cameraTransform.GetComponent<Camera>(), building.GetComponent<Camera>() })
        {
            if (!camera) continue;
            cameraSettings.Add((camera, camera.clearFlags, camera.backgroundColor));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.018f, .032f, .078f);
        }
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.15f, .165f, .195f);
        RenderSettings.reflectionIntensity = .20f;
        var sun = RenderSettings.sun;
        if (sun)
        {
            originalSunIntensity = sun.intensity;
            originalSunColor = sun.color;
            originalSunRotation = sun.transform.rotation;
            sun.intensity = .16f;
            sun.color = new Color(.60f, .70f, 1f);
            sun.transform.rotation = Quaternion.Euler(24, -25, 0);
        }
        interiorLighting = new JEIRestoredLighting(building.floors);
    }

    void OnDestroy()
    {
        foreach (var material in runtimeMaterials) if (material) Destroy(material);
        if (!lightingStored) return;
        RenderSettings.ambientMode = originalAmbientMode;
        RenderSettings.ambientLight = originalAmbient;
        RenderSettings.reflectionIntensity = originalReflection;
        foreach (var setting in cameraSettings)
        {
            if (!setting.camera) continue;
            setting.camera.clearFlags = setting.clearFlags;
            setting.camera.backgroundColor = setting.background;
        }
        if (RenderSettings.sun)
        {
            RenderSettings.sun.intensity = originalSunIntensity;
            RenderSettings.sun.color = originalSunColor;
            RenderSettings.sun.transform.rotation = originalSunRotation;
        }
        interiorLighting?.Dispose();
    }

    void BuildOpeningDesk()
    {
        var root = new GameObject("Opening desk and terminal").transform;
        root.SetParent(building.floors[0], false);
        root.localPosition = new Vector3(.35f, 0, -9.24f);
        var wood = Material("Opening desk walnut", new Color(.30f, .20f, .12f));
        var metal = Material("Opening equipment", new Color(.08f, .09f, .10f));
        Box(root, "Desk top", new Vector3(0, .78f, 0), new Vector3(1.2f, .08f, .70f), wood, true);
        foreach (float x in new[] { -.48f, .48f })
            foreach (float z in new[] { -.24f, .24f })
                Box(root, "Desk leg", new Vector3(x, .38f, z), new Vector3(.07f, .76f, .07f), metal, false);
        Box(root, "Keyboard", new Vector3(-.04f, .83f, -.25f), new Vector3(.43f, .022f, .14f), metal, false);
        Box(root, "Mouse", new Vector3(.28f, .835f, -.25f), new Vector3(.075f, .03f, .11f), metal, false);
        deskFlashlight = Flashlight(root, metal, new Vector3(.39f, .84f, .12f));
        deskFlashlight.localRotation = Quaternion.Euler(0, 90, 90);
        heldFlashlight = Flashlight(cameraTransform, metal, new Vector3(.23f, -.21f, .40f));
        heldFlashlight.localRotation = Quaternion.Euler(90, 0, 0);
        heldFlashlight.gameObject.SetActive(false);

        var lightObject = new GameObject("Player flashlight");
        lightObject.transform.SetParent(building.transform, false);
        beam = lightObject.AddComponent<Light>();
        beam.type = LightType.Spot;
        beam.intensity = flashlightIntensity;
        beam.range = flashlightRange;
        beam.spotAngle = flashlightAngle;
        beam.innerSpotAngle = flashlightAngle * flashlightInnerRatio;
        beam.color = new Color(1f, .93f, .82f);
        beam.shadows = LightShadows.Soft;
        beam.shadowBias = .03f;
        beam.enabled = false;
        const float monitorScale = .00096f;
        BuildTerminalUI(BuildMonitor(root, 1.38f, .82f, monitorScale), monitorScale);

        var lamp = new GameObject("Terminal screen glow");
        lamp.transform.SetParent(root, false);
        lamp.transform.localPosition = new Vector3(0, 1.40f, -.14f);
        var screenLight = lamp.AddComponent<Light>();
        screenLight.type = LightType.Point;
        screenLight.color = new Color(.82f, .87f, .95f);
        screenLight.intensity = .16f;
        screenLight.range = 1.35f;
        screenLight.shadows = LightShadows.None;
        var deskLamp = new GameObject("Terminal desk auxiliary light");
        deskLamp.transform.SetParent(root, false);
        deskLamp.transform.localPosition = new Vector3(0, 2.4f, -.10f);
        var deskLight = deskLamp.AddComponent<Light>();
        deskLight.type = LightType.Point;
        deskLight.color = new Color(1f, .84f, .68f);
        deskLight.intensity = .85f;
        deskLight.range = 3.6f;
        deskLight.shadows = LightShadows.None;
    }

    Transform BuildMonitor(Transform parent, float center, float tableSurface, float scale)
    {
        if (!monitorHousing)
        {
            monitorHousing = Material("Monitor matte charcoal", new Color32(23, 24, 27, 255));
            monitorGlass = Material("Monitor display glass", JEICinematicUI.Background);
            monitorGlass.EnableKeyword("_EMISSION");
            monitorGlass.SetColor("_EmissionColor", JEICinematicUI.Background * .55f);
        }
        Vector2 size = TerminalSize * scale;
        float standHeight = center - size.y * .5f - tableSurface + .070f;
        Box(parent, "Monitor base", new Vector3(0, tableSurface + .011f, .046f),
            new Vector3(size.x * .34f, .022f, .23f), monitorHousing, false);
        Box(parent, "Monitor support", new Vector3(0, tableSurface + standHeight * .5f, .052f),
            new Vector3(.055f, standHeight, .043f), monitorHousing, false);
        Box(parent, "Monitor rear mount", new Vector3(0, center - size.y * .34f, .032f),
            new Vector3(.16f, .12f, .067f), monitorHousing, false);
        Box(parent, "Monitor thin bezel", new Vector3(0, center - .003f, -.020f),
            new Vector3(size.x + .020f, size.y + .026f, .041f), monitorHousing, false);
        Box(parent, "Monitor emissive display", new Vector3(0, center, -.044f),
            new Vector3(size.x, size.y, .008f), monitorGlass, false);

        var screen = new GameObject("Monitor display surface").transform;
        screen.SetParent(parent, false);
        screen.localPosition = new Vector3(0, center, TerminalFront);
        return screen;
    }

    void BuildTerminalUI(Transform screen, float scale)
    {
        var rect = BuildTerminalScreen(screen, scale);
        briefingArt = TerminalRect(rect, "Archive corridor", Vector2.zero, TerminalSize)
            .gameObject.AddComponent<JEIBriefingArt>();
        briefingArt.raycastTarget = false;
        briefingArt.transform.SetAsFirstSibling();
        terminal = rect.GetComponent<Canvas>();
        rect.gameObject.AddComponent<GraphicRaycaster>();
        var background = rect.GetComponent<Image>();
        background.raycastTarget = true;
        var revealButton = rect.gameObject.AddComponent<Button>();
        revealButton.targetGraphic = background;
        revealButton.transition = Selectable.Transition.None;
        revealButton.onClick.AddListener(RevealText);
        terminalStatus = TerminalText(rect, "", new Vector2(74, -115), new Vector2(470, 30), 19, JEICinematicUI.Accent);
        terminalStatus.characterSpacing = 9f;
        titleText = TerminalText(rect, "", new Vector2(52, -151), new Vector2(546, 71), 49, JEICinematicUI.Text);
        titleText.characterSpacing = -1.6f;
        bodyText = TerminalText(rect, "", new Vector2(55, -234), new Vector2(535, 204), 24, new Color32(209, 218, 223, 255));
        bodyText.lineSpacing = 8f;
        pageNumber = TerminalText(rect, "", new Vector2(55, -477), new Vector2(125, 34), 20, JEICinematicUI.Secondary);
        pageNumber.characterSpacing = 4f;

        var buttonRect = TerminalRect(rect, "Terminal action", new Vector2(574, -456), new Vector2(332, 64));
        var hitArea = buttonRect.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;
        hitArea.canvasRenderer.cullTransparentMesh = false;
        terminalButton = buttonRect.gameObject.AddComponent<Button>();
        terminalButton.onClick.AddListener(TerminalButtonPressed);
        buttonText = TerminalText(buttonRect, "", Vector2.zero, buttonRect.sizeDelta, 25, Color.white);
        buttonText.alignment = TextAlignmentOptions.MidlineRight;
        buttonText.characterSpacing = 2f;
        terminalButton.targetGraphic = buttonText;
        var colors = terminalButton.colors;
        colors.normalColor = JEICinematicUI.Accent;
        colors.highlightedColor = colors.selectedColor = JEICinematicUI.Text;
        colors.pressedColor = JEICinematicUI.Secondary;
        colors.fadeDuration = .15f;
        terminalButton.colors = colors;
        JEIAudioUI.Bind(terminalButton);
        rect.gameObject.SetActive(false);
    }

    static RectTransform BuildTerminalScreen(Transform screen, float scale)
    {
        var canvasObject = new GameObject("World space archive terminal", typeof(RectTransform), typeof(Canvas), typeof(Image));
        canvasObject.transform.SetParent(screen, false);
        var rect = (RectTransform)canvasObject.transform;
        rect.sizeDelta = TerminalSize;
        rect.localScale = Vector3.one * scale;
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 15;
        var background = canvasObject.GetComponent<Image>();
        background.color = JEICinematicUI.Background;
        background.raycastTarget = false;

        var brand = TerminalText(rect, "JEI / ARCHIVE", new Vector2(105, -35), new Vector2(420, 38), 26, JEICinematicUI.Text);
        brand.characterSpacing = 7f;
        var protocol = TerminalText(rect, "RECOVERY PROTOCOL", new Vector2(486, -40), new Vector2(420, 32), 21, JEICinematicUI.Secondary);
        protocol.alignment = TextAlignmentOptions.TopRight;
        protocol.characterSpacing = 3f;
        var rule = TerminalRect(rect, "Terminal header divider", new Vector2(54, -84), new Vector2(852, 2)).gameObject.AddComponent<Image>();
        rule.color = JEICinematicUI.Divider;
        rule.raycastTarget = false;
        return rect;
    }

    static RectTransform TerminalRect(RectTransform parent, string name, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static TextMeshProUGUI TerminalText(RectTransform parent, string text, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var label = TerminalRect(parent, "Terminal text", position, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = JEICinematicUI.Font;
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    void BuildArchiveTerminal()
    {
        var desk = building.floors[5].Find("06_Enclosed_Archives/Archive furniture and boxed records/Archivist's reading station");
        if (!desk) return;
        var root = new GameObject("Archive restoration terminal").transform;
        root.SetParent(desk, false);
        root.localPosition = new Vector3(-.15f, .88f, 0);
        const float monitorScale = .00074f;
        var screen = BuildTerminalScreen(BuildMonitor(root, .42f, -.0125f, monitorScale), monitorScale);
        var screenCanvas = screen.GetComponent<Canvas>();
        screenCanvas.worldCamera = walkCamera;
        archiveRaycaster = screen.gameObject.AddComponent<GraphicRaycaster>();
        var art = TerminalRect(screen, "Archive light table", Vector2.zero, TerminalSize)
            .gameObject.AddComponent<JEIBriefingArt>();
        art.transform.SetAsFirstSibling();
        art.raycastTarget = false;
        art.SetPage(JEIBriefingArt.Restoration);
        BuildArchiveCover(screen);

        // Keep the location on the screen, clear of the bezel and the moving camera.
        var room = TerminalText(screen, "ARCHIVE ROOM   /   06", new Vector2(54, -115),
            new Vector2(460, 30), 18, JEICinematicUI.Accent);
        room.characterSpacing = 9f;
        archiveHeading = TerminalText(screen, "", new Vector2(52, -152),
            new Vector2(525, 64), 47, JEICinematicUI.Text);
        archiveHeading.characterSpacing = -1.6f;
        archiveBody = TerminalText(screen, "", new Vector2(55, -229),
            new Vector2(520, 82), 24, new Color32(209,218,223,255));
        archiveBody.lineSpacing = 9f;
        archiveCount = TerminalText(screen, "", new Vector2(53, -324),
            new Vector2(390, 72), 52, JEICinematicUI.Text);
        archivePercent = TerminalText(screen, "", new Vector2(407, -343),
            new Vector2(139, 52), 32, JEICinematicUI.Accent);
        archivePercent.alignment = TextAlignmentOptions.TopRight;
        archiveTrack = TerminalRect(screen, "Archive progress track", new Vector2(54, -401), new Vector2(492, 5));
        var trackGraphic = archiveTrack.gameObject.AddComponent<Image>();
        trackGraphic.color = JEICinematicUI.Divider;
        trackGraphic.raycastTarget = false;
        archiveProgress = TerminalRect(archiveTrack, "Archive progress fill", Vector2.zero, Vector2.zero);
        archiveProgress.anchorMin = Vector2.zero;
        archiveProgress.anchorMax = Vector2.one;
        archiveProgress.offsetMin = archiveProgress.offsetMax = Vector2.zero;
        var fill = archiveProgress.gameObject.AddComponent<Image>();
        fill.color = JEICinematicUI.Accent;
        fill.raycastTarget = false;
        stageLabels = new TextMeshProUGUI[RestorationStages.Length];
        stageChecks = new GameObject[RestorationStages.Length];
        for (int i = 0; i < RestorationStages.Length; i++)
        {
            float y = -217f - i * 34f;
            stageLabels[i] = TerminalText(screen, RestorationStages[i], new Vector2(92, y),
                new Vector2(380, 34), 24, JEICinematicUI.Secondary);
            var check = TerminalRect(screen, "Verified stage", new Vector2(58, y + 1f), new Vector2(24, 29));
            AddCheckStroke(check, new Vector2(1f, -13f), new Vector2(8f, -20f));
            AddCheckStroke(check, new Vector2(8f, -20f), new Vector2(23f, -5f));
            stageChecks[i] = check.gameObject;
        }
        archiveBack = ArchiveButton(screen, "Back", new Vector2(54, -459), new Vector2(172, 52),
            TextAlignmentOptions.MidlineLeft, CloseArchiveTerminal);
        archiveRestore = ArchiveButton(screen, "RESTORE ARCHIVE →", new Vector2(550, -459),
            new Vector2(356, 52), TextAlignmentOptions.MidlineRight, StartRestoration);
        ArchiveTerminalTarget = root;
        HideArchiveControls();
        ShowArchiveStatus("AWAITING RECORDS");
    }

    void BuildArchiveCover(RectTransform screen)
    {
        RectTransform Sheet(float x, float y, float tilt, Color tint)
        {
            var print = TerminalRect(screen, "Archive print", Vector2.zero, new Vector2(244, 211));
            print.pivot = Vector2.one * .5f;
            print.anchoredPosition = new Vector2(x, -y);
            print.localRotation = Quaternion.Euler(0, 0, tilt);
            var paper = print.gameObject.AddComponent<Image>();
            paper.color = tint;
            paper.raycastTarget = false;
            return print;
        }
        Sheet(754, 271, -9, new Color32(0,0,0,105));
        Sheet(750, 262, -9, new Color32(116,143,152,255));
        Sheet(741, 261, 11, new Color32(205,176,130,255));
        Sheet(750, 272, 3, new Color32(0,0,0,88));
        var cover = Sheet(744, 265, 3, new Color32(241,236,221,255));
        var frame = TerminalRect(cover, "Photograph", new Vector2(11,-11), new Vector2(222,159));
        var mat = frame.gameObject.AddComponent<Image>();
        mat.color = new Color32(26,39,50,255);
        mat.raycastTarget = false;
        archivePhoto = TerminalRect(frame, "Institute aerial view", Vector2.zero, frame.sizeDelta)
            .gameObject.AddComponent<RawImage>();
        archivePhoto.texture = Resources.Load<Texture2D>("Art/ArchiveThumbnails/Exterior/aerial_view");
        archivePhoto.raycastTarget = false;
        if (archivePhoto.texture)
        {
            var photo = archivePhoto.texture;
            var fitted = new Vector2(photo.width,photo.height) * Mathf.Min(222f/photo.width,159f/photo.height);
            archivePhoto.rectTransform.sizeDelta = fitted;
            archivePhoto.rectTransform.anchoredPosition = (frame.sizeDelta - fitted) * new Vector2(.5f,-.5f);
        }
        archiveCaption = TerminalText(cover, "", new Vector2(14,-180), new Vector2(219,27), 15, JEICinematicUI.Background);
        archiveCaption.characterSpacing = 6f;

        archiveLock = TerminalRect(frame, "Locked", new Vector2(86,-50), new Vector2(50,60));
        void Stroke(int x, int y, int w, int h)
        {
            var line = TerminalRect(archiveLock, "Lock", new Vector2(x,-y), new Vector2(w,h)).gameObject.AddComponent<Image>();
            line.color = JEICinematicUI.Accent;
            line.raycastTarget = false;
        }
        Stroke(10,0,30,4); Stroke(10,4,4,16); Stroke(36,4,4,16);
        Stroke(0,20,50,4); Stroke(0,24,4,32); Stroke(46,24,4,32); Stroke(0,56,50,4);
        Stroke(22,34,6,12);
    }

    static void AddCheckStroke(RectTransform parent, Vector2 from, Vector2 to)
    {
        var delta = to - from;
        var rule = TerminalRect(parent, "Check mark", from, new Vector2(delta.magnitude, 3.1f));
        rule.pivot = new Vector2(0f, .5f);
        rule.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        var stroke = rule.gameObject.AddComponent<Image>();
        stroke.color = JEICinematicUI.Accent;
        stroke.raycastTarget = false;
    }

    static Button ArchiveButton(RectTransform screen, string text, Vector2 position, Vector2 size,
        TextAlignmentOptions alignment, UnityEngine.Events.UnityAction clicked)
    {
        var rect = TerminalRect(screen, text, position, size);
        var hit = rect.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        hit.canvasRenderer.cullTransparentMesh = false;
        var label = TerminalText(rect, text, Vector2.zero, size, 28, Color.white);
        label.alignment = alignment;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = label;
        var tint = button.colors;
        tint.normalColor = alignment == TextAlignmentOptions.MidlineLeft ? JEICinematicUI.Secondary : JEICinematicUI.Accent;
        tint.highlightedColor = tint.selectedColor = JEICinematicUI.Text;
        tint.pressedColor = JEICinematicUI.Secondary;
        tint.fadeDuration = .15f;
        button.colors = tint;
        button.onClick.AddListener(clicked);
        JEIAudioUI.Bind(button);
        return button;
    }

    void DisplayArchiveSummary(int collected, int total)
    {
        if (ended)
        {
            ShowArchiveStatus("ARCHIVE RESTORED", "All records successfully recovered.", 1f);
            return;
        }
        bool ready = acceptRestoration != null;
        string description = ready
            ? "All photographs have been verified.\nRestore the archive to bring back the light."
            : $"Missing photographs: {Mathf.Max(0, total - collected)}\nFind the remaining records to restore power.";
        ShowArchiveStatus(ready ? "All records recovered." : "Archive Incomplete", description,
            total > 0 ? collected / (float)total : 0f);
        archiveCount.gameObject.SetActive(true);
        archiveCount.text = $"{collected} <size=68%><color=#B6BEC5>/ {total}</color></size>";
    }

    void ShowArchiveStatus(string heading, string body = "", float amount = -1f, bool showStages = false)
    {
        bool unlocked = ended || acceptRestoration != null;
        archivePhoto.enabled = unlocked && archivePhoto.texture != null;
        archiveLock.gameObject.SetActive(!unlocked);
        archiveCaption.text = !unlocked ? "ARCHIVE LOCKED" :
            archivePhoto.enabled ? "JEI   /   AERIAL VIEW" : "JEI   /   ARCHIVE";
        archiveHeading.text = heading;
        bool idle = amount < 0f && !showStages;
        archiveHeading.fontSize = idle || showStages || ended ? 42 : 47;
        archiveHeading.rectTransform.anchoredPosition = new Vector2(52, idle ? -227 : -152);
        archiveBody.text = body;
        archiveCount.gameObject.SetActive(false);
        archivePercent.gameObject.SetActive(amount >= 0f || showStages);
        archiveTrack.gameObject.SetActive(amount >= 0f || showStages);
        for (int i = 0; i < stageLabels.Length; i++)
        {
            stageLabels[i].gameObject.SetActive(showStages);
            stageLabels[i].color = JEICinematicUI.Secondary;
            stageChecks[i].SetActive(false);
        }
        if (amount >= 0f || showStages) SetArchiveProgress(Mathf.Max(0f, amount));
    }

    void SetArchiveProgress(float amount)
    {
        amount = Mathf.Clamp01(amount);
        archiveProgress.anchorMax = new Vector2(amount, 1f);
        archivePercent.text = $"{Mathf.FloorToInt(amount * 100f)}%";
    }

    void BuildFade()
    {
        var obj = new GameObject("Opening fade", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(Image));
        obj.transform.SetParent(transform, false);
        var canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        fade = obj.GetComponent<Image>();
        fade.raycastTarget = false;
        obj.SetActive(false);
    }

    static Transform Flashlight(Transform parent, Material metal, Vector3 position)
    {
        var root = new GameObject("Flashlight").transform;
        root.SetParent(parent, false);
        root.localPosition = position;
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Flashlight body";
        body.transform.SetParent(root, false);
        body.transform.localScale = new Vector3(.055f, .10f, .055f);
        body.GetComponent<Renderer>().sharedMaterial = metal;
        Destroy(body.GetComponent<Collider>());
        return root;
    }

    Material Material(string name, Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
        material.SetFloat("_Smoothness", .20f);
        runtimeMaterials.Add(material);
        return material;
    }

    static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material material, bool collision)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = pos;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        if (!collision) Destroy(box.GetComponent<Collider>());
    }
}
