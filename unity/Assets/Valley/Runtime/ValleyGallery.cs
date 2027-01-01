using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyQuarter
    {
        // One Blender export, one instanced surface and one closed stair
        // mesh. Reuse the transform of every real opening. None of the
        // pickets is replaced with a solid collision wall.
        Mesh galleryFooting;
        bool PrepareGallerySteps(Dictionary<string,Mesh> library){
            Mesh drawing=null;
            foreach(var m in Resources.LoadAll<Mesh>("Block/GalleryStep")){
                if(m.name=="ValleyMesh-0-0")drawing=m;
                if(m.name=="ValleyMesh-1-0")galleryFooting=m;
            }
            if(!drawing||!galleryFooting)return false;
            int id=library.Count;
            while(library.ContainsKey("ValleyMesh-"+id+"-0"))id++;
            library.Add("ValleyMesh-"+id+"-0",drawing);
            var result=new List<Entry>(Sheet.geometry);
            foreach(var e in Sheet.geometry)if(e.kind=="Balustrade"&&e.bank=="metal"){
                result.Add(new Entry{id=id,at=e.at,yaw=e.yaw,tilt=e.tilt,size=e.size,
                    bank="metal",kind="GalleryStep",style=95,limit=83});
            }
            Debug.Log($"GALLERY STEPS {result.Count-Sheet.geometry.Length}");
            Sheet.geometry=result.ToArray();
            return true;
        }
    }

    // The sill origin is shared with block_storeys.hallway. The walk line
    // on the inside of the steps is separate from the flag at that floor.
    internal static class ValleyGallery
    {
        internal const float Span=6.88f,Height=.48f,Setback=.074f;
        internal static Vector3 Edge(ValleyTower.Address a,int f,int side)=>
            a.World(new Vector3(side*Span,0,a.depth*.5f-Setback),f);
        internal static Vector3 Stand(ValleyTower.Address a,int f,int side)=>
            Edge(a,f,side)+Vector3.up*Height-a.turn*Vector3.forward*.445f;
        internal static bool Locate(Vector3 feet,out ValleyTower.Address a,out int f,out int side){
            a=null;f=side=0;
            if(!ValleyBlock.Active||!ValleyTower.TryLocate(feet,out int n,out f,out var room)||
                room!="Gallery"||f<2)return false;
            a=ValleyTower.Find(n);
            if(a?.layout!="gallery")return false;
            var local=a.inv*(feet-a.zero);
            side=local.x>0?1:-1;
            float y=local.y-(f-a.first)*a.rise;
            float z=a.depth*.5f-Setback-local.z;
            return Mathf.Abs(local.x-side*Span)<.91f&&z>.07f&&z<1.31f&&y>.06f&&y<Height+.13f;
        }
        internal static bool Braced(Vector3 feet,Vector3 facing){
            if(!Locate(feet,out var a,out int floor,out int side))return false;
            var local=a.inv*(feet-Edge(a,floor,side));
            return Mathf.Abs(local.y-Height)<.08f&&local.z>-.75f&&Mathf.Abs(local.x)<.69f&&
                Vector3.Dot(facing,a.turn*Vector3.forward)>.67f;
        }
        internal static Vector3 RunIn(ValleyTower.Address a,int f,int side)=>
            Edge(a,f,side)-a.turn*Vector3.forward*1.69f;
    }

    public sealed partial class ValleyStrategicView
    {
        bool FreeWatch(ValleyCharacterDemo soldier,Vector3 point){
            var self=Member(soldier);
            foreach(var m in members){
                if(m.index>Rules.Players||m.dead||m.removed||m==self)continue;
                if(m.lookoutChosen&&m.lookoutUntil>roundTime&&(m.lookout-point).sqrMagnitude<1||
                    Alive(m.index)&&(Where(m.index)-point).sqrMagnitude<.64f)return false;
            }
            return true;
        }
        // A defender can still cover a captured post from this step. No
        // away-team positions are revealed. Observe only open approaches.
        bool DefendGallery(ValleyCharacterDemo unit,BattleMember m,BattlePost flag,out Vector3 step){
            step=default;
            if(!unit.Sharpshooter||m.duty!=BattleDuty.Defend||flag.level.room!="Gallery"||
                flag.level.floor<2||!unit.MayClimb||(unit.Position-flag.point).sqrMagnitude>15*15||
                !ValleyTower.TryLocate(unit.Position,out int n,out int f,out _)||
                n!=flag.level.building||f!=flag.level.floor)return false;
            var a=ValleyTower.Find(n);
            var forward=a.turn*Vector3.forward;
            step=ValleyGallery.Stand(a,f,-1);
            if(!EligiblePost(flag,step)||!FreeWatch(unit,step))return false;
            unit.watchArea=step+forward*36;
            m.duty=BattleDuty.Sniper;
            return true;
        }

        bool GallerySight(ValleyCharacterDemo unit,Vector3 area,out Vector3 perch){
            perch=default;
            if(!haveLevels||!unit.MayClimb||!ValleyBlock.Active)return false;
            Vector3 at=unit.Position;
            bool inside=ValleyTower.TryLocate(at,out int n,out int current,out _);
            float best=float.PositiveInfinity;
            foreach(var a in ValleyTower.All){
                if(a.layout!="gallery"||!BuildingOpen(a.number)||inside&&a.number!=n)continue;
                var entrance=a.Node(a.gate,1);
                if(!inside&&(entrance-at).sqrMagnitude>29*29)continue;
                Vector3 front=a.turn*Vector3.forward;
                if(Vector3.Dot(area-entrance,front)<17)continue;
                int low=inside&&current>=2?current:2;
                int top=inside&&current>=2?current:Mathf.Min(a.top,5);
                for(int f=low;f<=top;f++){
                    for(int sign=-1;sign<=1;sign+=2){
                        var p=ValleyGallery.Stand(a,f,sign);
                        var line=area-p;
                        if(line.sqrMagnitude>136*136||Vector3.Dot(line.normalized,front)<.73f)continue;
                        float cost=(at-p).magnitude+line.magnitude*.12f;
                        if(cost>=best||!unit.LookoutSight(p,area)||!FreeWatch(unit,p))continue;
                        best=cost;perch=p;
                    }
                }
            }
            return !float.IsPositiveInfinity(best);
        }
    }
}
