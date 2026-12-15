using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Places the six archive stacks on furniture in the existing tour scene.</summary>
public static class JEIArchivePlacement
{
    const string RootName = "Story archive paper stacks";
    static readonly string[] StackNames =
    {
        "Exterior Architecture - 1-005", "First Floor Records - 1-004",
        "Second Floor Records - 2-001", "Third Floor Records - 3-006",
        "Fourth Floor Records - Gallery", "Campus Events and Memories - Bench"
    };

    public static Transform[] Create(JEIStructureView view)
    {
        if (!view || view.floors == null || view.floors.Length != 6)
            throw new ArgumentException("The archive stacks require the existing six floors.", nameof(view));

        Transform parent = view.transform.parent;
        var prior = parent.Find(RootName);
        if (prior)
        {
            var existing = StackNames.Select(name => prior.Find(name)).ToArray();
            if (existing.All(item => item)) return existing;
            throw new InvalidOperationException("Existing archive stack group is incomplete.");
        }

        var spots = new[]
        {
            FindDesk(FindRoom(view.floors[0], "06_Approved_Interiors", "S01__"), view.floors[0], new Vector2(-8f, -6.2f)),
            FindDesk(FindRoom(view.floors[0], "06_Approved_Interiors", "N04__"), view.floors[0], new Vector2(13.3f, 6.2f)),
            FindDesk(FindRoom(view.floors[1], "06_Furnished_Rooms", "02-N01__"), view.floors[1], new Vector2(-13f, 6.2f)),
            FindDesk(FindRoom(view.floors[2], "06_Furnished_Rooms", "03-S01__"), view.floors[2], new Vector2(-12.175f, -6.2f)),
            FindNamedSurface(view.floors[3], "Window study desk", new Vector2(10f, -10f)),
            FindNamedSurface(view.floors[4], "Oak seat", new Vector2(-9.95f, 10.45f))
        };

        var root = new GameObject(RootName).transform;
        root.SetParent(parent, false);
        try
        {
            var result = new Transform[StackNames.Length];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = CreateStack(root, StackNames[i]);
                result[i].SetPositionAndRotation(spots[i].position, spots[i].rotation);
                SetAvailable(result[i], false, false);
            }
            return result;
        }
        catch
        {
            Object.Destroy(root.gameObject);
            throw;
        }
    }

    static Transform FindRoom(Transform floor, string groupName, string prefix)
    {
        Transform group = floor.Find(groupName);
        if (!group) throw new InvalidOperationException("The furnished room group is missing: " + groupName);
        foreach (Transform room in group.GetComponentsInChildren<Transform>(true))
            if (room.name.StartsWith(prefix, StringComparison.Ordinal)) return room;
        throw new InvalidOperationException("The requested archive room is missing: " + prefix);
    }

    static Pose FindDesk(Transform room, Transform floor, Vector2 entrance)
    {
        bool IsDesk(BoxCollider item)
        {
            string name = item.name.ToLowerInvariant();
            float top = item.bounds.max.y - floor.position.y;
            return top >= .60f && top <= .95f &&
                   (name.Contains("desk") || name.Contains("table") || name.Contains("workstation") || name == "worktop");
        }

        return FindSurface(room, floor, entrance, IsDesk, room.name);
    }

    static Pose FindNamedSurface(Transform floor, string name, Vector2 near) =>
        FindSurface(floor, floor, near, item => item.name == name, name);

    static Pose FindSurface(Transform group, Transform floor, Vector2 near, Func<BoxCollider, bool> matches, string name)
    {
        float Distance(BoxCollider item)
        {
            Vector3 local = floor.InverseTransformPoint(item.bounds.center);
            return (new Vector2(local.x, local.z) - near).sqrMagnitude;
        }

        foreach (var item in group.GetComponentsInChildren<BoxCollider>().Where(item => item.enabled && !item.isTrigger && matches(item)).OrderBy(Distance))
        {
            Vector3 size = Vector3.Scale(item.size, item.transform.lossyScale);
            if (Mathf.Abs(size.x) < .23f || Mathf.Abs(size.z) < .32f) continue;
            Quaternion rotation = Quaternion.Euler(0f, item.transform.eulerAngles.y, 0f);
            // The research table has a decorative notebook and worksheets without colliders.
            // Only the center column is clear.
            bool researchTable = item.name == "Shared oak table" && group.name.StartsWith("03-S01__", StringComparison.Ordinal);
            foreach (float dx in researchTable ? new[] { 0f } : new[] { .23f, -.23f, 0f, .36f, -.36f })
            foreach (float dz in new[] { 0f, -.20f, .20f })
            {
                float x = Mathf.Clamp(size.x * dx, -.5f * size.x + .115f, .5f * size.x - .115f);
                float z = Mathf.Clamp(size.z * dz, -.5f * size.z + .16f, .5f * size.z - .16f);
                Vector3 track = item.transform.TransformPoint(item.center) + rotation * new Vector3(x, 0f, z);
                track.y = item.bounds.max.y + .004f;
                if (Physics.CheckBox(track + Vector3.up * .02f, new Vector3(.104f, .016f, .147f), rotation,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (TryFindApproach(track, floor.position.y, out _)) return new Pose(track, rotation);
            }
        }
        throw new InvalidOperationException("No accessible surface found for the archive at " + name);
    }

    public static bool TryFindApproach(Vector3 target, float floorHeight, out Vector3 position)
    {
        foreach (float distance in new[] { 1.25f, 1.6f, 1.95f, .95f, .70f })
        for (int angle = 0; angle < 24; angle++)
        {
            Vector3 feet = target + Quaternion.Euler(0f, angle * 15f, 0f) * Vector3.back * distance;
            feet.y = floorHeight + .04f;
            if (Physics.CheckCapsule(feet + Vector3.up * .31f, feet + Vector3.up * 1.48f, .27f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(feet, Vector3.down, .17f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            Vector3 aim = target - (feet + Vector3.up * 1.65f);
            if (aim.magnitude >= 2.45f || Physics.Raycast(feet + Vector3.up * 1.65f, aim.normalized, aim.magnitude - .09f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            position = feet;
            return true;
        }
        position = Vector3.zero;
        return false;
    }

    static Transform CreateStack(Transform parent, string name)
    {
        var prefab = Resources.Load<GameObject>("MissingArchive/ArchivePaperStack");
        if (!prefab) throw new InvalidOperationException("Missing ArchivePaperStack prefab. Run the story setup in the Unity editor.");
        var root = Object.Instantiate(prefab, parent, false).transform;
        root.name = name;
        return root;
    }

    public static void SetAvailable(Transform stack, bool active, bool completed)
    {
        if (!stack) return;
        var properties = new MaterialPropertyBlock();
        Color glow = active && !completed ? new Color(.24f, .19f, .10f) : Color.black;
        foreach (var renderer in stack.GetComponentsInChildren<MeshRenderer>())
        {
            if (renderer.name != "Archive sheet") continue;
            renderer.GetPropertyBlock(properties);
            properties.SetColor("_EmissionColor", glow);
            renderer.SetPropertyBlock(properties);
        }
    }
}
