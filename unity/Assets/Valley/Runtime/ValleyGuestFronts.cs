using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Fitted finishes only. The existing doors, windows, solid walls and
    // roofs still own their collision, interaction and architectural state.
    internal sealed class ValleyGuestFronts : MonoBehaviour
    {
        internal sealed class Site
        {
            internal string label;
            internal float halfWidth,depth,door;
            internal Transform frame;
            internal LODGroup group;
            internal MeshFilter close,far,original,canopy;

            internal bool AtSkin(Vector3 centre,float reach)
            {
                var p=frame.InverseTransformPoint(centre);
                bool deck=door==0||label=="Shelter";
                if(p.y< -reach||p.y>(door==0?9.25f:3.45f)+reach||Mathf.Abs(p.x)>halfWidth+reach||
                    p.z>depth+reach||p.z< -depth-(deck?2.54f:.83f)-reach)return false;
                return Mathf.Abs(Mathf.Abs(p.x)-halfWidth)<reach||
                    Mathf.Abs(Mathf.Abs(p.z)-depth)<reach||deck&&Mathf.Abs(p.z+depth+2.12f)<reach;
            }
        }

        internal readonly List<Site> sites=new(3),stops=new(4),all=new(7);

        internal static void Install(ValleyWorld world,Transform buildings,Material material)
        {
            var meshes=Resources.LoadAll<Mesh>("HwayangGuestFronts");
            var fronts=world.gameObject.AddComponent<ValleyGuestFronts>();
            var block=new MaterialPropertyBlock();
            block.SetFloat("_Kind",81);
            Add("muljon","Muljon",0,11.2f,7.1f);
            Add("geumseong","Geumseong",2,11.6f,7.4f);
            Add("geumsadam","Geumsadam",4,11f,7.1f);

            meshes=Resources.LoadAll<Mesh>("HwayangTrailFronts");
            Add("toilet","Restroom",0,3.05f,2.4f,1.42f);
            Add("info","Information",2,4.35f,2.75f,1.79f);
            Add("store","Kiosk",4,3.7f,2.8f,1.79f);
            Add("shelter","Shelter",6,5.5f,3.25f,1.42f);

            void Add(string id,string label,int index,float halfWidth,float depth,float door=0)
            {
                var site=Array.Find(world.Map.landmarks,s=>s.id==id);
                if(site==null)return;
                var close=Array.Find(meshes,m=>m.name==$"ValleyMesh-{index}-0");
                var far=Array.Find(meshes,m=>m.name==$"ValleyMesh-{index+1}-0");
                if(!close||!far||!close.isReadable||!far.isReadable){
                    Debug.LogError($"Missing or unreadable Hwayang joinery {label}");
                    return;
                }
                var frame=new GameObject(label+" metalwork and joinery").transform;
                frame.SetParent(buildings,false);
                frame.SetPositionAndRotation(ValleyManifest.Point(site.at),ValleyManifest.Turn(site.yaw));
                MeshFilter Fit(Mesh mesh,bool detailed)
                {
                    var child=new GameObject(detailed?"Facing and joinery":"Distant fascia");
                    child.transform.SetParent(frame,false);
                    var filter=child.AddComponent<MeshFilter>();
                    filter.sharedMesh=mesh;
                    var renderer=child.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=material;
                    renderer.SetPropertyBlock(block);
                    renderer.shadowCastingMode=detailed?ShadowCastingMode.On:ShadowCastingMode.Off;
                    renderer.lightProbeUsage=LightProbeUsage.Off;
                    renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    return filter;
                }
                MeshFilter Existing(string suffix)
                {
                    var part=buildings.Find(label+suffix);
                    return part?part.GetComponent<MeshFilter>():null;
                }
                var entry=new Site{
                    label=label,frame=frame,halfWidth=halfWidth,depth=depth,door=door,
                    group=frame.gameObject.AddComponent<LODGroup>(),
                    close=Fit(close,true),far=Fit(far,false),
                    original=Existing(" street elevation"),canopy=Existing(" covered walk")
                };
                // A single extra draw per visible building. Both levels share the
                // same origin so the visible perimeter cannot jump at a cut.
                entry.group.SetLODs(new[]{
                    new LOD(door==0?.49f:.29f,new Renderer[]{entry.close.GetComponent<Renderer>()}),
                    new LOD(door==0?.115f:.068f,new Renderer[]{entry.far.GetComponent<Renderer>()})
                });
                entry.group.RecalculateBounds();
                (door==0?fronts.sites:fronts.stops).Add(entry);
                fronts.all.Add(entry);
            }
        }
    }

    internal sealed partial class ValleyMapInteractions
    {
        void CutGuestWall(ValleyFixture wall)
        {
            if(!player||!player.world.TryGetComponent<ValleyGuestFronts>(out var fronts))return;
            foreach(var site in fronts.all){
                if(!site.AtSkin(wall.transform.position,.92f))continue;
                if(WallSpan(wall,panelBoxes,out var centre,out var span,out var turn)){
                    // WallSpan turns its local Z through the plaster and
                    // X along the full wall, including the glazing jambs.
                    span+=new Vector3(.058f,.036f,1.16f);
                    TrimFront(site,new Bounds(centre,span),turn,null);
                }
                break;
            }
        }

        void CutGuestBacking(MeshFilter direct,Bounds hole,Quaternion? turn,bool windowPost=false)
        {
            if(!player||!player.world.TryGetComponent<ValleyGuestFronts>(out var fronts))return;
            foreach(var site in fronts.all){
                if(!site.AtSkin(hole.center,turn.HasValue?.68f:1.28f))continue;
                var span=hole.size;
                if(turn.HasValue&&!windowPost){
                    // Preserve the actual opening along the wall. Only extend
                    // through its trim and projecting heads, never a room away.
                    int normal=span.x<span.z?0:2;
                    span[normal]=Mathf.Max(1.26f,span[normal]);
                }
                TrimFront(site,new Bounds(hole.center,span),turn,direct,windowPost);
                break;
            }
        }

        void TrimFront(ValleyGuestFronts.Site site,Bounds hole,Quaternion? turn,MeshFilter direct,bool windowPost=false)
        {
            // A hit on an existing MeshCollider already cuts that mesh.
            // Schedule the paired LOD and original cladding on the same
            // budgeted queue, including any level currently out of view.
            void Cut(MeshFilter layer)
            {
                if(layer&&layer!=direct)pendingFinishes.Enqueue(new FinishCut(layer,hole,turn,windowPost));
            }
            Cut(site.close);
            Cut(site.far);
            Cut(site.original);
            Cut(site.canopy);
        }
    }
}
