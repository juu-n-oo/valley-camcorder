using System;
using UnityEngine;

namespace ValleyCamcorder
{
    internal enum FieldRole { Najin, Bear, Rabbit }

    internal static class FieldUniform
    {
        static readonly int[][] kits={new int[11],new int[11],new int[11]};
        internal static bool Chosen;
        internal static FieldRole Role {get; private set;}
        internal static void Wear(FieldRole role,ValleyPlayer player)
        {
            if(Role==role)return;
            IndexFit.Clothes.CopyTo(kits[(int)Role],0);
            looks[(int)Role]=uniform;
            Role=role;
            uniform=looks[(int)role];
            if(uniform==null)RollUniform();
            kits[(int)role].CopyTo(IndexFit.Clothes,0);
            player.GetComponent<ValleyNajin>()?.Redress();
        }

        static readonly SchoolLook[] looks=new SchoolLook[3];
        static SchoolLook uniform;
        internal static bool HelmetWorn=>Role!=FieldRole.Najin&&uniform!=null&&uniform.helmet>0;
        internal static bool HoodWorn=>Role!=FieldRole.Najin&&uniform!=null&&uniform.hood;
        internal static void ReviewDress(int profile,ValleyPlayer player){
            Role=(FieldRole)(profile/3);
            int option=profile%3;
            Array.Clear(IndexFit.Clothes,0,IndexFit.Clothes.Length);
            uniform=null;
            if(Role==FieldRole.Najin){
                if(option==1){IndexFit.Clothes[1]=2;IndexFit.Clothes[3]=1;IndexFit.Clothes[4]=1;}
                if(option==2){IndexFit.Clothes[5]=2;IndexFit.Clothes[6]=1;IndexFit.Clothes[9]=4;}
            }else{
                var rules=SchoolRules.Current;
                uniform=rules.Draw(370+profile,rules.storiesThrough);
                uniform.rabbit=Role==FieldRole.Rabbit;uniform.hood=option==1;
                uniform.helmet=option==2?1:0;uniform.top=0;
                uniform.pants=option;uniform.pads=option==0?0:3;uniform.torso=option;
                uniform.Reset();
            }
            player.GetComponent<ValleyNajin>().Redress();
        }
        internal static void RollUniform(){
            if(Role==FieldRole.Najin){uniform=null;return;}
            uniform=SchoolRules.Current.Draw(ValleyCharacterDemo.NextKitSeed(),SchoolRules.Current.storiesThrough);
            uniform.rabbit=Role==FieldRole.Rabbit;
        }
        internal static void Dress(Transform root,Transform[] bones){
            foreach(var bone in bones){
                if(!bone)continue;
                var old=bone.Find("Patrol uniform");
                if(old){old.gameObject.SetActive(false);old.SetParent(null);UnityEngine.Object.Destroy(old.gameObject);}
            }
            var rig=root.Find("Patrol arms");
            if(rig){rig.gameObject.SetActive(false);rig.SetParent(null);UnityEngine.Object.Destroy(rig.gameObject);}
            bool soldier=Role!=FieldRole.Najin;
            foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                r.forceRenderingOff=soldier;
            foreach(string name in new[]{"Najin head","Najin ponytail"}){
                var piece=root.Find(name);
                if(piece)piece.gameObject.SetActive(!soldier);
            }
            if(!soldier)return;
            if(uniform==null)RollUniform();
            ValleyCharacterDemo.PlayerUniform(root,bones,uniform);
            Debug.Log($"FIELD outfit {Role} top={uniform.top} pants={uniform.pants} helmet={uniform.helmet}");
        }
    }

