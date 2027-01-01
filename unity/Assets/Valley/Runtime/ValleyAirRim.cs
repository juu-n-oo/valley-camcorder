using UnityEngine;

namespace ValleyCamcorder {
    // The district outskirts and the scanned ridges have no ground
    // gameplay volumes. Reuse those exact triangles for aviation probes
    // only, before the renderer drops its CPU copies of the meshes.
    internal sealed class ValleyAirRim : MonoBehaviour {
        const int Layer=Physics.IgnoreRaycastLayer;
        static readonly RaycastHit[] seaLevel=new RaycastHit[24];
        static readonly Collider[] clear=new Collider[24];
        internal static bool FlightObstacle(Collider c)=>c&&
            ((1<<c.gameObject.layer)!=Layer||c.TryGetComponent<ValleyAirRim>(out _));
        internal static void Install(Transform visuals,float reach){
            if(!visuals||visuals.Find("Airspace limits"))return;
            var drawn=visuals.GetComponentsInChildren<MeshFilter>(true);
            var collision=new GameObject("Airspace limits").transform;
            collision.SetParent(visuals,false);
            int pieces=0;
            foreach(var part in drawn){
                var mesh=part.sharedMesh;
                if(!mesh||mesh.vertexCount==0||mesh.GetIndexCount(0)<3||part.GetComponent<Collider>())continue;
                var bounds=mesh.bounds;
                if(reach>0&&(bounds.min.x>reach||bounds.max.x< -reach||bounds.min.z>reach||bounds.max.z< -reach))continue;
                var limit=new GameObject("Air clearance "+mesh.name){layer=2};
                var tr=limit.transform;
                tr.SetParent(collision,false);
                tr.SetPositionAndRotation(part.transform.position,part.transform.rotation);
                if(part.transform!=visuals)tr.localScale=part.transform.localScale;
                limit.AddComponent<ValleyAirRim>();
                var collider=limit.AddComponent<MeshCollider>();
                collider.excludeLayers=Physics.AllLayers;
                collider.sharedMesh=mesh;
                pieces++;
            }
            if(BattleRules.Developer)Debug.Log($"AIR AIRSPACE {visuals.name} sections={pieces}");
        }
        internal static float Altitude(Vector3 point,float ceiling,float pad,Transform ignore=null){
            int count=Physics.RaycastNonAlloc(new Vector3(point.x,ceiling+60,point.z),Vector3.down,
                seaLevel,ceiling+100,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            float result=point.y;
            for(int i=0;i<count;i++){
                var hit=seaLevel[i];
                if(FlightObstacle(hit.collider)&&(!ignore||!hit.transform.IsChildOf(ignore)))result=Mathf.Max(result,hit.point.y+pad);
            }
            return result;
        }
        internal static bool Blocked(Vector3 point,Quaternion rotation,Transform ignore=null){
            int n=Physics.OverlapBoxNonAlloc(point+Vector3.up*6,new Vector3(7,14,11),clear,rotation,
                Physics.AllLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)if(FlightObstacle(clear[i])&&(!ignore||!clear[i].transform.IsChildOf(ignore)))return true;
            return n>=clear.Length;
        }
    }
}
