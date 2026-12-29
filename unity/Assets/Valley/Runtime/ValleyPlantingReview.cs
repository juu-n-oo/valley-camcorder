using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Count real pixels, not just submissions. A player build can keep
        // the shader yet strip instanced draws used only at runtime.
        static Color32[] GardenPixels()
        {
            int w=Screen.width/3,h=Screen.height*2/5;
            var cut=new Texture2D(w,h,TextureFormat.RGB24,false);
            cut.ReadPixels(new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h),0,0,false);
            var data=cut.GetPixels32();
            Destroy(cut);
            return data;
        }

        static int PlantPixels(Color32[] before,Color32[] masked,Color32[] after)
        {
            if(before.Length!=masked.Length||before.Length!=after.Length)return -1;
            static int Distance(Color32 a,Color32 b)=>Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b);
            int hits=0;
            for(int j=0;j<before.Length;j++){
                int jitter=Distance(before[j],after[j]);
                int contrast=Mathf.Min(Distance(before[j],masked[j]),Distance(after[j],masked[j]));
                if(contrast>54+2*jitter)hits++;
            }
            return hits;
        }

        bool canopyPassed;
        IEnumerator ReviewCanopy(ValleyQuarter estate,string folder)
        {
            canopyPassed=false;
            var garden=estate.garden;
            var eof=new WaitForEndOfFrame();
            var weather=player.GetComponent<ValleyWeather>();
            if(weather)weather.SetSky(ValleyWeather.Sky.Fair);
            void Save(string name)=>SaveIndexFrame(folder,"Block-Trees-"+name,null);
            int stable=0,contact=0,invalid=0,seen=0;
            Vector3 Offset(int n)=>Quaternion.Euler(0,30*n,0)*Vector3.forward;
            for(int k=0;k<garden.Count;k++){
                var tr=garden.Stem(k);
                if(!tr)continue;
                var a=garden.Root(k);
                if(!Physics.Raycast(a+Vector3.up*.65f,Vector3.down,out var hit,1.25f,player.interactionMask,QueryTriggerInteraction.Ignore)){
                    invalid++;continue;
                }
                // Recast just beside the trunk to verify the roots are on
                // the actual court floor, including changes in grade.
                if(hit.collider.gameObject==tr.gameObject){
                    if(!Physics.Raycast(a+Vector3.up*.65f+Vector3.right*.39f,Vector3.down,out hit,1.25f,player.interactionMask,QueryTriggerInteraction.Ignore)){
                        invalid++;continue;
                    }
                }
                if(Mathf.Abs(hit.point.y-a.y)<.13f)stable++;
                var line=tr.transform.up*1.02f;
                if(tr.GetComponent<CapsuleCollider>().Raycast(new Ray(a+line+Vector3.right*.92f,Vector3.left),out var side,1.2f)&&side.distance<.91f)contact++;
            }
            bool ok=stable==garden.standing&&contact==garden.standing&&stable>=160&&invalid==0;
            Debug.Log($"CANOPY roots={garden.standing} fit={stable} contact={contact} invalid={invalid} pass={ok}");
            var activeTrees=new int[5];
            var face=new Vector3[5];
            for(int id=0;id<9;id++){
                int pick=-1;
                Vector3 stand=default;
                float near=id<5?5.46f:id<8?1.96f:1.32f;
                var target=estate.transform.position+(id switch{
                    0=>new Vector3(-144,13,196),1=>new Vector3(-193,14,170),
                    2=>new Vector3(37,10,69),3=>new Vector3(-45,10,156),
                    4=>new Vector3(111,12,228),5=>new Vector3(-200,14,86),
                    _=>new Vector3(-124,12,62)});
                float best=1e8f;
                for(int k=0;k<garden.Count;k++){
                    if(garden.Model(k)!=id)continue;
                    var baseAt=garden.Root(k);
                    float distance=(target-baseAt).sqrMagnitude;
                    if(distance>=best)continue;
                    for(int n=0;n<12;n++){
                        if(!GroundStop(baseAt+Offset(n)*near,out var p,out var diff)||diff>1.5f)continue;
                        var eye=p+Vector3.up*1.13f;
                        var aim=baseAt+Vector3.up*(id<5?1.45f:id==8?.18f:.42f);
                        if(Physics.Linecast(eye,aim,out var h,player.interactionMask,QueryTriggerInteraction.Ignore)&&
                            (id>=5||h.transform!=garden.Stem(k).transform))continue;
                        stand=p;pick=k;best=distance;break;
                    }
                }
                if(pick<0){Debug.LogError("CANOPY NO ANGLE "+id);ok=false;continue;}
                var point=garden.Center(pick);
                if(id<5){
                    activeTrees[id]=pick;face[id]=stand;
                    point=Vector3.Lerp(garden.Root(pick),point,.74f);
                }
                var rot=Quaternion.LookRotation(point-stand-Vector3.up*1.17f).eulerAngles;
                player.Warp(stand,rot.y,Mathf.DeltaAngle(0,rot.x));
                yield return null;yield return null;yield return null;yield return eof;
                Save("Branch-"+id);
                var center=player.view.WorldToViewportPoint(point);
                bool front=center.z>0&&Mathf.Abs(center.x-.5f)<.18f&&Mathf.Abs(center.y-.5f)<.22f;
                bool submitted=front&&garden.full>0;
                if(BattleRules.Has("--verify-trees")){
                    float timeScale=Time.timeScale;
                    int changed=-1,area=0;
                    try {
                        Time.timeScale=0;
                        yield return null;yield return eof;
                        var lit=GardenPixels();
                        area=lit.Length;
                        garden.inspectionMask=pick;
                        yield return null;yield return eof;
                        var masked=GardenPixels();
                        garden.inspectionMask=-1;
                        yield return null;yield return eof;
                        changed=PlantPixels(lit,masked,GardenPixels());
                    } finally {
                        garden.inspectionMask=-1;
                        Time.timeScale=timeScale;
                    }
                    bool present=changed>=Mathf.Max(18,area/3600);
                    Debug.Log($"CANOPY pixels frame={id} changed={changed} region={area} visible={present}");
                    submitted&=present;
                }
                if(submitted)seen++;
                Debug.Log($"CANOPY frame={id} item={pick} full={garden.full} total={garden.visible} tris={garden.cost} view={center:F2} front={front}");
            }
            int tipped=0;
            for(int k=0;k<5;k++){
                int id=activeTrees[k];var tree=garden.Stem(id);
                if(!tree||tree.tipped||face[k]==default)continue;
                var anchor=garden.Root(id);
                var toTree=(anchor-face[k]);toTree.y=0;
                var dir=Quaternion.Euler(0,66,0)*toTree.normalized;
                var yaw=Quaternion.LookRotation(toTree).eulerAngles.y+12;
                player.Warp(face[k],yaw,-2);
                yield return null;yield return null;yield return eof;
                var forestBefore=garden.standing;
                var body=tree.GetComponent<CapsuleCollider>();
                var point=anchor+tree.transform.up;
                var ray=new Ray(player.view.transform.position,(point-player.view.transform.position).normalized);
                if(!Physics.Raycast(ray,out var side,10,player.interactionMask,QueryTriggerInteraction.Ignore)||
                    side.collider!=body){Debug.LogWarning("CANOPY blocked "+id);continue;}
                for(int it=0;it<6&&!tree.tipped;it++){
                    player.Facilities.BreachImpact(body,side.point,dir,k==1?.32f:6,0,k!=1);
                }
                yield return new WaitForSeconds(k==1?2.03f:.4f);yield return eof;Save("Bend-"+k);
                float wait=Time.time+5;
                var mass=tree.GetComponent<ValleyFallen>();
                while(mass&&!mass.settled&&Time.time<wait)yield return null;
                yield return eof;Save("Rest-"+k);
                var hub=tree.transform;
                var axis=hub.up;
                bool root=hub.Find("Torn root plate");
                bool touch=mass&&body.Raycast(new Ray(hub.position+axis*mass.span*.62f+Vector3.up*2,Vector3.down),out _,2.4f);
                bool gone=!body.Raycast(ray,out _,10);
                bool linked=mass&&mass.settled&&forestBefore==garden.standing+1&&Vector3.Distance(garden.Root(id),hub.position)<.001f;
                bool good=root&&touch&&gone&&linked;
                Debug.Log($"CANOPY log={id} root={root} touch={touch} clear={gone} linked={linked} tilt={Vector3.Angle(axis,Vector3.up):F2} pass={good}");
                if(good)tipped++;
            }
            canopyPassed=ok&&seen==9&&tipped==5;
            Debug.Log($"CANOPY pass={canopyPassed} views={seen} down={tipped}");
        }
    }
}
