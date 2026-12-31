using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed class ValleyRoadPole : MonoBehaviour
    {
        internal bool Lamp,Down;
        internal int Severed;
        internal BoxCollider Mast;
        internal ValleyMapInteractions Site;
        internal ValleyAudio Sound;
        float strength=1.4f;
        readonly List<Span> wires=new();
        sealed class Span
        {
            public ValleyRoadPole a,b;
            public LineRenderer line;
            public float offset;
            public bool broken;
        }
        Vector3 Tip(float x)=>transform.TransformPoint(x,9.17f,0);
        internal bool Wired=>wires.Exists(w=>!w.broken);
        internal void Connect(ValleyRoadPole other,Material ink){
            for(int i=-1;i<=1;i++){
                var line=new GameObject("Distribution line").AddComponent<LineRenderer>();
                line.transform.SetParent(Site.transform,false);
                line.sharedMaterial=ink;line.widthMultiplier=.026f;line.positionCount=17;
                var wire=new Span{a=this,b=other,line=line,offset=i*.88f};
                wires.Add(wire);other.wires.Add(wire);
                Draw(line,Tip(wire.offset),other.Tip(wire.offset),.83f);
            }
        }
        static void Draw(LineRenderer line,Vector3 from,Vector3 to,float sag){
            for(int k=0;k<=16;k++){
                float t=k/16f;
                line.SetPosition(k,Vector3.Lerp(from,to,t)-Vector3.up*(4*t*(1-t)*sag));
            }
        }
        IEnumerator Snap(Span wire){
            var anchor=wire.a==this?wire.b:wire.a;
            var start=Tip(wire.offset);
            for(float t=0;t<1;t+=Time.deltaTime*.79f){
                if(!anchor||anchor.Down)break;
                var fixedEnd=anchor.Tip(wire.offset);
                var loose=Vector3.Lerp(start,fixedEnd,t*t)-Vector3.up*(6*t);
                Draw(wire.line,loose,fixedEnd,.83f+1.4f*Mathf.Sin(t*Mathf.PI));
                if(t>.65f)wire.line.widthMultiplier=.026f*(1-t)/.35f;
                yield return null;
            }
            Destroy(wire.line.gameObject);
        }

        internal void Strike(Vector3 dir,float force,bool ram=false){
            if(Down)return;
            strength-=force;
            if(strength>0)return;
            Down=true; // The hinged mast collider rotates with the metalwork.
            foreach(var wire in wires){
                if(wire.broken)continue;
                wire.broken=true;Severed++;StartCoroutine(FieldTrace.Sample("RoadPole.Snap",Snap(wire)));
            }
            dir.y=0;
            StartCoroutine(FieldTrace.Sample("RoadPole.Fall",Fall(dir.sqrMagnitude<.001f?transform.forward:dir.normalized,ram)));
        }

        IEnumerator Fall(Vector3 dir,bool ram){
            var mass=gameObject.AddComponent<ValleyFallen>();
            mass.span=Mast.size.y;mass.radius=Mast.size.x*.5f;
            var root=transform.position;
            var axis=Vector3.Cross(Vector3.up,dir);
            var rest=transform.rotation;
            float length=Lamp?5.6f:9.1f;
            float tilt=89;
            if(Physics.Raycast(root+length*dir+Vector3.up*3,Vector3.down,out var ground,7,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                tilt=Mathf.Clamp(90-Mathf.Atan2(ground.point.y+.15f-root.y,length)*Mathf.Rad2Deg,72,106);
            int burst=0;
            for(float t=0;t<1;t+=Time.deltaTime*(ram?2.42f:.74f)){
                transform.rotation=Quaternion.AngleAxis(tilt*(.13f*t+.87f*t*t),axis)*rest;
                if(!Lamp&&burst<4&&t>=burst*.19f){
                    var tip=Tip((burst%3-1)*.88f);
                    Site.FlashLine(tip);
                    if(burst%2==0)Sound.WorldArc(tip);
                    burst++;
                }
                yield return null;
            }
            transform.rotation=Quaternion.AngleAxis(tilt,axis)*rest;
            Mast.enabled=true;mass.settled=true;
            Sound.WorldCue(Lamp?"metal-land":"floor-land",root+dir*length,.75f);
        }
    }

    internal sealed partial class ValleyMapInteractions
    {
        readonly List<ValleyRoadPole> roadside=new();
        readonly Dictionary<string,Material> finishes=new();
        Material Finish(string part){
            if(finishes.TryGetValue(part,out var mat))return mat;
            Color color=part switch{
                "Cement"=>new(.55f,.53f,.49f),"Yellow"=>new(.95f,.66f,.05f),
                "Zinc"=>new(.42f,.46f,.49f),"Iron"=>new(.21f,.23f,.25f),
                "Glass"=>new(.69f,.81f,.77f),_=>new(.05f,.054f,.06f)};
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=color};
            mat.SetFloat("_Smoothness",part=="Cement"?.12f:.48f);
            finishes.Add(part,mat);return mat;
        }

        void PlacePoles(float[] road){
            if(road==null)return;
            ValleyRoadPole previous=null;
            for(int i=2;i+3<road.Length;i+=10){
                var p=new Vector3(road[i],24,road[i+1]);
                var forward=new Vector3(road[i+2]-road[i-2],0,road[i+3]-road[i-1]).normalized;
                if(forward==Vector3.zero||!Physics.Raycast(p,Vector3.down,out var lane,65,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                for(int sign=-1;sign<=1;sign+=2){
                    bool lamp=sign>0;
                    var side=Vector3.Cross(Vector3.up,forward)*sign;
                    if(!Physics.Raycast(p+side*3.65f,Vector3.down,out var h,65,player.interactionMask,QueryTriggerInteraction.Ignore)||
                       h.normal.y<.7f||Mathf.Abs(lane.point.y-h.point.y)>1.45f||player.world.Map.RiverAbove(h.point+Vector3.up*.12f)||
                       Physics.CheckCapsule(h.point+Vector3.up*.6f,h.point+Vector3.up*6,.32f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                    var model=Resources.Load<GameObject>(lamp?"Street/Lamp":"Street/Pole");
                    if(!model)continue;
                    var pole=new GameObject(model.name).AddComponent<ValleyRoadPole>();
                    pole.transform.SetParent(transform);
                    pole.transform.SetPositionAndRotation(h.point,Quaternion.LookRotation(-sign*forward));
                    pole.Lamp=lamp;pole.Site=this;pole.Sound=audio;
                    foreach(var f in model.GetComponentsInChildren<MeshFilter>()){
                        if(f.name=="BB")continue;
                        var mesh=new GameObject(f.name);
                        mesh.transform.SetParent(pole.transform,false);
                        mesh.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;
                        mesh.AddComponent<MeshRenderer>().sharedMaterial=Finish(f.name);
                    }
                    pole.Mast=pole.gameObject.AddComponent<BoxCollider>();
                    float height=lamp?5.6f:9.1f,width=lamp?.24f:.33f;
                    pole.Mast.size=new Vector3(width,height,width);
                    pole.Mast.center=Vector3.up*(height*.5f);
                    roadside.Add(pole);
                    if(lamp)continue;
                    if(previous&&Vector3.Distance(previous.transform.position,h.point)<43)previous.Connect(pole,Finish("Ink"));
                    previous=pole;
                }
            }
        }
        internal void FlashLine(Vector3 at){
            if((audio.listener.position-at).sqrMagnitude>90*90)return;
            Particles(at,"Line sparks",tint,false,.14f,.58f,.027f,.071f,2,8,1.5f,new Color(.72f,.9f,1)).Emit(28);
            var flash=new GameObject("Short circuit").AddComponent<Light>();
            flash.transform.position=at;flash.color=new Color(.55f,.82f,1);
            flash.intensity=9;flash.range=6;Destroy(flash.gameObject,.07f);
        }
        void BlastPoles(Vector3 at,float radius){
            poleScreens.Clear();
            foreach(var pole in roadside){
                if(!pole||pole.Down)continue;
                var dir=pole.Mast.ClosestPoint(at)-at;
                if(dir.sqrMagnitude<=radius*radius&&ReceivesPressure(poleScreens,at,at+dir,pole.Mast))pole.Strike(dir,2);
            }
        }
    }
}
