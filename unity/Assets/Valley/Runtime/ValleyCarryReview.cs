using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        internal static bool ReviewKitMesh(Mesh mesh,int id)=>kitMeshes.TryGetValue(id,out var shape)&&mesh==shape;

        internal static bool ReviewLooseMask(Mesh mesh,bool rabbit){
            if(System.Array.IndexOf(costumes,mesh)<0)return false;
            var name=mesh.name.Split('-');
            return name.Length>=2&&int.TryParse(name[1],out int id)&&id==(rabbit?18:5);
        }
    }

    internal sealed partial class ValleyHumanLab
    {
        internal void FitHeadgear(int who,int option,Vector3 start,Vector3 direction){
            StartGrade(who,1,start,direction,false);
            if(Actor){
                var style=Actor.look;
                style.hood=option==1;style.helmet=option==2?(who==0?1:8):0;
                style.top=0;style.torso=1;style.Reset();Actor.Dress(style);
            }else FieldUniform.ReviewDress((who-2)*3+option,player);
            Focus(1);distance=.64f;
        }
        internal void FitView(float yaw,float angle){
            Turn(yaw);elevation=angle;
        }
    }

    public sealed partial class ValleyTape
    {
        // --kit-fit uses the normal wardrobe assembly under the live head
        // joint, then checks each layer shares the mask's model transform.
        // Layer registration is independent of interpenetration in the mesh.
        static bool CheckHeadgear(Transform root,int who,int option){
            bool rabbit=who==1||who==4;
            Transform mask=null,hood=null,shell=null,strap=null,number=null;
            int layers=0;
            bool valid=true;
            int plate=who==1?8:1;
            foreach(var part in root.GetComponentsInChildren<MeshFilter>()){
                var m=part.sharedMesh;
                if(!m)continue;
                bool Kit(int id)=>ValleyCharacterDemo.ReviewKitMesh(m,id);
                if(option==0?ValleyCharacterDemo.ReviewLooseMask(m,rabbit):Kit(rabbit?41:40))mask=part.transform;
                else if(Kit(13))hood=part.transform;
                else if(Kit(14))shell=part.transform;
                else if(Kit(15))strap=part.transform;
                else if(Kit(15+plate))number=part.transform;
                else if(Kit(40)||Kit(41)||ValleyCharacterDemo.ReviewLooseMask(m,false)||ValleyCharacterDemo.ReviewLooseMask(m,true))
                    valid=false;
                else continue;
                var renderer=part.GetComponent<Renderer>();
                valid&=renderer&&renderer.enabled&&!renderer.forceRenderingOff;
                layers++;
            }
            valid&=mask&&layers==(option==2?4:option==1?2:1)&&(option!=1||hood)&&(option!=2||shell&&strap&&number);
            float error=0;
            if(valid){
                foreach(var layer in new[]{hood,shell,strap,number})if(layer)
                    foreach(var point in new[]{Vector3.zero,Vector3.right*.25f,Vector3.up*.25f,Vector3.forward*.25f})
                        error=Mathf.Max(error,Vector3.Distance(layer.TransformPoint(point),mask.TransformPoint(point)));
            }
            valid&=error<.0001f;
            Debug.Log($"KIT FIT subject={who} outfit={option} plate={(option==2?plate:0)} layers={layers} alignmentMm={error*1000:F4} pass={valid}");
            return valid;
        }

        IEnumerator ReviewHeadgear(string folder,ValleyHumanLab lab,Vector3[,,] starts,Vector3 axis,System.Action<int,bool> finish){
            int shots=0;
            bool pass=true;
            var wait=new WaitForEndOfFrame();
            foreach(int who in new[]{0,1,3,4})for(int option=0;option<3;option++){
                lab.FitHeadgear(who,option,starts[who<2?0:1,0,0],axis);
                for(int i=0;i<5;i++)yield return null;
                for(int view=0;view<3;view++){
                    lab.FitView(view==0?0:view==1?57:-103,view==0?3:view==1?16:-7);
                    yield return null;
                    yield return wait;
                    if(view==0)pass&=CheckHeadgear(lab.GradeRoot,who,option);
                    SaveIndexFrame(folder,$"KitFit-{who}-{option}-{view}",null);shots++;
                }
            }
            Debug.Log($"KIT FIT-SUMMARY cases=12 photos={shots} pass={pass}");
            finish(shots,pass);
        }

        // Read the live renderer values after LateUpdate. Sample the authored
        // clasp, both shoulder tabs and the rear handle/pocket from mesh 38.
        // These are vertex checks, not a replacement for viewing the pictures.
        sealed class CarrySurface
        {
            readonly Renderer pack,head;
            readonly MaterialPropertyBlock block=new();
            readonly Vector3 clasp,left,right,handle,pocket;
            internal readonly bool valid;
            internal CarrySurface(Transform root,bool hood)
            {
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    if(ValleyCharacterDemo.ReviewKitMesh(f.sharedMesh,hood?13:14))
                        head=f.GetComponent<Renderer>();
                    if(ValleyCharacterDemo.ReviewKitMesh(f.sharedMesh,38))
                        pack=f.GetComponent<Renderer>();
                }
                if(!pack||!head||!pack.enabled||!head.enabled)return;
                var mesh=pack.GetComponent<MeshFilter>().sharedMesh;
                if(!mesh.isReadable||mesh.vertexCount==0)return;
                var points=mesh.vertices;
                Vector3 Nearest(float x,float y,float z){
                    var goal=new Vector3(x,y,z);
                    float best=float.PositiveInfinity;
                    Vector3 nearest=default;
                    foreach(var v in points){
                        float d=(v-goal).sqrMagnitude;
                        if(d<best){best=d;nearest=v;}
                    }
                    return nearest;
                }
                clasp=Nearest(.165f,-.112f,.16f);
                left=Nearest(-.155f,.116f,0);
                right=Nearest(.155f,.116f,0);
                handle=Nearest(0,.116f,-.212f);
                pocket=Nearest(0,-.39f,-.334f);
                valid=clasp.z>.15f&&left.x<-.1f&&right.x>.1f&&pocket.z<-.32f&&handle.y>.10f;
            }

            internal Vector3 Read(out float pinned,out float deformation,out float flutter,out bool isolated)
            {
                head.GetPropertyBlock(block);
                flutter=((Vector3)block.GetVector("_Hem")).magnitude*1000;
                isolated=block.GetVector(ValleyPackSpring.ShiftId).w==0;
                pack.GetPropertyBlock(block);
                var q=block.GetVector(ValleyPackSpring.TurnId);
                var turn=new Quaternion(q.x,q.y,q.z,q.w);
                var shift=block.GetVector(ValleyPackSpring.ShiftId);
                Vector3 Warp(Vector3 p){
                    return shift.w>0&&p.z<-.070f?turn*p+(Vector3)shift:p;
                }
                float Gap(Vector3 p)=>pack.transform.TransformVector(Warp(p)-p).magnitude;
                pinned=1000*Mathf.Max(Gap(clasp),Mathf.Max(Gap(left),Gap(right)));
                var bent=Warp(pocket);
                deformation=1000*Mathf.Abs(Vector3.Distance(bent,Warp(handle))-Vector3.Distance(pocket,handle));
                var world=pack.transform.TransformVector(bent-pocket);
                return pack.transform.InverseTransformDirection(world)*1000;
            }
        }

        // --kit-carry adds four run/stop shots to the normal route. --kit-only
        // takes just these shots. --kit-film keeps every frame for playback.
        IEnumerator ReviewCarry(string folder,ValleyHumanLab lab,Vector3[,,] starts,Vector3 axis,
            bool film,System.Action<int,bool> finish)
        {
            bool pass=ValleyPackSpring.Detail(12*12)==1&&ValleyPackSpring.Detail(20*20)==0;
            int shots=0;
            var rows=new StringBuilder("subject,tick,input,speedMps,xMm,yMm,zMm,pinnedMm,rigidMm,headClothMm\n");
            var end=new WaitForEndOfFrame();
            foreach(int who in new[]{0,1,3,4}){
                bool hero=who>=3,hood=who!=0;
                int stop=hero?36:51;
                var prior=starts[hero?1:0,1,0];
                lab.StartGrade(who,2,prior,axis,false,true);
                CarrySurface load=null;
                bool sound=true;
                float peak=0,trail=0,brake=0,pinned=0,deform=0,head=0,speed=0,top=0,rest=0;
                int tail=0;
                for(int i=-12;i<stop+88;i++){
                    lab.GradeMoving=i>=0&&i<stop;
                    yield return null;
                    yield return end;
                    var rig=lab.GradeRoot;
                    speed=Vector3.ProjectOnPlane(rig.position-prior,Vector3.up).magnitude*60;
                    prior=rig.position;
                    if(i<0)continue;
                    load??=new CarrySurface(rig,hood);
                    if(!load.valid){sound=false;Debug.LogError($"PACK MISSING subject={who}");break;}
                    var shift=load.Read(out float fixedMm,out float rigidMm,out float clothMm,out bool isolated);
                    sound&=isolated&&float.IsFinite(shift.sqrMagnitude+fixedMm+rigidMm+clothMm+speed);
                    peak=Mathf.Max(peak,shift.magnitude);
                    pinned=Mathf.Max(pinned,fixedMm);
                    deform=Mathf.Max(deform,rigidMm);
                    head=Mathf.Max(head,clothMm);
                    top=Mathf.Max(top,speed);
                    if(i<24)trail=Mathf.Max(trail,-shift.z);
                    if(i>=stop&&i<stop+42)brake=Mathf.Max(brake,shift.z);
                    if(i>=stop+76){rest+=shift.magnitude;tail++;}
                    rows.AppendLine(System.FormattableString.Invariant($"{who},{i},{(lab.GradeMoving?1:0)},{speed:F4},{shift.x:F4},{shift.y:F4},{shift.z:F4},{fixedMm:F5},{rigidMm:F5},{clothMm:F4}"));
                    if(film||i==0||i==9||i==stop-1||i==stop+6||i==stop+24||i==stop+85){
                        SaveIndexFrame(folder,$"Pack-{who}-{i:D3}",null);shots++;
                    }
                }
                rest/=Mathf.Max(1,tail);
                bool ok=sound&&tail==12&&top>2&&speed<.25f&&trail>.5f&&brake>.2f&&
                    peak<48&&pinned<.1f&&deform<.1f&&rest<6&&(hood?head>.2f&&head<7.5f:head<.01f);
                Debug.Log($"PACK SAMPLE subject={who} hood={hood} top={top:F2} end={speed:F3} trailMm={trail:F2} brakeMm={brake:F2} peakMm={peak:F2} restMm={rest:F2} pinnedMm={pinned:F4} rigidMm={deform:F4} headClothMm={head:F2} pass={ok}");
                pass&=ok;
            }
            File.WriteAllText(Path.Combine(folder,"PackMotion.csv"),rows.ToString());
            Debug.Log($"PACK SUMMARY photos={shots} pass={pass}");
            finish(shots,pass);
        }
    }
}
