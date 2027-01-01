using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ValleyCamcorder.Editor
{
    // The original phone scan starts with its length-prefixed colour image.
    // Like the vehicle finishes, keep the full resolution, bake the mip chain
    // and ship GPU blocks so the first descent doesn't run a JPEG decoder.
    [ScriptedImporter(1, "valleyhandset")]
    public sealed class ValleyHandsetImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            string pack = File.ReadAllText(context.assetPath).Trim();
            if (Path.GetFileName(pack) != pack || !pack.EndsWith(".bytes"))
                throw new InvalidDataException(context.assetPath);
            string source = context.assetPath[..(context.assetPath.LastIndexOf('/') + 1)] + pack;
            context.DependsOnSourceAsset(source);
            using var reader = new BinaryReader(File.OpenRead(source));
            int size = reader.ReadInt32();
            if (size <= 0 || size > reader.BaseStream.Length - 4)
                throw new InvalidDataException(source);
            var coat = new Texture2D(2, 2, TextureFormat.RGB24, true, false);
            if (!coat.LoadImage(reader.ReadBytes(size)))
                throw new InvalidDataException(source);
            coat.name = Path.GetFileNameWithoutExtension(context.assetPath);
            coat.filterMode = FilterMode.Bilinear;
            EditorUtility.CompressTexture(coat, TextureFormat.BC7, TextureCompressionQuality.Best);
            coat.Apply(false, true);
            context.AddObjectToAsset("coat", coat);
            context.SetMainObject(coat);
        }
    }
}
