using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>Creates and repairs the four project audio faders through Unity's editor asset API.</summary>
public static class JEIAudioSetup
{
    public const string AudioFolder = "Assets/Resources/JEIAudio";
    public const string MixerPath = AudioFolder + "/The Missing Archive.mixer";
    const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static readonly string[] BusNames = { "Master", "SFX", "Ambience", "UI" };

    [InitializeOnLoadMethod]
    static void EnsureMixerOnImport()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.IsValidFolder(AudioFolder)) return;
            if (!AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath)) BuildMixer();
        };
    }

    [MenuItem("Tools/JEI/Story/Build Audio Mixer")]
    public static void BuildMixer()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(AudioFolder)) AssetDatabase.CreateFolder("Assets/Resources", "JEIAudio");

        // Unity has no public editor API for constructing mixer groups. Use the same entry points as the built-in mixer editor.
        var type = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("UnityEditor.Audio.AudioMixerController", false))
            .FirstOrDefault(candidate => candidate != null) ??
            throw new InvalidOperationException("Unity's AudioMixerController API is unavailable.");
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (!mixer) mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", Members).Invoke(null, new object[] { MixerPath });
        object masterGroup = type.GetProperty("masterGroup", Members).GetValue(mixer);
        var allGroups = (System.Collections.IEnumerable)type.GetMethod("GetAllAudioGroupsSlow", Members).Invoke(mixer, null);
        var groups = allGroups.Cast<AudioMixerGroup>().ToDictionary(group => group.name);
        var children = type.GetMethod("AddChildToParent", Members);
        var create = type.GetMethod("CreateNewGroup", Members);
        var exposed = type.GetProperty("exposedParameters", Members);
        Type entryType = exposed.PropertyType.GetElementType();
        var existing = (Array)exposed.GetValue(mixer);
        var entries = existing.Cast<object>().ToList();
        var guidField = entryType.GetField("guid", Members);
        var nameField = entryType.GetField("name", Members);

        foreach (string bus in BusNames)
        {
            if (!groups.TryGetValue(bus, out var group))
            {
                group = (AudioMixerGroup)create.Invoke(mixer, new object[] { bus, false });
                children.Invoke(mixer, new[] { group, masterGroup });
            }
            var volume = group.GetType().GetMethod("GetGUIDForVolume", Members).Invoke(group, null);
            entries.RemoveAll(entry => Equals(guidField.GetValue(entry), volume) || Equals(nameField.GetValue(entry), bus));
            var parameter = Activator.CreateInstance(entryType);
            guidField.SetValue(parameter, volume);
            nameField.SetValue(parameter, bus);
            entries.Add(parameter);
            EditorUtility.SetDirty(group);
        }

        var updated = Array.CreateInstance(entryType, entries.Count);
        for (int i = 0; i < entries.Count; i++) updated.SetValue(entries[i], i);
        exposed.SetValue(mixer, updated);
        EditorUtility.SetDirty((UnityEngine.Object)masterGroup);
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
        Debug.Log("The Missing Archive audio mixer is ready.");
    }
}

sealed class JEIArchiveAudioImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        const string root = JEIAudioSetup.AudioFolder + "/";
        if (!assetPath.StartsWith(root, StringComparison.Ordinal)) return;
        var importer = (AudioImporter)assetImporter;
        bool ambientBed = assetPath == root + "Ambience/IndoorAir.wav" || assetPath == root + "Ambience/NightAir.wav";
        bool streaming = ambientBed;
        importer.forceToMono = true;
        var samples = importer.defaultSampleSettings;
        samples.loadType = streaming ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        samples.compressionFormat = streaming ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
        samples.quality = .68f;
        samples.preloadAudioData = !streaming;
        importer.defaultSampleSettings = samples;
    }
}
