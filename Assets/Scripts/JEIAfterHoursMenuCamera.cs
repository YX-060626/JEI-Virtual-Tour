using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Renders the real scene from a separate camera while the player browses the main menu.</summary>
sealed class JEIAfterHoursMenuCamera
{
    static readonly Color NightSky = new(.055f, .084f, .136f);
    readonly Camera camera;
    readonly AudioListener audioListener;
    readonly Vector3 focus;
    readonly float framing;
    Lighting originalLighting;
    float elapsed;

    public Camera Camera => camera;
    public bool IsActive => camera && camera.enabled;

    public JEIAfterHoursMenuCamera(JEIStructureView view, Camera source)
    {
        var gameObject = new GameObject("After Hours Menu Camera");
        gameObject.SetActive(false);
        gameObject.transform.SetParent(view.transform.parent, false);
        camera = gameObject.AddComponent<Camera>();
        camera.CopyFrom(source);
        camera.enabled = false;
        camera.orthographic = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = NightSky;
        camera.nearClipPlane = .35f;
        camera.farClipPlane = 170f;
        camera.fieldOfView = 38f;
        camera.allowMSAA = false;
        camera.targetTexture = null;
        camera.rect = new Rect(0f, 0f, 1f, 1f);
        var cameraData = camera.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = false;
        cameraData.antialiasing = AntialiasingMode.None;
        audioListener = gameObject.AddComponent<AudioListener>();
        audioListener.enabled = false;
        gameObject.SetActive(true);

        var floors = view.floors;
        if (floors.Length > 0 && floors[0] && floors[^1])
        {
            var ground = floors[0].position;
            float height = floors[^1].position.y - ground.y;
            focus = ground + Vector3.up * (height * .5f + 3.8f);
            framing = Mathf.Max(54, height * 2.45f);
        }
        else
        {
            focus = view.target ? view.target.position : Vector3.up * 10f;
            framing = 54f;
        }
        TickTransform();
    }

    public void SetActive(bool active)
    {
        if (IsActive == active) return;
        if (active)
        {
            originalLighting = new Lighting(RenderSettings.sun);
            originalLighting.ApplyNight();

            elapsed = 0f;
            TickTransform();
        }
        else
        {
            originalLighting.Restore();
        }
        camera.enabled = active;
        audioListener.enabled = active;
    }

    public void Tick(float delta)
    {
        if (!IsActive) return;
        elapsed += delta;
        TickTransform();
    }

    void TickTransform()
    {
        // Keep the main entrance and the hip roof in view during the slow exterior sweep.
        float sway = Mathf.Sin(elapsed * .085f);
        float yaw = -18f + sway * 4f;
        var rotation = Quaternion.Euler(15.5f + sway * 1.25f, yaw, 0f);
        float distance = framing + 1.7f * Mathf.Cos(elapsed * .065f);
        camera.transform.SetPositionAndRotation(focus + rotation * Vector3.back * distance, rotation);
    }

    public void Destroy()
    {
        SetActive(false);
        if (camera) Object.Destroy(camera.gameObject);
    }

    readonly struct Lighting
    {
        readonly AmbientMode ambientMode;
        readonly Color ambient, fogColor, sunColor;
        readonly float sunIntensity, fogStart, fogEnd;
        readonly FogMode fogMode;
        readonly bool fog;
        readonly Quaternion sunRotation;
        readonly Light sun;

        public Lighting(Light sceneSun)
        {
            sun = sceneSun;
            ambientMode = RenderSettings.ambientMode;
            ambient = RenderSettings.ambientLight;
            fog = RenderSettings.fog;
            fogMode = RenderSettings.fogMode;
            fogColor = RenderSettings.fogColor;
            fogStart = RenderSettings.fogStartDistance;
            fogEnd = RenderSettings.fogEndDistance;
            sunColor = sun ? sun.color : Color.white;
            sunIntensity = sun ? sun.intensity : 1f;
            sunRotation = sun ? sun.transform.rotation : Quaternion.identity;
        }

        public void ApplyNight()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.26f, .32f, .45f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = NightSky;
            RenderSettings.fogStartDistance = 44f;
            RenderSettings.fogEndDistance = 140f;
            if (!sun) return;

            sun.color = new Color(.73f, .81f, 1f);
            sun.intensity = .72f;
            sun.transform.rotation = Quaternion.Euler(26f, -30f, 0f);
        }

        public void Restore()
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = fog;
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            if (!sun) return;

            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.transform.rotation = sunRotation;
        }
    }
}
