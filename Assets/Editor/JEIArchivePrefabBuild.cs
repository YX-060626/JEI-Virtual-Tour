using System;
using UnityEditor;
using UnityEngine;

/// <summary>Creates the shared lightweight paper prop for all story archives.</summary>
public static class JEIArchivePrefabBuild
{
    const string Folder = "Assets/Resources/MissingArchive";
    const string Prefab = Folder + "/ArchivePaperStack.prefab";

    public static void Create()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "MissingArchive");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefab)) return;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("The archive prefab requires URP Lit.");
        var paper = Material(shader, "Archive Paper", new Color(.90f, .87f, .78f), true);
        var ink = Material(shader, "Archive Ink", new Color(.24f, .24f, .22f), false);
        var photo = Material(shader, "Archive Thumbnail", new Color(.39f, .43f, .42f), false);
        var root = new GameObject("ArchivePaperStack");
        try
        {
            for (int page = 0; page < 5; page++)
            {
                float offset = (page % 2 == 0 ? 1 : -1) * .002f;
                var sheet = Part(root.transform, "Archive sheet", new Vector3(offset, .0025f + page * .005f, -offset),
                    new Vector3(.210f, .005f, .297f), paper);
                sheet.localRotation = Quaternion.Euler(0f, (page - 2) * .7f, 0f);
            }
            Part(root.transform, "Archive cover label", new Vector3(-.025f, .0255f, .092f), new Vector3(.135f, .001f, .010f), ink);
            Part(root.transform, "Archive cover line", new Vector3(-.035f, .0255f, .070f), new Vector3(.115f, .001f, .004f), ink);
            Part(root.transform, "Archive photograph thumbnail", new Vector3(.025f, .0255f, -.025f), new Vector3(.105f, .001f, .078f), photo);
            if (!PrefabUtility.SaveAsPrefabAsset(root, Prefab)) throw new InvalidOperationException("Could not save the archive paper prefab.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static Material Material(Shader shader, string name, Color color, bool emissive)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(shader) { name = name, color = color };
        material.SetFloat("_Smoothness", .14f);
        if (emissive)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.black);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Transform Part(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = size;
        UnityEngine.Object.DestroyImmediate(item.GetComponent<Collider>());
        item.GetComponent<MeshRenderer>().sharedMaterial = material;
        return item.transform;
    }
}
