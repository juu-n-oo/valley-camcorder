using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed partial class ValleyForest
    {
        // Assets are exported by blender/woodland.py. Re-use the bark object's
        // transform for the upper shoots. Never associate them by load order.
        const int Spray=Approach+Variants, Habits=Horizon-Trunk;
        const int HerbsBase=8+Habits;
        readonly Mesh[] woodland=new Mesh[HerbsBase+3];
        static readonly bool gradeMats=!CrownFlag("--simple-herbs");
        static readonly bool herbEye=!CrownFlag("--no-herb-frustum");
        bool herbVariety;
        readonly List<Matrix4x4> fernFill=new(384),dryFill=new(512),moistFill=new(512);
        bool thicket;
        Material herb;
        static readonly bool plainCover=CrownFlag("--original-brush");
        static readonly bool inspectCover=CrownFlag("--check-woodland");
        readonly List<Matrix4x4>[] coppice=new List<Matrix4x4>[6];
        readonly List<Matrix4x4> plume=new(512),rosette=new(512);
        int rejected,reseated,pioneers,patches,tooClose;
        float worstSeat;

        bool LoadWoodland()
        {
            if(plainCover)return false;
            foreach(var mesh in Resources.LoadAll<Mesh>("HwayangWoodland"))
            {
                var split=mesh.name.Split('-');
                if(split.Length!=3||!int.TryParse(split[1],out int id)||id<0||id>=woodland.Length||
                   split[2]!="0"||mesh.vertexCount<3||woodland[id])continue;
                woodland[id]=mesh;
            }
            herbVariety=gradeMats&&woodland[HerbsBase]&&woodland[HerbsBase+1]&&woodland[HerbsBase+2];
            for(int i=0;i<HerbsBase;i++)
                if(!woodland[i]){Debug.LogWarning($"Woodland part {i} missing. Preserving original ground cover.");return false;}
            FieldStartup.FinishScenery("groundcover",woodland);
            for(int i=0;i<coppice.Length;i++)coppice[i]=new(512);
            return true;
        }

        static Vector2Int FloorCell(Vector3 point,float size)=>new(Mathf.FloorToInt(point.x/size),Mathf.FloorToInt(point.z/size));

        static void AddToStand(Dictionary<Vector2Int,List<Matrix4x4>> groups,Matrix4x4 frame)
        {
            var cell=FloorCell(frame.GetColumn(3),18);
            if(!groups.TryGetValue(cell,out var plants))groups.Add(cell,plants=new(24));
            plants.Add(frame);
        }

        bool SoilAt(Transform land,Vector3 p,out RaycastHit soil)
        {
            // Do not seek the next surface below a roof, bridge, road or boulder.
            // The first hit must itself belong to the graded terrain.
            if(!Physics.Raycast(p+Vector3.up*6,Vector3.down,out soil,13,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)||!soil.transform.IsChildOf(land)||soil.normal.y<.56f||
                world.Map.RiverAbove(soil.point)||world.Map.riffles!=null&&world.Map.riffles.Clear(soil.point)||
                world.InClearing(soil.point))return false;
            return true;
        }

        Matrix4x4 BushFrame(in RaycastHit soil,float width,float height,float yaw)
        {
            // Gravity keeps the leading cane upright. The root fan partially
            // follows the slope and begins underground, also on the downhill edge.
            var up=Vector3.Slerp(Vector3.up,soil.normal,.31f);
            var turn=Quaternion.FromToRotation(Vector3.up,up)*Quaternion.Euler(0,yaw,0);
            float seat=.011f+(1-soil.normal.y)*.089f*width;
            var foot=soil.point-Vector3.up*seat;
            var frame=Matrix4x4.TRS(foot+up*height*.5f,turn,new Vector3(width,height,width*.83f));
            if(inspectCover)
            {
                var basePoint=frame.MultiplyPoint3x4(Vector3.down*.52f);
                worstSeat=Mathf.Max(worstSeat,Vector3.Dot(basePoint-soil.point,soil.normal));
            }
            return frame;
        }

        // One immutable spatial index after the river, paths and courtyards
        // have been carved. Do not raycast or create meshes while the camera moves.
        void SeatWoodland(Transform terrain,Dictionary<Vector2Int,List<Matrix4x4>> grass)
        {
            double start=Time.realtimeSinceStartupAsDouble;
            var shrubs=new Dictionary<Vector2Int,List<Matrix4x4>>();
            var rootCells=new HashSet<Vector2Int>();
            foreach(var tile in shrubTiles)
            foreach(var old in tile)
            {
                Vector3 centre=old.GetColumn(3);
                if(!SoilAt(terrain,centre,out var soil)){rejected++;continue;}
                float width=Mathf.Clamp(old.GetColumn(0).magnitude,.48f,1.85f);
                float height=Mathf.Clamp(old.GetColumn(1).magnitude,.36f,1.65f);
                var cell=FloorCell(centre,.64f);
                if(!rootCells.Add(cell)){tooClose++;continue;}
                float yaw=Mathf.Repeat(centre.x*97.43f+centre.z*193.28f,360);
                AddToStand(shrubs,BushFrame(soil,width,height,yaw));
                reseated++;
            }
            shrubBounds.Clear();
            shrubTiles.Clear();
            var samples=new HashSet<Vector2Int>();
            var seed=new System.Random(24529);
            float Roll()=>(float)seed.NextDouble();
            foreach(var tree in world.Map.forestTrees)
            {
                if(world.InSite(tree)||ValleyMeasuredRelief.InChannel(world.ExtendedChannel,tree))continue;
                // Clusters straddle tree boundaries rather than forming rings.
                // Dry patches retain litter, hollows add thicker groups of herbs.
                float theta=Roll()*Mathf.PI*2;
                for(int s=0;s<7;s++)
                {
                    theta+=2.399963f;
                    float r=.57f+Mathf.Sqrt(Roll())*(s<3?2.34f:5.24f);
                    var p=new Vector3(tree.x+r*Mathf.Cos(theta),tree.y,-tree.z+r*Mathf.Sin(theta));
                    if(!samples.Add(FloorCell(p,1.51f)))continue;
                    float density=Mathf.PerlinNoise(67.3f+p.x*.122f,131.7f+p.z*.122f);
                    if(density<.34f&&Roll()>.20f)continue;
                    if(!SoilAt(terrain,p,out var soil)){rejected++;continue;}
                    float vitality=Mathf.Clamp01((density-.18f)*1.24f+(.95f-soil.normal.y)*.39f);
                    float phase=Roll()*Mathf.PI*2;
                    // Independent from the original seed sequence. Low plants on
                    // the far side of a clump must seat on soil in their own right.
                    if(herbVariety&&vitality>.21f){
                        float f=Mathf.Repeat(p.x*13.773f+p.z*38.417f,1);
                        float turn=phase+2.76f;
                        float radius=.63f+.705f*f;
                        var anchor=p+new Vector3(Mathf.Cos(turn)*radius,0,Mathf.Sin(turn)*radius);
                        if(SoilAt(terrain,anchor,out var outer)){
                            float q=.77f+.51f*vitality;
                            var angle=Quaternion.FromToRotation(Vector3.up,outer.normal)*Quaternion.Euler(0,phase*Mathf.Rad2Deg,0);
                            AddToStand(grass,Matrix4x4.TRS(outer.point-Vector3.up*.006f,angle,new Vector3(q,(.63f+.39f*f)*q,q)));
                            patches++;
                        }
                    }
                    if(Roll()<.09f+.17f*vitality&&rootCells.Add(FloorCell(p,.64f)))
                    {
                        float h=(.38f+Roll()*.74f)*(.82f+.58f*vitality);
                        AddToStand(shrubs,BushFrame(soil,h*(.72f+Roll()*.77f),h,phase*Mathf.Rad2Deg));
                        pioneers++;
                    }
                    int clump=1+Mathf.FloorToInt(vitality*3.6f+Roll());
                    for(int q=0;q<clump;q++)
                    {
                        var v=soil;
                        phase+=2.39f;
                        if(q>0)
                        {
                            float spread=.16f+Roll()*.85f;
                            var pt=soil.point+new Vector3(Mathf.Cos(phase)*spread,0,Mathf.Sin(phase)*spread);
                            if(!SoilAt(terrain,pt,out v))continue;
                        }
                        var spin=Quaternion.FromToRotation(Vector3.up,v.normal)*Quaternion.Euler(0,phase*Mathf.Rad2Deg,0);
                        float size=(.59f+Roll()*.94f)*(.68f+.65f*vitality);
                        var frame=Matrix4x4.TRS(v.point-Vector3.up*.003f,spin,
                            new Vector3(size,size*(.76f+Roll()*.53f),size));
                        AddToStand(grass,frame);
                        patches++;
                    }
                }
            }
            foreach(var stand in shrubs.Values)
            {
                var b=new Bounds(stand[0].GetColumn(3),Vector3.zero);
                for(int j=1;j<stand.Count;j++)b.Encapsulate((Vector3)stand[j].GetColumn(3));
                b.Expand(4.4f);
                shrubTiles.Add(stand.ToArray());shrubBounds.Add(b);
            }
            Debug.Log($"WOODLAND planted={pioneers} reseated={reseated} tufts={patches} " +
                $"unsuitable={rejected} overlapping={tooClose} cells={shrubs.Count} " +
                $"maxLiftMm={(inspectCover?worstSeat*1000:-1):F2} setupMs={(Time.realtimeSinceStartupAsDouble-start)*1000:F1}");
        }

        static void Batch(RenderParams pass,Mesh mesh,List<Matrix4x4> frames)
        {
            for(int start=0;start<frames.Count;start+=1023)
                Graphics.RenderMeshInstanced(pass,mesh,0,frames,Mathf.Min(1023,frames.Count-start),start);
        }

        void Herbs(RenderParams pass,bool same)
        {
            if(!same)
            {
                plume.Clear();rosette.Clear();
                fernFill.Clear();dryFill.Clear();moistFill.Clear();
                float coverage=Mathf.Clamp(.45f+(DetailFactor-.69f)*1.55f,.45f,1);
                foreach(var m in visibleTufts)
                {
                    float phase=Mathf.Repeat(m.m03*33.731f+m.m23*19.29f,1);
                    if(phase>coverage)continue;
                    float pocket=Mathf.Repeat(m.m23*16.71f-m.m03*13.81f,1);
                    if(!herbVariety){(pocket<.36f?plume:rosette).Add(m);continue;}
                    // Stable colonies, independent of camera and time. Use the
                    // channel elevation and grouping as biases, not a survey of
                    // actual soil water. Replace rather than overlay each tuft.
                    var damp=Mathf.Clamp01(.46f+.81f*(Mathf.PerlinNoise(51.58f+m.m03*.145f,116.87f+m.m23*.145f)-.5f)
                        -.009f*Mathf.Clamp(m.m13-2,-5,24));
                    if(pocket<.122f+damp*.257f)fernFill.Add(m);
                    else if(pocket<.276f+damp*.34f)plume.Add(m);
                    else if(pocket>.865f)rosette.Add(m);
                    else if(phase<damp*coverage)moistFill.Add(m);
                    else dryFill.Add(m);
                }
            }
            pass.material=herb;
            Batch(pass,woodland[6],plume);
            Batch(pass,woodland[7],rosette);
            if(herbVariety){
                Batch(pass,woodland[HerbsBase],fernFill);
                Batch(pass,woodland[HerbsBase+1],dryFill);
                Batch(pass,woodland[HerbsBase+2],moistFill);
            }
        }

        void Hedges(Camera camera,Vector3 eye,int sets,bool same,float near,float far)
        {
            float close=13*DetailFactor,medium=21*DetailFactor;
            if(!same)
            {
                foreach(var list in coppice)list.Clear();
                float coverage=Mathf.Clamp(.63f+(DetailFactor-.69f)*1.1f,.63f,1);
                for(int entry=0;entry<sets;entry++)
                {
                    int i=groveRing?nearbyShrubs[entry]:entry;
                    var b=shrubBounds[i];
                    if(b.SqrDistance(eye)>far*far||!GeometryUtility.TestPlanesAABB(planes,b))continue;
                    foreach(var item in shrubTiles[i])
                    {
                        Vector3 pt=item.GetColumn(3);
                        float d=(pt-eye).sqrMagnitude;
                        if(d>far*far||Mathf.Repeat(pt.x*37.694f+pt.z*51.887f,1)>coverage)continue;
                        // Padding covers a whole shrub, camera bob, and reuse between frames.
                        bool inside=true;
                        for(int plane=0;plane<6;plane++)
                            if(planes[plane].GetDistanceToPoint(pt)< -2.2f){inside=false;break;}
                        if(!inside)continue;
                        int habit=Mathf.Min(2,(int)(Mathf.Repeat(pt.x*9.71f+pt.z*5.73f,1)*3));
                        var bent=!groundLoad.Empty&&d<23*23?groundLoad.Press(item,true):item;
                        if(d<(medium+.1f)*(medium+.1f))coppice[habit].Add(bent);
                        if(d>(close-.1f)*(close-.1f))coppice[habit+3].Add(bent);
                    }
                }
            }
            drawProperties.SetVector("_CanopyEye",eye);
            drawProperties.SetVector("_CanopyDistances",new Vector4(close,medium,near,far));
            for(int tier=0;tier<2;tier++)
            {
                drawProperties.SetFloat("_CanopyFade",4+tier);
                var pass=new RenderParams(shrubLeaves)
                {
                    camera=camera,receiveShadows=true,matProps=drawProperties,
                    shadowCastingMode=tier==0&&DetailFactor>=1?ShadowCastingMode.On:ShadowCastingMode.Off,
                    worldBounds=new Bounds(eye,Vector3.one*(tier==0?medium*2+5:far*2+5))
                };
                for(int k=tier*3;k<tier*3+3;k++)Batch(pass,woodland[k],coppice[k]);
            }
            if(inspectCover&&camera==Camera.main&&Time.frameCount%120==0)
                Debug.Log($"WOODLAND VIEW near={coppice[0].Count+coppice[1].Count+coppice[2].Count} " +
                    $"middle={coppice[3].Count+coppice[4].Count+coppice[5].Count} fern={plume.Count} litter={rosette.Count} fan={fernFill.Count} edge={dryFill.Count} hollow={moistFill.Count}");
        }
    }
}
