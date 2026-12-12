using System;
using UnityEngine;

/// <summary>Translates actual player motion and nearby architecture into sound cues.</summary>
internal sealed class JEIWalkingAudio
{
    // The visible pavement and lawn share the campus base collider. These
    // rectangles match the paved strips drawn by JEIAfterHoursCampus.
    static readonly Rect[] CampusPavement =
    {
        new(-2.18f, -32.5f, 4.36f, 14.72f),
        new(-18.5f, -19.005f, 37f, 2.15f),
        new(-21.45f, 14.585f, 42.9f, 2.15f),
        new(19.48f, -17.9525f, 2.14f, 33.125f),
        new(-21.62f, -17.9525f, 2.14f, 33.125f),
        new(17.975f, -5.475f, 2.35f, 1.75f),
        new(17.975f, 3.725f, 2.35f, 1.75f),
        new(-20.325f, -5.475f, 2.35f, 1.75f),
        new(-20.325f, 3.725f, 2.35f, 1.75f)
    };

    readonly Transform actor;
    readonly Transform[] floors;
    readonly RaycastHit[] groundHits = new RaycastHit[8];
    readonly BoxCollider[] campusColliders;
    // Keep fractional footfall phase across gait changes and short stair descents.
    const float StartPhase = .55f;
    float stepPhase = StartPhase, airborneTime, nextEnvironment, nextLeaves;
    Transform computerHum, emergencyHum;

    public JEIWalkingAudio(Transform actor)
    {
        this.actor = actor;
        var overview = UnityEngine.Object.FindFirstObjectByType<JEIStructureView>();
        floors = overview && overview.floors != null ? overview.floors : Array.Empty<Transform>();
        var campus = floors.Length > 0 && floors[0] ? floors[0].Find("After Hours campus grounds") : null;
        campusColliders = campus ? campus.GetComponentsInChildren<BoxCollider>() : Array.Empty<BoxCollider>();
    }

    public void ResetMovement()
    {
        stepPhase = StartPhase;
        airborneTime = 0f;
        nextEnvironment = 0f;
    }

    public void Suspend()
    {
        ResetMovement();
        UpdateNearbyLoop(JEISound.ComputerHum, ref computerHum, null);
        UpdateNearbyLoop(JEISound.EmergencyHum, ref emergencyHum, null);
    }

    public void AdvanceSteps(bool running, bool grounded, float impactVelocity, float distance, float elapsed)
    {
        if (!grounded)
        {
            airborneTime += elapsed;
            if (airborneTime >= .12f) stepPhase = 0f;
            return;
        }
        if (airborneTime >= .12f && impactVelocity < -3.1f)
        {
            JEIAudio.PlayAt(JEISound.Land, actor.position);
            airborneTime = stepPhase = 0f;
            return;
        }
        airborneTime = 0f;
        if (distance < .08f * elapsed || elapsed <= 0f)
        {
            stepPhase = StartPhase;
            return;
        }
        // At the tour's 3.2 / 5.8 m/s the intervals are 0.50 / 0.32 s.
        // A blocked or sliding controller advances only as far as it actually moved.
        stepPhase += distance / (running ? 1.86f : 1.60f);
        if (stepPhase < 1f) return;
        stepPhase %= 1f;
        JEIAudio.PlayStep(FootstepSurface(), actor.position, running);
    }

