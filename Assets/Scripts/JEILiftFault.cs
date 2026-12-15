using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Chapter = JEIArchiveProgress.Chapter;

/// <summary>One per story session. Never changes a floor, a door pose or the passenger controller.</summary>
internal sealed class JEILiftFault
{
    const string Warning = "Warning. Elevator power failure. Please restore the power connection.";
    const string Restored = "Power restored. Elevator operation resumed.";
    const string Clips = JEIAudio.ResourceRoot + "SFX/Elevator/";
    const float Dwell = 2.5f;

    readonly JEIStoryGame story;
    readonly JEIDeanDirector dean;
    readonly JEIStructureView view;
    readonly JEITourHUD menu;
    readonly Transform station;
    readonly JEITourController player;
    readonly Light lamp;
    readonly Renderer diffuser;
    readonly MaterialPropertyBlock emergency = new();
    readonly MaterialPropertyBlock original = new();
    readonly AudioClip failureLine, restoredLine;
    readonly AudioSource voice;
    readonly GameObject display;
    readonly TMP_Text headline, detail;
    readonly JEICircuitPanel panel;
    Color lampColor;
    float lampPower;
    bool lampEnabled, deferred, paused, restoring, warned;
    float dwell, elapsed, captionTime;
    Action resume;

    public bool Active { get; private set; }
    public bool Consumed { get; private set; }
    public bool PanelOpen => panel.Visible;
    public bool Hold => !view.IsWalking || menu.IsMenuOpen || story.BlocksGameplay;
    public bool CanFail => !Consumed && !Active && !deferred && !Hold && !dean.Escaping &&
        story.Progress.CurrentChapter is Chapter.Building or Chapter.LearningSpaces or Chapter.Memories or Chapter.ReturnArchives;
    public string Caption => captionTime > 0 ? (restoring ? Restored : Warning) : null;
    // The selector is recessed beside the door. Accept close approaches from either side
    // without a precision raycast, including when the third-person camera hits the cabin wall.
    bool InReach
    {
        get
        {
            var relative = station.InverseTransformPoint(player.EyePosition);
            return relative.x * relative.x + relative.z * relative.z <= 1.75f * 1.75f;
        }
    }
    public string Prompt => InReach ? "E — Repair control panel" : "Approach the panel beside the doors";

    public JEILiftFault(JEIStoryGame game, JEIDeanDirector director, JEIStructureView building,
        JEITourHUD hud, Transform cabin)
    {
        story = game;
        dean = director;
        view = building;
        menu = hud;
        player = building.walkPlayer.GetComponent<JEITourController>();
        station = cabin.Find("Floor selector");
        lamp = cabin.Find("Cabin downlight").GetComponent<Light>();
        diffuser = cabin.Find("Warm overhead panel").GetComponent<Renderer>();
        failureLine = Resources.Load<AudioClip>(Clips + "LiftWarning");
        restoredLine = Resources.Load<AudioClip>(Clips + "LiftRestored");
        voice = station.gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.volume = .9f;
        voice.priority = 24;
        voice.spatialBlend = 0;
        voice.outputAudioMixerGroup = JEIAudio.Output(JEIAudioBus.SFX);
        display = new GameObject("Cabin fault display", typeof(RectTransform), typeof(Canvas), typeof(Image));
        var face = display.GetComponent<RectTransform>();
        face.SetParent(station, false);
        face.sizeDelta = new Vector2(800, 380);
        face.localPosition = new Vector3(.053f, .676f, -.028f);
        face.localScale = Vector3.one * .00075f;
        display.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        display.GetComponent<Image>().color = new Color32(12, 14, 18, 255);
        headline = JEICircuitPanel.Label(face, "SYSTEM FAILURE", 0, 47, 790, 115, 77);
        headline.fontStyle = FontStyles.Bold;
        detail = JEICircuitPanel.Label(face, "POWER CONNECTION LOST", 0, -63, 790, 85, 46);
        display.SetActive(false);
        panel = new JEICircuitPanel(menu.Interface, Close, Restore);
    }

    public void ObserveBoarding(bool inside, bool doorway)
    {
        // Once a chase touches boarding, even losing sight before closure must not interrupt escape.
        if (inside || doorway) deferred |= dean.Escaping;
        else deferred = false;
        if (!inside || deferred) dwell = 0;
    }

