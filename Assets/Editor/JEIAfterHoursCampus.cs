using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Original campus landscape around the photo-referenced building. The fence
// is an intentionally fictional exploration boundary, not a surveyed feature.
public static class JEIAfterHoursCampus
{
    public const string GroupName = "After Hours campus grounds";
    public const float HalfWidth = 26f;
    public const float South = -24.5f;
    public const float North = 21f;
    public const float Ground = -.30f;
    public const float FenceHeight = 2.7f;

    const string Folder = "Assets/JEI_AfterHours/Campus";
    const string BoundaryName = "Connected perimeter";
    const string GateName = "Locked main campus gate";
    const float GateHalf = 2.18f;
    const float FenceDepth = .28f;

    public static void Apply(JEIStructureView view)
    {
        var floor = FindGroundFloor(view);
        var old = floor.Find(GroupName);
        if (old && !old.GetComponent<JEIGeneratedObject>())
            throw new InvalidOperationException("Preserve the unmarked campus group before regenerating.");

        var site = floor.Find("External ground");
        if (!site || !site.GetComponent<BoxCollider>() || !site.GetComponent<MeshRenderer>())
            throw new InvalidOperationException("The existing campus ground slab could not be identified.");

        var palette = new Palette();
        if (old) Object.DestroyImmediate(old.gameObject);
        var root = Group(floor, GroupName);
        root.gameObject.AddComponent<JEIGeneratedObject>();
        site.localPosition = new Vector3(0f, Ground - .10f, 0f);
        site.localScale = new Vector3(100f, .20f, 100f);
        site.GetComponent<MeshRenderer>().sharedMaterial = palette.OuterGround;

        using var batch = new Batches(palette);
        BuildPerimeter(root, batch, palette);
        BuildGrounds(root, batch, palette);
        batch.Save(root, "Campus");
        VerifyGeometry(view);
    }

    static Transform FindGroundFloor(JEIStructureView view)
    {
        if (!view || view.floors == null || view.floors.Length < 1 || !view.floors[0])
            throw new InvalidOperationException("The existing ground floor is required.");
        return view.floors[0];
    }

    static void BuildPerimeter(Transform root, Batches batch, Palette p)
    {
        var fence = Group(root, BoundaryName);
        var piers = new HashSet<Vector2>();
        var sw = new Vector2(-HalfWidth, South);
        var se = new Vector2(HalfWidth, South);
        var nw = new Vector2(-HalfWidth, North);
        var ne = new Vector2(HalfWidth, North);
        const float gatePier = GateHalf + .32f;

        BuildRun(fence, batch, p, sw, new Vector2(-gatePier, South), piers);
        BuildRun(fence, batch, p, new Vector2(gatePier, South), se, piers);
        BuildRun(fence, batch, p, sw, nw, piers);
        BuildRun(fence, batch, p, se, ne, piers);
        BuildRun(fence, batch, p, nw, ne, piers);

        foreach (var pier in piers)
        {
            var middle = At(pier, Ground + 1.26f);
            batch.Box(p.Brick, middle, new Vector3(.62f, 2.52f, .62f));
            batch.Box(p.Stone, At(pier, Ground + 2.56f), new Vector3(.73f, .15f, .73f));
            batch.Box(p.StoneDark, At(pier, Ground + .13f), new Vector3(.71f, .26f, .71f));

            bool gatePost = Mathf.Abs(pier.y - South) < .01f && Mathf.Abs(Mathf.Abs(pier.x) - gatePier) < .01f;
            if (gatePost) Lantern(batch, p, At(pier, Ground + 2.71f));
        }

        BuildGate(fence, batch, p);
    }

