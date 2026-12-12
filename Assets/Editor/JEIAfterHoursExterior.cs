using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Photo-referenced cladding. Each elevation is parented to its storey so the
// floor selector can hide it with the preserved interior and collision model.
public static class JEIAfterHoursExterior
{
    public const string GroupName = "After Hours exterior";
    const string AssetsFolder = "Assets/JEI_AfterHours/Exterior";
    const float HalfWidth = 18f;
    const float HalfDepth = 13f;
    const float PortalHalf = 5.42f;
    const float WingInner = 7.20f;
    const float FrontSurface = -13.16f;
    const float StoreyHeight = 3.6f;

    public static void Apply(JEIStructureView view)
    {
        if (!view || view.floors == null || view.floors.Length != 6)
            throw new InvalidOperationException("The existing six-storey tour is required for the exterior.");

        var palette = new Palette();
        for (int i = 0; i < 5; i++)
        {
            var floor = view.floors[i];
            if (!floor) throw new InvalidOperationException("Missing floor " + (i + 1));

            var old = floor.Find(GroupName);
            if (old)
            {
                if (!old.GetComponent<JEIGeneratedObject>())
                    throw new InvalidOperationException("Cannot replace an unmarked exterior group on " + floor.name);
                Object.DestroyImmediate(old.gameObject);
            }

            var root = new GameObject(GroupName).transform;
            root.SetParent(floor, false);
            root.gameObject.AddComponent<JEIGeneratedObject>();
            float elevation = floor.localPosition.y;
            var batch = new CladdingBatch(elevation);
            float cap = i == 4 ? view.floors[5].localPosition.y - elevation : StoreyHeight;
            BuildSouthElevation(batch, palette, elevation, cap, i);
            if (i < 3)
                FinishTeachingSides(floor, batch, palette, i + 1);
            else
                FinishUpperSides(floor, batch, palette, i == 4, cap);

            if (i == 0) BuildApproach(root, batch, palette);
            batch.Save(root, "Floor_" + (i + 1).ToString("00"));
        }
    }

    static void BuildSouthElevation(CladdingBatch batch, Palette p, float elevation, float cap, int index)
    {
        float upper = elevation + cap;
        foreach (int side in new[] { -1, 1 })
        {
            // Repeated masonry openings are modeled as a continuous screen with
            // real gaps. The old glazing and shell behind the screen stay in use.
            BuildBrickScreen(batch, p, side, elevation, upper);

            float mullionCentre = side * (PortalHalf + (WingInner - PortalHalf) * .5f);
            float glassWidth = WingInner - PortalHalf - .19f;
            GlazedRibbon(batch, p, mullionCentre, glassWidth, cap, FrontSurface + .06f, index + side);

            float pierMin = side < 0 ? -PortalHalf : 1.78f;
            float pierMax = side < 0 ? -1.78f : PortalHalf;
            Plate(batch, p.Stone, pierMin, pierMax, 0, cap, FrontSurface - .16f, .28f);
        }

        if (index == 0)
        {
            // The neck of this overlay follows the existing 2.4 m opening.
            // Nothing is placed across the moving leaves or the accessible ramp.
            Plate(batch, p.Stone, -1.78f, -1.22f, 0, 2.43f, FrontSurface - .16f, .28f);
            Plate(batch, p.Stone, 1.22f, 1.78f, 0, 2.43f, FrontSurface - .16f, .28f);
            Plate(batch, p.Stone, -1.78f, 1.78f, 2.93f, cap, FrontSurface - .16f, .28f);
        }
        else
        {
            GlazedRibbon(batch, p, 0f, 3.54f, cap, FrontSurface - .085f, index);
            batch.Add(p.Metal, new Vector3(0, cap / 2f, FrontSurface - .18f), new Vector3(.07f, cap, .075f));
        }
    }

