using System.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleyStrategicSmoke : MonoBehaviour
    {
        [Serializable] sealed class RoadData { public ValleyLocation places; }
        string folder;
        readonly List<string> checks=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"--valley-strategic-smoke");
            if(i<0||i+1>=args.Length)return;
            var smoke=new GameObject("Strategic camera smoke").AddComponent<ValleyStrategicSmoke>();
            smoke.folder=args[i+1];smoke.StartCoroutine(smoke.Run());
        }

        bool Assert(bool pass,string message)
        {
            checks.Add((pass?"PASS ":"FAIL ")+message);
            File.WriteAllLines(Path.Combine(folder,"result.txt"),checks);
            if(!pass)Exit(1);
            return pass;
        }

        static bool CheckTrunks(ValleyWorld world,out int tested,out int failed)
        {
            Physics.SyncTransforms();
            int count=0,missing=0;
            var hits=new RaycastHit[16];
            bool Hits(Vector3 center,Vector3 axis,float span)
            {
                int n=Physics.RaycastNonAlloc(center-axis*span,axis,hits,span*1.15f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)
                    if(hits[i].collider.name=="outdoorWood mesh collision")return true;
                return false;
            }
            void Check(ValleyManifest.Tree tree)
            {
                if(ValleyMeasuredRelief.InChannel(world.ExtendedChannel,tree))return;
                count++;
                var center=new Vector3(tree.x,tree.y+.9f,-tree.z);
                float span=tree.height*.024f*tree.width+.24f;
                if(Hits(center,Vector3.forward,span)&&Hits(center,Vector3.right,span))return;
                if(++missing<=5)Debug.LogWarning($"No trunk contact at {center}, height {tree.height}");
            }
            foreach(var tree in world.Map.forestTrees)Check(tree);
            foreach(var tree in world.SurroundingTrees)
                if(world.Map.Walkable(new Vector3(tree.x,tree.y,-tree.z)))Check(tree);
            failed=missing;
            tested=count;
            return count>0&&missing==0;
        }

        bool TraverseSites(ValleyPlayer player)
        {
            var path=ValleyWorld.Bend;
            bool Reach(Vector3 target)
            {
                for(int i=0;i<430;i++)
                {
                    var delta=target-player.transform.position;
                    if(Mathf.Abs(delta.y)>1.2f)break;
                    delta.y=0;
                    if(delta.sqrMagnitude<.023f)return true;
                    var local=player.transform.InverseTransformDirection(delta.normalized);
                    player.Step(.02f,new ValleyPlayer.Controls{move=new Vector2(local.x,local.z)});
                }
                Debug.LogWarning($"Site walk stopped {player.transform.position} toward {target}");
                return false;
            }
            player.Warp(new Vector3(-371.6f,8.45f,-539.22f),0);
            foreach(var point in path)if(!Reach(point))return false;
            if(!Reach(new Vector3(-385,5.6f,-485.9f)))return false;
            for(int j=path.Length-1;j>=0;j--)if(!Reach(path[j]))return false;
            if(!Reach(new Vector3(-371.6f,8.4f,-539.22f)))return false;
            var yard=new Vector3(-371.6f,8.23f,-544.95f);
            if(!Reach(yard)||!Reach(new Vector3(-371.6f,8.4f,-539.22f)))return false;
            player.Warp(new Vector3(-137.95f,6.86f,-488.1f),90);
            for(int j=0;j<14;j++)
                if(!Reach(new Vector3(-137.12f+.29f*j,6.89f+.16f*j,-488.1f)))return false;
            if(!Reach(new Vector3(-132.68f,8.97f,-488.1f)))return false;
            if(!Reach(new Vector3(-130.45f,9.04f,-488.1f)) ||
               !Reach(new Vector3(-132.7f,8.97f,-488.1f)))return false;
            foreach(float x in new[]{-372.6f,-359f})
            {
                player.Warp(new Vector3(x,8.29f,-544.93f),180);
                if(!Reach(new Vector3(x,8.41f,-551.28f)) ||
                   !Reach(new Vector3(x,8.22f,-544.93f)))return false;
            }
            return true;
        }

        static System.Collections.Generic.IEnumerable<(Transform,Vector3,int,int,bool,RaycastHit)> RoofSamples(Transform structures)
        {
            foreach(var center in new[]{new Vector3(-130,8.97f,-488.1f),
                new Vector3(-372.6f,8.22f,-551.3f),new Vector3(-359,8.22f,-551.3f)})
            {
                bool shrineRoof=center.x> -200;
                var building=structures.Find(shrineRoof?"Samseonggak":"Neungundae lodge");
                var roof=building.GetComponent<MeshCollider>();
                for(int u=-2;u<=2;u++)
                for(int v=-2;v<=2;v++)
                {
                    var at=center+building.rotation*new Vector3(u*.91f,7,v*.69f+.08f);
                    bool touched=roof.Raycast(new Ray(at,Vector3.down),out var tile,5);
                    yield return (building,center,u,v,touched,tile);
                }
            }
        }

        bool LandOnRoofs(ValleyPlayer player)
        {
            var body=player.GetComponent<CharacterController>();
            var structures=player.world.transform.Find("Roads, buildings and structures");
            int landed=0;
            foreach(var (building,center,u,v,touched,tile) in RoofSamples(structures))
            {
                if(!touched)return false;
                player.Warp(tile.point+Vector3.up*1.6f,building.eulerAngles.y,35);
                int stable=0;
                for(int tick=0;tick<65;tick++)
                {
                    player.Step(.02f,default);
                    stable=body.isGrounded ? stable+1 : 0;
                }
                var offset=player.transform.position-tile.point;
                if(stable>=15 && Mathf.Abs(offset.y)<.28f && offset.sqrMagnitude<.25f && !player.Swimming)
                    landed++;
                else Debug.LogWarning($"Roof landing {building.name} {center} {u},{v}: offset {offset}, stable {stable}");
                if(u==0 && v==0)Capture(player.view,$"35-roof-{Mathf.RoundToInt(-center.x)}.png");
            }
            return Assert(landed==75,$"Player stable on shrine and both lodge roofs {landed}/75");
        }

        IEnumerator CheckGuestRoutes(ValleyPlayer player)
        {
            var start=player.transform.position;
            float heading=player.transform.eulerAngles.y;
            var structures=player.world.transform.Find("Roads, buildings and structures");
            int panes=0;
            var properties=new MaterialPropertyBlock();
            foreach(var glass in FindObjectsByType<ValleyFixture>().Where(f=>f.kind=="glass"))
            {
                var visual=glass.GetComponentInChildren<MeshRenderer>();
                if(!visual)continue;
                visual.GetPropertyBlock(properties);
                if(properties.GetFloat("_Kind")==84 && visual.GetComponent<MeshCollider>())panes++;
            }
            if(!Assert(panes==144,$"Guest panes retain collision {panes}/144"))yield break;
            var doors=FindObjectsByType<ValleyFixture>(FindObjectsSortMode.None).Where(f=>f.kind=="door").ToArray();
            foreach(string inn in new[]{"muljon","geumseong","geumsadam"})
            foreach(int side in new[]{1,-1})
            {
                var origin=structures.Find(inn+" suite 201");
                float hall=inn=="muljon"?8.15f:inn=="geumseong"?8.55f:7.95f;
                float flight=hall+1.95f;
                player.Warp(origin.TransformPoint(side*hall,-2.68f,0),origin.eulerAngles.y+(side<0?180:0));
                Vector3 Here()=>origin.InverseTransformPoint(player.transform.position);
                bool Reach(float x,float z,float y)
                {
                    for(int step=0;step<150;step++)
                    {
                        var pos=Here();
                        var delta=new Vector2(x-side*pos.x,z-side*pos.z);
                        if(delta.magnitude<.09f&&Mathf.Abs(y-pos.y)<.24f)return true;
                        player.Step(.02f,new ValleyPlayer.Controls{move=delta.magnitude<.09f?Vector2.zero:delta.normalized});
                    }
                    return false;
                }
                bool Flight(int level,int dir)
                {
                    float from=2.76f*level,to=2.76f*(level+dir);
                    return Reach(hall,-3.65f*dir,from)&&Reach(flight,-3.65f*dir,from)
                        &&Reach(flight,3.65f*dir,to)&&Reach(hall,3.65f*dir,to)&&Reach(hall,0,to);
                }
                foreach(int dir in new[]{1,-1})
                for(int level=-dir;level!=dir;level+=dir)
                {
                    bool pass=Flight(level,dir);
                    if(!Assert(pass,$"{inn} stair {side} {level+2} to {level+dir+2} at {Here()}"))yield break;
                }
            }
            var entries=new List<(Transform room,ValleyFixture door,float x,float width)>();
            var initiallyOpen=new List<ValleyFixture>();
            var bathrooms=new List<ValleyFixture>();
            foreach(string id in new[]{"muljon","geumseong","geumsadam"})
            for(int level=2;level<=3;level++)
            for(int n=1;n<=4;n++)
            {
                var room=structures.Find($"{id} suite {level}0{n}");
                var door=doors.FirstOrDefault(f=>{
                    var hinge=room.InverseTransformPoint(f.transform.position);
                    return Mathf.Abs(hinge.y)<.1f && Mathf.Abs(hinge.z+1.41f)<.04f && hinge.x>1.8f && hinge.x<2.4f;
                });
                if(door&&door.opened)initiallyOpen.Add(door);
                if(!Assert(door&&(door.opened||door.Use()),room.name+" entry open"))yield break;
                var bath=doors.FirstOrDefault(f=>{
                    var hinge=room.InverseTransformPoint(f.transform.position);
                    return Mathf.Abs(hinge.y)<.1f && Mathf.Abs(hinge.x-1.95f)<.04f && hinge.z< -6.3f && hinge.z> -6.7f;
                });
                if(bath&&bath.opened)initiallyOpen.Add(bath);
                if(!Assert(bath&&(bath.opened||bath.Use()),room.name+" bathroom open"))yield break;
                bathrooms.Add(bath);
                entries.Add((room,door,room.InverseTransformPoint(door.transform.position).x+.65f,
                    id=="muljon"?7.24f:id=="geumseong"?7.64f:7.04f));
            }
            yield return new WaitForSeconds(.55f);
            Physics.SyncTransforms();
            foreach(var (room,door,x,width) in entries)
            {
                var yaw=room.eulerAngles.y;
                Vector3 At()=>room.InverseTransformPoint(player.transform.position);
                bool Walk(float targetX,float targetZ)
                {
                    for(int i=0;i<100;i++)
                    {
                        var p=At();
                        if(Mathf.Abs(p.y)>.36f)return false;
                        var delta=new Vector2(targetX-p.x,targetZ-p.z);
                        if(delta.magnitude<.095f)return true;
                        player.Step(.02f,new ValleyPlayer.Controls{move=delta.normalized});
                    }
                    return false;
                }
                player.Warp(room.TransformPoint(x,.045f,-.51f),yaw,14);
                bool entered=Walk(x,-3.03f)&&Walk(width-2.18f,-3.03f);
                if(!Assert(entered,$"{room.name} reach vanity {At()}"))yield break;
                if(room.name.EndsWith("201"))
                {
                    for(int i=0;i<12;i++)player.Step(.02f,default);
                    yield return null;
                    yield return null;
                    var mirror=player.world.GetComponent<ValleyGuestMirror>();
                    var avatar=player.GetComponent<ValleyNajin>();
                    if(!Assert(avatar&&avatar.BodyVisible&&mirror.Reflecting(room),
                        room.name+" first person body and mirror"))yield break;
                    Capture(player.view,"27-"+room.name.Split(' ')[0]+"-reflection.png");
                }
                float bathZ=width>7.5f?-6.16f:-5.86f;
                bool visit=Walk(x,-3.03f)&&Walk(x,bathZ)&&Walk(1.34f,bathZ);
                if(!Assert(visit,$"{room.name} enter bathroom {At()}"))yield break;
                if(!Assert(Walk(x,bathZ),$"{room.name} leave bathroom {At()}"))yield break;
                bool left=Walk(x,-3.03f)&&Walk(x,-.51f);
                if(!Assert(left&&door.Use()&&!door.opened,$"{room.name} return to hall and close {At()}"))yield break;
            }
            foreach(var bath in bathrooms)bath.Use();
            player.Warp(start-Vector3.up*.025f,heading);
            yield return new WaitForSeconds(.55f);
            Physics.SyncTransforms();
            foreach(var (room,door,x,width) in entries)
                if(!Assert(Physics.Raycast(room.TransformPoint(x,1,-.51f),-room.forward,out var hit,1.2f)
                    &&hit.collider.GetComponentInParent<ValleyFixture>()==door,room.name+" shut door blocks passage"))yield break;
            foreach(var entry in initiallyOpen)entry.Use();
            yield return new WaitForSeconds(.55f);
        }

        IEnumerator Run()
        {
            Directory.CreateDirectory(folder);
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
            yield return null;yield return null;
            var player=FindAnyObjectByType<ValleyPlayer>();
            var relief=player.world.transform.Find("Scenery beyond the walkable boundary/Interlocking ridges");
            if(!Assert(relief&&relief.GetComponent<MeshFilter>().sharedMesh.name=="Hwayang surrounding ridges from SRTM",
                "Measured regional relief replaces the distant ridge profile"))yield break;
            var tail=relief.parent.GetChild(2).GetComponent<MeshFilter>();
            if(!Assert(tail&&tail.sharedMesh.name=="Downstream channel traced from the extended reference"&&
                       tail.sharedMesh.bounds.size.magnitude>1500,"Traced downstream mesh extends into the regional terrain"))yield break;
            if(!Assert(player.world.OuterTrees.Length>1000,"External terrain has a populated canopy"))yield break;
            var forest=FindAnyObjectByType<ValleyForest>();
            if(!Assert(forest&&forest.NewCanopy,"Three Blender canopy variants load with near leaves, twigs and mid-distance leaves"))yield break;
            if(!Assert(CheckTrunks(player.world,out int tested,out int failed),
                $"Trunk side collision at waist height on both axes ({tested} trees, {failed} misses)"))yield break;
            int added=0,contacts=0;
            foreach(var collider in player.world.GetComponentsInChildren<MeshCollider>())
            {
                if(!collider.sharedMesh||collider.sharedMesh.name!="Grounded reach stone")continue;
                added++;
                var box=collider.bounds;
                var ray=new Ray(box.center+Vector3.up*(box.extents.y+1),Vector3.down);
                if(collider.Raycast(ray,out var hit,box.size.y+2)&&hit.normal.y>0)contacts++;
            }
            if(!Assert(added>0&&contacts==added,$"Reach stone surface contacts ({contacts}/{added})"))yield break;
            var stations=player.world.ExtendedChannel;
            var banks=player.world.Map.river;
            int join=Array.FindIndex(banks,b=>b.z>=banks[^1].z-30);
            int seam=Array.FindIndex(stations,s=>Mathf.Abs(s.z+banks[join].z)<.01f);
            bool aligned=stations.Length>200&&seam>1&&seam+1<stations.Length;
            for(int i=0;i<2&&aligned;i++)
            {
                var station=stations[i];
                var bank=Array.Find(banks,b=>Mathf.Abs(b.z+station.z)<.01f);
                aligned=bank!=null&&Mathf.Abs(station.x-station.w-bank.left)<.02f
                    &&Mathf.Abs(station.x+station.w-bank.right)<.02f;
            }
            if(!Assert(aligned&&Mathf.Abs(stations[seam].w-stations[seam+1].w)<.15f,
                "Both banks match the baked reach and preserve width at the original extension seam"))yield break;
            player.StartValley(false);
            var view=player.StrategicView;
            // Capturing a frame may block for longer than the deployment timer.
            // Keep OnGUI active while advancing simulation time explicitly.
            if(view)view.ManualClock=true;
            if(!Assert(view&&view.Active&&player.Paused&&view.Phase=="Selecting",
                "Normal start enters the real-world overhead view and locks controls"))yield break;
            if(!Application.isBatchMode)yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"00-selection-ui.png"));
            yield return null;
            view.enabled=false;
            var map=player.world.Map;
            var bounds=map.StrategicBounds;
            var probe=bounds.World((bounds.northWest+bounds.southEast)*.5f);
            var outside=bounds.World(bounds.northWest-new Vector2(2,2));
            if(!Assert(map.Walkable(probe)&&!map.Walkable(outside),"Combat bounds use the registered reference rectangle"))yield break;
            if(!Assert(view.AvailableSites==7,"Seven points have dry, collision-checked spawn surfaces (found "+view.AvailableSites+")"))yield break;
            Capture(view.OverviewCamera,"01-overhead.png");
            var overview=view.OverviewCamera;
            var savedPosition=overview.transform.position;
            var savedRotation=overview.transform.rotation;
            var savedSize=overview.orthographicSize;
            overview.transform.SetPositionAndRotation(new Vector3(-413,150,-545),Quaternion.Euler(90,0,0));
            overview.orthographicSize=108;
            Capture(overview,"06-channel.png");
            overview.transform.SetPositionAndRotation(savedPosition,savedRotation);
            overview.orthographicSize=savedSize;
            if(!Assert(view.Select("C"),"Point C can be selected"))yield break;
            view.enabled=true;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"07-countdown.png"));
            yield return null;
            view.enabled=false;
            view.Advance(2);
            if(!Assert(view.Select("C"),"Reselecting a site resets its countdown"))yield break;
            view.Advance(4.98f);
            if(!Assert(view.Phase=="Countdown"&&player.Paused,"Five-second deployment countdown holds gameplay"))yield break;
            view.Advance(.04f);
            view.Advance(.80f);
            var initial=view.OverviewCamera.transform.position;
            view.Advance(2.1f);
            if(!Assert(view.Phase=="Descending"&&view.OverviewCamera.transform.position.y<initial.y,
                "Camera descends through the real scene"))yield break;
            Capture(view.OverviewCamera,"02-descent.png");
            view.Advance(1.5f);
            if(!Assert(player.view.enabled&&player.PlaybackStarted&&!player.Paused&&
                Vector3.Distance(player.transform.position,view.SelectedGround)<.10f,
                "Descent ends at the chosen ground position and restores first-person controls"))yield break;
            Capture(player.view,"03-arrival.png");
            view.enabled=true;
            var groundRotation=player.view.transform.rotation;
            var c=view.Score("C");
            var interrupted=new ValleyStrategicView.Occupation();
            interrupted.Step(true,false,.45f);
            interrupted.Step(false,false,.50f);
            if(!Assert(interrupted.balance==0&&interrupted.owner==0,"Leaving an unfinished point clears progress"))yield break;
            var rival=new GameObject("Temporary occupancy probe");
            rival.transform.position=view.MarkerFor("C");
            view.Advance(view.captureSeconds*.5f);
            if(!Assert(Mathf.Approximately(c.balance,.5f),"C fills halfway on player presence"))yield break;
            view.SetParticipant(rival.transform,true,true);
            view.Advance(view.captureSeconds);
            if(!Assert(c.contested&&Mathf.Approximately(c.balance,.5f),"Contested C holds progress"))yield break;
            view.SetParticipant(rival.transform,true,false);
            view.Advance(view.captureSeconds);
            if(!Assert(c.owner==1,"C secured after rival leaves"))yield break;
            var initialHeading=player.transform.eulerAngles.y;
            player.Warp(view.MarkerFor("D"),0,0);
            view.SetParticipant(rival.transform,true,true);
            view.Advance(view.captureSeconds);
            if(!Assert(c.owner==0&&c.balance==0,"Rival neutralizes C first"))yield break;
            view.Advance(view.captureSeconds);
            if(!Assert(c.owner==-1&&c.balance==-1,"Rival completes cyan capture"))yield break;
            view.SetParticipant(rival.transform,true,false);
            UnityEngine.Object.Destroy(rival);
            player.Warp(view.SelectedGround,initialHeading,0);
            view.Advance(view.captureSeconds*2);
            if(!Assert(c.owner==1,"Player recaptures C"))yield break;
            var marker=view.MarkerFor("D");
            player.view.transform.LookAt(marker);
            int metres=Mathf.RoundToInt(Vector3.Distance(player.transform.position,marker));
            Debug.Log($"Ground UI expected D at {metres} m");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"08-ground-ui.png"));
            yield return null;
            player.view.transform.rotation=groundRotation;
            view.enabled=false;
            if(!Assert(CaptureEnvironment(player,forest),"The ground camera renders the replacement canopy LOD"))yield break;
            yield return CheckGuestRoutes(player);
            player.Step(.02f,new ValleyPlayer.Controls{range=true});
            if(!Assert(player.InRange,"Normal practice entrance"))yield break;
            var bear=player.attendants[0];
            var bunny=player.attendants[1];
            if(!Assert(bear && bunny && !bear.Rabbit && bunny.Rabbit && bear.CostumeParts==15 &&
                bunny.CostumeParts==15 && bear.Health==100 && bunny.Health==100,
                "Both directory mascots loaded on articulated rigs"))yield break;
            var savedEye=player.view.transform.position;
            var savedLook=player.view.transform.rotation;
            void Portrait(ValleyCharacterDemo model,string file,float angle,float distance,float elevation)
            {
                var centre=model.Position+Vector3.up*elevation;
                var arm=Quaternion.AngleAxis(angle,Vector3.up)*model.Figure.forward;
                player.view.transform.SetPositionAndRotation(centre+arm*distance,Quaternion.LookRotation(-arm));
                Capture(player.view,file+".png");
            }
            Portrait(bear,"58-bear",0,2.15f,1.03f);
            Portrait(bunny,"59-rabbit",0,2.15f,1.03f);
            Portrait(bear,"60-profile",87,2.15f,1.03f);
            Portrait(bunny,"61-back",180,2.15f,1.03f);
            Portrait(bear,"62-print",-22,1.13f,1.46f);
            player.view.transform.SetPositionAndRotation(savedEye,savedLook);
            var startBear=bear.Position;
            player.Warp(startBear+Vector3.forward*3.4f,180);
            Physics.SyncTransforms();
            for(int frame=0;frame<80&&!bear.Running;frame++)
            {
                bear.AdvancePatrol(.02f);
                Physics.SyncTransforms();
            }
            if(!Assert(bear.Running,$"Approaching player blends into running cycle {startBear} to {bear.Position} near {player.transform.position}"))yield break;
            Portrait(bear,"63-run",63,2.45f,1.02f);
            player.Warp(ValleyManifest.Point(player.world.Map.rangeSpawn),0);
            for(int frame=0;frame<55 && Vector3.Distance(startBear,bear.Position)<.19f;frame++)yield return null;
            if(!Assert(Vector3.Distance(startBear,bear.Position)>.13f,"Mascot walks on the lane"))yield break;
            bear.ReactToImpact(bear.Pelvis.position,Vector3.right,7);
            if(!Assert(!bear.Fallen&&bear.Health<100&&bear.ImpactBlend>0,"Mascot flinch and partial health"))yield break;
            bear.ReactToImpact(bear.Pelvis.position,Vector3.right,19);
            if(!Assert(bear.Fallen&&bear.Health==0,"Mascot ragdoll handoff"))yield break;
            player.AdvanceAttendants(player.practiceRagdollSeconds+.1f);
            if(!Assert(!player.attendants[0] && player.attendants[1]==bunny,"Only fallen slot cleared"))yield break;
            yield return null;
            player.AdvanceAttendants(player.practiceRespawnSeconds+.1f);
            if(!Assert(player.attendants[0] && player.attendants[0].Health==100 &&
                player.world.Map.InRange(player.attendants[0].Position) && player.attendants[1]==bunny,
                "Replacement grounded and population restored"))yield break;
            for(int frame=0;frame<8 && player.InRange;frame++)
                player.Step(.02f,new ValleyPlayer.Controls{range=true});
            if(!Assert(!player.InRange&&!player.attendants[0]&&!player.attendants[1],
                "Leaving practice clears both slots"))yield break;
            var paving=player.world.GetComponent<ValleyPavingEdges>();
            if(!Assert(paving&&paving.RebuiltTiles>0&&paving.RebuiltEntrances>0,
                $"Paving active on {paving?.RebuiltTiles} tiles including {paving?.RebuiltEntrances} entrances"))yield break;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--valley-forest-walk")>=0)
            {
                if(!Assert(forest.CrossFade&&forest.ReplacedShrubCards>0,
                    $"Blender far canopy and {forest.ReplacedShrubCards} rounded shrub replacements are active"))yield break;
                if(!Assert(WalkPastCanopy(player,forest),"Player walked a continuous ground route through both canopy distance bands"))yield break;
            }
            if(!Assert(TraverseSites(player),"Road and yard round trip, upper stairs, shrine and both lodge interiors"))yield break;
            if(!LandOnRoofs(player))yield break;
            if(!Assert(player.world.ClearingCount>0 && forest.CourtyardTufts>0,
                $"Courtyards: {player.world.ClearingCount} trees cleared, {forest.CourtyardTufts} low grass clumps"))yield break;
            foreach(var name in new[]{"Mandongmyo inner gate","Muljon shop","Geumsadam barbecue shelter"})
            {
                var place=player.world.transform.Find("Roads, buildings and structures/"+name);
                if(!Assert(place && place.GetComponent<MeshCollider>(),name+" loaded"))yield break;
                bool gate=name=="Mandongmyo inner gate";
                bool shop=name=="Muljon shop";
                if(!gate)
                {
                    var deck=place.GetComponent<MeshCollider>();
                    int clear=0;
                    for(int ix=-5;ix<=5;ix++)
                    for(int iz=-4;iz<=4;iz++)
                    {
                        var ray=new Ray(place.TransformPoint(ix*.5f,1.98f,iz*.47f),Vector3.down);
                        if(Physics.Raycast(ray,out var floor,2.2f,Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore) && floor.collider==deck)clear++;
                    }
                    if(!Assert(clear==99,$"{name} deck or furniture exposed {clear}/99"))yield break;
                }
                float start=gate?-5:-3.35f, end=gate?2.38f:shop?.87f:2.98f;
                player.Warp(place.TransformPoint(0,gate?-.38f:.26f,start),place.eulerAngles.y);
                bool Cross(float target,int direction)
                {
                    for(int i=0;i<230;i++)
                    {
                        var p=place.InverseTransformPoint(player.transform.position);
                        if(Mathf.Abs(p.x)>.44f || Mathf.Abs(p.y)>1.5f)return false;
                        if(direction*(p.z-target)>=0)return true;
                        player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up*direction});
                    }
                    return false;
                }
                if(!Assert(Cross(end,1) && Cross(start+.3f,-1),
                    $"{name} round trip {place.InverseTransformPoint(player.transform.position)}"))yield break;
            }
            foreach(var label in new[]{"Muljon street elevation","Geumsadam street elevation",
                "Muljon drinks","Seonggongmun plaque","Yangchumun detailing",
                "Mandongmyo painted frontage","East hall timber","West hall timber",
                "Lecture hall timber","Muljon covered walk","Geumsadam covered walk"})
            {
                var part=player.world.transform.Find("Roads, buildings and structures/"+label);
                if(!Assert(part && part.GetComponent<MeshCollider>() && part.GetComponent<MeshRenderer>().enabled,
                    label+" loaded"))yield break;
            }
            var buildings=player.world.transform.Find("Roads, buildings and structures");
            var line=buildings.Find("Unyeongdam buoy line");
            var bluff=buildings.Find("Unyeongdam buttresses");
            var sheds=buildings.Find("C hillside sheds");
            if(!Assert(line && bluff && sheds && buildings.Find("C market gardens"),"C farm and pool assets loaded"))yield break;
            float startHeight=line.position.y;
            float excursion=0;
            for(int i=0;i<10;i++)
            {
                yield return null;
                excursion=Mathf.Max(excursion,Mathf.Abs(line.position.y-startHeight));
            }
            if(!Assert(excursion>.00001f && excursion<.07f,"Buoys and rope move together near the waterline"))yield break;
            int afloat=0;
            for(int i=-4;i<=4;i++)
            {
                var centre=line.TransformPoint(.66f*Mathf.Sin(i*.64f),.071f,4*i);
                float water=player.world.Map.WaterLevel(centre);
                if(Mathf.Abs(centre.y-water)<.155f && player.world.Map.RiverAbove(centre-Vector3.up*.35f))afloat++;
            }
            if(!Assert(afloat==9,$"White floats inside pool {afloat}/9"))yield break;
            int wallContacts=0;
            foreach(int z in new[]{20,25,30,35,40,45,50,54})
            {
                var ray=new Ray(new Vector3(0,2,z),Vector3.right);
                if(bluff.GetComponent<MeshCollider>().Raycast(ray,out var wall,35)&&wall.distance>12)wallContacts++;
            }
            if(!Assert(wallContacts==8,$"Bluff collision profile {wallContacts}/8"))yield break;
            foreach(float z in new[]{-77f,-89f})
            {
                var ray=new Ray(new Vector3(-66,14,z),Vector3.down);
                if(!Assert(sheds.GetComponent<MeshCollider>().Raycast(ray,out var roof,8) && roof.point.y>7,
                    $"C outbuilding roof at {z}"))yield break;
            }
            player.Warp(new Vector3(-36,4.35f,-83),-90);
            for(int i=0;i<590 && player.transform.position.x> -62;i++)
                player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});
            if(!Assert(player.transform.position.x<=-62 && Mathf.Abs(player.transform.position.z+83)<1,
                $"Walk from C lane to hillside yard {player.transform.position}"))yield break;
            if(!Assert(buildings.Find("Unyeongdam pines"),"Ledge pines loaded"))yield break;
            foreach(float z in new[]{-77f,-89f})
            {
                player.Warp(new Vector3(-61,z==-77f?5.35f:3.67f,z),-90);
                for(int i=0;i<170 && player.transform.position.x> -65.6f;i++)
                    player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});
                var foot=player.transform.position;
                if(!Assert(foot.x<=-65.5f && Mathf.Abs(foot.y-(z==-77f?6.26f:5.14f))<.23f,
                    $"Walk up C shed steps {foot}"))yield break;
            }
            var shelter=player.world.transform.Find("Roads, buildings and structures/Geumsadam barbecue shelter");
            var furniture=shelter.GetComponent<MeshCollider>();
            int surfaces=0;
            foreach(float x in new[]{-1.48f,1.48f})
            foreach(float z in new[]{-.82f,0,.82f})
            {
                var ray=new Ray(shelter.TransformPoint(x+.43f,1.61f,z+.11f),Vector3.down);
                if(furniture.Raycast(ray,out var contact,1.5f) &&
                   Mathf.Abs(shelter.InverseTransformPoint(contact.point).y-(z==0?.8435f:.4985f))<.012f)
                    surfaces++;
            }
            if(!Assert(surfaces==6,"Geumsadam table and bench top contacts "+surfaces+"/6"))yield break;
            foreach(var id in new[]{"gate","muljon","geumsadam"})
            {
                var site=Array.Find(player.world.Map.landmarks,l=>l.id==id);
                var pos=ValleyManifest.Point(site.at);
                var rot=ValleyManifest.Turn(site.yaw);
                bool gate=id=="gate";
                float start=gate?-3.5f:-11.7f;
                float end=gate?2.5f:-7.76f;
                player.Warp(pos+rot*new Vector3(0,.22f,start),rot.eulerAngles.y);
                Vector3 LocalPoint()=>Quaternion.Inverse(rot)*(player.transform.position-pos);
                bool WalkTo(float z,int sign)
                {
                    for(int n=0;n<210;n++)
                    {
                        var here=LocalPoint();
                        if(Mathf.Abs(here.x)>.44f || Mathf.Abs(here.y)>1.3f)return false;
                        if((here.z-z)*sign>=0)return true;
                        player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up*sign});
                    }
                    return false;
                }
                bool entered=WalkTo(end,1);
                if(!Assert(entered && WalkTo(start+.25f,-1),$"{id} front route {entered} {LocalPoint()}"))yield break;
            }
            var pantry=player.world.transform.Find("Roads, buildings and structures/Geumseong shared pantry");
            if(!Assert(pantry && pantry.GetComponent<MeshCollider>(),"Geumseong shared pantry loaded"))yield break;
            foreach(int direction in new[]{1,-1})
            {
                player.Warp(pantry.TransformPoint(-3.1f*direction,.23f,-.51f),pantry.eulerAngles.y+90*direction);
                for(int tick=0;tick<200 && pantry.InverseTransformPoint(player.transform.position).x*direction<3;tick++)
                    player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});
                var exit=pantry.InverseTransformPoint(player.transform.position);
                if(!Assert(exit.x*direction>=3 && Mathf.Abs(exit.y)<.55f && Mathf.Abs(exit.z+.51f)<.22f,
                    $"Walk across pantry aisle {exit}"))yield break;
            }
            var study=player.world.transform.Find("Roads, buildings and structures/Amseojae");
            var screens=study.GetComponentsInChildren<ValleyFixture>();
            player.Warp(study.TransformPoint(0,-.28f,-3.65f),study.eulerAngles.y);
            bool ToggleScreens()
            {
                foreach(var panel in screens)if(!panel.Use())return false;
                return screens.Length==2;
            }
            Capture(player.view,"16-study-closed.png");
            if(!Assert(ToggleScreens(),"Both Amseojae screens accept interaction"))yield break;
            yield return new WaitForSeconds(.55f);
            Physics.SyncTransforms();
            for(int step=0;step<85 && study.InverseTransformPoint(player.transform.position).z< -1;step++)
                player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});
            var roomPoint=study.InverseTransformPoint(player.transform.position);
            Capture(player.view,"16-study-room.png");
            if(!Assert(roomPoint.z> -1.2f && Mathf.Abs(roomPoint.y)<.2f,
                $"Walk up Amseojae steps into room {roomPoint}"))yield break;
            if(!Assert(ToggleScreens(),"Close Amseojae screens from inside"))yield break;
            yield return new WaitForSeconds(.55f);
            if(!Assert(Array.TrueForAll(screens,s=>(s.transform.localPosition-s.closedAt).sqrMagnitude<.001f),
                "Amseojae screens return to jambs"))yield break;
            if(!Assert(ToggleScreens(),"Reopen screens to leave"))yield break;
            yield return new WaitForSeconds(.55f);
            Physics.SyncTransforms();
            for(int step=0;step<85 && study.InverseTransformPoint(player.transform.position).z> -3.65f;step++)
                player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.down});
            var landing=study.InverseTransformPoint(player.transform.position);
            if(!Assert(landing.z< -3.55f && landing.y> -1,$"Walk back down Amseojae steps {landing}"))yield break;
            player.Warp(outside,0,0);
            player.TickCombatBoundary(0);
            if(!Assert(player.CombatBoundary.Active&&player.CombatBoundary.Seconds==10,"Leaving the new rectangle starts the ten-second warning"))yield break;
            player.Warp(view.SelectedGround,0,0);
            player.TickCombatBoundary(.01f);
            if(!Assert(!player.CombatBoundary.Active,"Re-entering cancels the warning"))yield break;
            player.Warp(outside,0,0);
            player.TickCombatBoundary(9.99f);
            if(!Assert(player.Health>0&&player.CombatBoundary.Seconds==1,"Player survives until the new rectangle's deadline"))yield break;
            player.TickCombatBoundary(.02f);
            if(!Assert(player.Health==0&&player.CombatBoundary.Expired,"New rectangle kills the player after ten seconds"))yield break;
            player.Step(.02f,default);
            var najin=player.GetComponent<ValleyNajin>();
            bool checkedRewind=false;
            var deadline=Time.realtimeSinceStartup+player.sound.RewindDuration+1;
            while(!view.Active&&Time.realtimeSinceStartup<deadline)
            {
                if(checkedRewind)player.Spectate(.03f,true);
                else player.Step(.03f,default);
                yield return null;
                if(!checkedRewind&&player.Rewinding&&!view.Active)
                {
                    checkedRewind=true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder,"09-spectator.png"));
                    if(!Assert(najin&&!najin.BodyVisible,"Najin body hidden during recorded rewind"))yield break;
                }
            }
            if(!Assert(view.Phase=="Ascending"&&player.Paused,"Original death flow hands off to continuous ascent"))yield break;
            if(!Assert(checkedRewind&&najin&&!najin.BodyVisible,"No body through handoff to aerial camera"))yield break;
            view.Advance(4);
            if(!Assert(view.Phase=="Selecting"&&view.Select("SW HQ"),"Ascent returns to a fresh HQ choice"))yield break;
            view.Advance(6);view.Advance(1);view.Advance(4);
            if(!Assert(player.Health==100&&!player.Rewinding&&!player.Paused&&map.Walkable(player.transform.position),
                "Second deployment restores the player at HQ"))yield break;
            yield return null;
            if(!Assert(najin.BodyVisible,"Najin returns after redeployment"))yield break;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--valley-preset-benchmark")>=0)
                yield return BenchmarkPresets(player,forest);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--valley-summer-film")>=0)
                yield return CaptureSummerFilm(player);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--valley-bend-ride")>=0)
            {
                yield return RideBend(player);
                if(!ridePassed)yield break;
            }
            Exit(0);
        }

        // Static Starex model, body dimensions from starex-models.js and axle anchors from starex-datums23.json.
        bool VanClearance(MeshCollider road)
        {
            var path=ValleyWorld.Bend;
            int poses=0,contacts=0,blocked=0;
            for(int j=1;j<path.Length;j++)
            {
                var a=path[j-1];
                var b=path[j];
                int n=Mathf.CeilToInt(Vector3.Distance(a,b)/.25f);
                for(int k=0;k<n;k++)
                {
                    var p=Vector3.Lerp(a,b,(k+.5f)/n);
                    if(Vector3.Distance(p,path[0])<2.4f || Vector3.Distance(p,path[^1])<2.4f)continue;
                    var rotation=Quaternion.LookRotation(b-a);
                    poses++;
                    foreach(float x in new[]{-.81f,.81f})
                    foreach(float z in new[]{-1.465f,1.345f})
                    {
                        var tire=p+rotation*new Vector3(x,0,z);
                        if(road.Raycast(new Ray(tire+Vector3.up,Vector3.down),out var hit,2)
                            && Mathf.Abs(tire.y-hit.point.y)<.18f)contacts++;
                    }
                    if(Physics.CheckBox(p+rotation*Vector3.up*1.1175f,new Vector3(.91f,.8675f,2.355f),
                        rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    {
                        if(blocked==0)
                            foreach(var item in Physics.OverlapBox(p+rotation*Vector3.up*1.1175f,
                                new Vector3(.91f,.8675f,2.355f),rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                                Debug.LogWarning($"First van obstruction {p}: {item.name}");
                        blocked++;
                    }
                }
            }
            return Assert(poses>200 && contacts==poses*4 && blocked==0,
                $"Starex clearance {poses} poses, {contacts}/{poses*4} tire points, {blocked} blocked");
        }

        // Check the real route without repositioning the rider between stations.
        bool AssertRouteSurface(Vector3 at,out Vector3 point)
        {
            bool found=Physics.Raycast(at,Vector3.down,out var hit,13,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            point=hit.point;
            if(!found)Assert(false,$"Missing approach surface at {at}");
            return found;
        }

        bool ridePassed;
        IEnumerator RideBend(ValleyPlayer player)
        {
            var road=JsonUtility.FromJson<RoadData>(Resources.Load<TextAsset>("ValleyMap/Fixtures").text).places.Approach;
            var route=new List<Vector3>();
            for(int i=ValleyWorld.Bend.Length-1;i>0;i--)route.Add(ValleyWorld.Bend[i]);
            for(int i=0;i<road.Length;i+=2)
            {
                var p=new Vector3(road[i],10,road[i+1]);
                // The original construction fence spans the centreline at station 24.
                // Follow the north shoulder without disabling or teleporting through the fence.
                float along=Mathf.Abs(p.x+311.19259f);
                if(along<10)p.z+=3.95f*Mathf.SmoothStep(1,0,Mathf.InverseLerp(1,10,along));
                if(!AssertRouteSurface(p,out var point))yield break;
                route.Add(point);
            }
            var path=route.ToArray();
            if(!Assert(path.Length==99,"All 90 approach stations and 9 bend stations loaded"))yield break;
            var bike=FindAnyObjectByType<ValleyBicycle>();
            if(!Assert(bike && bike.CanRide,"Scene bicycle ready for Hwayangdong"))yield break;
            player.enabled=false;
            Time.timeScale=5;
            var tick=new WaitForFixedUpdate();
            var trace=new List<string>{"tick,x,y,z,speed,contact"};
            for(int direction=0;direction<2;direction++)
            {
                if(direction==1)Array.Reverse(path);
                var heading=(path[1]-path[0]).normalized;
                bike.StopControls();
                bike.Body.interpolation=RigidbodyInterpolation.None;
                bike.transform.SetPositionAndRotation(path[0]+Vector3.up*.08f,Quaternion.LookRotation(-heading));
                bike.Body.position=path[0]+Vector3.up*.08f;
                bike.Body.rotation=Quaternion.LookRotation(-heading);
                bike.Body.linearVelocity=bike.Body.angularVelocity=Vector3.zero;
                Physics.SyncTransforms();
                bike.Body.WakeUp();
                if(direction==0)
                {
                    yield return tick;
                    player.PlayTape(false);
                    player.Warp(bike.transform.position+bike.Right*.78f,Quaternion.LookRotation(heading).eulerAngles.y,0);
                    player.Step(.02f,default);
                    player.Step(.02f,new ValleyPlayer.Controls{range=true});
                }
                if(!Assert(player.Bicycle==bike,$"Rider mounted at {bike.transform.position}"))yield break;
                var prior=bike.Body.position;
                int target=1,ground=0,total=0;
                float peak=0;
                for(int i=0;i<13000;i++)
                {
                    yield return tick;
                    if(!player.Bicycle)break;
                    if(i%600==0)Debug.Log($"Approach {direction} {target} at {bike.Body.position} speed {bike.Speed}");
                    var at=bike.Body.position;
                    var delta=path[target]-at;
                    delta.y=0;
                    if(delta.magnitude<(target==path.Length-1?1.2f:1.65f))
                    {
                        if(++target==path.Length)break;
                        delta=path[target]-at;
                        delta.y=0;
                    }
                    var turn=Mathf.Clamp(Vector3.SignedAngle(bike.Forward,delta,Vector3.up)/27,-1,1);
                    float speed=bike.Speed;
                    peak=Mathf.Max(peak,speed);
                    int contact=(bike.wheels[0].isGrounded?1:0)+(bike.wheels[1].isGrounded?1:0);
                    if(bike.Ready){total++;if(contact==2)ground++;}
                    if(i%10==0)trace.Add(FormattableString.Invariant($"{i},{at.x:F3},{at.y:F3},{at.z:F3},{speed:F2},{contact}"));
                    if(i>400 && speed<.05f && i%100==0 && trace.Count>5 &&
                        (bike.Body.position-prior).sqrMagnitude<.01f)break;
                    if(i%100==0)prior=bike.Body.position;
                    player.Step(Time.fixedDeltaTime,new ValleyPlayer.Controls{move=new Vector2(turn,speed<4?1:speed>5?-1:0)});
                }
                File.WriteAllLines(Path.Combine(folder,"bend-"+direction+".csv"),trace);
                trace.RemoveRange(1,trace.Count-1);
                if(!Assert(target==path.Length && total>0 && ground>.85f*total,
                    $"Bike {direction} reached {target}/{path.Length}, two wheels {ground}/{total}, peak {peak:F2} m/s, end {bike.Body.position}"))yield break;

            }
            Time.timeScale=1;
            ridePassed=true;
        }

        IEnumerator BenchmarkPresets(ValleyPlayer player,ValleyForest forest)
        {
            var tape=FindAnyObjectByType<ValleyTape>();
            var camera=player.view;
            var previous=camera.transform.rotation;
            var trees=player.world.Map.forestTrees;
            var eye=camera.transform.position;
            // Face a hillside from the same deployed player position for all four measurements.
            var target=Array.Find(trees,t=>Vector3.Distance(eye,new Vector3(t.x,t.y,-t.z))>160 &&
                Vector3.Distance(eye,new Vector3(t.x,t.y,-t.z))<220);
            var aim=target==null?previous:Quaternion.LookRotation(new Vector3(target.x,target.y+target.height*.65f,-target.z)-eye);
            var rows=new List<string>{"view,preset,width,height,frames,mean_ms,p95_ms,fps,near_instances,far_instances,render_scale,gpu"};
            var targetTexture=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var request=new RenderPipeline.StandardRequest{destination=targetTexture};
            var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
            var previousActive=RenderTexture.active;
            var previousRect=camera.rect;
            var previousPosition=camera.transform.position;
            var bank=Array.Find(player.world.Map.river,row=>row.z>=485);
            var riverEye=new Vector3((bank.left+bank.right)*.5f+7,2.1f,-bank.z+14);
            try
            {
                foreach(var scene in new[]{"forest","river"})
                {
                    string[] names={"LOW","MEDIUM","HIGH","ULTRA"};
                    for(int preset=0;preset<names.Length;preset++)
                    {
                        tape.SelectGraphicsPreset(preset);
                        var samples=new List<double>();
                        for(int i=0;i<80;i++)
                        {
                            yield return null;
                            camera.transform.SetPositionAndRotation(scene=="forest"?eye:riverEye,scene=="forest"?aim:
                                Quaternion.LookRotation(new Vector3(-11,-1.2f,-28)));
                            camera.rect=new Rect(0,0,1,1);
                            var start=Time.realtimeSinceStartupAsDouble;
                            RenderPipeline.SubmitRenderRequest(camera,request);
                            RenderTexture.active=targetTexture;
                            // Synchronize the GPU before timing ends, even when the editor game view is hidden.
                            pixel.ReadPixels(new Rect(960,540,1,1),0,0,false);
                            if(i>=20)samples.Add((Time.realtimeSinceStartupAsDouble-start)*1000);
                            RenderTexture.active=previousActive;
                        }
                        double total=0;
                        foreach(var value in samples)total+=value;
                        samples.Sort();
                        double mean=total/samples.Count;
                        var pipeline=GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                        rows.Add(FormattableString.Invariant($"{scene},{names[preset]},1920,1080,{samples.Count},{mean:F2},{samples[56]:F2},{1000/mean:F1},{forest.VisibleNear},{forest.VisibleFar},{pipeline.renderScale:F2},{SystemInfo.graphicsDeviceName}"));
                        File.WriteAllLines(Path.Combine(folder,"graphics-presets.csv"),rows);
                        Capture(camera,scene+"-"+names[preset]+".png");
                    }
                }
            }
            finally
            {
                tape.SelectGraphicsPreset(2);
                camera.transform.SetPositionAndRotation(previousPosition,previous);
                camera.rect=previousRect;
                RenderTexture.active=previousActive;
                Destroy(pixel);
                RenderTexture.ReleaseTemporary(targetTexture);
            }
        }

        IEnumerator CaptureSummerFilm(ValleyPlayer player)
        {
            var camera=player.view;
            var previousStep=Time.captureDeltaTime;
            var original=camera.transform.position;
            var rotation=camera.transform.rotation;
            float fov=camera.fieldOfView;
            var bank=Array.Find(player.world.Map.river,row=>row.z>=485);
            var riverEye=new Vector3((bank.left+bank.right)*.5f+7,2.1f,-bank.z+14);
            Directory.CreateDirectory(Path.Combine(folder,"film"));
            try
            {
                Time.captureDeltaTime=1f/16;
                camera.fieldOfView=62;
                for(int i=0;i<96;i++)
                {
                    yield return null;
                    float t=Mathf.SmoothStep(0,1,i/95f);
                    camera.transform.SetPositionAndRotation(riverEye,
                        Quaternion.Slerp(Quaternion.LookRotation(new Vector3(-11,-1.2f,-28)),
                            Quaternion.LookRotation(-RenderSettings.sun.transform.forward),t));
                    Capture(camera,$"film/frame-{i:D3}.png");
                }
            }
            finally
            {
                camera.transform.SetPositionAndRotation(original,rotation);
                camera.fieldOfView=fov;
                Time.captureDeltaTime=previousStep;
            }
        }

        bool CaptureEnvironment(ValleyPlayer player,ValleyForest forest)
        {
            var camera=player.view;
            var eye=camera.transform.position;
            var facing=camera.transform.rotation;
            var fov=camera.fieldOfView;
            bool nearCanopy=false;
            try
            {
                var map=player.world.Map;
                var shrine=Array.Find(map.landmarks,landmark=>landmark.id=="shrine");
                var reference=ValleyManifest.Point(shrine.at);
                ValleyManifest.Tree subject=null;
                float closest=float.PositiveInfinity;
                foreach(var candidate in map.forestTrees)
                {
                    if(candidate.height<4||candidate.height>7)continue;
                    float distance=(new Vector2(candidate.x,-candidate.z)-new Vector2(reference.x-24,reference.z+23)).sqrMagnitude;
                    if(distance>=closest)continue;
                    closest=distance;
                    subject=candidate;
                }
                if(subject!=null)
                {
                    var trunk=new Vector3(subject.x,subject.y,-subject.z);
                    camera.fieldOfView=54;
                    var forestEye=trunk+new Vector3(1.8f,1.62f,-2.5f);
                    camera.transform.SetPositionAndRotation(forestEye,
                        Quaternion.LookRotation(trunk+Vector3.up*(subject.height*.62f)-forestEye));
                    Capture(camera,"04-ground-canopy.png");
                    nearCanopy=forest.VisibleNear>0;
                }
                camera.fieldOfView=62;
                var bank=Array.Find(map.river,row=>row.z>=485);
                var riverEye=new Vector3((bank.left+bank.right)*.5f+7,2.1f,-bank.z+14);
                camera.transform.SetPositionAndRotation(riverEye,
                    Quaternion.LookRotation(new Vector3(-11,-1.2f,-28)));
                Capture(camera,"05-ground-river.png");
                var terrain=new ValleyGroundSurface();
                foreach(var filter in player.world.transform.Find("Terrain").GetComponentsInChildren<MeshFilter>())terrain.Add(filter);
                void RoadView(string file,Vector3 eye,Vector3 target)
                {
                    terrain.Sample(eye,out float height);
                    eye.y=height+1.65f;
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                    Capture(camera,file+".png");
                }
                RoadView("15-road-south",new Vector3(-283,11,-522),new Vector3(-299,20,-558));
                RoadView("15-road-north",new Vector3(-252,10,-514),new Vector3(-266,15,-490));
                RoadView("15-soil",new Vector3(-152,9,-476),new Vector3(-149,6,-475));
                RoadView("15-court",new Vector3(-158,7,-475),new Vector3(-140,9,-477));
                var eaves=player.world.transform.Find("Roads, buildings and structures/Chaeun painted eaves");
                if(!Assert(eaves && eaves.GetComponent<MeshRenderer>().enabled &&
                    eaves.GetComponent<MeshFilter>().sharedMesh.bounds.size.x>10,"Painted hall rafters loaded"))return false;
                var hallEye=eaves.TransformPoint(1.92f,1.6f,-5.65f);
                camera.transform.SetPositionAndRotation(hallEye,Quaternion.LookRotation(
                    eaves.TransformPoint(1.05f,2,-3.4f)-hallEye));
                Capture(camera,"18-hall.png");
                RoadView("17-pagoda",new Vector3(-158,7,-485),new Vector3(-148,9,-479));
                var tower=player.world.transform.Find("Roads, buildings and structures/Chaeun stone pagoda");
                if(!Assert(tower && tower.GetComponent<MeshCollider>().Raycast(
                    new Ray(tower.position+Vector3.up*7,Vector3.down),out var cap,3)
                    && cap.point.y>tower.position.y+4.7f,"Chaeun courtyard pagoda finial contact"))return false;
                void SiteView(string file,Vector3 eye,Vector3 focusAt)
                {
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focusAt-eye));
                    Capture(camera,file+".png");
                }
                var woods=player.world.GetComponentInChildren<ValleyForest>().PracticeWoods;
                var practiceFloor=new ValleyGroundSurface();
                foreach(var tile in player.world.transform.Find("Terrain").GetComponentsInChildren<MeshFilter>())
                    if(tile.GetComponent<MeshRenderer>().bounds.max.x>1200)practiceFloor.Add(tile);
                int seatedTrees=0;
                foreach(var stem in woods)
                {
                    var rootPoint=new Vector3(stem.x,stem.y,-stem.z);
                    if(!player.world.Map.InRange(rootPoint) && practiceFloor.Sample(rootPoint,out var floorY)
                        && Mathf.Abs(floorY-stem.y)<.025f)seatedTrees++;
                }
                if(!Assert(woods.Length>600 && seatedTrees==woods.Length,
                    $"Practice woodland outside clearing and grounded {seatedTrees}/{woods.Length}"))return false;
                int originalTrees=0,groundedOriginals=0;
                foreach(var stem in player.world.Map.forestTrees)
                {
                    if(Mathf.Abs(stem.x-1320)>84 || Mathf.Abs(stem.z-128)>84)continue;
                    originalTrees++;
                    var baseAt=new Vector3(stem.x,stem.y,-stem.z);
                    if(practiceFloor.Sample(baseAt,out var baseY) && Mathf.Abs(baseY-stem.y)<.0251f)
                        groundedOriginals++;
                }
                if(!Assert(originalTrees>0 && groundedOriginals==originalTrees,
                    $"Existing practice trees grounded {groundedOriginals}/{originalTrees}"))return false;
                SiteView("56-woods",new Vector3(1320,5.76f,-150),new Vector3(1337,9,-100));
                SiteView("57-woods",new Vector3(1349,5.76f,-133),new Vector3(1375,11,-140));
                int visiblePractice=player.world.GetComponentInChildren<ValleyForest>().VisiblePracticeTrees;
                if(!Assert(visiblePractice>0 && visiblePractice<=woods.Length+originalTrees,
                    $"Clearing uses its own tree instances {visiblePractice}"))return false;
                SiteView("47-road",new Vector3(-65,125,-155),new Vector3(-65,0,-155.1f));
                SiteView("48-fields",new Vector3(-74,67,-96),new Vector3(-74,0,-96.1f));
                SiteView("49-pool",new Vector3(-6,56,39),new Vector3(-6,0,38.9f));
                SiteView("50-wall",new Vector3(-32,2.3f,35),new Vector3(22,9,38));
                SiteView("51-bluff",new Vector3(-4,1.39f,40),new Vector3(23,8,36));
                SiteView("52-buoys",new Vector3(4,1.01f,31),new Vector3(9,.1f,36));
                SiteView("53-yard",new Vector3(-47,6.33f,-83),new Vector3(-66,6.81f,-82));
                SiteView("54-rows",new Vector3(-42,5.6f,-73),new Vector3(-59,5.2f,-77));
                SiteView("55-sheds",new Vector3(-58,6,-85),new Vector3(-67,6.4f,-89));
                var ledge=player.world.transform.Find("Roads, buildings and structures/Eupgungam granite");
                if(!Assert(ledge && ledge.GetComponent<MeshCollider>(),"Eupgungam rock collider loaded"))return false;
                var graniteSurface=ledge.GetComponent<MeshCollider>();
                float DepthAt(float x,float z)
                {
                    var ray=new Ray(ledge.TransformPoint(x,2,z),Vector3.down);
                    return graniteSurface.Raycast(ray,out var hit,3)?hit.distance:float.NaN;
                }
                int hollows=0;
                foreach(var centre in new[]{new Vector2(-1.21f,-.43f),new Vector2(-.34f,.39f),
                    new Vector2(.57f,.69f),new Vector2(1.17f,-.41f),new Vector2(.19f,-.84f),new Vector2(-1.72f,.57f)})
                {
                    float bottom=DepthAt(centre.x,centre.y);
                    float rim=DepthAt(centre.x,centre.y+(centre.y>0?.48f:-.48f));
                    if(bottom-rim>.074f)hollows++;
                }
                if(!Assert(hollows==6,$"Eupgungam eroded basins with physical depth {hollows}/6"))return false;
                SiteView("45-eupgungam",ledge.TransformPoint(-3.3f,2.37f,-3.48f),ledge.TransformPoint(0,.52f,0));
                SiteView("46-eupgungam",ledge.TransformPoint(-8,2.68f,2.91f),ledge.TransformPoint(0,.28f,0));
                foreach(var id in new[]{"muljon","geumsadam","shrine","gate","annex-east","annex-west","lecture"})
                {
                    var site=Array.Find(map.landmarks,l=>l.id==id);
                    var pos=ValleyManifest.Point(site.at);
                    var rot=ValleyManifest.Turn(site.yaw);
                    Vector3 Local(float x,float y,float z)=>pos+rot*new Vector3(x,y,z);
                    if(id=="muljon")
                        SiteView("43-machine",Local(-12.4f,1.45f,-11.81f),Local(-9.72f,.83f,-9.7f));
                    if(id=="gate")
                        SiteView("41-gate",Local(1,1.22f,-10),Local(0,1.6f,0));
                    if(id=="shrine")
                        SiteView("41-shrine",Local(.7f,.73f,-12),Local(0,1.55f,-6.88f));
                    if(id=="shrine")
                    {
                        SiteView("43-shrine",Local(0,1.54f,-5.84f),Local(0,1.48f,-3.25f));
                        SiteView("44-shrine",Local(4.92f,1.55f,-5.86f),Local(2.5f,1.39f,-3.38f));
                    }
                    if(id=="annex-east" || id=="annex-west" || id=="lecture")
                        SiteView("43-"+id,Local(2,1.63f,-8),Local(0,1.38f,-2.35f));
                    if(id=="muljon" || id=="geumsadam")
                    {
                        SiteView("43-"+id,Local(.42f,1.46f,-11.52f),Local(4,1.38f,-8.24f));
                        SiteView("41-"+id,Local(2,3.6f,-19.5f),Local(0,4.1f,-7));
                        SiteView("42-"+id,Local(-8,1.48f,-13.4f),Local(-12,1.2f,-7.5f));
                    }
                    if(id=="muljon" || id=="geumsadam")
                        SiteView("40-"+id,Local(-12,1.56f,-12),Local(-15.4f,1.15f,-5.4f));
                    if(id=="shrine")
                        SiteView("39-shrine",Local(0,1,-17),Local(0,1.3f,-5));
                    else if(id=="gate")
                        SiteView("39-gate",Local(2,23,-19),Local(0,0,19));
                    else
                        SiteView("39-"+id,Local(-4,2,-18),Local(-6,1.3f,-8));
                }
                foreach(var id in new[]{"muljon","geumseong","geumsadam","lecture"})
                {
                    var site=Array.Find(map.landmarks,l=>l.id==id);
                    var pos=ValleyManifest.Point(site.at);
                    var rot=ValleyManifest.Turn(site.yaw);
                    SiteView("36-"+id,pos+rot*new Vector3(16,12,-28),pos+Vector3.up*3);
                    if(id!="geumseong")continue;
                    SiteView("37-yard",pos+rot*new Vector3(6,3,14),pos+rot*new Vector3(0,1,8));
                    SiteView("38-counter",pos+rot*new Vector3(1,1.57f,11.34f),pos+rot*new Vector3(0,1,8));
                }
                SiteView("32-hall-back",eaves.TransformPoint(5.95f,1.85f,9.1f),eaves.TransformPoint(.71f,1.46f,2.92f));
                SiteView("33-kitchen",new Vector3(-372.42f,9.85f,-552.15f),new Vector3(-369.1f,9.52f,-554.71f));
                SiteView("34-fence",new Vector3(-319,10,-526),new Vector3(-311,8,-529));
                SiteView("19-altar",eaves.TransformPoint(0,1.52f,-1.05f),eaves.TransformPoint(0,1.32f,1.96f));
                SiteView("20-shrine",new Vector3(-144,9.2f,-491),new Vector3(-131,10,-487));
                SiteView("21-road",new Vector3(-332,13,-531),new Vector3(-358,10,-534));
                SiteView("22-lodge",new Vector3(-364,16,-517),new Vector3(-368,6,-538));
                SiteView("25-ledge",new Vector3(-418,5,-512),new Vector3(-401,5,-522));
                SiteView("27-sanctuary",new Vector3(-131.58f,10.26f,-488.1f),new Vector3(-128.5f,10.21f,-488.1f));
                SiteView("28-orange",new Vector3(-373.34f,9.87f,-548.07f),new Vector3(-371.8f,9.57f,-553.6f));
                SiteView("29-green",new Vector3(-355.6f,9.87f,-548.77f),new Vector3(-360.55f,9.41f,-552.25f));
                SiteView("31-veranda",new Vector3(-359,9.78f,-552),new Vector3(-361,9.48f,-547));
                SiteView("30-bank",new Vector3(-396,6,-509),new Vector3(-386,4,-511));
                SiteView("26-lodge",new Vector3(-370,10,-537),new Vector3(-368,10,-552));
                SiteView("23-overlook",new Vector3(-157,5,-315),new Vector3(-112,4,-351));
                SiteView("24-junction",new Vector3(-346,93,-530),new Vector3(-366,6,-530));
                var structures=player.world.transform.Find("Roads, buildings and structures");
                foreach(var innName in new[]{"Muljon","Geumseong","Geumsadam"})
                {
                    var period=structures.Find(innName+" period interior");
                    if(!Assert(period&&period.GetComponent<MeshCollider>(),"Period furnishings "+innName))return false;
                    void Room(string label,Vector3 eye,Vector3 look)=>SiteView("27-"+innName+label,period.TransformPoint(eye),period.TransformPoint(look));
                    var fixtures=period.GetComponent<MeshCollider>();
                    bool contact=fixtures.Raycast(new Ray(period.TransformPoint(3.5f,2.11f,6.48f),Vector3.down),out var deskContact,2);
                    if(!Assert(contact&&deskContact.distance<1.46f,"Solid office desk "+innName))return false;
                    bool passage=fixtures.Raycast(new Ray(period.TransformPoint(0,1.35f,-11),period.forward),out _,13);
                    if(!Assert(!passage,"New fixtures clear the main aisle "+innName))return false;
                    var seats=UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                        .Where(m=>m.name==innName.ToLowerInvariant()+" dining seat").ToArray();
                    if(!Assert(seats.Length==24 && seats.All(m=>m.GetComponent<MeshRenderer>().enabled &&
                        m.transform.parent.GetComponent<ValleyFixture>().IsSeat && m.transform.parent.GetComponentInChildren<Collider>()),
                        innName+" 24 seats keep interaction and collision, found "+seats.Length))return false;
                    Room("-floor",new Vector3(-3.98f,1.32f,-3.1f),new Vector3(-5.97f,.41f,-4.12f));
                    var settings=UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                        .Where(m=>m.name==innName.ToLowerInvariant()+" table service").ToArray();
                    if(!Assert(settings.Length==6&&settings.All(m=>m.transform.parent.GetComponent<ValleyFixture>()?.kind=="table"),
                        innName+" six tabletop sets follow furniture, found "+settings.Length))return false;
                    var serving=settings.OrderBy(m=>Vector3.Distance(period.TransformPoint(new Vector3(-2.65f,.76f,2.5f)),m.transform.position)).First();
                    var center=serving.transform.position+Vector3.up*.06f;
                    SiteView("27-"+innName+"-service",center+period.TransformDirection(new Vector3(.68f,.52f,-.38f)),center);
                    Room("-dining",new Vector3(-3.97f,1.33f,.58f),new Vector3(-2.52f,.68f,2.45f));
                    Room("-kitchen",new Vector3(-3.88f,1.51f,3.31f),new Vector3(-3.71f,1.44f,6.64f));
                    Room("-front",new Vector3(-2.3f,1.51f,-14.6f),new Vector3(-3.9f,2.32f,-9.8f));
                    Room("-office",new Vector3(4.15f,1.37f,4.92f),new Vector3(3.55f,.936f,6.47f));
                    float width=innName=="Muljon"?7.24f:innName=="Geumseong"?7.64f:7.04f;
                    float depth=innName=="Geumseong"?7.4f:7.1f;
                    var clock=structures.Find(innName.ToLowerInvariant()+" reception clock");
                    if(!Assert(clock&&!clock.GetComponent<Collider>()&&Vector3.Distance(clock.position,period.position)<.001f,
                        innName+" front office clock and calculator"))return false;
                    Room("-clock",new Vector3(4.86f,1.84f,depth-1.24f),new Vector3(4.93f,1.93f,depth-.13f));
                    Room("-calc",new Vector3(2.85f,1.084f,depth-1.18f),new Vector3(2.83f,.795f,depth-.943f));
                    for(int level=2;level<=3;level++)
                    for(int room=0;room<4;room++)
                    {
                        var label=$"{innName.ToLowerInvariant()} suite {level}0{room+1}";
                        var suite=structures.Find(label);
                        if(!Assert(suite&&suite.GetComponent<MeshCollider>(),label+" installed"))return false;
                        var sash=structures.Find($"{innName.ToLowerInvariant()} sashes {level}0{room+1}");
                        if(!Assert(sash&&!sash.GetComponent<Collider>(),label+" window trim"))return false;
                        if(level==2&&room==0)
                        {
                            var mid=suite.TransformPoint(width-1.43f,1.5f,.15f-depth);
                            SiteView("27-"+innName+"-latch",mid+suite.TransformDirection(new Vector3(-.18f,.04f,.51f)),mid);
                            SiteView("27-"+innName+"-sill",mid+suite.TransformDirection(new Vector3(-.88f,.08f,1.42f)),mid);
                        }
                        var plate=structures.Find($"{innName.ToLowerInvariant()} plate {level}0{room+1}");
                        int plateId=55+(level-2)*4+room;
                        if(!Assert(plate&&!plate.GetComponent<Collider>()&&
                            plate.GetComponent<MeshFilter>().sharedMesh.name==$"ValleyMesh-{plateId}-0",
                            label+" numbered hall plate"))return false;
                        if(level==2&&room==0 || level==3&&room==3)
                            SiteView($"27-{innName}-{level}0{room+1}-plate",plate.TransformPoint(.24f,.07f,.59f),plate.position);
                        var fabric=structures.Find($"{innName.ToLowerInvariant()} linen {level}0{room+1}");
                        if(!Assert(fabric && fabric.GetComponent<MeshRenderer>() && !fabric.GetComponent<Collider>() &&
                            Vector3.Distance(fabric.position,suite.position)<.001f && Quaternion.Angle(fabric.rotation,suite.rotation)<.05f,
                            label+" linen shares room axes and preserves existing collision"))return false;
                        var solid=suite.GetComponent<MeshCollider>();
                        bool Down(float x,float z,float expected)=>solid.Raycast(new Ray(suite.TransformPoint(x,1.18f,z),Vector3.down),out var hit,1.18f)
                            &&Mathf.Abs(1.18f-hit.distance-expected)<.036f;
                        if(!Assert(Down(width-2.18f,-1.95f,.728f)&&Down(1.254f,1.913f-depth,.107f),label+" vanity and tub heights"))return false;
                        var door=suite.TransformPoint(1.95f,1.1f,.75f-depth);
                        if(!Assert(!Physics.OverlapBox(door,new Vector3(.47f,.84f,.24f),suite.rotation,
                            1<<suite.gameObject.layer,QueryTriggerInteraction.Ignore).Contains(solid),label+" new fixtures clear bathroom entry"))return false;
                        if(level==3 && room==3)
                        {
                            SiteView("27-"+innName+"-304",suite.TransformPoint(width-2.58f,1.22f,-3.42f),suite.TransformPoint(width-2.18f,1.04f,-1.8f));
                            SiteView("27-"+innName+"-304-bath",suite.TransformPoint(1.19f,1.24f,.68f-depth),suite.TransformPoint(1.08f,.56f,2.05f-depth));
                        }
                    }
                    Room("-bedside",new Vector3(width-2.79f,4.12f,3.02f-depth),new Vector3(width-1.10f,3.17f,1.2f-depth));
                    Room("-bed",new Vector3(2.39f,4.23f,-3.98f),new Vector3(width-1.5f,3.37f,1.9f-depth));
                    Room("-window",new Vector3(width-.68f,4.18f,-2.37f),new Vector3(4.22f,3.57f,1.2f-depth));
                    Room("-reverse",new Vector3(2.55f,4.15f,.67f-depth),new Vector3(width-.98f,3.51f,-2.37f));
                    Room("-bath",new Vector3(1.31f,4.03f,-6.37f),new Vector3(1.2f,3.28f,-4.97f));
                    var mirror=player.world.GetComponent<ValleyGuestMirror>();
                    foreach(float side in new[]{-.39f,.37f})
                    {
                        var glassEye=period.TransformPoint(width-2.18f+side,4.17f,-3.06f);
                        var aim=period.TransformPoint(width-2.18f,4f,-1.64f);
                        camera.transform.SetPositionAndRotation(glassEye,Quaternion.LookRotation(aim-glassEye));
                        if(!Assert(mirror && mirror.Refresh(camera,true),innName+" mirror pass "+side))return false;
                        Capture(camera,"27-"+innName+(side<0?"-mirror.png":"-vanity.png"));
                    }
                }
                var lodge=structures.Find("Neungundae lodge");
                foreach(float x in new[]{-6.68f,6.92f})
                {
                    var screen=new Vector3(x,.89f,x<0?2.83f:3.18f);
                    SiteView(x<0?"27-green-tv":"27-orange-tv",lodge.TransformPoint(screen+new Vector3(.43f,.22f,-1.05f)),lodge.TransformPoint(screen+Vector3.down*.15f));
                }
                var bend=structures.Find("Hwayangdong 2 gil").GetComponent<MeshCollider>();
                int samples=0;
                float largest=0;
                for(int j=1;j<ValleyWorld.Bend.Length;j++)
                {
                    var a=ValleyWorld.Bend[j-1];var b=ValleyWorld.Bend[j];
                    var right=Vector3.Cross(Vector3.up,b-a).normalized;
                    for(int t=0;t<16;t++)
                        for(int lane=-1;lane<=1;lane++)
                        {
                            var pos=Vector3.Lerp(a,b,(t+.5f)/16)+right*lane;
                            if(!bend.Raycast(new Ray(pos+Vector3.up,Vector3.down),out var hit,2))continue;
                            largest=Mathf.Max(largest,Mathf.Abs(pos.y-hit.point.y));
                            samples++;
                        }
                }
                int roofHits=0;
                foreach(var sample in RoofSamples(structures))
                {
                    var (building,center,u,v,touched,tile)=sample;
                    if(touched && tile.point.y>center.y+2.48f && tile.normal.y>.5f)roofHits++;
                    else Debug.LogWarning($"Roof probe {building.name} {u},{v}: hit {touched} height {tile.point.y-center.y} normal {tile.normal}");
                }
                if(!Assert(structures.Find("Samseonggak tile ridges") &&
                    structures.Find("Hwayangdong bank foliage"),"Decorative tiles and bank foliage loaded"))return false;
                if(!VanClearance(bend))return false;
                if(!Assert(roofHits==75,$"Shrine and lodge roof contacts {roofHits}/75"))return false;
                if(!Assert(samples>=425 && largest<.24f,$"Road deck samples {samples}/432, max deviation {largest:F3}"))return false;
                foreach(var label in new[]{"Samseonggak","Neungundae lodge","Amseojae plinth","Neungundae ledge","Chaeun altar"})
                {
                    var site=structures.Find(label);
                    if(!Assert(site && site.GetComponent<MeshRenderer>().enabled &&
                        (label=="Chaeun altar" || site.GetComponent<MeshCollider>().sharedMesh==site.GetComponent<MeshFilter>().sharedMesh),
                        label+" geometry active"))return false;
                }
                RoadView("15-store",new Vector3(-154,3,-308),new Vector3(-112,4,-351));
                float steepest=0;
                int graded=0,groundContacts=0;
                foreach(var filter in player.world.transform.Find("Terrain").GetComponentsInChildren<MeshFilter>())
                {
                    if(!filter.sharedMesh.name.StartsWith("Chaeun graded "))continue;
                    graded++;
                    var verts=filter.sharedMesh.vertices;
                    for(int i=0;i<verts.Length;i++)
                    {
                        var p=filter.transform.TransformPoint(verts[i]);
                        if(p.x< -341||p.x> -176||p.z< -576||p.z> -475)continue;
                        void Edge(int j)
                        {
                            var d=p-filter.transform.TransformPoint(verts[j]);
                            steepest=Mathf.Max(steepest,Mathf.Abs(d.y)/new Vector2(d.x,d.z).magnitude);
                        }
                        if(i%33!=0)Edge(i-1);
                        if(i>=33)Edge(i-33);
                    }
                    if(filter.TryGetComponent<MeshCollider>(out var c)&&c.sharedMesh==filter.sharedMesh)groundContacts++;
                }
                if(!Assert(graded>0 && steepest<1.05f && groundContacts==graded,
                    $"Chaeun terrain {graded} tiles, {groundContacts} colliders, max axial grade {steepest:F3}"))return false;
                var rocks=ValleyRockAudit.Inspect(player.world.transform.Find("Forest and riverbanks"),terrain);
                var slope=player.world.transform.Find("Forest and riverbanks/Chaeun slope granite");
                foreach(var label in new[]{"Gravel bar ","Wooded cut ","Shore trace "}){
                    var group=player.world.transform.Find("Forest and riverbanks").Cast<Transform>()
                        .Where(t=>t.name.StartsWith(label,StringComparison.Ordinal)).ToArray();
                    if(!Assert(group.Length>0&&group.All(t=>t.GetComponent<MeshFilter>().sharedMesh&&
                        terrain.Sample(t.position,out var y)&&Mathf.Abs(t.position.y-y)<.11f),
                        label+"grounded "+group.Length))return false;
                    for(int j=0;j<Mathf.Min(4,group.Length);j++){
                        var t=group[j];var detailFocus=t.position+t.up*(label=="Wooded cut "?.12f:.035f);
                        float distance=label=="Shore trace "?.39f:.83f;
                        SiteView("64-"+label.Trim().Replace(' ','-')+j,detailFocus+(t.up*.86f-t.forward*.54f)*distance,detailFocus);
                    }
                }
                var slopeStones=rocks.FindAll(s=>slope && s.filter.transform==slope);
                if(!Assert(slopeStones.Count>30 && slopeStones.TrueForAll(s=>s.supported && s.habitat==-2)
                    && slope.GetComponent<MeshCollider>().sharedMesh==slope.GetComponent<MeshFilter>().sharedMesh,
                    $"Chaeun slope rock contacts {slopeStones.Count}"))return false;
                var trailLocations=JsonUtility.FromJson<RoadData>(Resources.Load<TextAsset>("ValleyMap/Fixtures").text).places;
                int intrusions=0;
                foreach(var point in slope.GetComponent<MeshFilter>().sharedMesh.vertices)
                    if(trailLocations.At(slope.TransformPoint(point)) is "CHAEUNAM ROAD" or "FOREST TRAIL")intrusions++;
                if(!Assert(intrusions==0,$"Chaeun rock vertices inside road or trail {intrusions}"))return false;
                var pavilion=Array.Find(map.landmarks,l=>l.id=="amseojae");
                var anchor=ValleyManifest.Point(pavilion.at);
                var focus=anchor+new Vector3(-48,-anchor.y,-3);
                var approach=new Vector3(-32,58,45);
                camera.transform.SetPositionAndRotation(focus+approach,Quaternion.LookRotation(-approach));
                Capture(camera,"13-geumsadam.png");
                var orientation=ValleyManifest.Turn(pavilion.yaw);
                var study=player.world.transform.Find("Roads, buildings and structures/Amseojae");
                var deck=study?study.Find("Maru").GetComponent<MeshCollider>():null;
                bool DeckAt(float x,float z)=>deck && deck.Raycast(new Ray(
                    anchor+orientation*new Vector3(x,1,z),Vector3.down),out var hit,1.05f)
                    && Mathf.Abs(hit.point.y-anchor.y)<.03f;
                if(!Assert(DeckAt(-4,0) && DeckAt(1.7f,-2.66f)
                    && !deck.Raycast(new Ray(anchor+orientation*new Vector3(0,1,-4),orientation*Vector3.forward),out _,2)
                    && study.Find("Paljak").GetComponent<MeshRenderer>().enabled,
                    "Amseojae hall, front deck, clear approach and roof"))return false;
                foreach(var shot in new[]{new Vector3(-4,3.7f,-16),new Vector3(-32,2,-39),new Vector3(7,4,-11)})
                {
                    var target=anchor+Vector3.up*1.63f;
                    var position=anchor+orientation*shot;
                    camera.fieldOfView=shot.z< -30?32:48;
                    camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
                    Capture(camera,$"14-study-{Mathf.Abs(shot.z)}.png");
                }
                camera.fieldOfView=62;
                var bed=player.world.transform.Find("Forest and riverbanks/Submerged granite");
                int bedCount=0,solidBed=0;
                Transform nearest=null;
                if(bed)foreach(Transform patch in bed)
                {
                    if(!map.RiverAbove(patch.position))continue;
                    bedCount++;
                    if(!patch.GetComponent<MeshCollider>())continue;
                    solidBed++;
                    if(map.WaterLevel(patch.position)-patch.position.y>1.83f&&
                       (!nearest||Mathf.Abs(patch.position.z)<Mathf.Abs(nearest.position.z)))nearest=patch;
                }
                if(!Assert(bed&&bedCount==bed.childCount&&solidBed>0&&nearest,$"Submerged clusters {bedCount}, solid {solidBed}"))return false;
                var focusBed=nearest.position;
                var eyeBed=focusBed+new Vector3(.42f,1.19f,1.68f);
                Shader.SetGlobalFloat("_ValleyImmersion",map.WaterLevel(eyeBed)-eyeBed.y);
                SiteView("28-bed",eyeBed,focusBed);
                var gravel=bed.Cast<Transform>().Where(p=>!p.GetComponent<MeshCollider>() &&
                    map.WaterLevel(p.position)-p.position.y>1.42f).OrderBy(p=>(p.position-focusBed).sqrMagnitude).FirstOrDefault();
                if(!Assert(gravel,"Fine sediment sample in deep reach"))return false;
                var grainEye=gravel.TransformPoint(.16f,.69f,.68f);
                Shader.SetGlobalFloat("_ValleyImmersion",map.WaterLevel(grainEye)-grainEye.y);
                SiteView("28-gravel",grainEye,gravel.position);
                Shader.SetGlobalFloat("_ValleyImmersion",map.WaterLevel(eyeBed)-eyeBed.y);
                SiteView("28-sky",eyeBed,eyeBed+new Vector3(1,1,0));
                Shader.SetGlobalFloat("_ValleyImmersion",0);
                var drop=map.FallPoint(new Vector3(map.weir.x,0,0));
                SiteView("29-rapids",drop+new Vector3(2,2.6f,5.4f),drop+Vector3.forward*1.25f);
                for(int cascadeSide=0;cascadeSide<2;cascadeSide++)
                {
                    var rock=bed.parent.Find("Cascade rock "+cascadeSide);
                    var flow=bed.parent.Find("Cascade stream "+cascadeSide);
                    if(!Assert(rock&&flow&&rock.GetComponent<MeshCollider>()&&!flow.GetComponent<Collider>()&&
                        rock.position==flow.position,"Registered split cascade "+cascadeSide))return false;
                    var cascadeOrigin=rock.position;
                    int contacts=0;
                    for(int dx=-6;dx<=6;dx++)
                    for(int dz=0;dz<=7;dz++)
                    {
                        var probe=cascadeOrigin+new Vector3(dx*.5f,3,dz*.5f);
                        if(rock.GetComponent<MeshCollider>().Raycast(new Ray(probe,Vector3.down),out var stoneHit,6)
                            &&stoneHit.point.y>map.WaterLevel(probe))contacts++;
                    }
                    if(!Assert(contacts>12,$"Emergent granite {cascadeSide} hits {contacts}"))return false;
                    SiteView("29-fan-"+cascadeSide,cascadeOrigin+new Vector3(1.2f,2.3f,7.8f),cascadeOrigin+new Vector3(0,-.62f,1.48f));
                    SiteView("29-chute-"+cascadeSide,cascadeOrigin+new Vector3(-1.14f,.55f,4.08f),cascadeOrigin+new Vector3(-.2f,-.56f,1.72f));
                }
                var spring=bed.parent.Find("Cascade stream 3");
                if(!Assert(spring&&map.tributary!=null,"Tributary bound to water queries"))return false;
                var springOrigin=spring.position;
                SiteView("29-source",springOrigin+new Vector3(-6,3.2f,.24f),springOrigin+new Vector3(-2,2.15f,0));
                SiteView("29-mouth",springOrigin+new Vector3(-18,1.71f,-1),springOrigin+new Vector3(-11,.74f,0));
                SiteView("29-bank",springOrigin+new Vector3(-9,3,1.15f),springOrigin+new Vector3(-6,1.14f,0));
                int flowing=0;
                for(int n=0;n<=56;n++){
                    var q=springOrigin-Vector3.right*(n*.25f);
                    q.y=map.WaterLevel(q);
                    if(terrain.Sample(q,out var groundY)&&q.y>groundY&&map.RiverAbove(q-Vector3.up*.02f)&&!map.RiverAbove(q+Vector3.up*.02f))flowing++;
                }
                if(!Assert(flowing==57,$"Tributary bed and immersion {flowing}/57"))return false;
                var bar=bed.parent.Find("Cascade rock 2");
                var brook=bed.parent.Find("Cascade stream 2");
                if(!Assert(bar&&brook&&bar.GetComponent<MeshCollider>()&&!brook.GetComponent<Collider>(),"Open side channel"))return false;
                int wetPoints=0;
                for(int j=0;j<=28;j++)
                {
                    float t=j/28f;
                    float x=-.28f*t+.29f*Mathf.Sin(t*5.1f)-.16f*Mathf.Sin(t*9.2f);
                    var point=bar.TransformPoint(x,-.08f,t*7);
                    if(map.RiverAbove(point)&&terrain.Sample(point,out float floorAt)&&floorAt<point.y&&
                        !Physics.Raycast(point+Vector3.up*5,Vector3.down,5,~0,QueryTriggerInteraction.Ignore))
                        wetPoints++;
                }
                SiteView("29-branch",bar.TransformPoint(.65f,6.71f,4.41f),bar.TransformPoint(0,0,3.2f));
                SiteView("29-branch-low",bar.TransformPoint(.03f,1.21f,5.05f),bar.TransformPoint(.24f,0,2.31f));
                if(!Assert(wetPoints==29,$"Side channel centre clearance {wetPoints}/29"))return false;
                for(int traceId=0;traceId<2;traceId++)
                {
                    var floating=bed.parent.Find("Eddy trace "+traceId);
                    if(!Assert(floating&&floating.GetComponent<ValleyEddy>(),"Eddy placement "+traceId))return false;
                    var drift=floating.GetComponent<ValleyEddy>();
                    var bounds=floating.GetComponent<MeshFilter>().sharedMesh.bounds;
                    float Displacement(float scale)
                    {
                        drift.ResetDrift();
                        var initial=floating.TransformPoint(bounds.center);
                        drift.Advance(.61f,scale);
                        var delta=floating.TransformPoint(bounds.center)-initial;
                        return new Vector2(delta.x,delta.z).magnitude;
                    }
                    float still=Displacement(0),slow=Displacement(.5f),fast=Displacement(1.5f);
                    if(!Assert(still<.0001f&&slow>.005f&&fast>slow*1.5f,
                        $"Drift {traceId} speed {drift.Speed:F3}, still {still:F4}, half {slow:F4}, fast {fast:F4}"))return false;
                    drift.ResetDrift();
                    bool immersed=true;
                    Vector3 startDrift=default;
                    float driftSpan=0;
                    for(int sample=0;sample<120;sample++)
                    {
                        if(sample>0)drift.Advance(.1f,1);
                        var centre=floating.TransformPoint(bounds.center);
                        if(sample==0)startDrift=centre;
                        driftSpan=Mathf.Max(driftSpan,Vector3.Distance(startDrift,centre));
                        immersed&=map.RiverAbove(centre-Vector3.up*.025f)&&
                            Mathf.Abs(centre.y-map.WaterLevel(centre))<bounds.extents.y*.5f&&
                            Vector3.Distance(centre,drift.Pool)<.24f;
                        if(sample==0||sample==50)
                            SiteView($"29-drift-{traceId}-{sample}",drift.Pool+new Vector3(.06f,.26f,.64f),drift.Pool);
                    }
                    drift.ResetDrift();
                    if(!Assert(immersed&&driftSpan>.25f,$"Eddy {traceId} 120 waterline samples, reach {driftSpan:F3} m"))return false;
                }
                var shoal=player.world.transform.Find("Forest and riverbanks/Geumsadam shoal granite");
                if(shoal)
                {
                    var mesh=shoal.GetComponent<MeshFilter>().sharedMesh;
                    var collider=shoal.GetComponent<MeshCollider>();
                    int contacts=0;
                    var points=mesh.vertices;
                    for(int i=0;i<points.Length;i+=112)
                    {
                        var box=new Bounds(shoal.TransformPoint(points[i]),Vector3.zero);
                        for(int j=1;j<112;j++)box.Encapsulate(shoal.TransformPoint(points[i+j]));
                        if(collider.Raycast(new Ray(box.center+Vector3.up*(box.extents.y+1),Vector3.down),out _,box.size.y+2))contacts++;
                    }
                    if(!Assert(contacts>0&&contacts*112==points.Length&&collider.sharedMesh==mesh,
                        $"Geumsadam shoal collision contacts {contacts}/{points.Length/112}"))return false;
                }
                else if(!Assert(false,"Geumsadam shoal is present"))return false;
                int wet=0,dry=0;
                rocks.Sort((a,b)=>b.bounds.size.y.CompareTo(a.bounds.size.y));
                foreach(var rock in rocks)
                {
                    var bounds=rock.bounds;
                    var target=bounds.center+Vector3.up*bounds.extents.y*.44f;
                    float level=map.WaterLevel(target);
                    bool river=rock.habitat==2;
                    if(river&&(!map.RiverAbove(new Vector3(target.x,level-1,target.z))||bounds.min.y>=level+.3f))continue;
                    if(!river&&bounds.size.y>3.5f)continue;
                    if(river?wet>=3:dry>=3||bounds.center.y<level+1.4f)continue;
                    if(bounds.size.y<.45f||bounds.size.x>10||target.y<level+.1f)continue;
                    if(!terrain.Sample(target,out var floor)||floor>target.y-.15f)continue;
                    var direction=new Vector3(1,1.35f,.8f).normalized;
                    var offset=direction*(bounds.extents.magnitude+1.6f);
                    if(terrain.Sample(target+offset,out var high)&&high>(target+offset).y-.25f)continue;
                    if(Physics.Raycast(target+offset,-direction,offset.magnitude*.59f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                    camera.transform.SetPositionAndRotation(target+offset,Quaternion.LookRotation(-offset));
                    Debug.Log($"Stone review {target} wet={river}");
                    Capture(camera,river?$"10-granite-{wet++}.png":$"11-outcrop-{dry++}.png");
                    if(wet==3&&dry==3)break;
                }
                var roads=player.world.transform.Find("Roads, buildings and structures");
                var best=float.PositiveInfinity;
                var paving=Vector3.zero;
                foreach(var filter in roads.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.sharedMesh;
                    if(!mesh||mesh.name!="Subdivided weathered paving edge")continue;
                    var vertices=mesh.vertices;
                    var uv=mesh.uv;
                    for(int i=0;i<vertices.Length;i++)
                    {
                        if(Mathf.Abs(uv[i].x)>.28f)continue;
                        var position=filter.transform.TransformPoint(vertices[i]);
                        float distance=(position-eye).sqrMagnitude;
                        if(distance>=best)continue;
                        best=distance;
                        paving=position;
                    }
                }
                if(!float.IsInfinity(best))
                {
                    var offset=new Vector3(.22f,1.32f,.74f);
                    camera.transform.SetPositionAndRotation(paving+offset,Quaternion.LookRotation(-offset));
                    Capture(camera,"12-pavers.png");
                }
                return nearCanopy;
            }
            finally
            {
                camera.transform.SetPositionAndRotation(eye,facing);
                camera.fieldOfView=fov;
            }
        }

        bool WalkPastCanopy(ValleyPlayer player,ValleyForest forest)
        {
            var map=player.world.Map;
            var shrine=Array.Find(map.landmarks,landmark=>landmark.id=="shrine");
            var reference=ValleyManifest.Point(shrine.at);
            var terrain=player.world.transform.Find("Terrain");
            Vector3 origin=default, direction=default, treeTop=default;
            bool FindGround(Vector3 test,out Vector3 result)
            {
                result=default;
                if(!Physics.Raycast(test+Vector3.up*45,Vector3.down,out var hit,85,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
                result=hit.point;
                return hit.transform.IsChildOf(terrain)&&hit.normal.y>.78f&&map.Walkable(result)&&!map.RiverAbove(result+Vector3.up*.1f);
            }
            foreach(var tree in map.forestTrees)
            {
                var trunk=new Vector3(tree.x,tree.y,-tree.z);
                if(Vector3.Distance(trunk,reference)>170||tree.height<4||tree.height>9)continue;
                for(int bearing=0;bearing<32&&direction==Vector3.zero;bearing++)
                {
                    var angle=bearing*Mathf.PI/16;
                    var heading=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                    if(!FindGround(trunk+heading*4,out var start))continue;
                    var previous=start;
                    bool clear=true;
                    for(int metre=1;metre<=78;metre++)
                    {
                        if(!FindGround(start+heading*metre,out var next)||Mathf.Abs(next.y-previous.y)>.46f||
                           Physics.SphereCast(previous+Vector3.up*.67f,.32f,(next-previous).normalized,out _,1.03f,
                               Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        {
                            clear=false;
                            break;
                        }
                        previous=next;
                    }
                    if(!clear)continue;
                    origin=start;direction=heading;treeTop=trunk+Vector3.up*(tree.height*.57f);
                }
                if(direction!=Vector3.zero)break;
            }
            if(direction==Vector3.zero)return false;

            player.Warp(origin,Quaternion.LookRotation(direction).eulerAngles.y,0);
            float[] checkpoints={0,12,19,22,25,28,31,34,40,50,54,57,60,63,66,69,72,75};
            var report=new List<string>();
            int frame=0;
            bool crossedNear=false,crossedFar=false;
            for(int step=0;step<1500&&frame<checkpoints.Length;step++)
            {
                float distance=Vector3.Dot(player.transform.position-origin,direction);
                if(distance>=checkpoints[frame]-.001f)
                {
                    var rotation=player.view.transform.rotation;
                    player.view.transform.rotation=Quaternion.LookRotation(treeTop-player.view.transform.position);
                    Capture(player.view,$"walk-{frame:D2}.png");
                    player.view.transform.rotation=rotation;
                    float crown=Vector3.Distance(treeTop,player.view.transform.position);
                    crossedNear|=crown>21&&crown<33&&forest.VisibleTransitions>0;
                    crossedFar|=crown>55&&crown<73&&forest.VisibleTransitions>0;
                    report.Add(FormattableString.Invariant($"{frame:D2} walked={distance:F2} crown={crown:F2} near={forest.VisibleNear} farther={forest.VisibleFar} blending={forest.VisibleTransitions}"));
                    frame++;
                }
                player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});
            }
            File.WriteAllLines(Path.Combine(folder,"walk.txt"),report);
            return frame==checkpoints.Length&&crossedNear&&crossedFar&&player.Health==100&&!player.Swimming;
        }

        void Capture(Camera source,string file)
        {
            var target=RenderTexture.GetTemporary(1100,760,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(1100,760,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            var rect=source.rect;
            try
            {
                source.rect=new Rect(0,0,1,1);
                RenderPipeline.SubmitRenderRequest(source,new RenderPipeline.StandardRequest{destination=target});
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,1100,760),0,0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,file),pixels.EncodeToPNG());
            }
            finally
            {
                source.rect=rect;RenderTexture.active=previous;
                Destroy(pixels);RenderTexture.ReleaseTemporary(target);
            }
        }

        static void Exit(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
    }
}