    static void BuildRun(Transform fence, Batches batch, Palette p, Vector2 a, Vector2 b, HashSet<Vector2> piers)
    {
        float length = Vector2.Distance(a, b);
        Vector3 along = At((b - a).normalized, 0f);
        Vector3 middle = At((a + b) * .5f, 0f);
        Quaternion rotation = Quaternion.LookRotation(along);
        // Overlap at corners and through the pier centerline. A capsule cannot
        // thread between the colliders, including where two runs meet.
        AddSolid(fence, "Continuous fence barrier", middle + Vector3.up * (Ground + FenceHeight / 2f),
            new Vector3(FenceDepth, FenceHeight, length + .64f), rotation);
        batch.Box(p.Brick, middle + Vector3.up * (Ground + .35f), new Vector3(.36f, .70f, length), rotation);
        batch.Box(p.Stone, middle + Vector3.up * (Ground + .72f), new Vector3(.43f, .10f, length), rotation);

        int bays = Mathf.CeilToInt(length / 4.35f);
        for (int i = 0; i <= bays; i++)
        {
            Vector2 position = i == 0 ? a : i == bays ? b : Vector2.Lerp(a, b, i / (float)bays);
            piers.Add(position);
        }

        foreach (float y in new[] { .92f, 2.16f, 2.42f })
            batch.Box(p.Iron, middle + Vector3.up * (Ground + y), new Vector3(.074f, .060f, length), rotation);

        int count = Mathf.RoundToInt(length / .22f);
        for (int i = 0; i < count; i++)
        {
            float distance = (i + .5f) / count * length - length / 2f;
            Vector3 point = middle + distance * along;
            batch.Box(p.Iron, point + Vector3.up * (Ground + 1.62f), new Vector3(.042f, 1.73f, .042f));
            batch.Box(p.Iron, point + Vector3.up * (Ground + 2.48f), new Vector3(.069f, .16f, .069f),
                Quaternion.Euler(0f, 45f, 0f));
        }
    }