    static void BuildBrickScreen(CladdingBatch batch, Palette p, int side, float bottom, float top)
    {
        float start = side < 0 ? -HalfWidth : WingInner;
        float end = side < 0 ? -WingInner : HalfWidth;
        const float recessWidth = .63f;
        const float rowSpacing = .83f;
        const float openingHeight = .34f;
        const int columns = 10;
        float clearStart = start + 1.05f;
        float clearEnd = end - 1.05f;
        float bay = (clearEnd - clearStart) / columns;

        // The two rectangular bands follow the red-brick fields in the front photo.
        // Process their courses in building coordinates to keep them aligned across slabs.
        float cursor = bottom;
        foreach (float firstCourse in new[] { 1.75f, 11.0f })
        {
            for (int row = 0; row < 9; row++)
            {
                float recessBottom = firstCourse + rowSpacing * row;
                float recessTop = recessBottom + openingHeight;
                if (recessBottom >= top || recessTop <= bottom) continue;

                float a = Mathf.Max(recessBottom, bottom);
                float b = Mathf.Min(recessTop, top);
                Plate(batch, p.Brick, start, end, cursor - bottom, a - bottom, FrontSurface, .23f);
                float x = start;
                for (int col = 0; col < columns; col++)
                {
                    int bayIndex = side < 0 ? col : columns - col - 1;
                    float stagger = (row % 2 == 0 ? -.075f : .075f) * -side;
                    float centre = clearStart + (col + .5f) * bay + stagger;
                    float edgeA = centre - recessWidth / 2f;
                    float edgeB = centre + recessWidth / 2f;
                    Plate(batch, p.Brick, x, edgeA, a - bottom, b - bottom, FrontSurface, .23f);
                    // Views into a recess suggest the existing window band without
                    // requiring every opening in the reconstructed pattern to line up.
                    if ((row + bayIndex) % 4 != 0)
                        Plate(batch, p.Recess, edgeA, edgeB, a - bottom, b - bottom, FrontSurface + .133f, .024f);
                    x = edgeB;
                }
                Plate(batch, p.Brick, x, end, a - bottom, b - bottom, FrontSurface, .23f);
                cursor = b;
            }
        }

        Plate(batch, p.Brick, start, end, cursor - bottom, top - bottom, FrontSurface, .23f);
    }

    static void GlazedRibbon(CladdingBatch batch, Palette p, float x, float width, float height, float z, int seed)
    {
        int rows = Mathf.RoundToInt(height / 1.15f);
        for (int i = 0; i < rows; i++)
        {
            float h = height / rows;
            var fill = (i + seed + 10) % 6 == 0 ? p.WarmGlass : p.Glass;
            batch.Add(fill, new Vector3(x, h * (i + .5f), z), new Vector3(width, h - .035f, .06f));
            batch.Add(p.Metal, new Vector3(x, h * i, z - .035f), new Vector3(width + .07f, .065f, .10f));
        }

        foreach (int side in new[] { -1, 1 })
            batch.Add(p.Metal, new Vector3(x + side * width / 2f, height / 2f, z - .035f),
                new Vector3(.085f, height, .10f));
    }

    static void FinishTeachingSides(Transform floor, CladdingBatch batch, Palette p, int floorNumber)
    {
        var plan = JsonUtility.FromJson<JEIStructureBlockout.Plan>(
            File.ReadAllText($"Assets/JEI_Blockout/Floor{floorNumber:00}_Plan.json"));
        foreach (var wall in plan.walls)
        {
            bool horizontal = wall.axis == "H";
            if (!wall.external || (horizontal && wall.at < 0f)) continue;
            float outside = wall.at + Mathf.Sign(wall.at) * .165f;
            float cursor = wall.start;
            foreach (var opening in wall.openings)
            {
                float left = opening.at - opening.width * .5f;
                float right = opening.at + opening.width * .5f;
                SidePlate(batch, p.Brick, horizontal, outside, cursor, left, 0, plan.wallHeight);
                if (opening.kind == "window")
                {
                    SidePlate(batch, p.Brick, horizontal, outside, left, right, 0, .90f);
                    SidePlate(batch, p.Brick, horizontal, outside, left, right, 2.80f, plan.wallHeight);
                    AddWindowTrim(batch, p, horizontal, outside, left, right, .90f, 2.80f);
                }
                else
                {
                    // Preserve the clear side exits on the ground floor.
                    SidePlate(batch, p.Brick, horizontal, outside, left, right, 2.40f, plan.wallHeight);
                }
                cursor = right;
            }
            SidePlate(batch, p.Brick, horizontal, outside, cursor, wall.end, 0, plan.wallHeight);
            float bound = horizontal ? HalfWidth : HalfDepth;
            SidePlate(batch, p.Brick, horizontal, outside, -bound, bound, plan.wallHeight, StoreyHeight);
        }

        // Only the perimeter window objects receive the new tint/frame finish.
        // Internal partition glazing uses the same original materials, which are left intact.
        var openingsRoot = floor.Find("10_Room_Openings");
        if (!openingsRoot) return;
        foreach (Transform opening in openingsRoot)
        {
            if (!opening.name.StartsWith("Fixed window", StringComparison.Ordinal)) continue;
            Vector3 pos = floor.InverseTransformPoint(opening.position);
            if (pos.z > 12.80f || Mathf.Abs(pos.x) > 17.80f) TintWindow(opening, p);
        }
    }

