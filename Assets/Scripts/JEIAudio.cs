using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public enum JEIAudioBus { Master, SFX, Ambience, UI }
public enum JEIAudioScene { MainMenu, Opening, Night, Restoration, Complete, Exploring }

public enum JEISound
{
    FootstepStone, FootstepConcrete, FootstepWood, FootstepPaving, FootstepGrass,
    FootstepTile, FootstepTileRun, FootstepStair, Land,
    DoorHandle, WoodDoorOpen, WoodDoorClose, GlassDoorOpen, GlassDoorClose,
    LiftButton, LiftDoorOpen, LiftDoorClose, LiftMove, LiftDing,
    FlashlightPickup, FlashlightOn, FlashlightOff,
    ArchivePaper, PageTurn, Confirm, ArchiveComplete, Power, TerminalBoot,
    UIClick, UIHover, ComputerHum, EmergencyHum, LeafRustle,
    KeyTaken, RingClick, LatchRefused, LatchOpen,
    LiftTrip, LiftStatic
}

/// <summary>Owns every scene audio voice and the four persistent mixer faders.</summary>
public sealed class JEIAudio : MonoBehaviour
{
    public const string ResourceRoot = "JEIAudio/";
    const string PreferenceRoot = "TheMissingArchive.Audio.";
    const int EffectVoiceCount = 12;
    const int SpatialLoopCount = 6;
    const float CrossfadeDuration = 2.5f;
    static readonly float[] Defaults = { 1f, .75f, .40f, .65f };
    static readonly string[] Parameters = { "Master", "SFX", "Ambience", "UI" };
    static JEIAudio current;
    public static event Action<JEISound> CuePlayed;

    [SerializeField] AudioMixer mixer;
    readonly AudioMixerGroup[] groups = new AudioMixerGroup[Defaults.Length];
    readonly float[] volumes = new float[Defaults.Length];
    readonly Dictionary<JEISound, AudioClip[]> clips = new();
    readonly Dictionary<JEISound, int> lastVariants = new();
    readonly AudioSource[] effects = new AudioSource[EffectVoiceCount];
    readonly AudioSource[] spatialLoops = new AudioSource[SpatialLoopCount];
    readonly Transform[] loopEmitters = new Transform[SpatialLoopCount];
    readonly JEISound[] loopSounds = new JEISound[SpatialLoopCount];
    readonly int[] effectRanks = new int[EffectVoiceCount];
    readonly AudioClip[] ambientClips = new AudioClip[2];
    AudioSource ui;
    Crossfade ambience;
    AudioReverbZone reverb;
    JEIAudioScene environment;
    bool paused, listenersOutdoors, ambienceActive, mixerReady;
    float duck = 1f;
    float uiHoverAt = -10f, uiClickAt = -10f;

    static JEIAudio Instance
    {
        get
        {
            if (current) return current;
            current = FindFirstObjectByType<JEIAudio>();
            if (!current) current = new GameObject("JEI Audio").AddComponent<JEIAudio>();
            return current;
        }
    }

    public static JEIAudioScene CurrentScene => Instance.environment;
    internal static AudioMixerGroup Output(JEIAudioBus bus) => Instance.groups[(int)bus];
    public static bool HasMixer => Instance.mixerReady;
    public static bool IsPaused => Instance.paused;
    public static float GetVolume(JEIAudioBus bus) => Instance.volumes[(int)bus];
    public static float DefaultVolume(JEIAudioBus bus) => Defaults[(int)bus];
    public static float ToDecibels(float volume) => volume <= .0001f ? -80f : Mathf.Max(-80f, 20f * Mathf.Log10(Mathf.Clamp01(volume)));

    public static void SetVolume(JEIAudioBus bus, float value)
    {
        var manager = Instance;
        int index = (int)bus;
        manager.volumes[index] = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(PreferenceRoot + Parameters[index], manager.volumes[index]);
        manager.ApplyVolume(index);
    }

