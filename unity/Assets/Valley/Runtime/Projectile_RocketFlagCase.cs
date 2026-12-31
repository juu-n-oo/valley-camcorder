using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class Projectile_RocketFlagCase : MonoBehaviour
    {
        internal static readonly System.Collections.Generic.HashSet<Projectile_RocketFlagCase> Live=new();
        internal bool Hostile {get;private set;}
        internal static void Trail(GameObject round,ValleyPlayer game){
            if(!round.TryGetComponent<TrailRenderer>(out var trail))trail=round.AddComponent<TrailRenderer>();
            trail.Clear();
            trail.sharedMaterial=game.Facilities.ParticleMaterial;
            trail.time=.14f;
            trail.minVertexDistance=.085f;
            trail.startWidth=.063f;trail.endWidth=.016f;
            trail.startColor=new Color(1,.82f,.45f,.75f);
            trail.endColor=new Color(.90f,.87f,.81f,0);
            trail.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows=false;
        }
        void OnDestroy()=>Live.Remove(this);
        ValleyPlayer owner;
        internal ValleyCharacterDemo Shooter;
        internal bool playerRound;
        Vector3 velocity;
        Transform surface;
        Vector3 surfacePoint;
        Quaternion surfaceRotation;
        float age,remaining,boost,radius,damage,knockback;
        bool stuck;
        readonly RaycastHit[] contacts=new RaycastHit[24];
        internal bool Attached=>stuck;
        float noseLength=.575f; // Fallback for the meshless smoke review.
        internal Vector3 NosePoint=>transform.TransformPoint(0,0,noseLength);
        internal void PlaceNose(Vector3 origin){
            var nose=transform.Find("Nose");
            var mesh=nose.GetComponent<MeshFilter>().sharedMesh;
            var bounds=mesh.bounds;
            var axis=Quaternion.Inverse(nose.localRotation)*Vector3.forward;
            noseLength=nose.localPosition.z+Vector3.Dot(axis,bounds.center)
                +Vector3.Dot(new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)),bounds.extents);
            transform.position+=origin-NosePoint;
        }
        internal void SeatAtExit(Vector3 origin,Quaternion turn,Vector3 scale){
            if(age>0||stuck)return;
            transform.localScale=scale;
            transform.rotation=turn*transform.rotation;
            velocity=turn*velocity;
            transform.position+=origin-NosePoint;
            BeginExhaust();
        }

        internal void Launch(ValleyPlayer player,Vector3 initial,float thrust,float delay,
            float blastRadius,float healthDamage,float impulse)
        {
            Hostile=Shooter&&!player.Allied(Shooter);
            Live.Add(this);
            Trail(gameObject,player);
            owner=player;velocity=initial;boost=thrust;remaining=delay;
            radius=blastRadius;damage=healthDamage;knockback=impulse;
            if(!playerRound||!player.FitThirdPersonShot)BeginExhaust();
        }
        bool lit;
        void BeginExhaust(){
            if(lit)return;
            lit=true;
            owner.Facilities.Exhaust(transform,.36f*transform.lossyScale.z,boost);
        }

        void FixedUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("Flag.FixedUpdate");
            if(!owner){Destroy(gameObject);return;}
            if(!lit)BeginExhaust();
            var dt=Time.fixedDeltaTime;
            if(stuck)
            {
                if(surface)transform.SetPositionAndRotation(surface.TransformPoint(surfacePoint),surface.rotation*surfaceRotation);
                remaining-=dt;
                if(remaining<=0)Explode();
                return;
            }
            while(dt>0&&!stuck){
                float span=Mathf.Min(dt,ValleyFlight.MaxStep);
                bool powered=age<boost;
                if(powered)span=Mathf.Min(span,boost-age);
                dt-=span;
                age+=span;
                if(age>7){Explode();return;}
                Advance(span,powered);
            }
        }
        bool passed;
        void Advance(float dt,bool powered){
            var step=ValleyFlight.Step(ref velocity,dt,.0031f,ValleyFlight.Wind,thrust:powered?5:0);
            var tip=NosePoint-transform.position;
            var count=Physics.SphereCastNonAlloc(transform.position+tip,.026f,step.normalized,contacts,step.magnitude,
                owner.interactionMask,QueryTriggerInteraction.Ignore);
            RaycastHit hit=default;
            for(int i=0;i<count;i++)
            {
                var contact=contacts[i];
                if(!contact.collider)continue;
                if(Shooter?contact.collider.transform.IsChildOf(Shooter.transform):contact.collider.transform.IsChildOf(owner.transform))continue;
                if(!hit.collider||contact.distance<hit.distance)hit=contact;
            }
            var from=transform.position+tip;
            var to=hit.collider?from+step.normalized*hit.distance:from+step;
            if(ValleyThrown.StrikeCharge(from,to,out var trigger)){
                transform.position=trigger;stuck=true;Explode();return;
            }
            owner.Water.Wake(from,to,true);
            if(owner.Water.Crossing(from,to,out var splash,out _))owner.Water.Splash(splash,step,1.5f,"impact");
            if(!playerRound&&!passed&&step.sqrMagnitude>1e-10f)
                passed=owner.NearPass(transform.position+tip,step,hit.collider?hit.distance/step.magnitude:1,true);
            if(hit.collider)
            {
                stuck=true;
                transform.position=hit.point-tip*.94f;
                surface=hit.collider.transform;
                surfacePoint=surface.InverseTransformPoint(transform.position);
                surfaceRotation=Quaternion.Inverse(surface.rotation)*transform.rotation;
                owner.sound.WorldCue("slide",hit.point,.55f);
                return;
            }
            transform.position+=step;
            transform.rotation=Quaternion.LookRotation(velocity);
        }



        void Explode()
        {
            bool alive=owner.Health>0;
            owner.Facilities.FlagCaseBlast(stuck?transform.TransformPoint(0,0,.54f):transform.position,radius,damage,knockback,playerRound,Shooter,armorPower:154);
            if(alive&&owner.Health<=0&&Shooter)owner.killer=Shooter;
            Destroy(gameObject);
        }
    }
}
