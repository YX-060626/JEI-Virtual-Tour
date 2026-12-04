using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Fills the four original ground-floor side thresholds without changing the shell.</summary>
public static class JEIAfterHoursSideDoors
{
    public const string GroupName = "After Hours side doors";
    const string PlanPath = "Assets/JEI_Blockout/Floor01_Plan.json";
    const string AssetsFolder = "Assets/JEI_AfterHours/SideDoors";
    const float LeafBottom = .042f;
    const float LeafTop = 2.365f;
    const float SashWidth = .066f;
    const float SashDepth = .052f;
    const float OutsideWalkPoint = 2.20f;

    public static void Apply(JEIStructureView view)
    {
        var floor = view.floors[0];
        var doors = FindOriginalSideOpenings(floor);
        var previous = floor.Find(GroupName);
        if (previous)
        {
            if (!previous.GetComponent<JEIGeneratedObject>())
                throw new InvalidOperationException("Cannot replace an unmarked side door group.");
            Object.DestroyImmediate(previous.gameObject);
        }

        if (!AssetDatabase.IsValidFolder("Assets/JEI_AfterHours"))
            AssetDatabase.CreateFolder("Assets", "JEI_AfterHours");
        if (!AssetDatabase.IsValidFolder(AssetsFolder))
            AssetDatabase.CreateFolder("Assets/JEI_AfterHours", "SideDoors");

        var frame = MaterialFor("Matte black sash", new Color(.047f, .056f, .062f), .31f);
        var pull = MaterialFor("Pull handle graphite", new Color(.095f, .111f, .120f), .46f);
        var glass = MaterialFor("Blue-grey clear glass", new Color(.54f, .73f, .78f, .17f), .68f);
        ConfigureTransparentGlass(glass);

        var root = Group(floor, GroupName);
        root.gameObject.AddComponent<JEIGeneratedObject>();
        Physics.SyncTransforms();
        foreach (var opening in doors)
        {
            var portal = Group(root, opening.Name);
            portal.localPosition = opening.Center;
            // The portal's +Z always points outside, so both elevations swing outward.
            portal.localRotation = Quaternion.Euler(0f, Mathf.Sign(opening.Center.x) * 90f, 0f);
            BuildLeaf(portal, opening.Width, frame, glass, pull);
        }
        Physics.SyncTransforms();
    }

    static List<Opening> FindOriginalSideOpenings(Transform floor)
    {
        var planAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(PlanPath);
        if (!floor || !planAsset) throw new InvalidOperationException("Ground-floor side door plan is missing.");
        var plan = JsonUtility.FromJson<JEIStructureBlockout.Plan>(planAsset.text);

        // Door steps are located from the original runtime shell as well as the plan.
        // This keeps the build from putting a leaf in a filled or moved wall opening.
        var walls = floor.Find("02_Walls__0.30m_external__0.20m_internal");
        if (!walls) throw new InvalidOperationException("The ground-floor wall groups are missing.");
        var thresholds = new List<Vector3>();
        foreach (var part in walls.GetComponentsInChildren<Transform>())
            if (part.name.StartsWith("Open door__clear_", StringComparison.Ordinal))
                thresholds.Add(floor.InverseTransformPoint(part.position));

        var result = new List<Opening>();
        foreach (var wall in plan.walls)
        {
            if (!wall.external || wall.axis != "V") continue;
            foreach (var opening in wall.openings)
            {
                if (opening.kind != "door") continue;
                var centre = new Vector3(wall.at, 0f, opening.at);
                if (!thresholds.Exists(position => Mathf.Abs(position.x - centre.x) < .015f &&
                    Mathf.Abs(position.z - centre.z) < .015f))
                    throw new InvalidOperationException("Missing original side threshold at " + centre);
                string elevation = wall.at > 0f ? "East" : "West";
                string corridor = opening.at > 0f ? "north" : "south";
                result.Add(new Opening(elevation + " " + corridor + " glass exit", centre, opening.width));
            }
        }
        if (result.Count != 4) throw new InvalidOperationException("Expected four ground-floor side thresholds.");
        return result;
    }

    static void BuildLeaf(Transform portal, float openingWidth, Material frame, Material glass, Material pull)
    {
        const float inset = .045f;
        const float swingAngle = -92f;
        float width = openingWidth - 2f * inset;
        float halfWidth = width * .5f;
        float middleY = (LeafTop + LeafBottom) * .5f;
        float height = LeafTop - LeafBottom;
        var hinge = Group(portal, "Side glass door hinge");
        hinge.localPosition = new Vector3(-halfWidth, 0f, .018f);
        var collision = hinge.gameObject.AddComponent<BoxCollider>();
        collision.center = new Vector3(halfWidth, middleY, 0f);
        collision.size = new Vector3(width, height, SashDepth);

        // A single pane sits inside a slim, four-sided powder-coated sash.
        foreach (float x in new[] { SashWidth * .5f, width - SashWidth * .5f })
            Part(hinge, "Vertical black sash", new Vector3(x, middleY, 0f),
                new Vector3(SashWidth, height, SashDepth), frame);
        foreach (float y in new[] { LeafBottom + SashWidth * .5f, LeafTop - SashWidth * .5f })
            Part(hinge, "Horizontal black sash", new Vector3(halfWidth, y, 0f),
                new Vector3(width - 2f * SashWidth, SashWidth, SashDepth), frame);
        var pane = Part(hinge, "Single clear tempered pane", new Vector3(halfWidth, middleY, 0f),
            new Vector3(width - 2f * SashWidth + .012f, height - 2f * SashWidth + .012f, .014f), glass);
        var renderer = pane.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        const float handleHeight = 1.05f;
        float handleX = width - .13f;
        foreach (int side in new[] { -1, 1 })
        {
            Part(hinge, "Slim vertical pull", new Vector3(handleX, handleHeight, side * .088f),
                new Vector3(.025f, .34f, .026f), pull);
            foreach (float y in new[] { handleHeight - .13f, handleHeight + .13f })
                Part(hinge, "Pull standoff", new Vector3(handleX, y, side * .052f),
                    new Vector3(.034f, .037f, .067f), pull);
        }
        foreach (float y in new[] { .28f, 1.21f, 2.09f })
            Part(hinge, "Black barrel hinge", new Vector3(.012f, y, .021f),
                new Vector3(.036f, .042f, .036f), pull, PrimitiveType.Cylinder);

        var door = portal.gameObject.AddComponent<JEIRoomDoor>();
        door.Configure(hinge, new Collider[] { collision },
            hinge.localPosition + new Vector3(handleX, handleHeight, 0f), swingAngle);
    }