    public static void RestoreDefaults()
    {
        for (int i = 0; i < Defaults.Length; i++) SetVolume((JEIAudioBus)i, Defaults[i]);
        Save();
    }

    public static void Save() => PlayerPrefs.Save();

    public static bool TryGetMixerVolume(JEIAudioBus bus, out float decibels)
    {
        var manager = Instance;
        decibels = float.NaN;
        return manager.mixer && manager.mixer.GetFloat(Parameters[(int)bus], out decibels);
    }

    public static bool HasClip(JEISound sound) => Instance.GetClips(sound).Length > 0;

    public static void SetPaused(bool value)
    {
        var manager = Instance;
        if (manager.paused == value) return;
        manager.paused = value;
        foreach (var voice in manager.effects)
        {
            // Drop the tails of transient effects while the game is paused.
            if (value) voice.Stop();
        }
        foreach (var voice in manager.spatialLoops)
        {
            if (value) voice.Pause();
            else if (voice.clip) voice.UnPause();
        }
    }

    public static void SetScene(JEIAudioScene state) => Instance.SetEnvironment(state);
    public static void Play(JEISound sound) => Instance.OneShot(sound, Vector3.zero, false);
    public static void PlayAt(JEISound sound, Vector3 position) => Instance.OneShot(sound, position, true);
    public static void PlayStep(JEISound sound, Vector3 position, bool running)
    {
        if (sound == JEISound.FootstepTile && running) sound = JEISound.FootstepTileRun;
        Instance.OneShot(sound, position, true, running);
    }
    public static void SetSpatialLoop(JEISound sound, Transform emitter, bool playing)
    {
        if (playing) Instance.SpatialLoop(sound, emitter, true);
        else if (current) current.SpatialLoop(sound, emitter, false);
    }

    public static void SetListenerContext(Vector3 position, bool outdoors, bool gym)
    {
        var manager = Instance;
        manager.listenersOutdoors = outdoors;
        if (manager.reverb.enabled != gym) manager.reverb.enabled = gym;
        if (gym) manager.reverb.transform.position = position;
        manager.UpdateAmbience();
    }

    void Awake()
    {
        if (current && current != this)
        {
            Destroy(gameObject);
            return;
        }
        current = this;
        if (!mixer) mixer = Resources.Load<AudioMixer>(ResourceRoot + "The Missing Archive");
        for (int i = 0; i < volumes.Length; i++)
        {
            volumes[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(PreferenceRoot + Parameters[i], Defaults[i]));
            if (!mixer) continue;
            var found = mixer.FindMatchingGroups(Parameters[i]);
            groups[i] = Array.Find(found, group => group.name == Parameters[i]);
        }

        ui = CreateVoice("Interface", JEIAudioBus.UI, 0f, 1f);
        ui.ignoreListenerPause = true;
        for (int i = 0; i < effects.Length; i++)
            effects[i] = CreateVoice($"Effect {i + 1}", JEIAudioBus.SFX, 1f, 14f);
        for (int i = 0; i < spatialLoops.Length; i++)
            spatialLoops[i] = CreateVoice($"Local loop {i + 1}", JEIAudioBus.Ambience, 1f, 7f);
        ambience = new Crossfade(CreateVoice("Ambience A", JEIAudioBus.Ambience, 0f, 1f), CreateVoice("Ambience B", JEIAudioBus.Ambience, 0f, 1f));
        var zone = new GameObject("Sports hall reverb");
        zone.transform.SetParent(transform, false);
        reverb = zone.AddComponent<AudioReverbZone>();
        reverb.reverbPreset = AudioReverbPreset.Auditorium;
        reverb.minDistance = .25f;
        reverb.maxDistance = 1f;
        reverb.enabled = false;
    }

