using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyEquipment
    {
        // The moulded lids on the green and blue toys came up to the eye
        // line. Use the actual lip and roller locations instead of points
        // floating above the rail. The painted ticks turn with the toy.
        static readonly Vector3 GreenRear=new(0,.098f,-.094f),GreenFront=new(0,.129f,.550f);
        static readonly Vector3 BlueRear=new(0,.152f,.209f),BlueFront=new(0,.152f,.545f);
        static Mesh bib,greenTicks,blueTicks;
        static void AddToyTicks(Launcher gear){
            if(!bib||!greenTicks||!blueTicks){
                // Each card rides on the measured shell surface. The two
                // sets of sight dots share their card's draw and material.
                foreach(var mesh in Resources.LoadAll<Mesh>("ValleyGear/SightMarks")){
                    if(mesh.name=="ValleyMesh-1-12")bib=mesh;
                    if(mesh.name=="ValleyMesh-2-12")greenTicks=mesh;
                    if(mesh.name=="ValleyMesh-3-12")blueTicks=mesh;
                }
            }
            var trim=gear.model.kind switch{"rifle"=>bib,"pistol"=>greenTicks,"smg"=>blueTicks,_=>null};
            if(!trim){
                Debug.LogError("Missing toy trim for "+gear.model.kind);
                return;
            }
            var mount=gear.shell[0];
            var node=Child(mount,"Moulded marks and paper trim").gameObject;
            node.layer=mount.gameObject.layer;
            node.AddComponent<MeshFilter>().sharedMesh=trim;
            var trimView=node.AddComponent<MeshRenderer>();
            trimView.sharedMaterial=mount.GetComponent<MeshRenderer>().sharedMaterial;
            trimView.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // With the toys raised, the eye follows the same small breath arc as
        // the reticle used to. Do not apply it twice or write to mouse input.
        internal bool ToyFeeding=>!flagSelected&&!eagleSelected&&cycle&&action==null&&pending<0;
        internal float EyeAlignment=>owner.Bicycle||owner.Car||owner.Swimming||owner.FitThirdPersonShot?
            0:Mathf.SmoothStep(0,1,Aim);
        Vector2 ToyMarker=>reticleOffset*(1-EyeAlignment);
        Quaternion CenterWeaponSight(){
            if(flagSelected||EyeAlignment<=0)return Quaternion.identity;
            // The same division is used by FitAim. As the cheek settles,
            // carry more of the slow arc with the eye and less on the prop.
            // The service stroke and the actual kick remain independent.
            var offset=eagleSelected?motion.Sight*(GunBrace*eagle.aim*eagle.draw):reticleOffset;
            offset*=EyeAlignment;
            if(offset.sqrMagnitude<1e-12f)return Quaternion.identity;
            float height=2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            return Quaternion.LookRotation(new Vector3(offset.x*height*camera.aspect,offset.y*height,1));
        }

        // This is the centre picked by the game's sight ray, before the
        // ordinary toy feed adds its short-range drop estimate.
        Vector3 toyMark;
        bool toySurface;

        // Aim the spring lip of the toy at the on-screen marker. Retain the game's
        // free-flight response to changing wind, glass, water and collisions.
        // The fixed-point iterations run only while a toy is on the last rail.
        static Vector3 ToyLead(Vector3 start,Vector3 mark,float speed,float drag){
            var target=mark-start;
            float range=target.magnitude;
            var heading=target.normalized;
            float time=(Mathf.Exp(drag*range)-1)/Mathf.Max(.0001f,drag*speed);
            var offset=target;
            for(int pass=0;pass<5;pass++){
                var velocity=offset.normalized*speed;
                var path=Vector3.zero;
                for(int n=0;n<6;n++)
                    path+=ValleyFlight.Step(ref velocity,time/6,drag,Vector3.zero);
                var error=target-path;
                offset+=Vector3.ProjectOnPlane(error,heading);
                time+=Mathf.Clamp(Vector3.Dot(error,heading)/Mathf.Max(1,Vector3.Dot(velocity,heading)),-.15f,.15f);
                if(error.sqrMagnitude<1e-9f)break;
            }
            return start+offset;
        }

        // A flexible lip on the last part of the moulded track. Its start,
        // entrance tangent and exit position stay fixed. The visible car and
        // the detached one share the exit tangent, including on the last tick.
        // Return the local slope correction for the rail's end.
        Vector3 ToyLip(Launcher gear){
            if(owner.Bicycle||owner.Underwater||DoorRetention||nearObstruction.HasValue||aim<.01f||
                action!=null||Mathf.Abs(CastSwing)>=.005f)return default;
            var axis=trackHeading;
            var target=toySurface?ToyLead(trackExit,toyMark,gear.model.speed,gear.model.drag):trackFocus;
            var gap=target-trackExit;
            float depth=Vector3.Dot(gap,axis);
            if(depth<.15f)return default;
            float weight=Mathf.SmoothStep(0,1,aim);
            var slope=Vector3.ClampMagnitude(gap/depth-axis,.32f)*weight;
            var distance=Vector3.Distance(trackStart,trackExit);
            trackHeading=(axis+slope).normalized;
            // Preserve the aim point for a late third-person shoulder solve.
            trackFocus=trackExit+trackHeading*gap.magnitude;
            return gear.root.InverseTransformVector(slope*distance);
        }
        static Quaternion BendToyLip(Vector3 rail,Vector3 slope,float u,ref Vector3 at){
            if(slope.sqrMagnitude<1e-13f||u<=.30f)return Quaternion.identity;
            float t=(u-.30f)/.70f;
            at+=slope*(.70f*t*t*(t-1));
            return Quaternion.FromToRotation(rail,rail+slope*(t*(3*t-2)));
        }
    }
}
