using System;
using UnityEditor;
using UnityEngine.Rendering.Universal;

public static class JEIMissingArchiveSetup
{
    [MenuItem("Tools/JEI/Story/Configure The Missing Archive")]
    public static void Configure()
    {
        JEIArchivePrefabBuild.Create();
        foreach (string path in new[] { "Assets/JEI_TourSettings/Tour_Pipeline.asset", "Assets/JEI_TourSettings/Tour_Clear_Pipeline.asset" })
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (!pipeline) throw new InvalidOperationException("Missing tour render pipeline: " + path);
            JEITourPerformanceSetup.EnableFlashlightShadows(pipeline);
        }
        PlayerSettings.productName = "The Missing Archive";
        AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("JEI_MISSING_ARCHIVE_SETUP: additional light shadows enabled in both tour profiles.");
    }
}
