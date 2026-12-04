using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Finishes the existing stairwell wall faces without altering the shell or its colliders.</summary>
public static class JEIAfterHoursStairWalls
{
    const string AssetFolder = JEIAfterHoursStairFinishes.AssetFolder;
    const string FinishRoot = "After Hours - Stairwell Wall Finishes";
    const string PlasterName = "Warm White Stairwell Plaster";
    const string SkirtingName = "Graphite Stairwell Skirting";
    const float WallPaintOffset = .002f;
    const float SkirtingOffset = .009f;
    const float SkirtingHeight = .09f;
    const float ContactReach = .18f;
    const float CoreEnd = 3.20f;
    const float CoreInner = 12.50f;
    const float ShaftInner = 14.20f;
    const float ShaftOuter = 17.70f;

    public static void Apply(JEIStructureView view)
    {
        var plaster = JEIAfterHoursStairFinishes.FinishMaterial(PlasterName, "#E3DFD6", .14f);
        var skirting = JEIAfterHoursStairFinishes.FinishMaterial(SkirtingName, "#50504D", .20f);
        for (int index = 0; index < view.floors.Length; index++)
            FinishFloor(view.floors[index], index, plaster, skirting);
        Verify(view);
    }

    public static void Verify(JEIStructureView view)
    {
        var plaster = AssetDatabase.LoadAssetAtPath<Material>($"{AssetFolder}/{PlasterName}.mat");
        var skirting = AssetDatabase.LoadAssetAtPath<Material>($"{AssetFolder}/{SkirtingName}.mat");
        foreach (var floor in view.floors)
        {
            var finish = floor.Find(FinishRoot);
            if (!finish || !finish.GetComponent<JEIGeneratedObject>() || !finish.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh ||
                filter.sharedMesh.subMeshCount != 2 || filter.sharedMesh.GetIndexCount(0) == 0 ||
                filter.sharedMesh.GetIndexCount(1) == 0 || finish.GetComponentInChildren<Collider>(true))
                throw new InvalidOperationException("Missing visual-only stairwell wall finish on " + floor.name);

            var materials = finish.GetComponent<MeshRenderer>().sharedMaterials;
            if (materials.Length != 2 || materials[0] != plaster || materials[1] != skirting)
                throw new InvalidOperationException("Stairwell finishes must share the plaster and skirting materials.");
        }
    }

