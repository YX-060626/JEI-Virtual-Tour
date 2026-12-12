using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Surface-only finishes for the existing six-floor stair geometry.</summary>
public static class JEIAfterHoursStairFinishes
{
    internal const string AssetFolder = "Assets/JEI_AfterHours/Stairs";
    const string FlightFinish = "After Hours - Treads and nosings";
    const string ArrivalFinish = "After Hours - Floor landings";
    const string HalfLanding = "Half landing__1.50m_deep";
    const string TopLanding = "Next floor landing__+3.60m";
    const float StripDepth = .042f;
    const float StripLip = .008f;
    const float TilesPerMetre = 1.35f;
    const int Terrazzo = 0, Riser = 1, Nosings = 2;

    public static void Apply(JEIStructureView view)
    {
        if (!view || view.floors.Length != 6)
            throw new InvalidOperationException("The stair finishes require the six-floor tour.");

        if (!AssetDatabase.IsValidFolder(AssetFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/JEI_AfterHours"))
                AssetDatabase.CreateFolder("Assets", "JEI_AfterHours");
            AssetDatabase.CreateFolder("Assets/JEI_AfterHours", "Stairs");
        }

        // Reuse the previous concrete asset's GUID for the replacement finish.
        string concrete = AssetFolder + "/Light Concrete.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(concrete) &&
            !AssetDatabase.LoadAssetAtPath<Material>(AssetFolder + "/Warm Terrazzo.mat"))
        {
            string error = AssetDatabase.RenameAsset(concrete, "Warm Terrazzo");
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
        }

        var terrazzo = FinishMaterial("Warm Terrazzo", "#B8B4AA", .18f);
        terrazzo.mainTexture = TerrazzoTexture();
        terrazzo.mainTextureScale = Vector2.one;
        terrazzo.mainTextureOffset = Vector2.zero;
        var riser = FinishMaterial("Mid Grey Risers", "#96938C", .20f);
        var strip = FinishMaterial("Dark Anti-slip Nosing", "#454545", .14f);
        Material[] palette = { terrazzo, riser, strip };

        int flights = 0, treads = 0, landings = 0;
        for (int index = 0; index < view.floors.Length; index++)
        {
            var floor = view.floors[index];
            if (!floor) throw new InvalidOperationException("Missing a stair floor.");
            foreach (var root in floor.GetComponentsInChildren<Transform>(true))
            {
                if (root.name != "STAIR_A__WEST" && root.name != "STAIR_B__EAST") continue;
                BuildFlightFinish(root, view.floors, index, palette);
                treads += 22;
                flights += 2;
                landings++;
            }
            BuildFloorLandings(floor, index, palette);
        }
        if (flights != 24 || treads != 264 || landings != 12)
            throw new InvalidOperationException($"Unexpected stair coverage: {flights} flights, {treads} treads, {landings} half landings.");
        Verify(view);
        Debug.Log($"JEI_STAIR_SURFACES: {flights} flights, {treads} treads, {landings} half landings and all six floor arrivals finished.");
    }

    static void BuildFlightFinish(Transform stair, Transform[] floors, int index, Material[] palette)
    {
        var surface = new SurfaceMesh();
        float side = stair.name == "STAIR_A__WEST" ? -1f : 1f;
        int treads = 0;
        bool halfLanding = false;
        foreach (Transform part in stair)
        {
            bool lower = part.name.StartsWith("Lower flight__riser_", StringComparison.Ordinal);
            bool upper = part.name.StartsWith("Upper flight__riser_", StringComparison.Ordinal);
            if (lower || upper)
            {
                Bounds box = HideOriginalBox(part, palette[Terrazzo]);
                surface.Step(box, upper, box.min.x, box.max.x);
                treads++;
            }
            else if (part.name == HalfLanding)
            {
                Bounds box = HideOriginalBox(part, palette[Terrazzo]);
                surface.Step(box, false, side * 16.8f - .75f, side * 16.8f + .75f);
                halfLanding = true;
            }
            else if (part.name == TopLanding)
            {
                Bounds box = HideOriginalBox(part, palette[Terrazzo]);
                float topY = stair.TransformPoint(box.max).y;
                bool joinsFloor = Array.Exists(floors, floor => floor && Mathf.Abs(floor.position.y - topY) < .02f);
                // Storey slabs provide the same visible surface at their shared landing.
                if (!joinsFloor) surface.Step(box, true, side * 15f - .75f, side * 15f + .75f);
            }
            else if (part.name == "Lower flight structural slab" || part.name == "Upper flight structural slab")
            {
                part.GetComponent<MeshRenderer>().sharedMaterial = palette[Riser];
            }
        }
        if (treads != 22 || !halfLanding)
            throw new InvalidOperationException($"The stair {stair.name} needs 22 tread boxes and its original half landing.");

        string wing = side < 0f ? "West" : "East";
        string run = stair.parent.name == "Intermediate landing to rooftop" ? " Upper" : "";
        ApplyMesh(stair, FlightFinish, $"Floor {index + 1:00}{run} {wing} Stair Surface", surface, palette, true);
    }

