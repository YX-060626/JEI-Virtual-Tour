using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class JEIAfterHoursAttic
{
    public static void Apply(JEIStructureView view) => JEIStructureBlockout.BuildAfterHoursAttic(view);

    public static void VerifyRoutes(JEIStructureView view) => JEIStructureBlockout.VerifyAfterHoursAtticRoutes(view);
}

public static partial class JEIStructureBlockout
{
    const string ArchiveRootName = "06_Enclosed_Archives";
    const string ArchiveRoofName = "After Hours - Blue-green Hipped Roof";
    const string ArchiveAssetFolder = "Assets/JEI_AfterHours/Attic";
    const float ArchiveSpanX = 17.85f;
    const float ArchiveSpanZ = 12.85f;
    const float ArchiveEaveHeight = 3.04f;
    const float ArchiveRidgeHeight = 6.38f;
    const float ArchiveRoofEdgeX = 18.78f;
    const float ArchiveRoofEdgeZ = 13.78f;
    const float ArchiveCrownX = 8.35f;
    const float ArchiveCrownZ = 2.75f;
    const float ArchiveRoofDepth = .16f;

    // Match only known features from the previous garden generator. Keep the slab,
    // elevator, safety rails around stair openings, and any author-added objects.
    static readonly HashSet<string> RetiredGardenGroups = new(StringComparer.Ordinal)
    {
        "Roof garden wayfinding and path lights",
        "Rooftop continuous protective balustrade",
        "Roof promenade seating",
        "Woodland garden with layered foliage",
        "Dry garden with red gravel and succulents",
        "Circular garden court and reflecting pool"
    };

    internal static void BuildAfterHoursAttic(JEIStructureView view)
    {
        if (!view || view.floors.Length != 6 || !view.floors[4] || !view.floors[5])
            throw new InvalidOperationException("The archives require the existing six floors.");

        Transform hall = view.floors[4];
        Transform floor = view.floors[5];
        Transform slab = floor.Find("00_Slab");
        if (!slab || !floor.Find("04_Stairs__arrival_only") || !floor.Find("10_Elevator_Landing"))
            throw new InvalidOperationException("Generate the sixth-floor slab, stair guards and lift landing first.");

        EnsureArchiveAssetFolder();
        var wood = ArchiveMaterial("DarkOak", "#624F3D", .22f);
        var wall = ArchiveMaterial("Plaster", "#9C9380", .2f);
        var steel = ArchiveMaterial("CharcoalFrame", "#202E33", .32f);
        var paper = ArchiveMaterial("AgedPaper", "#D8C49F", .12f);
        var propsMetal = ArchiveMaterial("CabinetOlive", "#50594E", .26f);
        var cloth = ArchiveMaterial("BookCloth", "#783E35", .12f);
        var boxes = ArchiveMaterial("Cardboard", "#AA8B63", .11f);
        var floorboards = ArchiveMaterial("Floorboards", "#786959", .16f);
        floorboards.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FitoutAssets + "/Oak_Planks.png");
        floorboards.mainTextureScale = new Vector2(.32f, .27f);
        EditorUtility.SetDirty(floorboards);
        var diffuser = ArchiveMaterial("WarmDiffuser", "#FFDCAA", .25f);
        diffuser.EnableKeyword("_EMISSION");
        diffuser.SetColor("_EmissionColor", ArchiveColor("#FFDCAA") * 1.75f);
        EditorUtility.SetDirty(diffuser);

        for (int i = floor.childCount - 1; i >= 0; --i)
        {
            Transform child = floor.GetChild(i);
            if (child.name == ArchiveRootName || RetiredGardenGroups.Contains(child.name))
                Object.DestroyImmediate(child.gameObject);
        }

        Transform formerRoof = floor.parent.Find(ArchiveRoofName);
        if (formerRoof) Object.DestroyImmediate(formerRoof.gameObject);

        floor.name = "Floor_06__Enclosed_Archives__Level_21.60m";
        Transform archive = Group(floor, ArchiveRootName);
        BuildArchiveFloorFinish(archive, slab, floorboards);
        BuildArchiveWalls(archive, steel, wall);
        BuildArchiveFurniture(archive, wood, propsMetal, steel, paper, cloth, boxes);
        BuildArchiveLighting(archive, steel, diffuser);
        BuildArchiveWayfinding(hall, archive, wood);

