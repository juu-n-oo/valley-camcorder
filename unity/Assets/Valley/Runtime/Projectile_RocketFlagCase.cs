using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class Projectile_RocketFlagCase : MonoBehaviour
    {
        ValleyPlayer owner;
        Vector3 velocity;
        Transform surface;
        Vector3 surfacePoint;
        Quaternion surfaceRotation;
        float age,remaining,boost,radius,damage,knockback;
        bool stuck;
        ParticleSystem trail;
        readonly RaycastHit[] contacts=new RaycastHit[24];
        Material exhaustMaterial;
        internal bool Attached=>stuck;

        internal void Launch(ValleyPlayer player,Vector3 initial,float thrust,float delay,
            float blastRadius,float healthDamage,float impulse)
        {
            owner=player;velocity=initial;boost=thrust;remaining=delay;
            radius=blastRadius;damage=healthDamage;knockback=impulse;
            var exhaust=new GameObject("Smoke and sparks").transform;
            exhaust.SetParent(transform,false);
            exhaust.localPosition=new(0,0,-.18f);
            exhaust.localRotation=Quaternion.Euler(0,180,0);
            trail=exhaust.gameObject.AddComponent<ParticleSystem>();
            trail.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=trail.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.28f,.65f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.4f,1.7f);
            main.startSize=new ParticleSystem.MinMaxCurve(.04f,.15f);
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.39f,.39f,.43f,.52f),new Color(1,.51f,.14f,.88f));
            var emission=trail.emission;emission.rateOverTime=62;
            var shape=trail.shape;shape.angle=13;shape.radius=.018f;
            var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if(shader)trail.GetComponent<ParticleSystemRenderer>().sharedMaterial=exhaustMaterial=new Material(shader);
            trail.Play();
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
            age+=dt;
            if(age>7){Explode();return;}
            if(age>=boost&&trail.isEmitting)trail.Stop(true,ParticleSystemStopBehavior.StopEmitting);
            velocity+=(Physics.gravity+(age<boost?velocity.normalized*5:Vector3.zero))*dt;
            var step=velocity*dt;
            var count=Physics.SphereCastNonAlloc(transform.position,.035f,step.normalized,contacts,step.magnitude,
                owner.interactionMask,QueryTriggerInteraction.Ignore);
            RaycastHit hit=default;
            for(int i=0;i<count;i++)
            {
                var contact=contacts[i];
                if(!contact.collider||contact.collider.transform.IsChildOf(owner.transform))continue;
                if(!hit.collider||contact.distance<hit.distance)hit=contact;
            }
            if(hit.collider)
            {
                stuck=true;
                transform.position=hit.point-step.normalized*.18f+hit.normal*.024f;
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

        void OnDestroy(){if(exhaustMaterial)Destroy(exhaustMaterial);}

        void Explode()
        {
            owner.Facilities.FlagCaseBlast(transform.position,radius,damage,knockback);
            Destroy(gameObject);
        }
    }
}