    public sealed partial class ValleyPlayer
    {
        internal bool Teams=>StrategicView&&StrategicView.RunningSession&&StrategicView.Home!=null;
        internal bool Allied(ValleyCharacterDemo actor)=>Teams&&actor&&FieldUniform.Role!=FieldRole.Najin&&!actor.Opposition;
        internal bool CanHit(ValleyCharacterDemo shooter,ValleyCharacterDemo actor)=>
            actor&&actor!=shooter&&(shooter?Teams&&actor.Rabbit!=shooter.Rabbit:!Allied(actor));
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal static Mesh MaskMesh(bool rabbit){
            PrepareActors();
            return Array.Find(costumes,m=>int.Parse(m.name.Split('-')[1])==(rabbit?18:5));
        }
        internal Vector3 OverheadAnchor=>joints[5].position+Vector3.up*(.34f*ActorScale+.065f);
        internal bool Opposition=>!guide||!guide.Teams||Rabbit!=guide.StrategicView.HomeRabbit;
        internal ValleyCharacterDemo opponent;
        internal Vector3 EnemyCentre=>opponent?opponent.armor?opponent.armor.HullTarget:opponent.Position+Vector3.up*.704f:guide.Car?guide.Car.HullTarget:guide.GameCentre;
        Vector3 EnemyFeet=>opponent?opponent.Position:visitor.position;
        float nextScan;
        internal bool Acquire(Vector3 at)
        {
            if(!guide.Teams||arena){opponent=null;return true;}
            bool playerEnemy=!guide.Staging&&!guide.Allied(this)&&guide.Health>0;
            if(Time.time<nextScan){
                if(opponent&&!opponent.Fallen&&opponent.Health>0&&opponent.Rabbit!=Rabbit)return true;
                if(!opponent&&playerEnemy)return true;
            }
            // Desynchronise the squad after a common spawn time.
            nextScan=Time.time+.24f+.006f*(GetEntityId().GetHashCode()&15);
            var prior=opponent;
            opponent=null;
            float Rank(Vector3 point){
                float d=(point-at).sqrMagnitude;
                if(d<115*115&&Physics.Linecast(at+Vector3.up*.915f,point,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    &&!hit.collider.GetComponentInParent<ValleyCharacterDemo>()&&!hit.collider.GetComponentInParent<ValleyPlayer>()
                    &&!hit.collider.GetComponentInParent<ValleyHouseArmor>()&&!IsPane(hit.collider))d+=115*115;
                return d;
            }
            float armorWeight=!armor?1:armor.Scout?.65f:armor.MainIndex==0?.22f:armor.MainIndex==1?2.4f:5;
            float nearest=playerEnemy?Rank(guide.Car?guide.Car.HullTarget:guide.GameCentre)*(guide.Car?armorWeight:1):float.PositiveInfinity;
            foreach(var unit in guide.rivals){
                if(!unit||unit.Fallen||unit.Health<=0||unit.Rabbit==Rabbit)continue;
                var point=unit.armor?unit.armor.HullTarget:unit.Position+Vector3.up*.704f;
                // Occlusion only adds cost. Never raycast a candidate whose best
                // possible weighted distance already loses to a tested target.
                float lower=(point-at).sqrMagnitude;
                if(armor&&unit.armor&&lower<90*90)lower*=Mathf.Min(1,armorWeight);
                if(lower>=nearest)continue;
                float d=Rank(point);
                if(armor&&unit.armor&&d<90*90)d*=armorWeight;
                if(d<nearest){nearest=d;opponent=unit;}
            }
            if(prior!=opponent){memory=0;observedVelocity=Vector3.zero;tankTarget=null;}
            return opponent||playerEnemy;
        }
    }

