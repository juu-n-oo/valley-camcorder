using UnityEngine;

namespace ValleyCamcorder
{
    // Match the layer indices in FieldMatter.hlsl and the Blender source.
    public sealed class ValleyFieldMatter : ScriptableObject
    {
        public static readonly string[] Layout={"shingle","leaves","needles","pine","oak","granite"};
        public Texture2DArray surface,detail;

        internal static void Install(){
            Shader.SetGlobalFloat("_FieldScans",0);
            if(!SystemInfo.supports2DArrayTextures||BattleRules.Has("--no-field-scans"))return;
            var library=Resources.Load<ValleyFieldMatter>("FieldMatter");
            if(library&&library.surface&&library.detail&&library.surface.depth==Layout.Length
                &&library.detail.depth==Layout.Length&&library.surface.width==library.detail.width){
                Shader.SetGlobalTexture("_FieldColourHeight",library.surface);
                Shader.SetGlobalTexture("_FieldNormalAR",library.detail);
                Shader.SetGlobalFloat("_FieldScans",1);
                Debug.Log($"FIELD MATTER layers={library.surface.depth} extent={library.surface.width} format={library.detail.format} mips={library.surface.mipmapCount}");
            }else Debug.LogWarning("Field scans unavailable, keeping local ground cover and bark.");
        }
    }
}