    static void FinishUpperSides(Transform floor, CladdingBatch batch, Palette p, bool sports, float height)
    {
        float sill = sports ? 2.10f : .92f;
        float head = sports ? 5.62f : 2.84f;
        float frontOrBack = HalfDepth + .015f;
        FinishBays(batch, p, true, frontOrBack, 36f, sports ? 8 : 5, height, sill, head);
        foreach (int side in new[] { -1, 1 })
            FinishBays(batch, p, false, side * (HalfWidth + .015f), 25.4f, sports ? 6 : 4, height, sill, head);

        var shell = floor.Find(sports ? "Double-height glazed sports hall" : "01_Glazed_Perimeter");
        if (!shell) return;
        foreach (Transform elevation in shell)
        {
            Vector3 pos = floor.InverseTransformPoint(elevation.position);
            if (pos.z > 12.80f || Mathf.Abs(pos.x) > 17.80f) TintWindow(elevation, p);
        }
    }

    static void FinishBays(CladdingBatch batch, Palette p, bool horizontal, float outside, float width,
        int bays, float height, float sill, float head)
    {
        SidePlate(batch, p.Brick, horizontal, outside, -width / 2f, width / 2f, 0f, sill);
        SidePlate(batch, p.Brick, horizontal, outside, -width / 2f, width / 2f, head, height);
        for (int i = 0; i <= bays; i++)
        {
            float along = -width / 2f + width * i / bays;
            SidePlate(batch, p.Brick, horizontal, outside, along - .16f, along + .16f, sill, head);
        }
        for (int i = 0; i < bays; i++)
        {
            float start = -width / 2f + width * i / bays + .16f;
            float end = -width / 2f + width * (i + 1) / bays - .16f;
            AddWindowTrim(batch, p, horizontal, outside, start, end, sill, head);
        }
    }

