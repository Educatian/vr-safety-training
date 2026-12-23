using UnityEditor;
using UnityEngine;

namespace Jobsite.Editor
{
    // Packed surface maps hold data, not colour: linear, tiling, mipmapped. Only the maps seen large and close keep 1024 px.
    public sealed class SurfaceImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/_Game/Resources/Surfaces/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            var big = assetPath.Contains("Concrete.") || assetPath.Contains("Timber") || assetPath.Contains("Paint") || assetPath.Contains("Rust") || assetPath.Contains("Soil");
            ti.maxTextureSize = big ? 1024 : 512;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = true;
            ti.compressionQuality = 70;
        }
    }
}