    public bool ReadyToClose(float dt)
    {
        if (!CanFail) return false;
        dwell += dt;
        return dwell >= Dwell;
    }

    public void Begin(Action resumeRide)
    {
        Active = true;
        resume = resumeRide;
        dean.BeginLiftFailure();
        story.RefreshProgress();
        lampEnabled = lamp.enabled;
        lampPower = lamp.intensity;
        lampColor = lamp.color;
        diffuser.GetPropertyBlock(original);
        lamp.enabled = false;
        SetLight(0, 0);
        SetSign(false);
        display.SetActive(true);
        JEIAudio.PlayAt(JEISound.LiftTrip, station.position);
        JEIAudio.SetSpatialLoop(JEISound.LiftStatic, station, true);
    }

    public void ShowDisplay(bool visible)
    {
        if (display.activeSelf != (visible && Active)) display.SetActive(visible && Active);
    }

    void SetSign(bool ready)
    {
        headline.fontSize = ready ? 65 : 77;
        headline.text = ready ? "POWER RESTORED" : "SYSTEM FAILURE";
        detail.text = ready ? "OPERATION RESUMED" : "POWER CONNECTION LOST";
        headline.color = detail.color = ready ? JEICircuitPanel.Green : new Color32(255, 69, 60, 255);
    }

    void SetLight(float red, float normal)
    {
        lamp.color = Color.Lerp(new Color(1, .026f, .012f), lampColor, normal);
        lamp.intensity = Mathf.Lerp(red * 7.2f, lampPower, normal);
        lamp.enabled = lamp.intensity > 0;
        Color lens = Color.Lerp(new Color(1, .015f, .005f) * red, lampColor, normal);
        lens.a = 1;
        emergency.SetColor("_BaseColor", lens);
        emergency.SetColor("_EmissionColor", lens * 1.4f);
        diffuser.SetPropertyBlock(emergency);
    }

    public void PauseVoice(bool value)
    {
        if (paused == value) return;
        paused = value;
        if (paused) voice.Pause();
        else if (voice.clip) voice.UnPause();
    }

    void Speak(AudioClip line)
    {
        voice.Stop();
        voice.clip = line;
        if (line) voice.Play();
        captionTime = line ? line.length : 3f;
    }

    public void Tick()
    {
        if (paused) PauseVoice(false);
        float dt = Time.deltaTime;
        elapsed += dt;
        captionTime = Mathf.Max(0, captionTime - dt);
        if (restoring)
        {
            SetLight(.65f, Mathf.SmoothStep(0, 1, elapsed / 1.2f));
            if (elapsed >= 1.4f && captionTime <= 0) Finish();
            return;
        }
        if (!warned && elapsed >= .55f)
        {
            warned = true;
            Speak(failureLine);
        }
        float pulse = .72f + .26f * Mathf.Sin(2.65f * elapsed);
        SetLight(pulse * Mathf.SmoothStep(0, 1, (elapsed - .12f) / .32f), 0);
        if (PanelOpen)
        {
            if (!panel.Solving && Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
            else panel.Tick(dt, Caption);
        }
        else if (Keyboard.current?.eKey.wasPressedThisFrame == true && InReach)
        {
            story.OpenModal();
            panel.Open(Caption);
        }
    }

    void Close()
    {
        if (restoring || panel.Solving || !PanelOpen) return;
        panel.Hide();
        story.CloseModal();
    }

    void Restore()
    {
        if (!Active || restoring) return;
        restoring = true;
        elapsed = 0;
        SetSign(true);
        JEIAudio.SetSpatialLoop(JEISound.LiftStatic, station, false);
        JEIAudio.Play(JEISound.Power);
        Speak(restoredLine);
        panel.Success(Restored);
    }

    void Finish()
    {
        Active = false;
        Consumed = true;
        lamp.enabled = lampEnabled;
        lamp.color = lampColor;
        lamp.intensity = lampPower;
        diffuser.SetPropertyBlock(original);
        display.SetActive(false);
        panel.Hide();
        story.CloseModal();
        story.RefreshProgress();
        resume();
        resume = null;
    }

    public void Dispose()
    {
        if (station && Active) JEIAudio.SetSpatialLoop(JEISound.LiftStatic, station, false);
        panel.Dispose();
    }
}