    static void FinishFloor(Transform floor, int index, Material plaster, Material skirting)
    {
        var geometry = new WallGeometry();
        var walkingSurfaces = new List<WalkingSurface>();
        foreach (var node in floor.GetComponentsInChildren<Transform>(true))
        {
            if (!node.TryGetComponent(out BoxCollider box)) continue;
            string name = node.name;
            if (name.StartsWith("Lower flight__riser_", StringComparison.Ordinal))
                walkingSurfaces.Add(new WalkingSurface(FloorBounds(floor, box), 1));
            else if (name.StartsWith("Upper flight__riser_", StringComparison.Ordinal))
                walkingSurfaces.Add(new WalkingSurface(FloorBounds(floor, box), -1));
            else if (name is "Half landing__1.50m_deep" or "Next floor landing__+3.60m")
                walkingSurfaces.Add(new WalkingSurface(FloorBounds(floor, box), 0));
        }

        foreach (var source in floor.GetComponentsInChildren<BoxCollider>(true))
        {
            if (source.name is not ("Wall" or "West stairwell wall" or "East stairwell wall" or
                "North stairwell wall" or "Limestone sill wall" or "Limestone header" or "Limestone pier" or
                "Lower ball-resistant wall" or "Upper wall fascia" or "Internal solid sill")) continue;
            if (!source.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) continue;

            Bounds bounds = FloorBounds(floor, source);
            float x = bounds.center.x;
            float z = bounds.center.z;
            int side = x < 0f ? -1 : 1;
            if (source.name is "West stairwell wall" or "East stairwell wall")
            {
                // Both sides of these thin, dedicated walls belong to the stair circulation zone.
                renderer.sharedMaterial = plaster;
                var inside = new WallFace(geometry, bounds, xAxis: true, side, -1.65f, CoreEnd);
                inside.TrimTo(walkingSurfaces);
                var circulation = new WallFace(geometry, bounds, xAxis: true, -side, -1.65f, CoreEnd);
                circulation.Skirting(-1.65f, CoreEnd, 0f);
            }
            else if (source.name == "North stairwell wall")
            {
                renderer.sharedMaterial = plaster;
                var north = new WallFace(geometry, bounds, xAxis: false, -1, side * ShaftInner, side * 17.83f);
                north.TrimTo(walkingSurfaces);
            }
            else if (Mathf.Abs(Mathf.Abs(x) - 17.85f) < .08f && bounds.size.x <= .34f)
            {
                // Structural walls on 1–3 and the solid parts of the glazed perimeters on 4–6.
                // Retain the original glass and exterior-facing material.
                var outside = new WallFace(geometry, bounds, xAxis: true, -side, -CoreEnd, CoreEnd);
                outside.Paint();
                outside.Skirting(-CoreEnd, index == 5 ? CoreEnd : -1.65f, index == 5 ? .006f : 0f);
                outside.TrimTo(walkingSurfaces);
            }
            else if (source.name == "Wall" && Mathf.Abs(Mathf.Abs(x) - 12.40f) < .03f && bounds.size.x <= .21f)
            {
                var inside = new WallFace(geometry, bounds, xAxis: true, side, -CoreEnd, CoreEnd);
                inside.Paint();
                inside.Skirting(-CoreEnd, CoreEnd, 0f);
            }
            else if (source.name == "Wall" && Mathf.Abs(Mathf.Abs(z) - 3.30f) < .03f && bounds.size.z <= .21f)
            {
                // Existing lintel and jamb breaks determine where paint and skirting stop.
                foreach (int endSide in new[] { -1, 1 })
                {
                    var end = new WallFace(geometry, bounds, xAxis: false, z > 0f ? -1 : 1,
                        endSide * CoreInner, endSide * ShaftOuter);
                    end.Paint();
                    end.Skirting(endSide * CoreInner, endSide * (z > 0f ? ShaftInner : ShaftOuter), 0f);
                    if (z > 0f) end.TrimTo(walkingSurfaces);
                }
            }
        }

        string meshName = $"Stairwell Walls and Skirting F{index + 1:00}";
        string path = $"{AssetFolder}/{meshName}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = !mesh;
        if (isNew) mesh = new Mesh { name = meshName };
        geometry.Write(mesh);
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);

