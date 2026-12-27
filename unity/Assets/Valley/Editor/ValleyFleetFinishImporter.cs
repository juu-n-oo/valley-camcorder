using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ValleyCamcorder.Editor
{
    // Keep the original pack as the single source of both geometry and paint.
    // Bake the mip chains once so late reinforcements need no JPEG decoder.
    [ScriptedImporter(1, "valleyfinish")]
    public sealed class ValleyFleetFinishImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            var index = new TextAsset(File.ReadAllText(context.assetPath));
            context.AddObjectToAsset("index", index);
            context.SetMainObject(index);
            foreach (var id in File.ReadAllLines(context.assetPath))
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                var source = "Assets/Valley/Resources/Fleet/" + id + ".bytes";
                context.DependsOnSourceAsset(source);
                using var reader = new BinaryReader(File.OpenRead(source));
                int size = reader.ReadInt32();
                if (size < 1 || size > reader.BaseStream.Length - 4) throw new InvalidDataException(source);
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, true, false);
                if (!tex.LoadImage(reader.ReadBytes(size))) throw new InvalidDataException(source);
                tex.name = id;
                tex.anisoLevel = 4;
                EditorUtility.CompressTexture(tex, TextureFormat.BC7, TextureCompressionQuality.Normal);
                tex.Apply(false, true);
                context.AddObjectToAsset(id, tex);
            }
        }
    }
}
