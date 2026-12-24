using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleyResupply
    {
        internal const int Slot=16;
        // Keep authored supply points dormant. Only placed bags are playable.
        internal static readonly bool BagsEnabled=false;
        internal const float Lifetime=120, Cooldown=180;
        readonly ValleyPlayer player;
        readonly Transform root;
        ValleyFixture template;
        internal sealed class Drop {
            internal GameObject model;
            internal ValleyPlayer.Wallet account;
            internal bool rabbit,solo;
            internal float until;
            internal Vector3 point;
        }
        readonly System.Collections.Generic.List<Drop> deployed=new();
        Drop nearby,opened;
        internal int Count {get{Prune();return deployed.Count;}}
        internal string Result{get;private set;}
        internal void ClearField(){
            Cancel();
            foreach(var drop in deployed)if(drop.model)Object.Destroy(drop.model);
            deployed.Clear();nearby=null;
            player.bagSelected=false;
        }
        void Prune(){
            for(int i=deployed.Count-1;i>=0;i--){
                var d=deployed[i];
                if(d.model&&Time.time<d.until)continue;
                if(d.model)Object.Destroy(d.model);
                deployed.RemoveAt(i);
                if(opened==d)Cancel();
                if(nearby==d)nearby=null;
            }
        }
        internal int Seconds(ValleyPlayer.Wallet owner){
            Prune();
            foreach(var d in deployed)if(d.account==owner)return Mathf.CeilToInt(d.until-Time.time);
            return 0;
        }
        internal static int CooldownSeconds(ValleyPlayer.Wallet owner)
            => Mathf.Max(0,Mathf.CeilToInt(owner.nextDuffel-Time.time));
        internal bool Place(ValleyCharacterDemo npc=null){
            var account=npc?npc.wallet:player.account;
            if(account==null||CooldownSeconds(account)>0||Seconds(account)>0||!player.Teams)return false;
            if(npc?!npc.carriesBag:System.Array.IndexOf(player.gadgets,Slot)<0)return false;
            if(!template)template=System.Array.Find(Object.FindObjectsByType<ValleyFixture>(FindObjectsInactive.Include),f=>f.kind=="supply");
            if(!template)return false;
            var p=npc?npc.Position:player.transform.position;
            var forward=Vector3.ProjectOnPlane(npc?npc.transform.forward:player.view.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.5f)forward=Vector3.forward;
            for(int i=0;i<5;i++){
                var dir=Quaternion.Euler(0,((i+1)/2)*(i%2==0?27:-27),0)*forward;
                var facing=Quaternion.LookRotation(dir);
                if(!Physics.Raycast(p+dir*1.13f+Vector3.up*.82f,Vector3.down,out var hit,1.36f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.88f)continue;
                var at=hit.point;
                if(Mathf.Abs(at.y-p.y)>.45f||player.world.Map.RiverAbove(at+Vector3.up*.08f)||
                   Physics.Linecast(p+Vector3.up*.62f,at+Vector3.up*.33f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                   Physics.CheckBox(at+Vector3.up*.33f,new Vector3(.51f,.22f,.29f),facing,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(deployed.Exists(x=>(x.point-at).sqrMagnitude<1.4f))continue;
                var copy=Object.Instantiate(template,at,facing,root);
                copy.name="Deployed supply duffel";
                foreach(var c in copy.GetComponentsInChildren<Collider>(true))c.enabled=false;
                copy.enabled=false;
                copy.gameObject.SetActive(true);
                var d=new Drop{model=copy.gameObject,account=account,point=at,until=Time.time+Lifetime,
                    rabbit=npc?npc.Rabbit:player.StrategicView.HomeRabbit,solo=!npc&&player.StrategicView.Solo};
                deployed.Add(d);account.drops++;
                account.nextDuffel=Time.time+Cooldown;
                Object.Destroy(copy.gameObject,Lifetime);
                sound.DuffelDrop(at);
                return true;
            }
            return false;
        }
        internal Drop Find(Vector3 at,float reach=Radius){
            Prune();
            Drop best=null;float range=reach*reach;
            foreach(var d in deployed){
                var offset=d.point-at;
                if(Mathf.Abs(offset.y)>.65f||offset.sqrMagnitude>=range||
                   Physics.Linecast(at+Vector3.up*.73f,d.point+Vector3.up*.32f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                range=offset.sqrMagnitude;best=d;
            }
            return best;
        }
        internal void Credit(Drop d,ValleyCharacterDemo user=null){
            var beneficiary=user?user.wallet:player.account;
            if(d.account==beneficiary||d.solo||!user&&player.StrategicView.Solo)return;
            if(d.rabbit==(user?user.Rabbit:player.StrategicView.HomeRabbit))
                player.Award(d.account,d.rabbit,ValleyPlayer.Credit.Supply);
        }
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

        public ValleyResupply(ValleyPlayer player,ValleyAudio sound,ValleyEquipment gear,ValleyManifest map,Transform world)
        {
            gate=System.Array.Find(map.landmarks,s=>s.id=="gate");
            this.player=player;root=world;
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
            nearby=Find(at);
            if(nearby!=null)return true;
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
            if(!valid||!held||nearby==null||active&&opened!=nearby)Cancel();
            else if(freshPress && !active && !gear.Busy)
            {
                active=true;opened=nearby;Result=null;
                time=0;
                sound.Search("duffel");
            }
            if(Busy)
            {
                time=Mathf.Min(Duration,time+dt);
                if(time>=Duration){
                    int changed=gear.SupplyLoadout();
                    Result=changed>0?"RESUPPLIED  "+changed+" WEAPONS":"AMMO FULL";
                    if(changed>0)Credit(opened);
                }
            }
        }

        public void Cancel()
        {
            if(active) sound.Search(null);
            active=false;opened=null;
            time=0;
        }
    }
}
