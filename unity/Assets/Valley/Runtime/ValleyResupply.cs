using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleyResupply
    {
        internal static readonly bool BagsEnabled=false;
        const float Duration=2.4f, Radius=1.6f;
        readonly ValleyAudio sound;
        readonly ValleyEquipment gear;
        readonly Vector3 bag;
        readonly ValleyManifest.Landmark gate;
        float time;
        bool active;
        public bool Busy => active && time<Duration;
        public bool Active => active;
        public float Progress => time/Duration;

        public ValleyResupply(ValleyAudio sound,ValleyEquipment gear,ValleyManifest map,Transform world)
        {
            gate=System.Array.Find(map.landmarks,s=>s.id=="gate");
            this.sound=sound;
            this.gear=gear;
            if(!BagsEnabled)return;
            var supply=System.Array.Find(map.objects,item=>item.kind=="supply");
            bag=new Vector3(supply.matrix[12],supply.matrix[13],-supply.matrix[14]);
        }

        internal readonly System.Collections.Generic.List<Vector3> caches=new();
        internal void Distribute(ValleyPlayer.FieldRoute layout,Transform world){
            if(!BagsEnabled)return;
            var source=System.Array.Find(Object.FindObjectsByType<ValleyFixture>(FindObjectsInactive.Include),f=>f.kind=="supply");
            if(!source){Debug.LogError("FIELD missing bag");return;}
            int grounded=0;
            var anchors=new System.Collections.Generic.List<Vector3>();
            for(int i=0;i<layout.bags.Length;i+=3){
                Vector3 p=ValleyPlayer.FieldRoute.Point(layout.bags,i);
                if(!Physics.Raycast(p+Vector3.up*.55f,Vector3.down,out var hit,1.15f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.93f)continue;
                p=hit.point;grounded++;
                bool near=false;
                foreach(var other in anchors)if(Mathf.Abs(other.y-p.y)<2&&(other-p).sqrMagnitude<100){near=true;break;}
                if(near||Physics.CheckBox(p+Vector3.up*.34f,new Vector3(.6f,.24f,.34f),Quaternion.identity,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                var anchor=p;
                // The midpoint of the gate deck is the main pedestrian entrance.
                if(gate!=null&&(p-ValleyManifest.Point(gate.at)).sqrMagnitude<.25f){
                    var side=p+ValleyManifest.Turn(gate.yaw)*new Vector3(2.12f,0,0);
                    if(!Physics.Raycast(side+Vector3.up*.45f,Vector3.down,out var support,.95f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||support.normal.y<.93f)continue;
                    p=support.point;
                }
                // Some candidates are centred on a stair landing. Keep the bag accessible
                // along the outside wall, leaving the walking line between flights clear.
                Quaternion facing=Quaternion.identity;
                for(int j=0;j+17<layout.steps.Length/3;j+=18){
                    var first=layout.Tread(j);
                    var last=layout.Tread(j+17);
                    var end=Mathf.Abs(first.y-p.y)<.3f?first:last;
                    if(Mathf.Abs(end.y-p.y)>.3f)continue;
                    var outward=Vector3.ProjectOnPlane(first-last,Vector3.up).normalized;
                    if(end==last)outward=-outward;
                    var gap=p-end;
                    if(Vector3.Dot(gap,outward)<.75f||gap.sqrMagnitude>2.6f||
                        Mathf.Abs(Vector3.Dot(gap,Vector3.Cross(Vector3.up,outward)))>.36f)continue;
                    var edge=p+outward*.68f;
                    if(Physics.Raycast(edge+Vector3.up*.25f,Vector3.down,out var floor,.32f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&Mathf.Abs(floor.point.y-p.y)<.04f){
                        p=floor.point;
                        facing=Quaternion.LookRotation(outward);
                    }
                    break;
                }
                if(Physics.CheckBox(p+Vector3.up*.34f,new Vector3(.6f,.24f,.34f),facing,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                var copy=Object.Instantiate(source,p,facing,world);
                copy.name="Field resupply "+caches.Count;
                copy.gameObject.SetActive(true);
                anchors.Add(anchor);
                caches.Add(p);
            }
            Debug.Log($"FIELD supply {grounded} of {layout.bags.Length/3} aligned, {caches.Count} free");
        }
        public bool Near(Vector3 at,bool inRange)
        {
            if(!BagsEnabled)return false;
            foreach(var pos in caches){
                var d=pos-at;
                if(Mathf.Abs(d.y)<.65f&&d.x*d.x+d.z*d.z<=Radius*Radius&&
                    !Physics.Linecast(at+Vector3.up*.75f,pos+Vector3.up*.65f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return true;
            }
            var offset=at-bag;
            return Mathf.Abs(offset.y)<.65f && offset.x*offset.x+offset.z*offset.z<=Radius*Radius;
        }

        public void Advance(float dt,bool valid,bool freshPress,bool held,bool inRange)
        {
            if(!BagsEnabled || !valid || !held) Cancel();
            else if(freshPress && !active && !gear.Busy)
            {
                active=true;
                time=0;
                sound.Search("duffel");
            }
            if(Busy)
            {
                time=Mathf.Min(Duration,time+dt);
                if(time>=Duration) gear.Replenish();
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
