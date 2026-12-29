using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyQuarter
    {
        // Shared by the undercroft and the vehicles stored in it. Empty
        // slots identify utility bays where a tube would cross a ramp.
        Texture2D garageField;
        readonly Vector4[] lamps=new Vector4[7*15];
        bool ReadDeckLighting()
        {
            var asset=Resources.Load<TextAsset>("Block/Garage");
            if(!asset)return false;
            using var r=new BinaryReader(new MemoryStream(asset.bytes,false));
            if(new string(r.ReadChars(4))!="B1LT")return false;
            int w=r.ReadInt32(),h=r.ReadInt32();
            if(w!=512||h!=640||r.BaseStream.Length!=12+16*lamps.Length+w*h*4)return false;
            int wired=0;
            for(int k=0;k<lamps.Length;k++){
                var point=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                float on=r.ReadSingle();
                if(point.sqrMagnitude>40000||on<0||on>1)return false;
                if(on>.5f)wired++;
                lamps[k]=new Vector4(point.x,point.y,point.z,on);
            }
            garageField=new Texture2D(w,h,TextureFormat.RGBA32,true,true){
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,
                anisoLevel=4,name="B1 contacts and irradiance"};
            // B1LT contains level zero only. LoadRawTextureData requires the
            // entire mip chain on trilinear textures. Fill level zero and
            // let Apply generate the remaining levels on this target.
            var pixels=r.ReadBytes(w*h*4);
            if(pixels.Length!=w*h*4)return false;
            garageField.SetPixelData(pixels,0);
            garageField.Apply(true,true);
            Debug.Log($"DECK lights={wired}/{lamps.Length} contacts={w}x{h}");
            return wired>0;
        }
        void BindDeck(Material m)
        {
            m.SetVector("_DeckOrigin",transform.position);
            m.SetVectorArray("_DeckTubes",lamps);
            m.SetTexture("_DeckField",garageField);
        }
    }
}
