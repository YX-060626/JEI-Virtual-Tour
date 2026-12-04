using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Independent real-time lighting circuits for each storey and the archive room.</summary>
internal sealed class JEIRestoredLighting : IDisposable
{
    readonly struct Fixture
    {
        public readonly Light Light;
        public readonly float Dark, Bright, Original;
        public readonly bool Enabled;
        public readonly UniversalAdditionalLightData Data;
        public readonly RenderingLayerMask OriginalMask;

        public Fixture(Light light, float dark, float bright, uint mask)
        {
            Light = light;
            Dark = dark;
            Bright = bright;
            Original = light.intensity;
            Enabled = light.enabled;
            Data = light.GetUniversalAdditionalLightData();
            OriginalMask = Data.renderingLayers;
            Data.renderingLayers = mask;
            Apply(0f);
        }

        public void Apply(float amount)
        {
            if (!Light) return;
            Light.intensity = Mathf.Lerp(Dark, Bright, amount);
            Light.enabled = Light.intensity > .001f;
        }

        public void RestoreOriginal()
        {
            if (!Light) return;
            Light.intensity = Original;
            Light.enabled = Enabled;
            if (Data) Data.renderingLayers = OriginalMask;
        }
    }

    sealed class FloorCircuit
    {
        public readonly List<Fixture> Lights = new();
        public readonly Dictionary<Material, WindowFinish> Windows = new();
        public Transform Root;
    }

    sealed class WindowFinish
    {
        public readonly Material Material;
        readonly Color baseColor, before, after;
        readonly bool transparent;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        public WindowFinish(Material source)
        {
            Material = new Material(source) { name = source.name + " (lighting restoration)" };
            Material.EnableKeyword("_EMISSION");
            baseColor = source.color;
            before = source.GetColor(Emission);
            transparent = source.renderQueue >= 3000;
            after = source.name.Contains("Occupied", StringComparison.Ordinal)
                ? new Color(.74f, .46f, .24f) : new Color(.56f, .38f, .22f);
            Apply(0f);
        }

        public void Apply(float amount)
        {
            Material.SetColor(Emission, Color.Lerp(before, after, amount));
            if (!transparent) return;
            Color glass = baseColor;
            glass.a = Mathf.Lerp(baseColor.a, .54f, amount);
            Material.color = glass;
        }
    }

    readonly FloorCircuit[] floors;
    readonly List<Fixture> archiveRoom = new();
    readonly List<(Renderer renderer, uint mask)> layerAssignments = new();
    readonly List<(Renderer renderer, Material material)> windowAssignments = new();
    readonly List<GameObject> generatedGroups = new();
    readonly float[] amounts;
    const uint ArchiveRoomMask = 1u << 7;

    public bool ArchiveRoomRestored { get; private set; }
    public int RestoredFloorCount { get; private set; }

    public JEIRestoredLighting(Transform[] levels)
    {
        floors = new FloorCircuit[levels.Length];
        amounts = new float[levels.Length];
        for (int i = 0; i < levels.Length; i++) BuildFloor(levels[i], i);
        // Archive display stands and papers belong to the top-floor circuit.
        foreach (var renderer in levels[^1].GetComponentsInChildren<Renderer>(true))
        {
            var point = levels[^1].InverseTransformPoint(renderer.bounds.center);
            if (Mathf.Abs(point.x) > 9f || point.z > 3f || point.z < -12.4f) continue;
            AddLayer(renderer, ArchiveRoomMask);
        }
    }

    static uint FloorMask(int index) => 1u << (index + 1);

