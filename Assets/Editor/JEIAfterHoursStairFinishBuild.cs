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
    [MenuItem("Tools/JEI/After Hours/Apply Stair Finishes")]
    public static void ApplyStairFinishes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before applying stair finishes.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Save your open scenes first.");

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        var view = GetSixFloorTour();
        var colliders = view.floors.SelectMany(level => level.GetComponentsInChildren<Collider>(true))
            .ToDictionary(collider => collider,
                collider => (collider.transform.localToWorldMatrix, EditorJsonUtility.ToJson(collider)));
        var railings = view.floors.SelectMany(level => level.GetComponentsInChildren<MeshFilter>(true))
            .Where(filter => filter.name == "After Hours - Switchback Railings" ||
                filter.name.EndsWith("After Hours - Opening Railing", StringComparison.Ordinal))
            .ToDictionary(filter => filter, filter => (filter.sharedMesh, filter.GetComponent<MeshRenderer>().sharedMaterials));

        Directory.CreateDirectory("Library/JEI_InteriorBackups");
        File.Copy(ScenePath, $"Library/JEI_InteriorBackups/BeforeStairFinishes_{DateTime.Now:yyyyMMdd_HHmmss_fff}.unity");
        try
        {
            JEIAfterHoursStairFinishes.Apply(view);
            JEIAfterHoursStairWalls.Apply(view);
            int currentCount = view.floors.Sum(level => level.GetComponentsInChildren<Collider>(true).Length);
            if (currentCount != colliders.Count || colliders.Any(item => !item.Key ||
                item.Value.Item1 != item.Key.transform.localToWorldMatrix ||
                item.Value.Item2 != EditorJsonUtility.ToJson(item.Key)))
                throw new InvalidOperationException("The stair finishes changed the existing collision layout.");
            if (railings.Count < 14 || railings.Any(rail => !rail.Key || rail.Value.Item1 != rail.Key.sharedMesh ||
                !rail.Value.Item2.SequenceEqual(rail.Key.GetComponent<MeshRenderer>().sharedMaterials)))
                throw new InvalidOperationException("The stair finishes changed existing railing assets.");

            VerifyStairTravel(view);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the stair finishes.");
            AssetDatabase.SaveAssets();
        }
        catch
        {
            EditorSceneManager.OpenScene(ScenePath);
            throw;
        }
        Debug.Log($"JEI_STAIR_FINISHES_APPLIED: preserved {railings.Count} railing meshes and {colliders.Count} collider configurations.");
    }

    static void VerifyStairTravel(JEIStructureView view)
    {
        using var openDoors = new OpenRoomDoors();
        var probe = new GameObject("Temporary stair travel probe");
        var capsule = probe.AddComponent<CharacterController>();
        var player = view.walkPlayer.GetComponent<CharacterController>();
        capsule.height = player.height;
        capsule.center = player.center;
        capsule.radius = player.radius;
        capsule.skinWidth = player.skinWidth;
        capsule.stepOffset = player.stepOffset;
        capsule.slopeLimit = player.slopeLimit;
        var ground = view.floors[0];
        float[] landings = { 0f, 3.6f, 7.2f, 10.8f, 14.4f, 18f, 21.6f };

        void Walk(float x, float z)
        {
            Vector3 point = ground.TransformPoint(new Vector3(x, 0f, z));
            WalkTo(capsule, new Vector2(point.x, point.z));
        }

        try
        {
            foreach (int side in new[] { -1, 1 })
            {
                float passage = side * 13.30f;
                float lower = side * 16.80f;
                float upper = side * 15f;
                PlaceProbe(capsule, ground.TransformPoint(new Vector3(passage, .06f, -4.6f)));
                Walk(passage, -2.4f);
                for (int run = 0; run < landings.Length - 1; run++)
                {
                    Walk(lower, -2.4f);
                    Walk(lower, 2.4f);
                    AssertHeight(capsule, ground.position.y + landings[run] + 1.8f);
                    Walk(upper, 2.4f);
                    Walk(upper, -2.4f);
                    AssertHeight(capsule, ground.position.y + landings[run + 1]);
                    if (run != 4) Walk(passage, -2.4f);
                }
                Walk(passage, -4.6f);
                Walk(passage, -2.4f);
                for (int run = landings.Length - 2; run >= 0; run--)
                {
                    Walk(upper, -2.4f);
                    Walk(upper, 2.4f);
                    AssertHeight(capsule, ground.position.y + landings[run] + 1.8f);
                    Walk(lower, 2.4f);
                    Walk(lower, -2.4f);
                    AssertHeight(capsule, ground.position.y + landings[run]);
                    if (run != 5) Walk(passage, -2.4f);
                }
                Walk(passage, -4.6f);
            }
        }
        finally { Object.DestroyImmediate(probe); }
    }
}