    public sealed partial class ValleyStrategicView
    {
        internal bool HomeRabbit=>FieldUniform.Role==FieldRole.Rabbit;
        internal bool Solo=>FieldUniform.Role==FieldRole.Najin;
        internal bool Locked=>RunningSession&&Home!=null;
        readonly Vector3[] contactSpawns=new Vector3[2];
        int contactMask;
        string contactSite;
        // Only the two advance scouts start in contact. Reinforcements still use held posts.
        internal bool TakeContact(int slot,out Vector3 point,out string id){
            point=default;id=contactSite;
            if(!Solo||slot<0||slot>1||(contactMask&(1<<slot))==0)return false;
            point=contactSpawns[slot];contactMask&=~(1<<slot);
            return true;
        }
        void PrepareContact(){
            contactMask=0;contactSite=null;
            if(!Solo||selected==null)return;
            var drop=selected.ground;
            foreach(var site in sites){
                if(!site.available||site.label.Length!=1||Vector3.Distance(site.marker,drop)>58)continue;
                foreach(var post in player.stations){
                    if(Vector3.Distance(post,site.marker)>25||Vector3.Distance(post,drop)<24)continue;
                    if(!FindSpawn(post,out var a)||Restricted(a,true)||Restricted(a,false))continue;
                    for(int i=0;i<12;i++){
                        var facing=Quaternion.Euler(0,30*i,0)*Vector3.forward;
                        if(!FindSpawn(a+facing*12,out var b)||Restricted(b,true)||Restricted(b,false))continue;
                        if(Vector3.Distance(b,drop)<22||Vector3.Distance(a,b)<8||Mathf.Abs(a.y-b.y)>2)continue;
                        if(Physics.Linecast(a+Vector3.up*1.2f,b+Vector3.up*1.2f))continue;
                        contactSpawns[0]=a;contactSpawns[1]=b;contactSite=site.label;contactMask=3;
                        return;
                    }
                }
            }
        }
        internal void PickRole(FieldRole role,bool preview=false)
        {
            if(Locked&&(role!=FieldUniform.Role||selected!=null))return;
            FieldUniform.Wear(role,player);
            if(stage!=Stage.Selecting)return;
            if(!Solo){if(selected!=null&&selected.label=="NAJIN")selected=null;return;}
            cycleSelected=houseSelected=blocked=false;
            selected=null;
            foreach(var site in sites){
                if(!site.available||site.label.Length!=1)continue;
                for(int i=0;i<16;i++){
                    var probe=site.marker+Quaternion.Euler(0,22.5f*i,0)*Vector3.forward*34;
                    if(!layout.Contains(probe)||!FindSpawn(probe,out var p))continue;
                    if(Vector3.Distance(p,MarkerFor("NE HQ"))<65||Vector3.Distance(p,MarkerFor("SW HQ"))<65)continue;
                    selected=new Site{label="NAJIN",available=true,ground=p,marker=p};
                    if(!preview)StartField();
                    return;
                }
            }
            blocked=true;
        }

        void RoleBar(float scale){
            float w=Mathf.Min(202*scale,(Screen.width-32)/3f);
            float x=(Screen.width-3*w)/2;
            for(int i=0;i<3;i++){
                var role=(FieldRole)((i+1)%3);
                if(Locked&&role!=FieldUniform.Role)continue;
                var r=new Rect(x+i*w,12*scale,w-4,37*scale);
                bool active=role==FieldUniform.Role;
                Panel(r,active?ValleyOsd.Blue:ValleyOsd.Shade,active?ValleyOsd.Yellow:Color.white);
                Print(r,digits,16*scale,active?ValleyOsd.Yellow:Color.white,i==0?"BEAR / SOLDIER":i==1?"RABBIT / SOLDIER":"SPAWN AS NAJIN");
                if(GUI.Button(r,GUIContent.none,GUIStyle.none)){FieldUniform.Chosen=true;PickRole(role);}
            }
            if(Solo&&selected!=null){
                var p=strategic.WorldToScreenPoint(selected.ground);
                var drop=new Rect(p.x-48*scale,Screen.height-p.y-48*scale,96*scale,24*scale);
                Panel(drop,ValleyOsd.Shade,ValleyOsd.Yellow);
                Print(drop,digits,16*scale,ValleyOsd.Yellow,"NAJIN");
                var vehicle=new Rect(x+2*w,56*scale,w-4,36*scale);
                var setup=new Rect(x+w,vehicle.y,w-4,vehicle.height);
                Panel(vehicle,ValleyOsd.Blue,Color.white);
                Panel(setup,ValleyOsd.Blue,Color.white);
                Print(vehicle,digits,16*scale,Color.white,"VEHICLE SETUP");
                Print(setup,digits,16*scale,Color.white,"PLAYER SETUP");
                if(GUI.Button(setup,GUIContent.none,GUIStyle.none))Menu.SetupFromMap(false);
                if(GUI.Button(vehicle,GUIContent.none,GUIStyle.none)){
                    ChooseHouse();
                    Menu.SetupVehicle(kit.scout!=0);
                }
            }
        }

