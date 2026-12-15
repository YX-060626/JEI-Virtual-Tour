using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Group opaque, stationary furniture by room. Keep the original hierarchy,
/// colliders, interactive doors and transparent panels intact for the tour.</summary>
internal sealed class JEIRoomBatches
{
    readonly List<MeshRenderer> sources = new();
    readonly List<(GameObject root, Mesh mesh)> batches = new();
    readonly List<Material> materials = new();
    readonly Dictionary<(Material, ShadowCastingMode, bool, uint, int), List<MeshRenderer>> groups = new();
    readonly List<MeshRenderer> renderers = new();

    public JEIRoomBatches(Transform[] floors)
    {
        foreach (var floor in floors)
        {
            if (!floor) continue;
            AddRooms(floor.Find("06_Approved_Interiors"));
            AddRooms(floor.Find("06_Furnished_Rooms"));
            AddRooms(floor.Find("08_Service_Areas"));
            AddRooms(floor.Find("09_Public_Restrooms"));
        }
        groups.Clear();
        renderers.Clear();
        materials.Clear();
    }

    void AddRooms(Transform interiors)
    {
        if (!interiors) return;
        foreach (Transform room in interiors)
        {
            room.GetComponentsInChildren(false, renderers);
            if (renderers.Count < 4) continue;
            groups.Clear();
            foreach (var r in renderers)
            {
                r.GetSharedMaterials(materials);
                if (materials.Count != 1) continue;
                var material = materials[0];
                if (!r.enabled || r.forceRenderingOff || r.isPartOfStaticBatch || r.lightmapIndex >= 0 ||
                    !material || material.renderQueue > (int)RenderQueue.GeometryLast || r.HasPropertyBlock() ||
                    !r.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh ||
                    !filter.sharedMesh.isReadable || filter.sharedMesh.subMeshCount != 1 ||
                    filter.sharedMesh.vertexCount > 1024 ||
                    r.localToWorldMatrix.determinant <= 0f ||
                    r.GetComponentInParent<JEIGlassOfficeDoor>() || r.GetComponentInParent<JEIRoomDoor>() ||
                    r.GetComponentInParent<Animator>()) continue;
                var key = (material, r.shadowCastingMode, r.receiveShadows, r.renderingLayerMask, r.gameObject.layer);
                if (!groups.TryGetValue(key, out var list)) groups.Add(key, list = new List<MeshRenderer>());
                list.Add(r);
            }
            foreach (var group in groups.Values)
                if (group.Count >= 4) Combine(room, group);
        }
    }

    void Combine(Transform room, List<MeshRenderer> group)
    {
        var parts = new CombineInstance[group.Count];
        var toRoom = room.worldToLocalMatrix;
        int vertices = 0;
        for (int i = 0; i < group.Count; i++)
        {
            var part = group[i];
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            vertices += mesh.vertexCount;
            parts[i] = new CombineInstance { mesh = mesh, transform = toRoom * part.localToWorldMatrix };
        }
        var combined = new Mesh { name = "Room furnishings", indexFormat = vertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        combined.CombineMeshes(parts, true, true);
        combined.UploadMeshData(true);
        var first = group[0];
        var go = new GameObject(combined.name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = first.gameObject.layer };
        go.transform.SetParent(room, false);
        var filter = go.GetComponent<MeshFilter>();
        filter.sharedMesh = combined;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = first.sharedMaterial;
        renderer.shadowCastingMode = first.shadowCastingMode;
        renderer.receiveShadows = first.receiveShadows;
        renderer.renderingLayerMask = first.renderingLayerMask;
        batches.Add((go, combined));
        foreach (var part in group) part.forceRenderingOff = true;
        sources.AddRange(group);
    }

    public void Dispose()
    {
        foreach (var part in sources) if (part) part.forceRenderingOff = false;
        foreach (var (root, mesh) in batches)
        {
            if (mesh) Object.Destroy(mesh);
            if (root) Object.Destroy(root);
        }
    }
}
