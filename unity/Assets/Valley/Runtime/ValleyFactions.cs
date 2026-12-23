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
            Role=role;
            kits[(int)role].CopyTo(IndexFit.Clothes,0);
            player.GetComponent<ValleyNajin>()?.Redress();
        }

        internal static void Mask(Transform root,Transform head)
        {
            var part=head.Find("Field mask");
            bool show=Role!=FieldRole.Najin;
            if(part)part.gameObject.SetActive(show);
            foreach(string name in new[]{"Najin head","Najin ponytail"}){
                var piece=root.Find(name);
                if(piece)piece.gameObject.SetActive(!show);
            }
            if(!show)return;
            if(!part){
                part=new GameObject("Field mask").transform;
                part.SetParent(head,false);
                part.gameObject.layer=head.gameObject.layer;
                part.gameObject.AddComponent<MeshFilter>();
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=ValleyYunmi.Colour;
            }
            var mesh=ValleyCharacterDemo.MaskMesh(Role==FieldRole.Rabbit);
            part.GetComponent<MeshFilter>().sharedMesh=mesh;
            float scale=.409f/mesh.bounds.size.x;
            part.localScale=Vector3.one*scale;
            part.localPosition=new Vector3(0,.105f,.026f)-scale*new Vector3(mesh.bounds.center.x,mesh.bounds.min.y+.18f/scale,mesh.bounds.center.z);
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
        internal bool Opposition=>!guide||!guide.Teams||Rabbit!=guide.StrategicView.HomeRabbit;
        internal ValleyCharacterDemo opponent;
        internal Vector3 EnemyCentre=>opponent?opponent.Position+Vector3.up*1.16f:guide.GameCentre;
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
            nextScan=Time.time+.28f;
            var prior=opponent;
            opponent=null;
            float Rank(Vector3 point){
                float d=(point-at).sqrMagnitude;
                if(d<115*115&&Physics.Linecast(at+Vector3.up*1.25f,point,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    &&!hit.collider.GetComponentInParent<ValleyCharacterDemo>()&&!hit.collider.GetComponentInParent<ValleyPlayer>()
                    &&!hit.collider.GetComponentInParent<ValleyHouseArmor>()&&!IsPane(hit.collider))d+=115*115;
                return d;
            }
            float nearest=playerEnemy?Rank(guide.GameCentre):float.PositiveInfinity;
            foreach(var unit in guide.rivals){
                if(!unit||unit.Fallen||unit.Health<=0||unit.Rabbit==Rabbit)continue;
                float d=Rank(unit.Position+Vector3.up*1.16f);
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
                if(GUI.Button(vehicle,GUIContent.none,GUIStyle.none)){if(houseSelected)houseSelected=false;else ChooseHouse();}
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

        void AlliedMarkers(float scale){
            if(Solo)return;
            foreach(var unit in player.rivals){
                if(!unit||unit.Fallen||unit.Health<=0||!player.Allied(unit))continue;
                var car=unit.armor;
                if(car&&(player.Car==car||car.Scout&&!car.places[0].Taken))continue;
                if(car&&car.Scout&&car.places[0].actor!=unit)continue;
                var world=car?car.transform.position+Vector3.up*(car.Scout?2.55f:3.38f):unit.Position+Vector3.up*2.42f;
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

        void HomeOrders(){
            foreach(var n in player.rivals){
                if(!n||n.Fallen||n.Opposition)continue;
                Site best=null;float cost=float.MaxValue;
                foreach(var site in sites){
                    if(!site.available||site.label.Length!=1||Score(site.label).owner==1)continue;
                    float d=Vector3.Distance(n.Position,site.marker)+site.assigned*180;
                    if(d<cost){best=site;cost=d;}
                }
                n.raidGoal=best?.marker??MarkerFor(Home);
                if(best!=null)best.assigned++;
            }
            foreach(var site in sites)site.assigned=0;
        }
    }
}
