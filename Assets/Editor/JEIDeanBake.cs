using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using System.Collections.Generic;

public static class JEIDeanBake
{
    // Separate flat surfaces prevent routing between floors or across stair ramps.
    [MenuItem("JEI/Dean/Rebuild navigation for the open building")]
    public static void Bake()
    {
        var view = Object.FindFirstObjectByType<JEIStructureView>(FindObjectsInactive.Include);
        if (!view || view.floors.Length != 6) throw new System.InvalidOperationException("Open the six-floor JEI scene first.");
        Physics.SyncTransforms();
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Dean"))
            AssetDatabase.CreateFolder("Assets/Resources", "Dean");
        for (int n = 2; n <= 5; n++)
        {
            var level = view.floors[n-1];
            var sources = new List<NavMeshBuildSource>();
            var center = level.position;
            var volume = new Bounds(center + Vector3.up, new Vector3(36, 2.7f, 26));
            foreach (Collider c in Physics.OverlapBox(volume.center, volume.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c is CharacterController || c.transform.IsChildOf(view.walkPlayer.transform)) continue;
                var b = c.bounds;
                float top = b.max.y - center.y;
                if (top < -.13f || b.min.y > center.y + 1.72f) continue;
                if (c.GetComponentInParent<JEIRoomDoor>()) continue; // carved at runtime
                bool ground = top <= .12f && b.size.x > .15f && b.size.z > .15f;
                if (!ground && top <= .12f) continue;
                // Project furniture and walls to an unwalkable column, never a walkable tabletop.
                Vector3 size = b.size;
                size.y = ground ? .18f : 2.3f;
                Vector3 pos = b.center;
                pos.y = center.y + (ground ? -.09f : 1.15f);
                sources.Add(new NavMeshBuildSource {
                    shape = NavMeshBuildSourceShape.Box, size = size, area = ground ? 0 : 1,
                    transform = Matrix4x4.TRS(pos, Quaternion.identity, Vector3.one)
                });
            }
            var cfg = NavMesh.GetSettingsByID(0);
            cfg.agentHeight = 1.72f;
            cfg.agentRadius = .29f;
            cfg.agentClimb = .12f;
            cfg.agentSlope = 5;
            cfg.overrideVoxelSize = true;
            cfg.voxelSize = .055f;
            cfg.minRegionArea = 1;
            var data = NavMeshBuilder.BuildNavMeshData(cfg, sources, volume, Vector3.zero, Quaternion.identity);
            string path = $"Assets/Resources/Dean/Floor{n}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (existing) EditorUtility.CopySerialized(data, existing);
            else AssetDatabase.CreateAsset(data, path);
            Debug.Log($"DEAN_BAKE {n} {center} {sources.Count}");
        }
        AssetDatabase.SaveAssets();
    }
}
