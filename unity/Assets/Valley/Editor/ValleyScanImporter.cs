using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;

namespace ValleyCamcorder.Editor
{
    [ScriptedImporter(1,"valleyscan")]
    public sealed class ValleyScanImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            using var input=new BinaryReader(File.OpenRead(context.assetPath),Encoding.ASCII);
            if(Encoding.ASCII.GetString(input.ReadBytes(4))!="VSC1")throw new InvalidDataException(context.assetPath);
            int n=input.ReadInt32(),count=input.ReadInt32();
            if(n<256||n>4096||!Mathf.IsPowerOfTwo(n)||count!=ValleyFieldMatter.Layout.Length||
                input.BaseStream.Length!=12L+count*(16+8L*n*n))throw new InvalidDataException("Field scan layout or byte count");
            var library=ScriptableObject.CreateInstance<ValleyFieldMatter>();
            // DXT5 supports filtered colour and linear alpha. Keep normals and
            // material channels linear all the way through mip generation.
            var format=TextureFormat.DXT5;
            Texture2DArray Stack(string label,bool linear)=>new Texture2DArray(n,n,count,format,true,linear){
                name=label,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=5};
            library.surface=Stack("Ground colour and relief",false);
            library.detail=Stack("Normal XY, occlusion, roughness",true);
            void Supply(Texture2DArray stack,int index,bool linear){
                var temp=new Texture2D(n,n,TextureFormat.RGBA32,true,linear);
                try{
                    temp.SetPixelData(input.ReadBytes(n*n*4),0);
                    temp.Apply(true,false);
                    EditorUtility.CompressTexture(temp,format,75);
                    if(temp.format!=format||temp.mipmapCount!=stack.mipmapCount)
                        throw new InvalidDataException("Incomplete mip chain on "+stack.name);
                    for(int level=0;level<stack.mipmapCount;level++)
                        stack.SetPixelData(temp.GetPixelData<byte>(level),level,index);
                }finally{DestroyImmediate(temp);}
            }
            for(int layer=0;layer<count;layer++){
                var id=Encoding.ASCII.GetString(input.ReadBytes(16)).TrimEnd('\0');
                if(id!=ValleyFieldMatter.Layout[layer])throw new InvalidDataException("Incorrect material slot "+id);
                Supply(library.surface,layer,false);
                Supply(library.detail,layer,true);
            }
            library.surface.Apply(false,true);library.detail.Apply(false,true);
            context.AddObjectToAsset("scans",library);
            context.AddObjectToAsset("pigment",library.surface);
            context.AddObjectToAsset("micro",library.detail);
            context.SetMainObject(library);
        }
    }
}
