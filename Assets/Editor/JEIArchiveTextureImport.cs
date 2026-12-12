using UnityEditor;
using UnityEngine;

/// <summary>Limit GPU use while keeping each supplied photo's original aspect ratio.</summary>
public sealed class JEIArchiveTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        bool photo = assetPath.StartsWith("Assets/Resources/Art/ArchivePhotos/", System.StringComparison.Ordinal);
        bool thumbnail = assetPath.StartsWith("Assets/Resources/Art/ArchiveThumbnails/", System.StringComparison.Ordinal);
        if (!photo && !thumbnail) return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = thumbnail ? 256 : 2048;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.mipmapEnabled = false;
        importer.sRGBTexture = true;
        importer.wrapMode = TextureWrapMode.Clamp;
    }
}
