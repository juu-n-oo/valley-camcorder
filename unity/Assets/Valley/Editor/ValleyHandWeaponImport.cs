using UnityEditor;
using UnityEngine;
namespace ValleyCamcorder.Editor
{
    sealed class ValleyHandWeaponImport : AssetPostprocessor
    {
        bool HandAsset=>assetPath.StartsWith("Assets/Valley/Resources/HandWeapons/");
        void OnPreprocessModel(){
            if(!HandAsset)return;
            var model=(ModelImporter)assetImporter;
            model.importAnimation=false;model.addCollider=false;
            model.importCameras=false;model.importLights=false;
            model.materialImportMode=ModelImporterMaterialImportMode.None;
            model.isReadable=false;
            model.meshCompression=ModelImporterMeshCompression.Off;
        }
        void OnPreprocessTexture(){
            if(!HandAsset)return;
            var map=(TextureImporter)assetImporter;
            map.anisoLevel=8;map.maxTextureSize=4096;
            if(assetPath.EndsWith("_normal.jpg"))map.textureType=TextureImporterType.NormalMap;
            if(assetPath.EndsWith("_rm.jpg")){
                map.sRGBTexture=false;map.alphaSource=TextureImporterAlphaSource.FromInput;
            }
        }
        void OnPostprocessTexture(Texture2D map){
            if(!HandAsset||!assetPath.EndsWith("_rm.jpg"))return;
            var data=map.GetPixels32();
            for(int i=0;i<data.Length;i++){
                var c=data[i];
                data[i]=new Color32(c.b,c.r,0,(byte)(255-c.g));
            }
            map.SetPixels32(data);map.Apply(true,false);
        }
    }
}