        void FieldMarkers(float scale){
            int bears=0,rabbits=0;
            foreach(var unit in player.rivals){
                if(!unit||unit.Fallen||unit.Health<=0)continue;
                if(unit.Rabbit)rabbits++;else bears++;
                if(unit.armor&&unit.armor.Scout&&unit.armor.places[0].actor!=unit)continue;
                var screen=strategic.WorldToScreenPoint(unit.Position);
                if(screen.z<=0)continue;
                float size=(unit.armor?11:unit.patrolBike?8:6)*scale;
                var r=new Rect(screen.x-size*.5f,Screen.height-screen.y-size*.5f,size,size);
                Panel(r,unit.Opposition?new Color(1,.24f,.18f):Color.cyan,Color.black);
            }
            var bar=new Rect(12*scale,12*scale,224*scale,32*scale);
            Panel(bar,ValleyOsd.Shade,Color.white);
            Print(bar,digits,14*scale,Color.white,$"LIVE   BEAR {bears}   RABBIT {rabbits}");
        }

        void OrdnanceMarkers(float scale){
            if(Event.current.type!=EventType.Repaint)return;
            foreach(var shot in Projectile_RocketFlagCase.Live)
                if(shot&&shot.isActiveAndEnabled)Mark(shot.transform.position,shot.Hostile,"RKT");
            foreach(var pair in ValleyHouseArmor.airRockets)
                if(pair.Key&&pair.Key.gameObject.activeInHierarchy)Mark(pair.Key.position,pair.Value,"RKT");
            foreach(var item in ValleyThrown.Live)
                if(item&&item.isActiveAndEnabled)Mark(item.transform.position,item.Hostile,item.Symbol);
            void Mark(Vector3 pos,bool hostile,string symbol){
                var pt=player.view.WorldToScreenPoint(pos);
                if(pt.z<.35f||pt.z>135||pt.x<0||pt.x>Screen.width||pt.y<0||pt.y>Screen.height)return;
                var tint=hostile?new Color(1,.32f,.16f):Color.cyan;
                float w=58*scale,h=22*scale;
                var rect=new Rect(Mathf.Clamp(pt.x-w*.5f,0,Screen.width-w),
                    Mathf.Clamp(Screen.height-pt.y-h-8*scale,0,Screen.height-h),w,h);
                Panel(rect,new Color(.025f,.025f,.05f,.88f),tint);
                Print(rect,digits,14*scale,tint,(hostile?"! ":"+ ")+symbol);
            }
        }

        void AlliedMarkers(float scale){
            if(Solo)return;
            foreach(var unit in player.rivals){
                if(!unit||unit.Fallen||unit.Health<=0||!player.Allied(unit))continue;
                var car=unit.armor;
                if(car&&(player.Car==car||car.Scout&&!car.places[0].Taken))continue;
                if(car&&car.Scout&&car.places[0].actor!=unit)continue;
                var world=car?car.transform.position+Vector3.up*(car.Scout?2.55f:3.38f):unit.OverheadAnchor;
                var at=player.view.WorldToScreenPoint(world);
                if(at.z<.5f||at.z>230)continue;
                bool pickup=car&&car.WaitingForPlayer;
                float w=(pickup?158:car||unit.patrolBike?86:54)*scale;
                var r=new Rect(at.x-w/2,Screen.height-at.y-22*scale,w,21*scale);
                Panel(r,new Color(.015f,.16f,.23f,.87f),Color.cyan);
                string label=pickup?(car.AtPassengerDoor?"E  /  BOARD":"ALLY  /  WAITING"):
                    car?"ALLY  CAR":unit.patrolBike?"ALLY BIKE":"ALLY";
                Print(r,digits,13*scale,Color.cyan,label);
            }
        }

