using UnityEngine;
using UnityEngine.AI;

[CreateAssetMenu(menuName = "JEI/Dean encounters")]
public sealed class JEIDeanSettings : ScriptableObject
{
    [System.Serializable]
    public sealed class Route
    {
        public NavMeshData surface;
        public Vector2 checkpoint;
        public Vector2[] points;
        public float patrol, chase, sight, hearing, searchSeconds;
        public Route(float walk, float run, float distance, float sound, float search)
        {
            patrol = walk; chase = run; sight = distance; hearing = sound; searchSeconds = search;
        }
    }
    public GameObject serious, friendly;
    public Material redEyes;
    public Route second = new(2, 4.5f, 8, 6, 6);
    public Route third = new(2.5f, 5.2f, 12, 9, 10);
    public Route fourth = new(2, 4.5f, 20, 6, 6);
    public Route fifth = new(2, 4.8f, 20, 6, 6);
    public Route Floor(int number) => number switch { 2 => second, 3 => third, 4 => fourth, 5 => fifth, _ => null };
    [Header("Perception and movement")]
    public float searchSpeed = 3.5f, viewAngle = 90, walkingSound = 3, breathingSound = 5, flashlight = 15;
    public float proximity = 2, catchRadius = 1, confirmSeconds = .8f, loseSeconds = 3, retryProtection = 8;
    public Vector2 spawnRange = new(15,20);
    public float floorTolerance = .09f, turnRate = 385, arrival = .28f, radius = .29f;
    [Header("Endurance")]
    public float walking = 3.5f, sprint = 6, capacity = 100, drain = 12.5f, recoverDelay = 1.5f, recovery = 12, unlock = 30;
    public float breathBob = .019f;
    [Header("Cinematics")]
    public float dim = 2, bright = 21, bloom = .48f, flashDuration = .62f, captureDuration = 3.3f;
    public Vector2 friendlySpot = new(2,-7);
    public float talkRange = 3;
    [Header("Sound")]
    public AudioClip exploration, danger, pursuit, restored, breath, pulse, sting;
    [System.Serializable] public struct Speech { public AudioClip voice; [TextArea] public string subtitle; }
    public Speech[] speech;
    public Vector2 patrolTalk = new(15,25), chaseTalk = new(6,10);
    public float crossfade = 2.2f, near = 13, voiceRange = 32;
    [Tooltip("Normal exploration only, before ducking and the player's mixer settings.")]
    [Range(0,1)] public float explorationVolume = .45f;
    [Range(0,1)] public float score = .6f, dialogue = .95f, duck = .26f, heartbeat = .55f, panting = .7f;
}