        // Keep the roof out of floor six's renderer set so the existing floor
        // isolation logic cuts away the roof when showing the archive by itself.
        Transform roof = Group(floor.parent, ArchiveRoofName);
        roof.SetLocalPositionAndRotation(floor.localPosition, floor.localRotation);
        roof.localScale = floor.localScale;
        BuildArchiveRoof(roof);
        view.roof = roof;
        EditorUtility.SetDirty(view);
        Physics.SyncTransforms();
    }

    static void BuildArchiveFloorFinish(Transform archive, Transform slab, Material finish)
    {
        var boards = new ArchiveMeshBuilder();
        // Put the floor finish above each existing slab panel, preserving the
        // sports hall ceiling material, stair openings and elevator shaft.
        foreach (var panel in slab.GetComponentsInChildren<BoxCollider>())
        {
            Vector3 TopCorner(float x, float z)
            {
                Vector3 offset = Vector3.Scale(new Vector3(x, 1f, z), panel.size) * .5f;
                Vector3 point = panel.transform.TransformPoint(panel.center + offset);
                return archive.InverseTransformPoint(point) + Vector3.up * .006f;
            }
            boards.Quad(TopCorner(-1f, -1f), TopCorner(-1f, 1f),
                TopCorner(1f, 1f), TopCorner(1f, -1f), planarFloorUV: true);
        }
        ArchiveMesh(archive, "Archive flooring above retained slab", "ArchiveFloorFinish", boards, finish);
    }

    static void BuildArchiveWalls(Transform archive, Material frame, Material wall)
    {
        Transform shell = Group(archive, "Clerestory enclosure");
        var glazing = ArchiveMaterial("ClerestoryBlue", "#35535C", .48f);
        // A single solid strip per side prevents falling out, while the glazing,
        // frames and plinth remain separate readable features in the elevation.
        foreach (float z in new[] { -ArchiveSpanZ, ArchiveSpanZ })
            BuildArchiveWall(shell, new Vector3(0, 0, z), 0f, 36f, 12, frame, glazing, wall);
        foreach (float x in new[] { -ArchiveSpanX, ArchiveSpanX })
            BuildArchiveWall(shell, new Vector3(x, 0, 0), 90f, 25.4f, 9, frame, glazing, wall);
        BakeSmallDecorations(shell, "AfterHours_Clerestory");
    }

    static void BuildArchiveWall(Transform root, Vector3 position, float yaw, float width, int bays,
        Material frame, Material glazing, Material wall)
    {
        Transform face = Group(root, "Recessed ribbon windows");
        face.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        const float plinthTop = .92f;
        const float glazingTop = 2.85f;
        Box(face, "Internal solid sill", new Vector3(0f, plinthTop * .5f, 0f),
            new Vector3(width, plinthTop, .32f), wall);
        Box(face, "Continuous dark clerestory glazing",
            new Vector3(0f, (glazingTop + plinthTop) * .5f, 0f),
            new Vector3(width, glazingTop - plinthTop, .20f), glazing);
        float enclosureTop = ArchiveEaveHeight + .18f;
        Box(face, "Eave shadow band", new Vector3(0f, (glazingTop + enclosureTop) * .5f, 0f),
            new Vector3(width, enclosureTop - glazingTop, .36f), frame);
        Box(face, "Clerestory sill", new Vector3(0f, plinthTop, 0f),
            new Vector3(width, .12f, .40f), frame, false);
        Box(face, "Clerestory transom", new Vector3(0f, 2.28f, 0f),
            new Vector3(width, .065f, .252f), frame, false);
        for (int i = 0; i <= bays; i++)
        {
            float x = Mathf.Lerp(-width / 2f, width / 2f, (float)i / bays);
            Box(face, "Charcoal window mullion", new Vector3(x, (glazingTop + plinthTop) * .5f, 0f),
                new Vector3(.125f, glazingTop - plinthTop, .27f), frame, false);
        }
    }

    static void BuildArchiveRoof(Transform root)
    {
        var blueGreen = ArchiveMaterial("WeatheredBlueGreenMetal", "#375A64", .38f);
        var seam = ArchiveMaterial("RaisedStandingSeams", "#4F7781", .43f);
        var inner = ArchiveMaterial("RoofLiner", "#565B56", .13f);

        var eaves = ArchiveRoofRing(ArchiveRoofEdgeX, ArchiveRoofEdgeZ, ArchiveEaveHeight);
        var crown = ArchiveRoofRing(ArchiveCrownX, ArchiveCrownZ, ArchiveRidgeHeight);
        var shell = new ArchiveMeshBuilder();
        var seams = new ArchiveMeshBuilder();
        Vector3 below = Vector3.down * ArchiveRoofDepth;
        for (int side = 0; side < eaves.Length; side++)
        {
            int next = (side + 1) % eaves.Length;
            Vector3 a = eaves[side];
            Vector3 b = eaves[next];
            Vector3 c = crown[next];
            Vector3 d = crown[side];
            shell.Quad(a, d, c, b);
            shell.Quad(a + below, b + below, c + below, d + below, 1);
            shell.Quad(a, b, b + below, a + below);

            // Standing seams all run uphill, intersecting each hip at its mitre.
            bool alongX = side % 2 == 0;
            float min = alongX ? -ArchiveRoofEdgeX : -ArchiveRoofEdgeZ;
            float max = -min;
            float innerMin = alongX ? -ArchiveCrownX : -ArchiveCrownZ;
            float startCross = alongX ? a.z : a.x;
            float endCross = alongX ? d.z : d.x;
            int seamCount = Mathf.CeilToInt((max - min) / .43f);
            for (int i = 1; i < seamCount; i++)
            {
                float coordinate = Mathf.Lerp(min, max, (float)i / seamCount);
                float t = Mathf.Clamp01((max - Mathf.Abs(coordinate)) / (max + innerMin));
                Vector3 from = RoofSeamPosition(alongX, coordinate, ArchiveEaveHeight, startCross);
                Vector3 to = RoofSeamPosition(alongX, coordinate,
                    Mathf.Lerp(ArchiveEaveHeight, ArchiveRidgeHeight, t), Mathf.Lerp(startCross, endCross, t));
                if (Vector3.Distance(from, to) > .3f)
                    seams.Rib(from + (to - from).normalized * .10f,
                        to - (to - from).normalized * .08f, alongX ? Vector3.right : Vector3.forward, .027f, .044f);
            }
            seams.Rib(a, d, Vector3.Cross((d - a).normalized, Vector3.up).normalized, .14f, .085f);
        }
        // The front photograph shows an upper inset. Its exact roof plan is
        // unverified; model a closed, lightly recessed service cap.
        Vector3 recess = Vector3.down * .11f;
        shell.Quad(crown[0] + recess, crown[3] + recess, crown[2] + recess, crown[1] + recess);
        shell.Quad(crown[0] + below + recess, crown[1] + below + recess,
            crown[2] + below + recess, crown[3] + below + recess, 1);
        for (int side = 0; side < crown.Length; side++)
        {
            int next = (side + 1) % crown.Length;
            shell.Quad(crown[side], crown[side] + recess, crown[next] + recess, crown[next]);
            shell.Quad(crown[side] + below, crown[next] + below,
                crown[next] + below + recess, crown[side] + below + recess, 1);
            seams.Rib(crown[side], crown[next],
                Vector3.Cross((crown[next] - crown[side]).normalized, Vector3.up).normalized, .12f, .06f);
        }
        var shellMesh = ArchiveMesh(root, "Hipped metal roof shell", "RoofShell", shell, blueGreen, inner);
        shellMesh.gameObject.AddComponent<MeshCollider>().sharedMesh = shellMesh.sharedMesh;
        ArchiveMesh(root, "Metal standing seams and hips", "RoofSeams", seams, seam);
    }

    static Vector3[] ArchiveRoofRing(float x, float z, float y) => new[]
    {
        new Vector3(-x, y, -z), new Vector3(x, y, -z),
        new Vector3(x, y, z), new Vector3(-x, y, z)
    };

    static Vector3 RoofSeamPosition(bool alongX, float coordinate, float y, float cross) =>
        alongX ? new Vector3(coordinate, y, cross) : new Vector3(cross, y, coordinate);

    static MeshFilter ArchiveMesh(Transform root, string name, string assetName, ArchiveMeshBuilder builder,
        params Material[] materials)
    {
        string path = ArchiveAssetFolder + "/" + assetName + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh)
        {
            mesh = new Mesh { name = assetName };
            builder.Fill(mesh, materials.Length);
            AssetDatabase.CreateAsset(mesh, path);
        }
        else
        {
            builder.Fill(mesh, materials.Length);
            EditorUtility.SetDirty(mesh);
        }
        Transform item = Group(root, name);
        var filter = item.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        item.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
        return filter;
    }

    sealed class ArchiveMeshBuilder
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> texcoords = new();
        readonly List<int>[] indices = { new(), new() };

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int material = 0, bool planarFloorUV = false)
        {
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            if (planarFloorUV)
            {
                texcoords.Add(new Vector2(a.x, a.z));
                texcoords.Add(new Vector2(b.x, b.z));
                texcoords.Add(new Vector2(c.x, c.z));
                texcoords.Add(new Vector2(d.x, d.z));
            }
            else
            {
                texcoords.Add(Vector2.zero);
                texcoords.Add(Vector2.up);
                texcoords.Add(Vector2.one);
                texcoords.Add(Vector2.right);
            }
            var index = indices[material];
            index.Add(start);
            index.Add(start + 1);
            index.Add(start + 2);
            index.Add(start);
            index.Add(start + 2);
            index.Add(start + 3);
        }

        public void Rib(Vector3 first, Vector3 last, Vector3 cross, float width, float height)
        {
            Vector3 side = cross * (width * .5f);
            Vector3 cap = Vector3.up * height;
            // Pick the order that makes the top face point above the roof.
            if (Vector3.Cross(last - first, side).y < 0f) side *= -1f;
            Quad(first - side + cap, last - side + cap, last + side + cap, first + side + cap);
            Quad(first - side, last - side, last - side + cap, first - side + cap);
            Quad(first + side + cap, last + side + cap, last + side, first + side);
        }

        public void Fill(Mesh mesh, int materialCount)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, texcoords);
            mesh.subMeshCount = materialCount;
            for (int i = 0; i < materialCount; i++) mesh.SetTriangles(indices[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }

    static void BuildArchiveFurniture(Transform archive, Material wood, Material olive, Material dark,
        Material paper, Material cloth, Material cardboard)
    {
        Transform furnishings = Group(archive, "Archive furniture and boxed records");
        var books = new[] { cloth, olive, paper, dark, wood };

        foreach (float x in new[] { -10.8f, -5.7f, -.60f, 4.50f })
        {
            BuildArchiveShelf(furnishings, new Vector3(x, 0, 6.8f), books, wood, cardboard);
            BuildArchiveShelf(furnishings, new Vector3(x, 0, 10.4f), books, wood, cardboard);
        }
        foreach (float x in new[] { -10.6f, -7.0f, -3.4f, 4.9f, 8.0f })
        {
            Transform row = Group(furnishings, "Steel filing cabinet");
            row.localPosition = new Vector3(x, 0f, -10.55f);
            Box(row, "Cabinet case", new Vector3(0f, .86f, 0f), new Vector3(1.05f, 1.72f, .60f), olive);
            for (int drawer = 0; drawer < 4; drawer++)
            {
                float y = .23f + drawer * .41f;
                Box(row, "Drawer front", new Vector3(0f, y, .314f), new Vector3(.97f, .365f, .034f), olive, false);
                Box(row, "Index card", new Vector3(-.22f, y + .045f, .341f), new Vector3(.15f, .055f, .009f), paper, false);
                Box(row, "Recessed pull", new Vector3(.13f, y + .035f, .356f), new Vector3(.18f, .038f, .025f), dark, false);
            }
            BuildArchiveBox(row, new Vector3(.12f, 1.86f, .015f), cardboard, paper);
        }

        Transform reading = Group(furnishings, "Archivist's reading station");
        reading.localPosition = new Vector3(0f, 0f, -8.1f);
        Box(reading, "Oak worktop", new Vector3(0f, .82f, 0f), new Vector3(2.80f, .095f, 1.10f), wood);
        foreach (float x in new[] { -1.18f, 1.18f })
        foreach (float z in new[] { -.41f, .41f })
            Box(reading, "Worktable leg", new Vector3(x, .39f, z), new Vector3(.09f, .78f, .09f), wood, false);
        Box(reading, "Worktable underframe collider", new Vector3(0f, .395f, 0f),
            new Vector3(2.5f, .79f, .98f), wood).GetComponent<MeshRenderer>().enabled = false;
        Box(reading, "Ledger binding", new Vector3(.1f, .884f, .03f), new Vector3(.60f, .031f, .40f), cloth, false);
        foreach (float x in new[] { -.044f, .244f })
            Box(reading, "Ledger pages", new Vector3(x, .907f, .03f), new Vector3(.270f, .015f, .374f), paper, false);
        for (int i = 0; i < 4; i++)
        {
            var sheet = Box(reading, "Loose archived document", new Vector3(-.79f, .877f + i * .006f, .06f),
                new Vector3(.31f, .004f, .43f), paper, false);
            sheet.transform.localRotation = Quaternion.Euler(0f, i * 9f - 14f, 0f);
        }
        Box(reading, "Chair seat", new Vector3(.06f, .45f, -1.13f), new Vector3(.55f, .12f, .54f), wood);
        Box(reading, "Chair back", new Vector3(.06f, .78f, -1.37f), new Vector3(.51f, .60f, .075f), wood);
        foreach (float x in new[] { -.15f, .27f })
        foreach (float z in new[] { -1.35f, -.91f })
            Box(reading, "Chair leg", new Vector3(x, .20f, z), new Vector3(.052f, .40f, .052f), wood, false);

        var lamp = ArchiveMaterial("ReadingLamp", "#E1B971", .37f);
        lamp.EnableKeyword("_EMISSION");
        lamp.SetColor("_EmissionColor", ArchiveColor("#E1B971") * 1.7f);
        EditorUtility.SetDirty(lamp);
        Box(reading, "Reading lamp base", new Vector3(1.08f, .9f, -.22f), new Vector3(.32f, .06f, .26f), dark, false);
        Box(reading, "Reading lamp upright", new Vector3(1.08f, 1.135f, -.29f), new Vector3(.048f, .44f, .048f), dark, false);
        Box(reading, "Reading lamp shade", new Vector3(.96f, 1.36f, -.21f), new Vector3(.34f, .085f, .22f), dark, false);
        Box(reading, "Reading lamp bulb", new Vector3(.96f, 1.309f, -.21f), new Vector3(.28f, .023f, .17f), lamp, false);

        foreach (float x in new[] { -13.2f, 13.0f })
        {
            var crates = Group(furnishings, "Crates for unsorted records");
            crates.localPosition = new Vector3(x, 0f, 9.6f);
            Box(crates, "Large wooden crate", new Vector3(0f, .35f, 0f), new Vector3(.98f, .70f, .77f), wood);
            for (int plank = -1; plank <= 1; plank++)
                Box(crates, "Crate reinforcing strip", new Vector3(plank * .39f, .35f, -.395f),
                    new Vector3(.093f, .68f, .035f), dark, false);
            BuildArchiveBox(crates, new Vector3(-.11f, .84f, -.07f), cardboard, paper);
            BuildArchiveBox(crates, new Vector3(.60f, .14f, -.58f), cardboard, paper);
        }

        Transform anchors = Group(archive, "Future exploration anchors");
        ArchiveAnchor(anchors, "ArchiveReading.ArchivistLedger", new Vector3(.1f, .94f, -8.08f));
        ArchiveAnchor(anchors, "ClueCollection.UnsortedRecords", new Vector3(-13.3f, .91f, 9.53f));
        ArchiveAnchor(anchors, "RoomInformation.EnclosedArchives", new Vector3(10.9f, 1.45f, 4.4f));
        ArchiveAnchor(anchors, "Lighting.Switch.Archive", new Vector3(9.45f, 1.32f, 3.49f));
        ArchiveAnchor(anchors, "EnvironmentAudio.ArchivesWest", new Vector3(-11f, 2.6f, 4f));
        ArchiveAnchor(anchors, "Puzzle.ArchiveFinale", new Vector3(1.8f, 1.3f, -9.05f));
        BakeSmallDecorations(furnishings, "AfterHours_ArchiveFurniture");
    }

    static void BuildArchiveShelf(Transform parent, Vector3 position, Material[] books, Material wood, Material boxes)
    {
        Transform shelf = Group(parent, "Old oak record shelf");
        shelf.localPosition = position;
        Box(shelf, "Shelf back", new Vector3(0f, 1.11f, .243f), new Vector3(2.62f, 2.22f, .069f), wood);
        foreach (float x in new[] { -1.3f, 1.3f })
            Box(shelf, "Shelf upright", new Vector3(x, 1.13f, 0f), new Vector3(.087f, 2.26f, .55f), wood);
        for (int tier = 0; tier < 4; tier++)
        {
            float y = .12f + tier * .54f;
            Box(shelf, "Shelf board", new Vector3(0f, y, 0f), new Vector3(2.62f, .058f, .55f), wood, false);
            if (tier % 2 == 0)
            {
                for (int i = 0; i < 3; i++)
                    BuildArchiveBox(shelf, new Vector3(-.84f + i * .84f, y + .17f, -.015f), boxes, books[2], false);
                continue;
            }
            for (int i = 0; i < 10; i++)
            {
                float x = -1.06f + .228f * i;
                float height = .25f + .04f * ((i + tier * 2) % 4);
                Box(shelf, "Cloth-bound record book", new Vector3(x, y + .03f + height * .5f, -.045f),
                    new Vector3(.155f + (i % 2) * .045f, height, .35f), books[(i + tier) % books.Length], false);
            }
        }
    }

    static void BuildArchiveBox(Transform parent, Vector3 point, Material box, Material paper, bool solid = true)
    {
        Box(parent, "Card record box", point, new Vector3(.52f, .28f, .41f), box, solid);
        Box(parent, "Box lid", point + Vector3.up * .15f, new Vector3(.56f, .053f, .46f), box, false);
        Box(parent, "Records label", point + new Vector3(0f, .018f, -.209f), new Vector3(.20f, .072f, .010f), paper, false);
    }

    static void BuildArchiveLighting(Transform archive, Material frame, Material diffuser)
    {
        Transform fittings = Group(archive, "Low-intensity warm archive lighting");
        foreach (float x in new[] { -11f, 0f, 11f })
        foreach (float z in new[] { -6f, 5.6f })
        {
            Vector3 center = new Vector3(x, 3.2f, z);
            foreach (float delta in new[] { -.68f, .68f })
            {
                float roofFraction = Mathf.Min(
                    (ArchiveRoofEdgeX - Mathf.Abs(x + delta)) / (ArchiveRoofEdgeX - ArchiveCrownX),
                    (ArchiveRoofEdgeZ - Mathf.Abs(z)) / (ArchiveRoofEdgeZ - ArchiveCrownZ));
                float hangerTop = Mathf.Lerp(ArchiveEaveHeight, ArchiveRidgeHeight, roofFraction) - ArchiveRoofDepth;
                float hangerLength = hangerTop - center.y;
                Box(fittings, "Pendant mounting rod", center + new Vector3(delta, hangerLength * .5f, 0f),
                    new Vector3(.036f, hangerLength, .036f), frame, false);
            }
            Box(fittings, "Pendant housing", center, new Vector3(1.62f, .11f, .24f), frame, false);
            Box(fittings, "Warm frosted diffuser", center - Vector3.up * .066f,
                new Vector3(1.54f, .027f, .198f), diffuser, false);
            Transform source = Group(fittings, "Warm archive fill");
            source.localPosition = center - Vector3.up * .22f;
            var light = source.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .81f, .60f);
            light.intensity = 2.5f;
            light.range = 12.5f;
            light.shadows = LightShadows.None;
        }
        BakeSmallDecorations(fittings, "AfterHours_ArchiveLighting");
    }

    static void BuildArchiveWayfinding(Transform hall, Transform archive, Material wood)
    {
        Transform sportsWayfinding = hall.Find("Sports hall wayfinding");
        if (sportsWayfinding)
            foreach (var label in sportsWayfinding.GetComponentsInChildren<TextMesh>(true))
            {
                label.text = label.text.Replace("06 ROOF", "06 ARCHIVES");
                label.gameObject.name = "Text__05 Sports Hall - 06 Archives";
            }

        Transform wayfinding = Group(archive, "Attic wayfinding");
        Box(wayfinding, "Archive identification plaque",
            new Vector3(10.9f, 2.97f, 3.475f), new Vector3(2.1f, .34f, .05f), wood, false);
        Label(wayfinding, "06  ARCHIVES", new Vector3(10.9f, 2.97f, 3.507f), .026f, Color.white, 180f);
        foreach (int side in new[] { -1, 1 })
        {
            Box(wayfinding, "Stair landing name plate", new Vector3(side * 17.64f, 1.68f, -2.4f),
                new Vector3(.05f, .45f, 1.75f), wood, false);
            Label(wayfinding, "06  ARCHIVES", new Vector3(side * 17.607f, 1.68f, -2.4f),
                .021f, Color.white, side * 90f);
        }
    }

    static void ArchiveAnchor(Transform root, string key, Vector3 position)
    {
        Group(root, key).localPosition = position;
    }

    internal static void VerifyAfterHoursAtticRoutes(JEIStructureView view)
    {
        Transform floor5 = view.floors[4];
        Transform floor6 = view.floors[5];
        if (!floor6.Find(ArchiveRootName) || !view.roof || view.roof.IsChildOf(floor6))
            throw new InvalidOperationException("The archive and independently isolatable roof are required.");
        VerifyRoofTerraceStairs(floor5, floor6);

        Vector3 origin = floor6.position;
        var probe = new GameObject("Temporary attic walking probe");
        var controller = probe.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.center = Vector3.up * .9f;
        controller.radius = .3f;
        controller.stepOffset = .25f;
        controller.skinWidth = .035f;
        try
        {
            void Walk(float x, float z) => WalkTo(controller, new Vector2(origin.x + x, origin.z + z));
            PlaceProbe(controller, origin + new Vector3(JEILiftController.ShaftX, .08f, 4.6f));
            Walk(2f, 4.6f);
            Walk(2f, -4.6f);
            Walk(-13.3f, -4.6f);
            Walk(13.3f, -4.6f);
            Walk(2f, -4.6f);
            Walk(2f, -6.6f);
            Walk(0f, -6.6f);
            AssertHeight(controller, origin.y);
        }
        finally { Object.DestroyImmediate(probe); }

        if (!Physics.Raycast(origin + new Vector3(2f, 1.9f, 0f), Vector3.up, out var roofHit, 7f)
            || !roofHit.transform.IsChildOf(view.roof))
            throw new InvalidOperationException("The archive ceiling does not enclose the center of floor six.");
        foreach (Vector3 direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
        {
            float distance = Mathf.Abs(direction.x) > .5f ? ArchiveSpanX : ArchiveSpanZ;
            Vector3 start = origin + Vector3.up * 1.6f + direction * (distance - .6f);
            if (!Physics.Raycast(start, direction, out var hit, 1.2f) || !hit.transform.IsChildOf(floor6))
                throw new InvalidOperationException("Missing continuous clerestory enclosure at " + direction);
        }
        Debug.Log("JEI_ARCHIVE_ROUTES_SUCCESS: both attic stair runs, lift approach, reading station, roof and perimeter.");
    }

    static void EnsureArchiveAssetFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/JEI_AfterHours"))
            AssetDatabase.CreateFolder("Assets", "JEI_AfterHours");
        if (!AssetDatabase.IsValidFolder(ArchiveAssetFolder))
            AssetDatabase.CreateFolder("Assets/JEI_AfterHours", "Attic");
    }

    static Color ArchiveColor(string hex)
    {
        if (ColorUtility.TryParseHtmlString(hex, out var color)) return color;
        throw new ArgumentException("Invalid archive color: " + hex);
    }

    static Material ArchiveMaterial(string name, string hex, float smoothness)
    {
        string path = ArchiveAssetFolder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("The archive requires the URP Lit shader.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = ArchiveColor(hex);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }
}
