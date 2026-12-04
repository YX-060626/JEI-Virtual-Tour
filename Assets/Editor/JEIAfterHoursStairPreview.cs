using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static partial class JEIStructureBlockout
{
    static void CaptureAfterHoursStairFinishes(JEIStructureView view)
    {
        var cameraObject = new GameObject("Temporary stair finish capture camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.28f, .30f, .32f);
        camera.nearClipPlane = .045f;
        camera.farClipPlane = 38f;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

        var ground = view.floors[0];
        Vector3 closeEye = new(16.43f, 1.96f, -.92f);
        Vector3 closeTarget = new(16.94f, 1.05f, .33f);

        void Frame(Vector3 eye, Vector3 target, float fieldOfView)
        {
            camera.transform.position = ground.TransformPoint(eye);
            camera.transform.LookAt(ground.TransformPoint(target));
            camera.fieldOfView = fieldOfView;
        }

        try
        {
            Frame(new Vector3(16.04f, 3.15f, 2.91f), new Vector3(15.86f, 2.04f, -.92f), 70f);
            SaveRender(camera, $"{AfterHoursPreviewPath}/Stairwell_Overview.png", 1800, 1200);

            Frame(closeEye, closeTarget, 65f);
            SaveRender(camera, $"{AfterHoursPreviewPath}/Stair_Treads_Closeup.png", 1800, 1200);
            CaptureStairNosingInLowLight(camera);
        }
        finally { Object.DestroyImmediate(cameraObject); }
    }

    static void CaptureStairNosingInLowLight(Camera camera)
    {
        // Test the finishes with a warm handheld beam in Play Mode. The lamp
        // and exposure changes are scoped to the capture and never saved.
        var probeObject = new GameObject("Temporary stair inspection lamp");
        var probe = probeObject.AddComponent<Light>();
        probe.type = LightType.Spot;
        probe.intensity = 3.2f;
        probe.range = 8f;
        probe.spotAngle = 65f;
        probe.innerSpotAngle = 39f;
        probe.color = new Color(1f, .93f, .84f);
        probeObject.transform.SetPositionAndRotation(camera.transform.TransformPoint(new Vector3(.11f, -.12f, .04f)),
            camera.transform.rotation);

        var sun = RenderSettings.sun;
        float sunIntensity = sun ? sun.intensity : 0f;
        var ambientMode = RenderSettings.ambientMode;
        var ambient = RenderSettings.ambientLight;
        try
        {
            if (sun) sun.intensity *= .08f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.10f, .11f, .12f);
            SaveRender(camera, $"{AfterHoursPreviewPath}/Stair_Treads_Low_Light.png", 1800, 1200);
        }
        finally
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambient;
            if (sun) sun.intensity = sunIntensity;
            Object.DestroyImmediate(probeObject);
        }
    }
}
