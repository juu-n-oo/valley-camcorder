using UnityEngine;
using Pose=ValleyCamcorder.ValleyGearAssets.Pose;

namespace ValleyCamcorder
{
    public sealed class ValleyResupply
    {
        const float Duration=2.4f, Radius=1.6f;
        readonly ValleyAudio sound;
        readonly ValleyEquipment gear;
        readonly Vector3 bag, range;
        readonly ValleyGearAssets.Flap[] flaps;
        readonly Transform[] pieces;
        float time, opening;
        bool active;
        public bool Busy => active && time<Duration;
        public bool Active => active;
        public float Progress => time/Duration;
        public float CrateOpen => opening;
        public Vector3 RangeCrate => range;

        public ValleyResupply(ValleyAudio sound,ValleyEquipment gear,ValleyManifest map,Transform world)
        {
            this.sound=sound;
            this.gear=gear;
            var supply=System.Array.Find(map.objects,item=>item.kind=="supply");
            bag=new Vector3(supply.matrix[12],supply.matrix[13],-supply.matrix[14]);
            var crate=gear.Assets.Data.crate;
            range=ValleyGearAssets.Point(crate.at);
            flaps=crate.sides;
            var pivot=new GameObject("Target range carton flaps").transform;
            pivot.SetParent(world,true);
            pivot.position=range;
            pieces=new Transform[flaps.Length];
            for(int i=0;i<pieces.Length;i++)
            {
                pieces[i]=gear.Assets.NewPart(flaps[i].mesh,pivot,"Paperboard flap",true);
                new Pose(flaps[i].at).Apply(pieces[i]);
            }
        }

        internal readonly System.Collections.Generic.List<Vector3> caches=new();
        internal void Distribute(ValleyPlayer.FieldRoute layout,Transform world){
            var source=System.Array.Find(Object.FindObjectsByType<ValleyFixture>(FindObjectsInactive.Include),f=>f.kind=="supply");
            if(!source){Debug.LogError("FIELD missing bag");return;}
            int grounded=0;
            for(int i=0;i<layout.bags.Length;i+=3){
                Vector3 p=ValleyPlayer.FieldRoute.Point(layout.bags,i);
                if(!Physics.Raycast(p+Vector3.up*.55f,Vector3.down,out var hit,1.15f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.93f)continue;
                p=hit.point;grounded++;
                bool near=false;
                foreach(var other in caches)if(Mathf.Abs(other.y-p.y)<2&&(other-p).sqrMagnitude<100){near=true;break;}
                if(near||Physics.CheckBox(p+Vector3.up*.34f,new Vector3(.6f,.24f,.34f),Quaternion.identity,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                var copy=Object.Instantiate(source,p,Quaternion.identity,world);
                copy.name="Field resupply "+caches.Count;
                copy.gameObject.SetActive(true);
                caches.Add(p);
            }
            Debug.Log($"FIELD supply {grounded} of {layout.bags.Length/3} aligned, {caches.Count} free");
        }
        public bool Near(Vector3 at,bool inRange)
        {
            if(!inRange)foreach(var pos in caches){
                var d=pos-at;
                if(Mathf.Abs(d.y)<.65f&&d.x*d.x+d.z*d.z<=Radius*Radius&&
                    !Physics.Linecast(at+Vector3.up*.75f,pos+Vector3.up*.65f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return true;
            }
            var offset=at-(inRange ? range : bag);
            return Mathf.Abs(offset.y)<.65f && offset.x*offset.x+offset.z*offset.z<=Radius*Radius;
        }

        public void Advance(float dt,bool valid,bool freshPress,bool held,bool inRange)
        {
            if(!valid || !held) Cancel();
            else if(freshPress && !active && !gear.Busy)
            {
                active=true;
                time=0;
                sound.Search(inRange ? "crate" : "duffel");
            }
            if(Busy)
            {
                time=Mathf.Min(Duration,time+dt);
                if(time>=Duration) gear.Replenish();
            }
            var target=inRange && Busy ? 1 : 0;
            opening=Mathf.MoveTowards(opening,target,dt/(target>0 ? .61f : .43f));
            for(int i=0;i<pieces.Length;i++)
            {
                var flap=flaps[i];
                var pose=new Pose(flap.at);
                var blend=Mathf.SmoothStep(0,1,i<2 ? Mathf.InverseLerp(0,.65f,opening) : Mathf.InverseLerp(.37f,1,opening));
                pieces[i].localRotation=pose.turn*Quaternion.Euler(flap.angle*Mathf.Rad2Deg*blend,0,0);
            }
        }

        public void Cancel()
        {
            if(active) sound.Search(null);
            active=false;
            time=0;
        }
    }
}
