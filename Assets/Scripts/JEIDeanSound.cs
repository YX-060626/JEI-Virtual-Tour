using UnityEngine;

internal sealed class JEIDeanSound
{
    public enum Cue { Exploration, Danger, Pursuit, Restored }
    readonly JEIDeanSettings settings;
    readonly AudioSource[] music = new AudioSource[4];
    readonly float[] gain = new float[4];
    readonly AudioSource voice, effect, pulse, breath;
    readonly Transform parent;
    float voiceLeft, compression = 1, cabinGain = 1;
    int previous = -1;
    bool paused;
    public Cue Current { get; private set; }
    public string Subtitle => voiceLeft > 0 ? settings.speech[previous].subtitle : null;
    public bool Talking => voiceLeft > 0;
    public JEIDeanSound(Transform root, JEIDeanSettings settings)
    {
        this.settings = settings;
        parent = new GameObject("Dean sound").transform;
        parent.SetParent(root, false);
        var tracks = new[] { settings.exploration, settings.danger, settings.pursuit, settings.restored };
        for (int i = 0; i < music.Length; i++) music[i] = Source(tracks[i], true, JEIAudioBus.Ambience);
        voice = Source(null, false);
        voice.volume = settings.dialogue;
        voice.rolloffMode = AudioRolloffMode.Linear;
        voice.minDistance = 4; voice.maxDistance = settings.voiceRange;
        voice.dopplerLevel = 0; voice.priority = 30;
        pulse = Source(settings.pulse, true);
        breath = Source(settings.breath, true);
        effect = Source(settings.sting, false);
        effect.volume = .54f;
    }
    AudioSource Source(AudioClip clip, bool loop, JEIAudioBus bus = JEIAudioBus.SFX)
    {
        var a = new GameObject(clip ? clip.name : "Dialogue").AddComponent<AudioSource>();
        a.transform.SetParent(parent, false);
        a.playOnAwake = false;
        a.outputAudioMixerGroup = JEIAudio.Output(bus);
        a.clip = clip; a.loop = loop; a.volume = 0;
        return a;
    }
    public void Pause(bool value)
    {
        if (paused == value) return;
        paused = value;
        foreach (AudioSource a in parent.GetComponentsInChildren<AudioSource>())
            if (value) a.Pause(); else a.UnPause();
    }
    public void Sting() => effect.Play();
    public void Depart()
    {
        if (previous != 21) { voice.Stop(); voiceLeft = 0; }
        pulse.Stop(); pulse.volume = 0;
        effect.Stop();
    }
    public void Say(int index, bool priority = false, bool cinematic = false)
    {
        if ((!priority && Talking) || index == previous || index >= settings.speech.Length) return;
        var entry = settings.speech[index];
        if (!entry.voice) return;
        voice.Stop();
        voice.spatialBlend = cinematic ? 0 : 1;
        voice.clip = entry.voice;
        previous = index;
        voiceLeft = entry.voice.length;
        voice.Play();
    }
    public void RandomLine(int first, int last, bool force = false)
    {
        int i = Random.Range(first, last + 1);
        Say(i == previous ? (i == last ? first : i + 1) : i, force);
    }
    public void EventLine(int index)
    {
        if (index == previous) Say(index == 17 ? 16 : index == 4 ? 0 : 4, true);
        else Say(index, true);
    }
    static void Loop(AudioSource source, float level, bool keepPlaying = false)
    {
        source.volume = level;
        bool play = keepPlaying || level > 0;
        if (play && !source.isPlaying) source.Play();
        else if (!play && source.isPlaying) source.Stop();
    }
    public void Mix(Cue target, Vector3 speaker, float fatigue, bool searching, float dt, bool outage = false)
    {
        voice.transform.position = speaker;
        voiceLeft -= dt;
        if (Current == Cue.Restored) target = Cue.Restored;
        Current = target;
        cabinGain = Mathf.MoveTowards(cabinGain, outage ? .16f : 1f, dt * .65f);
        compression = Mathf.MoveTowards(compression, Talking ? settings.duck : 1f - .58f * fatigue, dt * 3);
        for (int i = 0; i < music.Length; i++)
        {
            gain[i] = Mathf.MoveTowards(gain[i], i == (int)target ? 1 : 0, dt / Mathf.Max(.05f,settings.crossfade));
            Cue track = (Cue)i;
            float volume = track == Cue.Exploration ? settings.explorationVolume : settings.score;
            if (track == Cue.Danger && searching) volume *= .48f;
            if (target == Cue.Restored && track != Cue.Restored)
                gain[i] = Mathf.MoveTowards(gain[i], 0, dt * 3);

            // Keep the exploration playhead moving silently through danger and pursuit.
            // Restoration ends the loop for the rest of this playthrough.
            bool keepPlaying = track == Cue.Exploration && target != Cue.Restored;
            Loop(music[i], volume * gain[i] * compression * cabinGain, keepPlaying);
        }
        float beat = target == Cue.Pursuit ? settings.heartbeat : 0;
        Loop(pulse, Mathf.MoveTowards(pulse.volume, beat, dt * 2) );
        Loop(breath, fatigue * settings.panting);
    }
}
