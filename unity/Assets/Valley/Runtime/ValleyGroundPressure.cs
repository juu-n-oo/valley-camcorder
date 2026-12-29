using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // Preview rigs are inactive. A deactivated or recycled hull must not
        // continue to flatten a patch after a rematch or a showroom change.
        static readonly List<ValleyHouseArmor> rollingHulls=new(16);
        void OnEnable(){rollingHulls.Add(this);}
        void OnDisable(){rollingHulls.Remove(this);}

        // One compact set per vegetation renderer. Camera changes, not
        // simulation ticks, determine which chassis can touch nearby stems.
        internal sealed class GroundPressure
        {
            struct Patch
            {
                internal Vector3 centre,across,along,up;
                internal float width,length,weight;
            }
            readonly List<Patch> patches=new(8);
            static readonly bool disabled=BattleRules.Has("--stand-brush");
            internal int Touched {get;private set;}
            internal bool Empty=>patches.Count==0;
            internal bool Locate(Vector3 eye,GameObject terrain)
            {
                int count=0,last=patches.Count;
                bool changed=false;
                if(!disabled)
                foreach(var car in rollingHulls)
                {
                    if(!car||car.gameObject.scene!=terrain.scene)continue;
                    var tr=car.transform;
                    float ds=(eye-tr.position).sqrMagnitude;
                    if(ds>20*20)continue;
                    var dir=tr.forward;
                    float scale=car.SizeFactor;
                    var footprint=new Patch{
                        centre=tr.position+dir*(car.Scout?-.03f:.02f)*scale,
                        across=tr.right,along=dir,up=tr.up,
                        width=(car.Scout?.905f:1.03f)*scale,
                        length=(car.Scout?1.82f:1.97f)*scale,
                        weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(14*14,20*20,ds))
                    };
                    if(count<last)
                    {
                        var old=patches[count];
                        if((footprint.centre-old.centre).sqrMagnitude>.000016f||
                           (footprint.along-old.along).sqrMagnitude>.000016f||
                           (footprint.up-old.up).sqrMagnitude>.000016f||
                           footprint.length!=old.length||Mathf.Abs(footprint.weight-old.weight)>.003f)
                        {
                            patches[count]=footprint;
                            changed=true;
                        }
                    }
                    else patches.Add(footprint);
                    count++;
                }
                if(count<last)patches.RemoveRange(count,last-count);
                changed|=count!=last;
                Touched=0;
                return changed;
            }

            // Compress at ground level. Preserve the root, the collision
            // scene, intact woody trunks and the placement used next frame.
            internal Matrix4x4 Press(Matrix4x4 pose,bool shrub)
            {
                float weight=0;
                for(int i=0;i<patches.Count;i++)
                {
                    var p=patches[i];
                    var local=new Vector3(pose.m03-p.centre.x,pose.m13-p.centre.y,pose.m23-p.centre.z);
                    if(local.sqrMagnitude>6.76f)continue;
                    float level=Vector3.Dot(local,p.up);
                    if(level<-.68f||level>.50f)continue;
                    float edge=Mathf.Max(Mathf.Abs(Vector3.Dot(local,p.across))-p.width,
                        Mathf.Abs(Vector3.Dot(local,p.along))-p.length);
                    float pressure=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(shrub?.17f:.08f,shrub?.76f:.47f,edge));
                    weight=Mathf.Max(weight,pressure*p.weight);
                }
                if(weight<=0)return pose;
                Touched++;
                float rise=1-weight*(shrub?.97f:.94f);
                float spread=1-weight*(shrub?.64f:.37f);
                pose.m00*=spread;pose.m01*=spread;pose.m02*=spread;
                pose.m10*=rise;pose.m11*=rise;pose.m12*=rise;
                pose.m20*=spread;pose.m21*=spread;pose.m22*=spread;
                return pose;
            }
        }
    }
}