    public static void VerifyRoutes(JEIStructureView view)
    {
        var floor = view.floors[0];
        var root = floor.Find(GroupName);
        var openings = FindOriginalSideOpenings(floor);
        if (!root || root.GetComponentsInChildren<JEIRoomDoor>().Length != openings.Count)
            throw new InvalidOperationException("Each side threshold needs exactly one interactive leaf.");

        var probe = new GameObject("Temporary side door collision probe");
        var capsule = probe.AddComponent<CharacterController>();
        var player = view.walkPlayer.GetComponent<CharacterController>();
        capsule.height = player.height;
        capsule.radius = player.radius;
        capsule.center = player.center;
        capsule.skinWidth = player.skinWidth;
        capsule.slopeLimit = player.slopeLimit;
        capsule.stepOffset = player.stepOffset;
        capsule.minMoveDistance = 0f;
        capsule.enabled = false;

        try
        {
            foreach (var opening in openings)
            {
                var portal = root.Find(opening.Name);
                var leaf = portal ? portal.GetComponent<JEIRoomDoor>() : null;
                if (!leaf || leaf.IsSliding)
                    throw new InvalidOperationException("Missing hinged side leaf for " + opening.Name);

                leaf.SetOpenImmediate(false);
                try
                {
                    Physics.SyncTransforms();
                    if (!Physics.Raycast(portal.TransformPoint(new Vector3(0f, 1.18f, -.87f)),
                            portal.forward, out var hit, 1.10f, Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore) || !hit.transform.IsChildOf(portal))
                        throw new InvalidOperationException("Closed leaf lacks solid pane collision at " + portal.name);
                    VerifySwing(leaf, true);

                    probe.transform.position = portal.TransformPoint(new Vector3(0f, .02f, -.90f));
                    capsule.enabled = true;
                    Physics.SyncTransforms();
                    Walk(capsule, portal, OutsideWalkPoint);
                    Walk(capsule, portal, -.90f);
                    capsule.enabled = false;
                    VerifySwing(leaf, false);
                }
                finally
                {
                    capsule.enabled = false;
                    leaf.SetOpenImmediate(false);
                    Physics.SyncTransforms();
                }
            }
        }
        finally { Object.DestroyImmediate(probe); }
    }

    static void VerifySwing(JEIRoomDoor leaf, bool opening)
    {
        if (!leaf.TryToggle()) throw new InvalidOperationException("Side door cannot begin swinging at " + leaf.name);
        for (int tick = 0; tick < 40 && leaf.IsMoving && !leaf.IsBlocked; tick++)
            leaf.AdvanceMotion(.05f);
        if (leaf.IsMoving || leaf.IsBlocked || leaf.IsOpen != opening)
            throw new InvalidOperationException("Side door swing is obstructed at " + leaf.name);
        Physics.SyncTransforms();
    }

    static void Walk(CharacterController capsule, Transform portal, float destination)
    {
        for (int i = 0; i < 110; i++)
        {
            Vector3 position = portal.InverseTransformPoint(capsule.transform.position);
            float delta = destination - position.z;
            if (Mathf.Abs(delta) < .045f)
            {
                if (!capsule.isGrounded || position.y < -.39f || position.y > .11f)
                    throw new InvalidOperationException("Side doorway lacks a supported landing at " + portal.name);
                return;
            }
            capsule.Move(portal.forward * Mathf.Clamp(delta, -.043f, .043f) + Vector3.down * .025f);
        }
        throw new InvalidOperationException("Side doorway route is blocked at " + portal.name);
    }

    static Material MaterialFor(string name, Color color, float smoothness)
    {
        string path = AssetsFolder + "/" + name.Replace(' ', '_') + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    static void ConfigureTransparentGlass(Material glass)
    {
        glass.SetOverrideTag("RenderType", "Transparent");
        glass.SetFloat("_Surface", 1f);
        glass.SetFloat("_Blend", 0f);
        glass.SetFloat("_BlendModePreserveSpecular", 0f);
        glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        glass.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_ZWrite", 0f);
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        glass.SetShaderPassEnabled("DepthOnly", false);
        glass.SetShaderPassEnabled("ShadowCaster", false);
        glass.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(glass);
    }

    static Transform Group(Transform parent, string name)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    static GameObject Part(Transform parent, string name, Vector3 centre, Vector3 size, Material material,
        PrimitiveType shape = PrimitiveType.Cube)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = centre;
        part.transform.localScale = size;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        return part;
    }

    readonly struct Opening
    {
        public readonly string Name;
        public readonly Vector3 Center;
        public readonly float Width;

        public Opening(string name, Vector3 centre, float width)
        {
            Name = name;
            Center = centre;
            Width = width;
        }
    }
}
