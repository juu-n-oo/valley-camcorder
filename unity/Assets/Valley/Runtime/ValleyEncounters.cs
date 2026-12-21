using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        [Header("Valley encounters")]
        [Range(0,4)] public int valleyPopulation=2;
        [Range(.6f,1.6f)] public float opponentTempo=1;
        internal readonly ValleyCharacterDemo[] rivals=new ValleyCharacterDemo[4];
        readonly float[] nextRival={3,8,12,16};
        internal void StartPairReview()=>nextRival[1]=nextRival[0];
        int spawnCycle;
        internal bool BattleLive=>PlaybackStarted&&!Paused&&Health>0&&!Rewinding&&
            (!StrategicView||!StrategicView.Active)&&!animationTest;
        internal bool TalkingToRival=>playingFreeze;
        internal Vector3 GameCentre=>transform.TransformPoint(body.center);
        internal void TakeToyHit(int points){
            if(BattleLive&&!Incapacitated)Damage(points);
        }

        internal static bool StableFooting(Vector3 at){
            // A single vertical ray can land on a fence cap or a small branch.
            for(int k=0;k<4;k++){
                var dir=Quaternion.Euler(0,90*k,0)*Vector3.forward;
                if(!Physics.Raycast(at+dir*.29f+Vector3.up*.4f,Vector3.down,out var floor,.8f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    floor.normal.y<.62f||Mathf.Abs(floor.point.y-at.y)>.23f)return false;
            }
            return true;
        }

        bool FindRival(int slot,out Vector3 at)
        {
            var map=world.Map;
            var centre=transform.position;
            int phase=spawnCycle++;
            for(int i=0;i<18;i++){
                var offset=Quaternion.Euler(0,(slot%2==0?1:-1)*(22+i*47+phase*19),0)*transform.forward;
                var p=centre+offset*(12+(i%4)*2);
                if(!Physics.Raycast(p+Vector3.up*4,Vector3.down,out var ground,9,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||ground.normal.y<.78f)continue;
                p=ground.point;
                if(!StableFooting(p)||!map.Walkable(p)||map.InRange(p)||map.RiverAbove(p+Vector3.up*.15f)||
                    Mathf.Abs(p.y-centre.y)>2.4f||Physics.CheckCapsule(p+Vector3.up*.42f,p+Vector3.up*1.75f,
                        .34f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(Physics.Linecast(p+Vector3.up*1.25f,GameCentre,out var h,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)&&h.collider!=body)continue;
                at=p;return true;
            }
            at=default;return false;
        }

        internal void Encounters(float dt)
        {
            if(!BattleLive)return;
            bool range=InRange;
            if(range&&managingPractice)
                foreach(var npc in attendants)if(npc&&!npc.Fallen)npc.ArmForMatch();
            for(int i=0;i<rivals.Length;i++){
                var enemy=rivals[i];
                if(enemy){
                    if(!range&&i<valleyPopulation&&(enemy.Position-transform.position).sqrMagnitude<65*65&&
                        (!enemy.Fallen||(nextRival[i]+=dt)<practiceRagdollSeconds))continue;
                    enemy.gameObject.SetActive(false);Destroy(enemy.gameObject);
                    rivals[i]=null;nextRival[i]=practiceRespawnSeconds+1.5f*i;
                }
                if(range||i>=valleyPopulation||Swimming||(nextRival[i]-=dt)>0)continue;
                if(!FindRival(i,out var site)){nextRival[i]=1;continue;}
                enemy=rivals[i]=Facilities.CreateAnimationDemo();
                enemy.name=i%2==0?"Valley bear":"Valley rabbit";
                enemy.BeginPatrol(site,i%2==1,transform,practicePace);
                enemy.ArmForMatch();
                nextRival[i]=0;
            }
        }

        void ClearRivals(){
            for(int i=0;i<rivals.Length;i++){
                if(rivals[i]){rivals[i].gameObject.SetActive(false);Destroy(rivals[i].gameObject);}
                rivals[i]=null;nextRival[i]=3+5*i;
            }
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal enum MatchState { Search, Chase, Attack, Tag, Refill, Interrupted }
        internal MatchState State { get;private set; }
        internal int Throws {get;private set;}
        internal int Swaps {get;private set;}
        internal Transform MatchProp=>matchProp;
        Transform matchProp;
        // The three toy assemblies share this actor's wrist and lifetime.
        readonly Transform[] carriedToys=new Transform[3];
        int item,remaining;
        Vector3 lastSeen;
        float memory,cooldown,alert,tagPhase,recoverProp;
        float searchClock;
        Vector3 wander;
        bool tagged;
        internal void ToyContact(Vector3 point,Vector3 direction,float score){
            if(!armed){ReactToImpact(point,direction,score);return;}
            // The blue book is a bonus armour zone on the cartoon costume.
            var local=body.InverseTransformPoint(point);
            bool book=local.z>0&&local.y>.97f&&local.y<1.57f;
            float points=book?20:local.y<.97f?25:34;
            ReactToImpact(point,direction,Mathf.Min(points,score*8)/8);
        }
        bool armed,arena;

        internal void ArmForMatch()
        {
            if(armed)return;
            armed=true;
            arena=guide.InRange;
            cooldown=Rabbit?1.6f:1.15f;
            EquipToy(Rabbit?1:2);
        }

        void EquipToy(int id)
        {
            if(matchProp){
                matchProp.gameObject.SetActive(false);
                Swaps++;
            }
            item=id;remaining=4;
            if(carriedToys[id]){
                matchProp=carriedToys[id];
                matchProp.gameObject.SetActive(true);
                return;
            }
            var assets=guide.Equipment.Assets;
            var model=assets.Data.gears[id];
            var pose=model.Motion("hip");
            matchProp=carriedToys[id]=Node(joints[14],"Valley match toy");
            matchProp.localScale=Vector3.one*(id==1?.56f:.425f);
            for(int k=0;k<model.shell.Length;k++)
                pose.At(0,5+k).Apply(assets.NewPart(model.shell[k],matchProp,"Toy shell",true));
            var pack=Node(matchProp,"Toy pack");
            pose.At(0,2).Apply(pack);
            foreach(var part in model.magazine)
                new ValleyGearAssets.Pose(part.at).Apply(assets.NewPart(part.mesh,pack,"Toy colour",true));
        }

        bool CanSee(Vector3 target){
            var origin=body.position+Vector3.up*1.24f;
            return !Physics.Linecast(origin,target,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                ||hit.collider.GetComponentInParent<ValleyPlayer>()==guide;
        }

        static readonly float[] EscapeAngles={0,38,-38,75,-75,112,-112,150,-150,180};
        Vector3 MatchMove(float dt,Vector3 at)
        {
            if(!guide.BattleLive||guide.TalkingToRival||InExchange||arena!=guide.InRange){
                tagged=false;tagPhase=0;State=MatchState.Interrupted;cooldown=Mathf.Max(.8f,cooldown);
                return Vector3.zero;
            }
            var delta=visitor.position-at;
            bool visible=delta.sqrMagnitude<(memory>0?60*60:30*30)&&CanSee(guide.GameCentre);
            if(visible){memory=7;lastSeen=visitor.position;}
            else memory=Mathf.Max(0,memory-dt);
            cooldown-=dt*guide.opponentTempo;
            if(memory<=0&&(searchClock-=dt)<=0){
                searchClock=UnityEngine.Random.Range(2.5f,5f);
                var offset=UnityEngine.Random.insideUnitCircle*5;
                wander=home+new Vector3(offset.x,0,offset.y);
            }
            var seek=Vector3.ProjectOnPlane((memory>0?lastSeen:wander)-at,Vector3.up);
            if(Swimming){
                tagged=false;tagPhase=0;cooldown=Mathf.Max(.65f,cooldown);
                State=memory>0?MatchState.Chase:MatchState.Search;
            }
            else if(tagPhase>0||visible&&seek.magnitude<1.55f&&cooldown<=0){
                State=MatchState.Tag;
                tagPhase=Mathf.Min(1,tagPhase+dt*1.45f);
                if(tagPhase>=.54f&&!tagged){
                    if(visible&&delta.magnitude<1.8f)guide.TakeToyHit(12);
                    tagged=true;
                }
                if(tagPhase>=1){tagged=false;tagPhase=0;cooldown=1.4f;}
                return Vector3.zero;
            }
            if(!Swimming&&remaining==0){
                State=MatchState.Refill;
                if(memory<=0||seek.magnitude<4.5f)return Vector3.zero;
            }
            else if(!Swimming)State=visible&&seek.magnitude<(Rabbit?5.5f:7.5f)?MatchState.Attack:
                memory>0?MatchState.Chase:MatchState.Search;
            if(State==MatchState.Attack){
                if(seek.sqrMagnitude>.001f)
                    body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(seek),dt*310);
                return Vector3.zero;
            }
            if(seek.magnitude<.45f)return Vector3.zero;
            var heading=Route(at,memory>0?lastSeen:wander,dt);
            foreach(float angle in stationary>.18f?EscapeAngles:AvoidanceAngles){
                var direction=Quaternion.AngleAxis(angle,Vector3.up)*heading;
                float lookahead=stationary>.18f?.31f:.65f;
                // Landing samples the whole slope. A single end-point test rejects
                // a continuous downhill grade as if it were a vertical drop.
                if(!Landing(at,at+direction*lookahead,out _))continue;
                // A long sweep along a rising bank can clear a low rock that
                // still blocks this frame's horizontal body and foot probes.
                if(!arena&&(!ClearStep(at,direction,.06f,out _)||!Passage(at,direction,.095f)))continue;
                return direction*(Swimming?2.48f:State==MatchState.Refill?1.45f:memory>0?Mathf.Lerp(3.25f,4.65f,Mathf.InverseLerp(14,19,seek.magnitude+Mathf.Min(4,stale*2))):1.28f)*paceScale*(1-.7f*flinch);
            }
            return Vector3.zero;
        }

        bool brakeLeft,wasBraking;
        float stridePressure;
        internal double SpawnMs;
        void MatchPose(float dt)
        {
            SpawnMs=0;
            if(cooldown>.25f&&remaining>0)
                guide.Equipment.PrepareShot(Throws%6,item==2);
            bool ready=!Swimming&&State!=MatchState.Interrupted;
            if(matchProp.gameObject.activeSelf!=ready)matchProp.gameObject.SetActive(ready);
            if(!ready)return;
            alert=Mathf.MoveTowards(alert,State==MatchState.Attack?1:0,dt*4);
            var target=guide.GameCentre;
            // Counter-rotate the head while the Blender stride loads the trunk.
            var drive=ValleyGait.Drive(gait/25);
            stridePressure=Mathf.MoveTowards(stridePressure,Mathf.InverseLerp(.1f,3.1f,patrolVelocity.magnitude),dt*5);
            var transfer=ValleyGait.Flight(stridePressure,false,true);
            float weight=transfer.x;
            var rise=ValleyGait.At(1,gait/25).z;
            // Settle through the spine on arrival, then keep breathing as the arms solve.
            var settle=ValleyGait.LowStep(alert*.25f);
            var breath=ValleyGait.At(3,Time.time/3.8f);
            float brace=alert*(1-weight);
            joints[2].localRotation*=Quaternion.Euler((4-2*settle.z+breath.z)*brace,breath.y*2*brace,0);
            joints[5].localRotation*=Quaternion.Euler(-3*brace,0,0);
            joints[2].position+=body.up*(rise*.014f*weight);
            var guard=ValleyGait.Guard(gait/25);
            var effort=ValleyGait.Loaded(gait/25)*weight;
            effort.x+=guard.z*weight;
            var lf=joints[11].position;
            var rf=joints[17].position;
            // Lengthen reach along the direction of travel before solving each knee.
            float spread=Vector3.Dot(lf-rf,body.forward)*.085f*weight;
            var impulse=momentum.pose;
            lf+=body.forward*spread;
            rf-=body.forward*spread;
            if(!wasBraking&&impulse.z>0)brakeLeft=Vector3.Dot(lf-rf,body.forward)>0;
            wasBraking=impulse.z>0;
            if(impulse.z>.001f){
                var center=(lf+rf)*.5f;
                float t=Mathf.Clamp01(impulse.z*6);
                lf=Vector3.Lerp(lf,center-body.right*.2f+body.forward*(brakeLeft?1:-.68f)*impulse.z,t);
                rf=Vector3.Lerp(rf,center+body.right*.2f+body.forward*(brakeLeft?-.68f:1)*impulse.z,t);
            }
            var lr=joints[11].rotation;var rr=joints[17].rotation;
            joints[1].position-=body.up*(effort.x+impulse.y)+body.forward*(weight*.009f+impulse.y*.32f-impulse.x*.004f);
            joints[1].rotation=Quaternion.AngleAxis(effort.y*.65f,body.right)*Quaternion.AngleAxis(-effort.z*.42f,body.up)*joints[1].rotation;
            if(weight>.001f||impulse.z>.001f){
                ReachMatch(9,lf-body.right*.073f*weight,body.forward-body.right*.39f);
                ReachMatch(15,rf+body.right*.073f*weight,body.forward+body.right*.39f);
                joints[11].rotation=lr;joints[17].rotation=rr;
            }
            var load=body.rotation*Quaternion.Euler(impulse.x-impulse.y*28+ValleyGait.Loaded(gait/25).y*transfer.y-effort.y*.65f,-drive.y*8*weight-effort.z,drive.y*4*weight)*Quaternion.Inverse(body.rotation);
            joints[2].rotation=load*joints[2].rotation;
            joints[5].rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(load*Quaternion.AngleAxis(effort.y*.65f,body.right)),.8f)*joints[5].rotation;
            var root=joints[12];
            var forward=body.forward;
            // Ease through the exchange instead of snapping to rest at the clip boundary.
            recoverProp=Mathf.MoveTowards(recoverProp,0,dt/.35f);
            float lower=ValleyGait.CarryLowering(Mathf.Max(recoverProp,refillPhase));
            var lift=body.up*(.04f-.154f*(1-alert)-.18f*lower);
            var wrist=root.position+forward*(.37f-(.126f+guard.y)*weight)+lift+
                (body.right*drive.y*.057f+body.up*drive.z*.058f)*weight;
            ReachMatch(12,wrist,body.right-body.up);
            var hand=joints[14];
            hand.rotation=body.rotation*Quaternion.Euler(-72,0,0);
            var model=guide.Equipment.Assets.Data.gears[item];
            matchProp.rotation=body.rotation*Quaternion.Euler(18*(1-alert)+36*lower,12*lower+(item==1?0:guard.x)*weight*(1-alert)*(1-lower),-14*lower);
            matchProp.position=hand.TransformPoint(new Vector3(0,-.058f,.025f))-
                matchProp.TransformVector(ValleyGearAssets.Point(model.grip)+
                    (item==1?new Vector3(0,-.042f,.072f+.022f*lower):new Vector3(0,0,.043f)));
            if(State==MatchState.Tag){
                var reach=GestureKey(tagPhase,2)/82f;
                ReachMatch(6,joints[6].position+forward*(.22f+.35f*reach)-body.up*(.29f*(1-reach)),-body.right-body.up);
                return;
            }
            if(State!=MatchState.Refill){
                // The short toy has no front handle. Cup the firing hand at the wrist.
                var goal=item==1
                    ? hand.position-body.right*.075f-body.up*.022f+forward*.028f+matchProp.TransformVector(new Vector3(0,0,.030f))
                    : matchProp.TransformPoint(ValleyGearAssets.Point(model.supportGrip)+new Vector3(-.14f-.066f*weight,0,-.01f));
                ReachMatch(6,Vector3.Lerp(goal,joints[8].position,lower),-body.right-body.up);
            }
            if(State!=MatchState.Attack||cooldown>0||flinch>.45f||dt<=0)return;
            var origin=matchProp.TransformPoint(ValleyGearAssets.Point(model.muzzle));
            if(Vector3.Dot(forward,(target-body.position-Vector3.up).normalized)<.68f||
                Physics.Linecast(body.position+Vector3.up*1.25f,origin,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
            var heading=(target-origin).normalized;
            if(Throws%4==1)heading=(heading+body.right*.12f).normalized;
            double beforeSpawn=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            var toy=item==2?guide.Equipment.SpawnMarble(Throws%6,origin,heading*30,.005f,1,true):
                guide.Equipment.SpawnProjectile(Throws%6,origin,heading*28,.004f,1,true);
            if(MeasurePatrol)SpawnMs=(Time.realtimeSinceStartupAsDouble-beforeSpawn)*1000;
            toy.MatchOwner=this;
            reviewShots?.Add(toy);
            Throws++;remaining--;
            cooldown=Rabbit?.95f:1.15f;
        }

        void ReachMatch(int i,Vector3 target,Vector3 pole)
        {
            var upper=joints[i];var lower=joints[i+1];var hand=joints[i+2];
            var a=Vector3.Distance(upper.position,lower.position);
            var b=Vector3.Distance(lower.position,hand.position);
            var line=target-upper.position;
            float d=Mathf.Clamp(line.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            float along=(a*a-b*b+d*d)/(2*d);
            var axis=line.normalized;
            var bend=Vector3.ProjectOnPlane(pole,axis).normalized;
            var middle=axis*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,middle)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,axis*d-middle)*lower.rotation;
        }
    }
}
