using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class Projectile_RocketFlagCase : MonoBehaviour
    {
        ValleyPlayer owner;
        internal ValleyCharacterDemo Shooter;
        internal bool playerRound;
        Vector3 velocity;
        Transform surface;
        Vector3 surfacePoint;
        Quaternion surfaceRotation;
        float age,remaining,boost,radius,damage,knockback;
        bool stuck;
        ParticleSystem trail;
        readonly RaycastHit[] contacts=new RaycastHit[24];
        internal bool Attached=>stuck;

        internal void Launch(ValleyPlayer player,Vector3 initial,float thrust,float delay,
            float blastRadius,float healthDamage,float impulse)
        {
            owner=player;velocity=initial;boost=thrust;remaining=delay;
            radius=blastRadius;damage=healthDamage;knockback=impulse;
            trail=player.Facilities.AtmosphereParticles(transform.TransformPoint(0,0,-.36f),
                "Rocket exhaust",ValleyMapInteractions.ParticleLook.Smoke,true,
                .46f,1.08f,.15f,.38f,.4f,1.7f,-.035f,Color.white,95);
            trail.transform.SetParent(transform,true);
            trail.transform.localRotation=Quaternion.Euler(0,180,0);
            var main=trail.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.56f,.57f,.58f,.55f),new Color(.98f,.98f,.96f,.84f));
            var shape=trail.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=14;shape.radius=.018f;
        }

        void FixedUpdate()
        {
            if(!owner){Destroy(gameObject);return;}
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
                if(age>=boost&&trail.isEmitting)trail.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                Advance(span,powered);
            }
        }
        void Advance(float dt,bool powered){
            var step=ValleyFlight.Step(ref velocity,dt,.0031f,ValleyFlight.Wind,thrust:powered?5:0);
            var tip=transform.forward*(.575f*transform.lossyScale.z);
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
            if(hit.collider)
            {
                stuck=true;
                transform.position=hit.point-tip*.94f;
                surface=hit.collider.transform;
                surfacePoint=surface.InverseTransformPoint(transform.position);
                surfaceRotation=Quaternion.Inverse(surface.rotation)*transform.rotation;
                trail.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                owner.sound.WorldCue("slide",hit.point,.55f);
                return;
            }
            transform.position+=step;
            transform.rotation=Quaternion.LookRotation(velocity);
        }



        void Explode()
        {
            bool alive=owner.Health>0;
            owner.Facilities.FlagCaseBlast(stuck?transform.TransformPoint(0,0,.54f):transform.position,radius,damage,knockback,playerRound,Shooter);
            if(alive&&owner.Health<=0&&Shooter)owner.killer=Shooter;
            Destroy(gameObject);
        }
    }
}