    static void BuildGate(Transform fence, Batches courtyard, Palette p)
    {
        var gate = Group(fence, GateName);
        gate.localPosition = new Vector3(0f, Ground, South);
        var leaves = new Transform[2];
        for (int i = 0; i < leaves.Length; i++)
        {
            int side = i == 0 ? -1 : 1;
            var leaf = Group(gate, i == 0 ? "West iron leaf" : "East iron leaf");
            leaves[i] = leaf;
            leaf.localPosition = new Vector3(side * GateHalf, 0f, 0f);
            float center = -side * GateHalf / 2f;
            var collision = leaf.gameObject.AddComponent<BoxCollider>();
            collision.center = new Vector3(center, FenceHeight / 2f, 0f);
            collision.size = new Vector3(GateHalf, FenceHeight, FenceDepth);
            using var batch = new Batches(p);
            foreach (float y in new[] { .17f, .68f, 2.15f, 2.47f })
                batch.Box(p.Iron, new Vector3(center, y, 0f), new Vector3(GateHalf, .086f, .085f));
            foreach (float x in new[] { -.058f * side, -(GateHalf - .041f) * side })
                batch.Box(p.Iron, new Vector3(x, 1.32f, 0f), new Vector3(.075f, 2.46f, .083f));

            const int bars = 9;
            for (int index = 0; index < bars; index++)
            {
                float x = -side * GateHalf * (index + .5f) / bars;
                batch.Box(p.Iron, new Vector3(x, 1.33f, 0f), new Vector3(.041f, 2.42f, .044f));
                batch.Box(p.Iron, new Vector3(x, 2.57f, 0f), new Vector3(.072f, .16f, .072f),
                    Quaternion.Euler(0f, 45f, 0f));
            }
            batch.Beam(p.Iron, new Vector3(-side * .12f, .69f, -.056f),
                new Vector3(-side * (GateHalf - .14f), 1.48f, -.056f), .041f);
            batch.Save(leaf, i == 0 ? "Gate_West" : "Gate_East");
        }

        var padlock = Group(gate, "Brass padlock and meeting plate");
        using (var hardware = new Batches(p))
        {
            hardware.Box(p.Iron, new Vector3(0f, 1.18f, .055f), new Vector3(.46f, .28f, .07f));
            hardware.Box(p.Brass, new Vector3(0f, 1.17f, .13f), new Vector3(.17f, .16f, .09f));
            hardware.Box(p.Brass, new Vector3(0f, 1.28f, .126f), new Vector3(.105f, .10f, .053f));
            hardware.Save(padlock, "Gate_Hardware");
        }
        gate.gameObject.AddComponent<JEICampusGate>().Configure(leaves[0], leaves[1], padlock.gameObject);

        // An exterior wayfinding plate stays with the boundary, separate from the building's inscription.
        courtyard.Box(p.Iron, new Vector3(-2.50f, Ground + 1.88f, South - .325f), new Vector3(.49f, .48f, .035f));
        var label = Group(fence, "Campus entrance plaque");
        label.localPosition = new Vector3(-2.50f, Ground + 1.9f, South - .351f);
        var text = label.gameObject.AddComponent<TextMesh>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = "JEI\nCAMPUS";
        text.fontSize = 56;
        text.characterSize = .016f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = p.Brass.color;
        var material = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/JEI_UserInteriors/JEI_Furnishings/Materials/Depth_Tested_Font.mat");
        if (material) label.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    static void BuildGrounds(Transform root, Batches batch, Palette p)
    {
        // The enlarged solid base is uninterrupted. Lightweight top surfaces
        // delineate lawn, footpaths and outer ring without separate collisions.
        batch.Box(p.Lawn, new Vector3(0f, Ground + .002f, (South + North) / 2f),
            new Vector3(HalfWidth * 2f, .004f, North - South));
        PavedRun(batch, p, 0f, South - 4f, 4.36f, 8f);
        PavedRun(batch, p, 0f, -21.14f, 4.36f, 6.72f);
        PavedRun(batch, p, 0f, -17.93f, 37f, 2.15f);
        PavedRun(batch, p, 0f, 15.66f, 42.9f, 2.15f);
        foreach (int side in new[] { -1, 1 })
        {
            PavedRun(batch, p, side * 20.55f, -1.39f, 2.14f, 33.125f);
            foreach (float z in new[] { -4.60f, 4.60f })
            {
                PavedRun(batch, p, side * 19.15f, z, 2.35f, 1.75f);
                SideExitRamp(root, batch, p, side, z);
            }

            foreach (float z in new[] { -21.35f, -13.55f, -8.75f, .2f, 8.75f, 14.4f, 18.3f })
                Tree(root, batch, p, side * (z < -16 ? 14.8f : 23.65f), z);
            foreach (float x in new[] { 5.8f, 12.2f, 17.5f })
                Tree(root, batch, p, side * x, 18.55f);

            foreach (float z in new[] { -12.4f, 1.75f, 11.4f })
                Lamp(batch, p, side * 22.12f, z);
            Lamp(batch, p, side * 3.22f, -21.30f);
            Lamp(batch, p, side * 7.4f, -16.25f);

            Bench(root, batch, p, side * 10.7f, -19.55f, Quaternion.Euler(0f, 180f, 0f));
            Bench(root, batch, p, side * 22.18f, 8.70f, Quaternion.Euler(0f, side * 90f, 0f));
            Bin(root, batch, p, side * 12.4f, -19.6f);
            Bin(root, batch, p, side * 22.12f, 10.0f);
        }
    }

    static void PavedRun(Batches batch, Palette p, float x, float z, float width, float depth)
    {
        batch.Box(p.Stone, new Vector3(x, Ground + .009f, z), new Vector3(width, .009f, depth));
    }

    static void SideExitRamp(Transform root, Batches batch, Palette p, int side, float z)
    {
        // Climb the .30 m from the campus apron to the retained structural slab.
        // The upper edge sits at floor level below the outward-swinging door leaf.
        Vector3 low = new Vector3(side * 19.35f, Ground, z);
        Vector3 high = new Vector3(side * 17.97f, 0f, z);
        Vector3 direction = high - low;
        Quaternion rotation = Quaternion.LookRotation(direction);
        Vector3 size = new Vector3(1.56f, .10f, direction.magnitude);
        Vector3 position = (low + high) / 2f - rotation * Vector3.up * size.y / 2f;
        AddSolid(root, "Accessible side exit ramp", position, size, rotation);
        batch.Box(p.Stone, position, size, rotation);
    }

    static void Tree(Transform root, Batches batch, Palette p, float x, float z)
    {
        var center = new Vector3(x, Ground, z);
        float jitter = .90f + Mathf.Abs(Mathf.Sin(x * 1.7f + z)) * .30f;
        batch.Round(p.Bark, center + Vector3.up * 1.36f, new Vector3(.31f, 2.72f, .31f), PrimitiveType.Cylinder);
        AddSolid(root, "Tree trunk collision", center + Vector3.up * 1.13f,
            new Vector3(.32f, 2.26f, .32f), Quaternion.identity);
        var canopy = center + Vector3.up * 3.40f * jitter;
        batch.Round(p.Leaf, canopy, new Vector3(2.7f, 2.6f, 2.4f) * jitter, PrimitiveType.Sphere);
        batch.Round(p.LeafLight, canopy + new Vector3(-.72f, .32f, -.28f),
            new Vector3(1.92f, 1.92f, 1.82f) * jitter, PrimitiveType.Sphere);
        batch.Round(p.Leaf, canopy + new Vector3(.64f, -.32f, .46f),
            new Vector3(1.77f, 1.73f, 1.88f) * jitter, PrimitiveType.Sphere);
        batch.Box(p.Soil, center + Vector3.up * .009f, new Vector3(1.27f, .015f, 1.27f));
    }

    static void Lamp(Batches batch, Palette p, float x, float z)
    {
        var basePoint = new Vector3(x, Ground, z);
        batch.Round(p.Iron, basePoint + Vector3.up * .17f, new Vector3(.27f, .34f, .27f), PrimitiveType.Cylinder);
        batch.Round(p.Iron, basePoint + Vector3.up * 1.65f, new Vector3(.079f, 3.3f, .079f), PrimitiveType.Cylinder);
        Lantern(batch, p, basePoint + Vector3.up * 3.26f);
    }

    static void Lantern(Batches batch, Palette p, Vector3 point)
    {
        batch.Box(p.Iron, point, new Vector3(.29f, .062f, .29f));
        batch.Box(p.Lens, point + Vector3.up * .16f, new Vector3(.20f, .29f, .20f));
        batch.Box(p.Iron, point + Vector3.up * .32f, new Vector3(.32f, .063f, .32f));
        foreach (int x in new[] { -1, 1 })
        foreach (int z in new[] { -1, 1 })
            batch.Box(p.Iron, point + new Vector3(.113f * x, .16f, .113f * z), new Vector3(.020f, .32f, .020f));
    }

    static void Bench(Transform root, Batches batch, Palette p, float x, float z, Quaternion rotation)
    {
        Vector3 point = new Vector3(x, Ground, z);
        Vector3 Place(float u, float y, float v) => point + rotation * new Vector3(u, y, v);
        AddSolid(root, "Bench collision", Place(0f, .38f, 0f), new Vector3(1.84f, .76f, .53f), rotation);
        for (int i = 0; i < 4; i++)
            batch.Box(p.Wood, Place(0f, .49f, -.18f + i * .115f), new Vector3(1.88f, .063f, .102f), rotation);
        for (int i = 0; i < 3; i++)
            batch.Box(p.Wood, Place(0f, .65f + i * .105f, .245f), new Vector3(1.88f, .083f, .06f), rotation);
        foreach (float u in new[] { -.74f, .74f })
        {
            batch.Box(p.Iron, Place(u, .23f, -.08f), new Vector3(.072f, .46f, .37f), rotation);
            batch.Box(p.Iron, Place(u, .55f, .28f), new Vector3(.062f, .87f, .055f), rotation);
        }
    }

    static void Bin(Transform root, Batches batch, Palette p, float x, float z)
    {
        var position = new Vector3(x, Ground + .37f, z);
        AddSolid(root, "Bin collision", position, new Vector3(.38f, .74f, .36f), Quaternion.identity);
        batch.Round(p.Iron, position, new Vector3(.40f, .74f, .38f), PrimitiveType.Cylinder);
        batch.Round(p.StoneDark, position + Vector3.up * .36f, new Vector3(.43f, .075f, .42f), PrimitiveType.Cylinder);
        batch.Box(p.Brass, position + new Vector3(0f, .21f, -.20f), new Vector3(.15f, .054f, .02f));
    }

    static Transform Group(Transform parent, string name)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    static Vector3 At(Vector2 point, float y) => new(point.x, y, point.y);

    static void AddSolid(Transform root, string name, Vector3 position, Vector3 size, Quaternion rotation)
    {
        var child = Group(root, name);
        child.SetLocalPositionAndRotation(position, rotation);
        child.gameObject.AddComponent<BoxCollider>().size = size;
    }

    public static void VerifyGeometry(JEIStructureView view)
    {
        var floor = FindGroundFloor(view);
        var root = floor.Find(GroupName);
        var fence = root ? root.Find(BoundaryName) : null;
        var gate = fence ? fence.Find(GateName)?.GetComponent<JEICampusGate>() : null;
        if (!gate || !gate.IsLocked || gate.IsOpen || gate.TryOpen())
            throw new InvalidOperationException("Expected a closed and locked south gate.");

        Physics.SyncTransforms();
        var colliders = fence.GetComponentsInChildren<BoxCollider>();
        foreach (float height in new[] { .07f, 1.35f, 2.57f })
        {
            float y = Ground + height;
            for (float x = -HalfWidth + .08f; x < HalfWidth; x += .50f)
            {
                RequireBarrier(floor, colliders, new Vector3(x, y, South + .60f), Vector3.back);
                RequireBarrier(floor, colliders, new Vector3(x, y, North - .60f), Vector3.forward);
            }
            for (float z = South + .08f; z < North; z += .50f)
            {
                RequireBarrier(floor, colliders, new Vector3(-HalfWidth + .60f, y, z), Vector3.left);
                RequireBarrier(floor, colliders, new Vector3(HalfWidth - .60f, y, z), Vector3.right);
            }

            // Exactly at the meeting line of the two moving gate leaves.
            RequireBarrier(floor, colliders, new Vector3(0f, y, South + .60f), Vector3.back);
            foreach (int side in new[] { -1, 1 })
            foreach (int end in new[] { -1, 1 })
            {
                float z = end < 0 ? South : North;
                RequireBarrier(floor, colliders,
                    new Vector3(side * (HalfWidth - .62f), y, z - end * .62f),
                    new Vector3(side, 0f, end).normalized);
            }
        }

        var baseSlab = floor.Find("External ground").GetComponent<BoxCollider>();
        foreach (var point in new[]
                 {
                     new Vector3(0f, 1.2f, South - 5f), new Vector3(0f, 1.2f, North + 4f),
                     new Vector3(-HalfWidth - 4f, 1.2f, 0f), new Vector3(HalfWidth + 4f, 1.2f, 0f)
                 })
        {
            if (!baseSlab.Raycast(new Ray(floor.TransformPoint(point), -floor.up), out _, 2f))
                throw new InvalidOperationException($"Ground ends at the campus boundary near {point}.");
        }

        // The four side ramps must present a continuous decline and keep the exit corridors clear.
        foreach (int side in new[] { -1, 1 })
        foreach (float z in new[] { -4.60f, 4.60f })
        {
            for (float x = 18.05f; x < 22f; x += .30f)
            {
                Vector3 origin = floor.TransformPoint(new Vector3(side * x, .85f, z));
                if (!Physics.Raycast(origin, -floor.up, out var hit, 1.30f, ~0, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < .9f)
                    throw new InvalidOperationException($"Side exit has uneven or missing ground near {origin}.");

                Vector3 lower = hit.point + floor.up * .33f;
                Vector3 upper = hit.point + floor.up * 1.46f;
                foreach (var obstacle in Physics.OverlapCapsule(lower, upper, .30f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (obstacle.transform.IsChildOf(root))
                        throw new InvalidOperationException($"Campus object blocks the clear side exit: {obstacle.name}.");
                }
            }
        }
    }

    static void RequireBarrier(Transform floor, BoxCollider[] boxes, Vector3 start, Vector3 direction)
    {
        var ray = new Ray(floor.TransformPoint(start), floor.TransformDirection(direction));
        foreach (var box in boxes)
            if (box.enabled && !box.isTrigger && box.Raycast(ray, out _, 1.55f)) return;

        throw new InvalidOperationException($"Gap in campus barrier near {start} in direction {direction}.");
    }

    sealed class Palette
    {
        public readonly Material Brick, Stone, StoneDark, Iron, Brass, OuterGround, Lawn, Bark, Leaf, LeafLight, Soil, Wood, Lens;

        public Palette()
        {
            if (!AssetDatabase.IsValidFolder("Assets/JEI_AfterHours")) AssetDatabase.CreateFolder("Assets", "JEI_AfterHours");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/JEI_AfterHours", "Campus");
            Brick = AssetDatabase.LoadAssetAtPath<Material>("Assets/JEI_AfterHours/Exterior/Terracotta masonry.mat");
            if (!Brick) Brick = Finish("Terracotta", "#995446", .16f);
            Stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/JEI_AfterHours/Exterior/Pale ash stone.mat");
            if (!Stone) Stone = Finish("Fine aggregate paving", "#AAA6A1", .14f);
            StoneDark = Finish("Dark dressed stone", "#737A79", .24f);
            Iron = Finish("Blackened iron", "#252D30", .46f);
            Brass = Finish("Aged brass", "#BA9964", .39f);
            OuterGround = Finish("Outer campus ground", "#626964", .11f);
            Lawn = Finish("Lawn", "#5C7052", .09f);
            Bark = Finish("Tree bark", "#685346", .14f);
            Leaf = Finish("Foliage dark", "#3F5A44", .15f);
            LeafLight = Finish("Foliage mid", "#59734E", .17f);
            Soil = Finish("Garden soil", "#524539", .09f);
            Wood = Finish("Outdoor timber", "#856347", .22f);
            Lens = Finish("Amber lantern glow", "#E5B771", .58f);
            Lens.EnableKeyword("_EMISSION");
            Lens.SetColor("_EmissionColor", new Color(.58f, .30f, .095f));
            EditorUtility.SetDirty(Lens);
        }

        static Material Finish(string name, string hex, float smoothness)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;

            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            if (ColorUtility.TryParseHtmlString(hex, out var color)) material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }

    sealed class Batches : IDisposable
    {
        static readonly Dictionary<PrimitiveType, Mesh> Primitives = new();
        readonly Dictionary<Material, List<CombineInstance>> parts = new();
        readonly Palette palette;

        public Batches(Palette palette)
        {
            this.palette = palette;
        }

        public void Box(Material material, Vector3 center, Vector3 size, Quaternion? rotation = null) =>
            Add(PrimitiveType.Cube, material, center, size, rotation ?? Quaternion.identity);

        public void Beam(Material material, Vector3 a, Vector3 b, float thickness) =>
            Box(material, (a + b) / 2f, new Vector3(thickness, thickness, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a));

        public void Round(Material material, Vector3 center, Vector3 size, PrimitiveType primitive) =>
            Add(primitive, material, center, primitive == PrimitiveType.Cylinder ? new Vector3(size.x, size.y / 2f, size.z) : size,
                Quaternion.identity);

        void Add(PrimitiveType type, Material material, Vector3 center, Vector3 size, Quaternion rotation)
        {
            if (!Primitives.TryGetValue(type, out var primitiveMesh) || !primitiveMesh)
            {
                var temp = GameObject.CreatePrimitive(type);
                primitiveMesh = temp.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(temp);
                Primitives[type] = primitiveMesh;
            }
            if (!parts.TryGetValue(material, out var list)) parts.Add(material, list = new List<CombineInstance>());

            list.Add(new CombineInstance { mesh = primitiveMesh, transform = Matrix4x4.TRS(center, rotation, size) });
        }

        public void Save(Transform parent, string assetPrefix)
        {
            foreach (var (material, contributors) in parts)
            {
                string path = $"{Folder}/{assetPrefix}_{material.name}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create = !mesh;
                if (create) mesh = new Mesh { name = assetPrefix + " " + material.name };
                else mesh.Clear();

                mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(contributors.ToArray());
                if (material == palette.Brick || material == palette.Stone) ApplyWorldUV(mesh);
                mesh.RecalculateBounds();
                if (create) AssetDatabase.CreateAsset(mesh, path);
                else EditorUtility.SetDirty(mesh);

                var surface = Group(parent, material.name);
                surface.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = surface.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static void ApplyWorldUV(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i];
                var n = normals[i];
                uv[i] = (Mathf.Abs(n.y) > .7f ? new Vector2(v.x, v.z) :
                         Mathf.Abs(n.x) > .7f ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y)) / 2.4f;
            }
            mesh.uv = uv;
        }

        public void Dispose() => parts.Clear();
    }
}
