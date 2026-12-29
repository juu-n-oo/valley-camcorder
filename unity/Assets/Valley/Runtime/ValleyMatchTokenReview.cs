using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // Field weapons may be sibling objects of the skeleton. Frozen AI
        // does not run its hand solver while these reviews reposition a unit.
        readonly struct FrozenLoadout:System.IDisposable {
            readonly Transform root,parent;
            internal FrozenLoadout(ValleyCharacterDemo actor){
                var weapon=actor.FieldGun;
                root=weapon&&!weapon.IsChildOf(actor.Figure)&&!actor.Figure.IsChildOf(weapon)?weapon:null;
                parent=root?root.parent:null;
                if(root)root.SetParent(actor.Figure,true);
            }
            public void Dispose(){if(root)root.SetParent(parent,true);}
        }
        internal bool TokenPass{get;private set;}
        void LookAtObjective(Vector3 middle,float distance){
            for(int i=0;i<12;i++){
                var ray=Quaternion.Euler(15,29+i*30,0);
                var from=middle-ray*Vector3.forward*distance;
                if(BlockedLens(middle,from)&&i<11)continue;
                deskPitch=15;deskYaw=29+i*30;
                strategic.transform.SetPositionAndRotation(from,ray);return;
            }
        }
        bool CheckConvoyOrders(Vector3 cart){
            bool ok=!EscortReach(cart,cart+Vector3.up*2.2f)&&!EscortReach(cart,cart+layout.North*9);
            for(int side=0;side<2;side++){
                int count=0,close=0,wing=0;
                for(int i=1;i<=Rules.Players;i++){
                    var m=members[i];
                    if(!Alive(i)||m.team!=side)continue;
                    var a=Actor(i);
                    if(a.armor&&!a.armor.DrivesMatchVehicle(a))continue;
                    var duty=m.duty;var watch=a.watchArea;int task=m.task;
                    var goal=ConvoyOrder(m,a,task,out var range);
                    if(m.task==0)close++;
                    else if(m.task==1)wing++;
                    ok&=range>0&&layout.Contains(goal)&&float.IsFinite(goal.y);
                    m.task=task;m.duty=duty;a.watchArea=watch;
                    count++;
                }
                int expected=count==0?0:CloseEscortCount(count);
                ok&=count>0&&close==expected&&wing==count-expected;
                Debug.Log($"MATCH CART PLAN side={side} active={count} close={close}/{expected} wing={wing} pass={ok}");
            }
            return ok;
        }
        bool CheckCargoOrders(int slot,bool flags){
            int side=members[slot].team,token=members[slot].item;
            var tasks=new (int task,BattleDuty duty)[members.Length];
            for(int i=1;i<=Rules.Players;i++){
                var m=members[i];
                tasks[i]=(m.task,m.duty);
                m.task=-1;
            }
            bool ok=true;
            int eligible=0,escorts=0,guard=0,claims=0;
            try{
                for(int i=1;i<=Rules.Players;i++){
                    var m=members[i];
                    if(!Alive(i)||m.team!=side||m.item>=0)continue;
                    var a=Actor(i);
                    if(a.armor&&!a.armor.DrivesMatchVehicle(a))continue;
                    eligible++;
                    var watch=a.watchArea;
                    bool assigned=CargoOrder(m,a,-1,out var goal,out var range);
                    a.watchArea=watch;
                    if(!assigned)continue;
                    ok&=range>0&&layout.Contains(goal)&&float.IsFinite(goal.y);
                    if(m.duty==BattleDuty.Defend)guard++;
                    if(m.duty==BattleDuty.Escort&&m.task==token)escorts++;
                    if(m.duty==BattleDuty.Capture)claims++;
                }
            }finally{
                for(int i=1;i<=Rules.Players;i++){
                    members[i].task=tasks[i].task;members[i].duty=tasks[i].duty;
                }
            }
            int cap=EscortLimit(flags,sides[side].alive,cargo[token].value);
            ok&=escorts<=cap;
            if(flags&&!FlagAway(side))ok&=escorts==Mathf.Min(eligible-guard,cap);
            Debug.Log($"MATCH CARGO PLAN side={side} eligible={eligible} escorts={escorts}/{cap} guards={guard} claims={claims} pass={ok}");
            return ok;
        }
        internal IEnumerator ReviewToken(System.Action<string> save){
            TokenPass=false;
            bool flag=Rules.mode==BattleKind.CaptureTheFlag,cart=Rules.mode==BattleKind.Escort;
            if((!flag&&!cart&&Rules.mode!=BattleKind.TreasureHunt)||cargo.Count==0)yield break;
            var token=cargo[flag?1:0];
            if(!token.model||token.model.childCount==0){Debug.LogError("MATCH TOKEN missing mesh");yield break;}
            var shapes=token.model.GetComponentsInChildren<MeshRenderer>();
            Bounds bounds=shapes[0].bounds;
            foreach(var shape in shapes)bounds.Encapsulate(shape.bounds);
            // Measure in model space. A correct chassis on a slope increases the
            // world-aligned bounding height without changing the actual prop size.
            var sourceBounds=new Bounds();
            bool first=true;
            foreach(var shape in shapes){
                var b=shape.localBounds;
                var m=token.model.worldToLocalMatrix*shape.transform.localToWorldMatrix;
                for(int j=0;j<8;j++){
                    var p=m.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,
                        new Vector3((j&1)==0?-1:1,(j&2)==0?-1:1,(j&4)==0?-1:1)));
                    if(first){sourceBounds=new Bounds(p,Vector3.zero);first=false;}
                    else sourceBounds.Encapsulate(p);
                }
            }
            bool dimension=cart?sourceBounds.size.y>.85f&&sourceBounds.size.y<1.11f:
                flag?bounds.size.y>1.52f&&bounds.size.y<1.65f&&token.socket:
                bounds.size.y>.27f&&bounds.size.y<.35f;
            float gap=Vector3.Distance(token.home,basesByTeam[flag?1:0].point);
            Debug.Log($"MATCH TOKEN model={token.model.name} meshes={shapes.Length} local={sourceBounds.size} bounds={bounds.size} origin={token.home} clear={gap:F2} valid={dimension}");
            bool stopped=aiStopped;
            var fov=strategic.fieldOfView;
            int slot=-1;
            for(int i=1;i<=Rules.Players;i++)if(Alive(i)&&members[i].team==0&&Actor(i).ReviewObserver){slot=i;break;}
            if(slot<1){Debug.LogError("MATCH TOKEN requires a deployed SW infantry member");yield break;}
            var actor=Actor(slot);
            var unit=actor.Figure;
            var before=unit.position;
            var turn=unit.rotation;
            using var held=new FrozenLoadout(actor);
            try{
                aiStopped=true;
                DeskCamera(2);
                if(cart){
                    unit.position=token.position-token.model.forward*2;
                    Physics.SyncTransforms();
                }
                strategic.fieldOfView=49;
                LookAtObjective(bounds.center,flag?2.7f:cart?2.36f:1.06f);
                yield return null;yield return new WaitForEndOfFrame();save("03-Objective");
                if(cart){
                    bool roles=CheckConvoyOrders(token.position);
                    yield return CheckConvoy(token,slot,dimension&&gap>1.6f&&roles,save);
                    yield break;
                }
                var m=members[slot];
                int points=sides[0].points,goal=m.goals,carries=m.carries,reclaimed=m.reclaimed;
                Vector3 stand=token.home-token.heading*Vector3.forward*.72f;
                unit.SetPositionAndRotation(stand,token.heading);
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.21f);
                bool carried=token.carrier==slot&&m.carries==carries+1&&m.item>=0&&!token.fromDrop&&m.reclaimed==reclaimed&&
                    (!flag||!token.socket.gameObject.activeSelf);
                if(!carried){Debug.LogError("MATCH TOKEN pickup failed");yield break;}
                bool tracking=CheckCargoOrders(slot,flag)&&MapUnit(actor)==token.visible&&
                    token.visible==CarrierReport(m.team,PlayerTeam,Rules.carrierPing,elapsedTicks);
                int pings=0;
                for(int tick=0;tick<120;tick++){
                    tracking&=CarrierReport(m.team,m.team,false,tick)&&!CarrierReport(m.team,m.team^1,false,tick);
                    if(CarrierReport(m.team,m.team^1,true,tick))pings++;
                }
                tracking&=pings==26&&(!flag||FlagAway(token.team));
                var sample=new BattleObject{position=stand,carrier=slot};
                RecordSignal(sample,true,12);
                sample.position=stand+Vector3.right*17;
                RecordSignal(sample,true,31);
                bool memory=LastSignal(sample,true,31,out var mark)&&mark==stand&&
                    !LastSignal(sample,false,31,out _)&&!LastSignal(sample,true,72,out _);
                RecordSignal(sample,true,60);
                memory&=LastSignal(sample,true,60,out mark)&&mark==sample.position;
                sample.carrier=-1;RecordSignal(sample,true,61);
                memory&=!LastSignal(sample,true,61,out _);
                tracking&=memory;
                Debug.Log($"MATCH SIGNAL oldPoint={stand} lastPoint={mark} memory={memory}");
                Debug.Log($"MATCH TRACK side={m.team} observer={PlayerTeam} carrier={slot} shown={token.visible} pingTicks={pings}/120 pass={tracking}");
                LookAtObjective(stand+Vector3.up*.81f,2.48f);
                yield return null;yield return new WaitForEndOfFrame();save("03-Carrier");
                var mount=token.mount;
                if(actor.FieldGun)Debug.Log($"MATCH CARRIER loadout={actor.FieldGun.name} visible={actor.FieldGun.gameObject.activeInHierarchy} range={Vector3.Distance(actor.Pelvis.position,actor.FieldGun.position):F3}");
                bool coupled=mount&&mount.Attached&&mount.Tracking&&mount.Width>.055f&&mount.ContactError<.001f;
                Debug.Log($"MATCH MOUNT slot={slot} coupled={coupled} width={mount?.Width:F4} offset={mount?.ContactError:F5} at={token.model.position} hip={actor.Pelvis.position}");
                // Force only actor positions and drop interaction. The following
                // ordinary simulation ticks own pickup, scoring and reset.
                var home=basesByTeam[0].point;
                var dropPoint=objectives[0].point;
                DropCargo(m,dropPoint);
                bool dropped=mount&&!mount.Attached&&token.carrier<0&&token.timer>roundTime&&m.item<0&&
                    (!flag||token.socket.gameObject.activeSelf);
                unit.position=token.position+Vector3.up*.03f;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.21f);
                bool recovered=m.carries==carries+2&&token.carrier==slot&&mount&&mount.Attached&&token.fromDrop&&m.reclaimed==reclaimed;
                unit.position=home+layout.North*1.1f;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.4f);
                bool deposited=m.item<0&&token.carrier<0&&m.goals==goal+1&&sides[0].points==points+token.value&&
                    !token.fromDrop&&m.reclaimed==reclaimed+1&&
                    (flag?token.position==token.home&&token.socket.gameObject.activeSelf:!token.visible);
                TokenPass=tracking&&dimension&&coupled&&mount&&!mount.Attached&&(!flag||gap>1.6f&&!FlagAway(token.team))&&dropped&&recovered&&deposited;
                Debug.Log($"MATCH TOKEN pass={TokenPass} picked={carried} dropped={dropped} retaken={recovered} deposited={deposited} returned={m.reclaimed-reclaimed} delta={sides[0].points-points}");
            }finally{
                unit.SetPositionAndRotation(before,turn);
                Physics.SyncTransforms();
                strategic.fieldOfView=fov;
                DeskCamera(0);
                aiStopped=stopped;
            }
        }
    }
}
