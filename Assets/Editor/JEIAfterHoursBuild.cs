using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class JEIStructureBlockout
{
    [MenuItem("Tools/JEI/After Hours/Apply Building and Campus")]
    public static void ApplyAfterHours()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play mode before applying the building design.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Save the open scenes before applying the building design.");

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        var view = GetSixFloorTour();
        Directory.CreateDirectory("Library/JEI_InteriorBackups");
        File.Copy(ScenePath, $"Library/JEI_InteriorBackups/BeforeAfterHours_{DateTime.Now:yyyyMMdd_HHmmss_fff}.unity");
        try
        {
            ApplyAfterHoursDesign(view);
            ApplyWorldTextDepth(scene);
            VerifyAfterHoursGeometry(view);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the After Hours scene.");
            JEIMissingArchiveSetup.Configure();
            AssetDatabase.SaveAssets();
        }
        catch
        {
            EditorSceneManager.OpenScene(ScenePath);
            throw;
        }
        Debug.Log("JEI_AFTER_HOURS_APPLIED: building, archive, campus, side doors and six-floor access verified.");
    }

    static JEIStructureView GetSixFloorTour()
    {
        var view = UnityEngine.Object.FindFirstObjectByType<JEIStructureView>();
        if (!view || !view.walkPlayer || view.floors.Length != 6 || view.floors.Any(floor => !floor))
            throw new InvalidOperationException("Open the existing six-floor JEI tour.");
        return view;
    }

    static void ApplyAfterHoursDesign(JEIStructureView view)
    {
        JEIAfterHoursAttic.Apply(view);
        JEIAfterHoursExterior.Apply(view);
        JEIAfterHoursCampus.Apply(view);
        JEIAfterHoursSideDoors.Apply(view);
        JEIAfterHoursStairs.Apply(view);
    }

    static void VerifyAfterHoursGeometry(JEIStructureView view)
    {
        var archiveFloor = view.floors[5];
        if (!view.roof || view.roof.IsChildOf(archiveFloor))
            throw new InvalidOperationException("The roof must be separate from floor six for the cutaway view.");
        Physics.SyncTransforms();
        JEIAfterHoursStairFinishes.Verify(view);
        JEIAfterHoursStairWalls.Verify(view);
        VerifyStairTravel(view);
        VerifySportsAccess(view.floors[3], view.floors[4]);
        VerifySportsTerrace(view.floors[4], archiveFloor);
        JEIAfterHoursAttic.VerifyRoutes(view);
        JEIAfterHoursCampus.VerifyGeometry(view);
        JEIAfterHoursSideDoors.VerifyRoutes(view);
        VerifyExpandedLift(view);
    }
}