        var group = floor.Find(FinishRoot);
        if (!group)
        {
            group = new GameObject(FinishRoot, typeof(MeshFilter), typeof(MeshRenderer), typeof(JEIGeneratedObject)).transform;
            group.SetParent(floor, false);
        }
        else if (!group.GetComponent<JEIGeneratedObject>())
            throw new InvalidOperationException("Cannot replace a user-authored stairwell finish on " + floor.name);
        group.GetComponent<MeshFilter>().sharedMesh = mesh;
        var finish = group.GetComponent<MeshRenderer>();
        finish.sharedMaterials = new[] { plaster, skirting };
        finish.shadowCastingMode = ShadowCastingMode.Off;
    }

    static Bounds FloorBounds(Transform floor, BoxCollider collider)
    {
        Matrix4x4 matrix = floor.worldToLocalMatrix * collider.transform.localToWorldMatrix;
        Vector3 halfSize = collider.size * .5f;
        var bounds = new Bounds(matrix.MultiplyPoint3x4(collider.center), Vector3.zero);
        for (int corner = 0; corner < 8; corner++)
        {
            var sign = new Vector3((corner & 1) == 0 ? -1 : 1,
                (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
            bounds.Encapsulate(matrix.MultiplyPoint3x4(collider.center + Vector3.Scale(sign, halfSize)));
        }
        return bounds;
    }

    readonly struct WalkingSurface
    {
        public readonly Bounds Bounds;
        public readonly int UphillZ;

        public WalkingSurface(Bounds bounds, int uphillZ)
        {
            Bounds = bounds;
            UphillZ = uphillZ;
        }
    }

    readonly struct WallFace
    {
        readonly WallGeometry geometry;
        readonly bool xAxis;
        readonly int facing;
        readonly float position, minRun, maxRun, bottom, top;

        public WallFace(WallGeometry geometry, Bounds bounds, bool xAxis, int facing, float runA, float runB)
        {
            this.geometry = geometry;
            this.xAxis = xAxis;
            this.facing = facing;
            int axis = xAxis ? 0 : 2;
            int along = xAxis ? 2 : 0;
            position = facing > 0 ? bounds.max[axis] : bounds.min[axis];
            minRun = Mathf.Max(bounds.min[along], Mathf.Min(runA, runB));
            maxRun = Mathf.Min(bounds.max[along], Mathf.Max(runA, runB));
            bottom = bounds.min.y;
            top = bounds.max.y;
        }

        public void Paint() => Strip(minRun, maxRun, bottom, top, top, slot: 0);

        public void Skirting(float a, float b, float floorHeight) =>
            Strip(Mathf.Min(a, b), Mathf.Max(a, b), floorHeight, floorHeight + SkirtingHeight,
                floorHeight + SkirtingHeight, slot: 1);

        public void TrimTo(List<WalkingSurface> walkingSurfaces)
        {
            int axis = xAxis ? 0 : 2;
            int along = xAxis ? 2 : 0;
            foreach (var walk in walkingSurfaces)
            {
                var surface = walk.Bounds;
                float edge = facing > 0 ? surface.min[axis] : surface.max[axis];
                if (Mathf.Abs(edge - position) > ContactReach) continue;
                if (!xAxis || walk.UphillZ == 0)
                {
                    Skirting(surface.min[along], surface.max[along], surface.max.y);
                    continue;
                }

                // The stepped bottom touches the tread. A sloping top joins adjacent runs.
                const float riserHeight = .15f;
                float high = surface.max.y + SkirtingHeight;
                Strip(surface.min.z, surface.max.z, surface.max.y,
                    high + (walk.UphillZ < 0 ? riserHeight : 0f),
                    high + (walk.UphillZ > 0 ? riserHeight : 0f), slot: 1);
            }
        }

        void Strip(float runA, float runB, float low, float highA, float highB, int slot)
        {
            float a = Mathf.Max(minRun, runA);
            float b = Mathf.Min(maxRun, runB);
            if (b - a < .005f) return;
            low = Mathf.Max(bottom, low);
            float topA = Mathf.Min(top, Mathf.Lerp(highA, highB, Mathf.InverseLerp(runA, runB, a)));
            float topB = Mathf.Min(top, Mathf.Lerp(highA, highB, Mathf.InverseLerp(runA, runB, b)));
            if (Mathf.Max(topA, topB) - low < .005f) return;
            topA = Mathf.Max(low, topA);
            topB = Mathf.Max(low, topB);

            float offset = slot == 0 ? WallPaintOffset : SkirtingOffset;
            Vector3 normal = (xAxis ? Vector3.right : Vector3.forward) * facing;
            geometry.Quad(Point(a, low, offset), Point(b, low, offset), Point(b, topB, offset),
                Point(a, topA, offset), normal, slot);
            if (slot == 1)
            {
                var start = Point(a, topA, WallPaintOffset);
                var end = Point(b, topB, WallPaintOffset);
                var capNormal = Vector3.Cross(end - start, normal).normalized;
                if (capNormal.y < 0f) capNormal = -capNormal;
                geometry.Quad(start, end, Point(b, topB, offset), Point(a, topA, offset), capNormal, slot);
            }
        }

        Vector3 Point(float run, float y, float depth) => xAxis
            ? new Vector3(position + facing * depth, y, run)
            : new Vector3(run, y, position + facing * depth);
    }

    sealed class WallGeometry
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uv = new();
        readonly List<int>[] triangles = { new(), new() };

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int slot)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) (b, d) = (d, b);
            int start = vertices.Count;
            foreach (Vector3 point in new[] { a, b, c, d })
            {
                vertices.Add(point);
                normals.Add(normal);
                uv.Add(Mathf.Abs(normal.y) > .5f ? new Vector2(point.x, point.z) :
                    new Vector2(Mathf.Abs(normal.x) > .5f ? point.z : point.x, point.y));
            }
            triangles[slot].AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        public void Write(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
        }
    }
}
