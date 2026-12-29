using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        readonly List<(ValleyFixture wall,ValleyFixture rocker,MeshFilter tile,Bounds plate)> wallControls=new();

        // The source assembly combines a ground-mounted heat exchanger with
        // its wall-hung meter. They share materials but have separate mounts.
        sealed class WallService
        {
            internal ValleyFixture wall,unit;
            internal MeshFilter[] filters;
            internal Mesh[] baseParts;
            internal BoxCollider meterCollider;
            internal Transform gauge;
            internal Vector3 initial;
            internal bool released;
        }
        readonly List<WallService> serviceBreaks=new();
        void BindServices(ILookup<string,ValleyFixture> kinds)
        {
            serviceBreaks.Clear();
            var pieces=Resources.LoadAll<Mesh>("ServiceBreak");
            if(pieces.Length!=6)return;
            foreach(var unit in kinds["serviceFittings"]){
                var t=unit.transform;
                var wall=kinds["wallPanel"].FirstOrDefault(w=>
                    (w.transform.position-t.position).sqrMagnitude<.002f&&Vector3.Dot(w.transform.right,t.right)>.998f);
                if(!wall)continue;
                var meter=unit.GetComponentsInChildren<BoxCollider>(true)
                    .FirstOrDefault(box=>t.InverseTransformPoint(box.transform.TransformPoint(box.center)).y>1);
                if(!meter)continue;
                var filters=unit.GetComponentsInChildren<MeshFilter>(true);
                if(filters.Length!=3)continue;
                var frame=new GameObject("Sheared service meter").transform;
                frame.SetParent(t,false);
                frame.localPosition=new Vector3(-.152f,1.490f,-1.080f);
                frame.gameObject.SetActive(false);
                var baseParts=new Mesh[filters.Length];
                for(int i=0;i<filters.Length;i++){
                    var mesh=filters[i].sharedMesh;
                    if(!mesh||!int.TryParse(mesh.name.Substring(mesh.name.LastIndexOf('-')+1),out int slot))continue;
                    var trim=Array.Find(pieces,p=>p.name==$"ValleyMesh-{100+slot}-{slot}");
                    if(!trim)continue;
                    baseParts[i]=Array.Find(pieces,p=>p.name==$"ValleyMesh-{slot}-{slot}");
                    var node=new GameObject(trim.name).transform;
                    node.SetParent(frame,false);
                    node.gameObject.AddComponent<MeshFilter>().sharedMesh=trim;
                    node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=filters[i].GetComponent<MeshRenderer>().sharedMaterial;
                }
                if(baseParts.Any(m=>!m)){Destroy(frame.gameObject);continue;}
                var box=frame.gameObject.AddComponent<BoxCollider>();
                box.size=new Vector3(.186f,.312f,.289f);
                var rb=frame.gameObject.AddComponent<Rigidbody>();
                rb.mass=1.5f;rb.interpolation=RigidbodyInterpolation.Interpolate;
                serviceBreaks.Add(new WallService{wall=wall,unit=unit,filters=filters,baseParts=baseParts,
                    meterCollider=meter,gauge=frame,initial=frame.position});
            }
        }
        void UnboltService(ValleyFixture wall)
        {
            foreach(var link in serviceBreaks){
                if(link.wall!=wall||!link.unit||link.unit.Broken||link.released)continue;
                link.released=true;
                StartVent(link);
                for(int i=0;i<link.filters.Length;i++)link.filters[i].sharedMesh=link.baseParts[i];
                link.meterCollider.enabled=false;
                var frame=link.gauge;
                frame.SetParent(player.world.transform,true);
                frame.gameObject.SetActive(true);
                var rb=frame.GetComponent<Rigidbody>();
                rb.linearVelocity=-frame.right*.58f-Vector3.up*.34f+frame.forward*.25f;
                rb.angularVelocity=frame.TransformDirection(new Vector3(1.32f,2.65f,-4.4f));
                StartCoroutine(SettleMeter(rb));
            }
        }
        IEnumerator SettleMeter(Rigidbody body)
        {
            float until=Time.time+2.4f;
            float fastest=0;
            bool struck=false;
            var step=new WaitForFixedUpdate();
            while(body&&!body.IsSleeping()&&Time.time<until){
                yield return step;
                if(!body)yield break;
                var vy=body.linearVelocity.y;
                if(!struck&&fastest< -1.1f&&vy>fastest*.4f){
                    struck=true;
                    Cue("metal-land",body.position,Mathf.Clamp(-.105f*fastest,.19f,.73f));
                }
                fastest=Mathf.Min(fastest,vy);
            }
            if(!body)yield break;
            // Once at rest, the meter is a small cosmetic object. Detached
            // hardware must not become an invisible step in the doorway.
            if(body.IsSleeping()||body.linearVelocity.sqrMagnitude<.035f){
                body.isKinematic=true;
                body.GetComponent<BoxCollider>().enabled=false;
            }
        }
        void BindWallControls(ILookup<string,ValleyFixture> kinds)
        {
            wallControls.Clear();
            BindServices(kinds);
            foreach(var wall in kinds["wallPanel"])
            foreach(var box in wall.GetComponentsInChildren<BoxCollider>(true))
            foreach(var rocker in kinds["light"])
            {
                var position=rocker.transform.position;
                var local=box.transform.InverseTransformPoint(position)-box.center;
                // The rocker pivot sits 67 mm proud of the supporting wall.
                if(new Bounds(Vector3.zero,box.size).SqrDistance(local)>.08f*.08f) continue;
                // The backplate is baked into the static ivory finish (style 25).
                // Isolate it before any blast can replace that tile with a cut mesh.
                var plate=new Bounds(position,new Vector3(.13f,.184f,.13f));
                int previous=wallControls.Count;
                foreach(var tile in scenery)
                {
                    if(tile.name!="Wall finish" || !tile.sharedMesh ||
                       !tile.sharedMesh.name.EndsWith("-25",StringComparison.Ordinal) ||
                       !tile.TryGetComponent<Renderer>(out var renderer) || !renderer.bounds.Intersects(plate)) continue;
                    wallControls.Add((wall,rocker,tile,plate));
                }
                if(previous==wallControls.Count) wallControls.Add((wall,rocker,null,plate));
            }
        }

        void DropWallControls(ValleyFixture wall)
        {
            UnboltService(wall);
            foreach(var control in wallControls)
            {
                if(control.wall!=wall) continue;
                if(control.rocker && !control.rocker.Broken)
                {
                    control.rocker.Shutdown();
                    control.rocker.Disable();
                }
                if(control.tile) pendingFinishes.Enqueue((control.tile,control.plate));
            }
        }
    }
}