    static void TintWindow(Transform root, Palette p)
    {
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            string name = renderer.gameObject.name;
            if (name is "Clear fixed safety glazing" or "Glazed bay" or "High-level sports glazing")
                renderer.sharedMaterial = p.ClearGlass;
            else if (name.Contains("mullion", StringComparison.OrdinalIgnoreCase) ||
                     name.Contains("jamb", StringComparison.OrdinalIgnoreCase) ||
                     name is "Head and sill" or "Aluminium window rail" or "Glazed transom divider"
                         or "Window transom" or "Continuous sill trim" or "Continuous head trim")
                renderer.sharedMaterial = p.Metal;
        }
    }

    static void AddWindowTrim(CladdingBatch batch, Palette p, bool horizontal, float plane,
        float left, float right, float sill, float head)
    {
        float projecting = plane + Mathf.Sign(plane) * .035f;
        SidePlate(batch, p.Stone, horizontal, projecting, left - .09f, right + .09f, sill - .075f, sill + .015f, .14f);
        SidePlate(batch, p.Metal, horizontal, projecting, left, right, head - .04f, head + .04f, .065f);
        foreach (float x in new[] { left, right })
            SidePlate(batch, p.Metal, horizontal, projecting, x - .035f, x + .035f, sill, head, .065f);
    }

    static void BuildApproach(Transform root, CladdingBatch batch, Palette p)
    {
        batch.Add(p.Stone, new Vector3(0f, -.31f, -15.56f), new Vector3(21f, .029f, 4.85f));
        batch.Add(p.Metal, new Vector3(0f, 3.05f, -13.82f), new Vector3(4.45f, .17f, 1.39f));
        batch.Add(p.Metal, new Vector3(0f, 2.67f, FrontSurface - .23f), new Vector3(3.46f, .47f, .19f));
        batch.Add(p.Brass, new Vector3(0f, 2.955f, -14.15f), new Vector3(2.64f, .035f, .057f));

        foreach (int side in new[] { -1, 1 })
        {
            // Three small stairs flank the original center ramp. Their colliders
            // stop outside its clear width, and no geometry is placed over the door.
            for (int i = 0; i < 3; i++)
            {
                float top = -.20f + i * .10f;
                float front = -14.56f + i * .46f;
                float back = i < 2 ? front + .46f : -12.99f;
                Vector3 pos = new Vector3(side * 2.80f, (top - .3f) * .5f, (back + front) * .5f);
                Vector3 size = new Vector3(3.14f, top + .30f, back - front);
                batch.Add(p.Stone, pos, size);
                var blocker = new GameObject($"Entry step {side} / {i + 1}");
                blocker.transform.SetParent(root, false);
                blocker.transform.localPosition = pos;
                blocker.AddComponent<BoxCollider>().size = size;
            }
        }
        AddSignLine(root, "MANCHESTER METROPOLITAN JOINT INSTITUTE", 2.735f, 3.05f, p);
        AddSignLine(root, "HUBEI UNIVERSITY", 2.578f, 1.34f, p);
    }

    static void AddSignLine(Transform parent, string title, float y, float width, Palette p)
    {
        var obj = new GameObject(title);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(0f, y, FrontSurface - .335f);
        var text = obj.AddComponent<TextMesh>();
        text.text = title;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 80;
        text.characterSize = .035f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = p.Brass.color;
        var renderer = obj.GetComponent<MeshRenderer>();
        var depth = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/JEI_UserInteriors/JEI_Furnishings/Materials/Depth_Tested_Font.mat");
        renderer.sharedMaterial = depth ? depth : text.font.material;
        float estimatedWidth = renderer.bounds.size.x;
        if (estimatedWidth > width) obj.transform.localScale = Vector3.one * (width / estimatedWidth);
    }

    static void Plate(CladdingBatch batch, Material material, float start, float end,
        float bottom, float top, float z, float depth)
    {
        SidePlate(batch, material, true, z, start, end, bottom, top, depth);
    }

    static void SidePlate(CladdingBatch batch, Material material, bool horizontal, float face, float start,
        float end, float bottom, float top, float depth = .036f)
    {
        if (end - start <= .0001f || top - bottom <= .0001f) return;
        float along = (start + end) * .5f;
        float y = (bottom + top) * .5f;
        batch.Add(material, horizontal ? new Vector3(along, y, face) : new Vector3(face, y, along),
            horizontal ? new Vector3(end - start, top - bottom, depth) : new Vector3(depth, top - bottom, end - start));
    }

    sealed class Palette
    {
        public readonly Material Brick, Recess, Stone, Metal, Glass, WarmGlass, ClearGlass, Brass;

        public Palette()
        {
            if (!AssetDatabase.IsValidFolder("Assets/JEI_AfterHours")) AssetDatabase.CreateFolder("Assets", "JEI_AfterHours");
            if (!AssetDatabase.IsValidFolder(AssetsFolder)) AssetDatabase.CreateFolder("Assets/JEI_AfterHours", "Exterior");
            Brick = Finish("Terracotta masonry", "#FFFFFF", .17f, Tile(false));
            Recess = Finish("Deep ventilated recess", "#283539", .20f);
            Stone = Finish("Pale ash stone", "#FFFFFF", .20f, Tile(true));
            Metal = Finish("Dark graphite aluminium", "#23333A", .47f);
            Glass = Finish("Dark teal glazing", "#305361", .64f, emission: "#101F27");
            WarmGlass = Finish("Occupied window", "#7A674A", .55f, emission: "#30251A");
            Brass = Finish("Warm brass", "#D7B67B", .44f, emission: "#221A10");
            ClearGlass = LoadClearGlass();
        }

        static Material Finish(string name, string hex, float smoothness, Texture texture = null, string emission = null)
        {
            string path = $"{AssetsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = ColorFromHex(hex);
            material.mainTexture = texture;
            material.SetFloat("_Smoothness", smoothness);
            if (emission != null)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", ColorFromHex(emission));
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material LoadClearGlass()
        {
            string path = $"{AssetsFolder}/Tinted exterior safety glazing.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                var original = AssetDatabase.LoadAssetAtPath<Material>("Assets/JEI_Fitout/Room_Clear_Glazing.mat");
                if (!original) throw new InvalidOperationException("The existing URP glazing material is missing.");
                material = new Material(original) { name = "Tinted exterior safety glazing" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = new Color(.42f, .58f, .61f, .19f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D Tile(bool stone)
        {
            string path = $"{AssetsFolder}/{(stone ? "Square stone joints" : "Running bond brick")}.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture) return texture;

            // Generated palette texture. No source image or unverified photograph
            // is redistributed as a game asset. UVs cover 2.4 m per repeat.
            const int size = 384;
            var tile = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = new Color32[size * size];
            int columns = stone ? 3 : 10;
            int rows = stone ? 3 : 32;
            Color face = ColorFromHex(stone ? "#ACB8BE" : "#A14F3D");
            Color joint = ColorFromHex(stone ? "#737D83" : "#9E7D6D");
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fy = y * rows / (float)size;
                int row = Mathf.FloorToInt(fy);
                float fx = x * columns / (float)size + (stone || row % 2 == 0 ? 0f : .5f);
                int value = (Mathf.FloorToInt(fx) % columns * 19 + row * 47) % 23;
                float noise = .94f + value * .0049f + (Mathf.PerlinNoise(x * .45f, y * .45f) - .5f) * .075f;
                bool mortar = (fx % 1f) < (stone ? .012f : .031f) || (fy % 1f) < (stone ? .012f : .082f);
                pixels[y * size + x] = (mortar ? joint : face) * noise;
            }
            tile.SetPixels32(pixels);
            tile.Apply();
            File.WriteAllBytes(path, tile.EncodeToPNG());
            Object.DestroyImmediate(tile);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 4;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }

    static Color ColorFromHex(string hex) => ColorUtility.TryParseHtmlString(hex, out var color) ? color : Color.white;

    sealed class CladdingBatch
    {
        readonly Dictionary<Material, Geometry> groups = new();
        readonly float elevation;

        public CladdingBatch(float elevation) => this.elevation = elevation;

        public void Add(Material material, Vector3 position, Vector3 size)
        {
            if (!groups.TryGetValue(material, out var geometry))
                groups.Add(material, geometry = new Geometry(elevation));
            geometry.Box(position - size / 2f, position + size / 2f);
        }

        public void Save(Transform parent, string id)
        {
            foreach (var pair in groups)
            {
                string path = $"{AssetsFolder}/{id}_{pair.Key.name}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool added = !mesh;
                if (added) mesh = new Mesh { name = id + " " + pair.Key.name };
                else mesh.Clear();

                pair.Value.Write(mesh);
                if (added) AssetDatabase.CreateAsset(mesh, path);
                else EditorUtility.SetDirty(mesh);

                var surface = new GameObject(pair.Key.name);
                surface.transform.SetParent(parent, false);
                surface.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = surface.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = pair.Key;
                // The existing wall volumes still cast shadows and keep the
                // extra perforation layers out of the shadow maps.
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }

    sealed class Geometry
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uv = new();
        readonly List<int> triangles = new();
        readonly float elevation;

        public Geometry(float elevation) => this.elevation = elevation;

        public void Box(Vector3 a, Vector3 b)
        {
            var p000 = new Vector3(a.x, a.y, a.z);
            var p001 = new Vector3(a.x, a.y, b.z);
            var p010 = new Vector3(a.x, b.y, a.z);
            var p011 = new Vector3(a.x, b.y, b.z);
            var p100 = new Vector3(b.x, a.y, a.z);
            var p101 = new Vector3(b.x, a.y, b.z);
            var p110 = new Vector3(b.x, b.y, a.z);
            var p111 = new Vector3(b.x, b.y, b.z);

            Face(p000, p010, p110, p100, Vector3.back);
            Face(p001, p101, p111, p011, Vector3.forward);
            Face(p000, p001, p011, p010, Vector3.left);
            Face(p100, p110, p111, p101, Vector3.right);
            Face(p010, p011, p111, p110, Vector3.up);
            Face(p000, p100, p101, p001, Vector3.down);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int start = vertices.Count;
            AddVertex(a, normal);
            AddVertex(b, normal);
            AddVertex(c, normal);
            AddVertex(d, normal);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        void AddVertex(Vector3 vertex, Vector3 normal)
        {
            vertices.Add(vertex);
            normals.Add(normal);
            float u = normal.x != 0 ? vertex.z : vertex.x;
            float v = normal.y != 0 ? vertex.z : vertex.y + elevation;
            uv.Add(new Vector2(u, v) / 2.4f);
        }

        public void Write(Mesh mesh)
        {
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