    JEISound FootstepSurface()
    {
        Vector3 origin = actor.position + Vector3.up * .28f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, .72f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Collider surface = null;
        float closest = float.PositiveInfinity;
        float contactHeight = actor.position.y;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.distance >= closest || hit.transform.IsChildOf(actor)) continue;
            closest = hit.distance;
            surface = hit.collider;
            contactHeight = hit.point.y;
        }
        // Use the supporting tread height so the sound changes at the fifth-floor landing.
        bool lowerLevel = floors.Length >= 5 && floors[4] &&
            contactHeight < floors[4].position.y - .05f;
        JEISound hardFloor = lowerLevel ? JEISound.FootstepTile : JEISound.FootstepStone;
        if (!surface) return hardFloor;

        // Stair finishes are drawn on top of the original tread and landing colliders.
        // Classify by the shared stair hierarchy before reading the slab's material.
        if (surface.transform.parent &&
            surface.transform.parent.name is "STAIR_A__WEST" or "STAIR_B__EAST")
            return JEISound.FootstepStair;

        if (surface.name == "Accessible side exit ramp") return JEISound.FootstepPaving;
        if (surface.name == "External ground" && floors.Length > 0 && floors[0])
        {
            Vector3 local = floors[0].InverseTransformPoint(actor.position);
            Vector2 point = new(local.x, local.z);
            foreach (Rect paved in CampusPavement)
                if (paved.Contains(point)) return JEISound.FootstepPaving;
            return Mathf.Abs(local.x) < 26f && local.z > -24.5f && local.z < 21f
                ? JEISound.FootstepGrass : JEISound.FootstepConcrete;
        }

        var renderer = surface.GetComponent<Renderer>();
        string material = renderer && renderer.sharedMaterial ? renderer.sharedMaterial.name : "";
        if (material.Contains("Terrazzo", StringComparison.OrdinalIgnoreCase) ||
            material.Contains("Stone", StringComparison.OrdinalIgnoreCase)) return hardFloor;
        // The archive planks are a finish laid over the original solid slab.
        var archiveFloor = floors.Length == 6 ? floors[5] : null;
        if (archiveFloor && archiveFloor.Find("06_Enclosed_Archives") && surface.transform.IsChildOf(archiveFloor) &&
            Mathf.Abs(archiveFloor.InverseTransformPoint(actor.position).y) < .12f) return JEISound.FootstepWood;
        if (material.Contains("Concrete", StringComparison.OrdinalIgnoreCase) ||
            material.Contains("Sports_Court", StringComparison.OrdinalIgnoreCase))
            return lowerLevel ? JEISound.FootstepTile : JEISound.FootstepConcrete;
        if (material.Contains("Oak", StringComparison.OrdinalIgnoreCase) ||
            material.Contains("Wood", StringComparison.OrdinalIgnoreCase) ||
            material.Contains("Plank", StringComparison.OrdinalIgnoreCase)) return JEISound.FootstepWood;

        return hardFloor;
    }

    public void UpdateEnvironment(Vector3 listener)
    {
        float now = Time.unscaledTime;
        if (now < nextEnvironment || floors.Length == 0 || !floors[0]) return;
        nextEnvironment = now + .23f;
        Vector3 ground = floors[0].InverseTransformPoint(actor.position);
        bool outdoor = ground.y < 2.7f && (Mathf.Abs(ground.x) > 18.15f || Mathf.Abs(ground.z) > 13.15f);
        bool gym = floors.Length > 4 && floors[4] &&
            Mathf.Abs(actor.position.y - floors[4].position.y) < .85f &&
            Mathf.Abs(ground.x) < 14f && ground.z > -8f && ground.z < 12f;
        JEIAudio.SetListenerContext(listener, outdoor, gym);
        int level = NearestFloor();
        Transform terminal = null;
        if (level == 0) terminal = floors[0].Find("Opening desk and terminal");
        else if (level == 5)
            terminal = floors[5].Find("06_Enclosed_Archives/Archive furniture and boxed records/Archivist's reading station/Archive restoration terminal");
        if (outdoor || (terminal && (terminal.position - listener).sqrMagnitude > 14f)) terminal = null;
        UpdateNearbyLoop(JEISound.ComputerHum, ref computerHum, terminal);
        Transform lamps = !outdoor && level >= 0 ? floors[level].Find("Emergency Lights") : null;
        Transform closestLamp = null;
        float closestSquared = 13f;
        if (lamps)
            foreach (Transform lamp in lamps)
            {
                float distance = (lamp.position - listener).sqrMagnitude;
                if (distance >= closestSquared) continue;
                closestLamp = lamp;
                closestSquared = distance;
            }
        UpdateNearbyLoop(JEISound.EmergencyHum, ref emergencyHum, closestLamp);

        if (!outdoor || now < nextLeaves) return;
        nextLeaves = now + UnityEngine.Random.Range(7f, 14f);
        Collider tree = null;
        closestSquared = 64f;
        foreach (var part in campusColliders)
        {
            if (!part || part.name != "Tree trunk collision") continue;
            float distance = (part.transform.position - listener).sqrMagnitude;
            if (distance >= closestSquared) continue;
            tree = part;
            closestSquared = distance;
        }
        if (tree) JEIAudio.PlayAt(JEISound.LeafRustle, tree.transform.position + Vector3.up * 1.4f);
    }

    int NearestFloor()
    {
        int level = -1;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < floors.Length; i++)
        {
            if (!floors[i]) continue;
            float distance = Mathf.Abs(floors[i].position.y - actor.position.y);
            if (distance >= nearest) continue;
            nearest = distance;
            level = i;
        }
        return level;
    }

    static void UpdateNearbyLoop(JEISound sound, ref Transform old, Transform current)
    {
        if (old == current) return;
        if (old) JEIAudio.SetSpatialLoop(sound, old, false);
        old = current;
        if (old) JEIAudio.SetSpatialLoop(sound, old, true);
    }
}
