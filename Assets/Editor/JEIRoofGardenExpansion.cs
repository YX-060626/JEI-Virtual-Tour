using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class JEIStructureBlockout
{
    const string ArchiveFloorName = "Floor_06__Attic_Archive__Level_21.60m";
    const float ArchiveFloorElevation = SportsFloorElevation + SportsClearHeight;
    const float RoofDeckThickness = .30f;

    [MenuItem("Tools/JEI/Structure/Add Sixth Floor Archive")]
    public static void BuildArchiveExpansion()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play mode before expanding the building.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Save open scenes before expanding the building.");

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        var view = Object.FindFirstObjectByType<JEIStructureView>();
        if (!view || !view.walkPlayer || view.floors.Length != 5 || view.floors.Any(floor => !floor))
            throw new InvalidOperationException("Build the existing five-floor tour first.");
        var floor5 = view.floors[4];
        var oldPerimeter = floor5.Find("Open-air perimeter and sports lighting");
        if (!oldPerimeter || Mathf.Abs(floor5.position.y - SportsFloorElevation) > .01f)
            throw new InvalidOperationException("The fifth-floor sports terrace was not found.");

        Directory.CreateDirectory("Library/JEI_InteriorBackups");
        File.Copy(ScenePath, "Library/JEI_InteriorBackups/BeforeArchive_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity");
        try
        {
            Object.DestroyImmediate(oldPerimeter.gameObject);
            floor5.name = "Floor_05__Indoor_Sports_Hall__Level_14.40m";
            var floor6 = Group(floor5.parent, ArchiveFloorName);
            floor6.gameObject.AddComponent<JEIGeneratedObject>();
            floor6.localPosition = Vector3.up * ArchiveFloorElevation;

            var frame = FitMat("Sports_Blue_Steel", new Color(.11f, .22f, .29f));
            var glazing = LoadSportsAccessMaterial("Assets/JEI_Fitout/Room_Clear_Glazing.mat");
            BuildSportsHall(floor5, frame, glazing);
            var deck = FitMat("Archive_Slab", new Color(.49f, .48f, .44f));
            BuildSportsFloorPlate(floor6, false, deck);
            BuildRoofTerraceStairs(floor5, floor6, frame);
            UpdateArchiveWayfinding(view.floors[3], floor5);
            view.floors = view.floors.Concat(new[] { floor6 }).ToArray();
            BuildTourLift(view);
            PolishSportsHallSurfaces(floor5);
            JEITourPerformanceSetup.InstallOnTour(view);
            ApplyAfterHoursDesign(view);
            ApplyWorldTextDepth(scene);
            VerifyAfterHoursGeometry(view);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the sixth-floor archive.");
            AssetDatabase.SaveAssets();
        }
        catch
        {
            EditorSceneManager.OpenScene(ScenePath);
            throw;
        }
        Debug.Log("JEI_ARCHIVE_BUILD_SUCCESS");
    }

    static void BuildSportsHall(Transform floor, Material frame, Material glazing)
    {
        var shell = Group(floor, "Double-height glazed sports hall");
        float height = SportsClearHeight - RoofDeckThickness;
        var baseWall = FitMat("RoofGarden_Hall_Limestone", new Color(.62f, .70f, .69f));
        var panel = FitMat("RoofGarden_Hall_Acoustic_Panel", new Color(.21f, .33f, .37f));
        var lamp = SportsSurface("RoofGarden_Hall_Light_Diffuser", new Color(.95f, .98f, .94f), 1.0f);
        foreach (float z in new[] { -12.85f, 12.85f })
            BuildHallElevation(shell, new Vector3(0, 0, z), 0f, 36f, 8, height, baseWall, frame, glazing);
        foreach (float x in new[] { -17.85f, 17.85f })
            BuildHallElevation(shell, new Vector3(x, 0, 0), 90f, 25.4f, 6, height, baseWall, frame, glazing);

        var lighting = Group(shell, "Ceiling sports lighting and acoustic panels");
        foreach (float x in new[] { -10.5f, 0f, 10.5f })
        foreach (float z in new[] { -8.5f, 0f, 8.5f })
        {
            // Both stair cores and the lift remain clear at their roof penetrations.
            if (Mathf.Abs(x - JEILiftController.ShaftX) < 1f && Mathf.Abs(z) < 1f) continue;
            D(lighting, "Acoustic ceiling field", new Vector3(x, height - .035f, z),
                new Vector3(4.65f, .07f, 1.28f), panel);
            D(lighting, "Fixture housing", new Vector3(x, height - .09f, z),
                new Vector3(3.72f, .08f, .32f), frame);
            D(lighting, "Diffuse LED strip", new Vector3(x, height - .14f, z),
                new Vector3(3.48f, .035f, .27f), lamp);
            var fill = Group(lighting, "High-bay light");
            fill.localPosition = new Vector3(x, height - .26f, z);
            var light = fill.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 12.5f;
            light.intensity = 4.5f;
            light.color = new Color(.9f, .95f, 1f);
            light.shadows = LightShadows.None;
        }
    }

    static void BuildHallElevation(Transform root, Vector3 position, float yaw, float length, int bays,
        float height, Material stone, Material frame, Material glazing)
    {
        var wall = Group(root, "Sports hall window wall");
        wall.localPosition = position;
        wall.localRotation = Quaternion.Euler(0, yaw, 0);
        const float sill = 2.1f;
        const float lintel = 5.62f;
        Box(wall, "Lower ball-resistant wall", new Vector3(0, sill * .5f, 0), new Vector3(length, sill, .30f), stone);
        Box(wall, "Upper wall fascia", new Vector3(0, (lintel + height) * .5f, 0),
            new Vector3(length, height - lintel, .30f), stone);
        float module = length / bays;
        for (int i = 0; i < bays; i++)
        {
            float center = -length * .5f + (i + .5f) * module;
            var positionOnWall = new Vector3(center, (lintel + sill) * .5f, 0);
            AddOpeningGlass(wall, "High-level sports glazing", positionOnWall, new Vector3(module - .24f, lintel - sill, .06f), glazing, true);
            Box(wall, "Window jamb", new Vector3(center - module * .5f + .12f, positionOnWall.y, 0),
                new Vector3(.24f, lintel - sill, .27f), frame);
            D(wall, "Window transom", new Vector3(center, 4.43f, 0), new Vector3(module, .09f, .15f), frame);
        }
        Box(wall, "End jamb", new Vector3(length * .5f - .12f, (lintel + sill) * .5f, 0),
            new Vector3(.24f, lintel - sill, .27f), frame);
        D(wall, "Continuous sill trim", new Vector3(0, sill, 0), new Vector3(length, .12f, .37f), frame);
        D(wall, "Continuous head trim", new Vector3(0, lintel, 0), new Vector3(length, .12f, .37f), frame);
    }

    static void UpdateArchiveWayfinding(Transform floor4, Transform floor5)
    {
        var gallery = floor4.Find("03_Gallery_Seating_and_Wayfinding");
        foreach (var sign in gallery.GetComponentsInChildren<TextMesh>())
        {
            sign.text = "04 GALLERY   /   05 SPORTS";
            sign.characterSize = .027f;
            sign.gameObject.name = "Text__04 Gallery - 05 Sports";
        }
        var sports = floor5.Find("Sports terrace wayfinding");
        sports.name = "Sports hall wayfinding";
        foreach (var sign in sports.GetComponentsInChildren<TextMesh>())
        {
            sign.text = "05 SPORTS HALL   /   06 ARCHIVE";
            sign.characterSize = .024f;
            sign.gameObject.name = "Text__05 Sports Hall - 06 Archive";
        }
    }

}
