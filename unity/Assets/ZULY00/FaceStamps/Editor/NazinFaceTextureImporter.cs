using UnityEditor;
using UnityEngine;
namespace ZULY00.FaceStamps.Editor
{
    public sealed class NazinFaceTextureImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/ZULY00/FaceStamps/Resources/NazinFace/") || !assetPath.EndsWith(".png")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = true;
            t.mipmapEnabled = false;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.maxTextureSize = 512; // Original source remains 1024; raise to 1024 for close-up cutscenes.
            t.npotScale = TextureImporterNPOTScale.None;
            t.isReadable = false;
        }
    }
}
