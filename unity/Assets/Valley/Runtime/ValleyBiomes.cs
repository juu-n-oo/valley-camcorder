using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyRiffles
    {
        // X, plan north (Unity Z), river half-width, in metres.
        internal Vector3[][] Strands=>routes;
    }

    public sealed partial class ValleyForest
    {
        // Material weights come from the actual planted trees, ground clumps
        // and bank alignment, not a repeating tile or patches sewn onto the map.
        // They describe long-term growth: felling one trunk does not instantly
        // remove the litter and accumulated moisture it sheltered.
        const int AtlasSize=1024;
        const float Spacing=1.75f, West=-920, South=-1024;
        static readonly int Biome=Shader.PropertyToID("_ValleyBiome");
        static readonly int BiomeGrid=Shader.PropertyToID("_ValleyBiomeGrid");
        Texture2D soilAtlas;

        void SurveyBiomes()
        {
            if(soilAtlas||CrownFlag("--plain-floor"))return;
            var start=Time.realtimeSinceStartupAsDouble;
            var atlas=new Texture2D(AtlasSize,AtlasSize,TextureFormat.RGBA32,true,true){
                name="Valley floor | litter, low cover, shoreline and root zone",
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=2};
            var map=atlas.GetPixelData<Color32>(0);
            const int last=AtlasSize-1;
            for(int i=0;i<map.Length;i++)map[i]=default;
            int stamped=0;
            void Habitat(float x,float z,float radius,int channel)
            {
                x=(x-West)/Spacing-.5f;z=(z-South)/Spacing-.5f;
                float r=radius/Spacing;
                if(x+r<0||x-r>last||z+r<0||z-r>last)return;
                stamped++;
                float inv=1/(r*r);
                int left=Mathf.Max(0,Mathf.CeilToInt(x-r)),right=Mathf.Min(last,Mathf.FloorToInt(x+r));
                int bottom=Mathf.Max(0,Mathf.CeilToInt(z-r)),top=Mathf.Min(last,Mathf.FloorToInt(z+r));
                for(int j=bottom;j<=top;j++){
                    float row=1-(j-z)*(j-z)*inv;
                    int line=j*AtlasSize;
                    for(int k=left;k<=right;k++){
                        float amount=row-(k-x)*(k-x)*inv;
                        if(amount<=0)continue;
                        var c=map[line+k];
                        float bell=amount*amount;
                        if(channel==0){
                            c.r=(byte)(c.r+(255-c.r)*(.80f*bell));
                            c.a=(byte)Mathf.Max(c.a,255*bell*bell*bell*bell);
                        }
                        else if(channel==1)c.g=(byte)(c.g+(255-c.g)*(.74f*bell));
                        else c.b=(byte)Mathf.Max(c.b,255*amount*(2-amount));
                        map[line+k]=c;
                    }
                }
            }
            foreach(var t in recipe)
                Habitat(t.x,-t.z,Mathf.Clamp(2.4f+t.width*t.height*.42f,3.3f,9.8f),0);
            foreach(var tile in shrubTiles)
                foreach(var shrub in tile)Habitat(shrub.m03,shrub.m23,3.45f,1);
            foreach(var belt in grassTiles)
                foreach(var tuft in belt.instances)Habitat(tuft.m03,tuft.m23,2.4f,1);
            var banks=world.Map.river;
            if(banks!=null)foreach(var b in banks){
                // Other reaches of the old survey have been superseded.
                if(world.Map.riffles!=null&&(-b.z>330||b.z>195&&b.z<650))continue;
                Habitat((b.left+b.right)*.5f,-b.z,.5f*(b.right-b.left)+12,2);
            }
            var reaches=world.Map.riffles?.Strands;
            if(reaches!=null)foreach(var path in reaches)if(path!=null)
                for(int j=0;j<path.Length;j+=3)Habitat(path[j].x,path[j].y,path[j].z+12,2);
            if(world.ExtendedChannel!=null)
                for(int i=1;i<world.ExtendedChannel.Length;i++){
                    var a=world.ExtendedChannel[i-1];var b=world.ExtendedChannel[i];
                    int n=Mathf.CeilToInt(Vector4.Distance(a,b)/5);
                    for(int k=0;k<n;k++){
                        var p=Vector4.Lerp(a,b,k/(float)n);Habitat(p.x,p.z,p.w+12,2);
                    }
                }
            atlas.Apply(true,true);
            soilAtlas=atlas;
            Shader.SetGlobalVector(BiomeGrid,new Vector4(West,South,1/(Spacing*AtlasSize),1));
            Shader.SetGlobalTexture(Biome,atlas);
            Debug.Log($"FOREST biomes stamps={stamped} cell={Spacing} side={AtlasSize} startupMs={(Time.realtimeSinceStartupAsDouble-start)*1000:F3}");
        }
        void ReleaseBiomes()
        {
            if(!soilAtlas)return;
            if(Shader.GetGlobalTexture(Biome)==soilAtlas){
                Shader.SetGlobalVector(BiomeGrid,Vector4.zero);
                Shader.SetGlobalTexture(Biome,Texture2D.blackTexture);
            }
            Destroy(soilAtlas);
        }
    }
}
