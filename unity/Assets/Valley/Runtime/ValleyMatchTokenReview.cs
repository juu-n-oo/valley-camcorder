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
                    yield return CheckConvoy(token,slot,dimension&&gap>1.6f,save);
                    yield break;
                }
                var m=members[slot];
                int points=sides[0].points,goal=m.goals,carries=m.carries;
                Vector3 stand=token.home-token.heading*Vector3.forward*.72f;
                unit.SetPositionAndRotation(stand,token.heading);
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.21f);
                bool carried=token.carrier==slot&&m.carries==carries+1&&m.item>=0&&
                    (!flag||!token.socket.gameObject.activeSelf);
                if(!carried){Debug.LogError("MATCH TOKEN pickup failed");yield break;}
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
                bool recovered=m.carries==carries+2&&token.carrier==slot&&mount&&mount.Attached;
                unit.position=home+layout.North*1.1f;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.4f);
                bool deposited=m.item<0&&token.carrier<0&&m.goals==goal+1&&sides[0].points==points+token.value&&
                    (flag?token.position==token.home&&token.socket.gameObject.activeSelf:!token.visible);
                TokenPass=dimension&&coupled&&mount&&!mount.Attached&&(!flag||gap>1.6f)&&dropped&&recovered&&deposited;
                Debug.Log($"MATCH TOKEN pass={TokenPass} picked={carried} dropped={dropped} retaken={recovered} deposited={deposited} delta={sides[0].points-points}");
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