        long deployedWings;
        readonly Vector3[] forwardPads=new Vector3[8],forwardAxes=new Vector3[8];
        // Opening armour pairs still consume stock at their own HQ.
        internal bool ForwardArmor(int slot,out Vector3 point,out Vector3 heading){
            point=heading=default;
            if(slot<2||slot>=8||(deployedWings&(1L<<slot))!=0)return false;
            deployedWings|=1L<<slot;
            int first=slot&~1;
            if((deployedWings&(1L<<(slot^1)))==0){
                forwardAxes[first]=forwardAxes[first+1]=default;
                var flag=Array.Find(sites,x=>x.available&&x.label==(first==2?"B":first==4?"D":"C"));
                if(flag==null)return false;
                var axis=Vector3.ProjectOnPlane(MarkerFor(Home)-MarkerFor(EnemyHome),Vector3.up).normalized;
                for(int i=0;i<96;i++){
                    var dir=Quaternion.Euler(0,(i%16)*11.25f,0)*axis;
                    var center=flag.marker+Quaternion.Euler(0,i*137,0)*Vector3.forward*(i/16*6);
                    var offset=dir*(first==4?10.8f:first==2?15:20);
                    if(!FindGround(center+offset,true,out var a)||!FindGround(center-offset,true,out var b)||
                       Restricted(a,false)||Restricted(b,true)||Mathf.Abs(a.y-b.y)>3||
                       selected!=null&&Mathf.Min(Vector3.Distance(a,selected.ground),Vector3.Distance(b,selected.ground))<24||
                       !ValleyHouseArmor.Room(a,-dir)||!ValleyHouseArmor.Room(b,dir)||
                       Physics.Linecast(a+Vector3.up*1.3f,b+Vector3.up*1.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    forwardPads[first]=a;forwardPads[first+1]=b;
                    forwardAxes[first]=-dir;forwardAxes[first+1]=dir;
                    break;
                }
            }
            point=forwardPads[slot];heading=forwardAxes[slot];
            return heading!=Vector3.zero&&ValleyHouseArmor.Room(point,heading);
        }
        internal int Pressure(bool away){
            int count=0;
            foreach(var site in sites)if(site.available&&site.label.Length==1&&Score(site.label).owner!=(away?-1:1))count++;
            return count;
        }
        // Join a surviving squad from behind its line rather than crossing the entire valley again.
        internal bool Reinforce(int slot,out Vector3 point,out string label){
            point=default;label=null;
            if(slot<10||slot>=18&&slot<24||Time.time<nextRelief[slot%2])return false;
            bool away=slot%2!=0;
            foreach(var ally in player.rivals){
                if(!ally||ally.Fallen||ally.Health<=0||ally.Opposition!=away||!ally.raidGoal.HasValue)continue;
                var goal=ally.raidGoal.Value;
                if(Vector3.Distance(ally.Position,goal)>38)continue;
                var rear=Vector3.ProjectOnPlane(MarkerFor(away?EnemyHome:Home)-goal,Vector3.up).normalized;
                for(int i=0;i<10;i++){
                    var offset=Quaternion.Euler(0,(i%2==0?1:-1)*i*6,0)*rear;
                    if(!FindGround(ally.Position+offset*(16+i),true,out var p)||Restricted(p,away)||
                       Vector3.Distance(player.transform.position,p)<38)continue;
                    bool clear=true;
                    foreach(var unit in player.rivals){
                        if(!unit||unit.Health<=0||unit.Fallen)continue;
                        if(Vector3.Distance(unit.Position,p)<(unit.Opposition==away?3:17)){clear=false;break;}
                    }
                    if(!clear)continue;
                    point=p;label=away?EnemyHome:Home;nextRelief[slot%2]=Time.time+(Pressure(away)>=4?3:6);
                    return true;
                }
            }
            // A wiped-out squad cannot rally on a survivor. Send reserves up a
            // screened approach on their own side, outside the capture perimeter.
            if(Pressure(away)>=4){
                var hq=away?EnemyHome:Home;
                for(int k=0;k<sites.Length;k++){
                    var site=sites[(k+slot/2)%sites.Length];
                    if(!site.available||site.label.Length!=1||Score(site.label).owner==(away?-1:1))continue;
                    var back=Vector3.ProjectOnPlane(MarkerFor(hq)-site.marker,Vector3.up).normalized;
                    for(int j=0;j<10;j++){
                        var side=Quaternion.Euler(0,(j%2==0?1:-1)*(12+j*6),0)*back;
                        if(!FindGround(site.marker+side*(32+j),true,out var p)||Restricted(p,away))continue;
                        if(!Active&&(Vector3.Distance(player.transform.position,p)<45||
                           !Physics.Linecast(player.view.transform.position,p+Vector3.up,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)))continue;
                        bool safe=true;
                        foreach(var n in player.rivals)if(n&&!n.Fallen&&n.Health>0&&Vector3.Distance(p,n.Position)<(n.Opposition==away?4:23)){safe=false;break;}
                        if(!safe)continue;
                        point=p;label=hq;nextRelief[slot%2]=Time.time+4;
                        return true;
                    }
                }
            }
            return false;
        }
        readonly float[] nextRelief=new float[2];
        internal bool AdvanceParty(int slot,out Vector3 point,out string label){
            point=default;label=null;
            if(slot<10||slot>=18&&slot<24||(deployedWings&(1L<<slot))!=0)return false;
            deployedWings|=1L<<slot;
            var flag=Array.Find(sites,s=>s.label==(slot>=32?"D":slot>=28?"E":slot>=24?"A":slot<14?"B":"C")&&s.available);
            if(flag==null)return false;
            var axis=Vector3.ProjectOnPlane(MarkerFor(Home)-MarkerFor(EnemyHome),Vector3.up).normalized;
            for(int i=0;i<12;i++){
                var offset=Quaternion.Euler(0,(slot%4<2?-1:1)*(13+i*6),0)*axis*(slot%2==0?1:-1);
                if(!FindSpawn(flag.marker+offset*(13+i*.75f),out var p)||Restricted(p,slot%2!=0)||
                    selected!=null&&Vector3.Distance(p,selected.ground)<22)continue;
                point=p;label=flag.label;return true;
            }
            return false;
        }

        // Keep both armies committed while they are inside the capture area.
        float ObjectiveCost(ValleyCharacterDemo unit,Site site,int side){
            float range=Vector3.Distance(unit.Position,site.marker);
            if(range<ControlRadius)return range-1000;
            return range+site.assigned*51-(unit.raidGoal==site.marker?78:0)
                -(Score(site.label).owner==-side?56:0);
        }
        void HomeOrders(){
            foreach(var n in player.rivals){
                if(!n||n.Fallen||n.Opposition)continue;
                Site best=null;float cost=float.MaxValue;
                foreach(var site in sites){
                    if(!site.available||site.label.Length!=1||Score(site.label).owner==1)continue;
                    float d=ObjectiveCost(n,site,1);
                    if(d<cost){best=site;cost=d;}
                }
                n.raidGoal=best?.marker??MarkerFor(Home);
                if(best!=null)best.assigned++;
            }
            foreach(var site in sites)site.assigned=0;
        }
    }
}