    void Start()
    {
        mixerReady = mixer && Array.TrueForAll(groups, group => group);
        for (int i = 0; i < volumes.Length; i++)
        {
            if (mixerReady && !mixer.SetFloat(Parameters[i], ToDecibels(volumes[i]))) mixerReady = false;
        }
        if (!mixerReady) Debug.LogError("The Missing Archive audio mixer is missing a group or an exposed fader.");
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    void OnApplicationPause(bool value)
    {
        if (value) Save();
    }

    void OnApplicationQuit() => Save();

    void Update()
    {
        float delta = Time.unscaledDeltaTime;
        duck = Mathf.MoveTowards(duck, paused ? .36f : 1f, delta * 2f);
        ambience.Update(delta, duck);
        for (int i = 0; i < spatialLoops.Length; i++)
        {
            if (loopEmitters[i])
                spatialLoops[i].transform.position = loopEmitters[i].position;
            else if (spatialLoops[i].clip)
                StopLoop(i);
        }
    }

    void ApplyVolume(int index)
    {
        // The AudioMixer's DSP graph is ready by Start. Changes made during UI construction are applied there.
        if (mixerReady) mixer.SetFloat(Parameters[index], ToDecibels(volumes[index]));
    }

    AudioSource CreateVoice(string voiceName, JEIAudioBus bus, float spatialBlend, float distance)
    {
        var node = new GameObject(voiceName);
        node.transform.SetParent(transform, false);
        var voice = node.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.outputAudioMixerGroup = groups[(int)bus];
        voice.spatialBlend = spatialBlend;
        voice.bypassReverbZones = spatialBlend == 0f;
        voice.reverbZoneMix = spatialBlend > 0f ? .22f : 0f;
        voice.dopplerLevel = 0f;
        voice.rolloffMode = AudioRolloffMode.Linear;
        voice.minDistance = 1.1f;
        voice.maxDistance = distance;
        return voice;
    }

    void SetEnvironment(JEIAudioScene state)
    {
        if (environment == state) return;
        environment = state;
        UpdateAmbience();
    }

    void UpdateAmbience()
    {
        bool active = environment != JEIAudioScene.MainMenu;
        if (!active)
        {
            if (ambienceActive) ambience.Play(null, 0f);
            ambienceActive = false;
            return;
        }
        ambienceActive = true;
        bool outdoor = listenersOutdoors || environment == JEIAudioScene.Complete;
        int index = outdoor ? 1 : 0;
        if (!ambientClips[index]) ambientClips[index] = Resources.Load<AudioClip>(ResourceRoot + (outdoor ? "Ambience/NightAir" : "Ambience/IndoorAir"));
        ambience.Play(ambientClips[index], outdoor ? .23f : .13f);
    }

    void OneShot(JEISound sound, Vector3 position, bool spatial, bool running = false)
    {
        if (sound is JEISound.UIHover or JEISound.UIClick)
        {
            float now = Time.unscaledTime;
            if (sound == JEISound.UIHover)
            {
                if (now - uiHoverAt < .32f || now - uiClickAt < .07f) return;
                uiHoverAt = now;
            }
            else
            {
                if (now - uiClickAt < .06f) return;
                uiClickAt = now;
            }
            var uiClip = SelectClip(sound);
            if (uiClip)
            {
                ui.PlayOneShot(uiClip, sound == JEISound.UIHover ? .12f : .40f);
                CuePlayed?.Invoke(sound);
            }
            return;
        }
        if (paused) return;
        var clip = SelectClip(sound);
        if (!clip) return;
        int rank = SoundRank(sound);
        int slot = FindEffectSlot(rank);
        if (slot < 0) return;
        var voice = effects[slot];
        voice.Stop();
        voice.transform.position = position;
        voice.spatialBlend = spatial ? 1f : 0f;
        voice.maxDistance = sound switch
        {
            >= JEISound.FootstepStone and <= JEISound.Land => 5.5f,
            >= JEISound.DoorHandle and <= JEISound.GlassDoorClose => 7f,
            >= JEISound.LiftButton and <= JEISound.LiftDing => 8f,
            JEISound.ArchivePaper => 4.5f,
            _ => 10f
        };
        voice.bypassReverbZones = !spatial;
        voice.outputAudioMixerGroup = groups[(int)(sound == JEISound.LeafRustle ? JEIAudioBus.Ambience : JEIAudioBus.SFX)];
        voice.clip = clip;
        voice.loop = false;
        // Keep electronic cues stable. Small mechanical variations avoid a repeated sample sound.
        voice.pitch = sound switch
        {
            >= JEISound.FootstepStone and <= JEISound.Land => UnityEngine.Random.Range(.975f, 1.025f),
            >= JEISound.DoorHandle and <= JEISound.GlassDoorClose or JEISound.ArchivePaper or JEISound.PageTurn
                => UnityEngine.Random.Range(.985f, 1.015f),
            _ => 1f
        };
        if (running && sound != JEISound.FootstepTileRun) voice.pitch += .03f;
        voice.volume = EffectLevel(sound) * (running ? 1.15f : 1f);
        voice.priority = 152 - rank * 24;
        effectRanks[slot] = rank;
        voice.Play();
        CuePlayed?.Invoke(sound);
    }

    int FindEffectSlot(int rank)
    {
        int available = -1;
        for (int i = 0; i < effects.Length; i++)
        {
            if (!effects[i].isPlaying) return i;
            if (effectRanks[i] >= rank) continue;
            if (available < 0 || effectRanks[i] < effectRanks[available]) available = i;
        }
        return available;
    }

    static int SoundRank(JEISound sound) => sound switch
    {
        JEISound.LeafRustle => 0,
        >= JEISound.FootstepStone and <= JEISound.Land => 1,
        JEISound.Confirm or JEISound.ArchiveComplete or JEISound.LiftDing or JEISound.Power => 3,
        _ => 2
    };

    static float EffectLevel(JEISound sound) => sound switch
    {
        JEISound.FootstepTile or JEISound.FootstepTileRun or JEISound.FootstepStair => .56f,
        >= JEISound.FootstepStone and <= JEISound.FootstepGrass => .62f,
        JEISound.Land => .60f,
        JEISound.Confirm => .36f,
        JEISound.ArchiveComplete => .52f,
        JEISound.LeafRustle => .28f,
        JEISound.TerminalBoot => .30f,
        JEISound.RingClick => .46f,
        JEISound.KeyTaken or JEISound.LatchOpen or JEISound.LatchRefused => .52f,
        JEISound.DoorHandle => .35f,
        JEISound.FlashlightOn or JEISound.FlashlightOff => .42f,
        JEISound.FlashlightPickup => .46f,
        JEISound.Power => .35f,
        JEISound.LiftTrip => .68f,
        JEISound.LiftDing or JEISound.LiftButton => .42f,
        JEISound.PageTurn or JEISound.ArchivePaper => .47f,
        _ => .64f
    };

    void SpatialLoop(JEISound sound, Transform emitter, bool playing)
    {
        if (!emitter) return;
        int free = -1;
        for (int i = 0; i < spatialLoops.Length; i++)
        {
            if (!loopEmitters[i] && free < 0) free = i;
            if (loopEmitters[i] != emitter || loopSounds[i] != sound) continue;
            if (!playing) StopLoop(i);
            return;
        }
        if (!playing || free < 0) return;
        var clip = SelectClip(sound);
        if (!clip) return;
        var voice = spatialLoops[free];
        voice.clip = clip;
        voice.loop = true;
        voice.pitch = 1f;
        bool lift = sound is JEISound.LiftMove or JEISound.LiftStatic;
        voice.outputAudioMixerGroup = groups[(int)(lift ? JEIAudioBus.SFX : JEIAudioBus.Ambience)];
        voice.volume = sound == JEISound.LiftStatic ? .23f : lift ? .43f : .19f;
        voice.priority = lift ? 104 : 190;
        voice.maxDistance = lift ? 9f : 5f;
        voice.transform.position = emitter.position;
        loopEmitters[free] = emitter;
        loopSounds[free] = sound;
        voice.Play();
        CuePlayed?.Invoke(sound);
        if (paused) voice.Pause();
    }

    void StopLoop(int index)
    {
        spatialLoops[index].Stop();
        spatialLoops[index].clip = null;
        loopEmitters[index] = null;
    }

    AudioClip SelectClip(JEISound sound)
    {
        var variants = GetClips(sound);
        if (variants.Length == 0) return null;
        if (variants.Length == 1) return variants[0];
        int next = UnityEngine.Random.Range(0, variants.Length);
        if (lastVariants.TryGetValue(sound, out int prior) && next == prior)
            next = (next + 1 + UnityEngine.Random.Range(0, variants.Length - 1)) % variants.Length;
        lastVariants[sound] = next;
        return variants[next];
    }

    AudioClip[] GetClips(JEISound sound)
    {
        if (clips.TryGetValue(sound, out var variants)) return variants;
        string relative = SoundPath(sound);
        if (sound is >= JEISound.FootstepStone and <= JEISound.Land)
            variants = Resources.LoadAll<AudioClip>(ResourceRoot + relative);
        else
        {
            var clip = Resources.Load<AudioClip>(ResourceRoot + relative);
            variants = clip ? new[] { clip } : Array.Empty<AudioClip>();
        }
        if (variants.Length == 0) Debug.LogError("Missing sound: " + relative);
        clips[sound] = variants;
        return variants;
    }

    static string SoundPath(JEISound sound)
    {
        string folder = sound switch
        {
            >= JEISound.FootstepStone and <= JEISound.Land => "SFX/Footsteps/",
            >= JEISound.DoorHandle and <= JEISound.GlassDoorClose => "SFX/Doors/",
            >= JEISound.LiftButton and <= JEISound.LiftDing or JEISound.LiftTrip or JEISound.LiftStatic => "SFX/Elevator/",
            >= JEISound.FlashlightPickup and <= JEISound.FlashlightOff => "SFX/Flashlight/",
            >= JEISound.ArchivePaper and <= JEISound.ArchiveComplete => "SFX/Archive/",
            >= JEISound.KeyTaken and <= JEISound.LatchOpen => "SFX/Doors/",
            JEISound.Power or JEISound.TerminalBoot => "SFX/Power/",
            JEISound.UIClick or JEISound.UIHover => "UI/",
            _ => "Ambience/"
        };
        return folder + sound;
    }

    sealed class Crossfade
    {
        readonly AudioSource[] voices;
        readonly float[] weights = new float[2];
        readonly float[] start = new float[2];
        AudioClip target;
        int incoming = -1;
        float elapsed = CrossfadeDuration;
        float targetVolume;

        public Crossfade(AudioSource first, AudioSource second) => voices = new[] { first, second };

        public void Play(AudioClip clip, float volume)
        {
            if (clip == target) return;
            target = clip;
            incoming = -1;
            elapsed = 0f;
            targetVolume = volume;
            if (clip)
            {
                incoming = voices[0].clip == clip ? 0 : voices[1].clip == clip ? 1 : weights[0] <= weights[1] ? 0 : 1;
                if (voices[incoming].clip != clip)
                {
                    var voice = voices[incoming];
                    voice.Stop();
                    voice.clip = clip;
                    voice.loop = true;
                    voice.volume = 0f;
                    voice.priority = 112;
                    weights[incoming] = 0f;
                    voice.Play();
                }
            }
            Array.Copy(weights, start, weights.Length);
        }

        public void Update(float delta, float duck)
        {
            elapsed = Mathf.Min(CrossfadeDuration, elapsed + delta);
            float blend = Mathf.SmoothStep(0f, 1f, elapsed / CrossfadeDuration);
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i].clip) continue;
                weights[i] = Mathf.Lerp(start[i], i == incoming ? targetVolume : 0f, blend);
                voices[i].volume = weights[i] * duck;
                if (elapsed >= CrossfadeDuration && i != incoming)
                {
                    voices[i].Stop();
                    voices[i].clip = null;
                }
            }
        }
    }
}
