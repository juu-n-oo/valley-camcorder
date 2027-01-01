using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class AirRider
        {
            internal enum Move { Helm, Ascend, Deck, Return, Vault, Drift }
            internal Move mode;
            internal int index,station;
            internal Airship ship,seeking;
            internal Vector3 local,landing,travel;
            internal bool Aboard=>ship!=null&&!ship.gone;
            internal bool AtHelm=>mode==Move.Helm;
            internal bool InPassage=>mode==Move.Ascend||mode==Move.Return;
            internal bool Free=>mode==Move.Deck;
            internal bool Attached=>AtHelm||InPassage||mode==Move.Vault;
            internal bool Grounded=>Aboard&&height<=.005f&&mode!=Move.Vault;
            internal bool Stairs=>Aboard&&Mathf.Abs(local.x)<.64f&&Mathf.Abs(local.z)>3.11f&&Mathf.Abs(local.z)<6.49f;
            internal bool Below=>Aboard&&local.y<-.25f;
            internal bool Assigned=>ship!=null&&index==ship.pilot;
            internal float since,heading,look,brace,height,vertical,tilt,walking,perStep,breach,flash;
            internal float fade=>mode==Move.Ascend?Mathf.InverseLerp(.46f,.205f,since):
                mode==Move.Return?Mathf.InverseLerp(1.43f,1.68f,since):0;
            internal float sitting=>AtHelm?1:mode==Move.Ascend?Mathf.InverseLerp(.86f,.31f,since):
                mode==Move.Return?Mathf.InverseLerp(1.24f,1.71f,since):0;
            internal Vector3 World=>Aboard?ship.Point(local):freePoint;
            internal float Course=>Aboard?ship.Yaw+heading:heading;
            internal readonly ValleyStrategicView field;
            const float Floor=-2.38f,Top=6.48f,Bottom=3.12f;
            internal int stairs=1;
            internal static float Width(float z)=>3.25f*Mathf.Pow(Mathf.Max(0,1-Mathf.Pow(Mathf.Abs(z)/8.98f,3.36f)),.455f);
            internal static float Railing(float z)=>Width(z)-.065f;
            static readonly Vector3 Chair=new(0,Floor,.014f);
            internal AirRider(Airship s,int k,int slot,bool pilot){
                field=s.field;ship=s;index=k;station=slot;
                mode=pilot?Move.Helm:Move.Deck;
                local=pilot?Chair:Airship.Berth(slot);
                if(!pilot)heading=local.x>0?90:-90;
                stairs=k%2==0?1:-1;
            }
            internal void Carry(){
                if(!Aboard)return;
                if(index==0)field.player.CarryAir(this);
                else if(field.Actor(index))field.Actor(index).CarryAir(this);
            }
            internal void Present(){
                if(index==0&&Aboard)field.player.CarryAir(this);
                else if(index>0&&field.Actor(index)&&Aboard)field.Actor(index).CarryAir(this);
            }
            internal void Stand(){
                if(!AtHelm||!Assigned)return;
                stairs=ship.Ready(new Vector3(0,0,7.02f),index)?1:-1;
                mode=Move.Ascend;since=0;heading=0;look=0;travel=default;
                ship.LocalCue("seat");
            }
            void Sit(){
                if(!Assigned)return;
                stairs=local.z>=0?1:-1;mode=Move.Return;since=0;
                local=new Vector3(0,Floor,stairs*3.07f);
                travel=default;height=vertical=0;
            }
            static float Smooth(float elapsed,float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,elapsed));
            static Vector3 ExitPoint(float time,int side){
                var bend=new Vector3(side>0?1.08f:.79f,Floor,side*.045f);
                var pass=new Vector3(side>0?1.075f:.69f,Floor,side*1.62f);
                var first=new Vector3(.28f,Floor,side*3.115f);
                if(time<.94f)return Vector3.Lerp(Chair,bend,Smooth(time,.46f,.94f));
                if(time<1.59f)return Vector3.Lerp(bend,pass,Smooth(time,.94f,1.59f));
                if(time<2.16f)return Vector3.Lerp(pass,first,Smooth(time,1.59f,2.16f));
                var t=Mathf.InverseLerp(2.16f,3.99f,time);
                var foot=Vector3.Lerp(first,new Vector3(.285f,0,side*Top),t);
                foot.y+=Mathf.Sin(Mathf.PI*Mathf.Repeat(t*14,1))*.024f;
                if(time>3.99f)foot=Vector3.Lerp(foot,new Vector3(.095f,0,side*7.21f),Smooth(time,3.99f,4.47f));
                return foot;
            }
            internal void Passage(float dt){
                if(AtHelm){travel=Vector3.zero;return;}
                float t=since+=dt;
                bool up=mode==Move.Ascend;
                Vector3 before=local;
                float course=stairs<0?180:0;
                if(up){
                    local=ExitPoint(t,stairs);
                    float lean=stairs>0?1:-1;
                    heading=Mathf.Lerp(0,stairs>0?43:119,Smooth(t,.29f,.79f));
                    heading=Mathf.Lerp(heading,course,Smooth(t,.76f,1.23f));
                    heading-=lean*24*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(1.25f,2.15f,t));
                    float glance=Smooth(t,1.96f,2.43f)*(1-Smooth(t,3.51f,4.08f));
                    heading+=lean*11*glance;
                    look=8*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.14f,1.53f,t))-
                        16*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(1.7f,4.26f,t));
                    // Finish facing back down the length of the deck.
                    heading+=174*Smooth(t,4.15f,4.94f);
                    if(t>=4.94f){mode=Move.Deck;since=0;}
                    flash=.23f*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(3.44f,4.71f,t));
                }else{
                    local=ExitPoint(Mathf.Lerp(2.16f,.31f,Mathf.Clamp01(t/1.72f)),stairs);
                    float inbound=stairs>0?180:360;
                    heading=inbound+Mathf.DeltaAngle(inbound,270)*Smooth(t,.61f,1.21f);
                    heading=Mathf.Lerp(heading,360,Smooth(t,1.18f,1.71f));
                    look=6*Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/1.72f));
                    if(t>=1.72f){
                        mode=Move.Helm;since=0;local=Chair;look=heading=0;
                        ship.LocalCue("seat");
                    }
                }
                TrackStep(before,dt);
            }
            void TrackStep(Vector3 before,float dt){
                travel=dt>.00001f?Vector3.ClampMagnitude((local-before)/dt,5.5f):Vector3.zero;
                float step=Vector3.Distance(local,before);
                walking+=step;
                perStep+=step;
                if(perStep>(Stairs?.297f:.655f)&&Grounded){
                    perStep=0;ship.Foot(local,index);
                }
            }
            // Keep the two stair openings separate from the floor below
            // them. Only the outer end of each flight opens on deck.
            bool LimitStep(ref Vector3 next,bool crouched){
                float z=Mathf.Abs(next.z),x=Mathf.Abs(next.x),lastZ=Mathf.Abs(local.z),lastX=Mathf.Abs(local.x);
                bool stair=Stairs||lastX<.594f&&lastZ>Top-.001f&&z<=Top;
                if(!stair&&local.y-height< -1.97f&&lastZ<=Bottom+.01f){
                    if(x>1.74f||z>Bottom&&x>.495f||
                        next.z<.56f&&next.z>-.62f&&x<.64f||next.z>.34f&&next.z<1.37f&&x<1.02f)return false;
                    next.y=Floor;
                    stair=z>Bottom;
                }else if(!stair){
                    if(x<1.027f&&z>2.895f&&z<Top+.201f&&!(x<.499f&&z>=Top&&lastZ>=Top)||z>7.77f||x>Width(z)-.256f)return false;
                    if(z<1.17f&&x>2.91f)return false;
                    next.y=0;
                }
                if(stair){
                    if(x>.499f)return false;
                    next.y=Floor*Mathf.Clamp01((Top-z)/(Top-Bottom));
                }
                return ship.Ready(next,index,.387f);
            }
            internal void Walk(Vector3 velocity,float dt,bool crouched,bool jump,bool towards,bool sight){
                Vector3 start=local;
                since+=dt;
                float sway=ship.dropping?Mathf.Sin(ship.age*5.13f+index)*Mathf.Min(1,.22f+ship.driftTime*.66f):0;
                tilt=Mathf.MoveTowards(tilt,sway,dt*5.45f);
                var request=Quaternion.Inverse(ship.Level)*velocity;
                request.y=0;
                var amount=request*dt;
                int count=Mathf.Max(1,Mathf.CeilToInt(amount.magnitude/.067f));
                amount/=count;
                bool onRail=Mathf.Abs(start.x)>Width(start.z)-.764f&&start.y>-.04f;
                Vector3 face=Quaternion.Euler(0,heading,0)*Vector3.forward;
                bool outboard=face.x*Mathf.Sign(local.x)>.565f;
                brace=Mathf.MoveTowards(brace,sight&&onRail&&outboard&&Mathf.Abs(start.z)>1.22f&&!crouched&&Grounded?1:0,dt*5.65f);
                if(jump&&Grounded&&!Below&&!Stairs){
                    if(towards&&onRail&&outboard){
                        AttemptVault(Mathf.Sign(local.x),index>0);
                        travel=default;return;
                    }
                    vertical=3.55f;
                }
                if(!Grounded||vertical>0){
                    vertical=Mathf.Max(-12,vertical-dt*11);
                    height=Mathf.Max(0,height+vertical*dt);
                    if(height==0)vertical=0;
                }
                for(int j=0;j<count;j++){
                    var goal=local+amount;
                    if(LimitStep(ref goal,crouched))local=goal+Vector3.up*height;
                    else{
                        goal=local+Vector3.right*amount.x;
                        if(LimitStep(ref goal,crouched))local=goal+Vector3.up*height;
                        goal=local+Vector3.forward*amount.z;
                        if(LimitStep(ref goal,crouched))local=goal+Vector3.up*height;
                    }
                }
                if(Assigned&&local.y<-2.28f&&Mathf.Abs(local.z)<3.256f)Sit();
                TrackStep(start,dt);
            }
            internal bool RailHand(out Vector3 at,out Vector3 along){
                at=along=default;
                if(mode==Move.Vault&&relativeTime<.181f){
                    at=launchRail;along=Vector3.up;
                    return true;
                }
                if(!Stairs||mode!=Move.Ascend&&mode!=Move.Return)return false;
                // The sloping brass tube follows the tread pitch. Sample it
                // at the hand, not under the feet or on the camera bob.
                float z=Mathf.Abs(local.z);
                float slide=.389f+.033f*Mathf.Sin((z-Bottom)*13.09f);
                float handZ=Mathf.Min(z+slide,Top);
                float y=Mathf.Lerp(Floor,0,Mathf.InverseLerp(Bottom,Top,handZ))+.75f;
                at=ship.Point(new Vector3(.791f*.81f,y,stairs*handZ));
                along=ship.root.TransformDirection(0,-Floor/(Top-Bottom),stairs).normalized;
                return true;
            }
        }
    }
}