    static Bounds HideOriginalBox(Transform part, Material finish)
    {
        if (!part.TryGetComponent<MeshRenderer>(out var renderer) ||
            !part.TryGetComponent<BoxCollider>(out var collider) ||
            Quaternion.Angle(part.localRotation, Quaternion.identity) > .01f)
            throw new InvalidOperationException("The original stair box is missing or changed: " + part.name);
        renderer.sharedMaterial = finish;
        renderer.enabled = false;
        return new Bounds(part.localPosition + Vector3.Scale(part.localScale, collider.center),
            Vector3.Scale(part.localScale, collider.size));
    }

    static void BuildFloorLandings(Transform floor, int index, Material[] palette)
    {
        var surface = new SurfaceMesh();
        // One finish above each original approach. It covers only the stair core,
        // including the 6 mm existing wood overlay around the archive landing.
        const float finishY = .012f;
        const float shaftEdge = -1.65f;
        float inner = index == 5 ? 14.20f : 14.25f;
        float outer = index == 5 ? 17.60f : 17.55f;
        float south = index == 5 ? -3.20f : -3.15f;
        foreach (int side in new[] { -1, 1 })
        {
            float x0 = side < 0 ? -outer : inner;
            float x1 = side < 0 ? -inner : outer;
            float noseStart = side * 15f - .75f;
            float noseEnd = side * 15f + .75f;
            if (index == 0)
            {
                surface.Top(x0, x1, south, shaftEdge, finishY, Terrazzo);
                continue;
            }
            surface.TopWithNose(x0, x1, south, shaftEdge + .003f, finishY, true, noseStart, noseEnd);
            // The step's exposed fascia has a small offset from the original slab face.
            surface.Front(noseStart, noseEnd, -.145f, finishY, shaftEdge + .003f, true, noseStart, noseEnd);
        }
        ApplyMesh(floor, ArrivalFinish, $"Floor {index + 1:00} Landing Surface", surface, palette, false);
    }

    public static void Verify(JEIStructureView view)
    {
        string[] names = { "Warm Terrazzo", "Mid Grey Risers", "Dark Anti-slip Nosing" };
        var expected = Array.ConvertAll(names,
            name => AssetDatabase.LoadAssetAtPath<Material>($"{AssetFolder}/{name}.mat"));
        foreach (Material material in expected)
            if (!material || material.shader.name != "Universal Render Pipeline/Lit")
                throw new InvalidOperationException("Missing shared URP stair finish material.");

        void Check(Transform parent, string name, bool hasNosings)
        {
            var visual = parent.Find(name);
            var mesh = visual ? visual.GetComponent<MeshFilter>().sharedMesh : null;
            if (!mesh || mesh.subMeshCount != 3 || mesh.GetIndexCount(Terrazzo) == 0 ||
                (hasNosings && (mesh.GetIndexCount(Nosings) == 0 || mesh.GetIndexCount(Riser) == 0)) ||
                visual.GetComponentInChildren<Collider>(true))
                throw new InvalidOperationException("Missing visual-only stair surface on " + parent.name);

            Material[] materials = visual.GetComponent<MeshRenderer>().sharedMaterials;
            if (materials.Length != expected.Length)
                throw new InvalidOperationException("The finish must use the shared stair palette.");
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != expected[i])
                    throw new InvalidOperationException("Unexpected stair surface material on " + parent.name);
        }

