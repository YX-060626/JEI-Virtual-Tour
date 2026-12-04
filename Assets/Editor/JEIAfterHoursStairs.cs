using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class JEIAfterHoursStairs
{
    const string AssetFolder = "Assets/JEI_AfterHours/Stairs";
    const string FlightFinishName = "After Hours - Switchback Railings";
    const string GuardFinishName = "After Hours - Opening Railing";
    const float HandrailHeight = 1.08f;
    const float FlightEnd = 1.65f;
    const float HalfRise = 1.80f;
    const float FullRise = 3.60f;

    static readonly HashSet<string> FlatGuards = new(StringComparer.Ordinal)
    {
        "Inner stair opening guard", "Outer stair opening guard", "North stair opening guard",
        "Stair opening edge guard", "Unused south half guard", "Terminal landing guard",
        "Terminal stair well end guard", "Intermediate landing side guard", "Intermediate landing south guard"
    };

    public static void Apply(JEIStructureView view)
    {
        if (!view || view.floors == null || view.floors.Any(level => !level))
            throw new InvalidOperationException("Open the generated JEI building before styling its stairs.");

        EnsureFolder();
        var iron = FinishMaterial("Matte Charcoal Iron", "#292D30", .22f, .28f);
        var walnut = FinishMaterial("Oiled Walnut", "#AC7950", .34f);
        walnut.mainTexture = WalnutGrain();
        EditorUtility.SetDirty(walnut);
        Material[] railMaterials = { walnut, iron };
        int runs = 0, guards = 0;
        var switchbacks = new Dictionary<int, Mesh>();
        foreach (var level in view.floors)
        {
            Transform[] descendants = level.GetComponentsInChildren<Transform>(true);
            int colliderCount = level.GetComponentsInChildren<Collider>(true).Length;
            foreach (var node in descendants)
            {
                if (node.name == "STAIR_A__WEST" || node.name == "STAIR_B__EAST")
                {
                    int side = node.name == "STAIR_A__WEST" ? -1 : 1;
                    if (!switchbacks.TryGetValue(side, out Mesh mesh))
                    {
                        mesh = BuildSwitchbackMesh(side);
                        switchbacks.Add(side, mesh);
                    }
                    SetFlightRailings(node, mesh, railMaterials);
                    runs++;
                }
                else if (node.name == "Stair landing steel supports")
                {
                    foreach (var renderer in node.GetComponentsInChildren<MeshRenderer>(true))
                        renderer.sharedMaterial = iron;
                }
                else if (node.name == "Sports stair chain-link enclosure")
                {
                    // This taller wire cage is still required beside the sports court.
                    foreach (var renderer in node.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var materials = renderer.sharedMaterials;
                        if (materials.Length > 0) materials[0] = iron;
                        renderer.sharedMaterials = materials;
                    }
                }
            }

            var archiveGuards = new HashSet<Transform>();
            if (level.name.StartsWith("Floor_06__", StringComparison.Ordinal))
                guards += SetArchiveOpeningFinish(level, railMaterials, archiveGuards);

            foreach (var node in descendants)
            {
                if (FlatGuards.Contains(node.name) && !archiveGuards.Contains(node)
                    && node.TryGetComponent(out MeshRenderer renderer))
                {
                    // On the intermediate sports landing the outgoing run already
                    // continues this outer edge; retain the solid backing collider.
                    if (node.name == "Intermediate landing side guard"
                        && node.parent.parent.name == "Sports hall to intermediate landing"
                        && Mathf.Abs(node.localPosition.x) > 16f)
                        renderer.enabled = false;
                    else
                    {
                        SetFlatGuardFinish(node, renderer, railMaterials);
                        guards++;
                    }
                }
            }
            if (level.GetComponentsInChildren<Collider>(true).Length != colliderCount)
                throw new InvalidOperationException("The stair finish must leave the collision layout intact.");
        }

        if (runs == 0) throw new InvalidOperationException("No generated switchback staircases found.");
        JEIAfterHoursStairFinishes.Apply(view);
        JEIAfterHoursStairWalls.Apply(view);
        Debug.Log($"JEI_STAIR_FINISH_SUCCESS: {runs} switchbacks, {guards} landing guard assemblies. Existing collision geometry retained.");
    }

    static void SetFlightRailings(Transform stair, Mesh mesh, Material[] railMaterials)
    {
        foreach (Transform part in stair)
        {
            if (!part.TryGetComponent(out MeshRenderer renderer)) continue;
            string name = part.name;
            if (name == "Diagrammatic guardrail" || name == "Roof stair handrail"
                || name == "Lower flight guard post" || name == "Upper flight guard post")
                renderer.enabled = false;
        }
        AssignMesh(stair, FlightFinishName, mesh, railMaterials);
    }

    static Mesh BuildSwitchbackMesh(int side)
    {
        var geometry = new RailGeometry();
        float outsideLower = side * 17.52f;
        float outsideUpper = side * 14.32f;
        float insideLower = side * 16.09f;
        float insideUpper = side * 15.71f;
        // Both rails are single swept profiles. The outer one follows the back
        // of the full midlanding and the inner one wraps the central stair eye.
        geometry.Run(new[]
        {
            Guide(outsideLower, 0f, -2.98f),
            Guide(outsideLower, 0f, -FlightEnd),
            Guide(outsideLower, HalfRise, FlightEnd),
            Guide(outsideLower, HalfRise, 3.07f),
            Guide(outsideUpper, HalfRise, 3.07f),
            Guide(outsideUpper, HalfRise, FlightEnd),
            Guide(outsideUpper, FullRise, -FlightEnd),
            Guide(outsideUpper, FullRise, -1.92f)
        }, static (segment, z) => StairBase(segment, z, 1, 5));
        geometry.Run(new[]
        {
            Guide(insideLower, 0f, -FlightEnd),
            Guide(insideLower, HalfRise, FlightEnd),
            Guide(insideLower, HalfRise, 1.86f),
            Guide(insideUpper, HalfRise, 1.86f),
            Guide(insideUpper, HalfRise, FlightEnd),
            Guide(insideUpper, FullRise, -FlightEnd)
        }, static (segment, z) => StairBase(segment, z, 0, 4));
        return StoreMesh(geometry, side < 0 ? "West Switchback" : "East Switchback");
    }

    static Vector3 Guide(float x, float baseY, float z) => new(x, baseY + HandrailHeight, z);

    static float StairBase(int segment, float z, int lower, int upper)
    {
        if (segment == lower || segment == upper)
        {
            float along = segment == lower ? z + FlightEnd : FlightEnd - z;
            int tread = Mathf.Clamp(Mathf.FloorToInt(along / .30f) + 1, 1, 11);
            return .15f * tread + (segment == upper ? HalfRise : 0f);
        }
        if (segment < lower) return 0f;
        return segment > upper ? FullRise : HalfRise;
    }

    static int SetArchiveOpeningFinish(Transform level, Material[] railMaterials, HashSet<Transform> handled)
    {
        Transform arrival = level.Find("04_Stairs__arrival_only");
        if (!arrival) return 0;
        int count = 0;
        foreach (int side in new[] { -1, 1 })
        {
            string sideName = side < 0 ? "West" : "East";
            Transform guard = arrival.Find(sideName + " opening guards");
            if (!guard) continue;
            Transform inner = guard.Find("Inner stair opening guard");
            Transform north = guard.Find("North stair opening guard");
            Transform south = guard.Find("Unused south half guard");
            Transform outer = arrival.Cast<Transform>().FirstOrDefault(child =>
                child.name == "Outer stair opening guard" && Mathf.Sign(child.localPosition.x) == side);
            if (!inner || !north || !south || !outer) continue;

            var geometry = new RailGeometry();
            // Keep the south half at the upper flight open when visitors arrive.
            geometry.Run(new[]
            {
                Guide(side * 14.25f, 0f, -1.65f),
                Guide(side * 14.25f, 0f, 3.22f),
                Guide(side * 17.65f, 0f, 3.22f),
                Guide(side * 17.65f, 0f, -1.70f),
                Guide(side * 16.05f, 0f, -1.70f)
            }, static (_, _) => 0f);
            foreach (Transform part in new[] { inner, north, south, outer })
            {
                part.GetComponent<MeshRenderer>().enabled = false;
                handled.Add(part);
            }
            AssignMesh(guard, GuardFinishName, StoreMesh(geometry, sideName + " Archive Wrap"), railMaterials);
            count++;
        }
        return count;
    }

    static void SetFlatGuardFinish(Transform guard, MeshRenderer renderer, Material[] railMaterials)
    {
        if (!guard.TryGetComponent(out BoxCollider collider)) return;
        Vector3 size = Vector3.Scale(guard.localScale, collider.size);
        float span = Mathf.Max(size.x, size.z);
        if (span < .35f || size.y < .8f || size.y > 1.35f) return;
        bool alongX = size.x >= size.z;

        // Construct the visible railing in unscaled parent coordinates, where
        // the cap and spindles keep their thickness at every guard length.
        var geometry = new RailGeometry();
        Vector3 axis = alongX ? Vector3.right : Vector3.forward;
        geometry.Run(new[] { -axis * (span * .5f) + Vector3.up * HandrailHeight,
            axis * (span * .5f) + Vector3.up * HandrailHeight }, static (_, _) => 0f);
        string key = "Guard " + (alongX ? "X " : "Z ") + Mathf.RoundToInt(span * 1000f);
        Transform finish = AssignMesh(guard.parent, guard.name + " - " + GuardFinishName,
            StoreMesh(geometry, key), railMaterials);
        finish.SetLocalPositionAndRotation(
            guard.localPosition + Vector3.Scale(collider.center, guard.localScale) - Vector3.up * (size.y * .5f),
            guard.localRotation);
        renderer.enabled = false;
    }

    static Transform AssignMesh(Transform parent, string name, Mesh mesh, Material[] materials)
    {
        Transform item = parent.Find(name);
        if (!item)
        {
            item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            item.SetParent(parent, false);
        }
        item.GetComponent<MeshFilter>().sharedMesh = mesh;
        item.GetComponent<MeshRenderer>().sharedMaterials = materials;
        return item;
    }

    static Material FinishMaterial(string name, string color, float smoothness, float metallic = 0f)
    {
        string path = AssetFolder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("The stair finish requires URP Lit.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        if (!ColorUtility.TryParseHtmlString(color, out Color value))
            throw new ArgumentException("Invalid stair finish color: " + color);
        material.color = value;
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D WalnutGrain()
    {
        const string path = AssetFolder + "/Walnut Grain.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture) return texture;

        const int width = 128, height = 32;
        texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
        {
            name = "Walnut Grain",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear
        };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float grain = Mathf.PerlinNoise(x * .027f, .4f + y * .81f) - .5f;
            float ribbon = Mathf.Sin(y * 1.25f + Mathf.Sin(x * .058f) * .8f);
            byte intensity = (byte)Mathf.Clamp(220f + 27f * grain + 15f * ribbon, 0f, 255f);
            pixels[y * width + x] = new Color32(intensity, intensity, intensity, 255);
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }

    static Mesh StoreMesh(RailGeometry source, string name)
    {
        string path = AssetFolder + "/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh)
        {
            mesh = new Mesh { name = name };
            source.Write(mesh);
            AssetDatabase.CreateAsset(mesh, path);
        }
        else
        {
            source.Write(mesh);
            EditorUtility.SetDirty(mesh);
        }
        return mesh;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/JEI_AfterHours"))
            AssetDatabase.CreateFolder("Assets", "JEI_AfterHours");
        if (!AssetDatabase.IsValidFolder(AssetFolder))
            AssetDatabase.CreateFolder("Assets/JEI_AfterHours", "Stairs");
    }

    sealed class RailGeometry
    {
        const int RingSides = 10;
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly List<int> walnut = new();
        readonly List<int> iron = new();

        public void Run(Vector3[] path, Func<int, float, float> footHeight)
        {
            Sweep(CurvedPath(path));
            for (int span = 0; span < path.Length - 1; span++)
            {
                Vector3 start = path[span];
                Vector3 end = path[span + 1];
                float length = Vector3.ProjectOnPlane(end - start, Vector3.up).magnitude;
                int studs = Mathf.Max(1, Mathf.CeilToInt(length / .14f));
                for (int i = 0; i < studs; i++)
                {
                    Vector3 top = Vector3.Lerp(start, end, (i + .5f) / studs);
                    top.y -= .022f;
                    float baseY = footHeight(span, top.z);
                    Vector3 bottom = new(top.x, baseY, top.z);
                    bool mainPost = i % 7 == 0;
                    float width = mainPost ? .037f : .019f;
                    Box((top + bottom) * .5f, new Vector3(width, top.y - baseY, width));
                    if (mainPost)
                        Box(bottom + Vector3.up * .013f, new Vector3(.064f, .026f, .061f));
                }
            }
        }

        static List<Vector3> CurvedPath(Vector3[] path)
        {
            var result = new List<Vector3> { path[0] };
            for (int i = 1; i < path.Length - 1; i++)
            {
                Vector3 point = path[i];
                Vector3 incoming = path[i - 1] - point;
                Vector3 outgoing = path[i + 1] - point;
                float radius = Mathf.Min(.102f, incoming.magnitude * .35f, outgoing.magnitude * .35f);
                Vector3 before = point + incoming.normalized * radius;
                Vector3 after = point + outgoing.normalized * radius;
                for (int part = 0; part <= 4; part++)
                {
                    float t = part / 4f;
                    result.Add(Vector3.Lerp(Vector3.Lerp(before, point, t), Vector3.Lerp(point, after, t), t));
                }
            }
            result.Add(path[path.Length - 1]);
            return result;
        }

        void Sweep(List<Vector3> path)
        {
            int start = vertices.Count;
            float metres = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) metres += Vector3.Distance(path[i], path[i - 1]);
                var tangent = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)];
                var sideways = Vector3.Cross(Vector3.up, tangent).normalized;
                var up = Vector3.Cross(tangent.normalized, sideways);
                for (int j = 0; j <= RingSides; j++)
                {
                    float angle = 2f * Mathf.PI * j / RingSides;
                    vertices.Add(path[i] + sideways * (Mathf.Cos(angle) * .034f) + up * (Mathf.Sin(angle) * .029f));
                    uv.Add(new Vector2(metres * .75f, (float)j / RingSides));
                    if (i == 0 || j == RingSides) continue;
                    int a = start + (i - 1) * (RingSides + 1) + j;
                    int b = a + RingSides + 1;
                    Connect(walnut, a, a + 1, b + 1, b);
                }
            }
            // Closed, radiused ends avoid exposed tube interiors.
            int first = vertices.Count;
            vertices.Add(path[0]);
            uv.Add(new Vector2(0f, .5f));
            int last = vertices.Count;
            vertices.Add(path[path.Count - 1]);
            uv.Add(new Vector2(metres * .75f, .5f));
            int end = start + (path.Count - 1) * (RingSides + 1);
            for (int j = 0; j < RingSides; j++)
            {
                Triangle(walnut, first, start + j + 1, start + j);
                Triangle(walnut, last, end + j, end + j + 1);
            }
        }

        void Box(Vector3 center, Vector3 size)
        {
            Vector3 radius = size * .5f;
            Vector3 a = center + new Vector3(-radius.x, -radius.y, -radius.z);
            Vector3 b = center + new Vector3(radius.x, -radius.y, -radius.z);
            Vector3 c = center + new Vector3(radius.x, -radius.y, radius.z);
            Vector3 d = center + new Vector3(-radius.x, -radius.y, radius.z);
            Vector3 height = Vector3.up * size.y;
            Face(a, b, b + height, a + height);
            Face(b, c, c + height, b + height);
            Face(c, d, d + height, c + height);
            Face(d, a, a + height, d + height);
            Face(a + height, b + height, c + height, d + height);
            Face(d, c, b, a);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int index = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
            Connect(iron, index, index + 3, index + 2, index + 1);
        }

        static void Connect(List<int> triangles, int a, int b, int c, int d)
        {
            Triangle(triangles, a, b, c);
            Triangle(triangles, a, c, d);
        }

        static void Triangle(List<int> triangles, int a, int b, int c)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }

        public void Write(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(walnut, 0);
            mesh.SetTriangles(iron, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
