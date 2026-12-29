using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleyResupply
    {
        internal const int Slot=16,AidSlot=17;
        internal static bool IsFieldItem(int id)=>id==Slot||id==AidSlot;
        // Keep authored supply points dormant. Only placed bags are playable.
        internal static readonly bool BagsEnabled=false;
        internal const float Lifetime=120, Cooldown=180;
        readonly ValleyPlayer player;
        readonly Transform root;
        ValleyFixture template;
        internal sealed class Drop {
            internal GameObject model;
            internal ValleyPlayer.Wallet account;
            internal bool rabbit,solo,aid,inFlight;
            internal int team=-1;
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
        internal int Seconds(ValleyPlayer.Wallet owner,bool aid=false){
            Prune();
            foreach(var d in deployed)if(d.account==owner&&d.aid==aid)return Mathf.CeilToInt(d.until-Time.time);
            return 0;
        }
        internal static int CooldownSeconds(ValleyPlayer.Wallet owner,bool aid=false)
            => Mathf.Max(0,Mathf.CeilToInt((aid?owner.nextAid:owner.nextDuffel)-Time.time));
        internal bool Place(ValleyCharacterDemo npc=null,bool aid=false,ValleyHouseArmor vehicle=null){
            var account=npc?npc.wallet:player.account;
            if(account==null||!player.Teams||Seconds(account,aid)>0)return false;
            var field=player.StrategicView;
            int team=field.TeamOf(npc);
            bool managed=field.Managed;
            if(managed&&(!field.MatchLive||field.Rules.mode==BattleKind.TotalWar&&!field.SupportAvailable(team,false)))return false;
            if(vehicle){if(!vehicle.support||!vehicle.CargoReady(aid))return false;}
            else if(CooldownSeconds(account,aid)>0)return false;
            if(!vehicle&&(npc?!(aid?npc.carriesAid:npc.carriesBag):System.Array.IndexOf(player.gadgets,aid?AidSlot:Slot)<0))return false;
            if(!aid&&!template)template=System.Array.Find(Object.FindObjectsByType<ValleyFixture>(FindObjectsInactive.Include),f=>f.kind=="supply");
            if(!aid&&!template)return false;
            var p=npc?npc.Position:player.transform.position;
            if(field.SupplyCut(p))return false;
            var forward=Vector3.ProjectOnPlane(npc?npc.transform.forward:player.view.transform.forward,Vector3.up).normalized;
            if(vehicle){
                forward=-vehicle.transform.forward;
                p=vehicle.transform.position+forward*(2.12f*vehicle.SizeFactor);
            }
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
                GameObject model;
                if(aid)model=AidModel(at,facing);
                else{
                    var copy=Object.Instantiate(template,at,facing,root);
                    copy.name="Deployed supply duffel";
                    foreach(var c in copy.GetComponentsInChildren<Collider>(true))c.enabled=false;
                    copy.enabled=false;
                    model=copy.gameObject;
                    model.SetActive(true);
                }
                var d=new Drop{model=model,aid=aid,account=account,point=at,until=Time.time+(vehicle?180:Lifetime),
                    team=team,rabbit=npc?npc.Rabbit:player.StrategicView.HomeRabbit,solo=!npc&&player.StrategicView.Solo};
                deployed.Add(d);
                if(managed)field.ConsumeSupplies(team,aid?3:5);
                if(vehicle){
                    d.inFlight=true;
                    vehicle.DropCargo(aid);
                    player.StartCoroutine(FieldTrace.Sample("Resupply.Unload",Unload(d,vehicle)));
                }
                else if(aid)account.nextAid=Time.time+Cooldown;
                else{account.drops++;account.nextDuffel=Time.time+Cooldown;}
                Object.Destroy(model,vehicle?180:Lifetime);
                if(!vehicle)sound.DuffelDrop(at);
                return true;
            }
            return false;
        }
        System.Collections.IEnumerator Unload(Drop d,ValleyHouseArmor car){
            var start=car.transform.TransformPoint(0,1,-1.89f);
            d.model.SetActive(false);
            yield return new WaitForSeconds(.32f);
            if(!d.model)yield break;
            d.model.SetActive(true);
            for(float t=0;t<1;t+=Time.deltaTime*1.8f){
                if(!d.model)yield break;
                d.model.transform.position=Vector3.Lerp(start,d.point,t)+Vector3.up*(1.1f*t*(1-t));
                yield return null;
            }
            if(!d.model)yield break;
            d.model.transform.position=d.point;d.inFlight=false;
            sound.DuffelDrop(d.point);
        }
        internal Drop Find(Vector3 at,float reach=Radius,bool aid=false){
            Prune();
            Drop best=null;float range=reach*reach;
            foreach(var d in deployed){
                if(d.inFlight||d.aid!=aid||player.StrategicView.SupplyCut(d.point))continue;
                var offset=d.point-at;
                if(Mathf.Abs(offset.y)>.65f||offset.sqrMagnitude>=range||
                   Physics.Linecast(at+Vector3.up*.73f,d.point+Vector3.up*.32f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                range=offset.sqrMagnitude;best=d;
            }
            return best;
        }
        internal bool InjuredAlly(ValleyCharacterDemo medic){
            bool Near(Vector3 pos,int hp)=>hp>0&&hp<90&&(pos-medic.Position).sqrMagnitude<9;
            if(player.Allied(medic)&&Near(player.transform.position,player.Health))return true;
            foreach(var n in player.rivals)
                if(n&&!player.StrategicView.Enemies(n,medic)&&Near(n.Position,n.Health))return true;
            return false;
        }

        // One nearby kit per patient. Fractional time belongs to the patient, not each box.
        internal int Treat(Vector3 at,int health,float dt,ref float elapsed,ValleyCharacterDemo patient=null){
            if(health<=0||health>=100||deployed.Count==0){elapsed=0;return 0;}
            elapsed+=dt;
            if(elapsed<.2f)return 0;
            int ticks=Mathf.FloorToInt(elapsed/.2f);
            elapsed-=ticks*.2f;
            var kit=Find(at,3,true);
            if(kit==null)return 0;
            int amount=Mathf.Min(100-health,5*ticks);
            var owner=kit.account;
            if(!kit.solo&&owner!=(patient?patient.wallet:player.account)&&
               (player.StrategicView.Managed?player.StrategicView.TeamOf(patient)==kit.team:patient?patient.Rabbit==kit.rabbit:!player.StrategicView.Solo&&player.StrategicView.HomeRabbit==kit.rabbit)){
                owner.healed+=amount;
                while(owner.healed>=20){
                    owner.healed-=20;
                    player.Award(owner,kit.rabbit,ValleyPlayer.Credit.Heal);
                }
            }
            return amount;
        }

        static Material aidPaint;
        GameObject AidModel(Vector3 at,Quaternion facing){
            var box=new GameObject("Field first aid kit");
            box.transform.SetParent(root,false);
            box.transform.SetPositionAndRotation(at,facing);
            if(!aidPaint)aidPaint=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var tint=new MaterialPropertyBlock();
            Color green=new Color32(18,134,95,255),white=new Color32(248,246,224,255),black=new Color32(28,46,50,255);
            void Part(string name,Color color,float x,float y,float z,float w,float h,float depth){
                var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name=name;
                part.GetComponent<Collider>().enabled=false;
                part.transform.SetParent(box.transform,false);
                part.transform.localPosition=new Vector3(x,y,z);
                part.transform.localScale=new Vector3(w,h,depth);
                var r=part.GetComponent<Renderer>();
                r.sharedMaterial=aidPaint;
                tint.SetColor("_BaseColor",color);
                r.SetPropertyBlock(tint);
            }
            Part("Shell",green,0,.155f,0,.58f,.29f,.34f);
            Part("Seal",black,0,.304f,0,.59f,.018f,.35f);
            Part("Lid",green,0,.35f,0,.60f,.075f,.36f);
            Part("Grip",black,0,.46f,.12f,.24f,.034f,.04f);
            Part("Top mark",white,0,.39f,-.035f,.19f,.008f,.06f);
            Part("Top mark",white,0,.39f,-.035f,.06f,.007f,.19f);
            foreach(int sign in new[]{-1,1}){
                Part("Bracket",black,sign*.105f,.42f,.12f,.03f,.075f,.04f);
                Part("Cross",white,0,.164f,sign*.172f,.19f,.06f,.01f);
                Part("Cross",white,0,.164f,sign*.172f,.06f,.19f,.009f);
                Part("Clasp",white,sign*.2f,.30f,-.186f,.065f,.10f,.021f);
                Part("Latch",black,sign*.2f,.285f,-.2f,.045f,.038f,.01f);
                Part("Side mark",white,sign*.292f,.164f,0,.01f,.05f,.16f);
                Part("Side mark",white,sign*.292f,.164f,0,.009f,.16f,.05f);
            }
            return box;
        }

        internal void Credit(Drop d,ValleyCharacterDemo user=null){
            var beneficiary=user?user.wallet:player.account;
            if(d.account==beneficiary||d.solo||!user&&player.StrategicView.Solo)return;
            if(player.StrategicView.Managed?d.team==player.StrategicView.TeamOf(user):d.rabbit==(user?user.Rabbit:player.StrategicView.HomeRabbit))
                player.Award(d.account,d.rabbit,ValleyPlayer.Credit.Supply);
        }
        internal const float Duration=2.4f;
        const float Radius=3f;
        readonly ValleyAudio sound;
        readonly ValleyEquipment gear;
        readonly Vector3 bag;
        readonly ValleyManifest.Landmark gate;
        float time;
        bool active;
        public bool Busy => active && Result==null;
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
            // Reuse the layout lookup for the first NPC deployment.
            template=source;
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
            nearby=null;
            if(player.StrategicView.SupplyCut(at))return false;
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

        // One periodic transfer per recipient, regardless of overlapping bags.
        public void Advance(float dt,bool valid)
        {
            if(!valid||nearby==null){Cancel();return;}
            if(!active||opened!=nearby){
                opened=nearby;active=true;time=0;Result=null;
            }
            time+=dt;
            if(time>=Duration){
                time%=Duration;
                int changed=gear.SupplyLoadout();
                Result=changed>0?"RESUPPLIED  "+changed+" WEAPONS":"AMMO FULL";
                if(changed>0)Credit(opened);
            }else if(time>1)Result=null;
        }

        public void Cancel()
        {
            Result=null;
            active=false;opened=null;
            time=0;
        }
    }
}