    void BuildFloor(Transform level, int index)
    {
        var circuit = new FloorCircuit();
        floors[index] = circuit;
        uint mask = FloorMask(index);
        bool attic = index == floors.Length - 1;
        bool sportsHall = index == 4;
        var exterior = level.Find("After Hours exterior");
        foreach (var renderer in level.GetComponentsInChildren<Renderer>(true))
        {
            var material = renderer.sharedMaterial;
            if (material && IsExteriorWindow(renderer, material, level))
            {
                if (!circuit.Windows.TryGetValue(material, out var standingLight))
                {
                    standingLight = new WindowFinish(material);
                    circuit.Windows.Add(material, standingLight);
                }
                windowAssignments.Add((renderer, material));
                renderer.sharedMaterial = standingLight.Material;
            }

            Vector3 point = level.InverseTransformPoint(renderer.bounds.center);
            if (Mathf.Abs(point.x) <= 18.10f && Mathf.Abs(point.z) <= 13.05f &&
                (!exterior || !renderer.transform.IsChildOf(exterior)))
                AddLayer(renderer, mask);
        }

        foreach (var light in level.GetComponentsInChildren<Light>(true))
        {
            if (!light.isActiveAndEnabled || light.type == LightType.Directional ||
                light.name.Contains("Terminal", StringComparison.Ordinal)) continue;
            float intensity = Mathf.Min(4f, light.intensity * 1.65f);
            circuit.Lights.Add(new Fixture(light, 0f, intensity, mask));
        }

        circuit.Root = NewGroup(level, "Main Interior Lights");
        var emergency = NewGroup(level, "Emergency Lights");
        float roomHeight = sportsHall ? 4.7f : 2.64f;
        foreach (float x in new[] { -13.1f, -4.4f, 4.4f, 13.1f })
        foreach (float z in new[] { -8.8f, 8.8f })
            AddLight(circuit.Lights, circuit.Root, "Restorable room light", new Vector3(x, roomHeight, z),
                0f, 4.25f, sportsHall ? 10.5f : 8.2f, mask, new Color(1f, .93f, .84f));

        foreach (float x in new[] { -13.3f, 0f, 13.3f })
        foreach (float z in new[] { -4.4f, 4.4f })
            AddLight(circuit.Lights, emergency, "Emergency corridor light", new Vector3(x, 2.6f, z),
                1.15f, 3.4f, 8.5f, mask, new Color(.84f, .89f, 1f));

        foreach (float x in new[] { -15.7f, 15.7f })
            AddLight(circuit.Lights, circuit.Root, "Restorable stair landing light", new Vector3(x, 2.65f, 0f),
                0f, 3.5f, 5.75f, mask, new Color(.97f, .95f, .89f));

        if (!attic) return;
        var archive = NewGroup(level, "Archive room lighting circuit");
        foreach (var point in new[]
        {
            new Vector3(0f, 2.8f, -8.8f), new Vector3(-5.5f, 2.85f, -6f),
            new Vector3(5.5f, 2.85f, -6f), new Vector3(0f, 2.88f, -2.6f)
        })
            AddLight(archiveRoom, archive, "Restorable archive room light", point, 0f, 5.5f, 8.5f,
                ArchiveRoomMask, new Color(1f, .93f, .85f));
    }

    void AddLayer(Renderer renderer, uint mask)
    {
        uint original = renderer.renderingLayerMask;
        if ((original & mask) != 0) return;
        layerAssignments.Add((renderer, original));
        renderer.renderingLayerMask = original | mask;
    }

    Transform NewGroup(Transform parent, string name)
    {
        var group = new GameObject(name);
        group.transform.SetParent(parent, false);
        generatedGroups.Add(group);
        return group.transform;
    }

    static void AddLight(List<Fixture> destination, Transform group, string name, Vector3 position,
        float dark, float bright, float range, uint mask, Color color)
    {
        var source = new GameObject(name);
        source.transform.SetParent(group, false);
        source.transform.localPosition = position;
        var light = source.AddComponent<Light>();
        light.type = LightType.Point;
        light.lightmapBakeType = LightmapBakeType.Realtime;
        light.shadows = LightShadows.None;
        light.range = range;
        light.color = color;
        destination.Add(new Fixture(light, dark, bright, mask));
    }

    static bool IsExteriorWindow(Renderer renderer, Material material, Transform floor)
    {
        if (!material.HasProperty("_EmissionColor")) return false;
        string name = material.name;
        if (name is "Dark teal glazing" or "Occupied window" ||
            name.Contains("ClerestoryBlue", StringComparison.Ordinal)) return true;
        if (name != "Tinted exterior safety glazing") return false;
        Vector3 center = floor.InverseTransformPoint(renderer.bounds.center);
        return Mathf.Abs(center.x) >= 17.7f || Mathf.Abs(center.z) >= 12.7f;
    }

    public void SetArchiveRoom(float amount)
    {
        foreach (var fixture in archiveRoom) fixture.Apply(amount);
        ArchiveRoomRestored = amount >= 1f;
    }

    public void SetFloor(int index, float amount)
    {
        var floor = floors[index];
        foreach (var fixture in floor.Lights) fixture.Apply(amount);
        foreach (var window in floor.Windows.Values) window.Apply(amount);
        if (amount >= 1f && amounts[index] < 1f) RestoredFloorCount++;
        amounts[index] = amount;
    }

    public void SetAll()
    {
        SetArchiveRoom(1f);
        for (int i = floors.Length - 1; i >= 0; i--) SetFloor(i, 1f);
    }

    public void Dispose()
    {
        foreach (var finish in windowAssignments)
            if (finish.renderer) finish.renderer.sharedMaterial = finish.material;
        for (int i = layerAssignments.Count - 1; i >= 0; i--)
        {
            var item = layerAssignments[i];
            if (item.renderer) item.renderer.renderingLayerMask = item.mask;
        }
        foreach (var floor in floors)
        {
            foreach (var fixture in floor.Lights) fixture.RestoreOriginal();
            foreach (var window in floor.Windows.Values) Object.Destroy(window.Material);
        }
        foreach (var fixture in archiveRoom) fixture.RestoreOriginal();
        foreach (var generated in generatedGroups) if (generated) Object.Destroy(generated);
    }
}
