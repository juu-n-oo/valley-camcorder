using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        // Parked cars are assembled from separately hinged world-space parts.
        // Resolve their frame once, after the interaction IDs have been bound
        // and before deflation stores the wheel and hub positions.
        sealed class TyreSurvey
        {
            readonly RaycastHit[] hits=new RaycastHit[40];
            readonly List<Vector3> vertices=new(2048);
            readonly List<Vector3>[] soles={new(),new(),new(),new()};
            readonly Vector3[] samples=new Vector3[4];
            readonly Vector3[] adjustment=new Vector3[4];
            readonly Wheel[] corners=new Wheel[4];
            readonly ValleyMapInteractions map;
            readonly ValleyManifest.Part[] parts;
            readonly Wheel[] wheels;
            readonly bool report;

            internal TyreSurvey(ValleyMapInteractions service,ValleyManifest manifest,Wheel[] axles){
                map=service;parts=manifest.objects;wheels=axles;
                report=BattleRules.Has("--parked-feet")||BattleRules.Has("--site-audit");
            }

            bool Base(int k,Wheel pair)
            {
                var tire=map.indexed[pair.id];
                var hub=map.indexed[pair.hub];
                if(!tire||!hub||parts[pair.id].parent>=0||parts[pair.hub].parent>=0)return false;
                corners[k]=pair;
                var points=soles[k];
                points.Clear();
                float low=float.PositiveInfinity;
                foreach(var filter in tire.GetComponentsInChildren<MeshFilter>()){
                    var mesh=filter.sharedMesh;
                    if(!mesh||!mesh.isReadable)return false;
                    mesh.GetVertices(vertices);
                    var matrix=filter.transform.localToWorldMatrix;
                    foreach(var v in vertices){
                        var p=matrix.MultiplyPoint3x4(v);
                        low=Mathf.Min(low,p.y);
                        if(p.y-low<.076f)points.Add(p);
                    }
                }
                int n=0;
                for(int i=0;i<points.Count;i++)if(points[i].y<low+.076f)points[n++]=points[i];
                if(n<1)return false;
                points.RemoveRange(n,points.Count-n);
                return true;
            }

            bool Surface(Vector3 p,out float y)
            {
                y=float.NegativeInfinity;
                int count=Physics.RaycastNonAlloc(p+Vector3.up*.58f,Vector3.down,hits,1.16f,
                    map.player.interactionMask,QueryTriggerInteraction.Ignore);
                for(int j=0;j<count;j++){
                    ref var h=ref hits[j];
                    if(h.normal.y<.57f||h.collider.GetComponentInParent<ValleyFixture>())continue;
                    if(h.collider.attachedRigidbody||h.collider is CharacterController)continue;
                    y=Mathf.Max(y,h.point.y);
                }
                return float.IsFinite(y);
            }

            Vector3 Lowest(int k,Vector3 origin,Quaternion pose)
            {
                var best=new Vector3(0,float.PositiveInfinity,0);
                foreach(var v in soles[k]){
                    var p=origin+pose*(v-origin);
                    if(p.y<best.y)best=p;
                }
                return best;
            }

            // Least squares over the actual four footprint locations. A single
            // front/rear average leaves the downhill edge suspended on camber.
            bool Plane(Vector3 origin,out Quaternion turn,out float drop)
            {
                turn=Quaternion.identity;drop=0;
                Vector3 mean=default;
                for(int i=0;i<4;i++){
                    var p=Lowest(i,origin,Quaternion.identity);
                    if(!Surface(p,out float y))return false;
                    samples[i]=new Vector3(p.x-origin.x,y-p.y,p.z-origin.z);
                    mean+=samples[i]*.25f;
                }
                float xx=0,xz=0,zz=0,xy=0,zy=0;
                foreach(var v in samples){
                    var q=v-mean;
                    xx+=q.x*q.x;xz+=q.x*q.z;zz+=q.z*q.z;xy+=q.x*q.y;zy+=q.z*q.y;
                }
                float det=xx*zz-xz*xz;
                if(det<.2f)return false;
                var slopes=Vector2.ClampMagnitude(new Vector2((xy*zz-zy*xz)/det,(zy*xx-xy*xz)/det),.215f);
                turn=Quaternion.FromToRotation(Vector3.up,new Vector3(-slopes.x,1,-slopes.y).normalized);
                // Re-evaluate after tilting. A tread's lowest vertex moves
                // sideways on a crossfall. Keep tyre and hub on one axis.
                for(int i=0;i<4;i++){
                    var p=Lowest(i,origin,turn);
                    if(!Surface(p,out float y))return false;
                    samples[i]=p;
                    float dy=y-p.y-.002f;
                    adjustment[i]=Vector3.up*dy;
                    drop+=dy*.25f;
                }
                if(Mathf.Abs(drop)>.40f)return false;
                for(int i=0;i<4;i++){
                    float stroke=Mathf.Clamp(adjustment[i].y-drop,-.093f,.093f);
                    adjustment[i]=turn*Vector3.up*stroke;
                }
                return true;
            }

            internal bool Place(int id,Vehicle car)
            {
                int n=0;
                foreach(var wheel in wheels)if(parts[wheel.id].car==id){
                    if(n>=4||!Base(n,wheel))return false;
                    n++;
                }
                if(n!=4)return false;
                var old=ValleyManifest.Point(car.at);
                // Do not apply a pose to a partially linked set of doors,
                // instruments or handles, or to an unrelated manifest.
                bool shell=false;
                for(int j=0;j<parts.Length;j++)if(parts[j].car==id){
                    if(!map.indexed[j])return false;
                    if(parts[j].kind=="carBody"&&(map.indexed[j].transform.position-old).sqrMagnitude<.0001f)shell=true;
                }
                if(!shell||!Plane(old,out var q,out float height))return false;
                var at=old+Vector3.up*height;
                car.adjusted=true;car.anchor=at;car.inverse=Quaternion.Inverse(q*ValleyManifest.Turn(car.yaw));
                for(int j=0;j<parts.Length;j++){
                    if(parts[j].car!=id||parts[j].parent>=0)continue;
                    var item=map.indexed[j];
                    var tr=item.transform;
                    var delta=Vector3.zero;
                    for(int k=0;k<4;k++)
                        if(corners[k].id==j||corners[k].hub==j)delta=adjustment[k];
                    var parent=tr.parent;
                    var rest=parent.TransformPoint(item.closedAt);
                    item.closedAt=parent.InverseTransformPoint(at+q*(rest-old)+delta);
                    item.closedRotation=Quaternion.Inverse(parent.rotation)*q*parent.rotation*item.closedRotation;
                    tr.SetPositionAndRotation(at+q*(tr.position-old)+delta,q*tr.rotation);
                }
                if(report){
                    float gap=0,stroke=0;
                    for(int k=0;k<4;k++){
                        var p=samples[k]+Vector3.up*height+adjustment[k];
                        if(Surface(p,out float y))gap=Mathf.Max(gap,Mathf.Abs(p.y-y));
                        else gap=float.PositiveInfinity;
                        stroke=Mathf.Max(stroke,adjustment[k].magnitude);
                    }
                    Debug.Log($"PARK GRADE id={id} at={at:F3} liftMm={height*1000:F1} incline={Quaternion.Angle(q,Quaternion.identity):F3} strokeMm={stroke*1000:F1} gapMm={gap*1000:F2}");
                }
                return true;
            }
        }

        void SettleCivilianFleet(ValleyManifest manifest,Wheel[] wheels)
        {
            if(vehicles==null||wheels==null||vehicles.Length==0)return;
            Physics.SyncTransforms();
            int fitted=0;
            var survey=new TyreSurvey(this,manifest,wheels);
            for(int id=0;id<vehicles.Length;id++){
                if(vehicles[id].adjusted||survey.Place(id,vehicles[id]))fitted++;
                else Debug.LogWarning("PARK GRADE retained original car "+id);
            }
            Physics.SyncTransforms();
            Debug.Log($"PARK GRADE fitted={fitted}/{vehicles.Length}");
        }
    }
}