        int flights = 0;
        for (int i = 0; i < view.floors.Length; i++)
        {
            var floor = view.floors[i];
            Check(floor, ArrivalFinish, i != 0);
            foreach (var stair in floor.GetComponentsInChildren<Transform>(true))
            {
                if (stair.name != "STAIR_A__WEST" && stair.name != "STAIR_B__EAST") continue;
                Check(stair, FlightFinish, true);
                flights += 2;
            }
        }
        if (flights != 24) throw new InvalidOperationException("The finish must cover all 24 stair flights.");
    }

    static void ApplyMesh(Transform parent, string childName, string meshName, SurfaceMesh source,
        Material[] palette, bool castShadows)
    {
        var child = parent.Find(childName);
        if (child && !child.TryGetComponent<JEIGeneratedObject>(out _))
            throw new InvalidOperationException("Cannot replace an unmarked stair finish object: " + childName);
        if (!child)
        {
            child = new GameObject(childName, typeof(MeshFilter), typeof(MeshRenderer), typeof(JEIGeneratedObject)).transform;
            child.SetParent(parent, false);
        }

        string path = $"{AssetFolder}/{meshName}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool created = !mesh;
        if (created) mesh = new Mesh { name = meshName };
        else mesh.Clear();
        source.Write(mesh);
        if (created) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        child.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = child.GetComponent<MeshRenderer>();
        renderer.sharedMaterials = palette;
        renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
    }

    internal static Material FinishMaterial(string name, string hex, float smoothness)
    {
        string path = $"{AssetFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("The stair finish requires URP Lit.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        if (!ColorUtility.TryParseHtmlString(hex, out var color)) throw new ArgumentException(hex);
        material.name = name;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D TerrazzoTexture()
    {
        const string name = "Fine Terrazzo Aggregate";
        string path = $"{AssetFolder}/{name}.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture) return texture;

        const int size = 512;
        var random = new System.Random(40547);
        var pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            byte tone = (byte)random.Next(248, 256);
            pixels[i] = new Color32(tone, tone, tone, 255);
        }
        // Dim angular aggregates in a pale cement matrix. Wrap at the tile
        // boundaries so the same physical texel density works across every slab.
        for (int chip = 0; chip < 4900; chip++)
        {
            int centerX = random.Next(size), centerY = random.Next(size);
            float radius = .45f + Mathf.Pow((float)random.NextDouble(), 2.4f) * 3.25f;
            float angle = (float)random.NextDouble() * Mathf.PI;
            float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
            int tone = random.Next(157, 248);
            int limit = Mathf.CeilToInt(radius);
            for (int y = -limit; y <= limit; y++)
            for (int x = -limit; x <= limit; x++)
            {
                float u = x * cosine + y * sine;
                float v = y * cosine - x * sine;
                if (Mathf.Abs(u) + 1.34f * Mathf.Abs(v) > radius) continue;
                int target = ((centerY + y + size) % size) * size + (centerX + x + size) % size;
                pixels[target] = new Color32((byte)(tone + 3), (byte)tone, (byte)(tone - 2), 255);
            }
        }
        texture = new Texture2D(size, size, TextureFormat.RGB24, true)
        {
            name = name,
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 8
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, false);
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }

    sealed class SurfaceMesh
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uv = new();
        readonly List<int>[] indices = { new(), new(), new() };

        public void Step(Bounds box, bool north, float start, float end)
        {
            Vector3 lo = box.min, hi = box.max;
            TopWithNose(lo.x, hi.x, lo.z, hi.z, hi.y, north, start, end);
            Front(lo.x, hi.x, lo.y, hi.y, north ? hi.z : lo.z, north, start, end);
            Quad(new Vector3(lo.x, lo.y, lo.z), new Vector3(lo.x, lo.y, hi.z),
                new Vector3(lo.x, hi.y, hi.z), new Vector3(lo.x, hi.y, lo.z), Vector3.left, Riser);
            Quad(new Vector3(hi.x, lo.y, lo.z), new Vector3(hi.x, lo.y, hi.z),
                new Vector3(hi.x, hi.y, hi.z), new Vector3(hi.x, hi.y, lo.z), Vector3.right, Riser);
            FaceZ(lo.x, hi.x, lo.y, hi.y, north ? lo.z : hi.z, !north, Riser);
            Flat(lo.x, hi.x, lo.z, hi.z, lo.y, Vector3.down, Riser);
        }

        public void TopWithNose(float x0, float x1, float z0, float z1, float y, bool north, float start, float end)
        {
            float edge = north ? z1 : z0;
            float split = edge + (north ? -StripDepth : StripDepth);
            Top(x0, x1, north ? z0 : split, north ? split : z1, y, Terrazzo);
            float a = Mathf.Min(edge, split), b = Mathf.Max(edge, split);
            Top(x0, start, a, b, y, Terrazzo);
            Top(start, end, a, b, y, Nosings);
            Top(end, x1, a, b, y, Terrazzo);
        }

        public void Front(float x0, float x1, float y0, float y1, float z, bool north, float start, float end)
        {
            float lip = y1 - StripLip;
            FaceZ(x0, x1, y0, lip, z, north, Riser);
            FaceZ(x0, start, lip, y1, z, north, Riser);
            FaceZ(start, end, lip, y1, z, north, Nosings);
            FaceZ(end, x1, lip, y1, z, north, Riser);
        }

        public void Top(float x0, float x1, float z0, float z1, float y, int material) =>
            Flat(x0, x1, z0, z1, y, Vector3.up, material);

        void Flat(float x0, float x1, float z0, float z1, float y, Vector3 normal, int material)
        {
            if (x1 - x0 <= .0001f) return;
            Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1),
                new Vector3(x1, y, z1), new Vector3(x1, y, z0), normal, material);
        }

        void FaceZ(float x0, float x1, float y0, float y1, float z, bool north, int material)
        {
            if (x1 - x0 <= .0001f) return;
            Quad(new Vector3(x0, y0, z), new Vector3(x1, y0, z),
                new Vector3(x1, y1, z), new Vector3(x0, y1, z), north ? Vector3.forward : Vector3.back, material);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int material)
        {
            int first = vertices.Count;
            AddVertex(a, normal);
            AddVertex(b, normal);
            AddVertex(c, normal);
            AddVertex(d, normal);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0)
                indices[material].AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            else
                indices[material].AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
        }

        void AddVertex(Vector3 point, Vector3 normal)
        {
            vertices.Add(point);
            normals.Add(normal);
            uv.Add(new Vector2(point.x, point.z) * TilesPerMetre);
        }

        public void Write(Mesh mesh)
        {
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
            mesh.RecalculateBounds();
        }
    }
}
